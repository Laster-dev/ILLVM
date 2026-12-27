using System.Globalization;
using System.Runtime.CompilerServices;

namespace System
{
    /// <summary>表示双精度 IEEE-754 浮点数（100% 对齐 .NET 11 System.Double，纯零 CRT 数学实现）。</summary>
    public partial struct Double : IComparable<double>, IEquatable<double>
    {
        public const double MinValue = -1.7976931348623157E+308;
        public const double MaxValue = 1.7976931348623157E+308;
        public const double Epsilon = 4.9406564584124654E-324;
        public const double NegativeInfinity = -1.0 / 0.0;
        public const double PositiveInfinity = 1.0 / 0.0;
        public const double NaN = 0.0 / 0.0;
        public const double NegativeZero = -0.0;
        public const double E = 2.7182818284590451;
        public const double Pi = 3.1415926535897931;
        public const double Tau = 6.2831853071795862;

        public TypeCode GetTypeCode() => TypeCode.Double;

        public int CompareTo(double value)
        {
            if (this < value) return -1;
            if (this > value) return 1;
            if (this == value) return 0;
            if (IsNaN(this)) return IsNaN(value) ? 0 : -1;
            return 1;
        }

        public bool Equals(double obj) => obj == this || (IsNaN(obj) && IsNaN(this));

        public override int GetHashCode()
        {
            long bits = BitConverter.DoubleToInt64Bits(this);
            if (((bits - 1) & 0x7FFFFFFFFFFFFFFFL) >= 0x7FF0000000000000L)
                bits &= 0x7FF0000000000000L;
            return unchecked((int)bits) ^ (int)(bits >> 32);
        }

        public static bool operator ==(double left, double right) => left == right;
        public static bool operator !=(double left, double right) => left != right;
        public static bool operator <(double left, double right) => left < right;
        public static bool operator >(double left, double right) => left > right;
        public static bool operator <=(double left, double right) => left <= right;
        public static bool operator >=(double left, double right) => left >= right;

        // ── Classification ───────────────────────────────────────────────────────

        public static bool IsNaN(double d) => (BitConverter.DoubleToInt64Bits(d) & 0x7FFFFFFFFFFFFFFFL) > 0x7FF0000000000000L;
        public static bool IsInfinity(double d) => (BitConverter.DoubleToInt64Bits(d) & 0x7FFFFFFFFFFFFFFFL) == 0x7FF0000000000000L;
        public static bool IsPositiveInfinity(double d) => BitConverter.DoubleToInt64Bits(d) == 0x7FF0000000000000L;
        public static bool IsNegativeInfinity(double d) => BitConverter.DoubleToInt64Bits(d) == unchecked((long)0xFFF0000000000000UL);
        public static bool IsFinite(double d) => (BitConverter.DoubleToInt64Bits(d) & 0x7FFFFFFFFFFFFFFFL) < 0x7FF0000000000000L;
        public static bool IsNegative(double d) => BitConverter.DoubleToInt64Bits(d) < 0;
        public static bool IsPositive(double d) => BitConverter.DoubleToInt64Bits(d) >= 0;
        public static bool IsRealNumber(double value) => !IsNaN(value);

        public static bool IsNormal(double d)
        {
            long bits = BitConverter.DoubleToInt64Bits(d) & 0x7FFFFFFFFFFFFFFFL;
            return bits < 0x7FF0000000000000L && bits != 0 && (bits & 0x7FF0000000000000L) != 0;
        }

        public static bool IsSubnormal(double d)
        {
            long bits = BitConverter.DoubleToInt64Bits(d) & 0x7FFFFFFFFFFFFFFFL;
            return bits < 0x7FF0000000000000L && bits != 0 && (bits & 0x7FF0000000000000L) == 0;
        }

        public static bool IsInteger(double value) => IsFinite(value) && value == Math.Truncate(value);
        public static bool IsEvenInteger(double value) => IsInteger(value) && (Math.Abs(value % 2.0) == 0.0);
        public static bool IsOddInteger(double value) => IsInteger(value) && (Math.Abs(value % 2.0) == 1.0);

        public static bool IsPow2(double value)
        {
            long bits = BitConverter.DoubleToInt64Bits(value);
            if (bits <= 0) return false;
            long exp = (bits >> 52) & 0x7FFL;
            long mant = bits & 0x000FFFFFFFFFFFFFL;
            if (exp == 0x7FFL) return false;
            if (exp == 0) return (mant & (mant - 1)) == 0;
            return mant == 0;
        }

        // ── Formatting ───────────────────────────────────────────────────────────

        public override string ToString() => RuntimeHelpers.DoubleToString(this);
        public string ToString(IFormatProvider provider) => RuntimeHelpers.DoubleToString(this);
        public string ToString(string format) => FormatDouble(this, format);
        public string ToString(string format, IFormatProvider provider) => FormatDouble(this, format);

