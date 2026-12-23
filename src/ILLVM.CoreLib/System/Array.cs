using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;

namespace System
{
    /// <summary>一维数组基类（由 ARC 自动管理生命周期，提供零装箱泛型 Sort/BinarySearch/Reverse/Find/Fill/Copy/Resize/ConvertAll）。</summary>
    public abstract class Array : Object, Collections.IList
    {
        public static int MaxLength => 0X7FFFFFC7;

        public int Length => RuntimeHelpers.ArrayLength(this);
        public long LongLength => RuntimeHelpers.ArrayLength(this);
        public int Rank => 1;
        public bool IsFixedSize => true;
        public bool IsReadOnly => false;
        public bool IsSynchronized => false;
        public object SyncRoot => this;
        int Collections.ICollection.Count => Length;
        [Runtime.InteropServices.DllImport("illvm_runtime", EntryPoint = "illvm_array_copy_to")]
        private static extern int NativeArrayCopyTo(Array src, Array dst, int dstIndex);

        [Runtime.InteropServices.DllImport("illvm_runtime", EntryPoint = "illvm_array_clone")]
        private static extern Array NativeArrayClone(Array src);

        public void CopyTo(Array array, int index)
        {
            if (array == null) throw new ArgumentNullException("array");
            int rc = NativeArrayCopyTo(this, array, index);
            if (rc == -2) throw new ArgumentOutOfRangeException("index");
            if (rc != 0) throw new ArgumentException("Incompatible array element types.");
        }
        public object Clone() => NativeArrayClone(this);

        object Collections.IList.this[int index]
        {
            get => throw new NotSupportedException("Non-generic IList indexer boxing is forbidden in ILLVM.");
            set => throw new NotSupportedException("Non-generic IList indexer boxing is forbidden in ILLVM.");
        }
        int Collections.IList.Add(object value) => throw new NotSupportedException("Collection is of a fixed size.");
        bool Collections.IList.Contains(object value) => throw new NotSupportedException("Non-generic IList.Contains is forbidden in ILLVM.");
        void Collections.IList.Clear() => throw new NotSupportedException("Non-generic IList.Clear is forbidden in ILLVM.");
        int Collections.IList.IndexOf(object value) => throw new NotSupportedException("Non-generic IList.IndexOf is forbidden in ILLVM.");
        void Collections.IList.Insert(int index, object value) => throw new NotSupportedException("Collection is of a fixed size.");
        void Collections.IList.Remove(object value) => throw new NotSupportedException("Collection is of a fixed size.");
        void Collections.IList.RemoveAt(int index) => throw new NotSupportedException("Collection is of a fixed size.");
        public Collections.IEnumerator GetEnumerator() => ((Collections.IEnumerable)this).GetEnumerator();
        Collections.IEnumerator Collections.IEnumerable.GetEnumerator() => throw new NotSupportedException("Non-generic IEnumerable.GetEnumerator is forbidden in ILLVM.");

        public int GetLength(int dimension)
        {
            if (dimension != 0) throw new IndexOutOfRangeException("dimension");
            return Length;
        }

        public long GetLongLength(int dimension) => GetLength(dimension);

        public int GetLowerBound(int dimension)
        {
            if (dimension != 0) throw new IndexOutOfRangeException("dimension");
            return 0;
        }

        public int GetUpperBound(int dimension)
        {
            if (dimension != 0) throw new IndexOutOfRangeException("dimension");
            return Length - 1;
        }

        public static T[] Empty<T>() => new T[0];

        public static ReadOnlyCollection<T> AsReadOnly<T>(T[] array)
        {
            if (array == null) throw new ArgumentNullException("array");
            return new ReadOnlyCollection<T>(array);
        }

        public static TOutput[] ConvertAll<TInput, TOutput>(TInput[] array, Converter<TInput, TOutput> converter)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (converter == null) throw new ArgumentNullException("converter");
            TOutput[] res = new TOutput[array.Length];
            for (int i = 0; i < array.Length; i++) res[i] = converter(array[i]);
            return res;
        }

