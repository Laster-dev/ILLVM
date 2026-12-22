using System.Runtime.CompilerServices;
using System.Threading;

namespace System.Collections.Immutable
{
    public static class ImmutableInterlocked
    {
        public static bool Update<T>(ref T location, Func<T, T> transformer) where T : class
        {
            if (transformer == null) throw new ArgumentNullException("transformer");
            bool successful;
            T oldValue = Volatile.Read(ref location);
            do
            {
                T newValue = transformer(oldValue);
                if (ReferenceEquals(oldValue, newValue)) return false;
                T interlockedResult = Interlocked.CompareExchange(ref location, newValue, oldValue);
                successful = ReferenceEquals(oldValue, interlockedResult);
                oldValue = interlockedResult;
            } while (!successful);
            return true;
        }

        public static bool Update<T, TArg>(ref T location, Func<T, TArg, T> transformer, TArg transformerArgument) where T : class
        {
            if (transformer == null) throw new ArgumentNullException("transformer");
            bool successful;
            T oldValue = Volatile.Read(ref location);
            do
            {
                T newValue = transformer(oldValue, transformerArgument);
                if (ReferenceEquals(oldValue, newValue)) return false;
                T interlockedResult = Interlocked.CompareExchange(ref location, newValue, oldValue);
                successful = ReferenceEquals(oldValue, interlockedResult);
                oldValue = interlockedResult;
            } while (!successful);
            return true;
        }

        public static bool Update<T>(ref ImmutableArray<T> location, Func<ImmutableArray<T>, ImmutableArray<T>> transformer)
        {
            if (transformer == null) throw new ArgumentNullException("transformer");
            bool successful;
            T[] oldArray = Volatile.Read(ref Unsafe.AsRef(in location._array));
            do
            {
                ImmutableArray<T> oldVal = new ImmutableArray<T>(oldArray);
                ImmutableArray<T> newVal = transformer(oldVal);
                if (ReferenceEquals(oldArray, newVal._array)) return false;
                T[] interlockedResult = Interlocked.CompareExchange(ref Unsafe.AsRef(in location._array), newVal._array, oldArray);
                successful = ReferenceEquals(oldArray, interlockedResult);
                oldArray = interlockedResult;
            } while (!successful);
            return true;
        }

        public static bool Update<T, TArg>(ref ImmutableArray<T> location, Func<ImmutableArray<T>, TArg, ImmutableArray<T>> transformer, TArg transformerArgument)
        {
            if (transformer == null) throw new ArgumentNullException("transformer");
            bool successful;
            T[] oldArray = Volatile.Read(ref Unsafe.AsRef(in location._array));
            do
            {
                ImmutableArray<T> oldVal = new ImmutableArray<T>(oldArray);
                ImmutableArray<T> newVal = transformer(oldVal, transformerArgument);
                if (ReferenceEquals(oldArray, newVal._array)) return false;
                T[] interlockedResult = Interlocked.CompareExchange(ref Unsafe.AsRef(in location._array), newVal._array, oldArray);
                successful = ReferenceEquals(oldArray, interlockedResult);
                oldArray = interlockedResult;
            } while (!successful);
            return true;
        }

        public static ImmutableArray<T> InterlockedExchange<T>(ref ImmutableArray<T> location, ImmutableArray<T> value)
        {
            T[] prev = Interlocked.Exchange(ref Unsafe.AsRef(in location._array), value._array);
            return new ImmutableArray<T>(prev);
        }

        public static ImmutableArray<T> InterlockedCompareExchange<T>(ref ImmutableArray<T> location, ImmutableArray<T> value, ImmutableArray<T> comparand)
        {
            T[] prev = Interlocked.CompareExchange(ref Unsafe.AsRef(in location._array), value._array, comparand._array);
            return new ImmutableArray<T>(prev);
        }

        public static bool InterlockedInitialize<T>(ref ImmutableArray<T> location, ImmutableArray<T> value)
        {
            return InterlockedCompareExchange(ref location, value, default).IsDefault;
        }

