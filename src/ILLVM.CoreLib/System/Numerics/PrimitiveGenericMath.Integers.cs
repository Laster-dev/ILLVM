// Generic math implementations for all primitive integer types.
#nullable enable

using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;

namespace System.Numerics
{
    internal static class GenericMathConvert
    {
        public static double ToDouble<TOther>(TOther value)
        {
            if (typeof(TOther) == typeof(byte)) return Unsafe.As<TOther, byte>(ref value);
            if (typeof(TOther) == typeof(sbyte)) return Unsafe.As<TOther, sbyte>(ref value);
            if (typeof(TOther) == typeof(short)) return Unsafe.As<TOther, short>(ref value);
            if (typeof(TOther) == typeof(ushort)) return Unsafe.As<TOther, ushort>(ref value);
            if (typeof(TOther) == typeof(char)) return Unsafe.As<TOther, char>(ref value);
            if (typeof(TOther) == typeof(int)) return Unsafe.As<TOther, int>(ref value);
            if (typeof(TOther) == typeof(uint)) return Unsafe.As<TOther, uint>(ref value);
            if (typeof(TOther) == typeof(long)) return Unsafe.As<TOther, long>(ref value);
            if (typeof(TOther) == typeof(ulong)) return Unsafe.As<TOther, ulong>(ref value);
            if (typeof(TOther) == typeof(nint)) return Unsafe.As<TOther, nint>(ref value);
            if (typeof(TOther) == typeof(nuint)) return Unsafe.As<TOther, nuint>(ref value);
            if (typeof(TOther) == typeof(float)) return Unsafe.As<TOther, float>(ref value);
            if (typeof(TOther) == typeof(double)) return Unsafe.As<TOther, double>(ref value);
            if (typeof(TOther) == typeof(Half)) return (double)Unsafe.As<TOther, Half>(ref value);
            if (typeof(TOther) == typeof(decimal)) return (double)Unsafe.As<TOther, decimal>(ref value);
            if (typeof(TOther) == typeof(Int128)) return (double)Unsafe.As<TOther, Int128>(ref value);
            if (typeof(TOther) == typeof(UInt128)) return (double)Unsafe.As<TOther, UInt128>(ref value);
            if (typeof(TOther) == typeof(BigInteger)) return double.Parse(Unsafe.As<TOther, BigInteger>(ref value).ToString());
            throw new NotSupportedException();
        }

        public static long ToInt64Checked<TOther>(TOther value)
        {
            if (typeof(TOther) == typeof(byte)) return Unsafe.As<TOther, byte>(ref value);
            if (typeof(TOther) == typeof(sbyte)) return Unsafe.As<TOther, sbyte>(ref value);
            if (typeof(TOther) == typeof(short)) return Unsafe.As<TOther, short>(ref value);
            if (typeof(TOther) == typeof(ushort)) return Unsafe.As<TOther, ushort>(ref value);
            if (typeof(TOther) == typeof(char)) return Unsafe.As<TOther, char>(ref value);
            if (typeof(TOther) == typeof(int)) return Unsafe.As<TOther, int>(ref value);
            if (typeof(TOther) == typeof(uint)) return Unsafe.As<TOther, uint>(ref value);
            if (typeof(TOther) == typeof(long)) return Unsafe.As<TOther, long>(ref value);
            if (typeof(TOther) == typeof(ulong)) return checked((long)Unsafe.As<TOther, ulong>(ref value));
            if (typeof(TOther) == typeof(nint)) return Unsafe.As<TOther, nint>(ref value);
            if (typeof(TOther) == typeof(nuint)) return checked((long)Unsafe.As<TOther, nuint>(ref value));
            if (typeof(TOther) == typeof(float)) return checked((long)Unsafe.As<TOther, float>(ref value));
            if (typeof(TOther) == typeof(double)) return checked((long)Unsafe.As<TOther, double>(ref value));
            if (typeof(TOther) == typeof(Half)) return checked((long)(double)Unsafe.As<TOther, Half>(ref value));
            if (typeof(TOther) == typeof(decimal)) return checked((long)Unsafe.As<TOther, decimal>(ref value));
            if (typeof(TOther) == typeof(Int128)) return checked((long)Unsafe.As<TOther, Int128>(ref value));
            if (typeof(TOther) == typeof(UInt128)) return checked((long)Unsafe.As<TOther, UInt128>(ref value));
            if (typeof(TOther) == typeof(BigInteger)) return long.Parse(Unsafe.As<TOther, BigInteger>(ref value).ToString());
            throw new NotSupportedException();
        }

        public static ulong ToUInt64Checked<TOther>(TOther value)
        {
            if (typeof(TOther) == typeof(byte)) return Unsafe.As<TOther, byte>(ref value);
            if (typeof(TOther) == typeof(sbyte)) return checked((ulong)Unsafe.As<TOther, sbyte>(ref value));
            if (typeof(TOther) == typeof(short)) return checked((ulong)Unsafe.As<TOther, short>(ref value));
            if (typeof(TOther) == typeof(ushort)) return Unsafe.As<TOther, ushort>(ref value);
            if (typeof(TOther) == typeof(char)) return Unsafe.As<TOther, char>(ref value);
            if (typeof(TOther) == typeof(int)) return checked((ulong)Unsafe.As<TOther, int>(ref value));
            if (typeof(TOther) == typeof(uint)) return Unsafe.As<TOther, uint>(ref value);
            if (typeof(TOther) == typeof(long)) return checked((ulong)Unsafe.As<TOther, long>(ref value));
            if (typeof(TOther) == typeof(ulong)) return Unsafe.As<TOther, ulong>(ref value);
            if (typeof(TOther) == typeof(nint)) return checked((ulong)Unsafe.As<TOther, nint>(ref value));
            if (typeof(TOther) == typeof(nuint)) return Unsafe.As<TOther, nuint>(ref value);
            if (typeof(TOther) == typeof(float)) return checked((ulong)Unsafe.As<TOther, float>(ref value));
            if (typeof(TOther) == typeof(double)) return checked((ulong)Unsafe.As<TOther, double>(ref value));
            if (typeof(TOther) == typeof(Half)) return checked((ulong)(double)Unsafe.As<TOther, Half>(ref value));
            if (typeof(TOther) == typeof(decimal)) return checked((ulong)Unsafe.As<TOther, decimal>(ref value));
            if (typeof(TOther) == typeof(Int128)) return checked((ulong)Unsafe.As<TOther, Int128>(ref value));
            if (typeof(TOther) == typeof(UInt128)) return checked((ulong)Unsafe.As<TOther, UInt128>(ref value));
            if (typeof(TOther) == typeof(BigInteger)) return ulong.Parse(Unsafe.As<TOther, BigInteger>(ref value).ToString());
            throw new NotSupportedException();
        }

        public static long ToInt64Truncating<TOther>(TOther value)
        {
            if (typeof(TOther) == typeof(byte)) return Unsafe.As<TOther, byte>(ref value);
            if (typeof(TOther) == typeof(sbyte)) return Unsafe.As<TOther, sbyte>(ref value);
            if (typeof(TOther) == typeof(short)) return Unsafe.As<TOther, short>(ref value);
            if (typeof(TOther) == typeof(ushort)) return Unsafe.As<TOther, ushort>(ref value);
            if (typeof(TOther) == typeof(char)) return Unsafe.As<TOther, char>(ref value);
            if (typeof(TOther) == typeof(int)) return Unsafe.As<TOther, int>(ref value);
            if (typeof(TOther) == typeof(uint)) return Unsafe.As<TOther, uint>(ref value);
            if (typeof(TOther) == typeof(long)) return Unsafe.As<TOther, long>(ref value);
            if (typeof(TOther) == typeof(ulong)) return unchecked((long)Unsafe.As<TOther, ulong>(ref value));
            if (typeof(TOther) == typeof(nint)) return Unsafe.As<TOther, nint>(ref value);
            if (typeof(TOther) == typeof(nuint)) return unchecked((long)Unsafe.As<TOther, nuint>(ref value));
            if (typeof(TOther) == typeof(float)) return unchecked((long)Unsafe.As<TOther, float>(ref value));
            if (typeof(TOther) == typeof(double)) return unchecked((long)Unsafe.As<TOther, double>(ref value));
            if (typeof(TOther) == typeof(Half)) return unchecked((long)(double)Unsafe.As<TOther, Half>(ref value));
            if (typeof(TOther) == typeof(decimal)) return unchecked((long)Unsafe.As<TOther, decimal>(ref value));
            if (typeof(TOther) == typeof(Int128)) return unchecked((long)Unsafe.As<TOther, Int128>(ref value));
            if (typeof(TOther) == typeof(UInt128)) return unchecked((long)Unsafe.As<TOther, UInt128>(ref value));
            if (typeof(TOther) == typeof(BigInteger)) return long.TryParse(Unsafe.As<TOther, BigInteger>(ref value).ToString(), out long l) ? l : 0L;
            throw new NotSupportedException();
        }

        public static ulong ToUInt64Truncating<TOther>(TOther value)
            => unchecked((ulong)ToInt64Truncating(value));

        public static bool TryFormatUtf8(string s, Span<byte> destination, out int bytesWritten)
        {
            byte[] utf8 = Encoding.UTF8.GetBytes(s);
            if (utf8.Length > destination.Length) { bytesWritten = 0; return false; }
            utf8.AsSpan().CopyTo(destination);
            bytesWritten = utf8.Length;
            return true;
        }

        public static bool TryFormatChars(string s, Span<char> destination, out int charsWritten)
        {
            if (s.Length > destination.Length) { charsWritten = 0; return false; }
            s.AsSpan().CopyTo(destination);
            charsWritten = s.Length;
            return true;
        }

        public static int Log10UInt64(ulong v)
        {
            int r = 0;
            while (v >= 10UL) { v /= 10UL; r++; }
            return r;
        }
    }
}

namespace System
{
    public partial struct Byte : IBinaryInteger<byte>, IMinMaxValue<byte>, IUnsignedNumber<byte>
    {
        private static byte ParseHelper(string s) => byte.Parse(s);
        private static bool TryParseHelper(string? s, out byte result) { return byte.TryParse(s, out result); }
        private static bool TryReadLE(ReadOnlySpan<byte> source, bool isUnsigned, out byte value)
        {
            if (source.Length == 0) { value = (byte)0; return true; }
            ulong acc = 0;
            int n = source.Length < 1 ? source.Length : 1;
            for (int i = 0; i < n; i++) acc |= (ulong)source[i] << (i * 8);
            if (!isUnsigned && n < 1 && (source[n - 1] & 0x80) != 0)
                for (int i = n; i < 1; i++) acc |= 0xFFUL << (i * 8);
            value = unchecked((byte)acc);
            return true;
        }
        private static bool TryReadBE(ReadOnlySpan<byte> source, bool isUnsigned, out byte value)
        {
            if (source.Length == 0) { value = (byte)0; return true; }
            ulong acc = 0;
            int n = source.Length < 1 ? source.Length : 1;
            int start = source.Length - n;
            for (int i = 0; i < n; i++) acc = (acc << 8) | source[start + i];
            if (!isUnsigned && n < 1 && (source[0] & 0x80) != 0)
                for (int i = n; i < 1; i++) acc |= 0xFFUL << (i * 8);
            value = unchecked((byte)acc);
            return true;
        }

        static byte IAdditiveIdentity<byte, byte>.AdditiveIdentity => (byte)0;
        static byte IMultiplicativeIdentity<byte, byte>.MultiplicativeIdentity => (byte)1;
        static byte INumberBase<byte>.One => (byte)1;
        static byte INumberBase<byte>.Zero => (byte)0;
        static int INumberBase<byte>.Radix => 2;
        static byte IBinaryNumber<byte>.AllBitsSet => (byte)0xFF;
        static byte IMinMaxValue<byte>.MaxValue => byte.MaxValue;
        static byte IMinMaxValue<byte>.MinValue => byte.MinValue;
        

        static byte IAdditionOperators<byte, byte, byte>.operator +(byte left, byte right) => unchecked((byte)(left + right));
        static byte IAdditionOperators<byte, byte, byte>.operator checked +(byte left, byte right) => checked((byte)(left + right));
        static byte ISubtractionOperators<byte, byte, byte>.operator -(byte left, byte right) => unchecked((byte)(left - right));
        static byte ISubtractionOperators<byte, byte, byte>.operator checked -(byte left, byte right) => checked((byte)(left - right));
        static byte IMultiplyOperators<byte, byte, byte>.operator *(byte left, byte right) => unchecked((byte)(left * right));
        static byte IMultiplyOperators<byte, byte, byte>.operator checked *(byte left, byte right) => checked((byte)(left * right));
        static byte IDivisionOperators<byte, byte, byte>.operator /(byte left, byte right) => unchecked((byte)(left / right));
        static byte IDivisionOperators<byte, byte, byte>.operator checked /(byte left, byte right) => checked((byte)(left / right));
        static byte IModulusOperators<byte, byte, byte>.operator %(byte left, byte right) => unchecked((byte)(left % right));
        static byte IIncrementOperators<byte>.operator ++(byte value) => unchecked((byte)(value + (byte)1));
        static byte IIncrementOperators<byte>.operator checked ++(byte value) => checked((byte)(value + (byte)1));
        static byte IDecrementOperators<byte>.operator --(byte value) => unchecked((byte)(value - (byte)1));
        static byte IDecrementOperators<byte>.operator checked --(byte value) => checked((byte)(value - (byte)1));
        static byte IUnaryPlusOperators<byte, byte>.operator +(byte value) => value;
        static byte IUnaryNegationOperators<byte, byte>.operator -(byte value) => unchecked((byte)((byte)0 - value));
        static byte IUnaryNegationOperators<byte, byte>.operator checked -(byte value) => checked((byte)((byte)0 - value));
        static byte IBitwiseOperators<byte, byte, byte>.operator &(byte left, byte right) => (byte)(left & right);
        static byte IBitwiseOperators<byte, byte, byte>.operator |(byte left, byte right) => (byte)(left | right);
        static byte IBitwiseOperators<byte, byte, byte>.operator ^(byte left, byte right) => (byte)(left ^ right);
        static byte IBitwiseOperators<byte, byte, byte>.operator ~(byte value) => unchecked((byte)(~value));
        static byte IShiftOperators<byte, int, byte>.operator <<(byte value, int shiftAmount) => unchecked((byte)(value << (shiftAmount & (8 - 1))));
        static byte IShiftOperators<byte, int, byte>.operator >>(byte value, int shiftAmount) => unchecked((byte)(value >> (shiftAmount & (8 - 1))));
        static byte IShiftOperators<byte, int, byte>.operator >>>(byte value, int shiftAmount) => unchecked((byte)(((ulong)(byte)value) >> (shiftAmount & (8 - 1))));
        static bool IEqualityOperators<byte, byte, bool>.operator ==(byte left, byte right) => left == right;
        static bool IEqualityOperators<byte, byte, bool>.operator !=(byte left, byte right) => left != right;
        static bool IComparisonOperators<byte, byte, bool>.operator <(byte left, byte right) => left < right;
        static bool IComparisonOperators<byte, byte, bool>.operator <=(byte left, byte right) => left <= right;
        static bool IComparisonOperators<byte, byte, bool>.operator >(byte left, byte right) => left > right;
        static bool IComparisonOperators<byte, byte, bool>.operator >=(byte left, byte right) => left >= right;

        int IComparable.CompareTo(object? obj) { if (obj is null) return 1; if (obj is byte other) return CompareTo(other); throw new ArgumentException(); }
        
        string IFormattable.ToString(string? format, IFormatProvider? formatProvider) => ToString(format, formatProvider);
        bool ISpanFormattable.TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatChars(format.Length > 0 ? ToString(new string(format), provider) : ToString(), destination, out charsWritten);
        bool IUtf8SpanFormattable.TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatUtf8(format.Length > 0 ? ToString(new string(format), provider) : ToString(), utf8Destination, out bytesWritten);

        static byte INumberBase<byte>.Abs(byte value) => value;
        static byte INumberBase<byte>.CreateChecked<TOther>(TOther value) => checked((byte)GenericMathConvert.ToUInt64Checked(value));
        static byte INumberBase<byte>.CreateSaturating<TOther>(TOther value) { double d = GenericMathConvert.ToDouble(value); if (double.IsNaN(d) || d <= 0.0) return (byte)0; if (d >= (double)byte.MaxValue) return byte.MaxValue; return (byte)d; }
        static byte INumberBase<byte>.CreateTruncating<TOther>(TOther value) => unchecked((byte)GenericMathConvert.ToUInt64Truncating(value));
        static byte INumberBase<byte>.MaxMagnitude(byte x, byte y) => (ulong)x >= (ulong)y ? x : y;
        static byte INumberBase<byte>.MaxMagnitudeNumber(byte x, byte y) => (ulong)x >= (ulong)y ? x : y;
        static byte INumberBase<byte>.MinMagnitude(byte x, byte y) => (ulong)x <= (ulong)y ? x : y;
        static byte INumberBase<byte>.MinMagnitudeNumber(byte x, byte y) => (ulong)x <= (ulong)y ? x : y;
        static byte INumberBase<byte>.MultiplyAddEstimate(byte left, byte right, byte addend) => unchecked((byte)(left * right + addend));
        static bool INumberBase<byte>.IsCanonical(byte value) => true;
        static bool INumberBase<byte>.IsComplexNumber(byte value) => false;
        static bool INumberBase<byte>.IsEvenInteger(byte value) => (value & (byte)1) == (byte)0;
        static bool INumberBase<byte>.IsFinite(byte value) => true;
        static bool INumberBase<byte>.IsImaginaryNumber(byte value) => false;
        static bool INumberBase<byte>.IsInfinity(byte value) => false;
        static bool INumberBase<byte>.IsInteger(byte value) => true;
        static bool INumberBase<byte>.IsNaN(byte value) => false;
        static bool INumberBase<byte>.IsNegative(byte value) => false;
        static bool INumberBase<byte>.IsNegativeInfinity(byte value) => false;
        static bool INumberBase<byte>.IsNormal(byte value) => value != (byte)0;
        static bool INumberBase<byte>.IsOddInteger(byte value) => (value & (byte)1) != (byte)0;
        static bool INumberBase<byte>.IsPositive(byte value) => true;
        static bool INumberBase<byte>.IsPositiveInfinity(byte value) => false;
        static bool INumberBase<byte>.IsRealNumber(byte value) => true;
        static bool INumberBase<byte>.IsSubnormal(byte value) => false;
        static bool INumberBase<byte>.IsZero(byte value) => value == (byte)0;

