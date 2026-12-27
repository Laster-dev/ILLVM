using System;
using System.Runtime.CompilerServices;

namespace System.Collections.Generic
{
    internal interface IJsonDictionarySerializable
    {
        void WriteJsonObject(Text.Json.Utf8JsonWriter writer, Text.Json.JsonSerializerOptions options);
    }

    /// <summary>
    /// 标准 .NET 11 泛型哈希字典（对齐 System.Collections.Generic.Dictionary&lt;TKey, TValue&gt;，零 GC、全 ARC 托管）。
    /// </summary>
    public class Dictionary<TKey, TValue> : IDictionary<TKey, TValue>, IReadOnlyDictionary<TKey, TValue>, IDictionary, ICollection, IJsonDictionarySerializable
    {
        private struct Entry
        {
            public uint hashCode;
            public int next; // 0-based next index in bucket chain, or -1 if end / (StartOfFreeList - freeIndex)
            public TKey key;
            public TValue value;
        }

        private const int StartOfFreeList = -3;

        private int[] _buckets;
        private Entry[] _entries;
        private int _count;
        private int _freeList;
        private int _freeCount;
        private int _version;
        private IEqualityComparer<TKey> _comparer;

        public Dictionary() : this(0, (IEqualityComparer<TKey>)null) { }
        public Dictionary(int capacity) : this(capacity, (IEqualityComparer<TKey>)null) { }
        public Dictionary(IEqualityComparer<TKey> comparer) : this(0, comparer) { }

        public Dictionary(int capacity, IEqualityComparer<TKey> comparer)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            if (capacity > 0) Initialize(capacity);
            if (comparer != null && comparer != EqualityComparer<TKey>.Default)
                _comparer = comparer;
        }

        public Dictionary(IDictionary<TKey, TValue> dictionary) : this(dictionary, null) { }

        public Dictionary(IDictionary<TKey, TValue> dictionary, IEqualityComparer<TKey> comparer)
            : this(dictionary != null ? dictionary.Count : 0, comparer)
        {
            if (dictionary == null) throw new ArgumentNullException(nameof(dictionary));
            using var e = dictionary.GetEnumerator();
            while (e.MoveNext()) Add(e.Current.Key, e.Current.Value);
        }

        public Dictionary(IEnumerable<KeyValuePair<TKey, TValue>> collection) : this(collection, null) { }

        public Dictionary(IEnumerable<KeyValuePair<TKey, TValue>> collection, IEqualityComparer<TKey> comparer)
            : this(collection is ICollection<KeyValuePair<TKey, TValue>> c ? c.Count : 0, comparer)
        {
            if (collection == null) throw new ArgumentNullException(nameof(collection));
            using var e = collection.GetEnumerator();
            while (e.MoveNext()) Add(e.Current.Key, e.Current.Value);
        }

        void IJsonDictionarySerializable.WriteJsonObject(Text.Json.Utf8JsonWriter writer, Text.Json.JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            if (_entries != null)
            {
                for (int i = 0; i < _count; i++)
                {
                    ref Entry entry = ref _entries[i];
                    if (entry.next >= -1)
                    {
                        string keyStr = entry.key is string ks ? ks : (entry.key != null ? entry.key.ToString() : string.Empty);
                        writer.WritePropertyName(Text.Json.JsonSerializer.FormatDictionaryKey(keyStr, options));
                        Text.Json.JsonSerializer.WritePropertyValue(writer, entry.value, options);
                    }
                }
            }
            writer.WriteEndObject();
        }

        private int Initialize(int capacity)
        {
            int size = HashHelpers.GetPrime(capacity);
            _buckets = new int[size];
            _entries = new Entry[size];
            _freeList = -1;
            return size;
        }

        private uint HashKey(TKey key)
            => (uint)(_comparer != null ? _comparer.GetHashCode(key) : CompilerIntrinsics.GenericGetHashCode(key));

        private bool EqualsKey(TKey a, TKey b)
            => _comparer != null ? _comparer.Equals(a, b) : CompilerIntrinsics.GenericEquals(a, b);

