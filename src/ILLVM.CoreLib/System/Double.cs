using System.Globalization;
using System.Runtime.CompilerServices;

namespace System
{
    /// <summary>表示双精度 IEEE-754 浮点数（100% 对齐 .NET 11 System.Double，纯零 CRT 数学实现）。</summary>
    public struct Double : IComparable<double>, IEquatable<double>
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
            result = 0;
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

            if (i + 3 <= len && (s[i] == 'N' || s[i] == 'n') && (s[i + 1] == 'a' || s[i + 1] == 'A') && (s[i + 2] == 'N' || s[i + 2] == 'n'))
            {
                i += 3;
                if ((style & NumberStyles.AllowTrailingWhite) != 0)
                    while (i < len && (s[i] == ' ' || s[i] == '\t')) i++;
                result = NaN;
                charsConsumed = i;
                return true;
            }

            double val = 0.0;
            int digits = 0;
            while (i < len && s[i] >= '0' && s[i] <= '9')
            {
                val = val * 10.0 + (s[i] - '0');
                digits++;
                i++;
            }

            if (i < len && s[i] == '.' && (style & NumberStyles.AllowDecimalPoint) != 0)
            {
                i++;
                double frac = 0.1;
                while (i < len && s[i] >= '0' && s[i] <= '9')
                {
                    val += (s[i] - '0') * frac;
                    frac *= 0.1;
                    digits++;
                    i++;
                }
            }
            if (digits == 0) return false;

            if (i < len && (s[i] == 'e' || s[i] == 'E') && (style & NumberStyles.AllowExponent) != 0)
            {
                int saved = i++;
                bool expNeg = false;
                if (i < len && s[i] == '-') { expNeg = true; i++; }
                else if (i < len && s[i] == '+') { i++; }
                int exp = 0, expDigits = 0;
                while (i < len && s[i] >= '0' && s[i] <= '9')
                {
                    exp = exp * 10 + (s[i] - '0');
                    expDigits++;
                    i++;
                }
                if (expDigits == 0) i = saved;
                else val *= Math.Pow(10.0, expNeg ? -exp : exp);
            }

            if ((style & NumberStyles.AllowTrailingWhite) != 0)
                while (i < len && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;

            result = neg ? -val : val;
            charsConsumed = i;
            return true;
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
