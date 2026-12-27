using System.Globalization;
using System.Runtime.CompilerServices;

namespace System
{
    /// <summary>表示 16 位有符号整数（100% 对齐 .NET 11 System.Int16，零装箱）。</summary>
    public partial struct Int16 : IComparable<short>, IEquatable<short>
    {
        public const short MinValue = -32768;
        public const short MaxValue = 32767;

        public TypeCode GetTypeCode() => TypeCode.Int16;
        public int CompareTo(short value) => this < value ? -1 : (this > value ? 1 : 0);
        public bool Equals(short obj) => this == obj;
        public override int GetHashCode() => this;

        public override string ToString() => RuntimeHelpers.Int32ToString((int)this);
        public string ToString(IFormatProvider provider) => RuntimeHelpers.Int32ToString((int)this);
        public string ToString(string format) => ((int)this).ToString(format, null);
        public string ToString(string format, IFormatProvider provider) => ((int)this).ToString(format, provider);

        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format = default, IFormatProvider provider = null)
            => ((int)this).TryFormat(destination, out charsWritten, format, provider);

        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format = default, IFormatProvider provider = null)
            => ((int)this).TryFormat(utf8Destination, out bytesWritten, format, provider);

        public static short Parse(string s) => Parse(s, NumberStyles.Integer, null);
        public static short Parse(string s, NumberStyles style) => Parse(s, style, null);
        public static short Parse(string s, IFormatProvider provider) => Parse(s, NumberStyles.Integer, provider);
        public static short Parse(string s, NumberStyles style, IFormatProvider provider)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (!TryParse(s, style, provider, out short r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }
        public static short Parse(ReadOnlySpan<char> s, IFormatProvider provider = null) => Parse(s, NumberStyles.Integer, provider);
        public static short Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(s, style, provider, out short r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }
        public static short Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider = null) => Parse(utf8Text, NumberStyles.Integer, provider);
        public static short Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out short r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }

        public static bool TryParse(string s, out short result) => TryParse(s, NumberStyles.Integer, null, out result);
        public static bool TryParse(string s, IFormatProvider provider, out short result) => TryParse(s, NumberStyles.Integer, provider, out result);
        public static bool TryParse(string s, NumberStyles style, IFormatProvider provider, out short result)
        {
            if (s == null) { result = 0; return false; }
            return TryParsePartial(s, style, provider, out result, out int c) && c == s.Length;
        }
        public static bool TryParse(ReadOnlySpan<char> s, out short result) => TryParse(s, NumberStyles.Integer, null, out result);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider provider, out short result) => TryParse(s, NumberStyles.Integer, provider, out result);
        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out short result)
            => TryParsePartial(s, style, provider, out result, out int c) && c == s.Length;
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out short result) => TryParse(utf8Text, NumberStyles.Integer, null, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider, out short result) => TryParse(utf8Text, NumberStyles.Integer, provider, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out short result)
            => TryParsePartial(utf8Text, style, provider, out result, out int c) && c == utf8Text.Length;

        public static bool TryParsePartial(string s, NumberStyles style, IFormatProvider provider, out short result, out int charsConsumed)
        {
            result = 0;
            if (!int.TryParsePartial(s, style, provider, out int v, out charsConsumed)) { charsConsumed = 0; return false; }
            if ((style & (NumberStyles.AllowHexSpecifier | NumberStyles.AllowBinarySpecifier)) != 0)
            {
                if ((uint)v > 65535u) { charsConsumed = 0; return false; }
                result = unchecked((short)(ushort)v);
                return true;
            }
            if (v < MinValue || v > MaxValue) { charsConsumed = 0; return false; }
            result = (short)v;
            return true;
        }

        public static bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out short result, out int charsConsumed)
        {
            result = 0;
            if (!int.TryParsePartial(s, style, provider, out int v, out charsConsumed)) { charsConsumed = 0; return false; }
            if ((style & (NumberStyles.AllowHexSpecifier | NumberStyles.AllowBinarySpecifier)) != 0)
            {
                if ((uint)v > 65535u) { charsConsumed = 0; return false; }
                result = unchecked((short)(ushort)v);
                return true;
            }
            if (v < MinValue || v > MaxValue) { charsConsumed = 0; return false; }
            result = (short)v;
            return true;
        }

        public static bool TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out short result, out int bytesConsumed)
        {
            result = 0;
            if (!int.TryParsePartial(utf8Text, style, provider, out int v, out bytesConsumed)) { bytesConsumed = 0; return false; }
            if ((style & (NumberStyles.AllowHexSpecifier | NumberStyles.AllowBinarySpecifier)) != 0)
            {
                if ((uint)v > 65535u) { bytesConsumed = 0; return false; }
                result = unchecked((short)(ushort)v);
                return true;
            }
            if (v < MinValue || v > MaxValue) { bytesConsumed = 0; return false; }
            result = (short)v;
            return true;
        }

        public static short Abs(short value) => Math.Abs(value);
        public static short Clamp(short value, short min, short max) => Math.Clamp(value, min, max);
        public static short CopySign(short value, short sign)
        {
            int abs = value < 0 ? -value : value;
            return (short)(sign < 0 ? -abs : abs);
        }
        public static (short Quotient, short Remainder) DivRem(short left, short right) => Math.DivRem(left, right);
        public static bool IsEvenInteger(short value) => (value & 1) == 0;
        public static bool IsOddInteger(short value) => (value & 1) != 0;
        public static bool IsNegative(short value) => value < 0;
        public static bool IsPositive(short value) => value >= 0;
        public static bool IsPow2(short value) => value > 0 && (value & (value - 1)) == 0;
        public static short Max(short x, short y) => x >= y ? x : y;
        public static short Min(short x, short y) => x <= y ? x : y;
        public static short MaxMagnitude(short x, short y)
        {
            int ax = x < 0 ? -x : x;
            int ay = y < 0 ? -y : y;
            if (ax > ay) return x;
            if (ax < ay) return y;
            return x >= y ? x : y;
        }
        public static short MinMagnitude(short x, short y)
        {
            int ax = x < 0 ? -x : x;
            int ay = y < 0 ? -y : y;
            if (ax < ay) return x;
            if (ax > ay) return y;
            return x <= y ? x : y;
        }
        public static int Sign(short value) => Math.Sign(value);
        public static short LeadingZeroCount(short value) => (short)ushort.LeadingZeroCount(unchecked((ushort)value));
        public static short TrailingZeroCount(short value) => (short)ushort.TrailingZeroCount(unchecked((ushort)value));
        public static short PopCount(short value) => (short)ushort.PopCount(unchecked((ushort)value));
        public static short Log2(short value) => (short)int.Log2((int)value);
        public static short Log10(short value) => (short)int.Log10((int)value);
        public static short RotateLeft(short value, int rotateAmount) => unchecked((short)ushort.RotateLeft(unchecked((ushort)value), rotateAmount));
        public static short RotateRight(short value, int rotateAmount) => unchecked((short)ushort.RotateRight(unchecked((ushort)value), rotateAmount));
    }
}
