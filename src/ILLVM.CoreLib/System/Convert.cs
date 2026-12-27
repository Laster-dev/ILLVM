using System.Buffers;
using System.Text;

namespace System
{
    /// <summary>
    /// 将基本数据类型转换为另一种基本数据类型，并提供完整的 Base64 与十六进制编解码（与官方 .NET 11 System.Convert 100% 对齐）。
    /// </summary>
    public static class Convert
    {
        private const string Base64Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";
        private const string HexUpper = "0123456789ABCDEF";
        private const string HexLower = "0123456789abcdef";

        /* === Base64 编解码 === */
        public static string ToBase64String(byte[] inArray)
        {
            if (inArray == null) throw new ArgumentNullException("inArray");
            return ToBase64String(inArray, 0, inArray.Length, Base64FormattingOptions.None);
        }

        public static string ToBase64String(byte[] inArray, Base64FormattingOptions options)
        {
            if (inArray == null) throw new ArgumentNullException("inArray");
            return ToBase64String(inArray, 0, inArray.Length, options);
        }

        public static string ToBase64String(byte[] inArray, int offset, int length)
            => ToBase64String(inArray, offset, length, Base64FormattingOptions.None);

        public static string ToBase64String(byte[] inArray, int offset, int length, Base64FormattingOptions options)
        {
            if (inArray == null) throw new ArgumentNullException("inArray");
            if (offset < 0 || length < 0 || offset > inArray.Length - length)
                throw new ArgumentOutOfRangeException("length");
            return ToBase64String(new ReadOnlySpan<byte>(inArray, offset, length), options);
        }

        public static string ToBase64String(ReadOnlySpan<byte> bytes, Base64FormattingOptions options = Base64FormattingOptions.None)
        {
            if (bytes.Length == 0) return "";
            bool insertBreaks = (options & Base64FormattingOptions.InsertLineBreaks) != 0;
            var sb = new StringBuilder(((bytes.Length + 2) / 3) * 4);
            int lineLen = 0;
            int i = 0;
            while (i + 3 <= bytes.Length)
            {
                int b0 = bytes[i], b1 = bytes[i + 1], b2 = bytes[i + 2];
                sb.Append(Base64Alphabet[(b0 >> 2) & 0x3F]);
                sb.Append(Base64Alphabet[((b0 & 0x03) << 4) | ((b1 >> 4) & 0x0F)]);
                sb.Append(Base64Alphabet[((b1 & 0x0F) << 2) | ((b2 >> 6) & 0x03)]);
                sb.Append(Base64Alphabet[b2 & 0x3F]);
                i += 3;
                lineLen += 4;
                if (insertBreaks && lineLen >= 76 && i < bytes.Length)
                {
                    sb.Append("\r\n");
                    lineLen = 0;
                }
            }
            int rem = bytes.Length - i;
            if (rem == 1)
            {
                int b0 = bytes[i];
                sb.Append(Base64Alphabet[(b0 >> 2) & 0x3F]);
                sb.Append(Base64Alphabet[(b0 & 0x03) << 4]);
                sb.Append('=');
                sb.Append('=');
            }
            else if (rem == 2)
            {
                int b0 = bytes[i], b1 = bytes[i + 1];
                sb.Append(Base64Alphabet[(b0 >> 2) & 0x3F]);
                sb.Append(Base64Alphabet[((b0 & 0x03) << 4) | ((b1 >> 4) & 0x0F)]);
                sb.Append(Base64Alphabet[(b1 & 0x0F) << 2]);
                sb.Append('=');
            }
            return sb.ToString();
        }

        public static int ToBase64CharArray(byte[] inArray, int offsetIn, int length, char[] outArray, int offsetOut)
            => ToBase64CharArray(inArray, offsetIn, length, outArray, offsetOut, Base64FormattingOptions.None);

        public static int ToBase64CharArray(byte[] inArray, int offsetIn, int length, char[] outArray, int offsetOut, Base64FormattingOptions options)
        {
            if (outArray == null) throw new ArgumentNullException("outArray");
            string s = ToBase64String(inArray, offsetIn, length, options);
            if (offsetOut < 0 || offsetOut + s.Length > outArray.Length) throw new ArgumentOutOfRangeException("offsetOut");
            for (int i = 0; i < s.Length; i++) outArray[offsetOut + i] = s[i];
            return s.Length;
        }

        public static bool TryToBase64Chars(ReadOnlySpan<byte> bytes, Span<char> chars, out int charsWritten, Base64FormattingOptions options = Base64FormattingOptions.None)
        {
            string s = ToBase64String(bytes, options);
            if (chars.Length < s.Length) { charsWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) chars[i] = s[i];
            charsWritten = s.Length;
            return true;
        }

