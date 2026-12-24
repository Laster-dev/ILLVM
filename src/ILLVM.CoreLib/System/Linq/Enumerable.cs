using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace System.Linq
{
    /// <summary>
    /// 提供一组用于查询实现 <see cref="IEnumerable{T}"/> 的对象的 static 方法（100% 延迟求值与 .NET 11 签名对齐）。
    /// </summary>
    public static partial class Enumerable
    {
        private static class EmptyEnumerable<TResult>
        {
            internal static readonly TResult[] Instance = new TResult[0];
        }

        public static IEnumerable<TResult> Empty<TResult>() => EmptyEnumerable<TResult>.Instance;

        public static IEnumerable<TSource> AsEnumerable<TSource>(this IEnumerable<TSource> source) => source;

        public static IEnumerable<int> Range(int start, int count)
        {
            long max = ((long)start) + count - 1;
            if (count < 0 || max > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(count));
            if (count == 0) return Empty<int>();
            return new RangeIteratorImpl(start, count);
        }

        public static IEnumerable<TResult> Repeat<TResult>(TResult element, int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (count == 0) return Empty<TResult>();
            return new RepeatIteratorImpl<TResult>(element, count);
        }

        internal interface IIListProvider<TElement>
        {
            int GetCount(bool onlyIfCheap);
            bool TryElementAt(int index, out TElement element);
        }

        private sealed class RangeIteratorImpl : IEnumerable<int>, IIListProvider<int>
        {
            private readonly int _start;
            private readonly int _count;
            public RangeIteratorImpl(int start, int count) { _start = start; _count = count; }
            public int GetCount(bool onlyIfCheap) => _count;
            public bool TryElementAt(int index, out int element)
            {
                if ((uint)index < (uint)_count) { element = _start + index; return true; }
                element = 0; return false;
            }
            public IEnumerator<int> GetEnumerator()
            {
                for (int i = 0; i < _count; i++)
                    yield return _start + i;
            }
            Collections.IEnumerator Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        }

        internal sealed class RepeatIteratorImpl<TResult> : IEnumerable<TResult>, IEnumerator<TResult>, IList<TResult>, IReadOnlyList<TResult>, IIListProvider<TResult>
        {
            internal readonly TResult _element;
            internal readonly int _count;
            private int _state; // 0 = initial, 1 = iterating, -1 = disposed/done
            private int _index;
            private TResult _current;

            public RepeatIteratorImpl(TResult element, int count)
            {
                _element = element;
                _count = count;
                _state = 0;
                _index = 0;
            }

            public int GetCount(bool onlyIfCheap) => _count;
            public bool TryElementAt(int index, out TResult element)
            {
                if ((uint)index < (uint)_count) { element = _element; return true; }
                element = default; return false;
            }

            public IEnumerator<TResult> GetEnumerator()
            {
                if (_state == 0)
                {
                    _state = 1;
                    _index = 0;
                    return this;
                }
                var clone = new RepeatIteratorImpl<TResult>(_element, _count);
                clone._state = 1;
                return clone;
            }

            Collections.IEnumerator Collections.IEnumerable.GetEnumerator() => GetEnumerator();

            public TResult Current => _current;
            object Collections.IEnumerator.Current => _current;

            public bool MoveNext()
            {
                if (_state == 1 && _index < _count)
                {
                    _current = _element;
                    _index++;
                    return true;
                }
                _state = -1;
                _current = default;
                return false;
            }

            public void Reset() => throw new NotSupportedException();
            public void Dispose()
            {
                _state = -1;
                _current = default;
            }

            int ICollection<TResult>.Count => _count;
            int IReadOnlyCollection<TResult>.Count => _count;
            bool ICollection<TResult>.IsReadOnly => true;
            TResult IReadOnlyList<TResult>.this[int index]
            {
                get
                {
                    if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException(nameof(index));
                    return _element;
                }
            }
            TResult IList<TResult>.this[int index]
            {
                get
                {
                    if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException(nameof(index));
                    return _element;
                }
                set => throw new NotSupportedException();
            }
            int IList<TResult>.IndexOf(TResult item) => _count > 0 && EqualityComparer<TResult>.Default.Equals(_element, item) ? 0 : -1;
            void IList<TResult>.Insert(int index, TResult item) => throw new NotSupportedException();
            void IList<TResult>.RemoveAt(int index) => throw new NotSupportedException();
            void ICollection<TResult>.Add(TResult item) => throw new NotSupportedException();
            void ICollection<TResult>.Clear() => throw new NotSupportedException();
            bool ICollection<TResult>.Contains(TResult item) => _count > 0 && EqualityComparer<TResult>.Default.Equals(_element, item);
            void ICollection<TResult>.CopyTo(TResult[] array, int arrayIndex)
            {
                if (array == null) throw new ArgumentNullException(nameof(array));
                if (arrayIndex < 0) throw new ArgumentOutOfRangeException(nameof(arrayIndex));
                if (array.Length - arrayIndex < _count) throw new ArgumentException("Destination array is not long enough.");
                for (int i = 0; i < _count; i++) array[arrayIndex + i] = _element;
            }
            bool ICollection<TResult>.Remove(TResult item) => throw new NotSupportedException();
        }

        public static IEnumerable<T> Sequence<T>(T start, T endInclusive, T step)
        {
            if (typeof(T) == typeof(int))
            {
                int s = Unsafe.As<T, int>(ref start);
                int e = Unsafe.As<T, int>(ref endInclusive);
                int d = Unsafe.As<T, int>(ref step);
                if (d == 0) throw new ArgumentOutOfRangeException(nameof(step));
                return SequenceInt32<T>(s, e, d);
            }
            if (typeof(T) == typeof(long))
            {
                long s = Unsafe.As<T, long>(ref start);
                long e = Unsafe.As<T, long>(ref endInclusive);
                long d = Unsafe.As<T, long>(ref step);
                if (d == 0) throw new ArgumentOutOfRangeException(nameof(step));
                return SequenceInt64<T>(s, e, d);
            }
            if (typeof(T) == typeof(double))
            {
                double s = Unsafe.As<T, double>(ref start);
                double e = Unsafe.As<T, double>(ref endInclusive);
                double d = Unsafe.As<T, double>(ref step);
                if (d == 0.0 || double.IsNaN(d)) throw new ArgumentOutOfRangeException(nameof(step));
                return SequenceDouble<T>(s, e, d);
            }
            if (typeof(T) == typeof(float))
            {
                float s = Unsafe.As<T, float>(ref start);
                float e = Unsafe.As<T, float>(ref endInclusive);
                float d = Unsafe.As<T, float>(ref step);
                if (d == 0.0f || float.IsNaN(d)) throw new ArgumentOutOfRangeException(nameof(step));
                return SequenceSingle<T>(s, e, d);
            }
            if (typeof(T) == typeof(decimal))
            {
                decimal s = Unsafe.As<T, decimal>(ref start);
                decimal e = Unsafe.As<T, decimal>(ref endInclusive);
                decimal d = Unsafe.As<T, decimal>(ref step);
                if (d == 0m) throw new ArgumentOutOfRangeException(nameof(step));
                return SequenceDecimal<T>(s, e, d);
            }
            throw new NotSupportedException("Sequence<T> is only supported for primitive numeric types.");
        }

        private static IEnumerable<T> SequenceInt32<T>(int start, int endInclusive, int step)
        {
            if (step > 0)
            {
                if (start <= endInclusive)
                {
                    long cur = start;
                    while (cur <= endInclusive)
                    {
                        int v = (int)cur;
                        yield return Unsafe.As<int, T>(ref v);
                        cur += step;
                    }
                }
            }
            else
            {
                if (start >= endInclusive)
                {
                    long cur = start;
                    while (cur >= endInclusive)
                    {
                        int v = (int)cur;
                        yield return Unsafe.As<int, T>(ref v);
                        cur += step;
                    }
                }
            }
        }

        private static IEnumerable<T> SequenceInt64<T>(long start, long endInclusive, long step)
        {
            if (step > 0)
            {
                long cur = start;
                while (cur <= endInclusive)
                {
                    yield return Unsafe.As<long, T>(ref cur);
                    if (endInclusive - step < cur) break;
                    cur += step;
                }
            }
            else
            {
                long cur = start;
                while (cur >= endInclusive)
                {
                    yield return Unsafe.As<long, T>(ref cur);
                    if (endInclusive - step > cur) break;
                    cur += step;
                }
            }
        }

        private static IEnumerable<T> SequenceDouble<T>(double start, double endInclusive, double step)
        {
            if (double.IsNaN(start) || double.IsNaN(endInclusive)) yield break;
            double cur = start;
            if (step > 0)
            {
                while (cur <= endInclusive)
                {
                    yield return Unsafe.As<double, T>(ref cur);
                    cur += step;
                }
            }
            else
            {
                while (cur >= endInclusive)
                {
                    yield return Unsafe.As<double, T>(ref cur);
                    cur += step;
                }
            }
        }

        private static IEnumerable<T> SequenceSingle<T>(float start, float endInclusive, float step)
        {
            if (float.IsNaN(start) || float.IsNaN(endInclusive)) yield break;
            float cur = start;
            if (step > 0)
            {
                while (cur <= endInclusive)
                {
                    yield return Unsafe.As<float, T>(ref cur);
                    cur += step;
                }
            }
            else
            {
                while (cur >= endInclusive)
                {
                    yield return Unsafe.As<float, T>(ref cur);
                    cur += step;
                }
            }
        }

        private static IEnumerable<T> SequenceDecimal<T>(decimal start, decimal endInclusive, decimal step)
        {
            decimal cur = start;
            if (step > 0m)
            {
                while (cur <= endInclusive)
                {
                    yield return Unsafe.As<decimal, T>(ref cur);
                    cur += step;
                }
            }
            else
            {
                while (cur >= endInclusive)
                {
                    yield return Unsafe.As<decimal, T>(ref cur);
                    cur += step;
                }
            }
        }

        public static IEnumerable<T> InfiniteSequence<T>(T start, T step)
        {
            if (typeof(T) == typeof(int))
            {
                int s = Unsafe.As<T, int>(ref start);
                int d = Unsafe.As<T, int>(ref step);
                return InfiniteInt32<T>(s, d);
            }
            if (typeof(T) == typeof(long))
            {
                long s = Unsafe.As<T, long>(ref start);
                long d = Unsafe.As<T, long>(ref step);
                return InfiniteInt64<T>(s, d);
            }
            if (typeof(T) == typeof(double))
            {
                double s = Unsafe.As<T, double>(ref start);
                double d = Unsafe.As<T, double>(ref step);
                return InfiniteDouble<T>(s, d);
            }
            if (typeof(T) == typeof(float))
            {
                float s = Unsafe.As<T, float>(ref start);
                float d = Unsafe.As<T, float>(ref step);
                return InfiniteSingle<T>(s, d);
            }
            if (typeof(T) == typeof(decimal))
            {
                decimal s = Unsafe.As<T, decimal>(ref start);
                decimal d = Unsafe.As<T, decimal>(ref step);
                return InfiniteDecimal<T>(s, d);
            }
            throw new NotSupportedException("InfiniteSequence<T> is only supported for primitive numeric types.");
        }

        private static IEnumerable<T> InfiniteInt32<T>(int start, int step)
        {
            int cur = start;
            while (true)
            {
                int v = cur;
                yield return Unsafe.As<int, T>(ref v);
                cur = unchecked(cur + step);
            }
        }

        private static IEnumerable<T> InfiniteInt64<T>(long start, long step)
        {
            long cur = start;
            while (true)
            {
                long v = cur;
                yield return Unsafe.As<long, T>(ref v);
                cur = unchecked(cur + step);
            }
        }

        private static IEnumerable<T> InfiniteDouble<T>(double start, double step)
        {
            double cur = start;
            while (true)
            {
                double v = cur;
                yield return Unsafe.As<double, T>(ref v);
                cur += step;
            }
        }

        private static IEnumerable<T> InfiniteSingle<T>(float start, float step)
        {
            float cur = start;
            while (true)
            {
                float v = cur;
                yield return Unsafe.As<float, T>(ref v);
                cur += step;
            }
        }

        private static IEnumerable<T> InfiniteDecimal<T>(decimal start, decimal step)
        {
            decimal cur = start;
            while (true)
            {
                decimal v = cur;
                yield return Unsafe.As<decimal, T>(ref v);
                cur += step;
            }
        }

        public static IEnumerable<TSource> DefaultIfEmpty<TSource>(this IEnumerable<TSource> source)
            => DefaultIfEmpty(source, default);

        public static IEnumerable<TSource> DefaultIfEmpty<TSource>(this IEnumerable<TSource> source, TSource defaultValue)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return DefaultIfEmptyIterator(source, defaultValue);
        }

        private static IEnumerable<TSource> DefaultIfEmptyIterator<TSource>(IEnumerable<TSource> source, TSource defaultValue)
        {
            bool any = false;
            foreach (TSource item in source)
            {
                any = true;
                yield return item;
            }
            if (!any) yield return defaultValue;
        }

        public static IEnumerable<TSource> Append<TSource>(this IEnumerable<TSource> source, TSource element)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (source is AppendPrependNIterator<TSource> ap)
                return ap.Append(element);
            return new AppendPrependNIterator<TSource>(source, null, 0, new AppendPrependNode<TSource>(element, null), 1);
        }

        public static IEnumerable<TSource> Prepend<TSource>(this IEnumerable<TSource> source, TSource element)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (source is AppendPrependNIterator<TSource> ap)
                return ap.Prepend(element);
            return new AppendPrependNIterator<TSource>(source, new AppendPrependNode<TSource>(element, null), 1, null, 0);
        }

        private sealed class AppendPrependNode<T>
        {
            public readonly T Value;
            public readonly AppendPrependNode<T> Next;
            public AppendPrependNode(T value, AppendPrependNode<T> next) { Value = value; Next = next; }
        }

        private sealed class AppendPrependNIterator<TSource> : IEnumerable<TSource>, IIListProvider<TSource>
        {
            private readonly IEnumerable<TSource> _source;
            private readonly AppendPrependNode<TSource> _prepends;
            private readonly int _prependCount;
            private readonly AppendPrependNode<TSource> _appends;
            private readonly int _appendCount;

            public AppendPrependNIterator(
                IEnumerable<TSource> source,
                AppendPrependNode<TSource> prepends, int prependCount,
                AppendPrependNode<TSource> appends, int appendCount)
            {
                _source = source;
                _prepends = prepends;
                _prependCount = prependCount;
                _appends = appends;
                _appendCount = appendCount;
            }

            public AppendPrependNIterator<TSource> Append(TSource element)
                => new AppendPrependNIterator<TSource>(_source, _prepends, _prependCount, new AppendPrependNode<TSource>(element, _appends), _appendCount + 1);

            public AppendPrependNIterator<TSource> Prepend(TSource element)
                => new AppendPrependNIterator<TSource>(_source, new AppendPrependNode<TSource>(element, _prepends), _prependCount + 1, _appends, _appendCount);

            public int GetCount(bool onlyIfCheap)
            {
                int sc;
                if (_source is ICollection<TSource> col) sc = col.Count;
                else if (_source is IReadOnlyCollection<TSource> rcol) sc = rcol.Count;
                else if (_source is IIListProvider<TSource> lp) sc = lp.GetCount(onlyIfCheap);
                else if (onlyIfCheap) return -1;
                else sc = Enumerable.Count(_source);
                if (sc < 0) return -1;
                long total = (long)_prependCount + sc + _appendCount;
                if (total > int.MaxValue) throw new OverflowException();
                return (int)total;
            }

            public bool TryElementAt(int index, out TSource element)
            {
                if (index < 0) { element = default; return false; }
                if (index < _prependCount)
                {
                    var node = _prepends;
                    for (int i = 0; i < index; i++) node = node.Next;
                    element = node.Value;
                    return true;
                }

                int rem = index - _prependCount;
                int sc = _source is ICollection<TSource> col ? col.Count
                       : _source is IReadOnlyCollection<TSource> rcol ? rcol.Count
                       : _source is IIListProvider<TSource> lp ? lp.GetCount(onlyIfCheap: true)
                       : -1;
                if (sc >= 0)
                {
                    if (rem < sc)
                    {
                        if (_source is IIListProvider<TSource> lp2) return lp2.TryElementAt(rem, out element);
                        if (_source is IList<TSource> list) { element = list[rem]; return true; }
                        if (_source is IReadOnlyList<TSource> rlist) { element = rlist[rem]; return true; }
                    }
                    rem -= sc;
                }
                else
                {
                    foreach (TSource item in _source)
                    {
                        if (rem == 0) { element = item; return true; }
                        rem--;
                    }
                }

                if (rem < _appendCount)
                {
                    int steps = _appendCount - 1 - rem;
                    var node = _appends;
                    for (int i = 0; i < steps; i++) node = node.Next;
                    element = node.Value;
                    return true;
                }

                element = default;
                return false;
            }

            public IEnumerator<TSource> GetEnumerator()
                => new Enumerator(_source, _prepends, _appends, _appendCount);

            Collections.IEnumerator Collections.IEnumerable.GetEnumerator() => GetEnumerator();

            private sealed class Enumerator : IEnumerator<TSource>
            {
                private readonly IEnumerable<TSource> _source;
                private AppendPrependNode<TSource> _prependCur;
                private readonly AppendPrependNode<TSource> _appends;
                private readonly int _appendCount;
                private IEnumerator<TSource> _sourceEnum;
                private TSource[] _appendTail;
                private int _appendIdx;
                private int _state; // 0 = prepends, 1 = source, 2 = appends, 3 = done
                private TSource _current;

                public Enumerator(IEnumerable<TSource> source, AppendPrependNode<TSource> prepends, AppendPrependNode<TSource> appends, int appendCount)
                {
                    _source = source;
                    _prependCur = prepends;
                    _appends = appends;
                    _appendCount = appendCount;
                    _state = 0;
                }

                public TSource Current => _current;
                object Collections.IEnumerator.Current => _current;

                public bool MoveNext()
                {
                    if (_state == 0)
                    {
                        if (_prependCur != null)
                        {
                            _current = _prependCur.Value;
                            _prependCur = _prependCur.Next;
                            return true;
                        }
                        _sourceEnum = _source.GetEnumerator();
                        _state = 1;
                    }
                    if (_state == 1)
                    {
                        if (_sourceEnum.MoveNext())
                        {
                            _current = _sourceEnum.Current;
                            return true;
                        }
                        _sourceEnum.Dispose();
                        _sourceEnum = null;
                        if (_appendCount > 0)
                        {
                            _appendTail = new TSource[_appendCount];
                            var a = _appends;
                            for (int i = _appendCount - 1; i >= 0; i--)
                            {
                                _appendTail[i] = a.Value;
                                a = a.Next;
                            }
                            _appendIdx = 0;
                            _state = 2;
                        }
                        else
                        {
                            _state = 3;
                            return false;
                        }
                    }
                    if (_state == 2)
                    {
                        if (_appendIdx < _appendCount)
                        {
                            _current = _appendTail[_appendIdx++];
                            return true;
                        }
                        _state = 3;
                    }
                    return false;
                }

                public void Reset() => throw new NotSupportedException();

                public void Dispose()
                {
                    _sourceEnum?.Dispose();
                    _sourceEnum = null;
                    _state = 3;
                }
            }
        }

        public static IEnumerable<TSource> Concat<TSource>(this IEnumerable<TSource> first, IEnumerable<TSource> second)
        {
            if (first == null) throw new ArgumentNullException(nameof(first));
            if (second == null) throw new ArgumentNullException(nameof(second));
            if (first is ConcatNIterator<TSource> prev)
                return prev.ConcatWith(second);
            return new ConcatNIterator<TSource>(first, second);
        }

        private sealed class ConcatNIterator<TSource> : IEnumerable<TSource>, IIListProvider<TSource>
        {
            private const int BlockSize = 64;
            private readonly ConcatNIterator<TSource> _previous;
            private readonly IEnumerable<TSource>[] _block;
            private readonly int _blockCount;
            private readonly int _totalNodes;

            public ConcatNIterator(IEnumerable<TSource> first, IEnumerable<TSource> second)
            {
                _previous = null;
                _block = new IEnumerable<TSource>[BlockSize];
                _block[0] = first;
                _block[1] = second;
                _blockCount = 2;
                _totalNodes = 2;
            }

            private ConcatNIterator(ConcatNIterator<TSource> previous, IEnumerable<TSource>[] block, int blockCount, int totalNodes)
            {
                _previous = previous;
                _block = block;
                _blockCount = blockCount;
                _totalNodes = totalNodes;
            }

            public ConcatNIterator<TSource> ConcatWith(IEnumerable<TSource> next)
            {
                if (_blockCount < BlockSize)
                {
                    var nb = new IEnumerable<TSource>[_blockCount + 1 <= 8 ? 8 : BlockSize];
                    if (_block.Length >= _blockCount + 1)
                    {
                        // Immutable copy of current block if <= 8 or full block
                    }
                    var copy = new IEnumerable<TSource>[_blockCount + 1];
                    Array.Copy(_block, 0, copy, 0, _blockCount);
                    copy[_blockCount] = next;
                    return new ConcatNIterator<TSource>(_previous, copy, _blockCount + 1, _totalNodes + 1);
                }
                return new ConcatNIterator<TSource>(this, new IEnumerable<TSource>[] { next }, 1, _totalNodes + 1);
            }

            private IEnumerable<TSource>[] FlattenSources()
            {
                var arr = new IEnumerable<TSource>[_totalNodes];
                int pos = _totalNodes;
                for (var cur = this; cur != null; cur = cur._previous)
                {
                    pos -= cur._blockCount;
                    Array.Copy(cur._block, 0, arr, pos, cur._blockCount);
                }
                return arr;
            }

            public int GetCount(bool onlyIfCheap)
            {
                long total = 0;
                for (var cur = this; cur != null; cur = cur._previous)
                {
                    for (int i = cur._blockCount - 1; i >= 0; i--)
                    {
                        var s = cur._block[i];
                        int c;
                        if (s is ICollection<TSource> col) c = col.Count;
                        else if (s is IReadOnlyCollection<TSource> rcol) c = rcol.Count;
                        else if (s is IIListProvider<TSource> lp) c = lp.GetCount(onlyIfCheap);
                        else if (onlyIfCheap) return -1;
                        else c = Enumerable.Count(s);
                        if (c < 0) return -1;
                        total += c;
                        if (total > int.MaxValue) throw new OverflowException();
                    }
                }
                return (int)total;
            }

            public bool TryElementAt(int index, out TSource element)
            {
                if (index < 0) { element = default; return false; }
                var sources = FlattenSources();
                int remaining = index;
                for (int i = 0; i < sources.Length; i++)
                {
                    var s = sources[i];
                    int c = s is ICollection<TSource> col ? col.Count
                          : s is IReadOnlyCollection<TSource> rcol ? rcol.Count
                          : s is IIListProvider<TSource> lp ? lp.GetCount(onlyIfCheap: true)
                          : -1;
                    if (c >= 0)
                    {
                        if (remaining < c)
                        {
                            if (s is IIListProvider<TSource> lp2) return lp2.TryElementAt(remaining, out element);
                            if (s is IList<TSource> list) { element = list[remaining]; return true; }
                            if (s is IReadOnlyList<TSource> rlist) { element = rlist[remaining]; return true; }
                        }
                        remaining -= c;
                        continue;
                    }
                    foreach (TSource item in s)
                    {
                        if (remaining == 0) { element = item; return true; }
                        remaining--;
                    }
                }
                element = default;
                return false;
            }

            public IEnumerator<TSource> GetEnumerator()
            {
                var sources = FlattenSources();
                for (int i = 0; i < sources.Length; i++)
                {
                    using var e = sources[i].GetEnumerator();
                    while (e.MoveNext())
                        yield return e.Current;
                }
            }

            Collections.IEnumerator Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        }

        public static IEnumerable<TSource> Reverse<TSource>(this IEnumerable<TSource> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return ReverseIterator(source);
        }

        public static IEnumerable<TSource> Reverse<TSource>(this TSource[] source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return ReverseArrayIterator(source);
        }

        private static IEnumerable<TSource> ReverseIterator<TSource>(IEnumerable<TSource> source)
        {
            TSource[] arr = ToArray(source);
            for (int i = arr.Length - 1; i >= 0; i--)
                yield return arr[i];
        }

        private static IEnumerable<TSource> ReverseArrayIterator<TSource>(TSource[] source)
        {
            for (int i = source.Length - 1; i >= 0; i--)
                yield return source[i];
        }

        public static IEnumerable<TSource> Shuffle<TSource>(this IEnumerable<TSource> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return ShuffleIterator(source);
        }

        private static IEnumerable<TSource> ShuffleIterator<TSource>(IEnumerable<TSource> source)
        {
            TSource[] arr = ToArray(source);
            Random rng = Random.Shared;
            for (int i = arr.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                TSource tmp = arr[i];
                arr[i] = arr[j];
                arr[j] = tmp;
            }
            for (int i = 0; i < arr.Length; i++)
                yield return arr[i];
        }

        public static IEnumerable<TSource[]> Chunk<TSource>(this IEnumerable<TSource> source, int size)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (size <= 0) throw new ArgumentOutOfRangeException(nameof(size));
            return ChunkIterator(source, size);
        }

        private static IEnumerable<TSource[]> ChunkIterator<TSource>(IEnumerable<TSource> source, int size)
        {
            var buf = new List<TSource>(size > 4 ? 4 : size);
            foreach (TSource item in source)
            {
                buf.Add(item);
                if (buf.Count == size)
                {
                    yield return buf.ToArray();
                    buf.Clear();
                }
            }
            if (buf.Count > 0) yield return buf.ToArray();
        }

        public static IEnumerable<(int Index, TSource Item)> Index<TSource>(this IEnumerable<TSource> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return IndexIterator(source);
        }

        private static IEnumerable<(int Index, TSource Item)> IndexIterator<TSource>(IEnumerable<TSource> source)
        {
            int i = 0;
            foreach (TSource item in source)
                yield return (i++, item);
        }

        public static IEnumerable<(TFirst First, TSecond Second)> Zip<TFirst, TSecond>(this IEnumerable<TFirst> first, IEnumerable<TSecond> second)
        {
            if (first == null) throw new ArgumentNullException(nameof(first));
            if (second == null) throw new ArgumentNullException(nameof(second));
            return Zip2TupleIterator(first, second);
        }

        private static IEnumerable<(TFirst First, TSecond Second)> Zip2TupleIterator<TFirst, TSecond>(IEnumerable<TFirst> first, IEnumerable<TSecond> second)
        {
            using (IEnumerator<TFirst> e1 = first.GetEnumerator())
            using (IEnumerator<TSecond> e2 = second.GetEnumerator())
            {
                while (e1.MoveNext() && e2.MoveNext())
                    yield return (e1.Current, e2.Current);
            }
        }

        public static IEnumerable<TResult> Zip<TFirst, TSecond, TResult>(this IEnumerable<TFirst> first, IEnumerable<TSecond> second, Func<TFirst, TSecond, TResult> resultSelector)
        {
            if (first == null) throw new ArgumentNullException(nameof(first));
            if (second == null) throw new ArgumentNullException(nameof(second));
            if (resultSelector == null) throw new ArgumentNullException(nameof(resultSelector));
            return Zip2SelectorIterator(first, second, resultSelector);
        }

        private static IEnumerable<TResult> Zip2SelectorIterator<TFirst, TSecond, TResult>(IEnumerable<TFirst> first, IEnumerable<TSecond> second, Func<TFirst, TSecond, TResult> resultSelector)
        {
            using (IEnumerator<TFirst> e1 = first.GetEnumerator())
            using (IEnumerator<TSecond> e2 = second.GetEnumerator())
            {
                while (e1.MoveNext() && e2.MoveNext())
                    yield return resultSelector(e1.Current, e2.Current);
            }
        }

        public static IEnumerable<(TFirst First, TSecond Second, TThird Third)> Zip<TFirst, TSecond, TThird>(this IEnumerable<TFirst> first, IEnumerable<TSecond> second, IEnumerable<TThird> third)
        {
            if (first == null) throw new ArgumentNullException(nameof(first));
            if (second == null) throw new ArgumentNullException(nameof(second));
            if (third == null) throw new ArgumentNullException(nameof(third));
            return Zip3TupleIterator(first, second, third);
        }

        private static IEnumerable<(TFirst First, TSecond Second, TThird Third)> Zip3TupleIterator<TFirst, TSecond, TThird>(IEnumerable<TFirst> first, IEnumerable<TSecond> second, IEnumerable<TThird> third)
        {
            using (IEnumerator<TFirst> e1 = first.GetEnumerator())
            using (IEnumerator<TSecond> e2 = second.GetEnumerator())
            using (IEnumerator<TThird> e3 = third.GetEnumerator())
            {
                while (e1.MoveNext() && e2.MoveNext() && e3.MoveNext())
                    yield return (e1.Current, e2.Current, e3.Current);
            }
        }
    }
}
