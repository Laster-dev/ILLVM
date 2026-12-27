#nullable enable

using System;
using System.Buffers.Binary;
using System.IO;

namespace System.IO.Compression
{
    internal sealed class ZstdNeedMoreException : Exception
    {
    }

    internal readonly struct ZstdSeqEntry
    {
        public readonly uint Baseline;
        public readonly byte BaseBits;
        public readonly byte Bits;
        public readonly ushort Base;

        public ZstdSeqEntry(uint baseline, byte baseBits, byte bits, ushort @base)
        {
            Baseline = baseline;
            BaseBits = baseBits;
            Bits = bits;
            Base = @base;
        }
    }

    internal sealed class ZstdFrameState
    {
        public ushort[]? HuffTable;
        public int HuffBits;
        public ZstdSeqEntry[]? LiteralTable;
        public int LiteralBits;
        public ZstdSeqEntry[]? OffsetTable;
        public int OffsetBits;
        public ZstdSeqEntry[]? MatchTable;
        public int MatchBits;
        public uint Rep1 = 1;
        public uint Rep2 = 4;
        public uint Rep3 = 8;
        public byte[] History = Array.Empty<byte>();
    }

    internal sealed class ZstdByteBuffer
    {
        public byte[] Data;
        public int Length;

        public ZstdByteBuffer(int capacity)
        {
            Data = capacity > 0 ? new byte[capacity] : new byte[256];
            Length = 0;
        }

        public void Ensure(int extra)
        {
            long need = (long)Length + extra;
            if (need > int.MaxValue - 16) throw new InvalidDataException("Zstandard output is too large.");
            if (need <= Data.Length) return;
            long cap = Data.Length;
            while (cap < need) cap *= 2;
            if (cap > int.MaxValue) cap = int.MaxValue;
            byte[] grown = new byte[(int)cap];
            Buffer.BlockCopy(Data, 0, grown, 0, Length);
            Data = grown;
        }

        public void Add(byte value)
        {
            Ensure(1);
            Data[Length++] = value;
        }

        public void AddRange(byte[] source, int offset, int count)
        {
            if (count <= 0) return;
            Ensure(count);
            Buffer.BlockCopy(source, offset, Data, Length, count);
            Length += count;
        }

        public void AddSpan(ReadOnlySpan<byte> source)
        {
            int count = source.Length;
            if (count <= 0) return;
            Ensure(count);
            source.CopyTo(Data.AsSpan(Length, count));
            Length += count;
        }
    }

    internal static class ZstdBlockCodec
    {
        private struct FseEntry
        {
            public byte Sym;
            public byte Bits;
            public ushort Base;
        }

        private sealed class ForwardBitReader
        {
            private readonly byte[] _data;
            private long _bitPos;
            private readonly long _maxBits;

            public ForwardBitReader(byte[] data, int offset)
            {
                _data = data;
                _bitPos = (long)offset * 8;
                _maxBits = (long)data.Length * 8;
            }

            public bool Has(int count)
            {
                return _bitPos + count <= _maxBits;
            }

            public uint Peek(int count)
            {
                if (count == 0) return 0;
                if (!Has(count)) throw new ZstdNeedMoreException();
                uint v = 0;
                for (int i = 0; i < count; i++)
                {
                    long bp = _bitPos + i;
                    if (((_data[bp >> 3] >> (int)(bp & 7)) & 1) != 0)
                    {
                        v |= 1u << i;
                    }
                }
                return v;
            }

            public uint Read(int count)
            {
                uint v = Peek(count);
                _bitPos += count;
                return v;
            }

            public void Skip(int count)
            {
                if (!Has(count)) throw new ZstdNeedMoreException();
                _bitPos += count;
            }

            public int BytesConsumed
            {
                get { return (int)((_bitPos + 7) / 8); }
            }
        }

        private sealed class ReverseBitReader
        {
            private readonly byte[] _data;
            private int _off;
            private readonly int _start;
            public uint Bits;
            public uint Count;

            public ReverseBitReader(byte[] data, int lastByte, int start)
            {
                if (lastByte < 0 || lastByte >= data.Length) throw new ZstdNeedMoreException();
                byte first = data[lastByte];
                if (first == 0) throw new InvalidDataException("Invalid reverse bitstream start.");
                _data = data;
                _off = lastByte;
                _start = start;
                Bits = first;
                int lz = 0;
                byte t = first;
                while ((t & 0x80) == 0) { t <<= 1; lz++; }
                Count = (uint)(7 - lz);
            }

            public bool Fetch(int count)
            {
                while (Count < (uint)count)
                {
                    if (_off <= _start) return false;
                    _off--;
                    if (_off < 0 || _off >= _data.Length) return false;
                    Bits = unchecked((Bits << 8) | _data[_off]);
                    Count += 8;
                }
                return true;
            }

            public uint Val(int count)
            {
                if (!Fetch(count)) throw new ZstdNeedMoreException();
                Count -= (uint)count;
                if (count == 0) return 0;
                return (Bits >> (int)Count) & ((1u << count) - 1);
            }
        }

        private static int FloorLog2(uint value)
        {
            int r = 0;
            while (value > 1) { value >>= 1; r++; }
            return r;
        }

        private static int BitLength(uint value)
        {
            if (value == 0) return 0;
            return FloorLog2(value) + 1;
        }

        private static uint ReadU16(byte[] data, int offset)
        {
            if (offset < 0 || offset + 2 > data.Length) throw new ZstdNeedMoreException();
            return (uint)(data[offset] | (data[offset + 1] << 8));
        }

