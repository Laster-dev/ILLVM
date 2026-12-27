using System.Globalization;
using System.Text;

namespace System
{
    /// <summary>表示 64 位无符号整数（100% 对齐 .NET 11 System.UInt64，零装箱）。</summary>
    public partial struct UInt64 : IComparable<ulong>, IEquatable<ulong>
    {
        public const ulong MinValue = 0UL;
        public const ulong MaxValue = 18446744073709551615UL;

        public TypeCode GetTypeCode() => TypeCode.UInt64;
        public int CompareTo(ulong value) => this < value ? -1 : (this > value ? 1 : 0);
        public bool Equals(ulong obj) => this == obj;
        public override int GetHashCode() => unchecked((int)this) ^ (int)(this >> 32);

        public override string ToString()
        {
            ulong v = this;
            if (v == 0UL) return "0";
            char[] buf = new char[24];
            int n = 0;
            while (v > 0UL)
            {
                buf[n++] = (char)('0' + (int)(v % 10UL));
                v /= 10UL;
            }
            var sb = new StringBuilder(n);
            for (int i = n - 1; i >= 0; i--) sb.Append(buf[i]);
            return sb.ToString();
        }

        public string ToString(IFormatProvider provider) => ToString();
        public string ToString(string format) => ToString(format, null);
        public string ToString(string format, IFormatProvider provider)
        {
            if (string.IsNullOrEmpty(format) || format == "G" || format == "g" || format == "D" || format == "d")
                return ToString();
            char fmt = format[0];
            int minDigits = 0;
            if (format.Length > 1) int.TryParse(format.Substring(1), out minDigits);
            if (fmt == 'X' || fmt == 'x')
            {
                string hex = Convert.ToString(unchecked((long)this), 16);
                if (fmt == 'X') hex = hex.ToUpper();
                if (minDigits > hex.Length) hex = hex.PadLeft(minDigits, '0');
                return hex;
            }
            if (fmt == 'B' || fmt == 'b')
            {
                string bin = Convert.ToString(unchecked((long)this), 2);
                if (minDigits > bin.Length) bin = bin.PadLeft(minDigits, '0');
                return bin;
            }
            string dec = ToString();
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

        public static ulong Parse(string s) => Parse(s, NumberStyles.Integer, null);
        public static ulong Parse(string s, NumberStyles style) => Parse(s, style, null);
        public static ulong Parse(string s, IFormatProvider provider) => Parse(s, NumberStyles.Integer, provider);
        public static ulong Parse(string s, NumberStyles style, IFormatProvider provider)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (!TryParse(s, style, provider, out ulong r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }
        public static ulong Parse(ReadOnlySpan<char> s, IFormatProvider provider = null) => Parse(s, NumberStyles.Integer, provider);
        public static ulong Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(s, style, provider, out ulong r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }
        public static ulong Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider = null) => Parse(utf8Text, NumberStyles.Integer, provider);
        public static ulong Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out ulong r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }

