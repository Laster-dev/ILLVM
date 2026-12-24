using System.Collections.Generic;

namespace System.Linq
{
    /// <summary>表示已排序的序列。</summary>
    public interface IOrderedEnumerable<out TElement> : IEnumerable<TElement>
    {
        IOrderedEnumerable<TElement> CreateOrderedEnumerable<TKey>(
            Func<TElement, TKey> keySelector,
            IComparer<TKey> comparer,
            bool descending);
    }

    internal abstract class EnumerableSorter<TElement>
    {
        internal abstract void ComputeKeys(TElement[] elements, int count);
        internal abstract int CompareAnyKeys(int index1, int index2);

        internal int[] Sort(TElement[] elements, int count)
        {
            ComputeKeys(elements, count);
            int[] map = new int[count];
            for (int i = 0; i < count; i++) map[i] = i;
            QuickSort(map, 0, count - 1);
            return map;
        }

        private void QuickSort(int[] map, int left, int right)
        {
            while (left < right)
            {
                int i = left;
                int j = right;
                int pivot = map[left + ((right - left) >> 1)];
                do
                {
                    while (i < map.Length && CompareKeys(pivot, map[i]) > 0) i++;
                    while (j >= 0 && CompareKeys(pivot, map[j]) < 0) j--;
                    if (i > j) break;
                    if (i < j)
                    {
                        int tmp = map[i];
                        map[i] = map[j];
                        map[j] = tmp;
                    }
                    i++;
                    j--;
                } while (i <= j);

                if (j - left <= right - i)
                {
                    if (left < j) QuickSort(map, left, j);
                    left = i;
                }
                else
                {
                    if (i < right) QuickSort(map, i, right);
                    right = j;
                }
            }
        }

        private int CompareKeys(int index1, int index2)
        {
            int c = CompareAnyKeys(index1, index2);
            if (c != 0) return c;
            return index1 - index2;
        }
    }

    internal sealed class EnumerableSorter<TElement, TKey> : EnumerableSorter<TElement>
    {
        private readonly Func<TElement, TKey> _keySelector;
        private readonly IComparer<TKey> _comparer;
        private readonly bool _descending;
        private readonly EnumerableSorter<TElement> _next;
        private TKey[] _keys;

        internal EnumerableSorter(
            Func<TElement, TKey> keySelector,
            IComparer<TKey> comparer,
            bool descending,
            EnumerableSorter<TElement> next)
        {
            _keySelector = keySelector;
            _comparer = comparer ?? Comparer<TKey>.Default;
            _descending = descending;
            _next = next;
        }

        internal override void ComputeKeys(TElement[] elements, int count)
        {
            _keys = new TKey[count];
            if (_keySelector != null)
            {
                for (int i = 0; i < count; i++)
                    _keys[i] = _keySelector(elements[i]);
            }
            else if (typeof(TElement) == typeof(TKey))
            {
                TKey[] direct = (TKey[])(object)elements;
                for (int i = 0; i < count; i++)
                    _keys[i] = direct[i];
            }
            if (_next != null)
                _next.ComputeKeys(elements, count);
        }

        internal override int CompareAnyKeys(int index1, int index2)
        {
            int c = _comparer.Compare(_keys[index1], _keys[index2]);
            if (c == 0)
            {
                if (_next == null) return 0;
                return _next.CompareAnyKeys(index1, index2);
            }
            return (_descending != (c > 0)) ? 1 : -1;
        }
    }

    internal abstract class OrderedEnumerable<TElement> : IOrderedEnumerable<TElement>
    {
        internal IEnumerable<TElement> _source;

        internal abstract EnumerableSorter<TElement> GetEnumerableSorter(EnumerableSorter<TElement> next);

        public IOrderedEnumerable<TElement> CreateOrderedEnumerable<TKey>(
            Func<TElement, TKey> keySelector,
            IComparer<TKey> comparer,
            bool descending)
        {
            if (keySelector == null) throw new ArgumentNullException(nameof(keySelector));
            return new OrderedEnumerable<TElement, TKey>(_source, keySelector, comparer, descending, this);
        }

        public IEnumerator<TElement> GetEnumerator()
        {
            TElement[] buffer = Enumerable.ToArray(_source);
            int count = buffer.Length;
            if (count > 0)
            {
                EnumerableSorter<TElement> sorter = GetEnumerableSorter(null);
                int[] map = sorter.Sort(buffer, count);
                for (int i = 0; i < count; i++)
                    yield return buffer[map[i]];
            }
        }
    }

    internal sealed class OrderedEnumerable<TElement, TKey> : OrderedEnumerable<TElement>
    {
        private readonly OrderedEnumerable<TElement> _parent;
        private readonly Func<TElement, TKey> _keySelector;
        private readonly IComparer<TKey> _comparer;
        private readonly bool _descending;

        internal OrderedEnumerable(
            IEnumerable<TElement> source,
            Func<TElement, TKey> keySelector,
            IComparer<TKey> comparer,
            bool descending,
            OrderedEnumerable<TElement> parent)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            _source = source;
            _parent = parent;
            _keySelector = keySelector;
            _comparer = comparer ?? Comparer<TKey>.Default;
            _descending = descending;
        }

        internal override EnumerableSorter<TElement> GetEnumerableSorter(EnumerableSorter<TElement> next)
        {
            EnumerableSorter<TElement> sorter = new EnumerableSorter<TElement, TKey>(_keySelector, _comparer, _descending, next);
            if (_parent != null)
                sorter = _parent.GetEnumerableSorter(sorter);
            return sorter;
        }
    }
}