        private static void ReadFseTable(byte[] data, ref int offset, int maxSym, int maxBits, out FseEntry[] table, out int tableBits)
        {
            var br = new ForwardBitReader(data, offset);
            int accuracyLog = (int)br.Read(4) + 5;
            if (accuracyLog > maxBits) throw new InvalidDataException("FSE accuracy log too large.");

            int remaining = (1 << accuracyLog) + 1;
            int threshold = 1 << accuracyLog;
            int bitsNeeded = accuracyLog + 1;
            int sym = 0;
            bool prev0 = false;
            int[] norm = new int[256];

            while (remaining > 1 && sym <= maxSym)
            {
                if (prev0)
                {
                    int zsym = sym;
                    while (br.Has(12) && br.Peek(12) == 0xfffu)
                    {
                        zsym += 18;
                        br.Skip(12);
                    }
                    while (br.Has(2) && br.Peek(2) == 3u)
                    {
                        zsym += 3;
                        br.Skip(2);
                    }
                    zsym += (int)br.Read(2);
                    if (zsym > maxSym) throw new InvalidDataException("FSE symbol index overflow.");
                    for (; sym < zsym; sym++) norm[sym] = 0;
                    prev0 = false;
                    continue;
                }

                int max = (2 * threshold - 1) - remaining;
                int count;
                uint small = br.Peek(bitsNeeded - 1);
                if ((int)small < max)
                {
                    count = (int)small;
                    br.Skip(bitsNeeded - 1);
                }
                else
                {
                    count = (int)br.Peek(bitsNeeded);
                    if (count >= threshold) count -= max;
                    br.Skip(bitsNeeded);
                }
                count--;
                if (count >= 0) remaining -= count;
                else remaining--;
                if (sym >= 256) throw new InvalidDataException("FSE symbol overflow.");
                norm[sym] = count;
                sym++;
                prev0 = count == 0;
                while (remaining < threshold)
                {
                    bitsNeeded--;
                    threshold >>= 1;
                }
            }

            if (remaining != 1) throw new InvalidDataException("Invalid FSE table description.");
            for (; sym <= maxSym; sym++) norm[sym] = 0;

            offset = br.BytesConsumed;
            tableBits = accuracyLog;
            table = BuildFseTable(norm, maxSym + 1, tableBits);
        }

        private static FseEntry[] BuildFseTable(int[] norm, int symbolCount, int tableBits)
        {
            int tableSize = 1 << tableBits;
            FseEntry[] table = new FseEntry[tableSize];
            int highThreshold = tableSize - 1;
            ushort[] next = new ushort[256];

            for (int i = 0; i < symbolCount; i++)
            {
                int n = norm[i];
                if (n >= 0)
                {
                    next[i] = (ushort)n;
                }
                else
                {
                    if (highThreshold < 0) throw new InvalidDataException("FSE table overflow.");
                    table[highThreshold].Sym = (byte)i;
                    highThreshold--;
                    next[i] = 1;
                }
            }

            int pos = 0;
            int step = (tableSize >> 1) + (tableSize >> 3) + 3;
            int mask = tableSize - 1;
            for (int i = 0; i < symbolCount; i++)
            {
                int n = norm[i];
                for (int j = 0; j < n; j++)
                {
                    table[pos].Sym = (byte)i;
                    pos = (pos + step) & mask;
                    while (pos > highThreshold) pos = (pos + step) & mask;
                }
            }
            if (pos != 0) throw new InvalidDataException("Invalid FSE distribution.");

            for (int i = 0; i < tableSize; i++)
            {
                byte sym = table[i].Sym;
                ushort nextState = next[sym];
                next[sym]++;
                if (nextState == 0) throw new InvalidDataException("Invalid FSE state.");
                int highBit = FloorLog2(nextState);
                int bits = tableBits - highBit;
                table[i].Bits = (byte)bits;
                table[i].Base = (ushort)((nextState << bits) - tableSize);
            }
            return table;
        }

        private static uint[] LiteralLengthBase = new uint[]
        {
            16u | (1u << 24), 18u | (1u << 24), 20u | (1u << 24), 22u | (1u << 24),
            24u | (2u << 24), 28u | (2u << 24), 32u | (3u << 24), 40u | (3u << 24),
            48u | (4u << 24), 64u | (6u << 24), 128u | (7u << 24), 256u | (8u << 24),
            512u | (9u << 24), 1024u | (10u << 24), 2048u | (11u << 24), 4096u | (12u << 24),
            8192u | (13u << 24), 16384u | (14u << 24), 32768u | (15u << 24), 65536u | (16u << 24),
        };

        private static uint[] MatchLengthBase = new uint[]
        {
            35u | (1u << 24), 37u | (1u << 24), 39u | (1u << 24), 41u | (1u << 24),
            43u | (2u << 24), 47u | (2u << 24), 51u | (3u << 24), 59u | (3u << 24),
            67u | (4u << 24), 83u | (4u << 24), 99u | (5u << 24), 131u | (7u << 24),
            259u | (8u << 24), 515u | (9u << 24), 1027u | (10u << 24), 2051u | (11u << 24),
            4099u | (12u << 24), 8195u | (13u << 24), 16387u | (14u << 24), 32771u | (15u << 24),
            65539u | (16u << 24),
        };

        private static ZstdSeqEntry[] MakeLiteralBaseline(FseEntry[] table)
        {
            ZstdSeqEntry[] result = new ZstdSeqEntry[table.Length];
            for (int i = 0; i < table.Length; i++)
            {
                FseEntry e = table[i];
                if (e.Sym < 16)
                {
                    result[i] = new ZstdSeqEntry(e.Sym, 0, e.Bits, e.Base);
                }
                else
                {
                    if (e.Sym > 35) throw new InvalidDataException("Invalid literal length symbol.");
                    uint b = LiteralLengthBase[e.Sym - 16];
                    result[i] = new ZstdSeqEntry(b & 0xffffffu, (byte)(b >> 24), e.Bits, e.Base);
                }
            }
            return result;
        }

        private static ZstdSeqEntry[] MakeOffsetBaseline(FseEntry[] table)
        {
            ZstdSeqEntry[] result = new ZstdSeqEntry[table.Length];
            for (int i = 0; i < table.Length; i++)
            {
                FseEntry e = table[i];
                if (e.Sym > 31) throw new InvalidDataException("Invalid offset symbol.");
                uint baseline = 1u << e.Sym;
                if (e.Sym >= 2) baseline -= 3u;
                result[i] = new ZstdSeqEntry(baseline, e.Sym, e.Bits, e.Base);
            }
            return result;
        }

        private static ZstdSeqEntry[] MakeMatchBaseline(FseEntry[] table)
        {
            ZstdSeqEntry[] result = new ZstdSeqEntry[table.Length];
            for (int i = 0; i < table.Length; i++)
            {
                FseEntry e = table[i];
                if (e.Sym < 32)
                {
                    result[i] = new ZstdSeqEntry((uint)e.Sym + 3u, 0, e.Bits, e.Base);
                }
                else
                {
                    if (e.Sym > 52) throw new InvalidDataException("Invalid match length symbol.");
                    uint b = MatchLengthBase[e.Sym - 32];
                    result[i] = new ZstdSeqEntry(b & 0xffffffu, (byte)(b >> 24), e.Bits, e.Base);
                }
            }
            return result;
        }

