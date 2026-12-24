using System.Collections.Generic;

namespace System.Linq
{
    /// <summary>表示具有公共键的对象集合（协变接口，零装箱）。</summary>
    public interface IGrouping<out TKey, out TElement> : IEnumerable<TElement>
    {
        TKey Key { get; }
    }

    /// <summary>表示按键分组的元素集合。</summary>
    public sealed class Grouping<TKey, TElement> : IGrouping<TKey, TElement>, IList<TElement>
    {
        private readonly TKey _key;
        private readonly List<TElement> _elements;

        public Grouping(TKey key)
        {
            _key = key;
            _elements = new List<TElement>();
        }

        internal Grouping(TKey key, int initialCapacity)
        {
            _key = key;
            _elements = new List<TElement>(initialCapacity);
        }

        public TKey Key => _key;
        public int Count => _elements.Count;
        public TElement this[int index]
        {
            get
            {
                if ((uint)index >= (uint)_elements.Count)
                    throw new ArgumentOutOfRangeException(nameof(index));
                return _elements[index];
            }
        }

        internal List<TElement> Elements => _elements;

        internal void Add(TElement element) => _elements.Add(element);

        public List<TElement> ToList()
        {
            var copy = new List<TElement>(_elements.Count);
            copy.AddRange(_elements);
            return copy;
        }

        public TElement[] ToArray() => _elements.ToArray();

        public List<TElement>.Enumerator GetEnumerator() => _elements.GetEnumerator();

        IEnumerator<TElement> IEnumerable<TElement>.GetEnumerator() => ((IEnumerable<TElement>)_elements).GetEnumerator();
        Collections.IEnumerator Collections.IEnumerable.GetEnumerator() => ((IEnumerable<TElement>)_elements).GetEnumerator();

        int ICollection<TElement>.Count => _elements.Count;
        bool ICollection<TElement>.IsReadOnly => true;
        void ICollection<TElement>.Add(TElement item) => throw new NotSupportedException();
        void ICollection<TElement>.Clear() => throw new NotSupportedException();
        bool ICollection<TElement>.Contains(TElement item) => _elements.Contains(item);
        void ICollection<TElement>.CopyTo(TElement[] array, int arrayIndex) => _elements.CopyTo(array, arrayIndex);
        bool ICollection<TElement>.Remove(TElement item) => throw new NotSupportedException();
        int IList<TElement>.IndexOf(TElement item) => _elements.IndexOf(item);
        void IList<TElement>.Insert(int index, TElement item) => throw new NotSupportedException();
        void IList<TElement>.RemoveAt(int index) => throw new NotSupportedException();
        TElement IList<TElement>.this[int index]
        {
            get
            {
                if ((uint)index >= (uint)_elements.Count)
                    throw new ArgumentOutOfRangeException(nameof(index));
                return _elements[index];
            }
            set => throw new NotSupportedException();
        }
    }

    /// <summary>定义将数据结构的键映射到值序列的索引器、大小属性和布尔搜索方法。</summary>
    public interface ILookup<TKey, TElement> : IEnumerable<IGrouping<TKey, TElement>>
    {
        int Count { get; }
        IEnumerable<TElement> this[TKey key] { get; }
        bool Contains(TKey key);
    }

    /// <summary>表示键映射到值集合的只读集合。</summary>
    public sealed class Lookup<TKey, TElement> : ILookup<TKey, TElement>, ICollection<IGrouping<TKey, TElement>>
    {
        private readonly List<Grouping<TKey, TElement>> _groups;
        private readonly Dictionary<TKey, int> _keyToIndex;
        private Grouping<TKey, TElement> _nullGroup;

        internal Lookup(IEqualityComparer<TKey> comparer)
        {
            _groups = new List<Grouping<TKey, TElement>>();
            _keyToIndex = new Dictionary<TKey, int>(comparer);
        }

