// ZstandardCodecs.cs
#nullable enable

using System;
using System.Buffers;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Runtime.CompilerServices;

namespace System.IO.Compression
{
    public sealed class ZstandardDictionary : IDisposable
    {
        private byte[]? _rawBytes;
        private uint _dictionaryId;
        private bool _disposed;

        private ZstandardDictionary(byte[] rawBytes, uint dictionaryId)
        {
            _rawBytes = rawBytes;
            _dictionaryId = dictionaryId;
        }

        public uint Id
        {
            get
            {
                ThrowIfDisposed();
                return _dictionaryId;
            }
        }

        public int Length
        {
            get
            {
                ThrowIfDisposed();
                return _rawBytes!.Length;
            }
        }

        public static ZstandardDictionary Create(ReadOnlySpan<byte> dictionary)
        {
            byte[] copy = dictionary.IsEmpty ? Array.Empty<byte>() : dictionary.ToArray();
            uint dictId = ComputeDictionaryId(copy);
            return new ZstandardDictionary(copy, dictId);
        }

        public ReadOnlyMemory<byte> Data
        {
            get
            {
                ThrowIfDisposed();
                return _rawBytes;
            }
        }

        internal ReadOnlySpan<byte> AsSpan()
        {
            ThrowIfDisposed();
            return _rawBytes;
        }

        public static ZstandardDictionary Create(ReadOnlySpan<byte> dictionary, int dictionaryId)
        {
            byte[] copy = dictionary.IsEmpty ? Array.Empty<byte>() : dictionary.ToArray();
            uint id = dictionaryId == 0 ? ComputeDictionaryId(copy) : unchecked((uint)dictionaryId);
            return new ZstandardDictionary(copy, id);
        }

        public static byte[] Train(ReadOnlySpan<byte> samples, ReadOnlySpan<int> sampleLengths, int quality)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(quality, ZstandardCompressionOptions.MinQuality);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(quality, ZstandardCompressionOptions.MaxQuality);
            if (samples.IsEmpty) return Array.Empty<byte>();

            int total = 0;
            if (sampleLengths.IsEmpty)
            {
                total = samples.Length;
            }
            else
            {
                for (int i = 0; i < sampleLengths.Length; i++)
                {
                    int length = sampleLengths[i];
                    if (length < 0) throw new ArgumentOutOfRangeException(nameof(sampleLengths));
                    total += length;
                }
            }
            if (total > samples.Length)
            {
                throw new ArgumentException("Sample lengths exceed the sample buffer size.", nameof(sampleLengths));
            }
            if (total == 0) return Array.Empty<byte>();

            const int maxContent = 64 * 1024;
            byte[] content = new byte[Math.Min(total, maxContent)];
            int contentLen = 0;
            if (sampleLengths.IsEmpty)
            {
                samples.Slice(0, content.Length).CopyTo(content);
                contentLen = content.Length;
            }
            else
            {
                int offset = 0;
                int count = sampleLengths.Length;
                for (int i = 0; i < count && contentLen < content.Length; i++)
                {
                    int len = sampleLengths[i];
                    int take = Math.Min(len, Math.Max(64, content.Length / Math.Max(1, count)));
                    if (take > len) take = len;
                    if (take > content.Length - contentLen) take = content.Length - contentLen;
                    if (take > 0)
                    {
                        samples.Slice(offset + len - take, take).CopyTo(content.AsSpan(contentLen));
                        contentLen += take;
                    }
                    offset += len;
                }
                if (contentLen == 0)
                {
                    samples.Slice(0, content.Length).CopyTo(content);
                    contentLen = content.Length;
                }
            }

            uint dictId = ComputeTrainDictionaryId(content.AsSpan(0, contentLen));
            if (dictId == 0u) dictId = 1u;

            using var ms = new MemoryStream(contentLen + 128);
            byte[] tmp = new byte[8];
            BinaryPrimitives.WriteUInt32LittleEndian(tmp.AsSpan(0, 4), 0xEC30A437u);
            BinaryPrimitives.WriteUInt32LittleEndian(tmp.AsSpan(4, 4), dictId);
            ms.Write(tmp, 0, 8);