        public int Count => _count - _freeCount;
        public bool IsReadOnly => false;
        bool ICollection.IsSynchronized => false;
        object ICollection.SyncRoot => this;
        void ICollection.CopyTo(Array array, int index)
        {
            if (array == null) throw new ArgumentNullException(nameof(array));
            if (array.Rank != 1) throw new ArgumentException("Only single dimensional arrays are supported.", nameof(array));
            if ((uint)index > (uint)array.Length) throw new ArgumentOutOfRangeException(nameof(index));
            if (array.Length - index < Count) throw new ArgumentException("Destination array is not long enough.");
            if (array is KeyValuePair<TKey, TValue>[] kvpArray)
            {
                ((ICollection<KeyValuePair<TKey, TValue>>)this).CopyTo(kvpArray, index);
                return;
            }
            if (array is object[] objArray)
            {
                int count = _count;
                Entry[] entries = _entries;
                for (int i = 0; i < count; i++)
                {
                    if (entries[i].next >= -1)
                        objArray[index++] = new KeyValuePair<TKey, TValue>(entries[i].key, entries[i].value);
                }
                return;
            }
            throw new NotSupportedException("Non-generic Array.SetValue is not supported in ILLVM.");
        }
        public int Capacity => _entries == null ? 0 : _entries.Length;
        public IEqualityComparer<TKey> Comparer => _comparer ?? EqualityComparer<TKey>.Default;
        public KeyCollection Keys => new KeyCollection(this);
        public ValueCollection Values => new ValueCollection(this);
        ICollection<TKey> IDictionary<TKey, TValue>.Keys => Keys;
        ICollection<TValue> IDictionary<TKey, TValue>.Values => Values;
        IEnumerable<TKey> IReadOnlyDictionary<TKey, TValue>.Keys => Keys;
        IEnumerable<TValue> IReadOnlyDictionary<TKey, TValue>.Values => Values;

        private IEqualityComparer<TKey> EffectiveComparer => _comparer ?? EqualityComparer<TKey>.Default;

        public AlternateLookup<TAlternate> GetAlternateLookup<TAlternate>() where TAlternate : allows ref struct
        {
            if (EffectiveComparer is not IAlternateEqualityComparer<TAlternate, TKey>)
                throw new InvalidOperationException("The dictionary's comparer does not implement IAlternateEqualityComparer.");
            return new AlternateLookup<TAlternate>(this);
        }

        public bool TryGetAlternateLookup<TAlternate>(out AlternateLookup<TAlternate> lookup) where TAlternate : allows ref struct
        {
            if (EffectiveComparer is IAlternateEqualityComparer<TAlternate, TKey>)
            {
                lookup = new AlternateLookup<TAlternate>(this);
                return true;
            }
            lookup = default;
            return false;
        }

        public readonly struct AlternateLookup<TAlternate> where TAlternate : allows ref struct
        {
            private readonly Dictionary<TKey, TValue> _dictionary;

            internal AlternateLookup(Dictionary<TKey, TValue> dictionary) => _dictionary = dictionary;

            public Dictionary<TKey, TValue> Dictionary => _dictionary;

            private IAlternateEqualityComparer<TAlternate, TKey> GetComparer()
            {
                if (_dictionary is null || _dictionary.EffectiveComparer is not IAlternateEqualityComparer<TAlternate, TKey> comparer)
                    throw new InvalidOperationException("The dictionary's comparer does not implement IAlternateEqualityComparer.");
                return comparer;
            }

            private int FindIndex(TAlternate key, IAlternateEqualityComparer<TAlternate, TKey> comparer)
            {
                if (_dictionary._buckets == null) return -1;
                uint hashCode = (uint)comparer.GetHashCode(key);
                int bucket = (int)(hashCode % (uint)_dictionary._buckets.Length);
                int i = _dictionary._buckets[bucket] - 1;
                while ((uint)i < (uint)_dictionary._entries.Length)
                {
                    if (_dictionary._entries[i].hashCode == hashCode && comparer.Equals(key, _dictionary._entries[i].key))
                        return i;
                    i = _dictionary._entries[i].next;
                }
                return -1;
            }

            public TValue this[TAlternate key]
            {
                get
                {
                    var comparer = GetComparer();
                    int idx = FindIndex(key, comparer);
                    if (idx < 0) throw new KeyNotFoundException();
                    return _dictionary._entries[idx].value;
                }
                set
                {
                    var comparer = GetComparer();
                    int idx = FindIndex(key, comparer);
                    if (idx >= 0)
                    {
                        _dictionary._entries[idx].value = value;
                        _dictionary._version++;
                        return;
                    }
                    _dictionary.Insert(comparer.Create(key), value, InsertionBehavior.OverwriteExisting);
                }
            }

            public bool TryGetValue(TAlternate key, out TValue value)
            {
                var comparer = GetComparer();
                int idx = FindIndex(key, comparer);
                if (idx >= 0)
                {
                    value = _dictionary._entries[idx].value;
                    return true;
                }
                value = default;
                return false;
            }

            public bool TryGetValue(TAlternate key, out TKey actualKey, out TValue value)
            {
                var comparer = GetComparer();
                int idx = FindIndex(key, comparer);
                if (idx >= 0)
                {
                    actualKey = _dictionary._entries[idx].key;
                    value = _dictionary._entries[idx].value;
                    return true;
                }
                actualKey = default;
                value = default;
                return false;
            }

            public bool ContainsKey(TAlternate key)
            {
                var comparer = GetComparer();
                return FindIndex(key, comparer) >= 0;
            }

            public bool TryAdd(TAlternate key, TValue value)
            {
                var comparer = GetComparer();
                if (FindIndex(key, comparer) >= 0) return false;
                _dictionary.Insert(comparer.Create(key), value, InsertionBehavior.None);
                return true;
            }

            public bool Remove(TAlternate key)
            {
                var comparer = GetComparer();
                int idx = FindIndex(key, comparer);
                if (idx < 0) return false;
                return _dictionary.Remove(_dictionary._entries[idx].key);
            }

            public bool Remove(TAlternate key, out TKey actualKey, out TValue value)
            {
                var comparer = GetComparer();
                int idx = FindIndex(key, comparer);
                if (idx < 0)
                {
                    actualKey = default;
                    value = default;
                    return false;
                }
                actualKey = _dictionary._entries[idx].key;
                return _dictionary.Remove(actualKey, out value);
            }
        }