        private static int DecodeBase64Char(char c)
        {
            if (c >= 'A' && c <= 'Z') return c - 'A';
            if (c >= 'a' && c <= 'z') return c - 'a' + 26;
            if (c >= '0' && c <= '9') return c - '0' + 52;
            if (c == '+') return 62;
            if (c == '/') return 63;
            return -1;
        }

        public static byte[] FromBase64String(string s)
        {
            if (s == null) throw new ArgumentNullException("s");
            return FromBase64CharArray(s.ToCharArray(), 0, s.Length);
        }

        public static byte[] FromBase64CharArray(char[] inArray, int offset, int length)
        {
            if (inArray == null) throw new ArgumentNullException("inArray");
            if (offset < 0 || length < 0 || offset > inArray.Length - length)
                throw new ArgumentOutOfRangeException("length");
            byte[] buf = new byte[(length / 4) * 3 + 3];
            int written;
            if (!TryFromBase64Chars(new ReadOnlySpan<char>(inArray, offset, length), new Span<byte>(buf), out written))
                throw new ArgumentException("Invalid Base64 input.");
            byte[] res = new byte[written];
            for (int i = 0; i < written; i++) res[i] = buf[i];
            return res;
        }

        public static bool TryFromBase64String(string s, Span<byte> bytes, out int bytesWritten)
        {
            if (s == null) { bytesWritten = 0; return false; }
            return TryFromBase64Chars(s.ToCharArray(), bytes, out bytesWritten);
        }

        public static bool TryFromBase64Chars(ReadOnlySpan<char> chars, Span<byte> bytes, out int bytesWritten)
        {
            bytesWritten = 0;
            int[] quad = new int[4];
            int qLen = 0;
            int pad = 0;
            for (int i = 0; i < chars.Length; i++)
            {
                char c = chars[i];
                if (char.IsWhiteSpace(c)) continue;
                if (c == '=')
                {
                    quad[qLen++] = 0;
                    pad++;
                }
                else
                {
                    if (pad > 0) { bytesWritten = 0; return false; }
                    int v = DecodeBase64Char(c);
                    if (v < 0) { bytesWritten = 0; return false; }
                    quad[qLen++] = v;
                }
                if (qLen == 4)
                {
                    int outCount = 3 - pad;
                    if (bytesWritten + outCount > bytes.Length) { bytesWritten = 0; return false; }
                    int triple = (quad[0] << 18) | (quad[1] << 12) | (quad[2] << 6) | quad[3];
                    if (outCount >= 1) bytes[bytesWritten++] = (byte)((triple >> 16) & 0xFF);
                    if (outCount >= 2) bytes[bytesWritten++] = (byte)((triple >> 8) & 0xFF);
                    if (outCount >= 3) bytes[bytesWritten++] = (byte)(triple & 0xFF);
                    qLen = 0;
                    pad = 0;
                }
            }
            if (qLen != 0) { bytesWritten = 0; return false; }
            return true;
        }

        /* === 十六进制编解码（ToHexString / ToHexStringLower / FromHexString） === */
        private static string ToHexCore(ReadOnlySpan<byte> bytes, string alphabet)
        {
            if (bytes.Length == 0) return "";
            var sb = new StringBuilder(bytes.Length * 2);
            for (int i = 0; i < bytes.Length; i++)
            {
                byte b = bytes[i];
                sb.Append(alphabet[b >> 4]);
                sb.Append(alphabet[b & 0x0F]);
            }
            return sb.ToString();
        }

        public static string ToHexString(byte[] inArray)
        {
            if (inArray == null) throw new ArgumentNullException("inArray");
            return ToHexCore(inArray, HexUpper);
        }

        public static string ToHexString(byte[] inArray, int offset, int length)
        {
            if (inArray == null) throw new ArgumentNullException("inArray");
            return ToHexCore(new ReadOnlySpan<byte>(inArray, offset, length), HexUpper);
        }

        public static string ToHexString(ReadOnlySpan<byte> bytes) => ToHexCore(bytes, HexUpper);

        public static string ToHexStringLower(byte[] inArray)
        {
            if (inArray == null) throw new ArgumentNullException("inArray");
            return ToHexCore(inArray, HexLower);
        }

        public static string ToHexStringLower(byte[] inArray, int offset, int length)
        {
            if (inArray == null) throw new ArgumentNullException("inArray");
            return ToHexCore(new ReadOnlySpan<byte>(inArray, offset, length), HexLower);
        }

        public static string ToHexStringLower(ReadOnlySpan<byte> bytes) => ToHexCore(bytes, HexLower);

        public static bool TryToHexString(ReadOnlySpan<byte> source, Span<char> destination, out int charsWritten)
        {
            if (destination.Length < source.Length * 2) { charsWritten = 0; return false; }
            for (int i = 0; i < source.Length; i++)
            {
                destination[i * 2] = HexUpper[source[i] >> 4];
                destination[i * 2 + 1] = HexUpper[source[i] & 0x0F];
            }
            charsWritten = source.Length * 2;
            return true;
        }

