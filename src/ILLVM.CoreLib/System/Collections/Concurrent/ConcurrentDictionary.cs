using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;

namespace System.Collections.Concurrent
{
    /// <summary>
    /// 线程安全的键值对哈希字典（100% 对齐 System.Collections.Concurrent.ConcurrentDictionary&lt;TKey, TValue&gt;，零 GC、全 ARC 托管）。
    /// </summary>
    public class ConcurrentDictionary<TKey, TValue> : IDictionary<TKey, TValue>, ICollection<KeyValuePair<TKey, TValue>>, IReadOnlyDictionary<TKey, TValue>, ICollection, IEnumerable<KeyValuePair<TKey, TValue>>
    {
        private readonly Lock _lock = new Lock();
        private readonly IEqualityComparer<TKey> _comparer;
        private TKey[] _keys;
        private TValue[] _values;
        private byte[] _states; // 0 = empty, 1 = occupied, 2 = tombstone
        private int _count;
        private int _used;

        public ConcurrentDictionary() : this(Environment.ProcessorCount, 31, null) { }

        public ConcurrentDictionary(int concurrencyLevel, int capacity)
            : this(concurrencyLevel, capacity, null) { }

        public ConcurrentDictionary(IEqualityComparer<TKey> comparer)
            : this(Environment.ProcessorCount, 31, comparer) { }

        public ConcurrentDictionary(IEnumerable<KeyValuePair<TKey, TValue>> collection)
            : this(Environment.ProcessorCount, collection, null) { }

        public ConcurrentDictionary(IEnumerable<KeyValuePair<TKey, TValue>> collection, IEqualityComparer<TKey> comparer)
            : this(Environment.ProcessorCount, collection, comparer) { }

        public ConcurrentDictionary(int concurrencyLevel, IEnumerable<KeyValuePair<TKey, TValue>> collection, IEqualityComparer<TKey> comparer)
            : this(concurrencyLevel, 31, comparer)
        {
            if (collection == null) throw new ArgumentNullException("collection");
            using var e = collection.GetEnumerator();
            while (e.MoveNext())
            {
                if (!TryAdd(e.Current.Key, e.Current.Value))
                    throw new ArgumentException("The source argument contains duplicate keys.");
            }
        }

        public ConcurrentDictionary(int concurrencyLevel, int capacity, IEqualityComparer<TKey> comparer)
        {
            if (concurrencyLevel < 1 && concurrencyLevel != -1) throw new ArgumentOutOfRangeException("concurrencyLevel");
            if (capacity < 0) throw new ArgumentOutOfRangeException("capacity");
            _comparer = comparer ?? EqualityComparer<TKey>.Default;
            int cap = 16;
            while (cap < capacity) cap <<= 1;
            Init(cap);
        }

        private void Init(int cap)
        {
            _keys = new TKey[cap];
            _values = new TValue[cap];
            _states = new byte[cap];
            _count = 0;
            _used = 0;
        }

        private int HashKey(TKey key)
            => _comparer != null ? _comparer.GetHashCode(key) : CompilerIntrinsics.GenericGetHashCode(key);

        private bool EqualsKey(TKey a, TKey b)
            => _comparer != null ? _comparer.Equals(a, b) : CompilerIntrinsics.GenericEquals(a, b);

        public IEqualityComparer<TKey> Comparer => _comparer;

        public int Count
        {
            get
            {
                _lock.Enter();
                try { return _count; }
                finally { _lock.Exit(); }
            }
        }

        public bool IsEmpty => Count == 0;

        public TValue this[TKey key]
        {
            get
            {
                if (key == null) throw new ArgumentNullException("key");
                if (!TryGetValue(key, out TValue value))
                    throw new KeyNotFoundException("The given key was not present in the dictionary.");
                return value;
            }
            set
            {
                if (key == null) throw new ArgumentNullException("key");
                _lock.Enter();
                try { InsertInternal(key, value, overwrite: true); }
                finally { _lock.Exit(); }
            }
        }

        IEnumerable<TKey> IReadOnlyDictionary<TKey, TValue>.Keys => Keys;
        IEnumerable<TValue> IReadOnlyDictionary<TKey, TValue>.Values => Values;

