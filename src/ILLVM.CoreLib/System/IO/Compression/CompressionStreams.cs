using System.Buffers;
using System.Threading;
using System.Threading.Tasks;

namespace System.IO.Compression
{
    /// <summary>
    /// 供 DeflateStream / GZipStream / ZLibStream 共享的 O(1) 内存流式压缩/解压核心。
    /// 严格按块增量读写，绝不整包缓冲到 MemoryStream，支持 Z_SYNC_FLUSH、精确 CanSeek 回退与多成员 GZip。
    /// </summary>
    internal sealed class CompressionStreamCore
    {
        private const int DefaultBufferSize = 8192;

        private readonly Stream _stream;
        private readonly StreamingCodecFormat _format;
        private readonly CompressionMode _mode;
        private readonly bool _leaveOpen;
        private readonly string _streamName;

        private readonly StreamingCompressionEncoder _encoder;
        private readonly StreamingCompressionDecoder _decoder;
        private readonly byte[] _ioBuf;
        private int _ioPos;
        private int _ioLen;

        private int _activeAsyncOps;
        private bool _hasReadAnyBytes;
        private bool _memberFinished;
        private bool _eof;
        private bool _disposed;

        public CompressionStreamCore(
            Stream stream,
            StreamingCodecFormat format,
            CompressionMode mode,
            CompressionLevel level,
            int windowLog,
            bool leaveOpen,
            string streamName)
        {
            _stream = stream;
            _format = format;
            _mode = mode;
            _leaveOpen = leaveOpen;
            _streamName = streamName;
            _ioBuf = new byte[DefaultBufferSize];

            if (mode == CompressionMode.Compress)
            {
                _encoder = new StreamingCompressionEncoder(format, level, windowLog);
            }
            else
            {
                _decoder = new StreamingCompressionDecoder(format);
            }
        }

        public Stream BaseStream => _disposed ? throw new ObjectDisposedException(_streamName) : _stream;
        public bool CanRead => !_disposed && _mode == CompressionMode.Decompress && _stream.CanRead;
        public bool CanWrite => !_disposed && _mode == CompressionMode.Compress && _stream.CanWrite;

        internal static void ValidateStreamAndMode(Stream stream, CompressionMode mode)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            if (mode == CompressionMode.Decompress)
            {
                if (!stream.CanRead) throw new ArgumentException("Stream does not support reading.", "stream");
            }
            else if (mode == CompressionMode.Compress)
            {
                if (!stream.CanWrite) throw new ArgumentException("Stream does not support writing.", "stream");
            }
            else
            {
                throw new ArgumentException("Invalid compression mode.", "mode");
            }
        }

