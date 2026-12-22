using System.Collections.Generic;
using System.Threading;

namespace System
{
    /// <summary>
    /// 表示包含 2 个组件的元组（用于 Partitioner.Create 范围分区返回值）。
    /// </summary>
    public class Tuple<T1, T2> : IEquatable<Tuple<T1, T2>>
    {
        public T1 Item1 { get; }
        public T2 Item2 { get; }

        public Tuple(T1 item1, T2 item2)
        {
            Item1 = item1;
            Item2 = item2;
        }

        public bool Equals(Tuple<T1, T2> other)
        {
            if (other is null) return false;
            return Runtime.CompilerServices.CompilerIntrinsics.GenericEquals(Item1, other.Item1)
                && Runtime.CompilerServices.CompilerIntrinsics.GenericEquals(Item2, other.Item2);
        }

        public override bool Equals(object obj) => obj is Tuple<T1, T2> other && Equals(other);

        public override int GetHashCode()
        {
            int hash = 17;
            hash = unchecked(hash * 31 + EqualityComparer<T1>.Default.GetHashCode(Item1));
            hash = unchecked(hash * 31 + EqualityComparer<T2>.Default.GetHashCode(Item2));
            return hash;
        }

        public override string ToString() => $"({Item1}, {Item2})";
    }
}

namespace System.Collections.Concurrent
{
    /// <summary>
    /// 指定用于控制可枚举分区程序缓冲行为的选项。
    /// </summary>
    [Flags]
    public enum EnumerablePartitionerOptions
    {
        None = 0x0,
        NoBuffering = 0x1
    }

    /// <summary>
    /// 表示将数据源拆分为多个分区的特定方式。
    /// </summary>
    public abstract class Partitioner<TSource>
    {
        protected Partitioner() { }

        public virtual bool SupportsDynamicPartitions => false;

        public abstract IList<IEnumerator<TSource>> GetPartitions(int partitionCount);

        public virtual IEnumerable<TSource> GetDynamicPartitions()
        {
            throw new NotSupportedException("Dynamic partitions are not supported by this partitioner.");
        }
    }

    /// <summary>
    /// 表示将可排序数据源拆分为多个分区的特定方式。
    /// </summary>
    public abstract class OrderablePartitioner<TSource> : Partitioner<TSource>
    {
        protected OrderablePartitioner(bool keysOrderedInEachPartition, bool keysOrderedAcrossPartitions, bool keysNormalized)
        {
            KeysOrderedInEachPartition = keysOrderedInEachPartition;
            KeysOrderedAcrossPartitions = keysOrderedAcrossPartitions;
            KeysNormalized = keysNormalized;
        }

        public bool KeysOrderedInEachPartition { get; }
        public bool KeysOrderedAcrossPartitions { get; }
        public bool KeysNormalized { get; }

        public abstract IList<IEnumerator<KeyValuePair<long, TSource>>> GetOrderablePartitions(int partitionCount);

        public virtual IEnumerable<KeyValuePair<long, TSource>> GetOrderableDynamicPartitions()
        {
            throw new NotSupportedException("Dynamic partitions are not supported by this partitioner.");
        }

        public override IList<IEnumerator<TSource>> GetPartitions(int partitionCount)
        {
            IList<IEnumerator<KeyValuePair<long, TSource>>> orderable = GetOrderablePartitions(partitionCount);
            IEnumerator<TSource>[] result = new IEnumerator<TSource>[orderable.Count];
            for (int i = 0; i < orderable.Count; i++)
            {
                result[i] = new EnumeratorDropIndices(orderable[i]);
            }
            return result;
        }

        public override IEnumerable<TSource> GetDynamicPartitions()
        {
            return new EnumerableDropIndices(GetOrderableDynamicPartitions());
        }

        private sealed class EnumeratorDropIndices : IEnumerator<TSource>
        {
            private readonly IEnumerator<KeyValuePair<long, TSource>> _source;

