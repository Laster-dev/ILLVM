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

        public static ZstandardDictionary Create(ReadOnlySpan<byte> dictionary, int quality)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(quality, ZstandardCompressionOptions.MinQuality);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(quality, ZstandardCompressionOptions.MaxQuality);
            byte[] copy = dictionary.IsEmpty ? Array.Empty<byte>() : dictionary.ToArray();
            uint dictId = ComputeDictionaryId(copy);
            return new ZstandardDictionary(copy, dictId);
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

        public int MaxWindowLog2 { get; set; } = 0;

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

        private sealed class EncoderState
        {
            public ZstandardCompressionOptions Options;
            public byte[]? Prefix;
            public bool PrefixSet;
            public long SourceLength = -1;
            public bool Started;
            public bool Finished;
            public bool MultiStep;
            public bool HeaderWritten;
            public bool Disposed;
            public MemoryStream? PendingInput;
            public MemoryStream? ChecksumInput;

            public EncoderState(ZstandardCompressionOptions options)
            {
                Options = options;
            }
        }

        private EncoderState? _state;

        private EncoderState GetState()
        {
            _state ??= new EncoderState(new ZstandardCompressionOptions());
            return _state;
        }

        public ZstandardEncoder()
            : this(new ZstandardCompressionOptions())
        {
        }

        public ZstandardEncoder(int quality)
            : this(CreateOptions(quality, ZstandardCompressionOptions.DefaultWindowLog2, null))
        {
        }

        public ZstandardEncoder(int quality, int windowLog2)
            : this(CreateOptions(quality, windowLog2, null))
        {
        }

        public ZstandardEncoder(ZstandardCompressionOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            _state = new EncoderState(options);
        }

        public ZstandardEncoder(ZstandardDictionary dictionary, int windowLog2)
        {
            ArgumentNullException.ThrowIfNull(dictionary);
            _state = new EncoderState(CreateOptions(ZstandardCompressionOptions.DefaultQuality, windowLog2, dictionary));
        }

        public ZstandardEncoder(ZstandardDictionary dictionary)
        {
            ArgumentNullException.ThrowIfNull(dictionary);
            _state = new EncoderState(CreateOptions(ZstandardCompressionOptions.DefaultQuality, ZstandardCompressionOptions.DefaultWindowLog2, dictionary));
        }

        public void SetPrefix(ReadOnlyMemory<byte> prefix)
        {
            EncoderState s = GetState();
            ThrowIfDisposed(s);
            if (s.Started || s.Finished)
                throw new InvalidOperationException("Cannot set prefix after compression has started.");
            s.PrefixSet = true;
            s.Prefix = prefix.IsEmpty ? null : prefix.ToArray();
        }

        public void SetSourceLength(long sourceLength)
        {
            EncoderState s = GetState();
            ThrowIfDisposed(s);
            if (s.Started || s.Finished)
                throw new InvalidOperationException("Cannot set source length after compression has started.");
            if (sourceLength < 0) throw new ArgumentOutOfRangeException(nameof(sourceLength));
            s.SourceLength = sourceLength;
        }

        public static bool TryCompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            bytesWritten = 0;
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

        public static bool TryCompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten, int quality, int windowLog2)
        {
            bytesWritten = 0;
            var encoder = new ZstandardEncoder(quality, windowLog2);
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

        public static bool TryCompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten, ZstandardDictionary dictionary, int windowLog2)
        {
            bytesWritten = 0;
            var encoder = new ZstandardEncoder(dictionary, windowLog2);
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
            EncoderState s = GetState();
            ThrowIfDisposed(s);
            bytesConsumed = 0;
            bytesWritten = 0;

            if (!isFinalBlock)
            {
                long buffered = (s.PendingInput != null ? s.PendingInput.Length : 0) + source.Length;
                if (buffered >= 65536 && destination.Length == 0)
                {
                    s.Started = true;
                    s.MultiStep = true;
                    return OperationStatus.DestinationTooSmall;
                }
                s.Started = true;
                s.MultiStep = true;
                if (source.Length > 0)
                {
                    s.PendingInput ??= new MemoryStream();
                    byte[] tmp = source.ToArray();
                    s.PendingInput.Write(tmp, 0, tmp.Length);
                }
                bytesConsumed = source.Length;
                return OperationStatus.Done;
            }

            if (s.HeaderWritten)
            {
                byte[] tailData;
                if (s.PendingInput != null && s.PendingInput.Length > 0)
                {
                    if (source.Length > 0)
                    {
                        byte[] t = source.ToArray();
                        s.PendingInput.Write(t, 0, t.Length);
                    }
                    tailData = s.PendingInput.ToArray();
                }
                else
                {
                    tailData = source.ToArray();
                }

                if (s.Options.AppendChecksum && tailData.Length > 0)
                {
                    s.ChecksumInput ??= new MemoryStream();
                    s.ChecksumInput.Write(tailData, 0, tailData.Length);
                }

                using var ms = new MemoryStream();
                WriteBlocks(ms, tailData, isFinal: true, history: null);
                if (s.Options.AppendChecksum)
                {
                    byte[] all = s.ChecksumInput != null ? s.ChecksumInput.ToArray() : Array.Empty<byte>();
                    uint checksum = ComputeChecksum(all);
                    byte[] cb = new byte[4];
                    BinaryPrimitives.WriteUInt32LittleEndian(cb, checksum);
                    ms.Write(cb, 0, 4);
                }
                byte[] finalChunk = ms.ToArray();
                if (destination.Length < finalChunk.Length)
                    return OperationStatus.DestinationTooSmall;
                finalChunk.AsSpan().CopyTo(destination);
                bytesConsumed = source.Length;
                bytesWritten = finalChunk.Length;
                s.PendingInput?.SetLength(0);
                s.ChecksumInput?.SetLength(0);
                s.Started = true;
                s.Finished = true;
                return OperationStatus.Done;
            }

            ReadOnlySpan<byte> fullSource;
            byte[]? combined = null;
            if (s.PendingInput != null && s.PendingInput.Length > 0)
            {
                if (source.Length > 0)
                {
                    byte[] tail = source.ToArray();
                    s.PendingInput.Write(tail, 0, tail.Length);
                }
                combined = s.PendingInput.ToArray();
                fullSource = combined;
            }
            else
            {
                fullSource = source;
            }

            if (s.SourceLength >= 0 && fullSource.Length != s.SourceLength)
            {
                s.Finished = true;
                return OperationStatus.InvalidData;
            }

            OperationStatus status = TryCompressCore(fullSource, destination, out _, out bytesWritten, emitWindowDescriptor: s.MultiStep);
            if (status == OperationStatus.Done)
            {
                bytesConsumed = source.Length;
                s.Started = true;
                s.Finished = true;
                s.PendingInput?.SetLength(0);
            }
            return status;
        }

        public OperationStatus Flush(Span<byte> destination, out int bytesWritten)
        {
            bytesWritten = 0;
            EncoderState s = GetState();
            ThrowIfDisposed(s);
            if (s.PendingInput == null || s.PendingInput.Length == 0)
                return OperationStatus.Done;

            byte[] pending = s.PendingInput.ToArray();
            using var ms = new MemoryStream();
            if (!s.HeaderWritten)
            {
                uint dictId = s.Options.Dictionary?.Id ?? 0u;
                WriteStreamingFrameHeader(ms, dictId, s.Options.AppendChecksum, s.Options.WindowLog2);
            }
            WriteBlocks(ms, pending, isFinal: false, history: null);
            byte[] chunk = ms.ToArray();
            if (destination.Length < chunk.Length)
                return OperationStatus.DestinationTooSmall;

            chunk.AsSpan().CopyTo(destination);
            bytesWritten = chunk.Length;
            s.HeaderWritten = true;
            if (s.Options.AppendChecksum)
            {
                s.ChecksumInput ??= new MemoryStream();
                s.ChecksumInput.Write(pending, 0, pending.Length);
            }
            s.PendingInput.SetLength(0);
            return OperationStatus.Done;
        }

        private static void WriteStreamingFrameHeader(MemoryStream ms, uint dictId, bool hasChecksum, int windowLog2)
        {
            byte[] tmp = new byte[12];
            BinaryPrimitives.WriteUInt32LittleEndian(tmp.AsSpan(0, 4), MagicNumber);
            int dictFlag;
            int dictSize;
            if (dictId == 0) { dictFlag = 0; dictSize = 0; }
            else if (dictId <= 0xFF) { dictFlag = 1; dictSize = 1; }
            else if (dictId <= 0xFFFF) { dictFlag = 2; dictSize = 2; }
            else { dictFlag = 3; dictSize = 4; }
            tmp[4] = (byte)((hasChecksum ? 4 : 0) | dictFlag); // fcsFlag=0, single=0 (unknown content size)
            int pos = 5;
            int exp = Math.Clamp(windowLog2 - 10, 0, 31);
            tmp[pos++] = (byte)(exp << 3);
            switch (dictSize)
            {
                case 1: tmp[pos] = (byte)dictId; break;
                case 2: BinaryPrimitives.WriteUInt16LittleEndian(tmp.AsSpan(pos, 2), (ushort)dictId); break;
                case 4: BinaryPrimitives.WriteUInt32LittleEndian(tmp.AsSpan(pos, 4), dictId); break;
            }
            pos += dictSize;
            ms.Write(tmp, 0, pos);
        }

        private static void WriteBlocks(MemoryStream ms, ReadOnlySpan<byte> source, bool isFinal, byte[]? history)
        {
            if (source.Length == 0)
            {
                WriteBlockHeader(ms, isLast: isFinal, blockType: 0, blockSize: 0);
                return;
            }
            int offset = 0;
            while (offset < source.Length)
            {
                int blockSize = Math.Min(131072, source.Length - offset);
                bool isLast = isFinal && (offset + blockSize >= source.Length);
                ReadOnlySpan<byte> blockSpan = source.Slice(offset, blockSize);
                bool allSame = true;
                byte firstByte = blockSpan[0];
                for (int i = 1; i < blockSpan.Length; i++)
                {
                    if (blockSpan[i] != firstByte) { allSame = false; break; }
                }
                if (allSame && blockSize >= 8 && history == null)
                {
                    WriteBlockHeader(ms, isLast, 1, blockSize);
                    ms.WriteByte(firstByte);
                }
                else if (blockSize >= 16 && ZstdBlockCodec.TryCompressBlock(blockSpan, out byte[] compressedPayload, offset == 0 ? history : null))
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

        internal bool TryCompressWithOptions(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            OperationStatus status = TryCompressCore(source, destination, out _, out bytesWritten, emitWindowDescriptor: false);
            return status == OperationStatus.Done;
        }

        public bool TryCompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten, int compressionLevel)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(compressionLevel, ZstandardCompressionOptions.MinQuality);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(compressionLevel, ZstandardCompressionOptions.MaxQuality);

            EncoderState s = GetState();
            int previousQuality = s.Options.Quality;
            s.Options.Quality = compressionLevel;
            try
            {
                OperationStatus status = TryCompressCore(source, destination, out _, out bytesWritten, emitWindowDescriptor: false);
                return status == OperationStatus.Done;
            }
            finally
            {
                s.Options.Quality = previousQuality;
            }
        }

        public static int GetMaxCompressedLength(int inputLength)
        {
            if (inputLength < 0) throw new ArgumentOutOfRangeException(nameof(inputLength));
            long max = GetMaxCompressedLength((long)inputLength);
            if (max > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(inputLength));
            return (int)max;
        }

        public static long GetMaxCompressedLength(long inputLength)
        {
            if (inputLength < 0) throw new ArgumentOutOfRangeException(nameof(inputLength));
            long blocks = inputLength == 0 ? 1 : ((inputLength - 1) / 131072 + 1);
            long overhead = blocks * 3 + 18;
            if (inputLength > long.MaxValue - overhead) throw new ArgumentOutOfRangeException(nameof(inputLength));
            return inputLength + overhead;
        }

        public void Dispose()
        {
            EncoderState s = GetState();
            s.Disposed = true;
            s.PendingInput?.Dispose();
            s.PendingInput = null;
            s.ChecksumInput?.Dispose();
            s.ChecksumInput = null;
        }

        public void Reset()
        {
            EncoderState s = GetState();
            ThrowIfDisposed(s);
            s.Started = false;
            s.Finished = false;
            s.MultiStep = false;
            s.HeaderWritten = false;
            s.SourceLength = -1;
            s.PrefixSet = false;
            s.Prefix = null;
            s.PendingInput?.SetLength(0);
            s.ChecksumInput?.SetLength(0);
        }

        private OperationStatus TryCompressCore(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesConsumed, out int bytesWritten, bool emitWindowDescriptor = false)
        {
            EncoderState s = GetState();
            ThrowIfDisposed(s);
            bytesConsumed = 0;
            bytesWritten = 0;

            ZstandardDictionary? dict = s.PrefixSet ? null : s.Options.Dictionary;
            uint dictId = dict?.Id ?? 0u;
            bool hasChecksum = s.Options.AppendChecksum;
            byte[]? history = s.PrefixSet ? s.Prefix : (dict != null ? dict.AsSpan().ToArray() : null);

            using var ms = new MemoryStream();
            WriteFrameHeader(ms, source.Length, dictId, hasChecksum, emitWindowDescriptor ? s.Options.WindowLog2 : 0);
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
                    if (allSame && blockSize >= 8 && history == null)
                    {
                        WriteBlockHeader(ms, isLast, 1, blockSize);
                        ms.WriteByte(firstByte);
                    }
                    else if (blockSize >= 16 && ZstdBlockCodec.TryCompressBlock(blockSpan, out byte[] compressedPayload, offset == 0 ? history : null))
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

        private static void WriteFrameHeader(MemoryStream ms, long contentSize, uint dictId, bool hasChecksum, int windowLog2)
        {
            byte[] tmp = new byte[20];
            BinaryPrimitives.WriteUInt32LittleEndian(tmp.AsSpan(0, 4), MagicNumber);
            bool single = windowLog2 <= 0;
            int fcsFlag;
            int fcsSize;
            if (single)
            {
                if (contentSize <= 255) { fcsFlag = 0; fcsSize = 1; }
                else if (contentSize <= 65791) { fcsFlag = 1; fcsSize = 2; }
                else if (contentSize <= uint.MaxValue) { fcsFlag = 2; fcsSize = 4; }
                else { fcsFlag = 3; fcsSize = 8; }
            }
            else
            {
                if (contentSize <= 65791) { fcsFlag = 1; fcsSize = 2; }
                else if (contentSize <= uint.MaxValue) { fcsFlag = 2; fcsSize = 4; }
                else { fcsFlag = 3; fcsSize = 8; }
            }
            int dictFlag;
            int dictSize;
            if (dictId == 0) { dictFlag = 0; dictSize = 0; }
            else if (dictId <= 0xFF) { dictFlag = 1; dictSize = 1; }
            else if (dictId <= 0xFFFF) { dictFlag = 2; dictSize = 2; }
            else { dictFlag = 3; dictSize = 4; }
            tmp[4] = (byte)((fcsFlag << 6) | (single ? (1 << 5) : 0) | (hasChecksum ? 4 : 0) | dictFlag);
            int pos = 5;
            if (!single)
            {
                int exp = Math.Clamp(windowLog2 - 10, 0, 31);
                tmp[pos++] = (byte)(exp << 3);
            }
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

        private void ThrowIfDisposed(EncoderState s)
        {
            ObjectDisposedException.ThrowIf(s.Disposed, this);
        }

        private static ZstandardCompressionOptions CreateOptions(int quality, int windowLog2, ZstandardDictionary? dictionary)
        {
            if (quality < ZstandardCompressionOptions.MinQuality || quality > ZstandardCompressionOptions.MaxQuality)
                throw new ArgumentOutOfRangeException(nameof(quality));
            if (windowLog2 < ZstandardCompressionOptions.MinWindowLog2 || windowLog2 > ZstandardCompressionOptions.MaxWindowLog2)
                throw new ArgumentOutOfRangeException(nameof(windowLog2));
            return new ZstandardCompressionOptions
            {
                Quality = quality,
                WindowLog2 = windowLog2,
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

        private sealed class DecoderState
        {
            public ZstandardDecompressionOptions Options;
            public byte[]? Prefix;
            public bool PrefixSet;
            public bool Started;
            public bool Finished;
            public bool Disposed;
            public bool FrameOpen;
            public bool FrameHasChecksum;
            public long FrameDeclaredSize = -1;
            public long FrameDecodedSoFar;
            public ZstdFrameState? ActiveFrameState;
            public MemoryStream? PendingInput;

            public DecoderState(ZstandardDecompressionOptions options)
            {
                Options = options;
            }
        }

        private DecoderState? _state;

        private DecoderState GetState()
        {
            _state ??= new DecoderState(new ZstandardDecompressionOptions());
            return _state;
        }

        public ZstandardDecoder()
            : this(new ZstandardDecompressionOptions())
        {
        }

        public ZstandardDecoder(int maxWindowLog2)
            : this(CreateOptions(maxWindowLog2, null))
        {
        }

        public ZstandardDecoder(ZstandardDecompressionOptions decompressionOptions)
        {
            ArgumentNullException.ThrowIfNull(decompressionOptions);
            _state = new DecoderState(decompressionOptions);
        }

        public ZstandardDecoder(ZstandardDictionary dictionary)
            : this(CreateOptions(0, dictionary))
        {
            ArgumentNullException.ThrowIfNull(dictionary);
        }

        public ZstandardDecoder(ZstandardDictionary dictionary, int maxWindowLog2)
            : this(CreateOptions(maxWindowLog2, dictionary))
        {
            ArgumentNullException.ThrowIfNull(dictionary);
        }

        public void SetPrefix(ReadOnlyMemory<byte> prefix)
        {
            DecoderState s = GetState();
            ThrowIfDisposed(s);
            if (s.Started || s.Finished)
                throw new InvalidOperationException("Cannot set prefix after decompression has started.");
            s.PrefixSet = true;
            s.Prefix = prefix.IsEmpty ? null : prefix.ToArray();
        }

        public static bool TryDecompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            bytesWritten = 0;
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

        public static bool TryDecompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten, ZstandardDictionary dictionary)
        {
            bytesWritten = 0;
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

        public static bool TryGetMaxDecompressedLength(ReadOnlySpan<byte> source, out long maxDecompressedLength)
        {
            maxDecompressedLength = 0;
            if (source.Length == 0)
            {
                maxDecompressedLength = 0;
                return true;
            }
            if (source.Length < 5) return false;
            if (BinaryPrimitives.ReadUInt32LittleEndian(source.Slice(0, 4)) != ZstandardEncoder.MagicNumber) return false;
            byte desc = source[4];
            int fcsFlag = (desc >> 6) & 3;
            bool single = (desc & 0x20) != 0;
            bool hasChecksum = (desc & 4) != 0;
            int dictFlag = desc & 3;
            int pos = 5;
            if (!single) pos += 1;
            int fcsSize = single ? (fcsFlag == 0 ? 1 : fcsFlag == 1 ? 2 : fcsFlag == 2 ? 4 : 8)
                                 : (fcsFlag == 0 ? 0 : fcsFlag == 1 ? 2 : fcsFlag == 2 ? 4 : 8);
            int dictSize = dictFlag == 0 ? 0 : dictFlag == 1 ? 1 : dictFlag == 2 ? 2 : 4;
            if (source.Length < pos + fcsSize + dictSize) return false;
            long fcs = 0;
            if (fcsSize == 0) return false;
            if (fcsSize == 1) fcs = source[pos];
            else if (fcsSize == 2) fcs = BinaryPrimitives.ReadUInt16LittleEndian(source.Slice(pos, 2)) + 256L;
            else if (fcsSize == 4) fcs = BinaryPrimitives.ReadUInt32LittleEndian(source.Slice(pos, 4));
            else if (fcsSize == 8) { ulong v = BinaryPrimitives.ReadUInt64LittleEndian(source.Slice(pos, 8)); if (v > long.MaxValue) return false; fcs = (long)v; }
            pos += fcsSize + dictSize;
            // Verify frame blocks are complete in source
            bool last = false;
            while (!last)
            {
                if (source.Length < pos + 3) return false;
                int bh = source[pos] | (source[pos + 1] << 8) | (source[pos + 2] << 16);
                pos += 3;
                last = (bh & 1) != 0;
                int blockType = (bh >> 1) & 3;
                int blockSize = bh >> 3;
                if (blockType == 3) return false;
                int payLen = blockType == 1 ? 1 : blockSize;
                if (source.Length < pos + payLen) return false;
                pos += payLen;
            }
            if (hasChecksum && source.Length < pos + 4) return false;
            maxDecompressedLength = fcs;
            return true;
        }

        public OperationStatus Decompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesConsumed, out int bytesWritten)
        {
            DecoderState s = GetState();
            ThrowIfDisposed(s);
            bytesConsumed = 0;
            bytesWritten = 0;

            int priorLen = s.PendingInput != null ? (int)s.PendingInput.Length : 0;
            ReadOnlySpan<byte> buf;
            byte[]? merged = null;
            if (priorLen > 0)
            {
                merged = new byte[priorLen + source.Length];
                s.PendingInput!.Position = 0;
                _ = s.PendingInput.Read(merged, 0, priorLen);
                source.CopyTo(merged.AsSpan(priorLen));
                buf = merged;
            }
            else
            {
                buf = source;
            }

            int pos = 0;
            if (!s.FrameOpen)
            {
                if (buf.Length < 5)
                {
                    if (source.Length > 0)
                    {
                        s.Started = true;
                        s.PendingInput ??= new MemoryStream();
                        s.PendingInput.Position = s.PendingInput.Length;
                        byte[] tmp = source.ToArray();
                        s.PendingInput.Write(tmp, 0, tmp.Length);
                        bytesConsumed = source.Length;
                    }
                    return OperationStatus.NeedMoreData;
                }
                if (BinaryPrimitives.ReadUInt32LittleEndian(buf.Slice(0, 4)) != ZstandardEncoder.MagicNumber)
                    return OperationStatus.InvalidData;
                byte desc = buf[4];
                int fcsFlag = (desc >> 6) & 3;
                bool single = (desc & 0x20) != 0;
                bool hasChecksum = (desc & 4) != 0;
                int dictFlag = desc & 3;
                if ((desc & 0x18) != 0) return OperationStatus.InvalidData;
                pos = 5;
                if (!single)
                {
                    if (buf.Length < pos + 1)
                    {
                        s.Started = true;
                        s.PendingInput ??= new MemoryStream();
                        s.PendingInput.Position = s.PendingInput.Length;
                        byte[] tmp = source.ToArray();
                        s.PendingInput.Write(tmp, 0, tmp.Length);
                        bytesConsumed = source.Length;
                        return OperationStatus.NeedMoreData;
                    }
                    byte wd = buf[pos++];
                    int windowLog = 10 + (wd >> 3);
                    int maxAllowed = s.Options.MaxWindowLog2 > 0 ? s.Options.MaxWindowLog2 : 27;
                    if (windowLog > maxAllowed)
                        throw new IOException($"Frame windowLog ({windowLog}) exceeds maxWindowLog2 ({maxAllowed}).");
                }
                int fcsSize = single ? (fcsFlag == 0 ? 1 : fcsFlag == 1 ? 2 : fcsFlag == 2 ? 4 : 8)
                                     : (fcsFlag == 0 ? 0 : fcsFlag == 1 ? 2 : fcsFlag == 2 ? 4 : 8);
                int dictSize = dictFlag == 0 ? 0 : dictFlag == 1 ? 1 : dictFlag == 2 ? 2 : 4;
                if (buf.Length < pos + fcsSize + dictSize)
                {
                    s.Started = true;
                    s.PendingInput ??= new MemoryStream();
                    s.PendingInput.Position = s.PendingInput.Length;
                    byte[] tmp = source.ToArray();
                    s.PendingInput.Write(tmp, 0, tmp.Length);
                    bytesConsumed = source.Length;
                    return OperationStatus.NeedMoreData;
                }
                long declaredSize = -1;
                if (fcsSize == 1) declaredSize = buf[pos];
                else if (fcsSize == 2) declaredSize = BinaryPrimitives.ReadUInt16LittleEndian(buf.Slice(pos, 2)) + 256L;
                else if (fcsSize == 4) declaredSize = BinaryPrimitives.ReadUInt32LittleEndian(buf.Slice(pos, 4));
                else if (fcsSize == 8) { ulong v = BinaryPrimitives.ReadUInt64LittleEndian(buf.Slice(pos, 8)); if (v > long.MaxValue) return OperationStatus.InvalidData; declaredSize = (long)v; }
                pos += fcsSize;
                uint frameDictId = 0;
                if (dictSize == 1) frameDictId = buf[pos];
                else if (dictSize == 2) frameDictId = BinaryPrimitives.ReadUInt16LittleEndian(buf.Slice(pos, 2));
                else if (dictSize == 4) frameDictId = BinaryPrimitives.ReadUInt32LittleEndian(buf.Slice(pos, 4));
                pos += dictSize;
                if (frameDictId != 0 && (s.Options.Dictionary is null || frameDictId != s.Options.Dictionary.Id))
                    return OperationStatus.InvalidData;

                var fstate = new ZstdFrameState();
                if (s.PrefixSet)
                {
                    if (s.Prefix != null)
                        fstate.History = s.Prefix;
                }
                else if (s.Options.Dictionary != null)
                {
                    ZstdBlockCodec.InitializeDictionary(fstate, s.Options.Dictionary.AsSpan().ToArray());
                }
                s.ActiveFrameState = fstate;
                s.FrameHasChecksum = hasChecksum;
                s.FrameDeclaredSize = declaredSize;
                s.FrameDecodedSoFar = 0;
                s.FrameOpen = true;
            }

            var state = s.ActiveFrameState!;
            long declSize = s.FrameDeclaredSize;
            bool frameHasChecksum = s.FrameHasChecksum;
            var output = new ZstdByteBuffer(declSize > 0 && declSize < (1 << 20) ? (int)declSize : 4096);
            bool last = false;
            try
            {
                while (!last)
                {
                    if (buf.Length < pos + 3)
                    {
                        if (output.Length > 0 && !frameHasChecksum && destination.Length >= output.Length)
                        {
                            output.Data.AsSpan(0, output.Length).CopyTo(destination);
                            bytesWritten = output.Length;
                            s.FrameDecodedSoFar += output.Length;
                            int rem = buf.Length - pos;
                            s.PendingInput?.SetLength(0);
                            if (rem > 0)
                            {
                                s.PendingInput ??= new MemoryStream();
                                byte[] rtmp = buf.Slice(pos, rem).ToArray();
                                s.PendingInput.Write(rtmp, 0, rtmp.Length);
                            }
                            bytesConsumed = source.Length;
                            s.Started = true;
                            return OperationStatus.NeedMoreData;
                        }
                        s.Started = true;
                        s.FrameOpen = false;
                        s.PendingInput ??= new MemoryStream();
                        s.PendingInput.Position = s.PendingInput.Length;
                        byte[] tmp = source.ToArray();
                        s.PendingInput.Write(tmp, 0, tmp.Length);
                        bytesConsumed = source.Length;
                        return OperationStatus.NeedMoreData;
                    }
                    int bh = buf[pos] | (buf[pos + 1] << 8) | (buf[pos + 2] << 16);
                    pos += 3;
                    last = (bh & 1) != 0;
                    int blockType = (bh >> 1) & 3;
                    int blockSize = bh >> 3;
                    if (blockType == 3) return OperationStatus.InvalidData;
                    if (blockType == 0)
                    {
                        if (buf.Length < pos + blockSize)
                        {
                            s.Started = true;
                            s.FrameOpen = false;
                            s.PendingInput ??= new MemoryStream();
                            s.PendingInput.Position = s.PendingInput.Length;
                            byte[] tmp = source.ToArray();
                            s.PendingInput.Write(tmp, 0, tmp.Length);
                            bytesConsumed = source.Length;
                            return OperationStatus.NeedMoreData;
                        }
                        output.AddSpan(buf.Slice(pos, blockSize));
                        pos += blockSize;
                    }
                    else if (blockType == 1)
                    {
                        if (buf.Length < pos + 1)
                        {
                            s.Started = true;
                            s.FrameOpen = false;
                            s.PendingInput ??= new MemoryStream();
                            s.PendingInput.Position = s.PendingInput.Length;
                            byte[] tmp = source.ToArray();
                            s.PendingInput.Write(tmp, 0, tmp.Length);
                            bytesConsumed = source.Length;
                            return OperationStatus.NeedMoreData;
                        }
                        byte value = buf[pos++];
                        output.Ensure(blockSize);
                        int start = output.Length;
                        for (int i = 0; i < blockSize; i++) output.Data[start + i] = value;
                        output.Length += blockSize;
                    }
                    else
                    {
                        if (buf.Length < pos + blockSize)
                        {
                            s.Started = true;
                            s.FrameOpen = false;
                            s.PendingInput ??= new MemoryStream();
                            s.PendingInput.Position = s.PendingInput.Length;
                            byte[] tmp = source.ToArray();
                            s.PendingInput.Write(tmp, 0, tmp.Length);
                            bytesConsumed = source.Length;
                            return OperationStatus.NeedMoreData;
                        }
                        ZstdBlockCodec.DecodeCompressedBlock(buf.Slice(pos, blockSize), output, state);
                        pos += blockSize;
                    }
                    if (declSize >= 0 && s.FrameDecodedSoFar + output.Length > declSize) return OperationStatus.InvalidData;
                }

                if (declSize >= 0 && s.FrameDecodedSoFar + output.Length != declSize) return OperationStatus.InvalidData;
                if (frameHasChecksum)
                {
                    if (buf.Length < pos + 4)
                    {
                        s.Started = true;
                        s.FrameOpen = false;
                        s.PendingInput ??= new MemoryStream();
                        s.PendingInput.Position = s.PendingInput.Length;
                        byte[] tmp = source.ToArray();
                        s.PendingInput.Write(tmp, 0, tmp.Length);
                        bytesConsumed = source.Length;
                        return OperationStatus.NeedMoreData;
                    }
                    uint expected = BinaryPrimitives.ReadUInt32LittleEndian(buf.Slice(pos, 4));
                    if (expected != ZstandardEncoder.ComputeChecksum(output.Data.AsSpan(0, output.Length)))
                        return OperationStatus.InvalidData;
                    pos += 4;
                }
                if (destination.Length < output.Length)
                {
                    s.FrameOpen = false;
                    bytesConsumed = 0;
                    bytesWritten = 0;
                    return OperationStatus.DestinationTooSmall;
                }
                output.Data.AsSpan(0, output.Length).CopyTo(destination);
                bytesConsumed = pos - priorLen;
                if (bytesConsumed < 0) bytesConsumed = 0;
                bytesWritten = output.Length;
                s.PendingInput?.SetLength(0);
                s.FrameOpen = false;
                s.ActiveFrameState = null;
                s.Started = true;
                s.Finished = true;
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
            DecoderState s = GetState();
            s.Disposed = true;
            s.PendingInput?.Dispose();
            s.PendingInput = null;
        }

        public void Reset()
        {
            DecoderState s = GetState();
            ThrowIfDisposed(s);
            s.Started = false;
            s.Finished = false;
            s.FrameOpen = false;
            s.FrameHasChecksum = false;
            s.FrameDeclaredSize = -1;
            s.FrameDecodedSoFar = 0;
            s.ActiveFrameState = null;
            s.PrefixSet = false;
            s.Prefix = null;
            s.PendingInput?.SetLength(0);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void ThrowIfDisposed(DecoderState s)
        {
            ObjectDisposedException.ThrowIf(s.Disposed, this);
        }

        private static ZstandardDecompressionOptions CreateOptions(int maxWindowLog2, ZstandardDictionary? dictionary)
        {
            if (maxWindowLog2 != 0 && (maxWindowLog2 < ZstandardDecompressionOptions.MinWindowLog2 || maxWindowLog2 > 31))
                throw new ArgumentOutOfRangeException(nameof(maxWindowLog2));
            return new ZstandardDecompressionOptions
            {
                WindowLog2 = maxWindowLog2 == 0 ? ZstandardDecompressionOptions.DefaultWindowLog2 : maxWindowLog2,
                MaxWindowLog2 = maxWindowLog2,
                Dictionary = dictionary
            };
        }
    }
}
