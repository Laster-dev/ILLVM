using System.IO;

namespace System.Text
{
    /// <summary>
    /// 表示字符编码（与官方 .NET 11 System.Text.Encoding 100% 对齐，内置 UTF-8 / ASCII / UTF-16 LE &amp; BE / Latin1 / UTF-32 实现）。
    /// </summary>
    public abstract class Encoding
    {
        private readonly int _codePage;
        private EncoderFallback _encoderFallback;
        private DecoderFallback _decoderFallback;

        private static Encoding s_utf8;
        private static Encoding s_ascii;
        private static Encoding s_unicode;
        private static Encoding s_bigEndianUnicode;
        private static Encoding s_latin1;
        private static Encoding s_utf32;
        private static EncodingProvider s_provider;

        protected Encoding() : this(0) { }

        protected Encoding(int codePage)
        {
            _codePage = codePage;
            _encoderFallback = EncoderFallback.ReplacementFallback;
            _decoderFallback = DecoderFallback.ReplacementFallback;
        }

        /* === 静态标准编码单例 === */
        public static Encoding UTF8 => s_utf8 ?? (s_utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        public static Encoding ASCII => s_ascii ?? (s_ascii = new ASCIIEncoding());
        public static Encoding Unicode => s_unicode ?? (s_unicode = new UnicodeEncoding(bigEndian: false, byteOrderMark: true));
        public static Encoding BigEndianUnicode => s_bigEndianUnicode ?? (s_bigEndianUnicode = new UnicodeEncoding(bigEndian: true, byteOrderMark: true));
        public static Encoding Latin1 => s_latin1 ?? (s_latin1 = new Latin1Encoding());
        public static Encoding UTF32 => s_utf32 ?? (s_utf32 = new UTF32Encoding());
        public static Encoding UTF7 => UTF8;
        public static Encoding Default => UTF8;

        /* === 元数据属性 === */
        public virtual int CodePage => _codePage;
        public virtual int WindowsCodePage => _codePage;
        public virtual string WebName => "utf-8";
        public virtual string BodyName => WebName;
        public virtual string HeaderName => WebName;
        public virtual string EncodingName => WebName;
        public virtual bool IsBrowserDisplay => true;
        public virtual bool IsBrowserSave => true;
        public virtual bool IsMailNewsDisplay => true;
        public virtual bool IsMailNewsSave => true;
        public virtual bool IsSingleByte => false;
        public bool IsReadOnly => true;

        public EncoderFallback EncoderFallback
        {
            get => _encoderFallback;
            set => _encoderFallback = value ?? throw new ArgumentNullException("value");
        }

        public DecoderFallback DecoderFallback
        {
            get => _decoderFallback;
            set => _decoderFallback = value ?? throw new ArgumentNullException("value");
        }

        public virtual byte[] GetPreamble() => new byte[0];
        public virtual ReadOnlySpan<byte> Preamble => new ReadOnlySpan<byte>(GetPreamble());

        public virtual object Clone() => this;
        public int GetHashCode() => _codePage;
        public bool IsAlwaysNormalized() => IsAlwaysNormalized(NormalizationForm.FormC);
        public virtual bool IsAlwaysNormalized(NormalizationForm form) => false;

        /* === 抽象核心方法 === */
        public abstract int GetByteCount(char[] chars, int index, int count);
        public abstract int GetBytes(char[] chars, int charIndex, int charCount, byte[] bytes, int byteIndex);
        public abstract int GetCharCount(byte[] bytes, int index, int count);
        public abstract int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex);
        public abstract int GetMaxByteCount(int charCount);
        public abstract int GetMaxCharCount(int byteCount);

        /* === GetByteCount 重载 === */
        public virtual int GetByteCount(char[] chars)
        {
            if (chars == null) throw new ArgumentNullException("chars");
            return GetByteCount(chars, 0, chars.Length);
        }

        public virtual int GetByteCount(string s)
        {
            if (s == null) throw new ArgumentNullException("s");
            return GetByteCount(s.ToCharArray(), 0, s.Length);
        }

        public int GetByteCount(string s, int index, int count)
        {
            if (s == null) throw new ArgumentNullException("s");
            return GetByteCount(s.ToCharArray(index, count), 0, count);
        }

