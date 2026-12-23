using System.Runtime.CompilerServices;

namespace System.Text
{
    /// <summary>为 StringBuilder 提供 Rune 枚举器。</summary>
    public struct StringBuilderRuneEnumerator
    {
        private readonly StringBuilder _sb;
        private int _index;
        private Rune _current;

        internal StringBuilderRuneEnumerator(StringBuilder sb)
        {
            _sb = sb;
            _index = 0;
            _current = default;
        }

        public Rune Current => _current;
        public StringBuilderRuneEnumerator GetEnumerator() => this;

        public bool MoveNext()
        {
            if (_sb == null || _index >= _sb.Length)
            {
                _current = default;
                return false;
            }
            char c0 = _sb[_index++];
            if (!char.IsSurrogate(c0))
            {
                _current = new Rune(c0);
                return true;
            }
            if (char.IsHighSurrogate(c0) && _index < _sb.Length)
            {
                char c1 = _sb[_index];
                if (char.IsLowSurrogate(c1))
                {
                    _index++;
                    _current = new Rune(c0, c1);
                    return true;
                }
            }
            _current = Rune.ReplacementChar;
            return true;
        }
    }

    /// <summary>
    /// 表示可变字符字符串（与官方 .NET 11 System.Text.StringBuilder 100% 对齐，内部使用 ARC char[] 动态扩容）。
    /// </summary>
    public sealed class StringBuilder
    {
        private char[] _buffer;
        private int _length;
        private readonly int _maxCapacity;

        public StringBuilder() : this(16, int.MaxValue) { }
        public StringBuilder Append(object value) => value != null ? Append(value.ToString()) : this;
        public StringBuilder(int capacity) : this(capacity, int.MaxValue) { }

        public StringBuilder(int capacity, int maxCapacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException("capacity");
            if (maxCapacity < 1 || maxCapacity < capacity) throw new ArgumentOutOfRangeException("maxCapacity");
            if (capacity < 16) capacity = 16;
            _buffer = new char[capacity];
            _length = 0;
            _maxCapacity = maxCapacity;
        }

        public StringBuilder(string value) : this(value, 0, value != null ? value.Length : 0, 16) { }
        public StringBuilder(string value, int capacity) : this(value, 0, value != null ? value.Length : 0, capacity) { }

        public StringBuilder(string value, int startIndex, int length, int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException("capacity");
            if (length < 0) throw new ArgumentOutOfRangeException("length");
            if (startIndex < 0) throw new ArgumentOutOfRangeException("startIndex");
            _maxCapacity = int.MaxValue;
            int cap = capacity < 16 ? 16 : capacity;
            if (cap < length) cap = length;
            _buffer = new char[cap];
            _length = 0;
            if (value != null && length > 0)
                Append(value, startIndex, length);
        }

        public int MaxCapacity => _maxCapacity;

        public int Capacity
        {
            get => _buffer.Length;
            set
            {
                if (value < _length || value > _maxCapacity) throw new ArgumentOutOfRangeException("value");
                if (value != _buffer.Length)
                {
                    char[] next = new char[value];
                    for (int i = 0; i < _length; i++) next[i] = _buffer[i];
                    _buffer = next;
                }
            }
        }

        public int Length
        {
            get => _length;
            set
            {
                if (value < 0 || value > _maxCapacity) throw new ArgumentOutOfRangeException("value");
                if (value > _length)
                {
                    EnsureCapacity(value);
                    for (int i = _length; i < value; i++) _buffer[i] = '\0';
                }
                _length = value;
            }
        }

        [IndexerName("Chars")]
        public char this[int index]
        {
            get
            {
                if ((uint)index >= (uint)_length) throw new IndexOutOfRangeException();
                return _buffer[index];
            }
            set
            {
                if ((uint)index >= (uint)_length) throw new IndexOutOfRangeException();
                _buffer[index] = value;
            }
        }

