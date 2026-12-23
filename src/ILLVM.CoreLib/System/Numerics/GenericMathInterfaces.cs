#nullable enable

using System;
using System.Globalization;

namespace System.Numerics
{
    public enum DivisionRounding
    {
        Truncate = 0,
        Floor = 1,
        Ceiling = 2,
        AwayFromZero = 3,
        Euclidean = 4
    }

    public interface IAdditionOperators<TSelf, TOther, TResult>
        where TSelf : IAdditionOperators<TSelf, TOther, TResult>?
    {
        static abstract TResult operator +(TSelf left, TOther right);

        static virtual TResult operator checked +(TSelf left, TOther right) => left + right;
    }

    public interface IAdditiveIdentity<TSelf, TResult>
        where TSelf : IAdditiveIdentity<TSelf, TResult>?
    {
        static abstract TResult AdditiveIdentity { get; }
    }

    public interface IBinaryFloatingPointIeee754<TSelf>
        : IBinaryNumber<TSelf>, IFloatingPointIeee754<TSelf>
        where TSelf : IBinaryFloatingPointIeee754<TSelf>?
    {
    }

    public interface IBinaryInteger<TSelf>
        : IBinaryNumber<TSelf>,
          IBitwiseOperators<TSelf, TSelf, TSelf>,
          IShiftOperators<TSelf, int, TSelf>
        where TSelf : IBinaryInteger<TSelf>?
    {
        int GetByteCount();

        int GetShortestBitLength();

        bool TryWriteBigEndian(Span<byte> destination, out int bytesWritten);

        bool TryWriteLittleEndian(Span<byte> destination, out int bytesWritten);

        int WriteBigEndian(Span<byte> destination);

        int WriteBigEndian(byte[] destination);

        int WriteBigEndian(byte[] destination, int startIndex);

        int WriteLittleEndian(Span<byte> destination);

        int WriteLittleEndian(byte[] destination);

        int WriteLittleEndian(byte[] destination, int startIndex);

        static abstract (TSelf Quotient, TSelf Remainder) DivRem(TSelf left, TSelf right);

        static virtual (TSelf Quotient, TSelf Remainder) DivRem(TSelf left, TSelf right, DivisionRounding rounding)
            => TSelf.DivRem(left, right);

        static virtual TSelf Divide(TSelf left, TSelf right, DivisionRounding rounding)
            => TSelf.DivRem(left, right, rounding).Quotient;

        static virtual TSelf Remainder(TSelf left, TSelf right, DivisionRounding rounding)
            => TSelf.DivRem(left, right, rounding).Remainder;

        static abstract TSelf LeadingZeroCount(TSelf value);

        static abstract TSelf Log10(TSelf value);

        static abstract TSelf PopCount(TSelf value);

        static abstract TSelf RotateLeft(TSelf value, int rotateAmount);

        static abstract TSelf RotateRight(TSelf value, int rotateAmount);

        static abstract TSelf TrailingZeroCount(TSelf value);

        static abstract TSelf ReadBigEndian(ReadOnlySpan<byte> source, bool isUnsigned);

        static virtual TSelf ReadBigEndian(byte[] source, bool isUnsigned)
            => TSelf.ReadBigEndian((ReadOnlySpan<byte>)source, isUnsigned);

        static virtual TSelf ReadBigEndian(byte[] source, int startIndex, bool isUnsigned)
            => TSelf.ReadBigEndian(source.AsSpan(startIndex), isUnsigned);

        static abstract TSelf ReadLittleEndian(ReadOnlySpan<byte> source, bool isUnsigned);

        static virtual TSelf ReadLittleEndian(byte[] source, bool isUnsigned)
            => TSelf.ReadLittleEndian((ReadOnlySpan<byte>)source, isUnsigned);

        static virtual TSelf ReadLittleEndian(byte[] source, int startIndex, bool isUnsigned)
            => TSelf.ReadLittleEndian(source.AsSpan(startIndex), isUnsigned);

        static abstract bool TryReadBigEndian(ReadOnlySpan<byte> source, bool isUnsigned, out TSelf value);

        static abstract bool TryReadLittleEndian(ReadOnlySpan<byte> source, bool isUnsigned, out TSelf value);
    }

