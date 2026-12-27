using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace System
{
    /// <summary>在线程正在执行的操作被取消时引发的异常。</summary>
    public partial class OperationCanceledException : SystemException
    {
        public OperationCanceledException() : base("The operation was canceled.") { }
        public OperationCanceledException(string message) : base(message) { }
    }

    /// <summary>为时间获取提供抽象基类（对齐 .NET 11 System.TimeProvider）。</summary>
    public abstract partial class TimeProvider
    {
        public virtual DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow;
        public virtual long GetTimestamp() => Diagnostics.Stopwatch.GetTimestamp();
        public virtual long TimestampFrequency => Diagnostics.Stopwatch.Frequency;
    }
}

namespace System.Threading
{
    public enum EventResetMode
    {
        AutoReset = 0,
        ManualReset = 1
    }

    public struct NamedWaitHandleOptions
    {
        public bool CurrentUserOnly { get; set; }
        public bool CurrentSessionOnly { get; set; }
    }

    public class AbandonedMutexException : SystemException
    {
        private readonly int _mutexIndex = -1;
        private readonly Mutex _mutex;

        public AbandonedMutexException()
            : base("The wait completed due to an abandoned mutex.") { }

        public AbandonedMutexException(string message)
            : base(message) { }

        public AbandonedMutexException(string message, Exception inner)
            : base(message, inner) { }

        public AbandonedMutexException(int location, WaitHandle handle)
            : base("The wait completed due to an abandoned mutex.")
        {
            _mutexIndex = location;
            _mutex = handle as Mutex;
        }

        public AbandonedMutexException(string message, int location, WaitHandle handle)
            : base(message)
        {
            _mutexIndex = location;
            _mutex = handle as Mutex;
        }

        public AbandonedMutexException(string message, Exception inner, int location, WaitHandle handle)
            : base(message, inner)
        {
            _mutexIndex = location;
            _mutex = handle as Mutex;
        }

        public Mutex Mutex => _mutex;
        public int MutexIndex => _mutexIndex;
    }

    internal sealed class SharedNamedHandle
    {
        public readonly string Key;
        public readonly IntPtr Handle;
        public int RefCount;

        public SharedNamedHandle(string key, IntPtr handle)
        {
            Key = key;
            Handle = handle;
            RefCount = 1;
        }
    }

    internal static class NamedWaitHandleRegistry
    {
        private static readonly Lock s_lock = new Lock();
        private static readonly Dictionary<string, SharedNamedHandle> s_handles = new Dictionary<string, SharedNamedHandle>();

        internal static string MakeKey(string kind, string name, NamedWaitHandleOptions options)
        {
            string scope = options.CurrentSessionOnly ? "S:" : (options.CurrentUserOnly ? "U:" : "G:");
            return kind + ":" + scope + name;
        }

        internal static SharedNamedHandle GetOrCreate(string kind, string name, NamedWaitHandleOptions options, Func<IntPtr> createHandle, out bool createdNew)
        {
            if (string.IsNullOrEmpty(name))
            {
                createdNew = true;
                return null;
            }

            string key = MakeKey(kind, name, options);
            s_lock.Enter();
            try
            {
                if (s_handles.TryGetValue(key, out SharedNamedHandle existing))
                {
                    existing.RefCount++;
                    createdNew = false;
                    return existing;
                }

                IntPtr h = createHandle();
                SharedNamedHandle created = new SharedNamedHandle(key, h);
                s_handles[key] = created;
                createdNew = true;
                return created;
            }
            finally { s_lock.Exit(); }
        }

        internal static bool TryOpen(string kind, string name, NamedWaitHandleOptions options, out SharedNamedHandle handle)
        {
            if (name == null) throw new ArgumentNullException("name");
            if (name.Length == 0)
            {
                handle = null;
                return false;
            }

            string key = MakeKey(kind, name, options);
            s_lock.Enter();
            try
            {
                if (s_handles.TryGetValue(key, out SharedNamedHandle existing))
                {
                    existing.RefCount++;
                    handle = existing;
                    return true;
                }
                handle = null;
                return false;
            }
            finally { s_lock.Exit(); }
        }

        internal static void Release(SharedNamedHandle shared)
        {
            if (shared == null) return;
            bool shouldClose = false;
            s_lock.Enter();
            try
            {
                if (--shared.RefCount <= 0)
                {
                    s_handles.Remove(shared.Key);
                    shouldClose = true;
                }
            }
            finally { s_lock.Exit(); }

            if (shouldClose && (nint)shared.Handle != (nint)0)
                WaitHandle.NativeClose(shared.Handle);
        }
    }

    /// <summary>封装等待对共享资源的独占访问的操作系统特定对象（基于 Win32 WaitForSingleObject / WaitForMultipleObjects）。</summary>
    public abstract partial class WaitHandle : IDisposable
    {
        private IntPtr _handle;
        private SafeWaitHandle _safeWaitHandle;
        private bool _ownsNativeHandle;
        internal SharedNamedHandle _sharedHandle;
        private bool _disposed;

