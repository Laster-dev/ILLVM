#nullable enable

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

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
        private const int PunycodeBase = 36;
        private const int PunycodeTMin = 1;
        private const int PunycodeTMax = 26;
        private const int PunycodeSkew = 38;
        private const int PunycodeDamp = 700;
        private const int PunycodeInitialBias = 72;
        private const int PunycodeInitialN = 128;
        private const int MaxIdnLabelLength = 63;
        private const int MaxIdnDomainLength = 255;

        public bool TryGetAscii(ReadOnlySpan<char> unicode, Span<char> ascii, out int charsWritten)
        {
            charsWritten = 0;
            if (unicode.IsEmpty)
                return false;

            int writePos = 0;
            int labelStart = 0;
            var codePoints = new List<int>();
            var encodedLabel = new StringBuilder();

            for (int i = 0; i <= unicode.Length; i++)
            {
                bool atEnd = i == unicode.Length;
                bool isDot = !atEnd && IsLabelSeparator(unicode[i]);
                if (!atEnd && !isDot)
                    continue;

                ReadOnlySpan<char> label = unicode.Slice(labelStart, i - labelStart);
                if (label.IsEmpty)
                {
                    if (atEnd && labelStart > 0)
                        break; // Trailing dot already emitted.
                    throw new ArgumentException("An empty label is not a valid domain name.", nameof(unicode));
                }

                bool hasNonAscii = false;
                for (int j = 0; j < label.Length; j++)
                {
                    if (label[j] >= 0x80)
                    {
                        hasNonAscii = true;
                        break;
                    }
                }

                if (!hasNonAscii)
                {
                    if (label.Length > MaxIdnLabelLength)
                        throw new ArgumentException("IDN label exceeds maximum length of 63 characters.", nameof(unicode));

                    if (UseStd3AsciiRules)
                        ValidateStd3Label(label);

                    if (writePos + label.Length > ascii.Length)
                    {
                        charsWritten = 0;
                        return false;
                    }

                    label.CopyTo(ascii.Slice(writePos));
                    writePos += label.Length;
                }
                else
                {
                    codePoints.Clear();
                    for (int j = 0; j < label.Length; j++)
                    {
                        char c = label[j];
                        if (char.IsHighSurrogate(c))
                        {
                            if (j + 1 >= label.Length || !char.IsLowSurrogate(label[j + 1]))
                                throw new ArgumentException("Invalid UTF-16 surrogate in IDN label.", nameof(unicode));
                            codePoints.Add(char.ConvertToUtf32(c, label[++j]));
                        }
                        else if (char.IsLowSurrogate(c))
                        {
                            throw new ArgumentException("Invalid UTF-16 surrogate in IDN label.", nameof(unicode));
                        }
                        else if (c is >= 'A' and <= 'Z')
                        {
                            codePoints.Add(c + ('a' - 'A'));
                        }
                        else
                        {
                            codePoints.Add(c);
                        }
                    }

                    encodedLabel.Clear();
                    encodedLabel.Append("xn--");
                    PunycodeEncode(codePoints, encodedLabel);

                    if (encodedLabel.Length > MaxIdnLabelLength)
                        throw new ArgumentException("Encoded Punycode label exceeds maximum length of 63 characters.", nameof(unicode));

                    if (UseStd3AsciiRules)
                        ValidateStd3Label(encodedLabel.ToString().AsSpan());

                    if (writePos + encodedLabel.Length > ascii.Length)
                    {
                        charsWritten = 0;
                        return false;
                    }

                    for (int j = 0; j < encodedLabel.Length; j++)
                        ascii[writePos + j] = encodedLabel[j];
                    writePos += encodedLabel.Length;
                }

                if (isDot)
                {
                    if (writePos >= ascii.Length)
                    {
                        charsWritten = 0;
                        return false;
                    }
                    ascii[writePos++] = '.';
                }

                if (writePos > MaxIdnDomainLength)
                    throw new ArgumentException("Encoded domain name exceeds maximum length.", nameof(unicode));

                labelStart = i + 1;
            }

            charsWritten = writePos;
            return true;
        }

        public bool TryGetUnicode(ReadOnlySpan<char> ascii, Span<char> unicode, out int charsWritten)
        {
            charsWritten = 0;
            if (ascii.IsEmpty)
                return false;

            int writePos = 0;
            int labelStart = 0;
            var decodedPoints = new List<int>();

            for (int i = 0; i <= ascii.Length; i++)
            {
                bool atEnd = i == ascii.Length;
                bool isDot = !atEnd && IsLabelSeparator(ascii[i]);
                if (!atEnd && !isDot)
                    continue;

                ReadOnlySpan<char> label = ascii.Slice(labelStart, i - labelStart);
                if (label.IsEmpty)
                {
                    if (atEnd && labelStart > 0)
                        break; // Trailing dot already emitted.
                    throw new ArgumentException("An empty label is not a valid domain name.", nameof(ascii));
                }

                if (label.Length > MaxIdnLabelLength)
                    throw new ArgumentException("IDN label exceeds maximum length of 63 characters.", nameof(ascii));

                if (IsAcePrefix(label))
                {
                    ReadOnlySpan<char> puny = label.Slice(4);
                    decodedPoints.Clear();
                    PunycodeDecode(puny, decodedPoints);

                    for (int j = 0; j < decodedPoints.Count; j++)
                    {
                        int cp = decodedPoints[j];
                        if (cp <= 0xFFFF)
                        {
                            if (writePos >= unicode.Length)
                            {
                                charsWritten = 0;
                                return false;
                            }
                            unicode[writePos++] = (char)cp;
                        }
                        else
                        {
                            if (writePos + 2 > unicode.Length)
                            {
                                charsWritten = 0;
                                return false;
                            }
                            int offset = cp - 0x10000;
                            unicode[writePos++] = (char)(0xD800 + (offset >> 10));
                            unicode[writePos++] = (char)(0xDC00 + (offset & 0x3FF));
                        }
                    }
                }
                else
                {
                    if (UseStd3AsciiRules)
                        ValidateStd3Label(label);

                    if (writePos + label.Length > unicode.Length)
                    {
                        charsWritten = 0;
                        return false;
                    }

                    label.CopyTo(unicode.Slice(writePos));
                    writePos += label.Length;
                }

                if (isDot)
                {
                    if (writePos >= unicode.Length)
                    {
                        charsWritten = 0;
                        return false;
                    }
                    unicode[writePos++] = '.';
                }

                labelStart = i + 1;
            }

            charsWritten = writePos;
            return true;
        }

        private static bool IsLabelSeparator(char c)
            => c == '.' || c == '\u3002' || c == '\uFF0E' || c == '\uFF61';

        private static bool IsAcePrefix(ReadOnlySpan<char> label)
            => label.Length >= 4 &&
               (label[0] == 'x' || label[0] == 'X') &&
               (label[1] == 'n' || label[1] == 'N') &&
               label[2] == '-' &&
               label[3] == '-';

        private static void ValidateStd3Label(ReadOnlySpan<char> label)
        {
            if (label[0] == '-' || label[^1] == '-')
                throw new ArgumentException("STD3 ASCII rules disallow leading or trailing hyphens.");

            for (int i = 0; i < label.Length; i++)
            {
                char c = label[i];
                bool valid = (c is >= 'a' and <= 'z') || (c is >= 'A' and <= 'Z') || (c is >= '0' and <= '9') || c == '-';
                if (!valid)
                    throw new ArgumentException("Label contains a character disallowed by STD3 ASCII rules.");
            }
        }

        private static int PunycodeAdapt(int delta, int numPoints, bool firstTime)
        {
            delta = firstTime ? delta / PunycodeDamp : delta >> 1;
            delta += delta / numPoints;
            int k = 0;
            while (delta > ((PunycodeBase - PunycodeTMin) * PunycodeTMax) / 2)
            {
                delta /= PunycodeBase - PunycodeTMin;
                k += PunycodeBase;
            }
            return k + ((PunycodeBase - PunycodeTMin + 1) * delta) / (delta + PunycodeSkew);
        }

        private static char EncodePunycodeDigit(int d)
            => (char)(d < 26 ? 'a' + d : '0' + (d - 26));

        private static int DecodePunycodeDigit(char c)
        {
            if (c is >= 'a' and <= 'z') return c - 'a';
            if (c is >= 'A' and <= 'Z') return c - 'A';
            if (c is >= '0' and <= '9') return 26 + (c - '0');
            return -1;
        }

        private static void PunycodeEncode(List<int> input, StringBuilder output)
        {
            int n = PunycodeInitialN;
            int delta = 0;
            int bias = PunycodeInitialBias;
            int basicCount = 0;

            for (int i = 0; i < input.Count; i++)
            {
                if (input[i] < 0x80)
                {
                    output.Append((char)input[i]);
                    basicCount++;
                }
            }

            int h = basicCount;
            if (basicCount > 0)
                output.Append('-');

            while (h < input.Count)
            {
                int m = int.MaxValue;
                for (int i = 0; i < input.Count; i++)
                {
                    int cp = input[i];
                    if (cp >= n && cp < m)
                        m = cp;
                }

                if (m - n > (int.MaxValue - delta) / (h + 1))
                    throw new ArgumentException("Punycode encoding overflow.");

                delta += (m - n) * (h + 1);
                n = m;

                for (int i = 0; i < input.Count; i++)
                {
                    int cp = input[i];
                    if (cp < n)
                    {
                        if (delta == int.MaxValue)
                            throw new ArgumentException("Punycode encoding overflow.");
                        delta++;
                    }
                    else if (cp == n)
                    {
                        int q = delta;
                        for (int k = PunycodeBase; ; k += PunycodeBase)
                        {
                            int t = k <= bias ? PunycodeTMin : (k >= bias + PunycodeTMax ? PunycodeTMax : k - bias);
                            if (q < t)
                                break;
                            output.Append(EncodePunycodeDigit(t + (q - t) % (PunycodeBase - t)));
                            q = (q - t) / (PunycodeBase - t);
                        }
                        output.Append(EncodePunycodeDigit(q));
                        bias = PunycodeAdapt(delta, h + 1, h == basicCount);
                        delta = 0;
                        h++;
                    }
                }

                delta++;
                n++;
            }
        }

        private static void PunycodeDecode(ReadOnlySpan<char> input, List<int> output)
        {
            int delim = input.LastIndexOf('-');
            if (delim > 0)
            {
                for (int j = 0; j < delim; j++)
                {
                    if (input[j] >= 0x80)
                        throw new ArgumentException("Invalid non-ASCII character in Punycode basic section.");
                    output.Add(input[j]);
                }
            }

            int index = delim >= 0 ? delim + 1 : 0;
            int n = PunycodeInitialN;
            int i = 0;
            int bias = PunycodeInitialBias;

            while (index < input.Length)
            {
                int oldi = i;
                int w = 1;

                for (int k = PunycodeBase; ; k += PunycodeBase)
                {
                    if (index >= input.Length)
                        throw new ArgumentException("Truncated Punycode sequence.");

                    int digit = DecodePunycodeDigit(input[index++]);
                    if (digit < 0)
                        throw new ArgumentException("Invalid Punycode digit.");

                    if (digit > (int.MaxValue - i) / w)
                        throw new ArgumentException("Punycode decoding overflow.");

                    i += digit * w;

                    int t = k <= bias ? PunycodeTMin : (k >= bias + PunycodeTMax ? PunycodeTMax : k - bias);
                    if (digit < t)
                        break;

                    if (w > int.MaxValue / (PunycodeBase - t))
                        throw new ArgumentException("Punycode decoding overflow.");

                    w *= PunycodeBase - t;
                }

                int outLen = output.Count + 1;
                bias = PunycodeAdapt(i - oldi, outLen, oldi == 0);

                if (i / outLen > int.MaxValue - n)
                    throw new ArgumentException("Punycode decoding overflow.");

                n += i / outLen;
                i %= outLen;

                if (!Rune.IsValid(n) || n < 0x80)
                    throw new ArgumentException("Decoded Punycode scalar value is invalid.");

                output.Insert(i++, n);
            }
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
