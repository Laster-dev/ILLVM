using System;
using System.Runtime.CompilerServices;

namespace System.Collections.Generic
{
    /// <summary>
    /// 标准 .NET 11 泛型哈希集合（对齐 System.Collections.Generic.HashSet&lt;T&gt;，零 GC、全 ARC 托管）。
    /// </summary>
    public class HashSet<T> : ICollection<T>, IReadOnlyCollection<T>, IReadOnlySet<T>, ISet<T>
    {
        private struct Entry
        {
            public int hashCode;
            public int next; // 0-based next index in bucket chain, or -1 if end / (StartOfFreeList - freeIndex)
            public T value;
        }

        private const int StartOfFreeList = -3;

        private int[] _buckets;
        private Entry[] _entries;
        private int _count;
        private int _freeList;
        private int _freeCount;
        private int _version;
        private IEqualityComparer<T> _comparer;

        public HashSet() : this(0, (IEqualityComparer<T>)null) { }
        public HashSet(IEqualityComparer<T> comparer) : this(0, comparer) { }
        public HashSet(int capacity) : this(capacity, (IEqualityComparer<T>)null) { }

        public HashSet(int capacity, IEqualityComparer<T> comparer)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            if (capacity > 0) Initialize(capacity);
            if (comparer != null && comparer != EqualityComparer<T>.Default)
                _comparer = comparer;
        }

        public HashSet(IEnumerable<T> collection) : this(collection, null) { }

        public HashSet(IEnumerable<T> collection, IEqualityComparer<T> comparer)
            : this(collection is ICollection<T> c ? c.Count : 0, comparer)
        {
            if (collection == null) throw new ArgumentNullException(nameof(collection));
            UnionWith(collection);
        }

        private int Initialize(int capacity)
        {
            int size = HashHelpers.GetPrime(capacity);
            _buckets = new int[size];
            _entries = new Entry[size];
            _freeList = -1;
            return size;
        }

        private int HashItem(T item)
        {
            if (item == null) return 0;
            return (_comparer != null ? _comparer.GetHashCode(item) : CompilerIntrinsics.GenericGetHashCode(item)) & 0x7FFFFFFF;
        }

        private bool EqualsItem(T a, T b)
            => _comparer != null ? _comparer.Equals(a, b) : CompilerIntrinsics.GenericEquals(a, b);

        public int Count => _count - _freeCount;
        public int Capacity => _entries == null ? 0 : _entries.Length;
        public IEqualityComparer<T> Comparer => _comparer ?? EqualityComparer<T>.Default;
        bool ICollection<T>.IsReadOnly => false;
        void ICollection<T>.Add(T item) => Add(item);

        private IEqualityComparer<T> EffectiveComparer => _comparer ?? EqualityComparer<T>.Default;

        public AlternateLookup<TAlternate> GetAlternateLookup<TAlternate>() where TAlternate : allows ref struct
        {
            if (EffectiveComparer is not IAlternateEqualityComparer<TAlternate, T>)
                throw new InvalidOperationException("The set's comparer does not implement IAlternateEqualityComparer.");
            return new AlternateLookup<TAlternate>(this);
        }

        public bool TryGetAlternateLookup<TAlternate>(out AlternateLookup<TAlternate> lookup) where TAlternate : allows ref struct
        {
            if (EffectiveComparer is IAlternateEqualityComparer<TAlternate, T>)
            {
                lookup = new AlternateLookup<TAlternate>(this);
                return true;
            }
            lookup = default;
            return false;
        }

