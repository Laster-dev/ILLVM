#nullable enable

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace System.Text
{
    public sealed class CompositeFormat
    {
        private CompositeFormat(string format, int minimumArgumentCount)
        {
            Format = format;
            MinimumArgumentCount = minimumArgumentCount;
        }

        public int MinimumArgumentCount { get; }

        public string Format { get; }

        public static CompositeFormat Parse(string format)
        {
            if (format is null)
                throw new ArgumentNullException(nameof(format));

            int maxIndex = -1;
            int i = 0;
            int len = format.Length;

            while (i < len)
            {
                char c = format[i++];
                if (c == '{')
                {
                    if (i < len && format[i] == '{')
                    {
                        i++;
                        continue;
                    }

                    int index = 0;
                    bool hasDigit = false;
                    while (i < len && char.IsAsciiDigit(format[i]))
                    {
                        hasDigit = true;
                        index = index * 10 + (format[i] - '0');
                        i++;
                    }

                    if (!hasDigit)
                        throw new FormatException("Invalid composite format string.");

                    if (index > maxIndex)
                        maxIndex = index;

                    int braceDepth = 1;
                    while (i < len && braceDepth > 0)
                    {
                        char inner = format[i++];
                        if (inner == '{')
                            braceDepth++;
                        else if (inner == '}')
                            braceDepth--;
                    }

                    if (braceDepth != 0)
                        throw new FormatException("Invalid composite format string.");
                }
                else if (c == '}')
                {
                    if (i < len && format[i] == '}')
                    {
                        i++;
                        continue;
                    }
                    throw new FormatException("Invalid composite format string.");
                }
            }

            return new CompositeFormat(format, maxIndex + 1);
        }
    }

    public abstract partial class Decoder
    {
        private DecoderFallback? _fallback;
        private DecoderFallbackBuffer? _fallbackBuffer;

        public DecoderFallback Fallback
        {
            get => _fallback ?? DecoderFallback.ReplacementFallback;
            set
            {
                _fallback = value ?? throw new ArgumentNullException(nameof(value));
                _fallbackBuffer = null;
            }
        }

        public DecoderFallbackBuffer FallbackBuffer
        {
            get
            {
                _fallbackBuffer ??= Fallback.CreateFallbackBuffer();
                return _fallbackBuffer;
            }
        }

        public virtual int GetCharCount(byte[] bytes, int index, int count, bool flush)
        {
            _ = flush;
            return GetCharCount(bytes, index, count);
        }

        public virtual int GetCharCount(ReadOnlySpan<byte> bytes, bool flush)
        {
            if (bytes.IsEmpty)
                return GetCharCount(Array.Empty<byte>(), 0, 0, flush);

            byte[] arr = bytes.ToArray();
            return GetCharCount(arr, 0, arr.Length, flush);
        }

        public unsafe virtual int GetCharCount(byte* bytes, int count, bool flush)
        {
            if (bytes is null)
                throw new ArgumentNullException(nameof(bytes));
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count));

            return GetCharCount(new ReadOnlySpan<byte>(bytes, count), flush);
        }

        public virtual int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex, bool flush)
        {
            _ = flush;
            return GetChars(bytes, byteIndex, byteCount, chars, charIndex);
        }

        public virtual int GetChars(ReadOnlySpan<byte> bytes, Span<char> chars, bool flush)
        {
            byte[] src = bytes.IsEmpty ? Array.Empty<byte>() : bytes.ToArray();
            char[] dst = new char[chars.Length];
            int written = GetChars(src, 0, src.Length, dst, 0, flush);
            if (written > chars.Length)
                throw new ArgumentException("Destination span is too short.", nameof(chars));
            dst.AsSpan(0, written).CopyTo(chars);
            return written;
        }

        public unsafe virtual int GetChars(byte* bytes, int byteCount, char* chars, int charCount, bool flush)
        {
            if (bytes is null)
                throw new ArgumentNullException(nameof(bytes));
            if (chars is null)
                throw new ArgumentNullException(nameof(chars));
            if (byteCount < 0)
                throw new ArgumentOutOfRangeException(nameof(byteCount));
            if (charCount < 0)
                throw new ArgumentOutOfRangeException(nameof(charCount));

            return GetChars(new ReadOnlySpan<byte>(bytes, byteCount), new Span<char>(chars, charCount), flush);
        }

        public virtual void Convert(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex, int charCount, bool flush, out int bytesUsed, out int charsUsed, out bool completed)
        {
            if (bytes is null)
                throw new ArgumentNullException(nameof(bytes));
            if (chars is null)
                throw new ArgumentNullException(nameof(chars));
            if (byteIndex < 0 || byteCount < 0 || byteIndex + byteCount > bytes.Length)
                throw new ArgumentOutOfRangeException(nameof(byteCount));
            if (charIndex < 0 || charCount < 0 || charIndex + charCount > chars.Length)
                throw new ArgumentOutOfRangeException(nameof(charCount));

            int availableChars = charCount;
            int currentCount = byteCount;
            while (currentCount > 0)
            {
                int needed = GetCharCount(bytes, byteIndex, currentCount, flush);
                if (needed <= availableChars)
                    break;
                currentCount /= 2;
                flush = false;
            }

            bytesUsed = currentCount;
            charsUsed = GetChars(bytes, byteIndex, bytesUsed, chars, charIndex, flush);
            completed = bytesUsed == byteCount && (!flush || FallbackBuffer.Remaining == 0);
        }

        public virtual void Convert(ReadOnlySpan<byte> bytes, Span<char> chars, bool flush, out int bytesUsed, out int charsUsed, out bool completed)
        {
            byte[] src = bytes.IsEmpty ? Array.Empty<byte>() : bytes.ToArray();
            char[] dst = new char[chars.Length];
            Convert(src, 0, src.Length, dst, 0, dst.Length, flush, out bytesUsed, out charsUsed, out completed);
            dst.AsSpan(0, charsUsed).CopyTo(chars);
        }

        public unsafe virtual void Convert(byte* bytes, int byteCount, char* chars, int charCount, bool flush, out int bytesUsed, out int charsUsed, out bool completed)
        {
            if (bytes is null)
                throw new ArgumentNullException(nameof(bytes));
            if (chars is null)
                throw new ArgumentNullException(nameof(chars));
            if (byteCount < 0)
                throw new ArgumentOutOfRangeException(nameof(byteCount));
            if (charCount < 0)
                throw new ArgumentOutOfRangeException(nameof(charCount));

            Convert(new ReadOnlySpan<byte>(bytes, byteCount), new Span<char>(chars, charCount), flush, out bytesUsed, out charsUsed, out completed);
        }
    }

    public abstract partial class DecoderFallback
    {
        public abstract DecoderFallbackBuffer CreateFallbackBuffer();
    }

    public abstract class DecoderFallbackBuffer
    {
        public abstract bool Fallback(byte[] bytesUnknown, int index);

        public abstract char GetNextChar();

        public abstract bool MovePrevious();

        public abstract int Remaining { get; }

        public virtual void Reset()
        {
            while (GetNextChar() != '\0')
            {
            }
        }

        internal unsafe virtual bool InternalFallback(byte[] bytes, byte* pBytes)
        {
            return Fallback(bytes, 0);
        }
    }

    public sealed class DecoderFallbackException : ArgumentException
    {
        public DecoderFallbackException()
            : base("Unable to translate bytes at index 0 from specified code page to Unicode.")
        {
        }

        public DecoderFallbackException(string? message)
            : base(message)
        {
        }

        public DecoderFallbackException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }

        public DecoderFallbackException(string? message, byte[]? bytesUnknown, int index)
            : base(message)
        {
            BytesUnknown = bytesUnknown;
            Index = index;
        }

        public byte[]? BytesUnknown { get; }

        public int Index { get; }
    }

    public sealed class DecoderExceptionFallback : DecoderFallback
    {
        public override int MaxCharCount => 0;

        public override DecoderFallbackBuffer CreateFallbackBuffer() => new DecoderExceptionFallbackBuffer();

        public override bool Equals(object? value) => value is DecoderExceptionFallback;

        public override int GetHashCode() => 659;
    }

    public sealed class DecoderExceptionFallbackBuffer : DecoderFallbackBuffer
    {
        public override bool Fallback(byte[] bytesUnknown, int index)
        {
            throw new DecoderFallbackException("Unable to translate bytes from specified code page to Unicode.", bytesUnknown, index);
        }

        public override char GetNextChar() => '\0';

        public override bool MovePrevious() => false;

        public override int Remaining => 0;
    }

    public sealed class DecoderReplacementFallback : DecoderFallback
    {
        public DecoderReplacementFallback()
            : this("\uFFFD")
        {
        }

        public DecoderReplacementFallback(string replacement)
        {
            DefaultString = replacement ?? throw new ArgumentNullException(nameof(replacement));
        }

        public string DefaultString { get; }

        public override int MaxCharCount => DefaultString.Length;

        public override DecoderFallbackBuffer CreateFallbackBuffer() => new DecoderReplacementFallbackBuffer(this);

        public override bool Equals(object? value) =>
            value is DecoderReplacementFallback other && DefaultString == other.DefaultString;

        public override int GetHashCode() => DefaultString.GetHashCode();
    }

    public sealed class DecoderReplacementFallbackBuffer : DecoderFallbackBuffer
    {
        private readonly string _replacement;
        private int _fallbackCount = -1;
        private int _fallbackIndex = -1;

        public DecoderReplacementFallbackBuffer(DecoderReplacementFallback fallback)
        {
            _replacement = (fallback ?? throw new ArgumentNullException(nameof(fallback))).DefaultString;
        }

        public override bool Fallback(byte[] bytesUnknown, int index)
        {
            if (_fallbackCount >= 1)
                throw new ArgumentException("Recursive fallback not allowed for bytes.");

            if (_replacement.Length == 0)
                return false;

            _fallbackCount = _replacement.Length;
            _fallbackIndex = 0;
            return true;
        }

        public override char GetNextChar()
        {
            if (_fallbackCount <= 0)
                return '\0';

            _fallbackCount--;
            return _replacement[_fallbackIndex++];
        }

        public override bool MovePrevious()
        {
            if (_fallbackIndex <= 0)
                return false;

            _fallbackIndex--;
            _fallbackCount++;
            return true;
        }

        public override int Remaining => _fallbackCount < 0 ? 0 : _fallbackCount;

        public override void Reset()
        {
            _fallbackCount = -1;
            _fallbackIndex = -1;
        }
    }

    public abstract partial class Encoder
    {
        private EncoderFallback? _fallback;
        private EncoderFallbackBuffer? _fallbackBuffer;

        public EncoderFallback Fallback
        {
            get => _fallback ?? EncoderFallback.ReplacementFallback;
            set
            {
                _fallback = value ?? throw new ArgumentNullException(nameof(value));
                _fallbackBuffer = null;
            }
        }

        public EncoderFallbackBuffer FallbackBuffer
        {
            get
            {
                _fallbackBuffer ??= Fallback.CreateFallbackBuffer();
                return _fallbackBuffer;
            }
        }

        public virtual int GetByteCount(ReadOnlySpan<char> chars, bool flush)
        {
            char[] arr = chars.IsEmpty ? Array.Empty<char>() : chars.ToArray();
            return GetByteCount(arr, 0, arr.Length, flush);
        }

        public unsafe virtual int GetByteCount(char* chars, int count, bool flush)
        {
            if (chars is null)
                throw new ArgumentNullException(nameof(chars));
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count));

            return GetByteCount(new ReadOnlySpan<char>(chars, count), flush);
        }

        public virtual int GetBytes(ReadOnlySpan<char> chars, Span<byte> bytes, bool flush)
        {
            char[] src = chars.IsEmpty ? Array.Empty<char>() : chars.ToArray();
            byte[] dst = new byte[bytes.Length];
            int written = GetBytes(src, 0, src.Length, dst, 0, flush);
            if (written > bytes.Length)
                throw new ArgumentException("Destination span is too short.", nameof(bytes));
            dst.AsSpan(0, written).CopyTo(bytes);
            return written;
        }

        public unsafe virtual int GetBytes(char* chars, int charCount, byte* bytes, int byteCount, bool flush)
        {
            if (chars is null)
                throw new ArgumentNullException(nameof(chars));
            if (bytes is null)
                throw new ArgumentNullException(nameof(bytes));
            if (charCount < 0)
                throw new ArgumentOutOfRangeException(nameof(charCount));
            if (byteCount < 0)
                throw new ArgumentOutOfRangeException(nameof(byteCount));

            return GetBytes(new ReadOnlySpan<char>(chars, charCount), new Span<byte>(bytes, byteCount), flush);
        }

        public virtual void Convert(char[] chars, int charIndex, int charCount, byte[] bytes, int byteIndex, int byteCount, bool flush, out int charsUsed, out int bytesUsed, out bool completed)
        {
            if (chars is null)
                throw new ArgumentNullException(nameof(chars));
            if (bytes is null)
                throw new ArgumentNullException(nameof(bytes));
            if (charIndex < 0 || charCount < 0 || charIndex + charCount > chars.Length)
                throw new ArgumentOutOfRangeException(nameof(charCount));
            if (byteIndex < 0 || byteCount < 0 || byteIndex + byteCount > bytes.Length)
                throw new ArgumentOutOfRangeException(nameof(byteCount));

            int availableBytes = byteCount;
            int currentCount = charCount;
            while (currentCount > 0)
            {
                int needed = GetByteCount(chars, charIndex, currentCount, flush);
                if (needed <= availableBytes)
                    break;
                currentCount /= 2;
                flush = false;
            }

            charsUsed = currentCount;
            bytesUsed = GetBytes(chars, charIndex, charsUsed, bytes, byteIndex, flush);
            completed = charsUsed == charCount && (!flush || FallbackBuffer.Remaining == 0);
        }

        public virtual void Convert(ReadOnlySpan<char> chars, Span<byte> bytes, bool flush, out int charsUsed, out int bytesUsed, out bool completed)
        {
            char[] src = chars.IsEmpty ? Array.Empty<char>() : chars.ToArray();
            byte[] dst = new byte[bytes.Length];
            Convert(src, 0, src.Length, dst, 0, dst.Length, flush, out charsUsed, out bytesUsed, out completed);
            dst.AsSpan(0, bytesUsed).CopyTo(bytes);
        }

        public unsafe virtual void Convert(char* chars, int charCount, byte* bytes, int byteCount, bool flush, out int charsUsed, out int bytesUsed, out bool completed)
        {
            if (chars is null)
                throw new ArgumentNullException(nameof(chars));
            if (bytes is null)
                throw new ArgumentNullException(nameof(bytes));
            if (charCount < 0)
                throw new ArgumentOutOfRangeException(nameof(charCount));
            if (byteCount < 0)
                throw new ArgumentOutOfRangeException(nameof(byteCount));

            Convert(new ReadOnlySpan<char>(chars, charCount), new Span<byte>(bytes, byteCount), flush, out charsUsed, out bytesUsed, out completed);
        }
    }

    public abstract partial class EncoderFallback
    {
        public abstract EncoderFallbackBuffer CreateFallbackBuffer();
    }

    public abstract class EncoderFallbackBuffer
    {
        public abstract bool Fallback(char charUnknown, int index);

        public abstract bool Fallback(char charUnknownHigh, char charUnknownLow, int index);

        public abstract char GetNextChar();

        public abstract bool MovePrevious();

        public abstract int Remaining { get; }

        public virtual void Reset()
        {
            while (GetNextChar() != '\0')
            {
            }
        }
    }

    public sealed class EncoderFallbackException : ArgumentException
    {
        public EncoderFallbackException()
            : base("Unable to translate Unicode character at index 0 to specified code page.")
        {
        }

        public EncoderFallbackException(string? message)
            : base(message)
        {
        }

        public EncoderFallbackException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }

        public EncoderFallbackException(string? message, char charUnknown, int index)
            : base(message)
        {
            CharUnknown = charUnknown;
            Index = index;
        }

        public EncoderFallbackException(string? message, char charUnknownHigh, char charUnknownLow, int index)
            : base(message)
        {
            CharUnknownHigh = charUnknownHigh;
            CharUnknownLow = charUnknownLow;
            Index = index;
        }

        public char CharUnknown { get; }

        public char CharUnknownHigh { get; }

        public char CharUnknownLow { get; }

        public int Index { get; }

        public bool IsUnknownSurrogate() => CharUnknownHigh != '\0';
    }

    public sealed class EncoderExceptionFallback : EncoderFallback
    {
        public override int MaxCharCount => 0;

        public override EncoderFallbackBuffer CreateFallbackBuffer() => new EncoderExceptionFallbackBuffer();

        public override bool Equals(object? value) => value is EncoderExceptionFallback;

        public override int GetHashCode() => 658;
    }

    public sealed class EncoderExceptionFallbackBuffer : EncoderFallbackBuffer
    {
        public override bool Fallback(char charUnknown, int index)
        {
            throw new EncoderFallbackException("Unable to translate Unicode character to specified code page.", charUnknown, index);
        }

        public override bool Fallback(char charUnknownHigh, char charUnknownLow, int index)
        {
            throw new EncoderFallbackException("Unable to translate Unicode surrogate pair to specified code page.", charUnknownHigh, charUnknownLow, index);
        }

        public override char GetNextChar() => '\0';

        public override bool MovePrevious() => false;

        public override int Remaining => 0;
    }

    public sealed class EncoderReplacementFallback : EncoderFallback
    {
        public EncoderReplacementFallback()
            : this("?")
        {
        }

        public EncoderReplacementFallback(string replacement)
        {
            DefaultString = replacement ?? throw new ArgumentNullException(nameof(replacement));
        }

        public string DefaultString { get; }

        public override int MaxCharCount => DefaultString.Length;

        public override EncoderFallbackBuffer CreateFallbackBuffer() => new EncoderReplacementFallbackBuffer(this);

        public override bool Equals(object? value) =>
            value is EncoderReplacementFallback other && DefaultString == other.DefaultString;

        public override int GetHashCode() => DefaultString.GetHashCode();
    }

    public sealed class EncoderReplacementFallbackBuffer : EncoderFallbackBuffer
    {
        private readonly string _replacement;
        private int _fallbackCount = -1;
        private int _fallbackIndex = -1;

        public EncoderReplacementFallbackBuffer(EncoderReplacementFallback fallback)
        {
            _replacement = (fallback ?? throw new ArgumentNullException(nameof(fallback))).DefaultString;
        }

        public override bool Fallback(char charUnknown, int index)
        {
            if (_fallbackCount >= 1)
                throw new ArgumentException("Recursive fallback not allowed for character.");

            if (_replacement.Length == 0)
                return false;

            _fallbackCount = _replacement.Length;
            _fallbackIndex = 0;
            return true;
        }

        public override bool Fallback(char charUnknownHigh, char charUnknownLow, int index)
        {
            if (_fallbackCount >= 1)
                throw new ArgumentException("Recursive fallback not allowed for surrogate pair.");

            if (_replacement.Length == 0)
                return false;

            _fallbackCount = _replacement.Length;
            _fallbackIndex = 0;
            return true;
        }

        public override char GetNextChar()
        {
            if (_fallbackCount <= 0)
                return '\0';

            _fallbackCount--;
            return _replacement[_fallbackIndex++];
        }

        public override bool MovePrevious()
        {
            if (_fallbackIndex <= 0)
                return false;

            _fallbackIndex--;
            _fallbackCount++;
            return true;
        }

        public override int Remaining => _fallbackCount < 0 ? 0 : _fallbackCount;

        public override void Reset()
        {
            _fallbackCount = -1;
            _fallbackIndex = -1;
        }
    }

    public sealed partial class EncodingInfo
    {
        private readonly EncodingProvider? _provider;

        public EncodingInfo(EncodingProvider provider, int codePage, string name, string displayName)
            : this(codePage, name ?? throw new ArgumentNullException(nameof(name)), displayName ?? throw new ArgumentNullException(nameof(displayName)))
        {
            _provider = provider;
        }

        public override bool Equals(object? value) =>
            value is EncodingInfo other &&
            _provider == other._provider &&
            _codePage == other._codePage &&
            _name == other._name &&
            _displayName == other._displayName;

        public override int GetHashCode() => HashCode.Combine(_provider, _codePage, _name, _displayName);
    }

    public abstract partial class EncodingProvider
    {
        public EncodingProvider()
        {
        }

        public virtual IEnumerable<EncodingInfo> GetEncodings() => Array.Empty<EncodingInfo>();

        public virtual Encoding? GetEncoding(int codepage, EncoderFallback encoderFallback, DecoderFallback decoderFallback)
        {
            Encoding? enc = GetEncoding(codepage);
            if (enc is null)
                return null;

            Encoding clone = (Encoding)enc.Clone();
            clone.EncoderFallback = encoderFallback;
            clone.DecoderFallback = decoderFallback;
            return clone;
        }

        public virtual Encoding? GetEncoding(string name, EncoderFallback encoderFallback, DecoderFallback decoderFallback)
        {
            Encoding? enc = GetEncoding(name);
            if (enc is null)
                return null;

            Encoding clone = (Encoding)enc.Clone();
            clone.EncoderFallback = encoderFallback;
            clone.DecoderFallback = decoderFallback;
            return clone;
        }
    }

    public partial struct Rune
    {
        public static bool Equals(Rune left, Rune right, StringComparison comparisonType)
        {
            return comparisonType switch
            {
                StringComparison.Ordinal => left.Value == right.Value,
                StringComparison.OrdinalIgnoreCase => ToLowerOrdinal(left).Value == ToLowerOrdinal(right).Value,
                _ => string.Compare(left.ToString(), right.ToString(), comparisonType) == 0,
            };
        }

        public static OperationStatus DecodeLastFromUtf16(ReadOnlySpan<char> source, out Rune result, out int charsConsumed)
        {
            if (source.IsEmpty)
            {
                result = default;
                charsConsumed = 0;
                return OperationStatus.Done;
            }

            char last = source[^1];
            if (char.IsLowSurrogate(last))
            {
                if (source.Length < 2)
                {
                    result = default;
                    charsConsumed = 0;
                    return OperationStatus.NeedMoreData;
                }

                char high = source[^2];
                if (!char.IsHighSurrogate(high))
                {
                    result = ReplacementChar;
                    charsConsumed = 1;
                    return OperationStatus.InvalidData;
                }

                result = new Rune(high, last);
                charsConsumed = 2;
                return OperationStatus.Done;
            }

            if (char.IsHighSurrogate(last))
            {
                result = ReplacementChar;
                charsConsumed = 1;
                return OperationStatus.InvalidData;
            }

            result = new Rune(last);
            charsConsumed = 1;
            return OperationStatus.Done;
        }

        public static OperationStatus DecodeLastFromUtf8(ReadOnlySpan<byte> source, out Rune result, out int bytesConsumed)
        {
            if (source.IsEmpty)
            {
                result = default;
                bytesConsumed = 0;
                return OperationStatus.Done;
            }

            int i = source.Length - 1;
            while (i >= 0 && (source[i] & 0xC0) == 0x80)
            {
                if (source.Length - 1 - i >= 3)
                    break;
                i--;
            }

            if (i < 0)
            {
                result = ReplacementChar;
                bytesConsumed = 1;
                return OperationStatus.InvalidData;
            }

            ReadOnlySpan<byte> tail = source.Slice(i);
            OperationStatus status = DecodeFromUtf8(tail, out result, out int consumed);
            if (status == OperationStatus.Done && consumed == tail.Length)
            {
                bytesConsumed = consumed;
                return OperationStatus.Done;
            }

            if (status == OperationStatus.NeedMoreData)
            {
                result = default;
                bytesConsumed = 0;
                return OperationStatus.NeedMoreData;
            }

            result = ReplacementChar;
            bytesConsumed = 1;
            return OperationStatus.InvalidData;
        }

        public static Rune ToLowerOrdinal(Rune value)
        {
            if (value.Value is >= 'A' and <= 'Z')
                return new Rune(value.Value + ('a' - 'A'));
            return value;
        }

        public static Rune ToUpperOrdinal(Rune value)
        {
            if (value.Value is >= 'a' and <= 'z')
                return new Rune(value.Value - ('a' - 'A'));
            return value;
        }

        public static double GetNumericValue(Rune value) => value.Value <= 0xFFFF ? char.GetNumericValue((char)value.Value) : -1.0;
    }

    public readonly struct RunePosition : IEquatable<RunePosition>
    {
        public RunePosition(Rune rune, int startIndex, int length, bool wasReplaced)
        {
            Rune = rune;
            StartIndex = startIndex;
            Length = length;
            WasReplaced = wasReplaced;
        }

        public Rune Rune { get; }

        public bool WasReplaced { get; }

        public int Length { get; }

        public int StartIndex { get; }

        public void Deconstruct(out Rune rune, out int startIndex)
        {
            rune = Rune;
            startIndex = StartIndex;
        }

        public void Deconstruct(out Rune rune, out int startIndex, out int length)
        {
            rune = Rune;
            startIndex = StartIndex;
            length = Length;
        }

        public bool Equals(RunePosition other) =>
            Rune == other.Rune &&
            StartIndex == other.StartIndex &&
            Length == other.Length &&
            WasReplaced == other.WasReplaced;

        public override int GetHashCode() => HashCode.Combine(Rune, StartIndex, Length, WasReplaced);

        public static bool operator ==(RunePosition left, RunePosition right) => left.Equals(right);

        public static bool operator !=(RunePosition left, RunePosition right) => !left.Equals(right);

        public static Utf16Enumerator EnumerateUtf16(ReadOnlySpan<char> source) => new Utf16Enumerator(source);

        public static Utf8Enumerator EnumerateUtf8(ReadOnlySpan<byte> source) => new Utf8Enumerator(source);

        public ref struct Utf16Enumerator
        {
            private readonly ReadOnlySpan<char> _source;
            private int _index;
            private RunePosition _current;

            internal Utf16Enumerator(ReadOnlySpan<char> source)
            {
                _source = source;
                _index = 0;
                _current = default;
            }

            public RunePosition Current => _current;

            public Utf16Enumerator GetEnumerator() => this;

            public bool MoveNext()
            {
                if (_index >= _source.Length)
                    return false;

                int start = _index;
                OperationStatus status = Rune.DecodeFromUtf16(_source.Slice(start), out Rune rune, out int consumed);
                if (status == OperationStatus.Done && consumed > 0)
                {
                    _current = new RunePosition(rune, start, consumed, wasReplaced: false);
                    _index += consumed;
                }
                else
                {
                    int len = consumed > 0 ? consumed : 1;
                    _current = new RunePosition(Rune.ReplacementChar, start, len, wasReplaced: true);
                    _index += len;
                }

                return true;
            }
        }

        public ref struct Utf8Enumerator
        {
            private readonly ReadOnlySpan<byte> _source;
            private int _index;
            private RunePosition _current;

            internal Utf8Enumerator(ReadOnlySpan<byte> source)
            {
                _source = source;
                _index = 0;
                _current = default;
            }

            public RunePosition Current => _current;

            public Utf8Enumerator GetEnumerator() => this;

            public bool MoveNext()
            {
                if (_index >= _source.Length)
                    return false;

                int start = _index;
                OperationStatus status = Rune.DecodeFromUtf8(_source.Slice(start), out Rune rune, out int consumed);
                if (status == OperationStatus.Done && consumed > 0)
                {
                    _current = new RunePosition(rune, start, consumed, wasReplaced: false);
                    _index += consumed;
                }
                else
                {
                    int len = consumed > 0 ? consumed : 1;
                    _current = new RunePosition(Rune.ReplacementChar, start, len, wasReplaced: true);
                    _index += len;
                }

                return true;
            }
        }
    }
}