            public EnumeratorDropIndices(IEnumerator<KeyValuePair<long, TSource>> source)
            {
                _source = source;
            }

            public TSource Current => _source.Current.Value;

            public bool MoveNext() => _source.MoveNext();

            public void Reset() => _source.Reset();

            public void Dispose() => _source.Dispose();
        }

        private sealed class EnumerableDropIndices : IEnumerable<TSource>
        {
            private readonly IEnumerable<KeyValuePair<long, TSource>> _source;

            public EnumerableDropIndices(IEnumerable<KeyValuePair<long, TSource>> source)
            {
                _source = source;
            }

            public IEnumerator<TSource> GetEnumerator() => new EnumeratorDropIndices(_source.GetEnumerator());
        }
    }

    /// <summary>
    /// 提供针对数组、列表和可枚举对象的常用分区策略（100% 对齐 .NET 11，零 GC、全 ARC 托管）。
    /// </summary>
    public static class Partitioner
    {
        public static OrderablePartitioner<TSource> Create<TSource>(IList<TSource> list, bool loadBalance)
        {
            if (list == null) throw new ArgumentNullException("list");
            return new DynamicOrStaticListPartitioner<TSource>(list, loadBalance);
        }

        public static OrderablePartitioner<TSource> Create<TSource>(TSource[] array, bool loadBalance)
        {
            if (array == null) throw new ArgumentNullException("array");
            return new DynamicOrStaticArrayPartitioner<TSource>(array, loadBalance);
        }

        public static OrderablePartitioner<TSource> Create<TSource>(IEnumerable<TSource> source) =>
            Create(source, EnumerablePartitionerOptions.None);

        public static OrderablePartitioner<TSource> Create<TSource>(IEnumerable<TSource> source, EnumerablePartitionerOptions partitionerOptions)
        {
            if (source == null) throw new ArgumentNullException("source");
            if ((partitionerOptions & ~EnumerablePartitionerOptions.NoBuffering) != 0)
                throw new ArgumentOutOfRangeException("partitionerOptions");
            return new DynamicEnumerablePartitioner<TSource>(source, partitionerOptions);
        }

        public static OrderablePartitioner<Tuple<int, int>> Create(int fromInclusive, int toExclusive)
        {
            int rangeSize = ComputeDefaultRangeSize(fromInclusive, toExclusive);
            return Create(fromInclusive, toExclusive, rangeSize);
        }

        public static OrderablePartitioner<Tuple<int, int>> Create(int fromInclusive, int toExclusive, int rangeSize)
        {
            if (toExclusive <= fromInclusive) throw new ArgumentOutOfRangeException("toExclusive");
            if (rangeSize <= 0) throw new ArgumentOutOfRangeException("rangeSize");
            return new Int32RangePartitioner(fromInclusive, toExclusive, rangeSize);
        }

        public static OrderablePartitioner<Tuple<long, long>> Create(long fromInclusive, long toExclusive)
        {
            long rangeSize = ComputeDefaultRangeSize(fromInclusive, toExclusive);
            return Create(fromInclusive, toExclusive, rangeSize);
        }

        public static OrderablePartitioner<Tuple<long, long>> Create(long fromInclusive, long toExclusive, long rangeSize)
        {
            if (toExclusive <= fromInclusive) throw new ArgumentOutOfRangeException("toExclusive");
            if (rangeSize <= 0) throw new ArgumentOutOfRangeException("rangeSize");
            return new Int64RangePartitioner(fromInclusive, toExclusive, rangeSize);
        }

        private static int ComputeDefaultRangeSize(int fromInclusive, int toExclusive)
        {
            if (toExclusive <= fromInclusive) return 1;
            long total = (long)toExclusive - fromInclusive;
            long cores = Environment.ProcessorCount;
            long chunks = cores * 3;
            long size = total / chunks;
            if (size < 1) return 1;
            return size > int.MaxValue ? int.MaxValue : (int)size;
        }