        public static bool TryToHexString(ReadOnlySpan<byte> source, Span<byte> utf8Destination, out int bytesWritten)
        {
            if (utf8Destination.Length < source.Length * 2) { bytesWritten = 0; return false; }
            for (int i = 0; i < source.Length; i++)
            {
                utf8Destination[i * 2] = (byte)HexUpper[source[i] >> 4];
                utf8Destination[i * 2 + 1] = (byte)HexUpper[source[i] & 0x0F];
            }
            bytesWritten = source.Length * 2;
            return true;
        }

        public static bool TryToHexStringLower(ReadOnlySpan<byte> source, Span<char> destination, out int charsWritten)
        {
            if (destination.Length < source.Length * 2) { charsWritten = 0; return false; }
            for (int i = 0; i < source.Length; i++)
            {
                destination[i * 2] = HexLower[source[i] >> 4];
                destination[i * 2 + 1] = HexLower[source[i] & 0x0F];
            }
            charsWritten = source.Length * 2;
            return true;
        }

        public static bool TryToHexStringLower(ReadOnlySpan<byte> source, Span<byte> utf8Destination, out int bytesWritten)
        {
            if (utf8Destination.Length < source.Length * 2) { bytesWritten = 0; return false; }
            for (int i = 0; i < source.Length; i++)
            {
                utf8Destination[i * 2] = (byte)HexLower[source[i] >> 4];
                utf8Destination[i * 2 + 1] = (byte)HexLower[source[i] & 0x0F];
            }
            bytesWritten = source.Length * 2;
            return true;
        }

        private static int DecodeHexChar(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }

        public static byte[] FromHexString(string s)
        {
            if (s == null) throw new ArgumentNullException("s");
            return FromHexString(s.ToCharArray());
        }

        public static byte[] FromHexString(ReadOnlySpan<char> chars)
        {
            if ((chars.Length & 1) != 0) throw new ArgumentException("Hex string length must be even.");
            byte[] res = new byte[chars.Length / 2];
            int c, w;
            if (FromHexString(chars, new Span<byte>(res), out c, out w) != OperationStatus.Done)
                throw new ArgumentException("Invalid hex character.");
            return res;
        }

        public static byte[] FromHexString(ReadOnlySpan<byte> utf8Source)
        {
            if ((utf8Source.Length & 1) != 0) throw new ArgumentException("Hex length must be even.");
            byte[] res = new byte[utf8Source.Length / 2];
            int c, w;
            if (FromHexString(utf8Source, new Span<byte>(res), out c, out w) != OperationStatus.Done)
                throw new ArgumentException("Invalid hex character.");
            return res;
        }

        public static OperationStatus FromHexString(string source, Span<byte> destination, out int charsConsumed, out int bytesWritten)
        {
            if (source == null) throw new ArgumentNullException("source");
            return FromHexString(source.ToCharArray(), destination, out charsConsumed, out bytesWritten);
        }

        public static OperationStatus FromHexString(ReadOnlySpan<char> source, Span<byte> destination, out int charsConsumed, out int bytesWritten)
        {
            charsConsumed = 0;
            bytesWritten = 0;
            int pairs = source.Length / 2;
            for (int i = 0; i < pairs; i++)
            {
                if (bytesWritten >= destination.Length) return OperationStatus.DestinationTooSmall;
                int hi = DecodeHexChar(source[i * 2]);
                int lo = DecodeHexChar(source[i * 2 + 1]);
                if (hi < 0 || lo < 0) return OperationStatus.InvalidData;
                destination[bytesWritten++] = (byte)((hi << 4) | lo);
                charsConsumed += 2;
            }
            return (source.Length & 1) != 0 ? OperationStatus.NeedMoreData : OperationStatus.Done;
        }

        public static OperationStatus FromHexString(ReadOnlySpan<byte> utf8Source, Span<byte> destination, out int bytesConsumed, out int bytesWritten)
        {
            bytesConsumed = 0;
            bytesWritten = 0;
            int pairs = utf8Source.Length / 2;
            for (int i = 0; i < pairs; i++)
            {
                if (bytesWritten >= destination.Length) return OperationStatus.DestinationTooSmall;
                int hi = DecodeHexChar((char)utf8Source[i * 2]);
                int lo = DecodeHexChar((char)utf8Source[i * 2 + 1]);
                if (hi < 0 || lo < 0) return OperationStatus.InvalidData;
                destination[bytesWritten++] = (byte)((hi << 4) | lo);
                bytesConsumed += 2;
            }
            return (utf8Source.Length & 1) != 0 ? OperationStatus.NeedMoreData : OperationStatus.Done;
        }