namespace System.Text.Unicode
{
    public static class Utf16
    {
        public static bool IsValid(ReadOnlySpan<char> value) => IndexOfInvalidSubsequence(value) < 0;

        public static int IndexOfInvalidSubsequence(ReadOnlySpan<char> value)
        {
            int i = 0;
            while (i < value.Length)
            {
                char c = value[i];
                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 >= value.Length || !char.IsLowSurrogate(value[i + 1]))
                        return i;
                    i += 2;
                }
                else if (char.IsLowSurrogate(c))
                {
                    return i;
                }
                else
                {
                    i++;
                }
            }

            return -1;
        }
    }

    public static class Utf8
    {
        public static bool IsValid(ReadOnlySpan<byte> value) => IndexOfInvalidSubsequence(value) < 0;

        public static int IndexOfInvalidSubsequence(ReadOnlySpan<byte> value)
        {
            int i = 0;
            while (i < value.Length)
            {
                OperationStatus status = Rune.DecodeFromUtf8(value.Slice(i), out _, out int consumed);
                if (status != OperationStatus.Done || consumed <= 0)
                    return i;
                i += consumed;
            }

            return -1;
        }

        public static OperationStatus FromUtf16(
            ReadOnlySpan<char> source,
            Span<byte> destination,
            out int charsRead,
            out int bytesWritten,
            bool replaceInvalidSequences = true,
            bool isFinalBlock = true)
        {
            charsRead = 0;
            bytesWritten = 0;

            while (charsRead < source.Length)
            {
                OperationStatus status = Rune.DecodeFromUtf16(source.Slice(charsRead), out Rune rune, out int consumed);
                if (status == OperationStatus.NeedMoreData)
                {
                    if (!isFinalBlock)
                        return OperationStatus.NeedMoreData;

                    if (!replaceInvalidSequences)
                        return OperationStatus.InvalidData;

                    rune = Rune.ReplacementChar;
                    consumed = source.Length - charsRead;
                }
                else if (status != OperationStatus.Done)
                {
                    if (!replaceInvalidSequences)
                        return OperationStatus.InvalidData;

                    rune = Rune.ReplacementChar;
                    consumed = consumed > 0 ? consumed : 1;
                }

                if (!rune.TryEncodeToUtf8(destination.Slice(bytesWritten), out int written))
                    return OperationStatus.DestinationTooSmall;

                charsRead += consumed;
                bytesWritten += written;
            }

            return OperationStatus.Done;
        }

        public static OperationStatus ToUtf16(
            ReadOnlySpan<byte> source,
            Span<char> destination,
            out int bytesRead,
            out int charsWritten,
            bool replaceInvalidSequences = true,
            bool isFinalBlock = true)
        {
            bytesRead = 0;
            charsWritten = 0;

            while (bytesRead < source.Length)
            {
                OperationStatus status = Rune.DecodeFromUtf8(source.Slice(bytesRead), out Rune rune, out int consumed);
                if (status == OperationStatus.NeedMoreData)
                {
                    if (!isFinalBlock)
                        return OperationStatus.NeedMoreData;

                    if (!replaceInvalidSequences)
                        return OperationStatus.InvalidData;

                    rune = Rune.ReplacementChar;
                    consumed = source.Length - bytesRead;
                }
                else if (status != OperationStatus.Done)
                {
                    if (!replaceInvalidSequences)
                        return OperationStatus.InvalidData;

                    rune = Rune.ReplacementChar;
                    consumed = consumed > 0 ? consumed : 1;
                }

                if (!rune.TryEncodeToUtf16(destination.Slice(charsWritten), out int written))
                    return OperationStatus.DestinationTooSmall;

                bytesRead += consumed;
                charsWritten += written;
            }

            return OperationStatus.Done;
        }

        public static bool TryWrite(
            Span<byte> destination,
            IFormatProvider? provider,
            [InterpolatedStringHandlerArgument(nameof(destination), nameof(provider))] ref TryWriteInterpolatedStringHandler handler,
            out int bytesWritten)
        {
            bytesWritten = handler._pos;
            return handler._success;
        }

        public static bool TryWrite(
            Span<byte> destination,
            [InterpolatedStringHandlerArgument(nameof(destination))] ref TryWriteInterpolatedStringHandler handler,
            out int bytesWritten)
        {
            bytesWritten = handler._pos;
            return handler._success;
        }

        [InterpolatedStringHandler]
        public ref struct TryWriteInterpolatedStringHandler
        {
            private readonly Span<byte> _destination;
            private readonly IFormatProvider? _provider;
            internal int _pos;
            internal bool _success;

            public TryWriteInterpolatedStringHandler(int literalLength, int formattedCount, Span<byte> destination)
            {
                _destination = destination;
                _provider = null;
                _pos = 0;
                _success = true;
            }

            public TryWriteInterpolatedStringHandler(int literalLength, int formattedCount, Span<byte> destination, IFormatProvider? provider)
            {
                _destination = destination;
                _provider = provider;
                _pos = 0;
                _success = true;
            }

            public bool AppendLiteral(string value)
            {
                if (!_success)
                    return false;

                OperationStatus status = FromUtf16(value.AsSpan(), _destination.Slice(_pos), out _, out int written);
                if (status != OperationStatus.Done)
                {
                    _success = false;
                    return false;
                }

                _pos += written;
                return true;
            }

            public bool AppendFormatted<T>(T value)
            {
                if (!_success)
                    return false;

                string text = value is IFormattable formattable
                    ? formattable.ToString(null, _provider)
                    : value?.ToString() ?? string.Empty;

                return AppendLiteral(text);
            }

            public bool AppendFormatted<T>(T value, string? format)
            {
                if (!_success)
                    return false;

                string text = value is IFormattable formattable
                    ? formattable.ToString(format, _provider)
                    : value?.ToString() ?? string.Empty;

                return AppendLiteral(text);
            }
        }
    }
}

