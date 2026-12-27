using System.Collections.Generic;
using System.Runtime.Serialization;

namespace System.Threading
{
    public delegate void ContextCallback(object state);

    public struct AsyncFlowControl : IDisposable, IEquatable<AsyncFlowControl>
    {
        private bool _active;
        private int _threadId;

        internal AsyncFlowControl(int threadId)
        {
            _active = true;
            _threadId = threadId;
        }

        public void Undo()
        {
            if (!_active)
                throw new InvalidOperationException("AsyncFlowControl has already been used or is not active.");
            if (_threadId != Thread.CurrentThreadId)
                throw new InvalidOperationException("AsyncFlowControl can only be undone on the thread that created it.");
            _active = false;
            ExecutionContext.RestoreFlow();
        }

        public void Dispose()
        {
            if (_active && _threadId == Thread.CurrentThreadId)
            {
                _active = false;
                ExecutionContext.RestoreFlow();
            }
        }

        public bool Equals(AsyncFlowControl obj)
            => _active == obj._active && _threadId == obj._threadId;

        public override bool Equals(object obj)
            => obj is AsyncFlowControl other && Equals(other);

        public override int GetHashCode()
            => _active ? (_threadId ^ 0x55AA55AA) : 0;

        public static bool operator ==(AsyncFlowControl a, AsyncFlowControl b) => a.Equals(b);
        public static bool operator !=(AsyncFlowControl a, AsyncFlowControl b) => !a.Equals(b);
    }

    public readonly struct AsyncLocalValueChangedArgs<T>
    {
        public T PreviousValue { get; }
        public T CurrentValue { get; }
        public bool ThreadContextChanged { get; }

        internal AsyncLocalValueChangedArgs(T previousValue, T currentValue, bool threadContextChanged)
        {
            PreviousValue = previousValue;
            CurrentValue = currentValue;
            ThreadContextChanged = threadContextChanged;
        }
    }

    internal interface IAsyncLocal
    {
        void OnValueChanged(IAsyncLocalBox previousValue, IAsyncLocalBox currentValue, bool contextChanged);
    }

    internal interface IAsyncLocalBox { }

    internal sealed class AsyncLocalBox<T> : IAsyncLocalBox
    {
        public readonly T Value;
        public AsyncLocalBox(T value) { Value = value; }
    }

    public sealed class AsyncLocal<T> : IAsyncLocal
    {
        private readonly Action<AsyncLocalValueChangedArgs<T>> _valueChangedHandler;

        public AsyncLocal() { }

        public AsyncLocal(Action<AsyncLocalValueChangedArgs<T>> valueChangedHandler)
        {
            _valueChangedHandler = valueChangedHandler;
        }

        public T Value
        {
            get
            {
                IAsyncLocalBox box = ExecutionContext.GetLocalValue(this);
                return box is AsyncLocalBox<T> typed ? typed.Value : default(T);
            }
            set
            {
                IAsyncLocalBox box = EqualityComparer<T>.Default.Equals(value, default(T))
                    ? null
                    : new AsyncLocalBox<T>(value);
                ExecutionContext.SetLocalValue(this, box, _valueChangedHandler != null);
            }
        }

        void IAsyncLocal.OnValueChanged(IAsyncLocalBox previousValue, IAsyncLocalBox currentValue, bool contextChanged)
        {
            if (_valueChangedHandler == null) return;
            T prev = previousValue is AsyncLocalBox<T> p ? p.Value : default(T);
            T curr = currentValue is AsyncLocalBox<T> c ? c.Value : default(T);
            if (!EqualityComparer<T>.Default.Equals(prev, curr))
                _valueChangedHandler(new AsyncLocalValueChangedArgs<T>(prev, curr, contextChanged));
        }
    }

    public sealed class ExecutionContext : IDisposable, ISerializable
    {
        [ThreadStatic]
        private static ExecutionContext s_current;
        [ThreadStatic]
        private static bool s_flowSuppressed;

        private readonly IAsyncLocal[] _keys;
        private readonly IAsyncLocalBox[] _values;
        private readonly bool _isDefault;

