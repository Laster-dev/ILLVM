// CollectionsExtraTypes.cs
#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Serialization;

namespace System.Collections
{
    public interface IStructuralComparable
    {
        int CompareTo(object? other, IComparer comparer);
    }

    public interface IStructuralEquatable
    {
        bool Equals(object? other, IEqualityComparer comparer);
        int GetHashCode(IEqualityComparer comparer);
    }

    public struct DictionaryEntry
    {
        private object _key;
        private object? _value;

        public DictionaryEntry(object key, object? value)
        {
            _key = key ?? throw new ArgumentNullException(nameof(key));
            _value = value;
        }

        public object Key
        {
            readonly get => _key;
            set => _key = value ?? throw new ArgumentNullException(nameof(value));
        }

        public object? Value
        {
            readonly get => _value;
            set => _value = value;
        }

        public readonly void Deconstruct(out object key, out object? value)
        {
            key = _key;
            value = _value;
        }

        public override readonly string ToString() => "System.Collections.DictionaryEntry";
    }

    public interface IDictionaryEnumerator : IEnumerator
    {
        object Key { get; }
        object? Value { get; }
        DictionaryEntry Entry { get; }
    }

    public interface IDictionary : ICollection
    {
        object? this[object key] { get; set; }
        ICollection Keys { get; }
        ICollection Values { get; }
        bool Contains(object key);
        void Add(object key, object? value);
        void Clear();
        bool IsReadOnly { get; }
        bool IsFixedSize { get; }
        new IDictionaryEnumerator GetEnumerator();
        void Remove(object key);
    }

    public sealed class Comparer : IComparer, ISerializable
    {
        private readonly CompareInfo? _compareInfo;

        public static readonly Comparer Default = new Comparer(compareInfo: null);
        public static readonly Comparer DefaultInvariant = new Comparer(CultureInfo.InvariantCulture.CompareInfo);

        public Comparer(CultureInfo culture)
        {
            if (culture is null)
            {
                throw new ArgumentNullException(nameof(culture));
            }

            _compareInfo = culture.CompareInfo;
        }

        private Comparer(CompareInfo? compareInfo)
        {
            _compareInfo = compareInfo;
        }

        public void GetObjectData(SerializationInfo info, StreamingContext context)
        {
            if (info is null)
            {
                throw new ArgumentNullException(nameof(info));
            }

            info.AddValue("CompareInfo", _compareInfo is not null ? _compareInfo.Name : "");
        }

        public int Compare(object? x, object? y)
        {
            if (ReferenceEquals(x, y))
            {
                return 0;
            }

            if (x is null)
            {
                return -1;
            }

            if (y is null)
            {
                return 1;
            }

            if (x is string sx && y is string sy)
            {
                return _compareInfo is not null
                    ? _compareInfo.Compare(sx, sy)
                    : string.CompareOrdinal(sx, sy);
            }

            if (x is IComparable comparable)
            {
                return comparable.CompareTo(y);
            }

            if (y is IComparable otherComparable)
            {
                return -otherComparable.CompareTo(x);
            }

            throw new ArgumentException("At least one object must implement IComparable.", nameof(x));
        }
    }
}

namespace System.Collections.Generic
{
    public interface IAlternateEqualityComparer<in TAlternate, T> where TAlternate : allows ref struct
    {
        bool Equals(TAlternate alternate, T other);
        int GetHashCode(TAlternate alternate);
        T Create(TAlternate alternate);
    }
}

namespace System.Collections.ObjectModel
{
    public static class ReadOnlyCollection
    {
        public static ReadOnlyCollection<T> CreateCollection<T>(ReadOnlySpan<T> values) => Create(values);

        public static ReadOnlySet<T> CreateSet<T>(ReadOnlySpan<T> values)
        {
            var set = new HashSet<T>();
            for (int i = 0; i < values.Length; i++) set.Add(values[i]);
            return new ReadOnlySet<T>(set);
        }

        public static ReadOnlyCollection<T> Create<T>(params ReadOnlySpan<T> values)
        {
            var array = new T[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                array[i] = values[i];
            }

            return new ReadOnlyCollection<T>(new ArrayListAdapter<T>(array));
        }

        private sealed class ArrayListAdapter<T> : System.Collections.Generic.IList<T>
        {
            private readonly T[] _items;

            public ArrayListAdapter(T[] items) => _items = items;

            public int Count => _items.Length;
            public bool IsReadOnly => true;

            public T this[int index]
            {
                get => _items[index];
                set => throw new NotSupportedException("Collection is read-only.");
            }

