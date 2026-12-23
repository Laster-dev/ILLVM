using System.Collections.Generic;

namespace System.Linq
{
    public static partial class Enumerable
    {
        /* === Quantifiers & SequenceEqual === */
        public static bool Any<TSource>(this IEnumerable<TSource> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (source is ICollection<TSource> c) return c.Count > 0;
            if (source is IReadOnlyCollection<TSource> rc) return rc.Count > 0;
            using (IEnumerator<TSource> e = source.GetEnumerator())
                return e.MoveNext();
        }

        public static bool Any<TSource>(this IEnumerable<TSource> source, Func<TSource, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (predicate == null) throw new ArgumentNullException(nameof(predicate));
            foreach (TSource item in source)
                if (predicate(item)) return true;
            return false;
        }

        public static bool All<TSource>(this IEnumerable<TSource> source, Func<TSource, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (predicate == null) throw new ArgumentNullException(nameof(predicate));
            foreach (TSource item in source)
                if (!predicate(item)) return false;
            return true;
        }

        public static bool Contains<TSource>(this IEnumerable<TSource> source, TSource value)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (source is ICollection<TSource> c) return c.Contains(value);
            return Contains(source, value, null);
        }

        public static bool Contains<TSource>(this IEnumerable<TSource> source, TSource value, IEqualityComparer<TSource> comparer)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            IEqualityComparer<TSource> cmp = comparer ?? EqualityComparer<TSource>.Default;
            foreach (TSource item in source)
                if (cmp.Equals(item, value)) return true;
            return false;
        }

        public static bool SequenceEqual<TSource>(this IEnumerable<TSource> first, IEnumerable<TSource> second)
            => SequenceEqual(first, second, null);

        public static bool SequenceEqual<TSource>(this IEnumerable<TSource> first, IEnumerable<TSource> second, IEqualityComparer<TSource> comparer)
        {
            if (first == null) throw new ArgumentNullException(nameof(first));
            if (second == null) throw new ArgumentNullException(nameof(second));
            IEqualityComparer<TSource> cmp = comparer ?? EqualityComparer<TSource>.Default;
            using (IEnumerator<TSource> e1 = first.GetEnumerator())
            using (IEnumerator<TSource> e2 = second.GetEnumerator())
            {
                while (e1.MoveNext())
                {
                    if (!e2.MoveNext() || !cmp.Equals(e1.Current, e2.Current)) return false;
                }
                return !e2.MoveNext();
            }
        }

        /* === Count / LongCount / TryGetNonEnumeratedCount === */
        public static bool TryGetNonEnumeratedCount<TSource>(this IEnumerable<TSource> source, out int count)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (source is ICollection<TSource> c) { count = c.Count; return true; }
            if (source is IReadOnlyCollection<TSource> rc) { count = rc.Count; return true; }
            if (source is IIListProvider<TSource> lp)
            {
                int lpc = lp.GetCount(onlyIfCheap: true);
                if (lpc >= 0) { count = lpc; return true; }
            }
            count = 0;
            return false;
        }

        public static int Count<TSource>(this IEnumerable<TSource> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (source is ICollection<TSource> c) return c.Count;
            if (source is IReadOnlyCollection<TSource> rc) return rc.Count;
            if (source is IIListProvider<TSource> lp) return lp.GetCount(onlyIfCheap: false);
            int count = 0;
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                checked
                {
                    while (e.MoveNext()) count++;
                }
            }
            return count;
        }

        public static int Count<TSource>(this IEnumerable<TSource> source, Func<TSource, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (predicate == null) throw new ArgumentNullException(nameof(predicate));
            int count = 0;
            checked
            {
                foreach (TSource item in source)
                    if (predicate(item)) count++;
            }
            return count;
        }

        public static long LongCount<TSource>(this IEnumerable<TSource> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (source is ICollection<TSource> c) return c.Count;
            if (source is IReadOnlyCollection<TSource> rc) return rc.Count;
            if (source is IIListProvider<TSource> lp) return lp.GetCount(onlyIfCheap: false);
            long count = 0;
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                checked
                {
                    while (e.MoveNext()) count++;
                }
            }
            return count;
        }

        public static long LongCount<TSource>(this IEnumerable<TSource> source, Func<TSource, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (predicate == null) throw new ArgumentNullException(nameof(predicate));
            long count = 0;
            checked
            {
                foreach (TSource item in source)
                    if (predicate(item)) count++;
            }
            return count;
        }

        /* === First / Last / Single / ElementAt === */
        public static TSource First<TSource>(this IEnumerable<TSource> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (source is IList<TSource> list)
            {
                if (list.Count > 0) return list[0];
            }
            else
            {
                using (IEnumerator<TSource> e = source.GetEnumerator())
                {
                    if (e.MoveNext()) return e.Current;
                }
            }
            throw new InvalidOperationException("Sequence contains no elements.");
        }

        public static TSource First<TSource>(this IEnumerable<TSource> source, Func<TSource, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (predicate == null) throw new ArgumentNullException(nameof(predicate));
            foreach (TSource item in source)
                if (predicate(item)) return item;
            throw new InvalidOperationException("Sequence contains no matching element.");
        }

        public static TSource FirstOrDefault<TSource>(this IEnumerable<TSource> source)
            => FirstOrDefault(source, default(TSource));

        public static TSource FirstOrDefault<TSource>(this IEnumerable<TSource> source, TSource defaultValue)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (source is IList<TSource> list) return list.Count > 0 ? list[0] : defaultValue;
            using (IEnumerator<TSource> e = source.GetEnumerator())
                return e.MoveNext() ? e.Current : defaultValue;
        }

        public static TSource FirstOrDefault<TSource>(this IEnumerable<TSource> source, Func<TSource, bool> predicate)
            => FirstOrDefault(source, predicate, default);

        public static TSource FirstOrDefault<TSource>(this IEnumerable<TSource> source, Func<TSource, bool> predicate, TSource defaultValue)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (predicate == null) throw new ArgumentNullException(nameof(predicate));
            foreach (TSource item in source)
                if (predicate(item)) return item;
            return defaultValue;
        }

        public static TSource Last<TSource>(this IEnumerable<TSource> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (source is IList<TSource> list)
            {
                if (list.Count > 0) return list[list.Count - 1];
                throw new InvalidOperationException("Sequence contains no elements.");
            }
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                TSource result = e.Current;
                while (e.MoveNext()) result = e.Current;
                return result;
            }
        }

        public static TSource Last<TSource>(this IEnumerable<TSource> source, Func<TSource, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (predicate == null) throw new ArgumentNullException(nameof(predicate));
            TSource result = default;
            bool found = false;
            foreach (TSource item in source)
            {
                if (predicate(item)) { result = item; found = true; }
            }
            if (!found) throw new InvalidOperationException("Sequence contains no matching element.");
            return result;
        }

        public static TSource LastOrDefault<TSource>(this IEnumerable<TSource> source)
            => LastOrDefault(source, default(TSource));

        public static TSource LastOrDefault<TSource>(this IEnumerable<TSource> source, TSource defaultValue)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (source is IList<TSource> list) return list.Count > 0 ? list[list.Count - 1] : defaultValue;
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) return defaultValue;
                TSource result = e.Current;
                while (e.MoveNext()) result = e.Current;
                return result;
            }
        }

        public static TSource LastOrDefault<TSource>(this IEnumerable<TSource> source, Func<TSource, bool> predicate)
            => LastOrDefault(source, predicate, default);

        public static TSource LastOrDefault<TSource>(this IEnumerable<TSource> source, Func<TSource, bool> predicate, TSource defaultValue)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (predicate == null) throw new ArgumentNullException(nameof(predicate));
            TSource result = defaultValue;
            foreach (TSource item in source)
                if (predicate(item)) result = item;
            return result;
        }

        public static TSource Single<TSource>(this IEnumerable<TSource> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (source is IList<TSource> list)
            {
                if (list.Count == 0) throw new InvalidOperationException("Sequence contains no elements.");
                if (list.Count > 1) throw new InvalidOperationException("Sequence contains more than one element.");
                return list[0];
            }
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                TSource result = e.Current;
                if (e.MoveNext()) throw new InvalidOperationException("Sequence contains more than one element.");
                return result;
            }
        }

        public static TSource Single<TSource>(this IEnumerable<TSource> source, Func<TSource, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (predicate == null) throw new ArgumentNullException(nameof(predicate));
            TSource result = default;
            int count = 0;
            foreach (TSource item in source)
            {
                if (predicate(item))
                {
                    result = item;
                    if (++count > 1) throw new InvalidOperationException("Sequence contains more than one matching element.");
                }
            }
            if (count == 0) throw new InvalidOperationException("Sequence contains no matching element.");
            return result;
        }

        public static TSource SingleOrDefault<TSource>(this IEnumerable<TSource> source)
            => SingleOrDefault(source, default(TSource));

        public static TSource SingleOrDefault<TSource>(this IEnumerable<TSource> source, TSource defaultValue)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (source is IList<TSource> list)
            {
                if (list.Count == 0) return defaultValue;
                if (list.Count > 1) throw new InvalidOperationException("Sequence contains more than one element.");
                return list[0];
            }
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) return defaultValue;
                TSource result = e.Current;
                if (e.MoveNext()) throw new InvalidOperationException("Sequence contains more than one element.");
                return result;
            }
        }

        public static TSource SingleOrDefault<TSource>(this IEnumerable<TSource> source, Func<TSource, bool> predicate)
            => SingleOrDefault(source, predicate, default);

        public static TSource SingleOrDefault<TSource>(this IEnumerable<TSource> source, Func<TSource, bool> predicate, TSource defaultValue)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (predicate == null) throw new ArgumentNullException(nameof(predicate));
            TSource result = defaultValue;
            int count = 0;
            foreach (TSource item in source)
            {
                if (predicate(item))
                {
                    result = item;
                    if (++count > 1) throw new InvalidOperationException("Sequence contains more than one matching element.");
                }
            }
            return result;
        }

        public static TSource ElementAt<TSource>(this IEnumerable<TSource> source, int index)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (source is TSource[] array)
            {
                if ((uint)index >= (uint)array.Length) throw new ArgumentOutOfRangeException(nameof(index));
                return array[index];
            }
            if (source is IList<TSource> list) return list[index];
            if (source is IReadOnlyList<TSource> rlist) return rlist[index];
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
            if (source is IIListProvider<TSource> lp)
            {
                if (lp.TryElementAt(index, out TSource foundItem)) return foundItem;
                throw new ArgumentOutOfRangeException(nameof(index));
            }
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                while (e.MoveNext())
                {
                    if (index == 0) return e.Current;
                    index--;
                }
            }
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        public static TSource ElementAt<TSource>(this IEnumerable<TSource> source, Index index)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (!index.IsFromEnd) return ElementAt(source, index.Value);
            int fromEnd = index.Value;
            if (TryGetNonEnumeratedCount(source, out int count))
                return ElementAt(source, count - fromEnd);
            if (fromEnd == 0) throw new ArgumentOutOfRangeException(nameof(index));
            var queue = new Queue<TSource>(fromEnd > 16 ? 16 : fromEnd);
            foreach (TSource item in source)
            {
                if (queue.Count == fromEnd) queue.Dequeue();
                queue.Enqueue(item);
            }
            if (queue.Count < fromEnd) throw new ArgumentOutOfRangeException(nameof(index));
            return queue.Dequeue();
        }

        public static TSource ElementAtOrDefault<TSource>(this IEnumerable<TSource> source, int index)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (index < 0) return default;
            if (source is IList<TSource> list) return index < list.Count ? list[index] : default;
            if (source is IReadOnlyList<TSource> rlist) return index < rlist.Count ? rlist[index] : default;
            if (source is IIListProvider<TSource> lp)
                return lp.TryElementAt(index, out TSource foundItem) ? foundItem : default;
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                while (e.MoveNext())
                {
                    if (index == 0) return e.Current;
                    index--;
                }
            }
            return default;
        }

        public static TSource ElementAtOrDefault<TSource>(this IEnumerable<TSource> source, Index index)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (!index.IsFromEnd) return ElementAtOrDefault(source, index.Value);
            int fromEnd = index.Value;
            if (fromEnd == 0) return default;
            if (TryGetNonEnumeratedCount(source, out int count))
                return ElementAtOrDefault(source, count - fromEnd);
            var queue = new Queue<TSource>(fromEnd > 16 ? 16 : fromEnd);
            foreach (TSource item in source)
            {
                if (queue.Count == fromEnd) queue.Dequeue();
                queue.Enqueue(item);
            }
            return queue.Count == fromEnd ? queue.Dequeue() : default;
        }

        /* === Materialization (ToArray / ToList / ToHashSet / ToDictionary / ToLookup) === */
        public static TSource[] ToArray<TSource>(this IEnumerable<TSource> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (source is ICollection<TSource> c)
            {
                int count = c.Count;
                if (count == 0) return EmptyEnumerable<TSource>.Instance;
                var arr = new TSource[count];
                c.CopyTo(arr, 0);
                return arr;
            }
            if (source is IIListProvider<TSource> lp)
            {
                int count = lp.GetCount(onlyIfCheap: true);
                if (count == 0) return EmptyEnumerable<TSource>.Instance;
                if (count > 0)
                {
                    var arr = new TSource[count];
                    int idx = 0;
                    foreach (TSource item in source)
                        arr[idx++] = item;
                    return arr;
                }
            }
            return ToList(source).ToArray();
        }

        public static List<TSource> ToList<TSource>(this IEnumerable<TSource> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (source is ICollection<TSource> c)
            {
                var list = new List<TSource>(c.Count);
                foreach (TSource item in source) list.Add(item);
                return list;
            }
            if (source is IIListProvider<TSource> lp)
            {
                int count = lp.GetCount(onlyIfCheap: true);
                if (count >= 0)
                {
                    var list = new List<TSource>(count);
                    foreach (TSource item in source) list.Add(item);
                    return list;
                }
            }
            var res = new List<TSource>();
            foreach (TSource item in source) res.Add(item);
            return res;
        }

        public static HashSet<TSource> ToHashSet<TSource>(this IEnumerable<TSource> source)
            => ToHashSet(source, null);

        public static HashSet<TSource> ToHashSet<TSource>(this IEnumerable<TSource> source, IEqualityComparer<TSource> comparer)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var set = new HashSet<TSource>(comparer);
            foreach (TSource item in source) set.Add(item);
            return set;
        }

        public static Dictionary<TKey, TSource> ToDictionary<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector)
            => ToDictionary(source, keySelector, null);

        public static Dictionary<TKey, TSource> ToDictionary<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, IEqualityComparer<TKey> comparer)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (keySelector == null) throw new ArgumentNullException(nameof(keySelector));
            var dict = new Dictionary<TKey, TSource>(comparer);
            foreach (TSource item in source) dict.Add(keySelector(item), item);
            return dict;
        }

        public static Dictionary<TKey, TElement> ToDictionary<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, TElement> elementSelector)
            => ToDictionary(source, keySelector, elementSelector, null);

        public static Dictionary<TKey, TElement> ToDictionary<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, TElement> elementSelector, IEqualityComparer<TKey> comparer)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (keySelector == null) throw new ArgumentNullException(nameof(keySelector));
            if (elementSelector == null) throw new ArgumentNullException(nameof(elementSelector));
            var dict = new Dictionary<TKey, TElement>(comparer);
            foreach (TSource item in source) dict.Add(keySelector(item), elementSelector(item));
            return dict;
        }

        public static Dictionary<TKey, TValue> ToDictionary<TKey, TValue>(this IEnumerable<KeyValuePair<TKey, TValue>> source)
            => ToDictionary(source, null);

        public static Dictionary<TKey, TValue> ToDictionary<TKey, TValue>(this IEnumerable<KeyValuePair<TKey, TValue>> source, IEqualityComparer<TKey> comparer)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var dict = new Dictionary<TKey, TValue>(comparer);
            foreach (KeyValuePair<TKey, TValue> kv in source) dict.Add(kv.Key, kv.Value);
            return dict;
        }

        public static Dictionary<TKey, TValue> ToDictionary<TKey, TValue>(this IEnumerable<(TKey Key, TValue Value)> source)
            => ToDictionary(source, null);

        public static Dictionary<TKey, TValue> ToDictionary<TKey, TValue>(this IEnumerable<(TKey Key, TValue Value)> source, IEqualityComparer<TKey> comparer)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var dict = new Dictionary<TKey, TValue>(comparer);
            foreach ((TKey key, TValue val) in source) dict.Add(key, val);
            return dict;
        }

        public static ILookup<TKey, TSource> ToLookup<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector)
            => ToLookup(source, keySelector, (IEqualityComparer<TKey>)null);

        public static ILookup<TKey, TSource> ToLookup<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, IEqualityComparer<TKey> comparer)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (keySelector == null) throw new ArgumentNullException(nameof(keySelector));
            return CreateLookup<TSource, TKey, TSource>(source, keySelector, static x => x, comparer);
        }

        public static ILookup<TKey, TElement> ToLookup<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, TElement> elementSelector)
            => ToLookup(source, keySelector, elementSelector, null);

        public static ILookup<TKey, TElement> ToLookup<TSource, TKey, TElement>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, TElement> elementSelector, IEqualityComparer<TKey> comparer)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (keySelector == null) throw new ArgumentNullException(nameof(keySelector));
            if (elementSelector == null) throw new ArgumentNullException(nameof(elementSelector));
            return CreateLookup(source, keySelector, elementSelector, comparer);
        }

        /* === Aggregate === */
        public static TSource Aggregate<TSource>(this IEnumerable<TSource> source, Func<TSource, TSource, TSource> func)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (func == null) throw new ArgumentNullException(nameof(func));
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
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (func == null) throw new ArgumentNullException(nameof(func));
            TAccumulate acc = seed;
            foreach (TSource item in source) acc = func(acc, item);
            return acc;
        }

        public static TResult Aggregate<TSource, TAccumulate, TResult>(this IEnumerable<TSource> source, TAccumulate seed, Func<TAccumulate, TSource, TAccumulate> func, Func<TAccumulate, TResult> resultSelector)
        {
            if (resultSelector == null) throw new ArgumentNullException(nameof(resultSelector));
            return resultSelector(Aggregate(source, seed, func));
        }

        /* === Min / Max / MinBy / MaxBy === */
        public static TSource Min<TSource>(this IEnumerable<TSource> source)
            => Min(source, (IComparer<TSource>)null);

        public static TSource Min<TSource>(this IEnumerable<TSource> source, IComparer<TSource> comparer)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            IComparer<TSource> cmp = comparer ?? Comparer<TSource>.Default;
            TSource value = default;
            if (value == null)
            {
                foreach (TSource item in source)
                {
                    if (item != null && (value == null || cmp.Compare(item, value) < 0))
                        value = item;
                }
                return value;
            }
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                value = e.Current;
                while (e.MoveNext())
                {
                    TSource next = e.Current;
                    if (cmp.Compare(next, value) < 0) value = next;
                }
                return value;
            }
        }

        public static TSource Max<TSource>(this IEnumerable<TSource> source)
            => Max(source, (IComparer<TSource>)null);

        public static TSource Max<TSource>(this IEnumerable<TSource> source, IComparer<TSource> comparer)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            IComparer<TSource> cmp = comparer ?? Comparer<TSource>.Default;
            TSource value = default;
            if (value == null)
            {
                foreach (TSource item in source)
                {
                    if (item != null && (value == null || cmp.Compare(item, value) > 0))
                        value = item;
                }
                return value;
            }
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                value = e.Current;
                while (e.MoveNext())
                {
                    TSource next = e.Current;
                    if (cmp.Compare(next, value) > 0) value = next;
                }
                return value;
            }
        }

        public static TResult Min<TSource, TResult>(this IEnumerable<TSource> source, Func<TSource, TResult> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            IComparer<TResult> cmp = Comparer<TResult>.Default;
            TResult value = default;
            if (value == null)
            {
                foreach (TSource item in source)
                {
                    TResult next = selector(item);
                    if (next != null && (value == null || cmp.Compare(next, value) < 0))
                        value = next;
                }
                return value;
            }
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                value = selector(e.Current);
                while (e.MoveNext())
                {
                    TResult next = selector(e.Current);
                    if (cmp.Compare(next, value) < 0) value = next;
                }
                return value;
            }
        }

        public static TResult Max<TSource, TResult>(this IEnumerable<TSource> source, Func<TSource, TResult> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            IComparer<TResult> cmp = Comparer<TResult>.Default;
            TResult value = default;
            if (value == null)
            {
                foreach (TSource item in source)
                {
                    TResult next = selector(item);
                    if (next != null && (value == null || cmp.Compare(next, value) > 0))
                        value = next;
                }
                return value;
            }
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                value = selector(e.Current);
                while (e.MoveNext())
                {
                    TResult next = selector(e.Current);
                    if (cmp.Compare(next, value) > 0) value = next;
                }
                return value;
            }
        }

        public static TSource MinBy<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector)
            => MinBy(source, keySelector, null);

        public static TSource MinBy<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, IComparer<TKey> comparer)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (keySelector == null) throw new ArgumentNullException(nameof(keySelector));
            IComparer<TKey> cmp = comparer ?? Comparer<TKey>.Default;
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                if (!e.MoveNext())
                {
                    if (default(TSource) == null) return default;
                    throw new InvalidOperationException("Sequence contains no elements.");
                }
                TSource minItem = e.Current;
                TKey minKey = keySelector(minItem);
                while (e.MoveNext())
                {
                    TSource item = e.Current;
                    TKey key = keySelector(item);
                    if (key != null && (minKey == null || cmp.Compare(key, minKey) < 0))
                    {
                        minItem = item;
                        minKey = key;
                    }
                }
                return minItem;
            }
        }

        public static TSource MaxBy<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector)
            => MaxBy(source, keySelector, null);

        public static TSource MaxBy<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, IComparer<TKey> comparer)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (keySelector == null) throw new ArgumentNullException(nameof(keySelector));
            IComparer<TKey> cmp = comparer ?? Comparer<TKey>.Default;
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                if (!e.MoveNext())
                {
                    if (default(TSource) == null) return default;
                    throw new InvalidOperationException("Sequence contains no elements.");
                }
                TSource maxItem = e.Current;
                TKey maxKey = keySelector(maxItem);
                while (e.MoveNext())
                {
                    TSource item = e.Current;
                    TKey key = keySelector(item);
                    if (key != null && (maxKey == null || cmp.Compare(key, maxKey) > 0))
                    {
                        maxItem = item;
                        maxKey = key;
                    }
                }
                return maxItem;
            }
        }

        /* === Numeric Sum / Average / Min / Max (int, long, float, double, decimal + Nullable) === */
        public static int Sum(this IEnumerable<int> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            int sum = 0;
            checked { foreach (int v in source) sum += v; }
            return sum;
        }

        public static int Sum<TSource>(this IEnumerable<TSource> source, Func<TSource, int> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            int sum = 0;
            checked { foreach (TSource item in source) sum += selector(item); }
            return sum;
        }

        public static int? Sum(this IEnumerable<int?> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            int sum = 0;
            checked { foreach (int? v in source) if (v.HasValue) sum += v.Value; }
            return sum;
        }

        public static int? Sum<TSource>(this IEnumerable<TSource> source, Func<TSource, int?> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            int sum = 0;
            checked { foreach (TSource item in source) { int? v = selector(item); if (v.HasValue) sum += v.Value; } }
            return sum;
        }

        public static long Sum(this IEnumerable<long> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            long sum = 0;
            checked { foreach (long v in source) sum += v; }
            return sum;
        }

        public static long Sum<TSource>(this IEnumerable<TSource> source, Func<TSource, long> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            long sum = 0;
            checked { foreach (TSource item in source) sum += selector(item); }
            return sum;
        }

        public static long? Sum(this IEnumerable<long?> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            long sum = 0;
            checked { foreach (long? v in source) if (v.HasValue) sum += v.Value; }
            return sum;
        }

        public static long? Sum<TSource>(this IEnumerable<TSource> source, Func<TSource, long?> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            long sum = 0;
            checked { foreach (TSource item in source) { long? v = selector(item); if (v.HasValue) sum += v.Value; } }
            return sum;
        }

        public static float Sum(this IEnumerable<float> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            double sum = 0;
            foreach (float v in source) sum += v;
            return (float)sum;
        }

        public static float Sum<TSource>(this IEnumerable<TSource> source, Func<TSource, float> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            double sum = 0;
            foreach (TSource item in source) sum += selector(item);
            return (float)sum;
        }

        public static float? Sum(this IEnumerable<float?> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            double sum = 0;
            foreach (float? v in source) if (v.HasValue) sum += v.Value;
            return (float)sum;
        }

        public static float? Sum<TSource>(this IEnumerable<TSource> source, Func<TSource, float?> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            double sum = 0;
            foreach (TSource item in source) { float? v = selector(item); if (v.HasValue) sum += v.Value; }
            return (float)sum;
        }

        public static double Sum(this IEnumerable<double> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            double sum = 0;
            foreach (double v in source) sum += v;
            return sum;
        }

        public static double Sum<TSource>(this IEnumerable<TSource> source, Func<TSource, double> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            double sum = 0;
            foreach (TSource item in source) sum += selector(item);
            return sum;
        }

        public static double? Sum(this IEnumerable<double?> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            double sum = 0;
            foreach (double? v in source) if (v.HasValue) sum += v.Value;
            return sum;
        }

        public static double? Sum<TSource>(this IEnumerable<TSource> source, Func<TSource, double?> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            double sum = 0;
            foreach (TSource item in source) { double? v = selector(item); if (v.HasValue) sum += v.Value; }
            return sum;
        }

        public static decimal Sum(this IEnumerable<decimal> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            decimal sum = 0m;
            foreach (decimal v in source) sum += v;
            return sum;
        }

        public static decimal Sum<TSource>(this IEnumerable<TSource> source, Func<TSource, decimal> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            decimal sum = 0m;
            foreach (TSource item in source) sum += selector(item);
            return sum;
        }

        public static decimal? Sum(this IEnumerable<decimal?> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            decimal sum = 0m;
            foreach (decimal? v in source) if (v.HasValue) sum += v.Value;
            return sum;
        }

        public static decimal? Sum<TSource>(this IEnumerable<TSource> source, Func<TSource, decimal?> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            decimal sum = 0m;
            foreach (TSource item in source) { decimal? v = selector(item); if (v.HasValue) sum += v.Value; }
            return sum;
        }

        /* === Average === */
        public static double Average(this IEnumerable<int> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            long sum = 0; long count = 0;
            foreach (int v in source) { sum += v; count++; }
            if (count == 0) throw new InvalidOperationException("Sequence contains no elements.");
            return (double)sum / count;
        }

        public static double Average<TSource>(this IEnumerable<TSource> source, Func<TSource, int> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            long sum = 0; long count = 0;
            foreach (TSource item in source) { sum += selector(item); count++; }
            if (count == 0) throw new InvalidOperationException("Sequence contains no elements.");
            return (double)sum / count;
        }

        public static double? Average(this IEnumerable<int?> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            long sum = 0; long count = 0;
            foreach (int? v in source) if (v.HasValue) { sum += v.Value; count++; }
            return count == 0 ? null : (double)sum / count;
        }

        public static double? Average<TSource>(this IEnumerable<TSource> source, Func<TSource, int?> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            long sum = 0; long count = 0;
            foreach (TSource item in source) { int? v = selector(item); if (v.HasValue) { sum += v.Value; count++; } }
            return count == 0 ? null : (double)sum / count;
        }

        public static double Average(this IEnumerable<long> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            long sum = 0; long count = 0;
            foreach (long v in source)
            {
                if ((v > 0 && sum > long.MaxValue - v) || (v < 0 && sum < long.MinValue - v))
                    throw new OverflowException();
                sum += v;
                count++;
            }
            if (count == 0) throw new InvalidOperationException("Sequence contains no elements.");
            return (double)sum / count;
        }

        public static double Average<TSource>(this IEnumerable<TSource> source, Func<TSource, long> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            long sum = 0; long count = 0;
            foreach (TSource item in source)
            {
                long v = selector(item);
                if ((v > 0 && sum > long.MaxValue - v) || (v < 0 && sum < long.MinValue - v))
                    throw new OverflowException();
                sum += v;
                count++;
            }
            if (count == 0) throw new InvalidOperationException("Sequence contains no elements.");
            return (double)sum / count;
        }

        public static double? Average(this IEnumerable<long?> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            long sum = 0; long count = 0;
            foreach (long? nv in source)
            {
                if (nv.HasValue)
                {
                    long v = nv.Value;
                    if ((v > 0 && sum > long.MaxValue - v) || (v < 0 && sum < long.MinValue - v))
                        throw new OverflowException();
                    sum += v;
                    count++;
                }
            }
            return count == 0 ? null : (double)sum / count;
        }

        public static double? Average<TSource>(this IEnumerable<TSource> source, Func<TSource, long?> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            long sum = 0; long count = 0;
            foreach (TSource item in source)
            {
                long? nv = selector(item);
                if (nv.HasValue)
                {
                    long v = nv.Value;
                    if ((v > 0 && sum > long.MaxValue - v) || (v < 0 && sum < long.MinValue - v))
                        throw new OverflowException();
                    sum += v;
                    count++;
                }
            }
            return count == 0 ? null : (double)sum / count;
        }

        public static float Average(this IEnumerable<float> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            double sum = 0; long count = 0;
            foreach (float v in source) { sum += v; count++; }
            if (count == 0) throw new InvalidOperationException("Sequence contains no elements.");
            return (float)(sum / count);
        }

        public static float Average<TSource>(this IEnumerable<TSource> source, Func<TSource, float> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            double sum = 0; long count = 0;
            foreach (TSource item in source) { sum += selector(item); count++; }
            if (count == 0) throw new InvalidOperationException("Sequence contains no elements.");
            return (float)(sum / count);
        }

        public static float? Average(this IEnumerable<float?> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            double sum = 0; long count = 0;
            foreach (float? v in source) if (v.HasValue) { sum += v.Value; count++; }
            return count == 0 ? null : (float)(sum / count);
        }

        public static float? Average<TSource>(this IEnumerable<TSource> source, Func<TSource, float?> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            double sum = 0; long count = 0;
            foreach (TSource item in source) { float? v = selector(item); if (v.HasValue) { sum += v.Value; count++; } }
            return count == 0 ? null : (float)(sum / count);
        }

        public static double Average(this IEnumerable<double> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            double sum = 0; long count = 0;
            foreach (double v in source) { sum += v; count++; }
            if (count == 0) throw new InvalidOperationException("Sequence contains no elements.");
            return sum / count;
        }

        public static double Average<TSource>(this IEnumerable<TSource> source, Func<TSource, double> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            double sum = 0; long count = 0;
            foreach (TSource item in source) { sum += selector(item); count++; }
            if (count == 0) throw new InvalidOperationException("Sequence contains no elements.");
            return sum / count;
        }

        public static double? Average(this IEnumerable<double?> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            double sum = 0; long count = 0;
            foreach (double? v in source) if (v.HasValue) { sum += v.Value; count++; }
            return count == 0 ? null : sum / count;
        }

        public static double? Average<TSource>(this IEnumerable<TSource> source, Func<TSource, double?> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            double sum = 0; long count = 0;
            foreach (TSource item in source) { double? v = selector(item); if (v.HasValue) { sum += v.Value; count++; } }
            return count == 0 ? null : sum / count;
        }

        public static decimal Average(this IEnumerable<decimal> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            decimal sum = 0m; long count = 0;
            foreach (decimal v in source) { sum += v; count++; }
            if (count == 0) throw new InvalidOperationException("Sequence contains no elements.");
            return sum / count;
        }

        public static decimal Average<TSource>(this IEnumerable<TSource> source, Func<TSource, decimal> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            decimal sum = 0m; long count = 0;
            foreach (TSource item in source) { sum += selector(item); count++; }
            if (count == 0) throw new InvalidOperationException("Sequence contains no elements.");
            return sum / count;
        }

        public static decimal? Average(this IEnumerable<decimal?> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            decimal sum = 0m; long count = 0;
            foreach (decimal? v in source) if (v.HasValue) { sum += v.Value; count++; }
            return count == 0 ? null : sum / count;
        }

        public static decimal? Average<TSource>(this IEnumerable<TSource> source, Func<TSource, decimal?> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            decimal sum = 0m; long count = 0;
            foreach (TSource item in source) { decimal? v = selector(item); if (v.HasValue) { sum += v.Value; count++; } }
            return count == 0 ? null : sum / count;
        }

        /* === Typed Min / Max === */
        public static int Min(this IEnumerable<int> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            using (IEnumerator<int> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                int m = e.Current;
                while (e.MoveNext()) if (e.Current < m) m = e.Current;
                return m;
            }
        }

        public static int Min<TSource>(this IEnumerable<TSource> source, Func<TSource, int> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                int m = selector(e.Current);
                while (e.MoveNext()) { int v = selector(e.Current); if (v < m) m = v; }
                return m;
            }
        }

        public static int? Min(this IEnumerable<int?> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            int? m = null;
            foreach (int? v in source) if (v.HasValue && (!m.HasValue || v.Value < m.Value)) m = v;
            return m;
        }

        public static int? Min<TSource>(this IEnumerable<TSource> source, Func<TSource, int?> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            int? m = null;
            foreach (TSource item in source) { int? v = selector(item); if (v.HasValue && (!m.HasValue || v.Value < m.Value)) m = v; }
            return m;
        }

        public static long Min(this IEnumerable<long> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            using (IEnumerator<long> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                long m = e.Current;
                while (e.MoveNext()) if (e.Current < m) m = e.Current;
                return m;
            }
        }

        public static long Min<TSource>(this IEnumerable<TSource> source, Func<TSource, long> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                long m = selector(e.Current);
                while (e.MoveNext()) { long v = selector(e.Current); if (v < m) m = v; }
                return m;
            }
        }

        public static long? Min(this IEnumerable<long?> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            long? m = null;
            foreach (long? v in source) if (v.HasValue && (!m.HasValue || v.Value < m.Value)) m = v;
            return m;
        }

        public static long? Min<TSource>(this IEnumerable<TSource> source, Func<TSource, long?> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            long? m = null;
            foreach (TSource item in source) { long? v = selector(item); if (v.HasValue && (!m.HasValue || v.Value < m.Value)) m = v; }
            return m;
        }

        public static float Min(this IEnumerable<float> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            using (IEnumerator<float> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                float m = e.Current;
                while (e.MoveNext()) { float v = e.Current; if (v < m || float.IsNaN(v)) m = v; }
                return m;
            }
        }

        public static float Min<TSource>(this IEnumerable<TSource> source, Func<TSource, float> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                float m = selector(e.Current);
                while (e.MoveNext()) { float v = selector(e.Current); if (v < m || float.IsNaN(v)) m = v; }
                return m;
            }
        }

        public static float? Min(this IEnumerable<float?> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            float? m = null;
            foreach (float? v in source) if (v.HasValue && (!m.HasValue || v.Value < m.Value || float.IsNaN(v.Value))) m = v;
            return m;
        }

        public static float? Min<TSource>(this IEnumerable<TSource> source, Func<TSource, float?> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            float? m = null;
            foreach (TSource item in source) { float? v = selector(item); if (v.HasValue && (!m.HasValue || v.Value < m.Value || float.IsNaN(v.Value))) m = v; }
            return m;
        }

        public static double Min(this IEnumerable<double> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            using (IEnumerator<double> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                double m = e.Current;
                while (e.MoveNext()) { double v = e.Current; if (v < m || double.IsNaN(v)) m = v; }
                return m;
            }
        }

        public static double Min<TSource>(this IEnumerable<TSource> source, Func<TSource, double> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                double m = selector(e.Current);
                while (e.MoveNext()) { double v = selector(e.Current); if (v < m || double.IsNaN(v)) m = v; }
                return m;
            }
        }

        public static double? Min(this IEnumerable<double?> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            double? m = null;
            foreach (double? v in source) if (v.HasValue && (!m.HasValue || v.Value < m.Value || double.IsNaN(v.Value))) m = v;
            return m;
        }

        public static double? Min<TSource>(this IEnumerable<TSource> source, Func<TSource, double?> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            double? m = null;
            foreach (TSource item in source) { double? v = selector(item); if (v.HasValue && (!m.HasValue || v.Value < m.Value || double.IsNaN(v.Value))) m = v; }
            return m;
        }

        public static decimal Min(this IEnumerable<decimal> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            using (IEnumerator<decimal> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                decimal m = e.Current;
                while (e.MoveNext()) if (e.Current < m) m = e.Current;
                return m;
            }
        }

        public static decimal Min<TSource>(this IEnumerable<TSource> source, Func<TSource, decimal> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                decimal m = selector(e.Current);
                while (e.MoveNext()) { decimal v = selector(e.Current); if (v < m) m = v; }
                return m;
            }
        }

        public static decimal? Min(this IEnumerable<decimal?> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            decimal? m = null;
            foreach (decimal? v in source) if (v.HasValue && (!m.HasValue || v.Value < m.Value)) m = v;
            return m;
        }

        public static decimal? Min<TSource>(this IEnumerable<TSource> source, Func<TSource, decimal?> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            decimal? m = null;
            foreach (TSource item in source) { decimal? v = selector(item); if (v.HasValue && (!m.HasValue || v.Value < m.Value)) m = v; }
            return m;
        }

        public static int Max(this IEnumerable<int> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            using (IEnumerator<int> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                int m = e.Current;
                while (e.MoveNext()) if (e.Current > m) m = e.Current;
                return m;
            }
        }

        public static int Max<TSource>(this IEnumerable<TSource> source, Func<TSource, int> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                int m = selector(e.Current);
                while (e.MoveNext()) { int v = selector(e.Current); if (v > m) m = v; }
                return m;
            }
        }

        public static int? Max(this IEnumerable<int?> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            int? m = null;
            foreach (int? v in source) if (v.HasValue && (!m.HasValue || v.Value > m.Value)) m = v;
            return m;
        }

        public static int? Max<TSource>(this IEnumerable<TSource> source, Func<TSource, int?> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            int? m = null;
            foreach (TSource item in source) { int? v = selector(item); if (v.HasValue && (!m.HasValue || v.Value > m.Value)) m = v; }
            return m;
        }

        public static long Max(this IEnumerable<long> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            using (IEnumerator<long> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                long m = e.Current;
                while (e.MoveNext()) if (e.Current > m) m = e.Current;
                return m;
            }
        }

        public static long Max<TSource>(this IEnumerable<TSource> source, Func<TSource, long> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                long m = selector(e.Current);
                while (e.MoveNext()) { long v = selector(e.Current); if (v > m) m = v; }
                return m;
            }
        }

        public static long? Max(this IEnumerable<long?> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            long? m = null;
            foreach (long? v in source) if (v.HasValue && (!m.HasValue || v.Value > m.Value)) m = v;
            return m;
        }

        public static long? Max<TSource>(this IEnumerable<TSource> source, Func<TSource, long?> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            long? m = null;
            foreach (TSource item in source) { long? v = selector(item); if (v.HasValue && (!m.HasValue || v.Value > m.Value)) m = v; }
            return m;
        }

        public static float Max(this IEnumerable<float> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            using (IEnumerator<float> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                float m = e.Current;
                while (e.MoveNext()) { float v = e.Current; if (v > m || float.IsNaN(v)) m = v; }
                return m;
            }
        }

        public static float Max<TSource>(this IEnumerable<TSource> source, Func<TSource, float> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                float m = selector(e.Current);
                while (e.MoveNext()) { float v = selector(e.Current); if (v > m || float.IsNaN(v)) m = v; }
                return m;
            }
        }

        public static float? Max(this IEnumerable<float?> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            float? m = null;
            foreach (float? v in source) if (v.HasValue && (!m.HasValue || v.Value > m.Value || float.IsNaN(v.Value))) m = v;
            return m;
        }

        public static float? Max<TSource>(this IEnumerable<TSource> source, Func<TSource, float?> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            float? m = null;
            foreach (TSource item in source) { float? v = selector(item); if (v.HasValue && (!m.HasValue || v.Value > m.Value || float.IsNaN(v.Value))) m = v; }
            return m;
        }

        public static double Max(this IEnumerable<double> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            using (IEnumerator<double> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                double m = e.Current;
                while (e.MoveNext()) { double v = e.Current; if (v > m || double.IsNaN(v)) m = v; }
                return m;
            }
        }

        public static double Max<TSource>(this IEnumerable<TSource> source, Func<TSource, double> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                double m = selector(e.Current);
                while (e.MoveNext()) { double v = selector(e.Current); if (v > m || double.IsNaN(v)) m = v; }
                return m;
            }
        }

        public static double? Max(this IEnumerable<double?> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            double? m = null;
            foreach (double? v in source) if (v.HasValue && (!m.HasValue || v.Value > m.Value || double.IsNaN(v.Value))) m = v;
            return m;
        }

        public static double? Max<TSource>(this IEnumerable<TSource> source, Func<TSource, double?> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            double? m = null;
            foreach (TSource item in source) { double? v = selector(item); if (v.HasValue && (!m.HasValue || v.Value > m.Value || double.IsNaN(v.Value))) m = v; }
            return m;
        }

        public static decimal Max(this IEnumerable<decimal> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            using (IEnumerator<decimal> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                decimal m = e.Current;
                while (e.MoveNext()) if (e.Current > m) m = e.Current;
                return m;
            }
        }

        public static decimal Max<TSource>(this IEnumerable<TSource> source, Func<TSource, decimal> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            using (IEnumerator<TSource> e = source.GetEnumerator())
            {
                if (!e.MoveNext()) throw new InvalidOperationException("Sequence contains no elements.");
                decimal m = selector(e.Current);
                while (e.MoveNext()) { decimal v = selector(e.Current); if (v > m) m = v; }
                return m;
            }
        }

        public static decimal? Max(this IEnumerable<decimal?> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            decimal? m = null;
            foreach (decimal? v in source) if (v.HasValue && (!m.HasValue || v.Value > m.Value)) m = v;
            return m;
        }

        public static decimal? Max<TSource>(this IEnumerable<TSource> source, Func<TSource, decimal?> selector)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            decimal? m = null;
            foreach (TSource item in source) { decimal? v = selector(item); if (v.HasValue && (!m.HasValue || v.Value > m.Value)) m = v; }
            return m;
        }
    }
}
