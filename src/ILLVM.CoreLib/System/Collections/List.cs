using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;

namespace System.Collections.Generic
{
    /// <summary>
    /// 泛型动态数组（编译期单态化，支持值类型与 ARC 引用类型，含零分配 struct Enumerator 与 Sort/Find/BinarySearch 等完整常用 API）。
    /// </summary>
    public class List<T> : IList<T>, IReadOnlyList<T>
    {
        private T[] _items;
        private int _count;
        private int _version;

        public bool IsReadOnly => false;

        internal Span<T> AsSpanInternal() => new Span<T>(_items, 0, _count);

        internal void SetCountInternal(int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            _version++;
            if (count > _items.Length)
            {
                int newCap = _items.Length == 0 ? 4 : _items.Length * 2;
                if (newCap < count) newCap = count;
                Array.Resize(ref _items, newCap);
            }
            else if (count < _count)
            {
                Array.Clear(_items, count, _count - count);
            }
            _count = count;
        }

        public List()
        {
            _items = Array.Empty<T>();
            _count = 0;
        }

        public List(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException("capacity");
            _items = capacity == 0 ? Array.Empty<T>() : new T[capacity];
            _count = 0;
        }

        public List(IEnumerable<T> collection)
        {
            if (collection == null) throw new ArgumentNullException("collection");
            _items = Array.Empty<T>();
            _count = 0;
            AddRange(collection);
        }

        public int Count => _count;

        public int Capacity
        {
            get => _items.Length;
            set
            {
                if (value < _count) throw new ArgumentOutOfRangeException("value");
                if (value > 0x7FFFFFC7) throw new OutOfMemoryException();
                if (value != _items.Length)
                {
                    T[] next = value == 0 ? Array.Empty<T>() : new T[value];
                    for (int i = 0; i < _count; i++) next[i] = _items[i];
                    _items = next;
                }
            }
        }

        public T this[int index]
        {
            get
            {
                if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException("index");
                return _items[index];
            }
            set
            {
                if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException("index");
                _items[index] = value;
                _version++;
            }
        }

        public int EnsureCapacity(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException("capacity");
            if (_items.Length < capacity)
            {
                uint newCap = _items.Length == 0 ? 4u : (uint)_items.Length * 2u;
                if (newCap > 0x7FFFFFC7u) newCap = 0x7FFFFFC7u;
                if (newCap < (uint)capacity) newCap = (uint)capacity;
                if (newCap > 0x7FFFFFC7u) throw new OutOfMemoryException();
                Capacity = (int)newCap;
            }
            return _items.Length;
        }

        public void Add(T item)
        {
            EnsureCapacity(_count + 1);
            _items[_count++] = item;
            _version++;
        }

        public void AddRange(IEnumerable<T> collection)
        {
            if (collection == null) throw new ArgumentNullException("collection");
            if (collection is ICollection<T> c)
            {
                int count = c.Count;
                if (count > 0)
                {
                    if (count > int.MaxValue - _count) throw new OverflowException();
                    int newCount = _count + count;
                    EnsureCapacity(newCount);
                    c.CopyTo(_items, _count);
                    _count = newCount;
                    _version++;
                }
                return;
            }
            using var e = collection.GetEnumerator();
            while (e.MoveNext()) Add(e.Current);
        }

        public ReadOnlyCollection<T> AsReadOnly() => new ReadOnlyCollection<T>(this);

        public List<TOutput> ConvertAll<TOutput>(Converter<T, TOutput> converter)
        {
            if (converter == null) throw new ArgumentNullException("converter");
            var res = new List<TOutput>(_count);
            for (int i = 0; i < _count; i++) res.Add(converter(_items[i]));
            return res;
        }

        public void Clear()
        {
            if (_count > 0)
            {
                for (int i = 0; i < _count; i++) _items[i] = default(T);
                _count = 0;
            }
            _version++;
        }

        public int IndexOf(T item) => IndexOf(item, 0, _count);
        public int IndexOf(T item, int index)
        {
            if ((uint)index > (uint)_count) throw new ArgumentOutOfRangeException(nameof(index));
            return IndexOf(item, index, _count - index);
        }