        private static ZstdSeqEntry OneEntry(int kind, byte symbol)
        {
            FseEntry[] one = new FseEntry[] { new FseEntry { Sym = symbol, Bits = 0, Base = 0 } };
            if (kind == 0) return MakeLiteralBaseline(one)[0];
            if (kind == 1) return MakeOffsetBaseline(one)[0];
            return MakeMatchBaseline(one)[0];
        }

        private static ushort[] ReadHuffmanTable(byte[] data, ref int offset, out int tableBits, ushort[]? previous)
        {
            if (offset >= data.Length) throw new ZstdNeedMoreException();
            byte hdr = data[offset++];
            byte[] weights = new byte[256];
            int count = 0;

            if (hdr < 128)
            {
                int huffStart = offset;
                int fseOff = offset;
                ReadFseTable(data, ref fseOff, 255, 6, out FseEntry[] fse, out int fseBits);
                if (huffStart + hdr > data.Length) throw new ZstdNeedMoreException();
                ReverseBitReader rbr = new ReverseBitReader(data, huffStart + hdr - 1, fseOff);
                uint state1 = rbr.Val(fseBits);
                uint state2 = rbr.Val(fseBits);
                while (true)
                {
                    FseEntry pt = fse[state1];
                    if (!rbr.Fetch(pt.Bits))
                    {
                        if (count >= 254) throw new InvalidDataException("Huffman weight overflow.");
                        weights[count] = pt.Sym;
                        weights[count + 1] = fse[state2].Sym;
                        count += 2;
                        break;
                    }
                    uint v = rbr.Val(pt.Bits);
                    state1 = (uint)(pt.Base + v);
                    if (count >= 255) throw new InvalidDataException("Huffman weight overflow.");
                    weights[count++] = pt.Sym;

                    pt = fse[state2];
                    if (!rbr.Fetch(pt.Bits))
                    {
                        if (count >= 254) throw new InvalidDataException("Huffman weight overflow.");
                        weights[count] = pt.Sym;
                        weights[count + 1] = fse[state1].Sym;
                        count += 2;
                        break;
                    }
                    v = rbr.Val(pt.Bits);
                    state2 = (uint)(pt.Base + v);
                    if (count >= 255) throw new InvalidDataException("Huffman weight overflow.");
                    weights[count++] = pt.Sym;
                }
                offset = huffStart + hdr;
            }
            else
            {
                count = hdr - 127;
                int bytes = (count + 1) / 2;
                if (offset + bytes > data.Length) throw new ZstdNeedMoreException();
                for (int i = 0; i < count; i += 2)
                {
                    byte b = data[offset++];
                    weights[i] = (byte)(b >> 4);
                    if (i + 1 < 256) weights[i + 1] = (byte)(b & 0x0f);
                }
            }

            uint[] weightMark = new uint[13];
            uint weightMask = 0;
            for (int i = 0; i < count; i++)
            {
                byte w = weights[i];
                if (w > 12) throw new InvalidDataException("Huffman weight overflow.");
                weightMark[w]++;
                if (w > 0) weightMask += 1u << (w - 1);
            }
            if (weightMask == 0) throw new InvalidDataException("Invalid Huffman weights.");
            int huffBits = BitLength(weightMask);
            if (huffBits > 11) throw new InvalidDataException("Invalid Huffman weights.");

            uint left = (1u << huffBits) - weightMask;
            if (left == 0) throw new InvalidDataException("Invalid Huffman weights.");
            int highBit = FloorLog2(left);
            if ((1u << highBit) != left) throw new InvalidDataException("Invalid Huffman weights.");
            if (count >= 256) throw new InvalidDataException("Huffman weight overflow.");
            weights[count] = (byte)(highBit + 1);
            count++;
            weightMark[highBit + 1]++;

            if (weightMark[1] < 2 || (weightMark[1] & 1) != 0)
                throw new InvalidDataException("Invalid Huffman weights.");

            uint next = 0;
            for (int i = 0; i < huffBits; i++)
            {
                uint cur = next;
                next += weightMark[i + 1] << i;
                weightMark[i + 1] = cur;
            }

            ushort[] table = new ushort[1 << huffBits];
            for (int i = 0; i < count; i++)
            {
                byte w = weights[i];
                if (w == 0) continue;
                uint length = 1u << (w - 1);
                ushort entry = (ushort)((i << 8) | (huffBits + 1 - w));
                uint start = weightMark[w];
                if (start + length > (uint)table.Length) throw new InvalidDataException("Huffman table overflow.");
                for (uint j = 0; j < length; j++)
                {
                    table[start + j] = entry;
                }
                weightMark[w] += length;
            }
            tableBits = huffBits;
            return table;
        }

