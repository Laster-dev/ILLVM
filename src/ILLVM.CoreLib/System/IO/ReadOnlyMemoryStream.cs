using System.Threading;
using System.Threading.Tasks;

namespace System.IO
{
    /// <summary>提供基于只读内存区的可定位只读流（对齐 .NET 11 System.IO.ReadOnlyMemoryStream）。</summary>
    public sealed class ReadOnlyMemoryStream : Stream
    {
        private readonly ReadOnlyMemory<byte> _memory;
        private long _position;
        private readonly int _length;

        public ReadOnlyMemoryStream(ReadOnlyMemory<byte> buffer)
        {
            _memory = buffer;
            _length = buffer.Length;
            _position = 0;
        }

        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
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
            ReadOnlySpan<byte> src = _memory.Span;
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
            ReadOnlySpan<byte> src = _memory.Span;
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

        public override long Seek(long offset, SeekOrigin origin)
        {
            long target = origin == SeekOrigin.Begin ? offset
                        : (origin == SeekOrigin.Current ? _position + offset : _length + offset);
            if (target < 0) throw new IOException("Attempted to seek before beginning of stream.");
            _position = target;
            return _position;
        }

        public override void Flush() { }

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException("Stream is read-only.");
        public override void Write(ReadOnlySpan<byte> buffer) => throw new NotSupportedException("Stream is read-only.");
        public override void WriteByte(byte value) => throw new NotSupportedException("Stream is read-only.");
        public override void SetLength(long value) => throw new NotSupportedException("Stream is read-only.");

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
