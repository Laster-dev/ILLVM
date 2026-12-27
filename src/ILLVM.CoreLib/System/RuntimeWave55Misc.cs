#nullable enable

using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Threading;
using System.Text;

namespace System
{
    public class Progress<T> : IProgress<T>
    {
        private readonly Action<T>? _handler;
        private readonly SynchronizationContext? _synchronizationContext;
        private readonly SendOrPostCallback _invokeHandlers;

        public Progress()
        {
            _synchronizationContext = SynchronizationContext.Current ?? ProgressStatics.DefaultContext;
            _invokeHandlers = InvokeHandlers;
        }

        public Progress(Action<T> handler)
            : this()
        {
            ArgumentNullException.ThrowIfNull(handler);
            _handler = handler;
        }

        public event EventHandler<T>? ProgressChanged;

        protected virtual void OnReport(T value)
        {
            Action<T>? handler = _handler;
            EventHandler<T>? changedEvent = ProgressChanged;

            if (handler is not null || changedEvent is not null)
            {
                SynchronizationContext? syncCtx = _synchronizationContext;
                if (syncCtx is not null)
                {
                    syncCtx.Post(_invokeHandlers, value);
                }
                else
                {
                    InvokeHandlers(value);
                }
            }
        }

        void IProgress<T>.Report(T value) => OnReport(value);

        private void InvokeHandlers(object? state)
        {
            T value = (T)state!;
            _handler?.Invoke(value);
            ProgressChanged?.Invoke(this, value);
        }

        private static class ProgressStatics
        {
            internal static readonly SynchronizationContext DefaultContext = new();
        }
    }

    public class RankException : SystemException
    {
        public RankException()
            : base("Attempted to operate on an array with the incorrect number of dimensions.")
        {
            HResult = unchecked((int)0x80131517);
        }

        public RankException(string? message)
            : base(message ?? "Attempted to operate on an array with the incorrect number of dimensions.")
        {
            HResult = unchecked((int)0x80131517);
        }

        public RankException(string? message, Exception? innerException)
            : base(message ?? "Attempted to operate on an array with the incorrect number of dimensions.", innerException)
        {
            HResult = unchecked((int)0x80131517);
        }
    }

    public sealed class StackOverflowException : SystemException
    {
        public StackOverflowException()
            : base("Operation caused a stack overflow.")
        {
            HResult = unchecked((int)0x800703E9);
        }

        public StackOverflowException(string? message)
            : base(message ?? "Operation caused a stack overflow.")
        {
            HResult = unchecked((int)0x800703E9);
        }

        public StackOverflowException(string? message, Exception? innerException)
            : base(message ?? "Operation caused a stack overflow.", innerException)
        {
            HResult = unchecked((int)0x800703E9);
        }
    }

    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class STAThreadAttribute : Attribute
    {
        public STAThreadAttribute()
        {
        }
    }

    public partial class TimeoutException
    {
        public TimeoutException(string? message, Exception? innerException)
            : base(message, innerException)
        {
            HResult = unchecked((int)0x80131505);
        }
    }

    public partial class TimeZoneNotFoundException
    {
        public TimeZoneNotFoundException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }

    public sealed partial class TypeInitializationException : SystemException
    {
        private readonly string? _typeName;

        public TypeInitializationException(string? fullTypeName, Exception? innerException)
            : base(
                fullTypeName is not null
                    ? $"The type initializer for '{fullTypeName}' threw an exception."
                    : "A type initializer threw an exception.",
                innerException)
        {
            _typeName = fullTypeName ?? string.Empty;
            HResult = unchecked((int)0x80131534);
        }

        public string TypeName => _typeName ?? string.Empty;

        [Obsolete("This API supports obsolete formatter-based serialization.", DiagnosticId = "SYSLIB0051")]
        public override void GetObjectData(SerializationInfo info, StreamingContext context)
        {
            ArgumentNullException.ThrowIfNull(info);
            info.AddValue("TypeName", TypeName, typeof(string));
        }
    }

    public partial class DivideByZeroException
    {
        public DivideByZeroException(string? message, Exception? innerException)
            : base(message, innerException)
        {
            HResult = unchecked((int)0x80020012);
        }
    }

    public partial class IndexOutOfRangeException
    {
        public IndexOutOfRangeException(string? message, Exception? innerException)
            : base(message, innerException)
        {
            HResult = unchecked((int)0x80004003);
        }
    }

    public partial class InvalidCastException
    {
        public InvalidCastException(string? message, int errorCode)
            : base(message)
        {
            HResult = errorCode;
        }
    }

    public partial class NotSupportedException
    {
        public NotSupportedException(string? message, Exception? innerException)
            : base(message, innerException)
        {
            HResult = unchecked((int)0x80131515);
        }
    }

