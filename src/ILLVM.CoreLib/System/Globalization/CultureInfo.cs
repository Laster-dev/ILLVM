using System;

using System.Runtime.CompilerServices;

namespace System.Globalization
{
    /// <summary>定义与区域性相关的文本属性与大小写转换规则（与 .NET 11 System.Globalization.TextInfo 对齐）。</summary>
    public partial class TextInfo : IEquatable<TextInfo>
    {
        private readonly string _cultureName;
        private string _listSeparator;
        private readonly bool _isReadOnly;

        internal TextInfo(string cultureName, string listSeparator, bool isReadOnly)
        {
            _cultureName = cultureName ?? "";
            _listSeparator = listSeparator ?? ",";
            _isReadOnly = isReadOnly;
        }

        public string CultureName => _cultureName;

        public bool IsReadOnly => _isReadOnly;

        public string ListSeparator
        {
            get => _listSeparator;
            set
            {
                if (_isReadOnly) throw new InvalidOperationException("Instance is read-only.");
                if (value == null) throw new ArgumentNullException("value");
                _listSeparator = value;
            }
        }

        public bool IsRightToLeft
        {
            get
            {
                if (_cultureName.Length < 2) return false;
                char c0 = ToLowerAscii(_cultureName[0]);
                char c1 = ToLowerAscii(_cultureName[1]);
                bool boundary = _cultureName.Length == 2 || _cultureName[2] == '-';
                if (!boundary) return false;
                return (c0 == 'a' && c1 == 'r')
                    || (c0 == 'h' && c1 == 'e')
                    || (c0 == 'f' && c1 == 'a')
                    || (c0 == 'u' && c1 == 'r');
            }
        }

        private bool IsTurkic => _cultureName.Length >= 2 &&
            ((ToLowerAscii(_cultureName[0]) == 't' && ToLowerAscii(_cultureName[1]) == 'r') ||
             (ToLowerAscii(_cultureName[0]) == 'a' && ToLowerAscii(_cultureName[1]) == 'z'));

        public unsafe char ToLower(char c)
        {
            if (c <= 0x7F && !IsTurkic)
                return (c >= 'A' && c <= 'Z') ? (char)(c + 32) : c;
            fixed (char* pLoc = _cultureName)
                return RuntimeHelpers.NlsChangeCaseChar(c, 0, pLoc);
        }

        public unsafe string ToLower(string str)
        {
            if (str == null) throw new ArgumentNullException("str");
            int len = str.Length;
            if (len == 0) return "";
            if (!IsTurkic && IsAllAscii(str))
            {
                char[] chars = new char[len];
                for (int i = 0; i < len; i++)
                {
                    char c = str[i];
                    chars[i] = (c >= 'A' && c <= 'Z') ? (char)(c + 32) : c;
                }
                return new string(chars, 0, len);
            }
            fixed (char* pLoc = _cultureName)
            fixed (char* pSrc = str)
            {
                int needed = RuntimeHelpers.NlsChangeCase(pLoc, 0, 1, pSrc, len, null, 0);
                if (needed <= 0) return str;
                char[] dst = new char[needed];
                fixed (char* pDst = dst)
                {
                    int written = RuntimeHelpers.NlsChangeCase(pLoc, 0, 1, pSrc, len, pDst, needed);
                    return new string(pDst, 0, written > 0 ? written : needed);
                }
            }
        }

        public unsafe char ToUpper(char c)
        {
            if (c <= 0x7F && !IsTurkic)
                return (c >= 'a' && c <= 'z') ? (char)(c - 32) : c;
            fixed (char* pLoc = _cultureName)
                return RuntimeHelpers.NlsChangeCaseChar(c, 1, pLoc);
        }

        public unsafe string ToUpper(string str)
        {
            if (str == null) throw new ArgumentNullException("str");
            int len = str.Length;
            if (len == 0) return "";
            if (!IsTurkic && IsAllAscii(str))
            {
                char[] chars = new char[len];
                for (int i = 0; i < len; i++)
                {
                    char c = str[i];
                    chars[i] = (c >= 'a' && c <= 'z') ? (char)(c - 32) : c;
                }
                return new string(chars, 0, len);
            }
            fixed (char* pLoc = _cultureName)
            fixed (char* pSrc = str)
            {
                int needed = RuntimeHelpers.NlsChangeCase(pLoc, 1, 1, pSrc, len, null, 0);
                if (needed <= 0) return str;
                char[] dst = new char[needed];
                fixed (char* pDst = dst)
                {
                    int written = RuntimeHelpers.NlsChangeCase(pLoc, 1, 1, pSrc, len, pDst, needed);
                    return new string(pDst, 0, written > 0 ? written : needed);
                }
            }
        }