namespace System
{
    public struct UriCreationOptions
    {
        public bool DangerousDisablePathAndQueryCanonicalization { get; set; }
    }

    public class UriFormatException : FormatException
    {
        public UriFormatException()
            : base("Invalid URI: The format of the URI could not be determined.")
        {
        }

        public UriFormatException(string? textString)
            : base(textString)
        {
        }

        public UriFormatException(string? textString, Exception? e)
            : base(textString, e)
        {
        }
    }

    public enum UriPartial
    {
        Scheme = 0,
        Authority = 1,
        Path = 2,
        Query = 3,
    }

    public abstract class UriParser
    {
        private static readonly Dictionary<string, (UriParser Parser, int DefaultPort)> s_schemeTable =
            new(StringComparer.OrdinalIgnoreCase);

        protected UriParser()
        {
        }

        public static bool IsKnownScheme(string schemeName)
        {
            if (string.IsNullOrEmpty(schemeName))
                throw new ArgumentNullException(nameof(schemeName));

            return s_schemeTable.ContainsKey(schemeName);
        }

        public static void Register(UriParser uriParser, string schemeName, int defaultPort)
        {
            if (uriParser is null)
                throw new ArgumentNullException(nameof(uriParser));
            if (string.IsNullOrEmpty(schemeName))
                throw new ArgumentNullException(nameof(schemeName));
            if (defaultPort is < -1 or > 65535)
                throw new ArgumentOutOfRangeException(nameof(defaultPort));

            s_schemeTable[schemeName] = (uriParser, defaultPort);
        }

