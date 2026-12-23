using System.IO;
using System.Text;

namespace System.Net
{
    /// <summary>提供 HTML 与 URL 编解码工具方法（对齐 .NET 11 System.Net.WebUtility）。</summary>
    public static class WebUtility
    {
        private static bool IsUrlSafe(byte b)
        {
            if ((b >= (byte)'A' && b <= (byte)'Z') || (b >= (byte)'a' && b <= (byte)'z') || (b >= (byte)'0' && b <= (byte)'9'))
                return true;
            return b == (byte)'-' || b == (byte)'_' || b == (byte)'.' || b == (byte)'!' || b == (byte)'*' || b == (byte)'(' || b == (byte)')';
        }

        private static void AppendHex(StringBuilder sb, byte b)
        {
            const string hex = "0123456789ABCDEF";
            sb.Append('%');
            sb.Append(hex[(b >> 4) & 0xF]);
            sb.Append(hex[b & 0xF]);
        }

        private static bool HexValue(char c, out int value)
        {
            if (c >= '0' && c <= '9') { value = c - '0'; return true; }
            if (c >= 'a' && c <= 'f') { value = c - 'a' + 10; return true; }
            if (c >= 'A' && c <= 'F') { value = c - 'A' + 10; return true; }
            value = 0;
            return false;
        }

        private static bool IsHexByte(char c) => HexValue(c, out _);

