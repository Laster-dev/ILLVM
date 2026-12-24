using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;

namespace System.Collections.Concurrent
{
    internal sealed class ArraySnapshotEnumerator<T> : IEnumerator<T>
    {
        private readonly T[] _items;
        private readonly bool _throwOnReset;
        private readonly bool _throwOnInvalidCurrent;
        private int _index;
        private bool _disposed;

        public ArraySnapshotEnumerator(T[] items)
        {
            _items = items;
            _index = -1;
        }

        internal ArraySnapshotEnumerator(T[] items, bool throwOnReset, bool throwOnInvalidCurrent)
        {
            _items = items;
            _throwOnReset = throwOnReset;
            _throwOnInvalidCurrent = throwOnInvalidCurrent;
            _index = -1;
        }

        public T Current
        {
            get
            {
                if (_throwOnInvalidCurrent && (_index < 0 || _index >= _items.Length))
                    throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                return _items[_index];
            }
        }

        object IEnumerator.Current => Current;

        public bool MoveNext()
        {
            if (_disposed) return false;
            _index++;
            return _index < _items.Length;
        }

        public void Reset()
        {
            if (_throwOnReset)
                throw new NotSupportedException("The enumerator does not support Reset.");
            _index = -1;
        }

        public void Dispose()
        {
            _disposed = true;
        }
    }

    internal sealed class SnapshotReadOnlyCollection<T> : ICollection<T>
    {
        private readonly T[] _items;

        public SnapshotReadOnlyCollection(T[] items)
        {
            _items = items ?? Array.Empty<T>();
        }

        public int Count => _items.Length;
        public bool IsReadOnly => true;

        public void Add(T item) => throw new NotSupportedException("Collection is read-only.");
        public void Clear() => throw new NotSupportedException("Collection is read-only.");
        public bool Remove(T item) => throw new NotSupportedException("Collection is read-only.");

        public bool Contains(T item)
        {
            for (int i = 0; i < _items.Length; i++)
            {
                if (CompilerIntrinsics.GenericEquals(_items[i], item)) return true;
            }
            return false;
        }

        public void CopyTo(T[] array, int arrayIndex)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (arrayIndex < 0) throw new ArgumentOutOfRangeException("arrayIndex");
            if (arrayIndex + _items.Length > array.Length)
                throw new ArgumentException("Destination array is not long enough.", "arrayIndex");
            for (int i = 0; i < _items.Length; i++) array[arrayIndex + i] = _items[i];
        }

