using System.Runtime.Serialization;

namespace System
{
    /// <summary>
    /// 标准 .NET 异常基类（在 ILLVM 中为普通 ARC 托管对象，经由零 CRT 线程局部异常槽确定性传播）。
    /// </summary>
    public partial class Exception : Object
    {
        private string _message;
        private Exception _innerException;
        private string _stackTrace;
        private string _remoteStackTrace;
        private int _hresult = unchecked((int)0x80131500);
        private Collections.IDictionary _data;

        public Exception()
        {
            _message = "Exception of type 'System.Exception' was thrown.";
        }

        public Exception(string message)
        {
            _message = message;
        }

        public Exception(string message, Exception innerException)
        {
            _message = message;
            _innerException = innerException;
        }

        protected Exception(SerializationInfo info, StreamingContext context)
        {
            _message = "Exception of type 'System.Exception' was thrown.";
        }

        /// <summary>获取描述当前异常的消息。</summary>
        public virtual string Message => _message;
        public Exception InnerException => _innerException;
        public int HResult { get => _hresult; set => _hresult = value; }
        public virtual string HelpLink { get; set; }
        public virtual string Source { get; set; }
        public virtual Collections.IDictionary Data => _data ??= new Collections.Generic.Dictionary<object, object>();
        public virtual string StackTrace => _remoteStackTrace != null
            ? (_stackTrace != null ? _remoteStackTrace + _stackTrace : _remoteStackTrace)
            : _stackTrace;

        internal void SetStackTraceText(string stackTrace) => _stackTrace = stackTrace;
        internal void SetRemoteStackTraceText(string stackTrace) => _remoteStackTrace = stackTrace;

        public new Type GetType() => base.GetType();

        public virtual Exception GetBaseException()
        {
            Exception inner = _innerException;
            Exception back = this;
            while (inner != null)
            {
                back = inner;
                inner = inner._innerException;
            }
            return back;
        }

        public override string ToString() => _message ?? "System.Exception";
    }

    public class SystemException : Exception
    {
        public SystemException() : base("System error.") { }
        public SystemException(string message) : base(message) { }
        public SystemException(string message, Exception innerException) : base(message, innerException) { }
        protected SystemException(SerializationInfo info, StreamingContext context) : base(info, context) { }
    }

    public partial class ArgumentException : SystemException
    {
        private readonly string _paramName;
        public ArgumentException() : base("Value does not fall within the expected range.") { }
        public ArgumentException(string message) : base(message) { }
        public ArgumentException(string message, string paramName) : base(message) { _paramName = paramName; }
        public ArgumentException(string message, Exception innerException) : base(message, innerException) { }
        public ArgumentException(string message, string paramName, Exception innerException) : base(message, innerException) { _paramName = paramName; }
        protected ArgumentException(SerializationInfo info, StreamingContext context) : base(info, context) { }
        public virtual string ParamName => _paramName;

        public override string Message
        {
            get
            {
                string s = base.Message;
                if (!string.IsNullOrEmpty(_paramName))
                    return s + " (Parameter '" + _paramName + "')";
                return s;
            }
        }

        public static void ThrowIfNullOrEmpty(string argument, [System.Runtime.CompilerServices.CallerArgumentExpression("argument")] string paramName = null)
        {
            if (argument == null) throw new ArgumentNullException(paramName);
            if (argument.Length == 0) throw new ArgumentException("The value cannot be an empty string.", paramName);
        }

        public static void ThrowIfNullOrWhiteSpace(string argument, [System.Runtime.CompilerServices.CallerArgumentExpression("argument")] string paramName = null)
        {
            if (argument == null) throw new ArgumentNullException(paramName);
            if (string.IsNullOrWhiteSpace(argument)) throw new ArgumentException("The value cannot be whitespace.", paramName);
        }
    }

    public class ArgumentNullException : ArgumentException
    {
        public ArgumentNullException() : base("Value cannot be null.") { }
        public ArgumentNullException(string paramName) : base("Value cannot be null: " + paramName, paramName) { }
        public ArgumentNullException(string paramName, string message) : base(message, paramName) { }
        public ArgumentNullException(string message, Exception innerException) : base(message, innerException) { }
        protected ArgumentNullException(SerializationInfo info, StreamingContext context) : base(info, context) { }

