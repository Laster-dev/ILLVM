// CompressionCodecs.cs
#nullable enable

using System;
using System.Buffers;
using System.IO;

namespace System.IO.Compression
{
    public struct DeflateDecoder : IDisposable
    {
        private CodecDecoderState _state;

        public DeflateDecoder()
        {
            _state = new CodecDecoderState(CodecKind.Deflate);
        }

        public OperationStatus Decompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesConsumed, out int bytesWritten)
        {
            _state ??= new CodecDecoderState(CodecKind.Deflate);
            return _state.Decompress(source, destination, out bytesConsumed, out bytesWritten);
        }

        public static bool TryDecompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            using var decoder = new DeflateDecoder();
            OperationStatus status = decoder.Decompress(source, destination, out _, out bytesWritten);
            return status == OperationStatus.Done;
        }

        public void Dispose()
        {
            _state?.Dispose();
        }

        public void Reset()
        {
            _state?.Reset();
        }
    }

    public struct GZipDecoder : IDisposable
    {
        private CodecDecoderState _state;

        public GZipDecoder()
        {
            _state = new CodecDecoderState(CodecKind.GZip);
        }

        public OperationStatus Decompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesConsumed, out int bytesWritten)
        {
            _state ??= new CodecDecoderState(CodecKind.GZip);
            return _state.Decompress(source, destination, out bytesConsumed, out bytesWritten);
        }

        public static bool TryDecompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            using var decoder = new GZipDecoder();
            OperationStatus status = decoder.Decompress(source, destination, out _, out bytesWritten);
            return status == OperationStatus.Done;
        }

        public void Dispose()
        {
            _state?.Dispose();
        }

        public void Reset()
        {
            _state?.Reset();
        }
    }

    public struct ZLibDecoder : IDisposable
    {
        private CodecDecoderState _state;

        public ZLibDecoder()
        {
            _state = new CodecDecoderState(CodecKind.ZLib);
        }

        public OperationStatus Decompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesConsumed, out int bytesWritten)
        {
            _state ??= new CodecDecoderState(CodecKind.ZLib);
            return _state.Decompress(source, destination, out bytesConsumed, out bytesWritten);
        }

        public static bool TryDecompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            using var decoder = new ZLibDecoder();
            OperationStatus status = decoder.Decompress(source, destination, out _, out bytesWritten);
            return status == OperationStatus.Done;
        }

        public void Dispose()
        {
            _state?.Dispose();
        }

        public void Reset()
        {
            _state?.Reset();
        }
    }

    public struct DeflateEncoder : IDisposable
    {
        private CodecEncoderState _state;

        public DeflateEncoder()
        {
            _state = new CodecEncoderState(CodecKind.Deflate, CompressionLevel.Optimal, windowLog: 15);
        }

        public DeflateEncoder(ZLibCompressionOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            _state = new CodecEncoderState(CodecKind.Deflate, CompressionCodecHelpers.QualityToLevel(options.CompressionLevel), windowLog: 15);
        }

        public DeflateEncoder(int quality)
        {
            CompressionCodecHelpers.ValidateQuality(quality);
            _state = new CodecEncoderState(CodecKind.Deflate, CompressionCodecHelpers.QualityToLevel(quality), windowLog: 15);
        }

        public DeflateEncoder(int quality, int windowLog)
        {
            CompressionCodecHelpers.ValidateQuality(quality);
            CompressionCodecHelpers.ValidateWindowLog(windowLog);
            _state = new CodecEncoderState(CodecKind.Deflate, CompressionCodecHelpers.QualityToLevel(quality), windowLog);
        }

        public OperationStatus Compress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesConsumed, out int bytesWritten, bool isFinalBlock)
        {
            _state ??= new CodecEncoderState(CodecKind.Deflate, CompressionLevel.Optimal, windowLog: 15);
            return _state.Compress(source, destination, out bytesConsumed, out bytesWritten, isFinalBlock);
        }

        public OperationStatus Flush(Span<byte> destination, out int bytesWritten)
        {
            _state ??= new CodecEncoderState(CodecKind.Deflate, CompressionLevel.Optimal, windowLog: 15);
            return _state.Flush(destination, out bytesWritten);
        }

        public static bool TryCompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            var encoder = new DeflateEncoder();
            try { return CompressionCodecHelpers.TryCompressSingleShot(ref encoder, source, destination, out bytesWritten); }
            finally { encoder.Dispose(); }
        }

        public static bool TryCompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten, int quality)
        {
            var encoder = new DeflateEncoder(quality);
            try { return CompressionCodecHelpers.TryCompressSingleShot(ref encoder, source, destination, out bytesWritten); }
            finally { encoder.Dispose(); }
        }

        public static bool TryCompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten, int quality, int windowLog)
        {
            var encoder = new DeflateEncoder(quality, windowLog);
            try { return CompressionCodecHelpers.TryCompressSingleShot(ref encoder, source, destination, out bytesWritten); }
            finally { encoder.Dispose(); }
        }

        public static long GetMaxCompressedLength(long inputLength)
        {
            return CompressionCodecHelpers.GetMaxCompressedLengthCore(inputLength, overheadBytes: 16);
        }

        public void Dispose()
        {
            _state?.Dispose();
        }

        public void Reset()
        {
            _state?.Reset();
        }
    }

    public struct GZipEncoder : IDisposable
    {
        private CodecEncoderState _state;

        public GZipEncoder()
        {
            _state = new CodecEncoderState(CodecKind.GZip, CompressionLevel.Optimal, windowLog: 15);
        }

        public GZipEncoder(ZLibCompressionOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            _state = new CodecEncoderState(CodecKind.GZip, CompressionCodecHelpers.QualityToLevel(options.CompressionLevel), windowLog: 15);
        }

        public GZipEncoder(int quality)
        {
            CompressionCodecHelpers.ValidateQuality(quality);
            _state = new CodecEncoderState(CodecKind.GZip, CompressionCodecHelpers.QualityToLevel(quality), windowLog: 15);
        }

        public GZipEncoder(int quality, int windowLog)
        {
            CompressionCodecHelpers.ValidateQuality(quality);
            CompressionCodecHelpers.ValidateWindowLog(windowLog);
            _state = new CodecEncoderState(CodecKind.GZip, CompressionCodecHelpers.QualityToLevel(quality), windowLog);
        }

        public OperationStatus Compress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesConsumed, out int bytesWritten, bool isFinalBlock)
        {
            _state ??= new CodecEncoderState(CodecKind.GZip, CompressionLevel.Optimal, windowLog: 15);
            return _state.Compress(source, destination, out bytesConsumed, out bytesWritten, isFinalBlock);
        }

        public OperationStatus Flush(Span<byte> destination, out int bytesWritten)
        {
            _state ??= new CodecEncoderState(CodecKind.GZip, CompressionLevel.Optimal, windowLog: 15);
            return _state.Flush(destination, out bytesWritten);
        }

        public static bool TryCompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            var encoder = new GZipEncoder();
            try { return CompressionCodecHelpers.TryCompressSingleShot(ref encoder, source, destination, out bytesWritten); }
            finally { encoder.Dispose(); }
        }

        public static bool TryCompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten, int quality)
        {
            var encoder = new GZipEncoder(quality);
            try { return CompressionCodecHelpers.TryCompressSingleShot(ref encoder, source, destination, out bytesWritten); }
            finally { encoder.Dispose(); }
        }

        public static bool TryCompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten, int quality, int windowLog)
        {
            var encoder = new GZipEncoder(quality, windowLog);
            try { return CompressionCodecHelpers.TryCompressSingleShot(ref encoder, source, destination, out bytesWritten); }
            finally { encoder.Dispose(); }
        }

        public static long GetMaxCompressedLength(long inputLength)
        {
            return CompressionCodecHelpers.GetMaxCompressedLengthCore(inputLength, overheadBytes: 32);
        }

        public void Dispose()
        {
            _state?.Dispose();
        }

        public void Reset()
        {
            _state?.Reset();
        }
    }

    public struct ZLibEncoder : IDisposable
    {
        private CodecEncoderState _state;

        public ZLibEncoder()
        {
            _state = new CodecEncoderState(CodecKind.ZLib, CompressionLevel.Optimal, windowLog: 15);
        }

        public ZLibEncoder(ZLibCompressionOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            _state = new CodecEncoderState(CodecKind.ZLib, CompressionCodecHelpers.QualityToLevel(options.CompressionLevel), windowLog: 15);
        }

        public ZLibEncoder(int quality)
        {
            CompressionCodecHelpers.ValidateQuality(quality);
            _state = new CodecEncoderState(CodecKind.ZLib, CompressionCodecHelpers.QualityToLevel(quality), windowLog: 15);
        }

        public ZLibEncoder(int quality, int windowLog)
        {
            CompressionCodecHelpers.ValidateQuality(quality);
            CompressionCodecHelpers.ValidateWindowLog(windowLog);
            _state = new CodecEncoderState(CodecKind.ZLib, CompressionCodecHelpers.QualityToLevel(quality), windowLog);
        }

        public OperationStatus Compress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesConsumed, out int bytesWritten, bool isFinalBlock)
        {
            _state ??= new CodecEncoderState(CodecKind.ZLib, CompressionLevel.Optimal, windowLog: 15);
            return _state.Compress(source, destination, out bytesConsumed, out bytesWritten, isFinalBlock);
        }

        public OperationStatus Flush(Span<byte> destination, out int bytesWritten)
        {
            _state ??= new CodecEncoderState(CodecKind.ZLib, CompressionLevel.Optimal, windowLog: 15);
            return _state.Flush(destination, out bytesWritten);
        }

        public static bool TryCompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            var encoder = new ZLibEncoder();
            try { return CompressionCodecHelpers.TryCompressSingleShot(ref encoder, source, destination, out bytesWritten); }
            finally { encoder.Dispose(); }
        }

        public static bool TryCompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten, int quality)
        {
            var encoder = new ZLibEncoder(quality);
            try { return CompressionCodecHelpers.TryCompressSingleShot(ref encoder, source, destination, out bytesWritten); }
            finally { encoder.Dispose(); }
        }

        public static bool TryCompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten, int quality, int windowLog)
        {
            var encoder = new ZLibEncoder(quality, windowLog);
            try { return CompressionCodecHelpers.TryCompressSingleShot(ref encoder, source, destination, out bytesWritten); }
            finally { encoder.Dispose(); }
        }

        public static long GetMaxCompressedLength(long inputLength)
        {
            return CompressionCodecHelpers.GetMaxCompressedLengthCore(inputLength, overheadBytes: 24);
        }

        public void Dispose()
        {
            _state?.Dispose();
        }

        public void Reset()
        {
            _state?.Reset();
        }
    }

    internal enum CodecKind
    {
        Deflate,
        GZip,
        ZLib,
    }

    internal static class CompressionCodecHelpers
    {
        internal static void ValidateQuality(int quality)
        {
            if (quality < -1 || quality > 9)
            {
                throw new ArgumentOutOfRangeException(nameof(quality), "Quality must be between -1 and 9.");
            }
        }

        internal static void ValidateWindowLog(int windowLog2)
        {
            if (windowLog2 < 8 || windowLog2 > 15)
            {
                throw new ArgumentOutOfRangeException("windowLog2", "WindowLog must be between 8 and 15.");
            }
        }

        internal static CompressionLevel QualityToLevel(int quality)
        {
            return quality switch
            {
                0 => CompressionLevel.NoCompression,
                1 or 2 or 3 => CompressionLevel.Fastest,
                >= 4 and <= 6 => CompressionLevel.Optimal,
                >= 7 and <= 9 => CompressionLevel.SmallestSize,
                _ => CompressionLevel.Optimal,
            };
        }

        internal static long GetMaxCompressedLengthCore(long inputLength, long overheadBytes)
        {
            if (inputLength < 0)
                throw new ArgumentOutOfRangeException("inputLength", "Input length must be non-negative.");
            // Stored block overhead: 5 bytes per 65535 bytes + format header/trailer margin.
            long blocks = (inputLength / 65535L) + 1L;
            long maxDeflate = checked(inputLength + (blocks * 5L) + overheadBytes);
            return maxDeflate;
        }

        internal static bool TryCompressSingleShot(ref DeflateEncoder encoder, ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            OperationStatus status = encoder.Compress(source, destination, out _, out bytesWritten, isFinalBlock: true);
            return status == OperationStatus.Done;
        }

        internal static bool TryCompressSingleShot(ref GZipEncoder encoder, ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            OperationStatus status = encoder.Compress(source, destination, out _, out bytesWritten, isFinalBlock: true);
            return status == OperationStatus.Done;
        }

        internal static bool TryCompressSingleShot(ref ZLibEncoder encoder, ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            OperationStatus status = encoder.Compress(source, destination, out _, out bytesWritten, isFinalBlock: true);
            return status == OperationStatus.Done;
        }

        internal static Stream CreateStream(CodecKind kind, Stream inner, CompressionMode mode, CompressionLevel level, bool leaveOpen)
        {
            return (kind, mode) switch
            {
                (CodecKind.Deflate, CompressionMode.Decompress) => new DeflateStream(inner, CompressionMode.Decompress, leaveOpen),
                (CodecKind.GZip, CompressionMode.Decompress) => new GZipStream(inner, CompressionMode.Decompress, leaveOpen),
                (CodecKind.ZLib, CompressionMode.Decompress) => new ZLibStream(inner, CompressionMode.Decompress, leaveOpen),
                (CodecKind.Deflate, CompressionMode.Compress) => new DeflateStream(inner, level, leaveOpen),
                (CodecKind.GZip, CompressionMode.Compress) => new GZipStream(inner, level, leaveOpen),
                (CodecKind.ZLib, CompressionMode.Compress) => new ZLibStream(inner, level, leaveOpen),
                _ => throw new ArgumentOutOfRangeException(nameof(mode)),
            };
        }
    }

    internal sealed class CodecDecoderState : IDisposable
    {
        private readonly CodecKind _kind;
        private MemoryStream _inputBuffer;
        private byte[] _pendingOutput;
        private int _pendingOffset;
        private int _pendingCount;
        private bool _finished;
        private bool _faulted;
        private bool _disposed;

        public CodecDecoderState(CodecKind kind)
        {
            _kind = kind;
            _inputBuffer = new MemoryStream();
            _pendingOutput = Array.Empty<byte>();
        }

        public OperationStatus Decompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesConsumed, out int bytesWritten)
        {
            if (_disposed) throw new ObjectDisposedException("CodecDecoder");
            bytesConsumed = 0;
            bytesWritten = 0;

            if (_faulted)
            {
                return OperationStatus.InvalidData;
            }

            if (_pendingCount > 0)
            {
                if (destination.IsEmpty)
                    return OperationStatus.DestinationTooSmall;
                int copy = Math.Min(_pendingCount, destination.Length);
                _pendingOutput.AsSpan(_pendingOffset, copy).CopyTo(destination);
                _pendingOffset += copy;
                _pendingCount -= copy;
                bytesWritten += copy;
                if (_pendingCount > 0)
                    return OperationStatus.DestinationTooSmall;
                if (_finished)
                    return OperationStatus.Done;
            }

            if (destination.IsEmpty && (!source.IsEmpty || _inputBuffer.Length > 0))
            {
                return OperationStatus.DestinationTooSmall;
            }

            if (!source.IsEmpty)
            {
                if (_finished) _finished = false;
                byte[] rented = ArrayPool<byte>.Shared.Rent(source.Length);
                source.CopyTo(rented);
                _inputBuffer.Write(rented, 0, source.Length);
                ArrayPool<byte>.Shared.Return(rented);
                bytesConsumed = source.Length;
            }

            if (_inputBuffer.Length == 0)
            {
                return _finished ? OperationStatus.Done : OperationStatus.NeedMoreData;
            }

            try
            {
                byte[] compressed = _inputBuffer.ToArray();
                using var compressedStream = new MemoryStream(compressed, writable: false);
                using Stream decoderStream = CompressionCodecHelpers.CreateStream(
                    _kind,
                    compressedStream,
                    CompressionMode.Decompress,
                    CompressionLevel.Optimal,
                    leaveOpen: false);

                using var outputStream = new MemoryStream();
                decoderStream.CopyTo(outputStream);

                byte[] decompressed = outputStream.ToArray();
                int available = decompressed.Length;
                int toDest = Math.Min(available, destination.Length - bytesWritten);
                if (toDest > 0)
                {
                    decompressed.AsSpan(0, toDest).CopyTo(destination.Slice(bytesWritten));
                    bytesWritten += toDest;
                }

                _inputBuffer.SetLength(0);
                _finished = true;
                int remaining = available - toDest;
                if (remaining > 0)
                {
                    _pendingOutput = new byte[remaining];
                    decompressed.AsSpan(toDest, remaining).CopyTo(_pendingOutput);
                    _pendingOffset = 0;
                    _pendingCount = remaining;
                    return OperationStatus.DestinationTooSmall;
                }

                return OperationStatus.Done;
            }
            catch (InvalidDataException)
            {
                _faulted = true;
                return OperationStatus.InvalidData;
            }
            catch (IOException)
            {
                return OperationStatus.NeedMoreData;
            }
        }

        public void Reset()
        {
            if (_disposed) throw new ObjectDisposedException("CodecDecoder");
            _inputBuffer.Dispose();
            _inputBuffer = new MemoryStream();
            _pendingOutput = Array.Empty<byte>();
            _pendingOffset = 0;
            _pendingCount = 0;
            _finished = false;
            _faulted = false;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _inputBuffer.Dispose();
            _pendingOutput = Array.Empty<byte>();
            _pendingOffset = 0;
            _pendingCount = 0;
        }
    }

    internal sealed class CodecEncoderState : IDisposable
    {
        private readonly CodecKind _kind;
        private readonly CompressionLevel _level;
        private readonly int _windowLog;
        private MemoryStream _inputBuffer;
        private byte[] _pendingOutput;
        private int _pendingOffset;
        private int _pendingCount;
        private bool _finalized;
        private bool _disposed;

        public CodecEncoderState(CodecKind kind, CompressionLevel level, int windowLog)
        {
            _kind = kind;
            _level = level;
            _windowLog = windowLog;
            _inputBuffer = new MemoryStream();
            _pendingOutput = Array.Empty<byte>();
        }

        public OperationStatus Compress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesConsumed, out int bytesWritten, bool isFinalBlock)
        {
            if (_disposed) throw new ObjectDisposedException("CodecEncoder");
            _ = _windowLog;
            bytesConsumed = 0;
            bytesWritten = 0;

            if (_pendingCount > 0)
            {
                if (destination.IsEmpty)
                    return OperationStatus.DestinationTooSmall;
                int copy = Math.Min(_pendingCount, destination.Length);
                _pendingOutput.AsSpan(_pendingOffset, copy).CopyTo(destination);
                _pendingOffset += copy;
                _pendingCount -= copy;
                bytesWritten += copy;
                if (_pendingCount > 0)
                    return OperationStatus.DestinationTooSmall;
                if (_finalized)
                    return OperationStatus.Done;
            }

            if (destination.IsEmpty && (!source.IsEmpty || isFinalBlock))
            {
                return OperationStatus.DestinationTooSmall;
            }

            if (!source.IsEmpty)
            {
                byte[] rented = ArrayPool<byte>.Shared.Rent(source.Length);
                source.CopyTo(rented);
                _inputBuffer.Write(rented, 0, source.Length);
                ArrayPool<byte>.Shared.Return(rented);
                bytesConsumed = source.Length;
            }

            if (!isFinalBlock)
            {
                return OperationStatus.Done;
            }

            return EmitFinalizedOutput(destination, ref bytesWritten);
        }

        public OperationStatus Flush(Span<byte> destination, out int bytesWritten)
        {
            if (_disposed) throw new ObjectDisposedException("CodecEncoder");
            bytesWritten = 0;

            if (_pendingCount > 0)
            {
                if (destination.IsEmpty)
                    return OperationStatus.DestinationTooSmall;
                int copy = Math.Min(_pendingCount, destination.Length);
                _pendingOutput.AsSpan(_pendingOffset, copy).CopyTo(destination);
                _pendingOffset += copy;
                _pendingCount -= copy;
                bytesWritten += copy;
                if (_pendingCount > 0)
                    return OperationStatus.DestinationTooSmall;
                return OperationStatus.Done;
            }

            if (_inputBuffer.Length == 0 && _finalized)
            {
                return OperationStatus.Done;
            }

            return EmitOutput(destination, ref bytesWritten, finalizeStream: false);
        }

        private OperationStatus EmitFinalizedOutput(Span<byte> destination, ref int bytesWritten)
            => EmitOutput(destination, ref bytesWritten, finalizeStream: true);

        private OperationStatus EmitOutput(Span<byte> destination, ref int bytesWritten, bool finalizeStream)
        {
            if (!_finalized || !finalizeStream)
            {
                byte[] raw = _inputBuffer.ToArray();
                _inputBuffer.SetLength(0);
                using var outputStream = new MemoryStream();
                using (Stream encoderStream = CompressionCodecHelpers.CreateStream(
                    _kind,
                    outputStream,
                    CompressionMode.Compress,
                    _level,
                    leaveOpen: true))
                {
                    if (raw.Length > 0)
                    {
                        encoderStream.Write(raw, 0, raw.Length);
                    }
                    encoderStream.Flush();
                }

                byte[] encoded = outputStream.ToArray();
                int available = encoded.Length;
                int toDest = Math.Min(available, destination.Length - bytesWritten);
                if (toDest > 0)
                {
                    encoded.AsSpan(0, toDest).CopyTo(destination.Slice(bytesWritten));
                    bytesWritten += toDest;
                }

                if (finalizeStream) _finalized = true;
                int remaining = available - toDest;
                if (remaining > 0)
                {
                    _pendingOutput = new byte[remaining];
                    encoded.AsSpan(toDest, remaining).CopyTo(_pendingOutput);
                    _pendingOffset = 0;
                    _pendingCount = remaining;
                    return OperationStatus.DestinationTooSmall;
                }
            }

            return OperationStatus.Done;
        }

        public void Reset()
        {
            if (_disposed) throw new ObjectDisposedException("CodecEncoder");
            _inputBuffer.Dispose();
            _inputBuffer = new MemoryStream();
            _pendingOutput = Array.Empty<byte>();
            _pendingOffset = 0;
            _pendingCount = 0;
            _finalized = false;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _inputBuffer.Dispose();
            _pendingOutput = Array.Empty<byte>();
            _pendingOffset = 0;
            _pendingCount = 0;
        }
    }
}
