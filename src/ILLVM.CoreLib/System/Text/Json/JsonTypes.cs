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
    }

    public struct JsonDocumentOptions
    {
        public bool AllowDuplicateProperties { get; set; }
        public bool AllowTrailingCommas { get; set; }
        public JsonCommentHandling CommentHandling { get; set; }
        public int MaxDepth { get; set; }
    }

    public struct JsonWriterOptions
    {
        public Text.Encodings.Web.JavaScriptEncoder Encoder { get; set; }
        public bool Indented { get; set; }
        public char IndentCharacter { get; set; }
        public int IndentSize { get; set; }
        public bool SkipValidation { get; set; }
        public int MaxDepth { get; set; }
        public string NewLine { get; set; }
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
        {
            if (value == null) throw new ArgumentNullException("value");
            string escaped = JsonEscapeHelper.EscapeStringContent(value);
            return new JsonEncodedText(escaped, Encoding.UTF8.GetBytes(escaped));
        }

        public static JsonEncodedText Encode(string value, Text.Encodings.Web.JavaScriptEncoder encoder)
            => Encode(value);

        public static JsonEncodedText Encode(ReadOnlySpan<char> value)
            => Encode(new string(value));

        public static JsonEncodedText Encode(ReadOnlySpan<char> value, Text.Encodings.Web.JavaScriptEncoder encoder)
            => Encode(new string(value));

        public static JsonEncodedText Encode(ReadOnlySpan<byte> utf8Value)
            => Encode(Encoding.UTF8.GetString(utf8Value));

        public static JsonEncodedText Encode(ReadOnlySpan<byte> utf8Value, Text.Encodings.Web.JavaScriptEncoder encoder)
            => Encode(Encoding.UTF8.GetString(utf8Value));

        public bool Equals(JsonEncodedText other) => Value == other.Value;
        public override bool Equals(object obj) => obj is JsonEncodedText other && Equals(other);
        public override int GetHashCode() => Value.GetHashCode();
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

    /// <summary>
    /// 零分配只进 UTF-8 JSON 词法分析器（支持 RFC 8259 核心 Token 扫描）。
    /// </summary>
    public ref struct Utf8JsonReader
    {
        private readonly ReadOnlySpan<byte> _buffer;
        private int _pos;
        private int _tokenStart;
        private int _tokenLen;
        private JsonTokenType _tokenType;
        private int _depth;

        public Utf8JsonReader(ReadOnlySpan<byte> jsonData, bool isFinalBlock = true)
        {
            _buffer = jsonData;
            _pos = 0;
            _tokenStart = 0;
            _tokenLen = 0;
            _tokenType = JsonTokenType.None;
            _depth = 0;
        }

        public JsonTokenType TokenType => _tokenType;
        public int CurrentDepth => _depth;
        public long BytesConsumed => _pos;
        public long TokenStartIndex => _tokenStart;
        public ReadOnlySpan<byte> ValueSpan => _buffer.Slice(_tokenStart, _tokenLen);

        public bool Read()
        {
            SkipWhitespace();
            if (_pos >= _buffer.Length) return false;

            byte b = _buffer[_pos];
            if (b == (byte)',')
            {
                _pos++;
                SkipWhitespace();
                if (_pos >= _buffer.Length) throw new JsonException("Unexpected end of JSON after comma.");
                b = _buffer[_pos];
            }
            if (b == (byte)':')
            {
                _pos++;
                SkipWhitespace();
                if (_pos >= _buffer.Length) throw new JsonException("Unexpected end of JSON after colon.");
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

        public string GetString()
        {
            if (_tokenType == JsonTokenType.Null) return null;
            if (_tokenType != JsonTokenType.String && _tokenType != JsonTokenType.PropertyName)
                throw new InvalidOperationException("Current token is not a string.");
            return JsonParser.UnescapeString(Encoding.UTF8.GetString(ValueSpan));
        }

        public bool GetBoolean()
        {
            if (_tokenType == JsonTokenType.True) return true;
            if (_tokenType == JsonTokenType.False) return false;
            throw new InvalidOperationException("Current token is not a boolean.");
        }

        public int GetInt32() => int.Parse(Encoding.UTF8.GetString(ValueSpan));
        public long GetInt64() => long.Parse(Encoding.UTF8.GetString(ValueSpan));
        public double GetDouble() => double.Parse(Encoding.UTF8.GetString(ValueSpan));
        public decimal GetDecimal() => decimal.Parse(Encoding.UTF8.GetString(ValueSpan));

        internal ReadOnlySpan<byte> RemainingFromTokenStart => _buffer.Slice(_tokenStart);

        private void SkipWhitespace()
        {
            while (_pos < _buffer.Length && IsWs(_buffer[_pos])) _pos++;
        }

        private static bool IsWs(byte b) => b == (byte)' ' || b == (byte)'\t' || b == (byte)'\r' || b == (byte)'\n';

        private void ReadStringToken()
        {
            _pos++; // skip opening quote
            _tokenStart = _pos;
            while (_pos < _buffer.Length)
            {
                byte c = _buffer[_pos];
                if (c == (byte)'\\') { _pos += 2; continue; }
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