        public static void Copy<T>(T[] sourceArray, int sourceIndex, T[] destinationArray, int destinationIndex, int length)
        {
            if (sourceArray == null) throw new ArgumentNullException("sourceArray");
            if (destinationArray == null) throw new ArgumentNullException("destinationArray");
            if (sourceIndex < 0) throw new ArgumentOutOfRangeException("sourceIndex");
            if (destinationIndex < 0) throw new ArgumentOutOfRangeException("destinationIndex");
            if (length < 0) throw new ArgumentOutOfRangeException("length");
            if (sourceIndex + length > sourceArray.Length) throw new ArgumentException("Source array was not long enough.");
            if (destinationIndex + length > destinationArray.Length) throw new ArgumentException("Destination array was not long enough.");
            if (sourceArray == destinationArray && destinationIndex > sourceIndex && destinationIndex < sourceIndex + length)
            {
                for (int i = length - 1; i >= 0; i--)
                    destinationArray[destinationIndex + i] = sourceArray[sourceIndex + i];
            }
            else
            {
                for (int i = 0; i < length; i++)
                    destinationArray[destinationIndex + i] = sourceArray[sourceIndex + i];
            }
        }

        public static void Copy<T>(T[] sourceArray, T[] destinationArray, int length)
            => Copy(sourceArray, 0, destinationArray, 0, length);

        public static void Clear<T>(T[] array, int index, int length)
        {
            if (array == null) throw new ArgumentNullException("array");
            for (int i = 0; i < length; i++)
                array[index + i] = default(T);
        }

        public static void Clear<T>(T[] array)
        {
            if (array == null) throw new ArgumentNullException("array");
            Clear(array, 0, array.Length);
        }

        public static void Fill<T>(T[] array, T value)
        {
            if (array == null) throw new ArgumentNullException("array");
            Fill(array, value, 0, array.Length);
        }

