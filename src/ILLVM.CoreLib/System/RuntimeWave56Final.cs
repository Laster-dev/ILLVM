#nullable enable

using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.IO.Enumeration;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace System.Configuration.Assemblies
{
    public enum AssemblyVersionCompatibility
    {
        SameMachine = 1,
        SameProcess = 2,
        SameDomain = 3
    }
}

namespace System.Resources
{
    public enum UltimateResourceFallbackLocation
    {
        MainAssembly = 0,
        Satellite = 1
    }

    public class MissingManifestResourceException : SystemException
    {
        public MissingManifestResourceException()
        {
        }

        public MissingManifestResourceException(string? message)
            : base(message)
        {
        }

        public MissingManifestResourceException(string? message, Exception? inner)
            : base(message, inner)
        {
        }

        protected MissingManifestResourceException(SerializationInfo info, StreamingContext context)
        {
        }
    }

    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = false)]
    public sealed class NeutralResourcesLanguageAttribute : Attribute
    {
        public NeutralResourcesLanguageAttribute(string cultureName)
        {
            CultureName = cultureName;
            Location = UltimateResourceFallbackLocation.MainAssembly;
        }

        public NeutralResourcesLanguageAttribute(string cultureName, UltimateResourceFallbackLocation location)
        {
            CultureName = cultureName;
            Location = location;
        }

        public string CultureName { get; }

        public UltimateResourceFallbackLocation Location { get; }
    }

    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = false)]
    public sealed class SatelliteContractVersionAttribute : Attribute
    {
        public SatelliteContractVersionAttribute(string version)
        {
            Version = version;
        }

        public string Version { get; }
    }
}

namespace System.Runtime.CompilerServices
{
    [InlineArray(2)]
    public struct InlineArray2<T>
    {
        private T _element0;
    }

    [InlineArray(3)]
    public struct InlineArray3<T>
    {
        private T _element0;
    }

    [InlineArray(4)]
    public struct InlineArray4<T>
    {
        private T _element0;
    }

    [InlineArray(5)]
    public struct InlineArray5<T>
    {
        private T _element0;
    }

    [InlineArray(6)]
    public struct InlineArray6<T>
    {
        private T _element0;
    }

    [InlineArray(7)]
    public struct InlineArray7<T>
    {
        private T _element0;
    }

    [InlineArray(8)]
    public struct InlineArray8<T>
    {
        private T _element0;
    }

    [InlineArray(9)]
    public struct InlineArray9<T>
    {
        private T _element0;
    }

    [InlineArray(10)]
    public struct InlineArray10<T>
    {
        private T _element0;
    }

    [InlineArray(11)]
    public struct InlineArray11<T>
    {
        private T _element0;
    }

    [InlineArray(12)]
    public struct InlineArray12<T>
    {
        private T _element0;
    }

    [InlineArray(13)]
    public struct InlineArray13<T>
    {
        private T _element0;
    }

    [InlineArray(14)]
    public struct InlineArray14<T>
    {
        private T _element0;
    }

    [InlineArray(15)]
    public struct InlineArray15<T>
    {
        private T _element0;
    }

    [InlineArray(16)]
    public struct InlineArray16<T>
    {
        private T _element0;
    }

    public static class IsConst
    {
    }
}

namespace System.Runtime.ExceptionServices
{
    public static class ExceptionHandling
    {
        private static Func<Exception, bool>? s_handler;

        public static void RaiseAppDomainUnhandledExceptionEvent(object exception)
        {
            ArgumentNullException.ThrowIfNull(exception);
            if (exception is Exception ex)
            {
                s_handler?.Invoke(ex);
            }
        }

        public static void SetUnhandledExceptionHandler(Func<Exception, bool> handler)
        {
            ArgumentNullException.ThrowIfNull(handler);
            if (Interlocked.CompareExchange(ref s_handler, handler, null) is not null)
            {
                throw new InvalidOperationException("An unhandled exception handler has already been set.");
            }
        }
    }
}

namespace System.Runtime.InteropServices
{
    public enum ExtendedLayoutKind
    {
        CStruct = 0,
        CUnion = 1
    }

