using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace System.IO
{
    /// <summary>提供对只读字符内容编码字节的只进流（对齐 .NET 11 System.IO.StringStream）。</summary>
    public sealed class StringStream : Stream
    {
        private readonly byte[] _bytes;
        private long _position;

        public StringStream(string value, Encoding encoding)
        {
            if (value == null) throw new ArgumentNullException("value");
            if (encoding == null) throw new ArgumentNullException("encoding");
            Encoding = encoding;
            _bytes = value.Length == 0 ? Array.Empty<byte>() : encoding.GetBytes(value);
            _position = 0;
        }

        public StringStream(ReadOnlyMemory<char> value, Encoding encoding)
        {
            if (encoding == null) throw new ArgumentNullException("encoding");
            Encoding = encoding;
            ReadOnlySpan<char> chars = value.Span;
            if (chars.Length == 0)
            {
                _bytes = Array.Empty<byte>();
            }
            else
            {
                int count = encoding.GetByteCount(chars);
                byte[] bytes = new byte[count];
                if (count > 0) encoding.GetBytes(chars, new Span<byte>(bytes));
                _bytes = bytes;
            }
            _position = 0;
        }

        public Encoding Encoding { get; }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException("Stream does not support seeking.");
        public override long Position
        {
            get => throw new NotSupportedException("Stream does not support seeking.");
            set => throw new NotSupportedException("Stream does not support seeking.");
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (offset < 0 || count < 0 || offset + count > buffer.Length) throw new ArgumentOutOfRangeException("count");
            long avail = _bytes.Length - _position;
            if (avail <= 0) return 0;
            int toRead = count < avail ? count : (int)avail;
            int start = (int)_position;
            for (int i = 0; i < toRead; i++) buffer[offset + i] = _bytes[start + i];
            _position += toRead;
            return toRead;
        }

        public override int Read(Span<byte> buffer)
        {
            long avail = _bytes.Length - _position;
            if (avail <= 0) return 0;
            int toRead = buffer.Length < avail ? buffer.Length : (int)avail;
            int start = (int)_position;
            for (int i = 0; i < toRead; i++) buffer[i] = _bytes[start + i];
            _position += toRead;
            return toRead;
        }

        public override int ReadByte()
        {
            if (_position >= _bytes.Length) return -1;
            byte b = _bytes[(int)_position];
            _position++;
            return b;
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException("Stream does not support seeking.");
        public override void SetLength(long value) => throw new NotSupportedException("Stream is read-only.");
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException("Stream is read-only.");
        public override void Write(ReadOnlySpan<byte> buffer) => throw new NotSupportedException("Stream is read-only.");
        public override void Flush() { }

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
    }
}
