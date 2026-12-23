#nullable enable

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace System;

/// <summary>Represents a half-precision floating-point number (IEEE-754 binary16).</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly partial struct Half : IComparable, IComparable<Half>, IEquatable<Half>
{
    internal readonly ushort _value;

    // IEEE-754 binary16 bit layout constants
    private const ushort SignMask = 0x8000;
    private const ushort ExponentMask = 0x7C00;
    private const ushort SignificandMask = 0x03FF;
    private const ushort QuietNaNBit = 0x0200;
    private const int ExponentShift = 10;
    private const int ExponentBias = 15;

    private const ushort PositiveZeroBits = 0x0000;
    private const ushort NegativeZeroBits = 0x8000;
    private const ushort PositiveOneBits = 0x3C00;
    private const ushort NegativeOneBits = 0xBC00;
    private const ushort PositiveInfinityBits = 0x7C00;
    private const ushort NegativeInfinityBits = 0xFC00;
    private const ushort EpsilonBits = 0x0001;
    private const ushort MaxValueBits = 0x7BFF;
    private const ushort MinValueBits = 0xFBFF;
    private const ushort NaNBits = 0x7E00;
    private const ushort EBits = 0x4170;        // ~2.71875 (closest binary16 to e=2.71828)
    private const ushort PiBits = 0x4248;       // ~3.140625 (closest binary16 to pi=3.14159)
    private const ushort TauBits = 0x4648;      // ~6.28125 (closest binary16 to tau=6.28318)

    public static Half Epsilon => new(EpsilonBits);
    public static Half MaxValue => new(MaxValueBits);
    public static Half MinValue => new(MinValueBits);
    public static Half NaN => new(NaNBits);
    public static Half NegativeInfinity => new(NegativeInfinityBits);
    public static Half NegativeOne => new(NegativeOneBits);
    public static Half NegativeZero => new(NegativeZeroBits);
    public static Half One => new(PositiveOneBits);
    public static Half PositiveInfinity => new(PositiveInfinityBits);
    public static Half Zero => new(PositiveZeroBits);
    public static Half E => new(EBits);
    public static Half Pi => new(PiBits);
    public static Half Tau => new(TauBits);
    public static Half MultiplicativeIdentity => One;

    internal Half(ushort bits) => _value = bits;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal ushort ToBits() => _value;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Half FromBits(ushort bits) => new(bits);

    // -------------------------------------------------------------------------
    // Classification
    // -------------------------------------------------------------------------

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsFinite(Half value) => (value._value & 0x7FFF) < PositiveInfinityBits;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsInfinity(Half value) => (value._value & 0x7FFF) == PositiveInfinityBits;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsNaN(Half value) => (value._value & 0x7FFF) > PositiveInfinityBits;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsNegative(Half value) => (value._value & SignMask) != 0;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsNegativeInfinity(Half value) => value._value == NegativeInfinityBits;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsNormal(Half value)
    {
        int exp = value._value & ExponentMask;
        return exp != 0 && exp != ExponentMask;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsPositiveInfinity(Half value) => value._value == PositiveInfinityBits;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsSubnormal(Half value)
    {
        int abs = value._value & 0x7FFF;
        return abs != 0 && abs < 0x0400;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsZero(Half value) => (value._value & 0x7FFF) == 0;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsPositive(Half value) => (value._value & SignMask) == 0;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsRealNumber(Half value) => !IsNaN(value);

    public static bool IsInteger(Half value)
    {
        if (!IsFinite(value)) return false;
        float f = (float)value;
        return MathF.Truncate(f) == f;
    }

    public static bool IsEvenInteger(Half value)
    {
        if (!IsFinite(value)) return false;
        float f = (float)value;
        if (MathF.Truncate(f) != f) return false;
        return MathF.IEEERemainder(f, 2.0f) == 0.0f;
    }

    public static bool IsOddInteger(Half value)
    {
        if (!IsFinite(value)) return false;
        float f = (float)value;
        if (MathF.Truncate(f) != f) return false;
        return MathF.Abs(MathF.IEEERemainder(f, 2.0f)) == 1.0f;
    }

    public static int Sign(Half value)
    {
        if (IsNaN(value))
            throw new ArithmeticException("Value is NaN.");
        if (IsZero(value))
            return 0;
        return IsNegative(value) ? -1 : 1;
    }

    // -------------------------------------------------------------------------
    // Equality & Comparison
    // -------------------------------------------------------------------------

    public int CompareTo(object? obj)
    {
        if (obj is null) return 1;
        if (obj is Half other) return CompareTo(other);
        throw new ArgumentException("Object must be of type Half.", nameof(obj));
    }

    public int CompareTo(Half other)
    {
        bool thisNaN = IsNaN(this);
        bool otherNaN = IsNaN(other);
        if (thisNaN) return otherNaN ? 0 : 1;
        if (otherNaN) return -1;

        float a = (float)this;
        float b = (float)other;
        if (a < b) return -1;
        if (a > b) return 1;

        // Handle -0.0 vs +0.0
        bool aNeg = IsNegative(this);
        bool bNeg = IsNegative(other);
        if (aNeg == bNeg) return 0;
        return aNeg ? -1 : 1;
    }

    public override bool Equals(object? obj) => obj is Half other && Equals(other);

    public bool Equals(Half other)
    {
        if (_value == other._value) return true;
        if (IsNaN(this) && IsNaN(other)) return true;
        if (IsZero(this) && IsZero(other)) return true;
        return false;
    }

    public override int GetHashCode()
    {
        if (IsZero(this)) return 0;
        if (IsNaN(this)) return NaNBits;
        return _value;
    }

    // -------------------------------------------------------------------------
    // Formatting & Parsing
    // -------------------------------------------------------------------------

    public override string ToString() => ((float)this).ToString();

    public string ToString(IFormatProvider? provider) => ((float)this).ToString(provider);

    public string ToString(string? format) => ((float)this).ToString(format);

    public string ToString(string? format, IFormatProvider? provider) => ((float)this).ToString(format, provider);

    public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        => ((float)this).TryFormat(destination, out charsWritten, format, provider);

    public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        => ((float)this).TryFormat(utf8Destination, out bytesWritten, format, provider);

    public static Half Parse(string s) => (Half)float.Parse(s);

    public static Half Parse(string s, IFormatProvider? provider) => (Half)float.Parse(s, provider);

    public static Half Parse(string s, NumberStyles style) => (Half)float.Parse(s, style);

    public static Half Parse(string s, NumberStyles style, IFormatProvider? provider) => (Half)float.Parse(s, style, provider);

    public static Half Parse(ReadOnlySpan<char> s, IFormatProvider? provider = null) => (Half)float.Parse(s, NumberStyles.Float | NumberStyles.AllowThousands, provider);

    public static Half Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider = null) => (Half)float.Parse(s, style, provider);

    public static Half Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider = null) => (Half)float.Parse(utf8Text, NumberStyles.Float | NumberStyles.AllowThousands, provider);

    public static Half Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider = null) => (Half)float.Parse(utf8Text, style, provider);

    public static bool TryParse(string? s, out Half result)
    {
        if (float.TryParse(s, out float f))
        {
            result = (Half)f;
            return true;
        }
        result = default;
        return false;
    }

    public static bool TryParse(string? s, IFormatProvider? provider, out Half result)
    {
        if (float.TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, provider, out float f))
        {
            result = (Half)f;
            return true;
        }
        result = default;
        return false;
    }

    public static bool TryParse(string? s, NumberStyles style, IFormatProvider? provider, out Half result)
    {
        if (float.TryParse(s, style, provider, out float f))
        {
            result = (Half)f;
            return true;
        }
        result = default;
        return false;
    }

    public static bool TryParse(ReadOnlySpan<char> s, out Half result)
    {
        if (float.TryParse(s, out float f))
        {
            result = (Half)f;
            return true;
        }
        result = default;
        return false;
    }

    public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out Half result)
    {
        if (float.TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, provider, out float f))
        {
            result = (Half)f;
            return true;
        }
        result = default;
        return false;
    }

    public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out Half result)
    {
        if (float.TryParse(s, style, provider, out float f))
        {
            result = (Half)f;
            return true;
        }
        result = default;
        return false;
    }

    public static bool TryParse(ReadOnlySpan<byte> utf8Text, out Half result)
    {
        if (float.TryParse(utf8Text, out float f))
        {
            result = (Half)f;
            return true;
        }
        result = default;
        return false;
    }

    public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out Half result)
    {
        if (float.TryParse(utf8Text, NumberStyles.Float | NumberStyles.AllowThousands, provider, out float f))
        {
            result = (Half)f;
            return true;
        }
        result = default;
        return false;
    }

    public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out Half result)
    {
        if (float.TryParse(utf8Text, style, provider, out float f))
        {
            result = (Half)f;
            return true;
        }
        result = default;
        return false;
    }

    // -------------------------------------------------------------------------
    // IEEE-754 binary16 <-> float bit-level conversions
    // -------------------------------------------------------------------------

    public static explicit operator float(Half value)
    {
        uint h = value._value;
        uint sign = (h & 0x8000u) << 16;
        uint exp = (h & 0x7C00u) >> 10;
        uint frac = h & 0x03FFu;

        uint bits;
        if (exp == 0)
        {
            if (frac == 0)
            {
                bits = sign;
            }
            else
            {
                // Subnormal binary16 -> normalize to float
                exp = 1;
                while ((frac & 0x0400u) == 0)
                {
                    frac <<= 1;
                    exp--;
                }
                frac &= 0x03FFu;
                bits = sign | ((exp + (127 - ExponentBias)) << 23) | (frac << 13);
            }
        }
        else if (exp == 0x1Fu)
        {
            // Inf or NaN
            bits = sign | 0x7F800000u | (frac << 13);
            if (frac != 0)
                bits |= 0x00400000u; // ensure quiet NaN
        }
        else
        {
            bits = sign | ((exp + (127 - ExponentBias)) << 23) | (frac << 13);
        }

        return BitConverter.UInt32BitsToSingle(bits);
    }

    public static explicit operator Half(float value)
    {
        uint bits = BitConverter.SingleToUInt32Bits(value);
        uint sign = (bits >> 16) & 0x8000u;
        int exp = (int)((bits >> 23) & 0xFFu) - 127 + ExponentBias;
        uint frac = bits & 0x007FFFFFu;

        if (exp > 30)
        {
            if (exp == 128 - 127 + ExponentBias && frac != 0)
            {
                // NaN: preserve quiet bit
                ushort qnan = (ushort)(sign | 0x7E00u | (frac >> 13));
                if ((qnan & SignificandMask) == 0)
                    qnan |= QuietNaNBit;
                return new Half(qnan);
            }
            // Overflow -> Infinity
            return new Half((ushort)(sign | PositiveInfinityBits));
        }

        if (exp <= 0)
        {
            if (exp < -10)
            {
                // Underflow to signed zero
                return new Half((ushort)sign);
            }

            // Subnormal binary16 with round-to-nearest-even
            uint mant = frac | 0x00800000u;
            int shift = 14 - exp;
            ushort result = (ushort)(mant >> shift);

            uint remMask = (1u << shift) - 1u;
            uint halfWay = 1u << (shift - 1);
            uint rem = mant & remMask;
            if (rem > halfWay || (rem == halfWay && (result & 1u) != 0))
            {
                result++;
                if (result == 0x0400u)
                {
                    // Rounded up to smallest normal
                    return new Half((ushort)(sign | 0x0400u));
                }
            }

            return new Half((ushort)(sign | result));
        }

        // Normal binary16 with round-to-nearest-even
        ushort hExp = (ushort)(exp << ExponentShift);
        ushort hFrac = (ushort)(frac >> 13);
        uint roundBits = frac & 0x00001FFFu;
        const uint half = 0x00001000u;

        ushort res = (ushort)(sign | hExp | hFrac);
        if (roundBits > half || (roundBits == half && (hFrac & 1u) != 0))
        {
            res++;
            if ((res & ExponentMask) == ExponentMask)
            {
                // Overflowed to Inf
                res = (ushort)(sign | PositiveInfinityBits);
            }
        }

        return new Half(res);
    }

    // -------------------------------------------------------------------------
    // Conversions
    // -------------------------------------------------------------------------

    public static explicit operator double(Half value) => (float)value;
    public static explicit operator decimal(Half value) => (decimal)(float)value;

    public static explicit operator Half(double value) => (Half)(float)value;
    public static explicit operator Half(decimal value) => (Half)(float)value;

    // byte/sbyte implicit conversions are in NumericsWave51Extra.cs
    public static explicit operator Half(short value) => (Half)(float)value;
    public static explicit operator Half(ushort value) => (Half)(float)value;
    public static explicit operator Half(int value) => (Half)(float)value;
    public static explicit operator Half(uint value) => (Half)(float)value;
    public static explicit operator Half(long value) => (Half)(float)value;
    public static explicit operator Half(ulong value) => (Half)(float)value;
    public static explicit operator Half(char value) => (Half)(float)value;
    public static explicit operator Half(nint value) => (Half)(float)value;
    public static explicit operator Half(nuint value) => (Half)(float)value;

    public static explicit operator byte(Half value) => (byte)(float)value;
    public static explicit operator sbyte(Half value) => (sbyte)(float)value;
    public static explicit operator short(Half value) => (short)(float)value;
    public static explicit operator ushort(Half value) => (ushort)(float)value;
    public static explicit operator int(Half value) => (int)(float)value;
    public static explicit operator uint(Half value) => (uint)(float)value;
    public static explicit operator long(Half value) => (long)(float)value;
    public static explicit operator ulong(Half value) => (ulong)(float)value;
    public static explicit operator char(Half value) => (char)(float)value;
    public static explicit operator nint(Half value) => (nint)(float)value;
    public static explicit operator nuint(Half value) => (nuint)(float)value;

    // -------------------------------------------------------------------------
    // Operators
    // -------------------------------------------------------------------------

    public static Half operator +(Half value) => value;
    public static Half operator -(Half value) => new((ushort)(value._value ^ SignMask));

    public static Half operator ++(Half value) => (Half)((float)value + 1.0f);
    public static Half operator --(Half value) => (Half)((float)value - 1.0f);

    public static Half operator +(Half left, Half right) => (Half)((float)left + (float)right);
    public static Half operator -(Half left, Half right) => (Half)((float)left - (float)right);
    public static Half operator *(Half left, Half right) => (Half)((float)left * (float)right);
    public static Half operator /(Half left, Half right) => (Half)((float)left / (float)right);
    public static Half operator %(Half left, Half right) => (Half)((float)left % (float)right);

    public static bool operator ==(Half left, Half right) => left.Equals(right);
    public static bool operator !=(Half left, Half right) => !left.Equals(right);
    public static bool operator <(Half left, Half right) => (float)left < (float)right;
    public static bool operator <=(Half left, Half right) => (float)left <= (float)right;
    public static bool operator >(Half left, Half right) => (float)left > (float)right;
    public static bool operator >=(Half left, Half right) => (float)left >= (float)right;

    // -------------------------------------------------------------------------
    // Math / Rounding / Trig / Exp / Log / Helpers
    // -------------------------------------------------------------------------

    public static Half Abs(Half value) => new((ushort)(value._value & 0x7FFF));

    public static Half Max(Half x, Half y)
    {
        if (IsNaN(x) || IsNaN(y)) return NaN;
        return x >= y ? x : y;
    }

    public static Half Min(Half x, Half y)
    {
        if (IsNaN(x) || IsNaN(y)) return NaN;
        return x <= y ? x : y;
    }

    public static Half MaxMagnitude(Half x, Half y)
    {
        Half ax = Abs(x);
        Half ay = Abs(y);
        if (IsNaN(ax)) return x;
        if (ax > ay) return x;
        if (ax < ay) return y;
        return IsNegative(x) ? y : x;
    }

    public static Half MinMagnitude(Half x, Half y)
    {
        Half ax = Abs(x);
        Half ay = Abs(y);
        if (IsNaN(ax)) return x;
        if (ax < ay) return x;
        if (ax > ay) return y;
        return IsNegative(x) ? x : y;
    }

    public static Half MaxNumber(Half x, Half y)
    {
        if (IsNaN(x)) return y;
        if (IsNaN(y)) return x;
        if (IsZero(x) && IsZero(y)) return IsNegative(x) ? y : x;
        return x > y ? x : y;
    }

    public static Half MinNumber(Half x, Half y)
    {
        if (IsNaN(x)) return y;
        if (IsNaN(y)) return x;
        if (IsZero(x) && IsZero(y)) return IsNegative(x) ? x : y;
        return x < y ? x : y;
    }

    public static Half MaxMagnitudeNumber(Half x, Half y)
    {
        if (IsNaN(x)) return y;
        if (IsNaN(y)) return x;
        return MaxMagnitude(x, y);
    }

    public static Half MinMagnitudeNumber(Half x, Half y)
    {
        if (IsNaN(x)) return y;
        if (IsNaN(y)) return x;
        return MinMagnitude(x, y);
    }

    public static Half Clamp(Half value, Half min, Half max)
    {
        if (min > max)
            throw new ArgumentException($"'{min}' cannot be greater than '{max}'.");
        if (value < min) return min;
        if (value > max) return max;
        return value;
    }

    public static Half CopySign(Half value, Half sign)
        => new((ushort)((value._value & 0x7FFF) | (sign._value & SignMask)));

    public static Half ScaleB(Half x, int n)
    {
        if (!IsFinite(x) || IsZero(x)) return x;
        float scaled = MathF.ScaleB((float)x, n);
        return (Half)scaled;
    }

    public static Half FusedMultiplyAdd(Half left, Half right, Half addend)
        => (Half)MathF.FusedMultiplyAdd((float)left, (float)right, (float)addend);

    public static Half BitIncrement(Half x)
    {
        ushort bits = x._value;
        if (IsNaN(x)) return x;
        if (bits == PositiveInfinityBits) return x;
        if (bits == NegativeZeroBits) return Epsilon;
        if ((bits & SignMask) != 0)
            return new Half((ushort)(bits - 1));
        return new Half((ushort)(bits + 1));
    }

    public static Half BitDecrement(Half x)
    {
        ushort bits = x._value;
        if (IsNaN(x)) return x;
        if (bits == NegativeInfinityBits) return x;
        if (bits == PositiveZeroBits) return new Half((ushort)(SignMask | EpsilonBits));
        if ((bits & SignMask) != 0)
            return new Half((ushort)(bits + 1));
        return new Half((ushort)(bits - 1));
    }

    public static Half Round(Half x) => (Half)MathF.Round((float)x);
    public static Half Round(Half x, int digits) => (Half)MathF.Round((float)x, digits);
    public static Half Round(Half x, MidpointRounding mode) => (Half)MathF.Round((float)x, mode);
    public static Half Round(Half x, int digits, MidpointRounding mode) => (Half)MathF.Round((float)x, digits, mode);

    public static Half Ceiling(Half x) => (Half)MathF.Ceiling((float)x);
    public static Half Floor(Half x) => (Half)MathF.Floor((float)x);
    public static Half Truncate(Half x) => (Half)MathF.Truncate((float)x);

    public static Half Sqrt(Half x) => (Half)MathF.Sqrt((float)x);
    public static Half Cbrt(Half x) => (Half)MathF.Cbrt((float)x);

    public static Half Exp(Half x) => (Half)MathF.Exp((float)x);
    public static Half Exp2(Half x) => (Half)MathF.Pow(2.0f, (float)x);
    public static Half Exp10(Half x) => (Half)MathF.Pow(10.0f, (float)x);

    public static Half ExpM1(Half x) => (Half)(MathF.Exp((float)x) - 1.0f);
    public static Half Exp2M1(Half x) => (Half)(MathF.Pow(2.0f, (float)x) - 1.0f);
    public static Half Exp10M1(Half x) => (Half)(MathF.Pow(10.0f, (float)x) - 1.0f);

    public static Half Log(Half x) => (Half)MathF.Log((float)x);
    public static Half Log(Half x, Half newBase) => (Half)MathF.Log((float)x, (float)newBase);
    public static Half Log2(Half x) => (Half)MathF.Log2((float)x);
    public static Half Log10(Half x) => (Half)MathF.Log10((float)x);

    public static Half LogP1(Half x) => (Half)MathF.Log(1.0f + (float)x);
    public static Half Log2P1(Half x) => (Half)MathF.Log2(1.0f + (float)x);
    public static Half Log10P1(Half x) => (Half)MathF.Log10(1.0f + (float)x);

    public static Half Pow(Half x, Half y) => (Half)MathF.Pow((float)x, (float)y);

    public static Half Sin(Half x) => (Half)MathF.Sin((float)x);
    public static Half Cos(Half x) => (Half)MathF.Cos((float)x);
    public static Half Tan(Half x) => (Half)MathF.Tan((float)x);

    public static Half Asin(Half x) => (Half)MathF.Asin((float)x);
    public static Half Acos(Half x) => (Half)MathF.Acos((float)x);
    public static Half Atan(Half x) => (Half)MathF.Atan((float)x);
    public static Half Atan2(Half y, Half x) => (Half)MathF.Atan2((float)y, (float)x);

    public static Half Sinh(Half x) => (Half)MathF.Sinh((float)x);
    public static Half Cosh(Half x) => (Half)MathF.Cosh((float)x);
    public static Half Tanh(Half x) => (Half)MathF.Tanh((float)x);

    public static Half Asinh(Half x) => (Half)MathF.Asinh((float)x);
    public static Half Acosh(Half x) => (Half)MathF.Acosh((float)x);
    public static Half Atanh(Half x) => (Half)MathF.Atanh((float)x);

    public static (Half Sin, Half Cos) SinCos(Half x)
    {
        var (s, c) = MathF.SinCos((float)x);
        return ((Half)s, (Half)c);
    }

    public static Half SinPi(Half x) => (Half)MathF.Sin((float)x * MathF.PI);
    public static Half CosPi(Half x) => (Half)MathF.Cos((float)x * MathF.PI);
    public static Half TanPi(Half x) => (Half)MathF.Tan((float)x * MathF.PI);

    public static Half AsinPi(Half x) => (Half)(MathF.Asin((float)x) / MathF.PI);
    public static Half AcosPi(Half x) => (Half)(MathF.Acos((float)x) / MathF.PI);
    public static Half AtanPi(Half x) => (Half)(MathF.Atan((float)x) / MathF.PI);
    public static Half Atan2Pi(Half y, Half x) => (Half)(MathF.Atan2((float)y, (float)x) / MathF.PI);

    public static Half Hypot(Half x, Half y) => (Half)MathF.Sqrt((float)x * (float)x + (float)y * (float)y);

    public static Half RootN(Half x, int n)
    {
        if (n == 0) return NaN;
        if (n == 2) return Sqrt(x);
        if (n == 3) return Cbrt(x);
        float fx = (float)x;
        if (fx < 0.0f && (n & 1) == 0) return NaN;
        float absRoot = MathF.Pow(MathF.Abs(fx), 1.0f / n);
        return (Half)(fx < 0.0f ? -absRoot : absRoot);
    }

    public static Half ReciprocalEstimate(Half x) => (Half)(1.0f / (float)x);
    public static Half ReciprocalSqrtEstimate(Half x) => (Half)(1.0f / MathF.Sqrt((float)x));

    public static int ILogB(Half x) => MathF.ILogB((float)x);

    public static Half Lerp(Half value1, Half value2, Half amount)
    {
        float a = (float)value1;
        float b = (float)value2;
        float t = (float)amount;
        return (Half)(a + (b - a) * t);
    }

    public static Half DegreesToRadians(Half degrees) => (Half)((float)degrees * (MathF.PI / 180.0f));
    public static Half RadiansToDegrees(Half radians) => (Half)((float)radians * (180.0f / MathF.PI));

    public static Half CreateChecked<TOther>(TOther value) where TOther : struct
        => CreateSaturating(value);

    public static Half CreateSaturating<TOther>(TOther value) where TOther : struct
    {
        if (value is Half h) return h;
        if (value is float f) return (Half)f;
        if (value is double d) return (Half)d;
        if (value is decimal dec) return (Half)dec;
        if (value is byte b) return (Half)b;
        if (value is sbyte sb) return (Half)sb;
        if (value is short s) return (Half)s;
        if (value is ushort us) return (Half)us;
        if (value is int i) return (Half)i;
        if (value is uint ui) return (Half)ui;
        if (value is long l) return (Half)l;
        if (value is ulong ul) return (Half)ul;
        if (value is char c) return (Half)c;
        if (value is nint ni) return (Half)ni;
        if (value is nuint nui) return (Half)nui;
        throw new NotSupportedException($"Unsupported conversion from {typeof(TOther)} to Half.");
    }

    public static Half CreateTruncating<TOther>(TOther value) where TOther : struct
        => CreateSaturating(value);
}