        public ICollection<TKey> Keys
        {
            get
            {
                _lock.Enter();
                try
                {
                    TKey[] arr = new TKey[_count];
                    int pos = 0;
                    for (int i = 0; i < _keys.Length; i++)
                    {
                        if (_states[i] == 1) arr[pos++] = _keys[i];
                    }
                    return new SnapshotReadOnlyCollection<TKey>(arr);
                }
                finally { _lock.Exit(); }
            }
        }

        public ICollection<TValue> Values
        {
            get
            {
                _lock.Enter();
                try
                {
                    TValue[] arr = new TValue[_count];
                    int pos = 0;
                    for (int i = 0; i < _values.Length; i++)
                    {
                        if (_states[i] == 1) arr[pos++] = _values[i];
                    }
                    return new SnapshotReadOnlyCollection<TValue>(arr);
                }
                finally { _lock.Exit(); }
            }
        }

        public bool ContainsKey(TKey key)
        {
            if (key == null) throw new ArgumentNullException("key");
            _lock.Enter();
            try { return FindSlot(key) >= 0; }
            finally { _lock.Exit(); }
        }

        public bool TryAdd(TKey key, TValue value)
        {
            if (key == null) throw new ArgumentNullException("key");
            _lock.Enter();
            try { return InsertInternal(key, value, overwrite: false); }
            finally { _lock.Exit(); }
        }

        public bool TryGetValue(TKey key, out TValue value)
        {
            if (key == null) throw new ArgumentNullException("key");
            _lock.Enter();
            try
            {
                int slot = FindSlot(key);
                if (slot >= 0)
                {
                    value = _values[slot];
                    return true;
                }
                value = default(TValue);
                return false;
            }
            finally { _lock.Exit(); }
        }

        public bool TryRemove(TKey key, out TValue value)
        {
            if (key == null) throw new ArgumentNullException("key");
            _lock.Enter();
            try
            {
                int slot = FindSlot(key);
                if (slot < 0)
                {
                    value = default(TValue);
                    return false;
                }
                value = _values[slot];
                _keys[slot] = default(TKey);
                _values[slot] = default(TValue);
                _states[slot] = 2;
                _count--;
                return true;
            }
            finally { _lock.Exit(); }
        }

        public bool TryRemove(KeyValuePair<TKey, TValue> item)
        {
            if (item.Key == null) throw new ArgumentNullException("item");
            _lock.Enter();
            try
            {
                int slot = FindSlot(item.Key);
                if (slot < 0) return false;
                if (!CompilerIntrinsics.GenericEquals(_values[slot], item.Value)) return false;
                _keys[slot] = default(TKey);
                _values[slot] = default(TValue);
                _states[slot] = 2;
                _count--;
                return true;
            }
            finally { _lock.Exit(); }
        }

        public bool TryUpdate(TKey key, TValue newValue, TValue comparisonValue)
        {
            if (key == null) throw new ArgumentNullException("key");
            _lock.Enter();
            try
            {
                int slot = FindSlot(key);
                if (slot < 0) return false;
                if (!CompilerIntrinsics.GenericEquals(_values[slot], comparisonValue)) return false;
                _values[slot] = newValue;
                return true;
            }
            finally { _lock.Exit(); }
        }

        public TValue GetOrAdd(TKey key, TValue value)
        {
            if (key == null) throw new ArgumentNullException("key");
            _lock.Enter();
            try
            {
                int slot = FindSlot(key);
                if (slot >= 0) return _values[slot];
                InsertInternal(key, value, overwrite: false);
                return value;
            }
            finally { _lock.Exit(); }
        }

        public TValue GetOrAdd(TKey key, Func<TKey, TValue> valueFactory)
        {
            if (key == null) throw new ArgumentNullException("key");
            if (valueFactory == null) throw new ArgumentNullException("valueFactory");
            if (TryGetValue(key, out TValue existing)) return existing;
            TValue created = valueFactory(key);
            return GetOrAdd(key, created);
        }

        public TValue GetOrAdd<TArg>(TKey key, Func<TKey, TArg, TValue> valueFactory, TArg factoryArgument)
        {
            if (key == null) throw new ArgumentNullException("key");
            if (valueFactory == null) throw new ArgumentNullException("valueFactory");
            if (TryGetValue(key, out TValue existing)) return existing;
            TValue created = valueFactory(key, factoryArgument);
            return GetOrAdd(key, created);
        }

