using System.Threading;
#nullable enable

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Text;

namespace System
{
    public partial struct IntPtr
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr Add(IntPtr pointer, int offset) => pointer + offset;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr Subtract(IntPtr pointer, int offset) => pointer - offset;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr operator +(IntPtr pointer, int offset) => (IntPtr)((nint)pointer + offset);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IntPtr operator -(IntPtr pointer, int offset) => (IntPtr)((nint)pointer - offset);

        public static IntPtr BigMul(IntPtr left, IntPtr right, out IntPtr lower)
        {
            Int128 product = (Int128)(nint)left * (nint)right;
            lower = (IntPtr)(nint)product;
            return (IntPtr)(nint)(product >> (IntPtr.Size * 8));
        }

        public static IntPtr Log10(IntPtr value)
        {
            if ((nint)value <= 0)
            {
                throw new ArithmeticException();
            }

            return (IntPtr)(nint)Math.Log10((double)(nint)value);
        }

        public static IntPtr Parse(string s, NumberStyles style) => (IntPtr)(nint)nint.Parse(s, style);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        

        public string ToString(string? format) => ((nint)this).ToString(format);

        internal static bool TryParsePartial(ReadOnlySpan<byte> source, out IntPtr result)
        {
            if (nint.TryParse(source, out nint value))
            {
                result = (IntPtr)value;
                return true;
            }

            result = default;
            return false;
        }

        internal static bool TryParsePartial(ReadOnlySpan<char> source, out IntPtr result)
        {
            if (nint.TryParse(source, out nint value))
            {
                result = (IntPtr)value;
                return true;
            }

            result = default;
            return false;
        }

