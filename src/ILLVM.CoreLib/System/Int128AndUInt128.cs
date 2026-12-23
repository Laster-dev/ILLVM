// System/Int128AndUInt128.cs
#nullable enable

using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace System
{
    /// <summary>Represents a 128-bit signed integer.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public readonly partial struct Int128 : IEquatable<Int128>, IComparable, IComparable<Int128>, ISpanFormattable, IUtf8SpanFormattable
    {
        // Little-endian word ordering for layout compatibility with existing CoreLib/runtime expectations.
        internal readonly ulong _lower;
        internal readonly ulong _upper;

        internal ulong Lower => _lower;
        internal ulong Upper => _upper;

        public const int Size = 16;

        public static Int128 MaxValue => new Int128(0x7FFF_FFFF_FFFF_FFFFUL, 0xFFFF_FFFF_FFFF_FFFFUL);
        public static Int128 MinValue => new Int128(0x8000_0000_0000_0000UL, 0x0000_0000_0000_0000UL);
        public static Int128 Zero => new Int128(0UL, 0UL);
        public static Int128 One => new Int128(0UL, 1UL);
        public static Int128 NegativeOne => new Int128(0xFFFF_FFFF_FFFF_FFFFUL, 0xFFFF_FFFF_FFFF_FFFFUL);
        public static Int128 AllBitsSet => NegativeOne;
        public static Int128 AdditiveIdentity => Zero;
        public static Int128 MultiplicativeIdentity => One;

        public Int128(ulong upper, ulong lower)
        {
            _upper = upper;
            _lower = lower;
        }

        private Int128(in UInt128 value)
        {
            _lower = value._lower;
            _upper = value._upper;
        }

        public static Int128 Abs(Int128 value)
        {
            if (value._upper < 0x8000_0000_0000_0000UL)
                return value;
            if (value == MinValue)
                ThrowOverflow();
            return -value;
        }

        public static Int128 Clamp(Int128 value, Int128 min, Int128 max)
        {
            if (min > max)
                ThrowMinMax(min, max);
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        public static Int128 CopySign(Int128 value, Int128 sign)
        {
            Int128 abs = Abs(value);
            return sign < Zero ? -abs : abs;
        }

        public static (Int128 Quotient, Int128 Remainder) DivRem(Int128 left, Int128 right)
        {
            if (right == Zero)
                ThrowDivideByZero();
            if (left == MinValue && right == NegativeOne)
                ThrowOverflow();

            bool leftNeg = (left._upper >> 63) != 0;
            bool rightNeg = (right._upper >> 63) != 0;

            UInt128 uLeft = leftNeg ? (UInt128)(-left) : (UInt128)left;
            UInt128 uRight = rightNeg ? (UInt128)(-right) : (UInt128)right;

            var (uQ, uR) = UInt128.DivRem(uLeft, uRight);
            Int128 q = (leftNeg ^ rightNeg) ? -(Int128)uQ : (Int128)uQ;
            Int128 r = leftNeg ? -(Int128)uR : (Int128)uR;
            return (q, r);
        }

        public static bool IsEvenInteger(Int128 value) => (value._lower & 1UL) == 0UL;
        public static bool IsNegative(Int128 value) => (value._upper >> 63) != 0;
        public static bool IsOddInteger(Int128 value) => (value._lower & 1UL) != 0UL;
        public static bool IsPositive(Int128 value) => (value._upper >> 63) == 0;
        public static bool IsPow2(Int128 value) => value > Zero && UInt128.IsPow2((UInt128)value);

        public static Int128 LeadingZeroCount(Int128 value) => (Int128)UInt128.LeadingZeroCount((UInt128)value);
        public static Int128 TrailingZeroCount(Int128 value) => (Int128)UInt128.TrailingZeroCount((UInt128)value);
        public static Int128 PopCount(Int128 value) => (Int128)UInt128.PopCount((UInt128)value);

        public static Int128 Log2(Int128 value)
        {
            if (value <= Zero)
                ThrowValueOutOfRange();
            return (Int128)UInt128.Log2((UInt128)value);
        }

        public static Int128 Max(Int128 x, Int128 y) => x >= y ? x : y;
        public static Int128 Min(Int128 x, Int128 y) => x <= y ? x : y;

        public static Int128 MaxMagnitude(Int128 x, Int128 y)
        {
            Int128 ax = Abs(x);
            Int128 ay = Abs(y);
            if (ax > ay) return x;
            if (ax < ay) return y;
            return x > y ? x : y;
        }

        public static Int128 MinMagnitude(Int128 x, Int128 y)
        {
            Int128 ax = Abs(x);
            Int128 ay = Abs(y);
            if (ax < ay) return x;
            if (ax > ay) return y;
            return x < y ? x : y;
        }

        public static Int128 RotateLeft(Int128 value, int rotateAmount) => (Int128)UInt128.RotateLeft((UInt128)value, rotateAmount);
        public static Int128 RotateRight(Int128 value, int rotateAmount) => (Int128)UInt128.RotateRight((UInt128)value, rotateAmount);

        public static int Sign(Int128 value)
        {
            if (value == Zero) return 0;
            return IsNegative(value) ? -1 : 1;
        }

        public static Int128 CreateChecked(UInt128 value)
        {
            if (value._upper >= 0x8000_0000_0000_0000UL)
                ThrowOverflow();
            return new Int128(value);
        }

        public static Int128 CreateChecked(Int128 value) => value;

        public static Int128 CreateSaturating(UInt128 value)
            => value._upper >= 0x8000_0000_0000_0000UL ? MaxValue : new Int128(value);

        public static Int128 CreateSaturating(Int128 value) => value;

        public static Int128 CreateTruncating(UInt128 value) => new Int128(value);
        public static Int128 CreateTruncating(Int128 value) => value;

        public int CompareTo(object? value)
        {
            if (value is null) return 1;
            if (value is Int128 other) return CompareTo(other);
            throw new ArgumentException("Object must be of type Int128.", nameof(value));
        }

        public int CompareTo(Int128 value)
        {
            long aHi = (long)_upper;
            long bHi = (long)value._upper;
            if (aHi < bHi) return -1;
            if (aHi > bHi) return 1;
            if (_lower < value._lower) return -1;
            if (_lower > value._lower) return 1;
            return 0;
        }

        public bool Equals(Int128 other) => _lower == other._lower && _upper == other._upper;
        public override bool Equals(object? obj) => obj is Int128 other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(_lower, _upper);

        public override string ToString() => ToString(null, null);
        public string ToString(IFormatProvider? provider) => ToString(null, provider);
        public string ToString(string? format) => ToString(format, null);

        public string ToString(string? format, IFormatProvider? provider)
        {
            Span<char> buffer = stackalloc char[64];
            if (TryFormat(buffer, out int written, format, provider))
                return new string(buffer.Slice(0, written));
            return FormatSignedDecimal(this);
        }

        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            if (format.Length > 0 && (format[0] == 'x' || format[0] == 'X'))
                return UInt128.TryFormatHex((UInt128)this, destination, out charsWritten, format[0] == 'X', format.Length > 1 ? ParsePrecision(format.Slice(1)) : 0);

            if (this == Zero)
            {
                if (destination.Length < 1) { charsWritten = 0; return false; }
                destination[0] = '0';
                charsWritten = 1;
                return true;
            }

            bool neg = IsNegative(this);
            UInt128 mag = neg ? (UInt128)(-this) : (UInt128)this;
            Span<char> tmp = stackalloc char[42];
            int len = UInt128.WriteDecimalToBuffer(mag, tmp);
            int total = len + (neg ? 1 : 0);
            if (destination.Length < total)
            {
                charsWritten = 0;
                return false;
            }

            int pos = 0;
            if (neg) destination[pos++] = '-';
            tmp.Slice(tmp.Length - len, len).CopyTo(destination.Slice(pos));
            charsWritten = total;
            return true;
        }

        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            Span<char> tmp = stackalloc char[64];
            if (!TryFormat(tmp, out int charsWritten, format, provider) || utf8Destination.Length < charsWritten)
            {
                bytesWritten = 0;
                return false;
            }
            for (int i = 0; i < charsWritten; i++)
                utf8Destination[i] = (byte)tmp[i];
            bytesWritten = charsWritten;
            return true;
        }

        public static Int128 Parse(string s) => Parse(s, NumberStyles.Integer, null);
        public static Int128 Parse(string s, IFormatProvider? provider) => Parse(s, NumberStyles.Integer, provider);
        public static Int128 Parse(string s, NumberStyles style) => Parse(s, style, null);
        public static Int128 Parse(string s, NumberStyles style, IFormatProvider? provider)
        {
            if (s is null) ThrowArgumentNull(nameof(s));
            return Parse(s.AsSpan(), style, provider);
        }

        public static Int128 Parse(ReadOnlySpan<char> s, IFormatProvider? provider = null) => Parse(s, NumberStyles.Integer, provider);
        public static Int128 Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider = null)
        {
            if (!TryParse(s, style, provider, out Int128 result))
                ThrowFormat();
            return result;
        }

        public static Int128 Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider = null) => Parse(utf8Text, NumberStyles.Integer, provider);
        public static Int128 Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out Int128 result))
                ThrowFormat();
            return result;
        }

        public static bool TryParse(string? s, out Int128 result) => TryParse(s, NumberStyles.Integer, null, out result);
        public static bool TryParse(string? s, IFormatProvider? provider, out Int128 result) => TryParse(s, NumberStyles.Integer, provider, out result);
        public static bool TryParse(string? s, NumberStyles style, IFormatProvider? provider, out Int128 result)
        {
            if (s is null) { result = default; return false; }
            return TryParse(s.AsSpan(), style, provider, out result);
        }

        public static bool TryParse(ReadOnlySpan<char> s, out Int128 result) => TryParse(s, NumberStyles.Integer, null, out result);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out Int128 result) => TryParse(s, NumberStyles.Integer, provider, out result);
        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out Int128 result)
        {
            if (!TryParsePartial(s, style, provider, out UInt128 mag, out bool neg))
            {
                result = default;
                return false;
            }
            if (neg)
            {
                if (mag > (UInt128)MaxValue + 1U) { result = default; return false; }
                result = -(Int128)mag;
                return true;
            }
            if (mag > (UInt128)MaxValue) { result = default; return false; }
            result = (Int128)mag;
            return true;
        }

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out Int128 result) => TryParse(utf8Text, NumberStyles.Integer, null, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out Int128 result) => TryParse(utf8Text, NumberStyles.Integer, provider, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out Int128 result)
        {
            Span<char> chars = stackalloc char[64];
            if (utf8Text.Length > chars.Length) { result = default; return false; }
            for (int i = 0; i < utf8Text.Length; i++) chars[i] = (char)utf8Text[i];
            return TryParse(chars.Slice(0, utf8Text.Length), style, provider, out result);
        }

        internal static bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out UInt128 magnitude, out bool isNegative)
            => UInt128.TryParseCore(s, style, out magnitude, out isNegative);

        public static Int128 operator +(Int128 value) => value;

        public static Int128 operator -(Int128 value)
        {
            ulong lower = ~value._lower + 1UL;
            ulong carry = lower == 0UL ? 1UL : 0UL;
            ulong upper = ~value._upper + carry;
            return new Int128(upper, lower);
        }

        public static Int128 operator ~(Int128 value) => new Int128(~value._upper, ~value._lower);
        public static Int128 operator ++(Int128 value) => value + One;
        public static Int128 operator --(Int128 value) => value - One;

        public static Int128 operator +(Int128 left, Int128 right)
        {
            ulong lower = left._lower + right._lower;
            ulong carry = lower < left._lower ? 1UL : 0UL;
            ulong upper = left._upper + right._upper + carry;
            return new Int128(upper, lower);
        }

        public static Int128 operator -(Int128 left, Int128 right)
        {
            ulong lower = left._lower - right._lower;
            ulong borrow = left._lower < right._lower ? 1UL : 0UL;
            ulong upper = left._upper - right._upper - borrow;
            return new Int128(upper, lower);
        }

        public static Int128 operator *(Int128 left, Int128 right)
            => new Int128(UInt128.MultiplyCore((UInt128)left, (UInt128)right));

        public static Int128 operator /(Int128 left, Int128 right) => DivRem(left, right).Quotient;
        public static Int128 operator %(Int128 left, Int128 right) => DivRem(left, right).Remainder;

        public static Int128 operator &(Int128 left, Int128 right) => new Int128(left._upper & right._upper, left._lower & right._lower);
        public static Int128 operator |(Int128 left, Int128 right) => new Int128(left._upper | right._upper, left._lower | right._lower);
        public static Int128 operator ^(Int128 left, Int128 right) => new Int128(left._upper ^ right._upper, left._lower ^ right._lower);

        public static Int128 operator <<(Int128 value, int shiftAmount)
        {
            shiftAmount &= 127;
            if (shiftAmount == 0) return value;
            if (shiftAmount < 64)
                return new Int128((value._upper << shiftAmount) | (value._lower >> (64 - shiftAmount)), value._lower << shiftAmount);
            return new Int128(value._lower << (shiftAmount - 64), 0UL);
        }

        public static Int128 operator >>(Int128 value, int shiftAmount)
        {
            shiftAmount &= 127;
            if (shiftAmount == 0) return value;
            long hi = (long)value._upper;
            if (shiftAmount < 64)
                return new Int128((ulong)(hi >> shiftAmount), (value._lower >> shiftAmount) | (value._upper << (64 - shiftAmount)));
            return new Int128((ulong)(hi >> 63), (ulong)(hi >> (shiftAmount - 64)));
        }

        public static Int128 operator >>>(Int128 value, int shiftAmount)
            => (Int128)((UInt128)value >>> shiftAmount);

        public static bool operator ==(Int128 left, Int128 right) => left.Equals(right);
        public static bool operator !=(Int128 left, Int128 right) => !left.Equals(right);
        public static bool operator <(Int128 left, Int128 right) => left.CompareTo(right) < 0;
        public static bool operator <=(Int128 left, Int128 right) => left.CompareTo(right) <= 0;
        public static bool operator >(Int128 left, Int128 right) => left.CompareTo(right) > 0;
        public static bool operator >=(Int128 left, Int128 right) => left.CompareTo(right) >= 0;

        // Implicit conversions from smaller signed/unsigned integers
        public static implicit operator Int128(sbyte value) => new Int128(value < 0 ? ulong.MaxValue : 0UL, (ulong)(long)value);
        public static implicit operator Int128(short value) => new Int128(value < 0 ? ulong.MaxValue : 0UL, (ulong)(long)value);
        public static implicit operator Int128(int value) => new Int128(value < 0 ? ulong.MaxValue : 0UL, (ulong)(long)value);
        public static implicit operator Int128(long value) => new Int128(value < 0 ? ulong.MaxValue : 0UL, (ulong)value);
        public static implicit operator Int128(nint value) => (Int128)(long)value;

        public static implicit operator Int128(byte value) => new Int128(0UL, value);
        public static implicit operator Int128(ushort value) => new Int128(0UL, value);
        public static implicit operator Int128(uint value) => new Int128(0UL, value);
        public static implicit operator Int128(ulong value) => new Int128(0UL, value);
        public static implicit operator Int128(char value) => new Int128(0UL, value);
        public static implicit operator Int128(nuint value) => new Int128(0UL, (ulong)value);

        // Explicit conversions
        public static explicit operator Int128(float value) => FromDouble((double)value);
        public static explicit operator Int128(double value) => FromDouble(value);
        public static explicit operator Int128(Half value) => FromDouble((double)value);
        public static explicit operator Int128(decimal value) => FromDecimal(value);

        public static explicit operator sbyte(Int128 value) => (sbyte)(long)value._lower;
        public static explicit operator short(Int128 value) => (short)(long)value._lower;
        public static explicit operator int(Int128 value) => (int)(long)value._lower;
        public static explicit operator long(Int128 value) => (long)value._lower;
        public static explicit operator nint(Int128 value) => (nint)(long)value._lower;

        public static explicit operator byte(Int128 value) => (byte)value._lower;
        public static explicit operator ushort(Int128 value) => (ushort)value._lower;
        public static explicit operator uint(Int128 value) => (uint)value._lower;
        public static explicit operator ulong(Int128 value) => value._lower;
        public static explicit operator char(Int128 value) => (char)value._lower;
        public static explicit operator nuint(Int128 value) => (nuint)value._lower;

        public static explicit operator float(Int128 value) => (float)(double)value;
        public static explicit operator Half(Int128 value) => (Half)(double)value;
        public static explicit operator decimal(Int128 value)
        {
            bool neg = IsNegative(value);
            UInt128 mag = neg ? (UInt128)(-value) : (UInt128)value;
            if (mag._upper > uint.MaxValue)
                ThrowOverflow();
            return new decimal((int)(uint)mag._lower, (int)(uint)(mag._lower >> 32), (int)(uint)mag._upper, neg, 0);
        }

        public static explicit operator double(Int128 value)
        {
            bool neg = IsNegative(value);
            UInt128 mag = neg ? (UInt128)(-value) : (UInt128)value;
            double d = (double)mag._upper * 18446744073709551616.0 + (double)mag._lower;
            return neg ? -d : d;
        }

        // Checked explicit conversions
        public static explicit operator checked Int128(float value) => FromDoubleChecked((double)value);
        public static explicit operator checked Int128(double value) => FromDoubleChecked(value);
        public static explicit operator checked Int128(Half value) => FromDoubleChecked((double)value);
        public static explicit operator checked Int128(decimal value) => FromDecimalChecked(value);

        public static explicit operator checked sbyte(Int128 value) => checked((sbyte)checked((long)value));
        public static explicit operator checked short(Int128 value) => checked((short)checked((long)value));
        public static explicit operator checked int(Int128 value) => checked((int)checked((long)value));
        public static explicit operator checked long(Int128 value)
        {
            long expectedHi = value._lower >> 63 == 0 ? 0L : -1L;
            if ((long)value._upper != expectedHi) ThrowOverflow();
            return (long)value._lower;
        }
        public static explicit operator checked nint(Int128 value) => checked((nint)checked((long)value));

        public static explicit operator checked byte(Int128 value) => checked((byte)checked((ulong)value));
        public static explicit operator checked ushort(Int128 value) => checked((ushort)checked((ulong)value));
        public static explicit operator checked uint(Int128 value) => checked((uint)checked((ulong)value));
        public static explicit operator checked ulong(Int128 value)
        {
            if (value._upper != 0UL) ThrowOverflow();
            return value._lower;
        }
        public static explicit operator checked char(Int128 value) => checked((char)checked((ulong)value));
        public static explicit operator checked nuint(Int128 value) => checked((nuint)checked((ulong)value));

        private static Int128 FromDouble(double value)
        {
            if (double.IsNaN(value) || value <= -170141183460469231731687303715884105728.0)
                return MinValue;
            if (value >= 170141183460469231731687303715884105728.0)
                return MaxValue;
            bool neg = value < 0.0;
            double abs = neg ? -value : value;
            UInt128 mag = UInt128.FromDouble(abs);
            return neg ? -(Int128)mag : (Int128)mag;
        }

        private static Int128 FromDoubleChecked(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) ||
                value < -170141183460469231731687303715884105728.0 ||
                value >= 170141183460469231731687303715884105728.0)
                ThrowOverflow();
            return FromDouble(value);
        }

        private static Int128 FromDecimal(decimal value)
        {
            decimal truncated = decimal.Truncate(value);
            int[] bits = decimal.GetBits(truncated);
            UInt128 mag = new UInt128((uint)bits[2], ((ulong)(uint)bits[1] << 32) | (uint)bits[0]);
            bool neg = (bits[3] & unchecked((int)0x80000000)) != 0;
            return neg ? -(Int128)mag : (Int128)mag;
        }

        private static Int128 FromDecimalChecked(decimal value) => FromDecimal(value);

        private static string FormatSignedDecimal(Int128 value)
        {
            if (value == Zero) return "0";
            bool neg = IsNegative(value);
            UInt128 mag = neg ? (UInt128)(-value) : (UInt128)value;
            Span<char> tmp = stackalloc char[42];
            int len = UInt128.WriteDecimalToBuffer(mag, tmp);
            if (!neg)
                return new string(tmp.Slice(tmp.Length - len, len));
            Span<char> outBuf = stackalloc char[len + 1];
            outBuf[0] = '-';
            tmp.Slice(tmp.Length - len, len).CopyTo(outBuf.Slice(1));
            return new string(outBuf);
        }

        private static int ParsePrecision(ReadOnlySpan<char> digits)
        {
            int p = 0;
            for (int i = 0; i < digits.Length; i++)
            {
                char c = digits[i];
                if (c < '0' || c > '9') break;
                p = p * 10 + (c - '0');
            }
            return p;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowDivideByZero() => throw new DivideByZeroException();
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowOverflow() => throw new OverflowException();
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowFormat() => throw new FormatException();
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowValueOutOfRange() => throw new ArgumentOutOfRangeException();
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowArgumentNull(string name) => throw new ArgumentNullException(name);
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowMinMax(Int128 min, Int128 max) => throw new ArgumentException($"min ({min}) must be less than or equal to max ({max}).");
    }

    /// <summary>Represents a 128-bit unsigned integer.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public readonly partial struct UInt128 : IEquatable<UInt128>, IComparable, IComparable<UInt128>, ISpanFormattable, IUtf8SpanFormattable
    {
        internal readonly ulong _lower;
        internal readonly ulong _upper;

        internal ulong Lower => _lower;
        internal ulong Upper => _upper;

        public const int Size = 16;

        public static UInt128 MaxValue => new UInt128(0xFFFF_FFFF_FFFF_FFFFUL, 0xFFFF_FFFF_FFFF_FFFFUL);
        public static UInt128 MinValue => new UInt128(0UL, 0UL);
        public static UInt128 Zero => new UInt128(0UL, 0UL);
        public static UInt128 One => new UInt128(0UL, 1UL);
        public static UInt128 AllBitsSet => MaxValue;
        public static UInt128 AdditiveIdentity => Zero;
        public static UInt128 MultiplicativeIdentity => One;

        public UInt128(ulong upper, ulong lower)
        {
            _upper = upper;
            _lower = lower;
        }

        public static UInt128 Clamp(UInt128 value, UInt128 min, UInt128 max)
        {
            if (min > max)
                ThrowMinMax(min, max);
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        public static (UInt128 Quotient, UInt128 Remainder) DivRem(UInt128 left, UInt128 right)
        {
            if (right == Zero)
                ThrowDivideByZero();

            if (left < right)
                return (Zero, left);
            if (left == right)
                return (One, Zero);

            // Binary long division (shift-and-subtract) over 128 bits.
            UInt128 quotient = Zero;
            UInt128 remainder = Zero;

            for (int bit = 127; bit >= 0; bit--)
            {
                remainder <<= 1;
                ulong extracted = bit >= 64 ? ((left._upper >> (bit - 64)) & 1UL) : ((left._lower >> bit) & 1UL);
                remainder = new UInt128(remainder._upper, remainder._lower | extracted);

                if (remainder >= right)
                {
                    remainder -= right;
                    if (bit >= 64)
                        quotient = new UInt128(quotient._upper | (1UL << (bit - 64)), quotient._lower);
                    else
                        quotient = new UInt128(quotient._upper, quotient._lower | (1UL << bit));
                }
            }

            return (quotient, remainder);
        }

        public static bool IsEvenInteger(UInt128 value) => (value._lower & 1UL) == 0UL;
        public static bool IsNegative(UInt128 value) => false;
        public static bool IsOddInteger(UInt128 value) => (value._lower & 1UL) != 0UL;
        public static bool IsPositive(UInt128 value) => true;
        public static bool IsPow2(UInt128 value) => value != Zero && (value & (value - One)) == Zero;

        public static UInt128 LeadingZeroCount(UInt128 value)
        {
            if (value._upper != 0UL)
                return new UInt128(0UL, (ulong)ulong.LeadingZeroCount(value._upper));
            return new UInt128(0UL, 64UL + (ulong)ulong.LeadingZeroCount(value._lower));
        }

        public static UInt128 TrailingZeroCount(UInt128 value)
        {
            if (value._lower != 0UL)
                return new UInt128(0UL, (ulong)ulong.TrailingZeroCount(value._lower));
            return new UInt128(0UL, 64UL + (ulong)ulong.TrailingZeroCount(value._upper));
        }

        public static UInt128 PopCount(UInt128 value)
            => new UInt128(0UL, (ulong)(ulong.PopCount(value._upper) + ulong.PopCount(value._lower)));

        public static UInt128 Log2(UInt128 value)
        {
            if (value == Zero)
                ThrowValueOutOfRange();
            if (value._upper != 0UL)
                return new UInt128(0UL, 127UL - (ulong)ulong.LeadingZeroCount(value._upper));
            return new UInt128(0UL, 63UL - (ulong)ulong.LeadingZeroCount(value._lower));
        }

        public static UInt128 Max(UInt128 x, UInt128 y) => x >= y ? x : y;
        public static UInt128 Min(UInt128 x, UInt128 y) => x <= y ? x : y;

        public static UInt128 MaxMagnitude(UInt128 x, UInt128 y) => Max(x, y);
        public static UInt128 MinMagnitude(UInt128 x, UInt128 y) => Min(x, y);

        public static UInt128 RotateLeft(UInt128 value, int rotateAmount)
        {
            int shift = rotateAmount & 127;
            if (shift == 0) return value;
            return (value << shift) | (value >>> (128 - shift));
        }

        public static UInt128 RotateRight(UInt128 value, int rotateAmount)
        {
            int shift = rotateAmount & 127;
            if (shift == 0) return value;
            return (value >>> shift) | (value << (128 - shift));
        }

        public static int Sign(UInt128 value) => value == Zero ? 0 : 1;

        public static UInt128 CreateChecked(Int128 value)
        {
            if (Int128.IsNegative(value))
                ThrowOverflow();
            return (UInt128)value;
        }

        public static UInt128 CreateChecked(UInt128 value) => value;

        public static UInt128 CreateSaturating(Int128 value)
            => Int128.IsNegative(value) ? Zero : (UInt128)value;

        public static UInt128 CreateSaturating(UInt128 value) => value;

        public static UInt128 CreateTruncating(Int128 value) => (UInt128)value;
        public static UInt128 CreateTruncating(UInt128 value) => value;

        public int CompareTo(object? value)
        {
            if (value is null) return 1;
            if (value is UInt128 other) return CompareTo(other);
            throw new ArgumentException("Object must be of type UInt128.", nameof(value));
        }

        public int CompareTo(UInt128 value)
        {
            if (_upper < value._upper) return -1;
            if (_upper > value._upper) return 1;
            if (_lower < value._lower) return -1;
            if (_lower > value._lower) return 1;
            return 0;
        }

        public bool Equals(UInt128 other) => _lower == other._lower && _upper == other._upper;
        public override bool Equals(object? obj) => obj is UInt128 other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(_lower, _upper);

        public override string ToString() => ToString(null, null);
        public string ToString(IFormatProvider? provider) => ToString(null, provider);
        public string ToString(string? format) => ToString(format, null);

        public string ToString(string? format, IFormatProvider? provider)
        {
            Span<char> buffer = stackalloc char[64];
            if (TryFormat(buffer, out int written, format, provider))
                return new string(buffer.Slice(0, written));
            Span<char> tmp = stackalloc char[42];
            int len = WriteDecimalToBuffer(this, tmp);
            return new string(tmp.Slice(tmp.Length - len, len));
        }

        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            if (format.Length > 0 && (format[0] == 'x' || format[0] == 'X'))
                return TryFormatHex(this, destination, out charsWritten, format[0] == 'X', format.Length > 1 ? ParsePrecision(format.Slice(1)) : 0);

            Span<char> tmp = stackalloc char[42];
            int len = WriteDecimalToBuffer(this, tmp);
            if (destination.Length < len)
            {
                charsWritten = 0;
                return false;
            }
            tmp.Slice(tmp.Length - len, len).CopyTo(destination);
            charsWritten = len;
            return true;
        }

        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            Span<char> tmp = stackalloc char[64];
            if (!TryFormat(tmp, out int charsWritten, format, provider) || utf8Destination.Length < charsWritten)
            {
                bytesWritten = 0;
                return false;
            }
            for (int i = 0; i < charsWritten; i++)
                utf8Destination[i] = (byte)tmp[i];
            bytesWritten = charsWritten;
            return true;
        }

        public static UInt128 Parse(string s) => Parse(s, NumberStyles.Integer, null);
        public static UInt128 Parse(string s, IFormatProvider? provider) => Parse(s, NumberStyles.Integer, provider);
        public static UInt128 Parse(string s, NumberStyles style) => Parse(s, style, null);
        public static UInt128 Parse(string s, NumberStyles style, IFormatProvider? provider)
        {
            if (s is null) ThrowArgumentNull(nameof(s));
            return Parse(s.AsSpan(), style, provider);
        }

        public static UInt128 Parse(ReadOnlySpan<char> s, IFormatProvider? provider = null) => Parse(s, NumberStyles.Integer, provider);
        public static UInt128 Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider = null)
        {
            if (!TryParse(s, style, provider, out UInt128 result))
                ThrowFormat();
            return result;
        }

        public static UInt128 Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider = null) => Parse(utf8Text, NumberStyles.Integer, provider);
        public static UInt128 Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out UInt128 result))
                ThrowFormat();
            return result;
        }

        public static bool TryParse(string? s, out UInt128 result) => TryParse(s, NumberStyles.Integer, null, out result);
        public static bool TryParse(string? s, IFormatProvider? provider, out UInt128 result) => TryParse(s, NumberStyles.Integer, provider, out result);
        public static bool TryParse(string? s, NumberStyles style, IFormatProvider? provider, out UInt128 result)
        {
            if (s is null) { result = default; return false; }
            return TryParse(s.AsSpan(), style, provider, out result);
        }

        public static bool TryParse(ReadOnlySpan<char> s, out UInt128 result) => TryParse(s, NumberStyles.Integer, null, out result);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out UInt128 result) => TryParse(s, NumberStyles.Integer, provider, out result);
        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out UInt128 result)
        {
            if (!TryParseCore(s, style, out result, out bool neg) || neg)
            {
                result = default;
                return false;
            }
            return true;
        }

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out UInt128 result) => TryParse(utf8Text, NumberStyles.Integer, null, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out UInt128 result) => TryParse(utf8Text, NumberStyles.Integer, provider, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out UInt128 result)
        {
            Span<char> chars = stackalloc char[64];
            if (utf8Text.Length > chars.Length) { result = default; return false; }
            for (int i = 0; i < utf8Text.Length; i++) chars[i] = (char)utf8Text[i];
            return TryParse(chars.Slice(0, utf8Text.Length), style, provider, out result);
        }

        internal static bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out UInt128 result)
            => TryParseCore(s, style, out result, out _);

        internal static bool TryParseCore(ReadOnlySpan<char> s, NumberStyles style, out UInt128 result, out bool isNegative)
        {
            result = Zero;
            isNegative = false;

            int i = 0;
            if ((style & NumberStyles.AllowLeadingWhite) != 0)
                while (i < s.Length && char.IsWhiteSpace(s[i])) i++;

            if (i < s.Length)
            {
                if (s[i] == '-')
                {
                    if ((style & NumberStyles.AllowLeadingSign) == 0) return false;
                    isNegative = true;
                    i++;
                }
                else if (s[i] == '+')
                {
                    if ((style & NumberStyles.AllowLeadingSign) == 0) return false;
                    i++;
                }
            }

            bool hex = (style & NumberStyles.AllowHexSpecifier) != 0;
            int start = i;
            UInt128 ten = new UInt128(0UL, 10UL);
            UInt128 sixteen = new UInt128(0UL, 16UL);

            while (i < s.Length)
            {
                char c = s[i];
                uint digit;
                if (c >= '0' && c <= '9') digit = (uint)(c - '0');
                else if (hex && c >= 'a' && c <= 'f') digit = (uint)(c - 'a' + 10);
                else if (hex && c >= 'A' && c <= 'F') digit = (uint)(c - 'A' + 10);
                else break;

                UInt128 baseVal = hex ? sixteen : ten;
                UInt128 next = MultiplyCore(result, baseVal);
                if (next._upper < result._upper || (next._upper == result._upper && next._lower < result._lower && !hex))
                    return false;
                UInt128 added = next + new UInt128(0UL, digit);
                if (added < next) return false;
                result = added;
                i++;
            }

            if (i == start) return false;

            if ((style & NumberStyles.AllowTrailingWhite) != 0)
                while (i < s.Length && char.IsWhiteSpace(s[i])) i++;

            return i == s.Length;
        }

        internal static int WriteDecimalToBuffer(UInt128 value, Span<char> buffer)
        {
            if (value == Zero)
            {
                buffer[buffer.Length - 1] = '0';
                return 1;
            }
            int idx = buffer.Length;
            UInt128 ten = new UInt128(0UL, 10UL);
            while (value != Zero)
            {
                var (q, r) = DivRem(value, ten);
                buffer[--idx] = (char)('0' + (uint)r._lower);
                value = q;
            }
            return buffer.Length - idx;
        }

        internal static bool TryFormatHex(UInt128 value, Span<char> destination, out int charsWritten, bool upper, int minDigits)
        {
            const string lowerHex = "0123456789abcdef";
            const string upperHex = "0123456789ABCDEF";
            string alphabet = upper ? upperHex : lowerHex;

            Span<char> tmp = stackalloc char[32];
            int len = 0;
            UInt128 cur = value;
            do
            {
                tmp[len++] = alphabet[(int)(cur._lower & 0xFUL)];
                cur >>>= 4;
            } while (cur != Zero);

            while (len < minDigits && len < 32)
                tmp[len++] = '0';

            if (destination.Length < len)
            {
                charsWritten = 0;
                return false;
            }
            for (int i = 0; i < len; i++)
                destination[i] = tmp[len - 1 - i];
            charsWritten = len;
            return true;
        }

        internal static UInt128 MultiplyCore(UInt128 left, UInt128 right)
        {
            // Schoolbook 32-bit limb multiplication into 128-bit result.
            uint a0 = (uint)left._lower;
            uint a1 = (uint)(left._lower >> 32);
            uint a2 = (uint)left._upper;
            uint a3 = (uint)(left._upper >> 32);

            uint b0 = (uint)right._lower;
            uint b1 = (uint)(right._lower >> 32);
            uint b2 = (uint)right._upper;
            uint b3 = (uint)(right._upper >> 32);

            ulong acc0 = (ulong)a0 * b0;
            ulong acc1 = (ulong)a0 * b1 + (ulong)a1 * b0 + (acc0 >> 32);
            ulong acc2 = (ulong)a0 * b2 + (ulong)a1 * b1 + (ulong)a2 * b0 + (acc1 >> 32);
            ulong acc3 = (ulong)a0 * b3 + (ulong)a1 * b2 + (ulong)a2 * b1 + (ulong)a3 * b0 + (acc2 >> 32);

            ulong lower = ((uint)acc0) | (acc1 << 32);
            ulong upper = ((uint)acc2) | (acc3 << 32);
            return new UInt128(upper, lower);
        }

        public static UInt128 operator +(UInt128 value) => value;
        public static UInt128 operator ~(UInt128 value) => new UInt128(~value._upper, ~value._lower);
        public static UInt128 operator ++(UInt128 value) => value + One;
        public static UInt128 operator --(UInt128 value) => value - One;

        public static UInt128 operator +(UInt128 left, UInt128 right)
        {
            ulong lower = left._lower + right._lower;
            ulong carry = lower < left._lower ? 1UL : 0UL;
            ulong upper = left._upper + right._upper + carry;
            return new UInt128(upper, lower);
        }

        public static UInt128 operator -(UInt128 left, UInt128 right)
        {
            ulong lower = left._lower - right._lower;
            ulong borrow = left._lower < right._lower ? 1UL : 0UL;
            ulong upper = left._upper - right._upper - borrow;
            return new UInt128(upper, lower);
        }

        public static UInt128 operator *(UInt128 left, UInt128 right) => MultiplyCore(left, right);
        public static UInt128 operator /(UInt128 left, UInt128 right) => DivRem(left, right).Quotient;
        public static UInt128 operator %(UInt128 left, UInt128 right) => DivRem(left, right).Remainder;

        public static UInt128 operator &(UInt128 left, UInt128 right) => new UInt128(left._upper & right._upper, left._lower & right._lower);
        public static UInt128 operator |(UInt128 left, UInt128 right) => new UInt128(left._upper | right._upper, left._lower | right._lower);
        public static UInt128 operator ^(UInt128 left, UInt128 right) => new UInt128(left._upper ^ right._upper, left._lower ^ right._lower);

        public static UInt128 operator <<(UInt128 value, int shiftAmount)
        {
            shiftAmount &= 127;
            if (shiftAmount == 0) return value;
            if (shiftAmount < 64)
                return new UInt128((value._upper << shiftAmount) | (value._lower >> (64 - shiftAmount)), value._lower << shiftAmount);
            return new UInt128(value._lower << (shiftAmount - 64), 0UL);
        }

        public static UInt128 operator >>(UInt128 value, int shiftAmount) => value >>> shiftAmount;

        public static UInt128 operator >>>(UInt128 value, int shiftAmount)
        {
            shiftAmount &= 127;
            if (shiftAmount == 0) return value;
            if (shiftAmount < 64)
                return new UInt128(value._upper >> shiftAmount, (value._lower >> shiftAmount) | (value._upper << (64 - shiftAmount)));
            return new UInt128(0UL, value._upper >> (shiftAmount - 64));
        }

        public static bool operator ==(UInt128 left, UInt128 right) => left.Equals(right);
        public static bool operator !=(UInt128 left, UInt128 right) => !left.Equals(right);
        public static bool operator <(UInt128 left, UInt128 right) => left.CompareTo(right) < 0;
        public static bool operator <=(UInt128 left, UInt128 right) => left.CompareTo(right) <= 0;
        public static bool operator >(UInt128 left, UInt128 right) => left.CompareTo(right) > 0;
        public static bool operator >=(UInt128 left, UInt128 right) => left.CompareTo(right) >= 0;

        // Implicit conversions from unsigned/char primitives
        public static implicit operator UInt128(byte value) => new UInt128(0UL, value);
        public static implicit operator UInt128(ushort value) => new UInt128(0UL, value);
        public static implicit operator UInt128(uint value) => new UInt128(0UL, value);
        public static implicit operator UInt128(ulong value) => new UInt128(0UL, value);
        public static implicit operator UInt128(char value) => new UInt128(0UL, value);
        public static implicit operator UInt128(nuint value) => new UInt128(0UL, (ulong)value);

        // Explicit conversions
        public static explicit operator UInt128(sbyte value) => new UInt128(value < 0 ? ulong.MaxValue : 0UL, (ulong)(long)value);
        public static explicit operator UInt128(short value) => new UInt128(value < 0 ? ulong.MaxValue : 0UL, (ulong)(long)value);
        public static explicit operator UInt128(int value) => new UInt128(value < 0 ? ulong.MaxValue : 0UL, (ulong)(long)value);
        public static explicit operator UInt128(long value) => new UInt128(value < 0 ? ulong.MaxValue : 0UL, (ulong)value);
        public static explicit operator UInt128(nint value) => new UInt128(value < 0 ? ulong.MaxValue : 0UL, (ulong)(long)value);

        public static explicit operator UInt128(float value) => FromDouble((double)value);
        public static explicit operator UInt128(double value) => FromDouble(value);
        public static explicit operator UInt128(Half value) => FromDouble((double)value);
        public static explicit operator UInt128(decimal value) => FromDecimal(value);

        public static explicit operator byte(UInt128 value) => (byte)value._lower;
        public static explicit operator ushort(UInt128 value) => (ushort)value._lower;
        public static explicit operator uint(UInt128 value) => (uint)value._lower;
        public static explicit operator ulong(UInt128 value) => value._lower;
        public static explicit operator char(UInt128 value) => (char)value._lower;
        public static explicit operator nuint(UInt128 value) => (nuint)value._lower;

        public static explicit operator sbyte(UInt128 value) => (sbyte)(long)value._lower;
        public static explicit operator short(UInt128 value) => (short)(long)value._lower;
        public static explicit operator int(UInt128 value) => (int)(long)value._lower;
        public static explicit operator long(UInt128 value) => (long)value._lower;
        public static explicit operator nint(UInt128 value) => (nint)(long)value._lower;

        public static explicit operator float(UInt128 value) => (float)(double)value;
        public static explicit operator Half(UInt128 value) => (Half)(double)value;
        public static explicit operator decimal(UInt128 value)
        {
            if (value._upper > uint.MaxValue)
                ThrowOverflow();
            return new decimal((int)(uint)value._lower, (int)(uint)(value._lower >> 32), (int)(uint)value._upper, false, 0);
        }

        public static explicit operator double(UInt128 value)
            => (double)value._upper * 18446744073709551616.0 + (double)value._lower;

        // Checked explicit conversions
        public static explicit operator checked UInt128(sbyte value) => value < 0 ? ThrowOverflowReturn() : new UInt128(0UL, (ulong)value);
        public static explicit operator checked UInt128(short value) => value < 0 ? ThrowOverflowReturn() : new UInt128(0UL, (ulong)value);
        public static explicit operator checked UInt128(int value) => value < 0 ? ThrowOverflowReturn() : new UInt128(0UL, (ulong)value);
        public static explicit operator checked UInt128(long value) => value < 0 ? ThrowOverflowReturn() : new UInt128(0UL, (ulong)value);
        public static explicit operator checked UInt128(nint value) => value < 0 ? ThrowOverflowReturn() : new UInt128(0UL, (ulong)value);
        public static explicit operator checked UInt128(float value) => FromDoubleChecked((double)value);
        public static explicit operator checked UInt128(double value) => FromDoubleChecked(value);
        public static explicit operator checked UInt128(Half value) => FromDoubleChecked((double)value);
        public static explicit operator checked UInt128(decimal value) => FromDecimalChecked(value);

        public static explicit operator checked byte(UInt128 value) { if (value._upper != 0UL) ThrowOverflow(); return checked((byte)value._lower); }
        public static explicit operator checked ushort(UInt128 value) { if (value._upper != 0UL) ThrowOverflow(); return checked((ushort)value._lower); }
        public static explicit operator checked uint(UInt128 value) { if (value._upper != 0UL) ThrowOverflow(); return checked((uint)value._lower); }
        public static explicit operator checked ulong(UInt128 value) { if (value._upper != 0UL) ThrowOverflow(); return value._lower; }
        public static explicit operator checked char(UInt128 value) { if (value._upper != 0UL) ThrowOverflow(); return checked((char)value._lower); }
        public static explicit operator checked nuint(UInt128 value) { if (value._upper != 0UL) ThrowOverflow(); return checked((nuint)value._lower); }

        public static explicit operator checked sbyte(UInt128 value) => checked((sbyte)checked((long)value));
        public static explicit operator checked short(UInt128 value) => checked((short)checked((long)value));
        public static explicit operator checked int(UInt128 value) => checked((int)checked((long)value));
        public static explicit operator checked long(UInt128 value)
        {
            if (value._upper >= 0x8000_0000_0000_0000UL) ThrowOverflow();
            return (long)value._lower;
        }
        public static explicit operator checked nint(UInt128 value) => checked((nint)checked((long)value));

        internal static UInt128 FromDouble(double value)
        {
            if (double.IsNaN(value) || value <= 0.0) return Zero;
            if (value >= 340282366920938463463374607431768211456.0) return MaxValue;
            ulong upper = (ulong)(value / 18446744073709551616.0);
            double rem = value - (double)upper * 18446744073709551616.0;
            ulong lower = (ulong)rem;
            return new UInt128(upper, lower);
        }

        private static UInt128 FromDoubleChecked(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0.0 ||
                value >= 340282366920938463463374607431768211456.0)
                ThrowOverflow();
            return FromDouble(value);
        }

        private static UInt128 FromDecimal(decimal value)
        {
            decimal truncated = decimal.Truncate(value);
            if (truncated < 0m) return Zero;
            int[] bits = decimal.GetBits(truncated);
            return new UInt128((uint)bits[2], ((ulong)(uint)bits[1] << 32) | (uint)bits[0]);
        }

        private static UInt128 FromDecimalChecked(decimal value)
        {
            if (value < 0m) ThrowOverflow();
            return FromDecimal(value);
        }

        private static int ParsePrecision(ReadOnlySpan<char> digits)
        {
            int p = 0;
            for (int i = 0; i < digits.Length; i++)
            {
                char c = digits[i];
                if (c < '0' || c > '9') break;
                p = p * 10 + (c - '0');
            }
            return p;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowDivideByZero() => throw new DivideByZeroException();
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowOverflow() => throw new OverflowException();
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static UInt128 ThrowOverflowReturn() => throw new OverflowException();
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowFormat() => throw new FormatException();
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowValueOutOfRange() => throw new ArgumentOutOfRangeException();
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowArgumentNull(string name) => throw new ArgumentNullException(name);
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowMinMax(UInt128 min, UInt128 max) => throw new ArgumentException($"min ({min}) must be less than or equal to max ({max}).");
    }
}