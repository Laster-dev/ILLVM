using System.Collections.Concurrent;
using System.Collections.Generic;

namespace System.Threading
{
    public enum LockRecursionPolicy
    {
        NoRecursion = 0,
        SupportsRecursion = 1
    }

    /// <summary>读写锁（对齐 System.Threading.ReaderWriterLockSlim，事件唤醒零自旋，零 GC、全 ARC 托管）。</summary>
    public class ReaderWriterLockSlim : IDisposable
    {
        private readonly Lock _stateLock = new Lock();
        private readonly ManualResetEventSlim _stateChanged = new ManualResetEventSlim(false);
        private readonly LockRecursionPolicy _policy;
        private int _readers;
        private int _upgradeableThreadId;
        private int _upgradeableRecursion;
        private int _writerThreadId;
        private int _writerRecursion;
        private bool _disposed;

        public ReaderWriterLockSlim() : this(LockRecursionPolicy.NoRecursion) { }
        public ReaderWriterLockSlim(LockRecursionPolicy recursionPolicy) { _policy = recursionPolicy; }

        public LockRecursionPolicy RecursionPolicy => _policy;
        public int CurrentReadCount { get { _stateLock.Enter(); try { return _readers; } finally { _stateLock.Exit(); } } }
        public bool IsReadLockHeld { get { _stateLock.Enter(); try { return _readers > 0 && _writerThreadId != Thread.CurrentThreadId; } finally { _stateLock.Exit(); } } }
        public bool IsWriteLockHeld { get { _stateLock.Enter(); try { return _writerThreadId == Thread.CurrentThreadId; } finally { _stateLock.Exit(); } } }
        public bool IsUpgradeableReadLockHeld { get { _stateLock.Enter(); try { return _upgradeableThreadId == Thread.CurrentThreadId; } finally { _stateLock.Exit(); } } }
        public int RecursiveReadCount => IsReadLockHeld ? 1 : 0;
        public int RecursiveUpgradeCount { get { _stateLock.Enter(); try { return _upgradeableThreadId == Thread.CurrentThreadId ? _upgradeableRecursion : 0; } finally { _stateLock.Exit(); } } }
        public int RecursiveWriteCount { get { _stateLock.Enter(); try { return _writerThreadId == Thread.CurrentThreadId ? _writerRecursion : 0; } finally { _stateLock.Exit(); } } }
        public int WaitingReadCount => 0;
        public int WaitingUpgradeCount => 0;
        public int WaitingWriteCount => 0;

        public void EnterReadLock() => TryEnterReadLock(-1);

        public bool TryEnterReadLock(int millisecondsTimeout)
        {
            if (millisecondsTimeout < -1) throw new ArgumentOutOfRangeException("millisecondsTimeout");
            int tid = Thread.CurrentThreadId;
            long deadline = millisecondsTimeout < 0 ? long.MaxValue : (Environment.TickCount64 + millisecondsTimeout);
            while (true)
            {
                _stateLock.Enter();
                try
                {
                    if (_disposed) throw new ObjectDisposedException("ReaderWriterLockSlim");
                    if (_writerThreadId == 0 || _writerThreadId == tid)
                    {
                        _readers++;
                        return true;
                    }
                    _stateChanged.Reset();
                }
                finally { _stateLock.Exit(); }
                if (millisecondsTimeout == 0) return false;
                if (millisecondsTimeout < 0)
                {
                    _stateChanged.Wait();
                }
                else
                {
                    long rem = deadline - Environment.TickCount64;
                    if (rem <= 0) return false;
                    _stateChanged.Wait((int)(rem > int.MaxValue ? int.MaxValue : rem));
                }
            }
        }

        public bool TryEnterReadLock(TimeSpan timeout) => TryEnterReadLock((int)timeout.TotalMilliseconds);

        public void ExitReadLock()
        {
            bool notify = false;
            _stateLock.Enter();
            try
            {
                if (_readers <= 0) throw new InvalidOperationException("Read lock is not held.");
                _readers--;
                notify = (_readers == 0);
            }
            finally { _stateLock.Exit(); }
            if (notify) _stateChanged.Set();
        }

