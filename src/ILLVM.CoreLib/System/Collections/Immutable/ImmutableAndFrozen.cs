using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace System.Collections.Immutable
{
    /// <summary>不可变数组值类型（对齐 System.Collections.Immutable.ImmutableArray&lt;T&gt;，零额外堆头开销）。</summary>
    public readonly struct ImmutableArray<T> : IEnumerable<T>
    {
        public static readonly ImmutableArray<T> Empty = new ImmutableArray<T>(Array.Empty<T>());
        private readonly T[] _array;

        internal ImmutableArray(T[] array) { _array = array; }

        public bool IsDefault => _array == null;
        public bool IsEmpty => _array == null || _array.Length == 0;
        public bool IsDefaultOrEmpty => IsEmpty;
        public int Length => _array == null ? 0 : _array.Length;
        public T this[int index] => _array[index];

        public ReadOnlySpan<T> AsSpan() => _array == null ? ReadOnlySpan<T>.Empty : new ReadOnlySpan<T>(_array);

        public ImmutableArray<T> Add(T value)
        {
            int len = Length;
            T[] next = new T[len + 1];
            for (int i = 0; i < len; i++) next[i] = _array[i];
            next[len] = value;
            return new ImmutableArray<T>(next);
        }

        public ImmutableArray<T> Insert(int index, T item)
        {
            int len = Length;
            if (index < 0 || index > len) throw new ArgumentOutOfRangeException("index");
            T[] next = new T[len + 1];
            for (int i = 0; i < index; i++) next[i] = _array[i];
            next[index] = item;
            for (int i = index; i < len; i++) next[i + 1] = _array[i];
            return new ImmutableArray<T>(next);
        }

        public ImmutableArray<T> RemoveAt(int index)
        {
            int len = Length;
            if (index < 0 || index >= len) throw new ArgumentOutOfRangeException("index");
            T[] next = new T[len - 1];
            for (int i = 0; i < index; i++) next[i] = _array[i];
            for (int i = index + 1; i < len; i++) next[i - 1] = _array[i];
            return new ImmutableArray<T>(next);
        }

        public ImmutableArray<T> SetItem(int index, T value)
        {
            int len = Length;
            if (index < 0 || index >= len) throw new ArgumentOutOfRangeException("index");
            T[] next = new T[len];
            for (int i = 0; i < len; i++) next[i] = _array[i];
            next[index] = value;
            return new ImmutableArray<T>(next);
        }

        public int IndexOf(T item)
        {
            int len = Length;
            for (int i = 0; i < len; i++)
                if (CompilerIntrinsics.GenericEquals(_array[i], item)) return i;
            return -1;
        }

        public bool Contains(T item) => IndexOf(item) >= 0;
        public T[] ToArray() => AsSpan().ToArray();

        public IEnumerator<T> GetEnumerator() => new Enum(_array ?? Array.Empty<T>());

        private sealed class Enum : IEnumerator<T>
        {
            private readonly T[] _a; private int _i = -1;
            public Enum(T[] a) { _a = a; }
            public T Current => _a[_i];
            public bool MoveNext() { _i++; return _i < _a.Length; }
            public void Reset() => _i = -1;
            public void Dispose() { }
        }
    }

    public static class ImmutableArray
    {
        public static ImmutableArray<T> Create<T>() => ImmutableArray<T>.Empty;
        public static ImmutableArray<T> Create<T>(T item) => new ImmutableArray<T>(new T[] { item });
        public static ImmutableArray<T> Create<T>(T item1, T item2) => new ImmutableArray<T>(new T[] { item1, item2 });
        public static ImmutableArray<T> Create<T>(T item1, T item2, T item3) => new ImmutableArray<T>(new T[] { item1, item2, item3 });
        public static ImmutableArray<T> Create<T>(params T[] items)
        {
            if (items == null || items.Length == 0) return ImmutableArray<T>.Empty;
            T[] copy = new T[items.Length];
            for (int i = 0; i < items.Length; i++) copy[i] = items[i];
            return new ImmutableArray<T>(copy);
        }
        public static ImmutableArray<T> CreateRange<T>(IEnumerable<T> items)
        {
            var list = new List<T>(items);
            return new ImmutableArray<T>(list.ToArray());
        }
    }

    /// <summary>不可变列表（对齐 System.Collections.Immutable.ImmutableList&lt;T&gt;）。</summary>
    public sealed class ImmutableList<T> : IReadOnlyList<T>
    {
        public static readonly ImmutableList<T> Empty = new ImmutableList<T>(Array.Empty<T>());
        private readonly T[] _items;

        internal ImmutableList(T[] items) { _items = items; }
        public int Count => _items.Length;
        public bool IsEmpty => _items.Length == 0;
        public T this[int index] => _items[index];

        public ImmutableList<T> Add(T value)
        {
            T[] next = new T[_items.Length + 1];
            for (int i = 0; i < _items.Length; i++) next[i] = _items[i];
            next[_items.Length] = value;
            return new ImmutableList<T>(next);
        }

        public ImmutableList<T> SetItem(int index, T value)
        {
            T[] next = new T[_items.Length];
            for (int i = 0; i < _items.Length; i++) next[i] = _items[i];
            next[index] = value;
            return new ImmutableList<T>(next);
        }

        public ImmutableList<T> RemoveAt(int index)
        {
            T[] next = new T[_items.Length - 1];
            for (int i = 0; i < index; i++) next[i] = _items[i];
            for (int i = index + 1; i < _items.Length; i++) next[i - 1] = _items[i];
            return new ImmutableList<T>(next);
        }

        public bool Contains(T value)
        {
            for (int i = 0; i < _items.Length; i++)
                if (CompilerIntrinsics.GenericEquals(_items[i], value)) return true;
            return false;
        }

        public IEnumerator<T> GetEnumerator() => new ImmutableArray<T>(_items).GetEnumerator();
    }

    /// <summary>不可变字典（对齐 System.Collections.Immutable.ImmutableDictionary&lt;TKey, TValue&gt;）。</summary>
    public sealed class ImmutableDictionary<TKey, TValue> : IReadOnlyDictionary<TKey, TValue>
    {
        public static readonly ImmutableDictionary<TKey, TValue> Empty = new ImmutableDictionary<TKey, TValue>(new Dictionary<TKey, TValue>());
        private readonly Dictionary<TKey, TValue> _dict;

        internal ImmutableDictionary(Dictionary<TKey, TValue> dict) { _dict = dict; }
        public int Count => _dict.Count;
        public bool IsEmpty => _dict.Count == 0;
        public TValue this[TKey key] => _dict[key];
        public IEnumerable<TKey> Keys => _dict.Keys;
        public IEnumerable<TValue> Values => _dict.Values;
        public bool ContainsKey(TKey key) => _dict.ContainsKey(key);
        public bool TryGetValue(TKey key, out TValue value) => _dict.TryGetValue(key, out value);

        public ImmutableDictionary<TKey, TValue> SetItem(TKey key, TValue value)
        {
            var copy = CloneDict();
            copy[key] = value;
            return new ImmutableDictionary<TKey, TValue>(copy);
        }

        public ImmutableDictionary<TKey, TValue> Add(TKey key, TValue value)
        {
            var copy = CloneDict();
            copy.Add(key, value);
            return new ImmutableDictionary<TKey, TValue>(copy);
        }

        public ImmutableDictionary<TKey, TValue> Remove(TKey key)
        {
            if (!_dict.ContainsKey(key)) return this;
            var copy = CloneDict();
            copy.Remove(key);
            return new ImmutableDictionary<TKey, TValue>(copy);
        }

        private Dictionary<TKey, TValue> CloneDict()
        {
            var copy = new Dictionary<TKey, TValue>(_dict.Count + 1);
            foreach (KeyValuePair<TKey, TValue> kv in _dict) copy[kv.Key] = kv.Value;
            return copy;
        }

        public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator() => ((IEnumerable<KeyValuePair<TKey, TValue>>)_dict).GetEnumerator();
    }

    /// <summary>不可变哈希集合（对齐 System.Collections.Immutable.ImmutableHashSet&lt;T&gt;）。</summary>
    public sealed class ImmutableHashSet<T> : IReadOnlySet<T>
    {
        public static readonly ImmutableHashSet<T> Empty = new ImmutableHashSet<T>(new HashSet<T>());
        private readonly HashSet<T> _set;

        internal ImmutableHashSet(HashSet<T> set) { _set = set; }
        public int Count => _set.Count;
        public bool IsEmpty => _set.Count == 0;
        public bool Contains(T item) => _set.Contains(item);

        public ImmutableHashSet<T> Add(T item)
        {
            if (_set.Contains(item)) return this;
            var copy = new HashSet<T>(_set);
            copy.Add(item);
            return new ImmutableHashSet<T>(copy);
        }

        public ImmutableHashSet<T> Remove(T item)
        {
            if (!_set.Contains(item)) return this;
            var copy = new HashSet<T>(_set);
            copy.Remove(item);
            return new ImmutableHashSet<T>(copy);
        }

        public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)_set).GetEnumerator();
    }
}

