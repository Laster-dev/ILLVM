namespace System.Runtime.CompilerServices
{
    /// <summary>
    /// 提供低层零开销非托管内存与指针操作（对齐 .NET 11 System.Runtime.CompilerServices.Unsafe，
    /// 泛型方法由 ILLVM 编译器直接内联为 LLVM IR 原语，无 unmanaged 约束限制）。
    /// </summary>
    public static unsafe partial class Unsafe
    {
        public static int SizeOf<T>() => 0;

        public static T Read<T>(void* source) => default;
        public static T ReadUnaligned<T>(void* source) => default;
        public static void Write<T>(void* destination, T value) { }
        public static void WriteUnaligned<T>(void* destination, T value) { }

        public static ref T AsRef<T>(void* source) => throw null;
        public static ref T AsRef<T>(in T source) => throw null;
        public static void* AsPointer<T>(ref readonly T value) => null;
        public static T As<T>(object o) where T : class => (T)o;
        public static ref TTo As<TFrom, TTo>(ref TFrom source) => throw null;

        public static ref T Add<T>(ref T source, int elementOffset) => throw null;
        public static ref T AddByteOffset<T>(ref T source, IntPtr byteOffset) => throw null;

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
