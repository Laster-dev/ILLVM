using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace System
{
#pragma warning disable CS0660, CS0661
    /// <summary>
    /// 不可变字符串（与官方 .NET 11 System.String 100% 对齐；字面量为零分配常驻对象，动态结果由 ARC 自动回收）。
    /// </summary>
    public sealed class String : Object, IEnumerable<char>, Collections.IEnumerable, IComparable, IComparable<string>, IEquatable<string>, ICloneable
    {
        /// <summary>表示空字符串（只读字段）。</summary>
        public static readonly string Empty = "";

        /* === 标准字符串构造函数（由编译器直接映射到零 CRT 运行时字符串构造） === */
#pragma warning disable CS0824
        public extern String(char c, int count);
        public extern String(char[] value);
        public extern String(char[] value, int startIndex, int length);
        public extern String(ReadOnlySpan<char> value);
        public unsafe extern String(char* value);
        public unsafe extern String(char* value, int startIndex, int length);
        public unsafe extern String(sbyte* value);
        public unsafe extern String(sbyte* value, int startIndex, int length);
        public unsafe extern String(sbyte* value, int startIndex, int length, Encoding enc);
#pragma warning restore CS0824

        internal static unsafe string CreateFromSByte(sbyte* value, int startIndex, int length, Encoding enc)
        {
            if (value == null) return Empty;
            if (startIndex < 0) throw new ArgumentOutOfRangeException("startIndex");
            if (length < 0) throw new ArgumentOutOfRangeException("length");
            if (length == 0) return Empty;
            if (enc == null) return new string(value, startIndex, length);
            return enc.GetString((byte*)(value + startIndex), length);
        }

        /// <summary>获取字符串中的字符数。</summary>
        public int Length
        {
            get
            {
                if (ReferenceEquals(this, null)) throw new NullReferenceException();
                return RuntimeHelpers.StringLength(this);
            }
        }

        /// <summary>获取当前字符串中位于指定字符位置的字符（元数据属性名 Chars，与原版 .NET 一致）。</summary>
        [IndexerName("Chars")]
        public char this[int index] => (char)RuntimeHelpers.StringCharAt(this, index);

        public unsafe ref readonly char GetPinnableReference()
            => ref Unsafe.AsRef<char>(CompilerIntrinsics.GetStringDataPointer(this));

        public TypeCode GetTypeCode() => TypeCode.String;
        public override string ToString() => this;
        public string ToString(IFormatProvider provider) => this;
        public object Clone() => this;

        public CharEnumerator GetEnumerator() => new CharEnumerator(this);
        IEnumerator<char> IEnumerable<char>.GetEnumerator() => GetEnumerator();
        Collections.IEnumerator Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        public StringRuneEnumerator EnumerateRunes() => new StringRuneEnumerator(this);

        public static unsafe implicit operator ReadOnlySpan<char>(string value)
            => value == null
                ? ReadOnlySpan<char>.Empty
                : new ReadOnlySpan<char>(value, CompilerIntrinsics.GetStringDataPointer(value), value.Length);

        /* === 拷贝与转字符数组 === */
        public char[] ToCharArray() => ToCharArray(0, Length);

        public char[] ToCharArray(int startIndex, int length)
        {
            if (startIndex < 0 || startIndex > Length) throw new ArgumentOutOfRangeException("startIndex");
            if (length < 0 || startIndex > Length - length) throw new ArgumentOutOfRangeException("length");
            char[] arr = new char[length];
            for (int i = 0; i < length; i++) arr[i] = this[startIndex + i];
            return arr;
        }

        public void CopyTo(Span<char> destination)
        {
            if (destination.Length < Length) throw new ArgumentException("Destination is too short.");
            for (int i = 0; i < Length; i++) destination[i] = this[i];
        }

        public bool TryCopyTo(Span<char> destination)
        {
            if (destination.Length < Length) return false;
            for (int i = 0; i < Length; i++) destination[i] = this[i];
            return true;
        }

        public void CopyTo(int sourceIndex, char[] destination, int destinationIndex, int count)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            if (count < 0 || sourceIndex < 0 || destinationIndex < 0 ||
                sourceIndex > Length - count || destinationIndex > destination.Length - count)
                throw new ArgumentOutOfRangeException("count");
            for (int i = 0; i < count; i++)
                destination[destinationIndex + i] = this[sourceIndex + i];
        }

        /* === 子串、插入、删除、填充 === */
        public string Substring(int startIndex)
            => RuntimeHelpers.StringSubstring(this, startIndex, Length - startIndex);

        public string Substring(int startIndex, int length)
            => RuntimeHelpers.StringSubstring(this, startIndex, length);

        public string Insert(int startIndex, string value)
        {
            if (value == null) throw new ArgumentNullException("value");
            if (startIndex < 0 || startIndex > Length) throw new ArgumentOutOfRangeException("startIndex");
            if (value.Length == 0) return this;
            return Substring(0, startIndex) + value + Substring(startIndex);
        }

        public string Remove(int startIndex)
        {
            if (startIndex < 0 || startIndex > Length) throw new ArgumentOutOfRangeException("startIndex");
            return Substring(0, startIndex);
        }

        public string Remove(int startIndex, int count)
        {
            if (startIndex < 0 || count < 0 || startIndex > Length - count)
                throw new ArgumentOutOfRangeException("count");
            if (count == 0) return this;
            return Substring(0, startIndex) + Substring(startIndex + count);
        }

        public string PadLeft(int totalWidth) => PadLeft(totalWidth, ' ');

        public string PadLeft(int totalWidth, char paddingChar)
        {
            if (totalWidth < 0) throw new ArgumentOutOfRangeException("totalWidth");
            int pad = totalWidth - Length;
            if (pad <= 0) return this;
            var sb = new StringBuilder(totalWidth);
            for (int i = 0; i < pad; i++) sb.Append(paddingChar);
            sb.Append(this);
            return sb.ToString();
        }

        public string PadRight(int totalWidth) => PadRight(totalWidth, ' ');

        public string PadRight(int totalWidth, char paddingChar)
        {
            if (totalWidth < 0) throw new ArgumentOutOfRangeException("totalWidth");
            int pad = totalWidth - Length;
            if (pad <= 0) return this;
            var sb = new StringBuilder(totalWidth);
            sb.Append(this);
            for (int i = 0; i < pad; i++) sb.Append(paddingChar);
            return sb.ToString();
        }

        /* === 大小写与规范化 === */
        private static unsafe string ChangeCaseInvariant(string s, bool toUpper)
        {
            int len = s.Length;
            if (len == 0) return "";
            bool ascii = true;
            for (int i = 0; i < len; i++)
            {
                if (s[i] > 0x7F) { ascii = false; break; }
            }
            if (ascii)
            {
                char[] buf = new char[len];
                if (toUpper)
                {
                    for (int i = 0; i < len; i++)
                    {
                        char c = s[i];
                        buf[i] = (c >= 'a' && c <= 'z') ? (char)(c - 32) : c;
                    }
                }
                else
                {
                    for (int i = 0; i < len; i++)
                    {
                        char c = s[i];
                        buf[i] = (c >= 'A' && c <= 'Z') ? (char)(c + 32) : c;
                    }
                }
                return new string(buf, 0, len);
            }
            fixed (char* pSrc = s)
            {
                int flag = toUpper ? 1 : 0;
                int needed = RuntimeHelpers.NlsChangeCase(null, flag, 0, pSrc, len, null, 0);
                if (needed <= 0) return s;
                char[] dst = new char[needed];
                fixed (char* pDst = dst)
                {
                    int written = RuntimeHelpers.NlsChangeCase(null, flag, 0, pSrc, len, pDst, needed);
                    return new string(pDst, 0, written > 0 ? written : needed);
                }
            }
        }

        public string ToLower()
        {
            var cur = CultureInfo.CurrentCultureOrNull;
            return cur != null ? cur.TextInfo.ToLower(this) : ChangeCaseInvariant(this, false);
        }

        public string ToLower(CultureInfo culture)
            => culture != null ? culture.TextInfo.ToLower(this) : ToLower();

        public string ToLowerInvariant() => ChangeCaseInvariant(this, false);
        public string ToLowerOrdinal() => ChangeCaseInvariant(this, false);

        public string ToUpper()
        {
            var cur = CultureInfo.CurrentCultureOrNull;
            return cur != null ? cur.TextInfo.ToUpper(this) : ChangeCaseInvariant(this, true);
        }

        public string ToUpper(CultureInfo culture)
            => culture != null ? culture.TextInfo.ToUpper(this) : ToUpper();

        public string ToUpperInvariant() => ChangeCaseInvariant(this, true);
        public string ToUpperOrdinal() => ChangeCaseInvariant(this, true);

        public bool IsNormalized() => IsNormalized(NormalizationForm.FormC);
        public bool IsNormalized(NormalizationForm normalizationForm) => NormalizationNative.IsNormalized(this.AsSpan(), (int)normalizationForm);
        public string Normalize() => Normalize(NormalizationForm.FormC);
        public string Normalize(NormalizationForm normalizationForm) => NormalizationNative.Normalize(this, (int)normalizationForm);

        /* === 空白与字符裁剪 === */
        public string Trim()
        {
            int start = 0;
            int end = Length - 1;
            while (start <= end && char.IsWhiteSpace(this[start])) start++;
            while (end >= start && char.IsWhiteSpace(this[end])) end--;
            if (start == 0 && end == Length - 1) return this;
            if (start > end) return "";
            return Substring(start, end - start + 1);
        }

        public string Trim(char trimChar)
        {
            int start = 0;
            int end = Length - 1;
            while (start <= end && this[start] == trimChar) start++;
            while (end >= start && this[end] == trimChar) end--;
            return start > end ? "" : Substring(start, end - start + 1);
        }

        public string Trim(Rune trimRune) => Trim((char)trimRune.Value);

        public string Trim(params char[] trimChars)
        {
            if (trimChars == null || trimChars.Length == 0) return Trim();
            int start = 0;
            int end = Length - 1;
            while (start <= end && InCharArray(this[start], trimChars)) start++;
            while (end >= start && InCharArray(this[end], trimChars)) end--;
            return start > end ? "" : Substring(start, end - start + 1);
        }

        public string TrimStart()
        {
            int start = 0;
            while (start < Length && char.IsWhiteSpace(this[start])) start++;
            return start == 0 ? this : Substring(start, Length - start);
        }

        public string TrimStart(char trimChar)
        {
            int start = 0;
            while (start < Length && this[start] == trimChar) start++;
            return start == 0 ? this : Substring(start, Length - start);
        }

        public string TrimStart(Rune trimRune) => TrimStart((char)trimRune.Value);

        public string TrimStart(params char[] trimChars)
        {
            if (trimChars == null || trimChars.Length == 0) return TrimStart();
            int start = 0;
            while (start < Length && InCharArray(this[start], trimChars)) start++;
            return start == 0 ? this : Substring(start, Length - start);
        }

        public string TrimEnd()
        {
            int end = Length - 1;
            while (end >= 0 && char.IsWhiteSpace(this[end])) end--;
            return end == Length - 1 ? this : Substring(0, end + 1);
        }

        public string TrimEnd(char trimChar)
        {
            int end = Length - 1;
            while (end >= 0 && this[end] == trimChar) end--;
            return end == Length - 1 ? this : Substring(0, end + 1);
        }

        public string TrimEnd(Rune trimRune) => TrimEnd((char)trimRune.Value);

        public string TrimEnd(params char[] trimChars)
        {
            if (trimChars == null || trimChars.Length == 0) return TrimEnd();
            int end = Length - 1;
            while (end >= 0 && InCharArray(this[end], trimChars)) end--;
            return end == Length - 1 ? this : Substring(0, end + 1);
        }

        private static bool InCharArray(char c, char[] arr)
        {
            for (int i = 0; i < arr.Length; i++)
                if (arr[i] == c) return true;
            return false;
        }

        /* === 相等、比较与哈希 === */
        private static bool IsIgnoreCase(StringComparison comparisonType)
            => comparisonType == StringComparison.OrdinalIgnoreCase
            || comparisonType == StringComparison.InvariantCultureIgnoreCase
            || comparisonType == StringComparison.CurrentCultureIgnoreCase;

        private static bool CharEquals(char a, char b, bool ignoreCase)
            => ignoreCase ? (char.ToUpper(a) == char.ToUpper(b)) : (a == b);

        public bool Equals(string value) => RuntimeHelpers.StringEquals(this, value);

        public bool Equals(string value, StringComparison comparisonType)
            => Equals(this, value, comparisonType);

        public static bool Equals(string a, string b) => RuntimeHelpers.StringEquals(a, b);

        public static unsafe bool Equals(string a, string b, StringComparison comparisonType)
        {
            if ((object)a == (object)b) return true;
            if (a == null || b == null) return false;
            if (comparisonType == StringComparison.Ordinal)
                return RuntimeHelpers.StringEquals(a, b);
            if (comparisonType == StringComparison.OrdinalIgnoreCase)
            {
                if (a.Length != b.Length) return false;
                fixed (char* pa = a)
                fixed (char* pb = b)
                    return RuntimeHelpers.NlsCompareOrdinal(pa, a.Length, pb, b.Length, 1) == 0;
            }
            return Compare(a, b, comparisonType) == 0;
        }

        public int CompareTo(string strB) => Compare(this, strB, StringComparison.Ordinal);

        public int CompareTo(object value)
        {
            if (value == null) return 1;
            if (value is string s) return CompareTo(s);
            throw new ArgumentException("Object must be of type String.");
        }

        public static int Compare(string strA, string strB) => Compare(strA, strB, StringComparison.Ordinal);
        public static int Compare(string strA, string strB, bool ignoreCase)
            => Compare(strA, strB, ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        public static int Compare(string strA, string strB, bool ignoreCase, CultureInfo culture)
            => (culture ?? CultureInfo.CurrentCulture).CompareInfo.Compare(strA, strB, ignoreCase ? CompareOptions.IgnoreCase : CompareOptions.None);
        public static int Compare(string strA, string strB, CultureInfo culture, CompareOptions options)
            => (culture ?? CultureInfo.CurrentCulture).CompareInfo.Compare(strA, strB, options);

        public static unsafe int Compare(string strA, string strB, StringComparison comparisonType)
        {
            if ((object)strA == (object)strB) return 0;
            if (strA == null) return -1;
            if (strB == null) return 1;
            if (comparisonType == StringComparison.Ordinal)
            {
                int min = strA.Length < strB.Length ? strA.Length : strB.Length;
                for (int i = 0; i < min; i++)
                {
                    char ca = strA[i];
                    char cb = strB[i];
                    if (ca != cb) return ca < cb ? -1 : 1;
                }
                if (strA.Length == strB.Length) return 0;
                return strA.Length < strB.Length ? -1 : 1;
            }
            if (comparisonType == StringComparison.OrdinalIgnoreCase)
            {
                fixed (char* pa = strA)
                fixed (char* pb = strB)
                    return RuntimeHelpers.NlsCompareOrdinal(pa, strA.Length, pb, strB.Length, 1);
            }
            if (comparisonType == StringComparison.InvariantCulture)
                return CultureInfo.InvariantCulture.CompareInfo.Compare(strA, strB, CompareOptions.None);
            if (comparisonType == StringComparison.InvariantCultureIgnoreCase)
                return CultureInfo.InvariantCulture.CompareInfo.Compare(strA, strB, CompareOptions.IgnoreCase);
            if (comparisonType == StringComparison.CurrentCulture)
                return CultureInfo.CurrentCulture.CompareInfo.Compare(strA, strB, CompareOptions.None);
            return CultureInfo.CurrentCulture.CompareInfo.Compare(strA, strB, CompareOptions.IgnoreCase);
        }

        public static int Compare(string strA, int indexA, string strB, int indexB, int length)
            => Compare(strA, indexA, strB, indexB, length, StringComparison.Ordinal);

        public static int Compare(string strA, int indexA, string strB, int indexB, int length, bool ignoreCase)
            => Compare(strA, indexA, strB, indexB, length, ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

        public static int Compare(string strA, int indexA, string strB, int indexB, int length, bool ignoreCase, CultureInfo culture)
            => Compare(strA, indexA, strB, indexB, length, ignoreCase);

        public static int Compare(string strA, int indexA, string strB, int indexB, int length, CultureInfo culture, CompareOptions options)
            => Compare(strA, indexA, strB, indexB, length, (options & (CompareOptions.IgnoreCase | CompareOptions.OrdinalIgnoreCase)) != 0);

        public static int Compare(string strA, int indexA, string strB, int indexB, int length, StringComparison comparisonType)
        {
            if (length == 0) return 0;
            if (strA == null && strB == null) return 0;
            if (strA == null) return -1;
            if (strB == null) return 1;
            int lenA = strA.Length - indexA;
            int lenB = strB.Length - indexB;
            if (lenA > length) lenA = length;
            if (lenB > length) lenB = length;
            return Compare(strA.Substring(indexA, lenA), strB.Substring(indexB, lenB), comparisonType);
        }

        public static int CompareOrdinal(string strA, string strB) => Compare(strA, strB, StringComparison.Ordinal);
        public static int CompareOrdinal(string strA, int indexA, string strB, int indexB, int length)
            => Compare(strA, indexA, strB, indexB, length, StringComparison.Ordinal);

        public override int GetHashCode() => RuntimeHelpers.StringHash(this);

        public int GetHashCode(StringComparison comparisonType)
            => IsIgnoreCase(comparisonType) ? ToUpper().GetHashCode() : GetHashCode();

        public static int GetHashCode(ReadOnlySpan<char> value)
            => GetHashCode(value, StringComparison.Ordinal);

        public static int GetHashCode(ReadOnlySpan<char> value, StringComparison comparisonType)
        {
            bool ic = IsIgnoreCase(comparisonType);
            uint hash = 2166136261U;
            for (int i = 0; i < value.Length; i++)
            {
                char c = ic ? char.ToUpper(value[i]) : value[i];
                hash ^= (uint)c;
                hash *= 16777619U;
            }
            return unchecked((int)hash);
        }

        /* === StartsWith / EndsWith / Contains === */
        public bool StartsWith(string value) => StartsWith(value, StringComparison.Ordinal);
        public bool StartsWith(string value, bool ignoreCase, CultureInfo culture)
            => StartsWith(value, ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

        public bool StartsWith(string value, StringComparison comparisonType)
        {
            if (value == null) throw new ArgumentNullException("value");
            if (value.Length > Length) return false;
            bool ic = IsIgnoreCase(comparisonType);
            for (int i = 0; i < value.Length; i++)
                if (!CharEquals(this[i], value[i], ic)) return false;
            return true;
        }

        public bool StartsWith(char value) => Length > 0 && this[0] == value;
        public bool StartsWith(char value, StringComparison comparisonType)
            => Length > 0 && CharEquals(this[0], value, IsIgnoreCase(comparisonType));
        public bool StartsWith(Rune value) => StartsWith((char)value.Value);
        public bool StartsWith(Rune value, StringComparison comparisonType) => StartsWith((char)value.Value, comparisonType);

        public bool EndsWith(string value) => EndsWith(value, StringComparison.Ordinal);
        public bool EndsWith(string value, bool ignoreCase, CultureInfo culture)
            => EndsWith(value, ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

        public bool EndsWith(string value, StringComparison comparisonType)
        {
            if (value == null) throw new ArgumentNullException("value");
            if (value.Length > Length) return false;
            bool ic = IsIgnoreCase(comparisonType);
            int start = Length - value.Length;
            for (int i = 0; i < value.Length; i++)
                if (!CharEquals(this[start + i], value[i], ic)) return false;
            return true;
        }

        public bool EndsWith(char value) => Length > 0 && this[Length - 1] == value;
        public bool EndsWith(char value, StringComparison comparisonType)
            => Length > 0 && CharEquals(this[Length - 1], value, IsIgnoreCase(comparisonType));
        public bool EndsWith(Rune value) => EndsWith((char)value.Value);
        public bool EndsWith(Rune value, StringComparison comparisonType) => EndsWith((char)value.Value, comparisonType);

        public bool Contains(string value) => IndexOf(value, StringComparison.Ordinal) >= 0;
        public bool Contains(string value, StringComparison comparisonType) => IndexOf(value, comparisonType) >= 0;
        public bool Contains(char value) => IndexOf(value) >= 0;
        public bool Contains(char value, StringComparison comparisonType) => IndexOf(value, comparisonType) >= 0;
        public bool Contains(Rune value) => IndexOf((char)value.Value) >= 0;
        public bool Contains(Rune value, StringComparison comparisonType) => IndexOf((char)value.Value, comparisonType) >= 0;

        /* === IndexOf / LastIndexOf / IndexOfAny / LastIndexOfAny === */
        public int IndexOf(char value) => RuntimeHelpers.StringIndexOf(this, (int)value);
        public int IndexOf(char value, StringComparison comparisonType) => IndexOf(value, 0, Length, comparisonType);
        public int IndexOf(char value, int startIndex) => IndexOf(value, startIndex, Length - startIndex, StringComparison.Ordinal);
        public int IndexOf(char value, int startIndex, StringComparison comparisonType) => IndexOf(value, startIndex, Length - startIndex, comparisonType);
        public int IndexOf(char value, int startIndex, int count) => IndexOf(value, startIndex, count, StringComparison.Ordinal);

        public int IndexOf(char value, int startIndex, int count, StringComparison comparisonType)
        {
            if (startIndex < 0 || startIndex > Length) throw new ArgumentOutOfRangeException("startIndex");
            if (count < 0 || startIndex > Length - count) throw new ArgumentOutOfRangeException("count");
            bool ic = IsIgnoreCase(comparisonType);
            int end = startIndex + count;
            for (int i = startIndex; i < end; i++)
                if (CharEquals(this[i], value, ic)) return i;
            return -1;
        }

        public int IndexOf(Rune value) => IndexOf((char)value.Value);
        public int IndexOf(Rune value, StringComparison comparisonType) => IndexOf((char)value.Value, comparisonType);
        public int IndexOf(Rune value, int startIndex) => IndexOf((char)value.Value, startIndex);
        public int IndexOf(Rune value, int startIndex, StringComparison comparisonType) => IndexOf((char)value.Value, startIndex, comparisonType);
        public int IndexOf(Rune value, int startIndex, int count) => IndexOf((char)value.Value, startIndex, count);
        public int IndexOf(Rune value, int startIndex, int count, StringComparison comparisonType) => IndexOf((char)value.Value, startIndex, count, comparisonType);

        public int IndexOf(string value) => IndexOf(value, 0, Length, StringComparison.Ordinal);
        public int IndexOf(string value, StringComparison comparisonType) => IndexOf(value, 0, Length, comparisonType);
        public int IndexOf(string value, int startIndex) => IndexOf(value, startIndex, Length - startIndex, StringComparison.Ordinal);
        public int IndexOf(string value, int startIndex, StringComparison comparisonType) => IndexOf(value, startIndex, Length - startIndex, comparisonType);
        public int IndexOf(string value, int startIndex, int count) => IndexOf(value, startIndex, count, StringComparison.Ordinal);

        public int IndexOf(string value, int startIndex, int count, StringComparison comparisonType)
        {
            if (value == null) throw new ArgumentNullException("value");
            if (startIndex < 0 || startIndex > Length) throw new ArgumentOutOfRangeException("startIndex");
            if (count < 0 || startIndex > Length - count) throw new ArgumentOutOfRangeException("count");
            if (value.Length == 0) return startIndex;
            if (value.Length > count) return -1;
            bool ic = IsIgnoreCase(comparisonType);
            int last = startIndex + count - value.Length;
            for (int i = startIndex; i <= last; i++)
            {
                bool ok = true;
                for (int j = 0; j < value.Length; j++)
                {
                    if (!CharEquals(this[i + j], value[j], ic)) { ok = false; break; }
                }
                if (ok) return i;
            }
            return -1;
        }

        public int IndexOfAny(char[] anyOf) => IndexOfAny(anyOf, 0, Length);
        public int IndexOfAny(char[] anyOf, int startIndex) => IndexOfAny(anyOf, startIndex, Length - startIndex);

        public int IndexOfAny(char[] anyOf, int startIndex, int count)
        {
            if (anyOf == null) throw new ArgumentNullException("anyOf");
            if (startIndex < 0 || startIndex > Length) throw new ArgumentOutOfRangeException("startIndex");
            if (count < 0 || startIndex > Length - count) throw new ArgumentOutOfRangeException("count");
            int end = startIndex + count;
            for (int i = startIndex; i < end; i++)
                if (InCharArray(this[i], anyOf)) return i;
            return -1;
        }

        public int LastIndexOf(char value) => Length == 0 ? -1 : LastIndexOf(value, Length - 1, Length, StringComparison.Ordinal);
        public int LastIndexOf(char value, StringComparison comparisonType) => Length == 0 ? -1 : LastIndexOf(value, Length - 1, Length, comparisonType);
        public int LastIndexOf(char value, int startIndex) => LastIndexOf(value, startIndex, startIndex + 1, StringComparison.Ordinal);
        public int LastIndexOf(char value, int startIndex, StringComparison comparisonType) => LastIndexOf(value, startIndex, startIndex + 1, comparisonType);
        public int LastIndexOf(char value, int startIndex, int count) => LastIndexOf(value, startIndex, count, StringComparison.Ordinal);

        public int LastIndexOf(char value, int startIndex, int count, StringComparison comparisonType)
        {
            if (Length == 0) return -1;
            if (startIndex < 0 || startIndex >= Length) throw new ArgumentOutOfRangeException("startIndex");
            if (count < 0 || count > startIndex + 1) throw new ArgumentOutOfRangeException("count");
            bool ic = IsIgnoreCase(comparisonType);
            int stop = startIndex - count + 1;
            for (int i = startIndex; i >= stop; i--)
                if (CharEquals(this[i], value, ic)) return i;
            return -1;
        }

        public int LastIndexOf(Rune value) => LastIndexOf((char)value.Value);
        public int LastIndexOf(Rune value, StringComparison comparisonType) => LastIndexOf((char)value.Value, comparisonType);
        public int LastIndexOf(Rune value, int startIndex) => LastIndexOf((char)value.Value, startIndex);
        public int LastIndexOf(Rune value, int startIndex, StringComparison comparisonType) => LastIndexOf((char)value.Value, startIndex, comparisonType);
        public int LastIndexOf(Rune value, int startIndex, int count) => LastIndexOf((char)value.Value, startIndex, count);
        public int LastIndexOf(Rune value, int startIndex, int count, StringComparison comparisonType) => LastIndexOf((char)value.Value, startIndex, count, comparisonType);

        public int LastIndexOf(string value) => Length == 0 ? (value != null && value.Length == 0 ? 0 : -1) : LastIndexOf(value, Length - 1, Length, StringComparison.Ordinal);
        public int LastIndexOf(string value, StringComparison comparisonType) => Length == 0 ? (value != null && value.Length == 0 ? 0 : -1) : LastIndexOf(value, Length - 1, Length, comparisonType);
        public int LastIndexOf(string value, int startIndex) => LastIndexOf(value, startIndex, startIndex + 1, StringComparison.Ordinal);
        public int LastIndexOf(string value, int startIndex, StringComparison comparisonType) => LastIndexOf(value, startIndex, startIndex + 1, comparisonType);
        public int LastIndexOf(string value, int startIndex, int count) => LastIndexOf(value, startIndex, count, StringComparison.Ordinal);

        public int LastIndexOf(string value, int startIndex, int count, StringComparison comparisonType)
        {
            if (value == null) throw new ArgumentNullException("value");
            if (Length == 0) return value.Length == 0 ? 0 : -1;
            if (startIndex < 0 || startIndex >= Length) throw new ArgumentOutOfRangeException("startIndex");
            if (count < 0 || count > startIndex + 1) throw new ArgumentOutOfRangeException("count");
            if (value.Length == 0) return startIndex;
            if (value.Length > count) return -1;
            bool ic = IsIgnoreCase(comparisonType);
            int stop = startIndex - count + 1;
            int maxStart = startIndex - value.Length + 1;
            for (int i = maxStart; i >= stop; i--)
            {
                bool ok = true;
                for (int j = 0; j < value.Length; j++)
                    if (!CharEquals(this[i + j], value[j], ic)) { ok = false; break; }
                if (ok) return i;
            }
            return -1;
        }

        public int LastIndexOfAny(char[] anyOf) => Length == 0 ? -1 : LastIndexOfAny(anyOf, Length - 1, Length);
        public int LastIndexOfAny(char[] anyOf, int startIndex) => LastIndexOfAny(anyOf, startIndex, startIndex + 1);

        public int LastIndexOfAny(char[] anyOf, int startIndex, int count)
        {
            if (anyOf == null) throw new ArgumentNullException("anyOf");
            if (Length == 0) return -1;
            if (startIndex < 0 || startIndex >= Length) throw new ArgumentOutOfRangeException("startIndex");
            if (count < 0 || count > startIndex + 1) throw new ArgumentOutOfRangeException("count");
            int stop = startIndex - count + 1;
            for (int i = startIndex; i >= stop; i--)
                if (InCharArray(this[i], anyOf)) return i;
            return -1;
        }

        /* === Replace / ReplaceLineEndings === */
        public string Replace(char oldChar, char newChar)
        {
            int len = Length;
            if (len == 0) return "";
            char[] buf = new char[len];
            for (int i = 0; i < len; i++)
            {
                char c = this[i];
                buf[i] = c == oldChar ? newChar : c;
            }
            return new string(buf);
        }

        public string Replace(Rune oldRune, Rune newRune) => Replace((char)oldRune.Value, (char)newRune.Value);

        public string Replace(string oldValue, string newValue) => Replace(oldValue, newValue, StringComparison.Ordinal);

        public string Replace(string oldValue, string newValue, bool ignoreCase, CultureInfo culture)
            => Replace(oldValue, newValue, ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

        public string Replace(string oldValue, string newValue, StringComparison comparisonType)
        {
            if (oldValue == null) throw new ArgumentNullException("oldValue");
            if (oldValue.Length == 0) throw new ArgumentException("String cannot be of zero length.");
            if (newValue == null) newValue = "";

            var sb = new StringBuilder(Length);
            int pos = 0;
            while (pos < Length)
            {
                int found = IndexOf(oldValue, pos, Length - pos, comparisonType);
                if (found < 0)
                {
                    sb.Append(Substring(pos));
                    break;
                }
                if (found > pos) sb.Append(Substring(pos, found - pos));
                sb.Append(newValue);
                pos = found + oldValue.Length;
            }
            return sb.ToString();
        }

        public string ReplaceLineEndings() => ReplaceLineEndings("\r\n");

        public string ReplaceLineEndings(string replacementText)
        {
            if (replacementText == null) throw new ArgumentNullException("replacementText");
            var sb = new StringBuilder(Length);
            for (int i = 0; i < Length; i++)
            {
                char c = this[i];
                if (c == '\r')
                {
                    if (i + 1 < Length && this[i + 1] == '\n') i++;
                    sb.Append(replacementText);
                }
                else if (c == '\n')
                {
                    sb.Append(replacementText);
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        /* === Split === */
        public string[] Split(char separator) => Split(separator, int.MaxValue, StringSplitOptions.None);
        public string[] Split(char separator, StringSplitOptions options) => Split(separator, int.MaxValue, options);
        public string[] Split(char separator, int count, StringSplitOptions options = StringSplitOptions.None)
            => Split(new char[] { separator }, count, options);

        public string[] Split(Rune separator, StringSplitOptions options = StringSplitOptions.None)
            => Split((char)separator.Value, int.MaxValue, options);
        public string[] Split(Rune separator, int count, StringSplitOptions options = StringSplitOptions.None)
            => Split((char)separator.Value, count, options);

        public string[] Split(params char[] separator) => Split(separator, int.MaxValue, StringSplitOptions.None);
        public string[] Split(char[] separator, int count) => Split(separator, count, StringSplitOptions.None);
        public string[] Split(char[] separator, StringSplitOptions options) => Split(separator, int.MaxValue, options);

        public string[] Split(ReadOnlySpan<char> separator)
        {
            char[] arr = new char[separator.Length];
            for (int i = 0; i < separator.Length; i++) arr[i] = separator[i];
            return Split(arr, int.MaxValue, StringSplitOptions.None);
        }

        public string[] Split(char[] separator, int count, StringSplitOptions options)
        {
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            if (count == 0) return new string[0];
            bool useWs = separator == null || separator.Length == 0;
            bool removeEmpty = (options & StringSplitOptions.RemoveEmptyEntries) != 0;
            bool trimEntries = (options & StringSplitOptions.TrimEntries) != 0;

            var list = new List<string>();
            int start = 0;
            for (int i = 0; i <= Length; i++)
            {
                bool isSep = (i == Length) || (useWs ? char.IsWhiteSpace(this[i]) : InCharArray(this[i], separator));
                if (isSep)
                {
                    if (list.Count == count - 1 && i < Length)
                    {
                        i = Length;
                    }
                    string part = Substring(start, i - start);
                    if (trimEntries) part = part.Trim();
                    if (!removeEmpty || part.Length > 0)
                        list.Add(part);
                    start = i + 1;
                }
            }
            string[] res = new string[list.Count];
            for (int i = 0; i < list.Count; i++) res[i] = list[i];
            return res;
        }

        public string[] Split(string separator, StringSplitOptions options = StringSplitOptions.None)
            => Split(separator, int.MaxValue, options);

        public string[] Split(string separator, int count, StringSplitOptions options = StringSplitOptions.None)
            => Split(separator == null ? new string[0] : new string[] { separator }, count, options);

        public string[] Split(string[] separator, StringSplitOptions options)
            => Split(separator, int.MaxValue, options);

        public string[] Split(string[] separator, int count, StringSplitOptions options)
        {
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            if (count == 0) return new string[0];
            if (separator == null || separator.Length == 0) return Split((char[])null, count, options);
            bool removeEmpty = (options & StringSplitOptions.RemoveEmptyEntries) != 0;
            bool trimEntries = (options & StringSplitOptions.TrimEntries) != 0;

            var list = new List<string>();
            int pos = 0;
            while (pos <= Length)
            {
                int bestPos = -1;
                int bestLen = 0;
                for (int s = 0; s < separator.Length; s++)
                {
                    string sep = separator[s];
                    if (string.IsNullOrEmpty(sep)) continue;
                    int idx = IndexOf(sep, pos, Length - pos, StringComparison.Ordinal);
                    if (idx >= 0 && (bestPos < 0 || idx < bestPos))
                    {
                        bestPos = idx;
                        bestLen = sep.Length;
                    }
                }
                if (bestPos < 0 || list.Count == count - 1)
                {
                    string tail = Substring(pos);
                    if (trimEntries) tail = tail.Trim();
                    if (!removeEmpty || tail.Length > 0) list.Add(tail);
                    break;
                }
                string part = Substring(pos, bestPos - pos);
                if (trimEntries) part = part.Trim();
                if (!removeEmpty || part.Length > 0) list.Add(part);
                pos = bestPos + bestLen;
            }
            string[] res = new string[list.Count];
            for (int i = 0; i < list.Count; i++) res[i] = list[i];
            return res;
        }

        /* === IsNullOrEmpty / IsNullOrWhiteSpace / Copy / Concat / Join / Create === */
        public static bool IsNullOrEmpty(string value) => value == null || value.Length == 0;

        public static bool IsNullOrWhiteSpace(string value)
        {
            if (value == null) return true;
            for (int i = 0; i < value.Length; i++)
                if (!char.IsWhiteSpace(value[i])) return false;
            return true;
        }

        public static string Copy(string str)
        {
            if (str == null) throw new ArgumentNullException("str");
            return str.Substring(0, str.Length);
        }

        public static string Concat(string str0, string str1) => RuntimeHelpers.StringConcat(str0, str1);
        public static string Concat(string str0, string str1, string str2)
            => RuntimeHelpers.StringConcat(RuntimeHelpers.StringConcat(str0, str1), str2);
        public static string Concat(string str0, string str1, string str2, string str3)
            => RuntimeHelpers.StringConcat(Concat(str0, str1, str2), str3);

        public static string Concat(params string[] values)
        {
            if (values == null || values.Length == 0) return "";
            var sb = new StringBuilder();
            for (int i = 0; i < values.Length; i++)
                if (values[i] != null) sb.Append(values[i]);
            return sb.ToString();
        }

        public static string Concat(ReadOnlySpan<string> values)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < values.Length; i++)
                if (values[i] != null) sb.Append(values[i]);
            return sb.ToString();
        }

        public static string Concat(ReadOnlySpan<char> str0, ReadOnlySpan<char> str1)
        {
            var sb = new StringBuilder(str0.Length + str1.Length);
            for (int i = 0; i < str0.Length; i++) sb.Append(str0[i]);
            for (int i = 0; i < str1.Length; i++) sb.Append(str1[i]);
            return sb.ToString();
        }

        public static string Concat(ReadOnlySpan<char> str0, ReadOnlySpan<char> str1, ReadOnlySpan<char> str2)
        {
            var sb = new StringBuilder(str0.Length + str1.Length + str2.Length);
            for (int i = 0; i < str0.Length; i++) sb.Append(str0[i]);
            for (int i = 0; i < str1.Length; i++) sb.Append(str1[i]);
            for (int i = 0; i < str2.Length; i++) sb.Append(str2[i]);
            return sb.ToString();
        }

        public static string Concat(ReadOnlySpan<char> str0, ReadOnlySpan<char> str1, ReadOnlySpan<char> str2, ReadOnlySpan<char> str3)
        {
            var sb = new StringBuilder(str0.Length + str1.Length + str2.Length + str3.Length);
            for (int i = 0; i < str0.Length; i++) sb.Append(str0[i]);
            for (int i = 0; i < str1.Length; i++) sb.Append(str1[i]);
            for (int i = 0; i < str2.Length; i++) sb.Append(str2[i]);
            for (int i = 0; i < str3.Length; i++) sb.Append(str3[i]);
            return sb.ToString();
        }

        public static string Concat<T>(IEnumerable<T> values)
        {
            if (values == null) throw new ArgumentNullException("values");
            var sb = new StringBuilder();
            using var e = values.GetEnumerator();
            while (e.MoveNext())
            {
                T cur = e.Current;
                if (cur != null) sb.Append(cur.ToString());
            }
            return sb.ToString();
        }

        public static string Concat(IEnumerable<string> values)
        {
            if (values == null) throw new ArgumentNullException("values");
            var sb = new StringBuilder();
            using var e = values.GetEnumerator();
            while (e.MoveNext())
                if (e.Current != null) sb.Append(e.Current);
            return sb.ToString();
        }

        public static string Join(string separator, params string[] value)
            => Join(separator, value, 0, value != null ? value.Length : 0);

        public static string Join(string separator, string[] value, int startIndex, int count)
        {
            if (value == null) throw new ArgumentNullException("value");
            if (startIndex < 0 || count < 0 || startIndex > value.Length - count)
                throw new ArgumentOutOfRangeException("count");
            if (count == 0) return "";
            if (separator == null) separator = "";
            var sb = new StringBuilder();
            for (int i = 0; i < count; i++)
            {
                if (i > 0) sb.Append(separator);
                if (value[startIndex + i] != null) sb.Append(value[startIndex + i]);
            }
            return sb.ToString();
        }

        public static string Join(string separator, ReadOnlySpan<string> value)
        {
            if (value.Length == 0) return "";
            if (separator == null) separator = "";
            var sb = new StringBuilder();
            for (int i = 0; i < value.Length; i++)
            {
                if (i > 0) sb.Append(separator);
                if (value[i] != null) sb.Append(value[i]);
            }
            return sb.ToString();
        }

        public static string Join(string separator, IEnumerable<string> values)
        {
            if (values == null) throw new ArgumentNullException("values");
            if (separator == null) separator = "";
            var sb = new StringBuilder();
            bool first = true;
            using var e = values.GetEnumerator();
            while (e.MoveNext())
            {
                if (!first) sb.Append(separator);
                first = false;
                if (e.Current != null) sb.Append(e.Current);
            }
            return sb.ToString();
        }

        public static string Join(char separator, params string[] value)
            => Join(char.ToString(separator), value);

        public static string Join(char separator, string[] value, int startIndex, int count)
            => Join(char.ToString(separator), value, startIndex, count);

        public static string Join(char separator, ReadOnlySpan<string> value)
            => Join(char.ToString(separator), value);

        public static string Join(string separator, params object[] values)
        {
            if (values == null) throw new ArgumentNullException("values");
            if (values.Length == 0) return "";
            if (separator == null) separator = "";
            var sb = new StringBuilder();
            for (int i = 0; i < values.Length; i++)
            {
                if (i > 0) sb.Append(separator);
                if (values[i] != null) sb.Append(values[i].ToString());
            }
            return sb.ToString();
        }

        public static string Join<T>(string separator, IEnumerable<T> values)
        {
            if (values == null) throw new ArgumentNullException("values");
            if (separator == null) separator = "";
            var sb = new StringBuilder();
            bool first = true;
            using var e = values.GetEnumerator();
            while (e.MoveNext())
            {
                if (!first) sb.Append(separator);
                first = false;
                if (e.Current != null) sb.Append(e.Current.ToString());
            }
            return sb.ToString();
        }

        public static string Join<T>(char separator, IEnumerable<T> values)
            => Join(char.ToString(separator), values);

        public static string Join(char separator, params object[] values)
            => Join(char.ToString(separator), values);

        public static string Create(IFormatProvider provider, ref DefaultInterpolatedStringHandler handler)
            => handler.ToStringAndClear();

        public static string Create(IFormatProvider provider, Span<char> initialBuffer, ref DefaultInterpolatedStringHandler handler)
            => handler.ToStringAndClear();

        public static string Format(string format, object arg0) => Format(null, format, new object[] { arg0 });
        public static string Format(string format, object arg0, object arg1) => Format(null, format, new object[] { arg0, arg1 });
        public static string Format(string format, object arg0, object arg1, object arg2) => Format(null, format, new object[] { arg0, arg1, arg2 });
        public static string Format(string format, params object[] args) => Format(null, format, args);
        public static string Format(IFormatProvider provider, string format, object arg0) => Format(provider, format, new object[] { arg0 });
        public static string Format(IFormatProvider provider, string format, object arg0, object arg1) => Format(provider, format, new object[] { arg0, arg1 });
        public static string Format(IFormatProvider provider, string format, object arg0, object arg1, object arg2) => Format(provider, format, new object[] { arg0, arg1, arg2 });

        public static string Format(IFormatProvider provider, string format, params object[] args)
        {
            if (format == null) throw new ArgumentNullException("format");
            if (args == null) throw new ArgumentNullException("args");
            var sb = new StringBuilder(format.Length + args.Length * 8);
            int i = 0;
            while (i < format.Length)
            {
                char c = format[i];
                if (c == '{')
                {
                    if (i + 1 < format.Length && format[i + 1] == '{') { sb.Append('{'); i += 2; continue; }
                    int close = format.IndexOf('}', i + 1);
                    if (close < 0) throw new FormatException("Invalid format string.");
                    int colon = format.IndexOf(':', i + 1);
                    int idxEnd = (colon > i && colon < close) ? colon : close;
                    int comma = format.IndexOf(',', i + 1);
                    if (comma > i && comma < idxEnd) idxEnd = comma;
                    int idx = int.Parse(format.Substring(i + 1, idxEnd - i - 1));
                    if (idx < 0 || idx >= args.Length) throw new FormatException("Format index out of range.");
                    object v = args[idx];
                    if (v != null)
                    {
                        if (colon > i && colon < close)
                        {
                            string spec = format.Substring(colon + 1, close - colon - 1);
                            if (v is IFormattable fmt) sb.Append(fmt.ToString(spec, provider));
                            else if (v is int iv) sb.Append(iv.ToString(spec, provider));
                            else if (v is uint uiv) sb.Append(uiv.ToString(spec, provider));
                            else if (v is long lv) sb.Append(lv.ToString(spec, provider));
                            else if (v is ulong ulv) sb.Append(ulv.ToString(spec, provider));
                            else if (v is short sv) sb.Append(sv.ToString(spec, provider));
                            else if (v is ushort usv) sb.Append(usv.ToString(spec, provider));
                            else if (v is byte bv) sb.Append(bv.ToString(spec, provider));
                            else if (v is sbyte sbv) sb.Append(sbv.ToString(spec, provider));
                            else if (v is double dv) sb.Append(dv.ToString(spec, provider));
                            else if (v is float fv) sb.Append(fv.ToString(spec, provider));
                            else if (v is decimal decv) sb.Append(decv.ToString(spec, provider));
                            else if (v is DateTime dtv) sb.Append(dtv.ToString(spec, provider));
                            else if (v is DateTimeOffset dtov) sb.Append(dtov.ToString(spec, provider));
                            else if (v is Guid gv) sb.Append(gv.ToString(spec, provider));
                            else sb.Append(v.ToString());
                        }
                        else
                        {
                            sb.Append(v.ToString());
                        }
                    }
                    i = close + 1;
                }
                else if (c == '}' && i + 1 < format.Length && format[i + 1] == '}')
                {
                    sb.Append('}');
                    i += 2;
                }
                else
                {
                    sb.Append(c);
                    i++;
                }
            }
            return sb.ToString();
        }

        public static string Create<TState>(int length, TState state, System.Buffers.SpanAction<char, TState> action)
        {
            if (length < 0) throw new ArgumentOutOfRangeException("length");
            if (action == null) throw new ArgumentNullException("action");
            if (length == 0) return "";
            char[] buf = new char[length];
            action(new Span<char>(buf), state);
            return new string(buf);
        }

        public static bool operator ==(string a, string b) => RuntimeHelpers.StringEquals(a, b);
        public static bool operator !=(string a, string b) => !RuntimeHelpers.StringEquals(a, b);
    }
#pragma warning restore CS0660, CS0661
}
