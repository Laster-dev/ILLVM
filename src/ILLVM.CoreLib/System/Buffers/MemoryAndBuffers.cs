using System.Buffers;
using System.Collections.Concurrent;

namespace System
{
    /// <summary>表示连续内存区域（对齐 System.Memory&lt;T&gt;，可存放在堆/字段上，零 GC、全 ARC 托管）。</summary>
    public readonly partial struct Memory<T> : IEquatable<Memory<T>>
    {
        private readonly T[] _array;
        private readonly MemoryManager<T> _manager;
        private readonly int _start;
        private readonly int _length;

        public static Memory<T> Empty => default;

        public Memory(T[] array)
        {
            if (array == null) { _array = null; _manager = null; _start = 0; _length = 0; return; }
            _array = array;
            _manager = null;
            _start = 0;
            _length = array.Length;
        }

        public Memory(T[] array, int start, int length)
        {
            if (array == null)
            {
                if (start != 0 || length != 0) throw new ArgumentOutOfRangeException("start");
                _array = null; _manager = null; _start = 0; _length = 0; return;
            }
            if ((uint)start > (uint)array.Length || (uint)length > (uint)(array.Length - start))
                throw new ArgumentOutOfRangeException("length");
            _array = array;
            _manager = null;
            _start = start;
            _length = length;
        }

        internal Memory(MemoryManager<T> manager, int length)
        {
            if (length < 0) throw new ArgumentOutOfRangeException("length");
            _array = null;
            _manager = manager;
            _start = 0;
            _length = length;
        }

        internal Memory(MemoryManager<T> manager, int start, int length)
        {
            _array = null;
            _manager = manager;
            _start = start;
            _length = length;
        }

        public int Length => _length;
        public bool IsEmpty => _length == 0;
        public Span<T> Span => _manager != null
            ? _manager.GetSpan().Slice(_start, _length)
            : (_array == null ? Span<T>.Empty : new Span<T>(_array, _start, _length));

        public Memory<T> Slice(int start)
        {
            if ((uint)start > (uint)_length) throw new ArgumentOutOfRangeException("start");
            return _manager != null ? new Memory<T>(_manager, _start + start, _length - start) : new Memory<T>(_array, _start + start, _length - start);
        }

        public Memory<T> Slice(int start, int length)
        {
            if ((uint)start > (uint)_length || (uint)length > (uint)(_length - start)) throw new ArgumentOutOfRangeException("length");
            return _manager != null ? new Memory<T>(_manager, _start + start, length) : new Memory<T>(_array, _start + start, length);
        }

        public void CopyTo(Memory<T> destination) => Span.CopyTo(destination.Span);
        public bool TryCopyTo(Memory<T> destination) => Span.TryCopyTo(destination.Span);
        public T[] ToArray() => Span.ToArray();

        public static implicit operator Memory<T>(T[] array) => new Memory<T>(array);
        public static implicit operator ReadOnlyMemory<T>(Memory<T> memory)
            => memory._manager != null
                ? new ReadOnlyMemory<T>(memory._manager, memory._start, memory._length)
                : new ReadOnlyMemory<T>(memory._array, memory._start, memory._length);

        public bool Equals(Memory<T> other)
            => _array == other._array && _manager == other._manager && _start == other._start && _length == other._length;
    }
}

namespace System.Buffers
{
    public interface IBufferWriter<T>
    {
        void Advance(int count);
        Memory<T> GetMemory(int sizeHint = 0);
        Span<T> GetSpan(int sizeHint = 0);
    }

    /// <summary>线程安全数组池（对齐 System.Buffers.ArrayPool&lt;T&gt;，零 GC、全 ARC 托管）。</summary>
    public abstract class ArrayPool<T>
    {
        private static ArrayPool<T> s_shared;
        public static ArrayPool<T> Shared
        {
            get
            {
                if (s_shared == null) s_shared = new DefaultArrayPool();
                return s_shared;
            }
        }

