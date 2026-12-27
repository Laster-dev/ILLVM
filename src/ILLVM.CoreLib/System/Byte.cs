using System.Globalization;
using System.Runtime.CompilerServices;

namespace System
{
    /// <summary>表示 8 位无符号整数（100% 对齐 .NET 11 System.Byte，零装箱）。</summary>
    public partial struct Byte : IComparable<byte>, IEquatable<byte>
    {
        public const byte MinValue = 0;
        public const byte MaxValue = 255;

        public TypeCode GetTypeCode() => TypeCode.Byte;
        public int CompareTo(byte value) => this < value ? -1 : (this > value ? 1 : 0);
        public bool Equals(byte obj) => this == obj;
        public override int GetHashCode() => this;

        public override string ToString() => RuntimeHelpers.Int32ToString((int)this);
        public string ToString(IFormatProvider provider) => RuntimeHelpers.Int32ToString((int)this);
        public string ToString(string format) => ((int)this).ToString(format, null);
        public string ToString(string format, IFormatProvider provider) => ((int)this).ToString(format, provider);

        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format = default, IFormatProvider provider = null)
            => ((int)this).TryFormat(destination, out charsWritten, format, provider);

        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format = default, IFormatProvider provider = null)
            => ((int)this).TryFormat(utf8Destination, out bytesWritten, format, provider);

        public static byte Parse(string s) => Parse(s, NumberStyles.Integer, null);
        public static byte Parse(string s, NumberStyles style) => Parse(s, style, null);
        public static byte Parse(string s, IFormatProvider provider) => Parse(s, NumberStyles.Integer, provider);
        public static byte Parse(string s, NumberStyles style, IFormatProvider provider)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (!TryParse(s, style, provider, out byte r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }
        public static byte Parse(ReadOnlySpan<char> s, IFormatProvider provider = null) => Parse(s, NumberStyles.Integer, provider);
        public static byte Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(s, style, provider, out byte r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }
        public static byte Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider = null) => Parse(utf8Text, NumberStyles.Integer, provider);
        public static byte Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out byte r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }

        public static bool TryParse(string s, out byte result) => TryParse(s, NumberStyles.Integer, null, out result);
        public static bool TryParse(string s, IFormatProvider provider, out byte result) => TryParse(s, NumberStyles.Integer, provider, out result);
        public static bool TryParse(string s, NumberStyles style, IFormatProvider provider, out byte result)
        {
            if (s == null) { result = 0; return false; }
            return TryParsePartial(s, style, provider, out result, out int c) && c == s.Length;
        }

        public static bool TryParse(ReadOnlySpan<char> s, out byte result) => TryParse(s, NumberStyles.Integer, null, out result);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider provider, out byte result) => TryParse(s, NumberStyles.Integer, provider, out result);
        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out byte result)
            => TryParsePartial(s, style, provider, out result, out int c) && c == s.Length;

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out byte result) => TryParse(utf8Text, NumberStyles.Integer, null, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider, out byte result) => TryParse(utf8Text, NumberStyles.Integer, provider, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out byte result)
            => TryParsePartial(utf8Text, style, provider, out result, out int c) && c == utf8Text.Length;

        public static bool TryParsePartial(string s, NumberStyles style, IFormatProvider provider, out byte result, out int charsConsumed)
        {
            result = 0;
            if (!int.TryParsePartial(s, style, provider, out int v, out charsConsumed) || v < 0 || v > 255) { charsConsumed = 0; return false; }
            result = (byte)v;
            return true;
        }

        public static bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out byte result, out int charsConsumed)
        {
            result = 0;
            if (!int.TryParsePartial(s, style, provider, out int v, out charsConsumed) || v < 0 || v > 255) { charsConsumed = 0; return false; }
            result = (byte)v;
            return true;
        }

        public static bool TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out byte result, out int bytesConsumed)
        {
            result = 0;
            if (!int.TryParsePartial(utf8Text, style, provider, out int v, out bytesConsumed) || v < 0 || v > 255) { bytesConsumed = 0; return false; }
            result = (byte)v;
            return true;
        }

        public static byte Clamp(byte value, byte min, byte max) => Math.Clamp(value, min, max);
        public static (byte Quotient, byte Remainder) DivRem(byte left, byte right) => Math.DivRem(left, right);
        public static bool IsEvenInteger(byte value) => (value & 1) == 0;
        public static bool IsOddInteger(byte value) => (value & 1) != 0;
        public static bool IsPow2(byte value) => value > 0 && (value & (value - 1)) == 0;
        public static byte Max(byte x, byte y) => x >= y ? x : y;
        public static byte Min(byte x, byte y) => x <= y ? x : y;
        public static int Sign(byte value) => value == 0 ? 0 : 1;
        public static byte LeadingZeroCount(byte value) => (byte)(int.LeadingZeroCount((int)value) - 24);
        public static byte TrailingZeroCount(byte value) => value == 0 ? (byte)8 : (byte)int.TrailingZeroCount((int)value);
        public static byte PopCount(byte value) => (byte)int.PopCount((int)value);
        public static byte Log2(byte value) => (byte)int.Log2((int)value);
        public static byte Log10(byte value) => value >= 100 ? (byte)2 : (value >= 10 ? (byte)1 : (byte)0);
        public static byte RotateLeft(byte value, int rotateAmount)
        {
            int s = rotateAmount & 7;
            return (byte)(((value << s) | (value >> (8 - s))) & 0xFF);
        }
        public static byte RotateRight(byte value, int rotateAmount)
        {
            int s = rotateAmount & 7;
            return (byte)(((value >> s) | (value << (8 - s))) & 0xFF);
        }
    }
}
