using System.Runtime.CompilerServices;

namespace System.Collections.Generic
{
    /// <summary>
    /// 双向链表节点（Prev 使用 WeakReference 避免 ARC 循环引用，实现零泄漏自动析构）。
    /// </summary>
    public sealed class LinkedListNode<T>
    {
        internal LinkedListNode<T> NextNode;
        internal WeakReference<LinkedListNode<T>> PrevWeak;
        internal WeakReference<LinkedList<T>> ListWeak;
        private T _value;

        public T Value { get => _value; set => _value = value; }

        public ref T ValueRef => ref _value;

        public LinkedListNode(T value) { _value = value; }

        public LinkedList<T> List => ListWeak != null && ListWeak.TryGetTarget(out LinkedList<T> l) ? l : null;
        public LinkedListNode<T> Next => NextNode;

        public LinkedListNode<T> Previous
        {
            get
            {
                if (PrevWeak == null) return null;
                return PrevWeak.TryGetTarget(out LinkedListNode<T> prev) ? prev : null;
            }
        }
    }

    /// <summary>表示双向链表（ARC 零循环引用泄漏实现，100% 对齐 .NET 11 LinkedList&lt;T&gt;）。</summary>
    public class LinkedList<T> : ICollection<T>, IReadOnlyCollection<T>, ICollection
    {
        private LinkedListNode<T> _head;
        private LinkedListNode<T> _tail;
        private int _count;
        private int _version;

        public LinkedList() { }
        public LinkedList(IEnumerable<T> collection)
        {
            if (collection == null) throw new ArgumentNullException(nameof(collection));
            using var e = collection.GetEnumerator();
            while (e.MoveNext()) AddLast(e.Current);
        }

        public int Count => _count;
        public LinkedListNode<T> First => _head;
        public LinkedListNode<T> Last => _tail;
        bool ICollection<T>.IsReadOnly => false;
        void ICollection<T>.Add(T item) => AddLast(item);
        bool ICollection.IsSynchronized => false;
        object ICollection.SyncRoot => this;

        void ICollection.CopyTo(Array array, int index)
        {
            if (array == null) throw new ArgumentNullException(nameof(array));
            if (array.Rank != 1) throw new ArgumentException("Only single dimensional arrays are supported.", nameof(array));
            if ((uint)index > (uint)array.Length) throw new ArgumentOutOfRangeException(nameof(index));
            if (array.Length - index < _count) throw new ArgumentException("Destination array is not long enough.");
            if (array is T[] typed)
            {
                CopyTo(typed, index);
                return;
            }
            if (array is object[] objArray)
            {
                var cur = _head;
                while (cur != null)
                {
                    objArray[index++] = cur.Value;
                    cur = cur.NextNode;
                }
                return;
            }
            throw new NotSupportedException("Non-generic Array.SetValue is not supported in ILLVM.");
        }

        private void ValidateNode(LinkedListNode<T> node)
        {
            if (node == null) throw new ArgumentNullException(nameof(node));
            if (node.List != this) throw new InvalidOperationException("The LinkedList node does not belong to current LinkedList.");
        }

        private static void ValidateNewNode(LinkedListNode<T> node)
        {
            if (node == null) throw new ArgumentNullException(nameof(node));
            if (node.List != null) throw new InvalidOperationException("The LinkedList node already belongs to a LinkedList.");
        }

        public LinkedListNode<T> AddFirst(T value)
        {
            var node = new LinkedListNode<T>(value);
            AddFirst(node);
            return node;
        }

        public void AddFirst(LinkedListNode<T> node)
        {
            ValidateNewNode(node);
            node.ListWeak = new WeakReference<LinkedList<T>>(this);
            node.PrevWeak = null;
            if (_head == null)
            {
                node.NextNode = null;
                _head = node;
                _tail = node;
            }
            else
            {
                node.NextNode = _head;
                _head.PrevWeak = new WeakReference<LinkedListNode<T>>(node);
                _head = node;
            }
            _count++;
            _version++;
        }

