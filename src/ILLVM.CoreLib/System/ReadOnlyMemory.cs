using System.Buffers;

namespace System
{
    /// <summary>表示连续内存区域的只读视图（与原版 .NET System.ReadOnlyMemory&lt;T&gt; 对齐）。</summary>
    public readonly partial struct ReadOnlyMemory<T> : IEquatable<ReadOnlyMemory<T>>
    {
        private readonly T[] _array;
        private readonly MemoryManager<T> _manager;
        private readonly int _start;
        private readonly int _length;

        public static ReadOnlyMemory<T> Empty => default;

        public ReadOnlyMemory(T[] array)
        {
            if (array == null) { _array = null; _manager = null; _start = 0; _length = 0; return; }
            _array = array;
            _manager = null;
            _start = 0;
            _length = array.Length;
        }

        public ReadOnlyMemory(T[] array, int start, int length)
        {
            _array = array;
            _manager = null;
            _start = start;
            _length = length;
        }

        internal ReadOnlyMemory(MemoryManager<T> manager, int start, int length)
        {
            _array = null;
            _manager = manager;
            _start = start;
            _length = length;
        }

        public int Length => _length;
        public bool IsEmpty => _length == 0;

        internal bool TryGetArray(out T[] array, out int start, out int length)
        {
            if (_array != null && _manager == null)
            {
                array = _array;
                start = _start;
                length = _length;
                return true;
            }
            array = null;
            start = 0;
            length = 0;
            return false;
        }
        public ReadOnlySpan<T> Span => _manager != null
            ? _manager.GetSpan().Slice(_start, _length)
            : new ReadOnlySpan<T>(_array, _start, _length);

        public ReadOnlyMemory<T> Slice(int start)
        {
            if ((uint)start > (uint)_length) throw new ArgumentOutOfRangeException("start");
            return _manager != null ? new ReadOnlyMemory<T>(_manager, _start + start, _length - start) : new ReadOnlyMemory<T>(_array, _start + start, _length - start);
        }

        public ReadOnlyMemory<T> Slice(int start, int length)
        {
            if ((uint)start > (uint)_length || (uint)length > (uint)(_length - start)) throw new ArgumentOutOfRangeException("length");
            return _manager != null ? new ReadOnlyMemory<T>(_manager, _start + start, length) : new ReadOnlyMemory<T>(_array, _start + start, length);
        }

        public void CopyTo(Memory<T> destination) => Span.CopyTo(destination.Span);
        public bool TryCopyTo(Memory<T> destination) => Span.TryCopyTo(destination.Span);

        public T[] ToArray() => Span.ToArray();

        public bool Equals(ReadOnlyMemory<T> other)
            => _array == other._array && _manager == other._manager && _start == other._start && _length == other._length;

        public override bool Equals(object obj)
            => obj is ReadOnlyMemory<T> other && Equals(other);

        public override int GetHashCode()
            => _array == null ? 0 : HashCode.Combine(_array.GetHashCode(), _start, _length);

        public override string ToString()
        {
            if (typeof(T) == typeof(char))
                return _array == null || _length == 0 ? string.Empty : new string((char[])(object)_array, _start, _length);
            return "System.ReadOnlyMemory<" + typeof(T).Name + ">[" + _length.ToString() + "]";
        }

        public static implicit operator ReadOnlyMemory<T>(T[] array) => new ReadOnlyMemory<T>(array);
        public static implicit operator ReadOnlyMemory<T>(ArraySegment<T> segment) => new ReadOnlyMemory<T>(segment.Array, segment.Offset, segment.Count);
    }
}
