namespace System.Text
{
    /// <summary>表示 Unicode 标量值（U+0000..U+D7FF 与 U+E000..U+10FFFF）。</summary>
    public readonly struct Rune
    {
        private readonly uint _value;

        public Rune(char ch)
        {
            if (char.IsSurrogate(ch)) throw new ArgumentOutOfRangeException("ch");
            _value = ch;
        }

        public Rune(int value)
        {
            if (value < 0 || value > 0x10FFFF || (value >= 0xD800 && value <= 0xDFFF))
                throw new ArgumentOutOfRangeException("value");
            _value = (uint)value;
        }

        public int Value => (int)_value;
        public bool IsAscii => _value <= 0x7FU;
        public bool IsBmp => _value <= 0xFFFFU;
        public string ToString() => char.ConvertFromUtf32((int)_value);
    }

    /// <summary>为字符串提供零分配 Unicode Rune 枚举器。</summary>
    public struct StringRuneEnumerator
    {
        private readonly string _str;
        private int _index;
        private Rune _current;

        internal StringRuneEnumerator(string str)
        {
            _str = str;
            _index = 0;
            _current = default;
        }

        public Rune Current => _current;
        public StringRuneEnumerator GetEnumerator() => this;

        public bool MoveNext()
        {
            if (_str == null || _index >= _str.Length) return false;
            _current = new Rune(_str[_index++]);
            return true;
        }
    }
}