        private static long ComputeDefaultRangeSize(long fromInclusive, long toExclusive)
        {
            if (toExclusive <= fromInclusive) return 1;
            ulong total = (ulong)(toExclusive - fromInclusive);
            ulong chunks = (ulong)Environment.ProcessorCount * 3;
            ulong size = total / chunks;
            return size < 1 ? 1 : (long)size;
        }

        private sealed class SharedIndex
        {
            public int Value;
            public SharedIndex(int initial) { Value = initial; }
        }

        private sealed class DynamicOrStaticListPartitioner<TSource> : OrderablePartitioner<TSource>
        {
            private readonly IList<TSource> _list;
            private readonly bool _loadBalance;

            public DynamicOrStaticListPartitioner(IList<TSource> list, bool loadBalance)
                : base(keysOrderedInEachPartition: true, keysOrderedAcrossPartitions: !loadBalance, keysNormalized: true)
            {
                _list = list;
                _loadBalance = loadBalance;
            }

            public override bool SupportsDynamicPartitions => true;

            public override IList<IEnumerator<KeyValuePair<long, TSource>>> GetOrderablePartitions(int partitionCount)
            {
                if (partitionCount <= 0) throw new ArgumentOutOfRangeException("partitionCount");
                IEnumerator<KeyValuePair<long, TSource>>[] result = new IEnumerator<KeyValuePair<long, TSource>>[partitionCount];

                if (_loadBalance)
                {
                    SharedIndex shared = new SharedIndex(0);
                    for (int i = 0; i < partitionCount; i++)
                        result[i] = new DynamicListEnumerator(_list, shared);
                }
                else
                {
                    int count = _list.Count;
                    int quotient = count / partitionCount;
                    int remainder = count % partitionCount;
                    int offset = 0;
                    for (int i = 0; i < partitionCount; i++)
                    {
                        int size = quotient + (i < remainder ? 1 : 0);
                        result[i] = new StaticListEnumerator(_list, offset, offset + size);
                        offset += size;
                    }
                }
                return result;
            }

            public override IEnumerable<KeyValuePair<long, TSource>> GetOrderableDynamicPartitions()
            {
                return new DynamicListEnumerable(_list, new SharedIndex(0));
            }

            private sealed class StaticListEnumerator : IEnumerator<KeyValuePair<long, TSource>>
            {
                private readonly IList<TSource> _list;
                private readonly int _end;
                private int _index;

                public StaticListEnumerator(IList<TSource> list, int start, int end)
                {
                    _list = list;
                    _index = start - 1;
                    _end = end;
                }

                public KeyValuePair<long, TSource> Current => new KeyValuePair<long, TSource>(_index, _list[_index]);

                public bool MoveNext()
                {
                    _index++;
                    return _index < _end;
                }

                public void Reset() => throw new NotSupportedException();
                public void Dispose() { }
            }

            private sealed class DynamicListEnumerator : IEnumerator<KeyValuePair<long, TSource>>
            {
                private readonly IList<TSource> _list;
                private readonly SharedIndex _shared;
                private int _currentIndex = -1;

                public DynamicListEnumerator(IList<TSource> list, SharedIndex shared)
                {
                    _list = list;
                    _shared = shared;
                }

                public KeyValuePair<long, TSource> Current => new KeyValuePair<long, TSource>(_currentIndex, _list[_currentIndex]);

                public bool MoveNext()
                {
                    int next = Interlocked.Increment(ref _shared.Value) - 1;
                    if (next < _list.Count)
                    {
                        _currentIndex = next;
                        return true;
                    }
                    return false;
                }

                public void Reset() => throw new NotSupportedException();
                public void Dispose() { }
            }

            private sealed class DynamicListEnumerable : IEnumerable<KeyValuePair<long, TSource>>
            {
                private readonly IList<TSource> _list;
                private readonly SharedIndex _shared;

