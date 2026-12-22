using System.Threading;

namespace System.Threading
{
    public enum LazyThreadSafetyMode
    {
        None = 0,
        PublicationOnly = 1,
        ExecutionAndPublication = 2
    }
}

namespace System
{
    /// <summary>提供对延迟初始化的支持（线程安全，零 GC / 零反射，对齐 .NET 11 System.Lazy&lt;T&gt;）。</summary>
    public class Lazy<T>
    {
        private Func<T> _valueFactory;
        private T _value;
        private bool _isValueCreated;
        private readonly Lock _lock;

        public Lazy() : this(() => Activator.CreateInstance<T>(), LazyThreadSafetyMode.ExecutionAndPublication) { }

        public Lazy(bool isThreadSafe)
            : this(() => Activator.CreateInstance<T>(), isThreadSafe ? LazyThreadSafetyMode.ExecutionAndPublication : LazyThreadSafetyMode.None) { }

        public Lazy(LazyThreadSafetyMode mode)
            : this(() => Activator.CreateInstance<T>(), mode) { }

        public Lazy(Func<T> valueFactory) : this(valueFactory, LazyThreadSafetyMode.ExecutionAndPublication) { }

        public Lazy(Func<T> valueFactory, bool isThreadSafe)
            : this(valueFactory, isThreadSafe ? LazyThreadSafetyMode.ExecutionAndPublication : LazyThreadSafetyMode.None) { }

        public Lazy(Func<T> valueFactory, LazyThreadSafetyMode mode)
        {
            _valueFactory = valueFactory ?? throw new ArgumentNullException("valueFactory");
            if (mode != LazyThreadSafetyMode.None) _lock = new Lock();
        }

        public Lazy(T value)
        {
            _value = value;
            _isValueCreated = true;
        }

        public bool IsValueCreated => _isValueCreated;

        public T Value
        {
            get
            {
                if (_isValueCreated) return _value;
                if (_lock != null)
                {
                    _lock.Enter();
                    try
                    {
                        if (!_isValueCreated)
                        {
                            var factory = _valueFactory;
                            _valueFactory = null;
                            _value = factory();
                            _isValueCreated = true;
                        }
                    }
                    finally { _lock.Exit(); }
                }
                else
                {
                    var factory = _valueFactory;
                    _valueFactory = null;
                    _value = factory();
                    _isValueCreated = true;
                }
                return _value;
            }
        }

        public override string ToString()
        {
            return _isValueCreated ? (_value != null ? _value.ToString() : string.Empty) : "Value is not created.";
        }
    }
}
