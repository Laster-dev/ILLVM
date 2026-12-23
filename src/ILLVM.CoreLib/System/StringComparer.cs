using System.Collections;
using System.Collections.Generic;
using System.Globalization;

namespace System
{
    /// <summary>表示使用特定大小写、区域性或序数规则的字符串比较操作（对齐 .NET 11 System.StringComparer）。</summary>
    public abstract partial class StringComparer : IComparer, IEqualityComparer, IComparer<string>, IEqualityComparer<string>
    {
        private static StringComparer s_ordinal;
        private static StringComparer s_ordinalIgnoreCase;
        private static StringComparer s_invariant;
        private static StringComparer s_invariantIgnoreCase;
        private static StringComparer s_current;
        private static StringComparer s_currentIgnoreCase;

        public static StringComparer Ordinal => s_ordinal ?? (s_ordinal = new OrdinalStringComparer(false));
        public static StringComparer OrdinalIgnoreCase => s_ordinalIgnoreCase ?? (s_ordinalIgnoreCase = new OrdinalStringComparer(true));
        public static StringComparer InvariantCulture => s_invariant ?? (s_invariant = new CultureStringComparer(CultureInfo.InvariantCulture, false));
        public static StringComparer InvariantCultureIgnoreCase => s_invariantIgnoreCase ?? (s_invariantIgnoreCase = new CultureStringComparer(CultureInfo.InvariantCulture, true));
        public static StringComparer CurrentCulture => s_current ?? (s_current = new CultureStringComparer(CultureInfo.CurrentCulture, false));
        public static StringComparer CurrentCultureIgnoreCase => s_currentIgnoreCase ?? (s_currentIgnoreCase = new CultureStringComparer(CultureInfo.CurrentCulture, true));

        public static StringComparer FromComparison(StringComparison comparisonType)
        {
            switch (comparisonType)
            {
                case StringComparison.Ordinal: return Ordinal;
                case StringComparison.OrdinalIgnoreCase: return OrdinalIgnoreCase;
                case StringComparison.InvariantCulture: return InvariantCulture;
                case StringComparison.InvariantCultureIgnoreCase: return InvariantCultureIgnoreCase;
                case StringComparison.CurrentCulture: return CurrentCulture;
                case StringComparison.CurrentCultureIgnoreCase: return CurrentCultureIgnoreCase;
                default: throw new ArgumentException("Invalid StringComparison.");
            }
        }

        public static StringComparer Create(CultureInfo culture, bool ignoreCase)
        {
            if (culture == null) throw new ArgumentNullException("culture");
            return new CultureStringComparer(culture, ignoreCase);
        }

        public static StringComparer Create(CultureInfo culture, CompareOptions options)
        {
            if (culture == null) throw new ArgumentNullException("culture");
            return new CultureStringComparer(culture, (options & CompareOptions.IgnoreCase) != 0);
        }

        public abstract int Compare(string x, string y);
        public abstract bool Equals(string x, string y);
        public abstract int GetHashCode(string obj);

        public int Compare(object x, object y)
        {
            if (x == y) return 0;
            if (x == null) return -1;
            if (y == null) return 1;
            if (x is string sx && y is string sy) return Compare(sx, sy);
            throw new ArgumentException("Objects must be of type String.");
        }

        public new bool Equals(object x, object y)
        {
            if (x == y) return true;
            if (x == null || y == null) return false;
            if (x is string sx && y is string sy) return Equals(sx, sy);
            return x.Equals(y);
        }

        public int GetHashCode(object obj)
        {
            if (obj == null) throw new ArgumentNullException("obj");
            if (obj is string s) return GetHashCode(s);
            return obj.GetHashCode();
        }

        private sealed class OrdinalStringComparer : StringComparer, IAlternateEqualityComparer<ReadOnlySpan<char>, string>
        {
            private readonly bool _ignoreCase;
            public OrdinalStringComparer(bool ignoreCase) { _ignoreCase = ignoreCase; }

            public override int Compare(string x, string y)
                => string.Compare(x, y, _ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

            public override bool Equals(string x, string y)
                => string.Equals(x, y, _ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

            public override int GetHashCode(string obj)
            {
                if (obj == null) return 0;
                return _ignoreCase ? obj.ToUpperInvariant().GetHashCode() : obj.GetHashCode();
            }

            public bool Equals(ReadOnlySpan<char> alternate, string other)
                => other != null && alternate.Equals(other.AsSpan(), _ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

            public int GetHashCode(ReadOnlySpan<char> alternate)
                => string.GetHashCode(alternate, _ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

            public string Create(ReadOnlySpan<char> alternate)
                => alternate.ToString();
        }

        private sealed class CultureStringComparer : StringComparer, IAlternateEqualityComparer<ReadOnlySpan<char>, string>
        {
            private readonly CultureInfo _culture;
            private readonly bool _ignoreCase;
            public CultureStringComparer(CultureInfo culture, bool ignoreCase)
            {
                _culture = culture;
                _ignoreCase = ignoreCase;
            }

            public override int Compare(string x, string y)
                => _culture.CompareInfo.Compare(x, y, _ignoreCase ? CompareOptions.IgnoreCase : CompareOptions.None);

            public override bool Equals(string x, string y)
                => Compare(x, y) == 0;

            public override int GetHashCode(string obj)
            {
                if (obj == null) return 0;
                return _ignoreCase ? _culture.TextInfo.ToUpper(obj).GetHashCode() : obj.GetHashCode();
            }

            public bool Equals(ReadOnlySpan<char> alternate, string other)
                => other != null && Compare(alternate.ToString(), other) == 0;

            public int GetHashCode(ReadOnlySpan<char> alternate)
                => ((StringComparer)this).GetHashCode(alternate.ToString());

            public string Create(ReadOnlySpan<char> alternate)
                => alternate.ToString();
        }
    }

    /// <summary>基于 CompareInfo 与完整 CompareOptions 的区域性比较器（供 GlobalizationExtensions 使用）。</summary>
    internal sealed class CultureAwareComparer : StringComparer
    {
        private readonly CompareInfo _compareInfo;
        private readonly CompareOptions _options;

        internal CultureAwareComparer(CompareInfo compareInfo, CompareOptions options)
        {
            _compareInfo = compareInfo;
            _options = options;
        }

        public override int Compare(string x, string y)
            => _compareInfo.Compare(x, y, _options);

        public override bool Equals(string x, string y)
            => Compare(x, y) == 0;

        public override int GetHashCode(string obj)
        {
            if (obj == null) return 0;
            if (_options == CompareOptions.None) return obj.GetHashCode();
            if ((_options & ~CompareOptions.IgnoreCase) == 0) return obj.ToUpperInvariant().GetHashCode();
            // 忽略重音/符号等宽松选项下相等字符串可能写法不同；返回稳定常量以保持哈希契约。
            return 0;
        }
    }
}
