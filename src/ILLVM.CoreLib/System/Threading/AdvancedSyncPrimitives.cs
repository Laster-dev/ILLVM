using System.Collections.Concurrent;
using System.Collections.Generic;

namespace System.Threading
{
    public enum LockRecursionPolicy
    {
        NoRecursion = 0,
        SupportsRecursion = 1
    }

    /// <summary>读写锁（对齐 System.Threading.ReaderWriterLockSlim，支持多读单写并发，零 GC、全 ARC 托管）。</summary>
    public class ReaderWriterLockSlim : IDisposable
    {
        private readonly Lock _stateLock = new Lock();
        private readonly LockRecursionPolicy _policy;
        private int _readers;
        private int _writerThreadId;
        private int _writerRecursion;
        private bool _disposed;

        public ReaderWriterLockSlim() : this(LockRecursionPolicy.NoRecursion) { }
        public ReaderWriterLockSlim(LockRecursionPolicy recursionPolicy) { _policy = recursionPolicy; }

        public LockRecursionPolicy RecursionPolicy => _policy;
        public int CurrentReadCount { get { _stateLock.Enter(); try { return _readers; } finally { _stateLock.Exit(); } } }
        public bool IsWriteLockHeld { get { _stateLock.Enter(); try { return _writerThreadId == Thread.CurrentThreadId; } finally { _stateLock.Exit(); } } }

        public void EnterReadLock() => TryEnterReadLock(-1);

        public bool TryEnterReadLock(int millisecondsTimeout)
        {
            long deadline = millisecondsTimeout < 0 ? long.MaxValue : (Environment.TickCount64 + millisecondsTimeout);
            while (true)
            {
                _stateLock.Enter();
                try
                {
                    if (_disposed) throw new ObjectDisposedException("ReaderWriterLockSlim");
                    if (_writerThreadId == 0 || _writerThreadId == Thread.CurrentThreadId)
                    {
                        _readers++;
                        return true;
                    }
                }
                finally { _stateLock.Exit(); }
                if (Environment.TickCount64 >= deadline) return false;
                Thread.Yield();
            }
        }

        public bool TryEnterReadLock(TimeSpan timeout) => TryEnterReadLock((int)timeout.TotalMilliseconds);

        public void ExitReadLock()
        {
            _stateLock.Enter();
            try
            {
                if (_readers <= 0) throw new InvalidOperationException("Read lock is not held.");
                _readers--;
            }
            finally { _stateLock.Exit(); }
        }

        public void EnterWriteLock() => TryEnterWriteLock(-1);

        public bool TryEnterWriteLock(int millisecondsTimeout)
        {
            int tid = Thread.CurrentThreadId;
            long deadline = millisecondsTimeout < 0 ? long.MaxValue : (Environment.TickCount64 + millisecondsTimeout);
            while (true)
            {
                _stateLock.Enter();
                try
                {
                    if (_disposed) throw new ObjectDisposedException("ReaderWriterLockSlim");
                    if (_writerThreadId == tid)
                    {
                        if (_policy == LockRecursionPolicy.NoRecursion)
                            throw new InvalidOperationException("Recursive write lock acquisitions not allowed.");
                        _writerRecursion++;
                        return true;
                    }
                    if (_writerThreadId == 0 && _readers == 0)
                    {
                        _writerThreadId = tid;
                        _writerRecursion = 1;
                        return true;
                    }
                }
                finally { _stateLock.Exit(); }
                if (Environment.TickCount64 >= deadline) return false;
                Thread.Yield();
            }
        }

        public bool TryEnterWriteLock(TimeSpan timeout) => TryEnterWriteLock((int)timeout.TotalMilliseconds);

        public void ExitWriteLock()
        {
            _stateLock.Enter();
            try
            {
                if (_writerThreadId != Thread.CurrentThreadId) throw new InvalidOperationException("Write lock is not held by current thread.");
                _writerRecursion--;
                if (_writerRecursion == 0) _writerThreadId = 0;
            }
            finally { _stateLock.Exit(); }
        }

        public void Dispose() { _disposed = true; }
    }

    /// <summary>倒计时同步事件（对齐 System.Threading.CountdownEvent，零 GC、全 ARC 托管）。</summary>
    public class CountdownEvent : IDisposable
    {
        private int _initialCount;
        private int _currentCount;
        private readonly ManualResetEventSlim _event;

        public CountdownEvent(int initialCount)
        {
            if (initialCount < 0) throw new ArgumentOutOfRangeException("initialCount");
            _initialCount = initialCount;
            _currentCount = initialCount;
            _event = new ManualResetEventSlim(initialCount == 0);
        }

        public int InitialCount => _initialCount;
        public int CurrentCount => Volatile.Read(ref _currentCount);
        public bool IsSet => CurrentCount == 0;

        public void AddCount() => AddCount(1);
        public void AddCount(int signalCount)
        {
            if (signalCount <= 0) throw new ArgumentOutOfRangeException("signalCount");
            if (!TryAddCount(signalCount)) throw new InvalidOperationException("CountdownEvent is already set.");
        }

        public bool TryAddCount(int signalCount = 1)
        {
            if (signalCount <= 0) throw new ArgumentOutOfRangeException("signalCount");
            while (true)
            {
                int cur = Volatile.Read(ref _currentCount);
                if (cur <= 0) return false;
                if (Interlocked.CompareExchange(ref _currentCount, cur + signalCount, cur) == cur) return true;
            }
        }

