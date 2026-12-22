using System.Collections.Generic;

namespace System.Threading
{
    public struct SpinLock
    {
        private const int LOCK_UNOWNED = 0;
        private const int LOCK_ANONYMOUS_OWNED = 1;
        private const int LOCK_ID_DISABLE_MASK = unchecked((int)0x80000000);
        private volatile int _owner;

        public SpinLock(bool enableThreadOwnerTracking)
        {
            _owner = enableThreadOwnerTracking ? LOCK_UNOWNED : LOCK_ID_DISABLE_MASK;
        }

        public bool IsThreadOwnerTrackingEnabled => (_owner & LOCK_ID_DISABLE_MASK) == 0;

        public bool IsHeld => (_owner & ~LOCK_ID_DISABLE_MASK) != 0;

        public bool IsHeldByCurrentThread
        {
            get
            {
                if (!IsThreadOwnerTrackingEnabled)
                    throw new InvalidOperationException("Thread ownership tracking is disabled.");
                return (_owner & ~LOCK_ID_DISABLE_MASK) == Thread.CurrentThreadId;
            }
        }

        public void Enter(ref bool lockTaken)
        {
            if (lockTaken) throw new ArgumentException("lockTaken must be false.", "lockTaken");
            TryEnter(-1, ref lockTaken);
        }

        public void TryEnter(ref bool lockTaken)
        {
            if (lockTaken) throw new ArgumentException("lockTaken must be false.", "lockTaken");
            TryEnter(0, ref lockTaken);
        }

        public void TryEnter(TimeSpan timeout, ref bool lockTaken)
        {
            if (lockTaken) throw new ArgumentException("lockTaken must be false.", "lockTaken");
            long totalMs = (long)timeout.TotalMilliseconds;
            if (totalMs < -1 || totalMs > int.MaxValue)
                throw new ArgumentOutOfRangeException("timeout");
            TryEnter((int)totalMs, ref lockTaken);
        }

        public void TryEnter(int millisecondsTimeout, ref bool lockTaken)
        {
            if (lockTaken) throw new ArgumentException("lockTaken must be false.", "lockTaken");
            if (millisecondsTimeout < -1) throw new ArgumentOutOfRangeException("millisecondsTimeout");

            int observed = _owner;
            if ((observed & LOCK_ID_DISABLE_MASK) == 0)
            {
                int tid = Thread.CurrentThreadId;
                if (observed == tid) throw new LockRecursionException();
                if (Interlocked.CompareExchange(ref _owner, tid, LOCK_UNOWNED) == LOCK_UNOWNED)
                {
                    lockTaken = true;
                    return;
                }
            }
            else
            {
                if (Interlocked.CompareExchange(ref _owner, LOCK_ID_DISABLE_MASK | LOCK_ANONYMOUS_OWNED, LOCK_ID_DISABLE_MASK) == LOCK_ID_DISABLE_MASK)
                {
                    lockTaken = true;
                    return;
                }
            }

            if (millisecondsTimeout == 0) return;

            long deadline = millisecondsTimeout < 0 ? long.MaxValue : (Environment.TickCount64 + millisecondsTimeout);
            SpinWait sw = default;
            while (true)
            {
                sw.SpinOnce();
                observed = _owner;
                if ((observed & LOCK_ID_DISABLE_MASK) == 0)
                {
                    int tid = Thread.CurrentThreadId;
                    if (observed == tid) throw new LockRecursionException();
                    if (Interlocked.CompareExchange(ref _owner, tid, LOCK_UNOWNED) == LOCK_UNOWNED)
                    {
                        lockTaken = true;
                        return;
                    }
                }
                else
                {
                    if (Interlocked.CompareExchange(ref _owner, LOCK_ID_DISABLE_MASK | LOCK_ANONYMOUS_OWNED, LOCK_ID_DISABLE_MASK) == LOCK_ID_DISABLE_MASK)
                    {
                        lockTaken = true;
                        return;
                    }
                }

                if (millisecondsTimeout >= 0 && Environment.TickCount64 >= deadline)
                    return;
            }
        }

        public void Exit() => Exit(true);