                public DynamicListEnumerable(IList<TSource> list, SharedIndex shared)
                {
                    _list = list;
                    _shared = shared;
                }

                public IEnumerator<KeyValuePair<long, TSource>> GetEnumerator() => new DynamicListEnumerator(_list, _shared);
            }
        }

        private sealed class DynamicOrStaticArrayPartitioner<TSource> : OrderablePartitioner<TSource>
        {
            private readonly TSource[] _array;
            private readonly bool _loadBalance;

            public DynamicOrStaticArrayPartitioner(TSource[] array, bool loadBalance)
                : base(keysOrderedInEachPartition: true, keysOrderedAcrossPartitions: !loadBalance, keysNormalized: true)
            {
                _array = array;
                _loadBalance = loadBalance;
            }

            public override bool SupportsDynamicPartitions => true;

            public override IList<IEnumerator<KeyValuePair<long, TSource>>> GetOrderablePartitions(int partitionCount)
            {
                if (partitionCount <= 0) throw new ArgumentOutOfRangeException("partitionCount");
                IEnumerator<KeyValuePair<long, TSource>>[] result = new IEnumerator<KeyValuePair<long, TSource>>[partitionCount];

                if (_loadBalance)
                {
                    SharedIndex shared = new SharedIndex(0);
                    for (int i = 0; i < partitionCount; i++)
                        result[i] = new DynamicArrayEnumerator(_array, shared);
                }
                else
                {
                    int count = _array.Length;
                    int quotient = count / partitionCount;
                    int remainder = count % partitionCount;
                    int offset = 0;
                    for (int i = 0; i < partitionCount; i++)
                    {
                        int size = quotient + (i < remainder ? 1 : 0);
                        result[i] = new StaticArrayEnumerator(_array, offset, offset + size);
                        offset += size;
                    }
                }
                return result;
            }

            public override IEnumerable<KeyValuePair<long, TSource>> GetOrderableDynamicPartitions()
            {
                return new DynamicArrayEnumerable(_array, new SharedIndex(0));
            }

            private sealed class StaticArrayEnumerator : IEnumerator<KeyValuePair<long, TSource>>
            {
                private readonly TSource[] _array;
                private readonly int _end;
                private int _index;

                public StaticArrayEnumerator(TSource[] array, int start, int end)
                {
                    _array = array;
                    _index = start - 1;
                    _end = end;
                }

                public KeyValuePair<long, TSource> Current => new KeyValuePair<long, TSource>(_index, _array[_index]);

                public bool MoveNext()
                {
                    _index++;
                    return _index < _end;
                }

                public void Reset() => throw new NotSupportedException();
                public void Dispose() { }
            }

            private sealed class DynamicArrayEnumerator : IEnumerator<KeyValuePair<long, TSource>>
            {
                private readonly TSource[] _array;
                private readonly SharedIndex _shared;
                private int _currentIndex = -1;

                public DynamicArrayEnumerator(TSource[] array, SharedIndex shared)
                {
                    _array = array;
                    _shared = shared;
                }

                public KeyValuePair<long, TSource> Current => new KeyValuePair<long, TSource>(_currentIndex, _array[_currentIndex]);

                public bool MoveNext()
                {
                    int next = Interlocked.Increment(ref _shared.Value) - 1;
                    if (next < _array.Length)
                    {
                        _currentIndex = next;
                        return true;
                    }
                    return false;
                }

                public void Reset() => throw new NotSupportedException();
                public void Dispose() { }
            }

            private sealed class DynamicArrayEnumerable : IEnumerable<KeyValuePair<long, TSource>>
            {
                private readonly TSource[] _array;
                private readonly SharedIndex _shared;

                public DynamicArrayEnumerable(TSource[] array, SharedIndex shared)
                {
                    _array = array;
                    _shared = shared;
                }

                public IEnumerator<KeyValuePair<long, TSource>> GetEnumerator() => new DynamicArrayEnumerator(_array, _shared);
            }
        }

