#nullable enable

using System;
using System.Text;

namespace System.Globalization
{
    public sealed class SortVersion : IEquatable<SortVersion>
    {
        public SortVersion(int fullVersion, Guid sortId)
        {
            FullVersion = fullVersion;
            SortId = sortId;
        }

        public int FullVersion { get; }
        public Guid SortId { get; }

        public override bool Equals(object? obj) => obj is SortVersion other && Equals(other);
        public bool Equals(SortVersion? other) => other is not null && FullVersion == other.FullVersion && SortId == other.SortId;
        public override int GetHashCode() => HashCode.Combine(FullVersion, SortId);
        public static bool operator ==(SortVersion? left, SortVersion? right) => left is null ? right is null : left.Equals(right);
        public static bool operator !=(SortVersion? left, SortVersion? right) => !(left == right);
    }

    public sealed class SortKey
    {
        internal SortKey(CompareInfo compareInfo, string str, CompareOptions options, byte[] keyData)
        {
            OriginalString = str;
            KeyData = keyData;
            Options = options;
            _compareInfoName = compareInfo.Name;
        }

        private readonly string _compareInfoName;
        public string OriginalString { get; }
        public byte[] KeyData { get; }
        public CompareOptions Options { get; }

        public static int Compare(SortKey sortkey1, SortKey sortkey2)
        {
            if (sortkey1 == null) throw new ArgumentNullException(nameof(sortkey1));
            if (sortkey2 == null) throw new ArgumentNullException(nameof(sortkey2));
            byte[] a = sortkey1.KeyData;
            byte[] b = sortkey2.KeyData;
            int min = Math.Min(a.Length, b.Length);
            for (int i = 0; i < min; i++)
            {
                if (a[i] != b[i]) return a[i] < b[i] ? -1 : 1;
            }
            return a.Length.CompareTo(b.Length);
        }

        public override bool Equals(object? value)
            => value is SortKey other && _compareInfoName == other._compareInfoName && Compare(this, other) == 0;

        public override int GetHashCode()
        {
            int h = 17;
            for (int i = 0; i < KeyData.Length; i++) h = h * 31 + KeyData[i];
            return h;
        }

        public override string ToString() => $"SortKey - {_compareInfoName}, {Options}, {OriginalString}";
    }

    public partial class CompareInfo
    {
        private static readonly SortVersion s_version = new SortVersion(0, Guid.Empty);

        public int LCID => string.IsNullOrEmpty(_name) ? 127 : 1033;
        public SortVersion Version => s_version;

        public static CompareInfo GetCompareInfo(int culture)
            => culture == 127 ? CultureInfo.InvariantCulture.CompareInfo : GetCompareInfo(culture == 1033 ? "en-US" : string.Empty);

        public override bool Equals(object? value)
            => value is CompareInfo other && Equals(other);

        public int Compare(string? string1, int offset1, string? string2, int offset2)
            => Compare(string1, offset1, (string1?.Length ?? 0) - offset1, string2, offset2, (string2?.Length ?? 0) - offset2, CompareOptions.None);

        public int Compare(string? string1, int offset1, int length1, string? string2, int offset2, int length2)
            => Compare(string1, offset1, length1, string2, offset2, length2, CompareOptions.None);

        public int IndexOf(string source, char value, int startIndex)
            => IndexOf(source, value, startIndex, (source?.Length ?? 0) - startIndex, CompareOptions.None);

        public int IndexOf(string source, char value, int startIndex, CompareOptions options)
            => IndexOf(source, value, startIndex, (source?.Length ?? 0) - startIndex, options);

        public int IndexOf(string source, char value, int startIndex, int count)
            => IndexOf(source, value, startIndex, count, CompareOptions.None);

        public int IndexOf(string source, string value, int startIndex)
            => IndexOf(source, value, startIndex, (source?.Length ?? 0) - startIndex, CompareOptions.None);

        public int IndexOf(string source, string value, int startIndex, int count)
            => IndexOf(source, value, startIndex, count, CompareOptions.None);

        public int IndexOf(ReadOnlySpan<char> source, Rune value, CompareOptions options = CompareOptions.None)
        {
            Span<char> buf = stackalloc char[2];
            int len = value.EncodeToUtf16(buf);
            return IndexOf(source, buf.Slice(0, len), options);
        }

        public int IndexOf(ReadOnlySpan<char> source, ReadOnlySpan<char> value, CompareOptions options, out int matchLength)
        {
            int idx = IndexOf(source, value, options);
            matchLength = idx >= 0 ? value.Length : 0;
            return idx;
        }

        public int LastIndexOf(string source, char value)
            => LastIndexOf(source, value, (source?.Length ?? 0) - 1, source?.Length ?? 0, CompareOptions.None);

        public int LastIndexOf(string source, char value, CompareOptions options)
            => LastIndexOf(source, value, (source?.Length ?? 0) - 1, source?.Length ?? 0, options);

        public int LastIndexOf(string source, char value, int startIndex)
            => LastIndexOf(source, value, startIndex, startIndex + 1, CompareOptions.None);

        public int LastIndexOf(string source, char value, int startIndex, CompareOptions options)
            => LastIndexOf(source, value, startIndex, startIndex + 1, options);

        public int LastIndexOf(string source, char value, int startIndex, int count)
            => LastIndexOf(source, value, startIndex, count, CompareOptions.None);