        public static TValue GetOrAdd<TKey, TValue, TArg>(ref ImmutableDictionary<TKey, TValue> location, TKey key, Func<TKey, TArg, TValue> valueFactory, TArg factoryArgument)
        {
            if (valueFactory == null) throw new ArgumentNullException("valueFactory");
            ImmutableDictionary<TKey, TValue> map = Volatile.Read(ref location);
            if (map.TryGetValue(key, out TValue value)) return value;
            value = valueFactory(key, factoryArgument);
            return GetOrAdd(ref location, key, value);
        }

        public static TValue GetOrAdd<TKey, TValue>(ref ImmutableDictionary<TKey, TValue> location, TKey key, Func<TKey, TValue> valueFactory)
        {
            if (valueFactory == null) throw new ArgumentNullException("valueFactory");
            ImmutableDictionary<TKey, TValue> map = Volatile.Read(ref location);
            if (map.TryGetValue(key, out TValue value)) return value;
            value = valueFactory(key);
            return GetOrAdd(ref location, key, value);
        }

        public static TValue GetOrAdd<TKey, TValue>(ref ImmutableDictionary<TKey, TValue> location, TKey key, TValue value)
        {
            ImmutableDictionary<TKey, TValue> oldMap = Volatile.Read(ref location);
            while (true)
            {
                if (oldMap.TryGetValue(key, out TValue existing)) return existing;
                ImmutableDictionary<TKey, TValue> newMap = oldMap.Add(key, value);
                ImmutableDictionary<TKey, TValue> result = Interlocked.CompareExchange(ref location, newMap, oldMap);
                if (ReferenceEquals(oldMap, result)) return value;
                oldMap = result;
            }
        }

        public static TValue AddOrUpdate<TKey, TValue>(ref ImmutableDictionary<TKey, TValue> location, TKey key, Func<TKey, TValue> addValueFactory, Func<TKey, TValue, TValue> updateValueFactory)
        {
            if (addValueFactory == null) throw new ArgumentNullException("addValueFactory");
            if (updateValueFactory == null) throw new ArgumentNullException("updateValueFactory");
            ImmutableDictionary<TKey, TValue> oldMap = Volatile.Read(ref location);
            while (true)
            {
                TValue newValue = oldMap.TryGetValue(key, out TValue oldValue)
                    ? updateValueFactory(key, oldValue)
                    : addValueFactory(key);
                ImmutableDictionary<TKey, TValue> newMap = oldMap.SetItem(key, newValue);
                if (ReferenceEquals(oldMap, newMap)) return newValue;
                ImmutableDictionary<TKey, TValue> result = Interlocked.CompareExchange(ref location, newMap, oldMap);
                if (ReferenceEquals(oldMap, result)) return newValue;
                oldMap = result;
            }
        }

        public static TValue AddOrUpdate<TKey, TValue>(ref ImmutableDictionary<TKey, TValue> location, TKey key, TValue addValue, Func<TKey, TValue, TValue> updateValueFactory)
        {
            if (updateValueFactory == null) throw new ArgumentNullException("updateValueFactory");
            ImmutableDictionary<TKey, TValue> oldMap = Volatile.Read(ref location);
            while (true)
            {
                TValue newValue = oldMap.TryGetValue(key, out TValue oldValue)
                    ? updateValueFactory(key, oldValue)
                    : addValue;
                ImmutableDictionary<TKey, TValue> newMap = oldMap.SetItem(key, newValue);
                if (ReferenceEquals(oldMap, newMap)) return newValue;
                ImmutableDictionary<TKey, TValue> result = Interlocked.CompareExchange(ref location, newMap, oldMap);
                if (ReferenceEquals(oldMap, result)) return newValue;
                oldMap = result;
            }
        }