    [AttributeUsage(AttributeTargets.Struct, Inherited = false)]
    public sealed class ExtendedLayoutAttribute : Attribute
    {
        public ExtendedLayoutAttribute(ExtendedLayoutKind layoutKind)
        {
            LayoutKind = layoutKind;
        }

        public ExtendedLayoutKind LayoutKind { get; }
    }

    public partial class SafeHandle
    {
        private int _refCount = 1;

        public void DangerousAddRef(ref bool success)
        {
            while (true)
            {
                int current = Volatile.Read(ref _refCount);
                if (current <= 0 || _disposed)
                    throw new ObjectDisposedException(GetType().Name);

                if (Interlocked.CompareExchange(ref _refCount, current + 1, current) == current)
                {
                    success = true;
                    return;
                }
            }
        }

        public void DangerousRelease()
        {
            while (true)
            {
                int current = Volatile.Read(ref _refCount);
                if (current <= 0)
                    throw new ObjectDisposedException(GetType().Name);

                int next = current - 1;
                if (Interlocked.CompareExchange(ref _refCount, next, current) == current)
                {
                    if (next == 0 && !_disposed)
                    {
                        _disposed = true;
                        if (_ownsHandle && !IsInvalid)
                            ReleaseHandle();
                        GC.SuppressFinalize(this);
                    }
                    return;
                }
            }
        }
    }
}

namespace System.Runtime.InteropServices.Marshalling
{
    [AttributeUsage(
        AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum |
        AttributeTargets.Interface | AttributeTargets.Delegate,
        AllowMultiple = true,
        Inherited = false)]
    public sealed class NativeMarshallingAttribute : Attribute
    {
        public NativeMarshallingAttribute(Type nativeType)
        {
            NativeType = nativeType;
        }

        public Type NativeType { get; }
    }

    public static class ReadOnlySpanMarshaller<T, TUnmanagedElement>
    {
    }

    public static class SafeHandleMarshaller<T> where T : SafeHandle
    {
    }
}

namespace System.Runtime.InteropServices.Swift
{
    public readonly unsafe struct SwiftError
    {
        public SwiftError(void* value) => Value = value;

        public void* Value { get; }
    }

    public readonly unsafe struct SwiftIndirectResult
    {
        public SwiftIndirectResult(void* value) => Value = value;

        public void* Value { get; }
    }

    public readonly unsafe struct SwiftSelf
    {
        public SwiftSelf(void* value) => Value = value;

        public void* Value { get; }
    }

    public readonly struct SwiftSelf<T>
    {
        public SwiftSelf(T value) => Value = value;

        public T Value { get; }
    }
}

namespace System.Runtime.Serialization
{
    public partial struct StreamingContext
    {
        public override bool Equals(object? obj)
            => obj is StreamingContext other && State == other.State && object.Equals(Context, other.Context);

        public override int GetHashCode()
            => HashCode.Combine(State, Context);
    }
}

namespace System
{
    public partial class Exception
    {
        [Obsolete("This API supports obsolete formatter-based serialization. It should not be called or extended by application code.", DiagnosticId = "SYSLIB0051")]
        public virtual void GetObjectData(SerializationInfo info, StreamingContext context)
            => throw new PlatformNotSupportedException();
    }

    public partial class AggregateException
    {
        [Obsolete("This API supports obsolete formatter-based serialization.", DiagnosticId = "SYSLIB0051")]
        public override void GetObjectData(SerializationInfo info, StreamingContext context)
            => throw new PlatformNotSupportedException();
    }

    public partial class ArgumentException
    {
        [Obsolete("This API supports obsolete formatter-based serialization.", DiagnosticId = "SYSLIB0051")]
        public override void GetObjectData(SerializationInfo info, StreamingContext context)
            => throw new PlatformNotSupportedException();
    }

    public partial class ObjectDisposedException
    {
        [Obsolete("This API supports obsolete formatter-based serialization.", DiagnosticId = "SYSLIB0051")]
        public override void GetObjectData(SerializationInfo info, StreamingContext context)
            => throw new PlatformNotSupportedException();
    }

    public partial class MissingFieldException
    {
        public override string Message
            => ClassName is not null
                ? $"Field '{ClassName}.{MemberName}' not found."
                : base.Message;
    }

