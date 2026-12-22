using System;
using System.Runtime.CompilerServices;

namespace System.Collections.Generic
{
    /// <summary>标准 .NET 11 泛型先进先出队列（100% 对齐 System.Collections.Generic.Queue&lt;T&gt;，零 GC、全 ARC 托管）。</summary>
    public class Queue<T> : IReadOnlyCollection<T>
    {
        private T[] _array;
        private int _head;
        private int _tail;
        private int _size;

        public Queue() { _array = new T[4]; }
        public Queue(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException("capacity");
            _array = new T[capacity < 4 ? 4 : capacity];
        }
        public Queue(IEnumerable<T> collection)
        {
            if (collection == null) throw new ArgumentNullException("collection");
            _array = new T[4];
            using var e = collection.GetEnumerator();
            while (e.MoveNext()) Enqueue(e.Current);
        }

        public int Count => _size;
        public int Capacity => _array.Length;

        public int EnsureCapacity(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException("capacity");
            if (_array.Length < capacity)
            {
                int newCap = _array.Length * 2;
                if (newCap < capacity) newCap = capacity;
                SetCapacity(newCap);
            }
            return _array.Length;
        }

        private void SetCapacity(int newCap)
        {
            T[] next = new T[newCap];
            for (int i = 0; i < _size; i++)
                next[i] = _array[(_head + i) % _array.Length];
            _array = next;
            _head = 0;
            _tail = _size == newCap ? 0 : _size;
        }

        public void Enqueue(T item)
        {
            if (_size == _array.Length) SetCapacity(_array.Length * 2);
            _array[_tail] = item;
            _tail = (_tail + 1) % _array.Length;
            _size++;
        }

        public T Dequeue()
        {
            if (_size == 0) throw new InvalidOperationException("Queue is empty.");
            T val = _array[_head];
            _array[_head] = default(T);
            _head = (_head + 1) % _array.Length;
            _size--;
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
            if (array == null) throw new ArgumentNullException("array");
            for (int i = 0; i < _size; i++)
                array[arrayIndex + i] = _array[(_head + i) % _array.Length];
        }

        public T[] ToArray()
        {
            T[] res = new T[_size];
            CopyTo(res, 0);
            return res;
        }

        public void TrimExcess() => TrimExcess(_size);
        public void TrimExcess(int capacity)
        {
            if (capacity < _size) capacity = _size;
            if (capacity < 4) capacity = 4;
            if (capacity < _array.Length) SetCapacity(capacity);
        }

        public void Clear()
        {
            for (int i = 0; i < _array.Length; i++) _array[i] = default(T);
            _head = 0;
            _tail = 0;
            _size = 0;
        }

        public Enumerator GetEnumerator() => new Enumerator(this);
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => new RefEnumerator(this);

        public struct Enumerator
        {
            private readonly Queue<T> _q;
            private int _index;
            internal Enumerator(Queue<T> q) { _q = q; _index = -1; }
            public bool MoveNext() { _index++; return _index < _q._size; }
            public T Current => _q._array[(_q._head + _index) % _q._array.Length];
        }

        private sealed class RefEnumerator : IEnumerator<T>
        {
            private readonly Queue<T> _q;
            private int _index;
            public RefEnumerator(Queue<T> q) { _q = q; _index = -1; }
            public bool MoveNext() { _index++; return _index < _q._size; }
            public T Current => _q._array[(_q._head + _index) % _q._array.Length];
            public void Reset() => _index = -1;
            public void Dispose() { }
        }
    }

    /// <summary>标准 .NET 11 泛型后进先出栈（100% 对齐 System.Collections.Generic.Stack&lt;T&gt;，零 GC、全 ARC 托管）。</summary>
    public class Stack<T> : IReadOnlyCollection<T>
    {
        private T[] _array;
        private int _size;

        public Stack() { _array = new T[4]; }
        public Stack(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException("capacity");
            _array = new T[capacity < 4 ? 4 : capacity];
        }
        public Stack(IEnumerable<T> collection)
        {
            if (collection == null) throw new ArgumentNullException("collection");
            _array = new T[4];
            using var e = collection.GetEnumerator();
            while (e.MoveNext()) Push(e.Current);
        }

        public int Count => _size;
        public int Capacity => _array.Length;

        public int EnsureCapacity(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException("capacity");
            if (_array.Length < capacity)
            {
                int newCap = _array.Length * 2;
                if (newCap < capacity) newCap = capacity;
                SetCapacity(newCap);
            }
            return _array.Length;
        }

        private void SetCapacity(int newCap)
        {
            T[] next = new T[newCap];
            for (int i = 0; i < _size; i++) next[i] = _array[i];
            _array = next;
        }

        public void Push(T item)
        {
            if (_size == _array.Length) SetCapacity(_array.Length * 2);
            _array[_size++] = item;
        }

        public T Pop()
        {
            if (_size == 0) throw new InvalidOperationException("Stack is empty.");
            T val = _array[--_size];
            _array[_size] = default(T);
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
            if (array == null) throw new ArgumentNullException("array");
            for (int i = 0; i < _size; i++)
                array[arrayIndex + i] = _array[_size - 1 - i];
        }

        public T[] ToArray()
        {
            T[] res = new T[_size];
            CopyTo(res, 0);
            return res;
        }

        public void TrimExcess() => TrimExcess(_size);
        public void TrimExcess(int capacity)
        {
            if (capacity < _size) capacity = _size;
            if (capacity < 4) capacity = 4;
            if (capacity < _array.Length) SetCapacity(capacity);
        }

        public void Clear()
        {
            for (int i = 0; i < _size; i++) _array[i] = default(T);
            _size = 0;
        }

        public Enumerator GetEnumerator() => new Enumerator(this);
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => new RefEnumerator(this);

        public struct Enumerator
        {
            private readonly Stack<T> _s;
            private int _index;
            internal Enumerator(Stack<T> s) { _s = s; _index = s._size; }
            public bool MoveNext() { _index--; return _index >= 0; }
            public T Current => _s._array[_index];
        }

        private sealed class RefEnumerator : IEnumerator<T>
        {
            private readonly Stack<T> _s;
            private int _index;
            public RefEnumerator(Stack<T> s) { _s = s; _index = s._size; }
            public bool MoveNext() { _index--; return _index >= 0; }
            public T Current => _s._array[_index];
            public void Reset() => _index = _s._size;
            public void Dispose() { }
        }
    }
}