        private static byte[] ReadLiterals(byte[] data, ref int offset, ZstdFrameState state)
        {
            if (offset >= data.Length) throw new ZstdNeedMoreException();
            byte hdr = data[offset++];
            int type = hdr & 3;
            int sizeFormat = (hdr >> 2) & 3;

            if (type == 0 || type == 1)
            {
                int regen;
                switch (sizeFormat)
                {
                    case 0:
                    case 2:
                        regen = hdr >> 3;
                        break;
                    case 1:
                        if (offset >= data.Length) throw new ZstdNeedMoreException();
                        regen = (hdr >> 4) + (data[offset++] << 4);
                        break;
                    default:
                        if (offset + 1 >= data.Length) throw new ZstdNeedMoreException();
                        regen = (hdr >> 4) + (data[offset] << 4) + (data[offset + 1] << 12);
                        offset += 2;
                        break;
                }
                if (regen > 128 * 1024) throw new InvalidDataException("Literal size too large.");
                byte[] result = new byte[regen];
                if (type == 0)
                {
                    if (offset + regen > data.Length) throw new ZstdNeedMoreException();
                    Buffer.BlockCopy(data, offset, result, 0, regen);
                    offset += regen;
                }
                else
                {
                    if (offset >= data.Length) throw new ZstdNeedMoreException();
                    byte value = data[offset++];
                    for (int i = 0; i < regen; i++) result[i] = value;
                }
                return result;
            }

            int regeneratedSize;
            int compressedSize;
            int streams;
            switch (sizeFormat)
            {
                case 0:
                case 1:
                    if (offset + 1 >= data.Length) throw new ZstdNeedMoreException();
                    regeneratedSize = (hdr >> 4) | ((data[offset] & 0x3f) << 4);
                    compressedSize = (data[offset] >> 6) | (data[offset + 1] << 2);
                    offset += 2;
                    streams = sizeFormat == 0 ? 1 : 4;
                    break;
                case 2:
                    if (offset + 2 >= data.Length) throw new ZstdNeedMoreException();
                    regeneratedSize = (hdr >> 4) | (data[offset] << 4) | ((data[offset + 1] & 3) << 12);
                    compressedSize = (data[offset + 1] >> 2) | (data[offset + 2] << 6);
                    offset += 3;
                    streams = 4;
                    break;
                default:
                    if (offset + 3 >= data.Length) throw new ZstdNeedMoreException();
                    regeneratedSize = (hdr >> 4) | (data[offset] << 4) | ((data[offset + 1] & 0x3f) << 12);
                    compressedSize = (data[offset + 1] >> 6) | (data[offset + 2] << 2) | (data[offset + 3] << 10);
                    offset += 4;
                    streams = 4;
                    break;
            }
            if (regeneratedSize > 128 * 1024) throw new InvalidDataException("Literal size too large.");
            int streamStart = offset;
            int roff = streamStart + compressedSize;
            if (roff > data.Length || roff < streamStart) throw new ZstdNeedMoreException();

            if (type == 2)
            {
                int hoff = streamStart;
                state.HuffTable = ReadHuffmanTable(data, ref hoff, out int hbits, state.HuffTable);
                state.HuffBits = hbits;
                if (compressedSize < hoff - streamStart) throw new InvalidDataException("Huffman table too big.");
                streamStart = hoff;
            }
            else
            {
                if (state.HuffTable == null || state.HuffBits == 0)
                    throw new InvalidDataException("Missing literals Huffman tree.");
            }
            int totalStreamsSize = roff - streamStart;
            if (totalStreamsSize < 0) throw new InvalidDataException("Invalid literals size.");

            ushort[] table = state.HuffTable!;
            int huffBits = state.HuffBits;
            uint huffMask = (1u << huffBits) - 1;

            if (streams == 1)
            {
                ReverseBitReader rbr = new ReverseBitReader(data, streamStart + totalStreamsSize - 1, streamStart - 2);
                byte[] output = new byte[regeneratedSize];
                for (int i = 0; i < regeneratedSize; i++)
                {
                    if (!rbr.Fetch(huffBits)) throw new InvalidDataException("Huffman stream out of bits.");
                    uint idx = (rbr.Bits >> (int)(rbr.Count - (uint)huffBits)) & huffMask;
                    ushort t = table[idx];
                    output[i] = (byte)(t >> 8);
                    rbr.Count -= (uint)(t & 0xff);
                }
                offset = roff;
                return output;
            }

            if (streamStart + 6 > data.Length) throw new ZstdNeedMoreException();
            if (totalStreamsSize < 6) throw new InvalidDataException("Invalid literals jump table.");
            int regenStream = (regeneratedSize + 3) / 4;
            if (regeneratedSize < regenStream * 3) throw new InvalidDataException("Invalid regenerated size.");

            int jump = streamStart;
            int size1 = (int)ReadU16(data, jump);
            int size2 = (int)ReadU16(data, jump + 2);
            int size3 = (int)ReadU16(data, jump + 4);
            jump += 6;
            long tot = (long)size1 + size2 + size3;
            if (tot > (long)(totalStreamsSize - 6)) throw new ZstdNeedMoreException();
            int size4 = totalStreamsSize - 6 - (int)tot;

            int o = jump - 1;
            int off1 = o + size1;
            int start1 = o + 1;
            int off2 = off1 + size2;
            int start2 = off1 + 1;
            int off3 = off2 + size3;
            int start3 = off2 + 1;
            int off4 = off3 + size4;
            int start4 = off3 + 1;
            if (start4 > data.Length) throw new ZstdNeedMoreException();

            ReverseBitReader rbr1 = new ReverseBitReader(data, off1, start1 - 2);
            ReverseBitReader rbr2 = new ReverseBitReader(data, off2, start2 - 2);
            ReverseBitReader rbr3 = new ReverseBitReader(data, off3, start3 - 2);
            ReverseBitReader rbr4 = new ReverseBitReader(data, off4, start4 - 2);

            byte[] outBuf = new byte[regeneratedSize];
            int out1 = 0;
            int out2 = regenStream;
            int out3 = regenStream * 2;
            int out4 = regenStream * 3;
            int regenSize4 = regeneratedSize - regenStream * 3;

            for (int i = 0; i < regenStream; i++)
            {
                bool use4 = i < regenSize4;
                if (use4)
                {
                    if (!rbr4.Fetch(huffBits)) throw new InvalidDataException("Huffman stream out of bits.");
                    ushort t4 = table[(rbr4.Bits >> (int)(rbr4.Count - (uint)huffBits)) & huffMask];
                    outBuf[out4++] = (byte)(t4 >> 8);
                    rbr4.Count -= (uint)(t4 & 0xff);
                }

                if (!rbr1.Fetch(huffBits)) throw new InvalidDataException("Huffman stream out of bits.");
                ushort t1 = table[(rbr1.Bits >> (int)(rbr1.Count - (uint)huffBits)) & huffMask];
                outBuf[out1++] = (byte)(t1 >> 8);
                rbr1.Count -= (uint)(t1 & 0xff);

                if (!rbr2.Fetch(huffBits)) throw new InvalidDataException("Huffman stream out of bits.");
                ushort t2 = table[(rbr2.Bits >> (int)(rbr2.Count - (uint)huffBits)) & huffMask];
                outBuf[out2++] = (byte)(t2 >> 8);
                rbr2.Count -= (uint)(t2 & 0xff);

                if (!rbr3.Fetch(huffBits)) throw new InvalidDataException("Huffman stream out of bits.");
                ushort t3 = table[(rbr3.Bits >> (int)(rbr3.Count - (uint)huffBits)) & huffMask];
                outBuf[out3++] = (byte)(t3 >> 8);
                rbr3.Count -= (uint)(t3 & 0xff);
            }
            offset = roff;
            return outBuf;
        }

        private static readonly ZstdSeqEntry[] PredefinedLiteral;
        private static readonly ZstdSeqEntry[] PredefinedOffset;
        private static readonly ZstdSeqEntry[] PredefinedMatch;

        static ZstdBlockCodec()
        {
            PredefinedLiteral = FullLiteral();
            PredefinedOffset = FullOffset();
            PredefinedMatch = FullMatch();
        }