        public int IndexOf(T item, int index, int count)
        {
            if ((uint)index > (uint)_count) throw new ArgumentOutOfRangeException(nameof(index));
            if (count < 0 || index + count > _count) throw new ArgumentOutOfRangeException(nameof(count));
            int end = index + count;
            for (int i = index; i < end; i++)
                if (CompilerIntrinsics.GenericEquals(_items[i], item)) return i;
            return -1;
        }

        public int LastIndexOf(T item) => _count == 0 ? -1 : LastIndexOf(item, _count - 1, _count);
        public int LastIndexOf(T item, int index)
        {
            if (index >= _count) throw new ArgumentOutOfRangeException(nameof(index));
            return LastIndexOf(item, index, index + 1);
        }
        public int LastIndexOf(T item, int index, int count)
        {
            if (_count != 0 && index < 0) throw new ArgumentOutOfRangeException(nameof(index));
            if (_count != 0 && count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (_count == 0) return -1;
            if (index >= _count) throw new ArgumentOutOfRangeException(nameof(index));
            if (count > index + 1) throw new ArgumentOutOfRangeException(nameof(count));
            int stop = index - count + 1;
            for (int i = index; i >= stop; i--)
                if (CompilerIntrinsics.GenericEquals(_items[i], item)) return i;
            return -1;
        }

        public bool Contains(T item) => IndexOf(item) >= 0;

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
            for (int i = index; i < _count - 1; i++) _items[i] = _items[i + 1];
            _count--;
            _items[_count] = default(T);
            _version++;
        }

        public int RemoveAll(Predicate<T> match)
        {
            if (match == null) throw new ArgumentNullException("match");
            int write = 0;
            for (int read = 0; read < _count; read++)
            {
                if (!match(_items[read]))
                    _items[write++] = _items[read];
            }
            int removed = _count - write;
            for (int i = write; i < _count; i++) _items[i] = default(T);
            _count = write;
            if (removed > 0) _version++;
            return removed;
        }

        public void Insert(int index, T item)
        {
            if ((uint)index > (uint)_count) throw new ArgumentOutOfRangeException("index");
            EnsureCapacity(_count + 1);
            for (int i = _count; i > index; i--) _items[i] = _items[i - 1];
            _items[index] = item;
            _count++;
            _version++;
        }

        public void InsertRange(int index, IEnumerable<T> collection)
        {
            if (collection == null) throw new ArgumentNullException("collection");
            if ((uint)index > (uint)_count) throw new ArgumentOutOfRangeException("index");
            if (collection is ICollection<T> c)
            {
                int count = c.Count;
                if (count > 0)
                {
                    if (count > int.MaxValue - _count) throw new OverflowException();
                    EnsureCapacity(_count + count);
                    if (index < _count)
                        Array.Copy(_items, index, _items, index + count, _count - index);
                    if (ReferenceEquals(this, c))
                    {
                        Array.Copy(_items, 0, _items, index, index);
                        Array.Copy(_items, index + count, _items, index * 2, _count - index);
                    }
                    else
                    {
                        c.CopyTo(_items, index);
                    }
                    _count += count;
                    _version++;
                }
                return;
            }
            var tmp = new List<T>(collection);
            int addCount = tmp.Count;
            if (addCount == 0) return;
            if (addCount > int.MaxValue - _count) throw new OverflowException();
            EnsureCapacity(_count + addCount);
            for (int i = _count - 1; i >= index; i--) _items[i + addCount] = _items[i];
            for (int i = 0; i < addCount; i++) _items[index + i] = tmp[i];
            _count += addCount;
            _version++;
        }

        public void RemoveRange(int index, int count)
        {
            if (index < 0 || count < 0 || index + count > _count) throw new ArgumentOutOfRangeException("count");
            if (count == 0) return;
            for (int i = index + count; i < _count; i++) _items[i - count] = _items[i];
            for (int i = _count - count; i < _count; i++) _items[i] = default(T);
            _count -= count;
            _version++;
        }