        public static void ThrowIfNull(object argument, [System.Runtime.CompilerServices.CallerArgumentExpression("argument")] string paramName = null)
        {
            if (argument == null) throw new ArgumentNullException(paramName);
        }

        public static unsafe void ThrowIfNull(void* argument, [System.Runtime.CompilerServices.CallerArgumentExpression("argument")] string paramName = null)
        {
            if (argument == null) throw new ArgumentNullException(paramName);
        }
    }

    public partial class ArgumentOutOfRangeException : ArgumentException
    {
        public ArgumentOutOfRangeException() : base("Specified argument was out of the range of valid values.") { }
        public ArgumentOutOfRangeException(string paramName) : base("Specified argument was out of the range of valid values.", paramName) { }
        public ArgumentOutOfRangeException(string paramName, string message) : base(message, paramName) { }
        public ArgumentOutOfRangeException(string paramName, object actualValue, string message) : base(message ?? "Specified argument was out of the range of valid values.", paramName) { }

        public static void ThrowIfNegative(int value, string paramName = null) { if (value < 0) throw new ArgumentOutOfRangeException(paramName); }
        public static void ThrowIfNegative(long value, string paramName = null) { if (value < 0) throw new ArgumentOutOfRangeException(paramName); }
        public static void ThrowIfNegative(double value, string paramName = null) { if (value < 0) throw new ArgumentOutOfRangeException(paramName); }
        public static void ThrowIfNegative(float value, string paramName = null) { if (value < 0) throw new ArgumentOutOfRangeException(paramName); }
        public static void ThrowIfNegativeOrZero(int value, string paramName = null) { if (value <= 0) throw new ArgumentOutOfRangeException(paramName); }
        public static void ThrowIfNegativeOrZero(long value, string paramName = null) { if (value <= 0) throw new ArgumentOutOfRangeException(paramName); }
        public static void ThrowIfNegativeOrZero(double value, string paramName = null) { if (value <= 0) throw new ArgumentOutOfRangeException(paramName); }
        public static void ThrowIfNegativeOrZero(float value, string paramName = null) { if (value <= 0) throw new ArgumentOutOfRangeException(paramName); }
        public static void ThrowIfZero(int value, string paramName = null) { if (value == 0) throw new ArgumentOutOfRangeException(paramName); }
        public static void ThrowIfLessThan<T>(T value, T other, string paramName = null) where T : IComparable<T> { if (value.CompareTo(other) < 0) throw new ArgumentOutOfRangeException(paramName); }
        public static void ThrowIfLessThanOrEqual<T>(T value, T other, string paramName = null) where T : IComparable<T> { if (value.CompareTo(other) <= 0) throw new ArgumentOutOfRangeException(paramName); }
        public static void ThrowIfGreaterThan<T>(T value, T other, string paramName = null) where T : IComparable<T> { if (value.CompareTo(other) > 0) throw new ArgumentOutOfRangeException(paramName); }
        public static void ThrowIfGreaterThanOrEqual<T>(T value, T other, string paramName = null) where T : IComparable<T> { if (value.CompareTo(other) >= 0) throw new ArgumentOutOfRangeException(paramName); }
    }

    public class InvalidOperationException : SystemException
    {
        public InvalidOperationException() : base("Operation is not valid due to the current state of the object.") { }
        public InvalidOperationException(string message) : base(message) { }
        public InvalidOperationException(string message, Exception innerException) : base(message, innerException) { }
        protected InvalidOperationException(SerializationInfo info, StreamingContext context) : base(info, context) { }
    }

    public partial class ObjectDisposedException : InvalidOperationException
    {
        public string ObjectName { get; }
        public ObjectDisposedException(string objectName) : base("Cannot access a disposed object: " + objectName) { ObjectName = objectName; }
        public ObjectDisposedException(string objectName, string message) : base(message) { ObjectName = objectName; }
        public ObjectDisposedException(string message, Exception innerException) : base(message, innerException) { }

        public override string Message
        {
            get
            {
                string name = ObjectName;
                if (string.IsNullOrEmpty(name))
                    return base.Message;
                return base.Message + "\nObject name: '" + name + "'.";
            }
        }

