// Generic math implementations for Single, Double, Decimal, and BigInteger.
#nullable enable

using System.Globalization;
using System.Numerics;
using System.Text;

namespace System
{
    public partial struct Single : IBinaryFloatingPointIeee754<float>, IMinMaxValue<float>
    {
        static float IAdditiveIdentity<float, float>.AdditiveIdentity => 0.0f;
        static float IMultiplicativeIdentity<float, float>.MultiplicativeIdentity => 1.0f;
        static float INumberBase<float>.One => 1.0f;
        static float INumberBase<float>.Zero => 0.0f;
        static int INumberBase<float>.Radix => 2;
        static float ISignedNumber<float>.NegativeOne => -1.0f;
        static float IMinMaxValue<float>.MaxValue => float.MaxValue;
        static float IMinMaxValue<float>.MinValue => float.MinValue;
        static float IBinaryNumber<float>.AllBitsSet => BitConverter.UInt32BitsToSingle(0xFFFFFFFFu);
        static float IFloatingPointConstants<float>.E => MathF.E;
        static float IFloatingPointConstants<float>.Pi => MathF.PI;
        static float IFloatingPointConstants<float>.Tau => MathF.Tau;
        static float IFloatingPointIeee754<float>.Epsilon => float.Epsilon;
        static float IFloatingPointIeee754<float>.NaN => float.NaN;
        static float IFloatingPointIeee754<float>.NegativeInfinity => float.NegativeInfinity;
        static float IFloatingPointIeee754<float>.NegativeZero => -0.0f;
        static float IFloatingPointIeee754<float>.PositiveInfinity => float.PositiveInfinity;

        static float IAdditionOperators<float, float, float>.operator +(float left, float right) => left + right;
        static float ISubtractionOperators<float, float, float>.operator -(float left, float right) => left - right;
        static float IMultiplyOperators<float, float, float>.operator *(float left, float right) => left * right;
        static float IDivisionOperators<float, float, float>.operator /(float left, float right) => left / right;
        static float IModulusOperators<float, float, float>.operator %(float left, float right) => left % right;
        static float IIncrementOperators<float>.operator ++(float value) => value + 1.0f;
        static float IDecrementOperators<float>.operator --(float value) => value - 1.0f;
        static float IUnaryPlusOperators<float, float>.operator +(float value) => value;
        static float IUnaryNegationOperators<float, float>.operator -(float value) => -value;
        static float IBitwiseOperators<float, float, float>.operator &(float left, float right) => BitConverter.UInt32BitsToSingle(BitConverter.SingleToUInt32Bits(left) & BitConverter.SingleToUInt32Bits(right));
        static float IBitwiseOperators<float, float, float>.operator |(float left, float right) => BitConverter.UInt32BitsToSingle(BitConverter.SingleToUInt32Bits(left) | BitConverter.SingleToUInt32Bits(right));
        static float IBitwiseOperators<float, float, float>.operator ^(float left, float right) => BitConverter.UInt32BitsToSingle(BitConverter.SingleToUInt32Bits(left) ^ BitConverter.SingleToUInt32Bits(right));
        static float IBitwiseOperators<float, float, float>.operator ~(float value) => BitConverter.UInt32BitsToSingle(~BitConverter.SingleToUInt32Bits(value));
        static bool IEqualityOperators<float, float, bool>.operator ==(float left, float right) => left == right;
        static bool IEqualityOperators<float, float, bool>.operator !=(float left, float right) => left != right;
        static bool IComparisonOperators<float, float, bool>.operator <(float left, float right) => left < right;
        static bool IComparisonOperators<float, float, bool>.operator <=(float left, float right) => left <= right;
        static bool IComparisonOperators<float, float, bool>.operator >(float left, float right) => left > right;
        static bool IComparisonOperators<float, float, bool>.operator >=(float left, float right) => left >= right;

        int IComparable.CompareTo(object? obj) { if (obj is null) return 1; if (obj is float other) return CompareTo(other); throw new ArgumentException(); }
        string IFormattable.ToString(string? format, IFormatProvider? formatProvider) => ToString(format, formatProvider);
        bool ISpanFormattable.TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatChars(format.Length > 0 ? ToString(new string(format), provider) : ToString(), destination, out charsWritten);
        bool IUtf8SpanFormattable.TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatUtf8(format.Length > 0 ? ToString(new string(format), provider) : ToString(), utf8Destination, out bytesWritten);

        static float INumberBase<float>.Abs(float value) => (float)Math.Abs((double)value);
        static float INumberBase<float>.CreateChecked<TOther>(TOther value) => (float)GenericMathConvert.ToDouble(value);
        static float INumberBase<float>.CreateSaturating<TOther>(TOther value) => (float)GenericMathConvert.ToDouble(value);
        static float INumberBase<float>.CreateTruncating<TOther>(TOther value) => (float)GenericMathConvert.ToDouble(value);
        static float INumberBase<float>.MaxMagnitude(float x, float y) => float.IsNaN(x) || float.IsNaN(y) ? float.NaN : (Math.Abs((double)x) >= Math.Abs((double)y) ? x : y);
        static float INumberBase<float>.MaxMagnitudeNumber(float x, float y) => float.IsNaN(x) ? y : (float.IsNaN(y) ? x : (Math.Abs((double)x) >= Math.Abs((double)y) ? x : y));
        static float INumberBase<float>.MinMagnitude(float x, float y) => float.IsNaN(x) || float.IsNaN(y) ? float.NaN : (Math.Abs((double)x) <= Math.Abs((double)y) ? x : y);
        static float INumberBase<float>.MinMagnitudeNumber(float x, float y) => float.IsNaN(x) ? y : (float.IsNaN(y) ? x : (Math.Abs((double)x) <= Math.Abs((double)y) ? x : y));
        static float INumberBase<float>.MultiplyAddEstimate(float left, float right, float addend) => left * right + addend;
        static bool INumberBase<float>.IsCanonical(float value) => true;
        static bool INumberBase<float>.IsComplexNumber(float value) => false;
        static bool INumberBase<float>.IsEvenInteger(float value) => !float.IsNaN(value) && !float.IsInfinity(value) && Math.Truncate((double)value) == (double)value && ((double)value % 2.0 == 0.0);
        static bool INumberBase<float>.IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static bool INumberBase<float>.IsImaginaryNumber(float value) => false;
        static bool INumberBase<float>.IsInfinity(float value) => float.IsInfinity(value);
        static bool INumberBase<float>.IsInteger(float value) => !float.IsNaN(value) && !float.IsInfinity(value) && Math.Truncate((double)value) == (double)value;
        static bool INumberBase<float>.IsNaN(float value) => float.IsNaN(value);
        static bool INumberBase<float>.IsNegative(float value) => (BitConverter.SingleToUInt32Bits(value) >> 31) != 0;
        static bool INumberBase<float>.IsNegativeInfinity(float value) => float.IsNegativeInfinity(value);
        static bool INumberBase<float>.IsNormal(float value) => !float.IsNaN(value) && !float.IsInfinity(value) && value != 0.0f && Math.Abs((double)value) >= 1.17549435E-38;
        static bool INumberBase<float>.IsOddInteger(float value) => !float.IsNaN(value) && !float.IsInfinity(value) && Math.Truncate((double)value) == (double)value && ((double)value % 2.0 != 0.0);
        static bool INumberBase<float>.IsPositive(float value) => (BitConverter.SingleToUInt32Bits(value) >> 31) == 0;
        static bool INumberBase<float>.IsPositiveInfinity(float value) => float.IsPositiveInfinity(value);
        static bool INumberBase<float>.IsRealNumber(float value) => !float.IsNaN(value);
        static bool INumberBase<float>.IsSubnormal(float value) => value != 0.0f && Math.Abs((double)value) < 1.17549435E-38;
        static bool INumberBase<float>.IsZero(float value) => value == 0.0f;