        public void Exit(bool useMemoryBarrier)
        {
            int observed = _owner;
            if ((observed & LOCK_ID_DISABLE_MASK) == 0)
            {
                if (observed != Thread.CurrentThreadId)
                    throw new SynchronizationLockException("SpinLock is not held by the current thread.");
                if (useMemoryBarrier)
                    Interlocked.Exchange(ref _owner, LOCK_UNOWNED);
                else
                    _owner = LOCK_UNOWNED;
            }
            else
            {
                if ((observed & ~LOCK_ID_DISABLE_MASK) == 0)
                    throw new SynchronizationLockException("SpinLock is not held.");
                if (useMemoryBarrier)
                    Interlocked.Exchange(ref _owner, LOCK_ID_DISABLE_MASK);
                else
                    _owner = LOCK_ID_DISABLE_MASK;
            }
        }
    }

    public static class LazyInitializer
    {
        public static T EnsureInitialized<T>(ref T target) where T : class
        {
            T val = Volatile.Read(ref target);
            if (val != null) return val;
            return EnsureInitializedCore(ref target, () => Activator.CreateInstance<T>());
        }

        public static T EnsureInitialized<T>(ref T target, Func<T> valueFactory) where T : class
        {
            T val = Volatile.Read(ref target);
            if (val != null) return val;
            if (valueFactory == null) throw new ArgumentNullException("valueFactory");
            return EnsureInitializedCore(ref target, valueFactory);
        }

        private static T EnsureInitializedCore<T>(ref T target, Func<T> valueFactory) where T : class
        {
            T val = valueFactory();
            if (val == null) throw new InvalidOperationException("ValueFactory returned null.");
            Interlocked.CompareExchange(ref target, val, null);
            return target;
        }

        public static T EnsureInitialized<T>(ref T target, ref bool initialized, ref object syncLock)
        {
            if (Volatile.Read(ref initialized)) return target;
            return EnsureInitializedCore(ref target, ref initialized, ref syncLock, () => Activator.CreateInstance<T>());
        }

        public static T EnsureInitialized<T>(ref T target, ref bool initialized, ref object syncLock, Func<T> valueFactory)
        {
            if (Volatile.Read(ref initialized)) return target;
            if (valueFactory == null) throw new ArgumentNullException("valueFactory");
            return EnsureInitializedCore(ref target, ref initialized, ref syncLock, valueFactory);
        }

        private static T EnsureInitializedCore<T>(ref T target, ref bool initialized, ref object syncLock, Func<T> valueFactory)
        {
            object lockObj = EnsureLockInitialized(ref syncLock);
            Monitor.Enter(lockObj);
            try
            {
                if (!Volatile.Read(ref initialized))
                {
                    target = valueFactory();
                    Volatile.Write(ref initialized, true);
                }
            }
            finally { Monitor.Exit(lockObj); }
            return target;
        }

        public static T EnsureInitialized<T>(ref T target, ref object syncLock, Func<T> valueFactory) where T : class
        {
            T val = Volatile.Read(ref target);
            if (val != null) return val;
            if (valueFactory == null) throw new ArgumentNullException("valueFactory");
            object lockObj = EnsureLockInitialized(ref syncLock);
            Monitor.Enter(lockObj);
            try
            {
                val = Volatile.Read(ref target);
                if (val == null)
                {
                    val = valueFactory();
                    Volatile.Write(ref target, val);
                }
            }
            finally { Monitor.Exit(lockObj); }
            return val;
        }

        private static object EnsureLockInitialized(ref object syncLock)
        {
            object lockObj = Volatile.Read(ref syncLock);
            if (lockObj != null) return lockObj;
            object created = new object();
            return Interlocked.CompareExchange(ref syncLock, created, null) ?? created;
        }
    }

    public struct LockCookie : IEquatable<LockCookie>
    {
        internal int _threadId;
        internal int _readerCount;
        internal int _writerCount;
        internal int _writerSeqNum;

        public bool Equals(LockCookie obj)
            => _threadId == obj._threadId
            && _readerCount == obj._readerCount
            && _writerCount == obj._writerCount
            && _writerSeqNum == obj._writerSeqNum;

        public override bool Equals(object obj)
            => obj is LockCookie other && Equals(other);