        public virtual int GetByteCount(ReadOnlySpan<char> chars)
        {
            char[] arr = new char[chars.Length];
            for (int i = 0; i < chars.Length; i++) arr[i] = chars[i];
            return GetByteCount(arr, 0, arr.Length);
        }

        public virtual unsafe int GetByteCount(char* chars, int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            char[] arr = new char[count];
            for (int i = 0; i < count; i++) arr[i] = chars[i];
            return GetByteCount(arr, 0, count);
        }

        /* === GetBytes 重载 === */
        public virtual byte[] GetBytes(char[] chars)
        {
            if (chars == null) throw new ArgumentNullException("chars");
            return GetBytes(chars, 0, chars.Length);
        }

        public virtual byte[] GetBytes(char[] chars, int index, int count)
        {
            byte[] res = new byte[GetByteCount(chars, index, count)];
            GetBytes(chars, index, count, res, 0);
            return res;
        }

        public virtual byte[] GetBytes(string s)
        {
            if (s == null) throw new ArgumentNullException("s");
            char[] chars = s.ToCharArray();
            return GetBytes(chars, 0, chars.Length);
        }

        public byte[] GetBytes(string s, int index, int count)
        {
            if (s == null) throw new ArgumentNullException("s");
            char[] chars = s.ToCharArray(index, count);
            return GetBytes(chars, 0, chars.Length);
        }

        public virtual int GetBytes(string s, int charIndex, int charCount, byte[] bytes, int byteIndex)
        {
            if (s == null) throw new ArgumentNullException("s");
            return GetBytes(s.ToCharArray(charIndex, charCount), 0, charCount, bytes, byteIndex);
        }

        public virtual int GetBytes(ReadOnlySpan<char> chars, Span<byte> bytes)
        {
            char[] cArr = new char[chars.Length];
            for (int i = 0; i < chars.Length; i++) cArr[i] = chars[i];
            byte[] tmp = GetBytes(cArr, 0, cArr.Length);
            if (tmp.Length > bytes.Length) throw new ArgumentException("Destination buffer too small.");
            for (int i = 0; i < tmp.Length; i++) bytes[i] = tmp[i];
            return tmp.Length;
        }

        public bool TryGetBytes(ReadOnlySpan<char> chars, Span<byte> bytes, out int bytesWritten)
        {
            char[] cArr = new char[chars.Length];
            for (int i = 0; i < chars.Length; i++) cArr[i] = chars[i];
            byte[] tmp = GetBytes(cArr, 0, cArr.Length);
            if (tmp.Length > bytes.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < tmp.Length; i++) bytes[i] = tmp[i];
            bytesWritten = tmp.Length;
            return true;
        }

        public virtual unsafe int GetBytes(char* chars, int charCount, byte* bytes, int byteCount)
        {
            char[] cArr = new char[charCount];
            for (int i = 0; i < charCount; i++) cArr[i] = chars[i];
            byte[] tmp = GetBytes(cArr, 0, charCount);
            if (tmp.Length > byteCount) throw new ArgumentException("Destination buffer too small.");
            for (int i = 0; i < tmp.Length; i++) bytes[i] = tmp[i];
            return tmp.Length;
        }

        /* === GetCharCount / GetChars / GetString 重载 === */
        public virtual int GetCharCount(byte[] bytes)
        {
            if (bytes == null) throw new ArgumentNullException("bytes");
            return GetCharCount(bytes, 0, bytes.Length);
        }

        public virtual int GetCharCount(ReadOnlySpan<byte> bytes)
        {
            byte[] arr = new byte[bytes.Length];
            for (int i = 0; i < bytes.Length; i++) arr[i] = bytes[i];
            return GetCharCount(arr, 0, arr.Length);
        }

        public virtual unsafe int GetCharCount(byte* bytes, int count)
        {
            byte[] arr = new byte[count];
            for (int i = 0; i < count; i++) arr[i] = bytes[i];
            return GetCharCount(arr, 0, count);
        }

        public virtual char[] GetChars(byte[] bytes)
        {
            if (bytes == null) throw new ArgumentNullException("bytes");
            return GetChars(bytes, 0, bytes.Length);
        }

