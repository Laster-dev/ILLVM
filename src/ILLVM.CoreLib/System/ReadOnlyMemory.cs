namespace System
{
    /// <summary>表示连续内存区域的只读视图（与原版 .NET System.ReadOnlyMemory&lt;T&gt; 对齐）。</summary>
    public readonly struct ReadOnlyMemory<T> : IEquatable<ReadOnlyMemory<T>>
    {
        private readonly T[] _array;
        private readonly int _start;
        private readonly int _length;

        public static ReadOnlyMemory<T> Empty => default;

        public ReadOnlyMemory(T[] array)
        {
            if (array == null) { _array = null; _start = 0; _length = 0; return; }
            _array = array;
            _start = 0;
            _length = array.Length;
        }

        public ReadOnlyMemory(T[] array, int start, int length)
        {
            _array = array;
            _start = start;
            _length = length;
        }

        public int Length => _length;
        public bool IsEmpty => _length == 0;
        public ReadOnlySpan<T> Span => new ReadOnlySpan<T>(_array, _start, _length);
        public ReadOnlyMemory<T> Slice(int start) => new ReadOnlyMemory<T>(_array, _start + start, _length - start);
        public ReadOnlyMemory<T> Slice(int start, int length) => new ReadOnlyMemory<T>(_array, _start + start, length);

        public void CopyTo(Memory<T> destination) => Span.CopyTo(destination.Span);
        public bool TryCopyTo(Memory<T> destination) => Span.TryCopyTo(destination.Span);

        public T[] ToArray()
        {
            T[] res = new T[_length];
            for (int i = 0; i < _length; i++) res[i] = _array[_start + i];
            return res;
        }

        public bool Equals(ReadOnlyMemory<T> other)
            => _array == other._array && _start == other._start && _length == other._length;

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
