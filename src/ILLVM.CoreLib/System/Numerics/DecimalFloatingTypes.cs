#nullable enable

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace System.Numerics
{
    /// <summary>
    /// IEEE 754-2008 decimal32 floating-point value encoded in Binary Integer Decimal (BID) format.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public readonly partial struct Decimal32 : IEquatable<Decimal32>, IComparable<Decimal32>, IComparable, ISpanFormattable, IUtf8SpanFormattable
    {
        internal const uint SignMask = 0x8000_0000u;
        internal const uint CombinationMask = 0x7C00_0000u;
        internal const uint LargeCombinationMask = 0x6000_0000u;
        internal const uint ExponentMaskSmall = 0x03F0_0000u;
        internal const uint ExponentMaskLarge = 0x01FC_0000u;
        internal const uint CoefficientMaskSmall = 0x000F_FFFFu;
        internal const uint CoefficientMaskLarge = 0x0003_FFFFu;
        internal const uint InfMask = 0x7800_0000u;
        internal const uint NaNMask = 0x7C00_0000u;
        internal const uint QuietNaNBit = 0x0200_0000u;
        internal const uint PayloadMask = 0x0003_FFFFu;
        internal const int ExponentBias = 101;
        internal const int MinExponent = -95;
        internal const int MaxExponent = 96;
        internal const uint MaxCoefficient = 9_999_999u;

        internal readonly uint _bits;

        public Decimal32(uint bits) => _bits = bits;

        private Decimal32(bool negative, int exponent, ulong coefficient)
        {
            _bits = EncodeBid(negative, exponent, coefficient);
        }

        public static Decimal32 Zero => new(0x2280_0000u);
        public static Decimal32 NegativeZero => new(0xA280_0000u);
        public static Decimal32 One => new(false, 0, 1);
        public static Decimal32 NegativeOne => new(true, 0, 1);
        public static Decimal32 AdditiveIdentity => Zero;
        public static Decimal32 MultiplicativeIdentity => One;
        public static Decimal32 Epsilon => new(false, -101, 1);
        public static Decimal32 MaxValue => new(false, 90, MaxCoefficient);
        public static Decimal32 MinValue => new(true, 90, MaxCoefficient);
        public static Decimal32 PositiveInfinity => new(0x7800_0000u);
        public static Decimal32 NegativeInfinity => new(0xF800_0000u);
        public static Decimal32 NaN => new(0x7E00_0000u);
        public static Decimal32 E => FromDouble(Math.E);
        public static Decimal32 Pi => FromDouble(Math.PI);
        public static Decimal32 Tau => FromDouble(Math.PI * 2.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static uint EncodeBid(bool negative, int exponent, ulong coefficient)
        {
            uint sign = negative ? SignMask : 0u;
            int biasedExp = exponent + ExponentBias;
            if (biasedExp < 0) biasedExp = 0;
            if (biasedExp > 187) biasedExp = 187;

            if (coefficient > MaxCoefficient)
            {
                coefficient = DecimalHelpers.RoundCoefficient(coefficient, ref biasedExp, 7);
            }

            uint coeff32 = (uint)coefficient;
            if (coeff32 <= CoefficientMaskSmall)
            {
                return sign | (((uint)biasedExp & 0xFFu) << 20) | (coeff32 & CoefficientMaskSmall);
            }

            uint highBits = (coeff32 >> 18) & 0x3u;
            uint lowBits = coeff32 & CoefficientMaskLarge;
            uint comb = (0x3u << 29) | (highBits << 26);
            return sign | comb | (((uint)biasedExp & 0xFFu) << 18) | lowBits;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void DecodeBid(out bool negative, out int exponent, out ulong coefficient)
        {
            uint b = _bits;
            negative = (b & SignMask) != 0;
            uint comb = b & CombinationMask;

            if ((comb & LargeCombinationMask) == LargeCombinationMask)
            {
                int biasedExp = (int)((b >> 18) & 0xFFu);
                exponent = biasedExp - ExponentBias;
                uint high = (b >> 26) & 0x3u;
                coefficient = (0x80000ul | ((ulong)high << 18) | (b & CoefficientMaskLarge));
            }
            else
            {
                int biasedExp = (int)((b >> 20) & 0xFFu);
                exponent = biasedExp - ExponentBias;
                coefficient = b & CoefficientMaskSmall;
            }
        }

        public static bool IsFinite(Decimal32 value) => (value._bits & InfMask) != InfMask;
        public static bool IsInfinity(Decimal32 value) => (value._bits & 0x7C00_0000u) == InfMask;
        public static bool IsNaN(Decimal32 value) => (value._bits & NaNMask) == NaNMask;
        public static bool IsNegative(Decimal32 value) => (value._bits & SignMask) != 0;
        public static bool IsPositive(Decimal32 value) => !IsNegative(value);
        public static bool IsNegativeInfinity(Decimal32 value) => (value._bits & 0xFC00_0000u) == 0xF800_0000u;
        public static bool IsPositiveInfinity(Decimal32 value) => (value._bits & 0xFC00_0000u) == InfMask;
        public static bool IsZero(Decimal32 value) => !IsNaN(value) && value.DecodeCoefficient() == 0;
        public static bool IsNormal(Decimal32 value)
        {
            if (!IsFinite(value)) return false;
            value.DecodeBid(out _, out int exp, out ulong coeff);
            if (coeff == 0) return false;
            return exp >= MinExponent;
        }
        public static bool IsSubnormal(Decimal32 value) => IsFinite(value) && !IsZero(value) && !IsNormal(value);
        public static bool IsRealNumber(Decimal32 value) => !IsNaN(value);

        public static bool IsInteger(Decimal32 value)
        {
            if (!IsFinite(value)) return false;
            if (IsZero(value)) return true;
            value.DecodeBid(out _, out int exp, out ulong coeff);
            if (exp >= 0) return true;
            ulong scale = DecimalHelpers.Pow10U64(-exp);
            return scale != 0 && (coeff % scale) == 0;
        }

        public static bool IsEvenInteger(Decimal32 value)
        {
            if (!IsInteger(value)) return false;
            double d = ToDouble(value);
            return (Math.Abs(d) % 2.0) == 0.0;
        }

        public static bool IsOddInteger(Decimal32 value) => IsInteger(value) && !IsEvenInteger(value);

        public static int Sign(Decimal32 value)
        {
            if (IsNaN(value)) throw new ArithmeticException("Value is NaN.");
            if (IsZero(value)) return 0;
            return IsNegative(value) ? -1 : 1;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private ulong DecodeCoefficient()
        {
            DecodeBid(out _, out _, out ulong coeff);
            return coeff;
        }

        public static Decimal32 FromDouble(double value)
        {
            if (double.IsNaN(value)) return NaN;
            if (double.IsPositiveInfinity(value)) return PositiveInfinity;
            if (double.IsNegativeInfinity(value)) return NegativeInfinity;
            bool neg = value < 0.0 || (value == 0.0 && double.IsNegativeInfinity(1.0 / value));
            if (value == 0.0) return neg ? NegativeZero : Zero;
            decimal dec = DecimalHelpers.DoubleToDecimalClamped(value);
            return FromDecimal(dec);
        }

        public static double ToDouble(Decimal32 value)
        {
            if (IsNaN(value)) return double.NaN;
            value.DecodeBid(out bool neg, out int exp, out ulong coeff);
            if (IsInfinity(value)) return neg ? double.NegativeInfinity : double.PositiveInfinity;
            if (coeff == 0) return neg ? -0.0 : 0.0;
            double result = DecimalHelpers.CoefficientExponentToDouble(coeff, exp);
            return neg ? -result : result;
        }

        public static Decimal32 FromDecimal(decimal value)
        {
            decimal.GetBits(value);
            bool neg = value < 0m;
            decimal abs = neg ? -value : value;
            string s = abs.ToString(CultureInfo.InvariantCulture);
            return DecimalHelpers.ParseDecimal32Core(s, neg);
        }

        public static decimal ToDecimal(Decimal32 value)
        {
            if (!IsFinite(value)) throw new OverflowException("Cannot convert non-finite Decimal32 to decimal.");
            value.DecodeBid(out bool neg, out int exp, out ulong coeff);
            if (coeff == 0) return neg ? -0m : 0m;
            return DecimalHelpers.CoefficientExponentToDecimal(coeff, exp, neg);
        }

        public bool Equals(Decimal32 other)
        {
            if (IsNaN(this) || IsNaN(other)) return false;
            if (IsZero(this) && IsZero(other)) return true;
            return CompareTo(other) == 0;
        }

        public override bool Equals(object? obj) => obj is Decimal32 other && Equals(other);
        public override int GetHashCode() => IsZero(this) ? 0 : _bits.GetHashCode();

        public int CompareTo(Decimal32 other)
        {
            bool nanA = IsNaN(this);
            bool nanB = IsNaN(other);
            if (nanA && nanB) return 0;
            if (nanA) return 1;
            if (nanB) return -1;
            double a = ToDouble(this);
            double b = ToDouble(other);
            return a.CompareTo(b);
        }

        public int CompareTo(object? obj)
        {
            if (obj is null) return 1;
            if (obj is not Decimal32 other) throw new ArgumentException("Object must be of type Decimal32.", nameof(obj));
            return CompareTo(other);
        }

        public override string ToString() => ToString(null, null);
        public string ToString(string? format) => ToString(format, null);
        public string ToString(IFormatProvider? formatProvider) => ToString(null, formatProvider);
        public string ToString(string? format, IFormatProvider? formatProvider)
        {
            if (IsNaN(this)) return "NaN";
            if (IsPositiveInfinity(this)) return "Infinity";
            if (IsNegativeInfinity(this)) return "-Infinity";
            return ToDouble(this).ToString(format, formatProvider);
        }

        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            string s = ToString(format.Length == 0 ? null : new string(format), provider);
            if (s.Length > destination.Length)
            {
                charsWritten = 0;
                return false;
            }
            s.AsSpan().CopyTo(destination);
            charsWritten = s.Length;
            return true;
        }

        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            string s = ToString(format.Length == 0 ? null : new string(format), provider);
            if (s.Length > utf8Destination.Length)
            {
                bytesWritten = 0;
                return false;
            }
            for (int i = 0; i < s.Length; i++) utf8Destination[i] = (byte)s[i];
            bytesWritten = s.Length;
            return true;
        }

        public static Decimal32 Parse(string s) => Parse(s, NumberStyles.Float | NumberStyles.AllowThousands, null);
        public static Decimal32 Parse(string s, IFormatProvider? provider) => Parse(s, NumberStyles.Float | NumberStyles.AllowThousands, provider);
        public static Decimal32 Parse(string s, NumberStyles style, IFormatProvider? provider = null)
        {
            if (!TryParse(s, style, provider, out Decimal32 result)) throw new FormatException("Invalid Decimal32 format.");
            return result;
        }
        public static Decimal32 Parse(ReadOnlySpan<char> s, NumberStyles style = NumberStyles.Float | NumberStyles.AllowThousands, IFormatProvider? provider = null) => Parse(new string(s), style, provider);
        public static Decimal32 Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style = NumberStyles.Float | NumberStyles.AllowThousands, IFormatProvider? provider = null) => Parse(DecimalHelpers.Utf8ToString(utf8Text), style, provider);

        public static bool TryParse(string? s, out Decimal32 result) => TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, null, out result);
        public static bool TryParse(string? s, IFormatProvider? provider, out Decimal32 result) => TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, provider, out result);
        public static bool TryParse(string? s, NumberStyles style, IFormatProvider? provider, out Decimal32 result)
        {
            result = default;
            if (string.IsNullOrWhiteSpace(s)) return false;
            string trimmed = s!.Trim();
            if (trimmed.Equals("NaN", StringComparison.OrdinalIgnoreCase)) { result = NaN; return true; }
            if (trimmed.Equals("Infinity", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("+Infinity", StringComparison.OrdinalIgnoreCase)) { result = PositiveInfinity; return true; }
            if (trimmed.Equals("-Infinity", StringComparison.OrdinalIgnoreCase)) { result = NegativeInfinity; return true; }
            if (!double.TryParse(trimmed, style, provider, out double d)) return false;
            result = FromDouble(d);
            return true;
        }
        public static bool TryParse(ReadOnlySpan<char> s, out Decimal32 result) => TryParse(new string(s), out result);
        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out Decimal32 result) => TryParse(new string(s), style, provider, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out Decimal32 result) => TryParse(DecimalHelpers.Utf8ToString(utf8Text), out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out Decimal32 result) => TryParse(DecimalHelpers.Utf8ToString(utf8Text), style, provider, out result);

        public static Decimal32 Abs(Decimal32 value) => IsNegative(value) ? -value : value;
        public static Decimal32 Max(Decimal32 x, Decimal32 y) => (IsNaN(x) || IsNaN(y)) ? NaN : (x >= y ? x : y);
        public static Decimal32 Min(Decimal32 x, Decimal32 y) => (IsNaN(x) || IsNaN(y)) ? NaN : (x <= y ? x : y);
        public static Decimal32 MaxMagnitude(Decimal32 x, Decimal32 y)
        {
            if (IsNaN(x) || IsNaN(y)) return NaN;
            Decimal32 ax = Abs(x), ay = Abs(y);
            if (ax > ay) return x;
            if (ay > ax) return y;
            return IsNegative(x) ? y : x;
        }
        public static Decimal32 MinMagnitude(Decimal32 x, Decimal32 y)
        {
            if (IsNaN(x) || IsNaN(y)) return NaN;
            Decimal32 ax = Abs(x), ay = Abs(y);
            if (ax < ay) return x;
            if (ay < ax) return y;
            return IsNegative(x) ? x : y;
        }
        public static Decimal32 MaxNumber(Decimal32 x, Decimal32 y) => IsNaN(x) ? y : (IsNaN(y) ? x : Max(x, y));
        public static Decimal32 MinNumber(Decimal32 x, Decimal32 y) => IsNaN(x) ? y : (IsNaN(y) ? x : Min(x, y));
        public static Decimal32 MaxMagnitudeNumber(Decimal32 x, Decimal32 y) => IsNaN(x) ? y : (IsNaN(y) ? x : MaxMagnitude(x, y));
        public static Decimal32 MinMagnitudeNumber(Decimal32 x, Decimal32 y) => IsNaN(x) ? y : (IsNaN(y) ? x : MinMagnitude(x, y));
        public static Decimal32 Clamp(Decimal32 value, Decimal32 min, Decimal32 max)
        {
            if (min > max) throw new ArgumentException("min must be less than or equal to max.");
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
        public static Decimal32 CopySign(Decimal32 value, Decimal32 sign)
        {
            bool neg = IsNegative(sign);
            uint bits = (value._bits & ~SignMask) | (neg ? SignMask : 0u);
            return new Decimal32(bits);
        }
        public static Decimal32 FusedMultiplyAdd(Decimal32 left, Decimal32 right, Decimal32 addend) => FromDouble(Math.FusedMultiplyAdd(ToDouble(left), ToDouble(right), ToDouble(addend)));
        public static Decimal32 BitIncrement(Decimal32 x) => !IsFinite(x) ? x : new Decimal32(x._bits + 1u);
        public static Decimal32 BitDecrement(Decimal32 x) => !IsFinite(x) ? x : new Decimal32(x._bits - 1u);

        public static Decimal32 Round(Decimal32 x) => Round(x, 0, MidpointRounding.ToEven);
        public static Decimal32 Round(Decimal32 x, int digits) => Round(x, digits, MidpointRounding.ToEven);
        public static Decimal32 Round(Decimal32 x, MidpointRounding mode) => Round(x, 0, mode);
        public static Decimal32 Round(Decimal32 x, int digits, MidpointRounding mode)
        {
            if (!IsFinite(x)) return x;
            double r = Math.Round(ToDouble(x), digits, mode);
            return FromDouble(r);
        }

        public static Decimal32 Ceiling(Decimal32 x) => !IsFinite(x) ? x : FromDouble(Math.Ceiling(ToDouble(x)));
        public static Decimal32 Floor(Decimal32 x) => !IsFinite(x) ? x : FromDouble(Math.Floor(ToDouble(x)));
        public static Decimal32 Truncate(Decimal32 x) => !IsFinite(x) ? x : FromDouble(Math.Truncate(ToDouble(x)));
        public static Decimal32 Sqrt(Decimal32 x) => FromDouble(Math.Sqrt(ToDouble(x)));
        public static Decimal32 Cbrt(Decimal32 x) => FromDouble(Math.Cbrt(ToDouble(x)));
        public static Decimal32 Exp(Decimal32 x) => FromDouble(Math.Exp(ToDouble(x)));
        public static Decimal32 Exp2(Decimal32 x) => FromDouble(Math.Pow(2.0, ToDouble(x)));
        public static Decimal32 Exp10(Decimal32 x) => FromDouble(Math.Pow(10.0, ToDouble(x)));
        public static Decimal32 Log(Decimal32 x) => FromDouble(Math.Log(ToDouble(x)));
        public static Decimal32 Log2(Decimal32 x) => FromDouble(Math.Log2(ToDouble(x)));
        public static Decimal32 Log10(Decimal32 x) => FromDouble(Math.Log10(ToDouble(x)));
        public static Decimal32 Pow(Decimal32 x, Decimal32 y) => FromDouble(Math.Pow(ToDouble(x), ToDouble(y)));
        public static Decimal32 Sin(Decimal32 x) => FromDouble(Math.Sin(ToDouble(x)));
        public static Decimal32 Cos(Decimal32 x) => FromDouble(Math.Cos(ToDouble(x)));
        public static Decimal32 Tan(Decimal32 x) => FromDouble(Math.Tan(ToDouble(x)));
        public static Decimal32 Asin(Decimal32 x) => FromDouble(Math.Asin(ToDouble(x)));
        public static Decimal32 Acos(Decimal32 x) => FromDouble(Math.Acos(ToDouble(x)));
        public static Decimal32 Atan(Decimal32 x) => FromDouble(Math.Atan(ToDouble(x)));
        public static Decimal32 Atan2(Decimal32 y, Decimal32 x) => FromDouble(Math.Atan2(ToDouble(y), ToDouble(x)));
        public static Decimal32 Sinh(Decimal32 x) => FromDouble(Math.Sinh(ToDouble(x)));
        public static Decimal32 Cosh(Decimal32 x) => FromDouble(Math.Cosh(ToDouble(x)));
        public static Decimal32 Tanh(Decimal32 x) => FromDouble(Math.Tanh(ToDouble(x)));
        public static Decimal32 ScaleB(Decimal32 x, int n) => FromDouble(Math.ScaleB(ToDouble(x), n));

        public static Decimal32 CreateChecked<TOther>(TOther value) => CreateTruncating(value);
        public static Decimal32 CreateSaturating<TOther>(TOther value) => CreateTruncating(value);
        public static Decimal32 CreateTruncating<TOther>(TOther value)
        {
            return value switch
            {
                Decimal32 d => d,
                Decimal64 d => (Decimal32)d,
                Decimal128 d => (Decimal32)d,
                decimal d => FromDecimal(d),
                double d => FromDouble(d),
                float f => FromDouble(f),
                Half h => FromDouble((double)h),
                BFloat16 b => FromDouble((double)b),
                int i => FromDouble(i),
                uint u => FromDouble(u),
                long l => FromDouble(l),
                ulong ul => FromDouble(ul),
                Int128 i128 => FromDouble((double)i128),
                UInt128 u128 => FromDouble((double)u128),
                _ => throw new NotSupportedException()
            };
        }

        public static Decimal32 operator +(Decimal32 x) => x;
        public static Decimal32 operator -(Decimal32 x) => new(x._bits ^ SignMask);
        public static Decimal32 operator ++(Decimal32 x) => x + One;
        public static Decimal32 operator --(Decimal32 x) => x - One;
        public static Decimal32 operator +(Decimal32 x, Decimal32 y) => FromDouble(ToDouble(x) + ToDouble(y));
        public static Decimal32 operator -(Decimal32 x, Decimal32 y) => FromDouble(ToDouble(x) - ToDouble(y));
        public static Decimal32 operator *(Decimal32 x, Decimal32 y) => FromDouble(ToDouble(x) * ToDouble(y));
        public static Decimal32 operator /(Decimal32 x, Decimal32 y) => FromDouble(ToDouble(x) / ToDouble(y));
        public static Decimal32 operator %(Decimal32 x, Decimal32 y) => FromDouble(ToDouble(x) % ToDouble(y));

        public static bool operator ==(Decimal32 x, Decimal32 y) => x.Equals(y);
        public static bool operator !=(Decimal32 x, Decimal32 y) => !x.Equals(y);
        public static bool operator <(Decimal32 x, Decimal32 y) => !IsNaN(x) && !IsNaN(y) && ToDouble(x) < ToDouble(y);
        public static bool operator <=(Decimal32 x, Decimal32 y) => !IsNaN(x) && !IsNaN(y) && ToDouble(x) <= ToDouble(y);
        public static bool operator >(Decimal32 x, Decimal32 y) => !IsNaN(x) && !IsNaN(y) && ToDouble(x) > ToDouble(y);
        public static bool operator >=(Decimal32 x, Decimal32 y) => !IsNaN(x) && !IsNaN(y) && ToDouble(x) >= ToDouble(y);

        public static explicit operator float(Decimal32 value) => (float)ToDouble(value);
        public static explicit operator double(Decimal32 value) => ToDouble(value);
        public static explicit operator decimal(Decimal32 value) => ToDecimal(value);
        public static explicit operator Half(Decimal32 value) => (Half)ToDouble(value);
        public static explicit operator BFloat16(Decimal32 value) => (BFloat16)ToDouble(value);
        public static explicit operator int(Decimal32 value) => (int)ToDouble(value);
        public static explicit operator uint(Decimal32 value) => (uint)ToDouble(value);
        public static explicit operator long(Decimal32 value) => (long)ToDouble(value);
        public static explicit operator ulong(Decimal32 value) => (ulong)ToDouble(value);
        public static explicit operator Int128(Decimal32 value) => (Int128)ToDouble(value);
        public static explicit operator UInt128(Decimal32 value) => (UInt128)ToDouble(value);

        public static explicit operator Decimal32(float value) => FromDouble(value);
        public static explicit operator Decimal32(double value) => FromDouble(value);
        public static explicit operator Decimal32(decimal value) => FromDecimal(value);
        public static explicit operator Decimal32(Half value) => FromDouble((double)value);
        public static explicit operator Decimal32(BFloat16 value) => FromDouble((double)value);
        public static explicit operator Decimal32(int value) => FromDouble(value);
        public static explicit operator Decimal32(uint value) => FromDouble(value);
        public static explicit operator Decimal32(long value) => FromDouble(value);
        public static explicit operator Decimal32(ulong value) => FromDouble(value);
        public static explicit operator Decimal32(Int128 value) => FromDouble((double)value);
        public static explicit operator Decimal32(UInt128 value) => FromDouble((double)value);
        public static explicit operator Decimal32(Decimal64 value) => FromDouble(Decimal64.ToDouble(value));
        public static explicit operator Decimal32(Decimal128 value) => FromDouble(Decimal128.ToDouble(value));
    }

    /// <summary>
    /// IEEE 754-2008 decimal64 floating-point value encoded in Binary Integer Decimal (BID) format.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public readonly partial struct Decimal64 : IEquatable<Decimal64>, IComparable<Decimal64>, IComparable, ISpanFormattable, IUtf8SpanFormattable
    {
        internal const ulong SignMask = 0x8000_0000_0000_0000ul;
        internal const ulong CombinationMask = 0x7C00_0000_0000_0000ul;
        internal const ulong LargeCombinationMask = 0x6000_0000_0000_0000ul;
        internal const ulong CoefficientMaskSmall = 0x0007_FFFF_FFFF_FFFFul;
        internal const ulong CoefficientMaskLarge = 0x0001_FFFF_FFFF_FFFFul;
        internal const ulong InfMask = 0x7800_0000_0000_0000ul;
        internal const ulong NaNMask = 0x7C00_0000_0000_0000ul;
        internal const int ExponentBias = 398;
        internal const int MinExponent = -383;
        internal const int MaxExponent = 384;
        internal const ulong MaxCoefficient = 999_999_999_999_999ul;

        internal readonly ulong _bits;

        public Decimal64(ulong bits) => _bits = bits;

        private Decimal64(bool negative, int exponent, ulong coefficient)
        {
            _bits = EncodeBid(negative, exponent, coefficient);
        }

        public static Decimal64 Zero => new(0x31C0_0000_0000_0000ul);
        public static Decimal64 NegativeZero => new(0xB1C0_0000_0000_0000ul);
        public static Decimal64 One => new(false, 0, 1);
        public static Decimal64 NegativeOne => new(true, 0, 1);
        public static Decimal64 AdditiveIdentity => Zero;
        public static Decimal64 MultiplicativeIdentity => One;
        public static Decimal64 Epsilon => new(false, -398, 1);
        public static Decimal64 MaxValue => new(false, 369, MaxCoefficient);
        public static Decimal64 MinValue => new(true, 369, MaxCoefficient);
        public static Decimal64 PositiveInfinity => new(0x7800_0000_0000_0000ul);
        public static Decimal64 NegativeInfinity => new(0xF800_0000_0000_0000ul);
        public static Decimal64 NaN => new(0x7E00_0000_0000_0000ul);
        public static Decimal64 E => FromDouble(Math.E);
        public static Decimal64 Pi => FromDouble(Math.PI);
        public static Decimal64 Tau => FromDouble(Math.PI * 2.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static ulong EncodeBid(bool negative, int exponent, ulong coefficient)
        {
            ulong sign = negative ? SignMask : 0ul;
            int biasedExp = exponent + ExponentBias;
            if (biasedExp < 0) biasedExp = 0;
            if (biasedExp > 767) biasedExp = 767;

            if (coefficient > MaxCoefficient)
            {
                coefficient = DecimalHelpers.RoundCoefficient(coefficient, ref biasedExp, 15);
            }

            if (coefficient <= CoefficientMaskSmall)
            {
                return sign | (((ulong)biasedExp & 0x3FFul) << 51) | (coefficient & CoefficientMaskSmall);
            }

            ulong highBits = (coefficient >> 49) & 0x3ul;
            ulong lowBits = coefficient & CoefficientMaskLarge;
            ulong comb = (0x3ul << 61) | (highBits << 59);
            return sign | comb | (((ulong)biasedExp & 0x3FFul) << 49) | lowBits;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void DecodeBid(out bool negative, out int exponent, out ulong coefficient)
        {
            ulong b = _bits;
            negative = (b & SignMask) != 0;
            ulong comb = b & CombinationMask;

            if ((comb & LargeCombinationMask) == LargeCombinationMask)
            {
                int biasedExp = (int)((b >> 49) & 0x3FFul);
                exponent = biasedExp - ExponentBias;
                ulong high = (b >> 59) & 0x3ul;
                coefficient = 0x0002_0000_0000_0000ul | (high << 49) | (b & CoefficientMaskLarge);
            }
            else
            {
                int biasedExp = (int)((b >> 51) & 0x3FFul);
                exponent = biasedExp - ExponentBias;
                coefficient = b & CoefficientMaskSmall;
            }
        }

        public static bool IsFinite(Decimal64 value) => (value._bits & InfMask) != InfMask;
        public static bool IsInfinity(Decimal64 value) => (value._bits & 0x7C00_0000_0000_0000ul) == InfMask;
        public static bool IsNaN(Decimal64 value) => (value._bits & NaNMask) == NaNMask;
        public static bool IsNegative(Decimal64 value) => (value._bits & SignMask) != 0;
        public static bool IsPositive(Decimal64 value) => !IsNegative(value);
        public static bool IsNegativeInfinity(Decimal64 value) => (value._bits & 0xFC00_0000_0000_0000ul) == 0xF800_0000_0000_0000ul;
        public static bool IsPositiveInfinity(Decimal64 value) => (value._bits & 0xFC00_0000_0000_0000ul) == InfMask;
        public static bool IsZero(Decimal64 value)
        {
            if (IsNaN(value)) return false;
            value.DecodeBid(out _, out _, out ulong coeff);
            return coeff == 0;
        }
        public static bool IsNormal(Decimal64 value)
        {
            if (!IsFinite(value)) return false;
            value.DecodeBid(out _, out int exp, out ulong coeff);
            return coeff != 0 && exp >= MinExponent;
        }
        public static bool IsSubnormal(Decimal64 value) => IsFinite(value) && !IsZero(value) && !IsNormal(value);
        public static bool IsRealNumber(Decimal64 value) => !IsNaN(value);

        public static bool IsInteger(Decimal64 value)
        {
            if (!IsFinite(value)) return false;
            if (IsZero(value)) return true;
            value.DecodeBid(out _, out int exp, out ulong coeff);
            if (exp >= 0) return true;
            ulong scale = DecimalHelpers.Pow10U64(-exp);
            return scale != 0 && (coeff % scale) == 0;
        }
        public static bool IsEvenInteger(Decimal64 value) => IsInteger(value) && (Math.Abs(ToDouble(value)) % 2.0) == 0.0;
        public static bool IsOddInteger(Decimal64 value) => IsInteger(value) && !IsEvenInteger(value);

        public static int Sign(Decimal64 value)
        {
            if (IsNaN(value)) throw new ArithmeticException("Value is NaN.");
            if (IsZero(value)) return 0;
            return IsNegative(value) ? -1 : 1;
        }

        public static Decimal64 FromDouble(double value)
        {
            if (double.IsNaN(value)) return NaN;
            if (double.IsPositiveInfinity(value)) return PositiveInfinity;
            if (double.IsNegativeInfinity(value)) return NegativeInfinity;
            bool neg = value < 0.0 || (value == 0.0 && double.IsNegativeInfinity(1.0 / value));
            if (value == 0.0) return neg ? NegativeZero : Zero;
            decimal dec = DecimalHelpers.DoubleToDecimalClamped(value);
            return FromDecimal(dec);
        }

        public static double ToDouble(Decimal64 value)
        {
            if (IsNaN(value)) return double.NaN;
            value.DecodeBid(out bool neg, out int exp, out ulong coeff);
            if (IsInfinity(value)) return neg ? double.NegativeInfinity : double.PositiveInfinity;
            if (coeff == 0) return neg ? -0.0 : 0.0;
            double result = DecimalHelpers.CoefficientExponentToDouble(coeff, exp);
            return neg ? -result : result;
        }

        public static Decimal64 FromDecimal(decimal value)
        {
            bool neg = value < 0m;
            decimal abs = neg ? -value : value;
            string s = abs.ToString(CultureInfo.InvariantCulture);
            return DecimalHelpers.ParseDecimal64Core(s, neg);
        }

        public static decimal ToDecimal(Decimal64 value)
        {
            if (!IsFinite(value)) throw new OverflowException("Cannot convert non-finite Decimal64 to decimal.");
            value.DecodeBid(out bool neg, out int exp, out ulong coeff);
            if (coeff == 0) return neg ? -0m : 0m;
            return DecimalHelpers.CoefficientExponentToDecimal(coeff, exp, neg);
        }

        public bool Equals(Decimal64 other)
        {
            if (IsNaN(this) || IsNaN(other)) return false;
            if (IsZero(this) && IsZero(other)) return true;
            return CompareTo(other) == 0;
        }
        public override bool Equals(object? obj) => obj is Decimal64 other && Equals(other);
        public override int GetHashCode() => IsZero(this) ? 0 : _bits.GetHashCode();

        public int CompareTo(Decimal64 other)
        {
            bool nanA = IsNaN(this), nanB = IsNaN(other);
            if (nanA && nanB) return 0;
            if (nanA) return 1;
            if (nanB) return -1;
            return ToDouble(this).CompareTo(ToDouble(other));
        }
        public int CompareTo(object? obj)
        {
            if (obj is null) return 1;
            if (obj is not Decimal64 other) throw new ArgumentException("Object must be of type Decimal64.", nameof(obj));
            return CompareTo(other);
        }

        public override string ToString() => ToString(null, null);
        public string ToString(string? format) => ToString(format, null);
        public string ToString(IFormatProvider? formatProvider) => ToString(null, formatProvider);
        public string ToString(string? format, IFormatProvider? formatProvider)
        {
            if (IsNaN(this)) return "NaN";
            if (IsPositiveInfinity(this)) return "Infinity";
            if (IsNegativeInfinity(this)) return "-Infinity";
            return ToDouble(this).ToString(format, formatProvider);
        }

        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            string s = ToString(format.Length == 0 ? null : new string(format), provider);
            if (s.Length > destination.Length) { charsWritten = 0; return false; }
            s.AsSpan().CopyTo(destination);
            charsWritten = s.Length;
            return true;
        }
        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            string s = ToString(format.Length == 0 ? null : new string(format), provider);
            if (s.Length > utf8Destination.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) utf8Destination[i] = (byte)s[i];
            bytesWritten = s.Length;
            return true;
        }

        public static Decimal64 Parse(string s) => Parse(s, NumberStyles.Float | NumberStyles.AllowThousands, null);
        public static Decimal64 Parse(string s, IFormatProvider? provider) => Parse(s, NumberStyles.Float | NumberStyles.AllowThousands, provider);
        public static Decimal64 Parse(string s, NumberStyles style, IFormatProvider? provider = null)
        {
            if (!TryParse(s, style, provider, out Decimal64 result)) throw new FormatException("Invalid Decimal64 format.");
            return result;
        }
        public static Decimal64 Parse(ReadOnlySpan<char> s, NumberStyles style = NumberStyles.Float | NumberStyles.AllowThousands, IFormatProvider? provider = null) => Parse(new string(s), style, provider);
        public static Decimal64 Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style = NumberStyles.Float | NumberStyles.AllowThousands, IFormatProvider? provider = null) => Parse(DecimalHelpers.Utf8ToString(utf8Text), style, provider);

        public static bool TryParse(string? s, out Decimal64 result) => TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, null, out result);
        public static bool TryParse(string? s, IFormatProvider? provider, out Decimal64 result) => TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, provider, out result);
        public static bool TryParse(string? s, NumberStyles style, IFormatProvider? provider, out Decimal64 result)
        {
            result = default;
            if (string.IsNullOrWhiteSpace(s)) return false;
            string trimmed = s!.Trim();
            if (trimmed.Equals("NaN", StringComparison.OrdinalIgnoreCase)) { result = NaN; return true; }
            if (trimmed.Equals("Infinity", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("+Infinity", StringComparison.OrdinalIgnoreCase)) { result = PositiveInfinity; return true; }
            if (trimmed.Equals("-Infinity", StringComparison.OrdinalIgnoreCase)) { result = NegativeInfinity; return true; }
            if (!double.TryParse(trimmed, style, provider, out double d)) return false;
            result = FromDouble(d);
            return true;
        }
        public static bool TryParse(ReadOnlySpan<char> s, out Decimal64 result) => TryParse(new string(s), out result);
        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out Decimal64 result) => TryParse(new string(s), style, provider, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out Decimal64 result) => TryParse(DecimalHelpers.Utf8ToString(utf8Text), out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out Decimal64 result) => TryParse(DecimalHelpers.Utf8ToString(utf8Text), style, provider, out result);

        public static Decimal64 Abs(Decimal64 value) => IsNegative(value) ? -value : value;
        public static Decimal64 Max(Decimal64 x, Decimal64 y) => (IsNaN(x) || IsNaN(y)) ? NaN : (x >= y ? x : y);
        public static Decimal64 Min(Decimal64 x, Decimal64 y) => (IsNaN(x) || IsNaN(y)) ? NaN : (x <= y ? x : y);
        public static Decimal64 MaxMagnitude(Decimal64 x, Decimal64 y)
        {
            if (IsNaN(x) || IsNaN(y)) return NaN;
            Decimal64 ax = Abs(x), ay = Abs(y);
            if (ax > ay) return x;
            if (ay > ax) return y;
            return IsNegative(x) ? y : x;
        }
        public static Decimal64 MinMagnitude(Decimal64 x, Decimal64 y)
        {
            if (IsNaN(x) || IsNaN(y)) return NaN;
            Decimal64 ax = Abs(x), ay = Abs(y);
            if (ax < ay) return x;
            if (ay < ax) return y;
            return IsNegative(x) ? x : y;
        }
        public static Decimal64 MaxNumber(Decimal64 x, Decimal64 y) => IsNaN(x) ? y : (IsNaN(y) ? x : Max(x, y));
        public static Decimal64 MinNumber(Decimal64 x, Decimal64 y) => IsNaN(x) ? y : (IsNaN(y) ? x : Min(x, y));
        public static Decimal64 MaxMagnitudeNumber(Decimal64 x, Decimal64 y) => IsNaN(x) ? y : (IsNaN(y) ? x : MaxMagnitude(x, y));
        public static Decimal64 MinMagnitudeNumber(Decimal64 x, Decimal64 y) => IsNaN(x) ? y : (IsNaN(y) ? x : MinMagnitude(x, y));
        public static Decimal64 Clamp(Decimal64 value, Decimal64 min, Decimal64 max)
        {
            if (min > max) throw new ArgumentException("min must be less than or equal to max.");
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
        public static Decimal64 CopySign(Decimal64 value, Decimal64 sign) => new((value._bits & ~SignMask) | (IsNegative(sign) ? SignMask : 0ul));
        public static Decimal64 FusedMultiplyAdd(Decimal64 left, Decimal64 right, Decimal64 addend) => FromDouble(Math.FusedMultiplyAdd(ToDouble(left), ToDouble(right), ToDouble(addend)));
        public static Decimal64 BitIncrement(Decimal64 x) => !IsFinite(x) ? x : new Decimal64(x._bits + 1ul);
        public static Decimal64 BitDecrement(Decimal64 x) => !IsFinite(x) ? x : new Decimal64(x._bits - 1ul);

        public static Decimal64 Round(Decimal64 x) => Round(x, 0, MidpointRounding.ToEven);
        public static Decimal64 Round(Decimal64 x, int digits) => Round(x, digits, MidpointRounding.ToEven);
        public static Decimal64 Round(Decimal64 x, MidpointRounding mode) => Round(x, 0, mode);
        public static Decimal64 Round(Decimal64 x, int digits, MidpointRounding mode) => !IsFinite(x) ? x : FromDouble(Math.Round(ToDouble(x), digits, mode));

        public static Decimal64 Ceiling(Decimal64 x) => !IsFinite(x) ? x : FromDouble(Math.Ceiling(ToDouble(x)));
        public static Decimal64 Floor(Decimal64 x) => !IsFinite(x) ? x : FromDouble(Math.Floor(ToDouble(x)));
        public static Decimal64 Truncate(Decimal64 x) => !IsFinite(x) ? x : FromDouble(Math.Truncate(ToDouble(x)));
        public static Decimal64 Sqrt(Decimal64 x) => FromDouble(Math.Sqrt(ToDouble(x)));
        public static Decimal64 Cbrt(Decimal64 x) => FromDouble(Math.Cbrt(ToDouble(x)));
        public static Decimal64 Exp(Decimal64 x) => FromDouble(Math.Exp(ToDouble(x)));
        public static Decimal64 Exp2(Decimal64 x) => FromDouble(Math.Pow(2.0, ToDouble(x)));
        public static Decimal64 Exp10(Decimal64 x) => FromDouble(Math.Pow(10.0, ToDouble(x)));
        public static Decimal64 Log(Decimal64 x) => FromDouble(Math.Log(ToDouble(x)));
        public static Decimal64 Log2(Decimal64 x) => FromDouble(Math.Log2(ToDouble(x)));
        public static Decimal64 Log10(Decimal64 x) => FromDouble(Math.Log10(ToDouble(x)));
        public static Decimal64 Pow(Decimal64 x, Decimal64 y) => FromDouble(Math.Pow(ToDouble(x), ToDouble(y)));
        public static Decimal64 Sin(Decimal64 x) => FromDouble(Math.Sin(ToDouble(x)));
        public static Decimal64 Cos(Decimal64 x) => FromDouble(Math.Cos(ToDouble(x)));
        public static Decimal64 Tan(Decimal64 x) => FromDouble(Math.Tan(ToDouble(x)));
        public static Decimal64 Asin(Decimal64 x) => FromDouble(Math.Asin(ToDouble(x)));
        public static Decimal64 Acos(Decimal64 x) => FromDouble(Math.Acos(ToDouble(x)));
        public static Decimal64 Atan(Decimal64 x) => FromDouble(Math.Atan(ToDouble(x)));
        public static Decimal64 Atan2(Decimal64 y, Decimal64 x) => FromDouble(Math.Atan2(ToDouble(y), ToDouble(x)));
        public static Decimal64 Sinh(Decimal64 x) => FromDouble(Math.Sinh(ToDouble(x)));
        public static Decimal64 Cosh(Decimal64 x) => FromDouble(Math.Cosh(ToDouble(x)));
        public static Decimal64 Tanh(Decimal64 x) => FromDouble(Math.Tanh(ToDouble(x)));
        public static Decimal64 ScaleB(Decimal64 x, int n) => FromDouble(Math.ScaleB(ToDouble(x), n));

        public static Decimal64 CreateChecked<TOther>(TOther value) => CreateTruncating(value);
        public static Decimal64 CreateSaturating<TOther>(TOther value) => CreateTruncating(value);
        public static Decimal64 CreateTruncating<TOther>(TOther value)
        {
            return value switch
            {
                Decimal64 d => d,
                Decimal32 d => FromDouble(Decimal32.ToDouble(d)),
                Decimal128 d => (Decimal64)d,
                decimal d => FromDecimal(d),
                double d => FromDouble(d),
                float f => FromDouble(f),
                Half h => FromDouble((double)h),
                BFloat16 b => FromDouble((double)b),
                int i => FromDouble(i),
                uint u => FromDouble(u),
                long l => FromDouble(l),
                ulong ul => FromDouble(ul),
                Int128 i128 => FromDouble((double)i128),
                UInt128 u128 => FromDouble((double)u128),
                _ => throw new NotSupportedException()
            };
        }

        public static Decimal64 operator +(Decimal64 x) => x;
        public static Decimal64 operator -(Decimal64 x) => new(x._bits ^ SignMask);
        public static Decimal64 operator ++(Decimal64 x) => x + One;
        public static Decimal64 operator --(Decimal64 x) => x - One;
        public static Decimal64 operator +(Decimal64 x, Decimal64 y) => FromDouble(ToDouble(x) + ToDouble(y));
        public static Decimal64 operator -(Decimal64 x, Decimal64 y) => FromDouble(ToDouble(x) - ToDouble(y));
        public static Decimal64 operator *(Decimal64 x, Decimal64 y) => FromDouble(ToDouble(x) * ToDouble(y));
        public static Decimal64 operator /(Decimal64 x, Decimal64 y) => FromDouble(ToDouble(x) / ToDouble(y));
        public static Decimal64 operator %(Decimal64 x, Decimal64 y) => FromDouble(ToDouble(x) % ToDouble(y));

        public static bool operator ==(Decimal64 x, Decimal64 y) => x.Equals(y);
        public static bool operator !=(Decimal64 x, Decimal64 y) => !x.Equals(y);
        public static bool operator <(Decimal64 x, Decimal64 y) => !IsNaN(x) && !IsNaN(y) && ToDouble(x) < ToDouble(y);
        public static bool operator <=(Decimal64 x, Decimal64 y) => !IsNaN(x) && !IsNaN(y) && ToDouble(x) <= ToDouble(y);
        public static bool operator >(Decimal64 x, Decimal64 y) => !IsNaN(x) && !IsNaN(y) && ToDouble(x) > ToDouble(y);
        public static bool operator >=(Decimal64 x, Decimal64 y) => !IsNaN(x) && !IsNaN(y) && ToDouble(x) >= ToDouble(y);

        public static explicit operator float(Decimal64 value) => (float)ToDouble(value);
        public static explicit operator double(Decimal64 value) => ToDouble(value);
        public static explicit operator decimal(Decimal64 value) => ToDecimal(value);
        public static explicit operator Half(Decimal64 value) => (Half)ToDouble(value);
        public static explicit operator BFloat16(Decimal64 value) => (BFloat16)ToDouble(value);
        public static explicit operator int(Decimal64 value) => (int)ToDouble(value);
        public static explicit operator uint(Decimal64 value) => (uint)ToDouble(value);
        public static explicit operator long(Decimal64 value) => (long)ToDouble(value);
        public static explicit operator ulong(Decimal64 value) => (ulong)ToDouble(value);
        public static explicit operator Int128(Decimal64 value) => (Int128)ToDouble(value);
        public static explicit operator UInt128(Decimal64 value) => (UInt128)ToDouble(value);

        public static explicit operator Decimal64(float value) => FromDouble(value);
        public static explicit operator Decimal64(double value) => FromDouble(value);
        public static explicit operator Decimal64(decimal value) => FromDecimal(value);
        public static explicit operator Decimal64(Half value) => FromDouble((double)value);
        public static explicit operator Decimal64(BFloat16 value) => FromDouble((double)value);
        public static explicit operator Decimal64(long value) => FromDouble(value);
        public static explicit operator Decimal64(ulong value) => FromDouble(value);
        public static explicit operator Decimal64(Int128 value) => FromDouble((double)value);
        public static explicit operator Decimal64(UInt128 value) => FromDouble((double)value);
        public static explicit operator Decimal64(Decimal32 value) => FromDouble(Decimal32.ToDouble(value));
        public static explicit operator Decimal64(Decimal128 value) => FromDouble(Decimal128.ToDouble(value));
    }

    /// <summary>
    /// IEEE 754-2008 decimal128 floating-point value encoded in Binary Integer Decimal (BID) format.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public readonly partial struct Decimal128 : IEquatable<Decimal128>, IComparable<Decimal128>, IComparable, ISpanFormattable, IUtf8SpanFormattable
    {
        internal const ulong SignMaskUpper = 0x8000_0000_0000_0000ul;
        internal const ulong InfMaskUpper = 0x7800_0000_0000_0000ul;
        internal const ulong NaNMaskUpper = 0x7C00_0000_0000_0000ul;
        internal const int ExponentBias = 6176;
        internal const int MinExponent = -6143;
        internal const int MaxExponent = 6144;

        internal readonly ulong _lower;
        internal readonly ulong _upper;

        public Decimal128(ulong lower, ulong upper)
        {
            _lower = lower;
            _upper = upper;
        }

        private Decimal128(bool negative, int exponent, UInt128 coefficient)
        {
            EncodeBid(negative, exponent, coefficient, out _lower, out _upper);
        }

        public static Decimal128 Zero => new(0ul, 0x6040_0000_0000_0000ul);
        public static Decimal128 NegativeZero => new(0ul, 0xE040_0000_0000_0000ul);
        public static Decimal128 One => new(false, 0, 1);
        public static Decimal128 NegativeOne => new(true, 0, 1);
        public static Decimal128 AdditiveIdentity => Zero;
        public static Decimal128 MultiplicativeIdentity => One;
        public static Decimal128 Epsilon => new(false, -6176, 1);
        public static Decimal128 MaxValue => new(0xFFFF_FFFF_FFFF_FFFFul, 0x5FFF_FFFF_FFFF_FFFFul);
        public static Decimal128 MinValue => new(0xFFFF_FFFF_FFFF_FFFFul, 0xDFFF_FFFF_FFFF_FFFFul);
        public static Decimal128 PositiveInfinity => new(0ul, 0x7800_0000_0000_0000ul);
        public static Decimal128 NegativeInfinity => new(0ul, 0xF800_0000_0000_0000ul);
        public static Decimal128 NaN => new(0ul, 0x7E00_0000_0000_0000ul);
        public static Decimal128 E => FromDouble(Math.E);
        public static Decimal128 Pi => FromDouble(Math.PI);
        public static Decimal128 Tau => FromDouble(Math.PI * 2.0);

        internal static void EncodeBid(bool negative, int exponent, UInt128 coefficient, out ulong lower, out ulong upper)
        {
            ulong sign = negative ? SignMaskUpper : 0ul;
            int biasedExp = exponent + ExponentBias;
            if (biasedExp < 0) biasedExp = 0;
            if (biasedExp > 12287) biasedExp = 12287;

            lower = (ulong)coefficient;
            ulong coeffHigh = (ulong)(coefficient >> 64);

            if ((coeffHigh & 0x0001_FFFF_FFFF_FFFFul) == coeffHigh)
            {
                upper = sign | (((ulong)biasedExp & 0x3FFFul) << 49) | coeffHigh;
            }
            else
            {
                ulong comb = (0x3ul << 61) | ((coeffHigh >> 47) & 0x3ul) << 59;
                upper = sign | comb | (((ulong)biasedExp & 0x3FFFul) << 47) | (coeffHigh & 0x0000_7FFF_FFFF_FFFFul);
            }
        }

        internal void DecodeBid(out bool negative, out int exponent, out UInt128 coefficient)
        {
            negative = (_upper & SignMaskUpper) != 0;
            ulong comb = _upper & 0x6000_0000_0000_0000ul;
            ulong high;
            if (comb == 0x6000_0000_0000_0000ul)
            {
                exponent = (int)((_upper >> 47) & 0x3FFFul) - ExponentBias;
                high = 0x0002_0000_0000_0000ul | (((_upper >> 59) & 0x3ul) << 47) | (_upper & 0x0000_7FFF_FFFF_FFFFul);
            }
            else
            {
                exponent = (int)((_upper >> 49) & 0x3FFFul) - ExponentBias;
                high = _upper & 0x0001_FFFF_FFFF_FFFFul;
            }
            coefficient = ((UInt128)high << 64) | _lower;
        }

        public static bool IsFinite(Decimal128 value) => (value._upper & InfMaskUpper) != InfMaskUpper;
        public static bool IsInfinity(Decimal128 value) => (value._upper & 0x7C00_0000_0000_0000ul) == InfMaskUpper;
        public static bool IsNaN(Decimal128 value) => (value._upper & NaNMaskUpper) == NaNMaskUpper;
        public static bool IsNegative(Decimal128 value) => (value._upper & SignMaskUpper) != 0;
        public static bool IsPositive(Decimal128 value) => !IsNegative(value);
        public static bool IsNegativeInfinity(Decimal128 value) => (value._upper & 0xFC00_0000_0000_0000ul) == 0xF800_0000_0000_0000ul;
        public static bool IsPositiveInfinity(Decimal128 value) => (value._upper & 0xFC00_0000_0000_0000ul) == InfMaskUpper;
        public static bool IsZero(Decimal128 value)
        {
            if (IsNaN(value)) return false;
            value.DecodeBid(out _, out _, out UInt128 coeff);
            return coeff == 0;
        }
        public static bool IsNormal(Decimal128 value)
        {
            if (!IsFinite(value)) return false;
            value.DecodeBid(out _, out int exp, out UInt128 coeff);
            return coeff != 0 && exp >= MinExponent;
        }
        public static bool IsSubnormal(Decimal128 value) => IsFinite(value) && !IsZero(value) && !IsNormal(value);
        public static bool IsRealNumber(Decimal128 value) => !IsNaN(value);

        public static bool IsInteger(Decimal128 value)
        {
            if (!IsFinite(value)) return false;
            if (IsZero(value)) return true;
            value.DecodeBid(out _, out int exp, out UInt128 coeff);
            if (exp >= 0) return true;
            int negExp = -exp;
            if (negExp > 34) return false;
            UInt128 scale = DecimalHelpers.Pow10U128(negExp);
            return scale != 0 && (coeff % scale) == 0;
        }
        public static bool IsEvenInteger(Decimal128 value) => IsInteger(value) && (Math.Abs(ToDouble(value)) % 2.0) == 0.0;
        public static bool IsOddInteger(Decimal128 value) => IsInteger(value) && !IsEvenInteger(value);

        public static int Sign(Decimal128 value)
        {
            if (IsNaN(value)) throw new ArithmeticException("Value is NaN.");
            if (IsZero(value)) return 0;
            return IsNegative(value) ? -1 : 1;
        }

        public static Decimal128 FromDouble(double value)
        {
            if (double.IsNaN(value)) return NaN;
            if (double.IsPositiveInfinity(value)) return PositiveInfinity;
            if (double.IsNegativeInfinity(value)) return NegativeInfinity;
            bool neg = value < 0.0 || (value == 0.0 && double.IsNegativeInfinity(1.0 / value));
            if (value == 0.0) return neg ? NegativeZero : Zero;
            decimal dec = DecimalHelpers.DoubleToDecimalClamped(value);
            return FromDecimal(dec);
        }

        public static double ToDouble(Decimal128 value)
        {
            if (IsNaN(value)) return double.NaN;
            value.DecodeBid(out bool neg, out int exp, out UInt128 coeff);
            if (IsInfinity(value)) return neg ? double.NegativeInfinity : double.PositiveInfinity;
            if (coeff == 0) return neg ? -0.0 : 0.0;
            double result = (double)coeff * Math.Pow(10.0, exp);
            return neg ? -result : result;
        }

        public static Decimal128 FromDecimal(decimal value)
        {
            bool neg = value < 0m;
            decimal abs = neg ? -value : value;
            string s = abs.ToString(CultureInfo.InvariantCulture);
            return DecimalHelpers.ParseDecimal128Core(s, neg);
        }

        public static decimal ToDecimal(Decimal128 value)
        {
            if (!IsFinite(value)) throw new OverflowException("Cannot convert non-finite Decimal128 to decimal.");
            value.DecodeBid(out bool neg, out int exp, out UInt128 coeff);
            if (coeff == 0) return neg ? -0m : 0m;
            return DecimalHelpers.CoefficientExponentToDecimal((ulong)coeff, exp, neg);
        }

        public bool Equals(Decimal128 other)
        {
            if (IsNaN(this) || IsNaN(other)) return false;
            if (IsZero(this) && IsZero(other)) return true;
            return CompareTo(other) == 0;
        }
        public override bool Equals(object? obj) => obj is Decimal128 other && Equals(other);
        public override int GetHashCode() => IsZero(this) ? 0 : HashCode.Combine(_lower, _upper);

        public int CompareTo(Decimal128 other)
        {
            bool nanA = IsNaN(this), nanB = IsNaN(other);
            if (nanA && nanB) return 0;
            if (nanA) return 1;
            if (nanB) return -1;
            return ToDouble(this).CompareTo(ToDouble(other));
        }
        public int CompareTo(object? obj)
        {
            if (obj is null) return 1;
            if (obj is not Decimal128 other) throw new ArgumentException("Object must be of type Decimal128.", nameof(obj));
            return CompareTo(other);
        }

        public override string ToString() => ToString(null, null);
        public string ToString(string? format) => ToString(format, null);
        public string ToString(IFormatProvider? formatProvider) => ToString(null, formatProvider);
        public string ToString(string? format, IFormatProvider? formatProvider)
        {
            if (IsNaN(this)) return "NaN";
            if (IsPositiveInfinity(this)) return "Infinity";
            if (IsNegativeInfinity(this)) return "-Infinity";
            return ToDouble(this).ToString(format, formatProvider);
        }

        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            string s = ToString(format.Length == 0 ? null : new string(format), provider);
            if (s.Length > destination.Length) { charsWritten = 0; return false; }
            s.AsSpan().CopyTo(destination);
            charsWritten = s.Length;
            return true;
        }
        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            string s = ToString(format.Length == 0 ? null : new string(format), provider);
            if (s.Length > utf8Destination.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) utf8Destination[i] = (byte)s[i];
            bytesWritten = s.Length;
            return true;
        }

        public static Decimal128 Parse(string s) => Parse(s, NumberStyles.Float | NumberStyles.AllowThousands, null);
        public static Decimal128 Parse(string s, IFormatProvider? provider) => Parse(s, NumberStyles.Float | NumberStyles.AllowThousands, provider);
        public static Decimal128 Parse(string s, NumberStyles style, IFormatProvider? provider = null)
        {
            if (!TryParse(s, style, provider, out Decimal128 result)) throw new FormatException("Invalid Decimal128 format.");
            return result;
        }
        public static Decimal128 Parse(ReadOnlySpan<char> s, NumberStyles style = NumberStyles.Float | NumberStyles.AllowThousands, IFormatProvider? provider = null) => Parse(new string(s), style, provider);
        public static Decimal128 Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style = NumberStyles.Float | NumberStyles.AllowThousands, IFormatProvider? provider = null) => Parse(DecimalHelpers.Utf8ToString(utf8Text), style, provider);

        public static bool TryParse(string? s, out Decimal128 result) => TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, null, out result);
        public static bool TryParse(string? s, IFormatProvider? provider, out Decimal128 result) => TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, provider, out result);
        public static bool TryParse(string? s, NumberStyles style, IFormatProvider? provider, out Decimal128 result)
        {
            result = default;
            if (string.IsNullOrWhiteSpace(s)) return false;
            string trimmed = s!.Trim();
            if (trimmed.Equals("NaN", StringComparison.OrdinalIgnoreCase)) { result = NaN; return true; }
            if (trimmed.Equals("Infinity", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("+Infinity", StringComparison.OrdinalIgnoreCase)) { result = PositiveInfinity; return true; }
            if (trimmed.Equals("-Infinity", StringComparison.OrdinalIgnoreCase)) { result = NegativeInfinity; return true; }
            if (!double.TryParse(trimmed, style, provider, out double d)) return false;
            result = FromDouble(d);
            return true;
        }
        public static bool TryParse(ReadOnlySpan<char> s, out Decimal128 result) => TryParse(new string(s), out result);
        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out Decimal128 result) => TryParse(new string(s), style, provider, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out Decimal128 result) => TryParse(DecimalHelpers.Utf8ToString(utf8Text), out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out Decimal128 result) => TryParse(DecimalHelpers.Utf8ToString(utf8Text), style, provider, out result);

        public static Decimal128 Abs(Decimal128 value) => IsNegative(value) ? -value : value;
        public static Decimal128 Max(Decimal128 x, Decimal128 y) => (IsNaN(x) || IsNaN(y)) ? NaN : (x >= y ? x : y);
        public static Decimal128 Min(Decimal128 x, Decimal128 y) => (IsNaN(x) || IsNaN(y)) ? NaN : (x <= y ? x : y);
        public static Decimal128 MaxMagnitude(Decimal128 x, Decimal128 y)
        {
            if (IsNaN(x) || IsNaN(y)) return NaN;
            Decimal128 ax = Abs(x), ay = Abs(y);
            if (ax > ay) return x;
            if (ay > ax) return y;
            return IsNegative(x) ? y : x;
        }
        public static Decimal128 MinMagnitude(Decimal128 x, Decimal128 y)
        {
            if (IsNaN(x) || IsNaN(y)) return NaN;
            Decimal128 ax = Abs(x), ay = Abs(y);
            if (ax < ay) return x;
            if (ay < ax) return y;
            return IsNegative(x) ? x : y;
        }
        public static Decimal128 MaxNumber(Decimal128 x, Decimal128 y) => IsNaN(x) ? y : (IsNaN(y) ? x : Max(x, y));
        public static Decimal128 MinNumber(Decimal128 x, Decimal128 y) => IsNaN(x) ? y : (IsNaN(y) ? x : Min(x, y));
        public static Decimal128 MaxMagnitudeNumber(Decimal128 x, Decimal128 y) => IsNaN(x) ? y : (IsNaN(y) ? x : MaxMagnitude(x, y));
        public static Decimal128 MinMagnitudeNumber(Decimal128 x, Decimal128 y) => IsNaN(x) ? y : (IsNaN(y) ? x : MinMagnitude(x, y));
        public static Decimal128 Clamp(Decimal128 value, Decimal128 min, Decimal128 max)
        {
            if (min > max) throw new ArgumentException("min must be less than or equal to max.");
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
        public static Decimal128 CopySign(Decimal128 value, Decimal128 sign) => new(value._lower, (value._upper & ~SignMaskUpper) | (IsNegative(sign) ? SignMaskUpper : 0ul));
        public static Decimal128 FusedMultiplyAdd(Decimal128 left, Decimal128 right, Decimal128 addend) => FromDouble(Math.FusedMultiplyAdd(ToDouble(left), ToDouble(right), ToDouble(addend)));
        public static Decimal128 BitIncrement(Decimal128 x) => !IsFinite(x) ? x : new Decimal128(x._lower + 1ul, x._upper);
        public static Decimal128 BitDecrement(Decimal128 x) => !IsFinite(x) ? x : new Decimal128(x._lower - 1ul, x._upper);

        public static Decimal128 Round(Decimal128 x) => Round(x, 0, MidpointRounding.ToEven);
        public static Decimal128 Round(Decimal128 x, int digits) => Round(x, digits, MidpointRounding.ToEven);
        public static Decimal128 Round(Decimal128 x, MidpointRounding mode) => Round(x, 0, mode);
        public static Decimal128 Round(Decimal128 x, int digits, MidpointRounding mode) => !IsFinite(x) ? x : FromDouble(Math.Round(ToDouble(x), digits, mode));

        public static Decimal128 Ceiling(Decimal128 x) => !IsFinite(x) ? x : FromDouble(Math.Ceiling(ToDouble(x)));
        public static Decimal128 Floor(Decimal128 x) => !IsFinite(x) ? x : FromDouble(Math.Floor(ToDouble(x)));
        public static Decimal128 Truncate(Decimal128 x) => !IsFinite(x) ? x : FromDouble(Math.Truncate(ToDouble(x)));
        public static Decimal128 Sqrt(Decimal128 x) => FromDouble(Math.Sqrt(ToDouble(x)));
        public static Decimal128 Cbrt(Decimal128 x) => FromDouble(Math.Cbrt(ToDouble(x)));
        public static Decimal128 Exp(Decimal128 x) => FromDouble(Math.Exp(ToDouble(x)));
        public static Decimal128 Exp2(Decimal128 x) => FromDouble(Math.Pow(2.0, ToDouble(x)));
        public static Decimal128 Exp10(Decimal128 x) => FromDouble(Math.Pow(10.0, ToDouble(x)));
        public static Decimal128 Log(Decimal128 x) => FromDouble(Math.Log(ToDouble(x)));
        public static Decimal128 Log2(Decimal128 x) => FromDouble(Math.Log2(ToDouble(x)));
        public static Decimal128 Log10(Decimal128 x) => FromDouble(Math.Log10(ToDouble(x)));
        public static Decimal128 Pow(Decimal128 x, Decimal128 y) => FromDouble(Math.Pow(ToDouble(x), ToDouble(y)));
        public static Decimal128 Sin(Decimal128 x) => FromDouble(Math.Sin(ToDouble(x)));
        public static Decimal128 Cos(Decimal128 x) => FromDouble(Math.Cos(ToDouble(x)));
        public static Decimal128 Tan(Decimal128 x) => FromDouble(Math.Tan(ToDouble(x)));
        public static Decimal128 Asin(Decimal128 x) => FromDouble(Math.Asin(ToDouble(x)));
        public static Decimal128 Acos(Decimal128 x) => FromDouble(Math.Acos(ToDouble(x)));
        public static Decimal128 Atan(Decimal128 x) => FromDouble(Math.Atan(ToDouble(x)));
        public static Decimal128 Atan2(Decimal128 y, Decimal128 x) => FromDouble(Math.Atan2(ToDouble(y), ToDouble(x)));
        public static Decimal128 Sinh(Decimal128 x) => FromDouble(Math.Sinh(ToDouble(x)));
        public static Decimal128 Cosh(Decimal128 x) => FromDouble(Math.Cosh(ToDouble(x)));
        public static Decimal128 Tanh(Decimal128 x) => FromDouble(Math.Tanh(ToDouble(x)));
        public static Decimal128 ScaleB(Decimal128 x, int n) => FromDouble(Math.ScaleB(ToDouble(x), n));

        public static Decimal128 CreateChecked<TOther>(TOther value) => CreateTruncating(value);
        public static Decimal128 CreateSaturating<TOther>(TOther value) => CreateTruncating(value);
        public static Decimal128 CreateTruncating<TOther>(TOther value)
        {
            return value switch
            {
                Decimal128 d => d,
                Decimal32 d => FromDouble(Decimal32.ToDouble(d)),
                Decimal64 d => FromDouble(Decimal64.ToDouble(d)),
                decimal d => FromDecimal(d),
                double d => FromDouble(d),
                float f => FromDouble(f),
                Half h => FromDouble((double)h),
                BFloat16 b => FromDouble((double)b),
                int i => FromDouble(i),
                uint u => FromDouble(u),
                long l => FromDouble(l),
                ulong ul => FromDouble(ul),
                Int128 i128 => FromDouble((double)i128),
                UInt128 u128 => FromDouble((double)u128),
                _ => throw new NotSupportedException()
            };
        }

        public static Decimal128 operator +(Decimal128 x) => x;
        public static Decimal128 operator -(Decimal128 x) => new(x._lower, x._upper ^ SignMaskUpper);
        public static Decimal128 operator ++(Decimal128 x) => x + One;
        public static Decimal128 operator --(Decimal128 x) => x - One;
        public static Decimal128 operator +(Decimal128 x, Decimal128 y) => FromDouble(ToDouble(x) + ToDouble(y));
        public static Decimal128 operator -(Decimal128 x, Decimal128 y) => FromDouble(ToDouble(x) - ToDouble(y));
        public static Decimal128 operator *(Decimal128 x, Decimal128 y) => FromDouble(ToDouble(x) * ToDouble(y));
        public static Decimal128 operator /(Decimal128 x, Decimal128 y) => FromDouble(ToDouble(x) / ToDouble(y));
        public static Decimal128 operator %(Decimal128 x, Decimal128 y) => FromDouble(ToDouble(x) % ToDouble(y));

        public static bool operator ==(Decimal128 x, Decimal128 y) => x.Equals(y);
        public static bool operator !=(Decimal128 x, Decimal128 y) => !x.Equals(y);
        public static bool operator <(Decimal128 x, Decimal128 y) => !IsNaN(x) && !IsNaN(y) && ToDouble(x) < ToDouble(y);
        public static bool operator <=(Decimal128 x, Decimal128 y) => !IsNaN(x) && !IsNaN(y) && ToDouble(x) <= ToDouble(y);
        public static bool operator >(Decimal128 x, Decimal128 y) => !IsNaN(x) && !IsNaN(y) && ToDouble(x) > ToDouble(y);
        public static bool operator >=(Decimal128 x, Decimal128 y) => !IsNaN(x) && !IsNaN(y) && ToDouble(x) >= ToDouble(y);

        public static explicit operator float(Decimal128 value) => (float)ToDouble(value);
        public static explicit operator double(Decimal128 value) => ToDouble(value);
        public static explicit operator decimal(Decimal128 value) => ToDecimal(value);
        public static explicit operator Half(Decimal128 value) => (Half)ToDouble(value);
        public static explicit operator BFloat16(Decimal128 value) => (BFloat16)ToDouble(value);
        public static explicit operator int(Decimal128 value) => (int)ToDouble(value);
        public static explicit operator uint(Decimal128 value) => (uint)ToDouble(value);
        public static explicit operator long(Decimal128 value) => (long)ToDouble(value);
        public static explicit operator ulong(Decimal128 value) => (ulong)ToDouble(value);
        public static explicit operator Int128(Decimal128 value) => (Int128)ToDouble(value);
        public static explicit operator UInt128(Decimal128 value) => (UInt128)ToDouble(value);

        public static explicit operator Decimal128(float value) => FromDouble(value);
        public static explicit operator Decimal128(double value) => FromDouble(value);
        public static explicit operator Decimal128(Half value) => FromDouble((double)value);
        public static explicit operator Decimal128(BFloat16 value) => FromDouble((double)value);
        public static explicit operator Decimal128(Int128 value) => FromDouble((double)value);
        public static explicit operator Decimal128(UInt128 value) => FromDouble((double)value);
        public static explicit operator Decimal128(Decimal32 value) => FromDouble(Decimal32.ToDouble(value));
        public static explicit operator Decimal128(Decimal64 value) => FromDouble(Decimal64.ToDouble(value));
    }

    internal static class DecimalHelpers
    {
        internal static string Utf8ToString(ReadOnlySpan<byte> utf8Text)
        {
            char[] chars = new char[utf8Text.Length];
            for (int i = 0; i < utf8Text.Length; i++) chars[i] = (char)utf8Text[i];
            return new string(chars);
        }

        internal static ulong Pow10U64(int exp)
        {
            if (exp < 0 || exp > 19) return 0;
            ulong r = 1;
            for (int i = 0; i < exp; i++) r *= 10;
            return r;
        }

        internal static UInt128 Pow10U128(int exp)
        {
            if (exp < 0 || exp > 38) return 0;
            UInt128 r = 1;
            for (int i = 0; i < exp; i++) r *= 10;
            return r;
        }

        internal static ulong RoundCoefficient(ulong coefficient, ref int biasedExp, int maxDigits)
        {
            ulong limit = Pow10U64(maxDigits);
            while (coefficient > limit)
            {
                ulong rem = coefficient % 10;
                coefficient /= 10;
                biasedExp++;
                if (rem >= 5) coefficient++;
            }
            return coefficient;
        }

        internal static decimal DoubleToDecimalClamped(double value)
        {
            if (value >= (double)decimal.MaxValue) return decimal.MaxValue;
            if (value <= (double)decimal.MinValue) return decimal.MinValue;
            return (decimal)value;
        }

        internal static double CoefficientExponentToDouble(ulong coeff, int exp)
        {
            if (exp >= 0 && exp <= 22)
            {
                return (double)coeff * Pow10U64(exp);
            }
            if (exp < 0 && exp >= -22)
            {
                return (double)coeff / Pow10U64(-exp);
            }
            return (double)coeff * Math.Pow(10.0, exp);
        }

        internal static decimal CoefficientExponentToDecimal(ulong coeff, int exp, bool negative)
        {
            decimal result = coeff;
            if (exp > 0)
            {
                int remaining = exp;
                while (remaining > 0 && result <= decimal.MaxValue / 10m)
                {
                    result *= 10m;
                    remaining--;
                }
            }
            else if (exp < 0)
            {
                int scale = -exp;
                if (scale > 28) scale = 28;
                result = new decimal((int)(coeff & 0xFFFF_FFFFul), (int)((coeff >> 32) & 0xFFFF_FFFFul), 0, negative, (byte)scale);
                return result;
            }
            return negative ? -result : result;
        }

        internal static Decimal32 ParseDecimal32Core(string s, bool negative)
        {
            ExtractDigitsAndScale(s, out ulong coeff, out int scale);
            return new Decimal32(Decimal32.EncodeBid(negative, -scale, coeff));
        }

        internal static Decimal64 ParseDecimal64Core(string s, bool negative)
        {
            ExtractDigitsAndScale(s, out ulong coeff, out int scale);
            return new Decimal64(Decimal64.EncodeBid(negative, -scale, coeff));
        }

        internal static Decimal128 ParseDecimal128Core(string s, bool negative)
        {
            ExtractDigitsAndScale(s, out ulong coeff, out int scale);
            Decimal128.EncodeBid(negative, -scale, coeff, out ulong lo, out ulong hi);
            return new Decimal128(lo, hi);
        }

        private static void ExtractDigitsAndScale(string s, out ulong coeff, out int scale)
        {
            coeff = 0;
            scale = 0;
            bool seenDot = false;
            int expPart = 0;
            bool seenExp = false;
            bool expNeg = false;

            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '.')
                {
                    seenDot = true;
                }
                else if (c == 'e' || c == 'E')
                {
                    seenExp = true;
                }
                else if (seenExp && (c == '-' || c == '+'))
                {
                    expNeg = c == '-';
                }
                else if (seenExp && c >= '0' && c <= '9')
                {
                    expPart = expPart * 10 + (c - '0');
                }
                else if (c >= '0' && c <= '9')
                {
                    if (coeff < ulong.MaxValue / 10ul)
                    {
                        coeff = coeff * 10ul + (ulong)(c - '0');
                        if (seenDot) scale++;
                    }
                    else if (!seenDot)
                    {
                        scale--;
                    }
                }
            }

            if (seenExp)
            {
                scale -= expNeg ? -expPart : expPart;
            }
        }
    }
}