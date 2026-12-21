namespace System.Runtime.CompilerServices
{
    /// <summary>提供低层零开销非托管内存与指针操作（对齐 .NET 11 System.Runtime.CompilerServices.Unsafe）。</summary>
    public static unsafe class Unsafe
    {
        public static int SizeOf<T>() where T : unmanaged => sizeof(T);

        public static T Read<T>(void* source) where T : unmanaged => *(T*)source;
        public static T ReadUnaligned<T>(void* source) where T : unmanaged => *(T*)source;
        public static void Write<T>(void* destination, T value) where T : unmanaged => *(T*)destination = value;
        public static void WriteUnaligned<T>(void* destination, T value) where T : unmanaged => *(T*)destination = value;

        public static ref T AsRef<T>(void* source) where T : unmanaged => ref *(T*)source;
        public static void* AsPointer<T>(ref T value) where T : unmanaged
        {
            fixed (T* p = &value) return p;
        }

        public static ref T Add<T>(ref T source, int elementOffset) where T : unmanaged
        {
            fixed (T* p = &source) return ref *(p + elementOffset);
        }

        public static ref T AddByteOffset<T>(ref T source, IntPtr byteOffset) where T : unmanaged
        {
            fixed (T* p = &source) return ref *(T*)((byte*)p + byteOffset.ToInt64());
        }

        public static void SkipInit<T>(out T value) => value = default;

        public static TTo BitCast<TFrom, TTo>(TFrom source)
            where TFrom : unmanaged
            where TTo : unmanaged
        {
            if (sizeof(TFrom) != sizeof(TTo))
                throw new NotSupportedException("BitCast requires types of identical size.");
            return *(TTo*)&source;
        }

        public static void CopyBlock(void* destination, void* source, uint byteCount)
        {
            byte* d = (byte*)destination;
            byte* s = (byte*)source;
            for (uint i = 0; i < byteCount; i++) d[i] = s[i];
        }

        public static void CopyBlockUnaligned(void* destination, void* source, uint byteCount)
            => CopyBlock(destination, source, byteCount);

        public static void InitBlock(void* startAddress, byte value, uint byteCount)
        {
            byte* d = (byte*)startAddress;
            for (uint i = 0; i < byteCount; i++) d[i] = value;
        }

        public static void InitBlockUnaligned(void* startAddress, byte value, uint byteCount)
            => InitBlock(startAddress, value, byteCount);
    }
}