        private sealed class DynamicEnumerablePartitioner<TSource> : OrderablePartitioner<TSource>
        {
            private readonly IEnumerable<TSource> _source;
            private readonly EnumerablePartitionerOptions _options;

            public DynamicEnumerablePartitioner(IEnumerable<TSource> source, EnumerablePartitionerOptions options)
                : base(keysOrderedInEachPartition: true, keysOrderedAcrossPartitions: false, keysNormalized: true)
            {
                _source = source;
                _options = options;
            }

            public override bool SupportsDynamicPartitions => true;

            public override IList<IEnumerator<KeyValuePair<long, TSource>>> GetOrderablePartitions(int partitionCount)
            {
                if (partitionCount <= 0) throw new ArgumentOutOfRangeException("partitionCount");
                SharedEnumeratorState state = new SharedEnumeratorState(_source.GetEnumerator(), _options);
                IEnumerator<KeyValuePair<long, TSource>>[] result = new IEnumerator<KeyValuePair<long, TSource>>[partitionCount];
                for (int i = 0; i < partitionCount; i++)
                    result[i] = new PartitionEnumerator(state);
                return result;
            }

            public override IEnumerable<KeyValuePair<long, TSource>> GetOrderableDynamicPartitions()
            {
                SharedEnumeratorState state = new SharedEnumeratorState(_source.GetEnumerator(), _options);
                return new DynamicPartitionEnumerable(state);
            }

            private sealed class SharedEnumeratorState
            {
                private readonly Lock _lock = new Lock();
                private readonly IEnumerator<TSource> _enumerator;
                private readonly bool _noBuffering;
                private long _nextIndex;
                private bool _completed;

                public SharedEnumeratorState(IEnumerator<TSource> enumerator, EnumerablePartitionerOptions options)
                {
                    _enumerator = enumerator;
                    _noBuffering = (options & EnumerablePartitionerOptions.NoBuffering) != 0;
                }

                public int GrabNextChunk(KeyValuePair<long, TSource>[] buffer, int maxChunk)
                {
                    int target = _noBuffering ? 1 : maxChunk;
                    if (target > buffer.Length) target = buffer.Length;

                    _lock.Enter();
                    try
                    {
                        if (_completed) return 0;
                        int grabbed = 0;
                        while (grabbed < target)
                        {
                            if (!_enumerator.MoveNext())
                            {
                                _completed = true;
                                break;
                            }
                            buffer[grabbed++] = new KeyValuePair<long, TSource>(_nextIndex++, _enumerator.Current);
                        }
                        return grabbed;
                    }
                    finally { _lock.Exit(); }
                }
            }

            private sealed class PartitionEnumerator : IEnumerator<KeyValuePair<long, TSource>>
            {
                private readonly SharedEnumeratorState _state;
                private readonly KeyValuePair<long, TSource>[] _buffer = new KeyValuePair<long, TSource>[16];
                private int _bufferCount;
                private int _bufferIndex = -1;
                private int _nextChunkSize = 1;

                public PartitionEnumerator(SharedEnumeratorState state)
                {
                    _state = state;
                }

                public KeyValuePair<long, TSource> Current => _buffer[_bufferIndex];

                public bool MoveNext()
                {
                    _bufferIndex++;
                    if (_bufferIndex < _bufferCount)
                        return true;

                    int grabbed = _state.GrabNextChunk(_buffer, _nextChunkSize);
                    if (grabbed == 0)
                    {
                        _bufferCount = 0;
                        _bufferIndex = -1;
                        return false;
                    }

                    _bufferCount = grabbed;
                    _bufferIndex = 0;
                    if (_nextChunkSize < _buffer.Length)
                        _nextChunkSize *= 2;
                    return true;
                }

                public void Reset() => throw new NotSupportedException();
                public void Dispose() { }
            }

            private sealed class DynamicPartitionEnumerable : IEnumerable<KeyValuePair<long, TSource>>
            {
                private readonly SharedEnumeratorState _state;

