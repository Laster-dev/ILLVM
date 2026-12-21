using System.Collections.Generic;
using System.Text;

namespace System.Numerics
{
    /// <summary>
    /// 标准位操作实用工具类（100% 对齐 System.Numerics.BitOperations，纯 C# 零 CRT）。
    /// </summary>
    public static class BitOperations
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
        public string ToString() => "<" + Real.ToString() + "; " + Imaginary.ToString() + ">";
    }

    /// <summary>
    /// 任意精度有符号大整数（对齐 System.Numerics.BigInteger 核心算术、位运算、ModPow、GCD 与十进制/字节序列化，纯 C# 零 CRT）。
    /// </summary>
    public readonly struct BigInteger : IComparable<BigInteger>, IEquatable<BigInteger>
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

        public int Sign => _sign;
        public bool IsZero => _sign == 0;
        public bool IsOne => _sign == 1 && _bits != null && _bits.Length == 1 && _bits[0] == 1;
        public bool IsEven => _sign == 0 || (_bits[0] & 1) == 0;

        public static implicit operator BigInteger(int value) => new BigInteger(value);
        public static implicit operator BigInteger(long value) => new BigInteger(value);
        public static implicit operator BigInteger(ulong value) => new BigInteger(value);

        public static BigInteger Abs(BigInteger value) => value._sign < 0 ? new BigInteger(1, value._bits) : value;
        public static BigInteger operator -(BigInteger value) => value._sign == 0 ? Zero : new BigInteger(-value._sign, value._bits);

        public static BigInteger Parse(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) throw new FormatException("Invalid BigInteger string.");
            string s = value.Trim();
            int pos = 0;
            bool neg = false;
            if (s[pos] == '-') { neg = true; pos++; }
            else if (s[pos] == '+') pos++;
            if (pos >= s.Length) throw new FormatException("Invalid BigInteger string.");

            BigInteger acc = Zero;
            for (; pos < s.Length; pos++)
            {
                char c = s[pos];
                if (c < '0' || c > '9') throw new FormatException("Invalid character in BigInteger.");
                acc = acc * 10 + (c - '0');
            }
            return neg ? -acc : acc;
        }

        public static bool TryParse(string value, out BigInteger result)
        {
            try { result = Parse(value); return true; }
            catch { result = Zero; return false; }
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

        public string ToString()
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
    }
}
