using System.Collections.Generic;
using System.Runtime.CompilerServices;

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
        public override bool Equals(object obj) => obj is ArraySegment<T> other && Equals(other);
        public override int GetHashCode() => Offset ^ Count;

        public void CopyTo(ArraySegment<T> destination)
        {
            if (Count > destination.Count) throw new ArgumentException("Destination is too short.");
            for (int i = 0; i < Count; i++) destination.Array[destination.Offset + i] = Array[Offset + i];
        }

        public void CopyTo(T[] destination) => CopyTo(destination, 0);

        public void CopyTo(T[] destination, int destinationIndex)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            if (destinationIndex < 0 || destinationIndex + Count > destination.Length) throw new ArgumentOutOfRangeException("destinationIndex");
            for (int i = 0; i < Count; i++) destination[destinationIndex + i] = Array[Offset + i];
        }

        public Enumerator GetEnumerator() => new Enumerator(this);

        public struct Enumerator : IEnumerator<T>
        {
            private readonly T[] _array;
            private readonly int _start;
            private readonly int _end;
            private int _index;

            internal Enumerator(ArraySegment<T> segment)
            {
                _array = segment.Array;
                _start = segment.Offset;
                _end = segment.Offset + segment.Count;
                _index = segment.Offset - 1;
            }

            public bool MoveNext()
            {
                if (_index < _end) _index++;
                return _index < _end;
            }

            public T Current => _array[_index];

            object System.Collections.IEnumerator.Current => Current;

            public void Reset() => _index = _start - 1;

            public void Dispose() { }
        }
        public static bool operator ==(ArraySegment<T> a, ArraySegment<T> b) => a.Equals(b);
        public static bool operator !=(ArraySegment<T> a, ArraySegment<T> b) => !a.Equals(b);
        public static implicit operator ArraySegment<T>(T[] array) => array != null ? new ArraySegment<T>(array) : default;
    }

    /// <summary>
    /// 连续内存区域的可变切片视图（栈分配值类型，100% 零拷贝、零额外堆分配，对齐 .NET 11 System.Span&lt;T&gt;）。
    /// 字段布局（供编译器内建与 ARC 保持一致）：[0]=_owner (ARC), [1]=_ptr (raw), [2]=_length (i32)。
    /// </summary>
    public readonly ref struct Span<T>
    {
        internal readonly object _owner;
        internal readonly unsafe byte* _ptr;
        internal readonly int _length;

        internal unsafe Span(object owner, byte* ptr, int length)
        {
            _owner = owner;
            _ptr = ptr;
            _length = length;
        }

        public unsafe Span(T[] array)
        {
            if (array == null)
            {
                _owner = null;
                _ptr = null;
                _length = 0;
                return;
            }
            _owner = array;
            _ptr = CompilerIntrinsics.GetArrayDataPointer(array);
            _length = array.Length;
        }

        public unsafe Span(T[] array, int start, int length)
        {
            if (array == null)
            {
                if (start != 0 || length != 0) throw new ArgumentOutOfRangeException("start");
                _owner = null;
                _ptr = null;
                _length = 0;
                return;
            }
            if ((uint)start > (uint)array.Length || (uint)length > (uint)(array.Length - start))
                throw new ArgumentOutOfRangeException("start");
            _owner = array;
            _ptr = CompilerIntrinsics.SpanElementAddress<T>(CompilerIntrinsics.GetArrayDataPointer(array), start);
            _length = length;
        }

        public unsafe Span(void* pointer, int length)
        {
            if (length < 0) throw new ArgumentOutOfRangeException("length");
            _owner = null;
            _ptr = (byte*)pointer;
            _length = length;
        }

        public unsafe Span(ref T reference)
        {
            _owner = null;
            _ptr = (byte*)Unsafe.AsPointer(ref reference);
            _length = 1;
        }

        public static Span<T> Empty => default;
        public int Length => _length;
        public bool IsEmpty => _length == 0;
        public unsafe ref T GetPinnableReference() => ref CompilerIntrinsics.SpanAsRef<T>(_length != 0 ? _ptr : null);

        public unsafe ref T this[int index]
        {
            get
            {
                if ((uint)index >= (uint)_length) throw new IndexOutOfRangeException();
                return ref CompilerIntrinsics.SpanAsRef<T>(CompilerIntrinsics.SpanElementAddress<T>(_ptr, index));
            }
        }

        public unsafe Span<T> Slice(int start)
        {
            if ((uint)start > (uint)_length) throw new ArgumentOutOfRangeException("start");
            return new Span<T>(_owner, CompilerIntrinsics.SpanElementAddress<T>(_ptr, start), _length - start);
        }

        public unsafe Span<T> Slice(int start, int length)
        {
            if ((uint)start > (uint)_length || (uint)length > (uint)(_length - start))
                throw new ArgumentOutOfRangeException("start");
            return new Span<T>(_owner, CompilerIntrinsics.SpanElementAddress<T>(_ptr, start), length);
        }

        public unsafe void Fill(T value)
        {
            for (int i = 0; i < _length; i++)
                CompilerIntrinsics.SpanWrite<T>(_ptr, i, value);
        }

        public unsafe void Clear()
        {
            for (int i = 0; i < _length; i++)
                CompilerIntrinsics.SpanWrite<T>(_ptr, i, default(T));
        }

        public unsafe void CopyTo(Span<T> destination)
        {
            if (destination._length < _length) throw new ArgumentException("Destination is too short.");
            if (destination._ptr > _ptr)
            {
                for (int i = _length - 1; i >= 0; i--)
                    CompilerIntrinsics.SpanWrite<T>(destination._ptr, i, CompilerIntrinsics.SpanRead<T>(_ptr, i));
            }
            else
            {
                for (int i = 0; i < _length; i++)
                    CompilerIntrinsics.SpanWrite<T>(destination._ptr, i, CompilerIntrinsics.SpanRead<T>(_ptr, i));
            }
        }

        public unsafe bool TryCopyTo(Span<T> destination)
        {
            if (destination._length < _length) return false;
            if (destination._ptr > _ptr)
            {
                for (int i = _length - 1; i >= 0; i--)
                    CompilerIntrinsics.SpanWrite<T>(destination._ptr, i, CompilerIntrinsics.SpanRead<T>(_ptr, i));
            }
            else
            {
                for (int i = 0; i < _length; i++)
                    CompilerIntrinsics.SpanWrite<T>(destination._ptr, i, CompilerIntrinsics.SpanRead<T>(_ptr, i));
            }
            return true;
        }

        public unsafe T[] ToArray()
        {
            if (_length == 0) return Array.Empty<T>();
            T[] res = new T[_length];
            for (int i = 0; i < _length; i++)
                res[i] = CompilerIntrinsics.SpanRead<T>(_ptr, i);
            return res;
        }

        public Enumerator GetEnumerator() => new Enumerator(this);

        public override int GetHashCode() => throw new NotSupportedException("Span<T>.GetHashCode is not supported.");

        public override unsafe string ToString()
        {
            string s = CompilerIntrinsics.SpanTryToString<T>(_ptr, _length);
            if (s != null) return s;
            return "System.Span[" + _length.ToString() + "]";
        }

        public static unsafe bool operator ==(Span<T> left, Span<T> right)
            => left._length == right._length && left._ptr == right._ptr;

        public static bool operator !=(Span<T> left, Span<T> right) => !(left == right);

        public static implicit operator Span<T>(T[] array) => new Span<T>(array);
        public static implicit operator Span<T>(ArraySegment<T> segment) => new Span<T>(segment.Array, segment.Offset, segment.Count);
        public static unsafe implicit operator ReadOnlySpan<T>(Span<T> span) => new ReadOnlySpan<T>(span._owner, span._ptr, span._length);

        public ref struct Enumerator
        {
            private readonly Span<T> _span;
            private int _index;

            internal Enumerator(Span<T> span) { _span = span; _index = -1; }
            public bool MoveNext() { int i = _index + 1; if (i < _span.Length) { _index = i; return true; } return false; }
            public ref T Current => ref _span[_index];
        }
    }

    /// <summary>
    /// 连续内存区域的只读切片视图（栈分配值类型，100% 零拷贝、零额外堆分配，对齐 .NET 11 System.ReadOnlySpan&lt;T&gt;）。
    /// 字段布局（供编译器 new string(ReadOnlySpan&lt;char&gt;) 与 ARC 保持一致）：[0]=_owner (ARC), [1]=_ptr (raw), [2]=_length (i32)。
    /// </summary>
    public readonly ref struct ReadOnlySpan<T>
    {
        internal readonly object _owner;
        internal readonly unsafe byte* _ptr;
        internal readonly int _length;

        internal unsafe ReadOnlySpan(object owner, byte* ptr, int length)
        {
            _owner = owner;
            _ptr = ptr;
            _length = length;
        }

        public unsafe ReadOnlySpan(T[] array)
        {
            if (array == null)
            {
                _owner = null;
                _ptr = null;
                _length = 0;
                return;
            }
            _owner = array;
            _ptr = CompilerIntrinsics.GetArrayDataPointer(array);
            _length = array.Length;
        }

        public unsafe ReadOnlySpan(T[] array, int start, int length)
        {
            if (array == null)
            {
                if (start != 0 || length != 0) throw new ArgumentOutOfRangeException("start");
                _owner = null;
                _ptr = null;
                _length = 0;
                return;
            }
            if ((uint)start > (uint)array.Length || (uint)length > (uint)(array.Length - start))
                throw new ArgumentOutOfRangeException("start");
            _owner = array;
            _ptr = CompilerIntrinsics.SpanElementAddress<T>(CompilerIntrinsics.GetArrayDataPointer(array), start);
            _length = length;
        }

        public unsafe ReadOnlySpan(void* pointer, int length)
        {
            if (length < 0) throw new ArgumentOutOfRangeException("length");
            _owner = null;
            _ptr = (byte*)pointer;
            _length = length;
        }

        public unsafe ReadOnlySpan(ref readonly T reference)
        {
            _owner = null;
            _ptr = (byte*)Unsafe.AsPointer(in reference);
            _length = 1;
        }

        public static ReadOnlySpan<T> Empty => default;
        public int Length => _length;
        public bool IsEmpty => _length == 0;
        public unsafe ref readonly T GetPinnableReference() => ref CompilerIntrinsics.SpanAsRef<T>(_length != 0 ? _ptr : null);

        public unsafe ref readonly T this[int index]
        {
            get
            {
                if ((uint)index >= (uint)_length) throw new IndexOutOfRangeException();
                return ref CompilerIntrinsics.SpanAsRef<T>(CompilerIntrinsics.SpanElementAddress<T>(_ptr, index));
            }
        }

        public unsafe ReadOnlySpan<T> Slice(int start)
        {
            if ((uint)start > (uint)_length) throw new ArgumentOutOfRangeException("start");
            return new ReadOnlySpan<T>(_owner, CompilerIntrinsics.SpanElementAddress<T>(_ptr, start), _length - start);
        }

        public unsafe ReadOnlySpan<T> Slice(int start, int length)
        {
            if ((uint)start > (uint)_length || (uint)length > (uint)(_length - start))
                throw new ArgumentOutOfRangeException("start");
            return new ReadOnlySpan<T>(_owner, CompilerIntrinsics.SpanElementAddress<T>(_ptr, start), length);
        }

        public unsafe void CopyTo(Span<T> destination)
        {
            if (destination._length < _length) throw new ArgumentException("Destination is too short.");
            if (destination._ptr > _ptr)
            {
                for (int i = _length - 1; i >= 0; i--)
                    CompilerIntrinsics.SpanWrite<T>(destination._ptr, i, CompilerIntrinsics.SpanRead<T>(_ptr, i));
            }
            else
            {
                for (int i = 0; i < _length; i++)
                    CompilerIntrinsics.SpanWrite<T>(destination._ptr, i, CompilerIntrinsics.SpanRead<T>(_ptr, i));
            }
        }

        public unsafe bool TryCopyTo(Span<T> destination)
        {
            if (destination._length < _length) return false;
            if (destination._ptr > _ptr)
            {
                for (int i = _length - 1; i >= 0; i--)
                    CompilerIntrinsics.SpanWrite<T>(destination._ptr, i, CompilerIntrinsics.SpanRead<T>(_ptr, i));
            }
            else
            {
                for (int i = 0; i < _length; i++)
                    CompilerIntrinsics.SpanWrite<T>(destination._ptr, i, CompilerIntrinsics.SpanRead<T>(_ptr, i));
            }
            return true;
        }

        public unsafe T[] ToArray()
        {
            if (_length == 0) return Array.Empty<T>();
            T[] res = new T[_length];
            for (int i = 0; i < _length; i++)
                res[i] = CompilerIntrinsics.SpanRead<T>(_ptr, i);
            return res;
        }

        public Enumerator GetEnumerator() => new Enumerator(this);

        public override int GetHashCode() => throw new NotSupportedException("ReadOnlySpan<T>.GetHashCode is not supported.");

        public override unsafe string ToString()
        {
            string s = CompilerIntrinsics.SpanTryToString<T>(_ptr, _length);
            if (s != null) return s;
            return "System.ReadOnlySpan[" + _length.ToString() + "]";
        }

        public static unsafe ReadOnlySpan<T> CastUp<TDerived>(ReadOnlySpan<TDerived> items) where TDerived : class, T
            => new ReadOnlySpan<T>(items._owner, items._ptr, items._length);

        public static unsafe bool operator ==(ReadOnlySpan<T> left, ReadOnlySpan<T> right)
            => left._length == right._length && left._ptr == right._ptr;

        public static bool operator !=(ReadOnlySpan<T> left, ReadOnlySpan<T> right) => !(left == right);

        public static implicit operator ReadOnlySpan<T>(T[] array) => new ReadOnlySpan<T>(array);
        public static implicit operator ReadOnlySpan<T>(ArraySegment<T> segment) => new ReadOnlySpan<T>(segment.Array, segment.Offset, segment.Count);

        public ref struct Enumerator
        {
            private readonly ReadOnlySpan<T> _span;
            private int _index;

            internal Enumerator(ReadOnlySpan<T> span) { _span = span; _index = -1; }
            public bool MoveNext() { int i = _index + 1; if (i < _span.Length) { _index = i; return true; } return false; }
            public ref readonly T Current => ref _span[_index];
        }
    }

    public static class MemoryExtensions
    {
        public static Span<T> AsSpan<T>(this T[] array) => array == null ? default : new Span<T>(array);
        public static Span<T> AsSpan<T>(this T[] array, int start) => array == null ? (start == 0 ? default : throw new ArgumentOutOfRangeException("start")) : new Span<T>(array, start, array.Length - start);
        public static Span<T> AsSpan<T>(this T[] array, int start, int length) => array == null ? (start == 0 && length == 0 ? default : throw new ArgumentOutOfRangeException("start")) : new Span<T>(array, start, length);
        public static Span<T> AsSpan<T>(this T[] array, Range range)
        {
            if (array == null)
            {
                if (range.Start.IsFromEnd || range.Start.Value != 0 || range.End.IsFromEnd || range.End.Value != 0)
                    throw new ArgumentOutOfRangeException("range");
                return default;
            }
            (int offset, int length) = range.GetOffsetAndLength(array.Length);
            return new Span<T>(array, offset, length);
        }

        public static void CopyTo<T>(this T[] source, Span<T> destination)
            => new ReadOnlySpan<T>(source).CopyTo(destination);

        public static void CopyTo<T>(this T[] source, T[] destination, int index)
            => Array.Copy(source, 0, destination, index, source.Length);

        public static void CopyTo<T>(this T[] source, Memory<T> destination)
            => new ReadOnlySpan<T>(source).CopyTo(destination.Span);

        public static Memory<T> AsMemory<T>(this T[] array) => new Memory<T>(array);
        public static Memory<T> AsMemory<T>(this T[] array, int start) => array == null ? default : new Memory<T>(array, start, array.Length - start);
        public static Memory<T> AsMemory<T>(this T[] array, int start, int length) => new Memory<T>(array, start, length);
        public static ReadOnlyMemory<char> AsMemory(this string text) => text == null ? default : new ReadOnlyMemory<char>(text.ToCharArray());
        public static ReadOnlyMemory<char> AsMemory(this string text, int start) => text == null ? default : new ReadOnlyMemory<char>(text.ToCharArray(start, text.Length - start));
        public static ReadOnlyMemory<char> AsMemory(this string text, int start, int length) => text == null ? default : new ReadOnlyMemory<char>(text.ToCharArray(start, length));

        public static unsafe ReadOnlySpan<char> AsSpan(this string text)
        {
            if (text == null) return default;
            return new ReadOnlySpan<char>(text, CompilerIntrinsics.GetStringDataPointer(text), text.Length);
        }

        public static unsafe ReadOnlySpan<char> AsSpan(this string text, int start)
        {
            if (text == null)
            {
                if (start != 0) throw new ArgumentOutOfRangeException("start");
                return default;
            }
            if ((uint)start > (uint)text.Length) throw new ArgumentOutOfRangeException("start");
            return new ReadOnlySpan<char>(
                text,
                CompilerIntrinsics.SpanElementAddress<char>(CompilerIntrinsics.GetStringDataPointer(text), start),
                text.Length - start);
        }

        public static unsafe ReadOnlySpan<char> AsSpan(this string text, int start, int length)
        {
            if (text == null)
            {
                if (start != 0 || length != 0) throw new ArgumentOutOfRangeException("start");
                return default;
            }
            if ((uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start))
                throw new ArgumentOutOfRangeException("start");
            return new ReadOnlySpan<char>(
                text,
                CompilerIntrinsics.SpanElementAddress<char>(CompilerIntrinsics.GetStringDataPointer(text), start),
                length);
        }

        public static bool SequenceEqual<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> other)
        {
            if (span.Length != other.Length) return false;
            for (int i = 0; i < span.Length; i++)
                if (!CompilerIntrinsics.GenericEquals(span[i], other[i])) return false;
            return true;
        }

        public static bool SequenceEqual<T>(this Span<T> span, ReadOnlySpan<T> other)
            => SequenceEqual((ReadOnlySpan<T>)span, other);

        public static unsafe bool StartsWith(this ReadOnlySpan<char> span, ReadOnlySpan<char> value)
        {
            int vLen = value._length;
            if (vLen > span._length) return false;
            char* sp = (char*)span._ptr;
            char* vp = (char*)value._ptr;
            for (int i = 0; i < vLen; i++)
                if (sp[i] != vp[i]) return false;
            return true;
        }

        public static bool StartsWith<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> value) where T : IEquatable<T>
        {
            if (value.Length > span.Length) return false;
            for (int i = 0; i < value.Length; i++)
                if (!CompilerIntrinsics.GenericEquals(span[i], value[i])) return false;
            return true;
        }

        public static bool StartsWith(this ReadOnlySpan<char> span, ReadOnlySpan<char> value, StringComparison comparisonType)
        {
            if (value.Length > span.Length) return false;
            return Equals(span.Slice(0, value.Length), value, comparisonType);
        }

        public static bool EndsWith<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> value) where T : IEquatable<T>
        {
            if (value.Length > span.Length) return false;
            int offset = span.Length - value.Length;
            for (int i = 0; i < value.Length; i++)
                if (!CompilerIntrinsics.GenericEquals(span[offset + i], value[i])) return false;
            return true;
        }

        public static bool EndsWith(this ReadOnlySpan<char> span, ReadOnlySpan<char> value, StringComparison comparisonType)
        {
            if (value.Length > span.Length) return false;
            return Equals(span.Slice(span.Length - value.Length), value, comparisonType);
        }

        public static int IndexOf<T>(this ReadOnlySpan<T> span, T value) where T : IEquatable<T>
        {
            for (int i = 0; i < span.Length; i++)
                if (CompilerIntrinsics.GenericEquals(span[i], value)) return i;
            return -1;
        }

        public static int IndexOf<T>(this Span<T> span, T value) where T : IEquatable<T>
            => IndexOf((ReadOnlySpan<T>)span, value);

        public static int IndexOf<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> value) where T : IEquatable<T>
        {
            if (value.Length == 0) return 0;
            if (value.Length > span.Length) return -1;
            int limit = span.Length - value.Length;
            for (int i = 0; i <= limit; i++)
            {
                bool match = true;
                for (int j = 0; j < value.Length; j++)
                {
                    if (!CompilerIntrinsics.GenericEquals(span[i + j], value[j])) { match = false; break; }
                }
                if (match) return i;
            }
            return -1;
        }

        public static unsafe int IndexOf(this ReadOnlySpan<char> span, ReadOnlySpan<char> value, StringComparison comparisonType)
        {
            int vLen = value._length;
            if (vLen == 0) return 0;
            int sLen = span._length;
            if (vLen > sLen) return -1;
            int limit = sLen - vLen;
            if (comparisonType == StringComparison.Ordinal)
            {
                char* sp = (char*)span._ptr;
                char* vp = (char*)value._ptr;
                char first = vp[0];
                for (int i = 0; i <= limit; i++)
                {
                    if (sp[i] != first) continue;
                    int j = 1;
                    while (j < vLen && sp[i + j] == vp[j]) j++;
                    if (j == vLen) return i;
                }
                return -1;
            }
            for (int i = 0; i <= limit; i++)
            {
                if (Equals(span.Slice(i, vLen), value, comparisonType)) return i;
            }
            return -1;
        }

        public static int LastIndexOf<T>(this ReadOnlySpan<T> span, T value) where T : IEquatable<T>
        {
            for (int i = span.Length - 1; i >= 0; i--)
                if (CompilerIntrinsics.GenericEquals(span[i], value)) return i;
            return -1;
        }

        public static int LastIndexOf<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> value) where T : IEquatable<T>
        {
            int vLen = value.Length;
            if (vLen == 0) return span.Length;
            if (vLen > span.Length) return -1;
            for (int i = span.Length - vLen; i >= 0; i--)
            {
                bool match = true;
                for (int j = 0; j < vLen; j++)
                {
                    if (!CompilerIntrinsics.GenericEquals(span[i + j], value[j]))
                    {
                        match = false;
                        break;
                    }
                }
                if (match) return i;
            }
            return -1;
        }

        public static int LastIndexOf<T>(this Span<T> span, ReadOnlySpan<T> value) where T : IEquatable<T>
            => LastIndexOf((ReadOnlySpan<T>)span, value);

        public static int IndexOfAny<T>(this ReadOnlySpan<T> span, T value0, T value1) where T : IEquatable<T>
        {
            for (int i = 0; i < span.Length; i++)
            {
                T c = span[i];
                if (CompilerIntrinsics.GenericEquals(c, value0) || CompilerIntrinsics.GenericEquals(c, value1)) return i;
            }
            return -1;
        }

        public static int IndexOfAny<T>(this ReadOnlySpan<T> span, T value0, T value1, T value2) where T : IEquatable<T>
        {
            for (int i = 0; i < span.Length; i++)
            {
                T c = span[i];
                if (CompilerIntrinsics.GenericEquals(c, value0) || CompilerIntrinsics.GenericEquals(c, value1) || CompilerIntrinsics.GenericEquals(c, value2)) return i;
            }
            return -1;
        }

        public static int IndexOfAny<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> values) where T : IEquatable<T>
        {
            for (int i = 0; i < span.Length; i++)
                if (IndexOf(values, span[i]) >= 0) return i;
            return -1;
        }

        public static bool Contains<T>(this ReadOnlySpan<T> span, T value)
        {
            for (int i = 0; i < span.Length; i++)
                if (CompilerIntrinsics.GenericEquals(span[i], value)) return true;
            return false;
        }

        public static bool Contains<T>(this Span<T> span, T value)
            => Contains((ReadOnlySpan<T>)span, value);

        public static bool Contains(this ReadOnlySpan<char> span, ReadOnlySpan<char> value, StringComparison comparisonType)
        {
            if (value.Length == 0) return true;
            if (value.Length > span.Length) return false;
            int limit = span.Length - value.Length;
            for (int i = 0; i <= limit; i++)
                if (Equals(span.Slice(i, value.Length), value, comparisonType)) return true;
            return false;
        }

        public static bool Equals(this ReadOnlySpan<char> span, ReadOnlySpan<char> other, StringComparison comparisonType)
        {
            if (span.Length != other.Length) return false;
            if (comparisonType == StringComparison.Ordinal)
            {
                for (int i = 0; i < span.Length; i++)
                    if (span[i] != other[i]) return false;
                return true;
            }
            return string.Equals(new string(span), new string(other), comparisonType);
        }

        public static ReadOnlySpan<char> Trim(this ReadOnlySpan<char> span) => TrimEnd(TrimStart(span));

        public static ReadOnlySpan<char> TrimStart(this ReadOnlySpan<char> span)
        {
            int s = 0;
            while (s < span.Length && char.IsWhiteSpace(span[s])) s++;
            return span.Slice(s);
        }

        public static ReadOnlySpan<char> TrimStart(this ReadOnlySpan<char> span, char trimChar)
        {
            int s = 0;
            while (s < span.Length && span[s] == trimChar) s++;
            return span.Slice(s);
        }

        public static ReadOnlySpan<char> TrimEnd(this ReadOnlySpan<char> span)
        {
            int e = span.Length - 1;
            while (e >= 0 && char.IsWhiteSpace(span[e])) e--;
            return span.Slice(0, e + 1);
        }

        public static ReadOnlySpan<char> TrimEnd(this ReadOnlySpan<char> span, char trimChar)
        {
            int e = span.Length - 1;
            while (e >= 0 && span[e] == trimChar) e--;
            return span.Slice(0, e + 1);
        }

        public static ReadOnlySpan<char> Trim(this ReadOnlySpan<char> span, char trimChar)
        {
            int s = 0, e = span.Length - 1;
            while (s <= e && span[s] == trimChar) s++;
            while (e >= s && span[e] == trimChar) e--;
            return span.Slice(s, e - s + 1);
        }

        public static void Reverse<T>(this Span<T> span)
        {
            int i = 0, j = span.Length - 1;
            while (i < j)
            {
                T tmp = span[i];
                span[i] = span[j];
                span[j] = tmp;
                i++; j--;
            }
        }
    }
}