                public DynamicPartitionEnumerable(SharedEnumeratorState state)
                {
                    _state = state;
                }

                public IEnumerator<KeyValuePair<long, TSource>> GetEnumerator() => new PartitionEnumerator(_state);
            }
        }

        private sealed class Int32RangePartitioner : OrderablePartitioner<Tuple<int, int>>
        {
            private readonly int _fromInclusive;
            private readonly int _toExclusive;
            private readonly int _rangeSize;

            public Int32RangePartitioner(int fromInclusive, int toExclusive, int rangeSize)
                : base(keysOrderedInEachPartition: true, keysOrderedAcrossPartitions: true, keysNormalized: true)
            {
                _fromInclusive = fromInclusive;
                _toExclusive = toExclusive;
                _rangeSize = rangeSize;
            }

            public override bool SupportsDynamicPartitions => true;

            public override IList<IEnumerator<KeyValuePair<long, Tuple<int, int>>>> GetOrderablePartitions(int partitionCount)
            {
                if (partitionCount <= 0) throw new ArgumentOutOfRangeException("partitionCount");
                long totalRanges = ((long)_toExclusive - _fromInclusive + _rangeSize - 1) / _rangeSize;
                long quotient = totalRanges / partitionCount;
                long remainder = totalRanges % partitionCount;

                IEnumerator<KeyValuePair<long, Tuple<int, int>>>[] result = new IEnumerator<KeyValuePair<long, Tuple<int, int>>>[partitionCount];
                long rangeOffset = 0;
                for (int i = 0; i < partitionCount; i++)
                {
                    long count = quotient + (i < remainder ? 1 : 0);
                    result[i] = new StaticRangeEnumerator(_fromInclusive, _toExclusive, _rangeSize, rangeOffset, rangeOffset + count);
                    rangeOffset += count;
                }
                return result;
            }

            public override IEnumerable<KeyValuePair<long, Tuple<int, int>>> GetOrderableDynamicPartitions()
            {
                long totalRanges = ((long)_toExclusive - _fromInclusive + _rangeSize - 1) / _rangeSize;
                return new DynamicRangeEnumerable(_fromInclusive, _toExclusive, _rangeSize, totalRanges);
            }

            private sealed class StaticRangeEnumerator : IEnumerator<KeyValuePair<long, Tuple<int, int>>>
            {
                private readonly int _fromInclusive;
                private readonly int _toExclusive;
                private readonly int _rangeSize;
                private readonly long _endRange;
                private long _currentRange;

                public StaticRangeEnumerator(int fromInclusive, int toExclusive, int rangeSize, long startRange, long endRange)
                {
                    _fromInclusive = fromInclusive;
                    _toExclusive = toExclusive;
                    _rangeSize = rangeSize;
                    _currentRange = startRange - 1;
                    _endRange = endRange;
                }

                public KeyValuePair<long, Tuple<int, int>> Current
                {
                    get
                    {
                        long start = _fromInclusive + _currentRange * _rangeSize;
                        long end = start + _rangeSize;
                        if (end > _toExclusive) end = _toExclusive;
                        return new KeyValuePair<long, Tuple<int, int>>(_currentRange, new Tuple<int, int>((int)start, (int)end));
                    }
                }

                public bool MoveNext()
                {
                    _currentRange++;
                    return _currentRange < _endRange;
                }

                public void Reset() => throw new NotSupportedException();
                public void Dispose() { }
            }

            private sealed class SharedRangeIndex
            {
                public long Value;
            }

            private sealed class DynamicRangeEnumerator : IEnumerator<KeyValuePair<long, Tuple<int, int>>>
            {
                private readonly int _fromInclusive;
                private readonly int _toExclusive;
                private readonly int _rangeSize;
                private readonly long _totalRanges;
                private readonly SharedRangeIndex _shared;
                private long _currentRange = -1;