        public void Reverse() { if (_count > 1) Array.Reverse(_items, 0, _count); _version++; }
        public void Reverse(int index, int count)
        {
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (_count - index < count) throw new ArgumentException("Offset and length were out of bounds for the array or count is greater than the number of elements from index to the end of the source collection.");
            if (count > 1) Array.Reverse(_items, index, count);
            _version++;
        }

        public void Sort() { Sort(0, _count, null); }
        public void Sort(IComparer<T> comparer) { Sort(0, _count, comparer); }
        public void Sort(int index, int count, IComparer<T> comparer)
        {
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (_count - index < count) throw new ArgumentException("Offset and length were out of bounds for the array or count is greater than the number of elements from index to the end of the source collection.");
            if (count > 1) Array.Sort(_items, index, count, comparer);
            _version++;
        }
        public void Sort(Comparison<T> comparison)
        {
            if (comparison == null) throw new ArgumentNullException(nameof(comparison));
            if (_count > 1)
            {
                T[] tmp = ToArray();
                Array.Sort(tmp, comparison);
                for (int i = 0; i < _count; i++) _items[i] = tmp[i];
            }
            _version++;
        }

        public int BinarySearch(T item) => BinarySearch(0, _count, item, null);
        public int BinarySearch(T item, IComparer<T> comparer) => BinarySearch(0, _count, item, comparer);
        public int BinarySearch(int index, int count, T item, IComparer<T> comparer)
        {
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (_count - index < count) throw new ArgumentException("Offset and length were out of bounds for the array or count is greater than the number of elements from index to the end of the source collection.");
            return Array.BinarySearch(_items, index, count, item, comparer);
        }

        public bool Exists(Predicate<T> match) => FindIndex(match) >= 0;

        public bool TrueForAll(Predicate<T> match)
        {
            if (match == null) throw new ArgumentNullException("match");
            for (int i = 0; i < _count; i++) if (!match(_items[i])) return false;
            return true;
        }

        public T Find(Predicate<T> match)
        {
            if (match == null) throw new ArgumentNullException("match");
            for (int i = 0; i < _count; i++) if (match(_items[i])) return _items[i];
            return default(T);
        }

        public T FindLast(Predicate<T> match)
        {
            if (match == null) throw new ArgumentNullException("match");
            for (int i = _count - 1; i >= 0; i--) if (match(_items[i])) return _items[i];
            return default(T);
        }

        public int FindIndex(Predicate<T> match) => FindIndex(0, _count, match);
        public int FindIndex(int startIndex, Predicate<T> match) => FindIndex(startIndex, _count - startIndex, match);
        public int FindIndex(int startIndex, int count, Predicate<T> match)
        {
            if ((uint)startIndex > (uint)_count) throw new ArgumentOutOfRangeException(nameof(startIndex));
            if (count < 0 || startIndex > _count - count) throw new ArgumentOutOfRangeException(nameof(count));
            if (match == null) throw new ArgumentNullException(nameof(match));
            int end = startIndex + count;
            for (int i = startIndex; i < end; i++) if (match(_items[i])) return i;
            return -1;
        }

        public int FindLastIndex(Predicate<T> match) => FindLastIndex(_count - 1, _count, match);
        public int FindLastIndex(int startIndex, Predicate<T> match) => FindLastIndex(startIndex, startIndex + 1, match);
        public int FindLastIndex(int startIndex, int count, Predicate<T> match)
        {
            if (match == null) throw new ArgumentNullException(nameof(match));
            if (_count == 0)
            {
                if (startIndex != -1) throw new ArgumentOutOfRangeException(nameof(startIndex));
            }
            else
            {
                if ((uint)startIndex >= (uint)_count) throw new ArgumentOutOfRangeException(nameof(startIndex));
            }
            if (count < 0 || startIndex - count + 1 < 0) throw new ArgumentOutOfRangeException(nameof(count));
            int stop = startIndex - count;
            for (int i = startIndex; i > stop; i--) if (match(_items[i])) return i;
            return -1;
        }

