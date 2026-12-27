using System.Globalization;
using System.Runtime.CompilerServices;

namespace System
{
    /// <summary>表示 64 位有符号整数（100% 对齐 .NET 11 System.Int64，零装箱）。</summary>
    public partial struct Int64 : IComparable<long>, IEquatable<long>
    {
        public const long MinValue = -9223372036854775808L;
        public const long MaxValue = 9223372036854775807L;

        public TypeCode GetTypeCode() => TypeCode.Int64;
        public int CompareTo(long value) => this < value ? -1 : (this > value ? 1 : 0);
        public bool Equals(long obj) => this == obj;
        public override int GetHashCode() => unchecked((int)this) ^ (int)(this >> 32);

        public override string ToString() => RuntimeHelpers.Int64ToString(this);
        public string ToString(IFormatProvider provider) => RuntimeHelpers.Int64ToString(this);
        public string ToString(string format) => ToString(format, null);
        public string ToString(string format, IFormatProvider provider)
        {
            if (string.IsNullOrEmpty(format) || format == "G" || format == "g" || format == "D" || format == "d")
                return RuntimeHelpers.Int64ToString(this);
            char fmt = format[0];
            int minDigits = 0;
            if (format.Length > 1) int.TryParse(format.Substring(1), out minDigits);
            if (fmt == 'X' || fmt == 'x')
            {
                string hex = Convert.ToString(this, 16);
                if (fmt == 'X') hex = hex.ToUpper();
                if (minDigits > hex.Length) hex = hex.PadLeft(minDigits, '0');
                return hex;
            }
            if (fmt == 'B' || fmt == 'b')
            {
                string bin = Convert.ToString(this, 2);
                if (minDigits > bin.Length) bin = bin.PadLeft(minDigits, '0');
                return bin;
            }
            string dec = RuntimeHelpers.Int64ToString(this);
            return minDigits > dec.Length ? dec.PadLeft(minDigits, '0') : dec;
        }

        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format = default, IFormatProvider provider = null)
        {
            string s = ToString(format.Length > 0 ? new string(format) : null, provider);
            if (destination.Length < s.Length) { charsWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) destination[i] = s[i];
            charsWritten = s.Length;
            return true;
        }

        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format = default, IFormatProvider provider = null)
        {
            string s = ToString(format.Length > 0 ? new string(format) : null, provider);
            if (utf8Destination.Length < s.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) utf8Destination[i] = (byte)s[i];
            bytesWritten = s.Length;
            return true;
        }

        public static long Parse(string s) => Parse(s, NumberStyles.Integer, null);
        public static long Parse(string s, NumberStyles style) => Parse(s, style, null);
        public static long Parse(string s, IFormatProvider provider) => Parse(s, NumberStyles.Integer, provider);
        public static long Parse(string s, NumberStyles style, IFormatProvider provider)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (!TryParse(s, style, provider, out long r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }
        public static long Parse(ReadOnlySpan<char> s, IFormatProvider provider = null) => Parse(s, NumberStyles.Integer, provider);
        public static long Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(s, style, provider, out long r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }
        public static long Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider = null) => Parse(utf8Text, NumberStyles.Integer, provider);
        public static long Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out long r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }

        public static bool TryParse(string s, out long result) => TryParse(s, NumberStyles.Integer, null, out result);
        public static bool TryParse(string s, IFormatProvider provider, out long result) => TryParse(s, NumberStyles.Integer, provider, out result);
        public static bool TryParse(string s, NumberStyles style, IFormatProvider provider, out long result)
        {
            if (s == null) { result = 0; return false; }
            return TryParsePartial(s, style, provider, out result, out int c) && c == s.Length;
        }
        public static bool TryParse(ReadOnlySpan<char> s, out long result) => TryParse(s, NumberStyles.Integer, null, out result);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider provider, out long result) => TryParse(s, NumberStyles.Integer, provider, out result);
        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out long result)
            => TryParsePartial(s, style, provider, out result, out int c) && c == s.Length;
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out long result) => TryParse(utf8Text, NumberStyles.Integer, null, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider, out long result) => TryParse(utf8Text, NumberStyles.Integer, provider, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out long result)
            => TryParsePartial(utf8Text, style, provider, out result, out int c) && c == utf8Text.Length;

        public static bool TryParsePartial(string s, NumberStyles style, IFormatProvider provider, out long result, out int charsConsumed)
        {
            if (s == null) { result = 0; charsConsumed = 0; return false; }
            return TryParsePartial(s.AsSpan(), style, provider, out result, out charsConsumed);
        }

        public static bool TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out long result, out int bytesConsumed)
        {
            char[] buf = new char[utf8Text.Length];
            for (int i = 0; i < utf8Text.Length; i++) buf[i] = (char)utf8Text[i];
            return TryParsePartial(new ReadOnlySpan<char>(buf), style, provider, out result, out bytesConsumed);
        }

        public static bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out long result, out int charsConsumed)
        {
            result = 0;
            charsConsumed = 0;
            int len = s.Length, i = 0;
            if ((style & NumberStyles.AllowLeadingWhite) != 0)
                while (i < len && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
            if (i >= len) return false;

            if ((style & NumberStyles.AllowHexSpecifier) != 0 || (style & NumberStyles.AllowBinarySpecifier) != 0)
            {
                if (!ulong.TryParsePartial(s, style, provider, out ulong u, out charsConsumed)) return false;
                result = unchecked((long)u);
                return true;
            }

            bool neg = false;
            if ((style & NumberStyles.AllowLeadingSign) != 0)
            {
                if (s[i] == '-') { neg = true; i++; }
                else if (s[i] == '+') { i++; }
            }
            if (i >= len || s[i] < '0' || s[i] > '9') return false;

            ulong acc = 0;
            ulong limit = neg ? 9223372036854775808UL : 9223372036854775807UL;
            while (i < len && s[i] >= '0' && s[i] <= '9')
            {
                ulong d = (ulong)(s[i] - '0');
                if (acc > (limit - d) / 10UL) return false;
                acc = acc * 10UL + d;
                i++;
            }
            if ((style & NumberStyles.AllowTrailingWhite) != 0)
                while (i < len && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
            result = neg ? unchecked((long)(0UL - acc)) : unchecked((long)acc);
            charsConsumed = i;
            return true;
        }

        public static long Abs(long value) => Math.Abs(value);
        public static Int128 BigMul(long left, long right)
        {
            long hi = Math.BigMul(left, right, out long lo);
            return new Int128(unchecked((ulong)hi), unchecked((ulong)lo));
        }
        public static long Clamp(long value, long min, long max) => Math.Clamp(value, min, max);
        public static long CopySign(long value, long sign)
        {
            long abs = value < 0 ? -value : value;
            return sign < 0 ? -abs : abs;
        }
        public static (long Quotient, long Remainder) DivRem(long left, long right) => Math.DivRem(left, right);
        public static bool IsEvenInteger(long value) => (value & 1L) == 0L;
        public static bool IsOddInteger(long value) => (value & 1L) != 0L;
        public static bool IsNegative(long value) => value < 0L;
        public static bool IsPositive(long value) => value >= 0L;
        public static bool IsPow2(long value) => value > 0L && (value & (value - 1L)) == 0L;
        public static long Max(long x, long y) => x >= y ? x : y;
        public static long Min(long x, long y) => x <= y ? x : y;
        public static long MaxMagnitude(long x, long y)
        {
            ulong ax = x < 0 ? unchecked((ulong)(0UL - (ulong)x)) : (ulong)x;
            ulong ay = y < 0 ? unchecked((ulong)(0UL - (ulong)y)) : (ulong)y;
            if (ax > ay) return x;
            if (ax < ay) return y;
            return x >= y ? x : y;
        }
        public static long MinMagnitude(long x, long y)
        {
            ulong ax = x < 0 ? unchecked((ulong)(0UL - (ulong)x)) : (ulong)x;
            ulong ay = y < 0 ? unchecked((ulong)(0UL - (ulong)y)) : (ulong)y;
            if (ax < ay) return x;
            if (ax > ay) return y;
            return x <= y ? x : y;
        }
        public static int Sign(long value) => Math.Sign(value);
        public static long LeadingZeroCount(long value) => (long)ulong.LeadingZeroCount(unchecked((ulong)value));
        public static long TrailingZeroCount(long value) => (long)ulong.TrailingZeroCount(unchecked((ulong)value));
        public static long PopCount(long value) => (long)ulong.PopCount(unchecked((ulong)value));
        public static long Log2(long value)
        {
            if (value <= 0L) throw new ArgumentOutOfRangeException("value");
            return 63L - LeadingZeroCount(value);
        }
        public static long Log10(long value)
        {
            if (value <= 0L) throw new ArgumentOutOfRangeException("value");
            return (long)ulong.Log10((ulong)value);
        }
        public static long RotateLeft(long value, int rotateAmount) => unchecked((long)ulong.RotateLeft(unchecked((ulong)value), rotateAmount));
        public static long RotateRight(long value, int rotateAmount) => unchecked((long)ulong.RotateRight(unchecked((ulong)value), rotateAmount));
    }
}
