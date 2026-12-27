#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Microsoft.Win32.SafeHandles
{
    public partial class SafeFileHandle
    {
        public System.IO.FileHandleType Type { get; internal set; }

        public bool IsAsync { get; internal set; }

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_fs_create_anonymous_pipe")]
        private static extern int NativeCreateAnonymousPipe(
            out IntPtr readHandle,
            out IntPtr writeHandle,
            int asyncRead,
            int asyncWrite);

        public static void CreateAnonymousPipe(
            out SafeFileHandle readHandle,
            out SafeFileHandle writeHandle,
            bool asyncRead = false,
            bool asyncWrite = false)
        {
            if (NativeCreateAnonymousPipe(out IntPtr hRead, out IntPtr hWrite, asyncRead ? 1 : 0, asyncWrite ? 1 : 0) == 0)
            {
                throw new System.IO.IOException("Failed to create anonymous pipe.");
            }

            readHandle = new SafeFileHandle(hRead, ownsHandle: true)
            {
                Type = System.IO.FileHandleType.Pipe,
                IsAsync = asyncRead
            };
            writeHandle = new SafeFileHandle(hWrite, ownsHandle: true)
            {
                Type = System.IO.FileHandleType.Pipe,
                IsAsync = asyncWrite
            };
        }
    }
}

namespace System.IO
{
    public enum FileHandleType
    {
        Unknown = 0,
        RegularFile = 1,
        Pipe = 2,
        Socket = 3,
        CharacterDevice = 4,
        Directory = 5,
        SymbolicLink = 6,
        BlockDevice = 7
    }

    public enum HandleInheritability
    {
        None = 0,
        Inheritable = 1
    }

    public class DirectoryNotFoundException : IOException
    {
        private readonly string? _directoryPath;

        public DirectoryNotFoundException()
            : base("Could not find a part of the path.")
        {
        }

        public DirectoryNotFoundException(string? message)
            : base(message)
        {
        }

        public DirectoryNotFoundException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }

        public DirectoryNotFoundException(string? message, string? directoryPath)
            : base(message)
        {
            _directoryPath = directoryPath;
        }

        public DirectoryNotFoundException(string? message, string? directoryPath, Exception? innerException)
            : base(message, innerException)
        {
            _directoryPath = directoryPath;
        }

        public string? DirectoryPath => _directoryPath;

        public override string ToString()
        {
            string s = base.ToString();
            if (!string.IsNullOrEmpty(_directoryPath))
            {
                s += Environment.NewLine + "DirectoryPath: " + _directoryPath;
            }
            return s;
        }

