namespace System.IO
{
    /// <summary>实现从字符串进行读取的 TextReader（与原版 .NET System.IO.StringReader 对齐）。</summary>
    public partial class StringReader : TextReader
    {
        private string _s;
        private int _pos;
        private int _length;

        public StringReader(string s)
        {
            if (s == null) throw new ArgumentNullException("s");
            _s = s;
            _pos = 0;
            _length = s.Length;
        }

        public override void Close() => Dispose();

        public override void Dispose()
        {
            _s = null;
            _pos = 0;
            _length = 0;
        }

        public override int Peek() => (_s == null || _pos >= _length) ? -1 : _s[_pos];

        public override int Read() => (_s == null || _pos >= _length) ? -1 : _s[_pos++];

        public override int Read(char[] buffer, int index, int count)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (index < 0 || count < 0 || index + count > buffer.Length) throw new ArgumentOutOfRangeException("count");
            if (_s == null) return 0;
            int n = _length - _pos;
            if (n > count) n = count;
            for (int i = 0; i < n; i++) buffer[index + i] = _s[_pos + i];
            _pos += n;
            return n;
        }

        public override int Read(Span<char> buffer)
        {
            if (_s == null) return 0;
            int n = _length - _pos;
            if (n > buffer.Length) n = buffer.Length;
            for (int i = 0; i < n; i++) buffer[i] = _s[_pos + i];
            _pos += n;
            return n;
        }

        public override int ReadBlock(Span<char> buffer) => Read(buffer);

        public override string ReadToEnd()
        {
            if (_s == null || _pos >= _length) return "";
            string res = _pos == 0 ? _s : _s.Substring(_pos, _length - _pos);
            _pos = _length;
            return res;
        }

        public override string ReadLine()
        {
            if (_s == null || _pos >= _length) return null;
            int i = _pos;
            while (i < _length)
            {
                char ch = _s[i];
                if (ch == '\r' || ch == '\n')
                {
                    string res = _s.Substring(_pos, i - _pos);
                    _pos = i + 1;
                    if (ch == '\r' && _pos < _length && _s[_pos] == '\n') _pos++;
                    return res;
                }
                i++;
            }
            string tail = _s.Substring(_pos, _length - _pos);
            _pos = _length;
            return tail;
        }
    }
}