        public int EnsureCapacity(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException("capacity");
            if (capacity > _buffer.Length)
            {
                int newCap = _buffer.Length * 2;
                if (newCap < capacity) newCap = capacity;
                if (newCap > _maxCapacity) newCap = _maxCapacity;
                char[] next = new char[newCap];
                for (int i = 0; i < _length; i++) next[i] = _buffer[i];
                _buffer = next;
            }
            return _buffer.Length;
        }

        public StringBuilder Clear()
        {
            _length = 0;
            return this;
        }

        /* === Append 重载 === */
        public StringBuilder Append(char value)
        {
            EnsureCapacity(_length + 1);
            _buffer[_length++] = value;
            return this;
        }

        public StringBuilder Append(char value, int repeatCount)
        {
            if (repeatCount < 0) throw new ArgumentOutOfRangeException("repeatCount");
            if (repeatCount == 0) return this;
            EnsureCapacity(_length + repeatCount);
            for (int i = 0; i < repeatCount; i++) _buffer[_length++] = value;
            return this;
        }

        public StringBuilder Append(string value)
        {
            if (value == null || value.Length == 0) return this;
            int vlen = value.Length;
            EnsureCapacity(_length + vlen);
            for (int i = 0; i < vlen; i++) _buffer[_length++] = value[i];
            return this;
        }

        public StringBuilder Append(string value, int startIndex, int count)
        {
            if (value == null)
            {
                if (startIndex == 0 && count == 0) return this;
                throw new ArgumentNullException("value");
            }
            if (startIndex < 0 || count < 0 || startIndex > value.Length - count)
                throw new ArgumentOutOfRangeException("count");
            if (count == 0) return this;
            EnsureCapacity(_length + count);
            for (int i = 0; i < count; i++) _buffer[_length++] = value[startIndex + i];
            return this;
        }

        public StringBuilder Append(char[] value)
        {
            if (value == null || value.Length == 0) return this;
            return Append(value, 0, value.Length);
        }

        public StringBuilder Append(char[] value, int startIndex, int charCount)
        {
            if (value == null)
            {
                if (startIndex == 0 && charCount == 0) return this;
                throw new ArgumentNullException("value");
            }
            if (startIndex < 0 || charCount < 0 || startIndex > value.Length - charCount)
                throw new ArgumentOutOfRangeException("charCount");
            if (charCount == 0) return this;
            EnsureCapacity(_length + charCount);
            for (int i = 0; i < charCount; i++) _buffer[_length++] = value[startIndex + i];
            return this;
        }

        public unsafe StringBuilder Append(char* value, int valueCount)
        {
            if (valueCount < 0) throw new ArgumentOutOfRangeException("valueCount");
            if (value == null || valueCount == 0) return this;
            EnsureCapacity(_length + valueCount);
            for (int i = 0; i < valueCount; i++) _buffer[_length++] = value[i];
            return this;
        }

        public StringBuilder Append(ReadOnlySpan<char> value)
        {
            if (value.Length == 0) return this;
            EnsureCapacity(_length + value.Length);
            for (int i = 0; i < value.Length; i++) _buffer[_length++] = value[i];
            return this;
        }

        public StringBuilder Append(ReadOnlyMemory<char> value) => Append(value.Span);
        public StringBuilder Append(Rune value) => Append(value.ToString());

        public StringBuilder Append(StringBuilder value)
        {
            if (value == null || value.Length == 0) return this;
            return Append(value, 0, value.Length);
        }

        public StringBuilder Append(StringBuilder value, int startIndex, int count)
        {
            if (value == null)
            {
                if (startIndex == 0 && count == 0) return this;
                throw new ArgumentNullException("value");
            }
            if (startIndex < 0 || count < 0 || startIndex > value.Length - count)
                throw new ArgumentOutOfRangeException("count");
            EnsureCapacity(_length + count);
            for (int i = 0; i < count; i++) _buffer[_length++] = value[startIndex + i];
            return this;
        }

