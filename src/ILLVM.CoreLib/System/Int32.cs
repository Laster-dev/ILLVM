using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace System
{
    /// <summary>表示 32 位有符号整数（100% 对齐 .NET 11 System.Int32，零装箱、零 CRT）。</summary>
    public partial struct Int32 : IComparable<int>, IEquatable<int>
    {
        public const int MinValue = -2147483648;
        public const int MaxValue = 2147483647;

        public TypeCode GetTypeCode() => TypeCode.Int32;
        public int CompareTo(int value) => this < value ? -1 : (this > value ? 1 : 0);
        public bool Equals(int obj) => this == obj;
        public override int GetHashCode() => this;

        // ── Formatting ───────────────────────────────────────────────────────────

        public override string ToString() => RuntimeHelpers.Int32ToString(this);
        public string ToString(IFormatProvider provider) => RuntimeHelpers.Int32ToString(this);
        public string ToString(string format) => ToString(format, null);
        public string ToString(string format, IFormatProvider provider)
        {
            if (string.IsNullOrEmpty(format) || format == "G" || format == "g" || format == "D" || format == "d")
                return RuntimeHelpers.Int32ToString(this);
            char fmt = format[0];
            int minDigits = 0;
            if (format.Length > 1) TryParse(format.Substring(1), out minDigits);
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
            if (fmt == 'D' || fmt == 'd')
            {
                string dec = RuntimeHelpers.Int32ToString(this);
                if (this < 0)
                {
                    string digits = dec.Substring(1);
                    if (minDigits > digits.Length) return "-" + digits.PadLeft(minDigits, '0');
                    return dec;
                }
                if (minDigits > dec.Length) return dec.PadLeft(minDigits, '0');
                return dec;
            }
            return RuntimeHelpers.Int32ToString(this);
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

        // ── Parsing ──────────────────────────────────────────────────────────────

        public static int Parse(string s) => Parse(s, NumberStyles.Integer, null);
        public static int Parse(string s, NumberStyles style) => Parse(s, style, null);
        public static int Parse(string s, IFormatProvider provider) => Parse(s, NumberStyles.Integer, provider);
        public static int Parse(string s, NumberStyles style, IFormatProvider provider)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (!TryParse(s, style, provider, out int r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }
        public static int Parse(ReadOnlySpan<char> s, IFormatProvider provider = null) => Parse(s, NumberStyles.Integer, provider);
        public static int Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(s, style, provider, out int r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }
        public static int Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider = null) => Parse(utf8Text, NumberStyles.Integer, provider);
        public static int Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out int r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }

        public static bool TryParse(string s, out int result) => TryParse(s, NumberStyles.Integer, null, out result);
        public static bool TryParse(string s, IFormatProvider provider, out int result) => TryParse(s, NumberStyles.Integer, provider, out result);
        public static bool TryParse(string s, NumberStyles style, IFormatProvider provider, out int result)
        {
            if (s == null) { result = 0; return false; }
            return TryParsePartial(s, style, provider, out result, out int consumed) && consumed == s.Length;
        }

        public static bool TryParse(ReadOnlySpan<char> s, out int result) => TryParse(s, NumberStyles.Integer, null, out result);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider provider, out int result) => TryParse(s, NumberStyles.Integer, provider, out result);
        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out int result)
            => TryParsePartial(s, style, provider, out result, out int consumed) && consumed == s.Length;

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out int result) => TryParse(utf8Text, NumberStyles.Integer, null, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider, out int result) => TryParse(utf8Text, NumberStyles.Integer, provider, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out int result)
            => TryParsePartial(utf8Text, style, provider, out result, out int consumed) && consumed == utf8Text.Length;

        public static bool TryParsePartial(string s, NumberStyles style, IFormatProvider provider, out int result, out int charsConsumed)
        {
            if (s == null) { result = 0; charsConsumed = 0; return false; }
            return TryParsePartial(s.AsSpan(), style, provider, out result, out charsConsumed);
        }

        public static bool TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out int result, out int bytesConsumed)
        {
            char[] buf = new char[utf8Text.Length];
            for (int i = 0; i < utf8Text.Length; i++) buf[i] = (char)utf8Text[i];
            return TryParsePartial(new ReadOnlySpan<char>(buf), style, provider, out result, out bytesConsumed);
        }

        public static bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out int result, out int charsConsumed)
        {
            result = 0;
            charsConsumed = 0;
            int len = s.Length;
            int i = 0;
            if ((style & NumberStyles.AllowLeadingWhite) != 0)
            {
                while (i < len && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
            }
            if (i >= len) return false;

            if ((style & NumberStyles.AllowHexSpecifier) != 0)
            {
                uint acc = 0;
                int digits = 0;
                while (i < len)
                {
                    int d = HexVal(s[i]);
                    if (d < 0) break;
                    if (digits >= 8) return false;
                    acc = (acc << 4) | (uint)d;
                    digits++;
                    i++;
                }
                if (digits == 0) return false;
                if ((style & NumberStyles.AllowTrailingWhite) != 0)
                    while (i < len && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
                result = unchecked((int)acc);
                charsConsumed = i;
                return true;
            }

            if ((style & NumberStyles.AllowBinarySpecifier) != 0)
            {
                uint acc = 0;
                int digits = 0;
                while (i < len && (s[i] == '0' || s[i] == '1'))
                {
                    if (digits >= 32) return false;
                    acc = (acc << 1) | (uint)(s[i] - '0');
                    digits++;
                    i++;
                }
                if (digits == 0) return false;
                if ((style & NumberStyles.AllowTrailingWhite) != 0)
                    while (i < len && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
                result = unchecked((int)acc);
                charsConsumed = i;
                return true;
            }

            bool neg = false;
            if ((style & NumberStyles.AllowLeadingSign) != 0)
            {
                if (s[i] == '-') { neg = true; i++; }
                else if (s[i] == '+') { i++; }
            }
            if (i >= len || s[i] < '0' || s[i] > '9') return false;

            long val = 0;
            int count = 0;
            while (i < len && s[i] >= '0' && s[i] <= '9')
            {
                val = val * 10 + (s[i] - '0');
                if (!neg && val > MaxValue) return false;
                if (neg && -val < MinValue) return false;
                count++;
                i++;
            }
            if (count == 0) return false;
            if ((style & NumberStyles.AllowTrailingWhite) != 0)
                while (i < len && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
            result = neg ? (int)(-val) : (int)val;
            charsConsumed = i;
            return true;
        }

        private static int HexVal(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }

        // ── Math & Bit Operations ────────────────────────────────────────────────

        public static int Abs(int value) => Math.Abs(value);
        public static long BigMul(int left, int right) => Math.BigMul(left, right);
        public static int Clamp(int value, int min, int max) => Math.Clamp(value, min, max);
        public static int CopySign(int value, int sign)
        {
            int abs = value < 0 ? -value : value;
            return sign < 0 ? -abs : abs;
        }
        public static (int Quotient, int Remainder) DivRem(int left, int right) => Math.DivRem(left, right);
        public static bool IsEvenInteger(int value) => (value & 1) == 0;
        public static bool IsOddInteger(int value) => (value & 1) != 0;
        public static bool IsNegative(int value) => value < 0;
        public static bool IsPositive(int value) => value >= 0;
        public static bool IsPow2(int value) => value > 0 && (value & (value - 1)) == 0;
        public static int Max(int x, int y) => x >= y ? x : y;
        public static int Min(int x, int y) => x <= y ? x : y;
        public static int MaxMagnitude(int x, int y)
        {
            uint ax = x < 0 ? unchecked((uint)(-(long)x)) : (uint)x;
            uint ay = y < 0 ? unchecked((uint)(-(long)y)) : (uint)y;
            if (ax > ay) return x;
            if (ax < ay) return y;
            return x >= y ? x : y;
        }
        public static int MinMagnitude(int x, int y)
        {
            uint ax = x < 0 ? unchecked((uint)(-(long)x)) : (uint)x;
            uint ay = y < 0 ? unchecked((uint)(-(long)y)) : (uint)y;
            if (ax < ay) return x;
            if (ax > ay) return y;
            return x <= y ? x : y;
        }
        public static int Sign(int value) => Math.Sign(value);

        public static int LeadingZeroCount(int value)
        {
            uint u = unchecked((uint)value);
            if (u == 0) return 32;
            int n = 0;
            if ((u & 0xFFFF0000u) == 0) { n += 16; u <<= 16; }
            if ((u & 0xFF000000u) == 0) { n += 8; u <<= 8; }
            if ((u & 0xF0000000u) == 0) { n += 4; u <<= 4; }
            if ((u & 0xC0000000u) == 0) { n += 2; u <<= 2; }
            if ((u & 0x80000000u) == 0) { n += 1; }
            return n;
        }

        public static int TrailingZeroCount(int value)
        {
            uint u = unchecked((uint)value);
            if (u == 0) return 32;
            int n = 0;
            if ((u & 0x0000FFFFu) == 0) { n += 16; u >>= 16; }
            if ((u & 0x000000FFu) == 0) { n += 8; u >>= 8; }
            if ((u & 0x0000000Fu) == 0) { n += 4; u >>= 4; }
            if ((u & 0x00000003u) == 0) { n += 2; u >>= 2; }
            if ((u & 0x00000001u) == 0) { n += 1; }
            return n;
        }

        public static int PopCount(int value)
        {
            uint u = unchecked((uint)value);
            u = u - ((u >> 1) & 0x55555555u);
            u = (u & 0x33333333u) + ((u >> 2) & 0x33333333u);
            return (int)((((u + (u >> 4)) & 0x0F0F0F0Fu) * 0x01010101u) >> 24);
        }

        public static int Log2(int value)
        {
            if (value <= 0) throw new ArgumentOutOfRangeException("value");
            return 31 - LeadingZeroCount(value);
        }

        public static int Log10(int value)
        {
            if (value <= 0) throw new ArgumentOutOfRangeException("value");
            if (value >= 1000000000) return 9;
            if (value >= 100000000) return 8;
            if (value >= 10000000) return 7;
            if (value >= 1000000) return 6;
            if (value >= 100000) return 5;
            if (value >= 10000) return 4;
            if (value >= 1000) return 3;
            if (value >= 100) return 2;
            if (value >= 10) return 1;
            return 0;
        }

        public static int RotateLeft(int value, int rotateAmount)
        {
            uint u = unchecked((uint)value);
            int s = rotateAmount & 31;
            return unchecked((int)((u << s) | (u >> (32 - s))));
        }

        public static int RotateRight(int value, int rotateAmount)
        {
            uint u = unchecked((uint)value);
            int s = rotateAmount & 31;
            return unchecked((int)((u >> s) | (u << (32 - s))));
        }
    }
}
