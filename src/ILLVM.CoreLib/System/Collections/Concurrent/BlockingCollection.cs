using System.Collections.Generic;
using System.Threading;

namespace System.Collections.Concurrent
{
    /// <summary>
    /// 为实现 <see cref="IProducerConsumerCollection{T}"/> 的线程安全集合提供阻塞和限制功能（100% 对齐 .NET 11，零 GC、全 ARC 托管）。
    /// </summary>
    public class BlockingCollection<T> : IEnumerable<T>, ICollection, IDisposable, IReadOnlyCollection<T>
    {
        private readonly IProducerConsumerCollection<T> _collection;
        private readonly int _boundedCapacity;
        private readonly object _lock = new object();
        private List<ManualResetEventSlim> _anyWaiters;
        private bool _isAddingCompleted;
        private bool _isDisposed;

        private void SignalAnyWaitersLocked()
        {
            if (_anyWaiters == null || _anyWaiters.Count == 0) return;
            for (int i = 0; i < _anyWaiters.Count; i++)
                _anyWaiters[i].Set();
        }

        private void RegisterAnyWaiter(ManualResetEventSlim ev)
        {
            Monitor.Enter(_lock);
            try
            {
                if (_anyWaiters == null) _anyWaiters = new List<ManualResetEventSlim>();
                _anyWaiters.Add(ev);
            }
            finally { Monitor.Exit(_lock); }
        }

        private void UnregisterAnyWaiter(ManualResetEventSlim ev)
        {
            Monitor.Enter(_lock);
            try
            {
                if (_anyWaiters != null) _anyWaiters.Remove(ev);
            }
            finally { Monitor.Exit(_lock); }
        }

        public BlockingCollection()
            : this(new ConcurrentQueue<T>(), -1, validateBounds: false)
        {
        }

        public BlockingCollection(int boundedCapacity)
            : this(new ConcurrentQueue<T>(), boundedCapacity, validateBounds: true)
        {
        }

        public BlockingCollection(IProducerConsumerCollection<T> collection)
            : this(collection, -1, validateBounds: false)
        {
        }

        public BlockingCollection(IProducerConsumerCollection<T> collection, int boundedCapacity)
            : this(collection, boundedCapacity, validateBounds: true)
        {
        }

        private BlockingCollection(IProducerConsumerCollection<T> collection, int boundedCapacity, bool validateBounds)
        {
            if (collection == null) throw new ArgumentNullException("collection");
            if (validateBounds)
            {
                if (boundedCapacity <= 0) throw new ArgumentOutOfRangeException("boundedCapacity");
                if (collection.Count > boundedCapacity)
                    throw new ArgumentException("The collection argument contains more items than are allowed by the boundedCapacity.");
            }
            _collection = collection;
            _boundedCapacity = boundedCapacity;
        }

        public int BoundedCapacity
        {
            get
            {
                CheckDisposed();
                return _boundedCapacity;
            }
        }

        public bool IsAddingCompleted
        {
            get
            {
                CheckDisposed();
                Monitor.Enter(_lock);
                try { return _isAddingCompleted; }
                finally { Monitor.Exit(_lock); }
            }
        }

        public bool IsCompleted
        {
            get
            {
                CheckDisposed();
                Monitor.Enter(_lock);
                try { return _isAddingCompleted && _collection.Count == 0; }
                finally { Monitor.Exit(_lock); }
            }
        }

        public int Count
        {
            get
            {
                CheckDisposed();
                return _collection.Count;
            }
        }

        public void CompleteAdding()
        {
            CheckDisposed();
            Monitor.Enter(_lock);
            try
            {
                if (_isAddingCompleted) return;
                _isAddingCompleted = true;
                Monitor.PulseAll(_lock);
                SignalAnyWaitersLocked();
            }
            finally { Monitor.Exit(_lock); }
        }

        public void Add(T item) => Add(item, CancellationToken.None);

        public void Add(T item, CancellationToken cancellationToken)
        {
            if (!TryAdd(item, -1, cancellationToken))
                throw new InvalidOperationException("Failed to add item to BlockingCollection.");
        }

        public bool TryAdd(T item) => TryAdd(item, 0, CancellationToken.None);

        public bool TryAdd(T item, TimeSpan timeout) => TryAdd(item, ToTimeoutMilliseconds(timeout), CancellationToken.None);