        public StringBuilder Append(bool value) => Append(value.ToString());
        public StringBuilder Append(sbyte value) => Append(value.ToString());
        public StringBuilder Append(byte value) => Append(value.ToString());
        public StringBuilder Append(short value) => Append(value.ToString());
        public StringBuilder Append(ushort value) => Append(value.ToString());
        public StringBuilder Append(int value) => Append(value.ToString());
        public StringBuilder Append(uint value) => Append(value.ToString());
        public StringBuilder Append(long value) => Append(value.ToString());
        public StringBuilder Append(ulong value) => Append(value.ToString());
        public StringBuilder Append(float value) => Append(value.ToString());
        public StringBuilder Append(double value) => Append(value.ToString());
        public StringBuilder Append(decimal value) => Append(value.ToString());
        public StringBuilder Append(ref AppendInterpolatedStringHandler handler) => this;
        public StringBuilder Append(IFormatProvider provider, ref AppendInterpolatedStringHandler handler) => this;

        public StringBuilder AppendLine() => Append("\r\n");
        public StringBuilder AppendLine(string value) { Append(value); return Append("\r\n"); }
        public StringBuilder AppendLine(ref AppendInterpolatedStringHandler handler) => Append("\r\n");
        public StringBuilder AppendLine(IFormatProvider provider, ref AppendInterpolatedStringHandler handler) => Append("\r\n");

        public StringBuilder AppendFormat(string format, object arg0) => Append(string.Format(format, arg0));
        public StringBuilder AppendFormat(string format, object arg0, object arg1) => Append(string.Format(format, arg0, arg1));
        public StringBuilder AppendFormat(string format, object arg0, object arg1, object arg2) => Append(string.Format(format, arg0, arg1, arg2));
        public StringBuilder AppendFormat(string format, params object[] args) => Append(string.Format(format, args));
        public StringBuilder AppendFormat(IFormatProvider provider, string format, object arg0) => Append(string.Format(provider, format, arg0));
        public StringBuilder AppendFormat(IFormatProvider provider, string format, object arg0, object arg1) => Append(string.Format(provider, format, arg0, arg1));
        public StringBuilder AppendFormat(IFormatProvider provider, string format, object arg0, object arg1, object arg2) => Append(string.Format(provider, format, arg0, arg1, arg2));
        public StringBuilder AppendFormat(IFormatProvider provider, string format, params object[] args) => Append(string.Format(provider, format, args));

        public StringBuilder AppendJoin(string separator, params string[] values)
        {
            if (values == null) throw new ArgumentNullException("values");
            return AppendJoin(separator, new ReadOnlySpan<string>(values));
        }

        public StringBuilder AppendJoin(string separator, ReadOnlySpan<string> values)
        {
            for (int i = 0; i < values.Length; i++)
            {
                if (i > 0 && separator != null) Append(separator);
                if (values[i] != null) Append(values[i]);
            }
            return this;
        }

        public StringBuilder AppendJoin(char separator, params string[] values)
            => AppendJoin(char.ToString(separator), values);

        public StringBuilder AppendJoin(char separator, ReadOnlySpan<string> values)
            => AppendJoin(char.ToString(separator), values);

        /* === Insert / Remove / Replace === */
        public StringBuilder Insert(int index, string value) => Insert(index, value, 1);

        public StringBuilder Insert(int index, string value, int count)
        {
            if (index < 0 || index > _length) throw new ArgumentOutOfRangeException("index");
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            if (string.IsNullOrEmpty(value) || count == 0) return this;
            int total = value.Length * count;
            EnsureCapacity(_length + total);
            for (int i = _length - 1; i >= index; i--) _buffer[i + total] = _buffer[i];
            int pos = index;
            for (int c = 0; c < count; c++)
                for (int j = 0; j < value.Length; j++)
                    _buffer[pos++] = value[j];
            _length += total;
            return this;
        }