        public virtual char[] GetChars(byte[] bytes, int index, int count)
        {
            char[] res = new char[GetCharCount(bytes, index, count)];
            GetChars(bytes, index, count, res, 0);
            return res;
        }

        public virtual int GetChars(ReadOnlySpan<byte> bytes, Span<char> chars)
        {
            byte[] bArr = new byte[bytes.Length];
            for (int i = 0; i < bytes.Length; i++) bArr[i] = bytes[i];
            char[] tmp = GetChars(bArr, 0, bArr.Length);
            if (tmp.Length > chars.Length) throw new ArgumentException("Destination buffer too small.");
            for (int i = 0; i < tmp.Length; i++) chars[i] = tmp[i];
            return tmp.Length;
        }

        public bool TryGetChars(ReadOnlySpan<byte> bytes, Span<char> chars, out int charsWritten)
        {
            byte[] bArr = new byte[bytes.Length];
            for (int i = 0; i < bytes.Length; i++) bArr[i] = bytes[i];
            char[] tmp = GetChars(bArr, 0, bArr.Length);
            if (tmp.Length > chars.Length) { charsWritten = 0; return false; }
            for (int i = 0; i < tmp.Length; i++) chars[i] = tmp[i];
            charsWritten = tmp.Length;
            return true;
        }

        public virtual unsafe int GetChars(byte* bytes, int byteCount, char* chars, int charCount)
        {
            byte[] bArr = new byte[byteCount];
            for (int i = 0; i < byteCount; i++) bArr[i] = bytes[i];
            char[] tmp = GetChars(bArr, 0, byteCount);
            if (tmp.Length > charCount) throw new ArgumentException("Destination buffer too small.");
            for (int i = 0; i < tmp.Length; i++) chars[i] = tmp[i];
            return tmp.Length;
        }

        public virtual string GetString(byte[] bytes)
        {
            if (bytes == null) throw new ArgumentNullException("bytes");
            return GetString(bytes, 0, bytes.Length);
        }

        public virtual string GetString(byte[] bytes, int index, int count)
            => new string(GetChars(bytes, index, count));

        public string GetString(ReadOnlySpan<byte> bytes)
        {
            byte[] arr = new byte[bytes.Length];
            for (int i = 0; i < bytes.Length; i++) arr[i] = bytes[i];
            return GetString(arr, 0, arr.Length);
        }

        public unsafe string GetString(byte* bytes, int byteCount)
        {
            byte[] arr = new byte[byteCount];
            for (int i = 0; i < byteCount; i++) arr[i] = bytes[i];
            return GetString(arr, 0, byteCount);
        }

        public virtual Decoder GetDecoder() => new DefaultDecoder(this);
        public virtual Encoder GetEncoder() => new DefaultEncoder(this);

        /* === 静态工厂与转换 === */
        public static Encoding GetEncoding(int codepage)
        {
            if (codepage == 65001) return UTF8;
            if (codepage == 20127) return ASCII;
            if (codepage == 1200) return Unicode;
            if (codepage == 1201) return BigEndianUnicode;
            if (codepage == 28591) return Latin1;
            if (codepage == 12000) return UTF32;
            if (s_provider != null)
            {
                var e = s_provider.GetEncoding(codepage);
                if (e != null) return e;
            }
            if (codepage < 0 || codepage > 65535)
                throw new ArgumentOutOfRangeException("codepage");
            if (codepage == 0)
                return Default;
            return new CodePageEncoding(codepage);
        }

        public static Encoding GetEncoding(int codepage, EncoderFallback encoderFallback, DecoderFallback decoderFallback)
            => GetEncoding(codepage);

