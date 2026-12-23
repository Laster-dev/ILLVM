// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

#nullable enable

namespace System.IO
{
    public unsafe class UnmanagedMemoryAccessor : IDisposable
    {
        private SafeBuffer? _buffer;
        private long _offset;
        private long _capacity;
        private FileAccess _access;
        private bool _isOpen;
        private byte* _pointer;

        protected UnmanagedMemoryAccessor()
        {
        }

        public UnmanagedMemoryAccessor(SafeBuffer buffer, long offset, long capacity)
        {
            Initialize(buffer, offset, capacity, FileAccess.Read);
        }

        public UnmanagedMemoryAccessor(SafeBuffer buffer, long offset, long capacity, FileAccess access)
        {
            Initialize(buffer, offset, capacity, access);
        }

        protected void Initialize(SafeBuffer buffer, long offset, long capacity, FileAccess access)
        {
            if (buffer == null)
                throw new ArgumentNullException(nameof(buffer));
            if (offset < 0)
                throw new ArgumentOutOfRangeException(nameof(offset));
            if (capacity < 0)
                throw new ArgumentOutOfRangeException(nameof(capacity));
            if (access < FileAccess.Read || access > FileAccess.ReadWrite)
                throw new ArgumentOutOfRangeException(nameof(access));
            if (_isOpen)
                throw new InvalidOperationException();

            if (buffer.ByteLength < (ulong)(offset + capacity))
                throw new ArgumentException();

            _buffer = buffer;
            _offset = offset;
            _capacity = capacity;
            _access = access;
            _isOpen = true;

            byte* ptr = null;
            buffer.AcquirePointer(ref ptr);
            _pointer = ptr + offset;
        }

        public bool CanRead => _isOpen && (_access & FileAccess.Read) != 0;

        public bool CanWrite => _isOpen && (_access & FileAccess.Write) != 0;

        public long Capacity => _capacity;

        protected bool IsOpen => _isOpen;

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (_isOpen)
            {
                _isOpen = false;
                if (_buffer != null)
                {
                    _buffer.ReleasePointer();
                    _buffer = null;
                }
                _pointer = null;
            }
        }

        private void EnsureReadable(long position, int size)
        {
            if (!_isOpen)
                throw new ObjectDisposedException(nameof(UnmanagedMemoryAccessor));
            if ((_access & FileAccess.Read) == 0)
                throw new NotSupportedException();
            if (position < 0)
                throw new ArgumentOutOfRangeException(nameof(position));
            if (position > _capacity - size)
                throw new ArgumentException();
        }

        private void EnsureWritable(long position, int size)
        {
            if (!_isOpen)
                throw new ObjectDisposedException(nameof(UnmanagedMemoryAccessor));
            if ((_access & FileAccess.Write) == 0)
                throw new NotSupportedException();
            if (position < 0)
                throw new ArgumentOutOfRangeException(nameof(position));
            if (position > _capacity - size)
                throw new ArgumentException();
        }

        public bool ReadBoolean(long position)
        {
            EnsureReadable(position, sizeof(bool));
            return *(_pointer + position) != 0;
        }

        public byte ReadByte(long position)
        {
            EnsureReadable(position, sizeof(byte));
            return *(_pointer + position);
        }

        public char ReadChar(long position)
        {
            EnsureReadable(position, sizeof(char));
            return *(char*)(_pointer + position);
        }

        public decimal ReadDecimal(long position)
        {
            EnsureReadable(position, sizeof(decimal));
            decimal result;
            Buffer.MemoryCopy(_pointer + position, &result, sizeof(decimal), sizeof(decimal));
            return result;
        }

        public double ReadDouble(long position)
        {
            EnsureReadable(position, sizeof(double));
            double result;
            Buffer.MemoryCopy(_pointer + position, &result, sizeof(double), sizeof(double));
            return result;
        }

        public short ReadInt16(long position)
        {
            EnsureReadable(position, sizeof(short));
            short result;
            Buffer.MemoryCopy(_pointer + position, &result, sizeof(short), sizeof(short));
            return result;
        }

        public int ReadInt32(long position)
        {
            EnsureReadable(position, sizeof(int));
            int result;
            Buffer.MemoryCopy(_pointer + position, &result, sizeof(int), sizeof(int));
            return result;
        }

        public long ReadInt64(long position)
        {
            EnsureReadable(position, sizeof(long));
            long result;
            Buffer.MemoryCopy(_pointer + position, &result, sizeof(long), sizeof(long));
            return result;
        }

        public sbyte ReadSByte(long position)
        {
            EnsureReadable(position, sizeof(sbyte));
            return *(sbyte*)(_pointer + position);
        }

        public float ReadSingle(long position)
        {
            EnsureReadable(position, sizeof(float));
            float result;
            Buffer.MemoryCopy(_pointer + position, &result, sizeof(float), sizeof(float));
            return result;
        }

        public ushort ReadUInt16(long position)
        {
            EnsureReadable(position, sizeof(ushort));
            ushort result;
            Buffer.MemoryCopy(_pointer + position, &result, sizeof(ushort), sizeof(ushort));
            return result;
        }

        public uint ReadUInt32(long position)
        {
            EnsureReadable(position, sizeof(uint));
            uint result;
            Buffer.MemoryCopy(_pointer + position, &result, sizeof(uint), sizeof(uint));
            return result;
        }