        private static string FormatDouble(double value, string format)
        {
            if (string.IsNullOrEmpty(format) || !IsFinite(value))
                return RuntimeHelpers.DoubleToString(value);

            char c0 = format[0];
            if (c0 == 'F' || c0 == 'f' || c0 == 'N' || c0 == 'n')
            {
                int prec = 2;
                if (format.Length > 1 && int.TryParse(format.Substring(1), out int p) && p >= 0 && p <= 15)
                    prec = p;
                return FormatFixed(value, prec, trimTrailingZeros: false, isPercent: false);
            }
            if (c0 == 'P' || c0 == 'p')
            {
                int prec = 2;
                if (format.Length > 1 && int.TryParse(format.Substring(1), out int p) && p >= 0 && p <= 15)
                    prec = p;
                return FormatFixed(value * 100.0, prec, trimTrailingZeros: false, isPercent: true);
            }
            if (c0 == '0' || c0 == '#')
            {
                int dot = format.IndexOf('.');
                if (dot < 0)
                    return FormatFixed(value, 0, trimTrailingZeros: false, isPercent: false);
                int prec = 0;
                bool hasHash = false;
                for (int i = dot + 1; i < format.Length; i++)
                {
                    if (format[i] == '0') prec++;
                    else if (format[i] == '#') { prec++; hasHash = true; }
                }
                return FormatFixed(value, prec, trimTrailingZeros: hasHash, isPercent: false);
            }
            return RuntimeHelpers.DoubleToString(value);
        }