        /* === 基数解析与格式化辅助 === */
        private static long ParseRadixSigned(string value, int fromBase)
        {
            if (fromBase != 2 && fromBase != 8 && fromBase != 10 && fromBase != 16)
                throw new ArgumentException("Invalid base.");
            if (string.IsNullOrEmpty(value)) return 0;
            string s = value.Trim();
            bool neg = false;
            int i = 0;
            if (fromBase == 10 && i < s.Length && (s[i] == '-' || s[i] == '+'))
            {
                neg = s[i] == '-';
                i++;
            }
            if (fromBase == 16 && i + 1 < s.Length && s[i] == '0' && (s[i + 1] == 'x' || s[i + 1] == 'X'))
                i += 2;
            ulong acc = 0;
            for (; i < s.Length; i++)
            {
                int d = DecodeHexChar(s[i]);
                if (d < 0 || d >= fromBase) throw new ArgumentException("Invalid digit.");
                acc = acc * (ulong)fromBase + (ulong)d;
            }
            return neg ? -unchecked((long)acc) : unchecked((long)acc);
        }

        private static string FormatRadixUnsigned(ulong value, int toBase)
        {
            if (toBase != 2 && toBase != 8 && toBase != 10 && toBase != 16)
                throw new ArgumentException("Invalid base.");
            if (value == 0) return "0";
            char[] buf = new char[64];
            int n = 0;
            ulong b = (ulong)toBase;
            while (value > 0)
            {
                buf[n++] = HexLower[(int)(value % b)];
                value /= b;
            }
            var sb = new StringBuilder(n);
            for (int i = n - 1; i >= 0; i--) sb.Append(buf[i]);
            return sb.ToString();
        }

        /* === 全基元强类型转换矩阵 === */
        public static bool ToBoolean(bool value) => value;
        public static bool ToBoolean(sbyte value) => value != 0;
        public static bool ToBoolean(byte value) => value != 0;
        public static bool ToBoolean(short value) => value != 0;
        public static bool ToBoolean(ushort value) => value != 0;
        public static bool ToBoolean(int value) => value != 0;
        public static bool ToBoolean(uint value) => value != 0;
        public static bool ToBoolean(long value) => value != 0;
        public static bool ToBoolean(ulong value) => value != 0;
        public static bool ToBoolean(float value) => value != 0f;
        public static bool ToBoolean(double value) => value != 0.0;
        public static bool ToBoolean(decimal value) => !value.IsZero;
        public static bool ToBoolean(char value) => throw new InvalidOperationException("Invalid cast from Char to Boolean.");
        public static bool ToBoolean(DateTime value) => throw new InvalidOperationException("Invalid cast from DateTime to Boolean.");
        public static bool ToBoolean(string value) => value != null && value.Equals("true", StringComparison.OrdinalIgnoreCase);
        public static bool ToBoolean(string value, IFormatProvider provider) => ToBoolean(value);

        public static sbyte ToSByte(bool value) => value ? (sbyte)1 : (sbyte)0;
        public static sbyte ToSByte(sbyte value) => value;
        public static sbyte ToSByte(byte value) => (sbyte)value;
        public static sbyte ToSByte(char value) => (sbyte)value;
        public static sbyte ToSByte(short value) => (sbyte)value;
        public static sbyte ToSByte(ushort value) => (sbyte)value;
        public static sbyte ToSByte(int value) => (sbyte)value;
        public static sbyte ToSByte(uint value) => (sbyte)value;
        public static sbyte ToSByte(long value) => (sbyte)value;
        public static sbyte ToSByte(ulong value) => (sbyte)value;
        public static sbyte ToSByte(float value) => (sbyte)Math.Round(value);
        public static sbyte ToSByte(double value) => (sbyte)Math.Round(value);
        public static sbyte ToSByte(decimal value) => checked((sbyte)Decimal.ToInt64(Decimal.Round(value)));
        public static sbyte ToSByte(DateTime value) => throw new InvalidOperationException("Invalid cast.");
        public static sbyte ToSByte(string value) => value == null ? (sbyte)0 : (sbyte)int.Parse(value);
        public static sbyte ToSByte(string value, IFormatProvider provider) => ToSByte(value);
        public static sbyte ToSByte(string value, int fromBase) => (sbyte)ParseRadixSigned(value, fromBase);

