using System.IO;

namespace System.Text.Encodings.Web
{
    /// <summary>
    /// Web 文本编码器抽象基类（对齐 .NET 11 System.Text.Encodings.Web.TextEncoder，
    /// 零 GC、零装箱、零反射、全 ARC 托管）。
    /// </summary>
    public abstract class TextEncoder
    {
        protected const string UpperHexDigits = "0123456789ABCDEF";

        protected TextEncoder() { }

        /// <summary>获取每个输入字符在编码后可能产生的最大输出字符数。</summary>
        public abstract int MaxOutputCharactersPerInputCharacter { get; }

        /// <summary>确定指定的 Unicode 标量值是否需要编码。</summary>
        public abstract bool WillEncode(int unicodeScalar);

        /// <summary>对字符串进行编码；若无需编码则零分配直接返回原字符串。</summary>
        public virtual string Encode(string value)
        {
            if (value == null) throw new ArgumentNullException("value");
            if (value.Length == 0) return string.Empty;

            int firstIndex = FindFirstCharacterToEncode(value, 0, value.Length);
            if (firstIndex < 0)
                return value;

            StringBuilder sb = new StringBuilder(value.Length + 16);
            if (firstIndex > 0)
                sb.Append(value, 0, firstIndex);

            EncodeCore(value, firstIndex, value.Length, sb);
            return sb.ToString();
        }

        /// <summary>将字符串编码并写入指定的 <see cref="TextWriter"/>。</summary>
        public virtual void Encode(TextWriter output, string value)
        {
            if (output == null) throw new ArgumentNullException("output");
            if (value == null) throw new ArgumentNullException("value");
            Encode(output, value, 0, value.Length);
        }

        /// <summary>将字符串子区间编码并写入指定的 <see cref="TextWriter"/>。</summary>
        public virtual void Encode(TextWriter output, string value, int startIndex, int characterCount)
        {
            if (output == null) throw new ArgumentNullException("output");
            if (value == null) throw new ArgumentNullException("value");
            if (startIndex < 0 || startIndex > value.Length)
                throw new ArgumentOutOfRangeException("startIndex");
            if (characterCount < 0 || startIndex + characterCount > value.Length)
                throw new ArgumentOutOfRangeException("characterCount");
            if (characterCount == 0)
                return;

            int end = startIndex + characterCount;
            int firstIndex = FindFirstCharacterToEncode(value, startIndex, end);
            if (firstIndex < 0)
            {
                if (startIndex == 0 && characterCount == value.Length)
                    output.Write(value);
                else
                {
                    for (int i = startIndex; i < end; i++)
                        output.Write(value[i]);
                }
                return;
            }

            for (int i = startIndex; i < firstIndex; i++)
                output.Write(value[i]);

            EncodeCore(value, firstIndex, end, output);
        }

        /// <summary>将字符数组子区间编码并写入指定的 <see cref="TextWriter"/>。</summary>
        public virtual void Encode(TextWriter output, char[] value, int startIndex, int characterCount)
        {
            if (output == null) throw new ArgumentNullException("output");
            if (value == null) throw new ArgumentNullException("value");
            if (startIndex < 0 || startIndex > value.Length)
                throw new ArgumentOutOfRangeException("startIndex");
            if (characterCount < 0 || startIndex + characterCount > value.Length)
                throw new ArgumentOutOfRangeException("characterCount");
            if (characterCount == 0)
                return;

            int end = startIndex + characterCount;
            int i = startIndex;
            while (i < end)
            {
                char c = value[i];
                if (char.IsHighSurrogate(c) && i + 1 < end && char.IsLowSurrogate(value[i + 1]))
                {
                    int scalar = char.ConvertToUtf32(c, value[i + 1]);
                    if (WillEncode(scalar))
                        WriteEncodedScalar(output, scalar);
                    else
                    {
                        output.Write(c);
                        output.Write(value[i + 1]);
                    }
                    i += 2;
                }
                else if (char.IsSurrogate(c))
                {
                    WriteEncodedScalar(output, 0xFFFD);
                    i++;
                }
                else
                {
                    if (WillEncode(c))
                        WriteEncodedScalar(output, c);
                    else
                        output.Write(c);
                    i++;
                }
            }
        }

