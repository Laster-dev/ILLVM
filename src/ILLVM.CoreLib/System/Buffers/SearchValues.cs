namespace System.Buffers
{
    /// <summary>
    /// 提供针对一组固定值的高性能只读查找集合（对齐 .NET 11 System.Buffers.SearchValues&lt;T&gt;，
    /// 零 GC、零装箱、零反射、全 ARC 托管）。
    /// </summary>
    public abstract class SearchValues<T>
    {
        protected SearchValues() { }

        /// <summary>检查指定值是否包含在当前查找集合中。</summary>
        public abstract bool Contains(T value);

        internal virtual int IndexOfAny(ReadOnlySpan<T> span)
        {
            for (int i = 0; i < span.Length; i++)
            {
                if (Contains(span[i]))
                    return i;
            }
            return -1;
        }

        internal virtual int IndexOfAnyExcept(ReadOnlySpan<T> span)
        {
            for (int i = 0; i < span.Length; i++)
            {
                if (!Contains(span[i]))
                    return i;
            }
            return -1;
        }

        internal virtual int LastIndexOfAny(ReadOnlySpan<T> span)
        {
            for (int i = span.Length - 1; i >= 0; i--)
            {
                if (Contains(span[i]))
                    return i;
            }
            return -1;
        }

        internal virtual int LastIndexOfAnyExcept(ReadOnlySpan<T> span)
        {
            for (int i = span.Length - 1; i >= 0; i--)
            {
                if (!Contains(span[i]))
                    return i;
            }
            return -1;
        }
    }

    /// <summary>
    /// 提供用于创建 <see cref="SearchValues{T}"/> 实例的工厂方法（对齐 .NET 11 System.Buffers.SearchValues）。
    /// </summary>
    public static class SearchValues
    {
        /// <summary>创建针对字节集合的 O(1) 256 位位图查找表。</summary>
        public static SearchValues<byte> Create(ReadOnlySpan<byte> values)
        {
            if (values.IsEmpty)
                return EmptySearchValues<byte>.Instance;

            return new ByteBitmapSearchValues(values);
        }

        /// <summary>创建针对字符集合的 O(1) 256 位位图查找表（非 ASCII/Latin-1 字符回退至有序数组查找）。</summary>
        public static SearchValues<char> Create(ReadOnlySpan<char> values)
        {
            if (values.IsEmpty)
                return EmptySearchValues<char>.Instance;

            return new CharBitmapSearchValues(values);
        }

        /// <summary>创建针对字符串中字符集合的 O(1) 256 位位图查找表（非 ASCII/Latin-1 字符回退至有序数组查找）。</summary>
        public static SearchValues<char> Create(string values)
        {
            if (string.IsNullOrEmpty(values))
                return EmptySearchValues<char>.Instance;

            return new CharBitmapSearchValues(values);
        }

        public static SearchValues<string> Create(ReadOnlySpan<string> values, StringComparison comparisonType)
        {
            if (values.IsEmpty)
                return EmptySearchValues<string>.Instance;
            return new StringArraySearchValues(values, comparisonType);
        }

        private sealed class StringArraySearchValues : SearchValues<string>
        {
            private readonly string[] _values;
            private readonly StringComparison _comparison;

            public StringArraySearchValues(ReadOnlySpan<string> values, StringComparison comparison)
            {
                _values = values.ToArray();
                _comparison = comparison;
            }

            public override bool Contains(string value)
            {
                for (int i = 0; i < _values.Length; i++)
                    if (string.Equals(_values[i], value, _comparison)) return true;
                return false;
            }

            internal int IndexOfAnyInChars(ReadOnlySpan<char> span)
            {
                int best = -1;
                for (int i = 0; i < _values.Length; i++)
                {
                    string v = _values[i];
                    if (string.IsNullOrEmpty(v)) return 0;
                    int idx = span.IndexOf(v.AsSpan(), _comparison);
                    if (idx >= 0 && (best < 0 || idx < best))
                        best = idx;
                }
                return best;
            }
        }

        internal static int IndexOfAnyString(ReadOnlySpan<char> span, SearchValues<string> values)
        {
            if (values is StringArraySearchValues sv)
                return sv.IndexOfAnyInChars(span);
            return -1;
        }

        private sealed class EmptySearchValues<T> : SearchValues<T>
        {
            public static readonly EmptySearchValues<T> Instance = new EmptySearchValues<T>();

            private EmptySearchValues() { }

            public override bool Contains(T value) => false;
            internal override int IndexOfAny(ReadOnlySpan<T> span) => -1;
            internal override int IndexOfAnyExcept(ReadOnlySpan<T> span) => span.Length > 0 ? 0 : -1;
            internal override int LastIndexOfAny(ReadOnlySpan<T> span) => -1;
            internal override int LastIndexOfAnyExcept(ReadOnlySpan<T> span) => span.Length > 0 ? span.Length - 1 : -1;
        }

        private sealed class ByteBitmapSearchValues : SearchValues<byte>
        {
            private readonly ulong _b0;
            private readonly ulong _b1;
            private readonly ulong _b2;
            private readonly ulong _b3;

            public ByteBitmapSearchValues(ReadOnlySpan<byte> values)
            {
                ulong b0 = 0, b1 = 0, b2 = 0, b3 = 0;
                for (int i = 0; i < values.Length; i++)
                {
                    int v = values[i];
                    ulong mask = 1UL << (v & 63);
                    switch (v >> 6)
                    {
                        case 0: b0 |= mask; break;
                        case 1: b1 |= mask; break;
                        case 2: b2 |= mask; break;
                        default: b3 |= mask; break;
                    }
                }
                _b0 = b0;
                _b1 = b1;
                _b2 = b2;
                _b3 = b3;
            }

            private bool ContainsCore(byte value)
            {
                ulong word;
                switch (value >> 6)
                {
                    case 0: word = _b0; break;
                    case 1: word = _b1; break;
                    case 2: word = _b2; break;
                    default: word = _b3; break;
                }
                return (word & (1UL << (value & 63))) != 0;
            }

            public override bool Contains(byte value) => ContainsCore(value);

            internal override int IndexOfAny(ReadOnlySpan<byte> span)
            {
                for (int i = 0; i < span.Length; i++)
                {
                    if (ContainsCore(span[i]))
                        return i;
                }
                return -1;
            }

            internal override int IndexOfAnyExcept(ReadOnlySpan<byte> span)
            {
                for (int i = 0; i < span.Length; i++)
                {
                    if (!ContainsCore(span[i]))
                        return i;
                }
                return -1;
            }

            internal override int LastIndexOfAny(ReadOnlySpan<byte> span)
            {
                for (int i = span.Length - 1; i >= 0; i--)
                {
                    if (ContainsCore(span[i]))
                        return i;
                }
                return -1;
            }

            internal override int LastIndexOfAnyExcept(ReadOnlySpan<byte> span)
            {
                for (int i = span.Length - 1; i >= 0; i--)
                {
                    if (!ContainsCore(span[i]))
                        return i;
                }
                return -1;
            }
        }

        private sealed class CharBitmapSearchValues : SearchValues<char>
        {
            private readonly ulong _b0;
            private readonly ulong _b1;
            private readonly ulong _b2;
            private readonly ulong _b3;
            private readonly char[] _nonLatin1;
            private readonly char _minNonLatin1;
            private readonly char _maxNonLatin1;

            public CharBitmapSearchValues(ReadOnlySpan<char> values)
            {
                ulong b0 = 0, b1 = 0, b2 = 0, b3 = 0;
                int nonLatin1Count = 0;

                for (int i = 0; i < values.Length; i++)
                {
                    char c = values[i];
                    if (c < 256)
                    {
                        ulong mask = 1UL << (c & 63);
                        switch (c >> 6)
                        {
                            case 0: b0 |= mask; break;
                            case 1: b1 |= mask; break;
                            case 2: b2 |= mask; break;
                            default: b3 |= mask; break;
                        }
                    }
                    else
                    {
                        nonLatin1Count++;
                    }
                }

                _b0 = b0;
                _b1 = b1;
                _b2 = b2;
                _b3 = b3;

                if (nonLatin1Count > 0)
                {
                    char[] extra = new char[nonLatin1Count];
                    int idx = 0;
                    for (int i = 0; i < values.Length; i++)
                    {
                        char c = values[i];
                        if (c >= 256)
                            extra[idx++] = c;
                    }
                    _nonLatin1 = SortAndDeduplicate(extra);
                    _minNonLatin1 = _nonLatin1[0];
                    _maxNonLatin1 = _nonLatin1[_nonLatin1.Length - 1];
                }
            }

            public CharBitmapSearchValues(string values)
            {
                ulong b0 = 0, b1 = 0, b2 = 0, b3 = 0;
                int nonLatin1Count = 0;

                for (int i = 0; i < values.Length; i++)
                {
                    char c = values[i];
                    if (c < 256)
                    {
                        ulong mask = 1UL << (c & 63);
                        switch (c >> 6)
                        {
                            case 0: b0 |= mask; break;
                            case 1: b1 |= mask; break;
                            case 2: b2 |= mask; break;
                            default: b3 |= mask; break;
                        }
                    }
                    else
                    {
                        nonLatin1Count++;
                    }
                }

                _b0 = b0;
                _b1 = b1;
                _b2 = b2;
                _b3 = b3;

                if (nonLatin1Count > 0)
                {
                    char[] extra = new char[nonLatin1Count];
                    int idx = 0;
                    for (int i = 0; i < values.Length; i++)
                    {
                        char c = values[i];
                        if (c >= 256)
                            extra[idx++] = c;
                    }
                    _nonLatin1 = SortAndDeduplicate(extra);
                    _minNonLatin1 = _nonLatin1[0];
                    _maxNonLatin1 = _nonLatin1[_nonLatin1.Length - 1];
                }
            }

            private static char[] SortAndDeduplicate(char[] arr)
            {
                // Insertion sort for small arrays, heapsort-free iterative quicksort/shellsort for larger arrays.
                int n = arr.Length;
                for (int gap = n >> 1; gap > 0; gap >>= 1)
                {
                    for (int i = gap; i < n; i++)
                    {
                        char temp = arr[i];
                        int j = i;
                        while (j >= gap && arr[j - gap] > temp)
                        {
                            arr[j] = arr[j - gap];
                            j -= gap;
                        }
                        arr[j] = temp;
                    }
                }

                int unique = 1;
                for (int i = 1; i < n; i++)
                {
                    if (arr[i] != arr[unique - 1])
                        arr[unique++] = arr[i];
                }

                if (unique == n)
                    return arr;

                char[] result = new char[unique];
                for (int i = 0; i < unique; i++)
                    result[i] = arr[i];
                return result;
            }

            private bool ContainsCore(char value)
            {
                if (value < 256)
                {
                    ulong word;
                    switch (value >> 6)
                    {
                        case 0: word = _b0; break;
                        case 1: word = _b1; break;
                        case 2: word = _b2; break;
                        default: word = _b3; break;
                    }
                    return (word & (1UL << (value & 63))) != 0;
                }

                char[] extra = _nonLatin1;
                if (extra == null || value < _minNonLatin1 || value > _maxNonLatin1)
                    return false;

                int len = extra.Length;
                if (len <= 8)
                {
                    for (int i = 0; i < len; i++)
                    {
                        if (extra[i] == value)
                            return true;
                    }
                    return false;
                }

                int lo = 0;
                int hi = len - 1;
                while (lo <= hi)
                {
                    int mid = lo + ((hi - lo) >> 1);
                    char midVal = extra[mid];
                    if (midVal == value)
                        return true;
                    if (midVal < value)
                        lo = mid + 1;
                    else
                        hi = mid - 1;
                }
                return false;
            }

            public override bool Contains(char value) => ContainsCore(value);

            internal override unsafe int IndexOfAny(ReadOnlySpan<char> span)
            {
                char* p = (char*)span._ptr;
                int len = span._length;
                ulong b0 = _b0, b1 = _b1, b2 = _b2, b3 = _b3;
                char[] extra = _nonLatin1;
                for (int i = 0; i < len; i++)
                {
                    char c = p[i];
                    if (c < 256)
                    {
                        ulong word = (c >> 6) switch { 0 => b0, 1 => b1, 2 => b2, _ => b3 };
                        if ((word & (1UL << (c & 63))) != 0)
                            return i;
                    }
                    else if (extra != null && c >= _minNonLatin1 && c <= _maxNonLatin1 && ContainsCore(c))
                    {
                        return i;
                    }
                }
                return -1;
            }

            internal override int IndexOfAnyExcept(ReadOnlySpan<char> span)
            {
                for (int i = 0; i < span.Length; i++)
                {
                    if (!ContainsCore(span[i]))
                        return i;
                }
                return -1;
            }

            internal override int LastIndexOfAny(ReadOnlySpan<char> span)
            {
                for (int i = span.Length - 1; i >= 0; i--)
                {
                    if (ContainsCore(span[i]))
                        return i;
                }
                return -1;
            }

            internal override int LastIndexOfAnyExcept(ReadOnlySpan<char> span)
            {
                for (int i = span.Length - 1; i >= 0; i--)
                {
                    if (!ContainsCore(span[i]))
                        return i;
                }
                return -1;
            }
        }
    }
}