        public TValue AddOrUpdate(TKey key, TValue addValue, Func<TKey, TValue, TValue> updateValueFactory)
        {
            if (key == null) throw new ArgumentNullException("key");
            if (updateValueFactory == null) throw new ArgumentNullException("updateValueFactory");
            while (true)
            {
                if (TryGetValue(key, out TValue oldValue))
                {
                    TValue newValue = updateValueFactory(key, oldValue);
                    if (TryUpdate(key, newValue, oldValue)) return newValue;
                }
                else
                {
                    if (TryAdd(key, addValue)) return addValue;
                }
            }
        }

        public TValue AddOrUpdate(TKey key, Func<TKey, TValue> addValueFactory, Func<TKey, TValue, TValue> updateValueFactory)
        {
            if (key == null) throw new ArgumentNullException("key");
            if (addValueFactory == null) throw new ArgumentNullException("addValueFactory");
            if (updateValueFactory == null) throw new ArgumentNullException("updateValueFactory");
            while (true)
            {
                if (TryGetValue(key, out TValue oldValue))
                {
                    TValue newValue = updateValueFactory(key, oldValue);
                    if (TryUpdate(key, newValue, oldValue)) return newValue;
                }
                else
                {
                    TValue addValue = addValueFactory(key);
                    if (TryAdd(key, addValue)) return addValue;
                }
            }
        }

        public TValue AddOrUpdate<TArg>(TKey key, Func<TKey, TArg, TValue> addValueFactory, Func<TKey, TValue, TArg, TValue> updateValueFactory, TArg factoryArgument)
        {
            if (key == null) throw new ArgumentNullException("key");
            if (addValueFactory == null) throw new ArgumentNullException("addValueFactory");
            if (updateValueFactory == null) throw new ArgumentNullException("updateValueFactory");
            while (true)
            {
                if (TryGetValue(key, out TValue oldValue))
                {
                    TValue newValue = updateValueFactory(key, oldValue, factoryArgument);
                    if (TryUpdate(key, newValue, oldValue)) return newValue;
                }
                else
                {
                    TValue addValue = addValueFactory(key, factoryArgument);
                    if (TryAdd(key, addValue)) return addValue;
                }
            }
        }

        public void Clear()
        {
            _lock.Enter();
            try
            {
                for (int i = 0; i < _keys.Length; i++)
                {
                    _keys[i] = default(TKey);
                    _values[i] = default(TValue);
                    _states[i] = 0;
                }
                _count = 0;
                _used = 0;
            }
            finally { _lock.Exit(); }
        }

        public KeyValuePair<TKey, TValue>[] ToArray()
        {
            _lock.Enter();
            try
            {
                KeyValuePair<TKey, TValue>[] arr = new KeyValuePair<TKey, TValue>[_count];
                int pos = 0;
                for (int i = 0; i < _keys.Length; i++)
                {
                    if (_states[i] == 1)
                        arr[pos++] = new KeyValuePair<TKey, TValue>(_keys[i], _values[i]);
                }
                return arr;
            }
            finally { _lock.Exit(); }
        }

        public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator()
            => new ArraySnapshotEnumerator<KeyValuePair<TKey, TValue>>(ToArray());

        bool ICollection<KeyValuePair<TKey, TValue>>.IsReadOnly => false;

        void IDictionary<TKey, TValue>.Add(TKey key, TValue value)
        {
            if (!TryAdd(key, value))
                throw new ArgumentException("The key already existed in the dictionary.");
        }

        bool IDictionary<TKey, TValue>.Remove(TKey key) => TryRemove(key, out _);

        void ICollection<KeyValuePair<TKey, TValue>>.Add(KeyValuePair<TKey, TValue> keyValuePair)
        {
            ((IDictionary<TKey, TValue>)this).Add(keyValuePair.Key, keyValuePair.Value);
        }

        bool ICollection<KeyValuePair<TKey, TValue>>.Contains(KeyValuePair<TKey, TValue> keyValuePair)
        {
            if (!TryGetValue(keyValuePair.Key, out TValue value))
                return false;
            return EqualityComparer<TValue>.Default.Equals(value, keyValuePair.Value);
        }