        public override int GetHashCode()
            => _threadId ^ (_readerCount << 8) ^ (_writerCount << 16) ^ _writerSeqNum;

        public static bool operator ==(LockCookie a, LockCookie b) => a.Equals(b);
        public static bool operator !=(LockCookie a, LockCookie b) => !a.Equals(b);
    }

    public sealed class ReaderWriterLock
    {
        private readonly Lock _stateLock = new Lock();
        private readonly Dictionary<int, int> _readerCounts = new Dictionary<int, int>();
        private int _totalReaders;
        private int _writerThreadId;
        private int _writerRecursion;
        private int _writerSeqNum = 1;

        public ReaderWriterLock() { }

        public bool IsReaderLockHeld
        {
            get
            {
                int tid = Thread.CurrentThreadId;
                _stateLock.Enter();
                try { return _readerCounts.TryGetValue(tid, out int c) && c > 0; }
                finally { _stateLock.Exit(); }
            }
        }

        public bool IsWriterLockHeld
        {
            get
            {
                int tid = Thread.CurrentThreadId;
                _stateLock.Enter();
                try { return _writerThreadId == tid; }
                finally { _stateLock.Exit(); }
            }
        }

        public int WriterSeqNum
        {
            get
            {
                _stateLock.Enter();
                try { return _writerSeqNum; }
                finally { _stateLock.Exit(); }
            }
        }

        public bool AnyWritersSince(int seqNum) => WriterSeqNum > seqNum;

        public void AcquireReaderLock(TimeSpan timeout)
        {
            long totalMs = (long)timeout.TotalMilliseconds;
            if (totalMs < -1 || totalMs > int.MaxValue)
                throw new ArgumentOutOfRangeException("timeout");
            AcquireReaderLock((int)totalMs);
        }

        public void AcquireReaderLock(int millisecondsTimeout)
        {
            if (millisecondsTimeout < -1) throw new ArgumentOutOfRangeException("millisecondsTimeout");
            int tid = Thread.CurrentThreadId;
            long deadline = millisecondsTimeout < 0 ? long.MaxValue : (Environment.TickCount64 + millisecondsTimeout);
            SpinWait sw = default;
            while (true)
            {
                _stateLock.Enter();
                try
                {
                    if (_writerThreadId == 0 || _writerThreadId == tid || (_readerCounts.TryGetValue(tid, out int existing) && existing > 0))
                    {
                        _readerCounts.TryGetValue(tid, out int c);
                        _readerCounts[tid] = c + 1;
                        _totalReaders++;
                        return;
                    }
                }
                finally { _stateLock.Exit(); }

                if (millisecondsTimeout >= 0 && Environment.TickCount64 >= deadline)
                    throw new TimeoutException("Timeout expired waiting for ReaderWriterLock reader lock.");
                sw.SpinOnce();
            }
        }

        public void AcquireWriterLock(TimeSpan timeout)
        {
            long totalMs = (long)timeout.TotalMilliseconds;
            if (totalMs < -1 || totalMs > int.MaxValue)
                throw new ArgumentOutOfRangeException("timeout");
            AcquireWriterLock((int)totalMs);
        }

        public void AcquireWriterLock(int millisecondsTimeout)
        {
            if (millisecondsTimeout < -1) throw new ArgumentOutOfRangeException("millisecondsTimeout");
            int tid = Thread.CurrentThreadId;
            long deadline = millisecondsTimeout < 0 ? long.MaxValue : (Environment.TickCount64 + millisecondsTimeout);
            SpinWait sw = default;
            while (true)
            {
                _stateLock.Enter();
                try
                {
                    if (_writerThreadId == tid)
                    {
                        _writerRecursion++;
                        return;
                    }
                    _readerCounts.TryGetValue(tid, out int myReaders);
                    if (_writerThreadId == 0 && _totalReaders == myReaders)
                    {
                        _writerThreadId = tid;
                        _writerRecursion = 1;
                        _writerSeqNum++;
                        return;
                    }
                }
                finally { _stateLock.Exit(); }

                if (millisecondsTimeout >= 0 && Environment.TickCount64 >= deadline)
                    throw new TimeoutException("Timeout expired waiting for ReaderWriterLock writer lock.");
                sw.SpinOnce();
            }
        }