        private static ZstdSeqEntry[] FullLiteral()
        {
            return new ZstdSeqEntry[]
            {
                new ZstdSeqEntry(0,0,4,0), new ZstdSeqEntry(0,0,4,16), new ZstdSeqEntry(1,0,5,32),
                new ZstdSeqEntry(3,0,5,0), new ZstdSeqEntry(4,0,5,0), new ZstdSeqEntry(6,0,5,0),
                new ZstdSeqEntry(7,0,5,0), new ZstdSeqEntry(9,0,5,0), new ZstdSeqEntry(10,0,5,0),
                new ZstdSeqEntry(12,0,5,0), new ZstdSeqEntry(14,0,6,0), new ZstdSeqEntry(16,1,5,0),
                new ZstdSeqEntry(20,1,5,0), new ZstdSeqEntry(22,1,5,0), new ZstdSeqEntry(28,2,5,0),
                new ZstdSeqEntry(32,3,5,0), new ZstdSeqEntry(48,4,5,0), new ZstdSeqEntry(64,6,5,32),
                new ZstdSeqEntry(128,7,5,0), new ZstdSeqEntry(256,8,6,0), new ZstdSeqEntry(1024,10,6,0),
                new ZstdSeqEntry(4096,12,6,0), new ZstdSeqEntry(0,0,4,32), new ZstdSeqEntry(1,0,4,0),
                new ZstdSeqEntry(2,0,5,0), new ZstdSeqEntry(4,0,5,32), new ZstdSeqEntry(5,0,5,0),
                new ZstdSeqEntry(7,0,5,32), new ZstdSeqEntry(8,0,5,0), new ZstdSeqEntry(10,0,5,32),
                new ZstdSeqEntry(11,0,5,0), new ZstdSeqEntry(13,0,6,0), new ZstdSeqEntry(16,1,5,32),
                new ZstdSeqEntry(18,1,5,0), new ZstdSeqEntry(22,1,5,32), new ZstdSeqEntry(24,2,5,0),
                new ZstdSeqEntry(32,3,5,32), new ZstdSeqEntry(40,3,5,0), new ZstdSeqEntry(64,6,4,0),
                new ZstdSeqEntry(64,6,4,16), new ZstdSeqEntry(128,7,5,32), new ZstdSeqEntry(512,9,6,0),
                new ZstdSeqEntry(2048,11,6,0), new ZstdSeqEntry(0,0,4,48), new ZstdSeqEntry(1,0,4,16),
                new ZstdSeqEntry(2,0,5,32), new ZstdSeqEntry(3,0,5,32), new ZstdSeqEntry(5,0,5,32),
                new ZstdSeqEntry(6,0,5,32), new ZstdSeqEntry(8,0,5,32), new ZstdSeqEntry(9,0,5,32),
                new ZstdSeqEntry(11,0,5,32), new ZstdSeqEntry(12,0,5,32), new ZstdSeqEntry(15,0,6,0),
                new ZstdSeqEntry(18,1,5,32), new ZstdSeqEntry(20,1,5,32), new ZstdSeqEntry(24,2,5,32),
                new ZstdSeqEntry(28,2,5,32), new ZstdSeqEntry(40,3,5,32), new ZstdSeqEntry(48,4,5,32),
                new ZstdSeqEntry(65536,16,6,0), new ZstdSeqEntry(32768,15,6,0), new ZstdSeqEntry(16384,14,6,0),
                new ZstdSeqEntry(8192,13,6,0),
            };
        }

        private static ZstdSeqEntry[] FullOffset()
        {
            return new ZstdSeqEntry[]
            {
                new ZstdSeqEntry(1,0,5,0), new ZstdSeqEntry(61,6,4,0), new ZstdSeqEntry(509,9,5,0),
                new ZstdSeqEntry(32765,15,5,0), new ZstdSeqEntry(2097149,21,5,0), new ZstdSeqEntry(5,3,5,0),
                new ZstdSeqEntry(125,7,4,0), new ZstdSeqEntry(4093,12,5,0), new ZstdSeqEntry(262141,18,5,0),
                new ZstdSeqEntry(8388605,23,5,0), new ZstdSeqEntry(29,5,5,0), new ZstdSeqEntry(253,8,4,0),
                new ZstdSeqEntry(16381,14,5,0), new ZstdSeqEntry(1048573,20,5,0), new ZstdSeqEntry(1,2,5,0),
                new ZstdSeqEntry(125,7,4,16), new ZstdSeqEntry(2045,11,5,0), new ZstdSeqEntry(131069,17,5,0),
                new ZstdSeqEntry(4194301,22,5,0), new ZstdSeqEntry(13,4,5,0), new ZstdSeqEntry(253,8,4,16),
                new ZstdSeqEntry(8189,13,5,0), new ZstdSeqEntry(524285,19,5,0), new ZstdSeqEntry(2,1,5,0),
                new ZstdSeqEntry(61,6,4,16), new ZstdSeqEntry(1021,10,5,0), new ZstdSeqEntry(65533,16,5,0),
                new ZstdSeqEntry(268435453,28,5,0), new ZstdSeqEntry(134217725,27,5,0), new ZstdSeqEntry(67108861,26,5,0),
                new ZstdSeqEntry(33554429,25,5,0), new ZstdSeqEntry(16777213,24,5,0),
            };
        }

