using System.Runtime.InteropServices;

namespace System.Text
{
    /// <summary>
    /// 基于操作系统代码页（Win32 kernel32.dll WideCharToMultiByte / MultiByteToWideChar，零 CRT）的字符编码实现，
    /// 支持 GBK (936)、Big5 (950)、Shift-JIS (932)、OEM-US (437)、Windows-1252 (1252) 等全部 Windows OEM/ANSI 代码页。
    /// </summary>
    internal sealed class CodePageEncoding : Encoding
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_cp_get_bytes")]
        private static extern unsafe int NativeCpGetBytes(int codePage, char* chars, int charCount, byte* bytes, int byteCap);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_cp_get_chars")]
        private static extern unsafe int NativeCpGetChars(int codePage, byte* bytes, int byteCount, char* chars, int charCap);

        public CodePageEncoding(int codePage) : base(codePage)
        {
        }

        public override string WebName
        {
            get
            {
                int cp = CodePage;
                if (cp == 936) return "gb2312";
                if (cp == 950) return "big5";
                if (cp == 932) return "shift_jis";
                if (cp == 437) return "IBM437";
                if (cp == 1252) return "windows-1252";
                if (cp == 54936) return "GB18030";
                return "cp" + cp.ToString();
            }
        }

        public override int GetMaxByteCount(int charCount)
        {
            if (charCount < 0) throw new ArgumentOutOfRangeException("charCount");
            return (charCount + 1) * 4;
        }

        public override int GetMaxCharCount(int byteCount)
        {
            if (byteCount < 0) throw new ArgumentOutOfRangeException("byteCount");
            return byteCount + 1;
        }

        public override unsafe int GetByteCount(char* chars, int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            if (count == 0 || chars == null) return 0;
            return NativeCpGetBytes(CodePage, chars, count, null, 0);
        }

        public override unsafe int GetBytes(char* chars, int charCount, byte* bytes, int byteCount)
        {
            if (charCount < 0) throw new ArgumentOutOfRangeException("charCount");
            if (byteCount < 0) throw new ArgumentOutOfRangeException("byteCount");
            if (charCount == 0 || chars == null) return 0;
            return NativeCpGetBytes(CodePage, chars, charCount, bytes, byteCount);
        }

        public override unsafe int GetCharCount(byte* bytes, int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            if (count == 0 || bytes == null) return 0;
            return NativeCpGetChars(CodePage, bytes, count, null, 0);
        }

        public override unsafe int GetChars(byte* bytes, int byteCount, char* chars, int charCount)
        {
            if (byteCount < 0) throw new ArgumentOutOfRangeException("byteCount");
            if (charCount < 0) throw new ArgumentOutOfRangeException("charCount");
            if (byteCount == 0 || bytes == null) return 0;
            return NativeCpGetChars(CodePage, bytes, byteCount, chars, charCount);
        }

        public override unsafe int GetByteCount(char[] chars, int index, int count)
        {
            if (chars == null) throw new ArgumentNullException("chars");
            if (index < 0 || count < 0 || index + count > chars.Length)
                throw new ArgumentOutOfRangeException("count");
            if (count == 0) return 0;
            fixed (char* pChars = chars)
            {
                return NativeCpGetBytes(CodePage, pChars + index, count, null, 0);
            }
        }

        public override unsafe int GetByteCount(string s)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (s.Length == 0) return 0;
            fixed (char* pChars = s)
            {
                return NativeCpGetBytes(CodePage, pChars, s.Length, null, 0);
            }
        }

        public override unsafe int GetBytes(char[] chars, int charIndex, int charCount, byte[] bytes, int byteIndex)
        {
            if (chars == null) throw new ArgumentNullException("chars");
            if (bytes == null) throw new ArgumentNullException("bytes");
            if (charIndex < 0 || charCount < 0 || charIndex + charCount > chars.Length)
                throw new ArgumentOutOfRangeException("charCount");
            if (byteIndex < 0 || byteIndex > bytes.Length)
                throw new ArgumentOutOfRangeException("byteIndex");
            if (charCount == 0) return 0;
            int cap = bytes.Length - byteIndex;
            if (cap == 0) throw new ArgumentException("Destination buffer too small.");
            fixed (char* pChars = chars)
            fixed (byte* pBytes = bytes)
            {
                return NativeCpGetBytes(CodePage, pChars + charIndex, charCount, pBytes + byteIndex, cap);
            }
        }

        public override unsafe byte[] GetBytes(string s)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (s.Length == 0) return new byte[0];
            fixed (char* pChars = s)
            {
                int req = NativeCpGetBytes(CodePage, pChars, s.Length, null, 0);
                if (req <= 0) return new byte[0];
                byte[] res = new byte[req];
                fixed (byte* pBytes = res)
                {
                    NativeCpGetBytes(CodePage, pChars, s.Length, pBytes, req);
                }
                return res;
            }
        }

        public override unsafe int GetCharCount(byte[] bytes, int index, int count)
        {
            if (bytes == null) throw new ArgumentNullException("bytes");
            if (index < 0 || count < 0 || index + count > bytes.Length)
                throw new ArgumentOutOfRangeException("count");
            if (count == 0) return 0;
            fixed (byte* pBytes = bytes)
            {
                return NativeCpGetChars(CodePage, pBytes + index, count, null, 0);
            }
        }

        public override unsafe int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex)
        {
            if (bytes == null) throw new ArgumentNullException("bytes");
            if (chars == null) throw new ArgumentNullException("chars");
            if (byteIndex < 0 || byteCount < 0 || byteIndex + byteCount > bytes.Length)
                throw new ArgumentOutOfRangeException("byteCount");
            if (charIndex < 0 || charIndex > chars.Length)
                throw new ArgumentOutOfRangeException("charIndex");
            if (byteCount == 0) return 0;
            int cap = chars.Length - charIndex;
            if (cap == 0) throw new ArgumentException("Destination buffer too small.");
            fixed (byte* pBytes = bytes)
            fixed (char* pChars = chars)
            {
                return NativeCpGetChars(CodePage, pBytes + byteIndex, byteCount, pChars + charIndex, cap);
            }
        }
    }
}
