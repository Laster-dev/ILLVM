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
        public static void RaiseAppDomainUnhandledExceptionEvent(object exception)
            => throw new PlatformNotSupportedException();

        public static void SetUnhandledExceptionHandler(Func<Exception, bool> handler)
            => throw new PlatformNotSupportedException();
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
        public void DangerousAddRef(ref bool success)
            => throw new PlatformNotSupportedException();

        public void DangerousRelease()
            => throw new PlatformNotSupportedException();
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
            => throw new PlatformNotSupportedException();

        public override int GetHashCode()
            => throw new PlatformNotSupportedException();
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
            => throw new PlatformNotSupportedException();
    }

    public partial class MissingMethodException
    {
        public override string Message
            => throw new PlatformNotSupportedException();
    }

    public partial struct Half
    {
        public static bool TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out Half result, out int charsConsumed)
            => throw new PlatformNotSupportedException();
    }

    public partial struct Int128
    {
        public static explicit operator UInt128(Int128 value)
            => new UInt128(value._upper, value._lower);

        public static explicit operator checked UInt128(Int128 value)
            => UInt128.CreateChecked(value);

        public static bool TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out Int128 result, out int bytesConsumed)
            => throw new PlatformNotSupportedException();

        public static bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out Int128 result, out int charsConsumed)
            => throw new PlatformNotSupportedException();

        public static bool TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out Int128 result, out int charsConsumed)
            => throw new PlatformNotSupportedException();
    }

    public partial struct UInt128
    {
        public static explicit operator Int128(UInt128 value)
            => new Int128(value._upper, value._lower);

        public static explicit operator checked Int128(UInt128 value)
            => Int128.CreateChecked(value);

        public static bool TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out UInt128 result, out int bytesConsumed)
            => throw new PlatformNotSupportedException();

        public static bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out UInt128 result, out int charsConsumed)
            => throw new PlatformNotSupportedException();

        public static bool TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out UInt128 result, out int charsConsumed)
            => throw new PlatformNotSupportedException();
    }

    public partial struct IntPtr
    {
        public static bool TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out nint result, out int bytesConsumed)
            => throw new PlatformNotSupportedException();

        public static bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out nint result, out int charsConsumed)
            => throw new PlatformNotSupportedException();

        public static bool TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out nint result, out int charsConsumed)
            => throw new PlatformNotSupportedException();
    }

    public partial struct UIntPtr
    {
        public static bool TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out nuint result, out int bytesConsumed)
            => throw new PlatformNotSupportedException();

        public static bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out nuint result, out int charsConsumed)
            => throw new PlatformNotSupportedException();

        public static bool TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out nuint result, out int charsConsumed)
            => throw new PlatformNotSupportedException();
    }
}

namespace System.Numerics
{
    public partial struct BFloat16
    {
        public static bool TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out BFloat16 result, out int charsConsumed)
            => throw new PlatformNotSupportedException();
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
            => throw new PlatformNotSupportedException();
    }

    public partial class JapaneseCalendar
    {
        public override int GetWeekOfYear(DateTime time, CalendarWeekRule rule, DayOfWeek firstDayOfWeek)
            => throw new PlatformNotSupportedException();
    }

    public partial class KoreanCalendar
    {
        public override int GetWeekOfYear(DateTime time, CalendarWeekRule rule, DayOfWeek firstDayOfWeek)
            => throw new PlatformNotSupportedException();
    }

    public partial class TaiwanCalendar
    {
        public override int GetWeekOfYear(DateTime time, CalendarWeekRule rule, DayOfWeek firstDayOfWeek)
            => throw new PlatformNotSupportedException();
    }

    public partial class ThaiBuddhistCalendar
    {
        public override int GetWeekOfYear(DateTime time, CalendarWeekRule rule, DayOfWeek firstDayOfWeek)
            => throw new PlatformNotSupportedException();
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
            => throw new PlatformNotSupportedException();

        public virtual void WriteLine(string format, params ReadOnlySpan<object?> arg)
            => throw new PlatformNotSupportedException();
    }
}

namespace System.Text
{
    public partial struct Rune
    {
        public bool Equals(Rune other, StringComparison comparisonType)
            => throw new PlatformNotSupportedException();
    }
}

namespace System.Threading
{
    public partial struct CancellationTokenRegistration
    {
        public override bool Equals(object? obj)
            => throw new PlatformNotSupportedException();
    }
}
