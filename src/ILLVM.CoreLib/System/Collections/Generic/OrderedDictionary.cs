using System.Collections;

namespace System.Collections.Generic
{
    /// <summary>
    /// 保持插入顺序的泛型字典（对齐 .NET 11 System.Collections.Generic.OrderedDictionary&lt;TKey, TValue&gt;）。
    /// 哈希桶 + 按插入序紧凑排列条目；删除与中间插入保持既有顺序，枚举受版本号保护。
    /// </summary>
    public class OrderedDictionary<TKey, TValue> :
        IDictionary<TKey, TValue>, IReadOnlyDictionary<TKey, TValue>,
        IList<KeyValuePair<TKey, TValue>>, IReadOnlyList<KeyValuePair<TKey, TValue>>,
        ICollection, IList
    {
        private struct Entry
        {
            public int HashCode;
            public int Next;
            public TKey Key;
            public TValue Value;
        }

        private IEqualityComparer<TKey> _comparer;
        private int[] _buckets;
        private Entry[] _entries;
        private int _count;
        private int _version;

        public OrderedDictionary() : this(0, null) { }
        public OrderedDictionary(int capacity) : this(capacity, null) { }
        public OrderedDictionary(IEqualityComparer<TKey> comparer) : this(0, comparer) { }
        public OrderedDictionary(int capacity, IEqualityComparer<TKey> comparer)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException("capacity");
            if (capacity > 0) Resize(HashHelpers.GetPrime(capacity));
            if (comparer != null && !object.ReferenceEquals(comparer, EqualityComparer<TKey>.Default))
                _comparer = comparer;
        }
        public OrderedDictionary(IDictionary<TKey, TValue> dictionary) : this(dictionary, null) { }
        public OrderedDictionary(IDictionary<TKey, TValue> dictionary, IEqualityComparer<TKey> comparer)
            : this(dictionary != null ? dictionary.Count : 0, comparer)
        {
            if (dictionary == null) throw new ArgumentNullException("dictionary");
            AddRange(dictionary);
        }
        public OrderedDictionary(IEnumerable<KeyValuePair<TKey, TValue>> collection) : this(collection, null) { }
        public OrderedDictionary(IEnumerable<KeyValuePair<TKey, TValue>> collection, IEqualityComparer<TKey> comparer)
            : this(collection is ICollection<KeyValuePair<TKey, TValue>> ? ((ICollection<KeyValuePair<TKey, TValue>>)collection).Count : 0, comparer)
        {
            if (collection == null) throw new ArgumentNullException("collection");
            AddRange(collection);
        }

        private void AddRange(IEnumerable<KeyValuePair<TKey, TValue>> collection)
        {
            if (collection is KeyValuePair<TKey, TValue>[] array)
            {
                for (int i = 0; i < array.Length; i++) Add(array[i].Key, array[i].Value);
            }
            else
            {
                using var e = collection.GetEnumerator();
                while (e.MoveNext()) Add(e.Current.Key, e.Current.Value);
            }
        }

        private IEqualityComparer<TKey> EffectiveComparer => _comparer ?? EqualityComparer<TKey>.Default;

        public int Capacity => _entries != null ? _entries.Length : 0;
        public IEqualityComparer<TKey> Comparer => EffectiveComparer;
        public int Count => _count;
        public KeyCollection Keys => new KeyCollection(this);
        public ValueCollection Values => new ValueCollection(this);

        ICollection<TKey> IDictionary<TKey, TValue>.Keys => Keys;
        ICollection<TValue> IDictionary<TKey, TValue>.Values => Values;
        IEnumerable<TKey> IReadOnlyDictionary<TKey, TValue>.Keys => Keys;
        IEnumerable<TValue> IReadOnlyDictionary<TKey, TValue>.Values => Values;
        bool ICollection<KeyValuePair<TKey, TValue>>.IsReadOnly => false;
        bool IList.IsReadOnly => false;
        bool IList.IsFixedSize => false;
        bool ICollection.IsSynchronized => false;
        object ICollection.SyncRoot => this;

        public int EnsureCapacity(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException("capacity");
            if (Capacity < capacity)
            {
                if (_buckets == null)
                    Resize(HashHelpers.GetPrime(capacity));
                else
                    Resize(HashHelpers.GetPrime(capacity));
            }
            return Capacity;
        }