        public ulong ReadUInt64(long position)
        {
            EnsureReadable(position, sizeof(ulong));
            ulong result;
            Buffer.MemoryCopy(_pointer + position, &result, sizeof(ulong), sizeof(ulong));
            return result;
        }

        public void Read<T>(long position, out T structure) where T : struct
        {
            int size = Unsafe.SizeOf<T>();
            EnsureReadable(position, size);
            structure = default;
            void* dst = Unsafe.AsPointer(ref structure);
            Buffer.MemoryCopy(_pointer + position, dst, size, size);
        }

        public int ReadArray<T>(long position, T[] array, int offset, int count) where T : struct
        {
            if (array == null)
                throw new ArgumentNullException(nameof(array));
            if (offset < 0)
                throw new ArgumentOutOfRangeException(nameof(offset));
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count));
            if (array.Length - offset < count)
                throw new ArgumentException();
            if (!_isOpen)
                throw new ObjectDisposedException(nameof(UnmanagedMemoryAccessor));
            if ((_access & FileAccess.Read) == 0)
                throw new NotSupportedException();
            if (position < 0)
                throw new ArgumentOutOfRangeException(nameof(position));

            int elementSize = Unsafe.SizeOf<T>();
            long totalBytes = (long)count * elementSize;
            long availableBytes = _capacity - position;
            if (availableBytes <= 0)
                return 0;

            int elementsToRead = count;
            if (totalBytes > availableBytes)
            {
                elementsToRead = (int)(availableBytes / elementSize);
                totalBytes = (long)elementsToRead * elementSize;
            }

            if (elementsToRead == 0)
                return 0;

            void* dst = Unsafe.AsPointer(ref array[offset]);
            Buffer.MemoryCopy(_pointer + position, dst, totalBytes, totalBytes);
            return elementsToRead;
        }

        public void Write(long position, bool value)
        {
            EnsureWritable(position, sizeof(bool));
            *(_pointer + position) = value ? (byte)1 : (byte)0;
        }

        public void Write(long position, byte value)
        {
            EnsureWritable(position, sizeof(byte));
            *(_pointer + position) = value;
        }

        public void Write(long position, char value)
        {
            EnsureWritable(position, sizeof(char));
            *(char*)(_pointer + position) = value;
        }

        public void Write(long position, decimal value)
        {
            EnsureWritable(position, sizeof(decimal));
            Buffer.MemoryCopy(&value, _pointer + position, sizeof(decimal), sizeof(decimal));
        }

        public void Write(long position, double value)
        {
            EnsureWritable(position, sizeof(double));
            Buffer.MemoryCopy(&value, _pointer + position, sizeof(double), sizeof(double));
        }

        public void Write(long position, short value)
        {
            EnsureWritable(position, sizeof(short));
            Buffer.MemoryCopy(&value, _pointer + position, sizeof(short), sizeof(short));
        }

        public void Write(long position, int value)
        {
            EnsureWritable(position, sizeof(int));
            Buffer.MemoryCopy(&value, _pointer + position, sizeof(int), sizeof(int));
        }

        public void Write(long position, long value)
        {
            EnsureWritable(position, sizeof(long));
            Buffer.MemoryCopy(&value, _pointer + position, sizeof(long), sizeof(long));
        }

        public void Write(long position, sbyte value)
        {
            EnsureWritable(position, sizeof(sbyte));
            *(sbyte*)(_pointer + position) = value;
        }

        public void Write(long position, float value)
        {
            EnsureWritable(position, sizeof(float));
            Buffer.MemoryCopy(&value, _pointer + position, sizeof(float), sizeof(float));
        }

        public void Write(long position, ushort value)
        {
            EnsureWritable(position, sizeof(ushort));
            Buffer.MemoryCopy(&value, _pointer + position, sizeof(ushort), sizeof(ushort));
        }

        public void Write(long position, uint value)
        {
            EnsureWritable(position, sizeof(uint));
            Buffer.MemoryCopy(&value, _pointer + position, sizeof(uint), sizeof(uint));
        }

        public void Write(long position, ulong value)
        {
            EnsureWritable(position, sizeof(ulong));
            Buffer.MemoryCopy(&value, _pointer + position, sizeof(ulong), sizeof(ulong));
        }

        public void Write<T>(long position, ref T structure) where T : struct
        {
            int size = Unsafe.SizeOf<T>();
            EnsureWritable(position, size);
            void* src = Unsafe.AsPointer(ref structure);
            Buffer.MemoryCopy(src, _pointer + position, size, size);
        }

        public void WriteArray<T>(long position, T[] array, int offset, int count) where T : struct
        {
            if (array == null)
                throw new ArgumentNullException(nameof(array));
            if (offset < 0)
                throw new ArgumentOutOfRangeException(nameof(offset));
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count));
            if (array.Length - offset < count)
                throw new ArgumentException();

            int elementSize = Unsafe.SizeOf<T>();
            long totalBytes = (long)count * elementSize;
            EnsureWritable(position, (int)Math.Min(totalBytes, int.MaxValue));
            if (totalBytes > _capacity - position)
                throw new ArgumentException();

            if (count == 0)
                return;

            void* src = Unsafe.AsPointer(ref array[offset]);
            Buffer.MemoryCopy(src, _pointer + position, totalBytes, totalBytes);
        }
    }
}