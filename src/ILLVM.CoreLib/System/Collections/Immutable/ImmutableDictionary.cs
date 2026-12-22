using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace System.Collections.Immutable
{
    /// <summary>不可变字典（对齐 System.Collections.Immutable.ImmutableDictionary&lt;TKey, TValue&gt;）。</summary>
    public sealed class ImmutableDictionary<TKey, TValue> : IReadOnlyDictionary<TKey, TValue>, IImmutableDictionary<TKey, TValue>
    {
        public static readonly ImmutableDictionary<TKey, TValue> Empty = new ImmutableDictionary<TKey, TValue>(new Dictionary<TKey, TValue>(), null, null);
        internal readonly Dictionary<TKey, TValue> _dict;
        private readonly IEqualityComparer<TKey> _keyComparer;
        private readonly IEqualityComparer<TValue> _valueComparer;

        internal ImmutableDictionary(Dictionary<TKey, TValue> dict, IEqualityComparer<TKey> keyComparer = null, IEqualityComparer<TValue> valueComparer = null)
        {
            _dict = dict;
            _keyComparer = keyComparer;
            _valueComparer = valueComparer;
        }

        public int Count => _dict.Count;
        public bool IsEmpty => _dict.Count == 0;
        public IEqualityComparer<TKey> KeyComparer => _keyComparer ?? EqualityComparer<TKey>.Default;
        public IEqualityComparer<TValue> ValueComparer => _valueComparer ?? EqualityComparer<TValue>.Default;
        public TValue this[TKey key] => _dict[key];
        public IEnumerable<TKey> Keys => _dict.Keys;
        public IEnumerable<TValue> Values => _dict.Values;

        public ImmutableDictionary<TKey, TValue> Clear()
            => IsEmpty ? this : new ImmutableDictionary<TKey, TValue>(new Dictionary<TKey, TValue>(_keyComparer), _keyComparer, _valueComparer);

        public bool ContainsKey(TKey key) => _dict.ContainsKey(key);
        public bool TryGetValue(TKey key, out TValue value) => _dict.TryGetValue(key, out value);

        public bool TryGetKey(TKey equalKey, out TKey actualKey)
        {
            var kc = KeyComparer;
            foreach (KeyValuePair<TKey, TValue> kv in _dict)
            {
                if (kc.Equals(kv.Key, equalKey))
                {
                    actualKey = kv.Key;
                    return true;
                }
            }
            actualKey = equalKey;
            return false;
        }

        public bool Contains(KeyValuePair<TKey, TValue> pair)
        {
            if (_dict.TryGetValue(pair.Key, out TValue value))
                return ValueComparer.Equals(value, pair.Value);
            return false;
        }

        public bool ContainsValue(TValue value)
        {
            var vc = ValueComparer;
            foreach (KeyValuePair<TKey, TValue> kv in _dict)
                if (vc.Equals(kv.Value, value)) return true;
            return false;
        }

        public ImmutableDictionary<TKey, TValue> SetItem(TKey key, TValue value)
        {
            if (_dict.TryGetValue(key, out TValue existing) && ValueComparer.Equals(existing, value))
                return this;
            var copy = CloneDict();
            copy[key] = value;
            return new ImmutableDictionary<TKey, TValue>(copy, _keyComparer, _valueComparer);
        }

        public ImmutableDictionary<TKey, TValue> SetItems(IEnumerable<KeyValuePair<TKey, TValue>> items)
        {
            if (items == null) throw new ArgumentNullException("items");
            var copy = CloneDict();
            bool changed = false;
            var vc = ValueComparer;
            using var e = items.GetEnumerator();
            while (e.MoveNext())
            {
                var kv = e.Current;
                if (!copy.TryGetValue(kv.Key, out TValue existing) || !vc.Equals(existing, kv.Value))
                {
                    copy[kv.Key] = kv.Value;
                    changed = true;
                }
            }
            return changed ? new ImmutableDictionary<TKey, TValue>(copy, _keyComparer, _valueComparer) : this;
        }

        public ImmutableDictionary<TKey, TValue> Add(TKey key, TValue value)
        {
            if (_dict.TryGetValue(key, out TValue existing))
            {
                if (ValueComparer.Equals(existing, value)) return this;
                throw new ArgumentException("An item with the same key has already been added.");
            }
            var copy = CloneDict();
            copy.Add(key, value);
            return new ImmutableDictionary<TKey, TValue>(copy, _keyComparer, _valueComparer);
        }

        public ImmutableDictionary<TKey, TValue> AddRange(IEnumerable<KeyValuePair<TKey, TValue>> pairs)
        {
            if (pairs == null) throw new ArgumentNullException("pairs");
            var copy = CloneDict();
            bool changed = false;
            var vc = ValueComparer;
            using var e = pairs.GetEnumerator();
            while (e.MoveNext())
            {
                var kv = e.Current;
                if (copy.TryGetValue(kv.Key, out TValue existing))
                {
                    if (!vc.Equals(existing, kv.Value))
                        throw new ArgumentException("An item with the same key has already been added.");
                }
                else
                {
                    copy.Add(kv.Key, kv.Value);
                    changed = true;
                }
            }
            return changed ? new ImmutableDictionary<TKey, TValue>(copy, _keyComparer, _valueComparer) : this;
        }

        public ImmutableDictionary<TKey, TValue> Remove(TKey key)
        {
            if (!_dict.ContainsKey(key)) return this;
            var copy = CloneDict();
            copy.Remove(key);
            return new ImmutableDictionary<TKey, TValue>(copy, _keyComparer, _valueComparer);
        }

        public ImmutableDictionary<TKey, TValue> RemoveRange(IEnumerable<TKey> keys)
        {
            if (keys == null) throw new ArgumentNullException("keys");
            var copy = CloneDict();
            bool changed = false;
            using var e = keys.GetEnumerator();
            while (e.MoveNext())
            {
                if (copy.Remove(e.Current)) changed = true;
            }
            return changed ? new ImmutableDictionary<TKey, TValue>(copy, _keyComparer, _valueComparer) : this;
        }

        public ImmutableDictionary<TKey, TValue> WithComparers(IEqualityComparer<TKey> keyComparer)
            => WithComparers(keyComparer, _valueComparer);

        public ImmutableDictionary<TKey, TValue> WithComparers(IEqualityComparer<TKey> keyComparer, IEqualityComparer<TValue> valueComparer)
        {
            var dict = new Dictionary<TKey, TValue>(_dict.Count, keyComparer);
            foreach (KeyValuePair<TKey, TValue> kv in _dict) dict.Add(kv.Key, kv.Value);
            return new ImmutableDictionary<TKey, TValue>(dict, keyComparer, valueComparer);
        }

        public Builder ToBuilder() => new Builder(_dict, _keyComparer, _valueComparer);

        private Dictionary<TKey, TValue> CloneDict()
        {
            var copy = new Dictionary<TKey, TValue>(_dict.Count + 1, _keyComparer);
            foreach (KeyValuePair<TKey, TValue> kv in _dict) copy[kv.Key] = kv.Value;
            return copy;
        }

        public Enumerator GetEnumerator() => new Enumerator(((IEnumerable<KeyValuePair<TKey, TValue>>)_dict).GetEnumerator());
        IEnumerator<KeyValuePair<TKey, TValue>> IEnumerable<KeyValuePair<TKey, TValue>>.GetEnumerator() => ((IEnumerable<KeyValuePair<TKey, TValue>>)_dict).GetEnumerator();

        IImmutableDictionary<TKey, TValue> IImmutableDictionary<TKey, TValue>.Add(TKey key, TValue value) => Add(key, value);
        IImmutableDictionary<TKey, TValue> IImmutableDictionary<TKey, TValue>.AddRange(IEnumerable<KeyValuePair<TKey, TValue>> pairs) => AddRange(pairs);
        IImmutableDictionary<TKey, TValue> IImmutableDictionary<TKey, TValue>.Clear() => Clear();
        IImmutableDictionary<TKey, TValue> IImmutableDictionary<TKey, TValue>.Remove(TKey key) => Remove(key);
        IImmutableDictionary<TKey, TValue> IImmutableDictionary<TKey, TValue>.RemoveRange(IEnumerable<TKey> keys) => RemoveRange(keys);
        IImmutableDictionary<TKey, TValue> IImmutableDictionary<TKey, TValue>.SetItem(TKey key, TValue value) => SetItem(key, value);
        IImmutableDictionary<TKey, TValue> IImmutableDictionary<TKey, TValue>.SetItems(IEnumerable<KeyValuePair<TKey, TValue>> items) => SetItems(items);

        public struct Enumerator : IEnumerator<KeyValuePair<TKey, TValue>>
        {
            private readonly IEnumerator<KeyValuePair<TKey, TValue>> _inner;
            internal Enumerator(IEnumerator<KeyValuePair<TKey, TValue>> inner) { _inner = inner; }
            public KeyValuePair<TKey, TValue> Current => _inner.Current;
            public bool MoveNext() => _inner.MoveNext();
            public void Reset() => _inner.Reset();
            public void Dispose() => _inner.Dispose();
        }

        public sealed class Builder : IDictionary<TKey, TValue>, IReadOnlyDictionary<TKey, TValue>
        {
            private readonly Dictionary<TKey, TValue> _dict;
            private IEqualityComparer<TKey> _keyComparer;
            private IEqualityComparer<TValue> _valueComparer;

            internal Builder(Dictionary<TKey, TValue> source, IEqualityComparer<TKey> keyComparer, IEqualityComparer<TValue> valueComparer)
            {
                _keyComparer = keyComparer;
                _valueComparer = valueComparer;
                _dict = new Dictionary<TKey, TValue>(source != null ? source.Count : 0, keyComparer);
                if (source != null)
                {
                    foreach (KeyValuePair<TKey, TValue> kv in source) _dict[kv.Key] = kv.Value;
                }
            }

            public int Count => _dict.Count;
            public bool IsReadOnly => false;
            public IEqualityComparer<TKey> KeyComparer => _keyComparer ?? EqualityComparer<TKey>.Default;
            public IEqualityComparer<TValue> ValueComparer => _valueComparer ?? EqualityComparer<TValue>.Default;
            public TValue this[TKey key] { get => _dict[key]; set => _dict[key] = value; }
            public ICollection<TKey> Keys => _dict.Keys;
            public ICollection<TValue> Values => _dict.Values;
            IEnumerable<TKey> IReadOnlyDictionary<TKey, TValue>.Keys => _dict.Keys;
            IEnumerable<TValue> IReadOnlyDictionary<TKey, TValue>.Values => _dict.Values;

            public void Add(TKey key, TValue value) => _dict.Add(key, value);
            public void Add(KeyValuePair<TKey, TValue> item) => _dict.Add(item.Key, item.Value);
            public void AddRange(IEnumerable<KeyValuePair<TKey, TValue>> items)
            {
                if (items == null) throw new ArgumentNullException("items");
                using var e = items.GetEnumerator();
                while (e.MoveNext()) _dict.Add(e.Current.Key, e.Current.Value);
            }
            public void Clear() => _dict.Clear();
            public bool Contains(KeyValuePair<TKey, TValue> item)
                => _dict.TryGetValue(item.Key, out TValue v) && ValueComparer.Equals(v, item.Value);
            public bool ContainsKey(TKey key) => _dict.ContainsKey(key);
            public void CopyTo(KeyValuePair<TKey, TValue>[] array, int arrayIndex)
                => ((ICollection<KeyValuePair<TKey, TValue>>)_dict).CopyTo(array, arrayIndex);
            public bool Remove(TKey key) => _dict.Remove(key);
            public bool Remove(KeyValuePair<TKey, TValue> item)
                => Contains(item) && _dict.Remove(item.Key);
            public bool TryGetValue(TKey key, out TValue value) => _dict.TryGetValue(key, out value);
            public ImmutableDictionary<TKey, TValue> ToImmutable()
            {
                var copy = new Dictionary<TKey, TValue>(_dict.Count, _keyComparer);
                foreach (KeyValuePair<TKey, TValue> kv in _dict) copy[kv.Key] = kv.Value;
                return new ImmutableDictionary<TKey, TValue>(copy, _keyComparer, _valueComparer);
            }
            public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator() => ((IEnumerable<KeyValuePair<TKey, TValue>>)_dict).GetEnumerator();
        }
    }

    public static class ImmutableDictionary
    {
        public static ImmutableDictionary<TKey, TValue> Create<TKey, TValue>() => ImmutableDictionary<TKey, TValue>.Empty;

        public static ImmutableDictionary<TKey, TValue> Create<TKey, TValue>(IEqualityComparer<TKey> keyComparer)
            => new ImmutableDictionary<TKey, TValue>(new Dictionary<TKey, TValue>(keyComparer), keyComparer, null);

        public static ImmutableDictionary<TKey, TValue> Create<TKey, TValue>(IEqualityComparer<TKey> keyComparer, IEqualityComparer<TValue> valueComparer)
            => new ImmutableDictionary<TKey, TValue>(new Dictionary<TKey, TValue>(keyComparer), keyComparer, valueComparer);

        public static ImmutableDictionary<TKey, TValue>.Builder CreateBuilder<TKey, TValue>()
            => new ImmutableDictionary<TKey, TValue>.Builder(null, null, null);

        public static ImmutableDictionary<TKey, TValue>.Builder CreateBuilder<TKey, TValue>(IEqualityComparer<TKey> keyComparer)
            => new ImmutableDictionary<TKey, TValue>.Builder(null, keyComparer, null);

        public static ImmutableDictionary<TKey, TValue>.Builder CreateBuilder<TKey, TValue>(IEqualityComparer<TKey> keyComparer, IEqualityComparer<TValue> valueComparer)
            => new ImmutableDictionary<TKey, TValue>.Builder(null, keyComparer, valueComparer);

        public static ImmutableDictionary<TKey, TValue> CreateRange<TKey, TValue>(IEnumerable<KeyValuePair<TKey, TValue>> items)
            => CreateRange(null, null, items);

        public static ImmutableDictionary<TKey, TValue> CreateRange<TKey, TValue>(IEqualityComparer<TKey> keyComparer, IEnumerable<KeyValuePair<TKey, TValue>> items)
            => CreateRange(keyComparer, null, items);

        public static ImmutableDictionary<TKey, TValue> CreateRange<TKey, TValue>(IEqualityComparer<TKey> keyComparer, IEqualityComparer<TValue> valueComparer, IEnumerable<KeyValuePair<TKey, TValue>> items)
        {
            if (items == null) throw new ArgumentNullException("items");
            var dict = new Dictionary<TKey, TValue>(keyComparer);
            using var e = items.GetEnumerator();
            while (e.MoveNext()) dict.Add(e.Current.Key, e.Current.Value);
            return new ImmutableDictionary<TKey, TValue>(dict, keyComparer, valueComparer);
        }

        public static ImmutableDictionary<TKey, TValue> CreateRangeWithOverwrite<TKey, TValue>(ReadOnlySpan<KeyValuePair<TKey, TValue>> items)
            => CreateRangeWithOverwrite(null, items);

        public static ImmutableDictionary<TKey, TValue> CreateRangeWithOverwrite<TKey, TValue>(IEqualityComparer<TKey> keyComparer, ReadOnlySpan<KeyValuePair<TKey, TValue>> items)
        {
            var dict = new Dictionary<TKey, TValue>(items.Length, keyComparer);
            for (int i = 0; i < items.Length; i++) dict[items[i].Key] = items[i].Value;
            return new ImmutableDictionary<TKey, TValue>(dict, keyComparer, null);
        }

        public static ImmutableDictionary<TKey, TSource> ToImmutableDictionary<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector)
            => ToImmutableDictionary(source, keySelector, null);

        public static ImmutableDictionary<TKey, TSource> ToImmutableDictionary<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, IEqualityComparer<TKey> keyComparer)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            var dict = new Dictionary<TKey, TSource>(keyComparer);
            using var e = source.GetEnumerator();
            while (e.MoveNext()) dict.Add(keySelector(e.Current), e.Current);
            return new ImmutableDictionary<TKey, TSource>(dict, keyComparer, null);
        }

        public static ImmutableDictionary<TKey, TValue> ToImmutableDictionary<TKey, TValue>(this IEnumerable<KeyValuePair<TKey, TValue>> source)
            => CreateRange(null, null, source);

        public static ImmutableDictionary<TKey, TValue> ToImmutableDictionary<TKey, TValue>(this IEnumerable<KeyValuePair<TKey, TValue>> source, IEqualityComparer<TKey> keyComparer)
            => CreateRange(keyComparer, null, source);

        public static ImmutableDictionary<TKey, TValue> ToImmutableDictionary<TKey, TValue>(this IEnumerable<KeyValuePair<TKey, TValue>> source, IEqualityComparer<TKey> keyComparer, IEqualityComparer<TValue> valueComparer)
            => CreateRange(keyComparer, valueComparer, source);

        public static ImmutableDictionary<TKey, TValue> ToImmutableDictionary<TKey, TValue>(this ImmutableDictionary<TKey, TValue> source)
            => source ?? ImmutableDictionary<TKey, TValue>.Empty;

        public static ImmutableDictionary<TKey, TValue> ToImmutableDictionary<TSource, TKey, TValue>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, TValue> elementSelector)
            => ToImmutableDictionary(source, keySelector, elementSelector, null, null);

        public static ImmutableDictionary<TKey, TValue> ToImmutableDictionary<TSource, TKey, TValue>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, TValue> elementSelector, IEqualityComparer<TKey> keyComparer)
            => ToImmutableDictionary(source, keySelector, elementSelector, keyComparer, null);

        public static ImmutableDictionary<TKey, TValue> ToImmutableDictionary<TSource, TKey, TValue>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, Func<TSource, TValue> elementSelector, IEqualityComparer<TKey> keyComparer, IEqualityComparer<TValue> valueComparer)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (keySelector == null) throw new ArgumentNullException("keySelector");
            if (elementSelector == null) throw new ArgumentNullException("elementSelector");
            var dict = new Dictionary<TKey, TValue>(keyComparer);
            using var e = source.GetEnumerator();
            while (e.MoveNext()) dict.Add(keySelector(e.Current), elementSelector(e.Current));
            return new ImmutableDictionary<TKey, TValue>(dict, keyComparer, valueComparer);
        }

        public static TValue GetValueOrDefault<TKey, TValue>(this IImmutableDictionary<TKey, TValue> dictionary, TKey key)
            => GetValueOrDefault(dictionary, key, default);

        public static TValue GetValueOrDefault<TKey, TValue>(this IImmutableDictionary<TKey, TValue> dictionary, TKey key, TValue defaultValue)
        {
            if (dictionary == null) throw new ArgumentNullException("dictionary");
            return dictionary.TryGetValue(key, out TValue value) ? value : defaultValue;
        }

        public static bool Contains<TKey, TValue>(this IImmutableDictionary<TKey, TValue> dictionary, TKey key, TValue value)
        {
            if (dictionary == null) throw new ArgumentNullException("dictionary");
            return dictionary.Contains(new KeyValuePair<TKey, TValue>(key, value));
        }
    }
}
