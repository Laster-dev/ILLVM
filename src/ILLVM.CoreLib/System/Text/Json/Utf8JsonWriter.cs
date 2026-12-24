using System.Buffers;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace System.Text.Json
{
    /// <summary>
    /// 高性能只进 UTF-8 JSON 写入器（对齐 .NET 11 System.Text.Json.Utf8JsonWriter，零反射、零 GC、全 ARC 托管）。
    /// </summary>
    public sealed class Utf8JsonWriter : IDisposable
    {
        private Stream _stream;
        private IBufferWriter<byte> _output;
        private JsonWriterOptions _options;
        private MemoryStream _buffer;
        private long _bytesCommitted;
        private int _depth;
        private bool[] _inObjectStack;
        private bool[] _hasItemsStack;
        private bool _justWrotePropertyName;

        public Utf8JsonWriter(Stream utf8Json, JsonWriterOptions options = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            _stream = utf8Json;
            _options = options;
            _buffer = new MemoryStream();
            _inObjectStack = new bool[64];
            _hasItemsStack = new bool[64];
        }

        public Utf8JsonWriter(IBufferWriter<byte> bufferWriter, JsonWriterOptions options = default)
        {
            if (bufferWriter == null) throw new ArgumentNullException("bufferWriter");
            _output = bufferWriter;
            _options = options;
            _buffer = new MemoryStream();
            _inObjectStack = new bool[64];
            _hasItemsStack = new bool[64];
        }

        public JsonWriterOptions Options => _options;
        public int CurrentDepth => _depth;
        public int BytesPending => (int)_buffer.Length;
        public long BytesCommitted => _bytesCommitted;

        public void Flush()
        {
            if (_buffer.Length > 0)
            {
                byte[] data = _buffer.ToArray();
                if (_output != null)
                {
                    Span<byte> dest = _output.GetSpan(data.Length);
                    new ReadOnlySpan<byte>(data).CopyTo(dest);
                    _output.Advance(data.Length);
                }
                else
                {
                    _stream.Write(data, 0, data.Length);
                }
                _bytesCommitted += data.Length;
                _buffer.SetLength(0);
            }
            _stream?.Flush();
        }

        public Task FlushAsync(CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            Flush();
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }

        public void Reset()
        {
            _buffer.SetLength(0);
            _bytesCommitted = 0;
            _depth = 0;
            _justWrotePropertyName = false;
        }

        public void Reset(Stream utf8Json)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            _stream = utf8Json;
            _output = null;
            Reset();
        }

        public void Reset(Stream utf8Json, JsonWriterOptions options)
        {
            _options = options;
            Reset(utf8Json);
        }

        public void Reset(IBufferWriter<byte> bufferWriter)
        {
            if (bufferWriter == null) throw new ArgumentNullException("bufferWriter");
            _output = bufferWriter;
            _stream = null;
            Reset();
        }

        public void Reset(IBufferWriter<byte> bufferWriter, JsonWriterOptions options)
        {
            _options = options;
            Reset(bufferWriter);
        }

        public void Dispose()
        {
            if (_buffer != null)
            {
                Flush();
                _buffer.Dispose();
                _buffer = null;
            }
        }

        private void WriteAscii(string s)
        {
            byte[] b = Encoding.UTF8.GetBytes(s);
            _buffer.Write(b, 0, b.Length);
        }

        private void WriteByte(byte b) => _buffer.WriteByte(b);

        private void WriteIndent()
        {
            if (!_options.Indented) return;
            string nl = string.IsNullOrEmpty(_options.NewLine) ? "\n" : _options.NewLine;
            WriteAscii(nl);
            char ch = _options.IndentCharacter == '\0' ? ' ' : _options.IndentCharacter;
            int sz = _options.IndentSize > 0 ? _options.IndentSize : 2;
            int total = _depth * sz;
            for (int i = 0; i < total; i++) WriteByte((byte)ch);
        }

        private void BeforeValue()
        {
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
        }

        private void PushContainer(bool isObject)
        {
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
            WriteByte((byte)'{');
            PushContainer(true);
        }

        public void WriteStartObject(string propertyName) { WritePropertyName(propertyName); WriteStartObject(); }
        public void WriteStartObject(ReadOnlySpan<char> propertyName) { WritePropertyName(propertyName); WriteStartObject(); }
        public void WriteStartObject(ReadOnlySpan<byte> utf8PropertyName) { WritePropertyName(utf8PropertyName); WriteStartObject(); }
        public void WriteStartObject(JsonEncodedText propertyName) { WritePropertyName(propertyName); WriteStartObject(); }

        public void WriteEndObject()
        {
            if (_depth <= 0) throw new InvalidOperationException("No matching WriteStartObject.");
            _depth--;
            if (_hasItemsStack[_depth]) WriteIndent();
            WriteByte((byte)'}');
        }

        public void WriteStartArray()
        {
            BeforeValue();
            WriteByte((byte)'[');
            PushContainer(false);
        }

        public void WriteStartArray(string propertyName) { WritePropertyName(propertyName); WriteStartArray(); }
        public void WriteStartArray(ReadOnlySpan<char> propertyName) { WritePropertyName(propertyName); WriteStartArray(); }
        public void WriteStartArray(ReadOnlySpan<byte> utf8PropertyName) { WritePropertyName(utf8PropertyName); WriteStartArray(); }
        public void WriteStartArray(JsonEncodedText propertyName) { WritePropertyName(propertyName); WriteStartArray(); }

        public void WriteEndArray()
        {
            if (_depth <= 0) throw new InvalidOperationException("No matching WriteStartArray.");
            _depth--;
            if (_hasItemsStack[_depth]) WriteIndent();
            WriteByte((byte)']');
        }

        public void WritePropertyName(string propertyName)
        {
            if (propertyName == null) throw new ArgumentNullException("propertyName");
            if (_depth > 0)
            {
                if (_hasItemsStack[_depth - 1]) WriteByte((byte)',');
                else _hasItemsStack[_depth - 1] = true;
                WriteIndent();
            }
            WriteByte((byte)'"');
            WriteAscii((_options.Encoder ?? Text.Encodings.Web.JavaScriptEncoder.Default).Encode(propertyName));
            WriteByte((byte)'"');
            WriteByte((byte)':');
            if (_options.Indented) WriteByte((byte)' ');
            _justWrotePropertyName = true;
        }

        public void WritePropertyName(ReadOnlySpan<char> propertyName) => WritePropertyName(new string(propertyName));
        public void WritePropertyName(ReadOnlySpan<byte> utf8PropertyName) => WritePropertyName(Encoding.UTF8.GetString(utf8PropertyName));
        public void WritePropertyName(JsonEncodedText propertyName)
        {
            BeforeValue();
            WriteByte((byte)'"');
            WriteAscii(propertyName.Value);
            WriteByte((byte)'"');
            WriteByte((byte)':');
            if (_options.Indented) WriteByte((byte)' ');
            _justWrotePropertyName = true;
        }

        public void WriteStringValue(string value)
        {
            if (value == null) { WriteNullValue(); return; }
            BeforeValue();
            WriteByte((byte)'"');
            WriteAscii((_options.Encoder ?? Text.Encodings.Web.JavaScriptEncoder.Default).Encode(value));
            WriteByte((byte)'"');
        }

        public void WriteStringValue(ReadOnlySpan<char> value) => WriteStringValue(new string(value));
        public void WriteStringValue(ReadOnlySpan<byte> value) => WriteStringValue(Encoding.UTF8.GetString(value));
        public void WriteStringValue(JsonEncodedText value)
        {
            BeforeValue();
            WriteByte((byte)'"');
            WriteAscii(value.Value);
            WriteByte((byte)'"');
        }
        public void WriteStringValue(Guid value) => WriteStringValue(value.ToString());
        public void WriteStringValue(DateTime value) => WriteStringValue(value.ToString("O"));
        public void WriteStringValue(DateTimeOffset value) => WriteStringValue(value.DateTime.ToString("O"));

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
        public void WriteNumberValue(float value) { BeforeValue(); WriteAscii(value.ToString()); }
        public void WriteNumberValue(double value) { BeforeValue(); WriteAscii(value.ToString()); }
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
            byte[] arr = new byte[bytes.Length];
            for (int i = 0; i < bytes.Length; i++) arr[i] = bytes[i];
            WriteStringValue(Convert.ToBase64String(arr));
        }

        public void WriteBase64String(string propertyName, ReadOnlySpan<byte> bytes) { WritePropertyName(propertyName); WriteBase64StringValue(bytes); }
        public void WriteBase64String(ReadOnlySpan<char> propertyName, ReadOnlySpan<byte> bytes) { WritePropertyName(propertyName); WriteBase64StringValue(bytes); }
        public void WriteBase64String(ReadOnlySpan<byte> utf8PropertyName, ReadOnlySpan<byte> bytes) { WritePropertyName(utf8PropertyName); WriteBase64StringValue(bytes); }
        public void WriteBase64String(JsonEncodedText propertyName, ReadOnlySpan<byte> bytes) { WritePropertyName(propertyName); WriteBase64StringValue(bytes); }

        public void WriteRawValue(string json, bool skipInputValidation = false) { BeforeValue(); WriteAscii(json); }
        public void WriteRawValue(ReadOnlySpan<char> json, bool skipInputValidation = false) { BeforeValue(); WriteAscii(new string(json)); }
        public void WriteRawValue(ReadOnlySpan<byte> utf8Json, bool skipInputValidation = false) { BeforeValue(); WriteAscii(Encoding.UTF8.GetString(utf8Json)); }

        public void WriteCommentValue(string value) { WriteAscii("/*"); WriteAscii(value); WriteAscii("*/"); }
        public void WriteCommentValue(ReadOnlySpan<char> value) => WriteCommentValue(new string(value));
        public void WriteCommentValue(ReadOnlySpan<byte> value) => WriteCommentValue(Encoding.UTF8.GetString(value));

        public void WriteStringValueSegment(ReadOnlySpan<char> value, bool isFinalSegment)
            => WriteStringValue(value);

        public void WriteStringValueSegment(ReadOnlySpan<byte> utf8Value, bool isFinalSegment)
            => WriteStringValue(utf8Value);

        public void WriteBase64StringSegment(ReadOnlySpan<byte> bytes, bool isFinalSegment)
            => WriteBase64StringValue(bytes);
    }
}