    public interface IBinaryNumber<TSelf>
        : INumber<TSelf>, IBitwiseOperators<TSelf, TSelf, TSelf>
        where TSelf : IBinaryNumber<TSelf>?
    {
        static abstract TSelf AllBitsSet { get; }

        static abstract TSelf Log2(TSelf value);

        static abstract bool IsPow2(TSelf value);
    }

    public interface IBitwiseOperators<TSelf, TOther, TResult>
        where TSelf : IBitwiseOperators<TSelf, TOther, TResult>?
    {
        static abstract TResult operator &(TSelf left, TOther right);

        static abstract TResult operator |(TSelf left, TOther right);

        static abstract TResult operator ^(TSelf left, TOther right);

        static abstract TResult operator ~(TSelf value);
    }

    public interface IComparisonOperators<TSelf, TOther, TResult>
        : IEqualityOperators<TSelf, TOther, TResult>
        where TSelf : IComparisonOperators<TSelf, TOther, TResult>?
    {
        static abstract TResult operator >(TSelf left, TOther right);

        static abstract TResult operator >=(TSelf left, TOther right);

        static abstract TResult operator <(TSelf left, TOther right);

        static abstract TResult operator <=(TSelf left, TOther right);
    }

    public interface IDecimalFloatingPointIeee754<TSelf>
        : IFloatingPointIeee754<TSelf>
        where TSelf : IDecimalFloatingPointIeee754<TSelf>?
    {
        static abstract TSelf GetQuantum(TSelf value);

        static abstract TSelf Quantize(TSelf value, TSelf sign);

        static abstract bool HaveSameQuantum(TSelf x, TSelf y);
    }

    public interface IDecrementOperators<TSelf>
        where TSelf : IDecrementOperators<TSelf>?
    {
        static abstract TSelf operator --(TSelf value);

        static virtual TSelf operator checked --(TSelf value) => --value;
    }

    public interface IDivisionOperators<TSelf, TOther, TResult>
        where TSelf : IDivisionOperators<TSelf, TOther, TResult>?
    {
        static abstract TResult operator /(TSelf left, TOther right);

        static virtual TResult operator checked /(TSelf left, TOther right) => left / right;
    }

    public interface IEqualityOperators<TSelf, TOther, TResult>
        where TSelf : IEqualityOperators<TSelf, TOther, TResult>?
    {
        static abstract TResult operator ==(TSelf? left, TOther? right);

        static abstract TResult operator !=(TSelf? left, TOther? right);
    }

    public interface IExponentialFunctions<TSelf>
        : IFloatingPointConstants<TSelf>
        where TSelf : IExponentialFunctions<TSelf>?
    {
        static abstract TSelf Exp(TSelf x);

        static abstract TSelf Exp10(TSelf x);

        static abstract TSelf Exp10M1(TSelf x);

        static abstract TSelf Exp2(TSelf x);

        static abstract TSelf Exp2M1(TSelf x);

        static abstract TSelf ExpM1(TSelf x);
    }

    public interface IFloatingPoint<TSelf>
        : IFloatingPointConstants<TSelf>, INumber<TSelf>, ISignedNumber<TSelf>
        where TSelf : IFloatingPoint<TSelf>?
    {
        int GetExponentByteCount();

        int GetExponentShortestBitLength();

        int GetSignificandBitLength();

        int GetSignificandByteCount();

        bool TryWriteExponentBigEndian(Span<byte> destination, out int bytesWritten);

        bool TryWriteExponentLittleEndian(Span<byte> destination, out int bytesWritten);

        bool TryWriteSignificandBigEndian(Span<byte> destination, out int bytesWritten);

        bool TryWriteSignificandLittleEndian(Span<byte> destination, out int bytesWritten);

        int WriteExponentBigEndian(Span<byte> destination);

        int WriteExponentBigEndian(byte[] destination);

        int WriteExponentBigEndian(byte[] destination, int startIndex);

        int WriteExponentLittleEndian(Span<byte> destination);

        int WriteExponentLittleEndian(byte[] destination);

        int WriteExponentLittleEndian(byte[] destination, int startIndex);

        int WriteSignificandBigEndian(Span<byte> destination);

        int WriteSignificandBigEndian(byte[] destination);

        int WriteSignificandBigEndian(byte[] destination, int startIndex);

        int WriteSignificandLittleEndian(Span<byte> destination);

        int WriteSignificandLittleEndian(byte[] destination);

        int WriteSignificandLittleEndian(byte[] destination, int startIndex);

        static abstract TInteger ConvertToInteger<TInteger>(TSelf value)
            where TInteger : IBinaryInteger<TInteger>;

        static abstract TInteger ConvertToIntegerNative<TInteger>(TSelf value)
            where TInteger : IBinaryInteger<TInteger>;

        static abstract TSelf Ceiling(TSelf x);

        static abstract TSelf Floor(TSelf x);

        static abstract TSelf Round(TSelf x);

        static abstract TSelf Round(TSelf x, MidpointRounding mode);

        static abstract TSelf Round(TSelf x, int digits);

        static abstract TSelf Round(TSelf x, int digits, MidpointRounding mode);

        static abstract TSelf Truncate(TSelf x);
    }

