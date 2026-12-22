using System.Collections.Generic;

namespace System.Collections.Immutable
{
    /// <summary>不可变哈希集合（对齐 System.Collections.Immutable.ImmutableHashSet&lt;T&gt;）。</summary>
    public sealed class ImmutableHashSet<T> : IReadOnlySet<T>, IImmutableSet<T>
    {
        public static readonly ImmutableHashSet<T> Empty = new ImmutableHashSet<T>(new HashSet<T>(), null);
        internal readonly HashSet<T> _set;
        private readonly IEqualityComparer<T> _comparer;

        internal ImmutableHashSet(HashSet<T> set, IEqualityComparer<T> comparer = null)
        {
            _set = set;
            _comparer = comparer;
        }

        public int Count => _set.Count;
        public bool IsEmpty => _set.Count == 0;
        public IEqualityComparer<T> KeyComparer => _comparer ?? EqualityComparer<T>.Default;

        public bool Contains(T item) => _set.Contains(item);

        public bool TryGetValue(T equalValue, out T actualValue)
        {
            var c = KeyComparer;
            foreach (T item in _set)
            {
                if (c.Equals(item, equalValue))
                {
                    actualValue = item;
                    return true;
                }
            }
            actualValue = equalValue;
            return false;
        }

        public ImmutableHashSet<T> Clear()
            => IsEmpty ? this : new ImmutableHashSet<T>(new HashSet<T>(_comparer), _comparer);

        public ImmutableHashSet<T> Add(T item)
        {
            if (_set.Contains(item)) return this;
            var copy = new HashSet<T>(_set, _comparer);
            copy.Add(item);
            return new ImmutableHashSet<T>(copy, _comparer);
        }

        public ImmutableHashSet<T> Remove(T item)
        {
            if (!_set.Contains(item)) return this;
            var copy = new HashSet<T>(_set, _comparer);
            copy.Remove(item);
            return new ImmutableHashSet<T>(copy, _comparer);
        }

        public ImmutableHashSet<T> Except(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            var copy = new HashSet<T>(_set, _comparer);
            copy.ExceptWith(other);
            return copy.Count == _set.Count ? this : new ImmutableHashSet<T>(copy, _comparer);
        }

        public ImmutableHashSet<T> Intersect(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            var copy = new HashSet<T>(_set, _comparer);
            copy.IntersectWith(other);
            return copy.Count == _set.Count ? this : new ImmutableHashSet<T>(copy, _comparer);
        }

        public ImmutableHashSet<T> SymmetricExcept(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            var copy = new HashSet<T>(_set, _comparer);
            copy.SymmetricExceptWith(other);
            return new ImmutableHashSet<T>(copy, _comparer);
        }

        public ImmutableHashSet<T> Union(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            var copy = new HashSet<T>(_set, _comparer);
            copy.UnionWith(other);
            return copy.Count == _set.Count ? this : new ImmutableHashSet<T>(copy, _comparer);
        }

        public bool IsProperSubsetOf(IEnumerable<T> other) => _set.IsProperSubsetOf(other);
        public bool IsProperSupersetOf(IEnumerable<T> other) => _set.IsProperSupersetOf(other);
        public bool IsSubsetOf(IEnumerable<T> other) => _set.IsSubsetOf(other);
        public bool IsSupersetOf(IEnumerable<T> other) => _set.IsSupersetOf(other);
        public bool Overlaps(IEnumerable<T> other) => _set.Overlaps(other);
        public bool SetEquals(IEnumerable<T> other) => _set.SetEquals(other);

        public ImmutableHashSet<T> WithComparer(IEqualityComparer<T> equalityComparer)
            => new ImmutableHashSet<T>(new HashSet<T>(_set, equalityComparer), equalityComparer);

        public Builder ToBuilder() => new Builder(_set, _comparer);

        public Enumerator GetEnumerator() => new Enumerator(((IEnumerable<T>)_set).GetEnumerator());
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => ((IEnumerable<T>)_set).GetEnumerator();

        IImmutableSet<T> IImmutableSet<T>.Add(T value) => Add(value);
        IImmutableSet<T> IImmutableSet<T>.Clear() => Clear();
        IImmutableSet<T> IImmutableSet<T>.Except(IEnumerable<T> other) => Except(other);
        IImmutableSet<T> IImmutableSet<T>.Intersect(IEnumerable<T> other) => Intersect(other);
        IImmutableSet<T> IImmutableSet<T>.Remove(T value) => Remove(value);
        IImmutableSet<T> IImmutableSet<T>.SymmetricExcept(IEnumerable<T> other) => SymmetricExcept(other);
        IImmutableSet<T> IImmutableSet<T>.Union(IEnumerable<T> other) => Union(other);