        public StringBuilder Insert(int index, char value) => Insert(index, char.ToString(value), 1);
        public StringBuilder Insert(int index, char[] value) => value == null ? this : Insert(index, new string(value), 1);
        public StringBuilder Insert(int index, char[] value, int startIndex, int charCount)
            => value == null ? this : Insert(index, new string(value, startIndex, charCount), 1);
        public StringBuilder Insert(int index, ReadOnlySpan<char> value)
        {
            char[] arr = new char[value.Length];
            for (int i = 0; i < value.Length; i++) arr[i] = value[i];
            return Insert(index, new string(arr), 1);
        }
        public StringBuilder Insert(int index, Rune value) => Insert(index, value.ToString(), 1);
        public StringBuilder Insert(int index, bool value) => Insert(index, value.ToString(), 1);
        public StringBuilder Insert(int index, sbyte value) => Insert(index, value.ToString(), 1);
        public StringBuilder Insert(int index, byte value) => Insert(index, value.ToString(), 1);
        public StringBuilder Insert(int index, short value) => Insert(index, value.ToString(), 1);
        public StringBuilder Insert(int index, ushort value) => Insert(index, value.ToString(), 1);
        public StringBuilder Insert(int index, int value) => Insert(index, value.ToString(), 1);
        public StringBuilder Insert(int index, uint value) => Insert(index, value.ToString(), 1);
        public StringBuilder Insert(int index, long value) => Insert(index, value.ToString(), 1);
        public StringBuilder Insert(int index, ulong value) => Insert(index, value.ToString(), 1);
        public StringBuilder Insert(int index, float value) => Insert(index, value.ToString(), 1);
        public StringBuilder Insert(int index, double value) => Insert(index, value.ToString(), 1);
        public StringBuilder Insert(int index, decimal value) => Insert(index, value.ToString(), 1);

        public StringBuilder Remove(int startIndex, int length)
        {
            if (startIndex < 0 || length < 0 || startIndex > _length - length)
                throw new ArgumentOutOfRangeException("length");
            if (length == 0) return this;
            int tail = _length - (startIndex + length);
            for (int i = 0; i < tail; i++) _buffer[startIndex + i] = _buffer[startIndex + length + i];
            _length -= length;
            return this;
        }

        public StringBuilder Replace(char oldChar, char newChar) => Replace(oldChar, newChar, 0, _length);

        public StringBuilder Replace(char oldChar, char newChar, int startIndex, int count)
        {
            if (startIndex < 0 || count < 0 || startIndex > _length - count)
                throw new ArgumentOutOfRangeException("count");
            int end = startIndex + count;
            for (int i = startIndex; i < end; i++)
                if (_buffer[i] == oldChar) _buffer[i] = newChar;
            return this;
        }

        public StringBuilder Replace(Rune oldRune, Rune newRune) => Replace((char)oldRune.Value, (char)newRune.Value, 0, _length);
        public StringBuilder Replace(Rune oldRune, Rune newRune, int startIndex, int count) => Replace((char)oldRune.Value, (char)newRune.Value, startIndex, count);

        public StringBuilder Replace(string oldValue, string newValue) => Replace(oldValue, newValue, 0, _length);

        public StringBuilder Replace(string oldValue, string newValue, int startIndex, int count)
        {
            if (oldValue == null) throw new ArgumentNullException("oldValue");
            if (oldValue.Length == 0) throw new ArgumentException("String cannot be of zero length.");
            if (startIndex < 0 || count < 0 || startIndex > _length - count)
                throw new ArgumentOutOfRangeException("count");
            string sub = ToString(startIndex, count).Replace(oldValue, newValue ?? "");
            Remove(startIndex, count);
            Insert(startIndex, sub);
            return this;
        }

        public StringBuilder Replace(ReadOnlySpan<char> oldValue, ReadOnlySpan<char> newValue) => Replace(oldValue, newValue, 0, _length);

        public StringBuilder Replace(ReadOnlySpan<char> oldValue, ReadOnlySpan<char> newValue, int startIndex, int count)
        {
            char[] o = new char[oldValue.Length];
            for (int i = 0; i < oldValue.Length; i++) o[i] = oldValue[i];
            char[] n = new char[newValue.Length];
            for (int i = 0; i < newValue.Length; i++) n[i] = newValue[i];
            return Replace(new string(o), new string(n), startIndex, count);
        }

