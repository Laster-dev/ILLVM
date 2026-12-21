namespace System.Text
{
    /// <summary>表示 Unicode 字符的 UTF-8 编码（完整 RFC 3629 编解码，支持可选 BOM）。</summary>
    public class UTF8Encoding : Encoding
    {
        private readonly bool _emitBom;
        private readonly bool _throwOnInvalid;

        public UTF8Encoding() : this(false, false) { }
        public UTF8Encoding(bool encoderShouldEmitUTF8Identifier) : this(encoderShouldEmitUTF8Identifier, false) { }
        public UTF8Encoding(bool encoderShouldEmitUTF8Identifier, bool throwOnInvalidBytes) : base(65001)
        {
            _emitBom = encoderShouldEmitUTF8Identifier;
            _throwOnInvalid = throwOnInvalidBytes;
        }

        public override string WebName => "utf-8";
        public override byte[] GetPreamble() => _emitBom ? new byte[] { 0xEF, 0xBB, 0xBF } : new byte[0];
        public override int GetMaxByteCount(int charCount) => (charCount + 1) * 3;
        public override int GetMaxCharCount(int byteCount) => byteCount + 1;

        public override int GetByteCount(char[] chars, int index, int count)
        {
            if (chars == null) throw new ArgumentNullException("chars");
            int total = 0;
            for (int i = 0; i < count; i++)
            {
                char c = chars[index + i];
                if (c < 0x80) total += 1;
                else if (c < 0x800) total += 2;
                else if (c >= 0xD800 && c <= 0xDBFF && i + 1 < count && chars[index + i + 1] >= 0xDC00 && chars[index + i + 1] <= 0xDFFF)
                {
                    total += 4;
                    i++;
                }
                else total += 3;
            }
            return total;
        }

        public override int GetBytes(char[] chars, int charIndex, int charCount, byte[] bytes, int byteIndex)
        {
            if (chars == null) throw new ArgumentNullException("chars");
            if (bytes == null) throw new ArgumentNullException("bytes");
            int pos = byteIndex;
            for (int i = 0; i < charCount; i++)
            {
                uint cp = chars[charIndex + i];
                if (cp >= 0xD800 && cp <= 0xDBFF)
                {
                    if (i + 1 < charCount && chars[charIndex + i + 1] >= 0xDC00 && chars[charIndex + i + 1] <= 0xDFFF)
                    {
                        cp = 0x10000U + (((cp - 0xD800U) << 10) | (uint)(chars[charIndex + i + 1] - 0xDC00));
                        i++;
                    }
                    else
                    {
                        cp = 0xFFFDU;
                    }
                }
                else if (cp >= 0xDC00 && cp <= 0xDFFF)
                {
                    cp = 0xFFFDU;
                }

                if (cp < 0x80)
                {
                    bytes[pos++] = (byte)cp;
                }
                else if (cp < 0x800)
                {
                    bytes[pos++] = (byte)(0xC0 | (cp >> 6));
                    bytes[pos++] = (byte)(0x80 | (cp & 0x3F));
                }
                else if (cp <= 0xFFFF)
                {
                    bytes[pos++] = (byte)(0xE0 | (cp >> 12));
                    bytes[pos++] = (byte)(0x80 | ((cp >> 6) & 0x3F));
                    bytes[pos++] = (byte)(0x80 | (cp & 0x3F));
                }
                else
                {
                    bytes[pos++] = (byte)(0xF0 | (cp >> 18));
                    bytes[pos++] = (byte)(0x80 | ((cp >> 12) & 0x3F));
                    bytes[pos++] = (byte)(0x80 | ((cp >> 6) & 0x3F));
                    bytes[pos++] = (byte)(0x80 | (cp & 0x3F));
                }
            }
            return pos - byteIndex;
        }

        public override int GetCharCount(byte[] bytes, int index, int count)
        {
            if (bytes == null) throw new ArgumentNullException("bytes");
            int chars = 0;
            int i = index;
            int end = index + count;
            while (i < end)
            {
                byte b = bytes[i];
                if (b < 0x80) { i += 1; chars++; }
                else if ((b & 0xE0) == 0xC0 && i + 1 < end) { i += 2; chars++; }
                else if ((b & 0xF0) == 0xE0 && i + 2 < end) { i += 3; chars++; }
                else if ((b & 0xF8) == 0xF0 && i + 3 < end) { i += 4; chars += 2; }
                else { i += 1; chars++; }
            }
            return chars;
        }

        public override int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex)
        {
            if (bytes == null) throw new ArgumentNullException("bytes");
            if (chars == null) throw new ArgumentNullException("chars");
            int i = byteIndex;
            int end = byteIndex + byteCount;
            int pos = charIndex;
            while (i < end)
            {
                byte b = bytes[i];
                if (b < 0x80)
                {
                    chars[pos++] = (char)b;
                    i += 1;
                }
                else if ((b & 0xE0) == 0xC0 && i + 1 < end)
                {
                    int cp = ((b & 0x1F) << 6) | (bytes[i + 1] & 0x3F);
                    chars[pos++] = (char)cp;
                    i += 2;
                }
                else if ((b & 0xF0) == 0xE0 && i + 2 < end)
                {
                    int cp = ((b & 0x0F) << 12) | ((bytes[i + 1] & 0x3F) << 6) | (bytes[i + 2] & 0x3F);
                    chars[pos++] = (char)cp;
                    i += 3;
                }
                else if ((b & 0xF8) == 0xF0 && i + 3 < end)
                {
                    int cp = ((b & 0x07) << 18) | ((bytes[i + 1] & 0x3F) << 12) | ((bytes[i + 2] & 0x3F) << 6) | (bytes[i + 3] & 0x3F);
                    int adj = cp - 0x10000;
                    chars[pos++] = (char)(0xD800 + (adj >> 10));
                    chars[pos++] = (char)(0xDC00 + (adj & 0x3FF));
                    i += 4;
                }
                else
                {
                    if (_throwOnInvalid) throw new ArgumentException("Invalid UTF-8 byte sequence.");
                    chars[pos++] = '?';
                    i += 1;
                }
            }
            return pos - charIndex;
        }
    }

    /// <summary>表示 Unicode 字符的 7 位 ASCII 编码。</summary>
    public class ASCIIEncoding : Encoding
    {
        public ASCIIEncoding() : base(20127) { }
        public override string WebName => "us-ascii";
        public override bool IsSingleByte => true;
        public override int GetMaxByteCount(int charCount) => charCount + 1;
        public override int GetMaxCharCount(int byteCount) => byteCount;
        public override int GetByteCount(char[] chars, int index, int count) => count;
        public override int GetCharCount(byte[] bytes, int index, int count) => count;

        public override int GetBytes(char[] chars, int charIndex, int charCount, byte[] bytes, int byteIndex)
        {
            for (int i = 0; i < charCount; i++)
            {
                char c = chars[charIndex + i];
                bytes[byteIndex + i] = c <= 0x7F ? (byte)c : (byte)'?';
            }
            return charCount;
        }

        public override int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex)
        {
            for (int i = 0; i < byteCount; i++)
            {
                byte b = bytes[byteIndex + i];
                chars[charIndex + i] = b <= 0x7F ? (char)b : '?';
            }
            return byteCount;
        }
    }

    /// <summary>表示 Unicode 字符的 UTF-16 编码（支持 Little-Endian 与 Big-Endian）。</summary>
    public class UnicodeEncoding : Encoding
    {
        private readonly bool _bigEndian;
        private readonly bool _bom;

        public UnicodeEncoding() : this(false, true) { }
        public UnicodeEncoding(bool bigEndian, bool byteOrderMark) : base(bigEndian ? 1201 : 1200)
        {
            _bigEndian = bigEndian;
            _bom = byteOrderMark;
        }
        public UnicodeEncoding(bool bigEndian, bool byteOrderMark, bool throwOnInvalidBytes) : this(bigEndian, byteOrderMark) { }

        public override string WebName => _bigEndian ? "utf-16BE" : "utf-16";
        public override byte[] GetPreamble() => !_bom ? new byte[0] : (_bigEndian ? new byte[] { 0xFE, 0xFF } : new byte[] { 0xFF, 0xFE });
        public override int GetMaxByteCount(int charCount) => (charCount + 1) * 2;
        public override int GetMaxCharCount(int byteCount) => (byteCount / 2) + 1;
        public override int GetByteCount(char[] chars, int index, int count) => count * 2;
        public override int GetCharCount(byte[] bytes, int index, int count) => count / 2;

        public override int GetBytes(char[] chars, int charIndex, int charCount, byte[] bytes, int byteIndex)
        {
            for (int i = 0; i < charCount; i++)
            {
                ushort u = chars[charIndex + i];
                if (_bigEndian)
                {
                    bytes[byteIndex + i * 2] = (byte)(u >> 8);
                    bytes[byteIndex + i * 2 + 1] = (byte)(u & 0xFF);
                }
                else
                {
                    bytes[byteIndex + i * 2] = (byte)(u & 0xFF);
                    bytes[byteIndex + i * 2 + 1] = (byte)(u >> 8);
                }
            }
            return charCount * 2;
        }

        public override int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex)
        {
            int n = byteCount / 2;
            for (int i = 0; i < n; i++)
            {
                byte b0 = bytes[byteIndex + i * 2];
                byte b1 = bytes[byteIndex + i * 2 + 1];
                chars[charIndex + i] = _bigEndian ? (char)((b0 << 8) | b1) : (char)(b0 | (b1 << 8));
            }
            return n;
        }
    }

    internal sealed class Latin1Encoding : Encoding
    {
        public Latin1Encoding() : base(28591) { }
        public override string WebName => "iso-8859-1";
        public override bool IsSingleByte => true;
        public override int GetMaxByteCount(int charCount) => charCount;
        public override int GetMaxCharCount(int byteCount) => byteCount;
        public override int GetByteCount(char[] chars, int index, int count) => count;
        public override int GetCharCount(byte[] bytes, int index, int count) => count;
        public override int GetBytes(char[] chars, int charIndex, int charCount, byte[] bytes, int byteIndex)
        {
            for (int i = 0; i < charCount; i++) bytes[byteIndex + i] = chars[charIndex + i] <= 0xFF ? (byte)chars[charIndex + i] : (byte)'?';
            return charCount;
        }
        public override int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex)
        {
            for (int i = 0; i < byteCount; i++) chars[charIndex + i] = (char)bytes[byteIndex + i];
            return byteCount;
        }
    }

    /// <summary>表示 Unicode 字符的 UTF-32 编码。</summary>
    public class UTF32Encoding : Encoding
    {
        public UTF32Encoding() : base(12000) { }
        public override string WebName => "utf-32";
        public override int GetMaxByteCount(int charCount) => (charCount + 1) * 4;
        public override int GetMaxCharCount(int byteCount) => (byteCount / 4) + 1;
        public override int GetByteCount(char[] chars, int index, int count) => count * 4;
        public override int GetCharCount(byte[] bytes, int index, int count) => count / 4;
        public override int GetBytes(char[] chars, int charIndex, int charCount, byte[] bytes, int byteIndex)
        {
            for (int i = 0; i < charCount; i++)
            {
                int v = chars[charIndex + i];
                bytes[byteIndex + i * 4] = (byte)(v & 0xFF);
                bytes[byteIndex + i * 4 + 1] = (byte)((v >> 8) & 0xFF);
                bytes[byteIndex + i * 4 + 2] = 0;
                bytes[byteIndex + i * 4 + 3] = 0;
            }
            return charCount * 4;
        }
        public override int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex)
        {
            int n = byteCount / 4;
            for (int i = 0; i < n; i++)
                chars[charIndex + i] = (char)(bytes[byteIndex + i * 4] | (bytes[byteIndex + i * 4 + 1] << 8));
            return n;
        }
    }
}