        public IEnumerator<T> GetEnumerator() => new ArraySnapshotEnumerator<T>(_items, throwOnReset: false, throwOnInvalidCurrent: false);
    }

    /// <summary>
    /// 为线程安全的生产者/消费者集合定义方法（100% 对齐 System.Collections.Concurrent.IProducerConsumerCollection&lt;T&gt;）。
    /// </summary>
    public interface IProducerConsumerCollection<T> : IEnumerable<T>, ICollection
    {
        void CopyTo(T[] array, int index);
        bool TryAdd(T item);
        bool TryTake(out T item);
        T[] ToArray();
    }

    /// <summary>
    /// 线程安全的先进先出 (FIFO) 集合（100% 对齐 System.Collections.Concurrent.ConcurrentQueue&lt;T&gt;，零 GC、全 ARC 托管）。
    /// </summary>
    public class ConcurrentQueue<T> : IProducerConsumerCollection<T>, IEnumerable<T>, IReadOnlyCollection<T>
    {
        private readonly Lock _lock = new Lock();
        private T[] _items;
        private int _head;
        private int _tail;
        private int _count;

        public ConcurrentQueue()
        {
            _items = new T[8];
        }

        public ConcurrentQueue(IEnumerable<T> collection) : this()
        {
            if (collection == null) throw new ArgumentNullException("collection");
            using var e = collection.GetEnumerator();
            while (e.MoveNext()) Enqueue(e.Current);
        }

        public int Count
        {
            get
            {
                _lock.Enter();
                try { return _count; }
                finally { _lock.Exit(); }
            }
        }

        public bool IsEmpty => Count == 0;

        public void Enqueue(T item)
        {
            _lock.Enter();
            try
            {
                if (_count == _items.Length) Grow();
                _items[_tail] = item;
                _tail = (_tail + 1) % _items.Length;
                _count++;
            }
            finally { _lock.Exit(); }
        }

        public bool TryDequeue(out T result)
        {
            _lock.Enter();
            try
            {
                if (_count == 0)
                {
                    result = default(T);
                    return false;
                }
                result = _items[_head];
                _items[_head] = default(T);
                _head = (_head + 1) % _items.Length;
                _count--;
                return true;
            }
            finally { _lock.Exit(); }
        }

        public bool TryPeek(out T result)
        {
            _lock.Enter();
            try
            {
                if (_count == 0)
                {
                    result = default(T);
                    return false;
                }
                result = _items[_head];
                return true;
            }
            finally { _lock.Exit(); }
        }

        public void Clear()
        {
            _lock.Enter();
            try
            {
                for (int i = 0; i < _count; i++)
                {
                    _items[(_head + i) % _items.Length] = default(T);
                }
                _head = 0;
                _tail = 0;
                _count = 0;
            }
            finally { _lock.Exit(); }
        }

        public T[] ToArray()
        {
            _lock.Enter();
            try
            {
                T[] result = new T[_count];
                for (int i = 0; i < _count; i++)
                {
                    result[i] = _items[(_head + i) % _items.Length];
                }
                return result;
            }
            finally { _lock.Exit(); }
        }

        public void CopyTo(T[] array, int index)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (index < 0) throw new ArgumentOutOfRangeException("index");
            T[] snapshot = ToArray();
            if (index + snapshot.Length > array.Length)
                throw new ArgumentException("Destination array is not long enough.");
            for (int i = 0; i < snapshot.Length; i++) array[index + i] = snapshot[i];
        }

        public IEnumerator<T> GetEnumerator() => new ArraySnapshotEnumerator<T>(ToArray(), throwOnReset: true, throwOnInvalidCurrent: false);

        bool IProducerConsumerCollection<T>.TryAdd(T item)
        {
            Enqueue(item);
            return true;
        }

        bool IProducerConsumerCollection<T>.TryTake(out T item) => TryDequeue(out item);

        bool ICollection.IsSynchronized => false;

        object ICollection.SyncRoot => throw new NotSupportedException("The SyncRoot property may not be used for the synchronization of concurrent collections.");

        void ICollection.CopyTo(Array array, int index)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (array.Rank != 1) throw new ArgumentException("Only single dimensional arrays are supported.", "array");
            if (array is T[] typed)
            {
                CopyTo(typed, index);
                return;
            }
            if (array is object[] objects)
            {
                T[] snapshot = ToArray();
                if (index < 0) throw new ArgumentOutOfRangeException("index");
                if (index + snapshot.Length > objects.Length)
                    throw new ArgumentException("Destination array is not long enough.");
                for (int i = 0; i < snapshot.Length; i++) objects[index + i] = snapshot[i];
                return;
            }
            throw new InvalidCastException("Incompatible array type.");
        }

        private void Grow()
        {
            int newCap = _items.Length < 4 ? 8 : _items.Length * 2;
            T[] next = new T[newCap];
            for (int i = 0; i < _count; i++)
            {
                next[i] = _items[(_head + i) % _items.Length];
            }
            _items = next;
            _head = 0;
            _tail = _count;
        }
    }

    /// <summary>
    /// 线程安全的后进先出 (LIFO) 集合（100% 对齐 System.Collections.Concurrent.ConcurrentStack&lt;T&gt;，零 GC、全 ARC 托管）。
    /// </summary>
    public class ConcurrentStack<T> : IProducerConsumerCollection<T>, IEnumerable<T>, IReadOnlyCollection<T>
    {
        private readonly Lock _lock = new Lock();
        private T[] _items;
        private int _count;

        public ConcurrentStack()
        {
            _items = new T[8];
        }

        public ConcurrentStack(IEnumerable<T> collection) : this()
        {
            if (collection == null) throw new ArgumentNullException("collection");
            using var e = collection.GetEnumerator();
            while (e.MoveNext()) Push(e.Current);
        }

        public int Count
        {
            get
            {
                _lock.Enter();
                try { return _count; }
                finally { _lock.Exit(); }
            }
        }

        public bool IsEmpty => Count == 0;

        public void Push(T item)
        {
            _lock.Enter();
            try
            {
                EnsureCapacity(_count + 1);
                _items[_count++] = item;
            }
            finally { _lock.Exit(); }
        }

        public void PushRange(T[] items)
        {
            if (items == null) throw new ArgumentNullException("items");
            PushRange(items, 0, items.Length);
        }

        public void PushRange(T[] items, int startIndex, int count)
        {
            if (items == null) throw new ArgumentNullException("items");
            if (startIndex < 0 || startIndex > items.Length) throw new ArgumentOutOfRangeException("startIndex");
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            if (startIndex + count > items.Length) throw new ArgumentException("Start index and count are out of bounds.");
            if (count == 0) return;

            _lock.Enter();
            try
            {
                EnsureCapacity(_count + count);
                for (int i = 0; i < count; i++)
                {
                    _items[_count++] = items[startIndex + i];
                }
            }
            finally { _lock.Exit(); }
        }

        public bool TryPop(out T result)
        {
            _lock.Enter();
            try
            {
                if (_count == 0)
                {
                    result = default(T);
                    return false;
                }
                _count--;
                result = _items[_count];
                _items[_count] = default(T);
                return true;
            }
            finally { _lock.Exit(); }
        }

        public int TryPopRange(T[] items)
        {
            if (items == null) throw new ArgumentNullException("items");
            return TryPopRange(items, 0, items.Length);
        }

        public int TryPopRange(T[] items, int startIndex, int count)
        {
            if (items == null) throw new ArgumentNullException("items");
            if (startIndex < 0 || startIndex > items.Length) throw new ArgumentOutOfRangeException("startIndex");
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            if (startIndex + count > items.Length) throw new ArgumentException("Start index and count are out of bounds.");
            if (count == 0) return 0;

            _lock.Enter();
            try
            {
                int popped = count < _count ? count : _count;
                for (int i = 0; i < popped; i++)
                {
                    _count--;
                    items[startIndex + i] = _items[_count];
                    _items[_count] = default(T);
                }
                return popped;
            }
            finally { _lock.Exit(); }
        }

        public bool TryPeek(out T result)
        {
            _lock.Enter();
            try
            {
                if (_count == 0)
                {
                    result = default(T);
                    return false;
                }
                result = _items[_count - 1];
                return true;
            }
            finally { _lock.Exit(); }
        }

        public void Clear()
        {
            _lock.Enter();
            try
            {
                for (int i = 0; i < _count; i++) _items[i] = default(T);
                _count = 0;
            }
            finally { _lock.Exit(); }
        }

        public T[] ToArray()
        {
            _lock.Enter();
            try
            {
                T[] result = new T[_count];
                for (int i = 0; i < _count; i++)
                {
                    result[i] = _items[_count - 1 - i];
                }
                return result;
            }
            finally { _lock.Exit(); }
        }

        public void CopyTo(T[] array, int index)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (index < 0) throw new ArgumentOutOfRangeException("index");
            T[] snapshot = ToArray();
            if (index + snapshot.Length > array.Length)
                throw new ArgumentException("Destination array is not long enough.", "destinationArray");
            for (int i = 0; i < snapshot.Length; i++) array[index + i] = snapshot[i];
        }

        public IEnumerator<T> GetEnumerator() => new ArraySnapshotEnumerator<T>(ToArray(), throwOnReset: true, throwOnInvalidCurrent: false);

        bool IProducerConsumerCollection<T>.TryAdd(T item)
        {
            Push(item);
            return true;
        }

        bool IProducerConsumerCollection<T>.TryTake(out T item) => TryPop(out item);

        bool ICollection.IsSynchronized => false;

        object ICollection.SyncRoot => throw new NotSupportedException("The SyncRoot property may not be used for the synchronization of concurrent collections.");

        void ICollection.CopyTo(Array array, int index)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (array.Rank != 1) throw new ArgumentException("Only single dimensional arrays are supported.", "array");
            if (array is T[] typed)
            {
                CopyTo(typed, index);
                return;
            }
            if (array is object[] objects)
            {
                T[] snapshot = ToArray();
                if (index < 0) throw new ArgumentOutOfRangeException("index");
                if (index + snapshot.Length > objects.Length)
                    throw new ArgumentException("Destination array is not long enough.", "destinationArray");
                for (int i = 0; i < snapshot.Length; i++) objects[index + i] = snapshot[i];
                return;
            }
            throw new InvalidCastException("Incompatible array type.");
        }

        private void EnsureCapacity(int needed)
        {
            if (needed <= _items.Length) return;
            int newCap = _items.Length < 4 ? 8 : _items.Length * 2;
            while (newCap < needed) newCap *= 2;
            T[] next = new T[newCap];
            for (int i = 0; i < _count; i++) next[i] = _items[i];
            _items = next;
        }
    }

    /// <summary>
    /// 线程安全的无序对象包集合（100% 对齐 System.Collections.Concurrent.ConcurrentBag&lt;T&gt;，零 GC、全 ARC 托管）。
    /// </summary>
    public class ConcurrentBag<T> : IProducerConsumerCollection<T>, IEnumerable<T>, IReadOnlyCollection<T>
    {
        private sealed class WorkStealingQueue
        {
            private readonly Lock _lock = new Lock();
            private T[] _items = new T[32];
            private int _head;
            private int _count;

            public readonly int OwnerThreadId;

            public WorkStealingQueue(int ownerThreadId)
            {
                OwnerThreadId = ownerThreadId;
            }

            public void Push(T item)
            {
                _lock.Enter();
                try
                {
                    if (_count == _items.Length)
                    {
                        T[] next = new T[_items.Length < 32 ? 32 : _items.Length * 2];
                        for (int i = 0; i < _count; i++)
                            next[i] = _items[(_head + i) % _items.Length];
                        _items = next;
                        _head = 0;
                    }
                    _items[(_head + _count) % _items.Length] = item;
                    _count++;
                }
                finally { _lock.Exit(); }
            }

            public bool TryTakeLifo(out T result)
            {
                _lock.Enter();
                try
                {
                    if (_count == 0)
                    {
                        result = default(T);
                        return false;
                    }
                    int idx = (_head + _count - 1) % _items.Length;
                    result = _items[idx];
                    _items[idx] = default(T);
                    _count--;
                    if (_count == 0) _head = 0;
                    return true;
                }
                finally { _lock.Exit(); }
            }

            public bool TryTakeFifo(out T result)
            {
                _lock.Enter();
                try
                {
                    if (_count == 0)
                    {
                        result = default(T);
                        return false;
                    }
                    result = _items[_head];
                    _items[_head] = default(T);
                    _head = (_head + 1) % _items.Length;
                    _count--;
                    if (_count == 0) _head = 0;
                    return true;
                }
                finally { _lock.Exit(); }
            }

            public bool TryPeekLifo(out T result)
            {
                _lock.Enter();
                try
                {
                    if (_count == 0)
                    {
                        result = default(T);
                        return false;
                    }
                    result = _items[(_head + _count - 1) % _items.Length];
                    return true;
                }
                finally { _lock.Exit(); }
            }

            public bool TryPeekFifo(out T result)
            {
                _lock.Enter();
                try
                {
                    if (_count == 0)
                    {
                        result = default(T);
                        return false;
                    }
                    result = _items[_head];
                    return true;
                }
                finally { _lock.Exit(); }
            }

            public int Count
            {
                get
                {
                    _lock.Enter();
                    try { return _count; }
                    finally { _lock.Exit(); }
                }
            }

            public void Clear()
            {
                _lock.Enter();
                try
                {
                    for (int i = 0; i < _count; i++)
                        _items[(_head + i) % _items.Length] = default(T);
                    _head = 0;
                    _count = 0;
                }
                finally { _lock.Exit(); }
            }

            public T[] SnapshotLifo()
            {
                _lock.Enter();
                try
                {
                    T[] result = new T[_count];
                    for (int i = 0; i < _count; i++)
                        result[i] = _items[(_head + _count - 1 - i) % _items.Length];
                    return result;
                }
                finally { _lock.Exit(); }
            }
        }

        private sealed class EmptyEnumerator : IEnumerator<T>
        {
            public static readonly EmptyEnumerator Instance = new EmptyEnumerator();

            public T Current => throw new InvalidOperationException("Enumeration has either not started or has already finished.");

            object IEnumerator.Current => Current;

            public bool MoveNext() => false;

            public void Reset() { }

            public void Dispose() { }
        }

        private readonly Lock _queuesLock = new Lock();
        private readonly List<WorkStealingQueue> _queues = new List<WorkStealingQueue>();
        private readonly ConcurrentDictionary<int, WorkStealingQueue> _locals = new ConcurrentDictionary<int, WorkStealingQueue>();

        public ConcurrentBag() { }

        public ConcurrentBag(IEnumerable<T> collection)
        {
            if (collection == null) throw new ArgumentNullException("collection");
            using var e = collection.GetEnumerator();
            while (e.MoveNext()) Add(e.Current);
        }

        private WorkStealingQueue[] SnapshotQueues()
        {
            _queuesLock.Enter();
            try
            {
                return _queues.ToArray();
            }
            finally { _queuesLock.Exit(); }
        }

        private WorkStealingQueue GetLocalQueue()
        {
            int tid = Thread.CurrentThreadId;
            _queuesLock.Enter();
            try
            {
                if (_locals.TryGetValue(tid, out WorkStealingQueue existing))
                    return existing;
                WorkStealingQueue q = new WorkStealingQueue(tid);
                _queues.Add(q);
                _locals[tid] = q;
                return q;
            }
            finally { _queuesLock.Exit(); }
        }

        public int Count
        {
            get
            {
                WorkStealingQueue[] queues = SnapshotQueues();
                int total = 0;
                for (int i = 0; i < queues.Length; i++) total += queues[i].Count;
                return total;
            }
        }

        public bool IsEmpty => Count == 0;

        public void Add(T item)
        {
            GetLocalQueue().Push(item);
        }

        public bool TryTake(out T result)
        {
            WorkStealingQueue local = GetLocalQueue();
            if (local.TryTakeLifo(out result)) return true;

            WorkStealingQueue[] queues = SnapshotQueues();
            for (int i = 0; i < queues.Length; i++)
            {
                WorkStealingQueue q = queues[i];
                if (!ReferenceEquals(q, local) && q.TryTakeFifo(out result)) return true;
            }
            result = default(T);
            return false;
        }

        public bool TryPeek(out T result)
        {
            WorkStealingQueue local = GetLocalQueue();
            if (local.TryPeekLifo(out result)) return true;

            WorkStealingQueue[] queues = SnapshotQueues();
            for (int i = 0; i < queues.Length; i++)
            {
                WorkStealingQueue q = queues[i];
                if (!ReferenceEquals(q, local) && q.TryPeekFifo(out result)) return true;
            }
            result = default(T);
            return false;
        }

        public void Clear()
        {
            WorkStealingQueue[] queues = SnapshotQueues();
            for (int i = 0; i < queues.Length; i++) queues[i].Clear();
        }

        public T[] ToArray()
        {
            WorkStealingQueue[] queues = SnapshotQueues();
            T[][] snapshots = new T[queues.Length][];
            int total = 0;
            for (int i = 0; i < queues.Length; i++)
            {
                snapshots[i] = queues[i].SnapshotLifo();
                total += snapshots[i].Length;
            }
            T[] result = new T[total];
            int pos = 0;
            for (int i = 0; i < snapshots.Length; i++)
            {
                T[] part = snapshots[i];
                for (int j = 0; j < part.Length; j++) result[pos++] = part[j];
            }
            return result;
        }

        public void CopyTo(T[] array, int index)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (index < 0) throw new ArgumentOutOfRangeException("index");
            T[] snapshot = ToArray();
            if (index + snapshot.Length > array.Length)
                throw new ArgumentException("Destination array is not long enough.", "index");
            try
            {
                for (int i = 0; i < snapshot.Length; i++) array[index + i] = snapshot[i];
            }
            catch (ArrayTypeMismatchException)
            {
                // 数组协变（如 Exception[] 形参收到 InvalidOperationException[]）时，
                // 标准集合 API 暴露 InvalidCastException。
                throw new InvalidCastException("Incompatible array type.");
            }
        }

        public IEnumerator<T> GetEnumerator()
        {
            T[] snapshot = ToArray();
            if (snapshot.Length == 0) return EmptyEnumerator.Instance;
            return new ArraySnapshotEnumerator<T>(snapshot, throwOnReset: false, throwOnInvalidCurrent: true);
        }

        bool IProducerConsumerCollection<T>.TryAdd(T item)
        {
            Add(item);
            return true;
        }

        bool IProducerConsumerCollection<T>.TryTake(out T item) => TryTake(out item);

        bool ICollection.IsSynchronized => false;

        object ICollection.SyncRoot => throw new NotSupportedException("The SyncRoot property may not be used for the synchronization of concurrent collections.");

        void ICollection.CopyTo(Array array, int index)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (array.Rank != 1) throw new ArgumentException("Only single dimensional arrays are supported.", "array");
            if (array is T[] typed)
            {
                CopyTo(typed, index);
                return;
            }
            if (array is object[] objects)
            {
                T[] snapshot = ToArray();
                if (index < 0) throw new ArgumentOutOfRangeException("index");
                if (index + snapshot.Length > objects.Length)
                    throw new ArgumentException("Destination array is not long enough.", "index");
                for (int i = 0; i < snapshot.Length; i++) objects[index + i] = snapshot[i];
                return;
            }
            throw new InvalidCastException("Incompatible array type.");
        }
    }
}