        internal static void ValidateStreamAndLevel(Stream stream, CompressionLevel level)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            if ((int)level < 0 || (int)level > 3)
                throw new ArgumentOutOfRangeException("compressionLevel");
            if (!stream.CanWrite) throw new ArgumentException("Stream does not support writing.", "stream");
        }

        internal static void ValidateBufferArgs(byte[] buffer, int offset, int count)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (offset < 0) throw new ArgumentOutOfRangeException("offset");
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            if (buffer.Length - offset < count) throw new ArgumentException("Offset and length were out of bounds for the array.");
        }

        private void EnsureNotDisposed()
        {
            if (_disposed) throw new ObjectDisposedException(_streamName);
        }

        private void EnsureCompressMode()
        {
            if (_mode != CompressionMode.Compress)
                throw new InvalidOperationException("Cannot write to a Decompress stream.");
        }

        private void EnsureDecompressMode()
        {
            if (_mode != CompressionMode.Decompress)
                throw new InvalidOperationException("Cannot read from a Compress stream.");
        }

        private void EnterAsyncOp()
        {
            if (Interlocked.CompareExchange(ref _activeAsyncOps, 1, 0) != 0)
                throw new InvalidOperationException("Concurrent async operations are not supported.");
        }

        private void ExitAsyncOp()
        {
            Interlocked.Exchange(ref _activeAsyncOps, 0);
        }

        // ==================== WRITE (SYNC) ====================
        public void Write(ReadOnlySpan<byte> buffer)
        {
            EnsureNotDisposed();
            EnsureCompressMode();
            if (buffer.IsEmpty) return;

            int offset = 0;
            while (offset < buffer.Length)
            {
                OperationStatus st = _encoder.Compress(buffer.Slice(offset), _ioBuf, out int consumed, out int written, DeflateFlushMode.None);
                offset += consumed;
                if (written > 0)
                {
                    _stream.Write(_ioBuf, 0, written);
                }
                if (st == OperationStatus.Done && offset >= buffer.Length)
                    break;
            }
        }

        public void WriteByte(byte value)
        {
            EnsureNotDisposed();
            EnsureCompressMode();
            Span<byte> one = stackalloc byte[1];
            one[0] = value;
            Write(one);
        }

        // ==================== WRITE (ASYNC) ====================
        public Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            EnsureNotDisposed();
            EnsureCompressMode();
            ValidateBufferArgs(buffer, offset, count);
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            EnterAsyncOp();
            return WriteAsyncCore(new ReadOnlyMemory<byte>(buffer, offset, count), cancellationToken);
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            EnsureNotDisposed();
            EnsureCompressMode();
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled(cancellationToken);
            EnterAsyncOp();
            return new ValueTask(WriteAsyncCore(buffer, cancellationToken));
        }

        private async Task WriteAsyncCore(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            try
            {
                int offset = 0;
                while (offset < buffer.Length)
                {
                    OperationStatus st = _encoder.Compress(buffer.Span.Slice(offset), _ioBuf, out int consumed, out int written, DeflateFlushMode.None);
                    offset += consumed;
                    if (written > 0)
                    {
                        await _stream.WriteAsync(_ioBuf, 0, written, cancellationToken).ConfigureAwait(false);
                    }
                    if (st == OperationStatus.Done && offset >= buffer.Length)
                        break;
                }
            }
            finally
            {
                ExitAsyncOp();
            }
        }

        // ==================== FLUSH (SYNC & ASYNC) ====================
        public void Flush()
        {
            EnsureNotDisposed();
            if (_mode == CompressionMode.Compress && _encoder != null && !_encoder.IsFinished)
            {
                while (true)
                {
                    OperationStatus st = _encoder.Compress(ReadOnlySpan<byte>.Empty, _ioBuf, out _, out int written, DeflateFlushMode.SyncFlush);
                    if (written > 0)
                    {
                        _stream.Write(_ioBuf, 0, written);
                    }
                    if (st == OperationStatus.Done) break;
                }
            }
            _stream.Flush();
        }

        public Task FlushAsync(CancellationToken cancellationToken)
        {
            EnsureNotDisposed();
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            EnterAsyncOp();
            return FlushAsyncCore(cancellationToken);
        }

        private async Task FlushAsyncCore(CancellationToken cancellationToken)
        {
            try
            {
                if (_mode == CompressionMode.Compress && _encoder != null && !_encoder.IsFinished)
                {
                    while (true)
                    {
                        OperationStatus st = _encoder.Compress(ReadOnlySpan<byte>.Empty, _ioBuf, out _, out int written, DeflateFlushMode.SyncFlush);
                        if (written > 0)
                        {
                            await _stream.WriteAsync(_ioBuf, 0, written, cancellationToken).ConfigureAwait(false);
                        }
                        if (st == OperationStatus.Done) break;
                    }
                }
                await _stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                ExitAsyncOp();
            }
        }

        // ==================== READ (SYNC) ====================
        private void RewindUnusedInput()
        {
            int unused = (_ioLen - _ioPos) + _decoder.UnconsumedBufferedBytes;
            if (unused > 0 && _stream.CanSeek)
            {
                long target = _stream.Position - unused;
                if (target < 0) target = 0;
                _stream.Position = target;
            }
            _ioPos = 0;
            _ioLen = 0;
            _decoder.ClearBufferedBytes();
        }

        private bool TryStartNextGZipMemberSync()
        {
            // Compact any unread bytes in _ioBuf to offset 0
            int rem = _ioLen - _ioPos;
            if (rem > 0 && _ioPos > 0)
            {
                Buffer.BlockCopy(_ioBuf, _ioPos, _ioBuf, 0, rem);
            }
            _ioPos = 0;
            _ioLen = rem;

            // Need at least 2 bytes to check GZip magic (0x1F 0x8B)
            while (_ioLen < 2)
            {
                int n = _stream.Read(_ioBuf, _ioLen, _ioBuf.Length - _ioLen);
                if (n > _ioBuf.Length - _ioLen)
                    throw new InvalidDataException("Underlying stream returned an invalid read count.");
                if (n <= 0)
                {
                    RewindUnusedInput();
                    _eof = true;
                    return false;
                }
                _ioLen += n;
            }

            if (_ioBuf[0] == 0x1F && _ioBuf[1] == 0x8B)
            {
                _decoder.Reset();
                _memberFinished = false;
                return true;
            }

            RewindUnusedInput();
            _eof = true;
            return false;
        }

        public int Read(Span<byte> destination)
        {
            EnsureNotDisposed();
            EnsureDecompressMode();
            if (destination.IsEmpty || _eof) return 0;

            while (true)
            {
                if (_memberFinished)
                {
                    if (_format == StreamingCodecFormat.GZip)
                    {
                        if (!TryStartNextGZipMemberSync()) return 0;
                    }
                    else
                    {
                        _eof = true;
                        return 0;
                    }
                }

                ReadOnlySpan<byte> inSlice = new ReadOnlySpan<byte>(_ioBuf, _ioPos, _ioLen - _ioPos);
                OperationStatus st = _decoder.Decompress(inSlice, destination, out int consumed, out int written);
                _ioPos += consumed;

                if (st == OperationStatus.InvalidData)
                    throw new InvalidDataException("Invalid compressed data.");

                if (st == OperationStatus.Done)
                {
                    if (_format == StreamingCodecFormat.GZip)
                    {
                        _memberFinished = true;
                        if (written > 0) return written;
                        continue;
                    }
                    else
                    {
                        RewindUnusedInput();
                        _eof = true;
                        return written;
                    }
                }

                if (written > 0) return written;

                if (st == OperationStatus.DestinationTooSmall)
                {
                    // destination.Length > 0 guaranteed above; loop will make progress
                    continue;
                }

                // NeedMoreData: refill _ioBuf from underlying stream
                _ioPos = 0;
                _ioLen = 0;
                int n = _stream.Read(_ioBuf, 0, _ioBuf.Length);
                if (n > _ioBuf.Length)
                    throw new InvalidDataException("Underlying stream returned an invalid read count.");
                if (n <= 0)
                {
                    if (_hasReadAnyBytes && _format != StreamingCodecFormat.Deflate && !_decoder.IsDone)
                        throw new InvalidDataException("Unexpected end of compressed stream.");
                    _eof = true;
                    return 0;
                }
                _hasReadAnyBytes = true;
                _ioLen = n;
            }
        }

        public int ReadByte()
        {
            EnsureNotDisposed();
            EnsureDecompressMode();
            Span<byte> one = stackalloc byte[1];
            return Read(one) == 1 ? one[0] : -1;
        }

        // ==================== READ (ASYNC) ====================
        public Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            EnsureNotDisposed();
            EnsureDecompressMode();
            ValidateBufferArgs(buffer, offset, count);
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<int>(cancellationToken);
            EnterAsyncOp();
            return ReadAsyncCore(new Memory<byte>(buffer, offset, count), cancellationToken);
        }

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            EnsureNotDisposed();
            EnsureDecompressMode();
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<int>(cancellationToken);
            EnterAsyncOp();
            return new ValueTask<int>(ReadAsyncCore(buffer, cancellationToken));
        }

        private async Task<bool> TryStartNextGZipMemberAsync(CancellationToken cancellationToken)
        {
            int rem = _ioLen - _ioPos;
            if (rem > 0 && _ioPos > 0)
            {
                Buffer.BlockCopy(_ioBuf, _ioPos, _ioBuf, 0, rem);
            }
            _ioPos = 0;
            _ioLen = rem;

            while (_ioLen < 2)
            {
                Task<int> readTask = _stream.ReadAsync(_ioBuf, _ioLen, _ioBuf.Length - _ioLen, cancellationToken);
                if (readTask == null)
                {
                    RewindUnusedInput();
                    _eof = true;
                    return false;
                }
                int n = await readTask.ConfigureAwait(false);
                if (_disposed) throw new ObjectDisposedException(_streamName);
                if (n > _ioBuf.Length - _ioLen)
                    throw new InvalidDataException("Underlying stream returned an invalid read count.");
                if (n <= 0)
                {
                    RewindUnusedInput();
                    _eof = true;
                    return false;
                }
                _ioLen += n;
            }

            if (_ioBuf[0] == 0x1F && _ioBuf[1] == 0x8B)
            {
                _decoder.Reset();
                _memberFinished = false;
                return true;
            }

            RewindUnusedInput();
            _eof = true;
            return false;
        }

        private async Task<int> ReadAsyncCore(Memory<byte> destination, CancellationToken cancellationToken)
        {
            try
            {
                if (destination.IsEmpty || _eof) return 0;

                while (true)
                {
                    if (_memberFinished)
                    {
                        if (_format == StreamingCodecFormat.GZip)
                        {
                            if (!await TryStartNextGZipMemberAsync(cancellationToken).ConfigureAwait(false)) return 0;
                        }
                        else
                        {
                            _eof = true;
                            return 0;
                        }
                    }

                    OperationStatus st = _decoder.Decompress(
                        new ReadOnlySpan<byte>(_ioBuf, _ioPos, _ioLen - _ioPos),
                        destination.Span,
                        out int consumed,
                        out int written);
                    _ioPos += consumed;

                    if (st == OperationStatus.InvalidData)
                        throw new InvalidDataException("Invalid compressed data.");

                    if (st == OperationStatus.Done)
                    {
                        if (_format == StreamingCodecFormat.GZip)
                        {
                            _memberFinished = true;
                            if (written > 0) return written;
                            continue;
                        }
                        else
                        {
                            RewindUnusedInput();
                            _eof = true;
                            return written;
                        }
                    }

                    if (written > 0) return written;

                    if (st == OperationStatus.DestinationTooSmall)
                        continue;

                    _ioPos = 0;
                    _ioLen = 0;
                    Task<int> readTask = _stream.ReadAsync(_ioBuf, 0, _ioBuf.Length, cancellationToken);
                    if (readTask == null)
                    {
                        _eof = true;
                        return 0;
                    }
                    int n = await readTask.ConfigureAwait(false);
                    if (_disposed) throw new ObjectDisposedException(_streamName);
                    if (n > _ioBuf.Length)
                        throw new InvalidDataException("Underlying stream returned an invalid read count.");
                    if (n <= 0)
                    {
                        if (_hasReadAnyBytes && _format != StreamingCodecFormat.Deflate && !_decoder.IsDone)
                            throw new InvalidDataException("Unexpected end of compressed stream.");
                        _eof = true;
                        return 0;
                    }
                    _hasReadAnyBytes = true;
                    _ioLen = n;
                }
            }
            finally
            {
                ExitAsyncOp();
            }
        }

        // ==================== DISPOSE (SYNC & ASYNC) ====================
        public void Dispose(bool disposing)
        {
            if (!_disposed && disposing)
            {
                _disposed = true;
                try
                {
                    if (_mode == CompressionMode.Compress && _encoder != null && !_encoder.IsFinished)
                    {
                        while (true)
                        {
                            OperationStatus st = _encoder.Compress(ReadOnlySpan<byte>.Empty, _ioBuf, out _, out int written, DeflateFlushMode.Finish);
                            if (written > 0)
                            {
                                _stream.Write(_ioBuf, 0, written);
                            }
                            if (st == OperationStatus.Done) break;
                        }
                        _stream.Flush();
                    }
                }
                finally
                {
                    if (!_leaveOpen) _stream.Dispose();
                }
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (!_disposed)
            {
                _disposed = true;
                try
                {
                    if (_mode == CompressionMode.Compress && _encoder != null && !_encoder.IsFinished)
                    {
                        while (true)
                        {
                            OperationStatus st = _encoder.Compress(ReadOnlySpan<byte>.Empty, _ioBuf, out _, out int written, DeflateFlushMode.Finish);
                            if (written > 0)
                            {
                                await _stream.WriteAsync(_ioBuf, 0, written, CancellationToken.None).ConfigureAwait(false);
                            }
                            if (st == OperationStatus.Done) break;
                        }
                        await _stream.FlushAsync(CancellationToken.None).ConfigureAwait(false);
                    }
                }
                finally
                {
                    if (!_leaveOpen) await _stream.DisposeAsync().ConfigureAwait(false);
                }
            }
        }
    }

    /// <summary>
    /// 标准 RFC 1951 Deflate 流式压缩/解压流（100% 对齐 .NET 11 System.IO.Compression.DeflateStream，纯 C# 零 CRT）。
    /// </summary>
    public class DeflateStream : Stream
    {
        private readonly CompressionStreamCore _core;

        public DeflateStream(Stream stream, CompressionMode mode) : this(stream, mode, false) { }
        public DeflateStream(Stream stream, CompressionMode mode, bool leaveOpen)
        {
            CompressionStreamCore.ValidateStreamAndMode(stream, mode);
            _core = new CompressionStreamCore(stream, StreamingCodecFormat.Deflate, mode, CompressionLevel.Optimal, 15, leaveOpen, "DeflateStream");
        }

        public DeflateStream(Stream stream, CompressionLevel compressionLevel) : this(stream, compressionLevel, false) { }
        public DeflateStream(Stream stream, CompressionLevel compressionLevel, bool leaveOpen)
        {
            CompressionStreamCore.ValidateStreamAndLevel(stream, compressionLevel);
            _core = new CompressionStreamCore(stream, StreamingCodecFormat.Deflate, CompressionMode.Compress, compressionLevel, 15, leaveOpen, "DeflateStream");
        }

        public DeflateStream(Stream stream, ZLibCompressionOptions compressionOptions, bool leaveOpen = false)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            if (compressionOptions == null) throw new ArgumentNullException("compressionOptions");
            if (!stream.CanWrite) throw new ArgumentException("Stream does not support writing.", "stream");
            CompressionLevel lvl = CompressionCodecHelpers.QualityToLevel(compressionOptions.CompressionLevel);
            int wLog = compressionOptions.WindowLog2 == -1 ? 15 : compressionOptions.WindowLog2;
            _core = new CompressionStreamCore(stream, StreamingCodecFormat.Deflate, CompressionMode.Compress, lvl, wLog, leaveOpen, "DeflateStream");
        }

        public Stream BaseStream => _core.BaseStream;
        public override bool CanRead => _core.CanRead;
        public override bool CanWrite => _core.CanWrite;
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException("DeflateStream does not support Length.");
        public override long Position
        {
            get => throw new NotSupportedException("DeflateStream does not support Position.");
            set => throw new NotSupportedException("DeflateStream does not support Position.");
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException("DeflateStream does not support Seek.");
        public override void SetLength(long value) => throw new NotSupportedException("DeflateStream does not support SetLength.");

        public override void Write(byte[] buffer, int offset, int count)
        {
            CompressionStreamCore.ValidateBufferArgs(buffer, offset, count);
            _core.Write(new ReadOnlySpan<byte>(buffer, offset, count));
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            if (GetType() != typeof(DeflateStream))
            {
                base.Write(buffer);
                return;
            }
            _core.Write(buffer);
        }

        public override void WriteByte(byte value) => _core.WriteByte(value);

        public override int Read(byte[] buffer, int offset, int count)
        {
            CompressionStreamCore.ValidateBufferArgs(buffer, offset, count);
            return _core.Read(new Span<byte>(buffer, offset, count));
        }

        public override int Read(Span<byte> buffer)
        {
            if (GetType() != typeof(DeflateStream))
                return base.Read(buffer);
            return _core.Read(buffer);
        }

        public override int ReadByte() => _core.ReadByte();

        public override void CopyTo(Stream destination, int bufferSize)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            byte[] buf = new byte[bufferSize > 0 ? bufferSize : 81920];
            int n;
            while ((n = Read(buf, 0, buf.Length)) > 0) destination.Write(buf, 0, n);
        }

        public override void Flush() => _core.Flush();
        public override Task FlushAsync(CancellationToken cancellationToken) => _core.FlushAsync(cancellationToken);
        public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken) => base.CopyToAsync(destination, bufferSize, cancellationToken);
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => _core.ReadAsync(buffer, offset, count, cancellationToken);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (GetType() != typeof(DeflateStream))
                return base.ReadAsync(buffer, cancellationToken);
            return _core.ReadAsync(buffer, cancellationToken);
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => _core.WriteAsync(buffer, offset, count, cancellationToken);

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (GetType() != typeof(DeflateStream))
                return base.WriteAsync(buffer, cancellationToken);
            return _core.WriteAsync(buffer, cancellationToken);
        }

        protected override void Dispose(bool disposing)
        {
            _core.Dispose(disposing);
            base.Dispose(disposing);
        }

        public override ValueTask DisposeAsync() => _core.DisposeAsync();
    }

    /// <summary>
    /// 标准 RFC 1952 GZip 流式压缩/解压流（支持多成员与增量 CRC32/ISIZE，纯 C# 零 CRT）。
    /// </summary>
    public class GZipStream : Stream
    {
        private readonly CompressionStreamCore _core;

        public GZipStream(Stream stream, CompressionMode mode) : this(stream, mode, false) { }
        public GZipStream(Stream stream, CompressionMode mode, bool leaveOpen)
        {
            CompressionStreamCore.ValidateStreamAndMode(stream, mode);
            _core = new CompressionStreamCore(stream, StreamingCodecFormat.GZip, mode, CompressionLevel.Optimal, 15, leaveOpen, "GZipStream");
        }

        public GZipStream(Stream stream, CompressionLevel compressionLevel) : this(stream, compressionLevel, false) { }
        public GZipStream(Stream stream, CompressionLevel compressionLevel, bool leaveOpen)
        {
            CompressionStreamCore.ValidateStreamAndLevel(stream, compressionLevel);
            _core = new CompressionStreamCore(stream, StreamingCodecFormat.GZip, CompressionMode.Compress, compressionLevel, 15, leaveOpen, "GZipStream");
        }

        public GZipStream(Stream stream, ZLibCompressionOptions compressionOptions, bool leaveOpen = false)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            if (compressionOptions == null) throw new ArgumentNullException("compressionOptions");
            if (!stream.CanWrite) throw new ArgumentException("Stream does not support writing.", "stream");
            CompressionLevel lvl = CompressionCodecHelpers.QualityToLevel(compressionOptions.CompressionLevel);
            int wLog = compressionOptions.WindowLog2 == -1 ? 15 : compressionOptions.WindowLog2;
            _core = new CompressionStreamCore(stream, StreamingCodecFormat.GZip, CompressionMode.Compress, lvl, wLog, leaveOpen, "GZipStream");
        }

        public Stream BaseStream => _core.BaseStream;
        public override bool CanRead => _core.CanRead;
        public override bool CanWrite => _core.CanWrite;
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException("GZipStream does not support Length.");
        public override long Position
        {
            get => throw new NotSupportedException("GZipStream does not support Position.");
            set => throw new NotSupportedException("GZipStream does not support Position.");
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException("GZipStream does not support Seek.");
        public override void SetLength(long value) => throw new NotSupportedException("GZipStream does not support SetLength.");

        public override void Write(byte[] buffer, int offset, int count)
        {
            CompressionStreamCore.ValidateBufferArgs(buffer, offset, count);
            _core.Write(new ReadOnlySpan<byte>(buffer, offset, count));
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            if (GetType() != typeof(GZipStream))
            {
                base.Write(buffer);
                return;
            }
            _core.Write(buffer);
        }

        public override void WriteByte(byte value) => _core.WriteByte(value);

        public override int Read(byte[] buffer, int offset, int count)
        {
            CompressionStreamCore.ValidateBufferArgs(buffer, offset, count);
            return _core.Read(new Span<byte>(buffer, offset, count));
        }

        public override int Read(Span<byte> buffer)
        {
            if (GetType() != typeof(GZipStream))
                return base.Read(buffer);
            return _core.Read(buffer);
        }

        public override int ReadByte() => _core.ReadByte();

        public override void CopyTo(Stream destination, int bufferSize)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            byte[] buf = new byte[bufferSize > 0 ? bufferSize : 81920];
            int n;
            while ((n = Read(buf, 0, buf.Length)) > 0) destination.Write(buf, 0, n);
        }

        public override void Flush() => _core.Flush();
        public override Task FlushAsync(CancellationToken cancellationToken) => _core.FlushAsync(cancellationToken);
        public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken) => base.CopyToAsync(destination, bufferSize, cancellationToken);
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => _core.ReadAsync(buffer, offset, count, cancellationToken);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (GetType() != typeof(GZipStream))
                return base.ReadAsync(buffer, cancellationToken);
            return _core.ReadAsync(buffer, cancellationToken);
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => _core.WriteAsync(buffer, offset, count, cancellationToken);

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (GetType() != typeof(GZipStream))
                return base.WriteAsync(buffer, cancellationToken);
            return _core.WriteAsync(buffer, cancellationToken);
        }

        protected override void Dispose(bool disposing)
        {
            _core.Dispose(disposing);
            base.Dispose(disposing);
        }

        public override ValueTask DisposeAsync() => _core.DisposeAsync();
    }

    /// <summary>
    /// 标准 RFC 1950 ZLib 流式压缩/解压流（支持增量 Adler-32，纯 C# 零 CRT）。
    /// </summary>
    public class ZLibStream : Stream
    {
        private readonly CompressionStreamCore _core;

        public ZLibStream(Stream stream, CompressionMode mode) : this(stream, mode, false) { }
        public ZLibStream(Stream stream, CompressionMode mode, bool leaveOpen)
        {
            CompressionStreamCore.ValidateStreamAndMode(stream, mode);
            _core = new CompressionStreamCore(stream, StreamingCodecFormat.ZLib, mode, CompressionLevel.Optimal, 15, leaveOpen, "ZLibStream");
        }

        public ZLibStream(Stream stream, CompressionLevel compressionLevel) : this(stream, compressionLevel, false) { }
        public ZLibStream(Stream stream, CompressionLevel compressionLevel, bool leaveOpen)
        {
            CompressionStreamCore.ValidateStreamAndLevel(stream, compressionLevel);
            _core = new CompressionStreamCore(stream, StreamingCodecFormat.ZLib, CompressionMode.Compress, compressionLevel, 15, leaveOpen, "ZLibStream");
        }

        public ZLibStream(Stream stream, ZLibCompressionOptions compressionOptions, bool leaveOpen = false)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            if (compressionOptions == null) throw new ArgumentNullException("compressionOptions");
            if (!stream.CanWrite) throw new ArgumentException("Stream does not support writing.", "stream");
            CompressionLevel lvl = CompressionCodecHelpers.QualityToLevel(compressionOptions.CompressionLevel);
            int wLog = compressionOptions.WindowLog2 == -1 ? 15 : compressionOptions.WindowLog2;
            _core = new CompressionStreamCore(stream, StreamingCodecFormat.ZLib, CompressionMode.Compress, lvl, wLog, leaveOpen, "ZLibStream");
        }

        public Stream BaseStream => _core.BaseStream;
        public override bool CanRead => _core.CanRead;
        public override bool CanWrite => _core.CanWrite;
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException("ZLibStream does not support Length.");
        public override long Position
        {
            get => throw new NotSupportedException("ZLibStream does not support Position.");
            set => throw new NotSupportedException("ZLibStream does not support Position.");
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException("ZLibStream does not support Seek.");
        public override void SetLength(long value) => throw new NotSupportedException("ZLibStream does not support SetLength.");

        public override void Write(byte[] buffer, int offset, int count)
        {
            CompressionStreamCore.ValidateBufferArgs(buffer, offset, count);
            _core.Write(new ReadOnlySpan<byte>(buffer, offset, count));
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            if (GetType() != typeof(ZLibStream))
            {
                base.Write(buffer);
                return;
            }
            _core.Write(buffer);
        }

        public override void WriteByte(byte value) => _core.WriteByte(value);

        public override int Read(byte[] buffer, int offset, int count)
        {
            CompressionStreamCore.ValidateBufferArgs(buffer, offset, count);
            return _core.Read(new Span<byte>(buffer, offset, count));
        }

        public override int Read(Span<byte> buffer)
        {
            if (GetType() != typeof(ZLibStream))
                return base.Read(buffer);
            return _core.Read(buffer);
        }

        public override int ReadByte() => _core.ReadByte();

        public override void CopyTo(Stream destination, int bufferSize)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            byte[] buf = new byte[bufferSize > 0 ? bufferSize : 81920];
            int n;
            while ((n = Read(buf, 0, buf.Length)) > 0) destination.Write(buf, 0, n);
        }

        public override void Flush() => _core.Flush();
        public override Task FlushAsync(CancellationToken cancellationToken) => _core.FlushAsync(cancellationToken);
        public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken) => base.CopyToAsync(destination, bufferSize, cancellationToken);
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => _core.ReadAsync(buffer, offset, count, cancellationToken);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (GetType() != typeof(ZLibStream))
                return base.ReadAsync(buffer, cancellationToken);
            return _core.ReadAsync(buffer, cancellationToken);
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => _core.WriteAsync(buffer, offset, count, cancellationToken);

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (GetType() != typeof(ZLibStream))
                return base.WriteAsync(buffer, cancellationToken);
            return _core.WriteAsync(buffer, cancellationToken);
        }

        protected override void Dispose(bool disposing)
        {
            _core.Dispose(disposing);
            base.Dispose(disposing);
        }

        public override ValueTask DisposeAsync() => _core.DisposeAsync();
    }
}