        public void TrimExcess() => TrimExcess(_count);

        public void TrimExcess(int capacity)
        {
            if (capacity < _count) throw new ArgumentOutOfRangeException("capacity");
            int currentCapacity = Capacity;
            capacity = HashHelpers.GetPrime(capacity);
            if (capacity < currentCapacity) Resize(capacity);
        }

        public bool TryAdd(TKey key, TValue value)
        {
            if (key == null) throw new ArgumentNullException("key");
            int index;
            return TryInsert(-1, key, value, false, out index);
        }

        public bool TryAdd(TKey key, TValue value, out int index)
        {
            if (key == null) throw new ArgumentNullException("key");
            return TryInsert(-1, key, value, false, out index);
        }

        public bool Remove(TKey key, out TValue value)
        {
            if (key == null) throw new ArgumentNullException("key");
            int index = IndexOfKey(key);
            if (index >= 0)
            {
                value = _entries[index].Value;
                RemoveAt(index);
                return true;
            }
            value = default(TValue);
            return false;
        }

        public void SetAt(int index, TKey key, TValue value)
        {
            if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException("index");
            if (key == null) throw new ArgumentNullException("key");
            int existing = IndexOfKey(key);
            if (existing >= 0 && existing != index)
                throw new ArgumentException("An item with the same key has already been added.", "key");
            _entries[index].Key = key;
            _entries[index].Value = value;
            _entries[index].HashCode = EffectiveComparer.GetHashCode(key);
            _version++;
            RebuildBuckets();
        }

        public void SetAt(int index, TValue value)
        {
            if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException("index");
            _entries[index].Value = value;
            _version++;
        }

        public void Insert(int index, TKey key, TValue value)
        {
            if ((uint)index > (uint)_count) throw new ArgumentOutOfRangeException("index");
            if (key == null) throw new ArgumentNullException("key");
            int outIndex;
            TryInsert(index, key, value, true, out outIndex);
        }

        public int IndexOf(TKey key)
        {
            if (key == null) throw new ArgumentNullException("key");
            return IndexOfKey(key);
        }

        public bool ContainsKey(TKey key) => IndexOf(key) >= 0;

        public bool ContainsValue(TValue value)
        {
            EqualityComparer<TValue> comparer = EqualityComparer<TValue>.Default;
            for (int i = 0; i < _count; i++)
            {
                if (comparer.Equals(value, _entries[i].Value)) return true;
            }
            return false;
        }

        public TValue this[TKey key]
        {
            get
            {
                if (key == null) throw new ArgumentNullException("key");
                int index = IndexOfKey(key);
                if (index < 0) throw new KeyNotFoundException();
                return _entries[index].Value;
            }
            set
            {
                if (key == null) throw new ArgumentNullException("key");
                int index = IndexOfKey(key);
                if (index >= 0)
                {
                    _entries[index].Value = value;
                    return;
                }
                int outIndex;
                TryInsert(-1, key, value, false, out outIndex);
            }
        }

        public void Add(TKey key, TValue value)
        {
            if (key == null) throw new ArgumentNullException("key");
            int outIndex;
            TryInsert(-1, key, value, true, out outIndex);
        }

        public bool TryGetValue(TKey key, out TValue value)
        {
            if (key == null) throw new ArgumentNullException("key");
            int index = IndexOfKey(key);
            if (index >= 0) { value = _entries[index].Value; return true; }
            value = default(TValue);
            return false;
        }

        public bool TryGetValue(TKey key, out TValue value, out int index)
        {
            if (key == null) throw new ArgumentNullException("key");
            index = IndexOfKey(key);
            if (index >= 0) { value = _entries[index].Value; return true; }
            value = default(TValue);
            return false;
        }

        public bool Remove(TKey key)
        {
            if (key == null) throw new ArgumentNullException("key");
            int index = IndexOfKey(key);
            if (index < 0) return false;
            RemoveAt(index);
            return true;
        }

        public void RemoveAt(int index)
        {
            if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException("index");
            _count--;
            if (index < _count)
            {
                for (int i = index; i < _count; i++) _entries[i] = _entries[i + 1];
            }
            _entries[_count] = default(Entry);
            _version++;
            if (_count > 0) RebuildBuckets();
            else ClearBuckets();
        }