        public void ReleaseReaderLock()
        {
            int tid = Thread.CurrentThreadId;
            _stateLock.Enter();
            try
            {
                if (!_readerCounts.TryGetValue(tid, out int c) || c <= 0)
                    throw new SynchronizationLockException("Reader lock is not held by current thread.");
                if (c == 1) _readerCounts.Remove(tid);
                else _readerCounts[tid] = c - 1;
                _totalReaders--;
            }
            finally { _stateLock.Exit(); }
        }

        public void ReleaseWriterLock()
        {
            int tid = Thread.CurrentThreadId;
            _stateLock.Enter();
            try
            {
                if (_writerThreadId != tid)
                    throw new SynchronizationLockException("Writer lock is not held by current thread.");
                _writerRecursion--;
                if (_writerRecursion == 0) _writerThreadId = 0;
            }
            finally { _stateLock.Exit(); }
        }

        public LockCookie UpgradeToWriterLock(TimeSpan timeout)
        {
            long totalMs = (long)timeout.TotalMilliseconds;
            if (totalMs < -1 || totalMs > int.MaxValue)
                throw new ArgumentOutOfRangeException("timeout");
            return UpgradeToWriterLock((int)totalMs);
        }

        public LockCookie UpgradeToWriterLock(int millisecondsTimeout)
        {
            int tid = Thread.CurrentThreadId;
            LockCookie cookie = default;
            cookie._threadId = tid;

            _stateLock.Enter();
            try
            {
                if (_readerCounts.TryGetValue(tid, out int c) && c > 0)
                {
                    cookie._readerCount = c;
                    _readerCounts.Remove(tid);
                    _totalReaders -= c;
                }
                cookie._writerSeqNum = _writerSeqNum;
            }
            finally { _stateLock.Exit(); }

            AcquireWriterLock(millisecondsTimeout);
            return cookie;
        }

        public void DowngradeFromWriterLock(ref LockCookie lockCookie)
        {
            int tid = Thread.CurrentThreadId;
            if (lockCookie._threadId != tid)
                throw new SynchronizationLockException("LockCookie does not belong to current thread.");

            _stateLock.Enter();
            try
            {
                if (_writerThreadId != tid)
                    throw new SynchronizationLockException("Writer lock is not held by current thread.");
                _writerRecursion--;
                if (_writerRecursion == 0) _writerThreadId = 0;

                if (lockCookie._readerCount > 0)
                {
                    _readerCounts.TryGetValue(tid, out int existing);
                    _readerCounts[tid] = existing + lockCookie._readerCount;
                    _totalReaders += lockCookie._readerCount;
                }
                lockCookie = default;
            }
            finally { _stateLock.Exit(); }
        }

        public LockCookie ReleaseLock()
        {
            int tid = Thread.CurrentThreadId;
            LockCookie cookie = default;
            cookie._threadId = tid;

            _stateLock.Enter();
            try
            {
                if (_readerCounts.TryGetValue(tid, out int r) && r > 0)
                {
                    cookie._readerCount = r;
                    _readerCounts.Remove(tid);
                    _totalReaders -= r;
                }
                if (_writerThreadId == tid)
                {
                    cookie._writerCount = _writerRecursion;
                    _writerRecursion = 0;
                    _writerThreadId = 0;
                }
                cookie._writerSeqNum = _writerSeqNum;
            }
            finally { _stateLock.Exit(); }

            return cookie;
        }

        public void RestoreLock(ref LockCookie lockCookie)
        {
            int tid = Thread.CurrentThreadId;
            if (lockCookie._threadId == 0) return;
            if (lockCookie._threadId != tid)
                throw new SynchronizationLockException("LockCookie does not belong to current thread.");

            if (lockCookie._writerCount > 0)
            {
                for (int i = 0; i < lockCookie._writerCount; i++)
                    AcquireWriterLock(-1);
            }
            if (lockCookie._readerCount > 0)
            {
                for (int i = 0; i < lockCookie._readerCount; i++)
                    AcquireReaderLock(-1);
            }
            lockCookie = default;
        }
    }
}
