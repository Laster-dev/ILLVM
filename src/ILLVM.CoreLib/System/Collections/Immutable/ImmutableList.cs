using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace System.Collections.Immutable
{
    /// <summary>不可变列表（对齐 System.Collections.Immutable.ImmutableList&lt;T&gt;）。</summary>
    public sealed class ImmutableList<T> : IReadOnlyList<T>, IImmutableList<T>
    {
        public static readonly ImmutableList<T> Empty = new ImmutableList<T>(Array.Empty<T>());
        internal readonly T[] _items;

        internal ImmutableList(T[] items) { _items = items; }
        public int Count => _items.Length;
        public bool IsEmpty => _items.Length == 0;
        public T this[int index] => _items[index];

        public ref readonly T ItemRef(int index) => ref _items[index];

        public ImmutableList<T> Clear() => Empty;

        public ImmutableList<T> Add(T value)
        {
            T[] next = new T[_items.Length + 1];
            for (int i = 0; i < _items.Length; i++) next[i] = _items[i];
            next[_items.Length] = value;
            return new ImmutableList<T>(next);
        }

        public ImmutableList<T> AddRange(IEnumerable<T> items)
        {
            if (items == null) throw new ArgumentNullException("items");
            var list = new List<T>(_items.Length);
            for (int i = 0; i < _items.Length; i++) list.Add(_items[i]);
            list.AddRange(items);
            if (list.Count == _items.Length) return this;
            return new ImmutableList<T>(list.ToArray());
        }

        public ImmutableList<T> Insert(int index, T item)
        {
            if ((uint)index > (uint)_items.Length) throw new ArgumentOutOfRangeException("index");
            T[] next = new T[_items.Length + 1];
            for (int i = 0; i < index; i++) next[i] = _items[i];
            next[index] = item;
            for (int i = index; i < _items.Length; i++) next[i + 1] = _items[i];
            return new ImmutableList<T>(next);
        }

        public ImmutableList<T> InsertRange(int index, IEnumerable<T> items)
        {
            if ((uint)index > (uint)_items.Length) throw new ArgumentOutOfRangeException("index");
            if (items == null) throw new ArgumentNullException("items");
            var added = new List<T>(items);
            if (added.Count == 0) return this;
            T[] next = new T[_items.Length + added.Count];
            for (int i = 0; i < index; i++) next[i] = _items[i];
            for (int i = 0; i < added.Count; i++) next[index + i] = added[i];
            for (int i = index; i < _items.Length; i++) next[added.Count + i] = _items[i];
            return new ImmutableList<T>(next);
        }

        public ImmutableList<T> SetItem(int index, T value)
        {
            if ((uint)index >= (uint)_items.Length) throw new ArgumentOutOfRangeException("index");
            T[] next = new T[_items.Length];
            for (int i = 0; i < _items.Length; i++) next[i] = _items[i];
            next[index] = value;
            return new ImmutableList<T>(next);
        }

        public ImmutableList<T> Remove(T value) => Remove(value, null);

        public ImmutableList<T> Remove(T value, IEqualityComparer<T> equalityComparer)
        {
            int idx = IndexOf(value, 0, _items.Length, equalityComparer);
            return idx < 0 ? this : RemoveAt(idx);
        }

        public ImmutableList<T> RemoveAt(int index)
        {
            if ((uint)index >= (uint)_items.Length) throw new ArgumentOutOfRangeException("index");
            if (_items.Length == 1) return Empty;
            T[] next = new T[_items.Length - 1];
            for (int i = 0; i < index; i++) next[i] = _items[i];
            for (int i = index + 1; i < _items.Length; i++) next[i - 1] = _items[i];
            return new ImmutableList<T>(next);
        }

        public ImmutableList<T> RemoveAll(Predicate<T> match)
        {
            if (match == null) throw new ArgumentNullException("match");
            var kept = new List<T>(_items.Length);
            for (int i = 0; i < _items.Length; i++)
                if (!match(_items[i])) kept.Add(_items[i]);
            if (kept.Count == _items.Length) return this;
            return kept.Count == 0 ? Empty : new ImmutableList<T>(kept.ToArray());
        }

        public ImmutableList<T> RemoveRange(int index, int count)
        {
            if ((uint)index > (uint)_items.Length || (uint)count > (uint)(_items.Length - index))
                throw new ArgumentOutOfRangeException("index");
            if (count == 0) return this;
            if (count == _items.Length) return Empty;
            T[] next = new T[_items.Length - count];
            for (int i = 0; i < index; i++) next[i] = _items[i];
            for (int i = index + count; i < _items.Length; i++) next[i - count] = _items[i];
            return new ImmutableList<T>(next);
        }

        public ImmutableList<T> RemoveRange(IEnumerable<T> items) => RemoveRange(items, null);

        public ImmutableList<T> RemoveRange(IEnumerable<T> items, IEqualityComparer<T> equalityComparer)
        {
            if (items == null) throw new ArgumentNullException("items");
            if (_items.Length == 0) return this;
            var toRemove = new List<T>(items);
            if (toRemove.Count == 0) return this;
            var kept = new List<T>(_items.Length);
            bool[] used = new bool[toRemove.Count];
            for (int i = 0; i < _items.Length; i++)
            {
                T cur = _items[i];
                int matchIdx = -1;
                for (int j = 0; j < toRemove.Count; j++)
                {
                    if (!used[j] && ItemsEqual(cur, toRemove[j], equalityComparer))
                    {
                        matchIdx = j;
                        break;
                    }
                }
                if (matchIdx >= 0) used[matchIdx] = true;
                else kept.Add(cur);
            }
            if (kept.Count == _items.Length) return this;
            return kept.Count == 0 ? Empty : new ImmutableList<T>(kept.ToArray());
        }

        public ImmutableList<T> Replace(T oldValue, T newValue) => Replace(oldValue, newValue, null);

        public ImmutableList<T> Replace(T oldValue, T newValue, IEqualityComparer<T> equalityComparer)
        {
            int idx = IndexOf(oldValue, 0, _items.Length, equalityComparer);
            return idx < 0 ? this : SetItem(idx, newValue);
        }

        public ImmutableList<T> GetRange(int index, int count)
        {
            if ((uint)index > (uint)_items.Length || (uint)count > (uint)(_items.Length - index))
                throw new ArgumentOutOfRangeException("index");
            if (count == 0) return Empty;
            if (index == 0 && count == _items.Length) return this;
            T[] slice = new T[count];
            for (int i = 0; i < count; i++) slice[i] = _items[index + i];
            return new ImmutableList<T>(slice);
        }

        public ImmutableList<T> Reverse() => Reverse(0, _items.Length);

        public ImmutableList<T> Reverse(int index, int count)
        {
            if ((uint)index > (uint)_items.Length || (uint)count > (uint)(_items.Length - index))
                throw new ArgumentOutOfRangeException("index");
            if (count <= 1) return this;
            T[] next = new T[_items.Length];
            for (int i = 0; i < _items.Length; i++) next[i] = _items[i];
            int lo = index, hi = index + count - 1;
            while (lo < hi)
            {
                T tmp = next[lo];
                next[lo] = next[hi];
                next[hi] = tmp;
                lo++; hi--;
            }
            return new ImmutableList<T>(next);
        }

        public ImmutableList<T> Sort() => Sort(0, _items.Length, null);
        public ImmutableList<T> Sort(IComparer<T> comparer) => Sort(0, _items.Length, comparer);

        public ImmutableList<T> Sort(Comparison<T> comparison)
        {
            if (comparison == null) throw new ArgumentNullException("comparison");
            return Sort(0, _items.Length, Comparer<T>.Create(comparison));
        }

        public ImmutableList<T> Sort(int index, int count, IComparer<T> comparer)
        {
            if ((uint)index > (uint)_items.Length || (uint)count > (uint)(_items.Length - index))
                throw new ArgumentOutOfRangeException("index");
            if (count <= 1) return this;
            T[] next = new T[_items.Length];
            for (int i = 0; i < _items.Length; i++) next[i] = _items[i];
            ImmutableSortHelper.SortRange(next, index, count, comparer);
            return new ImmutableList<T>(next);
        }

        public ImmutableList<TOutput> ConvertAll<TOutput>(Func<T, TOutput> converter)
        {
            if (converter == null) throw new ArgumentNullException("converter");
            if (_items.Length == 0) return ImmutableList<TOutput>.Empty;
            TOutput[] next = new TOutput[_items.Length];
            for (int i = 0; i < _items.Length; i++) next[i] = converter(_items[i]);
            return new ImmutableList<TOutput>(next);
        }

        public int BinarySearch(T item) => BinarySearch(0, _items.Length, item, null);
        public int BinarySearch(T item, IComparer<T> comparer) => BinarySearch(0, _items.Length, item, comparer);

        public int BinarySearch(int index, int count, T item, IComparer<T> comparer)
        {
            if ((uint)index > (uint)_items.Length || (uint)count > (uint)(_items.Length - index))
                throw new ArgumentOutOfRangeException("index");
            return ImmutableSortHelper.BinarySearch(_items, index, count, item, comparer);
        }

        public bool Contains(T value) => IndexOf(value) >= 0;

        public int IndexOf(T value) => IndexOf(value, 0, _items.Length, null);

        public int IndexOf(T item, int index, int count, IEqualityComparer<T> equalityComparer)
        {
            if (_items.Length == 0 && index == 0 && count == 0) return -1;
            if ((uint)index > (uint)_items.Length || (uint)count > (uint)(_items.Length - index))
                throw new ArgumentOutOfRangeException("index");
            int end = index + count;
            for (int i = index; i < end; i++)
                if (ItemsEqual(_items[i], item, equalityComparer)) return i;
            return -1;
        }

        public int LastIndexOf(T item, int index, int count, IEqualityComparer<T> equalityComparer)
        {
            if (_items.Length == 0 && index == 0 && count == 0) return -1;
            if (index < 0 || index >= _items.Length) throw new ArgumentOutOfRangeException("index");
            if (count < 0 || count > index + 1) throw new ArgumentOutOfRangeException("count");
            int stop = index - count;
            for (int i = index; i > stop; i--)
                if (ItemsEqual(_items[i], item, equalityComparer)) return i;
            return -1;
        }

        public bool Exists(Predicate<T> match) => FindIndex(match) >= 0;

        public T Find(Predicate<T> match)
        {
            int idx = FindIndex(match);
            return idx >= 0 ? _items[idx] : default;
        }

        public ImmutableList<T> FindAll(Predicate<T> match)
        {
            if (match == null) throw new ArgumentNullException("match");
            var found = new List<T>();
            for (int i = 0; i < _items.Length; i++)
                if (match(_items[i])) found.Add(_items[i]);
            return found.Count == 0 ? Empty : new ImmutableList<T>(found.ToArray());
        }

        public int FindIndex(Predicate<T> match) => FindIndex(0, _items.Length, match);
        public int FindIndex(int startIndex, Predicate<T> match) => FindIndex(startIndex, _items.Length - startIndex, match);

        public int FindIndex(int startIndex, int count, Predicate<T> match)
        {
            if (match == null) throw new ArgumentNullException("match");
            if ((uint)startIndex > (uint)_items.Length || (uint)count > (uint)(_items.Length - startIndex))
                throw new ArgumentOutOfRangeException("startIndex");
            int end = startIndex + count;
            for (int i = startIndex; i < end; i++)
                if (match(_items[i])) return i;
            return -1;
        }

        public T FindLast(Predicate<T> match)
        {
            int idx = FindLastIndex(match);
            return idx >= 0 ? _items[idx] : default;
        }

        public int FindLastIndex(Predicate<T> match) => _items.Length == 0 ? -1 : FindLastIndex(_items.Length - 1, _items.Length, match);
        public int FindLastIndex(int startIndex, Predicate<T> match) => FindLastIndex(startIndex, startIndex + 1, match);

        public int FindLastIndex(int startIndex, int count, Predicate<T> match)
        {
            if (match == null) throw new ArgumentNullException("match");
            if (_items.Length == 0 && startIndex == 0 && count == 0) return -1;
            if (startIndex < 0 || startIndex >= _items.Length) throw new ArgumentOutOfRangeException("startIndex");
            if (count < 0 || count > startIndex + 1) throw new ArgumentOutOfRangeException("count");
            int stop = startIndex - count;
            for (int i = startIndex; i > stop; i--)
                if (match(_items[i])) return i;
            return -1;
        }

        public bool TrueForAll(Predicate<T> match)
        {
            if (match == null) throw new ArgumentNullException("match");
            for (int i = 0; i < _items.Length; i++)
                if (!match(_items[i])) return false;
            return true;
        }

        public void ForEach(Action<T> action)
        {
            if (action == null) throw new ArgumentNullException("action");
            for (int i = 0; i < _items.Length; i++) action(_items[i]);
        }

        public void CopyTo(T[] array) => CopyTo(0, array, 0, _items.Length);
        public void CopyTo(T[] array, int arrayIndex) => CopyTo(0, array, arrayIndex, _items.Length);

        public void CopyTo(int index, T[] array, int arrayIndex, int count)
        {
            if (array == null) throw new ArgumentNullException("array");
            if ((uint)index > (uint)_items.Length || (uint)count > (uint)(_items.Length - index))
                throw new ArgumentOutOfRangeException("index");
            for (int i = 0; i < count; i++) array[arrayIndex + i] = _items[index + i];
        }

        public Builder ToBuilder() => new Builder(_items);

        public Enumerator GetEnumerator() => new Enumerator(_items);
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => new Enumerator(_items);

        IImmutableList<T> IImmutableList<T>.Add(T value) => Add(value);
        IImmutableList<T> IImmutableList<T>.AddRange(IEnumerable<T> items) => AddRange(items);
        IImmutableList<T> IImmutableList<T>.Clear() => Clear();
        IImmutableList<T> IImmutableList<T>.Insert(int index, T element) => Insert(index, element);
        IImmutableList<T> IImmutableList<T>.InsertRange(int index, IEnumerable<T> items) => InsertRange(index, items);
        IImmutableList<T> IImmutableList<T>.Remove(T value, IEqualityComparer<T> equalityComparer) => Remove(value, equalityComparer);
        IImmutableList<T> IImmutableList<T>.RemoveAll(Predicate<T> match) => RemoveAll(match);
        IImmutableList<T> IImmutableList<T>.RemoveAt(int index) => RemoveAt(index);
        IImmutableList<T> IImmutableList<T>.RemoveRange(IEnumerable<T> items, IEqualityComparer<T> equalityComparer) => RemoveRange(items, equalityComparer);
        IImmutableList<T> IImmutableList<T>.RemoveRange(int index, int count) => RemoveRange(index, count);
        IImmutableList<T> IImmutableList<T>.Replace(T oldValue, T newValue, IEqualityComparer<T> equalityComparer) => Replace(oldValue, newValue, equalityComparer);
        IImmutableList<T> IImmutableList<T>.SetItem(int index, T value) => SetItem(index, value);

        private static bool ItemsEqual(T a, T b, IEqualityComparer<T> comparer)
            => comparer != null ? comparer.Equals(a, b) : CompilerIntrinsics.GenericEquals(a, b);

        public struct Enumerator : IEnumerator<T>
        {
            private readonly T[] _items;
            private int _index;

            internal Enumerator(T[] items)
            {
                _items = items;
                _index = -1;
            }

            public T Current => _items[_index];

            public bool MoveNext()
            {
                int next = _index + 1;
                if (next < _items.Length)
                {
                    _index = next;
                    return true;
                }
                return false;
            }

            public void Reset() => _index = -1;
            public void Dispose() { }
        }

        public sealed class Builder : IList<T>, IReadOnlyList<T>
        {
            private readonly List<T> _list;

            internal Builder() { _list = new List<T>(); }
            internal Builder(T[] items)
            {
                _list = new List<T>(items.Length);
                for (int i = 0; i < items.Length; i++) _list.Add(items[i]);
            }

            public int Count => _list.Count;
            public bool IsReadOnly => false;
            public T this[int index] { get => _list[index]; set => _list[index] = value; }

            public void Add(T item) => _list.Add(item);
            public void AddRange(IEnumerable<T> items) => _list.AddRange(items);
            public void Clear() => _list.Clear();
            public bool Contains(T item) => _list.Contains(item);
            public void CopyTo(T[] array, int arrayIndex) => _list.CopyTo(array, arrayIndex);
            public int IndexOf(T item) => _list.IndexOf(item);
            public void Insert(int index, T item) => _list.Insert(index, item);
            public bool Remove(T item) => _list.Remove(item);
            public void RemoveAt(int index) => _list.RemoveAt(index);
            public void Reverse() => _list.Reverse();
            public ImmutableList<T> ToImmutable() => _list.Count == 0 ? Empty : new ImmutableList<T>(_list.ToArray());
            public IEnumerator<T> GetEnumerator() => _list.GetEnumerator();
        }
    }

    public static class ImmutableList
    {
        public static ImmutableList<T> Create<T>() => ImmutableList<T>.Empty;
        public static ImmutableList<T> Create<T>(T item) => new ImmutableList<T>(new T[] { item });

        public static ImmutableList<T> Create<T>(params T[] items)
        {
            if (items == null || items.Length == 0) return ImmutableList<T>.Empty;
            T[] copy = new T[items.Length];
            for (int i = 0; i < items.Length; i++) copy[i] = items[i];
            return new ImmutableList<T>(copy);
        }

        public static ImmutableList<T> Create<T>(ReadOnlySpan<T> items)
        {
            if (items.Length == 0) return ImmutableList<T>.Empty;
            T[] copy = new T[items.Length];
            for (int i = 0; i < items.Length; i++) copy[i] = items[i];
            return new ImmutableList<T>(copy);
        }

        public static ImmutableList<T> CreateRange<T>(IEnumerable<T> items)
        {
            if (items == null) throw new ArgumentNullException("items");
            if (items is ImmutableList<T> il) return il;
            var list = new List<T>(items);
            return list.Count == 0 ? ImmutableList<T>.Empty : new ImmutableList<T>(list.ToArray());
        }

        public static ImmutableList<T>.Builder CreateBuilder<T>() => new ImmutableList<T>.Builder();

        public static ImmutableList<TSource> ToImmutableList<TSource>(this IEnumerable<TSource> items)
        {
            if (items == null) throw new ArgumentNullException("items");
            if (items is ImmutableList<TSource> il) return il;
            return CreateRange(items);
        }

        public static ImmutableList<TSource> ToImmutableList<TSource>(this ImmutableList<TSource> items) => items;

        public static IImmutableList<T> Remove<T>(this IImmutableList<T> list, T value)
        {
            if (list == null) throw new ArgumentNullException("list");
            return list.Remove(value, null);
        }

        public static IImmutableList<T> RemoveRange<T>(this IImmutableList<T> list, IEnumerable<T> items)
        {
            if (list == null) throw new ArgumentNullException("list");
            return list.RemoveRange(items, null);
        }

        public static IImmutableList<T> Replace<T>(this IImmutableList<T> list, T oldValue, T newValue)
        {
            if (list == null) throw new ArgumentNullException("list");
            return list.Replace(oldValue, newValue, null);
        }

        public static int IndexOf<T>(this IImmutableList<T> list, T item)
        {
            if (list == null) throw new ArgumentNullException("list");
            return list.IndexOf(item, 0, list.Count, null);
        }

        public static int IndexOf<T>(this IImmutableList<T> list, T item, IEqualityComparer<T> equalityComparer)
        {
            if (list == null) throw new ArgumentNullException("list");
            return list.IndexOf(item, 0, list.Count, equalityComparer);
        }

        public static int IndexOf<T>(this IImmutableList<T> list, T item, int startIndex)
        {
            if (list == null) throw new ArgumentNullException("list");
            return list.IndexOf(item, startIndex, list.Count - startIndex, null);
        }

        public static int IndexOf<T>(this IImmutableList<T> list, T item, int startIndex, int count)
        {
            if (list == null) throw new ArgumentNullException("list");
            return list.IndexOf(item, startIndex, count, null);
        }

        public static int LastIndexOf<T>(this IImmutableList<T> list, T item)
        {
            if (list == null) throw new ArgumentNullException("list");
            return list.Count == 0 ? -1 : list.LastIndexOf(item, list.Count - 1, list.Count, null);
        }

        public static int LastIndexOf<T>(this IImmutableList<T> list, T item, IEqualityComparer<T> equalityComparer)
        {
            if (list == null) throw new ArgumentNullException("list");
            return list.Count == 0 ? -1 : list.LastIndexOf(item, list.Count - 1, list.Count, equalityComparer);
        }

        public static int LastIndexOf<T>(this IImmutableList<T> list, T item, int startIndex)
        {
            if (list == null) throw new ArgumentNullException("list");
            return list.LastIndexOf(item, startIndex, startIndex + 1, null);
        }

        public static int LastIndexOf<T>(this IImmutableList<T> list, T item, int startIndex, int count)
        {
            if (list == null) throw new ArgumentNullException("list");
            return list.LastIndexOf(item, startIndex, count, null);
        }
    }
}