    public partial class MissingMethodException
    {
        public override string Message
            => ClassName is not null
                ? $"Method '{ClassName}.{MemberName}' not found."
                : base.Message;
    }

    public partial struct Half
    {
        public static bool TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out Half result, out int charsConsumed)
        {
            if (s is null || !float.TryParsePartial(s, style, provider, out float value, out charsConsumed))
            {
                result = default;
                charsConsumed = 0;
                return false;
            }

            result = (Half)value;
            return true;
        }
    }

    public partial struct Int128
    {
        public static explicit operator UInt128(Int128 value)
            => new UInt128(value._upper, value._lower);

        public static explicit operator checked UInt128(Int128 value)
            => UInt128.CreateChecked(value);

        public static bool TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out Int128 result, out int bytesConsumed)
        {
            int asciiLen = 0;
            while (asciiLen < utf8Text.Length && utf8Text[asciiLen] <= 0x7F)
                asciiLen++;

            char[] buffer = new char[asciiLen];
            for (int i = 0; i < asciiLen; i++)
                buffer[i] = (char)utf8Text[i];

            return TryParsePartial(buffer.AsSpan(), style, provider, out result, out bytesConsumed);
        }

        public static bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out Int128 result, out int charsConsumed)
        {
            _ = provider;
            if (!UInt128.TryParsePartialCore(s, style, out UInt128 magnitude, out bool isNegative, out charsConsumed))
            {
                result = default;
                charsConsumed = 0;
                return false;
            }

            if ((style & (NumberStyles.AllowHexSpecifier | NumberStyles.AllowBinarySpecifier)) != 0)
            {
                result = new Int128(magnitude._upper, magnitude._lower);
                return true;
            }

            if (isNegative)
            {
                if (magnitude > new UInt128(0x8000000000000000UL, 0UL))
                {
                    result = default;
                    charsConsumed = 0;
                    return false;
                }

                result = -(new Int128(magnitude._upper, magnitude._lower));
                return true;
            }

            if (magnitude > new UInt128(0x7FFFFFFFFFFFFFFFUL, ulong.MaxValue))
            {
                result = default;
                charsConsumed = 0;
                return false;
            }

            result = new Int128(magnitude._upper, magnitude._lower);
            return true;
        }

        public static bool TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out Int128 result, out int charsConsumed)
        {
            if (s is null)
            {
                result = default;
                charsConsumed = 0;
                return false;
            }

            return TryParsePartial(s.AsSpan(), style, provider, out result, out charsConsumed);
        }
    }

    public partial struct UInt128
    {
        public static explicit operator Int128(UInt128 value)
            => new Int128(value._upper, value._lower);

        public static explicit operator checked Int128(UInt128 value)
            => Int128.CreateChecked(value);

        internal static bool TryParsePartialCore(ReadOnlySpan<char> s, NumberStyles style, out UInt128 result, out bool isNegative, out int charsConsumed)
        {
            result = Zero;
            isNegative = false;
            charsConsumed = 0;

            int i = 0;
            if ((style & NumberStyles.AllowLeadingWhite) != 0)
            {
                while (i < s.Length && char.IsWhiteSpace(s[i]))
                    i++;
            }

            if (i < s.Length)
            {
                if (s[i] == '-')
                {
                    if ((style & NumberStyles.AllowLeadingSign) == 0)
                        return false;
                    isNegative = true;
                    i++;
                }
                else if (s[i] == '+')
                {
                    if ((style & NumberStyles.AllowLeadingSign) == 0)
                        return false;
                    i++;
                }
            }

            bool hex = (style & NumberStyles.AllowHexSpecifier) != 0;
            bool binary = (style & NumberStyles.AllowBinarySpecifier) != 0;
            int start = i;
            UInt128 baseVal = hex ? new UInt128(0UL, 16UL) : binary ? new UInt128(0UL, 2UL) : new UInt128(0UL, 10UL);

            while (i < s.Length)
            {
                char c = s[i];
                uint digit;
                if (binary)
                {
                    if (c is '0' or '1') digit = (uint)(c - '0');
                    else break;
                }
                else if (c >= '0' && c <= '9')
                {
                    digit = (uint)(c - '0');
                }
                else if (hex && c >= 'a' && c <= 'f')
                {
                    digit = (uint)(c - 'a' + 10);
                }
                else if (hex && c >= 'A' && c <= 'F')
                {
                    digit = (uint)(c - 'A' + 10);
                }
                else
                {
                    break;
                }

                if (hex || binary)
                {
                    int shift = hex ? 4 : 1;
                    if ((result._upper >> (64 - shift)) != 0UL)
                    {
                        result = Zero;
                        return false;
                    }
                }
                else
                {
                    UInt128 maxDiv10 = new UInt128(0x1999999999999999UL, 0x9999999999999999UL);
                    if (result > maxDiv10 || (result == maxDiv10 && digit > 5U))
                    {
                        result = Zero;
                        return false;
                    }
                }

                result = MultiplyCore(result, baseVal) + new UInt128(0UL, digit);
                i++;
            }

            if (i == start)
            {
                result = Zero;
                return false;
            }

            if ((style & NumberStyles.AllowTrailingWhite) != 0)
            {
                while (i < s.Length && char.IsWhiteSpace(s[i]))
                    i++;
            }

            charsConsumed = i;
            return true;
        }

        public static bool TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out UInt128 result, out int bytesConsumed)
        {
            int asciiLen = 0;
            while (asciiLen < utf8Text.Length && utf8Text[asciiLen] <= 0x7F)
                asciiLen++;

            char[] buffer = new char[asciiLen];
            for (int i = 0; i < asciiLen; i++)
                buffer[i] = (char)utf8Text[i];

            return TryParsePartial(buffer.AsSpan(), style, provider, out result, out bytesConsumed);
        }

        public static bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out UInt128 result, out int charsConsumed)
        {
            _ = provider;
            if (!TryParsePartialCore(s, style, out result, out bool isNegative, out charsConsumed) ||
                (isNegative && result != Zero))
            {
                result = default;
                charsConsumed = 0;
                return false;
            }

            return true;
        }

        public static bool TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out UInt128 result, out int charsConsumed)
        {
            if (s is null)
            {
                result = default;
                charsConsumed = 0;
                return false;
            }

            return TryParsePartial(s.AsSpan(), style, provider, out result, out charsConsumed);
        }
    }

    public partial struct IntPtr
    {
        public static bool TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out nint result, out int bytesConsumed)
        {
            if (!long.TryParsePartial(utf8Text, style, provider, out long value, out bytesConsumed) ||
                (IntPtr.Size == 4 && (value < int.MinValue || value > int.MaxValue)))
            {
                result = 0;
                bytesConsumed = 0;
                return false;
            }

            result = (nint)value;
            return true;
        }

        public static bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out nint result, out int charsConsumed)
        {
            if (!long.TryParsePartial(s, style, provider, out long value, out charsConsumed) ||
                (IntPtr.Size == 4 && (value < int.MinValue || value > int.MaxValue)))
            {
                result = 0;
                charsConsumed = 0;
                return false;
            }

            result = (nint)value;
            return true;
        }

        public static bool TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out nint result, out int charsConsumed)
        {
            if (s is null || !long.TryParsePartial(s, style, provider, out long value, out charsConsumed) ||
                (IntPtr.Size == 4 && (value < int.MinValue || value > int.MaxValue)))
            {
                result = 0;
                charsConsumed = 0;
                return false;
            }

            result = (nint)value;
            return true;
        }
    }

    public partial struct UIntPtr
    {
        public static bool TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out nuint result, out int bytesConsumed)
        {
            if (!ulong.TryParsePartial(utf8Text, style, provider, out ulong value, out bytesConsumed) ||
                (IntPtr.Size == 4 && value > uint.MaxValue))
            {
                result = 0;
                bytesConsumed = 0;
                return false;
            }

            result = (nuint)value;
            return true;
        }

        public static bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out nuint result, out int charsConsumed)
        {
            if (!ulong.TryParsePartial(s, style, provider, out ulong value, out charsConsumed) ||
                (IntPtr.Size == 4 && value > uint.MaxValue))
            {
                result = 0;
                charsConsumed = 0;
                return false;
            }

            result = (nuint)value;
            return true;
        }

        public static bool TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out nuint result, out int charsConsumed)
        {
            if (s is null || !ulong.TryParsePartial(s, style, provider, out ulong value, out charsConsumed) ||
                (IntPtr.Size == 4 && value > uint.MaxValue))
            {
                result = 0;
                charsConsumed = 0;
                return false;
            }

            result = (nuint)value;
            return true;
        }
    }
}