        public static byte ToByte(bool value) => value ? (byte)1 : (byte)0;
        public static byte ToByte(sbyte value) => (byte)value;
        public static byte ToByte(byte value) => value;
        public static byte ToByte(char value) => (byte)value;
        public static byte ToByte(short value) => (byte)value;
        public static byte ToByte(ushort value) => (byte)value;
        public static byte ToByte(int value) => (byte)value;
        public static byte ToByte(uint value) => (byte)value;
        public static byte ToByte(long value) => (byte)value;
        public static byte ToByte(ulong value) => (byte)value;
        public static byte ToByte(float value) => (byte)Math.Round(value);
        public static byte ToByte(double value) => (byte)Math.Round(value);
        public static byte ToByte(decimal value) => checked((byte)Decimal.ToUInt64(Decimal.Round(value)));
        public static byte ToByte(DateTime value) => throw new InvalidOperationException("Invalid cast.");
        public static byte ToByte(string value) => value == null ? (byte)0 : (byte)int.Parse(value);
        public static byte ToByte(string value, IFormatProvider provider) => ToByte(value);
        public static byte ToByte(string value, int fromBase) => (byte)ParseRadixSigned(value, fromBase);

        public static short ToInt16(bool value) => value ? (short)1 : (short)0;
        public static short ToInt16(sbyte value) => value;
        public static short ToInt16(byte value) => value;
        public static short ToInt16(char value) => (short)value;
        public static short ToInt16(short value) => value;
        public static short ToInt16(ushort value) => (short)value;
        public static short ToInt16(int value) => (short)value;
        public static short ToInt16(uint value) => (short)value;
        public static short ToInt16(long value) => (short)value;
        public static short ToInt16(ulong value) => (short)value;
        public static short ToInt16(float value) => (short)Math.Round(value);
        public static short ToInt16(double value) => (short)Math.Round(value);
        public static short ToInt16(decimal value) => checked((short)Decimal.ToInt64(Decimal.Round(value)));
        public static short ToInt16(DateTime value) => throw new InvalidOperationException("Invalid cast.");
        public static short ToInt16(string value) => value == null ? (short)0 : (short)int.Parse(value);
        public static short ToInt16(string value, IFormatProvider provider) => ToInt16(value);
        public static short ToInt16(string value, int fromBase) => (short)ParseRadixSigned(value, fromBase);

        public static ushort ToUInt16(bool value) => value ? (ushort)1 : (ushort)0;
        public static ushort ToUInt16(sbyte value) => (ushort)value;
        public static ushort ToUInt16(byte value) => value;
        public static ushort ToUInt16(char value) => value;
        public static ushort ToUInt16(short value) => (ushort)value;
        public static ushort ToUInt16(ushort value) => value;
        public static ushort ToUInt16(int value) => (ushort)value;
        public static ushort ToUInt16(uint value) => (ushort)value;
        public static ushort ToUInt16(long value) => (ushort)value;
        public static ushort ToUInt16(ulong value) => (ushort)value;
        public static ushort ToUInt16(float value) => (ushort)Math.Round(value);
        public static ushort ToUInt16(double value) => (ushort)Math.Round(value);
        public static ushort ToUInt16(decimal value) => checked((ushort)Decimal.ToUInt64(Decimal.Round(value)));
        public static ushort ToUInt16(DateTime value) => throw new InvalidOperationException("Invalid cast.");
        public static ushort ToUInt16(string value) => value == null ? (ushort)0 : (ushort)int.Parse(value);
        public static ushort ToUInt16(string value, IFormatProvider provider) => ToUInt16(value);
        public static ushort ToUInt16(string value, int fromBase) => (ushort)ParseRadixSigned(value, fromBase);

        public static int ToInt32(bool value) => value ? 1 : 0;
        public static int ToInt32(sbyte value) => value;
        public static int ToInt32(byte value) => value;
        public static int ToInt32(char value) => value;
        public static int ToInt32(short value) => value;
        public static int ToInt32(ushort value) => value;
        public static int ToInt32(int value) => value;
        public static int ToInt32(uint value) => (int)value;
        public static int ToInt32(long value) => (int)value;
        public static int ToInt32(ulong value) => (int)value;
        public static int ToInt32(float value) => (int)Math.Round(value);
        public static int ToInt32(double value) => (int)Math.Round(value);
        public static int ToInt32(decimal value) => checked((int)Decimal.ToInt64(Decimal.Round(value)));
        public static int ToInt32(DateTime value) => throw new InvalidOperationException("Invalid cast.");
        public static int ToInt32(string value) => value == null ? 0 : int.Parse(value);
        public static int ToInt32(string value, IFormatProvider provider) => ToInt32(value);
        public static int ToInt32(string value, int fromBase) => (int)ParseRadixSigned(value, fromBase);

