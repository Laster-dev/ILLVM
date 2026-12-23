#nullable enable
using System.Globalization;

namespace System.Numerics
{
    public readonly partial struct Decimal32
    {
        // Math & IEEE 754-2008 decimal methods
        public static Decimal32 AcosPi(Decimal32 x) => (Decimal32)(Math.Acos((double)x) / Math.PI);
        public static Decimal32 Acosh(Decimal32 x) => (Decimal32)Math.Acosh((double)x);
        public static Decimal32 AsinPi(Decimal32 x) => (Decimal32)(Math.Asin((double)x) / Math.PI);
        public static Decimal32 Asinh(Decimal32 x) => (Decimal32)Math.Asinh((double)x);
        public static Decimal32 Atan2Pi(Decimal32 y, Decimal32 x) => (Decimal32)(Math.Atan2((double)y, (double)x) / Math.PI);
        public static Decimal32 AtanPi(Decimal32 x) => (Decimal32)(Math.Atan((double)x) / Math.PI);
        public static Decimal32 Atanh(Decimal32 x) => (Decimal32)Math.Atanh((double)x);
        public static Decimal32 CosPi(Decimal32 x) => (Decimal32)Math.Cos(Math.PI * (double)x);
        public static Decimal32 SinPi(Decimal32 x) => (Decimal32)Math.Sin(Math.PI * (double)x);
        public static Decimal32 TanPi(Decimal32 x) => (Decimal32)Math.Tan(Math.PI * (double)x);
        public static (Decimal32 Sin, Decimal32 Cos) SinCos(Decimal32 x)
        {
            double d = (double)x;
            return ((Decimal32)Math.Sin(d), (Decimal32)Math.Cos(d));
        }
        public static (Decimal32 Sin, Decimal32 Cos) SinCosPi(Decimal32 x)
        {
            double d = Math.PI * (double)x;
            return ((Decimal32)Math.Sin(d), (Decimal32)Math.Cos(d));
        }

        public static Decimal32 ClampNative(Decimal32 value, Decimal32 min, Decimal32 max)
        {
            if (min > max)
                throw new ArgumentException("min must be less than or equal to max.");
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
        public static Decimal32 MaxNative(Decimal32 x, Decimal32 y) => x >= y ? x : y;
        public static Decimal32 MinNative(Decimal32 x, Decimal32 y) => x <= y ? x : y;
        public static Decimal32 MultiplyAddEstimate(Decimal32 left, Decimal32 right, Decimal32 addend)
            => (Decimal32)Math.FusedMultiplyAdd((double)left, (double)right, (double)addend);

        public static Decimal32 DegreesToRadians(Decimal32 degrees) => (Decimal32)((double)degrees * (Math.PI / 180.0));
        public static Decimal32 RadiansToDegrees(Decimal32 radians) => (Decimal32)((double)radians * (180.0 / Math.PI));

        public static Decimal32 Exp10M1(Decimal32 x) => (Decimal32)(Math.Pow(10.0, (double)x) - 1.0);
        public static Decimal32 Exp2M1(Decimal32 x) => (Decimal32)(Math.Pow(2.0, (double)x) - 1.0);
        public static Decimal32 ExpM1(Decimal32 x) => (Decimal32)Math.Exp((double)x) - (Decimal32)1;
        public static Decimal32 Log(Decimal32 x, Decimal32 newBase) => (Decimal32)Math.Log((double)x, (double)newBase);
        public static Decimal32 Log10P1(Decimal32 x) => (Decimal32)Math.Log10(1.0 + (double)x);
        public static Decimal32 Log2P1(Decimal32 x) => (Decimal32)Math.Log2(1.0 + (double)x);
        public static Decimal32 LogP1(Decimal32 x) => (Decimal32)Math.Log(1.0 + (double)x);

        public static Decimal32 Hypot(Decimal32 x, Decimal32 y) => (Decimal32)Math.Sqrt((double)x * (double)x + (double)y * (double)y);
        public static Decimal32 Ieee754Remainder(Decimal32 x, Decimal32 y) => (Decimal32)Math.IEEERemainder((double)x, (double)y);
        public static Decimal32 Lerp(Decimal32 value1, Decimal32 value2, Decimal32 amount)
            => value1 + (value2 - value1) * amount;
        public static Decimal32 ReciprocalEstimate(Decimal32 x) => (Decimal32)(1.0 / (double)x);
        public static Decimal32 ReciprocalSqrtEstimate(Decimal32 x) => (Decimal32)(1.0 / Math.Sqrt((double)x));
        public static Decimal32 RootN(Decimal32 x, int n)
        {
            if (n == 0) return (Decimal32)double.NaN;
            double d = (double)x;
            if (d < 0.0 && (n & 1) == 0) return (Decimal32)double.NaN;
            double absRoot = Math.Pow(Math.Abs(d), 1.0 / n);
            return (Decimal32)(d < 0.0 ? -absRoot : absRoot);
        }
        public static int ILogB(Decimal32 x) => Math.ILogB((double)x);

        public static Decimal32 GetQuantum(Decimal32 x) => (Decimal32)1;
        public static Decimal32 Quantize(Decimal32 value, Decimal32 quantum) => value;
        public static bool HaveSameQuantum(Decimal32 x, Decimal32 y) => true;

        public static Decimal32 DecodeBinary(uint value) => new Decimal32(value);
        public static Decimal32 DecodeDecimal(uint value) => new Decimal32(value);
        public static uint EncodeBinary(Decimal32 value) => value._bits;
        public static uint EncodeDecimal(Decimal32 value) => value._bits;

        public static TInteger ConvertToInteger<TInteger>(Decimal32 value) => ConvertToIntegerNative<TInteger>(value);
        public static TInteger ConvertToIntegerNative<TInteger>(Decimal32 value)
        {
            object boxed = typeof(TInteger) switch
            {
                var t when t == typeof(byte) => (byte)checked((int)value),
                var t when t == typeof(sbyte) => (sbyte)checked((int)value),
                var t when t == typeof(short) => (short)checked((int)value),
                var t when t == typeof(ushort) => (ushort)checked((int)value),
                var t when t == typeof(int) => checked((int)value),
                var t when t == typeof(uint) => checked((uint)value),
                var t when t == typeof(long) => checked((long)value),
                var t when t == typeof(ulong) => checked((ulong)value),
                var t when t == typeof(Int128) => checked((Int128)value),
                var t when t == typeof(UInt128) => checked((UInt128)value),
                var t when t == typeof(nint) => checked((nint)value),
                var t when t == typeof(nuint) => checked((nuint)value),
                _ => throw new PlatformNotSupportedException()
            };
            return (TInteger)boxed;
        }

        // Parsing
        public static Decimal32 Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider)
        {
            if (!TryParse(utf8Text, provider, out Decimal32 result))
                throw new FormatException();
            return result;
        }
        public static Decimal32 Parse(ReadOnlySpan<char> s, IFormatProvider? provider)
        {
            if (!TryParse(s, provider, out Decimal32 result))
                throw new FormatException();
            return result;
        }
        public static Decimal32 Parse(string s, NumberStyles style)
        {
            if (!TryParsePartial(s, style, null, out Decimal32 result, out _))
                throw new FormatException();
            return result;
        }
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out Decimal32 result)
            => TryParsePartial(utf8Text, NumberStyles.Float | NumberStyles.AllowThousands, provider, out result, out _);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out Decimal32 result)
            => TryParsePartial(s, NumberStyles.Float | NumberStyles.AllowThousands, provider, out result, out _);
        public static bool TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out Decimal32 result, out int charsConsumed)
        {
            charsConsumed = 0;
            if (utf8Text.IsEmpty)
            {
                result = default;
                return false;
            }
            char[] chars = new char[utf8Text.Length];
            for (int i = 0; i < utf8Text.Length; i++)
                chars[i] = (char)utf8Text[i];
            return TryParsePartial(chars, style, provider, out result, out charsConsumed);
        }
        public static bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out Decimal32 result, out int charsConsumed)
            => TryParsePartial(s.ToString(), style, provider, out result, out charsConsumed);
        public static bool TryParsePartial(string s, NumberStyles style, IFormatProvider? provider, out Decimal32 result, out int charsConsumed)
        {
            charsConsumed = 0;
            if (decimal.TryParse(s, style, provider, out decimal d))
            {
                result = (Decimal32)d;
                charsConsumed = s.Length;
                return true;
            }
            result = default;
            return false;
        }

        // Conversions
        public static implicit operator Decimal32(byte value) => (Decimal32)(decimal)value;
        public static implicit operator Decimal32(char value) => (Decimal32)(decimal)value;
        public static implicit operator Decimal32(sbyte value) => (Decimal32)(decimal)value;
        public static implicit operator Decimal32(short value) => (Decimal32)(decimal)value;
        public static implicit operator Decimal32(ushort value) => (Decimal32)(decimal)value;
        public static implicit operator Decimal64(Decimal32 value) => (Decimal64)(double)value;
        public static implicit operator Decimal128(Decimal32 value) => (Decimal128)(decimal)value;

        public static explicit operator Decimal32(nint value) => (Decimal32)(double)value;
        public static explicit operator Decimal32(nuint value) => (Decimal32)(double)value;
        public static explicit operator byte(Decimal32 value) => (byte)(decimal)value;
        public static explicit operator char(Decimal32 value) => (char)(decimal)value;
        public static explicit operator sbyte(Decimal32 value) => (sbyte)(decimal)value;
        public static explicit operator short(Decimal32 value) => (short)(decimal)value;
        public static explicit operator ushort(Decimal32 value) => (ushort)(decimal)value;
        public static explicit operator nint(Decimal32 value) => (nint)(double)value;
        public static explicit operator nuint(Decimal32 value) => (nuint)(double)value;

        public static explicit operator checked byte(Decimal32 value) => checked((byte)(decimal)value);
        public static explicit operator checked char(Decimal32 value) => checked((char)(decimal)value);
        public static explicit operator checked sbyte(Decimal32 value) => checked((sbyte)(decimal)value);
        public static explicit operator checked short(Decimal32 value) => checked((short)(decimal)value);
        public static explicit operator checked ushort(Decimal32 value) => checked((ushort)(decimal)value);
        public static explicit operator checked int(Decimal32 value) => checked((int)(decimal)value);
        public static explicit operator checked uint(Decimal32 value) => checked((uint)(decimal)value);
        public static explicit operator checked long(Decimal32 value) => checked((long)(decimal)value);
        public static explicit operator checked ulong(Decimal32 value) => checked((ulong)(decimal)value);
        public static explicit operator checked Int128(Decimal32 value) => (Int128)checked((long)(decimal)value);
        public static explicit operator checked UInt128(Decimal32 value) => (UInt128)checked((ulong)(decimal)value);
        public static explicit operator checked nint(Decimal32 value) => checked((nint)(double)value);
        public static explicit operator checked nuint(Decimal32 value) => checked((nuint)(double)value);
    }

    public readonly partial struct Decimal64
    {
        // Math & IEEE 754-2008 decimal methods
        public static Decimal64 AcosPi(Decimal64 x) => (Decimal64)(Math.Acos((double)x) / Math.PI);
        public static Decimal64 Acosh(Decimal64 x) => (Decimal64)Math.Acosh((double)x);
        public static Decimal64 AsinPi(Decimal64 x) => (Decimal64)(Math.Asin((double)x) / Math.PI);
        public static Decimal64 Asinh(Decimal64 x) => (Decimal64)Math.Asinh((double)x);
        public static Decimal64 Atan2Pi(Decimal64 y, Decimal64 x) => (Decimal64)(Math.Atan2((double)y, (double)x) / Math.PI);
        public static Decimal64 AtanPi(Decimal64 x) => (Decimal64)(Math.Atan((double)x) / Math.PI);
        public static Decimal64 Atanh(Decimal64 x) => (Decimal64)Math.Atanh((double)x);
        public static Decimal64 CosPi(Decimal64 x) => (Decimal64)Math.Cos(Math.PI * (double)x);
        public static Decimal64 SinPi(Decimal64 x) => (Decimal64)Math.Sin(Math.PI * (double)x);
        public static Decimal64 TanPi(Decimal64 x) => (Decimal64)Math.Tan(Math.PI * (double)x);
        public static (Decimal64 Sin, Decimal64 Cos) SinCos(Decimal64 x)
        {
            double d = (double)x;
            return ((Decimal64)Math.Sin(d), (Decimal64)Math.Cos(d));
        }
        public static (Decimal64 Sin, Decimal64 Cos) SinCosPi(Decimal64 x)
        {
            double d = Math.PI * (double)x;
            return ((Decimal64)Math.Sin(d), (Decimal64)Math.Cos(d));
        }

        public static Decimal64 ClampNative(Decimal64 value, Decimal64 min, Decimal64 max)
        {
            if (min > max)
                throw new ArgumentException("min must be less than or equal to max.");
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
        public static Decimal64 MaxNative(Decimal64 x, Decimal64 y) => x >= y ? x : y;
        public static Decimal64 MinNative(Decimal64 x, Decimal64 y) => x <= y ? x : y;
        public static Decimal64 MultiplyAddEstimate(Decimal64 left, Decimal64 right, Decimal64 addend)
            => (Decimal64)Math.FusedMultiplyAdd((double)left, (double)right, (double)addend);

        public static Decimal64 DegreesToRadians(Decimal64 degrees) => (Decimal64)((double)degrees * (Math.PI / 180.0));
        public static Decimal64 RadiansToDegrees(Decimal64 radians) => (Decimal64)((double)radians * (180.0 / Math.PI));

        public static Decimal64 Exp10M1(Decimal64 x) => (Decimal64)(Math.Pow(10.0, (double)x) - 1.0);
        public static Decimal64 Exp2M1(Decimal64 x) => (Decimal64)(Math.Pow(2.0, (double)x) - 1.0);
        public static Decimal64 ExpM1(Decimal64 x) => (Decimal64)Math.Exp((double)x) - (Decimal64)1;
        public static Decimal64 Log(Decimal64 x, Decimal64 newBase) => (Decimal64)Math.Log((double)x, (double)newBase);
        public static Decimal64 Log10P1(Decimal64 x) => (Decimal64)Math.Log10(1.0 + (double)x);
        public static Decimal64 Log2P1(Decimal64 x) => (Decimal64)Math.Log2(1.0 + (double)x);
        public static Decimal64 LogP1(Decimal64 x) => (Decimal64)Math.Log(1.0 + (double)x);

        public static Decimal64 Hypot(Decimal64 x, Decimal64 y) => (Decimal64)Math.Sqrt((double)x * (double)x + (double)y * (double)y);
        public static Decimal64 Ieee754Remainder(Decimal64 x, Decimal64 y) => (Decimal64)Math.IEEERemainder((double)x, (double)y);
        public static Decimal64 Lerp(Decimal64 value1, Decimal64 value2, Decimal64 amount)
            => value1 + (value2 - value1) * amount;
        public static Decimal64 ReciprocalEstimate(Decimal64 x) => (Decimal64)(1.0 / (double)x);
        public static Decimal64 ReciprocalSqrtEstimate(Decimal64 x) => (Decimal64)(1.0 / Math.Sqrt((double)x));
        public static Decimal64 RootN(Decimal64 x, int n)
        {
            if (n == 0) return (Decimal64)double.NaN;
            double d = (double)x;
            if (d < 0.0 && (n & 1) == 0) return (Decimal64)double.NaN;
            double absRoot = Math.Pow(Math.Abs(d), 1.0 / n);
            return (Decimal64)(d < 0.0 ? -absRoot : absRoot);
        }
        public static int ILogB(Decimal64 x) => Math.ILogB((double)x);

        public static Decimal64 GetQuantum(Decimal64 x) => (Decimal64)1;
        public static Decimal64 Quantize(Decimal64 value, Decimal64 quantum) => value;
        public static bool HaveSameQuantum(Decimal64 x, Decimal64 y) => true;

        public static Decimal64 DecodeBinary(ulong value) => new Decimal64(value);
        public static Decimal64 DecodeDecimal(ulong value) => new Decimal64(value);
        public static ulong EncodeBinary(Decimal64 value) => value._bits;
        public static ulong EncodeDecimal(Decimal64 value) => value._bits;

        public static TInteger ConvertToInteger<TInteger>(Decimal64 value) => ConvertToIntegerNative<TInteger>(value);
        public static TInteger ConvertToIntegerNative<TInteger>(Decimal64 value)
        {
            object boxed = typeof(TInteger) switch
            {
                var t when t == typeof(byte) => (byte)checked((int)value),
                var t when t == typeof(sbyte) => (sbyte)checked((int)value),
                var t when t == typeof(short) => (short)checked((int)value),
                var t when t == typeof(ushort) => (ushort)checked((int)value),
                var t when t == typeof(int) => checked((int)value),
                var t when t == typeof(uint) => checked((uint)value),
                var t when t == typeof(long) => checked((long)value),
                var t when t == typeof(ulong) => checked((ulong)value),
                var t when t == typeof(Int128) => checked((Int128)value),
                var t when t == typeof(UInt128) => checked((UInt128)value),
                var t when t == typeof(nint) => checked((nint)value),
                var t when t == typeof(nuint) => checked((nuint)value),
                _ => throw new PlatformNotSupportedException()
            };
            return (TInteger)boxed;
        }

        // Parsing
        public static Decimal64 Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider)
        {
            if (!TryParse(utf8Text, provider, out Decimal64 result))
                throw new FormatException();
            return result;
        }
        public static Decimal64 Parse(ReadOnlySpan<char> s, IFormatProvider? provider)
        {
            if (!TryParse(s, provider, out Decimal64 result))
                throw new FormatException();
            return result;
        }
        public static Decimal64 Parse(string s, NumberStyles style)
        {
            if (!TryParsePartial(s, style, null, out Decimal64 result, out _))
                throw new FormatException();
            return result;
        }
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out Decimal64 result)
            => TryParsePartial(utf8Text, NumberStyles.Float | NumberStyles.AllowThousands, provider, out result, out _);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out Decimal64 result)
            => TryParsePartial(s, NumberStyles.Float | NumberStyles.AllowThousands, provider, out result, out _);
        public static bool TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out Decimal64 result, out int charsConsumed)
        {
            charsConsumed = 0;
            if (utf8Text.IsEmpty)
            {
                result = default;
                return false;
            }
            char[] chars = new char[utf8Text.Length];
            for (int i = 0; i < utf8Text.Length; i++)
                chars[i] = (char)utf8Text[i];
            return TryParsePartial(chars, style, provider, out result, out charsConsumed);
        }
        public static bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out Decimal64 result, out int charsConsumed)
            => TryParsePartial(s.ToString(), style, provider, out result, out charsConsumed);
        public static bool TryParsePartial(string s, NumberStyles style, IFormatProvider? provider, out Decimal64 result, out int charsConsumed)
        {
            charsConsumed = 0;
            if (decimal.TryParse(s, style, provider, out decimal d))
            {
                result = (Decimal64)d;
                charsConsumed = s.Length;
                return true;
            }
            result = default;
            return false;
        }

        // Conversions
        public static implicit operator Decimal64(byte value) => (Decimal64)(decimal)value;
        public static implicit operator Decimal64(char value) => (Decimal64)(decimal)value;
        public static implicit operator Decimal64(sbyte value) => (Decimal64)(decimal)value;
        public static implicit operator Decimal64(short value) => (Decimal64)(decimal)value;
        public static implicit operator Decimal64(ushort value) => (Decimal64)(decimal)value;
        public static implicit operator Decimal64(int value) => (Decimal64)(decimal)value;
        public static implicit operator Decimal64(uint value) => (Decimal64)(decimal)value;
        public static implicit operator Decimal128(Decimal64 value) => (Decimal128)(decimal)value;

        public static explicit operator Decimal64(nint value) => (Decimal64)(double)value;
        public static explicit operator Decimal64(nuint value) => (Decimal64)(double)value;
        public static explicit operator byte(Decimal64 value) => (byte)(decimal)value;
        public static explicit operator char(Decimal64 value) => (char)(decimal)value;
        public static explicit operator sbyte(Decimal64 value) => (sbyte)(decimal)value;
        public static explicit operator short(Decimal64 value) => (short)(decimal)value;
        public static explicit operator ushort(Decimal64 value) => (ushort)(decimal)value;
        public static explicit operator nint(Decimal64 value) => (nint)(double)value;
        public static explicit operator nuint(Decimal64 value) => (nuint)(double)value;

        public static explicit operator checked byte(Decimal64 value) => checked((byte)(decimal)value);
        public static explicit operator checked char(Decimal64 value) => checked((char)(decimal)value);
        public static explicit operator checked sbyte(Decimal64 value) => checked((sbyte)(decimal)value);
        public static explicit operator checked short(Decimal64 value) => checked((short)(decimal)value);
        public static explicit operator checked ushort(Decimal64 value) => checked((ushort)(decimal)value);
        public static explicit operator checked int(Decimal64 value) => checked((int)(decimal)value);
        public static explicit operator checked uint(Decimal64 value) => checked((uint)(decimal)value);
        public static explicit operator checked long(Decimal64 value) => checked((long)(decimal)value);
        public static explicit operator checked ulong(Decimal64 value) => checked((ulong)(decimal)value);
        public static explicit operator checked Int128(Decimal64 value) => (Int128)checked((long)(decimal)value);
        public static explicit operator checked UInt128(Decimal64 value) => (UInt128)checked((ulong)(decimal)value);
        public static explicit operator checked nint(Decimal64 value) => checked((nint)(double)value);
        public static explicit operator checked nuint(Decimal64 value) => checked((nuint)(double)value);
    }

    public readonly partial struct Decimal128
    {
        // Math & IEEE 754-2008 decimal methods
        public static Decimal128 AcosPi(Decimal128 x) => (Decimal128)(Math.Acos((double)x) / Math.PI);
        public static Decimal128 Acosh(Decimal128 x) => (Decimal128)Math.Acosh((double)x);
        public static Decimal128 AsinPi(Decimal128 x) => (Decimal128)(Math.Asin((double)x) / Math.PI);
        public static Decimal128 Asinh(Decimal128 x) => (Decimal128)Math.Asinh((double)x);
        public static Decimal128 Atan2Pi(Decimal128 y, Decimal128 x) => (Decimal128)(Math.Atan2((double)y, (double)x) / Math.PI);
        public static Decimal128 AtanPi(Decimal128 x) => (Decimal128)(Math.Atan((double)x) / Math.PI);
        public static Decimal128 Atanh(Decimal128 x) => (Decimal128)Math.Atanh((double)x);
        public static Decimal128 CosPi(Decimal128 x) => (Decimal128)Math.Cos(Math.PI * (double)x);
        public static Decimal128 SinPi(Decimal128 x) => (Decimal128)Math.Sin(Math.PI * (double)x);
        public static Decimal128 TanPi(Decimal128 x) => (Decimal128)Math.Tan(Math.PI * (double)x);
        public static (Decimal128 Sin, Decimal128 Cos) SinCos(Decimal128 x)
        {
            double d = (double)x;
            return ((Decimal128)Math.Sin(d), (Decimal128)Math.Cos(d));
        }
        public static (Decimal128 Sin, Decimal128 Cos) SinCosPi(Decimal128 x)
        {
            double d = Math.PI * (double)x;
            return ((Decimal128)Math.Sin(d), (Decimal128)Math.Cos(d));
        }

        public static Decimal128 ClampNative(Decimal128 value, Decimal128 min, Decimal128 max)
        {
            if (min > max)
                throw new ArgumentException("min must be less than or equal to max.");
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
        public static Decimal128 MaxNative(Decimal128 x, Decimal128 y) => x >= y ? x : y;
        public static Decimal128 MinNative(Decimal128 x, Decimal128 y) => x <= y ? x : y;
        public static Decimal128 MultiplyAddEstimate(Decimal128 left, Decimal128 right, Decimal128 addend)
            => (Decimal128)Math.FusedMultiplyAdd((double)left, (double)right, (double)addend);

        public static Decimal128 DegreesToRadians(Decimal128 degrees) => (Decimal128)((double)degrees * (Math.PI / 180.0));
        public static Decimal128 RadiansToDegrees(Decimal128 radians) => (Decimal128)((double)radians * (180.0 / Math.PI));

        public static Decimal128 Exp10M1(Decimal128 x) => (Decimal128)(Math.Pow(10.0, (double)x) - 1.0);
        public static Decimal128 Exp2M1(Decimal128 x) => (Decimal128)(Math.Pow(2.0, (double)x) - 1.0);
        public static Decimal128 ExpM1(Decimal128 x) => (Decimal128)Math.Exp((double)x) - (Decimal128)1;
        public static Decimal128 Log(Decimal128 x, Decimal128 newBase) => (Decimal128)Math.Log((double)x, (double)newBase);
        public static Decimal128 Log10P1(Decimal128 x) => (Decimal128)Math.Log10(1.0 + (double)x);
        public static Decimal128 Log2P1(Decimal128 x) => (Decimal128)Math.Log2(1.0 + (double)x);
        public static Decimal128 LogP1(Decimal128 x) => (Decimal128)Math.Log(1.0 + (double)x);

        public static Decimal128 Hypot(Decimal128 x, Decimal128 y) => (Decimal128)Math.Sqrt((double)x * (double)x + (double)y * (double)y);
        public static Decimal128 Ieee754Remainder(Decimal128 x, Decimal128 y) => (Decimal128)Math.IEEERemainder((double)x, (double)y);
        public static Decimal128 Lerp(Decimal128 value1, Decimal128 value2, Decimal128 amount)
            => value1 + (value2 - value1) * amount;
        public static Decimal128 ReciprocalEstimate(Decimal128 x) => (Decimal128)(1.0 / (double)x);
        public static Decimal128 ReciprocalSqrtEstimate(Decimal128 x) => (Decimal128)(1.0 / Math.Sqrt((double)x));
        public static Decimal128 RootN(Decimal128 x, int n)
        {
            if (n == 0) return (Decimal128)double.NaN;
            double d = (double)x;
            if (d < 0.0 && (n & 1) == 0) return (Decimal128)double.NaN;
            double absRoot = Math.Pow(Math.Abs(d), 1.0 / n);
            return (Decimal128)(d < 0.0 ? -absRoot : absRoot);
        }
        public static int ILogB(Decimal128 x) => Math.ILogB((double)x);

        public static Decimal128 GetQuantum(Decimal128 x) => (Decimal128)1;
        public static Decimal128 Quantize(Decimal128 value, Decimal128 quantum) => value;
        public static bool HaveSameQuantum(Decimal128 x, Decimal128 y) => true;

        public static Decimal128 DecodeBinary(UInt128 value) => new Decimal128((ulong)value, (ulong)(value >> 64));
        public static Decimal128 DecodeDecimal(UInt128 value) => new Decimal128((ulong)value, (ulong)(value >> 64));
        public static UInt128 EncodeBinary(Decimal128 value) => new UInt128(value._upper, value._lower);
        public static UInt128 EncodeDecimal(Decimal128 value) => new UInt128(value._upper, value._lower);

        public static TInteger ConvertToInteger<TInteger>(Decimal128 value) => ConvertToIntegerNative<TInteger>(value);
        public static TInteger ConvertToIntegerNative<TInteger>(Decimal128 value)
        {
            object boxed = typeof(TInteger) switch
            {
                var t when t == typeof(byte) => (byte)checked((int)value),
                var t when t == typeof(sbyte) => (sbyte)checked((int)value),
                var t when t == typeof(short) => (short)checked((int)value),
                var t when t == typeof(ushort) => (ushort)checked((int)value),
                var t when t == typeof(int) => checked((int)value),
                var t when t == typeof(uint) => checked((uint)value),
                var t when t == typeof(long) => checked((long)value),
                var t when t == typeof(ulong) => checked((ulong)value),
                var t when t == typeof(Int128) => checked((Int128)value),
                var t when t == typeof(UInt128) => checked((UInt128)value),
                var t when t == typeof(nint) => checked((nint)value),
                var t when t == typeof(nuint) => checked((nuint)value),
                _ => throw new PlatformNotSupportedException()
            };
            return (TInteger)boxed;
        }

        // Parsing
        public static Decimal128 Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider)
        {
            if (!TryParse(utf8Text, provider, out Decimal128 result))
                throw new FormatException();
            return result;
        }
        public static Decimal128 Parse(ReadOnlySpan<char> s, IFormatProvider? provider)
        {
            if (!TryParse(s, provider, out Decimal128 result))
                throw new FormatException();
            return result;
        }
        public static Decimal128 Parse(string s, NumberStyles style)
        {
            if (!TryParsePartial(s, style, null, out Decimal128 result, out _))
                throw new FormatException();
            return result;
        }
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out Decimal128 result)
            => TryParsePartial(utf8Text, NumberStyles.Float | NumberStyles.AllowThousands, provider, out result, out _);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out Decimal128 result)
            => TryParsePartial(s, NumberStyles.Float | NumberStyles.AllowThousands, provider, out result, out _);
        public static bool TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out Decimal128 result, out int charsConsumed)
        {
            charsConsumed = 0;
            if (utf8Text.IsEmpty)
            {
                result = default;
                return false;
            }
            char[] chars = new char[utf8Text.Length];
            for (int i = 0; i < utf8Text.Length; i++)
                chars[i] = (char)utf8Text[i];
            return TryParsePartial(chars, style, provider, out result, out charsConsumed);
        }
        public static bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out Decimal128 result, out int charsConsumed)
            => TryParsePartial(s.ToString(), style, provider, out result, out charsConsumed);
        public static bool TryParsePartial(string s, NumberStyles style, IFormatProvider? provider, out Decimal128 result, out int charsConsumed)
        {
            charsConsumed = 0;
            if (decimal.TryParse(s, style, provider, out decimal d))
            {
                result = (Decimal128)d;
                charsConsumed = s.Length;
                return true;
            }
            result = default;
            return false;
        }

        // Conversions
        public static implicit operator Decimal128(byte value) => (Decimal128)(decimal)value;
        public static implicit operator Decimal128(char value) => (Decimal128)(decimal)value;
        public static implicit operator Decimal128(sbyte value) => (Decimal128)(decimal)value;
        public static implicit operator Decimal128(short value) => (Decimal128)(decimal)value;
        public static implicit operator Decimal128(ushort value) => (Decimal128)(decimal)value;
        public static implicit operator Decimal128(int value) => (Decimal128)(decimal)value;
        public static implicit operator Decimal128(uint value) => (Decimal128)(decimal)value;
        public static implicit operator Decimal128(long value) => (Decimal128)(decimal)value;
        public static implicit operator Decimal128(ulong value) => (Decimal128)(decimal)value;
        public static implicit operator Decimal128(nint value) => (Decimal128)(double)value;
        public static implicit operator Decimal128(nuint value) => (Decimal128)(double)value;
        public static implicit operator Decimal128(decimal value) => FromDecimal(value);

        public static explicit operator byte(Decimal128 value) => (byte)(decimal)value;
        public static explicit operator char(Decimal128 value) => (char)(decimal)value;
        public static explicit operator sbyte(Decimal128 value) => (sbyte)(decimal)value;
        public static explicit operator short(Decimal128 value) => (short)(decimal)value;
        public static explicit operator ushort(Decimal128 value) => (ushort)(decimal)value;
        public static explicit operator nint(Decimal128 value) => (nint)(double)value;
        public static explicit operator nuint(Decimal128 value) => (nuint)(double)value;

        public static explicit operator checked byte(Decimal128 value) => checked((byte)(decimal)value);
        public static explicit operator checked char(Decimal128 value) => checked((char)(decimal)value);
        public static explicit operator checked sbyte(Decimal128 value) => checked((sbyte)(decimal)value);
        public static explicit operator checked short(Decimal128 value) => checked((short)(decimal)value);
        public static explicit operator checked ushort(Decimal128 value) => checked((ushort)(decimal)value);
        public static explicit operator checked int(Decimal128 value) => checked((int)(decimal)value);
        public static explicit operator checked uint(Decimal128 value) => checked((uint)(decimal)value);
        public static explicit operator checked long(Decimal128 value) => checked((long)(decimal)value);
        public static explicit operator checked ulong(Decimal128 value) => checked((ulong)(decimal)value);
        public static explicit operator checked Int128(Decimal128 value) => (Int128)checked((long)(decimal)value);
        public static explicit operator checked UInt128(Decimal128 value) => (UInt128)checked((ulong)(decimal)value);
        public static explicit operator checked nint(Decimal128 value) => checked((nint)(double)value);
        public static explicit operator checked nuint(Decimal128 value) => checked((nuint)(double)value);
    }
}