        [Obsolete("This API supports obsolete formatter-based serialization.", DiagnosticId = "SYSLIB0051")]
        public override void GetObjectData(SerializationInfo info, StreamingContext context)
        {
            if (info is null)
            {
                throw new ArgumentNullException(nameof(info));
            }
            info.AddValue(nameof(DirectoryPath), _directoryPath, typeof(string));
        }
    }

    public class EndOfStreamException : IOException
    {
        public EndOfStreamException()
            : base("Unable to read beyond the end of the stream.")
        {
        }

        public EndOfStreamException(string? message)
            : base(message)
        {
        }

        public EndOfStreamException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }

    public class PathTooLongException : IOException
    {
        public PathTooLongException()
            : base("The specified path, file name, or both are too long.")
        {
        }

        public PathTooLongException(string? message)
            : base(message)
        {
        }

        public PathTooLongException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }

    public partial class FileLoadException : IOException
    {
        private readonly string? _fileName;
        private readonly string? _fusionLog = null;

        public FileLoadException()
            : base("Could not load file or assembly.")
        {
        }

        public FileLoadException(string? message)
            : base(message)
        {
        }

        public FileLoadException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }

        public FileLoadException(string? message, string? fileName)
            : base(message)
        {
            _fileName = fileName;
        }

        public FileLoadException(string? message, string? fileName, Exception? innerException)
            : base(message, innerException)
        {
            _fileName = fileName;
        }

        public string? FileName => _fileName;

        public string? FusionLog => _fusionLog;

        public override string Message
        {
            get
            {
                string baseMessage = base.Message;
                if (string.IsNullOrEmpty(_fileName))
                {
                    return baseMessage;
                }
                return $"{baseMessage} File name: '{_fileName}'";
            }
        }

        public override string ToString()
        {
            string s = base.ToString();
            if (!string.IsNullOrEmpty(_fusionLog))
            {
                s += Environment.NewLine + "FusionLog: " + _fusionLog;
            }
            return s;
        }
    }

    public partial class FileNotFoundException
    {
        private readonly string? _fusionLog = null;

        public FileNotFoundException(string? message, string? fileName, Exception? innerException)
            : this(message)
        {
            _ = fileName;
            _ = innerException;
        }

        public string? FusionLog => _fusionLog;

        public override string Message => base.Message;

        public override string ToString()
        {
            string s = base.ToString();
            if (!string.IsNullOrEmpty(_fusionLog))
            {
                s += Environment.NewLine + "FusionLog: " + _fusionLog;
            }
            return s;
        }
    }

    public partial class IOException
    {
        public IOException(string? message, int hresult)
            : this(message)
        {
            HResult = hresult;
        }
    }

    public partial class FileSystemInfo
    {
        private bool _dataInitialized;
        private long _creationTimeUtcTicks;
        private long _lastAccessTimeUtcTicks;

        private void EnsureDataInitialized()
        {
            if (!_dataInitialized)
            {
                File.TryGetTimesUtc(FullPath, out _creationTimeUtcTicks, out _lastAccessTimeUtcTicks, out _);
                _dataInitialized = true;
            }
        }

        public FileSystemInfo? ResolveLinkTarget(bool returnFinalTarget)
        {
            return File.ResolveLinkTarget(FullPath, returnFinalTarget);
        }

        public DateTime CreationTime
        {
            get => CreationTimeUtc.ToLocalTime();
            set => CreationTimeUtc = value.ToUniversalTime();
        }

        public DateTime CreationTimeUtc
        {
            get
            {
                EnsureDataInitialized();
                return new DateTime(_creationTimeUtcTicks, DateTimeKind.Utc);
            }
            set
            {
                File.SetCreationTimeUtc(FullPath, value);
                _dataInitialized = false;
            }
        }

        public DateTime LastAccessTime
        {
            get => LastAccessTimeUtc.ToLocalTime();
            set => LastAccessTimeUtc = value.ToUniversalTime();
        }

        public DateTime LastAccessTimeUtc
        {
            get
            {
                EnsureDataInitialized();
                return new DateTime(_lastAccessTimeUtcTicks, DateTimeKind.Utc);
            }
            set
            {
                File.SetLastAccessTimeUtc(FullPath, value);
                _dataInitialized = false;
            }
        }

        [System.Runtime.InteropServices.DllImport("illvm_runtime", EntryPoint = "illvm_pal_fs_get_unix_mode")]
        private static extern unsafe int NativeGetUnixMode(char* path);

        [System.Runtime.InteropServices.DllImport("illvm_runtime", EntryPoint = "illvm_pal_fs_set_unix_mode")]
        private static extern unsafe int NativeSetUnixMode(char* path, int mode);

        public UnixFileMode UnixFileMode
        {
            get
            {
                if (OperatingSystem.IsWindows())
                {
                    throw new PlatformNotSupportedException();
                }

                int mode;
                unsafe
                {
                    fixed (char* p = FullPath)
                    {
                        mode = NativeGetUnixMode(p);
                    }
                }

                if (mode < 0)
                {
                    throw new IOException("Unable to read the Unix file mode of '" + FullPath + "'.");
                }

                return (UnixFileMode)mode;
            }
            set
            {
                if (OperatingSystem.IsWindows())
                {
                    throw new PlatformNotSupportedException();
                }

                if ((int)value < 0 || ((int)value & ~0xFFF) != 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(value));
                }

                int result;
                unsafe
                {
                    fixed (char* p = FullPath)
                    {
                        result = NativeSetUnixMode(p, (int)value);
                    }
                }

                if (result < 0)
                {
                    throw new IOException("Unable to set the Unix file mode of '" + FullPath + "'.");
                }
            }
        }

        public string? LinkTarget
        {
            get
            {
                if (string.IsNullOrEmpty(FullPath))
                    return null;
                int rc = File.ResolveLinkTargetCore(FullPath, returnFinalTarget: false, out string? target, out _);
                return rc == 1 ? target : null;
            }
        }

        public void CreateAsSymbolicLink(string pathToTarget)
        {
            bool isDir = this is DirectoryInfo;
            if (!File.CreateSymbolicLinkCore(FullPath, pathToTarget, isDir))
            {
                throw new IOException("Failed to create symbolic link: " + FullPath);
            }
            _dataInitialized = false;
        }

        public virtual void Refresh()
        {
            _dataInitialized = false;
            EnsureDataInitialized();
        }
    }

    public partial class StringReader
    {
        public override Task<int> ReadAsync(char[] buffer, int index, int count)
        {
            return Task.FromResult(Read(buffer, index, count));
        }

        public override Task<int> ReadBlockAsync(char[] buffer, int index, int count)
        {
            return Task.FromResult(ReadBlock(buffer, index, count));
        }

        public override Task<string?> ReadLineAsync()
        {
            return Task.FromResult<string?>(ReadLine());
        }

        public override Task<string> ReadToEndAsync()
        {
            return Task.FromResult(ReadToEnd());
        }

        public override Task<string> ReadToEndAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled<string>(cancellationToken);
            }
            return Task.FromResult(ReadToEnd());
        }

        public override ValueTask<int> ReadAsync(Memory<char> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return new ValueTask<int>(Task.FromCanceled<int>(cancellationToken));
            }
            return new ValueTask<int>(Read(buffer.Span));
        }

        public override ValueTask<int> ReadBlockAsync(Memory<char> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return new ValueTask<int>(Task.FromCanceled<int>(cancellationToken));
            }
            return new ValueTask<int>(ReadBlock(buffer.Span));
        }

        public override ValueTask<string?> ReadLineAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return new ValueTask<string?>(Task.FromCanceled<string?>(cancellationToken));
            }
            return new ValueTask<string?>(ReadLine());
        }
    }

    public partial class StringWriter
    {
        public override Task FlushAsync()
        {
            Flush();
            return Task.CompletedTask;
        }

        public override Task WriteAsync(ReadOnlyMemory<char> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled(cancellationToken);
            }
            Write(buffer.Span);
            return Task.CompletedTask;
        }

        public override Task WriteAsync(StringBuilder? value, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled(cancellationToken);
            }
            if (value is not null)
            {
                Write(value.ToString());
            }
            return Task.CompletedTask;
        }

        public override Task WriteAsync(char value)
        {
            Write(value);
            return Task.CompletedTask;
        }

        public override Task WriteAsync(char[] buffer, int index, int count)
        {
            Write(buffer, index, count);
            return Task.CompletedTask;
        }

        public override Task WriteAsync(string? value)
        {
            Write(value);
            return Task.CompletedTask;
        }

        public override Task WriteLineAsync(ReadOnlyMemory<char> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled(cancellationToken);
            }
            WriteLine(buffer.Span);
            return Task.CompletedTask;
        }

        public override Task WriteLineAsync(StringBuilder? value, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled(cancellationToken);
            }
            if (value is not null)
            {
                WriteLine(value.ToString());
            }
            else
            {
                WriteLine();
            }
            return Task.CompletedTask;
        }

        public override Task WriteLineAsync(char value)
        {
            WriteLine(value);
            return Task.CompletedTask;
        }

        public override Task WriteLineAsync(char[] buffer, int index, int count)
        {
            WriteLine(buffer, index, count);
            return Task.CompletedTask;
        }

        public override Task WriteLineAsync(string? value)
        {
            WriteLine(value);
            return Task.CompletedTask;
        }
    }

    public partial class TextReader
    {
        public static readonly TextReader Null = new NullTextReader();

        public virtual int Read(Span<char> buffer)
        {
            char[] array = new char[buffer.Length];
            int num = Read(array, 0, array.Length);
            array.AsSpan(0, num).CopyTo(buffer);
            return num;
        }

        public virtual int ReadBlock(Span<char> buffer)
        {
            char[] array = new char[buffer.Length];
            int num = ReadBlock(array, 0, array.Length);
            array.AsSpan(0, num).CopyTo(buffer);
            return num;
        }

        public virtual int ReadBlock(char[] buffer, int index, int count)
        {
            int num = 0;
            int n;
            while (num < count && (n = Read(buffer, index + num, count - num)) > 0)
            {
                num += n;
            }
            return num;
        }

        public static TextReader Synchronized(TextReader reader)
        {
            if (reader is null)
            {
                throw new ArgumentNullException(nameof(reader));
            }
            return new SyncTextReader(reader);
        }

        public virtual Task<int> ReadAsync(char[] buffer, int index, int count)
        {
            return Task.FromResult(Read(buffer, index, count));
        }

        public virtual Task<int> ReadBlockAsync(char[] buffer, int index, int count)
        {
            return Task.FromResult(ReadBlock(buffer, index, count));
        }

        public virtual Task<string?> ReadLineAsync()
        {
            return Task.FromResult<string?>(ReadLine());
        }

        public virtual Task<string> ReadToEndAsync()
        {
            return Task.FromResult(ReadToEnd());
        }

        public virtual Task<string> ReadToEndAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled<string>(cancellationToken);
            }
            return Task.FromResult(ReadToEnd());
        }

        public virtual ValueTask<int> ReadAsync(Memory<char> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return new ValueTask<int>(Task.FromCanceled<int>(cancellationToken));
            }
            return new ValueTask<int>(Read(buffer.Span));
        }

        public virtual ValueTask<int> ReadBlockAsync(Memory<char> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return new ValueTask<int>(Task.FromCanceled<int>(cancellationToken));
            }
            return new ValueTask<int>(ReadBlock(buffer.Span));
        }

        public virtual ValueTask<string?> ReadLineAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return new ValueTask<string?>(Task.FromCanceled<string?>(cancellationToken));
            }
            return new ValueTask<string?>(ReadLine());
        }

        private sealed class NullTextReader : TextReader
        {
            public override int Read(char[] buffer, int index, int count) => 0;
            public override string? ReadLine() => null;
        }

        private sealed class SyncTextReader : TextReader
        {
            private readonly TextReader _in;
            internal SyncTextReader(TextReader t) => _in = t;
            public override void Close() => _in.Close();
            public override void Dispose() => _in.Dispose();
            public override int Peek() => _in.Peek();
            public override int Read() => _in.Read();
            public override int Read(char[] buffer, int index, int count) => _in.Read(buffer, index, count);
            public override string? ReadLine() => _in.ReadLine();
            public override string ReadToEnd() => _in.ReadToEnd();
        }
    }

    public partial class TextWriter
    {
        public static readonly TextWriter Null = new NullTextWriter();

        public virtual IFormatProvider FormatProvider => CultureInfo.CurrentCulture;

        public static TextWriter CreateBroadcasting(params TextWriter[] writers)
        {
            if (writers is null)
            {
                throw new ArgumentNullException(nameof(writers));
            }
            return new BroadcastingTextWriter(writers);
        }

        public static TextWriter Synchronized(TextWriter writer)
        {
            if (writer is null)
            {
                throw new ArgumentNullException(nameof(writer));
            }
            return new SyncTextWriter(writer);
        }

        public virtual void Write(Rune value)
        {
            Span<char> chars = stackalloc char[2];
            int len = value.EncodeToUtf16(chars);
            Write(chars.Slice(0, len));
        }

        public virtual void WriteLine(Rune value)
        {
            Write(value);
            WriteLine();
        }

        public virtual Task WriteAsync(Rune value)
        {
            Write(value);
            return Task.CompletedTask;
        }

        public virtual Task WriteAsync(char[] buffer)
        {
            Write(buffer);
            return Task.CompletedTask;
        }

        public virtual Task WriteAsync(string? value, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled(cancellationToken);
            }
            Write(value);
            return Task.CompletedTask;
        }

        public virtual Task WriteLineAsync(Rune value)
        {
            WriteLine(value);
            return Task.CompletedTask;
        }

        public virtual Task WriteLineAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled(cancellationToken);
            }
            WriteLine();
            return Task.CompletedTask;
        }

        public virtual Task WriteLineAsync(char[] buffer)
        {
            WriteLine(buffer);
            return Task.CompletedTask;
        }

        public virtual Task WriteLineAsync(string? value, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled(cancellationToken);
            }
            WriteLine(value);
            return Task.CompletedTask;
        }

        private sealed class NullTextWriter : TextWriter
        {
            public override Encoding Encoding => Encoding.UTF8;
            public override void Write(char value) { }
            public override void Write(string? value) { }
            public override void Write(char[]? buffer, int index, int count) { }
        }

        private sealed class SyncTextWriter : TextWriter
        {
            private readonly TextWriter _out;
            internal SyncTextWriter(TextWriter w) => _out = w;
            public override Encoding Encoding => _out.Encoding;
            public override IFormatProvider FormatProvider => _out.FormatProvider;
            public override void Close() => _out.Close();
            public override void Flush() => _out.Flush();
            public override void Write(char value) => _out.Write(value);
            public override void Write(char[]? buffer) => _out.Write(buffer);
            public override void Write(char[]? buffer, int index, int count) => _out.Write(buffer, index, count);
            public override void Write(string? value) => _out.Write(value);
            public override void WriteLine() => _out.WriteLine();
            public override void WriteLine(string? value) => _out.WriteLine(value);
        }

        private sealed class BroadcastingTextWriter : TextWriter
        {
            private readonly TextWriter[] _writers;
            internal BroadcastingTextWriter(TextWriter[] writers) => _writers = (TextWriter[])writers.Clone();
            public override Encoding Encoding => _writers.Length > 0 ? _writers[0].Encoding : Encoding.UTF8;
            public override void Flush()
            {
                foreach (TextWriter w in _writers) w.Flush();
            }
            public override void Write(char value)
            {
                foreach (TextWriter w in _writers) w.Write(value);
            }
            public override void Write(string? value)
            {
                foreach (TextWriter w in _writers) w.Write(value);
            }
            public override void WriteLine()
            {
                foreach (TextWriter w in _writers) w.WriteLine();
            }
            public override void WriteLine(string? value)
            {
                foreach (TextWriter w in _writers) w.WriteLine(value);
            }
        }
    }
}

