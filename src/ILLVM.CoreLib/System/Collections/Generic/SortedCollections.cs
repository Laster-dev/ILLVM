using System.Collections;
using System.Runtime.CompilerServices;

namespace System.Collections.Generic
{
    /// <summary>
    /// 按键排序的键值对集合（对齐 System.Collections.Generic.SortedList&lt;TKey, TValue&gt;，二分查找、零 GC、全 ARC 托管）。
    /// </summary>
    public class SortedList<TKey, TValue> : IDictionary<TKey, TValue>, IReadOnlyDictionary<TKey, TValue>, ICollection
    {
        private readonly List<TKey> _keys;
        private readonly List<TValue> _values;
        private readonly IComparer<TKey> _comparer;
        private int _version;

        internal int Version => _version;

        public SortedList() : this(0, null) { }
        public SortedList(int capacity) : this(capacity, null) { }
        public SortedList(IComparer<TKey> comparer) : this(0, comparer) { }
        public SortedList(int capacity, IComparer<TKey> comparer)
        {
            _keys = new List<TKey>(capacity);
            _values = new List<TValue>(capacity);
            _comparer = comparer;
        }
        public SortedList(IDictionary<TKey, TValue> dictionary) : this(dictionary, null) { }
        public SortedList(IDictionary<TKey, TValue> dictionary, IComparer<TKey> comparer) : this(dictionary != null ? dictionary.Count : 0, comparer)
        {
            if (dictionary == null) throw new ArgumentNullException("dictionary");
            using var e = dictionary.GetEnumerator();
            while (e.MoveNext()) Add(e.Current.Key, e.Current.Value);
        }

        public int Count => _keys.Count;
        public int Capacity { get => _keys.Capacity; set { _keys.Capacity = value; _values.Capacity = value; } }
        public IComparer<TKey> Comparer => _comparer ?? Comparer<TKey>.Default;
        public IList<TKey> Keys => new KeyList(this);
        public IList<TValue> Values => new ValueList(this);
        public void TrimExcess() { _keys.TrimExcess(); _values.TrimExcess(); }
        ICollection<TKey> IDictionary<TKey, TValue>.Keys => Keys;
        ICollection<TValue> IDictionary<TKey, TValue>.Values => Values;
        IEnumerable<TKey> IReadOnlyDictionary<TKey, TValue>.Keys => Keys;
        IEnumerable<TValue> IReadOnlyDictionary<TKey, TValue>.Values => Values;
        bool ICollection.IsSynchronized => false;
        object ICollection.SyncRoot => this;
        void ICollection.CopyTo(Array array, int arrayIndex)
        {
            if (array == null) throw new ArgumentNullException(nameof(array));
            if (array.Rank != 1) throw new ArgumentException("Only single dimensional arrays are supported for the requested action.", nameof(array));
            if (array.GetLowerBound(0) != 0) throw new ArgumentException("The lower bound of target array must be zero.", nameof(array));
            if (arrayIndex < 0 || arrayIndex > array.Length) throw new ArgumentOutOfRangeException(nameof(arrayIndex));
            if (array.Length - arrayIndex < _keys.Count) throw new ArgumentException("Destination array is not long enough to copy all the items in the collection. Check array index and length.");
            if (array is KeyValuePair<TKey, TValue>[] pairs)
            {
                for (int i = 0; i < _keys.Count; i++) pairs[arrayIndex + i] = new KeyValuePair<TKey, TValue>(_keys[i], _values[i]);
            }
            else if (array is object[] objs)
            {
                for (int i = 0; i < _keys.Count; i++) objs[arrayIndex + i] = new KeyValuePair<TKey, TValue>(_keys[i], _values[i]);
            }
            else
            {
                throw new ArgumentException("Target array type is not compatible with the type of items in the collection.", nameof(array));
            }
        }
        bool ICollection<KeyValuePair<TKey, TValue>>.IsReadOnly => false;
        void ICollection<KeyValuePair<TKey, TValue>>.Add(KeyValuePair<TKey, TValue> item) => Add(item.Key, item.Value);
        bool ICollection<KeyValuePair<TKey, TValue>>.Contains(KeyValuePair<TKey, TValue> item)
            => TryGetValue(item.Key, out var v) && CompilerIntrinsics.GenericEquals(v, item.Value);
        void ICollection<KeyValuePair<TKey, TValue>>.CopyTo(KeyValuePair<TKey, TValue>[] array, int arrayIndex)
        {
            if (array == null) throw new ArgumentNullException(nameof(array));
            if (arrayIndex < 0 || arrayIndex > array.Length) throw new ArgumentOutOfRangeException(nameof(arrayIndex));
            if (array.Length - arrayIndex < _keys.Count) throw new ArgumentException("Destination array is not long enough to copy all the items in the collection. Check array index and length.");
            for (int i = 0; i < _keys.Count; i++) array[arrayIndex + i] = new KeyValuePair<TKey, TValue>(_keys[i], _values[i]);
        }
        bool ICollection<KeyValuePair<TKey, TValue>>.Remove(KeyValuePair<TKey, TValue> item)
            => TryGetValue(item.Key, out var v) && CompilerIntrinsics.GenericEquals(v, item.Value) && Remove(item.Key);

        private int CompareKeys(TKey a, TKey b)
            => _comparer != null ? _comparer.Compare(a, b) : CompilerIntrinsics.GenericCompare(a, b);

