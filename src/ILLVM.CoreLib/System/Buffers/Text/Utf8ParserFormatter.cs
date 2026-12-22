// Utf8ParserFormatter.cs
#nullable enable

using System.Globalization;
using System.Runtime.CompilerServices;

namespace System.Buffers.Text
{
    public readonly struct StandardFormat : IEquatable<StandardFormat>
    {
        public const byte NoPrecision = 255;
        public const byte MaxPrecision = 99;

        private readonly byte _symbol;
        private readonly byte _precision;

        public StandardFormat(char symbol, byte precision = NoPrecision)
        {
            if (symbol != (byte)symbol)
                throw new ArgumentOutOfRangeException(nameof(symbol));
            if (precision != NoPrecision && precision > MaxPrecision)
                throw new ArgumentOutOfRangeException(nameof(precision));

            _symbol = (byte)symbol;
            _precision = precision;
        }

        public char Symbol => (char)_symbol;

        public byte Precision => _precision;

        public bool HasPrecision => _precision != NoPrecision;

        public bool IsDefault => _symbol == 0 && _precision == 0;

        public static implicit operator StandardFormat(char symbol) => new StandardFormat(symbol);

        public static StandardFormat Parse(ReadOnlySpan<char> format)
        {
            if (!TryParse(format, out StandardFormat result))
                throw new FormatException("Invalid standard format.");
            return result;
        }

        public static StandardFormat Parse(string? format)
        {
            if (format is null)
                throw new ArgumentNullException(nameof(format));
            return Parse(format.AsSpan());
        }

        public static bool TryParse(ReadOnlySpan<char> format, out StandardFormat result)
        {
            result = default;

            if (format.Length == 0)
            {
                result = new StandardFormat('\0', NoPrecision);
                return true;
            }

            if (format.Length > 3)
                return false;

            char symbol = format[0];
            if (symbol != (byte)symbol)
                return false;

            byte precision = NoPrecision;
            if (format.Length == 1)
            {
                precision = NoPrecision;
            }
            else if (format.Length == 2)
            {
                char d0 = format[1];
                if ((uint)(d0 - '0') > 9)
                    return false;
                precision = (byte)(d0 - '0');
            }
            else
            {
                char d0 = format[1];
                char d1 = format[2];
                if ((uint)(d0 - '0') > 9 || (uint)(d1 - '0') > 9)
                    return false;
                precision = (byte)((d0 - '0') * 10 + (d1 - '0'));
            }

            result = new StandardFormat(symbol, precision);
            return true;
        }

        public bool Equals(StandardFormat other) => _symbol == other._symbol && _precision == other._precision;

        public override bool Equals(object? obj) => obj is StandardFormat other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(_symbol, _precision);

        public override string ToString()
        {
            if (IsDefault)
                return string.Empty;

            if (!HasPrecision)
                return Symbol.ToString();

            Span<char> buf = stackalloc char[3];
            buf[0] = Symbol;
            int len = 1;
            if (_precision >= 10)
            {
                buf[len++] = (char)('0' + (_precision / 10));
            }
            buf[len++] = (char)('0' + (_precision % 10));
            return new string(buf.Slice(0, len));
        }

        public static bool operator ==(StandardFormat left, StandardFormat right) => left.Equals(right);

        public static bool operator !=(StandardFormat left, StandardFormat right) => !left.Equals(right);
    }

    public static partial class Utf8Parser
    {
        public static bool TryParse(ReadOnlySpan<byte> source, out bool value, out int bytesConsumed, char standardFormat = '\0')
        {
            value = default;
            bytesConsumed = 0;

            if (standardFormat != '\0' && standardFormat != 'G' && standardFormat != 'l')
                return false;

            ReadOnlySpan<byte> trimmed = TrimLeadingAsciiWhitespace(source, out int leading);
            if (trimmed.Length >= 4 && EqualsAsciiCaseInsensitive4(trimmed, (byte)'t', (byte)'r', (byte)'u', (byte)'e'))
            {
                if (trimmed.Length == 4 || !IsAsciiLetterOrDigit(trimmed[4]))
                {
                    value = true;
                    bytesConsumed = leading + 4;
                    return true;
                }
            }

            if (trimmed.Length >= 5 && EqualsAsciiCaseInsensitive5(trimmed, (byte)'f', (byte)'a', (byte)'l', (byte)'s', (byte)'e'))
            {
                if (trimmed.Length == 5 || !IsAsciiLetterOrDigit(trimmed[5]))
                {
                    value = false;
                    bytesConsumed = leading + 5;
                    return true;
                }
            }

            return false;
        }

