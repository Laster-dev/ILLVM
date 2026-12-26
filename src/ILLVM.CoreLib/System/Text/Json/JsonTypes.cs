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
        private bool _disallowDuplicateProperties;
        private JsonCommentHandling _commentHandling;
        private int _maxDepth;

        public bool AllowDuplicateProperties
        {
            get => !_disallowDuplicateProperties;
            set => _disallowDuplicateProperties = !value;
        }
        public bool AllowTrailingCommas { get; set; }
        public JsonCommentHandling CommentHandling
        {
            get => _commentHandling;
            set
            {
                if (value > JsonCommentHandling.Skip)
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
        private readonly JsonDomNode _nameNode;
        private readonly JsonElement _value;

        internal JsonProperty(string name, JsonElement value)
        {
            _name = name;
            _nameNode = null;
            _value = value;
        }

        internal JsonProperty(string name, JsonDomNode nameNode, JsonElement value)
        {
            _name = name;
            _nameNode = nameNode;
            _value = value;
        }

        public string Name
        {
            get
            {
                CheckNotDisposed();
                if (_name == null) throw new InvalidOperationException();
                return _name;
            }
        }
        public JsonElement Value => _value;

        private void CheckNotDisposed()
        {
            if (_nameNode != null && _nameNode.Buffer != null && _nameNode.Buffer.Disposed)
                throw new ObjectDisposedException("JsonDocument");
        }

        public bool NameEquals(string text)
        {
            CheckNotDisposed();
            if (_name == null) throw new InvalidOperationException();
            return text != null && _name == text;
        }

        public bool NameEquals(ReadOnlySpan<char> text)
        {
            CheckNotDisposed();
            if (_name == null) throw new InvalidOperationException();
            return _name.AsSpan().SequenceEqual(text);
        }

        public bool NameEquals(ReadOnlySpan<byte> utf8Text)
        {
            CheckNotDisposed();
            if (_name == null) throw new InvalidOperationException();
            return _name == Encoding.UTF8.GetString(utf8Text);
        }

        internal ReadOnlySpan<byte> GetRawUtf8NameSpan()
        {
            if (_name == null) throw new InvalidOperationException();
            if (_nameNode != null)
            {
                if (_nameNode.Buffer != null)
                {
                    int start = _nameNode.StartByte + 1;
                    int end = _nameNode.EndByte - 1;
                    if (end < start) end = start;
                    return _nameNode.Buffer.GetSpan(start, end);
                }
                if (_nameNode.RawText != null && _nameNode.RawText.Length >= 2)
                {
                    return new ReadOnlySpan<byte>(Encoding.UTF8.GetBytes(_nameNode.RawText.Substring(1, _nameNode.RawText.Length - 2)));
                }
            }
            return new ReadOnlySpan<byte>(Encoding.UTF8.GetBytes(JsonEscapeHelper.EscapeStringContent(_name)));
        }

        public void WriteTo(Utf8JsonWriter writer)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            CheckNotDisposed();
            if (_name == null) throw new InvalidOperationException();
            writer.WritePropertyName(_name);
            _value.WriteTo(writer);
        }

        public override string ToString()
        {
            CheckNotDisposed();
            if (_name == null) return string.Empty;
            JsonDomNode valueNode = _value.Node;
            if (_nameNode != null && valueNode != null && _nameNode.Buffer != null && _nameNode.Buffer == valueNode.Buffer)
                return _nameNode.Buffer.GetString(_nameNode.StartByte, valueNode.EndByte);
            string rawName = (_nameNode != null && _nameNode.RawText != null)
                ? _nameNode.RawText
                : "\"" + JsonEscapeHelper.EscapeStringContent(_name) + "\"";
            return rawName + ":" + _value.GetRawText();
        }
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
}
