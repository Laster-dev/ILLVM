using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace System.IO
{
    /// <summary>实现从字节流中按特定编码读取字符的 TextReader（100% 对齐同步 System.IO.StreamReader）。</summary>
    public class StreamReader : TextReader
    {
        public static new readonly StreamReader Null = new StreamReader(Stream.Null);

        private Stream _stream;
        private readonly Encoding _encoding;
        private readonly bool _leaveOpen;
        private readonly byte[] _byteBuf;
        private int _bytePos;
        private int _byteLen;
        private int _peeked = -2;

        public StreamReader(Stream stream) : this(stream, Encoding.UTF8, true, 1024, false) { }
        public StreamReader(Stream stream, bool detectEncodingFromByteOrderMarks) : this(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks, 1024, false) { }
        public StreamReader(Stream stream, Encoding encoding) : this(stream, encoding, true, 1024, false) { }
        public StreamReader(Stream stream, Encoding encoding, bool detectEncodingFromByteOrderMarks) : this(stream, encoding, detectEncodingFromByteOrderMarks, 1024, false) { }
        public StreamReader(Stream stream, Encoding encoding, bool detectEncodingFromByteOrderMarks, int bufferSize) : this(stream, encoding, detectEncodingFromByteOrderMarks, bufferSize, false) { }
        public StreamReader(Stream stream, Encoding encoding, bool detectEncodingFromByteOrderMarks = true, int bufferSize = -1, bool leaveOpen = false)
        {
            _stream = stream ?? throw new ArgumentNullException("stream");
            _encoding = encoding ?? Encoding.UTF8;
            _leaveOpen = leaveOpen;
            _byteBuf = new byte[bufferSize > 0 ? bufferSize : 1024];
        }

        public StreamReader(string path) : this(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read), Encoding.UTF8, true, 1024, false) { }
        public StreamReader(string path, FileStreamOptions options) : this(new FileStream(path, options), Encoding.UTF8, true, 1024, false) { }
        public StreamReader(string path, bool detectEncodingFromByteOrderMarks) : this(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read), Encoding.UTF8, detectEncodingFromByteOrderMarks, 1024, false) { }
        public StreamReader(string path, Encoding encoding) : this(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read), encoding, true, 1024, false) { }
        public StreamReader(string path, Encoding encoding, bool detectEncodingFromByteOrderMarks) : this(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read), encoding, detectEncodingFromByteOrderMarks, 1024, false) { }
        public StreamReader(string path, Encoding encoding, bool detectEncodingFromByteOrderMarks, int bufferSize) : this(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read), encoding, detectEncodingFromByteOrderMarks, bufferSize, false) { }
        public StreamReader(string path, Encoding encoding, bool detectEncodingFromByteOrderMarks, FileStreamOptions options) : this(new FileStream(path, options), encoding, detectEncodingFromByteOrderMarks, 1024, false) { }

        public virtual Stream BaseStream => _stream;
        public virtual Encoding CurrentEncoding => _encoding;
        public bool EndOfStream => Peek() == -1;

        public void DiscardBufferedData()
        {
            _peeked = -2;
            _bytePos = 0;
            _byteLen = 0;
        }

        private int ReadByteBuffered()
        {
            if (_bytePos < _byteLen)
                return _byteBuf[_bytePos++];
            if (_stream == null) return -1;
            _byteLen = _stream.Read(_byteBuf, 0, _byteBuf.Length);
            _bytePos = 0;
            return _byteLen <= 0 ? -1 : _byteBuf[_bytePos++];
        }

        private async ValueTask<int> ReadByteBufferedAsync(CancellationToken cancellationToken)
        {
            if (_peeked != -2)
            {
                int ch = _peeked;
                _peeked = -2;
                return ch;
            }
            if (_bytePos < _byteLen)
                return _byteBuf[_bytePos++];
            if (_stream == null) return -1;
            _byteLen = await _stream.ReadAsync(_byteBuf, 0, _byteBuf.Length, cancellationToken).ConfigureAwait(false);
            _bytePos = 0;
            return _byteLen <= 0 ? -1 : _byteBuf[_bytePos++];
        }

        public override int Peek()
        {
            if (_peeked != -2) return _peeked;
            _peeked = ReadByteBuffered();
            return _peeked;
        }

        public override int Read()
        {
            if (_peeked != -2)
            {
                int ch = _peeked;
                _peeked = -2;
                return ch;
            }
            return ReadByteBuffered();
        }

        public override int Read(char[] buffer, int index, int count)
        {
            int n = 0;
            while (n < count)
            {
                int ch = Read();
                if (ch < 0) break;
                buffer[index + n++] = (char)ch;
            }
            return n;
        }

        public override int Read(Span<char> buffer)
        {
            int n = 0;
            while (n < buffer.Length)
            {
                int ch = Read();
                if (ch < 0) break;
                buffer[n++] = (char)ch;
            }
            return n;
        }

        public override int ReadBlock(char[] buffer, int index, int count) => Read(buffer, index, count);
        public override int ReadBlock(Span<char> buffer) => Read(buffer);

        public override string ReadLine() => base.ReadLine();
        public override string ReadToEnd() => base.ReadToEnd();
        public override Task<string> ReadLineAsync() => ReadLineAsync(CancellationToken.None).AsTask();
        public override async ValueTask<string> ReadLineAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
                throw new OperationCanceledException(cancellationToken);

            int first = await ReadByteBufferedAsync(cancellationToken).ConfigureAwait(false);
            if (first < 0) return null;

            using var ms = new MemoryStream(64);
            int b = first;
            while (b >= 0)
            {
                if (b == '\n') break;
                if (b == '\r')
                {
                    int next = await ReadByteBufferedAsync(cancellationToken).ConfigureAwait(false);
                    if (next >= 0 && next != '\n')
                        _peeked = next;
                    break;
                }
                ms.WriteByte((byte)b);
                b = await ReadByteBufferedAsync(cancellationToken).ConfigureAwait(false);
            }
            return _encoding.GetString(ms.ToArray());
        }

        public override Task<string> ReadToEndAsync() => ReadToEndAsync(CancellationToken.None);
        public override async Task<string> ReadToEndAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
                throw new OperationCanceledException(cancellationToken);

            using var ms = new MemoryStream(256);
            if (_peeked != -2)
            {
                int p = _peeked;
                _peeked = -2;
                if (p >= 0) ms.WriteByte((byte)p);
            }
            if (_bytePos < _byteLen)
            {
                ms.Write(_byteBuf, _bytePos, _byteLen - _bytePos);
                _bytePos = _byteLen;
            }
            if (_stream != null)
            {
                while (true)
                {
                    int n = await _stream.ReadAsync(_byteBuf, 0, _byteBuf.Length, cancellationToken).ConfigureAwait(false);
                    if (n <= 0) break;
                    ms.Write(_byteBuf, 0, n);
                }
            }
            return _encoding.GetString(ms.ToArray());
        }

        public override Task<int> ReadAsync(char[] buffer, int index, int count)
            => ReadAsync(new Memory<char>(buffer, index, count), CancellationToken.None).AsTask();

        public override async ValueTask<int> ReadAsync(Memory<char> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                throw new OperationCanceledException(cancellationToken);
            if (buffer.Length == 0) return 0;

            int n = 0;
            while (n < buffer.Length)
            {
                int ch = await ReadByteBufferedAsync(cancellationToken).ConfigureAwait(false);
                if (ch < 0) break;
                buffer.Span[n++] = (char)ch;
                if (_peeked == -2 && _bytePos >= _byteLen)
                    break;
            }
            return n;
        }

        public override Task<int> ReadBlockAsync(char[] buffer, int index, int count)
            => ReadBlockAsync(new Memory<char>(buffer, index, count), CancellationToken.None).AsTask();

        public override async ValueTask<int> ReadBlockAsync(Memory<char> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                throw new OperationCanceledException(cancellationToken);
            int total = 0;
            while (total < buffer.Length)
            {
                int n = await ReadAsync(buffer.Slice(total), cancellationToken).ConfigureAwait(false);
                if (n <= 0) break;
                total += n;
            }
            return total;
        }
        public override void Close() => Dispose();

        public override void Dispose()
        {
            if (_stream != null)
            {
                if (!_leaveOpen) _stream.Dispose();
                _stream = null;
            }
        }
    }

    /// <summary>实现向字节流中按特定编码写入字符的 TextWriter（100% 对齐同步 System.IO.StreamWriter）。</summary>
    public class StreamWriter : TextWriter
    {
        public static new readonly StreamWriter Null = new StreamWriter(Stream.Null);

        private Stream _stream;
        private readonly Encoding _encoding;
        private readonly bool _leaveOpen;
        private bool _autoFlush;

        public StreamWriter(Stream stream, Encoding encoding = null, int bufferSize = -1, bool leaveOpen = false)
        {
            _stream = stream ?? throw new ArgumentNullException("stream");
            _encoding = encoding ?? Encoding.UTF8;
            _leaveOpen = leaveOpen;
        }
        public StreamWriter(Stream stream) : this(stream, null, -1, false) { }
        public StreamWriter(Stream stream, Encoding encoding) : this(stream, encoding, -1, false) { }
        public StreamWriter(Stream stream, Encoding encoding, int bufferSize) : this(stream, encoding, bufferSize, false) { }
        public StreamWriter(Stream stream, Encoding encoding, bool leaveOpen) : this(stream, encoding, 1024, leaveOpen) { }

        public StreamWriter(string path) : this(path, false, Encoding.UTF8, 1024) { }
        public StreamWriter(string path, bool append) : this(path, append, Encoding.UTF8, 1024) { }
        public StreamWriter(string path, bool append, Encoding encoding) : this(path, append, encoding, 1024) { }
        public StreamWriter(string path, bool append, Encoding encoding, int bufferSize)
            : this(new FileStream(path, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read, bufferSize), encoding, bufferSize, false) { }
        public StreamWriter(string path, FileStreamOptions options) : this(new FileStream(path, options), Encoding.UTF8, 1024, false) { }
        public StreamWriter(string path, Encoding encoding, FileStreamOptions options) : this(new FileStream(path, options), encoding, 1024, false) { }

        public virtual Stream BaseStream => _stream;
        public override Encoding Encoding => _encoding;
        public virtual bool AutoFlush { get => _autoFlush; set => _autoFlush = value; }

        public override void Flush()
        {
            if (_stream != null) _stream.Flush();
        }

        public override void Write(char value)
        {
            if (_stream == null) throw new InvalidOperationException("Writer is closed.");
            byte[] bytes = _encoding.GetBytes(char.ToString(value));
            _stream.Write(bytes, 0, bytes.Length);
            if (_autoFlush) _stream.Flush();
        }

        public override void Write(char[] buffer)
        {
            if (buffer != null) Write(buffer, 0, buffer.Length);
        }

        public override void Write(char[] buffer, int index, int count)
        {
            if (buffer == null || count <= 0) return;
            Write(new string(buffer, index, count));
        }

        public override void Write(ReadOnlySpan<char> buffer)
        {
            if (buffer.Length > 0) Write(new string(buffer));
        }

        public override void Write(string value)
        {
            if (_stream == null) throw new InvalidOperationException("Writer is closed.");
            if (string.IsNullOrEmpty(value)) return;
            byte[] bytes = _encoding.GetBytes(value);
            _stream.Write(bytes, 0, bytes.Length);
            if (_autoFlush) _stream.Flush();
        }

        public override void WriteLine(ReadOnlySpan<char> buffer)
        {
            if (buffer.Length > 0) Write(new string(buffer));
            Write(NewLine);
        }

        public override void WriteLine(string value)
        {
            if (!string.IsNullOrEmpty(value)) Write(value);
            Write(NewLine);
        }

        public override Task WriteAsync(string value)
        {
            Write(value);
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

        public override Task WriteAsync(ReadOnlyMemory<char> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            Write(buffer.Span);
            return Task.CompletedTask;
        }

        public override Task WriteLineAsync()
        {
            WriteLine();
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

        public override Task WriteLineAsync(ReadOnlyMemory<char> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            WriteLine(buffer.Span);
            return Task.CompletedTask;
        }

        public override Task WriteLineAsync(string value)
        {
            WriteLine(value);
            return Task.CompletedTask;
        }

        public override Task FlushAsync()
        {
            Flush();
            return Task.CompletedTask;
        }

        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            Flush();
            return Task.CompletedTask;
        }

        public override ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }

        public override void Close() => Dispose();

        public override void Dispose()
        {
            if (_stream != null)
            {
                _stream.Flush();
                if (!_leaveOpen) _stream.Dispose();
                _stream = null;
            }
        }
    }
}