        public static string HtmlEncode(string value)
        {
            if (value == null) return null;
            StringBuilder sb = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c == '&') sb.Append("&amp;");
                else if (c == '<') sb.Append("&lt;");
                else if (c == '>') sb.Append("&gt;");
                else if (c == '"') sb.Append("&quot;");
                else if (c == '\'') sb.Append("&#39;");
                else if (c > 159)
                {
                    sb.Append("&#");
                    sb.Append((int)c);
                    sb.Append(';');
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        public static void HtmlEncode(string value, TextWriter output)
        {
            if (output == null) throw new ArgumentNullException("output");
            if (value == null) return;
            output.Write(HtmlEncode(value));
        }

        private static bool TryDecodeEntity(string value, int start, out int consumed, out string decoded)
        {
            consumed = 0;
            decoded = null;
            int end = value.IndexOf(';', start + 1);
            if (end < 0 || end - start > 12) return false;
            string body = value.Substring(start + 1, end - start - 1);
            if (body == "amp") { decoded = "&"; consumed = end - start + 1; return true; }
            if (body == "lt") { decoded = "<"; consumed = end - start + 1; return true; }
            if (body == "gt") { decoded = ">"; consumed = end - start + 1; return true; }
            if (body == "quot") { decoded = "\""; consumed = end - start + 1; return true; }
            if (body == "nbsp") { decoded = "\u00A0"; consumed = end - start + 1; return true; }
            if (body.Length >= 2 && body[0] == '#')
            {
                int code = 0;
                if (body[1] == 'x' || body[1] == 'X')
                {
                    if (body.Length < 3) return false;
                    for (int i = 2; i < body.Length; i++)
                    {
                        if (!HexValue(body[i], out int hv)) return false;
                        code = code * 16 + hv;
                        if (code > 0x10FFFF) return false;
                    }
                }
                else
                {
                    for (int i = 1; i < body.Length; i++)
                    {
                        char d = body[i];
                        if (d < '0' || d > '9') return false;
                        code = code * 10 + (d - '0');
                        if (code > 0x10FFFF) return false;
                    }
                }
                if (code < 0 || code > 0x10FFFF || (code >= 0xD800 && code <= 0xDFFF)) return false;
                if (code <= 0xFFFF)
                {
                    decoded = new string((char)code, 1);
                }
                else
                {
                    int v = code - 0x10000;
                    char[] pair = new char[] { (char)(0xD800 + (v >> 10)), (char)(0xDC00 + (v & 0x3FF)) };
                    decoded = new string(pair);
                }
                consumed = end - start + 1;
                return true;
            }
            return false;
        }

        public static string HtmlDecode(string value)
        {
            if (value == null) return null;
            if (value.IndexOf('&') < 0) return value;
            StringBuilder sb = new StringBuilder(value.Length);
            int i = 0;
            while (i < value.Length)
            {
                char c = value[i];
                if (c == '&' && TryDecodeEntity(value, i, out int consumed, out string decoded))
                {
                    sb.Append(decoded);
                    i += consumed;
                }
                else
                {
                    sb.Append(c);
                    i++;
                }
            }
            return sb.ToString();
        }

        public static void HtmlDecode(string value, TextWriter output)
        {
            if (output == null) throw new ArgumentNullException("output");
            if (value == null) return;
            output.Write(HtmlDecode(value));
        }

        public static string UrlEncode(string value)
        {
            if (value == null) return null;
            byte[] bytes = Encoding.UTF8.GetBytes(value);
            StringBuilder sb = new StringBuilder(bytes.Length);
            for (int i = 0; i < bytes.Length; i++)
            {
                byte b = bytes[i];
                if (b == (byte)' ') sb.Append('+');
                else if (IsUrlSafe(b)) sb.Append((char)b);
                else AppendHex(sb, b);
            }
            return sb.ToString();
        }

        public static string UrlDecode(string value)
        {
            if (value == null) return null;
            byte[] bytes = new byte[value.Length * 4 + 4];
            int count = 0;
            int i = 0;
            while (i < value.Length)
            {
                char c = value[i];
                if (c == '+') { bytes[count++] = (byte)' '; i++; }
                else if (c == '%' && i + 2 < value.Length && IsHexByte(value[i + 1]) && IsHexByte(value[i + 2]))
                {
                    HexValue(value[i + 1], out int hi);
                    HexValue(value[i + 2], out int lo);
                    bytes[count++] = (byte)((hi << 4) | lo);
                    i += 3;
                }
                else if (c <= 0x7F) { bytes[count++] = (byte)c; i++; }
                else if (c < 0x800)
                {
                    bytes[count++] = (byte)(0xC0 | (c >> 6));
                    bytes[count++] = (byte)(0x80 | (c & 0x3F));
                    i++;
                }
                else
                {
                    bytes[count++] = (byte)(0xE0 | (c >> 12));
                    bytes[count++] = (byte)(0x80 | ((c >> 6) & 0x3F));
                    bytes[count++] = (byte)(0x80 | (c & 0x3F));
                    i++;
                }
            }
            return Encoding.UTF8.GetString(bytes, 0, count);
        }

        public static byte[] UrlEncodeToBytes(byte[] bytes, int offset, int count)
        {
            if (bytes == null) throw new ArgumentNullException("bytes");
            if (offset < 0) throw new ArgumentOutOfRangeException("offset");
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            if (offset > bytes.Length - count) throw new ArgumentOutOfRangeException("offset");
            byte[] tmp = new byte[count * 3];
            int len = 0;
            for (int i = 0; i < count; i++)
            {
                byte b = bytes[offset + i];
                if (b == (byte)' ') tmp[len++] = (byte)'+';
                else if (IsUrlSafe(b)) tmp[len++] = b;
                else
                {
                    const string hex = "0123456789ABCDEF";
                    tmp[len++] = (byte)'%';
                    tmp[len++] = (byte)hex[(b >> 4) & 0xF];
                    tmp[len++] = (byte)hex[b & 0xF];
                }
            }
            byte[] result = new byte[len];
            for (int i = 0; i < len; i++) result[i] = tmp[i];
            return result;
        }

        public static byte[] UrlDecodeToBytes(byte[] bytes, int offset, int count)
        {
            if (bytes == null) throw new ArgumentNullException("bytes");
            if (offset < 0) throw new ArgumentOutOfRangeException("offset");
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            if (offset > bytes.Length - count) throw new ArgumentOutOfRangeException("offset");
            byte[] tmp = new byte[count];
            int len = 0;
            int i = 0;
            while (i < count)
            {
                byte b = bytes[offset + i];
                if (b == (byte)'+') { tmp[len++] = (byte)' '; i++; }
                else if (b == (byte)'%' && i + 2 < count)
                {
                    byte h1 = bytes[offset + i + 1];
                    byte h2 = bytes[offset + i + 2];
                    int hi, lo;
                    if (HexValue((char)h1, out hi) && HexValue((char)h2, out lo))
                    {
                        tmp[len++] = (byte)((hi << 4) | lo);
                        i += 3;
                    }
                    else { tmp[len++] = b; i++; }
                }
                else { tmp[len++] = b; i++; }
            }
            byte[] result = new byte[len];
            for (int i2 = 0; i2 < len; i2++) result[i2] = tmp[i2];
            return result;
        }
    }
}
