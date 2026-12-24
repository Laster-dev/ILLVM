using System.Threading;
using System.Threading.Tasks;

namespace System.IO
{
    /// <summary>
    /// 内存流（100% 对齐 .NET 11 System.IO.MemoryStream，零 GC、零 CRT）。
    /// </summary>
    public class MemoryStream : Stream
    {
        private byte[] _buffer;
        private readonly int _origin;
        private int _position;
        private int _length;
        private int _capacity;
        private readonly bool _expandable;
        private readonly bool _writable;
        private readonly bool _exposable;
        private bool _disposed;

        public MemoryStream() : this(0) { }

        public MemoryStream(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException("capacity");
            _buffer = capacity == 0 ? Array.Empty<byte>() : new byte[capacity];
            _origin = 0;
            _position = 0;
            _length = 0;
            _capacity = capacity;
            _expandable = true;
            _writable = true;
            _exposable = true;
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
            if (index < 0) throw new ArgumentOutOfRangeException("index");
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            if (buffer.Length - index < count) throw new ArgumentException("Offset and length were out of bounds for the array.");
            _buffer = buffer;
            _origin = index;
            _position = index;
            _length = index + count;
            _capacity = index + count;
            _expandable = false;
            _writable = writable;
            _exposable = publiclyVisible;
        }

        private void EnsureNotClosed()
        {
            if (_disposed) throw new ObjectDisposedException("MemoryStream");
        }

        public override bool CanRead => !_disposed;
        public override bool CanSeek => !_disposed;
        public override bool CanWrite => !_disposed && _writable;
        public override long Length
        {
            get
            {
                EnsureNotClosed();
                return _length - _origin;
            }
        }

        public int Capacity
        {
            get
            {
                EnsureNotClosed();
                return _capacity - _origin;
            }
            set
            {
                EnsureNotClosed();
                if (value < _length - _origin) throw new ArgumentOutOfRangeException("value");
                if (!_expandable && value != Capacity) throw new NotSupportedException("Memory stream is not expandable.");
                if (_expandable && value != _capacity)
                {
                    if (value > 0)
                    {
                        byte[] next = new byte[value];
                        int copyLen = _length - _origin;
                        for (int i = 0; i < copyLen; i++) next[i] = _buffer[_origin + i];
                        _buffer = next;
                    }
                    else
                    {
                        _buffer = Array.Empty<byte>();
                    }
                    _capacity = value;
                }
            }
        }

        public override long Position
        {
            get
            {
                EnsureNotClosed();
                return _position - _origin;
            }
            set
            {
                EnsureNotClosed();
                if (value < 0) throw new ArgumentOutOfRangeException("value");
                _position = _origin + (int)value;
            }
        }

        private void EnsureCapacity(int required)
        {
            if (required <= _capacity) return;
            if (!_expandable) throw new NotSupportedException("Memory stream is not expandable.");
            int newCap = _capacity < 256 ? 256 : _capacity * 2;
            while (newCap < required) newCap *= 2;
            byte[] next = new byte[newCap];
            for (int i = 0; i < _length; i++) next[i] = _buffer[i];
            _buffer = next;
            _capacity = newCap;
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            EnsureNotClosed();
            if (!_writable) throw new NotSupportedException("Memory stream is not writable.");
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (offset < 0 || count < 0 || offset + count > buffer.Length) throw new ArgumentOutOfRangeException("count");
            int end = _position + count;
            if (end > _length)
            {
                EnsureCapacity(end);
                if (_position > _length)
                {
                    for (int i = _length; i < _position; i++) _buffer[i] = 0;
                }
                _length = end;
            }
            for (int i = 0; i < count; i++) _buffer[_position + i] = buffer[offset + i];
            _position = end;
        }

        public override void WriteByte(byte value)
        {
            EnsureNotClosed();
            if (!_writable) throw new NotSupportedException("Memory stream is not writable.");
            int end = _position + 1;
            if (end > _length)
            {
                EnsureCapacity(end);
                if (_position > _length)
                {
                    for (int i = _length; i < _position; i++) _buffer[i] = 0;
                }
                _length = end;
            }
            _buffer[_position++] = value;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            EnsureNotClosed();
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
        {
            EnsureNotClosed();
            return _position < _length ? _buffer[_position++] : -1;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            EnsureNotClosed();
            long target = origin == SeekOrigin.Begin ? _origin + offset
                        : (origin == SeekOrigin.Current ? _position + offset : _length + offset);
            if (target < _origin) throw new IOException("Attempted to seek before beginning of stream.");
            _position = (int)target;
            return _position - _origin;
        }

        public override void SetLength(long value)
        {
            EnsureNotClosed();
            if (!_writable) throw new NotSupportedException("Memory stream is not writable.");
            if (value < 0) throw new ArgumentOutOfRangeException("value");
            int newLen = _origin + (int)value;
            EnsureCapacity(newLen);
            for (int i = _length; i < newLen; i++) _buffer[i] = 0;
            _length = newLen;
            if (_position > _length) _position = _length;
        }

        public override void Flush() { }

        public override int Read(Span<byte> buffer)
        {
            EnsureNotClosed();
            int avail = _length - _position;
            if (avail <= 0) return 0;
            int toRead = buffer.Length < avail ? buffer.Length : avail;
            for (int i = 0; i < toRead; i++) buffer[i] = _buffer[_position + i];
            _position += toRead;
            return toRead;
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            EnsureNotClosed();
            if (!_writable) throw new NotSupportedException("Memory stream is not writable.");
            int end = _position + buffer.Length;
            if (end > _length)
            {
                EnsureCapacity(end);
                if (_position > _length)
                {
                    for (int i = _length; i < _position; i++) _buffer[i] = 0;
                }
                _length = end;
            }
            for (int i = 0; i < buffer.Length; i++) _buffer[_position + i] = buffer[i];
            _position = end;
        }

        public override void CopyTo(Stream destination, int bufferSize)
        {
            EnsureNotClosed();
            if (destination == null) throw new ArgumentNullException("destination");
            int remaining = _length - _position;
            if (remaining > 0)
            {
                destination.Write(_buffer, _position, remaining);
                _position = _length;
            }
        }

        public byte[] GetBuffer()
        {
            if (!_exposable) throw new UnauthorizedAccessException("MemoryStream's internal buffer cannot be accessed.");
            return _buffer;
        }

        public virtual bool TryGetBuffer(out ArraySegment<byte> buffer)
        {
            if (!_exposable)
            {
                buffer = default;
                return false;
            }
            buffer = new ArraySegment<byte>(_buffer ?? Array.Empty<byte>(), _origin, _length - _origin);
            return true;
        }

        public byte[] ToArray()
        {
            int count = _length - _origin;
            if (count <= 0) return Array.Empty<byte>();
            byte[] res = new byte[count];
            for (int i = 0; i < count; i++) res[i] = _buffer[_origin + i];
            return res;
        }

        public void WriteTo(Stream stream)
        {
            EnsureNotClosed();
            if (stream == null) throw new ArgumentNullException("stream");
            stream.Write(_buffer, _origin, _length - _origin);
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
            base.Dispose();
        }
    }
}