        public void Clear()
        {
            if (_count != 0)
            {
                for (int i = 0; i < _count; i++) _entries[i] = default(Entry);
                _count = 0;
                _version++;
                ClearBuckets();
            }
        }

        public KeyValuePair<TKey, TValue> GetAt(int index)
        {
            if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException("index");
            return new KeyValuePair<TKey, TValue>(_entries[index].Key, _entries[index].Value);
        }

        KeyValuePair<TKey, TValue> IList<KeyValuePair<TKey, TValue>>.this[int index]
        {
            get => GetAt(index);
            set => SetAt(index, value.Key, value.Value);
        }

        KeyValuePair<TKey, TValue> IReadOnlyList<KeyValuePair<TKey, TValue>>.this[int index] => GetAt(index);

        object IList.this[int index]
        {
            get => GetAt(index);
            set
            {
                if (value == null) throw new ArgumentNullException("value");
                if (!(value is KeyValuePair<TKey, TValue>))
                    throw new ArgumentException("Wrong type.", "value");
                KeyValuePair<TKey, TValue> pair = (KeyValuePair<TKey, TValue>)value;
                SetAt(index, pair.Key, pair.Value);
            }
        }

        int IList<KeyValuePair<TKey, TValue>>.IndexOf(KeyValuePair<TKey, TValue> item)
        {
            if (item.Key == null) throw new ArgumentNullException("item");
            int index = IndexOfKey(item.Key);
            if (index >= 0 && EqualityComparer<TValue>.Default.Equals(item.Value, _entries[index].Value))
                return index;
            return -1;
        }

        void IList<KeyValuePair<TKey, TValue>>.Insert(int index, KeyValuePair<TKey, TValue> item)
            => Insert(index, item.Key, item.Value);

        void ICollection<KeyValuePair<TKey, TValue>>.Add(KeyValuePair<TKey, TValue> item)
            => Add(item.Key, item.Value);

        bool ICollection<KeyValuePair<TKey, TValue>>.Contains(KeyValuePair<TKey, TValue> item)
        {
            if (item.Key == null) throw new ArgumentNullException("item");
            int index = IndexOfKey(item.Key);
            return index >= 0 && EqualityComparer<TValue>.Default.Equals(_entries[index].Value, item.Value);
        }

