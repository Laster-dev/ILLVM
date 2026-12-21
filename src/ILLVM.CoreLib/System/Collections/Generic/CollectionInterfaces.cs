using System.Runtime.CompilerServices;

namespace System.Collections.Generic
{
    public class KeyNotFoundException : Exception
    {
        public KeyNotFoundException() : base("The given key was not present in the dictionary.") { }
        public KeyNotFoundException(string message) : base(message) { }
    }

    public interface ICollection<T> : IEnumerable<T>
    {
        int Count { get; }
        bool IsReadOnly { get; }
        void Add(T item);
        void Clear();
        bool Contains(T item);
        void CopyTo(T[] array, int arrayIndex);
        bool Remove(T item);
    }

    public interface IList<T> : ICollection<T>
    {
        T this[int index] { get; set; }
        int IndexOf(T item);
        void Insert(int index, T item);
        void RemoveAt(int index);
    }

    public interface IReadOnlyCollection<out T> : IEnumerable<T>
    {
        int Count { get; }
    }

    public interface IReadOnlyList<out T> : IReadOnlyCollection<T>
    {
        T this[int index] { get; }
    }

    public interface IDictionary<TKey, TValue> : ICollection<KeyValuePair<TKey, TValue>>
    {
        TValue this[TKey key] { get; set; }
        ICollection<TKey> Keys { get; }
        ICollection<TValue> Values { get; }
        bool ContainsKey(TKey key);
        void Add(TKey key, TValue value);
        bool Remove(TKey key);
        bool TryGetValue(TKey key, out TValue value);
    }

    public interface IReadOnlyDictionary<TKey, TValue> : IReadOnlyCollection<KeyValuePair<TKey, TValue>>
    {
        bool ContainsKey(TKey key);
        bool TryGetValue(TKey key, out TValue value);
        TValue this[TKey key] { get; }
        IEnumerable<TKey> Keys { get; }
        IEnumerable<TValue> Values { get; }
    }

    public interface ISet<T> : ICollection<T>
    {
        new bool Add(T item);
    }

    public interface IReadOnlySet<T> : IReadOnlyCollection<T>
    {
        bool Contains(T item);
    }

    public interface IComparer<in T>
    {
        int Compare(T x, T y);
    }

    public interface IEqualityComparer<in T>
    {
        bool Equals(T x, T y);
        int GetHashCode(T obj);
    }

    public static class CollectionExtensions
    {
        public static TValue GetValueOrDefault<TKey, TValue>(this IReadOnlyDictionary<TKey, TValue> dictionary, TKey key)
            => GetValueOrDefault(dictionary, key, default(TValue));

        public static TValue GetValueOrDefault<TKey, TValue>(this IReadOnlyDictionary<TKey, TValue> dictionary, TKey key, TValue defaultValue)
        {
            if (dictionary == null) throw new ArgumentNullException("dictionary");
            return dictionary.TryGetValue(key, out TValue value) ? value : defaultValue;
        }
    }

    /// <summary>提供 IComparer&lt;T&gt; 泛型接口实现的基类（编译期单态化，零装箱）。</summary>
    public abstract class Comparer<T> : IComparer<T>
    {
        private static Comparer<T> s_default;

        public static Comparer<T> Default
        {
            get
            {
                if (s_default == null) s_default = new DefaultComparer();
                return s_default;
            }
        }

        public static Comparer<T> Create(Comparison<T> comparison)
        {
            if (comparison == null) throw new ArgumentNullException("comparison");
            return new ComparisonComparer(comparison);
        }

        public abstract int Compare(T x, T y);

        private sealed class DefaultComparer : Comparer<T>
        {
            public override int Compare(T x, T y) => CompilerIntrinsics.GenericCompare(x, y);
        }

        private sealed class ComparisonComparer : Comparer<T>
        {
            private readonly Comparison<T> _comparison;
            public ComparisonComparer(Comparison<T> comparison) { _comparison = comparison; }
            public override int Compare(T x, T y) => _comparison(x, y);
        }
    }

    /// <summary>提供 IEqualityComparer&lt;T&gt; 泛型接口实现的基类（编译期单态化，零装箱）。</summary>
    public abstract class EqualityComparer<T> : IEqualityComparer<T>
    {
        private static EqualityComparer<T> s_default;

        public static EqualityComparer<T> Default
        {
            get
            {
                if (s_default == null) s_default = new DefaultEqualityComparer();
                return s_default;
            }
        }

        public abstract bool Equals(T x, T y);
        public abstract int GetHashCode(T obj);

        private sealed class DefaultEqualityComparer : EqualityComparer<T>
        {
            public override bool Equals(T x, T y) => CompilerIntrinsics.GenericEquals(x, y);
            public override int GetHashCode(T obj) => CompilerIntrinsics.GenericGetHashCode(obj);
        }
    }
}