        public static ArrayPool<T> Create() => new DefaultArrayPool();
        public static ArrayPool<T> Create(int maxArrayLength, int maxArraysPerBucket) => new DefaultArrayPool();

        public abstract T[] Rent(int minimumLength);
        public abstract void Return(T[] array, bool clearArray = false);

        private sealed class DefaultArrayPool : ArrayPool<T>
        {
            private readonly ConcurrentStack<T[]>[] _buckets;

            public DefaultArrayPool()
            {
                _buckets = new ConcurrentStack<T[]>[17]; // 16 .. 1MB
                for (int i = 0; i < _buckets.Length; i++) _buckets[i] = new ConcurrentStack<T[]>();
            }

            private static int GetBucketIndex(int len)
            {
                int cap = 16;
                for (int i = 0; i < 17; i++)
                {
                    if (len <= cap) return i;
                    cap <<= 1;
                }
                return -1;
            }

            public override T[] Rent(int minimumLength)
            {
                if (minimumLength < 0) throw new ArgumentOutOfRangeException("minimumLength");
                if (minimumLength == 0) return Array.Empty<T>();
                int idx = GetBucketIndex(minimumLength);
                if (idx >= 0 && _buckets[idx].TryPop(out T[] pooled)) return pooled;
                int allocLen = idx >= 0 ? (16 << idx) : minimumLength;
                return new T[allocLen];
            }

            public override void Return(T[] array, bool clearArray = false)
            {
                if (array == null || array.Length == 0) return;
                if (clearArray) Array.Clear(array, 0, array.Length);
                int idx = GetBucketIndex(array.Length);
                if (idx >= 0 && array.Length == (16 << idx) && _buckets[idx].Count < 32)
                    _buckets[idx].Push(array);
            }
        }
    }

    /// <summary>基于动态数组的 IBufferWriter&lt;T&gt; 实现（对齐 System.Buffers.ArrayBufferWriter&lt;T&gt;）。</summary>
    public sealed class ArrayBufferWriter<T> : IBufferWriter<T>
    {
        private T[] _buffer;
        private int _index;

        public ArrayBufferWriter() : this(256) { }
        public ArrayBufferWriter(int initialCapacity)
        {
            if (initialCapacity <= 0) throw new ArgumentOutOfRangeException("initialCapacity");
            _buffer = new T[initialCapacity];
        }

        public ReadOnlyMemory<T> WrittenMemory => new ReadOnlyMemory<T>(_buffer, 0, _index);
        public ReadOnlySpan<T> WrittenSpan => new ReadOnlySpan<T>(_buffer, 0, _index);
        public int WrittenCount => _index;
        public int Capacity => _buffer.Length;
        public int FreeCapacity => _buffer.Length - _index;

        public void Clear() { Array.Clear(_buffer, 0, _index); _index = 0; }
        public void ResetWrittenCount() => _index = 0;

        public void Advance(int count)
        {
            if (count < 0 || _index + count > _buffer.Length) throw new ArgumentOutOfRangeException("count");
            _index += count;
        }

        public Memory<T> GetMemory(int sizeHint = 0)
        {
            EnsureCapacity(sizeHint);
            return new Memory<T>(_buffer, _index, _buffer.Length - _index);
        }

        public Span<T> GetSpan(int sizeHint = 0)
        {
            EnsureCapacity(sizeHint);
            return new Span<T>(_buffer, _index, _buffer.Length - _index);
        }

        private void EnsureCapacity(int sizeHint)
        {
            if (sizeHint < 0) throw new ArgumentOutOfRangeException("sizeHint");
            if (sizeHint == 0) sizeHint = 1;
            if (FreeCapacity >= sizeHint) return;
            int newCap = _buffer.Length * 2;
            while (newCap - _index < sizeHint) newCap *= 2;
            T[] next = new T[newCap];
            for (int i = 0; i < _index; i++) next[i] = _buffer[i];
            _buffer = next;
        }
    }
}