    public interface IFloatingPointConstants<TSelf>
        : INumberBase<TSelf>
        where TSelf : IFloatingPointConstants<TSelf>?
    {
        static abstract TSelf E { get; }

        static abstract TSelf Pi { get; }

        static abstract TSelf Tau { get; }
    }

    public interface IFloatingPointIeee754<TSelf>
        : IExponentialFunctions<TSelf>,
          IFloatingPoint<TSelf>,
          IHyperbolicFunctions<TSelf>,
          ILogarithmicFunctions<TSelf>,
          IPowerFunctions<TSelf>,
          IRootFunctions<TSelf>,
          ITrigonometricFunctions<TSelf>
        where TSelf : IFloatingPointIeee754<TSelf>?
    {
        static abstract TSelf Epsilon { get; }

        static abstract TSelf NaN { get; }

        static abstract TSelf NegativeInfinity { get; }

        static abstract TSelf NegativeZero { get; }

        static abstract TSelf PositiveInfinity { get; }

        static abstract TSelf Atan2(TSelf y, TSelf x);

        static abstract TSelf Atan2Pi(TSelf y, TSelf x);

        static abstract TSelf BitDecrement(TSelf x);

        static abstract TSelf BitIncrement(TSelf x);

        static abstract TSelf FusedMultiplyAdd(TSelf left, TSelf right, TSelf addend);

        static abstract TSelf Ieee754Remainder(TSelf left, TSelf right);

        static abstract TSelf Lerp(TSelf value1, TSelf value2, TSelf amount);

        static abstract TSelf ReciprocalEstimate(TSelf x);

        static abstract TSelf ReciprocalSqrtEstimate(TSelf x);

        static abstract TSelf ScaleB(TSelf x, int n);

        static abstract int ILogB(TSelf x);
    }

    public interface IHyperbolicFunctions<TSelf>
        : IFloatingPointConstants<TSelf>
        where TSelf : IHyperbolicFunctions<TSelf>?
    {
        static abstract TSelf Acosh(TSelf x);

        static abstract TSelf Asinh(TSelf x);

        static abstract TSelf Atanh(TSelf x);

        static abstract TSelf Cosh(TSelf x);

        static abstract TSelf Sinh(TSelf x);

        static abstract TSelf Tanh(TSelf x);
    }

    public interface IIncrementOperators<TSelf>
        where TSelf : IIncrementOperators<TSelf>?
    {
        static abstract TSelf operator ++(TSelf value);

        static virtual TSelf operator checked ++(TSelf value) => ++value;
    }

    public interface ILogarithmicFunctions<TSelf>
        : IFloatingPointConstants<TSelf>
        where TSelf : ILogarithmicFunctions<TSelf>?
    {
        static abstract TSelf Log(TSelf x);

        static abstract TSelf Log(TSelf x, TSelf newBase);

        static abstract TSelf Log10(TSelf x);

        static abstract TSelf Log10P1(TSelf x);

        static abstract TSelf Log2(TSelf x);

        static abstract TSelf Log2P1(TSelf x);

        static abstract TSelf LogP1(TSelf x);
    }

    public interface IMinMaxValue<TSelf>
        where TSelf : IMinMaxValue<TSelf>?
    {
        static abstract TSelf MaxValue { get; }

        static abstract TSelf MinValue { get; }
    }

    public interface IModulusOperators<TSelf, TOther, TResult>
        where TSelf : IModulusOperators<TSelf, TOther, TResult>?
    {
        static abstract TResult operator %(TSelf left, TOther right);
    }

    public interface IMultiplicativeIdentity<TSelf, TResult>
        where TSelf : IMultiplicativeIdentity<TSelf, TResult>?
    {
        static abstract TResult MultiplicativeIdentity { get; }
    }