        private ExecutionContext(IAsyncLocal[] keys, IAsyncLocalBox[] values, bool isDefault)
        {
            _keys = keys;
            _values = values;
            _isDefault = isDefault;
        }

        private static readonly ExecutionContext s_default = new ExecutionContext(Array.Empty<IAsyncLocal>(), Array.Empty<IAsyncLocalBox>(), true);

        internal bool IsDefault => _isDefault;

        internal static bool HasNonDefaultCurrent
        {
            get
            {
                ExecutionContext cur = s_current;
                return cur != null && !cur._isDefault;
            }
        }

        internal static ExecutionContext CaptureForFlow()
        {
            if (s_flowSuppressed)
                return null;
            return s_current ?? s_default;
        }

        internal static void RunAction(ExecutionContext executionContext, Action action)
        {
            if (executionContext == null)
            {
                action();
                return;
            }

            ExecutionContext previous = s_current ?? s_default;
            if (ReferenceEquals(previous, executionContext))
            {
                action();
                return;
            }

            s_current = executionContext._isDefault ? null : executionContext;
            NotifyContextChange(previous, executionContext);
            try
            {
                action();
            }
            finally
            {
                ExecutionContext current = s_current ?? s_default;
                if (!ReferenceEquals(current, previous))
                {
                    s_current = previous._isDefault ? null : previous;
                    NotifyContextChange(current, previous);
                }
            }
        }

        internal static Action WrapIfNeeded(ExecutionContext executionContext, Action action)
        {
            if (executionContext == null || (executionContext._isDefault && !HasNonDefaultCurrent))
                return action;
            return () =>
            {
                ExecutionContext captured = executionContext;
                Action act = action;
                executionContext = null;
                action = null;
                RunAction(captured, act);
            };
        }

        internal static IAsyncLocalBox GetLocalValue(IAsyncLocal local)
        {
            ExecutionContext current = s_current;
            if (current == null || current._isDefault) return null;
            return current.FindValue(local);
        }

        private IAsyncLocalBox FindValue(IAsyncLocal local)
        {
            for (int i = 0; i < _keys.Length; i++)
            {
                if (ReferenceEquals(_keys[i], local))
                    return _values[i];
            }
            return null;
        }

        internal static void SetLocalValue(IAsyncLocal local, IAsyncLocalBox newValue, bool needChangeNotifications)
        {
            ExecutionContext current = s_current ?? s_default;
            IAsyncLocalBox previousValue = current.FindValue(local);

            ExecutionContext updated = current.WithValue(local, newValue);
            s_current = updated._isDefault ? null : updated;

            if (needChangeNotifications)
                local.OnValueChanged(previousValue, newValue, contextChanged: false);
        }

        private ExecutionContext WithValue(IAsyncLocal local, IAsyncLocalBox newValue)
        {
            int idx = -1;
            for (int i = 0; i < _keys.Length; i++)
            {
                if (ReferenceEquals(_keys[i], local))
                {
                    idx = i;
                    break;
                }
            }

            if (newValue == null)
            {
                if (idx < 0) return this;
                if (_keys.Length == 1) return s_default;
                int newLen = _keys.Length - 1;
                IAsyncLocal[] newKeys = new IAsyncLocal[newLen];
                IAsyncLocalBox[] newValues = new IAsyncLocalBox[newLen];
                for (int i = 0, j = 0; i < _keys.Length; i++)
                {
                    if (i == idx) continue;
                    newKeys[j] = _keys[i];
                    newValues[j] = _values[i];
                    j++;
                }
                return new ExecutionContext(newKeys, newValues, false);
            }

            if (idx >= 0)
            {
                IAsyncLocal[] newKeys = new IAsyncLocal[_keys.Length];
                IAsyncLocalBox[] newValues = new IAsyncLocalBox[_values.Length];
                Array.Copy(_keys, newKeys, _keys.Length);
                Array.Copy(_values, newValues, _values.Length);
                newValues[idx] = newValue;
                return new ExecutionContext(newKeys, newValues, false);
            }
            else
            {
                int len = _keys.Length;
                IAsyncLocal[] newKeys = new IAsyncLocal[len + 1];
                IAsyncLocalBox[] newValues = new IAsyncLocalBox[len + 1];
                if (len > 0)
                {
                    Array.Copy(_keys, newKeys, len);
                    Array.Copy(_values, newValues, len);
                }
                newKeys[len] = local;
                newValues[len] = newValue;
                return new ExecutionContext(newKeys, newValues, false);
            }
        }

