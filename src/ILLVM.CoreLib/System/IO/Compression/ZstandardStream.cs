// ZstandardStream.cs
#nullable enable

using System.Buffers;
using System.Threading;
using System.Threading.Tasks;

namespace System.IO.Compression
{
    /// <summary>
    /// Zstandard compression stream built on the self-contained <see cref="ZstandardEncoder"/> /
    /// <see cref="ZstandardDecoder"/> codec (no native zstd dependency).
    /// </summary>
    public sealed class ZstandardStream : Stream
    {
        private readonly Stream _baseStream;
        private readonly CompressionMode _mode;
        private readonly bool _leaveOpen;
        private readonly ZstandardEncoder _encoder;
        private readonly ZstandardDecoder _decoder;
        private readonly MemoryStream? _writeBuffer;
        private byte[]? _readData;
        private int _readPos;
        private bool _flushed;
        private bool _disposed;

        public ZstandardStream(Stream stream, CompressionMode mode)
            : this(stream, mode, leaveOpen: false)
        {
        }

        public ZstandardStream(Stream stream, CompressionMode mode, bool leaveOpen)
            : this(stream, mode, dictionary: null, leaveOpen)
        {
        }

        public ZstandardStream(Stream stream, CompressionMode mode, ZstandardDictionary? dictionary, bool leaveOpen)
        {
            if (stream is null) throw new ArgumentNullException(nameof(stream));
            if (mode == CompressionMode.Compress)
            {
                _mode = ModeType(CompressionMode.Compress);
                _encoder = dictionary is null ? new ZstandardEncoder() : new ZstandardEncoder(dictionary);
                _writeBuffer = new MemoryStream();
            }
            else if (mode == CompressionMode.Decompress)
            {
                _mode = ModeType(CompressionMode.Decompress);
                _decoder = dictionary is null ? new ZstandardDecoder() : new ZstandardDecoder(dictionary);
            }
            else
            {
                throw new ArgumentOutOfRangeException(nameof(mode));
            }
            _baseStream = stream;
            _leaveOpen = leaveOpen;
        }

        public ZstandardStream(Stream stream, CompressionLevel compressionLevel)
            : this(stream, compressionLevel, leaveOpen: false)
        {
        }

        public ZstandardStream(Stream stream, CompressionLevel compressionLevel, bool leaveOpen)
        {
            if (stream is null) throw new ArgumentNullException(nameof(stream));
            _baseStream = stream;
            _mode = ModeType(CompressionMode.Compress);
            _leaveOpen = leaveOpen;
            var options = new ZstandardCompressionOptions { Quality = QualityFromLevel(compressionLevel) };
            _encoder = new ZstandardEncoder(options);
            _writeBuffer = new MemoryStream();
        }

        public ZstandardStream(Stream stream, ZstandardCompressionOptions compressionOptions, bool leaveOpen = false)
        {
            if (stream is null) throw new ArgumentNullException(nameof(stream));
            if (compressionOptions is null) throw new ArgumentNullException(nameof(compressionOptions));
            _baseStream = stream;
            _mode = ModeType(CompressionMode.Compress);
            _leaveOpen = leaveOpen;
            _encoder = new ZstandardEncoder(compressionOptions);
            _writeBuffer = new MemoryStream();
        }

        public ZstandardStream(Stream stream, ZstandardDecompressionOptions decompressionOptions, bool leaveOpen = false)
        {
            if (stream is null) throw new ArgumentNullException(nameof(stream));
            if (decompressionOptions is null) throw new ArgumentNullException(nameof(decompressionOptions));
            _baseStream = stream;
            _mode = ModeType(CompressionMode.Decompress);
            _leaveOpen = leaveOpen;
            _decoder = new ZstandardDecoder(decompressionOptions);
        }

        public ZstandardStream(Stream stream, ZstandardEncoder encoder, bool leaveOpen = false)
        {
            if (stream is null) throw new ArgumentNullException(nameof(stream));
            _baseStream = stream;
            _mode = ModeType(CompressionMode.Compress);
            _leaveOpen = leaveOpen;
            _encoder = encoder;
            _writeBuffer = new MemoryStream();
        }

        public ZstandardStream(Stream stream, ZstandardDecoder decoder, bool leaveOpen = false)
        {
            if (stream is null) throw new ArgumentNullException(nameof(stream));
            _baseStream = stream;
            _mode = ModeType(CompressionMode.Decompress);
            _leaveOpen = leaveOpen;
            _decoder = decoder;
        }

        public Stream BaseStream => _baseStream;

        public override bool CanRead => !_disposed && _mode == ModeType(CompressionMode.Decompress) && _baseStream.CanRead;

        public override bool CanWrite => !_disposed && _mode == ModeType(CompressionMode.Compress) && _baseStream.CanWrite;

        public override bool CanSeek => false;

        public override long Length => throw new NotSupportedException("ZstandardStream does not support Length.");

        public override long Position
        {
            get => throw new NotSupportedException("ZstandardStream does not support Position.");
            set => throw new NotSupportedException("ZstandardStream does not support Position.");
        }

