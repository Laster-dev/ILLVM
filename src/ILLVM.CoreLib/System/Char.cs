using System.Globalization;
using System.Runtime.CompilerServices;

namespace System
{
    /// <summary>表示一个 UTF-16 代码单元字符（与官方 .NET 11 System.Char 100% 对齐）。</summary>
    public struct Char : IComparable<char>, IEquatable<char>
    {
        public const char MaxValue = '\uFFFF';
        public const char MinValue = '\0';

        public int CompareTo(char value) => this - value;
        public bool Equals(char obj) => this == obj;
        public bool Equals(char other, StringComparison comparisonType)
        {
            if (this == other) return true;
            if (comparisonType == StringComparison.OrdinalIgnoreCase ||
                comparisonType == StringComparison.InvariantCultureIgnoreCase ||
                comparisonType == StringComparison.CurrentCultureIgnoreCase)
            {
                return ToUpperOrdinal(this) == ToUpperOrdinal(other);
            }
            return false;
        }

        public override int GetHashCode() => (int)this | ((int)this << 16);
        public TypeCode GetTypeCode() => TypeCode.Char;

        public override string ToString() => ToString(this);
        public string ToString(IFormatProvider provider) => ToString(this);

        public static string ToString(char c) => new string(c, 1);

        public static char Parse(string s)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (s.Length != 1) throw new ArgumentException("String must be exactly one character long.");
            return (char)s[0];
        }

        public static bool TryParse(string s, out char result)
        {
            if (s != null && s.Length == 1)
            {
                result = (char)s[0];
                return true;
            }
            result = '\0';
            return false;
        }

        /* === ASCII 快速判定（.NET 7~11 标准 API） === */
        public static bool IsAscii(char c) => (uint)c <= 127U;
        public static bool IsAsciiDigit(char c) => (uint)(c - '0') <= 9U;
        public static bool IsAsciiLetterLower(char c) => (uint)(c - 'a') <= 25U;
        public static bool IsAsciiLetterUpper(char c) => (uint)(c - 'A') <= 25U;
        public static bool IsAsciiLetter(char c) => IsAsciiLetterLower(c) || IsAsciiLetterUpper(c);
        public static bool IsAsciiLetterOrDigit(char c) => IsAsciiLetter(c) || IsAsciiDigit(c);
        public static bool IsAsciiHexDigitLower(char c) => IsAsciiDigit(c) || (uint)(c - 'a') <= 5U;
        public static bool IsAsciiHexDigitUpper(char c) => IsAsciiDigit(c) || (uint)(c - 'A') <= 5U;
        public static bool IsAsciiHexDigit(char c) => IsAsciiDigit(c) || (uint)(c - 'a') <= 5U || (uint)(c - 'A') <= 5U;
        public static bool IsBetween(char c, char minInclusive, char maxInclusive) => (uint)(c - minInclusive) <= (uint)(maxInclusive - minInclusive);

        /* === 字符分类 === */
        public static bool IsDigit(char c) => IsAsciiDigit(c);
        public static bool IsDigit(string s, int index) => IsDigit(CharAt(s, index));

        public static bool IsLetter(char c) => IsAsciiLetter(c);
        public static bool IsLetter(string s, int index) => IsLetter(CharAt(s, index));

        public static bool IsLetterOrDigit(char c) => IsAsciiLetterOrDigit(c);
        public static bool IsLetterOrDigit(string s, int index) => IsLetterOrDigit(CharAt(s, index));

        public static bool IsLower(char c) => IsAsciiLetterLower(c);
        public static bool IsLower(string s, int index) => IsLower(CharAt(s, index));

        public static bool IsUpper(char c) => IsAsciiLetterUpper(c);
        public static bool IsUpper(string s, int index) => IsUpper(CharAt(s, index));

        public static bool IsNumber(char c) => IsAsciiDigit(c);
        public static bool IsNumber(string s, int index) => IsNumber(CharAt(s, index));

        public static bool IsControl(char c) => c < 0x20 || (c >= 0x7F && c <= 0x9F);
        public static bool IsControl(string s, int index) => IsControl(CharAt(s, index));

        public static bool IsWhiteSpace(char c)
            => c == ' ' || (c >= '\t' && c <= '\r') || c == '\u00A0' || c == '\u0085';
        public static bool IsWhiteSpace(string s, int index) => IsWhiteSpace(CharAt(s, index));

        public static bool IsSeparator(char c) => c == ' ' || c == '\u00A0';
        public static bool IsSeparator(string s, int index) => IsSeparator(CharAt(s, index));

        public static bool IsPunctuation(char c)
            => (c >= '!' && c <= '/') || (c >= ':' && c <= '@') || (c >= '[' && c <= '`') || (c >= '{' && c <= '~');
        public static bool IsPunctuation(string s, int index) => IsPunctuation(CharAt(s, index));

        public static bool IsSymbol(char c)
            => c == '$' || c == '+' || c == '<' || c == '=' || c == '>' || c == '^' || c == '`' || c == '|' || c == '~';
        public static bool IsSymbol(string s, int index) => IsSymbol(CharAt(s, index));

        public static bool IsHighSurrogate(char c) => c >= '\uD800' && c <= '\uDBFF';
        public static bool IsHighSurrogate(string s, int index) => IsHighSurrogate(CharAt(s, index));

