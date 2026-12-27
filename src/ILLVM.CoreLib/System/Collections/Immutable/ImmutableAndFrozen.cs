using System.Collections.Generic;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace System.Collections.Frozen
{
    /// <summary>高读性能冻结只读字典（对齐 .NET 8/11 System.Collections.Frozen.FrozenDictionary&lt;TKey, TValue&gt;）。</summary>
    public sealed class FrozenDictionary<TKey, TValue> : IReadOnlyDictionary<TKey, TValue>
    {
        public static FrozenDictionary<TKey, TValue> Empty { get; } = new FrozenDictionary<TKey, TValue>(Array.Empty<KeyValuePair<TKey, TValue>>(), null);
        private readonly Dictionary<TKey, TValue> _dict;
        private readonly TKey[] _keys;
        private readonly TValue[] _values;
        private readonly IEqualityComparer<TKey> _comparer;

        internal FrozenDictionary(IEnumerable<KeyValuePair<TKey, TValue>> source, IEqualityComparer<TKey> comparer)
        {
            _comparer = comparer;
            _dict = new Dictionary<TKey, TValue>(comparer);
            var kl = new List<TKey>();
            var vl = new List<TValue>();
            using var e = source.GetEnumerator();
            while (e.MoveNext())
            {
                var kv = e.Current;
                if (!_dict.ContainsKey(kv.Key))
                {
                    kl.Add(kv.Key);
                    vl.Add(kv.Value);
                    _dict[kv.Key] = kv.Value;
                }
                else
                {
                    _dict[kv.Key] = kv.Value;
                    for (int i = 0; i < kl.Count; i++)
                    {
                        if (Comparer.Equals(kl[i], kv.Key)) { vl[i] = kv.Value; break; }
                    }
                }
            }
            _keys = kl.ToArray();
            _values = vl.ToArray();
        }

        internal FrozenDictionary(ReadOnlySpan<KeyValuePair<TKey, TValue>> source, IEqualityComparer<TKey> comparer)
        {
            _comparer = comparer;
            _dict = new Dictionary<TKey, TValue>(source.Length, comparer);
            var kl = new List<TKey>(source.Length);
            var vl = new List<TValue>(source.Length);
            for (int idx = 0; idx < source.Length; idx++)
            {
                var kv = source[idx];
                if (!_dict.ContainsKey(kv.Key))
                {
                    kl.Add(kv.Key);
                    vl.Add(kv.Value);
                    _dict[kv.Key] = kv.Value;
                }
                else
                {
                    _dict[kv.Key] = kv.Value;
                    for (int i = 0; i < kl.Count; i++)
                    {
                        if (Comparer.Equals(kl[i], kv.Key)) { vl[i] = kv.Value; break; }
                    }
                }
            }
            _keys = kl.ToArray();
            _values = vl.ToArray();
        }

        public int Count => _dict.Count;
        public IEqualityComparer<TKey> Comparer => _comparer ?? EqualityComparer<TKey>.Default;
        public ImmutableArray<TKey> Keys => new ImmutableArray<TKey>(_keys);
        public ImmutableArray<TValue> Values => new ImmutableArray<TValue>(_values);
        IEnumerable<TKey> IReadOnlyDictionary<TKey, TValue>.Keys => _keys;
        IEnumerable<TValue> IReadOnlyDictionary<TKey, TValue>.Values => _values;
        public ref readonly TValue this[TKey key]
        {
            get
            {
                var c = Comparer;
                for (int i = 0; i < _keys.Length; i++)
                    if (c.Equals(_keys[i], key)) return ref _values[i];
                throw new KeyNotFoundException("The given key was not present in the dictionary.");
            }
        }
        TValue IReadOnlyDictionary<TKey, TValue>.this[TKey key] => _dict[key];
        public bool ContainsKey(TKey key) => _dict.ContainsKey(key);
        public bool TryGetValue(TKey key, out TValue value) => _dict.TryGetValue(key, out value);

        public AlternateLookup<TAlternateKey> GetAlternateLookup<TAlternateKey>()
            where TAlternateKey : allows ref struct
        {
            if (!TryGetAlternateLookup<TAlternateKey>(out var lookup))
                throw new InvalidOperationException("The comparer does not support the requested alternate key type.");
            return lookup;
        }

        public bool TryGetAlternateLookup<TAlternateKey>(out AlternateLookup<TAlternateKey> lookup)
            where TAlternateKey : allows ref struct
        {
            if (_dict.TryGetAlternateLookup<TAlternateKey>(out _))
            {
                lookup = new AlternateLookup<TAlternateKey>(this);
                return true;
            }
            lookup = default;
            return false;
        }

        public readonly struct AlternateLookup<TAlternateKey>
            where TAlternateKey : allows ref struct
        {
            private readonly FrozenDictionary<TKey, TValue> _dictionary;

            internal AlternateLookup(FrozenDictionary<TKey, TValue> dictionary)
            {
                _dictionary = dictionary;
            }

            public FrozenDictionary<TKey, TValue> Dictionary => _dictionary;

            public TValue this[TAlternateKey key]
            {
                get
                {
                    if (!TryGetValue(key, out TValue value))
                        throw new KeyNotFoundException("The given key was not present in the dictionary.");
                    return value;
                }
            }

            public bool ContainsKey(TAlternateKey key)
                => _dictionary._dict.GetAlternateLookup<TAlternateKey>().ContainsKey(key);

            public bool TryGetValue(TAlternateKey key, out TValue value)
                => _dictionary._dict.GetAlternateLookup<TAlternateKey>().TryGetValue(key, out value);

            public bool TryGetValue(TAlternateKey key, out TKey actualKey, out TValue value)
                => _dictionary._dict.GetAlternateLookup<TAlternateKey>().TryGetValue(key, out actualKey, out value);
        }

        public unsafe ref readonly TValue GetValueRefOrNullRef(TKey key)
        {
            var c = Comparer;
            for (int i = 0; i < _keys.Length; i++)
                if (c.Equals(_keys[i], key)) return ref _values[i];
            return ref Unsafe.AsRef<TValue>((void*)0);
        }

        public void CopyTo(KeyValuePair<TKey, TValue>[] destination, int destinationIndex)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            for (int i = 0; i < _keys.Length; i++)
                destination[destinationIndex + i] = new KeyValuePair<TKey, TValue>(_keys[i], _values[i]);
        }

        public void CopyTo(Span<KeyValuePair<TKey, TValue>> destination)
        {
            if (_keys.Length > destination.Length) throw new ArgumentException("Destination too short.");
            for (int i = 0; i < _keys.Length; i++)
                destination[i] = new KeyValuePair<TKey, TValue>(_keys[i], _values[i]);
        }

        public Enumerator GetEnumerator() => new Enumerator(_keys, _values);
        IEnumerator<KeyValuePair<TKey, TValue>> IEnumerable<KeyValuePair<TKey, TValue>>.GetEnumerator() => new Enumerator(_keys, _values);

        public struct Enumerator : IEnumerator<KeyValuePair<TKey, TValue>>
        {
            private readonly TKey[] _keys;
            private readonly TValue[] _values;
            private int _index;

            internal Enumerator(TKey[] keys, TValue[] values) { _keys = keys; _values = values; _index = -1; }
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
    }

    /// <summary>高读性能冻结只读集合（对齐 .NET 8/11 System.Collections.Frozen.FrozenSet&lt;T&gt;）。</summary>
    public sealed class FrozenSet<T> : IReadOnlySet<T>
    {
        public static FrozenSet<T> Empty { get; } = new FrozenSet<T>(Array.Empty<T>(), null);
        private readonly HashSet<T> _set;
        private readonly T[] _items;
        private readonly IEqualityComparer<T> _comparer;

        internal FrozenSet(IEnumerable<T> source, IEqualityComparer<T> comparer)
        {
            _comparer = comparer;
            _set = new HashSet<T>(comparer);
            var list = new List<T>();
            using var e = source.GetEnumerator();
            while (e.MoveNext())
                if (_set.Add(e.Current)) list.Add(e.Current);
            _items = list.ToArray();
        }

        internal FrozenSet(ReadOnlySpan<T> source, IEqualityComparer<T> comparer)
        {
            _comparer = comparer;
            _set = new HashSet<T>(source.Length, comparer);
            var list = new List<T>(source.Length);
            for (int i = 0; i < source.Length; i++)
                if (_set.Add(source[i])) list.Add(source[i]);
            _items = list.ToArray();
        }

        public int Count => _set.Count;
        public IEqualityComparer<T> Comparer => _comparer ?? EqualityComparer<T>.Default;
        public ImmutableArray<T> Items => new ImmutableArray<T>(_items);
        public bool Contains(T item) => _set.Contains(item);

        public bool TryGetValue(T equalValue, out T actualValue)
        {
            var c = Comparer;
            for (int i = 0; i < _items.Length; i++)
            {
                if (c.Equals(_items[i], equalValue))
                {
                    actualValue = _items[i];
                    return true;
                }
            }
            actualValue = equalValue;
            return false;
        }

        public void CopyTo(T[] destination, int destinationIndex)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            for (int i = 0; i < _items.Length; i++) destination[destinationIndex + i] = _items[i];
        }

        public void CopyTo(Span<T> destination)
        {
            if (_items.Length > destination.Length) throw new ArgumentException("Destination too short.");
            for (int i = 0; i < _items.Length; i++) destination[i] = _items[i];
        }

        public bool IsProperSubsetOf(IEnumerable<T> other) => _set.IsProperSubsetOf(other);
        public bool IsProperSupersetOf(IEnumerable<T> other) => _set.IsProperSupersetOf(other);
        public bool IsSubsetOf(IEnumerable<T> other) => _set.IsSubsetOf(other);
        public bool IsSupersetOf(IEnumerable<T> other) => _set.IsSupersetOf(other);
        public bool Overlaps(IEnumerable<T> other) => _set.Overlaps(other);
        public bool SetEquals(IEnumerable<T> other) => _set.SetEquals(other);

        public Enumerator GetEnumerator() => new Enumerator(_items);
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => new Enumerator(_items);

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
    }

    public static class FrozenDictionary
    {
        public static FrozenDictionary<TKey, TValue> Create<TKey, TValue>(ReadOnlySpan<KeyValuePair<TKey, TValue>> source)
            => Create(null, source);

        public static FrozenDictionary<TKey, TValue> Create<TKey, TValue>(IEqualityComparer<TKey> comparer, ReadOnlySpan<KeyValuePair<TKey, TValue>> source)
            => source.Length == 0 && comparer == null ? FrozenDictionary<TKey, TValue>.Empty : new FrozenDictionary<TKey, TValue>(source, comparer);

        public static FrozenDictionary<TKey, TValue> ToFrozenDictionary<TKey, TValue>(this IEnumerable<KeyValuePair<TKey, TValue>> source, IEqualityComparer<TKey> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            return new FrozenDictionary<TKey, TValue>(source, comparer);
        }

        public static FrozenDictionary<TKey, TSource> ToFrozenDictionary<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, IEqualityComparer<TKey> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            var list = new List<KeyValuePair<TKey, TSource>>();
            using var e = source.GetEnumerator();
            while (e.MoveNext()) list.Add(new KeyValuePair<TKey, TSource>(keySelector(e.Current), e.Current));
            return new FrozenDictionary<TKey, TSource>(list, comparer);
        }

        public static FrozenDictionary<TKey, TElement> ToFrozenDictionary<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, TElement> elementSelector, IEqualityComparer<TKey> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            if (elementSelector == null) throw new ArgumentNullException("elementSelector");
            var list = new List<KeyValuePair<TKey, TElement>>();
            using var e = source.GetEnumerator();
            while (e.MoveNext()) list.Add(new KeyValuePair<TKey, TElement>(keySelector(e.Current), elementSelector(e.Current)));
            return new FrozenDictionary<TKey, TElement>(list, comparer);
        }
    }

    public static class FrozenSet
    {
        public static FrozenSet<T> Create<T>(ReadOnlySpan<T> source)
            => Create(null, source);

        public static FrozenSet<T> Create<T>(IEqualityComparer<T> comparer, ReadOnlySpan<T> source)
            => source.Length == 0 && comparer == null ? FrozenSet<T>.Empty : new FrozenSet<T>(source, comparer);

        public static FrozenSet<T> ToFrozenSet<T>(this IEnumerable<T> source, IEqualityComparer<T> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            return new FrozenSet<T>(source, comparer);
        }

        public static FrozenSet<T> ToFrozenSet<T>(this ImmutableArray<T> source, IEqualityComparer<T> comparer = null)
        {
            var list = new List<T>(source.Length);
            for (int i = 0; i < source.Length; i++) list.Add(source[i]);
            return new FrozenSet<T>(list, comparer);
        }
    }
}
