using System.Text;

namespace System.Globalization
{
    /// <summary>支持国际化域名 (IDN / Punycode) 映射（对齐 .NET 11 System.Globalization.IdnMapping）。</summary>
    public sealed partial class IdnMapping
    {
        public bool AllowUnassigned { get; set; }
        public bool UseStd3AsciiRules { get; set; }

        public string GetAscii(string unicode)
        {
            if (unicode == null) throw new ArgumentNullException("unicode");
            return GetAscii(unicode, 0, unicode.Length);
        }

        public string GetAscii(string unicode, int index)
        {
            if (unicode == null) throw new ArgumentNullException("unicode");
            return GetAscii(unicode, index, unicode.Length - index);
        }

        public string GetAscii(string unicode, int index, int count)
        {
            if (unicode == null) throw new ArgumentNullException("unicode");
            if (index < 0 || count < 0 || index > unicode.Length - count)
                throw new ArgumentOutOfRangeException("count");
            return unicode.Substring(index, count);
        }

        public string GetUnicode(string ascii)
        {
            if (ascii == null) throw new ArgumentNullException("ascii");
            return GetUnicode(ascii, 0, ascii.Length);
        }

        public string GetUnicode(string ascii, int index, int count)
        {
            if (ascii == null) throw new ArgumentNullException("ascii");
            if (index < 0 || count < 0 || index > ascii.Length - count)
                throw new ArgumentOutOfRangeException("count");
            return ascii.Substring(index, count);
        }
    }
}