        public bool TryAdd(T item, int millisecondsTimeout) => TryAdd(item, millisecondsTimeout, CancellationToken.None);

        public bool TryAdd(T item, int millisecondsTimeout, CancellationToken cancellationToken)
        {
            CheckDisposed();
            if (millisecondsTimeout < -1) throw new ArgumentOutOfRangeException("millisecondsTimeout");
            cancellationToken.ThrowIfCancellationRequested();

            long deadline = millisecondsTimeout > 0 ? Environment.TickCount64 + millisecondsTimeout : 0;

            Monitor.Enter(_lock);
            try
            {
                if (_isAddingCompleted)
                    throw new InvalidOperationException("The collection has been marked as complete with regards to additions.");

                while (true)
                {
                    if (_boundedCapacity == -1 || _collection.Count < _boundedCapacity)
                    {
                        if (_collection.TryAdd(item))
                        {
                            Monitor.PulseAll(_lock);
                            SignalAnyWaitersLocked();
                            return true;
                        }
                    }

                    if (millisecondsTimeout == 0) return false;

                    int waitMs;
                    if (millisecondsTimeout > 0)
                    {
                        long remaining = deadline - Environment.TickCount64;
                        if (remaining <= 0) return false;
                        waitMs = remaining > int.MaxValue ? int.MaxValue : (int)remaining;
                    }
                    else
                    {
                        waitMs = -1;
                    }

                    if (cancellationToken.CanBeCanceled && (waitMs < 0 || waitMs > 20))
                        waitMs = 20;

                    Monitor.Wait(_lock, waitMs);
                    cancellationToken.ThrowIfCancellationRequested();
                    CheckDisposed();

                    if (_isAddingCompleted)
                        throw new InvalidOperationException("The collection has been marked as complete with regards to additions.");
                }
            }
            finally { Monitor.Exit(_lock); }
        }

        public T Take() => Take(CancellationToken.None);

        public T Take(CancellationToken cancellationToken)
        {
            if (!TryTake(out T item, -1, cancellationToken))
                throw new InvalidOperationException("The collection argument is empty and has been marked as complete with regards to additions.");
            return item;
        }

        public bool TryTake(out T item) => TryTake(out item, 0, CancellationToken.None);

        public bool TryTake(out T item, TimeSpan timeout) => TryTake(out item, ToTimeoutMilliseconds(timeout), CancellationToken.None);

        public bool TryTake(out T item, int millisecondsTimeout) => TryTake(out item, millisecondsTimeout, CancellationToken.None);

        public bool TryTake(out T item, int millisecondsTimeout, CancellationToken cancellationToken)
        {
            CheckDisposed();
            if (millisecondsTimeout < -1) throw new ArgumentOutOfRangeException("millisecondsTimeout");
            cancellationToken.ThrowIfCancellationRequested();

            long deadline = millisecondsTimeout > 0 ? Environment.TickCount64 + millisecondsTimeout : 0;

            Monitor.Enter(_lock);
            try
            {
                while (true)
                {
                    if (_collection.TryTake(out item))
                    {
                        Monitor.PulseAll(_lock);
                        SignalAnyWaitersLocked();
                        return true;
                    }

                    if (_isAddingCompleted && _collection.Count == 0)
                    {
                        item = default(T);
                        return false;
                    }

                    if (millisecondsTimeout == 0)
                    {
                        item = default(T);
                        return false;
                    }

                    int waitMs;
                    if (millisecondsTimeout > 0)
                    {
                        long remaining = deadline - Environment.TickCount64;
                        if (remaining <= 0)
                        {
                            item = default(T);
                            return false;
                        }
                        waitMs = remaining > int.MaxValue ? int.MaxValue : (int)remaining;
                    }
                    else
                    {
                        waitMs = -1;
                    }

                    if (cancellationToken.CanBeCanceled && (waitMs < 0 || waitMs > 20))
                        waitMs = 20;

                    Monitor.Wait(_lock, waitMs);
                    cancellationToken.ThrowIfCancellationRequested();
                    CheckDisposed();
                }
            }
            finally { Monitor.Exit(_lock); }
        }

        public T[] ToArray()
        {
            CheckDisposed();
            return _collection.ToArray();
        }

        public void CopyTo(T[] array, int index)
        {
            CheckDisposed();
            _collection.CopyTo(array, index);
        }

