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
        private int _segmentKind;
        private char _pendingHighSurrogate;
        private byte _pendingB0;
        private byte _pendingB1;
        private byte _pendingB2;
        private int _pendingByteLen;
        private bool _disposed;
        private const int SegmentNone = 0;
        private const int SegmentUtf16 = 1;
        private const int SegmentUtf8 = 2;
        private const int SegmentBase64 = 3;
        private const string Base64Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";
        private int _chunkPending;
        private int _lastToken;
        private const int LastTokenNone = 0;
        private const int LastTokenStartObject = 1;
        private const int LastTokenStartArray = 2;
        private const int LastTokenEndObject = 3;
        private const int LastTokenEndArray = 4;
        private const int LastTokenPropertyName = 5;
        private const int LastTokenComment = 6;
        private const int LastTokenValue = 7;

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
            if (_output != null)
            {
                if (_chunkPending > 0)
                {
                    _output.Advance(_chunkPending);
                    _chunkPending = 0;
                }
                _memory = Memory<byte>.Empty;
            }
            else if (_stream != null && _streamBuffer != null && _chunkPending > 0)
            {
                _stream.Write(_streamBuffer, 0, _chunkPending);
                _chunkPending = 0;
            }
            if (_bytesPending > 0)
            {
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
            if (_output != null)
            {
                if (_chunkPending > 0)
                {
                    _output.Advance(_chunkPending);
                    _chunkPending = 0;
                }
                _memory = Memory<byte>.Empty;
            }
            else if (_stream != null && _streamBuffer != null && _chunkPending > 0)
            {
                await _stream.WriteAsync(_streamBuffer, 0, _chunkPending, cancellationToken).ConfigureAwait(false);
                _chunkPending = 0;
            }
            if (_bytesPending > 0)
            {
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
            _chunkPending = 0;
            _bytesCommitted = 0;
            _memory = _streamBuffer != null ? _streamBuffer.AsMemory() : Memory<byte>.Empty;
            _depth = 0;
            _justWrotePropertyName = false;
            _hasRootValue = false;
            _inStringSegment = false;
            _segmentKind = SegmentNone;
            _pendingHighSurrogate = '\0';
            _pendingB0 = 0;
            _pendingB1 = 0;
            _pendingB2 = 0;
            _pendingByteLen = 0;
            _lastToken = LastTokenNone;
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
            _chunkPending = 0;
            _bytesCommitted = 0;
            _depth = 0;
            _justWrotePropertyName = false;
            _hasRootValue = false;
            _inStringSegment = false;
            _segmentKind = SegmentNone;
            _pendingHighSurrogate = '\0';
            _pendingB0 = 0;
            _pendingB1 = 0;
            _pendingB2 = 0;
            _pendingByteLen = 0;
            _lastToken = LastTokenNone;
            _stream = null;
            _output = null;
        }

        private Span<byte> GetWritableSpan(int requiredBytes)
        {
            if (_disposed) throw new ObjectDisposedException("Utf8JsonWriter");
            if (_memory.Length - _chunkPending < requiredBytes)
            {
                Grow(requiredBytes);
            }
            return _memory.Span.Slice(_chunkPending, requiredBytes);
        }

        private void Grow(int requiredBytes)
        {
            if (_output != null)
            {
                if (_chunkPending > 0)
                {
                    _output.Advance(_chunkPending);
                    _chunkPending = 0;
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
                if (_chunkPending > 0 && _streamBuffer != null)
                {
                    _stream.Write(_streamBuffer, 0, _chunkPending);
                    _chunkPending = 0;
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
                _chunkPending += s.Length;
                return;
            }
            int byteCount = Encoding.UTF8.GetByteCount(s);
            Span<byte> utf8Dst = GetWritableSpan(byteCount);
            Encoding.UTF8.GetBytes(s.AsSpan(), utf8Dst);
            _bytesPending += byteCount;
            _chunkPending += byteCount;
        }

        private void WriteByte(byte b)
        {
            Span<byte> dst = GetWritableSpan(1);
            dst[0] = b;
            _bytesPending++;
            _chunkPending++;
        }

        private void WriteIndent()
        {
            if (!_options.Indented) return;
            string nl = string.IsNullOrEmpty(_options.NewLine) ? Environment.NewLine : _options.NewLine;
            char ch = _options.IndentCharacter == '\0' ? ' ' : _options.IndentCharacter;
            int sz = _options.IndentSize;
            int spaces = _depth * sz;
            int total = nl.Length + spaces;
            Span<byte> dst = GetWritableSpan(total);
            for (int i = 0; i < nl.Length; i++) dst[i] = (byte)nl[i];
            for (int i = 0; i < spaces; i++) dst[nl.Length + i] = (byte)ch;
            _bytesPending += total;
            _chunkPending += total;
        }

        private void ValidateWritingValue()
        {
            if (_options.SkipValidation) return;
            if (_inStringSegment)
                throw new InvalidOperationException("Cannot write a JSON token while a segmented string is open.");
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
            if (_inStringSegment)
                throw new InvalidOperationException("Cannot write a JSON token while a segmented string is open.");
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

        private void BeforeValue(bool isContainer = false)
        {
            ValidateWritingValue();
            if (_justWrotePropertyName)
            {
                bool afterComment = _lastToken == LastTokenComment;
                _justWrotePropertyName = false;
                if (_depth == 0) _hasRootValue = true;
                if (isContainer && afterComment && _options.Indented) WriteIndent();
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
                if (_options.SkipValidation && _lastToken == LastTokenEndArray)
                {
                    WriteByte((byte)',');
                    if (_options.Indented) WriteIndent();
                }
                else if (_options.Indented && _lastToken == LastTokenComment)
                {
                    WriteIndent();
                }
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
            BeforeValue(isContainer: true);
            PushContainer(true);
            WriteByte((byte)'{');
            _lastToken = LastTokenStartObject;
        }

        public void WriteStartObject(string propertyName) { WritePropertyName(propertyName); WriteStartObject(); }
        public void WriteStartObject(ReadOnlySpan<char> propertyName) { WritePropertyName(propertyName); WriteStartObject(); }
        public void WriteStartObject(ReadOnlySpan<byte> utf8PropertyName) { WritePropertyName(utf8PropertyName); WriteStartObject(); }
        public void WriteStartObject(JsonEncodedText propertyName) { WritePropertyName(propertyName); WriteStartObject(); }

        public void WriteEndObject()
        {
            if (!_options.SkipValidation && (_depth <= 0 || !_inObjectStack[_depth - 1] || _justWrotePropertyName || _inStringSegment))
                throw new InvalidOperationException("No matching WriteStartObject.");
            if (_depth > 0)
            {
                _depth--;
                if (_hasItemsStack[_depth] || (_options.Indented && _lastToken == LastTokenComment)) WriteIndent();
            }
            else if (_options.SkipValidation && _options.Indented)
            {
                WriteIndent();
            }
            WriteByte((byte)'}');
            _lastToken = LastTokenEndObject;
            _justWrotePropertyName = false;
        }

        public void WriteStartArray()
        {
            BeforeValue(isContainer: true);
            PushContainer(false);
            WriteByte((byte)'[');
            _lastToken = LastTokenStartArray;
        }

        public void WriteStartArray(string propertyName) { WritePropertyName(propertyName); WriteStartArray(); }
        public void WriteStartArray(ReadOnlySpan<char> propertyName) { WritePropertyName(propertyName); WriteStartArray(); }
        public void WriteStartArray(ReadOnlySpan<byte> utf8PropertyName) { WritePropertyName(utf8PropertyName); WriteStartArray(); }
        public void WriteStartArray(JsonEncodedText propertyName) { WritePropertyName(propertyName); WriteStartArray(); }

        public void WriteEndArray()
        {
            if (!_options.SkipValidation && (_depth <= 0 || _inObjectStack[_depth - 1] || _inStringSegment))
                throw new InvalidOperationException("No matching WriteStartArray.");
            if (_depth > 0)
            {
                _depth--;
                if (_hasItemsStack[_depth] || (_options.Indented && _lastToken == LastTokenComment)) WriteIndent();
            }
            else if (_options.SkipValidation && _options.Indented)
            {
                WriteIndent();
            }
            WriteByte((byte)']');
            _lastToken = LastTokenEndArray;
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
            ValidateWritingProperty();
            if (_options.SkipValidation && _depth == 0 && _hasRootValue && !_justWrotePropertyName)
                WriteByte((byte)',');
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
            _lastToken = LastTokenPropertyName;
        }

        public void WritePropertyName(ReadOnlySpan<char> propertyName)
        {
            WritePropertyName(new string(propertyName));
        }

        public void WritePropertyName(ReadOnlySpan<byte> utf8PropertyName)
        {
            WritePropertyName(Encoding.UTF8.GetString(utf8PropertyName));
        }

        public void WritePropertyName(JsonEncodedText propertyName)
        {
            ValidateWritingProperty();
            if (_options.SkipValidation && _depth == 0 && _hasRootValue && !_justWrotePropertyName)
                WriteByte((byte)',');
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
            _lastToken = LastTokenPropertyName;
        }

        public void WriteStringValue(string value)
        {
            if (value == null) { WriteNullValue(); return; }
            BeforeValue();
            WriteEncodedStringCore(value);
            _lastToken = LastTokenValue;
        }

        public void WriteStringValue(ReadOnlySpan<char> value)
        {
            BeforeValue();
            WriteEncodedStringCore(new string(value));
            _lastToken = LastTokenValue;
        }

        public void WriteStringValue(ReadOnlySpan<byte> value)
        {
            BeforeValue();
            WriteEncodedStringCore(Encoding.UTF8.GetString(value));
            _lastToken = LastTokenValue;
        }

        public void WriteStringValue(JsonEncodedText value)
        {
            BeforeValue();
            WriteUnescapedStringCore(value.Value);
            _lastToken = LastTokenValue;
        }

        public void WriteStringValue(Guid value)
        {
            BeforeValue();
            WriteUnescapedStringCore(value.ToString());
            _lastToken = LastTokenValue;
        }

        public void WriteStringValue(DateTime value)
        {
            BeforeValue();
            WriteUnescapedStringCore(FormatIso8601(value));
            _lastToken = LastTokenValue;
        }

        public void WriteStringValue(DateTimeOffset value)
        {
            BeforeValue();
            WriteUnescapedStringCore(FormatIso8601(value));
            _lastToken = LastTokenValue;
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

        public void WriteNumberValue(int value) { BeforeValue(); WriteAscii(value.ToString()); _lastToken = LastTokenValue; }
        public void WriteNumberValue(uint value) { BeforeValue(); WriteAscii(value.ToString()); _lastToken = LastTokenValue; }
        public void WriteNumberValue(long value) { BeforeValue(); WriteAscii(value.ToString()); _lastToken = LastTokenValue; }
        public void WriteNumberValue(ulong value) { BeforeValue(); WriteAscii(value.ToString()); _lastToken = LastTokenValue; }
        public void WriteNumberValue(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                throw new ArgumentException("NaN and Infinity are not supported in JSON.", "value");
            BeforeValue();
            WriteAscii(value.ToString());
            _lastToken = LastTokenValue;
        }
        public void WriteNumberValue(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new ArgumentException("NaN and Infinity are not supported in JSON.", "value");
            BeforeValue();
            WriteAscii(value.ToString());
            _lastToken = LastTokenValue;
        }
        public void WriteNumberValue(decimal value) { BeforeValue(); WriteAscii(value.ToString()); _lastToken = LastTokenValue; }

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

        public void WriteBooleanValue(bool value) { BeforeValue(); WriteAscii(value ? "true" : "false"); _lastToken = LastTokenValue; }
        public void WriteBoolean(string propertyName, bool value) { WritePropertyName(propertyName); WriteBooleanValue(value); }
        public void WriteBoolean(ReadOnlySpan<char> propertyName, bool value) { WritePropertyName(propertyName); WriteBooleanValue(value); }
        public void WriteBoolean(ReadOnlySpan<byte> utf8PropertyName, bool value) { WritePropertyName(utf8PropertyName); WriteBooleanValue(value); }
        public void WriteBoolean(JsonEncodedText propertyName, bool value) { WritePropertyName(propertyName); WriteBooleanValue(value); }

        public void WriteNullValue() { BeforeValue(); WriteAscii("null"); _lastToken = LastTokenValue; }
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
            _lastToken = LastTokenValue;
        }

        public void WriteBase64String(string propertyName, ReadOnlySpan<byte> bytes) { WritePropertyName(propertyName); WriteBase64StringValue(bytes); }
        public void WriteBase64String(ReadOnlySpan<char> propertyName, ReadOnlySpan<byte> bytes) { WritePropertyName(propertyName); WriteBase64StringValue(bytes); }
        public void WriteBase64String(ReadOnlySpan<byte> utf8PropertyName, ReadOnlySpan<byte> bytes) { WritePropertyName(utf8PropertyName); WriteBase64StringValue(bytes); }
        public void WriteBase64String(JsonEncodedText propertyName, ReadOnlySpan<byte> bytes) { WritePropertyName(propertyName); WriteBase64StringValue(bytes); }

        private void WriteRawBytes(ReadOnlySpan<byte> bytes)
        {
            if (bytes.IsEmpty) return;
            Span<byte> dst = GetWritableSpan(bytes.Length);
            bytes.CopyTo(dst);
            _bytesPending += bytes.Length;
            _chunkPending += bytes.Length;
        }

        private static void ValidateRawJsonUtf8(ReadOnlySpan<byte> utf8Json)
        {
            if (utf8Json.IsEmpty)
                throw new ArgumentException("JSON raw value cannot be empty.", nameof(utf8Json));
            ValidateUtf8(utf8Json);
            var reader = new Utf8JsonReader(utf8Json, new JsonReaderOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = false
            });
            try
            {
                if (!reader.Read())
                    throw new ArgumentException("JSON raw value cannot be empty.", nameof(utf8Json));
                reader.Skip();
                if (reader.Read())
                    throw new JsonException("Unexpected trailing tokens in raw JSON value.");
            }
            catch (JsonException)
            {
                throw;
            }
        }

        private static void ValidateRawJsonUtf8(ReadOnlySequence<byte> utf8Json)
        {
            if (utf8Json.IsEmpty)
                throw new ArgumentException("JSON raw value cannot be empty.", nameof(utf8Json));
            if (utf8Json.Length >= int.MaxValue)
                throw new ArgumentException("JSON raw value is too large.", nameof(utf8Json));
            foreach (ReadOnlyMemory<byte> seg in utf8Json)
            {
                ValidateUtf8(seg.Span);
            }
            var reader = new Utf8JsonReader(utf8Json, new JsonReaderOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = false
            });
            if (!reader.Read())
                throw new ArgumentException("JSON raw value cannot be empty.", nameof(utf8Json));
            reader.Skip();
            if (reader.Read())
                throw new JsonException("Unexpected trailing tokens in raw JSON value.");
        }

        public void WriteRawValue(string json, bool skipInputValidation = false)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            WriteRawValue(json.AsSpan(), skipInputValidation);
        }

        public void WriteRawValue(ReadOnlySpan<char> json, bool skipInputValidation = false)
        {
            if (json.IsEmpty)
                throw new ArgumentException("JSON raw value cannot be empty.", nameof(json));
            if (json.Length > (int.MaxValue / 3))
                throw new ArgumentException("JSON raw value is too large.", nameof(json));
            ValidateUtf16(json);
            byte[] utf8 = Encoding.UTF8.GetBytes(new string(json));
            WriteRawValue(new ReadOnlySpan<byte>(utf8), skipInputValidation);
        }

        public void WriteRawValue(ReadOnlySpan<byte> utf8Json, bool skipInputValidation = false)
        {
            if (_disposed) throw new ObjectDisposedException("Utf8JsonWriter");
            if (utf8Json.IsEmpty)
                throw new ArgumentException("JSON raw value cannot be empty.", nameof(utf8Json));
            if (!skipInputValidation)
            {
                ValidateRawJsonUtf8(utf8Json);
            }
            BeforeValue();
            WriteRawBytes(utf8Json);
            _lastToken = LastTokenValue;
        }

        public void WriteRawValue(ReadOnlySequence<byte> utf8Json, bool skipInputValidation = false)
        {
            if (_disposed) throw new ObjectDisposedException("Utf8JsonWriter");
            if (utf8Json.IsEmpty)
                throw new ArgumentException("JSON raw value cannot be empty.", nameof(utf8Json));
            if (utf8Json.Length >= int.MaxValue)
                throw new ArgumentException("JSON raw value is too large.", nameof(utf8Json));
            if (!skipInputValidation)
            {
                ValidateRawJsonUtf8(utf8Json);
            }
            BeforeValue();
            foreach (ReadOnlyMemory<byte> seg in utf8Json)
            {
                WriteRawBytes(seg.Span);
            }
            _lastToken = LastTokenValue;
        }

        public void WriteCommentValue(string value)
        {
            if (value == null) throw new ArgumentNullException("value");
            ValidateUtf16(value.AsSpan());
            if (!_options.SkipValidation && _inStringSegment)
                throw new InvalidOperationException("Cannot write a JSON comment while a segmented string is open.");
            if (value.Contains("*/")) throw new ArgumentException("Comment cannot contain '*/'.", "value");
            if (_options.Indented && _lastToken != LastTokenNone) WriteIndent();
            WriteAscii("/*");
            WriteAscii(value);
            WriteAscii("*/");
            _lastToken = LastTokenComment;
        }

        public void WriteCommentValue(ReadOnlySpan<char> value)
        {
            WriteCommentValue(new string(value));
        }

        public void WriteCommentValue(ReadOnlySpan<byte> value)
        {
            ValidateUtf8(value);
            WriteCommentValue(Encoding.UTF8.GetString(value));
        }

        public void WriteStringValueSegment(ReadOnlySpan<char> value, bool isFinalSegment)
        {
            if (_disposed) throw new ObjectDisposedException("Utf8JsonWriter");
            if (_inStringSegment)
            {
                if (_segmentKind != SegmentNone && _segmentKind != SegmentUtf16)
                    throw new InvalidOperationException("Cannot mix different string segment encodings while a partial sequence is pending.");
            }
            else
            {
                BeforeValue();
                WriteByte((byte)'"');
                _inStringSegment = true;
            }

            var encoder = _options.Encoder ?? Text.Encodings.Web.JavaScriptEncoder.Default;
            int startIdx = 0;

            if (_pendingHighSurrogate != '\0')
            {
                if (value.Length > 0)
                {
                    if (char.IsLowSurrogate(value[0]))
                    {
                        char[] pair = new char[2];
                        pair[0] = _pendingHighSurrogate;
                        pair[1] = value[0];
                        WriteAscii(encoder.Encode(new string(pair)));
                        startIdx = 1;
                    }
                    else
                    {
                        // 孤立前驱高代理：编码为 \uFFFD
                        WriteAscii(encoder.Encode("\uDC00"));
                    }
                    _pendingHighSurrogate = '\0';
                }
                else if (isFinalSegment)
                {
                    WriteAscii(encoder.Encode("\uDC00"));
                    _pendingHighSurrogate = '\0';
                }
            }

            ReadOnlySpan<char> rem = value.Slice(startIdx);
            if (!isFinalSegment && rem.Length > 0 && char.IsHighSurrogate(rem[rem.Length - 1]))
            {
                _pendingHighSurrogate = rem[rem.Length - 1];
                rem = rem.Slice(0, rem.Length - 1);
            }

            if (rem.Length > 0)
            {
                WriteAscii(encoder.Encode(new string(rem)));
            }

            if (isFinalSegment)
            {
                WriteByte((byte)'"');
                _inStringSegment = false;
                _segmentKind = SegmentNone;
                _pendingHighSurrogate = '\0';
                _lastToken = LastTokenValue;
            }
            else
            {
                _segmentKind = _pendingHighSurrogate != '\0' ? SegmentUtf16 : SegmentNone;
            }
        }

        private byte GetCombinedSegmentByte(int idx, int pendingLen, ReadOnlySpan<byte> tail)
        {
            if (idx < pendingLen)
                return idx == 0 ? _pendingB0 : (idx == 1 ? _pendingB1 : _pendingB2);
            return tail[idx - pendingLen];
        }

        public void WriteStringValueSegment(ReadOnlySpan<byte> utf8Value, bool isFinalSegment)
        {
            if (_disposed) throw new ObjectDisposedException("Utf8JsonWriter");
            if (_inStringSegment)
            {
                if (_segmentKind != SegmentNone && _segmentKind != SegmentUtf8)
                    throw new InvalidOperationException("Cannot mix different string segment encodings while a partial sequence is pending.");
            }
            else
            {
                BeforeValue();
                WriteByte((byte)'"');
                _inStringSegment = true;
            }

            int pLen = _pendingByteLen;
            int total = pLen + utf8Value.Length;
            int newPendingLen = 0;
            byte np0 = 0, np1 = 0, np2 = 0;
            StringBuilder sb = total > 0 ? new StringBuilder(total) : null;

            int i = 0;
            while (i < total)
            {
                byte b0 = GetCombinedSegmentByte(i, pLen, utf8Value);
                if (b0 < 0x80)
                {
                    sb.Append((char)b0);
                    i++;
                }
                else if (b0 >= 0xC2 && b0 <= 0xDF)
                {
                    if (i + 1 >= total)
                    {
                        if (!isFinalSegment) { np0 = b0; newPendingLen = 1; break; }
                        sb.Append('\uDC00'); // 标记非法 UTF-8，确保编码器始终输出 \uFFFD
                        i++;
                    }
                    else
                    {
                        byte b1 = GetCombinedSegmentByte(i + 1, pLen, utf8Value);
                        if ((b1 & 0xC0) == 0x80)
                        {
                            sb.Append((char)(((b0 & 0x1F) << 6) | (b1 & 0x3F)));
                            i += 2;
                        }
                        else
                        {
                            sb.Append('\uDC00');
                            i++;
                        }
                    }
                }
                else if (b0 >= 0xE0 && b0 <= 0xEF)
                {
                    byte b1Min = b0 == 0xE0 ? (byte)0xA0 : (byte)0x80;
                    byte b1Max = b0 == 0xED ? (byte)0x9F : (byte)0xBF;
                    if (i + 1 >= total)
                    {
                        if (!isFinalSegment) { np0 = b0; newPendingLen = 1; break; }
                        sb.Append('\uDC00');
                        i++;
                    }
                    else
                    {
                        byte b1 = GetCombinedSegmentByte(i + 1, pLen, utf8Value);
                        if (b1 < b1Min || b1 > b1Max)
                        {
                            sb.Append('\uDC00');
                            i++;
                        }
                        else if (i + 2 >= total)
                        {
                            if (!isFinalSegment) { np0 = b0; np1 = b1; newPendingLen = 2; break; }
                            sb.Append('\uDC00');
                            i += 2;
                        }
                        else
                        {
                            byte b2 = GetCombinedSegmentByte(i + 2, pLen, utf8Value);
                            if ((b2 & 0xC0) == 0x80)
                            {
                                sb.Append((char)(((b0 & 0x0F) << 12) | ((b1 & 0x3F) << 6) | (b2 & 0x3F)));
                                i += 3;
                            }
                            else
                            {
                                sb.Append('\uDC00');
                                i += 2;
                            }
                        }
                    }
                }
                else if (b0 >= 0xF0 && b0 <= 0xF4)
                {
                    byte b1Min = b0 == 0xF0 ? (byte)0x90 : (byte)0x80;
                    byte b1Max = b0 == 0xF4 ? (byte)0x8F : (byte)0xBF;
                    if (i + 1 >= total)
                    {
                        if (!isFinalSegment) { np0 = b0; newPendingLen = 1; break; }
                        sb.Append('\uDC00');
                        i++;
                    }
                    else
                    {
                        byte b1 = GetCombinedSegmentByte(i + 1, pLen, utf8Value);
                        if (b1 < b1Min || b1 > b1Max)
                        {
                            sb.Append('\uDC00');
                            i++;
                        }
                        else if (i + 2 >= total)
                        {
                            if (!isFinalSegment) { np0 = b0; np1 = b1; newPendingLen = 2; break; }
                            sb.Append('\uDC00');
                            i += 2;
                        }
                        else
                        {
                            byte b2 = GetCombinedSegmentByte(i + 2, pLen, utf8Value);
                            if ((b2 & 0xC0) != 0x80)
                            {
                                sb.Append('\uDC00');
                                i += 2;
                            }
                            else if (i + 3 >= total)
                            {
                                if (!isFinalSegment) { np0 = b0; np1 = b1; np2 = b2; newPendingLen = 3; break; }
                                sb.Append('\uDC00');
                                i += 3;
                            }
                            else
                            {
                                byte b3 = GetCombinedSegmentByte(i + 3, pLen, utf8Value);
                                if ((b3 & 0xC0) == 0x80)
                                {
                                    int cp = ((b0 & 0x07) << 18) | ((b1 & 0x3F) << 12) | ((b2 & 0x3F) << 6) | (b3 & 0x3F);
                                    int adj = cp - 0x10000;
                                    sb.Append((char)(0xD800 + (adj >> 10)));
                                    sb.Append((char)(0xDC00 + (adj & 0x3FF)));
                                    i += 4;
                                }
                                else
                                {
                                    sb.Append('\uDC00');
                                    i += 3;
                                }
                            }
                        }
                    }
                }
                else
                {
                    sb.Append('\uDC00');
                    i++;
                }
            }

            _pendingB0 = np0;
            _pendingB1 = np1;
            _pendingB2 = np2;
            _pendingByteLen = newPendingLen;

            if (sb != null && sb.Length > 0)
            {
                var encoder = _options.Encoder ?? Text.Encodings.Web.JavaScriptEncoder.Default;
                WriteAscii(encoder.Encode(sb.ToString()));
            }

            if (isFinalSegment)
            {
                WriteByte((byte)'"');
                _inStringSegment = false;
                _segmentKind = SegmentNone;
                _pendingByteLen = 0;
                _lastToken = LastTokenValue;
            }
            else
            {
                _segmentKind = _pendingByteLen > 0 ? SegmentUtf8 : SegmentNone;
            }
        }

        public void WriteBase64StringSegment(ReadOnlySpan<byte> bytes, bool isFinalSegment)
        {
            if (_disposed) throw new ObjectDisposedException("Utf8JsonWriter");
            if (_inStringSegment)
            {
                if (_segmentKind != SegmentNone && _segmentKind != SegmentBase64)
                    throw new InvalidOperationException("Cannot mix different string segment encodings while a partial sequence is pending.");
            }
            else
            {
                BeforeValue();
                WriteByte((byte)'"');
                _inStringSegment = true;
            }

            int pLen = _pendingByteLen;
            int total = pLen + bytes.Length;
            int fullBytes = (total / 3) * 3;
            int i = 0;
            while (i < fullBytes)
            {
                byte b0 = GetCombinedSegmentByte(i, pLen, bytes);
                byte b1 = GetCombinedSegmentByte(i + 1, pLen, bytes);
                byte b2 = GetCombinedSegmentByte(i + 2, pLen, bytes);
                WriteByte((byte)Base64Alphabet[b0 >> 2]);
                WriteByte((byte)Base64Alphabet[((b0 & 0x03) << 4) | (b1 >> 4)]);
                WriteByte((byte)Base64Alphabet[((b1 & 0x0F) << 2) | (b2 >> 6)]);
                WriteByte((byte)Base64Alphabet[b2 & 0x3F]);
                i += 3;
            }

            int rem = total - fullBytes;
            if (isFinalSegment)
            {
                if (rem == 1)
                {
                    byte b0 = GetCombinedSegmentByte(fullBytes, pLen, bytes);
                    WriteByte((byte)Base64Alphabet[b0 >> 2]);
                    WriteByte((byte)Base64Alphabet[(b0 & 0x03) << 4]);
                    WriteByte((byte)'=');
                    WriteByte((byte)'=');
                }
                else if (rem == 2)
                {
                    byte b0 = GetCombinedSegmentByte(fullBytes, pLen, bytes);
                    byte b1 = GetCombinedSegmentByte(fullBytes + 1, pLen, bytes);
                    WriteByte((byte)Base64Alphabet[b0 >> 2]);
                    WriteByte((byte)Base64Alphabet[((b0 & 0x03) << 4) | (b1 >> 4)]);
                    WriteByte((byte)Base64Alphabet[(b1 & 0x0F) << 2]);
                    WriteByte((byte)'=');
                }
                WriteByte((byte)'"');
                _inStringSegment = false;
                _segmentKind = SegmentNone;
                _pendingByteLen = 0;
                _lastToken = LastTokenValue;
            }
            else
            {
                _pendingB0 = rem >= 1 ? GetCombinedSegmentByte(fullBytes, pLen, bytes) : (byte)0;
                _pendingB1 = rem >= 2 ? GetCombinedSegmentByte(fullBytes + 1, pLen, bytes) : (byte)0;
                _pendingByteLen = rem;
                _segmentKind = rem > 0 ? SegmentBase64 : SegmentNone;
            }
        }
    }
}
