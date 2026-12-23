#nullable enable

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace System.Runtime.InteropServices
{
    /// <summary>提供受控非托管内存缓冲区的基类，支持边界检查读写与指针获取。</summary>
    public abstract unsafe class SafeBuffer : SafeHandleZeroOrMinusOneIsInvalid
    {
        private static readonly UIntPtr Uninitialized = new UIntPtr(unchecked((ulong)-1));
        private UIntPtr _numBytes;

        protected SafeBuffer(bool ownsHandle)
            : base(ownsHandle)
        {
            _numBytes = Uninitialized;
        }

        public ulong ByteLength
        {
            get
            {
                if (_numBytes == Uninitialized)
                    throw new InvalidOperationException("SafeBuffer has not been initialized.");
                return (ulong)_numBytes;
            }
        }

        public void Initialize(ulong numBytes)
        {
            if (IntPtr.Size == 4 && numBytes > uint.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(numBytes));
            _numBytes = new UIntPtr(numBytes);
        }

        public void Initialize(uint numElements, uint sizeOfEachElement)
        {
            Initialize((ulong)numElements * sizeOfEachElement);
        }

        public void Initialize<T>(uint numElements) where T : struct
        {
            Initialize(numElements, (uint)Unsafe.SizeOf<T>());
        }

        public void AcquirePointer(ref byte* pointer)
        {
            if (_numBytes == Uninitialized)
                throw new InvalidOperationException("SafeBuffer has not been initialized.");
            if (IsClosed || IsInvalid)
                throw new ObjectDisposedException(nameof(SafeBuffer));
            pointer = (byte*)handle;
        }

        public void ReleasePointer()
        {
            if (_numBytes == Uninitialized)
                throw new InvalidOperationException("SafeBuffer has not been initialized.");
        }

        public T Read<T>(ulong byteOffset) where T : struct
        {
            ulong size = (ulong)Unsafe.SizeOf<T>();
            EnsureBounds(byteOffset, size);
            T value = default;
            Buffer.MemoryCopy((byte*)handle + byteOffset, Unsafe.AsPointer(ref value), size, size);
            return value;
        }

        public void ReadArray<T>(ulong byteOffset, T[] array, int index, int count) where T : struct
        {
            if (array == null) throw new ArgumentNullException(nameof(array));
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (array.Length - index < count) throw new ArgumentException("Offset and length were out of bounds for the array.");
            if (count == 0) return;

            ulong elemSize = (ulong)Unsafe.SizeOf<T>();
            ulong totalBytes = elemSize * (ulong)count;
            EnsureBounds(byteOffset, totalBytes);
            byte* src = (byte*)handle + byteOffset;
            for (int i = 0; i < count; i++)
            {
                T item = default;
                Buffer.MemoryCopy(src + (ulong)i * elemSize, Unsafe.AsPointer(ref item), elemSize, elemSize);
                array[index + i] = item;
            }
        }

        public void ReadSpan<T>(ulong byteOffset, Span<T> buffer) where T : struct
        {
            if (buffer.Length == 0) return;
            ulong elemSize = (ulong)Unsafe.SizeOf<T>();
            ulong totalBytes = elemSize * (ulong)buffer.Length;
            EnsureBounds(byteOffset, totalBytes);
            byte* src = (byte*)handle + byteOffset;
            for (int i = 0; i < buffer.Length; i++)
            {
                T item = default;
                Buffer.MemoryCopy(src + (ulong)i * elemSize, Unsafe.AsPointer(ref item), elemSize, elemSize);
                buffer[i] = item;
            }
        }

        public void Write<T>(ulong byteOffset, T value) where T : struct
        {
            ulong size = (ulong)Unsafe.SizeOf<T>();
            EnsureBounds(byteOffset, size);
            Buffer.MemoryCopy(Unsafe.AsPointer(ref value), (byte*)handle + byteOffset, size, size);
        }

        public void WriteArray<T>(ulong byteOffset, T[] array, int index, int count) where T : struct
        {
            if (array == null) throw new ArgumentNullException(nameof(array));
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (array.Length - index < count) throw new ArgumentException("Offset and length were out of bounds for the array.");
            if (count == 0) return;

            ulong elemSize = (ulong)Unsafe.SizeOf<T>();
            ulong totalBytes = elemSize * (ulong)count;
            EnsureBounds(byteOffset, totalBytes);
            byte* dst = (byte*)handle + byteOffset;
            for (int i = 0; i < count; i++)
            {
                T item = array[index + i];
                Buffer.MemoryCopy(Unsafe.AsPointer(ref item), dst + (ulong)i * elemSize, elemSize, elemSize);
            }
        }

        public void WriteSpan<T>(ulong byteOffset, ReadOnlySpan<T> buffer) where T : struct
        {
            if (buffer.Length == 0) return;
            ulong elemSize = (ulong)Unsafe.SizeOf<T>();
            ulong totalBytes = elemSize * (ulong)buffer.Length;
            EnsureBounds(byteOffset, totalBytes);
            byte* dst = (byte*)handle + byteOffset;
            for (int i = 0; i < buffer.Length; i++)
            {
                T item = buffer[i];
                Buffer.MemoryCopy(Unsafe.AsPointer(ref item), dst + (ulong)i * elemSize, elemSize, elemSize);
            }
        }

        private void EnsureBounds(ulong byteOffset, ulong size)
        {
            ulong len = ByteLength;
            if (IsClosed || IsInvalid)
                throw new ObjectDisposedException(nameof(SafeBuffer));
            if (byteOffset > len || size > len - byteOffset)
                throw new ArgumentOutOfRangeException(nameof(byteOffset));
        }
    }
}
