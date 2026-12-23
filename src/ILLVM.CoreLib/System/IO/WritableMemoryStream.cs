using System.Threading;
using System.Threading.Tasks;

namespace System.IO
{
    /// <summary>提供基于可写内存区的可定位读写流（对齐 .NET 11 System.IO.WritableMemoryStream）。</summary>
    public sealed class WritableMemoryStream : Stream
    {
        private readonly Memory<byte> _memory;
        private long _position;
        private long _length;

        public WritableMemoryStream(Memory<byte> buffer)
        {
            _memory = buffer;
            _position = 0;
            _length = buffer.Length;
        }

        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => true;
        public override long Length => _length;

        public override long Position
        {
            get => _position;
            set
            {
                if (value < 0) throw new ArgumentOutOfRangeException("value");
                _position = value;
            }
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (offset < 0 || count < 0 || offset + count > buffer.Length) throw new ArgumentOutOfRangeException("count");
            long avail = _length - _position;
            if (avail <= 0) return 0;
            int toRead = count < avail ? count : (int)avail;
            Span<byte> src = _memory.Span;
            int start = (int)_position;
            for (int i = 0; i < toRead; i++) buffer[offset + i] = src[start + i];
            _position += toRead;
            return toRead;
        }

        public override int Read(Span<byte> buffer)
        {
            long avail = _length - _position;
            if (avail <= 0) return 0;
            int toRead = buffer.Length < avail ? buffer.Length : (int)avail;
            Span<byte> src = _memory.Span;
            int start = (int)_position;
            for (int i = 0; i < toRead; i++) buffer[i] = src[start + i];
            _position += toRead;
            return toRead;
        }

        public override int ReadByte()
        {
            if (_position >= _length) return -1;
            byte b = _memory.Span[(int)_position];
            _position++;
            return b;
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (offset < 0 || count < 0 || offset + count > buffer.Length) throw new ArgumentOutOfRangeException("count");
            if (_position < 0 || _position + count > _memory.Length) throw new NotSupportedException("The stream cannot grow beyond its fixed memory capacity.");
            Span<byte> dst = _memory.Span;
            int start = (int)_position;
            for (int i = 0; i < count; i++) dst[start + i] = buffer[offset + i];
            _position += count;
            if (_position > _length) _length = _position;
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            if (_position < 0 || _position + buffer.Length > _memory.Length) throw new NotSupportedException("The stream cannot grow beyond its fixed memory capacity.");
            Span<byte> dst = _memory.Span;
            int start = (int)_position;
            for (int i = 0; i < buffer.Length; i++) dst[start + i] = buffer[i];
            _position += buffer.Length;
            if (_position > _length) _length = _position;
        }

        public override void WriteByte(byte value)
        {
            if (_position < 0 || _position >= _memory.Length) throw new NotSupportedException("The stream cannot grow beyond its fixed memory capacity.");
            _memory.Span[(int)_position] = value;
            _position++;
            if (_position > _length) _length = _position;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            long target = origin == SeekOrigin.Begin ? offset
                        : (origin == SeekOrigin.Current ? _position + offset : _length + offset);
            if (target < 0) throw new IOException("Attempted to seek before beginning of stream.");
            _position = target;
            return _position;
        }

        public override void SetLength(long value)
        {
            if (value < 0) throw new ArgumentOutOfRangeException("value");
            if (value > _memory.Length) throw new NotSupportedException("The stream cannot grow beyond its fixed memory capacity.");
            if (value > _length)
            {
                Span<byte> dst = _memory.Span;
                for (long i = _length; i < value; i++) dst[(int)i] = 0;
            }
            _length = value;
            if (_position > _length) _position = _length;
        }

        public override void Flush() { }

        public override void CopyTo(Stream destination, int bufferSize)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            if (bufferSize <= 0) throw new ArgumentOutOfRangeException("bufferSize");
            byte[] buf = new byte[bufferSize];
            int n;
            while ((n = Read(buf, 0, buf.Length)) > 0)
                destination.Write(buf, 0, n);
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

        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            Flush();
            return Task.CompletedTask;
        }

        public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            CopyTo(destination, bufferSize);
            return Task.CompletedTask;
        }
    }
}
