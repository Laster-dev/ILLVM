#nullable enable

using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace System.Collections
{
    public sealed class BitArray : ICollection
    {
        private const int BitsPerInt32 = 32;
        private const int BitsPerByte = 8;

        private int[] _array = Array.Empty<int>();
        private int _length;
        internal int[] RawArray => _array;
        private int _version;
        private object? _syncRoot;

        public BitArray(int length)
            : this(length, false)
        {
        }

        public BitArray(int length, bool defaultValue)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(length);

            _array = new int[GetInt32ArrayLengthFromBitLength(length)];
            _length = length;

            if (defaultValue)
            {
                int fillValue = unchecked((int)0xFFFFFFFF);
                Array.Fill(_array, fillValue);
                MaskUnusedBits();
            }

            _version = 0;
        }

        public BitArray(byte[] bytes)
        {
            ArgumentNullException.ThrowIfNull(bytes);
            InitializeFromBytes(bytes);
        }

        public BitArray(ReadOnlySpan<byte> bytes)
        {
            InitializeFromBytes(bytes);
        }

        public BitArray(bool[] values)
        {
            ArgumentNullException.ThrowIfNull(values);
            InitializeFromBooleans(values);
        }

        public BitArray(ReadOnlySpan<bool> values)
        {
            InitializeFromBooleans(values);
        }

        public BitArray(int[] values)
        {
            ArgumentNullException.ThrowIfNull(values);
            InitializeFromInt32s(values);
        }

        public BitArray(ReadOnlySpan<int> values)
        {
            InitializeFromInt32s(values);
        }

        public BitArray(BitArray bits)
        {
            ArgumentNullException.ThrowIfNull(bits);

            int intLength = GetInt32ArrayLengthFromBitLength(bits._length);
            _array = new int[intLength];
            Array.Copy(bits._array, _array, intLength);
            _length = bits._length;
            _version = bits._version;
        }

        public int Length
        {
            get => _length;
            set
            {
                ArgumentOutOfRangeException.ThrowIfNegative(value);

                if (value < _length)
                {
                    int newIntLen = GetInt32ArrayLengthFromBitLength(value);
                    int oldIntLen = GetInt32ArrayLengthFromBitLength(_length);
                    if (oldIntLen > newIntLen)
                        Array.Clear(_array, newIntLen, oldIntLen - newIntLen);
                    _length = value;
                    MaskUnusedBits();
                }
                else if (value > _length)
                {
                    int oldIntLen = GetInt32ArrayLengthFromBitLength(_length);
                    MaskUnusedBits();
                    int newIntLen = GetInt32ArrayLengthFromBitLength(value);
                    if (newIntLen > _array.Length)
                    {
                        int[] newArr = new int[newIntLen];
                        Array.Copy(_array, newArr, oldIntLen);
                        _array = newArr;
                    }
                    else if (newIntLen > oldIntLen)
                    {
                        Array.Clear(_array, oldIntLen, newIntLen - oldIntLen);
                    }
                    _length = value;
                }

                _version++;
            }
        }

        public bool this[int index]
        {
            get => Get(index);
            set => Set(index, value);
        }

        public int Count => _length;

        public object SyncRoot
        {
            get
            {
                if (_syncRoot is null)
                {
                    System.Threading.Interlocked.CompareExchange(ref _syncRoot, new object(), null);
                }
                return _syncRoot;
            }
        }

        public bool IsSynchronized => false;

        public bool IsReadOnly => false;

        public bool Get(int index)
        {
            if ((uint)index >= (uint)_length)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return (_array[index >> 5] & (1 << (index & 31))) != 0;
        }

        public void Set(int index, bool value)
        {
            if ((uint)index >= (uint)_length)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            int bitMask = 1 << (index & 31);
            if (value)
            {
                _array[index >> 5] |= bitMask;
            }
            else
            {
                _array[index >> 5] &= ~bitMask;
            }

            _version++;
        }

        public void SetAll(bool value)
        {
            int fillValue = value ? unchecked((int)0xFFFFFFFF) : 0;
            int intLength = GetInt32ArrayLengthFromBitLength(_length);
            Array.Fill(_array, fillValue, 0, intLength);
            if (value)
            {
                MaskUnusedBits();
            }

            _version++;
        }

        public BitArray And(BitArray value)
        {
            ArgumentNullException.ThrowIfNull(value);
            if (_length != value._length)
            {
                throw new ArgumentException("Array lengths must be equal.", nameof(value));
            }

            int intLength = GetInt32ArrayLengthFromBitLength(_length);
            for (int i = 0; i < intLength; i++)
            {
                _array[i] &= value._array[i];
            }

            _version++;
            return this;
        }

        public BitArray Or(BitArray value)
        {
            ArgumentNullException.ThrowIfNull(value);
            if (_length != value._length)
            {
                throw new ArgumentException("Array lengths must be equal.", nameof(value));
            }

            int intLength = GetInt32ArrayLengthFromBitLength(_length);
            for (int i = 0; i < intLength; i++)
            {
                _array[i] |= value._array[i];
            }

            MaskUnusedBits();
            _version++;
            return this;
        }

        public BitArray Xor(BitArray value)
        {
            ArgumentNullException.ThrowIfNull(value);
            if (_length != value._length)
            {
                throw new ArgumentException("Array lengths must be equal.", nameof(value));
            }

            int intLength = GetInt32ArrayLengthFromBitLength(_length);
            for (int i = 0; i < intLength; i++)
            {
                _array[i] ^= value._array[i];
            }

            MaskUnusedBits();
            _version++;
            return this;
        }

        public BitArray Not()
        {
            int intLength = GetInt32ArrayLengthFromBitLength(_length);
            for (int i = 0; i < intLength; i++)
            {
                _array[i] = ~_array[i];
            }

            MaskUnusedBits();
            _version++;
            return this;
        }

        public BitArray LeftShift(int count)
        {
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count));

            if (count == 0 || _length == 0)
            {
                _version++;
                return this;
            }

            int intLength = GetInt32ArrayLengthFromBitLength(_length);

            if (count >= _length)
            {
                Array.Clear(_array, 0, intLength);
                _version++;
                return this;
            }

            int wordShift = count >> 5;
            int bitShift = count & 31;

            if (bitShift == 0)
            {
                for (int i = intLength - 1; i >= wordShift; i--)
                {
                    _array[i] = _array[i - wordShift];
                }
            }
            else
            {
                int carryShift = BitsPerInt32 - bitShift;
                for (int i = intLength - 1; i > wordShift; i--)
                {
                    uint hi = (uint)_array[i - wordShift] << bitShift;
                    uint lo = (uint)_array[i - wordShift - 1] >> carryShift;
                    _array[i] = (int)(hi | lo);
                }

                _array[wordShift] = (int)((uint)_array[0] << bitShift);
            }

            Array.Clear(_array, 0, wordShift);
            MaskUnusedBits();
            _version++;
            return this;
        }

        public BitArray RightShift(int count)
        {
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count));

            if (count == 0 || _length == 0)
            {
                _version++;
                return this;
            }

            int intLength = GetInt32ArrayLengthFromBitLength(_length);

            if (count >= _length)
            {
                Array.Clear(_array, 0, intLength);
                _version++;
                return this;
            }

            int wordShift = count >> 5;
            int bitShift = count & 31;
            int limit = intLength - wordShift;

            if (bitShift == 0)
            {
                for (int i = 0; i < limit; i++)
                {
                    _array[i] = _array[i + wordShift];
                }
            }
            else
            {
                int carryShift = BitsPerInt32 - bitShift;
                for (int i = 0; i < limit - 1; i++)
                {
                    uint lo = (uint)_array[i + wordShift] >> bitShift;
                    uint hi = (uint)_array[i + wordShift + 1] << carryShift;
                    _array[i] = (int)(lo | hi);
                }

                _array[limit - 1] = (int)((uint)_array[intLength - 1] >> bitShift);
            }

            Array.Clear(_array, limit, wordShift);
            _version++;
            return this;
        }

        public bool HasAllSet()
        {
            if (_length == 0)
            {
                return true;
            }

            int intLength = GetInt32ArrayLengthFromBitLength(_length);
            int fullWords = _length >> 5;
            const int allOnes = unchecked((int)0xFFFFFFFF);

            for (int i = 0; i < fullWords; i++)
            {
                if (_array[i] != allOnes)
                {
                    return false;
                }
            }

            int extraBits = _length & 31;
            if (extraBits != 0)
            {
                int mask = (1 << extraBits) - 1;
                if ((_array[intLength - 1] & mask) != mask)
                {
                    return false;
                }
            }

            return true;
        }

        public bool HasAnySet()
        {
            if (_length == 0)
            {
                return false;
            }

            int fullWords = _length >> 5;
            for (int i = 0; i < fullWords; i++)
            {
                if (_array[i] != 0)
                {
                    return true;
                }
            }

            int extraBits = _length & 31;
            if (extraBits != 0)
            {
                int mask = (1 << extraBits) - 1;
                if ((_array[fullWords] & mask) != 0)
                {
                    return true;
                }
            }

            return false;
        }

        public int PopCount()
        {
            if (_length == 0)
            {
                return 0;
            }

            int fullWords = _length >> 5;
            int total = 0;
            for (int i = 0; i < fullWords; i++)
            {
                total += PopCountUInt32((uint)_array[i]);
            }

            int extraBits = _length & 31;
            if (extraBits != 0)
            {
                uint mask = (1u << extraBits) - 1u;
                total += PopCountUInt32((uint)_array[fullWords] & mask);
            }

            return total;
        }

        public object Clone()
        {
            return new BitArray(this);
        }

        public void CopyTo(Array array, int index)
        {
            ArgumentNullException.ThrowIfNull(array);
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            if (array.Rank != 1)
            {
                throw new ArgumentException("Only single-dimensional arrays are supported.", nameof(array));
            }

            if (array is int[] intArray)
            {
                int intLength = GetInt32ArrayLengthFromBitLength(_length);
                if (array.Length - index < intLength)
                {
                    throw new ArgumentException("Destination array is not long enough.", nameof(array));
                }

                Array.Copy(_array, 0, intArray, index, intLength);
            }
            else if (array is byte[] byteArray)
            {
                int byteLength = (_length + 7) >> 3;
                if (array.Length - index < byteLength)
                {
                    throw new ArgumentException("Destination array is not long enough.", nameof(array));
                }

                for (int i = 0; i < byteLength; i++)
                {
                    byteArray[index + i] = (byte)((uint)_array[i >> 2] >> ((i & 3) << 3));
                }
            }
            else if (array is bool[] boolArray)
            {
                if (array.Length - index < _length)
                {
                    throw new ArgumentException("Destination array is not long enough.", nameof(array));
                }

                for (int i = 0; i < _length; i++)
                {
                    boolArray[index + i] = (_array[i >> 5] & (1 << (i & 31))) != 0;
                }
            }
            else
            {
                throw new ArgumentException("Unsupported array element type.", nameof(array));
            }
        }

        public IEnumerator GetEnumerator()
        {
            return new BitArrayEnumerator(this);
        }

        private void InitializeFromBytes(ReadOnlySpan<byte> bytes)
        {
            if (bytes.Length > int.MaxValue / BitsPerByte)
            {
                throw new ArgumentException("Byte array is too large.", nameof(bytes));
            }

            int length = bytes.Length * BitsPerByte;
            int intLength = GetInt32ArrayLengthFromBitLength(length);
            _array = new int[intLength];
            _length = length;

            int i = 0;
            int j = 0;
            while (bytes.Length - j >= 4)
            {
                _array[i++] = bytes[j]
                    | (bytes[j + 1] << 8)
                    | (bytes[j + 2] << 16)
                    | (bytes[j + 3] << 24);
                j += 4;
            }

            int remaining = bytes.Length - j;
            if (remaining > 0)
            {
                int value = 0;
                for (int k = 0; k < remaining; k++)
                {
                    value |= bytes[j + k] << (k * 8);
                }
                _array[i] = value;
            }

            _version = 0;
        }

        private void InitializeFromBooleans(ReadOnlySpan<bool> values)
        {
            int length = values.Length;
            _array = new int[GetInt32ArrayLengthFromBitLength(length)];
            _length = length;

            for (int i = 0; i < length; i++)
            {
                if (values[i])
                {
                    _array[i >> 5] |= 1 << (i & 31);
                }
            }

            _version = 0;
        }

        private void InitializeFromInt32s(ReadOnlySpan<int> values)
        {
            if (values.Length > int.MaxValue / BitsPerInt32)
            {
                throw new ArgumentException("Int32 array is too large.", nameof(values));
            }

            int length = values.Length * BitsPerInt32;
            _array = new int[values.Length];
            values.CopyTo(_array);
            _length = length;
            _version = 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void MaskUnusedBits()
        {
            int extraBits = _length & 31;
            if (extraBits != 0)
            {
                int lastIndex = (_length >> 5);
                _array[lastIndex] &= (1 << extraBits) - 1;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int GetInt32ArrayLengthFromBitLength(int bitLength)
        {
            return (int)(((uint)bitLength + 31u) >> 5);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int PopCountUInt32(uint value)
        {
            value -= (value >> 1) & 0x55555555u;
            value = (value & 0x33333333u) + ((value >> 2) & 0x33333333u);
            value = (value + (value >> 4)) & 0x0F0F0F0Fu;
            return (int)((value * 0x01010101u) >> 24);
        }

        private sealed class BitArrayEnumerator : IEnumerator, ICloneable
        {
            private readonly BitArray _bitArray;
            private readonly int _version;
            private int _index;
            private bool _currentElement;

            internal BitArrayEnumerator(BitArray bitArray)
            {
                _bitArray = bitArray;
                _version = bitArray._version;
                _index = -1;
            }

            public object Clone()
            {
                return new BitArrayEnumerator(_bitArray)
                {
                    _index = _index,
                    _currentElement = _currentElement
                };
            }

            public bool MoveNext()
            {
                if (_version != _bitArray._version)
                {
                    throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                }

                if (_index < _bitArray._length - 1)
                {
                    _index++;
                    _currentElement = _bitArray.Get(_index);
                    return true;
                }

                _index = _bitArray._length;
                return false;
            }

            public object Current
            {
                get
                {
                    if (_index < 0 || _index >= _bitArray._length)
                    {
                        throw new InvalidOperationException("Enumeration has either not started or has already finished.");
                    }

                    return _currentElement;
                }
            }

            public void Reset()
            {
                if (_version != _bitArray._version)
                {
                    throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
                }

                _index = -1;
            }
        }
    }
}