    public partial class OverflowException
    {
        public OverflowException(string? message, Exception? innerException)
            : base(message, innerException)
        {
            HResult = unchecked((int)0x80131516);
        }
    }

    public partial class BadImageFormatException
    {
        public override string Message
        {
            get
            {
                string message = base.Message;
                string? fileName = FileName;
                return string.IsNullOrEmpty(fileName) ? message : $"{message} File name: '{fileName}'";
            }
        }

        public override string ToString()
        {
            string s = $"{GetType()}: {Message}";
            if (!string.IsNullOrEmpty(StackTrace))
            {
                s += Environment.NewLine + StackTrace;
            }

            if (InnerException is not null)
            {
                s += " ---> " + InnerException + Environment.NewLine + "   --- End of inner exception stack trace ---";
            }

            return s;
        }

        [Obsolete("This API supports obsolete formatter-based serialization.", DiagnosticId = "SYSLIB0051")]
        public override void GetObjectData(SerializationInfo info, StreamingContext context)
        {
            ArgumentNullException.ThrowIfNull(info);
            info.AddValue("BadImageFormat_FileName", FileName, typeof(string));
            info.AddValue("BadImageFormat_FusionLog", null, typeof(string));
        }
    }

    public partial class FormattableString
    {
        public static string CurrentCulture(FormattableString formattable)
        {
            ArgumentNullException.ThrowIfNull(formattable);
            return formattable.ToString(CultureInfo.CurrentCulture);
        }

        public override string ToString() => ToString(CultureInfo.CurrentCulture);
    }

    public partial class StringComparer
    {
        public static bool IsWellKnownCultureAwareComparer(
            IEqualityComparer<string?>? comparer,
            out CompareInfo? compareInfo,
            out CompareOptions compareOptions)
        {
            compareInfo = null;
            compareOptions = CompareOptions.None;
            return false;
        }

        public static bool IsWellKnownOrdinalComparer(
            IEqualityComparer<string?>? comparer,
            out bool ignoreCase)
        {
            if (ReferenceEquals(comparer, Ordinal))
            {
                ignoreCase = false;
                return true;
            }

            if (ReferenceEquals(comparer, OrdinalIgnoreCase))
            {
                ignoreCase = true;
                return true;
            }

            ignoreCase = false;
            return false;
        }
    }

    public static partial class StringNormalizationExtensions
    {
        public static bool TryNormalize(
            this ReadOnlySpan<char> source,
            Span<char> destination,
            out int charsWritten,
            NormalizationForm normalizationForm = NormalizationForm.FormC)
        {
            return NormalizationNative.TryNormalize(source, destination, out charsWritten, (int)normalizationForm);
        }

        public static int GetNormalizedLength(
            this ReadOnlySpan<char> source,
            NormalizationForm normalizationForm = NormalizationForm.FormC)
        {
            return NormalizationNative.GetNormalizedLength(source, (int)normalizationForm);
        }
    }

    public readonly partial struct ReadOnlyMemory<T>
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
    }

    public static partial class Nullable
    {
        public static ref readonly T GetValueRefOrDefaultRef<T>(ref readonly T? nullable)
            where T : struct
        {
            return ref Unsafe.As<T?, T>(ref Unsafe.AsRef(in nullable));
        }
    }
}

namespace System.Security
{
    public class VerificationException : SystemException
    {
        public VerificationException()
            : base("Operation could not be completed due to a generic error.")
        {
            HResult = unchecked((int)0x8013150D);
        }

        public VerificationException(string? message)
            : base(message ?? "Operation could not be completed due to a generic error.")
        {
            HResult = unchecked((int)0x8013150D);
        }

        public VerificationException(string? message, Exception? innerException)
            : base(message ?? "Operation could not be completed due to a generic error.", innerException)
        {
            HResult = unchecked((int)0x8013150D);
        }
    }
}

namespace System.Security.Cryptography
{
    public partial class CryptographicException
    {
        public CryptographicException(int hr)
        {
            HResult = hr;
        }

        public CryptographicException(string? message, string? inner)
            : base(message)
        {
            HResult = unchecked((int)0x80004005);
            _ = inner;
        }
    }
}

namespace System.Numerics
{
    public static partial class BitOperations
    {
        public static uint Crc32C(uint crc, ulong data)
        {
            const uint Poly = 0x82F63B78u;
            ulong value = crc ^ data;

            for (int i = 0; i < 64; i++)
            {
                value = (value & 1UL) != 0 ? (value >> 1) ^ Poly : (value >> 1);
            }

            return (uint)value;
        }
    }
}
