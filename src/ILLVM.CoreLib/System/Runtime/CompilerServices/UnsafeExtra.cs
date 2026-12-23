#nullable enable

namespace System.Runtime.CompilerServices;

public static unsafe partial class Unsafe
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IntPtr ByteOffset<T>(ref T origin, ref T target)
        => (IntPtr)((byte*)AsPointer(ref target) - (byte*)AsPointer(ref origin));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T ReadUnaligned<T>(ref byte source)
        => ReadUnaligned<T>(AsPointer(ref source));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool AreSame<T>(ref T left, ref T right)
        => AsPointer(ref left) == AsPointer(ref right);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsAddressGreaterThan<T>(ref T left, ref T right)
        => (nuint)AsPointer(ref left) > (nuint)AsPointer(ref right);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsAddressGreaterThanOrEqualTo<T>(ref T left, ref T right)
        => (nuint)AsPointer(ref left) >= (nuint)AsPointer(ref right);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsAddressLessThan<T>(ref T left, ref T right)
        => (nuint)AsPointer(ref left) < (nuint)AsPointer(ref right);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsAddressLessThanOrEqualTo<T>(ref T left, ref T right)
        => (nuint)AsPointer(ref left) <= (nuint)AsPointer(ref right);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsNullRef<T>(ref T source)
        => AsPointer(ref source) == null;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ref T Add<T>(ref T source, IntPtr elementOffset)
        => ref AddByteOffset(ref source, (IntPtr)((long)elementOffset * SizeOf<T>()));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ref T Add<T>(ref T source, UIntPtr elementOffset)
        => ref AddByteOffset(ref source, (IntPtr)((ulong)elementOffset * (ulong)(uint)SizeOf<T>()));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ref T AddByteOffset<T>(ref T source, UIntPtr byteOffset)
        => ref AddByteOffset(ref source, (IntPtr)(nuint)byteOffset);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ref T NullRef<T>()
        => ref AsRef<T>(null);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ref T Subtract<T>(ref T source, IntPtr elementOffset)
        => ref AddByteOffset(ref source, (IntPtr)(-(long)elementOffset * SizeOf<T>()));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ref T Subtract<T>(ref T source, UIntPtr elementOffset)
        => ref AddByteOffset(ref source, (IntPtr)(-(long)((ulong)elementOffset * (ulong)(uint)SizeOf<T>())));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ref T Subtract<T>(ref T source, int elementOffset)
        => ref AddByteOffset(ref source, (IntPtr)(-(long)elementOffset * SizeOf<T>()));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ref T SubtractByteOffset<T>(ref T source, IntPtr byteOffset)
        => ref AddByteOffset(ref source, (IntPtr)(-(long)byteOffset));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ref T SubtractByteOffset<T>(ref T source, UIntPtr byteOffset)
        => ref AddByteOffset(ref source, (IntPtr)(-(long)(ulong)byteOffset));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ref T Unbox<T>(object box)
        => throw new NotSupportedException("Value-type boxing is not supported in ILLVM.");

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Copy<T>(ref T destination, void* source)
    {
        if (source == null)
            throw new ArgumentNullException(nameof(source));
        destination = ReadUnaligned<T>(source);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Copy<T>(void* destination, ref T source)
    {
        if (destination == null)
            throw new ArgumentNullException(nameof(destination));
        WriteUnaligned(destination, source);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void CopyBlock(ref byte destination, ref byte source, uint byteCount)
    {
        byte* dst = (byte*)AsPointer(ref destination);
        byte* src = (byte*)AsPointer(ref source);
        for (uint i = 0; i < byteCount; i++)
            dst[i] = src[i];
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void CopyBlockUnaligned(ref byte destination, ref byte source, uint byteCount)
        => CopyBlock(ref destination, ref source, byteCount);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void InitBlock(ref byte startAddress, byte value, uint byteCount)
    {
        byte* dst = (byte*)AsPointer(ref startAddress);
        for (uint i = 0; i < byteCount; i++)
            dst[i] = value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void InitBlockUnaligned(ref byte startAddress, byte value, uint byteCount)
        => InitBlock(ref startAddress, value, byteCount);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void WriteUnaligned<T>(ref byte destination, T value)
        => WriteUnaligned(AsPointer(ref destination), value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void* Add<T>(void* source, int elementOffset)
        => (byte*)source + ((long)elementOffset * SizeOf<T>());

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void* Subtract<T>(void* source, int elementOffset)
        => (byte*)source - ((long)elementOffset * SizeOf<T>());
}