        public LinkedListNode<T> AddLast(T value)
        {
            var node = new LinkedListNode<T>(value);
            AddLast(node);
            return node;
        }

        public void AddLast(LinkedListNode<T> node)
        {
            ValidateNewNode(node);
            node.ListWeak = new WeakReference<LinkedList<T>>(this);
            node.NextNode = null;
            if (_tail == null)
            {
                node.PrevWeak = null;
                _head = node;
                _tail = node;
            }
            else
            {
                _tail.NextNode = node;
                node.PrevWeak = new WeakReference<LinkedListNode<T>>(_tail);
                _tail = node;
            }
            _count++;
            _version++;
        }

        public LinkedListNode<T> AddAfter(LinkedListNode<T> node, T value)
        {
            ValidateNode(node);
            var newNode = new LinkedListNode<T>(value);
            AddAfter(node, newNode);
            return newNode;
        }

        public void AddAfter(LinkedListNode<T> node, LinkedListNode<T> newNode)
        {
            ValidateNode(node);
            ValidateNewNode(newNode);
            newNode.ListWeak = new WeakReference<LinkedList<T>>(this);
            var next = node.NextNode;
            newNode.NextNode = next;
            newNode.PrevWeak = new WeakReference<LinkedListNode<T>>(node);
            node.NextNode = newNode;
            if (next != null) next.PrevWeak = new WeakReference<LinkedListNode<T>>(newNode);
            else _tail = newNode;
            _count++;
            _version++;
        }

        public LinkedListNode<T> AddBefore(LinkedListNode<T> node, T value)
        {
            ValidateNode(node);
            var newNode = new LinkedListNode<T>(value);
            AddBefore(node, newNode);
            return newNode;
        }

        public void AddBefore(LinkedListNode<T> node, LinkedListNode<T> newNode)
        {
            ValidateNode(node);
            ValidateNewNode(newNode);
            newNode.ListWeak = new WeakReference<LinkedList<T>>(this);
            var prev = node.Previous;
            newNode.NextNode = node;
            node.PrevWeak = new WeakReference<LinkedListNode<T>>(newNode);
            if (prev != null)
            {
                prev.NextNode = newNode;
                newNode.PrevWeak = new WeakReference<LinkedListNode<T>>(prev);
            }
            else
            {
                newNode.PrevWeak = null;
                _head = newNode;
            }
            _count++;
            _version++;
        }

        public LinkedListNode<T> Find(T value)
        {
            var cur = _head;
            while (cur != null)
            {
                if (CompilerIntrinsics.GenericEquals(cur.Value, value)) return cur;
                cur = cur.NextNode;
            }
            return null;
        }

        public LinkedListNode<T> FindLast(T value)
        {
            var cur = _tail;
            while (cur != null)
            {
                if (CompilerIntrinsics.GenericEquals(cur.Value, value)) return cur;
                cur = cur.Previous;
            }
            return null;
        }

        public bool Remove(T value)
        {
            var node = Find(value);
            if (node == null) return false;
            Remove(node);
            return true;
        }

        public void Remove(LinkedListNode<T> node)
        {
            ValidateNode(node);
            var prev = node.Previous;
            var next = node.NextNode;
            if (prev != null) prev.NextNode = next;
            else _head = next;
            if (next != null) next.PrevWeak = prev != null ? new WeakReference<LinkedListNode<T>>(prev) : null;
            else _tail = prev;
            node.NextNode = null;
            node.PrevWeak = null;
            node.ListWeak = null;
            _count--;
            _version++;
        }

        public void RemoveFirst()
        {
            if (_head == null) throw new InvalidOperationException("LinkedList is empty.");
            Remove(_head);
        }

        public void RemoveLast()
        {
            if (_tail == null) throw new InvalidOperationException("LinkedList is empty.");
            Remove(_tail);
        }

        public bool Contains(T value) => Find(value) != null;