namespace System
{
    using System.Buffers;

    /// <summary>
    /// 为 <see cref="ReadOnlySpan{T}"/> 和 <see cref="Span{T}"/> 提供基于 <see cref="SearchValues{T}"/> 的高性能查找扩展方法。
    /// </summary>
    public static class SearchValuesSpanExtensions
    {
        public static int IndexOfAny<T>(this ReadOnlySpan<T> span, SearchValues<T> values)
        {
            if (values == null) throw new ArgumentNullException("values");
            return values.IndexOfAny(span);
        }

        public static int IndexOfAny<T>(this Span<T> span, SearchValues<T> values)
        {
            if (values == null) throw new ArgumentNullException("values");
            return values.IndexOfAny((ReadOnlySpan<T>)span);
        }

        public static int IndexOfAnyExcept<T>(this ReadOnlySpan<T> span, SearchValues<T> values)
        {
            if (values == null) throw new ArgumentNullException("values");
            return values.IndexOfAnyExcept(span);
        }

        public static int IndexOfAnyExcept<T>(this Span<T> span, SearchValues<T> values)
        {
            if (values == null) throw new ArgumentNullException("values");
            return values.IndexOfAnyExcept((ReadOnlySpan<T>)span);
        }

        public static int LastIndexOfAny<T>(this ReadOnlySpan<T> span, SearchValues<T> values)
        {
            if (values == null) throw new ArgumentNullException("values");
            return values.LastIndexOfAny(span);
        }

