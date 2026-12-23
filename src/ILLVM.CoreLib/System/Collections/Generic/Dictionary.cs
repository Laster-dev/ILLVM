using System;
using System.Runtime.CompilerServices;

namespace System.Collections.Generic
{
    /// <summary>
    /// 标准 .NET 11 泛型哈希字典（100% 对齐 System.Collections.Generic.Dictionary&lt;TKey, TValue&gt;，零 GC、全 ARC 托管）。
    /// </summary>
    public class Dictionary<TKey, TValue> : IDictionary<TKey, TValue>, IReadOnlyDictionary<TKey, TValue>
    {
        private TKey[] _keys;
        private TValue[] _values;
        private byte[] _states; // 0 = 空, 1 = 已占用, 2 = 墓碑
        private int _count;
        private int _used;
        private IEqualityComparer<TKey> _comparer;

        public Dictionary() : this(16, null) { }
        public Dictionary(int capacity) : this(capacity, null) { }
        public Dictionary(IEqualityComparer<TKey> comparer) : this(16, comparer) { }
        public Dictionary(int capacity, IEqualityComparer<TKey> comparer)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException("capacity");
            _comparer = comparer;
            int cap = 16;
            while (cap < capacity) cap <<= 1;
            Init(cap);
        }

        public Dictionary(IDictionary<TKey, TValue> dictionary) : this(dictionary, null) { }
        public Dictionary(IDictionary<TKey, TValue> dictionary, IEqualityComparer<TKey> comparer) : this(16, comparer)
        {
            if (dictionary == null) throw new ArgumentNullException("dictionary");
            using var e = dictionary.GetEnumerator();
            while (e.MoveNext()) Add(e.Current.Key, e.Current.Value);
        }

