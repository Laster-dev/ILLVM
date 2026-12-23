// MemoryPool.cs
#nullable enable

namespace System.Buffers
{
    /// <summary>Represents a memory block that can be owned and disposed (aligned with System.Buffers.IMemoryOwner&lt;T&gt;).</summary>
    public interface IMemoryOwner<T> : IDisposable
    {
        Memory<T> Memory { get; }
    }

    /// <summary>
    /// Abstract memory pool (aligned with System.Buffers.MemoryPool&lt;T&gt;).
    /// Default implementation rents arrays from <see cref="ArrayPool{T}.Shared"/>.
    /// </summary>
    public abstract class MemoryPool<T> : IDisposable
    {
        private static MemoryPool<T>? s_shared;

        public static MemoryPool<T> Shared
        {
            get
            {
                if (s_shared == null) s_shared = new ArrayMemoryPool<T>();
                return s_shared;
            }
        }

        public abstract int MaxBufferSize { get; }

        public abstract IMemoryOwner<T> Rent(int minBufferSize = -1);

        public void Dispose()
        {
            Dispose(true);
        }

        protected abstract void Dispose(bool disposing);
    }

    internal sealed class ArrayMemoryPool<T> : MemoryPool<T>
    {
        private const int DefaultBufferSize = 4096;

        public override int MaxBufferSize => int.MaxValue;

        public override IMemoryOwner<T> Rent(int minBufferSize = -1)
        {
            if (minBufferSize < -1) throw new ArgumentOutOfRangeException("minBufferSize");
            if (minBufferSize == 0) return new ArrayMemoryOwner(Array.Empty<T>());
            int requested = minBufferSize == -1 ? DefaultBufferSize : minBufferSize;
            T[] array = ArrayPool<T>.Shared.Rent(requested);
            return new ArrayMemoryOwner(array);
        }

        protected override void Dispose(bool disposing)
        {
            // The shared array pool owns no unmanaged resources.
        }

        private sealed class ArrayMemoryOwner : IMemoryOwner<T>
        {
            private T[]? _array;

            public ArrayMemoryOwner(T[] array)
            {
                _array = array;
            }

            public Memory<T> Memory
            {
                get
                {
                    T[]? array = _array;
                    return array == null ? Memory<T>.Empty : new Memory<T>(array);
                }
            }

            public void Dispose()
            {
                T[]? array = _array;
                _array = null;
                if (array != null) ArrayPool<T>.Shared.Return(array);
            }
        }
    }
}
