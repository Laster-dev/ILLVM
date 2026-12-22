// ReadOnlySequenceTypes.cs
#nullable enable

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace System
{
    /// <summary>
    /// Represents a position in a <see cref="Buffers.ReadOnlySequence{T}"/>.
    /// </summary>
    public readonly struct SequencePosition : IEquatable<SequencePosition>
    {
        private readonly object? _object;
        private readonly int _integer;

        /// <summary>
        /// Constructs a <see cref="SequencePosition"/> from an object and an integer.
        /// </summary>
        public SequencePosition(object? @object, int integer)
        {
            _object = @object;
            _integer = integer;
        }

        /// <summary>
        /// Returns the object part of this <see cref="SequencePosition"/>.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public object? GetObject() => _object;

        /// <summary>
        /// Returns the integer part of this <see cref="SequencePosition"/>.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetInteger() => _integer;

        /// <summary>
        /// Indicates whether the current object is equal to another <see cref="SequencePosition"/>.
        /// </summary>
        public bool Equals(SequencePosition other) =>
            _integer == other._integer && ReferenceEquals(_object, other._object);

        /// <inheritdoc />
        public override bool Equals(object? obj) =>
            obj is SequencePosition other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() =>
            HashCode.Combine(_object, _integer);
    }
}

namespace System.Buffers
{
    /// <summary>
    /// Represents a segment in a linked list of <see cref="ReadOnlyMemory{T}"/> buffers
    /// used by <see cref="ReadOnlySequence{T}"/>.
    /// </summary>
    public abstract class ReadOnlySequenceSegment<T>
    {
        /// <summary>
        /// The memory contained in this segment.
        /// </summary>
        public ReadOnlyMemory<T> Memory { get; protected set; }

        /// <summary>
        /// The next segment in the sequence.
        /// </summary>
        public ReadOnlySequenceSegment<T>? Next { get; protected set; }

        /// <summary>
        /// The sum of the lengths of all previous segments in the sequence.
        /// </summary>
        public long RunningIndex { get; protected set; }
    }

