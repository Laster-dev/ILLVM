namespace System.Threading
{
    public delegate void SendOrPostCallback(object state);

    /// <summary>提供在各种同步模型中传播同步上下文的基本功能（对齐 .NET 11 SynchronizationContext）。</summary>
    public class SynchronizationContext
    {
        private static readonly ThreadLocal<SynchronizationContext> s_current = new ThreadLocal<SynchronizationContext>();

        public static SynchronizationContext Current => s_current.Value;

        public static void SetSynchronizationContext(SynchronizationContext syncContext)
            => s_current.Value = syncContext;

        public virtual void Send(SendOrPostCallback d, object state)
        {
            if (d == null) throw new ArgumentNullException("d");
            d(state);
        }

        public virtual void Post(SendOrPostCallback d, object state)
        {
            if (d == null) throw new ArgumentNullException("d");
            d(state);
        }

        public virtual void OperationStarted() { }
        public virtual void OperationCompleted() { }
        public bool IsWaitNotificationRequired() => false;
        public virtual int Wait(IntPtr[] waitHandles, bool waitAll, int millisecondsTimeout) => 258;
        public virtual SynchronizationContext CreateCopy() => new SynchronizationContext();
    }

    public class BarrierPostPhaseException : Exception
    {
        public BarrierPostPhaseException() : base("The post-phase action failed with an exception.") { }
        public BarrierPostPhaseException(string message) : base(message) { }
        public BarrierPostPhaseException(Exception innerException) : base("The post-phase action failed with an exception.") { _ = innerException; }
        public BarrierPostPhaseException(string message, Exception innerException) : base(message) { _ = innerException; }
    }

    public class LockRecursionException : Exception
    {
        public LockRecursionException() : base("Recursive lock acquisitions not allowed in this mode.") { }
        public LockRecursionException(string message) : base(message) { }
        public LockRecursionException(string message, Exception innerException) : base(message) { _ = innerException; }
    }

    public class SemaphoreFullException : SystemException
    {
        public SemaphoreFullException() : base("Adding the specified count to the semaphore would cause it to exceed its maximum count.") { }
        public SemaphoreFullException(string message) : base(message) { }
        public SemaphoreFullException(string message, Exception innerException) : base(message) { _ = innerException; }
    }

    public class SynchronizationLockException : SystemException
    {
        public SynchronizationLockException() : base("Object synchronization method was called from an unsynchronized block of code.") { }
        public SynchronizationLockException(string message) : base(message) { }
        public SynchronizationLockException(string message, Exception innerException) : base(message) { _ = innerException; }
    }

    public class WaitHandleCannotBeOpenedException : SystemException
    {
        public WaitHandleCannotBeOpenedException() : base("No handle of the given name exists.") { }
        public WaitHandleCannotBeOpenedException(string message) : base(message) { }
        public WaitHandleCannotBeOpenedException(string message, Exception innerException) : base(message) { _ = innerException; }
    }
}

namespace System.Runtime.ExceptionServices
{
    public sealed partial class ExceptionDispatchInfo
    {
        private readonly Exception _source;
        private ExceptionDispatchInfo(Exception source) { _source = source; }

        public Exception SourceException => _source;

        public static ExceptionDispatchInfo Capture(Exception source)
        {
            if (source == null) throw new ArgumentNullException("source");
            return new ExceptionDispatchInfo(source);
        }

        public void Throw() => throw _source;
        public static void Throw(Exception source) => throw source;
    }
}

namespace System.Runtime.CompilerServices
{
    [AttributeUsage(AttributeTargets.Struct, AllowMultiple = false)]
    public sealed class InlineArrayAttribute : Attribute
    {
        public int Length { get; }
        public InlineArrayAttribute(int length) { Length = length; }
    }

    public sealed class CallConvSuppressGCTransition { }
    public sealed class CallConvMemberFunction { }