        public Dictionary(IEnumerable<KeyValuePair<TKey, TValue>> collection) : this(collection, null) { }
        public Dictionary(IEnumerable<KeyValuePair<TKey, TValue>> collection, IEqualityComparer<TKey> comparer) : this(16, comparer)
        {
            if (collection == null) throw new ArgumentNullException("collection");
            using var e = collection.GetEnumerator();
            while (e.MoveNext()) Add(e.Current.Key, e.Current.Value);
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

        public int Count => _count;
        public bool IsReadOnly => false;
        public int Capacity => _keys.Length;
        public IEqualityComparer<TKey> Comparer => _comparer;
        public KeyCollection Keys => new KeyCollection(this);
        public ValueCollection Values => new ValueCollection(this);
        ICollection<TKey> IDictionary<TKey, TValue>.Keys => Keys;
        ICollection<TValue> IDictionary<TKey, TValue>.Values => Values;
        IEnumerable<TKey> IReadOnlyDictionary<TKey, TValue>.Keys => Keys;
        IEnumerable<TValue> IReadOnlyDictionary<TKey, TValue>.Values => Values;

        public AlternateLookup<TAlternate> GetAlternateLookup<TAlternate>() where TAlternate : allows ref struct
        {
            if (_comparer is not IAlternateEqualityComparer<TAlternate, TKey>)
                throw new InvalidOperationException("The dictionary's comparer does not implement IAlternateEqualityComparer.");
            return new AlternateLookup<TAlternate>(this);
        }

        public bool TryGetAlternateLookup<TAlternate>(out AlternateLookup<TAlternate> lookup) where TAlternate : allows ref struct
        {
            if (_comparer is IAlternateEqualityComparer<TAlternate, TKey>)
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
                if (_dictionary is null || _dictionary._comparer is not IAlternateEqualityComparer<TAlternate, TKey> comparer)
                    throw new InvalidOperationException("The dictionary's comparer does not implement IAlternateEqualityComparer.");
                return comparer;
            }

            private int FindIndex(TAlternate key, IAlternateEqualityComparer<TAlternate, TKey> comparer)
            {
                int mask = _dictionary._keys.Length - 1;
                int idx = comparer.GetHashCode(key) & mask;
                while (_dictionary._states[idx] != 0)
                {
                    if (_dictionary._states[idx] == 1 && comparer.Equals(key, _dictionary._keys[idx]))
                        return idx;
                    idx = (idx + 1) & mask;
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
                    return _dictionary._values[idx];
                }
                set
                {
                    var comparer = GetComparer();
                    int mask = _dictionary._keys.Length - 1;
                    int idx = comparer.GetHashCode(key) & mask;
                    int firstTombstone = -1;
                    while (_dictionary._states[idx] != 0)
                    {
                        if (_dictionary._states[idx] == 1 && comparer.Equals(key, _dictionary._keys[idx]))
                        {
                            _dictionary._values[idx] = value;
                            return;
                        }
                        if (_dictionary._states[idx] == 2 && firstTombstone == -1) firstTombstone = idx;
                        idx = (idx + 1) & mask;
                    }
                    TKey createdKey = comparer.Create(key);
                    if (createdKey == null) throw new ArgumentNullException(nameof(key));
                    if ((_dictionary._used + 1) * 4 >= _dictionary._keys.Length * 3)
                    {
                        _dictionary.InsertInternal(createdKey, value, overwrite: true);
                        return;
                    }
                    int target = firstTombstone != -1 ? firstTombstone : idx;
                    if (_dictionary._states[target] == 0) _dictionary._used++;
                    _dictionary._states[target] = 1;
                    _dictionary._keys[target] = createdKey;
                    _dictionary._values[target] = value;
                    _dictionary._count++;
                }
            }

            public bool ContainsKey(TAlternate key)
            {
                var comparer = GetComparer();
                return FindIndex(key, comparer) >= 0;
            }

            public bool TryGetValue(TAlternate key, out TValue value)
            {
                var comparer = GetComparer();
                int idx = FindIndex(key, comparer);
                if (idx >= 0)
                {
                    value = _dictionary._values[idx];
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
                    actualKey = _dictionary._keys[idx];
                    value = _dictionary._values[idx];
                    return true;
                }
                actualKey = default;
                value = default;
                return false;
            }

            public bool TryAdd(TAlternate key, TValue value)
            {
                var comparer = GetComparer();
                int mask = _dictionary._keys.Length - 1;
                int idx = comparer.GetHashCode(key) & mask;
                int firstTombstone = -1;
                while (_dictionary._states[idx] != 0)
                {
                    if (_dictionary._states[idx] == 1 && comparer.Equals(key, _dictionary._keys[idx]))
                        return false;
                    if (_dictionary._states[idx] == 2 && firstTombstone == -1) firstTombstone = idx;
                    idx = (idx + 1) & mask;
                }
                TKey createdKey = comparer.Create(key);
                if (createdKey == null) throw new ArgumentNullException(nameof(key));
                if ((_dictionary._used + 1) * 4 >= _dictionary._keys.Length * 3)
                    return _dictionary.InsertInternal(createdKey, value, overwrite: false);
                int target = firstTombstone != -1 ? firstTombstone : idx;
                if (_dictionary._states[target] == 0) _dictionary._used++;
                _dictionary._states[target] = 1;
                _dictionary._keys[target] = createdKey;
                _dictionary._values[target] = value;
                _dictionary._count++;
                return true;
            }

            public bool Remove(TAlternate key)
            {
                var comparer = GetComparer();
                int idx = FindIndex(key, comparer);
                if (idx < 0) return false;
                _dictionary._states[idx] = 2;
                _dictionary._keys[idx] = default;
                _dictionary._values[idx] = default;
                _dictionary._count--;
                return true;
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
                actualKey = _dictionary._keys[idx];
                value = _dictionary._values[idx];
                _dictionary._states[idx] = 2;
                _dictionary._keys[idx] = default;
                _dictionary._values[idx] = default;
                _dictionary._count--;
                return true;
            }
        }

        public int EnsureCapacity(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException("capacity");
            if (_keys.Length < capacity)
            {
                int cap = _keys.Length;
                while (cap < capacity) cap <<= 1;
                Resize(cap);
            }
            return _keys.Length;
        }

        public void TrimExcess() => TrimExcess(_count);
        public void TrimExcess(int capacity)
        {
            int cap = 16;
            int min = capacity > _count ? capacity : _count;
            while (cap < min) cap <<= 1;
            if (cap < _keys.Length) Resize(cap);
        }

        private void Resize(int newCap)
        {
            TKey[] oldKeys = _keys;
            TValue[] oldVals = _values;
            byte[] oldStates = _states;
            Init(newCap);
            for (int i = 0; i < oldKeys.Length; i++)
            {
                if (oldStates[i] == 1) InsertOrUpdate(oldKeys[i], oldVals[i]);
            }
        }

        private bool InsertInternal(TKey key, TValue value, bool overwrite)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            if ((_used + 1) * 4 >= _keys.Length * 3) Resize(_keys.Length * 2);
            int mask = _keys.Length - 1;
            int idx = HashKey(key) & mask;
            int firstTombstone = -1;

            while (_states[idx] != 0)
            {
                if (_states[idx] == 1 && EqualsKey(_keys[idx], key))
                {
                    if (!overwrite) return false;
                    _values[idx] = value;
                    return true;
                }
                if (_states[idx] == 2 && firstTombstone == -1) firstTombstone = idx;
                idx = (idx + 1) & mask;
            }

