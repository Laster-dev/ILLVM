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

    /// <summary>
    /// 标准 RFC 1951 DEFLATE / RFC 1952 GZip (CRC32) / RFC 1950 ZLib (Adler32) 纯 C# 零 CRT 编解码器。
    /// 支持全部三种 DEFLATE 块类型（Stored / Fixed Huffman / Dynamic Huffman）解压与 LZ77 + Fixed Huffman 压缩。
    /// </summary>
    internal static class DeflateCodec
    {
        private static readonly int[] LenBase = new int[]
        {
            3, 4, 5, 6, 7, 8, 9, 10, 11, 13, 15, 17, 19, 23, 27, 31,
            35, 43, 51, 59, 67, 83, 99, 115, 131, 163, 195, 227, 258
        };
        private static readonly int[] LenExtra = new int[]
        {
            0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2,
            3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 0
        };
        private static readonly int[] DistBase = new int[]
        {
            1, 2, 3, 4, 5, 7, 9, 13, 17, 25, 33, 49, 65, 97, 129, 193,
            257, 385, 513, 769, 1025, 1537, 2049, 3073, 4097, 6145, 8193, 12289, 16385, 24577
        };
        private static readonly int[] DistExtra = new int[]
        {
            0, 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6,
            7, 7, 8, 8, 9, 9, 10, 10, 11, 11, 12, 12, 13, 13
        };
        private static readonly int[] ClOrder = new int[]
        {
            16, 17, 18, 0, 8, 7, 9, 6, 10, 5, 11, 4, 12, 3, 13, 2, 14, 1, 15
        };

        private static uint[] s_crc32Table;

        public static uint ComputeCrc32(byte[] data, int offset, int count)
        {
            if (s_crc32Table == null)
            {
                uint[] t = new uint[256];
                for (uint i = 0; i < 256; i++)
                {
                    uint c = i;
                    for (int k = 0; k < 8; k++)
                        c = (c & 1) != 0 ? (0xEDB88320u ^ (c >> 1)) : (c >> 1);
                    t[i] = c;
                }
                s_crc32Table = t;
            }
            uint crc = 0xFFFFFFFFu;
            for (int i = 0; i < count; i++)
                crc = s_crc32Table[(crc ^ data[offset + i]) & 0xFF] ^ (crc >> 8);
            return crc ^ 0xFFFFFFFFu;
        }

        public static uint ComputeAdler32(byte[] data, int offset, int count)
        {
            uint a = 1, b = 0;
            for (int i = 0; i < count; i++)
            {
                a = (a + data[offset + i]) % 65521u;
                b = (b + a) % 65521u;
            }
            return (b << 16) | a;
        }

        // ==================== DEFLATE COMPRESSOR (RFC 1951) ====================
        private sealed class BitWriter
        {
            private readonly MemoryStream _ms = new MemoryStream();
            private uint _buf;
            private int _bits;

            public void WriteBits(uint value, int count)
            {
                _buf |= (value << _bits);
                _bits += count;
                while (_bits >= 8)
                {
                    _ms.WriteByte((byte)(_buf & 0xFF));
                    _buf >>= 8;
                    _bits -= 8;
                }
            }

            public void WriteBitsRev(uint code, int len)
            {
                uint rev = 0;
                for (int i = 0; i < len; i++)
                {
                    rev = (rev << 1) | (code & 1);
                    code >>= 1;
                }
                WriteBits(rev, len);
            }

            public void AlignByte()
            {
                if (_bits > 0)
                {
                    _ms.WriteByte((byte)(_buf & 0xFF));
                    _buf = 0;
                    _bits = 0;
                }
            }

            public void WriteByteRaw(byte b) => _ms.WriteByte(b);
            public void WriteBytesRaw(byte[] data, int offset, int count) => _ms.Write(data, offset, count);

            public byte[] ToArray()
            {
                AlignByte();
                return _ms.ToArray();
            }
        }

        public static byte[] Compress(byte[] input, CompressionLevel level)
        {
            var bw = new BitWriter();
            if (level == CompressionLevel.NoCompression || input.Length == 0)
            {
                CompressStored(bw, input);
                return bw.ToArray();
            }

            // Fixed Huffman block (BFINAL=1, BTYPE=01)
            bw.WriteBits(1, 1);
            bw.WriteBits(1, 2);

            // LZ77 with 32KB hash table (3-byte trigram)
            const int hashBits = 14;
            const int hashSize = 1 << hashBits;
            int[] head = new int[hashSize];
            for (int i = 0; i < hashSize; i++) head[i] = -1;
            int maxChain = level == CompressionLevel.Fastest ? 4 : 32;
            int[] prev = new int[input.Length];

            int pos = 0;
            while (pos < input.Length)
            {
                int bestLen = 0;
                int bestDist = 0;

                if (pos + 2 < input.Length)
                {
                    int h = (((input[pos] << 10) ^ (input[pos + 1] << 5) ^ input[pos + 2]) & (hashSize - 1));
                    int cand = head[h];
                    prev[pos] = cand;
                    head[h] = pos;

                    int steps = 0;
                    while (cand >= 0 && pos - cand <= 32768 && steps < maxChain)
                    {
                        steps++;
                        int maxL = input.Length - pos;
                        if (maxL > 258) maxL = 258;
                        if (bestLen < maxL && input[cand + bestLen] == input[pos + bestLen])
                        {
                            int l = 0;
                            while (l < maxL && input[cand + l] == input[pos + l]) l++;
                            if (l >= 3 && l > bestLen)
                            {
                                bestLen = l;
                                bestDist = pos - cand;
                                if (bestLen == 258) break;
                            }
                        }
                        cand = prev[cand];
                    }
                }

                if (bestLen >= 3)
                {
                    WriteLengthSymbol(bw, bestLen);
                    WriteDistanceSymbol(bw, bestDist);
                    for (int k = 1; k < bestLen; k++)
                    {
                        int p = pos + k;
                        if (p + 2 < input.Length)
                        {
                            int h = (((input[p] << 10) ^ (input[p + 1] << 5) ^ input[p + 2]) & (hashSize - 1));
                            prev[p] = head[h];
                            head[h] = p;
                        }
                    }
                    pos += bestLen;
                }
                else
                {
                    WriteFixedLitLen(bw, input[pos]);
                    pos++;
                }
            }

            WriteFixedLitLen(bw, 256); // End of block
            return bw.ToArray();
        }

        private static void CompressStored(BitWriter bw, byte[] input)
        {
            int pos = 0;
            do
            {
                int chunk = input.Length - pos;
                if (chunk > 65535) chunk = 65535;
                bool final = (pos + chunk) >= input.Length;
                bw.WriteBits(final ? 1u : 0u, 1);
                bw.WriteBits(0u, 2); // BTYPE = 00
                bw.AlignByte();
                ushort len = (ushort)chunk;
                ushort nlen = (ushort)~len;
                bw.WriteByteRaw((byte)(len & 0xFF));
                bw.WriteByteRaw((byte)(len >> 8));
                bw.WriteByteRaw((byte)(nlen & 0xFF));
                bw.WriteByteRaw((byte)(nlen >> 8));
                if (chunk > 0) bw.WriteBytesRaw(input, pos, chunk);
                pos += chunk;
            } while (pos < input.Length);
        }

        private static void WriteFixedLitLen(BitWriter bw, int sym)
        {
            if (sym <= 143) bw.WriteBitsRev((uint)(0x30 + sym), 8);
            else if (sym <= 255) bw.WriteBitsRev((uint)(0x190 + (sym - 144)), 9);
            else if (sym <= 279) bw.WriteBitsRev((uint)(sym - 256), 7);
            else bw.WriteBitsRev((uint)(0xC0 + (sym - 280)), 8);
        }

        private static void WriteLengthSymbol(BitWriter bw, int length)
        {
            int idx = 0;
            for (int i = LenBase.Length - 1; i >= 0; i--)
            {
                if (length >= LenBase[i]) { idx = i; break; }
            }
            WriteFixedLitLen(bw, 257 + idx);
            int extra = LenExtra[idx];
            if (extra > 0) bw.WriteBits((uint)(length - LenBase[idx]), extra);
        }

        private static void WriteDistanceSymbol(BitWriter bw, int dist)
        {
            int idx = 0;
            for (int i = DistBase.Length - 1; i >= 0; i--)
            {
                if (dist >= DistBase[i]) { idx = i; break; }
            }
            bw.WriteBitsRev((uint)idx, 5);
            int extra = DistExtra[idx];
            if (extra > 0) bw.WriteBits((uint)(dist - DistBase[idx]), extra);
        }

        // ==================== DEFLATE DECOMPRESSOR (RFC 1951) ====================
        private sealed class BitReader
        {
            private readonly byte[] _data;
            private int _pos;
            private readonly int _end;
            private uint _buf;
            private int _bits;

            public BitReader(byte[] data, int offset, int count)
            {
                _data = data;
                _pos = offset;
                _end = offset + count;
            }

            public uint ReadBits(int count)
            {
                while (_bits < count)
                {
                    if (_pos >= _end) throw new InvalidDataException("Unexpected end of DEFLATE stream.");
                    _buf |= ((uint)_data[_pos++] << _bits);
                    _bits += 8;
                }
                uint val = _buf & ((1u << count) - 1u);
                _buf >>= count;
                _bits -= count;
                return val;
            }

            public void AlignByte()
            {
                int discard = _bits & 7;
                if (discard > 0)
                {
                    _buf >>= discard;
                    _bits -= discard;
                }
            }

            public byte ReadByteAligned()
            {
                if (_bits >= 8)
                {
                    byte b = (byte)(_buf & 0xFF);
                    _buf >>= 8;
                    _bits -= 8;
                    return b;
                }
                if (_pos >= _end) throw new InvalidDataException("Unexpected end of DEFLATE stream.");
                return _data[_pos++];
            }

            public bool IsAtEof => _pos >= _end && _bits == 0;
            public int GetBytesConsumed(int startOffset) => (_pos - (_bits / 8)) - startOffset;
        }

        private sealed class HuffmanTree
        {
            private readonly int[] _counts = new int[16];
            private readonly int[] _symbols;
            private readonly int _maxBits;

            public HuffmanTree(int[] lengths, int numSymbols)
            {
                int maxB = 0;
                for (int i = 0; i < numSymbols; i++)
                {
                    int len = lengths[i];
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

            public int Decode(BitReader br)
            {
                int code = 0;
                int first = 0;
                int index = 0;
                for (int len = 1; len <= _maxBits; len++)
                {
                    code = (code << 1) | (int)br.ReadBits(1);
                    int count = _counts[len];
                    if (code - count < first) return _symbols[index + (code - first)];
                    index += count;
                    first = (first + count) << 1;
                }
                throw new InvalidDataException("Invalid Huffman code in DEFLATE stream.");
            }
        }

        private static HuffmanTree BuildFixedLitTree()
        {
            int[] lens = new int[288];
            for (int i = 0; i <= 143; i++) lens[i] = 8;
            for (int i = 144; i <= 255; i++) lens[i] = 9;
            for (int i = 256; i <= 279; i++) lens[i] = 7;
            for (int i = 280; i <= 287; i++) lens[i] = 8;
            return new HuffmanTree(lens, 288);
        }

        private static HuffmanTree BuildFixedDistTree()
        {
            int[] lens = new int[32];
            for (int i = 0; i < 32; i++) lens[i] = 5;
            return new HuffmanTree(lens, 32);
        }

        public static byte[] Decompress(byte[] input, int offset, int count)
            => Decompress(input, offset, count, out _, allowIncomplete: false);

        public static byte[] Decompress(byte[] input, int offset, int count, out int bytesConsumed, bool allowIncomplete = false)
        {
            var br = new BitReader(input, offset, count);
            var output = new List<byte>();
            int blocksDecoded = 0;

            while (true)
            {
                if (allowIncomplete && blocksDecoded > 0 && br.IsAtEof)
                    break;
                uint bfinal = br.ReadBits(1);
                uint btype = br.ReadBits(2);

                if (btype == 0)
                {
                    br.AlignByte();
                    int len = br.ReadByteAligned() | (br.ReadByteAligned() << 8);
                    int nlen = br.ReadByteAligned() | (br.ReadByteAligned() << 8);
                    if ((len ^ 0xFFFF) != nlen) throw new InvalidDataException("Corrupt stored DEFLATE block.");
                    for (int i = 0; i < len; i++) output.Add(br.ReadByteAligned());
                }
                else if (btype == 1 || btype == 2)
                {
                    HuffmanTree litTree;
                    HuffmanTree distTree;
                    if (btype == 1)
                    {
                        litTree = BuildFixedLitTree();
                        distTree = BuildFixedDistTree();
                    }
                    else
                    {
                        int hlit = (int)br.ReadBits(5) + 257;
                        int hdist = (int)br.ReadBits(5) + 1;
                        int hclen = (int)br.ReadBits(4) + 4;
                        int[] clLens = new int[19];
                        for (int i = 0; i < hclen; i++) clLens[ClOrder[i]] = (int)br.ReadBits(3);
                        var clTree = new HuffmanTree(clLens, 19);

                        int[] allLens = new int[hlit + hdist];
                        int idx = 0;
                        while (idx < allLens.Length)
                        {
                            int sym = clTree.Decode(br);
                            if (sym < 16) allLens[idx++] = sym;
                            else if (sym == 16)
                            {
                                if (idx == 0) throw new InvalidDataException("Invalid repeat code.");
                                int rep = (int)br.ReadBits(2) + 3;
                                int val = allLens[idx - 1];
                                for (int r = 0; r < rep && idx < allLens.Length; r++) allLens[idx++] = val;
                            }
                            else if (sym == 17)
                            {
                                int rep = (int)br.ReadBits(3) + 3;
                                for (int r = 0; r < rep && idx < allLens.Length; r++) allLens[idx++] = 0;
                            }
                            else
                            {
                                int rep = (int)br.ReadBits(7) + 11;
                                for (int r = 0; r < rep && idx < allLens.Length; r++) allLens[idx++] = 0;
                            }
                        }

                        int[] distLens = new int[hdist];
                        for (int i = 0; i < hdist; i++) distLens[i] = allLens[hlit + i];
                        litTree = new HuffmanTree(allLens, hlit);
                        distTree = new HuffmanTree(distLens, hdist);
                    }

                    while (true)
                    {
                        int sym = litTree.Decode(br);
                        if (sym < 256)
                        {
                            output.Add((byte)sym);
                        }
                        else if (sym == 256)
                        {
                            break;
                        }
                        else
                        {
                            int lenIdx = sym - 257;
                            if (lenIdx < 0 || lenIdx >= LenBase.Length) throw new InvalidDataException("Invalid length symbol.");
                            int length = LenBase[lenIdx] + (LenExtra[lenIdx] > 0 ? (int)br.ReadBits(LenExtra[lenIdx]) : 0);

                            int distSym = distTree.Decode(br);
                            if (distSym < 0 || distSym >= DistBase.Length) throw new InvalidDataException("Invalid distance symbol.");
                            int dist = DistBase[distSym] + (DistExtra[distSym] > 0 ? (int)br.ReadBits(DistExtra[distSym]) : 0);

                            if (dist > output.Count) throw new InvalidDataException("Invalid back-reference distance.");
                            for (int i = 0; i < length; i++)
                                output.Add(output[output.Count - dist]);
                        }
                    }
                }
                else
                {
                    throw new InvalidDataException("Invalid DEFLATE block type 3.");
                }

                blocksDecoded++;
                if (bfinal != 0) break;
            }

            br.AlignByte();
            bytesConsumed = br.GetBytesConsumed(offset);
            return output.ToArray();
        }
    }

    public class InvalidDataException : SystemException
    {
        public InvalidDataException() : base("Found invalid data while decoding.") { }
        public InvalidDataException(string message) : base(message) { }
    }
}