        void ICollection<KeyValuePair<TKey, TValue>>.CopyTo(KeyValuePair<TKey, TValue>[] array, int index)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (index < 0) throw new ArgumentOutOfRangeException("index");
            KeyValuePair<TKey, TValue>[] snapshot = ToArray();
            if (index + snapshot.Length > array.Length)
                throw new ArgumentException("The index is equal to or greater than the length of the array, or the number of elements in the dictionary is greater than the available space from index to the end of the destination array.");
            for (int i = 0; i < snapshot.Length; i++)
                array[index + i] = snapshot[i];
        }

        bool ICollection<KeyValuePair<TKey, TValue>>.Remove(KeyValuePair<TKey, TValue> keyValuePair)
            => TryRemove(keyValuePair);

        bool ICollection.IsSynchronized => false;

        object ICollection.SyncRoot => throw new NotSupportedException("The SyncRoot property may not be used for the synchronization of concurrent collections.");

        void ICollection.CopyTo(Array array, int index)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (index < 0) throw new ArgumentOutOfRangeException("index");
            if (array.Rank != 1) throw new ArgumentException("Only single dimensional arrays are supported.", "array");
            if (array is KeyValuePair<TKey, TValue>[] pairs)
            {
                ((ICollection<KeyValuePair<TKey, TValue>>)this).CopyTo(pairs, index);
                return;
            }
            if (array is DictionaryEntry[] entries)
            {
                KeyValuePair<TKey, TValue>[] snapshot = ToArray();
                if (index + snapshot.Length > entries.Length)
                    throw new ArgumentException("The index is equal to or greater than the length of the array, or the number of elements in the dictionary is greater than the available space from index to the end of the destination array.");
                for (int i = 0; i < snapshot.Length; i++)
                    entries[index + i] = new DictionaryEntry(snapshot[i].Key, snapshot[i].Value);
                return;
            }
            if (array is object[] objects)
            {
                KeyValuePair<TKey, TValue>[] snapshot = ToArray();
                if (index + snapshot.Length > objects.Length)
                    throw new ArgumentException("The index is equal to or greater than the length of the array, or the number of elements in the dictionary is greater than the available space from index to the end of the destination array.");
                for (int i = 0; i < snapshot.Length; i++)
                    objects[index + i] = snapshot[i];
                return;
            }
            throw new ArgumentException("Target array type is not compatible with the type of items in the collection.", "array");
        }

        private int FindSlot(TKey key)
        {
            int mask = _keys.Length - 1;
            int idx = (HashKey(key) & 0x7FFFFFFF) & mask;
            for (int step = 0; step < _keys.Length; step++)
            {
                byte st = _states[idx];
                if (st == 0) return -1;
                if (st == 1 && EqualsKey(_keys[idx], key)) return idx;
                idx = (idx + 1) & mask;
            }
            return -1;
        }

        private bool InsertInternal(TKey key, TValue value, bool overwrite)
        {
            if ((_used + 1) * 10 >= _keys.Length * 7) Resize(_keys.Length * 2);

            int mask = _keys.Length - 1;
            int idx = (HashKey(key) & 0x7FFFFFFF) & mask;
            int firstTombstone = -1;

            for (int step = 0; step < _keys.Length; step++)
            {
                byte st = _states[idx];
                if (st == 0)
                {
                    int target = firstTombstone >= 0 ? firstTombstone : idx;
                    _keys[target] = key;
                    _values[target] = value;
                    if (_states[target] == 0) _used++;
                    _states[target] = 1;
                    _count++;
                    return true;
                }
                if (st == 1 && EqualsKey(_keys[idx], key))
                {
                    if (!overwrite) return false;
                    _values[idx] = value;
                    return true;
                }
                if (st == 2 && firstTombstone < 0) firstTombstone = idx;
                idx = (idx + 1) & mask;
            }

            Resize(_keys.Length * 2);
            return InsertInternal(key, value, overwrite);
        }

        private void Resize(int newCap)
        {
            TKey[] oldKeys = _keys;
            TValue[] oldVals = _values;
            byte[] oldStates = _states;
            Init(newCap);
            for (int i = 0; i < oldKeys.Length; i++)
            {
                if (oldStates[i] == 1) InsertInternal(oldKeys[i], oldVals[i], overwrite: true);
            }
        }
    }
}