        private static bool IsAllAscii(string s)
        {
            for (int i = 0; i < s.Length; i++)
                if (s[i] > 0x7F) return false;
            return true;
        }

        /// <summary>将指定字符串转换为词首字母大写形式（保留全大写缩略词，与 .NET TextInfo.ToTitleCase 一致）。</summary>
        public string ToTitleCase(string str)
        {
            if (str == null) throw new ArgumentNullException("str");
            int len = str.Length;
            if (len == 0) return "";

            char[] result = new char[len];
            int i = 0;
            while (i < len)
            {
                char c = str[i];
                if (!IsCasedLetter(c))
                {
                    result[i] = c;
                    i++;
                    continue;
                }

                // 扫描整个单词以检测是否为全大写缩略词
                int start = i;
                bool allUpper = true;
                while (i < len && IsWordChar(str[i]))
                {
                    if (IsLowerLetter(str[i])) allUpper = false;
                    i++;
                }

                if (allUpper)
                {
                    for (int k = start; k < i; k++) result[k] = str[k];
                }
                else
                {
                    result[start] = ToUpper(str[start]);
                    for (int k = start + 1; k < i; k++) result[k] = ToLower(str[k]);
                }
            }
            return new string(result, 0, len);
        }

        public static TextInfo ReadOnly(TextInfo textInfo)
        {
            if (textInfo == null) throw new ArgumentNullException("textInfo");
            if (textInfo._isReadOnly) return textInfo;
            return new TextInfo(textInfo._cultureName, textInfo._listSeparator, true);
        }

        public virtual object Clone() => new TextInfo(_cultureName, _listSeparator, false);

        public bool Equals(TextInfo other)
            => other != null && CultureInfo.EqualsOrdinalIgnoreCase(_cultureName, other._cultureName);

        public override int GetHashCode() => CultureInfo.HashOrdinalIgnoreCase(_cultureName);

        public override string ToString() => "TextInfo - " + _cultureName;

        private static char ToLowerAscii(char c) => (c >= 'A' && c <= 'Z') ? (char)(c + 32) : c;

        private static bool IsLowerLetter(char c)
            => (c >= 'a' && c <= 'z') || (c >= '\u00E0' && c <= '\u00F6') || (c >= '\u00F8' && c <= '\u00FE');

        private static bool IsUpperLetter(char c)
            => (c >= 'A' && c <= 'Z') || (c >= '\u00C0' && c <= '\u00D6') || (c >= '\u00D8' && c <= '\u00DE');

        private static bool IsCasedLetter(char c) => IsLowerLetter(c) || IsUpperLetter(c);

        private static bool IsWordChar(char c) => IsCasedLetter(c) || (c >= '0' && c <= '9') || c == '\'';
    }

    /// <summary>实现区分区域性的字符串比较与搜索操作（与 .NET 11 System.Globalization.CompareInfo 对齐）。</summary>
    public partial class CompareInfo : IEquatable<CompareInfo>
    {
        private readonly string _name;

        internal CompareInfo(string name)
        {
            _name = name ?? "";
        }

        public string Name => _name;

        public static CompareInfo GetCompareInfo(string name)
        {
            if (name == null) throw new ArgumentNullException("name");
            return CultureInfo.GetCultureInfo(name).CompareInfo;
        }

        /* === Compare === */

        public int Compare(string string1, string string2)
            => Compare(string1, string2, CompareOptions.None);

        public int Compare(string string1, string string2, CompareOptions options)
        {
            if (string1 == null) return string2 == null ? 0 : -1;
            if (string2 == null) return 1;
            return CompareCore(string1, 0, string1.Length, string2, 0, string2.Length, options);
        }

        public int Compare(string string1, int offset1, string string2, int offset2, CompareOptions options)
        {
            if (string1 == null && string2 == null) return 0;
            if (string1 == null) return -1;
            if (string2 == null) return 1;
            if (offset1 < 0 || offset1 > string1.Length) throw new ArgumentOutOfRangeException("offset1");
            if (offset2 < 0 || offset2 > string2.Length) throw new ArgumentOutOfRangeException("offset2");
            return CompareCore(string1, offset1, string1.Length - offset1, string2, offset2, string2.Length - offset2, options);
        }

        public int Compare(string string1, int offset1, int length1, string string2, int offset2, int length2, CompareOptions options)
        {
            if (string1 == null && string2 == null) return 0;
            if (string1 == null) return -1;
            if (string2 == null) return 1;
            if (offset1 < 0 || length1 < 0 || offset1 > string1.Length - length1) throw new ArgumentOutOfRangeException("offset1");
            if (offset2 < 0 || length2 < 0 || offset2 > string2.Length - length2) throw new ArgumentOutOfRangeException("offset2");
            return CompareCore(string1, offset1, length1, string2, offset2, length2, options);
        }