        public void CopyTo(T[] array, int index)
        {
            if (array == null) throw new ArgumentNullException(nameof(array));
            if ((uint)index > (uint)array.Length) throw new ArgumentOutOfRangeException(nameof(index));
            if (array.Length - index < _count) throw new ArgumentException("Destination array is not long enough.");
            var cur = _head;
            int i = index;
            while (cur != null)
            {
                array[i++] = cur.Value;
                cur = cur.NextNode;
            }
        }

        public void Clear()
        {
            var cur = _head;
            while (cur != null)
            {
                var next = cur.NextNode;
                cur.NextNode = null;
                cur.PrevWeak = null;
                cur.ListWeak = null;
                cur = next;
            }
            _head = null;
            _tail = null;
            _count = 0;
            _version++;
        }

        public Enumerator GetEnumerator() => new Enumerator(this);
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => _count == 0 ? EmptyEnumerator.Instance : new RefEnumerator(this);
        IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<T>)this).GetEnumerator();

        private sealed class EmptyEnumerator : IEnumerator<T>
        {
            public static readonly EmptyEnumerator Instance = new EmptyEnumerator();
            private EmptyEnumerator() { }
            public T Current => throw new InvalidOperationException("Enumeration has either not started or has already finished.");
            object IEnumerator.Current => Current;
            public bool MoveNext() => false;
            public void Reset() { }
            public void Dispose() { }
        }

        public struct Enumerator : IEnumerator<T>
        {
            private readonly LinkedList<T> _list;
            private LinkedListNode<T> _node;
            private readonly int _version;
            private T _current;
            private int _index;

            internal Enumerator(LinkedList<T> list)
            {
                _list = list;
                _version = list._version;
                _node = list._head;
                _current = default;
                _index = 0;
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
                if (_version != _list._version)
                    throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                if (_node == null)
                {
                    _index = _list._count + 1;
                    return false;
                }
                _index++;
                _current = _node.Value;
                _node = _node.NextNode;
                return true;
            }

            public void Reset()
            {
                if (_version != _list._version)
                    throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                _current = default;
                _node = _list._head;
                _index = 0;
            }

            public void Dispose() { }
        }

        private sealed class RefEnumerator : IEnumerator<T>
        {
            private readonly LinkedList<T> _list;
            private LinkedListNode<T> _node;
            private readonly int _version;
            private T _current;
            private int _index;

            public RefEnumerator(LinkedList<T> list)
            {
                _list = list;
                _version = list._version;
                _node = list._head;
                _current = default;
                _index = 0;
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
                if (_version != _list._version)
                    throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                if (_node == null)
                {
                    _index = _list._count + 1;
                    return false;
                }
                _index++;
                _current = _node.Value;
                _node = _node.NextNode;
                return true;
            }

            public void Reset()
            {
                if (_version != _list._version)
                    throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                _current = default;
                _node = _list._head;
                _index = 0;
            }

            public void Dispose() { }
        }
    }

    /// <summary>表示具有值和优先级的最小堆优先队列（100% 对齐 .NET 11 PriorityQueue&lt;TElement, TPriority&gt;）。</summary>
    public class PriorityQueue<TElement, TPriority>
    {
        private TElement[] _elements;
        private TPriority[] _priorities;
        private int _count;
        private int _version;
        private IComparer<TPriority> _comparer;

        public PriorityQueue() : this(0, null) { }
        public PriorityQueue(int initialCapacity) : this(initialCapacity, null) { }
        public PriorityQueue(IComparer<TPriority> comparer) : this(0, comparer) { }
        public PriorityQueue(int initialCapacity, IComparer<TPriority> comparer)
        {
            if (initialCapacity < 0) throw new ArgumentOutOfRangeException(nameof(initialCapacity));
            _comparer = comparer;
            if (initialCapacity == 0)
            {
                _elements = Array.Empty<TElement>();
                _priorities = Array.Empty<TPriority>();
            }
            else
            {
                _elements = new TElement[initialCapacity];
                _priorities = new TPriority[initialCapacity];
            }
            _count = 0;
            _version++;
        }
        public PriorityQueue(IEnumerable<(TElement Element, TPriority Priority)> items) : this(items, null) { }
        public PriorityQueue(IEnumerable<(TElement Element, TPriority Priority)> items, IComparer<TPriority> comparer)
            : this(items is ICollection<(TElement Element, TPriority Priority)> c ? c.Count : 0, comparer)
        {
            if (items == null) throw new ArgumentNullException(nameof(items));
            EnqueueRange(items);
        }

        public int Count => _count;
        public int Capacity => _elements.Length;
        public IComparer<TPriority> Comparer => _comparer ?? Comparer<TPriority>.Default;
        public UnorderedItemsCollection UnorderedItems => new UnorderedItemsCollection(this);

        private int ComparePriority(TPriority a, TPriority b)
            => _comparer != null ? _comparer.Compare(a, b) : CompilerIntrinsics.GenericCompare(a, b);

        public int EnsureCapacity(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            if (_elements.Length < capacity)
            {
                int newCap = _elements.Length == 0 ? 4 : _elements.Length * 2;
                if ((uint)newCap > Array.MaxLength) newCap = Array.MaxLength;
                if (newCap < capacity) newCap = capacity;
                if (newCap > Array.MaxLength) throw new OutOfMemoryException();
                Resize(newCap);
            }
            return _elements.Length;
        }

        public void TrimExcess()
        {
            int threshold = (int)(_elements.Length * 0.9);
            if (_count < threshold)
                Resize(_count);
        }

        public void Enqueue(TElement element, TPriority priority)
        {
            if (_count >= _elements.Length)
                EnsureCapacity(_count + 1);
            int i = _count++;
            _elements[i] = element;
            _priorities[i] = priority;
            SiftUp(i);
            _version++;
        }

        public void EnqueueRange(IEnumerable<(TElement Element, TPriority Priority)> items)
        {
            if (items == null) throw new ArgumentNullException(nameof(items));
            if (items is ICollection<(TElement Element, TPriority Priority)> c && c.Count > 0)
            {
                if (c.Count > int.MaxValue - _count) throw new OverflowException();
                EnsureCapacity(_count + c.Count);
            }
            using var e = items.GetEnumerator();
            while (e.MoveNext()) Enqueue(e.Current.Element, e.Current.Priority);
        }

        public void EnqueueRange(IEnumerable<TElement> elements, TPriority priority)
        {
            if (elements == null) throw new ArgumentNullException(nameof(elements));
            if (elements is ICollection<TElement> c && c.Count > 0)
            {
                if (c.Count > int.MaxValue - _count) throw new OverflowException();
                EnsureCapacity(_count + c.Count);
            }
            using var e = elements.GetEnumerator();
            while (e.MoveNext()) Enqueue(e.Current, priority);
        }

        public TElement Peek()
        {
            if (_count == 0) throw new InvalidOperationException("PriorityQueue is empty.");
            return _elements[0];
        }

        public bool TryPeek(out TElement element, out TPriority priority)
        {
            if (_count == 0) { element = default(TElement); priority = default(TPriority); return false; }
            element = _elements[0];
            priority = _priorities[0];
            return true;
        }

        public TElement Dequeue()
        {
            if (_count == 0) throw new InvalidOperationException("PriorityQueue is empty.");
            TElement top = _elements[0];
            _count--;
            _version++;
            if (_count > 0)
            {
                _elements[0] = _elements[_count];
                _priorities[0] = _priorities[_count];
                _elements[_count] = default(TElement);
                _priorities[_count] = default(TPriority);
                SiftDown(0);
            }
            else
            {
                _elements[0] = default(TElement);
                _priorities[0] = default(TPriority);
            }
            return top;
        }

        public bool TryDequeue(out TElement element, out TPriority priority)
        {
            if (_count == 0) { element = default(TElement); priority = default(TPriority); return false; }
            element = _elements[0];
            priority = _priorities[0];
            Dequeue();
            return true;
        }

        public TElement EnqueueDequeue(TElement element, TPriority priority)
        {
            if (_count > 0 && ComparePriority(priority, _priorities[0]) > 0)
            {
                TElement top = _elements[0];
                _elements[0] = element;
                _priorities[0] = priority;
                SiftDown(0);
                _version++;
                return top;
            }
            return element;
        }

        public TElement DequeueEnqueue(TElement element, TPriority priority)
        {
            if (_count == 0) throw new InvalidOperationException("PriorityQueue is empty.");
            TElement top = _elements[0];
            _elements[0] = element;
            _priorities[0] = priority;
            SiftDown(0);
            _version++;
            return top;
        }

        public bool Remove(TElement element, out TElement removedElement, out TPriority priority, IEqualityComparer<TElement> equalityComparer = null)
        {
            for (int i = 0; i < _count; i++)
            {
                bool eq = equalityComparer != null
                    ? equalityComparer.Equals(_elements[i], element)
                    : CompilerIntrinsics.GenericEquals(_elements[i], element);
                if (eq)
                {
                    removedElement = _elements[i];
                    priority = _priorities[i];
                    _count--;
                    _version++;
                    if (i < _count)
                    {
                        _elements[i] = _elements[_count];
                        _priorities[i] = _priorities[_count];
                        _elements[_count] = default(TElement);
                        _priorities[_count] = default(TPriority);
                        SiftUp(i);
                        SiftDown(i);
                    }
                    else
                    {
                        _elements[i] = default(TElement);
                        _priorities[i] = default(TPriority);
                    }
                    return true;
                }
            }
            removedElement = default(TElement);
            priority = default(TPriority);
            return false;
        }

        public void Clear()
        {
            for (int i = 0; i < _count; i++)
            {
                _elements[i] = default(TElement);
                _priorities[i] = default(TPriority);
            }
            _count = 0;
            _version++;
        }

        private void Resize(int newCap)
        {
            TElement[] ne = new TElement[newCap];
            TPriority[] np = new TPriority[newCap];
            for (int i = 0; i < _count; i++) { ne[i] = _elements[i]; np[i] = _priorities[i]; }
            _elements = ne;
            _priorities = np;
        }

        private void SiftUp(int i)
        {
            while (i > 0)
            {
                int parent = (i - 1) >> 1;
                if (ComparePriority(_priorities[i], _priorities[parent]) >= 0) break;
                Swap(i, parent);
                i = parent;
            }
        }

        private void SiftDown(int i)
        {
            while (true)
            {
                int left = (i << 1) + 1;
                int right = left + 1;
                int smallest = i;
                if (left < _count && ComparePriority(_priorities[left], _priorities[smallest]) < 0)
                    smallest = left;
                if (right < _count && ComparePriority(_priorities[right], _priorities[smallest]) < 0)
                    smallest = right;
                if (smallest == i) break;
                Swap(i, smallest);
                i = smallest;
            }
        }

        private void Swap(int a, int b)
        {
            TElement te = _elements[a]; _elements[a] = _elements[b]; _elements[b] = te;
            TPriority tp = _priorities[a]; _priorities[a] = _priorities[b]; _priorities[b] = tp;
        }

        public sealed class UnorderedItemsCollection : IReadOnlyCollection<(TElement Element, TPriority Priority)>, ICollection
        {
            private readonly PriorityQueue<TElement, TPriority> _pq;
            internal UnorderedItemsCollection(PriorityQueue<TElement, TPriority> pq) { _pq = pq; }
            public int Count => _pq._count;
            bool ICollection.IsSynchronized => false;
            object ICollection.SyncRoot => this;

            void ICollection.CopyTo(Array array, int index)
            {
                if (array == null) throw new ArgumentNullException(nameof(array));
                if (array.Rank != 1) throw new ArgumentException("Only single dimensional arrays are supported.", nameof(array));
                if ((uint)index > (uint)array.Length) throw new ArgumentOutOfRangeException(nameof(index));
                if (array.Length - index < _pq._count) throw new ArgumentException("Destination array is not long enough.");
                if (array is (TElement Element, TPriority Priority)[] typed)
                {
                    for (int i = 0; i < _pq._count; i++)
                        typed[index + i] = (_pq._elements[i], _pq._priorities[i]);
                    return;
                }
                if (array is object[] objArray)
                {
                    for (int i = 0; i < _pq._count; i++)
                        objArray[index + i] = (_pq._elements[i], _pq._priorities[i]);
                    return;
                }
                throw new NotSupportedException("Non-generic Array.SetValue is not supported in ILLVM.");
            }

            public Enumerator GetEnumerator() => new Enumerator(_pq);
            IEnumerator<(TElement Element, TPriority Priority)> IEnumerable<(TElement Element, TPriority Priority)>.GetEnumerator()
                => _pq._count == 0 ? EmptyEnumerator.Instance : new RefEnumerator(_pq);
            IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<(TElement Element, TPriority Priority)>)this).GetEnumerator();

            private sealed class EmptyEnumerator : IEnumerator<(TElement Element, TPriority Priority)>
            {
                public static readonly EmptyEnumerator Instance = new EmptyEnumerator();
                private EmptyEnumerator() { }
                public (TElement Element, TPriority Priority) Current => default;
                object IEnumerator.Current => throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                public bool MoveNext() => false;
                public void Reset() { }
                public void Dispose() { }
            }

            public struct Enumerator : IEnumerator<(TElement Element, TPriority Priority)>
            {
                private readonly PriorityQueue<TElement, TPriority> _pq;
                private readonly int _version;
                private int _index;
                private (TElement Element, TPriority Priority) _current;

                internal Enumerator(PriorityQueue<TElement, TPriority> pq)
                {
                    _pq = pq;
                    _version = pq._version;
                    _index = 0;
                    _current = default;
                }

                public (TElement Element, TPriority Priority) Current => _current;
                object IEnumerator.Current
                {
                    get
                    {
                        if (_index == 0 || _index == _pq._count + 1)
                            throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                        return _current;
                    }
                }

                public bool MoveNext()
                {
                    if (_version != _pq._version)
                        throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                    if ((uint)_index < (uint)_pq._count)
                    {
                        _current = (_pq._elements[_index], _pq._priorities[_index]);
                        _index++;
                        return true;
                    }
                    _index = _pq._count + 1;
                    _current = default;
                    return false;
                }

                public void Reset()
                {
                    if (_version != _pq._version)
                        throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                    _index = 0;
                    _current = default;
                }

                public void Dispose() { }
            }

            private sealed class RefEnumerator : IEnumerator<(TElement Element, TPriority Priority)>
            {
                private readonly PriorityQueue<TElement, TPriority> _pq;
                private readonly int _version;
                private int _index;
                private (TElement Element, TPriority Priority) _current;

                public RefEnumerator(PriorityQueue<TElement, TPriority> pq)
                {
                    _pq = pq;
                    _version = pq._version;
                    _index = 0;
                    _current = default;
                }

                public (TElement Element, TPriority Priority) Current => _current;
                object IEnumerator.Current
                {
                    get
                    {
                        if (_index == 0 || _index == _pq._count + 1)
                            throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                        return _current;
                    }
                }

                public bool MoveNext()
                {
                    if (_version != _pq._version)
                        throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                    if ((uint)_index < (uint)_pq._count)
                    {
                        _current = (_pq._elements[_index], _pq._priorities[_index]);
                        _index++;
                        return true;
                    }
                    _index = _pq._count + 1;
                    _current = default;
                    return false;
                }

                public void Reset()
                {
                    if (_version != _pq._version)
                        throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                    _index = 0;
                    _current = default;
                }

                public void Dispose() { }
            }
        }
    }
}
