using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace System.Numerics
{
    /// <summary>
    /// 标准位操作实用工具类（100% 对齐 System.Numerics.BitOperations，纯 C# 零 CRT）。
    /// </summary>
    public static partial class BitOperations
    {
        public static bool IsPow2(int value) => (value & (value - 1)) == 0 && value > 0;
        public static bool IsPow2(uint value) => (value & (value - 1)) == 0 && value != 0;
        public static bool IsPow2(long value) => (value & (value - 1)) == 0 && value > 0;
        public static bool IsPow2(ulong value) => (value & (value - 1)) == 0 && value != 0;

        public static int LeadingZeroCount(uint value)
        {
            if (value == 0) return 32;
            int n = 0;
            if ((value & 0xFFFF0000u) == 0) { n += 16; value <<= 16; }
            if ((value & 0xFF000000u) == 0) { n += 8; value <<= 8; }
            if ((value & 0xF0000000u) == 0) { n += 4; value <<= 4; }
            if ((value & 0xC0000000u) == 0) { n += 2; value <<= 2; }
            if ((value & 0x80000000u) == 0) n += 1;
            return n;
        }

        public static int LeadingZeroCount(ulong value)
        {
            uint hi = (uint)(value >> 32);
            return hi == 0 ? 32 + LeadingZeroCount((uint)value) : LeadingZeroCount(hi);
        }

        public static int TrailingZeroCount(int value) => TrailingZeroCount(unchecked((uint)value));
        public static int TrailingZeroCount(uint value)
        {
            if (value == 0) return 32;
            int n = 0;
            if ((value & 0x0000FFFFu) == 0) { n += 16; value >>= 16; }
            if ((value & 0x000000FFu) == 0) { n += 8; value >>= 8; }
            if ((value & 0x0000000Fu) == 0) { n += 4; value >>= 4; }
            if ((value & 0x00000003u) == 0) { n += 2; value >>= 2; }
            if ((value & 0x00000001u) == 0) n += 1;
            return n;
        }

        public static int TrailingZeroCount(long value) => TrailingZeroCount(unchecked((ulong)value));
        public static int TrailingZeroCount(ulong value)
        {
            uint lo = (uint)value;
            return lo == 0 ? 32 + TrailingZeroCount((uint)(value >> 32)) : TrailingZeroCount(lo);
        }

        public static int PopCount(uint value)
        {
            value -= (value >> 1) & 0x55555555u;
            value = (value & 0x33333333u) + ((value >> 2) & 0x33333333u);
            return (int)((((value + (value >> 4)) & 0x0F0F0F0Fu) * 0x01010101u) >> 24);
        }

        public static int PopCount(ulong value) => PopCount((uint)value) + PopCount((uint)(value >> 32));

        public static int Log2(uint value) => value == 0 ? 0 : (31 - LeadingZeroCount(value));
        public static int Log2(ulong value) => value == 0 ? 0 : (63 - LeadingZeroCount(value));

        public static uint RotateLeft(uint value, int offset) => (value << (offset & 31)) | (value >> ((32 - (offset & 31)) & 31));
        public static ulong RotateLeft(ulong value, int offset) => (value << (offset & 63)) | (value >> ((64 - (offset & 63)) & 63));
        public static uint RotateRight(uint value, int offset) => (value >> (offset & 31)) | (value << ((32 - (offset & 31)) & 31));
        public static ulong RotateRight(ulong value, int offset) => (value >> (offset & 63)) | (value << ((64 - (offset & 63)) & 63));

        public static uint RoundUpToPowerOf2(uint value)
        {
            if (value == 0) return 1;
            value--;
            value |= value >> 1; value |= value >> 2; value |= value >> 4; value |= value >> 8; value |= value >> 16;
            return value + 1;
        }

        public static ulong RoundUpToPowerOf2(ulong value)
        {
            if (value == 0) return 1;
            value--;
            value |= value >> 1; value |= value >> 2; value |= value >> 4; value |= value >> 8; value |= value >> 16; value |= value >> 32;
            return value + 1;
        }
    }

    /// <summary>
    /// 标准复数结构（对齐 System.Numerics.Complex，零装箱）。
    /// </summary>
    public readonly struct Complex : IEquatable<Complex>
    {
        public static readonly Complex Zero = new Complex(0.0, 0.0);
        public static readonly Complex One = new Complex(1.0, 0.0);
        public static readonly Complex ImaginaryOne = new Complex(0.0, 1.0);

        public double Real { get; }
        public double Imaginary { get; }

        public Complex(double real, double imaginary) { Real = real; Imaginary = imaginary; }

        public double Magnitude => Math.Sqrt(Real * Real + Imaginary * Imaginary);
        public double Phase => Math.Atan2(Imaginary, Real);

        public static Complex FromPolarCoordinates(double magnitude, double phase)
            => new Complex(magnitude * Math.Cos(phase), magnitude * Math.Sin(phase));

        public static Complex Conjugate(Complex value) => new Complex(value.Real, -value.Imaginary);
        public static double Abs(Complex value) => value.Magnitude;

        public static Complex operator +(Complex a, Complex b) => new Complex(a.Real + b.Real, a.Imaginary + b.Imaginary);
        public static Complex operator -(Complex a, Complex b) => new Complex(a.Real - b.Real, a.Imaginary - b.Imaginary);
        public static Complex operator -(Complex a) => new Complex(-a.Real, -a.Imaginary);
        public static Complex operator *(Complex a, Complex b)
            => new Complex(a.Real * b.Real - a.Imaginary * b.Imaginary, a.Real * b.Imaginary + a.Imaginary * b.Real);
        public static Complex operator /(Complex a, Complex b)
        {
            double d = b.Real * b.Real + b.Imaginary * b.Imaginary;
            return new Complex((a.Real * b.Real + a.Imaginary * b.Imaginary) / d, (a.Imaginary * b.Real - a.Real * b.Imaginary) / d);
        }

        public bool Equals(Complex other) => Real == other.Real && Imaginary == other.Imaginary;
        public static bool operator ==(Complex left, Complex right) => left.Equals(right);
        public static bool operator !=(Complex left, Complex right) => !left.Equals(right);
        public override string ToString() => "<" + Real.ToString() + "; " + Imaginary.ToString() + ">";
    }

    /// <summary>
    /// 任意精度有符号大整数（对齐 System.Numerics.BigInteger 核心算术、位运算、ModPow、GCD 与十进制/字节序列化，纯 C# 零 CRT）。
    /// </summary>
    public readonly partial struct BigInteger : IComparable<BigInteger>, IEquatable<BigInteger>
    {
        private readonly int _sign; // -1, 0, +1
        private readonly uint[] _bits; // little-endian base 2^32 limbs

        public static BigInteger Zero => new BigInteger(0, null);
        public static BigInteger One => new BigInteger(1, new uint[] { 1 });
        public static BigInteger MinusOne => new BigInteger(-1, new uint[] { 1 });

        private BigInteger(int sign, uint[] bits)
        {
            if (bits == null || bits.Length == 0) { _sign = 0; _bits = null; return; }
            int len = bits.Length;
            while (len > 0 && bits[len - 1] == 0) len--;
            if (len == 0) { _sign = 0; _bits = null; return; }
            _sign = sign < 0 ? -1 : 1;
            if (len == bits.Length) _bits = bits;
            else { _bits = new uint[len]; for (int i = 0; i < len; i++) _bits[i] = bits[i]; }
        }

        public BigInteger(int value)
        {
            if (value == 0) { _sign = 0; _bits = null; }
            else if (value > 0) { _sign = 1; _bits = new uint[] { (uint)value }; }
            else { _sign = -1; _bits = new uint[] { unchecked((uint)(-(long)value)) }; }
        }

        public BigInteger(long value)
        {
            if (value == 0) { _sign = 0; _bits = null; }
            else
            {
                _sign = value > 0 ? 1 : -1;
                ulong mag = value > 0 ? (ulong)value : unchecked((ulong)(-value));
                uint lo = (uint)mag;
                uint hi = (uint)(mag >> 32);
                _bits = hi != 0 ? new uint[] { lo, hi } : new uint[] { lo };
            }
        }

        public BigInteger(uint value)
        {
            if (value == 0) { _sign = 0; _bits = null; }
            else { _sign = 1; _bits = new uint[] { value }; }
        }

        public BigInteger(ulong value)
        {
            if (value == 0) { _sign = 0; _bits = null; }
            else
            {
                _sign = 1;
                uint lo = (uint)value;
                uint hi = (uint)(value >> 32);
                _bits = hi != 0 ? new uint[] { lo, hi } : new uint[] { lo };
            }
        }

        public BigInteger(byte[] value)
            : this((ReadOnlySpan<byte>)(value ?? throw new ArgumentNullException("value")), false, false)
        {
        }

        public BigInteger(ReadOnlySpan<byte> value, bool isUnsigned = false, bool isBigEndian = false)
        {
            int len = value.Length;
            if (len == 0) { _sign = 0; _bits = null; return; }

            byte msb = isBigEndian ? value[0] : value[len - 1];
            bool isNegative = !isUnsigned && (msb & 0x80) != 0;

            if (!isNegative)
            {
                int byteLen = len;
                if (isBigEndian)
                {
                    int start = 0;
                    while (start < len && value[start] == 0) start++;
                    byteLen = len - start;
                }
                else
                {
                    while (byteLen > 0 && value[byteLen - 1] == 0) byteLen--;
                }

                if (byteLen == 0) { _sign = 0; _bits = null; return; }

                int limbCount = (byteLen + 3) >> 2;
                uint[] bits = new uint[limbCount];
                for (int i = 0; i < byteLen; i++)
                {
                    byte b = isBigEndian ? value[len - 1 - i] : value[i];
                    bits[i >> 2] |= ((uint)b) << ((i & 3) * 8);
                }

                int trimmed = limbCount;
                while (trimmed > 0 && bits[trimmed - 1] == 0) trimmed--;
                if (trimmed == 0) { _sign = 0; _bits = null; return; }

                _sign = 1;
                if (trimmed == limbCount) _bits = bits;
                else
                {
                    _bits = new uint[trimmed];
                    for (int i = 0; i < trimmed; i++) _bits[i] = bits[i];
                }
            }
            else
            {
                int limbCount = (len + 3) >> 2;
                uint[] bits = new uint[limbCount];
                uint carry = 1;
                for (int i = 0; i < len; i++)
                {
                    byte b = isBigEndian ? value[len - 1 - i] : value[i];
                    uint inv = (uint)(byte)(~b) + carry;
                    carry = inv >> 8;
                    bits[i >> 2] |= (inv & 0xFFu) << ((i & 3) * 8);
                }

                int trimmed = limbCount;
                while (trimmed > 0 && bits[trimmed - 1] == 0) trimmed--;
                if (trimmed == 0) { _sign = 0; _bits = null; return; }

                _sign = -1;
                if (trimmed == limbCount) _bits = bits;
                else
                {
                    _bits = new uint[trimmed];
                    for (int i = 0; i < trimmed; i++) _bits[i] = bits[i];
                }
            }
        }

        public int Sign => _sign;
        public bool IsZero => _sign == 0;
        public bool IsOne => _sign == 1 && _bits != null && _bits.Length == 1 && _bits[0] == 1;
        public bool IsEven => _sign == 0 || (_bits[0] & 1) == 0;

        public bool IsPowerOfTwo
        {
            get
            {
                if (_sign <= 0 || _bits == null) return false;
                int last = _bits.Length - 1;
                for (int i = 0; i < last; i++)
                    if (_bits[i] != 0) return false;
                return BitOperations.IsPow2(_bits[last]);
            }
        }

        public long GetBitLength()
        {
            if (_sign == 0) return 0L;
            if (_sign < 0) return (~this).GetBitLength();
            int last = _bits.Length - 1;
            return ((long)last * 32L) + (32 - BitOperations.LeadingZeroCount(_bits[last]));
        }

        public int GetByteCount(bool isUnsigned = false)
        {
            if (_sign < 0)
            {
                if (isUnsigned) throw new OverflowException("Negative values do not have an unsigned representation.");
                BigInteger comp = ~this;
                return comp.IsZero ? 1 : comp.GetByteCount(false);
            }
            if (_sign == 0) return 1;

            int last = _bits.Length - 1;
            uint top = _bits[last];
            int topBytes = top > 0xFFFFFFu ? 4 : (top > 0xFFFFu ? 3 : (top > 0xFFu ? 2 : 1));
            int magBytes = last * 4 + topBytes;
            if (isUnsigned) return magBytes;
            byte msb = (byte)(top >> ((topBytes - 1) * 8));
            return (msb & 0x80) != 0 ? magBytes + 1 : magBytes;
        }

        public byte[] ToByteArray() => ToByteArray(false, false);

        public byte[] ToByteArray(bool isUnsigned = false, bool isBigEndian = false)
        {
            int count = GetByteCount(isUnsigned);
            byte[] result = new byte[count];
            WriteBytesCore(result, isUnsigned, isBigEndian);
            return result;
        }

        public bool TryWriteBytes(Span<byte> destination, out int bytesWritten, bool isUnsigned = false, bool isBigEndian = false)
        {
            int count = GetByteCount(isUnsigned);
            if (destination.Length < count)
            {
                bytesWritten = 0;
                return false;
            }
            WriteBytesCore(destination.Slice(0, count), isUnsigned, isBigEndian);
            bytesWritten = count;
            return true;
        }

        private void WriteBytesCore(Span<byte> dst, bool isUnsigned, bool isBigEndian)
        {
            int count = dst.Length;
            if (_sign == 0)
            {
                dst[0] = 0;
                return;
            }

            if (_sign > 0)
            {
                int totalMagBytes = _bits.Length * 4;
                for (int i = 0; i < count; i++)
                {
                    byte b = i < totalMagBytes ? (byte)(_bits[i >> 2] >> ((i & 3) * 8)) : (byte)0;
                    dst[isBigEndian ? (count - 1 - i) : i] = b;
                }
            }
            else
            {
                BigInteger comp = ~this;
                if (comp.IsZero)
                {
                    dst[0] = 0xFF;
                    return;
                }
                int totalMagBytes = comp._bits.Length * 4;
                for (int i = 0; i < count; i++)
                {
                    byte b = i < totalMagBytes ? (byte)(comp._bits[i >> 2] >> ((i & 3) * 8)) : (byte)0;
                    dst[isBigEndian ? (count - 1 - i) : i] = (byte)(~b);
                }
            }
        }

        public static implicit operator BigInteger(byte value) => new BigInteger((int)value);
        public static implicit operator BigInteger(sbyte value) => new BigInteger((int)value);
        public static implicit operator BigInteger(short value) => new BigInteger((int)value);
        public static implicit operator BigInteger(ushort value) => new BigInteger((int)value);
        public static implicit operator BigInteger(int value) => new BigInteger(value);
        public static implicit operator BigInteger(uint value) => new BigInteger(value);
        public static implicit operator BigInteger(long value) => new BigInteger(value);
        public static implicit operator BigInteger(ulong value) => new BigInteger(value);

        public static explicit operator byte(BigInteger value) => checked((byte)(int)value);
        public static explicit operator sbyte(BigInteger value) => checked((sbyte)(int)value);
        public static explicit operator short(BigInteger value) => checked((short)(int)value);
        public static explicit operator ushort(BigInteger value) => checked((ushort)(int)value);

        public static explicit operator int(BigInteger value)
        {
            if (value._sign == 0) return 0;
            if (value._bits.Length > 1) throw new OverflowException("Value was either too large or too small for an Int32.");
            uint mag = value._bits[0];
            if (value._sign > 0)
            {
                if (mag > (uint)int.MaxValue) throw new OverflowException("Value was either too large or too small for an Int32.");
                return (int)mag;
            }
            if (mag > 0x80000000u) throw new OverflowException("Value was either too large or too small for an Int32.");
            return mag == 0x80000000u ? int.MinValue : -(int)mag;
        }

        public static explicit operator uint(BigInteger value)
        {
            if (value._sign == 0) return 0u;
            if (value._sign < 0 || value._bits.Length > 1) throw new OverflowException("Value was either too large or too small for a UInt32.");
            return value._bits[0];
        }

        public static explicit operator long(BigInteger value)
        {
            if (value._sign == 0) return 0L;
            if (value._bits.Length > 2) throw new OverflowException("Value was either too large or too small for an Int64.");
            ulong mag = value._bits.Length == 1 ? value._bits[0] : ((ulong)value._bits[1] << 32) | value._bits[0];
            if (value._sign > 0)
            {
                if (mag > (ulong)long.MaxValue) throw new OverflowException("Value was either too large or too small for an Int64.");
                return (long)mag;
            }
            if (mag > 0x8000000000000000UL) throw new OverflowException("Value was either too large or too small for an Int64.");
            return mag == 0x8000000000000000UL ? long.MinValue : -(long)mag;
        }

        public static explicit operator ulong(BigInteger value)
        {
            if (value._sign == 0) return 0UL;
            if (value._sign < 0 || value._bits.Length > 2) throw new OverflowException("Value was either too large or too small for a UInt64.");
            return value._bits.Length == 1 ? value._bits[0] : ((ulong)value._bits[1] << 32) | value._bits[0];
        }

        public static explicit operator double(BigInteger value)
        {
            if (value._sign == 0) return 0.0;
            uint[] bits = value._bits;
            double acc = 0.0;
            for (int i = bits.Length - 1; i >= 0; i--)
                acc = acc * 4294967296.0 + bits[i];
            return value._sign < 0 ? -acc : acc;
        }

        public static explicit operator float(BigInteger value) => (float)(double)value;

        public static BigInteger Abs(BigInteger value) => value._sign < 0 ? new BigInteger(1, value._bits) : value;
        public static BigInteger operator +(BigInteger value) => value;
        public static BigInteger operator -(BigInteger value) => value._sign == 0 ? Zero : new BigInteger(-value._sign, value._bits);
        public static BigInteger operator ++(BigInteger value) => value + One;
        public static BigInteger operator --(BigInteger value) => value - One;
        public static BigInteger operator ~(BigInteger value) => -(value + One);

        private static uint[] ToTwosComplementLimbs(BigInteger value, int length)
        {
            uint[] dst = new uint[length];
            if (value._sign == 0) return dst;
            uint[] bits = value._bits;
            int bl = bits.Length;
            if (value._sign > 0)
            {
                int copyLen = bl < length ? bl : length;
                for (int i = 0; i < copyLen; i++) dst[i] = bits[i];
                return dst;
            }
            ulong carry = 1UL;
            for (int i = 0; i < length; i++)
            {
                uint limb = i < bl ? bits[i] : 0u;
                ulong v = (ulong)(~limb) + carry;
                dst[i] = (uint)v;
                carry = v >> 32;
            }
            return dst;
        }

        private static BigInteger FromTwosComplementLimbs(uint[] limbs, bool isNegative)
        {
            if (!isNegative) return new BigInteger(1, limbs);
            int len = limbs.Length;
            uint[] mag = new uint[len + 1];
            ulong carry = 1UL;
            for (int i = 0; i < len; i++)
            {
                ulong v = (ulong)(~limbs[i]) + carry;
                mag[i] = (uint)v;
                carry = v >> 32;
            }
            mag[len] = (uint)carry;
            return new BigInteger(-1, mag);
        }

        public static BigInteger operator &(BigInteger left, BigInteger right)
        {
            if (left._sign == 0 || right._sign == 0) return Zero;
            int al = left._bits.Length;
            int bl = right._bits.Length;
            int len = al > bl ? al : bl;
            uint[] a = ToTwosComplementLimbs(left, len);
            uint[] b = ToTwosComplementLimbs(right, len);
            uint[] res = new uint[len];
            for (int i = 0; i < len; i++) res[i] = a[i] & b[i];
            return FromTwosComplementLimbs(res, left._sign < 0 && right._sign < 0);
        }

        public static BigInteger operator |(BigInteger left, BigInteger right)
        {
            if (left._sign == 0) return right;
            if (right._sign == 0) return left;
            int al = left._bits.Length;
            int bl = right._bits.Length;
            int len = al > bl ? al : bl;
            uint[] a = ToTwosComplementLimbs(left, len);
            uint[] b = ToTwosComplementLimbs(right, len);
            uint[] res = new uint[len];
            for (int i = 0; i < len; i++) res[i] = a[i] | b[i];
            return FromTwosComplementLimbs(res, left._sign < 0 || right._sign < 0);
        }

        public static BigInteger operator ^(BigInteger left, BigInteger right)
        {
            if (left._sign == 0) return right;
            if (right._sign == 0) return left;
            int al = left._bits.Length;
            int bl = right._bits.Length;
            int len = al > bl ? al : bl;
            uint[] a = ToTwosComplementLimbs(left, len);
            uint[] b = ToTwosComplementLimbs(right, len);
            uint[] res = new uint[len];
            for (int i = 0; i < len; i++) res[i] = a[i] ^ b[i];
            return FromTwosComplementLimbs(res, (left._sign < 0) ^ (right._sign < 0));
        }

        public static BigInteger operator <<(BigInteger value, int shift)
        {
            if (shift == 0 || value._sign == 0) return value;
            if (shift == int.MinValue) return value._sign < 0 ? MinusOne : Zero;
            if (shift < 0) return value >> (-shift);

            int limbShift = shift >> 5;
            int bitShift = shift & 31;
            uint[] bits = value._bits;
            int len = bits.Length;

            if (bitShift == 0)
            {
                uint[] res = new uint[len + limbShift];
                for (int i = 0; i < len; i++) res[i + limbShift] = bits[i];
                return new BigInteger(value._sign, res);
            }
            else
            {
                uint[] res = new uint[len + limbShift + 1];
                uint carry = 0;
                int invShift = 32 - bitShift;
                for (int i = 0; i < len; i++)
                {
                    uint v = bits[i];
                    res[i + limbShift] = (v << bitShift) | carry;
                    carry = v >> invShift;
                }
                res[len + limbShift] = carry;
                return new BigInteger(value._sign, res);
            }
        }

        public static BigInteger operator >>(BigInteger value, int shift)
        {
            if (shift == 0 || value._sign == 0) return value;
            if (shift == int.MinValue) throw new OverflowException("Shift amount is too large.");
            if (shift < 0) return value << (-shift);

            if (value._sign < 0)
            {
                BigInteger comp = ~value;
                return ~(comp >> shift);
            }

            int limbShift = shift >> 5;
            int bitShift = shift & 31;
            uint[] bits = value._bits;
            if (limbShift >= bits.Length) return Zero;

            int newLen = bits.Length - limbShift;
            uint[] res = new uint[newLen];
            if (bitShift == 0)
            {
                for (int i = 0; i < newLen; i++) res[i] = bits[i + limbShift];
            }
            else
            {
                int invShift = 32 - bitShift;
                for (int i = 0; i < newLen; i++)
                {
                    uint lo = bits[i + limbShift] >> bitShift;
                    uint hi = (i + limbShift + 1 < bits.Length) ? (bits[i + limbShift + 1] << invShift) : 0u;
                    res[i] = lo | hi;
                }
            }
            return new BigInteger(1, res);
        }

        public static BigInteger Parse(string value)
            => Parse(value, NumberStyles.Integer, null);

        public static BigInteger Parse(string value, NumberStyles style)
            => Parse(value, style, null);

        public static BigInteger Parse(string value, NumberStyles style, IFormatProvider provider)
        {
            if (!TryParse(value, style, provider, out BigInteger result))
                throw new FormatException("Invalid BigInteger string.");
            return result;
        }

        public static bool TryParse(string value, out BigInteger result)
            => TryParse(value, NumberStyles.Integer, null, out result);

        public static bool TryParse(string value, NumberStyles style, IFormatProvider provider, out BigInteger result)
        {
            result = Zero;
            if (value == null) return false;

            int start = 0;
            int end = value.Length;
            if ((style & NumberStyles.AllowLeadingWhite) != 0)
                while (start < end && char.IsWhiteSpace(value[start])) start++;
            if ((style & NumberStyles.AllowTrailingWhite) != 0)
                while (end > start && char.IsWhiteSpace(value[end - 1])) end--;

            if (start >= end) return false;

            if ((style & NumberStyles.AllowHexSpecifier) != 0)
            {
                int hexLen = end - start;
                int firstNibble = HexVal(value[start]);
                if (firstNibble < 0) return false;

                bool isNeg = firstNibble >= 8;
                int totalNibbles = (hexLen & 1) == 1 ? hexLen + 1 : hexLen;
                byte[] bytes = new byte[totalNibbles >> 1];
                int bi = 0;
                int pos = start;

                if ((hexLen & 1) == 1)
                {
                    int hi = isNeg ? 0xF : 0x0;
                    bytes[bi++] = (byte)((hi << 4) | firstNibble);
                    pos++;
                }

                while (pos < end)
                {
                    int hi = HexVal(value[pos++]);
                    int lo = HexVal(value[pos++]);
                    if (hi < 0 || lo < 0) return false;
                    bytes[bi++] = (byte)((hi << 4) | lo);
                }

                result = new BigInteger((ReadOnlySpan<byte>)bytes, false, true);
                return true;
            }

            int p = start;
            bool neg = false;
            if ((style & NumberStyles.AllowLeadingSign) != 0)
            {
                if (value[p] == '-') { neg = true; p++; }
                else if (value[p] == '+') { p++; }
            }
            if (p >= end) return false;

            BigInteger acc = Zero;
            for (; p < end; p++)
            {
                char c = value[p];
                if (c < '0' || c > '9') return false;
                acc = acc * 10 + (c - '0');
            }
            result = neg ? -acc : acc;
            return true;
        }

        private static int HexVal(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            return -1;
        }

        private static int CompareMag(uint[] a, uint[] b)
        {
            int al = a == null ? 0 : a.Length;
            int bl = b == null ? 0 : b.Length;
            if (al != bl) return al < bl ? -1 : 1;
            for (int i = al - 1; i >= 0; i--)
                if (a[i] != b[i]) return a[i] < b[i] ? -1 : 1;
            return 0;
        }

        private static uint[] AddMag(uint[] a, uint[] b)
        {
            int al = a == null ? 0 : a.Length;
            int bl = b == null ? 0 : b.Length;
            int max = al > bl ? al : bl;
            uint[] res = new uint[max + 1];
            ulong carry = 0;
            for (int i = 0; i < max; i++)
            {
                ulong av = i < al ? a[i] : 0UL;
                ulong bv = i < bl ? b[i] : 0UL;
                ulong sum = av + bv + carry;
                res[i] = (uint)sum;
                carry = sum >> 32;
            }
            res[max] = (uint)carry;
            return res;
        }

        private static uint[] SubMag(uint[] a, uint[] b) // assumes a >= b
        {
            int al = a.Length;
            int bl = b == null ? 0 : b.Length;
            uint[] res = new uint[al];
            long borrow = 0;
            for (int i = 0; i < al; i++)
            {
                long diff = (long)a[i] - (i < bl ? (long)b[i] : 0L) - borrow;
                if (diff < 0) { diff += 0x100000000L; borrow = 1; }
                else borrow = 0;
                res[i] = (uint)diff;
            }
            return res;
        }

        public static BigInteger operator +(BigInteger left, BigInteger right)
        {
            if (left._sign == 0) return right;
            if (right._sign == 0) return left;
            if (left._sign == right._sign) return new BigInteger(left._sign, AddMag(left._bits, right._bits));
            int cmp = CompareMag(left._bits, right._bits);
            if (cmp == 0) return Zero;
            return cmp > 0 ? new BigInteger(left._sign, SubMag(left._bits, right._bits)) : new BigInteger(right._sign, SubMag(right._bits, left._bits));
        }

        public static BigInteger operator -(BigInteger left, BigInteger right) => left + (-right);

        public static BigInteger operator *(BigInteger left, BigInteger right)
        {
            if (left._sign == 0 || right._sign == 0) return Zero;
            uint[] a = left._bits, b = right._bits;
            uint[] res = new uint[a.Length + b.Length];
            for (int i = 0; i < a.Length; i++)
            {
                ulong carry = 0;
                for (int j = 0; j < b.Length; j++)
                {
                    ulong cur = res[i + j] + (ulong)a[i] * b[j] + carry;
                    res[i + j] = (uint)cur;
                    carry = cur >> 32;
                }
                res[i + b.Length] = (uint)(res[i + b.Length] + carry);
            }
            return new BigInteger(left._sign * right._sign, res);
        }

        public static BigInteger DivRem(BigInteger dividend, BigInteger divisor, out BigInteger remainder)
        {
            if (divisor._sign == 0) throw new DivideByZeroException();
            if (dividend._sign == 0) { remainder = Zero; return Zero; }
            int cmp = CompareMag(dividend._bits, divisor._bits);
            if (cmp < 0) { remainder = dividend; return Zero; }
            if (cmp == 0) { remainder = Zero; return new BigInteger(dividend._sign * divisor._sign, new uint[] { 1 }); }

            BigInteger absA = Abs(dividend);
            BigInteger absB = Abs(divisor);
            int totalBits = (absA._bits.Length - 1) * 32 + BitOperations.Log2(absA._bits[absA._bits.Length - 1]) + 1;
            uint[] q = new uint[absA._bits.Length];
            BigInteger rem = Zero;
            for (int bit = totalBits - 1; bit >= 0; bit--)
            {
                rem = rem + rem;
                if (((absA._bits[bit >> 5] >> (bit & 31)) & 1u) != 0) rem = rem + One;
                if (rem.CompareTo(absB) >= 0)
                {
                    rem = rem - absB;
                    q[bit >> 5] |= (1u << (bit & 31));
                }
            }
            remainder = dividend._sign < 0 ? -rem : rem;
            return new BigInteger(dividend._sign * divisor._sign, q);
        }

        public static BigInteger operator /(BigInteger left, BigInteger right) => DivRem(left, right, out _);
        public static BigInteger operator %(BigInteger left, BigInteger right) { DivRem(left, right, out BigInteger r); return r; }

        public static BigInteger Pow(BigInteger value, int exponent)
        {
            if (exponent < 0) throw new ArgumentOutOfRangeException("exponent");
            BigInteger res = One;
            BigInteger b = value;
            int e = exponent;
            while (e > 0)
            {
                if ((e & 1) != 0) res = res * b;
                b = b * b;
                e >>= 1;
            }
            return res;
        }

        public static BigInteger ModPow(BigInteger value, BigInteger exponent, BigInteger modulus)
        {
            if (exponent._sign < 0) throw new ArgumentOutOfRangeException("exponent");
            if (modulus.IsZero) throw new DivideByZeroException();
            BigInteger res = One % modulus;
            BigInteger b = value % modulus;
            if (b._sign < 0) b = b + Abs(modulus);
            if (exponent._bits == null) return res;
            int totalBits = (exponent._bits.Length - 1) * 32 + BitOperations.Log2(exponent._bits[exponent._bits.Length - 1]) + 1;
            for (int i = 0; i < totalBits; i++)
            {
                if (((exponent._bits[i >> 5] >> (i & 31)) & 1u) != 0) res = (res * b) % modulus;
                b = (b * b) % modulus;
            }
            return res;
        }

        public static BigInteger GreatestCommonDivisor(BigInteger left, BigInteger right)
        {
            BigInteger a = Abs(left), b = Abs(right);
            while (!b.IsZero) { BigInteger t = a % b; a = b; b = t; }
            return a;
        }

        public static int Compare(BigInteger left, BigInteger right) => left.CompareTo(right);
        public static BigInteger Min(BigInteger left, BigInteger right) => left.CompareTo(right) <= 0 ? left : right;
        public static BigInteger Max(BigInteger left, BigInteger right) => left.CompareTo(right) >= 0 ? left : right;

        public int CompareTo(BigInteger other)
        {
            if (_sign != other._sign) return _sign < other._sign ? -1 : 1;
            if (_sign == 0) return 0;
            return _sign * CompareMag(_bits, other._bits);
        }

        public bool Equals(BigInteger other) => CompareTo(other) == 0;
        public static bool operator ==(BigInteger left, BigInteger right) => left.Equals(right);
        public static bool operator !=(BigInteger left, BigInteger right) => !left.Equals(right);
        public static bool operator <(BigInteger left, BigInteger right) => left.CompareTo(right) < 0;
        public static bool operator >(BigInteger left, BigInteger right) => left.CompareTo(right) > 0;
        public static bool operator <=(BigInteger left, BigInteger right) => left.CompareTo(right) <= 0;
        public static bool operator >=(BigInteger left, BigInteger right) => left.CompareTo(right) >= 0;

        public override string ToString()
        {
            if (_sign == 0) return "0";
            BigInteger cur = Abs(this);
            BigInteger ten9 = new BigInteger(1000000000);
            var chunks = new List<uint>();
            while (!cur.IsZero)
            {
                cur = DivRem(cur, ten9, out BigInteger rem);
                chunks.Add(rem._bits == null ? 0u : rem._bits[0]);
            }
            var sb = new StringBuilder();
            if (_sign < 0) sb.Append('-');
            for (int i = chunks.Count - 1; i >= 0; i--)
            {
                string part = chunks[i].ToString();
                if (i < chunks.Count - 1)
                    for (int p = part.Length; p < 9; p++) sb.Append('0');
                sb.Append(part);
            }
            return sb.ToString();
        }

        public string ToString(string format) => ToString(format, null);

        public string ToString(string format, IFormatProvider provider)
        {
            if (string.IsNullOrEmpty(format)) return ToString();

            char fmt = format[0];
            int minDigits = -1;
            if (format.Length > 1)
            {
                int val = 0;
                for (int i = 1; i < format.Length; i++)
                {
                    char c = format[i];
                    if (c < '0' || c > '9') throw new FormatException("Invalid BigInteger format string.");
                    val = val * 10 + (c - '0');
                }
                minDigits = val;
            }

            if (fmt == 'R' || fmt == 'r' || fmt == 'G' || fmt == 'g')
            {
                return ToString();
            }

            if (fmt == 'D' || fmt == 'd')
            {
                string dec = ToString();
                if (minDigits <= 0) return dec;
                bool isNeg = dec[0] == '-';
                int digitLen = isNeg ? dec.Length - 1 : dec.Length;
                if (digitLen >= minDigits) return dec;
                var sb = new StringBuilder(minDigits + (isNeg ? 1 : 0));
                if (isNeg) sb.Append('-');
                for (int i = digitLen; i < minDigits; i++) sb.Append('0');
                sb.Append(isNeg ? dec.Substring(1) : dec);
                return sb.ToString();
            }

            if (fmt == 'X' || fmt == 'x')
            {
                bool upper = fmt == 'X';
                string digits = upper ? "0123456789ABCDEF" : "0123456789abcdef";
                char negPad = upper ? 'F' : 'f';

                if (_sign == 0)
                {
                    int len = minDigits > 1 ? minDigits : 1;
                    return new string('0', len);
                }

                byte[] bytes = ToByteArray(false, true);
                int rawLen = bytes.Length * 2;
                char[] hex = new char[rawLen];
                for (int i = 0; i < bytes.Length; i++)
                {
                    byte b = bytes[i];
                    hex[i * 2] = digits[b >> 4];
                    hex[i * 2 + 1] = digits[b & 0xF];
                }

                int start = 0;
                if (_sign > 0)
                {
                    while (start < rawLen - 1 && hex[start] == '0')
                    {
                        int nextVal = HexVal(hex[start + 1]);
                        if (nextVal >= 8) break;
                        start++;
                    }
                }
                else
                {
                    while (start < rawLen - 1 && hex[start] == negPad)
                    {
                        int nextVal = HexVal(hex[start + 1]);
                        if (nextVal < 8) break;
                        start++;
                    }
                }

                int sigLen = rawLen - start;
                int padCount = minDigits > sigLen ? minDigits - sigLen : 0;
                char padChar = _sign < 0 ? negPad : '0';

                var sb = new StringBuilder(sigLen + padCount);
                for (int i = 0; i < padCount; i++) sb.Append(padChar);
                for (int i = start; i < rawLen; i++) sb.Append(hex[i]);
                return sb.ToString();
            }

            throw new FormatException("Unsupported BigInteger format specifier.");
        }
    }
}