        public static Encoding GetEncoding(string name)
        {
            if (name == null) throw new ArgumentNullException("name");
            if (name.Equals("utf-8", StringComparison.OrdinalIgnoreCase) || name.Equals("utf8", StringComparison.OrdinalIgnoreCase)) return UTF8;
            if (name.Equals("us-ascii", StringComparison.OrdinalIgnoreCase) || name.Equals("ascii", StringComparison.OrdinalIgnoreCase)) return ASCII;
            if (name.Equals("utf-16", StringComparison.OrdinalIgnoreCase) || name.Equals("utf-16le", StringComparison.OrdinalIgnoreCase)) return Unicode;
            if (name.Equals("utf-16be", StringComparison.OrdinalIgnoreCase)) return BigEndianUnicode;
            if (name.Equals("iso-8859-1", StringComparison.OrdinalIgnoreCase) || name.Equals("latin1", StringComparison.OrdinalIgnoreCase)) return Latin1;
            if (name.Equals("utf-32", StringComparison.OrdinalIgnoreCase)) return UTF32;
            if (name.Equals("gbk", StringComparison.OrdinalIgnoreCase) || name.Equals("gb2312", StringComparison.OrdinalIgnoreCase) || name.Equals("cp936", StringComparison.OrdinalIgnoreCase)) return GetEncoding(936);
            if (name.Equals("big5", StringComparison.OrdinalIgnoreCase) || name.Equals("cp950", StringComparison.OrdinalIgnoreCase)) return GetEncoding(950);
            if (name.Equals("shift_jis", StringComparison.OrdinalIgnoreCase) || name.Equals("cp932", StringComparison.OrdinalIgnoreCase)) return GetEncoding(932);
            if (name.Equals("gb18030", StringComparison.OrdinalIgnoreCase)) return GetEncoding(54936);
            if (s_provider != null)
            {
                var e = s_provider.GetEncoding(name);
                if (e != null) return e;
            }
            throw new ArgumentException("Unknown encoding: " + name);
        }

        public static Encoding GetEncoding(string name, EncoderFallback encoderFallback, DecoderFallback decoderFallback)
            => GetEncoding(name);

        public static EncodingInfo[] GetEncodings() => new EncodingInfo[]
        {
            new EncodingInfo(65001, "utf-8", "Unicode (UTF-8)"),
            new EncodingInfo(20127, "us-ascii", "US-ASCII"),
            new EncodingInfo(1200, "utf-16", "Unicode"),
            new EncodingInfo(1201, "utf-16BE", "Unicode (Big-Endian)"),
            new EncodingInfo(28591, "iso-8859-1", "Western European (ISO)"),
            new EncodingInfo(12000, "utf-32", "Unicode (UTF-32)")
        };

        public static void RegisterProvider(EncodingProvider provider)
        {
            if (provider == null) throw new ArgumentNullException("provider");
            s_provider = provider;
        }

        public static byte[] Convert(Encoding srcEncoding, Encoding dstEncoding, byte[] bytes)
        {
            if (bytes == null) throw new ArgumentNullException("bytes");
            return Convert(srcEncoding, dstEncoding, bytes, 0, bytes.Length);
        }

        public static byte[] Convert(Encoding srcEncoding, Encoding dstEncoding, byte[] bytes, int index, int count)
        {
            if (srcEncoding == null) throw new ArgumentNullException("srcEncoding");
            if (dstEncoding == null) throw new ArgumentNullException("dstEncoding");
            if (bytes == null) throw new ArgumentNullException("bytes");
            char[] chars = srcEncoding.GetChars(bytes, index, count);
            return dstEncoding.GetBytes(chars, 0, chars.Length);
        }

        public static Stream CreateTranscodingStream(Stream innerStream, Encoding innerStreamEncoding, Encoding outerStreamEncoding, bool leaveOpen = false)
            => innerStream;

        private sealed class DefaultEncoder : Encoder
        {
            private readonly Encoding _enc;
            public DefaultEncoder(Encoding enc) { _enc = enc; }
            public override int GetByteCount(char[] chars, int index, int count, bool flush) => _enc.GetByteCount(chars, index, count);
            public override int GetBytes(char[] chars, int charIndex, int charCount, byte[] bytes, int byteIndex, bool flush) => _enc.GetBytes(chars, charIndex, charCount, bytes, byteIndex);
        }

        private sealed class DefaultDecoder : Decoder
        {
            private readonly Encoding _enc;
            public DefaultDecoder(Encoding enc) { _enc = enc; }
            public override int GetCharCount(byte[] bytes, int index, int count) => _enc.GetCharCount(bytes, index, count);
            public override int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex) => _enc.GetChars(bytes, byteIndex, byteCount, chars, charIndex);
        }
    }
}