        public int LastIndexOf(string source, char value, int startIndex, int count, CompareOptions options)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (source.Length == 0) return -1;
            if (startIndex < 0 || startIndex >= source.Length) throw new ArgumentOutOfRangeException(nameof(startIndex));
            if (count < 0 || startIndex - count + 1 < 0) throw new ArgumentOutOfRangeException(nameof(count));
            int min = startIndex - count + 1;
            for (int i = startIndex; i >= min; i--)
            {
                if (Compare(source.AsSpan(i, 1), new ReadOnlySpan<char>(new[] { value }), options) == 0)
                    return i;
            }
            return -1;
        }

        public int LastIndexOf(string source, string value)
            => LastIndexOf(source, value, Math.Max(0, (source?.Length ?? 0) - 1), source?.Length ?? 0, CompareOptions.None);

        public int LastIndexOf(string source, string value, int startIndex)
            => LastIndexOf(source, value, startIndex, startIndex + 1, CompareOptions.None);

        public int LastIndexOf(string source, string value, int startIndex, CompareOptions options)
            => LastIndexOf(source, value, startIndex, startIndex + 1, options);

        public int LastIndexOf(string source, string value, int startIndex, int count)
            => LastIndexOf(source, value, startIndex, count, CompareOptions.None);

        public int LastIndexOf(string source, string value, int startIndex, int count, CompareOptions options)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (value == null) throw new ArgumentNullException(nameof(value));
            if (source.Length == 0) return value.Length == 0 ? 0 : -1;
            if (startIndex < 0 || startIndex >= source.Length) throw new ArgumentOutOfRangeException(nameof(startIndex));
            if (count < 0 || startIndex - count + 1 < 0) throw new ArgumentOutOfRangeException(nameof(count));
            int min = startIndex - count + 1;
            int idx = LastIndexOf(source.AsSpan(min, count), value.AsSpan(), options);
            return idx >= 0 ? min + idx : -1;
        }

        public int LastIndexOf(ReadOnlySpan<char> source, ReadOnlySpan<char> value, CompareOptions options = CompareOptions.None)
        {
            if (value.Length == 0) return source.Length;
            if (value.Length > source.Length) return -1;
            for (int i = source.Length - value.Length; i >= 0; i--)
            {
                if (Compare(source.Slice(i, value.Length), value, options) == 0)
                    return i;
            }
            return -1;
        }

        public int LastIndexOf(ReadOnlySpan<char> source, ReadOnlySpan<char> value, CompareOptions options, out int matchLength)
        {
            int idx = LastIndexOf(source, value, options);
            matchLength = idx >= 0 ? value.Length : 0;
            return idx;
        }

        public int LastIndexOf(ReadOnlySpan<char> source, Rune value, CompareOptions options = CompareOptions.None)
        {
            Span<char> buf = stackalloc char[2];
            int len = value.EncodeToUtf16(buf);
            return LastIndexOf(source, buf.Slice(0, len), options);
        }

        public bool IsPrefix(ReadOnlySpan<char> source, ReadOnlySpan<char> prefix, CompareOptions options, out int matchLength)
        {
            bool ok = IsPrefix(source, prefix, options);
            matchLength = ok ? prefix.Length : 0;
            return ok;
        }

        public bool IsSuffix(ReadOnlySpan<char> source, ReadOnlySpan<char> suffix, CompareOptions options, out int matchLength)
        {
            bool ok = IsSuffix(source, suffix, options);
            matchLength = ok ? suffix.Length : 0;
            return ok;
        }

        public int GetHashCode(string source, CompareOptions options)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return GetHashCode(source.AsSpan(), options);
        }

        public int GetHashCode(ReadOnlySpan<char> source, CompareOptions options)
        {
            bool ignoreCase = (options & (CompareOptions.IgnoreCase | CompareOptions.OrdinalIgnoreCase)) != 0;
            int h = 17;
            for (int i = 0; i < source.Length; i++)
            {
                char c = ignoreCase ? char.ToUpperInvariant(source[i]) : source[i];
                h = h * 31 + c;
            }
            return h;
        }

        public SortKey GetSortKey(string source) => GetSortKey(source, CompareOptions.None);

        public SortKey GetSortKey(string source, CompareOptions options)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            int len = GetSortKeyLength(source.AsSpan(), options);
            byte[] keyData = new byte[len];
            GetSortKey(source.AsSpan(), keyData, options);
            return new SortKey(this, source, options, keyData);
        }

        public int GetSortKeyLength(ReadOnlySpan<char> source, CompareOptions options = CompareOptions.None)
            => source.Length * 2;

        public int GetSortKey(ReadOnlySpan<char> source, Span<byte> destination, CompareOptions options = CompareOptions.None)
        {
            int needed = source.Length * 2;
            if (destination.Length < needed) throw new ArgumentException("Destination too small.", nameof(destination));
            bool ignoreCase = (options & (CompareOptions.IgnoreCase | CompareOptions.OrdinalIgnoreCase)) != 0;
            for (int i = 0; i < source.Length; i++)
            {
                char c = ignoreCase ? char.ToUpperInvariant(source[i]) : source[i];
                destination[i * 2] = (byte)(c >> 8);
                destination[i * 2 + 1] = (byte)(c & 0xFF);
            }
            return needed;
        }

        public static bool IsSortable(char ch) => !char.IsControl(ch) && ch != '\uFFFD';
        public static bool IsSortable(Rune value) => !Rune.IsControl(value) && value.Value != 0xFFFD;
        public static bool IsSortable(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            return IsSortable(text.AsSpan());
        }
        public static bool IsSortable(ReadOnlySpan<char> text)
        {
            for (int i = 0; i < text.Length; i++)
                if (!IsSortable(text[i])) return false;
            return true;
        }
    }
}