        private static ZstdSeqEntry[] FullMatch()
        {
            return new ZstdSeqEntry[]
            {
                new ZstdSeqEntry(3,0,6,0), new ZstdSeqEntry(4,0,4,0), new ZstdSeqEntry(5,0,5,32),
                new ZstdSeqEntry(6,0,5,0), new ZstdSeqEntry(8,0,5,0), new ZstdSeqEntry(9,0,5,0),
                new ZstdSeqEntry(11,0,5,0), new ZstdSeqEntry(13,0,6,0), new ZstdSeqEntry(16,0,6,0),
                new ZstdSeqEntry(19,0,6,0), new ZstdSeqEntry(22,0,6,0), new ZstdSeqEntry(25,0,6,0),
                new ZstdSeqEntry(28,0,6,0), new ZstdSeqEntry(31,0,6,0), new ZstdSeqEntry(34,0,6,0),
                new ZstdSeqEntry(37,1,6,0), new ZstdSeqEntry(41,1,6,0), new ZstdSeqEntry(47,2,6,0),
                new ZstdSeqEntry(59,3,6,0), new ZstdSeqEntry(83,4,6,0), new ZstdSeqEntry(131,7,6,0),
                new ZstdSeqEntry(515,9,6,0), new ZstdSeqEntry(4,0,4,16), new ZstdSeqEntry(5,0,4,0),
                new ZstdSeqEntry(6,0,5,32), new ZstdSeqEntry(7,0,5,0), new ZstdSeqEntry(9,0,5,32),
                new ZstdSeqEntry(10,0,5,0), new ZstdSeqEntry(12,0,6,0), new ZstdSeqEntry(15,0,6,0),
                new ZstdSeqEntry(18,0,6,0), new ZstdSeqEntry(21,0,6,0), new ZstdSeqEntry(24,0,6,0),
                new ZstdSeqEntry(27,0,6,0), new ZstdSeqEntry(30,0,6,0), new ZstdSeqEntry(33,0,6,0),
                new ZstdSeqEntry(35,1,6,0), new ZstdSeqEntry(39,1,6,0), new ZstdSeqEntry(43,2,6,0),
                new ZstdSeqEntry(51,3,6,0), new ZstdSeqEntry(67,4,6,0), new ZstdSeqEntry(99,5,6,0),
                new ZstdSeqEntry(259,8,6,0), new ZstdSeqEntry(4,0,4,32), new ZstdSeqEntry(4,0,4,48),
                new ZstdSeqEntry(5,0,4,16), new ZstdSeqEntry(7,0,5,32), new ZstdSeqEntry(8,0,5,32),
                new ZstdSeqEntry(10,0,5,32), new ZstdSeqEntry(11,0,5,32), new ZstdSeqEntry(14,0,6,0),
                new ZstdSeqEntry(17,0,6,0), new ZstdSeqEntry(20,0,6,0), new ZstdSeqEntry(23,0,6,0),
                new ZstdSeqEntry(26,0,6,0), new ZstdSeqEntry(29,0,6,0), new ZstdSeqEntry(32,0,6,0),
                new ZstdSeqEntry(65539,16,6,0), new ZstdSeqEntry(32771,15,6,0), new ZstdSeqEntry(16387,14,6,0),
                new ZstdSeqEntry(8195,13,6,0), new ZstdSeqEntry(4099,12,6,0), new ZstdSeqEntry(2051,11,6,0),
                new ZstdSeqEntry(1027,10,6,0),
            };
        }

        private static int SetSeqTable(byte[] data, ref int offset, int kind, int mode, ZstdFrameState state)
        {
            switch (mode)
            {
                case 0:
                    if (kind == 0) { state.LiteralTable = PredefinedLiteral; state.LiteralBits = 6; }
                    else if (kind == 1) { state.OffsetTable = PredefinedOffset; state.OffsetBits = 5; }
                    else { state.MatchTable = PredefinedMatch; state.MatchBits = 6; }
                    return 0;
                case 1:
                    if (offset >= data.Length) throw new ZstdNeedMoreException();
                    byte sym = data[offset++];
                    ZstdSeqEntry[] one = new ZstdSeqEntry[] { OneEntry(kind, sym) };
                    if (kind == 0) { state.LiteralTable = one; state.LiteralBits = 0; }
                    else if (kind == 1) { state.OffsetTable = one; state.OffsetBits = 0; }
                    else { state.MatchTable = one; state.MatchBits = 0; }
                    return 0;
                case 2:
                    int maxSym = kind == 0 ? 35 : kind == 1 ? 31 : 52;
                    int maxBits = kind == 0 ? 9 : kind == 1 ? 8 : 9;
                    ReadFseTable(data, ref offset, maxSym, maxBits, out FseEntry[] fse, out int bits);
                    ZstdSeqEntry[] baseline = kind == 0 ? MakeLiteralBaseline(fse) : kind == 1 ? MakeOffsetBaseline(fse) : MakeMatchBaseline(fse);
                    if (kind == 0) { state.LiteralTable = baseline; state.LiteralBits = bits; }
                    else if (kind == 1) { state.OffsetTable = baseline; state.OffsetBits = bits; }
                    else { state.MatchTable = baseline; state.MatchBits = bits; }
                    return 0;
                default:
                    if (kind == 0 && state.LiteralTable == null) throw new InvalidDataException("Missing repeat literal FSE table.");
                    if (kind == 1 && state.OffsetTable == null) throw new InvalidDataException("Missing repeat offset FSE table.");
                    if (kind == 2 && state.MatchTable == null) throw new InvalidDataException("Missing repeat match FSE table.");
                    return 0;
            }
        }

        private static void CopyMatch(ZstdByteBuffer output, byte[] history, uint offset, uint matchLength)
        {
            if (offset == 0) throw new InvalidDataException("Invalid zero offset.");
            long window = (long)output.Length + history.Length;
            if (offset > window) throw new InvalidDataException("Offset past window.");
            for (uint i = 0; i < matchLength; i++)
            {
                int cur = output.Length;
                byte b;
                if (offset <= (uint)cur)
                {
                    b = output.Data[cur - (int)offset];
                }
                else
                {
                    int hi = history.Length - (int)(offset - (uint)cur);
                    if (hi < 0 || hi >= history.Length) throw new InvalidDataException("Offset past history.");
                    b = history[hi];
                }
                output.Add(b);
            }
        }

        private static void ExecuteSequences(byte[] data, int seqStart, int seqCount, byte[] literals, int literalStart, ZstdByteBuffer output, ZstdFrameState state)
        {
            ReverseBitReader rbr = new ReverseBitReader(data, data.Length - 1, seqStart);
            uint literalState = rbr.Val(state.LiteralBits);
            uint offsetState = rbr.Val(state.OffsetBits);
            uint matchState = rbr.Val(state.MatchBits);

            ZstdSeqEntry[] litTable = state.LiteralTable!;
            ZstdSeqEntry[] offTable = state.OffsetTable!;
            ZstdSeqEntry[] matchTable = state.MatchTable!;

            int litPos = literalStart;
            int litEnd = literals.Length;
            int seq = 0;
            while (seq < seqCount)
            {
                ZstdSeqEntry ptoff = offTable[offsetState];
                ZstdSeqEntry ptmatch = matchTable[matchState];
                ZstdSeqEntry ptlit = litTable[literalState];

                uint offset = ptoff.Baseline + rbr.Val(ptoff.BaseBits);
                uint match = ptmatch.Baseline + rbr.Val(ptmatch.BaseBits);
                uint literal = ptlit.Baseline + rbr.Val(ptlit.BaseBits);

                if (ptoff.BaseBits > 1)
                {
                    state.Rep3 = state.Rep2;
                    state.Rep2 = state.Rep1;
                    state.Rep1 = offset;
                }
                else
                {
                    if (literal == 0) offset++;
                    switch (offset)
                    {
                        case 1:
                            offset = state.Rep1;
                            break;
                        case 2:
                            offset = state.Rep2;
                            state.Rep2 = state.Rep1;
                            state.Rep1 = offset;
                            break;
                        case 3:
                            offset = state.Rep3;
                            state.Rep3 = state.Rep2;
                            state.Rep2 = state.Rep1;
                            state.Rep1 = offset;
                            break;
                        case 4:
                            offset = state.Rep1 - 1;
                            state.Rep3 = state.Rep2;
                            state.Rep2 = state.Rep1;
                            state.Rep1 = offset;
                            break;
                    }
                }

                seq++;
                if (seq < seqCount)
                {
                    literalState = (uint)ptlit.Base + rbr.Val(ptlit.Bits);
                    matchState = (uint)ptmatch.Base + rbr.Val(ptmatch.Bits);
                    offsetState = (uint)ptoff.Base + rbr.Val(ptoff.Bits);
                }

                if (literal > (uint)(litEnd - litPos)) throw new InvalidDataException("Literal overflow.");
                if (literal > 0)
                {
                    output.AddRange(literals, litPos, (int)literal);
                    litPos += (int)literal;
                }
                if (match > 0)
                {
                    CopyMatch(output, state.History, offset, match);
                }
            }
            if (litPos < litEnd)
            {
                output.AddRange(literals, litPos, litEnd - litPos);
            }
            if (rbr.Count != 0) throw new InvalidDataException("Extraneous sequence bits.");
        }