        public readonly struct AlternateLookup<TAlternate> where TAlternate : allows ref struct
        {
            private readonly HashSet<T> _set;

            internal AlternateLookup(HashSet<T> set) => _set = set;

            public HashSet<T> Set => _set;

            private IAlternateEqualityComparer<TAlternate, T> GetComparer()
            {
                if (_set is null || _set.EffectiveComparer is not IAlternateEqualityComparer<TAlternate, T> comparer)
                    throw new InvalidOperationException("The set's comparer does not implement IAlternateEqualityComparer.");
                return comparer;
            }

            private int FindIndex(TAlternate item, IAlternateEqualityComparer<TAlternate, T> comparer)
            {
                if (_set._buckets == null) return -1;
                int hashCode = comparer.GetHashCode(item) & 0x7FFFFFFF;
                int bucket = (int)((uint)hashCode % (uint)_set._buckets.Length);
                int i = _set._buckets[bucket] - 1;
                while ((uint)i < (uint)_set._entries.Length)
                {
                    if (_set._entries[i].hashCode == hashCode && comparer.Equals(item, _set._entries[i].value))
                        return i;
                    i = _set._entries[i].next;
                }
                return -1;
            }

            public bool Contains(TAlternate item) => FindIndex(item, GetComparer()) >= 0;

            public bool TryGetValue(TAlternate equalValue, out T actualValue)
            {
                var comparer = GetComparer();
                int idx = FindIndex(equalValue, comparer);
                if (idx >= 0)
                {
                    actualValue = _set._entries[idx].value;
                    return true;
                }
                actualValue = default;
                return false;
            }

            public bool Add(TAlternate item)
            {
                var comparer = GetComparer();
                if (FindIndex(item, comparer) >= 0)
                    return false;
                return _set.AddIfNotPresent(comparer.Create(item), out _);
            }

            public bool Remove(TAlternate item)
            {
                var comparer = GetComparer();
                int idx = FindIndex(item, comparer);
                if (idx < 0) return false;
                return _set.Remove(_set._entries[idx].value);
            }
        }

        public int EnsureCapacity(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            int currentCapacity = _entries == null ? 0 : _entries.Length;
            if (currentCapacity >= capacity)
                return currentCapacity;
            if (_buckets == null)
                return Initialize(capacity);
            int newSize = HashHelpers.GetPrime(capacity);
            SetCapacity(newSize);
            return newSize;
        }

        public void TrimExcess() => TrimExcess(Count);

        public void TrimExcess(int capacity)
        {
            if (capacity < Count)
                throw new ArgumentOutOfRangeException(nameof(capacity));

            int newSize = HashHelpers.GetPrime(capacity);
            Entry[] oldEntries = _entries;
            int currentCapacity = oldEntries == null ? 0 : oldEntries.Length;
            if (newSize >= currentCapacity)
                return;

            int oldCount = _count;
            _version++;
            Initialize(newSize);
            Entry[] newEntries = _entries;
            int newCount = 0;
            for (int i = 0; i < oldCount; i++)
            {
                int hashCode = oldEntries[i].hashCode;
                if (oldEntries[i].next >= -1)
                {
                    ref Entry entry = ref newEntries[newCount];
                    entry = oldEntries[i];
                    int bucket = (int)((uint)hashCode % (uint)_buckets.Length);
                    entry.next = _buckets[bucket] - 1;
                    _buckets[bucket] = newCount + 1;
                    newCount++;
                }
            }
            _count = newCount;
            _freeCount = 0;
        }

        private void Resize() => SetCapacity(HashHelpers.ExpandPrime(_count));

        private void SetCapacity(int newSize)
        {
            Entry[] entries = new Entry[newSize];
            int count = _count;
            if (_entries != null)
                Array.Copy(_entries, entries, count);

            _buckets = new int[newSize];
            for (int i = 0; i < count; i++)
            {
                if (entries[i].next >= -1)
                {
                    int bucket = (int)((uint)entries[i].hashCode % (uint)newSize);
                    entries[i].next = _buckets[bucket] - 1;
                    _buckets[bucket] = i + 1;
                }
            }
            _entries = entries;
        }

        private bool AddIfNotPresent(T value, out int location)
        {
            if (_buckets == null)
                Initialize(0);

            int hashCode = HashItem(value);
            int bucket = (int)((uint)hashCode % (uint)_buckets.Length);
            int i = _buckets[bucket] - 1;
            while ((uint)i < (uint)_entries.Length)
            {
                if (_entries[i].hashCode == hashCode && EqualsItem(_entries[i].value, value))
                {
                    location = i;
                    return false;
                }
                i = _entries[i].next;
            }

            int index;
            if (_freeCount > 0)
            {
                index = _freeList;
                _freeList = StartOfFreeList - _entries[_freeList].next;
                _freeCount--;
            }
            else
            {
                int count = _count;
                if (count == _entries.Length)
                {
                    Resize();
                    bucket = (int)((uint)hashCode % (uint)_buckets.Length);
                }
                index = count;
                _count = count + 1;
            }

            ref Entry entry = ref _entries[index];
            entry.hashCode = hashCode;
            entry.next = _buckets[bucket] - 1;
            entry.value = value;
            _buckets[bucket] = index + 1;
            _version++;
            location = index;
            return true;
        }