        public static int LastIndexOfAny<T>(this Span<T> span, SearchValues<T> values)
        {
            if (values == null) throw new ArgumentNullException("values");
            return values.LastIndexOfAny((ReadOnlySpan<T>)span);
        }

        public static int LastIndexOfAnyExcept<T>(this ReadOnlySpan<T> span, SearchValues<T> values)
        {
            if (values == null) throw new ArgumentNullException("values");
            return values.LastIndexOfAnyExcept(span);
        }

        public static int LastIndexOfAnyExcept<T>(this Span<T> span, SearchValues<T> values)
        {
            if (values == null) throw new ArgumentNullException("values");
            return values.LastIndexOfAnyExcept((ReadOnlySpan<T>)span);
        }

        public static bool ContainsAny<T>(this ReadOnlySpan<T> span, SearchValues<T> values)
        {
            if (values == null) throw new ArgumentNullException("values");
            return values.IndexOfAny(span) >= 0;
        }

        public static bool ContainsAny<T>(this Span<T> span, SearchValues<T> values)
        {
            if (values == null) throw new ArgumentNullException("values");
            return values.IndexOfAny((ReadOnlySpan<T>)span) >= 0;
        }

        public static bool ContainsAnyExcept<T>(this ReadOnlySpan<T> span, SearchValues<T> values)
        {
            if (values == null) throw new ArgumentNullException("values");
            return values.IndexOfAnyExcept(span) >= 0;
        }