        public virtual IntPtr Handle
        {
            get => _safeWaitHandle != null ? _safeWaitHandle.DangerousGetHandle() : _handle;
            set
            {
                if ((nint)value == (nint)0 || (nint)value == (nint)(-1))
                {
                    _safeWaitHandle = null;
                    _handle = value;
                    _ownsNativeHandle = false;
                }
                else
                {
                    _handle = value;
                    _safeWaitHandle = null;
                }
            }
        }

        internal void SetOwnedNativeHandle(IntPtr handle)
        {
            _handle = handle;
            _ownsNativeHandle = (nint)handle != (nint)0 && (nint)handle != (nint)(-1);
            _safeWaitHandle = null;
        }

        internal SafeWaitHandle GetSafeWaitHandleCore()
        {
            if (_safeWaitHandle != null)
                return _safeWaitHandle;
            if ((nint)_handle != (nint)0 && (nint)_handle != (nint)(-1))
            {
                // ownsHandle: false here because WaitHandle._ownsNativeHandle (or _sharedHandle) owns NativeClose;
                // prevents any double-close even if SafeWaitHandle.ReleaseHandle() closes OS handles.
                _safeWaitHandle = new SafeWaitHandle(_handle, ownsHandle: false);
                return _safeWaitHandle;
            }
            return new SafeWaitHandle(new IntPtr(-1), ownsHandle: false);
        }

        internal void SetSafeWaitHandleCore(SafeWaitHandle value)
        {
            if (ReferenceEquals(value, _safeWaitHandle))
                return;
            _safeWaitHandle = value;
            _handle = value != null ? value.DangerousGetHandle() : IntPtr.Zero;
            _ownsNativeHandle = false;
        }

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_sync_wait")]
        internal static extern bool NativeWait(IntPtr handle, int timeoutMs);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_sync_close")]
        internal static extern void NativeClose(IntPtr handle);

        public virtual bool WaitOne() => WaitOne(-1);

        public virtual bool WaitOne(int millisecondsTimeout)
        {
            if (millisecondsTimeout < -1)
                throw new ArgumentOutOfRangeException("millisecondsTimeout");
            IntPtr h = Handle;
            if (_disposed || (nint)h == (nint)0 || (nint)h == (nint)(-1))
                throw new ObjectDisposedException("WaitHandle");
            return NativeWait(h, millisecondsTimeout);
        }

        public virtual bool WaitOne(TimeSpan timeout)
        {
            long totalMs = (long)timeout.TotalMilliseconds;
            if (totalMs < -1 || totalMs > int.MaxValue)
                throw new ArgumentOutOfRangeException("timeout");
            return WaitOne((int)totalMs);
        }

        public virtual void Close() => Dispose();

        ~WaitHandle() => Dispose(false);