        static byte INumberBase<byte>.Parse(string s, IFormatProvider? provider) => ParseHelper(s);
        static byte INumberBase<byte>.Parse(string s, NumberStyles style, IFormatProvider? provider) => ParseHelper(s);
        static byte INumberBase<byte>.Parse(ReadOnlySpan<char> s, IFormatProvider? provider) => ParseHelper(new string(s));
        static byte INumberBase<byte>.Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider) => ParseHelper(new string(s));
        static byte INumberBase<byte>.Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider) => ParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static byte INumberBase<byte>.Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider) => ParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static bool INumberBase<byte>.TryParse(string? s, IFormatProvider? provider, out byte result) => TryParseHelper(s, out result);
        static bool INumberBase<byte>.TryParse(string? s, NumberStyles style, IFormatProvider? provider, out byte result) => TryParseHelper(s, out result);
        static bool INumberBase<byte>.TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out byte result) => TryParseHelper(new string(s), out result);
        static bool INumberBase<byte>.TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out byte result) => TryParseHelper(new string(s), out result);
        static bool INumberBase<byte>.TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out byte result) => TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<byte>.TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out byte result) => TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<byte>.TryParsePartial(string? s, IFormatProvider? provider, out byte result, out int charsConsumed) { if (TryParseHelper(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<byte>.TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out byte result, out int charsConsumed) { if (TryParseHelper(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<byte>.TryParsePartial(ReadOnlySpan<char> s, IFormatProvider? provider, out byte result, out int charsConsumed) { if (TryParseHelper(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<byte>.TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out byte result, out int charsConsumed) { if (TryParseHelper(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<byte>.TryParsePartial(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out byte result, out int bytesConsumed) { if (TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }
        static bool INumberBase<byte>.TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out byte result, out int bytesConsumed) { if (TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }

        static byte INumber<byte>.Clamp(byte value, byte min, byte max) => value < min ? min : (value > max ? max : value);
        static byte INumber<byte>.ClampNative(byte value, byte min, byte max) => value < min ? min : (value > max ? max : value);
        static byte INumber<byte>.CopySign(byte value, byte sign) => value;
        static byte INumber<byte>.Max(byte x, byte y) => x >= y ? x : y;
        static byte INumber<byte>.MaxNative(byte x, byte y) => x >= y ? x : y;
        static byte INumber<byte>.MaxNumber(byte x, byte y) => x >= y ? x : y;
        static byte INumber<byte>.Min(byte x, byte y) => x <= y ? x : y;
        static byte INumber<byte>.MinNative(byte x, byte y) => x <= y ? x : y;
        static byte INumber<byte>.MinNumber(byte x, byte y) => x <= y ? x : y;
        static int INumber<byte>.Sign(byte value) => value == (byte)0 ? 0 : 1;

        static byte IBinaryNumber<byte>.Log2(byte value) => (byte)BitOperations.Log2((uint)(byte)value);
        static bool IBinaryNumber<byte>.IsPow2(byte value) => value != (byte)0 && (((ulong)(byte)value & ((ulong)(byte)value - 1UL)) == 0UL);

        int IBinaryInteger<byte>.GetByteCount() => 1;
        int IBinaryInteger<byte>.GetShortestBitLength() => 8 - (BitOperations.LeadingZeroCount((uint)(byte)this) - (32 - 8));
        bool IBinaryInteger<byte>.TryWriteLittleEndian(Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < 1) { bytesWritten = 0; return false; }
            ulong v = (ulong)(byte)this;
            for (int i = 0; i < 1; i++) destination[i] = (byte)(v >> (i * 8));
            bytesWritten = 1;
            return true;
        }
        bool IBinaryInteger<byte>.TryWriteBigEndian(Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < 1) { bytesWritten = 0; return false; }
            ulong v = (ulong)(byte)this;
            for (int i = 0; i < 1; i++) destination[1 - 1 - i] = (byte)(v >> (i * 8));
            bytesWritten = 1;
            return true;
        }
        int IBinaryInteger<byte>.WriteLittleEndian(Span<byte> destination) { if (!((IBinaryInteger<byte>)this).TryWriteLittleEndian(destination, out int n)) throw new ArgumentException(); return n; }
        int IBinaryInteger<byte>.WriteLittleEndian(byte[] destination) => ((IBinaryInteger<byte>)this).WriteLittleEndian(destination.AsSpan());
        int IBinaryInteger<byte>.WriteLittleEndian(byte[] destination, int startIndex) => ((IBinaryInteger<byte>)this).WriteLittleEndian(destination.AsSpan(startIndex));
        int IBinaryInteger<byte>.WriteBigEndian(Span<byte> destination) { if (!((IBinaryInteger<byte>)this).TryWriteBigEndian(destination, out int n)) throw new ArgumentException(); return n; }
        int IBinaryInteger<byte>.WriteBigEndian(byte[] destination) => ((IBinaryInteger<byte>)this).WriteBigEndian(destination.AsSpan());
        int IBinaryInteger<byte>.WriteBigEndian(byte[] destination, int startIndex) => ((IBinaryInteger<byte>)this).WriteBigEndian(destination.AsSpan(startIndex));
        static (byte Quotient, byte Remainder) IBinaryInteger<byte>.DivRem(byte left, byte right) => (unchecked((byte)(left / right)), unchecked((byte)(left % right)));
        static byte IBinaryInteger<byte>.LeadingZeroCount(byte value) => (byte)(BitOperations.LeadingZeroCount((uint)(byte)value) - (32 - 8));
        static byte IBinaryInteger<byte>.TrailingZeroCount(byte value) => (byte)(value == (byte)0 ? 8 : BitOperations.TrailingZeroCount((uint)(byte)value));
        static byte IBinaryInteger<byte>.PopCount(byte value) => (byte)(BitOperations.PopCount((uint)(byte)value));
        static byte IBinaryInteger<byte>.Log10(byte value) => (byte)GenericMathConvert.Log10UInt64((ulong)(byte)value);
        static byte IBinaryInteger<byte>.RotateLeft(byte value, int rotateAmount) => (byte)unchecked(((((ulong)(byte)value) << (rotateAmount & (8 - 1))) | (((ulong)(byte)value) >> ((8 - (rotateAmount & (8 - 1))) & (8 - 1)))));
        static byte IBinaryInteger<byte>.RotateRight(byte value, int rotateAmount) => (byte)unchecked(((((ulong)(byte)value) >> (rotateAmount & (8 - 1))) | (((ulong)(byte)value) << ((8 - (rotateAmount & (8 - 1))) & (8 - 1)))));
        static bool IBinaryInteger<byte>.TryReadLittleEndian(ReadOnlySpan<byte> source, bool isUnsigned, out byte value) => TryReadLE(source, isUnsigned, out value);
        static bool IBinaryInteger<byte>.TryReadBigEndian(ReadOnlySpan<byte> source, bool isUnsigned, out byte value) => TryReadBE(source, isUnsigned, out value);
        static byte IBinaryInteger<byte>.ReadLittleEndian(ReadOnlySpan<byte> source, bool isUnsigned) { TryReadLE(source, isUnsigned, out var v); return v; }
        static byte IBinaryInteger<byte>.ReadBigEndian(ReadOnlySpan<byte> source, bool isUnsigned) { TryReadBE(source, isUnsigned, out var v); return v; }
    }
    public partial struct SByte : IBinaryInteger<sbyte>, IMinMaxValue<sbyte>, ISignedNumber<sbyte>
    {
        private static sbyte ParseHelper(string s) => sbyte.Parse(s);
        private static bool TryParseHelper(string? s, out sbyte result) { return sbyte.TryParse(s, out result); }
        private static bool TryReadLE(ReadOnlySpan<byte> source, bool isUnsigned, out sbyte value)
        {
            if (source.Length == 0) { value = (sbyte)0; return true; }
            ulong acc = 0;
            int n = source.Length < 1 ? source.Length : 1;
            for (int i = 0; i < n; i++) acc |= (ulong)source[i] << (i * 8);
            if (!isUnsigned && n < 1 && (source[n - 1] & 0x80) != 0)
                for (int i = n; i < 1; i++) acc |= 0xFFUL << (i * 8);
            value = unchecked((sbyte)acc);
            return true;
        }
        private static bool TryReadBE(ReadOnlySpan<byte> source, bool isUnsigned, out sbyte value)
        {
            if (source.Length == 0) { value = (sbyte)0; return true; }
            ulong acc = 0;
            int n = source.Length < 1 ? source.Length : 1;
            int start = source.Length - n;
            for (int i = 0; i < n; i++) acc = (acc << 8) | source[start + i];
            if (!isUnsigned && n < 1 && (source[0] & 0x80) != 0)
                for (int i = n; i < 1; i++) acc |= 0xFFUL << (i * 8);
            value = unchecked((sbyte)acc);
            return true;
        }

        static sbyte IAdditiveIdentity<sbyte, sbyte>.AdditiveIdentity => (sbyte)0;
        static sbyte IMultiplicativeIdentity<sbyte, sbyte>.MultiplicativeIdentity => (sbyte)1;
        static sbyte INumberBase<sbyte>.One => (sbyte)1;
        static sbyte INumberBase<sbyte>.Zero => (sbyte)0;
        static int INumberBase<sbyte>.Radix => 2;
        static sbyte IBinaryNumber<sbyte>.AllBitsSet => (sbyte)-1;
        static sbyte IMinMaxValue<sbyte>.MaxValue => sbyte.MaxValue;
        static sbyte IMinMaxValue<sbyte>.MinValue => sbyte.MinValue;
        static sbyte ISignedNumber<sbyte>.NegativeOne => (sbyte)(-1);

        static sbyte IAdditionOperators<sbyte, sbyte, sbyte>.operator +(sbyte left, sbyte right) => unchecked((sbyte)(left + right));
        static sbyte IAdditionOperators<sbyte, sbyte, sbyte>.operator checked +(sbyte left, sbyte right) => checked((sbyte)(left + right));
        static sbyte ISubtractionOperators<sbyte, sbyte, sbyte>.operator -(sbyte left, sbyte right) => unchecked((sbyte)(left - right));
        static sbyte ISubtractionOperators<sbyte, sbyte, sbyte>.operator checked -(sbyte left, sbyte right) => checked((sbyte)(left - right));
        static sbyte IMultiplyOperators<sbyte, sbyte, sbyte>.operator *(sbyte left, sbyte right) => unchecked((sbyte)(left * right));
        static sbyte IMultiplyOperators<sbyte, sbyte, sbyte>.operator checked *(sbyte left, sbyte right) => checked((sbyte)(left * right));
        static sbyte IDivisionOperators<sbyte, sbyte, sbyte>.operator /(sbyte left, sbyte right) => unchecked((sbyte)(left / right));
        static sbyte IDivisionOperators<sbyte, sbyte, sbyte>.operator checked /(sbyte left, sbyte right) => checked((sbyte)(left / right));
        static sbyte IModulusOperators<sbyte, sbyte, sbyte>.operator %(sbyte left, sbyte right) => unchecked((sbyte)(left % right));
        static sbyte IIncrementOperators<sbyte>.operator ++(sbyte value) => unchecked((sbyte)(value + (sbyte)1));
        static sbyte IIncrementOperators<sbyte>.operator checked ++(sbyte value) => checked((sbyte)(value + (sbyte)1));
        static sbyte IDecrementOperators<sbyte>.operator --(sbyte value) => unchecked((sbyte)(value - (sbyte)1));
        static sbyte IDecrementOperators<sbyte>.operator checked --(sbyte value) => checked((sbyte)(value - (sbyte)1));
        static sbyte IUnaryPlusOperators<sbyte, sbyte>.operator +(sbyte value) => value;
        static sbyte IUnaryNegationOperators<sbyte, sbyte>.operator -(sbyte value) => unchecked((sbyte)((sbyte)0 - value));
        static sbyte IUnaryNegationOperators<sbyte, sbyte>.operator checked -(sbyte value) => checked((sbyte)((sbyte)0 - value));
        static sbyte IBitwiseOperators<sbyte, sbyte, sbyte>.operator &(sbyte left, sbyte right) => (sbyte)(left & right);
        static sbyte IBitwiseOperators<sbyte, sbyte, sbyte>.operator |(sbyte left, sbyte right) => (sbyte)(left | right);
        static sbyte IBitwiseOperators<sbyte, sbyte, sbyte>.operator ^(sbyte left, sbyte right) => (sbyte)(left ^ right);
        static sbyte IBitwiseOperators<sbyte, sbyte, sbyte>.operator ~(sbyte value) => unchecked((sbyte)(~value));
        static sbyte IShiftOperators<sbyte, int, sbyte>.operator <<(sbyte value, int shiftAmount) => unchecked((sbyte)(value << (shiftAmount & (8 - 1))));
        static sbyte IShiftOperators<sbyte, int, sbyte>.operator >>(sbyte value, int shiftAmount) => unchecked((sbyte)(value >> (shiftAmount & (8 - 1))));
        static sbyte IShiftOperators<sbyte, int, sbyte>.operator >>>(sbyte value, int shiftAmount) => unchecked((sbyte)(((ulong)(byte)value) >> (shiftAmount & (8 - 1))));
        static bool IEqualityOperators<sbyte, sbyte, bool>.operator ==(sbyte left, sbyte right) => left == right;
        static bool IEqualityOperators<sbyte, sbyte, bool>.operator !=(sbyte left, sbyte right) => left != right;
        static bool IComparisonOperators<sbyte, sbyte, bool>.operator <(sbyte left, sbyte right) => left < right;
        static bool IComparisonOperators<sbyte, sbyte, bool>.operator <=(sbyte left, sbyte right) => left <= right;
        static bool IComparisonOperators<sbyte, sbyte, bool>.operator >(sbyte left, sbyte right) => left > right;
        static bool IComparisonOperators<sbyte, sbyte, bool>.operator >=(sbyte left, sbyte right) => left >= right;

        int IComparable.CompareTo(object? obj) { if (obj is null) return 1; if (obj is sbyte other) return CompareTo(other); throw new ArgumentException(); }
        
        string IFormattable.ToString(string? format, IFormatProvider? formatProvider) => ToString(format, formatProvider);
        bool ISpanFormattable.TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatChars(format.Length > 0 ? ToString(new string(format), provider) : ToString(), destination, out charsWritten);
        bool IUtf8SpanFormattable.TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatUtf8(format.Length > 0 ? ToString(new string(format), provider) : ToString(), utf8Destination, out bytesWritten);

        static sbyte INumberBase<sbyte>.Abs(sbyte value) => value < (sbyte)0 ? checked((sbyte)(-value)) : value;
        static sbyte INumberBase<sbyte>.CreateChecked<TOther>(TOther value) => checked((sbyte)GenericMathConvert.ToInt64Checked(value));
        static sbyte INumberBase<sbyte>.CreateSaturating<TOther>(TOther value) { double d = GenericMathConvert.ToDouble(value); if (double.IsNaN(d)) return (sbyte)0; if (d >= (double)sbyte.MaxValue) return sbyte.MaxValue; if (d <= (double)sbyte.MinValue) return sbyte.MinValue; return (sbyte)d; }
        static sbyte INumberBase<sbyte>.CreateTruncating<TOther>(TOther value) => unchecked((sbyte)GenericMathConvert.ToInt64Truncating(value));
        static sbyte INumberBase<sbyte>.MaxMagnitude(sbyte x, sbyte y) => (x < (sbyte)0 ? -(long)x : (long)x) >= (y < (sbyte)0 ? -(long)y : (long)y) ? x : y;
        static sbyte INumberBase<sbyte>.MaxMagnitudeNumber(sbyte x, sbyte y) => (x < (sbyte)0 ? -(long)x : (long)x) >= (y < (sbyte)0 ? -(long)y : (long)y) ? x : y;
        static sbyte INumberBase<sbyte>.MinMagnitude(sbyte x, sbyte y) => (x < (sbyte)0 ? -(long)x : (long)x) <= (y < (sbyte)0 ? -(long)y : (long)y) ? x : y;
        static sbyte INumberBase<sbyte>.MinMagnitudeNumber(sbyte x, sbyte y) => (x < (sbyte)0 ? -(long)x : (long)x) <= (y < (sbyte)0 ? -(long)y : (long)y) ? x : y;
        static sbyte INumberBase<sbyte>.MultiplyAddEstimate(sbyte left, sbyte right, sbyte addend) => unchecked((sbyte)(left * right + addend));
        static bool INumberBase<sbyte>.IsCanonical(sbyte value) => true;
        static bool INumberBase<sbyte>.IsComplexNumber(sbyte value) => false;
        static bool INumberBase<sbyte>.IsEvenInteger(sbyte value) => (value & (sbyte)1) == (sbyte)0;
        static bool INumberBase<sbyte>.IsFinite(sbyte value) => true;
        static bool INumberBase<sbyte>.IsImaginaryNumber(sbyte value) => false;
        static bool INumberBase<sbyte>.IsInfinity(sbyte value) => false;
        static bool INumberBase<sbyte>.IsInteger(sbyte value) => true;
        static bool INumberBase<sbyte>.IsNaN(sbyte value) => false;
        static bool INumberBase<sbyte>.IsNegative(sbyte value) => value < (sbyte)0;
        static bool INumberBase<sbyte>.IsNegativeInfinity(sbyte value) => false;
        static bool INumberBase<sbyte>.IsNormal(sbyte value) => value != (sbyte)0;
        static bool INumberBase<sbyte>.IsOddInteger(sbyte value) => (value & (sbyte)1) != (sbyte)0;
        static bool INumberBase<sbyte>.IsPositive(sbyte value) => value >= (sbyte)0;
        static bool INumberBase<sbyte>.IsPositiveInfinity(sbyte value) => false;
        static bool INumberBase<sbyte>.IsRealNumber(sbyte value) => true;
        static bool INumberBase<sbyte>.IsSubnormal(sbyte value) => false;
        static bool INumberBase<sbyte>.IsZero(sbyte value) => value == (sbyte)0;

        static sbyte INumberBase<sbyte>.Parse(string s, IFormatProvider? provider) => ParseHelper(s);
        static sbyte INumberBase<sbyte>.Parse(string s, NumberStyles style, IFormatProvider? provider) => ParseHelper(s);
        static sbyte INumberBase<sbyte>.Parse(ReadOnlySpan<char> s, IFormatProvider? provider) => ParseHelper(new string(s));
        static sbyte INumberBase<sbyte>.Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider) => ParseHelper(new string(s));
        static sbyte INumberBase<sbyte>.Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider) => ParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static sbyte INumberBase<sbyte>.Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider) => ParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static bool INumberBase<sbyte>.TryParse(string? s, IFormatProvider? provider, out sbyte result) => TryParseHelper(s, out result);
        static bool INumberBase<sbyte>.TryParse(string? s, NumberStyles style, IFormatProvider? provider, out sbyte result) => TryParseHelper(s, out result);
        static bool INumberBase<sbyte>.TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out sbyte result) => TryParseHelper(new string(s), out result);
        static bool INumberBase<sbyte>.TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out sbyte result) => TryParseHelper(new string(s), out result);
        static bool INumberBase<sbyte>.TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out sbyte result) => TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<sbyte>.TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out sbyte result) => TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<sbyte>.TryParsePartial(string? s, IFormatProvider? provider, out sbyte result, out int charsConsumed) { if (TryParseHelper(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<sbyte>.TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out sbyte result, out int charsConsumed) { if (TryParseHelper(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<sbyte>.TryParsePartial(ReadOnlySpan<char> s, IFormatProvider? provider, out sbyte result, out int charsConsumed) { if (TryParseHelper(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<sbyte>.TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out sbyte result, out int charsConsumed) { if (TryParseHelper(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<sbyte>.TryParsePartial(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out sbyte result, out int bytesConsumed) { if (TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }
        static bool INumberBase<sbyte>.TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out sbyte result, out int bytesConsumed) { if (TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }

        static sbyte INumber<sbyte>.Clamp(sbyte value, sbyte min, sbyte max) => value < min ? min : (value > max ? max : value);
        static sbyte INumber<sbyte>.ClampNative(sbyte value, sbyte min, sbyte max) => value < min ? min : (value > max ? max : value);
        static sbyte INumber<sbyte>.CopySign(sbyte value, sbyte sign) => (sbyte)(sign < (sbyte)0 ? -(value < (sbyte)0 ? -value : value) : (value < (sbyte)0 ? -value : value));
        static sbyte INumber<sbyte>.Max(sbyte x, sbyte y) => x >= y ? x : y;
        static sbyte INumber<sbyte>.MaxNative(sbyte x, sbyte y) => x >= y ? x : y;
        static sbyte INumber<sbyte>.MaxNumber(sbyte x, sbyte y) => x >= y ? x : y;
        static sbyte INumber<sbyte>.Min(sbyte x, sbyte y) => x <= y ? x : y;
        static sbyte INumber<sbyte>.MinNative(sbyte x, sbyte y) => x <= y ? x : y;
        static sbyte INumber<sbyte>.MinNumber(sbyte x, sbyte y) => x <= y ? x : y;
        static int INumber<sbyte>.Sign(sbyte value) => value < (sbyte)0 ? -1 : (value > (sbyte)0 ? 1 : 0);

        static sbyte IBinaryNumber<sbyte>.Log2(sbyte value) => (sbyte)BitOperations.Log2((uint)(byte)value);
        static bool IBinaryNumber<sbyte>.IsPow2(sbyte value) => value > (sbyte)0 && (((ulong)(byte)value & ((ulong)(byte)value - 1UL)) == 0UL);

        int IBinaryInteger<sbyte>.GetByteCount() => 1;
        int IBinaryInteger<sbyte>.GetShortestBitLength() => 8 - (BitOperations.LeadingZeroCount((uint)(byte)this) - (32 - 8));
        bool IBinaryInteger<sbyte>.TryWriteLittleEndian(Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < 1) { bytesWritten = 0; return false; }
            ulong v = (ulong)(byte)this;
            for (int i = 0; i < 1; i++) destination[i] = (byte)(v >> (i * 8));
            bytesWritten = 1;
            return true;
        }
        bool IBinaryInteger<sbyte>.TryWriteBigEndian(Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < 1) { bytesWritten = 0; return false; }
            ulong v = (ulong)(byte)this;
            for (int i = 0; i < 1; i++) destination[1 - 1 - i] = (byte)(v >> (i * 8));
            bytesWritten = 1;
            return true;
        }
        int IBinaryInteger<sbyte>.WriteLittleEndian(Span<byte> destination) { if (!((IBinaryInteger<sbyte>)this).TryWriteLittleEndian(destination, out int n)) throw new ArgumentException(); return n; }
        int IBinaryInteger<sbyte>.WriteLittleEndian(byte[] destination) => ((IBinaryInteger<sbyte>)this).WriteLittleEndian(destination.AsSpan());
        int IBinaryInteger<sbyte>.WriteLittleEndian(byte[] destination, int startIndex) => ((IBinaryInteger<sbyte>)this).WriteLittleEndian(destination.AsSpan(startIndex));
        int IBinaryInteger<sbyte>.WriteBigEndian(Span<byte> destination) { if (!((IBinaryInteger<sbyte>)this).TryWriteBigEndian(destination, out int n)) throw new ArgumentException(); return n; }
        int IBinaryInteger<sbyte>.WriteBigEndian(byte[] destination) => ((IBinaryInteger<sbyte>)this).WriteBigEndian(destination.AsSpan());
        int IBinaryInteger<sbyte>.WriteBigEndian(byte[] destination, int startIndex) => ((IBinaryInteger<sbyte>)this).WriteBigEndian(destination.AsSpan(startIndex));
        static (sbyte Quotient, sbyte Remainder) IBinaryInteger<sbyte>.DivRem(sbyte left, sbyte right) => (unchecked((sbyte)(left / right)), unchecked((sbyte)(left % right)));
        static sbyte IBinaryInteger<sbyte>.LeadingZeroCount(sbyte value) => (sbyte)(BitOperations.LeadingZeroCount((uint)(byte)value) - (32 - 8));
        static sbyte IBinaryInteger<sbyte>.TrailingZeroCount(sbyte value) => (sbyte)(value == (sbyte)0 ? 8 : BitOperations.TrailingZeroCount((uint)(byte)value));
        static sbyte IBinaryInteger<sbyte>.PopCount(sbyte value) => (sbyte)(BitOperations.PopCount((uint)(byte)value));
        static sbyte IBinaryInteger<sbyte>.Log10(sbyte value) => (sbyte)GenericMathConvert.Log10UInt64((ulong)(byte)value);
        static sbyte IBinaryInteger<sbyte>.RotateLeft(sbyte value, int rotateAmount) => (sbyte)unchecked(((((ulong)(byte)value) << (rotateAmount & (8 - 1))) | (((ulong)(byte)value) >> ((8 - (rotateAmount & (8 - 1))) & (8 - 1)))));
        static sbyte IBinaryInteger<sbyte>.RotateRight(sbyte value, int rotateAmount) => (sbyte)unchecked(((((ulong)(byte)value) >> (rotateAmount & (8 - 1))) | (((ulong)(byte)value) << ((8 - (rotateAmount & (8 - 1))) & (8 - 1)))));
        static bool IBinaryInteger<sbyte>.TryReadLittleEndian(ReadOnlySpan<byte> source, bool isUnsigned, out sbyte value) => TryReadLE(source, isUnsigned, out value);
        static bool IBinaryInteger<sbyte>.TryReadBigEndian(ReadOnlySpan<byte> source, bool isUnsigned, out sbyte value) => TryReadBE(source, isUnsigned, out value);
        static sbyte IBinaryInteger<sbyte>.ReadLittleEndian(ReadOnlySpan<byte> source, bool isUnsigned) { TryReadLE(source, isUnsigned, out var v); return v; }
        static sbyte IBinaryInteger<sbyte>.ReadBigEndian(ReadOnlySpan<byte> source, bool isUnsigned) { TryReadBE(source, isUnsigned, out var v); return v; }
    }
    public partial struct Int16 : IBinaryInteger<short>, IMinMaxValue<short>, ISignedNumber<short>
    {
        private static short ParseHelper(string s) => short.Parse(s);
        private static bool TryParseHelper(string? s, out short result) { return short.TryParse(s, out result); }
        private static bool TryReadLE(ReadOnlySpan<byte> source, bool isUnsigned, out short value)
        {
            if (source.Length == 0) { value = (short)0; return true; }
            ulong acc = 0;
            int n = source.Length < 2 ? source.Length : 2;
            for (int i = 0; i < n; i++) acc |= (ulong)source[i] << (i * 8);
            if (!isUnsigned && n < 2 && (source[n - 1] & 0x80) != 0)
                for (int i = n; i < 2; i++) acc |= 0xFFUL << (i * 8);
            value = unchecked((short)acc);
            return true;
        }
        private static bool TryReadBE(ReadOnlySpan<byte> source, bool isUnsigned, out short value)
        {
            if (source.Length == 0) { value = (short)0; return true; }
            ulong acc = 0;
            int n = source.Length < 2 ? source.Length : 2;
            int start = source.Length - n;
            for (int i = 0; i < n; i++) acc = (acc << 8) | source[start + i];
            if (!isUnsigned && n < 2 && (source[0] & 0x80) != 0)
                for (int i = n; i < 2; i++) acc |= 0xFFUL << (i * 8);
            value = unchecked((short)acc);
            return true;
        }

        static short IAdditiveIdentity<short, short>.AdditiveIdentity => (short)0;
        static short IMultiplicativeIdentity<short, short>.MultiplicativeIdentity => (short)1;
        static short INumberBase<short>.One => (short)1;
        static short INumberBase<short>.Zero => (short)0;
        static int INumberBase<short>.Radix => 2;
        static short IBinaryNumber<short>.AllBitsSet => (short)-1;
        static short IMinMaxValue<short>.MaxValue => short.MaxValue;
        static short IMinMaxValue<short>.MinValue => short.MinValue;
        static short ISignedNumber<short>.NegativeOne => (short)(-1);

        static short IAdditionOperators<short, short, short>.operator +(short left, short right) => unchecked((short)(left + right));
        static short IAdditionOperators<short, short, short>.operator checked +(short left, short right) => checked((short)(left + right));
        static short ISubtractionOperators<short, short, short>.operator -(short left, short right) => unchecked((short)(left - right));
        static short ISubtractionOperators<short, short, short>.operator checked -(short left, short right) => checked((short)(left - right));
        static short IMultiplyOperators<short, short, short>.operator *(short left, short right) => unchecked((short)(left * right));
        static short IMultiplyOperators<short, short, short>.operator checked *(short left, short right) => checked((short)(left * right));
        static short IDivisionOperators<short, short, short>.operator /(short left, short right) => unchecked((short)(left / right));
        static short IDivisionOperators<short, short, short>.operator checked /(short left, short right) => checked((short)(left / right));
        static short IModulusOperators<short, short, short>.operator %(short left, short right) => unchecked((short)(left % right));
        static short IIncrementOperators<short>.operator ++(short value) => unchecked((short)(value + (short)1));
        static short IIncrementOperators<short>.operator checked ++(short value) => checked((short)(value + (short)1));
        static short IDecrementOperators<short>.operator --(short value) => unchecked((short)(value - (short)1));
        static short IDecrementOperators<short>.operator checked --(short value) => checked((short)(value - (short)1));
        static short IUnaryPlusOperators<short, short>.operator +(short value) => value;
        static short IUnaryNegationOperators<short, short>.operator -(short value) => unchecked((short)((short)0 - value));
        static short IUnaryNegationOperators<short, short>.operator checked -(short value) => checked((short)((short)0 - value));
        static short IBitwiseOperators<short, short, short>.operator &(short left, short right) => (short)(left & right);
        static short IBitwiseOperators<short, short, short>.operator |(short left, short right) => (short)(left | right);
        static short IBitwiseOperators<short, short, short>.operator ^(short left, short right) => (short)(left ^ right);
        static short IBitwiseOperators<short, short, short>.operator ~(short value) => unchecked((short)(~value));
        static short IShiftOperators<short, int, short>.operator <<(short value, int shiftAmount) => unchecked((short)(value << (shiftAmount & (16 - 1))));
        static short IShiftOperators<short, int, short>.operator >>(short value, int shiftAmount) => unchecked((short)(value >> (shiftAmount & (16 - 1))));
        static short IShiftOperators<short, int, short>.operator >>>(short value, int shiftAmount) => unchecked((short)(((ulong)(ushort)value) >> (shiftAmount & (16 - 1))));
        static bool IEqualityOperators<short, short, bool>.operator ==(short left, short right) => left == right;
        static bool IEqualityOperators<short, short, bool>.operator !=(short left, short right) => left != right;
        static bool IComparisonOperators<short, short, bool>.operator <(short left, short right) => left < right;
        static bool IComparisonOperators<short, short, bool>.operator <=(short left, short right) => left <= right;
        static bool IComparisonOperators<short, short, bool>.operator >(short left, short right) => left > right;
        static bool IComparisonOperators<short, short, bool>.operator >=(short left, short right) => left >= right;

        int IComparable.CompareTo(object? obj) { if (obj is null) return 1; if (obj is short other) return CompareTo(other); throw new ArgumentException(); }
        
        string IFormattable.ToString(string? format, IFormatProvider? formatProvider) => ToString(format, formatProvider);
        bool ISpanFormattable.TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatChars(format.Length > 0 ? ToString(new string(format), provider) : ToString(), destination, out charsWritten);
        bool IUtf8SpanFormattable.TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatUtf8(format.Length > 0 ? ToString(new string(format), provider) : ToString(), utf8Destination, out bytesWritten);

        static short INumberBase<short>.Abs(short value) => value < (short)0 ? checked((short)(-value)) : value;
        static short INumberBase<short>.CreateChecked<TOther>(TOther value) => checked((short)GenericMathConvert.ToInt64Checked(value));
        static short INumberBase<short>.CreateSaturating<TOther>(TOther value) { double d = GenericMathConvert.ToDouble(value); if (double.IsNaN(d)) return (short)0; if (d >= (double)short.MaxValue) return short.MaxValue; if (d <= (double)short.MinValue) return short.MinValue; return (short)d; }
        static short INumberBase<short>.CreateTruncating<TOther>(TOther value) => unchecked((short)GenericMathConvert.ToInt64Truncating(value));
        static short INumberBase<short>.MaxMagnitude(short x, short y) => (x < (short)0 ? -(long)x : (long)x) >= (y < (short)0 ? -(long)y : (long)y) ? x : y;
        static short INumberBase<short>.MaxMagnitudeNumber(short x, short y) => (x < (short)0 ? -(long)x : (long)x) >= (y < (short)0 ? -(long)y : (long)y) ? x : y;
        static short INumberBase<short>.MinMagnitude(short x, short y) => (x < (short)0 ? -(long)x : (long)x) <= (y < (short)0 ? -(long)y : (long)y) ? x : y;
        static short INumberBase<short>.MinMagnitudeNumber(short x, short y) => (x < (short)0 ? -(long)x : (long)x) <= (y < (short)0 ? -(long)y : (long)y) ? x : y;
        static short INumberBase<short>.MultiplyAddEstimate(short left, short right, short addend) => unchecked((short)(left * right + addend));
        static bool INumberBase<short>.IsCanonical(short value) => true;
        static bool INumberBase<short>.IsComplexNumber(short value) => false;
        static bool INumberBase<short>.IsEvenInteger(short value) => (value & (short)1) == (short)0;
        static bool INumberBase<short>.IsFinite(short value) => true;
        static bool INumberBase<short>.IsImaginaryNumber(short value) => false;
        static bool INumberBase<short>.IsInfinity(short value) => false;
        static bool INumberBase<short>.IsInteger(short value) => true;
        static bool INumberBase<short>.IsNaN(short value) => false;
        static bool INumberBase<short>.IsNegative(short value) => value < (short)0;
        static bool INumberBase<short>.IsNegativeInfinity(short value) => false;
        static bool INumberBase<short>.IsNormal(short value) => value != (short)0;
        static bool INumberBase<short>.IsOddInteger(short value) => (value & (short)1) != (short)0;
        static bool INumberBase<short>.IsPositive(short value) => value >= (short)0;
        static bool INumberBase<short>.IsPositiveInfinity(short value) => false;
        static bool INumberBase<short>.IsRealNumber(short value) => true;
        static bool INumberBase<short>.IsSubnormal(short value) => false;
        static bool INumberBase<short>.IsZero(short value) => value == (short)0;

        static short INumberBase<short>.Parse(string s, IFormatProvider? provider) => ParseHelper(s);
        static short INumberBase<short>.Parse(string s, NumberStyles style, IFormatProvider? provider) => ParseHelper(s);
        static short INumberBase<short>.Parse(ReadOnlySpan<char> s, IFormatProvider? provider) => ParseHelper(new string(s));
        static short INumberBase<short>.Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider) => ParseHelper(new string(s));
        static short INumberBase<short>.Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider) => ParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static short INumberBase<short>.Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider) => ParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static bool INumberBase<short>.TryParse(string? s, IFormatProvider? provider, out short result) => TryParseHelper(s, out result);
        static bool INumberBase<short>.TryParse(string? s, NumberStyles style, IFormatProvider? provider, out short result) => TryParseHelper(s, out result);
        static bool INumberBase<short>.TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out short result) => TryParseHelper(new string(s), out result);
        static bool INumberBase<short>.TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out short result) => TryParseHelper(new string(s), out result);
        static bool INumberBase<short>.TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out short result) => TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<short>.TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out short result) => TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<short>.TryParsePartial(string? s, IFormatProvider? provider, out short result, out int charsConsumed) { if (TryParseHelper(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<short>.TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out short result, out int charsConsumed) { if (TryParseHelper(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<short>.TryParsePartial(ReadOnlySpan<char> s, IFormatProvider? provider, out short result, out int charsConsumed) { if (TryParseHelper(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<short>.TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out short result, out int charsConsumed) { if (TryParseHelper(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<short>.TryParsePartial(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out short result, out int bytesConsumed) { if (TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }
        static bool INumberBase<short>.TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out short result, out int bytesConsumed) { if (TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }

        static short INumber<short>.Clamp(short value, short min, short max) => value < min ? min : (value > max ? max : value);
        static short INumber<short>.ClampNative(short value, short min, short max) => value < min ? min : (value > max ? max : value);
        static short INumber<short>.CopySign(short value, short sign) => (short)(sign < (short)0 ? -(value < (short)0 ? -value : value) : (value < (short)0 ? -value : value));
        static short INumber<short>.Max(short x, short y) => x >= y ? x : y;
        static short INumber<short>.MaxNative(short x, short y) => x >= y ? x : y;
        static short INumber<short>.MaxNumber(short x, short y) => x >= y ? x : y;
        static short INumber<short>.Min(short x, short y) => x <= y ? x : y;
        static short INumber<short>.MinNative(short x, short y) => x <= y ? x : y;
        static short INumber<short>.MinNumber(short x, short y) => x <= y ? x : y;
        static int INumber<short>.Sign(short value) => value < (short)0 ? -1 : (value > (short)0 ? 1 : 0);

        static short IBinaryNumber<short>.Log2(short value) => (short)BitOperations.Log2((uint)(ushort)value);
        static bool IBinaryNumber<short>.IsPow2(short value) => value > (short)0 && (((ulong)(ushort)value & ((ulong)(ushort)value - 1UL)) == 0UL);

        int IBinaryInteger<short>.GetByteCount() => 2;
        int IBinaryInteger<short>.GetShortestBitLength() => 16 - (BitOperations.LeadingZeroCount((uint)(ushort)this) - (32 - 16));
        bool IBinaryInteger<short>.TryWriteLittleEndian(Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < 2) { bytesWritten = 0; return false; }
            ulong v = (ulong)(ushort)this;
            for (int i = 0; i < 2; i++) destination[i] = (byte)(v >> (i * 8));
            bytesWritten = 2;
            return true;
        }
        bool IBinaryInteger<short>.TryWriteBigEndian(Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < 2) { bytesWritten = 0; return false; }
            ulong v = (ulong)(ushort)this;
            for (int i = 0; i < 2; i++) destination[2 - 1 - i] = (byte)(v >> (i * 8));
            bytesWritten = 2;
            return true;
        }
        int IBinaryInteger<short>.WriteLittleEndian(Span<byte> destination) { if (!((IBinaryInteger<short>)this).TryWriteLittleEndian(destination, out int n)) throw new ArgumentException(); return n; }
        int IBinaryInteger<short>.WriteLittleEndian(byte[] destination) => ((IBinaryInteger<short>)this).WriteLittleEndian(destination.AsSpan());
        int IBinaryInteger<short>.WriteLittleEndian(byte[] destination, int startIndex) => ((IBinaryInteger<short>)this).WriteLittleEndian(destination.AsSpan(startIndex));
        int IBinaryInteger<short>.WriteBigEndian(Span<byte> destination) { if (!((IBinaryInteger<short>)this).TryWriteBigEndian(destination, out int n)) throw new ArgumentException(); return n; }
        int IBinaryInteger<short>.WriteBigEndian(byte[] destination) => ((IBinaryInteger<short>)this).WriteBigEndian(destination.AsSpan());
        int IBinaryInteger<short>.WriteBigEndian(byte[] destination, int startIndex) => ((IBinaryInteger<short>)this).WriteBigEndian(destination.AsSpan(startIndex));
        static (short Quotient, short Remainder) IBinaryInteger<short>.DivRem(short left, short right) => (unchecked((short)(left / right)), unchecked((short)(left % right)));
        static short IBinaryInteger<short>.LeadingZeroCount(short value) => (short)(BitOperations.LeadingZeroCount((uint)(ushort)value) - (32 - 16));
        static short IBinaryInteger<short>.TrailingZeroCount(short value) => (short)(value == (short)0 ? 16 : BitOperations.TrailingZeroCount((uint)(ushort)value));
        static short IBinaryInteger<short>.PopCount(short value) => (short)(BitOperations.PopCount((uint)(ushort)value));
        static short IBinaryInteger<short>.Log10(short value) => (short)GenericMathConvert.Log10UInt64((ulong)(ushort)value);
        static short IBinaryInteger<short>.RotateLeft(short value, int rotateAmount) => (short)unchecked(((((ulong)(ushort)value) << (rotateAmount & (16 - 1))) | (((ulong)(ushort)value) >> ((16 - (rotateAmount & (16 - 1))) & (16 - 1)))));
        static short IBinaryInteger<short>.RotateRight(short value, int rotateAmount) => (short)unchecked(((((ulong)(ushort)value) >> (rotateAmount & (16 - 1))) | (((ulong)(ushort)value) << ((16 - (rotateAmount & (16 - 1))) & (16 - 1)))));
        static bool IBinaryInteger<short>.TryReadLittleEndian(ReadOnlySpan<byte> source, bool isUnsigned, out short value) => TryReadLE(source, isUnsigned, out value);
        static bool IBinaryInteger<short>.TryReadBigEndian(ReadOnlySpan<byte> source, bool isUnsigned, out short value) => TryReadBE(source, isUnsigned, out value);
        static short IBinaryInteger<short>.ReadLittleEndian(ReadOnlySpan<byte> source, bool isUnsigned) { TryReadLE(source, isUnsigned, out var v); return v; }
        static short IBinaryInteger<short>.ReadBigEndian(ReadOnlySpan<byte> source, bool isUnsigned) { TryReadBE(source, isUnsigned, out var v); return v; }
    }
    public partial struct UInt16 : IBinaryInteger<ushort>, IMinMaxValue<ushort>, IUnsignedNumber<ushort>
    {
        private static ushort ParseHelper(string s) => ushort.Parse(s);
        private static bool TryParseHelper(string? s, out ushort result) { return ushort.TryParse(s, out result); }
        private static bool TryReadLE(ReadOnlySpan<byte> source, bool isUnsigned, out ushort value)
        {
            if (source.Length == 0) { value = (ushort)0; return true; }
            ulong acc = 0;
            int n = source.Length < 2 ? source.Length : 2;
            for (int i = 0; i < n; i++) acc |= (ulong)source[i] << (i * 8);
            if (!isUnsigned && n < 2 && (source[n - 1] & 0x80) != 0)
                for (int i = n; i < 2; i++) acc |= 0xFFUL << (i * 8);
            value = unchecked((ushort)acc);
            return true;
        }
        private static bool TryReadBE(ReadOnlySpan<byte> source, bool isUnsigned, out ushort value)
        {
            if (source.Length == 0) { value = (ushort)0; return true; }
            ulong acc = 0;
            int n = source.Length < 2 ? source.Length : 2;
            int start = source.Length - n;
            for (int i = 0; i < n; i++) acc = (acc << 8) | source[start + i];
            if (!isUnsigned && n < 2 && (source[0] & 0x80) != 0)
                for (int i = n; i < 2; i++) acc |= 0xFFUL << (i * 8);
            value = unchecked((ushort)acc);
            return true;
        }

        static ushort IAdditiveIdentity<ushort, ushort>.AdditiveIdentity => (ushort)0;
        static ushort IMultiplicativeIdentity<ushort, ushort>.MultiplicativeIdentity => (ushort)1;
        static ushort INumberBase<ushort>.One => (ushort)1;
        static ushort INumberBase<ushort>.Zero => (ushort)0;
        static int INumberBase<ushort>.Radix => 2;
        static ushort IBinaryNumber<ushort>.AllBitsSet => (ushort)0xFFFF;
        static ushort IMinMaxValue<ushort>.MaxValue => ushort.MaxValue;
        static ushort IMinMaxValue<ushort>.MinValue => ushort.MinValue;
        

        static ushort IAdditionOperators<ushort, ushort, ushort>.operator +(ushort left, ushort right) => unchecked((ushort)(left + right));
        static ushort IAdditionOperators<ushort, ushort, ushort>.operator checked +(ushort left, ushort right) => checked((ushort)(left + right));
        static ushort ISubtractionOperators<ushort, ushort, ushort>.operator -(ushort left, ushort right) => unchecked((ushort)(left - right));
        static ushort ISubtractionOperators<ushort, ushort, ushort>.operator checked -(ushort left, ushort right) => checked((ushort)(left - right));
        static ushort IMultiplyOperators<ushort, ushort, ushort>.operator *(ushort left, ushort right) => unchecked((ushort)(left * right));
        static ushort IMultiplyOperators<ushort, ushort, ushort>.operator checked *(ushort left, ushort right) => checked((ushort)(left * right));
        static ushort IDivisionOperators<ushort, ushort, ushort>.operator /(ushort left, ushort right) => unchecked((ushort)(left / right));
        static ushort IDivisionOperators<ushort, ushort, ushort>.operator checked /(ushort left, ushort right) => checked((ushort)(left / right));
        static ushort IModulusOperators<ushort, ushort, ushort>.operator %(ushort left, ushort right) => unchecked((ushort)(left % right));
        static ushort IIncrementOperators<ushort>.operator ++(ushort value) => unchecked((ushort)(value + (ushort)1));
        static ushort IIncrementOperators<ushort>.operator checked ++(ushort value) => checked((ushort)(value + (ushort)1));
        static ushort IDecrementOperators<ushort>.operator --(ushort value) => unchecked((ushort)(value - (ushort)1));
        static ushort IDecrementOperators<ushort>.operator checked --(ushort value) => checked((ushort)(value - (ushort)1));
        static ushort IUnaryPlusOperators<ushort, ushort>.operator +(ushort value) => value;
        static ushort IUnaryNegationOperators<ushort, ushort>.operator -(ushort value) => unchecked((ushort)((ushort)0 - value));
        static ushort IUnaryNegationOperators<ushort, ushort>.operator checked -(ushort value) => checked((ushort)((ushort)0 - value));
        static ushort IBitwiseOperators<ushort, ushort, ushort>.operator &(ushort left, ushort right) => (ushort)(left & right);
        static ushort IBitwiseOperators<ushort, ushort, ushort>.operator |(ushort left, ushort right) => (ushort)(left | right);
        static ushort IBitwiseOperators<ushort, ushort, ushort>.operator ^(ushort left, ushort right) => (ushort)(left ^ right);
        static ushort IBitwiseOperators<ushort, ushort, ushort>.operator ~(ushort value) => unchecked((ushort)(~value));
        static ushort IShiftOperators<ushort, int, ushort>.operator <<(ushort value, int shiftAmount) => unchecked((ushort)(value << (shiftAmount & (16 - 1))));
        static ushort IShiftOperators<ushort, int, ushort>.operator >>(ushort value, int shiftAmount) => unchecked((ushort)(value >> (shiftAmount & (16 - 1))));
        static ushort IShiftOperators<ushort, int, ushort>.operator >>>(ushort value, int shiftAmount) => unchecked((ushort)(((ulong)(ushort)value) >> (shiftAmount & (16 - 1))));
        static bool IEqualityOperators<ushort, ushort, bool>.operator ==(ushort left, ushort right) => left == right;
        static bool IEqualityOperators<ushort, ushort, bool>.operator !=(ushort left, ushort right) => left != right;
        static bool IComparisonOperators<ushort, ushort, bool>.operator <(ushort left, ushort right) => left < right;
        static bool IComparisonOperators<ushort, ushort, bool>.operator <=(ushort left, ushort right) => left <= right;
        static bool IComparisonOperators<ushort, ushort, bool>.operator >(ushort left, ushort right) => left > right;
        static bool IComparisonOperators<ushort, ushort, bool>.operator >=(ushort left, ushort right) => left >= right;

        int IComparable.CompareTo(object? obj) { if (obj is null) return 1; if (obj is ushort other) return CompareTo(other); throw new ArgumentException(); }
        
        string IFormattable.ToString(string? format, IFormatProvider? formatProvider) => ToString(format, formatProvider);
        bool ISpanFormattable.TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatChars(format.Length > 0 ? ToString(new string(format), provider) : ToString(), destination, out charsWritten);
        bool IUtf8SpanFormattable.TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatUtf8(format.Length > 0 ? ToString(new string(format), provider) : ToString(), utf8Destination, out bytesWritten);

        static ushort INumberBase<ushort>.Abs(ushort value) => value;
        static ushort INumberBase<ushort>.CreateChecked<TOther>(TOther value) => checked((ushort)GenericMathConvert.ToUInt64Checked(value));
        static ushort INumberBase<ushort>.CreateSaturating<TOther>(TOther value) { double d = GenericMathConvert.ToDouble(value); if (double.IsNaN(d) || d <= 0.0) return (ushort)0; if (d >= (double)ushort.MaxValue) return ushort.MaxValue; return (ushort)d; }
        static ushort INumberBase<ushort>.CreateTruncating<TOther>(TOther value) => unchecked((ushort)GenericMathConvert.ToUInt64Truncating(value));
        static ushort INumberBase<ushort>.MaxMagnitude(ushort x, ushort y) => (ulong)x >= (ulong)y ? x : y;
        static ushort INumberBase<ushort>.MaxMagnitudeNumber(ushort x, ushort y) => (ulong)x >= (ulong)y ? x : y;
        static ushort INumberBase<ushort>.MinMagnitude(ushort x, ushort y) => (ulong)x <= (ulong)y ? x : y;
        static ushort INumberBase<ushort>.MinMagnitudeNumber(ushort x, ushort y) => (ulong)x <= (ulong)y ? x : y;
        static ushort INumberBase<ushort>.MultiplyAddEstimate(ushort left, ushort right, ushort addend) => unchecked((ushort)(left * right + addend));
        static bool INumberBase<ushort>.IsCanonical(ushort value) => true;
        static bool INumberBase<ushort>.IsComplexNumber(ushort value) => false;
        static bool INumberBase<ushort>.IsEvenInteger(ushort value) => (value & (ushort)1) == (ushort)0;
        static bool INumberBase<ushort>.IsFinite(ushort value) => true;
        static bool INumberBase<ushort>.IsImaginaryNumber(ushort value) => false;
        static bool INumberBase<ushort>.IsInfinity(ushort value) => false;
        static bool INumberBase<ushort>.IsInteger(ushort value) => true;
        static bool INumberBase<ushort>.IsNaN(ushort value) => false;
        static bool INumberBase<ushort>.IsNegative(ushort value) => false;
        static bool INumberBase<ushort>.IsNegativeInfinity(ushort value) => false;
        static bool INumberBase<ushort>.IsNormal(ushort value) => value != (ushort)0;
        static bool INumberBase<ushort>.IsOddInteger(ushort value) => (value & (ushort)1) != (ushort)0;
        static bool INumberBase<ushort>.IsPositive(ushort value) => true;
        static bool INumberBase<ushort>.IsPositiveInfinity(ushort value) => false;
        static bool INumberBase<ushort>.IsRealNumber(ushort value) => true;
        static bool INumberBase<ushort>.IsSubnormal(ushort value) => false;
        static bool INumberBase<ushort>.IsZero(ushort value) => value == (ushort)0;

        static ushort INumberBase<ushort>.Parse(string s, IFormatProvider? provider) => ParseHelper(s);
        static ushort INumberBase<ushort>.Parse(string s, NumberStyles style, IFormatProvider? provider) => ParseHelper(s);
        static ushort INumberBase<ushort>.Parse(ReadOnlySpan<char> s, IFormatProvider? provider) => ParseHelper(new string(s));
        static ushort INumberBase<ushort>.Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider) => ParseHelper(new string(s));
        static ushort INumberBase<ushort>.Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider) => ParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static ushort INumberBase<ushort>.Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider) => ParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static bool INumberBase<ushort>.TryParse(string? s, IFormatProvider? provider, out ushort result) => TryParseHelper(s, out result);
        static bool INumberBase<ushort>.TryParse(string? s, NumberStyles style, IFormatProvider? provider, out ushort result) => TryParseHelper(s, out result);
        static bool INumberBase<ushort>.TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out ushort result) => TryParseHelper(new string(s), out result);
        static bool INumberBase<ushort>.TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out ushort result) => TryParseHelper(new string(s), out result);
        static bool INumberBase<ushort>.TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out ushort result) => TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<ushort>.TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out ushort result) => TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<ushort>.TryParsePartial(string? s, IFormatProvider? provider, out ushort result, out int charsConsumed) { if (TryParseHelper(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<ushort>.TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out ushort result, out int charsConsumed) { if (TryParseHelper(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<ushort>.TryParsePartial(ReadOnlySpan<char> s, IFormatProvider? provider, out ushort result, out int charsConsumed) { if (TryParseHelper(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<ushort>.TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out ushort result, out int charsConsumed) { if (TryParseHelper(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<ushort>.TryParsePartial(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out ushort result, out int bytesConsumed) { if (TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }
        static bool INumberBase<ushort>.TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out ushort result, out int bytesConsumed) { if (TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }

        static ushort INumber<ushort>.Clamp(ushort value, ushort min, ushort max) => value < min ? min : (value > max ? max : value);
        static ushort INumber<ushort>.ClampNative(ushort value, ushort min, ushort max) => value < min ? min : (value > max ? max : value);
        static ushort INumber<ushort>.CopySign(ushort value, ushort sign) => value;
        static ushort INumber<ushort>.Max(ushort x, ushort y) => x >= y ? x : y;
        static ushort INumber<ushort>.MaxNative(ushort x, ushort y) => x >= y ? x : y;
        static ushort INumber<ushort>.MaxNumber(ushort x, ushort y) => x >= y ? x : y;
        static ushort INumber<ushort>.Min(ushort x, ushort y) => x <= y ? x : y;
        static ushort INumber<ushort>.MinNative(ushort x, ushort y) => x <= y ? x : y;
        static ushort INumber<ushort>.MinNumber(ushort x, ushort y) => x <= y ? x : y;
        static int INumber<ushort>.Sign(ushort value) => value == (ushort)0 ? 0 : 1;

        static ushort IBinaryNumber<ushort>.Log2(ushort value) => (ushort)BitOperations.Log2((uint)(ushort)value);
        static bool IBinaryNumber<ushort>.IsPow2(ushort value) => value != (ushort)0 && (((ulong)(ushort)value & ((ulong)(ushort)value - 1UL)) == 0UL);

        int IBinaryInteger<ushort>.GetByteCount() => 2;
        int IBinaryInteger<ushort>.GetShortestBitLength() => 16 - (BitOperations.LeadingZeroCount((uint)(ushort)this) - (32 - 16));
        bool IBinaryInteger<ushort>.TryWriteLittleEndian(Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < 2) { bytesWritten = 0; return false; }
            ulong v = (ulong)(ushort)this;
            for (int i = 0; i < 2; i++) destination[i] = (byte)(v >> (i * 8));
            bytesWritten = 2;
            return true;
        }
        bool IBinaryInteger<ushort>.TryWriteBigEndian(Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < 2) { bytesWritten = 0; return false; }
            ulong v = (ulong)(ushort)this;
            for (int i = 0; i < 2; i++) destination[2 - 1 - i] = (byte)(v >> (i * 8));
            bytesWritten = 2;
            return true;
        }
        int IBinaryInteger<ushort>.WriteLittleEndian(Span<byte> destination) { if (!((IBinaryInteger<ushort>)this).TryWriteLittleEndian(destination, out int n)) throw new ArgumentException(); return n; }
        int IBinaryInteger<ushort>.WriteLittleEndian(byte[] destination) => ((IBinaryInteger<ushort>)this).WriteLittleEndian(destination.AsSpan());
        int IBinaryInteger<ushort>.WriteLittleEndian(byte[] destination, int startIndex) => ((IBinaryInteger<ushort>)this).WriteLittleEndian(destination.AsSpan(startIndex));
        int IBinaryInteger<ushort>.WriteBigEndian(Span<byte> destination) { if (!((IBinaryInteger<ushort>)this).TryWriteBigEndian(destination, out int n)) throw new ArgumentException(); return n; }
        int IBinaryInteger<ushort>.WriteBigEndian(byte[] destination) => ((IBinaryInteger<ushort>)this).WriteBigEndian(destination.AsSpan());
        int IBinaryInteger<ushort>.WriteBigEndian(byte[] destination, int startIndex) => ((IBinaryInteger<ushort>)this).WriteBigEndian(destination.AsSpan(startIndex));
        static (ushort Quotient, ushort Remainder) IBinaryInteger<ushort>.DivRem(ushort left, ushort right) => (unchecked((ushort)(left / right)), unchecked((ushort)(left % right)));
        static ushort IBinaryInteger<ushort>.LeadingZeroCount(ushort value) => (ushort)(BitOperations.LeadingZeroCount((uint)(ushort)value) - (32 - 16));
        static ushort IBinaryInteger<ushort>.TrailingZeroCount(ushort value) => (ushort)(value == (ushort)0 ? 16 : BitOperations.TrailingZeroCount((uint)(ushort)value));
        static ushort IBinaryInteger<ushort>.PopCount(ushort value) => (ushort)(BitOperations.PopCount((uint)(ushort)value));
        static ushort IBinaryInteger<ushort>.Log10(ushort value) => (ushort)GenericMathConvert.Log10UInt64((ulong)(ushort)value);
        static ushort IBinaryInteger<ushort>.RotateLeft(ushort value, int rotateAmount) => (ushort)unchecked(((((ulong)(ushort)value) << (rotateAmount & (16 - 1))) | (((ulong)(ushort)value) >> ((16 - (rotateAmount & (16 - 1))) & (16 - 1)))));
        static ushort IBinaryInteger<ushort>.RotateRight(ushort value, int rotateAmount) => (ushort)unchecked(((((ulong)(ushort)value) >> (rotateAmount & (16 - 1))) | (((ulong)(ushort)value) << ((16 - (rotateAmount & (16 - 1))) & (16 - 1)))));
        static bool IBinaryInteger<ushort>.TryReadLittleEndian(ReadOnlySpan<byte> source, bool isUnsigned, out ushort value) => TryReadLE(source, isUnsigned, out value);
        static bool IBinaryInteger<ushort>.TryReadBigEndian(ReadOnlySpan<byte> source, bool isUnsigned, out ushort value) => TryReadBE(source, isUnsigned, out value);
        static ushort IBinaryInteger<ushort>.ReadLittleEndian(ReadOnlySpan<byte> source, bool isUnsigned) { TryReadLE(source, isUnsigned, out var v); return v; }
        static ushort IBinaryInteger<ushort>.ReadBigEndian(ReadOnlySpan<byte> source, bool isUnsigned) { TryReadBE(source, isUnsigned, out var v); return v; }
    }
    public partial struct Int32 : IBinaryInteger<int>, IMinMaxValue<int>, ISignedNumber<int>
    {
        private static int ParseHelper(string s) => int.Parse(s);
        private static bool TryParseHelper(string? s, out int result) { return int.TryParse(s, out result); }
        private static bool TryReadLE(ReadOnlySpan<byte> source, bool isUnsigned, out int value)
        {
            if (source.Length == 0) { value = 0; return true; }
            ulong acc = 0;
            int n = source.Length < 4 ? source.Length : 4;
            for (int i = 0; i < n; i++) acc |= (ulong)source[i] << (i * 8);
            if (!isUnsigned && n < 4 && (source[n - 1] & 0x80) != 0)
                for (int i = n; i < 4; i++) acc |= 0xFFUL << (i * 8);
            value = unchecked((int)acc);
            return true;
        }
        private static bool TryReadBE(ReadOnlySpan<byte> source, bool isUnsigned, out int value)
        {
            if (source.Length == 0) { value = 0; return true; }
            ulong acc = 0;
            int n = source.Length < 4 ? source.Length : 4;
            int start = source.Length - n;
            for (int i = 0; i < n; i++) acc = (acc << 8) | source[start + i];
            if (!isUnsigned && n < 4 && (source[0] & 0x80) != 0)
                for (int i = n; i < 4; i++) acc |= 0xFFUL << (i * 8);
            value = unchecked((int)acc);
            return true;
        }

        static int IAdditiveIdentity<int, int>.AdditiveIdentity => 0;
        static int IMultiplicativeIdentity<int, int>.MultiplicativeIdentity => 1;
        static int INumberBase<int>.One => 1;
        static int INumberBase<int>.Zero => 0;
        static int INumberBase<int>.Radix => 2;
        static int IBinaryNumber<int>.AllBitsSet => -1;
        static int IMinMaxValue<int>.MaxValue => int.MaxValue;
        static int IMinMaxValue<int>.MinValue => int.MinValue;
        static int ISignedNumber<int>.NegativeOne => (int)(-1);

        static int IAdditionOperators<int, int, int>.operator +(int left, int right) => unchecked((int)(left + right));
        static int IAdditionOperators<int, int, int>.operator checked +(int left, int right) => checked((int)(left + right));
        static int ISubtractionOperators<int, int, int>.operator -(int left, int right) => unchecked((int)(left - right));
        static int ISubtractionOperators<int, int, int>.operator checked -(int left, int right) => checked((int)(left - right));
        static int IMultiplyOperators<int, int, int>.operator *(int left, int right) => unchecked((int)(left * right));
        static int IMultiplyOperators<int, int, int>.operator checked *(int left, int right) => checked((int)(left * right));
        static int IDivisionOperators<int, int, int>.operator /(int left, int right) => unchecked((int)(left / right));
        static int IDivisionOperators<int, int, int>.operator checked /(int left, int right) => checked((int)(left / right));
        static int IModulusOperators<int, int, int>.operator %(int left, int right) => unchecked((int)(left % right));
        static int IIncrementOperators<int>.operator ++(int value) => unchecked((int)(value + 1));
        static int IIncrementOperators<int>.operator checked ++(int value) => checked((int)(value + 1));
        static int IDecrementOperators<int>.operator --(int value) => unchecked((int)(value - 1));
        static int IDecrementOperators<int>.operator checked --(int value) => checked((int)(value - 1));
        static int IUnaryPlusOperators<int, int>.operator +(int value) => value;
        static int IUnaryNegationOperators<int, int>.operator -(int value) => unchecked((int)(0 - value));
        static int IUnaryNegationOperators<int, int>.operator checked -(int value) => checked((int)(0 - value));
        static int IBitwiseOperators<int, int, int>.operator &(int left, int right) => (int)(left & right);
        static int IBitwiseOperators<int, int, int>.operator |(int left, int right) => (int)(left | right);
        static int IBitwiseOperators<int, int, int>.operator ^(int left, int right) => (int)(left ^ right);
        static int IBitwiseOperators<int, int, int>.operator ~(int value) => unchecked((int)(~value));
        static int IShiftOperators<int, int, int>.operator <<(int value, int shiftAmount) => unchecked((int)(value << (shiftAmount & (32 - 1))));
        static int IShiftOperators<int, int, int>.operator >>(int value, int shiftAmount) => unchecked((int)(value >> (shiftAmount & (32 - 1))));
        static int IShiftOperators<int, int, int>.operator >>>(int value, int shiftAmount) => unchecked((int)(((ulong)(uint)value) >> (shiftAmount & (32 - 1))));
        static bool IEqualityOperators<int, int, bool>.operator ==(int left, int right) => left == right;
        static bool IEqualityOperators<int, int, bool>.operator !=(int left, int right) => left != right;
        static bool IComparisonOperators<int, int, bool>.operator <(int left, int right) => left < right;
        static bool IComparisonOperators<int, int, bool>.operator <=(int left, int right) => left <= right;
        static bool IComparisonOperators<int, int, bool>.operator >(int left, int right) => left > right;
        static bool IComparisonOperators<int, int, bool>.operator >=(int left, int right) => left >= right;

        int IComparable.CompareTo(object? obj) { if (obj is null) return 1; if (obj is int other) return CompareTo(other); throw new ArgumentException(); }
        
        string IFormattable.ToString(string? format, IFormatProvider? formatProvider) => ToString(format, formatProvider);
        bool ISpanFormattable.TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatChars(format.Length > 0 ? ToString(new string(format), provider) : ToString(), destination, out charsWritten);
        bool IUtf8SpanFormattable.TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatUtf8(format.Length > 0 ? ToString(new string(format), provider) : ToString(), utf8Destination, out bytesWritten);

        static int INumberBase<int>.Abs(int value) => value < 0 ? checked((int)(-value)) : value;
        static int INumberBase<int>.CreateChecked<TOther>(TOther value) => checked((int)GenericMathConvert.ToInt64Checked(value));
        static int INumberBase<int>.CreateSaturating<TOther>(TOther value) { double d = GenericMathConvert.ToDouble(value); if (double.IsNaN(d)) return 0; if (d >= (double)int.MaxValue) return int.MaxValue; if (d <= (double)int.MinValue) return int.MinValue; return (int)d; }
        static int INumberBase<int>.CreateTruncating<TOther>(TOther value) => unchecked((int)GenericMathConvert.ToInt64Truncating(value));
        static int INumberBase<int>.MaxMagnitude(int x, int y) => (x < 0 ? -(long)x : (long)x) >= (y < 0 ? -(long)y : (long)y) ? x : y;
        static int INumberBase<int>.MaxMagnitudeNumber(int x, int y) => (x < 0 ? -(long)x : (long)x) >= (y < 0 ? -(long)y : (long)y) ? x : y;
        static int INumberBase<int>.MinMagnitude(int x, int y) => (x < 0 ? -(long)x : (long)x) <= (y < 0 ? -(long)y : (long)y) ? x : y;
        static int INumberBase<int>.MinMagnitudeNumber(int x, int y) => (x < 0 ? -(long)x : (long)x) <= (y < 0 ? -(long)y : (long)y) ? x : y;
        static int INumberBase<int>.MultiplyAddEstimate(int left, int right, int addend) => unchecked((int)(left * right + addend));
        static bool INumberBase<int>.IsCanonical(int value) => true;
        static bool INumberBase<int>.IsComplexNumber(int value) => false;
        static bool INumberBase<int>.IsEvenInteger(int value) => (value & 1) == 0;
        static bool INumberBase<int>.IsFinite(int value) => true;
        static bool INumberBase<int>.IsImaginaryNumber(int value) => false;
        static bool INumberBase<int>.IsInfinity(int value) => false;
        static bool INumberBase<int>.IsInteger(int value) => true;
        static bool INumberBase<int>.IsNaN(int value) => false;
        static bool INumberBase<int>.IsNegative(int value) => value < 0;
        static bool INumberBase<int>.IsNegativeInfinity(int value) => false;
        static bool INumberBase<int>.IsNormal(int value) => value != 0;
        static bool INumberBase<int>.IsOddInteger(int value) => (value & 1) != 0;
        static bool INumberBase<int>.IsPositive(int value) => value >= 0;
        static bool INumberBase<int>.IsPositiveInfinity(int value) => false;
        static bool INumberBase<int>.IsRealNumber(int value) => true;
        static bool INumberBase<int>.IsSubnormal(int value) => false;
        static bool INumberBase<int>.IsZero(int value) => value == 0;

        static int INumberBase<int>.Parse(string s, IFormatProvider? provider) => ParseHelper(s);
        static int INumberBase<int>.Parse(string s, NumberStyles style, IFormatProvider? provider) => ParseHelper(s);
        static int INumberBase<int>.Parse(ReadOnlySpan<char> s, IFormatProvider? provider) => ParseHelper(new string(s));
        static int INumberBase<int>.Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider) => ParseHelper(new string(s));
        static int INumberBase<int>.Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider) => ParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static int INumberBase<int>.Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider) => ParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static bool INumberBase<int>.TryParse(string? s, IFormatProvider? provider, out int result) => TryParseHelper(s, out result);
        static bool INumberBase<int>.TryParse(string? s, NumberStyles style, IFormatProvider? provider, out int result) => TryParseHelper(s, out result);
        static bool INumberBase<int>.TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out int result) => TryParseHelper(new string(s), out result);
        static bool INumberBase<int>.TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out int result) => TryParseHelper(new string(s), out result);
        static bool INumberBase<int>.TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out int result) => TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<int>.TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out int result) => TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<int>.TryParsePartial(string? s, IFormatProvider? provider, out int result, out int charsConsumed) { if (TryParseHelper(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<int>.TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out int result, out int charsConsumed) { if (TryParseHelper(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<int>.TryParsePartial(ReadOnlySpan<char> s, IFormatProvider? provider, out int result, out int charsConsumed) { if (TryParseHelper(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<int>.TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out int result, out int charsConsumed) { if (TryParseHelper(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<int>.TryParsePartial(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out int result, out int bytesConsumed) { if (TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }
        static bool INumberBase<int>.TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out int result, out int bytesConsumed) { if (TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }

        static int INumber<int>.Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);
        static int INumber<int>.ClampNative(int value, int min, int max) => value < min ? min : (value > max ? max : value);
        static int INumber<int>.CopySign(int value, int sign) => (int)(sign < 0 ? -(value < 0 ? -value : value) : (value < 0 ? -value : value));
        static int INumber<int>.Max(int x, int y) => x >= y ? x : y;
        static int INumber<int>.MaxNative(int x, int y) => x >= y ? x : y;
        static int INumber<int>.MaxNumber(int x, int y) => x >= y ? x : y;
        static int INumber<int>.Min(int x, int y) => x <= y ? x : y;
        static int INumber<int>.MinNative(int x, int y) => x <= y ? x : y;
        static int INumber<int>.MinNumber(int x, int y) => x <= y ? x : y;
        static int INumber<int>.Sign(int value) => value < 0 ? -1 : (value > 0 ? 1 : 0);

        static int IBinaryNumber<int>.Log2(int value) => (int)BitOperations.Log2((uint)(uint)value);
        static bool IBinaryNumber<int>.IsPow2(int value) => value > 0 && (((ulong)(uint)value & ((ulong)(uint)value - 1UL)) == 0UL);

        int IBinaryInteger<int>.GetByteCount() => 4;
        int IBinaryInteger<int>.GetShortestBitLength() => 32 - (BitOperations.LeadingZeroCount((uint)(uint)this) - (32 - 32));
        bool IBinaryInteger<int>.TryWriteLittleEndian(Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < 4) { bytesWritten = 0; return false; }
            ulong v = (ulong)(uint)this;
            for (int i = 0; i < 4; i++) destination[i] = (byte)(v >> (i * 8));
            bytesWritten = 4;
            return true;
        }
        bool IBinaryInteger<int>.TryWriteBigEndian(Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < 4) { bytesWritten = 0; return false; }
            ulong v = (ulong)(uint)this;
            for (int i = 0; i < 4; i++) destination[4 - 1 - i] = (byte)(v >> (i * 8));
            bytesWritten = 4;
            return true;
        }
        int IBinaryInteger<int>.WriteLittleEndian(Span<byte> destination) { if (!((IBinaryInteger<int>)this).TryWriteLittleEndian(destination, out int n)) throw new ArgumentException(); return n; }
        int IBinaryInteger<int>.WriteLittleEndian(byte[] destination) => ((IBinaryInteger<int>)this).WriteLittleEndian(destination.AsSpan());
        int IBinaryInteger<int>.WriteLittleEndian(byte[] destination, int startIndex) => ((IBinaryInteger<int>)this).WriteLittleEndian(destination.AsSpan(startIndex));
        int IBinaryInteger<int>.WriteBigEndian(Span<byte> destination) { if (!((IBinaryInteger<int>)this).TryWriteBigEndian(destination, out int n)) throw new ArgumentException(); return n; }
        int IBinaryInteger<int>.WriteBigEndian(byte[] destination) => ((IBinaryInteger<int>)this).WriteBigEndian(destination.AsSpan());
        int IBinaryInteger<int>.WriteBigEndian(byte[] destination, int startIndex) => ((IBinaryInteger<int>)this).WriteBigEndian(destination.AsSpan(startIndex));
        static (int Quotient, int Remainder) IBinaryInteger<int>.DivRem(int left, int right) => (unchecked((int)(left / right)), unchecked((int)(left % right)));
        static int IBinaryInteger<int>.LeadingZeroCount(int value) => (int)(BitOperations.LeadingZeroCount((uint)(uint)value) - (32 - 32));
        static int IBinaryInteger<int>.TrailingZeroCount(int value) => (int)(value == 0 ? 32 : BitOperations.TrailingZeroCount((uint)(uint)value));
        static int IBinaryInteger<int>.PopCount(int value) => (int)(BitOperations.PopCount((uint)(uint)value));
        static int IBinaryInteger<int>.Log10(int value) => (int)GenericMathConvert.Log10UInt64((ulong)(uint)value);
        static int IBinaryInteger<int>.RotateLeft(int value, int rotateAmount) => (int)BitOperations.RotateLeft((uint)value, rotateAmount);
        static int IBinaryInteger<int>.RotateRight(int value, int rotateAmount) => (int)BitOperations.RotateRight((uint)value, rotateAmount);
        static bool IBinaryInteger<int>.TryReadLittleEndian(ReadOnlySpan<byte> source, bool isUnsigned, out int value) => TryReadLE(source, isUnsigned, out value);
        static bool IBinaryInteger<int>.TryReadBigEndian(ReadOnlySpan<byte> source, bool isUnsigned, out int value) => TryReadBE(source, isUnsigned, out value);
        static int IBinaryInteger<int>.ReadLittleEndian(ReadOnlySpan<byte> source, bool isUnsigned) { TryReadLE(source, isUnsigned, out var v); return v; }
        static int IBinaryInteger<int>.ReadBigEndian(ReadOnlySpan<byte> source, bool isUnsigned) { TryReadBE(source, isUnsigned, out var v); return v; }
    }
    public partial struct UInt32 : IBinaryInteger<uint>, IMinMaxValue<uint>, IUnsignedNumber<uint>
    {
        private static uint ParseHelper(string s) => uint.Parse(s);
        private static bool TryParseHelper(string? s, out uint result) { return uint.TryParse(s, out result); }
        private static bool TryReadLE(ReadOnlySpan<byte> source, bool isUnsigned, out uint value)
        {
            if (source.Length == 0) { value = 0u; return true; }
            ulong acc = 0;
            int n = source.Length < 4 ? source.Length : 4;
            for (int i = 0; i < n; i++) acc |= (ulong)source[i] << (i * 8);
            if (!isUnsigned && n < 4 && (source[n - 1] & 0x80) != 0)
                for (int i = n; i < 4; i++) acc |= 0xFFUL << (i * 8);
            value = unchecked((uint)acc);
            return true;
        }
        private static bool TryReadBE(ReadOnlySpan<byte> source, bool isUnsigned, out uint value)
        {
            if (source.Length == 0) { value = 0u; return true; }
            ulong acc = 0;
            int n = source.Length < 4 ? source.Length : 4;
            int start = source.Length - n;
            for (int i = 0; i < n; i++) acc = (acc << 8) | source[start + i];
            if (!isUnsigned && n < 4 && (source[0] & 0x80) != 0)
                for (int i = n; i < 4; i++) acc |= 0xFFUL << (i * 8);
            value = unchecked((uint)acc);
            return true;
        }

        static uint IAdditiveIdentity<uint, uint>.AdditiveIdentity => 0u;
        static uint IMultiplicativeIdentity<uint, uint>.MultiplicativeIdentity => 1u;
        static uint INumberBase<uint>.One => 1u;
        static uint INumberBase<uint>.Zero => 0u;
        static int INumberBase<uint>.Radix => 2;
        static uint IBinaryNumber<uint>.AllBitsSet => 0xFFFFFFFFu;
        static uint IMinMaxValue<uint>.MaxValue => uint.MaxValue;
        static uint IMinMaxValue<uint>.MinValue => uint.MinValue;
        

        static uint IAdditionOperators<uint, uint, uint>.operator +(uint left, uint right) => unchecked((uint)(left + right));
        static uint IAdditionOperators<uint, uint, uint>.operator checked +(uint left, uint right) => checked((uint)(left + right));
        static uint ISubtractionOperators<uint, uint, uint>.operator -(uint left, uint right) => unchecked((uint)(left - right));
        static uint ISubtractionOperators<uint, uint, uint>.operator checked -(uint left, uint right) => checked((uint)(left - right));
        static uint IMultiplyOperators<uint, uint, uint>.operator *(uint left, uint right) => unchecked((uint)(left * right));
        static uint IMultiplyOperators<uint, uint, uint>.operator checked *(uint left, uint right) => checked((uint)(left * right));
        static uint IDivisionOperators<uint, uint, uint>.operator /(uint left, uint right) => unchecked((uint)(left / right));
        static uint IDivisionOperators<uint, uint, uint>.operator checked /(uint left, uint right) => checked((uint)(left / right));
        static uint IModulusOperators<uint, uint, uint>.operator %(uint left, uint right) => unchecked((uint)(left % right));
        static uint IIncrementOperators<uint>.operator ++(uint value) => unchecked((uint)(value + 1u));
        static uint IIncrementOperators<uint>.operator checked ++(uint value) => checked((uint)(value + 1u));
        static uint IDecrementOperators<uint>.operator --(uint value) => unchecked((uint)(value - 1u));
        static uint IDecrementOperators<uint>.operator checked --(uint value) => checked((uint)(value - 1u));
        static uint IUnaryPlusOperators<uint, uint>.operator +(uint value) => value;
        static uint IUnaryNegationOperators<uint, uint>.operator -(uint value) => unchecked((uint)(0u - value));
        static uint IUnaryNegationOperators<uint, uint>.operator checked -(uint value) => checked((uint)(0u - value));
        static uint IBitwiseOperators<uint, uint, uint>.operator &(uint left, uint right) => (uint)(left & right);
        static uint IBitwiseOperators<uint, uint, uint>.operator |(uint left, uint right) => (uint)(left | right);
        static uint IBitwiseOperators<uint, uint, uint>.operator ^(uint left, uint right) => (uint)(left ^ right);
        static uint IBitwiseOperators<uint, uint, uint>.operator ~(uint value) => unchecked((uint)(~value));
        static uint IShiftOperators<uint, int, uint>.operator <<(uint value, int shiftAmount) => unchecked((uint)(value << (shiftAmount & (32 - 1))));
        static uint IShiftOperators<uint, int, uint>.operator >>(uint value, int shiftAmount) => unchecked((uint)(value >> (shiftAmount & (32 - 1))));
        static uint IShiftOperators<uint, int, uint>.operator >>>(uint value, int shiftAmount) => unchecked((uint)(((ulong)(uint)value) >> (shiftAmount & (32 - 1))));
        static bool IEqualityOperators<uint, uint, bool>.operator ==(uint left, uint right) => left == right;
        static bool IEqualityOperators<uint, uint, bool>.operator !=(uint left, uint right) => left != right;
        static bool IComparisonOperators<uint, uint, bool>.operator <(uint left, uint right) => left < right;
        static bool IComparisonOperators<uint, uint, bool>.operator <=(uint left, uint right) => left <= right;
        static bool IComparisonOperators<uint, uint, bool>.operator >(uint left, uint right) => left > right;
        static bool IComparisonOperators<uint, uint, bool>.operator >=(uint left, uint right) => left >= right;

        int IComparable.CompareTo(object? obj) { if (obj is null) return 1; if (obj is uint other) return CompareTo(other); throw new ArgumentException(); }
        
        string IFormattable.ToString(string? format, IFormatProvider? formatProvider) => ToString(format, formatProvider);
        bool ISpanFormattable.TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatChars(format.Length > 0 ? ToString(new string(format), provider) : ToString(), destination, out charsWritten);
        bool IUtf8SpanFormattable.TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatUtf8(format.Length > 0 ? ToString(new string(format), provider) : ToString(), utf8Destination, out bytesWritten);

        static uint INumberBase<uint>.Abs(uint value) => value;
        static uint INumberBase<uint>.CreateChecked<TOther>(TOther value) => checked((uint)GenericMathConvert.ToUInt64Checked(value));
        static uint INumberBase<uint>.CreateSaturating<TOther>(TOther value) { double d = GenericMathConvert.ToDouble(value); if (double.IsNaN(d) || d <= 0.0) return 0u; if (d >= (double)uint.MaxValue) return uint.MaxValue; return (uint)d; }
        static uint INumberBase<uint>.CreateTruncating<TOther>(TOther value) => unchecked((uint)GenericMathConvert.ToUInt64Truncating(value));
        static uint INumberBase<uint>.MaxMagnitude(uint x, uint y) => (ulong)x >= (ulong)y ? x : y;
        static uint INumberBase<uint>.MaxMagnitudeNumber(uint x, uint y) => (ulong)x >= (ulong)y ? x : y;
        static uint INumberBase<uint>.MinMagnitude(uint x, uint y) => (ulong)x <= (ulong)y ? x : y;
        static uint INumberBase<uint>.MinMagnitudeNumber(uint x, uint y) => (ulong)x <= (ulong)y ? x : y;
        static uint INumberBase<uint>.MultiplyAddEstimate(uint left, uint right, uint addend) => unchecked((uint)(left * right + addend));
        static bool INumberBase<uint>.IsCanonical(uint value) => true;
        static bool INumberBase<uint>.IsComplexNumber(uint value) => false;
        static bool INumberBase<uint>.IsEvenInteger(uint value) => (value & 1u) == 0u;
        static bool INumberBase<uint>.IsFinite(uint value) => true;
        static bool INumberBase<uint>.IsImaginaryNumber(uint value) => false;
        static bool INumberBase<uint>.IsInfinity(uint value) => false;
        static bool INumberBase<uint>.IsInteger(uint value) => true;
        static bool INumberBase<uint>.IsNaN(uint value) => false;
        static bool INumberBase<uint>.IsNegative(uint value) => false;
        static bool INumberBase<uint>.IsNegativeInfinity(uint value) => false;
        static bool INumberBase<uint>.IsNormal(uint value) => value != 0u;
        static bool INumberBase<uint>.IsOddInteger(uint value) => (value & 1u) != 0u;
        static bool INumberBase<uint>.IsPositive(uint value) => true;
        static bool INumberBase<uint>.IsPositiveInfinity(uint value) => false;
        static bool INumberBase<uint>.IsRealNumber(uint value) => true;
        static bool INumberBase<uint>.IsSubnormal(uint value) => false;
        static bool INumberBase<uint>.IsZero(uint value) => value == 0u;

        static uint INumberBase<uint>.Parse(string s, IFormatProvider? provider) => ParseHelper(s);
        static uint INumberBase<uint>.Parse(string s, NumberStyles style, IFormatProvider? provider) => ParseHelper(s);
        static uint INumberBase<uint>.Parse(ReadOnlySpan<char> s, IFormatProvider? provider) => ParseHelper(new string(s));
        static uint INumberBase<uint>.Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider) => ParseHelper(new string(s));
        static uint INumberBase<uint>.Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider) => ParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static uint INumberBase<uint>.Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider) => ParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static bool INumberBase<uint>.TryParse(string? s, IFormatProvider? provider, out uint result) => TryParseHelper(s, out result);
        static bool INumberBase<uint>.TryParse(string? s, NumberStyles style, IFormatProvider? provider, out uint result) => TryParseHelper(s, out result);
        static bool INumberBase<uint>.TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out uint result) => TryParseHelper(new string(s), out result);
        static bool INumberBase<uint>.TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out uint result) => TryParseHelper(new string(s), out result);
        static bool INumberBase<uint>.TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out uint result) => TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<uint>.TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out uint result) => TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<uint>.TryParsePartial(string? s, IFormatProvider? provider, out uint result, out int charsConsumed) { if (TryParseHelper(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<uint>.TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out uint result, out int charsConsumed) { if (TryParseHelper(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<uint>.TryParsePartial(ReadOnlySpan<char> s, IFormatProvider? provider, out uint result, out int charsConsumed) { if (TryParseHelper(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<uint>.TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out uint result, out int charsConsumed) { if (TryParseHelper(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<uint>.TryParsePartial(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out uint result, out int bytesConsumed) { if (TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }
        static bool INumberBase<uint>.TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out uint result, out int bytesConsumed) { if (TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }

        static uint INumber<uint>.Clamp(uint value, uint min, uint max) => value < min ? min : (value > max ? max : value);
        static uint INumber<uint>.ClampNative(uint value, uint min, uint max) => value < min ? min : (value > max ? max : value);
        static uint INumber<uint>.CopySign(uint value, uint sign) => value;
        static uint INumber<uint>.Max(uint x, uint y) => x >= y ? x : y;
        static uint INumber<uint>.MaxNative(uint x, uint y) => x >= y ? x : y;
        static uint INumber<uint>.MaxNumber(uint x, uint y) => x >= y ? x : y;
        static uint INumber<uint>.Min(uint x, uint y) => x <= y ? x : y;
        static uint INumber<uint>.MinNative(uint x, uint y) => x <= y ? x : y;
        static uint INumber<uint>.MinNumber(uint x, uint y) => x <= y ? x : y;
        static int INumber<uint>.Sign(uint value) => value == 0u ? 0 : 1;

        static uint IBinaryNumber<uint>.Log2(uint value) => (uint)BitOperations.Log2((uint)(uint)value);
        static bool IBinaryNumber<uint>.IsPow2(uint value) => value != 0u && (((ulong)(uint)value & ((ulong)(uint)value - 1UL)) == 0UL);

        int IBinaryInteger<uint>.GetByteCount() => 4;
        int IBinaryInteger<uint>.GetShortestBitLength() => 32 - (BitOperations.LeadingZeroCount((uint)(uint)this) - (32 - 32));
        bool IBinaryInteger<uint>.TryWriteLittleEndian(Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < 4) { bytesWritten = 0; return false; }
            ulong v = (ulong)(uint)this;
            for (int i = 0; i < 4; i++) destination[i] = (byte)(v >> (i * 8));
            bytesWritten = 4;
            return true;
        }
        bool IBinaryInteger<uint>.TryWriteBigEndian(Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < 4) { bytesWritten = 0; return false; }
            ulong v = (ulong)(uint)this;
            for (int i = 0; i < 4; i++) destination[4 - 1 - i] = (byte)(v >> (i * 8));
            bytesWritten = 4;
            return true;
        }
        int IBinaryInteger<uint>.WriteLittleEndian(Span<byte> destination) { if (!((IBinaryInteger<uint>)this).TryWriteLittleEndian(destination, out int n)) throw new ArgumentException(); return n; }
        int IBinaryInteger<uint>.WriteLittleEndian(byte[] destination) => ((IBinaryInteger<uint>)this).WriteLittleEndian(destination.AsSpan());
        int IBinaryInteger<uint>.WriteLittleEndian(byte[] destination, int startIndex) => ((IBinaryInteger<uint>)this).WriteLittleEndian(destination.AsSpan(startIndex));
        int IBinaryInteger<uint>.WriteBigEndian(Span<byte> destination) { if (!((IBinaryInteger<uint>)this).TryWriteBigEndian(destination, out int n)) throw new ArgumentException(); return n; }
        int IBinaryInteger<uint>.WriteBigEndian(byte[] destination) => ((IBinaryInteger<uint>)this).WriteBigEndian(destination.AsSpan());
        int IBinaryInteger<uint>.WriteBigEndian(byte[] destination, int startIndex) => ((IBinaryInteger<uint>)this).WriteBigEndian(destination.AsSpan(startIndex));
        static (uint Quotient, uint Remainder) IBinaryInteger<uint>.DivRem(uint left, uint right) => (unchecked((uint)(left / right)), unchecked((uint)(left % right)));
        static uint IBinaryInteger<uint>.LeadingZeroCount(uint value) => (uint)(BitOperations.LeadingZeroCount((uint)(uint)value) - (32 - 32));
        static uint IBinaryInteger<uint>.TrailingZeroCount(uint value) => (uint)(value == 0u ? 32 : BitOperations.TrailingZeroCount((uint)(uint)value));
        static uint IBinaryInteger<uint>.PopCount(uint value) => (uint)(BitOperations.PopCount((uint)(uint)value));
        static uint IBinaryInteger<uint>.Log10(uint value) => (uint)GenericMathConvert.Log10UInt64((ulong)(uint)value);
        static uint IBinaryInteger<uint>.RotateLeft(uint value, int rotateAmount) => (uint)BitOperations.RotateLeft((uint)value, rotateAmount);
        static uint IBinaryInteger<uint>.RotateRight(uint value, int rotateAmount) => (uint)BitOperations.RotateRight((uint)value, rotateAmount);
        static bool IBinaryInteger<uint>.TryReadLittleEndian(ReadOnlySpan<byte> source, bool isUnsigned, out uint value) => TryReadLE(source, isUnsigned, out value);
        static bool IBinaryInteger<uint>.TryReadBigEndian(ReadOnlySpan<byte> source, bool isUnsigned, out uint value) => TryReadBE(source, isUnsigned, out value);
        static uint IBinaryInteger<uint>.ReadLittleEndian(ReadOnlySpan<byte> source, bool isUnsigned) { TryReadLE(source, isUnsigned, out var v); return v; }
        static uint IBinaryInteger<uint>.ReadBigEndian(ReadOnlySpan<byte> source, bool isUnsigned) { TryReadBE(source, isUnsigned, out var v); return v; }
    }
    public partial struct Int64 : IBinaryInteger<long>, IMinMaxValue<long>, ISignedNumber<long>
    {
        private static long ParseHelper(string s) => long.Parse(s);
        private static bool TryParseHelper(string? s, out long result) { return long.TryParse(s, out result); }
        private static bool TryReadLE(ReadOnlySpan<byte> source, bool isUnsigned, out long value)
        {
            if (source.Length == 0) { value = 0L; return true; }
            ulong acc = 0;
            int n = source.Length < 8 ? source.Length : 8;
            for (int i = 0; i < n; i++) acc |= (ulong)source[i] << (i * 8);
            if (!isUnsigned && n < 8 && (source[n - 1] & 0x80) != 0)
                for (int i = n; i < 8; i++) acc |= 0xFFUL << (i * 8);
            value = unchecked((long)acc);
            return true;
        }
        private static bool TryReadBE(ReadOnlySpan<byte> source, bool isUnsigned, out long value)
        {
            if (source.Length == 0) { value = 0L; return true; }
            ulong acc = 0;
            int n = source.Length < 8 ? source.Length : 8;
            int start = source.Length - n;
            for (int i = 0; i < n; i++) acc = (acc << 8) | source[start + i];
            if (!isUnsigned && n < 8 && (source[0] & 0x80) != 0)
                for (int i = n; i < 8; i++) acc |= 0xFFUL << (i * 8);
            value = unchecked((long)acc);
            return true;
        }

        static long IAdditiveIdentity<long, long>.AdditiveIdentity => 0L;
        static long IMultiplicativeIdentity<long, long>.MultiplicativeIdentity => 1L;
        static long INumberBase<long>.One => 1L;
        static long INumberBase<long>.Zero => 0L;
        static int INumberBase<long>.Radix => 2;
        static long IBinaryNumber<long>.AllBitsSet => -1L;
        static long IMinMaxValue<long>.MaxValue => long.MaxValue;
        static long IMinMaxValue<long>.MinValue => long.MinValue;
        static long ISignedNumber<long>.NegativeOne => (long)(-1);

        static long IAdditionOperators<long, long, long>.operator +(long left, long right) => unchecked((long)(left + right));
        static long IAdditionOperators<long, long, long>.operator checked +(long left, long right) => checked((long)(left + right));
        static long ISubtractionOperators<long, long, long>.operator -(long left, long right) => unchecked((long)(left - right));
        static long ISubtractionOperators<long, long, long>.operator checked -(long left, long right) => checked((long)(left - right));
        static long IMultiplyOperators<long, long, long>.operator *(long left, long right) => unchecked((long)(left * right));
        static long IMultiplyOperators<long, long, long>.operator checked *(long left, long right) => checked((long)(left * right));
        static long IDivisionOperators<long, long, long>.operator /(long left, long right) => unchecked((long)(left / right));
        static long IDivisionOperators<long, long, long>.operator checked /(long left, long right) => checked((long)(left / right));
        static long IModulusOperators<long, long, long>.operator %(long left, long right) => unchecked((long)(left % right));
        static long IIncrementOperators<long>.operator ++(long value) => unchecked((long)(value + 1L));
        static long IIncrementOperators<long>.operator checked ++(long value) => checked((long)(value + 1L));
        static long IDecrementOperators<long>.operator --(long value) => unchecked((long)(value - 1L));
        static long IDecrementOperators<long>.operator checked --(long value) => checked((long)(value - 1L));
        static long IUnaryPlusOperators<long, long>.operator +(long value) => value;
        static long IUnaryNegationOperators<long, long>.operator -(long value) => unchecked((long)(0L - value));
        static long IUnaryNegationOperators<long, long>.operator checked -(long value) => checked((long)(0L - value));
        static long IBitwiseOperators<long, long, long>.operator &(long left, long right) => (long)(left & right);
        static long IBitwiseOperators<long, long, long>.operator |(long left, long right) => (long)(left | right);
        static long IBitwiseOperators<long, long, long>.operator ^(long left, long right) => (long)(left ^ right);
        static long IBitwiseOperators<long, long, long>.operator ~(long value) => unchecked((long)(~value));
        static long IShiftOperators<long, int, long>.operator <<(long value, int shiftAmount) => unchecked((long)(value << (shiftAmount & (64 - 1))));
        static long IShiftOperators<long, int, long>.operator >>(long value, int shiftAmount) => unchecked((long)(value >> (shiftAmount & (64 - 1))));
        static long IShiftOperators<long, int, long>.operator >>>(long value, int shiftAmount) => unchecked((long)(((ulong)value) >> (shiftAmount & (64 - 1))));
        static bool IEqualityOperators<long, long, bool>.operator ==(long left, long right) => left == right;
        static bool IEqualityOperators<long, long, bool>.operator !=(long left, long right) => left != right;
        static bool IComparisonOperators<long, long, bool>.operator <(long left, long right) => left < right;
        static bool IComparisonOperators<long, long, bool>.operator <=(long left, long right) => left <= right;
        static bool IComparisonOperators<long, long, bool>.operator >(long left, long right) => left > right;
        static bool IComparisonOperators<long, long, bool>.operator >=(long left, long right) => left >= right;

        int IComparable.CompareTo(object? obj) { if (obj is null) return 1; if (obj is long other) return CompareTo(other); throw new ArgumentException(); }
        
        string IFormattable.ToString(string? format, IFormatProvider? formatProvider) => ToString(format, formatProvider);
        bool ISpanFormattable.TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatChars(format.Length > 0 ? ToString(new string(format), provider) : ToString(), destination, out charsWritten);
        bool IUtf8SpanFormattable.TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatUtf8(format.Length > 0 ? ToString(new string(format), provider) : ToString(), utf8Destination, out bytesWritten);

        static long INumberBase<long>.Abs(long value) => value < 0L ? checked((long)(-value)) : value;
        static long INumberBase<long>.CreateChecked<TOther>(TOther value) => checked((long)GenericMathConvert.ToInt64Checked(value));
        static long INumberBase<long>.CreateSaturating<TOther>(TOther value) { double d = GenericMathConvert.ToDouble(value); if (double.IsNaN(d)) return 0L; if (d >= (double)long.MaxValue) return long.MaxValue; if (d <= (double)long.MinValue) return long.MinValue; return (long)d; }
        static long INumberBase<long>.CreateTruncating<TOther>(TOther value) => unchecked((long)GenericMathConvert.ToInt64Truncating(value));
        static long INumberBase<long>.MaxMagnitude(long x, long y) => (x < 0L ? -(long)x : (long)x) >= (y < 0L ? -(long)y : (long)y) ? x : y;
        static long INumberBase<long>.MaxMagnitudeNumber(long x, long y) => (x < 0L ? -(long)x : (long)x) >= (y < 0L ? -(long)y : (long)y) ? x : y;
        static long INumberBase<long>.MinMagnitude(long x, long y) => (x < 0L ? -(long)x : (long)x) <= (y < 0L ? -(long)y : (long)y) ? x : y;
        static long INumberBase<long>.MinMagnitudeNumber(long x, long y) => (x < 0L ? -(long)x : (long)x) <= (y < 0L ? -(long)y : (long)y) ? x : y;
        static long INumberBase<long>.MultiplyAddEstimate(long left, long right, long addend) => unchecked((long)(left * right + addend));
        static bool INumberBase<long>.IsCanonical(long value) => true;
        static bool INumberBase<long>.IsComplexNumber(long value) => false;
        static bool INumberBase<long>.IsEvenInteger(long value) => (value & 1L) == 0L;
        static bool INumberBase<long>.IsFinite(long value) => true;
        static bool INumberBase<long>.IsImaginaryNumber(long value) => false;
        static bool INumberBase<long>.IsInfinity(long value) => false;
        static bool INumberBase<long>.IsInteger(long value) => true;
        static bool INumberBase<long>.IsNaN(long value) => false;
        static bool INumberBase<long>.IsNegative(long value) => value < 0L;
        static bool INumberBase<long>.IsNegativeInfinity(long value) => false;
        static bool INumberBase<long>.IsNormal(long value) => value != 0L;
        static bool INumberBase<long>.IsOddInteger(long value) => (value & 1L) != 0L;
        static bool INumberBase<long>.IsPositive(long value) => value >= 0L;
        static bool INumberBase<long>.IsPositiveInfinity(long value) => false;
        static bool INumberBase<long>.IsRealNumber(long value) => true;
        static bool INumberBase<long>.IsSubnormal(long value) => false;
        static bool INumberBase<long>.IsZero(long value) => value == 0L;

        static long INumberBase<long>.Parse(string s, IFormatProvider? provider) => ParseHelper(s);
        static long INumberBase<long>.Parse(string s, NumberStyles style, IFormatProvider? provider) => ParseHelper(s);
        static long INumberBase<long>.Parse(ReadOnlySpan<char> s, IFormatProvider? provider) => ParseHelper(new string(s));
        static long INumberBase<long>.Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider) => ParseHelper(new string(s));
        static long INumberBase<long>.Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider) => ParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static long INumberBase<long>.Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider) => ParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static bool INumberBase<long>.TryParse(string? s, IFormatProvider? provider, out long result) => TryParseHelper(s, out result);
        static bool INumberBase<long>.TryParse(string? s, NumberStyles style, IFormatProvider? provider, out long result) => TryParseHelper(s, out result);
        static bool INumberBase<long>.TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out long result) => TryParseHelper(new string(s), out result);
        static bool INumberBase<long>.TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out long result) => TryParseHelper(new string(s), out result);
        static bool INumberBase<long>.TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out long result) => TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<long>.TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out long result) => TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<long>.TryParsePartial(string? s, IFormatProvider? provider, out long result, out int charsConsumed) { if (TryParseHelper(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<long>.TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out long result, out int charsConsumed) { if (TryParseHelper(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<long>.TryParsePartial(ReadOnlySpan<char> s, IFormatProvider? provider, out long result, out int charsConsumed) { if (TryParseHelper(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<long>.TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out long result, out int charsConsumed) { if (TryParseHelper(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<long>.TryParsePartial(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out long result, out int bytesConsumed) { if (TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }
        static bool INumberBase<long>.TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out long result, out int bytesConsumed) { if (TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }

        static long INumber<long>.Clamp(long value, long min, long max) => value < min ? min : (value > max ? max : value);
        static long INumber<long>.ClampNative(long value, long min, long max) => value < min ? min : (value > max ? max : value);
        static long INumber<long>.CopySign(long value, long sign) => (long)(sign < 0L ? -(value < 0L ? -value : value) : (value < 0L ? -value : value));
        static long INumber<long>.Max(long x, long y) => x >= y ? x : y;
        static long INumber<long>.MaxNative(long x, long y) => x >= y ? x : y;
        static long INumber<long>.MaxNumber(long x, long y) => x >= y ? x : y;
        static long INumber<long>.Min(long x, long y) => x <= y ? x : y;
        static long INumber<long>.MinNative(long x, long y) => x <= y ? x : y;
        static long INumber<long>.MinNumber(long x, long y) => x <= y ? x : y;
        static int INumber<long>.Sign(long value) => value < 0L ? -1 : (value > 0L ? 1 : 0);

        static long IBinaryNumber<long>.Log2(long value) => (long)BitOperations.Log2((ulong)value);
        static bool IBinaryNumber<long>.IsPow2(long value) => value > 0L && (((ulong)value & ((ulong)value - 1UL)) == 0UL);

        int IBinaryInteger<long>.GetByteCount() => 8;
        int IBinaryInteger<long>.GetShortestBitLength() => 64 - (BitOperations.LeadingZeroCount((ulong)this));
        bool IBinaryInteger<long>.TryWriteLittleEndian(Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < 8) { bytesWritten = 0; return false; }
            ulong v = (ulong)this;
            for (int i = 0; i < 8; i++) destination[i] = (byte)(v >> (i * 8));
            bytesWritten = 8;
            return true;
        }
        bool IBinaryInteger<long>.TryWriteBigEndian(Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < 8) { bytesWritten = 0; return false; }
            ulong v = (ulong)this;
            for (int i = 0; i < 8; i++) destination[8 - 1 - i] = (byte)(v >> (i * 8));
            bytesWritten = 8;
            return true;
        }
        int IBinaryInteger<long>.WriteLittleEndian(Span<byte> destination) { if (!((IBinaryInteger<long>)this).TryWriteLittleEndian(destination, out int n)) throw new ArgumentException(); return n; }
        int IBinaryInteger<long>.WriteLittleEndian(byte[] destination) => ((IBinaryInteger<long>)this).WriteLittleEndian(destination.AsSpan());
        int IBinaryInteger<long>.WriteLittleEndian(byte[] destination, int startIndex) => ((IBinaryInteger<long>)this).WriteLittleEndian(destination.AsSpan(startIndex));
        int IBinaryInteger<long>.WriteBigEndian(Span<byte> destination) { if (!((IBinaryInteger<long>)this).TryWriteBigEndian(destination, out int n)) throw new ArgumentException(); return n; }
        int IBinaryInteger<long>.WriteBigEndian(byte[] destination) => ((IBinaryInteger<long>)this).WriteBigEndian(destination.AsSpan());
        int IBinaryInteger<long>.WriteBigEndian(byte[] destination, int startIndex) => ((IBinaryInteger<long>)this).WriteBigEndian(destination.AsSpan(startIndex));
        static (long Quotient, long Remainder) IBinaryInteger<long>.DivRem(long left, long right) => (unchecked((long)(left / right)), unchecked((long)(left % right)));
        static long IBinaryInteger<long>.LeadingZeroCount(long value) => (long)(BitOperations.LeadingZeroCount((ulong)value));
        static long IBinaryInteger<long>.TrailingZeroCount(long value) => (long)(BitOperations.TrailingZeroCount((ulong)value));
        static long IBinaryInteger<long>.PopCount(long value) => (long)(BitOperations.PopCount((ulong)value));
        static long IBinaryInteger<long>.Log10(long value) => (long)GenericMathConvert.Log10UInt64((ulong)value);
        static long IBinaryInteger<long>.RotateLeft(long value, int rotateAmount) => (long)BitOperations.RotateLeft((ulong)value, rotateAmount);
        static long IBinaryInteger<long>.RotateRight(long value, int rotateAmount) => (long)BitOperations.RotateRight((ulong)value, rotateAmount);
        static bool IBinaryInteger<long>.TryReadLittleEndian(ReadOnlySpan<byte> source, bool isUnsigned, out long value) => TryReadLE(source, isUnsigned, out value);
        static bool IBinaryInteger<long>.TryReadBigEndian(ReadOnlySpan<byte> source, bool isUnsigned, out long value) => TryReadBE(source, isUnsigned, out value);
        static long IBinaryInteger<long>.ReadLittleEndian(ReadOnlySpan<byte> source, bool isUnsigned) { TryReadLE(source, isUnsigned, out var v); return v; }
        static long IBinaryInteger<long>.ReadBigEndian(ReadOnlySpan<byte> source, bool isUnsigned) { TryReadBE(source, isUnsigned, out var v); return v; }
    }
    public partial struct UInt64 : IBinaryInteger<ulong>, IMinMaxValue<ulong>, IUnsignedNumber<ulong>
    {
        private static ulong ParseHelper(string s) => ulong.Parse(s);
        private static bool TryParseHelper(string? s, out ulong result) { return ulong.TryParse(s, out result); }
        private static bool TryReadLE(ReadOnlySpan<byte> source, bool isUnsigned, out ulong value)
        {
            if (source.Length == 0) { value = 0UL; return true; }
            ulong acc = 0;
            int n = source.Length < 8 ? source.Length : 8;
            for (int i = 0; i < n; i++) acc |= (ulong)source[i] << (i * 8);
            if (!isUnsigned && n < 8 && (source[n - 1] & 0x80) != 0)
                for (int i = n; i < 8; i++) acc |= 0xFFUL << (i * 8);
            value = unchecked((ulong)acc);
            return true;
        }
        private static bool TryReadBE(ReadOnlySpan<byte> source, bool isUnsigned, out ulong value)
        {
            if (source.Length == 0) { value = 0UL; return true; }
            ulong acc = 0;
            int n = source.Length < 8 ? source.Length : 8;
            int start = source.Length - n;
            for (int i = 0; i < n; i++) acc = (acc << 8) | source[start + i];
            if (!isUnsigned && n < 8 && (source[0] & 0x80) != 0)
                for (int i = n; i < 8; i++) acc |= 0xFFUL << (i * 8);
            value = unchecked((ulong)acc);
            return true;
        }

        static ulong IAdditiveIdentity<ulong, ulong>.AdditiveIdentity => 0UL;
        static ulong IMultiplicativeIdentity<ulong, ulong>.MultiplicativeIdentity => 1UL;
        static ulong INumberBase<ulong>.One => 1UL;
        static ulong INumberBase<ulong>.Zero => 0UL;
        static int INumberBase<ulong>.Radix => 2;
        static ulong IBinaryNumber<ulong>.AllBitsSet => 0xFFFFFFFFFFFFFFFFUL;
        static ulong IMinMaxValue<ulong>.MaxValue => ulong.MaxValue;
        static ulong IMinMaxValue<ulong>.MinValue => ulong.MinValue;
        

        static ulong IAdditionOperators<ulong, ulong, ulong>.operator +(ulong left, ulong right) => unchecked((ulong)(left + right));
        static ulong IAdditionOperators<ulong, ulong, ulong>.operator checked +(ulong left, ulong right) => checked((ulong)(left + right));
        static ulong ISubtractionOperators<ulong, ulong, ulong>.operator -(ulong left, ulong right) => unchecked((ulong)(left - right));
        static ulong ISubtractionOperators<ulong, ulong, ulong>.operator checked -(ulong left, ulong right) => checked((ulong)(left - right));
        static ulong IMultiplyOperators<ulong, ulong, ulong>.operator *(ulong left, ulong right) => unchecked((ulong)(left * right));
        static ulong IMultiplyOperators<ulong, ulong, ulong>.operator checked *(ulong left, ulong right) => checked((ulong)(left * right));
        static ulong IDivisionOperators<ulong, ulong, ulong>.operator /(ulong left, ulong right) => unchecked((ulong)(left / right));
        static ulong IDivisionOperators<ulong, ulong, ulong>.operator checked /(ulong left, ulong right) => checked((ulong)(left / right));
        static ulong IModulusOperators<ulong, ulong, ulong>.operator %(ulong left, ulong right) => unchecked((ulong)(left % right));
        static ulong IIncrementOperators<ulong>.operator ++(ulong value) => unchecked((ulong)(value + 1UL));
        static ulong IIncrementOperators<ulong>.operator checked ++(ulong value) => checked((ulong)(value + 1UL));
        static ulong IDecrementOperators<ulong>.operator --(ulong value) => unchecked((ulong)(value - 1UL));
        static ulong IDecrementOperators<ulong>.operator checked --(ulong value) => checked((ulong)(value - 1UL));
        static ulong IUnaryPlusOperators<ulong, ulong>.operator +(ulong value) => value;
        static ulong IUnaryNegationOperators<ulong, ulong>.operator -(ulong value) => unchecked((ulong)(0UL - value));
        static ulong IUnaryNegationOperators<ulong, ulong>.operator checked -(ulong value) => checked((ulong)(0UL - value));
        static ulong IBitwiseOperators<ulong, ulong, ulong>.operator &(ulong left, ulong right) => (ulong)(left & right);
        static ulong IBitwiseOperators<ulong, ulong, ulong>.operator |(ulong left, ulong right) => (ulong)(left | right);
        static ulong IBitwiseOperators<ulong, ulong, ulong>.operator ^(ulong left, ulong right) => (ulong)(left ^ right);
        static ulong IBitwiseOperators<ulong, ulong, ulong>.operator ~(ulong value) => unchecked((ulong)(~value));
        static ulong IShiftOperators<ulong, int, ulong>.operator <<(ulong value, int shiftAmount) => unchecked((ulong)(value << (shiftAmount & (64 - 1))));
        static ulong IShiftOperators<ulong, int, ulong>.operator >>(ulong value, int shiftAmount) => unchecked((ulong)(value >> (shiftAmount & (64 - 1))));
        static ulong IShiftOperators<ulong, int, ulong>.operator >>>(ulong value, int shiftAmount) => unchecked((ulong)(((ulong)value) >> (shiftAmount & (64 - 1))));
        static bool IEqualityOperators<ulong, ulong, bool>.operator ==(ulong left, ulong right) => left == right;
        static bool IEqualityOperators<ulong, ulong, bool>.operator !=(ulong left, ulong right) => left != right;
        static bool IComparisonOperators<ulong, ulong, bool>.operator <(ulong left, ulong right) => left < right;
        static bool IComparisonOperators<ulong, ulong, bool>.operator <=(ulong left, ulong right) => left <= right;
        static bool IComparisonOperators<ulong, ulong, bool>.operator >(ulong left, ulong right) => left > right;
        static bool IComparisonOperators<ulong, ulong, bool>.operator >=(ulong left, ulong right) => left >= right;

        int IComparable.CompareTo(object? obj) { if (obj is null) return 1; if (obj is ulong other) return CompareTo(other); throw new ArgumentException(); }
        
        string IFormattable.ToString(string? format, IFormatProvider? formatProvider) => ToString(format, formatProvider);
        bool ISpanFormattable.TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatChars(format.Length > 0 ? ToString(new string(format), provider) : ToString(), destination, out charsWritten);
        bool IUtf8SpanFormattable.TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatUtf8(format.Length > 0 ? ToString(new string(format), provider) : ToString(), utf8Destination, out bytesWritten);

        static ulong INumberBase<ulong>.Abs(ulong value) => value;
        static ulong INumberBase<ulong>.CreateChecked<TOther>(TOther value) => checked((ulong)GenericMathConvert.ToUInt64Checked(value));
        static ulong INumberBase<ulong>.CreateSaturating<TOther>(TOther value) { double d = GenericMathConvert.ToDouble(value); if (double.IsNaN(d) || d <= 0.0) return 0UL; if (d >= (double)ulong.MaxValue) return ulong.MaxValue; return (ulong)d; }
        static ulong INumberBase<ulong>.CreateTruncating<TOther>(TOther value) => unchecked((ulong)GenericMathConvert.ToUInt64Truncating(value));
        static ulong INumberBase<ulong>.MaxMagnitude(ulong x, ulong y) => (ulong)x >= (ulong)y ? x : y;
        static ulong INumberBase<ulong>.MaxMagnitudeNumber(ulong x, ulong y) => (ulong)x >= (ulong)y ? x : y;
        static ulong INumberBase<ulong>.MinMagnitude(ulong x, ulong y) => (ulong)x <= (ulong)y ? x : y;
        static ulong INumberBase<ulong>.MinMagnitudeNumber(ulong x, ulong y) => (ulong)x <= (ulong)y ? x : y;
        static ulong INumberBase<ulong>.MultiplyAddEstimate(ulong left, ulong right, ulong addend) => unchecked((ulong)(left * right + addend));
        static bool INumberBase<ulong>.IsCanonical(ulong value) => true;
        static bool INumberBase<ulong>.IsComplexNumber(ulong value) => false;
        static bool INumberBase<ulong>.IsEvenInteger(ulong value) => (value & 1UL) == 0UL;
        static bool INumberBase<ulong>.IsFinite(ulong value) => true;
        static bool INumberBase<ulong>.IsImaginaryNumber(ulong value) => false;
        static bool INumberBase<ulong>.IsInfinity(ulong value) => false;
        static bool INumberBase<ulong>.IsInteger(ulong value) => true;
        static bool INumberBase<ulong>.IsNaN(ulong value) => false;
        static bool INumberBase<ulong>.IsNegative(ulong value) => false;
        static bool INumberBase<ulong>.IsNegativeInfinity(ulong value) => false;
        static bool INumberBase<ulong>.IsNormal(ulong value) => value != 0UL;
        static bool INumberBase<ulong>.IsOddInteger(ulong value) => (value & 1UL) != 0UL;
        static bool INumberBase<ulong>.IsPositive(ulong value) => true;
        static bool INumberBase<ulong>.IsPositiveInfinity(ulong value) => false;
        static bool INumberBase<ulong>.IsRealNumber(ulong value) => true;
        static bool INumberBase<ulong>.IsSubnormal(ulong value) => false;
        static bool INumberBase<ulong>.IsZero(ulong value) => value == 0UL;

        static ulong INumberBase<ulong>.Parse(string s, IFormatProvider? provider) => ParseHelper(s);
        static ulong INumberBase<ulong>.Parse(string s, NumberStyles style, IFormatProvider? provider) => ParseHelper(s);
        static ulong INumberBase<ulong>.Parse(ReadOnlySpan<char> s, IFormatProvider? provider) => ParseHelper(new string(s));
        static ulong INumberBase<ulong>.Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider) => ParseHelper(new string(s));
        static ulong INumberBase<ulong>.Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider) => ParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static ulong INumberBase<ulong>.Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider) => ParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static bool INumberBase<ulong>.TryParse(string? s, IFormatProvider? provider, out ulong result) => TryParseHelper(s, out result);
        static bool INumberBase<ulong>.TryParse(string? s, NumberStyles style, IFormatProvider? provider, out ulong result) => TryParseHelper(s, out result);
        static bool INumberBase<ulong>.TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out ulong result) => TryParseHelper(new string(s), out result);
        static bool INumberBase<ulong>.TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out ulong result) => TryParseHelper(new string(s), out result);
        static bool INumberBase<ulong>.TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out ulong result) => TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<ulong>.TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out ulong result) => TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<ulong>.TryParsePartial(string? s, IFormatProvider? provider, out ulong result, out int charsConsumed) { if (TryParseHelper(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<ulong>.TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out ulong result, out int charsConsumed) { if (TryParseHelper(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<ulong>.TryParsePartial(ReadOnlySpan<char> s, IFormatProvider? provider, out ulong result, out int charsConsumed) { if (TryParseHelper(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<ulong>.TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out ulong result, out int charsConsumed) { if (TryParseHelper(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<ulong>.TryParsePartial(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out ulong result, out int bytesConsumed) { if (TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }
        static bool INumberBase<ulong>.TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out ulong result, out int bytesConsumed) { if (TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }

        static ulong INumber<ulong>.Clamp(ulong value, ulong min, ulong max) => value < min ? min : (value > max ? max : value);
        static ulong INumber<ulong>.ClampNative(ulong value, ulong min, ulong max) => value < min ? min : (value > max ? max : value);
        static ulong INumber<ulong>.CopySign(ulong value, ulong sign) => value;
        static ulong INumber<ulong>.Max(ulong x, ulong y) => x >= y ? x : y;
        static ulong INumber<ulong>.MaxNative(ulong x, ulong y) => x >= y ? x : y;
        static ulong INumber<ulong>.MaxNumber(ulong x, ulong y) => x >= y ? x : y;
        static ulong INumber<ulong>.Min(ulong x, ulong y) => x <= y ? x : y;
        static ulong INumber<ulong>.MinNative(ulong x, ulong y) => x <= y ? x : y;
        static ulong INumber<ulong>.MinNumber(ulong x, ulong y) => x <= y ? x : y;
        static int INumber<ulong>.Sign(ulong value) => value == 0UL ? 0 : 1;

        static ulong IBinaryNumber<ulong>.Log2(ulong value) => (ulong)BitOperations.Log2((ulong)value);
        static bool IBinaryNumber<ulong>.IsPow2(ulong value) => value != 0UL && (((ulong)value & ((ulong)value - 1UL)) == 0UL);

        int IBinaryInteger<ulong>.GetByteCount() => 8;
        int IBinaryInteger<ulong>.GetShortestBitLength() => 64 - (BitOperations.LeadingZeroCount((ulong)this));
        bool IBinaryInteger<ulong>.TryWriteLittleEndian(Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < 8) { bytesWritten = 0; return false; }
            ulong v = (ulong)this;
            for (int i = 0; i < 8; i++) destination[i] = (byte)(v >> (i * 8));
            bytesWritten = 8;
            return true;
        }
        bool IBinaryInteger<ulong>.TryWriteBigEndian(Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < 8) { bytesWritten = 0; return false; }
            ulong v = (ulong)this;
            for (int i = 0; i < 8; i++) destination[8 - 1 - i] = (byte)(v >> (i * 8));
            bytesWritten = 8;
            return true;
        }
        int IBinaryInteger<ulong>.WriteLittleEndian(Span<byte> destination) { if (!((IBinaryInteger<ulong>)this).TryWriteLittleEndian(destination, out int n)) throw new ArgumentException(); return n; }
        int IBinaryInteger<ulong>.WriteLittleEndian(byte[] destination) => ((IBinaryInteger<ulong>)this).WriteLittleEndian(destination.AsSpan());
        int IBinaryInteger<ulong>.WriteLittleEndian(byte[] destination, int startIndex) => ((IBinaryInteger<ulong>)this).WriteLittleEndian(destination.AsSpan(startIndex));
        int IBinaryInteger<ulong>.WriteBigEndian(Span<byte> destination) { if (!((IBinaryInteger<ulong>)this).TryWriteBigEndian(destination, out int n)) throw new ArgumentException(); return n; }
        int IBinaryInteger<ulong>.WriteBigEndian(byte[] destination) => ((IBinaryInteger<ulong>)this).WriteBigEndian(destination.AsSpan());
        int IBinaryInteger<ulong>.WriteBigEndian(byte[] destination, int startIndex) => ((IBinaryInteger<ulong>)this).WriteBigEndian(destination.AsSpan(startIndex));
        static (ulong Quotient, ulong Remainder) IBinaryInteger<ulong>.DivRem(ulong left, ulong right) => (unchecked((ulong)(left / right)), unchecked((ulong)(left % right)));
        static ulong IBinaryInteger<ulong>.LeadingZeroCount(ulong value) => (ulong)(BitOperations.LeadingZeroCount((ulong)value));
        static ulong IBinaryInteger<ulong>.TrailingZeroCount(ulong value) => (ulong)(BitOperations.TrailingZeroCount((ulong)value));
        static ulong IBinaryInteger<ulong>.PopCount(ulong value) => (ulong)(BitOperations.PopCount((ulong)value));
        static ulong IBinaryInteger<ulong>.Log10(ulong value) => (ulong)GenericMathConvert.Log10UInt64((ulong)value);
        static ulong IBinaryInteger<ulong>.RotateLeft(ulong value, int rotateAmount) => (ulong)BitOperations.RotateLeft((ulong)value, rotateAmount);
        static ulong IBinaryInteger<ulong>.RotateRight(ulong value, int rotateAmount) => (ulong)BitOperations.RotateRight((ulong)value, rotateAmount);
        static bool IBinaryInteger<ulong>.TryReadLittleEndian(ReadOnlySpan<byte> source, bool isUnsigned, out ulong value) => TryReadLE(source, isUnsigned, out value);
        static bool IBinaryInteger<ulong>.TryReadBigEndian(ReadOnlySpan<byte> source, bool isUnsigned, out ulong value) => TryReadBE(source, isUnsigned, out value);
        static ulong IBinaryInteger<ulong>.ReadLittleEndian(ReadOnlySpan<byte> source, bool isUnsigned) { TryReadLE(source, isUnsigned, out var v); return v; }
        static ulong IBinaryInteger<ulong>.ReadBigEndian(ReadOnlySpan<byte> source, bool isUnsigned) { TryReadBE(source, isUnsigned, out var v); return v; }
    }
    public partial struct IntPtr : IBinaryInteger<nint>, IMinMaxValue<nint>, ISignedNumber<nint>
    {
        private static nint ParseHelper(string s) => (nint)long.Parse(s);
        private static bool TryParseHelper(string? s, out nint result) { if (long.TryParse(s, out long tmp)) { result = (nint)tmp; return true; } result = 0; return false; }
        private static bool TryReadLE(ReadOnlySpan<byte> source, bool isUnsigned, out nint value)
        {
            if (source.Length == 0) { value = (nint)0; return true; }
            ulong acc = 0;
            int n = source.Length < 8 ? source.Length : 8;
            for (int i = 0; i < n; i++) acc |= (ulong)source[i] << (i * 8);
            if (!isUnsigned && n < 8 && (source[n - 1] & 0x80) != 0)
                for (int i = n; i < 8; i++) acc |= 0xFFUL << (i * 8);
            value = unchecked((nint)acc);
            return true;
        }
        private static bool TryReadBE(ReadOnlySpan<byte> source, bool isUnsigned, out nint value)
        {
            if (source.Length == 0) { value = (nint)0; return true; }
            ulong acc = 0;
            int n = source.Length < 8 ? source.Length : 8;
            int start = source.Length - n;
            for (int i = 0; i < n; i++) acc = (acc << 8) | source[start + i];
            if (!isUnsigned && n < 8 && (source[0] & 0x80) != 0)
                for (int i = n; i < 8; i++) acc |= 0xFFUL << (i * 8);
            value = unchecked((nint)acc);
            return true;
        }

        static nint IAdditiveIdentity<nint, nint>.AdditiveIdentity => (nint)0;
        static nint IMultiplicativeIdentity<nint, nint>.MultiplicativeIdentity => (nint)1;
        static nint INumberBase<nint>.One => (nint)1;
        static nint INumberBase<nint>.Zero => (nint)0;
        static int INumberBase<nint>.Radix => 2;
        static nint IBinaryNumber<nint>.AllBitsSet => (nint)(-1L);
        static nint IMinMaxValue<nint>.MaxValue => unchecked((nint)long.MaxValue);
        static nint IMinMaxValue<nint>.MinValue => unchecked((nint)long.MinValue);
        static nint ISignedNumber<nint>.NegativeOne => (nint)(-1);

        static nint IAdditionOperators<nint, nint, nint>.operator +(nint left, nint right) => unchecked((nint)(left + right));
        static nint IAdditionOperators<nint, nint, nint>.operator checked +(nint left, nint right) => checked((nint)(left + right));
        static nint ISubtractionOperators<nint, nint, nint>.operator -(nint left, nint right) => unchecked((nint)(left - right));
        static nint ISubtractionOperators<nint, nint, nint>.operator checked -(nint left, nint right) => checked((nint)(left - right));
        static nint IMultiplyOperators<nint, nint, nint>.operator *(nint left, nint right) => unchecked((nint)(left * right));
        static nint IMultiplyOperators<nint, nint, nint>.operator checked *(nint left, nint right) => checked((nint)(left * right));
        static nint IDivisionOperators<nint, nint, nint>.operator /(nint left, nint right) => unchecked((nint)(left / right));
        static nint IDivisionOperators<nint, nint, nint>.operator checked /(nint left, nint right) => checked((nint)(left / right));
        static nint IModulusOperators<nint, nint, nint>.operator %(nint left, nint right) => unchecked((nint)(left % right));
        static nint IIncrementOperators<nint>.operator ++(nint value) => unchecked((nint)(value + (nint)1));
        static nint IIncrementOperators<nint>.operator checked ++(nint value) => checked((nint)(value + (nint)1));
        static nint IDecrementOperators<nint>.operator --(nint value) => unchecked((nint)(value - (nint)1));
        static nint IDecrementOperators<nint>.operator checked --(nint value) => checked((nint)(value - (nint)1));
        static nint IUnaryPlusOperators<nint, nint>.operator +(nint value) => value;
        static nint IUnaryNegationOperators<nint, nint>.operator -(nint value) => unchecked((nint)((nint)0 - value));
        static nint IUnaryNegationOperators<nint, nint>.operator checked -(nint value) => checked((nint)((nint)0 - value));
        static nint IBitwiseOperators<nint, nint, nint>.operator &(nint left, nint right) => (nint)(left & right);
        static nint IBitwiseOperators<nint, nint, nint>.operator |(nint left, nint right) => (nint)(left | right);
        static nint IBitwiseOperators<nint, nint, nint>.operator ^(nint left, nint right) => (nint)(left ^ right);
        static nint IBitwiseOperators<nint, nint, nint>.operator ~(nint value) => unchecked((nint)(~value));
        static nint IShiftOperators<nint, int, nint>.operator <<(nint value, int shiftAmount) => unchecked((nint)(value << (shiftAmount & (64 - 1))));
        static nint IShiftOperators<nint, int, nint>.operator >>(nint value, int shiftAmount) => unchecked((nint)(value >> (shiftAmount & (64 - 1))));
        static nint IShiftOperators<nint, int, nint>.operator >>>(nint value, int shiftAmount) => unchecked((nint)(((ulong)value) >> (shiftAmount & (64 - 1))));
        static bool IEqualityOperators<nint, nint, bool>.operator ==(nint left, nint right) => left == right;
        static bool IEqualityOperators<nint, nint, bool>.operator !=(nint left, nint right) => left != right;
        static bool IComparisonOperators<nint, nint, bool>.operator <(nint left, nint right) => left < right;
        static bool IComparisonOperators<nint, nint, bool>.operator <=(nint left, nint right) => left <= right;
        static bool IComparisonOperators<nint, nint, bool>.operator >(nint left, nint right) => left > right;
        static bool IComparisonOperators<nint, nint, bool>.operator >=(nint left, nint right) => left >= right;

        int IComparable.CompareTo(object? obj) { if (obj is null) return 1; if (obj is nint other) return ((long)this).CompareTo((long)other); throw new ArgumentException(); }
        int IComparable<nint>.CompareTo(nint other) => ((long)this).CompareTo((long)other);
        string IFormattable.ToString(string? format, IFormatProvider? formatProvider) => ToString(format, formatProvider);
        bool ISpanFormattable.TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatChars(format.Length > 0 ? ToString(new string(format), provider) : ToString(), destination, out charsWritten);
        bool IUtf8SpanFormattable.TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatUtf8(format.Length > 0 ? ToString(new string(format), provider) : ToString(), utf8Destination, out bytesWritten);

        static nint INumberBase<nint>.Abs(nint value) => value < (nint)0 ? checked((nint)(-value)) : value;
        static nint INumberBase<nint>.CreateChecked<TOther>(TOther value) => checked((nint)GenericMathConvert.ToInt64Checked(value));
        static nint INumberBase<nint>.CreateSaturating<TOther>(TOther value) { double d = GenericMathConvert.ToDouble(value); if (double.IsNaN(d)) return (nint)0; if (d >= (double)long.MaxValue) return unchecked((nint)long.MaxValue); if (d <= (double)long.MinValue) return unchecked((nint)long.MinValue); return (nint)d; }
        static nint INumberBase<nint>.CreateTruncating<TOther>(TOther value) => unchecked((nint)GenericMathConvert.ToInt64Truncating(value));
        static nint INumberBase<nint>.MaxMagnitude(nint x, nint y) => (x < (nint)0 ? -(long)x : (long)x) >= (y < (nint)0 ? -(long)y : (long)y) ? x : y;
        static nint INumberBase<nint>.MaxMagnitudeNumber(nint x, nint y) => (x < (nint)0 ? -(long)x : (long)x) >= (y < (nint)0 ? -(long)y : (long)y) ? x : y;
        static nint INumberBase<nint>.MinMagnitude(nint x, nint y) => (x < (nint)0 ? -(long)x : (long)x) <= (y < (nint)0 ? -(long)y : (long)y) ? x : y;
        static nint INumberBase<nint>.MinMagnitudeNumber(nint x, nint y) => (x < (nint)0 ? -(long)x : (long)x) <= (y < (nint)0 ? -(long)y : (long)y) ? x : y;
        static nint INumberBase<nint>.MultiplyAddEstimate(nint left, nint right, nint addend) => unchecked((nint)(left * right + addend));
        static bool INumberBase<nint>.IsCanonical(nint value) => true;
        static bool INumberBase<nint>.IsComplexNumber(nint value) => false;
        static bool INumberBase<nint>.IsEvenInteger(nint value) => (value & (nint)1) == (nint)0;
        static bool INumberBase<nint>.IsFinite(nint value) => true;
        static bool INumberBase<nint>.IsImaginaryNumber(nint value) => false;
        static bool INumberBase<nint>.IsInfinity(nint value) => false;
        static bool INumberBase<nint>.IsInteger(nint value) => true;
        static bool INumberBase<nint>.IsNaN(nint value) => false;
        static bool INumberBase<nint>.IsNegative(nint value) => value < (nint)0;
        static bool INumberBase<nint>.IsNegativeInfinity(nint value) => false;
        static bool INumberBase<nint>.IsNormal(nint value) => value != (nint)0;
        static bool INumberBase<nint>.IsOddInteger(nint value) => (value & (nint)1) != (nint)0;
        static bool INumberBase<nint>.IsPositive(nint value) => value >= (nint)0;
        static bool INumberBase<nint>.IsPositiveInfinity(nint value) => false;
        static bool INumberBase<nint>.IsRealNumber(nint value) => true;
        static bool INumberBase<nint>.IsSubnormal(nint value) => false;
        static bool INumberBase<nint>.IsZero(nint value) => value == (nint)0;

        static nint INumberBase<nint>.Parse(string s, IFormatProvider? provider) => ParseHelper(s);
        static nint INumberBase<nint>.Parse(string s, NumberStyles style, IFormatProvider? provider) => ParseHelper(s);
        static nint INumberBase<nint>.Parse(ReadOnlySpan<char> s, IFormatProvider? provider) => ParseHelper(new string(s));
        static nint INumberBase<nint>.Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider) => ParseHelper(new string(s));
        static nint INumberBase<nint>.Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider) => ParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static nint INumberBase<nint>.Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider) => ParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static bool INumberBase<nint>.TryParse(string? s, IFormatProvider? provider, out nint result) => TryParseHelper(s, out result);
        static bool INumberBase<nint>.TryParse(string? s, NumberStyles style, IFormatProvider? provider, out nint result) => TryParseHelper(s, out result);
        static bool INumberBase<nint>.TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out nint result) => TryParseHelper(new string(s), out result);
        static bool INumberBase<nint>.TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out nint result) => TryParseHelper(new string(s), out result);
        static bool INumberBase<nint>.TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out nint result) => TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<nint>.TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out nint result) => TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<nint>.TryParsePartial(string? s, IFormatProvider? provider, out nint result, out int charsConsumed) { if (TryParseHelper(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<nint>.TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out nint result, out int charsConsumed) { if (TryParseHelper(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<nint>.TryParsePartial(ReadOnlySpan<char> s, IFormatProvider? provider, out nint result, out int charsConsumed) { if (TryParseHelper(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<nint>.TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out nint result, out int charsConsumed) { if (TryParseHelper(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<nint>.TryParsePartial(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out nint result, out int bytesConsumed) { if (TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }
        static bool INumberBase<nint>.TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out nint result, out int bytesConsumed) { if (TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }

        static nint INumber<nint>.Clamp(nint value, nint min, nint max) => value < min ? min : (value > max ? max : value);
        static nint INumber<nint>.ClampNative(nint value, nint min, nint max) => value < min ? min : (value > max ? max : value);
        static nint INumber<nint>.CopySign(nint value, nint sign) => (nint)(sign < (nint)0 ? -(value < (nint)0 ? -value : value) : (value < (nint)0 ? -value : value));
        static nint INumber<nint>.Max(nint x, nint y) => x >= y ? x : y;
        static nint INumber<nint>.MaxNative(nint x, nint y) => x >= y ? x : y;
        static nint INumber<nint>.MaxNumber(nint x, nint y) => x >= y ? x : y;
        static nint INumber<nint>.Min(nint x, nint y) => x <= y ? x : y;
        static nint INumber<nint>.MinNative(nint x, nint y) => x <= y ? x : y;
        static nint INumber<nint>.MinNumber(nint x, nint y) => x <= y ? x : y;
        static int INumber<nint>.Sign(nint value) => value < (nint)0 ? -1 : (value > (nint)0 ? 1 : 0);

        static nint IBinaryNumber<nint>.Log2(nint value) => (nint)BitOperations.Log2((ulong)value);
        static bool IBinaryNumber<nint>.IsPow2(nint value) => value > (nint)0 && (((ulong)value & ((ulong)value - 1UL)) == 0UL);

        int IBinaryInteger<nint>.GetByteCount() => 8;
        int IBinaryInteger<nint>.GetShortestBitLength() => 64 - (BitOperations.LeadingZeroCount((ulong)this));
        bool IBinaryInteger<nint>.TryWriteLittleEndian(Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < 8) { bytesWritten = 0; return false; }
            ulong v = (ulong)this;
            for (int i = 0; i < 8; i++) destination[i] = (byte)(v >> (i * 8));
            bytesWritten = 8;
            return true;
        }
        bool IBinaryInteger<nint>.TryWriteBigEndian(Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < 8) { bytesWritten = 0; return false; }
            ulong v = (ulong)this;
            for (int i = 0; i < 8; i++) destination[8 - 1 - i] = (byte)(v >> (i * 8));
            bytesWritten = 8;
            return true;
        }
        int IBinaryInteger<nint>.WriteLittleEndian(Span<byte> destination) { if (!((IBinaryInteger<nint>)this).TryWriteLittleEndian(destination, out int n)) throw new ArgumentException(); return n; }
        int IBinaryInteger<nint>.WriteLittleEndian(byte[] destination) => ((IBinaryInteger<nint>)this).WriteLittleEndian(destination.AsSpan());
        int IBinaryInteger<nint>.WriteLittleEndian(byte[] destination, int startIndex) => ((IBinaryInteger<nint>)this).WriteLittleEndian(destination.AsSpan(startIndex));
        int IBinaryInteger<nint>.WriteBigEndian(Span<byte> destination) { if (!((IBinaryInteger<nint>)this).TryWriteBigEndian(destination, out int n)) throw new ArgumentException(); return n; }
        int IBinaryInteger<nint>.WriteBigEndian(byte[] destination) => ((IBinaryInteger<nint>)this).WriteBigEndian(destination.AsSpan());
        int IBinaryInteger<nint>.WriteBigEndian(byte[] destination, int startIndex) => ((IBinaryInteger<nint>)this).WriteBigEndian(destination.AsSpan(startIndex));
        static (nint Quotient, nint Remainder) IBinaryInteger<nint>.DivRem(nint left, nint right) => (unchecked((nint)(left / right)), unchecked((nint)(left % right)));
        static nint IBinaryInteger<nint>.LeadingZeroCount(nint value) => (nint)(BitOperations.LeadingZeroCount((ulong)value));
        static nint IBinaryInteger<nint>.TrailingZeroCount(nint value) => (nint)(BitOperations.TrailingZeroCount((ulong)value));
        static nint IBinaryInteger<nint>.PopCount(nint value) => (nint)(BitOperations.PopCount((ulong)value));
        static nint IBinaryInteger<nint>.Log10(nint value) => (nint)GenericMathConvert.Log10UInt64((ulong)value);
        static nint IBinaryInteger<nint>.RotateLeft(nint value, int rotateAmount) => (nint)BitOperations.RotateLeft((ulong)value, rotateAmount);
        static nint IBinaryInteger<nint>.RotateRight(nint value, int rotateAmount) => (nint)BitOperations.RotateRight((ulong)value, rotateAmount);
        static bool IBinaryInteger<nint>.TryReadLittleEndian(ReadOnlySpan<byte> source, bool isUnsigned, out nint value) => TryReadLE(source, isUnsigned, out value);
        static bool IBinaryInteger<nint>.TryReadBigEndian(ReadOnlySpan<byte> source, bool isUnsigned, out nint value) => TryReadBE(source, isUnsigned, out value);
        static nint IBinaryInteger<nint>.ReadLittleEndian(ReadOnlySpan<byte> source, bool isUnsigned) { TryReadLE(source, isUnsigned, out var v); return v; }
        static nint IBinaryInteger<nint>.ReadBigEndian(ReadOnlySpan<byte> source, bool isUnsigned) { TryReadBE(source, isUnsigned, out var v); return v; }
    }
    public partial struct UIntPtr : IBinaryInteger<nuint>, IMinMaxValue<nuint>, IUnsignedNumber<nuint>
    {
        private static nuint ParseHelper(string s) => (nuint)ulong.Parse(s);
        private static bool TryParseHelper(string? s, out nuint result) { if (ulong.TryParse(s, out ulong tmp)) { result = (nuint)tmp; return true; } result = 0; return false; }
        private static bool TryReadLE(ReadOnlySpan<byte> source, bool isUnsigned, out nuint value)
        {
            if (source.Length == 0) { value = (nuint)0; return true; }
            ulong acc = 0;
            int n = source.Length < 8 ? source.Length : 8;
            for (int i = 0; i < n; i++) acc |= (ulong)source[i] << (i * 8);
            if (!isUnsigned && n < 8 && (source[n - 1] & 0x80) != 0)
                for (int i = n; i < 8; i++) acc |= 0xFFUL << (i * 8);
            value = unchecked((nuint)acc);
            return true;
        }
        private static bool TryReadBE(ReadOnlySpan<byte> source, bool isUnsigned, out nuint value)
        {
            if (source.Length == 0) { value = (nuint)0; return true; }
            ulong acc = 0;
            int n = source.Length < 8 ? source.Length : 8;
            int start = source.Length - n;
            for (int i = 0; i < n; i++) acc = (acc << 8) | source[start + i];
            if (!isUnsigned && n < 8 && (source[0] & 0x80) != 0)
                for (int i = n; i < 8; i++) acc |= 0xFFUL << (i * 8);
            value = unchecked((nuint)acc);
            return true;
        }

        static nuint IAdditiveIdentity<nuint, nuint>.AdditiveIdentity => (nuint)0;
        static nuint IMultiplicativeIdentity<nuint, nuint>.MultiplicativeIdentity => (nuint)1;
        static nuint INumberBase<nuint>.One => (nuint)1;
        static nuint INumberBase<nuint>.Zero => (nuint)0;
        static int INumberBase<nuint>.Radix => 2;
        static nuint IBinaryNumber<nuint>.AllBitsSet => unchecked((nuint)ulong.MaxValue);
        static nuint IMinMaxValue<nuint>.MaxValue => unchecked((nuint)ulong.MaxValue);
        static nuint IMinMaxValue<nuint>.MinValue => (nuint)0UL;
        

        static nuint IAdditionOperators<nuint, nuint, nuint>.operator +(nuint left, nuint right) => unchecked((nuint)(left + right));
        static nuint IAdditionOperators<nuint, nuint, nuint>.operator checked +(nuint left, nuint right) => checked((nuint)(left + right));
        static nuint ISubtractionOperators<nuint, nuint, nuint>.operator -(nuint left, nuint right) => unchecked((nuint)(left - right));
        static nuint ISubtractionOperators<nuint, nuint, nuint>.operator checked -(nuint left, nuint right) => checked((nuint)(left - right));
        static nuint IMultiplyOperators<nuint, nuint, nuint>.operator *(nuint left, nuint right) => unchecked((nuint)(left * right));
        static nuint IMultiplyOperators<nuint, nuint, nuint>.operator checked *(nuint left, nuint right) => checked((nuint)(left * right));
        static nuint IDivisionOperators<nuint, nuint, nuint>.operator /(nuint left, nuint right) => unchecked((nuint)(left / right));
        static nuint IDivisionOperators<nuint, nuint, nuint>.operator checked /(nuint left, nuint right) => checked((nuint)(left / right));
        static nuint IModulusOperators<nuint, nuint, nuint>.operator %(nuint left, nuint right) => unchecked((nuint)(left % right));
        static nuint IIncrementOperators<nuint>.operator ++(nuint value) => unchecked((nuint)(value + (nuint)1));
        static nuint IIncrementOperators<nuint>.operator checked ++(nuint value) => checked((nuint)(value + (nuint)1));
        static nuint IDecrementOperators<nuint>.operator --(nuint value) => unchecked((nuint)(value - (nuint)1));
        static nuint IDecrementOperators<nuint>.operator checked --(nuint value) => checked((nuint)(value - (nuint)1));
        static nuint IUnaryPlusOperators<nuint, nuint>.operator +(nuint value) => value;
        static nuint IUnaryNegationOperators<nuint, nuint>.operator -(nuint value) => unchecked((nuint)((nuint)0 - value));
        static nuint IUnaryNegationOperators<nuint, nuint>.operator checked -(nuint value) => checked((nuint)((nuint)0 - value));
        static nuint IBitwiseOperators<nuint, nuint, nuint>.operator &(nuint left, nuint right) => (nuint)(left & right);
        static nuint IBitwiseOperators<nuint, nuint, nuint>.operator |(nuint left, nuint right) => (nuint)(left | right);
        static nuint IBitwiseOperators<nuint, nuint, nuint>.operator ^(nuint left, nuint right) => (nuint)(left ^ right);
        static nuint IBitwiseOperators<nuint, nuint, nuint>.operator ~(nuint value) => unchecked((nuint)(~value));
        static nuint IShiftOperators<nuint, int, nuint>.operator <<(nuint value, int shiftAmount) => unchecked((nuint)(value << (shiftAmount & (64 - 1))));
        static nuint IShiftOperators<nuint, int, nuint>.operator >>(nuint value, int shiftAmount) => unchecked((nuint)(value >> (shiftAmount & (64 - 1))));
        static nuint IShiftOperators<nuint, int, nuint>.operator >>>(nuint value, int shiftAmount) => unchecked((nuint)(((ulong)value) >> (shiftAmount & (64 - 1))));
        static bool IEqualityOperators<nuint, nuint, bool>.operator ==(nuint left, nuint right) => left == right;
        static bool IEqualityOperators<nuint, nuint, bool>.operator !=(nuint left, nuint right) => left != right;
        static bool IComparisonOperators<nuint, nuint, bool>.operator <(nuint left, nuint right) => left < right;
        static bool IComparisonOperators<nuint, nuint, bool>.operator <=(nuint left, nuint right) => left <= right;
        static bool IComparisonOperators<nuint, nuint, bool>.operator >(nuint left, nuint right) => left > right;
        static bool IComparisonOperators<nuint, nuint, bool>.operator >=(nuint left, nuint right) => left >= right;

        int IComparable.CompareTo(object? obj) { if (obj is null) return 1; if (obj is nuint other) return ((long)this).CompareTo((long)other); throw new ArgumentException(); }
        int IComparable<nuint>.CompareTo(nuint other) => ((ulong)this).CompareTo((ulong)other);
        string IFormattable.ToString(string? format, IFormatProvider? formatProvider) => ToString(format, formatProvider);
        bool ISpanFormattable.TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatChars(format.Length > 0 ? ToString(new string(format), provider) : ToString(), destination, out charsWritten);
        bool IUtf8SpanFormattable.TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider? provider) => GenericMathConvert.TryFormatUtf8(format.Length > 0 ? ToString(new string(format), provider) : ToString(), utf8Destination, out bytesWritten);

        static nuint INumberBase<nuint>.Abs(nuint value) => value;
        static nuint INumberBase<nuint>.CreateChecked<TOther>(TOther value) => checked((nuint)GenericMathConvert.ToUInt64Checked(value));
        static nuint INumberBase<nuint>.CreateSaturating<TOther>(TOther value) { double d = GenericMathConvert.ToDouble(value); if (double.IsNaN(d) || d <= 0.0) return (nuint)0; if (d >= (double)ulong.MaxValue) return unchecked((nuint)ulong.MaxValue); return (nuint)d; }
        static nuint INumberBase<nuint>.CreateTruncating<TOther>(TOther value) => unchecked((nuint)GenericMathConvert.ToUInt64Truncating(value));
        static nuint INumberBase<nuint>.MaxMagnitude(nuint x, nuint y) => (ulong)x >= (ulong)y ? x : y;
        static nuint INumberBase<nuint>.MaxMagnitudeNumber(nuint x, nuint y) => (ulong)x >= (ulong)y ? x : y;
        static nuint INumberBase<nuint>.MinMagnitude(nuint x, nuint y) => (ulong)x <= (ulong)y ? x : y;
        static nuint INumberBase<nuint>.MinMagnitudeNumber(nuint x, nuint y) => (ulong)x <= (ulong)y ? x : y;
        static nuint INumberBase<nuint>.MultiplyAddEstimate(nuint left, nuint right, nuint addend) => unchecked((nuint)(left * right + addend));
        static bool INumberBase<nuint>.IsCanonical(nuint value) => true;
        static bool INumberBase<nuint>.IsComplexNumber(nuint value) => false;
        static bool INumberBase<nuint>.IsEvenInteger(nuint value) => (value & (nuint)1) == (nuint)0;
        static bool INumberBase<nuint>.IsFinite(nuint value) => true;
        static bool INumberBase<nuint>.IsImaginaryNumber(nuint value) => false;
        static bool INumberBase<nuint>.IsInfinity(nuint value) => false;
        static bool INumberBase<nuint>.IsInteger(nuint value) => true;
        static bool INumberBase<nuint>.IsNaN(nuint value) => false;
        static bool INumberBase<nuint>.IsNegative(nuint value) => false;
        static bool INumberBase<nuint>.IsNegativeInfinity(nuint value) => false;
        static bool INumberBase<nuint>.IsNormal(nuint value) => value != (nuint)0;
        static bool INumberBase<nuint>.IsOddInteger(nuint value) => (value & (nuint)1) != (nuint)0;
        static bool INumberBase<nuint>.IsPositive(nuint value) => true;
        static bool INumberBase<nuint>.IsPositiveInfinity(nuint value) => false;
        static bool INumberBase<nuint>.IsRealNumber(nuint value) => true;
        static bool INumberBase<nuint>.IsSubnormal(nuint value) => false;
        static bool INumberBase<nuint>.IsZero(nuint value) => value == (nuint)0;

        static nuint INumberBase<nuint>.Parse(string s, IFormatProvider? provider) => ParseHelper(s);
        static nuint INumberBase<nuint>.Parse(string s, NumberStyles style, IFormatProvider? provider) => ParseHelper(s);
        static nuint INumberBase<nuint>.Parse(ReadOnlySpan<char> s, IFormatProvider? provider) => ParseHelper(new string(s));
        static nuint INumberBase<nuint>.Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider) => ParseHelper(new string(s));
        static nuint INumberBase<nuint>.Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider) => ParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static nuint INumberBase<nuint>.Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider) => ParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()));
        static bool INumberBase<nuint>.TryParse(string? s, IFormatProvider? provider, out nuint result) => TryParseHelper(s, out result);
        static bool INumberBase<nuint>.TryParse(string? s, NumberStyles style, IFormatProvider? provider, out nuint result) => TryParseHelper(s, out result);
        static bool INumberBase<nuint>.TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out nuint result) => TryParseHelper(new string(s), out result);
        static bool INumberBase<nuint>.TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out nuint result) => TryParseHelper(new string(s), out result);
        static bool INumberBase<nuint>.TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out nuint result) => TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<nuint>.TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out nuint result) => TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result);
        static bool INumberBase<nuint>.TryParsePartial(string? s, IFormatProvider? provider, out nuint result, out int charsConsumed) { if (TryParseHelper(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<nuint>.TryParsePartial(string? s, NumberStyles style, IFormatProvider? provider, out nuint result, out int charsConsumed) { if (TryParseHelper(s, out result)) { charsConsumed = s?.Length ?? 0; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<nuint>.TryParsePartial(ReadOnlySpan<char> s, IFormatProvider? provider, out nuint result, out int charsConsumed) { if (TryParseHelper(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<nuint>.TryParsePartial(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out nuint result, out int charsConsumed) { if (TryParseHelper(new string(s), out result)) { charsConsumed = s.Length; return true; } charsConsumed = 0; return false; }
        static bool INumberBase<nuint>.TryParsePartial(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out nuint result, out int bytesConsumed) { if (TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }
        static bool INumberBase<nuint>.TryParsePartial(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out nuint result, out int bytesConsumed) { if (TryParseHelper(Encoding.UTF8.GetString(utf8Text.ToArray()), out result)) { bytesConsumed = utf8Text.Length; return true; } bytesConsumed = 0; return false; }

        static nuint INumber<nuint>.Clamp(nuint value, nuint min, nuint max) => value < min ? min : (value > max ? max : value);
        static nuint INumber<nuint>.ClampNative(nuint value, nuint min, nuint max) => value < min ? min : (value > max ? max : value);
        static nuint INumber<nuint>.CopySign(nuint value, nuint sign) => value;
        static nuint INumber<nuint>.Max(nuint x, nuint y) => x >= y ? x : y;
        static nuint INumber<nuint>.MaxNative(nuint x, nuint y) => x >= y ? x : y;
        static nuint INumber<nuint>.MaxNumber(nuint x, nuint y) => x >= y ? x : y;
        static nuint INumber<nuint>.Min(nuint x, nuint y) => x <= y ? x : y;
        static nuint INumber<nuint>.MinNative(nuint x, nuint y) => x <= y ? x : y;
        static nuint INumber<nuint>.MinNumber(nuint x, nuint y) => x <= y ? x : y;
        static int INumber<nuint>.Sign(nuint value) => value == (nuint)0 ? 0 : 1;

        static nuint IBinaryNumber<nuint>.Log2(nuint value) => (nuint)BitOperations.Log2((ulong)value);
        static bool IBinaryNumber<nuint>.IsPow2(nuint value) => value != (nuint)0 && (((ulong)value & ((ulong)value - 1UL)) == 0UL);

        int IBinaryInteger<nuint>.GetByteCount() => 8;
        int IBinaryInteger<nuint>.GetShortestBitLength() => 64 - (BitOperations.LeadingZeroCount((ulong)this));
        bool IBinaryInteger<nuint>.TryWriteLittleEndian(Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < 8) { bytesWritten = 0; return false; }
            ulong v = (ulong)this;
            for (int i = 0; i < 8; i++) destination[i] = (byte)(v >> (i * 8));
            bytesWritten = 8;
            return true;
        }
        bool IBinaryInteger<nuint>.TryWriteBigEndian(Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < 8) { bytesWritten = 0; return false; }
            ulong v = (ulong)this;
            for (int i = 0; i < 8; i++) destination[8 - 1 - i] = (byte)(v >> (i * 8));
            bytesWritten = 8;
            return true;
        }
        int IBinaryInteger<nuint>.WriteLittleEndian(Span<byte> destination) { if (!((IBinaryInteger<nuint>)this).TryWriteLittleEndian(destination, out int n)) throw new ArgumentException(); return n; }
        int IBinaryInteger<nuint>.WriteLittleEndian(byte[] destination) => ((IBinaryInteger<nuint>)this).WriteLittleEndian(destination.AsSpan());
        int IBinaryInteger<nuint>.WriteLittleEndian(byte[] destination, int startIndex) => ((IBinaryInteger<nuint>)this).WriteLittleEndian(destination.AsSpan(startIndex));
        int IBinaryInteger<nuint>.WriteBigEndian(Span<byte> destination) { if (!((IBinaryInteger<nuint>)this).TryWriteBigEndian(destination, out int n)) throw new ArgumentException(); return n; }
        int IBinaryInteger<nuint>.WriteBigEndian(byte[] destination) => ((IBinaryInteger<nuint>)this).WriteBigEndian(destination.AsSpan());
        int IBinaryInteger<nuint>.WriteBigEndian(byte[] destination, int startIndex) => ((IBinaryInteger<nuint>)this).WriteBigEndian(destination.AsSpan(startIndex));
        static (nuint Quotient, nuint Remainder) IBinaryInteger<nuint>.DivRem(nuint left, nuint right) => (unchecked((nuint)(left / right)), unchecked((nuint)(left % right)));
        static nuint IBinaryInteger<nuint>.LeadingZeroCount(nuint value) => (nuint)(BitOperations.LeadingZeroCount((ulong)value));
        static nuint IBinaryInteger<nuint>.TrailingZeroCount(nuint value) => (nuint)(BitOperations.TrailingZeroCount((ulong)value));
        static nuint IBinaryInteger<nuint>.PopCount(nuint value) => (nuint)(BitOperations.PopCount((ulong)value));
        static nuint IBinaryInteger<nuint>.Log10(nuint value) => (nuint)GenericMathConvert.Log10UInt64((ulong)value);
        static nuint IBinaryInteger<nuint>.RotateLeft(nuint value, int rotateAmount) => (nuint)BitOperations.RotateLeft((ulong)value, rotateAmount);
        static nuint IBinaryInteger<nuint>.RotateRight(nuint value, int rotateAmount) => (nuint)BitOperations.RotateRight((ulong)value, rotateAmount);
        static bool IBinaryInteger<nuint>.TryReadLittleEndian(ReadOnlySpan<byte> source, bool isUnsigned, out nuint value) => TryReadLE(source, isUnsigned, out value);
        static bool IBinaryInteger<nuint>.TryReadBigEndian(ReadOnlySpan<byte> source, bool isUnsigned, out nuint value) => TryReadBE(source, isUnsigned, out value);
        static nuint IBinaryInteger<nuint>.ReadLittleEndian(ReadOnlySpan<byte> source, bool isUnsigned) { TryReadLE(source, isUnsigned, out var v); return v; }
        static nuint IBinaryInteger<nuint>.ReadBigEndian(ReadOnlySpan<byte> source, bool isUnsigned) { TryReadBE(source, isUnsigned, out var v); return v; }
    }
}