        protected virtual UriParser OnNewUri() => this;

        protected virtual void OnRegister(string schemeName, int defaultPort)
        {
        }

        protected virtual void InitializeAndValidate(Uri uri, out UriFormatException? parsingError)
        {
            parsingError = null;
        }

        protected virtual string Resolve(Uri baseUri, Uri? relativeUri, out UriFormatException? parsingError)
        {
            parsingError = null;
            throw new NotSupportedException();
        }

        protected virtual string GetComponents(Uri uri, UriComponents components, UriFormat format)
        {
            throw new NotSupportedException();
        }

        protected virtual bool IsWellFormedOriginalString(Uri uri) => uri.IsWellFormedOriginalString();
    }

    [Flags]
    public enum GenericUriParserOptions
    {
        Default = 0,
        GenericAuthority = 1,
        AllowEmptyAuthority = 2,
        NoUserInfo = 4,
        NoPort = 8,
        NoQuery = 16,
        NoFragment = 32,
        DontConvertPathBackslashes = 64,
        DontCompressPath = 128,
        DontUnescapePathDotsAndSlashes = 256,
        Idn = 512,
        IriParsing = 1024,
    }

    public class GenericUriParser : UriParser
    {
        public GenericUriParser(GenericUriParserOptions options)
        {
        }
    }