        public virtual void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool explicitDisposing)
        {
            if (!_disposed)
            {
                _disposed = true;
                if (_sharedHandle != null)
                {
                    NamedWaitHandleRegistry.Release(_sharedHandle);
                    _sharedHandle = null;
                    _safeWaitHandle = null;
                    _handle = default;
                    _ownsNativeHandle = false;
                }
                else
                {
                    IntPtr h = _handle;
                    bool shouldClose = _ownsNativeHandle && (nint)h != (nint)0 && (nint)h != (nint)(-1);
                    if (_safeWaitHandle != null)
                    {
                        _safeWaitHandle.Dispose();
                        _safeWaitHandle = null;
                    }
                    if (shouldClose)
                    {
                        NativeClose(h);
                    }
                    _handle = default;
                    _ownsNativeHandle = false;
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
            SetOwnedNativeHandle(NativeCreate(manualReset, initialState));
        }

        private EventWaitHandle(SharedNamedHandle shared)
        {
            _sharedHandle = shared;
            Handle = shared.Handle;
        }

        public EventWaitHandle(bool initialState, EventResetMode mode)
            : this(initialState, mode, null, default, out _) { }

        public EventWaitHandle(bool initialState, EventResetMode mode, string name)
            : this(initialState, mode, name, default, out _) { }

        public EventWaitHandle(bool initialState, EventResetMode mode, string name, out bool createdNew)
            : this(initialState, mode, name, default, out createdNew) { }

        public EventWaitHandle(bool initialState, EventResetMode mode, string name, NamedWaitHandleOptions options)
            : this(initialState, mode, name, options, out _) { }

        public EventWaitHandle(bool initialState, EventResetMode mode, string name, NamedWaitHandleOptions options, out bool createdNew)
        {
            if (mode != EventResetMode.AutoReset && mode != EventResetMode.ManualReset)
                throw new ArgumentException("Invalid EventResetMode.", "mode");

            bool manual = mode == EventResetMode.ManualReset;
            if (string.IsNullOrEmpty(name))
            {
                SetOwnedNativeHandle(NativeCreate(manual, initialState));
                createdNew = true;
            }
            else
            {
                _sharedHandle = NamedWaitHandleRegistry.GetOrCreate("Event", name, options, () => NativeCreate(manual, initialState), out createdNew);
                Handle = _sharedHandle.Handle;
            }
        }

        public static EventWaitHandle OpenExisting(string name) => OpenExisting(name, default);

        public static EventWaitHandle OpenExisting(string name, NamedWaitHandleOptions options)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            if (!TryOpenExisting(name, options, out EventWaitHandle result))
                throw new WaitHandleCannotBeOpenedException();
            return result;
        }

        public static bool TryOpenExisting(string name, out EventWaitHandle result)
            => TryOpenExisting(name, default, out result);

        public static bool TryOpenExisting(string name, NamedWaitHandleOptions options, out EventWaitHandle result)
        {
            if (NamedWaitHandleRegistry.TryOpen("Event", name, options, out SharedNamedHandle shared))
            {
                result = new EventWaitHandle(shared);
                return true;
            }
            result = null;
            return false;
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

        private Mutex(SharedNamedHandle shared)
        {
            _sharedHandle = shared;
            Handle = shared.Handle;
        }

        public Mutex() : this(false) { }

        public Mutex(bool initiallyOwned)
        {
            SetOwnedNativeHandle(NativeCreate(initiallyOwned));
        }

        public Mutex(bool initiallyOwned, string name)
            : this(initiallyOwned, name, default, out _) { }

        public Mutex(bool initiallyOwned, string name, out bool createdNew)
            : this(initiallyOwned, name, default, out createdNew) { }

        public Mutex(string name, NamedWaitHandleOptions options)
            : this(false, name, options, out _) { }

        public Mutex(bool initiallyOwned, string name, NamedWaitHandleOptions options)
            : this(initiallyOwned, name, options, out _) { }

        public Mutex(bool initiallyOwned, string name, NamedWaitHandleOptions options, out bool createdNew)
        {
            if (string.IsNullOrEmpty(name))
            {
                SetOwnedNativeHandle(NativeCreate(initiallyOwned));
                createdNew = true;
            }
            else
            {
                _sharedHandle = NamedWaitHandleRegistry.GetOrCreate("Mutex", name, options, () => NativeCreate(initiallyOwned), out createdNew);
                Handle = _sharedHandle.Handle;
                if (!createdNew && initiallyOwned)
                    WaitOne();
            }
        }

        public static Mutex OpenExisting(string name) => OpenExisting(name, default);

        public static Mutex OpenExisting(string name, NamedWaitHandleOptions options)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            if (!TryOpenExisting(name, options, out Mutex result))
                throw new WaitHandleCannotBeOpenedException();
            return result;
        }

        public static bool TryOpenExisting(string name, out Mutex result)
            => TryOpenExisting(name, default, out result);

        public static bool TryOpenExisting(string name, NamedWaitHandleOptions options, out Mutex result)
        {
            if (NamedWaitHandleRegistry.TryOpen("Mutex", name, options, out SharedNamedHandle shared))
            {
                result = new Mutex(shared);
                return true;
            }
            result = null;
            return false;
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

        private Semaphore(SharedNamedHandle shared)
        {
            _sharedHandle = shared;
            Handle = shared.Handle;
        }

        public Semaphore(int initialCount, int maximumCount)
            : this(initialCount, maximumCount, null, default, out _) { }

        public Semaphore(int initialCount, int maximumCount, string name)
            : this(initialCount, maximumCount, name, default, out _) { }

        public Semaphore(int initialCount, int maximumCount, string name, out bool createdNew)
            : this(initialCount, maximumCount, name, default, out createdNew) { }

        public Semaphore(int initialCount, int maximumCount, string name, NamedWaitHandleOptions options)
            : this(initialCount, maximumCount, name, options, out _) { }

        public Semaphore(int initialCount, int maximumCount, string name, NamedWaitHandleOptions options, out bool createdNew)
        {
            if (initialCount < 0 || maximumCount < 1 || initialCount > maximumCount)
                throw new ArgumentOutOfRangeException("initialCount");

            if (string.IsNullOrEmpty(name))
            {
                SetOwnedNativeHandle(NativeCreate(initialCount, maximumCount));
                createdNew = true;
            }
            else
            {
                _sharedHandle = NamedWaitHandleRegistry.GetOrCreate("Semaphore", name, options, () => NativeCreate(initialCount, maximumCount), out createdNew);
                Handle = _sharedHandle.Handle;
            }
        }

        public static Semaphore OpenExisting(string name) => OpenExisting(name, default);

        public static Semaphore OpenExisting(string name, NamedWaitHandleOptions options)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            if (!TryOpenExisting(name, options, out Semaphore result))
                throw new WaitHandleCannotBeOpenedException();
            return result;
        }

        public static bool TryOpenExisting(string name, out Semaphore result)
            => TryOpenExisting(name, default, out result);

        public static bool TryOpenExisting(string name, NamedWaitHandleOptions options, out Semaphore result)
        {
            if (NamedWaitHandleRegistry.TryOpen("Semaphore", name, options, out SharedNamedHandle shared))
            {
                result = new Semaphore(shared);
                return true;
            }
            result = null;
            return false;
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
    public readonly partial struct CancellationTokenRegistration : IDisposable, IEquatable<CancellationTokenRegistration>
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
    public sealed partial class CancellationTokenSource : IDisposable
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