        public static void ThrowIf(bool condition, object instance) { if (condition) throw new ObjectDisposedException(instance != null ? instance.GetType()?.Name : ""); }
        public static void ThrowIf(bool condition, Type type) { if (condition) throw new ObjectDisposedException(type != null ? type.Name : ""); }
    }

    public partial class TimeoutException : SystemException
    {
        public TimeoutException() : base("The operation has timed out.") { }
        public TimeoutException(string message) : base(message) { }
    }

    public partial class DivideByZeroException : SystemException
    {
        public DivideByZeroException() : base("Attempted to divide by zero.") { }
        public DivideByZeroException(string message) : base(message) { }
    }

    public partial class IndexOutOfRangeException : SystemException
    {
        public IndexOutOfRangeException() : base("Index was outside the bounds of the array.") { }
        public IndexOutOfRangeException(string message) : base(message) { }
    }

    public partial class NotSupportedException : SystemException
    {
        public NotSupportedException() : base("Specified method is not supported.") { }
        public NotSupportedException(string message) : base(message) { }
    }

    public class PlatformNotSupportedException : NotSupportedException
    {
        public PlatformNotSupportedException() : base("Operation is not supported on this platform.") { }
        public PlatformNotSupportedException(string message) : base(message) { }
        public PlatformNotSupportedException(string message, Exception innerException) : base(message) { }
    }

    public class FormatException : SystemException
    {
        public FormatException() : base("Input string was not in a correct format.") { }
        public FormatException(string message) : base(message) { }
        public FormatException(string message, Exception innerException) : base(message, innerException) { }
        protected FormatException(SerializationInfo info, StreamingContext context) : base(info, context) { }
    }

    public partial class OverflowException : SystemException
    {
        public OverflowException() : base("Arithmetic operation resulted in an overflow.") { }
        public OverflowException(string message) : base(message) { }
    }

    public class OutOfMemoryException : SystemException
    {
        public OutOfMemoryException() : base("Insufficient memory to continue the execution of the program.") { }
        public OutOfMemoryException(string message) : base(message) { }
        public OutOfMemoryException(string message, Exception innerException) : base(message, innerException) { }
    }

    public partial class InvalidCastException : SystemException
    {
        public InvalidCastException() : base("Specified cast is not valid.") { }
        public InvalidCastException(string message) : base(message) { }
        public InvalidCastException(string message, Exception innerException) : base(message, innerException) { }
    }

    public class UnauthorizedAccessException : SystemException
    {
        public UnauthorizedAccessException() : base("Attempted to perform an unauthorized operation.") { }
        public UnauthorizedAccessException(string message) : base(message) { }
        public UnauthorizedAccessException(string message, Exception innerException) : base(message, innerException) { }
    }

    public class DllNotFoundException : SystemException
    {
        public DllNotFoundException() : base("Dll was not found.") { }
        public DllNotFoundException(string message) : base(message) { }
        public DllNotFoundException(string message, Exception innerException) : base(message, innerException) { }
    }

    public class EntryPointNotFoundException : SystemException
    {
        public EntryPointNotFoundException() : base("Entry point was not found.") { }
        public EntryPointNotFoundException(string message) : base(message) { }
        public EntryPointNotFoundException(string message, Exception innerException) : base(message, innerException) { }
    }
}

namespace System.IO
{
    public partial class IOException : SystemException
    {
        public IOException() : base("I/O error occurred.") { }
        public IOException(string message) : base(message) { }
        public IOException(string message, Exception innerException) : base(message, innerException) { }
    }

    public class InvalidDataException : SystemException
    {
        public InvalidDataException() : base("Found invalid data while decoding.") { }
        public InvalidDataException(string message) : base(message) { }
        public InvalidDataException(string message, Exception innerException) : base(message, innerException) { }
    }

    public partial class FileNotFoundException : IOException
    {
        public string FileName { get; }
        public FileNotFoundException() : base("Unable to find the specified file.") { }
        public FileNotFoundException(string message) : base(message) { }
        public FileNotFoundException(string message, string fileName) : base(message) { FileName = fileName; }
        public FileNotFoundException(string message, Exception innerException) : base(message, innerException) { }
    }
}
