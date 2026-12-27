#nullable enable

using System;
using System.Buffers;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace System
{
    public class UnhandledExceptionEventArgs : EventArgs
    {
        public UnhandledExceptionEventArgs(object exception, bool isTerminating) { ExceptionObject = exception; IsTerminating = isTerminating; }
        public object ExceptionObject { get; }
        public bool IsTerminating { get; }
    }

    public delegate void UnhandledExceptionEventHandler(object sender, UnhandledExceptionEventArgs e);

    public delegate void EventHandler<TSender, TEventArgs>(TSender sender, TEventArgs e);

    public interface IProgress<in T>
    {
        void Report(T value);
    }

    public interface ICustomFormatter
    {
        string Format(string? format, object? arg, IFormatProvider? formatProvider);
    }

    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class MTAThreadAttribute : Attribute
    {
        public MTAThreadAttribute()
        {
        }
    }

    [AttributeUsage(AttributeTargets.Field, Inherited = false)]
    public sealed class ContextStaticAttribute : Attribute
    {
        public ContextStaticAttribute()
        {
        }
    }

    public readonly partial struct Memory<T>
    {
        public unsafe MemoryHandle Pin()
        {
            if (_manager != null)
            {
                return _manager.Pin(_start);
            }

            if (_array != null && _length > 0)
            {
                return new MemoryHandle(System.Runtime.CompilerServices.Unsafe.AsPointer(ref _array[_start]));
            }

            return default;
        }

        public override int GetHashCode()
            => _array == null ? 0 : HashCode.Combine(_array.GetHashCode(), _start, _length);

        public static implicit operator Memory<T>(ArraySegment<T> segment)
            => new Memory<T>(segment.Array, segment.Offset, segment.Count);

        public override string ToString()
        {
            if (typeof(T) == typeof(char))
                return _array == null || _length == 0 ? string.Empty : new string((char[])(object)_array, _start, _length);
            return "System.Memory<" + typeof(T).Name + ">[" + _length.ToString() + "]";
        }
    }
}

namespace System.Globalization
{
    public partial class IdnMapping
    {
        public bool TryGetAscii(ReadOnlySpan<char> unicode, Span<char> ascii, out int charsWritten)
        {
            charsWritten = 0;
            throw new PlatformNotSupportedException();
        }

        public bool TryGetUnicode(ReadOnlySpan<char> ascii, Span<char> unicode, out int charsWritten)
        {
            charsWritten = 0;
            throw new PlatformNotSupportedException();
        }

        public override int GetHashCode()
            => HashCode.Combine(AllowUnassigned, UseStd3AsciiRules);

        public string GetUnicode(string ascii, int index)
        {
            ArgumentNullException.ThrowIfNull(ascii);
            return GetUnicode(ascii, index, ascii.Length - index);
        }
    }
}

namespace System.Runtime.InteropServices
{
    public abstract class CriticalHandle : IDisposable
    {
        protected IntPtr handle;
        private bool _isClosed;

        protected CriticalHandle(IntPtr invalidHandleValue)
        {
            handle = invalidHandleValue;
        }

        public bool IsClosed => _isClosed;

        public abstract bool IsInvalid { get; }

        public void Close() => Dispose(true);

        public void Dispose() => Dispose(true);

        public void SetHandleAsInvalid()
        {
            _isClosed = true;
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (_isClosed)
            {
                return;
            }

            _isClosed = true;

            if (!IsInvalid)
            {
                ReleaseHandle();
            }

            GC.SuppressFinalize(this);
        }

        protected abstract bool ReleaseHandle();

        ~CriticalHandle()
        {
            Dispose(false);
        }
    }
}

namespace System.Diagnostics
{
    [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Module, AllowMultiple = false)]
    public sealed class DebuggableAttribute : Attribute
    {
        [Flags]
        public enum DebuggingModes
        {
            None = 0,
            Default = 1,
            DisableOptimizations = 256,
            IgnoreSymbolStoreSequencePoints = 2,
            EnableEditAndContinue = 4,
        }

        private readonly DebuggingModes _debuggingModes;

        public DebuggableAttribute(DebuggingModes modes)
        {
            _debuggingModes = modes;
        }

        public DebuggableAttribute(bool isJITTrackingEnabled, bool isJITOptimizerDisabled)
        {
            _debuggingModes = DebuggingModes.None;
            if (isJITTrackingEnabled)
            {
                _debuggingModes |= DebuggingModes.Default;
            }

            if (isJITOptimizerDisabled)
            {
                _debuggingModes |= DebuggingModes.DisableOptimizations;
            }
        }

        public DebuggingModes DebuggingFlags => _debuggingModes;

        public bool IsJITOptimizerDisabled => (_debuggingModes & DebuggingModes.DisableOptimizations) != 0;

        public bool IsJITTrackingEnabled => (_debuggingModes & DebuggingModes.Default) != 0;
    }

    [AttributeUsage(
        AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Constructor | AttributeTargets.Method,
        Inherited = false)]
    public sealed class StackTraceHiddenAttribute : Attribute
    {
        public StackTraceHiddenAttribute()
        {
        }
    }

    [AttributeUsage(
        AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Method | AttributeTargets.Constructor,
        Inherited = false)]
    public sealed class DebuggerDisableUserUnhandledExceptionsAttribute : Attribute
    {
        public DebuggerDisableUserUnhandledExceptionsAttribute()
        {
        }
    }

    [AttributeUsage(
        AttributeTargets.Constructor | AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Struct,
        Inherited = false)]
    public sealed class DebuggerStepperBoundaryAttribute : Attribute
    {
        public DebuggerStepperBoundaryAttribute()
        {
        }
    }

    public sealed class UnreachableException : Exception
    {
        public UnreachableException()
            : base("The program executed an instruction that was thought to be unreachable.")
        {
        }

        public UnreachableException(string? message)
            : base(message)
        {
        }

        public UnreachableException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }
}

namespace System.Runtime.Versioning
{
    [AttributeUsage(
        AttributeTargets.Assembly | AttributeTargets.Module | AttributeTargets.Class | AttributeTargets.Struct |
        AttributeTargets.Interface | AttributeTargets.Constructor | AttributeTargets.Method | AttributeTargets.Property |
        AttributeTargets.Event | AttributeTargets.Field,
        Inherited = false)]
    public sealed class RequiresPreviewFeaturesAttribute : Attribute
    {
        public RequiresPreviewFeaturesAttribute()
        {
        }

        public RequiresPreviewFeaturesAttribute(string? message)
        {
            Message = message;
        }

        public string? Message { get; }

        public string? Url { get; set; }
    }

    [AttributeUsage(
        AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum |
        AttributeTargets.Constructor | AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Field |
        AttributeTargets.Event | AttributeTargets.Interface,
        AllowMultiple = true,
        Inherited = false)]
    public sealed class ObsoletedOSPlatformAttribute : Attribute
    {
        public ObsoletedOSPlatformAttribute(string platformName)
        {
            PlatformName = platformName;
        }

        public ObsoletedOSPlatformAttribute(string platformName, string? message)
        {
            PlatformName = platformName;
            Message = message;
        }

        public string PlatformName { get; }

        public string? Message { get; }

        public string? Url { get; set; }
    }

    [Flags]
    public enum ComponentGuaranteesOptions
    {
        None = 0,
        Exchange = 1,
        Stable = 2,
        SideBySide = 4,
    }
}

namespace System.Runtime.CompilerServices
{
    public enum UnsafeAccessorKind
    {
        Constructor = 0,
        Method = 1,
        StaticMethod = 2,
        Field = 3,
        StaticField = 4,
    }
}