        public static bool TryParse(ReadOnlySpan<byte> source, out byte value, out int bytesConsumed, char standardFormat = '\0')
        {
            value = 0;
            if (!TryParseUInt64Core(source, out ulong tmp, out bytesConsumed, standardFormat, signed: false, allowNegative: false, out _))
                return false;
            if (tmp > byte.MaxValue)
            {
                bytesConsumed = 0;
                return false;
            }
            value = (byte)tmp;
            return true;
        }

        public static bool TryParse(ReadOnlySpan<byte> source, out sbyte value, out int bytesConsumed, char standardFormat = '\0')
        {
            value = 0;
            if (!TryParseInt64Core(source, out long tmp, out bytesConsumed, standardFormat))
                return false;
            if (tmp < sbyte.MinValue || tmp > sbyte.MaxValue)
            {
                bytesConsumed = 0;
                return false;
            }
            value = (sbyte)tmp;
            return true;
        }

        public static bool TryParse(ReadOnlySpan<byte> source, out short value, out int bytesConsumed, char standardFormat = '\0')
        {
            value = 0;
            if (!TryParseInt64Core(source, out long tmp, out bytesConsumed, standardFormat))
                return false;
            if (tmp < short.MinValue || tmp > short.MaxValue)
            {
                bytesConsumed = 0;
                return false;
            }
            value = (short)tmp;
            return true;
        }

        public static bool TryParse(ReadOnlySpan<byte> source, out ushort value, out int bytesConsumed, char standardFormat = '\0')
        {
            value = 0;
            if (!TryParseUInt64Core(source, out ulong tmp, out bytesConsumed, standardFormat, signed: false, allowNegative: false, out _))
                return false;
            if (tmp > ushort.MaxValue)
            {
                bytesConsumed = 0;
                return false;
            }
            value = (ushort)tmp;
            return true;
        }

        public static bool TryParse(ReadOnlySpan<byte> source, out int value, out int bytesConsumed, char standardFormat = '\0')
        {
            value = 0;
            if (!TryParseInt64Core(source, out long tmp, out bytesConsumed, standardFormat))
                return false;
            if (tmp < int.MinValue || tmp > int.MaxValue)
            {
                bytesConsumed = 0;
                return false;
            }
            value = (int)tmp;
            return true;
        }

        public static bool TryParse(ReadOnlySpan<byte> source, out uint value, out int bytesConsumed, char standardFormat = '\0')
        {
            value = 0;
            if (!TryParseUInt64Core(source, out ulong tmp, out bytesConsumed, standardFormat, signed: false, allowNegative: false, out _))
                return false;
            if (tmp > uint.MaxValue)
            {
                bytesConsumed = 0;
                return false;
            }
            value = (uint)tmp;
            return true;
        }

        public static bool TryParse(ReadOnlySpan<byte> source, out long value, out int bytesConsumed, char standardFormat = '\0')
            => TryParseInt64Core(source, out value, out bytesConsumed, standardFormat);

        public static bool TryParse(ReadOnlySpan<byte> source, out ulong value, out int bytesConsumed, char standardFormat = '\0')
            => TryParseUInt64Core(source, out value, out bytesConsumed, standardFormat, signed: false, allowNegative: false, out _);

