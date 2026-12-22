using System.Collections.Generic;

namespace System
{
    /// <summary>支持对 String 进行逐字符枚举并读取其单个字符。</summary>
    public sealed class CharEnumerator : IEnumerator<char>, IDisposable
    {
        private string _str;
        private int _index;
        private char _current;

        internal CharEnumerator(string str)
        {
            _str = str;
            _index = -1;
        }

        public char Current => _current;

        public bool MoveNext()
        {
            if (_str != null && _index < _str.Length - 1)
            {
                _index++;
                _current = _str[_index];
                return true;
            }
            _index = _str != null ? _str.Length : 0;
            return false;
        }

        public void Reset()
        {
            _current = '\0';
            _index = -1;
        }

        public void Dispose()
        {
            _str = null;
        }

        public object Clone()
        {
            var copy = new CharEnumerator(_str);
            copy._index = _index;
            copy._current = _current;
            return copy;
        }
    }
}
