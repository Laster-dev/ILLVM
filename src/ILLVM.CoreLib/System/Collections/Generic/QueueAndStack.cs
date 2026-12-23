using System;
using System.Runtime.CompilerServices;

namespace System.Collections.Generic
{
    /// <summary>标准 .NET 11 泛型先进先出队列（100% 对齐 System.Collections.Generic.Queue&lt;T&gt;，零 GC、全 ARC 托管）。</summary>
    public class Queue<T> : IReadOnlyCollection<T>, ICollection
    {
        private const int DefaultCapacity = 4;
        private T[] _array;
        private int _head;
        private int _tail;
        private int _size;
        private int _version;

        public Queue() { _array = Array.Empty<T>(); }

        public Queue(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            _array = capacity == 0 ? Array.Empty<T>() : new T[capacity];
        }

        public Queue(IEnumerable<T> collection)
        {
            if (collection == null) throw new ArgumentNullException(nameof(collection));
            if (collection is ICollection<T> c)
            {
                int count = c.Count;
                _array = count == 0 ? Array.Empty<T>() : new T[count];
                if (count > 0)
                {
                    c.CopyTo(_array, 0);
                    _size = count;
                    _tail = count == _array.Length ? 0 : count;
                }
            }
            else
            {
                _array = Array.Empty<T>();
                using var e = collection.GetEnumerator();
                while (e.MoveNext()) Enqueue(e.Current);
            }
        }

        public int Count => _size;
        public int Capacity => _array.Length;
        bool ICollection.IsSynchronized => false;
        object ICollection.SyncRoot => this;

        void ICollection.CopyTo(Array array, int index)
        {
            if (array == null) throw new ArgumentNullException(nameof(array));
            if (array.Rank != 1) throw new ArgumentException("Only single dimensional arrays are supported.", nameof(array));
            if ((uint)index > (uint)array.Length) throw new ArgumentOutOfRangeException(nameof(index));
            if (array.Length - index < _size) throw new ArgumentException("Destination array is not long enough.");
            if (array is T[] typed)
            {
                CopyTo(typed, index);
                return;
            }
            if (array is object[] objArray)
            {
                for (int i = 0; i < _size; i++)
                    objArray[index + i] = _array[(_head + i) % _array.Length];
                return;
            }
            throw new NotSupportedException("Non-generic Array.SetValue is not supported in ILLVM.");
        }

        public int EnsureCapacity(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            if (_array.Length < capacity)
                Grow(capacity);
            return _array.Length;
        }

        private void Grow(int capacity)
        {
            if (capacity > Array.MaxLength) throw new OutOfMemoryException();
            int newCapacity = _array.Length == 0 ? DefaultCapacity : 2 * _array.Length;
            if ((uint)newCapacity > Array.MaxLength) newCapacity = Array.MaxLength;
            if (newCapacity < capacity) newCapacity = capacity;
            SetCapacity(newCapacity);
        }

        private void SetCapacity(int newCap)
        {
            T[] next = new T[newCap];
            if (_size > 0)
            {
                if (_head < _tail)
                {
                    Array.Copy(_array, _head, next, 0, _size);
                }
                else
                {
                    Array.Copy(_array, _head, next, 0, _array.Length - _head);
                    Array.Copy(_array, 0, next, _array.Length - _head, _tail);
                }
            }
            _array = next;
            _head = 0;
            _tail = _size == newCap ? 0 : _size;
        }

        public void Enqueue(T item)
        {
            if (_size == _array.Length) Grow(_size + 1);
            _array[_tail] = item;
            _tail = (_tail + 1) % _array.Length;
            _size++;
            _version++;
        }

        public T Dequeue()
        {
            if (_size == 0) throw new InvalidOperationException("Queue is empty.");
            T val = _array[_head];
            _array[_head] = default(T);
            _head = (_head + 1) % _array.Length;
            _size--;
            _version++;
            return val;
        }

        public bool TryDequeue(out T result)
        {
            if (_size == 0) { result = default(T); return false; }
            result = Dequeue();
            return true;
        }

        public T Peek()
        {
            if (_size == 0) throw new InvalidOperationException("Queue is empty.");
            return _array[_head];
        }

        public bool TryPeek(out T result)
        {
            if (_size == 0) { result = default(T); return false; }
            result = _array[_head];
            return true;
        }

        public bool Contains(T item)
        {
            for (int i = 0; i < _size; i++)
                if (CompilerIntrinsics.GenericEquals(_array[(_head + i) % _array.Length], item)) return true;
            return false;
        }

        public void CopyTo(T[] array, int arrayIndex)
        {
            if (array == null) throw new ArgumentNullException(nameof(array));
            if ((uint)arrayIndex > (uint)array.Length) throw new ArgumentOutOfRangeException(nameof(arrayIndex));
            if (array.Length - arrayIndex < _size) throw new ArgumentException("Destination array is not long enough.");
            if (_size == 0) return;

            int numToCopy = _size;
            int firstPart = Math.Min(_array.Length - _head, numToCopy);
            Array.Copy(_array, _head, array, arrayIndex, firstPart);
            numToCopy -= firstPart;
            if (numToCopy > 0)
                Array.Copy(_array, 0, array, arrayIndex + firstPart, numToCopy);
        }

