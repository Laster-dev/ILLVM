using System.Runtime.InteropServices;

namespace System
{
    /// <summary>在线程正在执行的操作被取消时引发的异常。</summary>
    public class OperationCanceledException : SystemException
    {
        public OperationCanceledException() : base("The operation was canceled.") { }
        public OperationCanceledException(string message) : base(message) { }
    }

    /// <summary>为时间获取提供抽象基类（对齐 .NET 11 System.TimeProvider）。</summary>
    public abstract class TimeProvider
    {
        public virtual DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow;
        public virtual long GetTimestamp() => Diagnostics.Stopwatch.GetTimestamp();
        public virtual long TimestampFrequency => Diagnostics.Stopwatch.Frequency;
    }
}

namespace System.Threading
{
    /// <summary>封装等待对共享资源的独占访问的操作系统特定对象（基于 Win32 WaitForSingleObject）。</summary>
    public abstract class WaitHandle : IDisposable
    {
        protected IntPtr Handle;
        private bool _disposed;

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_sync_wait")]
        internal static extern bool NativeWait(IntPtr handle, int timeoutMs);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_sync_close")]
        internal static extern void NativeClose(IntPtr handle);

        public virtual bool WaitOne() => NativeWait(Handle, -1);
        public virtual bool WaitOne(int millisecondsTimeout) => NativeWait(Handle, millisecondsTimeout);
        public virtual bool WaitOne(TimeSpan timeout) => NativeWait(Handle, (int)timeout.TotalMilliseconds);

        public virtual void Close() => Dispose();

        ~WaitHandle() => Dispose();

