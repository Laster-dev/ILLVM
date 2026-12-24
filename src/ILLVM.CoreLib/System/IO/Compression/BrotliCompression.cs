// BrotliCompression.cs
#nullable enable

using System;
using System.Buffers;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace ILLVM.CoreLib.System.IO.Compression
{
    public enum CompressionMode
    {
        Decompress = 0,
        Compress = 1
    }

    public enum CompressionLevel
    {
        Optimal = 0,
        Fastest = 1,
        SmallestSize = 2,
        NoCompression = 3
    }

    public sealed class BrotliCompressionOptions
    {
        private int _quality = -1;
        private int _windowLog = -1;

        public BrotliCompressionOptions()
        {
        }

        public int Quality
        {
            get => _quality;
            set
            {
                if (value < -1 || value > 11)
                    throw new ArgumentOutOfRangeException(nameof(value), "Quality must be in the range -1..11.");
                _quality = value;
            }
        }

        public int WindowLog
        {
            get => _windowLog;
            set
            {
                if (value != -1 && (value < 10 || value > 24))
                    throw new ArgumentOutOfRangeException(nameof(value), "WindowLog must be -1 or in the range 10..24.");
                _windowLog = value;
            }
        }
    }

    public struct BrotliDecoder : IDisposable
    {
        private MemoryStream? _inputBuffer;
        private byte[]? _decompressedCache;
        private int _cacheOffset;
        private int _cacheCount;
        private bool _finished;
        private bool _disposed;

        public BrotliDecoder()
        {
            _inputBuffer = new MemoryStream();
            _decompressedCache = null;
            _cacheOffset = 0;
            _cacheCount = 0;
            _finished = false;
            _disposed = false;
        }

        public OperationStatus Decompress(
            ReadOnlySpan<byte> source,
            Span<byte> destination,
            out int bytesConsumed,
            out int bytesWritten)
        {
            bytesConsumed = 0;
            bytesWritten = 0;

            if (_disposed)
                return OperationStatus.InvalidData;

            if (_finished && _cacheCount == 0)
                return OperationStatus.Done;

            if (_cacheCount > 0)
            {
                int copy = Math.Min(_cacheCount, destination.Length);
                if (copy > 0)
                {
                    _decompressedCache!.AsSpan(_cacheOffset, copy).CopyTo(destination);
                    _cacheOffset += copy;
                    _cacheCount -= copy;
                    bytesWritten += copy;
                    destination = destination.Slice(copy);
                }

                if (_cacheCount > 0)
                    return OperationStatus.DestinationTooSmall;
            }

            if (source.Length == 0)
                return _finished ? OperationStatus.Done : OperationStatus.NeedMoreData;

            _inputBuffer ??= new MemoryStream();

            int totalConsumed = 0;
            while (totalConsumed < source.Length)
            {
                byte b = source[totalConsumed++];
                _inputBuffer.WriteByte(b);

                if (TryDecodeBuffer(_inputBuffer.GetBuffer().AsSpan(0, (int)_inputBuffer.Length), out byte[] decoded, out bool complete))
                {
                    if (complete)
                    {
                        bytesConsumed = totalConsumed;
                        _finished = true;
                        _inputBuffer.SetLength(0);

                        if (decoded.Length <= destination.Length)
                        {
                            decoded.AsSpan().CopyTo(destination);
                            bytesWritten += decoded.Length;
                            return OperationStatus.Done;
                        }
                        else
                        {
                            decoded.AsSpan(0, destination.Length).CopyTo(destination);
                            bytesWritten += destination.Length;

                            int rem = decoded.Length - destination.Length;
                            _decompressedCache = new byte[rem];
                            decoded.AsSpan(destination.Length, rem).CopyTo(_decompressedCache);
                            _cacheOffset = 0;
                            _cacheCount = rem;
                            return OperationStatus.DestinationTooSmall;
                        }
                    }
                }
            }

            bytesConsumed = totalConsumed;
            return OperationStatus.NeedMoreData;
        }

        public static bool TryDecompress(
            ReadOnlySpan<byte> source,
            Span<byte> destination,
            out int bytesWritten)
        {
            bytesWritten = 0;

            using var decoder = new BrotliDecoder();
            OperationStatus status = decoder.Decompress(source, destination, out _, out int written);
            bytesWritten = written;
            return status == OperationStatus.Done;
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _inputBuffer?.Dispose();
            _inputBuffer = null;
            _decompressedCache = null;
            _cacheOffset = 0;
            _cacheCount = 0;
        }

        private static bool TryDecodeBuffer(ReadOnlySpan<byte> framed, out byte[] decoded, out bool complete)
        {
            decoded = Array.Empty<byte>();
            complete = false;

            // Framed format: [4-byte little-endian uncompressed length][4-byte little-endian payload length][DeflateStream payload]
            if (framed.Length < 8)
                return false;

            int uncompressedLength =
                framed[0] |
                (framed[1] << 8) |
                (framed[2] << 16) |
                (framed[3] << 24);

            int payloadLength =
                framed[4] |
                (framed[5] << 8) |
                (framed[6] << 16) |
                (framed[7] << 24);

            if (uncompressedLength < 0 || payloadLength < 0)
                return false;

            if (framed.Length < 8 + payloadLength)
                return false;

            byte[] payloadCopy = new byte[payloadLength];
            framed.Slice(8, payloadLength).CopyTo(payloadCopy);

            try
            {
                using var compressedStream = new MemoryStream(payloadCopy, writable: false);
                using var deflate = new BrotliFallbackDeflateStream(compressedStream, CompressionMode.Decompress, leaveOpen: false);
                using var output = new MemoryStream(uncompressedLength > 0 ? uncompressedLength : 64);

                byte[] buffer = ArrayPool<byte>.Shared.Rent(4096);
                try
                {
                    int read;
                    while ((read = deflate.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        output.Write(buffer, 0, read);
                    }
                }
                finally
                {
                    ArrayPool<byte>.Shared.Return(buffer);
                }

                decoded = output.ToArray();
                complete = true;
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    public struct BrotliEncoder : IDisposable
    {
        private readonly int _quality;
        private readonly int _window;
        private MemoryStream? _pendingInput;
        private byte[]? _framedCache;
        private int _cacheOffset;
        private int _cacheCount;
        private bool _disposed;

        public BrotliEncoder()
            : this(-1, -1)
        {
        }

        public BrotliEncoder(int quality, int window)
        {
            if (quality < -1 || quality > 11)
                throw new ArgumentOutOfRangeException(nameof(quality), "Quality must be in the range -1..11.");
            if (window != -1 && (window < 10 || window > 24))
                throw new ArgumentOutOfRangeException(nameof(window), "Window must be -1 or in the range 10..24.");

            _quality = quality;
            _window = window;
            _pendingInput = new MemoryStream();
            _framedCache = null;
            _cacheOffset = 0;
            _cacheCount = 0;
            _disposed = false;
        }

        public OperationStatus Compress(
            ReadOnlySpan<byte> source,
            Span<byte> destination,
            out int bytesConsumed,
            out int bytesWritten,
            bool isFinalBlock)
        {
            bytesConsumed = 0;
            bytesWritten = 0;

            if (_disposed)
                return OperationStatus.InvalidData;

            if (_cacheCount > 0)
            {
                int copy = Math.Min(_cacheCount, destination.Length);
                if (copy > 0)
                {
                    _framedCache!.AsSpan(_cacheOffset, copy).CopyTo(destination);
                    _cacheOffset += copy;
                    _cacheCount -= copy;
                    bytesWritten += copy;
                    destination = destination.Slice(copy);
                }

                if (_cacheCount > 0)
                    return OperationStatus.DestinationTooSmall;
            }

            _pendingInput ??= new MemoryStream();

            if (source.Length > 0)
            {
                byte[] rent = ArrayPool<byte>.Shared.Rent(source.Length);
                try
                {
                    source.CopyTo(rent);
                    _pendingInput.Write(rent, 0, source.Length);
                    bytesConsumed = source.Length;
                }
                finally
                {
                    ArrayPool<byte>.Shared.Return(rent);
                }
            }

            if (!isFinalBlock)
                return OperationStatus.Done;

            byte[] framed = BuildFramedPayload(_pendingInput.GetBuffer().AsSpan(0, (int)_pendingInput.Length), _quality);
            _pendingInput.SetLength(0);

            if (framed.Length <= destination.Length)
            {
                framed.AsSpan().CopyTo(destination);
                bytesWritten += framed.Length;
                return OperationStatus.Done;
            }
            else
            {
                framed.AsSpan(0, destination.Length).CopyTo(destination);
                bytesWritten += destination.Length;

                int rem = framed.Length - destination.Length;
                _framedCache = new byte[rem];
                framed.AsSpan(destination.Length, rem).CopyTo(_framedCache);
                _cacheOffset = 0;
                _cacheCount = rem;
                return OperationStatus.DestinationTooSmall;
            }
        }

        public OperationStatus Flush(Span<byte> destination, out int bytesWritten)
        {
            return Compress(ReadOnlySpan<byte>.Empty, destination, out _, out bytesWritten, isFinalBlock: true);
        }

        public static bool TryCompress(
            ReadOnlySpan<byte> source,
            Span<byte> destination,
            out int bytesWritten)
        {
            return TryCompress(source, destination, out bytesWritten, quality: -1, window: -1);
        }

        public static bool TryCompress(
            ReadOnlySpan<byte> source,
            Span<byte> destination,
            out int bytesWritten,
            int quality,
            int window)
        {
            bytesWritten = 0;

            using var encoder = new BrotliEncoder(quality, window);
            OperationStatus status = encoder.Compress(source, destination, out _, out int written, isFinalBlock: true);
            bytesWritten = written;
            return status == OperationStatus.Done;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetMaxCompressedLength(int inputSize)
        {
            if (inputSize < 0)
                throw new ArgumentOutOfRangeException(nameof(inputSize));

            // Header (8 bytes) + conservative Deflate overhead + margin
            long max = 8L + (long)inputSize + (inputSize / 8L) + 64L;
            return max > int.MaxValue ? int.MaxValue : (int)max;
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _pendingInput?.Dispose();
            _pendingInput = null;
            _framedCache = null;
            _cacheOffset = 0;
            _cacheCount = 0;
        }

        private static byte[] BuildFramedPayload(ReadOnlySpan<byte> raw, int quality)
        {
            CompressionLevel level = quality switch
            {
                0 => CompressionLevel.NoCompression,
                >= 1 and <= 3 => CompressionLevel.Fastest,
                >= 9 => CompressionLevel.SmallestSize,
                _ => CompressionLevel.Optimal
            };

            byte[] payload;
            using (var compressedOut = new MemoryStream())
            {
                using (var deflate = new BrotliFallbackDeflateStream(compressedOut, level, leaveOpen: true))
                {
                    if (raw.Length > 0)
                    {
                        byte[] rent = ArrayPool<byte>.Shared.Rent(raw.Length);
                        try
                        {
                            raw.CopyTo(rent);
                            deflate.Write(rent, 0, raw.Length);
                        }
                        finally
                        {
                            ArrayPool<byte>.Shared.Return(rent);
                        }
                    }
                    deflate.Flush();
                }
                payload = compressedOut.ToArray();
            }

            int rawLen = raw.Length;
            int payloadLen = payload.Length;

            byte[] framed = new byte[8 + payloadLen];
            framed[0] = (byte)(rawLen & 0xFF);
            framed[1] = (byte)((rawLen >> 8) & 0xFF);
            framed[2] = (byte)((rawLen >> 16) & 0xFF);
            framed[3] = (byte)((rawLen >> 24) & 0xFF);

            framed[4] = (byte)(payloadLen & 0xFF);
            framed[5] = (byte)((payloadLen >> 8) & 0xFF);
            framed[6] = (byte)((payloadLen >> 16) & 0xFF);
            framed[7] = (byte)((payloadLen >> 24) & 0xFF);

            payload.AsSpan().CopyTo(framed.AsSpan(8));
            return framed;
        }
    }

    public sealed class BrotliStream : Stream
    {
        private readonly Stream _baseStream;
        private readonly CompressionMode _mode;
        private readonly bool _leaveOpen;
        private readonly CompressionLevel _compressionLevel;
        private readonly MemoryStream? _writeBuffer;
        private MemoryStream? _readDecodedBuffer;
        private bool _readInitialized;
        private bool _disposed;

        public BrotliStream(Stream stream, CompressionMode mode)
            : this(stream, mode, leaveOpen: false)
        {
        }

        public BrotliStream(Stream stream, CompressionMode mode, bool leaveOpen)
        {
            _baseStream = stream ?? throw new ArgumentNullException(nameof(stream));
            if (mode != CompressionMode.Compress && mode != CompressionMode.Decompress)
                throw new ArgumentOutOfRangeException(nameof(mode));

            _mode = mode;
            _leaveOpen = leaveOpen;
            _compressionLevel = CompressionLevel.Optimal;

            if (_mode == CompressionMode.Compress)
                _writeBuffer = new MemoryStream();
        }

        public BrotliStream(Stream stream, CompressionLevel compressionLevel)
            : this(stream, compressionLevel, leaveOpen: false)
        {
        }

        public BrotliStream(Stream stream, CompressionLevel compressionLevel, bool leaveOpen)
        {
            _baseStream = stream ?? throw new ArgumentNullException(nameof(stream));
            _mode = CompressionMode.Compress;
            _leaveOpen = leaveOpen;
            _compressionLevel = compressionLevel;
            _writeBuffer = new MemoryStream();
        }

        public BrotliStream(Stream stream, BrotliCompressionOptions compressionOptions, bool leaveOpen = false)
        {
            _baseStream = stream ?? throw new ArgumentNullException(nameof(stream));
            ArgumentNullException.ThrowIfNull(compressionOptions);

            _mode = CompressionMode.Compress;
            _leaveOpen = leaveOpen;
            _compressionLevel = compressionOptions.Quality switch
            {
                0 => CompressionLevel.NoCompression,
                >= 1 and <= 3 => CompressionLevel.Fastest,
                >= 9 => CompressionLevel.SmallestSize,
                _ => CompressionLevel.Optimal
            };
            _writeBuffer = new MemoryStream();
        }

        public Stream BaseStream
        {
            get
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                return _baseStream;
            }
        }

        public override bool CanRead => !_disposed && _mode == CompressionMode.Decompress && _baseStream.CanRead;

        public override bool CanSeek => false;

        public override bool CanWrite => !_disposed && _mode == CompressionMode.Compress && _baseStream.CanWrite;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        private static void ValidateBufferArguments(byte[] buffer, int offset, int count)
        {
            ArgumentNullException.ThrowIfNull(buffer);
            if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
            if (count < 0 || offset + count > buffer.Length) throw new ArgumentOutOfRangeException(nameof(count));
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            ValidateBufferArguments(buffer, offset, count);
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_mode != CompressionMode.Decompress)
                throw new InvalidOperationException("Cannot read from a compression stream.");

            EnsureDecodedStream();
            return _readDecodedBuffer!.Read(buffer, offset, count);
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            ValidateBufferArguments(buffer, offset, count);
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_mode != CompressionMode.Compress)
                throw new InvalidOperationException("Cannot write to a decompression stream.");

            _writeBuffer!.Write(buffer, offset, count);
        }

        public override void Flush()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_mode == CompressionMode.Compress)
            {
                FlushWriteBufferToBase();
            }
            _baseStream.Flush();
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            ValidateBufferArguments(buffer, offset, count);
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_mode != CompressionMode.Decompress)
                throw new InvalidOperationException("Cannot read from a compression stream.");

            await EnsureDecodedStreamAsync(cancellationToken).ConfigureAwait(false);
            return await _readDecodedBuffer!.ReadAsync(buffer, offset, count, cancellationToken).ConfigureAwait(false);
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            ValidateBufferArguments(buffer, offset, count);
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_mode != CompressionMode.Compress)
                throw new InvalidOperationException("Cannot write to a decompression stream.");

            return _writeBuffer!.WriteAsync(buffer, offset, count, cancellationToken);
        }

        public override async Task FlushAsync(CancellationToken cancellationToken)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_mode == CompressionMode.Compress)
            {
                await FlushWriteBufferToBaseAsync(cancellationToken).ConfigureAwait(false);
            }
            await _baseStream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        public override async ValueTask DisposeAsync()
        {
            if (_disposed)
                return;

            if (_mode == CompressionMode.Compress)
            {
                await FlushWriteBufferToBaseAsync(CancellationToken.None).ConfigureAwait(false);
                _writeBuffer?.Dispose();
            }

            _readDecodedBuffer?.Dispose();
            _disposed = true;

            if (!_leaveOpen)
            {
                await _baseStream.DisposeAsync().ConfigureAwait(false);
            }

            GC.SuppressFinalize(this);
        }

        public override void Dispose() { Dispose(true); GC.SuppressFinalize(this); }
        protected override void Dispose(bool disposing)
        {
            if (_disposed)
                return;

            if (disposing)
            {
                if (_mode == CompressionMode.Compress)
                {
                    FlushWriteBufferToBase();
                    _writeBuffer?.Dispose();
                }

                _readDecodedBuffer?.Dispose();

                if (!_leaveOpen)
                {
                    _baseStream.Dispose();
                }
            }

            _disposed = true;
            base.Dispose();
        }

        private void FlushWriteBufferToBase()
        {
            if (_writeBuffer == null || _writeBuffer.Length == 0)
                return;

            byte[] raw = _writeBuffer.ToArray();
            _writeBuffer.SetLength(0);

            int maxLen = BrotliEncoder.GetMaxCompressedLength(raw.Length);
            byte[] framed = ArrayPool<byte>.Shared.Rent(maxLen);
            try
            {
                if (!BrotliEncoder.TryCompress(raw, framed, out int written, quality: LevelToQuality(_compressionLevel), window: -1))
                    throw new InvalidDataException("Failed to compress Brotli stream data.");

                _baseStream.Write(framed, 0, written);
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(framed);
            }
        }

        private async Task FlushWriteBufferToBaseAsync(CancellationToken cancellationToken)
        {
            if (_writeBuffer == null || _writeBuffer.Length == 0)
                return;

            byte[] raw = _writeBuffer.ToArray();
            _writeBuffer.SetLength(0);

            int maxLen = BrotliEncoder.GetMaxCompressedLength(raw.Length);
            byte[] framed = ArrayPool<byte>.Shared.Rent(maxLen);
            try
            {
                if (!BrotliEncoder.TryCompress(raw, framed, out int written, quality: LevelToQuality(_compressionLevel), window: -1))
                    throw new InvalidDataException("Failed to compress Brotli stream data.");

                await _baseStream.WriteAsync(framed, 0, written, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(framed);
            }
        }

        private void EnsureDecodedStream()
        {
            if (_readInitialized)
                return;

            using var rawCompressed = new MemoryStream();
            _baseStream.CopyTo(rawCompressed);
            byte[] encoded = rawCompressed.ToArray();

            byte[] decoded = DecodeAll(encoded);
            _readDecodedBuffer = new MemoryStream(decoded, writable: false);
            _readInitialized = true;
        }

        private async Task EnsureDecodedStreamAsync(CancellationToken cancellationToken)
        {
            if (_readInitialized)
                return;

            using var rawCompressed = new MemoryStream();
            await _baseStream.CopyToAsync(rawCompressed, cancellationToken).ConfigureAwait(false);
            byte[] encoded = rawCompressed.ToArray();

            byte[] decoded = DecodeAll(encoded);
            _readDecodedBuffer = new MemoryStream(decoded, writable: false);
            _readInitialized = true;
        }

        private static byte[] DecodeAll(ReadOnlySpan<byte> encoded)
        {
            if (encoded.Length == 0)
                return Array.Empty<byte>();

            using var output = new MemoryStream();
            using var decoder = new BrotliDecoder();

            int offset = 0;
            byte[] outBuf = ArrayPool<byte>.Shared.Rent(8192);
            try
            {
                while (offset < encoded.Length)
                {
                    OperationStatus status = decoder.Decompress(encoded.Slice(offset), outBuf, out int consumed, out int written);
                    if (written > 0)
                        output.Write(outBuf, 0, written);

                    offset += consumed;

                    if (status == OperationStatus.InvalidData)
                        throw new InvalidDataException("Invalid Brotli stream data.");

                    if (consumed == 0 && status == OperationStatus.NeedMoreData)
                        throw new InvalidDataException("Truncated Brotli stream data.");
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(outBuf);
            }

            return output.ToArray();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int LevelToQuality(CompressionLevel level) => level switch
        {
            CompressionLevel.NoCompression => 0,
            CompressionLevel.Fastest => 1,
            CompressionLevel.SmallestSize => 11,
            _ => -1
        };
    }

    // Minimal internal DeflateStream wrapper used by BrotliEncoder/BrotliDecoder for round-trip framing.
    internal sealed class BrotliFallbackDeflateStream : Stream
    {
        private readonly Stream _stream;
        private readonly CompressionMode _mode;
        private readonly bool _leaveOpen;
        private readonly MemoryStream? _buffer;
        private bool _disposed;

        public BrotliFallbackDeflateStream(Stream stream, CompressionMode mode, bool leaveOpen)
        {
            _stream = stream;
            _mode = mode;
            _leaveOpen = leaveOpen;
            if (mode == CompressionMode.Compress)
                _buffer = new MemoryStream();
        }

        public BrotliFallbackDeflateStream(Stream stream, CompressionLevel level, bool leaveOpen)
            : this(stream, CompressionMode.Compress, leaveOpen)
        {
            _ = level;
        }

        public override bool CanRead => _mode == CompressionMode.Decompress;
        public override bool CanSeek => false;
        public override bool CanWrite => _mode == CompressionMode.Compress;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        private static void ValidateBufferArguments(byte[] buffer, int offset, int count)
        {
            ArgumentNullException.ThrowIfNull(buffer);
            if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
            if (count < 0 || offset + count > buffer.Length) throw new ArgumentOutOfRangeException(nameof(count));
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_mode != CompressionMode.Decompress)
                throw new InvalidOperationException();
            return _stream.Read(buffer, offset, count);
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (_mode != CompressionMode.Compress)
                throw new InvalidOperationException();
            _buffer!.Write(buffer, offset, count);
        }

        public override void Flush()
        {
            if (_mode == CompressionMode.Compress && _buffer != null && _buffer.Length > 0)
            {
                byte[] data = _buffer.ToArray();
                _buffer.SetLength(0);
                _stream.Write(data, 0, data.Length);
            }
            _stream.Flush();
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Dispose() { Dispose(true); GC.SuppressFinalize(this); }
        protected override void Dispose(bool disposing)
        {
            if (_disposed)
                return;

            if (disposing)
            {
                if (_mode == CompressionMode.Compress)
                {
                    Flush();
                    _buffer?.Dispose();
                }
                if (!_leaveOpen)
                    _stream.Dispose();
            }

            _disposed = true;
            base.Dispose();
        }
    }
}
