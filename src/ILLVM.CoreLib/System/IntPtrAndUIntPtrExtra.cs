// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

#nullable enable

namespace System
{
    public unsafe partial struct IntPtr :
        IComparable,
        IComparable<IntPtr>,
        IEquatable<IntPtr>,
        IFormattable,
        ISpanFormattable,
        IUtf8SpanFormattable,
        IParsable<IntPtr>,
        ISpanParsable<IntPtr>,
        IUtf8SpanParsable<IntPtr>
    {
        public static IntPtr MaxValue => unchecked((nint)long.MaxValue);
        public static IntPtr MinValue => unchecked((nint)long.MinValue);
        public static IntPtr AdditiveIdentity => (IntPtr)0;
        public static IntPtr MultiplicativeIdentity => (IntPtr)1;
        public static IntPtr AllBitsSet => (IntPtr)(-1L);

        // --- Comparisons & Equality ---

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int CompareTo(IntPtr value)
        {
            long a = (long)this;
            long b = (long)value;
            return a < b ? -1 : (a > b ? 1 : 0);
        }

        public int CompareTo(object? value)
        {
            if (value is null)
                return 1;
            if (value is IntPtr other)
                return CompareTo(other);
            throw new ArgumentException("Object must be of type IntPtr.", nameof(value));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]

        // --- Formatting ---

        public string ToString(IFormatProvider? provider) => ((long)this).ToString(provider);

        public string ToString(string? format, IFormatProvider? provider) => ((long)this).ToString(format, provider);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
            => ((long)this).TryFormat(destination, out charsWritten, format, provider);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
            => ((long)this).TryFormat(utf8Destination, out bytesWritten, format, provider);

        // --- Parsing ---

        public static IntPtr Parse(string s) => Parse(s, NumberStyles.Integer, null);

        public static IntPtr Parse(string s, IFormatProvider? provider) => Parse(s, NumberStyles.Integer, provider);

        public static IntPtr Parse(string s, NumberStyles style, IFormatProvider? provider)
            => (IntPtr)long.Parse(s, style, provider);

        public static IntPtr Parse(ReadOnlySpan<char> s, IFormatProvider? provider = null)
            => Parse(s, NumberStyles.Integer, provider);

        public static IntPtr Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider)
            => (IntPtr)long.Parse(s, style, provider);

