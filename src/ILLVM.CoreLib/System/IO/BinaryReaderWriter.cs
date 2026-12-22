using System.Text;

namespace System.IO
{
    /// <summary>用特定编码将基元数据类型读作二进制值（与原版 .NET System.IO.BinaryReader 对齐）。</summary>
    public class BinaryReader : IDisposable
    {
        private Stream _stream;
        private readonly Encoding _encoding;
        private readonly bool _leaveOpen;

        public BinaryReader(Stream input) : this(input, Encoding.UTF8, false) { }
        public BinaryReader(Stream input, Encoding encoding) : this(input, encoding, false) { }
        public BinaryReader(Stream input, Encoding encoding, bool leaveOpen)
        {
            _stream = input ?? throw new ArgumentNullException("input");
            _encoding = encoding ?? Encoding.UTF8;
            _leaveOpen = leaveOpen;
        }

        public virtual Stream BaseStream => _stream;

        private byte[] ReadExactBytes(int count)
        {
            byte[] buf = new byte[count];
            _stream.ReadExactly(buf, 0, count);
            return buf;
        }

        public virtual bool ReadBoolean() => ReadByte() != 0;
        public virtual byte ReadByte()
        {
            int b = _stream.ReadByte();
            if (b < 0) throw new IOException("End of stream reached.");
            return (byte)b;
        }
        public virtual sbyte ReadSByte() => unchecked((sbyte)ReadByte());
        public virtual short ReadInt16() => BitConverter.ToInt16(ReadExactBytes(2), 0);
        public virtual ushort ReadUInt16() => BitConverter.ToUInt16(ReadExactBytes(2), 0);
        public virtual int ReadInt32() => BitConverter.ToInt32(ReadExactBytes(4), 0);
        public virtual uint ReadUInt32() => BitConverter.ToUInt32(ReadExactBytes(4), 0);
        public virtual long ReadInt64() => BitConverter.ToInt64(ReadExactBytes(8), 0);
        public virtual ulong ReadUInt64() => BitConverter.ToUInt64(ReadExactBytes(8), 0);
        public virtual float ReadSingle() => BitConverter.ToSingle(ReadExactBytes(4), 0);
        public virtual double ReadDouble() => BitConverter.ToDouble(ReadExactBytes(8), 0);
        public virtual Half ReadHalf() => BitConverter.Int16BitsToHalf(ReadInt16());
        public virtual decimal ReadDecimal()
        {
            int lo = ReadInt32();
            int mid = ReadInt32();
            int hi = ReadInt32();
            int flags = ReadInt32();
            return new decimal(new int[] { lo, mid, hi, flags });
        }
        public virtual char ReadChar() => (char)ReadByte();

        public virtual int PeekChar()
        {
            if (_stream == null || !_stream.CanSeek) return -1;
            long pos = _stream.Position;
            int ch = _stream.ReadByte();
            _stream.Position = pos;
            return ch;
        }

        public virtual int Read() => _stream.ReadByte();
        public virtual int Read(byte[] buffer, int index, int count) => _stream.Read(buffer, index, count);
        public virtual int Read(Span<byte> buffer) => _stream.Read(buffer);
        public virtual void ReadExactly(Span<byte> buffer) => _stream.ReadExactly(buffer);

        public virtual int Read(char[] buffer, int index, int count)
        {
            int i = 0;
            for (; i < count; i++)
            {
                int b = _stream.ReadByte();
                if (b < 0) break;
                buffer[index + i] = (char)b;
            }
            return i;
        }

        public virtual int Read(Span<char> buffer)
        {
            int i = 0;
            for (; i < buffer.Length; i++)
            {
                int b = _stream.ReadByte();
                if (b < 0) break;
                buffer[i] = (char)b;
            }
            return i;
        }

        public virtual char[] ReadChars(int count)
        {
            char[] buf = new char[count];
            int n = Read(buf, 0, count);
            if (n == count) return buf;
            char[] trimmed = new char[n];
            for (int i = 0; i < n; i++) trimmed[i] = buf[i];
            return trimmed;
        }

        public virtual byte[] ReadBytes(int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            if (count == 0) return new byte[0];
            byte[] buf = new byte[count];
            int total = 0;
            while (total < count)
            {
                int n = _stream.Read(buf, total, count - total);
                if (n == 0) break;
                total += n;
            }
            if (total == count) return buf;
            byte[] trimmed = new byte[total];
            for (int i = 0; i < total; i++) trimmed[i] = buf[i];
            return trimmed;
        }

        public int Read7BitEncodedInt()
        {
            uint result = 0;
            int shift = 0;
            while (shift < 35)
            {
                byte b = ReadByte();
                result |= (uint)(b & 0x7F) << shift;
                if ((b & 0x80) == 0) return unchecked((int)result);
                shift += 7;
            }
            throw new IOException("Invalid 7-bit encoded integer.");
        }

        public long Read7BitEncodedInt64()
        {
            ulong result = 0;
            int shift = 0;
            while (shift < 70)
            {
                byte b = ReadByte();
                result |= (ulong)(uint)(b & 0x7F) << shift;
                if ((b & 0x80) == 0) return unchecked((long)result);
                shift += 7;
            }
            throw new IOException("Invalid 7-bit encoded 64-bit integer.");
        }

