using System.Globalization;
using System.Runtime.CompilerServices;

namespace System
{
    /// <summary>表示 32 位无符号整数（100% 对齐 .NET 11 System.UInt32，零装箱）。</summary>
    public partial struct UInt32 : IComparable<uint>, IEquatable<uint>
    {
        public const uint MinValue = 0u;
        public const uint MaxValue = 4294967295u;

        public TypeCode GetTypeCode() => TypeCode.UInt32;
        public int CompareTo(uint value) => this < value ? -1 : (this > value ? 1 : 0);
        public bool Equals(uint obj) => this == obj;
        public override int GetHashCode() => unchecked((int)this);

        public override string ToString() => RuntimeHelpers.Int64ToString((long)this);
        public string ToString(IFormatProvider provider) => RuntimeHelpers.Int64ToString((long)this);
        public string ToString(string format) => ToString(format, null);
        public string ToString(string format, IFormatProvider provider)
        {
            if (string.IsNullOrEmpty(format) || format == "G" || format == "g" || format == "D" || format == "d")
                return RuntimeHelpers.Int64ToString((long)this);
            char fmt = format[0];
            int minDigits = 0;
            if (format.Length > 1) int.TryParse(format.Substring(1), out minDigits);
            if (fmt == 'X' || fmt == 'x')
            {
                string hex = Convert.ToString(unchecked((int)this), 16);
                if (fmt == 'X') hex = hex.ToUpper();
                if (minDigits > hex.Length) hex = hex.PadLeft(minDigits, '0');
                return hex;
            }
            if (fmt == 'B' || fmt == 'b')
            {
                string bin = Convert.ToString(unchecked((int)this), 2);
                if (minDigits > bin.Length) bin = bin.PadLeft(minDigits, '0');
                return bin;
            }
            string dec = RuntimeHelpers.Int64ToString((long)this);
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

        public static uint Parse(string s) => Parse(s, NumberStyles.Integer, null);
        public static uint Parse(string s, NumberStyles style) => Parse(s, style, null);
        public static uint Parse(string s, IFormatProvider provider) => Parse(s, NumberStyles.Integer, provider);
        public static uint Parse(string s, NumberStyles style, IFormatProvider provider)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (!TryParse(s, style, provider, out uint r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }
        public static uint Parse(ReadOnlySpan<char> s, IFormatProvider provider = null) => Parse(s, NumberStyles.Integer, provider);
        public static uint Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(s, style, provider, out uint r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }
        public static uint Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider = null) => Parse(utf8Text, NumberStyles.Integer, provider);
        public static uint Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out uint r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }

        public static bool TryParse(string s, out uint result) => TryParse(s, NumberStyles.Integer, null, out result);
        public static bool TryParse(string s, IFormatProvider provider, out uint result) => TryParse(s, NumberStyles.Integer, provider, out result);
        public static bool TryParse(string s, NumberStyles style, IFormatProvider provider, out uint result)
        {
            if (s == null) { result = 0; return false; }
            return TryParsePartial(s, style, provider, out result, out int c) && c == s.Length;
        }
        public static bool TryParse(ReadOnlySpan<char> s, out uint result) => TryParse(s, NumberStyles.Integer, null, out result);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider provider, out uint result) => TryParse(s, NumberStyles.Integer, provider, out result);
        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out uint result)
            => TryParsePartial(s, style, provider, out result, out int c) && c == s.Length;
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out uint result) => TryParse(utf8Text, NumberStyles.Integer, null, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider, out uint result) => TryParse(utf8Text, NumberStyles.Integer, provider, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out uint result)
            => TryParsePartial(utf8Text, style, provider, out result, out int c) && c == utf8Text.Length;

        public static bool TryParsePartial(string s, NumberStyles style, IFormatProvider provider, out uint result, out int charsConsumed)
        {
            if (s == null) { result = 0; charsConsumed = 0; return false; }
            return TryParsePartial(s.AsSpan(), style, provider, out result, out charsConsumed);
        }

        public static bool TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out uint result, out int bytesConsumed)
        {
            char[] buf = new char[utf8Text.Length];
            for (int i = 0; i < utf8Text.Length; i++) buf[i] = (char)utf8Text[i];
            return TryParsePartial(new ReadOnlySpan<char>(buf), style, provider, out result, out bytesConsumed);
        }

        public static bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out uint result, out int charsConsumed)
        {
            result = 0;
            if (!ulong.TryParsePartial(s, style, provider, out ulong v, out charsConsumed) || v > MaxValue) { charsConsumed = 0; return false; }
            result = (uint)v;
            return true;
        }

        public static ulong BigMul(uint left, uint right) => (ulong)left * (ulong)right;
        public static uint Clamp(uint value, uint min, uint max) => Math.Clamp(value, min, max);
        public static (uint Quotient, uint Remainder) DivRem(uint left, uint right) => Math.DivRem(left, right);
        public static bool IsEvenInteger(uint value) => (value & 1u) == 0u;
        public static bool IsOddInteger(uint value) => (value & 1u) != 0u;
        public static bool IsPow2(uint value) => value != 0u && (value & (value - 1u)) == 0u;
        public static uint Max(uint x, uint y) => x >= y ? x : y;
        public static uint Min(uint x, uint y) => x <= y ? x : y;
        public static int Sign(uint value) => value == 0u ? 0 : 1;
        public static uint LeadingZeroCount(uint value) => (uint)int.LeadingZeroCount(unchecked((int)value));
        public static uint TrailingZeroCount(uint value) => (uint)int.TrailingZeroCount(unchecked((int)value));
        public static uint PopCount(uint value) => (uint)int.PopCount(unchecked((int)value));
        public static uint Log2(uint value) => value == 0u ? 0u : 31u - LeadingZeroCount(value);
        public static uint Log10(uint value)
        {
            if (value >= 1000000000u) return 9u;
            if (value >= 100000000u) return 8u;
            if (value >= 10000000u) return 7u;
            if (value >= 1000000u) return 6u;
            if (value >= 100000u) return 5u;
            if (value >= 10000u) return 4u;
            if (value >= 1000u) return 3u;
            if (value >= 100u) return 2u;
            if (value >= 10u) return 1u;
            return 0u;
        }
        public static uint RotateLeft(uint value, int rotateAmount)
        {
            int s = rotateAmount & 31;
            return (value << s) | (value >> (32 - s));
        }
        public static uint RotateRight(uint value, int rotateAmount)
        {
            int s = rotateAmount & 31;
            return (value >> s) | (value << (32 - s));
        }
    }
}
