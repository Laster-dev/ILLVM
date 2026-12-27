using System.Runtime.InteropServices;

namespace System.IO.MemoryMappedFiles
{
    public enum MemoryMappedFileAccess
    {
        ReadWrite = 0,
        Read = 1,
        Write = 2,
        CopyOnWrite = 3,
        ReadExecute = 4,
        ReadWriteExecute = 5
    }

    public sealed unsafe class SafeMemoryMappedViewHandle : IDisposable
    {
        private readonly IntPtr _ptr;
        internal SafeMemoryMappedViewHandle(IntPtr ptr) { _ptr = ptr; }
        public bool IsInvalid => _ptr == IntPtr.Zero;
        public void AcquirePointer(ref byte* pointer) { pointer = (byte*)_ptr.ToPointer(); }
        public void ReleasePointer() { }
        public void Dispose() { }
    }

    /// <summary>
    /// 内存映射文件视图访问器（底层 Win32 MapViewOfFile，零 CRT、ARC 自动 Unmap）。
    /// </summary>
    public sealed class MemoryMappedViewAccessor : IDisposable
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_mmf_unmap_view")]  private static extern void NativeUnmap(IntPtr view);
        [DllImport("illvm_runtime", EntryPoint = "illvm_mmf_flush_view")]  private static extern void NativeFlush(IntPtr view, long size);
        [DllImport("illvm_runtime", EntryPoint = "illvm_mmf_read_bytes")]  private static extern void NativeRead(IntPtr view, long pos, byte[] dst, int off, int count);
        [DllImport("illvm_runtime", EntryPoint = "illvm_mmf_write_bytes")] private static extern void NativeWrite(IntPtr view, long pos, byte[] src, int off, int count);

        private IntPtr _viewPtr;
        private readonly long _capacity;
        private readonly bool _canWrite;
        private bool _disposed;

        internal MemoryMappedViewAccessor(IntPtr viewPtr, long capacity, bool canWrite)
        {
            _viewPtr = viewPtr;
            _capacity = capacity;
            _canWrite = canWrite;
        }

        public long Capacity => _capacity;
        public long PointerOffset => 0;
        public SafeMemoryMappedViewHandle SafeMemoryMappedViewHandle => new SafeMemoryMappedViewHandle(_viewPtr);
        public bool CanRead => !_disposed;
        public bool CanWrite => !_disposed && _canWrite;

        public void ReadArray(long position, byte[] array, int offset, int count)
        {
            if (_disposed) throw new ObjectDisposedException("MemoryMappedViewAccessor");
            if (array == null) throw new ArgumentNullException("array");
            if (position < 0 || count < 0 || position + count > _capacity) throw new ArgumentOutOfRangeException("position");
            NativeRead(_viewPtr, position, array, offset, count);
        }

        public void WriteArray(long position, byte[] array, int offset, int count)
        {
            if (_disposed) throw new ObjectDisposedException("MemoryMappedViewAccessor");
            if (!_canWrite) throw new NotSupportedException("View is read-only.");
            if (array == null) throw new ArgumentNullException("array");
            if (position < 0 || count < 0 || position + count > _capacity) throw new ArgumentOutOfRangeException("position");
            NativeWrite(_viewPtr, position, array, offset, count);
        }

        public byte ReadByte(long position)
        {
            byte[] b = new byte[1];
            ReadArray(position, b, 0, 1);
            return b[0];
        }

        public int ReadInt32(long position)
        {
            byte[] b = new byte[4];
            ReadArray(position, b, 0, 4);
            return BitConverter.ToInt32(b, 0);
        }

        public long ReadInt64(long position)
        {
            byte[] b = new byte[8];
            ReadArray(position, b, 0, 8);
            return BitConverter.ToInt64(b, 0);
        }

        public void Write(long position, byte value) => WriteArray(position, new byte[] { value }, 0, 1);
        public void Write(long position, int value) => WriteArray(position, BitConverter.GetBytes(value), 0, 4);
        public void Write(long position, long value) => WriteArray(position, BitConverter.GetBytes(value), 0, 8);

