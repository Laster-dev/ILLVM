using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace System.IO
{
    /// <summary>提供不使用文件指针的线程安全偏移读写文件句柄 API（对齐 .NET 11 System.IO.RandomAccess）。</summary>
    public static class RandomAccess
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_fs_read_at")]
        private static extern int NativeReadAt(IntPtr handle, byte[] buffer, int offset, int count, long fileOffset);

        [DllImport("illvm_runtime", EntryPoint = "illvm_fs_write_at")]
        private static extern int NativeWriteAt(IntPtr handle, byte[] buffer, int offset, int count, long fileOffset);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_fs_length")]
        private static extern long NativeLength(IntPtr handle);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_fs_set_length")]
        private static extern int NativeSetLength(IntPtr handle, long value);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_fs_flush")]
        private static extern void NativeFlush(IntPtr handle);

        private static void ValidateHandle(SafeFileHandle handle)
        {
            if (handle == null) throw new ArgumentNullException("handle");
            if (handle.IsClosed) throw new ObjectDisposedException("SafeFileHandle");
            if (handle.IsInvalid) throw new ArgumentException("The handle is invalid.", "handle");
        }

        private static void ValidateOffset(long fileOffset)
        {
            if (fileOffset < 0) throw new ArgumentOutOfRangeException("offset", "Non-negative number required.");
        }

        private static int ReadSpan(SafeFileHandle handle, Span<byte> buffer, long fileOffset)
        {
            byte[] tmp = new byte[buffer.Length];
            int n = NativeReadAt(handle.DangerousGetHandle(), tmp, 0, tmp.Length, fileOffset);
            if (n < 0) throw new IOException("Read failed.");
            for (int i = 0; i < n; i++) buffer[i] = tmp[i];
            return n;
        }

        private static void WriteSpan(SafeFileHandle handle, ReadOnlySpan<byte> buffer, long fileOffset)
        {
            byte[] tmp = new byte[buffer.Length];
            for (int i = 0; i < buffer.Length; i++) tmp[i] = buffer[i];
            int n = NativeWriteAt(handle.DangerousGetHandle(), tmp, 0, tmp.Length, fileOffset);
            if (n < 0 || n != tmp.Length) throw new IOException("Write failed.");
        }

        public static int Read(SafeFileHandle handle, Span<byte> buffer, long fileOffset)
        {
            ValidateHandle(handle);
            ValidateOffset(fileOffset);
            if (buffer.Length == 0) return 0;
            return ReadSpan(handle, buffer, fileOffset);
        }

        public static long Read(SafeFileHandle handle, IReadOnlyList<Memory<byte>> buffers, long fileOffset)
        {
            ValidateHandle(handle);
            ValidateOffset(fileOffset);
            if (buffers == null) throw new ArgumentNullException("buffers");
            long total = 0;
            for (int i = 0; i < buffers.Count; i++)
            {
                Memory<byte> memory = buffers[i];
                if (memory.Length == 0) continue;
                int n = ReadSpan(handle, memory.Span, fileOffset + total);
                total += n;
                if (n < memory.Length) break;
            }
            return total;
        }

        public static void Write(SafeFileHandle handle, ReadOnlySpan<byte> buffer, long fileOffset)
        {
            ValidateHandle(handle);
            ValidateOffset(fileOffset);
            if (buffer.Length == 0) return;
            WriteSpan(handle, buffer, fileOffset);
        }

        public static void Write(SafeFileHandle handle, IReadOnlyList<ReadOnlyMemory<byte>> buffers, long fileOffset)
        {
            ValidateHandle(handle);
            ValidateOffset(fileOffset);
            if (buffers == null) throw new ArgumentNullException("buffers");
            long position = fileOffset;
            for (int i = 0; i < buffers.Count; i++)
            {
                ReadOnlyMemory<byte> memory = buffers[i];
                if (memory.Length == 0) continue;
                WriteSpan(handle, memory.Span, position);
                position += memory.Length;
            }
        }

        public static ValueTask<int> ReadAsync(SafeFileHandle handle, Memory<byte> buffer, long fileOffset, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<int>(cancellationToken);
            int n = Read(handle, buffer.Span, fileOffset);
            return new ValueTask<int>(n);
        }

        public static ValueTask<long> ReadAsync(SafeFileHandle handle, IReadOnlyList<Memory<byte>> buffers, long fileOffset, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<long>(cancellationToken);
            long n = Read(handle, buffers, fileOffset);
            return new ValueTask<long>(n);
        }

        public static ValueTask WriteAsync(SafeFileHandle handle, ReadOnlyMemory<byte> buffer, long fileOffset, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled(cancellationToken);
            Write(handle, buffer.Span, fileOffset);
            return ValueTask.CompletedTask;
        }

        public static ValueTask WriteAsync(SafeFileHandle handle, IReadOnlyList<ReadOnlyMemory<byte>> buffers, long fileOffset, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled(cancellationToken);
            Write(handle, buffers, fileOffset);
            return ValueTask.CompletedTask;
        }

        public static long GetLength(SafeFileHandle handle)
        {
            ValidateHandle(handle);
            long length = NativeLength(handle.DangerousGetHandle());
            if (length < 0) throw new IOException("Could not get file length.");
            return length;
        }

        public static void SetLength(SafeFileHandle handle, long length)
        {
            ValidateHandle(handle);
            if (length < 0) throw new ArgumentOutOfRangeException("length", "Non-negative number required.");
            if (NativeSetLength(handle.DangerousGetHandle(), length) == 0)
                throw new IOException("Could not set file length.");
        }

        public static void FlushToDisk(SafeFileHandle handle)
        {
            ValidateHandle(handle);
            NativeFlush(handle.DangerousGetHandle());
        }
    }
}