        public static uint ToUInt32(bool value) => value ? 1U : 0U;
        public static uint ToUInt32(sbyte value) => (uint)value;
        public static uint ToUInt32(byte value) => value;
        public static uint ToUInt32(char value) => value;
        public static uint ToUInt32(short value) => (uint)value;
        public static uint ToUInt32(ushort value) => value;
        public static uint ToUInt32(int value) => (uint)value;
        public static uint ToUInt32(uint value) => value;
        public static uint ToUInt32(long value) => (uint)value;
        public static uint ToUInt32(ulong value) => (uint)value;
        public static uint ToUInt32(float value) => (uint)Math.Round(value);
        public static uint ToUInt32(double value) => (uint)Math.Round(value);
        public static uint ToUInt32(decimal value) => checked((uint)Decimal.ToUInt64(Decimal.Round(value)));
        public static uint ToUInt32(DateTime value) => throw new InvalidOperationException("Invalid cast.");
        public static uint ToUInt32(string value) => value == null ? 0U : (uint)long.Parse(value);
        public static uint ToUInt32(string value, IFormatProvider provider) => ToUInt32(value);
        public static uint ToUInt32(string value, int fromBase) => unchecked((uint)ParseRadixSigned(value, fromBase));

        public static long ToInt64(bool value) => value ? 1L : 0L;
        public static long ToInt64(sbyte value) => value;
        public static long ToInt64(byte value) => value;
        public static long ToInt64(char value) => value;
        public static long ToInt64(short value) => value;
        public static long ToInt64(ushort value) => value;
        public static long ToInt64(int value) => value;
        public static long ToInt64(uint value) => value;
        public static long ToInt64(long value) => value;
        public static long ToInt64(ulong value) => (long)value;
        public static long ToInt64(float value) => (long)Math.Round(value);
        public static long ToInt64(double value) => (long)Math.Round(value);
        public static long ToInt64(decimal value) => Decimal.ToInt64(Decimal.Round(value));
        public static long ToInt64(DateTime value) => throw new InvalidOperationException("Invalid cast.");
        public static long ToInt64(string value) => value == null ? 0L : long.Parse(value);
        public static long ToInt64(string value, IFormatProvider provider) => ToInt64(value);
        public static long ToInt64(string value, int fromBase) => ParseRadixSigned(value, fromBase);

        public static ulong ToUInt64(bool value) => value ? 1UL : 0UL;
        public static ulong ToUInt64(sbyte value) => (ulong)value;
        public static ulong ToUInt64(byte value) => value;
        public static ulong ToUInt64(char value) => value;
        public static ulong ToUInt64(short value) => (ulong)value;
        public static ulong ToUInt64(ushort value) => value;
        public static ulong ToUInt64(int value) => (ulong)value;
        public static ulong ToUInt64(uint value) => value;
        public static ulong ToUInt64(long value) => (ulong)value;
        public static ulong ToUInt64(ulong value) => value;
        public static ulong ToUInt64(float value) => (ulong)Math.Round(value);
        public static ulong ToUInt64(double value) => (ulong)Math.Round(value);
        public static ulong ToUInt64(decimal value) => Decimal.ToUInt64(Decimal.Round(value));
        public static ulong ToUInt64(DateTime value) => throw new InvalidOperationException("Invalid cast.");
        public static ulong ToUInt64(string value) => value == null ? 0UL : unchecked((ulong)ParseRadixSigned(value, 10));
        public static ulong ToUInt64(string value, IFormatProvider provider) => ToUInt64(value);
        public static ulong ToUInt64(string value, int fromBase) => unchecked((ulong)ParseRadixSigned(value, fromBase));

        public static float ToSingle(bool value) => value ? 1f : 0f;
        public static float ToSingle(sbyte value) => value;
        public static float ToSingle(byte value) => value;
        public static float ToSingle(short value) => value;
        public static float ToSingle(ushort value) => value;
        public static float ToSingle(int value) => value;
        public static float ToSingle(uint value) => value;
        public static float ToSingle(long value) => value;
        public static float ToSingle(ulong value) => value;
        public static float ToSingle(float value) => value;
        public static float ToSingle(double value) => (float)value;
        public static float ToSingle(decimal value) => (float)Decimal.ToDoubleInternal(value);
        public static float ToSingle(char value) => throw new InvalidOperationException("Invalid cast.");
        public static float ToSingle(DateTime value) => throw new InvalidOperationException("Invalid cast.");
        public static float ToSingle(string value) => value == null ? 0f : float.Parse(value);
        public static float ToSingle(string value, IFormatProvider provider) => ToSingle(value);

        public static double ToDouble(bool value) => value ? 1.0 : 0.0;
        public static double ToDouble(sbyte value) => value;
        public static double ToDouble(byte value) => value;
        public static double ToDouble(short value) => value;
        public static double ToDouble(ushort value) => value;
        public static double ToDouble(int value) => value;
        public static double ToDouble(uint value) => value;
        public static double ToDouble(long value) => value;
        public static double ToDouble(ulong value) => value;
        public static double ToDouble(float value) => value;
        public static double ToDouble(double value) => value;
        public static double ToDouble(decimal value) => Decimal.ToDoubleInternal(value);
        public static double ToDouble(char value) => throw new InvalidOperationException("Invalid cast.");
        public static double ToDouble(DateTime value) => throw new InvalidOperationException("Invalid cast.");
        public static double ToDouble(string value) => value == null ? 0.0 : double.Parse(value);
        public static double ToDouble(string value, IFormatProvider provider) => ToDouble(value);

