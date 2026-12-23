#nullable enable

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace System.IO
{
    /// <summary>提供对非托管内存块进行读写的流，与 .NET 11 <see cref="UnmanagedMemoryStream"/> 对齐。</summary>
    public unsafe class UnmanagedMemoryStream : Stream
    {
        private SafeBuffer? _buffer;
        private byte* _mem;
        private long _length;
        private long _capacity;
        private long _position;
        private FileAccess _access;
        private bool _isOpen;
        private bool _bufferAcquired;

        protected UnmanagedMemoryStream()
        {
            _mem = null;
            _isOpen = false;
        }

        public UnmanagedMemoryStream(byte* pointer, long length)
            : this(pointer, length, length, FileAccess.Read)
        {
        }

        public UnmanagedMemoryStream(byte* pointer, long length, long capacity, FileAccess access)
        {
            if (pointer == null) throw new ArgumentNullException(nameof(pointer));
            if (length < 0) throw new ArgumentOutOfRangeException(nameof(length));
            if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            if (length > capacity) throw new ArgumentOutOfRangeException(nameof(length));
            if (access < FileAccess.Read || access > FileAccess.ReadWrite) throw new ArgumentOutOfRangeException(nameof(access));

            _mem = pointer;
            _length = length;
            _capacity = capacity;
            _position = 0;
            _access = access;
            _isOpen = true;
        }

        public UnmanagedMemoryStream(SafeBuffer buffer, long offset, long length)
            : this(buffer, offset, length, FileAccess.Read)
        {
        }

        public UnmanagedMemoryStream(SafeBuffer buffer, long offset, long length, FileAccess access)
        {
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));
            if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
            if (length < 0) throw new ArgumentOutOfRangeException(nameof(length));
            if (access < FileAccess.Read || access > FileAccess.ReadWrite) throw new ArgumentOutOfRangeException(nameof(access));
            if ((ulong)offset + (ulong)length > buffer.ByteLength)
                throw new ArgumentException("Offset and length were out of bounds for the SafeBuffer.");

            byte* ptr = null;
            buffer.AcquirePointer(ref ptr);
            if (ptr == null)
                throw new ArgumentException("SafeBuffer pointer could not be acquired.");

            _buffer = buffer;
            _bufferAcquired = true;
            _mem = ptr + offset;
            _length = length;
            _capacity = length;
            _position = 0;
            _access = access;
            _isOpen = true;
        }

        public override bool CanRead => _isOpen && (_access & FileAccess.Read) != 0;
        public override bool CanSeek => _isOpen;
        public override bool CanWrite => _isOpen && (_access & FileAccess.Write) != 0;
        public long Capacity => _capacity;

        public override long Length
        {
            get
            {
                EnsureOpen();
                return Volatile.Read(ref _length);
            }
        }

        public override long Position
        {
            get
            {
                EnsureOpen();
                return Volatile.Read(ref _position);
            }
            set
            {
                EnsureOpen();
                if (value < 0) throw new ArgumentOutOfRangeException(nameof(value));
                Volatile.Write(ref _position, value);
            }
        }

        public byte* PositionPointer
        {
            get
            {
                EnsureOpen();
                long pos = Volatile.Read(ref _position);
                if (pos > _capacity) throw new IndexOutOfRangeException("UnmanagedMemoryStream position is beyond capacity.");
                return _mem + pos;
            }
            set
            {
                EnsureOpen();
                if (value < _mem) throw new IOException("Pointer cannot be before the start of the stream.");
                long newPos = value - _mem;
                if (newPos < 0) throw new ArgumentOutOfRangeException(nameof(value));
                Volatile.Write(ref _position, newPos);
            }
        }

        public override void Dispose()
        {
            if (_isOpen)
            {
                _isOpen = false;
                if (_buffer != null && _bufferAcquired)
                {
                    _buffer.ReleasePointer();
                    _bufferAcquired = false;
                }
                _buffer = null;
                _mem = null;
                _length = 0;
                _capacity = 0;
                _position = 0;
            }
            base.Dispose();
        }

        public override void Flush() => EnsureOpen();

        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            try { Flush(); return Task.CompletedTask; }
            catch (Exception ex) { return Task.FromException(ex); }
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));
            if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (buffer.Length - offset < count) throw new ArgumentException("Offset and length were out of bounds for the array.");
            return Read(new Span<byte>(buffer, offset, count));
        }

        public override int Read(Span<byte> buffer)
        {
            EnsureOpen();
            if (!CanRead) throw new NotSupportedException("Stream does not support reading.");

            long pos = Volatile.Read(ref _position);
            long len = Volatile.Read(ref _length);
            long remaining = len - pos;
            if (remaining <= 0 || buffer.Length == 0) return 0;

            int toRead = remaining < buffer.Length ? (int)remaining : buffer.Length;
            fixed (byte* dst = &MemoryMarshal.GetReference(buffer))
            {
                Buffer.MemoryCopy(_mem + pos, dst, toRead, toRead);
            }

            Volatile.Write(ref _position, pos + toRead);
            return toRead;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<int>(cancellationToken);
            try { return Task.FromResult(Read(buffer, offset, count)); }
            catch (Exception ex) { return Task.FromException<int>(ex); }
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<int>(cancellationToken);
            try { return new ValueTask<int>(Read(buffer.Span)); }
            catch (Exception ex) { return new ValueTask<int>(Task.FromException<int>(ex)); }
        }

        public override int ReadByte()
        {
            EnsureOpen();
            if (!CanRead) throw new NotSupportedException("Stream does not support reading.");

            long pos = Volatile.Read(ref _position);
            long len = Volatile.Read(ref _length);
            if (pos >= len) return -1;

            byte value = *(_mem + pos);
            Volatile.Write(ref _position, pos + 1);
            return value;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            EnsureOpen();
            long target = origin switch
            {
                SeekOrigin.Begin => offset,
                SeekOrigin.Current => Volatile.Read(ref _position) + offset,
                SeekOrigin.End => Volatile.Read(ref _length) + offset,
                _ => throw new ArgumentException("Invalid seek origin.", nameof(origin))
            };
            if (target < 0) throw new IOException("An attempt was made to move the position before the beginning of the stream.");
            Volatile.Write(ref _position, target);
            return target;
        }

        public override void SetLength(long value)
        {
            if (value < 0) throw new ArgumentOutOfRangeException(nameof(value));
            if (_buffer != null) throw new NotSupportedException("Cannot set length on a SafeBuffer-backed UnmanagedMemoryStream.");
            EnsureOpen();
            if (!CanWrite) throw new NotSupportedException("Stream does not support writing.");
            if (value > _capacity) throw new IOException("Unable to expand length of UnmanagedMemoryStream beyond capacity.");

            long oldLength = Volatile.Read(ref _length);
            if (value > oldLength)
            {
                long clearCount = value - oldLength;
                byte* dst = _mem + oldLength;
                for (long i = 0; i < clearCount; i++) dst[i] = 0;
            }

            Volatile.Write(ref _length, value);
            if (Volatile.Read(ref _position) > value) Volatile.Write(ref _position, value);
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));
            if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (buffer.Length - offset < count) throw new ArgumentException("Offset and length were out of bounds for the array.");
            Write(new ReadOnlySpan<byte>(buffer, offset, count));
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            EnsureOpen();
            if (!CanWrite) throw new NotSupportedException("Stream does not support writing.");
            if (buffer.Length == 0) return;

            long pos = Volatile.Read(ref _position);
            long len = Volatile.Read(ref _length);
            if (_capacity - pos < buffer.Length)
                throw new NotSupportedException("Unable to expand capacity of UnmanagedMemoryStream.");

            fixed (byte* src = &MemoryMarshal.GetReference(buffer))
            {
                Buffer.MemoryCopy(src, _mem + pos, _capacity - pos, buffer.Length);
            }

            long newPos = pos + buffer.Length;
            Volatile.Write(ref _position, newPos);
            if (newPos > len) Volatile.Write(ref _length, newPos);
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            try { Write(buffer, offset, count); return Task.CompletedTask; }
            catch (Exception ex) { return Task.FromException(ex); }
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled(cancellationToken);
            try { Write(buffer.Span); return default; }
            catch (Exception ex) { return new ValueTask(Task.FromException(ex)); }
        }

        public override void WriteByte(byte value)
        {
            EnsureOpen();
            if (!CanWrite) throw new NotSupportedException("Stream does not support writing.");

            long pos = Volatile.Read(ref _position);
            long len = Volatile.Read(ref _length);
            if (pos >= _capacity) throw new NotSupportedException("Unable to expand capacity of UnmanagedMemoryStream.");

            *(_mem + pos) = value;
            long newPos = pos + 1;
            Volatile.Write(ref _position, newPos);
            if (newPos > len) Volatile.Write(ref _length, newPos);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void EnsureOpen()
        {
            if (!_isOpen) throw new ObjectDisposedException(null, "Cannot access a closed UnmanagedMemoryStream.");
        }
    }
}
