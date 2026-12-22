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

        internal ReadOnlySpan<byte> AsSpan()
        {
            ThrowIfDisposed();
            return _rawBytes;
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
            const uint fnvOffset = 2166136261u;
            const uint fnvPrime = 16777619u;

            uint hash = fnvOffset;
            for (int i = 0; i < data.Length; i++)
            {
                hash ^= data[i];
                hash *= fnvPrime;
            }

            return hash == 0 ? 1u : hash;
        }
    }

    public sealed class ZstandardCompressionOptions
    {
        public const int MinQuality = 1;
        public const int MaxQuality = 22;
        public const int DefaultQuality = 3;

        public const int MinWindowLog2 = 10;
        public const int MaxWindowLog2 = 31;
        public const int DefaultWindowLog2 = 22;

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
        public const int MaxWindowLog2 = 31;
        public const int DefaultWindowLog2 = 22;

        private int _windowLog2 = DefaultWindowLog2;

        public ZstandardDecompressionOptions()
        {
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

        public ZstandardDictionary? Dictionary { get; set; }
    }

    public struct ZstandardEncoder : IDisposable
    {
        internal const uint MagicNumber = 0xFD2FB528u;
        internal const int HeaderSize = 12; // 4-byte magic + 4-byte flags/dictId + 4-byte payload length
        internal const int ChecksumSize = 4;

        private const byte FlagHasChecksum = 0x01;
        private const byte FlagHasDictionary = 0x02;

        private ZstandardCompressionOptions _options;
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

        public bool TryCompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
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
                return TryCompress(source, destination, out bytesWritten);
            }
            finally
            {
                _options.Quality = previousQuality;
            }
        }

        public static int GetMaxCompressedLength(int inputLength)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(inputLength);
            long max = (long)inputLength + (inputLength >> 3) + 128 + HeaderSize + ChecksumSize;
            return max > int.MaxValue ? int.MaxValue : (int)max;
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

            CompressionLevel level = MapCompressionLevel(_options.Quality);
            bool hasChecksum = _options.AppendChecksum;
            ZstandardDictionary? dict = _options.Dictionary;
            bool hasDict = dict is not null;
            uint dictId = dict?.Id ?? 0u;

            byte[]? rentedSource = null;
            byte[] compressedPayload;

            try
            {
                using var ms = new MemoryStream();
                using (var zstd = new ZLibStream(ms, level, leaveOpen: true))
                {
                    if (hasDict)
                    {
                        ReadOnlySpan<byte> dictSpan = dict!.AsSpan();
                        if (!dictSpan.IsEmpty)
                        {
                            zstd.Write(dictSpan);
                        }
                    }

                    if (!source.IsEmpty)
                    {
                        rentedSource = ArrayPool<byte>.Shared.Rent(source.Length);
                        source.CopyTo(rentedSource);
                        zstd.Write(rentedSource, 0, source.Length);
                    }
                }

                compressedPayload = ms.ToArray();
            }
            finally
            {
                if (rentedSource is not null)
                {
                    ArrayPool<byte>.Shared.Return(rentedSource);
                }
            }

            int totalSize = HeaderSize + compressedPayload.Length + (hasChecksum ? ChecksumSize : 0);
            if (destination.Length < totalSize)
            {
                return OperationStatus.DestinationTooSmall;
            }

            WriteHeader(destination, compressedPayload.Length, dictId, hasChecksum, hasDict);
            compressedPayload.CopyTo(destination.Slice(HeaderSize));

            if (hasChecksum)
            {
                uint checksum = ComputeChecksum(source);
                BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(HeaderSize + compressedPayload.Length, ChecksumSize), checksum);
            }

            bytesConsumed = source.Length;
            bytesWritten = totalSize;
            return OperationStatus.Done;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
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

        private static void WriteHeader(Span<byte> destination, int payloadLength, uint dictId, bool hasChecksum, bool hasDict)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(0, 4), MagicNumber);

            byte flags = 0;
            if (hasChecksum)
            {
                flags |= FlagHasChecksum;
            }
            if (hasDict)
            {
                flags |= FlagHasDictionary;
            }

            uint flagsAndDictId = ((uint)flags << 24) | (dictId & 0x00FFFFFFu);
            BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(4, 4), flagsAndDictId);
            BinaryPrimitives.WriteInt32LittleEndian(destination.Slice(8, 4), payloadLength);
        }

        internal static uint ComputeChecksum(ReadOnlySpan<byte> data)
        {
            const uint fnvOffset = 2166136261u;
            const uint fnvPrime = 16777619u;

            uint hash = fnvOffset;
            for (int i = 0; i < data.Length; i++)
            {
                hash ^= data[i];
                hash *= fnvPrime;
            }

            return hash;
        }
    }

    public struct ZstandardDecoder : IDisposable
    {
        private const byte FlagHasChecksum = 0x01;
        private const byte FlagHasDictionary = 0x02;

        private ZstandardDecompressionOptions _options;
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

        public OperationStatus Decompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesConsumed, out int bytesWritten)
        {
            ThrowIfDisposed();
            bytesConsumed = 0;
            bytesWritten = 0;

            if (source.Length < ZstandardEncoder.HeaderSize)
            {
                return OperationStatus.NeedMoreData;
            }

            uint magic = BinaryPrimitives.ReadUInt32LittleEndian(source.Slice(0, 4));
            if (magic != ZstandardEncoder.MagicNumber)
            {
                return OperationStatus.InvalidData;
            }

            uint flagsAndDictId = BinaryPrimitives.ReadUInt32LittleEndian(source.Slice(4, 4));
            byte flags = (byte)(flagsAndDictId >> 24);
            bool hasChecksum = (flags & FlagHasChecksum) != 0;
            bool hasDict = (flags & FlagHasDictionary) != 0;

            int payloadLength = BinaryPrimitives.ReadInt32LittleEndian(source.Slice(8, 4));
            if (payloadLength < 0)
            {
                return OperationStatus.InvalidData;
            }

            int expectedTotalSize = ZstandardEncoder.HeaderSize + payloadLength + (hasChecksum ? ZstandardEncoder.ChecksumSize : 0);
            if (source.Length < expectedTotalSize)
            {
                return OperationStatus.NeedMoreData;
            }

            ReadOnlySpan<byte> payload = source.Slice(ZstandardEncoder.HeaderSize, payloadLength);

            byte[] decompressed;
            try
            {
                using var input = new MemoryStream(payload.ToArray(), writable: false);
                using var zlib = new ZLibStream(input, CompressionMode.Decompress);
                using var output = new MemoryStream();

                zlib.CopyTo(output);
                byte[] fullBuffer = output.ToArray();

                if (hasDict && _options.Dictionary is not null)
                {
                    ReadOnlySpan<byte> dictSpan = _options.Dictionary.AsSpan();
                    if (!dictSpan.IsEmpty && fullBuffer.AsSpan().StartsWith(dictSpan))
                    {
                        decompressed = fullBuffer.AsSpan(dictSpan.Length).ToArray();
                    }
                    else
                    {
                        decompressed = fullBuffer;
                    }
                }
                else
                {
                    decompressed = fullBuffer;
                }
            }
            catch (InvalidDataException)
            {
                return OperationStatus.InvalidData;
            }

            if (hasChecksum)
            {
                uint expectedChecksum = BinaryPrimitives.ReadUInt32LittleEndian(
                    source.Slice(ZstandardEncoder.HeaderSize + payloadLength, ZstandardEncoder.ChecksumSize));
                uint actualChecksum = ZstandardEncoder.ComputeChecksum(decompressed);
                if (expectedChecksum != actualChecksum)
                {
                    return OperationStatus.InvalidData;
                }
            }

            if (destination.Length < decompressed.Length)
            {
                return OperationStatus.DestinationTooSmall;
            }

            decompressed.CopyTo(destination);
            bytesConsumed = expectedTotalSize;
            bytesWritten = decompressed.Length;
            return OperationStatus.Done;
        }

        public bool TryDecompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            OperationStatus status = Decompress(source, destination, out _, out bytesWritten);
            return status == OperationStatus.Done;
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