        public void EnterUpgradeableReadLock() => TryEnterUpgradeableReadLock(-1);

        public bool TryEnterUpgradeableReadLock(int millisecondsTimeout)
        {
            if (millisecondsTimeout < -1) throw new ArgumentOutOfRangeException("millisecondsTimeout");
            int tid = Thread.CurrentThreadId;
            long deadline = millisecondsTimeout < 0 ? long.MaxValue : (Environment.TickCount64 + millisecondsTimeout);
            while (true)
            {
                _stateLock.Enter();
                try
                {
                    if (_disposed) throw new ObjectDisposedException("ReaderWriterLockSlim");
                    if (_upgradeableThreadId == tid)
                    {
                        if (_policy == LockRecursionPolicy.NoRecursion)
                            throw new InvalidOperationException("Recursive upgradeable read lock acquisitions not allowed.");
                        _upgradeableRecursion++;
                        return true;
                    }
                    if (_writerThreadId == tid)
                    {
                        if (_policy == LockRecursionPolicy.NoRecursion)
                            throw new InvalidOperationException("Recursive upgradeable read lock acquisitions not allowed while holding write lock.");
                        if (_upgradeableThreadId == 0)
                        {
                            _upgradeableThreadId = tid;
                            _upgradeableRecursion = 1;
                            return true;
                        }
                    }
                    else if (_writerThreadId == 0 && _upgradeableThreadId == 0)
                    {
                        _upgradeableThreadId = tid;
                        _upgradeableRecursion = 1;
                        return true;
                    }
                    _stateChanged.Reset();
                }
                finally { _stateLock.Exit(); }
                if (millisecondsTimeout == 0) return false;
                if (millisecondsTimeout < 0)
                {
                    _stateChanged.Wait();
                }
                else
                {
                    long rem = deadline - Environment.TickCount64;
                    if (rem <= 0) return false;
                    _stateChanged.Wait((int)(rem > int.MaxValue ? int.MaxValue : rem));
                }
            }
        }

        public bool TryEnterUpgradeableReadLock(TimeSpan timeout) => TryEnterUpgradeableReadLock((int)timeout.TotalMilliseconds);

        public void ExitUpgradeableReadLock()
        {
            int tid = Thread.CurrentThreadId;
            bool notify = false;
            _stateLock.Enter();
            try
            {
                if (_upgradeableThreadId != tid) throw new InvalidOperationException("Upgradeable read lock is not held by current thread.");
                if (_writerThreadId == tid && _upgradeableRecursion == 1)
                    throw new InvalidOperationException("Cannot exit upgradeable read lock while write lock is held.");
                _upgradeableRecursion--;
                if (_upgradeableRecursion == 0)
                {
                    _upgradeableThreadId = 0;
                    notify = true;
                }
            }
            finally { _stateLock.Exit(); }
            if (notify) _stateChanged.Set();
        }

        public void EnterWriteLock() => TryEnterWriteLock(-1);