namespace System.IO.Enumeration
{
    public ref struct FileSystemEntry
    {
        public DateTimeOffset CreationTimeUtc { get; internal set; }
        public DateTimeOffset LastAccessTimeUtc { get; internal set; }
        public DateTimeOffset LastWriteTimeUtc { get; internal set; }
        public FileAttributes Attributes { get; internal set; }
        public ReadOnlySpan<char> Directory { get; internal set; }
        public ReadOnlySpan<char> FileName { get; internal set; }
        public ReadOnlySpan<char> OriginalRootDirectory { get; internal set; }
        public ReadOnlySpan<char> RootDirectory { get; internal set; }
        public long Length { get; internal set; }

        public bool IsDirectory => (Attributes & FileAttributes.Directory) != 0;
        public bool IsHidden => (Attributes & FileAttributes.Hidden) != 0;

        public FileSystemInfo ToFileSystemInfo()
        {
            string fullPath = ToFullPath();
            return IsDirectory ? new DirectoryInfo(fullPath) : new FileInfo(fullPath);
        }

        public string ToFullPath()
        {
            return Path.Combine(RootDirectory.ToString(), FileName.ToString());
        }

        public string ToSpecifiedFullPath()
        {
            return Path.Combine(OriginalRootDirectory.ToString(), FileName.ToString());
        }
    }

