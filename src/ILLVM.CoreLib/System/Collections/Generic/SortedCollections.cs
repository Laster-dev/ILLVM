using System.Collections;
using System.Runtime.CompilerServices;

namespace System.Collections.Generic
{
    /// <summary>
    /// 按键排序的键值对集合（对齐 System.Collections.Generic.SortedList&lt;TKey, TValue&gt;，二分查找、零 GC、全 ARC 托管）。
    /// </summary>
    public class SortedList<TKey, TValue> : IDictionary<TKey, TValue>, IReadOnlyDictionary<TKey, TValue>
    {
        private readonly List<TKey> _keys;
        private readonly List<TValue> _values;
        private readonly IComparer<TKey> _comparer;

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
        public IList<TKey> Keys => _keys;
        public IList<TValue> Values => _values;
        public void TrimExcess() { _keys.TrimExcess(); _values.TrimExcess(); }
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

        private int CompareKeys(TKey a, TKey b)
            => _comparer != null ? _comparer.Compare(a, b) : CompilerIntrinsics.GenericCompare(a, b);

        public int IndexOfKey(TKey key)
        {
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
                int i = IndexOfKey(key);
                if (i >= 0) _values[i] = value;
                else { int ins = ~i; _keys.Insert(ins, key); _values.Insert(ins, value); }
            }
        }

        public void Add(TKey key, TValue value)
        {
            int i = IndexOfKey(key);
            if (i >= 0) throw new ArgumentException("An entry with the same key already exists.");
            int ins = ~i;
            _keys.Insert(ins, key);
            _values.Insert(ins, value);
        }

        public bool TryAdd(TKey key, TValue value)
        {
            int i = IndexOfKey(key);
            if (i >= 0) return false;
            int ins = ~i;
            _keys.Insert(ins, key);
            _values.Insert(ins, value);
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
            return true;
        }

        public void RemoveAt(int index) { _keys.RemoveAt(index); _values.RemoveAt(index); }
        public void Clear() { _keys.Clear(); _values.Clear(); }
        public TKey GetKeyAtIndex(int index) => _keys[index];
        public TValue GetValueAtIndex(int index) => _values[index];
        public void SetValueAtIndex(int index, TValue value) => _values[index] = value;