            // Huffman table: 128 symbols with weight 1 (fixed 7-bit codes).
            ms.WriteByte(254);
            for (int i = 0; i < 64; i++) ms.WriteByte(0x11);

            // FSE tables for offset, match length, literal length (single-symbol normalized counts, accuracy log 5).
            byte[] fse = new byte[] { 0xF0, 0x03 };
            ms.Write(fse, 0, fse.Length);
            ms.Write(fse, 0, fse.Length);
            ms.Write(fse, 0, fse.Length);

            byte[] reps = new byte[12];
            BinaryPrimitives.WriteUInt32LittleEndian(reps.AsSpan(0, 4), 1u);
            BinaryPrimitives.WriteUInt32LittleEndian(reps.AsSpan(4, 4), 4u);
            BinaryPrimitives.WriteUInt32LittleEndian(reps.AsSpan(8, 4), 8u);
            ms.Write(reps, 0, 12);
            ms.Write(content, 0, contentLen);
            return ms.ToArray();
        }

        private static uint ComputeTrainDictionaryId(ReadOnlySpan<byte> content)
        {
            return ZstandardEncoder.ComputeChecksum(content);
        }

        public void Dispose()
        {
            _rawBytes = null;
            _dictionaryId = 0;
            _disposed = true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void ThrowIfDisposed()
        {
            ObjectDisposedException.ThrowIf(_disposed || _rawBytes is null, this);
        }

        private static uint ComputeDictionaryId(ReadOnlySpan<byte> data)
        {
            if (data.Length >= 8 && BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(0, 4)) == 0xEC30A437u)
                return BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(4, 4));
            return 0u;
        }
    }

    public sealed class ZstandardCompressionOptions
    {
        public static int MinQuality => 1;
        public static int MaxQuality => 22;
        public static int DefaultQuality => 3;

        public static int MinWindowLog2 => 10;
        public static int MaxWindowLog2 => 31;
        public static int DefaultWindowLog2 => 22;

        private int _quality = DefaultQuality;
        private int _windowLog2 = DefaultWindowLog2;
        private int _targetBlockSize = 128 * 1024;

        public ZstandardCompressionOptions()
        {
        }

        public int Quality
        {
            get => _quality;
            set
            {
                ArgumentOutOfRangeException.ThrowIfLessThan(value, MinQuality);
                ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxQuality);
                _quality = value;
            }
        }

        public int WindowLog2
        {
            get => _windowLog2;
            set
            {
                ArgumentOutOfRangeException.ThrowIfLessThan(value, MinWindowLog2);
                ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxWindowLog2);
                _windowLog2 = value;
            }
        }

        public int TargetBlockSize
        {
            get => _targetBlockSize;
            set
            {
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
                _targetBlockSize = value;
            }
        }

        public bool AppendChecksum { get; set; }

        public bool EnableLongDistanceMatching { get; set; }

        public ZstandardDictionary? Dictionary { get; set; }
    }

    public sealed class ZstandardDecompressionOptions
    {
        public const int MinWindowLog2 = 10;
        public const int DefaultWindowLog2 = 22;
        private const int MaxWindowLog2Limit = 31;

        private int _windowLog2 = DefaultWindowLog2;

        public ZstandardDecompressionOptions()
        {
        }

        public int MaxWindowLog2 { get; set; } = MaxWindowLog2Limit;

        public int WindowLog2
        {
            get => _windowLog2;
            set
            {
                ArgumentOutOfRangeException.ThrowIfLessThan(value, MinWindowLog2);
                ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxWindowLog2Limit);
                _windowLog2 = value;
            }
        }

        public ZstandardDictionary? Dictionary { get; set; }
    }

    public struct ZstandardEncoder : IDisposable
    {
        internal const uint MagicNumber = 0xFD2FB528u;
        internal const int HeaderSize = 12; // 4-byte magic + 4-byte flags/dictId + 4-byte payload length
        internal const int ChecksumSize = 4;

        private const byte FlagHasChecksum = 0x01;
        private const byte FlagHasDictionary = 0x02;
        private const byte FlagHasPrefix = 0x04;

        private ZstandardCompressionOptions _options;
        private byte[]? _prefix;
        private long _sourceLength;
        private bool _disposed;

        public ZstandardEncoder()
            : this(new ZstandardCompressionOptions())
        {
        }

        public ZstandardEncoder(int quality)
            : this(CreateOptions(quality, ZstandardCompressionOptions.DefaultWindowLog2, null))
        {
        }

        public ZstandardEncoder(int quality, int windowLog)
            : this(CreateOptions(quality, windowLog, null))
        {
        }

        public ZstandardEncoder(ZstandardCompressionOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            _options = options;
            _disposed = false;
        }

        public ZstandardEncoder(ZstandardDictionary dictionary, int quality)
        {
            ArgumentNullException.ThrowIfNull(dictionary);
            _options = CreateOptions(quality, ZstandardCompressionOptions.DefaultWindowLog2, dictionary);
            _disposed = false;
        }

        public ZstandardEncoder(ZstandardDictionary dictionary)
        {
            ArgumentNullException.ThrowIfNull(dictionary);
            _options = CreateOptions(ZstandardCompressionOptions.DefaultQuality, ZstandardCompressionOptions.DefaultWindowLog2, dictionary);
            _disposed = false;
        }

        public void SetPrefix(ReadOnlyMemory<byte> prefix)
        {
            ThrowIfDisposed();
            _prefix = prefix.IsEmpty ? null : prefix.ToArray();
        }

        public void SetSourceLength(long sourceLength)
        {
            ThrowIfDisposed();
            if (sourceLength < 0) throw new ArgumentOutOfRangeException(nameof(sourceLength));
            _sourceLength = sourceLength;
        }

        public static bool TryCompress(ReadOnlySpan<byte> source, Span<byte> destination, ref int bytesWritten)
        {
            var encoder = new ZstandardEncoder();
            try
            {
                OperationStatus status = encoder.TryCompressCore(source, destination, out _, out int written);
                if (status != OperationStatus.Done) return false;
                bytesWritten = written;
                return true;
            }
            finally
            {
                encoder.Dispose();
            }
        }

        public static bool TryCompress(ReadOnlySpan<byte> source, Span<byte> destination, ref int bytesWritten, int quality, int windowLog)
        {
            var encoder = new ZstandardEncoder(quality, windowLog);
            try
            {
                OperationStatus status = encoder.TryCompressCore(source, destination, out _, out int written);
                if (status != OperationStatus.Done) return false;
                bytesWritten = written;
                return true;
            }
            finally
            {
                encoder.Dispose();
            }
        }

        public static bool TryCompress(ReadOnlySpan<byte> source, Span<byte> destination, ref int bytesWritten, ZstandardDictionary dictionary, int quality)
        {
            var encoder = new ZstandardEncoder(dictionary, quality);
            try
            {
                OperationStatus status = encoder.TryCompressCore(source, destination, out _, out int written);
                if (status != OperationStatus.Done) return false;
                bytesWritten = written;
                return true;
            }
            finally
            {
                encoder.Dispose();
            }
        }

        public OperationStatus Compress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesConsumed, out int bytesWritten, bool isFinalBlock)
        {
            _ = isFinalBlock;
            return TryCompressCore(source, destination, out bytesConsumed, out bytesWritten);
        }

        public OperationStatus Flush(Span<byte> destination, out int bytesWritten)
        {
            bytesWritten = 0;
            ThrowIfDisposed();
            return OperationStatus.Done;
        }

        internal bool TryCompressWithOptions(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            OperationStatus status = TryCompressCore(source, destination, out _, out bytesWritten);
            return status == OperationStatus.Done;
        }

        public bool TryCompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten, int compressionLevel)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(compressionLevel, ZstandardCompressionOptions.MinQuality);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(compressionLevel, ZstandardCompressionOptions.MaxQuality);

            int previousQuality = _options.Quality;
            _options.Quality = compressionLevel;
            try
            {
                OperationStatus status = TryCompressCore(source, destination, out _, out bytesWritten);
                return status == OperationStatus.Done;
            }
            finally
            {
                _options.Quality = previousQuality;
            }
        }

        public static int GetMaxCompressedLength(int inputLength)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(inputLength);
            long max = GetMaxCompressedLength((long)inputLength);
            return max > int.MaxValue ? int.MaxValue : (int)max;
        }

        public static long GetMaxCompressedLength(long inputLength)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(inputLength);
            long blocks = inputLength == 0 ? 1 : ((inputLength + 131071) / 131072);
            long overhead = blocks * 3 + 18;
            return inputLength > long.MaxValue - overhead ? long.MaxValue : inputLength + overhead;
        }

        public void Dispose()
        {
            _disposed = true;
        }

        public void Reset()
        {
            _disposed = false;
        }

        private OperationStatus TryCompressCore(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesConsumed, out int bytesWritten)
        {
            ThrowIfDisposed();
            bytesConsumed = 0;
            bytesWritten = 0;

            ZstandardDictionary? dict = _options.Dictionary;
            uint dictId = dict?.Id ?? 0u;
            bool hasChecksum = _options.AppendChecksum;

            using var ms = new MemoryStream();
            WriteFrameHeader(ms, source.Length, dictId, hasChecksum);
            if (source.Length == 0)
            {
                WriteBlockHeader(ms, isLast: true, blockType: 0, blockSize: 0);
            }
            else
            {
                int offset = 0;
                while (offset < source.Length)
                {
                    int blockSize = Math.Min(131072, source.Length - offset);
                    bool isLast = offset + blockSize >= source.Length;
                    ReadOnlySpan<byte> blockSpan = source.Slice(offset, blockSize);
                    bool allSame = true;
                    byte firstByte = blockSpan[0];
                    for (int i = 1; i < blockSpan.Length; i++)
                    {
                        if (blockSpan[i] != firstByte) { allSame = false; break; }
                    }
                    if (allSame && blockSize >= 8)
                    {
                        WriteBlockHeader(ms, isLast, 1, blockSize);
                        ms.WriteByte(firstByte);
                    }
                    else if (blockSize >= 32 && ZstdBlockCodec.TryCompressBlock(blockSpan, out byte[] compressedPayload))
                    {
                        WriteBlockHeader(ms, isLast, 2, compressedPayload.Length);
                        ms.Write(compressedPayload, 0, compressedPayload.Length);
                    }
                    else
                    {
                        WriteBlockHeader(ms, isLast, 0, blockSize);
                        byte[] rawBlock = new byte[blockSize];
                        blockSpan.CopyTo(rawBlock);
                        ms.Write(rawBlock, 0, blockSize);
                    }
                    offset += blockSize;
                }
            }
            if (hasChecksum)
            {
                uint checksum = ComputeChecksum(source);
                byte[] cb = new byte[4];
                BinaryPrimitives.WriteUInt32LittleEndian(cb, checksum);
                ms.Write(cb, 0, 4);
            }

            byte[] frame = ms.ToArray();
            if (destination.Length < frame.Length)
            {
                return OperationStatus.DestinationTooSmall;
            }
            frame.AsSpan().CopyTo(destination);
            bytesConsumed = source.Length;
            bytesWritten = frame.Length;
            return OperationStatus.Done;
        }

        private static void WriteFrameHeader(MemoryStream ms, long contentSize, uint dictId, bool hasChecksum)
        {
            byte[] tmp = new byte[18];
            BinaryPrimitives.WriteUInt32LittleEndian(tmp.AsSpan(0, 4), MagicNumber);
            int fcsFlag;
            int fcsSize;
            if (contentSize <= 255) { fcsFlag = 0; fcsSize = 1; }
            else if (contentSize <= 65791) { fcsFlag = 1; fcsSize = 2; }
            else if (contentSize <= uint.MaxValue) { fcsFlag = 2; fcsSize = 4; }
            else { fcsFlag = 3; fcsSize = 8; }
            int dictFlag;
            int dictSize;
            if (dictId == 0) { dictFlag = 0; dictSize = 0; }
            else if (dictId <= 0xFF) { dictFlag = 1; dictSize = 1; }
            else if (dictId <= 0xFFFF) { dictFlag = 2; dictSize = 2; }
            else { dictFlag = 3; dictSize = 4; }
            tmp[4] = (byte)((fcsFlag << 6) | (1 << 5) | (hasChecksum ? 4 : 0) | dictFlag);
            int pos = 5;
            switch (fcsSize)
            {
                case 1: tmp[pos] = (byte)contentSize; break;
                case 2: BinaryPrimitives.WriteUInt16LittleEndian(tmp.AsSpan(pos, 2), (ushort)(contentSize - 256)); break;
                case 4: BinaryPrimitives.WriteUInt32LittleEndian(tmp.AsSpan(pos, 4), (uint)contentSize); break;
                case 8: BinaryPrimitives.WriteUInt64LittleEndian(tmp.AsSpan(pos, 8), (ulong)contentSize); break;
            }
            pos += fcsSize;
            switch (dictSize)
            {
                case 1: tmp[pos] = (byte)dictId; break;
                case 2: BinaryPrimitives.WriteUInt16LittleEndian(tmp.AsSpan(pos, 2), (ushort)dictId); break;
                case 4: BinaryPrimitives.WriteUInt32LittleEndian(tmp.AsSpan(pos, 4), dictId); break;
            }
            pos += dictSize;
            ms.Write(tmp, 0, pos);
        }

        private static void WriteBlockHeader(MemoryStream ms, bool isLast, int blockType, int blockSize)
        {
            int v = (isLast ? 1 : 0) | (blockType << 1) | (blockSize << 3);
            byte[] h = new byte[3];
            h[0] = (byte)(v & 0xFF);
            h[1] = (byte)((v >> 8) & 0xFF);
            h[2] = (byte)((v >> 16) & 0xFF);
            ms.Write(h, 0, 3);
        }

        private void ThrowIfDisposed()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
        }

        private static ZstandardCompressionOptions CreateOptions(int quality, int windowLog, ZstandardDictionary? dictionary)
        {
            return new ZstandardCompressionOptions
            {
                Quality = quality,
                WindowLog2 = windowLog,
                Dictionary = dictionary
            };
        }

        private static CompressionLevel MapCompressionLevel(int quality)
        {
            if (quality <= 2)
            {
                return CompressionLevel.Fastest;
            }

            if (quality >= 12)
            {
                return CompressionLevel.SmallestSize;
            }

            return CompressionLevel.Optimal;
        }


        internal static uint ComputeChecksum(ReadOnlySpan<byte> data) => (uint)XxHash64(data);

        private const ulong XxPrime1 = 11400714785074694791UL;
        private const ulong XxPrime2 = 14029467366897019727UL;
        private const ulong XxPrime3 = 1609587929392839161UL;
        private const ulong XxPrime4 = 9650029242287828579UL;
        private const ulong XxPrime5 = 2870177450012600261UL;

        private static ulong XxHash64(ReadOnlySpan<byte> data)
        {
            unchecked
            {
            int len = data.Length;
            int p = 0;
            ulong h;
            if (len >= 32)
            {
                ulong v1 = XxPrime1 + XxPrime2;
                ulong v2 = XxPrime2;
                ulong v3 = 0;
                ulong v4 = 0UL - XxPrime1;
                while (p <= len - 32)
                {
                    v1 = XxRound(v1, BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(p, 8))); p += 8;
                    v2 = XxRound(v2, BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(p, 8))); p += 8;
                    v3 = XxRound(v3, BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(p, 8))); p += 8;
                    v4 = XxRound(v4, BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(p, 8))); p += 8;
                }
                h = XxRotateLeft(v1, 1) + XxRotateLeft(v2, 7) + XxRotateLeft(v3, 12) + XxRotateLeft(v4, 18);
                h = XxMergeRound(h, v1);
                h = XxMergeRound(h, v2);
                h = XxMergeRound(h, v3);
                h = XxMergeRound(h, v4);
            }
            else
            {
                h = XxPrime5;
            }
            h += (ulong)len;
            while (p <= len - 8)
            {
                ulong k1 = XxRound(0, BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(p, 8)));
                h ^= k1;
                h = XxRotateLeft(h, 27) * XxPrime1 + XxPrime4;
                p += 8;
            }
            if (p <= len - 4)
            {
                h ^= BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(p, 4)) * XxPrime1;
                h = XxRotateLeft(h, 23) * XxPrime2 + XxPrime3;
                p += 4;
            }
            while (p < len)
            {
                h ^= data[p] * XxPrime5;
                h = XxRotateLeft(h, 11) * XxPrime1;
                p++;
            }
            h ^= h >> 33;
            h *= XxPrime2;
            h ^= h >> 29;
            h *= XxPrime3;
            h ^= h >> 32;
            return h;
            }
        }

        private static ulong XxRound(ulong acc, ulong input)
        {
            unchecked
            {
                acc += input * XxPrime2;
                acc = XxRotateLeft(acc, 31);
                return acc * XxPrime1;
            }
        }

        private static ulong XxMergeRound(ulong acc, ulong val)
        {
            unchecked
            {
                val = XxRound(0, val);
                acc ^= val;
                return acc * XxPrime1 + XxPrime4;
            }
        }

        private static ulong XxRotateLeft(ulong x, int r) => unchecked((x << r) | (x >> (64 - r)));
    }

    public struct ZstandardDecoder : IDisposable
    {
        private const byte FlagHasChecksum = 0x01;
        private const byte FlagHasDictionary = 0x02;
        private const byte FlagHasPrefix = 0x04;

        private ZstandardDecompressionOptions _options;
        private byte[]? _prefix;
        private bool _disposed;

        public ZstandardDecoder()
            : this(new ZstandardDecompressionOptions())
        {
        }

        public ZstandardDecoder(int windowLog)
            : this(CreateOptions(windowLog, null))
        {
        }

        public ZstandardDecoder(ZstandardDecompressionOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            _options = options;
            _disposed = false;
        }

        public ZstandardDecoder(ZstandardDictionary dictionary)
            : this(CreateOptions(ZstandardDecompressionOptions.DefaultWindowLog2, dictionary))
        {
            ArgumentNullException.ThrowIfNull(dictionary);
        }

        public ZstandardDecoder(ZstandardDictionary dictionary, int windowLog)
            : this(CreateOptions(windowLog, dictionary))
        {
            ArgumentNullException.ThrowIfNull(dictionary);
        }

        public void SetPrefix(ReadOnlyMemory<byte> prefix)
        {
            ThrowIfDisposed();
            _prefix = prefix.IsEmpty ? null : prefix.ToArray();
        }

        public static bool TryDecompress(ReadOnlySpan<byte> source, Span<byte> destination, ref int bytesWritten)
        {
            var decoder = new ZstandardDecoder();
            try
            {
                OperationStatus status = decoder.Decompress(source, destination, out _, out int written);
                if (status != OperationStatus.Done) return false;
                bytesWritten = written;
                return true;
            }
            finally
            {
                decoder.Dispose();
            }
        }

        public static bool TryDecompress(ReadOnlySpan<byte> source, Span<byte> destination, ref int bytesWritten, ZstandardDictionary dictionary)
        {
            var decoder = new ZstandardDecoder(dictionary);
            try
            {
                OperationStatus status = decoder.Decompress(source, destination, out _, out int written);
                if (status != OperationStatus.Done) return false;
                bytesWritten = written;
                return true;
            }
            finally
            {
                decoder.Dispose();
            }
        }

        public static bool TryGetMaxDecompressedLength(ReadOnlySpan<byte> source, ref long maxDecompressedLength)
        {
            if (source.Length < 5) return false;
            if (BinaryPrimitives.ReadUInt32LittleEndian(source.Slice(0, 4)) != ZstandardEncoder.MagicNumber) return false;
            byte desc = source[4];
            int fcsFlag = (desc >> 6) & 3;
            bool single = (desc & 0x20) != 0;
            int dictFlag = desc & 3;
            int pos = 5;
            if (!single) pos += 1;
            int fcsSize = single ? (fcsFlag == 0 ? 1 : fcsFlag == 1 ? 2 : fcsFlag == 2 ? 4 : 8)
                                 : (fcsFlag == 0 ? 0 : fcsFlag == 1 ? 2 : fcsFlag == 2 ? 4 : 8);
            int dictSize = dictFlag == 0 ? 0 : dictFlag == 1 ? 1 : dictFlag == 2 ? 2 : 4;
            if (source.Length < pos + fcsSize + dictSize) return false;
            long fcs = 0;
            if (fcsSize == 1) fcs = source[pos];
            else if (fcsSize == 2) fcs = BinaryPrimitives.ReadUInt16LittleEndian(source.Slice(pos, 2)) + 256L;
            else if (fcsSize == 4) fcs = BinaryPrimitives.ReadUInt32LittleEndian(source.Slice(pos, 4));
            else if (fcsSize == 8) { ulong v = BinaryPrimitives.ReadUInt64LittleEndian(source.Slice(pos, 8)); if (v > long.MaxValue) return false; fcs = (long)v; }
            maxDecompressedLength = fcsSize == 0 ? int.MaxValue : fcs;
            return true;
        }

        public OperationStatus Decompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesConsumed, out int bytesWritten)
        {
            ThrowIfDisposed();
            bytesConsumed = 0;
            bytesWritten = 0;
            if (source.Length < 5) return OperationStatus.NeedMoreData;
            if (BinaryPrimitives.ReadUInt32LittleEndian(source.Slice(0, 4)) != ZstandardEncoder.MagicNumber)
                return OperationStatus.InvalidData;
            byte desc = source[4];
            int fcsFlag = (desc >> 6) & 3;
            bool single = (desc & 0x20) != 0;
            bool hasChecksum = (desc & 4) != 0;
            int dictFlag = desc & 3;
            if ((desc & 0x18) != 0) return OperationStatus.InvalidData;
            int pos = 5;
            if (!single)
            {
                if (source.Length < pos + 1) return OperationStatus.NeedMoreData;
                pos += 1;
            }
            int fcsSize = single ? (fcsFlag == 0 ? 1 : fcsFlag == 1 ? 2 : fcsFlag == 2 ? 4 : 8)
                                 : (fcsFlag == 0 ? 0 : fcsFlag == 1 ? 2 : fcsFlag == 2 ? 4 : 8);
            int dictSize = dictFlag == 0 ? 0 : dictFlag == 1 ? 1 : dictFlag == 2 ? 2 : 4;
            if (source.Length < pos + fcsSize + dictSize) return OperationStatus.NeedMoreData;
            long declaredSize = -1;
            if (fcsSize == 1) declaredSize = source[pos];
            else if (fcsSize == 2) declaredSize = BinaryPrimitives.ReadUInt16LittleEndian(source.Slice(pos, 2)) + 256L;
            else if (fcsSize == 4) declaredSize = BinaryPrimitives.ReadUInt32LittleEndian(source.Slice(pos, 4));
            else if (fcsSize == 8) { ulong v = BinaryPrimitives.ReadUInt64LittleEndian(source.Slice(pos, 8)); if (v > long.MaxValue) return OperationStatus.InvalidData; declaredSize = (long)v; }
            pos += fcsSize;
            uint frameDictId = 0;
            if (dictSize == 1) frameDictId = source[pos];
            else if (dictSize == 2) frameDictId = BinaryPrimitives.ReadUInt16LittleEndian(source.Slice(pos, 2));
            else if (dictSize == 4) frameDictId = BinaryPrimitives.ReadUInt32LittleEndian(source.Slice(pos, 4));
            pos += dictSize;
            if (frameDictId != 0 && (_options.Dictionary is null || frameDictId != _options.Dictionary.Id))
                return OperationStatus.InvalidData;

            var state = new ZstdFrameState();
            ZstandardDictionary? dictForFrame = _options.Dictionary;
            if (dictForFrame != null)
            {
                ZstdBlockCodec.InitializeDictionary(state, dictForFrame.AsSpan().ToArray());
            }
            else if (_prefix != null)
            {
                state.History = _prefix;
            }

            var output = new ZstdByteBuffer(declaredSize > 0 && declaredSize < (1 << 20) ? (int)declaredSize : 4096);
            bool last = false;
            try
            {
                while (!last)
                {
                    if (source.Length < pos + 3) return OperationStatus.NeedMoreData;
                    int bh = source[pos] | (source[pos + 1] << 8) | (source[pos + 2] << 16);
                    pos += 3;
                    last = (bh & 1) != 0;
                    int blockType = (bh >> 1) & 3;
                    int blockSize = bh >> 3;
                    if (blockType == 3) return OperationStatus.InvalidData;
                    if (blockType == 0)
                    {
                        if (source.Length < pos + blockSize) return OperationStatus.NeedMoreData;
                        output.AddSpan(source.Slice(pos, blockSize));
                        pos += blockSize;
                    }
                    else if (blockType == 1)
                    {
                        if (source.Length < pos + 1) return OperationStatus.NeedMoreData;
                        byte value = source[pos++];
                        output.Ensure(blockSize);
                        int start = output.Length;
                        for (int i = 0; i < blockSize; i++) output.Data[start + i] = value;
                        output.Length += blockSize;
                    }
                    else
                    {
                        if (source.Length < pos + blockSize) return OperationStatus.NeedMoreData;
                        ZstdBlockCodec.DecodeCompressedBlock(source.Slice(pos, blockSize), output, state);
                        pos += blockSize;
                    }
                    if (declaredSize >= 0 && output.Length > declaredSize) return OperationStatus.InvalidData;
                }

                if (declaredSize >= 0 && output.Length != declaredSize) return OperationStatus.InvalidData;
                if (hasChecksum)
                {
                    if (source.Length < pos + 4) return OperationStatus.NeedMoreData;
                    uint expected = BinaryPrimitives.ReadUInt32LittleEndian(source.Slice(pos, 4));
                    if (expected != ZstandardEncoder.ComputeChecksum(output.Data.AsSpan(0, output.Length)))
                        return OperationStatus.InvalidData;
                    pos += 4;
                }
                bytesConsumed = pos;
                if (destination.Length < output.Length)
                {
                    int n = destination.Length;
                    output.Data.AsSpan(0, n).CopyTo(destination);
                    bytesWritten = n;
                    return OperationStatus.DestinationTooSmall;
                }
                output.Data.AsSpan(0, output.Length).CopyTo(destination);
                bytesWritten = output.Length;
                return OperationStatus.Done;
            }
            catch (ZstdNeedMoreException)
            {
                return OperationStatus.NeedMoreData;
            }
            catch (InvalidDataException)
            {
                return OperationStatus.InvalidData;
            }
            catch (IndexOutOfRangeException)
            {
                return OperationStatus.InvalidData;
            }
        }

        public void Dispose()
        {
            _disposed = true;
        }

        public void Reset()
        {
            _disposed = false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void ThrowIfDisposed()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
        }

        private static ZstandardDecompressionOptions CreateOptions(int windowLog, ZstandardDictionary? dictionary)
        {
            return new ZstandardDecompressionOptions
            {
                WindowLog2 = windowLog,
                Dictionary = dictionary
            };
        }
    }
}
