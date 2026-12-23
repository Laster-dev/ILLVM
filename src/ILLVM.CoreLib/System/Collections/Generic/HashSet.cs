using System;
using System.Runtime.CompilerServices;

namespace System.Collections.Generic
{
    /// <summary>
    /// 标准 .NET 11 泛型哈希集合（100% 对齐 System.Collections.Generic.HashSet&lt;T&gt;，零 GC、全 ARC 托管）。
    /// </summary>
    public class HashSet<T> : ICollection<T>, IReadOnlyCollection<T>, IReadOnlySet<T>, ISet<T>
    {
        private T[] _items;
        private byte[] _states; // 0 = 空, 1 = 已占用, 2 = 墓碑
        private int _count;
        private int _used;
        private IEqualityComparer<T> _comparer;

        public HashSet() : this(16, null) { }
        public HashSet(IEqualityComparer<T> comparer) : this(16, comparer) { }
        public HashSet(int capacity) : this(capacity, null) { }
        public HashSet(int capacity, IEqualityComparer<T> comparer)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException("capacity");
            _comparer = comparer;
            int cap = 16;
            while (cap < capacity) cap <<= 1;
            Init(cap);
        }
        public HashSet(IEnumerable<T> collection) : this(collection, null) { }
        public HashSet(IEnumerable<T> collection, IEqualityComparer<T> comparer) : this(16, comparer)
        {
            if (collection == null) throw new ArgumentNullException("collection");
            UnionWith(collection);
        }

        private void Init(int cap)
        {
            _items = new T[cap];
            _states = new byte[cap];
            _count = 0;
            _used = 0;
        }

        private int HashItem(T item)
            => _comparer != null ? _comparer.GetHashCode(item) : CompilerIntrinsics.GenericGetHashCode(item);

        private bool EqualsItem(T a, T b)
            => _comparer != null ? _comparer.Equals(a, b) : CompilerIntrinsics.GenericEquals(a, b);

        public int Count => _count;
        public int Capacity => _items.Length;
        public IEqualityComparer<T> Comparer => _comparer;
        bool ICollection<T>.IsReadOnly => false;
        void ICollection<T>.Add(T item) => Add(item);

        public AlternateLookup<TAlternate> GetAlternateLookup<TAlternate>() where TAlternate : allows ref struct
        {
            if (_comparer is not IAlternateEqualityComparer<TAlternate, T>)
                throw new InvalidOperationException("The set's comparer does not implement IAlternateEqualityComparer.");
            return new AlternateLookup<TAlternate>(this);
        }

        public bool TryGetAlternateLookup<TAlternate>(out AlternateLookup<TAlternate> lookup) where TAlternate : allows ref struct
        {
            if (_comparer is IAlternateEqualityComparer<TAlternate, T>)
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
                if (_set is null || _set._comparer is not IAlternateEqualityComparer<TAlternate, T> comparer)
                    throw new InvalidOperationException("The set's comparer does not implement IAlternateEqualityComparer.");
                return comparer;
            }

            private int FindIndex(TAlternate item, IAlternateEqualityComparer<TAlternate, T> comparer)
            {
                int mask = _set._items.Length - 1;
                int idx = comparer.GetHashCode(item) & mask;
                while (_set._states[idx] != 0)
                {
                    if (_set._states[idx] == 1 && comparer.Equals(item, _set._items[idx]))
                        return idx;
                    idx = (idx + 1) & mask;
                }
                return -1;
            }

            public bool Contains(TAlternate item) => FindIndex(item, GetComparer()) >= 0;

            public bool TryGetValue(TAlternate equalValue, out T actualValue)
            {
                int idx = FindIndex(equalValue, GetComparer());
                if (idx >= 0)
                {
                    actualValue = _set._items[idx];
                    return true;
                }
                actualValue = default;
                return false;
            }