        public virtual void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                if ((nint)Handle != (nint)0)
                {
                    NativeClose(Handle);
                    Handle = default;
                }
            }
        }
    }

    /// <summary>表示线程同步事件（Win32 CreateEventA）。</summary>
    public class EventWaitHandle : WaitHandle
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_event_create")]
        private static extern IntPtr NativeCreate(bool manualReset, bool initialState);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_event_set")]
        private static extern bool NativeSet(IntPtr handle);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_event_reset")]
        private static extern bool NativeReset(IntPtr handle);

        internal EventWaitHandle(bool initialState, bool manualReset)
        {
            Handle = NativeCreate(manualReset, initialState);
        }

        public bool Set() => NativeSet(Handle);
        public bool Reset() => NativeReset(Handle);
    }

    /// <summary>通知一个或多个正在等待的线程已发生事件（手动重置）。</summary>
    public sealed class ManualResetEvent : EventWaitHandle
    {
        public ManualResetEvent(bool initialState) : base(initialState, manualReset: true) { }
    }

    /// <summary>通知一个正在等待的线程已发生事件（自动重置）。</summary>
    public sealed class AutoResetEvent : EventWaitHandle
    {
        public AutoResetEvent(bool initialState) : base(initialState, manualReset: false) { }
    }

    /// <summary>轻量级手动重置事件（100% 对齐 .NET 11 ManualResetEventSlim）。</summary>
    public sealed class ManualResetEventSlim : IDisposable
    {
        private readonly ManualResetEvent _ev;
        private readonly int _spinCount;
        private int _isSet;

        public ManualResetEventSlim() : this(false, 10) { }
        public ManualResetEventSlim(bool initialState) : this(initialState, 10) { }
        public ManualResetEventSlim(bool initialState, int spinCount)
        {
            if (spinCount < 0) throw new ArgumentOutOfRangeException("spinCount");
            _ev = new ManualResetEvent(initialState);
            _spinCount = spinCount;
            _isSet = initialState ? 1 : 0;
        }

        public bool IsSet => Volatile.Read(ref _isSet) != 0;
        public int SpinCount => _spinCount;
        public WaitHandle WaitHandle => _ev;

        public void Set()
        {
            Volatile.Write(ref _isSet, 1);
            _ev.Set();
        }

        public void Reset()
        {
            Volatile.Write(ref _isSet, 0);
            _ev.Reset();
        }

        public void Wait() => Wait(-1, CancellationToken.None);
        public void Wait(CancellationToken cancellationToken) => Wait(-1, cancellationToken);
        public bool Wait(TimeSpan timeout) => Wait((int)timeout.TotalMilliseconds, CancellationToken.None);
        public bool Wait(TimeSpan timeout, CancellationToken cancellationToken) => Wait((int)timeout.TotalMilliseconds, cancellationToken);
        public bool Wait(int millisecondsTimeout) => Wait(millisecondsTimeout, CancellationToken.None);

        public bool Wait(int millisecondsTimeout, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (IsSet) return true;
            return _ev.WaitOne(millisecondsTimeout);
        }

        public void Dispose() => _ev.Dispose();
    }

    /// <summary>操作系统互斥体同步原语（Win32 CreateMutexA / ReleaseMutex）。</summary>
    public sealed class Mutex : WaitHandle
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_mutex_create")]
        private static extern IntPtr NativeCreate(bool initialOwner);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_mutex_release")]
        private static extern bool NativeRelease(IntPtr handle);

        public Mutex() : this(false) { }

        public Mutex(bool initiallyOwned)
        {
            Handle = NativeCreate(initiallyOwned);
        }

        public void ReleaseMutex()
        {
            if (!NativeRelease(Handle))
                throw new InvalidOperationException("Failed to release mutex.");
        }
    }

    /// <summary>限制可同时访问某一资源的线程数（Win32 CreateSemaphoreA / ReleaseSemaphore）。</summary>
    public sealed class Semaphore : WaitHandle
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_semaphore_create")]
        private static extern IntPtr NativeCreate(int initialCount, int maximumCount);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_semaphore_release")]
        private static extern int NativeRelease(IntPtr handle, int releaseCount);

        public Semaphore(int initialCount, int maximumCount)
        {
            if (initialCount < 0 || maximumCount < 1 || initialCount > maximumCount)
                throw new ArgumentOutOfRangeException("initialCount");
            Handle = NativeCreate(initialCount, maximumCount);
        }

        public int Release() => Release(1);

        public int Release(int releaseCount)
        {
            int prev = NativeRelease(Handle, releaseCount);
            if (prev < 0) throw new InvalidOperationException("Semaphore release exceeded maximum count.");
            return prev;
        }
    }

    /// <summary>轻量级信号量（支持 CurrentCount、Wait 超时与 Release）。</summary>
    public sealed class SemaphoreSlim : IDisposable
    {
        private readonly Semaphore _sem;
        private int _count;

        public SemaphoreSlim(int initialCount) : this(initialCount, int.MaxValue) { }

        public SemaphoreSlim(int initialCount, int maxCount)
        {
            _sem = new Semaphore(initialCount, maxCount);
            _count = initialCount;
        }

        public int CurrentCount => Volatile.Read(ref _count);
        public WaitHandle AvailableWaitHandle => _sem;

        public void Wait() => Wait(-1, CancellationToken.None);
        public void Wait(CancellationToken cancellationToken) => Wait(-1, cancellationToken);
        public bool Wait(TimeSpan timeout) => Wait((int)timeout.TotalMilliseconds, CancellationToken.None);
        public bool Wait(TimeSpan timeout, CancellationToken cancellationToken) => Wait((int)timeout.TotalMilliseconds, cancellationToken);
        public bool Wait(int millisecondsTimeout) => Wait(millisecondsTimeout, CancellationToken.None);

        public bool Wait(int millisecondsTimeout, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!_sem.WaitOne(millisecondsTimeout)) return false;
            Interlocked.Decrement(ref _count);
            return true;
        }

        public System.Threading.Tasks.Task WaitAsync() => WaitAsync(-1, CancellationToken.None);
        public System.Threading.Tasks.Task WaitAsync(CancellationToken cancellationToken) => WaitAsync(-1, cancellationToken);
        public System.Threading.Tasks.Task<bool> WaitAsync(TimeSpan timeout) => WaitAsync((int)timeout.TotalMilliseconds, CancellationToken.None);
        public System.Threading.Tasks.Task<bool> WaitAsync(TimeSpan timeout, CancellationToken cancellationToken) => WaitAsync((int)timeout.TotalMilliseconds, cancellationToken);
        public System.Threading.Tasks.Task<bool> WaitAsync(int millisecondsTimeout) => WaitAsync(millisecondsTimeout, CancellationToken.None);
        public System.Threading.Tasks.Task<bool> WaitAsync(int millisecondsTimeout, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
                return System.Threading.Tasks.Task.FromCanceled<bool>(cancellationToken);
            if (Wait(0))
                return System.Threading.Tasks.Task.FromResult(true);
            return System.Threading.Tasks.Task.Run(() => Wait(millisecondsTimeout, cancellationToken), cancellationToken);
        }

        public int Release() => Release(1);

        public int Release(int releaseCount)
        {
            int prev = _sem.Release(releaseCount);
            Interlocked.Add(ref _count, releaseCount);
            return prev;
        }

        public void Dispose() => _sem.Dispose();
    }

    /// <summary>表示向 CancellationToken 注册的回调句柄。</summary>
    public readonly struct CancellationTokenRegistration : IDisposable, IEquatable<CancellationTokenRegistration>
    {
        private readonly CancellationTokenSource _source;
        internal CancellationTokenRegistration(CancellationTokenSource source) { _source = source; }
        public CancellationToken Token => _source != null ? _source.Token : CancellationToken.None;
        public bool Unregister() => false;
        public void Dispose() { }
        public bool Equals(CancellationTokenRegistration other) => _source == other._source;
        public override int GetHashCode() => 0;
        public static bool operator ==(CancellationTokenRegistration left, CancellationTokenRegistration right) => left.Equals(right);
        public static bool operator !=(CancellationTokenRegistration left, CancellationTokenRegistration right) => !left.Equals(right);
    }

    /// <summary>传播有关应取消操作的通知（值类型句柄，由 ARC 管理底层 CancellationTokenSource）。</summary>
    public readonly struct CancellationToken : IEquatable<CancellationToken>
    {
        private readonly CancellationTokenSource _source;
        private readonly bool _alwaysCanceled;

        public static CancellationToken None => default;

        public CancellationToken(bool canceled)
        {
            _source = null;
            _alwaysCanceled = canceled;
        }

        internal CancellationToken(CancellationTokenSource source)
        {
            _source = source;
            _alwaysCanceled = false;
        }

        public bool CanBeCanceled => _alwaysCanceled || _source != null;
        public bool IsCancellationRequested => _alwaysCanceled || (_source != null && _source.IsCancellationRequested);
        public WaitHandle WaitHandle => _source != null ? _source.WaitHandle : new ManualResetEvent(_alwaysCanceled);

        public CancellationTokenRegistration Register(Action callback) => Register(callback, useSynchronizationContext: false);
        public CancellationTokenRegistration Register(Action callback, bool useSynchronizationContext)
        {
            if (callback == null) throw new ArgumentNullException("callback");
            if (IsCancellationRequested) callback();
            else if (_source != null) _source.RegisterCallback(callback);
            return new CancellationTokenRegistration(_source);
        }

        public void ThrowIfCancellationRequested()
        {
            if (IsCancellationRequested)
                throw new OperationCanceledException();
        }

        public bool Equals(CancellationToken other) => _source == other._source && _alwaysCanceled == other._alwaysCanceled;
        public override int GetHashCode() => _alwaysCanceled ? 1 : 0;
        public static bool operator ==(CancellationToken left, CancellationToken right) => left.Equals(right);
        public static bool operator !=(CancellationToken left, CancellationToken right) => !left.Equals(right);
    }

    /// <summary>向 CancellationToken 发出应取消的通知（支持线程安全 Cancel、CancelAfter 与回调注册）。</summary>
    public sealed class CancellationTokenSource : IDisposable
    {
        private int _canceled;
        private Action _callback;
        private ManualResetEvent _waitHandle;

        public CancellationTokenSource() { }
        public CancellationTokenSource(int millisecondsDelay) { CancelAfter(millisecondsDelay); }
        public CancellationTokenSource(TimeSpan delay) { CancelAfter(delay); }
        public CancellationTokenSource(TimeSpan delay, TimeProvider timeProvider) { CancelAfter(delay); }

        public bool IsCancellationRequested => Volatile.Read(ref _canceled) != 0;
        public CancellationToken Token => new CancellationToken(this);

        internal WaitHandle WaitHandle
        {
            get
            {
                if (_waitHandle == null) _waitHandle = new ManualResetEvent(IsCancellationRequested);
                return _waitHandle;
            }
        }

        public void Cancel() => Cancel(throwOnFirstException: false);

        public void Cancel(bool throwOnFirstException)
        {
            if (Interlocked.Exchange(ref _canceled, 1) == 0)
            {
                _waitHandle?.Set();
                var cb = _callback;
                if (cb != null) cb();
            }
        }

        public void CancelAfter(int millisecondsDelay)
        {
            if (millisecondsDelay < -1) throw new ArgumentOutOfRangeException("millisecondsDelay");
            if (millisecondsDelay == 0) Cancel();
            else if (millisecondsDelay > 0)
            {
                var weakSelf = new WeakReference<CancellationTokenSource>(this);
                System.Threading.Tasks.AsyncRuntimeNative.ScheduleTimer(millisecondsDelay, () =>
                {
                    if (weakSelf.TryGetTarget(out CancellationTokenSource self))
                        self.Cancel();
                });
            }
        }

        public void CancelAfter(TimeSpan delay) => CancelAfter((int)delay.TotalMilliseconds);

        public bool TryReset()
        {
            if (IsCancellationRequested) return false;
            _callback = null;
            return true;
        }

        public static CancellationTokenSource CreateLinkedTokenSource(CancellationToken token)
            => CreateLinkedTokenSource(new CancellationToken[] { token });

        public static CancellationTokenSource CreateLinkedTokenSource(CancellationToken token1, CancellationToken token2)
            => CreateLinkedTokenSource(new CancellationToken[] { token1, token2 });

        public static CancellationTokenSource CreateLinkedTokenSource(params CancellationToken[] tokens)
            => CreateLinkedTokenSource((ReadOnlySpan<CancellationToken>)tokens);

        public static CancellationTokenSource CreateLinkedTokenSource(params ReadOnlySpan<CancellationToken> tokens)
        {
            var linked = new CancellationTokenSource();
            for (int i = 0; i < tokens.Length; i++)
            {
                if (tokens[i].IsCancellationRequested) { linked.Cancel(); break; }
            }
            return linked;
        }

        public void RegisterCallback(Action callback)
        {
            if (callback == null) return;
            if (IsCancellationRequested) callback();
            else _callback = callback;
        }

        public void Dispose()
        {
            _callback = null;
            if (_waitHandle != null)
            {
                _waitHandle.Dispose();
                _waitHandle = null;
            }
        }
    }
}
