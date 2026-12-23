#nullable enable

using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace System
{
    public partial struct Half
    {
        public static Half ClampNative(Half value, Half min, Half max)
        {
            if (min > max)
            {
                throw new ArgumentException("min must be less than or equal to max.");
            }

            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        public static Half Ieee754Remainder(Half left, Half right)
        {
            return (Half)((float)left % (float)right);
        }

        public static Half MaxNative(Half x, Half y)
        {
            if (IsNaN(x)) return x;
            if (IsNaN(y)) return y;
            return x >= y ? x : y;
        }

        public static Half MinNative(Half x, Half y)
        {
            if (IsNaN(x)) return x;
            if (IsNaN(y)) return y;
            return x <= y ? x : y;
        }

        public static Half MultiplyAddEstimate(Half left, Half right, Half addend)
        {
            return (Half)((float)left * (float)right + (float)addend);
        }

        public static (Half Sin, Half Cos) SinCosPi(Half x)
        {
            float xf = (float)x;
            float piX = xf * MathF.PI;
            return ((Half)MathF.Sin(piX), (Half)MathF.Cos(piX));
        }

        public static bool IsPow2(Half value)
        {
            ushort bits = BitConverter.HalfToUInt16Bits(value);
            uint exp = (uint)((bits >> 10) & 0x1Fu);
            uint mant = (uint)(bits & 0x03FFu);
            return (bits & 0x8000u) == 0 && exp != 0 && exp != 0x1Fu && mant == 0;
        }

        public static implicit operator Half(byte value) => (Half)(float)value;
        public static implicit operator Half(sbyte value) => (Half)(float)value;

        public static explicit operator Int128(Half value) => (Int128)(decimal)(float)value;
        public static explicit operator UInt128(Half value) => (UInt128)(decimal)(float)value;

        public static explicit operator checked byte(Half value) => checked((byte)(float)value);
        public static explicit operator checked char(Half value) => checked((char)(float)value);
        public static explicit operator checked sbyte(Half value) => checked((sbyte)(float)value);
        public static explicit operator checked short(Half value) => checked((short)(float)value);
        public static explicit operator checked ushort(Half value) => checked((ushort)(float)value);
        public static explicit operator checked int(Half value) => checked((int)(float)value);
        public static explicit operator checked uint(Half value) => checked((uint)(float)value);
        public static explicit operator checked long(Half value) => checked((long)(float)value);
        public static explicit operator checked ulong(Half value) => checked((ulong)(float)value);
        public static explicit operator checked Int128(Half value) => checked((Int128)(float)value);
        public static explicit operator checked UInt128(Half value) => checked((UInt128)(float)value);
        public static explicit operator checked nint(Half value) => checked((nint)(float)value);
        public static explicit operator checked nuint(Half value) => checked((nuint)(float)value);

        public static TInteger ConvertToInteger<TInteger>(Half value)
            where TInteger : IBinaryInteger<TInteger>
        {
            float f = (float)value;
            if (typeof(TInteger) == typeof(int)) return (TInteger)(object)(int)f;
            if (typeof(TInteger) == typeof(uint)) return (TInteger)(object)(uint)f;
            if (typeof(TInteger) == typeof(long)) return (TInteger)(object)(long)f;
            if (typeof(TInteger) == typeof(ulong)) return (TInteger)(object)(ulong)f;
            if (typeof(TInteger) == typeof(short)) return (TInteger)(object)(short)f;
            if (typeof(TInteger) == typeof(ushort)) return (TInteger)(object)(ushort)f;
            if (typeof(TInteger) == typeof(byte)) return (TInteger)(object)(byte)f;
            if (typeof(TInteger) == typeof(sbyte)) return (TInteger)(object)(sbyte)f;
            if (typeof(TInteger) == typeof(nint)) return (TInteger)(object)(nint)f;
            if (typeof(TInteger) == typeof(nuint)) return (TInteger)(object)(nuint)f;
            if (typeof(TInteger) == typeof(Int128)) return (TInteger)(object)(Int128)f;
            if (typeof(TInteger) == typeof(UInt128)) return (TInteger)(object)(UInt128)f;
            throw new NotSupportedException();
        }

        public static TInteger ConvertToIntegerNative<TInteger>(Half value)
            where TInteger : IBinaryInteger<TInteger>
            => ConvertToInteger<TInteger>(value);

        public static bool TryParsePartial(ReadOnlySpan<byte> source, out Half result, out int charsConsumed)
            => TryParsePartial(source, NumberStyles.Float | NumberStyles.AllowThousands, null, out result, out charsConsumed);

        public static bool TryParsePartial(ReadOnlySpan<byte> source, NumberStyles style, IFormatProvider? provider, out Half result, out int charsConsumed)
        {
            charsConsumed = 0;
            if (source.IsEmpty)
            {
                result = default;
                return false;
            }

            int len = 0;
            while (len < source.Length && !char.IsWhiteSpace((char)source[len]))
            {
                len++;
            }

            if (len == 0)
            {
                result = default;
                return false;
            }

            char[] chars = new char[len];
            for (int i = 0; i < len; i++)
            {
                chars[i] = (char)source[i];
            }

            if (TryParse(new ReadOnlySpan<char>(chars), style, provider, out result))
            {
                charsConsumed = len;
                return true;
            }

            result = default;
            return false;
        }

        public static bool TryParsePartial(ReadOnlySpan<char> source, out Half result, out int charsConsumed)
            => TryParsePartial(source, NumberStyles.Float | NumberStyles.AllowThousands, null, out result, out charsConsumed);

        public static bool TryParsePartial(ReadOnlySpan<char> source, NumberStyles style, IFormatProvider? provider, out Half result, out int charsConsumed)
        {
            charsConsumed = 0;
            int end = 0;
            while (end < source.Length && (char.IsDigit(source[end]) || source[end] is '.' or '+' or '-' or 'e' or 'E'))
            {
                end++;
            }

            if (end > 0 && TryParse(source.Slice(0, end), style, provider, out result))
            {
                charsConsumed = end;
                return true;
            }

            result = default;
            return false;
        }

        public static bool TryParsePartial(string? source, out Half result, out int charsConsumed)
            => TryParsePartial(source.AsSpan(), out result, out charsConsumed);
    }

    public partial struct UInt128
    {
        public static UInt128 BigMul(UInt128 left, UInt128 right, out UInt128 lower)
        {
            ulong l0 = (ulong)left;
            ulong l1 = (ulong)(left >> 64);
            ulong r0 = (ulong)right;
            ulong r1 = (ulong)(right >> 64);

            UInt128 p00 = (UInt128)l0 * r0;
            UInt128 p01 = (UInt128)l0 * r1;
            UInt128 p10 = (UInt128)l1 * r0;
            UInt128 p11 = (UInt128)l1 * r1;

            ulong lo0 = (ulong)p00;
            UInt128 mid1 = (p00 >> 64) + (ulong)p01 + (ulong)p10;
            ulong lo1 = (ulong)mid1;
            UInt128 hi = p11 + (p01 >> 64) + (p10 >> 64) + (mid1 >> 64);

            lower = new UInt128(lo1, lo0);
            return hi;
        }

        public static UInt128 CreateChecked<TOther>(TOther value)
            where TOther : INumberBase<TOther>
            => UInt128.CreateTruncating(value);

        public static UInt128 CreateSaturating<TOther>(TOther value)
            where TOther : INumberBase<TOther>
            => UInt128.CreateTruncating(value);

        public static UInt128 CreateTruncating<TOther>(TOther value)
            where TOther : INumberBase<TOther>
        {
            if (typeof(TOther) == typeof(byte)) return (byte)(object)value;
            if (typeof(TOther) == typeof(ushort)) return (ushort)(object)value;
            if (typeof(TOther) == typeof(uint)) return (uint)(object)value;
            if (typeof(TOther) == typeof(ulong)) return (ulong)(object)value;
            if (typeof(TOther) == typeof(UInt128)) return (UInt128)(object)value;
            if (typeof(TOther) == typeof(nuint)) return (nuint)(object)value;
            if (typeof(TOther) == typeof(sbyte)) return Unsafe.BitCast<Int128, UInt128>((Int128)(sbyte)(object)value);
            if (typeof(TOther) == typeof(short)) return Unsafe.BitCast<Int128, UInt128>((Int128)(short)(object)value);
            if (typeof(TOther) == typeof(int)) return Unsafe.BitCast<Int128, UInt128>((Int128)(int)(object)value);
            if (typeof(TOther) == typeof(long)) return Unsafe.BitCast<Int128, UInt128>((Int128)(long)(object)value);
            if (typeof(TOther) == typeof(Int128)) return Unsafe.BitCast<Int128, UInt128>((Int128)(object)value);
            if (typeof(TOther) == typeof(nint)) return Unsafe.BitCast<Int128, UInt128>((Int128)(nint)(object)value);
            throw new NotSupportedException();
        }

        public static UInt128 Log10(UInt128 value)
        {
            if (value == Zero) return Zero;
            UInt128 count = Zero;
            UInt128 current = value;
            while (current >= 10)
            {
                current /= 10;
                count++;
            }
            return count;
        }

        public static UInt128 operator checked +(UInt128 left, UInt128 right)
        {
            UInt128 result = left + right;
            if (result < left) throw new OverflowException();
            return result;
        }

        public static UInt128 operator checked -(UInt128 left, UInt128 right)
        {
            if (left < right) throw new OverflowException();
            return left - right;
        }

        public static UInt128 operator checked *(UInt128 left, UInt128 right)
        {
            BigMul(left, right, out UInt128 lower);
            UInt128 upper = BigMul(left, right, out _);
            if (upper != Zero) throw new OverflowException();
            return lower;
        }

        public static UInt128 operator checked /(UInt128 left, UInt128 right)
        {
            if (right == Zero) throw new DivideByZeroException();
            return left / right;
        }

        public static UInt128 operator checked ++(UInt128 value)
        {
            if (value == MaxValue) throw new OverflowException();
            return value + One;
        }

        public static UInt128 operator checked --(UInt128 value)
        {
            if (value == MinValue) throw new OverflowException();
            return value - One;
        }

        public static UInt128 operator -(UInt128 value) => ~value + One;

        public static UInt128 operator checked -(UInt128 value)
        {
            if (value != Zero) throw new OverflowException();
            return Zero;
        }

        public static bool TryParsePartial(ReadOnlySpan<byte> source, out UInt128 result, out int charsConsumed)
        {
            charsConsumed = 0;
            int end = 0;
            while (end < source.Length && source[end] >= (byte)'0' && source[end] <= (byte)'9')
            {
                end++;
            }

            if (end > 0)
            {
                char[] chars = new char[end];
                for (int i = 0; i < end; i++) chars[i] = (char)source[i];
                if (TryParse(new ReadOnlySpan<char>(chars), out result))
                {
                    charsConsumed = end;
                    return true;
                }
            }

            result = default;
            return false;
        }

        public static bool TryParsePartial(ReadOnlySpan<char> source, out UInt128 result, out int charsConsumed)
        {
            charsConsumed = 0;
            int end = 0;
            while (end < source.Length && char.IsDigit(source[end]))
            {
                end++;
            }

            if (end > 0 && TryParse(source.Slice(0, end), out result))
            {
                charsConsumed = end;
                return true;
            }

            result = default;
            return false;
        }

        public static bool TryParsePartial(string? source, out UInt128 result, out int charsConsumed)
            => TryParsePartial(source.AsSpan(), out result, out charsConsumed);
    }

    public partial struct Int128
    {
        public static Int128 BigMul(Int128 left, Int128 right, out Int128 lower)
        {
            bool negate = (left < Zero) ^ (right < Zero);
            UInt128 absLeft = left < Zero ? Unsafe.BitCast<Int128, UInt128>(-left) : Unsafe.BitCast<Int128, UInt128>(left);
            UInt128 absRight = right < Zero ? Unsafe.BitCast<Int128, UInt128>(-right) : Unsafe.BitCast<Int128, UInt128>(right);

            UInt128 hi = UInt128.BigMul(absLeft, absRight, out UInt128 lo);
            if (negate)
            {
                lo = ~lo + UInt128.One;
                hi = ~hi + (lo == UInt128.Zero ? UInt128.One : UInt128.Zero);
            }

            lower = Unsafe.BitCast<UInt128, Int128>(lo);
            return Unsafe.BitCast<UInt128, Int128>(hi);
        }

        public static Int128 CreateChecked<TOther>(TOther value)
            where TOther : INumberBase<TOther>
            => Int128.CreateTruncating(value);

        public static Int128 CreateSaturating<TOther>(TOther value)
            where TOther : INumberBase<TOther>
            => Int128.CreateTruncating(value);

        public static Int128 CreateTruncating<TOther>(TOther value)
            where TOther : INumberBase<TOther>
        {
            if (typeof(TOther) == typeof(sbyte)) return (sbyte)(object)value;
            if (typeof(TOther) == typeof(short)) return (short)(object)value;
            if (typeof(TOther) == typeof(int)) return (int)(object)value;
            if (typeof(TOther) == typeof(long)) return (long)(object)value;
            if (typeof(TOther) == typeof(Int128)) return (Int128)(object)value;
            if (typeof(TOther) == typeof(nint)) return (nint)(object)value;
            if (typeof(TOther) == typeof(byte)) return (byte)(object)value;
            if (typeof(TOther) == typeof(ushort)) return (ushort)(object)value;
            if (typeof(TOther) == typeof(uint)) return (uint)(object)value;
            if (typeof(TOther) == typeof(ulong)) return (ulong)(object)value;
            if (typeof(TOther) == typeof(UInt128)) return Unsafe.BitCast<UInt128, Int128>((UInt128)(object)value);
            if (typeof(TOther) == typeof(nuint)) return (nuint)(object)value;
            throw new NotSupportedException();
        }

        public static Int128 Log10(Int128 value)
        {
            if (value <= Zero) throw new ArithmeticException();
            Int128 count = Zero;
            Int128 current = value;
            while (current >= 10)
            {
                current /= 10;
                count++;
            }
            return count;
        }

        public static Int128 operator checked +(Int128 left, Int128 right)
        {
            Int128 result = left + right;
            if ((right > Zero && result < left) || (right < Zero && result > left))
            {
                throw new OverflowException();
            }
            return result;
        }

        public static Int128 operator checked -(Int128 left, Int128 right)
        {
            Int128 result = left - right;
            if ((right > Zero && result > left) || (right < Zero && result < left))
            {
                throw new OverflowException();
            }
            return result;
        }

        public static Int128 operator checked *(Int128 left, Int128 right)
        {
            Int128 upper = BigMul(left, right, out Int128 lower);
            Int128 expectedSign = lower < Zero ? -One : Zero;
            if (upper != expectedSign) throw new OverflowException();
            return lower;
        }

        public static Int128 operator checked /(Int128 left, Int128 right)
        {
            if (right == Zero) throw new DivideByZeroException();
            if (left == MinValue && right == -One) throw new OverflowException();
            return left / right;
        }

        public static Int128 operator checked ++(Int128 value)
        {
            if (value == MaxValue) throw new OverflowException();
            return value + One;
        }

        public static Int128 operator checked --(Int128 value)
        {
            if (value == MinValue) throw new OverflowException();
            return value - One;
        }

        public static Int128 operator checked -(Int128 value)
        {
            if (value == MinValue) throw new OverflowException();
            return -value;
        }

        public static bool TryParsePartial(ReadOnlySpan<byte> source, out Int128 result, out int charsConsumed)
        {
            charsConsumed = 0;
            int end = 0;
            if (end < source.Length && (source[end] == (byte)'+' || source[end] == (byte)'-')) end++;
            while (end < source.Length && source[end] >= (byte)'0' && source[end] <= (byte)'9')
            {
                end++;
            }

            if (end > 0)
            {
                char[] chars = new char[end];
                for (int i = 0; i < end; i++) chars[i] = (char)source[i];
                if (TryParse(new ReadOnlySpan<char>(chars), out result))
                {
                    charsConsumed = end;
                    return true;
                }
            }

            result = default;
            return false;
        }

        public static bool TryParsePartial(ReadOnlySpan<char> source, out Int128 result, out int charsConsumed)
        {
            charsConsumed = 0;
            int end = 0;
            if (end < source.Length && (source[end] == '+' || source[end] == '-')) end++;
            while (end < source.Length && char.IsDigit(source[end]))
            {
                end++;
            }

            if (end > 0 && TryParse(source.Slice(0, end), out result))
            {
                charsConsumed = end;
                return true;
            }

            result = default;
            return false;
        }

        public static bool TryParsePartial(string? source, out Int128 result, out int charsConsumed)
            => TryParsePartial(source.AsSpan(), out result, out charsConsumed);
    }
}

namespace System.Numerics
{
    public partial struct BFloat16
    {
        public static BFloat16 Ieee754Remainder(BFloat16 left, BFloat16 right)
            => (BFloat16)((float)left % (float)right);

        public static (BFloat16 Sin, BFloat16 Cos) SinCosPi(BFloat16 x)
        {
            float piX = (float)x * MathF.PI;
            return ((BFloat16)MathF.Sin(piX), (BFloat16)MathF.Cos(piX));
        }

        public static bool IsPow2(BFloat16 value)
        {
            ushort bits = Unsafe.BitCast<BFloat16, ushort>(value);
            uint exp = (uint)((bits >> 7) & 0xFFu);
            uint mant = (uint)(bits & 0x7Fu);
            return (bits & 0x8000u) == 0 && exp != 0 && exp != 0xFFu && mant == 0;
        }

        public static implicit operator BFloat16(byte value) => (BFloat16)(float)value;
        public static implicit operator BFloat16(sbyte value) => (BFloat16)(float)value;

        public static explicit operator checked byte(BFloat16 value) => checked((byte)(float)value);
        public static explicit operator checked char(BFloat16 value) => checked((char)(float)value);
        public static explicit operator checked sbyte(BFloat16 value) => checked((sbyte)(float)value);
        public static explicit operator checked short(BFloat16 value) => checked((short)(float)value);
        public static explicit operator checked ushort(BFloat16 value) => checked((ushort)(float)value);
        public static explicit operator checked int(BFloat16 value) => checked((int)(float)value);
        public static explicit operator checked uint(BFloat16 value) => checked((uint)(float)value);
        public static explicit operator checked long(BFloat16 value) => checked((long)(float)value);
        public static explicit operator checked ulong(BFloat16 value) => checked((ulong)(float)value);
        public static explicit operator checked Int128(BFloat16 value) => checked((Int128)(float)value);
        public static explicit operator checked UInt128(BFloat16 value) => checked((UInt128)(float)value);
        public static explicit operator checked nint(BFloat16 value) => checked((nint)(float)value);
        public static explicit operator checked nuint(BFloat16 value) => checked((nuint)(float)value);

        public static bool TryParsePartial(ReadOnlySpan<byte> source, out BFloat16 result, out int charsConsumed)
            => TryParsePartial(source, NumberStyles.Float | NumberStyles.AllowThousands, null, out result, out charsConsumed);

        public static bool TryParsePartial(ReadOnlySpan<byte> source, NumberStyles style, IFormatProvider? provider, out BFloat16 result, out int charsConsumed)
        {
            charsConsumed = 0;
            int end = 0;
            while (end < source.Length && !char.IsWhiteSpace((char)source[end]))
            {
                end++;
            }

            if (end > 0)
            {
                char[] chars = new char[end];
                for (int i = 0; i < end; i++) chars[i] = (char)source[i];
                if (TryParse(new ReadOnlySpan<char>(chars), style, provider, out result))
                {
                    charsConsumed = end;
                    return true;
                }
            }

            result = default;
            return false;
        }

        public static bool TryParsePartial(ReadOnlySpan<char> source, out BFloat16 result, out int charsConsumed)
            => TryParsePartial(source, NumberStyles.Float | NumberStyles.AllowThousands, null, out result, out charsConsumed);

        public static bool TryParsePartial(ReadOnlySpan<char> source, NumberStyles style, IFormatProvider? provider, out BFloat16 result, out int charsConsumed)
        {
            charsConsumed = 0;
            int end = 0;
            while (end < source.Length && (char.IsDigit(source[end]) || source[end] is '.' or '+' or '-' or 'e' or 'E'))
            {
                end++;
            }

            if (end > 0 && TryParse(source.Slice(0, end), style, provider, out result))
            {
                charsConsumed = end;
                return true;
            }

            result = default;
            return false;
        }

        public static bool TryParsePartial(string? source, out BFloat16 result, out int charsConsumed)
            => TryParsePartial(source.AsSpan(), out result, out charsConsumed);
    }

    public static partial class BitOperations
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static nuint RotateLeft(nuint value, int offset)
            => Unsafe.SizeOf<nuint>() == 8
                ? (nuint)RotateLeft((ulong)value, offset)
                : (nuint)RotateLeft((uint)value, offset);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static nuint RotateRight(nuint value, int offset)
            => Unsafe.SizeOf<nuint>() == 8
                ? (nuint)RotateRight((ulong)value, offset)
                : (nuint)RotateRight((uint)value, offset);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static nuint RoundUpToPowerOf2(nuint value)
            => Unsafe.SizeOf<nuint>() == 8
                ? (nuint)RoundUpToPowerOf2((ulong)value)
                : (nuint)RoundUpToPowerOf2((uint)value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsPow2(nint value)
            => Unsafe.SizeOf<nint>() == 8
                ? IsPow2((long)value)
                : IsPow2((int)value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsPow2(nuint value)
            => Unsafe.SizeOf<nuint>() == 8
                ? IsPow2((ulong)value)
                : IsPow2((uint)value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int LeadingZeroCount(nuint value)
            => Unsafe.SizeOf<nuint>() == 8
                ? LeadingZeroCount((ulong)value)
                : LeadingZeroCount((uint)value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Log2(nuint value)
            => Unsafe.SizeOf<nuint>() == 8
                ? Log2((ulong)value)
                : Log2((uint)value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int PopCount(nuint value)
            => Unsafe.SizeOf<nuint>() == 8
                ? PopCount((ulong)value)
                : PopCount((uint)value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int TrailingZeroCount(nint value)
            => Unsafe.SizeOf<nint>() == 8
                ? TrailingZeroCount((long)value)
                : TrailingZeroCount((int)value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int TrailingZeroCount(nuint value)
            => Unsafe.SizeOf<nuint>() == 8
                ? TrailingZeroCount((ulong)value)
                : TrailingZeroCount((uint)value);

        public static uint Crc32C(uint crc, byte data)
            => Crc32CUpdate(crc, data, 8);

        public static uint Crc32C(uint crc, ushort data)
            => Crc32CUpdate(crc, data, 16);

        public static uint Crc32C(uint crc, uint data)
            => Crc32CUpdate(crc, data, 32);

        public static ulong Crc32C(ulong crc, ulong data)
            => Crc32CUpdate((uint)crc, data, 64);

        private static uint Crc32CUpdate(uint crc, ulong data, int bits)
        {
            const uint Poly = 0x82F63B78u;
            uint c = ~crc;
            for (int i = 0; i < bits; i++)
            {
                uint bit = (c ^ (uint)(data >> i)) & 1u;
                c = (c >> 1) ^ (bit != 0 ? Poly : 0u);
            }
            return ~c;
        }
    }
}
