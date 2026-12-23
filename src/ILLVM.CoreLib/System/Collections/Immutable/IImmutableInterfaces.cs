using System.Collections.Generic;

namespace System.Collections.Immutable
{
    public interface IImmutableList<T> : IReadOnlyList<T>
    {
        IImmutableList<T> Add(T value);
        IImmutableList<T> AddRange(IEnumerable<T> items);
        IImmutableList<T> Clear();
        int IndexOf(T item, int index, int count, IEqualityComparer<T> equalityComparer);
        IImmutableList<T> Insert(int index, T element);
        IImmutableList<T> InsertRange(int index, IEnumerable<T> items);
        int LastIndexOf(T item, int index, int count, IEqualityComparer<T> equalityComparer);
        IImmutableList<T> Remove(T value, IEqualityComparer<T> equalityComparer);
        IImmutableList<T> RemoveAll(Predicate<T> match);
        IImmutableList<T> RemoveAt(int index);
        IImmutableList<T> RemoveRange(IEnumerable<T> items, IEqualityComparer<T> equalityComparer);
        IImmutableList<T> RemoveRange(int index, int count);
        IImmutableList<T> Replace(T oldValue, T newValue, IEqualityComparer<T> equalityComparer);
        IImmutableList<T> SetItem(int index, T value);
    }

    public interface IImmutableDictionary<TKey, TValue> : IReadOnlyDictionary<TKey, TValue>
    {
        IImmutableDictionary<TKey, TValue> Add(TKey key, TValue value);
        IImmutableDictionary<TKey, TValue> AddRange(IEnumerable<KeyValuePair<TKey, TValue>> pairs);
        IImmutableDictionary<TKey, TValue> Clear();
        bool Contains(KeyValuePair<TKey, TValue> pair);
        IImmutableDictionary<TKey, TValue> Remove(TKey key);
        IImmutableDictionary<TKey, TValue> RemoveRange(IEnumerable<TKey> keys);
        IImmutableDictionary<TKey, TValue> SetItem(TKey key, TValue value);
        IImmutableDictionary<TKey, TValue> SetItems(IEnumerable<KeyValuePair<TKey, TValue>> items);
        bool TryGetKey(TKey equalKey, out TKey actualKey);
    }

    public interface IImmutableSet<T> : IReadOnlySet<T>
    {
        IImmutableSet<T> Add(T value);
        IImmutableSet<T> Clear();
        new bool Contains(T value);
        IImmutableSet<T> Except(IEnumerable<T> other);
        IImmutableSet<T> Intersect(IEnumerable<T> other);
        new bool IsProperSubsetOf(IEnumerable<T> other);
        new bool IsProperSupersetOf(IEnumerable<T> other);
        new bool IsSubsetOf(IEnumerable<T> other);
        new bool IsSupersetOf(IEnumerable<T> other);
        new bool Overlaps(IEnumerable<T> other);
        IImmutableSet<T> Remove(T value);
        new bool SetEquals(IEnumerable<T> other);
        IImmutableSet<T> SymmetricExcept(IEnumerable<T> other);
        bool TryGetValue(T equalValue, out T actualValue);
        IImmutableSet<T> Union(IEnumerable<T> other);
    }

    public interface IImmutableQueue<T> : IEnumerable<T>
    {
        bool IsEmpty { get; }
        IImmutableQueue<T> Clear();
        IImmutableQueue<T> Dequeue();
        IImmutableQueue<T> Enqueue(T value);
        T Peek();
    }

    public interface IImmutableStack<T> : IEnumerable<T>
    {
        bool IsEmpty { get; }
        IImmutableStack<T> Clear();
        T Peek();
        IImmutableStack<T> Pop();
        IImmutableStack<T> Push(T value);
    }
}