        public static void DecodeCompressedBlock(ReadOnlySpan<byte> blockSpan, ZstdByteBuffer output, ZstdFrameState state)
        {
            byte[] data = blockSpan.ToArray();
            int off = 0;
            byte[] literals = ReadLiterals(data, ref off, state);
            if (off >= data.Length) throw new ZstdNeedMoreException();

            int seqHdr = data[off++];
            if (seqHdr == 0)
            {
                if (off != data.Length) throw new InvalidDataException("Extraneous data after zero sequences.");
                output.AddRange(literals, 0, literals.Length);
                return;
            }

            int seqCount;
            if (seqHdr < 128)
            {
                seqCount = seqHdr;
            }
            else if (seqHdr < 255)
            {
                if (off >= data.Length) throw new ZstdNeedMoreException();
                seqCount = ((seqHdr - 128) << 8) + data[off++];
            }
            else
            {
                if (off + 1 >= data.Length) throw new ZstdNeedMoreException();
                seqCount = data[off] + (data[off + 1] << 8) + 0x7f00;
                off += 2;
            }

            if (off >= data.Length) throw new ZstdNeedMoreException();
            byte symMode = data[off++];
            if ((symMode & 3) != 0) throw new InvalidDataException("Invalid symbol compression modes.");
            SetSeqTable(data, ref off, 0, (symMode >> 6) & 3, state);
            SetSeqTable(data, ref off, 1, (symMode >> 4) & 3, state);
            SetSeqTable(data, ref off, 2, (symMode >> 2) & 3, state);
            if (off >= data.Length) throw new ZstdNeedMoreException();
            ExecuteSequences(data, off, seqCount, literals, 0, output, state);
        }

        private sealed class ReverseBitWriter
        {
            private readonly System.Collections.Generic.List<byte> _bits = new System.Collections.Generic.List<byte>();

            public void Write(uint value, int count)
            {
                for (int i = count - 1; i >= 0; i--)
                {
                    _bits.Add((byte)((value >> i) & 1u));
                }
            }

            public byte[] ToBytes()
            {
                int d = _bits.Count;
                int bytes = d / 8 + 1;
                byte[] result = new byte[bytes];
                int r = d % 8;
                byte last = (byte)(1 << r);
                for (int i = 0; i < r; i++)
                {
                    if (_bits[i] != 0) last |= (byte)(1 << (r - 1 - i));
                }
                result[bytes - 1] = last;
                int groups = d / 8;
                for (int g = 0; g < groups; g++)
                {
                    byte b = 0;
                    int baseIdx = r + g * 8;
                    for (int i = 0; i < 8; i++)
                    {
                        if (_bits[baseIdx + i] != 0) b |= (byte)(1 << (7 - i));
                    }
                    result[bytes - 2 - g] = b;
                }
                return result;
            }
        }

        private static int EncodeLiteralLength(uint value, out int extraBits, out uint extra)
        {
            extraBits = 0;
            extra = 0;
            if (value < 16) return (int)value;
            for (int i = 0; i < LiteralLengthBase.Length; i++)
            {
                uint entry = LiteralLengthBase[i];
                uint baseline = entry & 0xffffffu;
                int bits = (int)(entry >> 24);
                if (value >= baseline && value - baseline < (1u << bits))
                {
                    extraBits = bits;
                    extra = value - baseline;
                    return 16 + i;
                }
            }
            return -1;
        }

        private static int EncodeMatchLength(uint value, out int extraBits, out uint extra)
        {
            extraBits = 0;
            extra = 0;
            if (value < 35)
            {
                return (int)(value - 3);
            }
            for (int i = 0; i < MatchLengthBase.Length; i++)
            {
                uint entry = MatchLengthBase[i];
                uint baseline = entry & 0xffffffu;
                int bits = (int)(entry >> 24);
                if (value >= baseline && value - baseline < (1u << bits))
                {
                    extraBits = bits;
                    extra = value - baseline;
                    return 32 + i;
                }
            }
            return -1;
        }

        private static int EncodeOffset(uint value, out int extraBits, out uint extra)
        {
            extraBits = 0;
            extra = 0;
            for (int code = 2; code <= 31; code++)
            {
                uint baseline = (1u << code) - 3u;
                if (value >= baseline && value - baseline < (1u << code))
                {
                    extraBits = code;
                    extra = value - baseline;
                    return code;
                }
            }
            return -1;
        }

