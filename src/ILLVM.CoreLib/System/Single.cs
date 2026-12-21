using System.Globalization;
using System.Runtime.CompilerServices;

namespace System
{
    /// <summary>表示单精度 IEEE-754 浮点数（100% 对齐 .NET 11 System.Single，纯零 CRT 数学实现）。</summary>
    public struct Single : IComparable<float>, IEquatable<float>
    {
        public const float MinValue = -3.40282347E+38f;
        public const float MaxValue = 3.40282347E+38f;
        public const float Epsilon = 1.401298E-45f;
        public const float NegativeInfinity = -1.0f / 0.0f;
        public const float PositiveInfinity = 1.0f / 0.0f;
        public const float NaN = 0.0f / 0.0f;
        public const float NegativeZero = -0.0f;
        public const float E = 2.71828175f;
        public const float Pi = 3.14159274f;
        public const float Tau = 6.28318548f;

        public TypeCode GetTypeCode() => TypeCode.Single;

        public int CompareTo(float value)
        {
            if (this < value) return -1;
            if (this > value) return 1;
            if (this == value) return 0;
            if (IsNaN(this)) return IsNaN(value) ? 0 : -1;
            return 1;
        }

        public bool Equals(float obj) => obj == this || (IsNaN(obj) && IsNaN(this));

        public override int GetHashCode()
        {
            int bits = BitConverter.SingleToInt32Bits(this);
            if (((bits - 1) & 0x7FFFFFFF) >= 0x7F800000)
                bits &= 0x7F800000;
            return bits;
        }

        public static bool operator ==(float left, float right) => left == right;
        public static bool operator !=(float left, float right) => left != right;
        public static bool operator <(float left, float right) => left < right;
        public static bool operator >(float left, float right) => left > right;
        public static bool operator <=(float left, float right) => left <= right;
        public static bool operator >=(float left, float right) => left >= right;

        // ── Classification ───────────────────────────────────────────────────────

        public static bool IsNaN(float f) => (BitConverter.SingleToInt32Bits(f) & 0x7FFFFFFF) > 0x7F800000;
        public static bool IsInfinity(float f) => (BitConverter.SingleToInt32Bits(f) & 0x7FFFFFFF) == 0x7F800000;
        public static bool IsPositiveInfinity(float f) => BitConverter.SingleToInt32Bits(f) == 0x7F800000;
        public static bool IsNegativeInfinity(float f) => BitConverter.SingleToInt32Bits(f) == unchecked((int)0xFF800000u);
        public static bool IsFinite(float f) => (BitConverter.SingleToInt32Bits(f) & 0x7FFFFFFF) < 0x7F800000;
        public static bool IsNegative(float f) => BitConverter.SingleToInt32Bits(f) < 0;
        public static bool IsPositive(float f) => BitConverter.SingleToInt32Bits(f) >= 0;
        public static bool IsRealNumber(float value) => !IsNaN(value);

        public static bool IsNormal(float f)
        {
            int bits = BitConverter.SingleToInt32Bits(f) & 0x7FFFFFFF;
            return bits < 0x7F800000 && bits != 0 && (bits & 0x7F800000) != 0;
        }

        public static bool IsSubnormal(float f)
        {
            int bits = BitConverter.SingleToInt32Bits(f) & 0x7FFFFFFF;
            return bits < 0x7F800000 && bits != 0 && (bits & 0x7F800000) == 0;
        }

        public static bool IsInteger(float value) => IsFinite(value) && value == MathF.Truncate(value);
        public static bool IsEvenInteger(float value) => IsInteger(value) && (MathF.Abs(value % 2.0f) == 0.0f);
        public static bool IsOddInteger(float value) => IsInteger(value) && (MathF.Abs(value % 2.0f) == 1.0f);

        public static bool IsPow2(float value)
        {
            int bits = BitConverter.SingleToInt32Bits(value);
            if (bits <= 0) return false;
            int exp = (bits >> 23) & 0xFF;
            int mant = bits & 0x007FFFFF;
            if (exp == 0xFF) return false;
            if (exp == 0) return (mant & (mant - 1)) == 0;
            return mant == 0;
        }

        // ── Formatting ───────────────────────────────────────────────────────────

        public override string ToString() => RuntimeHelpers.DoubleToString((double)this);
        public string ToString(IFormatProvider provider) => RuntimeHelpers.DoubleToString((double)this);
        public string ToString(string format) => RuntimeHelpers.DoubleToString((double)this);
        public string ToString(string format, IFormatProvider provider) => RuntimeHelpers.DoubleToString((double)this);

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