        private enum InsertionBehavior : byte
        {
            None = 0,
            OverwriteExisting = 1,
            ThrowOnExisting = 2
        }

        public int EnsureCapacity(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            int currentCapacity = _entries == null ? 0 : _entries.Length;
            if (currentCapacity >= capacity)
                return currentCapacity;
            if (_buckets == null)
                return Initialize(capacity);
            int newSize = HashHelpers.GetPrime(capacity);
            Resize(newSize, forceNewHashCodes: false);
            return newSize;
        }

        public void TrimExcess() => TrimExcess(Count);

        public void TrimExcess(int capacity)
        {
            if (capacity < Count)
                throw new ArgumentOutOfRangeException(nameof(capacity));

            int newSize = HashHelpers.GetPrime(capacity);
            Entry[] oldEntries = _entries;
            int currentCapacity = oldEntries == null ? 0 : oldEntries.Length;
            if (newSize >= currentCapacity)
                return;

            int oldCount = _count;
            _version++;
            Initialize(newSize);
            CopyEntries(oldEntries, oldCount);
        }

        private void CopyEntries(Entry[] entries, int count)
        {
            Entry[] newEntries = _entries;
            int newCount = 0;
            for (int i = 0; i < count; i++)
            {
                uint hashCode = entries[i].hashCode;
                if (entries[i].next >= -1)
                {
                    ref Entry entry = ref newEntries[newCount];
                    entry = entries[i];
                    int bucket = (int)(hashCode % (uint)_buckets.Length);
                    entry.next = _buckets[bucket] - 1;
                    _buckets[bucket] = newCount + 1;
                    newCount++;
                }
            }
            _count = newCount;
            _freeCount = 0;
        }

        private void Resize() => Resize(HashHelpers.ExpandPrime(_count), forceNewHashCodes: false);

        private void Resize(int newSize, bool forceNewHashCodes)
        {
            Entry[] entries = new Entry[newSize];
            int count = _count;
            if (_entries != null)
                Array.Copy(_entries, entries, count);

            if (forceNewHashCodes)
            {
                for (int i = 0; i < count; i++)
                {
                    if (entries[i].next >= -1)
                        entries[i].hashCode = HashKey(entries[i].key);
                }
            }

            _buckets = new int[newSize];
            for (int i = 0; i < count; i++)
            {
                if (entries[i].next >= -1)
                {
                    int bucket = (int)(entries[i].hashCode % (uint)newSize);
                    entries[i].next = _buckets[bucket] - 1;
                    _buckets[bucket] = i + 1;
                }
            }
            _entries = entries;
        }