        public static bool ContainsAnyExcept<T>(this Span<T> span, SearchValues<T> values)
        {
            if (values == null) throw new ArgumentNullException("values");
            return values.IndexOfAnyExcept((ReadOnlySpan<T>)span) >= 0;
        }

        public static int IndexOfAny(this ReadOnlySpan<char> span, SearchValues<string> values)
        {
            if (values == null) throw new ArgumentNullException("values");
            return SearchValues.IndexOfAnyString(span, values);
        }

        public static int IndexOfAny(this Span<char> span, SearchValues<string> values)
        {
            if (values == null) throw new ArgumentNullException("values");
            return SearchValues.IndexOfAnyString((ReadOnlySpan<char>)span, values);
        }

        public static bool ContainsAnyExcept<T>(this ReadOnlySpan<T> span, T value) where T : IEquatable<T>
        {
            for (int i = 0; i < span.Length; i++)
                if (!span[i].Equals(value)) return true;
            return false;
        }

        public static bool ContainsAnyExcept<T>(this ReadOnlySpan<T> span, T value0, T value1) where T : IEquatable<T>
        {
            for (int i = 0; i < span.Length; i++)
                if (!span[i].Equals(value0) && !span[i].Equals(value1)) return true;
            return false;
        }

        public static bool ContainsAnyExcept<T>(this ReadOnlySpan<T> span, T value0, T value1, T value2) where T : IEquatable<T>
        {
            for (int i = 0; i < span.Length; i++)
                if (!span[i].Equals(value0) && !span[i].Equals(value1) && !span[i].Equals(value2)) return true;
            return false;
        }