        public static bool TryAdd<TKey, TValue>(ref ImmutableDictionary<TKey, TValue> location, TKey key, TValue value)
        {
            ImmutableDictionary<TKey, TValue> oldMap = Volatile.Read(ref location);
            while (true)
            {
                if (oldMap.ContainsKey(key)) return false;
                ImmutableDictionary<TKey, TValue> newMap = oldMap.Add(key, value);
                ImmutableDictionary<TKey, TValue> result = Interlocked.CompareExchange(ref location, newMap, oldMap);
                if (ReferenceEquals(oldMap, result)) return true;
                oldMap = result;
            }
        }

        public static bool TryUpdate<TKey, TValue>(ref ImmutableDictionary<TKey, TValue> location, TKey key, TValue newValue, TValue comparisonValue)
        {
            ImmutableDictionary<TKey, TValue> oldMap = Volatile.Read(ref location);
            while (true)
            {
                if (!oldMap.TryGetValue(key, out TValue existing)) return false;
                if (!oldMap.ValueComparer.Equals(existing, comparisonValue)) return false;
                ImmutableDictionary<TKey, TValue> newMap = oldMap.SetItem(key, newValue);
                ImmutableDictionary<TKey, TValue> result = Interlocked.CompareExchange(ref location, newMap, oldMap);
                if (ReferenceEquals(oldMap, result)) return true;
                oldMap = result;
            }
        }

        public static bool TryRemove<TKey, TValue>(ref ImmutableDictionary<TKey, TValue> location, TKey key, out TValue value)
        {
            ImmutableDictionary<TKey, TValue> oldMap = Volatile.Read(ref location);
            while (true)
            {
                if (!oldMap.TryGetValue(key, out value)) return false;
                ImmutableDictionary<TKey, TValue> newMap = oldMap.Remove(key);
                ImmutableDictionary<TKey, TValue> result = Interlocked.CompareExchange(ref location, newMap, oldMap);
                if (ReferenceEquals(oldMap, result)) return true;
                oldMap = result;
            }
        }

        public static bool TryPop<T>(ref ImmutableStack<T> location, out T value)
        {
            ImmutableStack<T> oldStack = Volatile.Read(ref location);
            while (true)
            {
                if (oldStack.IsEmpty)
                {
                    value = default;
                    return false;
                }
                ImmutableStack<T> newStack = oldStack.Pop(out value);
                ImmutableStack<T> result = Interlocked.CompareExchange(ref location, newStack, oldStack);
                if (ReferenceEquals(oldStack, result)) return true;
                oldStack = result;
            }
        }

        public static void Push<T>(ref ImmutableStack<T> location, T value)
        {
            ImmutableStack<T> oldStack = Volatile.Read(ref location);
            while (true)
            {
                ImmutableStack<T> newStack = oldStack.Push(value);
                ImmutableStack<T> result = Interlocked.CompareExchange(ref location, newStack, oldStack);
                if (ReferenceEquals(oldStack, result)) return;
                oldStack = result;
            }
        }

        public static bool TryDequeue<T>(ref ImmutableQueue<T> location, out T value)
        {
            ImmutableQueue<T> oldQueue = Volatile.Read(ref location);
            while (true)
            {
                if (oldQueue.IsEmpty)
                {
                    value = default;
                    return false;
                }
                ImmutableQueue<T> newQueue = oldQueue.Dequeue(out value);
                ImmutableQueue<T> result = Interlocked.CompareExchange(ref location, newQueue, oldQueue);
                if (ReferenceEquals(oldQueue, result)) return true;
                oldQueue = result;
            }
        }

        public static void Enqueue<T>(ref ImmutableQueue<T> location, T value)
        {
            ImmutableQueue<T> oldQueue = Volatile.Read(ref location);
            while (true)
            {
                ImmutableQueue<T> newQueue = oldQueue.Enqueue(value);
                ImmutableQueue<T> result = Interlocked.CompareExchange(ref location, newQueue, oldQueue);
                if (ReferenceEquals(oldQueue, result)) return;
                oldQueue = result;
            }
        }
    }
}