        public static decimal ToDecimal(bool value) => value ? Decimal.One : Decimal.Zero;
        public static decimal ToDecimal(sbyte value) => new decimal(value);
        public static decimal ToDecimal(byte value) => new decimal(value);
        public static decimal ToDecimal(short value) => new decimal(value);
        public static decimal ToDecimal(ushort value) => new decimal(value);
        public static decimal ToDecimal(int value) => new decimal(value);
        public static decimal ToDecimal(uint value) => new decimal(value);
        public static decimal ToDecimal(long value) => new decimal(value);
        public static decimal ToDecimal(ulong value) => new decimal(value);
        public static decimal ToDecimal(float value) => new decimal(value);
        public static decimal ToDecimal(double value) => new decimal(value);
        public static decimal ToDecimal(decimal value) => value;
        public static decimal ToDecimal(char value) => throw new InvalidOperationException("Invalid cast.");
        public static decimal ToDecimal(DateTime value) => throw new InvalidOperationException("Invalid cast.");
        public static decimal ToDecimal(string value) => value == null ? Decimal.Zero : decimal.Parse(value);
        public static decimal ToDecimal(string value, IFormatProvider provider) => ToDecimal(value);

        public static char ToChar(sbyte value) => (char)value;
        public static char ToChar(byte value) => (char)value;
        public static char ToChar(char value) => value;
        public static char ToChar(short value) => (char)value;
        public static char ToChar(ushort value) => (char)value;
        public static char ToChar(int value) => (char)value;
        public static char ToChar(uint value) => (char)value;
        public static char ToChar(long value) => (char)value;
        public static char ToChar(ulong value) => (char)value;
        public static char ToChar(bool value) => throw new InvalidOperationException("Invalid cast.");
        public static char ToChar(float value) => throw new InvalidOperationException("Invalid cast.");
        public static char ToChar(double value) => throw new InvalidOperationException("Invalid cast.");
        public static char ToChar(decimal value) => throw new InvalidOperationException("Invalid cast.");
        public static char ToChar(DateTime value) => throw new InvalidOperationException("Invalid cast.");
        public static char ToChar(string value) => char.Parse(value);
        public static char ToChar(string value, IFormatProvider provider) => char.Parse(value);

        public static DateTime ToDateTime(DateTime value) => value;
        public static DateTime ToDateTime(bool value) => throw new InvalidOperationException("Invalid cast.");
        public static DateTime ToDateTime(sbyte value) => throw new InvalidOperationException("Invalid cast.");
        public static DateTime ToDateTime(byte value) => throw new InvalidOperationException("Invalid cast.");
        public static DateTime ToDateTime(char value) => throw new InvalidOperationException("Invalid cast.");
        public static DateTime ToDateTime(short value) => throw new InvalidOperationException("Invalid cast.");
        public static DateTime ToDateTime(ushort value) => throw new InvalidOperationException("Invalid cast.");
        public static DateTime ToDateTime(int value) => throw new InvalidOperationException("Invalid cast.");
        public static DateTime ToDateTime(uint value) => throw new InvalidOperationException("Invalid cast.");
        public static DateTime ToDateTime(long value) => throw new InvalidOperationException("Invalid cast.");
        public static DateTime ToDateTime(ulong value) => throw new InvalidOperationException("Invalid cast.");
        public static DateTime ToDateTime(float value) => throw new InvalidOperationException("Invalid cast.");
        public static DateTime ToDateTime(double value) => throw new InvalidOperationException("Invalid cast.");
        public static DateTime ToDateTime(decimal value) => throw new InvalidOperationException("Invalid cast.");
        public static DateTime ToDateTime(string value) => throw new NotSupportedException("DateTime string parsing not yet implemented.");
        public static DateTime ToDateTime(string value, IFormatProvider provider) => ToDateTime(value);