        public void SetSourceLength(long sourceSize)
        {
            ThrowIfDisposed();
            if (_mode != ModeType(CompressionMode.Compress))
                throw new InvalidOperationException("SetSourceLength is only valid on a compress stream.");
            _encoder.SetSourceLength(sourceSize);
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException("ZstandardStream does not support Seek.");

        public override void SetLength(long value) => throw new NotSupportedException("ZstandardStream does not support SetLength.");

        public override void Write(byte[] buffer, int offset, int count)
        {
            ThrowIfDisposed();
            if (buffer is null) throw new ArgumentNullException(nameof(buffer));
            if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (offset > buffer.Length || count > buffer.Length - offset)
                throw new ArgumentException("Offset and length were out of bounds for the array.");
            if (_mode != ModeType(CompressionMode.Compress))
                throw new InvalidOperationException("Cannot write to a decompression stream.");
            _writeBuffer!.Write(buffer, offset, count);
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            if (buffer.IsEmpty) return;
            Write(buffer.ToArray(), 0, buffer.Length);
        }

        public override void WriteByte(byte value)
        {
            ThrowIfDisposed();
            if (_mode != ModeType(CompressionMode.Compress))
                throw new InvalidOperationException("Cannot write to a decompression stream.");
            _writeBuffer!.WriteByte(value);
        }

        public override void Flush()
        {
            ThrowIfDisposed();
            if (_mode == ModeType(CompressionMode.Compress))
            {
                FlushCompressedBuffer();
            }
            _baseStream.Flush();
        }

        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            Flush();
            return Task.CompletedTask;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            ThrowIfDisposed();
            if (buffer is null) throw new ArgumentNullException(nameof(buffer));
            if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (offset > buffer.Length || count > buffer.Length - offset)
                throw new ArgumentException("Offset and length were out of bounds for the array.");
            if (_mode != ModeType(CompressionMode.Decompress))
                throw new InvalidOperationException("Cannot read from a compression stream.");
            if (count == 0) return 0;

            EnsureDecompressed();
            int available = _readData!.Length - _readPos;
            int toCopy = count < available ? count : available;
            Buffer.BlockCopy(_readData, _readPos, buffer, offset, toCopy);
            _readPos += toCopy;
            return toCopy;
        }

        public override int Read(Span<byte> buffer)
        {
            if (buffer.IsEmpty) return 0;
            byte[] tmp = new byte[buffer.Length];
            int n = Read(tmp, 0, tmp.Length);
            for (int i = 0; i < n; i++) buffer[i] = tmp[i];
            return n;
        }

        public override int ReadByte()
        {
            byte[] one = new byte[1];
            return Read(one, 0, 1) == 1 ? one[0] : -1;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<int>(cancellationToken);
            return Task.FromResult(Read(buffer, offset, count));
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<int>(cancellationToken);
            if (buffer.IsEmpty) return new ValueTask<int>(0);
            byte[] tmp = new byte[buffer.Length];
            int n = Read(tmp, 0, tmp.Length);
            for (int i = 0; i < n; i++) buffer.Span[i] = tmp[i];
            return new ValueTask<int>(n);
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
            if (buffer.IsEmpty) return ValueTask.CompletedTask;
            byte[] tmp = buffer.ToArray();
            Write(tmp, 0, tmp.Length);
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
                if (_mode == ModeType(CompressionMode.Compress) && _writeBuffer is not null)
                {
                    FlushCompressedBuffer();
                    _baseStream.Flush();
                }
            }
            finally
            {
                _disposed = true;
                _writeBuffer?.Dispose();
                _encoder.Dispose();
                _decoder.Dispose();
                if (!_leaveOpen)
                {
                    _baseStream.Dispose();
                }
                base.Dispose();
            }
        }

        private void FlushCompressedBuffer()
        {
            if (_writeBuffer is null || _flushed) return;
            _flushed = true;
            byte[] raw = _writeBuffer.ToArray();
            int max = ZstandardEncoder.GetMaxCompressedLength(raw.Length);
            byte[] compressed = new byte[max];
            if (!_encoder.TryCompressWithOptions(raw, compressed, out int written))
            {
                throw new InvalidDataException("Zstandard compression failed.");
            }
            if (written > 0)
            {
                _baseStream.Write(compressed, 0, written);
            }
            _writeBuffer.SetLength(0);
        }

        private void EnsureDecompressed()
        {
            if (_readData is not null) return;
            using var ms = new MemoryStream();
            byte[] buf = new byte[4096];
            int n;
            while ((n = _baseStream.Read(buf, 0, buf.Length)) > 0)
            {
                ms.Write(buf, 0, n);
            }
            byte[] compressed = ms.ToArray();
            if (compressed.Length == 0)
            {
                _readData = Array.Empty<byte>();
                return;
            }

            int capacity = 4096;
            while (true)
            {
                byte[] output = new byte[capacity];
                OperationStatus status = _decoder.Decompress(compressed, output, out _, out int written);
                if (status == OperationStatus.Done)
                {
                    byte[] result = new byte[written];
                    Buffer.BlockCopy(output, 0, result, 0, written);
                    _readData = result;
                    return;
                }
                if (status == OperationStatus.DestinationTooSmall)
                {
                    if (capacity >= 256 * 1024 * 1024)
                        throw new InvalidDataException("Zstandard decompressed data exceeds the maximum buffer size.");
                    capacity *= 2;
                    continue;
                }
                throw new InvalidDataException("Zstandard decompression failed with status: " + status.ToString());
            }
        }

        private static int QualityFromLevel(CompressionLevel level)
        {
            switch (level)
            {
                case CompressionLevel.NoCompression: return 1;
                case CompressionLevel.Fastest: return 1;
                case CompressionLevel.SmallestSize: return 19;
                default: return ZstandardCompressionOptions.DefaultQuality;
            }
        }

        private static CompressionMode ModeType(CompressionMode mode) => mode;

        private void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException("ZstandardStream");
        }
    }
}