        public static bool ContainsAnyExcept<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> values) where T : IEquatable<T>
        {
            for (int i = 0; i < span.Length; i++)
            {
                bool found = false;
                for (int j = 0; j < values.Length; j++)
                    if (span[i].Equals(values[j])) { found = true; break; }
                if (!found) return true;
            }
            return false;
        }

        public static ReadOnlySpan<T> TrimStart<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> trimElements) where T : IEquatable<T>
        {
            int start = 0;
            while (start < span.Length)
            {
                bool match = false;
                for (int j = 0; j < trimElements.Length; j++)
                    if (span[start].Equals(trimElements[j])) { match = true; break; }
                if (!match) break;
                start++;
            }
            return span.Slice(start);
        }

        public static ReadOnlySpan<T> TrimEnd<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> trimElements) where T : IEquatable<T>
        {
            int end = span.Length;
            while (end > 0)
            {
                bool match = false;
                for (int j = 0; j < trimElements.Length; j++)
                    if (span[end - 1].Equals(trimElements[j])) { match = true; break; }
                if (!match) break;
                end--;
            }
            return span.Slice(0, end);
        }

        public static ReadOnlySpan<T> Trim<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> trimElements) where T : IEquatable<T>
            => span.TrimStart(trimElements).TrimEnd(trimElements);

        public static int ToUpperInvariant(this ReadOnlySpan<char> source, Span<char> destination)
        {
            if (destination.Length < source.Length) return -1;
            for (int i = 0; i < source.Length; i++)
                destination[i] = char.ToUpperInvariant(source[i]);
            return source.Length;
        }

        public static int ToLowerInvariant(this ReadOnlySpan<char> source, Span<char> destination)
        {
            if (destination.Length < source.Length) return -1;
            for (int i = 0; i < source.Length; i++)
                destination[i] = char.ToLowerInvariant(source[i]);
            return source.Length;
        }

        public static bool StartsWith<T>(this ReadOnlySpan<T> span, T value) where T : IEquatable<T>
            => span.Length > 0 && span[0].Equals(value);

        public static bool EndsWith<T>(this ReadOnlySpan<T> span, T value) where T : IEquatable<T>
            => span.Length > 0 && span[span.Length - 1].Equals(value);

        public static void Sort<T>(this Span<T> span)
            => Sort(span, Collections.Generic.Comparer<T>.Default);

        public static void Sort<T>(this Span<T> span, Comparison<T> comparison)
        {
            if (comparison == null) throw new ArgumentNullException(nameof(comparison));
            if (span.Length <= 1) return;
            QuickSortSpan(span, 0, span.Length - 1, comparison);
        }

        public static void Sort<T, TComparer>(this Span<T> span, TComparer comparer) where TComparer : Collections.Generic.IComparer<T>
        {
            if (span.Length <= 1) return;
            Collections.Generic.IComparer<T> cmp = comparer ?? (Collections.Generic.IComparer<T>)Collections.Generic.Comparer<T>.Default;
            QuickSortSpan(span, 0, span.Length - 1, (a, b) => cmp.Compare(a, b));
        }

        public static void Sort<TKey, TValue>(this Span<TKey> keys, Span<TValue> items)
        {
            if (keys.Length != items.Length) throw new ArgumentException("Keys and items spans must have the same length.");
            if (keys.Length <= 1) return;
            var cmp = Collections.Generic.Comparer<TKey>.Default;
            QuickSortPair(keys, items, 0, keys.Length - 1, cmp);
        }

        private static void QuickSortPair<TKey, TValue>(Span<TKey> keys, Span<TValue> items, int lo, int hi, Collections.Generic.IComparer<TKey> cmp)
        {
            while (lo < hi)
            {
                int i = lo, j = hi;
                TKey pivot = keys[lo + ((hi - lo) >> 1)];
                while (i <= j)
                {
                    while (cmp.Compare(keys[i], pivot) < 0) i++;
                    while (cmp.Compare(keys[j], pivot) > 0) j--;
                    if (i <= j)
                    {
                        TKey tk = keys[i]; keys[i] = keys[j]; keys[j] = tk;
                        TValue tv = items[i]; items[i] = items[j]; items[j] = tv;
                        i++;
                        j--;
                    }
                }
                if (j - lo < hi - i)
                {
                    if (lo < j) QuickSortPair(keys, items, lo, j, cmp);
                    lo = i;
                }
                else
                {
                    if (i < hi) QuickSortPair(keys, items, i, hi, cmp);
                    hi = j;
                }
            }
        }

        public static int CommonPrefixLength<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> other) where T : IEquatable<T>
        {
            int len = span.Length < other.Length ? span.Length : other.Length;
            for (int i = 0; i < len; i++)
                if (!span[i].Equals(other[i])) return i;
            return len;
        }

        public static int IndexOfAnyExcept<T>(this ReadOnlySpan<T> span, T value) where T : IEquatable<T>
        {
            for (int i = 0; i < span.Length; i++)
                if (!span[i].Equals(value)) return i;
            return -1;
        }

        private static void QuickSortSpan<T>(Span<T> span, int lo, int hi, Comparison<T> cmp)
        {
            while (lo < hi)
            {
                int i = lo, j = hi;
                T pivot = span[lo + ((hi - lo) >> 1)];
                while (i <= j)
                {
                    while (cmp(span[i], pivot) < 0) i++;
                    while (cmp(span[j], pivot) > 0) j--;
                    if (i <= j)
                    {
                        T tmp = span[i];
                        span[i] = span[j];
                        span[j] = tmp;
                        i++;
                        j--;
                    }
                }
                if (j - lo < hi - i)
                {
                    if (lo < j) QuickSortSpan(span, lo, j, cmp);
                    lo = i;
                }
                else
                {
                    if (i < hi) QuickSortSpan(span, i, hi, cmp);
                    hi = j;
                }
            }
        }
    }
}
