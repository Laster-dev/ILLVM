#nullable enable

using System.Collections;
using System.Collections.Generic;

namespace System.Collections.ObjectModel
{
    public class ReadOnlySet<T> : ISet<T>, IReadOnlySet<T>, ICollection<T>, IReadOnlyCollection<T>, IEnumerable<T>, IEnumerable
    {
        private readonly ISet<T> _set;

        public static ReadOnlySet<T> Empty { get; } = new ReadOnlySet<T>(new HashSet<T>());

        public ReadOnlySet(ISet<T> set)
        {
            ArgumentNullException.ThrowIfNull(set);
            _set = set;
        }

        public int Count => _set.Count;

        public bool IsReadOnly => true;

        public bool Contains(T item) => _set.Contains(item);

        public void CopyTo(T[] array, int arrayIndex) => _set.CopyTo(array, arrayIndex);

        public IEnumerator<T> GetEnumerator() => _set.GetEnumerator();

        public bool IsProperSubsetOf(IEnumerable<T> other) => _set is HashSet<T> hs ? hs.IsProperSubsetOf(other) : new HashSet<T>(_set).IsProperSubsetOf(other);

        public bool IsProperSupersetOf(IEnumerable<T> other) => _set is HashSet<T> hs ? hs.IsProperSupersetOf(other) : new HashSet<T>(_set).IsProperSupersetOf(other);

        public bool IsSubsetOf(IEnumerable<T> other) => _set is HashSet<T> hs ? hs.IsSubsetOf(other) : new HashSet<T>(_set).IsSubsetOf(other);

        public bool IsSupersetOf(IEnumerable<T> other) => _set is HashSet<T> hs ? hs.IsSupersetOf(other) : new HashSet<T>(_set).IsSupersetOf(other);

        public bool Overlaps(IEnumerable<T> other) => _set is HashSet<T> hs ? hs.Overlaps(other) : new HashSet<T>(_set).Overlaps(other);

        public bool SetEquals(IEnumerable<T> other) => _set is HashSet<T> hs ? hs.SetEquals(other) : new HashSet<T>(_set).SetEquals(other);

        bool ISet<T>.Add(T item) => throw new NotSupportedException("Collection is read-only.");

        void ISet<T>.ExceptWith(IEnumerable<T> other) => throw new NotSupportedException("Collection is read-only.");

        void ISet<T>.IntersectWith(IEnumerable<T> other) => throw new NotSupportedException("Collection is read-only.");

        void ISet<T>.SymmetricExceptWith(IEnumerable<T> other) => throw new NotSupportedException("Collection is read-only.");

        void ISet<T>.UnionWith(IEnumerable<T> other) => throw new NotSupportedException("Collection is read-only.");

        void ICollection<T>.Add(T item) => throw new NotSupportedException("Collection is read-only.");

        void ICollection<T>.Clear() => throw new NotSupportedException("Collection is read-only.");

        bool ICollection<T>.Remove(T item) => throw new NotSupportedException("Collection is read-only.");

        IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable)_set).GetEnumerator();
    }
}