            public int IndexOf(T item)
            {
                EqualityComparer<T> comparer = EqualityComparer<T>.Default;
                for (int i = 0; i < _items.Length; i++)
                {
                    if (comparer.Equals(_items[i], item))
                    {
                        return i;
                    }
                }

                return -1;
            }

            public bool Contains(T item) => IndexOf(item) >= 0;

            public void CopyTo(T[] array, int arrayIndex)
            {
                if (array is null)
                {
                    throw new ArgumentNullException(nameof(array));
                }

                if ((uint)arrayIndex > (uint)array.Length || array.Length - arrayIndex < _items.Length)
                {
                    throw new ArgumentOutOfRangeException(nameof(arrayIndex));
                }

                for (int i = 0; i < _items.Length; i++)
                {
                    array[arrayIndex + i] = _items[i];
                }
            }

            public System.Collections.Generic.IEnumerator<T> GetEnumerator() => new Enumerator(_items);
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

            public void Add(T item) => throw new NotSupportedException("Collection is read-only.");
            public void Clear() => throw new NotSupportedException("Collection is read-only.");
            public bool Remove(T item) => throw new NotSupportedException("Collection is read-only.");
            public void Insert(int index, T item) => throw new NotSupportedException("Collection is read-only.");
            public void RemoveAt(int index) => throw new NotSupportedException("Collection is read-only.");

            private sealed class Enumerator : System.Collections.Generic.IEnumerator<T>
            {
                private readonly T[] _items;
                private int _index;

                public Enumerator(T[] items)
                {
                    _items = items;
                    _index = -1;
                }

                public T Current => _items[_index];
                object? System.Collections.IEnumerator.Current => Current;

                public bool MoveNext()
                {
                    int next = _index + 1;
                    if ((uint)next < (uint)_items.Length)
                    {
                        _index = next;
                        return true;
                    }

                    return false;
                }

                public void Reset() => _index = -1;
                public void Dispose() { }
            }
        }
    }