    public class FileStyleUriParser : UriParser
    {
    }

    public class FtpStyleUriParser : UriParser
    {
    }

    public class GopherStyleUriParser : UriParser
    {
    }

    public class HttpStyleUriParser : UriParser
    {
    }

    public class LdapStyleUriParser : UriParser
    {
    }

    public class NetPipeStyleUriParser : UriParser
    {
    }

    public class NetTcpStyleUriParser : UriParser
    {
    }

    public class NewsStyleUriParser : UriParser
    {
    }

    public partial class Uri
    {
        public static readonly string UriSchemeData = "data";

        public Uri(Uri baseUri, string? relativeUri, bool dontEscape)
            : this(baseUri, relativeUri)
        {
        }

        public Uri(string uriString, bool dontEscape)
            : this(uriString)
        {
        }

        public Uri(string uriString, in UriCreationOptions creationOptions)
            : this(uriString)
        {
        }

        public bool UserEscaped => false;

        public string IdnHost => new System.Globalization.IdnMapping().GetAscii(Host);

        public bool TryFormat(Span<char> destination, out int charsWritten)
        {
            string s = OriginalString;
            if (s.Length > destination.Length)
            {
                charsWritten = 0;
                return false;
            }

            s.AsSpan().CopyTo(destination);
            charsWritten = s.Length;
            return true;
        }

