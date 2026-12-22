using System.Collections.Generic;

namespace System.Collections.Immutable
{
    public sealed class ImmutableStack<T> : IImmutableStack<T>
    {
        private static readonly ImmutableStack<T> s_empty = new ImmutableStack<T>();
        private readonly T _head;
        private readonly ImmutableStack<T> _tail;

        private ImmutableStack() { _tail = null; }
        private ImmutableStack(T head, ImmutableStack<T> tail) { _head = head; _tail = tail; }

        public static ImmutableStack<T> Empty => s_empty;
        public bool IsEmpty => _tail == null;

        public ImmutableStack<T> Clear() => s_empty;

        public T Peek()
        {
            if (IsEmpty) throw new InvalidOperationException("Stack is empty.");
            return _head;
        }

        public ref readonly T PeekRef()
        {
            if (IsEmpty) throw new InvalidOperationException("Stack is empty.");
            return ref _head;
        }

        public ImmutableStack<T> Push(T value) => new ImmutableStack<T>(value, this);

        public ImmutableStack<T> Pop()
        {
            if (IsEmpty) throw new InvalidOperationException("Stack is empty.");
            return _tail;
        }

        public ImmutableStack<T> Pop(out T value)
        {
            if (IsEmpty) throw new InvalidOperationException("Stack is empty.");
            value = _head;
            return _tail;
        }

        public Enumerator GetEnumerator() => new Enumerator(this);
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => new EnumObj(this);

        IImmutableStack<T> IImmutableStack<T>.Clear() => Clear();
        IImmutableStack<T> IImmutableStack<T>.Pop() => Pop();
        IImmutableStack<T> IImmutableStack<T>.Push(T value) => Push(value);

        public struct Enumerator
        {
            private readonly ImmutableStack<T> _originalStack;
            private ImmutableStack<T> _remainingStack;

            internal Enumerator(ImmutableStack<T> stack)
            {
                _originalStack = stack;
                _remainingStack = null;
            }

            public T Current
            {
                get
                {
                    if (_remainingStack == null || _remainingStack.IsEmpty)
                        throw new InvalidOperationException();
                    return _remainingStack._head;
                }
            }

            public bool MoveNext()
            {
                if (_remainingStack == null)
                    _remainingStack = _originalStack;
                else if (!_remainingStack.IsEmpty)
                    _remainingStack = _remainingStack._tail;
                return !_remainingStack.IsEmpty;
            }
        }

        private sealed class EnumObj : IEnumerator<T>
        {
            private readonly ImmutableStack<T> _original;
            private ImmutableStack<T> _remaining;
            public EnumObj(ImmutableStack<T> stack) { _original = stack; _remaining = null; }
            public T Current => _remaining.Peek();
            public bool MoveNext()
            {
                if (_remaining == null) _remaining = _original;
                else if (!_remaining.IsEmpty) _remaining = _remaining._tail;
                return !_remaining.IsEmpty;
            }
            public void Reset() => _remaining = null;
            public void Dispose() { }
        }
    }

    public static class ImmutableStack
    {
        public static ImmutableStack<T> Create<T>() => ImmutableStack<T>.Empty;
        public static ImmutableStack<T> Create<T>(T item) => ImmutableStack<T>.Empty.Push(item);

        public static ImmutableStack<T> Create<T>(params T[] items)
        {
            if (items == null) throw new ArgumentNullException("items");
            ImmutableStack<T> stack = ImmutableStack<T>.Empty;
            for (int i = 0; i < items.Length; i++) stack = stack.Push(items[i]);
            return stack;
        }

        public static ImmutableStack<T> Create<T>(ReadOnlySpan<T> items)
        {
            ImmutableStack<T> stack = ImmutableStack<T>.Empty;
            for (int i = 0; i < items.Length; i++) stack = stack.Push(items[i]);
            return stack;
        }

        public static ImmutableStack<T> CreateRange<T>(IEnumerable<T> items)
        {
            if (items == null) throw new ArgumentNullException("items");
            ImmutableStack<T> stack = ImmutableStack<T>.Empty;
            using var e = items.GetEnumerator();
            while (e.MoveNext()) stack = stack.Push(e.Current);
            return stack;
        }

        public static IImmutableStack<T> Pop<T>(this IImmutableStack<T> stack, out T value)
        {
            if (stack == null) throw new ArgumentNullException("stack");
            value = stack.Peek();
            return stack.Pop();
        }
    }

    public sealed class ImmutableQueue<T> : IImmutableQueue<T>
    {
        private static readonly ImmutableQueue<T> s_empty = new ImmutableQueue<T>(ImmutableStack<T>.Empty, ImmutableStack<T>.Empty);
        private readonly ImmutableStack<T> _forwards;
        private readonly ImmutableStack<T> _backwards;
        private ImmutableStack<T> _backwardsReversed;

        private ImmutableQueue(ImmutableStack<T> forwards, ImmutableStack<T> backwards)
        {
            _forwards = forwards;
            _backwards = backwards;
        }

        public static ImmutableQueue<T> Empty => s_empty;
        public bool IsEmpty => _forwards.IsEmpty && _backwards.IsEmpty;

        public ImmutableQueue<T> Clear() => s_empty;

        private ImmutableStack<T> BackwardsReversed
        {
            get
            {
                if (_backwardsReversed == null)
                {
                    ImmutableStack<T> r = ImmutableStack<T>.Empty;
                    ImmutableStack<T> cur = _backwards;
                    while (!cur.IsEmpty)
                    {
                        cur = cur.Pop(out T item);
                        r = r.Push(item);
                    }
                    _backwardsReversed = r;
                }
                return _backwardsReversed;
            }
        }