        public static void Fill<T>(T[] array, T value, int startIndex, int count)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (startIndex < 0 || count < 0 || startIndex + count > array.Length)
                throw new ArgumentOutOfRangeException("count");
            for (int i = 0; i < count; i++)
                array[startIndex + i] = value;
        }

        public static void Resize<T>(ref T[] array, int newSize)
        {
            if (newSize < 0) throw new ArgumentOutOfRangeException("newSize");
            T[] next = new T[newSize];
            if (array != null)
            {
                int copyLen = array.Length < newSize ? array.Length : newSize;
                for (int i = 0; i < copyLen; i++) next[i] = array[i];
            }
            array = next;
        }

        public static void Reverse<T>(T[] array)
        {
            if (array == null) throw new ArgumentNullException("array");
            Reverse(array, 0, array.Length);
        }

        public static void Reverse<T>(T[] array, int index, int length)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (index < 0 || length < 0 || index + length > array.Length)
                throw new ArgumentOutOfRangeException("length");
            int i = index;
            int j = index + length - 1;
            while (i < j)
            {
                T tmp = array[i];
                array[i] = array[j];
                array[j] = tmp;
                i++;
                j--;
            }
        }

        public static int IndexOf<T>(T[] array, T value) => IndexOf(array, value, 0, array != null ? array.Length : 0);
        public static int IndexOf<T>(T[] array, T value, int startIndex) => IndexOf(array, value, startIndex, array != null ? array.Length - startIndex : 0);

        public static int IndexOf<T>(T[] array, T value, int startIndex, int count)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (startIndex < 0 || count < 0 || startIndex + count > array.Length)
                throw new ArgumentOutOfRangeException("count");
            int end = startIndex + count;
            for (int i = startIndex; i < end; i++)
                if (CompilerIntrinsics.GenericEquals(array[i], value)) return i;
            return -1;
        }

        public static int LastIndexOf<T>(T[] array, T value)
        {
            if (array == null) throw new ArgumentNullException("array");
            return array.Length == 0 ? -1 : LastIndexOf(array, value, array.Length - 1, array.Length);
        }

        public static int LastIndexOf<T>(T[] array, T value, int startIndex)
        {
            if (array == null) throw new ArgumentNullException("array");
            return array.Length == 0 ? -1 : LastIndexOf(array, value, startIndex, startIndex + 1);
        }

        public static int LastIndexOf<T>(T[] array, T value, int startIndex, int count)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (array.Length == 0) return -1;
            int stop = startIndex - count + 1;
            for (int i = startIndex; i >= stop; i--)
                if (CompilerIntrinsics.GenericEquals(array[i], value)) return i;
            return -1;
        }

        public static bool Exists<T>(T[] array, Predicate<T> match) => FindIndex(array, match) >= 0;

        public static bool TrueForAll<T>(T[] array, Predicate<T> match)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (match == null) throw new ArgumentNullException("match");
            for (int i = 0; i < array.Length; i++)
                if (!match(array[i])) return false;
            return true;
        }

        public static T Find<T>(T[] array, Predicate<T> match)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (match == null) throw new ArgumentNullException("match");
            for (int i = 0; i < array.Length; i++)
                if (match(array[i])) return array[i];
            return default(T);
        }

        public static T FindLast<T>(T[] array, Predicate<T> match)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (match == null) throw new ArgumentNullException("match");
            for (int i = array.Length - 1; i >= 0; i--)
                if (match(array[i])) return array[i];
            return default(T);
        }

        public static int FindIndex<T>(T[] array, Predicate<T> match)
        {
            if (array == null) throw new ArgumentNullException("array");
            return FindIndex(array, 0, array.Length, match);
        }

        public static int FindIndex<T>(T[] array, int startIndex, Predicate<T> match)
        {
            if (array == null) throw new ArgumentNullException("array");
            return FindIndex(array, startIndex, array.Length - startIndex, match);
        }

        public static int FindIndex<T>(T[] array, int startIndex, int count, Predicate<T> match)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (match == null) throw new ArgumentNullException("match");
            if (startIndex < 0 || count < 0 || startIndex + count > array.Length)
                throw new ArgumentOutOfRangeException("count");
            int end = startIndex + count;
            for (int i = startIndex; i < end; i++)
                if (match(array[i])) return i;
            return -1;
        }

        public static int FindLastIndex<T>(T[] array, Predicate<T> match)
        {
            if (array == null) throw new ArgumentNullException("array");
            return array.Length == 0 ? -1 : FindLastIndex(array, array.Length - 1, array.Length, match);
        }

        public static int FindLastIndex<T>(T[] array, int startIndex, Predicate<T> match)
        {
            if (array == null) throw new ArgumentNullException("array");
            return array.Length == 0 ? -1 : FindLastIndex(array, startIndex, startIndex + 1, match);
        }

        public static int FindLastIndex<T>(T[] array, int startIndex, int count, Predicate<T> match)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (match == null) throw new ArgumentNullException("match");
            if (array.Length == 0) return -1;
            int stop = startIndex - count + 1;
            for (int i = startIndex; i >= stop; i--)
                if (match(array[i])) return i;
            return -1;
        }

        public static T[] FindAll<T>(T[] array, Predicate<T> match)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (match == null) throw new ArgumentNullException("match");
            var list = new List<T>();
            for (int i = 0; i < array.Length; i++)
                if (match(array[i])) list.Add(array[i]);
            return list.ToArray();
        }

        public static void ForEach<T>(T[] array, Action<T> action)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (action == null) throw new ArgumentNullException("action");
            for (int i = 0; i < array.Length; i++) action(array[i]);
        }

        public static int BinarySearch<T>(T[] array, T value)
            => BinarySearch(array, 0, array != null ? array.Length : 0, value, null);

        public static int BinarySearch<T>(T[] array, T value, IComparer<T> comparer)
            => BinarySearch(array, 0, array != null ? array.Length : 0, value, comparer);

        public static int BinarySearch<T>(T[] array, int index, int length, T value)
            => BinarySearch(array, index, length, value, null);

        public static int BinarySearch<T>(T[] array, int index, int length, T value, IComparer<T> comparer)
        {
            if (array == null) throw new ArgumentNullException("array");
            int lo = index;
            int hi = index + length - 1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                int cmp = comparer != null ? comparer.Compare(array[mid], value) : CompilerIntrinsics.GenericCompare(array[mid], value);
                if (cmp == 0) return mid;
                if (cmp < 0) lo = mid + 1;
                else hi = mid - 1;
            }
            return ~lo;
        }

        public static void Sort<T>(T[] array)
            => Sort(array, 0, array != null ? array.Length : 0, null);

        public static void Sort<T>(T[] array, IComparer<T> comparer)
            => Sort(array, 0, array != null ? array.Length : 0, comparer);

        public static void Sort<T>(T[] array, int index, int length)
            => Sort(array, index, length, null);

        public static void Sort<T>(T[] array, int index, int length, IComparer<T> comparer)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (length <= 1) return;
            if (comparer == null) QuickSortDefault(array, index, index + length - 1);
            else QuickSortComparer(array, index, index + length - 1, comparer);
        }

        public static void Sort<T>(T[] array, Comparison<T> comparison)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (comparison == null) throw new ArgumentNullException("comparison");
            if (array.Length <= 1) return;
            QuickSortCustom(array, 0, array.Length - 1, comparison);
        }

        public static void Sort<TKey, TValue>(TKey[] keys, TValue[] items)
            => Sort(keys, items, 0, keys != null ? keys.Length : 0, null);

        public static void Sort<TKey, TValue>(TKey[] keys, TValue[] items, IComparer<TKey> comparer)
            => Sort(keys, items, 0, keys != null ? keys.Length : 0, comparer);

        public static void Sort<TKey, TValue>(TKey[] keys, TValue[] items, int index, int length)
            => Sort(keys, items, index, length, null);

        public static void Sort<TKey, TValue>(TKey[] keys, TValue[] items, int index, int length, IComparer<TKey> comparer)
        {
            if (keys == null) throw new ArgumentNullException("keys");
            if (length <= 1) return;
            QuickSortKeyValue(keys, items, index, index + length - 1, comparer);
        }

        private static void QuickSortDefault<T>(T[] arr, int left, int right)
        {
            int i = left, j = right;
            T pivot = arr[left + ((right - left) >> 1)];
            while (i <= j)
            {
                while (CompilerIntrinsics.GenericCompare(arr[i], pivot) < 0) i++;
                while (CompilerIntrinsics.GenericCompare(arr[j], pivot) > 0) j--;
                if (i <= j)
                {
                    T tmp = arr[i]; arr[i] = arr[j]; arr[j] = tmp;
                    i++; j--;
                }
            }
            if (left < j) QuickSortDefault(arr, left, j);
            if (i < right) QuickSortDefault(arr, i, right);
        }

        private static void QuickSortComparer<T>(T[] arr, int left, int right, IComparer<T> cmp)
        {
            int i = left, j = right;
            T pivot = arr[left + ((right - left) >> 1)];
            while (i <= j)
            {
                while (cmp.Compare(arr[i], pivot) < 0) i++;
                while (cmp.Compare(arr[j], pivot) > 0) j--;
                if (i <= j)
                {
                    T tmp = arr[i]; arr[i] = arr[j]; arr[j] = tmp;
                    i++; j--;
                }
            }
            if (left < j) QuickSortComparer(arr, left, j, cmp);
            if (i < right) QuickSortComparer(arr, i, right, cmp);
        }

        private static void QuickSortCustom<T>(T[] arr, int left, int right, Comparison<T> cmp)
        {
            int i = left, j = right;
            T pivot = arr[left + ((right - left) >> 1)];
            while (i <= j)
            {
                while (cmp(arr[i], pivot) < 0) i++;
                while (cmp(arr[j], pivot) > 0) j--;
                if (i <= j)
                {
                    T tmp = arr[i]; arr[i] = arr[j]; arr[j] = tmp;
                    i++; j--;
                }
            }
            if (left < j) QuickSortCustom(arr, left, j, cmp);
            if (i < right) QuickSortCustom(arr, i, right, cmp);
        }

        private static void QuickSortKeyValue<TKey, TValue>(TKey[] keys, TValue[] items, int left, int right, IComparer<TKey> cmp)
        {
            int i = left, j = right;
            TKey pivot = keys[left + ((right - left) >> 1)];
            while (i <= j)
            {
                while ((cmp != null ? cmp.Compare(keys[i], pivot) : CompilerIntrinsics.GenericCompare(keys[i], pivot)) < 0) i++;
                while ((cmp != null ? cmp.Compare(keys[j], pivot) : CompilerIntrinsics.GenericCompare(keys[j], pivot)) > 0) j--;
                if (i <= j)
                {
                    TKey tk = keys[i]; keys[i] = keys[j]; keys[j] = tk;
                    if (items != null) { TValue tv = items[i]; items[i] = items[j]; items[j] = tv; }
                    i++; j--;
                }
            }
            if (left < j) QuickSortKeyValue(keys, items, left, j, cmp);
            if (i < right) QuickSortKeyValue(keys, items, i, right, cmp);
        }
    }

    /// <summary>
    /// 编译器内部辅助：为所有一维数组 T[] 提供 ECMA-335 隐式接口分发实现
    /// （IEnumerable&lt;T&gt;、IReadOnlyCollection&lt;T&gt;、ICollection&lt;T&gt;、IReadOnlyList&lt;T&gt;、IList&lt;T&gt;）。
    /// </summary>
    internal static class ArrayInterfaceHelpers
    {
        public static IEnumerator<T> GetEnumerator<T>(T[] array) => new ArrayEnumerator<T>(array);
        public static Collections.IEnumerator GetNonGenericEnumerator(Array array) => throw new NotSupportedException("Non-generic IEnumerable.GetEnumerator on array is forbidden in ILLVM.");
        public static int GetCount<T>(T[] array) => array.Length;
        public static bool GetIsReadOnly<T>(T[] array) => true;
        public static T GetItem<T>(T[] array, int index)
        {
            if ((uint)index >= (uint)array.Length) throw new IndexOutOfRangeException();
            return array[index];
        }
        public static void SetItem<T>(T[] array, int index, T value)
        {
            if ((uint)index >= (uint)array.Length) throw new IndexOutOfRangeException();
            array[index] = value;
        }
        public static bool Contains<T>(T[] array, T item) => Array.IndexOf(array, item) >= 0;
        public static int IndexOf<T>(T[] array, T item) => Array.IndexOf(array, item);
        public static void CopyTo<T>(T[] array, T[] destination, int arrayIndex) => Array.Copy(array, 0, destination, arrayIndex, array.Length);
        public static void ThrowReadOnly0<T>(T[] array) => throw new NotSupportedException("Collection is of a fixed size.");
        public static void ThrowReadOnly1<T>(T[] array, T item) => throw new NotSupportedException("Collection is of a fixed size.");
        public static bool ThrowReadOnlyBool1<T>(T[] array, T item) => throw new NotSupportedException("Collection is of a fixed size.");
        public static void ThrowReadOnlyInt1<T>(T[] array, int index) => throw new NotSupportedException("Collection is of a fixed size.");
        public static void ThrowReadOnlyInsert<T>(T[] array, int index, T item) => throw new NotSupportedException("Collection is of a fixed size.");

        private sealed class ArrayEnumerator<T> : IEnumerator<T>
        {
            private readonly T[] _array;
            private int _index;
            private T _current;
            public ArrayEnumerator(T[] array) { _array = array; _index = -1; _current = default(T); }
            public T Current => _current;
            public bool MoveNext()
            {
                _index++;
                if (_index < _array.Length) { _current = _array[_index]; return true; }
                _current = default(T);
                return false;
            }
            public void Reset() { _index = -1; _current = default(T); }
            public void Dispose() { }
        }
    }
}

