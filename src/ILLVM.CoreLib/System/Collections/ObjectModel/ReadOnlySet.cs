#nullable enable

using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace System.Collections.ObjectModel
{
    public static class ReadOnlySet
    {
        public static ReadOnlySet<T> Create<T>(ReadOnlySpan<T> items)
        {
            if (items.Length == 0)
                return ReadOnlySet<T>.Empty;

            var set = new HashSet<T>(items.Length);
            for (int i = 0; i < items.Length; i++)
                set.Add(items[i]);
            return new ReadOnlySet<T>(set);
        }
    }

    [CollectionBuilder(typeof(ReadOnlySet), nameof(ReadOnlySet.Create))]
    public class ReadOnlySet<T> : IReadOnlySet<T>, ISet<T>, ICollection<T>, IReadOnlyCollection<T>, IEnumerable<T>, IEnumerable, ICollection
    {
        private readonly ISet<T> _set;

        public static ReadOnlySet<T> Empty { get; } = new ReadOnlySet<T>(new HashSet<T>());

        public ReadOnlySet(ISet<T> set)
        {
            ArgumentNullException.ThrowIfNull(set);
            _set = set;
        }

        protected ISet<T> Set => _set;

        public int Count => _set.Count;

        public bool IsReadOnly => true;

        public bool Contains(T item) => _set.Contains(item);

        public void CopyTo(T[] array, int arrayIndex) => _set.CopyTo(array, arrayIndex);

        public IEnumerator<T> GetEnumerator() => _set.GetEnumerator();

        public bool IsProperSubsetOf(IEnumerable<T> other) => _set.IsProperSubsetOf(other);

        public bool IsProperSupersetOf(IEnumerable<T> other) => _set.IsProperSupersetOf(other);

        public bool IsSubsetOf(IEnumerable<T> other) => _set.IsSubsetOf(other);

        public bool IsSupersetOf(IEnumerable<T> other) => _set.IsSupersetOf(other);

        public bool Overlaps(IEnumerable<T> other) => _set.Overlaps(other);

        public bool SetEquals(IEnumerable<T> other) => _set.SetEquals(other);

        bool ISet<T>.Add(T item) => throw new NotSupportedException("Collection is read-only.");

        void ISet<T>.ExceptWith(IEnumerable<T> other) => throw new NotSupportedException("Collection is read-only.");

        void ISet<T>.IntersectWith(IEnumerable<T> other) => throw new NotSupportedException("Collection is read-only.");

        void ISet<T>.SymmetricExceptWith(IEnumerable<T> other) => throw new NotSupportedException("Collection is read-only.");

        void ISet<T>.UnionWith(IEnumerable<T> other) => throw new NotSupportedException("Collection is read-only.");

        void ICollection<T>.Add(T item) => throw new NotSupportedException("Collection is read-only.");

        void ICollection<T>.Clear() => throw new NotSupportedException("Collection is read-only.");

        bool ICollection<T>.Remove(T item) => throw new NotSupportedException("Collection is read-only.");

        IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable)_set).GetEnumerator();

        void ICollection.CopyTo(Array array, int index)
        {
            ArgumentNullException.ThrowIfNull(array);
            if (array.Rank != 1)
                throw new ArgumentException("Multi-dimensional Array not supported.", nameof(array));
            if (array.GetLowerBound(0) != 0)
                throw new ArgumentException("Non-zero lower bound arrays not supported.", nameof(array));
            if (array is T[] typedArray)
            {
                _set.CopyTo(typedArray, index);
                return;
            }
            throw new ArgumentException("Incompatible array type.", nameof(array));
        }

        bool ICollection.IsSynchronized => false;

        object ICollection.SyncRoot => this;
    }
}