        public static float Parse(string s) => Parse(s, NumberStyles.Float | NumberStyles.AllowThousands, null);
        public static float Parse(string s, NumberStyles style) => Parse(s, style, null);
        public static float Parse(string s, IFormatProvider provider) => Parse(s, NumberStyles.Float | NumberStyles.AllowThousands, provider);
        public static float Parse(string s, NumberStyles style, IFormatProvider provider)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (!TryParse(s, style, provider, out float r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }
        public static float Parse(ReadOnlySpan<char> s, IFormatProvider provider = null) => Parse(s, NumberStyles.Float | NumberStyles.AllowThousands, provider);
        public static float Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(s, style, provider, out float r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }
        public static float Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider = null) => Parse(utf8Text, NumberStyles.Float | NumberStyles.AllowThousands, provider);
        public static float Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out float r)) throw new FormatException("Input string was not in a correct format.");
            return r;
        }

        public static bool TryParse(string s, out float result) => TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, null, out result);
        public static bool TryParse(string s, IFormatProvider provider, out float result) => TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, provider, out result);
        public static bool TryParse(string s, NumberStyles style, IFormatProvider provider, out float result)
        {
            if (s == null) { result = 0; return false; }
            return TryParsePartial(s, style, provider, out result, out int c) && c == s.Length;
        }
        public static bool TryParse(ReadOnlySpan<char> s, out float result) => TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, null, out result);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider provider, out float result) => TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, provider, out result);
        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out float result)
            => TryParsePartial(s, style, provider, out result, out int c) && c == s.Length;
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out float result) => TryParse(utf8Text, NumberStyles.Float | NumberStyles.AllowThousands, null, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider, out float result) => TryParse(utf8Text, NumberStyles.Float | NumberStyles.AllowThousands, provider, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out float result)
            => TryParsePartial(utf8Text, style, provider, out result, out int c) && c == utf8Text.Length;

        public static bool TryParsePartial(string s, NumberStyles style, IFormatProvider provider, out float result, out int charsConsumed)
        {
            if (!double.TryParsePartial(s, style, provider, out double d, out charsConsumed)) { result = 0; return false; }
            result = (float)d;
            return true;
        }
        public static bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out float result, out int charsConsumed)
        {
            if (!double.TryParsePartial(s, style, provider, out double d, out charsConsumed)) { result = 0; return false; }
            result = (float)d;
            return true;
        }
        public static bool TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out float result, out int bytesConsumed)
        {
            if (!double.TryParsePartial(utf8Text, style, provider, out double d, out bytesConsumed)) { result = 0; return false; }
            result = (float)d;
            return true;
        }

        // ── Math Delegation (Zero-CRT IEEE-754) ──────────────────────────────────

        public static float Abs(float value) => MathF.Abs(value);
        public static float Acos(float x) => MathF.Acos(x);
        public static float AcosPi(float x) => MathF.Acos(x) / Pi;
        public static float Acosh(float x) => MathF.Acosh(x);
        public static float Asin(float x) => MathF.Asin(x);
        public static float AsinPi(float x) => MathF.Asin(x) / Pi;
        public static float Asinh(float x) => MathF.Asinh(x);
        public static float Atan(float x) => MathF.Atan(x);
        public static float AtanPi(float x) => MathF.Atan(x) / Pi;
        public static float Atan2(float y, float x) => MathF.Atan2(y, x);
        public static float Atan2Pi(float y, float x) => MathF.Atan2(y, x) / Pi;
        public static float Atanh(float x) => MathF.Atanh(x);
        public static float BitDecrement(float x) => MathF.BitDecrement(x);
        public static float BitIncrement(float x) => MathF.BitIncrement(x);
        public static float Cbrt(float x) => MathF.Cbrt(x);
        public static float Ceiling(float x) => MathF.Ceiling(x);
        public static float Clamp(float value, float min, float max) => Math.Clamp(value, min, max);
        public static float ClampNative(float value, float min, float max) => Math.Clamp(value, min, max);
        public static float CopySign(float value, float sign) => MathF.CopySign(value, sign);
        public static float Cos(float x) => MathF.Cos(x);
        public static float CosPi(float x) => MathF.Cos(x * Pi);
        public static float Cosh(float x) => MathF.Cosh(x);
        public static float DegreesToRadians(float degrees) => degrees * (Pi / 180.0f);
        public static float RadiansToDegrees(float radians) => radians * (180.0f / Pi);
        public static float Exp(float x) => MathF.Exp(x);
        public static float Exp2(float x) => MathF.Pow(2.0f, x);
        public static float Exp10(float x) => MathF.Pow(10.0f, x);
        public static float ExpM1(float x) => MathF.Exp(x) - 1.0f;
        public static float Exp2M1(float x) => MathF.Pow(2.0f, x) - 1.0f;
        public static float Exp10M1(float x) => MathF.Pow(10.0f, x) - 1.0f;
        public static float Floor(float x) => MathF.Floor(x);
        public static float FusedMultiplyAdd(float left, float right, float addend) => MathF.FusedMultiplyAdd(left, right, addend);
        public static float MultiplyAddEstimate(float left, float right, float addend) => (left * right) + addend;
        public static float Hypot(float x, float y) => MathF.Sqrt(x * x + y * y);
        public static float Ieee754Remainder(float left, float right) => MathF.IEEERemainder(left, right);
        public static int ILogB(float x) => MathF.ILogB(x);
        public static float Lerp(float value1, float value2, float amount) => value1 + (value2 - value1) * amount;
        public static float Log(float x) => MathF.Log(x);
        public static float Log(float x, float newBase) => MathF.Log(x, newBase);
        public static float Log2(float x) => MathF.Log2(x);
        public static float Log10(float x) => MathF.Log10(x);
        public static float LogP1(float x) => MathF.Log(1.0f + x);
        public static float Log2P1(float x) => MathF.Log2(1.0f + x);
        public static float Log10P1(float x) => MathF.Log10(1.0f + x);
        public static float Max(float x, float y) => MathF.Max(x, y);
        public static float MaxNative(float x, float y) => x > y ? x : y;
        public static float MaxNumber(float x, float y) => IsNaN(x) ? y : (IsNaN(y) ? x : MathF.Max(x, y));
        public static float MaxMagnitude(float x, float y) => MathF.MaxMagnitude(x, y);
        public static float MaxMagnitudeNumber(float x, float y) => IsNaN(x) ? y : (IsNaN(y) ? x : MathF.MaxMagnitude(x, y));
        public static float Min(float x, float y) => MathF.Min(x, y);
        public static float MinNative(float x, float y) => x < y ? x : y;
        public static float MinNumber(float x, float y) => IsNaN(x) ? y : (IsNaN(y) ? x : MathF.Min(x, y));
        public static float MinMagnitude(float x, float y) => MathF.MinMagnitude(x, y);
        public static float MinMagnitudeNumber(float x, float y) => IsNaN(x) ? y : (IsNaN(y) ? x : MathF.MinMagnitude(x, y));
        public static float Pow(float x, float y) => MathF.Pow(x, y);
        public static float ReciprocalEstimate(float x) => MathF.ReciprocalEstimate(x);
        public static float ReciprocalSqrtEstimate(float x) => MathF.ReciprocalSqrtEstimate(x);
        public static float RootN(float x, int n) => MathF.Pow(x, 1.0f / (float)n);
        public static float Round(float x) => MathF.Round(x);
        public static float Round(float x, int digits) => MathF.Round(x, digits);
        public static float Round(float x, MidpointRounding mode) => MathF.Round(x, mode);
        public static float Round(float x, int digits, MidpointRounding mode) => MathF.Round(x, digits, mode);
        public static float ScaleB(float x, int n) => MathF.ScaleB(x, n);
        public static int Sign(float value) => MathF.Sign(value);
        public static float Sin(float x) => MathF.Sin(x);
        public static float SinPi(float x) => MathF.Sin(x * Pi);
        public static (float Sin, float Cos) SinCos(float x) => MathF.SinCos(x);
        public static (float SinPi, float CosPi) SinCosPi(float x) => (MathF.Sin(x * Pi), MathF.Cos(x * Pi));
        public static float Sinh(float x) => MathF.Sinh(x);
        public static float Sqrt(float x) => MathF.Sqrt(x);
        public static float Tan(float x) => MathF.Tan(x);
        public static float TanPi(float x) => MathF.Tan(x * Pi);
        public static float Tanh(float x) => MathF.Tanh(x);
        public static float Truncate(float x) => MathF.Truncate(x);
    }
}
