namespace System.IO
{
    /// <summary>表示可读取连续字符系列的读取器（与原版 .NET System.IO.TextReader 对齐）。</summary>
    public abstract partial class TextReader : IDisposable
    {
        public virtual void Close() => Dispose();
        public virtual void Dispose() { }

        public virtual int Peek() => -1;
        public virtual int Read() => -1;

        public virtual int Read(char[] buffer, int index, int count)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (index < 0 || count < 0 || index + count > buffer.Length)
                throw new ArgumentOutOfRangeException("count");

            int n = 0;
            while (n < count)
            {
                int ch = Read();
                if (ch == -1) break;
                buffer[index + n] = (char)ch;
                n++;
            }
            return n;
        }

        public virtual string ReadLine()
        {
            var sb = new System.Text.StringBuilder();
            while (true)
            {
                int ch = Read();
                if (ch == -1)
                    return sb.Length > 0 ? sb.ToString() : null;
                if (ch == '\r' || ch == '\n')
                {
                    if (ch == '\r' && Peek() == '\n') Read();
                    return sb.ToString();
                }
                sb.Append((char)ch);
            }
        }

        public virtual string ReadToEnd()
        {
            var sb = new System.Text.StringBuilder();
            while (true)
            {
                int ch = Read();
                if (ch == -1) break;
                sb.Append((char)ch);
            }
            return sb.ToString();
        }
    }
}
