using System.Threading;
using System.Threading.Tasks;

namespace System.IO.Compression
{
    /// <summary>
    /// 标准 RFC 1951 Deflate 压缩/解压流（100% 对齐 .NET 11 System.IO.Compression.DeflateStream 同步 API，纯 C# 零 CRT）。
    /// </summary>
    public class DeflateStream : Stream
    {
        private readonly Stream _stream;
        private readonly CompressionMode _mode;
        private readonly CompressionLevel _level;
        private readonly bool _leaveOpen;
        private MemoryStream _writeBuf;
        private int _activeAsyncOps;
        private byte[] _readData;
        private int _readPos;
        private bool _disposed;

        public DeflateStream(Stream stream, CompressionMode mode) : this(stream, mode, false) { }
        public DeflateStream(Stream stream, CompressionMode mode, bool leaveOpen)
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
            _stream = stream;
            _mode = mode;
            _level = CompressionLevel.Optimal;
            _leaveOpen = leaveOpen;
            if (mode == CompressionMode.Compress) _writeBuf = new MemoryStream();
        }

        public DeflateStream(Stream stream, CompressionLevel compressionLevel) : this(stream, compressionLevel, false) { }
        public DeflateStream(Stream stream, CompressionLevel compressionLevel, bool leaveOpen)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            if ((int)compressionLevel < 0 || (int)compressionLevel > 3)
                throw new ArgumentOutOfRangeException("compressionLevel");
            if (!stream.CanWrite) throw new ArgumentException("Stream does not support writing.", "stream");
            _stream = stream;
            _mode = CompressionMode.Compress;
            _level = compressionLevel;
            _leaveOpen = leaveOpen;
            _writeBuf = new MemoryStream();
        }

        public DeflateStream(Stream stream, ZLibCompressionOptions compressionOptions, bool leaveOpen = false)
            : this(stream, (compressionOptions ?? throw new ArgumentNullException("compressionOptions")).CompressionLevel == 0 ? CompressionLevel.NoCompression : CompressionLevel.Optimal, leaveOpen) { }

        public Stream BaseStream => _disposed ? throw new ObjectDisposedException("DeflateStream") : _stream;
        public override bool CanRead => !_disposed && _mode == CompressionMode.Decompress && _stream.CanRead;
        public override bool CanWrite => !_disposed && _mode == CompressionMode.Compress && _stream.CanWrite;
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException("DeflateStream does not support Length.");
        public override long Position
        {
            get => throw new NotSupportedException("DeflateStream does not support Position.");
            set => throw new NotSupportedException("DeflateStream does not support Position.");
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException("DeflateStream does not support Seek.");
        public override void SetLength(long value) => throw new NotSupportedException("DeflateStream does not support SetLength.");

        internal static byte[] EncodeNonFinalStoredBlocks(byte[] raw)
        {
            if (raw.Length == 0) return Array.Empty<byte>();
            using var ms = new MemoryStream(raw.Length + 16);
            int offset = 0;
            while (offset < raw.Length)
            {
                int chunk = raw.Length - offset;
                if (chunk > 65535) chunk = 65535;
                ms.WriteByte(0x00); // BFINAL=0, BTYPE=00 (stored)
                ms.WriteByte((byte)(chunk & 0xFF));
                ms.WriteByte((byte)((chunk >> 8) & 0xFF));
                int nlen = ~chunk;
                ms.WriteByte((byte)(nlen & 0xFF));
                ms.WriteByte((byte)((nlen >> 8) & 0xFF));
                ms.Write(raw, offset, chunk);
                offset += chunk;
            }
            return ms.ToArray();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (_disposed) throw new ObjectDisposedException("DeflateStream");
            if (_mode != CompressionMode.Compress) throw new InvalidOperationException("Cannot write to a Decompress stream.");
            int remaining = count;
            int curOffset = offset;
            while (remaining > 0)
            {
                int space = 8192 - (int)_writeBuf.Length;
                if (space <= 0) space = 8192;
                int take = remaining < space ? remaining : space;
                _writeBuf.Write(buffer, curOffset, take);
                curOffset += take;
                remaining -= take;
                if (_writeBuf.Length >= 8192)
                {
                    byte[] raw = _writeBuf.ToArray();
                    _writeBuf.SetLength(0);
                    byte[] block = EncodeNonFinalStoredBlocks(raw);
                    _stream.Write(block, 0, block.Length);
                }
            }
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            byte[] tmp = new byte[buffer.Length];
            for (int i = 0; i < buffer.Length; i++) tmp[i] = buffer[i];
            Write(tmp, 0, tmp.Length);
        }

        public override void WriteByte(byte value)
        {
            if (_disposed) throw new ObjectDisposedException("DeflateStream");
            if (_mode != CompressionMode.Compress) throw new InvalidOperationException("Cannot write to a Decompress stream.");
            _writeBuf.WriteByte(value);
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_disposed) throw new ObjectDisposedException("DeflateStream");
            if (_mode != CompressionMode.Decompress) throw new InvalidOperationException("Cannot read from a Compress stream.");
            EnsureDecompressed();
            int avail = _readData.Length - _readPos;
            int toCopy = count < avail ? count : avail;
            for (int i = 0; i < toCopy; i++) buffer[offset + i] = _readData[_readPos + i];
            _readPos += toCopy;
            return toCopy;
        }

        public override int Read(Span<byte> buffer)
        {
            byte[] tmp = new byte[buffer.Length];
            int n = Read(tmp, 0, tmp.Length);
            for (int i = 0; i < n; i++) buffer[i] = tmp[i];
            return n;
        }

        public override int ReadByte()
        {
            byte[] b = new byte[1];
            return Read(b, 0, 1) == 1 ? b[0] : -1;
        }

        public override void CopyTo(Stream destination, int bufferSize)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            byte[] buf = new byte[bufferSize > 0 ? bufferSize : 81920];
            int n;
            while ((n = Read(buf, 0, buf.Length)) > 0) destination.Write(buf, 0, n);
        }

        public override void Flush()
        {
            if (_disposed) throw new ObjectDisposedException("DeflateStream");
            if (_mode == CompressionMode.Compress && _writeBuf != null && _writeBuf.Length > 0)
            {
                byte[] raw = _writeBuf.ToArray();
                _writeBuf.SetLength(0);
                byte[] block = EncodeNonFinalStoredBlocks(raw);
                _stream.Write(block, 0, block.Length);
            }
            _stream.Flush();
        }

        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            if (_disposed) throw new ObjectDisposedException("DeflateStream");
            if (Interlocked.CompareExchange(ref _activeAsyncOps, 1, 0) != 0)
                throw new InvalidOperationException("Concurrent async operations are not supported.");
            return FlushAsyncCore(cancellationToken);
        }

        private async Task FlushAsyncCore(CancellationToken cancellationToken)
        {
            try
            {
                if (_mode == CompressionMode.Compress && _writeBuf != null && _writeBuf.Length > 0)
                {
                    byte[] raw = _writeBuf.ToArray();
                    _writeBuf.SetLength(0);
                    byte[] block = EncodeNonFinalStoredBlocks(raw);
                    await _stream.WriteAsync(block, 0, block.Length, cancellationToken).ConfigureAwait(false);
                }
                await _stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                Interlocked.Exchange(ref _activeAsyncOps, 0);
            }
        }

        public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken) => base.CopyToAsync(destination, bufferSize, cancellationToken);

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (_disposed) throw new ObjectDisposedException("DeflateStream");
            if (_mode != CompressionMode.Decompress) throw new InvalidOperationException("Cannot read from a Compress stream.");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<int>(cancellationToken);
            if (Interlocked.CompareExchange(ref _activeAsyncOps, 1, 0) != 0)
                throw new InvalidOperationException("Concurrent async operations are not supported.");
            return ReadAsyncCore(buffer, offset, count, cancellationToken);
        }

        private async Task<int> ReadAsyncCore(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            try
            {
                await EnsureDecompressedAsync(cancellationToken).ConfigureAwait(false);
                if (_disposed) throw new ObjectDisposedException("DeflateStream");
                int avail = _readData.Length - _readPos;
                int toCopy = count < avail ? count : avail;
                for (int i = 0; i < toCopy; i++) buffer[offset + i] = _readData[_readPos + i];
                _readPos += toCopy;
                return toCopy;
            }
            finally
            {
                Interlocked.Exchange(ref _activeAsyncOps, 0);
            }
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (GetType() != typeof(DeflateStream))
                return base.ReadAsync(buffer, cancellationToken);
            if (_disposed) throw new ObjectDisposedException("DeflateStream");
            if (_mode != CompressionMode.Decompress) throw new InvalidOperationException("Cannot read from a Compress stream.");
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<int>(cancellationToken);
            if (Interlocked.CompareExchange(ref _activeAsyncOps, 1, 0) != 0)
                throw new InvalidOperationException("Concurrent async operations are not supported.");
            return new ValueTask<int>(ReadMemoryAsyncCore(buffer, cancellationToken));
        }

        private async Task<int> ReadMemoryAsyncCore(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            try
            {
                await EnsureDecompressedAsync(cancellationToken).ConfigureAwait(false);
                if (_disposed) throw new ObjectDisposedException("DeflateStream");
                int avail = _readData.Length - _readPos;
                int toCopy = buffer.Length < avail ? buffer.Length : avail;
                Span<byte> dst = buffer.Span;
                for (int i = 0; i < toCopy; i++) dst[i] = _readData[_readPos + i];
                _readPos += toCopy;
                return toCopy;
            }
            finally
            {
                Interlocked.Exchange(ref _activeAsyncOps, 0);
            }
        }

        private async Task EnsureDecompressedAsync(CancellationToken cancellationToken)
        {
            if (_readData != null) return;
            long startPos = _stream.CanSeek ? _stream.Position : -1;
            using var ms = new MemoryStream();
            byte[] buf = new byte[4096];
            while (true)
            {
                Task<int> readTask = _stream.ReadAsync(buf, 0, buf.Length, cancellationToken);
                if (readTask == null) break;
                int n = await readTask.ConfigureAwait(false);
                if (_disposed) throw new ObjectDisposedException("DeflateStream");
                if (n <= 0) break;
                if (n > buf.Length) throw new InvalidDataException("Underlying stream returned an invalid read count.");
                ms.Write(buf, 0, n);
            }
            byte[] raw = ms.ToArray();
            if (raw.Length == 0)
            {
                _readData = Array.Empty<byte>();
            }
            else
            {
                _readData = DeflateCodec.Decompress(raw, 0, raw.Length, out int consumed, allowIncomplete: true);
                if (startPos >= 0 && _stream.CanSeek)
                    _stream.Position = startPos + consumed;
            }
            _readPos = 0;
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (_disposed) throw new ObjectDisposedException("DeflateStream");
            if (_mode != CompressionMode.Compress) throw new InvalidOperationException("Cannot write to a Decompress stream.");
            if (Interlocked.CompareExchange(ref _activeAsyncOps, 1, 0) != 0)
                throw new InvalidOperationException("Concurrent async operations are not supported.");
            return WriteAsyncCore(buffer, offset, count, cancellationToken);
        }

        private async Task WriteAsyncCore(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            try
            {
                _writeBuf.Write(buffer, offset, count);
                if (_writeBuf.Length >= 8192)
                {
                    byte[] raw = _writeBuf.ToArray();
                    _writeBuf.SetLength(0);
                    byte[] block = DeflateStream.EncodeNonFinalStoredBlocks(raw);
                    await _stream.WriteAsync(block, 0, block.Length, cancellationToken).ConfigureAwait(false);
                }
            }
            finally
            {
                Interlocked.Exchange(ref _activeAsyncOps, 0);
            }
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            byte[] tmp = buffer.ToArray();
            return new ValueTask(WriteAsync(tmp, 0, tmp.Length, cancellationToken));
        }
        public override ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }

        private void EnsureDecompressed()
        {
            if (_readData != null) return;
            long startPos = _stream.CanSeek ? _stream.Position : -1;
            using var ms = new MemoryStream();
            byte[] buf = new byte[4096];
            int n;
            while ((n = _stream.Read(buf, 0, buf.Length)) > 0)
            {
                if (n > buf.Length) throw new InvalidDataException("Underlying stream returned an invalid read count.");
                ms.Write(buf, 0, n);
            }
            byte[] raw = ms.ToArray();
            if (raw.Length == 0)
            {
                _readData = Array.Empty<byte>();
            }
            else
            {
                _readData = DeflateCodec.Decompress(raw, 0, raw.Length, out int consumed, allowIncomplete: true);
                if (startPos >= 0 && _stream.CanSeek)
                    _stream.Position = startPos + consumed;
            }
            _readPos = 0;
        }

        public override void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                if (_mode == CompressionMode.Compress && _writeBuf != null)
                {
                    byte[] raw = _writeBuf.ToArray();
                    byte[] compressed = DeflateCodec.Compress(raw, _level);
                    _stream.Write(compressed, 0, compressed.Length);
                    _stream.Flush();
                    _writeBuf.Dispose();
                    _writeBuf = null;
                }
                if (!_leaveOpen) _stream.Dispose();
            }
            base.Dispose();
        }
    }

    /// <summary>
    /// 标准 RFC 1952 GZip 压缩/解压流（100% 对齐 .NET 11 System.IO.Compression.GZipStream 同步 API，纯 C# 零 CRT）。
    /// </summary>
    public class GZipStream : Stream
    {
        private readonly Stream _stream;
        private readonly CompressionMode _mode;
        private readonly CompressionLevel _level;
        private readonly bool _leaveOpen;
        private MemoryStream _writeBuf;
        private int _activeAsyncOps;
        private byte[] _readData;
        private int _readPos;
        private bool _disposed;

        public GZipStream(Stream stream, CompressionMode mode) : this(stream, mode, false) { }
        public GZipStream(Stream stream, CompressionMode mode, bool leaveOpen)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            _stream = stream;
            _mode = mode;
            _level = CompressionLevel.Optimal;
            _leaveOpen = leaveOpen;
            if (mode == CompressionMode.Compress) _writeBuf = new MemoryStream();
        }

        public GZipStream(Stream stream, CompressionLevel compressionLevel) : this(stream, compressionLevel, false) { }
        public GZipStream(Stream stream, CompressionLevel compressionLevel, bool leaveOpen)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            _stream = stream;
            _mode = CompressionMode.Compress;
            _level = compressionLevel;
            _leaveOpen = leaveOpen;
            _writeBuf = new MemoryStream();
        }

        public GZipStream(Stream stream, ZLibCompressionOptions compressionOptions, bool leaveOpen = false)
            : this(stream, compressionOptions != null && compressionOptions.CompressionLevel == 0 ? CompressionLevel.NoCompression : CompressionLevel.Optimal, leaveOpen) { }

        public Stream BaseStream => _stream;
        public override bool CanRead => !_disposed && _mode == CompressionMode.Decompress && _stream.CanRead;
        public override bool CanWrite => !_disposed && _mode == CompressionMode.Compress && _stream.CanWrite;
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
            if (_disposed) throw new ObjectDisposedException("GZipStream");
            if (_mode != CompressionMode.Compress) throw new InvalidOperationException("Cannot write to a Decompress stream.");
            _writeBuf.Write(buffer, offset, count);
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            byte[] tmp = new byte[buffer.Length];
            for (int i = 0; i < buffer.Length; i++) tmp[i] = buffer[i];
            Write(tmp, 0, tmp.Length);
        }

        public override void WriteByte(byte value)
        {
            if (_disposed) throw new ObjectDisposedException("GZipStream");
            if (_mode != CompressionMode.Compress) throw new InvalidOperationException("Cannot write to a Decompress stream.");
            _writeBuf.WriteByte(value);
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_disposed) throw new ObjectDisposedException("GZipStream");
            if (_mode != CompressionMode.Decompress) throw new InvalidOperationException("Cannot read from a Compress stream.");
            EnsureDecompressed();
            int avail = _readData.Length - _readPos;
            int toCopy = count < avail ? count : avail;
            for (int i = 0; i < toCopy; i++) buffer[offset + i] = _readData[_readPos + i];
            _readPos += toCopy;
            return toCopy;
        }

        public override int Read(Span<byte> buffer)
        {
            byte[] tmp = new byte[buffer.Length];
            int n = Read(tmp, 0, tmp.Length);
            for (int i = 0; i < n; i++) buffer[i] = tmp[i];
            return n;
        }

        public override int ReadByte()
        {
            byte[] b = new byte[1];
            return Read(b, 0, 1) == 1 ? b[0] : -1;
        }

        public override void CopyTo(Stream destination, int bufferSize)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            byte[] buf = new byte[bufferSize > 0 ? bufferSize : 81920];
            int n;
            while ((n = Read(buf, 0, buf.Length)) > 0) destination.Write(buf, 0, n);
        }

        public override void Flush()
        {
            if (_disposed) throw new ObjectDisposedException("GZipStream");
            _stream.Flush();
        }

        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            if (_disposed) throw new ObjectDisposedException("DeflateStream");
            if (Interlocked.CompareExchange(ref _activeAsyncOps, 1, 0) != 0)
                throw new InvalidOperationException("Concurrent async operations are not supported.");
            return FlushAsyncCore(cancellationToken);
        }

        private async Task FlushAsyncCore(CancellationToken cancellationToken)
        {
            try
            {
                if (_mode == CompressionMode.Compress && _writeBuf != null && _writeBuf.Length > 0)
                {
                    byte[] raw = _writeBuf.ToArray();
                    _writeBuf.SetLength(0);
                    byte[] compressed = DeflateCodec.Compress(raw, _level);
                    await _stream.WriteAsync(compressed, 0, compressed.Length, cancellationToken).ConfigureAwait(false);
                }
                await _stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                Interlocked.Exchange(ref _activeAsyncOps, 0);
            }
        }

        public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken) => base.CopyToAsync(destination, bufferSize, cancellationToken);
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => base.ReadAsync(buffer, offset, count, cancellationToken);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => base.ReadAsync(buffer, cancellationToken);

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (_disposed) throw new ObjectDisposedException("DeflateStream");
            if (_mode != CompressionMode.Compress) throw new InvalidOperationException("Cannot write to a Decompress stream.");
            if (Interlocked.CompareExchange(ref _activeAsyncOps, 1, 0) != 0)
                throw new InvalidOperationException("Concurrent async operations are not supported.");
            return WriteAsyncCore(buffer, offset, count, cancellationToken);
        }

        private async Task WriteAsyncCore(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            try
            {
                _writeBuf.Write(buffer, offset, count);
                if (_writeBuf.Length >= 8192)
                {
                    byte[] raw = _writeBuf.ToArray();
                    _writeBuf.SetLength(0);
                    byte[] block = DeflateStream.EncodeNonFinalStoredBlocks(raw);
                    await _stream.WriteAsync(block, 0, block.Length, cancellationToken).ConfigureAwait(false);
                }
            }
            finally
            {
                Interlocked.Exchange(ref _activeAsyncOps, 0);
            }
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            byte[] tmp = buffer.ToArray();
            return new ValueTask(WriteAsync(tmp, 0, tmp.Length, cancellationToken));
        }
        public override ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }

        private void EnsureDecompressed()
        {
            if (_readData != null) return;
            using var ms = new MemoryStream();
            byte[] buf = new byte[4096];
            int n;
            while ((n = _stream.Read(buf, 0, buf.Length)) != 0)
            {
                if (n < 0 || n > buf.Length) throw new InvalidDataException("Underlying stream returned an invalid read count.");
                ms.Write(buf, 0, n);
            }
            byte[] raw = ms.ToArray();
            if (raw.Length < 18 || raw[0] != 0x1F || raw[1] != 0x8B || raw[2] != 8)
                throw new InvalidDataException("Invalid GZip header.");

            int flags = raw[3];
            int pos = 10;
            if ((flags & 4) != 0) { int xlen = raw[pos] | (raw[pos + 1] << 8); pos += 2 + xlen; }
            if ((flags & 8) != 0) { while (pos < raw.Length && raw[pos] != 0) pos++; pos++; }
            if ((flags & 16) != 0) { while (pos < raw.Length && raw[pos] != 0) pos++; pos++; }
            if ((flags & 2) != 0) pos += 2;

            byte[] decompressed = DeflateCodec.Decompress(raw, pos, raw.Length - pos - 8);
            uint expectedCrc = raw[raw.Length - 8] | ((uint)raw[raw.Length - 7] << 8) | ((uint)raw[raw.Length - 6] << 16) | ((uint)raw[raw.Length - 5] << 24);
            uint actualCrc = DeflateCodec.ComputeCrc32(decompressed, 0, decompressed.Length);
            if (expectedCrc != actualCrc) throw new InvalidDataException("GZip CRC32 mismatch.");

            _readData = decompressed;
            _readPos = 0;
        }

        public override void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                if (_mode == CompressionMode.Compress && _writeBuf != null)
                {
                    byte[] raw = _writeBuf.ToArray();
                    byte[] compressed = DeflateCodec.Compress(raw, _level);
                    uint crc = DeflateCodec.ComputeCrc32(raw, 0, raw.Length);
                    uint isize = (uint)raw.Length;

                    byte[] header = new byte[] { 0x1F, 0x8B, 0x08, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x0A };
                    _stream.Write(header, 0, header.Length);
                    _stream.Write(compressed, 0, compressed.Length);
                    byte[] trailer = new byte[]
                    {
                        (byte)(crc & 0xFF), (byte)((crc >> 8) & 0xFF), (byte)((crc >> 16) & 0xFF), (byte)((crc >> 24) & 0xFF),
                        (byte)(isize & 0xFF), (byte)((isize >> 8) & 0xFF), (byte)((isize >> 16) & 0xFF), (byte)((isize >> 24) & 0xFF)
                    };
                    _stream.Write(trailer, 0, trailer.Length);
                    _stream.Flush();
                    _writeBuf.Dispose();
                    _writeBuf = null;
                }
                if (!_leaveOpen) _stream.Dispose();
            }
            base.Dispose();
        }
    }

    /// <summary>
    /// 标准 RFC 1950 ZLib 压缩/解压流（100% 对齐 .NET 11 System.IO.Compression.ZLibStream 同步 API，纯 C# 零 CRT）。
    /// </summary>
    public class ZLibStream : Stream
    {
        private readonly Stream _stream;
        private readonly CompressionMode _mode;
        private readonly CompressionLevel _level;
        private readonly bool _leaveOpen;
        private MemoryStream _writeBuf;
        private int _activeAsyncOps;
        private byte[] _readData;
        private int _readPos;
        private bool _disposed;

        public ZLibStream(Stream stream, CompressionMode mode) : this(stream, mode, false) { }
        public ZLibStream(Stream stream, CompressionMode mode, bool leaveOpen)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            _stream = stream;
            _mode = mode;
            _level = CompressionLevel.Optimal;
            _leaveOpen = leaveOpen;
            if (mode == CompressionMode.Compress) _writeBuf = new MemoryStream();
        }

        public ZLibStream(Stream stream, CompressionLevel compressionLevel) : this(stream, compressionLevel, false) { }
        public ZLibStream(Stream stream, CompressionLevel compressionLevel, bool leaveOpen)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            _stream = stream;
            _mode = CompressionMode.Compress;
            _level = compressionLevel;
            _leaveOpen = leaveOpen;
            _writeBuf = new MemoryStream();
        }

        public ZLibStream(Stream stream, ZLibCompressionOptions compressionOptions, bool leaveOpen = false)
            : this(stream, compressionOptions != null && compressionOptions.CompressionLevel == 0 ? CompressionLevel.NoCompression : CompressionLevel.Optimal, leaveOpen) { }

        public Stream BaseStream => _stream;
        public override bool CanRead => !_disposed && _mode == CompressionMode.Decompress && _stream.CanRead;
        public override bool CanWrite => !_disposed && _mode == CompressionMode.Compress && _stream.CanWrite;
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
            if (_disposed) throw new ObjectDisposedException("ZLibStream");
            if (_mode != CompressionMode.Compress) throw new InvalidOperationException("Cannot write to a Decompress stream.");
            _writeBuf.Write(buffer, offset, count);
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            byte[] tmp = new byte[buffer.Length];
            for (int i = 0; i < buffer.Length; i++) tmp[i] = buffer[i];
            Write(tmp, 0, tmp.Length);
        }

        public override void WriteByte(byte value)
        {
            if (_disposed) throw new ObjectDisposedException("ZLibStream");
            if (_mode != CompressionMode.Compress) throw new InvalidOperationException("Cannot write to a Decompress stream.");
            _writeBuf.WriteByte(value);
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_disposed) throw new ObjectDisposedException("ZLibStream");
            if (_mode != CompressionMode.Decompress) throw new InvalidOperationException("Cannot read from a Compress stream.");
            EnsureDecompressed();
            int avail = _readData.Length - _readPos;
            int toCopy = count < avail ? count : avail;
            for (int i = 0; i < toCopy; i++) buffer[offset + i] = _readData[_readPos + i];
            _readPos += toCopy;
            return toCopy;
        }

        public override int Read(Span<byte> buffer)
        {
            byte[] tmp = new byte[buffer.Length];
            int n = Read(tmp, 0, tmp.Length);
            for (int i = 0; i < n; i++) buffer[i] = tmp[i];
            return n;
        }

        public override int ReadByte()
        {
            byte[] b = new byte[1];
            return Read(b, 0, 1) == 1 ? b[0] : -1;
        }

        public override void CopyTo(Stream destination, int bufferSize)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            byte[] buf = new byte[bufferSize > 0 ? bufferSize : 81920];
            int n;
            while ((n = Read(buf, 0, buf.Length)) > 0) destination.Write(buf, 0, n);
        }

        public override void Flush()
        {
            if (_disposed) throw new ObjectDisposedException("ZLibStream");
            _stream.Flush();
        }

        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            if (_disposed) throw new ObjectDisposedException("DeflateStream");
            if (Interlocked.CompareExchange(ref _activeAsyncOps, 1, 0) != 0)
                throw new InvalidOperationException("Concurrent async operations are not supported.");
            return FlushAsyncCore(cancellationToken);
        }

        private async Task FlushAsyncCore(CancellationToken cancellationToken)
        {
            try
            {
                if (_mode == CompressionMode.Compress && _writeBuf != null && _writeBuf.Length > 0)
                {
                    byte[] raw = _writeBuf.ToArray();
                    _writeBuf.SetLength(0);
                    byte[] compressed = DeflateCodec.Compress(raw, _level);
                    await _stream.WriteAsync(compressed, 0, compressed.Length, cancellationToken).ConfigureAwait(false);
                }
                await _stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                Interlocked.Exchange(ref _activeAsyncOps, 0);
            }
        }

        public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken) => base.CopyToAsync(destination, bufferSize, cancellationToken);
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => base.ReadAsync(buffer, offset, count, cancellationToken);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => base.ReadAsync(buffer, cancellationToken);

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (_disposed) throw new ObjectDisposedException("DeflateStream");
            if (_mode != CompressionMode.Compress) throw new InvalidOperationException("Cannot write to a Decompress stream.");
            if (Interlocked.CompareExchange(ref _activeAsyncOps, 1, 0) != 0)
                throw new InvalidOperationException("Concurrent async operations are not supported.");
            return WriteAsyncCore(buffer, offset, count, cancellationToken);
        }

        private async Task WriteAsyncCore(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            try
            {
                _writeBuf.Write(buffer, offset, count);
                if (_writeBuf.Length >= 8192)
                {
                    byte[] raw = _writeBuf.ToArray();
                    _writeBuf.SetLength(0);
                    byte[] block = DeflateStream.EncodeNonFinalStoredBlocks(raw);
                    await _stream.WriteAsync(block, 0, block.Length, cancellationToken).ConfigureAwait(false);
                }
            }
            finally
            {
                Interlocked.Exchange(ref _activeAsyncOps, 0);
            }
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            byte[] tmp = buffer.ToArray();
            return new ValueTask(WriteAsync(tmp, 0, tmp.Length, cancellationToken));
        }
        public override ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }

        private void EnsureDecompressed()
        {
            if (_readData != null) return;
            using var ms = new MemoryStream();
            byte[] buf = new byte[4096];
            int n;
            while ((n = _stream.Read(buf, 0, buf.Length)) != 0)
            {
                if (n < 0 || n > buf.Length) throw new InvalidDataException("Underlying stream returned an invalid read count.");
                ms.Write(buf, 0, n);
            }
            byte[] raw = ms.ToArray();
            if (raw.Length < 6 || (raw[0] & 0x0F) != 8 || (((raw[0] << 8) | raw[1]) % 31) != 0)
                throw new InvalidDataException("Invalid ZLib header.");

            int pos = (raw[1] & 0x20) != 0 ? 6 : 2;
            byte[] decompressed = DeflateCodec.Decompress(raw, pos, raw.Length - pos - 4);
            uint expectedAdler = ((uint)raw[raw.Length - 4] << 24) | ((uint)raw[raw.Length - 3] << 16) | ((uint)raw[raw.Length - 2] << 8) | raw[raw.Length - 1];
            uint actualAdler = DeflateCodec.ComputeAdler32(decompressed, 0, decompressed.Length);
            if (expectedAdler != actualAdler) throw new InvalidDataException("ZLib Adler-32 checksum mismatch.");

            _readData = decompressed;
            _readPos = 0;
        }

        public override void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                if (_mode == CompressionMode.Compress && _writeBuf != null)
                {
                    byte[] raw = _writeBuf.ToArray();
                    byte[] compressed = DeflateCodec.Compress(raw, _level);
                    uint adler = DeflateCodec.ComputeAdler32(raw, 0, raw.Length);

                    byte[] header = new byte[] { 0x78, 0x9C };
                    _stream.Write(header, 0, header.Length);
                    _stream.Write(compressed, 0, compressed.Length);
                    byte[] trailer = new byte[]
                    {
                        (byte)((adler >> 24) & 0xFF), (byte)((adler >> 16) & 0xFF), (byte)((adler >> 8) & 0xFF), (byte)(adler & 0xFF)
                    };
                    _stream.Write(trailer, 0, trailer.Length);
                    _stream.Flush();
                    _writeBuf.Dispose();
                    _writeBuf = null;
                }
                if (!_leaveOpen) _stream.Dispose();
            }
            base.Dispose();
        }
    }
}
