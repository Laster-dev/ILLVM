#nullable enable

using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace System
{
    public abstract partial class Enum : IComparable
    {
        public TypeCode GetTypeCode() => TypeCode.Int32;
        public int CompareTo(object? target)
        {
            if (target == null) return 1;
            if (target.GetType() != GetType()) throw new ArgumentException("Object must be the same type as the enum.");
            return RuntimeHelpers.GetHashCode(this).CompareTo(RuntimeHelpers.GetHashCode(target));
        }

        public override int GetHashCode() => RuntimeHelpers.GetHashCode(this);

        public static TEnum Parse<TEnum>(ReadOnlySpan<char> value) where TEnum : struct, Enum
            => Parse<TEnum>(value, ignoreCase: false);

        public static TEnum Parse<TEnum>(ReadOnlySpan<char> value, bool ignoreCase) where TEnum : struct, Enum
        {
            if (!TryParse<TEnum>(value, ignoreCase, out TEnum result))
                throw new ArgumentException($"Requested value '{value.ToString()}' was not found.", nameof(value));
            return result;
        }

        public static TEnum Parse<TEnum>(string value) where TEnum : struct, Enum
            => Parse<TEnum>(value.AsSpan(), ignoreCase: false);

        public static TEnum Parse<TEnum>(string value, bool ignoreCase) where TEnum : struct, Enum
            => Parse<TEnum>(value.AsSpan(), ignoreCase);

        public static object Parse(Type enumType, string value)
            => Parse(enumType, value, ignoreCase: false);

        public static object Parse(Type enumType, string value, bool ignoreCase)
        {
            if (enumType == null) throw new ArgumentNullException(nameof(enumType));
            if (value == null) throw new ArgumentNullException(nameof(value));
            if (!enumType.IsEnum) throw new ArgumentException("Type provided must be an Enum.", nameof(enumType));
            throw new NotSupportedException("Non-generic Enum.Parse(Type, string) requires dynamic reflection; use Enum.Parse<TEnum>.");
        }

        public static Type GetUnderlyingType(Type enumType)
        {
            if (enumType == null) throw new ArgumentNullException(nameof(enumType));
            if (!enumType.IsEnum) throw new ArgumentException("Type provided must be an Enum.", nameof(enumType));
            return typeof(int);
        }

        public static object ToObject(Type enumType, object value)
        {
            if (enumType == null) throw new ArgumentNullException(nameof(enumType));
            if (value == null) throw new ArgumentNullException(nameof(value));
            if (!enumType.IsEnum) throw new ArgumentException("Type provided must be an Enum.", nameof(enumType));
            throw new NotSupportedException("Enum.ToObject(Type, object) requires dynamic boxing of arbitrary enum types.");
        }

        public static object ToObject(Type enumType, long value) => ToObject(enumType, (object)value);
        public static object ToObject(Type enumType, ulong value) => ToObject(enumType, (object)value);
        public static object ToObject(Type enumType, int value) => ToObject(enumType, (object)value);

        public static bool TryFormat<TEnum>(TEnum value, Span<char> destination, out int charsWritten, ReadOnlySpan<char> format = default) where TEnum : struct, Enum
        {
            char fmt;
            if (format.IsEmpty)
            {
                fmt = 'G';
            }
            else if (format.Length == 1)
            {
                fmt = format[0];
            }
            else
            {
                throw new FormatException("Format String can be only \"G\", \"g\", \"X\", \"x\", \"F\", \"f\", \"D\" or \"d\".");
            }

            string formatted;
            switch (fmt)
            {
                case 'G':
                case 'g':
                {
                    string? name = GetName(value);
                    formatted = name ?? GetEnumRawInt64(value).ToString();
                    break;
                }
                case 'D':
                case 'd':
                    formatted = GetEnumRawInt64(value).ToString();
                    break;
                case 'X':
                case 'x':
                {
                    int hexDigits = Unsafe.SizeOf<TEnum>() * 2;
                    string spec = fmt == 'X' ? "X" + hexDigits.ToString() : "x" + hexDigits.ToString();
                    formatted = GetEnumRawUInt64(value).ToString(spec);
                    break;
                }
                case 'F':
                case 'f':
                {
                    formatted = FormatFlags(value);
                    break;
                }
                default:
                    throw new FormatException("Format String can be only \"G\", \"g\", \"X\", \"x\", \"F\", \"f\", \"D\" or \"d\".");
            }

            if (formatted.Length > destination.Length)
            {
                charsWritten = 0;
                return false;
            }

            formatted.AsSpan().CopyTo(destination);
            charsWritten = formatted.Length;
            return true;
        }

        public static string? GetName<TEnum>(TEnum value) where TEnum : struct, Enum
        {
            TEnum[] values = GetValues<TEnum>();
            string[] names = GetNames<TEnum>();
            ulong target = GetEnumRawUInt64(value);
            int count = values.Length < names.Length ? values.Length : names.Length;
            for (int i = 0; i < count; i++)
            {
                if (GetEnumRawUInt64(values[i]) == target)
                    return names[i];
            }

            return null;
        }

        public static Array GetValuesAsUnderlyingType<TEnum>() where TEnum : struct, Enum
        {
            TEnum[] values = GetValues<TEnum>();
            int len = values.Length;
            switch (Unsafe.SizeOf<TEnum>())
            {
                case 1:
                {
                    byte[] result = new byte[len];
                    for (int i = 0; i < len; i++)
                        result[i] = Unsafe.As<TEnum, byte>(ref values[i]);
                    return result;
                }
                case 2:
                {
                    ushort[] result = new ushort[len];
                    for (int i = 0; i < len; i++)
                        result[i] = Unsafe.As<TEnum, ushort>(ref values[i]);
                    return result;
                }
                case 4:
                {
                    int[] result = new int[len];
                    for (int i = 0; i < len; i++)
                        result[i] = Unsafe.As<TEnum, int>(ref values[i]);
                    return result;
                }
                case 8:
                {
                    long[] result = new long[len];
                    for (int i = 0; i < len; i++)
                        result[i] = Unsafe.As<TEnum, long>(ref values[i]);
                    return result;
                }
                default:
                    throw new InvalidOperationException("Unsupported enum underlying size.");
            }
        }

        private static ulong GetEnumRawUInt64<TEnum>(TEnum value) where TEnum : struct, Enum
            => Unsafe.SizeOf<TEnum>() switch
            {
                1 => Unsafe.As<TEnum, byte>(ref value),
                2 => Unsafe.As<TEnum, ushort>(ref value),
                4 => Unsafe.As<TEnum, uint>(ref value),
                8 => Unsafe.As<TEnum, ulong>(ref value),
                _ => throw new InvalidOperationException("Unsupported enum underlying size.")
            };

        private static long GetEnumRawInt64<TEnum>(TEnum value) where TEnum : struct, Enum
            => Unsafe.SizeOf<TEnum>() switch
            {
                1 => Unsafe.As<TEnum, sbyte>(ref value),
                2 => Unsafe.As<TEnum, short>(ref value),
                4 => Unsafe.As<TEnum, int>(ref value),
                8 => Unsafe.As<TEnum, long>(ref value),
                _ => throw new InvalidOperationException("Unsupported enum underlying size.")
            };

        private static string FormatFlags<TEnum>(TEnum value) where TEnum : struct, Enum
        {
            string? exact = GetName(value);
            if (exact is not null)
                return exact;

            TEnum[] values = GetValues<TEnum>();
            string[] names = GetNames<TEnum>();
            ulong raw = GetEnumRawUInt64(value);
            int count = values.Length < names.Length ? values.Length : names.Length;
            if (raw == 0 || count == 0)
                return GetEnumRawInt64(value).ToString();

            ulong remaining = raw;
            int[] matched = new int[count];
            int matchedCount = 0;

            for (int i = count - 1; i >= 0; i--)
            {
                ulong flag = GetEnumRawUInt64(values[i]);
                if (flag == 0)
                    continue;
                if ((remaining & flag) == flag)
                {
                    matched[matchedCount++] = i;
                    remaining &= ~flag;
                    if (remaining == 0)
                        break;
                }
            }

            if (remaining != 0 || matchedCount == 0)
                return GetEnumRawInt64(value).ToString();

            var sb = new StringBuilder();
            for (int i = matchedCount - 1; i >= 0; i--)
            {
                if (sb.Length > 0)
                    sb.Append(", ");
                sb.Append(names[matched[i]]);
            }

            return sb.ToString();
        }

        public override string ToString() => GetType().Name;

        public string ToString(IFormatProvider? provider) => ToString();

        public string ToString(string? format) => string.IsNullOrEmpty(format) ? ToString() : ToString();

        public string ToString(string? format, IFormatProvider? provider) => ToString(format);
    }

    public abstract partial class Attribute
    {
        public override bool Equals(object? obj)
        {
            if (obj == null) return false;
            if (ReferenceEquals(this, obj)) return true;
            return GetType() == obj.GetType();
        }

        public virtual bool IsDefaultAttribute() => false;

        public virtual bool Match(object? obj) => Equals(obj);

        public override int GetHashCode() => GetType().GetHashCode();

        public virtual object TypeId => this;
    }

    public abstract partial class Delegate
    {
        public virtual Delegate[] GetInvocationList() => new[] { this };

        public virtual object Clone() => this;

        public bool HasSingleTarget => true;

        public static Delegate? Combine(params Delegate?[]? delegates)
        {
            if (delegates is null || delegates.Length == 0)
                return null;

            return Combine(delegates.AsSpan());
        }

        public static Delegate? Combine(params ReadOnlySpan<Delegate?> delegates)
        {
            Delegate? result = null;
            for (int i = 0; i < delegates.Length; i++)
            {
                Delegate? d = delegates[i];
                if (d is not null)
                    result = result is null ? d : Combine(result, d);
            }

            return result;
        }

        public static Delegate? RemoveAll(Delegate? source, Delegate? value)
        {
            if (source is null || value is null)
                return source;

            Delegate? current = source;
            while (current is not null)
            {
                Delegate? next = Remove(current, value);
                if (ReferenceEquals(next, current))
                    break;
                current = next;
            }

            return current;
        }

        public static InvocationListEnumerator<TDelegate> EnumerateInvocationList<TDelegate>(TDelegate? d) where TDelegate : Delegate
            => new InvocationListEnumerator<TDelegate>(d);

        public virtual void GetObjectData(SerializationInfo info, StreamingContext context)
            => throw new PlatformNotSupportedException();

        public struct InvocationListEnumerator<TDelegate> where TDelegate : Delegate
        {
            private readonly TDelegate? _target;
            private int _index;

            internal InvocationListEnumerator(TDelegate? target)
            {
                _target = target;
                _index = -1;
            }

            public TDelegate Current => _target!;

            public bool MoveNext()
            {
                if (_target is null || _index >= 0)
                    return false;

                _index = 0;
                return true;
            }

            public readonly InvocationListEnumerator<TDelegate> GetEnumerator() => this;
        }
    }

    public abstract partial class MulticastDelegate
    {
        public sealed override bool Equals(object? obj) => base.Equals(obj);

        public sealed override int GetHashCode() => base.GetHashCode();

        public static bool operator ==(MulticastDelegate? d1, MulticastDelegate? d2)
            => d1 is null ? d2 is null : d1.Equals(d2);

        public static bool operator !=(MulticastDelegate? d1, MulticastDelegate? d2)
            => !((object?)d1 is null ? d2 is null : d1.Equals(d2));

        public override void GetObjectData(SerializationInfo info, StreamingContext context)
            => throw new PlatformNotSupportedException();
    }

    public abstract partial class TimeProvider
    {
        public DateTimeOffset GetLocalNow()
        {
            DateTimeOffset utcNow = GetUtcNow();
            return LocalTimeZone.GetUtcOffset(utcNow) is TimeSpan offset
                ? new DateTimeOffset(utcNow.UtcDateTime + offset, offset)
                : utcNow;
        }

        public virtual ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            ArgumentNullException.ThrowIfNull(callback);
            return new TimeProviderTimer(callback, state, dueTime, period);
        }

        public TimeSpan GetElapsedTime(long startingTimestamp)
            => GetElapsedTime(startingTimestamp, GetTimestamp());

        public TimeSpan GetElapsedTime(long startingTimestamp, long endingTimestamp)
        {
            double elapsedSeconds = (endingTimestamp - startingTimestamp) / (double)TimestampFrequency;
            return TimeSpan.FromSeconds(elapsedSeconds);
        }

        public static TimeProvider System { get; } = new SystemTimeProvider();

        public virtual TimeZoneInfo LocalTimeZone => TimeZoneInfo.Local;

        private sealed class SystemTimeProvider : TimeProvider
        {
        }

        private sealed class TimeProviderTimer : ITimer
        {
            private readonly Timer _timer;

            public TimeProviderTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
            {
                _timer = new Timer(_ => callback(state), dueTime, period);
            }

            public bool Change(TimeSpan dueTime, TimeSpan period)
                => _timer.Change((int)dueTime.TotalMilliseconds, (int)period.TotalMilliseconds);

            public void Dispose() => _timer.Dispose();

            public ValueTask DisposeAsync()
            {
                _timer.Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }
}

namespace System.Runtime.CompilerServices
{
    public static partial class RuntimeHelpers
    {
        public delegate void TryCode(object? userData);

        public delegate void CleanupCode(object? userData, bool exceptionThrown);

        public static new bool Equals(object? o1, object? o2) => object.Equals(o1, o2);

        public static bool IsReferenceOrContainsReferences<T>() => false;

        [System.Runtime.InteropServices.DllImport("kernel32.dll", EntryPoint = "GetCurrentThreadStackLimits")]
        private static extern unsafe void NativeGetCurrentThreadStackLimits(nuint* lowLimit, nuint* highLimit);

        public static unsafe bool TryEnsureSufficientExecutionStack()
        {
            nuint low = 0, high = 0;
            NativeGetCurrentThreadStackLimits(&low, &high);
            nuint sp = (nuint)(&low);
            if (low == 0 || sp <= low) return true;
            return (sp - low) >= 65536;
        }

        public static void EnsureSufficientExecutionStack()
        {
            if (!TryEnsureSufficientExecutionStack())
                throw new InsufficientExecutionStackException();
        }

        public static void ExecuteCodeWithGuaranteedCleanup(TryCode code, CleanupCode backoutCode, object? userData)
        {
            ArgumentNullException.ThrowIfNull(code);
            ArgumentNullException.ThrowIfNull(backoutCode);

            try
            {
                code(userData);
            }
            catch
            {
                backoutCode(userData, exceptionThrown: true);
                throw;
            }
        }

        public static void PrepareConstrainedRegions() { }

        public static void PrepareConstrainedRegionsNoOP() { }

        public static void PrepareContractedDelegate(Delegate d) { }

        public static void PrepareDelegate(Delegate d) { }

        public static void ProbeForSufficientStack() { }
    }
}

namespace System.Threading
{
    public interface ITimer : IDisposable, IAsyncDisposable
    {
        bool Change(TimeSpan dueTime, TimeSpan period);
    }
}
