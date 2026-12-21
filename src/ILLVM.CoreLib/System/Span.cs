namespace System
{
    /// <summary>表示一维数组的切片段（对齐 .NET 11 System.ArraySegment&lt;T&gt;）。</summary>
    public readonly struct ArraySegment<T> : IEquatable<ArraySegment<T>>
    {
        public static ArraySegment<T> Empty => new ArraySegment<T>(System.Array.Empty<T>(), 0, 0);

        public T[] Array { get; }
        public int Offset { get; }
        public int Count { get; }

        public ArraySegment(T[] array)
        {
            if (array == null) throw new ArgumentNullException("array");
            Array = array;
            Offset = 0;
            Count = array.Length;
        }

        public ArraySegment(T[] array, int offset, int count)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (offset < 0 || count < 0 || offset + count > array.Length)
                throw new ArgumentOutOfRangeException("offset");
            Array = array;
            Offset = offset;
            Count = count;
        }

        public T this[int index]
        {
            get => Array[Offset + index];
            set => Array[Offset + index] = value;
        }

        public ArraySegment<T> Slice(int index) => new ArraySegment<T>(Array, Offset + index, Count - index);
        public ArraySegment<T> Slice(int index, int count) => new ArraySegment<T>(Array, Offset + index, count);
        public T[] ToArray()
        {
            T[] res = new T[Count];
            for (int i = 0; i < Count; i++) res[i] = Array[Offset + i];
            return res;
        }

        public bool Equals(ArraySegment<T> obj) => Array == obj.Array && Offset == obj.Offset && Count == obj.Count;
        public int GetHashCode() => Offset ^ Count;
        public static bool operator ==(ArraySegment<T> a, ArraySegment<T> b) => a.Equals(b);
        public static bool operator !=(ArraySegment<T> a, ArraySegment<T> b) => !a.Equals(b);
        public static implicit operator ArraySegment<T>(T[] array) => array != null ? new ArraySegment<T>(array) : default;
    }

    /// <summary>
    /// 连续内存区域的可变切片视图（栈分配值类型，零额外堆分配，对齐 .NET 11 System.Span&lt;T&gt;）。
    /// </summary>
    public struct Span<T>
    {
        private T[] _array;
        private int _start;
        private int _length;

        public Span(T[] array)
        {
            if (array == null)
            {
                _array = null;
                _start = 0;
                _length = 0;
                return;
            }
            _array = array;
            _start = 0;
            _length = array.Length;
        }

        public Span(T[] array, int start, int length)
        {
            _array = array;
            _start = start;
            _length = length;
        }

        public static Span<T> Empty => default;
        public int Length => _length;
        public bool IsEmpty => _length == 0;

        public T this[int index]
        {
            get => _array[_start + index];
            set => _array[_start + index] = value;
        }

        public Span<T> Slice(int start) => new Span<T>(_array, _start + start, _length - start);
        public Span<T> Slice(int start, int length) => new Span<T>(_array, _start + start, length);

        public void Fill(T value)
        {
            for (int i = 0; i < _length; i++)
                _array[_start + i] = value;
        }

        public void Clear()
        {
            for (int i = 0; i < _length; i++)
                _array[_start + i] = default(T);
        }

        public void CopyTo(Span<T> destination)
        {
            if (destination.Length < _length) throw new ArgumentException("Destination is too short.");
            for (int i = 0; i < _length; i++)
                destination[i] = _array[_start + i];
        }

        public bool TryCopyTo(Span<T> destination)
        {
            if (destination.Length < _length) return false;
            for (int i = 0; i < _length; i++)
                destination[i] = _array[_start + i];
            return true;
        }

        public T[] ToArray()
        {
            if (_length == 0) return Array.Empty<T>();
            T[] res = new T[_length];
            for (int i = 0; i < _length; i++) res[i] = _array[_start + i];
            return res;
        }

        public Enumerator GetEnumerator() => new Enumerator(this);

        public int GetHashCode() => throw new NotSupportedException("Span<T>.GetHashCode is not supported.");

        public string ToString() => "System.Span[" + _length.ToString() + "]";

        public static bool operator ==(Span<T> left, Span<T> right)
            => left._length == right._length && left._array == right._array && left._start == right._start;

        public static bool operator !=(Span<T> left, Span<T> right) => !(left == right);

        public static implicit operator Span<T>(T[] array) => new Span<T>(array);
        public static implicit operator Span<T>(ArraySegment<T> segment) => new Span<T>(segment.Array, segment.Offset, segment.Count);
        public static implicit operator ReadOnlySpan<T>(Span<T> span) => new ReadOnlySpan<T>(span._array, span._start, span._length);

        public struct Enumerator
        {
            private readonly Span<T> _span;
            private int _index;

            internal Enumerator(Span<T> span) { _span = span; _index = -1; }
            public bool MoveNext() { int i = _index + 1; if (i < _span.Length) { _index = i; return true; } return false; }
            public T Current => _span[_index];
        }
    }

    /// <summary>
    /// 连续内存区域的只读切片视图（栈分配值类型，零额外堆分配，对齐 .NET 11 System.ReadOnlySpan&lt;T&gt;）。
    /// </summary>
    public struct ReadOnlySpan<T>
    {
        private T[] _array;
        private int _start;
        private int _length;

        public ReadOnlySpan(T[] array)
        {
            if (array == null)
            {
                _array = null;
                _start = 0;
                _length = 0;
                return;
            }
            _array = array;
            _start = 0;
            _length = array.Length;
        }

        public ReadOnlySpan(T[] array, int start, int length)
        {
            _array = array;
            _start = start;
            _length = length;
        }

        public static ReadOnlySpan<T> Empty => default;
        public int Length => _length;
        public bool IsEmpty => _length == 0;
        public T this[int index] => _array[_start + index];

        public ReadOnlySpan<T> Slice(int start) => new ReadOnlySpan<T>(_array, _start + start, _length - start);
        public ReadOnlySpan<T> Slice(int start, int length) => new ReadOnlySpan<T>(_array, _start + start, length);

        public void CopyTo(Span<T> destination)
        {
            if (destination.Length < _length) throw new ArgumentException("Destination is too short.");
            for (int i = 0; i < _length; i++)
                destination[i] = _array[_start + i];
        }

        public bool TryCopyTo(Span<T> destination)
        {
            if (destination.Length < _length) return false;
            for (int i = 0; i < _length; i++)
                destination[i] = _array[_start + i];
            return true;
        }

        public T[] ToArray()
        {
            if (_length == 0) return Array.Empty<T>();
            T[] res = new T[_length];
            for (int i = 0; i < _length; i++) res[i] = _array[_start + i];
            return res;
        }

        public Enumerator GetEnumerator() => new Enumerator(this);

        public int GetHashCode() => throw new NotSupportedException("ReadOnlySpan<T>.GetHashCode is not supported.");

        public string ToString() => "System.ReadOnlySpan[" + _length.ToString() + "]";

        public static ReadOnlySpan<T> CastUp<TDerived>(ReadOnlySpan<TDerived> items) where TDerived : class, T
        {
            T[] arr = new T[items.Length];
            for (int i = 0; i < items.Length; i++) arr[i] = items[i];
            return new ReadOnlySpan<T>(arr);
        }

        public static bool operator ==(ReadOnlySpan<T> left, ReadOnlySpan<T> right)
            => left._length == right._length && left._array == right._array && left._start == right._start;

        public static bool operator !=(ReadOnlySpan<T> left, ReadOnlySpan<T> right) => !(left == right);

        public static implicit operator ReadOnlySpan<T>(T[] array) => new ReadOnlySpan<T>(array);
        public static implicit operator ReadOnlySpan<T>(ArraySegment<T> segment) => new ReadOnlySpan<T>(segment.Array, segment.Offset, segment.Count);

        public struct Enumerator
        {
            private readonly ReadOnlySpan<T> _span;
            private int _index;

            internal Enumerator(ReadOnlySpan<T> span) { _span = span; _index = -1; }
            public bool MoveNext() { int i = _index + 1; if (i < _span.Length) { _index = i; return true; } return false; }
            public T Current => _span[_index];
        }
    }

    public static class MemoryExtensions
    {
        public static ReadOnlySpan<char> AsSpan(this string text)
            => string.IsNullOrEmpty(text) ? ReadOnlySpan<char>.Empty : new ReadOnlySpan<char>(text.ToCharArray());

        public static ReadOnlySpan<char> AsSpan(this string text, int start)
            => string.IsNullOrEmpty(text) ? ReadOnlySpan<char>.Empty : new ReadOnlySpan<char>(text.ToCharArray(), start, text.Length - start);

        public static ReadOnlySpan<char> AsSpan(this string text, int start, int length)
            => string.IsNullOrEmpty(text) ? ReadOnlySpan<char>.Empty : new ReadOnlySpan<char>(text.ToCharArray(), start, length);
    }
}