namespace System.Collections.Frozen
{
    /// <summary>高读性能冻结只读字典（对齐 .NET 8/11 System.Collections.Frozen.FrozenDictionary&lt;TKey, TValue&gt;）。</summary>
    public sealed class FrozenDictionary<TKey, TValue> : IReadOnlyDictionary<TKey, TValue>
    {
        private readonly Dictionary<TKey, TValue> _dict;
        private readonly TKey[] _keys;
        private readonly TValue[] _values;

        internal FrozenDictionary(IEnumerable<KeyValuePair<TKey, TValue>> source, IEqualityComparer<TKey> comparer)
        {
            _dict = new Dictionary<TKey, TValue>(comparer);
            var kl = new List<TKey>();
            var vl = new List<TValue>();
            using var e = source.GetEnumerator();
            while (e.MoveNext())
            {
                var kv = e.Current;
                if (!_dict.ContainsKey(kv.Key)) { kl.Add(kv.Key); vl.Add(kv.Value); }
                _dict[kv.Key] = kv.Value;
            }
            _keys = kl.ToArray();
            _values = vl.ToArray();
        }

        public int Count => _dict.Count;
        public Immutable.ImmutableArray<TKey> Keys => new Immutable.ImmutableArray<TKey>(_keys);
        public Immutable.ImmutableArray<TValue> Values => new Immutable.ImmutableArray<TValue>(_values);
        IEnumerable<TKey> IReadOnlyDictionary<TKey, TValue>.Keys => _keys;
        IEnumerable<TValue> IReadOnlyDictionary<TKey, TValue>.Values => _values;
        public TValue this[TKey key] => _dict[key];
        public bool ContainsKey(TKey key) => _dict.ContainsKey(key);
        public bool TryGetValue(TKey key, out TValue value) => _dict.TryGetValue(key, out value);
        public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator() => ((IEnumerable<KeyValuePair<TKey, TValue>>)_dict).GetEnumerator();
    }