        public unsafe int Compare(ReadOnlySpan<char> string1, ReadOnlySpan<char> string2, CompareOptions options = CompareOptions.None)
        {
            if (options == CompareOptions.Ordinal)
                return CompareOrdinalSpan(string1, string2);
            char* p1 = (char*)string1._ptr;
            char* p2 = (char*)string2._ptr;
            if (options == CompareOptions.OrdinalIgnoreCase)
                return RuntimeHelpers.NlsCompareOrdinal(p1, string1.Length, p2, string2.Length, 1);
            fixed (char* pLoc = _name)
                return RuntimeHelpers.NlsCompareString(pLoc, ToWin32CompareFlags(options), p1, string1.Length, p2, string2.Length);
        }

        /* === IndexOf / LastIndexOf === */

        public int IndexOf(string source, string value)
            => IndexOf(source, value, CompareOptions.None);

        public int IndexOf(string source, string value, CompareOptions options)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (value == null) throw new ArgumentNullException("value");
            return IndexOf(source, value, 0, source.Length, options);
        }

        public int IndexOf(string source, string value, int startIndex, CompareOptions options)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (value == null) throw new ArgumentNullException("value");
            if (startIndex < 0 || startIndex > source.Length) throw new ArgumentOutOfRangeException("startIndex");
            return IndexOf(source, value, startIndex, source.Length - startIndex, options);
        }

        public int IndexOf(string source, string value, int startIndex, int count, CompareOptions options)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (value == null) throw new ArgumentNullException("value");
            if (startIndex < 0 || count < 0 || startIndex > source.Length - count)
                throw new ArgumentOutOfRangeException("count");

            int valueLen = value.Length;
            if (valueLen == 0) return startIndex;
            if (valueLen > count) return -1;

            bool ignoreCase = (options & (CompareOptions.IgnoreCase | CompareOptions.OrdinalIgnoreCase)) != 0;
            int lastStart = startIndex + count - valueLen;
            for (int i = startIndex; i <= lastStart; i++)
            {
                if (MatchAt(source, i, value, valueLen, ignoreCase))
                    return i;
            }
            return -1;
        }

        public int IndexOf(string source, char value)
            => IndexOf(source, value, CompareOptions.None);

        public int IndexOf(string source, char value, CompareOptions options)
        {
            if (source == null) throw new ArgumentNullException("source");
            return IndexOf(source, value, 0, source.Length, options);
        }

        public int IndexOf(string source, char value, int startIndex, int count, CompareOptions options)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (startIndex < 0 || count < 0 || startIndex > source.Length - count)
                throw new ArgumentOutOfRangeException("count");

            bool ignoreCase = (options & (CompareOptions.IgnoreCase | CompareOptions.OrdinalIgnoreCase)) != 0;
            char target = ignoreCase ? FoldUpper(value) : value;
            int end = startIndex + count;
            for (int i = startIndex; i < end; i++)
            {
                char c = ignoreCase ? FoldUpper(source[i]) : source[i];
                if (c == target) return i;
            }
            return -1;
        }

        public int IndexOf(ReadOnlySpan<char> source, ReadOnlySpan<char> value, CompareOptions options = CompareOptions.None)
        {
            if (value.IsEmpty) return 0;
            if (value.Length > source.Length) return -1;

            bool ignoreCase = (options & (CompareOptions.IgnoreCase | CompareOptions.OrdinalIgnoreCase)) != 0;
            int lastStart = source.Length - value.Length;
            for (int i = 0; i <= lastStart; i++)
            {
                bool match = true;
                for (int j = 0; j < value.Length; j++)
                {
                    if (!CharsEqual(source[i + j], value[j], ignoreCase))
                    {
                        match = false;
                        break;
                    }
                }
                if (match) return i;
            }
            return -1;
        }

        public int LastIndexOf(string source, string value, CompareOptions options)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (value == null) throw new ArgumentNullException("value");
            int valueLen = value.Length;
            if (valueLen == 0) return source.Length > 0 ? source.Length - 1 : 0;
            if (valueLen > source.Length) return -1;

            bool ignoreCase = (options & (CompareOptions.IgnoreCase | CompareOptions.OrdinalIgnoreCase)) != 0;
            for (int i = source.Length - valueLen; i >= 0; i--)
            {
                if (MatchAt(source, i, value, valueLen, ignoreCase))
                    return i;
            }
            return -1;
        }

        /* === IsPrefix / IsSuffix === */

        public bool IsPrefix(string source, string prefix)
            => IsPrefix(source, prefix, CompareOptions.None);

        public bool IsPrefix(string source, string prefix, CompareOptions options)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (prefix == null) throw new ArgumentNullException("prefix");
            if (prefix.Length == 0) return true;
            if (prefix.Length > source.Length) return false;
            bool ignoreCase = (options & (CompareOptions.IgnoreCase | CompareOptions.OrdinalIgnoreCase)) != 0;
            return MatchAt(source, 0, prefix, prefix.Length, ignoreCase);
        }

        public bool IsPrefix(ReadOnlySpan<char> source, ReadOnlySpan<char> prefix, CompareOptions options = CompareOptions.None)
        {
            if (prefix.IsEmpty) return true;
            if (prefix.Length > source.Length) return false;
            bool ignoreCase = (options & (CompareOptions.IgnoreCase | CompareOptions.OrdinalIgnoreCase)) != 0;
            for (int i = 0; i < prefix.Length; i++)
            {
                if (!CharsEqual(source[i], prefix[i], ignoreCase)) return false;
            }
            return true;
        }

        public bool IsSuffix(string source, string suffix)
            => IsSuffix(source, suffix, CompareOptions.None);

        public bool IsSuffix(string source, string suffix, CompareOptions options)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (suffix == null) throw new ArgumentNullException("suffix");
            if (suffix.Length == 0) return true;
            if (suffix.Length > source.Length) return false;
            bool ignoreCase = (options & (CompareOptions.IgnoreCase | CompareOptions.OrdinalIgnoreCase)) != 0;
            return MatchAt(source, source.Length - suffix.Length, suffix, suffix.Length, ignoreCase);
        }

        public bool IsSuffix(ReadOnlySpan<char> source, ReadOnlySpan<char> suffix, CompareOptions options = CompareOptions.None)
        {
            if (suffix.IsEmpty) return true;
            if (suffix.Length > source.Length) return false;
            bool ignoreCase = (options & (CompareOptions.IgnoreCase | CompareOptions.OrdinalIgnoreCase)) != 0;
            int offset = source.Length - suffix.Length;
            for (int i = 0; i < suffix.Length; i++)
            {
                if (!CharsEqual(source[offset + i], suffix[i], ignoreCase)) return false;
            }
            return true;
        }

        public bool Equals(CompareInfo other)
            => other != null && CultureInfo.EqualsOrdinalIgnoreCase(_name, other._name);

        public override int GetHashCode() => CultureInfo.HashOrdinalIgnoreCase(_name);

        public override string ToString() => "CompareInfo - " + _name;

        /* === 内部比较辅助 === */

        private static uint ToWin32CompareFlags(CompareOptions options)
        {
            uint flags = 0;
            if ((options & CompareOptions.IgnoreCase) != 0) flags |= 0x00000001u; // NORM_IGNORECASE
            if ((options & CompareOptions.IgnoreNonSpace) != 0) flags |= 0x00000002u; // NORM_IGNORENONSPACE
            if ((options & CompareOptions.IgnoreSymbols) != 0) flags |= 0x00000004u; // NORM_IGNORESYMBOLS
            if ((options & CompareOptions.IgnoreKanaType) != 0) flags |= 0x00010000u; // NORM_IGNOREKANATYPE
            if ((options & CompareOptions.IgnoreWidth) != 0) flags |= 0x00020000u; // NORM_IGNOREWIDTH
            if ((options & CompareOptions.StringSort) != 0) flags |= 0x00001000u; // SORT_STRINGSORT
            return flags;
        }

        private unsafe int CompareCore(string s1, int o1, int l1, string s2, int o2, int l2, CompareOptions options)
        {
            if (options == CompareOptions.Ordinal)
            {
                int minLen = l1 < l2 ? l1 : l2;
                for (int k = 0; k < minLen; k++)
                {
                    int diff = s1[o1 + k] - s2[o2 + k];
                    if (diff != 0) return diff;
                }
                return l1 - l2;
            }
            if (options == CompareOptions.OrdinalIgnoreCase)
            {
                fixed (char* p1 = s1)
                fixed (char* p2 = s2)
                    return RuntimeHelpers.NlsCompareOrdinal(p1 + o1, l1, p2 + o2, l2, 1);
            }
            fixed (char* pLoc = _name)
            fixed (char* p1 = s1)
            fixed (char* p2 = s2)
                return RuntimeHelpers.NlsCompareString(pLoc, ToWin32CompareFlags(options), p1 + o1, l1, p2 + o2, l2);
        }

        private static int CompareOrdinalSpan(ReadOnlySpan<char> s1, ReadOnlySpan<char> s2)
        {
            int minLen = s1.Length < s2.Length ? s1.Length : s2.Length;
            for (int k = 0; k < minLen; k++)
            {
                int diff = s1[k] - s2[k];
                if (diff != 0) return diff;
            }
            return s1.Length - s2.Length;
        }

        private static bool MatchAt(string source, int offset, string pattern, int patternLen, bool ignoreCase)
        {
            for (int j = 0; j < patternLen; j++)
            {
                if (!CharsEqual(source[offset + j], pattern[j], ignoreCase))
                    return false;
            }
            return true;
        }

        private static bool CharsEqual(char c1, char c2, bool ignoreCase)
        {
            if (c1 == c2) return true;
            if (!ignoreCase) return false;
            return FoldUpper(c1) == FoldUpper(c2);
        }

        private static char FoldUpper(char c)
        {
            if (c >= 'a' && c <= 'z') return (char)(c - 32);
            if ((c >= '\u00E0' && c <= '\u00F6') || (c >= '\u00F8' && c <= '\u00FE'))
                return (char)(c - 32);
            return c;
        }

        private static int CaseWeight(char c)
        {
            // .NET 语言学排序默认小写排在大写之前（'a' < 'A'）
            if ((c >= 'a' && c <= 'z') || (c >= '\u00E0' && c <= '\u00F6') || (c >= '\u00F8' && c <= '\u00FE'))
                return 0;
            return 1;
        }

        private static bool IsIgnorableSymbol(char c)
            => char.IsWhiteSpace(c) || char.IsPunctuation(c) || char.IsSymbol(c);
    }

    /// <summary>提供有关特定区域性的信息（与 .NET 11 System.Globalization.CultureInfo 对齐，零 GC/零反射/零 ARC 泄漏）。</summary>
    public sealed partial class DateTimeFormatInfo : IFormatProvider
    {
        public string ShortDatePattern { get; set; } = "yyyy-MM-dd";
        public string LongDatePattern { get; set; } = "yyyy-MM-dd";
        public string ShortTimePattern { get; set; } = "HH:mm";
        public string LongTimePattern { get; set; } = "HH:mm:ss";
        public DayOfWeek FirstDayOfWeek { get; set; } = DayOfWeek.Sunday;
        public string[] DayNames { get; set; } = new[] { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };
        public string[] AbbreviatedDayNames { get; set; } = new[] { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };
        public string[] ShortestDayNames { get; set; } = new[] { "Su", "Mo", "Tu", "We", "Th", "Fr", "Sa" };
        public string[] MonthNames { get; set; } = new[] { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December", "" };
        public string[] AbbreviatedMonthNames { get; set; } = new[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec", "" };
        public string GetAbbreviatedDayName(DayOfWeek dayofweek) => AbbreviatedDayNames[(int)dayofweek];
        public string GetDayName(DayOfWeek dayofweek) => DayNames[(int)dayofweek];
        public string GetAbbreviatedMonthName(int month) => AbbreviatedMonthNames[month - 1];
        public string GetMonthName(int month) => MonthNames[month - 1];
        public object GetFormat(Type formatType) => this;
    }

    public partial class CultureInfo : IFormatProvider, IEquatable<CultureInfo>
    {
        private static CultureInfo s_invariant;
        private static CultureInfo s_currentCulture;
        private static CultureInfo s_currentUICulture;

        private readonly string _name;
        private readonly string _twoLetterIsoLanguageName;
        private readonly string _displayName;
        private readonly string _englishName;
        private readonly string _nativeName;
        private readonly bool _isNeutralCulture;
        private readonly bool _isReadOnly;
        private TextInfo _textInfo;
        private CompareInfo _compareInfo;
        private DateTimeFormatInfo _dateTimeFormat;
        public virtual DateTimeFormatInfo DateTimeFormat
        {
            get => _dateTimeFormat ?? (_dateTimeFormat = new DateTimeFormatInfo());
            set => _dateTimeFormat = value ?? throw new ArgumentNullException(nameof(value));
        }

        public CultureInfo(string name) : this(name, false) { }

        public virtual object GetFormat(Type formatType) => null;

        public CultureInfo(string name, bool useUserOverride)
        {
            if (name == null) throw new ArgumentNullException("name");

            _isReadOnly = false;
            _ = useUserOverride;
            _name = NormalizeCultureName(name);

            if (_name.Length == 0)
            {
                _twoLetterIsoLanguageName = "iv";
                _displayName = "Invariant Language (Invariant Country)";
                _englishName = "Invariant Language (Invariant Country)";
                _nativeName = "Invariant Language (Invariant Country)";
                _isNeutralCulture = false;
            }
            else
            {
                ResolveMetadata(
                    _name,
                    out _twoLetterIsoLanguageName,
                    out _englishName,
                    out _nativeName,
                    out _isNeutralCulture);
                _displayName = _englishName;
            }
        }

        public static CultureInfo InvariantCulture
        {
            get
            {
                if (s_invariant == null) s_invariant = new CultureInfo("", true);
                return s_invariant;
            }
        }

        internal static CultureInfo CurrentCultureOrNull => s_currentCulture;

        public static CultureInfo CurrentCulture
        {
            get => s_currentCulture ?? InvariantCulture;
            set
            {
                if (value == null) throw new ArgumentNullException("value");
                s_currentCulture = value;
            }
        }

        public static CultureInfo CurrentUICulture
        {
            get => s_currentUICulture ?? InvariantCulture;
            set
            {
                if (value == null) throw new ArgumentNullException("value");
                s_currentUICulture = value;
            }
        }

        public static CultureInfo GetCultureInfo(string name)
        {
            if (name == null) throw new ArgumentNullException("name");
            if (name.Length == 0) return InvariantCulture;
            return new CultureInfo(name, true);
        }

        public static CultureInfo CreateSpecificCulture(string name)
        {
            if (name == null) throw new ArgumentNullException("name");
            string norm = NormalizeCultureName(name);
            if (norm.Length == 0) return InvariantCulture;
            if (EqualsOrdinalIgnoreCase(norm, "en")) return new CultureInfo("en-US", false);
            if (EqualsOrdinalIgnoreCase(norm, "zh") || EqualsOrdinalIgnoreCase(norm, "zh-Hans")) return new CultureInfo("zh-CN", false);
            if (EqualsOrdinalIgnoreCase(norm, "zh-Hant")) return new CultureInfo("zh-TW", false);
            if (EqualsOrdinalIgnoreCase(norm, "ja")) return new CultureInfo("ja-JP", false);
            if (EqualsOrdinalIgnoreCase(norm, "ko")) return new CultureInfo("ko-KR", false);
            if (EqualsOrdinalIgnoreCase(norm, "de")) return new CultureInfo("de-DE", false);
            if (EqualsOrdinalIgnoreCase(norm, "fr")) return new CultureInfo("fr-FR", false);
            if (EqualsOrdinalIgnoreCase(norm, "es")) return new CultureInfo("es-ES", false);
            if (EqualsOrdinalIgnoreCase(norm, "it")) return new CultureInfo("it-IT", false);
            if (EqualsOrdinalIgnoreCase(norm, "pt")) return new CultureInfo("pt-BR", false);
            if (EqualsOrdinalIgnoreCase(norm, "ru")) return new CultureInfo("ru-RU", false);
            return new CultureInfo(norm, false);
        }

        public static CultureInfo ReadOnly(CultureInfo ci)
        {
            if (ci == null) throw new ArgumentNullException("ci");
            if (ci._isReadOnly) return ci;
            return new CultureInfo(ci._name, true);
        }

        public string Name => _name;
        public string TwoLetterISOLanguageName => _twoLetterIsoLanguageName;
        public string DisplayName => _displayName;
        public string EnglishName => _englishName;
        public string NativeName => _nativeName;
        public bool IsNeutralCulture => _isNeutralCulture;
        public bool IsReadOnly => _isReadOnly;

        public CultureInfo Parent
        {
            get
            {
                if (_name.Length == 0) return InvariantCulture;
                int lastDash = LastIndexOfDash(_name);
                if (lastDash <= 0) return InvariantCulture;
                return GetCultureInfo(_name.Substring(0, lastDash));
            }
        }

        public TextInfo TextInfo
        {
            get
            {
                if (_textInfo == null)
                    _textInfo = new TextInfo(_name, ResolveListSeparator(_twoLetterIsoLanguageName), _isReadOnly);
                return _textInfo;
            }
        }

        public CompareInfo CompareInfo
        {
            get
            {
                if (_compareInfo == null)
                    _compareInfo = new CompareInfo(_name);
                return _compareInfo;
            }
        }

        public virtual object Clone() => new CultureInfo(_name, false);

        public bool Equals(CultureInfo other)
            => other != null && EqualsOrdinalIgnoreCase(_name, other._name);

        public override int GetHashCode() => HashOrdinalIgnoreCase(_name);

        public override string ToString() => _name;

        /* === BCP-47 名称规范化与常见区域性元数据解析 === */

        private static string NormalizeCultureName(string name)
        {
            if (name.Length == 0) return "";
            char[] buf = new char[name.Length];
            int segStart = 0;
            int segIndex = 0;

            for (int i = 0; i <= name.Length; i++)
            {
                bool isEnd = i == name.Length;
                char c = isEnd ? '-' : name[i];
                if (c == '_' || c == '-')
                {
                    int segLen = i - segStart;
                    FormatSubtag(name, segStart, segLen, segIndex, buf);
                    if (!isEnd) buf[i] = '-';
                    segStart = i + 1;
                    segIndex++;
                }
            }
            return new string(buf, 0, buf.Length);
        }

        private static void FormatSubtag(string src, int start, int len, int segIndex, char[] dst)
        {
            if (len <= 0) return;
            if (segIndex == 0)
            {
                // 语言子标签全小写（如 en, zh）
                for (int k = 0; k < len; k++) dst[start + k] = ToLowerAscii(src[start + k]);
            }
            else if (len == 4)
            {
                // 4 字母文字子标签首字母大写（如 Hans, Hant, Latn）
                dst[start] = ToUpperAscii(src[start]);
                for (int k = 1; k < len; k++) dst[start + k] = ToLowerAscii(src[start + k]);
            }
            else if (len == 2)
            {
                // 2 字母地区子标签全大写（如 US, CN, JP）
                for (int k = 0; k < len; k++) dst[start + k] = ToUpperAscii(src[start + k]);
            }
            else
            {
                for (int k = 0; k < len; k++) dst[start + k] = src[start + k];
            }
        }

        private static void ResolveMetadata(
            string normName,
            out string twoLetter,
            out string englishName,
            out string nativeName,
            out bool isNeutral)
        {
            int firstDash = IndexOfDash(normName);
            string lang = firstDash < 0 ? normName : normName.Substring(0, firstDash);
            twoLetter = lang.Length <= 2 ? lang : lang.Substring(0, 2);

            // 常见区域性完整名称映射
            if (EqualsOrdinalIgnoreCase(normName, "en"))
            {
                englishName = "English"; nativeName = "English"; isNeutral = true; return;
            }
            if (EqualsOrdinalIgnoreCase(normName, "en-US"))
            {
                englishName = "English (United States)"; nativeName = "English (United States)"; isNeutral = false; return;
            }
            if (EqualsOrdinalIgnoreCase(normName, "en-GB"))
            {
                englishName = "English (United Kingdom)"; nativeName = "English (United Kingdom)"; isNeutral = false; return;
            }
            if (EqualsOrdinalIgnoreCase(normName, "zh"))
            {
                englishName = "Chinese"; nativeName = "\u4E2D\u6587"; isNeutral = true; return;
            }
            if (EqualsOrdinalIgnoreCase(normName, "zh-Hans"))
            {
                englishName = "Chinese (Simplified)"; nativeName = "\u4E2D\u6587(\u7B80\u4F53)"; isNeutral = true; return;
            }
            if (EqualsOrdinalIgnoreCase(normName, "zh-Hant"))
            {
                englishName = "Chinese (Traditional)"; nativeName = "\u4E2D\u6587(\u7E41\u9AD4)"; isNeutral = true; return;
            }
            if (EqualsOrdinalIgnoreCase(normName, "zh-CN") || EqualsOrdinalIgnoreCase(normName, "zh-Hans-CN"))
            {
                englishName = "Chinese (Simplified, China)"; nativeName = "\u4E2D\u6587(\u4E2D\u56FD)"; isNeutral = false; return;
            }
            if (EqualsOrdinalIgnoreCase(normName, "zh-TW") || EqualsOrdinalIgnoreCase(normName, "zh-Hant-TW"))
            {
                englishName = "Chinese (Traditional, Taiwan)"; nativeName = "\u4E2D\u6587(\u53F0\u7063)"; isNeutral = false; return;
            }
            if (EqualsOrdinalIgnoreCase(normName, "ja"))
            {
                englishName = "Japanese"; nativeName = "\u65E5\u672C\u8A9E"; isNeutral = true; return;
            }
            if (EqualsOrdinalIgnoreCase(normName, "ja-JP"))
            {
                englishName = "Japanese (Japan)"; nativeName = "\u65E5\u672C\u8A9E (\u65E5\u672C)"; isNeutral = false; return;
            }
            if (EqualsOrdinalIgnoreCase(normName, "ko"))
            {
                englishName = "Korean"; nativeName = "\uD55C\uAD6D\uC5B4"; isNeutral = true; return;
            }
            if (EqualsOrdinalIgnoreCase(normName, "ko-KR"))
            {
                englishName = "Korean (Korea)"; nativeName = "\uD55C\uAD6D\uC5B4(\uB300\uD55C\uBBFC\uAD6D)"; isNeutral = false; return;
            }
            if (EqualsOrdinalIgnoreCase(normName, "de"))
            {
                englishName = "German"; nativeName = "Deutsch"; isNeutral = true; return;
            }
            if (EqualsOrdinalIgnoreCase(normName, "de-DE"))
            {
                englishName = "German (Germany)"; nativeName = "Deutsch (Deutschland)"; isNeutral = false; return;
            }
            if (EqualsOrdinalIgnoreCase(normName, "fr"))
            {
                englishName = "French"; nativeName = "fran\u00E7ais"; isNeutral = true; return;
            }
            if (EqualsOrdinalIgnoreCase(normName, "fr-FR"))
            {
                englishName = "French (France)"; nativeName = "fran\u00E7ais (France)"; isNeutral = false; return;
            }
            if (EqualsOrdinalIgnoreCase(normName, "es"))
            {
                englishName = "Spanish"; nativeName = "espa\u00F1ol"; isNeutral = true; return;
            }
            if (EqualsOrdinalIgnoreCase(normName, "es-ES"))
            {
                englishName = "Spanish (Spain)"; nativeName = "espa\u00F1ol (Espa\u00F1a)"; isNeutral = false; return;
            }
            if (EqualsOrdinalIgnoreCase(normName, "it-IT"))
            {
                englishName = "Italian (Italy)"; nativeName = "italiano (Italia)"; isNeutral = false; return;
            }
            if (EqualsOrdinalIgnoreCase(normName, "pt-BR"))
            {
                englishName = "Portuguese (Brazil)"; nativeName = "portugu\u00EAs (Brasil)"; isNeutral = false; return;
            }
            if (EqualsOrdinalIgnoreCase(normName, "ru-RU"))
            {
                englishName = "Russian (Russia)"; nativeName = "\u0440\u0443\u0441\u0441\u043A\u0438\u0439 (\u0420\u043E\u0441\u0441\u0438\u044F)"; isNeutral = false; return;
            }

            // 通用 BCP-47 回退：无地区子标签（单段或仅语言+4字母文字）视为中性区域性
            int lastDash = LastIndexOfDash(normName);
            int lastSegLen = lastDash < 0 ? normName.Length : normName.Length - lastDash - 1;
            isNeutral = lastDash < 0 || lastSegLen == 4;
            englishName = normName;
            nativeName = normName;
        }

        private static string ResolveListSeparator(string twoLetterLang)
        {
            if (EqualsOrdinalIgnoreCase(twoLetterLang, "de")
                || EqualsOrdinalIgnoreCase(twoLetterLang, "fr")
                || EqualsOrdinalIgnoreCase(twoLetterLang, "es")
                || EqualsOrdinalIgnoreCase(twoLetterLang, "it")
                || EqualsOrdinalIgnoreCase(twoLetterLang, "pt")
                || EqualsOrdinalIgnoreCase(twoLetterLang, "ru"))
                return ";";
            return ",";
        }

        private static int IndexOfDash(string s)
        {
            for (int i = 0; i < s.Length; i++)
                if (s[i] == '-') return i;
            return -1;
        }

        private static int LastIndexOfDash(string s)
        {
            for (int i = s.Length - 1; i >= 0; i--)
                if (s[i] == '-') return i;
            return -1;
        }

        private static char ToLowerAscii(char c) => (c >= 'A' && c <= 'Z') ? (char)(c + 32) : c;
        private static char ToUpperAscii(char c) => (c >= 'a' && c <= 'z') ? (char)(c - 32) : c;

        internal static bool EqualsOrdinalIgnoreCase(string a, string b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (ToLowerAscii(a[i]) != ToLowerAscii(b[i])) return false;
            }
            return true;
        }

        internal static int HashOrdinalIgnoreCase(string s)
        {
            if (s == null) return 0;
            int hash = unchecked((int)2166136261U);
            for (int i = 0; i < s.Length; i++)
            {
                hash ^= ToLowerAscii(s[i]);
                hash = unchecked(hash * 16777619);
            }
            return hash;
        }

        [System.Runtime.InteropServices.DllImport("illvm_runtime", EntryPoint = "illvm_nls_enum_locales")]
        private static extern string NativeEnumLocales(int flags);

        public static CultureInfo[] GetCultures(CultureTypes types)
        {
            int flag = 0;
            bool neutral = (types & CultureTypes.NeutralCultures) != 0;
            bool specific = (types & CultureTypes.SpecificCultures) != 0;
            if (neutral && !specific) flag = 1;
            else if (specific && !neutral) flag = 2;

            string raw = NativeEnumLocales(flag);
            if (string.IsNullOrEmpty(raw))
                return new CultureInfo[] { InvariantCulture };

            string[] names = raw.Split('\n');
            var list = new Collections.Generic.List<CultureInfo>(names.Length + 1);
            if (types == CultureTypes.AllCultures || neutral)
                list.Add(InvariantCulture);
            for (int i = 0; i < names.Length; i++)
            {
                string n = names[i];
                if (!string.IsNullOrEmpty(n))
                    list.Add(new CultureInfo(n));
            }
            return list.ToArray();
        }
    }

    [Flags]
    public enum CultureTypes
    {
        NeutralCultures = 1,
        SpecificCultures = 2,
        InstalledWin32Cultures = 4,
        AllCultures = 7,
        UserCustomCulture = 8,
        ReplacementCultures = 16,
        WindowsOnlyCultures = 32,
        FrameworkCultures = 64
    }
}
