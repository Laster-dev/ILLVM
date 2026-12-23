using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace System.Linq
{
    /// <summary>
    /// 提供一组用于查询实现 <see cref="IEnumerable{T}"/> 的对象的 static 方法（100% 延迟求值与 .NET 11 签名对齐）。
    /// </summary>
    public static partial class Enumerable
    {
        private static class EmptyEnumerable<TResult>
        {
            internal static readonly TResult[] Instance = new TResult[0];
        }

        public static IEnumerable<TResult> Empty<TResult>() => EmptyEnumerable<TResult>.Instance;

        public static IEnumerable<TSource> AsEnumerable<TSource>(this IEnumerable<TSource> source) => source;

        public static IEnumerable<int> Range(int start, int count)
        {
            long max = ((long)start) + count - 1;
            if (count < 0 || max > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(count));
            return RangeIterator(start, count);
        }

        private static IEnumerable<int> RangeIterator(int start, int count)
        {
            for (int i = 0; i < count; i++)
                yield return start + i;
        }

        public static IEnumerable<TResult> Repeat<TResult>(TResult element, int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            return RepeatIterator(element, count);
        }

        private static IEnumerable<TResult> RepeatIterator<TResult>(TResult element, int count)
        {
            for (int i = 0; i < count; i++)
                yield return element;
        }

        public static IEnumerable<T> Sequence<T>(T start, T endInclusive, T step)
        {
            if (typeof(T) == typeof(int))
            {
                int s = Unsafe.As<T, int>(ref start);
                int e = Unsafe.As<T, int>(ref endInclusive);
                int d = Unsafe.As<T, int>(ref step);
                if (d == 0) throw new ArgumentOutOfRangeException(nameof(step));
                return SequenceInt32<T>(s, e, d);
            }
            if (typeof(T) == typeof(long))
            {
                long s = Unsafe.As<T, long>(ref start);
                long e = Unsafe.As<T, long>(ref endInclusive);
                long d = Unsafe.As<T, long>(ref step);
                if (d == 0) throw new ArgumentOutOfRangeException(nameof(step));
                return SequenceInt64<T>(s, e, d);
            }
            if (typeof(T) == typeof(double))
            {
                double s = Unsafe.As<T, double>(ref start);
                double e = Unsafe.As<T, double>(ref endInclusive);
                double d = Unsafe.As<T, double>(ref step);
                if (d == 0.0 || double.IsNaN(d)) throw new ArgumentOutOfRangeException(nameof(step));
                return SequenceDouble<T>(s, e, d);
            }
            if (typeof(T) == typeof(float))
            {
                float s = Unsafe.As<T, float>(ref start);
                float e = Unsafe.As<T, float>(ref endInclusive);
                float d = Unsafe.As<T, float>(ref step);
                if (d == 0.0f || float.IsNaN(d)) throw new ArgumentOutOfRangeException(nameof(step));
                return SequenceSingle<T>(s, e, d);
            }
            if (typeof(T) == typeof(decimal))
            {
                decimal s = Unsafe.As<T, decimal>(ref start);
                decimal e = Unsafe.As<T, decimal>(ref endInclusive);
                decimal d = Unsafe.As<T, decimal>(ref step);
                if (d == 0m) throw new ArgumentOutOfRangeException(nameof(step));
                return SequenceDecimal<T>(s, e, d);
            }
            throw new NotSupportedException("Sequence<T> is only supported for primitive numeric types.");
        }

        private static IEnumerable<T> SequenceInt32<T>(int start, int endInclusive, int step)
        {
            if (step > 0)
            {
                if (start <= endInclusive)
                {
                    long cur = start;
                    while (cur <= endInclusive)
                    {
                        int v = (int)cur;
                        yield return Unsafe.As<int, T>(ref v);
                        cur += step;
                    }
                }
            }
            else
            {
                if (start >= endInclusive)
                {
                    long cur = start;
                    while (cur >= endInclusive)
                    {
                        int v = (int)cur;
                        yield return Unsafe.As<int, T>(ref v);
                        cur += step;
                    }
                }
            }
        }

        private static IEnumerable<T> SequenceInt64<T>(long start, long endInclusive, long step)
        {
            if (step > 0)
            {
                long cur = start;
                while (cur <= endInclusive)
                {
                    yield return Unsafe.As<long, T>(ref cur);
                    if (endInclusive - step < cur) break;
                    cur += step;
                }
            }
            else
            {
                long cur = start;
                while (cur >= endInclusive)
                {
                    yield return Unsafe.As<long, T>(ref cur);
                    if (endInclusive - step > cur) break;
                    cur += step;
                }
            }
        }

        private static IEnumerable<T> SequenceDouble<T>(double start, double endInclusive, double step)
        {
            if (double.IsNaN(start) || double.IsNaN(endInclusive)) yield break;
            double cur = start;
            if (step > 0)
            {
                while (cur <= endInclusive)
                {
                    yield return Unsafe.As<double, T>(ref cur);
                    cur += step;
                }
            }
            else
            {
                while (cur >= endInclusive)
                {
                    yield return Unsafe.As<double, T>(ref cur);
                    cur += step;
                }
            }
        }

        private static IEnumerable<T> SequenceSingle<T>(float start, float endInclusive, float step)
        {
            if (float.IsNaN(start) || float.IsNaN(endInclusive)) yield break;
            float cur = start;
            if (step > 0)
            {
                while (cur <= endInclusive)
                {
                    yield return Unsafe.As<float, T>(ref cur);
                    cur += step;
                }
            }
            else
            {
                while (cur >= endInclusive)
                {
                    yield return Unsafe.As<float, T>(ref cur);
                    cur += step;
                }
            }
        }

        private static IEnumerable<T> SequenceDecimal<T>(decimal start, decimal endInclusive, decimal step)
        {
            decimal cur = start;
            if (step > 0m)
            {
                while (cur <= endInclusive)
                {
                    yield return Unsafe.As<decimal, T>(ref cur);
                    cur += step;
                }
            }
            else
            {
                while (cur >= endInclusive)
                {
                    yield return Unsafe.As<decimal, T>(ref cur);
                    cur += step;
                }
            }
        }

        public static IEnumerable<T> InfiniteSequence<T>(T start, T step)
        {
            if (typeof(T) == typeof(int))
            {
                int s = Unsafe.As<T, int>(ref start);
                int d = Unsafe.As<T, int>(ref step);
                return InfiniteInt32<T>(s, d);
            }
            if (typeof(T) == typeof(long))
            {
                long s = Unsafe.As<T, long>(ref start);
                long d = Unsafe.As<T, long>(ref step);
                return InfiniteInt64<T>(s, d);
            }
            if (typeof(T) == typeof(double))
            {
                double s = Unsafe.As<T, double>(ref start);
                double d = Unsafe.As<T, double>(ref step);
                return InfiniteDouble<T>(s, d);
            }
            if (typeof(T) == typeof(float))
            {
                float s = Unsafe.As<T, float>(ref start);
                float d = Unsafe.As<T, float>(ref step);
                return InfiniteSingle<T>(s, d);
            }
            if (typeof(T) == typeof(decimal))
            {
                decimal s = Unsafe.As<T, decimal>(ref start);
                decimal d = Unsafe.As<T, decimal>(ref step);
                return InfiniteDecimal<T>(s, d);
            }
            throw new NotSupportedException("InfiniteSequence<T> is only supported for primitive numeric types.");
        }

        private static IEnumerable<T> InfiniteInt32<T>(int start, int step)
        {
            int cur = start;
            while (true)
            {
                int v = cur;
                yield return Unsafe.As<int, T>(ref v);
                cur = unchecked(cur + step);
            }
        }

        private static IEnumerable<T> InfiniteInt64<T>(long start, long step)
        {
            long cur = start;
            while (true)
            {
                long v = cur;
                yield return Unsafe.As<long, T>(ref v);
                cur = unchecked(cur + step);
            }
        }

        private static IEnumerable<T> InfiniteDouble<T>(double start, double step)
        {
            double cur = start;
            while (true)
            {
                double v = cur;
                yield return Unsafe.As<double, T>(ref v);
                cur += step;
            }
        }

        private static IEnumerable<T> InfiniteSingle<T>(float start, float step)
        {
            float cur = start;
            while (true)
            {
                float v = cur;
                yield return Unsafe.As<float, T>(ref v);
                cur += step;
            }
        }

        private static IEnumerable<T> InfiniteDecimal<T>(decimal start, decimal step)
        {
            decimal cur = start;
            while (true)
            {
                decimal v = cur;
                yield return Unsafe.As<decimal, T>(ref v);
                cur += step;
            }
        }

        public static IEnumerable<TSource> DefaultIfEmpty<TSource>(this IEnumerable<TSource> source)
            => DefaultIfEmpty(source, default);

        public static IEnumerable<TSource> DefaultIfEmpty<TSource>(this IEnumerable<TSource> source, TSource defaultValue)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return DefaultIfEmptyIterator(source, defaultValue);
        }

        private static IEnumerable<TSource> DefaultIfEmptyIterator<TSource>(IEnumerable<TSource> source, TSource defaultValue)
        {
            bool any = false;
            foreach (TSource item in source)
            {
                any = true;
                yield return item;
            }
            if (!any) yield return defaultValue;
        }

        public static IEnumerable<TSource> Append<TSource>(this IEnumerable<TSource> source, TSource element)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return AppendIterator(source, element);
        }

        private static IEnumerable<TSource> AppendIterator<TSource>(IEnumerable<TSource> source, TSource element)
        {
            foreach (TSource item in source) yield return item;
            yield return element;
        }

        public static IEnumerable<TSource> Prepend<TSource>(this IEnumerable<TSource> source, TSource element)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return PrependIterator(source, element);
        }

        private static IEnumerable<TSource> PrependIterator<TSource>(IEnumerable<TSource> source, TSource element)
        {
            yield return element;
            foreach (TSource item in source) yield return item;
        }

        public static IEnumerable<TSource> Concat<TSource>(this IEnumerable<TSource> first, IEnumerable<TSource> second)
        {
            if (first == null) throw new ArgumentNullException(nameof(first));
            if (second == null) throw new ArgumentNullException(nameof(second));
            return ConcatIterator(first, second);
        }

        private static IEnumerable<TSource> ConcatIterator<TSource>(IEnumerable<TSource> first, IEnumerable<TSource> second)
        {
            foreach (TSource item in first) yield return item;
            foreach (TSource item in second) yield return item;
        }

        public static IEnumerable<TSource> Reverse<TSource>(this IEnumerable<TSource> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return ReverseIterator(source);
        }

        public static IEnumerable<TSource> Reverse<TSource>(this TSource[] source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return ReverseArrayIterator(source);
        }

        private static IEnumerable<TSource> ReverseIterator<TSource>(IEnumerable<TSource> source)
        {
            TSource[] arr = ToArray(source);
            for (int i = arr.Length - 1; i >= 0; i--)
                yield return arr[i];
        }

        private static IEnumerable<TSource> ReverseArrayIterator<TSource>(TSource[] source)
        {
            for (int i = source.Length - 1; i >= 0; i--)
                yield return source[i];
        }

        public static IEnumerable<TSource> Shuffle<TSource>(this IEnumerable<TSource> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return ShuffleIterator(source);
        }

        private static IEnumerable<TSource> ShuffleIterator<TSource>(IEnumerable<TSource> source)
        {
            TSource[] arr = ToArray(source);
            Random rng = Random.Shared;
            for (int i = arr.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                TSource tmp = arr[i];
                arr[i] = arr[j];
                arr[j] = tmp;
            }
            for (int i = 0; i < arr.Length; i++)
                yield return arr[i];
        }

        public static IEnumerable<TSource[]> Chunk<TSource>(this IEnumerable<TSource> source, int size)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (size <= 0) throw new ArgumentOutOfRangeException(nameof(size));
            return ChunkIterator(source, size);
        }

        private static IEnumerable<TSource[]> ChunkIterator<TSource>(IEnumerable<TSource> source, int size)
        {
            var buf = new List<TSource>(size);
            foreach (TSource item in source)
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

        public static IEnumerable<(int Index, TSource Item)> Index<TSource>(this IEnumerable<TSource> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return IndexIterator(source);
        }

        private static IEnumerable<(int Index, TSource Item)> IndexIterator<TSource>(IEnumerable<TSource> source)
        {
            int i = 0;
            foreach (TSource item in source)
                yield return (i++, item);
        }

        public static IEnumerable<(TFirst First, TSecond Second)> Zip<TFirst, TSecond>(this IEnumerable<TFirst> first, IEnumerable<TSecond> second)
        {
            if (first == null) throw new ArgumentNullException(nameof(first));
            if (second == null) throw new ArgumentNullException(nameof(second));
            return Zip2TupleIterator(first, second);
        }

        private static IEnumerable<(TFirst First, TSecond Second)> Zip2TupleIterator<TFirst, TSecond>(IEnumerable<TFirst> first, IEnumerable<TSecond> second)
        {
            using (IEnumerator<TFirst> e1 = first.GetEnumerator())
            using (IEnumerator<TSecond> e2 = second.GetEnumerator())
            {
                while (e1.MoveNext() && e2.MoveNext())
                    yield return (e1.Current, e2.Current);
            }
        }

        public static IEnumerable<TResult> Zip<TFirst, TSecond, TResult>(this IEnumerable<TFirst> first, IEnumerable<TSecond> second, Func<TFirst, TSecond, TResult> resultSelector)
        {
            if (first == null) throw new ArgumentNullException(nameof(first));
            if (second == null) throw new ArgumentNullException(nameof(second));
            if (resultSelector == null) throw new ArgumentNullException(nameof(resultSelector));
            return Zip2SelectorIterator(first, second, resultSelector);
        }

        private static IEnumerable<TResult> Zip2SelectorIterator<TFirst, TSecond, TResult>(IEnumerable<TFirst> first, IEnumerable<TSecond> second, Func<TFirst, TSecond, TResult> resultSelector)
        {
            using (IEnumerator<TFirst> e1 = first.GetEnumerator())
            using (IEnumerator<TSecond> e2 = second.GetEnumerator())
            {
                while (e1.MoveNext() && e2.MoveNext())
                    yield return resultSelector(e1.Current, e2.Current);
            }
        }

        public static IEnumerable<(TFirst First, TSecond Second, TThird Third)> Zip<TFirst, TSecond, TThird>(this IEnumerable<TFirst> first, IEnumerable<TSecond> second, IEnumerable<TThird> third)
        {
            if (first == null) throw new ArgumentNullException(nameof(first));
            if (second == null) throw new ArgumentNullException(nameof(second));
            if (third == null) throw new ArgumentNullException(nameof(third));
            return Zip3TupleIterator(first, second, third);
        }

        private static IEnumerable<(TFirst First, TSecond Second, TThird Third)> Zip3TupleIterator<TFirst, TSecond, TThird>(IEnumerable<TFirst> first, IEnumerable<TSecond> second, IEnumerable<TThird> third)
        {
            using (IEnumerator<TFirst> e1 = first.GetEnumerator())
            using (IEnumerator<TSecond> e2 = second.GetEnumerator())
            using (IEnumerator<TThird> e3 = third.GetEnumerator())
            {
                while (e1.MoveNext() && e2.MoveNext() && e3.MoveNext())
                    yield return (e1.Current, e2.Current, e3.Current);
            }
        }
    }
}