        public T Peek()
        {
            if (IsEmpty) throw new InvalidOperationException("Queue is empty.");
            return _forwards.Peek();
        }

        public ref readonly T PeekRef()
        {
            if (IsEmpty) throw new InvalidOperationException("Queue is empty.");
            return ref _forwards.PeekRef();
        }

        public ImmutableQueue<T> Enqueue(T value)
        {
            if (IsEmpty) return new ImmutableQueue<T>(ImmutableStack<T>.Empty.Push(value), ImmutableStack<T>.Empty);
            return new ImmutableQueue<T>(_forwards, _backwards.Push(value));
        }

        public ImmutableQueue<T> Dequeue()
        {
            if (IsEmpty) throw new InvalidOperationException("Queue is empty.");
            ImmutableStack<T> f = _forwards.Pop();
            if (!f.IsEmpty) return new ImmutableQueue<T>(f, _backwards);
            if (_backwards.IsEmpty) return s_empty;
            return new ImmutableQueue<T>(BackwardsReversed, ImmutableStack<T>.Empty);
        }

        public ImmutableQueue<T> Dequeue(out T value)
        {
            value = Peek();
            return Dequeue();
        }

        public Enumerator GetEnumerator() => new Enumerator(this);
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => new EnumObj(this);

        IImmutableQueue<T> IImmutableQueue<T>.Clear() => Clear();
        IImmutableQueue<T> IImmutableQueue<T>.Dequeue() => Dequeue();
        IImmutableQueue<T> IImmutableQueue<T>.Enqueue(T value) => Enqueue(value);

        public struct Enumerator
        {
            private readonly ImmutableQueue<T> _originalQueue;
            private ImmutableStack<T> _remainingForwardsStack;
            private ImmutableStack<T> _remainingBackwardsStack;

            internal Enumerator(ImmutableQueue<T> queue)
            {
                _originalQueue = queue;
                _remainingForwardsStack = null;
                _remainingBackwardsStack = null;
            }

            public T Current
            {
                get
                {
                    if (_remainingForwardsStack == null) throw new InvalidOperationException();
                    if (!_remainingForwardsStack.IsEmpty) return _remainingForwardsStack.Peek();
                    if (!_remainingBackwardsStack.IsEmpty) return _remainingBackwardsStack.Peek();
                    throw new InvalidOperationException();
                }
            }

            public bool MoveNext()
            {
                if (_remainingForwardsStack == null)
                {
                    _remainingForwardsStack = _originalQueue._forwards;
                    _remainingBackwardsStack = _originalQueue.BackwardsReversed;
                }
                else if (!_remainingForwardsStack.IsEmpty)
                {
                    _remainingForwardsStack = _remainingForwardsStack.Pop();
                }
                else if (!_remainingBackwardsStack.IsEmpty)
                {
                    _remainingBackwardsStack = _remainingBackwardsStack.Pop();
                }
                return !_remainingForwardsStack.IsEmpty || !_remainingBackwardsStack.IsEmpty;
            }
        }

        private sealed class EnumObj : IEnumerator<T>
        {
            private readonly ImmutableQueue<T> _q;
            private ImmutableStack<T> _f;
            private ImmutableStack<T> _b;
            public EnumObj(ImmutableQueue<T> q) { _q = q; }
            public T Current
            {
                get
                {
                    if (_f != null && !_f.IsEmpty) return _f.Peek();
                    return _b.Peek();
                }
            }
            public bool MoveNext()
            {
                if (_f == null) { _f = _q._forwards; _b = _q.BackwardsReversed; }
                else if (!_f.IsEmpty) _f = _f.Pop();
                else if (!_b.IsEmpty) _b = _b.Pop();
                return !_f.IsEmpty || !_b.IsEmpty;
            }
            public void Reset() { _f = null; _b = null; }
            public void Dispose() { }
        }
    }

    public static class ImmutableQueue
    {
        public static ImmutableQueue<T> Create<T>() => ImmutableQueue<T>.Empty;
        public static ImmutableQueue<T> Create<T>(T item) => ImmutableQueue<T>.Empty.Enqueue(item);

        public static ImmutableQueue<T> Create<T>(params T[] items)
        {
            if (items == null) throw new ArgumentNullException("items");
            ImmutableQueue<T> q = ImmutableQueue<T>.Empty;
            for (int i = 0; i < items.Length; i++) q = q.Enqueue(items[i]);
            return q;
        }

        public static ImmutableQueue<T> Create<T>(ReadOnlySpan<T> items)
        {
            ImmutableQueue<T> q = ImmutableQueue<T>.Empty;
            for (int i = 0; i < items.Length; i++) q = q.Enqueue(items[i]);
            return q;
        }

        public static ImmutableQueue<T> CreateRange<T>(IEnumerable<T> items)
        {
            if (items == null) throw new ArgumentNullException("items");
            ImmutableQueue<T> q = ImmutableQueue<T>.Empty;
            using var e = items.GetEnumerator();
            while (e.MoveNext()) q = q.Enqueue(e.Current);
            return q;
        }

        public static IImmutableQueue<T> Dequeue<T>(this IImmutableQueue<T> queue, out T value)
        {
            if (queue == null) throw new ArgumentNullException("queue");
            value = queue.Peek();
            return queue.Dequeue();
        }
    }
}