        internal static bool TryCompressBlock(ReadOnlySpan<byte> block, out byte[] payload, byte[]? history = null)
        {
            payload = Array.Empty<byte>();
            int n = block.Length;
            if (n < 16) return false;

            const int hashSize = 8192;
            int[] table = new int[hashSize];
            for (int i = 0; i < hashSize; i++) table[i] = -1;
            uint[] keys = new uint[hashSize];
            int bestLen = 0;
            int bestLiteral = 0;
            int bestOffset = 0;
            bool matchedHistory = false;

            if (history != null && history.Length >= 4)
            {
                int histLen = history.Length;
                int histStart = histLen > (1 << 18) ? histLen - (1 << 18) : 0;
                for (int hi = histStart; hi + 4 <= histLen; hi++)
                {
                    uint k = ((uint)history[hi] << 24) | ((uint)history[hi + 1] << 16) | ((uint)history[hi + 2] << 8) | history[hi + 3];
                    int h = (int)((k * 2654435761u) >> 19) & (hashSize - 1);
                    table[h] = hi;
                    keys[h] = k;
                }
                for (int i = 0; i + 4 <= n; i++)
                {
                    uint k = ((uint)block[i] << 24) | ((uint)block[i + 1] << 16) | ((uint)block[i + 2] << 8) | block[i + 3];
                    int h = (int)((k * 2654435761u) >> 19) & (hashSize - 1);
                    int prev = table[h];
                    if (prev >= 0 && keys[h] == k)
                    {
                        int offset = i + (histLen - prev);
                        if (offset > 0 && offset <= (1 << 20))
                        {
                            int len = 4;
                            while (i + len < n)
                            {
                                int srcIdx = prev + len;
                                byte srcByte = srcIdx < histLen ? history[srcIdx] : block[srcIdx - histLen];
                                if (srcByte != block[i + len]) break;
                                len++;
                                if (len > 65540) break;
                            }
                            if (len > bestLen)
                            {
                                bestLen = len;
                                bestLiteral = i;
                                bestOffset = offset;
                                matchedHistory = true;
                                if (len >= n - i) break;
                            }
                        }
                    }
                }
                for (int i = 0; i < hashSize; i++) table[i] = -1;
            }

            if (!matchedHistory || bestLen < 20)
            {
                for (int i = 0; i + 4 <= n; i++)
                {
                    uint k = ((uint)block[i] << 24) | ((uint)block[i + 1] << 16) | ((uint)block[i + 2] << 8) | block[i + 3];
                    int h = (int)((k * 2654435761u) >> 19) & (hashSize - 1);
                    int prev = table[h];
                    if (prev >= 0 && keys[h] == k)
                    {
                        int offset = i - prev;
                        if (offset > 0 && offset <= (1 << 20))
                        {
                            int len = 4;
                            while (i + len < n && block[prev + len] == block[i + len])
                            {
                                len++;
                                if (len > 65540) break;
                            }
                            if (len > bestLen)
                            {
                                bestLen = len;
                                bestLiteral = i;
                                bestOffset = offset;
                                matchedHistory = false;
                                if (len >= n - i) break;
                            }
                        }
                    }
                    table[h] = i;
                    keys[h] = k;
                }
            }

            if (bestLen < (matchedHistory ? 8 : 20)) return false;
            int literalCount = n - bestLen;
            int literalLenCode = EncodeLiteralLength((uint)bestLiteral, out int llExtraBits, out uint llExtra);
            int matchLenCode = EncodeMatchLength((uint)bestLen, out int mlExtraBits, out uint mlExtra);
            int offsetCode = EncodeOffset((uint)bestOffset, out int ofExtraBits, out uint ofExtra);
            if (literalLenCode < 0 || matchLenCode < 0 || offsetCode < 0) return false;

            ReverseBitWriter bw = new ReverseBitWriter();
            bw.Write(ofExtra, ofExtraBits);
            bw.Write(mlExtra, mlExtraBits);
            bw.Write(llExtra, llExtraBits);
            byte[] bitstream = bw.ToBytes();

            int litHeaderLen = literalCount <= 31 ? 1 : literalCount <= 4095 ? 2 : 3;
            int totalLen = litHeaderLen + literalCount + 1 + 1 + 3 + bitstream.Length;
            if (!matchedHistory && totalLen >= n) return false;
            if (totalLen > 131072) return false;

            byte[] result = new byte[totalLen];
            int pos = 0;
            if (literalCount <= 31)
            {
                result[pos++] = (byte)((literalCount << 3) | 0);
            }
            else if (literalCount <= 4095)
            {
                int v = (1 << 2) | (literalCount << 4);
                result[pos++] = (byte)(v & 0xFF);
                result[pos++] = (byte)((v >> 8) & 0xFF);
            }
            else
            {
                int v = (3 << 2) | (literalCount << 4);
                result[pos++] = (byte)(v & 0xFF);
                result[pos++] = (byte)((v >> 8) & 0xFF);
                result[pos++] = (byte)((v >> 16) & 0xFF);
            }
            for (int i = 0; i < bestLiteral; i++) result[pos++] = block[i];
            for (int i = bestLiteral + bestLen; i < n; i++) result[pos++] = block[i];
            result[pos++] = 1;
            result[pos++] = 0x54;
            result[pos++] = (byte)literalLenCode;
            result[pos++] = (byte)offsetCode;
            result[pos++] = (byte)matchLenCode;
            for (int i = 0; i < bitstream.Length; i++) result[pos++] = bitstream[i];
            payload = result;
            return true;
        }

        public static void InitializeDictionary(ZstdFrameState state, byte[] dict)
        {
            if (dict.Length >= 8 && BinaryPrimitives.ReadUInt32LittleEndian(dict.AsSpan(0, 4)) == 0xEC30A437u)
            {
                try
                {
                    int off = 8;
                    state.HuffTable = ReadHuffmanTable(dict, ref off, out int hbits, null);
                    state.HuffBits = hbits;

                    ReadFseTable(dict, ref off, 31, 8, out FseEntry[] offFse, out int offBits);
                    state.OffsetTable = MakeOffsetBaseline(offFse);
                    state.OffsetBits = offBits;

                    ReadFseTable(dict, ref off, 52, 9, out FseEntry[] matchFse, out int matchBits);
                    state.MatchTable = MakeMatchBaseline(matchFse);
                    state.MatchBits = matchBits;

                    ReadFseTable(dict, ref off, 35, 9, out FseEntry[] litFse, out int litBits);
                    state.LiteralTable = MakeLiteralBaseline(litFse);
                    state.LiteralBits = litBits;

                    if (off + 12 <= dict.Length)
                    {
                        state.Rep1 = BinaryPrimitives.ReadUInt32LittleEndian(dict.AsSpan(off, 4));
                        state.Rep2 = BinaryPrimitives.ReadUInt32LittleEndian(dict.AsSpan(off + 4, 4));
                        state.Rep3 = BinaryPrimitives.ReadUInt32LittleEndian(dict.AsSpan(off + 8, 4));
                        off += 12;
                    }
                    byte[] content = new byte[dict.Length - off];
                    Buffer.BlockCopy(dict, off, content, 0, content.Length);
                    state.History = content;
                    return;
                }
                catch
                {
                    state.HuffTable = null;
                    state.HuffBits = 0;
                    state.History = dict;
                    return;
                }
            }
            state.History = dict;
        }
    }
}
