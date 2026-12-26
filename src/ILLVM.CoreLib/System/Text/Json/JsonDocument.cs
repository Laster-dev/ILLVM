using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace System.Text.Json
{
    // 文档共享的原始 UTF-8 缓冲。解析器只记录 token 字节区间，GetRawText/WriteTo 直接读取原始字节；
    // 对 ReadOnlyMemory<byte> 输入借用调用方数组（不复制），因此调用方覆写缓冲后能反映原始样本文本。
    internal sealed class JsonBuffer
    {
        public byte[] Bytes;
        public int Offset;
        public int Length;
        public bool Disposed;

        public JsonBuffer(byte[] bytes, int offset, int length)
        {
            Bytes = bytes;
            Offset = offset;
            Length = length;
        }

        public string GetString(int start, int end)
        {
            if (Disposed) throw new ObjectDisposedException("JsonDocument");
            if (start < 0) start = 0;
            if (end < start) end = start;
            if (end > Length) end = Length;
            if (end == start) return string.Empty;
            var span = new ReadOnlySpan<byte>(Bytes, Offset + start, end - start);
            Utf8JsonReader.ValidateUtf8Strict(span);
            return Encoding.UTF8.GetString(Bytes, Offset + start, end - start);
        }

        public ReadOnlySpan<byte> GetSpan(int start, int end)
        {
            if (Disposed) throw new ObjectDisposedException("JsonDocument");
            if (start < 0) start = 0;
            if (end < start) end = start;
            if (end > Length) end = Length;
            return new ReadOnlySpan<byte>(Bytes, Offset + start, end - start);
        }
    }

    internal sealed class JsonDomNode
    {
        public JsonValueKind Kind;
        public string RawText;
        public string StringValue;
        public JsonBuffer Buffer;
        public int StartChar;
        public int EndChar;
        public int StartByte;
        public int EndByte;
        public List<JsonDomNode> ArrayItems;
        public List<string> PropNames;
        public List<JsonDomNode> PropNameNodes;
        public List<JsonDomNode> PropValues;

        public string GetRawText()
        {
            if (Buffer != null) return Buffer.GetString(StartByte, EndByte);
            return RawText ?? string.Empty;
        }

        public ReadOnlySpan<byte> GetRawUtf8Span()
        {
            if (Buffer != null) return Buffer.GetSpan(StartByte, EndByte);
            return default;
        }

        public JsonDomNode Clone()
        {
            var copy = new JsonDomNode
            {
                Kind = Kind,
                RawText = GetRawText(),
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
                copy.PropNameNodes = new List<JsonDomNode>(PropNames.Count);
                copy.PropValues = new List<JsonDomNode>(PropValues.Count);
                for (int i = 0; i < PropNames.Count; i++)
                {
                    copy.PropNames.Add(PropNames[i]);
                    copy.PropNameNodes.Add(PropNameNodes != null && i < PropNameNodes.Count ? PropNameNodes[i].Clone() : null);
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
                PropNameNodes = new List<JsonDomNode>(),
                PropValues = new List<JsonDomNode>()
            };

            SkipTrivia(s, ref pos, opts.CommentHandling);
            if (pos < s.Length && s[pos] == '}')
            {
                pos++;
                node.StartChar = start;
                node.EndChar = pos;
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

                if (!opts.AllowDuplicateProperties)
                {
                    for (int pi = 0; pi < node.PropNames.Count; pi++)
                    {
                        if (node.PropNames[pi] == keyNode.StringValue)
                            throw new JsonException($"Duplicate property name '{keyNode.StringValue}' is not allowed.");
                    }
                }
                node.PropNames.Add(keyNode.StringValue);
                node.PropNameNodes.Add(keyNode);
                node.PropValues.Add(valNode);

                SkipTrivia(s, ref pos, opts.CommentHandling);
                if (pos >= s.Length) throw new JsonException("Unterminated JSON object.");
                if (s[pos] == '}') { pos++; break; }
                if (s[pos] != ',') throw new JsonException("Expected ',' or '}' in JSON object.");
                pos++;
                SkipTrivia(s, ref pos, opts.CommentHandling);
                if (opts.AllowTrailingCommas && pos < s.Length && s[pos] == '}') { pos++; break; }
            }

            node.StartChar = start;
            node.EndChar = pos;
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
                node.StartChar = start;
                node.EndChar = pos;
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

            node.StartChar = start;
            node.EndChar = pos;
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
                        StartChar = start,
                        EndChar = pos,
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
            int start = pos;
            pos += lit.Length;
            return new JsonDomNode { Kind = kind, StartChar = start, EndChar = pos, RawText = lit };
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
            return new JsonDomNode { Kind = JsonValueKind.Number, StartChar = start, EndChar = pos, RawText = s.Substring(start, pos - start) };
        }

        // 将解析期内以 UTF-16 字符位置记录的 token 区间映射为原始 UTF-8 字节区间，并附上共享源缓冲。
        public static void BindBuffer(JsonDomNode root, string source, JsonBuffer buffer)
        {
            if (root == null || buffer == null) return;
            int[] map = BuildCharToByteMap(source);
            BindNode(root, map, buffer);
        }

        private static int[] BuildCharToByteMap(string s)
        {
            int[] map = new int[s.Length + 1];
            int bytePos = 0;
            for (int i = 0; i < s.Length; i++)
            {
                map[i] = bytePos;
                char c = s[i];
                if (c < 0x80) bytePos += 1;
                else if (c < 0x800) bytePos += 2;
                else if (char.IsHighSurrogate(c) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                {
                    map[i + 1] = bytePos;
                    bytePos += 4;
                    i++;
                }
                else bytePos += 3;
            }
            map[s.Length] = bytePos;
            return map;
        }

        private static void BindNode(JsonDomNode node, int[] map, JsonBuffer buffer)
        {
            if (node == null) return;
            int sc = node.StartChar; if (sc < 0) sc = 0; if (sc >= map.Length) sc = map.Length - 1;
            int ec = node.EndChar; if (ec < sc) ec = sc; if (ec >= map.Length) ec = map.Length - 1;
            node.Buffer = buffer;
            node.StartByte = map[sc];
            node.EndByte = map[ec];
            if (node.ArrayItems != null)
            {
                for (int i = 0; i < node.ArrayItems.Count; i++) BindNode(node.ArrayItems[i], map, buffer);
            }
            if (node.PropNameNodes != null)
            {
                for (int i = 0; i < node.PropNameNodes.Count; i++) BindNode(node.PropNameNodes[i], map, buffer);
            }
            if (node.PropValues != null)
            {
                for (int i = 0; i < node.PropValues.Count; i++) BindNode(node.PropValues[i], map, buffer);
            }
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
        private JsonBuffer _buffer;
        private int _disposed;

        internal JsonDocument(JsonDomNode root, JsonBuffer buffer)
        {
            _root = root;
            _buffer = buffer;
        }

        public JsonElement RootElement
        {
            get
            {
                if (Volatile.Read(ref _disposed) != 0) throw new ObjectDisposedException("JsonDocument");
                return new JsonElement(_root);
            }
        }

        private static JsonDocument ParseBuffer(byte[] bytes, int offset, int length, JsonDocumentOptions options)
        {
            string source = Encoding.UTF8.GetString(bytes, offset, length);
            JsonDomNode root = JsonParser.Parse(source, options);
            var buffer = new JsonBuffer(bytes, offset, length);
            JsonParser.BindBuffer(root, source, buffer);
            return new JsonDocument(root, buffer);
        }

        public static JsonDocument Parse(string json, JsonDocumentOptions options = default)
        {
            if (json == null) throw new ArgumentNullException("json");
            ValidateUtf16Input(json.AsSpan());
            byte[] utf8 = Encoding.UTF8.GetBytes(json);
            return ParseBuffer(utf8, 0, utf8.Length, options);
        }

        private static void ValidateUtf16Input(ReadOnlySpan<char> json)
        {
            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i];
                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 >= json.Length || !char.IsLowSurrogate(json[i + 1]))
                        throw new ArgumentException("Invalid UTF-16 surrogate in JSON string.", "json");
                    i++;
                }
                else if (char.IsLowSurrogate(c))
                {
                    throw new ArgumentException("Invalid UTF-16 surrogate in JSON string.", "json");
                }
            }
        }

        public static JsonDocument Parse(ReadOnlyMemory<byte> utf8Json, JsonDocumentOptions options = default)
        {
            ArraySegment<byte> segment;
            if (MemoryMarshal.TryGetArray(utf8Json, out segment) && segment.Array != null)
                return ParseBuffer(segment.Array, segment.Offset, segment.Count, options);
            byte[] copy = utf8Json.ToArray();
            return ParseBuffer(copy, 0, copy.Length, options);
        }

        public static JsonDocument Parse(ReadOnlyMemory<char> json, JsonDocumentOptions options = default)
            => Parse(new string(json.Span), options);

        public static JsonDocument Parse(Buffers.ReadOnlySequence<byte> utf8Json, JsonDocumentOptions options = default)
        {
            byte[] arr = new byte[(int)utf8Json.Length];
            int offset = 0;
            foreach (ReadOnlyMemory<byte> seg in utf8Json)
            {
                seg.Span.CopyTo(new Span<byte>(arr, offset, seg.Length));
                offset += seg.Length;
            }
            return ParseBuffer(arr, 0, arr.Length, options);
        }

        public static Task<JsonDocument> ParseAsync(Stream utf8Json, JsonDocumentOptions options = default, CancellationToken cancellationToken = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<JsonDocument>(cancellationToken);
            return ParseAsyncCore(utf8Json, options, cancellationToken);
        }

        private static async Task<JsonDocument> ParseAsyncCore(Stream utf8Json, JsonDocumentOptions options, CancellationToken cancellationToken)
        {
            byte[] bytes = await ReadStreamToBytesAsync(utf8Json, cancellationToken).ConfigureAwait(false);
            return ParseBuffer(bytes, 0, bytes.Length, options);
        }

        public static JsonDocument Parse(Stream utf8Json, JsonDocumentOptions options = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            byte[] bytes = ReadStreamToBytes(utf8Json);
            return ParseBuffer(bytes, 0, bytes.Length, options);
        }

        private static int ComputeInitialStreamCapacity(Stream stream)
        {
            if (stream.CanSeek)
            {
                long remaining = stream.Length - stream.Position;
                if (remaining > 0 && remaining <= 0x7FFFFFC7L)
                    return (int)remaining;
            }
            return 4096;
        }

        private static byte[] ReadStreamToBytes(Stream stream)
        {
            int initialCapacity = ComputeInitialStreamCapacity(stream);
            int rentSize = initialCapacity > 0 ? Math.Min(initialCapacity, 65536) : 4096;
            using var ms = new MemoryStream(initialCapacity);
            byte[] buf = ArrayPool<byte>.Shared.Rent(rentSize);
            try
            {
                int n;
                while ((n = stream.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buf);
            }
            return ms.ToArray();
        }

        private static async Task<byte[]> ReadStreamToBytesAsync(Stream stream, CancellationToken cancellationToken)
        {
            int initialCapacity = ComputeInitialStreamCapacity(stream);
            int rentSize = initialCapacity > 0 ? Math.Min(initialCapacity, 65536) : 4096;
            using var ms = new MemoryStream(initialCapacity);
            byte[] buf = ArrayPool<byte>.Shared.Rent(rentSize);
            try
            {
                int n;
                while ((n = await stream.ReadAsync(buf, 0, buf.Length, cancellationToken).ConfigureAwait(false)) > 0)
                    ms.Write(buf, 0, n);
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buf);
            }
            return ms.ToArray();
        }

        private static JsonDocumentOptions CreateDocumentOptions(JsonReaderOptions readerOpts)
        {
            return new JsonDocumentOptions
            {
                AllowTrailingCommas = readerOpts.AllowTrailingCommas,
                CommentHandling = readerOpts.CommentHandling == JsonCommentHandling.Allow
                    ? JsonCommentHandling.Skip
                    : readerOpts.CommentHandling,
                MaxDepth = readerOpts.MaxDepth
            };
        }

        public static JsonDocument ParseValue(ref Utf8JsonReader reader)
        {
            if (reader.CurrentState.Options.CommentHandling == JsonCommentHandling.Allow)
                throw new ArgumentException("JsonDocument does not support CommentHandling.Allow.", nameof(reader));

            Utf8JsonReader saved = reader;
            try
            {
                if (reader.TokenType == JsonTokenType.None || reader.TokenType == JsonTokenType.PropertyName)
                {
                    if (!reader.Read())
                        throw new JsonException("Unexpected end of JSON.");
                }
                while (reader.TokenType == JsonTokenType.Comment)
                {
                    if (!reader.Read())
                        throw new JsonException("Unexpected end of JSON.");
                }
                if (reader.TokenType == JsonTokenType.EndObject || reader.TokenType == JsonTokenType.EndArray)
                    throw new JsonException("Cannot parse JSON value at closing delimiter.");

                long startByte = reader.TokenStartIndex;
                if (reader.TokenType == JsonTokenType.StartObject || reader.TokenType == JsonTokenType.StartArray)
                {
                    if (!reader.TrySkip())
                        throw new JsonException("Unexpected end of JSON.");
                }
                byte[] slice = reader.CopySliceFrom(startByte, reader.BytesConsumed);
                return ParseBuffer(slice, 0, slice.Length, CreateDocumentOptions(reader.CurrentState.Options));
            }
            catch
            {
                reader = saved;
                throw;
            }
        }

        public static bool TryParseValue(ref Utf8JsonReader reader, out JsonDocument document)
        {
            if (reader.CurrentState.Options.CommentHandling == JsonCommentHandling.Allow)
                throw new ArgumentException("JsonDocument does not support CommentHandling.Allow.", nameof(reader));

            Utf8JsonReader saved = reader;
            try
            {
                if (reader.TokenType == JsonTokenType.None || reader.TokenType == JsonTokenType.PropertyName)
                {
                    if (!reader.Read())
                    {
                        reader = saved;
                        document = null;
                        if (reader.IsFinalBlock) throw new JsonException("Unexpected end of JSON.");
                        return false;
                    }
                }
                while (reader.TokenType == JsonTokenType.Comment)
                {
                    if (!reader.Read())
                    {
                        reader = saved;
                        document = null;
                        if (reader.IsFinalBlock) throw new JsonException("Unexpected end of JSON.");
                        return false;
                    }
                }
                if (reader.TokenType == JsonTokenType.EndObject || reader.TokenType == JsonTokenType.EndArray)
                {
                    reader = saved;
                    document = null;
                    return false;
                }

                long startByte = reader.TokenStartIndex;
                if (reader.TokenType == JsonTokenType.StartObject || reader.TokenType == JsonTokenType.StartArray)
                {
                    if (!reader.TrySkip())
                    {
                        reader = saved;
                        document = null;
                        return false;
                    }
                }
                byte[] slice = reader.CopySliceFrom(startByte, reader.BytesConsumed);
                document = ParseBuffer(slice, 0, slice.Length, CreateDocumentOptions(reader.CurrentState.Options));
                return true;
            }
            catch (JsonException)
            {
                reader = saved;
                document = null;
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
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
                return;
            JsonBuffer buf = _buffer;
            _root = null;
            _buffer = null;
            if (buf != null) buf.Disposed = true;
        }
    }

    /// <summary>
    /// JSON 只读元素值类型（100% 对齐 .NET 11 System.Text.Json.JsonElement，零反射、零装箱）。
    /// </summary>
    public readonly struct JsonElement
    {
        private readonly JsonDomNode _node;

        internal JsonElement(JsonDomNode node) { _node = node; }
        internal JsonDomNode Node => _node;

        private void CheckNotDisposed()
        {
            if (_node != null && _node.Buffer != null && _node.Buffer.Disposed)
                throw new ObjectDisposedException("JsonDocument");
        }

        public JsonValueKind ValueKind
        {
            get
            {
                CheckNotDisposed();
                return _node == null ? JsonValueKind.Undefined : _node.Kind;
            }
        }

        public JsonElement this[int index]
        {
            get
            {
                CheckNotDisposed();
                if (_node == null || _node.Kind != JsonValueKind.Array)
                    throw new InvalidOperationException("JsonElement is not an Array.");
                if ((uint)index >= (uint)_node.ArrayItems.Count)
                    throw new IndexOutOfRangeException();
                return new JsonElement(_node.ArrayItems[index]);
            }
        }

        public int GetArrayLength()
        {
            CheckNotDisposed();
            if (_node == null || _node.Kind != JsonValueKind.Array)
                throw new InvalidOperationException("JsonElement is not an Array.");
            return _node.ArrayItems.Count;
        }

        public int GetPropertyCount()
        {
            CheckNotDisposed();
            if (_node == null || _node.Kind != JsonValueKind.Object)
                throw new InvalidOperationException("JsonElement is not an Object.");
            return _node.PropNames.Count;
        }

        private static void ValidateUtf16PropertyName(ReadOnlySpan<char> name)
        {
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 >= name.Length || !char.IsLowSurrogate(name[i + 1]))
                        throw new ArgumentException("Invalid UTF-16 surrogate.", "propertyName");
                    i++;
                }
                else if (char.IsLowSurrogate(c))
                {
                    throw new ArgumentException("Invalid UTF-16 surrogate.", "propertyName");
                }
            }
        }

        public JsonElement GetProperty(string propertyName)
        {
            if (propertyName == null) throw new ArgumentNullException(nameof(propertyName));
            if (!TryGetProperty(propertyName, out JsonElement val))
                throw new KeyNotFoundException("Property not found: " + propertyName);
            return val;
        }

        public JsonElement GetProperty(ReadOnlySpan<char> propertyName)
        {
            if (!TryGetProperty(propertyName, out JsonElement val))
                throw new KeyNotFoundException("Property not found: " + new string(propertyName));
            return val;
        }

        public JsonElement GetProperty(ReadOnlySpan<byte> utf8PropertyName)
        {
            if (!TryGetProperty(utf8PropertyName, out JsonElement val))
                throw new KeyNotFoundException("Property not found: " + Encoding.UTF8.GetString(utf8PropertyName));
            return val;
        }

        public bool TryGetProperty(string propertyName, out JsonElement value)
        {
            if (propertyName == null) throw new ArgumentNullException(nameof(propertyName));
            CheckNotDisposed();
            if (_node == null || _node.Kind != JsonValueKind.Object)
                throw new InvalidOperationException("JsonElement is not an Object.");
            ValidateUtf16PropertyName(propertyName.AsSpan());
            for (int i = _node.PropNames.Count - 1; i >= 0; i--)
            {
                if (_node.PropNames[i] == propertyName)
                {
                    value = new JsonElement(_node.PropValues[i]);
                    return true;
                }
            }
            value = default;
            return false;
        }

        public bool TryGetProperty(ReadOnlySpan<char> propertyName, out JsonElement value)
        {
            CheckNotDisposed();
            if (_node == null || _node.Kind != JsonValueKind.Object)
                throw new InvalidOperationException("JsonElement is not an Object.");
            ValidateUtf16PropertyName(propertyName);
            string key = new string(propertyName);
            for (int i = _node.PropNames.Count - 1; i >= 0; i--)
            {
                if (_node.PropNames[i] == key)
                {
                    value = new JsonElement(_node.PropValues[i]);
                    return true;
                }
            }
            value = default;
            return false;
        }

        public bool TryGetProperty(ReadOnlySpan<byte> utf8PropertyName, out JsonElement value)
        {
            CheckNotDisposed();
            if (_node == null || _node.Kind != JsonValueKind.Object)
                throw new InvalidOperationException("JsonElement is not an Object.");
            string key = Encoding.UTF8.GetString(utf8PropertyName);
            for (int i = _node.PropNames.Count - 1; i >= 0; i--)
            {
                if (_node.PropNames[i] == key)
                {
                    value = new JsonElement(_node.PropValues[i]);
                    return true;
                }
            }
            value = default;
            return false;
        }

        public string GetRawText()
        {
            CheckNotDisposed();
            if (_node == null) throw new InvalidOperationException("JsonElement is Undefined.");
            return _node.GetRawText();
        }

        internal ReadOnlySpan<byte> GetRawUtf8Span()
        {
            CheckNotDisposed();
            if (_node == null) return ReadOnlySpan<byte>.Empty;
            if (_node.Buffer != null) return _node.GetRawUtf8Span();
            string raw = _node.GetRawText();
            if (string.IsNullOrEmpty(raw)) return ReadOnlySpan<byte>.Empty;
            return new ReadOnlySpan<byte>(Encoding.UTF8.GetBytes(raw));
        }

        public string GetString()
        {
            CheckNotDisposed();
            if (_node == null) throw new InvalidOperationException("JsonElement is Undefined.");
            if (_node.Kind == JsonValueKind.Null) return null;
            if (_node.Kind != JsonValueKind.String) throw new InvalidOperationException("JsonElement is not a String.");
            if (_node.Buffer != null)
            {
                int s = _node.StartByte + 1;
                int e = _node.EndByte - 1;
                if (e >= s) Utf8JsonReader.ValidateUtf8Strict(_node.Buffer.GetSpan(s, e));
            }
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

        private void EnsureNumber() { CheckNotDisposed(); if (ValueKind != JsonValueKind.Number) throw new InvalidOperationException("JsonElement is not a Number."); }
        private void EnsureString() { CheckNotDisposed(); if (ValueKind != JsonValueKind.String) throw new InvalidOperationException("JsonElement is not a String."); }

        public bool TryGetByte(out byte value) { EnsureNumber(); if (byte.TryParse(_node.GetRawText(), out value)) return true; value = default; return false; }
        public bool TryGetSByte(out sbyte value) { EnsureNumber(); if (sbyte.TryParse(_node.GetRawText(), out value)) return true; value = default; return false; }
        public bool TryGetInt16(out short value) { EnsureNumber(); if (short.TryParse(_node.GetRawText(), out value)) return true; value = default; return false; }
        public bool TryGetUInt16(out ushort value) { EnsureNumber(); if (ushort.TryParse(_node.GetRawText(), out value)) return true; value = default; return false; }
        public bool TryGetInt32(out int value) { EnsureNumber(); if (int.TryParse(_node.GetRawText(), out value)) return true; value = default; return false; }
        public bool TryGetUInt32(out uint value) { EnsureNumber(); if (uint.TryParse(_node.GetRawText(), out value)) return true; value = default; return false; }
        public bool TryGetInt64(out long value) { EnsureNumber(); if (long.TryParse(_node.GetRawText(), out value)) return true; value = default; return false; }
        public bool TryGetUInt64(out ulong value) { EnsureNumber(); if (ulong.TryParse(_node.GetRawText(), out value)) return true; value = default; return false; }
        public bool TryGetSingle(out float value) { EnsureNumber(); if (float.TryParse(_node.GetRawText(), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, out value) && !float.IsNaN(value)) return true; value = default; return false; }
        public bool TryGetDouble(out double value) { EnsureNumber(); if (double.TryParse(_node.GetRawText(), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, out value) && !double.IsNaN(value)) return true; value = default; return false; }
        public bool TryGetDecimal(out decimal value) { EnsureNumber(); if (decimal.TryParse(_node.GetRawText(), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, out value)) return true; value = default; return false; }

        public bool TryGetGuid(out Guid value) { EnsureString(); return Guid.TryParse(_node.StringValue, out value); }
        public bool TryGetDateTime(out DateTime value) { EnsureString(); return JsonIsoDateParser.TryParseDateTime(_node.StringValue, out value); }
        public bool TryGetDateTimeOffset(out DateTimeOffset value) { EnsureString(); return JsonIsoDateParser.TryParseDateTimeOffset(_node.StringValue, out value); }

        public bool TryGetBytesFromBase64(out byte[] value)
        {
            EnsureString();
            try { value = Convert.FromBase64String(_node.StringValue); return true; }
            catch { value = null; return false; }
        }

        public bool ValueEquals(string text)
        {
            CheckNotDisposed();
            if (ValueKind == JsonValueKind.Null) return text == null;
            if (ValueKind != JsonValueKind.String) throw new InvalidOperationException("JsonElement is not a String.");
            if (text == null) return false;
            return _node.StringValue == text;
        }

        public unsafe bool ValueEquals(ReadOnlySpan<char> text)
        {
            CheckNotDisposed();
            if (ValueKind == JsonValueKind.Null) return text._ptr == null;
            if (ValueKind != JsonValueKind.String) throw new InvalidOperationException("JsonElement is not a String.");
            return _node.StringValue.AsSpan().SequenceEqual(text);
        }

        public unsafe bool ValueEquals(ReadOnlySpan<byte> utf8Text)
        {
            CheckNotDisposed();
            if (ValueKind == JsonValueKind.Null) return utf8Text._ptr == null;
            if (ValueKind != JsonValueKind.String) throw new InvalidOperationException("JsonElement is not a String.");
            if (_node.Buffer != null)
            {
                int s = _node.StartByte + 1;
                int e = _node.EndByte - 1;
                if (e >= s)
                {
                    try { Utf8JsonReader.ValidateUtf8Strict(_node.Buffer.GetSpan(s, e)); }
                    catch (InvalidOperationException) { return false; }
                }
            }
            return _node.StringValue == Encoding.UTF8.GetString(utf8Text);
        }

        public JsonElement Clone()
        {
            CheckNotDisposed();
            return _node == null ? default : new JsonElement(_node.Clone());
        }

        public ArrayEnumerator EnumerateArray()
        {
            CheckNotDisposed();
            if (_node == null || _node.Kind != JsonValueKind.Array)
                throw new InvalidOperationException("JsonElement is not an Array.");
            return new ArrayEnumerator(_node.ArrayItems);
        }

        public ObjectEnumerator EnumerateObject()
        {
            CheckNotDisposed();
            if (_node == null || _node.Kind != JsonValueKind.Object)
                throw new InvalidOperationException("JsonElement is not an Object.");
            return new ObjectEnumerator(_node.PropNames, _node.PropNameNodes, _node.PropValues);
        }

        public void WriteTo(Utf8JsonWriter writer)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            CheckNotDisposed();
            if (_node == null) throw new InvalidOperationException("JsonElement is Undefined.");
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
                    try
                    {
                        if (_node.Buffer != null)
                            writer.WriteRawValue(_node.GetRawUtf8Span(), skipInputValidation: false);
                        else
                            writer.WriteRawValue(_node.GetRawText(), skipInputValidation: false);
                    }
                    catch (JsonException)
                    {
                        throw new ArgumentException("Invalid JSON number.", "utf8FormattedNumber");
                    }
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
                    return JsonParser.JsonNumbersEqual(element1._node.GetRawText(), element2._node.GetRawText());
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
            CheckNotDisposed();
            if (_node == null) return string.Empty;
            if (_node.Kind == JsonValueKind.Null) return string.Empty;
            if (_node.Kind == JsonValueKind.True) return bool.TrueString;
            if (_node.Kind == JsonValueKind.False) return bool.FalseString;
            if (_node.Kind == JsonValueKind.String) return _node.StringValue;
            return _node.GetRawText();
        }

        public struct ArrayEnumerator : IEnumerable<JsonElement>, IEnumerator<JsonElement>
        {
            private readonly List<JsonDomNode> _items;
            private int _index;

            internal ArrayEnumerator(List<JsonDomNode> items) { _items = items; _index = -1; }
            public JsonElement Current
            {
                get
                {
                    if (_items == null || _index < 0 || _index >= _items.Count) return default;
                    return new JsonElement(_items[_index]);
                }
            }
            public bool MoveNext()
            {
                if (_items == null) return false;
                if (_index + 1 < _items.Count) { _index++; return true; }
                return false;
            }
            public void Reset() => _index = -1;
            public void Dispose() { }
            public ArrayEnumerator GetEnumerator() => new ArrayEnumerator(_items);
            IEnumerator<JsonElement> IEnumerable<JsonElement>.GetEnumerator() => new ArrayEnumerator(_items);
            Collections.IEnumerator Collections.IEnumerable.GetEnumerator() => new ArrayEnumerator(_items);
            object Collections.IEnumerator.Current => Current;
        }

        public struct ObjectEnumerator : IEnumerable<JsonProperty>, IEnumerator<JsonProperty>
        {
            private readonly List<string> _names;
            private readonly List<JsonDomNode> _nameNodes;
            private readonly List<JsonDomNode> _values;
            private int _index;

            internal ObjectEnumerator(List<string> names, List<JsonDomNode> nameNodes, List<JsonDomNode> values)
            {
                _names = names;
                _nameNodes = nameNodes;
                _values = values;
                _index = -1;
            }
            public JsonProperty Current
            {
                get
                {
                    if (_names == null || _index < 0 || _index >= _names.Count) return default;
                    return new JsonProperty(
                        _names[_index],
                        _nameNodes != null && _index < _nameNodes.Count ? _nameNodes[_index] : null,
                        new JsonElement(_values[_index]));
                }
            }
            public bool MoveNext()
            {
                if (_names == null) return false;
                if (_index + 1 < _names.Count) { _index++; return true; }
                return false;
            }
            public void Reset() => _index = -1;
            public void Dispose() { }
            public ObjectEnumerator GetEnumerator() => new ObjectEnumerator(_names, _nameNodes, _values);
            IEnumerator<JsonProperty> IEnumerable<JsonProperty>.GetEnumerator() => new ObjectEnumerator(_names, _nameNodes, _values);
            Collections.IEnumerator Collections.IEnumerable.GetEnumerator() => new ObjectEnumerator(_names, _nameNodes, _values);
            object Collections.IEnumerator.Current => Current;
        }
    }
}
