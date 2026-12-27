using System.Globalization;
using System.Text;

namespace System
{
    /// <summary>
    /// 128 位十进制浮点数（与原版 .NET 11 Decimal 布局一致：flags/hi/lo/mid，100% 对齐 System.Decimal）。
    /// </summary>
    public readonly partial struct Decimal : IComparable<decimal>, IEquatable<decimal>
    {
        private readonly int _flags;
        private readonly int _hi;
        private readonly int _lo;
        private readonly int _mid;

        public static readonly decimal Zero     = new decimal(0);
        public static readonly decimal One      = new decimal(1);
        public static readonly decimal MinusOne = new decimal(-1);
        public static readonly decimal MaxValue = new decimal(-1, -1, -1, false, 0);
        public static readonly decimal MinValue = new decimal(-1, -1, -1, true, 0);

        // ── Constructors ─────────────────────────────────────────────────────────

        public Decimal(int value)
        {
            if (value >= 0) { _flags = 0; _lo = value; }
            else { _flags = unchecked((int)0x80000000); _lo = unchecked(-value); }
            _mid = 0;
            _hi = 0;
        }

        public Decimal(uint value)
        {
            _flags = 0;
            _lo = unchecked((int)value);
            _mid = 0;
            _hi = 0;
        }

        public Decimal(long value)
        {
            ulong mag;
            if (value >= 0) { _flags = 0; mag = (ulong)value; }
            else { _flags = unchecked((int)0x80000000); mag = unchecked((ulong)(0UL - (ulong)value)); }
            _lo = unchecked((int)(mag & 0xFFFFFFFFUL));
            _mid = unchecked((int)(mag >> 32));
            _hi = 0;
        }

        public Decimal(ulong value)
        {
            _flags = 0;
            _lo = unchecked((int)(value & 0xFFFFFFFFUL));
            _mid = unchecked((int)(value >> 32));
            _hi = 0;
        }

        public Decimal(float value) : this((double)value) { }

        public Decimal(double value)
        {
            if (!double.IsFinite(value)) throw new OverflowException("Value was either too large or too small for a Decimal.");
            this = FromDouble(value);
        }

        public Decimal(int lo, int mid, int hi, bool isNegative, byte scale)
        {
            if (scale > 28) throw new ArgumentOutOfRangeException("scale");
            _lo = lo;
            _mid = mid;
            _hi = hi;
            _flags = ((int)scale << 16) | (isNegative ? unchecked((int)0x80000000) : 0);
        }

        public Decimal(int[] bits)
        {
            if (bits == null) throw new ArgumentNullException("bits");
            if (bits.Length != 4) throw new ArgumentException("Decimal byte array constructor requires an array of length four containing valid decimal bytes.");
            _lo = bits[0];
            _mid = bits[1];
            _hi = bits[2];
            _flags = bits[3];
        }

        public Decimal(ReadOnlySpan<int> bits)
        {
            if (bits.Length != 4) throw new ArgumentException("Decimal span constructor requires a span of length four.");
            _lo = bits[0];
            _mid = bits[1];
            _hi = bits[2];
            _flags = bits[3];
        }

        private static decimal FromDouble(double value)
        {
            if (value == 0.0) return Zero;
            bool neg = value < 0.0;
            double abs = neg ? -value : value;
            byte scale = 0;
            while (scale < 9 && abs < 1e15 && abs != Math.Truncate(abs))
            {
                abs *= 10.0;
                scale++;
            }
            ulong mag = (ulong)Math.Round(abs);
            return new decimal(unchecked((int)(mag & 0xFFFFFFFFUL)), unchecked((int)(mag >> 32)), 0, neg, scale);
        }

        // ── Properties & Bits ────────────────────────────────────────────────────

        internal bool IsNegativeFlag => (_flags & unchecked((int)0x80000000)) != 0;
        public byte Scale => (byte)((_flags >> 16) & 0xFF);
        internal bool IsZero => _lo == 0 && _mid == 0 && _hi == 0;

        public static int[] GetBits(decimal d) => new int[] { d._lo, d._mid, d._hi, d._flags };

        public static int GetBits(decimal d, Span<int> destination)
        {
            if (destination.Length < 4) throw new ArgumentException("Destination is too short.");
            destination[0] = d._lo;
            destination[1] = d._mid;
            destination[2] = d._hi;
            destination[3] = d._flags;
            return 4;
        }

        public static bool TryGetBits(decimal d, Span<int> destination, out int valuesWritten)
        {
            if (destination.Length < 4) { valuesWritten = 0; return false; }
            destination[0] = d._lo;
            destination[1] = d._mid;
            destination[2] = d._hi;
            destination[3] = d._flags;
            valuesWritten = 4;
            return true;
        }

        // ── Implicit / Explicit Conversions ──────────────────────────────────────

        public static implicit operator decimal(byte value) => new decimal((int)value);
        public static implicit operator decimal(sbyte value) => new decimal((int)value);
        public static implicit operator decimal(short value) => new decimal((int)value);
        public static implicit operator decimal(ushort value) => new decimal((int)value);
        public static implicit operator decimal(char value) => new decimal((int)value);
        public static implicit operator decimal(int value) => new decimal(value);
        public static implicit operator decimal(uint value) => new decimal(value);
        public static implicit operator decimal(long value) => new decimal(value);
        public static implicit operator decimal(ulong value) => new decimal(value);
        public static explicit operator decimal(float value) => new decimal(value);
        public static explicit operator decimal(double value) => new decimal(value);

        public static explicit operator byte(decimal value) => ToByte(value);
        public static explicit operator sbyte(decimal value) => ToSByte(value);
        public static explicit operator char(decimal value) => (char)ToUInt16(value);
        public static explicit operator short(decimal value) => ToInt16(value);
        public static explicit operator ushort(decimal value) => ToUInt16(value);
        public static explicit operator int(decimal value) => ToInt32(value);
        public static explicit operator uint(decimal value) => ToUInt32(value);
        public static explicit operator long(decimal value) => ToInt64(value);
        public static explicit operator ulong(decimal value) => ToUInt64(value);
        public static explicit operator float(decimal value) => ToSingle(value);
        public static explicit operator double(decimal value) => ToDouble(value);

        public static byte ToByte(decimal value) => (byte)ToInt64(value);
        public static sbyte ToSByte(decimal value) => (sbyte)ToInt64(value);
        public static short ToInt16(decimal value) => (short)ToInt64(value);
        public static ushort ToUInt16(decimal value) => (ushort)ToInt64(value);
        public static int ToInt32(decimal value) => (int)ToInt64(value);
        public static uint ToUInt32(decimal value) => (uint)ToUInt64(value);
        public static long ToInt64(decimal value)
        {
            decimal t = Truncate(value);
            ulong mag = ((ulong)unchecked((uint)t._mid) << 32) | unchecked((uint)t._lo);
            return t.IsNegativeFlag ? unchecked((long)(0UL - mag)) : unchecked((long)mag);
        }
        public static ulong ToUInt64(decimal value)
        {
            decimal t = Truncate(value);
            return ((ulong)unchecked((uint)t._mid) << 32) | unchecked((uint)t._lo);
        }
        public static float ToSingle(decimal d) => (float)ToDouble(d);
        public static double ToDouble(decimal d) => ToDoubleInternal(d);

        public static long ToOACurrency(decimal value) => ToInt64(Multiply(value, new decimal(10000)));
        public static decimal FromOACurrency(long cy) => Divide(new decimal(cy), new decimal(10000));

        // ── Arithmetic & Math ────────────────────────────────────────────────────

        internal static decimal NegateInternal(decimal d)
            => d.IsZero ? d : new decimal(d._lo, d._mid, d._hi, !d.IsNegativeFlag, d.Scale);

        internal static decimal AbsInternal(decimal d)
            => d.IsNegativeFlag ? new decimal(d._lo, d._mid, d._hi, false, d.Scale) : d;

        internal static int SignInternal(decimal d)
            => d.IsZero ? 0 : (d.IsNegativeFlag ? -1 : 1);

        internal static double ToDoubleInternal(decimal d)
        {
            double mag = (double)unchecked((uint)d._lo)
                       + (double)unchecked((uint)d._mid) * 4294967296.0
                       + (double)unchecked((uint)d._hi) * 18446744073709551616.0;
            int sc = d.Scale;
            while (sc-- > 0) mag /= 10.0;
            return d.IsNegativeFlag ? -mag : mag;
        }

        private static readonly UInt128 MaxMantissa96 = new UInt128(0xFFFFFFFFUL, 0xFFFFFFFFFFFFFFFFUL);
        private static readonly UInt128 UInt128Ten = new UInt128(0UL, 10UL);
        private static readonly UInt128 MaxDiv10 = UInt128.MaxValue / UInt128Ten;

        private static UInt128 GetMantissa128(decimal d)
            => new UInt128((ulong)unchecked((uint)d._hi), ((ulong)unchecked((uint)d._mid) << 32) | unchecked((uint)d._lo));

        private static decimal Pack96(UInt128 mag, bool neg, int scale)
        {
            while ((mag > MaxMantissa96 && scale > 0) || scale > 28)
            {
                UInt128 q = mag / UInt128Ten;
                uint rem = (uint)(ulong)(mag - q * UInt128Ten);
                if (rem > 5 || (rem == 5 && (((ulong)q & 1UL) != 0)))
                    q += UInt128.One;
                mag = q;
                scale--;
            }
            if (mag > MaxMantissa96)
                throw new OverflowException("Value was either too large or too small for a Decimal.");
            if (mag == UInt128.Zero)
                return new decimal(0, 0, 0, false, (byte)scale);
            ulong lo64 = (ulong)mag;
            uint hi32 = (uint)(ulong)(mag >> 64);
            return new decimal(unchecked((int)(uint)lo64), unchecked((int)(uint)(lo64 >> 32)), unchecked((int)hi32), neg, (byte)scale);
        }

        private static void AlignScales(UInt128 m1, int s1, UInt128 m2, int s2, out UInt128 out1, out UInt128 out2, out int scale)
        {
            while (s1 < s2)
            {
                if (m1 <= MaxDiv10) { m1 *= UInt128Ten; s1++; }
                else { m2 /= UInt128Ten; s2--; }
            }
            while (s2 < s1)
            {
                if (m2 <= MaxDiv10) { m2 *= UInt128Ten; s2++; }
                else { m1 /= UInt128Ten; s1--; }
            }
            out1 = m1; out2 = m2; scale = s1;
        }

        internal static int CompareInternal(decimal a, decimal b)
        {
            if (a.IsZero && b.IsZero) return 0;
            bool negA = a.IsNegativeFlag && !a.IsZero;
            bool negB = b.IsNegativeFlag && !b.IsZero;
            if (negA != negB) return negA ? -1 : 1;
            AlignScales(GetMantissa128(a), a.Scale, GetMantissa128(b), b.Scale, out UInt128 ma, out UInt128 mb, out _);
            int cmp = ma < mb ? -1 : (ma > mb ? 1 : 0);
            return negA ? -cmp : cmp;
        }

        internal static decimal TruncateInternal(decimal d)
        {
            int scale = d.Scale;
            if (scale == 0 || d.IsZero) return d;
            uint u0 = unchecked((uint)d._lo);
            uint u1 = unchecked((uint)d._mid);
            uint u2 = unchecked((uint)d._hi);
            for (int s = 0; s < scale; s++)
            {
                ulong rem = u2;
                u2 = (uint)(rem / 10UL);
                rem = ((rem % 10UL) << 32) | u1;
                u1 = (uint)(rem / 10UL);
                rem = ((rem % 10UL) << 32) | u0;
                u0 = (uint)(rem / 10UL);
            }
            return new decimal(unchecked((int)u0), unchecked((int)u1), unchecked((int)u2), d.IsNegativeFlag, 0);
        }

        public static decimal Add(decimal d1, decimal d2)
        {
            if (d1.IsZero) return d2;
            if (d2.IsZero) return d1;
            AlignScales(GetMantissa128(d1), d1.Scale, GetMantissa128(d2), d2.Scale, out UInt128 m1, out UInt128 m2, out int scale);
            bool n1 = d1.IsNegativeFlag, n2 = d2.IsNegativeFlag;
            if (n1 == n2)
            {
                if (m1 > UInt128.MaxValue - m2) throw new OverflowException("Value was either too large or too small for a Decimal.");
                return Pack96(m1 + m2, n1, scale);
            }
            if (m1 >= m2) return Pack96(m1 - m2, n1, scale);
            return Pack96(m2 - m1, n2, scale);
        }

        public static decimal Subtract(decimal d1, decimal d2)
            => Add(d1, NegateInternal(d2));

        public static decimal Multiply(decimal d1, decimal d2)
        {
            if (d1.IsZero || d2.IsZero) return Zero;
            UInt128 m1 = GetMantissa128(d1), m2 = GetMantissa128(d2);
            int scale = d1.Scale + d2.Scale;
            bool neg = d1.IsNegativeFlag != d2.IsNegativeFlag;
            // Reduce scale/factors if product would overflow 128 bits
            while (m1 != UInt128.Zero && m2 > UInt128.MaxValue / m1)
            {
                if (scale == 0) throw new OverflowException("Value was either too large or too small for a Decimal.");
                if (m1 >= m2) m1 /= UInt128Ten; else m2 /= UInt128Ten;
                scale--;
            }
            return Pack96(m1 * m2, neg, scale);
        }

        public static decimal Divide(decimal d1, decimal d2)
        {
            if (d2.IsZero) throw new DivideByZeroException();
            if (d1.IsZero) return Zero;
            UInt128 m1 = GetMantissa128(d1), m2 = GetMantissa128(d2);
            int scale = d1.Scale - d2.Scale;
            bool neg = d1.IsNegativeFlag != d2.IsNegativeFlag;
            while (scale < 0)
            {
                if (m1 <= MaxDiv10) { m1 *= UInt128Ten; scale++; }
                else { m2 /= UInt128Ten; scale++; if (m2 == UInt128.Zero) throw new OverflowException(); }
            }
            while (scale < 28 && m1 <= MaxDiv10)
            {
                m1 *= UInt128Ten;
                scale++;
            }
            UInt128 q = m1 / m2;
            UInt128 rem = m1 - q * m2;
            if (rem != UInt128.Zero)
            {
                UInt128 twiceRem = rem <= (UInt128.MaxValue >> 1) ? (rem << 1) : UInt128.MaxValue;
                if (twiceRem > m2 || (twiceRem == m2 && (((ulong)q & 1UL) != 0)))
                    q += UInt128.One;
            }
            return Pack96(q, neg, scale);
        }

        public static decimal Remainder(decimal d1, decimal d2)
        {
            if (d2.IsZero) throw new DivideByZeroException();
            if (d1.IsZero) return Zero;
            AlignScales(GetMantissa128(d1), d1.Scale, GetMantissa128(d2), d2.Scale, out UInt128 m1, out UInt128 m2, out int scale);
            return Pack96(m1 % m2, d1.IsNegativeFlag, scale);
        }
        public static decimal Negate(decimal d) => NegateInternal(d);
        public static decimal Abs(decimal value) => AbsInternal(value);
        public static decimal Truncate(decimal d) => TruncateInternal(d);

        public static decimal Floor(decimal d)
        {
            if (d.Scale == 0 || d.IsZero) return d;
            decimal t = TruncateInternal(d);
            if (d.IsNegativeFlag && CompareInternal(d, t) != 0)
                return Subtract(t, One);
            return t;
        }

        public static decimal Ceiling(decimal d)
        {
            if (d.Scale == 0 || d.IsZero) return d;
            decimal t = TruncateInternal(d);
            if (!d.IsNegativeFlag && CompareInternal(d, t) != 0)
                return Add(t, One);
            return t;
        }

        public static decimal Round(decimal d) => Round(d, 0, MidpointRounding.ToEven);
        public static decimal Round(decimal d, int decimals) => Round(d, decimals, MidpointRounding.ToEven);
        public static decimal Round(decimal d, MidpointRounding mode) => Round(d, 0, mode);

        public static decimal Round(decimal d, int decimals, MidpointRounding mode)
        {
            if (decimals < 0 || decimals > 28)
                throw new ArgumentOutOfRangeException("decimals");
            if ((uint)mode > (uint)MidpointRounding.ToPositiveInfinity)
                throw new ArgumentException("Invalid MidpointRounding value.", "mode");

            int scale = d.Scale;
            if (scale <= decimals)
                return d;

            int drop = scale - decimals;
            UInt128 mant = GetMantissa128(d);
            UInt128 divisor = UInt128.One;
            for (int i = 0; i < drop; i++)
                divisor *= UInt128Ten;

            UInt128 q = mant / divisor;
            UInt128 rem = mant - q * divisor;
            if (rem != UInt128.Zero)
            {
                UInt128 half = divisor >> 1;
                bool roundUp;
                switch (mode)
                {
                    case MidpointRounding.ToEven:
                        roundUp = rem > half || (rem == half && (((ulong)q & 1UL) != 0));
                        break;
                    case MidpointRounding.AwayFromZero:
                        roundUp = rem >= half;
                        break;
                    case MidpointRounding.ToZero:
                        roundUp = false;
                        break;
                    case MidpointRounding.ToNegativeInfinity:
                        roundUp = d.IsNegativeFlag;
                        break;
                    case MidpointRounding.ToPositiveInfinity:
                        roundUp = !d.IsNegativeFlag;
                        break;
                    default:
                        roundUp = false;
                        break;
                }
                if (roundUp)
                    q += UInt128.One;
            }
            return Pack96(q, d.IsNegativeFlag, decimals);
        }

        public static decimal Clamp(decimal value, decimal min, decimal max) => CompareInternal(value, min) < 0 ? min : (CompareInternal(value, max) > 0 ? max : value);
        public static decimal CopySign(decimal value, decimal sign) => new decimal(value._lo, value._mid, value._hi, sign.IsNegativeFlag, value.Scale);
        public static decimal Max(decimal x, decimal y) => CompareInternal(x, y) >= 0 ? x : y;
        public static decimal Min(decimal x, decimal y) => CompareInternal(x, y) <= 0 ? x : y;
        public static decimal MaxMagnitude(decimal x, decimal y) => CompareInternal(AbsInternal(x), AbsInternal(y)) >= 0 ? x : y;
        public static decimal MinMagnitude(decimal x, decimal y) => CompareInternal(AbsInternal(x), AbsInternal(y)) <= 0 ? x : y;
        public static int Sign(decimal d) => SignInternal(d);

        public static bool IsCanonical(decimal value) => true;
        public static bool IsNegative(decimal value) => value.IsNegativeFlag;
        public static bool IsPositive(decimal value) => !value.IsNegativeFlag;
        public static bool IsInteger(decimal value) => CompareInternal(value, TruncateInternal(value)) == 0;
        public static bool IsEvenInteger(decimal value) => IsInteger(value) && (TruncateInternal(value)._lo & 1) == 0;
        public static bool IsOddInteger(decimal value) => IsInteger(value) && (TruncateInternal(value)._lo & 1) != 0;

        public TypeCode GetTypeCode() => TypeCode.Decimal;
        public static int Compare(decimal d1, decimal d2) => CompareInternal(d1, d2);
        public int CompareTo(decimal value) => CompareInternal(this, value);
        public bool Equals(decimal value) => CompareInternal(this, value) == 0;
        public static bool Equals(decimal d1, decimal d2) => CompareInternal(d1, d2) == 0;
        public override int GetHashCode() => ToDoubleInternal(this).GetHashCode();

        // ── Operators ────────────────────────────────────────────────────────────

        public static decimal operator +(decimal d) => d;
        public static decimal operator -(decimal d) => NegateInternal(d);
        public static decimal operator ++(decimal d) => Add(d, One);
        public static decimal operator --(decimal d) => Subtract(d, One);
        public static decimal operator +(decimal d1, decimal d2) => Add(d1, d2);
        public static decimal operator -(decimal d1, decimal d2) => Subtract(d1, d2);
        public static decimal operator *(decimal d1, decimal d2) => Multiply(d1, d2);
        public static decimal operator /(decimal d1, decimal d2) => Divide(d1, d2);
        public static decimal operator %(decimal d1, decimal d2) => Remainder(d1, d2);
        public static bool operator ==(decimal d1, decimal d2) => CompareInternal(d1, d2) == 0;
        public static bool operator !=(decimal d1, decimal d2) => CompareInternal(d1, d2) != 0;
        public static bool operator <(decimal d1, decimal d2) => CompareInternal(d1, d2) < 0;
        public static bool operator <=(decimal d1, decimal d2) => CompareInternal(d1, d2) <= 0;
        public static bool operator >(decimal d1, decimal d2) => CompareInternal(d1, d2) > 0;
        public static bool operator >=(decimal d1, decimal d2) => CompareInternal(d1, d2) >= 0;

        // ── Formatting & Parsing ─────────────────────────────────────────────────

        public string ToString(IFormatProvider provider) => ToString();
        public string ToString(string format) => ToString();
        public string ToString(string format, IFormatProvider provider) => ToString();

        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format = default, IFormatProvider provider = null)
        {
            string s = ToString();
            if (destination.Length < s.Length) { charsWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) destination[i] = s[i];
            charsWritten = s.Length;
            return true;
        }

        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format = default, IFormatProvider provider = null)
        {
            string s = ToString();
            if (utf8Destination.Length < s.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) utf8Destination[i] = (byte)s[i];
            bytesWritten = s.Length;
            return true;
        }

        public static decimal Parse(string s) => Parse(s, NumberStyles.Number, null);
        public static decimal Parse(string s, NumberStyles style) => Parse(s, style, null);
        public static decimal Parse(string s, IFormatProvider provider) => Parse(s, NumberStyles.Number, provider);
        public static decimal Parse(string s, NumberStyles style, IFormatProvider provider)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (!TryParse(s, style, provider, out decimal r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }
        public static decimal Parse(ReadOnlySpan<char> s, IFormatProvider provider = null) => Parse(s, NumberStyles.Number, provider);
        public static decimal Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(s, style, provider, out decimal r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }
        public static decimal Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider = null) => Parse(utf8Text, NumberStyles.Number, provider);
        public static decimal Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out decimal r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }

        public static bool TryParse(string s, out decimal result) => TryParse(s, NumberStyles.Number, null, out result);
        public static bool TryParse(string s, IFormatProvider provider, out decimal result) => TryParse(s, NumberStyles.Number, provider, out result);
        public static bool TryParse(string s, NumberStyles style, IFormatProvider provider, out decimal result)
        {
            if (s == null) { result = Zero; return false; }
            return TryParsePartial(s, style, provider, out result, out int c) && c == s.Length;
        }
        public static bool TryParse(ReadOnlySpan<char> s, out decimal result) => TryParse(s, NumberStyles.Number, null, out result);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider provider, out decimal result) => TryParse(s, NumberStyles.Number, provider, out result);
        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out decimal result)
            => TryParsePartial(s, style, provider, out result, out int c) && c == s.Length;
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out decimal result) => TryParse(utf8Text, NumberStyles.Number, null, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider, out decimal result) => TryParse(utf8Text, NumberStyles.Number, provider, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out decimal result)
            => TryParsePartial(utf8Text, style, provider, out result, out int c) && c == utf8Text.Length;

        public static bool TryParsePartial(string s, NumberStyles style, IFormatProvider provider, out decimal result, out int charsConsumed)
        {
            if (s == null) { result = Zero; charsConsumed = 0; return false; }
            return TryParsePartial(s.AsSpan(), style, provider, out result, out charsConsumed);
        }

        public static bool TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out decimal result, out int bytesConsumed)
        {
            char[] buf = new char[utf8Text.Length];
            for (int i = 0; i < utf8Text.Length; i++) buf[i] = (char)utf8Text[i];
            return TryParsePartial(new ReadOnlySpan<char>(buf), style, provider, out result, out bytesConsumed);
        }

        public static bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out decimal result, out int charsConsumed)
        {
            result = Zero;
            charsConsumed = 0;
            int len = s.Length;
            int i = 0;
            if ((style & NumberStyles.AllowLeadingWhite) != 0)
                while (i < len && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
            if (i >= len) return false;

            bool neg = false;
            if ((style & NumberStyles.AllowLeadingSign) != 0)
            {
                if (s[i] == '-') { neg = true; i++; }
                else if (s[i] == '+') { i++; }
            }

            // 96 位无符号十进制尾数收集（最多 29 位有效数字 + 精确十进制指数 + 银行家舍入）
            uint lo = 0, mid = 0, hi = 0;
            int totalDigits = 0;
            int sigDigits = 0;
            long decExp = 0;
            bool mantissaFull = false;
            int firstDiscarded = -1;
            bool stickyDiscarded = false;

            while (i < len && s[i] >= '0' && s[i] <= '9')
            {
                uint d = (uint)(s[i] - '0');
                totalDigits++;
                if (sigDigits > 0 || d != 0)
                {
                    if (!mantissaFull && TryMulAdd10(ref lo, ref mid, ref hi, d))
                    {
                        sigDigits++;
                    }
                    else
                    {
                        if (!mantissaFull)
                        {
                            mantissaFull = true;
                            firstDiscarded = (int)d;
                        }
                        else if (d != 0)
                        {
                            stickyDiscarded = true;
                        }
                        decExp++;
                    }
                }
                i++;
            }

            if (i < len && s[i] == '.' && (style & NumberStyles.AllowDecimalPoint) != 0)
            {
                i++;
                while (i < len && s[i] >= '0' && s[i] <= '9')
                {
                    uint d = (uint)(s[i] - '0');
                    totalDigits++;
                    if (sigDigits > 0 || d != 0)
                    {
                        if (!mantissaFull && TryMulAdd10(ref lo, ref mid, ref hi, d))
                        {
                            sigDigits++;
                            decExp--;
                        }
                        else
                        {
                            if (!mantissaFull)
                            {
                                mantissaFull = true;
                                firstDiscarded = (int)d;
                            }
                            else if (d != 0)
                            {
                                stickyDiscarded = true;
                            }
                        }
                    }
                    else
                    {
                        // 小数点后的前导零（如 0.001 / 0.00）必须推进负十进制指数以保留标度与量级
                        decExp--;
                    }
                    i++;
                }
            }

            if (totalDigits == 0) return false;

            if (i < len && (s[i] == 'e' || s[i] == 'E') && (style & NumberStyles.AllowExponent) != 0)
            {
                int saved = i++;
                bool expNeg = false;
                if (i < len && s[i] == '-') { expNeg = true; i++; }
                else if (i < len && s[i] == '+') { i++; }
                long expVal = 0;
                int expDigits = 0;
                while (i < len && s[i] >= '0' && s[i] <= '9')
                {
                    if (expVal < 1000000L)
                        expVal = expVal * 10L + (s[i] - '0');
                    expDigits++;
                    i++;
                }
                if (expDigits == 0) i = saved;
                else decExp += expNeg ? -expVal : expVal;
            }

            if ((style & NumberStyles.AllowTrailingWhite) != 0)
                while (i < len && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;

            // 数值为 0：保留有效小数标度（如 0.00 标度为 2，上限 28）与符号
            if (lo == 0 && mid == 0 && hi == 0)
            {
                long zScale = -decExp;
                if (zScale < 0) zScale = 0;
                if (zScale > 28) zScale = 28;
                result = new decimal(0, 0, 0, neg, (byte)zScale);
                charsConsumed = i;
                return true;
            }

            // 正指数：必须通过乘 10 吸收到 96 位尾数内，否则溢出返回 false
            if (decExp > 0)
            {
                if (mantissaFull)
                    return false;
                while (decExp > 0)
                {
                    if (!TryMulAdd10(ref lo, ref mid, ref hi, 0u))
                        return false;
                    decExp--;
                }
            }

            // 负指数：scale <= 28 直接对截断位做一次银行家舍入；scale > 28 合并截断粘滞位后统一缩放到 28
            long scale = -decExp;
            if (scale <= 28)
            {
                if (firstDiscarded > 5 || (firstDiscarded == 5 && (stickyDiscarded || (lo & 1u) != 0)))
                {
                    if (!TryAddUInt(ref lo, ref mid, ref hi, 1u))
                    {
                        if (scale == 0) return false;
                        // (Max96 + 1) / 10 = 7922816251426433759354395033.6，进位为 ...34
                        Div10(ref lo, ref mid, ref hi);
                        TryAddUInt(ref lo, ref mid, ref hi, 1u);
                        scale--;
                    }
                }
            }
            else
            {
                if (scale > 60)
                {
                    result = new decimal(0, 0, 0, neg, 0);
                    charsConsumed = i;
                    return true;
                }
                uint lastRem = 0;
                bool sticky = (firstDiscarded > 0) || stickyDiscarded;
                while (scale > 28 && (lo != 0 || mid != 0 || hi != 0))
                {
                    if (lastRem != 0) sticky = true;
                    lastRem = Div10(ref lo, ref mid, ref hi);
                    scale--;
                }
                if (scale > 28) scale = 28;
                if (lastRem > 5 || (lastRem == 5 && (sticky || (lo & 1u) != 0)))
                {
                    if (!TryAddUInt(ref lo, ref mid, ref hi, 1u))
                    {
                        if (scale == 0) return false;
                        Div10(ref lo, ref mid, ref hi);
                        TryAddUInt(ref lo, ref mid, ref hi, 1u);
                        scale--;
                    }
                }
            }

            result = new decimal(unchecked((int)lo), unchecked((int)mid), unchecked((int)hi), neg, (byte)scale);
            charsConsumed = i;
            return true;
        }

        private static bool TryMulAdd10(ref uint lo, ref uint mid, ref uint hi, uint add)
        {
            ulong t0 = (ulong)lo * 10UL + add;
            ulong t1 = (ulong)mid * 10UL + (t0 >> 32);
            ulong t2 = (ulong)hi * 10UL + (t1 >> 32);
            if ((t2 >> 32) != 0) return false;
            lo = (uint)t0;
            mid = (uint)t1;
            hi = (uint)t2;
            return true;
        }

        private static bool TryAddUInt(ref uint lo, ref uint mid, ref uint hi, uint add)
        {
            ulong t0 = (ulong)lo + add;
            ulong t1 = (ulong)mid + (t0 >> 32);
            ulong t2 = (ulong)hi + (t1 >> 32);
            if ((t2 >> 32) != 0) return false;
            lo = (uint)t0;
            mid = (uint)t1;
            hi = (uint)t2;
            return true;
        }

        private static uint Div10(ref uint lo, ref uint mid, ref uint hi)
        {
            ulong rem = hi;
            hi = (uint)(rem / 10UL);
            rem = ((rem % 10UL) << 32) | mid;
            mid = (uint)(rem / 10UL);
            rem = ((rem % 10UL) << 32) | lo;
            lo = (uint)(rem / 10UL);
            return (uint)(rem % 10UL);
        }

        /// <summary>将十进制数格式化为标准字符串（支持任意 96 位尾数与 0~28 位小数标度）。</summary>
        public override string ToString()
        {
            bool neg = (_flags & unchecked((int)0x80000000)) != 0;
            int scale = (_flags >> 16) & 0xFF;

            uint u0 = unchecked((uint)_lo);
            uint u1 = unchecked((uint)_mid);
            uint u2 = unchecked((uint)_hi);

            char[] digits = new char[32];
            int count = 0;

            if (u0 == 0 && u1 == 0 && u2 == 0)
            {
                digits[count++] = '0';
            }
            else
            {
                while (u0 != 0 || u1 != 0 || u2 != 0)
                {
                    ulong rem = u2;
                    u2 = (uint)(rem / 10UL);
                    rem = ((rem % 10UL) << 32) | u1;
                    u1 = (uint)(rem / 10UL);
                    rem = ((rem % 10UL) << 32) | u0;
                    u0 = (uint)(rem / 10UL);
                    digits[count++] = (char)('0' + (int)(rem % 10UL));
                }
            }

            var sb = new StringBuilder(count + 4);
            if (neg && !(count == 1 && digits[0] == '0'))
                sb.Append('-');

            if (scale == 0)
            {
                for (int i = count - 1; i >= 0; i--)
                    sb.Append(digits[i]);
            }
            else if (scale >= count)
            {
                sb.Append('0');
                sb.Append('.');
                for (int i = 0; i < scale - count; i++)
                    sb.Append('0');
                for (int i = count - 1; i >= 0; i--)
                    sb.Append(digits[i]);
            }
            else
            {
                for (int i = count - 1; i >= scale; i--)
                    sb.Append(digits[i]);
                sb.Append('.');
                for (int i = scale - 1; i >= 0; i--)
                    sb.Append(digits[i]);
            }

            return sb.ToString();
        }
    }
}