        public struct Enumerator : IEnumerator<T>
        {
            private readonly IEnumerator<T> _inner;
            internal Enumerator(IEnumerator<T> inner) { _inner = inner; }
            public T Current => _inner.Current;
            public bool MoveNext() => _inner.MoveNext();
            public void Reset() => _inner.Reset();
            public void Dispose() => _inner.Dispose();
        }

        public sealed class Builder : ISet<T>, IReadOnlySet<T>
        {
            private readonly HashSet<T> _set;
            private readonly IEqualityComparer<T> _comparer;

            internal Builder(HashSet<T> source, IEqualityComparer<T> comparer)
            {
                _comparer = comparer;
                _set = source != null ? new HashSet<T>(source, comparer) : new HashSet<T>(comparer);
            }

            public int Count => _set.Count;
            public bool IsReadOnly => false;
            public IEqualityComparer<T> KeyComparer => _comparer ?? EqualityComparer<T>.Default;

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
            public ImmutableHashSet<T> ToImmutable() => new ImmutableHashSet<T>(new HashSet<T>(_set, _comparer), _comparer);
            public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)_set).GetEnumerator();
        }
    }

    public static class ImmutableHashSet
    {
        public static ImmutableHashSet<T> Create<T>() => ImmutableHashSet<T>.Empty;
        public static ImmutableHashSet<T> Create<T>(IEqualityComparer<T> equalityComparer) => new ImmutableHashSet<T>(new HashSet<T>(equalityComparer), equalityComparer);
        public static ImmutableHashSet<T> Create<T>(T item) => Create((IEqualityComparer<T>)null, item);

        public static ImmutableHashSet<T> Create<T>(IEqualityComparer<T> equalityComparer, T item)
        {
            var set = new HashSet<T>(equalityComparer);
            set.Add(item);
            return new ImmutableHashSet<T>(set, equalityComparer);
        }

        public static ImmutableHashSet<T> Create<T>(params T[] items) => Create((IEqualityComparer<T>)null, items);

        public static ImmutableHashSet<T> Create<T>(IEqualityComparer<T> equalityComparer, params T[] items)
        {
            if (items == null) throw new ArgumentNullException("items");
            var set = new HashSet<T>(equalityComparer);
            for (int i = 0; i < items.Length; i++) set.Add(items[i]);
            return new ImmutableHashSet<T>(set, equalityComparer);
        }

        public static ImmutableHashSet<T> Create<T>(ReadOnlySpan<T> items) => Create(null, items);

        public static ImmutableHashSet<T> Create<T>(IEqualityComparer<T> equalityComparer, ReadOnlySpan<T> items)
        {
            var set = new HashSet<T>(equalityComparer);
            for (int i = 0; i < items.Length; i++) set.Add(items[i]);
            return new ImmutableHashSet<T>(set, equalityComparer);
        }

        public static ImmutableHashSet<T>.Builder CreateBuilder<T>() => new ImmutableHashSet<T>.Builder(null, null);
        public static ImmutableHashSet<T>.Builder CreateBuilder<T>(IEqualityComparer<T> equalityComparer) => new ImmutableHashSet<T>.Builder(null, equalityComparer);

        public static ImmutableHashSet<T> CreateRange<T>(IEnumerable<T> items) => CreateRange(null, items);

        public static ImmutableHashSet<T> CreateRange<T>(IEqualityComparer<T> equalityComparer, IEnumerable<T> items)
        {
            if (items == null) throw new ArgumentNullException("items");
            return new ImmutableHashSet<T>(new HashSet<T>(items, equalityComparer), equalityComparer);
        }

        public static ImmutableHashSet<TSource> ToImmutableHashSet<TSource>(this IEnumerable<TSource> source)
            => CreateRange(null, source);

        public static ImmutableHashSet<TSource> ToImmutableHashSet<TSource>(this IEnumerable<TSource> source, IEqualityComparer<TSource> equalityComparer)
            => CreateRange(equalityComparer, source);

        public static ImmutableHashSet<TSource> ToImmutableHashSet<TSource>(this ImmutableHashSet<TSource> source)
            => source ?? ImmutableHashSet<TSource>.Empty;
    }
}