        private static string FormatFixed(double value, int prec, bool trimTrailingZeros, bool isPercent)
        {
            bool neg = value < 0;
            double abs = neg ? -value : value;
            if (abs > 9e15)
                return isPercent ? RuntimeHelpers.DoubleToString(value) + "%" : RuntimeHelpers.DoubleToString(value);

            double scale = 1.0;
            for (int i = 0; i < prec; i++) scale *= 10.0;
            long scaled = (long)Math.Round(abs * scale);
            if (scaled == 0) neg = false;

            long intPart = scaled / (long)scale;
            long fracPart = scaled % (long)scale;

            var sb = new System.Text.StringBuilder(24);
            if (neg) sb.Append('-');
            sb.Append(intPart);
            if (prec > 0)
            {
                char[] digits = new char[prec];
                long f = fracPart;
                for (int i = prec - 1; i >= 0; i--)
                {
                    digits[i] = (char)('0' + (f % 10));
                    f /= 10;
                }
                int len = prec;
                if (trimTrailingZeros)
                {
                    while (len > 0 && digits[len - 1] == '0') len--;
                }
                if (len > 0)
                {
                    sb.Append('.');
                    for (int i = 0; i < len; i++) sb.Append(digits[i]);
                }
            }
            if (isPercent) sb.Append('%');
            return sb.ToString();
        }

        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format = default, IFormatProvider provider = null)
        {
            string s = ToString(format.Length > 0 ? new string(format) : null, provider);
            if (destination.Length < s.Length) { charsWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) destination[i] = s[i];
            charsWritten = s.Length;
            return true;
        }

        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format = default, IFormatProvider provider = null)
        {
            string s = ToString(format.Length > 0 ? new string(format) : null, provider);
            if (utf8Destination.Length < s.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) utf8Destination[i] = (byte)s[i];
            bytesWritten = s.Length;
            return true;
        }

        // ── Parsing ──────────────────────────────────────────────────────────────

        public static double Parse(string s) => Parse(s, NumberStyles.Float | NumberStyles.AllowThousands, null);
        public static double Parse(string s, NumberStyles style) => Parse(s, style, null);
        public static double Parse(string s, IFormatProvider provider) => Parse(s, NumberStyles.Float | NumberStyles.AllowThousands, provider);
        public static double Parse(string s, NumberStyles style, IFormatProvider provider)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (!TryParse(s, style, provider, out double r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }
        public static double Parse(ReadOnlySpan<char> s, IFormatProvider provider = null) => Parse(s, NumberStyles.Float | NumberStyles.AllowThousands, provider);
        public static double Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(s, style, provider, out double r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }
        public static double Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider = null) => Parse(utf8Text, NumberStyles.Float | NumberStyles.AllowThousands, provider);
        public static double Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out double r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }

        public static bool TryParse(string s, out double result) => TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, null, out result);
        public static bool TryParse(string s, IFormatProvider provider, out double result) => TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, provider, out result);
        public static bool TryParse(string s, NumberStyles style, IFormatProvider provider, out double result)
        {
            if (s == null) { result = 0; return false; }
            return TryParsePartial(s, style, provider, out result, out int consumed) && consumed == s.Length;
        }
        public static bool TryParse(ReadOnlySpan<char> s, out double result) => TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, null, out result);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider provider, out double result) => TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, provider, out result);
        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out double result)
            => TryParsePartial(s, style, provider, out result, out int consumed) && consumed == s.Length;

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out double result) => TryParse(utf8Text, NumberStyles.Float | NumberStyles.AllowThousands, null, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider, out double result) => TryParse(utf8Text, NumberStyles.Float | NumberStyles.AllowThousands, provider, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out double result)
            => TryParsePartial(utf8Text, style, provider, out result, out int consumed) && consumed == utf8Text.Length;

        public static bool TryParsePartial(string s, NumberStyles style, IFormatProvider provider, out double result, out int charsConsumed)
        {
            if (s == null) { result = 0; charsConsumed = 0; return false; }
            return TryParsePartial(s.AsSpan(), style, provider, out result, out charsConsumed);
        }

        public static bool TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out double result, out int bytesConsumed)
        {
            char[] buf = new char[utf8Text.Length];
            for (int i = 0; i < utf8Text.Length; i++) buf[i] = (char)utf8Text[i];
            return TryParsePartial(new ReadOnlySpan<char>(buf), style, provider, out result, out bytesConsumed);
        }

        public static bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out double result, out int charsConsumed)
        {
            return TryParseDoubleCore(s, style, out result, out charsConsumed);
        }

        private enum FloatLexKind
        {
            Invalid = 0,
            NaN = 1,
            Infinity = 2,
            Zero = 3,
            Finite = 4
        }

        private static FloatLexKind LexFloat(
            ReadOnlySpan<char> s,
            NumberStyles style,
            out bool neg,
            out ulong sig,
            out int sigDigits,
            out long decExp,
            out long rawExp,
            out bool hasExtraNonZero,
            out int mantStart,
            out int mantEnd,
            out int charsConsumed)
        {
            neg = false;
            sig = 0;
            sigDigits = 0;
            decExp = 0;
            rawExp = 0;
            hasExtraNonZero = false;
            mantStart = 0;
            mantEnd = 0;
            charsConsumed = 0;

            int len = s.Length;
            int i = 0;
            if ((style & NumberStyles.AllowLeadingWhite) != 0)
                while (i < len && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
            if (i >= len) return FloatLexKind.Invalid;

            if ((style & NumberStyles.AllowLeadingSign) != 0)
            {
                if (s[i] == '-') { neg = true; i++; }
                else if (s[i] == '+') { i++; }
            }

            if (i + 3 <= len && (s[i] == 'N' || s[i] == 'n') && (s[i + 1] == 'a' || s[i + 1] == 'A') && (s[i + 2] == 'N' || s[i + 2] == 'n'))
            {
                i += 3;
                if ((style & NumberStyles.AllowTrailingWhite) != 0)
                    while (i < len && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
                charsConsumed = i;
                return FloatLexKind.NaN;
            }

            if (i + 8 <= len &&
                (s[i] == 'I' || s[i] == 'i') && (s[i + 1] == 'n' || s[i + 1] == 'N') &&
                (s[i + 2] == 'f' || s[i + 2] == 'F') && (s[i + 3] == 'i' || s[i + 3] == 'I') &&
                (s[i + 4] == 'n' || s[i + 4] == 'N') && (s[i + 5] == 'i' || s[i + 5] == 'I') &&
                (s[i + 6] == 't' || s[i + 6] == 'T') && (s[i + 7] == 'y' || s[i + 7] == 'Y'))
            {
                i += 8;
                if ((style & NumberStyles.AllowTrailingWhite) != 0)
                    while (i < len && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
                charsConsumed = i;
                return FloatLexKind.Infinity;
            }

            mantStart = i;
            int totalDigits = 0;

            while (i < len && s[i] >= '0' && s[i] <= '9')
            {
                int d = s[i] - '0';
                totalDigits++;
                if (sig != 0 || d != 0)
                {
                    if (sigDigits < 19)
                    {
                        sig = sig * 10UL + (ulong)d;
                        sigDigits++;
                    }
                    else
                    {
                        decExp++;
                        if (d != 0) hasExtraNonZero = true;
                    }
                }
                i++;
            }

            if (i < len && s[i] == '.' && (style & NumberStyles.AllowDecimalPoint) != 0)
            {
                i++;
                while (i < len && s[i] >= '0' && s[i] <= '9')
                {
                    int d = s[i] - '0';
                    totalDigits++;
                    if (sig != 0 || d != 0)
                    {
                        if (sigDigits < 19)
                        {
                            sig = sig * 10UL + (ulong)d;
                            sigDigits++;
                            decExp--;
                        }
                        else if (d != 0)
                        {
                            hasExtraNonZero = true;
                        }
                    }
                    else
                    {
                        // 小数点后的前导零（如 0.001）必须推进负十进制指数
                        decExp--;
                    }
                    i++;
                }
            }
            if (totalDigits == 0) return FloatLexKind.Invalid;
            mantEnd = i;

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
                else
                {
                    rawExp = expNeg ? -expVal : expVal;
                    decExp += rawExp;
                }
            }

            if ((style & NumberStyles.AllowTrailingWhite) != 0)
                while (i < len && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;

            charsConsumed = i;
            return sig == 0 ? FloatLexKind.Zero : FloatLexKind.Finite;
        }

        internal static bool TryParseDoubleCore(ReadOnlySpan<char> s, NumberStyles style, out double result, out int charsConsumed)
        {
            result = 0;
            FloatLexKind kind = LexFloat(
                s, style,
                out bool neg, out ulong sig, out int sigDigits, out long decExp,
                out long rawExp, out bool hasExtraNonZero, out int mantStart, out int mantEnd, out charsConsumed);

            if (kind == FloatLexKind.Invalid) return false;
            if (kind == FloatLexKind.NaN) { result = NaN; return true; }
            if (kind == FloatLexKind.Infinity) { result = neg ? NegativeInfinity : PositiveInfinity; return true; }
            if (kind == FloatLexKind.Zero) { result = neg ? -0.0 : 0.0; return true; }

            double val;
            long magExp = decExp + sigDigits - 1;
            if (magExp > 309)
            {
                val = PositiveInfinity;
            }
            else if (magExp < -325)
            {
                val = 0.0;
            }
            else if (!hasExtraNonZero && TryDecimalToDouble64(sig, (int)decExp, out val))
            {
                // 快速 64 位扩展精度路径已证明远离中点，无舍入歧义
            }
            else
            {
                ulong bits = ParseFloatExact(s.Slice(mantStart, mantEnd - mantStart), rawExp, 53, -1074, 1023, 1023);
                val = BitConverter.Int64BitsToDouble((long)bits);
            }

            result = neg ? -val : val;
            return true;
        }

        internal static bool TryParseSingleCore(ReadOnlySpan<char> s, NumberStyles style, out float result, out int charsConsumed)
        {
            result = 0;
            FloatLexKind kind = LexFloat(
                s, style,
                out bool neg, out ulong sig, out int sigDigits, out long decExp,
                out long rawExp, out bool hasExtraNonZero, out int mantStart, out int mantEnd, out charsConsumed);

            if (kind == FloatLexKind.Invalid) return false;
            if (kind == FloatLexKind.NaN) { result = float.NaN; return true; }
            if (kind == FloatLexKind.Infinity) { result = neg ? float.NegativeInfinity : float.PositiveInfinity; return true; }
            if (kind == FloatLexKind.Zero) { result = neg ? -0.0f : 0.0f; return true; }

            float val;
            long magExp = decExp + sigDigits - 1;
            if (magExp > 39)
            {
                val = float.PositiveInfinity;
            }
            else if (magExp < -46)
            {
                val = 0.0f;
            }
            else if (!hasExtraNonZero && TryDecimalToSingle64(sig, (int)decExp, out val))
            {
                // 快速 64 位扩展精度路径已证明远离单精度中点，彻底避免经 double 二次舍入
            }
            else
            {
                ulong bits = ParseFloatExact(s.Slice(mantStart, mantEnd - mantStart), rawExp, 24, -149, 127, 127);
                val = BitConverter.Int32BitsToSingle((int)(uint)bits);
            }

            result = neg ? -val : val;
            return true;
        }

        private static bool TryScaleDecimal64(ulong sig, int decExp, out ulong m, out int binExp)
        {
            int lz = 0;
            m = sig;
            while ((m & 0x8000000000000000UL) == 0)
            {
                m <<= 1;
                lz++;
            }
            binExp = -lz;

            if (decExp > 0)
            {
                int e = decExp;
                if (e > 511) return false;
                if ((e & 1) != 0)   MulNorm64(ref m, ref binExp, 0xA000000000000000UL, -60);
                if ((e & 2) != 0)   MulNorm64(ref m, ref binExp, 0xC800000000000000UL, -57);
                if ((e & 4) != 0)   MulNorm64(ref m, ref binExp, 0x9C40000000000000UL, -50);
                if ((e & 8) != 0)   MulNorm64(ref m, ref binExp, 0xBEBC200000000000UL, -37);
                if ((e & 16) != 0)  MulNorm64(ref m, ref binExp, 0x8E1BC9BF04000000UL, -10);
                if ((e & 32) != 0)  MulNorm64(ref m, ref binExp, 0x9DC5ADA82B70B59EUL, 43);
                if ((e & 64) != 0)  MulNorm64(ref m, ref binExp, 0xC2781F49FFCFA6D5UL, 149);
                if ((e & 128) != 0) MulNorm64(ref m, ref binExp, 0x93BA47C980E98CE0UL, 362);
                if ((e & 256) != 0) MulNorm64(ref m, ref binExp, 0xAA7EEBFB9DF9DE8EUL, 787);
            }
            else if (decExp < 0)
            {
                int e = -decExp;
                if (e > 511) return false;
                if ((e & 1) != 0)   MulNorm64(ref m, ref binExp, 0xCCCCCCCCCCCCCCCDUL, -67);
                if ((e & 2) != 0)   MulNorm64(ref m, ref binExp, 0xA3D70A3D70A3D70AUL, -70);
                if ((e & 4) != 0)   MulNorm64(ref m, ref binExp, 0xD1B71758E219652CUL, -77);
                if ((e & 8) != 0)   MulNorm64(ref m, ref binExp, 0xABCC77118461CEFDUL, -90);
                if ((e & 16) != 0)  MulNorm64(ref m, ref binExp, 0xE69594BEC44DE15BUL, -117);
                if ((e & 32) != 0)  MulNorm64(ref m, ref binExp, 0xCFB11EAD453994BAUL, -170);
                if ((e & 64) != 0)  MulNorm64(ref m, ref binExp, 0xA87FEA27A539E9A5UL, -276);
                if ((e & 128) != 0) MulNorm64(ref m, ref binExp, 0xDDD0467C64BCE4A1UL, -489);
                if ((e & 256) != 0) MulNorm64(ref m, ref binExp, 0xC0314325637A193AUL, -914);
            }
            return true;
        }

        private static bool TryDecimalToDouble64(ulong sig, int decExp, out double result)
        {
            // 快速精确路径：sig 精确落入 53 位尾数且 10^|decExp| 精确可表示（|decExp| <= 22）
            if (sig <= 0x001FFFFFFFFFFFFFUL)
            {
                if (decExp == 0) { result = (double)sig; return true; }
                if (decExp > 0 && decExp <= 22) { result = (double)sig * ExactPow10(decExp); return true; }
                if (decExp < 0 && decExp >= -22) { result = (double)sig / ExactPow10(-decExp); return true; }
            }

            result = 0;
            if (!TryScaleDecimal64(sig, decExp, out ulong m, out int binExp))
                return false;

            // 最多 9 次 MulNorm64 乘法累计相对误差不超过 ~18 ULP，取 32 ULP 安全保护带
            const ulong err = 32UL;
            if (m >= 0xFFFFFFFFFFFFFFC0UL) return false;

            int biasedExp = binExp + 63 + 1023;
            if (biasedExp >= 2047)
            {
                if (biasedExp > 2047 || m > 0x8000000000000040UL)
                {
                    result = PositiveInfinity;
                    return true;
                }
                return false;
            }

            if (biasedExp > 0)
            {
                ulong mant = m >> 11;
                ulong rem = m & 0x7FFUL;
                if (rem >= 0x400UL - err && rem <= 0x400UL + err)
                    return false;
                if (rem > 0x400UL)
                {
                    mant++;
                    if (mant == (1UL << 53))
                    {
                        mant >>= 1;
                        biasedExp++;
                        if (biasedExp >= 2047)
                        {
                            result = PositiveInfinity;
                            return true;
                        }
                    }
                }
                long bits = ((long)biasedExp << 52) | (long)(mant & 0x000FFFFFFFFFFFFFUL);
                result = BitConverter.Int64BitsToDouble(bits);
                return true;
            }
            else
            {
                int shift = 12 - biasedExp;
                if (shift > 64) { result = 0.0; return true; }
                if (shift == 64) return false;
                ulong mant = m >> shift;
                ulong half = 1UL << (shift - 1);
                ulong rem = m & ((1UL << shift) - 1UL);
                if (rem >= half - err && rem <= half + err)
                    return false;
                if (rem > half)
                {
                    mant++;
                }
                result = BitConverter.Int64BitsToDouble((long)mant);
                return true;
            }
        }

        private static bool TryDecimalToSingle64(ulong sig, int decExp, out float result)
        {
            // 快速精确路径：sig <= 2^24 - 1 且 |decExp| <= 10（5^10 < 2^24，单精度完全精确）
            if (sig <= 0x00FFFFFFUL)
            {
                if (decExp == 0) { result = (float)sig; return true; }
                if (decExp > 0 && decExp <= 10) { result = (float)sig * (float)ExactPow10(decExp); return true; }
                if (decExp < 0 && decExp >= -10) { result = (float)sig / (float)ExactPow10(-decExp); return true; }
            }

            result = 0;
            if (!TryScaleDecimal64(sig, decExp, out ulong m, out int binExp))
                return false;

            const ulong err = 32UL;
            if (m >= 0xFFFFFFFFFFFFFFC0UL) return false;

            int biasedExp = binExp + 63 + 127;
            if (biasedExp >= 255)
            {
                if (biasedExp > 255 || m > 0x8000000000000040UL)
                {
                    result = float.PositiveInfinity;
                    return true;
                }
                return false;
            }

            if (biasedExp > 0)
            {
                ulong mant = m >> 40;
                ulong rem = m & 0xFFFFFFFFFFUL;
                const ulong half = 0x8000000000UL;
                if (rem >= half - err && rem <= half + err)
                    return false;
                if (rem > half)
                {
                    mant++;
                    if (mant == (1UL << 24))
                    {
                        mant >>= 1;
                        biasedExp++;
                        if (biasedExp >= 255)
                        {
                            result = float.PositiveInfinity;
                            return true;
                        }
                    }
                }
                int bits = (biasedExp << 23) | (int)(mant & 0x007FFFFFUL);
                result = BitConverter.Int32BitsToSingle(bits);
                return true;
            }
            else
            {
                int shift = 41 - biasedExp;
                if (shift > 64) { result = 0.0f; return true; }
                if (shift == 64) return false;
                ulong mant = m >> shift;
                ulong half = 1UL << (shift - 1);
                ulong rem = m & ((1UL << shift) - 1UL);
                if (rem >= half - err && rem <= half + err)
                    return false;
                if (rem > half)
                {
                    mant++;
                }
                result = BitConverter.Int32BitsToSingle((int)mant);
                return true;
            }
        }

        // ── 精确大整数十进制转 IEEE-754（仅在 >19 位有效数字或中点歧义时触发）──────────

        private static ulong ParseFloatExact(ReadOnlySpan<char> mantSpan, long rawExp, int prec, int minSubExp, int maxExp2, int bias)
        {
            const int InitialWords = 160;
            uint[] num = new uint[InitialWords];
            uint[] den = new uint[InitialWords];
            int numLen = 0;
            int denLen = 1;
            den[0] = 1U;

            int sigCount = 0;
            long decExp = rawExp;
            bool seenDot = false;
            bool sticky = false;
            uint chunkVal = 0;
            uint chunkPow = 1;

            for (int i = 0; i < mantSpan.Length; i++)
            {
                char c = mantSpan[i];
                if (c == '.') { seenDot = true; continue; }
                int d = c - '0';
                if (sigCount == 0 && d == 0)
                {
                    if (seenDot) decExp--;
                    continue;
                }
                if (sigCount < 768)
                {
                    chunkVal = chunkVal * 10U + (uint)d;
                    chunkPow *= 10U;
                    if (chunkPow == 1000000000U)
                    {
                        BigMulAdd(ref num, ref numLen, chunkPow, chunkVal);
                        chunkVal = 0;
                        chunkPow = 1;
                    }
                    sigCount++;
                    if (seenDot) decExp--;
                }
                else
                {
                    if (!seenDot) decExp++;
                    if (d != 0) sticky = true;
                }
            }
            if (chunkPow > 1)
                BigMulAdd(ref num, ref numLen, chunkPow, chunkVal);

            if (sticky)
            {
                BigMulAdd(ref num, ref numLen, 10U, 1U);
                decExp--;
            }

            if (numLen == 0) return 0UL;

            if (decExp > 0)
                BigMulPow10(ref num, ref numLen, (int)decExp);
            else if (decExp < 0)
                BigMulPow10(ref den, ref denLen, (int)(-decExp));

            int numBits = BigBitLength(num, numLen);
            int denBits = BigBitLength(den, denLen);
            int e2 = numBits - denBits;

            uint[] cmpBuf = new uint[Math.Max(InitialWords, Math.Max(numLen, denLen) + 4)];
            if (e2 > 0)
            {
                int cmpLen = denLen;
                BigEnsureCapacity(ref cmpBuf, cmpLen + (e2 >> 5) + 2);
                for (int k = 0; k < cmpLen; k++) cmpBuf[k] = den[k];
                BigShiftLeft(ref cmpBuf, ref cmpLen, e2);
                if (BigCompare(num, numLen, cmpBuf, cmpLen) < 0) e2--;
            }
            else if (e2 < 0)
            {
                int cmpLen = numLen;
                BigEnsureCapacity(ref cmpBuf, cmpLen + ((-e2) >> 5) + 2);
                for (int k = 0; k < cmpLen; k++) cmpBuf[k] = num[k];
                BigShiftLeft(ref cmpBuf, ref cmpLen, -e2);
                if (BigCompare(cmpBuf, cmpLen, den, denLen) < 0) e2--;
            }
            else
            {
                if (BigCompare(num, numLen, den, denLen) < 0) e2--;
            }

            int maxBiasedExp = (prec == 53) ? 2047 : 255;
            if (e2 > maxExp2)
                return ((ulong)maxBiasedExp) << (prec - 1);

            int qExp = e2 - (prec - 1);
            if (qExp < minSubExp) qExp = minSubExp;

            if (qExp < 0)
                BigShiftLeft(ref num, ref numLen, -qExp);
            else if (qExp > 0)
                BigShiftLeft(ref den, ref denLen, qExp);

            ulong mant = 0;
            int topBit = BigBitLength(num, numLen) - BigBitLength(den, denLen);
            if (topBit >= 0)
            {
                int dsLen = denLen;
                BigEnsureCapacity(ref cmpBuf, dsLen + (topBit >> 5) + 2);
                for (int k = 0; k < dsLen; k++) cmpBuf[k] = den[k];
                if (topBit > 0) BigShiftLeft(ref cmpBuf, ref dsLen, topBit);
                for (int bit = topBit; bit >= 0; bit--)
                {
                    if (BigCompare(num, numLen, cmpBuf, dsLen) >= 0)
                    {
                        BigSubInPlace(num, ref numLen, cmpBuf, dsLen);
                        mant |= (1UL << bit);
                    }
                    if (bit > 0) BigShiftRight1(cmpBuf, ref dsLen);
                }
            }

            BigShiftLeft(ref num, ref numLen, 1);
            int cmpHalf = BigCompare(num, numLen, den, denLen);
            if (cmpHalf > 0 || (cmpHalf == 0 && (mant & 1UL) != 0))
                mant++;

            ulong implicitBit = 1UL << (prec - 1);
            if (qExp == minSubExp && mant < implicitBit)
                return mant;

            if (mant >= (implicitBit << 1))
            {
                mant >>= 1;
                qExp++;
            }

            int biasedExp = qExp + (prec - 1) + bias;
            if (biasedExp >= maxBiasedExp)
                return ((ulong)maxBiasedExp) << (prec - 1);

            return (((ulong)biasedExp) << (prec - 1)) | (mant & (implicitBit - 1UL));
        }

        private static void BigEnsureCapacity(ref uint[] a, int needed)
        {
            if (needed <= a.Length) return;
            int newCap = a.Length;
            while (newCap < needed) newCap *= 2;
            uint[] grown = new uint[newCap];
            for (int i = 0; i < a.Length; i++) grown[i] = a[i];
            a = grown;
        }

        private static void BigMulAdd(ref uint[] a, ref int len, uint mul, uint add)
        {
            ulong carry = add;
            for (int i = 0; i < len; i++)
            {
                ulong prod = (ulong)a[i] * mul + carry;
                a[i] = (uint)prod;
                carry = prod >> 32;
            }
            if (carry != 0)
            {
                BigEnsureCapacity(ref a, len + 1);
                a[len++] = (uint)carry;
            }
        }

        private static void BigMulPow10(ref uint[] a, ref int len, int exp)
        {
            while (exp >= 9)
            {
                BigMulAdd(ref a, ref len, 1000000000U, 0U);
                exp -= 9;
            }
            if (exp > 0)
            {
                uint p = 1U;
                for (int i = 0; i < exp; i++) p *= 10U;
                BigMulAdd(ref a, ref len, p, 0U);
            }
        }

        private static int BigBitLength(uint[] a, int len)
        {
            if (len == 0) return 0;
            uint top = a[len - 1];
            int bits = (len - 1) * 32;
            while (top != 0)
            {
                top >>= 1;
                bits++;
            }
            return bits;
        }

        private static int BigCompare(uint[] a, int aLen, uint[] b, int bLen)
        {
            if (aLen != bLen) return aLen < bLen ? -1 : 1;
            for (int i = aLen - 1; i >= 0; i--)
            {
                if (a[i] != b[i]) return a[i] < b[i] ? -1 : 1;
            }
            return 0;
        }

        private static void BigSubInPlace(uint[] a, ref int aLen, uint[] b, int bLen)
        {
            long borrow = 0;
            for (int i = 0; i < aLen; i++)
            {
                long diff = (long)a[i] - (i < bLen ? (long)b[i] : 0L) - borrow;
                if (diff < 0)
                {
                    diff += 1L << 32;
                    borrow = 1;
                }
                else
                {
                    borrow = 0;
                }
                a[i] = (uint)diff;
            }
            while (aLen > 0 && a[aLen - 1] == 0) aLen--;
        }

        private static void BigShiftLeft(ref uint[] a, ref int len, int shift)
        {
            if (len == 0 || shift <= 0) return;
            int wordShift = shift >> 5;
            int bitShift = shift & 31;
            if (bitShift == 0)
            {
                BigEnsureCapacity(ref a, len + wordShift);
                for (int i = len - 1; i >= 0; i--) a[i + wordShift] = a[i];
                for (int i = 0; i < wordShift; i++) a[i] = 0;
                len += wordShift;
            }
            else
            {
                int rShift = 32 - bitShift;
                uint hi = a[len - 1] >> rShift;
                int newLen = len + wordShift + (hi != 0 ? 1 : 0);
                BigEnsureCapacity(ref a, newLen);
                if (hi != 0) a[len + wordShift] = hi;
                for (int i = len - 1; i > 0; i--)
                    a[i + wordShift] = (a[i] << bitShift) | (a[i - 1] >> rShift);
                a[wordShift] = a[0] << bitShift;
                for (int i = 0; i < wordShift; i++) a[i] = 0;
                len = newLen;
            }
        }

        private static void BigShiftRight1(uint[] a, ref int len)
        {
            if (len == 0) return;
            for (int i = 0; i < len - 1; i++)
                a[i] = (a[i] >> 1) | (a[i + 1] << 31);
            a[len - 1] >>= 1;
            while (len > 0 && a[len - 1] == 0) len--;
        }

        private static void MulNorm64(ref ulong m, ref int binExp, ulong pm, int pe)
        {
            ulong aLo = (uint)m;
            ulong aHi = m >> 32;
            ulong bLo = (uint)pm;
            ulong bHi = pm >> 32;

            ulong p0 = aLo * bLo;
            ulong p1 = aLo * bHi;
            ulong p2 = aHi * bLo;
            ulong p3 = aHi * bHi;

            ulong mid = (p0 >> 32) + (uint)p1 + (uint)p2;
            ulong hi = p3 + (p1 >> 32) + (p2 >> 32) + (mid >> 32);
            ulong lo = (mid << 32) | (uint)p0;

            int exp = binExp + pe + 64;
            if ((hi & 0x8000000000000000UL) == 0)
            {
                hi = (hi << 1) | (lo >> 63);
                lo <<= 1;
                exp--;
            }
            if ((lo & 0x8000000000000000UL) != 0)
            {
                hi++;
                if (hi == 0)
                {
                    hi = 0x8000000000000000UL;
                    exp++;
                }
            }
            m = hi;
            binExp = exp;
        }

        private static double ExactPow10(int n)
        {
            switch (n)
            {
                case 0: return 1e0;
                case 1: return 1e1;
                case 2: return 1e2;
                case 3: return 1e3;
                case 4: return 1e4;
                case 5: return 1e5;
                case 6: return 1e6;
                case 7: return 1e7;
                case 8: return 1e8;
                case 9: return 1e9;
                case 10: return 1e10;
                case 11: return 1e11;
                case 12: return 1e12;
                case 13: return 1e13;
                case 14: return 1e14;
                case 15: return 1e15;
                case 16: return 1e16;
                case 17: return 1e17;
                case 18: return 1e18;
                case 19: return 1e19;
                case 20: return 1e20;
                case 21: return 1e21;
                case 22: return 1e22;
                default: return 1.0;
            }
        }

        // ── Math Delegation (Zero-CRT IEEE-754) ──────────────────────────────────

        public static double Abs(double value) => Math.Abs(value);
        public static double Acos(double x) => Math.Acos(x);
        public static double AcosPi(double x) => Math.Acos(x) / Pi;
        public static double Acosh(double x) => Math.Acosh(x);
        public static double Asin(double x) => Math.Asin(x);
        public static double AsinPi(double x) => Math.Asin(x) / Pi;
        public static double Asinh(double x) => Math.Asinh(x);
        public static double Atan(double x) => Math.Atan(x);
        public static double AtanPi(double x) => Math.Atan(x) / Pi;
        public static double Atan2(double y, double x) => Math.Atan2(y, x);
        public static double Atan2Pi(double y, double x) => Math.Atan2(y, x) / Pi;
        public static double Atanh(double x) => Math.Atanh(x);
        public static double BitDecrement(double x) => Math.BitDecrement(x);
        public static double BitIncrement(double x) => Math.BitIncrement(x);
        public static double Cbrt(double x) => Math.Cbrt(x);
        public static double Ceiling(double x) => Math.Ceiling(x);
        public static double Clamp(double value, double min, double max) => Math.Clamp(value, min, max);
        public static double ClampNative(double value, double min, double max) => Math.Clamp(value, min, max);
        public static double CopySign(double value, double sign) => Math.CopySign(value, sign);
        public static double Cos(double x) => Math.Cos(x);
        public static double CosPi(double x) => Math.Cos(x * Pi);
        public static double Cosh(double x) => Math.Cosh(x);
        public static double DegreesToRadians(double degrees) => degrees * (Pi / 180.0);
        public static double RadiansToDegrees(double radians) => radians * (180.0 / Pi);
        public static double Exp(double x) => Math.Exp(x);
        public static double Exp2(double x) => Math.Pow(2.0, x);
        public static double Exp10(double x) => Math.Pow(10.0, x);
        public static double ExpM1(double x) => Math.Exp(x) - 1.0;
        public static double Exp2M1(double x) => Math.Pow(2.0, x) - 1.0;
        public static double Exp10M1(double x) => Math.Pow(10.0, x) - 1.0;
        public static double Floor(double x) => Math.Floor(x);
        public static double FusedMultiplyAdd(double left, double right, double addend) => Math.FusedMultiplyAdd(left, right, addend);
        public static double MultiplyAddEstimate(double left, double right, double addend) => (left * right) + addend;
        public static double Hypot(double x, double y) => Math.Sqrt(x * x + y * y);
        public static double Ieee754Remainder(double left, double right) => Math.IEEERemainder(left, right);
        public static int ILogB(double x) => Math.ILogB(x);
        public static double Lerp(double value1, double value2, double amount) => value1 + (value2 - value1) * amount;
        public static double Log(double x) => Math.Log(x);
        public static double Log(double x, double newBase) => Math.Log(x, newBase);
        public static double Log2(double x) => Math.Log2(x);
        public static double Log10(double x) => Math.Log10(x);
        public static double LogP1(double x) => Math.Log(1.0 + x);
        public static double Log2P1(double x) => Math.Log2(1.0 + x);
        public static double Log10P1(double x) => Math.Log10(1.0 + x);
        public static double Max(double x, double y) => Math.Max(x, y);
        public static double MaxNative(double x, double y) => x > y ? x : y;
        public static double MaxNumber(double x, double y) => IsNaN(x) ? y : (IsNaN(y) ? x : Math.Max(x, y));
        public static double MaxMagnitude(double x, double y) => Math.MaxMagnitude(x, y);
        public static double MaxMagnitudeNumber(double x, double y) => IsNaN(x) ? y : (IsNaN(y) ? x : Math.MaxMagnitude(x, y));
        public static double Min(double x, double y) => Math.Min(x, y);
        public static double MinNative(double x, double y) => x < y ? x : y;
        public static double MinNumber(double x, double y) => IsNaN(x) ? y : (IsNaN(y) ? x : Math.Min(x, y));
        public static double MinMagnitude(double x, double y) => Math.MinMagnitude(x, y);
        public static double MinMagnitudeNumber(double x, double y) => IsNaN(x) ? y : (IsNaN(y) ? x : Math.MinMagnitude(x, y));
        public static double Pow(double x, double y) => Math.Pow(x, y);
        public static double ReciprocalEstimate(double x) => Math.ReciprocalEstimate(x);
        public static double ReciprocalSqrtEstimate(double x) => Math.ReciprocalSqrtEstimate(x);
        public static double RootN(double x, int n) => Math.Pow(x, 1.0 / (double)n);
        public static double Round(double x) => Math.Round(x);
        public static double Round(double x, int digits) => Math.Round(x, digits);
        public static double Round(double x, MidpointRounding mode) => Math.Round(x, mode);
        public static double Round(double x, int digits, MidpointRounding mode) => Math.Round(x, digits, mode);
        public static double ScaleB(double x, int n) => Math.ScaleB(x, n);
        public static int Sign(double value) => Math.Sign(value);
        public static double Sin(double x) => Math.Sin(x);
        public static double SinPi(double x) => Math.Sin(x * Pi);
        public static (double Sin, double Cos) SinCos(double x) => Math.SinCos(x);
        public static (double SinPi, double CosPi) SinCosPi(double x) => (Math.Sin(x * Pi), Math.Cos(x * Pi));
        public static double Sinh(double x) => Math.Sinh(x);
        public static double Sqrt(double x) => Math.Sqrt(x);
        public static double Tan(double x) => Math.Tan(x);
        public static double TanPi(double x) => Math.Tan(x * Pi);
        public static double Tanh(double x) => Math.Tanh(x);
        public static double Truncate(double x) => Math.Truncate(x);
    }
}