        public static bool TryParse(ReadOnlySpan<byte> source, out float value, out int bytesConsumed, char standardFormat = '\0')
        {
            value = 0;
            bytesConsumed = 0;
            if (standardFormat != '\0' && standardFormat != 'G' && standardFormat != 'g' && standardFormat != 'E' && standardFormat != 'e' && standardFormat != 'F' && standardFormat != 'f')
                return false;

            int consumed = ScanFloatTokenLength(source);
            if (consumed <= 0)
                return false;

            Span<char> chars = stackalloc char[consumed];
            for (int i = 0; i < consumed; i++)
                chars[i] = (char)source[i];

            if (!float.TryParse(chars, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                return false;

            bytesConsumed = consumed;
            return true;
        }

        public static bool TryParse(ReadOnlySpan<byte> source, out double value, out int bytesConsumed, char standardFormat = '\0')
        {
            value = 0;
            bytesConsumed = 0;
            if (standardFormat != '\0' && standardFormat != 'G' && standardFormat != 'g' && standardFormat != 'E' && standardFormat != 'e' && standardFormat != 'F' && standardFormat != 'f')
                return false;

            int consumed = ScanFloatTokenLength(source);
            if (consumed <= 0)
                return false;

            Span<char> chars = stackalloc char[consumed];
            for (int i = 0; i < consumed; i++)
                chars[i] = (char)source[i];

            if (!double.TryParse(chars, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                return false;

            bytesConsumed = consumed;
            return true;
        }

        public static bool TryParse(ReadOnlySpan<byte> source, out decimal value, out int bytesConsumed, char standardFormat = '\0')
        {
            value = 0;
            bytesConsumed = 0;
            if (standardFormat != '\0' && standardFormat != 'G' && standardFormat != 'g' && standardFormat != 'E' && standardFormat != 'e' && standardFormat != 'F' && standardFormat != 'f')
                return false;

            int consumed = ScanFloatTokenLength(source);
            if (consumed <= 0)
                return false;

            Span<char> chars = stackalloc char[consumed];
            for (int i = 0; i < consumed; i++)
                chars[i] = (char)source[i];

            if (!decimal.TryParse(chars, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                return false;

            bytesConsumed = consumed;
            return true;
        }

        public static bool TryParse(ReadOnlySpan<byte> source, out Guid value, out int bytesConsumed, char standardFormat = '\0')
        {
            value = default;
            bytesConsumed = 0;

            int expectedLen;
            switch (standardFormat)
            {
                case '\0':
                case 'D':
                    expectedLen = 36;
                    break;
                case 'N':
                    expectedLen = 32;
                    break;
                case 'B':
                case 'P':
                    expectedLen = 38;
                    break;
                default:
                    return false;
            }

            if (source.Length < expectedLen)
                return false;

            Span<char> chars = stackalloc char[expectedLen];
            for (int i = 0; i < expectedLen; i++)
                chars[i] = (char)source[i];

            if (!Guid.TryParse(chars, out value))
                return false;

            bytesConsumed = expectedLen;
            return true;
        }

        public static bool TryParse(ReadOnlySpan<byte> source, out DateTime value, out int bytesConsumed, char standardFormat = '\0')
        {
            value = default;
            bytesConsumed = 0;

            if (standardFormat != '\0' && standardFormat != 'O' && standardFormat != 'o' && standardFormat != 'R' && standardFormat != 'r' && standardFormat != 'G' && standardFormat != 'l')
                return false;

            int len = ScanDateTimeTokenLength(source);
            if (len <= 0)
                return false;

            Span<char> chars = stackalloc char[len];
            for (int i = 0; i < len; i++)
                chars[i] = (char)source[i];

            DateTimeStyles styles = standardFormat == 'R' || standardFormat == 'r'
                ? DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal
                : DateTimeStyles.RoundtripKind;

            if (!DateTime.TryParse(chars, CultureInfo.InvariantCulture, styles, out value))
                return false;

            bytesConsumed = len;
            return true;
        }

        public static bool TryParse(ReadOnlySpan<byte> source, out DateTimeOffset value, out int bytesConsumed, char standardFormat = '\0')
        {
            value = default;
            bytesConsumed = 0;

            if (standardFormat != '\0' && standardFormat != 'O' && standardFormat != 'o' && standardFormat != 'R' && standardFormat != 'r' && standardFormat != 'G' && standardFormat != 'l')
                return false;

            int len = ScanDateTimeTokenLength(source);
            if (len <= 0)
                return false;

            Span<char> chars = stackalloc char[len];
            for (int i = 0; i < len; i++)
                chars[i] = (char)source[i];

            DateTimeStyles styles = standardFormat == 'R' || standardFormat == 'r'
                ? DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal
                : DateTimeStyles.RoundtripKind;

            if (!DateTimeOffset.TryParse(chars, CultureInfo.InvariantCulture, styles, out value))
                return false;

            bytesConsumed = len;
            return true;
        }

        public static bool TryParse(ReadOnlySpan<byte> source, out TimeSpan value, out int bytesConsumed, char standardFormat = '\0')
        {
            value = default;
            bytesConsumed = 0;

            if (standardFormat != '\0' && standardFormat != 'c' && standardFormat != 't' && standardFormat != 'T' && standardFormat != 'G')
                return false;

            int len = ScanTimeSpanTokenLength(source);
            if (len <= 0)
                return false;

            Span<char> chars = stackalloc char[len];
            for (int i = 0; i < len; i++)
                chars[i] = (char)source[i];

            if (!TimeSpan.TryParse(chars, CultureInfo.InvariantCulture, out value))
                return false;

            bytesConsumed = len;
            return true;
        }

        private static bool TryParseInt64Core(ReadOnlySpan<byte> source, out long value, out int bytesConsumed, char standardFormat)
        {
            value = 0;
            if (!TryParseUInt64Core(source, out ulong mag, out bytesConsumed, standardFormat, signed: true, allowNegative: true, out bool negative))
                return false;

            if (negative)
            {
                if (mag > (ulong)long.MaxValue + 1UL)
                {
                    bytesConsumed = 0;
                    return false;
                }
                value = mag == (ulong)long.MaxValue + 1UL ? long.MinValue : -(long)mag;
            }
            else
            {
                if (mag > long.MaxValue)
                {
                    bytesConsumed = 0;
                    return false;
                }
                value = (long)mag;
            }

            return true;
        }

        private static bool TryParseUInt64Core(
            ReadOnlySpan<byte> source,
            out ulong value,
            out int bytesConsumed,
            char standardFormat,
            bool signed,
            bool allowNegative,
            out bool negative)
        {
            value = 0;
            bytesConsumed = 0;
            negative = false;

            ReadOnlySpan<byte> s = TrimLeadingAsciiWhitespace(source, out int leading);
            if (s.Length == 0)
                return false;

            if (standardFormat == 'x' || standardFormat == 'X')
            {
                int i = 0;
                ulong acc = 0;
                while (i < s.Length)
                {
                    int hex = HexValue(s[i]);
                    if (hex < 0)
                        break;
                    if (acc > (ulong.MaxValue >> 4))
                        return false;
                    acc = (acc << 4) | (uint)hex;
                    i++;
                }
                if (i == 0)
                    return false;
                value = acc;
                bytesConsumed = leading + i;
                return true;
            }

            if (standardFormat != '\0' && standardFormat != 'd' && standardFormat != 'D' && standardFormat != 'n' && standardFormat != 'N')
                return false;

            int idx = 0;
            if (s[idx] == (byte)'-')
            {
                if (!allowNegative)
                    return false;
                negative = true;
                idx++;
            }
            else if (s[idx] == (byte)'+')
            {
                idx++;
            }

            if (idx >= s.Length)
                return false;

            ulong result = 0;
            int digits = 0;
            while (idx < s.Length)
            {
                byte b = s[idx];
                if (standardFormat == 'n' || standardFormat == 'N')
                {
                    if (b == (byte)',')
                    {
                        idx++;
                        continue;
                    }
                }

                uint d = (uint)(b - (byte)'0');
                if (d > 9)
                    break;

                if (result > (ulong.MaxValue - d) / 10UL)
                    return false;

                result = result * 10UL + d;
                digits++;
                idx++;
            }

            if (digits == 0)
                return false;

            if (!signed && negative && result != 0)
                return false;

            value = result;
            bytesConsumed = leading + idx;
            return true;
        }

        private static ReadOnlySpan<byte> TrimLeadingAsciiWhitespace(ReadOnlySpan<byte> source, out int leading)
        {
            int i = 0;
            while (i < source.Length && (source[i] == (byte)' ' || source[i] == (byte)'\t'))
                i++;
            leading = i;
            return source.Slice(i);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsAsciiLetterOrDigit(byte b)
            => (uint)(b - (byte)'0') <= 9 || (uint)((b | 0x20) - (byte)'a') <= 25;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool EqualsAsciiCaseInsensitive4(ReadOnlySpan<byte> s, byte a, byte b, byte c, byte d)
            => ((s[0] | 0x20) == a) && ((s[1] | 0x20) == b) && ((s[2] | 0x20) == c) && ((s[3] | 0x20) == d);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool EqualsAsciiCaseInsensitive5(ReadOnlySpan<byte> s, byte a, byte b, byte c, byte d, byte e)
            => EqualsAsciiCaseInsensitive4(s, a, b, c, d) && ((s[4] | 0x20) == e);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int HexValue(byte b)
        {
            uint d = (uint)(b - (byte)'0');
            if (d <= 9) return (int)d;
            uint lo = (uint)((b | 0x20) - (byte)'a');
            if (lo <= 5) return (int)(lo + 10);
            return -1;
        }

        private static int ScanFloatTokenLength(ReadOnlySpan<byte> source)
        {
            int i = 0;
            while (i < source.Length && (source[i] == (byte)' ' || source[i] == (byte)'\t'))
                i++;

            int start = i;
            if (i < source.Length && (source[i] == (byte)'+' || source[i] == (byte)'-'))
                i++;

            if (i + 2 < source.Length && ((source[i] | 0x20) == (byte)'n') && ((source[i + 1] | 0x20) == (byte)'a') && ((source[i + 2] | 0x20) == (byte)'n'))
                return i + 3;

            if (i + 7 < source.Length && EqualsAsciiCaseInsensitive5(source.Slice(i), (byte)'i', (byte)'n', (byte)'f', (byte)'i', (byte)'n') &&
                ((source[i + 5] | 0x20) == (byte)'i') && ((source[i + 6] | 0x20) == (byte)'t') && ((source[i + 7] | 0x20) == (byte)'y'))
                return i + 8;

            if (i + 2 < source.Length && ((source[i] | 0x20) == (byte)'i') && ((source[i + 1] | 0x20) == (byte)'n') && ((source[i + 2] | 0x20) == (byte)'f'))
                return i + 3;

            bool anyDigit = false;
            while (i < source.Length && (uint)(source[i] - (byte)'0') <= 9)
            {
                anyDigit = true;
                i++;
            }

            if (i < source.Length && source[i] == (byte)'.')
            {
                i++;
                while (i < source.Length && (uint)(source[i] - (byte)'0') <= 9)
                {
                    anyDigit = true;
                    i++;
                }
            }

            if (!anyDigit)
                return 0;

            if (i < source.Length && (source[i] == (byte)'e' || source[i] == (byte)'E'))
            {
                int expStart = i;
                i++;
                if (i < source.Length && (source[i] == (byte)'+' || source[i] == (byte)'-'))
                    i++;
                int expDigits = 0;
                while (i < source.Length && (uint)(source[i] - (byte)'0') <= 9)
                {
                    expDigits++;
                    i++;
                }
                if (expDigits == 0)
                    i = expStart;
            }

            return i - start > 0 ? i : 0;
        }

        private static int ScanDateTimeTokenLength(ReadOnlySpan<byte> source)
        {
            int i = 0;
            while (i < source.Length)
            {
                byte b = source[i];
                if ((uint)(b - (byte)'0') <= 9 ||
                    (uint)((b | 0x20) - (byte)'a') <= 25 ||
                    b == (byte)'-' || b == (byte)':' || b == (byte)'.' ||
                    b == (byte)'+' || b == (byte)',' || b == (byte)' ')
                {
                    i++;
                }
                else
                {
                    break;
                }
            }
            return i;
        }

        private static int ScanTimeSpanTokenLength(ReadOnlySpan<byte> source)
        {
            int i = 0;
            while (i < source.Length)
            {
                byte b = source[i];
                if ((uint)(b - (byte)'0') <= 9 || b == (byte)'-' || b == (byte)':' || b == (byte)'.')
                    i++;
                else
                    break;
            }
            return i;
        }
    }

    public static partial class Utf8Formatter
    {
        private static ReadOnlySpan<byte> HexLower => "0123456789abcdef"u8;
        private static ReadOnlySpan<byte> HexUpper => "0123456789ABCDEF"u8;

        public static bool TryFormat(bool value, Span<byte> destination, out int bytesWritten, StandardFormat format = default)
        {
            char symbol = format.IsDefault ? 'G' : format.Symbol;
            ReadOnlySpan<byte> literal;
            if (symbol == 'G')
                literal = value ? "True"u8 : "False"u8;
            else if (symbol == 'l')
                literal = value ? "true"u8 : "false"u8;
            else
            {
                bytesWritten = 0;
                return false;
            }

            if (destination.Length < literal.Length)
            {
                bytesWritten = 0;
                return false;
            }

            literal.CopyTo(destination);
            bytesWritten = literal.Length;
            return true;
        }

        public static bool TryFormat(byte value, Span<byte> destination, out int bytesWritten, StandardFormat format = default)
            => TryFormatUInt64Core(value, destination, out bytesWritten, format);

        public static bool TryFormat(sbyte value, Span<byte> destination, out int bytesWritten, StandardFormat format = default)
        {
            if (format.Symbol == 'x' || format.Symbol == 'X')
                return TryFormatUInt64Core((byte)value, destination, out bytesWritten, format);
            return TryFormatInt64Core(value, destination, out bytesWritten, format);
        }

        public static bool TryFormat(short value, Span<byte> destination, out int bytesWritten, StandardFormat format = default)
        {
            if (format.Symbol == 'x' || format.Symbol == 'X')
                return TryFormatUInt64Core((ushort)value, destination, out bytesWritten, format);
            return TryFormatInt64Core(value, destination, out bytesWritten, format);
        }

        public static bool TryFormat(ushort value, Span<byte> destination, out int bytesWritten, StandardFormat format = default)
            => TryFormatUInt64Core(value, destination, out bytesWritten, format);

        public static bool TryFormat(int value, Span<byte> destination, out int bytesWritten, StandardFormat format = default)
        {
            if (format.Symbol == 'x' || format.Symbol == 'X')
                return TryFormatUInt64Core((uint)value, destination, out bytesWritten, format);
            return TryFormatInt64Core(value, destination, out bytesWritten, format);
        }

        public static bool TryFormat(uint value, Span<byte> destination, out int bytesWritten, StandardFormat format = default)
            => TryFormatUInt64Core(value, destination, out bytesWritten, format);

        public static bool TryFormat(long value, Span<byte> destination, out int bytesWritten, StandardFormat format = default)
        {
            if (format.Symbol == 'x' || format.Symbol == 'X')
                return TryFormatUInt64Core((ulong)value, destination, out bytesWritten, format);
            return TryFormatInt64Core(value, destination, out bytesWritten, format);
        }

        public static bool TryFormat(ulong value, Span<byte> destination, out int bytesWritten, StandardFormat format = default)
            => TryFormatUInt64Core(value, destination, out bytesWritten, format);

        public static bool TryFormat(float value, Span<byte> destination, out int bytesWritten, StandardFormat format = default)
            => TryFormatAsciiString(value.ToString(BuildFormatString(format), CultureInfo.InvariantCulture), destination, out bytesWritten);

        public static bool TryFormat(double value, Span<byte> destination, out int bytesWritten, StandardFormat format = default)
            => TryFormatAsciiString(value.ToString(BuildFormatString(format), CultureInfo.InvariantCulture), destination, out bytesWritten);

        public static bool TryFormat(decimal value, Span<byte> destination, out int bytesWritten, StandardFormat format = default)
            => TryFormatAsciiString(value.ToString(BuildFormatString(format), CultureInfo.InvariantCulture), destination, out bytesWritten);

        private static string? BuildFormatString(StandardFormat format)
            => format.IsDefault ? null : format.ToString();

        private static bool TryFormatAsciiString(string s, Span<byte> destination, out int bytesWritten)
        {
            if (s.Length > destination.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) destination[i] = (byte)s[i];
            bytesWritten = s.Length;
            return true;
        }

        public static bool TryFormat(Guid value, Span<byte> destination, out int bytesWritten, StandardFormat format = default)
        {
            bytesWritten = 0;
            char symbol = format.IsDefault ? 'D' : format.Symbol;
            if (symbol != 'D' && symbol != 'N' && symbol != 'B' && symbol != 'P')
                return false;

            Span<char> fmtChars = stackalloc char[1] { symbol };
            Span<char> chars = stackalloc char[38];
            if (!value.TryFormat(chars, out int charLen, fmtChars))
                return false;

            if (destination.Length < charLen)
                return false;

            for (int i = 0; i < charLen; i++)
                destination[i] = (byte)chars[i];

            bytesWritten = charLen;
            return true;
        }

        public static bool TryFormat(DateTime value, Span<byte> destination, out int bytesWritten, StandardFormat format = default)
        {
            bytesWritten = 0;
            char symbol = format.IsDefault ? 'G' : format.Symbol;
            if (symbol != 'G' && symbol != 'O' && symbol != 'o' && symbol != 'R' && symbol != 'r' && symbol != 'l')
                return false;

            string fmt = symbol == 'l' ? "G" : symbol.ToString();
            Span<char> chars = stackalloc char[64];
            if (!value.TryFormat(chars, out int charLen, fmt, CultureInfo.InvariantCulture))
                return false;

            if (destination.Length < charLen)
                return false;

            for (int i = 0; i < charLen; i++)
                destination[i] = (byte)chars[i];

            bytesWritten = charLen;
            return true;
        }

        public static bool TryFormat(DateTimeOffset value, Span<byte> destination, out int bytesWritten, StandardFormat format = default)
        {
            bytesWritten = 0;
            char symbol = format.IsDefault ? 'G' : format.Symbol;
            if (symbol != 'G' && symbol != 'O' && symbol != 'o' && symbol != 'R' && symbol != 'r' && symbol != 'l')
                return false;

            string fmt = symbol == 'l' ? "G" : symbol.ToString();
            Span<char> chars = stackalloc char[64];
            if (!value.TryFormat(chars, out int charLen, fmt, CultureInfo.InvariantCulture))
                return false;

            if (destination.Length < charLen)
                return false;

            for (int i = 0; i < charLen; i++)
                destination[i] = (byte)chars[i];

            bytesWritten = charLen;
            return true;
        }

        public static bool TryFormat(TimeSpan value, Span<byte> destination, out int bytesWritten, StandardFormat format = default)
        {
            bytesWritten = 0;
            char symbol = format.IsDefault ? 'c' : format.Symbol;
            if (symbol != 'c' && symbol != 't' && symbol != 'T' && symbol != 'G')
                return false;

            string fmt = symbol.ToString();
            Span<char> chars = stackalloc char[64];
            if (!value.TryFormat(chars, out int charLen, fmt, CultureInfo.InvariantCulture))
                return false;

            if (destination.Length < charLen)
                return false;

            for (int i = 0; i < charLen; i++)
                destination[i] = (byte)chars[i];

            bytesWritten = charLen;
            return true;
        }

        private static bool TryFormatInt64Core(long value, Span<byte> destination, out int bytesWritten, StandardFormat format)
        {
            bytesWritten = 0;
            char symbol = format.IsDefault ? 'G' : format.Symbol;
            if (symbol != 'G' && symbol != 'D' && symbol != 'd' && symbol != 'N' && symbol != 'n')
                return false;

            bool negative = value < 0;
            ulong mag = negative ? (ulong)(-(value + 1)) + 1UL : (ulong)value;

            Span<byte> digits = stackalloc byte[20];
            int dLen = WriteDecimalDigits(mag, digits);
            int minDigits = (symbol == 'D' || symbol == 'd') && format.HasPrecision ? format.Precision : 1;
            if (dLen < minDigits)
                dLen = minDigits;

            int signLen = negative ? 1 : 0;
            int total = signLen + dLen;
            if (destination.Length < total)
                return false;

            int pos = 0;
            if (negative)
                destination[pos++] = (byte)'-';

            Span<byte> raw = stackalloc byte[20];
            int rawLen = WriteDecimalDigits(mag, raw);
            int pad = total - pos - rawLen;
            for (int i = 0; i < pad; i++)
                destination[pos++] = (byte)'0';
            raw.Slice(0, rawLen).CopyTo(destination.Slice(pos));

            bytesWritten = total;
            return true;
        }

        private static bool TryFormatUInt64Core(ulong value, Span<byte> destination, out int bytesWritten, StandardFormat format)
        {
            bytesWritten = 0;
            char symbol = format.IsDefault ? 'G' : format.Symbol;

            if (symbol == 'x' || symbol == 'X')
            {
                ReadOnlySpan<byte> alphabet = symbol == 'X' ? HexUpper : HexLower;
                Span<byte> hex = stackalloc byte[16];
                int hLen = 0;
                ulong tmp = value;
                do
                {
                    hex[15 - hLen] = alphabet[(int)(tmp & 0xF)];
                    hLen++;
                    tmp >>= 4;
                } while (tmp != 0);

                int minHex = format.HasPrecision ? format.Precision : 1;
                int outLen = hLen > minHex ? hLen : minHex;
                if (destination.Length < outLen)
                    return false;

                int pad = outLen - hLen;
                for (int i = 0; i < pad; i++)
                    destination[i] = (byte)'0';
                hex.Slice(16 - hLen, hLen).CopyTo(destination.Slice(pad));
                bytesWritten = outLen;
                return true;
            }

            if (symbol != 'G' && symbol != 'D' && symbol != 'd' && symbol != 'N' && symbol != 'n')
                return false;

            Span<byte> raw = stackalloc byte[20];
            int rawLen = WriteDecimalDigits(value, raw);
            int minDigits = (symbol == 'D' || symbol == 'd') && format.HasPrecision ? format.Precision : 1;
            int outLenDec = rawLen > minDigits ? rawLen : minDigits;

            if (destination.Length < outLenDec)
                return false;

            int padDec = outLenDec - rawLen;
            for (int i = 0; i < padDec; i++)
                destination[i] = (byte)'0';
            raw.Slice(0, rawLen).CopyTo(destination.Slice(padDec));

            bytesWritten = outLenDec;
            return true;
        }

        private static int WriteDecimalDigits(ulong value, Span<byte> destination)
        {
            int idx = destination.Length;
            do
            {
                ulong next = value / 10UL;
                uint rem = (uint)(value - next * 10UL);
                destination[--idx] = (byte)('0' + rem);
                value = next;
            } while (value != 0);

            int len = destination.Length - idx;
            destination.Slice(idx, len).CopyTo(destination);
            return len;
        }

        private static bool TryFormatViaInvariantChars<T>(T value, Span<byte> destination, out int bytesWritten, StandardFormat format)
            where T : ISpanFormattable
        {
            bytesWritten = 0;
            char symbol = format.IsDefault ? 'G' : format.Symbol;
            if (symbol != 'G' && symbol != 'g' && symbol != 'E' && symbol != 'e' && symbol != 'F' && symbol != 'f')
                return false;

            Span<char> fmt = stackalloc char[4];
            int fmtLen = 0;
            fmt[fmtLen++] = symbol;
            if (format.HasPrecision)
            {
                byte p = format.Precision;
                if (p >= 10)
                    fmt[fmtLen++] = (char)('0' + (p / 10));
                fmt[fmtLen++] = (char)('0' + (p % 10));
            }

            Span<char> chars = stackalloc char[64];
            if (!value.TryFormat(chars, out int charLen, fmt.Slice(0, fmtLen), CultureInfo.InvariantCulture))
                return false;

            if (destination.Length < charLen)
                return false;

            for (int i = 0; i < charLen; i++)
                destination[i] = (byte)chars[i];

            bytesWritten = charLen;
            return true;
        }
    }
}