    /// <summary>高读性能冻结只读集合（对齐 .NET 8/11 System.Collections.Frozen.FrozenSet&lt;T&gt;）。</summary>
    public sealed class FrozenSet<T> : IReadOnlySet<T>
    {
        private readonly HashSet<T> _set;
        private readonly T[] _items;

        internal FrozenSet(IEnumerable<T> source, IEqualityComparer<T> comparer)
        {
            _set = new HashSet<T>(comparer);
            var list = new List<T>();
            using var e = source.GetEnumerator();
            while (e.MoveNext())
                if (_set.Add(e.Current)) list.Add(e.Current);
            _items = list.ToArray();
        }

        public int Count => _set.Count;
        public Immutable.ImmutableArray<T> Items => new Immutable.ImmutableArray<T>(_items);
        public bool Contains(T item) => _set.Contains(item);
        public IEnumerator<T> GetEnumerator() => new Immutable.ImmutableArray<T>(_items).GetEnumerator();
    }

    public static class FrozenDictionary
    {
        public static FrozenDictionary<TKey, TValue> ToFrozenDictionary<TKey, TValue>(this IEnumerable<KeyValuePair<TKey, TValue>> source, IEqualityComparer<TKey> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            return new FrozenDictionary<TKey, TValue>(source, comparer);
        }
    }

    public static class FrozenSet
    {
        public static FrozenSet<T> ToFrozenSet<T>(this IEnumerable<T> source, IEqualityComparer<T> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            return new FrozenSet<T>(source, comparer);
        }

        public static FrozenSet<T> ToFrozenSet<T>(this Immutable.ImmutableArray<T> source, IEqualityComparer<T> comparer = null)
        {
            var list = new List<T>(source.Length);
            for (int i = 0; i < source.Length; i++) list.Add(source[i]);
            return new FrozenSet<T>(list, comparer);
        }
    }
}