        public bool TryEnterWriteLock(int millisecondsTimeout)
        {
            if (millisecondsTimeout < -1) throw new ArgumentOutOfRangeException("millisecondsTimeout");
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
                    if (_writerThreadId == 0 && _readers == 0 && (_upgradeableThreadId == 0 || _upgradeableThreadId == tid))
                    {
                        _writerThreadId = tid;
                        _writerRecursion = 1;
                        return true;
                    }
                    _stateChanged.Reset();
                }
                finally { _stateLock.Exit(); }
                if (millisecondsTimeout == 0) return false;
                if (millisecondsTimeout < 0)
                {
                    _stateChanged.Wait();
                }
                else
                {
                    long rem = deadline - Environment.TickCount64;
                    if (rem <= 0) return false;
                    _stateChanged.Wait((int)(rem > int.MaxValue ? int.MaxValue : rem));
                }
            }
        }

        public bool TryEnterWriteLock(TimeSpan timeout) => TryEnterWriteLock((int)timeout.TotalMilliseconds);

        public void ExitWriteLock()
        {
            bool notify = false;
            _stateLock.Enter();
            try
            {
                if (_writerThreadId != Thread.CurrentThreadId) throw new InvalidOperationException("Write lock is not held by current thread.");
                _writerRecursion--;
                if (_writerRecursion == 0)
                {
                    _writerThreadId = 0;
                    notify = true;
                }
            }
            finally { _stateLock.Exit(); }
            if (notify) _stateChanged.Set();
        }

        public void Dispose()
        {
            _disposed = true;
            _stateChanged.Set();
            _stateChanged.Dispose();
        }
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
        public WaitHandle WaitHandle => _event.WaitHandle;

        public void AddCount() => AddCount(1);
        public void AddCount(int signalCount)
        {
            if (signalCount <= 0) throw new ArgumentOutOfRangeException("signalCount");
            if (!TryAddCount(signalCount)) throw new InvalidOperationException("CountdownEvent is already set.");
        }

        public bool TryAddCount() => TryAddCount(1);
        public bool TryAddCount(int signalCount)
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
        public bool Wait(int millisecondsTimeout, CancellationToken cancellationToken) => _event.Wait(millisecondsTimeout, cancellationToken);
        public bool Wait(TimeSpan timeout) => _event.Wait(timeout);
        public bool Wait(TimeSpan timeout, CancellationToken cancellationToken) => _event.Wait(timeout, cancellationToken);
        public void Wait(CancellationToken cancellationToken) => _event.Wait(cancellationToken);

        public void Dispose() => _event.Dispose();
    }

    /// <summary>多阶段线程屏障（对齐 System.Threading.Barrier，支持动态增减参与者，零 GC、全 ARC 托管）。</summary>
    public class Barrier : IDisposable
    {
        private readonly Lock _lock = new Lock();
        private readonly Action<Barrier> _postPhaseAction;
        private int _participantCount;
        private int _remaining;
        private long _currentPhase;
        private bool _inPostPhaseAction;
        private bool _disposed;

        public Barrier(int participantCount) : this(participantCount, null) { }
        public Barrier(int participantCount, Action<Barrier> postPhaseAction)
        {
            if (participantCount < 0) throw new ArgumentOutOfRangeException("participantCount");
            _participantCount = participantCount;
            _remaining = participantCount;
            _postPhaseAction = postPhaseAction;
        }

        public int ParticipantCount => Volatile.Read(ref _participantCount);
        public int ParticipantsRemaining => Volatile.Read(ref _remaining);
        public long CurrentPhaseNumber => Volatile.Read(ref _currentPhase);

        public long AddParticipant() => AddParticipants(1);

        public long AddParticipants(int participantCount)
        {
            if (participantCount <= 0) throw new ArgumentOutOfRangeException("participantCount");
            _lock.Enter();
            try
            {
                if (_disposed) throw new ObjectDisposedException("Barrier");
                if (_inPostPhaseAction) throw new InvalidOperationException("Cannot add participants during post-phase action.");
                if ((long)_participantCount + participantCount > short.MaxValue)
                    throw new ArgumentOutOfRangeException("participantCount");
                _participantCount += participantCount;
                _remaining += participantCount;
                return _currentPhase;
            }
            finally { _lock.Exit(); }
        }

        public void RemoveParticipant() => RemoveParticipants(1);

        public void RemoveParticipants(int participantCount)
        {
            if (participantCount <= 0) throw new ArgumentOutOfRangeException("participantCount");
            _lock.Enter();
            try
            {
                if (_disposed) throw new ObjectDisposedException("Barrier");
                if (_inPostPhaseAction) throw new InvalidOperationException("Cannot remove participants during post-phase action.");
                if (participantCount > _participantCount)
                    throw new ArgumentOutOfRangeException("participantCount");
                if (_remaining < participantCount)
                    throw new InvalidOperationException("Cannot remove participants that have already signaled for the current phase.");
                _participantCount -= participantCount;
                _remaining -= participantCount;
                if (_remaining == 0 && _participantCount > 0)
                {
                    _inPostPhaseAction = true;
                    try { _postPhaseAction?.Invoke(this); }
                    finally { _inPostPhaseAction = false; }
                    _remaining = _participantCount;
                    _currentPhase++;
                }
            }
            finally { _lock.Exit(); }
        }

        public void SignalAndWait() => SignalAndWait(-1, CancellationToken.None);
        public void SignalAndWait(CancellationToken cancellationToken) => SignalAndWait(-1, cancellationToken);
        public bool SignalAndWait(TimeSpan timeout) => SignalAndWait((int)timeout.TotalMilliseconds, CancellationToken.None);
        public bool SignalAndWait(TimeSpan timeout, CancellationToken cancellationToken) => SignalAndWait((int)timeout.TotalMilliseconds, cancellationToken);
        public bool SignalAndWait(int millisecondsTimeout) => SignalAndWait(millisecondsTimeout, CancellationToken.None);

        private System.Threading.Tasks.TaskCompletionSource _phaseTcs = new System.Threading.Tasks.TaskCompletionSource();

        public bool SignalAndWait(int millisecondsTimeout, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (millisecondsTimeout < -1) throw new ArgumentOutOfRangeException("millisecondsTimeout");
            System.Threading.Tasks.TaskCompletionSource toComplete = null;
            System.Threading.Tasks.Task waitTask = null;
            bool isLast = false;
            _lock.Enter();
            try
            {
                if (_disposed) throw new ObjectDisposedException("Barrier");
                if (_participantCount == 0) throw new InvalidOperationException("The barrier has no registered participants.");
                waitTask = _phaseTcs.Task;
                _remaining--;
                if (_remaining == 0)
                {
                    isLast = true;
                    _inPostPhaseAction = true;
                    try { _postPhaseAction?.Invoke(this); }
                    finally { _inPostPhaseAction = false; }
                    _remaining = _participantCount;
                    _currentPhase++;
                    toComplete = _phaseTcs;
                    _phaseTcs = new System.Threading.Tasks.TaskCompletionSource();
                }
            }
            finally { _lock.Exit(); }

            if (isLast)
            {
                toComplete.TrySetResult();
                return true;
            }

            if (millisecondsTimeout < 0 && !cancellationToken.CanBeCanceled)
            {
                waitTask.Wait();
                return true;
            }
            return waitTask.Wait(millisecondsTimeout, cancellationToken);
        }

        public void Dispose()
        {
            _lock.Enter();
            try { _disposed = true; }
            finally { _lock.Exit(); }
        }
    }

    /// <summary>线程本地存储（对齐 System.Threading.ThreadLocal&lt;T&gt;，按 OS ThreadId 映射，零 GC、全 ARC 托管）。</summary>
    public class ThreadLocal<T> : IDisposable
    {
        private readonly Func<T> _valueFactory;
        private readonly ConcurrentDictionary<int, T> _map = new ConcurrentDictionary<int, T>();

        public ThreadLocal() : this(null, false) { }
        public ThreadLocal(bool trackAllValues) : this(null, trackAllValues) { }
        public ThreadLocal(Func<T> valueFactory) : this(valueFactory, false) { }
        public ThreadLocal(Func<T> valueFactory, bool trackAllValues) { _valueFactory = valueFactory; _ = trackAllValues; }

        public bool IsValueCreated => _map.ContainsKey(Thread.CurrentThreadId);

        public IList<T> Values => new List<T>(_map.Values);

        public override string ToString() => IsValueCreated ? (Value != null ? Value.ToString() : string.Empty) : string.Empty;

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

    public delegate void TimerCallback(object state);

    /// <summary>基于后台原生线程的定时器（对齐 System.Threading.Timer 核心能力，支持一次性与周期触发，ARC 确定性销毁）。</summary>
    public sealed partial class Timer : IDisposable
    {
        private const long MaxSupportedTimeout = 0xfffffffe;
        private static long s_activeCount;

        private TimerCallback _callback;
        private object _state;
        private readonly Lock _sync = new Lock();
        private long _dueTimeMs;
        private long _periodMs;
        private int _changeVersion;
        private int _disposed;

        public Timer(TimerCallback callback, int dueTime, int period)
            : this(callback, null, (long)dueTime, (long)period) { }

        public Timer(TimerCallback callback, TimeSpan dueTime, TimeSpan period)
            : this(callback, null, (long)dueTime.TotalMilliseconds, (long)period.TotalMilliseconds) { }

        private void StartWorkerIfNeededLocked()
        {
            if (_disposed != 0 || _dueTimeMs < 0)
                return;
            int expectedVer = _changeVersion;
            int delayMs = _dueTimeMs > int.MaxValue ? int.MaxValue : (int)_dueTimeMs;
            ScheduleTick(delayMs, expectedVer);
        }

        private void ScheduleTick(int delayMs, int expectedVer)
        {
            var weakSelf = new WeakReference<Timer>(this);
            System.Threading.Tasks.AsyncRuntimeNative.ScheduleTimer(delayMs, () =>
            {
                if (weakSelf.TryGetTarget(out Timer self))
                    self.OnTimerFired(expectedVer);
            });
        }

        private void OnTimerFired(int expectedVer)
        {
            TimerCallback cb;
            object st;
            _sync.Enter();
            try
            {
                if (_disposed != 0 || _changeVersion != expectedVer) return;
                cb = _callback;
                st = _state;
            }
            finally { _sync.Exit(); }

            if (cb != null) cb(st);

            int nextDelay = -1;
            _sync.Enter();
            try
            {
                if (_disposed != 0 || _changeVersion != expectedVer) return;
                if (_periodMs < 0)
                {
                    _dueTimeMs = -1;
                    return;
                }
                _dueTimeMs = _periodMs;
                nextDelay = _periodMs > int.MaxValue ? int.MaxValue : (int)_periodMs;
            }
            finally { _sync.Exit(); }

            if (nextDelay >= 0)
                ScheduleTick(nextDelay, expectedVer);
        }

        public bool Change(int dueTime, int period)
            => Change((long)dueTime, (long)period);

        private bool DisposeCore()
        {
            _sync.Enter();
            try
            {
                if (_disposed != 0) return false;
                _disposed = 1;
                _changeVersion++;
                _callback = null;
                _state = null;
            }
            finally { _sync.Exit(); }

            Interlocked.Decrement(ref s_activeCount);
            return true;
        }

        public void Dispose()
        {
            DisposeCore();
        }
    }

    /// <summary>周期性节拍定时器（对齐 .NET 11 System.Threading.PeriodicTimer，支持动态调整 Period 与 CancellationToken，零 GC、零原生句柄泄漏）。</summary>
    public sealed partial class PeriodicTimer : IDisposable
    {
        private long _periodTicks;
        private long _lastTickMs;
        private int _waiting;
        private int _disposed;

        public PeriodicTimer(TimeSpan period)
        {
            ValidatePeriod(period, "period");
            _periodTicks = period.Ticks;
            _lastTickMs = Environment.TickCount64;
        }

        private static void ValidatePeriod(TimeSpan period, string paramName)
        {
            if (period <= TimeSpan.Zero || period.TotalMilliseconds > int.MaxValue)
                throw new ArgumentOutOfRangeException(paramName);
        }

        public TimeSpan Period
        {
            get => new TimeSpan(Volatile.Read(ref _periodTicks));
            set
            {
                ValidatePeriod(value, "value");
                Volatile.Write(ref _periodTicks, value.Ticks);
            }
        }

        public bool WaitForNextTick(CancellationToken cancellationToken = default)
            => WaitForNextTickAsync(cancellationToken).AsTask().GetAwaiter().GetResult();

        public void Dispose()
        {
            Volatile.Write(ref _disposed, 1);
        }
    }
}