        private bool TryInsert(TKey key, TValue value, InsertionBehavior behavior)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));

            if (_buckets == null)
                Initialize(0);

            uint hashCode = HashKey(key);
            int bucket = (int)(hashCode % (uint)_buckets.Length);
            int i = _buckets[bucket] - 1;
            while ((uint)i < (uint)_entries.Length)
            {
                if (_entries[i].hashCode == hashCode && EqualsKey(_entries[i].key, key))
                {
                    if (behavior == InsertionBehavior.OverwriteExisting)
                    {
                        _entries[i].value = value;
                        return true;
                    }
                    if (behavior == InsertionBehavior.ThrowOnExisting)
                        throw new ArgumentException("An item with the same key has already been added.");
                    return false;
                }
                i = _entries[i].next;
            }

            int index;
            if (_freeCount > 0)
            {
                index = _freeList;
                _freeList = StartOfFreeList - _entries[_freeList].next;
                _freeCount--;
            }
            else
            {
                int count = _count;
                if (count == _entries.Length)
                {
                    Resize();
                    bucket = (int)(hashCode % (uint)_buckets.Length);
                }
                index = count;
                _count = count + 1;
            }

            ref Entry entry = ref _entries[index];
            entry.hashCode = hashCode;
            entry.next = _buckets[bucket] - 1;
            entry.key = key;
            entry.value = value;
            _buckets[bucket] = index + 1;
            _version++;
            return true;
        }

        private void Insert(TKey key, TValue value, InsertionBehavior behavior)
            => TryInsert(key, value, behavior);

        public void Add(TKey key, TValue value) => TryInsert(key, value, InsertionBehavior.ThrowOnExisting);
        public bool TryAdd(TKey key, TValue value) => TryInsert(key, value, InsertionBehavior.None);

        private int FindValue(TKey key)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            if (_buckets == null) return -1;
            uint hashCode = HashKey(key);
            int bucket = (int)(hashCode % (uint)_buckets.Length);
            int i = _buckets[bucket] - 1;
            while ((uint)i < (uint)_entries.Length)
            {
                if (_entries[i].hashCode == hashCode && EqualsKey(_entries[i].key, key))
                    return i;
                i = _entries[i].next;
            }
            return -1;
        }

        public bool ContainsKey(TKey key) => FindValue(key) >= 0;

        public bool ContainsValue(TValue value)
        {
            Entry[] entries = _entries;
            if (entries == null) return false;
            if (value == null)
            {
                for (int i = 0; i < _count; i++)
                {
                    if (entries[i].next >= -1 && entries[i].value == null)
                        return true;
                }
            }
            else
            {
                for (int i = 0; i < _count; i++)
                {
                    if (entries[i].next >= -1 && CompilerIntrinsics.GenericEquals(entries[i].value, value))
                        return true;
                }
            }
            return false;
        }

        public bool TryGetValue(TKey key, out TValue value)
        {
            int i = FindValue(key);
            if (i >= 0)
            {
                value = _entries[i].value;
                return true;
            }
            value = default(TValue);
            return false;
        }

        public bool Remove(TKey key)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            if (_buckets != null)
            {
                uint hashCode = HashKey(key);
                int bucket = (int)(hashCode % (uint)_buckets.Length);
                int last = -1;
                int i = _buckets[bucket] - 1;
                while (i >= 0)
                {
                    ref Entry entry = ref _entries[i];
                    if (entry.hashCode == hashCode && EqualsKey(entry.key, key))
                    {
                        if (last < 0)
                            _buckets[bucket] = entry.next + 1;
                        else
                            _entries[last].next = entry.next;

                        entry.next = StartOfFreeList - _freeList;
                        entry.key = default(TKey);
                        entry.value = default(TValue);
                        _freeList = i;
                        _freeCount++;
                        return true;
                    }
                    last = i;
                    i = entry.next;
                }
            }
            return false;
        }

        public bool Remove(TKey key, out TValue value)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            if (_buckets != null)
            {
                uint hashCode = HashKey(key);
                int bucket = (int)(hashCode % (uint)_buckets.Length);
                int last = -1;
                int i = _buckets[bucket] - 1;
                while (i >= 0)
                {
                    ref Entry entry = ref _entries[i];
                    if (entry.hashCode == hashCode && EqualsKey(entry.key, key))
                    {
                        if (last < 0)
                            _buckets[bucket] = entry.next + 1;
                        else
                            _entries[last].next = entry.next;

                        value = entry.value;
                        entry.next = StartOfFreeList - _freeList;
                        entry.key = default(TKey);
                        entry.value = default(TValue);
                        _freeList = i;
                        _freeCount++;
                        return true;
                    }
                    last = i;
                    i = entry.next;
                }
            }
            value = default(TValue);
            return false;
        }

        public void Clear()
        {
            int count = _count;
            if (count > 0)
            {
                Array.Clear(_buckets, 0, _buckets.Length);
                Array.Clear(_entries, 0, count);
                _count = 0;
                _freeList = -1;
                _freeCount = 0;
            }
        }

        public TValue this[TKey key]
        {
            get
            {
                int i = FindValue(key);
                if (i >= 0) return _entries[i].value;
                throw new KeyNotFoundException("The given key was not present in the dictionary.");
            }
            set => TryInsert(key, value, InsertionBehavior.OverwriteExisting);
        }

        public Enumerator GetEnumerator() => new Enumerator(this);
        IEnumerator<KeyValuePair<TKey, TValue>> IEnumerable<KeyValuePair<TKey, TValue>>.GetEnumerator()
            => Count == 0 ? EmptyEnumerator<KeyValuePair<TKey, TValue>>.Instance : new RefEnumerator(this);
        IEnumerator IEnumerable.GetEnumerator()
            => ((IEnumerable<KeyValuePair<TKey, TValue>>)this).GetEnumerator();

        bool IDictionary.IsFixedSize => false;
        bool IDictionary.IsReadOnly => false;
        ICollection IDictionary.Keys => Keys;
        ICollection IDictionary.Values => Values;

        object IDictionary.this[object key]
        {
            get
            {
                if (key == null) throw new ArgumentNullException(nameof(key));
                if (key is TKey typedKey && TryGetValue(typedKey, out TValue value))
                    return value;
                return null;
            }
            set
            {
                if (key == null) throw new ArgumentNullException(nameof(key));
                if (!(key is TKey typedKey))
                    throw new ArgumentException("The value is not of the expected key type.", nameof(key));
                if (value == null && default(TValue) != null)
                    throw new ArgumentNullException(nameof(value));
                if (value == null)
                    this[typedKey] = default(TValue);
                else if (value is TValue typedVal)
                    this[typedKey] = typedVal;
                else
                    throw new ArgumentException("The value is not of the expected value type.", nameof(value));
            }
        }

        void IDictionary.Add(object key, object value)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            if (!(key is TKey typedKey))
                throw new ArgumentException("The value is not of the expected key type.", nameof(key));
            if (value == null && default(TValue) != null)
                throw new ArgumentNullException(nameof(value));
            TValue typedVal = value == null ? default(TValue) : (value is TValue tv ? tv : throw new ArgumentException("The value is not of the expected value type.", nameof(value)));
            Add(typedKey, typedVal);
        }

        bool IDictionary.Contains(object key)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            return key is TKey typedKey && ContainsKey(typedKey);
        }

        void IDictionary.Remove(object key)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            if (key is TKey typedKey)
                Remove(typedKey);
        }

        IDictionaryEnumerator IDictionary.GetEnumerator() => new DictRefEnumerator(this);

        private sealed class DictRefEnumerator : IDictionaryEnumerator
        {
            private readonly Dictionary<TKey, TValue> _dict;
            private readonly int _version;
            private int _index;
            private DictionaryEntry _current;

            public DictRefEnumerator(Dictionary<TKey, TValue> d)
            {
                _dict = d;
                _version = d._version;
                _index = 0;
                _current = default;
            }

            public DictionaryEntry Entry
            {
                get
                {
                    if (_index == 0 || _index > _dict._count)
                        throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                    return _current;
                }
            }

            public object Key => Entry.Key;
            public object Value => Entry.Value;
            public object Current => Entry;

            public bool MoveNext()
            {
                if (_version != _dict._version)
                    throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                while ((uint)_index < (uint)_dict._count)
                {
                    ref Entry entry = ref _dict._entries[_index++];
                    if (entry.next >= -1)
                    {
                        _current = new DictionaryEntry(entry.key, entry.value);
                        return true;
                    }
                }
                _index = _dict._count + 1;
                _current = default;
                return false;
            }

            public void Reset()
            {
                if (_version != _dict._version)
                    throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                _index = 0;
                _current = default;
            }
        }

        void ICollection<KeyValuePair<TKey, TValue>>.Add(KeyValuePair<TKey, TValue> item) => Add(item.Key, item.Value);

        bool ICollection<KeyValuePair<TKey, TValue>>.Contains(KeyValuePair<TKey, TValue> item)
        {
            int i = FindValue(item.Key);
            return i >= 0 && CompilerIntrinsics.GenericEquals(_entries[i].value, item.Value);
        }

        void ICollection<KeyValuePair<TKey, TValue>>.CopyTo(KeyValuePair<TKey, TValue>[] array, int arrayIndex)
        {
            if (array == null) throw new ArgumentNullException(nameof(array));
            if ((uint)arrayIndex > (uint)array.Length) throw new ArgumentOutOfRangeException(nameof(arrayIndex));
            if (array.Length - arrayIndex < Count) throw new ArgumentException("Destination array is not long enough.");
            int count = _count;
            Entry[] entries = _entries;
            for (int i = 0; i < count; i++)
            {
                if (entries[i].next >= -1)
                    array[arrayIndex++] = new KeyValuePair<TKey, TValue>(entries[i].key, entries[i].value);
            }
        }

        bool ICollection<KeyValuePair<TKey, TValue>>.Remove(KeyValuePair<TKey, TValue> item)
        {
            int i = FindValue(item.Key);
            if (i >= 0 && CompilerIntrinsics.GenericEquals(_entries[i].value, item.Value))
            {
                Remove(item.Key);
                return true;
            }
            return false;
        }

        internal unsafe ref TValue GetValueRefOrNullRefInternal(TKey key)
        {
            int i = FindValue(key);
            if (i >= 0) return ref _entries[i].value;
            return ref Unsafe.NullRef<TValue>();
        }

        internal ref TValue GetValueRefOrAddDefaultInternal(TKey key, out bool exists)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));

            if (_buckets == null)
                Initialize(0);

            uint hashCode = HashKey(key);
            int bucket = (int)(hashCode % (uint)_buckets.Length);
            int i = _buckets[bucket] - 1;
            while ((uint)i < (uint)_entries.Length)
            {
                if (_entries[i].hashCode == hashCode && EqualsKey(_entries[i].key, key))
                {
                    exists = true;
                    return ref _entries[i].value;
                }
                i = _entries[i].next;
            }

            int index;
            if (_freeCount > 0)
            {
                index = _freeList;
                _freeList = StartOfFreeList - _entries[_freeList].next;
                _freeCount--;
            }
            else
            {
                int count = _count;
                if (count == _entries.Length)
                {
                    Resize();
                    bucket = (int)(hashCode % (uint)_buckets.Length);
                }
                index = count;
                _count = count + 1;
            }

            ref Entry entry = ref _entries[index];
            entry.hashCode = hashCode;
            entry.next = _buckets[bucket] - 1;
            entry.key = key;
            entry.value = default(TValue);
            _buckets[bucket] = index + 1;
            _version++;
            exists = false;
            return ref entry.value;
        }

        public struct Enumerator : IEnumerator<KeyValuePair<TKey, TValue>>
        {
            private readonly Dictionary<TKey, TValue> _dict;
            private readonly int _version;
            private int _index;
            private KeyValuePair<TKey, TValue> _current;

            internal Enumerator(Dictionary<TKey, TValue> dict)
            {
                _dict = dict;
                _version = dict._version;
                _index = 0;
                _current = default;
            }

            public KeyValuePair<TKey, TValue> Current => _current;
            object IEnumerator.Current
            {
                get
                {
                    if (_index == 0 || _index > _dict._count)
                        throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                    return _current;
                }
            }

            public bool MoveNext()
            {
                if (_version != _dict._version)
                    throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");

                while ((uint)_index < (uint)_dict._count)
                {
                    ref Entry entry = ref _dict._entries[_index++];
                    if (entry.next >= -1)
                    {
                        _current = new KeyValuePair<TKey, TValue>(entry.key, entry.value);
                        return true;
                    }
                }
                _index = _dict._count + 1;
                _current = default;
                return false;
            }

            public void Reset()
            {
                if (_version != _dict._version)
                    throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                _index = 0;
                _current = default;
            }

            public void Dispose() { }
        }

        private sealed class EmptyEnumerator<T> : IEnumerator<T>
        {
            public static readonly EmptyEnumerator<T> Instance = new EmptyEnumerator<T>();
            private EmptyEnumerator() { }
            public T Current => throw new InvalidOperationException("Enumeration has either not started or has already finished.");
            object IEnumerator.Current => Current;
            public bool MoveNext() => false;
            public void Reset() { }
            public void Dispose() { }
        }

        private sealed class RefEnumerator : IEnumerator<KeyValuePair<TKey, TValue>>
        {
            private readonly Dictionary<TKey, TValue> _dict;
            private readonly int _version;
            private int _index;
            private KeyValuePair<TKey, TValue> _current;

            public RefEnumerator(Dictionary<TKey, TValue> dict)
            {
                _dict = dict;
                _version = dict._version;
                _index = 0;
                _current = default;
            }

            public KeyValuePair<TKey, TValue> Current => _current;
            object IEnumerator.Current
            {
                get
                {
                    if (_index == 0 || _index > _dict._count)
                        throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                    return _current;
                }
            }

            public bool MoveNext()
            {
                if (_version != _dict._version)
                    throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");

                while ((uint)_index < (uint)_dict._count)
                {
                    ref Entry entry = ref _dict._entries[_index++];
                    if (entry.next >= -1)
                    {
                        _current = new KeyValuePair<TKey, TValue>(entry.key, entry.value);
                        return true;
                    }
                }
                _index = _dict._count + 1;
                _current = default;
                return false;
            }

            public void Reset()
            {
                if (_version != -1 && _version != _dict._version)
                    throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                _index = 0;
                _current = default;
            }

            public void Dispose() { }
        }

        public sealed class KeyCollection : ICollection<TKey>, IReadOnlyCollection<TKey>, ICollection
        {
            private readonly Dictionary<TKey, TValue> _dict;
            public KeyCollection(Dictionary<TKey, TValue> dictionary)
            {
                if (dictionary == null) throw new ArgumentNullException(nameof(dictionary));
                _dict = dictionary;
            }
            public int Count => _dict.Count;
            bool ICollection.IsSynchronized => false;
            object ICollection.SyncRoot => ((ICollection)_dict).SyncRoot;
            void ICollection.CopyTo(Array array, int index)
            {
                if (array == null) throw new ArgumentNullException(nameof(array));
                if (array is TKey[] typed)
                {
                    CopyTo(typed, index);
                    return;
                }
                if (array is object[] objects)
                {
                    if ((uint)index > (uint)objects.Length) throw new ArgumentOutOfRangeException(nameof(index));
                    if (objects.Length - index < _dict.Count) throw new ArgumentException("Destination array is not long enough.");
                    int count = _dict._count;
                    Entry[] entries = _dict._entries;
                    for (int i = 0; i < count; i++)
                    {
                        if (entries[i].next >= -1) objects[index++] = entries[i].key;
                    }
                    return;
                }
                throw new ArgumentException("Target array type is not compatible with the type of items in the collection.", nameof(array));
            }
            bool ICollection<TKey>.IsReadOnly => true;
            void ICollection<TKey>.Add(TKey item) => throw new NotSupportedException("Mutating a key collection derived from a dictionary is not allowed.");
            void ICollection<TKey>.Clear() => throw new NotSupportedException("Mutating a key collection derived from a dictionary is not allowed.");
            bool ICollection<TKey>.Contains(TKey item) => _dict.ContainsKey(item);
            bool ICollection<TKey>.Remove(TKey item) => throw new NotSupportedException("Mutating a key collection derived from a dictionary is not allowed.");
            public void CopyTo(TKey[] array, int index)
            {
                if (array == null) throw new ArgumentNullException(nameof(array));
                if ((uint)index > (uint)array.Length) throw new ArgumentOutOfRangeException(nameof(index));
                if (array.Length - index < _dict.Count) throw new ArgumentException("Destination array is not long enough.");
                int count = _dict._count;
                Entry[] entries = _dict._entries;
                for (int i = 0; i < count; i++)
                {
                    if (entries[i].next >= -1) array[index++] = entries[i].key;
                }
            }
            public Enumerator GetEnumerator() => new Enumerator(_dict);
            IEnumerator<TKey> IEnumerable<TKey>.GetEnumerator()
                => Count == 0 ? EmptyEnumerator<TKey>.Instance : new RefEnumerator(_dict);
            IEnumerator IEnumerable.GetEnumerator()
                => ((IEnumerable<TKey>)this).GetEnumerator();

            public struct Enumerator : IEnumerator<TKey>
            {
                private readonly Dictionary<TKey, TValue> _dict;
                private readonly int _version;
                private int _index;
                private TKey _current;

                internal Enumerator(Dictionary<TKey, TValue> d)
                {
                    _dict = d;
                    _version = d._version;
                    _index = 0;
                    _current = default;
                }

                public TKey Current => _current;
                object IEnumerator.Current
                {
                    get
                    {
                        if (_index == 0 || _index > _dict._count)
                            throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                        return _current;
                    }
                }

                public bool MoveNext()
                {
                    if (_version != _dict._version)
                        throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");

                    while ((uint)_index < (uint)_dict._count)
                    {
                        ref Entry entry = ref _dict._entries[_index++];
                        if (entry.next >= -1)
                        {
                            _current = entry.key;
                            return true;
                        }
                    }
                    _index = _dict._count + 1;
                    _current = default;
                    return false;
                }

                public void Reset()
                {
                    if (_version != _dict._version)
                        throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                    _index = 0;
                    _current = default;
                }

                public void Dispose() { }
            }

            private sealed class RefEnumerator : IEnumerator<TKey>
            {
                private readonly Dictionary<TKey, TValue> _dict;
                private readonly int _version;
                private int _index;
                private TKey _current;

                public RefEnumerator(Dictionary<TKey, TValue> d)
                {
                    _dict = d;
                    _version = d._version;
                    _index = 0;
                    _current = default;
                }

                public TKey Current => _current;
                object IEnumerator.Current
                {
                    get
                    {
                        if (_index == 0 || _index > _dict._count)
                            throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                        return _current;
                    }
                }

                public bool MoveNext()
                {
                    if (_version != _dict._version)
                        throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");

                    while ((uint)_index < (uint)_dict._count)
                    {
                        ref Entry entry = ref _dict._entries[_index++];
                        if (entry.next >= -1)
                        {
                            _current = entry.key;
                            return true;
                        }
                    }
                    _index = _dict._count + 1;
                    _current = default;
                    return false;
                }

                public void Reset()
                {
                    if (_version != _dict._version)
                        throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                    _index = 0;
                    _current = default;
                }

                public void Dispose() { }
            }
        }

        public sealed class ValueCollection : ICollection<TValue>, IReadOnlyCollection<TValue>, ICollection
        {
            private readonly Dictionary<TKey, TValue> _dict;
            public ValueCollection(Dictionary<TKey, TValue> dictionary)
            {
                if (dictionary == null) throw new ArgumentNullException(nameof(dictionary));
                _dict = dictionary;
            }
            public int Count => _dict.Count;
            bool ICollection.IsSynchronized => false;
            object ICollection.SyncRoot => ((ICollection)_dict).SyncRoot;
            void ICollection.CopyTo(Array array, int index)
            {
                if (array == null) throw new ArgumentNullException(nameof(array));
                if (array is TValue[] typed)
                {
                    CopyTo(typed, index);
                    return;
                }
                if (array is object[] objects)
                {
                    if ((uint)index > (uint)objects.Length) throw new ArgumentOutOfRangeException(nameof(index));
                    if (objects.Length - index < _dict.Count) throw new ArgumentException("Destination array is not long enough.");
                    int count = _dict._count;
                    Entry[] entries = _dict._entries;
                    for (int i = 0; i < count; i++)
                    {
                        if (entries[i].next >= -1) objects[index++] = entries[i].value;
                    }
                    return;
                }
                throw new ArgumentException("Target array type is not compatible with the type of items in the collection.", nameof(array));
            }
            bool ICollection<TValue>.IsReadOnly => true;
            void ICollection<TValue>.Add(TValue item) => throw new NotSupportedException("Mutating a value collection derived from a dictionary is not allowed.");
            void ICollection<TValue>.Clear() => throw new NotSupportedException("Mutating a value collection derived from a dictionary is not allowed.");
            bool ICollection<TValue>.Contains(TValue item) => _dict.ContainsValue(item);
            bool ICollection<TValue>.Remove(TValue item) => throw new NotSupportedException("Mutating a value collection derived from a dictionary is not allowed.");
            public void CopyTo(TValue[] array, int index)
            {
                if (array == null) throw new ArgumentNullException(nameof(array));
                if ((uint)index > (uint)array.Length) throw new ArgumentOutOfRangeException(nameof(index));
                if (array.Length - index < _dict.Count) throw new ArgumentException("Destination array is not long enough.");
                int count = _dict._count;
                Entry[] entries = _dict._entries;
                for (int i = 0; i < count; i++)
                {
                    if (entries[i].next >= -1) array[index++] = entries[i].value;
                }
            }
            public Enumerator GetEnumerator() => new Enumerator(_dict);
            IEnumerator<TValue> IEnumerable<TValue>.GetEnumerator()
                => Count == 0 ? EmptyEnumerator<TValue>.Instance : new RefEnumerator(_dict);
            IEnumerator IEnumerable.GetEnumerator()
                => ((IEnumerable<TValue>)this).GetEnumerator();

            public struct Enumerator : IEnumerator<TValue>
            {
                private readonly Dictionary<TKey, TValue> _dict;
                private readonly int _version;
                private int _index;
                private TValue _current;

                internal Enumerator(Dictionary<TKey, TValue> d)
                {
                    _dict = d;
                    _version = d._version;
                    _index = 0;
                    _current = default;
                }

                public TValue Current => _current;
                object IEnumerator.Current
                {
                    get
                    {
                        if (_index == 0 || _index > _dict._count)
                            throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                        return _current;
                    }
                }

                public bool MoveNext()
                {
                    if (_version != _dict._version)
                        throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");

                    while ((uint)_index < (uint)_dict._count)
                    {
                        ref Entry entry = ref _dict._entries[_index++];
                        if (entry.next >= -1)
                        {
                            _current = entry.value;
                            return true;
                        }
                    }
                    _index = _dict._count + 1;
                    _current = default;
                    return false;
                }

                public void Reset()
                {
                    if (_version != _dict._version)
                        throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                    _index = 0;
                    _current = default;
                }

                public void Dispose() { }
            }

            private sealed class RefEnumerator : IEnumerator<TValue>
            {
                private readonly Dictionary<TKey, TValue> _dict;
                private readonly int _version;
                private int _index;
                private TValue _current;

                public RefEnumerator(Dictionary<TKey, TValue> d)
                {
                    _dict = d;
                    _version = d._version;
                    _index = 0;
                    _current = default;
                }

                public TValue Current => _current;
                object IEnumerator.Current
                {
                    get
                    {
                        if (_index == 0 || _index > _dict._count)
                            throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                        return _current;
                    }
                }

                public bool MoveNext()
                {
                    if (_version != _dict._version)
                        throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");

                    while ((uint)_index < (uint)_dict._count)
                    {
                        ref Entry entry = ref _dict._entries[_index++];
                        if (entry.next >= -1)
                        {
                            _current = entry.value;
                            return true;
                        }
                    }
                    _index = _dict._count + 1;
                    _current = default;
                    return false;
                }

                public void Reset()
                {
                    if (_version != _dict._version)
                        throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                    _index = 0;
                    _current = default;
                }

                public void Dispose() { }
            }
        }
    }
}