        public virtual string ReadString()
        {
            int len = Read7BitEncodedInt();
            if (len == 0) return "";
            byte[] bytes = ReadExactBytes(len);
            return _encoding.GetString(bytes, 0, len);
        }

        public virtual void Close() => Dispose();

        public virtual Threading.Tasks.ValueTask DisposeAsync()
        {
            Dispose();
            return Threading.Tasks.ValueTask.CompletedTask;
        }

        public virtual void Dispose()
        {
            if (_stream != null)
            {
                if (!_leaveOpen) _stream.Dispose();
                _stream = null;
            }
        }
    }

    /// <summary>以二进制形式将基元类型写入流，并支持用特定编码写入字符串（与原版 .NET System.IO.BinaryWriter 对齐）。</summary>
    public class BinaryWriter : IDisposable
    {
        public static readonly BinaryWriter Null = new BinaryWriter(Stream.Null);

        private Stream _stream;
        private readonly Encoding _encoding;
        private readonly bool _leaveOpen;

        public BinaryWriter(Stream output) : this(output, Encoding.UTF8, false) { }
        public BinaryWriter(Stream output, Encoding encoding) : this(output, encoding, false) { }
        public BinaryWriter(Stream output, Encoding encoding, bool leaveOpen)
        {
            _stream = output ?? throw new ArgumentNullException("output");
            _encoding = encoding ?? Encoding.UTF8;
            _leaveOpen = leaveOpen;
        }

        public virtual Stream BaseStream => _stream;

        public virtual void Flush() => _stream?.Flush();
        public virtual long Seek(int offset, SeekOrigin origin) => _stream.Seek(offset, origin);

        public virtual void Write(bool value) => _stream.WriteByte(value ? (byte)1 : (byte)0);
        public virtual void Write(byte value) => _stream.WriteByte(value);
        public virtual void Write(sbyte value) => _stream.WriteByte(unchecked((byte)value));
        public virtual void Write(byte[] buffer) { if (buffer != null) _stream.Write(buffer, 0, buffer.Length); }
        public virtual void Write(byte[] buffer, int index, int count) => _stream.Write(buffer, index, count);
        public virtual void Write(ReadOnlySpan<byte> buffer) => _stream.Write(buffer);
        public virtual void Write(char ch) => _stream.WriteByte((byte)ch);
        public virtual void Write(char[] chars) { if (chars != null) Write(chars, 0, chars.Length); }
        public virtual void Write(char[] chars, int index, int count)
        {
            byte[] bytes = _encoding.GetBytes(chars, index, count);
            _stream.Write(bytes, 0, bytes.Length);
        }
        public virtual void Write(ReadOnlySpan<char> chars)
        {
            byte[] bytes = _encoding.GetBytes(new string(chars));
            _stream.Write(bytes, 0, bytes.Length);
        }
        public virtual void Write(short value) { byte[] b = BitConverter.GetBytes(value); _stream.Write(b, 0, 2); }
        public virtual void Write(ushort value) { byte[] b = BitConverter.GetBytes(value); _stream.Write(b, 0, 2); }
        public virtual void Write(int value) { byte[] b = BitConverter.GetBytes(value); _stream.Write(b, 0, 4); }
        public virtual void Write(uint value) { byte[] b = BitConverter.GetBytes(value); _stream.Write(b, 0, 4); }
        public virtual void Write(long value) { byte[] b = BitConverter.GetBytes(value); _stream.Write(b, 0, 8); }
        public virtual void Write(ulong value) { byte[] b = BitConverter.GetBytes(value); _stream.Write(b, 0, 8); }
        public virtual void Write(Half value) => Write(BitConverter.HalfToInt16Bits(value));
        public virtual void Write(float value) { byte[] b = BitConverter.GetBytes(value); _stream.Write(b, 0, 4); }
        public virtual void Write(double value) { byte[] b = BitConverter.GetBytes(value); _stream.Write(b, 0, 8); }
        public virtual void Write(decimal value)
        {
            int[] bits = decimal.GetBits(value);
            for (int i = 0; i < 4; i++) Write(bits[i]);
        }

        public void Write7BitEncodedInt64(long value)
        {
            ulong u = unchecked((ulong)value);
            while (u >= 0x80UL)
            {
                _stream.WriteByte((byte)(u | 0x80UL));
                u >>= 7;
            }
            _stream.WriteByte((byte)u);
        }

        public void Write7BitEncodedInt(int value)
        {
            uint u = unchecked((uint)value);
            while (u >= 0x80U)
            {
                _stream.WriteByte((byte)(u | 0x80U));
                u >>= 7;
            }
            _stream.WriteByte((byte)u);
        }

        public virtual void Write(string value)
        {
            if (value == null) throw new ArgumentNullException("value");
            byte[] bytes = _encoding.GetBytes(value);
            Write7BitEncodedInt(bytes.Length);
            if (bytes.Length > 0) _stream.Write(bytes, 0, bytes.Length);
        }

        public virtual void Close() => Dispose();

        public virtual Threading.Tasks.ValueTask DisposeAsync()
        {
            Dispose();
            return Threading.Tasks.ValueTask.CompletedTask;
        }

        public virtual void Dispose()
        {
            if (_stream != null)
            {
                _stream.Flush();
                if (!_leaveOpen) _stream.Dispose();
                _stream = null;
            }
        }
    }
}