namespace System.Collections.ObjectModel
{
    /// <summary>提供泛型只读集合的包装器（对齐 .NET 11 ReadOnlyCollection&lt;T&gt;）。</summary>
    public class ReadOnlyCollection<T> : IReadOnlyList<T>, IList<T>
    {
        public static ReadOnlyCollection<T> Empty { get; } = new ReadOnlyCollection<T>(Array.Empty<T>());
        private readonly IList<T> _list;

        public ReadOnlyCollection(T[] list)
        {
            if (list == null) throw new ArgumentNullException("list");
            _list = list;
        }

        public ReadOnlyCollection(IList<T> list)
        {
            if (list == null) throw new ArgumentNullException("list");
            _list = list;
        }

        public int Count => _list.Count;
        public bool IsReadOnly => true;
        public T this[int index] => _list[index];
        T IList<T>.this[int index]
        {
            get => _list[index];
            set => throw new NotSupportedException("Collection is read-only.");
        }

        public bool Contains(T value) => _list.Contains(value);
        public int IndexOf(T value) => _list.IndexOf(value);
        public void CopyTo(T[] array, int index) => _list.CopyTo(array, index);
        void ICollection<T>.Add(T item) => throw new NotSupportedException("Collection is read-only.");
        void ICollection<T>.Clear() => throw new NotSupportedException("Collection is read-only.");
        bool ICollection<T>.Remove(T item) => throw new NotSupportedException("Collection is read-only.");
        void IList<T>.Insert(int index, T item) => throw new NotSupportedException("Collection is read-only.");
        void IList<T>.RemoveAt(int index) => throw new NotSupportedException("Collection is read-only.");

        public IEnumerator<T> GetEnumerator() => _list.GetEnumerator();
    }
}