        public static ExecutionContext Capture()
        {
            if (s_flowSuppressed)
                return null;
            return s_current ?? s_default;
        }

        public ExecutionContext CreateCopy() => this;

        public static bool IsFlowSuppressed() => s_flowSuppressed;

        public static AsyncFlowControl SuppressFlow()
        {
            if (s_flowSuppressed)
                throw new InvalidOperationException("ExecutionContext flow is already suppressed.");
            s_flowSuppressed = true;
            return new AsyncFlowControl(Thread.CurrentThreadId);
        }

        public static void RestoreFlow()
        {
            if (!s_flowSuppressed)
                throw new InvalidOperationException("ExecutionContext flow is not suppressed.");
            s_flowSuppressed = false;
        }

        public static void Restore(ExecutionContext executionContext)
        {
            if (executionContext == null)
                throw new ArgumentNullException("executionContext");
            ExecutionContext previous = s_current ?? s_default;
            s_current = executionContext;
            NotifyContextChange(previous, executionContext);
        }

        public static void Run(ExecutionContext executionContext, ContextCallback callback, object state)
        {
            if (executionContext == null)
                throw new ArgumentNullException("executionContext");
            if (callback == null)
                throw new ArgumentNullException("callback");

            ExecutionContext previous = s_current ?? s_default;
            if (!ReferenceEquals(previous, executionContext))
            {
                s_current = executionContext;
                NotifyContextChange(previous, executionContext);
            }

            try
            {
                callback(state);
            }
            finally
            {
                ExecutionContext current = s_current ?? s_default;
                if (!ReferenceEquals(current, previous))
                {
                    s_current = previous;
                    NotifyContextChange(current, previous);
                }
            }
        }

        private static void NotifyContextChange(ExecutionContext previous, ExecutionContext current)
        {
            if (ReferenceEquals(previous, current)) return;
            for (int i = 0; i < previous._keys.Length; i++)
            {
                IAsyncLocal key = previous._keys[i];
                IAsyncLocalBox prevVal = previous._values[i];
                IAsyncLocalBox currVal = current.FindValue(key);
                if (!ReferenceEquals(prevVal, currVal))
                    key.OnValueChanged(prevVal, currVal, contextChanged: true);
            }
            for (int i = 0; i < current._keys.Length; i++)
            {
                IAsyncLocal key = current._keys[i];
                if (previous.FindValue(key) == null)
                    key.OnValueChanged(null, current._values[i], contextChanged: true);
            }
        }

        public void Dispose() { }

        public void GetObjectData(SerializationInfo info, StreamingContext context)
        {
            throw new PlatformNotSupportedException();
        }
    }

    public class HostExecutionContext : IDisposable
    {
        private object _state;

        public HostExecutionContext() { }
        public HostExecutionContext(object state) { _state = state; }

        protected internal object State
        {
            get => _state;
            set => _state = value;
        }

        public virtual HostExecutionContext CreateCopy() => new HostExecutionContext(_state);

        public void Dispose()
        {
            Dispose(true);
        }

        public virtual void Dispose(bool disposing) { }
    }

    public class HostExecutionContextManager
    {
        public HostExecutionContextManager() { }

        public virtual HostExecutionContext Capture() => null;

        public virtual object SetHostExecutionContext(HostExecutionContext hostExecutionContext)
        {
            if (hostExecutionContext == null)
                throw new InvalidOperationException("HostExecutionContext cannot be null.");
            return null;
        }

        public virtual void Revert(object previousState) { }
    }
}