        public List<T> FindAll(Predicate<T> match)
        {
            if (match == null) throw new ArgumentNullException("match");
            var res = new List<T>();
            for (int i = 0; i < _count; i++) if (match(_items[i])) res.Add(_items[i]);
            return res;
        }

        public void ForEach(Action<T> action)
        {
            if (action == null) throw new ArgumentNullException("action");
            for (int i = 0; i < _count; i++) action(_items[i]);
        }

        public List<T> GetRange(int index, int count)
        {
            if (index < 0 || count < 0 || index + count > _count) throw new ArgumentOutOfRangeException("count");
            var res = new List<T>(count);
            for (int i = 0; i < count; i++) res.Add(_items[index + i]);
            return res;
        }

        public List<T> Slice(int start, int length) => GetRange(start, length);

        public void CopyTo(T[] array) => Array.Copy(_items, 0, array, 0, _count);
        public void CopyTo(T[] array, int arrayIndex) => Array.Copy(_items, 0, array, arrayIndex, _count);
        public void CopyTo(int index, T[] array, int arrayIndex, int count) => Array.Copy(_items, index, array, arrayIndex, count);

        public void TrimExcess()
        {
            if (_count < _items.Length) Capacity = _count < 4 ? 4 : _count;
        }

        public T[] ToArray()
        {
            T[] res = new T[_count];
            for (int i = 0; i < _count; i++) res[i] = _items[i];
            return res;
        }

        /// <summary>返回零堆分配的值类型枚举器，供 C# foreach 使用。</summary>
        public Enumerator GetEnumerator() => new Enumerator(this);

        IEnumerator<T> IEnumerable<T>.GetEnumerator() => _count == 0 ? EmptyEnumerator.Instance : new RefEnumerator(this);
        IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<T>)this).GetEnumerator();

        private sealed class EmptyEnumerator : IEnumerator<T>
        {
            public static readonly EmptyEnumerator Instance = new EmptyEnumerator();
            public T Current => throw new InvalidOperationException("Enumeration has either not started or has already finished.");
            object IEnumerator.Current => Current;
            public bool MoveNext() => false;
            public void Reset() { }
            public void Dispose() { }
        }

        private sealed class RefEnumerator : IEnumerator<T>
        {
            private readonly List<T> _list;
            private int _index;
            private readonly int _version;
            private T _current;

            public RefEnumerator(List<T> list)
            {
                _list = list;
                _index = 0;
                _version = list._version;
                _current = default(T);
            }

            public T Current => _current;
            object IEnumerator.Current
            {
                get
                {
                    if (_index == 0 || _index == _list._count + 1)
                        throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                    return _current;
                }
            }

            public bool MoveNext()
            {
                if (_version != _list._version) throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                if ((uint)_index < (uint)_list._count)
                {
                    _current = _list._items[_index];
                    _index++;
                    return true;
                }
                _index = _list._count + 1;
                _current = default(T);
                return false;
            }

            public void Reset()
            {
                if (_version != _list._version) throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                _index = 0;
                _current = default(T);
            }
            public void Dispose() { }
        }

        public struct Enumerator : IEnumerator<T>
        {
            private List<T> _list;
            private int _index;
            private readonly int _version;
            private T _current;

            public Enumerator(List<T> list)
            {
                _list = list;
                _index = 0;
                _version = list._version;
                _current = default(T);
            }

            public void Reset()
            {
                if (_version != _list._version) throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                _index = 0;
                _current = default(T);
            }
            public void Dispose() { }

            public T Current => _current;
            object IEnumerator.Current
            {
                get
                {
                    if (_index == 0 || _index == _list._count + 1)
                        throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                    return _current;
                }
            }

            public bool MoveNext()
            {
                if (_version != _list._version) throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                if ((uint)_index < (uint)_list._count)
                {
                    _current = _list._items[_index];
                    _index++;
                    return true;
                }
                _index = _list._count + 1;
                _current = default(T);
                return false;
            }
        }
    }
}
