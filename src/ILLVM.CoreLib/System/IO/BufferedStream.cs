using System.Threading;
using System.Threading.Tasks;

namespace System.IO
{
    /// <summary>为另一流提供读写缓冲的流包装器。</summary>
    public class BufferedStream : Stream
    {
        private const int DefaultBufferSize = 4096;

        private readonly Stream _stream;
        private readonly byte[] _buffer;
        private int _readPos;
        private int _readLen;
        private int _writePos;
        private bool _disposed;

        public BufferedStream(Stream stream)
            : this(stream, DefaultBufferSize)
        {
        }

        public BufferedStream(Stream stream, int bufferSize)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            if (bufferSize <= 0) throw new ArgumentOutOfRangeException("bufferSize");
            _stream = stream;
            _buffer = new byte[bufferSize];
            _readPos = 0;
            _readLen = 0;
            _writePos = -1;
        }

        public Stream UnderlyingStream => _stream;

        public int BufferSize => _buffer.Length;

        private void EnsureNotDisposed()
        {
            if (_disposed) throw new ObjectDisposedException("BufferedStream");
        }

        public override bool CanRead => !_disposed && _stream.CanRead;
        public override bool CanSeek => !_disposed && _stream.CanSeek;
        public override bool CanWrite => !_disposed && _stream.CanWrite;

        public override long Length
        {
            get
            {
                EnsureNotDisposed();
                if (!CanSeek) throw new NotSupportedException("Stream does not support seeking.");
                FlushRead();
                FlushWrite();
                return _stream.Length;
            }
        }

        public override long Position
        {
            get
            {
                EnsureNotDisposed();
                if (!CanSeek) throw new NotSupportedException("Stream does not support seeking.");
                long pos = _stream.Position;
                if (_writePos > 0) return pos + _writePos;
                return pos - (_readLen - _readPos);
            }
            set
            {
                EnsureNotDisposed();
                if (!CanSeek) throw new NotSupportedException("Stream does not support seeking.");
                if (value < 0) throw new ArgumentOutOfRangeException("value");
                FlushRead();
                FlushWrite();
                _stream.Position = value;
            }
        }

        private void FlushRead()
        {
            if (_readLen > 0)
            {
                int unread = _readLen - _readPos;
                if (unread > 0 && _stream.CanSeek)
                    _stream.Seek(-unread, SeekOrigin.Current);
                _readPos = 0;
                _readLen = 0;
            }
        }

        private void FlushWrite()
        {
            if (_writePos > 0)
            {
                _stream.Write(_buffer, 0, _writePos);
                _stream.Flush();
                _writePos = -1;
            }
        }

        public override void Flush()
        {
            EnsureNotDisposed();
            FlushRead();
            FlushWrite();
            _stream.Flush();
        }

        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            EnsureNotDisposed();
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            Flush();
            return Task.CompletedTask;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (offset < 0 || count < 0 || offset + count > buffer.Length) throw new ArgumentOutOfRangeException("count");
            EnsureNotDisposed();
            if (!CanRead) throw new NotSupportedException("Stream does not support reading.");
            if (count == 0) return 0;

            if (_writePos >= 0) FlushWrite();

            if (_readPos < _readLen)
            {
                int avail = _readLen - _readPos;
                int toCopy = count < avail ? count : avail;
                for (int i = 0; i < toCopy; i++) buffer[offset + i] = _buffer[_readPos + i];
                _readPos += toCopy;
                return toCopy;
            }

            if (count >= _buffer.Length)
                return _stream.Read(buffer, offset, count);