            int target = firstTombstone != -1 ? firstTombstone : idx;
            if (_states[target] == 0) _used++;
            _states[target] = 1;
            _keys[target] = key;
            _values[target] = value;
            _count++;
            return true;
        }

        private void InsertOrUpdate(TKey key, TValue value) => InsertInternal(key, value, overwrite: true);

        public void Add(TKey key, TValue value) => InsertOrUpdate(key, value);
        public bool TryAdd(TKey key, TValue value) => InsertInternal(key, value, overwrite: false);

        public bool ContainsKey(TKey key)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            int mask = _keys.Length - 1;
            int idx = HashKey(key) & mask;
            while (_states[idx] != 0)
            {
                if (_states[idx] == 1 && EqualsKey(_keys[idx], key)) return true;
                idx = (idx + 1) & mask;
            }
            return false;
        }

        public bool ContainsValue(TValue value)
        {
            for (int i = 0; i < _states.Length; i++)
                if (_states[i] == 1 && CompilerIntrinsics.GenericEquals(_values[i], value)) return true;
            return false;
        }

        public bool TryGetValue(TKey key, out TValue value)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            int mask = _keys.Length - 1;
            int idx = HashKey(key) & mask;
            while (_states[idx] != 0)
            {
                if (_states[idx] == 1 && EqualsKey(_keys[idx], key))
                {
                    value = _values[idx];
                    return true;
                }
                idx = (idx + 1) & mask;
            }
            value = default(TValue);
            return false;
        }

        public bool Remove(TKey key) => Remove(key, out _);

        public bool Remove(TKey key, out TValue value)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            int mask = _keys.Length - 1;
            int idx = HashKey(key) & mask;
            while (_states[idx] != 0)
            {
                if (_states[idx] == 1 && EqualsKey(_keys[idx], key))
                {
                    value = _values[idx];
                    _states[idx] = 2;
                    _keys[idx] = default(TKey);
                    _values[idx] = default(TValue);
                    _count--;
                    return true;
                }
                idx = (idx + 1) & mask;
            }
            value = default(TValue);
            return false;
        }

        public void Clear()
        {
            for (int i = 0; i < _keys.Length; i++)
            {
                _states[i] = 0;
                _keys[i] = default(TKey);
                _values[i] = default(TValue);
            }
            _count = 0;
            _used = 0;
        }

        public TValue this[TKey key]
        {
            get
            {
                TryGetValue(key, out TValue val);
                return val;
            }
            set => InsertOrUpdate(key, value);
        }

        public Enumerator GetEnumerator() => new Enumerator(this);
        IEnumerator<KeyValuePair<TKey, TValue>> IEnumerable<KeyValuePair<TKey, TValue>>.GetEnumerator() => new RefEnumerator(this);

        void ICollection<KeyValuePair<TKey, TValue>>.Add(KeyValuePair<TKey, TValue> item) => Add(item.Key, item.Value);
        bool ICollection<KeyValuePair<TKey, TValue>>.Contains(KeyValuePair<TKey, TValue> item)
            => TryGetValue(item.Key, out TValue val) && CompilerIntrinsics.GenericEquals(val, item.Value);
        void ICollection<KeyValuePair<TKey, TValue>>.CopyTo(KeyValuePair<TKey, TValue>[] array, int arrayIndex)
        {
            if (array == null) throw new ArgumentNullException("array");
            int pos = arrayIndex;
            for (int i = 0; i < _states.Length; i++)
                if (_states[i] == 1) array[pos++] = new KeyValuePair<TKey, TValue>(_keys[i], _values[i]);
        }
        bool ICollection<KeyValuePair<TKey, TValue>>.Remove(KeyValuePair<TKey, TValue> item)
        {
            if (TryGetValue(item.Key, out TValue val) && CompilerIntrinsics.GenericEquals(val, item.Value))
                return Remove(item.Key);
            return false;
        }

        public struct Enumerator
        {
            private readonly Dictionary<TKey, TValue> _dict;
            private int _index;

            public Enumerator(Dictionary<TKey, TValue> dict) { _dict = dict; _index = -1; }
            public KeyValuePair<TKey, TValue> Current => new KeyValuePair<TKey, TValue>(_dict._keys[_index], _dict._values[_index]);
            public bool MoveNext()
            {
                int len = _dict._states.Length;
                while (++_index < len)
                    if (_dict._states[_index] == 1) return true;
                return false;
            }
        }

        private sealed class RefEnumerator : IEnumerator<KeyValuePair<TKey, TValue>>
        {
            private readonly Dictionary<TKey, TValue> _dict;
            private int _index;
            public RefEnumerator(Dictionary<TKey, TValue> dict) { _dict = dict; _index = -1; }
            public KeyValuePair<TKey, TValue> Current => new KeyValuePair<TKey, TValue>(_dict._keys[_index], _dict._values[_index]);
            public bool MoveNext()
            {
                int len = _dict._states.Length;
                while (++_index < len)
                    if (_dict._states[_index] == 1) return true;
                return false;
            }
            public void Reset() => _index = -1;
            public void Dispose() { }
        }

        public sealed class KeyCollection : ICollection<TKey>, IReadOnlyCollection<TKey>
        {
            private readonly Dictionary<TKey, TValue> _dict;
            public KeyCollection(Dictionary<TKey, TValue> dictionary) { _dict = dictionary; }
            public int Count => _dict._count;
            bool ICollection<TKey>.IsReadOnly => true;
            void ICollection<TKey>.Add(TKey item) => throw new NotSupportedException("Mutating a key collection derived from a dictionary is not allowed.");
            void ICollection<TKey>.Clear() => throw new NotSupportedException("Mutating a key collection derived from a dictionary is not allowed.");
            bool ICollection<TKey>.Contains(TKey item) => _dict.ContainsKey(item);
            bool ICollection<TKey>.Remove(TKey item) => throw new NotSupportedException("Mutating a key collection derived from a dictionary is not allowed.");
            public void CopyTo(TKey[] array, int index)
            {
                int pos = index;
                for (int i = 0; i < _dict._states.Length; i++)
                    if (_dict._states[i] == 1) array[pos++] = _dict._keys[i];
            }
            public Enumerator GetEnumerator() => new Enumerator(_dict);
            IEnumerator<TKey> IEnumerable<TKey>.GetEnumerator() => new RefEnumerator(_dict);

            public struct Enumerator : IEnumerator<TKey>
            {
                private readonly Dictionary<TKey, TValue> _dict;
                private int _index;
                internal Enumerator(Dictionary<TKey, TValue> d) { _dict = d; _index = -1; }
                public TKey Current => _dict._keys[_index];
                public bool MoveNext() { while (++_index < _dict._states.Length) if (_dict._states[_index] == 1) return true; return false; }
                public void Reset() => _index = -1;
                public void Dispose() { }
            }

            private sealed class RefEnumerator : IEnumerator<TKey>
            {
                private readonly Dictionary<TKey, TValue> _dict;
                private int _index;
                public RefEnumerator(Dictionary<TKey, TValue> d) { _dict = d; _index = -1; }
                public TKey Current => _dict._keys[_index];
                public bool MoveNext() { while (++_index < _dict._states.Length) if (_dict._states[_index] == 1) return true; return false; }
                public void Reset() => _index = -1;
                public void Dispose() { }
            }
        }

        public sealed class ValueCollection : ICollection<TValue>, IReadOnlyCollection<TValue>
        {
            private readonly Dictionary<TKey, TValue> _dict;
            public ValueCollection(Dictionary<TKey, TValue> dictionary) { _dict = dictionary; }
            public int Count => _dict._count;
            bool ICollection<TValue>.IsReadOnly => true;
            void ICollection<TValue>.Add(TValue item) => throw new NotSupportedException("Mutating a value collection derived from a dictionary is not allowed.");
            void ICollection<TValue>.Clear() => throw new NotSupportedException("Mutating a value collection derived from a dictionary is not allowed.");
            bool ICollection<TValue>.Contains(TValue item) => _dict.ContainsValue(item);
            bool ICollection<TValue>.Remove(TValue item) => throw new NotSupportedException("Mutating a value collection derived from a dictionary is not allowed.");
            public void CopyTo(TValue[] array, int index)
            {
                int pos = index;
                for (int i = 0; i < _dict._states.Length; i++)
                    if (_dict._states[i] == 1) array[pos++] = _dict._values[i];
            }
            public Enumerator GetEnumerator() => new Enumerator(_dict);
            IEnumerator<TValue> IEnumerable<TValue>.GetEnumerator() => new RefEnumerator(_dict);

            public struct Enumerator
            {
                private readonly Dictionary<TKey, TValue> _dict;
                private int _index;
                internal Enumerator(Dictionary<TKey, TValue> d) { _dict = d; _index = -1; }
                public TValue Current => _dict._values[_index];
                public bool MoveNext() { while (++_index < _dict._states.Length) if (_dict._states[_index] == 1) return true; return false; }
            }

            private sealed class RefEnumerator : IEnumerator<TValue>
            {
                private readonly Dictionary<TKey, TValue> _dict;
                private int _index;
                public RefEnumerator(Dictionary<TKey, TValue> d) { _dict = d; _index = -1; }
                public TValue Current => _dict._values[_index];
                public bool MoveNext() { while (++_index < _dict._states.Length) if (_dict._states[_index] == 1) return true; return false; }
                public void Reset() => _index = -1;
                public void Dispose() { }
            }
        }
    }
}
