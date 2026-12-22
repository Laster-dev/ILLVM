using System.Threading;
using System.Threading.Tasks;

namespace System.IO
{
    /// <summary>
    /// 内存字节流（继承自标准 System.IO.Stream，由 ARC 确定性管理缓冲区生命周期）。
    /// </summary>
    public class MemoryStream : Stream
    {
        private byte[] _buffer;
        private int _position;
        private int _length;
        private bool _disposed;

        public MemoryStream() : this(64) { }

        public MemoryStream(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException("capacity");
            _buffer = new byte[capacity < 16 ? 16 : capacity];
            _position = 0;
            _length = 0;
        }

        public MemoryStream(byte[] buffer) : this(buffer, writable: true) { }

        public MemoryStream(byte[] buffer, bool writable)
            : this(buffer, 0, buffer != null ? buffer.Length : 0, writable, publiclyVisible: false) { }

        public MemoryStream(byte[] buffer, int index, int count)
            : this(buffer, index, count, writable: true, publiclyVisible: false) { }

        public MemoryStream(byte[] buffer, int index, int count, bool writable)
            : this(buffer, index, count, writable, publiclyVisible: false) { }

        public MemoryStream(byte[] buffer, int index, int count, bool writable, bool publiclyVisible)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (index < 0 || count < 0 || index + count > buffer.Length) throw new ArgumentOutOfRangeException("count");
            _buffer = new byte[count];
            for (int i = 0; i < count; i++) _buffer[i] = buffer[index + i];
            _length = count;
            _position = 0;
        }

        public override bool CanRead => !_disposed;
        public override bool CanSeek => !_disposed;
        public override bool CanWrite => !_disposed;
        public override long Length => _length;

        public int Capacity
        {
            get => _buffer.Length;
            set
            {
                if (value < _length) throw new ArgumentOutOfRangeException("value");
                if (value != _buffer.Length)
                {
                    byte[] next = new byte[value];
                    for (int i = 0; i < _length; i++) next[i] = _buffer[i];
                    _buffer = next;
                }
            }
        }

        public override long Position
        {
            get => _position;
            set
            {
                if (value < 0) throw new ArgumentOutOfRangeException("value");
                _position = (int)value;
            }
        }

        private void EnsureCapacity(int required)
        {
            if (required <= _buffer.Length) return;
            int newCap = _buffer.Length * 2;
            while (newCap < required) newCap *= 2;
            byte[] next = new byte[newCap];
            for (int i = 0; i < _length; i++) next[i] = _buffer[i];
            _buffer = next;
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (offset < 0 || count < 0 || offset + count > buffer.Length) throw new ArgumentOutOfRangeException("count");
            EnsureCapacity(_position + count);
            for (int i = 0; i < count; i++) _buffer[_position + i] = buffer[offset + i];
            _position += count;
            if (_position > _length) _length = _position;
        }

        public override void WriteByte(byte value)
        {
            EnsureCapacity(_position + 1);
            _buffer[_position++] = value;
            if (_position > _length) _length = _position;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (offset < 0 || count < 0 || offset + count > buffer.Length) throw new ArgumentOutOfRangeException("count");
            int avail = _length - _position;
            if (avail <= 0) return 0;
            int toRead = count < avail ? count : avail;
            for (int i = 0; i < toRead; i++) buffer[offset + i] = _buffer[_position + i];
            _position += toRead;
            return toRead;
        }

        public override int ReadByte()
            => _position < _length ? _buffer[_position++] : -1;

        public override long Seek(long offset, SeekOrigin origin)
        {
            long target = origin == SeekOrigin.Begin ? offset
                        : (origin == SeekOrigin.Current ? _position + offset : _length + offset);
            if (target < 0) throw new IOException("Attempted to seek before beginning of stream.");
            _position = (int)target;
            return _position;
        }

        public override void SetLength(long value)
        {
            if (value < 0) throw new ArgumentOutOfRangeException("value");
            int newLen = (int)value;
            EnsureCapacity(newLen);
            for (int i = _length; i < newLen; i++) _buffer[i] = 0;
            _length = newLen;
            if (_position > _length) _position = _length;
        }

        public override void Flush() { }

        public override int Read(Span<byte> buffer)
        {
            int avail = _length - _position;
            if (avail <= 0) return 0;
            int toRead = buffer.Length < avail ? buffer.Length : avail;
            for (int i = 0; i < toRead; i++) buffer[i] = _buffer[_position + i];
            _position += toRead;
            return toRead;
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            EnsureCapacity(_position + buffer.Length);
            for (int i = 0; i < buffer.Length; i++) _buffer[_position + i] = buffer[i];
            _position += buffer.Length;
            if (_position > _length) _length = _position;
        }

        public override void CopyTo(Stream destination, int bufferSize)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            int remaining = _length - _position;
            if (remaining > 0)
            {
                destination.Write(_buffer, _position, remaining);
                _position = _length;
            }
        }

        public byte[] GetBuffer() => _buffer;

        public virtual bool TryGetBuffer(out ArraySegment<byte> buffer)
        {
            buffer = new ArraySegment<byte>(_buffer ?? Array.Empty<byte>(), 0, _length);
            return true;
        }

        public byte[] ToArray()
        {
            byte[] res = new byte[_length];
            for (int i = 0; i < _length; i++) res[i] = _buffer[i];
            return res;
        }

        public void WriteTo(Stream stream)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            stream.Write(_buffer, 0, _length);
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

        public override void Dispose()
        {
            _disposed = true;
            _buffer = null;
            _length = 0;
            _position = 0;
        }
    }
}
