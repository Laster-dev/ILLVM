using System.Globalization;
using System.Runtime.CompilerServices;

namespace System
{
    /// <summary>表示 8 位有符号整数（100% 对齐 .NET 11 System.SByte，零装箱）。</summary>
    public partial struct SByte : IComparable<sbyte>, IEquatable<sbyte>
    {
        public const sbyte MinValue = -128;
        public const sbyte MaxValue = 127;

        public TypeCode GetTypeCode() => TypeCode.SByte;
        public int CompareTo(sbyte value) => this < value ? -1 : (this > value ? 1 : 0);
        public bool Equals(sbyte obj) => this == obj;
        public override int GetHashCode() => this;

        public override string ToString() => RuntimeHelpers.Int32ToString((int)this);
        public string ToString(IFormatProvider provider) => RuntimeHelpers.Int32ToString((int)this);
        public string ToString(string format) => ((int)this).ToString(format, null);
        public string ToString(string format, IFormatProvider provider) => ((int)this).ToString(format, provider);

        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format = default, IFormatProvider provider = null)
            => ((int)this).TryFormat(destination, out charsWritten, format, provider);

        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format = default, IFormatProvider provider = null)
            => ((int)this).TryFormat(utf8Destination, out bytesWritten, format, provider);

        public static sbyte Parse(string s) => Parse(s, NumberStyles.Integer, null);
        public static sbyte Parse(string s, NumberStyles style) => Parse(s, style, null);
        public static sbyte Parse(string s, IFormatProvider provider) => Parse(s, NumberStyles.Integer, provider);
        public static sbyte Parse(string s, NumberStyles style, IFormatProvider provider)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (!TryParse(s, style, provider, out sbyte r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }
        public static sbyte Parse(ReadOnlySpan<char> s, IFormatProvider provider = null) => Parse(s, NumberStyles.Integer, provider);
        public static sbyte Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(s, style, provider, out sbyte r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }
        public static sbyte Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider = null) => Parse(utf8Text, NumberStyles.Integer, provider);
        public static sbyte Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out sbyte r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }

        public static bool TryParse(string s, out sbyte result) => TryParse(s, NumberStyles.Integer, null, out result);
        public static bool TryParse(string s, IFormatProvider provider, out sbyte result) => TryParse(s, NumberStyles.Integer, provider, out result);
        public static bool TryParse(string s, NumberStyles style, IFormatProvider provider, out sbyte result)
        {
            if (s == null) { result = 0; return false; }
            return TryParsePartial(s, style, provider, out result, out int c) && c == s.Length;
        }
        public static bool TryParse(ReadOnlySpan<char> s, out sbyte result) => TryParse(s, NumberStyles.Integer, null, out result);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider provider, out sbyte result) => TryParse(s, NumberStyles.Integer, provider, out result);
        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out sbyte result)
            => TryParsePartial(s, style, provider, out result, out int c) && c == s.Length;
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out sbyte result) => TryParse(utf8Text, NumberStyles.Integer, null, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider, out sbyte result) => TryParse(utf8Text, NumberStyles.Integer, provider, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out sbyte result)
            => TryParsePartial(utf8Text, style, provider, out result, out int c) && c == utf8Text.Length;

        public static bool TryParsePartial(string s, NumberStyles style, IFormatProvider provider, out sbyte result, out int charsConsumed)
        {
            result = 0;
            if (!int.TryParsePartial(s, style, provider, out int v, out charsConsumed)) { charsConsumed = 0; return false; }
            if ((style & (NumberStyles.AllowHexSpecifier | NumberStyles.AllowBinarySpecifier)) != 0)
            {
                if ((uint)v > 255u) { charsConsumed = 0; return false; }
                result = unchecked((sbyte)(byte)v);
                return true;
            }
            if (v < MinValue || v > MaxValue) { charsConsumed = 0; return false; }
            result = (sbyte)v;
            return true;
        }

        public static bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out sbyte result, out int charsConsumed)
        {
            result = 0;
            if (!int.TryParsePartial(s, style, provider, out int v, out charsConsumed)) { charsConsumed = 0; return false; }
            if ((style & (NumberStyles.AllowHexSpecifier | NumberStyles.AllowBinarySpecifier)) != 0)
            {
                if ((uint)v > 255u) { charsConsumed = 0; return false; }
                result = unchecked((sbyte)(byte)v);
                return true;
            }
            if (v < MinValue || v > MaxValue) { charsConsumed = 0; return false; }
            result = (sbyte)v;
            return true;
        }

        public static bool TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out sbyte result, out int bytesConsumed)
        {
            result = 0;
            if (!int.TryParsePartial(utf8Text, style, provider, out int v, out bytesConsumed)) { bytesConsumed = 0; return false; }
            if ((style & (NumberStyles.AllowHexSpecifier | NumberStyles.AllowBinarySpecifier)) != 0)
            {
                if ((uint)v > 255u) { bytesConsumed = 0; return false; }
                result = unchecked((sbyte)(byte)v);
                return true;
            }
            if (v < MinValue || v > MaxValue) { bytesConsumed = 0; return false; }
            result = (sbyte)v;
            return true;
        }

        public static sbyte Abs(sbyte value) => Math.Abs(value);
        public static sbyte Clamp(sbyte value, sbyte min, sbyte max) => Math.Clamp(value, min, max);
        public static sbyte CopySign(sbyte value, sbyte sign)
        {
            int abs = value < 0 ? -value : value;
            return (sbyte)(sign < 0 ? -abs : abs);
        }
        public static (sbyte Quotient, sbyte Remainder) DivRem(sbyte left, sbyte right) => Math.DivRem(left, right);
        public static bool IsEvenInteger(sbyte value) => (value & 1) == 0;
        public static bool IsOddInteger(sbyte value) => (value & 1) != 0;
        public static bool IsNegative(sbyte value) => value < 0;
        public static bool IsPositive(sbyte value) => value >= 0;
        public static bool IsPow2(sbyte value) => value > 0 && (value & (value - 1)) == 0;
        public static sbyte Max(sbyte x, sbyte y) => x >= y ? x : y;
        public static sbyte Min(sbyte x, sbyte y) => x <= y ? x : y;
        public static sbyte MaxMagnitude(sbyte x, sbyte y)
        {
            int ax = x < 0 ? -x : x;
            int ay = y < 0 ? -y : y;
            if (ax > ay) return x;
            if (ax < ay) return y;
            return x >= y ? x : y;
        }
        public static sbyte MinMagnitude(sbyte x, sbyte y)
        {
            int ax = x < 0 ? -x : x;
            int ay = y < 0 ? -y : y;
            if (ax < ay) return x;
            if (ax > ay) return y;
            return x <= y ? x : y;
        }
        public static int Sign(sbyte value) => Math.Sign(value);
        public static sbyte LeadingZeroCount(sbyte value) => (sbyte)byte.LeadingZeroCount(unchecked((byte)value));
        public static sbyte TrailingZeroCount(sbyte value) => (sbyte)byte.TrailingZeroCount(unchecked((byte)value));
        public static sbyte PopCount(sbyte value) => (sbyte)byte.PopCount(unchecked((byte)value));
        public static sbyte Log2(sbyte value) => (sbyte)int.Log2((int)value);
        public static sbyte Log10(sbyte value) => value >= 100 ? (sbyte)2 : (value >= 10 ? (sbyte)1 : (sbyte)0);
        public static sbyte RotateLeft(sbyte value, int rotateAmount) => unchecked((sbyte)byte.RotateLeft(unchecked((byte)value), rotateAmount));
        public static sbyte RotateRight(sbyte value, int rotateAmount) => unchecked((sbyte)byte.RotateRight(unchecked((byte)value), rotateAmount));
    }
}