        internal static bool TryParsePartial(string? s, out IntPtr result)
        {
            if (nint.TryParse(s, out nint value))
            {
                result = (IntPtr)value;
                return true;
            }

            result = default;
            return false;
        }
    }

    public partial struct UIntPtr
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr Add(UIntPtr pointer, int offset) => (UIntPtr)((nuint)pointer + (nuint)offset);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr Subtract(UIntPtr pointer, int offset) => (UIntPtr)((nuint)pointer - (nuint)offset);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr operator +(UIntPtr pointer, int offset) => (UIntPtr)((nuint)pointer + (nuint)offset);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UIntPtr operator -(UIntPtr pointer, int offset) => (UIntPtr)((nuint)pointer - (nuint)offset);

        public static UIntPtr BigMul(UIntPtr left, UIntPtr right, out UIntPtr lower)
        {
            UInt128 product = (UInt128)(nuint)left * (nuint)right;
            lower = (UIntPtr)(nuint)product;
            return (UIntPtr)(nuint)(product >> (IntPtr.Size * 8));
        }

        public static UIntPtr Log10(UIntPtr value)
        {
            if ((nuint)value == 0)
            {
                throw new ArithmeticException();
            }

            return (UIntPtr)(nuint)Math.Log10((double)(nuint)value);
        }

        public static UIntPtr Parse(string s, NumberStyles style) => (UIntPtr)(nuint)nuint.Parse(s, style);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        

        public string ToString(string? format) => ((nuint)this).ToString(format);

        internal static bool TryParsePartial(ReadOnlySpan<byte> source, out UIntPtr result)
        {
            if (nuint.TryParse(source, out nuint value))
            {
                result = (UIntPtr)value;
                return true;
            }

            result = default;
            return false;
        }

        internal static bool TryParsePartial(ReadOnlySpan<char> source, out UIntPtr result)
        {
            if (nuint.TryParse(source, out nuint value))
            {
                result = (UIntPtr)value;
                return true;
            }

            result = default;
            return false;
        }

        internal static bool TryParsePartial(string? s, out UIntPtr result)
        {
            if (nuint.TryParse(s, out nuint value))
            {
                result = (UIntPtr)value;
                return true;
            }

            result = default;
            return false;
        }
    }

    public partial class ArgumentOutOfRangeException
    {
        public ArgumentOutOfRangeException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }

        public virtual object? ActualValue => null;

        public override string Message => base.Message;

        public static void ThrowIfEqual<T>(T value, T other, [CallerArgumentExpression(nameof(value))] string? paramName = null)
            where T : IEquatable<T>?
        {
            if (EqualityComparer<T>.Default.Equals(value, other))
            {
                throw new ArgumentOutOfRangeException(paramName);
            }
        }

        public static void ThrowIfNotEqual<T>(T value, T other, [CallerArgumentExpression(nameof(value))] string? paramName = null)
            where T : IEquatable<T>?
        {
            if (!EqualityComparer<T>.Default.Equals(value, other))
            {
                throw new ArgumentOutOfRangeException(paramName);
            }
        }

        public static void ThrowIfNegative<T>(T value, [CallerArgumentExpression(nameof(value))] string? paramName = null)
            where T : INumberBase<T>
        {
            if (T.IsNegative(value))
            {
                throw new ArgumentOutOfRangeException(paramName);
            }
        }

        public static void ThrowIfNegativeOrZero<T>(T value, [CallerArgumentExpression(nameof(value))] string? paramName = null)
            where T : INumberBase<T>
        {
            if (T.IsNegative(value) || value == T.Zero)
            {
                throw new ArgumentOutOfRangeException(paramName);
            }
        }

        public static void ThrowIfZero<T>(T value, [CallerArgumentExpression(nameof(value))] string? paramName = null)
            where T : INumberBase<T>
        {
            if (value == T.Zero)
            {
                throw new ArgumentOutOfRangeException(paramName);
            }
        }

        [Obsolete("This API supports obsolete formatter-based serialization.", DiagnosticId = "SYSLIB0051")]
        public override void GetObjectData(SerializationInfo info, StreamingContext context)
        {
            info.AddValue(nameof(ActualValue), ActualValue, typeof(object));
        }
    }

    public class NotFiniteNumberException : ArithmeticException
    {
        private readonly double _offendingNumber;

        public NotFiniteNumberException()
            : base("Arg_NotFiniteNumberException")
        {
            _offendingNumber = 0;
        }

        public NotFiniteNumberException(double offendingNumber)
            : base("Arg_NotFiniteNumberException")
        {
            _offendingNumber = offendingNumber;
        }

        public NotFiniteNumberException(string? message)
            : base(message)
        {
            _offendingNumber = 0;
        }

        public NotFiniteNumberException(string? message, Exception? innerException)
            : base(message, innerException)
        {
            _offendingNumber = 0;
        }

        public NotFiniteNumberException(string? message, double offendingNumber)
            : base(message)
        {
            _offendingNumber = offendingNumber;
        }

        public NotFiniteNumberException(string? message, double offendingNumber, Exception? innerException)
            : base(message, innerException)
        {
            _offendingNumber = offendingNumber;
        }

        public double OffendingNumber => _offendingNumber;

        [Obsolete("This API supports obsolete formatter-based serialization.", DiagnosticId = "SYSLIB0051")]
        public override void GetObjectData(SerializationInfo info, StreamingContext context)
        {
            info.AddValue(nameof(OffendingNumber), _offendingNumber, typeof(double));
        }
    }

    public partial struct ValueTuple
    {
        public bool Equals(ValueTuple other) => true;

        public int CompareTo(ValueTuple other) => 0;

        public override int GetHashCode() => 0;

        public override string ToString() => "()";

        public static ValueTuple<T1, T2, T3, T4, T5, T6> Create<T1, T2, T3, T4, T5, T6>(
            T1 item1, T2 item2, T3 item3, T4 item4, T5 item5, T6 item6) =>
            new ValueTuple<T1, T2, T3, T4, T5, T6>(item1, item2, item3, item4, item5, item6);

        public static ValueTuple<T1, T2, T3, T4, T5, T6, T7> Create<T1, T2, T3, T4, T5, T6, T7>(
            T1 item1, T2 item2, T3 item3, T4 item4, T5 item5, T6 item6, T7 item7) =>
            new ValueTuple<T1, T2, T3, T4, T5, T6, T7>(item1, item2, item3, item4, item5, item6, item7);

        public static ValueTuple<T1, T2, T3, T4, T5, T6, T7, ValueTuple<T8>> Create<T1, T2, T3, T4, T5, T6, T7, T8>(
            T1 item1, T2 item2, T3 item3, T4 item4, T5 item5, T6 item6, T7 item7, T8 item8) =>
            new ValueTuple<T1, T2, T3, T4, T5, T6, T7, ValueTuple<T8>>(
                item1, item2, item3, item4, item5, item6, item7, new ValueTuple<T8>(item8));
    }

    public class Lazy<T, TMetadata> : Lazy<T>
    {
        public Lazy(Func<T> valueFactory, TMetadata metadata)
            : base(valueFactory)
        {
            Metadata = metadata;
        }

        public Lazy(Func<T> valueFactory, TMetadata metadata, LazyThreadSafetyMode mode)
            : base(valueFactory, mode)
        {
            Metadata = metadata;
        }

        public Lazy(Func<T> valueFactory, TMetadata metadata, bool isThreadSafe)
            : base(valueFactory, isThreadSafe)
        {
            Metadata = metadata;
        }

        public Lazy(TMetadata metadata)
        {
            Metadata = metadata;
        }

        public Lazy(TMetadata metadata, LazyThreadSafetyMode mode)
            : base(mode)
        {
            Metadata = metadata;
        }

        public Lazy(TMetadata metadata, bool isThreadSafe)
            : base(isThreadSafe)
        {
            Metadata = metadata;
        }

        public TMetadata Metadata { get; }
    }

    public static partial class StringNormalizationExtensions
    {
        public static bool IsNormalized(this ReadOnlySpan<char> source, NormalizationForm normalizationForm = NormalizationForm.FormC) =>
            NormalizationNative.IsNormalized(source, (int)normalizationForm);

        public static bool IsNormalized(this string strInput) =>
            IsNormalized(strInput, NormalizationForm.FormC);

        public static bool IsNormalized(this string strInput, NormalizationForm normalizationForm)
        {
            ArgumentNullException.ThrowIfNull(strInput);
            return strInput.AsSpan().IsNormalized(normalizationForm);
        }

        public static string Normalize(this string strInput) =>
            Normalize(strInput, NormalizationForm.FormC);

        public static string Normalize(this string strInput, NormalizationForm normalizationForm)
        {
            ArgumentNullException.ThrowIfNull(strInput);
            return NormalizationNative.Normalize(strInput, (int)normalizationForm);
        }
    }
}