        public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator()
        {
            var list = new List<KeyValuePair<TKey, TValue>>(_keys.Count);
            for (int i = 0; i < _keys.Count; i++) list.Add(new KeyValuePair<TKey, TValue>(_keys[i], _values[i]));
            return ((IEnumerable<KeyValuePair<TKey, TValue>>)list).GetEnumerator();
        }
    }

    /// <summary>
    /// 按键排序的泛型字典（对齐 System.Collections.Generic.SortedDictionary&lt;TKey, TValue&gt;，零 GC、全 ARC 托管）。
    /// </summary>
    public class SortedDictionary<TKey, TValue> : IDictionary<TKey, TValue>, IReadOnlyDictionary<TKey, TValue>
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
        public void CopyTo(KeyValuePair<TKey, TValue>[] array, int index) => ((ICollection<KeyValuePair<TKey, TValue>>)_inner).CopyTo(array, index);
        ICollection<TKey> IDictionary<TKey, TValue>.Keys => _inner.Keys;
        ICollection<TValue> IDictionary<TKey, TValue>.Values => _inner.Values;
        IEnumerable<TKey> IReadOnlyDictionary<TKey, TValue>.Keys => _inner.Keys;
        IEnumerable<TValue> IReadOnlyDictionary<TKey, TValue>.Values => _inner.Values;
        bool ICollection<KeyValuePair<TKey, TValue>>.IsReadOnly => false;
        void ICollection<KeyValuePair<TKey, TValue>>.Add(KeyValuePair<TKey, TValue> item) => _inner.Add(item.Key, item.Value);
        bool ICollection<KeyValuePair<TKey, TValue>>.Contains(KeyValuePair<TKey, TValue> item) => ((ICollection<KeyValuePair<TKey, TValue>>)_inner).Contains(item);
        void ICollection<KeyValuePair<TKey, TValue>>.CopyTo(KeyValuePair<TKey, TValue>[] array, int arrayIndex) => ((ICollection<KeyValuePair<TKey, TValue>>)_inner).CopyTo(array, arrayIndex);
        bool ICollection<KeyValuePair<TKey, TValue>>.Remove(KeyValuePair<TKey, TValue> item) => ((ICollection<KeyValuePair<TKey, TValue>>)_inner).Remove(item);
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

        IEnumerator<KeyValuePair<TKey, TValue>> IEnumerable<KeyValuePair<TKey, TValue>>.GetEnumerator() => GetEnumerator();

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
            private readonly List<KeyValuePair<TKey, TValue>> _items;
            private int _index;

            internal Enumerator(SortedDictionary<TKey, TValue> dictionary)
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

    /// <summary>
    /// 按序维护的不重复元素集合（对齐 System.Collections.Generic.SortedSet&lt;T&gt;，零 GC、全 ARC 托管）。
    /// </summary>
    public class SortedSet<T> : ICollection<T>, IReadOnlyCollection<T>, IReadOnlySet<T>, ISet<T>
    {
        private readonly List<T> _items = new List<T>();
        private readonly IComparer<T> _comparer;

        public SortedSet() : this((IComparer<T>)null) { }
        public SortedSet(IComparer<T> comparer) { _comparer = comparer; }
        public SortedSet(IEnumerable<T> collection) : this(collection, null) { }
        public SortedSet(IEnumerable<T> collection, IComparer<T> comparer) : this(comparer)
        {
            if (collection == null) throw new ArgumentNullException("collection");
            using var e = collection.GetEnumerator();
            while (e.MoveNext()) Add(e.Current);
        }

        public int Count => _items.Count;
        public IComparer<T> Comparer => _comparer ?? Comparer<T>.Default;
        bool ICollection<T>.IsReadOnly => false;
        void ICollection<T>.Add(T item) => Add(item);
        public T Min => _items.Count > 0 ? _items[0] : default(T);
        public T Max => _items.Count > 0 ? _items[_items.Count - 1] : default(T);

        private int CompareItems(T a, T b)
            => _comparer != null ? _comparer.Compare(a, b) : CompilerIntrinsics.GenericCompare(a, b);

        private int BinarySearch(T item)
        {
            int lo = 0, hi = _items.Count - 1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                int c = CompareItems(_items[mid], item);
                if (c == 0) return mid;
                if (c < 0) lo = mid + 1;
                else hi = mid - 1;
            }
            return ~lo;
        }

        public bool Add(T item)
        {
            int i = BinarySearch(item);
            if (i >= 0) return false;
            _items.Insert(~i, item);
            return true;
        }

        public bool Contains(T item) => BinarySearch(item) >= 0;

        public bool Remove(T item)
        {
            int i = BinarySearch(item);
            if (i < 0) return false;
            _items.RemoveAt(i);
            return true;
        }

        public bool TryGetValue(T equalValue, out T actualValue)
        {
            int i = BinarySearch(equalValue);
            if (i >= 0) { actualValue = _items[i]; return true; }
            actualValue = default(T);
            return false;
        }

        public void Clear() => _items.Clear();
        public void CopyTo(T[] array) => CopyTo(array, 0, _items.Count);
        public void CopyTo(T[] array, int index = 0) => _items.CopyTo(array, index);
        public void CopyTo(T[] array, int index, int count)
        {
            if (array == null) throw new ArgumentNullException("array");
            for (int i = 0; i < count && i < _items.Count; i++) array[index + i] = _items[i];
        }
        public IEnumerable<T> Reverse()
        {
            for (int i = _items.Count - 1; i >= 0; i--) yield return _items[i];
        }
        public SortedSet<T> GetViewBetween(T lowerValue, T upperValue)
        {
            var view = new SortedSet<T>(_comparer);
            for (int i = 0; i < _items.Count; i++)
            {
                if (CompareItems(_items[i], lowerValue) >= 0 && CompareItems(_items[i], upperValue) <= 0)
                    view.Add(_items[i]);
            }
            return view;
        }
        public int RemoveWhere(Predicate<T> match)
        {
            if (match == null) throw new ArgumentNullException("match");
            int removed = 0;
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                if (match(_items[i])) { _items.RemoveAt(i); removed++; }
            }
            return removed;
        }
        public void UnionWith(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            using var e = other.GetEnumerator();
            while (e.MoveNext()) Add(e.Current);
        }
        public void IntersectWith(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            var keep = new SortedSet<T>(other, _comparer);
            for (int i = _items.Count - 1; i >= 0; i--)
                if (!keep.Contains(_items[i])) _items.RemoveAt(i);
        }
        public void ExceptWith(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            using var e = other.GetEnumerator();
            while (e.MoveNext()) Remove(e.Current);
        }
        public void SymmetricExceptWith(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            var seen = new SortedSet<T>(other, _comparer);
            using var e = seen.GetEnumerator();
            while (e.MoveNext())
            {
                if (!Remove(e.Current)) Add(e.Current);
            }
        }
        public bool IsSubsetOf(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            var set = new SortedSet<T>(other, _comparer);
            for (int i = 0; i < _items.Count; i++) if (!set.Contains(_items[i])) return false;
            return true;
        }
        public bool IsProperSubsetOf(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            var set = new SortedSet<T>(other, _comparer);
            return _items.Count < set.Count && IsSubsetOf(set);
        }
        public bool IsSupersetOf(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            using var e = other.GetEnumerator();
            while (e.MoveNext()) if (!Contains(e.Current)) return false;
            return true;
        }
        public bool IsProperSupersetOf(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            var set = new SortedSet<T>(other, _comparer);
            return _items.Count > set.Count && IsSupersetOf(set);
        }
        public bool Overlaps(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            using var e = other.GetEnumerator();
            while (e.MoveNext()) if (Contains(e.Current)) return true;
            return false;
        }
        public bool SetEquals(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            var set = new SortedSet<T>(other, _comparer);
            if (set.Count != _items.Count) return false;
            for (int i = 0; i < _items.Count; i++) if (!set.Contains(_items[i])) return false;
            return true;
        }
        public Enumerator GetEnumerator() => new Enumerator(this);

        IEnumerator<T> IEnumerable<T>.GetEnumerator() => GetEnumerator();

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
            private readonly List<T> _items;
            private int _index;

            internal Enumerator(SortedSet<T> set)
            {
                _items = set._items;
                _index = -1;
            }

            public T Current => _items[_index];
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