                public DynamicRangeEnumerator(int fromInclusive, int toExclusive, int rangeSize, long totalRanges, SharedRangeIndex shared)
                {
                    _fromInclusive = fromInclusive;
                    _toExclusive = toExclusive;
                    _rangeSize = rangeSize;
                    _totalRanges = totalRanges;
                    _shared = shared;
                }

                public KeyValuePair<long, Tuple<int, int>> Current
                {
                    get
                    {
                        long start = _fromInclusive + _currentRange * _rangeSize;
                        long end = start + _rangeSize;
                        if (end > _toExclusive) end = _toExclusive;
                        return new KeyValuePair<long, Tuple<int, int>>(_currentRange, new Tuple<int, int>((int)start, (int)end));
                    }
                }

                public bool MoveNext()
                {
                    long next = Interlocked.Increment(ref _shared.Value) - 1;
                    if (next < _totalRanges)
                    {
                        _currentRange = next;
                        return true;
                    }
                    return false;
                }

                public void Reset() => throw new NotSupportedException();
                public void Dispose() { }
            }

            private sealed class DynamicRangeEnumerable : IEnumerable<KeyValuePair<long, Tuple<int, int>>>
            {
                private readonly int _fromInclusive;
                private readonly int _toExclusive;
                private readonly int _rangeSize;
                private readonly long _totalRanges;
                private readonly SharedRangeIndex _shared = new SharedRangeIndex();

                public DynamicRangeEnumerable(int fromInclusive, int toExclusive, int rangeSize, long totalRanges)
                {
                    _fromInclusive = fromInclusive;
                    _toExclusive = toExclusive;
                    _rangeSize = rangeSize;
                    _totalRanges = totalRanges;
                }

                public IEnumerator<KeyValuePair<long, Tuple<int, int>>> GetEnumerator() =>
                    new DynamicRangeEnumerator(_fromInclusive, _toExclusive, _rangeSize, _totalRanges, _shared);
            }
        }

        private sealed class Int64RangePartitioner : OrderablePartitioner<Tuple<long, long>>
        {
            private readonly long _fromInclusive;
            private readonly long _toExclusive;
            private readonly long _rangeSize;

            public Int64RangePartitioner(long fromInclusive, long toExclusive, long rangeSize)
                : base(keysOrderedInEachPartition: true, keysOrderedAcrossPartitions: true, keysNormalized: true)
            {
                _fromInclusive = fromInclusive;
                _toExclusive = toExclusive;
                _rangeSize = rangeSize;
            }

            public override bool SupportsDynamicPartitions => true;

            public override IList<IEnumerator<KeyValuePair<long, Tuple<long, long>>>> GetOrderablePartitions(int partitionCount)
            {
                if (partitionCount <= 0) throw new ArgumentOutOfRangeException("partitionCount");
                long totalRanges = ComputeTotalRanges(_fromInclusive, _toExclusive, _rangeSize);
                long quotient = totalRanges / partitionCount;
                long remainder = totalRanges % partitionCount;

                IEnumerator<KeyValuePair<long, Tuple<long, long>>>[] result = new IEnumerator<KeyValuePair<long, Tuple<long, long>>>[partitionCount];
                long rangeOffset = 0;
                for (int i = 0; i < partitionCount; i++)
                {
                    long count = quotient + (i < remainder ? 1 : 0);
                    result[i] = new StaticRangeEnumerator(_fromInclusive, _toExclusive, _rangeSize, rangeOffset, rangeOffset + count);
                    rangeOffset += count;
                }
                return result;
            }

            public override IEnumerable<KeyValuePair<long, Tuple<long, long>>> GetOrderableDynamicPartitions()
            {
                long totalRanges = ComputeTotalRanges(_fromInclusive, _toExclusive, _rangeSize);
                return new DynamicRangeEnumerable(_fromInclusive, _toExclusive, _rangeSize, totalRanges);
            }