        void ICollection<KeyValuePair<TKey, TValue>>.CopyTo(KeyValuePair<TKey, TValue>[] array, int arrayIndex)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (arrayIndex < 0) throw new ArgumentOutOfRangeException("arrayIndex");
            if (array.Length - arrayIndex < _count)
                throw new ArgumentException("Destination array is not long enough to copy all the items in the collection. Check array index and length.");
            for (int i = 0; i < _count; i++)
                array[arrayIndex + i] = new KeyValuePair<TKey, TValue>(_entries[i].Key, _entries[i].Value);
        }

        bool ICollection<KeyValuePair<TKey, TValue>>.Remove(KeyValuePair<TKey, TValue> item)
        {
            if (item.Key == null) throw new ArgumentNullException("item");
            int index = IndexOfKey(item.Key);
            if (index < 0 || !EqualityComparer<TValue>.Default.Equals(_entries[index].Value, item.Value)) return false;
            RemoveAt(index);
            return true;
        }

        void ICollection.CopyTo(Array array, int index)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (array.Rank != 1) throw new ArgumentException("Only single dimensional arrays are supported for the requested action.", "array");
            if (array.GetLowerBound(0) != 0) throw new ArgumentException("The lower bound of target array must be zero.", "array");
            if (index < 0) throw new ArgumentOutOfRangeException("index");
            if (array.Length - index < _count)
                throw new ArgumentException("Destination array is not long enough to copy all the items in the collection. Check array index and length.");
            if (array is KeyValuePair<TKey, TValue>[] pairs)
            {
                ((ICollection<KeyValuePair<TKey, TValue>>)this).CopyTo(pairs, index);
            }
            else if (array is object[] objs)
            {
                for (int i = 0; i < _count; i++)
                    objs[index + i] = new KeyValuePair<TKey, TValue>(_entries[i].Key, _entries[i].Value);
            }
            else
            {
                throw new ArgumentException("Target array type is not compatible with the type of items in the collection.", "array");
            }
        }

        int IList.Add(object value)
        {
            if (!(value is KeyValuePair<TKey, TValue>))
                throw new ArgumentException("Wrong type.", "value");
            KeyValuePair<TKey, TValue> pair = (KeyValuePair<TKey, TValue>)value;
            Add(pair.Key, pair.Value);
            return _count - 1;
        }

        bool IList.Contains(object value)
        {
            if (value is KeyValuePair<TKey, TValue>)
            {
                KeyValuePair<TKey, TValue> pair = (KeyValuePair<TKey, TValue>)value;
                return ((ICollection<KeyValuePair<TKey, TValue>>)this).Contains(pair);
            }
            return false;
        }

        int IList.IndexOf(object value)
        {
            if (value is KeyValuePair<TKey, TValue>)
            {
                KeyValuePair<TKey, TValue> pair = (KeyValuePair<TKey, TValue>)value;
                return ((IList<KeyValuePair<TKey, TValue>>)this).IndexOf(pair);
            }
            return -1;
        }

        void IList.Insert(int index, object value)
        {
            if (!(value is KeyValuePair<TKey, TValue>))
                throw new ArgumentException("Wrong type.", "value");
            KeyValuePair<TKey, TValue> pair = (KeyValuePair<TKey, TValue>)value;
            Insert(index, pair.Key, pair.Value);
        }

        void IList.Remove(object value)
        {
            if (value is KeyValuePair<TKey, TValue>)
            {
                KeyValuePair<TKey, TValue> pair = (KeyValuePair<TKey, TValue>)value;
                ((ICollection<KeyValuePair<TKey, TValue>>)this).Remove(pair);
            }
        }

        public Enumerator GetEnumerator() => new Enumerator(this);

        IEnumerator<KeyValuePair<TKey, TValue>> IEnumerable<KeyValuePair<TKey, TValue>>.GetEnumerator()
        {
            if (_count == 0) return EmptyEnumerator.Instance;
            return GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            if (_count == 0) return EmptyEnumerator.Instance;
            return GetEnumerator();
        }

        private bool TryInsert(int index, TKey key, TValue value, bool throwOnExisting, out int outIndex)
        {
            int existing = IndexOfKey(key);
            if (existing >= 0)
            {
                outIndex = existing;
                if (throwOnExisting)
                    throw new ArgumentException("An item with the same key has already been added.", "key");
                return false;
            }

            if (_buckets == null) Resize(HashHelpers.GetPrime(0));
            if (_entries.Length == _count) Resize(HashHelpers.ExpandPrime(_entries.Length));

            int insertIndex = index < 0 || index > _count ? _count : index;
            int oldCount = _count;
            if (insertIndex < oldCount)
            {
                for (int i = oldCount; i > insertIndex; i--) _entries[i] = _entries[i - 1];
            }

            int hashCode = EffectiveComparer.GetHashCode(key);
            _entries[insertIndex].HashCode = hashCode;
            _entries[insertIndex].Key = key;
            _entries[insertIndex].Value = value;
            _entries[insertIndex].Next = 0;
            _count++;
            _version++;

            if (insertIndex == oldCount)
            {
                int bucket = (hashCode & 0x7FFFFFFF) % _buckets.Length;
                _entries[insertIndex].Next = _buckets[bucket];
                _buckets[bucket] = insertIndex + 1;
            }
            else
            {
                RebuildBuckets();
            }

            outIndex = insertIndex;
            return true;
        }

        private int IndexOfKey(TKey key)
        {
            if (_buckets == null) return -1;
            IEqualityComparer<TKey> comparer = EffectiveComparer;
            int hashCode = comparer.GetHashCode(key);
            int bucket = (hashCode & 0x7FFFFFFF) % _buckets.Length;
            for (int i = _buckets[bucket]; i != 0; i = _entries[i - 1].Next)
            {
                if (_entries[i - 1].HashCode == hashCode && comparer.Equals(_entries[i - 1].Key, key))
                    return i - 1;
            }
            return -1;
        }

        private void Resize(int newSize)
        {
            int[] newBuckets = new int[newSize];
            Entry[] newEntries = new Entry[newSize];
            if (_entries != null)
            {
                for (int i = 0; i < _count; i++) newEntries[i] = _entries[i];
            }
            _buckets = newBuckets;
            _entries = newEntries;
            if (_count > 0) RebuildBuckets();
        }

        private void ClearBuckets()
        {
            if (_buckets == null) return;
            for (int i = 0; i < _buckets.Length; i++) _buckets[i] = 0;
        }

        private void RebuildBuckets()
        {
            if (_buckets == null) return;
            for (int i = 0; i < _buckets.Length; i++) _buckets[i] = 0;
            int len = _buckets.Length;
            for (int i = 0; i < _count; i++)
            {
                int bucket = (_entries[i].HashCode & 0x7FFFFFFF) % len;
                _entries[i].Next = _buckets[bucket];
                _buckets[bucket] = i + 1;
            }
        }

        private sealed class EmptyEnumerator : IEnumerator<KeyValuePair<TKey, TValue>>, IEnumerator, IDisposable
        {
            internal static readonly EmptyEnumerator Instance = new EmptyEnumerator();

            public KeyValuePair<TKey, TValue> Current => throw new InvalidOperationException("Enumeration has either not started or has already finished.");
            object IEnumerator.Current => Current;
            public bool MoveNext() => false;
            public void Reset() { }
            public void Dispose() { }
        }

        public struct Enumerator : IEnumerator<KeyValuePair<TKey, TValue>>, IEnumerator, IDisposable
        {
            private readonly OrderedDictionary<TKey, TValue> _dictionary;
            private readonly int _version;
            private int _index;
            private KeyValuePair<TKey, TValue> _current;

            internal Enumerator(OrderedDictionary<TKey, TValue> dictionary)
            {
                _dictionary = dictionary;
                _version = dictionary._version;
                _index = 0;
                _current = default(KeyValuePair<TKey, TValue>);
            }

            public KeyValuePair<TKey, TValue> Current => _current;
            object IEnumerator.Current => _current;

            public bool MoveNext()
            {
                if (_version != _dictionary._version)
                    throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                if (_index < _dictionary._count)
                {
                    Entry entry = _dictionary._entries[_index];
                    _current = new KeyValuePair<TKey, TValue>(entry.Key, entry.Value);
                    _index++;
                    return true;
                }
                _current = default(KeyValuePair<TKey, TValue>);
                return false;
            }

            public void Reset()
            {
                if (_version != _dictionary._version)
                    throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                _index = 0;
                _current = default(KeyValuePair<TKey, TValue>);
            }

            public void Dispose() { }
        }

        public sealed class KeyCollection : IList<TKey>, IReadOnlyList<TKey>, IList
        {
            private readonly OrderedDictionary<TKey, TValue> _dictionary;

            internal KeyCollection(OrderedDictionary<TKey, TValue> dictionary) { _dictionary = dictionary; }

            public int Count => _dictionary.Count;
            public TKey this[int index] => _dictionary.GetAt(index).Key;

            bool ICollection<TKey>.IsReadOnly => true;
            bool IList.IsReadOnly => true;
            bool IList.IsFixedSize => false;
            bool ICollection.IsSynchronized => false;
            object ICollection.SyncRoot => ((ICollection)_dictionary).SyncRoot;

            public bool Contains(TKey key) => _dictionary.ContainsKey(key);

            public void CopyTo(TKey[] array, int arrayIndex)
            {
                if (array == null) throw new ArgumentNullException("array");
                if (arrayIndex < 0) throw new ArgumentOutOfRangeException("arrayIndex");
                if (array.Length - arrayIndex < _dictionary._count)
                    throw new ArgumentException("Destination array is not long enough to copy all the items in the collection. Check array index and length.");
                for (int i = 0; i < _dictionary._count; i++)
                    array[arrayIndex + i] = _dictionary._entries[i].Key;
            }

            void ICollection.CopyTo(Array array, int index)
            {
                if (array == null) throw new ArgumentNullException("array");
                if (array.Rank != 1) throw new ArgumentException("Only single dimensional arrays are supported for the requested action.", "array");
                if (array.GetLowerBound(0) != 0) throw new ArgumentException("The lower bound of target array must be zero.", "array");
                if (index < 0) throw new ArgumentOutOfRangeException("index");
                if (array.Length - index < _dictionary._count)
                    throw new ArgumentException("Destination array is not long enough to copy all the items in the collection. Check array index and length.");
                if (array is TKey[] keys)
                {
                    CopyTo(keys, index);
                }
                else if (array is object[] objs)
                {
                    for (int i = 0; i < _dictionary._count; i++) objs[index + i] = _dictionary._entries[i].Key;
                }
                else
                {
                    throw new ArgumentException("Target array type is not compatible with the type of items in the collection.", "array");
                }
            }

            TKey IList<TKey>.this[int index]
            {
                get => _dictionary.GetAt(index).Key;
                set => throw new NotSupportedException();
            }

            TKey IReadOnlyList<TKey>.this[int index] => _dictionary.GetAt(index).Key;

            object IList.this[int index]
            {
                get => _dictionary.GetAt(index).Key;
                set => throw new NotSupportedException();
            }

            public Enumerator GetEnumerator() => new Enumerator(_dictionary);

            IEnumerator<TKey> IEnumerable<TKey>.GetEnumerator()
            {
                if (_dictionary._count == 0) return EmptyEnumerator.Instance;
                return GetEnumerator();
            }

            IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<TKey>)this).GetEnumerator();

            int IList<TKey>.IndexOf(TKey item) => _dictionary.IndexOf(item);
            bool IList.Contains(object value) => value is TKey && Contains((TKey)value);
            int IList.IndexOf(object value) => value is TKey ? _dictionary.IndexOf((TKey)value) : -1;

            void ICollection<TKey>.Add(TKey item) => throw new NotSupportedException();
            void ICollection<TKey>.Clear() => throw new NotSupportedException();
            void IList<TKey>.Insert(int index, TKey item) => throw new NotSupportedException();
            bool ICollection<TKey>.Remove(TKey item) => throw new NotSupportedException();
            void IList<TKey>.RemoveAt(int index) => throw new NotSupportedException();
            int IList.Add(object value) => throw new NotSupportedException();
            void IList.Clear() => throw new NotSupportedException();
            void IList.Insert(int index, object value) => throw new NotSupportedException();
            void IList.Remove(object value) => throw new NotSupportedException();
            void IList.RemoveAt(int index) => throw new NotSupportedException();

            private sealed class EmptyEnumerator : IEnumerator<TKey>, IEnumerator, IDisposable
            {
                internal static readonly EmptyEnumerator Instance = new EmptyEnumerator();

                public TKey Current => throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                object IEnumerator.Current => Current;
                public bool MoveNext() => false;
                public void Reset() { }
                public void Dispose() { }
            }

            public struct Enumerator : IEnumerator<TKey>, IEnumerator, IDisposable
            {
                private OrderedDictionary<TKey, TValue>.Enumerator _enumerator;

                internal Enumerator(OrderedDictionary<TKey, TValue> dictionary)
                {
                    _enumerator = dictionary.GetEnumerator();
                }

                public TKey Current => _enumerator.Current.Key;
                object IEnumerator.Current => Current;
                public bool MoveNext() => _enumerator.MoveNext();
                public void Reset() => _enumerator.Reset();
                public void Dispose() => _enumerator.Dispose();
            }
        }

        public sealed class ValueCollection : IList<TValue>, IReadOnlyList<TValue>, IList
        {
            private readonly OrderedDictionary<TKey, TValue> _dictionary;

            internal ValueCollection(OrderedDictionary<TKey, TValue> dictionary) { _dictionary = dictionary; }

            public int Count => _dictionary.Count;
            public TValue this[int index] => _dictionary.GetAt(index).Value;

            bool ICollection<TValue>.IsReadOnly => true;
            bool IList.IsReadOnly => true;
            bool IList.IsFixedSize => false;
            bool ICollection.IsSynchronized => false;
            object ICollection.SyncRoot => ((ICollection)_dictionary).SyncRoot;

            public bool Contains(TValue item) => _dictionary.ContainsValue(item);

            public void CopyTo(TValue[] array, int arrayIndex)
            {
                if (array == null) throw new ArgumentNullException("array");
                if (arrayIndex < 0) throw new ArgumentOutOfRangeException("arrayIndex");
                if (array.Length - arrayIndex < _dictionary._count)
                    throw new ArgumentException("Destination array is not long enough to copy all the items in the collection. Check array index and length.");
                for (int i = 0; i < _dictionary._count; i++)
                    array[arrayIndex + i] = _dictionary._entries[i].Value;
            }

            void ICollection.CopyTo(Array array, int index)
            {
                if (array == null) throw new ArgumentNullException("array");
                if (array.Rank != 1) throw new ArgumentException("Only single dimensional arrays are supported for the requested action.", "array");
                if (array.GetLowerBound(0) != 0) throw new ArgumentException("The lower bound of target array must be zero.", "array");
                if (index < 0) throw new ArgumentOutOfRangeException("index");
                if (array.Length - index < _dictionary._count)
                    throw new ArgumentException("Destination array is not long enough to copy all the items in the collection. Check array index and length.");
                if (array is TValue[] values)
                {
                    CopyTo(values, index);
                }
                else if (array is object[] objs)
                {
                    for (int i = 0; i < _dictionary._count; i++) objs[index + i] = _dictionary._entries[i].Value;
                }
                else
                {
                    throw new ArgumentException("Target array type is not compatible with the type of items in the collection.", "array");
                }
            }

            TValue IList<TValue>.this[int index]
            {
                get => _dictionary.GetAt(index).Value;
                set => throw new NotSupportedException();
            }

            TValue IReadOnlyList<TValue>.this[int index] => _dictionary.GetAt(index).Value;

            object IList.this[int index]
            {
                get => _dictionary.GetAt(index).Value;
                set => throw new NotSupportedException();
            }

            public Enumerator GetEnumerator() => new Enumerator(_dictionary);

            IEnumerator<TValue> IEnumerable<TValue>.GetEnumerator()
            {
                if (_dictionary._count == 0) return EmptyEnumerator.Instance;
                return GetEnumerator();
            }

            IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<TValue>)this).GetEnumerator();

            int IList<TValue>.IndexOf(TValue item)
            {
                EqualityComparer<TValue> comparer = EqualityComparer<TValue>.Default;
                for (int i = 0; i < _dictionary._count; i++)
                {
                    if (comparer.Equals(item, _dictionary._entries[i].Value)) return i;
                }
                return -1;
            }

            bool IList.Contains(object value)
            {
                if (value == null && default(TValue) == null) return _dictionary.ContainsValue(default(TValue));
                if (value is TValue) return _dictionary.ContainsValue((TValue)value);
                return false;
            }

            int IList.IndexOf(object value)
            {
                if (value == null && default(TValue) == null)
                {
                    EqualityComparer<TValue> comparer = EqualityComparer<TValue>.Default;
                    for (int i = 0; i < _dictionary._count; i++)
                        if (comparer.Equals(default(TValue), _dictionary._entries[i].Value)) return i;
                    return -1;
                }
                if (value is TValue) return ((IList<TValue>)this).IndexOf((TValue)value);
                return -1;
            }

            void ICollection<TValue>.Add(TValue item) => throw new NotSupportedException();
            void ICollection<TValue>.Clear() => throw new NotSupportedException();
            void IList<TValue>.Insert(int index, TValue item) => throw new NotSupportedException();
            bool ICollection<TValue>.Remove(TValue item) => throw new NotSupportedException();
            void IList<TValue>.RemoveAt(int index) => throw new NotSupportedException();
            int IList.Add(object value) => throw new NotSupportedException();
            void IList.Clear() => throw new NotSupportedException();
            void IList.Insert(int index, object value) => throw new NotSupportedException();
            void IList.Remove(object value) => throw new NotSupportedException();
            void IList.RemoveAt(int index) => throw new NotSupportedException();

            private sealed class EmptyEnumerator : IEnumerator<TValue>, IEnumerator, IDisposable
            {
                internal static readonly EmptyEnumerator Instance = new EmptyEnumerator();

                public TValue Current => throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                object IEnumerator.Current => Current;
                public bool MoveNext() => false;
                public void Reset() { }
                public void Dispose() { }
            }

            public struct Enumerator : IEnumerator<TValue>, IEnumerator, IDisposable
            {
                private OrderedDictionary<TKey, TValue>.Enumerator _enumerator;

                internal Enumerator(OrderedDictionary<TKey, TValue> dictionary)
                {
                    _enumerator = dictionary.GetEnumerator();
                }

                public TValue Current => _enumerator.Current.Value;
                object IEnumerator.Current => Current;
                public bool MoveNext() => _enumerator.MoveNext();
                public void Reset() => _enumerator.Reset();
                public void Dispose() => _enumerator.Dispose();
            }
        }
    }
}
