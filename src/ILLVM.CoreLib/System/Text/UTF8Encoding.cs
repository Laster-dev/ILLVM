namespace System.Text
{
    /// <summary>表示 Unicode 字符的 UTF-8 编码（完整 RFC 3629 零拷贝指针编解码，支持可选 BOM）。</summary>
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

        public override unsafe int GetByteCount(char* chars, int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            if (count == 0 || chars == null) return 0;
            int total = 0;
            for (int i = 0; i < count; i++)
            {
                char c = chars[i];
                if (c < 0x80) total += 1;
                else if (c < 0x800) total += 2;
                else if (c >= 0xD800 && c <= 0xDBFF && i + 1 < count && chars[i + 1] >= 0xDC00 && chars[i + 1] <= 0xDFFF)
                {
                    total += 4;
                    i++;
                }
                else total += 3;
            }
            return total;
        }

        public override unsafe int GetBytes(char* chars, int charCount, byte* bytes, int byteCount)
        {
            if (charCount < 0) throw new ArgumentOutOfRangeException("charCount");
            if (byteCount < 0) throw new ArgumentOutOfRangeException("byteCount");
            if (charCount == 0 || chars == null) return 0;
            int pos = 0;
            for (int i = 0; i < charCount; i++)
            {
                uint cp = chars[i];
                if (cp >= 0xD800 && cp <= 0xDBFF)
                {
                    if (i + 1 < charCount && chars[i + 1] >= 0xDC00 && chars[i + 1] <= 0xDFFF)
                    {
                        cp = 0x10000U + (((cp - 0xD800U) << 10) | (uint)(chars[i + 1] - 0xDC00));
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
                    if (pos + 1 > byteCount) throw new ArgumentException("Destination buffer too small.");
                    bytes[pos++] = (byte)cp;
                }
                else if (cp < 0x800)
                {
                    if (pos + 2 > byteCount) throw new ArgumentException("Destination buffer too small.");
                    bytes[pos++] = (byte)(0xC0 | (cp >> 6));
                    bytes[pos++] = (byte)(0x80 | (cp & 0x3F));
                }
                else if (cp <= 0xFFFF)
                {
                    if (pos + 3 > byteCount) throw new ArgumentException("Destination buffer too small.");
                    bytes[pos++] = (byte)(0xE0 | (cp >> 12));
                    bytes[pos++] = (byte)(0x80 | ((cp >> 6) & 0x3F));
                    bytes[pos++] = (byte)(0x80 | (cp & 0x3F));
                }
                else
                {
                    if (pos + 4 > byteCount) throw new ArgumentException("Destination buffer too small.");
                    bytes[pos++] = (byte)(0xF0 | (cp >> 18));
                    bytes[pos++] = (byte)(0x80 | ((cp >> 12) & 0x3F));
                    bytes[pos++] = (byte)(0x80 | ((cp >> 6) & 0x3F));
                    bytes[pos++] = (byte)(0x80 | (cp & 0x3F));
                }
            }
            return pos;
        }

        private static unsafe int DecodeStep(byte* bytes, int count, int i, out uint codePoint, out bool invalid)
        {
            byte b = bytes[i];
            invalid = false;
            if (b < 0x80)
            {
                codePoint = b;
                return 1;
            }
            if (b >= 0xC2 && b <= 0xDF)
            {
                if (i + 1 < count && (bytes[i + 1] & 0xC0) == 0x80)
                {
                    codePoint = ((uint)(b & 0x1F) << 6) | (uint)(bytes[i + 1] & 0x3F);
                    return 2;
                }
                invalid = true;
                codePoint = 0xFFFD;
                return 1;
            }
            if (b >= 0xE0 && b <= 0xEF)
            {
                if (i + 1 < count)
                {
                    byte b2 = bytes[i + 1];
                    bool b2Valid = b == 0xE0 ? (b2 >= 0xA0 && b2 <= 0xBF)
                                 : b == 0xED ? (b2 >= 0x80 && b2 <= 0x9F)
                                 : (b2 >= 0x80 && b2 <= 0xBF);
                    if (b2Valid)
                    {
                        if (i + 2 < count && (bytes[i + 2] & 0xC0) == 0x80)
                        {
                            codePoint = ((uint)(b & 0x0F) << 12) | ((uint)(b2 & 0x3F) << 6) | (uint)(bytes[i + 2] & 0x3F);
                            return 3;
                        }
                        invalid = true;
                        codePoint = 0xFFFD;
                        return 2;
                    }
                }
                invalid = true;
                codePoint = 0xFFFD;
                return 1;
            }
            if (b >= 0xF0 && b <= 0xF4)
            {
                if (i + 1 < count)
                {
                    byte b2 = bytes[i + 1];
                    bool b2Valid = b == 0xF0 ? (b2 >= 0x90 && b2 <= 0xBF)
                                 : b == 0xF4 ? (b2 >= 0x80 && b2 <= 0x8F)
                                 : (b2 >= 0x80 && b2 <= 0xBF);
                    if (b2Valid)
                    {
                        if (i + 2 < count && (bytes[i + 2] & 0xC0) == 0x80)
                        {
                            if (i + 3 < count && (bytes[i + 3] & 0xC0) == 0x80)
                            {
                                codePoint = ((uint)(b & 0x07) << 18) | ((uint)(b2 & 0x3F) << 12)
                                          | ((uint)(bytes[i + 2] & 0x3F) << 6) | (uint)(bytes[i + 3] & 0x3F);
                                return 4;
                            }
                            invalid = true;
                            codePoint = 0xFFFD;
                            return 3;
                        }
                        invalid = true;
                        codePoint = 0xFFFD;
                        return 2;
                    }
                }
                invalid = true;
                codePoint = 0xFFFD;
                return 1;
            }
            invalid = true;
            codePoint = 0xFFFD;
            return 1;
        }

        public override unsafe int GetCharCount(byte* bytes, int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            if (count == 0 || bytes == null) return 0;
            int chars = 0;
            int i = 0;
            while (i < count)
            {
                i += DecodeStep(bytes, count, i, out uint cp, out bool invalid);
                if (invalid && _throwOnInvalid) throw new FormatException("Invalid UTF-8 byte sequence.");
                chars += cp >= 0x10000U ? 2 : 1;
            }
            return chars;
        }

        public override unsafe int GetChars(byte* bytes, int byteCount, char* chars, int charCount)
        {
            if (byteCount < 0) throw new ArgumentOutOfRangeException("byteCount");
            if (charCount < 0) throw new ArgumentOutOfRangeException("charCount");
            if (byteCount == 0 || bytes == null) return 0;
            int i = 0;
            int pos = 0;
            while (i < byteCount)
            {
                i += DecodeStep(bytes, byteCount, i, out uint cp, out bool invalid);
                if (invalid && _throwOnInvalid) throw new FormatException("Invalid UTF-8 byte sequence.");
                if (cp >= 0x10000U)
                {
                    if (pos + 1 >= charCount) throw new ArgumentException("Destination buffer too small.");
                    uint v = cp - 0x10000U;
                    chars[pos++] = (char)(0xD800U + (v >> 10));
                    chars[pos++] = (char)(0xDC00U + (v & 0x3FFU));
                }
                else
                {
                    if (pos >= charCount) throw new ArgumentException("Destination buffer too small.");
                    chars[pos++] = (char)cp;
                }
            }
            return pos;
        }

        public override unsafe int GetByteCount(char[] chars, int index, int count)
        {
            if (chars == null) throw new ArgumentNullException("chars");
            if (index < 0 || count < 0 || index > chars.Length - count) throw new ArgumentOutOfRangeException("count");
            if (count == 0) return 0;
            fixed (char* p = chars) return GetByteCount(p + index, count);
        }

        public override unsafe int GetBytes(char[] chars, int charIndex, int charCount, byte[] bytes, int byteIndex)
        {
            if (chars == null) throw new ArgumentNullException("chars");
            if (bytes == null) throw new ArgumentNullException("bytes");
            if (charIndex < 0 || charCount < 0 || charIndex > chars.Length - charCount) throw new ArgumentOutOfRangeException("charCount");
            if (byteIndex < 0 || byteIndex > bytes.Length) throw new ArgumentOutOfRangeException("byteIndex");
            if (charCount == 0) return 0;
            fixed (char* pc = chars)
            fixed (byte* pb = bytes)
                return GetBytes(pc + charIndex, charCount, pb + byteIndex, bytes.Length - byteIndex);
        }

        public override unsafe int GetCharCount(byte[] bytes, int index, int count)
        {
            if (bytes == null) throw new ArgumentNullException("bytes");
            if (index < 0 || count < 0 || index > bytes.Length - count) throw new ArgumentOutOfRangeException("count");
            if (count == 0) return 0;
            fixed (byte* p = bytes) return GetCharCount(p + index, count);
        }

        public override unsafe int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex)
        {
            if (bytes == null) throw new ArgumentNullException("bytes");
            if (chars == null) throw new ArgumentNullException("chars");
            if (byteIndex < 0 || byteCount < 0 || byteIndex > bytes.Length - byteCount) throw new ArgumentOutOfRangeException("byteCount");
            if (charIndex < 0 || charIndex > chars.Length) throw new ArgumentOutOfRangeException("charIndex");
            if (byteCount == 0) return 0;
            fixed (byte* pb = bytes)
            fixed (char* pc = chars)
                return GetChars(pb + byteIndex, byteCount, pc + charIndex, chars.Length - charIndex);
        }
    }

    /// <summary>表示 Unicode 字符的 ASCII（7 位）编码。</summary>
    public class ASCIIEncoding : Encoding
    {
        public ASCIIEncoding() : base(20127) { }
        public override string WebName => "us-ascii";
        public override bool IsSingleByte => true;
        public override int GetMaxByteCount(int charCount) => charCount + 1;
        public override int GetMaxCharCount(int byteCount) => byteCount;

        public override unsafe int GetByteCount(char* chars, int count) => count;
        public override unsafe int GetCharCount(byte* bytes, int count) => count;

        public override unsafe int GetBytes(char* chars, int charCount, byte* bytes, int byteCount)
        {
            if (charCount > byteCount) throw new ArgumentException("Destination buffer too small.");
            for (int i = 0; i < charCount; i++)
            {
                char c = chars[i];
                bytes[i] = c <= 0x7F ? (byte)c : (byte)'?';
            }
            return charCount;
        }

        public override unsafe int GetChars(byte* bytes, int byteCount, char* chars, int charCount)
        {
            if (byteCount > charCount) throw new ArgumentException("Destination buffer too small.");
            for (int i = 0; i < byteCount; i++)
            {
                byte b = bytes[i];
                chars[i] = b <= 0x7F ? (char)b : '?';
            }
            return byteCount;
        }

        public override int GetByteCount(char[] chars, int index, int count) => count;
        public override int GetCharCount(byte[] bytes, int index, int count) => count;

        public override unsafe int GetBytes(char[] chars, int charIndex, int charCount, byte[] bytes, int byteIndex)
        {
            if (charCount == 0) return 0;
            fixed (char* pc = chars)
            fixed (byte* pb = bytes)
                return GetBytes(pc + charIndex, charCount, pb + byteIndex, bytes.Length - byteIndex);
        }

        public override unsafe int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex)
        {
            if (byteCount == 0) return 0;
            fixed (byte* pb = bytes)
            fixed (char* pc = chars)
                return GetChars(pb + byteIndex, byteCount, pc + charIndex, chars.Length - charIndex);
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

        public override unsafe int GetByteCount(char* chars, int count) => count * 2;
        public override unsafe int GetCharCount(byte* bytes, int count) => count / 2;

        public override unsafe int GetBytes(char* chars, int charCount, byte* bytes, int byteCount)
        {
            int needed = charCount * 2;
            if (needed > byteCount) throw new ArgumentException("Destination buffer too small.");
            for (int i = 0; i < charCount; i++)
            {
                ushort u = chars[i];
                if (_bigEndian)
                {
                    bytes[i * 2] = (byte)(u >> 8);
                    bytes[i * 2 + 1] = (byte)(u & 0xFF);
                }
                else
                {
                    bytes[i * 2] = (byte)(u & 0xFF);
                    bytes[i * 2 + 1] = (byte)(u >> 8);
                }
            }
            return needed;
        }

        public override unsafe int GetChars(byte* bytes, int byteCount, char* chars, int charCount)
        {
            int n = byteCount / 2;
            if (n > charCount) throw new ArgumentException("Destination buffer too small.");
            for (int i = 0; i < n; i++)
            {
                byte b0 = bytes[i * 2];
                byte b1 = bytes[i * 2 + 1];
                chars[i] = _bigEndian ? (char)((b0 << 8) | b1) : (char)(b0 | (b1 << 8));
            }
            return n;
        }

        public override int GetByteCount(char[] chars, int index, int count) => count * 2;
        public override int GetCharCount(byte[] bytes, int index, int count) => count / 2;

        public override unsafe int GetBytes(char[] chars, int charIndex, int charCount, byte[] bytes, int byteIndex)
        {
            if (charCount == 0) return 0;
            fixed (char* pc = chars)
            fixed (byte* pb = bytes)
                return GetBytes(pc + charIndex, charCount, pb + byteIndex, bytes.Length - byteIndex);
        }

        public override unsafe int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex)
        {
            if (byteCount == 0) return 0;
            fixed (byte* pb = bytes)
            fixed (char* pc = chars)
                return GetChars(pb + byteIndex, byteCount, pc + charIndex, chars.Length - charIndex);
        }
    }

    internal sealed class Latin1Encoding : Encoding
    {
        public Latin1Encoding() : base(28591) { }
        public override string WebName => "iso-8859-1";
        public override bool IsSingleByte => true;
        public override int GetMaxByteCount(int charCount) => charCount;
        public override int GetMaxCharCount(int byteCount) => byteCount;

        public override unsafe int GetByteCount(char* chars, int count) => count;
        public override unsafe int GetCharCount(byte* bytes, int count) => count;

        public override unsafe int GetBytes(char* chars, int charCount, byte* bytes, int byteCount)
        {
            if (charCount > byteCount) throw new ArgumentException("Destination buffer too small.");
            for (int i = 0; i < charCount; i++) bytes[i] = chars[i] <= 0xFF ? (byte)chars[i] : (byte)'?';
            return charCount;
        }

        public override unsafe int GetChars(byte* bytes, int byteCount, char* chars, int charCount)
        {
            if (byteCount > charCount) throw new ArgumentException("Destination buffer too small.");
            for (int i = 0; i < byteCount; i++) chars[i] = (char)bytes[i];
            return byteCount;
        }

        public override int GetByteCount(char[] chars, int index, int count) => count;
        public override int GetCharCount(byte[] bytes, int index, int count) => count;

        public override unsafe int GetBytes(char[] chars, int charIndex, int charCount, byte[] bytes, int byteIndex)
        {
            if (charCount == 0) return 0;
            fixed (char* pc = chars)
            fixed (byte* pb = bytes)
                return GetBytes(pc + charIndex, charCount, pb + byteIndex, bytes.Length - byteIndex);
        }

        public override unsafe int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex)
        {
            if (byteCount == 0) return 0;
            fixed (byte* pb = bytes)
            fixed (char* pc = chars)
                return GetChars(pb + byteIndex, byteCount, pc + charIndex, chars.Length - charIndex);
        }
    }

    /// <summary>表示 Unicode 字符的 UTF-32 编码。</summary>
    public class UTF32Encoding : Encoding
    {
        public UTF32Encoding() : base(12000) { }
        public override string WebName => "utf-32";
        public override int GetMaxByteCount(int charCount) => (charCount + 1) * 4;
        public override int GetMaxCharCount(int byteCount) => (byteCount / 4) + 1;

        public override unsafe int GetByteCount(char* chars, int count) => count * 4;
        public override unsafe int GetCharCount(byte* bytes, int count) => count / 4;

        public override unsafe int GetBytes(char* chars, int charCount, byte* bytes, int byteCount)
        {
            int needed = charCount * 4;
            if (needed > byteCount) throw new ArgumentException("Destination buffer too small.");
            for (int i = 0; i < charCount; i++)
            {
                int v = chars[i];
                bytes[i * 4] = (byte)(v & 0xFF);
                bytes[i * 4 + 1] = (byte)((v >> 8) & 0xFF);
                bytes[i * 4 + 2] = 0;
                bytes[i * 4 + 3] = 0;
            }
            return needed;
        }

        public override unsafe int GetChars(byte* bytes, int byteCount, char* chars, int charCount)
        {
            int n = byteCount / 4;
            if (n > charCount) throw new ArgumentException("Destination buffer too small.");
            for (int i = 0; i < n; i++)
                chars[i] = (char)(bytes[i * 4] | (bytes[i * 4 + 1] << 8));
            return n;
        }

        public override int GetByteCount(char[] chars, int index, int count) => count * 4;
        public override int GetCharCount(byte[] bytes, int index, int count) => count / 4;

        public override unsafe int GetBytes(char[] chars, int charIndex, int charCount, byte[] bytes, int byteIndex)
        {
            if (charCount == 0) return 0;
            fixed (char* pc = chars)
            fixed (byte* pb = bytes)
                return GetBytes(pc + charIndex, charCount, pb + byteIndex, bytes.Length - byteIndex);
        }

        public override unsafe int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex)
        {
            if (byteCount == 0) return 0;
            fixed (byte* pb = bytes)
            fixed (char* pc = chars)
                return GetChars(pb + byteIndex, byteCount, pc + charIndex, chars.Length - charIndex);
        }
    }
}
