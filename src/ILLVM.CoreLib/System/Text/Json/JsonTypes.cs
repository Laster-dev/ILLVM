using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace System.Text.Json
{
    public enum JsonValueKind : byte
    {
        Undefined = 0,
        Object = 1,
        Array = 2,
        String = 3,
        Number = 4,
        True = 5,
        False = 6,
        Null = 7
    }

    public enum JsonTokenType : byte
    {
        None = 0,
        StartObject = 1,
        EndObject = 2,
        StartArray = 3,
        EndArray = 4,
        PropertyName = 5,
        Comment = 6,
        String = 7,
        Number = 8,
        True = 9,
        False = 10,
        Null = 11
    }

    public enum JsonCommentHandling : byte
    {
        Disallow = 0,
        Skip = 1,
        Allow = 2
    }

    public class JsonException : Exception
    {
        public long? LineNumber { get; }
        public long? BytePositionInLine { get; }
        public string Path { get; }

        public JsonException() : base("Invalid JSON.") { }
        public JsonException(string message) : base(message) { }
        public JsonException(string message, Exception innerException) : base(message) { _ = innerException; }
        public JsonException(string message, string path, long? lineNumber, long? bytePositionInLine) : base(message)
        {
            Path = path;
            LineNumber = lineNumber;
            BytePositionInLine = bytePositionInLine;
        }
        public JsonException(string message, string path, long? lineNumber, long? bytePositionInLine, Exception innerException) : this(message, path, lineNumber, bytePositionInLine)
        {
            _ = innerException;
        }
        public override string Message => base.Message;

        [Obsolete("This API supports obsolete formatter-based serialization.", DiagnosticId = "SYSLIB0051")]
        public override void GetObjectData(Runtime.Serialization.SerializationInfo info, Runtime.Serialization.StreamingContext context)
        {
            if (info == null) throw new ArgumentNullException("info");
            info.AddValue("LineNumber", LineNumber);
            info.AddValue("BytePositionInLine", BytePositionInLine);
            info.AddValue("Path", Path);
        }
    }

    public struct JsonDocumentOptions
    {
        public bool AllowDuplicateProperties { get; set; }
        public bool AllowTrailingCommas { get; set; }
        public JsonCommentHandling CommentHandling { get; set; }
        public int MaxDepth { get; set; }
    }

    public struct JsonWriterOptions : IEquatable<JsonWriterOptions>
    {
        private int _maxDepth;
        private int _indentSizePlusOne;
        private char _indentCharacter;
        private string _newLine;

        public Text.Encodings.Web.JavaScriptEncoder Encoder { get; set; }
        public bool Indented { get; set; }
        public char IndentCharacter
        {
            get => _indentCharacter == '\0' ? ' ' : _indentCharacter;
            set
            {
                if (value != ' ' && value != '\t') throw new ArgumentOutOfRangeException(nameof(value));
                _indentCharacter = value;
            }
        }
        public int IndentSize
        {
            get => _indentSizePlusOne == 0 ? 2 : _indentSizePlusOne - 1;
            set
            {
                if (value < 0 || value > 127) throw new ArgumentOutOfRangeException(nameof(value));
                _indentSizePlusOne = value + 1;
            }
        }
        public bool SkipValidation { get; set; }
        public int MaxDepth
        {
            get => _maxDepth;
            set
            {
                if (value < 0) throw new ArgumentOutOfRangeException(nameof(value));
                _maxDepth = value;
            }
        }
        public string NewLine
        {
            get => _newLine ?? Environment.NewLine;
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(value));
                if (value != "\n" && value != "\r\n") throw new ArgumentOutOfRangeException(nameof(value));
                _newLine = value;
            }
        }

        public bool Equals(JsonWriterOptions other)
            => ReferenceEquals(Encoder, other.Encoder)
            && Indented == other.Indented
            && IndentCharacter == other.IndentCharacter
            && IndentSize == other.IndentSize
            && SkipValidation == other.SkipValidation
            && MaxDepth == other.MaxDepth
            && NewLine == other.NewLine;

        public override bool Equals(object obj) => obj is JsonWriterOptions other && Equals(other);

        public override int GetHashCode()
            => HashCode.Combine(Encoder, Indented, IndentCharacter, IndentSize, SkipValidation, MaxDepth, NewLine);
    }

    public readonly struct JsonEncodedText : IEquatable<JsonEncodedText>
    {
        private readonly string _value;
        private readonly byte[] _utf8;

        private JsonEncodedText(string value, byte[] utf8)
        {
            _value = value;
            _utf8 = utf8;
        }

        public string Value => _value ?? string.Empty;
        public ReadOnlySpan<byte> EncodedUtf8Bytes => _utf8 == null ? ReadOnlySpan<byte>.Empty : new ReadOnlySpan<byte>(_utf8);

        public static JsonEncodedText Encode(string value)
            => Encode(value, Text.Encodings.Web.JavaScriptEncoder.Default);

        public static JsonEncodedText Encode(string value, Text.Encodings.Web.JavaScriptEncoder encoder)
        {
            if (value == null) throw new ArgumentNullException("value");
            ValidateUtf16(value.AsSpan());
            var enc = encoder ?? Text.Encodings.Web.JavaScriptEncoder.Default;
            string escaped = enc.Encode(value);
            return new JsonEncodedText(escaped, Encoding.UTF8.GetBytes(escaped));
        }

        public static JsonEncodedText Encode(ReadOnlySpan<char> value)
            => Encode(value, Text.Encodings.Web.JavaScriptEncoder.Default);

        public static JsonEncodedText Encode(ReadOnlySpan<char> value, Text.Encodings.Web.JavaScriptEncoder encoder)
        {
            ValidateUtf16(value);
            var enc = encoder ?? Text.Encodings.Web.JavaScriptEncoder.Default;
            string escaped = enc.Encode(new string(value));
            return new JsonEncodedText(escaped, Encoding.UTF8.GetBytes(escaped));
        }

        private static void ValidateUtf16(ReadOnlySpan<char> value)
        {
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 >= value.Length || !char.IsLowSurrogate(value[i + 1]))
                        throw new ArgumentException("Invalid UTF-16 surrogate.", nameof(value));
                    i++;
                }
                else if (char.IsLowSurrogate(c))
                {
                    throw new ArgumentException("Invalid UTF-16 surrogate.", nameof(value));
                }
            }
        }

        public static JsonEncodedText Encode(ReadOnlySpan<byte> utf8Value)
            => Encode(Encoding.UTF8.GetString(utf8Value));

        public static JsonEncodedText Encode(ReadOnlySpan<byte> utf8Value, Text.Encodings.Web.JavaScriptEncoder encoder)
            => Encode(Encoding.UTF8.GetString(utf8Value), encoder);

        public bool Equals(JsonEncodedText other) => _value == other._value;
        public override bool Equals(object obj) => obj is JsonEncodedText other && Equals(other);
        public override int GetHashCode() => _value == null ? 0 : _value.GetHashCode();
        public override string ToString() => Value;
    }

    internal static class JsonEscapeHelper
    {
        public static string EscapeStringContent(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u00");
                            sb.Append(ToHex((c >> 4) & 0xF));
                            sb.Append(ToHex(c & 0xF));
                        }
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }

        private static char ToHex(int v) => (char)(v < 10 ? ('0' + v) : ('A' + v - 10));
    }

    public readonly struct JsonProperty
    {
        private readonly string _name;
        private readonly JsonElement _value;

        internal JsonProperty(string name, JsonElement value)
        {
            _name = name;
            _value = value;
        }

        public string Name => _name ?? string.Empty;
        public JsonElement Value => _value;

        public bool NameEquals(string text) => text != null && Name == text;
        public bool NameEquals(ReadOnlySpan<char> text) => Name == new string(text);
        public bool NameEquals(ReadOnlySpan<byte> utf8Text) => Name == Encoding.UTF8.GetString(utf8Text);

        public void WriteTo(Utf8JsonWriter writer)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            writer.WritePropertyName(Name);
            _value.WriteTo(writer);
        }

        public override string ToString() => "\"" + JsonEscapeHelper.EscapeStringContent(Name) + "\":" + _value.GetRawText();
    }

    public struct JsonReaderOptions : IEquatable<JsonReaderOptions>
    {
        private JsonCommentHandling _commentHandling;
        private int _maxDepth;

        public bool AllowMultipleValues { get; set; }
        public bool AllowTrailingCommas { get; set; }
        public JsonCommentHandling CommentHandling
        {
            get => _commentHandling;
            set
            {
                if (value > JsonCommentHandling.Allow)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _commentHandling = value;
            }
        }
        public int MaxDepth
        {
            get => _maxDepth;
            set
            {
                if (value < 0)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _maxDepth = value;
            }
        }

        public bool Equals(JsonReaderOptions other)
            => AllowMultipleValues == other.AllowMultipleValues
            && AllowTrailingCommas == other.AllowTrailingCommas
            && _commentHandling == other._commentHandling
            && _maxDepth == other._maxDepth;

        public override bool Equals(object obj) => obj is JsonReaderOptions other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(AllowMultipleValues, AllowTrailingCommas, _commentHandling, _maxDepth);
    }

    public readonly struct JsonReaderState
    {
        private readonly JsonReaderOptions _options;

        public JsonReaderState(JsonReaderOptions options = default)
        {
            _options = options;
        }

        public JsonReaderOptions Options => _options;
    }

    public abstract class JsonNamingPolicy
    {
        public static JsonNamingPolicy CamelCase { get; } = new CamelCaseNamingPolicy();
        public static JsonNamingPolicy KebabCaseLower { get; } = new SeparatorNamingPolicy('-', upper: false);
        public static JsonNamingPolicy KebabCaseUpper { get; } = new SeparatorNamingPolicy('-', upper: true);
        public static JsonNamingPolicy PascalCase { get; } = new PascalCaseNamingPolicy();
        public static JsonNamingPolicy SnakeCaseLower { get; } = new SeparatorNamingPolicy('_', upper: false);
        public static JsonNamingPolicy SnakeCaseUpper { get; } = new SeparatorNamingPolicy('_', upper: true);

        protected JsonNamingPolicy() { }

        public abstract string ConvertName(string name);

        private sealed class CamelCaseNamingPolicy : JsonNamingPolicy
        {
            public override string ConvertName(string name)
            {
                if (string.IsNullOrEmpty(name) || !char.IsUpper(name[0])) return name;
                char[] chars = name.ToCharArray();
                chars[0] = char.ToLowerInvariant(chars[0]);
                return new string(chars);
            }
        }

        private sealed class PascalCaseNamingPolicy : JsonNamingPolicy
        {
            public override string ConvertName(string name)
            {
                if (string.IsNullOrEmpty(name) || !char.IsLower(name[0])) return name;
                char[] chars = name.ToCharArray();
                chars[0] = char.ToUpperInvariant(chars[0]);
                return new string(chars);
            }
        }

        private sealed class SeparatorNamingPolicy : JsonNamingPolicy
        {
            private readonly char _separator;
            private readonly bool _upper;

            public SeparatorNamingPolicy(char separator, bool upper)
            {
                _separator = separator;
                _upper = upper;
            }

            public override string ConvertName(string name)
            {
                if (string.IsNullOrEmpty(name)) return name;
                var sb = new StringBuilder(name.Length + 4);
                for (int i = 0; i < name.Length; i++)
                {
                    char c = name[i];
                    if (char.IsUpper(c))
                    {
                        if (i > 0 && char.IsLetterOrDigit(name[i - 1]))
                        {
                            sb.Append(_separator);
                        }
                        sb.Append(_upper ? c : char.ToLowerInvariant(c));
                    }
                    else
                    {
                        sb.Append(_upper ? char.ToUpperInvariant(c) : c);
                    }
                }
                return sb.ToString();
            }
        }
    }

    /// <summary>
    /// 零分配只进 UTF-8 JSON 词法分析器（支持 RFC 8259 核心 Token 扫描）。
    /// </summary>
    public ref struct Utf8JsonReader
    {
        private readonly ReadOnlySpan<byte> _buffer;
        private readonly ReadOnlySequence<byte> _valueSequence;
        private readonly byte[] _ownedBuffer;
        private readonly bool _isFinalBlock;
        private readonly JsonReaderState _state;
        private int _pos;
        private int _tokenStart;
        private int _tokenLen;
        private JsonTokenType _tokenType;
        private int _depth;
        private bool _valueIsEscaped;

        public Utf8JsonReader(ReadOnlySpan<byte> jsonData, bool isFinalBlock = true)
            : this(jsonData, isFinalBlock, default)
        {
        }

        public Utf8JsonReader(ReadOnlySpan<byte> jsonData, JsonReaderOptions options)
            : this(jsonData, true, new JsonReaderState(options))
        {
        }

        public Utf8JsonReader(ReadOnlySpan<byte> jsonData, bool isFinalBlock, JsonReaderState state)
        {
            _buffer = jsonData;
            _valueSequence = default;
            _ownedBuffer = null;
            _isFinalBlock = isFinalBlock;
            if (state.Options.MaxDepth == 0)
            {
                var opts = state.Options;
                opts.MaxDepth = 64;
                state = new JsonReaderState(opts);
            }
            _state = state;
            _pos = 0;
            _tokenStart = 0;
            _tokenLen = 0;
            _tokenType = JsonTokenType.None;
            _depth = 0;
            _valueIsEscaped = false;
        }

        public Utf8JsonReader(ReadOnlySequence<byte> jsonData, JsonReaderOptions options)
            : this(jsonData, true, new JsonReaderState(options))
        {
        }

        public Utf8JsonReader(ReadOnlySequence<byte> jsonData, bool isFinalBlock, JsonReaderState state)
        {
            byte[] flat = jsonData.ToArray();
            _buffer = flat;
            _valueSequence = new ReadOnlySequence<byte>(flat);
            _ownedBuffer = flat;
            _isFinalBlock = isFinalBlock;
            if (state.Options.MaxDepth == 0)
            {
                var opts = state.Options;
                opts.MaxDepth = 64;
                state = new JsonReaderState(opts);
            }
            _state = state;
            _pos = 0;
            _tokenStart = 0;
            _tokenLen = 0;
            _tokenType = JsonTokenType.None;
            _depth = 0;
            _valueIsEscaped = false;
        }

        public JsonTokenType TokenType => _tokenType;
        public int CurrentDepth => _depth;
        public long BytesConsumed => _pos;
        public long TokenStartIndex => _tokenStart;
        public ReadOnlySpan<byte> ValueSpan => _buffer.Slice(_tokenStart, _tokenLen);
        public JsonReaderState CurrentState => _state;
        public bool HasValueSequence => false;
        public bool IsFinalBlock => _isFinalBlock;
        public bool ValueIsEscaped => _valueIsEscaped;
        public ReadOnlySequence<byte> ValueSequence => _valueSequence;
        public SequencePosition Position
            => _valueSequence.IsEmpty ? _valueSequence.Start : _valueSequence.GetPosition(_pos);

        public bool Read()
        {
            _valueIsEscaped = false;
            if (!SkipTriviaAndComments(out bool readComment)) return false;
            if (readComment) return true;

            byte b = _buffer[_pos];
            if (b == (byte)',')
            {
                _pos++;
                if (!SkipTriviaAndComments(out readComment))
                    throw new JsonException("Unexpected end of JSON after comma.");
                if (readComment) return true;
                b = _buffer[_pos];
                if ((b == (byte)'}' || b == (byte)']') && !_state.Options.AllowTrailingCommas)
                    throw new JsonException("Trailing comma is not allowed.");
            }
            if (b == (byte)':')
            {
                _pos++;
                if (!SkipTriviaAndComments(out readComment))
                    throw new JsonException("Unexpected end of JSON after colon.");
                if (readComment) return true;
                b = _buffer[_pos];
            }

            _tokenStart = _pos;
            switch (b)
            {
                case (byte)'{':
                    _pos++;
                    _tokenLen = 1;
                    _tokenType = JsonTokenType.StartObject;
                    _depth++;
                    return true;
                case (byte)'}':
                    _pos++;
                    _tokenLen = 1;
                    _tokenType = JsonTokenType.EndObject;
                    if (_depth > 0) _depth--;
                    return true;
                case (byte)'[':
                    _pos++;
                    _tokenLen = 1;
                    _tokenType = JsonTokenType.StartArray;
                    _depth++;
                    return true;
                case (byte)']':
                    _pos++;
                    _tokenLen = 1;
                    _tokenType = JsonTokenType.EndArray;
                    if (_depth > 0) _depth--;
                    return true;
                case (byte)'"':
                    ReadStringToken();
                    int look = _pos;
                    while (look < _buffer.Length && IsWs(_buffer[look])) look++;
                    if (look < _buffer.Length && _buffer[look] == (byte)':')
                    {
                        _tokenType = JsonTokenType.PropertyName;
                    }
                    else
                    {
                        _tokenType = JsonTokenType.String;
                    }
                    return true;
                case (byte)'t':
                    ExpectLiteral("true");
                    _tokenType = JsonTokenType.True;
                    return true;
                case (byte)'f':
                    ExpectLiteral("false");
                    _tokenType = JsonTokenType.False;
                    return true;
                case (byte)'n':
                    ExpectLiteral("null");
                    _tokenType = JsonTokenType.Null;
                    return true;
                default:
                    if (b == (byte)'-' || (b >= (byte)'0' && b <= (byte)'9'))
                    {
                        ReadNumberToken();
                        _tokenType = JsonTokenType.Number;
                        return true;
                    }
                    throw new JsonException("Unexpected JSON token.");
            }
        }

        public void Skip()
        {
            if (_tokenType == JsonTokenType.PropertyName) Read();
            if (_tokenType == JsonTokenType.StartObject || _tokenType == JsonTokenType.StartArray)
            {
                int targetDepth = _depth - 1;
                while (Read() && _depth > targetDepth) { }
            }
        }

        public bool TrySkip()
        {
            try
            {
                if (_tokenType == JsonTokenType.PropertyName && !Read()) return false;
                if (_tokenType == JsonTokenType.StartObject || _tokenType == JsonTokenType.StartArray)
                {
                    int targetDepth = _depth - 1;
                    while (_depth > targetDepth)
                    {
                        if (!Read()) return false;
                    }
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        public string GetString()
        {
            if (_tokenType == JsonTokenType.Null) return null;
            if (_tokenType != JsonTokenType.String && _tokenType != JsonTokenType.PropertyName)
                throw new InvalidOperationException("Current token is not a string.");
            string raw = Encoding.UTF8.GetString(ValueSpan);
            return _valueIsEscaped ? JsonParser.UnescapeString(raw) : raw;
        }

        public string GetComment()
        {
            if (_tokenType != JsonTokenType.Comment)
                throw new InvalidOperationException("Current token is not a comment.");
            return Encoding.UTF8.GetString(ValueSpan);
        }

        public int CopyString(Span<byte> utf8Destination)
        {
            if (_tokenType != JsonTokenType.String && _tokenType != JsonTokenType.PropertyName)
                throw new InvalidOperationException("Current token is not a string.");
            byte[] bytes = _valueIsEscaped
                ? Encoding.UTF8.GetBytes(JsonParser.UnescapeString(Encoding.UTF8.GetString(ValueSpan)))
                : ValueSpan.ToArray();
            if (bytes.Length > utf8Destination.Length)
                throw new ArgumentException("Destination buffer is too short.", "utf8Destination");
            for (int i = 0; i < bytes.Length; i++) utf8Destination[i] = bytes[i];
            return bytes.Length;
        }

        public int CopyString(Span<char> destination)
        {
            if (_tokenType != JsonTokenType.String && _tokenType != JsonTokenType.PropertyName)
                throw new InvalidOperationException("Current token is not a string.");
            string s = GetString();
            if (s.Length > destination.Length)
                throw new ArgumentException("Destination buffer is too short.", "destination");
            for (int i = 0; i < s.Length; i++) destination[i] = s[i];
            return s.Length;
        }

        public bool ValueTextEquals(string text)
        {
            if (text == null) return _tokenType == JsonTokenType.Null;
            if (_tokenType != JsonTokenType.String && _tokenType != JsonTokenType.PropertyName)
                throw new InvalidOperationException("Current token is not a string or property name.");
            return GetString() == text;
        }

        public bool ValueTextEquals(ReadOnlySpan<char> text)
            => ValueTextEquals(new string(text));

        public bool ValueTextEquals(ReadOnlySpan<byte> utf8Text)
            => ValueTextEquals(Encoding.UTF8.GetString(utf8Text));

        public bool GetBoolean()
        {
            if (_tokenType == JsonTokenType.True) return true;
            if (_tokenType == JsonTokenType.False) return false;
            throw new InvalidOperationException("Current token is not a boolean.");
        }

        public byte GetByte() => TryGetByte(out byte v) ? v : throw new FormatException("Invalid byte JSON number.");
        public sbyte GetSByte() => TryGetSByte(out sbyte v) ? v : throw new FormatException("Invalid sbyte JSON number.");
        public short GetInt16() => TryGetInt16(out short v) ? v : throw new FormatException("Invalid Int16 JSON number.");
        public ushort GetUInt16() => TryGetUInt16(out ushort v) ? v : throw new FormatException("Invalid UInt16 JSON number.");
        public int GetInt32() => TryGetInt32(out int v) ? v : throw new FormatException("Invalid Int32 JSON number.");
        public uint GetUInt32() => TryGetUInt32(out uint v) ? v : throw new FormatException("Invalid UInt32 JSON number.");
        public long GetInt64() => TryGetInt64(out long v) ? v : throw new FormatException("Invalid Int64 JSON number.");
        public ulong GetUInt64() => TryGetUInt64(out ulong v) ? v : throw new FormatException("Invalid UInt64 JSON number.");
        public float GetSingle() => TryGetSingle(out float v) ? v : throw new FormatException("Invalid Single JSON number.");
        public double GetDouble() => TryGetDouble(out double v) ? v : throw new FormatException("Invalid Double JSON number.");
        public decimal GetDecimal() => TryGetDecimal(out decimal v) ? v : throw new FormatException("Invalid Decimal JSON number.");
        public Guid GetGuid() => TryGetGuid(out Guid v) ? v : throw new FormatException("Invalid Guid JSON string.");
        public DateTime GetDateTime() => TryGetDateTime(out DateTime v) ? v : throw new FormatException("Invalid DateTime JSON string.");
        public DateTimeOffset GetDateTimeOffset() => TryGetDateTimeOffset(out DateTimeOffset v) ? v : throw new FormatException("Invalid DateTimeOffset JSON string.");
        public byte[] GetBytesFromBase64() => TryGetBytesFromBase64(out byte[] v) ? v : throw new FormatException("Invalid Base64 JSON string.");

        public bool TryGetByte(out byte value) { EnsureNumber(); return byte.TryParse(Encoding.UTF8.GetString(ValueSpan), out value); }
        public bool TryGetSByte(out sbyte value) { EnsureNumber(); return sbyte.TryParse(Encoding.UTF8.GetString(ValueSpan), out value); }
        public bool TryGetInt16(out short value) { EnsureNumber(); return short.TryParse(Encoding.UTF8.GetString(ValueSpan), out value); }
        public bool TryGetUInt16(out ushort value) { EnsureNumber(); return ushort.TryParse(Encoding.UTF8.GetString(ValueSpan), out value); }
        public bool TryGetInt32(out int value) { EnsureNumber(); return int.TryParse(Encoding.UTF8.GetString(ValueSpan), out value); }
        public bool TryGetUInt32(out uint value) { EnsureNumber(); return uint.TryParse(Encoding.UTF8.GetString(ValueSpan), out value); }
        public bool TryGetInt64(out long value) { EnsureNumber(); return long.TryParse(Encoding.UTF8.GetString(ValueSpan), out value); }
        public bool TryGetUInt64(out ulong value) { EnsureNumber(); return ulong.TryParse(Encoding.UTF8.GetString(ValueSpan), out value); }
        public bool TryGetSingle(out float value) { EnsureNumber(); return float.TryParse(Encoding.UTF8.GetString(ValueSpan), out value); }
        public bool TryGetDouble(out double value) { EnsureNumber(); return double.TryParse(Encoding.UTF8.GetString(ValueSpan), out value); }
        public bool TryGetDecimal(out decimal value) { EnsureNumber(); return decimal.TryParse(Encoding.UTF8.GetString(ValueSpan), out value); }

        public bool TryGetGuid(out Guid value) { EnsureString(); return Guid.TryParse(GetString(), out value); }
        public bool TryGetDateTime(out DateTime value) { EnsureString(); return DateTime.TryParse(GetString(), out value); }
        public bool TryGetDateTimeOffset(out DateTimeOffset value)
        {
            EnsureString();
            if (DateTime.TryParse(GetString(), out DateTime dt))
            {
                value = new DateTimeOffset(dt, TimeSpan.Zero);
                return true;
            }
            value = default;
            return false;
        }

        public bool TryGetBytesFromBase64(out byte[] value)
        {
            EnsureString();
            try { value = Convert.FromBase64String(GetString()); return true; }
            catch { value = null; return false; }
        }

        private void EnsureNumber()
        {
            if (_tokenType != JsonTokenType.Number)
                throw new InvalidOperationException("Current token is not a number.");
        }

        private void EnsureString()
        {
            if (_tokenType != JsonTokenType.String && _tokenType != JsonTokenType.PropertyName)
                throw new InvalidOperationException("Current token is not a string.");
        }

        internal ReadOnlySpan<byte> RemainingFromTokenStart => _buffer.Slice(_tokenStart);

        private bool SkipTriviaAndComments(out bool readComment)
        {
            readComment = false;
            JsonCommentHandling handling = _state.Options.CommentHandling;
            while (_pos < _buffer.Length)
            {
                byte b = _buffer[_pos];
                if (IsWs(b)) { _pos++; continue; }
                if (b == (byte)'/' && _pos + 1 < _buffer.Length)
                {
                    if (handling == JsonCommentHandling.Disallow)
                        throw new JsonException("Comments are not allowed.");
                    byte next = _buffer[_pos + 1];
                    if (next == (byte)'/')
                    {
                        _pos += 2;
                        int start = _pos;
                        while (_pos < _buffer.Length && _buffer[_pos] != (byte)'\n' && _buffer[_pos] != (byte)'\r') _pos++;
                        if (handling == JsonCommentHandling.Allow)
                        {
                            _tokenStart = start;
                            _tokenLen = _pos - start;
                            _tokenType = JsonTokenType.Comment;
                            readComment = true;
                            return true;
                        }
                        continue;
                    }
                    if (next == (byte)'*')
                    {
                        _pos += 2;
                        int start = _pos;
                        while (_pos + 1 < _buffer.Length && !(_buffer[_pos] == (byte)'*' && _buffer[_pos + 1] == (byte)'/')) _pos++;
                        if (_pos + 1 >= _buffer.Length) throw new JsonException("Unterminated block comment.");
                        int len = _pos - start;
                        _pos += 2;
                        if (handling == JsonCommentHandling.Allow)
                        {
                            _tokenStart = start;
                            _tokenLen = len;
                            _tokenType = JsonTokenType.Comment;
                            readComment = true;
                            return true;
                        }
                        continue;
                    }
                }
                return true;
            }
            return false;
        }

        private static bool IsWs(byte b) => b == (byte)' ' || b == (byte)'\t' || b == (byte)'\r' || b == (byte)'\n';

        private void ReadStringToken()
        {
            _pos++; // skip opening quote
            _tokenStart = _pos;
            _valueIsEscaped = false;
            while (_pos < _buffer.Length)
            {
                byte c = _buffer[_pos];
                if (c == (byte)'\\') { _valueIsEscaped = true; _pos += 2; continue; }
                if (c == (byte)'"')
                {
                    _tokenLen = _pos - _tokenStart;
                    _pos++;
                    return;
                }
                _pos++;
            }
            throw new JsonException("Unterminated JSON string.");
        }

        private void ReadNumberToken()
        {
            _tokenStart = _pos;
            while (_pos < _buffer.Length)
            {
                byte c = _buffer[_pos];
                if ((c >= (byte)'0' && c <= (byte)'9') || c == (byte)'-' || c == (byte)'+' || c == (byte)'.' || c == (byte)'e' || c == (byte)'E')
                    _pos++;
                else break;
            }
            _tokenLen = _pos - _tokenStart;
        }

        private void ExpectLiteral(string lit)
        {
            if (_pos + lit.Length > _buffer.Length) throw new JsonException("Unexpected end of JSON.");
            for (int i = 0; i < lit.Length; i++)
            {
                if (_buffer[_pos + i] != (byte)lit[i]) throw new JsonException("Invalid JSON literal.");
            }
            _tokenStart = _pos;
            _tokenLen = lit.Length;
            _pos += lit.Length;
        }
    }
}