    public sealed class ReadOnlyDictionary<TKey, TValue> :
        System.Collections.Generic.IDictionary<TKey, TValue>,
        System.Collections.Generic.IReadOnlyDictionary<TKey, TValue>,
        System.Collections.Generic.ICollection<KeyValuePair<TKey, TValue>>,
        System.Collections.Generic.IReadOnlyCollection<KeyValuePair<TKey, TValue>>,
        System.Collections.Generic.IEnumerable<KeyValuePair<TKey, TValue>>,
        System.Collections.IEnumerable,
        System.Collections.Generic.IJsonDictionarySerializable
        where TKey : notnull
    {
        private readonly System.Collections.Generic.IDictionary<TKey, TValue> _dictionary;
        private KeyCollection? _keys;
        private ValueCollection? _values;

        public static ReadOnlyDictionary<TKey, TValue> Empty { get; } =
            new ReadOnlyDictionary<TKey, TValue>(new System.Collections.Generic.Dictionary<TKey, TValue>());

        public ReadOnlyDictionary(System.Collections.Generic.IDictionary<TKey, TValue> dictionary)
        {
            _dictionary = dictionary ?? throw new ArgumentNullException(nameof(dictionary));
        }

        public System.Collections.Generic.IDictionary<TKey, TValue> Dictionary => _dictionary;

        public KeyCollection Keys => _keys ??= new KeyCollection(_dictionary.Keys);
        public ValueCollection Values => _values ??= new ValueCollection(_dictionary.Values);

        System.Collections.Generic.ICollection<TKey> System.Collections.Generic.IDictionary<TKey, TValue>.Keys => Keys;
        System.Collections.Generic.ICollection<TValue> System.Collections.Generic.IDictionary<TKey, TValue>.Values => Values;
        System.Collections.Generic.IEnumerable<TKey> System.Collections.Generic.IReadOnlyDictionary<TKey, TValue>.Keys => Keys;
        System.Collections.Generic.IEnumerable<TValue> System.Collections.Generic.IReadOnlyDictionary<TKey, TValue>.Values => Values;

        public int Count => _dictionary.Count;
        public bool IsReadOnly => true;

        public TValue this[TKey key] => _dictionary[key];

        TValue System.Collections.Generic.IDictionary<TKey, TValue>.this[TKey key]
        {
            get => _dictionary[key];
            set => throw new NotSupportedException("Collection is read-only.");
        }

        public bool ContainsKey(TKey key) => _dictionary.ContainsKey(key);
        public bool TryGetValue(TKey key, out TValue value) => _dictionary.TryGetValue(key, out value);

        public bool Contains(KeyValuePair<TKey, TValue> item) => _dictionary.Contains(item);
        public void CopyTo(KeyValuePair<TKey, TValue>[] array, int arrayIndex) => _dictionary.CopyTo(array, arrayIndex);

        public System.Collections.Generic.IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator() => _dictionary.GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

        void System.Collections.Generic.IJsonDictionarySerializable.WriteJsonObject(System.Text.Json.Utf8JsonWriter writer, System.Text.Json.JsonSerializerOptions? options)
        {
            if (_dictionary is System.Collections.Generic.IJsonDictionarySerializable inner)
            {
                inner.WriteJsonObject(writer, options);
                return;
            }
            writer.WriteStartObject();
            foreach (KeyValuePair<TKey, TValue> kv in _dictionary)
            {
                string keyStr = kv.Key is string ks ? ks : (kv.Key != null ? kv.Key.ToString() ?? string.Empty : string.Empty);
                writer.WritePropertyName(System.Text.Json.JsonSerializer.FormatDictionaryKey(keyStr, options));
                System.Text.Json.JsonSerializer.WritePropertyValue(writer, kv.Value, options);
            }
            writer.WriteEndObject();
        }

        void System.Collections.Generic.IDictionary<TKey, TValue>.Add(TKey key, TValue value) =>
            throw new NotSupportedException("Collection is read-only.");
        bool System.Collections.Generic.IDictionary<TKey, TValue>.Remove(TKey key) =>
            throw new NotSupportedException("Collection is read-only.");
        void System.Collections.Generic.ICollection<KeyValuePair<TKey, TValue>>.Add(KeyValuePair<TKey, TValue> item) =>
            throw new NotSupportedException("Collection is read-only.");
        void System.Collections.Generic.ICollection<KeyValuePair<TKey, TValue>>.Clear() =>
            throw new NotSupportedException("Collection is read-only.");
        bool System.Collections.Generic.ICollection<KeyValuePair<TKey, TValue>>.Remove(KeyValuePair<TKey, TValue> item) =>
            throw new NotSupportedException("Collection is read-only.");

        public sealed class KeyCollection :
            System.Collections.Generic.ICollection<TKey>,
            System.Collections.Generic.IReadOnlyCollection<TKey>,
            System.Collections.Generic.IEnumerable<TKey>,
            System.Collections.IEnumerable
        {
            private readonly System.Collections.Generic.ICollection<TKey> _collection;

            internal KeyCollection(System.Collections.Generic.ICollection<TKey> collection)
            {
                _collection = collection ?? throw new ArgumentNullException(nameof(collection));
            }

            public int Count => _collection.Count;
            public bool IsReadOnly => true;

            public bool Contains(TKey item) => _collection.Contains(item);
            public void CopyTo(TKey[] array, int arrayIndex) => _collection.CopyTo(array, arrayIndex);

            public System.Collections.Generic.IEnumerator<TKey> GetEnumerator() => _collection.GetEnumerator();
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

            void System.Collections.Generic.ICollection<TKey>.Add(TKey item) => throw new NotSupportedException("Collection is read-only.");
            void System.Collections.Generic.ICollection<TKey>.Clear() => throw new NotSupportedException("Collection is read-only.");
            bool System.Collections.Generic.ICollection<TKey>.Remove(TKey item) => throw new NotSupportedException("Collection is read-only.");
        }

        public sealed class ValueCollection :
            System.Collections.Generic.ICollection<TValue>,
            System.Collections.Generic.IReadOnlyCollection<TValue>,
            System.Collections.Generic.IEnumerable<TValue>,
            System.Collections.IEnumerable
        {
            private readonly System.Collections.Generic.ICollection<TValue> _collection;

            internal ValueCollection(System.Collections.Generic.ICollection<TValue> collection)
            {
                _collection = collection ?? throw new ArgumentNullException(nameof(collection));
            }

            public int Count => _collection.Count;
            public bool IsReadOnly => true;

            public bool Contains(TValue item) => _collection.Contains(item);
            public void CopyTo(TValue[] array, int arrayIndex) => _collection.CopyTo(array, arrayIndex);

            public System.Collections.Generic.IEnumerator<TValue> GetEnumerator() => _collection.GetEnumerator();
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

            void System.Collections.Generic.ICollection<TValue>.Add(TValue item) => throw new NotSupportedException("Collection is read-only.");
            void System.Collections.Generic.ICollection<TValue>.Clear() => throw new NotSupportedException("Collection is read-only.");
            bool System.Collections.Generic.ICollection<TValue>.Remove(TValue item) => throw new NotSupportedException("Collection is read-only.");
        }
    }
}
