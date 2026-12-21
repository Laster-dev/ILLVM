namespace System.Buffers.Binary
{
    /// <summary>
    /// 提供与 .NET 11 对齐的高性能大端/小端字节序读写与字节反转原语（零分配）。
    /// </summary>
    public static class BinaryPrimitives
    {
        public static short ReverseEndianness(short value) => (short)ReverseEndianness((ushort)value);
        public static ushort ReverseEndianness(ushort value) => (ushort)((value >> 8) | (value << 8));

        public static int ReverseEndianness(int value) => (int)ReverseEndianness((uint)value);
        public static uint ReverseEndianness(uint value)
        {
            return ((value & 0x000000FFu) << 24)
                 | ((value & 0x0000FF00u) << 8)
                 | ((value & 0x00FF0000u) >> 8)
                 | ((value & 0xFF000000u) >> 24);
        }

        public static long ReverseEndianness(long value) => (long)ReverseEndianness((ulong)value);
        public static ulong ReverseEndianness(ulong value)
        {
            return ((ulong)ReverseEndianness((uint)value) << 32)
                 | (ulong)ReverseEndianness((uint)(value >> 32));
        }

        public static short ReadInt16LittleEndian(ReadOnlySpan<byte> source)
            => (short)ReadUInt16LittleEndian(source);

        public static ushort ReadUInt16LittleEndian(ReadOnlySpan<byte> source)
        {
            if (source.Length < 2) throw new ArgumentOutOfRangeException("source");
            return (ushort)(source[0] | (source[1] << 8));
        }

        public static short ReadInt16BigEndian(ReadOnlySpan<byte> source)
            => (short)ReadUInt16BigEndian(source);

        public static ushort ReadUInt16BigEndian(ReadOnlySpan<byte> source)
        {
            if (source.Length < 2) throw new ArgumentOutOfRangeException("source");
            return (ushort)((source[0] << 8) | source[1]);
        }

        public static int ReadInt32LittleEndian(ReadOnlySpan<byte> source)
            => (int)ReadUInt32LittleEndian(source);

        public static uint ReadUInt32LittleEndian(ReadOnlySpan<byte> source)
        {
            if (source.Length < 4) throw new ArgumentOutOfRangeException("source");
            return (uint)source[0]
                 | ((uint)source[1] << 8)
                 | ((uint)source[2] << 16)
                 | ((uint)source[3] << 24);
        }

        public static int ReadInt32BigEndian(ReadOnlySpan<byte> source)
            => (int)ReadUInt32BigEndian(source);

        public static uint ReadUInt32BigEndian(ReadOnlySpan<byte> source)
        {
            if (source.Length < 4) throw new ArgumentOutOfRangeException("source");
            return ((uint)source[0] << 24)
                 | ((uint)source[1] << 16)
                 | ((uint)source[2] << 8)
                 | (uint)source[3];
        }

        public static long ReadInt64LittleEndian(ReadOnlySpan<byte> source)
            => (long)ReadUInt64LittleEndian(source);

        public static ulong ReadUInt64LittleEndian(ReadOnlySpan<byte> source)
        {
            if (source.Length < 8) throw new ArgumentOutOfRangeException("source");
            return (ulong)source[0]
                 | ((ulong)source[1] << 8)
                 | ((ulong)source[2] << 16)
                 | ((ulong)source[3] << 24)
                 | ((ulong)source[4] << 32)
                 | ((ulong)source[5] << 40)
                 | ((ulong)source[6] << 48)
                 | ((ulong)source[7] << 56);
        }

        public static long ReadInt64BigEndian(ReadOnlySpan<byte> source)
            => (long)ReadUInt64BigEndian(source);

        public static ulong ReadUInt64BigEndian(ReadOnlySpan<byte> source)
        {
            if (source.Length < 8) throw new ArgumentOutOfRangeException("source");
            return ((ulong)source[0] << 56)
                 | ((ulong)source[1] << 48)
                 | ((ulong)source[2] << 40)
                 | ((ulong)source[3] << 32)
                 | ((ulong)source[4] << 24)
                 | ((ulong)source[5] << 16)
                 | ((ulong)source[6] << 8)
                 | (ulong)source[7];
        }

        public static bool TryReadInt16LittleEndian(ReadOnlySpan<byte> source, out short value)
        {
            if (source.Length < 2) { value = 0; return false; }
            value = ReadInt16LittleEndian(source);
            return true;
        }

        public static bool TryReadUInt16LittleEndian(ReadOnlySpan<byte> source, out ushort value)
        {
            if (source.Length < 2) { value = 0; return false; }
            value = ReadUInt16LittleEndian(source);
            return true;
        }

        public static bool TryReadInt16BigEndian(ReadOnlySpan<byte> source, out short value)
        {
            if (source.Length < 2) { value = 0; return false; }
            value = ReadInt16BigEndian(source);
            return true;
        }

        public static bool TryReadUInt16BigEndian(ReadOnlySpan<byte> source, out ushort value)
        {
            if (source.Length < 2) { value = 0; return false; }
            value = ReadUInt16BigEndian(source);
            return true;
        }

        public static bool TryReadInt32LittleEndian(ReadOnlySpan<byte> source, out int value)
        {
            if (source.Length < 4) { value = 0; return false; }
            value = ReadInt32LittleEndian(source);
            return true;
        }

        public static bool TryReadUInt32LittleEndian(ReadOnlySpan<byte> source, out uint value)
        {
            if (source.Length < 4) { value = 0; return false; }
            value = ReadUInt32LittleEndian(source);
            return true;
        }

        public static bool TryReadInt32BigEndian(ReadOnlySpan<byte> source, out int value)
        {
            if (source.Length < 4) { value = 0; return false; }
            value = ReadInt32BigEndian(source);
            return true;
        }

        public static bool TryReadUInt32BigEndian(ReadOnlySpan<byte> source, out uint value)
        {
            if (source.Length < 4) { value = 0; return false; }
            value = ReadUInt32BigEndian(source);
            return true;
        }

        public static bool TryReadInt64LittleEndian(ReadOnlySpan<byte> source, out long value)
        {
            if (source.Length < 8) { value = 0; return false; }
            value = ReadInt64LittleEndian(source);
            return true;
        }

        public static bool TryReadUInt64LittleEndian(ReadOnlySpan<byte> source, out ulong value)
        {
            if (source.Length < 8) { value = 0; return false; }
            value = ReadUInt64LittleEndian(source);
            return true;
        }

        public static bool TryReadInt64BigEndian(ReadOnlySpan<byte> source, out long value)
        {
            if (source.Length < 8) { value = 0; return false; }
            value = ReadInt64BigEndian(source);
            return true;
        }

        public static bool TryReadUInt64BigEndian(ReadOnlySpan<byte> source, out ulong value)
        {
            if (source.Length < 8) { value = 0; return false; }
            value = ReadUInt64BigEndian(source);
            return true;
        }

        public static void WriteInt16LittleEndian(Span<byte> destination, short value)
            => WriteUInt16LittleEndian(destination, (ushort)value);

        public static void WriteUInt16LittleEndian(Span<byte> destination, ushort value)
        {
            if (destination.Length < 2) throw new ArgumentOutOfRangeException("destination");
            destination[0] = (byte)value;
            destination[1] = (byte)(value >> 8);
        }

        public static void WriteInt16BigEndian(Span<byte> destination, short value)
            => WriteUInt16BigEndian(destination, (ushort)value);

        public static void WriteUInt16BigEndian(Span<byte> destination, ushort value)
        {
            if (destination.Length < 2) throw new ArgumentOutOfRangeException("destination");
            destination[0] = (byte)(value >> 8);
            destination[1] = (byte)value;
        }

        public static void WriteInt32LittleEndian(Span<byte> destination, int value)
            => WriteUInt32LittleEndian(destination, (uint)value);

        public static void WriteUInt32LittleEndian(Span<byte> destination, uint value)
        {
            if (destination.Length < 4) throw new ArgumentOutOfRangeException("destination");
            destination[0] = (byte)value;
            destination[1] = (byte)(value >> 8);
            destination[2] = (byte)(value >> 16);
            destination[3] = (byte)(value >> 24);
        }

        public static void WriteInt32BigEndian(Span<byte> destination, int value)
            => WriteUInt32BigEndian(destination, (uint)value);

        public static void WriteUInt32BigEndian(Span<byte> destination, uint value)
        {
            if (destination.Length < 4) throw new ArgumentOutOfRangeException("destination");
            destination[0] = (byte)(value >> 24);
            destination[1] = (byte)(value >> 16);
            destination[2] = (byte)(value >> 8);
            destination[3] = (byte)value;
        }

        public static void WriteInt64LittleEndian(Span<byte> destination, long value)
            => WriteUInt64LittleEndian(destination, (ulong)value);

        public static void WriteUInt64LittleEndian(Span<byte> destination, ulong value)
        {
            if (destination.Length < 8) throw new ArgumentOutOfRangeException("destination");
            destination[0] = (byte)value;
            destination[1] = (byte)(value >> 8);
            destination[2] = (byte)(value >> 16);
            destination[3] = (byte)(value >> 24);
            destination[4] = (byte)(value >> 32);
            destination[5] = (byte)(value >> 40);
            destination[6] = (byte)(value >> 48);
            destination[7] = (byte)(value >> 56);
        }

        public static void WriteInt64BigEndian(Span<byte> destination, long value)
            => WriteUInt64BigEndian(destination, (ulong)value);

        public static void WriteUInt64BigEndian(Span<byte> destination, ulong value)
        {
            if (destination.Length < 8) throw new ArgumentOutOfRangeException("destination");
            destination[0] = (byte)(value >> 56);
            destination[1] = (byte)(value >> 48);
            destination[2] = (byte)(value >> 40);
            destination[3] = (byte)(value >> 32);
            destination[4] = (byte)(value >> 24);
            destination[5] = (byte)(value >> 16);
            destination[6] = (byte)(value >> 8);
            destination[7] = (byte)value;
        }

        public static bool TryWriteInt16LittleEndian(Span<byte> destination, short value)
        {
            if (destination.Length < 2) return false;
            WriteInt16LittleEndian(destination, value);
            return true;
        }

        public static bool TryWriteUInt16LittleEndian(Span<byte> destination, ushort value)
        {
            if (destination.Length < 2) return false;
            WriteUInt16LittleEndian(destination, value);
            return true;
        }

        public static bool TryWriteInt16BigEndian(Span<byte> destination, short value)
        {
            if (destination.Length < 2) return false;
            WriteInt16BigEndian(destination, value);
            return true;
        }

        public static bool TryWriteUInt16BigEndian(Span<byte> destination, ushort value)
        {
            if (destination.Length < 2) return false;
            WriteUInt16BigEndian(destination, value);
            return true;
        }

        public static bool TryWriteInt32LittleEndian(Span<byte> destination, int value)
        {
            if (destination.Length < 4) return false;
            WriteInt32LittleEndian(destination, value);
            return true;
        }

        public static bool TryWriteUInt32LittleEndian(Span<byte> destination, uint value)
        {
            if (destination.Length < 4) return false;
            WriteUInt32LittleEndian(destination, value);
            return true;
        }

        public static bool TryWriteInt32BigEndian(Span<byte> destination, int value)
        {
            if (destination.Length < 4) return false;
            WriteInt32BigEndian(destination, value);
            return true;
        }

        public static bool TryWriteUInt32BigEndian(Span<byte> destination, uint value)
        {
            if (destination.Length < 4) return false;
            WriteUInt32BigEndian(destination, value);
            return true;
        }

        public static bool TryWriteInt64LittleEndian(Span<byte> destination, long value)
        {
            if (destination.Length < 8) return false;
            WriteInt64LittleEndian(destination, value);
            return true;
        }

        public static bool TryWriteUInt64LittleEndian(Span<byte> destination, ulong value)
        {
            if (destination.Length < 8) return false;
            WriteUInt64LittleEndian(destination, value);
            return true;
        }

        public static bool TryWriteInt64BigEndian(Span<byte> destination, long value)
        {
            if (destination.Length < 8) return false;
            WriteInt64BigEndian(destination, value);
            return true;
        }

        public static bool TryWriteUInt64BigEndian(Span<byte> destination, ulong value)
        {
            if (destination.Length < 8) return false;
            WriteUInt64BigEndian(destination, value);
            return true;
        }
    }
}
