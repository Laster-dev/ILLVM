using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace System.Linq
{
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
    }
}