        public T[] ToArray()
        {
            if (_size == 0) return Array.Empty<T>();
            T[] res = new T[_size];
            CopyTo(res, 0);
            return res;
        }

        public void TrimExcess()
        {
            int threshold = (int)(_array.Length * 0.9);
            if (_size < threshold)
                SetCapacity(_size);
        }

        public void TrimExcess(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            if (capacity < _size) throw new ArgumentOutOfRangeException(nameof(capacity));
            if (capacity < _array.Length)
                SetCapacity(capacity);
        }

        public void Clear()
        {
            if (_size != 0)
            {
                if (_head < _tail)
                {
                    Array.Clear(_array, _head, _size);
                }
                else
                {
                    Array.Clear(_array, _head, _array.Length - _head);
                    Array.Clear(_array, 0, _tail);
                }
                _size = 0;
            }
            _head = 0;
            _tail = 0;
            _version++;
        }

        public Enumerator GetEnumerator() => new Enumerator(this);
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => _size == 0 ? EmptyEnumerator.Instance : new RefEnumerator(this);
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
            private readonly Queue<T> _q;
            private readonly int _version;
            private int _index;
            private T _currentElement;

            internal Enumerator(Queue<T> q)
            {
                _q = q;
                _version = q._version;
                _index = -1;
                _currentElement = default;
            }

            public bool MoveNext()
            {
                if (_version != _q._version) throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                if (_index == -2) return false;
                _index++;
                if (_index == _q._size)
                {
                    _index = -2;
                    _currentElement = default;
                    return false;
                }
                _currentElement = _q._array[(_q._head + _index) % _q._array.Length];
                return true;
            }

            public T Current => _currentElement;

            object IEnumerator.Current
            {
                get
                {
                    if (_index < 0) throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                    return _currentElement;
                }
            }

            public void Reset()
            {
                if (_version != _q._version) throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                _index = -1;
                _currentElement = default;
            }

            public void Dispose()
            {
                _index = -2;
                _currentElement = default;
            }
        }

        private sealed class RefEnumerator : IEnumerator<T>
        {
            private readonly Queue<T> _q;
            private readonly int _version;
            private int _index;
            private T _currentElement;

            public RefEnumerator(Queue<T> q)
            {
                _q = q;
                _version = q._version;
                _index = -1;
                _currentElement = default;
            }

            public bool MoveNext()
            {
                if (_version != _q._version) throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                if (_index == -2) return false;
                _index++;
                if (_index == _q._size)
                {
                    _index = -2;
                    _currentElement = default;
                    return false;
                }
                _currentElement = _q._array[(_q._head + _index) % _q._array.Length];
                return true;
            }

            public T Current => _currentElement;

            object IEnumerator.Current
            {
                get
                {
                    if (_index < 0) throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                    return _currentElement;
                }
            }

            public void Reset()
            {
                if (_version != _q._version) throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                _index = -1;
                _currentElement = default;
            }