            _readPos = 0;
            _readLen = _stream.Read(_buffer, 0, _buffer.Length);
            if (_readLen <= 0) return 0;
            int n = count < _readLen ? count : _readLen;
            for (int i = 0; i < n; i++) buffer[offset + i] = _buffer[i];
            _readPos = n;
            return n;
        }

        public override int Read(Span<byte> buffer)
        {
            EnsureNotDisposed();
            if (!CanRead) throw new NotSupportedException("Stream does not support reading.");
            if (buffer.Length == 0) return 0;
            if (_writePos >= 0) FlushWrite();
            if (_readPos < _readLen)
            {
                int avail = _readLen - _readPos;
                int toCopy = buffer.Length < avail ? buffer.Length : avail;
                for (int i = 0; i < toCopy; i++) buffer[i] = _buffer[_readPos + i];
                _readPos += toCopy;
                return toCopy;
            }
            if (buffer.Length >= _buffer.Length)
                return _stream.Read(buffer);
            _readPos = 0;
            _readLen = _stream.Read(_buffer, 0, _buffer.Length);
            if (_readLen <= 0) return 0;
            int n = buffer.Length < _readLen ? buffer.Length : _readLen;
            for (int i = 0; i < n; i++) buffer[i] = _buffer[i];
            _readPos = n;
            return n;
        }

        public override int ReadByte()
        {
            EnsureNotDisposed();
            if (!CanRead) throw new NotSupportedException("Stream does not support reading.");
            if (_writePos >= 0) FlushWrite();
            if (_readPos < _readLen) return _buffer[_readPos++];
            _readPos = 0;
            _readLen = _stream.Read(_buffer, 0, _buffer.Length);
            if (_readLen <= 0) return -1;
            _readPos = 1;
            return _buffer[0];
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (offset < 0 || count < 0 || offset + count > buffer.Length) throw new ArgumentOutOfRangeException("count");
            EnsureNotDisposed();
            if (!CanWrite) throw new NotSupportedException("Stream does not support writing.");
            if (count == 0) return;

            if (_writePos < 0)
            {
                FlushRead();
                _writePos = 0;
            }

            while (count > 0)
            {
                int space = _buffer.Length - _writePos;
                if (space == 0)
                {
                    _stream.Write(_buffer, 0, _buffer.Length);
                    _writePos = 0;
                    space = _buffer.Length;
                }
                int toCopy = count < space ? count : space;
                for (int i = 0; i < toCopy; i++) _buffer[_writePos + i] = buffer[offset + i];
                _writePos += toCopy;
                offset += toCopy;
                count -= toCopy;
            }
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            EnsureNotDisposed();
            if (!CanWrite) throw new NotSupportedException("Stream does not support writing.");
            if (buffer.Length == 0) return;
            if (_writePos < 0)
            {
                FlushRead();
                _writePos = 0;
            }
            int offset = 0;
            while (offset < buffer.Length)
            {
                if (_writePos == _buffer.Length)
                {
                    _stream.Write(_buffer, 0, _buffer.Length);
                    _writePos = 0;
                }
                int space = _buffer.Length - _writePos;
                int toCopy = (buffer.Length - offset) < space ? (buffer.Length - offset) : space;
                for (int i = 0; i < toCopy; i++) _buffer[_writePos + i] = buffer[offset + i];
                _writePos += toCopy;
                offset += toCopy;
            }
        }

        public override void WriteByte(byte value)
        {
            EnsureNotDisposed();
            if (!CanWrite) throw new NotSupportedException("Stream does not support writing.");
            if (_writePos < 0)
            {
                FlushRead();
                _writePos = 0;
            }
            if (_writePos == _buffer.Length)
            {
                _stream.Write(_buffer, 0, _buffer.Length);
                _writePos = 0;
            }
            _buffer[_writePos++] = value;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            EnsureNotDisposed();
            if (!CanSeek) throw new NotSupportedException("Stream does not support seeking.");
            FlushRead();
            FlushWrite();
            return _stream.Seek(offset, origin);
        }

        public override void SetLength(long value)
        {
            EnsureNotDisposed();
            if (!CanSeek) throw new NotSupportedException("Stream does not support seeking.");
            if (value < 0) throw new ArgumentOutOfRangeException("value");
            FlushRead();
            FlushWrite();
            _stream.SetLength(value);
        }

        public override void CopyTo(Stream destination, int bufferSize)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            if (bufferSize <= 0) throw new ArgumentOutOfRangeException("bufferSize");
            EnsureNotDisposed();
            if (!CanRead) throw new NotSupportedException("Stream does not support reading.");
            byte[] buf = new byte[bufferSize];
            int read;
            while ((read = Read(buf, 0, buf.Length)) > 0)
                destination.Write(buf, 0, read);
        }

        public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            CopyTo(destination, bufferSize);
            return Task.CompletedTask;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<int>(cancellationToken);
            return Task.FromResult(Read(buffer, offset, count));
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<int>(cancellationToken);
            return new ValueTask<int>(Read(buffer.Span));
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            Write(buffer, offset, count);
            return Task.CompletedTask;
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled(cancellationToken);
            Write(buffer.Span);
            return ValueTask.CompletedTask;
        }

        public override ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }

        public override void Dispose()
        {
            if (_disposed) return;
            try
            {
                if (_writePos > 0)
                {
                    _stream.Write(_buffer, 0, _writePos);
                    _stream.Flush();
                    _writePos = -1;
                }
            }
            finally
            {
                _disposed = true;
                _stream.Dispose();
            }
        }
    }
}