        public IEnumerable<T> GetConsumingEnumerable() => GetConsumingEnumerable(CancellationToken.None);

        public IEnumerable<T> GetConsumingEnumerable(CancellationToken cancellationToken)
        {
            CheckDisposed();
            return new ConsumingEnumerable(this, cancellationToken);
        }

        public static int AddToAny(BlockingCollection<T>[] collections, T item) =>
            AddToAny(collections, item, CancellationToken.None);

        public static int AddToAny(BlockingCollection<T>[] collections, T item, CancellationToken cancellationToken)
        {
            int index = TryAddToAny(collections, item, -1, cancellationToken);
            if (index == -1)
                throw new ArgumentException("All collections are marked as complete with regards to additions.");
            return index;
        }

        public static int TryAddToAny(BlockingCollection<T>[] collections, T item) =>
            TryAddToAny(collections, item, 0, CancellationToken.None);

        public static int TryAddToAny(BlockingCollection<T>[] collections, T item, TimeSpan timeout) =>
            TryAddToAny(collections, item, ToTimeoutMilliseconds(timeout), CancellationToken.None);

        public static int TryAddToAny(BlockingCollection<T>[] collections, T item, int millisecondsTimeout) =>
            TryAddToAny(collections, item, millisecondsTimeout, CancellationToken.None);

        public static int TryAddToAny(BlockingCollection<T>[] collections, T item, int millisecondsTimeout, CancellationToken cancellationToken)
        {
            ValidateCollectionsArray(collections);
            if (millisecondsTimeout < -1) throw new ArgumentOutOfRangeException("millisecondsTimeout");
            cancellationToken.ThrowIfCancellationRequested();

            long deadline = millisecondsTimeout > 0 ? Environment.TickCount64 + millisecondsTimeout : 0;

            using var signal = new ManualResetEventSlim(false);
            for (int i = 0; i < collections.Length; i++)
                collections[i].RegisterAnyWaiter(signal);

            try
            {
                while (true)
                {
                    signal.Reset();
                    bool allAddingCompleted = true;
                    for (int i = 0; i < collections.Length; i++)
                    {
                        BlockingCollection<T> c = collections[i];
                        c.CheckDisposed();
                        if (!c.IsAddingCompleted)
                        {
                            allAddingCompleted = false;
                            if (c.TryAdd(item, 0, cancellationToken))
                                return i;
                        }
                    }

                    if (allAddingCompleted || millisecondsTimeout == 0)
                        return -1;

                    int waitMs;
                    if (millisecondsTimeout > 0)
                    {
                        long remaining = deadline - Environment.TickCount64;
                        if (remaining <= 0) return -1;
                        waitMs = remaining > int.MaxValue ? int.MaxValue : (int)remaining;
                    }
                    else
                    {
                        waitMs = -1;
                    }

                    signal.Wait(waitMs, cancellationToken);
                }
            }
            finally
            {
                for (int i = 0; i < collections.Length; i++)
                    collections[i].UnregisterAnyWaiter(signal);
            }
        }

        public static int TakeFromAny(BlockingCollection<T>[] collections, out T item) =>
            TakeFromAny(collections, out item, CancellationToken.None);

        public static int TakeFromAny(BlockingCollection<T>[] collections, out T item, CancellationToken cancellationToken)
        {
            int index = TryTakeFromAny(collections, out item, -1, cancellationToken);
            if (index == -1)
                throw new ArgumentException("All collections are empty and marked as complete with regards to additions.");
            return index;
        }

        public static int TryTakeFromAny(BlockingCollection<T>[] collections, out T item) =>
            TryTakeFromAny(collections, out item, 0, CancellationToken.None);

        public static int TryTakeFromAny(BlockingCollection<T>[] collections, out T item, TimeSpan timeout) =>
            TryTakeFromAny(collections, out item, ToTimeoutMilliseconds(timeout), CancellationToken.None);

        public static int TryTakeFromAny(BlockingCollection<T>[] collections, out T item, int millisecondsTimeout) =>
            TryTakeFromAny(collections, out item, millisecondsTimeout, CancellationToken.None);

