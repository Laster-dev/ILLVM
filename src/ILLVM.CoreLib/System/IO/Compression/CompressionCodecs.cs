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
            _state = new CodecDecoderState(StreamingCodecFormat.Deflate);
        }

        public OperationStatus Decompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesConsumed, out int bytesWritten)
        {
            _state ??= new CodecDecoderState(StreamingCodecFormat.Deflate);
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
            _state = new CodecDecoderState(StreamingCodecFormat.GZip);
        }

        public OperationStatus Decompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesConsumed, out int bytesWritten)
        {
            _state ??= new CodecDecoderState(StreamingCodecFormat.GZip);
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
            _state = new CodecDecoderState(StreamingCodecFormat.ZLib);
        }

        public OperationStatus Decompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesConsumed, out int bytesWritten)
        {
            _state ??= new CodecDecoderState(StreamingCodecFormat.ZLib);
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
            _state = new CodecEncoderState(StreamingCodecFormat.Deflate, CompressionLevel.Optimal, windowLog: 15);
        }

        public DeflateEncoder(ZLibCompressionOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            int wLog = options.WindowLog2 == -1 ? 15 : options.WindowLog2;
            _state = new CodecEncoderState(StreamingCodecFormat.Deflate, CompressionCodecHelpers.QualityToLevel(options.CompressionLevel), windowLog: wLog);
        }

        public DeflateEncoder(int quality)
        {
            CompressionCodecHelpers.ValidateQuality(quality);
            _state = new CodecEncoderState(StreamingCodecFormat.Deflate, CompressionCodecHelpers.QualityToLevel(quality), windowLog: 15);
        }

        public DeflateEncoder(int quality, int windowLog)
        {
            CompressionCodecHelpers.ValidateQuality(quality);
            CompressionCodecHelpers.ValidateWindowLog(windowLog);
            _state = new CodecEncoderState(StreamingCodecFormat.Deflate, CompressionCodecHelpers.QualityToLevel(quality), windowLog);
        }

        public OperationStatus Compress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesConsumed, out int bytesWritten, bool isFinalBlock)
        {
            _state ??= new CodecEncoderState(StreamingCodecFormat.Deflate, CompressionLevel.Optimal, windowLog: 15);
            return _state.Compress(source, destination, out bytesConsumed, out bytesWritten, isFinalBlock);
        }

        public OperationStatus Flush(Span<byte> destination, out int bytesWritten)
        {
            _state ??= new CodecEncoderState(StreamingCodecFormat.Deflate, CompressionLevel.Optimal, windowLog: 15);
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
            _state = new CodecEncoderState(StreamingCodecFormat.GZip, CompressionLevel.Optimal, windowLog: 15);
        }

        public GZipEncoder(ZLibCompressionOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            int wLog = options.WindowLog2 == -1 ? 15 : options.WindowLog2;
            _state = new CodecEncoderState(StreamingCodecFormat.GZip, CompressionCodecHelpers.QualityToLevel(options.CompressionLevel), windowLog: wLog);
        }

        public GZipEncoder(int quality)
        {
            CompressionCodecHelpers.ValidateQuality(quality);
            _state = new CodecEncoderState(StreamingCodecFormat.GZip, CompressionCodecHelpers.QualityToLevel(quality), windowLog: 15);
        }

        public GZipEncoder(int quality, int windowLog)
        {
            CompressionCodecHelpers.ValidateQuality(quality);
            CompressionCodecHelpers.ValidateWindowLog(windowLog);
            _state = new CodecEncoderState(StreamingCodecFormat.GZip, CompressionCodecHelpers.QualityToLevel(quality), windowLog);
        }

        public OperationStatus Compress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesConsumed, out int bytesWritten, bool isFinalBlock)
        {
            _state ??= new CodecEncoderState(StreamingCodecFormat.GZip, CompressionLevel.Optimal, windowLog: 15);
            return _state.Compress(source, destination, out bytesConsumed, out bytesWritten, isFinalBlock);
        }

        public OperationStatus Flush(Span<byte> destination, out int bytesWritten)
        {
            _state ??= new CodecEncoderState(StreamingCodecFormat.GZip, CompressionLevel.Optimal, windowLog: 15);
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
            _state = new CodecEncoderState(StreamingCodecFormat.ZLib, CompressionLevel.Optimal, windowLog: 15);
        }

        public ZLibEncoder(ZLibCompressionOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            int wLog = options.WindowLog2 == -1 ? 15 : options.WindowLog2;
            _state = new CodecEncoderState(StreamingCodecFormat.ZLib, CompressionCodecHelpers.QualityToLevel(options.CompressionLevel), windowLog: wLog);
        }

        public ZLibEncoder(int quality)
        {
            CompressionCodecHelpers.ValidateQuality(quality);
            _state = new CodecEncoderState(StreamingCodecFormat.ZLib, CompressionCodecHelpers.QualityToLevel(quality), windowLog: 15);
        }

        public ZLibEncoder(int quality, int windowLog)
        {
            CompressionCodecHelpers.ValidateQuality(quality);
            CompressionCodecHelpers.ValidateWindowLog(windowLog);
            _state = new CodecEncoderState(StreamingCodecFormat.ZLib, CompressionCodecHelpers.QualityToLevel(quality), windowLog);
        }

        public OperationStatus Compress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesConsumed, out int bytesWritten, bool isFinalBlock)
        {
            _state ??= new CodecEncoderState(StreamingCodecFormat.ZLib, CompressionLevel.Optimal, windowLog: 15);
            return _state.Compress(source, destination, out bytesConsumed, out bytesWritten, isFinalBlock);
        }

        public OperationStatus Flush(Span<byte> destination, out int bytesWritten)
        {
            _state ??= new CodecEncoderState(StreamingCodecFormat.ZLib, CompressionLevel.Optimal, windowLog: 15);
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
    }

    /// <summary>
    /// 零 MemoryStream 缓冲的增量流式解码器状态封装（直接委托给 StreamingCompressionDecoder）。
    /// </summary>
    internal sealed class CodecDecoderState : IDisposable
    {
        private readonly StreamingCompressionDecoder _decoder;
        private bool _disposed;

        public CodecDecoderState(StreamingCodecFormat format)
        {
            _decoder = new StreamingCompressionDecoder(format);
        }

        public OperationStatus Decompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesConsumed, out int bytesWritten)
        {
            if (_disposed) throw new ObjectDisposedException("CodecDecoder");
            return _decoder.Decompress(source, destination, out bytesConsumed, out bytesWritten);
        }

        public void Reset()
        {
            if (_disposed) throw new ObjectDisposedException("CodecDecoder");
            _decoder.Reset();
        }

        public void Dispose()
        {
            _disposed = true;
        }
    }

    /// <summary>
    /// 零 MemoryStream 缓冲的增量流式编码器状态封装（直接委托给 StreamingCompressionEncoder）。
    /// </summary>
    internal sealed class CodecEncoderState : IDisposable
    {
        private readonly StreamingCompressionEncoder _encoder;
        private bool _disposed;

        public CodecEncoderState(StreamingCodecFormat format, CompressionLevel level, int windowLog)
        {
            _encoder = new StreamingCompressionEncoder(format, level, windowLog);
        }

        public OperationStatus Compress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesConsumed, out int bytesWritten, bool isFinalBlock)
        {
            if (_disposed) throw new ObjectDisposedException("CodecEncoder");
            return _encoder.Compress(source, destination, out bytesConsumed, out bytesWritten, isFinalBlock ? DeflateFlushMode.Finish : DeflateFlushMode.None);
        }

        public OperationStatus Flush(Span<byte> destination, out int bytesWritten)
        {
            if (_disposed) throw new ObjectDisposedException("CodecEncoder");
            return _encoder.Compress(ReadOnlySpan<byte>.Empty, destination, out _, out bytesWritten, DeflateFlushMode.SyncFlush);
        }

        public void Reset()
        {
            if (_disposed) throw new ObjectDisposedException("CodecEncoder");
            _encoder.Reset();
        }

        public void Dispose()
        {
            _disposed = true;
        }
    }
}