        public bool Signal() => Signal(1);
        public bool Signal(int signalCount)
        {
            if (signalCount <= 0) throw new ArgumentOutOfRangeException("signalCount");
            int next = Interlocked.Add(ref _currentCount, -signalCount);
            if (next < 0) throw new InvalidOperationException("CountdownEvent count cannot be negative.");
            if (next == 0) { _event.Set(); return true; }
            return false;
        }

        public void Reset() => Reset(_initialCount);
        public void Reset(int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            _initialCount = count;
            Volatile.Write(ref _currentCount, count);
            if (count == 0) _event.Set(); else _event.Reset();
        }

        public void Wait() => _event.Wait();
        public bool Wait(int millisecondsTimeout) => _event.Wait(millisecondsTimeout);
        public bool Wait(TimeSpan timeout) => _event.Wait(timeout);
        public void Wait(CancellationToken cancellationToken) => _event.Wait(cancellationToken);

        public void Dispose() => _event.Dispose();
    }

    /// <summary>多阶段线程屏障（对齐 System.Threading.Barrier，零 GC、全 ARC 托管）。</summary>
    public class Barrier : IDisposable
    {
        private readonly Lock _lock = new Lock();
        private readonly Action<Barrier> _postPhaseAction;
        private int _participantCount;
        private int _remaining;
        private long _currentPhase;

        public Barrier(int participantCount) : this(participantCount, null) { }
        public Barrier(int participantCount, Action<Barrier> postPhaseAction)
        {
            if (participantCount < 0) throw new ArgumentOutOfRangeException("participantCount");
            _participantCount = participantCount;
            _remaining = participantCount;
            _postPhaseAction = postPhaseAction;
        }

        public int ParticipantCount => _participantCount;
        public int ParticipantsRemaining => Volatile.Read(ref _remaining);
        public long CurrentPhaseNumber => Volatile.Read(ref _currentPhase);

        public void SignalAndWait()
        {
            long myPhase;
            bool isLast = false;
            _lock.Enter();
            try
            {
                myPhase = _currentPhase;
                _remaining--;
                if (_remaining == 0)
                {
                    isLast = true;
                    _postPhaseAction?.Invoke(this);
                    _remaining = _participantCount;
                    _currentPhase++;
                }
            }
            finally { _lock.Exit(); }

            if (!isLast)
            {
                while (Volatile.Read(ref _currentPhase) == myPhase) Thread.Yield();
            }
        }

        public void Dispose() { }
    }

    /// <summary>线程本地存储（对齐 System.Threading.ThreadLocal&lt;T&gt;，按 OS ThreadId 映射，零 GC、全 ARC 托管）。</summary>
    public class ThreadLocal<T> : IDisposable
    {
        private readonly Func<T> _valueFactory;
        private readonly ConcurrentDictionary<int, T> _map = new ConcurrentDictionary<int, T>();

        public ThreadLocal() : this(null) { }
        public ThreadLocal(Func<T> valueFactory) { _valueFactory = valueFactory; }

        public bool IsValueCreated => _map.ContainsKey(Thread.CurrentThreadId);

        public T Value
        {
            get
            {
                int tid = Thread.CurrentThreadId;
                if (_map.TryGetValue(tid, out T existing)) return existing;
                T created = _valueFactory != null ? _valueFactory() : default(T);
                _map[tid] = created;
                return created;
            }
            set => _map[Thread.CurrentThreadId] = value;
        }

        public void Dispose() => _map.Clear();
    }

    public delegate void TimerCallback();

    /// <summary>基于后台原生线程的定时器（对齐 System.Threading.Timer 核心能力，支持一次性与周期触发，ARC 确定性销毁）。</summary>
    public sealed class Timer : IDisposable
    {
        private readonly TimerCallback _callback;
        private int _dueTimeMs;
        private int _periodMs;
        private int _disposed;
        private Thread _worker;

        public Timer(TimerCallback callback, int dueTime, int period)
        {
            _callback = callback ?? throw new ArgumentNullException("callback");
            _dueTimeMs = dueTime;
            _periodMs = period;
            if (dueTime >= 0)
            {
                _worker = new Thread(RunLoop);
                _worker.IsBackground = true;
                _worker.Start();
            }
        }

        public Timer(TimerCallback callback, TimeSpan dueTime, TimeSpan period)
            : this(callback, (int)dueTime.TotalMilliseconds, (int)period.TotalMilliseconds) { }

        private void RunLoop()
        {
            if (_dueTimeMs > 0) SleepInterruptible(_dueTimeMs);
            while (Volatile.Read(ref _disposed) == 0)
            {
                _callback();
                int p = Volatile.Read(ref _periodMs);
                if (p <= 0) break;
                SleepInterruptible(p);
            }
        }

        private void SleepInterruptible(int ms)
        {
            long end = Environment.TickCount64 + ms;
            while (Volatile.Read(ref _disposed) == 0)
            {
                long rem = end - Environment.TickCount64;
                if (rem <= 0) break;
                Thread.Sleep(rem > 10 ? 10 : (int)rem);
            }
        }

        public bool Change(int dueTime, int period)
        {
            Volatile.Write(ref _dueTimeMs, dueTime);
            Volatile.Write(ref _periodMs, period);
            return Volatile.Read(ref _disposed) == 0;
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0 && _worker != null)
            {
                _worker.Join();
                _worker = null;
            }
        }
    }
}