namespace System.Text
{
}

namespace System.Numerics
{
    public readonly struct TotalOrderIeee754Comparer<T>
        : IComparer<T>, IEqualityComparer<T>, IEquatable<TotalOrderIeee754Comparer<T>>
        where T : IFloatingPointIeee754<T>?
    {
        public bool Equals(TotalOrderIeee754Comparer<T> other) => true;

        public bool Equals(T? x, T? y) => Compare(x, y) == 0;

        public int Compare(T? x, T? y)
        {
            if (x is null)
            {
                return y is null ? 0 : -1;
            }

            if (y is null)
            {
                return 1;
            }

            if (T.IsNaN(x))
            {
                if (T.IsNaN(y))
                {
                    return 0;
                }

                return T.IsNegative(x) ? -1 : 1;
            }

            if (T.IsNaN(y))
            {
                return T.IsNegative(y) ? 1 : -1;
            }

            if (x == T.Zero && y == T.Zero)
            {
                bool xNeg = T.IsNegative(x);
                bool yNeg = T.IsNegative(y);
                if (xNeg == yNeg)
                {
                    return 0;
                }

                return xNeg ? -1 : 1;
            }

            return x.CompareTo(y);
        }

        public override int GetHashCode() => typeof(TotalOrderIeee754Comparer<T>).GetHashCode();

        public int GetHashCode(T obj)
        {
            if (obj is null)
            {
                return 0;
            }

            if (T.IsNaN(obj))
            {
                return T.IsNegative(obj) ? int.MinValue : int.MaxValue;
            }

            if (obj == T.Zero)
            {
                return T.IsNegative(obj) ? -1 : 1;
            }

            return obj.GetHashCode();
        }
    }
}

namespace System.Globalization
{
    public static partial class CharUnicodeInfo
    {
        public static UnicodeCategory GetUnicodeCategory(string s, int index)
        {
            ArgumentNullException.ThrowIfNull(s);
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, s.Length);
            return GetUnicodeCategory(s[index]);
        }

        public static double GetNumericValue(char ch) => UnicodeNumericData.GetNumericValue(ch);

        public static double GetNumericValue(string s, int index)
        {
            ArgumentNullException.ThrowIfNull(s);
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, s.Length);
            return GetNumericValue(s[index]);
        }

        public static int GetDecimalDigitValue(char ch) => UnicodeNumericData.GetDecimalDigitValue(ch);

        public static int GetDecimalDigitValue(string s, int index)
        {
            ArgumentNullException.ThrowIfNull(s);
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, s.Length);
            return GetDecimalDigitValue(s[index]);
        }

        public static int GetDigitValue(char ch) => UnicodeNumericData.GetDigitValue(ch);

        public static int GetDigitValue(string s, int index)
        {
            ArgumentNullException.ThrowIfNull(s);
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, s.Length);
            return GetDigitValue(s[index]);
        }
    }

    public partial class StringInfo
    {
        public override bool Equals(object? value) =>
            value is StringInfo other && string.Equals(String, other.String, StringComparison.Ordinal);

        public override int GetHashCode() => String.GetHashCode();

        public static int GetNextTextElementLength(string str)
        {
            ArgumentNullException.ThrowIfNull(str);
            return GetNextTextElementLength(str, 0);
        }

        public static string GetNextTextElement(string str)
        {
            ArgumentNullException.ThrowIfNull(str);
            return GetNextTextElement(str, 0);
        }

        public static string GetNextTextElement(string str, int index)
        {
            ArgumentNullException.ThrowIfNull(str);
            int length = GetNextTextElementLength(str, index);
            return str.Substring(index, length);
        }

        public string SubstringByTextElements(int startingTextElement) =>
            SubstringByTextElements(startingTextElement, LengthInTextElements - startingTextElement);

        public string SubstringByTextElements(int startingTextElement, int lengthInTextElements)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(startingTextElement);
            ArgumentOutOfRangeException.ThrowIfNegative(lengthInTextElements);

            int[] indices = ParseCombiningCharacters(String);
            if (startingTextElement >= indices.Length)
            {
                if (startingTextElement == indices.Length && lengthInTextElements == 0)
                    return string.Empty;
                throw new ArgumentOutOfRangeException(nameof(startingTextElement));
            }

            if (lengthInTextElements > indices.Length - startingTextElement)
                throw new ArgumentOutOfRangeException(nameof(lengthInTextElements));

            if (lengthInTextElements == 0)
                return string.Empty;

            int startIndex = indices[startingTextElement];
            int endElement = startingTextElement + lengthInTextElements;
            int endIndex = endElement == indices.Length ? String.Length : indices[endElement];
            return String.Substring(startIndex, endIndex - startIndex);
        }
    }
}
