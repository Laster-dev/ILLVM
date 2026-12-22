using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace System.Linq
{
    /// <summary>
    /// 表示具有公共键的对象集合（协变接口，零装箱）。
    /// </summary>
    public interface IGrouping<out TKey, out TElement> : IEnumerable<TElement>
    {
        TKey Key { get; }
    }

    /// <summary>
    /// 表示按键分组的元素集合（单向持有元素列表，零 ARC 循环引用，支持零分配值类型 foreach）。
    /// </summary>
    public sealed class Grouping<TKey, TElement> : IGrouping<TKey, TElement>
    {
        private readonly TKey _key;
        private readonly List<TElement> _elements;

        public Grouping(TKey key)
        {
            _key = key;
            _elements = new List<TElement>();
        }

        internal Grouping(TKey key, int initialCapacity)
        {
            _key = key;
            _elements = new List<TElement>(initialCapacity);
        }

        public TKey Key => _key;
        public int Count => _elements.Count;
        public TElement this[int index] => _elements[index];

        internal List<TElement> Elements => _elements;

        internal void Add(TElement element) => _elements.Add(element);

        public List<TElement> ToList()
        {
            var copy = new List<TElement>(_elements.Count);
            copy.AddRange(_elements);
            return copy;
        }

        public TElement[] ToArray() => _elements.ToArray();

        public List<TElement>.Enumerator GetEnumerator() => _elements.GetEnumerator();

        IEnumerator<TElement> IEnumerable<TElement>.GetEnumerator() => ((IEnumerable<TElement>)_elements).GetEnumerator();
    }

    /// <summary>
    /// 定义将数据结构的键映射到值序列的索引器、大小属性和布尔搜索方法。
    /// </summary>
    public interface ILookup<TKey, TElement> : IEnumerable<IGrouping<TKey, TElement>>
    {
        int Count { get; }
        IEnumerable<TElement> this[TKey key] { get; }
        bool Contains(TKey key);
    }

    /// <summary>
    /// 表示键映射到值集合的只读集合（保持首次出现键顺序，单向引用树，零 ARC 循环引用）。
    /// </summary>
    public sealed class Lookup<TKey, TElement> : ILookup<TKey, TElement>
    {
        private readonly List<Grouping<TKey, TElement>> _groups;
        private readonly Dictionary<TKey, int> _keyToIndex;

        internal Lookup(IEqualityComparer<TKey> comparer)
        {
            _groups = new List<Grouping<TKey, TElement>>();
            _keyToIndex = new Dictionary<TKey, int>(comparer);
        }

        internal Lookup(int capacity, IEqualityComparer<TKey> comparer)
        {
            _groups = new List<Grouping<TKey, TElement>>(capacity);
            _keyToIndex = new Dictionary<TKey, int>(capacity, comparer);
        }

        internal void Add(TKey key, TElement element)
        {
            if (_keyToIndex.TryGetValue(key, out int idx))
            {
                _groups[idx].Add(element);
            }
            else
            {
                var group = new Grouping<TKey, TElement>(key);
                group.Add(element);
                _keyToIndex.Add(key, _groups.Count);
                _groups.Add(group);
            }
        }

        public int Count => _groups.Count;

        public IEnumerable<TElement> this[TKey key]
        {
            get
            {
                if (_keyToIndex.TryGetValue(key, out int idx))
                    return _groups[idx];
                return new List<TElement>(0);
            }
        }

        public bool Contains(TKey key) => _keyToIndex.ContainsKey(key);

        public List<TResult> ApplyResultSelector<TResult>(Func<TKey, IEnumerable<TElement>, TResult> resultSelector)
        {
            if (resultSelector == null) throw new ArgumentNullException("resultSelector");
            var res = new List<TResult>(_groups.Count);
            for (int i = 0; i < _groups.Count; i++)
            {
                var g = _groups[i];
                res.Add(resultSelector(g.Key, g));
            }
            return res;
        }

        public List<Grouping<TKey, TElement>>.Enumerator GetEnumerator() => _groups.GetEnumerator();

        IEnumerator<IGrouping<TKey, TElement>> IEnumerable<IGrouping<TKey, TElement>>.GetEnumerator()
            => new RefEnumerator(_groups);

        private sealed class RefEnumerator : IEnumerator<IGrouping<TKey, TElement>>
        {
            private readonly List<Grouping<TKey, TElement>> _groups;
            private int _index;

            public RefEnumerator(List<Grouping<TKey, TElement>> groups)
            {
                _groups = groups;
                _index = -1;
            }

            public IGrouping<TKey, TElement> Current => _groups[_index];

            public bool MoveNext()
            {
                _index++;
                return _index < _groups.Count;
            }

            public void Reset() => _index = -1;
            public void Dispose() { }
        }
    }

    /// <summary>
    /// 零装箱、编译期单态化的标准 System.Linq.Enumerable 查询算子集合（支持数组与 List&lt;T&gt; 的流式链式调用）。
    /// </summary>
    public static class Enumerable
    {
        /* === 生成算子 === */
        public static List<int> Range(int start, int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            var res = new List<int>(count);
            for (int i = 0; i < count; i++) res.Add(start + i);
            return res;
        }

        public static List<TResult> Repeat<TResult>(TResult element, int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            var res = new List<TResult>(count);
            for (int i = 0; i < count; i++) res.Add(element);
            return res;
        }

        public static List<TResult> Empty<TResult>() => new List<TResult>(0);

        /* === List<T> 扩展算子 === */
        public static List<T> Where<T>(this List<T> source, Func<T, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (predicate == null) throw new ArgumentNullException("predicate");
            var res = new List<T>();
            for (int i = 0; i < source.Count; i++)
                if (predicate(source[i])) res.Add(source[i]);
            return res;
        }

        public static List<TResult> Select<TSource, TResult>(this List<TSource> source, Func<TSource, TResult> selector)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (selector == null) throw new ArgumentNullException("selector");
            var res = new List<TResult>(source.Count);
            for (int i = 0; i < source.Count; i++)
                res.Add(selector(source[i]));
            return res;
        }

        public static bool Any<T>(this List<T> source) => source != null && source.Count > 0;

        public static bool Any<T>(this List<T> source, Func<T, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (predicate == null) throw new ArgumentNullException("predicate");
            for (int i = 0; i < source.Count; i++)
                if (predicate(source[i])) return true;
            return false;
        }

        public static bool All<T>(this List<T> source, Func<T, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (predicate == null) throw new ArgumentNullException("predicate");
            for (int i = 0; i < source.Count; i++)
                if (!predicate(source[i])) return false;
            return true;
        }

        public static int Count<T>(this List<T> source, Func<T, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (predicate == null) throw new ArgumentNullException("predicate");
            int n = 0;
            for (int i = 0; i < source.Count; i++)
                if (predicate(source[i])) n++;
            return n;
        }

        public static T First<T>(this List<T> source)
        {
            if (source == null || source.Count == 0) throw new InvalidOperationException("Sequence contains no elements.");
            return source[0];
        }

        public static T First<T>(this List<T> source, Func<T, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException("source");
            for (int i = 0; i < source.Count; i++)
                if (predicate(source[i])) return source[i];
            throw new InvalidOperationException("Sequence contains no matching element.");
        }

        public static T FirstOrDefault<T>(this List<T> source)
            => (source != null && source.Count > 0) ? source[0] : default(T);

        public static T FirstOrDefault<T>(this List<T> source, Func<T, bool> predicate)
        {
            if (source == null) return default(T);
            for (int i = 0; i < source.Count; i++)
                if (predicate(source[i])) return source[i];
            return default(T);
        }

        public static T Last<T>(this List<T> source)
        {
            if (source == null || source.Count == 0) throw new InvalidOperationException("Sequence contains no elements.");
            return source[source.Count - 1];
        }

        public static T LastOrDefault<T>(this List<T> source)
            => (source != null && source.Count > 0) ? source[source.Count - 1] : default(T);

        public static List<T> Take<T>(this List<T> source, int count)
        {
            if (source == null) throw new ArgumentNullException("source");
            int n = count < 0 ? 0 : (count > source.Count ? source.Count : count);
            var res = new List<T>(n);
            for (int i = 0; i < n; i++) res.Add(source[i]);
            return res;
        }

        public static List<T> Skip<T>(this List<T> source, int count)
        {
            if (source == null) throw new ArgumentNullException("source");
            int start = count < 0 ? 0 : count;
            var res = new List<T>();
            for (int i = start; i < source.Count; i++) res.Add(source[i]);
            return res;
        }

        public static List<T> Distinct<T>(this List<T> source)
        {
            if (source == null) throw new ArgumentNullException("source");
            var seen = new HashSet<T>();
            var res = new List<T>();
            for (int i = 0; i < source.Count; i++)
                if (seen.Add(source[i])) res.Add(source[i]);
            return res;
        }

        public static List<T> OrderBy<T, TKey>(this List<T> source, Func<T, TKey> keySelector)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            T[] arr = source.ToArray();
            TKey[] keys = new TKey[arr.Length];
            for (int i = 0; i < arr.Length; i++) keys[i] = keySelector(arr[i]);
            // 稳定插入排序，保证相等键的原始顺序
            for (int i = 1; i < arr.Length; i++)
            {
                T val = arr[i];
                TKey k = keys[i];
                int j = i - 1;
                while (j >= 0 && CompilerIntrinsics.GenericCompare(keys[j], k) > 0)
                {
                    arr[j + 1] = arr[j];
                    keys[j + 1] = keys[j];
                    j--;
                }
                arr[j + 1] = val;
                keys[j + 1] = k;
            }
            var res = new List<T>(arr.Length);
            res.AddRange(arr);
            return res;
        }

        public static List<T> OrderByDescending<T, TKey>(this List<T> source, Func<T, TKey> keySelector)
        {
            var asc = OrderBy(source, keySelector);
            asc.Reverse();
            return asc;
        }

        public static List<T> Concat<T>(this List<T> first, List<T> second)
        {
            if (first == null) throw new ArgumentNullException("first");
            if (second == null) throw new ArgumentNullException("second");
            var res = new List<T>(first.Count + second.Count);
            res.AddRange(first);
            res.AddRange(second);
            return res;
        }

        public static List<T> Concat<T>(this IEnumerable<T> first, IEnumerable<T> second)
        {
            if (first == null) throw new ArgumentNullException("first");
            if (second == null) throw new ArgumentNullException("second");
            var res = new List<T>();
            using (var e1 = first.GetEnumerator())
                while (e1.MoveNext()) res.Add(e1.Current);
            using (var e2 = second.GetEnumerator())
                while (e2.MoveNext()) res.Add(e2.Current);
            return res;
        }

        public static bool Contains<T>(this IEnumerable<T> source, T value)
            => Contains(source, value, null);

        public static bool Contains<T>(this IEnumerable<T> source, T value, IEqualityComparer<T> comparer)
        {
            if (source == null) throw new ArgumentNullException("source");
            using var e = source.GetEnumerator();
            while (e.MoveNext())
                if (comparer != null ? comparer.Equals(e.Current, value) : CompilerIntrinsics.GenericEquals(e.Current, value))
                    return true;
            return false;
        }

        public static int Sum<T>(this IEnumerable<T> source, Func<T, int> selector)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (selector == null) throw new ArgumentNullException("selector");
            int sum = 0;
            using var e = source.GetEnumerator();
            while (e.MoveNext()) sum += selector(e.Current);
            return sum;
        }

        public static double Sum<T>(this IEnumerable<T> source, Func<T, double> selector)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (selector == null) throw new ArgumentNullException("selector");
            double sum = 0;
            using var e = source.GetEnumerator();
            while (e.MoveNext()) sum += selector(e.Current);
            return sum;
        }

        public static List<T> OrderBy<T, TKey>(this IEnumerable<T> source, Func<T, TKey> keySelector)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            var res = new List<T>(source);
            return res.OrderBy(keySelector);
        }

        public static List<TResult> OfType<TResult>(this Collections.IEnumerable source) where TResult : class
        {
            if (source == null) throw new ArgumentNullException("source");
            var res = new List<TResult>();
            var e = source.GetEnumerator();
            while (e.MoveNext())
                if (e.Current is TResult r) res.Add(r);
            return res;
        }

        public static List<T> Where<T>(this IEnumerable<T> source, Func<T, int, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (predicate == null) throw new ArgumentNullException("predicate");
            var res = new List<T>();
            int idx = 0;
            using var e = source.GetEnumerator();
            while (e.MoveNext())
            {
                if (predicate(e.Current, idx)) res.Add(e.Current);
                idx++;
            }
            return res;
        }

        public static TAccumulate Aggregate<TSource, TAccumulate>(this List<TSource> source, TAccumulate seed, Func<TAccumulate, TSource, TAccumulate> func)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (func == null) throw new ArgumentNullException("func");
            TAccumulate acc = seed;
            for (int i = 0; i < source.Count; i++) acc = func(acc, source[i]);
            return acc;
        }

        public static int Sum(this List<int> source)
        {
            if (source == null) throw new ArgumentNullException("source");
            int s = 0;
            for (int i = 0; i < source.Count; i++) s += source[i];
            return s;
        }

        public static long Sum(this List<long> source)
        {
            if (source == null) throw new ArgumentNullException("source");
            long s = 0;
            for (int i = 0; i < source.Count; i++) s += source[i];
            return s;
        }

        public static double Sum(this List<double> source)
        {
            if (source == null) throw new ArgumentNullException("source");
            double s = 0.0;
            for (int i = 0; i < source.Count; i++) s += source[i];
            return s;
        }

        public static double Average(this List<int> source)
        {
            if (source == null || source.Count == 0) throw new InvalidOperationException("Sequence contains no elements.");
            return (double)source.Sum() / (double)source.Count;
        }

        public static T Min<T>(this List<T> source)
        {
            if (source == null || source.Count == 0) throw new InvalidOperationException("Sequence contains no elements.");
            T best = source[0];
            for (int i = 1; i < source.Count; i++)
                if (CompilerIntrinsics.GenericCompare(source[i], best) < 0) best = source[i];
            return best;
        }

        public static T Max<T>(this List<T> source)
        {
            if (source == null || source.Count == 0) throw new InvalidOperationException("Sequence contains no elements.");
            T best = source[0];
            for (int i = 1; i < source.Count; i++)
                if (CompilerIntrinsics.GenericCompare(source[i], best) > 0) best = source[i];
            return best;
        }

        public static List<T> ToList<T>(this T[] source)
        {
            if (source == null) throw new ArgumentNullException("source");
            var res = new List<T>(source.Length);
            res.AddRange(source);
            return res;
        }

        /* === T[] 数组扩展算子 === */
        public static List<T> Where<T>(this T[] source, Func<T, bool> predicate) => source.ToList().Where(predicate);
        public static List<TResult> Select<TSource, TResult>(this TSource[] source, Func<TSource, TResult> selector) => source.ToList().Select(selector);
        public static bool Any<T>(this T[] source) => source != null && source.Length > 0;
        public static bool Any<T>(this T[] source, Func<T, bool> predicate) => source.ToList().Any(predicate);
        public static bool All<T>(this T[] source, Func<T, bool> predicate) => source.ToList().All(predicate);
        public static int Count<T>(this T[] source, Func<T, bool> predicate) => source.ToList().Count(predicate);
        public static T First<T>(this T[] source) => (source != null && source.Length > 0) ? source[0] : throw new InvalidOperationException("Sequence contains no elements.");
        public static T Last<T>(this T[] source) => (source != null && source.Length > 0) ? source[source.Length - 1] : throw new InvalidOperationException("Sequence contains no elements.");
        public static List<T> Distinct<T>(this T[] source) => source.ToList().Distinct();
        public static List<T> OrderBy<T, TKey>(this T[] source, Func<T, TKey> keySelector) => source.ToList().OrderBy(keySelector);
        public static int Sum(this int[] source) { int s = 0; for (int i = 0; i < source.Length; i++) s += source[i]; return s; }
        public static long Sum(this long[] source) { long s = 0; for (int i = 0; i < source.Length; i++) s += source[i]; return s; }
        public static double Sum(this double[] source) { double s = 0; for (int i = 0; i < source.Length; i++) s += source[i]; return s; }
        public static T Min<T>(this T[] source) => source.ToList().Min();
        public static T Max<T>(this T[] source) => source.ToList().Max();

        public static TResult Max<TSource, TResult>(this IEnumerable<TSource> source, Func<TSource, TResult> selector)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (selector == null) throw new ArgumentNullException("selector");
            bool hasVal = false;
            TResult best = default;
            using (var e = source.GetEnumerator())
            {
                while (e.MoveNext())
                {
                    TResult v = selector(e.Current);
                    if (!hasVal || CompilerIntrinsics.GenericCompare(v, best) > 0)
                    {
                        best = v;
                        hasVal = true;
                    }
                }
            }
            if (!hasVal) throw new InvalidOperationException("Sequence contains no elements.");
            return best;
        }

        public static TResult Min<TSource, TResult>(this IEnumerable<TSource> source, Func<TSource, TResult> selector)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (selector == null) throw new ArgumentNullException("selector");
            bool hasVal = false;
            TResult best = default;
            using (var e = source.GetEnumerator())
            {
                while (e.MoveNext())
                {
                    TResult v = selector(e.Current);
                    if (!hasVal || CompilerIntrinsics.GenericCompare(v, best) < 0)
                    {
                        best = v;
                        hasVal = true;
                    }
                }
            }
            if (!hasVal) throw new InvalidOperationException("Sequence contains no elements.");
            return best;
        }

        /* === 扩展 LINQ 算子（SelectMany/Single/ElementAt/Set/Chunk/Zip/ToDictionary/ToHashSet 等） === */
        public static List<TResult> SelectMany<TSource, TResult>(this List<TSource> source, Func<TSource, List<TResult>> selector)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (selector == null) throw new ArgumentNullException("selector");
            var res = new List<TResult>();
            for (int i = 0; i < source.Count; i++)
            {
                var sub = selector(source[i]);
                if (sub != null) res.AddRange(sub);
            }
            return res;
        }

        public static T Single<T>(this List<T> source)
        {
            if (source == null || source.Count == 0) throw new InvalidOperationException("Sequence contains no elements.");
            if (source.Count > 1) throw new InvalidOperationException("Sequence contains more than one element.");
            return source[0];
        }

        public static T Single<T>(this List<T> source, Func<T, bool> predicate)
        {
            var filtered = source.Where(predicate);
            return filtered.Single();
        }

        public static T SingleOrDefault<T>(this List<T> source)
        {
            if (source == null || source.Count == 0) return default(T);
            if (source.Count > 1) throw new InvalidOperationException("Sequence contains more than one element.");
            return source[0];
        }

        public static T SingleOrDefault<T>(this List<T> source, Func<T, bool> predicate)
            => source.Where(predicate).SingleOrDefault();

        public static T Last<T>(this List<T> source, Func<T, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException("source");
            for (int i = source.Count - 1; i >= 0; i--)
                if (predicate(source[i])) return source[i];
            throw new InvalidOperationException("Sequence contains no matching element.");
        }

        public static T LastOrDefault<T>(this List<T> source, Func<T, bool> predicate)
        {
            if (source == null) return default(T);
            for (int i = source.Count - 1; i >= 0; i--)
                if (predicate(source[i])) return source[i];
            return default(T);
        }

        public static T ElementAt<T>(this List<T> source, int index)
        {
            if (source == null) throw new ArgumentNullException("source");
            return source[index];
        }

        public static T ElementAtOrDefault<T>(this List<T> source, int index)
            => (source != null && index >= 0 && index < source.Count) ? source[index] : default(T);

        public static List<T> TakeWhile<T>(this List<T> source, Func<T, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException("source");
            var res = new List<T>();
            for (int i = 0; i < source.Count; i++)
            {
                if (!predicate(source[i])) break;
                res.Add(source[i]);
            }
            return res;
        }

        public static List<T> SkipWhile<T>(this List<T> source, Func<T, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException("source");
            var res = new List<T>();
            bool yielding = false;
            for (int i = 0; i < source.Count; i++)
            {
                if (!yielding && !predicate(source[i])) yielding = true;
                if (yielding) res.Add(source[i]);
            }
            return res;
        }

        public static List<T> TakeLast<T>(this List<T> source, int count)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (count <= 0) return new List<T>(0);
            int start = source.Count - count;
            if (start < 0) start = 0;
            return source.Skip(start);
        }

        public static List<T> SkipLast<T>(this List<T> source, int count)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (count <= 0) return source.Take(source.Count);
            int take = source.Count - count;
            return take <= 0 ? new List<T>(0) : source.Take(take);
        }

        public static List<T[]> Chunk<T>(this List<T> source, int size)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (size < 1) throw new ArgumentOutOfRangeException("size");
            var res = new List<T[]>();
            for (int i = 0; i < source.Count; i += size)
            {
                int len = source.Count - i;
                if (len > size) len = size;
                T[] chunk = new T[len];
                for (int j = 0; j < len; j++) chunk[j] = source[i + j];
                res.Add(chunk);
            }
            return res;
        }

        public static List<T> Append<T>(this List<T> source, T element)
        {
            if (source == null) throw new ArgumentNullException("source");
            var res = new List<T>(source.Count + 1);
            res.AddRange(source);
            res.Add(element);
            return res;
        }

        public static List<T> Prepend<T>(this List<T> source, T element)
        {
            if (source == null) throw new ArgumentNullException("source");
            var res = new List<T>(source.Count + 1);
            res.Add(element);
            res.AddRange(source);
            return res;
        }

        public static List<T> Union<T>(this List<T> first, List<T> second)
        {
            if (first == null) throw new ArgumentNullException("first");
            if (second == null) throw new ArgumentNullException("second");
            var seen = new HashSet<T>();
            var res = new List<T>();
            for (int i = 0; i < first.Count; i++) if (seen.Add(first[i])) res.Add(first[i]);
            for (int i = 0; i < second.Count; i++) if (seen.Add(second[i])) res.Add(second[i]);
            return res;
        }

        public static List<T> Intersect<T>(this List<T> first, List<T> second)
        {
            if (first == null) throw new ArgumentNullException("first");
            if (second == null) throw new ArgumentNullException("second");
            var set = new HashSet<T>(second);
            var res = new List<T>();
            for (int i = 0; i < first.Count; i++) if (set.Remove(first[i])) res.Add(first[i]);
            return res;
        }

        public static List<T> Except<T>(this List<T> first, List<T> second)
        {
            if (first == null) throw new ArgumentNullException("first");
            if (second == null) throw new ArgumentNullException("second");
            var set = new HashSet<T>(second);
            var res = new List<T>();
            for (int i = 0; i < first.Count; i++) if (set.Add(first[i])) res.Add(first[i]);
            return res;
        }

        public static List<TResult> Zip<TFirst, TSecond, TResult>(this List<TFirst> first, List<TSecond> second, Func<TFirst, TSecond, TResult> resultSelector)
        {
            if (first == null) throw new ArgumentNullException("first");
            if (second == null) throw new ArgumentNullException("second");
            if (resultSelector == null) throw new ArgumentNullException("resultSelector");
            int n = first.Count < second.Count ? first.Count : second.Count;
            var res = new List<TResult>(n);
            for (int i = 0; i < n; i++) res.Add(resultSelector(first[i], second[i]));
            return res;
        }

        public static bool SequenceEqual<T>(this List<T> first, List<T> second)
        {
            if (first == null) throw new ArgumentNullException("first");
            if (second == null) throw new ArgumentNullException("second");
            if (first.Count != second.Count) return false;
            for (int i = 0; i < first.Count; i++)
                if (!CompilerIntrinsics.GenericEquals(first[i], second[i])) return false;
            return true;
        }

        public static Dictionary<TKey, TSource> ToDictionary<TSource, TKey>(this List<TSource> source, Func<TSource, TKey> keySelector)
        {
            if (source == null) throw new ArgumentNullException("source");
            var dict = new Dictionary<TKey, TSource>(source.Count);
            for (int i = 0; i < source.Count; i++) dict.Add(keySelector(source[i]), source[i]);
            return dict;
        }

        public static Dictionary<TKey, TElement> ToDictionary<TSource, TKey, TElement>(this List<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, TElement> elementSelector)
        {
            if (source == null) throw new ArgumentNullException("source");
            var dict = new Dictionary<TKey, TElement>(source.Count);
            for (int i = 0; i < source.Count; i++) dict.Add(keySelector(source[i]), elementSelector(source[i]));
            return dict;
        }

        public static HashSet<T> ToHashSet<T>(this List<T> source)
            => source == null ? throw new ArgumentNullException("source") : new HashSet<T>(source);

        public static List<T> DefaultIfEmpty<T>(this List<T> source, T defaultValue = default(T))
        {
            if (source == null) throw new ArgumentNullException("source");
            if (source.Count > 0) return source;
            var res = new List<T>(1);
            res.Add(defaultValue);
            return res;
        }

        public static long LongCount<T>(this List<T> source) => source == null ? throw new ArgumentNullException("source") : (long)source.Count;
        public static long LongCount<T>(this List<T> source, Func<T, bool> predicate) => (long)source.Count(predicate);
        public static int Sum<T>(this List<T> source, Func<T, int> selector) { int s = 0; for (int i = 0; i < source.Count; i++) s += selector(source[i]); return s; }
        public static long Sum<T>(this List<T> source, Func<T, long> selector) { long s = 0; for (int i = 0; i < source.Count; i++) s += selector(source[i]); return s; }
        public static double Sum<T>(this List<T> source, Func<T, double> selector) { double s = 0; for (int i = 0; i < source.Count; i++) s += selector(source[i]); return s; }
        public static double Average(this List<double> source) => (source == null || source.Count == 0) ? throw new InvalidOperationException("Sequence contains no elements.") : source.Sum() / source.Count;
        public static double Average(this List<long> source) => (source == null || source.Count == 0) ? throw new InvalidOperationException("Sequence contains no elements.") : (double)source.Sum() / source.Count;

        /* === .NET 11 分组、查找、连接、集合 By、极值 By、排序与聚合算子 === */

        public static List<Grouping<TKey, TSource>> GroupBy<TSource, TKey>(
            this List<TSource> source,
            Func<TSource, TKey> keySelector,
            IEqualityComparer<TKey> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            var groups = new List<Grouping<TKey, TSource>>();
            var keyToIdx = new Dictionary<TKey, int>(comparer);
            for (int i = 0; i < source.Count; i++)
            {
                TSource item = source[i];
                TKey key = keySelector(item);
                if (keyToIdx.TryGetValue(key, out int idx))
                {
                    groups[idx].Add(item);
                }
                else
                {
                    var group = new Grouping<TKey, TSource>(key);
                    group.Add(item);
                    keyToIdx.Add(key, groups.Count);
                    groups.Add(group);
                }
            }
            return groups;
        }

        public static List<Grouping<TKey, TElement>> GroupBy<TSource, TKey, TElement>(
            this List<TSource> source,
            Func<TSource, TKey> keySelector,
            Func<TSource, TElement> elementSelector,
            IEqualityComparer<TKey> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            if (elementSelector == null) throw new ArgumentNullException("elementSelector");
            var groups = new List<Grouping<TKey, TElement>>();
            var keyToIdx = new Dictionary<TKey, int>(comparer);
            for (int i = 0; i < source.Count; i++)
            {
                TSource item = source[i];
                TKey key = keySelector(item);
                TElement element = elementSelector(item);
                if (keyToIdx.TryGetValue(key, out int idx))
                {
                    groups[idx].Add(element);
                }
                else
                {
                    var group = new Grouping<TKey, TElement>(key);
                    group.Add(element);
                    keyToIdx.Add(key, groups.Count);
                    groups.Add(group);
                }
            }
            return groups;
        }

        public static List<TResult> GroupBy<TSource, TKey, TResult>(
            this List<TSource> source,
            Func<TSource, TKey> keySelector,
            Func<TKey, List<TSource>, TResult> resultSelector,
            IEqualityComparer<TKey> comparer = null)
        {
            if (resultSelector == null) throw new ArgumentNullException("resultSelector");
            var groups = GroupBy(source, keySelector, comparer);
            var res = new List<TResult>(groups.Count);
            for (int i = 0; i < groups.Count; i++)
            {
                var g = groups[i];
                res.Add(resultSelector(g.Key, g.Elements));
            }
            return res;
        }

        public static List<TResult> GroupBy<TSource, TKey, TElement, TResult>(
            this List<TSource> source,
            Func<TSource, TKey> keySelector,
            Func<TSource, TElement> elementSelector,
            Func<TKey, List<TElement>, TResult> resultSelector,
            IEqualityComparer<TKey> comparer = null)
        {
            if (resultSelector == null) throw new ArgumentNullException("resultSelector");
            var groups = GroupBy(source, keySelector, elementSelector, comparer);
            var res = new List<TResult>(groups.Count);
            for (int i = 0; i < groups.Count; i++)
            {
                var g = groups[i];
                res.Add(resultSelector(g.Key, g.Elements));
            }
            return res;
        }

        public static List<Grouping<TKey, TSource>> GroupBy<TSource, TKey>(
            this TSource[] source,
            Func<TSource, TKey> keySelector,
            IEqualityComparer<TKey> comparer = null)
            => source == null ? throw new ArgumentNullException("source") : source.ToList().GroupBy(keySelector, comparer);

        public static List<Grouping<TKey, TElement>> GroupBy<TSource, TKey, TElement>(
            this TSource[] source,
            Func<TSource, TKey> keySelector,
            Func<TSource, TElement> elementSelector,
            IEqualityComparer<TKey> comparer = null)
            => source == null ? throw new ArgumentNullException("source") : source.ToList().GroupBy(keySelector, elementSelector, comparer);

        public static Lookup<TKey, TSource> ToLookup<TSource, TKey>(
            this List<TSource> source,
            Func<TSource, TKey> keySelector,
            IEqualityComparer<TKey> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            var lookup = new Lookup<TKey, TSource>(comparer);
            for (int i = 0; i < source.Count; i++)
            {
                TSource item = source[i];
                lookup.Add(keySelector(item), item);
            }
            return lookup;
        }

        public static Lookup<TKey, TElement> ToLookup<TSource, TKey, TElement>(
            this List<TSource> source,
            Func<TSource, TKey> keySelector,
            Func<TSource, TElement> elementSelector,
            IEqualityComparer<TKey> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            if (elementSelector == null) throw new ArgumentNullException("elementSelector");
            var lookup = new Lookup<TKey, TElement>(comparer);
            for (int i = 0; i < source.Count; i++)
            {
                TSource item = source[i];
                lookup.Add(keySelector(item), elementSelector(item));
            }
            return lookup;
        }

        public static Lookup<TKey, TSource> ToLookup<TSource, TKey>(
            this TSource[] source,
            Func<TSource, TKey> keySelector,
            IEqualityComparer<TKey> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            var lookup = new Lookup<TKey, TSource>(comparer);
            for (int i = 0; i < source.Length; i++)
            {
                TSource item = source[i];
                lookup.Add(keySelector(item), item);
            }
            return lookup;
        }

        public static Lookup<TKey, TElement> ToLookup<TSource, TKey, TElement>(
            this TSource[] source,
            Func<TSource, TKey> keySelector,
            Func<TSource, TElement> elementSelector,
            IEqualityComparer<TKey> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            if (elementSelector == null) throw new ArgumentNullException("elementSelector");
            var lookup = new Lookup<TKey, TElement>(comparer);
            for (int i = 0; i < source.Length; i++)
            {
                TSource item = source[i];
                lookup.Add(keySelector(item), elementSelector(item));
            }
            return lookup;
        }

        public static List<TResult> Join<TOuter, TInner, TKey, TResult>(
            this List<TOuter> outer,
            List<TInner> inner,
            Func<TOuter, TKey> outerKeySelector,
            Func<TInner, TKey> innerKeySelector,
            Func<TOuter, TInner, TResult> resultSelector,
            IEqualityComparer<TKey> comparer = null)
        {
            if (outer == null) throw new ArgumentNullException("outer");
            if (inner == null) throw new ArgumentNullException("inner");
            if (outerKeySelector == null) throw new ArgumentNullException("outerKeySelector");
            if (innerKeySelector == null) throw new ArgumentNullException("innerKeySelector");
            if (resultSelector == null) throw new ArgumentNullException("resultSelector");

            var innerLookup = new Dictionary<TKey, List<TInner>>(inner.Count, comparer);
            for (int i = 0; i < inner.Count; i++)
            {
                TInner innerItem = inner[i];
                TKey key = innerKeySelector(innerItem);
                if (!innerLookup.TryGetValue(key, out List<TInner> bucket))
                {
                    bucket = new List<TInner>();
                    innerLookup.Add(key, bucket);
                }
                bucket.Add(innerItem);
            }

            var res = new List<TResult>();
            for (int i = 0; i < outer.Count; i++)
            {
                TOuter outerItem = outer[i];
                TKey key = outerKeySelector(outerItem);
                if (innerLookup.TryGetValue(key, out List<TInner> matches))
                {
                    for (int j = 0; j < matches.Count; j++)
                        res.Add(resultSelector(outerItem, matches[j]));
                }
            }
            return res;
        }

        public static List<TResult> Join<TOuter, TInner, TKey, TResult>(
            this TOuter[] outer,
            TInner[] inner,
            Func<TOuter, TKey> outerKeySelector,
            Func<TInner, TKey> innerKeySelector,
            Func<TOuter, TInner, TResult> resultSelector,
            IEqualityComparer<TKey> comparer = null)
        {
            if (outer == null) throw new ArgumentNullException("outer");
            if (inner == null) throw new ArgumentNullException("inner");
            return outer.ToList().Join(inner.ToList(), outerKeySelector, innerKeySelector, resultSelector, comparer);
        }

        public static List<TResult> GroupJoin<TOuter, TInner, TKey, TResult>(
            this List<TOuter> outer,
            List<TInner> inner,
            Func<TOuter, TKey> outerKeySelector,
            Func<TInner, TKey> innerKeySelector,
            Func<TOuter, List<TInner>, TResult> resultSelector,
            IEqualityComparer<TKey> comparer = null)
        {
            if (outer == null) throw new ArgumentNullException("outer");
            if (inner == null) throw new ArgumentNullException("inner");
            if (outerKeySelector == null) throw new ArgumentNullException("outerKeySelector");
            if (innerKeySelector == null) throw new ArgumentNullException("innerKeySelector");
            if (resultSelector == null) throw new ArgumentNullException("resultSelector");

            var innerLookup = new Dictionary<TKey, List<TInner>>(inner.Count, comparer);
            for (int i = 0; i < inner.Count; i++)
            {
                TInner innerItem = inner[i];
                TKey key = innerKeySelector(innerItem);
                if (!innerLookup.TryGetValue(key, out List<TInner> bucket))
                {
                    bucket = new List<TInner>();
                    innerLookup.Add(key, bucket);
                }
                bucket.Add(innerItem);
            }

            var res = new List<TResult>(outer.Count);
            for (int i = 0; i < outer.Count; i++)
            {
                TOuter outerItem = outer[i];
                TKey key = outerKeySelector(outerItem);
                if (innerLookup.TryGetValue(key, out List<TInner> matches))
                    res.Add(resultSelector(outerItem, matches));
                else
                    res.Add(resultSelector(outerItem, new List<TInner>(0)));
            }
            return res;
        }

        public static List<TResult> GroupJoin<TOuter, TInner, TKey, TResult>(
            this TOuter[] outer,
            TInner[] inner,
            Func<TOuter, TKey> outerKeySelector,
            Func<TInner, TKey> innerKeySelector,
            Func<TOuter, List<TInner>, TResult> resultSelector,
            IEqualityComparer<TKey> comparer = null)
        {
            if (outer == null) throw new ArgumentNullException("outer");
            if (inner == null) throw new ArgumentNullException("inner");
            return outer.ToList().GroupJoin(inner.ToList(), outerKeySelector, innerKeySelector, resultSelector, comparer);
        }

        public static List<TSource> DistinctBy<TSource, TKey>(
            this List<TSource> source,
            Func<TSource, TKey> keySelector,
            IEqualityComparer<TKey> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            var seen = new HashSet<TKey>(comparer);
            var res = new List<TSource>();
            for (int i = 0; i < source.Count; i++)
            {
                TSource item = source[i];
                if (seen.Add(keySelector(item))) res.Add(item);
            }
            return res;
        }

        public static List<TSource> DistinctBy<TSource, TKey>(
            this TSource[] source,
            Func<TSource, TKey> keySelector,
            IEqualityComparer<TKey> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            var seen = new HashSet<TKey>(comparer);
            var res = new List<TSource>();
            for (int i = 0; i < source.Length; i++)
            {
                TSource item = source[i];
                if (seen.Add(keySelector(item))) res.Add(item);
            }
            return res;
        }

        public static List<TSource> UnionBy<TSource, TKey>(
            this List<TSource> first,
            List<TSource> second,
            Func<TSource, TKey> keySelector,
            IEqualityComparer<TKey> comparer = null)
        {
            if (first == null) throw new ArgumentNullException("first");
            if (second == null) throw new ArgumentNullException("second");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            var seen = new HashSet<TKey>(comparer);
            var res = new List<TSource>();
            for (int i = 0; i < first.Count; i++)
            {
                TSource item = first[i];
                if (seen.Add(keySelector(item))) res.Add(item);
            }
            for (int i = 0; i < second.Count; i++)
            {
                TSource item = second[i];
                if (seen.Add(keySelector(item))) res.Add(item);
            }
            return res;
        }

        public static List<TSource> UnionBy<TSource, TKey>(
            this TSource[] first,
            TSource[] second,
            Func<TSource, TKey> keySelector,
            IEqualityComparer<TKey> comparer = null)
        {
            if (first == null) throw new ArgumentNullException("first");
            if (second == null) throw new ArgumentNullException("second");
            return first.ToList().UnionBy(second.ToList(), keySelector, comparer);
        }

        public static List<TSource> IntersectBy<TSource, TKey>(
            this List<TSource> first,
            List<TKey> second,
            Func<TSource, TKey> keySelector,
            IEqualityComparer<TKey> comparer = null)
        {
            if (first == null) throw new ArgumentNullException("first");
            if (second == null) throw new ArgumentNullException("second");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            var set = new HashSet<TKey>(second, comparer);
            var res = new List<TSource>();
            for (int i = 0; i < first.Count; i++)
            {
                TSource item = first[i];
                if (set.Remove(keySelector(item))) res.Add(item);
            }
            return res;
        }

        public static List<TSource> IntersectBy<TSource, TKey>(
            this TSource[] first,
            TKey[] second,
            Func<TSource, TKey> keySelector,
            IEqualityComparer<TKey> comparer = null)
        {
            if (first == null) throw new ArgumentNullException("first");
            if (second == null) throw new ArgumentNullException("second");
            return first.ToList().IntersectBy(second.ToList(), keySelector, comparer);
        }

        public static List<TSource> ExceptBy<TSource, TKey>(
            this List<TSource> first,
            List<TKey> second,
            Func<TSource, TKey> keySelector,
            IEqualityComparer<TKey> comparer = null)
        {
            if (first == null) throw new ArgumentNullException("first");
            if (second == null) throw new ArgumentNullException("second");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            var set = new HashSet<TKey>(second, comparer);
            var res = new List<TSource>();
            for (int i = 0; i < first.Count; i++)
            {
                TSource item = first[i];
                if (set.Add(keySelector(item))) res.Add(item);
            }
            return res;
        }

        public static List<TSource> ExceptBy<TSource, TKey>(
            this TSource[] first,
            TKey[] second,
            Func<TSource, TKey> keySelector,
            IEqualityComparer<TKey> comparer = null)
        {
            if (first == null) throw new ArgumentNullException("first");
            if (second == null) throw new ArgumentNullException("second");
            return first.ToList().ExceptBy(second.ToList(), keySelector, comparer);
        }

        public static TSource MinBy<TSource, TKey>(
            this List<TSource> source,
            Func<TSource, TKey> keySelector,
            IComparer<TKey> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            if (source.Count == 0) throw new InvalidOperationException("Sequence contains no elements.");

            TSource best = source[0];
            TKey bestKey = keySelector(best);
            for (int i = 1; i < source.Count; i++)
            {
                TSource item = source[i];
                TKey key = keySelector(item);
                int cmp = comparer != null ? comparer.Compare(key, bestKey) : CompilerIntrinsics.GenericCompare(key, bestKey);
                if (cmp < 0)
                {
                    best = item;
                    bestKey = key;
                }
            }
            return best;
        }

        public static TSource MinBy<TSource, TKey>(
            this TSource[] source,
            Func<TSource, TKey> keySelector,
            IComparer<TKey> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            if (source.Length == 0) throw new InvalidOperationException("Sequence contains no elements.");

            TSource best = source[0];
            TKey bestKey = keySelector(best);
            for (int i = 1; i < source.Length; i++)
            {
                TSource item = source[i];
                TKey key = keySelector(item);
                int cmp = comparer != null ? comparer.Compare(key, bestKey) : CompilerIntrinsics.GenericCompare(key, bestKey);
                if (cmp < 0)
                {
                    best = item;
                    bestKey = key;
                }
            }
            return best;
        }

        public static TSource MaxBy<TSource, TKey>(
            this List<TSource> source,
            Func<TSource, TKey> keySelector,
            IComparer<TKey> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            if (source.Count == 0) throw new InvalidOperationException("Sequence contains no elements.");

            TSource best = source[0];
            TKey bestKey = keySelector(best);
            for (int i = 1; i < source.Count; i++)
            {
                TSource item = source[i];
                TKey key = keySelector(item);
                int cmp = comparer != null ? comparer.Compare(key, bestKey) : CompilerIntrinsics.GenericCompare(key, bestKey);
                if (cmp > 0)
                {
                    best = item;
                    bestKey = key;
                }
            }
            return best;
        }

        public static TSource MaxBy<TSource, TKey>(
            this TSource[] source,
            Func<TSource, TKey> keySelector,
            IComparer<TKey> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            if (source.Length == 0) throw new InvalidOperationException("Sequence contains no elements.");

            TSource best = source[0];
            TKey bestKey = keySelector(best);
            for (int i = 1; i < source.Length; i++)
            {
                TSource item = source[i];
                TKey key = keySelector(item);
                int cmp = comparer != null ? comparer.Compare(key, bestKey) : CompilerIntrinsics.GenericCompare(key, bestKey);
                if (cmp > 0)
                {
                    best = item;
                    bestKey = key;
                }
            }
            return best;
        }

        private static T[] StableMergeSort<T>(T[] arr, IComparer<T> comparer, bool descending)
        {
            int n = arr.Length;
            if (n <= 1) return arr;
            T[] src = arr;
            T[] dst = new T[n];

            for (int width = 1; width < n; width <<= 1)
            {
                for (int left = 0; left < n; left += (width << 1))
                {
                    int mid = left + width;
                    if (mid > n) mid = n;
                    int right = left + (width << 1);
                    if (right > n) right = n;

                    int i = left;
                    int j = mid;
                    int k = left;
                    while (i < mid && j < right)
                    {
                        int cmp = comparer != null ? comparer.Compare(src[i], src[j]) : CompilerIntrinsics.GenericCompare(src[i], src[j]);
                        bool takeLeft = descending ? (cmp >= 0) : (cmp <= 0);
                        if (takeLeft)
                            dst[k++] = src[i++];
                        else
                            dst[k++] = src[j++];
                    }
                    while (i < mid) dst[k++] = src[i++];
                    while (j < right) dst[k++] = src[j++];
                }
                T[] tmp = src;
                src = dst;
                dst = tmp;
            }
            return src;
        }

        public static List<T> Order<T>(this List<T> source, IComparer<T> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            T[] sorted = StableMergeSort(source.ToArray(), comparer, descending: false);
            var res = new List<T>(sorted.Length);
            res.AddRange(sorted);
            return res;
        }

        public static List<T> Order<T>(this T[] source, IComparer<T> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            T[] copy = new T[source.Length];
            for (int i = 0; i < source.Length; i++) copy[i] = source[i];
            T[] sorted = StableMergeSort(copy, comparer, descending: false);
            var res = new List<T>(sorted.Length);
            res.AddRange(sorted);
            return res;
        }

        public static List<T> OrderDescending<T>(this List<T> source, IComparer<T> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            T[] sorted = StableMergeSort(source.ToArray(), comparer, descending: true);
            var res = new List<T>(sorted.Length);
            res.AddRange(sorted);
            return res;
        }

        public static List<T> OrderDescending<T>(this T[] source, IComparer<T> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            T[] copy = new T[source.Length];
            for (int i = 0; i < source.Length; i++) copy[i] = source[i];
            T[] sorted = StableMergeSort(copy, comparer, descending: true);
            var res = new List<T>(sorted.Length);
            res.AddRange(sorted);
            return res;
        }

        public static List<KeyValuePair<TKey, int>> CountBy<TSource, TKey>(
            this List<TSource> source,
            Func<TSource, TKey> keySelector,
            IEqualityComparer<TKey> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            var keys = new List<TKey>();
            var counts = new List<int>();
            var keyToIdx = new Dictionary<TKey, int>(comparer);
            for (int i = 0; i < source.Count; i++)
            {
                TKey key = keySelector(source[i]);
                if (keyToIdx.TryGetValue(key, out int idx))
                {
                    counts[idx] = counts[idx] + 1;
                }
                else
                {
                    keyToIdx.Add(key, keys.Count);
                    keys.Add(key);
                    counts.Add(1);
                }
            }
            var res = new List<KeyValuePair<TKey, int>>(keys.Count);
            for (int i = 0; i < keys.Count; i++)
                res.Add(new KeyValuePair<TKey, int>(keys[i], counts[i]));
            return res;
        }

        public static List<KeyValuePair<TKey, int>> CountBy<TSource, TKey>(
            this TSource[] source,
            Func<TSource, TKey> keySelector,
            IEqualityComparer<TKey> comparer = null)
            => source == null ? throw new ArgumentNullException("source") : source.ToList().CountBy(keySelector, comparer);

        public static List<KeyValuePair<TKey, TAccumulate>> AggregateBy<TSource, TKey, TAccumulate>(
            this List<TSource> source,
            Func<TSource, TKey> keySelector,
            TAccumulate seed,
            Func<TAccumulate, TSource, TAccumulate> func,
            IEqualityComparer<TKey> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            if (func == null) throw new ArgumentNullException("func");
            var keys = new List<TKey>();
            var accs = new List<TAccumulate>();
            var keyToIdx = new Dictionary<TKey, int>(comparer);
            for (int i = 0; i < source.Count; i++)
            {
                TSource item = source[i];
                TKey key = keySelector(item);
                if (keyToIdx.TryGetValue(key, out int idx))
                {
                    accs[idx] = func(accs[idx], item);
                }
                else
                {
                    keyToIdx.Add(key, keys.Count);
                    keys.Add(key);
                    accs.Add(func(seed, item));
                }
            }
            var res = new List<KeyValuePair<TKey, TAccumulate>>(keys.Count);
            for (int i = 0; i < keys.Count; i++)
                res.Add(new KeyValuePair<TKey, TAccumulate>(keys[i], accs[i]));
            return res;
        }

        public static List<KeyValuePair<TKey, TAccumulate>> AggregateBy<TSource, TKey, TAccumulate>(
            this List<TSource> source,
            Func<TSource, TKey> keySelector,
            Func<TKey, TAccumulate> seedSelector,
            Func<TAccumulate, TSource, TAccumulate> func,
            IEqualityComparer<TKey> comparer = null)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            if (seedSelector == null) throw new ArgumentNullException("seedSelector");
            if (func == null) throw new ArgumentNullException("func");
            var keys = new List<TKey>();
            var accs = new List<TAccumulate>();
            var keyToIdx = new Dictionary<TKey, int>(comparer);
            for (int i = 0; i < source.Count; i++)
            {
                TSource item = source[i];
                TKey key = keySelector(item);
                if (keyToIdx.TryGetValue(key, out int idx))
                {
                    accs[idx] = func(accs[idx], item);
                }
                else
                {
                    keyToIdx.Add(key, keys.Count);
                    keys.Add(key);
                    accs.Add(func(seedSelector(key), item));
                }
            }
            var res = new List<KeyValuePair<TKey, TAccumulate>>(keys.Count);
            for (int i = 0; i < keys.Count; i++)
                res.Add(new KeyValuePair<TKey, TAccumulate>(keys[i], accs[i]));
            return res;
        }

        public static List<KeyValuePair<TKey, TAccumulate>> AggregateBy<TSource, TKey, TAccumulate>(
            this TSource[] source,
            Func<TSource, TKey> keySelector,
            TAccumulate seed,
            Func<TAccumulate, TSource, TAccumulate> func,
            IEqualityComparer<TKey> comparer = null)
            => source == null ? throw new ArgumentNullException("source") : source.ToList().AggregateBy(keySelector, seed, func, comparer);

        public static List<KeyValuePair<TKey, TAccumulate>> AggregateBy<TSource, TKey, TAccumulate>(
            this TSource[] source,
            Func<TSource, TKey> keySelector,
            Func<TKey, TAccumulate> seedSelector,
            Func<TAccumulate, TSource, TAccumulate> func,
            IEqualityComparer<TKey> comparer = null)
            => source == null ? throw new ArgumentNullException("source") : source.ToList().AggregateBy(keySelector, seedSelector, func, comparer);

        public static List<(int Index, TSource Item)> Index<TSource>(this List<TSource> source)
        {
            if (source == null) throw new ArgumentNullException("source");
            var res = new List<(int Index, TSource Item)>(source.Count);
            for (int i = 0; i < source.Count; i++)
                res.Add((i, source[i]));
            return res;
        }

        public static List<(int Index, TSource Item)> Index<TSource>(this TSource[] source)
        {
            if (source == null) throw new ArgumentNullException("source");
            var res = new List<(int Index, TSource Item)>(source.Length);
            for (int i = 0; i < source.Length; i++)
                res.Add((i, source[i]));
            return res;
        }

        public static List<T> Intersect<T>(this T[] first, T[] second)
            => Intersect(first.ToList(), second.ToList());

        public static List<T> Except<T>(this T[] first, T[] second)
            => Except(first.ToList(), second.ToList());

        public static List<T> Union<T>(this T[] first, T[] second)
            => Union(first.ToList(), second.ToList());

        /* === 通用 IEnumerable<T> 扩展重载（与官方 System.Linq.Enumerable 签名对齐） === */
        public static List<T> ToList<T>(this IEnumerable<T> source)
        {
            if (source == null) throw new ArgumentNullException("source");
            var res = new List<T>();
            foreach (T item in source) res.Add(item);
            return res;
        }

        public static T[] ToArray<T>(this IEnumerable<T> source)
            => ToList(source).ToArray();

        public static List<T> Intersect<T>(this IEnumerable<T> first, IEnumerable<T> second)
            => Intersect(ToList(first), ToList(second));

        public static List<T> Except<T>(this IEnumerable<T> first, IEnumerable<T> second)
            => Except(ToList(first), ToList(second));

        public static List<T> Union<T>(this IEnumerable<T> first, IEnumerable<T> second)
            => Union(ToList(first), ToList(second));

        public static List<T> Distinct<T>(this IEnumerable<T> source)
            => Distinct(ToList(source));

        public static List<T> Skip<T>(this IEnumerable<T> source, int count)
            => Skip(ToList(source), count);

        public static List<T> Take<T>(this IEnumerable<T> source, int count)
            => Take(ToList(source), count);

        public static List<T> Where<T>(this IEnumerable<T> source, Func<T, bool> predicate)
            => Where(ToList(source), predicate);

        public static List<TResult> Select<TSource, TResult>(this IEnumerable<TSource> source, Func<TSource, TResult> selector)
            => Select(ToList(source), selector);

        public static T FirstOrDefault<T>(this IEnumerable<T> source)
        {
            if (source == null) throw new ArgumentNullException("source");
            foreach (T item in source) return item;
            return default;
        }

        public static T FirstOrDefault<T>(this IEnumerable<T> source, Func<T, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (predicate == null) throw new ArgumentNullException("predicate");
            foreach (T item in source) if (predicate(item)) return item;
            return default;
        }

        public static bool Any<T>(this IEnumerable<T> source)
        {
            if (source == null) throw new ArgumentNullException("source");
            foreach (T _ in source) return true;
            return false;
        }

        public static bool Any<T>(this IEnumerable<T> source, Func<T, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (predicate == null) throw new ArgumentNullException("predicate");
            foreach (T item in source) if (predicate(item)) return true;
            return false;
        }

        public static int Count<T>(this IEnumerable<T> source)
        {
            if (source == null) throw new ArgumentNullException("source");
            int n = 0;
            foreach (T _ in source) n++;
            return n;
        }

        public static int Count<T>(this IEnumerable<T> source, Func<T, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (predicate == null) throw new ArgumentNullException("predicate");
            int n = 0;
            foreach (T item in source) if (predicate(item)) n++;
            return n;
        }

        public static long LongCount<T>(this IEnumerable<T> source)
        {
            if (source == null) throw new ArgumentNullException("source");
            long n = 0;
            foreach (T _ in source) n++;
            return n;
        }

        public static long LongCount<T>(this IEnumerable<T> source, Func<T, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (predicate == null) throw new ArgumentNullException("predicate");
            long n = 0;
            foreach (T item in source) if (predicate(item)) n++;
            return n;
        }

        public static bool All<T>(this IEnumerable<T> source, Func<T, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (predicate == null) throw new ArgumentNullException("predicate");
            foreach (T item in source) if (!predicate(item)) return false;
            return true;
        }

        public static T First<T>(this IEnumerable<T> source)
        {
            if (source == null) throw new ArgumentNullException("source");
            foreach (T item in source) return item;
            throw new InvalidOperationException("Sequence contains no elements.");
        }

        public static T First<T>(this IEnumerable<T> source, Func<T, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (predicate == null) throw new ArgumentNullException("predicate");
            foreach (T item in source) if (predicate(item)) return item;
            throw new InvalidOperationException("Sequence contains no matching element.");
        }

        public static T FirstOrDefault<T>(this IEnumerable<T> source, T defaultValue)
        {
            if (source == null) throw new ArgumentNullException("source");
            foreach (T item in source) return item;
            return defaultValue;
        }

        public static T FirstOrDefault<T>(this IEnumerable<T> source, Func<T, bool> predicate, T defaultValue)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (predicate == null) throw new ArgumentNullException("predicate");
            foreach (T item in source) if (predicate(item)) return item;
            return defaultValue;
        }

        public static T Last<T>(this IEnumerable<T> source)
        {
            if (source == null) throw new ArgumentNullException("source");
            bool found = false;
            T last = default;
            foreach (T item in source) { last = item; found = true; }
            if (!found) throw new InvalidOperationException("Sequence contains no elements.");
            return last;
        }

        public static T Last<T>(this IEnumerable<T> source, Func<T, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (predicate == null) throw new ArgumentNullException("predicate");
            bool found = false;
            T last = default;
            foreach (T item in source) { if (predicate(item)) { last = item; found = true; } }
            if (!found) throw new InvalidOperationException("Sequence contains no matching element.");
            return last;
        }

        public static T LastOrDefault<T>(this IEnumerable<T> source)
        {
            if (source == null) throw new ArgumentNullException("source");
            T last = default;
            foreach (T item in source) last = item;
            return last;
        }

        public static T LastOrDefault<T>(this IEnumerable<T> source, T defaultValue)
        {
            if (source == null) throw new ArgumentNullException("source");
            bool found = false;
            T last = defaultValue;
            foreach (T item in source) { last = item; found = true; }
            return found ? last : defaultValue;
        }

        public static T LastOrDefault<T>(this IEnumerable<T> source, Func<T, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (predicate == null) throw new ArgumentNullException("predicate");
            T last = default;
            foreach (T item in source) { if (predicate(item)) last = item; }
            return last;
        }

        public static T Single<T>(this IEnumerable<T> source)
        {
            if (source == null) throw new ArgumentNullException("source");
            bool found = false;
            T val = default;
            foreach (T item in source)
            {
                if (found) throw new InvalidOperationException("Sequence contains more than one element.");
                val = item;
                found = true;
            }
            if (!found) throw new InvalidOperationException("Sequence contains no elements.");
            return val;
        }

        public static T Single<T>(this IEnumerable<T> source, Func<T, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (predicate == null) throw new ArgumentNullException("predicate");
            bool found = false;
            T val = default;
            foreach (T item in source)
            {
                if (predicate(item))
                {
                    if (found) throw new InvalidOperationException("Sequence contains more than one matching element.");
                    val = item;
                    found = true;
                }
            }
            if (!found) throw new InvalidOperationException("Sequence contains no matching element.");
            return val;
        }

        public static T SingleOrDefault<T>(this IEnumerable<T> source)
        {
            if (source == null) throw new ArgumentNullException("source");
            bool found = false;
            T val = default;
            foreach (T item in source)
            {
                if (found) throw new InvalidOperationException("Sequence contains more than one element.");
                val = item;
                found = true;
            }
            return val;
        }

        public static T SingleOrDefault<T>(this IEnumerable<T> source, Func<T, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (predicate == null) throw new ArgumentNullException("predicate");
            bool found = false;
            T val = default;
            foreach (T item in source)
            {
                if (predicate(item))
                {
                    if (found) throw new InvalidOperationException("Sequence contains more than one matching element.");
                    val = item;
                    found = true;
                }
            }
            return val;
        }

        public static T ElementAt<T>(this IEnumerable<T> source, int index)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (index < 0) throw new ArgumentOutOfRangeException("index");
            int i = 0;
            foreach (T item in source)
            {
                if (i == index) return item;
                i++;
            }
            throw new ArgumentOutOfRangeException("index");
        }

        public static T ElementAtOrDefault<T>(this IEnumerable<T> source, int index)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (index < 0) return default;
            int i = 0;
            foreach (T item in source)
            {
                if (i == index) return item;
                i++;
            }
            return default;
        }

        public static IEnumerable<TResult> SelectLazy<TSource, TResult>(this IEnumerable<TSource> source, Func<TSource, TResult> selector)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (selector == null) throw new ArgumentNullException("selector");
            foreach (TSource item in source) yield return selector(item);
        }

        public static IEnumerable<T> WhereLazy<T>(this IEnumerable<T> source, Func<T, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (predicate == null) throw new ArgumentNullException("predicate");
            foreach (T item in source) if (predicate(item)) yield return item;
        }

        public static IEnumerable<T> SkipWhile<T>(this IEnumerable<T> source, Func<T, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (predicate == null) throw new ArgumentNullException("predicate");
            bool yielding = false;
            foreach (T item in source)
            {
                if (!yielding && !predicate(item)) yielding = true;
                if (yielding) yield return item;
            }
        }

        public static IEnumerable<T> TakeWhile<T>(this IEnumerable<T> source, Func<T, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (predicate == null) throw new ArgumentNullException("predicate");
            foreach (T item in source)
            {
                if (!predicate(item)) yield break;
                yield return item;
            }
        }

        public static IEnumerable<T> SkipLast<T>(this IEnumerable<T> source, int count)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (count <= 0)
            {
                foreach (T item in source) yield return item;
                yield break;
            }
            var q = new Queue<T>();
            foreach (T item in source)
            {
                if (q.Count == count) yield return q.Dequeue();
                q.Enqueue(item);
            }
        }

        public static IEnumerable<T> TakeLast<T>(this IEnumerable<T> source, int count)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (count <= 0) yield break;
            var q = new Queue<T>();
            foreach (T item in source)
            {
                if (q.Count == count) q.Dequeue();
                q.Enqueue(item);
            }
            while (q.Count > 0) yield return q.Dequeue();
        }

        public static IEnumerable<T> Append<T>(this IEnumerable<T> source, T element)
        {
            if (source == null) throw new ArgumentNullException("source");
            foreach (T item in source) yield return item;
            yield return element;
        }

        public static IEnumerable<T> Prepend<T>(this IEnumerable<T> source, T element)
        {
            if (source == null) throw new ArgumentNullException("source");
            yield return element;
            foreach (T item in source) yield return item;
        }

        public static IEnumerable<T> DefaultIfEmpty<T>(this IEnumerable<T> source)
            => DefaultIfEmpty(source, default);

        public static IEnumerable<T> DefaultIfEmpty<T>(this IEnumerable<T> source, T defaultValue)
        {
            if (source == null) throw new ArgumentNullException("source");
            bool any = false;
            foreach (T item in source) { any = true; yield return item; }
            if (!any) yield return defaultValue;
        }

        public static IEnumerable<TResult> SelectMany<TSource, TResult>(this IEnumerable<TSource> source, Func<TSource, IEnumerable<TResult>> selector)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (selector == null) throw new ArgumentNullException("selector");
            foreach (TSource item in source)
            {
                IEnumerable<TResult> inner = selector(item);
                if (inner != null)
                {
                    foreach (TResult sub in inner) yield return sub;
                }
            }
        }

        public static IEnumerable<TResult> Cast<TResult>(this Collections.IEnumerable source) where TResult : class
        {
            if (source == null) throw new ArgumentNullException("source");
            foreach (object obj in source)
            {
                yield return (TResult)obj;
            }
        }

        public static IEnumerable<T[]> Chunk<T>(this IEnumerable<T> source, int size)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (size <= 0) throw new ArgumentOutOfRangeException("size");
            var buf = new List<T>(size);
            foreach (T item in source)
            {
                buf.Add(item);
                if (buf.Count == size)
                {
                    yield return buf.ToArray();
                    buf.Clear();
                }
            }
            if (buf.Count > 0) yield return buf.ToArray();
        }

        public static IEnumerable<T> Reverse<T>(this IEnumerable<T> source)
        {
            if (source == null) throw new ArgumentNullException("source");
            List<T> list = ToList(source);
            for (int i = list.Count - 1; i >= 0; i--) yield return list[i];
        }

        public static bool SequenceEqual<T>(this IEnumerable<T> first, IEnumerable<T> second)
            => SequenceEqual(first, second, null);

        public static bool SequenceEqual<T>(this IEnumerable<T> first, IEnumerable<T> second, IEqualityComparer<T> comparer)
        {
            if (first == null) throw new ArgumentNullException("first");
            if (second == null) throw new ArgumentNullException("second");
            IEqualityComparer<T> cmp = comparer ?? EqualityComparer<T>.Default;
            using (IEnumerator<T> e1 = first.GetEnumerator())
            using (IEnumerator<T> e2 = second.GetEnumerator())
            {
                while (e1.MoveNext())
                {
                    if (!e2.MoveNext() || !cmp.Equals(e1.Current, e2.Current)) return false;
                }
                return !e2.MoveNext();
            }
        }

        public static TSource Aggregate<TSource>(this IEnumerable<TSource> source, Func<TSource, TSource, TSource> func)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (func == null) throw new ArgumentNullException("func");
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                TSource acc = e.Current;
                while (e.MoveNext()) acc = func(acc, e.Current);
                return acc;
            }
        }

        public static TAccumulate Aggregate<TSource, TAccumulate>(this IEnumerable<TSource> source, TAccumulate seed, Func<TAccumulate, TSource, TAccumulate> func)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (func == null) throw new ArgumentNullException("func");
            TAccumulate acc = seed;
            foreach (TSource item in source) acc = func(acc, item);
            return acc;
        }

        public static TResult Aggregate<TSource, TAccumulate, TResult>(this IEnumerable<TSource> source, TAccumulate seed, Func<TAccumulate, TSource, TAccumulate> func, Func<TAccumulate, TResult> resultSelector)
        {
            if (resultSelector == null) throw new ArgumentNullException("resultSelector");
            return resultSelector(Aggregate(source, seed, func));
        }

        public static IEnumerable<(TFirst First, TSecond Second)> Zip<TFirst, TSecond>(this IEnumerable<TFirst> first, IEnumerable<TSecond> second)
        {
            if (first == null) throw new ArgumentNullException("first");
            if (second == null) throw new ArgumentNullException("second");
            using (IEnumerator<TFirst> e1 = first.GetEnumerator())
            using (IEnumerator<TSecond> e2 = second.GetEnumerator())
            {
                while (e1.MoveNext() && e2.MoveNext())
                    yield return (e1.Current, e2.Current);
            }
        }

        public static IEnumerable<TResult> Zip<TFirst, TSecond, TResult>(this IEnumerable<TFirst> first, IEnumerable<TSecond> second, Func<TFirst, TSecond, TResult> resultSelector)
        {
            if (first == null) throw new ArgumentNullException("first");
            if (second == null) throw new ArgumentNullException("second");
            if (resultSelector == null) throw new ArgumentNullException("resultSelector");
            using (IEnumerator<TFirst> e1 = first.GetEnumerator())
            using (IEnumerator<TSecond> e2 = second.GetEnumerator())
            {
                while (e1.MoveNext() && e2.MoveNext())
                    yield return resultSelector(e1.Current, e2.Current);
            }
        }

        public static IEnumerable<(TFirst First, TSecond Second, TThird Third)> Zip<TFirst, TSecond, TThird>(this IEnumerable<TFirst> first, IEnumerable<TSecond> second, IEnumerable<TThird> third)
        {
            if (first == null) throw new ArgumentNullException("first");
            if (second == null) throw new ArgumentNullException("second");
            if (third == null) throw new ArgumentNullException("third");
            using (IEnumerator<TFirst> e1 = first.GetEnumerator())
            using (IEnumerator<TSecond> e2 = second.GetEnumerator())
            using (IEnumerator<TThird> e3 = third.GetEnumerator())
            {
                while (e1.MoveNext() && e2.MoveNext() && e3.MoveNext())
                    yield return (e1.Current, e2.Current, e3.Current);
            }
        }

        public static IEnumerable<(int Index, TSource Item)> Index<TSource>(this IEnumerable<TSource> source)
        {
            if (source == null) throw new ArgumentNullException("source");
            int i = 0;
            foreach (TSource item in source) yield return (i++, item);
        }

        public static HashSet<T> ToHashSet<T>(this IEnumerable<T> source)
            => ToHashSet(source, null);

        public static HashSet<T> ToHashSet<T>(this IEnumerable<T> source, IEqualityComparer<T> comparer)
        {
            if (source == null) throw new ArgumentNullException("source");
            var set = new HashSet<T>(comparer);
            foreach (T item in source) set.Add(item);
            return set;
        }

        public static Dictionary<TKey, TSource> ToDictionary<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector)
            => ToDictionary(source, keySelector, null);

        public static Dictionary<TKey, TSource> ToDictionary<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, IEqualityComparer<TKey> comparer)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            var dict = new Dictionary<TKey, TSource>(comparer);
            foreach (TSource item in source) dict.Add(keySelector(item), item);
            return dict;
        }

        public static Dictionary<TKey, TElement> ToDictionary<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, TElement> elementSelector)
            => ToDictionary(source, keySelector, elementSelector, null);

        public static Dictionary<TKey, TElement> ToDictionary<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, TElement> elementSelector, IEqualityComparer<TKey> comparer)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            if (elementSelector == null) throw new ArgumentNullException("elementSelector");
            var dict = new Dictionary<TKey, TElement>(comparer);
            foreach (TSource item in source) dict.Add(keySelector(item), elementSelector(item));
            return dict;
        }

        public static List<T> Order<T>(this IEnumerable<T> source, IComparer<T> comparer = null)
            => Order(ToList(source), comparer);

        public static List<T> OrderDescending<T>(this IEnumerable<T> source, IComparer<T> comparer = null)
            => OrderDescending(ToList(source), comparer);
    }
}
