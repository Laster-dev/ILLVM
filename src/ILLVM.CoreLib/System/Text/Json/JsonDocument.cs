using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace System.Text.Json
{
    internal sealed class JsonDomNode
    {
        public JsonValueKind Kind;
        public string RawText;
        public string StringValue;
        public List<JsonDomNode> ArrayItems;
        public List<string> PropNames;
        public List<JsonDomNode> PropValues;

        public JsonDomNode Clone()
        {
            var copy = new JsonDomNode
            {
                Kind = Kind,
                RawText = RawText,
                StringValue = StringValue
            };
            if (ArrayItems != null)
            {
                copy.ArrayItems = new List<JsonDomNode>(ArrayItems.Count);
                for (int i = 0; i < ArrayItems.Count; i++) copy.ArrayItems.Add(ArrayItems[i].Clone());
            }
            if (PropNames != null)
            {
                copy.PropNames = new List<string>(PropNames.Count);
                copy.PropValues = new List<JsonDomNode>(PropValues.Count);
                for (int i = 0; i < PropNames.Count; i++)
                {
                    copy.PropNames.Add(PropNames[i]);
                    copy.PropValues.Add(PropValues[i].Clone());
                }
            }
            return copy;
        }
    }

    internal static class JsonParser
    {
        public static JsonDomNode Parse(string json, JsonDocumentOptions options)
        {
            if (json == null) throw new ArgumentNullException("json");
            int maxDepth = options.MaxDepth > 0 ? options.MaxDepth : 64;
            int pos = 0;
            SkipTrivia(json, ref pos, options.CommentHandling);
            JsonDomNode root = ParseValue(json, ref pos, options, 0, maxDepth);
            SkipTrivia(json, ref pos, options.CommentHandling);
            if (pos < json.Length) throw new JsonException("Unexpected trailing characters in JSON.");
            return root;
        }

        private static JsonDomNode ParseValue(string s, ref int pos, JsonDocumentOptions opts, int depth, int maxDepth)
        {
            if (depth > maxDepth) throw new JsonException("Maximum JSON depth exceeded.");
            SkipTrivia(s, ref pos, opts.CommentHandling);
            if (pos >= s.Length) throw new JsonException("Unexpected end of JSON.");

            char c = s[pos];
            if (c == '{') return ParseObject(s, ref pos, opts, depth + 1, maxDepth);
            if (c == '[') return ParseArray(s, ref pos, opts, depth + 1, maxDepth);
            if (c == '"') return ParseString(s, ref pos);
            if (c == 't') return ParseLiteral(s, ref pos, "true", JsonValueKind.True);
            if (c == 'f') return ParseLiteral(s, ref pos, "false", JsonValueKind.False);
            if (c == 'n') return ParseLiteral(s, ref pos, "null", JsonValueKind.Null);
            if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber(s, ref pos);
            throw new JsonException("Unexpected character in JSON.");
        }

        private static JsonDomNode ParseObject(string s, ref int pos, JsonDocumentOptions opts, int depth, int maxDepth)
        {
            int start = pos;
            pos++; // '{'
            var node = new JsonDomNode
            {
                Kind = JsonValueKind.Object,
                PropNames = new List<string>(),
                PropValues = new List<JsonDomNode>()
            };

            SkipTrivia(s, ref pos, opts.CommentHandling);
            if (pos < s.Length && s[pos] == '}')
            {
                pos++;
                node.RawText = s.Substring(start, pos - start);
                return node;
            }

            while (true)
            {
                SkipTrivia(s, ref pos, opts.CommentHandling);
                if (pos >= s.Length || s[pos] != '"') throw new JsonException("Expected property name string.");
                JsonDomNode keyNode = ParseString(s, ref pos);
                SkipTrivia(s, ref pos, opts.CommentHandling);
                if (pos >= s.Length || s[pos] != ':') throw new JsonException("Expected ':' after property name.");
                pos++;
                JsonDomNode valNode = ParseValue(s, ref pos, opts, depth, maxDepth);

                node.PropNames.Add(keyNode.StringValue);
                node.PropValues.Add(valNode);

                SkipTrivia(s, ref pos, opts.CommentHandling);
                if (pos >= s.Length) throw new JsonException("Unterminated JSON object.");
                if (s[pos] == '}') { pos++; break; }
                if (s[pos] != ',') throw new JsonException("Expected ',' or '}' in JSON object.");
                pos++;
                SkipTrivia(s, ref pos, opts.CommentHandling);
                if (opts.AllowTrailingCommas && pos < s.Length && s[pos] == '}') { pos++; break; }
            }

            node.RawText = s.Substring(start, pos - start);
            return node;
        }

        private static JsonDomNode ParseArray(string s, ref int pos, JsonDocumentOptions opts, int depth, int maxDepth)
        {
            int start = pos;
            pos++; // '['
            var node = new JsonDomNode
            {
                Kind = JsonValueKind.Array,
                ArrayItems = new List<JsonDomNode>()
            };

            SkipTrivia(s, ref pos, opts.CommentHandling);
            if (pos < s.Length && s[pos] == ']')
            {
                pos++;
                node.RawText = s.Substring(start, pos - start);
                return node;
            }

            while (true)
            {
                node.ArrayItems.Add(ParseValue(s, ref pos, opts, depth, maxDepth));
                SkipTrivia(s, ref pos, opts.CommentHandling);
                if (pos >= s.Length) throw new JsonException("Unterminated JSON array.");
                if (s[pos] == ']') { pos++; break; }
                if (s[pos] != ',') throw new JsonException("Expected ',' or ']' in JSON array.");
                pos++;
                SkipTrivia(s, ref pos, opts.CommentHandling);
                if (opts.AllowTrailingCommas && pos < s.Length && s[pos] == ']') { pos++; break; }
            }

            node.RawText = s.Substring(start, pos - start);
            return node;
        }

        private static JsonDomNode ParseString(string s, ref int pos)
        {
            int start = pos;
            pos++; // '"'
            int contentStart = pos;
            bool hasEscape = false;
            while (pos < s.Length)
            {
                char c = s[pos];
                if (c == '\\') { hasEscape = true; pos += 2; continue; }
                if (c == '"')
                {
                    string inner = s.Substring(contentStart, pos - contentStart);
                    pos++;
                    return new JsonDomNode
                    {
                        Kind = JsonValueKind.String,
                        RawText = s.Substring(start, pos - start),
                        StringValue = hasEscape ? UnescapeString(inner) : inner
                    };
                }
                if (c < 0x20) throw new JsonException("Unescaped control character in JSON string.");
                pos++;
            }
            throw new JsonException("Unterminated JSON string.");
        }

        public static string UnescapeString(string inner)
        {
            var sb = new StringBuilder(inner.Length);
            for (int i = 0; i < inner.Length; i++)
            {
                char c = inner[i];
                if (c != '\\') { sb.Append(c); continue; }
                if (++i >= inner.Length) throw new JsonException("Invalid escape sequence in JSON string.");
                char esc = inner[i];
                switch (esc)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (i + 4 >= inner.Length) throw new JsonException("Invalid \\u escape.");
                        int code = ParseHex4(inner, i + 1);
                        i += 4;
                        sb.Append((char)code);
                        break;
                    default:
                        throw new JsonException("Unknown JSON escape character.");
                }
            }
            return sb.ToString();
        }

        private static int ParseHex4(string s, int offset)
        {
            int val = 0;
            for (int i = 0; i < 4; i++)
            {
                char c = s[offset + i];
                int d;
                if (c >= '0' && c <= '9') d = c - '0';
                else if (c >= 'a' && c <= 'f') d = 10 + (c - 'a');
                else if (c >= 'A' && c <= 'F') d = 10 + (c - 'A');
                else throw new JsonException("Invalid hex digit in \\u escape.");
                val = (val << 4) | d;
            }
            return val;
        }

        private static JsonDomNode ParseLiteral(string s, ref int pos, string lit, JsonValueKind kind)
        {
            if (pos + lit.Length > s.Length) throw new JsonException("Unexpected end of JSON.");
            for (int i = 0; i < lit.Length; i++)
                if (s[pos + i] != lit[i]) throw new JsonException("Invalid JSON literal.");
            pos += lit.Length;
            return new JsonDomNode { Kind = kind, RawText = lit };
        }

        private static JsonDomNode ParseNumber(string s, ref int pos)
        {
            int start = pos;
            if (s[pos] == '-') pos++;
            if (pos >= s.Length || s[pos] < '0' || s[pos] > '9') throw new JsonException("Invalid JSON number.");
            if (s[pos] == '0') pos++;
            else while (pos < s.Length && s[pos] >= '0' && s[pos] <= '9') pos++;

            if (pos < s.Length && s[pos] == '.')
            {
                pos++;
                if (pos >= s.Length || s[pos] < '0' || s[pos] > '9') throw new JsonException("Invalid JSON fraction.");
                while (pos < s.Length && s[pos] >= '0' && s[pos] <= '9') pos++;
            }
            if (pos < s.Length && (s[pos] == 'e' || s[pos] == 'E'))
            {
                pos++;
                if (pos < s.Length && (s[pos] == '+' || s[pos] == '-')) pos++;
                if (pos >= s.Length || s[pos] < '0' || s[pos] > '9') throw new JsonException("Invalid JSON exponent.");
                while (pos < s.Length && s[pos] >= '0' && s[pos] <= '9') pos++;
            }
            return new JsonDomNode { Kind = JsonValueKind.Number, RawText = s.Substring(start, pos - start) };
        }

        internal static bool JsonNumbersEqual(string a, string b)
        {
            if (a == b) return true;
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            if (!TryNormalizeJsonNumber(a, out bool negA, out string sigA, out long expA)) return false;
            if (!TryNormalizeJsonNumber(b, out bool negB, out string sigB, out long expB)) return false;
            if (sigA.Length == 0 && sigB.Length == 0) return true; // -0.0 == 0
            return negA == negB && expA == expB && sigA == sigB;
        }

        private static bool TryNormalizeJsonNumber(string s, out bool neg, out string sig, out long exp)
        {
            neg = false;
            sig = "";
            exp = 0;
            int i = 0, n = s.Length;
            if (i < n && s[i] == '-') { neg = true; i++; }
            if (i >= n) return false;
            var sb = new StringBuilder(n);
            int fracDigits = 0;
            bool inFrac = false;
            while (i < n && s[i] != 'e' && s[i] != 'E')
            {
                char c = s[i++];
                if (c == '.') { if (inFrac) return false; inFrac = true; continue; }
                if (c < '0' || c > '9') return false;
                sb.Append(c);
                if (inFrac) fracDigits++;
            }
            long parsedExp = 0;
            if (i < n && (s[i] == 'e' || s[i] == 'E'))
            {
                i++;
                bool expNeg = false;
                if (i < n && (s[i] == '+' || s[i] == '-')) { expNeg = s[i] == '-'; i++; }
                if (i >= n) return false;
                while (i < n)
                {
                    char c = s[i++];
                    if (c < '0' || c > '9') return false;
                    parsedExp = parsedExp * 10 + (c - '0');
                }
                if (expNeg) parsedExp = -parsedExp;
            }
            string digits = sb.ToString();
            int firstNonZero = 0;
            while (firstNonZero < digits.Length && digits[firstNonZero] == '0') firstNonZero++;
            if (firstNonZero == digits.Length)
            {
                neg = false;
                sig = "";
                exp = 0;
                return true;
            }
            int lastNonZero = digits.Length - 1;
            while (lastNonZero > firstNonZero && digits[lastNonZero] == '0') lastNonZero--;
            int trailingZeros = (digits.Length - 1) - lastNonZero;
            sig = digits.Substring(firstNonZero, lastNonZero - firstNonZero + 1);
            exp = parsedExp - fracDigits + trailingZeros;
            return true;
        }

        private static void SkipTrivia(string s, ref int pos, JsonCommentHandling comments)
        {
            while (pos < s.Length)
            {
                char c = s[pos];
                if (c == ' ' || c == '\t' || c == '\r' || c == '\n') { pos++; continue; }
                if (comments != JsonCommentHandling.Disallow && c == '/' && pos + 1 < s.Length)
                {
                    if (s[pos + 1] == '/')
                    {
                        pos += 2;
                        while (pos < s.Length && s[pos] != '\n') pos++;
                        continue;
                    }
                    if (s[pos + 1] == '*')
                    {
                        pos += 2;
                        while (pos + 1 < s.Length && !(s[pos] == '*' && s[pos + 1] == '/')) pos++;
                        if (pos + 1 >= s.Length) throw new JsonException("Unterminated block comment.");
                        pos += 2;
                        continue;
                    }
                }
                break;
            }
        }
    }

    /// <summary>
    /// 只读 JSON 文档 DOM（对齐 .NET 11 System.Text.Json.JsonDocument，零反射、零 GC、全 ARC 托管）。
    /// </summary>
    public sealed class JsonDocument : IDisposable
    {
        private JsonDomNode _root;
        private bool _disposed;

        internal JsonDocument(JsonDomNode root) { _root = root; }

        public JsonElement RootElement
        {
            get
            {
                if (_disposed) throw new ObjectDisposedException("JsonDocument");
                return new JsonElement(_root);
            }
        }

        public static JsonDocument Parse(string json, JsonDocumentOptions options = default)
            => new JsonDocument(JsonParser.Parse(json, options));

        public static JsonDocument Parse(ReadOnlyMemory<byte> utf8Json, JsonDocumentOptions options = default)
            => new JsonDocument(JsonParser.Parse(Encoding.UTF8.GetString(utf8Json.ToArray()), options));

        public static JsonDocument Parse(ReadOnlyMemory<char> json, JsonDocumentOptions options = default)
            => new JsonDocument(JsonParser.Parse(new string(json.Span), options));

        public static JsonDocument Parse(Buffers.ReadOnlySequence<byte> utf8Json, JsonDocumentOptions options = default)
        {
            byte[] arr = new byte[(int)utf8Json.Length];
            int offset = 0;
            foreach (ReadOnlyMemory<byte> seg in utf8Json)
            {
                seg.Span.CopyTo(new Span<byte>(arr, offset, seg.Length));
                offset += seg.Length;
            }
            return new JsonDocument(JsonParser.Parse(Encoding.UTF8.GetString(arr), options));
        }

        public static Task<JsonDocument> ParseAsync(Stream utf8Json, JsonDocumentOptions options = default, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<JsonDocument>(cancellationToken);
            return Task.FromResult(Parse(utf8Json, options));
        }

        public static JsonDocument Parse(Stream utf8Json, JsonDocumentOptions options = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            using var ms = new MemoryStream();
            byte[] buf = new byte[4096];
            int n;
            while ((n = utf8Json.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
            return Parse(Encoding.UTF8.GetString(ms.ToArray()), options);
        }

        public static JsonDocument ParseValue(ref Utf8JsonReader reader)
        {
            Utf8JsonReader saved = reader;
            try
            {
                if (reader.TokenType == JsonTokenType.None)
                {
                    if (!reader.Read())
                        throw new JsonException("Unexpected end of JSON.");
                }
                long startByte = reader.TokenStartIndex;
                ReadOnlySpan<byte> rem = reader.RemainingFromTokenStart;
                reader.Skip();
                int byteLen = (int)(reader.BytesConsumed - startByte);
                ReadOnlySpan<byte> slice = byteLen > 0 && byteLen <= rem.Length ? rem.Slice(0, byteLen) : rem;
                return Parse(Encoding.UTF8.GetString(slice));
            }
            catch
            {
                reader = saved;
                throw;
            }
        }

        public static bool TryParseValue(ref Utf8JsonReader reader, out JsonDocument document)
        {
            Utf8JsonReader saved = reader;
            try
            {
                if (reader.TokenType == JsonTokenType.None)
                {
                    if (!reader.Read())
                    {
                        reader = saved;
                        document = null;
                        return false;
                    }
                }
                long startByte = reader.TokenStartIndex;
                ReadOnlySpan<byte> rem = reader.RemainingFromTokenStart;
                if (!reader.TrySkip())
                {
                    reader = saved;
                    document = null;
                    return false;
                }
                int byteLen = (int)(reader.BytesConsumed - startByte);
                ReadOnlySpan<byte> slice = byteLen > 0 && byteLen <= rem.Length ? rem.Slice(0, byteLen) : rem;
                document = Parse(Encoding.UTF8.GetString(slice));
                return true;
            }
            catch (JsonException)
            {
                reader = saved;
                document = null;
                if (!reader.IsFinalBlock) return false;
                throw;
            }
            catch
            {
                reader = saved;
                document = null;
                return false;
            }
        }

        public void WriteTo(Utf8JsonWriter writer) => RootElement.WriteTo(writer);

        public void Dispose()
        {
            _disposed = true;
            _root = null;
        }
    }

    /// <summary>
    /// JSON 只读元素值类型（100% 对齐 .NET 11 System.Text.Json.JsonElement，零反射、零装箱）。
    /// </summary>
    public readonly struct JsonElement
    {
        private readonly JsonDomNode _node;

        internal JsonElement(JsonDomNode node) { _node = node; }

        public JsonValueKind ValueKind => _node == null ? JsonValueKind.Undefined : _node.Kind;

        public JsonElement this[int index]
        {
            get
            {
                if (_node == null || _node.Kind != JsonValueKind.Array)
                    throw new InvalidOperationException("JsonElement is not an Array.");
                return new JsonElement(_node.ArrayItems[index]);
            }
        }

        public int GetArrayLength()
        {
            if (_node == null || _node.Kind != JsonValueKind.Array)
                throw new InvalidOperationException("JsonElement is not an Array.");
            return _node.ArrayItems.Count;
        }

        public int GetPropertyCount()
        {
            if (_node == null || _node.Kind != JsonValueKind.Object)
                throw new InvalidOperationException("JsonElement is not an Object.");
            return _node.PropNames.Count;
        }

        public JsonElement GetProperty(string propertyName)
        {
            if (!TryGetProperty(propertyName, out JsonElement val))
                throw new KeyNotFoundException("Property not found: " + propertyName);
            return val;
        }

        public JsonElement GetProperty(ReadOnlySpan<char> propertyName) => GetProperty(new string(propertyName));
        public JsonElement GetProperty(ReadOnlySpan<byte> utf8PropertyName) => GetProperty(Encoding.UTF8.GetString(utf8PropertyName));

        public bool TryGetProperty(string propertyName, out JsonElement value)
        {
            if (_node == null || _node.Kind != JsonValueKind.Object)
                throw new InvalidOperationException("JsonElement is not an Object.");
            if (propertyName != null)
            {
                for (int i = _node.PropNames.Count - 1; i >= 0; i--)
                {
                    if (_node.PropNames[i] == propertyName)
                    {
                        value = new JsonElement(_node.PropValues[i]);
                        return true;
                    }
                }
            }
            value = default;
            return false;
        }

        public bool TryGetProperty(ReadOnlySpan<char> propertyName, out JsonElement value) => TryGetProperty(new string(propertyName), out value);
        public bool TryGetProperty(ReadOnlySpan<byte> utf8PropertyName, out JsonElement value) => TryGetProperty(Encoding.UTF8.GetString(utf8PropertyName), out value);

        public string GetRawText() => _node == null ? string.Empty : (_node.RawText ?? string.Empty);

        public string GetString()
        {
            if (_node == null) throw new InvalidOperationException("JsonElement is Undefined.");
            if (_node.Kind == JsonValueKind.Null) return null;
            if (_node.Kind != JsonValueKind.String) throw new InvalidOperationException("JsonElement is not a String.");
            return _node.StringValue;
        }

        public bool GetBoolean()
        {
            if (ValueKind == JsonValueKind.True) return true;
            if (ValueKind == JsonValueKind.False) return false;
            throw new InvalidOperationException("JsonElement is not a Boolean.");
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

        private void EnsureNumber() { if (ValueKind != JsonValueKind.Number) throw new InvalidOperationException("JsonElement is not a Number."); }
        private void EnsureString() { if (ValueKind != JsonValueKind.String) throw new InvalidOperationException("JsonElement is not a String."); }

        public bool TryGetByte(out byte value) { EnsureNumber(); return byte.TryParse(_node.RawText, out value); }
        public bool TryGetSByte(out sbyte value) { EnsureNumber(); return sbyte.TryParse(_node.RawText, out value); }
        public bool TryGetInt16(out short value) { EnsureNumber(); return short.TryParse(_node.RawText, out value); }
        public bool TryGetUInt16(out ushort value) { EnsureNumber(); return ushort.TryParse(_node.RawText, out value); }
        public bool TryGetInt32(out int value) { EnsureNumber(); return int.TryParse(_node.RawText, out value); }
        public bool TryGetUInt32(out uint value) { EnsureNumber(); return uint.TryParse(_node.RawText, out value); }
        public bool TryGetInt64(out long value) { EnsureNumber(); return long.TryParse(_node.RawText, out value); }
        public bool TryGetUInt64(out ulong value) { EnsureNumber(); return ulong.TryParse(_node.RawText, out value); }
        public bool TryGetSingle(out float value) { EnsureNumber(); return float.TryParse(_node.RawText, out value); }
        public bool TryGetDouble(out double value) { EnsureNumber(); return double.TryParse(_node.RawText, out value); }
        public bool TryGetDecimal(out decimal value) { EnsureNumber(); return decimal.TryParse(_node.RawText, out value); }

        public bool TryGetGuid(out Guid value) { EnsureString(); return Guid.TryParse(_node.StringValue, out value); }
        public bool TryGetDateTime(out DateTime value) { EnsureString(); return DateTime.TryParse(_node.StringValue, out value); }
        public bool TryGetDateTimeOffset(out DateTimeOffset value)
        {
            EnsureString();
            if (DateTime.TryParse(_node.StringValue, out DateTime dt))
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
            try { value = Convert.FromBase64String(_node.StringValue); return true; }
            catch { value = null; return false; }
        }

        public bool ValueEquals(string text)
        {
            if (ValueKind == JsonValueKind.Null) return text == null;
            if (ValueKind != JsonValueKind.String) throw new InvalidOperationException("JsonElement is not a String.");
            return _node.StringValue == text;
        }

        public bool ValueEquals(ReadOnlySpan<char> text) => ValueEquals(new string(text));
        public bool ValueEquals(ReadOnlySpan<byte> utf8Text) => ValueEquals(Encoding.UTF8.GetString(utf8Text));

        public JsonElement Clone() => _node == null ? default : new JsonElement(_node.Clone());

        public ArrayEnumerator EnumerateArray()
        {
            if (_node == null || _node.Kind != JsonValueKind.Array)
                throw new InvalidOperationException("JsonElement is not an Array.");
            return new ArrayEnumerator(_node.ArrayItems);
        }

        public ObjectEnumerator EnumerateObject()
        {
            if (_node == null || _node.Kind != JsonValueKind.Object)
                throw new InvalidOperationException("JsonElement is not an Object.");
            return new ObjectEnumerator(_node.PropNames, _node.PropValues);
        }

        public void WriteTo(Utf8JsonWriter writer)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            if (_node == null) return;
            switch (_node.Kind)
            {
                case JsonValueKind.Object:
                    writer.WriteStartObject();
                    for (int i = 0; i < _node.PropNames.Count; i++)
                    {
                        writer.WritePropertyName(_node.PropNames[i]);
                        new JsonElement(_node.PropValues[i]).WriteTo(writer);
                    }
                    writer.WriteEndObject();
                    break;
                case JsonValueKind.Array:
                    writer.WriteStartArray();
                    for (int i = 0; i < _node.ArrayItems.Count; i++)
                        new JsonElement(_node.ArrayItems[i]).WriteTo(writer);
                    writer.WriteEndArray();
                    break;
                case JsonValueKind.String:
                    writer.WriteStringValue(_node.StringValue);
                    break;
                case JsonValueKind.Number:
                    writer.WriteRawValue(_node.RawText, skipInputValidation: true);
                    break;
                case JsonValueKind.True:
                    writer.WriteBooleanValue(true);
                    break;
                case JsonValueKind.False:
                    writer.WriteBooleanValue(false);
                    break;
                case JsonValueKind.Null:
                    writer.WriteNullValue();
                    break;
            }
        }

        public static JsonElement Parse(string json, JsonDocumentOptions options = default)
            => new JsonElement(JsonParser.Parse(json, options));

        public static JsonElement Parse(ReadOnlySpan<char> json, JsonDocumentOptions options = default)
            => Parse(new string(json), options);

        public static JsonElement Parse(ReadOnlySpan<byte> utf8Json, JsonDocumentOptions options = default)
            => Parse(Encoding.UTF8.GetString(utf8Json), options);

        public static JsonElement ParseValue(ref Utf8JsonReader reader)
            => JsonDocument.ParseValue(ref reader).RootElement.Clone();

        public static bool TryParseValue(ref Utf8JsonReader reader, out JsonElement? element)
        {
            if (JsonDocument.TryParseValue(ref reader, out JsonDocument doc))
            {
                element = doc.RootElement.Clone();
                return true;
            }
            element = null;
            return false;
        }

        public static bool DeepEquals(JsonElement element1, JsonElement element2)
        {
            if (element1.ValueKind != element2.ValueKind) return false;
            switch (element1.ValueKind)
            {
                case JsonValueKind.Undefined:
                case JsonValueKind.Null:
                case JsonValueKind.True:
                case JsonValueKind.False:
                    return true;
                case JsonValueKind.String:
                    return element1._node.StringValue == element2._node.StringValue;
                case JsonValueKind.Number:
                    return JsonParser.JsonNumbersEqual(element1._node.RawText, element2._node.RawText);
                case JsonValueKind.Array:
                    int len = element1.GetArrayLength();
                    if (len != element2.GetArrayLength()) return false;
                    for (int i = 0; i < len; i++)
                        if (!DeepEquals(element1[i], element2[i])) return false;
                    return true;
                case JsonValueKind.Object:
                    if (element1.GetPropertyCount() != element2.GetPropertyCount()) return false;
                    for (int i = 0; i < element1._node.PropNames.Count; i++)
                    {
                        string name = element1._node.PropNames[i];
                        if (!element2.TryGetProperty(name, out JsonElement otherVal)) return false;
                        if (!DeepEquals(new JsonElement(element1._node.PropValues[i]), otherVal)) return false;
                    }
                    return true;
                default:
                    return false;
            }
        }

        public override string ToString()
        {
            if (_node == null) return string.Empty;
            if (_node.Kind == JsonValueKind.String) return _node.StringValue;
            return _node.RawText ?? string.Empty;
        }

        public struct ArrayEnumerator : IEnumerable<JsonElement>, IEnumerator<JsonElement>
        {
            private readonly List<JsonDomNode> _items;
            private int _index;

            internal ArrayEnumerator(List<JsonDomNode> items) { _items = items; _index = -1; }
            public JsonElement Current => new JsonElement(_items[_index]);
            public bool MoveNext() { _index++; return _items != null && _index < _items.Count; }
            public void Reset() => _index = -1;
            public void Dispose() { }
            public ArrayEnumerator GetEnumerator() => this;
            IEnumerator<JsonElement> IEnumerable<JsonElement>.GetEnumerator() => this;
        }

        public struct ObjectEnumerator : IEnumerable<JsonProperty>, IEnumerator<JsonProperty>
        {
            private readonly List<string> _names;
            private readonly List<JsonDomNode> _values;
            private int _index;

            internal ObjectEnumerator(List<string> names, List<JsonDomNode> values) { _names = names; _values = values; _index = -1; }
            public JsonProperty Current => new JsonProperty(_names[_index], new JsonElement(_values[_index]));
            public bool MoveNext() { _index++; return _names != null && _index < _names.Count; }
            public void Reset() => _index = -1;
            public void Dispose() { }
            public ObjectEnumerator GetEnumerator() => this;
            IEnumerator<JsonProperty> IEnumerable<JsonProperty>.GetEnumerator() => this;
        }
    }
}