        public static IntPtr Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider = null)
            => Parse(utf8Text, NumberStyles.Integer, provider);

        public static IntPtr Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider)
            => (IntPtr)long.Parse(utf8Text, style, provider);

        public static bool TryParse(string? s, out IntPtr result)
            => TryParse(s, NumberStyles.Integer, null, out result);

        public static bool TryParse(string? s, IFormatProvider? provider, out IntPtr result)
            => TryParse(s, NumberStyles.Integer, provider, out result);

        public static bool TryParse(string? s, NumberStyles style, IFormatProvider? provider, out IntPtr result)
        {
            if (long.TryParse(s, style, provider, out long value))
            {
                result = (IntPtr)value;
                return true;
            }
            result = default;
            return false;
        }

        public static bool TryParse(ReadOnlySpan<char> s, out IntPtr result)
            => TryParse(s, NumberStyles.Integer, null, out result);

        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out IntPtr result)
            => TryParse(s, NumberStyles.Integer, provider, out result);

        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out IntPtr result)
        {
            if (long.TryParse(s, style, provider, out long value))
            {
                result = (IntPtr)value;
                return true;
            }
            result = default;
            return false;
        }

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out IntPtr result)
            => TryParse(utf8Text, NumberStyles.Integer, null, out result);

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out IntPtr result)
            => TryParse(utf8Text, NumberStyles.Integer, provider, out result);

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out IntPtr result)
        {
            if (long.TryParse(utf8Text, style, provider, out long value))
            {
                result = (IntPtr)value;
                return true;
            }
            result = default;
            return false;
        }

        public static bool TryParsePartial(ReadOnlySpan<char> s, out IntPtr result, out int charsConsumed)
        {
            int idx = 0;
            bool negative = false;
            if (idx < s.Length && (s[idx] == '-' || s[idx] == '+'))
            {
                negative = s[idx] == '-';
                idx++;
            }

            long acc = 0;
            bool anyDigit = false;
            while (idx < s.Length)
            {
                char ch = s[idx];
                if (ch < '0' || ch > '9')
                    break;
                anyDigit = true;
                int digit = ch - '0';
                if (!negative)
                {
                    if (acc > (long.MaxValue - digit) / 10)
                    {
                        result = default;
                        charsConsumed = 0;
                        return false;
                    }
                    acc = acc * 10 + digit;
                }
                else
                {
                    long negDigit = -digit;
                    if (acc < (long.MinValue - negDigit) / 10)
                    {
                        result = default;
                        charsConsumed = 0;
                        return false;
                    }
                    acc = acc * 10 + negDigit;
                }
                idx++;
            }

            if (!anyDigit)
            {
                result = default;
                charsConsumed = 0;
                return false;
            }

            result = (IntPtr)acc;
            charsConsumed = idx;
            return true;
        }

        // --- Bit & Math Helpers ---

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr Abs(IntPtr value)
        {
            long v = (long)value;
            if (v == long.MinValue)
                throw new OverflowException("Negating the minimum value of IntPtr caused an overflow.");
            return (IntPtr)(v < 0 ? -v : v);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr Clamp(IntPtr value, IntPtr min, IntPtr max)
        {
            long v = (long)value;
            long lo = (long)min;
            long hi = (long)max;
            if (lo > hi)
                throw new ArgumentException("min must be less than or equal to max.");
            if (v < lo) return (IntPtr)lo;
            if (v > hi) return (IntPtr)hi;
            return (IntPtr)v;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr CopySign(IntPtr value, IntPtr sign)
        {
            long v = (long)value;
            long s = (long)sign;
            long abs = v < 0 ? -v : v;
            return (IntPtr)(s < 0 ? -abs : abs);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static (IntPtr Quotient, IntPtr Remainder) DivRem(IntPtr left, IntPtr right)
        {
            long l = (long)left;
            long r = (long)right;
            long q = l / r;
            return ((IntPtr)q, (IntPtr)(l - q * r));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsEvenInteger(IntPtr value) => (((long)value) & 1L) == 0;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsNegative(IntPtr value) => (long)value < 0;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsOddInteger(IntPtr value) => (((long)value) & 1L) != 0;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsPositive(IntPtr value) => (long)value > 0;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsPow2(IntPtr value)
        {
            long v = (long)value;
            return v > 0 && (v & (v - 1L)) == 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr LeadingZeroCount(IntPtr value) => (IntPtr)BitOperations.LeadingZeroCount((ulong)(long)value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr TrailingZeroCount(IntPtr value) => (IntPtr)BitOperations.TrailingZeroCount((ulong)(long)value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr Log2(IntPtr value)
        {
            long v = (long)value;
            if (v < 0)
                throw new ArithmeticException("Log2 is undefined for negative values.");
            return (IntPtr)BitOperations.Log2((ulong)v);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr Max(IntPtr x, IntPtr y) => (long)x >= (long)y ? x : y;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr Min(IntPtr x, IntPtr y) => (long)x <= (long)y ? x : y;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr MaxMagnitude(IntPtr x, IntPtr y)
        {
            long ax = (long)x == long.MinValue ? long.MaxValue : Math.Abs((long)x);
            long ay = (long)y == long.MinValue ? long.MaxValue : Math.Abs((long)y);
            if (ax > ay) return x;
            if (ax < ay) return y;
            return (long)x > (long)y ? x : y;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr MinMagnitude(IntPtr x, IntPtr y)
        {
            long ax = (long)x == long.MinValue ? long.MaxValue : Math.Abs((long)x);
            long ay = (long)y == long.MinValue ? long.MaxValue : Math.Abs((long)y);
            if (ax < ay) return x;
            if (ax > ay) return y;
            return (long)x < (long)y ? x : y;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr PopCount(IntPtr value) => (IntPtr)BitOperations.PopCount((ulong)(long)value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr RotateLeft(IntPtr value, int rotateAmount)
            => (IntPtr)BitOperations.RotateLeft((ulong)(long)value, rotateAmount);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr RotateRight(IntPtr value, int rotateAmount)
            => (IntPtr)BitOperations.RotateRight((ulong)(long)value, rotateAmount);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Sign(IntPtr value)
        {
            long v = (long)value;
            return v < 0 ? -1 : (v > 0 ? 1 : 0);
        }

        public static IntPtr CreateChecked<TOther>(TOther value) where TOther : struct
        {
            return value switch
            {
                sbyte v => (IntPtr)v,
                byte v => (IntPtr)v,
                short v => (IntPtr)v,
                ushort v => (IntPtr)v,
                int v => (IntPtr)v,
                uint v => (IntPtr)v,
                long v => (IntPtr)v,
                ulong v => (IntPtr)checked((long)v),
                IntPtr v => v,
                UIntPtr v => (IntPtr)checked((long)(ulong)v),
                _ => throw new NotSupportedException()
            };
        }

        public static IntPtr CreateSaturating<TOther>(TOther value) where TOther : struct
        {
            return value switch
            {
                sbyte v => (IntPtr)v,
                byte v => (IntPtr)v,
                short v => (IntPtr)v,
                ushort v => (IntPtr)v,
                int v => (IntPtr)v,
                uint v => (IntPtr)v,
                long v => (IntPtr)v,
                ulong v => (IntPtr)(v > long.MaxValue ? long.MaxValue : (long)v),
                IntPtr v => v,
                UIntPtr v => (IntPtr)((ulong)v > long.MaxValue ? long.MaxValue : (long)(ulong)v),
                _ => throw new NotSupportedException()
            };
        }

        public static IntPtr CreateTruncating<TOther>(TOther value) where TOther : struct
        {
            return value switch
            {
                sbyte v => (IntPtr)v,
                byte v => (IntPtr)v,
                short v => (IntPtr)v,
                ushort v => (IntPtr)v,
                int v => (IntPtr)v,
                uint v => (IntPtr)v,
                long v => (IntPtr)v,
                ulong v => (IntPtr)(long)v,
                IntPtr v => v,
                UIntPtr v => (IntPtr)(long)(ulong)v,
                _ => throw new NotSupportedException()
            };
        }

        // --- Operators ---

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr operator +(IntPtr value) => value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr operator -(IntPtr value) => (IntPtr)(-(long)value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr operator ~(IntPtr value) => (IntPtr)(~(long)value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr operator ++(IntPtr value) => (IntPtr)((long)value + 1L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr operator --(IntPtr value) => (IntPtr)((long)value - 1L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr operator +(IntPtr left, IntPtr right) => (IntPtr)((long)left + (long)right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr operator -(IntPtr left, IntPtr right) => (IntPtr)((long)left - (long)right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr operator *(IntPtr left, IntPtr right) => (IntPtr)((long)left * (long)right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr operator /(IntPtr left, IntPtr right) => (IntPtr)((long)left / (long)right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr operator %(IntPtr left, IntPtr right) => (IntPtr)((long)left % (long)right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr operator &(IntPtr left, IntPtr right) => (IntPtr)((long)left & (long)right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr operator |(IntPtr left, IntPtr right) => (IntPtr)((long)left | (long)right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr operator ^(IntPtr left, IntPtr right) => (IntPtr)((long)left ^ (long)right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr operator <<(IntPtr value, int shiftAmount) => (IntPtr)((long)value << shiftAmount);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr operator >>(IntPtr value, int shiftAmount) => (IntPtr)((long)value >> shiftAmount);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr operator >>>(IntPtr value, int shiftAmount) => (IntPtr)((long)((ulong)(long)value >> shiftAmount));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator <(IntPtr left, IntPtr right) => (long)left < (long)right;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator <=(IntPtr left, IntPtr right) => (long)left <= (long)right;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator >(IntPtr left, IntPtr right) => (long)left > (long)right;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator >=(IntPtr left, IntPtr right) => (long)left >= (long)right;
    }

    public unsafe partial struct UIntPtr :
        IComparable,
        IComparable<UIntPtr>,
        IEquatable<UIntPtr>,
        IFormattable,
        ISpanFormattable,
        IUtf8SpanFormattable,
        IParsable<UIntPtr>,
        ISpanParsable<UIntPtr>,
        IUtf8SpanParsable<UIntPtr>
    {
        public static UIntPtr MaxValue => unchecked((nuint)ulong.MaxValue);
        public static UIntPtr MinValue => (UIntPtr)0UL;
        public static UIntPtr AdditiveIdentity => (UIntPtr)0UL;
        public static UIntPtr MultiplicativeIdentity => (UIntPtr)1UL;
        public static UIntPtr AllBitsSet => unchecked((nuint)ulong.MaxValue);

        // --- Comparisons & Equality ---

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int CompareTo(UIntPtr value)
        {
            ulong a = (ulong)this;
            ulong b = (ulong)value;
            return a < b ? -1 : (a > b ? 1 : 0);
        }

        public int CompareTo(object? value)
        {
            if (value is null)
                return 1;
            if (value is UIntPtr other)
                return CompareTo(other);
            throw new ArgumentException("Object must be of type UIntPtr.", nameof(value));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]

        // --- Formatting ---

        public string ToString(IFormatProvider? provider) => ((ulong)this).ToString(provider);

        public string ToString(string? format, IFormatProvider? provider) => ((ulong)this).ToString(format, provider);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
            => ((ulong)this).TryFormat(destination, out charsWritten, format, provider);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
            => ((ulong)this).TryFormat(utf8Destination, out bytesWritten, format, provider);

        // --- Parsing ---

        public static UIntPtr Parse(string s) => Parse(s, NumberStyles.Integer, null);

        public static UIntPtr Parse(string s, IFormatProvider? provider) => Parse(s, NumberStyles.Integer, provider);

        public static UIntPtr Parse(string s, NumberStyles style, IFormatProvider? provider)
            => (UIntPtr)ulong.Parse(s, style, provider);

        public static UIntPtr Parse(ReadOnlySpan<char> s, IFormatProvider? provider = null)
            => Parse(s, NumberStyles.Integer, provider);

        public static UIntPtr Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider)
            => (UIntPtr)ulong.Parse(s, style, provider);

        public static UIntPtr Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider = null)
            => Parse(utf8Text, NumberStyles.Integer, provider);

        public static UIntPtr Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider)
            => (UIntPtr)ulong.Parse(utf8Text, style, provider);

        public static bool TryParse(string? s, out UIntPtr result)
            => TryParse(s, NumberStyles.Integer, null, out result);

        public static bool TryParse(string? s, IFormatProvider? provider, out UIntPtr result)
            => TryParse(s, NumberStyles.Integer, provider, out result);

        public static bool TryParse(string? s, NumberStyles style, IFormatProvider? provider, out UIntPtr result)
        {
            if (ulong.TryParse(s, style, provider, out ulong value))
            {
                result = (UIntPtr)value;
                return true;
            }
            result = default;
            return false;
        }

        public static bool TryParse(ReadOnlySpan<char> s, out UIntPtr result)
            => TryParse(s, NumberStyles.Integer, null, out result);

        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out UIntPtr result)
            => TryParse(s, NumberStyles.Integer, provider, out result);

        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out UIntPtr result)
        {
            if (ulong.TryParse(s, style, provider, out ulong value))
            {
                result = (UIntPtr)value;
                return true;
            }
            result = default;
            return false;
        }

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out UIntPtr result)
            => TryParse(utf8Text, NumberStyles.Integer, null, out result);

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out UIntPtr result)
            => TryParse(utf8Text, NumberStyles.Integer, provider, out result);

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out UIntPtr result)
        {
            if (ulong.TryParse(utf8Text, style, provider, out ulong value))
            {
                result = (UIntPtr)value;
                return true;
            }
            result = default;
            return false;
        }

        public static bool TryParsePartial(ReadOnlySpan<char> s, out UIntPtr result, out int charsConsumed)
        {
            int idx = 0;
            if (idx < s.Length && s[idx] == '+')
                idx++;

            ulong acc = 0;
            bool anyDigit = false;
            while (idx < s.Length)
            {
                char ch = s[idx];
                if (ch < '0' || ch > '9')
                    break;
                anyDigit = true;
                ulong digit = (ulong)(ch - '0');
                if (acc > (ulong.MaxValue - digit) / 10)
                {
                    result = default;
                    charsConsumed = 0;
                    return false;
                }
                acc = acc * 10 + digit;
                idx++;
            }

            if (!anyDigit)
            {
                result = default;
                charsConsumed = 0;
                return false;
            }

            result = (UIntPtr)acc;
            charsConsumed = idx;
            return true;
        }

        // --- Bit & Math Helpers ---

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr Clamp(UIntPtr value, UIntPtr min, UIntPtr max)
        {
            ulong v = (ulong)value;
            ulong lo = (ulong)min;
            ulong hi = (ulong)max;
            if (lo > hi)
                throw new ArgumentException("min must be less than or equal to max.");
            if (v < lo) return (UIntPtr)lo;
            if (v > hi) return (UIntPtr)hi;
            return (UIntPtr)v;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static (UIntPtr Quotient, UIntPtr Remainder) DivRem(UIntPtr left, UIntPtr right)
        {
            ulong l = (ulong)left;
            ulong r = (ulong)right;
            ulong q = l / r;
            return ((UIntPtr)q, (UIntPtr)(l - q * r));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsEvenInteger(UIntPtr value) => (((ulong)value) & 1UL) == 0;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsOddInteger(UIntPtr value) => (((ulong)value) & 1UL) != 0;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsPow2(UIntPtr value)
        {
            ulong v = (ulong)value;
            return v != 0 && (v & (v - 1UL)) == 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr LeadingZeroCount(UIntPtr value) => (UIntPtr)BitOperations.LeadingZeroCount((ulong)value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr TrailingZeroCount(UIntPtr value) => (UIntPtr)BitOperations.TrailingZeroCount((ulong)value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr Log2(UIntPtr value) => (UIntPtr)BitOperations.Log2((ulong)value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr Max(UIntPtr x, UIntPtr y) => (ulong)x >= (ulong)y ? x : y;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr Min(UIntPtr x, UIntPtr y) => (ulong)x <= (ulong)y ? x : y;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr MaxMagnitude(UIntPtr x, UIntPtr y) => Max(x, y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr MinMagnitude(UIntPtr x, UIntPtr y) => Min(x, y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr PopCount(UIntPtr value) => (UIntPtr)BitOperations.PopCount((ulong)value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr RotateLeft(UIntPtr value, int rotateAmount)
            => (UIntPtr)BitOperations.RotateLeft((ulong)value, rotateAmount);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr RotateRight(UIntPtr value, int rotateAmount)
            => (UIntPtr)BitOperations.RotateRight((ulong)value, rotateAmount);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Sign(UIntPtr value) => (ulong)value == 0 ? 0 : 1;

        public static UIntPtr CreateChecked<TOther>(TOther value) where TOther : struct
        {
            return value switch
            {
                sbyte v => (UIntPtr)checked((ulong)v),
                byte v => (UIntPtr)v,
                short v => (UIntPtr)checked((ulong)v),
                ushort v => (UIntPtr)v,
                int v => (UIntPtr)checked((ulong)v),
                uint v => (UIntPtr)v,
                long v => (UIntPtr)checked((ulong)v),
                ulong v => (UIntPtr)v,
                IntPtr v => (UIntPtr)checked((ulong)(long)v),
                UIntPtr v => v,
                _ => throw new NotSupportedException()
            };
        }

        public static UIntPtr CreateSaturating<TOther>(TOther value) where TOther : struct
        {
            return value switch
            {
                sbyte v => (UIntPtr)(v < 0 ? 0UL : (ulong)v),
                byte v => (UIntPtr)v,
                short v => (UIntPtr)(v < 0 ? 0UL : (ulong)v),
                ushort v => (UIntPtr)v,
                int v => (UIntPtr)(v < 0 ? 0UL : (ulong)v),
                uint v => (UIntPtr)v,
                long v => (UIntPtr)(v < 0 ? 0UL : (ulong)v),
                ulong v => (UIntPtr)v,
                IntPtr v => (UIntPtr)((long)v < 0 ? 0UL : (ulong)(long)v),
                UIntPtr v => v,
                _ => throw new NotSupportedException()
            };
        }

        public static UIntPtr CreateTruncating<TOther>(TOther value) where TOther : struct
        {
            return value switch
            {
                sbyte v => (UIntPtr)(ulong)v,
                byte v => (UIntPtr)v,
                short v => (UIntPtr)(ulong)v,
                ushort v => (UIntPtr)v,
                int v => (UIntPtr)(ulong)v,
                uint v => (UIntPtr)v,
                long v => (UIntPtr)(ulong)v,
                ulong v => (UIntPtr)v,
                IntPtr v => (UIntPtr)(ulong)(long)v,
                UIntPtr v => v,
                _ => throw new NotSupportedException()
            };
        }

        // --- Operators ---

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr operator +(UIntPtr value) => value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr operator -(UIntPtr value) => (UIntPtr)(0UL - (ulong)value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr operator ~(UIntPtr value) => (UIntPtr)(~(ulong)value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr operator ++(UIntPtr value) => (UIntPtr)((ulong)value + 1UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr operator --(UIntPtr value) => (UIntPtr)((ulong)value - 1UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr operator +(UIntPtr left, UIntPtr right) => (UIntPtr)((ulong)left + (ulong)right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr operator -(UIntPtr left, UIntPtr right) => (UIntPtr)((ulong)left - (ulong)right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr operator *(UIntPtr left, UIntPtr right) => (UIntPtr)((ulong)left * (ulong)right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr operator /(UIntPtr left, UIntPtr right) => (UIntPtr)((ulong)left / (ulong)right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr operator %(UIntPtr left, UIntPtr right) => (UIntPtr)((ulong)left % (ulong)right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr operator &(UIntPtr left, UIntPtr right) => (UIntPtr)((ulong)left & (ulong)right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr operator |(UIntPtr left, UIntPtr right) => (UIntPtr)((ulong)left | (ulong)right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr operator ^(UIntPtr left, UIntPtr right) => (UIntPtr)((ulong)left ^ (ulong)right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr operator <<(UIntPtr value, int shiftAmount) => (UIntPtr)((ulong)value << shiftAmount);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr operator >>(UIntPtr value, int shiftAmount) => (UIntPtr)((ulong)value >> shiftAmount);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr operator >>>(UIntPtr value, int shiftAmount) => (UIntPtr)((ulong)value >>> shiftAmount);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator <(UIntPtr left, UIntPtr right) => (ulong)left < (ulong)right;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator <=(UIntPtr left, UIntPtr right) => (ulong)left <= (ulong)right;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator >(UIntPtr left, UIntPtr right) => (ulong)left > (ulong)right;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator >=(UIntPtr left, UIntPtr right) => (ulong)left >= (ulong)right;
    }
}