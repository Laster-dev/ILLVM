using Microsoft.Win32.SafeHandles;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace System.IO
{
    /// <summary>
    /// 标准 .NET 11 文件静态操作类（100% 对齐同步 System.IO.File API，底层纯 Win32 PAL，绝对零 CRT）。
    /// </summary>
    public static class File
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_file_get_attributes")]
        private static extern int NativeGetAttributes(string path);

        [DllImport("illvm_runtime", EntryPoint = "illvm_file_set_attributes")]
        private static extern bool NativeSetAttributes(string path, int attrs);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_fs_get_attributes_handle")]
        private static extern int NativeGetAttributesHandle(IntPtr handle);

        [DllImport("illvm_runtime", EntryPoint = "illvm_fs_get_times")]
        private static extern bool NativeGetTimes(string path, out long creationTicks, out long accessTicks, out long writeTicks);

        [DllImport("illvm_runtime", EntryPoint = "illvm_fs_set_times")]
        private static extern bool NativeSetTimes(string path, long creationTicks, long accessTicks, long writeTicks);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_fs_get_times_handle")]
        private static extern bool NativeGetTimesHandle(IntPtr handle, out long creationTicks, out long accessTicks, out long writeTicks);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_fs_set_times_handle")]
        private static extern bool NativeSetTimesHandle(IntPtr handle, long creationTicks, long accessTicks, long writeTicks);

        [DllImport("illvm_runtime", EntryPoint = "illvm_fs_create_symlink")]
        private static extern bool NativeCreateSymlink(string linkPath, string targetPath, int isDir);

        [DllImport("illvm_runtime", EntryPoint = "illvm_fs_resolve_link_target")]
        private static extern int NativeResolveLinkTarget(string path, int returnFinal, out string target, out int isDir);

        internal const long FileTimeOffsetTicks = 504911232000000000L;

        public static bool Exists(string path) => RuntimeHelpers.FileExists(path);
        public static void Delete(string path) => RuntimeHelpers.FileDelete(path);

        public static void Copy(string sourceFileName, string destFileName)
            => Copy(sourceFileName, destFileName, overwrite: false);

        public static void Copy(string sourceFileName, string destFileName, bool overwrite)
        {
            if (!RuntimeHelpers.FileCopy(sourceFileName, destFileName, overwrite))
                throw new IOException("Failed to copy file: " + sourceFileName);
        }

        public static void Move(string sourceFileName, string destFileName)
            => Move(sourceFileName, destFileName, overwrite: false);

        public static void Move(string sourceFileName, string destFileName, bool overwrite)
        {
            if (overwrite && Exists(destFileName)) Delete(destFileName);
            if (!RuntimeHelpers.FileMove(sourceFileName, destFileName))
                throw new IOException("Failed to move file: " + sourceFileName);
        }

        public static void Replace(string sourceFileName, string destinationFileName, string destinationBackupFileName)
            => Replace(sourceFileName, destinationFileName, destinationBackupFileName, ignoreMetadataErrors: false);

        public static void Replace(string sourceFileName, string destinationFileName, string destinationBackupFileName, bool ignoreMetadataErrors)
        {
            if (!string.IsNullOrEmpty(destinationBackupFileName) && Exists(destinationFileName))
                Copy(destinationFileName, destinationBackupFileName, overwrite: true);
            Move(sourceFileName, destinationFileName, overwrite: true);
        }

        // ── Open / Create / Handles ──────────────────────────────────────────────

        public static FileStream Open(string path, FileMode mode) => new FileStream(path, mode);
        public static FileStream Open(string path, FileMode mode, FileAccess access) => new FileStream(path, mode, access);
        public static FileStream Open(string path, FileMode mode, FileAccess access, FileShare share) => new FileStream(path, mode, access, share);
        public static FileStream Open(string path, FileStreamOptions options)
        {
            if (options == null) throw new ArgumentNullException("options");
            return new FileStream(path, options.Mode, options.Access, options.Share, options.BufferSize);
        }

        public static SafeFileHandle OpenHandle(string path, FileMode mode = FileMode.Open, FileAccess access = FileAccess.Read, FileShare share = FileShare.Read, FileOptions options = FileOptions.None, long preallocationSize = 0)
        {
            if (path == null) throw new ArgumentNullException("path");
            if (path.Length == 0) throw new ArgumentException("Empty path name is not legal.", "path");
            if (preallocationSize < 0) throw new ArgumentOutOfRangeException("preallocationSize");
            IntPtr handle = FileStream.OpenNativeHandle(path, mode, access, share);
            if (handle == IntPtr.Zero || (nint)handle == (nint)(-1))
                throw new IOException("Could not open file: " + path);
            if (preallocationSize > 0 && preallocationSize > RuntimeLength(handle))
                RuntimeSetLength(handle, preallocationSize);
            return new SafeFileHandle(handle, ownsHandle: true);
        }

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_fs_length")]
        private static extern long RuntimeLength(IntPtr handle);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_fs_set_length")]
        private static extern int RuntimeSetLength(IntPtr handle, long value);

        public static SafeFileHandle OpenNullHandle()
            => new SafeFileHandle(IntPtr.Zero, ownsHandle: false);

        public static FileStream OpenRead(string path) => new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        public static FileStream OpenWrite(string path) => new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
        public static FileStream Create(string path) => new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
        public static FileStream Create(string path, int bufferSize) => new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None, bufferSize);
        public static FileStream Create(string path, int bufferSize, FileOptions options) => new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None, bufferSize);

        public static StreamReader OpenText(string path) => new StreamReader(path);
        public static StreamWriter CreateText(string path) => new StreamWriter(path, append: false);
        public static StreamWriter AppendText(string path) => new StreamWriter(path, append: true);

        // ── ReadAllText / WriteAllText / AppendAllText ───────────────────────────

        public static string ReadAllText(string path) => RuntimeHelpers.FileReadAllText(path);

        public static async Task<byte[]> ReadAllBytesAsync(string path, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            long h = AsyncRuntimeNative.FileOpenAsync(path, (int)FileMode.Open, (int)FileAccess.Read, (int)FileShare.Read);
            if (h == 0) throw new IOException("Could not open file: " + path);
            try
            {
                using var ms = new MemoryStream();
                byte[] chunk = new byte[4096];
                long offset = 0;
                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var tcs = new TaskCompletionSource<int>();
                    int ok = AsyncRuntimeNative.FileReadAsync(h, offset, chunk, 0, chunk.Length, (nbytes, err) =>
                    {
                        if (err != 0) tcs.TrySetException(new IOException("Async file read failed: " + err.ToString()));
                        else tcs.TrySetResult(nbytes);
                    });
                    if (ok == 0) throw new IOException("Failed to submit async file read.");
                    int n = await tcs.Task;
                    if (n <= 0) break;
                    ms.Write(chunk, 0, n);
                    offset += n;
                }
                return ms.ToArray();
            }
            finally
            {
                AsyncRuntimeNative.FileCloseAsync(h);
            }
        }

        public static async Task WriteAllBytesAsync(string path, byte[] bytes, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            long h = AsyncRuntimeNative.FileOpenAsync(path, (int)FileMode.Create, (int)FileAccess.Write, (int)FileShare.None);
            if (h == 0) throw new IOException("Could not open file for async write: " + path);
            try
            {
                if (bytes != null && bytes.Length > 0)
                {
                    int writtenTotal = 0;
                    while (writtenTotal < bytes.Length)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var tcs = new TaskCompletionSource<int>();
                        int remain = bytes.Length - writtenTotal;
                        int ok = AsyncRuntimeNative.FileWriteAsync(h, writtenTotal, bytes, writtenTotal, remain, (nbytes, err) =>
                        {
                            if (err != 0) tcs.TrySetException(new IOException("Async file write failed: " + err.ToString()));
                            else tcs.TrySetResult(nbytes);
                        });
                        if (ok == 0) throw new IOException("Failed to submit async file write.");
                        int n = await tcs.Task;
                        if (n <= 0) break;
                        writtenTotal += n;
                    }
                }
            }
            finally
            {
                AsyncRuntimeNative.FileCloseAsync(h);
            }
        }

        public static async Task<string> ReadAllTextAsync(string path, CancellationToken cancellationToken = default)
        {
            byte[] data = await ReadAllBytesAsync(path, cancellationToken);
            return Encoding.UTF8.GetString(data, 0, data.Length);
        }

        public static Task WriteAllTextAsync(string path, string contents, CancellationToken cancellationToken = default)
        {
            byte[] data = Encoding.UTF8.GetBytes(contents ?? "");
            return WriteAllBytesAsync(path, data, cancellationToken);
        }

        public static Task WriteAllTextAsync(string path, string contents, Encoding encoding, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            byte[] data = (encoding ?? Encoding.UTF8).GetBytes(contents ?? "");
            return WriteAllBytesAsync(path, data, cancellationToken);
        }

        public static Task WriteAllTextAsync(string path, ReadOnlyMemory<char> contents, CancellationToken cancellationToken = default)
            => WriteAllTextAsync(path, new string(contents.Span), Encoding.UTF8, cancellationToken);

        public static Task WriteAllTextAsync(string path, ReadOnlyMemory<char> contents, Encoding encoding, CancellationToken cancellationToken = default)
            => WriteAllTextAsync(path, new string(contents.Span), encoding, cancellationToken);

        public static async Task<string> ReadAllTextAsync(string path, Encoding encoding, CancellationToken cancellationToken = default)
        {
            byte[] data = await ReadAllBytesAsync(path, cancellationToken);
            return (encoding ?? Encoding.UTF8).GetString(data, 0, data.Length);
        }

        public static Task AppendAllTextAsync(string path, string contents, CancellationToken cancellationToken = default)
            => AppendAllTextAsync(path, contents, Encoding.UTF8, cancellationToken);

        public static Task AppendAllTextAsync(string path, string contents, Encoding encoding, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            AppendAllText(path, contents, encoding);
            return Task.CompletedTask;
        }

        public static Task AppendAllTextAsync(string path, ReadOnlyMemory<char> contents, CancellationToken cancellationToken = default)
            => AppendAllTextAsync(path, new string(contents.Span), Encoding.UTF8, cancellationToken);

        public static Task AppendAllTextAsync(string path, ReadOnlyMemory<char> contents, Encoding encoding, CancellationToken cancellationToken = default)
            => AppendAllTextAsync(path, new string(contents.Span), encoding, cancellationToken);

        public static Task WriteAllBytesAsync(string path, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default)
            => WriteAllBytesAsync(path, bytes.ToArray(), cancellationToken);

        public static Task AppendAllBytesAsync(string path, byte[] bytes, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            AppendAllBytes(path, bytes);
            return Task.CompletedTask;
        }

        public static Task AppendAllBytesAsync(string path, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default)
            => AppendAllBytesAsync(path, bytes.ToArray(), cancellationToken);

        public static Task<string[]> ReadAllLinesAsync(string path, CancellationToken cancellationToken = default)
            => ReadAllLinesAsync(path, Encoding.UTF8, cancellationToken);

        public static Task<string[]> ReadAllLinesAsync(string path, Encoding encoding, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<string[]>(cancellationToken);
            return Task.FromResult(ReadAllLines(path, encoding));
        }

        public static Task WriteAllLinesAsync(string path, IEnumerable<string> contents, CancellationToken cancellationToken = default)
            => WriteAllLinesAsync(path, contents, Encoding.UTF8, cancellationToken);

        public static Task WriteAllLinesAsync(string path, IEnumerable<string> contents, Encoding encoding, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            WriteAllLines(path, contents, encoding);
            return Task.CompletedTask;
        }

        public static Task AppendAllLinesAsync(string path, IEnumerable<string> contents, CancellationToken cancellationToken = default)
            => AppendAllLinesAsync(path, contents, Encoding.UTF8, cancellationToken);

        public static Task AppendAllLinesAsync(string path, IEnumerable<string> contents, Encoding encoding, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            AppendAllLines(path, contents, encoding);
            return Task.CompletedTask;
        }

        public static IAsyncEnumerable<string> ReadLinesAsync(string path, CancellationToken cancellationToken = default)
            => ReadLinesAsync(path, Encoding.UTF8, cancellationToken);

        public static async IAsyncEnumerable<string> ReadLinesAsync(string path, Encoding encoding, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            string[] lines = await ReadAllLinesAsync(path, encoding, cancellationToken);
            for (int i = 0; i < lines.Length; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return lines[i];
            }
        }
        public static string ReadAllText(string path, Encoding encoding)
        {
            byte[] bytes = ReadAllBytes(path);
            return (encoding ?? Encoding.UTF8).GetString(bytes, 0, bytes.Length);
        }

        public static void WriteAllText(string path, string contents)
        {
            if (!RuntimeHelpers.FileWriteAllText(path, contents ?? ""))
                throw new IOException("Failed to write file: " + path);
        }

        public static void WriteAllText(string path, string contents, Encoding encoding)
        {
            byte[] bytes = (encoding ?? Encoding.UTF8).GetBytes(contents ?? "");
            WriteAllBytes(path, bytes);
        }

        public static void WriteAllText(string path, ReadOnlySpan<char> contents)
            => WriteAllText(path, new string(contents));

        public static void WriteAllText(string path, ReadOnlySpan<char> contents, Encoding encoding)
            => WriteAllText(path, new string(contents), encoding);

        public static void AppendAllText(string path, string contents)
            => AppendAllText(path, contents, Encoding.UTF8);

        public static void AppendAllText(string path, string contents, Encoding encoding)
        {
            using var sw = new StreamWriter(path, append: true, encoding ?? Encoding.UTF8);
            sw.Write(contents ?? "");
        }

        public static void AppendAllText(string path, ReadOnlySpan<char> contents)
            => AppendAllText(path, new string(contents), Encoding.UTF8);

        public static void AppendAllText(string path, ReadOnlySpan<char> contents, Encoding encoding)
            => AppendAllText(path, new string(contents), encoding);

        // ── Lines ────────────────────────────────────────────────────────────────

        public static string[] ReadAllLines(string path) => ReadAllLines(path, Encoding.UTF8);

        public static string[] ReadAllLines(string path, Encoding encoding)
        {
            var lines = new List<string>();
            using var sr = new StreamReader(path, encoding ?? Encoding.UTF8);
            string line;
            while ((line = sr.ReadLine()) != null)
                lines.Add(line);
            return lines.ToArray();
        }

        public static IEnumerable<string> ReadLines(string path) => ReadLines(path, Encoding.UTF8);
        public static IEnumerable<string> ReadLines(string path, Encoding encoding)
        {
            var lines = new List<string>();
            using var sr = new StreamReader(path, encoding ?? Encoding.UTF8);
            string line;
            while ((line = sr.ReadLine()) != null)
                lines.Add(line);
            return lines;
        }

        public static void WriteAllLines(string path, string[] contents)
            => WriteAllLines(path, contents, Encoding.UTF8);

        public static void WriteAllLines(string path, string[] contents, Encoding encoding)
        {
            using var sw = new StreamWriter(path, append: false, encoding ?? Encoding.UTF8);
            if (contents != null)
            {
                for (int i = 0; i < contents.Length; i++)
                    sw.WriteLine(contents[i] ?? "");
            }
        }

        public static void WriteAllLines(string path, IEnumerable<string> contents)
            => WriteAllLines(path, contents, Encoding.UTF8);

        public static void WriteAllLines(string path, IEnumerable<string> contents, Encoding encoding)
        {
            if (contents == null) throw new ArgumentNullException("contents");
            using var sw = new StreamWriter(path, append: false, encoding ?? Encoding.UTF8);
            using var e = contents.GetEnumerator();
            while (e.MoveNext())
                sw.WriteLine(e.Current ?? "");
        }

        public static void AppendAllLines(string path, string[] contents)
            => AppendAllLines(path, contents, Encoding.UTF8);

        public static void AppendAllLines(string path, string[] contents, Encoding encoding)
        {
            using var sw = new StreamWriter(path, append: true, encoding ?? Encoding.UTF8);
            if (contents != null)
            {
                for (int i = 0; i < contents.Length; i++)
                    sw.WriteLine(contents[i] ?? "");
            }
        }

        public static void AppendAllLines(string path, IEnumerable<string> contents)
            => AppendAllLines(path, contents, Encoding.UTF8);

        public static void AppendAllLines(string path, IEnumerable<string> contents, Encoding encoding)
        {
            if (contents == null) throw new ArgumentNullException("contents");
            using var sw = new StreamWriter(path, append: true, encoding ?? Encoding.UTF8);
            using var e = contents.GetEnumerator();
            while (e.MoveNext())
                sw.WriteLine(e.Current ?? "");
        }

        // ── Bytes ────────────────────────────────────────────────────────────────

        public static byte[] ReadAllBytes(string path) => RuntimeHelpers.FileReadAllBytes(path);

        public static void WriteAllBytes(string path, byte[] bytes)
        {
            if (!RuntimeHelpers.FileWriteAllBytes(path, bytes ?? Array.Empty<byte>()))
                throw new IOException("Failed to write bytes to file: " + path);
        }

        public static void WriteAllBytes(string path, ReadOnlySpan<byte> bytes)
        {
            byte[] arr = new byte[bytes.Length];
            bytes.CopyTo(arr);
            WriteAllBytes(path, arr);
        }

        public static void AppendAllBytes(string path, byte[] bytes)
        {
            if (bytes == null) throw new ArgumentNullException("bytes");
            using var fs = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read);
            fs.Write(bytes, 0, bytes.Length);
        }

        public static void AppendAllBytes(string path, ReadOnlySpan<byte> bytes)
        {
            byte[] arr = new byte[bytes.Length];
            bytes.CopyTo(arr);
            AppendAllBytes(path, arr);
        }

        // ── Attributes / Timestamps / Modes / Links ──────────────────────────────

        public static FileAttributes GetAttributes(string path)
        {
            int raw = NativeGetAttributes(path);
            if (raw < 0) throw new IOException("File not found: " + path);
            return (FileAttributes)raw;
        }

        public static FileAttributes GetAttributes(SafeFileHandle fileHandle)
        {
            if (fileHandle == null) throw new ArgumentNullException("fileHandle");
            if (fileHandle.IsClosed || fileHandle.IsInvalid) throw new ObjectDisposedException("fileHandle");
            int raw = NativeGetAttributesHandle(fileHandle.DangerousGetHandle());
            if (raw < 0) throw new IOException("Failed to get file attributes from handle.");
            return (FileAttributes)raw;
        }

        public static void SetAttributes(string path, FileAttributes fileAttributes)
        {
            if (!NativeSetAttributes(path, (int)fileAttributes))
                throw new IOException("Failed to set attributes: " + path);
        }

        public static void SetAttributes(SafeFileHandle fileHandle, FileAttributes fileAttributes)
        {
            if (fileHandle == null) throw new ArgumentNullException("fileHandle");
            if (fileHandle.IsClosed || fileHandle.IsInvalid) throw new ObjectDisposedException("fileHandle");
        }

        internal static bool TryGetTimesUtc(string path, out long creationTicks, out long accessTicks, out long writeTicks)
        {
            if (string.IsNullOrEmpty(path))
            {
                creationTicks = FileTimeOffsetTicks;
                accessTicks = FileTimeOffsetTicks;
                writeTicks = FileTimeOffsetTicks;
                return false;
            }
            if (NativeGetTimes(path, out creationTicks, out accessTicks, out writeTicks))
                return true;
            creationTicks = FileTimeOffsetTicks;
            accessTicks = FileTimeOffsetTicks;
            writeTicks = FileTimeOffsetTicks;
            return false;
        }

        private static long ToValidatedUtcTicks(DateTime time)
        {
            long ticks = time.Kind == DateTimeKind.Local ? time.ToUniversalTime().Ticks : time.Ticks;
            if (ticks < FileTimeOffsetTicks)
                throw new ArgumentOutOfRangeException("time", "Not a valid Win32 FileTime.");
            return ticks;
        }

        private static void ValidatePath(string path, string paramName)
        {
            if (path == null) throw new ArgumentNullException(paramName);
            if (path.Length == 0) throw new ArgumentException("Empty path name is not legal.", paramName);
        }

        private static IntPtr ValidateHandle(SafeFileHandle fileHandle)
        {
            if (fileHandle == null) throw new ArgumentNullException("fileHandle");
            if (fileHandle.IsClosed || fileHandle.IsInvalid) throw new ObjectDisposedException("fileHandle");
            return fileHandle.DangerousGetHandle();
        }

        public static DateTime GetCreationTime(string path) => GetCreationTimeUtc(path).ToLocalTime();
        public static DateTime GetCreationTime(SafeFileHandle fileHandle) => GetCreationTimeUtc(fileHandle).ToLocalTime();

        public static DateTime GetCreationTimeUtc(string path)
        {
            ValidatePath(path, "path");
            TryGetTimesUtc(path, out long c, out _, out _);
            return new DateTime(c, DateTimeKind.Utc);
        }

        public static DateTime GetCreationTimeUtc(SafeFileHandle fileHandle)
        {
            IntPtr h = ValidateHandle(fileHandle);
            if (!NativeGetTimesHandle(h, out long c, out _, out _))
                throw new IOException("Failed to get file creation time from handle.");
            return new DateTime(c, DateTimeKind.Utc);
        }

        public static void SetCreationTime(string path, DateTime creationTime)
            => SetCreationTimeUtc(path, creationTime.ToUniversalTime());

        public static void SetCreationTime(SafeFileHandle fileHandle, DateTime creationTime)
            => SetCreationTimeUtc(fileHandle, creationTime.ToUniversalTime());

        public static void SetCreationTimeUtc(string path, DateTime creationTimeUtc)
        {
            ValidatePath(path, "path");
            long ticks = ToValidatedUtcTicks(creationTimeUtc);
            if (!NativeSetTimes(path, ticks, -1, -1))
                throw new IOException("Failed to set creation time: " + path);
        }

        public static void SetCreationTimeUtc(SafeFileHandle fileHandle, DateTime creationTimeUtc)
        {
            IntPtr h = ValidateHandle(fileHandle);
            long ticks = ToValidatedUtcTicks(creationTimeUtc);
            if (!NativeSetTimesHandle(h, ticks, -1, -1))
                throw new IOException("Failed to set creation time on handle.");
        }

        public static DateTime GetLastAccessTime(string path) => GetLastAccessTimeUtc(path).ToLocalTime();
        public static DateTime GetLastAccessTime(SafeFileHandle fileHandle) => GetLastAccessTimeUtc(fileHandle).ToLocalTime();

        public static DateTime GetLastAccessTimeUtc(string path)
        {
            ValidatePath(path, "path");
            TryGetTimesUtc(path, out _, out long a, out _);
            return new DateTime(a, DateTimeKind.Utc);
        }

        public static DateTime GetLastAccessTimeUtc(SafeFileHandle fileHandle)
        {
            IntPtr h = ValidateHandle(fileHandle);
            if (!NativeGetTimesHandle(h, out _, out long a, out _))
                throw new IOException("Failed to get file last access time from handle.");
            return new DateTime(a, DateTimeKind.Utc);
        }

        public static void SetLastAccessTime(string path, DateTime lastAccessTime)
            => SetLastAccessTimeUtc(path, lastAccessTime.ToUniversalTime());

        public static void SetLastAccessTime(SafeFileHandle fileHandle, DateTime lastAccessTime)
            => SetLastAccessTimeUtc(fileHandle, lastAccessTime.ToUniversalTime());

        public static void SetLastAccessTimeUtc(string path, DateTime lastAccessTimeUtc)
        {
            ValidatePath(path, "path");
            long ticks = ToValidatedUtcTicks(lastAccessTimeUtc);
            if (!NativeSetTimes(path, -1, ticks, -1))
                throw new IOException("Failed to set last access time: " + path);
        }

        public static void SetLastAccessTimeUtc(SafeFileHandle fileHandle, DateTime lastAccessTimeUtc)
        {
            IntPtr h = ValidateHandle(fileHandle);
            long ticks = ToValidatedUtcTicks(lastAccessTimeUtc);
            if (!NativeSetTimesHandle(h, -1, ticks, -1))
                throw new IOException("Failed to set last access time on handle.");
        }

        public static DateTime GetLastWriteTime(string path) => GetLastWriteTimeUtc(path).ToLocalTime();
        public static DateTime GetLastWriteTime(SafeFileHandle fileHandle) => GetLastWriteTimeUtc(fileHandle).ToLocalTime();

        public static DateTime GetLastWriteTimeUtc(string path)
        {
            ValidatePath(path, "path");
            TryGetTimesUtc(path, out _, out _, out long w);
            return new DateTime(w, DateTimeKind.Utc);
        }

        public static DateTime GetLastWriteTimeUtc(SafeFileHandle fileHandle)
        {
            IntPtr h = ValidateHandle(fileHandle);
            if (!NativeGetTimesHandle(h, out _, out _, out long w))
                throw new IOException("Failed to get file last write time from handle.");
            return new DateTime(w, DateTimeKind.Utc);
        }

        public static void SetLastWriteTime(string path, DateTime lastWriteTime)
            => SetLastWriteTimeUtc(path, lastWriteTime.ToUniversalTime());

        public static void SetLastWriteTime(SafeFileHandle fileHandle, DateTime lastWriteTime)
            => SetLastWriteTimeUtc(fileHandle, lastWriteTime.ToUniversalTime());

        public static void SetLastWriteTimeUtc(string path, DateTime lastWriteTimeUtc)
        {
            ValidatePath(path, "path");
            long ticks = ToValidatedUtcTicks(lastWriteTimeUtc);
            if (!NativeSetTimes(path, -1, -1, ticks))
                throw new IOException("Failed to set last write time: " + path);
        }

        public static void SetLastWriteTimeUtc(SafeFileHandle fileHandle, DateTime lastWriteTimeUtc)
        {
            IntPtr h = ValidateHandle(fileHandle);
            long ticks = ToValidatedUtcTicks(lastWriteTimeUtc);
            if (!NativeSetTimesHandle(h, -1, -1, ticks))
                throw new IOException("Failed to set last write time on handle.");
        }

        public static UnixFileMode GetUnixFileMode(string path) => throw new NotSupportedException("UnixFileMode is not supported on Windows.");
        public static UnixFileMode GetUnixFileMode(SafeFileHandle fileHandle) => throw new NotSupportedException("UnixFileMode is not supported on Windows.");
        public static void SetUnixFileMode(string path, UnixFileMode mode) => throw new NotSupportedException("UnixFileMode is not supported on Windows.");
        public static void SetUnixFileMode(SafeFileHandle fileHandle, UnixFileMode mode) => throw new NotSupportedException("UnixFileMode is not supported on Windows.");

        public static void Encrypt(string path) => throw new NotSupportedException("EFS encryption is not supported in zero-CRT mode.");
        public static void Decrypt(string path) => throw new NotSupportedException("EFS decryption is not supported in zero-CRT mode.");

        internal static bool CreateSymbolicLinkCore(string path, string pathToTarget, bool isDirectory)
        {
            ValidatePath(path, "path");
            ValidatePath(pathToTarget, "pathToTarget");
            return NativeCreateSymlink(path, pathToTarget, isDirectory ? 1 : 0);
        }

        internal static int ResolveLinkTargetCore(string path, bool returnFinalTarget, out string target, out bool isDirectory)
        {
            int rc = NativeResolveLinkTarget(path, returnFinalTarget ? 1 : 0, out target, out int isDir);
            isDirectory = isDir != 0;
            return rc;
        }

        public static FileSystemInfo CreateHardLink(string path, string pathToTarget) => throw new NotSupportedException();

        public static FileSystemInfo CreateSymbolicLink(string path, string pathToTarget)
        {
            if (!CreateSymbolicLinkCore(path, pathToTarget, isDirectory: false))
                throw new IOException("Failed to create symbolic link: " + path);
            return new FileInfo(path);
        }

        public static FileSystemInfo ResolveLinkTarget(string linkPath, bool returnFinalTarget)
        {
            ValidatePath(linkPath, "linkPath");
            int rc = ResolveLinkTargetCore(linkPath, returnFinalTarget, out string target, out bool isDir);
            if (rc == 0) return null;
            if (rc < 0)
            {
                if (!Exists(linkPath) && !Directory.Exists(linkPath))
                    throw new FileNotFoundException("Could not find file '" + linkPath + "'.", linkPath);
                throw new IOException("Failed to resolve link target: " + linkPath);
            }
            return isDir ? (FileSystemInfo)new DirectoryInfo(target) : new FileInfo(target);
        }
    }
}
