using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace System.Runtime.InteropServices
{
    /// <summary>提供 Span&lt;T&gt; / ReadOnlySpan&lt;T&gt; 的低层零拷贝内存视图转换（对齐 .NET 11 MemoryMarshal）。</summary>
    public static unsafe partial class MemoryMarshal
    {
        public static ref T GetReference<T>(Span<T> span) where T : unmanaged
            => ref Unsafe.AsRef<T>(span._ptr);

        public static ref T GetReference<T>(ReadOnlySpan<T> span) where T : unmanaged
            => ref Unsafe.AsRef<T>(span._ptr);

        public static ref T GetArrayDataReference<T>(T[] array) where T : unmanaged
        {
            if (array == null) throw new ArgumentNullException("array");
            return ref Unsafe.AsRef<T>(CompilerIntrinsics.GetArrayDataPointer(array));
        }

        public static Span<byte> AsBytes<T>(Span<T> span) where T : unmanaged
            => new Span<byte>(span._owner, span._ptr, checked(span._length * sizeof(T)));

        public static ReadOnlySpan<byte> AsBytes<T>(ReadOnlySpan<T> span) where T : unmanaged
            => new ReadOnlySpan<byte>(span._owner, span._ptr, checked(span._length * sizeof(T)));

        public static Span<TTo> Cast<TFrom, TTo>(Span<TFrom> span)
            where TFrom : unmanaged
            where TTo : unmanaged
        {
            long byteLen = (long)span._length * sizeof(TFrom);
            return new Span<TTo>(span._owner, span._ptr, (int)(byteLen / sizeof(TTo)));
        }

        public static ReadOnlySpan<TTo> Cast<TFrom, TTo>(ReadOnlySpan<TFrom> span)
            where TFrom : unmanaged
            where TTo : unmanaged
        {
            long byteLen = (long)span._length * sizeof(TFrom);
            return new ReadOnlySpan<TTo>(span._owner, span._ptr, (int)(byteLen / sizeof(TTo)));
        }

        public static Span<T> CreateSpan<T>(ref T reference, int length) where T : unmanaged
            => new Span<T>(null, (byte*)Unsafe.AsPointer(ref reference), length);

        public static ReadOnlySpan<T> CreateReadOnlySpan<T>(ref T reference, int length) where T : unmanaged
            => new ReadOnlySpan<T>(null, (byte*)Unsafe.AsPointer(ref reference), length);

        public static T Read<T>(ReadOnlySpan<byte> source) where T : unmanaged
        {
            if (source.Length < sizeof(T)) throw new ArgumentOutOfRangeException("source");
            return *(T*)source._ptr;
        }

        public static bool TryRead<T>(ReadOnlySpan<byte> source, out T value) where T : unmanaged
        {
            if (source.Length < sizeof(T)) { value = default; return false; }
            value = *(T*)source._ptr;
            return true;
        }

        public static void Write<T>(Span<byte> destination, in T value) where T : unmanaged
        {
            if (destination.Length < sizeof(T)) throw new ArgumentOutOfRangeException("destination");
            *(T*)destination._ptr = value;
        }

        public static bool TryWrite<T>(Span<byte> destination, in T value) where T : unmanaged
        {
            if (destination.Length < sizeof(T)) return false;
            *(T*)destination._ptr = value;
            return true;
        }
    }

    /// <summary>提供集合内部存储的零拷贝访问（对齐 .NET 11 CollectionsMarshal）。</summary>
    public static class CollectionsMarshal
    {
        public static Span<T> AsSpan<T>(List<T> list)
            => list == null ? Span<T>.Empty : list.AsSpanInternal();

        public static ref TValue GetValueRefOrAddDefault<TKey, TValue>(Dictionary<TKey, TValue> dictionary, TKey key, out bool exists)
        {
            if (dictionary == null) throw new ArgumentNullException(nameof(dictionary));
            return ref dictionary.GetValueRefOrAddDefaultInternal(key, out exists);
        }
    }
}
