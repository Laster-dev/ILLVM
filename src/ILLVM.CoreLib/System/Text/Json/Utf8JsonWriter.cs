using System.Buffers;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace System.Text.Json
{
    /// <summary>
    /// 高性能零拷贝只进 UTF-8 JSON 写入器（直接写入 IBufferWriter&lt;byte&gt; 租借内存或 Stream 池化缓冲，零 MemoryStream 二次拷贝，全 ARC 托管）。
    /// </summary>
    public sealed class Utf8JsonWriter : IDisposable
    {
        private const int DefaultStreamBufferSize = 16384;
        private const int DefaultGrowthSize = 4096;

        private Stream _stream;
        private IBufferWriter<byte> _output;
        private JsonWriterOptions _options;
        private byte[] _streamBuffer;
        private Memory<byte> _memory;
        private int _bytesPending;
        private long _bytesCommitted;
        private int _depth;
        private bool[] _inObjectStack;
        private bool[] _hasItemsStack;
        private bool _justWrotePropertyName;
        private bool _hasRootValue;
        private bool _inStringSegment;
        private bool _disposed;

        public Utf8JsonWriter(Stream utf8Json, JsonWriterOptions options = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            if (!utf8Json.CanWrite) throw new ArgumentException("Stream is not writable.", "utf8Json");
            _stream = utf8Json;
            _options = options;
            _streamBuffer = ArrayPool<byte>.Shared.Rent(DefaultStreamBufferSize);
            _memory = _streamBuffer.AsMemory();
            _inObjectStack = new bool[64];
            _hasItemsStack = new bool[64];
        }

        public Utf8JsonWriter(IBufferWriter<byte> bufferWriter, JsonWriterOptions options = default)
        {
            if (bufferWriter == null) throw new ArgumentNullException("bufferWriter");
            _output = bufferWriter;
            _options = options;
            _memory = Memory<byte>.Empty;
            _inObjectStack = new bool[64];
            _hasItemsStack = new bool[64];
        }

        public JsonWriterOptions Options => _options;
        public int CurrentDepth => _depth;
        public int BytesPending => _bytesPending;
        public long BytesCommitted => _bytesCommitted;

        public void Flush()
        {
            if (_disposed) throw new ObjectDisposedException("Utf8JsonWriter");
            if (_bytesPending > 0)
            {
                if (_output != null)
                {
                    _output.Advance(_bytesPending);
                    _memory = Memory<byte>.Empty;
                }
                else if (_stream != null && _streamBuffer != null)
                {
                    _stream.Write(_streamBuffer, 0, _bytesPending);
                }
                _bytesCommitted += _bytesPending;
                _bytesPending = 0;
            }
            _stream?.Flush();
        }

        public async Task FlushAsync(CancellationToken cancellationToken = default)
        {
            if (_disposed) throw new ObjectDisposedException("Utf8JsonWriter");
            if (cancellationToken.IsCancellationRequested)
            {
                await Task.FromCanceled(cancellationToken).ConfigureAwait(false);
                return;
            }
            if (_bytesPending > 0)
            {
                if (_output != null)
                {
                    _output.Advance(_bytesPending);
                    _memory = Memory<byte>.Empty;
                }
                else if (_stream != null && _streamBuffer != null)
                {
                    await _stream.WriteAsync(_streamBuffer, 0, _bytesPending, cancellationToken).ConfigureAwait(false);
                }
                _bytesCommitted += _bytesPending;
                _bytesPending = 0;
            }
            if (_stream != null)
            {
                await _stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (!_disposed)
            {
                await FlushAsync(CancellationToken.None).ConfigureAwait(false);
                DisposeCore();
            }
        }

        public void Reset()
        {
            if (_disposed) throw new ObjectDisposedException("Utf8JsonWriter");
            _bytesPending = 0;
            _bytesCommitted = 0;
            _memory = _streamBuffer != null ? _streamBuffer.AsMemory() : Memory<byte>.Empty;
            _depth = 0;
            _justWrotePropertyName = false;
            _hasRootValue = false;
            _inStringSegment = false;
        }

        public void Reset(Stream utf8Json)
        {
            if (_disposed) throw new ObjectDisposedException("Utf8JsonWriter");
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            if (!utf8Json.CanWrite) throw new ArgumentException("Stream is not writable.", "utf8Json");
            _stream = utf8Json;
            _output = null;
            if (_streamBuffer == null)
            {
                _streamBuffer = ArrayPool<byte>.Shared.Rent(DefaultStreamBufferSize);
            }
            Reset();
        }

        public void Reset(Stream utf8Json, JsonWriterOptions options)
        {
            if (_disposed) throw new ObjectDisposedException("Utf8JsonWriter");
            _options = options;
            Reset(utf8Json);
        }

        public void Reset(IBufferWriter<byte> bufferWriter)
        {
            if (_disposed) throw new ObjectDisposedException("Utf8JsonWriter");
            if (bufferWriter == null) throw new ArgumentNullException("bufferWriter");
            _output = bufferWriter;
            _stream = null;
            if (_streamBuffer != null)
            {
                ArrayPool<byte>.Shared.Return(_streamBuffer);
                _streamBuffer = null;
            }
            Reset();
        }

        public void Reset(IBufferWriter<byte> bufferWriter, JsonWriterOptions options)
        {
            if (_disposed) throw new ObjectDisposedException("Utf8JsonWriter");
            _options = options;
            Reset(bufferWriter);
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                Flush();
                DisposeCore();
            }
        }

        private void DisposeCore()
        {
            _disposed = true;
            if (_streamBuffer != null)
            {
                ArrayPool<byte>.Shared.Return(_streamBuffer);
                _streamBuffer = null;
            }
            _memory = Memory<byte>.Empty;
            _bytesPending = 0;
            _bytesCommitted = 0;
            _depth = 0;
            _justWrotePropertyName = false;
            _hasRootValue = false;
            _inStringSegment = false;
            _stream = null;
            _output = null;
        }

        private Span<byte> GetWritableSpan(int requiredBytes)
        {
            if (_disposed) throw new ObjectDisposedException("Utf8JsonWriter");
            if (_memory.Length - _bytesPending < requiredBytes)
            {
                Grow(requiredBytes);
            }
            return _memory.Span.Slice(_bytesPending, requiredBytes);
        }

        private void Grow(int requiredBytes)
        {
            if (_output != null)
            {
                if (_bytesPending > 0)
                {
                    _output.Advance(_bytesPending);
                    _bytesCommitted += _bytesPending;
                    _bytesPending = 0;
                }
                int sizeHint = requiredBytes > DefaultGrowthSize ? requiredBytes : DefaultGrowthSize;
                _memory = _output.GetMemory(sizeHint);
                if (_memory.Length < requiredBytes)
                {
                    _memory = Memory<byte>.Empty;
                    throw new InvalidOperationException("IBufferWriter.GetMemory returned a buffer smaller than requested.");
                }
            }
            else if (_stream != null)
            {
                if (_bytesPending > 0 && _streamBuffer != null)
                {
                    _stream.Write(_streamBuffer, 0, _bytesPending);
                    _bytesCommitted += _bytesPending;
                    _bytesPending = 0;
                }
                if (_streamBuffer == null || _streamBuffer.Length < requiredBytes)
                {
                    int newSize = requiredBytes > DefaultStreamBufferSize ? requiredBytes : DefaultStreamBufferSize;
                    if (_streamBuffer != null) ArrayPool<byte>.Shared.Return(_streamBuffer);
                    _streamBuffer = ArrayPool<byte>.Shared.Rent(newSize);
                }
                _memory = _streamBuffer.AsMemory();
            }
        }

        private void WriteAscii(string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            // Fast path: check if pure ASCII to avoid UTF-8 byte-count pass
            bool pureAscii = true;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] >= 0x80) { pureAscii = false; break; }
            }
            if (pureAscii)
            {
                Span<byte> dst = GetWritableSpan(s.Length);
                for (int i = 0; i < s.Length; i++) dst[i] = (byte)s[i];
                _bytesPending += s.Length;
                return;
            }
            int byteCount = Encoding.UTF8.GetByteCount(s);
            Span<byte> utf8Dst = GetWritableSpan(byteCount);
            Encoding.UTF8.GetBytes(s.AsSpan(), utf8Dst);
            _bytesPending += byteCount;
        }

        private void WriteByte(byte b)
        {
            Span<byte> dst = GetWritableSpan(1);
            dst[0] = b;
            _bytesPending++;
        }

        private void WriteIndent()
        {
            if (!_options.Indented) return;
            string nl = string.IsNullOrEmpty(_options.NewLine) ? Environment.NewLine : _options.NewLine;
            char ch = _options.IndentCharacter == '\0' ? ' ' : _options.IndentCharacter;
            int sz = _options.IndentSize > 0 ? _options.IndentSize : 2;
            int spaces = _depth * sz;
            int total = nl.Length + spaces;
            Span<byte> dst = GetWritableSpan(total);
            for (int i = 0; i < nl.Length; i++) dst[i] = (byte)nl[i];
            for (int i = 0; i < spaces; i++) dst[nl.Length + i] = (byte)ch;
            _bytesPending += total;
        }

        private void ValidateWritingValue()
        {
            if (_options.SkipValidation) return;
            if (_depth == 0)
            {
                if (_hasRootValue)
                    throw new InvalidOperationException("Cannot write a second root JSON value.");
            }
            else if (_inObjectStack[_depth - 1] && !_justWrotePropertyName)
            {
                throw new InvalidOperationException("Cannot write a JSON value within an object without a property name.");
            }
        }

        private void ValidateWritingProperty()
        {
            if (_options.SkipValidation) return;
            if (_depth == 0 || !_inObjectStack[_depth - 1])
                throw new InvalidOperationException("Cannot write a JSON property outside an object.");
            if (_justWrotePropertyName)
                throw new InvalidOperationException("Cannot write a JSON property name following another property name.");
        }

        private static void ValidateUtf16(ReadOnlySpan<char> value)
        {
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 >= value.Length || !char.IsLowSurrogate(value[i + 1]))
                        throw new ArgumentException("Invalid UTF-16 surrogate pair.");
                    i++;
                }
                else if (char.IsLowSurrogate(c))
                {
                    throw new ArgumentException("Invalid UTF-16 surrogate pair.");
                }
            }
        }

        private static void ValidateUtf8(ReadOnlySpan<byte> utf8)
        {
            int i = 0, len = utf8.Length;
            while (i < len)
            {
                byte b0 = utf8[i];
                if (b0 < 0x80) { i++; continue; }
                if (b0 >= 0xC2 && b0 <= 0xDF)
                {
                    if (i + 1 >= len || (utf8[i + 1] & 0xC0) != 0x80)
                        throw new ArgumentException("Invalid UTF-8 sequence.");
                    i += 2;
                }
                else if (b0 >= 0xE0 && b0 <= 0xEF)
                {
                    if (i + 2 >= len) throw new ArgumentException("Invalid UTF-8 sequence.");
                    byte b1 = utf8[i + 1], b2 = utf8[i + 2];
                    if ((b1 & 0xC0) != 0x80 || (b2 & 0xC0) != 0x80) throw new ArgumentException("Invalid UTF-8 sequence.");
                    if (b0 == 0xE0 && b1 < 0xA0) throw new ArgumentException("Overlong UTF-8 sequence.");
                    if (b0 == 0xED && b1 >= 0xA0) throw new ArgumentException("Surrogate in UTF-8 sequence.");
                    i += 3;
                }
                else if (b0 >= 0xF0 && b0 <= 0xF4)
                {
                    if (i + 3 >= len) throw new ArgumentException("Invalid UTF-8 sequence.");
                    byte b1 = utf8[i + 1], b2 = utf8[i + 2], b3 = utf8[i + 3];
                    if ((b1 & 0xC0) != 0x80 || (b2 & 0xC0) != 0x80 || (b3 & 0xC0) != 0x80)
                        throw new ArgumentException("Invalid UTF-8 sequence.");
                    if (b0 == 0xF0 && b1 < 0x90) throw new ArgumentException("Overlong UTF-8 sequence.");
                    if (b0 == 0xF4 && b1 > 0x8F) throw new ArgumentException("Out-of-range UTF-8 code point.");
                    i += 4;
                }
                else
                {
                    throw new ArgumentException("Invalid UTF-8 leading byte.");
                }
            }
        }

        private void BeforeValue()
        {
            ValidateWritingValue();
            if (_justWrotePropertyName)
            {
                _justWrotePropertyName = false;
                return;
            }
            if (_depth > 0)
            {
                if (_hasItemsStack[_depth - 1]) WriteByte((byte)',');
                else _hasItemsStack[_depth - 1] = true;
                WriteIndent();
            }
            else
            {
                _hasRootValue = true;
            }
        }

        private void PushContainer(bool isObject)
        {
            int maxDepth = _options.MaxDepth == 0 ? 1000 : _options.MaxDepth;
            if (_depth >= maxDepth)
                throw new InvalidOperationException("Maximum JSON writer depth exceeded.");
            if (_depth >= _inObjectStack.Length)
            {
                bool[] nextObj = new bool[_inObjectStack.Length * 2];
                bool[] nextHas = new bool[_hasItemsStack.Length * 2];
                for (int i = 0; i < _inObjectStack.Length; i++) { nextObj[i] = _inObjectStack[i]; nextHas[i] = _hasItemsStack[i]; }
                _inObjectStack = nextObj;
                _hasItemsStack = nextHas;
            }
            _inObjectStack[_depth] = isObject;
            _hasItemsStack[_depth] = false;
            _depth++;
        }

        public void WriteStartObject()
        {
            BeforeValue();
            PushContainer(true);
            WriteByte((byte)'{');
        }

        public void WriteStartObject(string propertyName) { WritePropertyName(propertyName); WriteStartObject(); }
        public void WriteStartObject(ReadOnlySpan<char> propertyName) { WritePropertyName(propertyName); WriteStartObject(); }
        public void WriteStartObject(ReadOnlySpan<byte> utf8PropertyName) { WritePropertyName(utf8PropertyName); WriteStartObject(); }
        public void WriteStartObject(JsonEncodedText propertyName) { WritePropertyName(propertyName); WriteStartObject(); }

        public void WriteEndObject()
        {
            if (!_options.SkipValidation && (_depth <= 0 || !_inObjectStack[_depth - 1] || _justWrotePropertyName))
                throw new InvalidOperationException("No matching WriteStartObject.");
            if (_depth > 0)
            {
                _depth--;
                if (_hasItemsStack[_depth]) WriteIndent();
            }
            WriteByte((byte)'}');
        }

        public void WriteStartArray()
        {
            BeforeValue();
            PushContainer(false);
            WriteByte((byte)'[');
        }

        public void WriteStartArray(string propertyName) { WritePropertyName(propertyName); WriteStartArray(); }
        public void WriteStartArray(ReadOnlySpan<char> propertyName) { WritePropertyName(propertyName); WriteStartArray(); }
        public void WriteStartArray(ReadOnlySpan<byte> utf8PropertyName) { WritePropertyName(utf8PropertyName); WriteStartArray(); }
        public void WriteStartArray(JsonEncodedText propertyName) { WritePropertyName(propertyName); WriteStartArray(); }

        public void WriteEndArray()
        {
            if (!_options.SkipValidation && (_depth <= 0 || _inObjectStack[_depth - 1]))
                throw new InvalidOperationException("No matching WriteStartArray.");
            if (_depth > 0)
            {
                _depth--;
                if (_hasItemsStack[_depth]) WriteIndent();
            }
            WriteByte((byte)']');
        }

        private void WriteEncodedStringCore(string value)
        {
            WriteByte((byte)'"');
            WriteAscii((_options.Encoder ?? Text.Encodings.Web.JavaScriptEncoder.Default).Encode(value));
            WriteByte((byte)'"');
        }

        private void WriteUnescapedStringCore(string value)
        {
            WriteByte((byte)'"');
            WriteAscii(value);
            WriteByte((byte)'"');
        }

        public void WritePropertyName(string propertyName)
        {
            if (propertyName == null) throw new ArgumentNullException("propertyName");
            if (!_options.SkipValidation) ValidateUtf16(propertyName.AsSpan());
            ValidateWritingProperty();
            if (_depth > 0)
            {
                if (_hasItemsStack[_depth - 1]) WriteByte((byte)',');
                else _hasItemsStack[_depth - 1] = true;
                WriteIndent();
            }
            WriteEncodedStringCore(propertyName);
            WriteByte((byte)':');
            if (_options.Indented) WriteByte((byte)' ');
            _justWrotePropertyName = true;
        }

        public void WritePropertyName(ReadOnlySpan<char> propertyName)
        {
            if (!_options.SkipValidation) ValidateUtf16(propertyName);
            WritePropertyName(new string(propertyName));
        }

        public void WritePropertyName(ReadOnlySpan<byte> utf8PropertyName)
        {
            if (!_options.SkipValidation) ValidateUtf8(utf8PropertyName);
            WritePropertyName(Encoding.UTF8.GetString(utf8PropertyName));
        }

        public void WritePropertyName(JsonEncodedText propertyName)
        {
            ValidateWritingProperty();
            if (_depth > 0)
            {
                if (_hasItemsStack[_depth - 1]) WriteByte((byte)',');
                else _hasItemsStack[_depth - 1] = true;
                WriteIndent();
            }
            WriteUnescapedStringCore(propertyName.Value);
            WriteByte((byte)':');
            if (_options.Indented) WriteByte((byte)' ');
            _justWrotePropertyName = true;
        }

        public void WriteStringValue(string value)
        {
            if (value == null) { WriteNullValue(); return; }
            if (!_options.SkipValidation) ValidateUtf16(value.AsSpan());
            BeforeValue();
            WriteEncodedStringCore(value);
        }

        public void WriteStringValue(ReadOnlySpan<char> value)
        {
            if (!_options.SkipValidation) ValidateUtf16(value);
            BeforeValue();
            WriteEncodedStringCore(new string(value));
        }

        public void WriteStringValue(ReadOnlySpan<byte> value)
        {
            if (!_options.SkipValidation) ValidateUtf8(value);
            BeforeValue();
            WriteEncodedStringCore(Encoding.UTF8.GetString(value));
        }

        public void WriteStringValue(JsonEncodedText value)
        {
            BeforeValue();
            WriteUnescapedStringCore(value.Value);
        }

        public void WriteStringValue(Guid value)
        {
            BeforeValue();
            WriteUnescapedStringCore(value.ToString());
        }

        public void WriteStringValue(DateTime value)
        {
            BeforeValue();
            WriteUnescapedStringCore(FormatIso8601(value));
        }

        public void WriteStringValue(DateTimeOffset value)
        {
            BeforeValue();
            WriteUnescapedStringCore(FormatIso8601(value));
        }

        private static string FormatIso8601Core(DateTime dt)
        {
            string s = dt.Year.ToString("D4") + "-" + dt.Month.ToString("D2") + "-" + dt.Day.ToString("D2")
                + "T" + dt.Hour.ToString("D2") + ":" + dt.Minute.ToString("D2") + ":" + dt.Second.ToString("D2");
            int frac = (int)(dt.Ticks % TimeSpan.TicksPerSecond);
            if (frac != 0)
            {
                string f = frac.ToString("D7").TrimEnd('0');
                s = s + "." + f;
            }
            return s;
        }

        private static string FormatIso8601(DateTime dt)
        {
            string s = FormatIso8601Core(dt);
            if (dt.Kind == DateTimeKind.Utc) s += "Z";
            return s;
        }

        private static string FormatIso8601(DateTimeOffset dto)
        {
            string s = FormatIso8601Core(dto.DateTime);
            TimeSpan off = dto.Offset;
            if (off == TimeSpan.Zero) return s + "+00:00";
            char sign = off < TimeSpan.Zero ? '-' : '+';
            TimeSpan abs = off < TimeSpan.Zero ? off.Negate() : off;
            return s + sign + abs.Hours.ToString("D2") + ":" + abs.Minutes.ToString("D2");
        }

        public void WriteString(string propertyName, string value) { WritePropertyName(propertyName); WriteStringValue(value); }
        public void WriteString(string propertyName, ReadOnlySpan<char> value) { WritePropertyName(propertyName); WriteStringValue(value); }
        public void WriteString(string propertyName, ReadOnlySpan<byte> value) { WritePropertyName(propertyName); WriteStringValue(value); }
        public void WriteString(string propertyName, JsonEncodedText value) { WritePropertyName(propertyName); WriteStringValue(value); }
        public void WriteString(string propertyName, Guid value) { WritePropertyName(propertyName); WriteStringValue(value); }
        public void WriteString(string propertyName, DateTime value) { WritePropertyName(propertyName); WriteStringValue(value); }
        public void WriteString(string propertyName, DateTimeOffset value) { WritePropertyName(propertyName); WriteStringValue(value); }

        public void WriteString(ReadOnlySpan<char> propertyName, string value) { WritePropertyName(propertyName); WriteStringValue(value); }
        public void WriteString(ReadOnlySpan<char> propertyName, ReadOnlySpan<char> value) { WritePropertyName(propertyName); WriteStringValue(value); }
        public void WriteString(ReadOnlySpan<char> propertyName, ReadOnlySpan<byte> value) { WritePropertyName(propertyName); WriteStringValue(value); }
        public void WriteString(ReadOnlySpan<char> propertyName, JsonEncodedText value) { WritePropertyName(propertyName); WriteStringValue(value); }
        public void WriteString(ReadOnlySpan<char> propertyName, Guid value) { WritePropertyName(propertyName); WriteStringValue(value); }
        public void WriteString(ReadOnlySpan<char> propertyName, DateTime value) { WritePropertyName(propertyName); WriteStringValue(value); }
        public void WriteString(ReadOnlySpan<char> propertyName, DateTimeOffset value) { WritePropertyName(propertyName); WriteStringValue(value); }

        public void WriteString(ReadOnlySpan<byte> utf8PropertyName, string value) { WritePropertyName(utf8PropertyName); WriteStringValue(value); }
        public void WriteString(ReadOnlySpan<byte> utf8PropertyName, ReadOnlySpan<char> value) { WritePropertyName(utf8PropertyName); WriteStringValue(value); }
        public void WriteString(ReadOnlySpan<byte> utf8PropertyName, ReadOnlySpan<byte> value) { WritePropertyName(utf8PropertyName); WriteStringValue(value); }
        public void WriteString(ReadOnlySpan<byte> utf8PropertyName, JsonEncodedText value) { WritePropertyName(utf8PropertyName); WriteStringValue(value); }
        public void WriteString(ReadOnlySpan<byte> utf8PropertyName, Guid value) { WritePropertyName(utf8PropertyName); WriteStringValue(value); }
        public void WriteString(ReadOnlySpan<byte> utf8PropertyName, DateTime value) { WritePropertyName(utf8PropertyName); WriteStringValue(value); }
        public void WriteString(ReadOnlySpan<byte> utf8PropertyName, DateTimeOffset value) { WritePropertyName(utf8PropertyName); WriteStringValue(value); }

        public void WriteString(JsonEncodedText propertyName, string value) { WritePropertyName(propertyName); WriteStringValue(value); }
        public void WriteString(JsonEncodedText propertyName, ReadOnlySpan<char> value) { WritePropertyName(propertyName); WriteStringValue(value); }
        public void WriteString(JsonEncodedText propertyName, ReadOnlySpan<byte> value) { WritePropertyName(propertyName); WriteStringValue(value); }
        public void WriteString(JsonEncodedText propertyName, JsonEncodedText value) { WritePropertyName(propertyName); WriteStringValue(value); }
        public void WriteString(JsonEncodedText propertyName, Guid value) { WritePropertyName(propertyName); WriteStringValue(value); }
        public void WriteString(JsonEncodedText propertyName, DateTime value) { WritePropertyName(propertyName); WriteStringValue(value); }
        public void WriteString(JsonEncodedText propertyName, DateTimeOffset value) { WritePropertyName(propertyName); WriteStringValue(value); }

        public void WriteNumberValue(int value) { BeforeValue(); WriteAscii(value.ToString()); }
        public void WriteNumberValue(uint value) { BeforeValue(); WriteAscii(value.ToString()); }
        public void WriteNumberValue(long value) { BeforeValue(); WriteAscii(value.ToString()); }
        public void WriteNumberValue(ulong value) { BeforeValue(); WriteAscii(value.ToString()); }
        public void WriteNumberValue(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                throw new ArgumentException("NaN and Infinity are not supported in JSON.", "value");
            BeforeValue();
            WriteAscii(value.ToString());
        }
        public void WriteNumberValue(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new ArgumentException("NaN and Infinity are not supported in JSON.", "value");
            BeforeValue();
            WriteAscii(value.ToString());
        }
        public void WriteNumberValue(decimal value) { BeforeValue(); WriteAscii(value.ToString()); }

        public void WriteNumber(string propertyName, int value) { WritePropertyName(propertyName); WriteNumberValue(value); }
        public void WriteNumber(string propertyName, uint value) { WritePropertyName(propertyName); WriteNumberValue(value); }
        public void WriteNumber(string propertyName, long value) { WritePropertyName(propertyName); WriteNumberValue(value); }
        public void WriteNumber(string propertyName, ulong value) { WritePropertyName(propertyName); WriteNumberValue(value); }
        public void WriteNumber(string propertyName, float value) { WritePropertyName(propertyName); WriteNumberValue(value); }
        public void WriteNumber(string propertyName, double value) { WritePropertyName(propertyName); WriteNumberValue(value); }
        public void WriteNumber(string propertyName, decimal value) { WritePropertyName(propertyName); WriteNumberValue(value); }

        public void WriteNumber(ReadOnlySpan<char> propertyName, int value) { WritePropertyName(propertyName); WriteNumberValue(value); }
        public void WriteNumber(ReadOnlySpan<char> propertyName, uint value) { WritePropertyName(propertyName); WriteNumberValue(value); }
        public void WriteNumber(ReadOnlySpan<char> propertyName, long value) { WritePropertyName(propertyName); WriteNumberValue(value); }
        public void WriteNumber(ReadOnlySpan<char> propertyName, ulong value) { WritePropertyName(propertyName); WriteNumberValue(value); }
        public void WriteNumber(ReadOnlySpan<char> propertyName, float value) { WritePropertyName(propertyName); WriteNumberValue(value); }
        public void WriteNumber(ReadOnlySpan<char> propertyName, double value) { WritePropertyName(propertyName); WriteNumberValue(value); }
        public void WriteNumber(ReadOnlySpan<char> propertyName, decimal value) { WritePropertyName(propertyName); WriteNumberValue(value); }

        public void WriteNumber(ReadOnlySpan<byte> utf8PropertyName, int value) { WritePropertyName(utf8PropertyName); WriteNumberValue(value); }
        public void WriteNumber(ReadOnlySpan<byte> utf8PropertyName, uint value) { WritePropertyName(utf8PropertyName); WriteNumberValue(value); }
        public void WriteNumber(ReadOnlySpan<byte> utf8PropertyName, long value) { WritePropertyName(utf8PropertyName); WriteNumberValue(value); }
        public void WriteNumber(ReadOnlySpan<byte> utf8PropertyName, ulong value) { WritePropertyName(utf8PropertyName); WriteNumberValue(value); }
        public void WriteNumber(ReadOnlySpan<byte> utf8PropertyName, float value) { WritePropertyName(utf8PropertyName); WriteNumberValue(value); }
        public void WriteNumber(ReadOnlySpan<byte> utf8PropertyName, double value) { WritePropertyName(utf8PropertyName); WriteNumberValue(value); }
        public void WriteNumber(ReadOnlySpan<byte> utf8PropertyName, decimal value) { WritePropertyName(utf8PropertyName); WriteNumberValue(value); }

        public void WriteNumber(JsonEncodedText propertyName, int value) { WritePropertyName(propertyName); WriteNumberValue(value); }
        public void WriteNumber(JsonEncodedText propertyName, uint value) { WritePropertyName(propertyName); WriteNumberValue(value); }
        public void WriteNumber(JsonEncodedText propertyName, long value) { WritePropertyName(propertyName); WriteNumberValue(value); }
        public void WriteNumber(JsonEncodedText propertyName, ulong value) { WritePropertyName(propertyName); WriteNumberValue(value); }
        public void WriteNumber(JsonEncodedText propertyName, float value) { WritePropertyName(propertyName); WriteNumberValue(value); }
        public void WriteNumber(JsonEncodedText propertyName, double value) { WritePropertyName(propertyName); WriteNumberValue(value); }
        public void WriteNumber(JsonEncodedText propertyName, decimal value) { WritePropertyName(propertyName); WriteNumberValue(value); }

        public void WriteBooleanValue(bool value) { BeforeValue(); WriteAscii(value ? "true" : "false"); }
        public void WriteBoolean(string propertyName, bool value) { WritePropertyName(propertyName); WriteBooleanValue(value); }
        public void WriteBoolean(ReadOnlySpan<char> propertyName, bool value) { WritePropertyName(propertyName); WriteBooleanValue(value); }
        public void WriteBoolean(ReadOnlySpan<byte> utf8PropertyName, bool value) { WritePropertyName(utf8PropertyName); WriteBooleanValue(value); }
        public void WriteBoolean(JsonEncodedText propertyName, bool value) { WritePropertyName(propertyName); WriteBooleanValue(value); }

        public void WriteNullValue() { BeforeValue(); WriteAscii("null"); }
        public void WriteNull(string propertyName) { WritePropertyName(propertyName); WriteNullValue(); }
        public void WriteNull(ReadOnlySpan<char> propertyName) { WritePropertyName(propertyName); WriteNullValue(); }
        public void WriteNull(ReadOnlySpan<byte> utf8PropertyName) { WritePropertyName(utf8PropertyName); WriteNullValue(); }
        public void WriteNull(JsonEncodedText propertyName) { WritePropertyName(propertyName); WriteNullValue(); }

        public void WriteBase64StringValue(ReadOnlySpan<byte> bytes)
        {
            BeforeValue();
            byte[] arr = new byte[bytes.Length];
            for (int i = 0; i < bytes.Length; i++) arr[i] = bytes[i];
            WriteUnescapedStringCore(Convert.ToBase64String(arr));
        }

        public void WriteBase64String(string propertyName, ReadOnlySpan<byte> bytes) { WritePropertyName(propertyName); WriteBase64StringValue(bytes); }
        public void WriteBase64String(ReadOnlySpan<char> propertyName, ReadOnlySpan<byte> bytes) { WritePropertyName(propertyName); WriteBase64StringValue(bytes); }
        public void WriteBase64String(ReadOnlySpan<byte> utf8PropertyName, ReadOnlySpan<byte> bytes) { WritePropertyName(utf8PropertyName); WriteBase64StringValue(bytes); }
        public void WriteBase64String(JsonEncodedText propertyName, ReadOnlySpan<byte> bytes) { WritePropertyName(propertyName); WriteBase64StringValue(bytes); }

        public void WriteRawValue(string json, bool skipInputValidation = false)
        {
            if (json == null) throw new ArgumentNullException("json");
            if (!skipInputValidation && string.IsNullOrWhiteSpace(json))
                throw new ArgumentException("JSON raw value cannot be empty.", "json");
            BeforeValue();
            WriteAscii(json);
        }

        public void WriteRawValue(ReadOnlySpan<char> json, bool skipInputValidation = false)
            => WriteRawValue(new string(json), skipInputValidation);

        public void WriteRawValue(ReadOnlySpan<byte> utf8Json, bool skipInputValidation = false)
        {
            if (!skipInputValidation) ValidateUtf8(utf8Json);
            WriteRawValue(Encoding.UTF8.GetString(utf8Json), skipInputValidation);
        }

        public void WriteCommentValue(string value)
        {
            if (value == null) throw new ArgumentNullException("value");
            ValidateUtf16(value.AsSpan());
            if (value.Contains("*/")) throw new ArgumentException("Comment cannot contain '*/'.", "value");
            WriteAscii("/*");
            WriteAscii(value);
            WriteAscii("*/");
        }

        public void WriteCommentValue(ReadOnlySpan<char> value)
        {
            ValidateUtf16(value);
            string s = new string(value);
            if (s.Contains("*/")) throw new ArgumentException("Comment cannot contain '*/'.", "value");
            WriteAscii("/*");
            WriteAscii(s);
            WriteAscii("*/");
        }

        public void WriteCommentValue(ReadOnlySpan<byte> value)
        {
            ValidateUtf8(value);
            WriteCommentValue(Encoding.UTF8.GetString(value));
        }

        public void WriteStringValueSegment(ReadOnlySpan<char> value, bool isFinalSegment)
        {
            if (!_options.SkipValidation) ValidateUtf16(value);
            if (!_inStringSegment)
            {
                BeforeValue();
                WriteByte((byte)'"');
                _inStringSegment = true;
            }
            if (value.Length > 0)
                WriteAscii((_options.Encoder ?? Text.Encodings.Web.JavaScriptEncoder.Default).Encode(new string(value)));
            if (isFinalSegment)
            {
                WriteByte((byte)'"');
                _inStringSegment = false;
            }
        }

        public void WriteStringValueSegment(ReadOnlySpan<byte> utf8Value, bool isFinalSegment)
        {
            if (!_options.SkipValidation) ValidateUtf8(utf8Value);
            WriteStringValueSegment(Encoding.UTF8.GetString(utf8Value).AsSpan(), isFinalSegment);
        }

        public void WriteBase64StringSegment(ReadOnlySpan<byte> bytes, bool isFinalSegment)
        {
            if (!_inStringSegment)
            {
                BeforeValue();
                WriteByte((byte)'"');
                _inStringSegment = true;
            }
            if (bytes.Length > 0)
            {
                byte[] arr = new byte[bytes.Length];
                for (int i = 0; i < bytes.Length; i++) arr[i] = bytes[i];
                WriteAscii(Convert.ToBase64String(arr));
            }
            if (isFinalSegment)
            {
                WriteByte((byte)'"');
                _inStringSegment = false;
            }
        }
    }
}