        public static int TryTakeFromAny(BlockingCollection<T>[] collections, out T item, int millisecondsTimeout, CancellationToken cancellationToken)
        {
            ValidateCollectionsArray(collections);
            if (millisecondsTimeout < -1) throw new ArgumentOutOfRangeException("millisecondsTimeout");
            cancellationToken.ThrowIfCancellationRequested();

            long deadline = millisecondsTimeout > 0 ? Environment.TickCount64 + millisecondsTimeout : 0;

            using var signal = new ManualResetEventSlim(false);
            for (int i = 0; i < collections.Length; i++)
                collections[i].RegisterAnyWaiter(signal);

            try
            {
                while (true)
                {
                    signal.Reset();
                    bool allCompleted = true;
                    for (int i = 0; i < collections.Length; i++)
                    {
                        BlockingCollection<T> c = collections[i];
                        c.CheckDisposed();
                        if (c.TryTake(out item, 0, cancellationToken))
                            return i;
                        if (!c.IsCompleted)
                            allCompleted = false;
                    }

                    if (allCompleted || millisecondsTimeout == 0)
                    {
                        item = default(T);
                        return -1;
                    }

                    int waitMs;
                    if (millisecondsTimeout > 0)
                    {
                        long remaining = deadline - Environment.TickCount64;
                        if (remaining <= 0)
                        {
                            item = default(T);
                            return -1;
                        }
                        waitMs = remaining > int.MaxValue ? int.MaxValue : (int)remaining;
                    }
                    else
                    {
                        waitMs = -1;
                    }

                    signal.Wait(waitMs, cancellationToken);
                }
            }
            finally
            {
                for (int i = 0; i < collections.Length; i++)
                    collections[i].UnregisterAnyWaiter(signal);
            }
        }

        public void Dispose()
        {
            Dispose(true);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (_isDisposed) return;
            _isDisposed = true;
            if (disposing)
            {
                Monitor.Enter(_lock);
                try { Monitor.PulseAll(_lock); }
                finally { Monitor.Exit(_lock); }
            }
        }

        IEnumerator<T> IEnumerable<T>.GetEnumerator()
        {
            CheckDisposed();
            return _collection.GetEnumerator();
        }

        bool ICollection.IsSynchronized => false;

        object ICollection.SyncRoot => throw new NotSupportedException("The SyncRoot property may not be used for the synchronization of concurrent collections.");

        void ICollection.CopyTo(Array array, int index)
        {
            CheckDisposed();
            _collection.CopyTo(array, index);
        }

        private void CheckDisposed()
        {
            if (_isDisposed)
                throw new ObjectDisposedException("BlockingCollection");
        }

        private static int ToTimeoutMilliseconds(TimeSpan timeout)
        {
            long totalMs = (long)timeout.TotalMilliseconds;
            if (totalMs < -1 || totalMs > int.MaxValue)
                throw new ArgumentOutOfRangeException("timeout");
            return (int)totalMs;
        }

        private static void ValidateCollectionsArray(BlockingCollection<T>[] collections)
        {
            if (collections == null) throw new ArgumentNullException("collections");
            if (collections.Length == 0) throw new ArgumentException("The collections argument is empty.");
            for (int i = 0; i < collections.Length; i++)
            {
                if (collections[i] == null)
                    throw new ArgumentException("The collections argument contains a null element.");
            }
        }

        private sealed class ConsumingEnumerable : IEnumerable<T>
        {
            private readonly BlockingCollection<T> _collection;
            private readonly CancellationToken _cancellationToken;

            public ConsumingEnumerable(BlockingCollection<T> collection, CancellationToken cancellationToken)
            {
                _collection = collection;
                _cancellationToken = cancellationToken;
            }

            public IEnumerator<T> GetEnumerator() => new ConsumingEnumerator(_collection, _cancellationToken);
        }

        private sealed class ConsumingEnumerator : IEnumerator<T>
        {
            private readonly BlockingCollection<T> _collection;
            private readonly CancellationToken _cancellationToken;
            private T _current;

            public ConsumingEnumerator(BlockingCollection<T> collection, CancellationToken cancellationToken)
            {
                _collection = collection;
                _cancellationToken = cancellationToken;
            }

            public T Current => _current;

            public bool MoveNext()
            {
                if (_collection.TryTake(out T item, -1, _cancellationToken))
                {
                    _current = item;
                    return true;
                }
                _current = default(T);
                return false;
            }

            public void Reset() => throw new NotSupportedException();

            public void Dispose()
            {
                _current = default(T);
            }
        }
    }
}