        public int IndexOfKey(TKey key)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            int lo = 0, hi = _keys.Count - 1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                int c = CompareKeys(_keys[mid], key);
                if (c == 0) return mid;
                if (c < 0) lo = mid + 1;
                else hi = mid - 1;
            }
            return ~lo;
        }

        public int IndexOfValue(TValue value) => _values.IndexOf(value);
        public bool ContainsKey(TKey key) => IndexOfKey(key) >= 0;
        public bool ContainsValue(TValue value) => _values.Contains(value);

        public TValue this[TKey key]
        {
            get
            {
                int i = IndexOfKey(key);
                if (i < 0) throw new KeyNotFoundException();
                return _values[i];
            }
            set
            {
                if (key == null) throw new ArgumentNullException(nameof(key));
                int i = IndexOfKey(key);
                if (i >= 0) _values[i] = value;
                else { int ins = ~i; _keys.Insert(ins, key); _values.Insert(ins, value); }
                _version++;
            }
        }

        public void Add(TKey key, TValue value)
        {
            int i = IndexOfKey(key);
            if (i >= 0) throw new ArgumentException("An entry with the same key already exists.");
            int ins = ~i;
            _keys.Insert(ins, key);
            _values.Insert(ins, value);
            _version++;
        }

        public bool TryAdd(TKey key, TValue value)
        {
            int i = IndexOfKey(key);
            if (i >= 0) return false;
            int ins = ~i;
            _keys.Insert(ins, key);
            _values.Insert(ins, value);
            _version++;
            return true;
        }

        public bool TryGetValue(TKey key, out TValue value)
        {
            int i = IndexOfKey(key);
            if (i >= 0) { value = _values[i]; return true; }
            value = default(TValue);
            return false;
        }

        public bool Remove(TKey key)
        {
            int i = IndexOfKey(key);
            if (i < 0) return false;
            _keys.RemoveAt(i);
            _values.RemoveAt(i);
            _version++;
            return true;
        }

        public void RemoveAt(int index) { _keys.RemoveAt(index); _values.RemoveAt(index); _version++; }
        public void Clear() { _keys.Clear(); _values.Clear(); _version++; }
        public TKey GetKeyAtIndex(int index) => _keys[index];
        public TValue GetValueAtIndex(int index) => _values[index];
        public void SetValueAtIndex(int index, TValue value) { _values[index] = value; _version++; }

        public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator()
            => _keys.Count == 0 ? EmptyPairEnumerator.Instance : new PairEnumerator(this);

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        private sealed class EmptyPairEnumerator : IEnumerator<KeyValuePair<TKey, TValue>>, IEnumerator
        {
            internal static readonly EmptyPairEnumerator Instance = new EmptyPairEnumerator();
            public KeyValuePair<TKey, TValue> Current => throw new InvalidOperationException("Enumeration has either not started or has already finished.");
            object IEnumerator.Current => Current;
            public bool MoveNext() => false;
            public void Reset() { }
            public void Dispose() { }
        }

        private sealed class PairEnumerator : IEnumerator<KeyValuePair<TKey, TValue>>, IEnumerator
        {
            private readonly SortedList<TKey, TValue> _list;
            private readonly int _version;
            private int _index;

            internal PairEnumerator(SortedList<TKey, TValue> list)
            {
                _list = list;
                _version = list._version;
                _index = -1;
            }

            public KeyValuePair<TKey, TValue> Current
                => (_index >= 0 && _index < _list._keys.Count)
                    ? new KeyValuePair<TKey, TValue>(_list._keys[_index], _list._values[_index])
                    : default;
            object IEnumerator.Current
            {
                get
                {
                    if (_index < 0 || _index >= _list._keys.Count)
                        throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                    return new KeyValuePair<TKey, TValue>(_list._keys[_index], _list._values[_index]);
                }
            }
            public bool MoveNext()
            {
                if (_version != _list._version)
                    throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                if (_index + 1 >= _list._keys.Count)
                {
                    _index = _list._keys.Count;
                    return false;
                }
                _index++;
                return true;
            }
            public void Reset()
            {
                if (_version != _list._version)
                    throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                _index = -1;
            }
            public void Dispose() { _index = -1; }
        }

        private sealed class KeyList : IList<TKey>, ICollection
        {
            private readonly SortedList<TKey, TValue> _owner;
            internal KeyList(SortedList<TKey, TValue> owner) => _owner = owner;
            public int Count => _owner._keys.Count;
            public bool IsReadOnly => true;
            bool ICollection.IsSynchronized => false;
            object ICollection.SyncRoot => this;
            public TKey this[int index] { get => _owner._keys[index]; set => throw new NotSupportedException("Collection is read-only."); }
            public int IndexOf(TKey item) => _owner.IndexOfKey(item);
            public bool Contains(TKey item) => _owner.ContainsKey(item);
            public void CopyTo(TKey[] array, int arrayIndex) => _owner._keys.CopyTo(array, arrayIndex);
            void ICollection.CopyTo(Array array, int index) => ((ICollection)_owner._keys).CopyTo(array, index);
            public IEnumerator<TKey> GetEnumerator()
                => _owner._keys.Count == 0 ? EmptyKeyEnumerator.Instance : new KeyEnumerator(_owner);
            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
            public void Add(TKey item) => throw new NotSupportedException("Collection is read-only.");
            public void Clear() => throw new NotSupportedException("Collection is read-only.");
            public void Insert(int index, TKey item) => throw new NotSupportedException("Collection is read-only.");
            public bool Remove(TKey item) => throw new NotSupportedException("Collection is read-only.");
            public void RemoveAt(int index) => throw new NotSupportedException("Collection is read-only.");

            private sealed class EmptyKeyEnumerator : IEnumerator<TKey>, IEnumerator
            {
                internal static readonly EmptyKeyEnumerator Instance = new EmptyKeyEnumerator();
                public TKey Current => throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                object IEnumerator.Current => Current;
                public bool MoveNext() => false;
                public void Reset() { }
                public void Dispose() { }
            }

            private sealed class KeyEnumerator : IEnumerator<TKey>, IEnumerator
            {
                private readonly SortedList<TKey, TValue> _owner;
                private readonly int _version;
                private int _index;
                internal KeyEnumerator(SortedList<TKey, TValue> owner) { _owner = owner; _version = owner._version; _index = -1; }
                public TKey Current
                    => (_index >= 0 && _index < _owner._keys.Count) ? _owner._keys[_index] : default;
                object IEnumerator.Current
                {
                    get
                    {
                        if (_index < 0 || _index >= _owner._keys.Count)
                            throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                        return _owner._keys[_index];
                    }
                }
                public bool MoveNext()
                {
                    if (_version != _owner._version)
                        throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                    if (_index + 1 >= _owner._keys.Count) { _index = _owner._keys.Count; return false; }
                    _index++;
                    return true;
                }
                public void Reset()
                {
                    if (_version != _owner._version)
                        throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                    _index = -1;
                }
                public void Dispose() { _index = -1; }
            }
        }

        private sealed class ValueList : IList<TValue>, ICollection
        {
            private readonly SortedList<TKey, TValue> _owner;
            internal ValueList(SortedList<TKey, TValue> owner) => _owner = owner;
            public int Count => _owner._values.Count;
            public bool IsReadOnly => true;
            bool ICollection.IsSynchronized => false;
            object ICollection.SyncRoot => this;
            public TValue this[int index] { get => _owner._values[index]; set => throw new NotSupportedException("Collection is read-only."); }
            public int IndexOf(TValue item) => _owner._values.IndexOf(item);
            public bool Contains(TValue item) => _owner._values.Contains(item);
            public void CopyTo(TValue[] array, int arrayIndex) => _owner._values.CopyTo(array, arrayIndex);
            void ICollection.CopyTo(Array array, int index) => ((ICollection)_owner._values).CopyTo(array, index);
            public IEnumerator<TValue> GetEnumerator()
                => _owner._values.Count == 0 ? EmptyValueEnumerator.Instance : new ValueEnumerator(_owner);
            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
            public void Add(TValue item) => throw new NotSupportedException("Collection is read-only.");
            public void Clear() => throw new NotSupportedException("Collection is read-only.");
            public void Insert(int index, TValue item) => throw new NotSupportedException("Collection is read-only.");
            public bool Remove(TValue item) => throw new NotSupportedException("Collection is read-only.");
            public void RemoveAt(int index) => throw new NotSupportedException("Collection is read-only.");

            private sealed class EmptyValueEnumerator : IEnumerator<TValue>, IEnumerator
            {
                internal static readonly EmptyValueEnumerator Instance = new EmptyValueEnumerator();
                public TValue Current => throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                object IEnumerator.Current => Current;
                public bool MoveNext() => false;
                public void Reset() { }
                public void Dispose() { }
            }

            private sealed class ValueEnumerator : IEnumerator<TValue>, IEnumerator
            {
                private readonly SortedList<TKey, TValue> _owner;
                private readonly int _version;
                private int _index;
                internal ValueEnumerator(SortedList<TKey, TValue> owner) { _owner = owner; _version = owner._version; _index = -1; }
                public TValue Current
                    => (_index >= 0 && _index < _owner._values.Count) ? _owner._values[_index] : default;
                object IEnumerator.Current
                {
                    get
                    {
                        if (_index < 0 || _index >= _owner._values.Count)
                            throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                        return _owner._values[_index];
                    }
                }
                public bool MoveNext()
                {
                    if (_version != _owner._version)
                        throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                    if (_index + 1 >= _owner._values.Count) { _index = _owner._values.Count; return false; }
                    _index++;
                    return true;
                }
                public void Reset()
                {
                    if (_version != _owner._version)
                        throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                    _index = -1;
                }
                public void Dispose() { _index = -1; }
            }
        }
    }

    /// <summary>
    /// 按键排序的泛型字典（对齐 System.Collections.Generic.SortedDictionary&lt;TKey, TValue&gt;，零 GC、全 ARC 托管）。
    /// </summary>
    public class SortedDictionary<TKey, TValue> : IDictionary<TKey, TValue>, IReadOnlyDictionary<TKey, TValue>, ICollection
    {
        private readonly SortedList<TKey, TValue> _inner;

        public SortedDictionary() { _inner = new SortedList<TKey, TValue>(); }
        public SortedDictionary(IComparer<TKey> comparer) { _inner = new SortedList<TKey, TValue>(comparer); }
        public SortedDictionary(IDictionary<TKey, TValue> dictionary) { _inner = new SortedList<TKey, TValue>(dictionary); }
        public SortedDictionary(IDictionary<TKey, TValue> dictionary, IComparer<TKey> comparer) { _inner = new SortedList<TKey, TValue>(dictionary, comparer); }

        public int Count => _inner.Count;
        public IComparer<TKey> Comparer => _inner.Comparer;
        public KeyCollection Keys => new KeyCollection(_inner.Keys);
        public ValueCollection Values => new ValueCollection(_inner.Values);
        public void CopyTo(KeyValuePair<TKey, TValue>[] array, int index)
        {
            if (array == null) throw new ArgumentNullException(nameof(array));
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
            if (index > array.Length || array.Length - index < _inner.Count)
                throw new ArgumentException("Destination array is not long enough to copy all the items in the collection. Check array index and length.");
            for (int i = 0; i < _inner.Count; i++)
                array[index + i] = new KeyValuePair<TKey, TValue>(_inner.GetKeyAtIndex(i), _inner.GetValueAtIndex(i));
        }
        ICollection<TKey> IDictionary<TKey, TValue>.Keys => Keys;
        ICollection<TValue> IDictionary<TKey, TValue>.Values => Values;
        IEnumerable<TKey> IReadOnlyDictionary<TKey, TValue>.Keys => Keys;
        IEnumerable<TValue> IReadOnlyDictionary<TKey, TValue>.Values => Values;
        bool ICollection.IsSynchronized => false;
        object ICollection.SyncRoot => this;
        void ICollection.CopyTo(Array array, int index)
        {
            if (array == null) throw new ArgumentNullException(nameof(array));
            if (array.Rank != 1) throw new ArgumentException("Only single dimensional arrays are supported for the requested action.", nameof(array));
            if (array.GetLowerBound(0) != 0) throw new ArgumentException("The lower bound of target array must be zero.", nameof(array));
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
            if (index > array.Length || array.Length - index < _inner.Count)
                throw new ArgumentException("Destination array is not long enough to copy all the items in the collection. Check array index and length.");
            if (array is KeyValuePair<TKey, TValue>[] pairs)
                CopyTo(pairs, index);
            else if (array is object[] objs)
                for (int i = 0; i < _inner.Count; i++) objs[index + i] = new KeyValuePair<TKey, TValue>(_inner.GetKeyAtIndex(i), _inner.GetValueAtIndex(i));
            else
                throw new ArgumentException("Target array type is not compatible with the type of items in the collection.", nameof(array));
        }
        IEnumerator IEnumerable.GetEnumerator() => _inner.Count == 0 ? EmptyDictEnumerator.Instance : GetEnumerator();
        bool ICollection<KeyValuePair<TKey, TValue>>.IsReadOnly => false;
        void ICollection<KeyValuePair<TKey, TValue>>.Add(KeyValuePair<TKey, TValue> item) => _inner.Add(item.Key, item.Value);
        bool ICollection<KeyValuePair<TKey, TValue>>.Contains(KeyValuePair<TKey, TValue> item)
            => item.Key != null && ((ICollection<KeyValuePair<TKey, TValue>>)_inner).Contains(item);
        void ICollection<KeyValuePair<TKey, TValue>>.CopyTo(KeyValuePair<TKey, TValue>[] array, int arrayIndex) => CopyTo(array, arrayIndex);
        bool ICollection<KeyValuePair<TKey, TValue>>.Remove(KeyValuePair<TKey, TValue> item)
            => item.Key != null && ((ICollection<KeyValuePair<TKey, TValue>>)_inner).Remove(item);
        public TValue this[TKey key]
        {
            get { if (key == null) throw new ArgumentNullException(nameof(key)); return _inner[key]; }
            set { if (key == null) throw new ArgumentNullException(nameof(key)); _inner[key] = value; }
        }

        public void Add(TKey key, TValue value) { if (key == null) throw new ArgumentNullException(nameof(key)); _inner.Add(key, value); }
        public bool TryAdd(TKey key, TValue value) { if (key == null) throw new ArgumentNullException(nameof(key)); return _inner.TryAdd(key, value); }
        public bool ContainsKey(TKey key) { if (key == null) throw new ArgumentNullException(nameof(key)); return _inner.ContainsKey(key); }
        public bool ContainsValue(TValue value) => _inner.ContainsValue(value);
        public bool TryGetValue(TKey key, out TValue value) { if (key == null) throw new ArgumentNullException(nameof(key)); return _inner.TryGetValue(key, out value); }
        public bool Remove(TKey key) { if (key == null) throw new ArgumentNullException(nameof(key)); return _inner.Remove(key); }
        public void Clear() => _inner.Clear();

        public Enumerator GetEnumerator() => new Enumerator(this);

        IEnumerator<KeyValuePair<TKey, TValue>> IEnumerable<KeyValuePair<TKey, TValue>>.GetEnumerator()
            => _inner.Count == 0 ? EmptyDictEnumerator.Instance : GetEnumerator();

        private sealed class EmptyDictEnumerator : IEnumerator<KeyValuePair<TKey, TValue>>, IEnumerator
        {
            internal static readonly EmptyDictEnumerator Instance = new EmptyDictEnumerator();
            public KeyValuePair<TKey, TValue> Current => throw new InvalidOperationException("Enumeration has either not started or has already finished.");
            object IEnumerator.Current => Current;
            public bool MoveNext() => false;
            public void Reset() { }
            public void Dispose() { }
        }

        private List<KeyValuePair<TKey, TValue>> CreateSnapshot()
        {
            var list = new List<KeyValuePair<TKey, TValue>>(_inner.Count);
            for (int i = 0; i < _inner.Count; i++)
            {
                list.Add(new KeyValuePair<TKey, TValue>(_inner.GetKeyAtIndex(i), _inner.GetValueAtIndex(i)));
            }
            return list;
        }

        public sealed class KeyCollection : ICollection<TKey>, IReadOnlyCollection<TKey>
        {
            private readonly IList<TKey> _items;

            internal KeyCollection(IList<TKey> items)
            {
                _items = items;
            }

            public int Count => _items.Count;
            public bool IsReadOnly => true;

            public bool Contains(TKey item)
            {
                for (int i = 0; i < _items.Count; i++)
                {
                    if (EqualityComparer<TKey>.Default.Equals(_items[i], item)) return true;
                }
                return false;
            }

            public void CopyTo(TKey[] array, int index) => _items.CopyTo(array, index);
            public IEnumerator<TKey> GetEnumerator() => _items.GetEnumerator();
            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
            public void Add(TKey item) => throw new NotSupportedException("Collection is read-only.");
            public void Clear() => throw new NotSupportedException("Collection is read-only.");
            public bool Remove(TKey item) => throw new NotSupportedException("Collection is read-only.");
        }

        public sealed class ValueCollection : ICollection<TValue>, IReadOnlyCollection<TValue>
        {
            private readonly IList<TValue> _items;

            internal ValueCollection(IList<TValue> items)
            {
                _items = items;
            }

            public int Count => _items.Count;
            public bool IsReadOnly => true;

            public bool Contains(TValue item)
            {
                for (int i = 0; i < _items.Count; i++)
                {
                    if (EqualityComparer<TValue>.Default.Equals(_items[i], item)) return true;
                }
                return false;
            }

            public void CopyTo(TValue[] array, int index) => _items.CopyTo(array, index);
            public IEnumerator<TValue> GetEnumerator() => _items.GetEnumerator();
            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
            public void Add(TValue item) => throw new NotSupportedException("Collection is read-only.");
            public void Clear() => throw new NotSupportedException("Collection is read-only.");
            public bool Remove(TValue item) => throw new NotSupportedException("Collection is read-only.");
        }

        public sealed class Enumerator : IEnumerator<KeyValuePair<TKey, TValue>>, IEnumerator, IDisposable
        {
            private readonly SortedDictionary<TKey, TValue> _dictionary;
            private readonly int _version;
            private int _index;
            private bool _disposed;

            internal Enumerator(SortedDictionary<TKey, TValue> dictionary)
            {
                _dictionary = dictionary;
                _version = dictionary._inner.Version;
                _index = -1;
            }

            public KeyValuePair<TKey, TValue> Current
                => (_index >= 0 && _index < _dictionary._inner.Count)
                    ? new KeyValuePair<TKey, TValue>(_dictionary._inner.GetKeyAtIndex(_index), _dictionary._inner.GetValueAtIndex(_index))
                    : default;
            object IEnumerator.Current
            {
                get
                {
                    if (_index < 0 || _index >= _dictionary._inner.Count)
                        throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                    return new KeyValuePair<TKey, TValue>(_dictionary._inner.GetKeyAtIndex(_index), _dictionary._inner.GetValueAtIndex(_index));
                }
            }
            public bool MoveNext()
            {
                if (_version != _dictionary._inner.Version)
                    throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                if (_disposed || _index + 1 >= _dictionary._inner.Count)
                {
                    _index = _dictionary._inner.Count;
                    return false;
                }
                _index++;
                return true;
            }
            public void Reset()
            {
                if (_version != _dictionary._inner.Version)
                    throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                _index = -1;
                _disposed = false;
            }
            public void Dispose() { _index = _dictionary._inner.Count; _disposed = true; }
        }
    }

    /// <summary>
    /// 按序维护的不重复元素集合（对齐 System.Collections.Generic.SortedSet&lt;T&gt;，零 GC、全 ARC 托管）。
    /// </summary>
    public class SortedSet<T> : ICollection<T>, IReadOnlyCollection<T>, IReadOnlySet<T>, ISet<T>, ICollection
    {
        private readonly List<T> _items;
        private readonly IComparer<T> _comparer;
        private int _version;

        // TreeSubSet view state (when _root != null)
        private readonly SortedSet<T> _root;
        private readonly T _min;
        private readonly T _max;
        private readonly bool _lBoundActive;
        private readonly bool _uBoundActive;

        public SortedSet() : this((IComparer<T>)null) { }
        public SortedSet(IComparer<T> comparer)
        {
            _items = new List<T>();
            _comparer = comparer;
        }
        public SortedSet(IEnumerable<T> collection) : this(collection, null) { }
        public SortedSet(IEnumerable<T> collection, IComparer<T> comparer) : this(comparer)
        {
            if (collection == null) throw new ArgumentNullException(nameof(collection));
            using var e = collection.GetEnumerator();
            while (e.MoveNext()) Add(e.Current);
        }

        private SortedSet(SortedSet<T> root, T lowerBound, T upperBound, bool lBoundActive, bool uBoundActive)
        {
            _root = root;
            _items = root._items;
            _comparer = root._comparer;
            _min = lowerBound;
            _max = upperBound;
            _lBoundActive = lBoundActive;
            _uBoundActive = uBoundActive;
        }

        private SortedSet<T> Root => _root ?? this;
        private List<T> Items => _root != null ? _root._items : _items;

        private bool IsWithinRange(T item)
        {
            if (_root == null) return true;
            if (_lBoundActive && CompareItems(item, _min) < 0) return false;
            if (_uBoundActive && CompareItems(item, _max) > 0) return false;
            return true;
        }

        private void GetBoundsIndices(out int start, out int end)
        {
            var items = Items;
            start = 0;
            end = items.Count - 1;
            if (_root == null) return;
            if (_lBoundActive)
            {
                int idx = BinarySearchIn(items, _min);
                start = idx >= 0 ? idx : ~idx;
            }
            if (_uBoundActive)
            {
                int idx = BinarySearchIn(items, _max);
                end = idx >= 0 ? idx : (~idx - 1);
            }
        }

        public int Count
        {
            get
            {
                if (_root == null) return _items.Count;
                GetBoundsIndices(out int start, out int end);
                return end >= start ? (end - start + 1) : 0;
            }
        }

        public IComparer<T> Comparer => _comparer ?? Comparer<T>.Default;
        bool ICollection<T>.IsReadOnly => false;
        void ICollection<T>.Add(T item) => Add(item);
        bool ICollection.IsSynchronized => false;
        object ICollection.SyncRoot => this;

        void ICollection.CopyTo(Array array, int index)
        {
            if (array == null) throw new ArgumentNullException(nameof(array));
            if (array.Rank != 1) throw new ArgumentException("Only single dimensional arrays are supported.", nameof(array));
            if ((uint)index > (uint)array.Length) throw new ArgumentOutOfRangeException(nameof(index));
            int count = Count;
            if (array.Length - index < count) throw new ArgumentException("Destination array is not long enough.");
            if (array is T[] typed)
            {
                CopyTo(typed, index, count);
                return;
            }
            if (array is object[] objArray)
            {
                GetBoundsIndices(out int start, out int end);
                var items = Items;
                for (int i = start; i <= end; i++) objArray[index++] = items[i];
                return;
            }
            throw new NotSupportedException("Non-generic Array.SetValue is not supported in ILLVM.");
        }

        public T Min
        {
            get
            {
                GetBoundsIndices(out int start, out int end);
                return end >= start ? Items[start] : default(T);
            }
        }

        public T Max
        {
            get
            {
                GetBoundsIndices(out int start, out int end);
                return end >= start ? Items[end] : default(T);
            }
        }

        private int CompareItems(T a, T b)
            => _comparer != null ? _comparer.Compare(a, b) : CompilerIntrinsics.GenericCompare(a, b);

        private int BinarySearchIn(List<T> items, T item)
        {
            int lo = 0, hi = items.Count - 1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                int c = CompareItems(items[mid], item);
                if (c == 0) return mid;
                if (c < 0) lo = mid + 1;
                else hi = mid - 1;
            }
            return ~lo;
        }

        public bool Add(T item)
        {
            if (!IsWithinRange(item))
                throw new ArgumentOutOfRangeException(nameof(item));
            var root = Root;
            int i = BinarySearchIn(root._items, item);
            if (i >= 0) return false;
            root._items.Insert(~i, item);
            root._version++;
            return true;
        }

        public bool Contains(T item)
        {
            if (!IsWithinRange(item)) return false;
            return BinarySearchIn(Items, item) >= 0;
        }

        public bool Remove(T item)
        {
            if (!IsWithinRange(item)) return false;
            var root = Root;
            int i = BinarySearchIn(root._items, item);
            if (i < 0) return false;
            root._items.RemoveAt(i);
            root._version++;
            return true;
        }

        public bool TryGetValue(T equalValue, out T actualValue)
        {
            if (IsWithinRange(equalValue))
            {
                var items = Items;
                int i = BinarySearchIn(items, equalValue);
                if (i >= 0) { actualValue = items[i]; return true; }
            }
            actualValue = default(T);
            return false;
        }

        public void Clear()
        {
            var root = Root;
            if (_root == null)
            {
                root._items.Clear();
                root._version++;
                return;
            }
            GetBoundsIndices(out int start, out int end);
            if (end >= start)
            {
                root._items.RemoveRange(start, end - start + 1);
                root._version++;
            }
        }

        public void CopyTo(T[] array) => CopyTo(array, 0, Count);
        public void CopyTo(T[] array, int index = 0) => CopyTo(array, index, Count);

        public void CopyTo(T[] array, int index, int count)
        {
            if (array == null) throw new ArgumentNullException(nameof(array));
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (index > array.Length || count > array.Length - index)
                throw new ArgumentException("Destination array is not long enough.");
            GetBoundsIndices(out int start, out int end);
            var items = Items;
            int avail = end >= start ? (end - start + 1) : 0;
            int toCopy = count < avail ? count : avail;
            for (int i = 0; i < toCopy; i++) array[index + i] = items[start + i];
        }

        public IEnumerable<T> Reverse()
        {
            GetBoundsIndices(out int start, out int end);
            var items = Items;
            for (int i = end; i >= start; i--) yield return items[i];
        }

        public SortedSet<T> GetViewBetween(T lowerValue, T upperValue)
        {
            if (CompareItems(lowerValue, upperValue) > 0)
                throw new ArgumentException("lowerBound is greater than upperBound.", nameof(lowerValue));
            if (_root != null)
            {
                if (!IsWithinRange(lowerValue))
                    throw new ArgumentOutOfRangeException(nameof(lowerValue));
                if (!IsWithinRange(upperValue))
                    throw new ArgumentOutOfRangeException(nameof(upperValue));
                return new SortedSet<T>(_root, lowerValue, upperValue, true, true);
            }
            return new SortedSet<T>(this, lowerValue, upperValue, true, true);
        }

        public int RemoveWhere(Predicate<T> match)
        {
            if (match == null) throw new ArgumentNullException(nameof(match));
            var root = Root;
            GetBoundsIndices(out int start, out int end);
            int removed = 0;
            for (int i = end; i >= start; i--)
            {
                if (match(root._items[i]))
                {
                    root._items.RemoveAt(i);
                    removed++;
                }
            }
            if (removed > 0) root._version++;
            return removed;
        }

        public void UnionWith(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            if (ReferenceEquals(other, this)) return;
            using var e = other.GetEnumerator();
            while (e.MoveNext()) Add(e.Current);
        }

        public void IntersectWith(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            if (ReferenceEquals(other, this)) return;
            var keep = new SortedSet<T>(other, _comparer);
            var root = Root;
            GetBoundsIndices(out int start, out int end);
            bool modified = false;
            for (int i = end; i >= start; i--)
            {
                if (!keep.Contains(root._items[i]))
                {
                    root._items.RemoveAt(i);
                    modified = true;
                }
            }
            if (modified) root._version++;
        }

        public void ExceptWith(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            if (ReferenceEquals(other, this)) { Clear(); return; }
            using var e = other.GetEnumerator();
            while (e.MoveNext()) Remove(e.Current);
        }

        public void SymmetricExceptWith(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            if (ReferenceEquals(other, this)) { Clear(); return; }
            var seen = new SortedSet<T>(other, _comparer);
            using var e = seen.GetEnumerator();
            while (e.MoveNext())
            {
                if (!Remove(e.Current)) Add(e.Current);
            }
        }

        public bool IsSubsetOf(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            if (Count == 0) return true;
            var set = new SortedSet<T>(other, _comparer);
            GetBoundsIndices(out int start, out int end);
            var items = Items;
            for (int i = start; i <= end; i++) if (!set.Contains(items[i])) return false;
            return true;
        }

        public bool IsProperSubsetOf(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            var set = new SortedSet<T>(other, _comparer);
            return Count < set.Count && IsSubsetOf(set);
        }

        public bool IsSupersetOf(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            using var e = other.GetEnumerator();
            while (e.MoveNext()) if (!Contains(e.Current)) return false;
            return true;
        }

        public bool IsProperSupersetOf(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            var set = new SortedSet<T>(other, _comparer);
            return Count > set.Count && IsSupersetOf(set);
        }

        public bool Overlaps(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            if (Count == 0) return false;
            using var e = other.GetEnumerator();
            while (e.MoveNext()) if (Contains(e.Current)) return true;
            return false;
        }

        public bool SetEquals(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            var set = new SortedSet<T>(other, _comparer);
            if (set.Count != Count) return false;
            GetBoundsIndices(out int start, out int end);
            var items = Items;
            for (int i = start; i <= end; i++) if (!set.Contains(items[i])) return false;
            return true;
        }

        public Enumerator GetEnumerator() => new Enumerator(this);
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        public static IEqualityComparer<SortedSet<T>> CreateSetComparer()
            => new SetEqualityComparer(EqualityComparer<T>.Default);

        public static IEqualityComparer<SortedSet<T>> CreateSetComparer(IEqualityComparer<T> comparer)
        {
            if (comparer == null) throw new ArgumentNullException(nameof(comparer));
            return new SetEqualityComparer(comparer);
        }

        private sealed class SetEqualityComparer : IEqualityComparer<SortedSet<T>>
        {
            private readonly IEqualityComparer<T> _comparer;

            public SetEqualityComparer(IEqualityComparer<T> comparer)
            {
                _comparer = comparer;
            }

            public bool Equals(SortedSet<T> x, SortedSet<T> y)
            {
                if (ReferenceEquals(x, y)) return true;
                if (x == null || y == null) return false;
                if (x.Count != y.Count) return false;
                using var e = ((IEnumerable<T>)x).GetEnumerator();
                while (e.MoveNext())
                {
                    if (!Contains(y, e.Current)) return false;
                }
                return true;
            }

            public int GetHashCode(SortedSet<T> obj)
            {
                if (obj == null) return 0;
                int hash = 0;
                using var e = ((IEnumerable<T>)obj).GetEnumerator();
                while (e.MoveNext())
                {
                    hash ^= _comparer.GetHashCode(e.Current);
                }
                return hash;
            }

            private bool Contains(SortedSet<T> set, T item)
            {
                using var e = ((IEnumerable<T>)set).GetEnumerator();
                while (e.MoveNext())
                {
                    if (_comparer.Equals(e.Current, item)) return true;
                }
                return false;
            }
        }

        public sealed class Enumerator : IEnumerator<T>, IEnumerator, IDisposable
        {
            private readonly SortedSet<T> _set;
            private readonly int _version;
            private int _index;
            private int _end;
            private int _start;
            private T _current;
            private bool _started;
            private bool _ended;

            internal Enumerator(SortedSet<T> set)
            {
                _set = set;
                _version = set.Root._version;
                set.GetBoundsIndices(out _start, out _end);
                _index = _start - 1;
                _current = default;
                _started = false;
                _ended = false;
            }

            public T Current => _current;
            object IEnumerator.Current
            {
                get
                {
                    if (!_started || _ended)
                        throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                    return _current;
                }
            }

            public bool MoveNext()
            {
                if (_version != _set.Root._version)
                    throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                _started = true;
                if (_ended) return false;
                _index++;
                if (_index <= _end)
                {
                    _current = _set.Items[_index];
                    return true;
                }
                _ended = true;
                _current = default;
                return false;
            }

            public void Reset()
            {
                if (_version != _set.Root._version)
                    throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                _set.GetBoundsIndices(out _start, out _end);
                _index = _start - 1;
                _current = default;
                _started = false;
                _ended = false;
            }

            public void Dispose() { }
        }
    }

    /// <summary>
    /// 保持插入顺序的泛型字典（对齐 .NET 9/11 System.Collections.Generic.OrderedDictionary&lt;TKey, TValue&gt;）。
    /// </summary>
    public class OrderedDictionary<TKey, TValue> : IDictionary<TKey, TValue>, IReadOnlyDictionary<TKey, TValue>
    {
        private readonly List<TKey> _keys;
        private readonly List<TValue> _values;
        private readonly IEqualityComparer<TKey> _comparer;

        public OrderedDictionary() : this(0, null) { }
        public OrderedDictionary(int capacity) : this(capacity, null) { }
        public OrderedDictionary(IEqualityComparer<TKey> comparer) : this(0, comparer) { }
        public OrderedDictionary(int capacity, IEqualityComparer<TKey> comparer)
        {
            _keys = new List<TKey>(capacity);
            _values = new List<TValue>(capacity);
            _comparer = comparer;
        }
        public OrderedDictionary(IDictionary<TKey, TValue> dictionary) : this(dictionary, null) { }
        public OrderedDictionary(IDictionary<TKey, TValue> dictionary, IEqualityComparer<TKey> comparer) : this(dictionary != null ? dictionary.Count : 0, comparer)
        {
            if (dictionary == null) throw new ArgumentNullException("dictionary");
            using var e = dictionary.GetEnumerator();
            while (e.MoveNext()) Add(e.Current.Key, e.Current.Value);
        }
        public OrderedDictionary(IEnumerable<KeyValuePair<TKey, TValue>> collection) : this(collection, null) { }
        public OrderedDictionary(IEnumerable<KeyValuePair<TKey, TValue>> collection, IEqualityComparer<TKey> comparer) : this(0, comparer)
        {
            if (collection == null) throw new ArgumentNullException("collection");
            using var e = collection.GetEnumerator();
            while (e.MoveNext()) Add(e.Current.Key, e.Current.Value);
        }

        public int Count => _keys.Count;
        public int Capacity => _keys.Capacity;
        public int EnsureCapacity(int capacity)
        {
            if (_keys.Capacity < capacity) { _keys.Capacity = capacity; _values.Capacity = capacity; }
            return _keys.Capacity;
        }
        public void TrimExcess() { _keys.TrimExcess(); _values.TrimExcess(); }
        public void TrimExcess(int capacity)
        {
            if (capacity < _keys.Count) throw new ArgumentOutOfRangeException("capacity");
            _keys.Capacity = capacity;
            _values.Capacity = capacity;
        }
        public bool TryAdd(TKey key, TValue value, out int index)
        {
            int i = IndexOf(key);
            if (i >= 0) { index = i; return false; }
            index = _keys.Count;
            _keys.Add(key);
            _values.Add(value);
            return true;
        }
        public bool TryGetValue(TKey key, out TValue value, out int index)
        {
            int i = IndexOf(key);
            if (i >= 0) { value = _values[i]; index = i; return true; }
            value = default(TValue);
            index = -1;
            return false;
        }
        public bool Remove(TKey key, out TValue value)
        {
            int i = IndexOf(key);
            if (i < 0) { value = default(TValue); return false; }
            value = _values[i];
            _keys.RemoveAt(i);
            _values.RemoveAt(i);
            return true;
        }
        public void SetAt(int index, TKey key, TValue value)
        {
            _keys[index] = key;
            _values[index] = value;
        }
        public KeyCollection Keys => new KeyCollection(_keys);
        public ValueCollection Values => new ValueCollection(_values);
        public IEqualityComparer<TKey> Comparer => _comparer ?? EqualityComparer<TKey>.Default;
        ICollection<TKey> IDictionary<TKey, TValue>.Keys => _keys;
        ICollection<TValue> IDictionary<TKey, TValue>.Values => _values;
        IEnumerable<TKey> IReadOnlyDictionary<TKey, TValue>.Keys => _keys;
        IEnumerable<TValue> IReadOnlyDictionary<TKey, TValue>.Values => _values;
        bool ICollection<KeyValuePair<TKey, TValue>>.IsReadOnly => false;
        void ICollection<KeyValuePair<TKey, TValue>>.Add(KeyValuePair<TKey, TValue> item) => Add(item.Key, item.Value);
        bool ICollection<KeyValuePair<TKey, TValue>>.Contains(KeyValuePair<TKey, TValue> item)
            => TryGetValue(item.Key, out var v) && CompilerIntrinsics.GenericEquals(v, item.Value);
        void ICollection<KeyValuePair<TKey, TValue>>.CopyTo(KeyValuePair<TKey, TValue>[] array, int arrayIndex)
        {
            if (array == null) throw new ArgumentNullException("array");
            for (int i = 0; i < _keys.Count; i++) array[arrayIndex + i] = new KeyValuePair<TKey, TValue>(_keys[i], _values[i]);
        }
        bool ICollection<KeyValuePair<TKey, TValue>>.Remove(KeyValuePair<TKey, TValue> item)
            => TryGetValue(item.Key, out var v) && CompilerIntrinsics.GenericEquals(v, item.Value) && Remove(item.Key);

        private bool KeyEquals(TKey a, TKey b)
            => _comparer != null ? _comparer.Equals(a, b) : CompilerIntrinsics.GenericEquals(a, b);

        public int IndexOf(TKey key)
        {
            for (int i = 0; i < _keys.Count; i++)
                if (KeyEquals(_keys[i], key)) return i;
            return -1;
        }

        public bool ContainsKey(TKey key) => IndexOf(key) >= 0;
        public bool ContainsValue(TValue value) => _values.Contains(value);

        public TValue this[TKey key]
        {
            get
            {
                int i = IndexOf(key);
                if (i < 0) throw new KeyNotFoundException();
                return _values[i];
            }
            set
            {
                int i = IndexOf(key);
                if (i >= 0) _values[i] = value;
                else { _keys.Add(key); _values.Add(value); }
            }
        }

        public void Add(TKey key, TValue value)
        {
            if (IndexOf(key) >= 0) throw new ArgumentException("Duplicate key.");
            _keys.Add(key);
            _values.Add(value);
        }

        public bool TryAdd(TKey key, TValue value)
        {
            if (IndexOf(key) >= 0) return false;
            _keys.Add(key);
            _values.Add(value);
            return true;
        }

        public void Insert(int index, TKey key, TValue value)
        {
            if (IndexOf(key) >= 0) throw new ArgumentException("Duplicate key.");
            _keys.Insert(index, key);
            _values.Insert(index, value);
        }

        public bool TryGetValue(TKey key, out TValue value)
        {
            int i = IndexOf(key);
            if (i >= 0) { value = _values[i]; return true; }
            value = default(TValue);
            return false;
        }

        public bool Remove(TKey key)
        {
            int i = IndexOf(key);
            if (i < 0) return false;
            _keys.RemoveAt(i);
            _values.RemoveAt(i);
            return true;
        }

        public void RemoveAt(int index) { _keys.RemoveAt(index); _values.RemoveAt(index); }
        public void Clear() { _keys.Clear(); _values.Clear(); }
        public KeyValuePair<TKey, TValue> GetAt(int index) => new KeyValuePair<TKey, TValue>(_keys[index], _values[index]);
        public void SetAt(int index, TValue value) => _values[index] = value;

        public Enumerator GetEnumerator() => new Enumerator(this);

        IEnumerator<KeyValuePair<TKey, TValue>> IEnumerable<KeyValuePair<TKey, TValue>>.GetEnumerator() => GetEnumerator();

        private List<KeyValuePair<TKey, TValue>> CreateSnapshot()
        {
            var list = new List<KeyValuePair<TKey, TValue>>(_keys.Count);
            for (int i = 0; i < _keys.Count; i++) list.Add(new KeyValuePair<TKey, TValue>(_keys[i], _values[i]));
            return list;
        }

        public sealed class KeyCollection : ICollection<TKey>, IReadOnlyCollection<TKey>
        {
            private readonly List<TKey> _items;

            internal KeyCollection(List<TKey> items)
            {
                _items = items;
            }

            public int Count => _items.Count;
            public bool IsReadOnly => true;
            public TKey this[int index] => _items[index];

            public bool Contains(TKey item)
            {
                for (int i = 0; i < _items.Count; i++)
                {
                    if (EqualityComparer<TKey>.Default.Equals(_items[i], item)) return true;
                }
                return false;
            }

            public void CopyTo(TKey[] array, int index) => _items.CopyTo(array, index);
            public IEnumerator<TKey> GetEnumerator() => _items.GetEnumerator();
            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
            public void Add(TKey item) => throw new NotSupportedException("Collection is read-only.");
            public void Clear() => throw new NotSupportedException("Collection is read-only.");
            public bool Remove(TKey item) => throw new NotSupportedException("Collection is read-only.");
        }

        public sealed class ValueCollection : ICollection<TValue>, IReadOnlyCollection<TValue>
        {
            private readonly List<TValue> _items;

            internal ValueCollection(List<TValue> items)
            {
                _items = items;
            }

            public int Count => _items.Count;
            public bool IsReadOnly => true;
            public TValue this[int index] => _items[index];

            public bool Contains(TValue item)
            {
                for (int i = 0; i < _items.Count; i++)
                {
                    if (EqualityComparer<TValue>.Default.Equals(_items[i], item)) return true;
                }
                return false;
            }

            public void CopyTo(TValue[] array, int index) => _items.CopyTo(array, index);
            public IEnumerator<TValue> GetEnumerator() => _items.GetEnumerator();
            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
            public void Add(TValue item) => throw new NotSupportedException("Collection is read-only.");
            public void Clear() => throw new NotSupportedException("Collection is read-only.");
            public bool Remove(TValue item) => throw new NotSupportedException("Collection is read-only.");
        }

        public sealed class Enumerator : IEnumerator<KeyValuePair<TKey, TValue>>, IEnumerator, IDisposable
        {
            private readonly List<KeyValuePair<TKey, TValue>> _items;
            private int _index;

            internal Enumerator(OrderedDictionary<TKey, TValue> dictionary)
            {
                _items = dictionary.CreateSnapshot();
                _index = -1;
            }

            public KeyValuePair<TKey, TValue> Current => _items[_index];
            object IEnumerator.Current => Current;
            public bool MoveNext()
            {
                _index++;
                return _index < _items.Count;
            }
            public void Reset() => _index = -1;
            public void Dispose() { }
        }
    }
}