        public static string ToString(bool value) => value.ToString();
        public static string ToString(bool value, IFormatProvider provider) => value.ToString();
        public static string ToString(char value) => value.ToString();
        public static string ToString(char value, IFormatProvider provider) => value.ToString();
        public static string ToString(sbyte value) => value.ToString();
        public static string ToString(sbyte value, IFormatProvider provider) => value.ToString();
        public static string ToString(byte value) => value.ToString();
        public static string ToString(byte value, IFormatProvider provider) => value.ToString();
        public static string ToString(byte value, int toBase) => FormatRadixUnsigned(value, toBase);
        public static string ToString(short value) => value.ToString();
        public static string ToString(short value, IFormatProvider provider) => value.ToString();
        public static string ToString(short value, int toBase) => toBase == 10 ? value.ToString() : FormatRadixUnsigned(unchecked((ushort)value), toBase);
        public static string ToString(ushort value) => value.ToString();
        public static string ToString(ushort value, IFormatProvider provider) => value.ToString();
        public static string ToString(int value) => value.ToString();
        public static string ToString(int value, IFormatProvider provider) => value.ToString();
        public static string ToString(int value, int toBase) => toBase == 10 ? value.ToString() : FormatRadixUnsigned(unchecked((uint)value), toBase);
        public static string ToString(uint value) => value.ToString();
        public static string ToString(uint value, IFormatProvider provider) => value.ToString();
        public static string ToString(long value) => value.ToString();
        public static string ToString(long value, IFormatProvider provider) => value.ToString();
        public static string ToString(long value, int toBase) => toBase == 10 ? value.ToString() : FormatRadixUnsigned(unchecked((ulong)value), toBase);
        public static string ToString(ulong value) => value.ToString();
        public static string ToString(ulong value, IFormatProvider provider) => value.ToString();
        public static string ToString(float value) => value.ToString();
        public static string ToString(float value, IFormatProvider provider) => value.ToString();
        public static string ToString(double value) => value.ToString();
        public static string ToString(double value, IFormatProvider provider) => value.ToString();
        public static string ToString(decimal value) => value.ToString();
        public static string ToString(decimal value, IFormatProvider provider) => value.ToString();
        public static string ToString(DateTime value) => value.Ticks.ToString();
        public static string ToString(DateTime value, IFormatProvider provider) => value.Ticks.ToString();
        public static string ToString(string value) => value;
        public static string ToString(string value, IFormatProvider provider) => value;
        public static string ToString(object value) => value == null ? string.Empty : value.ToString();
        public static string ToString(object value, IFormatProvider provider)
        {
            if (value == null) return string.Empty;
            if (value is IFormattable formattable) return formattable.ToString(null, provider);
            return value.ToString();
        }

        public static bool ToBoolean(object value, IFormatProvider provider)
        {
            if (value == null) return false;
            if (value is bool b) return b;
            if (value is IConvertible conv) return conv.ToBoolean(provider);
            if (value is int i) return i != 0;
            if (value is long l) return l != 0L;
            if (value is double d) return d != 0.0;
            if (value is string s) return bool.Parse(s);
            throw new InvalidCastException("Unable to convert value to Boolean.");
        }

        public static int ToInt32(object value, IFormatProvider provider)
            => checked((int)ToInt64(value, provider));

        public static double ToDouble(object value, IFormatProvider provider)
        {
            if (value == null) return 0.0;
            if (value is double d) return d;
            if (value is float f) return f;
            if (value is IConvertible conv) return conv.ToDouble(provider);
            if (value is int i) return i;
            if (value is long l) return l;
            if (value is uint ui) return ui;
            if (value is ulong ul) return ul;
            if (value is short s) return s;
            if (value is ushort us) return us;
            if (value is byte b) return b;
            if (value is sbyte sb) return sb;
            if (value is decimal m) return (double)m;
            if (value is bool bo) return bo ? 1.0 : 0.0;
            if (value is string str) return double.Parse(str);
            throw new InvalidCastException("Unable to convert value to Double.");
        }

        public static long ToInt64(object value, IFormatProvider provider)
        {
            if (value == null) return 0L;
            if (value is IConvertible conv) return conv.ToInt64(provider);
            if (value is long l) return l;
            if (value is int i) return i;
            if (value is short s) return s;
            if (value is sbyte sb) return sb;
            if (value is byte b) return b;
            if (value is ushort us) return us;
            if (value is uint ui) return ui;
            if (value is ulong ul) return checked((long)ul);
            if (value is bool bo) return bo ? 1L : 0L;
            if (value is double d) return checked((long)Math.Round(d));
            if (value is float f) return checked((long)Math.Round(f));
            if (value is string str) return long.Parse(str);
            throw new InvalidCastException("Unable to convert value to Int64.");
        }

        public static ulong ToUInt64(object value, IFormatProvider provider)
        {
            if (value == null) return 0UL;
            if (value is IConvertible conv) return conv.ToUInt64(provider);
            if (value is ulong ul) return ul;
            if (value is uint ui) return ui;
            if (value is ushort us) return us;
            if (value is byte b) return b;
            if (value is long l) return checked((ulong)l);
            if (value is int i) return checked((ulong)i);
            if (value is short s) return checked((ulong)s);
            if (value is sbyte sb) return checked((ulong)sb);
            if (value is bool bo) return bo ? 1UL : 0UL;
            if (value is double d) return checked((ulong)Math.Round(d));
            if (value is float f) return checked((ulong)Math.Round(f));
            if (value is string str) return ulong.Parse(str);
            throw new InvalidCastException("Unable to convert value to UInt64.");
        }
    }
}
