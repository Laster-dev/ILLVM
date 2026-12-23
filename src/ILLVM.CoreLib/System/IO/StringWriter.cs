using System.Text;

namespace System.IO
{
    /// <summary>实现用于将信息写入字符串的 TextWriter（与原版 .NET System.IO.StringWriter 对齐）。</summary>
    public partial class StringWriter : TextWriter
    {
        private readonly StringBuilder _sb;

        public StringWriter() : this(new StringBuilder()) { }
        public StringWriter(IFormatProvider formatProvider) : this(new StringBuilder()) { }
        public StringWriter(StringBuilder sb) { _sb = sb ?? throw new ArgumentNullException("sb"); }
        public StringWriter(StringBuilder sb, IFormatProvider formatProvider) : this(sb) { }

        public override Encoding Encoding => Encoding.Unicode;
        public virtual StringBuilder GetStringBuilder() => _sb;

        public override void Close() => Dispose();

        public override void Write(char value) => _sb.Append(value);
        public override void Write(char[] buffer, int index, int count) => _sb.Append(buffer, index, count);
        public override void Write(string value) { if (value != null) _sb.Append(value); }
        public override void Write(ReadOnlySpan<char> buffer) => _sb.Append(buffer);
        public override void Write(StringBuilder value) { if (value != null) _sb.Append(value); }
        public override void WriteLine(ReadOnlySpan<char> buffer) { _sb.Append(buffer); _sb.Append(CoreNewLine); }
        public override void WriteLine(StringBuilder value) { if (value != null) _sb.Append(value); _sb.Append(CoreNewLine); }

        public override string ToString() => _sb.ToString();
    }
}