        internal Lookup(int capacity, IEqualityComparer<TKey> comparer)
        {
            _groups = new List<Grouping<TKey, TElement>>(capacity);
            _keyToIndex = new Dictionary<TKey, int>(capacity, comparer);
        }

        internal void Add(TKey key, TElement element)
        {
            if (key == null)
            {
                if (_nullGroup == null)
                {
                    _nullGroup = new Grouping<TKey, TElement>(key);
                    _groups.Add(_nullGroup);
                }
                _nullGroup.Add(element);
                return;
            }
            if (_keyToIndex.TryGetValue(key, out int idx))
            {
                _groups[idx].Add(element);
            }
            else
            {
                var group = new Grouping<TKey, TElement>(key);
                group.Add(element);
                _keyToIndex.Add(key, _groups.Count);
                _groups.Add(group);
            }
        }

        public int Count => _groups.Count;

        public IEnumerable<TElement> this[TKey key]
        {
            get
            {
                if (key == null)
                    return _nullGroup ?? Enumerable.Empty<TElement>();
                if (_keyToIndex.TryGetValue(key, out int idx))
                    return _groups[idx];
                return Enumerable.Empty<TElement>();
            }
        }

        public bool Contains(TKey key) => key == null ? _nullGroup != null : _keyToIndex.ContainsKey(key);

        public IEnumerable<TResult> ApplyResultSelector<TResult>(Func<TKey, IEnumerable<TElement>, TResult> resultSelector)
        {
            if (resultSelector == null) throw new ArgumentNullException(nameof(resultSelector));
            return ApplyResultSelectorIterator(resultSelector);
        }

        private IEnumerable<TResult> ApplyResultSelectorIterator<TResult>(Func<TKey, IEnumerable<TElement>, TResult> resultSelector)
        {
            for (int i = 0; i < _groups.Count; i++)
            {
                var g = _groups[i];
                yield return resultSelector(g.Key, g);
            }
        }

        public IEnumerator<IGrouping<TKey, TElement>> GetEnumerator() => new RefEnumerator(_groups);
        Collections.IEnumerator Collections.IEnumerable.GetEnumerator() => new RefEnumerator(_groups);

        bool ICollection<IGrouping<TKey, TElement>>.IsReadOnly => true;
        void ICollection<IGrouping<TKey, TElement>>.Add(IGrouping<TKey, TElement> item) => throw new NotSupportedException();
        void ICollection<IGrouping<TKey, TElement>>.Clear() => throw new NotSupportedException();
        bool ICollection<IGrouping<TKey, TElement>>.Remove(IGrouping<TKey, TElement> item) => throw new NotSupportedException();
        bool ICollection<IGrouping<TKey, TElement>>.Contains(IGrouping<TKey, TElement> item)
        {
            if (item == null) return false;
            for (int i = 0; i < _groups.Count; i++)
                if (ReferenceEquals(_groups[i], item)) return true;
            return false;
        }
        void ICollection<IGrouping<TKey, TElement>>.CopyTo(IGrouping<TKey, TElement>[] array, int arrayIndex)
        {
            if (array == null) throw new ArgumentNullException(nameof(array));
            if (arrayIndex < 0) throw new ArgumentOutOfRangeException(nameof(arrayIndex));
            if (array.Length - arrayIndex < _groups.Count) throw new ArgumentException("Destination array is not long enough.");
            for (int i = 0; i < _groups.Count; i++)
                array[arrayIndex + i] = _groups[i];
        }

        private sealed class RefEnumerator : IEnumerator<IGrouping<TKey, TElement>>
        {
            private readonly List<Grouping<TKey, TElement>> _groups;
            private int _index;

            public RefEnumerator(List<Grouping<TKey, TElement>> groups)
            {
                _groups = groups;
                _index = -1;
            }

            public IGrouping<TKey, TElement> Current => _groups[_index];

            public bool MoveNext()
            {
                _index++;
                return _index < _groups.Count;
            }

            public void Reset() => _index = -1;
            public void Dispose() { }
        }
    }
}
