using System.Runtime.InteropServices;

namespace System
{
    /// <summary>操作基元类型数组的底层字节块（与官方 .NET 11 System.Buffer 100% 对齐）。</summary>
    public static class Buffer
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_buffer_byte_length")]
        private static extern int NativeByteLength(Array array);

        [DllImport("illvm_runtime", EntryPoint = "illvm_buffer_get_byte")]
        private static extern byte NativeGetByte(Array array, int index);

        [DllImport("illvm_runtime", EntryPoint = "illvm_buffer_set_byte")]
        private static extern void NativeSetByte(Array array, int index, byte value);

        [DllImport("illvm_runtime", EntryPoint = "illvm_buffer_block_copy")]
        private static extern void NativeBlockCopy(Array src, int srcOffset, Array dst, int dstOffset, int count);

        [DllImport("illvm_runtime", EntryPoint = "illvm_buffer_mem_copy")]
        private static extern unsafe void NativeMemoryCopy(void* src, void* dst, ulong count);

        /// <summary>返回指定数组中的字节数。</summary>
        public static int ByteLength(Array array)
        {
            if (array == null) throw new ArgumentNullException("array");
            return NativeByteLength(array);
        }

        /// <summary>检索指定数组中指定位置的字节。</summary>
        public static byte GetByte(Array array, int index)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (index < 0 || index >= NativeByteLength(array))
                throw new ArgumentOutOfRangeException("index");
            return NativeGetByte(array, index);
        }

        /// <summary>将指定值分配给特定数组中特定位置的字节。</summary>
        public static void SetByte(Array array, int index, byte value)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (index < 0 || index >= NativeByteLength(array))
                throw new ArgumentOutOfRangeException("index");
            NativeSetByte(array, index, value);
        }

        /// <summary>将指定数目的字节从起始于特定偏移量的源数组复制到起始于特定偏移量的目标数组。</summary>
        public static void BlockCopy(Array src, int srcOffset, Array dst, int dstOffset, int count)
        {
            if (src == null) throw new ArgumentNullException("src");
            if (dst == null) throw new ArgumentNullException("dst");
            if (srcOffset < 0 || dstOffset < 0 || count < 0)
                throw new ArgumentOutOfRangeException("count");
            if (srcOffset + count > NativeByteLength(src) || dstOffset + count > NativeByteLength(dst))
                throw new ArgumentException("Offset and length were out of bounds for the array.");
            NativeBlockCopy(src, srcOffset, dst, dstOffset, count);
        }

        /// <summary>将指定字节数从源地址复制到目标地址。</summary>
        public static unsafe void MemoryCopy(void* source, void* destination, long destinationSizeInBytes, long sourceBytesToCopy)
        {
            if (sourceBytesToCopy > destinationSizeInBytes)
                throw new ArgumentOutOfRangeException("sourceBytesToCopy");
            if (sourceBytesToCopy < 0)
                throw new ArgumentOutOfRangeException("sourceBytesToCopy");
            NativeMemoryCopy(source, destination, (ulong)sourceBytesToCopy);
        }

        /// <summary>将指定字节数从源地址复制到目标地址（无符号长度重载）。</summary>
        public static unsafe void MemoryCopy(void* source, void* destination, ulong destinationSizeInBytes, ulong sourceBytesToCopy)
        {
            if (sourceBytesToCopy > destinationSizeInBytes)
                throw new ArgumentOutOfRangeException("sourceBytesToCopy");
            NativeMemoryCopy(source, destination, sourceBytesToCopy);
        }
    }
}