        public static bool TryParse(string s, out ulong result) => TryParse(s, NumberStyles.Integer, null, out result);
        public static bool TryParse(string s, IFormatProvider provider, out ulong result) => TryParse(s, NumberStyles.Integer, provider, out result);
        public static bool TryParse(string s, NumberStyles style, IFormatProvider provider, out ulong result)
        {
            if (s == null) { result = 0; return false; }
            return TryParsePartial(s, style, provider, out result, out int c) && c == s.Length;
        }
        public static bool TryParse(ReadOnlySpan<char> s, out ulong result) => TryParse(s, NumberStyles.Integer, null, out result);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider provider, out ulong result) => TryParse(s, NumberStyles.Integer, provider, out result);
        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out ulong result)
            => TryParsePartial(s, style, provider, out result, out int c) && c == s.Length;
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out ulong result) => TryParse(utf8Text, NumberStyles.Integer, null, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider, out ulong result) => TryParse(utf8Text, NumberStyles.Integer, provider, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out ulong result)
            => TryParsePartial(utf8Text, style, provider, out result, out int c) && c == utf8Text.Length;

        public static bool TryParsePartial(string s, NumberStyles style, IFormatProvider provider, out ulong result, out int charsConsumed)
        {
            if (s == null) { result = 0; charsConsumed = 0; return false; }
            return TryParsePartial(s.AsSpan(), style, provider, out result, out charsConsumed);
        }

        public static bool TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out ulong result, out int bytesConsumed)
        {
            char[] buf = new char[utf8Text.Length];
            for (int i = 0; i < utf8Text.Length; i++) buf[i] = (char)utf8Text[i];
            return TryParsePartial(new ReadOnlySpan<char>(buf), style, provider, out result, out bytesConsumed);
        }

        public static bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out ulong result, out int charsConsumed)
        {
            result = 0;
            charsConsumed = 0;
            int len = s.Length, i = 0;
            if ((style & NumberStyles.AllowLeadingWhite) != 0)
                while (i < len && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
            if (i >= len) return false;

            if ((style & NumberStyles.AllowHexSpecifier) != 0)
            {
                ulong acc = 0;
                int digits = 0;
                while (i < len)
                {
                    int d = HexVal(s[i]);
                    if (d < 0) break;
                    if (digits >= 16) return false;
                    acc = (acc << 4) | (ulong)(uint)d;
                    digits++;
                    i++;
                }
                if (digits == 0) return false;
                if ((style & NumberStyles.AllowTrailingWhite) != 0)
                    while (i < len && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
                result = acc;
                charsConsumed = i;
                return true;
            }

            if ((style & NumberStyles.AllowBinarySpecifier) != 0)
            {
                ulong acc = 0;
                int digits = 0;
                while (i < len && (s[i] == '0' || s[i] == '1'))
                {
                    if (digits >= 64) return false;
                    acc = (acc << 1) | (ulong)(uint)(s[i] - '0');
                    digits++;
                    i++;
                }
                if (digits == 0) return false;
                if ((style & NumberStyles.AllowTrailingWhite) != 0)
                    while (i < len && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
                result = acc;
                charsConsumed = i;
                return true;
            }

            if ((style & NumberStyles.AllowLeadingSign) != 0 && s[i] == '+') i++;
            if (i >= len || s[i] < '0' || s[i] > '9') return false;

            ulong val = 0;
            while (i < len && s[i] >= '0' && s[i] <= '9')
            {
                ulong d = (ulong)(s[i] - '0');
                if (val > (MaxValue - d) / 10UL) return false;
                val = val * 10UL + d;
                i++;
            }
            if ((style & NumberStyles.AllowTrailingWhite) != 0)
                while (i < len && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
            result = val;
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

        public static UInt128 BigMul(ulong left, ulong right)
        {
            ulong hi = Math.BigMul(left, right, out ulong lo);
            return new UInt128(hi, lo);
        }
        public static ulong Clamp(ulong value, ulong min, ulong max) => Math.Clamp(value, min, max);
        public static (ulong Quotient, ulong Remainder) DivRem(ulong left, ulong right) => Math.DivRem(left, right);
        public static bool IsEvenInteger(ulong value) => (value & 1UL) == 0UL;
        public static bool IsOddInteger(ulong value) => (value & 1UL) != 0UL;
        public static bool IsPow2(ulong value) => value != 0UL && (value & (value - 1UL)) == 0UL;
        public static ulong Max(ulong x, ulong y) => x >= y ? x : y;
        public static ulong Min(ulong x, ulong y) => x <= y ? x : y;
        public static int Sign(ulong value) => value == 0UL ? 0 : 1;

        public static ulong LeadingZeroCount(ulong value)
        {
            uint hi = (uint)(value >> 32);
            if (hi != 0u) return (ulong)int.LeadingZeroCount(unchecked((int)hi));
            return 32UL + (ulong)int.LeadingZeroCount(unchecked((int)(uint)value));
        }

        public static ulong TrailingZeroCount(ulong value)
        {
            uint lo = (uint)value;
            if (lo != 0u) return (ulong)int.TrailingZeroCount(unchecked((int)lo));
            return 32UL + (ulong)int.TrailingZeroCount(unchecked((int)(uint)(value >> 32)));
        }

        public static ulong PopCount(ulong value)
            => (ulong)int.PopCount(unchecked((int)(uint)value)) + (ulong)int.PopCount(unchecked((int)(uint)(value >> 32)));

        public static ulong Log2(ulong value) => value == 0UL ? 0UL : 63UL - LeadingZeroCount(value);

        public static ulong Log10(ulong value)
        {
            ulong res = 0;
            while (value >= 10UL) { value /= 10UL; res++; }
            return res;
        }

        public static ulong RotateLeft(ulong value, int rotateAmount)
        {
            int s = rotateAmount & 63;
            return (value << s) | (value >> (64 - s));
        }

        public static ulong RotateRight(ulong value, int rotateAmount)
        {
            int s = rotateAmount & 63;
            return (value >> s) | (value << (64 - s));
        }
    }
}
