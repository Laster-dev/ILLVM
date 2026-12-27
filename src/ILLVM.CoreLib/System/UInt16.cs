using System.Globalization;
using System.Runtime.CompilerServices;

namespace System
{
    /// <summary>表示 16 位无符号整数（100% 对齐 .NET 11 System.UInt16，零装箱）。</summary>
    public partial struct UInt16 : IComparable<ushort>, IEquatable<ushort>
    {
        public const ushort MinValue = 0;
        public const ushort MaxValue = 65535;

        public TypeCode GetTypeCode() => TypeCode.UInt16;
        public int CompareTo(ushort value) => this < value ? -1 : (this > value ? 1 : 0);
        public bool Equals(ushort obj) => this == obj;
        public override int GetHashCode() => this;

        public override string ToString() => RuntimeHelpers.Int32ToString((int)this);
        public string ToString(IFormatProvider provider) => RuntimeHelpers.Int32ToString((int)this);
        public string ToString(string format) => ((int)this).ToString(format, null);
        public string ToString(string format, IFormatProvider provider) => ((int)this).ToString(format, provider);

        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format = default, IFormatProvider provider = null)
            => ((int)this).TryFormat(destination, out charsWritten, format, provider);

        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format = default, IFormatProvider provider = null)
            => ((int)this).TryFormat(utf8Destination, out bytesWritten, format, provider);

        public static ushort Parse(string s) => Parse(s, NumberStyles.Integer, null);
        public static ushort Parse(string s, NumberStyles style) => Parse(s, style, null);
        public static ushort Parse(string s, IFormatProvider provider) => Parse(s, NumberStyles.Integer, provider);
        public static ushort Parse(string s, NumberStyles style, IFormatProvider provider)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (!TryParse(s, style, provider, out ushort r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }
        public static ushort Parse(ReadOnlySpan<char> s, IFormatProvider provider = null) => Parse(s, NumberStyles.Integer, provider);
        public static ushort Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(s, style, provider, out ushort r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }
        public static ushort Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider = null) => Parse(utf8Text, NumberStyles.Integer, provider);
        public static ushort Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out ushort r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }

        public static bool TryParse(string s, out ushort result) => TryParse(s, NumberStyles.Integer, null, out result);
        public static bool TryParse(string s, IFormatProvider provider, out ushort result) => TryParse(s, NumberStyles.Integer, provider, out result);
        public static bool TryParse(string s, NumberStyles style, IFormatProvider provider, out ushort result)
        {
            if (s == null) { result = 0; return false; }
            return TryParsePartial(s, style, provider, out result, out int c) && c == s.Length;
        }
        public static bool TryParse(ReadOnlySpan<char> s, out ushort result) => TryParse(s, NumberStyles.Integer, null, out result);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider provider, out ushort result) => TryParse(s, NumberStyles.Integer, provider, out result);
        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out ushort result)
            => TryParsePartial(s, style, provider, out result, out int c) && c == s.Length;
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out ushort result) => TryParse(utf8Text, NumberStyles.Integer, null, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider, out ushort result) => TryParse(utf8Text, NumberStyles.Integer, provider, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out ushort result)
            => TryParsePartial(utf8Text, style, provider, out result, out int c) && c == utf8Text.Length;

        public static bool TryParsePartial(string s, NumberStyles style, IFormatProvider provider, out ushort result, out int charsConsumed)
        {
            result = 0;
            if (!int.TryParsePartial(s, style, provider, out int v, out charsConsumed) || v < 0 || v > MaxValue) { charsConsumed = 0; return false; }
            result = (ushort)v;
            return true;
        }

        public static bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out ushort result, out int charsConsumed)
        {
            result = 0;
            if (!int.TryParsePartial(s, style, provider, out int v, out charsConsumed) || v < 0 || v > MaxValue) { charsConsumed = 0; return false; }
            result = (ushort)v;
            return true;
        }

        public static bool TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out ushort result, out int bytesConsumed)
        {
            result = 0;
            if (!int.TryParsePartial(utf8Text, style, provider, out int v, out bytesConsumed) || v < 0 || v > MaxValue) { bytesConsumed = 0; return false; }
            result = (ushort)v;
            return true;
        }

        public static ushort Clamp(ushort value, ushort min, ushort max) => Math.Clamp(value, min, max);
        public static (ushort Quotient, ushort Remainder) DivRem(ushort left, ushort right) => Math.DivRem(left, right);
        public static bool IsEvenInteger(ushort value) => (value & 1) == 0;
        public static bool IsOddInteger(ushort value) => (value & 1) != 0;
        public static bool IsPow2(ushort value) => value > 0 && (value & (value - 1)) == 0;
        public static ushort Max(ushort x, ushort y) => x >= y ? x : y;
        public static ushort Min(ushort x, ushort y) => x <= y ? x : y;
        public static int Sign(ushort value) => value == 0 ? 0 : 1;
        public static ushort LeadingZeroCount(ushort value) => (ushort)(int.LeadingZeroCount((int)value) - 16);
        public static ushort TrailingZeroCount(ushort value) => value == 0 ? (ushort)16 : (ushort)int.TrailingZeroCount((int)value);
        public static ushort PopCount(ushort value) => (ushort)int.PopCount((int)value);
        public static ushort Log2(ushort value) => (ushort)int.Log2((int)value);
        public static ushort Log10(ushort value) => (ushort)int.Log10((int)value);
        public static ushort RotateLeft(ushort value, int rotateAmount)
        {
            int s = rotateAmount & 15;
            return (ushort)(((value << s) | (value >> (16 - s))) & 0xFFFF);
        }
        public static ushort RotateRight(ushort value, int rotateAmount)
        {
            int s = rotateAmount & 15;
            return (ushort)(((value >> s) | (value << (16 - s))) & 0xFFFF);
        }
    }
}