        public static bool IsLowSurrogate(char c) => c >= '\uDC00' && c <= '\uDFFF';
        public static bool IsLowSurrogate(string s, int index) => IsLowSurrogate(CharAt(s, index));

        public static bool IsSurrogate(char c) => c >= '\uD800' && c <= '\uDFFF';
        public static bool IsSurrogate(string s, int index) => IsSurrogate(CharAt(s, index));

        public static bool IsSurrogatePair(char highSurrogate, char lowSurrogate)
            => IsHighSurrogate(highSurrogate) && IsLowSurrogate(lowSurrogate);

        public static bool IsSurrogatePair(string s, int index)
        {
            if (s == null) throw new ArgumentNullException("s");
            if ((uint)index >= (uint)s.Length) throw new ArgumentOutOfRangeException("index");
            if (index + 1 >= s.Length) return false;
            return IsSurrogatePair((char)s[index], (char)s[index + 1]);
        }

        public static UnicodeCategory GetUnicodeCategory(char c)
        {
            if (IsUpper(c)) return UnicodeCategory.UppercaseLetter;
            if (IsLower(c)) return UnicodeCategory.LowercaseLetter;
            if (IsDigit(c)) return UnicodeCategory.DecimalDigitNumber;
            if (IsControl(c)) return UnicodeCategory.Control;
            if (IsSeparator(c)) return UnicodeCategory.SpaceSeparator;
            if (IsSurrogate(c)) return UnicodeCategory.Surrogate;
            if (IsSymbol(c)) return UnicodeCategory.OtherSymbol;
            if (IsPunctuation(c)) return UnicodeCategory.OtherPunctuation;
            return UnicodeCategory.OtherNotAssigned;
        }

        public static UnicodeCategory GetUnicodeCategory(string s, int index) => GetUnicodeCategory(CharAt(s, index));

        public static double GetNumericValue(char c) => IsAsciiDigit(c) ? (double)(c - '0') : -1.0;
        public static double GetNumericValue(string s, int index) => GetNumericValue(CharAt(s, index));

        /* === 大小写转换 === */
        public static unsafe char ToUpper(char c)
        {
            if (c <= 0x7F) return IsAsciiLetterLower(c) ? (char)(c - 32) : c;
            return RuntimeHelpers.NlsChangeCaseChar(c, 1, null);
        }

        public static unsafe char ToUpper(char c, CultureInfo culture)
        {
            if (culture == null) throw new ArgumentNullException("culture");
            string name = culture.Name;
            if (string.IsNullOrEmpty(name)) return ToUpper(c);
            fixed (char* pLoc = name)
                return RuntimeHelpers.NlsChangeCaseChar(c, 1, pLoc);
        }

        public static char ToUpperInvariant(char c) => ToUpper(c);
        public static char ToUpperOrdinal(char c) => ToUpper(c);

        public static unsafe char ToLower(char c)
        {
            if (c <= 0x7F) return IsAsciiLetterUpper(c) ? (char)(c + 32) : c;
            return RuntimeHelpers.NlsChangeCaseChar(c, 0, null);
        }

        public static unsafe char ToLower(char c, CultureInfo culture)
        {
            if (culture == null) throw new ArgumentNullException("culture");
            string name = culture.Name;
            if (string.IsNullOrEmpty(name)) return ToLower(c);
            fixed (char* pLoc = name)
                return RuntimeHelpers.NlsChangeCaseChar(c, 0, pLoc);
        }

        public static char ToLowerInvariant(char c) => ToLower(c);
        public static char ToLowerOrdinal(char c) => ToLower(c);

        /* === UTF-32 转换 === */
        public static int ConvertToUtf32(char highSurrogate, char lowSurrogate)
        {
            if (!IsHighSurrogate(highSurrogate)) throw new ArgumentOutOfRangeException("highSurrogate");
            if (!IsLowSurrogate(lowSurrogate)) throw new ArgumentOutOfRangeException("lowSurrogate");
            return ((highSurrogate - 0xD800) << 10) + (lowSurrogate - 0xDC00) + 0x10000;
        }

        public static int ConvertToUtf32(string s, int index)
        {
            char c = CharAt(s, index);
            if (IsHighSurrogate(c))
            {
                if (index + 1 >= s.Length) throw new ArgumentException("Invalid surrogate pair.");
                return ConvertToUtf32(c, (char)s[index + 1]);
            }
            return c;
        }

        public static string ConvertFromUtf32(int utf32)
        {
            if (utf32 < 0 || utf32 > 0x10FFFF || (utf32 >= 0xD800 && utf32 <= 0xDFFF))
                throw new ArgumentOutOfRangeException("utf32");
            if (utf32 < 0x10000) return ToString((char)utf32);
            utf32 -= 0x10000;
            char hi = (char)((utf32 >> 10) + 0xD800);
            char lo = (char)((utf32 & 0x3FF) + 0xDC00);
            return ToString(hi) + ToString(lo);
        }

        private static char CharAt(string s, int index)
        {
            if (s == null) throw new ArgumentNullException("s");
            if ((uint)index >= (uint)s.Length) throw new ArgumentOutOfRangeException("index");
            return (char)s[index];
        }
    }
}