    public class FileSystemEnumerable<TResult> : IEnumerable<TResult>
    {
        public delegate bool FindPredicate(ref FileSystemEntry entry);
        public delegate TResult FindTransform(ref FileSystemEntry entry);

        private readonly string _directory;
        private readonly FindTransform _transform;
        private readonly EnumerationOptions? _options;

        public FileSystemEnumerable(string directory, FindTransform transform, EnumerationOptions? options = null)
        {
            _directory = directory ?? throw new ArgumentNullException(nameof(directory));
            _transform = transform ?? throw new ArgumentNullException(nameof(transform));
            _options = options;
        }

        public FindPredicate? ShouldIncludePredicate { get; set; }
        public FindPredicate? ShouldRecursePredicate { get; set; }

        public IEnumerator<TResult> GetEnumerator()
        {
            _ = _directory;
            _ = _transform;
            _ = _options;
            yield break;
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    public abstract class FileSystemEnumerator<TResult> : IEnumerator<TResult>
    {
        public FileSystemEnumerator(string directory, EnumerationOptions? options = null)
        {
            _ = directory;
            _ = options;
        }

        public TResult Current => default!;

        object? IEnumerator.Current => Current;

        public bool MoveNext() => false;

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
        }

        public void Reset()
        {
            throw new NotSupportedException();
        }
    }

