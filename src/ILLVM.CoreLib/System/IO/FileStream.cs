using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace System.IO
{
    /// <summary>
    /// 为文件提供 Stream，支持同步读写与随机寻址（基于纯 Win32 CreateFileA/ReadFile/WriteFile/SetFilePointerEx，
    /// 零 CRT，离开作用域时由 ARC 自动调用 Dispose() 关闭操作系统句柄）。
    /// </summary>
    public class FileStream : Stream
    {
        private IntPtr _handle;
        private long _asyncHandle;
        private long _asyncPosition;
        private readonly bool _isAsync;
        private readonly string _path;
        private readonly bool _canRead;
        private readonly bool _canWrite;
        private bool _disposed;

        [DllImport("illvm_runtime", EntryPoint = "illvm_fs_open")]
        private static extern IntPtr NativeOpen(string path, int mode, int access, int share);

        [DllImport("illvm_runtime", EntryPoint = "illvm_fs_read")]
        private static extern int NativeRead(IntPtr handle, byte[] buffer, int offset, int count);

        [DllImport("illvm_runtime", EntryPoint = "illvm_fs_write")]
        private static extern int NativeWrite(IntPtr handle, byte[] buffer, int offset, int count);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_fs_seek")]
        private static extern long NativeSeek(IntPtr handle, long offset, int origin);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_fs_length")]
        private static extern long NativeLength(IntPtr handle);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_fs_set_length")]
        private static extern bool NativeSetLength(IntPtr handle, long value);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_fs_flush")]
        private static extern void NativeFlush(IntPtr handle);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_fs_close")]
        private static extern void NativeClose(IntPtr handle);

        internal static IntPtr OpenNativeHandle(string path, FileMode mode, FileAccess access, FileShare share)
            => NativeOpen(path, (int)mode, (int)access, (int)share);

        public FileStream(string path, FileMode mode)
            : this(path, mode, mode == FileMode.Append ? FileAccess.Write : FileAccess.ReadWrite, FileShare.Read) { }

        public FileStream(string path, FileMode mode, FileAccess access)
            : this(path, mode, access, FileShare.Read) { }

        public FileStream(string path, FileMode mode, FileAccess access, FileShare share)
            : this(path, mode, access, share, 4096) { }

        public FileStream(string path, FileMode mode, FileAccess access, FileShare share, int bufferSize)
            : this(path, mode, access, share, bufferSize, FileOptions.None) { }

        public FileStream(string path, FileMode mode, FileAccess access, FileShare share, int bufferSize, bool useAsync)
            : this(path, mode, access, share, bufferSize, useAsync ? FileOptions.Asynchronous : FileOptions.None) { }

        public FileStream(string path, FileMode mode, FileAccess access, FileShare share, int bufferSize, FileOptions options)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentNullException("path");
            _path = path;
            _canRead = (access & FileAccess.Read) != 0;
            _canWrite = (access & FileAccess.Write) != 0;
            _isAsync = (options & FileOptions.Asynchronous) != 0;
            if (_isAsync)
            {
                _asyncHandle = AsyncRuntimeNative.FileOpenAsync(path, (int)mode, (int)access, (int)share);
                if (_asyncHandle == 0)
                    throw new IOException("Could not open file for async I/O: " + path);
                if (mode == FileMode.Append)
                    _asyncPosition = NativeLength((IntPtr)_asyncHandle);
            }
            else
            {
                _handle = NativeOpen(path, (int)mode, (int)access, (int)share);
                if ((nint)_handle == (nint)0)
                    throw new IOException("Could not open file: " + path);
            }
        }

        public FileStream(string path, FileStreamOptions options)
            : this(path, options != null ? options.Mode : FileMode.Open, options != null ? options.Access : FileAccess.Read, options != null ? options.Share : FileShare.Read, options != null ? options.BufferSize : 4096, options != null ? options.Options : FileOptions.None) { }

        public FileStream(SafeFileHandle handle, FileAccess access) : this(handle, access, 4096, false) { }
        public FileStream(SafeFileHandle handle, FileAccess access, int bufferSize) : this(handle, access, bufferSize, false) { }
        public FileStream(SafeFileHandle handle, FileAccess access, int bufferSize, bool isAsync)
        {
            if (handle == null) throw new ArgumentNullException("handle");
            _path = string.Empty;
            _handle = handle.DangerousGetHandle();
            _canRead = (access & FileAccess.Read) != 0;
            _canWrite = (access & FileAccess.Write) != 0;
        }

        public FileStream(IntPtr handle, FileAccess access) : this(handle, access, true, 4096, false) { }
        public FileStream(IntPtr handle, FileAccess access, bool ownsHandle) : this(handle, access, ownsHandle, 4096, false) { }
        public FileStream(IntPtr handle, FileAccess access, bool ownsHandle, int bufferSize) : this(handle, access, ownsHandle, bufferSize, false) { }
        public FileStream(IntPtr handle, FileAccess access, bool ownsHandle, int bufferSize, bool isAsync)
        {
            _path = string.Empty;
            _handle = handle;
            _canRead = (access & FileAccess.Read) != 0;
            _canWrite = (access & FileAccess.Write) != 0;
        }

        public string Name => _path;
        public virtual IntPtr Handle => _isAsync ? (IntPtr)_asyncHandle : _handle;
        public virtual SafeFileHandle SafeFileHandle => new SafeFileHandle(Handle, ownsHandle: false);
        public virtual bool IsAsync => _isAsync;
        public override bool CanRead => !_disposed && _canRead;
        public override bool CanSeek => !_disposed;
        public override bool CanWrite => !_disposed && _canWrite;
        public override long Length => _disposed ? throw new InvalidOperationException("Stream is closed.") : NativeLength(Handle);

        public override long Position
        {
            get => _disposed ? throw new InvalidOperationException("Stream is closed.") : (_isAsync ? _asyncPosition : NativeSeek(_handle, 0, (int)SeekOrigin.Current));
            set => Seek(value, SeekOrigin.Begin);
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_disposed) throw new InvalidOperationException("Stream is closed.");
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (offset < 0 || count < 0 || offset + count > buffer.Length) throw new ArgumentOutOfRangeException("count");
            if (_isAsync) return ReadAsync(buffer, offset, count, CancellationToken.None).GetAwaiter().GetResult();
            return NativeRead(_handle, buffer, offset, count);
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (_disposed) throw new InvalidOperationException("Stream is closed.");
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (offset < 0 || count < 0 || offset + count > buffer.Length) throw new ArgumentOutOfRangeException("count");
            if (_isAsync) { WriteAsync(buffer, offset, count, CancellationToken.None).GetAwaiter().GetResult(); return; }
            int written = NativeWrite(_handle, buffer, offset, count);
            if (written < 0) throw new IOException("Failed to write to file: " + _path);
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            if (_disposed) throw new InvalidOperationException("Stream is closed.");
            if (_isAsync)
            {
                long next = origin == SeekOrigin.Begin ? offset
                    : origin == SeekOrigin.Current ? _asyncPosition + offset
                    : NativeLength((IntPtr)_asyncHandle) + offset;
                if (next < 0) throw new IOException("Seek failed.");
                _asyncPosition = next;
                return _asyncPosition;
            }
            long pos = NativeSeek(_handle, offset, (int)origin);
            if (pos < 0) throw new IOException("Seek failed.");
            return pos;
        }

        public override void SetLength(long value)
        {
            if (_disposed) throw new InvalidOperationException("Stream is closed.");
            if (!NativeSetLength(Handle, value)) throw new IOException("SetLength failed.");
            if (_isAsync && _asyncPosition > value) _asyncPosition = value;
        }

        public override int Read(Span<byte> buffer) => base.Read(buffer);
        public override void Write(ReadOnlySpan<byte> buffer) => base.Write(buffer);
        public override int ReadByte() => base.ReadByte();
        public override void WriteByte(byte value) => base.WriteByte(value);
        public override void CopyTo(Stream destination, int bufferSize) => base.CopyTo(destination, bufferSize);

        public override void Flush()
        {
            if (!_disposed && _canWrite) NativeFlush(Handle);
        }

        public virtual void Flush(bool flushToDisk) => Flush();
        public virtual void Lock(long position, long length) { }
        public virtual void Unlock(long position, long length) { }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (_disposed) throw new InvalidOperationException("Stream is closed.");
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (offset < 0 || count < 0 || offset + count > buffer.Length) throw new ArgumentOutOfRangeException("count");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<int>(cancellationToken);
            if (count == 0) return Task.FromResult(0);
            if (!_isAsync) return base.ReadAsync(buffer, offset, count, cancellationToken);

            var tcs = new TaskCompletionSource<int>();
            long pos = _asyncPosition;
            int ok = AsyncRuntimeNative.FileReadAsync(_asyncHandle, pos, buffer, offset, count, (nbytes, err) =>
            {
                if (err != 0) tcs.TrySetException(new IOException("Async file read failed: " + err.ToString()));
                else
                {
                    if (nbytes > 0) _asyncPosition = pos + nbytes;
                    tcs.TrySetResult(nbytes);
                }
            });
            if (ok == 0) tcs.TrySetException(new IOException("Failed to submit async file read."));
            return cancellationToken.CanBeCanceled ? tcs.Task.WaitAsync(cancellationToken) : tcs.Task;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<int>(cancellationToken);
            if (!_isAsync) return base.ReadAsync(buffer, cancellationToken);
            if (MemoryMarshal.TryGetArray((ReadOnlyMemory<byte>)buffer, out ArraySegment<byte> seg))
                return new ValueTask<int>(ReadAsync(seg.Array, seg.Offset, seg.Count, cancellationToken));
            return ReadMemoryCopyAsync(buffer, cancellationToken);
        }

        private async ValueTask<int> ReadMemoryCopyAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            byte[] tmp = System.Buffers.ArrayPool<byte>.Shared.Rent(buffer.Length);
            try
            {
                int n = await ReadAsync(tmp, 0, buffer.Length, cancellationToken).ConfigureAwait(false);
                if (n > 0) tmp.AsSpan(0, n).CopyTo(buffer.Span);
                return n;
            }
            finally { System.Buffers.ArrayPool<byte>.Shared.Return(tmp); }
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (_disposed) throw new InvalidOperationException("Stream is closed.");
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (offset < 0 || count < 0 || offset + count > buffer.Length) throw new ArgumentOutOfRangeException("count");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            if (count == 0) return Task.CompletedTask;
            if (!_isAsync) return base.WriteAsync(buffer, offset, count, cancellationToken);

            var tcs = new TaskCompletionSource();
            long pos = _asyncPosition;
            int ok = AsyncRuntimeNative.FileWriteAsync(_asyncHandle, pos, buffer, offset, count, (nbytes, err) =>
            {
                if (err != 0) tcs.TrySetException(new IOException("Async file write failed: " + err.ToString()));
                else
                {
                    if (nbytes > 0) _asyncPosition = pos + nbytes;
                    tcs.TrySetResult();
                }
            });
            if (ok == 0) tcs.TrySetException(new IOException("Failed to submit async file write."));
            return cancellationToken.CanBeCanceled ? tcs.Task.WaitAsync(cancellationToken) : tcs.Task;
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled(cancellationToken);
            if (!_isAsync) return base.WriteAsync(buffer, cancellationToken);
            if (MemoryMarshal.TryGetArray(buffer, out ArraySegment<byte> seg))
                return new ValueTask(WriteAsync(seg.Array, seg.Offset, seg.Count, cancellationToken));
            return WriteMemoryCopyAsync(buffer, cancellationToken);
        }

        private async ValueTask WriteMemoryCopyAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            byte[] tmp = System.Buffers.ArrayPool<byte>.Shared.Rent(buffer.Length);
            try
            {
                buffer.Span.CopyTo(tmp);
                await WriteAsync(tmp, 0, buffer.Length, cancellationToken).ConfigureAwait(false);
            }
            finally { System.Buffers.ArrayPool<byte>.Shared.Return(tmp); }
        }

        public override Task FlushAsync(CancellationToken cancellationToken)
            => base.FlushAsync(cancellationToken);

        public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken)
            => base.CopyToAsync(destination, bufferSize, cancellationToken);

        public override ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }

        public override void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                if (_asyncHandle != 0)
                {
                    AsyncRuntimeNative.FileCloseAsync(_asyncHandle);
                    _asyncHandle = 0;
                }
                if ((nint)_handle != (nint)0)
                {
                    NativeClose(_handle);
                    _handle = default;
                }
            }
        }
    }
}
