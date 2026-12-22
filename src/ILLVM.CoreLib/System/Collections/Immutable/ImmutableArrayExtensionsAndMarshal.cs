using System.Collections.Generic;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace System.Linq
{
    public static class ImmutableArrayExtensions
    {
        public static IEnumerable<TResult> Select<T, TResult>(this ImmutableArray<T> immutableArray, Func<T, TResult> selector)
        {
            if (selector == null) throw new ArgumentNullException("selector");
            int len = immutableArray.Length;
            var result = new List<TResult>(len);
            for (int i = 0; i < len; i++) result.Add(selector(immutableArray[i]));
            return result;
        }

        public static IEnumerable<TResult> SelectMany<TSource, TCollection, TResult>(
            this ImmutableArray<TSource> immutableArray,
            Func<TSource, IEnumerable<TCollection>> collectionSelector,
            Func<TSource, TCollection, TResult> resultSelector)
        {
            if (collectionSelector == null) throw new ArgumentNullException("collectionSelector");
            if (resultSelector == null) throw new ArgumentNullException("resultSelector");
            var result = new List<TResult>();
            for (int i = 0; i < immutableArray.Length; i++)
            {
                TSource item = immutableArray[i];
                IEnumerable<TCollection> col = collectionSelector(item);
                if (col == null) continue;
                using var e = col.GetEnumerator();
                while (e.MoveNext()) result.Add(resultSelector(item, e.Current));
            }
            return result;
        }

        public static IEnumerable<T> Where<T>(this ImmutableArray<T> immutableArray, Func<T, bool> predicate)
        {
            if (predicate == null) throw new ArgumentNullException("predicate");
            int len = immutableArray.Length;
            var result = new List<T>();
            for (int i = 0; i < len; i++)
            {
                T item = immutableArray[i];
                if (predicate(item)) result.Add(item);
            }
            return result;
        }

        public static bool Any<T>(this ImmutableArray<T> immutableArray) => immutableArray.Length > 0;
        public static bool Any<T>(this ImmutableArray<T>.Builder builder)
        {
            if (builder == null) throw new ArgumentNullException("builder");
            return builder.Count > 0;
        }

        public static bool Any<T>(this ImmutableArray<T> immutableArray, Func<T, bool> predicate)
        {
            if (predicate == null) throw new ArgumentNullException("predicate");
            for (int i = 0; i < immutableArray.Length; i++)
                if (predicate(immutableArray[i])) return true;
            return false;
        }

        public static bool All<T>(this ImmutableArray<T> immutableArray, Func<T, bool> predicate)
        {
            if (predicate == null) throw new ArgumentNullException("predicate");
            for (int i = 0; i < immutableArray.Length; i++)
                if (!predicate(immutableArray[i])) return false;
            return true;
        }

        public static T First<T>(this ImmutableArray<T> immutableArray)
        {
            if (immutableArray.Length == 0) throw new InvalidOperationException("Sequence contains no elements.");
            return immutableArray[0];
        }

        public static T First<T>(this ImmutableArray<T>.Builder builder)
        {
            if (builder == null) throw new ArgumentNullException("builder");
            if (builder.Count == 0) throw new InvalidOperationException("Sequence contains no elements.");
            return builder[0];
        }

        public static T First<T>(this ImmutableArray<T> immutableArray, Func<T, bool> predicate)
        {
            if (predicate == null) throw new ArgumentNullException("predicate");
            for (int i = 0; i < immutableArray.Length; i++)
                if (predicate(immutableArray[i])) return immutableArray[i];
            throw new InvalidOperationException("Sequence contains no matching element.");
        }

        public static T FirstOrDefault<T>(this ImmutableArray<T> immutableArray) => immutableArray.Length > 0 ? immutableArray[0] : default;

        public static T FirstOrDefault<T>(this ImmutableArray<T>.Builder builder)
        {
            if (builder == null) throw new ArgumentNullException("builder");
            return builder.Count > 0 ? builder[0] : default;
        }

        public static T FirstOrDefault<T>(this ImmutableArray<T> immutableArray, Func<T, bool> predicate)
        {
            if (predicate == null) throw new ArgumentNullException("predicate");
            for (int i = 0; i < immutableArray.Length; i++)
                if (predicate(immutableArray[i])) return immutableArray[i];
            return default;
        }

        public static T Last<T>(this ImmutableArray<T> immutableArray)
        {
            if (immutableArray.Length == 0) throw new InvalidOperationException("Sequence contains no elements.");
            return immutableArray[immutableArray.Length - 1];
        }

        public static T Last<T>(this ImmutableArray<T>.Builder builder)
        {
            if (builder == null) throw new ArgumentNullException("builder");
            if (builder.Count == 0) throw new InvalidOperationException("Sequence contains no elements.");
            return builder[builder.Count - 1];
        }

        public static T Last<T>(this ImmutableArray<T> immutableArray, Func<T, bool> predicate)
        {
            if (predicate == null) throw new ArgumentNullException("predicate");
            for (int i = immutableArray.Length - 1; i >= 0; i--)
                if (predicate(immutableArray[i])) return immutableArray[i];
            throw new InvalidOperationException("Sequence contains no matching element.");
        }

        public static T LastOrDefault<T>(this ImmutableArray<T> immutableArray)
            => immutableArray.Length > 0 ? immutableArray[immutableArray.Length - 1] : default;

        public static T LastOrDefault<T>(this ImmutableArray<T>.Builder builder)
        {
            if (builder == null) throw new ArgumentNullException("builder");
            return builder.Count > 0 ? builder[builder.Count - 1] : default;
        }

        public static T LastOrDefault<T>(this ImmutableArray<T> immutableArray, Func<T, bool> predicate)
        {
            if (predicate == null) throw new ArgumentNullException("predicate");
            for (int i = immutableArray.Length - 1; i >= 0; i--)
                if (predicate(immutableArray[i])) return immutableArray[i];
            return default;
        }

        public static T Single<T>(this ImmutableArray<T> immutableArray)
        {
            if (immutableArray.Length != 1) throw new InvalidOperationException("Sequence does not contain exactly one element.");
            return immutableArray[0];
        }

        public static T Single<T>(this ImmutableArray<T> immutableArray, Func<T, bool> predicate)
        {
            if (predicate == null) throw new ArgumentNullException("predicate");
            bool found = false;
            T value = default;
            for (int i = 0; i < immutableArray.Length; i++)
            {
                if (predicate(immutableArray[i]))
                {
                    if (found) throw new InvalidOperationException("Sequence contains more than one matching element.");
                    found = true;
                    value = immutableArray[i];
                }
            }
            if (!found) throw new InvalidOperationException("Sequence contains no matching element.");
            return value;
        }

        public static T SingleOrDefault<T>(this ImmutableArray<T> immutableArray)
        {
            if (immutableArray.Length == 0) return default;
            if (immutableArray.Length > 1) throw new InvalidOperationException("Sequence contains more than one element.");
            return immutableArray[0];
        }

        public static T SingleOrDefault<T>(this ImmutableArray<T> immutableArray, Func<T, bool> predicate)
        {
            if (predicate == null) throw new ArgumentNullException("predicate");
            bool found = false;
            T value = default;
            for (int i = 0; i < immutableArray.Length; i++)
            {
                if (predicate(immutableArray[i]))
                {
                    if (found) throw new InvalidOperationException("Sequence contains more than one matching element.");
                    found = true;
                    value = immutableArray[i];
                }
            }
            return value;
        }

        public static T ElementAt<T>(this ImmutableArray<T> immutableArray, int index)
        {
            if ((uint)index >= (uint)immutableArray.Length) throw new ArgumentOutOfRangeException("index");
            return immutableArray[index];
        }

        public static T ElementAtOrDefault<T>(this ImmutableArray<T> immutableArray, int index)
            => (uint)index < (uint)immutableArray.Length ? immutableArray[index] : default;

        public static T Aggregate<T>(this ImmutableArray<T> immutableArray, Func<T, T, T> func)
        {
            if (func == null) throw new ArgumentNullException("func");
            if (immutableArray.Length == 0) throw new InvalidOperationException("Sequence contains no elements.");
            T result = immutableArray[0];
            for (int i = 1; i < immutableArray.Length; i++) result = func(result, immutableArray[i]);
            return result;
        }

        public static TAccumulate Aggregate<TAccumulate, T>(this ImmutableArray<T> immutableArray, TAccumulate seed, Func<TAccumulate, T, TAccumulate> func)
        {
            if (func == null) throw new ArgumentNullException("func");
            TAccumulate result = seed;
            for (int i = 0; i < immutableArray.Length; i++) result = func(result, immutableArray[i]);
            return result;
        }

        public static TResult Aggregate<TAccumulate, TResult, T>(this ImmutableArray<T> immutableArray, TAccumulate seed, Func<TAccumulate, T, TAccumulate> func, Func<TAccumulate, TResult> resultSelector)
        {
            if (func == null) throw new ArgumentNullException("func");
            if (resultSelector == null) throw new ArgumentNullException("resultSelector");
            TAccumulate result = seed;
            for (int i = 0; i < immutableArray.Length; i++) result = func(result, immutableArray[i]);
            return resultSelector(result);
        }

        public static Dictionary<TKey, T> ToDictionary<TKey, T>(this ImmutableArray<T> immutableArray, Func<T, TKey> keySelector)
            => ToDictionary(immutableArray, keySelector, null);

        public static Dictionary<TKey, T> ToDictionary<TKey, T>(this ImmutableArray<T> immutableArray, Func<T, TKey> keySelector, IEqualityComparer<TKey> comparer)
        {
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            var dict = new Dictionary<TKey, T>(immutableArray.Length, comparer);
            for (int i = 0; i < immutableArray.Length; i++)
                dict.Add(keySelector(immutableArray[i]), immutableArray[i]);
            return dict;
        }

        public static Dictionary<TKey, TElement> ToDictionary<TKey, TElement, T>(this ImmutableArray<T> immutableArray, Func<T, TKey> keySelector, Func<T, TElement> elementSelector)
            => ToDictionary(immutableArray, keySelector, elementSelector, null);

        public static Dictionary<TKey, TElement> ToDictionary<TKey, TElement, T>(this ImmutableArray<T> immutableArray, Func<T, TKey> keySelector, Func<T, TElement> elementSelector, IEqualityComparer<TKey> comparer)
        {
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            if (elementSelector == null) throw new ArgumentNullException("elementSelector");
            var dict = new Dictionary<TKey, TElement>(immutableArray.Length, comparer);
            for (int i = 0; i < immutableArray.Length; i++)
                dict.Add(keySelector(immutableArray[i]), elementSelector(immutableArray[i]));
            return dict;
        }

        public static T[] ToArray<T>(this ImmutableArray<T> immutableArray) => immutableArray.ToArray();

        public static bool SequenceEqual<TDerived, TBase>(this ImmutableArray<TBase> immutableArray, ImmutableArray<TDerived> items, IEqualityComparer<TBase> comparer = null) where TDerived : TBase
        {
            if (immutableArray.Length != items.Length) return false;
            for (int i = 0; i < immutableArray.Length; i++)
            {
                bool eq = comparer != null
                    ? comparer.Equals(immutableArray[i], items[i])
                    : CompilerIntrinsics.GenericEquals(immutableArray[i], (TBase)items[i]);
                if (!eq) return false;
            }
            return true;
        }

        public static bool SequenceEqual<TDerived, TBase>(this ImmutableArray<TBase> immutableArray, IEnumerable<TDerived> items, IEqualityComparer<TBase> comparer = null) where TDerived : TBase
        {
            if (items == null) throw new ArgumentNullException("items");
            using var e = items.GetEnumerator();
            int i = 0;
            int len = immutableArray.Length;
            while (e.MoveNext())
            {
                if (i >= len) return false;
                bool eq = comparer != null
                    ? comparer.Equals(immutableArray[i], e.Current)
                    : CompilerIntrinsics.GenericEquals(immutableArray[i], (TBase)e.Current);
                if (!eq) return false;
                i++;
            }
            return i == len;
        }

        public static bool SequenceEqual<TDerived, TBase>(this ImmutableArray<TBase> immutableArray, ImmutableArray<TDerived> items, Func<TBase, TBase, bool> predicate) where TDerived : TBase
        {
            if (predicate == null) throw new ArgumentNullException("predicate");
            if (immutableArray.Length != items.Length) return false;
            for (int i = 0; i < immutableArray.Length; i++)
                if (!predicate(immutableArray[i], items[i])) return false;
            return true;
        }
    }
}

namespace System.Runtime.InteropServices
{
    public static class ImmutableCollectionsMarshal
    {
        public static ImmutableArray<T> AsImmutableArray<T>(T[] array) => new ImmutableArray<T>(array);
        public static T[] AsArray<T>(ImmutableArray<T> array) => array._array;
        public static Memory<T> AsMemory<T>(ImmutableArray<T> array) => array._array == null ? Memory<T>.Empty : new Memory<T>(array._array);
    }
}