    /// <summary>
    /// 弱引用键表（零 GC ARC 实现：使用 WeakReference&lt;TKey&gt; 避免阻止键对象释放）。
    /// </summary>
    public sealed class ConditionalWeakTable<TKey, TValue>
        where TKey : class
        where TValue : class
    {
        public delegate TValue CreateValueCallback(TKey key);

        private struct Entry
        {
            public WeakReference<TKey> Key;
            public TValue Value;
        }

        private readonly Collections.Generic.List<Entry> _entries = new Collections.Generic.List<Entry>();
        private readonly Threading.Lock _lock = new Threading.Lock();

        public bool TryGetValue(TKey key, out TValue value)
        {
            if (key == null) throw new ArgumentNullException("key");
            _lock.Enter();
            try
            {
                for (int i = _entries.Count - 1; i >= 0; i--)
                {
                    if (!_entries[i].Key.TryGetTarget(out TKey target))
                    {
                        _entries.RemoveAt(i);
                        continue;
                    }
                    if (ReferenceEquals(target, key))
                    {
                        value = _entries[i].Value;
                        return true;
                    }
                }
                value = null;
                return false;
            }
            finally { _lock.Exit(); }
        }

        public void Add(TKey key, TValue value)
        {
            if (key == null) throw new ArgumentNullException("key");
            _lock.Enter();
            try
            {
                for (int i = _entries.Count - 1; i >= 0; i--)
                {
                    if (!_entries[i].Key.TryGetTarget(out TKey target))
                    {
                        _entries.RemoveAt(i);
                        continue;
                    }
                    if (ReferenceEquals(target, key))
                        throw new ArgumentException("The key already exists.");
                }
                _entries.Add(new Entry { Key = new WeakReference<TKey>(key), Value = value });
            }
            finally { _lock.Exit(); }
        }

        public void AddOrUpdate(TKey key, TValue value)
        {
            if (key == null) throw new ArgumentNullException("key");
            _lock.Enter();
            try
            {
                for (int i = _entries.Count - 1; i >= 0; i--)
                {
                    if (!_entries[i].Key.TryGetTarget(out TKey target))
                    {
                        _entries.RemoveAt(i);
                        continue;
                    }
                    if (ReferenceEquals(target, key))
                    {
                        var e = _entries[i];
                        e.Value = value;
                        _entries[i] = e;
                        return;
                    }
                }
                _entries.Add(new Entry { Key = new WeakReference<TKey>(key), Value = value });
            }
            finally { _lock.Exit(); }
        }

        public bool Remove(TKey key)
        {
            if (key == null) throw new ArgumentNullException("key");
            _lock.Enter();
            try
            {
                for (int i = _entries.Count - 1; i >= 0; i--)
                {
                    if (!_entries[i].Key.TryGetTarget(out TKey target))
                    {
                        _entries.RemoveAt(i);
                        continue;
                    }
                    if (ReferenceEquals(target, key))
                    {
                        _entries.RemoveAt(i);
                        return true;
                    }
                }
                return false;
            }
            finally { _lock.Exit(); }
        }

        public TValue GetValue(TKey key, CreateValueCallback createValueCallback)
        {
            if (createValueCallback == null) throw new ArgumentNullException("createValueCallback");
            if (TryGetValue(key, out TValue existing)) return existing;
            TValue created = createValueCallback(key);
            AddOrUpdate(key, created);
            return created;
        }

        public TValue GetOrCreateValue(TKey key)
        {
            if (TryGetValue(key, out TValue existing)) return existing;
            TValue created = Activator.CreateInstance<TValue>();
            AddOrUpdate(key, created);
            return created;
        }

        public void Clear()
        {
            _lock.Enter();
            try { _entries.Clear(); }
            finally { _lock.Exit(); }
        }

        public Collections.Generic.IEnumerator<Collections.Generic.KeyValuePair<TKey, TValue>> GetEnumerator()
        {
            var snap = new Collections.Generic.List<Collections.Generic.KeyValuePair<TKey, TValue>>();
            _lock.Enter();
            try
            {
                for (int i = _entries.Count - 1; i >= 0; i--)
                {
                    if (_entries[i].Key.TryGetTarget(out TKey target))
                        snap.Add(new Collections.Generic.KeyValuePair<TKey, TValue>(target, _entries[i].Value));
                    else
                        _entries.RemoveAt(i);
                }
            }
            finally { _lock.Exit(); }
            return ((Collections.Generic.IEnumerable<Collections.Generic.KeyValuePair<TKey, TValue>>)snap).GetEnumerator();
        }
    }
}