        public bool Add(T item) => AddIfNotPresent(item, out _);

        private int FindItemIndex(T item)
        {
            if (_buckets == null) return -1;
            int hashCode = HashItem(item);
            int bucket = (int)((uint)hashCode % (uint)_buckets.Length);
            int i = _buckets[bucket] - 1;
            while ((uint)i < (uint)_entries.Length)
            {
                if (_entries[i].hashCode == hashCode && EqualsItem(_entries[i].value, item))
                    return i;
                i = _entries[i].next;
            }
            return -1;
        }

        public bool Contains(T item) => FindItemIndex(item) >= 0;

        public bool TryGetValue(T equalValue, out T actualValue)
        {
            int idx = FindItemIndex(equalValue);
            if (idx >= 0)
            {
                actualValue = _entries[idx].value;
                return true;
            }
            actualValue = default(T);
            return false;
        }

        public bool Remove(T item)
        {
            if (_buckets != null)
            {
                int hashCode = HashItem(item);
                int bucket = (int)((uint)hashCode % (uint)_buckets.Length);
                int last = -1;
                int i = _buckets[bucket] - 1;
                while (i >= 0)
                {
                    ref Entry entry = ref _entries[i];
                    if (entry.hashCode == hashCode && EqualsItem(entry.value, item))
                    {
                        if (last < 0)
                            _buckets[bucket] = entry.next + 1;
                        else
                            _entries[last].next = entry.next;

                        entry.hashCode = -1;
                        entry.next = StartOfFreeList - _freeList;
                        entry.value = default(T);
                        _freeList = i;
                        _freeCount++;
                        return true;
                    }
                    last = i;
                    i = entry.next;
                }
            }
            return false;
        }

        public int RemoveWhere(Predicate<T> match)
        {
            if (match == null) throw new ArgumentNullException(nameof(match));
            int numRemoved = 0;
            for (int i = 0; i < _count; i++)
            {
                if (_entries[i].next >= -1)
                {
                    T value = _entries[i].value;
                    if (match(value) && Remove(value))
                        numRemoved++;
                }
            }
            return numRemoved;
        }

        public void Clear()
        {
            int count = _count;
            if (count > 0)
            {
                Array.Clear(_buckets, 0, _buckets.Length);
                Array.Clear(_entries, 0, count);
                _count = 0;
                _freeList = -1;
                _freeCount = 0;
            }
        }

        public void CopyTo(T[] array) => CopyTo(array, 0, Count);
        public void CopyTo(T[] array, int arrayIndex) => CopyTo(array, arrayIndex, Count);

        public void CopyTo(T[] array, int arrayIndex, int count)
        {
            if (array == null) throw new ArgumentNullException(nameof(array));
            if (arrayIndex < 0) throw new ArgumentOutOfRangeException(nameof(arrayIndex));
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (arrayIndex > array.Length || count > array.Length - arrayIndex)
                throw new ArgumentException("Destination array is not long enough.");

            Entry[] entries = _entries;
            for (int i = 0; i < _count && count != 0; i++)
            {
                if (entries[i].next >= -1)
                {
                    array[arrayIndex++] = entries[i].value;
                    count--;
                }
            }
        }

        public void UnionWith(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            using var e = other.GetEnumerator();
            while (e.MoveNext()) AddIfNotPresent(e.Current, out _);
        }

        public void ExceptWith(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            if (Count == 0) return;
            if (ReferenceEquals(other, this)) { Clear(); return; }
            using var e = other.GetEnumerator();
            while (e.MoveNext()) Remove(e.Current);
        }

        public void IntersectWith(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            if (Count == 0 || ReferenceEquals(other, this)) return;
            var otherSet = new HashSet<T>(other, _comparer);
            for (int i = 0; i < _count; i++)
            {
                if (_entries[i].next >= -1 && !otherSet.Contains(_entries[i].value))
                    Remove(_entries[i].value);
            }
        }

        public void SymmetricExceptWith(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            if (Count == 0) { UnionWith(other); return; }
            if (ReferenceEquals(other, this)) { Clear(); return; }
            var otherSet = new HashSet<T>(other, _comparer);
            foreach (var item in otherSet)
            {
                if (!Remove(item)) Add(item);
            }
        }

        public bool Overlaps(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            if (Count == 0) return false;
            using var e = other.GetEnumerator();
            while (e.MoveNext()) if (Contains(e.Current)) return true;
            return false;
        }