            public void Dispose()
            {
                _index = -2;
                _currentElement = default;
            }
        }
    }

    /// <summary>标准 .NET 11 泛型后进先出栈（100% 对齐 System.Collections.Generic.Stack&lt;T&gt;，零 GC、全 ARC 托管）。</summary>
    public class Stack<T> : IReadOnlyCollection<T>, ICollection
    {
        private const int DefaultCapacity = 4;
        private T[] _array;
        private int _size;
        private int _version;

        public Stack() { _array = Array.Empty<T>(); }

        public Stack(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            _array = capacity == 0 ? Array.Empty<T>() : new T[capacity];
        }

        public Stack(IEnumerable<T> collection)
        {
            if (collection == null) throw new ArgumentNullException(nameof(collection));
            if (collection is ICollection<T> c)
            {
                int count = c.Count;
                _array = count == 0 ? Array.Empty<T>() : new T[count];
                if (count > 0)
                {
                    c.CopyTo(_array, 0);
                    _size = count;
                }
            }
            else
            {
                _array = Array.Empty<T>();
                using var e = collection.GetEnumerator();
                while (e.MoveNext()) Push(e.Current);
            }
        }

        public int Count => _size;
        public int Capacity => _array.Length;
        bool ICollection.IsSynchronized => false;
        object ICollection.SyncRoot => this;

        void ICollection.CopyTo(Array array, int index)
        {
            if (array == null) throw new ArgumentNullException(nameof(array));
            if (array.Rank != 1) throw new ArgumentException("Only single dimensional arrays are supported.", nameof(array));
            if ((uint)index > (uint)array.Length) throw new ArgumentOutOfRangeException(nameof(index));
            if (array.Length - index < _size) throw new ArgumentException("Destination array is not long enough.");
            if (array is T[] typed)
            {
                CopyTo(typed, index);
                return;
            }
            if (array is object[] objArray)
            {
                for (int i = 0; i < _size; i++)
                    objArray[index + i] = _array[_size - 1 - i];
                return;
            }
            throw new NotSupportedException("Non-generic Array.SetValue is not supported in ILLVM.");
        }

        public int EnsureCapacity(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            if (_array.Length < capacity)
                Grow(capacity);
            return _array.Length;
        }

        private void Grow(int capacity)
        {
            if (capacity > Array.MaxLength) throw new OutOfMemoryException();
            int newCapacity = _array.Length == 0 ? DefaultCapacity : 2 * _array.Length;
            if ((uint)newCapacity > Array.MaxLength) newCapacity = Array.MaxLength;
            if (newCapacity < capacity) newCapacity = capacity;
            T[] next = new T[newCapacity];
            if (_size > 0) Array.Copy(_array, next, _size);
            _array = next;
        }

        public void Push(T item)
        {
            if (_size == _array.Length) Grow(_size + 1);
            _array[_size++] = item;
            _version++;
        }

        public T Pop()
        {
            if (_size == 0) throw new InvalidOperationException("Stack is empty.");
            T val = _array[--_size];
            _array[_size] = default(T);
            _version++;
            return val;
        }

        public bool TryPop(out T result)
        {
            if (_size == 0) { result = default(T); return false; }
            result = Pop();
            return true;
        }

        public T Peek()
        {
            if (_size == 0) throw new InvalidOperationException("Stack is empty.");
            return _array[_size - 1];
        }

        public bool TryPeek(out T result)
        {
            if (_size == 0) { result = default(T); return false; }
            result = _array[_size - 1];
            return true;
        }

        public bool Contains(T item)
        {
            for (int i = _size - 1; i >= 0; i--)
                if (CompilerIntrinsics.GenericEquals(_array[i], item)) return true;
            return false;
        }

        public void CopyTo(T[] array, int arrayIndex)
        {
            if (array == null) throw new ArgumentNullException(nameof(array));
            if ((uint)arrayIndex > (uint)array.Length) throw new ArgumentOutOfRangeException(nameof(arrayIndex));
            if (array.Length - arrayIndex < _size) throw new ArgumentException("Destination array is not long enough.");
            for (int i = 0; i < _size; i++)
                array[arrayIndex + i] = _array[_size - 1 - i];
        }

        public T[] ToArray()
        {
            if (_size == 0) return Array.Empty<T>();
            T[] res = new T[_size];
            CopyTo(res, 0);
            return res;
        }

        public void TrimExcess()
        {
            int threshold = (int)(_array.Length * 0.9);
            if (_size < threshold)
                Array.Resize(ref _array, _size);
        }

        public void TrimExcess(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            if (capacity < _size) throw new ArgumentOutOfRangeException(nameof(capacity));
            if (capacity < _array.Length)
                Array.Resize(ref _array, capacity);
        }

        public void Clear()
        {
            if (_size > 0)
            {
                Array.Clear(_array, 0, _size);
                _size = 0;
            }
            _version++;
        }

        public Enumerator GetEnumerator() => new Enumerator(this);
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => _size == 0 ? EmptyEnumerator.Instance : new RefEnumerator(this);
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
            private readonly Stack<T> _s;
            private readonly int _version;
            private int _index;
            private T _currentElement;

            internal Enumerator(Stack<T> s)
            {
                _s = s;
                _version = s._version;
                _index = -2;
                _currentElement = default;
            }

            public bool MoveNext()
            {
                if (_version != _s._version) throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                bool retval;
                if (_index == -2)
                {
                    _index = _s._size - 1;
                    retval = _index >= 0;
                    _currentElement = retval ? _s._array[_index] : default;
                    return retval;
                }
                if (_index == -1) return false;
                retval = --_index >= 0;
                _currentElement = retval ? _s._array[_index] : default;
                return retval;
            }

            public T Current => _currentElement;

            object IEnumerator.Current
            {
                get
                {
                    if (_index < 0) throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                    return _currentElement;
                }
            }

            public void Reset()
            {
                if (_version != _s._version) throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                _index = -2;
                _currentElement = default;
            }

            public void Dispose()
            {
                _index = -1;
                _currentElement = default;
            }
        }

        private sealed class RefEnumerator : IEnumerator<T>
        {
            private readonly Stack<T> _s;
            private readonly int _version;
            private int _index;
            private T _currentElement;

            public RefEnumerator(Stack<T> s)
            {
                _s = s;
                _version = s._version;
                _index = -2;
                _currentElement = default;
            }

            public bool MoveNext()
            {
                if (_version != _s._version) throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                bool retval;
                if (_index == -2)
                {
                    _index = _s._size - 1;
                    retval = _index >= 0;
                    _currentElement = retval ? _s._array[_index] : default;
                    return retval;
                }
                if (_index == -1) return false;
                retval = --_index >= 0;
                _currentElement = retval ? _s._array[_index] : default;
                return retval;
            }

            public T Current => _currentElement;

            object IEnumerator.Current
            {
                get
                {
                    if (_index < 0) throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                    return _currentElement;
                }
            }

            public void Reset()
            {
                if (_version != _s._version) throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                _index = -2;
                _currentElement = default;
            }

            public void Dispose()
            {
                _index = -1;
                _currentElement = default;
            }
        }
    }
}