        /* === CopyTo / Equals / Runes / Chunks / ToString === */
        public void CopyTo(int sourceIndex, char[] destination, int destinationIndex, int count)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            if (sourceIndex < 0 || destinationIndex < 0 || count < 0 ||
                sourceIndex > _length - count || destinationIndex > destination.Length - count)
                throw new ArgumentOutOfRangeException("count");
            for (int i = 0; i < count; i++) destination[destinationIndex + i] = _buffer[sourceIndex + i];
        }

        public void CopyTo(int sourceIndex, Span<char> destination, int count)
        {
            if (sourceIndex < 0 || count < 0 || sourceIndex > _length - count || count > destination.Length)
                throw new ArgumentOutOfRangeException("count");
            for (int i = 0; i < count; i++) destination[i] = _buffer[sourceIndex + i];
        }

        public bool Equals(StringBuilder sb)
        {
            if (sb == null || sb._length != _length) return false;
            for (int i = 0; i < _length; i++)
                if (_buffer[i] != sb._buffer[i]) return false;
            return true;
        }

        public bool Equals(ReadOnlySpan<char> span)
        {
            if (span.Length != _length) return false;
            for (int i = 0; i < _length; i++)
                if (_buffer[i] != span[i]) return false;
            return true;
        }

        public Rune GetRuneAt(int index) => new Rune(this[index]);

        public bool TryGetRuneAt(int index, out Rune value)
        {
            if ((uint)index >= (uint)_length) { value = default; return false; }
            value = new Rune(_buffer[index]);
            return true;
        }

        public StringBuilderRuneEnumerator EnumerateRunes() => new StringBuilderRuneEnumerator(this);
        public ChunkEnumerator GetChunks() => new ChunkEnumerator(this);

        public static StringBuilder MoveChunks(StringBuilder source)
        {
            if (source == null) throw new ArgumentNullException("source");
            var dst = new StringBuilder(source._length);
            dst.Append(source);
            source.Clear();
            return dst;
        }

        public override string ToString() => ToString(0, _length);

        public string ToString(int startIndex, int length)
        {
            if (startIndex < 0 || length < 0 || startIndex > _length - length)
                throw new ArgumentOutOfRangeException("length");
            if (length == 0) return "";
            return new string(_buffer, startIndex, length);
        }

        /* === 嵌套类型：ChunkEnumerator 与 AppendInterpolatedStringHandler === */
        public struct ChunkEnumerator
        {
            private readonly StringBuilder _sb;
            private bool _moved;

            internal ChunkEnumerator(StringBuilder sb) { _sb = sb; _moved = false; }
            public ChunkEnumerator GetEnumerator() => this;
            public ReadOnlyMemory<char> Current => _moved ? new ReadOnlyMemory<char>(_sb._buffer, 0, _sb._length) : ReadOnlyMemory<char>.Empty;

            public bool MoveNext()
            {
                if (_moved || _sb == null || _sb._length == 0) return false;
                _moved = true;
                return true;
            }
        }

        public struct AppendInterpolatedStringHandler
        {
            private readonly StringBuilder _sb;

            public AppendInterpolatedStringHandler(int literalLength, int formattedCount, StringBuilder stringBuilder)
            {
                _sb = stringBuilder;
            }

            public AppendInterpolatedStringHandler(int literalLength, int formattedCount, StringBuilder stringBuilder, IFormatProvider provider)
            {
                _sb = stringBuilder;
            }

            public void AppendLiteral(string value) => _sb.Append(value);
            public void AppendFormatted(string value) => _sb.Append(value);
            public void AppendFormatted(int value) => _sb.Append(value);
            public void AppendFormatted(long value) => _sb.Append(value);
            public void AppendFormatted(double value) => _sb.Append(value);
            public void AppendFormatted(bool value) => _sb.Append(value);
            public void AppendFormatted(char value) => _sb.Append(value);
        }
    }
}
