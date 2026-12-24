using System.Runtime.CompilerServices;

namespace System.Collections.Generic
{
    public class KeyNotFoundException : Exception
    {
        public KeyNotFoundException() : base("The given key was not present in the dictionary.") { }
        public KeyNotFoundException(string message) : base(message) { }
        public KeyNotFoundException(string message, Exception innerException) : base(message, innerException) { }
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
        void ExceptWith(IEnumerable<T> other);
        void IntersectWith(IEnumerable<T> other);
        bool IsProperSubsetOf(IEnumerable<T> other);
        bool IsProperSupersetOf(IEnumerable<T> other);
        bool IsSubsetOf(IEnumerable<T> other);
        bool IsSupersetOf(IEnumerable<T> other);
        bool Overlaps(IEnumerable<T> other);
        void SymmetricExceptWith(IEnumerable<T> other);
        bool SetEquals(IEnumerable<T> other);
        void UnionWith(IEnumerable<T> other);
    }

    public interface IReadOnlySet<T> : IReadOnlyCollection<T>
    {
        bool Contains(T item);
        bool IsProperSubsetOf(IEnumerable<T> other);
        bool IsProperSupersetOf(IEnumerable<T> other);
        bool IsSubsetOf(IEnumerable<T> other);
        bool IsSupersetOf(IEnumerable<T> other);
        bool Overlaps(IEnumerable<T> other);
        bool SetEquals(IEnumerable<T> other);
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

        public static bool TryAdd<TKey, TValue>(this IDictionary<TKey, TValue> dictionary, TKey key, TValue value)
        {
            if (dictionary == null) throw new ArgumentNullException("dictionary");
            if (dictionary.ContainsKey(key)) return false;
            dictionary.Add(key, value);
            return true;
        }

        public static bool Remove<TKey, TValue>(this IDictionary<TKey, TValue> dictionary, TKey key, out TValue value)
        {
            if (dictionary == null) throw new ArgumentNullException("dictionary");
            if (dictionary.TryGetValue(key, out value))
            {
                dictionary.Remove(key);
                return true;
            }
            value = default(TValue);
            return false;
        }

        public static ObjectModel.ReadOnlyDictionary<TKey, TValue> AsReadOnly<TKey, TValue>(this IDictionary<TKey, TValue> dictionary)
        {
            if (dictionary == null) throw new ArgumentNullException(nameof(dictionary));
            return new ObjectModel.ReadOnlyDictionary<TKey, TValue>(dictionary);
        }

        public static ObjectModel.ReadOnlyCollection<T> AsReadOnly<T>(this IList<T> list)
        {
            if (list == null) throw new ArgumentNullException("list");
            var arr = new T[list.Count];
            list.CopyTo(arr, 0);
            return new ObjectModel.ReadOnlyCollection<T>(arr);
        }

        public static ObjectModel.ReadOnlySet<T> AsReadOnly<T>(this ISet<T> set)
        {
            if (set == null) throw new ArgumentNullException(nameof(set));
            return new ObjectModel.ReadOnlySet<T>(set);
        }

        public static void AddRange<T>(this List<T> list, ReadOnlySpan<T> source)
        {
            if (list == null) throw new ArgumentNullException("list");
            for (int i = 0; i < source.Length; i++) list.Add(source[i]);
        }

        public static void InsertRange<T>(this List<T> list, int index, ReadOnlySpan<T> source)
        {
            if (list == null) throw new ArgumentNullException(nameof(list));
            if ((uint)index > (uint)list.Count) throw new ArgumentOutOfRangeException(nameof(index));
            for (int i = 0; i < source.Length; i++) list.Insert(index + i, source[i]);
        }

        public static void CopyTo<T>(this List<T> list, Span<T> destination)
        {
            if (list == null) throw new ArgumentNullException("list");
            if (destination.Length < list.Count) throw new ArgumentException("Destination span is too short.", "destination");
            for (int i = 0; i < list.Count; i++) destination[i] = list[i];
        }
    }

    /// <summary>提供 IComparer&lt;T&gt; 泛型接口实现的基类（编译期单态化，零装箱）。</summary>
    public abstract class Comparer<T> : IComparer<T>, System.Collections.IComparer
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

        int System.Collections.IComparer.Compare(object x, object y)
        {
            if (x == null) return y == null ? 0 : -1;
            if (y == null) return 1;
            if (x is T tx && y is T ty) return Compare(tx, ty);
            throw new ArgumentException("Object must be of type " + typeof(T).FullName + ".");
        }

        private sealed class DefaultComparer : Comparer<T>
        {
            public override int Compare(T x, T y) => CompilerIntrinsics.GenericCompare(x, y);
            public override bool Equals(object obj) => obj is DefaultComparer;
            public override int GetHashCode() => typeof(DefaultComparer).GetHashCode();
        }

