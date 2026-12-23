// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable enable

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace System.Numerics
{
    [StructLayout(LayoutKind.Sequential)]
    public readonly partial struct BFloat16 : IComparable, IComparable<BFloat16>, IEquatable<BFloat16>
    {
        internal readonly ushort _value;

        // Bit layout constants (IEEE bfloat16: 1 sign, 8 exponent, 7 mantissa)
        private const ushort SignMask = 0x8000;
        private const ushort ExponentMask = 0x7F80;
        private const ushort SignificandMask = 0x007F;
        private const ushort QuietNaNMask = 0x0040;
        private const int ExponentShift = 7;
        private const int ExponentBias = 127;

        private const ushort PositiveZeroBits = 0x0000;
        private const ushort NegativeZeroBits = 0x8000;
        private const ushort PositiveOneBits = 0x3F80;
        private const ushort NegativeOneBits = 0xBF80;
        private const ushort PositiveInfinityBits = 0x7F80;
        private const ushort NegativeInfinityBits = 0xFF80;
        private const ushort EpsilonBits = 0x0001;
        private const ushort MaxValueBits = 0x7F7F;
        private const ushort MinValueBits = 0xFF7F;
        private const ushort NaNBits = 0x7FC0;
        private const ushort AllBitsSetBits = 0xFFFF;

        internal BFloat16(ushort value)
        {
            _value = value;
        }

        // Constants & properties
        public static BFloat16 Epsilon => new BFloat16(EpsilonBits);
        public static BFloat16 MaxValue => new BFloat16(MaxValueBits);
        public static BFloat16 MinValue => new BFloat16(MinValueBits);
        public static BFloat16 NaN => new BFloat16(NaNBits);
        public static BFloat16 NegativeInfinity => new BFloat16(NegativeInfinityBits);
        public static BFloat16 NegativeOne => new BFloat16(NegativeOneBits);
        public static BFloat16 NegativeZero => new BFloat16(NegativeZeroBits);
        public static BFloat16 One => new BFloat16(PositiveOneBits);
        public static BFloat16 PositiveInfinity => new BFloat16(PositiveInfinityBits);
        public static BFloat16 Zero => new BFloat16(PositiveZeroBits);

        public static BFloat16 E => (BFloat16)MathF.E;
        public static BFloat16 Pi => (BFloat16)MathF.PI;
        public static BFloat16 Tau => (BFloat16)(MathF.PI * 2.0f);
        public static BFloat16 MultiplicativeIdentity => One;
        public static BFloat16 AllBitsSet => new BFloat16(AllBitsSetBits);

        // Bit-level conversions
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static uint FloatToUInt32Bits(float value) => Unsafe.As<float, uint>(ref value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float UInt32BitsToFloat(uint value) => Unsafe.As<uint, float>(ref value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static float ToSingle(BFloat16 value)
        {
            uint bits = (uint)value._value << 16;
            return UInt32BitsToFloat(bits);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static BFloat16 ToBFloat16(float value)
        {
            uint bits = FloatToUInt32Bits(value);
            uint upper = bits >> 16;
            uint lower = bits & 0x0000FFFFu;

            // NaN: preserve quiet bit and payload
            if ((bits & 0x7FFFFFFFu) > 0x7F800000u)
            {
                ushort nanBits = (ushort)(upper | QuietNaNMask);
                return new BFloat16(nanBits);
            }

            // Round to nearest, ties to even
            const uint halfway = 0x00008000u;
            if (lower > halfway || (lower == halfway && (upper & 1u) != 0u))
            {
                upper++;
            }

            return new BFloat16((ushort)upper);
        }

        // Equality & comparison
        public bool Equals(BFloat16 other)
        {
            if (IsNaN(this))
            {
                return IsNaN(other);
            }

            if ((_value | other._value) == NegativeZeroBits)
            {
                return true;
            }

            return _value == other._value;
        }

        public override bool Equals(object? obj) => obj is BFloat16 other && Equals(other);

        public override int GetHashCode()
        {
            if (IsNaN(this))
            {
                return 0;
            }

            ushort bits = (_value == NegativeZeroBits) ? PositiveZeroBits : _value;
            return bits.GetHashCode();
        }

        public int CompareTo(BFloat16 other)
        {
            if (IsNaN(this))
            {
                return IsNaN(other) ? 0 : -1;
            }

            if (IsNaN(other))
            {
                return 1;
            }

            bool thisNeg = (_value & SignMask) != 0;
            bool otherNeg = (other._value & SignMask) != 0;

            if (thisNeg != otherNeg)
            {
                return thisNeg ? -1 : 1;
            }

            ushort thisAbs = (ushort)(_value & ~SignMask);
            ushort otherAbs = (ushort)(other._value & ~SignMask);

            if (thisAbs == otherAbs)
            {
                return 0;
            }

            int cmp = thisAbs < otherAbs ? -1 : 1;
            return thisNeg ? -cmp : cmp;
        }

        public int CompareTo(object? obj)
        {
            if (obj is null)
            {
                return 1;
            }

            if (obj is BFloat16 other)
            {
                return CompareTo(other);
            }

            throw new ArgumentException("Object must be of type BFloat16.", nameof(obj));
        }

        // Formatting & parsing
        public override string ToString() => ToSingle(this).ToString();

        public string ToString(IFormatProvider? provider) => ToSingle(this).ToString(provider);

        public string ToString(string? format) => ToSingle(this).ToString(format);

        public string ToString(string? format, IFormatProvider? provider) => ToSingle(this).ToString(format, provider);

        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider)
        {
            string formatted = format.IsEmpty
                ? ToSingle(this).ToString(provider)
                : ToSingle(this).ToString(new string(format), provider);

            if (formatted.Length > destination.Length)
            {
                charsWritten = 0;
                return false;
            }

            formatted.AsSpan().CopyTo(destination);
            charsWritten = formatted.Length;
            return true;
        }

        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider? provider)
        {
            string formatted = format.IsEmpty
                ? ToSingle(this).ToString(provider)
                : ToSingle(this).ToString(new string(format), provider);

            int needed = formatted.Length;
            if (needed > utf8Destination.Length)
            {
                bytesWritten = 0;
                return false;
            }

            for (int i = 0; i < needed; i++)
            {
                char ch = formatted[i];
                if (ch > 0x7F)
                {
                    bytesWritten = 0;
                    return false;
                }
                utf8Destination[i] = (byte)ch;
            }

            bytesWritten = needed;
            return true;
        }

        public static BFloat16 Parse(string s) => Parse(s, NumberStyles.Float | NumberStyles.AllowThousands, null);
        public static BFloat16 Parse(string s, IFormatProvider? provider) => Parse(s, NumberStyles.Float | NumberStyles.AllowThousands, provider);
        public static BFloat16 Parse(string s, NumberStyles style) => Parse(s, style, null);
        public static BFloat16 Parse(string s, NumberStyles style, IFormatProvider? provider) => ToBFloat16(float.Parse(s, style, provider));

        public static BFloat16 Parse(ReadOnlySpan<char> s, IFormatProvider? provider = null) => Parse(s, NumberStyles.Float | NumberStyles.AllowThousands, provider);
        public static BFloat16 Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider) => ToBFloat16(float.Parse(new string(s), style, provider));

        public static BFloat16 Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider = null) => Parse(utf8Text, NumberStyles.Float | NumberStyles.AllowThousands, provider);
        public static BFloat16 Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider)
        {
            char[] chars = new char[utf8Text.Length];
            for (int i = 0; i < utf8Text.Length; i++)
            {
                chars[i] = (char)utf8Text[i];
            }
            return ToBFloat16(float.Parse(new string(chars), style, provider));
        }

        public static bool TryParse(string? s, out BFloat16 result) => TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, null, out result);
        public static bool TryParse(string? s, IFormatProvider? provider, out BFloat16 result) => TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, provider, out result);
        public static bool TryParse(string? s, NumberStyles style, IFormatProvider? provider, out BFloat16 result)
        {
            if (s is not null && float.TryParse(s, style, provider, out float f))
            {
                result = ToBFloat16(f);
                return true;
            }
            result = default;
            return false;
        }

        public static bool TryParse(ReadOnlySpan<char> s, out BFloat16 result) => TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, null, out result);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out BFloat16 result) => TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, provider, out result);
        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out BFloat16 result)
        {
            if (float.TryParse(new string(s), style, provider, out float f))
            {
                result = ToBFloat16(f);
                return true;
            }
            result = default;
            return false;
        }

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out BFloat16 result) => TryParse(utf8Text, NumberStyles.Float | NumberStyles.AllowThousands, null, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out BFloat16 result) => TryParse(utf8Text, NumberStyles.Float | NumberStyles.AllowThousands, provider, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out BFloat16 result)
        {
            char[] chars = new char[utf8Text.Length];
            for (int i = 0; i < utf8Text.Length; i++)
            {
                chars[i] = (char)utf8Text[i];
            }
            if (float.TryParse(new string(chars), style, provider, out float f))
            {
                result = ToBFloat16(f);
                return true;
            }
            result = default;
            return false;
        }

        // Classification
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsFinite(BFloat16 value) => (value._value & ExponentMask) != ExponentMask;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsInfinity(BFloat16 value) => (value._value & ~SignMask) == PositiveInfinityBits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsNaN(BFloat16 value) => (value._value & ~SignMask) > PositiveInfinityBits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsNegative(BFloat16 value) => (value._value & SignMask) != 0;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsNegativeInfinity(BFloat16 value) => value._value == NegativeInfinityBits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsNormal(BFloat16 value)
        {
            ushort abs = (ushort)(value._value & ~SignMask);
            return abs != 0 && abs < PositiveInfinityBits && (abs & ExponentMask) != 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsPositiveInfinity(BFloat16 value) => value._value == PositiveInfinityBits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsSubnormal(BFloat16 value)
        {
            ushort abs = (ushort)(value._value & ~SignMask);
            return abs != 0 && (abs & ExponentMask) == 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsZero(BFloat16 value) => (value._value & ~SignMask) == 0;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsPositive(BFloat16 value) => (value._value & SignMask) == 0;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsRealNumber(BFloat16 value) => !IsNaN(value);

        public static bool IsInteger(BFloat16 value)
        {
            if (!IsFinite(value))
            {
                return false;
            }
            float f = ToSingle(value);
            return MathF.Truncate(f) == f;
        }

        public static bool IsEvenInteger(BFloat16 value) => IsInteger(value) && (MathF.Abs(ToSingle(value) % 2.0f) == 0.0f);

        public static bool IsOddInteger(BFloat16 value) => IsInteger(value) && (MathF.Abs(ToSingle(value) % 2.0f) == 1.0f);

        public static int Sign(BFloat16 value)
        {
            if (IsNaN(value))
            {
                throw new ArithmeticException("Function does not accept floating point Not-a-Number values.");
            }
            if (IsZero(value))
            {
                return 0;
            }
            return IsNegative(value) ? -1 : 1;
        }

        // Math / Rounding / Trig / Exp / Log
        public static BFloat16 Abs(BFloat16 value) => new BFloat16((ushort)(value._value & ~SignMask));

        public static BFloat16 Max(BFloat16 x, BFloat16 y)
        {
            if (IsNaN(x) || IsNaN(y))
            {
                return NaN;
            }
            return x.CompareTo(y) >= 0 ? x : y;
        }

        public static BFloat16 Min(BFloat16 x, BFloat16 y)
        {
            if (IsNaN(x) || IsNaN(y))
            {
                return NaN;
            }
            return x.CompareTo(y) <= 0 ? x : y;
        }

        public static BFloat16 MaxMagnitude(BFloat16 x, BFloat16 y)
        {
            BFloat16 ax = Abs(x);
            BFloat16 ay = Abs(y);
            if (ax > ay) return x;
            if (ax < ay) return y;
            return IsNaN(x) ? x : (IsNegative(x) ? y : x);
        }

        public static BFloat16 MinMagnitude(BFloat16 x, BFloat16 y)
        {
            BFloat16 ax = Abs(x);
            BFloat16 ay = Abs(y);
            if (ax < ay) return x;
            if (ax > ay) return y;
            return IsNaN(x) ? x : (IsNegative(x) ? x : y);
        }

        public static BFloat16 Clamp(BFloat16 value, BFloat16 min, BFloat16 max)
        {
            if (min > max)
            {
                throw new ArgumentException($"'{min}' cannot be greater than '{max}'.");
            }
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        public static BFloat16 CopySign(BFloat16 value, BFloat16 sign)
            => new BFloat16((ushort)((value._value & ~SignMask) | (sign._value & SignMask)));

        public static BFloat16 ScaleB(BFloat16 x, int n) => ToBFloat16(MathF.ScaleB(ToSingle(x), n));

        public static BFloat16 FusedMultiplyAdd(BFloat16 left, BFloat16 right, BFloat16 addend)
            => ToBFloat16(MathF.FusedMultiplyAdd(ToSingle(left), ToSingle(right), ToSingle(addend)));

        public static BFloat16 BitIncrement(BFloat16 x)
        {
            ushort bits = x._value;
            if ((bits & ~SignMask) > PositiveInfinityBits) return x;
            if (bits == PositiveInfinityBits) return x;
            if (bits == NegativeZeroBits) return Epsilon;
            if ((bits & SignMask) != 0)
            {
                bits--;
            }
            else
            {
                bits++;
            }
            return new BFloat16(bits);
        }

        public static BFloat16 BitDecrement(BFloat16 x)
        {
            ushort bits = x._value;
            if ((bits & ~SignMask) > PositiveInfinityBits) return x;
            if (bits == NegativeInfinityBits) return x;
            if (bits == PositiveZeroBits) return CopySign(Epsilon, NegativeOne);
            if ((bits & SignMask) != 0)
            {
                bits++;
            }
            else
            {
                bits--;
            }
            return new BFloat16(bits);
        }

        public static BFloat16 Round(BFloat16 x) => ToBFloat16(MathF.Round(ToSingle(x)));
        public static BFloat16 Round(BFloat16 x, int digits) => ToBFloat16(MathF.Round(ToSingle(x), digits));
        public static BFloat16 Round(BFloat16 x, MidpointRounding mode) => ToBFloat16(MathF.Round(ToSingle(x), mode));
        public static BFloat16 Round(BFloat16 x, int digits, MidpointRounding mode) => ToBFloat16(MathF.Round(ToSingle(x), digits, mode));

        public static BFloat16 Ceiling(BFloat16 x) => ToBFloat16(MathF.Ceiling(ToSingle(x)));
        public static BFloat16 Floor(BFloat16 x) => ToBFloat16(MathF.Floor(ToSingle(x)));
        public static BFloat16 Truncate(BFloat16 x) => ToBFloat16(MathF.Truncate(ToSingle(x)));

        public static BFloat16 Sqrt(BFloat16 x) => ToBFloat16(MathF.Sqrt(ToSingle(x)));
        public static BFloat16 Cbrt(BFloat16 x) => ToBFloat16(MathF.Cbrt(ToSingle(x)));

        public static BFloat16 Exp(BFloat16 x) => ToBFloat16(MathF.Exp(ToSingle(x)));
        public static BFloat16 Exp2(BFloat16 x) => ToBFloat16(MathF.Pow(2.0f, ToSingle(x)));
        public static BFloat16 Exp10(BFloat16 x) => ToBFloat16(MathF.Pow(10.0f, ToSingle(x)));
        public static BFloat16 ExpM1(BFloat16 x) => ToBFloat16(MathF.Exp(ToSingle(x)) - 1.0f);
        public static BFloat16 Exp2M1(BFloat16 x) => ToBFloat16(MathF.Pow(2.0f, ToSingle(x)) - 1.0f);
        public static BFloat16 Exp10M1(BFloat16 x) => ToBFloat16(MathF.Pow(10.0f, ToSingle(x)) - 1.0f);

        public static BFloat16 Log(BFloat16 x) => ToBFloat16(MathF.Log(ToSingle(x)));
        public static BFloat16 Log(BFloat16 x, BFloat16 newBase) => ToBFloat16(MathF.Log(ToSingle(x), ToSingle(newBase)));
        public static BFloat16 Log2(BFloat16 x) => ToBFloat16(MathF.Log2(ToSingle(x)));
        public static BFloat16 Log10(BFloat16 x) => ToBFloat16(MathF.Log10(ToSingle(x)));
        public static BFloat16 LogP1(BFloat16 x) => ToBFloat16(MathF.Log(1.0f + ToSingle(x)));
        public static BFloat16 Log2P1(BFloat16 x) => ToBFloat16(MathF.Log2(1.0f + ToSingle(x)));
        public static BFloat16 Log10P1(BFloat16 x) => ToBFloat16(MathF.Log10(1.0f + ToSingle(x)));

        public static BFloat16 Pow(BFloat16 x, BFloat16 y) => ToBFloat16(MathF.Pow(ToSingle(x), ToSingle(y)));

        public static BFloat16 Sin(BFloat16 x) => ToBFloat16(MathF.Sin(ToSingle(x)));
        public static BFloat16 Cos(BFloat16 x) => ToBFloat16(MathF.Cos(ToSingle(x)));
        public static BFloat16 Tan(BFloat16 x) => ToBFloat16(MathF.Tan(ToSingle(x)));
        public static BFloat16 Asin(BFloat16 x) => ToBFloat16(MathF.Asin(ToSingle(x)));
        public static BFloat16 Acos(BFloat16 x) => ToBFloat16(MathF.Acos(ToSingle(x)));
        public static BFloat16 Atan(BFloat16 x) => ToBFloat16(MathF.Atan(ToSingle(x)));
        public static BFloat16 Atan2(BFloat16 y, BFloat16 x) => ToBFloat16(MathF.Atan2(ToSingle(y), ToSingle(x)));

        public static BFloat16 Sinh(BFloat16 x) => ToBFloat16(MathF.Sinh(ToSingle(x)));
        public static BFloat16 Cosh(BFloat16 x) => ToBFloat16(MathF.Cosh(ToSingle(x)));
        public static BFloat16 Tanh(BFloat16 x) => ToBFloat16(MathF.Tanh(ToSingle(x)));
        public static BFloat16 Asinh(BFloat16 x) => ToBFloat16(MathF.Asinh(ToSingle(x)));
        public static BFloat16 Acosh(BFloat16 x) => ToBFloat16(MathF.Acosh(ToSingle(x)));
        public static BFloat16 Atanh(BFloat16 x) => ToBFloat16(MathF.Atanh(ToSingle(x)));

        public static (BFloat16 Sin, BFloat16 Cos) SinCos(BFloat16 x)
        {
            (float s, float c) = MathF.SinCos(ToSingle(x));
            return (ToBFloat16(s), ToBFloat16(c));
        }

        public static BFloat16 SinPi(BFloat16 x) => ToBFloat16(MathF.Sin(ToSingle(x) * MathF.PI));
        public static BFloat16 CosPi(BFloat16 x) => ToBFloat16(MathF.Cos(ToSingle(x) * MathF.PI));
        public static BFloat16 TanPi(BFloat16 x) => ToBFloat16(MathF.Tan(ToSingle(x) * MathF.PI));
        public static BFloat16 AsinPi(BFloat16 x) => ToBFloat16(MathF.Asin(ToSingle(x)) / MathF.PI);
        public static BFloat16 AcosPi(BFloat16 x) => ToBFloat16(MathF.Acos(ToSingle(x)) / MathF.PI);
        public static BFloat16 AtanPi(BFloat16 x) => ToBFloat16(MathF.Atan(ToSingle(x)) / MathF.PI);
        public static BFloat16 Atan2Pi(BFloat16 y, BFloat16 x) => ToBFloat16(MathF.Atan2(ToSingle(y), ToSingle(x)) / MathF.PI);

        public static BFloat16 Hypot(BFloat16 x, BFloat16 y) => ToBFloat16(MathF.Sqrt(ToSingle(x) * ToSingle(x) + ToSingle(y) * ToSingle(y)));

        public static BFloat16 RootN(BFloat16 x, int n)
        {
            if (n == 0) return NaN;
            float f = ToSingle(x);
            if (n == 2) return Sqrt(x);
            if (n == 3) return Cbrt(x);
            if (f < 0.0f && (n & 1) == 0) return NaN;
            float sign = f < 0.0f ? -1.0f : 1.0f;
            return ToBFloat16(sign * MathF.Pow(MathF.Abs(f), 1.0f / n));
        }

        public static BFloat16 ReciprocalEstimate(BFloat16 x) => ToBFloat16(1.0f / ToSingle(x));
        public static BFloat16 ReciprocalSqrtEstimate(BFloat16 x) => ToBFloat16(1.0f / MathF.Sqrt(ToSingle(x)));

        public static int ILogB(BFloat16 x) => MathF.ILogB(ToSingle(x));

        public static BFloat16 MinNumber(BFloat16 x, BFloat16 y)
        {
            if (IsNaN(x)) return y;
            if (IsNaN(y)) return x;
            return x.CompareTo(y) <= 0 ? x : y;
        }

        public static BFloat16 MaxNumber(BFloat16 x, BFloat16 y)
        {
            if (IsNaN(x)) return y;
            if (IsNaN(y)) return x;
            return x.CompareTo(y) >= 0 ? x : y;
        }

        public static BFloat16 MinMagnitudeNumber(BFloat16 x, BFloat16 y)
        {
            if (IsNaN(x)) return y;
            if (IsNaN(y)) return x;
            return MinMagnitude(x, y);
        }

        public static BFloat16 MaxMagnitudeNumber(BFloat16 x, BFloat16 y)
        {
            if (IsNaN(x)) return y;
            if (IsNaN(y)) return x;
            return MaxMagnitude(x, y);
        }

        public static BFloat16 Lerp(BFloat16 value1, BFloat16 value2, BFloat16 amount)
        {
            float v1 = ToSingle(value1);
            float v2 = ToSingle(value2);
            float t = ToSingle(amount);
            return ToBFloat16(v1 + (v2 - v1) * t);
        }

        public static BFloat16 DegreesToRadians(BFloat16 degrees) => ToBFloat16(ToSingle(degrees) * (MathF.PI / 180.0f));
        public static BFloat16 RadiansToDegrees(BFloat16 radians) => ToBFloat16(ToSingle(radians) * (180.0f / MathF.PI));

        // CreateChecked / CreateSaturating / CreateTruncating
        public static BFloat16 CreateChecked<TOther>(TOther value)
        {
            if (value is BFloat16 bf) return bf;
            if (value is float f) return ToBFloat16(f);
            if (value is double d) return ToBFloat16((float)d);
            if (value is decimal dec) return ToBFloat16((float)dec);
            if (value is Half h) return ToBFloat16((float)h);
            if (value is byte b) return ToBFloat16(b);
            if (value is sbyte sb) return ToBFloat16(sb);
            if (value is short s) return ToBFloat16(s);
            if (value is ushort us) return ToBFloat16(us);
            if (value is int i) return ToBFloat16(i);
            if (value is uint ui) return ToBFloat16(ui);
            if (value is long l) return ToBFloat16(l);
            if (value is ulong ul) return ToBFloat16(ul);
            if (value is char c) return ToBFloat16(c);
            if (value is nint ni) return ToBFloat16(ni);
            if (value is nuint nui) return ToBFloat16(nui);
            if (value is Int128 i128) return ToBFloat16((float)i128);
            if (value is UInt128 u128) return ToBFloat16((float)u128);
            throw new NotSupportedException();
        }

        public static BFloat16 CreateSaturating<TOther>(TOther value) => CreateChecked(value);
        public static BFloat16 CreateTruncating<TOther>(TOther value) => CreateChecked(value);

        // Unary operators
        public static BFloat16 operator +(BFloat16 value) => value;
        public static BFloat16 operator -(BFloat16 value) => new BFloat16((ushort)(value._value ^ SignMask));
        public static BFloat16 operator ++(BFloat16 value) => ToBFloat16(ToSingle(value) + 1.0f);
        public static BFloat16 operator --(BFloat16 value) => ToBFloat16(ToSingle(value) - 1.0f);

        // Binary arithmetic operators
        public static BFloat16 operator +(BFloat16 left, BFloat16 right) => ToBFloat16(ToSingle(left) + ToSingle(right));
        public static BFloat16 operator -(BFloat16 left, BFloat16 right) => ToBFloat16(ToSingle(left) - ToSingle(right));
        public static BFloat16 operator *(BFloat16 left, BFloat16 right) => ToBFloat16(ToSingle(left) * ToSingle(right));
        public static BFloat16 operator /(BFloat16 left, BFloat16 right) => ToBFloat16(ToSingle(left) / ToSingle(right));
        public static BFloat16 operator %(BFloat16 left, BFloat16 right) => ToBFloat16(ToSingle(left) % ToSingle(right));

        // Comparison operators
        public static bool operator ==(BFloat16 left, BFloat16 right) => left.Equals(right);
        public static bool operator !=(BFloat16 left, BFloat16 right) => !left.Equals(right);
        public static bool operator <(BFloat16 left, BFloat16 right) => !IsNaN(left) && !IsNaN(right) && left.CompareTo(right) < 0;
        public static bool operator >(BFloat16 left, BFloat16 right) => !IsNaN(left) && !IsNaN(right) && left.CompareTo(right) > 0;
        public static bool operator <=(BFloat16 left, BFloat16 right) => !IsNaN(left) && !IsNaN(right) && left.CompareTo(right) <= 0;
        public static bool operator >=(BFloat16 left, BFloat16 right) => !IsNaN(left) && !IsNaN(right) && left.CompareTo(right) >= 0;

        // Conversions from BFloat16
        public static explicit operator float(BFloat16 value) => ToSingle(value);
        public static explicit operator double(BFloat16 value) => ToSingle(value);
        public static explicit operator decimal(BFloat16 value) => (decimal)ToSingle(value);
        public static explicit operator Half(BFloat16 value) => (Half)ToSingle(value);
        public static explicit operator byte(BFloat16 value) => (byte)ToSingle(value);
        public static explicit operator sbyte(BFloat16 value) => (sbyte)ToSingle(value);
        public static explicit operator short(BFloat16 value) => (short)ToSingle(value);
        public static explicit operator ushort(BFloat16 value) => (ushort)ToSingle(value);
        public static explicit operator int(BFloat16 value) => (int)ToSingle(value);
        public static explicit operator uint(BFloat16 value) => (uint)ToSingle(value);
        public static explicit operator long(BFloat16 value) => (long)ToSingle(value);
        public static explicit operator ulong(BFloat16 value) => (ulong)ToSingle(value);
        public static explicit operator char(BFloat16 value) => (char)ToSingle(value);
        public static explicit operator nint(BFloat16 value) => (nint)ToSingle(value);
        public static explicit operator nuint(BFloat16 value) => (nuint)ToSingle(value);
        public static explicit operator Int128(BFloat16 value) => (Int128)ToSingle(value);
        public static explicit operator UInt128(BFloat16 value) => (UInt128)ToSingle(value);

        // Conversions to BFloat16
        public static explicit operator BFloat16(float value) => ToBFloat16(value);
        public static explicit operator BFloat16(double value) => ToBFloat16((float)value);
        public static explicit operator BFloat16(decimal value) => ToBFloat16((float)value);
        public static explicit operator BFloat16(Half value) => ToBFloat16((float)value);
        // byte/sbyte implicit conversions are in NumericsWave51Extra.cs
        public static explicit operator BFloat16(short value) => ToBFloat16(value);
        public static explicit operator BFloat16(ushort value) => ToBFloat16(value);
        public static explicit operator BFloat16(int value) => ToBFloat16(value);
        public static explicit operator BFloat16(uint value) => ToBFloat16(value);
        public static explicit operator BFloat16(long value) => ToBFloat16(value);
        public static explicit operator BFloat16(ulong value) => ToBFloat16(value);
        public static explicit operator BFloat16(char value) => ToBFloat16(value);
        public static explicit operator BFloat16(nint value) => ToBFloat16(value);
        public static explicit operator BFloat16(nuint value) => ToBFloat16(value);
        public static explicit operator BFloat16(Int128 value) => ToBFloat16((float)value);
        public static explicit operator BFloat16(UInt128 value) => ToBFloat16((float)value);
    }
}