    public interface IMultiplyOperators<TSelf, TOther, TResult>
        where TSelf : IMultiplyOperators<TSelf, TOther, TResult>?
    {
        static abstract TResult operator *(TSelf left, TOther right);

        static virtual TResult operator checked *(TSelf left, TOther right) => left * right;
    }

    public interface INumber<TSelf>
        : IComparable,
          IComparable<TSelf>,
          IComparisonOperators<TSelf, TSelf, bool>,
          IModulusOperators<TSelf, TSelf, TSelf>,
          INumberBase<TSelf>
        where TSelf : INumber<TSelf>?
    {
        static abstract TSelf Clamp(TSelf value, TSelf min, TSelf max);

        static abstract TSelf ClampNative(TSelf value, TSelf min, TSelf max);

        static abstract TSelf CopySign(TSelf value, TSelf sign);

        static abstract TSelf Max(TSelf x, TSelf y);

        static abstract TSelf MaxNative(TSelf x, TSelf y);

        static abstract TSelf MaxNumber(TSelf x, TSelf y);

        static abstract TSelf Min(TSelf x, TSelf y);

        static abstract TSelf MinNative(TSelf x, TSelf y);

        static abstract TSelf MinNumber(TSelf x, TSelf y);

        static abstract int Sign(TSelf value);
    }

    public interface INumberBase<TSelf>
        : IEquatable<TSelf>,
          IFormattable,
          ISpanFormattable,
          IUtf8SpanFormattable,
          IAdditionOperators<TSelf, TSelf, TSelf>,
          IAdditiveIdentity<TSelf, TSelf>,
          IDecrementOperators<TSelf>,
          IDivisionOperators<TSelf, TSelf, TSelf>,
          IEqualityOperators<TSelf, TSelf, bool>,
          IIncrementOperators<TSelf>,
          IMultiplicativeIdentity<TSelf, TSelf>,
          IMultiplyOperators<TSelf, TSelf, TSelf>,
          ISubtractionOperators<TSelf, TSelf, TSelf>,
          IUnaryNegationOperators<TSelf, TSelf>,
          IUnaryPlusOperators<TSelf, TSelf>
        where TSelf : INumberBase<TSelf>?
    {
        static abstract TSelf One { get; }

        static abstract TSelf Zero { get; }

        static abstract int Radix { get; }

        static abstract TSelf Abs(TSelf value);

        static abstract TSelf CreateChecked<TOther>(TOther value)
            where TOther : INumberBase<TOther>;

        static abstract TSelf CreateSaturating<TOther>(TOther value)
            where TOther : INumberBase<TOther>;

        static abstract TSelf CreateTruncating<TOther>(TOther value)
            where TOther : INumberBase<TOther>;

        static abstract TSelf MaxMagnitude(TSelf x, TSelf y);

        static abstract TSelf MaxMagnitudeNumber(TSelf x, TSelf y);

        static abstract TSelf MinMagnitude(TSelf x, TSelf y);

        static abstract TSelf MinMagnitudeNumber(TSelf x, TSelf y);

        static abstract TSelf MultiplyAddEstimate(TSelf left, TSelf right, TSelf addend);

        static abstract TSelf Parse(ReadOnlySpan<char> s, IFormatProvider? provider);

        static abstract TSelf Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider);