namespace System.Numerics
{
    public partial struct BFloat16
    {
        public static bool TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out BFloat16 result, out int charsConsumed)
        {
            if (s is null || !float.TryParsePartial(s, style, provider, out float value, out charsConsumed))
            {
                result = default;
                charsConsumed = 0;
                return false;
            }

            result = (BFloat16)value;
            return true;
        }
    }
}

namespace System.Globalization
{
    public partial class CultureNotFoundException
    {
        [Obsolete("This API supports obsolete formatter-based serialization.", DiagnosticId = "SYSLIB0051")]
        public override void GetObjectData(SerializationInfo info, StreamingContext context)
            => throw new PlatformNotSupportedException();
    }

    public partial class IdnMapping
    {
        public override bool Equals(object? obj)
            => obj is IdnMapping other &&
               AllowUnassigned == other.AllowUnassigned &&
               UseStd3AsciiRules == other.UseStd3AsciiRules;
    }

    public partial class JapaneseCalendar
    {
        public override int GetWeekOfYear(DateTime time, CalendarWeekRule rule, DayOfWeek firstDayOfWeek)
            => base.GetWeekOfYear(time, rule, firstDayOfWeek);
    }

    public partial class KoreanCalendar
    {
        public override int GetWeekOfYear(DateTime time, CalendarWeekRule rule, DayOfWeek firstDayOfWeek)
            => base.GetWeekOfYear(time, rule, firstDayOfWeek);
    }