        private sealed class ComparisonComparer : Comparer<T>
        {
            private readonly Comparison<T> _comparison;
            public ComparisonComparer(Comparison<T> comparison) { _comparison = comparison; }
            public override int Compare(T x, T y) => _comparison(x, y);
        }
    }

    /// <summary>提供 IEqualityComparer&lt;T&gt; 泛型接口实现的基类（编译期单态化，零装箱）。</summary>
    public abstract class EqualityComparer<T> : IEqualityComparer<T>, System.Collections.IEqualityComparer
    {
        private static EqualityComparer<T> s_default;

        public static EqualityComparer<T> Default
        {
            get
            {
                if (s_default == null)
                {
                    if (typeof(T) == typeof(string))
                        s_default = (EqualityComparer<T>)(object)new StringEqualityComparer();
                    else
                        s_default = new DefaultEqualityComparer();
                }
                return s_default;
            }
        }

        public abstract bool Equals(T x, T y);
        public abstract int GetHashCode(T obj);

        bool System.Collections.IEqualityComparer.Equals(object x, object y)
        {
            if (x == y) return true;
            if (x == null || y == null) return false;
            if (x is T tx && y is T ty) return Equals(tx, ty);
            throw new ArgumentException("Object must be of type " + typeof(T).FullName + ".");
        }

        int System.Collections.IEqualityComparer.GetHashCode(object obj)
        {
            if (obj == null) return 0;
            if (obj is T t) return GetHashCode(t);
            throw new ArgumentException("Object must be of type " + typeof(T).FullName + ".");
        }

        public static EqualityComparer<T> Create(Func<T, T, bool> equals, Func<T, int> getHashCode = null)
        {
            if (equals == null) throw new ArgumentNullException(nameof(equals));
            return new DelegateEqualityComparer(equals, getHashCode);
        }

        public static EqualityComparer<T> Create<TKey>(Func<T, TKey> keySelector, IEqualityComparer<TKey> keyComparer = null)
        {
            if (keySelector == null) throw new ArgumentNullException(nameof(keySelector));
            keyComparer ??= EqualityComparer<TKey>.Default;
            return new KeySelectorEqualityComparer<TKey>(keySelector, keyComparer);
        }

        private sealed class DefaultEqualityComparer : EqualityComparer<T>
        {
            public override bool Equals(T x, T y) => CompilerIntrinsics.GenericEquals(x, y);
            public override int GetHashCode(T obj) => CompilerIntrinsics.GenericGetHashCode(obj);
            public override bool Equals(object obj) => obj is DefaultEqualityComparer;
            public override int GetHashCode() => typeof(DefaultEqualityComparer).GetHashCode();
        }

        private sealed class DelegateEqualityComparer : EqualityComparer<T>
        {
            private readonly Func<T, T, bool> _equals;
            private readonly Func<T, int> _getHashCode;

            public DelegateEqualityComparer(Func<T, T, bool> equals, Func<T, int> getHashCode)
            {
                _equals = equals;
                _getHashCode = getHashCode;
            }

            public override bool Equals(T x, T y) => _equals(x, y);
            public override int GetHashCode(T obj)
            {
                if (_getHashCode == null) throw new NotSupportedException();
                return _getHashCode(obj);
            }
            public override bool Equals(object obj)
                => obj is DelegateEqualityComparer other && _equals == other._equals && _getHashCode == other._getHashCode;
            public override int GetHashCode()
                => _equals.GetHashCode() ^ (_getHashCode == null ? 0 : _getHashCode.GetHashCode() * 397);
        }

        private sealed class KeySelectorEqualityComparer<TKey> : EqualityComparer<T>
        {
            private readonly Func<T, TKey> _keySelector;
            private readonly IEqualityComparer<TKey> _comparer;

            public KeySelectorEqualityComparer(Func<T, TKey> keySelector, IEqualityComparer<TKey> comparer)
            {
                _keySelector = keySelector;
                _comparer = comparer;
            }

            public override bool Equals(T x, T y) => _comparer.Equals(_keySelector(x), _keySelector(y));
            public override int GetHashCode(T obj)
            {
                TKey key = _keySelector(obj);
                return key == null ? 0 : _comparer.GetHashCode(key);
            }
        }
    }

    internal static class ComparerHelpers
    {
        public static int CompareObjects(object x, object y)
        {
            if (ReferenceEquals(x, y)) return 0;
            if (x == null) return -1;
            if (y == null) return 1;
            if (x is int xi && y is int yi) return xi.CompareTo(yi);
            if (x is long xl && y is long yl) return xl.CompareTo(yl);
            if (x is double xd && y is double yd) return xd.CompareTo(yd);
            if (x is float xf && y is float yf) return xf.CompareTo(yf);
            if (x is string xs && y is string ys) return string.CompareOrdinal(xs, ys);
            if (x is short x16 && y is short y16) return x16.CompareTo(y16);
            if (x is byte x8 && y is byte y8) return x8.CompareTo(y8);
            if (x is sbyte xs8 && y is sbyte ys8) return xs8.CompareTo(ys8);
            if (x is ushort xu16 && y is ushort yu16) return xu16.CompareTo(yu16);
            if (x is uint xu32 && y is uint yu32) return xu32.CompareTo(yu32);
            if (x is ulong xu64 && y is ulong yu64) return xu64.CompareTo(yu64);
            if (x is char xc && y is char yc) return xc.CompareTo(yc);
            if (x is bool xb && y is bool yb) return xb.CompareTo(yb);
            if (x is decimal xdec && y is decimal ydec) return xdec.CompareTo(ydec);
            if (x is System.IComparable comparableX) return comparableX.CompareTo(y);
            if (y is System.IComparable comparableY) return -comparableY.CompareTo(x);
            throw new ArgumentException("At least one object must implement IComparable.");
        }
    }

    internal sealed class StringEqualityComparer : EqualityComparer<string>, IAlternateEqualityComparer<ReadOnlySpan<char>, string>
    {
        public override bool Equals(string x, string y) => string.Equals(x, y);
        public override int GetHashCode(string obj) => obj == null ? 0 : obj.GetHashCode();
        public override bool Equals(object obj) => obj is StringEqualityComparer;
        public override int GetHashCode() => typeof(StringEqualityComparer).GetHashCode();

        public bool Equals(ReadOnlySpan<char> alternate, string other)
            => other != null && alternate.SequenceEqual(other.AsSpan());

        public int GetHashCode(ReadOnlySpan<char> alternate)
            => string.GetHashCode(alternate);

        public string Create(ReadOnlySpan<char> alternate)
            => alternate.ToString();
    }
}
