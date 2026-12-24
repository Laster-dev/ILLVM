using System.Buffers;
using System.Collections.Generic;

namespace System.IO.Compression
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
        NoCompression = 2,
        SmallestSize = 3
    }

    public enum ZLibCompressionStrategy
    {
        Default = 0,
        Filtered = 1,
        HuffmanOnly = 2,
        RunLengthEncoding = 3,
        RunLengthEncoded = 3,
        Fixed = 4
    }

    public sealed class ZLibCompressionOptions
    {
        private int _compressionLevel = -1;
        private ZLibCompressionStrategy _compressionStrategy = ZLibCompressionStrategy.Default;
        private int _windowLog2 = -1;

        public static int DefaultWindowLog2 => 15;
        public static int MinWindowLog2 => 8;
        public static int MaxWindowLog2 => 15;

        public int CompressionLevel
        {
            get => _compressionLevel;
            set
            {
                if (value < -1 || value > 9)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _compressionLevel = value;
            }
        }

        public ZLibCompressionStrategy CompressionStrategy
        {
            get => _compressionStrategy;
            set
            {
                if ((int)value < 0 || (int)value > 4)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _compressionStrategy = value;
            }
        }

        public int WindowLog2
        {
            get => _windowLog2;
            set
            {
                if (value != -1 && (value < 8 || value > 15))
                    throw new ArgumentOutOfRangeException(nameof(value));
                _windowLog2 = value;
            }
        }
    }

    internal enum DeflateFlushMode
    {
        None = 0,
        SyncFlush = 1,
        Finish = 2
    }

    internal enum StreamingCodecFormat
    {
        Deflate = 0,
        GZip = 1,
        ZLib = 2
    }

    /// <summary>
    /// 标准 RFC 1951 DEFLATE / RFC 1952 GZip (CRC32) / RFC 1950 ZLib (Adler32) 静态工具与一次性便捷入口。
    /// 底层全部委托给 O(1) 内存的增量流式状态机 DeflateDeflater / DeflateInflater。
    /// </summary>
    internal static class DeflateCodec
    {
        internal static readonly int[] LenBase = new int[]
        {
            3, 4, 5, 6, 7, 8, 9, 10, 11, 13, 15, 17, 19, 23, 27, 31,
            35, 43, 51, 59, 67, 83, 99, 115, 131, 163, 195, 227, 258
        };
        internal static readonly int[] LenExtra = new int[]
        {
            0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2,
            3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 0
        };
        internal static readonly int[] DistBase = new int[]
        {
            1, 2, 3, 4, 5, 7, 9, 13, 17, 25, 33, 49, 65, 97, 129, 193,
            257, 385, 513, 769, 1025, 1537, 2049, 3073, 4097, 6145, 8193, 12289, 16385, 24577
        };
        internal static readonly int[] DistExtra = new int[]
        {
            0, 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6,
            7, 7, 8, 8, 9, 9, 10, 10, 11, 11, 12, 12, 13, 13
        };
        internal static readonly int[] ClOrder = new int[]
        {
            16, 17, 18, 0, 8, 7, 9, 6, 10, 5, 11, 4, 12, 3, 13, 2, 14, 1, 15
        };

        private static uint[] s_crc32Table;

        private static uint[] GetCrc32Table()
        {
            uint[] t = s_crc32Table;
            if (t == null)
            {
                t = new uint[256];
                for (uint i = 0; i < 256; i++)
                {
                    uint c = i;
                    for (int k = 0; k < 8; k++)
                        c = (c & 1) != 0 ? (0xEDB88320u ^ (c >> 1)) : (c >> 1);
                    t[i] = c;
                }
                s_crc32Table = t;
            }
            return t;
        }

        public static uint UpdateCrc32(uint crc, ReadOnlySpan<byte> data)
        {
            uint[] t = GetCrc32Table();
            uint c = crc ^ 0xFFFFFFFFu;
            for (int i = 0; i < data.Length; i++)
                c = t[(c ^ data[i]) & 0xFF] ^ (c >> 8);
            return c ^ 0xFFFFFFFFu;
        }

        public static uint ComputeCrc32(byte[] data, int offset, int count)
        {
            return UpdateCrc32(0u, new ReadOnlySpan<byte>(data, offset, count));
        }

        public static void UpdateAdler32(ref uint a, ref uint b, ReadOnlySpan<byte> data)
        {
            uint s1 = a;
            uint s2 = b;
            for (int i = 0; i < data.Length; i++)
            {
                s1 += data[i];
                if (s1 >= 65521u) s1 -= 65521u;
                s2 += s1;
                if (s2 >= 65521u) s2 -= 65521u;
            }
            a = s1;
            b = s2;
        }

        public static uint ComputeAdler32(byte[] data, int offset, int count)
        {
            uint a = 1u, b = 0u;
            UpdateAdler32(ref a, ref b, new ReadOnlySpan<byte>(data, offset, count));
            return (b << 16) | a;
        }

        public static byte[] Compress(byte[] input, CompressionLevel level)
        {
            var deflater = new DeflateDeflater(level, 15);
            using var ms = new MemoryStream();
            byte[] outChunk = new byte[8192];
            int inOffset = 0;
            while (true)
            {
                ReadOnlySpan<byte> src = new ReadOnlySpan<byte>(input, inOffset, input.Length - inOffset);
                OperationStatus status = deflater.Deflate(src, outChunk, out int consumed, out int written, DeflateFlushMode.Finish);
                inOffset += consumed;
                if (written > 0) ms.Write(outChunk, 0, written);
                if (status == OperationStatus.Done) break;
                if (status == OperationStatus.InvalidData) throw new InvalidDataException("DEFLATE compression failed.");
            }
            return ms.ToArray();
        }

        public static byte[] Decompress(byte[] input, int offset, int count)
            => Decompress(input, offset, count, out _, allowIncomplete: false);

        public static byte[] Decompress(byte[] input, int offset, int count, out int bytesConsumed, bool allowIncomplete = false)
        {
            var inflater = new DeflateInflater();
            using var ms = new MemoryStream();
            byte[] outChunk = new byte[8192];
            int inOffset = 0;
            while (true)
            {
                ReadOnlySpan<byte> src = new ReadOnlySpan<byte>(input, offset + inOffset, count - inOffset);
                OperationStatus status = inflater.Inflate(src, outChunk, out int consumed, out int written);
                inOffset += consumed;
                if (written > 0) ms.Write(outChunk, 0, written);
                if (status == OperationStatus.Done)
                {
                    bytesConsumed = inOffset - inflater.UnconsumedBufferedBytes;
                    return ms.ToArray();
                }
                if (status == OperationStatus.InvalidData)
                {
                    throw new InvalidDataException("Invalid DEFLATE data.");
                }
                if (status == OperationStatus.NeedMoreData)
                {
                    if (allowIncomplete)
                    {
                        bytesConsumed = inOffset - inflater.UnconsumedBufferedBytes;
                        return ms.ToArray();
                    }
                    throw new InvalidDataException("Unexpected end of DEFLATE stream.");
                }
            }
        }
    }

    internal sealed class HuffmanDecoder
    {
        private readonly int[] _counts = new int[16];
        private readonly int[] _symbols;
        private readonly int _maxBits;

        public static readonly HuffmanDecoder FixedLit = BuildFixedLit();
        public static readonly HuffmanDecoder FixedDist = BuildFixedDist();

        public HuffmanDecoder(int[] lengths, int numSymbols)
        {
            int maxB = 0;
            for (int i = 0; i < numSymbols; i++)
            {
                int len = lengths[i];
                if (len < 0 || len > 15)
                    throw new InvalidDataException("Invalid Huffman code length.");
                if (len > 0)
                {
                    _counts[len]++;
                    if (len > maxB) maxB = len;
                }
            }
            _maxBits = maxB;
            int[] offsets = new int[16];
            int total = 0;
            for (int b = 1; b <= 15; b++)
            {
                offsets[b] = total;
                total += _counts[b];
            }
            _symbols = new int[total > 0 ? total : 1];
            for (int sym = 0; sym < numSymbols; sym++)
            {
                int len = lengths[sym];
                if (len > 0) _symbols[offsets[len]++] = sym;
            }
        }

        private static HuffmanDecoder BuildFixedLit()
        {
            int[] lens = new int[288];
            for (int i = 0; i <= 143; i++) lens[i] = 8;
            for (int i = 144; i <= 255; i++) lens[i] = 9;
            for (int i = 256; i <= 279; i++) lens[i] = 7;
            for (int i = 280; i <= 287; i++) lens[i] = 8;
            return new HuffmanDecoder(lens, 288);
        }

        private static HuffmanDecoder BuildFixedDist()
        {
            int[] lens = new int[32];
            for (int i = 0; i < 32; i++) lens[i] = 5;
            return new HuffmanDecoder(lens, 32);
        }

        // Returns: 1 = Ok, 0 = NeedMoreData, -1 = InvalidData.
        // Does NOT mutate bitBuf/bitCount on NeedMoreData.
        public int TryDecode(ulong bitBuf, int bitCount, out int symbol, out int bitsUsed)
        {
            symbol = 0;
            bitsUsed = 0;
            if (_maxBits == 0) return -1;

            int code = 0;
            int first = 0;
            int index = 0;
            for (int len = 1; len <= _maxBits; len++)
            {
                if (bitCount < len) return 0;
                int bit = (int)((bitBuf >> (len - 1)) & 1UL);
                code = (code << 1) | bit;
                int count = _counts[len];
                if (code - count < first)
                {
                    symbol = _symbols[index + (code - first)];
                    bitsUsed = len;
                    return 1;
                }
                index += count;
                first = (first + count) << 1;
            }
            return -1;
        }
    }

    /// <summary>
    /// O(1) 内存、可随时暂停/恢复的 RFC 1951 DEFLATE 流式解压状态机（32KB 环形窗口 + 64 位位缓冲）。
    /// </summary>
    internal sealed class DeflateInflater
    {
        private const int WindowSize = 32768;
        private const int WindowMask = WindowSize - 1;

        private enum State
        {
            BlockHeader,
            StoredHeader,
            StoredBody,
            DynamicHeader,
            DynamicCodeLengths,
            DynamicTreeLengths,
            DynamicTreeRepeat,
            DecodeSymbol,
            WriteLiteral,
            ReadLengthExtra,
            ReadDistance,
            ReadDistanceExtra,
            CopyMatch,
            Done,
            Faulted
        }

        private readonly byte[] _window = new byte[WindowSize];
        private int _winPos;
        private int _winFill;

        private ulong _bitBuf;
        private int _bitCount;

        private State _state = State.BlockHeader;
        private bool _bfinal;

        // Stored block state
        private readonly byte[] _storedHdr = new byte[4];
        private int _storedHdrPos;
        private int _storedRemaining;

        // Dynamic Huffman state
        private int _hlit;
        private int _hdist;
        private int _hclen;
        private readonly int[] _clLens = new int[19];
        private int _clIdx;
        private HuffmanDecoder _clTree;
        private readonly int[] _allLens = new int[320];
        private int _lenIdx;
        private int _totalLens;
        private int _pendingClSym;

        // Active Huffman trees
        private HuffmanDecoder _litTree;
        private HuffmanDecoder _distTree;

        // Current symbol/match state
        private byte _pendingLiteral;
        private int _lenIdxSym;
        private int _matchLen;
        private int _distSym;
        private int _matchDist;

        public bool IsDone => _state == State.Done;
        public bool IsFaulted => _state == State.Faulted;
        public bool IsAtBlockBoundary => _state == State.BlockHeader && (_bitCount & 7) == 0;
        public int UnconsumedBufferedBytes => _bitCount >> 3;

        public void Reset()
        {
            _winPos = 0;
            _winFill = 0;
            _bitBuf = 0;
            _bitCount = 0;
            _state = State.BlockHeader;
            _bfinal = false;
            _storedHdrPos = 0;
            _storedRemaining = 0;
            _clIdx = 0;
            _lenIdx = 0;
            _totalLens = 0;
            _pendingClSym = 0;
            _litTree = null;
            _distTree = null;
            _clTree = null;
            _matchLen = 0;
            _matchDist = 0;
        }

        public int DrainBufferedBytes(Span<byte> dst)
        {
            int count = 0;
            while (_bitCount >= 8 && count < dst.Length)
            {
                dst[count++] = (byte)(_bitBuf & 0xFF);
                _bitBuf >>= 8;
                _bitCount -= 8;
            }
            return count;
        }

        public void ClearBufferedBytes()
        {
            _bitBuf = 0;
            _bitCount = 0;
        }

        private void Refill(ReadOnlySpan<byte> input, ref int inPos)
        {
            while (_bitCount <= 56 && inPos < input.Length)
            {
                _bitBuf |= ((ulong)input[inPos++]) << _bitCount;
                _bitCount += 8;
            }
        }

        private bool TryReadBits(ReadOnlySpan<byte> input, ref int inPos, int count, out uint value)
        {
            if (_bitCount < count) Refill(input, ref inPos);
            if (_bitCount < count)
            {
                value = 0;
                return false;
            }
            value = (uint)(_bitBuf & ((1UL << count) - 1UL));
            _bitBuf >>= count;
            _bitCount -= count;
            return true;
        }

        private void AlignToByte()
        {
            int discard = _bitCount & 7;
            if (discard > 0)
            {
                _bitBuf >>= discard;
                _bitCount -= discard;
            }
        }

        private bool TryReadAlignedByte(ReadOnlySpan<byte> input, ref int inPos, out byte b)
        {
            if (_bitCount >= 8)
            {
                b = (byte)(_bitBuf & 0xFF);
                _bitBuf >>= 8;
                _bitCount -= 8;
                return true;
            }
            if (inPos < input.Length)
            {
                b = input[inPos++];
                return true;
            }
            b = 0;
            return false;
        }

        private void PushBackUnusedBytes(ref int inPos)
        {
            AlignToByte();
            while (_bitCount >= 8 && inPos > 0)
            {
                inPos--;
                _bitCount -= 8;
            }
        }

        public OperationStatus Inflate(ReadOnlySpan<byte> input, Span<byte> output, out int bytesConsumed, out int bytesWritten)
        {
            int inPos = 0;
            int outPos = 0;

            while (true)
            {
                switch (_state)
                {
                    case State.Done:
                        PushBackUnusedBytes(ref inPos);
                        bytesConsumed = inPos;
                        bytesWritten = outPos;
                        return OperationStatus.Done;

                    case State.Faulted:
                        bytesConsumed = inPos;
                        bytesWritten = outPos;
                        return OperationStatus.InvalidData;

                    case State.BlockHeader:
                    {
                        if (!TryReadBits(input, ref inPos, 3, out uint hdr))
                        {
                            bytesConsumed = inPos;
                            bytesWritten = outPos;
                            return OperationStatus.NeedMoreData;
                        }
                        _bfinal = (hdr & 1u) != 0;
                        uint btype = hdr >> 1;
                        if (btype == 0)
                        {
                            AlignToByte();
                            _storedHdrPos = 0;
                            _state = State.StoredHeader;
                        }
                        else if (btype == 1)
                        {
                            _litTree = HuffmanDecoder.FixedLit;
                            _distTree = HuffmanDecoder.FixedDist;
                            _state = State.DecodeSymbol;
                        }
                        else if (btype == 2)
                        {
                            _state = State.DynamicHeader;
                        }
                        else
                        {
                            _state = State.Faulted;
                            bytesConsumed = inPos;
                            bytesWritten = outPos;
                            return OperationStatus.InvalidData;
                        }
                        break;
                    }

                    case State.StoredHeader:
                    {
                        while (_storedHdrPos < 4)
                        {
                            if (!TryReadAlignedByte(input, ref inPos, out byte b))
                            {
                                bytesConsumed = inPos;
                                bytesWritten = outPos;
                                return OperationStatus.NeedMoreData;
                            }
                            _storedHdr[_storedHdrPos++] = b;
                        }
                        int len = _storedHdr[0] | (_storedHdr[1] << 8);
                        int nlen = _storedHdr[2] | (_storedHdr[3] << 8);
                        if ((len ^ 0xFFFF) != nlen)
                        {
                            _state = State.Faulted;
                            bytesConsumed = inPos;
                            bytesWritten = outPos;
                            return OperationStatus.InvalidData;
                        }
                        _storedRemaining = len;
                        if (_storedRemaining == 0)
                        {
                            _state = _bfinal ? State.Done : State.BlockHeader;
                        }
                        else
                        {
                            _state = State.StoredBody;
                        }
                        break;
                    }

                    case State.StoredBody:
                    {
                        while (_storedRemaining > 0)
                        {
                            if (outPos >= output.Length)
                            {
                                bytesConsumed = inPos;
                                bytesWritten = outPos;
                                return OperationStatus.DestinationTooSmall;
                            }
                            if (!TryReadAlignedByte(input, ref inPos, out byte b))
                            {
                                bytesConsumed = inPos;
                                bytesWritten = outPos;
                                return OperationStatus.NeedMoreData;
                            }
                            output[outPos++] = b;
                            _window[_winPos] = b;
                            _winPos = (_winPos + 1) & WindowMask;
                            if (_winFill < WindowSize) _winFill++;
                            _storedRemaining--;
                        }
                        _state = _bfinal ? State.Done : State.BlockHeader;
                        break;
                    }

                    case State.DynamicHeader:
                    {
                        if (!TryReadBits(input, ref inPos, 14, out uint dyn))
                        {
                            bytesConsumed = inPos;
                            bytesWritten = outPos;
                            return OperationStatus.NeedMoreData;
                        }
                        _hlit = (int)(dyn & 0x1Fu) + 257;
                        _hdist = (int)((dyn >> 5) & 0x1Fu) + 1;
                        _hclen = (int)((dyn >> 10) & 0x0Fu) + 4;
                        if (_hlit > 286 || _hdist > 30)
                        {
                            _state = State.Faulted;
                            bytesConsumed = inPos;
                            bytesWritten = outPos;
                            return OperationStatus.InvalidData;
                        }
                        for (int i = 0; i < 19; i++) _clLens[i] = 0;
                        _clIdx = 0;
                        _state = State.DynamicCodeLengths;
                        break;
                    }

                    case State.DynamicCodeLengths:
                    {
                        while (_clIdx < _hclen)
                        {
                            if (!TryReadBits(input, ref inPos, 3, out uint cl))
                            {
                                bytesConsumed = inPos;
                                bytesWritten = outPos;
                                return OperationStatus.NeedMoreData;
                            }
                            _clLens[DeflateCodec.ClOrder[_clIdx++]] = (int)cl;
                        }
                        _clTree = new HuffmanDecoder(_clLens, 19);
                        _totalLens = _hlit + _hdist;
                        _lenIdx = 0;
                        _state = State.DynamicTreeLengths;
                        break;
                    }

                    case State.DynamicTreeLengths:
                    {
                        while (_lenIdx < _totalLens)
                        {
                            Refill(input, ref inPos);
                            int res = _clTree.TryDecode(_bitBuf, _bitCount, out int sym, out int used);
                            if (res == 0)
                            {
                                bytesConsumed = inPos;
                                bytesWritten = outPos;
                                return OperationStatus.NeedMoreData;
                            }
                            if (res < 0)
                            {
                                _state = State.Faulted;
                                bytesConsumed = inPos;
                                bytesWritten = outPos;
                                return OperationStatus.InvalidData;
                            }
                            _bitBuf >>= used;
                            _bitCount -= used;

                            if (sym < 16)
                            {
                                _allLens[_lenIdx++] = sym;
                            }
                            else
                            {
                                if (sym == 16 && _lenIdx == 0)
                                {
                                    _state = State.Faulted;
                                    bytesConsumed = inPos;
                                    bytesWritten = outPos;
                                    return OperationStatus.InvalidData;
                                }
                                _pendingClSym = sym;
                                _state = State.DynamicTreeRepeat;
                                goto NextStep;
                            }
                        }
                        int[] distLens = new int[_hdist];
                        for (int i = 0; i < _hdist; i++) distLens[i] = _allLens[_hlit + i];
                        _litTree = new HuffmanDecoder(_allLens, _hlit);
                        _distTree = new HuffmanDecoder(distLens, _hdist);
                        _state = State.DecodeSymbol;
                        break;
                    }

                    case State.DynamicTreeRepeat:
                    {
                        int extraBits = _pendingClSym == 16 ? 2 : (_pendingClSym == 17 ? 3 : 7);
                        if (!TryReadBits(input, ref inPos, extraBits, out uint extra))
                        {
                            bytesConsumed = inPos;
                            bytesWritten = outPos;
                            return OperationStatus.NeedMoreData;
                        }
                        int rep = (int)extra + (_pendingClSym == 18 ? 11 : 3);
                        int val = _pendingClSym == 16 ? _allLens[_lenIdx - 1] : 0;
                        if (_lenIdx + rep > _totalLens)
                        {
                            _state = State.Faulted;
                            bytesConsumed = inPos;
                            bytesWritten = outPos;
                            return OperationStatus.InvalidData;
                        }
                        for (int r = 0; r < rep; r++) _allLens[_lenIdx++] = val;
                        _state = State.DynamicTreeLengths;
                        break;
                    }

                    case State.DecodeSymbol:
                    {
                        Refill(input, ref inPos);
                        int res = _litTree.TryDecode(_bitBuf, _bitCount, out int sym, out int used);
                        if (res == 0)
                        {
                            bytesConsumed = inPos;
                            bytesWritten = outPos;
                            return OperationStatus.NeedMoreData;
                        }
                        if (res < 0)
                        {
                            _state = State.Faulted;
                            bytesConsumed = inPos;
                            bytesWritten = outPos;
                            return OperationStatus.InvalidData;
                        }
                        _bitBuf >>= used;
                        _bitCount -= used;

                        if (sym < 256)
                        {
                            byte b = (byte)sym;
                            if (outPos < output.Length)
                            {
                                output[outPos++] = b;
                                _window[_winPos] = b;
                                _winPos = (_winPos + 1) & WindowMask;
                                if (_winFill < WindowSize) _winFill++;
                            }
                            else
                            {
                                _pendingLiteral = b;
                                _state = State.WriteLiteral;
                                bytesConsumed = inPos;
                                bytesWritten = outPos;
                                return OperationStatus.DestinationTooSmall;
                            }
                        }
                        else if (sym == 256)
                        {
                            _state = _bfinal ? State.Done : State.BlockHeader;
                        }
                        else
                        {
                            int lenIdx = sym - 257;
                            if (lenIdx < 0 || lenIdx >= DeflateCodec.LenBase.Length)
                            {
                                _state = State.Faulted;
                                bytesConsumed = inPos;
                                bytesWritten = outPos;
                                return OperationStatus.InvalidData;
                            }
                            _lenIdxSym = lenIdx;
                            _state = State.ReadLengthExtra;
                        }
                        break;
                    }

                    case State.WriteLiteral:
                    {
                        if (outPos >= output.Length)
                        {
                            bytesConsumed = inPos;
                            bytesWritten = outPos;
                            return OperationStatus.DestinationTooSmall;
                        }
                        byte b = _pendingLiteral;
                        output[outPos++] = b;
                        _window[_winPos] = b;
                        _winPos = (_winPos + 1) & WindowMask;
                        if (_winFill < WindowSize) _winFill++;
                        _state = State.DecodeSymbol;
                        break;
                    }

                    case State.ReadLengthExtra:
                    {
                        int extraBits = DeflateCodec.LenExtra[_lenIdxSym];
                        uint extra = 0;
                        if (extraBits > 0 && !TryReadBits(input, ref inPos, extraBits, out extra))
                        {
                            bytesConsumed = inPos;
                            bytesWritten = outPos;
                            return OperationStatus.NeedMoreData;
                        }
                        _matchLen = DeflateCodec.LenBase[_lenIdxSym] + (int)extra;
                        _state = State.ReadDistance;
                        break;
                    }

                    case State.ReadDistance:
                    {
                        Refill(input, ref inPos);
                        int res = _distTree.TryDecode(_bitBuf, _bitCount, out int distSym, out int used);
                        if (res == 0)
                        {
                            bytesConsumed = inPos;
                            bytesWritten = outPos;
                            return OperationStatus.NeedMoreData;
                        }
                        if (res < 0 || distSym < 0 || distSym >= DeflateCodec.DistBase.Length)
                        {
                            _state = State.Faulted;
                            bytesConsumed = inPos;
                            bytesWritten = outPos;
                            return OperationStatus.InvalidData;
                        }
                        _bitBuf >>= used;
                        _bitCount -= used;
                        _distSym = distSym;
                        _state = State.ReadDistanceExtra;
                        break;
                    }

                    case State.ReadDistanceExtra:
                    {
                        int extraBits = DeflateCodec.DistExtra[_distSym];
                        uint extra = 0;
                        if (extraBits > 0 && !TryReadBits(input, ref inPos, extraBits, out extra))
                        {
                            bytesConsumed = inPos;
                            bytesWritten = outPos;
                            return OperationStatus.NeedMoreData;
                        }
                        _matchDist = DeflateCodec.DistBase[_distSym] + (int)extra;
                        if (_matchDist <= 0 || _matchDist > _winFill)
                        {
                            _state = State.Faulted;
                            bytesConsumed = inPos;
                            bytesWritten = outPos;
                            return OperationStatus.InvalidData;
                        }
                        _state = State.CopyMatch;
                        break;
                    }

                    case State.CopyMatch:
                    {
                        while (_matchLen > 0)
                        {
                            if (outPos >= output.Length)
                            {
                                bytesConsumed = inPos;
                                bytesWritten = outPos;
                                return OperationStatus.DestinationTooSmall;
                            }
                            byte b = _window[(_winPos - _matchDist) & WindowMask];
                            output[outPos++] = b;
                            _window[_winPos] = b;
                            _winPos = (_winPos + 1) & WindowMask;
                            if (_winFill < WindowSize) _winFill++;
                            _matchLen--;
                        }
                        _state = State.DecodeSymbol;
                        break;
                    }
                }
            NextStep:;
            }
        }
    }

    /// <summary>
    /// O(1) 内存、支持 32KB 滑动窗口 LZ77 + Fixed Huffman + 真正 Z_SYNC_FLUSH 的 RFC 1951 流式压缩器。
    /// </summary>
    internal sealed class DeflateDeflater
    {
        private const int WindowSize = 32768;
        private const int WindowMask = WindowSize - 1;
        private const int BufferSize = WindowSize * 2; // 64KB sliding buffer
        private const int HashBits = 14;
        private const int HashSize = 1 << HashBits;
        private const int HashMask = HashSize - 1;
        private const int MaxMatch = 258;
        private const int OutBufCapacity = 16384;

        private readonly CompressionLevel _level;
        private readonly int _maxDist;
        private readonly int _maxChain;

        private readonly byte[] _window = new byte[BufferSize];
        private int _strStart;
        private int _lookaheadEnd;

        private readonly int[] _head;
        private readonly int[] _prev;

        private readonly byte[] _outBuf = new byte[OutBufCapacity];
        private int _outPos;
        private int _outLen;

        private ulong _bitBuf;
        private int _bitCount;

        private bool _inFixedBlock;
        private bool _finished;

        public DeflateDeflater(CompressionLevel level, int windowLog)
        {
            _level = level;
            int wLog = windowLog < 8 ? 8 : (windowLog > 15 ? 15 : windowLog);
            _maxDist = (1 << wLog);
            if (_maxDist > WindowSize) _maxDist = WindowSize;
            _maxChain = level == CompressionLevel.Fastest ? 4 : (level == CompressionLevel.SmallestSize ? 64 : 32);

            if (level != CompressionLevel.NoCompression)
            {
                _head = new int[HashSize];
                _prev = new int[WindowSize];
                ResetHash();
            }
        }

        public bool IsFinished => _finished && _outPos == _outLen;

        public void Reset()
        {
            _strStart = 0;
            _lookaheadEnd = 0;
            _outPos = 0;
            _outLen = 0;
            _bitBuf = 0;
            _bitCount = 0;
            _inFixedBlock = false;
            _finished = false;
            if (_head != null) ResetHash();
        }

        private void ResetHash()
        {
            for (int i = 0; i < HashSize; i++) _head[i] = -1;
            for (int i = 0; i < WindowSize; i++) _prev[i] = -1;
        }

        private void WriteBits(uint value, int count)
        {
            _bitBuf |= ((ulong)value) << _bitCount;
            _bitCount += count;
            while (_bitCount >= 8)
            {
                _outBuf[_outLen++] = (byte)(_bitBuf & 0xFF);
                _bitBuf >>= 8;
                _bitCount -= 8;
            }
        }

        private void WriteBitsRev(uint code, int len)
        {
            uint rev = 0;
            for (int i = 0; i < len; i++)
            {
                rev = (rev << 1) | (code & 1u);
                code >>= 1;
            }
            WriteBits(rev, len);
        }

        private void AlignByte()
        {
            if (_bitCount > 0)
            {
                _outBuf[_outLen++] = (byte)(_bitBuf & 0xFF);
                _bitBuf = 0;
                _bitCount = 0;
            }
        }

        private void WriteRawByte(byte b)
        {
            _outBuf[_outLen++] = b;
        }

        private void WriteFixedLitLen(int sym)
        {
            if (sym <= 143) WriteBitsRev((uint)(0x30 + sym), 8);
            else if (sym <= 255) WriteBitsRev((uint)(0x190 + (sym - 144)), 9);
            else if (sym <= 279) WriteBitsRev((uint)(sym - 256), 7);
            else WriteBitsRev((uint)(0xC0 + (sym - 280)), 8);
        }

        private void WriteLengthSymbol(int length)
        {
            int idx = 0;
            for (int i = DeflateCodec.LenBase.Length - 1; i >= 0; i--)
            {
                if (length >= DeflateCodec.LenBase[i]) { idx = i; break; }
            }
            WriteFixedLitLen(257 + idx);
            int extra = DeflateCodec.LenExtra[idx];
            if (extra > 0) WriteBits((uint)(length - DeflateCodec.LenBase[idx]), extra);
        }

        private void WriteDistanceSymbol(int dist)
        {
            int idx = 0;
            for (int i = DeflateCodec.DistBase.Length - 1; i >= 0; i--)
            {
                if (dist >= DeflateCodec.DistBase[i]) { idx = i; break; }
            }
            WriteBitsRev((uint)idx, 5);
            int extra = DeflateCodec.DistExtra[idx];
            if (extra > 0) WriteBits((uint)(dist - DeflateCodec.DistBase[idx]), extra);
        }

        private void SlideWindow()
        {
            Buffer.BlockCopy(_window, WindowSize, _window, 0, WindowSize);
            _strStart -= WindowSize;
            _lookaheadEnd -= WindowSize;
            if (_head != null)
            {
                for (int i = 0; i < HashSize; i++)
                {
                    int m = _head[i];
                    _head[i] = m >= WindowSize ? (m - WindowSize) : -1;
                }
                for (int i = 0; i < WindowSize; i++)
                {
                    int m = _prev[i];
                    _prev[i] = m >= WindowSize ? (m - WindowSize) : -1;
                }
            }
        }

        private void DrainOutput(Span<byte> output, ref int outPos)
        {
            int avail = _outLen - _outPos;
            if (avail <= 0) return;
            int toCopy = output.Length - outPos;
            if (toCopy <= 0) return;
            if (toCopy > avail) toCopy = avail;
            new ReadOnlySpan<byte>(_outBuf, _outPos, toCopy).CopyTo(output.Slice(outPos, toCopy));
            _outPos += toCopy;
            outPos += toCopy;
            if (_outPos == _outLen)
            {
                _outPos = 0;
                _outLen = 0;
            }
        }

        private void EmitStoredChunk(int chunkLen, bool isFinal)
        {
            WriteBits(isFinal ? 1u : 0u, 1);
            WriteBits(0u, 2); // BTYPE = 00
            AlignByte();
            ushort len = (ushort)chunkLen;
            ushort nlen = (ushort)~len;
            WriteRawByte((byte)(len & 0xFF));
            WriteRawByte((byte)(len >> 8));
            WriteRawByte((byte)(nlen & 0xFF));
            WriteRawByte((byte)(nlen >> 8));
            if (chunkLen > 0)
            {
                Buffer.BlockCopy(_window, _strStart, _outBuf, _outLen, chunkLen);
                _outLen += chunkLen;
                _strStart += chunkLen;
            }
        }

        public OperationStatus Deflate(ReadOnlySpan<byte> input, Span<byte> output, out int bytesConsumed, out int bytesWritten, DeflateFlushMode flushMode)
        {
            int inPos = 0;
            int outPos = 0;

            DrainOutput(output, ref outPos);
            if (_outPos < _outLen)
            {
                bytesConsumed = 0;
                bytesWritten = outPos;
                return OperationStatus.DestinationTooSmall;
            }

            if (_finished)
            {
                bytesConsumed = 0;
                bytesWritten = outPos;
                return OperationStatus.Done;
            }

            while (true)
            {
                // Fill sliding window from input
                if (inPos < input.Length)
                {
                    if (_strStart >= WindowSize + 16384)
                    {
                        SlideWindow();
                    }
                    int room = BufferSize - _lookaheadEnd;
                    if (room > 0)
                    {
                        int take = input.Length - inPos;
                        if (take > room) take = room;
                        input.Slice(inPos, take).CopyTo(new Span<byte>(_window, _lookaheadEnd, take));
                        _lookaheadEnd += take;
                        inPos += take;
                    }
                }

                int avail = _lookaheadEnd - _strStart;

                if (_level == CompressionLevel.NoCompression)
                {
                    // Max stored chunk that fits in _outBuf with 8-byte header margin
                    const int MaxStoredPerStep = OutBufCapacity - 16;
                    if (avail >= MaxStoredPerStep)
                    {
                        EmitStoredChunk(MaxStoredPerStep, isFinal: false);
                        DrainOutput(output, ref outPos);
                        if (_outPos < _outLen)
                        {
                            bytesConsumed = inPos;
                            bytesWritten = outPos;
                            return OperationStatus.DestinationTooSmall;
                        }
                        continue;
                    }

                    if (inPos < input.Length) continue;

                    if (flushMode == DeflateFlushMode.None)
                    {
                        bytesConsumed = inPos;
                        bytesWritten = outPos;
                        return OperationStatus.Done;
                    }

                    if (flushMode == DeflateFlushMode.SyncFlush)
                    {
                        if (avail > 0)
                        {
                            EmitStoredChunk(avail, isFinal: false);
                        }
                        else
                        {
                            // Empty stored block (Z_SYNC_FLUSH marker)
                            EmitStoredChunk(0, isFinal: false);
                        }
                        DrainOutput(output, ref outPos);
                        bytesConsumed = inPos;
                        bytesWritten = outPos;
                        return _outPos < _outLen ? OperationStatus.DestinationTooSmall : OperationStatus.Done;
                    }

                    // Finish
                    EmitStoredChunk(avail, isFinal: true);
                    _finished = true;
                    DrainOutput(output, ref outPos);
                    bytesConsumed = inPos;
                    bytesWritten = outPos;
                    return _outPos < _outLen ? OperationStatus.DestinationTooSmall : OperationStatus.Done;
                }
                else
                {
                    // LZ77 + Fixed Huffman incremental compression
                    int minLookahead = (flushMode != DeflateFlushMode.None && inPos == input.Length) ? 1 : MaxMatch;

                    while ((_lookaheadEnd - _strStart) >= minLookahead && _outLen < OutBufCapacity - 64)
                    {
                        if (!_inFixedBlock)
                        {
                            WriteBits(0u, 1); // BFINAL = 0
                            WriteBits(1u, 2); // BTYPE = 01 (Fixed Huffman)
                            _inFixedBlock = true;
                        }

                        int bestLen = 0;
                        int bestDist = 0;
                        int maxL = _lookaheadEnd - _strStart;
                        if (maxL > MaxMatch) maxL = MaxMatch;

                        if (maxL >= 3)
                        {
                            int h = (((_window[_strStart] << 10) ^ (_window[_strStart + 1] << 5) ^ _window[_strStart + 2]) & HashMask);
                            int cand = _head[h];
                            _prev[_strStart & WindowMask] = cand;
                            _head[h] = _strStart;

                            int steps = 0;
                            while (cand >= 0 && (_strStart - cand) <= _maxDist && (_strStart - cand) > 0 && steps < _maxChain)
                            {
                                steps++;
                                if (bestLen < maxL && _window[cand + bestLen] == _window[_strStart + bestLen])
                                {
                                    int l = 0;
                                    while (l < maxL && _window[cand + l] == _window[_strStart + l]) l++;
                                    if (l >= 3 && l > bestLen)
                                    {
                                        bestLen = l;
                                        bestDist = _strStart - cand;
                                        if (bestLen == maxL) break;
                                    }
                                }
                                int nextCand = _prev[cand & WindowMask];
                                if (nextCand >= cand) break;
                                cand = nextCand;
                            }
                        }

                        if (bestLen >= 3)
                        {
                            WriteLengthSymbol(bestLen);
                            WriteDistanceSymbol(bestDist);
                            for (int k = 1; k < bestLen; k++)
                            {
                                int p = _strStart + k;
                                if (p + 2 < _lookaheadEnd)
                                {
                                    int h = (((_window[p] << 10) ^ (_window[p + 1] << 5) ^ _window[p + 2]) & HashMask);
                                    _prev[p & WindowMask] = _head[h];
                                    _head[h] = p;
                                }
                            }
                            _strStart += bestLen;
                        }
                        else
                        {
                            WriteFixedLitLen(_window[_strStart]);
                            _strStart++;
                        }

                        if (_strStart >= WindowSize + 16384)
                        {
                            SlideWindow();
                        }
                    }

                    DrainOutput(output, ref outPos);
                    if (_outPos < _outLen)
                    {
                        bytesConsumed = inPos;
                        bytesWritten = outPos;
                        return OperationStatus.DestinationTooSmall;
                    }

                    // If we still have input or lookahead to process, loop
                    if (inPos < input.Length || (_lookaheadEnd - _strStart) >= minLookahead)
                    {
                        continue;
                    }

                    if (flushMode == DeflateFlushMode.None)
                    {
                        bytesConsumed = inPos;
                        bytesWritten = outPos;
                        return OperationStatus.Done;
                    }

                    if (flushMode == DeflateFlushMode.SyncFlush)
                    {
                        if (_inFixedBlock)
                        {
                            WriteFixedLitLen(256); // End of current block
                            _inFixedBlock = false;
                        }
                        // Z_SYNC_FLUSH: empty non-final stored block to byte-align while preserving 32KB dictionary
                        WriteBits(0u, 1); // BFINAL = 0
                        WriteBits(0u, 2); // BTYPE = 00 (Stored)
                        AlignByte();
                        WriteRawByte(0x00);
                        WriteRawByte(0x00);
                        WriteRawByte(0xFF);
                        WriteRawByte(0xFF);
                        DrainOutput(output, ref outPos);
                        bytesConsumed = inPos;
                        bytesWritten = outPos;
                        return _outPos < _outLen ? OperationStatus.DestinationTooSmall : OperationStatus.Done;
                    }

                    // Finish
                    if (_inFixedBlock)
                    {
                        WriteFixedLitLen(256);
                        _inFixedBlock = false;
                    }
                    // Final empty Fixed Huffman block (BFINAL=1, BTYPE=01, EOB=256)
                    WriteBits(1u, 1);
                    WriteBits(1u, 2);
                    WriteFixedLitLen(256);
                    AlignByte();
                    _finished = true;
                    DrainOutput(output, ref outPos);
                    bytesConsumed = inPos;
                    bytesWritten = outPos;
                    return _outPos < _outLen ? OperationStatus.DestinationTooSmall : OperationStatus.Done;
                }
            }
        }
    }

    /// <summary>
    /// 统一的流式编码引擎：支持 Raw Deflate (RFC 1951)、GZip (RFC 1952)、ZLib (RFC 1950)，O(1) 内存。
    /// </summary>
    internal sealed class StreamingCompressionEncoder
    {
        private readonly StreamingCodecFormat _format;
        private readonly DeflateDeflater _deflater;
        private readonly int _windowLog;
        private readonly CompressionLevel _level;

        private readonly byte[] _prefixBuf = new byte[10];
        private int _prefixPos;
        private int _prefixLen;
        private bool _headerQueued;

        private readonly byte[] _trailerBuf = new byte[8];
        private int _trailerPos;
        private int _trailerLen;
        private bool _trailerQueued;

        private uint _crc32;
        private uint _isize;
        private uint _adlerA = 1u;
        private uint _adlerB;
        private bool _finished;

        public StreamingCompressionEncoder(StreamingCodecFormat format, CompressionLevel level, int windowLog)
        {
            _format = format;
            _level = level;
            _windowLog = windowLog < 8 ? 8 : (windowLog > 15 ? 15 : windowLog);
            _deflater = new DeflateDeflater(level, _windowLog);
        }

        public bool IsFinished => _finished;

        public void Reset()
        {
            _deflater.Reset();
            _prefixPos = 0;
            _prefixLen = 0;
            _headerQueued = false;
            _trailerPos = 0;
            _trailerLen = 0;
            _trailerQueued = false;
            _crc32 = 0;
            _isize = 0;
            _adlerA = 1u;
            _adlerB = 0;
            _finished = false;
        }

        private void EnsureHeaderQueued()
        {
            if (_headerQueued) return;
            _headerQueued = true;
            if (_format == StreamingCodecFormat.GZip)
            {
                _prefixBuf[0] = 0x1F;
                _prefixBuf[1] = 0x8B;
                _prefixBuf[2] = 0x08;
                _prefixBuf[3] = 0x00;
                _prefixBuf[4] = 0x00;
                _prefixBuf[5] = 0x00;
                _prefixBuf[6] = 0x00;
                _prefixBuf[7] = 0x00;
                _prefixBuf[8] = _level == CompressionLevel.SmallestSize ? (byte)2 : (_level == CompressionLevel.Fastest ? (byte)4 : (byte)0);
                _prefixBuf[9] = 0x0A;
                _prefixPos = 0;
                _prefixLen = 10;
            }
            else if (_format == StreamingCodecFormat.ZLib)
            {
                int cmf = ((_windowLog - 8) << 4) | 8;
                int flevel = _level == CompressionLevel.NoCompression ? 0 : (_level == CompressionLevel.Fastest ? 1 : (_level == CompressionLevel.SmallestSize ? 3 : 2));
                int flg = flevel << 6;
                int rem = ((cmf << 8) + flg) % 31;
                if (rem != 0) flg += (31 - rem);
                _prefixBuf[0] = (byte)cmf;
                _prefixBuf[1] = (byte)flg;
                _prefixPos = 0;
                _prefixLen = 2;
            }
        }

        private void QueueTrailer()
        {
            if (_trailerQueued) return;
            _trailerQueued = true;
            if (_format == StreamingCodecFormat.GZip)
            {
                _trailerBuf[0] = (byte)(_crc32 & 0xFF);
                _trailerBuf[1] = (byte)((_crc32 >> 8) & 0xFF);
                _trailerBuf[2] = (byte)((_crc32 >> 16) & 0xFF);
                _trailerBuf[3] = (byte)((_crc32 >> 24) & 0xFF);
                _trailerBuf[4] = (byte)(_isize & 0xFF);
                _trailerBuf[5] = (byte)((_isize >> 8) & 0xFF);
                _trailerBuf[6] = (byte)((_isize >> 16) & 0xFF);
                _trailerBuf[7] = (byte)((_isize >> 24) & 0xFF);
                _trailerPos = 0;
                _trailerLen = 8;
            }
            else if (_format == StreamingCodecFormat.ZLib)
            {
                uint adler = (_adlerB << 16) | _adlerA;
                _trailerBuf[0] = (byte)((adler >> 24) & 0xFF);
                _trailerBuf[1] = (byte)((adler >> 16) & 0xFF);
                _trailerBuf[2] = (byte)((adler >> 8) & 0xFF);
                _trailerBuf[3] = (byte)(adler & 0xFF);
                _trailerPos = 0;
                _trailerLen = 4;
            }
        }

        public OperationStatus Compress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesConsumed, out int bytesWritten, DeflateFlushMode flushMode)
        {
            bytesConsumed = 0;
            bytesWritten = 0;

            if (_finished) return OperationStatus.Done;

            EnsureHeaderQueued();

            // 1. Drain header bytes first
            if (_prefixPos < _prefixLen)
            {
                int avail = _prefixLen - _prefixPos;
                int copy = avail < destination.Length ? avail : destination.Length;
                if (copy == 0) return OperationStatus.DestinationTooSmall;
                new ReadOnlySpan<byte>(_prefixBuf, _prefixPos, copy).CopyTo(destination.Slice(0, copy));
                _prefixPos += copy;
                bytesWritten += copy;
                if (_prefixPos < _prefixLen) return OperationStatus.DestinationTooSmall;
            }

            // 2. Deflate payload if not yet finished
            if (!_deflater.IsFinished)
            {
                OperationStatus st = _deflater.Deflate(source, destination.Slice(bytesWritten), out int consumed, out int written, flushMode);
                if (consumed > 0)
                {
                    ReadOnlySpan<byte> consumedSlice = source.Slice(0, consumed);
                    if (_format == StreamingCodecFormat.GZip)
                    {
                        _crc32 = DeflateCodec.UpdateCrc32(_crc32, consumedSlice);
                        unchecked { _isize += (uint)consumed; }
                    }
                    else if (_format == StreamingCodecFormat.ZLib)
                    {
                        DeflateCodec.UpdateAdler32(ref _adlerA, ref _adlerB, consumedSlice);
                    }
                    bytesConsumed = consumed;
                }
                bytesWritten += written;
                if (st != OperationStatus.Done)
                {
                    return st;
                }
                if (flushMode != DeflateFlushMode.Finish)
                {
                    return OperationStatus.Done;
                }
            }

            // 3. Emit trailer on Finish
            QueueTrailer();
            if (_trailerPos < _trailerLen)
            {
                int avail = _trailerLen - _trailerPos;
                int remDest = destination.Length - bytesWritten;
                int copy = avail < remDest ? avail : remDest;
                if (copy > 0)
                {
                    new ReadOnlySpan<byte>(_trailerBuf, _trailerPos, copy).CopyTo(destination.Slice(bytesWritten, copy));
                    _trailerPos += copy;
                    bytesWritten += copy;
                }
                if (_trailerPos < _trailerLen)
                {
                    return OperationStatus.DestinationTooSmall;
                }
            }

            _finished = true;
            return OperationStatus.Done;
        }
    }

    /// <summary>
    /// 统一的流式解码引擎：支持 Raw Deflate (RFC 1951)、GZip (RFC 1952，含多成员与 CRC32/ISIZE 校验)、ZLib (RFC 1950，含 Adler32 校验)。
    /// </summary>
    internal sealed class StreamingCompressionDecoder
    {
        private enum State
        {
            GZipHeaderFixed,
            GZipExtraLen,
            GZipExtraData,
            GZipOrigName,
            GZipComment,
            GZipHeaderCrc,
            ZLibHeader,
            Body,
            Trailer,
            Done,
            Faulted
        }

        private readonly StreamingCodecFormat _format;
        private readonly DeflateInflater _inflater = new DeflateInflater();
        private State _state;

        // GZip / ZLib header parsing
        private readonly byte[] _hdrBuf = new byte[10];
        private int _hdrPos;
        private byte _gzipFlags;
        private int _extraRemaining;

        // Trailer parsing
        private readonly byte[] _trailerBuf = new byte[8];
        private int _trailerPos;
        private int _trailerExpectedLen;

        // Incremental checksums
        private uint _crc32;
        private uint _isize;
        private uint _adlerA = 1u;
        private uint _adlerB;

        public StreamingCompressionDecoder(StreamingCodecFormat format)
        {
            _format = format;
            Reset();
        }

        public bool IsDone => _state == State.Done;
        public bool IsFaulted => _state == State.Faulted;
        public int UnconsumedBufferedBytes => _inflater.UnconsumedBufferedBytes;

        public void ClearBufferedBytes() => _inflater.ClearBufferedBytes();

        public void Reset()
        {
            _inflater.Reset();
            _hdrPos = 0;
            _gzipFlags = 0;
            _extraRemaining = 0;
            _trailerPos = 0;
            _trailerExpectedLen = _format == StreamingCodecFormat.GZip ? 8 : (_format == StreamingCodecFormat.ZLib ? 4 : 0);
            _crc32 = 0;
            _isize = 0;
            _adlerA = 1u;
            _adlerB = 0;
            _state = _format == StreamingCodecFormat.GZip ? State.GZipHeaderFixed :
                     (_format == StreamingCodecFormat.ZLib ? State.ZLibHeader : State.Body);
        }

        public OperationStatus Decompress(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesConsumed, out int bytesWritten)
        {
            if (_state == State.Done)
            {
                bytesConsumed = 0;
                bytesWritten = 0;
                return OperationStatus.Done;
            }
            if (_state == State.Faulted)
            {
                bytesConsumed = 0;
                bytesWritten = 0;
                return OperationStatus.InvalidData;
            }
            if (destination.IsEmpty && !source.IsEmpty)
            {
                bytesConsumed = 0;
                bytesWritten = 0;
                return OperationStatus.DestinationTooSmall;
            }

            int inPos = 0;
            int outPos = 0;

            while (true)
            {
                switch (_state)
                {
                    case State.Done:
                        bytesConsumed = inPos;
                        bytesWritten = outPos;
                        return OperationStatus.Done;

                    case State.Faulted:
                        bytesConsumed = inPos;
                        bytesWritten = outPos;
                        return OperationStatus.InvalidData;

                    case State.GZipHeaderFixed:
                    {
                        while (_hdrPos < 10)
                        {
                            if (inPos >= source.Length)
                            {
                                bytesConsumed = inPos;
                                bytesWritten = outPos;
                                return OperationStatus.NeedMoreData;
                            }
                            byte b = source[inPos++];
                            _hdrBuf[_hdrPos++] = b;
                            if ((_hdrPos == 1 && b != 0x1F) ||
                                (_hdrPos == 2 && b != 0x8B) ||
                                (_hdrPos == 3 && b != 0x08) ||
                                (_hdrPos == 4 && (b & 0xE0) != 0))
                            {
                                _state = State.Faulted;
                                bytesConsumed = inPos;
                                bytesWritten = outPos;
                                return OperationStatus.InvalidData;
                            }
                        }
                        _gzipFlags = _hdrBuf[3];
                        _hdrPos = 0;
                        _state = (_gzipFlags & 4) != 0 ? State.GZipExtraLen :
                                 ((_gzipFlags & 8) != 0 ? State.GZipOrigName :
                                 ((_gzipFlags & 16) != 0 ? State.GZipComment :
                                 ((_gzipFlags & 2) != 0 ? State.GZipHeaderCrc : State.Body)));
                        break;
                    }

                    case State.GZipExtraLen:
                    {
                        while (_hdrPos < 2)
                        {
                            if (inPos >= source.Length)
                            {
                                bytesConsumed = inPos;
                                bytesWritten = outPos;
                                return OperationStatus.NeedMoreData;
                            }
                            _hdrBuf[_hdrPos++] = source[inPos++];
                        }
                        _extraRemaining = _hdrBuf[0] | (_hdrBuf[1] << 8);
                        _hdrPos = 0;
                        _state = State.GZipExtraData;
                        break;
                    }

                    case State.GZipExtraData:
                    {
                        int skip = source.Length - inPos;
                        if (skip > _extraRemaining) skip = _extraRemaining;
                        inPos += skip;
                        _extraRemaining -= skip;
                        if (_extraRemaining > 0)
                        {
                            bytesConsumed = inPos;
                            bytesWritten = outPos;
                            return OperationStatus.NeedMoreData;
                        }
                        _state = (_gzipFlags & 8) != 0 ? State.GZipOrigName :
                                 ((_gzipFlags & 16) != 0 ? State.GZipComment :
                                 ((_gzipFlags & 2) != 0 ? State.GZipHeaderCrc : State.Body));
                        break;
                    }

                    case State.GZipOrigName:
                    {
                        while (true)
                        {
                            if (inPos >= source.Length)
                            {
                                bytesConsumed = inPos;
                                bytesWritten = outPos;
                                return OperationStatus.NeedMoreData;
                            }
                            if (source[inPos++] == 0) break;
                        }
                        _state = (_gzipFlags & 16) != 0 ? State.GZipComment :
                                 ((_gzipFlags & 2) != 0 ? State.GZipHeaderCrc : State.Body);
                        break;
                    }

                    case State.GZipComment:
                    {
                        while (true)
                        {
                            if (inPos >= source.Length)
                            {
                                bytesConsumed = inPos;
                                bytesWritten = outPos;
                                return OperationStatus.NeedMoreData;
                            }
                            if (source[inPos++] == 0) break;
                        }
                        _state = (_gzipFlags & 2) != 0 ? State.GZipHeaderCrc : State.Body;
                        break;
                    }

                    case State.GZipHeaderCrc:
                    {
                        while (_hdrPos < 2)
                        {
                            if (inPos >= source.Length)
                            {
                                bytesConsumed = inPos;
                                bytesWritten = outPos;
                                return OperationStatus.NeedMoreData;
                            }
                            _hdrBuf[_hdrPos++] = source[inPos++];
                        }
                        _hdrPos = 0;
                        _state = State.Body;
                        break;
                    }

                    case State.ZLibHeader:
                    {
                        while (_hdrPos < 2)
                        {
                            if (inPos >= source.Length)
                            {
                                bytesConsumed = inPos;
                                bytesWritten = outPos;
                                return OperationStatus.NeedMoreData;
                            }
                            byte b = source[inPos++];
                            _hdrBuf[_hdrPos++] = b;
                            if (_hdrPos == 1 && ((b & 0x0F) != 8 || (b >> 4) > 7))
                            {
                                _state = State.Faulted;
                                bytesConsumed = inPos;
                                bytesWritten = outPos;
                                return OperationStatus.InvalidData;
                            }
                        }
                        int cmf = _hdrBuf[0];
                        int flg = _hdrBuf[1];
                        if (((cmf << 8) + flg) % 31 != 0 || (flg & 0x20) != 0)
                        {
                            _state = State.Faulted;
                            bytesConsumed = inPos;
                            bytesWritten = outPos;
                            return OperationStatus.InvalidData;
                        }
                        _hdrPos = 0;
                        _state = State.Body;
                        break;
                    }

                    case State.Body:
                    {
                        OperationStatus st = _inflater.Inflate(source.Slice(inPos), destination.Slice(outPos), out int consumed, out int written);
                        inPos += consumed;
                        if (written > 0)
                        {
                            ReadOnlySpan<byte> outSlice = destination.Slice(outPos, written);
                            if (_format == StreamingCodecFormat.GZip)
                            {
                                _crc32 = DeflateCodec.UpdateCrc32(_crc32, outSlice);
                                unchecked { _isize += (uint)written; }
                            }
                            else if (_format == StreamingCodecFormat.ZLib)
                            {
                                DeflateCodec.UpdateAdler32(ref _adlerA, ref _adlerB, outSlice);
                            }
                            outPos += written;
                        }

                        if (st == OperationStatus.Done)
                        {
                            if (_trailerExpectedLen == 0)
                            {
                                _state = State.Done;
                                bytesConsumed = inPos;
                                bytesWritten = outPos;
                                return OperationStatus.Done;
                            }
                            _trailerPos = 0;
                            _state = State.Trailer;
                            break;
                        }

                        if (st == OperationStatus.InvalidData)
                        {
                            _state = State.Faulted;
                        }
                        bytesConsumed = inPos;
                        bytesWritten = outPos;
                        return st;
                    }

                    case State.Trailer:
                    {
                        // Drain any leftover whole bytes still inside _inflater's bit buffer first
                        if (_inflater.UnconsumedBufferedBytes > 0 && _trailerPos < _trailerExpectedLen)
                        {
                            int pulled = _inflater.DrainBufferedBytes(new Span<byte>(_trailerBuf, _trailerPos, _trailerExpectedLen - _trailerPos));
                            _trailerPos += pulled;
                        }
                        while (_trailerPos < _trailerExpectedLen)
                        {
                            if (inPos >= source.Length)
                            {
                                bytesConsumed = inPos;
                                bytesWritten = outPos;
                                return OperationStatus.NeedMoreData;
                            }
                            _trailerBuf[_trailerPos++] = source[inPos++];
                        }

                        if (_format == StreamingCodecFormat.GZip)
                        {
                            uint expectedCrc = _trailerBuf[0] | ((uint)_trailerBuf[1] << 8) | ((uint)_trailerBuf[2] << 16) | ((uint)_trailerBuf[3] << 24);
                            uint expectedIsize = _trailerBuf[4] | ((uint)_trailerBuf[5] << 8) | ((uint)_trailerBuf[6] << 16) | ((uint)_trailerBuf[7] << 24);
                            if (expectedCrc != _crc32 || expectedIsize != _isize)
                            {
                                _state = State.Faulted;
                                bytesConsumed = inPos;
                                bytesWritten = outPos;
                                return OperationStatus.InvalidData;
                            }
                        }
                        else if (_format == StreamingCodecFormat.ZLib)
                        {
                            uint expectedAdler = ((uint)_trailerBuf[0] << 24) | ((uint)_trailerBuf[1] << 16) | ((uint)_trailerBuf[2] << 8) | _trailerBuf[3];
                            uint actualAdler = (_adlerB << 16) | _adlerA;
                            if (expectedAdler != actualAdler)
                            {
                                _state = State.Faulted;
                                bytesConsumed = inPos;
                                bytesWritten = outPos;
                                return OperationStatus.InvalidData;
                            }
                        }

                        _state = State.Done;
                        bytesConsumed = inPos;
                        bytesWritten = outPos;
                        return OperationStatus.Done;
                    }
                }
            }
        }
    }

    public class InvalidDataException : SystemException
    {
        public InvalidDataException() : base("Found invalid data while decoding.") { }
        public InvalidDataException(string message) : base(message) { }
    }
}