        public static bool TryCreate(
            [NotNullWhen(true)] string? uriString,
            in UriCreationOptions creationOptions,
            [NotNullWhen(true)] out Uri? result)
        {
            return TryCreate(uriString, UriKind.Absolute, out result);
        }

        public static bool TryEscapeDataString(ReadOnlySpan<char> stringToEscape, Span<char> destination, out int charsWritten)
        {
            string escaped = EscapeDataString(stringToEscape.ToString());
            if (escaped.Length > destination.Length)
            {
                charsWritten = 0;
                return false;
            }

            escaped.AsSpan().CopyTo(destination);
            charsWritten = escaped.Length;
            return true;
        }

        public static bool TryUnescapeDataString(ReadOnlySpan<char> stringToUnescape, Span<char> destination, out int charsWritten)
        {
            string unescaped = UnescapeDataString(stringToUnescape.ToString());
            if (unescaped.Length > destination.Length)
            {
                charsWritten = 0;
                return false;
            }

            unescaped.AsSpan().CopyTo(destination);
            charsWritten = unescaped.Length;
            return true;
        }

        public static string EscapeUriString(string stringToEscape)
        {
            if (stringToEscape is null)
                throw new ArgumentNullException(nameof(stringToEscape));

            return EscapeDataString(stringToEscape);
        }

        public string GetLeftPart(UriPartial part)
        {
            return part switch
            {
                UriPartial.Scheme => $"{Scheme}{SchemeDelimiter}",
                UriPartial.Authority => $"{Scheme}{SchemeDelimiter}{Authority}",
                UriPartial.Path => $"{Scheme}{SchemeDelimiter}{Authority}{AbsolutePath}",
                UriPartial.Query => $"{Scheme}{SchemeDelimiter}{Authority}{AbsolutePath}{Query}",
                _ => throw new ArgumentOutOfRangeException(nameof(part)),
            };
        }

        public string MakeRelative(Uri toUri)
        {
            if (toUri is null)
                throw new ArgumentNullException(nameof(toUri));

            if (!IsAbsoluteUri || !toUri.IsAbsoluteUri)
                return toUri.OriginalString;

            if (!string.Equals(Scheme, toUri.Scheme, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(Host, toUri.Host, StringComparison.OrdinalIgnoreCase))
                return toUri.OriginalString;

            return toUri.AbsolutePath;
        }
    }

    public partial class UriBuilder
    {
        public override bool Equals(object? rval) =>
            rval is UriBuilder other && Uri.Equals(other.Uri);

        public override int GetHashCode() => Uri.GetHashCode();
    }
}