            private static long ComputeTotalRanges(long fromInclusive, long toExclusive, long rangeSize)
            {
                ulong span = (ulong)(toExclusive - fromInclusive);
                ulong r = (ulong)rangeSize;
                return (long)((span - 1) / r + 1);
            }

            private sealed class StaticRangeEnumerator : IEnumerator<KeyValuePair<long, Tuple<long, long>>>
            {
                private readonly long _fromInclusive;
                private readonly long _toExclusive;
                private readonly long _rangeSize;
                private readonly long _endRange;
                private long _currentRange;

                public StaticRangeEnumerator(long fromInclusive, long toExclusive, long rangeSize, long startRange, long endRange)
                {
                    _fromInclusive = fromInclusive;
                    _toExclusive = toExclusive;
                    _rangeSize = rangeSize;
                    _currentRange = startRange - 1;
                    _endRange = endRange;
                }

                public KeyValuePair<long, Tuple<long, long>> Current
                {
                    get
                    {
                        long start = _fromInclusive + _currentRange * _rangeSize;
                        long remaining = _toExclusive - start;
                        long end = remaining <= _rangeSize ? _toExclusive : start + _rangeSize;
                        return new KeyValuePair<long, Tuple<long, long>>(_currentRange, new Tuple<long, long>(start, end));
                    }
                }

                public bool MoveNext()
                {
                    _currentRange++;
                    return _currentRange < _endRange;
                }

                public void Reset() => throw new NotSupportedException();
                public void Dispose() { }
            }

            private sealed class SharedRangeIndex
            {
                public long Value;
            }

            private sealed class DynamicRangeEnumerator : IEnumerator<KeyValuePair<long, Tuple<long, long>>>
            {
                private readonly long _fromInclusive;
                private readonly long _toExclusive;
                private readonly long _rangeSize;
                private readonly long _totalRanges;
                private readonly SharedRangeIndex _shared;
                private long _currentRange = -1;

                public DynamicRangeEnumerator(long fromInclusive, long toExclusive, long rangeSize, long totalRanges, SharedRangeIndex shared)
                {
                    _fromInclusive = fromInclusive;
                    _toExclusive = toExclusive;
                    _rangeSize = rangeSize;
                    _totalRanges = totalRanges;
                    _shared = shared;
                }

                public KeyValuePair<long, Tuple<long, long>> Current
                {
                    get
                    {
                        long start = _fromInclusive + _currentRange * _rangeSize;
                        long remaining = _toExclusive - start;
                        long end = remaining <= _rangeSize ? _toExclusive : start + _rangeSize;
                        return new KeyValuePair<long, Tuple<long, long>>(_currentRange, new Tuple<long, long>(start, end));
                    }
                }

                public bool MoveNext()
                {
                    long next = Interlocked.Increment(ref _shared.Value) - 1;
                    if (next < _totalRanges)
                    {
                        _currentRange = next;
                        return true;
                    }
                    return false;
                }

                public void Reset() => throw new NotSupportedException();
                public void Dispose() { }
            }

            private sealed class DynamicRangeEnumerable : IEnumerable<KeyValuePair<long, Tuple<long, long>>>
            {
                private readonly long _fromInclusive;
                private readonly long _toExclusive;
                private readonly long _rangeSize;
                private readonly long _totalRanges;
                private readonly SharedRangeIndex _shared = new SharedRangeIndex();

                public DynamicRangeEnumerable(long fromInclusive, long toExclusive, long rangeSize, long totalRanges)
                {
                    _fromInclusive = fromInclusive;
                    _toExclusive = toExclusive;
                    _rangeSize = rangeSize;
                    _totalRanges = totalRanges;
                }

                public IEnumerator<KeyValuePair<long, Tuple<long, long>>> GetEnumerator() =>
                    new DynamicRangeEnumerator(_fromInclusive, _toExclusive, _rangeSize, _totalRanges, _shared);
            }
        }
    }
}