        public void Flush()
        {
            if (!_disposed && (nint)_viewPtr != (nint)0)
                NativeFlush(_viewPtr, _capacity);
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                if ((nint)_viewPtr != (nint)0)
                {
                    NativeUnmap(_viewPtr);
                    _viewPtr = default(IntPtr);
                }
            }
        }
    }

    /// <summary>
    /// 标准内存映射文件（对齐 System.IO.MemoryMappedFiles.MemoryMappedFile，纯 Win32 CreateFileMappingW，零 CRT）。
    /// </summary>
    public class MemoryMappedFile : IDisposable
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_mmf_create")]         private static extern IntPtr NativeCreate(IntPtr fileHandle, long capacity, int readOnly, string mapName);
        [DllImport("illvm_runtime", EntryPoint = "illvm_mmf_open")]           private static extern IntPtr NativeOpen(string mapName, int readOnly);
        [DllImport("illvm_runtime", EntryPoint = "illvm_mmf_map_view")]       private static extern IntPtr NativeMapView(IntPtr mapHandle, long offset, long size, int readOnly);
        [DllImport("illvm_runtime", EntryPoint = "illvm_sysio_close_handle")] private static extern void NativeClose(IntPtr handle);

        private IntPtr _mapHandle;
        private readonly long _capacity;
        private readonly bool _readOnly;
        private bool _disposed;

        private MemoryMappedFile(IntPtr mapHandle, long capacity, bool readOnly)
        {
            _mapHandle = mapHandle;
            _capacity = capacity;
            _readOnly = readOnly;
        }

        public static MemoryMappedFile CreateNew(string mapName, long capacity, MemoryMappedFileAccess access = MemoryMappedFileAccess.ReadWrite)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException("capacity");
            bool ro = access == MemoryMappedFileAccess.Read;
            IntPtr h = NativeCreate(default(IntPtr), capacity, ro ? 1 : 0, mapName);
            if ((nint)h == (nint)0) throw new IOException("CreateFileMappingW failed.");
            return new MemoryMappedFile(h, capacity, ro);
        }

        public static MemoryMappedFile CreateFromFile(string path, FileMode mode = FileMode.Open, string mapName = null, long capacity = 0, MemoryMappedFileAccess access = MemoryMappedFileAccess.ReadWrite)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentNullException(nameof(path));
            using var fs = new FileStream(path, mode, access == MemoryMappedFileAccess.Read ? FileAccess.Read : FileAccess.ReadWrite, FileShare.ReadWrite);
            long len = capacity > 0 ? capacity : fs.Length;
            bool ro = access == MemoryMappedFileAccess.Read;
            IntPtr h = NativeCreate(fs.Handle, len, ro ? 1 : 0, mapName);
            if ((nint)h == (nint)0) throw new IOException("CreateFileMappingW failed for file: " + path);
            return new MemoryMappedFile(h, len, ro);
        }

        public static MemoryMappedFile CreateFromFile(FileStream fileStream, string mapName, long capacity, MemoryMappedFileAccess access, HandleInheritability inheritability, bool leaveOpen)
        {
            if (fileStream == null) throw new ArgumentNullException(nameof(fileStream));
            long len = capacity > 0 ? capacity : fileStream.Length;
            bool ro = access == MemoryMappedFileAccess.Read;
            IntPtr h = NativeCreate(fileStream.Handle, len, ro ? 1 : 0, mapName);
            if (!leaveOpen) fileStream.Dispose();
            if ((nint)h == (nint)0) throw new IOException("CreateFileMappingW failed for FileStream.");
            return new MemoryMappedFile(h, len, ro);
        }

        public static MemoryMappedFile CreateOrOpen(string mapName, long capacity, MemoryMappedFileAccess access = MemoryMappedFileAccess.ReadWrite)
            => CreateNew(mapName, capacity, access);

        public static MemoryMappedFile OpenExisting(string mapName, MemoryMappedFileAccess desiredAccessRights = MemoryMappedFileAccess.ReadWrite)
        {
            if (string.IsNullOrEmpty(mapName)) throw new ArgumentException("Map name cannot be empty.", "mapName");
            bool ro = desiredAccessRights == MemoryMappedFileAccess.Read;
            IntPtr h = NativeOpen(mapName, ro ? 1 : 0);
            if ((nint)h == (nint)0) throw new IOException("OpenFileMappingW failed: " + mapName);
            return new MemoryMappedFile(h, 0, ro);
        }

        public MemoryMappedViewAccessor CreateViewAccessor(long offset = 0, long size = 0, MemoryMappedFileAccess access = MemoryMappedFileAccess.ReadWrite)
        {
            if (_disposed) throw new ObjectDisposedException("MemoryMappedFile");
            long viewSize = size > 0 ? size : (_capacity > 0 ? _capacity - offset : 0);
            bool ro = _readOnly || access == MemoryMappedFileAccess.Read;
            IntPtr view = NativeMapView(_mapHandle, offset, viewSize, ro ? 1 : 0);
            if ((nint)view == (nint)0) throw new IOException("MapViewOfFile failed.");
            return new MemoryMappedViewAccessor(view, viewSize > 0 ? viewSize : 4096, !ro);
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                if ((nint)_mapHandle != (nint)0)
                {
                    NativeClose(_mapHandle);
                    _mapHandle = default(IntPtr);
                }
            }
        }
    }
}
