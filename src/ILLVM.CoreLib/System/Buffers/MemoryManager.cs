using System;
using System.Runtime.InteropServices;

namespace System.Buffers
{
    /// <summary>支持固定与释放由 <see cref="MemoryManager{T}"/> 管理的内存（与 .NET 11 System.Buffers.IPinnable 对齐）。</summary>
    public interface IPinnable
    {
        MemoryHandle Pin(int elementIndex);
        void Unpin();
    }

    /// <summary>表示已固定的内存句柄（与 .NET 11 System.Buffers.MemoryHandle 对齐）。</summary>
    public unsafe struct MemoryHandle : IDisposable
    {
        private void* _pointer;
        private GCHandle _handle;
        private IPinnable _pinnable;

        public MemoryHandle(void* pointer, GCHandle handle = default, IPinnable pinnable = default)
        {
            _pointer = pointer;
            _handle = handle;
            _pinnable = pinnable;
        }

        public void* Pointer => _pointer;

        public void Dispose()
        {
            if (_handle.IsAllocated)
            {
                _handle.Free();
            }

            if (_pinnable != null)
            {
                _pinnable.Unpin();
                _pinnable = null;
            }

            _pointer = null;
        }
    }

    /// <summary>管理 <see cref="Memory{T}"/> 的抽象基类（与 .NET 11 System.Buffers.MemoryManager&lt;T&gt; 对齐）。</summary>
    public abstract class MemoryManager<T> : IMemoryOwner<T>, IPinnable
    {
        public virtual Memory<T> Memory => new Memory<T>(this, GetSpan().Length);

        public abstract Span<T> GetSpan();
        public abstract MemoryHandle Pin(int elementIndex = 0);
        public abstract void Unpin();

        protected Memory<T> CreateMemory(int length) => new Memory<T>(this, length);
        protected Memory<T> CreateMemory(int start, int length) => new Memory<T>(this, start, length);

        protected internal virtual bool TryGetArray(out ArraySegment<T> segment)
        {
            segment = default;
            return false;
        }

        void IDisposable.Dispose() => Dispose(true);

        protected abstract void Dispose(bool disposing);
    }
}