    public static class FileSystemName
    {
        public static bool MatchesSimpleExpression(ReadOnlySpan<char> expression, ReadOnlySpan<char> name, bool ignoreCase = true)
        {
            return MatchCore(expression, name, ignoreCase, allowSingleCharWildcard: false);
        }

        public static bool MatchesWin32Expression(ReadOnlySpan<char> expression, ReadOnlySpan<char> name, bool ignoreCase = true)
        {
            return MatchCore(expression, name, ignoreCase, allowSingleCharWildcard: true);
        }

        public static string TranslateWin32Expression(string? expression)
        {
            if (expression is null || expression.Length == 0 || expression == "*")
            {
                return "*";
            }
            return expression;
        }

        private static bool MatchCore(ReadOnlySpan<char> pattern, ReadOnlySpan<char> value, bool ignoreCase, bool allowSingleCharWildcard)
        {
            int p = 0, v = 0, starP = -1, starV = 0;
            while (v < value.Length)
            {
                if (p < pattern.Length && (pattern[p] == '*' || (allowSingleCharWildcard && pattern[p] == '?')))
                {
                    if (pattern[p] == '*')
                    {
                        starP = p++;
                        starV = v;
                        continue;
                    }
                    p++;
                    v++;
                }
                else if (p < pattern.Length && CharsEqual(pattern[p], value[v], ignoreCase))
                {
                    p++;
                    v++;
                }
                else if (starP != -1)
                {
                    p = starP + 1;
                    v = ++starV;
                }
                else
                {
                    return false;
                }
            }
            while (p < pattern.Length && pattern[p] == '*')
            {
                p++;
            }
            return p == pattern.Length;
        }

        private static bool CharsEqual(char a, char b, bool ignoreCase)
        {
            if (a == b) return true;
            if (!ignoreCase) return false;
            return char.ToLowerInvariant(a) == char.ToLowerInvariant(b);
        }
    }
}
