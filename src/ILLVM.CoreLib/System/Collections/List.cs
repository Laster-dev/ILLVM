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

        public bool IsReadOnly => false;

        internal Span<T> AsSpanInternal() => new Span<T>(_items, 0, _count);

        public List()
        {
            _items = new T[4];
            _count = 0;
        }

        public List(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException("capacity");
            _items = new T[capacity < 4 ? 4 : capacity];
            _count = 0;
        }

        public List(IEnumerable<T> collection)
        {
            if (collection == null) throw new ArgumentNullException("collection");
            _items = new T[4];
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
                if (value != _items.Length)
                {
                    T[] next = new T[value];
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
            }
        }

        public int EnsureCapacity(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException("capacity");
            if (_items.Length < capacity)
            {
                int newCap = _items.Length == 0 ? 4 : _items.Length * 2;
                if (newCap < capacity) newCap = capacity;
                Capacity = newCap;
            }
            return _items.Length;
        }

        public void Add(T item)
        {
            EnsureCapacity(_count + 1);
            _items[_count++] = item;
        }

        public void AddRange(IEnumerable<T> collection)
        {
            if (collection == null) throw new ArgumentNullException("collection");
            using var e = collection.GetEnumerator();
            while (e.MoveNext()) Add(e.Current);
        }

        public void AddRange(T[] collection)
        {
            if (collection == null) throw new ArgumentNullException("collection");
            EnsureCapacity(_count + collection.Length);
            for (int i = 0; i < collection.Length; i++) _items[_count++] = collection[i];
        }

        public void AddRange(List<T> collection)
        {
            if (collection == null) throw new ArgumentNullException("collection");
            EnsureCapacity(_count + collection._count);
            for (int i = 0; i < collection._count; i++) _items[_count++] = collection._items[i];
        }

        public ReadOnlyCollection<T> AsReadOnly() => new ReadOnlyCollection<T>(ToArray());

        public List<TOutput> ConvertAll<TOutput>(Converter<T, TOutput> converter)
        {
            if (converter == null) throw new ArgumentNullException("converter");
            var res = new List<TOutput>(_count);
            for (int i = 0; i < _count; i++) res.Add(converter(_items[i]));
            return res;
        }

        public void Clear()
        {
            for (int i = 0; i < _count; i++) _items[i] = default(T);
            _count = 0;
        }

        public int IndexOf(T item) => IndexOf(item, 0, _count);
        public int IndexOf(T item, int index) => IndexOf(item, index, _count - index);

        public int IndexOf(T item, int index, int count)
        {
            int end = index + count;
            for (int i = index; i < end; i++)
                if (CompilerIntrinsics.GenericEquals(_items[i], item)) return i;
            return -1;
        }

        public int LastIndexOf(T item) => _count == 0 ? -1 : LastIndexOf(item, _count - 1, _count);
        public int LastIndexOf(T item, int index) => _count == 0 ? -1 : LastIndexOf(item, index, index + 1);
        public int LastIndexOf(T item, int index, int count)
        {
            if (_count == 0) return -1;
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
            return removed;
        }

        public void Insert(int index, T item)
        {
            if ((uint)index > (uint)_count) throw new ArgumentOutOfRangeException("index");
            EnsureCapacity(_count + 1);
            for (int i = _count; i > index; i--) _items[i] = _items[i - 1];
            _items[index] = item;
            _count++;
        }

        public void InsertRange(int index, IEnumerable<T> collection)
        {
            if (collection == null) throw new ArgumentNullException("collection");
            if ((uint)index > (uint)_count) throw new ArgumentOutOfRangeException("index");
            var tmp = new List<T>(collection);
            int addCount = tmp.Count;
            if (addCount == 0) return;
            EnsureCapacity(_count + addCount);
            for (int i = _count - 1; i >= index; i--) _items[i + addCount] = _items[i];
            for (int i = 0; i < addCount; i++) _items[index + i] = tmp[i];
            _count += addCount;
        }

        public void RemoveRange(int index, int count)
        {
            if (index < 0 || count < 0 || index + count > _count) throw new ArgumentOutOfRangeException("count");
            if (count == 0) return;
            for (int i = index + count; i < _count; i++) _items[i - count] = _items[i];
            for (int i = _count - count; i < _count; i++) _items[i] = default(T);
            _count -= count;
        }

        public void Reverse() => Array.Reverse(_items, 0, _count);
        public void Reverse(int index, int count) => Array.Reverse(_items, index, count);

        public void Sort() => Array.Sort(_items, 0, _count);
        public void Sort(IComparer<T> comparer) => Array.Sort(_items, 0, _count, comparer);
        public void Sort(int index, int count, IComparer<T> comparer) => Array.Sort(_items, index, count, comparer);
        public void Sort(Comparison<T> comparison)
        {
            if (_count <= 1) return;
            T[] tmp = ToArray();
            Array.Sort(tmp, comparison);
            for (int i = 0; i < _count; i++) _items[i] = tmp[i];
        }

        public int BinarySearch(T item) => Array.BinarySearch(_items, 0, _count, item);
        public int BinarySearch(T item, IComparer<T> comparer) => Array.BinarySearch(_items, 0, _count, item, comparer);
        public int BinarySearch(int index, int count, T item, IComparer<T> comparer) => Array.BinarySearch(_items, index, count, item, comparer);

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
            if (match == null) throw new ArgumentNullException("match");
            if (startIndex < 0 || count < 0 || startIndex + count > _count) throw new ArgumentOutOfRangeException("count");
            int end = startIndex + count;
            for (int i = startIndex; i < end; i++) if (match(_items[i])) return i;
            return -1;
        }

        public int FindLastIndex(Predicate<T> match) => _count == 0 ? -1 : FindLastIndex(_count - 1, _count, match);
        public int FindLastIndex(int startIndex, Predicate<T> match) => _count == 0 ? -1 : FindLastIndex(startIndex, startIndex + 1, match);
        public int FindLastIndex(int startIndex, int count, Predicate<T> match)
        {
            if (match == null) throw new ArgumentNullException("match");
            if (_count == 0) return -1;
            int stop = startIndex - count + 1;
            for (int i = startIndex; i >= stop; i--) if (match(_items[i])) return i;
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

        IEnumerator<T> IEnumerable<T>.GetEnumerator() => new RefEnumerator(this);

        private sealed class RefEnumerator : IEnumerator<T>
        {
            private readonly List<T> _list;
            private int _index;

            public RefEnumerator(List<T> list)
            {
                _list = list;
                _index = -1;
            }

            public T Current => _list[_index];

            public bool MoveNext()
            {
                _index++;
                return _index < _list._count;
            }

            public void Reset() => _index = -1;
            public void Dispose() { }
        }

        public struct Enumerator
        {
            private List<T> _list;
            private int _index;

            public Enumerator(List<T> list)
            {
                _list = list;
                _index = -1;
            }

            public T Current => _list[_index];

            public bool MoveNext()
            {
                _index++;
                return _index < _list._count;
            }
        }
    }
}