        public bool IsSubsetOf(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            if (Count == 0) return true;
            var otherSet = new HashSet<T>(other, _comparer);
            for (int i = 0; i < _count; i++)
            {
                if (_entries[i].next >= -1 && !otherSet.Contains(_entries[i].value))
                    return false;
            }
            return true;
        }

        public bool IsProperSubsetOf(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            var otherSet = new HashSet<T>(other, _comparer);
            return Count < otherSet.Count && IsSubsetOf(otherSet);
        }

        public bool IsSupersetOf(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            using var e = other.GetEnumerator();
            while (e.MoveNext()) if (!Contains(e.Current)) return false;
            return true;
        }

        public bool IsProperSupersetOf(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            var otherSet = new HashSet<T>(other, _comparer);
            return Count > otherSet.Count && IsSupersetOf(otherSet);
        }

        public bool SetEquals(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            var otherSet = new HashSet<T>(other, _comparer);
            return Count == otherSet.Count && IsSubsetOf(otherSet);
        }

        public static IEqualityComparer<HashSet<T>> CreateSetComparer() => new SetEqualityComparer();

        private sealed class SetEqualityComparer : IEqualityComparer<HashSet<T>>
        {
            public bool Equals(HashSet<T> x, HashSet<T> y)
            {
                if (ReferenceEquals(x, y)) return true;
                if (x == null || y == null) return false;
                return x.SetEquals(y);
            }

            public int GetHashCode(HashSet<T> obj)
            {
                if (obj == null) return 0;
                int h = 0;
                foreach (var item in obj) h ^= obj.HashItem(item);
                return h;
            }
        }

        public Enumerator GetEnumerator() => new Enumerator(this);
        IEnumerator<T> IEnumerable<T>.GetEnumerator()
            => Count == 0 ? EmptyEnumerator.Instance : new RefEnumerator(this);
        IEnumerator IEnumerable.GetEnumerator()
            => ((IEnumerable<T>)this).GetEnumerator();

        private sealed class EmptyEnumerator : IEnumerator<T>
        {
            public static readonly EmptyEnumerator Instance = new EmptyEnumerator();
            private EmptyEnumerator() { }
            public T Current => throw new InvalidOperationException("Enumeration has either not started or has already finished.");
            object IEnumerator.Current => Current;
            public bool MoveNext() => false;
            public void Reset() { }
            public void Dispose() { }
        }

        public struct Enumerator : IEnumerator<T>
        {
            private readonly HashSet<T> _set;
            private readonly int _version;
            private int _index;
            private T _current;

            internal Enumerator(HashSet<T> set)
            {
                _set = set;
                _version = set._version;
                _index = 0;
                _current = default;
            }

            public T Current => _current;
            object IEnumerator.Current
            {
                get
                {
                    if (_index == 0 || _index > _set._count)
                        throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                    return _current;
                }
            }

            public bool MoveNext()
            {
                if (_version != _set._version)
                    throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");

                while ((uint)_index < (uint)_set._count)
                {
                    ref Entry entry = ref _set._entries[_index++];
                    if (entry.next >= -1)
                    {
                        _current = entry.value;
                        return true;
                    }
                }
                _index = _set._count + 1;
                _current = default;
                return false;
            }

            public void Reset()
            {
                if (_version != _set._version)
                    throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                _index = 0;
                _current = default;
            }

            public void Dispose() { }
        }

        private sealed class RefEnumerator : IEnumerator<T>
        {
            private readonly HashSet<T> _set;
            private readonly int _version;
            private int _index;
            private T _current;

            public RefEnumerator(HashSet<T> set)
            {
                _set = set;
                _version = set._version;
                _index = 0;
                _current = default;
            }

            public T Current => _current;
            object IEnumerator.Current
            {
                get
                {
                    if (_index == 0 || _index > _set._count)
                        throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                    return _current;
                }
            }

            public bool MoveNext()
            {
                if (_version != _set._version)
                    throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");

                while ((uint)_index < (uint)_set._count)
                {
                    ref Entry entry = ref _set._entries[_index++];
                    if (entry.next >= -1)
                    {
                        _current = entry.value;
                        return true;
                    }
                }
                _index = _set._count + 1;
                _current = default;
                return false;
            }

            public void Reset()
            {
                if (_version != _set._version)
                    throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                _index = 0;
                _current = default;
            }

            public void Dispose() { }
        }
    }
}
