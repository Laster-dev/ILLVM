using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace System.Collections.Immutable
{
    /// <summary>不可变数组值类型（对齐 System.Collections.Immutable.ImmutableArray&lt;T&gt;，零额外堆头开销）。</summary>
    public readonly struct ImmutableArray<T> : IReadOnlyList<T>, IImmutableList<T>, IEquatable<ImmutableArray<T>>
    {
        public static readonly ImmutableArray<T> Empty = new ImmutableArray<T>(Array.Empty<T>());
        internal readonly T[] _array;

        internal ImmutableArray(T[] array) { _array = array; }

        public bool IsDefault => _array == null;
        public bool IsEmpty => _array == null || _array.Length == 0;
        public bool IsDefaultOrEmpty => IsEmpty;
        public int Length => _array == null ? 0 : _array.Length;
        int IReadOnlyCollection<T>.Count => Length;
        public T this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Length) throw new IndexOutOfRangeException();
                return _array[index];
            }
        }

        public ref readonly T ItemRef(int index) => ref _array[index];

        public ReadOnlySpan<T> AsSpan() => _array == null ? ReadOnlySpan<T>.Empty : new ReadOnlySpan<T>(_array);

        public ReadOnlySpan<T> AsSpan(int start, int length)
        {
            if (_array == null)
            {
                if (start != 0 || length != 0) throw new ArgumentOutOfRangeException("start");
                return ReadOnlySpan<T>.Empty;
            }
            return new ReadOnlySpan<T>(_array, start, length);
        }

        public ReadOnlySpan<T> AsSpan(Range range)
        {
            int len = Length;
            int start = range.Start.GetOffset(len);
            int end = range.End.GetOffset(len);
            if ((uint)start > (uint)len || (uint)end > (uint)len || start > end)
                throw new ArgumentOutOfRangeException("range");
            return AsSpan(start, end - start);
        }

        public ReadOnlyMemory<T> AsMemory() => _array == null ? ReadOnlyMemory<T>.Empty : new ReadOnlyMemory<T>(_array);

        public ImmutableArray<T> Slice(int start, int length)
        {
            int len = Length;
            if ((uint)start > (uint)len || (uint)length > (uint)(len - start))
                throw new ArgumentOutOfRangeException("start");
            if (length == 0) return Empty;
            if (start == 0 && length == len) return this;
            T[] next = new T[length];
            for (int i = 0; i < length; i++) next[i] = _array[start + i];
            return new ImmutableArray<T>(next);
        }

        public ImmutableArray<T> Clear() => Empty;

        public ImmutableArray<T> Add(T value)
        {
            int len = Length;
            T[] next = new T[len + 1];
            for (int i = 0; i < len; i++) next[i] = _array[i];
            next[len] = value;
            return new ImmutableArray<T>(next);
        }

        public ImmutableArray<T> AddRange(IEnumerable<T> items)
        {
            if (items == null) throw new ArgumentNullException("items");
            if (items is ImmutableArray<T> ia) return AddRange(ia);
            int len = Length;
            var list = new List<T>(len);
            for (int i = 0; i < len; i++) list.Add(_array[i]);
            list.AddRange(items);
            if (list.Count == len) return this;
            return new ImmutableArray<T>(list.ToArray());
        }

        public ImmutableArray<T> AddRange(ImmutableArray<T> items)
        {
            if (items.IsEmpty) return this;
            if (IsEmpty) return items;
            return AddRange(items._array, items._array.Length);
        }

        public ImmutableArray<T> AddRange(ImmutableArray<T> items, int length)
        {
            if (length < 0 || length > items.Length) throw new ArgumentOutOfRangeException("length");
            if (length == 0) return this;
            if (IsEmpty && length == items.Length) return items;
            return AddRange(items._array, length);
        }

        public ImmutableArray<T> AddRange(T[] items)
        {
            if (items == null) throw new ArgumentNullException("items");
            if (items.Length == 0) return this;
            return AddRange(items, items.Length);
        }

        public ImmutableArray<T> AddRange(T[] items, int length)
        {
            if (items == null) throw new ArgumentNullException("items");
            if (length < 0 || length > items.Length) throw new ArgumentOutOfRangeException("length");
            if (length == 0) return this;
            int len = Length;
            T[] next = new T[len + length];
            for (int i = 0; i < len; i++) next[i] = _array[i];
            for (int i = 0; i < length; i++) next[len + i] = items[i];
            return new ImmutableArray<T>(next);
        }

        public ImmutableArray<T> AddRange(ReadOnlySpan<T> items)
        {
            if (items.Length == 0) return this;
            int len = Length;
            T[] next = new T[len + items.Length];
            for (int i = 0; i < len; i++) next[i] = _array[i];
            for (int i = 0; i < items.Length; i++) next[len + i] = items[i];
            return new ImmutableArray<T>(next);
        }

        public ImmutableArray<T> AddRange<TDerived>(ImmutableArray<TDerived> items) where TDerived : T
        {
            if (items.IsEmpty) return this;
            return AddRange<TDerived>(items._array);
        }

        public ImmutableArray<T> AddRange<TDerived>(TDerived[] items) where TDerived : T
        {
            if (items == null) throw new ArgumentNullException("items");
            if (items.Length == 0) return this;
            int len = Length;
            T[] next = new T[len + items.Length];
            for (int i = 0; i < len; i++) next[i] = _array[i];
            for (int i = 0; i < items.Length; i++) next[len + i] = items[i];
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

        public ImmutableArray<T> InsertRange(int index, IEnumerable<T> items)
        {
            int len = Length;
            if (index < 0 || index > len) throw new ArgumentOutOfRangeException("index");
            if (items == null) throw new ArgumentNullException("items");
            var added = new List<T>(items);
            if (added.Count == 0) return this;
            T[] next = new T[len + added.Count];
            for (int i = 0; i < index; i++) next[i] = _array[i];
            for (int i = 0; i < added.Count; i++) next[index + i] = added[i];
            for (int i = index; i < len; i++) next[added.Count + i] = _array[i];
            return new ImmutableArray<T>(next);
        }

        public ImmutableArray<T> InsertRange(int index, ImmutableArray<T> items)
        {
            int len = Length;
            if (index < 0 || index > len) throw new ArgumentOutOfRangeException("index");
            if (items.IsEmpty) return this;
            return InsertRange(index, items.AsSpan());
        }

        public ImmutableArray<T> InsertRange(int index, T[] items)
        {
            int len = Length;
            if (index < 0 || index > len) throw new ArgumentOutOfRangeException("index");
            if (items == null) throw new ArgumentNullException("items");
            if (items.Length == 0) return this;
            return InsertRange(index, new ReadOnlySpan<T>(items));
        }

        public ImmutableArray<T> InsertRange(int index, ReadOnlySpan<T> items)
        {
            int len = Length;
            if (index < 0 || index > len) throw new ArgumentOutOfRangeException("index");
            if (items.Length == 0) return this;
            T[] next = new T[len + items.Length];
            for (int i = 0; i < index; i++) next[i] = _array[i];
            for (int i = 0; i < items.Length; i++) next[index + i] = items[i];
            for (int i = index; i < len; i++) next[items.Length + i] = _array[i];
            return new ImmutableArray<T>(next);
        }

        public ImmutableArray<T> Remove(T value) => Remove(value, null);

        public ImmutableArray<T> Remove(T value, IEqualityComparer<T> equalityComparer)
        {
            int idx = IndexOf(value, 0, Length, equalityComparer);
            return idx < 0 ? this : RemoveAt(idx);
        }

        public ImmutableArray<T> RemoveAt(int index)
        {
            int len = Length;
            if (index < 0 || index >= len) throw new ArgumentOutOfRangeException("index");
            if (len == 1) return Empty;
            T[] next = new T[len - 1];
            for (int i = 0; i < index; i++) next[i] = _array[i];
            for (int i = index + 1; i < len; i++) next[i - 1] = _array[i];
            return new ImmutableArray<T>(next);
        }

        public ImmutableArray<T> RemoveAll(Predicate<T> match)
        {
            if (match == null) throw new ArgumentNullException("match");
            int len = Length;
            if (len == 0) return this;
            var kept = new List<T>(len);
            for (int i = 0; i < len; i++)
            {
                if (!match(_array[i])) kept.Add(_array[i]);
            }
            if (kept.Count == len) return this;
            if (kept.Count == 0) return Empty;
            return new ImmutableArray<T>(kept.ToArray());
        }

        public ImmutableArray<T> RemoveRange(int index, int length)
        {
            int len = Length;
            if ((uint)index > (uint)len || (uint)length > (uint)(len - index))
                throw new ArgumentOutOfRangeException("index");
            if (length == 0) return this;
            if (length == len) return Empty;
            T[] next = new T[len - length];
            for (int i = 0; i < index; i++) next[i] = _array[i];
            for (int i = index + length; i < len; i++) next[i - length] = _array[i];
            return new ImmutableArray<T>(next);
        }

        public ImmutableArray<T> RemoveRange(IEnumerable<T> items) => RemoveRange(items, null);

        public ImmutableArray<T> RemoveRange(IEnumerable<T> items, IEqualityComparer<T> equalityComparer)
        {
            if (items == null) throw new ArgumentNullException("items");
            int len = Length;
            if (len == 0) return this;
            var toRemove = new List<T>(items);
            if (toRemove.Count == 0) return this;
            var kept = new List<T>(len);
            bool[] used = new bool[toRemove.Count];
            for (int i = 0; i < len; i++)
            {
                T cur = _array[i];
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
            if (kept.Count == len) return this;
            if (kept.Count == 0) return Empty;
            return new ImmutableArray<T>(kept.ToArray());
        }

        public ImmutableArray<T> RemoveRange(ImmutableArray<T> items) => RemoveRange(items, null);

        public ImmutableArray<T> RemoveRange(ImmutableArray<T> items, IEqualityComparer<T> equalityComparer)
        {
            if (items.IsEmpty) return this;
            return RemoveRange(items.AsSpan(), equalityComparer);
        }

        public ImmutableArray<T> RemoveRange(T[] items, IEqualityComparer<T> equalityComparer = null)
        {
            if (items == null) throw new ArgumentNullException("items");
            if (items.Length == 0) return this;
            return RemoveRange(new ReadOnlySpan<T>(items), equalityComparer);
        }

        public ImmutableArray<T> RemoveRange(ReadOnlySpan<T> items, IEqualityComparer<T> equalityComparer = null)
        {
            int len = Length;
            if (len == 0 || items.Length == 0) return this;
            var kept = new List<T>(len);
            bool[] used = new bool[items.Length];
            for (int i = 0; i < len; i++)
            {
                T cur = _array[i];
                int matchIdx = -1;
                for (int j = 0; j < items.Length; j++)
                {
                    if (!used[j] && ItemsEqual(cur, items[j], equalityComparer))
                    {
                        matchIdx = j;
                        break;
                    }
                }
                if (matchIdx >= 0) used[matchIdx] = true;
                else kept.Add(cur);
            }
            if (kept.Count == len) return this;
            if (kept.Count == 0) return Empty;
            return new ImmutableArray<T>(kept.ToArray());
        }

        public ImmutableArray<T> Replace(T oldValue, T newValue) => Replace(oldValue, newValue, null);

        public ImmutableArray<T> Replace(T oldValue, T newValue, IEqualityComparer<T> equalityComparer)
        {
            int idx = IndexOf(oldValue, 0, Length, equalityComparer);
            return idx < 0 ? this : SetItem(idx, newValue);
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

        public ImmutableArray<T> Sort() => Sort(0, Length, null);
        public ImmutableArray<T> Sort(IComparer<T> comparer) => Sort(0, Length, comparer);

        public ImmutableArray<T> Sort(Comparison<T> comparison)
        {
            if (comparison == null) throw new ArgumentNullException("comparison");
            return Sort(0, Length, Comparer<T>.Create(comparison));
        }

        public ImmutableArray<T> Sort(int index, int count, IComparer<T> comparer)
        {
            int len = Length;
            if ((uint)index > (uint)len || (uint)count > (uint)(len - index))
                throw new ArgumentOutOfRangeException("index");
            if (count <= 1) return this;
            T[] next = new T[len];
            for (int i = 0; i < len; i++) next[i] = _array[i];
            ImmutableSortHelper.SortRange(next, index, count, comparer);
            return new ImmutableArray<T>(next);
        }

        public int IndexOf(T item) => IndexOf(item, 0, Length, null);
        public int IndexOf(T item, int startIndex) => IndexOf(item, startIndex, Length - startIndex, null);
        public int IndexOf(T item, int startIndex, IEqualityComparer<T> equalityComparer) => IndexOf(item, startIndex, Length - startIndex, equalityComparer);
        public int IndexOf(T item, int startIndex, int count) => IndexOf(item, startIndex, count, null);

        public int IndexOf(T item, int startIndex, int count, IEqualityComparer<T> equalityComparer)
        {
            int len = Length;
            if (len == 0 && startIndex == 0 && count == 0) return -1;
            if ((uint)startIndex > (uint)len || (uint)count > (uint)(len - startIndex))
                throw new ArgumentOutOfRangeException("startIndex");
            int end = startIndex + count;
            for (int i = startIndex; i < end; i++)
                if (ItemsEqual(_array[i], item, equalityComparer)) return i;
            return -1;
        }

        public int LastIndexOf(T item)
        {
            int len = Length;
            return len == 0 ? -1 : LastIndexOf(item, len - 1, len, null);
        }

        public int LastIndexOf(T item, int startIndex)
        {
            int len = Length;
            if (len == 0 && startIndex == 0) return -1;
            return LastIndexOf(item, startIndex, startIndex + 1, null);
        }

        public int LastIndexOf(T item, int startIndex, int count) => LastIndexOf(item, startIndex, count, null);

        public int LastIndexOf(T item, int startIndex, int count, IEqualityComparer<T> equalityComparer)
        {
            int len = Length;
            if (len == 0 && startIndex == 0 && count == 0) return -1;
            if (startIndex < 0 || startIndex >= len) throw new ArgumentOutOfRangeException("startIndex");
            if (count < 0 || count > startIndex + 1) throw new ArgumentOutOfRangeException("count");
            int stop = startIndex - count;
            for (int i = startIndex; i > stop; i--)
                if (ItemsEqual(_array[i], item, equalityComparer)) return i;
            return -1;
        }

        public bool Contains(T item) => IndexOf(item) >= 0;
        public bool Contains(T item, IEqualityComparer<T> equalityComparer) => IndexOf(item, 0, Length, equalityComparer) >= 0;

        public void CopyTo(T[] destination)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            int len = Length;
            for (int i = 0; i < len; i++) destination[i] = _array[i];
        }

        public void CopyTo(T[] destination, int destinationIndex)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            int len = Length;
            for (int i = 0; i < len; i++) destination[destinationIndex + i] = _array[i];
        }

        public void CopyTo(int sourceIndex, T[] destination, int destinationIndex, int length)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            int len = Length;
            if ((uint)sourceIndex > (uint)len || (uint)length > (uint)(len - sourceIndex))
                throw new ArgumentOutOfRangeException("sourceIndex");
            for (int i = 0; i < length; i++) destination[destinationIndex + i] = _array[sourceIndex + i];
        }

        public void CopyTo(Span<T> destination)
        {
            int len = Length;
            if (len > destination.Length) throw new ArgumentException("Destination too short.");
            for (int i = 0; i < len; i++) destination[i] = _array[i];
        }

        public T[] ToArray() => AsSpan().ToArray();

        public IEnumerable<TResult> OfType<TResult>()
        {
            int len = Length;
            var result = new List<TResult>();
            for (int i = 0; i < len; i++)
            {
                if (_array[i] is TResult matched) result.Add(matched);
            }
            return result;
        }

        public ImmutableArray<TOther> As<TOther>() where TOther : class
        {
            if (IsDefault) return default;
            if (_array is TOther[] cast) return new ImmutableArray<TOther>(cast);
            return default;
        }

        public ImmutableArray<TOther> CastArray<TOther>() where TOther : class
        {
            if (IsDefault) return default;
            return new ImmutableArray<TOther>((TOther[])(object)_array);
        }

        public static ImmutableArray<T> CastUp<TDerived>(ImmutableArray<TDerived> items) where TDerived : class, T
        {
            if (items.IsDefault) return default;
            return new ImmutableArray<T>(items._array);
        }

        public Builder ToBuilder()
        {
            int len = Length;
            var builder = new Builder(len);
            for (int i = 0; i < len; i++) builder.Add(_array[i]);
            return builder;
        }

        public bool Equals(ImmutableArray<T> other) => ReferenceEquals(_array, other._array);

        public override bool Equals(object obj) => obj is ImmutableArray<T> other && Equals(other);

        public override int GetHashCode() => _array == null ? 0 : RuntimeHelpers.GetHashCode(_array);

        public static bool operator ==(ImmutableArray<T> left, ImmutableArray<T> right) => left.Equals(right);
        public static bool operator !=(ImmutableArray<T> left, ImmutableArray<T> right) => !left.Equals(right);
        public static bool operator ==(ImmutableArray<T>? left, ImmutableArray<T>? right) =>
            left.GetValueOrDefault().Equals(right.GetValueOrDefault()) && left.HasValue == right.HasValue;
        public static bool operator !=(ImmutableArray<T>? left, ImmutableArray<T>? right) => !(left == right);

        public Enumerator GetEnumerator() => new Enumerator(_array);
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => new Enum(_array ?? Array.Empty<T>());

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

        public struct Enumerator
        {
            private readonly T[] _array;
            private int _index;

            internal Enumerator(T[] array)
            {
                _array = array;
                _index = -1;
            }

            public T Current => _array[_index];

            public bool MoveNext()
            {
                int next = _index + 1;
                if (_array != null && next < _array.Length)
                {
                    _index = next;
                    return true;
                }
                return false;
            }
        }

        public sealed class Builder : IList<T>, IReadOnlyList<T>
        {
            private T[] _elements;
            private int _count;

            internal Builder(int capacity)
            {
                if (capacity < 0) throw new ArgumentOutOfRangeException("capacity");
                _elements = capacity == 0 ? Array.Empty<T>() : new T[capacity];
                _count = 0;
            }

            public int Capacity
            {
                get => _elements.Length;
                set
                {
                    if (value < _count) throw new ArgumentException("Capacity cannot be less than Count.");
                    if (value == _elements.Length) return;
                    T[] next = value == 0 ? Array.Empty<T>() : new T[value];
                    for (int i = 0; i < _count; i++) next[i] = _elements[i];
                    _elements = next;
                }
            }

            public int Count
            {
                get => _count;
                set
                {
                    if (value < 0) throw new ArgumentOutOfRangeException("value");
                    if (value > _elements.Length) EnsureCapacity(value);
                    _count = value;
                }
            }

            public bool IsReadOnly => false;

            public T this[int index]
            {
                get
                {
                    if ((uint)index >= (uint)_count) throw new IndexOutOfRangeException();
                    return _elements[index];
                }
                set
                {
                    if ((uint)index >= (uint)_count) throw new IndexOutOfRangeException();
                    _elements[index] = value;
                }
            }

            public ref readonly T ItemRef(int index)
            {
                if ((uint)index >= (uint)_count) throw new IndexOutOfRangeException();
                return ref _elements[index];
            }

            private void EnsureCapacity(int min)
            {
                if (_elements.Length >= min) return;
                int nextCap = _elements.Length == 0 ? 4 : _elements.Length * 2;
                if (nextCap < min) nextCap = min;
                Capacity = nextCap;
            }

            public void Add(T item)
            {
                EnsureCapacity(_count + 1);
                _elements[_count++] = item;
            }

            public void AddRange(IEnumerable<T> items)
            {
                if (items == null) throw new ArgumentNullException("items");
                using var e = items.GetEnumerator();
                while (e.MoveNext()) Add(e.Current);
            }

            public void AddRange(ImmutableArray<T> items)
            {
                if (items.IsEmpty) return;
                EnsureCapacity(_count + items.Length);
                for (int i = 0; i < items.Length; i++) _elements[_count++] = items._array[i];
            }

            public void AddRange(ReadOnlySpan<T> items)
            {
                if (items.Length == 0) return;
                EnsureCapacity(_count + items.Length);
                for (int i = 0; i < items.Length; i++) _elements[_count++] = items[i];
            }

            public void Insert(int index, T item)
            {
                if ((uint)index > (uint)_count) throw new ArgumentOutOfRangeException("index");
                EnsureCapacity(_count + 1);
                for (int i = _count; i > index; i--) _elements[i] = _elements[i - 1];
                _elements[index] = item;
                _count++;
            }

            public bool Remove(T item)
            {
                int idx = IndexOf(item);
                if (idx < 0) return false;
                RemoveAt(idx);
                return true;
            }

            public void RemoveAt(int index)
            {
                if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException("index");
                _count--;
                for (int i = index; i < _count; i++) _elements[i] = _elements[i + 1];
                _elements[_count] = default;
            }

            public void Clear()
            {
                for (int i = 0; i < _count; i++) _elements[i] = default;
                _count = 0;
            }

            public bool Contains(T item) => IndexOf(item) >= 0;

            public int IndexOf(T item)
            {
                for (int i = 0; i < _count; i++)
                    if (CompilerIntrinsics.GenericEquals(_elements[i], item)) return i;
                return -1;
            }

            public void CopyTo(T[] array, int arrayIndex)
            {
                if (array == null) throw new ArgumentNullException("array");
                for (int i = 0; i < _count; i++) array[arrayIndex + i] = _elements[i];
            }

            public void Reverse()
            {
                int lo = 0, hi = _count - 1;
                while (lo < hi)
                {
                    T tmp = _elements[lo];
                    _elements[lo] = _elements[hi];
                    _elements[hi] = tmp;
                    lo++; hi--;
                }
            }

            public void Sort() => ImmutableSortHelper.SortRange(_elements, 0, _count, null);
            public void Sort(IComparer<T> comparer) => ImmutableSortHelper.SortRange(_elements, 0, _count, comparer);
            public void Sort(Comparison<T> comparison)
            {
                if (comparison == null) throw new ArgumentNullException("comparison");
                ImmutableSortHelper.SortRange(_elements, 0, _count, Comparer<T>.Create(comparison));
            }
            public void Sort(int index, int count, IComparer<T> comparer) => ImmutableSortHelper.SortRange(_elements, index, count, comparer);

            public ImmutableArray<T> ToImmutable()
            {
                if (_count == 0) return Empty;
                T[] copy = new T[_count];
                for (int i = 0; i < _count; i++) copy[i] = _elements[i];
                return new ImmutableArray<T>(copy);
            }

            public ImmutableArray<T> MoveToImmutable()
            {
                if (_count == 0) return Empty;
                if (_count != _elements.Length)
                    throw new InvalidOperationException("Capacity must equal Count for MoveToImmutable.");
                T[] array = _elements;
                _elements = Array.Empty<T>();
                _count = 0;
                return new ImmutableArray<T>(array);
            }

            public T[] ToArray()
            {
                if (_count == 0) return Array.Empty<T>();
                T[] copy = new T[_count];
                for (int i = 0; i < _count; i++) copy[i] = _elements[i];
                return copy;
            }

            public IEnumerator<T> GetEnumerator() => new Enum(ToArray());
        }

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
        public static ImmutableArray<T> Create<T>(T item1, T item2, T item3, T item4) => new ImmutableArray<T>(new T[] { item1, item2, item3, item4 });

        public static ImmutableArray<T> Create<T>(params T[] items)
        {
            if (items == null || items.Length == 0) return ImmutableArray<T>.Empty;
            T[] copy = new T[items.Length];
            for (int i = 0; i < items.Length; i++) copy[i] = items[i];
            return new ImmutableArray<T>(copy);
        }

        public static ImmutableArray<T> Create<T>(T[] items, int start, int length)
        {
            if (items == null) throw new ArgumentNullException("items");
            if ((uint)start > (uint)items.Length || (uint)length > (uint)(items.Length - start))
                throw new ArgumentOutOfRangeException("start");
            if (length == 0) return ImmutableArray<T>.Empty;
            T[] copy = new T[length];
            for (int i = 0; i < length; i++) copy[i] = items[start + i];
            return new ImmutableArray<T>(copy);
        }

        public static ImmutableArray<T> Create<T>(ImmutableArray<T> items, int start, int length)
        {
            if (items.IsDefault) throw new ArgumentNullException("items");
            return items.Slice(start, length);
        }

        public static ImmutableArray<T> Create<T>(ReadOnlySpan<T> items)
        {
            if (items.Length == 0) return ImmutableArray<T>.Empty;
            T[] copy = new T[items.Length];
            for (int i = 0; i < items.Length; i++) copy[i] = items[i];
            return new ImmutableArray<T>(copy);
        }

        public static ImmutableArray<T> Create<T>(Span<T> items) => Create((ReadOnlySpan<T>)items);

        public static ImmutableArray<T> CreateRange<T>(IEnumerable<T> items)
        {
            if (items == null) throw new ArgumentNullException("items");
            if (items is ImmutableArray<T> ia) return ia;
            var list = new List<T>(items);
            return list.Count == 0 ? ImmutableArray<T>.Empty : new ImmutableArray<T>(list.ToArray());
        }

        public static ImmutableArray<TResult> CreateRange<TSource, TResult>(ImmutableArray<TSource> items, Func<TSource, TResult> selector)
        {
            if (selector == null) throw new ArgumentNullException("selector");
            int len = items.Length;
            if (len == 0) return ImmutableArray<TResult>.Empty;
            TResult[] result = new TResult[len];
            for (int i = 0; i < len; i++) result[i] = selector(items[i]);
            return new ImmutableArray<TResult>(result);
        }

        public static ImmutableArray<TResult> CreateRange<TSource, TResult>(ImmutableArray<TSource> items, int start, int length, Func<TSource, TResult> selector)
        {
            if (selector == null) throw new ArgumentNullException("selector");
            int len = items.Length;
            if ((uint)start > (uint)len || (uint)length > (uint)(len - start))
                throw new ArgumentOutOfRangeException("start");
            if (length == 0) return ImmutableArray<TResult>.Empty;
            TResult[] result = new TResult[length];
            for (int i = 0; i < length; i++) result[i] = selector(items[start + i]);
            return new ImmutableArray<TResult>(result);
        }

        public static ImmutableArray<TResult> CreateRange<TSource, TArg, TResult>(ImmutableArray<TSource> items, Func<TSource, TArg, TResult> selector, TArg arg)
        {
            if (selector == null) throw new ArgumentNullException("selector");
            int len = items.Length;
            if (len == 0) return ImmutableArray<TResult>.Empty;
            TResult[] result = new TResult[len];
            for (int i = 0; i < len; i++) result[i] = selector(items[i], arg);
            return new ImmutableArray<TResult>(result);
        }

        public static ImmutableArray<TResult> CreateRange<TSource, TArg, TResult>(ImmutableArray<TSource> items, int start, int length, Func<TSource, TArg, TResult> selector, TArg arg)
        {
            if (selector == null) throw new ArgumentNullException("selector");
            int len = items.Length;
            if ((uint)start > (uint)len || (uint)length > (uint)(len - start))
                throw new ArgumentOutOfRangeException("start");
            if (length == 0) return ImmutableArray<TResult>.Empty;
            TResult[] result = new TResult[length];
            for (int i = 0; i < length; i++) result[i] = selector(items[start + i], arg);
            return new ImmutableArray<TResult>(result);
        }

        public static ImmutableArray<T>.Builder CreateBuilder<T>() => new ImmutableArray<T>.Builder(0);
        public static ImmutableArray<T>.Builder CreateBuilder<T>(int initialCapacity) => new ImmutableArray<T>.Builder(initialCapacity);

        public static ImmutableArray<TSource> ToImmutableArray<TSource>(this IEnumerable<TSource> items)
        {
            if (items == null) throw new ArgumentNullException("items");
            if (items is ImmutableArray<TSource> ia) return ia;
            return CreateRange(items);
        }

        public static ImmutableArray<TSource> ToImmutableArray<TSource>(this ImmutableArray<TSource> items) => items;
        public static ImmutableArray<T> ToImmutableArray<T>(this ReadOnlySpan<T> items) => Create(items);
        public static ImmutableArray<T> ToImmutableArray<T>(this Span<T> items) => Create((ReadOnlySpan<T>)items);

        public static int BinarySearch<T>(ImmutableArray<T> array, T value) => BinarySearch(array, 0, array.Length, value, null);
        public static int BinarySearch<T>(ImmutableArray<T> array, T value, IComparer<T> comparer) => BinarySearch(array, 0, array.Length, value, comparer);
        public static int BinarySearch<T>(ImmutableArray<T> array, int index, int length, T value) => BinarySearch(array, index, length, value, null);

        public static int BinarySearch<T>(ImmutableArray<T> array, int index, int length, T value, IComparer<T> comparer)
        {
            int len = array.Length;
            if ((uint)index > (uint)len || (uint)length > (uint)(len - index))
                throw new ArgumentOutOfRangeException("index");
            return ImmutableSortHelper.BinarySearch(array._array, index, length, value, comparer);
        }
    }

    internal static class ImmutableSortHelper
    {
        public static void SortRange<T>(T[] array, int index, int count, IComparer<T> comparer)
        {
            if (count <= 1) return;
            QuickSort(array, index, index + count - 1, comparer);
        }

        private static int Compare<T>(T a, T b, IComparer<T> comparer)
            => comparer != null ? comparer.Compare(a, b) : CompilerIntrinsics.GenericCompare(a, b);

        private static void QuickSort<T>(T[] arr, int left, int right, IComparer<T> comparer)
        {
            while (left < right)
            {
                if (right - left < 16)
                {
                    for (int i = left + 1; i <= right; i++)
                    {
                        T key = arr[i];
                        int j = i - 1;
                        while (j >= left && Compare(arr[j], key, comparer) > 0)
                        {
                            arr[j + 1] = arr[j];
                            j--;
                        }
                        arr[j + 1] = key;
                    }
                    return;
                }

                int mid = left + ((right - left) >> 1);
                T pivot = arr[mid];
                int i2 = left, j2 = right;
                while (i2 <= j2)
                {
                    while (Compare(arr[i2], pivot, comparer) < 0) i2++;
                    while (Compare(arr[j2], pivot, comparer) > 0) j2--;
                    if (i2 <= j2)
                    {
                        T tmp = arr[i2];
                        arr[i2] = arr[j2];
                        arr[j2] = tmp;
                        i2++;
                        j2--;
                    }
                }
                if (j2 - left < right - i2)
                {
                    if (left < j2) QuickSort(arr, left, j2, comparer);
                    left = i2;
                }
                else
                {
                    if (i2 < right) QuickSort(arr, i2, right, comparer);
                    right = j2;
                }
            }
        }

        public static int BinarySearch<T>(T[] array, int index, int length, T value, IComparer<T> comparer)
        {
            int lo = index;
            int hi = index + length - 1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                int cmp = Compare(array[mid], value, comparer);
                if (cmp == 0) return mid;
                if (cmp < 0) lo = mid + 1;
                else hi = mid - 1;
            }
            return ~lo;
        }
    }
}