        static float INumberBase<float>.Parse(string s, IFormatProvider? provider) => float.Parse(s);
        static float INumberBase<float>.Parse(string s, NumberStyles style, IFormatProvider? provider) => float.Parse(s);
        static float INumberBase<float>.Parse(ReadOnlySpan<char> s, IFormatProvider? provider) => float.Parse(new string(s));
        static float INumberBase<float>.Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider) => float.Parse(new string(s));
        static float INumberBase<float>.Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider) => float.Parse(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static float INumberBase<float>.Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider) => float.Parse(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static bool INumberBase<float>.TryParse(string? s, IFormatProvider? provider, out float result) => float.TryParse(s, out result);
        static bool INumberBase<float>.TryParse(string? s, NumberStyles style, IFormatProvider? provider, out float result) => float.TryParse(s, out result);
        static bool INumberBase<float>.TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out float result) => float.TryParse(new string(s), out result);
        static bool INumberBase<float>.TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out float result) => float.TryParse(new string(s), out result);
        static bool INumberBase<float>.TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out float result) => float.TryParse(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<float>.TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out float result) => float.TryParse(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<float>.TryParsePartial(string? s, IFormatProvider? provider, out float result, out int charsConsumed) { if (float.TryParse(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<float>.TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out float result, out int charsConsumed) { if (float.TryParse(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<float>.TryParsePartial(ReadOnlySpan<char> s, IFormatProvider? provider, out float result, out int charsConsumed) { if (float.TryParse(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<float>.TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out float result, out int charsConsumed) { if (float.TryParse(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<float>.TryParsePartial(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out float result, out int bytesConsumed) { if (float.TryParse(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }
        static bool INumberBase<float>.TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out float result, out int bytesConsumed) { if (float.TryParse(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }

        static float INumber<float>.Clamp(float value, float min, float max) => value < min ? min : (value > max ? max : value);
        static float INumber<float>.ClampNative(float value, float min, float max) => value < min ? min : (value > max ? max : value);
        static float INumber<float>.CopySign(float value, float sign) => (float)Math.CopySign((double)value, (double)sign);
        static float INumber<float>.Max(float x, float y) => float.IsNaN(x) || float.IsNaN(y) ? float.NaN : (x >= y ? x : y);
        static float INumber<float>.MaxNative(float x, float y) => x >= y ? x : y;
        static float INumber<float>.MaxNumber(float x, float y) => float.IsNaN(x) ? y : (float.IsNaN(y) ? x : (x >= y ? x : y));
        static float INumber<float>.Min(float x, float y) => float.IsNaN(x) || float.IsNaN(y) ? float.NaN : (x <= y ? x : y);
        static float INumber<float>.MinNative(float x, float y) => x <= y ? x : y;
        static float INumber<float>.MinNumber(float x, float y) => float.IsNaN(x) ? y : (float.IsNaN(y) ? x : (x <= y ? x : y));
        static int INumber<float>.Sign(float value) => Math.Sign((double)value);

        static float IBinaryNumber<float>.Log2(float value) => (float)Math.Log2((double)value);
        static bool IBinaryNumber<float>.IsPow2(float value) => value > 0.0f && !float.IsNaN(value) && !float.IsInfinity(value) && (Math.Log2((double)value) % 1.0 == 0.0);

        int IFloatingPoint<float>.GetExponentByteCount() => 2;
        int IFloatingPoint<float>.GetExponentShortestBitLength() => 8;
        int IFloatingPoint<float>.GetSignificandBitLength() => 24;
        int IFloatingPoint<float>.GetSignificandByteCount() => 4;
        bool IFloatingPoint<float>.TryWriteExponentBigEndian(Span<byte> destination, out int bytesWritten) { if (destination.Length < 2) { bytesWritten = 0; return false; } int exp = Math.ILogB((double)this); destination[0] = (byte)(exp >> 8); destination[1] = (byte)exp; bytesWritten = 2; return true; }
        bool IFloatingPoint<float>.TryWriteExponentLittleEndian(Span<byte> destination, out int bytesWritten) { if (destination.Length < 2) { bytesWritten = 0; return false; } int exp = Math.ILogB((double)this); destination[0] = (byte)exp; destination[1] = (byte)(exp >> 8); bytesWritten = 2; return true; }
        bool IFloatingPoint<float>.TryWriteSignificandBigEndian(Span<byte> destination, out int bytesWritten) { if (destination.Length < 4) { bytesWritten = 0; return false; } uint b = BitConverter.SingleToUInt32Bits(this); for (int i = 0; i < 4; i++) destination[3 - i] = (byte)(b >> (i * 8)); bytesWritten = 4; return true; }
        bool IFloatingPoint<float>.TryWriteSignificandLittleEndian(Span<byte> destination, out int bytesWritten) { if (destination.Length < 4) { bytesWritten = 0; return false; } uint b = BitConverter.SingleToUInt32Bits(this); for (int i = 0; i < 4; i++) destination[i] = (byte)(b >> (i * 8)); bytesWritten = 4; return true; }
        int IFloatingPoint<float>.WriteExponentBigEndian(Span<byte> d) { if (!((IFloatingPoint<float>)this).TryWriteExponentBigEndian(d, out int n)) throw new ArgumentException(); return n; }
        int IFloatingPoint<float>.WriteExponentBigEndian(byte[] d) => ((IFloatingPoint<float>)this).WriteExponentBigEndian(d.AsSpan());
        int IFloatingPoint<float>.WriteExponentBigEndian(byte[] d, int i) => ((IFloatingPoint<float>)this).WriteExponentBigEndian(d.AsSpan(i));
        int IFloatingPoint<float>.WriteExponentLittleEndian(Span<byte> d) { if (!((IFloatingPoint<float>)this).TryWriteExponentLittleEndian(d, out int n)) throw new ArgumentException(); return n; }
        int IFloatingPoint<float>.WriteExponentLittleEndian(byte[] d) => ((IFloatingPoint<float>)this).WriteExponentLittleEndian(d.AsSpan());
        int IFloatingPoint<float>.WriteExponentLittleEndian(byte[] d, int i) => ((IFloatingPoint<float>)this).WriteExponentLittleEndian(d.AsSpan(i));
        int IFloatingPoint<float>.WriteSignificandBigEndian(Span<byte> d) { if (!((IFloatingPoint<float>)this).TryWriteSignificandBigEndian(d, out int n)) throw new ArgumentException(); return n; }
        int IFloatingPoint<float>.WriteSignificandBigEndian(byte[] d) => ((IFloatingPoint<float>)this).WriteSignificandBigEndian(d.AsSpan());
        int IFloatingPoint<float>.WriteSignificandBigEndian(byte[] d, int i) => ((IFloatingPoint<float>)this).WriteSignificandBigEndian(d.AsSpan(i));
        int IFloatingPoint<float>.WriteSignificandLittleEndian(Span<byte> d) { if (!((IFloatingPoint<float>)this).TryWriteSignificandLittleEndian(d, out int n)) throw new ArgumentException(); return n; }
        int IFloatingPoint<float>.WriteSignificandLittleEndian(byte[] d) => ((IFloatingPoint<float>)this).WriteSignificandLittleEndian(d.AsSpan());
        int IFloatingPoint<float>.WriteSignificandLittleEndian(byte[] d, int i) => ((IFloatingPoint<float>)this).WriteSignificandLittleEndian(d.AsSpan(i));
        static TInteger IFloatingPoint<float>.ConvertToInteger<TInteger>(float value) => TInteger.CreateSaturating(value);
        static TInteger IFloatingPoint<float>.ConvertToIntegerNative<TInteger>(float value) => TInteger.CreateTruncating(value);
        static float IFloatingPoint<float>.Ceiling(float x) => (float)Math.Ceiling((double)x);
        static float IFloatingPoint<float>.Floor(float x) => (float)Math.Floor((double)x);
        static float IFloatingPoint<float>.Round(float x) => (float)Math.Round((double)x);
        static float IFloatingPoint<float>.Round(float x, MidpointRounding mode) => (float)Math.Round((double)x, mode);
        static float IFloatingPoint<float>.Round(float x, int digits) => (float)Math.Round((double)x, digits);
        static float IFloatingPoint<float>.Round(float x, int digits, MidpointRounding mode) => (float)Math.Round((double)x, digits, mode);
        static float IFloatingPoint<float>.Truncate(float x) => (float)Math.Truncate((double)x);

        static float IExponentialFunctions<float>.Exp(float x) => (float)Math.Exp((double)x);
        static float IExponentialFunctions<float>.Exp10(float x) => (float)Math.Pow(10.0, (double)x);
        static float IExponentialFunctions<float>.Exp10M1(float x) => (float)(Math.Pow(10.0, (double)x) - 1.0);
        static float IExponentialFunctions<float>.Exp2(float x) => (float)Math.Pow(2.0, (double)x);
        static float IExponentialFunctions<float>.Exp2M1(float x) => (float)(Math.Pow(2.0, (double)x) - 1.0);
        static float IExponentialFunctions<float>.ExpM1(float x) => (float)(Math.Exp((double)x) - 1.0);

        static float IHyperbolicFunctions<float>.Acosh(float x) => (float)Math.Acosh((double)x);
        static float IHyperbolicFunctions<float>.Asinh(float x) => (float)Math.Asinh((double)x);
        static float IHyperbolicFunctions<float>.Atanh(float x) => (float)Math.Atanh((double)x);
        static float IHyperbolicFunctions<float>.Cosh(float x) => (float)Math.Cosh((double)x);
        static float IHyperbolicFunctions<float>.Sinh(float x) => (float)Math.Sinh((double)x);
        static float IHyperbolicFunctions<float>.Tanh(float x) => (float)Math.Tanh((double)x);

        static float ILogarithmicFunctions<float>.Log(float x) => (float)Math.Log((double)x);
        static float ILogarithmicFunctions<float>.Log(float x, float newBase) => (float)Math.Log((double)x, (double)newBase);
        static float ILogarithmicFunctions<float>.Log10(float x) => (float)Math.Log10((double)x);
        static float ILogarithmicFunctions<float>.Log10P1(float x) => (float)Math.Log10((double)x + 1.0);
        static float ILogarithmicFunctions<float>.Log2(float x) => (float)Math.Log2((double)x);
        static float ILogarithmicFunctions<float>.Log2P1(float x) => (float)Math.Log2((double)x + 1.0);
        static float ILogarithmicFunctions<float>.LogP1(float x) => (float)Math.Log((double)x + 1.0);

        static float IPowerFunctions<float>.Pow(float x, float y) => (float)Math.Pow((double)x, (double)y);

        static float IRootFunctions<float>.Cbrt(float x) => (float)Math.Cbrt((double)x);
        static float IRootFunctions<float>.Hypot(float x, float y) => (float)Math.Sqrt((double)x * (double)x + (double)y * (double)y);
        static float IRootFunctions<float>.RootN(float x, int n) => (float)Math.Pow((double)x, 1.0 / n);
        static float IRootFunctions<float>.Sqrt(float x) => (float)Math.Sqrt((double)x);

        static (float Sin, float Cos) ITrigonometricFunctions<float>.SinCos(float x) => ((float)Math.Sin((double)x), (float)Math.Cos((double)x));
        static (float SinPi, float CosPi) ITrigonometricFunctions<float>.SinCosPi(float x) => ((float)Math.Sin((double)x * Math.PI), (float)Math.Cos((double)x * Math.PI));
        static float ITrigonometricFunctions<float>.Acos(float x) => (float)Math.Acos((double)x);
        static float ITrigonometricFunctions<float>.AcosPi(float x) => (float)(Math.Acos((double)x) / Math.PI);
        static float ITrigonometricFunctions<float>.Asin(float x) => (float)Math.Asin((double)x);
        static float ITrigonometricFunctions<float>.AsinPi(float x) => (float)(Math.Asin((double)x) / Math.PI);
        static float ITrigonometricFunctions<float>.Atan(float x) => (float)Math.Atan((double)x);
        static float ITrigonometricFunctions<float>.AtanPi(float x) => (float)(Math.Atan((double)x) / Math.PI);
        static float ITrigonometricFunctions<float>.Cos(float x) => (float)Math.Cos((double)x);
        static float ITrigonometricFunctions<float>.CosPi(float x) => (float)Math.Cos((double)x * Math.PI);
        static float ITrigonometricFunctions<float>.DegreesToRadians(float degrees) => (float)((double)degrees * (Math.PI / 180.0));
        static float ITrigonometricFunctions<float>.RadiansToDegrees(float radians) => (float)((double)radians * (180.0 / Math.PI));
        static float ITrigonometricFunctions<float>.Sin(float x) => (float)Math.Sin((double)x);
        static float ITrigonometricFunctions<float>.SinPi(float x) => (float)Math.Sin((double)x * Math.PI);
        static float ITrigonometricFunctions<float>.Tan(float x) => (float)Math.Tan((double)x);
        static float ITrigonometricFunctions<float>.TanPi(float x) => (float)Math.Tan((double)x * Math.PI);

        static float IFloatingPointIeee754<float>.Atan2(float y, float x) => (float)Math.Atan2((double)y, (double)x);
        static float IFloatingPointIeee754<float>.Atan2Pi(float y, float x) => (float)(Math.Atan2((double)y, (double)x) / Math.PI);
        static float IFloatingPointIeee754<float>.BitDecrement(float x) => (float)Math.BitDecrement((double)x);
        static float IFloatingPointIeee754<float>.BitIncrement(float x) => (float)Math.BitIncrement((double)x);
        static float IFloatingPointIeee754<float>.FusedMultiplyAdd(float left, float right, float addend) => (float)Math.FusedMultiplyAdd((double)left, (double)right, (double)addend);
        static float IFloatingPointIeee754<float>.Ieee754Remainder(float left, float right) => (float)Math.IEEERemainder((double)left, (double)right);
        static float IFloatingPointIeee754<float>.Lerp(float value1, float value2, float amount) => (float)((double)value1 * (1.0 - (double)amount) + (double)value2 * (double)amount);
        static float IFloatingPointIeee754<float>.ReciprocalEstimate(float x) => 1.0f / x;
        static float IFloatingPointIeee754<float>.ReciprocalSqrtEstimate(float x) => (float)(1.0 / Math.Sqrt((double)x));
        static float IFloatingPointIeee754<float>.ScaleB(float x, int n) => (float)Math.ScaleB((double)x, n);
        static int IFloatingPointIeee754<float>.ILogB(float x) => Math.ILogB((double)x);
    }

    public partial struct Double : IBinaryFloatingPointIeee754<double>, IMinMaxValue<double>
    {
        static double IAdditiveIdentity<double, double>.AdditiveIdentity => 0.0;
        static double IMultiplicativeIdentity<double, double>.MultiplicativeIdentity => 1.0;
        static double INumberBase<double>.One => 1.0;
        static double INumberBase<double>.Zero => 0.0;
        static int INumberBase<double>.Radix => 2;
        static double ISignedNumber<double>.NegativeOne => -1.0;
        static double IMinMaxValue<double>.MaxValue => double.MaxValue;
        static double IMinMaxValue<double>.MinValue => double.MinValue;
        static double IBinaryNumber<double>.AllBitsSet => BitConverter.UInt64BitsToDouble(0xFFFFFFFFFFFFFFFFUL);
        static double IFloatingPointConstants<double>.E => Math.E;
        static double IFloatingPointConstants<double>.Pi => Math.PI;
        static double IFloatingPointConstants<double>.Tau => Math.Tau;
        static double IFloatingPointIeee754<double>.Epsilon => double.Epsilon;
        static double IFloatingPointIeee754<double>.NaN => double.NaN;
        static double IFloatingPointIeee754<double>.NegativeInfinity => double.NegativeInfinity;
        static double IFloatingPointIeee754<double>.NegativeZero => -0.0;
        static double IFloatingPointIeee754<double>.PositiveInfinity => double.PositiveInfinity;

        static double IAdditionOperators<double, double, double>.operator +(double left, double right) => left + right;
        static double ISubtractionOperators<double, double, double>.operator -(double left, double right) => left - right;
        static double IMultiplyOperators<double, double, double>.operator *(double left, double right) => left * right;
        static double IDivisionOperators<double, double, double>.operator /(double left, double right) => left / right;
        static double IModulusOperators<double, double, double>.operator %(double left, double right) => left % right;
        static double IIncrementOperators<double>.operator ++(double value) => value + 1.0;
        static double IDecrementOperators<double>.operator --(double value) => value - 1.0;
        static double IUnaryPlusOperators<double, double>.operator +(double value) => value;
        static double IUnaryNegationOperators<double, double>.operator -(double value) => -value;
        static double IBitwiseOperators<double, double, double>.operator &(double left, double right) => BitConverter.UInt64BitsToDouble(BitConverter.DoubleToUInt64Bits(left) & BitConverter.DoubleToUInt64Bits(right));
        static double IBitwiseOperators<double, double, double>.operator |(double left, double right) => BitConverter.UInt64BitsToDouble(BitConverter.DoubleToUInt64Bits(left) | BitConverter.DoubleToUInt64Bits(right));
        static double IBitwiseOperators<double, double, double>.operator ^(double left, double right) => BitConverter.UInt64BitsToDouble(BitConverter.DoubleToUInt64Bits(left) ^ BitConverter.DoubleToUInt64Bits(right));
        static double IBitwiseOperators<double, double, double>.operator ~(double value) => BitConverter.UInt64BitsToDouble(~BitConverter.DoubleToUInt64Bits(value));
        static bool IEqualityOperators<double, double, bool>.operator ==(double left, double right) => left == right;
        static bool IEqualityOperators<double, double, bool>.operator !=(double left, double right) => left != right;
        static bool IComparisonOperators<double, double, bool>.operator <(double left, double right) => left < right;
        static bool IComparisonOperators<double, double, bool>.operator <=(double left, double right) => left <= right;
        static bool IComparisonOperators<double, double, bool>.operator >(double left, double right) => left > right;
        static bool IComparisonOperators<double, double, bool>.operator >=(double left, double right) => left >= right;

        int IComparable.CompareTo(object? obj) { if (obj is null) return 1; if (obj is double other) return CompareTo(other); throw new ArgumentException(); }
        string IFormattable.ToString(string? format, IFormatProvider? formatProvider) => ToString(format, formatProvider);
        bool ISpanFormattable.TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatChars(format.Length > 0 ? ToString(new string(format), provider) : ToString(), destination, out charsWritten);
        bool IUtf8SpanFormattable.TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatUtf8(format.Length > 0 ? ToString(new string(format), provider) : ToString(), utf8Destination, out bytesWritten);

        static double INumberBase<double>.Abs(double value) => Math.Abs(value);
        static double INumberBase<double>.CreateChecked<TOther>(TOther value) => GenericMathConvert.ToDouble(value);
        static double INumberBase<double>.CreateSaturating<TOther>(TOther value) => GenericMathConvert.ToDouble(value);
        static double INumberBase<double>.CreateTruncating<TOther>(TOther value) => GenericMathConvert.ToDouble(value);
        static double INumberBase<double>.MaxMagnitude(double x, double y) => double.IsNaN(x) || double.IsNaN(y) ? double.NaN : (Math.Abs(x) >= Math.Abs(y) ? x : y);
        static double INumberBase<double>.MaxMagnitudeNumber(double x, double y) => double.IsNaN(x) ? y : (double.IsNaN(y) ? x : (Math.Abs(x) >= Math.Abs(y) ? x : y));
        static double INumberBase<double>.MinMagnitude(double x, double y) => double.IsNaN(x) || double.IsNaN(y) ? double.NaN : (Math.Abs(x) <= Math.Abs(y) ? x : y);
        static double INumberBase<double>.MinMagnitudeNumber(double x, double y) => double.IsNaN(x) ? y : (double.IsNaN(y) ? x : (Math.Abs(x) <= Math.Abs(y) ? x : y));
        static double INumberBase<double>.MultiplyAddEstimate(double left, double right, double addend) => left * right + addend;
        static bool INumberBase<double>.IsCanonical(double value) => true;
        static bool INumberBase<double>.IsComplexNumber(double value) => false;
        static bool INumberBase<double>.IsEvenInteger(double value) => !double.IsNaN(value) && !double.IsInfinity(value) && Math.Truncate(value) == value && (value % 2.0 == 0.0);
        static bool INumberBase<double>.IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
        static bool INumberBase<double>.IsImaginaryNumber(double value) => false;
        static bool INumberBase<double>.IsInfinity(double value) => double.IsInfinity(value);
        static bool INumberBase<double>.IsInteger(double value) => !double.IsNaN(value) && !double.IsInfinity(value) && Math.Truncate(value) == value;
        static bool INumberBase<double>.IsNaN(double value) => double.IsNaN(value);
        static bool INumberBase<double>.IsNegative(double value) => (BitConverter.DoubleToUInt64Bits(value) >> 63) != 0;
        static bool INumberBase<double>.IsNegativeInfinity(double value) => double.IsNegativeInfinity(value);
        static bool INumberBase<double>.IsNormal(double value) => !double.IsNaN(value) && !double.IsInfinity(value) && value != 0.0 && Math.Abs(value) >= 2.2250738585072014E-308;
        static bool INumberBase<double>.IsOddInteger(double value) => !double.IsNaN(value) && !double.IsInfinity(value) && Math.Truncate(value) == value && (value % 2.0 != 0.0);
        static bool INumberBase<double>.IsPositive(double value) => (BitConverter.DoubleToUInt64Bits(value) >> 63) == 0;
        static bool INumberBase<double>.IsPositiveInfinity(double value) => double.IsPositiveInfinity(value);
        static bool INumberBase<double>.IsRealNumber(double value) => !double.IsNaN(value);
        static bool INumberBase<double>.IsSubnormal(double value) => value != 0.0 && Math.Abs(value) < 2.2250738585072014E-308;
        static bool INumberBase<double>.IsZero(double value) => value == 0.0;

        static double INumberBase<double>.Parse(string s, IFormatProvider? provider) => double.Parse(s);
        static double INumberBase<double>.Parse(string s, NumberStyles style, IFormatProvider? provider) => double.Parse(s);
        static double INumberBase<double>.Parse(ReadOnlySpan<char> s, IFormatProvider? provider) => double.Parse(new string(s));
        static double INumberBase<double>.Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider) => double.Parse(new string(s));
        static double INumberBase<double>.Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider) => double.Parse(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static double INumberBase<double>.Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider) => double.Parse(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static bool INumberBase<double>.TryParse(string? s, IFormatProvider? provider, out double result) => double.TryParse(s, out result);
        static bool INumberBase<double>.TryParse(string? s, NumberStyles style, IFormatProvider? provider, out double result) => double.TryParse(s, out result);
        static bool INumberBase<double>.TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out double result) => double.TryParse(new string(s), out result);
        static bool INumberBase<double>.TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out double result) => double.TryParse(new string(s), out result);
        static bool INumberBase<double>.TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out double result) => double.TryParse(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<double>.TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out double result) => double.TryParse(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<double>.TryParsePartial(string? s, IFormatProvider? provider, out double result, out int charsConsumed) { if (double.TryParse(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<double>.TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out double result, out int charsConsumed) { if (double.TryParse(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<double>.TryParsePartial(ReadOnlySpan<char> s, IFormatProvider? provider, out double result, out int charsConsumed) { if (double.TryParse(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<double>.TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out double result, out int charsConsumed) { if (double.TryParse(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<double>.TryParsePartial(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out double result, out int bytesConsumed) { if (double.TryParse(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }
        static bool INumberBase<double>.TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out double result, out int bytesConsumed) { if (double.TryParse(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }

        static double INumber<double>.Clamp(double value, double min, double max) => value < min ? min : (value > max ? max : value);
        static double INumber<double>.ClampNative(double value, double min, double max) => value < min ? min : (value > max ? max : value);
        static double INumber<double>.CopySign(double value, double sign) => Math.CopySign(value, sign);
        static double INumber<double>.Max(double x, double y) => double.IsNaN(x) || double.IsNaN(y) ? double.NaN : (x >= y ? x : y);
        static double INumber<double>.MaxNative(double x, double y) => x >= y ? x : y;
        static double INumber<double>.MaxNumber(double x, double y) => double.IsNaN(x) ? y : (double.IsNaN(y) ? x : (x >= y ? x : y));
        static double INumber<double>.Min(double x, double y) => double.IsNaN(x) || double.IsNaN(y) ? double.NaN : (x <= y ? x : y);
        static double INumber<double>.MinNative(double x, double y) => x <= y ? x : y;
        static double INumber<double>.MinNumber(double x, double y) => double.IsNaN(x) ? y : (double.IsNaN(y) ? x : (x <= y ? x : y));
        static int INumber<double>.Sign(double value) => Math.Sign(value);

        static double IBinaryNumber<double>.Log2(double value) => Math.Log2(value);
        static bool IBinaryNumber<double>.IsPow2(double value) => value > 0.0 && !double.IsNaN(value) && !double.IsInfinity(value) && (Math.Log2(value) % 1.0 == 0.0);

        int IFloatingPoint<double>.GetExponentByteCount() => 2;
        int IFloatingPoint<double>.GetExponentShortestBitLength() => 11;
        int IFloatingPoint<double>.GetSignificandBitLength() => 53;
        int IFloatingPoint<double>.GetSignificandByteCount() => 8;
        bool IFloatingPoint<double>.TryWriteExponentBigEndian(Span<byte> destination, out int bytesWritten) { if (destination.Length < 2) { bytesWritten = 0; return false; } int exp = Math.ILogB(this); destination[0] = (byte)(exp >> 8); destination[1] = (byte)exp; bytesWritten = 2; return true; }
        bool IFloatingPoint<double>.TryWriteExponentLittleEndian(Span<byte> destination, out int bytesWritten) { if (destination.Length < 2) { bytesWritten = 0; return false; } int exp = Math.ILogB(this); destination[0] = (byte)exp; destination[1] = (byte)(exp >> 8); bytesWritten = 2; return true; }
        bool IFloatingPoint<double>.TryWriteSignificandBigEndian(Span<byte> destination, out int bytesWritten) { if (destination.Length < 8) { bytesWritten = 0; return false; } ulong b = BitConverter.DoubleToUInt64Bits(this); for (int i = 0; i < 8; i++) destination[7 - i] = (byte)(b >> (i * 8)); bytesWritten = 8; return true; }
        bool IFloatingPoint<double>.TryWriteSignificandLittleEndian(Span<byte> destination, out int bytesWritten) { if (destination.Length < 8) { bytesWritten = 0; return false; } ulong b = BitConverter.DoubleToUInt64Bits(this); for (int i = 0; i < 8; i++) destination[i] = (byte)(b >> (i * 8)); bytesWritten = 8; return true; }
        int IFloatingPoint<double>.WriteExponentBigEndian(Span<byte> d) { if (!((IFloatingPoint<double>)this).TryWriteExponentBigEndian(d, out int n)) throw new ArgumentException(); return n; }
        int IFloatingPoint<double>.WriteExponentBigEndian(byte[] d) => ((IFloatingPoint<double>)this).WriteExponentBigEndian(d.AsSpan());
        int IFloatingPoint<double>.WriteExponentBigEndian(byte[] d, int i) => ((IFloatingPoint<double>)this).WriteExponentBigEndian(d.AsSpan(i));
        int IFloatingPoint<double>.WriteExponentLittleEndian(Span<byte> d) { if (!((IFloatingPoint<double>)this).TryWriteExponentLittleEndian(d, out int n)) throw new ArgumentException(); return n; }
        int IFloatingPoint<double>.WriteExponentLittleEndian(byte[] d) => ((IFloatingPoint<double>)this).WriteExponentLittleEndian(d.AsSpan());
        int IFloatingPoint<double>.WriteExponentLittleEndian(byte[] d, int i) => ((IFloatingPoint<double>)this).WriteExponentLittleEndian(d.AsSpan(i));
        int IFloatingPoint<double>.WriteSignificandBigEndian(Span<byte> d) { if (!((IFloatingPoint<double>)this).TryWriteSignificandBigEndian(d, out int n)) throw new ArgumentException(); return n; }
        int IFloatingPoint<double>.WriteSignificandBigEndian(byte[] d) => ((IFloatingPoint<double>)this).WriteSignificandBigEndian(d.AsSpan());
        int IFloatingPoint<double>.WriteSignificandBigEndian(byte[] d, int i) => ((IFloatingPoint<double>)this).WriteSignificandBigEndian(d.AsSpan(i));
        int IFloatingPoint<double>.WriteSignificandLittleEndian(Span<byte> d) { if (!((IFloatingPoint<double>)this).TryWriteSignificandLittleEndian(d, out int n)) throw new ArgumentException(); return n; }
        int IFloatingPoint<double>.WriteSignificandLittleEndian(byte[] d) => ((IFloatingPoint<double>)this).WriteSignificandLittleEndian(d.AsSpan());
        int IFloatingPoint<double>.WriteSignificandLittleEndian(byte[] d, int i) => ((IFloatingPoint<double>)this).WriteSignificandLittleEndian(d.AsSpan(i));
        static TInteger IFloatingPoint<double>.ConvertToInteger<TInteger>(double value) => TInteger.CreateSaturating(value);
        static TInteger IFloatingPoint<double>.ConvertToIntegerNative<TInteger>(double value) => TInteger.CreateTruncating(value);
        static double IFloatingPoint<double>.Ceiling(double x) => Math.Ceiling(x);
        static double IFloatingPoint<double>.Floor(double x) => Math.Floor(x);
        static double IFloatingPoint<double>.Round(double x) => Math.Round(x);
        static double IFloatingPoint<double>.Round(double x, MidpointRounding mode) => Math.Round(x, mode);
        static double IFloatingPoint<double>.Round(double x, int digits) => Math.Round(x, digits);
        static double IFloatingPoint<double>.Round(double x, int digits, MidpointRounding mode) => Math.Round(x, digits, mode);
        static double IFloatingPoint<double>.Truncate(double x) => Math.Truncate(x);

        static double IExponentialFunctions<double>.Exp(double x) => Math.Exp(x);
        static double IExponentialFunctions<double>.Exp10(double x) => Math.Pow(10.0, x);
        static double IExponentialFunctions<double>.Exp10M1(double x) => Math.Pow(10.0, x) - 1.0;
        static double IExponentialFunctions<double>.Exp2(double x) => Math.Pow(2.0, x);
        static double IExponentialFunctions<double>.Exp2M1(double x) => Math.Pow(2.0, x) - 1.0;
        static double IExponentialFunctions<double>.ExpM1(double x) => Math.Exp(x) - 1.0;

        static double IHyperbolicFunctions<double>.Acosh(double x) => Math.Acosh(x);
        static double IHyperbolicFunctions<double>.Asinh(double x) => Math.Asinh(x);
        static double IHyperbolicFunctions<double>.Atanh(double x) => Math.Atanh(x);
        static double IHyperbolicFunctions<double>.Cosh(double x) => Math.Cosh(x);
        static double IHyperbolicFunctions<double>.Sinh(double x) => Math.Sinh(x);
        static double IHyperbolicFunctions<double>.Tanh(double x) => Math.Tanh(x);

        static double ILogarithmicFunctions<double>.Log(double x) => Math.Log(x);
        static double ILogarithmicFunctions<double>.Log(double x, double newBase) => Math.Log(x, newBase);
        static double ILogarithmicFunctions<double>.Log10(double x) => Math.Log10(x);
        static double ILogarithmicFunctions<double>.Log10P1(double x) => Math.Log10(x + 1.0);
        static double ILogarithmicFunctions<double>.Log2(double x) => Math.Log2(x);
        static double ILogarithmicFunctions<double>.Log2P1(double x) => Math.Log2(x + 1.0);
        static double ILogarithmicFunctions<double>.LogP1(double x) => Math.Log(x + 1.0);

        static double IPowerFunctions<double>.Pow(double x, double y) => Math.Pow(x, y);

        static double IRootFunctions<double>.Cbrt(double x) => Math.Cbrt(x);
        static double IRootFunctions<double>.Hypot(double x, double y) => Math.Sqrt(x * x + y * y);
        static double IRootFunctions<double>.RootN(double x, int n) => Math.Pow(x, 1.0 / n);
        static double IRootFunctions<double>.Sqrt(double x) => Math.Sqrt(x);

        static (double Sin, double Cos) ITrigonometricFunctions<double>.SinCos(double x) => (Math.Sin(x), Math.Cos(x));
        static (double SinPi, double CosPi) ITrigonometricFunctions<double>.SinCosPi(double x) => (Math.Sin(x * Math.PI), Math.Cos(x * Math.PI));
        static double ITrigonometricFunctions<double>.Acos(double x) => Math.Acos(x);
        static double ITrigonometricFunctions<double>.AcosPi(double x) => Math.Acos(x) / Math.PI;
        static double ITrigonometricFunctions<double>.Asin(double x) => Math.Asin(x);
        static double ITrigonometricFunctions<double>.AsinPi(double x) => Math.Asin(x) / Math.PI;
        static double ITrigonometricFunctions<double>.Atan(double x) => Math.Atan(x);
        static double ITrigonometricFunctions<double>.AtanPi(double x) => Math.Atan(x) / Math.PI;
        static double ITrigonometricFunctions<double>.Cos(double x) => Math.Cos(x);
        static double ITrigonometricFunctions<double>.CosPi(double x) => Math.Cos(x * Math.PI);
        static double ITrigonometricFunctions<double>.DegreesToRadians(double degrees) => degrees * (Math.PI / 180.0);
        static double ITrigonometricFunctions<double>.RadiansToDegrees(double radians) => radians * (180.0 / Math.PI);
        static double ITrigonometricFunctions<double>.Sin(double x) => Math.Sin(x);
        static double ITrigonometricFunctions<double>.SinPi(double x) => Math.Sin(x * Math.PI);
        static double ITrigonometricFunctions<double>.Tan(double x) => Math.Tan(x);
        static double ITrigonometricFunctions<double>.TanPi(double x) => Math.Tan(x * Math.PI);

        static double IFloatingPointIeee754<double>.Atan2(double y, double x) => Math.Atan2(y, x);
        static double IFloatingPointIeee754<double>.Atan2Pi(double y, double x) => Math.Atan2(y, x) / Math.PI;
        static double IFloatingPointIeee754<double>.BitDecrement(double x) => Math.BitDecrement(x);
        static double IFloatingPointIeee754<double>.BitIncrement(double x) => Math.BitIncrement(x);
        static double IFloatingPointIeee754<double>.FusedMultiplyAdd(double left, double right, double addend) => Math.FusedMultiplyAdd(left, right, addend);
        static double IFloatingPointIeee754<double>.Ieee754Remainder(double left, double right) => Math.IEEERemainder(left, right);
        static double IFloatingPointIeee754<double>.Lerp(double value1, double value2, double amount) => value1 * (1.0 - amount) + value2 * amount;
        static double IFloatingPointIeee754<double>.ReciprocalEstimate(double x) => 1.0 / x;
        static double IFloatingPointIeee754<double>.ReciprocalSqrtEstimate(double x) => 1.0 / Math.Sqrt(x);
        static double IFloatingPointIeee754<double>.ScaleB(double x, int n) => Math.ScaleB(x, n);
        static int IFloatingPointIeee754<double>.ILogB(double x) => Math.ILogB(x);
    }

    public readonly partial struct Decimal : INumber<decimal>, ISignedNumber<decimal>, IMinMaxValue<decimal>
    {
        static decimal IAdditiveIdentity<decimal, decimal>.AdditiveIdentity => 0m;
        static decimal IMultiplicativeIdentity<decimal, decimal>.MultiplicativeIdentity => 1m;
        static decimal INumberBase<decimal>.One => 1m;
        static decimal INumberBase<decimal>.Zero => 0m;
        static int INumberBase<decimal>.Radix => 10;
        static decimal ISignedNumber<decimal>.NegativeOne => -1m;
        static decimal IMinMaxValue<decimal>.MaxValue => decimal.MaxValue;
        static decimal IMinMaxValue<decimal>.MinValue => decimal.MinValue;

        static decimal IAdditionOperators<decimal, decimal, decimal>.operator +(decimal left, decimal right) => left + right;
        static decimal ISubtractionOperators<decimal, decimal, decimal>.operator -(decimal left, decimal right) => left - right;
        static decimal IMultiplyOperators<decimal, decimal, decimal>.operator *(decimal left, decimal right) => left * right;
        static decimal IDivisionOperators<decimal, decimal, decimal>.operator /(decimal left, decimal right) => left / right;
        static decimal IModulusOperators<decimal, decimal, decimal>.operator %(decimal left, decimal right) => left % right;
        static decimal IIncrementOperators<decimal>.operator ++(decimal value) => value + 1m;
        static decimal IDecrementOperators<decimal>.operator --(decimal value) => value - 1m;
        static decimal IUnaryPlusOperators<decimal, decimal>.operator +(decimal value) => value;
        static decimal IUnaryNegationOperators<decimal, decimal>.operator -(decimal value) => -value;
        static bool IEqualityOperators<decimal, decimal, bool>.operator ==(decimal left, decimal right) => left == right;
        static bool IEqualityOperators<decimal, decimal, bool>.operator !=(decimal left, decimal right) => left != right;
        static bool IComparisonOperators<decimal, decimal, bool>.operator <(decimal left, decimal right) => left < right;
        static bool IComparisonOperators<decimal, decimal, bool>.operator <=(decimal left, decimal right) => left <= right;
        static bool IComparisonOperators<decimal, decimal, bool>.operator >(decimal left, decimal right) => left > right;
        static bool IComparisonOperators<decimal, decimal, bool>.operator >=(decimal left, decimal right) => left >= right;

        int IComparable.CompareTo(object? obj) { if (obj is null) return 1; if (obj is decimal other) return CompareTo(other); throw new ArgumentException(); }
        string IFormattable.ToString(string? format, IFormatProvider? formatProvider) => ToString(format, formatProvider);
        bool ISpanFormattable.TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatChars(format.Length > 0 ? ToString(new string(format), provider) : ToString(), destination, out charsWritten);
        bool IUtf8SpanFormattable.TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatUtf8(format.Length > 0 ? ToString(new string(format), provider) : ToString(), utf8Destination, out bytesWritten);

        private static decimal AbsHelper(decimal value) => value < 0m ? -value : value;
        private static decimal SaturateHelper(double d)
        {
            if (double.IsNaN(d)) return 0m;
            if (d >= (double)decimal.MaxValue) return decimal.MaxValue;
            if (d <= (double)decimal.MinValue) return decimal.MinValue;
            return (decimal)d;
        }
        static decimal INumberBase<decimal>.Abs(decimal value) => AbsHelper(value);
        static decimal INumberBase<decimal>.CreateChecked<TOther>(TOther value) => (decimal)GenericMathConvert.ToDouble(value);
        static decimal INumberBase<decimal>.CreateSaturating<TOther>(TOther value) => SaturateHelper(GenericMathConvert.ToDouble(value));
        static decimal INumberBase<decimal>.CreateTruncating<TOther>(TOther value) => SaturateHelper(GenericMathConvert.ToDouble(value));
        static decimal INumberBase<decimal>.MaxMagnitude(decimal x, decimal y) => AbsHelper(x) >= AbsHelper(y) ? x : y;
        static decimal INumberBase<decimal>.MaxMagnitudeNumber(decimal x, decimal y) => AbsHelper(x) >= AbsHelper(y) ? x : y;
        static decimal INumberBase<decimal>.MinMagnitude(decimal x, decimal y) => AbsHelper(x) <= AbsHelper(y) ? x : y;
        static decimal INumberBase<decimal>.MinMagnitudeNumber(decimal x, decimal y) => AbsHelper(x) <= AbsHelper(y) ? x : y;
        static decimal INumberBase<decimal>.MultiplyAddEstimate(decimal left, decimal right, decimal addend) => left * right + addend;
        static bool INumberBase<decimal>.IsCanonical(decimal value) => true;
        static bool INumberBase<decimal>.IsComplexNumber(decimal value) => false;
        static bool INumberBase<decimal>.IsEvenInteger(decimal value) => decimal.Truncate(value) == value && (value % 2m == 0m);
        static bool INumberBase<decimal>.IsFinite(decimal value) => true;
        static bool INumberBase<decimal>.IsImaginaryNumber(decimal value) => false;
        static bool INumberBase<decimal>.IsInfinity(decimal value) => false;
        static bool INumberBase<decimal>.IsInteger(decimal value) => decimal.Truncate(value) == value;
        static bool INumberBase<decimal>.IsNaN(decimal value) => false;
        static bool INumberBase<decimal>.IsNegative(decimal value) => value < 0m;
        static bool INumberBase<decimal>.IsNegativeInfinity(decimal value) => false;
        static bool INumberBase<decimal>.IsNormal(decimal value) => value != 0m;
        static bool INumberBase<decimal>.IsOddInteger(decimal value) => decimal.Truncate(value) == value && (value % 2m != 0m);
        static bool INumberBase<decimal>.IsPositive(decimal value) => value >= 0m;
        static bool INumberBase<decimal>.IsPositiveInfinity(decimal value) => false;
        static bool INumberBase<decimal>.IsRealNumber(decimal value) => true;
        static bool INumberBase<decimal>.IsSubnormal(decimal value) => false;
        static bool INumberBase<decimal>.IsZero(decimal value) => value == 0m;

        static decimal INumberBase<decimal>.Parse(string s, IFormatProvider? provider) => decimal.Parse(s);
        static decimal INumberBase<decimal>.Parse(string s, NumberStyles style, IFormatProvider? provider) => decimal.Parse(s);
        static decimal INumberBase<decimal>.Parse(ReadOnlySpan<char> s, IFormatProvider? provider) => decimal.Parse(new string(s));
        static decimal INumberBase<decimal>.Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider) => decimal.Parse(new string(s));
        static decimal INumberBase<decimal>.Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider) => decimal.Parse(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static decimal INumberBase<decimal>.Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider) => decimal.Parse(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static bool INumberBase<decimal>.TryParse(string? s, IFormatProvider? provider, out decimal result) => decimal.TryParse(s, out result);
        static bool INumberBase<decimal>.TryParse(string? s, NumberStyles style, IFormatProvider? provider, out decimal result) => decimal.TryParse(s, out result);
        static bool INumberBase<decimal>.TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out decimal result) => decimal.TryParse(new string(s), out result);
        static bool INumberBase<decimal>.TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out decimal result) => decimal.TryParse(new string(s), out result);
        static bool INumberBase<decimal>.TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out decimal result) => decimal.TryParse(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<decimal>.TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out decimal result) => decimal.TryParse(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<decimal>.TryParsePartial(string? s, IFormatProvider? provider, out decimal result, out int charsConsumed) { if (decimal.TryParse(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<decimal>.TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out decimal result, out int charsConsumed) { if (decimal.TryParse(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<decimal>.TryParsePartial(ReadOnlySpan<char> s, IFormatProvider? provider, out decimal result, out int charsConsumed) { if (decimal.TryParse(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<decimal>.TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out decimal result, out int charsConsumed) { if (decimal.TryParse(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<decimal>.TryParsePartial(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out decimal result, out int bytesConsumed) { if (decimal.TryParse(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }
        static bool INumberBase<decimal>.TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out decimal result, out int bytesConsumed) { if (decimal.TryParse(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }

        static decimal INumber<decimal>.Clamp(decimal value, decimal min, decimal max) => value < min ? min : (value > max ? max : value);
        static decimal INumber<decimal>.ClampNative(decimal value, decimal min, decimal max) => value < min ? min : (value > max ? max : value);
        static decimal INumber<decimal>.CopySign(decimal value, decimal sign) => sign < 0m ? -AbsHelper(value) : AbsHelper(value);
        static decimal INumber<decimal>.Max(decimal x, decimal y) => x >= y ? x : y;
        static decimal INumber<decimal>.MaxNative(decimal x, decimal y) => x >= y ? x : y;
        static decimal INumber<decimal>.MaxNumber(decimal x, decimal y) => x >= y ? x : y;
        static decimal INumber<decimal>.Min(decimal x, decimal y) => x <= y ? x : y;
        static decimal INumber<decimal>.MinNative(decimal x, decimal y) => x <= y ? x : y;
        static decimal INumber<decimal>.MinNumber(decimal x, decimal y) => x <= y ? x : y;
        static int INumber<decimal>.Sign(decimal value) => value < 0m ? -1 : (value > 0m ? 1 : 0);
    }
}

namespace System.Numerics
{
    public readonly partial struct BigInteger : INumber<BigInteger>, ISignedNumber<BigInteger>
    {
        static BigInteger IAdditiveIdentity<BigInteger, BigInteger>.AdditiveIdentity => BigInteger.Zero;
        static BigInteger IMultiplicativeIdentity<BigInteger, BigInteger>.MultiplicativeIdentity => BigInteger.One;
        static BigInteger INumberBase<BigInteger>.One => BigInteger.One;
        static BigInteger INumberBase<BigInteger>.Zero => BigInteger.Zero;
        static int INumberBase<BigInteger>.Radix => 2;
        static BigInteger ISignedNumber<BigInteger>.NegativeOne => BigInteger.MinusOne;

        static BigInteger IAdditionOperators<BigInteger, BigInteger, BigInteger>.operator +(BigInteger left, BigInteger right) => left + right;
        static BigInteger ISubtractionOperators<BigInteger, BigInteger, BigInteger>.operator -(BigInteger left, BigInteger right) => left - right;
        static BigInteger IMultiplyOperators<BigInteger, BigInteger, BigInteger>.operator *(BigInteger left, BigInteger right) => left * right;
        static BigInteger IDivisionOperators<BigInteger, BigInteger, BigInteger>.operator /(BigInteger left, BigInteger right) => left / right;
        static BigInteger IModulusOperators<BigInteger, BigInteger, BigInteger>.operator %(BigInteger left, BigInteger right) => left % right;
        static BigInteger IIncrementOperators<BigInteger>.operator ++(BigInteger value) => value + BigInteger.One;
        static BigInteger IDecrementOperators<BigInteger>.operator --(BigInteger value) => value - BigInteger.One;
        static BigInteger IUnaryPlusOperators<BigInteger, BigInteger>.operator +(BigInteger value) => value;
        static BigInteger IUnaryNegationOperators<BigInteger, BigInteger>.operator -(BigInteger value) => -value;
        static bool IEqualityOperators<BigInteger, BigInteger, bool>.operator ==(BigInteger left, BigInteger right) => left == right;
        static bool IEqualityOperators<BigInteger, BigInteger, bool>.operator !=(BigInteger left, BigInteger right) => left != right;
        static bool IComparisonOperators<BigInteger, BigInteger, bool>.operator <(BigInteger left, BigInteger right) => left < right;
        static bool IComparisonOperators<BigInteger, BigInteger, bool>.operator <=(BigInteger left, BigInteger right) => left <= right;
        static bool IComparisonOperators<BigInteger, BigInteger, bool>.operator >(BigInteger left, BigInteger right) => left > right;
        static bool IComparisonOperators<BigInteger, BigInteger, bool>.operator >=(BigInteger left, BigInteger right) => left >= right;

        int IComparable.CompareTo(object? obj) { if (obj is null) return 1; if (obj is BigInteger other) return CompareTo(other); throw new ArgumentException(); }
        string IFormattable.ToString(string? format, IFormatProvider? formatProvider) => ToString(format, formatProvider);
        bool ISpanFormattable.TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatChars(format.Length > 0 ? ToString(new string(format), provider) : ToString(), destination, out charsWritten);
        bool IUtf8SpanFormattable.TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatUtf8(format.Length > 0 ? ToString(new string(format), provider) : ToString(), utf8Destination, out bytesWritten);

        static BigInteger INumberBase<BigInteger>.Abs(BigInteger value) => BigInteger.Abs(value);
        static BigInteger INumberBase<BigInteger>.CreateChecked<TOther>(TOther value) => new BigInteger(GenericMathConvert.ToInt64Checked(value));
        static BigInteger INumberBase<BigInteger>.CreateSaturating<TOther>(TOther value) => new BigInteger(GenericMathConvert.ToInt64Truncating(value));
        static BigInteger INumberBase<BigInteger>.CreateTruncating<TOther>(TOther value) => new BigInteger(GenericMathConvert.ToInt64Truncating(value));
        static BigInteger INumberBase<BigInteger>.MaxMagnitude(BigInteger x, BigInteger y) => BigInteger.Abs(x) >= BigInteger.Abs(y) ? x : y;
        static BigInteger INumberBase<BigInteger>.MaxMagnitudeNumber(BigInteger x, BigInteger y) => BigInteger.Abs(x) >= BigInteger.Abs(y) ? x : y;
        static BigInteger INumberBase<BigInteger>.MinMagnitude(BigInteger x, BigInteger y) => BigInteger.Abs(x) <= BigInteger.Abs(y) ? x : y;
        static BigInteger INumberBase<BigInteger>.MinMagnitudeNumber(BigInteger x, BigInteger y) => BigInteger.Abs(x) <= BigInteger.Abs(y) ? x : y;
        static BigInteger INumberBase<BigInteger>.MultiplyAddEstimate(BigInteger left, BigInteger right, BigInteger addend) => left * right + addend;
        static bool INumberBase<BigInteger>.IsCanonical(BigInteger value) => true;
        static bool INumberBase<BigInteger>.IsComplexNumber(BigInteger value) => false;
        static bool INumberBase<BigInteger>.IsEvenInteger(BigInteger value) => value.IsEven;
        static bool INumberBase<BigInteger>.IsFinite(BigInteger value) => true;
        static bool INumberBase<BigInteger>.IsImaginaryNumber(BigInteger value) => false;
        static bool INumberBase<BigInteger>.IsInfinity(BigInteger value) => false;
        static bool INumberBase<BigInteger>.IsInteger(BigInteger value) => true;
        static bool INumberBase<BigInteger>.IsNaN(BigInteger value) => false;
        static bool INumberBase<BigInteger>.IsNegative(BigInteger value) => value.Sign < 0;
        static bool INumberBase<BigInteger>.IsNegativeInfinity(BigInteger value) => false;
        static bool INumberBase<BigInteger>.IsNormal(BigInteger value) => !value.IsZero;
        static bool INumberBase<BigInteger>.IsOddInteger(BigInteger value) => !value.IsEven;
        static bool INumberBase<BigInteger>.IsPositive(BigInteger value) => value.Sign >= 0;
        static bool INumberBase<BigInteger>.IsPositiveInfinity(BigInteger value) => false;
        static bool INumberBase<BigInteger>.IsRealNumber(BigInteger value) => true;
        static bool INumberBase<BigInteger>.IsSubnormal(BigInteger value) => false;
        static bool INumberBase<BigInteger>.IsZero(BigInteger value) => value.IsZero;

        static BigInteger INumberBase<BigInteger>.Parse(string s, IFormatProvider? provider) => BigInteger.Parse(s);
        static BigInteger INumberBase<BigInteger>.Parse(string s, NumberStyles style, IFormatProvider? provider) => BigInteger.Parse(s);
        static BigInteger INumberBase<BigInteger>.Parse(ReadOnlySpan<char> s, IFormatProvider? provider) => BigInteger.Parse(new string(s));
        static BigInteger INumberBase<BigInteger>.Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider) => BigInteger.Parse(new string(s));
        static BigInteger INumberBase<BigInteger>.Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider) => BigInteger.Parse(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static BigInteger INumberBase<BigInteger>.Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider) => BigInteger.Parse(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static bool INumberBase<BigInteger>.TryParse(string? s, IFormatProvider? provider, out BigInteger result) => BigInteger.TryParse(s, out result);
        static bool INumberBase<BigInteger>.TryParse(string? s, NumberStyles style, IFormatProvider? provider, out BigInteger result) => BigInteger.TryParse(s, out result);
        static bool INumberBase<BigInteger>.TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out BigInteger result) => BigInteger.TryParse(new string(s), out result);
        static bool INumberBase<BigInteger>.TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out BigInteger result) => BigInteger.TryParse(new string(s), out result);
        static bool INumberBase<BigInteger>.TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out BigInteger result) => BigInteger.TryParse(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<BigInteger>.TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out BigInteger result) => BigInteger.TryParse(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<BigInteger>.TryParsePartial(string? s, IFormatProvider? provider, out BigInteger result, out int charsConsumed) { if (BigInteger.TryParse(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<BigInteger>.TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out BigInteger result, out int charsConsumed) { if (BigInteger.TryParse(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<BigInteger>.TryParsePartial(ReadOnlySpan<char> s, IFormatProvider? provider, out BigInteger result, out int charsConsumed) { if (BigInteger.TryParse(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<BigInteger>.TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out BigInteger result, out int charsConsumed) { if (BigInteger.TryParse(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<BigInteger>.TryParsePartial(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out BigInteger result, out int bytesConsumed) { if (BigInteger.TryParse(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }
        static bool INumberBase<BigInteger>.TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out BigInteger result, out int bytesConsumed) { if (BigInteger.TryParse(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }

        static BigInteger INumber<BigInteger>.Clamp(BigInteger value, BigInteger min, BigInteger max) => value < min ? min : (value > max ? max : value);
        static BigInteger INumber<BigInteger>.ClampNative(BigInteger value, BigInteger min, BigInteger max) => value < min ? min : (value > max ? max : value);
        static BigInteger INumber<BigInteger>.CopySign(BigInteger value, BigInteger sign) => sign.Sign < 0 ? -BigInteger.Abs(value) : BigInteger.Abs(value);
        static BigInteger INumber<BigInteger>.Max(BigInteger x, BigInteger y) => x >= y ? x : y;
        static BigInteger INumber<BigInteger>.MaxNative(BigInteger x, BigInteger y) => x >= y ? x : y;
        static BigInteger INumber<BigInteger>.MaxNumber(BigInteger x, BigInteger y) => x >= y ? x : y;
        static BigInteger INumber<BigInteger>.Min(BigInteger x, BigInteger y) => x <= y ? x : y;
        static BigInteger INumber<BigInteger>.MinNative(BigInteger x, BigInteger y) => x <= y ? x : y;
        static BigInteger INumber<BigInteger>.MinNumber(BigInteger x, BigInteger y) => x <= y ? x : y;
        static int INumber<BigInteger>.Sign(BigInteger value) => value.Sign;
    }
}