        static abstract TSelf Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider);

        static abstract TSelf Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider);

        static abstract TSelf Parse(string s, IFormatProvider? provider);

        static abstract TSelf Parse(string s, NumberStyles style, IFormatProvider? provider);

        static abstract bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out TSelf result);

        static abstract bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out TSelf result);

        static abstract bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out TSelf result);

        static abstract bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out TSelf result);

        static abstract bool TryParse(string? s, IFormatProvider? provider, out TSelf result);

        static abstract bool TryParse(string? s, NumberStyles style, IFormatProvider? provider, out TSelf result);

        static abstract bool TryParsePartial(ReadOnlySpan<char> s, IFormatProvider? provider, out TSelf result, out int charsConsumed);

        static abstract bool TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out TSelf result, out int charsConsumed);

        static abstract bool TryParsePartial(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out TSelf result, out int bytesConsumed);

        static abstract bool TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out TSelf result, out int bytesConsumed);

        static abstract bool TryParsePartial(string? s, IFormatProvider? provider, out TSelf result, out int charsConsumed);

        static abstract bool TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out TSelf result, out int charsConsumed);

        static abstract bool IsCanonical(TSelf value);

        static abstract bool IsComplexNumber(TSelf value);

        static abstract bool IsEvenInteger(TSelf value);

        static abstract bool IsFinite(TSelf value);

        static abstract bool IsImaginaryNumber(TSelf value);

        static abstract bool IsInfinity(TSelf value);

        static abstract bool IsInteger(TSelf value);

        static abstract bool IsNaN(TSelf value);

        static abstract bool IsNegative(TSelf value);

        static abstract bool IsNegativeInfinity(TSelf value);

        static abstract bool IsNormal(TSelf value);

        static abstract bool IsOddInteger(TSelf value);

        static abstract bool IsPositive(TSelf value);

        static abstract bool IsPositiveInfinity(TSelf value);

        static abstract bool IsRealNumber(TSelf value);

        static abstract bool IsSubnormal(TSelf value);

        static abstract bool IsZero(TSelf value);
    }

    public interface IPowerFunctions<TSelf>
        : INumberBase<TSelf>
        where TSelf : IPowerFunctions<TSelf>?
    {
        static abstract TSelf Pow(TSelf x, TSelf y);
    }

    public interface IRootFunctions<TSelf>
        : INumberBase<TSelf>
        where TSelf : IRootFunctions<TSelf>?
    {
        static abstract TSelf Cbrt(TSelf x);

        static abstract TSelf Hypot(TSelf x, TSelf y);

        static abstract TSelf RootN(TSelf x, int n);

        static abstract TSelf Sqrt(TSelf x);
    }

    public interface IShiftOperators<TSelf, TOther, TResult>
        where TSelf : IShiftOperators<TSelf, TOther, TResult>?
    {
        static abstract TResult operator <<(TSelf value, TOther shiftAmount);

        static abstract TResult operator >>(TSelf value, TOther shiftAmount);

        static abstract TResult operator >>>(TSelf value, TOther shiftAmount);
    }

    public interface ISignedNumber<TSelf>
        : INumberBase<TSelf>
        where TSelf : ISignedNumber<TSelf>?
    {
        static abstract TSelf NegativeOne { get; }
    }

    public interface ISubtractionOperators<TSelf, TOther, TResult>
        where TSelf : ISubtractionOperators<TSelf, TOther, TResult>?
    {
        static abstract TResult operator -(TSelf left, TOther right);

        static virtual TResult operator checked -(TSelf left, TOther right) => left - right;
    }

    public interface ITrigonometricFunctions<TSelf>
        : IFloatingPointConstants<TSelf>
        where TSelf : ITrigonometricFunctions<TSelf>?
    {
        static abstract (TSelf Sin, TSelf Cos) SinCos(TSelf x);

        static abstract (TSelf SinPi, TSelf CosPi) SinCosPi(TSelf x);

        static abstract TSelf Acos(TSelf x);

        static abstract TSelf AcosPi(TSelf x);

        static abstract TSelf Asin(TSelf x);

        static abstract TSelf AsinPi(TSelf x);

        static abstract TSelf Atan(TSelf x);

        static abstract TSelf AtanPi(TSelf x);

        static abstract TSelf Cos(TSelf x);

        static abstract TSelf CosPi(TSelf x);

        static abstract TSelf DegreesToRadians(TSelf degrees);

        static abstract TSelf RadiansToDegrees(TSelf radians);

        static abstract TSelf Sin(TSelf x);

        static abstract TSelf SinPi(TSelf x);

        static abstract TSelf Tan(TSelf x);

        static abstract TSelf TanPi(TSelf x);
    }

    public interface IUnaryNegationOperators<TSelf, TResult>
        where TSelf : IUnaryNegationOperators<TSelf, TResult>?
    {
        static abstract TResult operator -(TSelf value);

        static virtual TResult operator checked -(TSelf value) => -value;
    }

    public interface IUnaryPlusOperators<TSelf, TResult>
        where TSelf : IUnaryPlusOperators<TSelf, TResult>?
    {
        static abstract TResult operator +(TSelf value);
    }

    public interface IUnsignedNumber<TSelf>
        : INumberBase<TSelf>
        where TSelf : IUnsignedNumber<TSelf>?
    {
    }
}
