using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace System.Collections.Immutable
{
    public sealed class ImmutableSortedDictionary<TKey, TValue> : IReadOnlyDictionary<TKey, TValue>, IImmutableDictionary<TKey, TValue>
    {
        public static readonly ImmutableSortedDictionary<TKey, TValue> Empty = new ImmutableSortedDictionary<TKey, TValue>(Array.Empty<TKey>(), Array.Empty<TValue>(), null, null);
        private readonly TKey[] _keys;
        private readonly TValue[] _values;
        private readonly IComparer<TKey> _keyComparer;
        private readonly IEqualityComparer<TValue> _valueComparer;

        internal ImmutableSortedDictionary(TKey[] keys, TValue[] values, IComparer<TKey> keyComparer, IEqualityComparer<TValue> valueComparer)
        {
            _keys = keys;
            _values = values;
            _keyComparer = keyComparer;
            _valueComparer = valueComparer;
        }

        public int Count => _keys.Length;
        public bool IsEmpty => _keys.Length == 0;
        public IComparer<TKey> KeyComparer => _keyComparer ?? Comparer<TKey>.Default;
        public IEqualityComparer<TValue> ValueComparer => _valueComparer ?? EqualityComparer<TValue>.Default;
        public IEnumerable<TKey> Keys => _keys;
        public IEnumerable<TValue> Values => _values;

        public TValue this[TKey key]
        {
            get
            {
                int idx = FindIndex(key);
                if (idx < 0) throw new KeyNotFoundException("Key not found.");
                return _values[idx];
            }
        }

        public ref readonly TValue ValueRef(TKey key)
        {
            int idx = FindIndex(key);
            if (idx < 0) throw new KeyNotFoundException("Key not found.");
            return ref _values[idx];
        }

        private int CompareKeys(TKey a, TKey b)
            => _keyComparer != null ? _keyComparer.Compare(a, b) : CompilerIntrinsics.GenericCompare(a, b);

        private int FindIndex(TKey key)
        {
            int lo = 0, hi = _keys.Length - 1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                int cmp = CompareKeys(_keys[mid], key);
                if (cmp == 0) return mid;
                if (cmp < 0) lo = mid + 1;
                else hi = mid - 1;
            }
            return ~lo;
        }

        public ImmutableSortedDictionary<TKey, TValue> Clear()
            => IsEmpty ? this : new ImmutableSortedDictionary<TKey, TValue>(Array.Empty<TKey>(), Array.Empty<TValue>(), _keyComparer, _valueComparer);

        public bool ContainsKey(TKey key) => FindIndex(key) >= 0;

        public bool TryGetValue(TKey key, out TValue value)
        {
            int idx = FindIndex(key);
            if (idx >= 0) { value = _values[idx]; return true; }
            value = default;
            return false;
        }

        public bool TryGetKey(TKey equalKey, out TKey actualKey)
        {
            int idx = FindIndex(equalKey);
            if (idx >= 0) { actualKey = _keys[idx]; return true; }
            actualKey = equalKey;
            return false;
        }

        public bool Contains(KeyValuePair<TKey, TValue> pair)
            => TryGetValue(pair.Key, out TValue v) && ValueComparer.Equals(v, pair.Value);

        public bool ContainsValue(TValue value)
        {
            var vc = ValueComparer;
            for (int i = 0; i < _values.Length; i++)
                if (vc.Equals(_values[i], value)) return true;
            return false;
        }

        public ImmutableSortedDictionary<TKey, TValue> Add(TKey key, TValue value)
        {
            int idx = FindIndex(key);
            if (idx >= 0)
            {
                if (ValueComparer.Equals(_values[idx], value)) return this;
                throw new ArgumentException("An item with the same key has already been added.");
            }
            return InsertAt(~idx, key, value);
        }

        public ImmutableSortedDictionary<TKey, TValue> SetItem(TKey key, TValue value)
        {
            int idx = FindIndex(key);
            if (idx >= 0)
            {
                if (ValueComparer.Equals(_values[idx], value)) return this;
                TValue[] nextVals = new TValue[_values.Length];
                for (int i = 0; i < _values.Length; i++) nextVals[i] = _values[i];
                nextVals[idx] = value;
                return new ImmutableSortedDictionary<TKey, TValue>(_keys, nextVals, _keyComparer, _valueComparer);
            }
            return InsertAt(~idx, key, value);
        }

        private ImmutableSortedDictionary<TKey, TValue> InsertAt(int ins, TKey key, TValue value)
        {
            int len = _keys.Length;
            TKey[] nextKeys = new TKey[len + 1];
            TValue[] nextVals = new TValue[len + 1];
            for (int i = 0; i < ins; i++) { nextKeys[i] = _keys[i]; nextVals[i] = _values[i]; }
            nextKeys[ins] = key;
            nextVals[ins] = value;
            for (int i = ins; i < len; i++) { nextKeys[i + 1] = _keys[i]; nextVals[i + 1] = _values[i]; }
            return new ImmutableSortedDictionary<TKey, TValue>(nextKeys, nextVals, _keyComparer, _valueComparer);
        }

        public ImmutableSortedDictionary<TKey, TValue> AddRange(IEnumerable<KeyValuePair<TKey, TValue>> items)
        {
            if (items == null) throw new ArgumentNullException("items");
            var b = ToBuilder();
            b.AddRange(items);
            return b.ToImmutable();
        }

        public ImmutableSortedDictionary<TKey, TValue> SetItems(IEnumerable<KeyValuePair<TKey, TValue>> items)
        {
            if (items == null) throw new ArgumentNullException("items");
            var b = ToBuilder();
            using var e = items.GetEnumerator();
            while (e.MoveNext()) b[e.Current.Key] = e.Current.Value;
            return b.ToImmutable();
        }

        public ImmutableSortedDictionary<TKey, TValue> Remove(TKey key)
        {
            int idx = FindIndex(key);
            if (idx < 0) return this;
            int len = _keys.Length;
            if (len == 1) return Clear();
            TKey[] nextKeys = new TKey[len - 1];
            TValue[] nextVals = new TValue[len - 1];
            for (int i = 0; i < idx; i++) { nextKeys[i] = _keys[i]; nextVals[i] = _values[i]; }
            for (int i = idx + 1; i < len; i++) { nextKeys[i - 1] = _keys[i]; nextVals[i - 1] = _values[i]; }
            return new ImmutableSortedDictionary<TKey, TValue>(nextKeys, nextVals, _keyComparer, _valueComparer);
        }

        public ImmutableSortedDictionary<TKey, TValue> RemoveRange(IEnumerable<TKey> keys)
        {
            if (keys == null) throw new ArgumentNullException("keys");
            var b = ToBuilder();
            bool changed = false;
            using var e = keys.GetEnumerator();
            while (e.MoveNext())
                if (b.Remove(e.Current)) changed = true;
            return changed ? b.ToImmutable() : this;
        }

        public ImmutableSortedDictionary<TKey, TValue> WithComparers(IComparer<TKey> keyComparer)
            => WithComparers(keyComparer, _valueComparer);

        public ImmutableSortedDictionary<TKey, TValue> WithComparers(IComparer<TKey> keyComparer, IEqualityComparer<TValue> valueComparer)
        {
            var b = new Builder(keyComparer, valueComparer);
            for (int i = 0; i < _keys.Length; i++) b.Add(_keys[i], _values[i]);
            return b.ToImmutable();
        }

        public Builder ToBuilder()
        {
            var b = new Builder(_keyComparer, _valueComparer);
            for (int i = 0; i < _keys.Length; i++) b.Add(_keys[i], _values[i]);
            return b;
        }

        public Enumerator GetEnumerator() => new Enumerator(_keys, _values);
        IEnumerator<KeyValuePair<TKey, TValue>> IEnumerable<KeyValuePair<TKey, TValue>>.GetEnumerator() => new Enumerator(_keys, _values);

        IImmutableDictionary<TKey, TValue> IImmutableDictionary<TKey, TValue>.Add(TKey key, TValue value) => Add(key, value);
        IImmutableDictionary<TKey, TValue> IImmutableDictionary<TKey, TValue>.AddRange(IEnumerable<KeyValuePair<TKey, TValue>> pairs) => AddRange(pairs);
        IImmutableDictionary<TKey, TValue> IImmutableDictionary<TKey, TValue>.Clear() => Clear();
        IImmutableDictionary<TKey, TValue> IImmutableDictionary<TKey, TValue>.Remove(TKey key) => Remove(key);
        IImmutableDictionary<TKey, TValue> IImmutableDictionary<TKey, TValue>.RemoveRange(IEnumerable<TKey> keys) => RemoveRange(keys);
        IImmutableDictionary<TKey, TValue> IImmutableDictionary<TKey, TValue>.SetItem(TKey key, TValue value) => SetItem(key, value);
        IImmutableDictionary<TKey, TValue> IImmutableDictionary<TKey, TValue>.SetItems(IEnumerable<KeyValuePair<TKey, TValue>> items) => SetItems(items);

        public struct Enumerator : IEnumerator<KeyValuePair<TKey, TValue>>
        {
            private readonly TKey[] _keys;
            private readonly TValue[] _values;
            private int _index;

            internal Enumerator(TKey[] keys, TValue[] values)
            {
                _keys = keys;
                _values = values;
                _index = -1;
            }

            public KeyValuePair<TKey, TValue> Current => new KeyValuePair<TKey, TValue>(_keys[_index], _values[_index]);
            public bool MoveNext()
            {
                int next = _index + 1;
                if (next < _keys.Length) { _index = next; return true; }
                return false;
            }
            public void Reset() => _index = -1;
            public void Dispose() { }
        }

        public sealed class Builder : IDictionary<TKey, TValue>, IReadOnlyDictionary<TKey, TValue>
        {
            private readonly SortedList<TKey, TValue> _list;
            private readonly IComparer<TKey> _keyComparer;
            private readonly IEqualityComparer<TValue> _valueComparer;

            internal Builder(IComparer<TKey> keyComparer, IEqualityComparer<TValue> valueComparer)
            {
                _keyComparer = keyComparer;
                _valueComparer = valueComparer;
                _list = new SortedList<TKey, TValue>(keyComparer);
            }

            public int Count => _list.Count;
            public bool IsReadOnly => false;
            public IComparer<TKey> KeyComparer => _keyComparer ?? Comparer<TKey>.Default;
            public IEqualityComparer<TValue> ValueComparer => _valueComparer ?? EqualityComparer<TValue>.Default;
            public TValue this[TKey key] { get => _list[key]; set => _list[key] = value; }
            public ICollection<TKey> Keys => _list.Keys;
            public ICollection<TValue> Values => _list.Values;
            IEnumerable<TKey> IReadOnlyDictionary<TKey, TValue>.Keys => _list.Keys;
            IEnumerable<TValue> IReadOnlyDictionary<TKey, TValue>.Values => _list.Values;

            public void Add(TKey key, TValue value) => _list.Add(key, value);
            public void Add(KeyValuePair<TKey, TValue> item) => _list.Add(item.Key, item.Value);
            public void AddRange(IEnumerable<KeyValuePair<TKey, TValue>> items)
            {
                if (items == null) throw new ArgumentNullException("items");
                using var e = items.GetEnumerator();
                while (e.MoveNext()) _list.Add(e.Current.Key, e.Current.Value);
            }
            public void Clear() => _list.Clear();
            public bool Contains(KeyValuePair<TKey, TValue> item)
                => _list.TryGetValue(item.Key, out TValue v) && ValueComparer.Equals(v, item.Value);
            public bool ContainsKey(TKey key) => _list.ContainsKey(key);
            public void CopyTo(KeyValuePair<TKey, TValue>[] array, int arrayIndex)
                => ((ICollection<KeyValuePair<TKey, TValue>>)_list).CopyTo(array, arrayIndex);
            public bool Remove(TKey key) => _list.Remove(key);
            public bool Remove(KeyValuePair<TKey, TValue> item) => Contains(item) && _list.Remove(item.Key);
            public bool TryGetValue(TKey key, out TValue value) => _list.TryGetValue(key, out value);
            public ImmutableSortedDictionary<TKey, TValue> ToImmutable()
            {
                int count = _list.Count;
                if (count == 0)
                    return new ImmutableSortedDictionary<TKey, TValue>(Array.Empty<TKey>(), Array.Empty<TValue>(), _keyComparer, _valueComparer);
                TKey[] keys = new TKey[count];
                TValue[] vals = new TValue[count];
                for (int i = 0; i < count; i++) { keys[i] = _list.Keys[i]; vals[i] = _list.Values[i]; }
                return new ImmutableSortedDictionary<TKey, TValue>(keys, vals, _keyComparer, _valueComparer);
            }
            public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator() => _list.GetEnumerator();
        }
    }

    public static class ImmutableSortedDictionary
    {
        public static ImmutableSortedDictionary<TKey, TValue> Create<TKey, TValue>() => ImmutableSortedDictionary<TKey, TValue>.Empty;
        public static ImmutableSortedDictionary<TKey, TValue> Create<TKey, TValue>(IComparer<TKey> keyComparer)
            => new ImmutableSortedDictionary<TKey, TValue>(Array.Empty<TKey>(), Array.Empty<TValue>(), keyComparer, null);
        public static ImmutableSortedDictionary<TKey, TValue> Create<TKey, TValue>(IComparer<TKey> keyComparer, IEqualityComparer<TValue> valueComparer)
            => new ImmutableSortedDictionary<TKey, TValue>(Array.Empty<TKey>(), Array.Empty<TValue>(), keyComparer, valueComparer);

        public static ImmutableSortedDictionary<TKey, TValue>.Builder CreateBuilder<TKey, TValue>()
            => new ImmutableSortedDictionary<TKey, TValue>.Builder(null, null);
        public static ImmutableSortedDictionary<TKey, TValue>.Builder CreateBuilder<TKey, TValue>(IComparer<TKey> keyComparer)
            => new ImmutableSortedDictionary<TKey, TValue>.Builder(keyComparer, null);
        public static ImmutableSortedDictionary<TKey, TValue>.Builder CreateBuilder<TKey, TValue>(IComparer<TKey> keyComparer, IEqualityComparer<TValue> valueComparer)
            => new ImmutableSortedDictionary<TKey, TValue>.Builder(keyComparer, valueComparer);

        public static ImmutableSortedDictionary<TKey, TValue> CreateRange<TKey, TValue>(IEnumerable<KeyValuePair<TKey, TValue>> items)
            => CreateRange(null, null, items);
        public static ImmutableSortedDictionary<TKey, TValue> CreateRange<TKey, TValue>(IComparer<TKey> keyComparer, IEnumerable<KeyValuePair<TKey, TValue>> items)
            => CreateRange(keyComparer, null, items);
        public static ImmutableSortedDictionary<TKey, TValue> CreateRange<TKey, TValue>(IComparer<TKey> keyComparer, IEqualityComparer<TValue> valueComparer, IEnumerable<KeyValuePair<TKey, TValue>> items)
        {
            if (items == null) throw new ArgumentNullException("items");
            var b = new ImmutableSortedDictionary<TKey, TValue>.Builder(keyComparer, valueComparer);
            b.AddRange(items);
            return b.ToImmutable();
        }

        public static ImmutableSortedDictionary<TKey, TValue> ToImmutableSortedDictionary<TKey, TValue>(this IEnumerable<KeyValuePair<TKey, TValue>> source)
            => CreateRange(null, null, source);
        public static ImmutableSortedDictionary<TKey, TValue> ToImmutableSortedDictionary<TKey, TValue>(this IEnumerable<KeyValuePair<TKey, TValue>> source, IComparer<TKey> keyComparer)
            => CreateRange(keyComparer, null, source);
        public static ImmutableSortedDictionary<TKey, TValue> ToImmutableSortedDictionary<TKey, TValue>(this IEnumerable<KeyValuePair<TKey, TValue>> source, IComparer<TKey> keyComparer, IEqualityComparer<TValue> valueComparer)
            => CreateRange(keyComparer, valueComparer, source);
        public static ImmutableSortedDictionary<TKey, TValue> ToImmutableSortedDictionary<TKey, TValue>(this ImmutableSortedDictionary<TKey, TValue> source)
            => source ?? ImmutableSortedDictionary<TKey, TValue>.Empty;

        public static ImmutableSortedDictionary<TKey, TValue> ToImmutableSortedDictionary<TSource, TKey, TValue>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, TValue> elementSelector)
            => ToImmutableSortedDictionary(source, keySelector, elementSelector, null, null);
        public static ImmutableSortedDictionary<TKey, TValue> ToImmutableSortedDictionary<TSource, TKey, TValue>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, TValue> elementSelector, IComparer<TKey> keyComparer)
            => ToImmutableSortedDictionary(source, keySelector, elementSelector, keyComparer, null);
        public static ImmutableSortedDictionary<TKey, TValue> ToImmutableSortedDictionary<TSource, TKey, TValue>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, TValue> elementSelector, IComparer<TKey> keyComparer, IEqualityComparer<TValue> valueComparer)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            if (elementSelector == null) throw new ArgumentNullException("elementSelector");
            var b = new ImmutableSortedDictionary<TKey, TValue>.Builder(keyComparer, valueComparer);
            using var e = source.GetEnumerator();
            while (e.MoveNext()) b.Add(keySelector(e.Current), elementSelector(e.Current));
            return b.ToImmutable();
        }
    }

    public sealed class ImmutableSortedSet<T> : IReadOnlySet<T>, IImmutableSet<T>
    {
        public static readonly ImmutableSortedSet<T> Empty = new ImmutableSortedSet<T>(Array.Empty<T>(), null);
        private readonly T[] _items;
        private readonly IComparer<T> _comparer;

        internal ImmutableSortedSet(T[] items, IComparer<T> comparer)
        {
            _items = items;
            _comparer = comparer;
        }

        public int Count => _items.Length;
        public bool IsEmpty => _items.Length == 0;
        public IComparer<T> KeyComparer => _comparer ?? Comparer<T>.Default;
        public T this[int index] => _items[index];
        public ref readonly T ItemRef(int index) => ref _items[index];
        public T Min => _items.Length > 0 ? _items[0] : default;
        public T Max => _items.Length > 0 ? _items[_items.Length - 1] : default;

        private int CompareItems(T a, T b)
            => _comparer != null ? _comparer.Compare(a, b) : CompilerIntrinsics.GenericCompare(a, b);

        public int IndexOf(T item)
        {
            int lo = 0, hi = _items.Length - 1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                int cmp = CompareItems(_items[mid], item);
                if (cmp == 0) return mid;
                if (cmp < 0) lo = mid + 1;
                else hi = mid - 1;
            }
            return ~lo;
        }

        public bool Contains(T value) => IndexOf(value) >= 0;

        public bool TryGetValue(T equalValue, out T actualValue)
        {
            int idx = IndexOf(equalValue);
            if (idx >= 0) { actualValue = _items[idx]; return true; }
            actualValue = equalValue;
            return false;
        }

        public ImmutableSortedSet<T> Clear()
            => IsEmpty ? this : new ImmutableSortedSet<T>(Array.Empty<T>(), _comparer);

        public ImmutableSortedSet<T> Add(T value)
        {
            int idx = IndexOf(value);
            if (idx >= 0) return this;
            int ins = ~idx;
            T[] next = new T[_items.Length + 1];
            for (int i = 0; i < ins; i++) next[i] = _items[i];
            next[ins] = value;
            for (int i = ins; i < _items.Length; i++) next[i + 1] = _items[i];
            return new ImmutableSortedSet<T>(next, _comparer);
        }

        public ImmutableSortedSet<T> Remove(T value)
        {
            int idx = IndexOf(value);
            if (idx < 0) return this;
            if (_items.Length == 1) return Clear();
            T[] next = new T[_items.Length - 1];
            for (int i = 0; i < idx; i++) next[i] = _items[i];
            for (int i = idx + 1; i < _items.Length; i++) next[i - 1] = _items[i];
            return new ImmutableSortedSet<T>(next, _comparer);
        }

        public ImmutableSortedSet<T> Union(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            var b = ToBuilder();
            b.UnionWith(other);
            return b.Count == _items.Length ? this : b.ToImmutable();
        }

        public ImmutableSortedSet<T> Except(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            var b = ToBuilder();
            b.ExceptWith(other);
            return b.Count == _items.Length ? this : b.ToImmutable();
        }

        public ImmutableSortedSet<T> Intersect(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            var b = ToBuilder();
            b.IntersectWith(other);
            return b.Count == _items.Length ? this : b.ToImmutable();
        }

        public ImmutableSortedSet<T> SymmetricExcept(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            var b = ToBuilder();
            b.SymmetricExceptWith(other);
            return b.ToImmutable();
        }

        public bool IsProperSubsetOf(IEnumerable<T> other) => ToSortedSet().IsProperSubsetOf(other);
        public bool IsProperSupersetOf(IEnumerable<T> other) => ToSortedSet().IsProperSupersetOf(other);
        public bool IsSubsetOf(IEnumerable<T> other) => ToSortedSet().IsSubsetOf(other);
        public bool IsSupersetOf(IEnumerable<T> other) => ToSortedSet().IsSupersetOf(other);
        public bool Overlaps(IEnumerable<T> other) => ToSortedSet().Overlaps(other);
        public bool SetEquals(IEnumerable<T> other) => ToSortedSet().SetEquals(other);

        public IEnumerable<T> Reverse()
        {
            T[] rev = new T[_items.Length];
            for (int i = 0; i < _items.Length; i++) rev[i] = _items[_items.Length - 1 - i];
            return rev;
        }

        public ImmutableSortedSet<T> WithComparer(IComparer<T> comparer)
        {
            var b = new Builder(comparer);
            for (int i = 0; i < _items.Length; i++) b.Add(_items[i]);
            return b.ToImmutable();
        }

        public Builder ToBuilder()
        {
            var b = new Builder(_comparer);
            for (int i = 0; i < _items.Length; i++) b.Add(_items[i]);
            return b;
        }

        private SortedSet<T> ToSortedSet()
        {
            var s = new SortedSet<T>(_comparer);
            for (int i = 0; i < _items.Length; i++) s.Add(_items[i]);
            return s;
        }

        public Enumerator GetEnumerator() => new Enumerator(_items);
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => new Enumerator(_items);

        IImmutableSet<T> IImmutableSet<T>.Add(T value) => Add(value);
        IImmutableSet<T> IImmutableSet<T>.Clear() => Clear();
        IImmutableSet<T> IImmutableSet<T>.Except(IEnumerable<T> other) => Except(other);
        IImmutableSet<T> IImmutableSet<T>.Intersect(IEnumerable<T> other) => Intersect(other);
        IImmutableSet<T> IImmutableSet<T>.Remove(T value) => Remove(value);
        IImmutableSet<T> IImmutableSet<T>.SymmetricExcept(IEnumerable<T> other) => SymmetricExcept(other);
        IImmutableSet<T> IImmutableSet<T>.Union(IEnumerable<T> other) => Union(other);

        public struct Enumerator : IEnumerator<T>
        {
            private readonly T[] _items;
            private int _index;

            internal Enumerator(T[] items) { _items = items; _index = -1; }
            public T Current => _items[_index];
            public bool MoveNext()
            {
                int next = _index + 1;
                if (next < _items.Length) { _index = next; return true; }
                return false;
            }
            public void Reset() => _index = -1;
            public void Dispose() { }
        }

        public sealed class Builder : ISet<T>, IReadOnlySet<T>
        {
            private readonly SortedSet<T> _set;
            private readonly IComparer<T> _comparer;

            internal Builder(IComparer<T> comparer)
            {
                _comparer = comparer;
                _set = new SortedSet<T>(comparer);
            }

            public int Count => _set.Count;
            public bool IsReadOnly => false;
            public IComparer<T> KeyComparer => _comparer ?? Comparer<T>.Default;

            public bool Add(T item) => _set.Add(item);
            void ICollection<T>.Add(T item) => _set.Add(item);
            public void Clear() => _set.Clear();
            public bool Contains(T item) => _set.Contains(item);
            public void CopyTo(T[] array, int arrayIndex) => _set.CopyTo(array, arrayIndex);
            public void ExceptWith(IEnumerable<T> other) => _set.ExceptWith(other);
            public void IntersectWith(IEnumerable<T> other) => _set.IntersectWith(other);
            public bool IsProperSubsetOf(IEnumerable<T> other) => _set.IsProperSubsetOf(other);
            public bool IsProperSupersetOf(IEnumerable<T> other) => _set.IsProperSupersetOf(other);
            public bool IsSubsetOf(IEnumerable<T> other) => _set.IsSubsetOf(other);
            public bool IsSupersetOf(IEnumerable<T> other) => _set.IsSupersetOf(other);
            public bool Overlaps(IEnumerable<T> other) => _set.Overlaps(other);
            public bool Remove(T item) => _set.Remove(item);
            public bool SetEquals(IEnumerable<T> other) => _set.SetEquals(other);
            public void SymmetricExceptWith(IEnumerable<T> other) => _set.SymmetricExceptWith(other);
            public void UnionWith(IEnumerable<T> other) => _set.UnionWith(other);

            public ImmutableSortedSet<T> ToImmutable()
            {
                if (_set.Count == 0) return new ImmutableSortedSet<T>(Array.Empty<T>(), _comparer);
                T[] items = new T[_set.Count];
                _set.CopyTo(items, 0);
                return new ImmutableSortedSet<T>(items, _comparer);
            }

            public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)_set).GetEnumerator();
        }
    }

    public static class ImmutableSortedSet
    {
        public static ImmutableSortedSet<T> Create<T>() => ImmutableSortedSet<T>.Empty;
        public static ImmutableSortedSet<T> Create<T>(IComparer<T> comparer) => new ImmutableSortedSet<T>(Array.Empty<T>(), comparer);
        public static ImmutableSortedSet<T> Create<T>(T item) => Create((IComparer<T>)null, item);

        public static ImmutableSortedSet<T> Create<T>(IComparer<T> comparer, T item)
            => new ImmutableSortedSet<T>(new T[] { item }, comparer);

        public static ImmutableSortedSet<T> Create<T>(params T[] items) => Create((IComparer<T>)null, items);

        public static ImmutableSortedSet<T> Create<T>(IComparer<T> comparer, params T[] items)
        {
            if (items == null) throw new ArgumentNullException("items");
            var b = new ImmutableSortedSet<T>.Builder(comparer);
            for (int i = 0; i < items.Length; i++) b.Add(items[i]);
            return b.ToImmutable();
        }

        public static ImmutableSortedSet<T> Create<T>(ReadOnlySpan<T> items) => Create(null, items);

        public static ImmutableSortedSet<T> Create<T>(IComparer<T> comparer, ReadOnlySpan<T> items)
        {
            var b = new ImmutableSortedSet<T>.Builder(comparer);
            for (int i = 0; i < items.Length; i++) b.Add(items[i]);
            return b.ToImmutable();
        }

        public static ImmutableSortedSet<T>.Builder CreateBuilder<T>() => new ImmutableSortedSet<T>.Builder(null);
        public static ImmutableSortedSet<T>.Builder CreateBuilder<T>(IComparer<T> comparer) => new ImmutableSortedSet<T>.Builder(comparer);

        public static ImmutableSortedSet<T> CreateRange<T>(IEnumerable<T> items) => CreateRange(null, items);

        public static ImmutableSortedSet<T> CreateRange<T>(IComparer<T> comparer, IEnumerable<T> items)
        {
            if (items == null) throw new ArgumentNullException("items");
            var b = new ImmutableSortedSet<T>.Builder(comparer);
            b.UnionWith(items);
            return b.ToImmutable();
        }

        public static ImmutableSortedSet<TSource> ToImmutableSortedSet<TSource>(this IEnumerable<TSource> source)
            => CreateRange(null, source);

        public static ImmutableSortedSet<TSource> ToImmutableSortedSet<TSource>(this IEnumerable<TSource> source, IComparer<TSource> comparer)
            => CreateRange(comparer, source);

        public static ImmutableSortedSet<TSource> ToImmutableSortedSet<TSource>(this ImmutableSortedSet<TSource> source)
            => source ?? ImmutableSortedSet<TSource>.Empty;
    }
}