        private int FindFirstCharacterToEncode(string value, int startIndex, int end)
        {
            int i = startIndex;
            while (i < end)
            {
                char c = value[i];
                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 < end && char.IsLowSurrogate(value[i + 1]))
                    {
                        int scalar = char.ConvertToUtf32(c, value[i + 1]);
                        if (WillEncode(scalar))
                            return i;
                        i += 2;
                        continue;
                    }
                    // Unpaired high surrogate requires replacement encoding
                    return i;
                }
                if (char.IsLowSurrogate(c))
                    return i;
                if (WillEncode(c))
                    return i;
                i++;
            }
            return -1;
        }

        private void EncodeCore(string value, int startIndex, int end, StringBuilder sb)
        {
            int i = startIndex;
            while (i < end)
            {
                char c = value[i];
                if (char.IsHighSurrogate(c) && i + 1 < end && char.IsLowSurrogate(value[i + 1]))
                {
                    int scalar = char.ConvertToUtf32(c, value[i + 1]);
                    if (WillEncode(scalar))
                        AppendEncodedScalar(sb, scalar);
                    else
                    {
                        sb.Append(c);
                        sb.Append(value[i + 1]);
                    }
                    i += 2;
                }
                else if (char.IsSurrogate(c))
                {
                    AppendEncodedScalar(sb, 0xFFFD);
                    i++;
                }
                else
                {
                    if (WillEncode(c))
                        AppendEncodedScalar(sb, c);
                    else
                        sb.Append(c);
                    i++;
                }
            }
        }

        private void EncodeCore(string value, int startIndex, int end, TextWriter output)
        {
            int i = startIndex;
            while (i < end)
            {
                char c = value[i];
                if (char.IsHighSurrogate(c) && i + 1 < end && char.IsLowSurrogate(value[i + 1]))
                {
                    int scalar = char.ConvertToUtf32(c, value[i + 1]);
                    if (WillEncode(scalar))
                        WriteEncodedScalar(output, scalar);
                    else
                    {
                        output.Write(c);
                        output.Write(value[i + 1]);
                    }
                    i += 2;
                }
                else if (char.IsSurrogate(c))
                {
                    WriteEncodedScalar(output, 0xFFFD);
                    i++;
                }
                else
                {
                    if (WillEncode(c))
                        WriteEncodedScalar(output, c);
                    else
                        output.Write(c);
                    i++;
                }
            }
        }

        /// <summary>将单个 Unicode 标量编码后追加到 <see cref="StringBuilder"/>。</summary>
        protected abstract void AppendEncodedScalar(StringBuilder sb, int unicodeScalar);

        /// <summary>将单个 Unicode 标量编码后写入 <see cref="TextWriter"/>。</summary>
        protected abstract void WriteEncodedScalar(TextWriter output, int unicodeScalar);
    }

    /// <summary>
    /// HTML 文本编码器（对齐 .NET 11 System.Text.Encodings.Web.HtmlEncoder）。
    /// 转义 &amp;、&lt;、&gt;、&quot;、&#x27; 及控制字符。
    /// </summary>
    public abstract class HtmlEncoder : TextEncoder
    {
        protected HtmlEncoder() { }

        /// <summary>获取默认的 <see cref="HtmlEncoder"/> 单例。</summary>
        public static HtmlEncoder Default => DefaultHtmlEncoder.Singleton;

        /// <summary>创建默认的 <see cref="HtmlEncoder"/> 实例。</summary>
        public static HtmlEncoder Create() => DefaultHtmlEncoder.Singleton;

        private sealed class DefaultHtmlEncoder : HtmlEncoder
        {
            public static readonly DefaultHtmlEncoder Singleton = new DefaultHtmlEncoder();

            private DefaultHtmlEncoder() { }

            public override int MaxOutputCharactersPerInputCharacter => 10;

            public override bool WillEncode(int unicodeScalar)
            {
                if (unicodeScalar <= 0x1F || (unicodeScalar >= 0x7F && unicodeScalar <= 0x9F))
                    return true;

                switch (unicodeScalar)
                {
                    case '&':
                    case '<':
                    case '>':
                    case '"':
                    case '\'':
                        return true;
                    default:
                        return false;
                }
            }

            protected override void AppendEncodedScalar(StringBuilder sb, int unicodeScalar)
            {
                switch (unicodeScalar)
                {
                    case '&': sb.Append("&amp;"); return;
                    case '<': sb.Append("&lt;"); return;
                    case '>': sb.Append("&gt;"); return;
                    case '"': sb.Append("&quot;"); return;
                    case '\'': sb.Append("&#x27;"); return;
                }

                sb.Append("&#x");
                AppendHexMinimal(sb, unicodeScalar);
                sb.Append(';');
            }

            protected override void WriteEncodedScalar(TextWriter output, int unicodeScalar)
            {
                switch (unicodeScalar)
                {
                    case '&': output.Write("&amp;"); return;
                    case '<': output.Write("&lt;"); return;
                    case '>': output.Write("&gt;"); return;
                    case '"': output.Write("&quot;"); return;
                    case '\'': output.Write("&#x27;"); return;
                }

                output.Write("&#x");
                WriteHexMinimal(output, unicodeScalar);
                output.Write(';');
            }

            private static void AppendHexMinimal(StringBuilder sb, int value)
            {
                if (value == 0)
                {
                    sb.Append('0');
                    return;
                }

                int shift = 28;
                while (shift > 0 && ((value >> shift) & 0xF) == 0)
                    shift -= 4;

                while (shift >= 0)
                {
                    sb.Append(UpperHexDigits[(value >> shift) & 0xF]);
                    shift -= 4;
                }
            }

            private static void WriteHexMinimal(TextWriter output, int value)
            {
                if (value == 0)
                {
                    output.Write('0');
                    return;
                }

                int shift = 28;
                while (shift > 0 && ((value >> shift) & 0xF) == 0)
                    shift -= 4;

                while (shift >= 0)
                {
                    output.Write(UpperHexDigits[(value >> shift) & 0xF]);
                    shift -= 4;
                }
            }
        }
    }

    /// <summary>
    /// URL 百分号编码器（对齐 .NET 11 System.Text.Encodings.Web.UrlEncoder）。
    /// 按 RFC 3986 对非保留字符（A-Z, a-z, 0-9, -, _, ., ~ 之外）的 UTF-8 字节进行百分号编码。
    /// </summary>
    public abstract class UrlEncoder : TextEncoder
    {
        protected UrlEncoder() { }

        /// <summary>获取默认的 <see cref="UrlEncoder"/> 单例。</summary>
        public static UrlEncoder Default => DefaultUrlEncoder.Singleton;

        /// <summary>创建默认的 <see cref="UrlEncoder"/> 实例。</summary>
        public static UrlEncoder Create() => DefaultUrlEncoder.Singleton;

        private sealed class DefaultUrlEncoder : UrlEncoder
        {
            public static readonly DefaultUrlEncoder Singleton = new DefaultUrlEncoder();

            private DefaultUrlEncoder() { }

            public override int MaxOutputCharactersPerInputCharacter => 9;

            public override bool WillEncode(int unicodeScalar)
            {
                if ((unicodeScalar >= 'A' && unicodeScalar <= 'Z') ||
                    (unicodeScalar >= 'a' && unicodeScalar <= 'z') ||
                    (unicodeScalar >= '0' && unicodeScalar <= '9') ||
                    unicodeScalar == '-' ||
                    unicodeScalar == '_' ||
                    unicodeScalar == '.' ||
                    unicodeScalar == '~')
                {
                    return false;
                }
                return true;
            }

            protected override void AppendEncodedScalar(StringBuilder sb, int unicodeScalar)
            {
                if (unicodeScalar < 0x80)
                {
                    AppendPercentEncodedByte(sb, unicodeScalar);
                }
                else if (unicodeScalar < 0x800)
                {
                    AppendPercentEncodedByte(sb, 0xC0 | (unicodeScalar >> 6));
                    AppendPercentEncodedByte(sb, 0x80 | (unicodeScalar & 0x3F));
                }
                else if (unicodeScalar <= 0xFFFF)
                {
                    AppendPercentEncodedByte(sb, 0xE0 | (unicodeScalar >> 12));
                    AppendPercentEncodedByte(sb, 0x80 | ((unicodeScalar >> 6) & 0x3F));
                    AppendPercentEncodedByte(sb, 0x80 | (unicodeScalar & 0x3F));
                }
                else
                {
                    AppendPercentEncodedByte(sb, 0xF0 | (unicodeScalar >> 18));
                    AppendPercentEncodedByte(sb, 0x80 | ((unicodeScalar >> 12) & 0x3F));
                    AppendPercentEncodedByte(sb, 0x80 | ((unicodeScalar >> 6) & 0x3F));
                    AppendPercentEncodedByte(sb, 0x80 | (unicodeScalar & 0x3F));
                }
            }

            protected override void WriteEncodedScalar(TextWriter output, int unicodeScalar)
            {
                if (unicodeScalar < 0x80)
                {
                    WritePercentEncodedByte(output, unicodeScalar);
                }
                else if (unicodeScalar < 0x800)
                {
                    WritePercentEncodedByte(output, 0xC0 | (unicodeScalar >> 6));
                    WritePercentEncodedByte(output, 0x80 | (unicodeScalar & 0x3F));
                }
                else if (unicodeScalar <= 0xFFFF)
                {
                    WritePercentEncodedByte(output, 0xE0 | (unicodeScalar >> 12));
                    WritePercentEncodedByte(output, 0x80 | ((unicodeScalar >> 6) & 0x3F));
                    WritePercentEncodedByte(output, 0x80 | (unicodeScalar & 0x3F));
                }
                else
                {
                    WritePercentEncodedByte(output, 0xF0 | (unicodeScalar >> 18));
                    WritePercentEncodedByte(output, 0x80 | ((unicodeScalar >> 12) & 0x3F));
                    WritePercentEncodedByte(output, 0x80 | ((unicodeScalar >> 6) & 0x3F));
                    WritePercentEncodedByte(output, 0x80 | (unicodeScalar & 0x3F));
                }
            }

            private static void AppendPercentEncodedByte(StringBuilder sb, int b)
            {
                sb.Append('%');
                sb.Append(UpperHexDigits[(b >> 4) & 0xF]);
                sb.Append(UpperHexDigits[b & 0xF]);
            }

            private static void WritePercentEncodedByte(TextWriter output, int b)
            {
                output.Write('%');
                output.Write(UpperHexDigits[(b >> 4) & 0xF]);
                output.Write(UpperHexDigits[b & 0xF]);
            }
        }
    }

    /// <summary>
    /// JavaScript / JSON 文本编码器（对齐 .NET 11 System.Text.Encodings.Web.JavaScriptEncoder）。
    /// </summary>
    public abstract class JavaScriptEncoder : TextEncoder
    {
        protected JavaScriptEncoder() { }

        /// <summary>获取默认的 HTML 安全 <see cref="JavaScriptEncoder"/> 单例（额外转义 &lt;、&gt;、&amp;、'、+ 为 \uXXXX）。</summary>
        public static JavaScriptEncoder Default => DefaultJavaScriptEncoder.DefaultSingleton;

        /// <summary>获取宽松 JSON 转义的 <see cref="JavaScriptEncoder"/> 单例（仅转义引号、反斜杠与控制字符）。</summary>
        public static JavaScriptEncoder UnsafeRelaxedJsonEscaping => DefaultJavaScriptEncoder.RelaxedSingleton;

        /// <summary>创建默认的 <see cref="JavaScriptEncoder"/> 实例。</summary>
        public static JavaScriptEncoder Create() => DefaultJavaScriptEncoder.DefaultSingleton;

        private sealed class DefaultJavaScriptEncoder : JavaScriptEncoder
        {
            public static readonly DefaultJavaScriptEncoder DefaultSingleton = new DefaultJavaScriptEncoder(escapeHtmlSensitive: true);
            public static readonly DefaultJavaScriptEncoder RelaxedSingleton = new DefaultJavaScriptEncoder(escapeHtmlSensitive: false);

            private readonly bool _escapeHtmlSensitive;

            private DefaultJavaScriptEncoder(bool escapeHtmlSensitive)
            {
                _escapeHtmlSensitive = escapeHtmlSensitive;
            }

            public override int MaxOutputCharactersPerInputCharacter => 12;

            public override bool WillEncode(int unicodeScalar)
            {
                if (unicodeScalar <= 0x1F || (unicodeScalar >= 0x7F && unicodeScalar <= 0x9F))
                    return true;

                if (unicodeScalar == '"' || unicodeScalar == '\\')
                    return true;

                if (_escapeHtmlSensitive)
                {
                    switch (unicodeScalar)
                    {
                        case '<':
                        case '>':
                        case '&':
                        case '\'':
                        case '+':
                        case 0x2028:
                        case 0x2029:
                            return true;
                    }
                }

                return false;
            }

            protected override void AppendEncodedScalar(StringBuilder sb, int unicodeScalar)
            {
                switch (unicodeScalar)
                {
                    case '"':
                        if (_escapeHtmlSensitive) sb.Append("\\u0022");
                        else sb.Append("\\\"");
                        return;
                    case '\\': sb.Append("\\\\"); return;
                    case '\b': sb.Append("\\b"); return;
                    case '\t': sb.Append("\\t"); return;
                    case '\n': sb.Append("\\n"); return;
                    case '\f': sb.Append("\\f"); return;
                    case '\r': sb.Append("\\r"); return;
                }

                if (unicodeScalar <= 0xFFFF)
                {
                    AppendUnicodeEscape(sb, unicodeScalar);
                }
                else
                {
                    int adjusted = unicodeScalar - 0x10000;
                    int high = 0xD800 + (adjusted >> 10);
                    int low = 0xDC00 + (adjusted & 0x3FF);
                    AppendUnicodeEscape(sb, high);
                    AppendUnicodeEscape(sb, low);
                }
            }

            protected override void WriteEncodedScalar(TextWriter output, int unicodeScalar)
            {
                switch (unicodeScalar)
                {
                    case '"':
                        if (_escapeHtmlSensitive) output.Write("\\u0022");
                        else output.Write("\\\"");
                        return;
                    case '\\': output.Write("\\\\"); return;
                    case '\b': output.Write("\\b"); return;
                    case '\t': output.Write("\\t"); return;
                    case '\n': output.Write("\\n"); return;
                    case '\f': output.Write("\\f"); return;
                    case '\r': output.Write("\\r"); return;
                }

                if (unicodeScalar <= 0xFFFF)
                {
                    WriteUnicodeEscape(output, unicodeScalar);
                }
                else
                {
                    int adjusted = unicodeScalar - 0x10000;
                    int high = 0xD800 + (adjusted >> 10);
                    int low = 0xDC00 + (adjusted & 0x3FF);
                    WriteUnicodeEscape(output, high);
                    WriteUnicodeEscape(output, low);
                }
            }

            private static void AppendUnicodeEscape(StringBuilder sb, int value)
            {
                sb.Append("\\u");
                sb.Append(UpperHexDigits[(value >> 12) & 0xF]);
                sb.Append(UpperHexDigits[(value >> 8) & 0xF]);
                sb.Append(UpperHexDigits[(value >> 4) & 0xF]);
                sb.Append(UpperHexDigits[value & 0xF]);
            }

            private static void WriteUnicodeEscape(TextWriter output, int value)
            {
                output.Write("\\u");
                output.Write(UpperHexDigits[(value >> 12) & 0xF]);
                output.Write(UpperHexDigits[(value >> 8) & 0xF]);
                output.Write(UpperHexDigits[(value >> 4) & 0xF]);
                output.Write(UpperHexDigits[value & 0xF]);
            }
        }
    }
}