    /// <summary>
    /// Represents a sequence that can read data from a contiguous or discontiguous memory region.
    /// </summary>
    public readonly struct ReadOnlySequence<T>
    {
        private const int FlagMultiSegment = unchecked((int)0x80000000);
        private const int IndexMask = 0x7FFFFFFF;

        /// <summary>
        /// Represents an empty <see cref="ReadOnlySequence{T}"/>.
        /// </summary>
        public static readonly ReadOnlySequence<T> Empty = default;

        private readonly object? _startObject;
        private readonly object? _endObject;
        private readonly int _startInteger;
        private readonly int _endInteger;

        private ReadOnlySequence(object? startObject, int startInteger, object? endObject, int endInteger)
        {
            _startObject = startObject;
            _startInteger = startInteger;
            _endObject = endObject;
            _endInteger = endInteger;
        }

        /// <summary>
        /// Initializes a new <see cref="ReadOnlySequence{T}"/> over an array.
        /// </summary>
        public ReadOnlySequence(T[] array)
        {
            ArgumentNullException.ThrowIfNull(array);

            _startObject = array;
            _startInteger = 0;
            _endObject = null;
            _endInteger = array.Length;
        }

        /// <summary>
        /// Initializes a new <see cref="ReadOnlySequence{T}"/> over a slice of an array.
        /// </summary>
        public ReadOnlySequence(T[] array, int start, int length)
        {
            ArgumentNullException.ThrowIfNull(array);
            if ((uint)start > (uint)array.Length)
                ThrowHelper.ThrowArgumentOutOfRange(nameof(start));
            if ((uint)length > (uint)(array.Length - start))
                ThrowHelper.ThrowArgumentOutOfRange(nameof(length));

            _startObject = array;
            _startInteger = start;
            _endObject = null;
            _endInteger = start + length;
        }

        /// <summary>
        /// Initializes a new <see cref="ReadOnlySequence{T}"/> over a <see cref="ReadOnlyMemory{T}"/>.
        /// </summary>
        public ReadOnlySequence(ReadOnlyMemory<T> memory)
        {
            T[] arr = memory.ToArray();
            _startObject = arr;
            _startInteger = 0;
            _endObject = null;
            _endInteger = arr.Length;
        }

        /// <summary>
        /// Initializes a new multi-segment <see cref="ReadOnlySequence{T}"/>.
        /// </summary>
        public ReadOnlySequence(
            ReadOnlySequenceSegment<T> startSegment,
            int startIndex,
            ReadOnlySequenceSegment<T> endSegment,
            int endIndex)
        {
            ArgumentNullException.ThrowIfNull(startSegment);
            ArgumentNullException.ThrowIfNull(endSegment);

            if ((uint)startIndex > (uint)startSegment.Memory.Length)
                ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
            if ((uint)endIndex > (uint)endSegment.Memory.Length)
                ThrowHelper.ThrowArgumentOutOfRange(nameof(endIndex));

            if (startSegment == endSegment && endIndex < startIndex)
                ThrowHelper.ThrowArgumentOutOfRange(nameof(endIndex));

            if (startSegment != endSegment && endSegment.RunningIndex < startSegment.RunningIndex)
                ThrowHelper.ThrowArgumentOutOfRange(nameof(endSegment));

            _startObject = startSegment;
            _startInteger = startIndex | FlagMultiSegment;
            _endObject = endSegment;
            _endInteger = endIndex;
        }

        /// <summary>
        /// Gets the total number of elements in the <see cref="ReadOnlySequence{T}"/>.
        /// </summary>
        public long Length
        {
            get
            {
                if (!IsMultiSegment)
                    return _endInteger - _startInteger;

                ReadOnlySequenceSegment<T> startSegment = (ReadOnlySequenceSegment<T>)_startObject!;
                ReadOnlySequenceSegment<T> endSegment = (ReadOnlySequenceSegment<T>)_endObject!;

                long startIndex = startSegment.RunningIndex + (_startInteger & IndexMask);
                long endIndex = endSegment.RunningIndex + _endInteger;
                return endIndex - startIndex;
            }
        }

        /// <summary>
        /// Determines whether the <see cref="ReadOnlySequence{T}"/> is empty.
        /// </summary>
        public bool IsEmpty => Length == 0;

        /// <summary>
        /// Indicates whether the <see cref="ReadOnlySequence{T}"/> consists of a single segment.
        /// </summary>
        public bool IsSingleSegment => !IsMultiSegment;

        private bool IsMultiSegment => (_startInteger & FlagMultiSegment) != 0;

        /// <summary>
        /// Gets the first segment of the <see cref="ReadOnlySequence{T}"/>.
        /// </summary>
        public ReadOnlyMemory<T> First
        {
            get
            {
                if (!IsMultiSegment)
                    return GetSingleSegmentMemory();

                ReadOnlySequenceSegment<T> startSegment = (ReadOnlySequenceSegment<T>)_startObject!;
                int startIndex = _startInteger & IndexMask;

                if (startSegment == _endObject)
                    return startSegment.Memory.Slice(startIndex, _endInteger - startIndex);

                return startSegment.Memory.Slice(startIndex);
            }
        }

        /// <summary>
        /// Gets the first segment of the <see cref="ReadOnlySequence{T}"/> as a <see cref="ReadOnlySpan{T}"/>.
        /// </summary>
        public ReadOnlySpan<T> FirstSpan => First.Span;

        /// <summary>
        /// Gets a <see cref="SequencePosition"/> at the start of the <see cref="ReadOnlySequence{T}"/>.
        /// </summary>
        public SequencePosition Start => new SequencePosition(_startObject, _startInteger);

        /// <summary>
        /// Gets a <see cref="SequencePosition"/> at the end of the <see cref="ReadOnlySequence{T}"/>.
        /// </summary>
        public SequencePosition End => new SequencePosition(_endObject, _endInteger);

        /// <summary>
        /// Returns a slice of the sequence starting at <paramref name="start"/> and ending at <paramref name="end"/>.
        /// </summary>
        public ReadOnlySequence<T> Slice(SequencePosition start, SequencePosition end)
        {
            object? startObj = start.GetObject();
            int startInt = start.GetInteger();
            object? endObj = end.GetObject();
            int endInt = end.GetInteger();

            if (!IsMultiSegment)
            {
                int s = startObj is null ? _startInteger : startInt;
                int e = endObj is null ? _endInteger : endInt;

                if (s < _startInteger || e > _endInteger || e < s)
                    ThrowHelper.ThrowArgumentOutOfRange(nameof(start));

                return new ReadOnlySequence<T>(_startObject, s, null, e);
            }

            ReadOnlySequenceSegment<T> startSegment = (ReadOnlySequenceSegment<T>)(startObj ?? _startObject!);
            ReadOnlySequenceSegment<T> endSegment = (ReadOnlySequenceSegment<T>)(endObj ?? _endObject!);

            int sIdx = startInt & IndexMask;
            int eIdx = endInt & IndexMask;

            long sAbs = startSegment.RunningIndex + sIdx;
            long eAbs = endSegment.RunningIndex + eIdx;

            long seqStart = ((ReadOnlySequenceSegment<T>)_startObject!).RunningIndex + (_startInteger & IndexMask);
            long seqEnd = ((ReadOnlySequenceSegment<T>)_endObject!).RunningIndex + _endInteger;

            if (sAbs < seqStart || eAbs > seqEnd || eAbs < sAbs)
                ThrowHelper.ThrowArgumentOutOfRange(nameof(start));

            if (startSegment == endSegment)
                return new ReadOnlySequence<T>(startSegment.Memory.Slice(sIdx, eIdx - sIdx));

            return new ReadOnlySequence<T>(startSegment, sIdx | FlagMultiSegment, endSegment, eIdx);
        }

        /// <summary>
        /// Returns a slice of the sequence starting at <paramref name="start"/> with the specified <paramref name="length"/>.
        /// </summary>
        public ReadOnlySequence<T> Slice(SequencePosition start, long length)
        {
            if (length < 0)
                ThrowHelper.ThrowArgumentOutOfRange(nameof(length));

            SequencePosition end = GetPosition(length, start);
            return Slice(start, end);
        }

        /// <summary>
        /// Returns a slice of the sequence starting at <paramref name="start"/> and ending at <paramref name="end"/>.
        /// </summary>
        public ReadOnlySequence<T> Slice(long start, long end)
        {
            if (start < 0 || end < start)
                ThrowHelper.ThrowArgumentOutOfRange(nameof(start));

            SequencePosition startPos = GetPosition(start);
            SequencePosition endPos = GetPosition(end);
            return Slice(startPos, endPos);
        }

        /// <summary>
        /// Returns a slice of the sequence starting at <paramref name="start"/> to the end of the sequence.
        /// </summary>
        public ReadOnlySequence<T> Slice(long start)
        {
            if (start < 0)
                ThrowHelper.ThrowArgumentOutOfRange(nameof(start));

            SequencePosition startPos = GetPosition(start);
            return Slice(startPos, End);
        }

        /// <summary>
        /// Returns a slice of the sequence starting at <paramref name="start"/> and ending at <paramref name="end"/>.
        /// </summary>
        public ReadOnlySequence<T> Slice(int start, int end) => Slice((long)start, (long)end);

        /// <summary>
        /// Returns a slice of the sequence starting at <paramref name="start"/> with the specified <paramref name="length"/>.
        /// </summary>
        public ReadOnlySequence<T> Slice(SequencePosition start, int length) => Slice(start, (long)length);

        /// <summary>
        /// Gets the <see cref="SequencePosition"/> at the specified offset from the start of the sequence.
        /// </summary>
        public SequencePosition GetPosition(long offset)
        {
            if (offset < 0)
                ThrowHelper.ThrowArgumentOutOfRange(nameof(offset));

            return GetPosition(offset, Start);
        }

        /// <summary>
        /// Gets the <see cref="SequencePosition"/> at the specified offset from <paramref name="origin"/>.
        /// </summary>
        public SequencePosition GetPosition(long offset, SequencePosition origin)
        {
            if (offset < 0)
                ThrowHelper.ThrowArgumentOutOfRange(nameof(offset));

            if (!IsMultiSegment)
            {
                int originIdx = origin.GetObject() is null ? _startInteger : origin.GetInteger();
                long target = originIdx + offset;
                if (target > _endInteger)
                    ThrowHelper.ThrowArgumentOutOfRange(nameof(offset));

                return new SequencePosition(_startObject, (int)target);
            }

            ReadOnlySequenceSegment<T> segment = (ReadOnlySequenceSegment<T>)(origin.GetObject() ?? _startObject!);
            int index = origin.GetInteger() & IndexMask;

            long remaining = offset;
            while (true)
            {
                int available = segment!.Memory.Length - index;
                if (remaining < available)
                {
                    int resultIndex = index + (int)remaining;
                    return new SequencePosition(segment, segment == _endObject ? resultIndex : (resultIndex | FlagMultiSegment));
                }

                remaining -= available;
                if (segment == _endObject)
                {
                    if (remaining == 0 && index + available == _endInteger)
                        return End;

                    ThrowHelper.ThrowArgumentOutOfRange(nameof(offset));
                }

                ReadOnlySequenceSegment<T>? next = segment.Next;
                if (next is null)
                {
                    ThrowHelper.ThrowArgumentOutOfRange(nameof(offset));
                    return End;
                }

                segment = next;
                index = 0;
            }
        }

        /// <summary>
        /// Attempts to retrieve a memory segment starting at <paramref name="position"/>.
        /// </summary>
        public bool TryGet(ref SequencePosition position, out ReadOnlyMemory<T> memory, bool advance = true)
        {
            object? obj = position.GetObject();
            int integer = position.GetInteger();

            if (obj is null)
            {
                memory = ReadOnlyMemory<T>.Empty;
                return false;
            }

            if (!IsMultiSegment)
            {
                int end = _endInteger;
                if (integer >= end)
                {
                    memory = ReadOnlyMemory<T>.Empty;
                    return false;
                }

                memory = GetSingleSegmentMemory().Slice(integer - _startInteger);
                if (advance)
                    position = new SequencePosition(null, end);

                return true;
            }

            ReadOnlySequenceSegment<T> segment = (ReadOnlySequenceSegment<T>)obj;
            int index = integer & IndexMask;

            if (segment == _endObject)
            {
                if (index >= _endInteger)
                {
                    memory = ReadOnlyMemory<T>.Empty;
                    return false;
                }

                memory = segment.Memory.Slice(index, _endInteger - index);
                if (advance)
                    position = new SequencePosition(segment, _endInteger);

                return true;
            }

            if (index >= segment.Memory.Length)
            {
                memory = ReadOnlyMemory<T>.Empty;
                return false;
            }

            memory = segment.Memory.Slice(index);
            if (advance)
            {
                ReadOnlySequenceSegment<T>? next = segment.Next;
                if (next is null)
                    position = End;
                else
                    position = new SequencePosition(next, FlagMultiSegment);
            }

            return true;
        }

        /// <summary>
        /// Gets the offset of <paramref name="position"/> from the start of the sequence.
        /// </summary>
        public long GetOffset(SequencePosition position)
        {
            if (!IsMultiSegment)
            {
                int idx = position.GetObject() is null ? _endInteger : position.GetInteger();
                if (idx < _startInteger || idx > _endInteger)
                    ThrowHelper.ThrowArgumentOutOfRange(nameof(position));

                return idx - _startInteger;
            }

            ReadOnlySequenceSegment<T> startSegment = (ReadOnlySequenceSegment<T>)_startObject!;
            int startIndex = _startInteger & IndexMask;
            long startAbs = startSegment.RunningIndex + startIndex;

            if (position.GetObject() is null)
                return Length;

            ReadOnlySequenceSegment<T> posSegment = (ReadOnlySequenceSegment<T>)position.GetObject()!;
            int posIndex = position.GetInteger() & IndexMask;
            long posAbs = posSegment.RunningIndex + posIndex;

            long offset = posAbs - startAbs;
            if (offset < 0 || offset > Length)
                ThrowHelper.ThrowArgumentOutOfRange(nameof(position));

            return offset;
        }

        /// <summary>
        /// Copies the sequence into the destination <see cref="Span{T}"/>.
        /// </summary>
        public void CopyTo(Span<T> destination)
        {
            if (IsSingleSegment)
            {
                FirstSpan.CopyTo(destination);
                return;
            }

            SequencePosition pos = Start;
            int offset = 0;
            while (TryGet(ref pos, out ReadOnlyMemory<T> memory, advance: true))
            {
                ReadOnlySpan<T> span = memory.Span;
                span.CopyTo(destination.Slice(offset));
                offset += span.Length;
            }
        }

        /// <summary>
        /// Copies the sequence into a new array.
        /// </summary>
        public T[] ToArray()
        {
            long length = Length;
            if (length == 0)
                return Array.Empty<T>();

            T[] array = new T[length];
            CopyTo(array);
            return array;
        }

        /// <summary>
        /// Returns an enumerator over the segments of the <see cref="ReadOnlySequence{T}"/>.
        /// </summary>
        public Enumerator GetEnumerator() => new Enumerator(in this);

        private ReadOnlyMemory<T> GetSingleSegmentMemory()
        {
            int length = _endInteger - _startInteger;
            if (_startObject is T[] array)
                return new ReadOnlyMemory<T>(array, _startInteger, length);

            if (_startObject is ReadOnlyMemory<T> memory)
                return memory.Slice(_startInteger, length);

            return ReadOnlyMemory<T>.Empty;
        }

        /// <summary>
        /// Enumerates the memory segments of a <see cref="ReadOnlySequence{T}"/>.
        /// </summary>
        public struct Enumerator
        {
            private readonly ReadOnlySequence<T> _sequence;
            private SequencePosition _currentPosition;
            private ReadOnlyMemory<T> _currentMemory;

            internal Enumerator(in ReadOnlySequence<T> sequence)
            {
                _sequence = sequence;
                _currentPosition = sequence.Start;
                _currentMemory = default;
            }

            /// <summary>
            /// Gets the current memory segment.
            /// </summary>
            public ReadOnlyMemory<T> Current => _currentMemory;

            /// <summary>
            /// Advances the enumerator to the next memory segment.
            /// </summary>
            public bool MoveNext()
            {
                if (_currentPosition.GetObject() is null)
                    return false;

                return _sequence.TryGet(ref _currentPosition, out _currentMemory, advance: true);
            }
        }
    }

    internal static class ThrowHelper
    {
        public static void ThrowArgumentOutOfRange(string paramName) =>
            throw new ArgumentOutOfRangeException(paramName);
    }
}