    public partial class TaiwanCalendar
    {
        public override int GetWeekOfYear(DateTime time, CalendarWeekRule rule, DayOfWeek firstDayOfWeek)
            => base.GetWeekOfYear(time, rule, firstDayOfWeek);
    }

    public partial class ThaiBuddhistCalendar
    {
        public override int GetWeekOfYear(DateTime time, CalendarWeekRule rule, DayOfWeek firstDayOfWeek)
            => base.GetWeekOfYear(time, rule, firstDayOfWeek);
    }
}

namespace System.IO
{
    public partial class FileLoadException
    {
        [Obsolete("This API supports obsolete formatter-based serialization.", DiagnosticId = "SYSLIB0051")]
        public override void GetObjectData(SerializationInfo info, StreamingContext context)
            => throw new PlatformNotSupportedException();
    }

    public partial class FileNotFoundException
    {
        [Obsolete("This API supports obsolete formatter-based serialization.", DiagnosticId = "SYSLIB0051")]
        public override void GetObjectData(SerializationInfo info, StreamingContext context)
            => throw new PlatformNotSupportedException();
    }

    public partial class FileSystemInfo
    {
        [Obsolete("This API supports obsolete formatter-based serialization.", DiagnosticId = "SYSLIB0051")]
        public virtual void GetObjectData(SerializationInfo info, StreamingContext context)
            => throw new PlatformNotSupportedException();
    }

    public partial class TextWriter
    {
        public virtual void Write(string format, params ReadOnlySpan<object?> arg)
        {
            object[] args = arg.Length == 0 ? Array.Empty<object>() : new object[arg.Length];
            for (int i = 0; i < arg.Length; i++)
                args[i] = arg[i]!;
            Write(string.Format(FormatProvider, format, args));
        }

        public virtual void WriteLine(string format, params ReadOnlySpan<object?> arg)
        {
            Write(format, arg);
            WriteLine();
        }
    }
}

namespace System.Text
{
    public partial struct Rune
    {
        public bool Equals(Rune other, StringComparison comparisonType)
            => Rune.Equals(this, other, comparisonType);
    }
}

namespace System.Threading
{
    public partial struct CancellationTokenRegistration
    {
        public override bool Equals(object? obj)
            => obj is CancellationTokenRegistration other && Equals(other);
    }
}