            public bool Add(TAlternate item)
            {
                var comparer = GetComparer();
                int mask = _set._items.Length - 1;
                int idx = comparer.GetHashCode(item) & mask;
                int firstTomb = -1;
                while (_set._states[idx] != 0)
                {
                    if (_set._states[idx] == 1 && comparer.Equals(item, _set._items[idx]))
                        return false;
                    if (_set._states[idx] == 2 && firstTomb == -1) firstTomb = idx;
                    idx = (idx + 1) & mask;
                }
                T createdItem = comparer.Create(item);
                if ((_set._used + 1) * 4 >= _set._items.Length * 3)
                    return _set.Add(createdItem);
                int target = firstTomb != -1 ? firstTomb : idx;
                if (_set._states[target] == 0) _set._used++;
                _set._states[target] = 1;
                _set._items[target] = createdItem;
                _set._count++;
                return true;
            }

            public bool Remove(TAlternate item)
            {
                int idx = FindIndex(item, GetComparer());
                if (idx < 0) return false;
                _set._states[idx] = 2;
                _set._items[idx] = default;
                _set._count--;
                return true;
            }
        }

        public int EnsureCapacity(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException("capacity");
            if (_items.Length < capacity)
            {
                int cap = _items.Length;
                while (cap < capacity) cap <<= 1;
                Resize(cap);
            }
            return _items.Length;
        }

        public void TrimExcess() => TrimExcess(_count);
        public void TrimExcess(int capacity)
        {
            int cap = 16;
            int min = capacity > _count ? capacity : _count;
            while (cap < min) cap <<= 1;
            if (cap < _items.Length) Resize(cap);
        }

        private void Resize(int newCap)
        {
            T[] oldItems = _items;
            byte[] oldStates = _states;
            Init(newCap);
            for (int i = 0; i < oldItems.Length; i++)
                if (oldStates[i] == 1) Add(oldItems[i]);
        }

        public bool Add(T item)
        {
            if ((_used + 1) * 4 >= _items.Length * 3) Resize(_items.Length * 2);
            int mask = _items.Length - 1;
            int idx = HashItem(item) & mask;
            int firstTomb = -1;

            while (_states[idx] != 0)
            {
                if (_states[idx] == 1 && EqualsItem(_items[idx], item)) return false;
                if (_states[idx] == 2 && firstTomb == -1) firstTomb = idx;
                idx = (idx + 1) & mask;
            }

            int target = firstTomb != -1 ? firstTomb : idx;
            if (_states[target] == 0) _used++;
            _states[target] = 1;
            _items[target] = item;
            _count++;
            return true;
        }

        public bool Contains(T item) => TryGetValue(item, out _);

        public bool TryGetValue(T equalValue, out T actualValue)
        {
            int mask = _items.Length - 1;
            int idx = HashItem(equalValue) & mask;
            while (_states[idx] != 0)
            {
                if (_states[idx] == 1 && EqualsItem(_items[idx], equalValue))
                {
                    actualValue = _items[idx];
                    return true;
                }
                idx = (idx + 1) & mask;
            }
            actualValue = default(T);
            return false;
        }

        public bool Remove(T item)
        {
            int mask = _items.Length - 1;
            int idx = HashItem(item) & mask;
            while (_states[idx] != 0)
            {
                if (_states[idx] == 1 && EqualsItem(_items[idx], item))
                {
                    _states[idx] = 2;
                    _items[idx] = default(T);
                    _count--;
                    return true;
                }
                idx = (idx + 1) & mask;
            }
            return false;
        }

        public int RemoveWhere(Predicate<T> match)
        {
            if (match == null) throw new ArgumentNullException("match");
            int removed = 0;
            for (int i = 0; i < _states.Length; i++)
            {
                if (_states[i] == 1 && match(_items[i]))
                {
                    _states[i] = 2;
                    _items[i] = default(T);
                    _count--;
                    removed++;
                }
            }
            return removed;
        }

        public void Clear()
        {
            for (int i = 0; i < _items.Length; i++)
            {
                _states[i] = 0;
                _items[i] = default(T);
            }
            _count = 0;
            _used = 0;
        }

        public void CopyTo(T[] array) => CopyTo(array, 0, _count);
        public void CopyTo(T[] array, int arrayIndex) => CopyTo(array, arrayIndex, _count);
        public void CopyTo(T[] array, int arrayIndex, int count)
        {
            if (array == null) throw new ArgumentNullException("array");
            int written = 0;
            for (int i = 0; i < _states.Length && written < count; i++)
                if (_states[i] == 1) array[arrayIndex + written++] = _items[i];
        }

        // ── Set Algebra ──────────────────────────────────────────────────────────

        public void UnionWith(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            using var e = other.GetEnumerator();
            while (e.MoveNext()) Add(e.Current);
        }

        public void ExceptWith(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            if (other == this) { Clear(); return; }
            using var e = other.GetEnumerator();
            while (e.MoveNext()) Remove(e.Current);
        }

        public void IntersectWith(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            if (_count == 0 || other == this) return;
            var otherSet = new HashSet<T>(other, _comparer);
            for (int i = 0; i < _states.Length; i++)
            {
                if (_states[i] == 1 && !otherSet.Contains(_items[i]))
                {
                    _states[i] = 2;
                    _items[i] = default(T);
                    _count--;
                }
            }
        }

        public void SymmetricExceptWith(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            if (other == this) { Clear(); return; }
            var seen = new HashSet<T>(other, _comparer);
            foreach (var item in seen)
            {
                if (!Remove(item)) Add(item);
            }
        }

        public bool Overlaps(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            if (_count == 0) return false;
            using var e = other.GetEnumerator();
            while (e.MoveNext()) if (Contains(e.Current)) return true;
            return false;
        }

        public bool IsSubsetOf(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            if (_count == 0) return true;
            var otherSet = new HashSet<T>(other, _comparer);
            for (int i = 0; i < _states.Length; i++)
                if (_states[i] == 1 && !otherSet.Contains(_items[i])) return false;
            return true;
        }

        public bool IsProperSubsetOf(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            var otherSet = new HashSet<T>(other, _comparer);
            return _count < otherSet._count && IsSubsetOf(otherSet);
        }

        public bool IsSupersetOf(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            using var e = other.GetEnumerator();
            while (e.MoveNext()) if (!Contains(e.Current)) return false;
            return true;
        }

        public bool IsProperSupersetOf(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            var otherSet = new HashSet<T>(other, _comparer);
            return _count > otherSet._count && IsSupersetOf(otherSet);
        }

        public bool SetEquals(IEnumerable<T> other)
        {
            if (other == null) throw new ArgumentNullException("other");
            var otherSet = new HashSet<T>(other, _comparer);
            return _count == otherSet._count && IsSubsetOf(otherSet);
        }

        public static IEqualityComparer<HashSet<T>> CreateSetComparer() => new SetEqualityComparer();

        private sealed class SetEqualityComparer : IEqualityComparer<HashSet<T>>
        {
            public bool Equals(HashSet<T> x, HashSet<T> y)
            {
                if (x == y) return true;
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
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => new RefEnumerator(this);

        public struct Enumerator
        {
            private readonly HashSet<T> _set;
            private int _index;

            public Enumerator(HashSet<T> set) { _set = set; _index = -1; }
            public T Current => _set._items[_index];

            public bool MoveNext()
            {
                int len = _set._states.Length;
                while (++_index < len)
                    if (_set._states[_index] == 1) return true;
                return false;
            }
        }

        private sealed class RefEnumerator : IEnumerator<T>
        {
            private readonly HashSet<T> _set;
            private int _index;
            public RefEnumerator(HashSet<T> set) { _set = set; _index = -1; }
            public T Current => _set._items[_index];
            public bool MoveNext()
            {
                int len = _set._states.Length;
                while (++_index < len)
                    if (_set._states[_index] == 1) return true;
                return false;
            }
            public void Reset() => _index = -1;
            public void Dispose() { }
        }
    }
}
