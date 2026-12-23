using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipelines;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;

namespace System.Text.Json
{
    public static class JsonSerializer
    {
        public static bool IsReflectionEnabledByDefault => false;

        private static JsonWriterOptions CreateWriterOptions(JsonSerializerOptions options)
        {
            if (options == null) return default;
            return new JsonWriterOptions
            {
                Encoder = options.Encoder,
                Indented = options.WriteIndented,
                IndentCharacter = options.IndentCharacter,
                IndentSize = options.IndentSize,
                MaxDepth = options.MaxDepth,
                NewLine = options.NewLine
            };
        }

        private static JsonReaderOptions CreateReaderOptions(JsonSerializerOptions options)
        {
            if (options == null) return default;
            return new JsonReaderOptions
            {
                AllowTrailingCommas = options.AllowTrailingCommas,
                CommentHandling = options.ReadCommentHandling,
                MaxDepth = options.MaxDepth
            };
        }

        private static JsonDocumentOptions CreateDocumentOptions(JsonSerializerOptions options)
        {
            if (options == null) return default;
            return new JsonDocumentOptions
            {
                AllowDuplicateProperties = options.AllowDuplicateProperties,
                AllowTrailingCommas = options.AllowTrailingCommas,
                CommentHandling = options.ReadCommentHandling,
                MaxDepth = options.MaxDepth
            };
        }

        private static void WriteValueCore<TValue>(Utf8JsonWriter writer, TValue value, JsonSerializerOptions options)
        {
            if (value == null)
            {
                writer.WriteNullValue();
                return;
            }
            if (options != null)
            {
                if (options.TryGetTypeInfo<TValue>(out JsonTypeInfo<TValue> typeInfo))
                {
                    WriteWithTypeInfo(writer, value, typeInfo);
                    return;
                }
                if (options.GetConverter(typeof(TValue)) is JsonConverter<TValue> custom)
                {
                    custom.Write(writer, value, options);
                    return;
                }
            }
            if (value is string s) { writer.WriteStringValue(s); return; }
            if (value is bool b) { writer.WriteBooleanValue(b); return; }
            if (value is int i32) { writer.WriteNumberValue(i32); return; }
            if (value is long i64) { writer.WriteNumberValue(i64); return; }
            if (value is uint u32) { writer.WriteNumberValue(u32); return; }
            if (value is ulong u64) { writer.WriteNumberValue(u64); return; }
            if (value is double f64) { writer.WriteNumberValue(f64); return; }
            if (value is float f32) { writer.WriteNumberValue(f32); return; }
            if (value is decimal dec) { writer.WriteNumberValue(dec); return; }
            if (value is byte u8) { writer.WriteNumberValue(u8); return; }
            if (value is sbyte i8) { writer.WriteNumberValue(i8); return; }
            if (value is short i16) { writer.WriteNumberValue(i16); return; }
            if (value is ushort u16) { writer.WriteNumberValue(u16); return; }
            if (value is char ch) { writer.WriteStringValue(ch.ToString()); return; }
            if (value is Guid g) { writer.WriteStringValue(g); return; }
            if (value is DateTime dt) { writer.WriteStringValue(dt); return; }
            if (value is DateTimeOffset dto) { writer.WriteStringValue(dto); return; }
            if (value is byte[] bytes) { writer.WriteBase64StringValue(bytes); return; }
            if (value is Uri uri) { writer.WriteStringValue(uri.OriginalString); return; }
            if (value is JsonDocument doc) { doc.WriteTo(writer); return; }
            if (value is JsonElement el) { el.WriteTo(writer); return; }
            if (value is JsonNode node) { node.WriteTo(writer, options); return; }
            throw new NotSupportedException("Serialization of type " + typeof(TValue).FullName + " requires a JsonTypeInfo<T> or JsonConverter<T>.");
        }

        private static void WriteWithTypeInfo<TValue>(Utf8JsonWriter writer, TValue value, JsonTypeInfo<TValue> jsonTypeInfo)
        {
            if (jsonTypeInfo.SerializeHandler != null)
            {
                jsonTypeInfo.SerializeHandler(writer, value);
                return;
            }
            if (jsonTypeInfo.Converter is JsonConverter<TValue> typedConverter)
            {
                typedConverter.Write(writer, value, jsonTypeInfo.Options);
                return;
            }
            if (value == null)
            {
                writer.WriteNullValue();
                return;
            }
            if (jsonTypeInfo.Kind == JsonTypeInfoKind.Object && jsonTypeInfo.Properties.Count > 0)
            {
                jsonTypeInfo.OnSerializing?.Invoke(value);
                writer.WriteStartObject();
                for (int i = 0; i < jsonTypeInfo.Properties.Count; i++)
                {
                    JsonPropertyInfo prop = jsonTypeInfo.Properties[i];
                    if (prop.Get == null) continue;
                    object propVal = prop.Get(value);
                    if (prop.ShouldSerialize != null && !prop.ShouldSerialize(value, propVal)) continue;
                    writer.WritePropertyName(prop.Name);
                    if (propVal == null) writer.WriteNullValue();
                    else if (propVal is string ps) writer.WriteStringValue(ps);
                    else if (propVal is bool pb) writer.WriteBooleanValue(pb);
                    else if (propVal is int pi) writer.WriteNumberValue(pi);
                    else if (propVal is long pl) writer.WriteNumberValue(pl);
                    else if (propVal is double pd) writer.WriteNumberValue(pd);
                    else if (propVal is JsonNode pnode) pnode.WriteTo(writer, jsonTypeInfo.Options);
                    else if (propVal is JsonElement pel) pel.WriteTo(writer);
                    else writer.WriteStringValue(propVal.ToString());
                }
                writer.WriteEndObject();
                jsonTypeInfo.OnSerialized?.Invoke(value);
                return;
            }
            WriteValueCore(writer, value, jsonTypeInfo.Options);
        }

        private static TValue ReadValueCore<TValue>(ref Utf8JsonReader reader, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.None && !reader.Read())
                throw new JsonException("Unexpected end of JSON.");

            if (options != null)
            {
                if (options.TryGetTypeInfo<TValue>(out JsonTypeInfo<TValue> typeInfo))
                    return ReadWithTypeInfo(ref reader, typeInfo);
                if (options.GetConverter(typeof(TValue)) is JsonConverter<TValue> custom)
                    return custom.Read(ref reader, typeof(TValue), options);
            }

            if (reader.TokenType == JsonTokenType.Null)
                return default;

            Type t = typeof(TValue);
            if (t == typeof(string)) return (TValue)(object)reader.GetString();
            if (t == typeof(bool)) return (TValue)(object)reader.GetBoolean();
            if (t == typeof(int)) return (TValue)(object)reader.GetInt32();
            if (t == typeof(long)) return (TValue)(object)reader.GetInt64();
            if (t == typeof(uint)) return (TValue)(object)reader.GetUInt32();
            if (t == typeof(ulong)) return (TValue)(object)reader.GetUInt64();
            if (t == typeof(double)) return (TValue)(object)reader.GetDouble();
            if (t == typeof(float)) return (TValue)(object)reader.GetSingle();
            if (t == typeof(decimal)) return (TValue)(object)reader.GetDecimal();
            if (t == typeof(byte)) return (TValue)(object)reader.GetByte();
            if (t == typeof(sbyte)) return (TValue)(object)reader.GetSByte();
            if (t == typeof(short)) return (TValue)(object)reader.GetInt16();
            if (t == typeof(ushort)) return (TValue)(object)reader.GetUInt16();
            if (t == typeof(Guid)) return (TValue)(object)reader.GetGuid();
            if (t == typeof(DateTime)) return (TValue)(object)reader.GetDateTime();
            if (t == typeof(DateTimeOffset)) return (TValue)(object)reader.GetDateTimeOffset();
            if (t == typeof(byte[])) return (TValue)(object)reader.GetBytesFromBase64();
            if (t == typeof(JsonDocument)) return (TValue)(object)JsonDocument.ParseValue(ref reader);
            if (t == typeof(JsonElement)) return (TValue)(object)JsonElement.ParseValue(ref reader);
            if (t == typeof(JsonNode) || t == typeof(JsonObject) || t == typeof(JsonArray) || t == typeof(JsonValue))
            {
                JsonElement el = JsonElement.ParseValue(ref reader);
                return (TValue)(object)JsonNode.Parse(el.GetRawText());
            }

            throw new NotSupportedException("Deserialization of type " + t.FullName + " requires a JsonTypeInfo<T> or JsonConverter<T>.");
        }

        private static TValue ReadWithTypeInfo<TValue>(ref Utf8JsonReader reader, JsonTypeInfo<TValue> jsonTypeInfo)
        {
            if (reader.TokenType == JsonTokenType.None && !reader.Read())
                throw new JsonException("Unexpected end of JSON.");
            if (jsonTypeInfo.Converter is JsonConverter<TValue> typedConverter)
                return typedConverter.Read(ref reader, typeof(TValue), jsonTypeInfo.Options);
            return ReadValueCore<TValue>(ref reader, null);
        }

        // Serialize<TValue>
        public static string Serialize<TValue>(TValue value, JsonSerializerOptions options = null)
        {
            return Encoding.UTF8.GetString(SerializeToUtf8Bytes(value, options));
        }

        public static string Serialize<TValue>(TValue value, JsonTypeInfo<TValue> jsonTypeInfo)
        {
            return Encoding.UTF8.GetString(SerializeToUtf8Bytes(value, jsonTypeInfo));
        }

        public static void Serialize<TValue>(Stream utf8Json, TValue value, JsonSerializerOptions options = null)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            using var writer = new Utf8JsonWriter(utf8Json, CreateWriterOptions(options));
            WriteValueCore(writer, value, options);
        }

        public static void Serialize<TValue>(Stream utf8Json, TValue value, JsonTypeInfo<TValue> jsonTypeInfo)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            if (jsonTypeInfo == null) throw new ArgumentNullException("jsonTypeInfo");
            using var writer = new Utf8JsonWriter(utf8Json, CreateWriterOptions(jsonTypeInfo.Options));
            WriteWithTypeInfo(writer, value, jsonTypeInfo);
        }

        public static void Serialize<TValue>(Utf8JsonWriter writer, TValue value, JsonSerializerOptions options = null)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            WriteValueCore(writer, value, options);
        }

        public static void Serialize<TValue>(Utf8JsonWriter writer, TValue value, JsonTypeInfo<TValue> jsonTypeInfo)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            if (jsonTypeInfo == null) throw new ArgumentNullException("jsonTypeInfo");
            WriteWithTypeInfo(writer, value, jsonTypeInfo);
        }

        public static byte[] SerializeToUtf8Bytes<TValue>(TValue value, JsonSerializerOptions options = null)
        {
            using var ms = new MemoryStream();
            using (var writer = new Utf8JsonWriter(ms, CreateWriterOptions(options)))
            {
                WriteValueCore(writer, value, options);
            }
            return ms.ToArray();
        }

        public static byte[] SerializeToUtf8Bytes<TValue>(TValue value, JsonTypeInfo<TValue> jsonTypeInfo)
        {
            if (jsonTypeInfo == null) throw new ArgumentNullException("jsonTypeInfo");
            using var ms = new MemoryStream();
            using (var writer = new Utf8JsonWriter(ms, CreateWriterOptions(jsonTypeInfo.Options)))
            {
                WriteWithTypeInfo(writer, value, jsonTypeInfo);
            }
            return ms.ToArray();
        }

        public static JsonDocument SerializeToDocument<TValue>(TValue value, JsonSerializerOptions options = null)
        {
            byte[] utf8 = SerializeToUtf8Bytes(value, options);
            return JsonDocument.Parse(new ReadOnlyMemory<byte>(utf8), CreateDocumentOptions(options));
        }

        public static JsonDocument SerializeToDocument<TValue>(TValue value, JsonTypeInfo<TValue> jsonTypeInfo)
        {
            if (jsonTypeInfo == null) throw new ArgumentNullException("jsonTypeInfo");
            byte[] utf8 = SerializeToUtf8Bytes(value, jsonTypeInfo);
            return JsonDocument.Parse(new ReadOnlyMemory<byte>(utf8), CreateDocumentOptions(jsonTypeInfo.Options));
        }

        public static JsonElement SerializeToElement<TValue>(TValue value, JsonSerializerOptions options = null)
        {
            return SerializeToDocument(value, options).RootElement.Clone();
        }

        public static JsonElement SerializeToElement<TValue>(TValue value, JsonTypeInfo<TValue> jsonTypeInfo)
        {
            return SerializeToDocument(value, jsonTypeInfo).RootElement.Clone();
        }

        public static JsonNode SerializeToNode<TValue>(TValue value, JsonSerializerOptions options = null)
        {
            string json = Serialize(value, options);
            return JsonNode.Parse(json);
        }

        public static JsonNode SerializeToNode<TValue>(TValue value, JsonTypeInfo<TValue> jsonTypeInfo)
        {
            string json = Serialize(value, jsonTypeInfo);
            return JsonNode.Parse(json);
        }

        public static Task SerializeAsync<TValue>(Stream utf8Json, TValue value, JsonSerializerOptions options = null, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            Serialize(utf8Json, value, options);
            return Task.CompletedTask;
        }

        public static Task SerializeAsync<TValue>(Stream utf8Json, TValue value, JsonTypeInfo<TValue> jsonTypeInfo, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            Serialize(utf8Json, value, jsonTypeInfo);
            return Task.CompletedTask;
        }

        // Deserialize<TValue>
        public static TValue Deserialize<TValue>(string json, JsonSerializerOptions options = null)
        {
            if (json == null) throw new ArgumentNullException("json");
            return Deserialize<TValue>(Encoding.UTF8.GetBytes(json).AsSpan(), options);
        }

        public static TValue Deserialize<TValue>(string json, JsonTypeInfo<TValue> jsonTypeInfo)
        {
            if (json == null) throw new ArgumentNullException("json");
            return Deserialize(Encoding.UTF8.GetBytes(json).AsSpan(), jsonTypeInfo);
        }

        public static TValue Deserialize<TValue>(ReadOnlySpan<char> json, JsonSerializerOptions options = null)
        {
            return Deserialize<TValue>(new string(json), options);
        }

        public static TValue Deserialize<TValue>(ReadOnlySpan<char> json, JsonTypeInfo<TValue> jsonTypeInfo)
        {
            return Deserialize(new string(json), jsonTypeInfo);
        }

        public static TValue Deserialize<TValue>(ReadOnlySpan<byte> utf8Json, JsonSerializerOptions options = null)
        {
            var reader = new Utf8JsonReader(utf8Json, CreateReaderOptions(options));
            return ReadValueCore<TValue>(ref reader, options);
        }

        public static TValue Deserialize<TValue>(ReadOnlySpan<byte> utf8Json, JsonTypeInfo<TValue> jsonTypeInfo)
        {
            if (jsonTypeInfo == null) throw new ArgumentNullException("jsonTypeInfo");
            var reader = new Utf8JsonReader(utf8Json, CreateReaderOptions(jsonTypeInfo.Options));
            return ReadWithTypeInfo(ref reader, jsonTypeInfo);
        }

        public static TValue Deserialize<TValue>(ref Utf8JsonReader reader, JsonSerializerOptions options = null)
        {
            return ReadValueCore<TValue>(ref reader, options);
        }

        public static TValue Deserialize<TValue>(ref Utf8JsonReader reader, JsonTypeInfo<TValue> jsonTypeInfo)
        {
            if (jsonTypeInfo == null) throw new ArgumentNullException("jsonTypeInfo");
            return ReadWithTypeInfo(ref reader, jsonTypeInfo);
        }

        public static TValue Deserialize<TValue>(Stream utf8Json, JsonSerializerOptions options = null)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            using var ms = new MemoryStream();
            utf8Json.CopyTo(ms);
            return Deserialize<TValue>(ms.ToArray().AsSpan(), options);
        }

        public static TValue Deserialize<TValue>(Stream utf8Json, JsonTypeInfo<TValue> jsonTypeInfo)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            using var ms = new MemoryStream();
            utf8Json.CopyTo(ms);
            return Deserialize(ms.ToArray().AsSpan(), jsonTypeInfo);
        }

        public static TValue Deserialize<TValue>(JsonDocument document, JsonSerializerOptions options = null)
        {
            if (document == null) throw new ArgumentNullException("document");
            return Deserialize<TValue>(document.RootElement, options);
        }

        public static TValue Deserialize<TValue>(JsonDocument document, JsonTypeInfo<TValue> jsonTypeInfo)
        {
            if (document == null) throw new ArgumentNullException("document");
            return Deserialize(document.RootElement, jsonTypeInfo);
        }

        public static TValue Deserialize<TValue>(JsonElement element, JsonSerializerOptions options = null)
        {
            return Deserialize<TValue>(element.GetRawText(), options);
        }

        public static TValue Deserialize<TValue>(JsonElement element, JsonTypeInfo<TValue> jsonTypeInfo)
        {
            return Deserialize(element.GetRawText(), jsonTypeInfo);
        }

        public static TValue Deserialize<TValue>(JsonNode node, JsonSerializerOptions options = null)
        {
            if (node == null) return default;
            return Deserialize<TValue>(node.ToJsonString(options), options);
        }

        public static TValue Deserialize<TValue>(JsonNode node, JsonTypeInfo<TValue> jsonTypeInfo)
        {
            if (node == null) return default;
            if (jsonTypeInfo == null) throw new ArgumentNullException("jsonTypeInfo");
            return Deserialize(node.ToJsonString(jsonTypeInfo.Options), jsonTypeInfo);
        }

        public static ValueTask<TValue> DeserializeAsync<TValue>(Stream utf8Json, JsonSerializerOptions options = null, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<TValue>(cancellationToken);
            return new ValueTask<TValue>(Deserialize<TValue>(utf8Json, options));
        }

        public static ValueTask<TValue> DeserializeAsync<TValue>(Stream utf8Json, JsonTypeInfo<TValue> jsonTypeInfo, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<TValue>(cancellationToken);
            return new ValueTask<TValue>(Deserialize(utf8Json, jsonTypeInfo));
        }

        public static async IAsyncEnumerable<TValue> DeserializeAsyncEnumerable<TValue>(
            Stream utf8Json,
            JsonSerializerOptions options = null,
            [Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            using JsonDocument doc = await JsonDocument.ParseAsync(utf8Json, CreateDocumentOptions(options), cancellationToken).ConfigureAwait(false);
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in doc.RootElement.EnumerateArray())
                {
                    yield return Deserialize<TValue>(item, options);
                }
            }
        }

        public static IAsyncEnumerable<TValue> DeserializeAsyncEnumerable<TValue>(
            Stream utf8Json,
            bool topLevelValues,
            JsonSerializerOptions options = null,
            CancellationToken cancellationToken = default)
        {
            _ = topLevelValues;
            return DeserializeAsyncEnumerable<TValue>(utf8Json, options, cancellationToken);
        }

        public static async IAsyncEnumerable<TValue> DeserializeAsyncEnumerable<TValue>(
            Stream utf8Json,
            JsonTypeInfo<TValue> jsonTypeInfo,
            [Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            if (jsonTypeInfo == null) throw new ArgumentNullException("jsonTypeInfo");
            using JsonDocument doc = await JsonDocument.ParseAsync(utf8Json, CreateDocumentOptions(jsonTypeInfo.Options), cancellationToken).ConfigureAwait(false);
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in doc.RootElement.EnumerateArray())
                {
                    yield return Deserialize(item, jsonTypeInfo);
                }
            }
        }

        public static IAsyncEnumerable<TValue> DeserializeAsyncEnumerable<TValue>(
            Stream utf8Json,
            JsonTypeInfo<TValue> jsonTypeInfo,
            bool topLevelValues,
            CancellationToken cancellationToken = default)
        {
            _ = topLevelValues;
            return DeserializeAsyncEnumerable(utf8Json, jsonTypeInfo, cancellationToken);
        }

        public static async Task SerializeAsyncEnumerable<TValue>(
            Stream utf8Json,
            IAsyncEnumerable<TValue> value,
            JsonTypeInfo<TValue> jsonTypeInfo,
            bool topLevelValues = false,
            CancellationToken cancellationToken = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            if (value == null) throw new ArgumentNullException("value");
            if (jsonTypeInfo == null) throw new ArgumentNullException("jsonTypeInfo");
            _ = topLevelValues;
            using var writer = new Utf8JsonWriter(utf8Json, CreateWriterOptions(jsonTypeInfo.Options));
            writer.WriteStartArray();
            await using (var enumerator = value.GetAsyncEnumerator(cancellationToken))
            {
                while (await enumerator.MoveNextAsync().ConfigureAwait(false))
                {
                    WriteWithTypeInfo(writer, enumerator.Current, jsonTypeInfo);
                }
            }
            writer.WriteEndArray();
            writer.Flush();
        }

        public static async Task SerializeAsyncEnumerable<TValue>(
            Stream utf8Json,
            IAsyncEnumerable<TValue> value,
            bool topLevelValues = false,
            JsonSerializerOptions options = null,
            CancellationToken cancellationToken = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            if (value == null) throw new ArgumentNullException("value");
            _ = topLevelValues;
            using var writer = new Utf8JsonWriter(utf8Json, CreateWriterOptions(options));
            writer.WriteStartArray();
            await using (var enumerator = value.GetAsyncEnumerator(cancellationToken))
            {
                while (await enumerator.MoveNextAsync().ConfigureAwait(false))
                {
                    WriteValueCore(writer, enumerator.Current, options);
                }
            }
            writer.WriteEndArray();
            writer.Flush();
        }

        // Non-generic JsonTypeInfo overloads (metadata-driven, zero reflection)
        public static string Serialize(object value, JsonTypeInfo jsonTypeInfo)
        {
            return Encoding.UTF8.GetString(SerializeToUtf8Bytes(value, jsonTypeInfo));
        }

        public static void Serialize(Stream utf8Json, object value, JsonTypeInfo jsonTypeInfo)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            if (jsonTypeInfo == null) throw new ArgumentNullException("jsonTypeInfo");
            using var writer = new Utf8JsonWriter(utf8Json, CreateWriterOptions(jsonTypeInfo.Options));
            WriteUntypedWithTypeInfo(writer, value, jsonTypeInfo);
        }

        public static void Serialize(Utf8JsonWriter writer, object value, JsonTypeInfo jsonTypeInfo)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            if (jsonTypeInfo == null) throw new ArgumentNullException("jsonTypeInfo");
            WriteUntypedWithTypeInfo(writer, value, jsonTypeInfo);
        }

        public static byte[] SerializeToUtf8Bytes(object value, JsonTypeInfo jsonTypeInfo)
        {
            if (jsonTypeInfo == null) throw new ArgumentNullException("jsonTypeInfo");
            using var ms = new MemoryStream();
            using (var writer = new Utf8JsonWriter(ms, CreateWriterOptions(jsonTypeInfo.Options)))
            {
                WriteUntypedWithTypeInfo(writer, value, jsonTypeInfo);
            }
            return ms.ToArray();
        }

        public static JsonDocument SerializeToDocument(object value, JsonTypeInfo jsonTypeInfo)
        {
            byte[] utf8 = SerializeToUtf8Bytes(value, jsonTypeInfo);
            return JsonDocument.Parse(new ReadOnlyMemory<byte>(utf8), CreateDocumentOptions(jsonTypeInfo.Options));
        }

        public static JsonElement SerializeToElement(object value, JsonTypeInfo jsonTypeInfo)
        {
            return SerializeToDocument(value, jsonTypeInfo).RootElement.Clone();
        }

        public static JsonNode SerializeToNode(object value, JsonTypeInfo jsonTypeInfo)
        {
            return JsonNode.Parse(Serialize(value, jsonTypeInfo));
        }

        public static Task SerializeAsync(Stream utf8Json, object value, JsonTypeInfo jsonTypeInfo, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            Serialize(utf8Json, value, jsonTypeInfo);
            return Task.CompletedTask;
        }

        public static object Deserialize(string json, JsonTypeInfo jsonTypeInfo)
        {
            if (json == null) throw new ArgumentNullException("json");
            return Deserialize(Encoding.UTF8.GetBytes(json).AsSpan(), jsonTypeInfo);
        }

        public static object Deserialize(ReadOnlySpan<char> json, JsonTypeInfo jsonTypeInfo)
        {
            return Deserialize(new string(json), jsonTypeInfo);
        }

        public static object Deserialize(ReadOnlySpan<byte> utf8Json, JsonTypeInfo jsonTypeInfo)
        {
            if (jsonTypeInfo == null) throw new ArgumentNullException("jsonTypeInfo");
            var reader = new Utf8JsonReader(utf8Json, CreateReaderOptions(jsonTypeInfo.Options));
            return Deserialize(ref reader, jsonTypeInfo);
        }

        public static object Deserialize(ref Utf8JsonReader reader, JsonTypeInfo jsonTypeInfo)
        {
            if (jsonTypeInfo == null) throw new ArgumentNullException("jsonTypeInfo");
            if (reader.TokenType == JsonTokenType.None && !reader.Read())
                throw new JsonException("Unexpected end of JSON.");
            if (reader.TokenType == JsonTokenType.Null)
                return null;
            return JsonElement.ParseValue(ref reader);
        }

        public static object Deserialize(Stream utf8Json, JsonTypeInfo jsonTypeInfo)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            using var ms = new MemoryStream();
            utf8Json.CopyTo(ms);
            return Deserialize(ms.ToArray().AsSpan(), jsonTypeInfo);
        }

        public static object Deserialize(JsonDocument document, JsonTypeInfo jsonTypeInfo)
        {
            if (document == null) throw new ArgumentNullException("document");
            return Deserialize(document.RootElement, jsonTypeInfo);
        }

        public static object Deserialize(JsonElement element, JsonTypeInfo jsonTypeInfo)
        {
            return Deserialize(element.GetRawText(), jsonTypeInfo);
        }

        public static object Deserialize(JsonNode node, JsonTypeInfo jsonTypeInfo)
        {
            if (node == null) return null;
            if (jsonTypeInfo == null) throw new ArgumentNullException("jsonTypeInfo");
            return Deserialize(node.ToJsonString(jsonTypeInfo.Options), jsonTypeInfo);
        }

        public static ValueTask<object> DeserializeAsync(Stream utf8Json, JsonTypeInfo jsonTypeInfo, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<object>(cancellationToken);
            return new ValueTask<object>(Deserialize(utf8Json, jsonTypeInfo));
        }

        // ---------------------------------------------------------------------
        // System.IO.Pipelines overloads
        // ---------------------------------------------------------------------
        public static async Task SerializeAsync<TValue>(PipeWriter utf8Json, TValue value, JsonSerializerOptions options = null, CancellationToken cancellationToken = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            cancellationToken.ThrowIfCancellationRequested();
            byte[] utf8 = SerializeToUtf8Bytes(value, options);
            await utf8Json.WriteAsync(new ReadOnlyMemory<byte>(utf8), cancellationToken).ConfigureAwait(false);
        }

        public static async Task SerializeAsync<TValue>(PipeWriter utf8Json, TValue value, JsonTypeInfo<TValue> jsonTypeInfo, CancellationToken cancellationToken = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            cancellationToken.ThrowIfCancellationRequested();
            byte[] utf8 = SerializeToUtf8Bytes(value, jsonTypeInfo);
            await utf8Json.WriteAsync(new ReadOnlyMemory<byte>(utf8), cancellationToken).ConfigureAwait(false);
        }

        public static async Task SerializeAsync(PipeWriter utf8Json, object value, JsonTypeInfo jsonTypeInfo, CancellationToken cancellationToken = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            if (jsonTypeInfo == null) throw new ArgumentNullException("jsonTypeInfo");
            cancellationToken.ThrowIfCancellationRequested();
            byte[] utf8 = SerializeToUtf8Bytes(value, jsonTypeInfo);
            await utf8Json.WriteAsync(new ReadOnlyMemory<byte>(utf8), cancellationToken).ConfigureAwait(false);
        }

        public static Task SerializeAsync(PipeWriter utf8Json, object value, Type inputType, JsonSerializerOptions options, CancellationToken cancellationToken = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            if (inputType == null) throw new ArgumentNullException("inputType");
            JsonTypeInfo typeInfo = (options ?? JsonSerializerOptions.Default).GetTypeInfo(inputType);
            return SerializeAsync(utf8Json, value, typeInfo, cancellationToken);
        }

        public static Task SerializeAsync(PipeWriter utf8Json, object value, Type inputType, JsonSerializerContext context, CancellationToken cancellationToken = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            if (inputType == null) throw new ArgumentNullException("inputType");
            if (context == null) throw new ArgumentNullException("context");
            JsonTypeInfo typeInfo = context.GetTypeInfo(inputType);
            if (typeInfo == null)
                throw new NotSupportedException("JsonTypeInfo metadata is not available for type " + inputType.FullName + ".");
            return SerializeAsync(utf8Json, value, typeInfo, cancellationToken);
        }

        public static Task SerializeAsyncEnumerable<TValue>(PipeWriter utf8Json, IAsyncEnumerable<TValue> value, JsonTypeInfo<TValue> jsonTypeInfo, bool topLevelValues = false, CancellationToken cancellationToken = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            if (jsonTypeInfo == null) throw new ArgumentNullException("jsonTypeInfo");
            return SerializeAsyncEnumerableToPipeAsync(utf8Json, value, jsonTypeInfo, topLevelValues, cancellationToken);
        }

        public static Task SerializeAsyncEnumerable<TValue>(PipeWriter utf8Json, IAsyncEnumerable<TValue> value, bool topLevelValues = false, JsonSerializerOptions options = null, CancellationToken cancellationToken = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            return SerializeAsyncEnumerableToPipeAsync(utf8Json, value, options, topLevelValues, cancellationToken);
        }

        private static async Task SerializeAsyncEnumerableToPipeAsync<TValue>(PipeWriter writer, IAsyncEnumerable<TValue> value, JsonTypeInfo<TValue> jsonTypeInfo, bool topLevelValues, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var ms = new MemoryStream();
            await SerializeAsyncEnumerable(ms, value, jsonTypeInfo, topLevelValues, cancellationToken).ConfigureAwait(false);
            byte[] utf8 = ms.ToArray();
            await writer.WriteAsync(new ReadOnlyMemory<byte>(utf8), cancellationToken).ConfigureAwait(false);
        }

        private static async Task SerializeAsyncEnumerableToPipeAsync<TValue>(PipeWriter writer, IAsyncEnumerable<TValue> value, JsonSerializerOptions options, bool topLevelValues, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var ms = new MemoryStream();
            await SerializeAsyncEnumerable(ms, value, topLevelValues, options, cancellationToken).ConfigureAwait(false);
            byte[] utf8 = ms.ToArray();
            await writer.WriteAsync(new ReadOnlyMemory<byte>(utf8), cancellationToken).ConfigureAwait(false);
        }

        public static async ValueTask<TValue> DeserializeAsync<TValue>(PipeReader utf8Json, JsonSerializerOptions options = null, CancellationToken cancellationToken = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            byte[] utf8 = await ReadPipeToEndAsync(utf8Json, cancellationToken).ConfigureAwait(false);
            return Deserialize<TValue>(new ReadOnlySpan<byte>(utf8), options);
        }

        public static async ValueTask<TValue> DeserializeAsync<TValue>(PipeReader utf8Json, JsonTypeInfo<TValue> jsonTypeInfo, CancellationToken cancellationToken = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            if (jsonTypeInfo == null) throw new ArgumentNullException("jsonTypeInfo");
            byte[] utf8 = await ReadPipeToEndAsync(utf8Json, cancellationToken).ConfigureAwait(false);
            return Deserialize<TValue>(new ReadOnlySpan<byte>(utf8), jsonTypeInfo);
        }

        public static async ValueTask<object> DeserializeAsync(PipeReader utf8Json, JsonTypeInfo jsonTypeInfo, CancellationToken cancellationToken = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            if (jsonTypeInfo == null) throw new ArgumentNullException("jsonTypeInfo");
            byte[] utf8 = await ReadPipeToEndAsync(utf8Json, cancellationToken).ConfigureAwait(false);
            return Deserialize(new ReadOnlySpan<byte>(utf8), jsonTypeInfo);
        }

        public static async ValueTask<object> DeserializeAsync(PipeReader utf8Json, Type returnType, JsonSerializerOptions options, CancellationToken cancellationToken = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            if (returnType == null) throw new ArgumentNullException("returnType");
            JsonTypeInfo typeInfo = (options ?? JsonSerializerOptions.Default).GetTypeInfo(returnType);
            byte[] utf8 = await ReadPipeToEndAsync(utf8Json, cancellationToken).ConfigureAwait(false);
            return Deserialize(new ReadOnlySpan<byte>(utf8), typeInfo);
        }

        public static async ValueTask<object> DeserializeAsync(PipeReader utf8Json, Type returnType, JsonSerializerContext context, CancellationToken cancellationToken = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            if (returnType == null) throw new ArgumentNullException("returnType");
            if (context == null) throw new ArgumentNullException("context");
            JsonTypeInfo typeInfo = context.GetTypeInfo(returnType);
            if (typeInfo == null)
                throw new NotSupportedException("JsonTypeInfo metadata is not available for type " + returnType.FullName + ".");
            byte[] utf8 = await ReadPipeToEndAsync(utf8Json, cancellationToken).ConfigureAwait(false);
            return Deserialize(new ReadOnlySpan<byte>(utf8), typeInfo);
        }

        public static async IAsyncEnumerable<TValue> DeserializeAsyncEnumerable<TValue>(
            PipeReader utf8Json,
            JsonSerializerOptions options = null,
            [Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            byte[] utf8 = await ReadPipeToEndAsync(utf8Json, cancellationToken).ConfigureAwait(false);
            using JsonDocument doc = JsonDocument.Parse(new ReadOnlyMemory<byte>(utf8), CreateDocumentOptions(options));
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in doc.RootElement.EnumerateArray())
                {
                    yield return Deserialize<TValue>(item, options);
                }
            }
        }

        public static IAsyncEnumerable<TValue> DeserializeAsyncEnumerable<TValue>(
            PipeReader utf8Json,
            bool topLevelValues,
            JsonSerializerOptions options = null,
            CancellationToken cancellationToken = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            _ = topLevelValues;
            return DeserializeAsyncEnumerable<TValue>(utf8Json, options, cancellationToken);
        }

        public static async IAsyncEnumerable<TValue> DeserializeAsyncEnumerable<TValue>(
            PipeReader utf8Json,
            JsonTypeInfo<TValue> jsonTypeInfo,
            [Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            if (jsonTypeInfo == null) throw new ArgumentNullException("jsonTypeInfo");
            byte[] utf8 = await ReadPipeToEndAsync(utf8Json, cancellationToken).ConfigureAwait(false);
            using JsonDocument doc = JsonDocument.Parse(new ReadOnlyMemory<byte>(utf8), CreateDocumentOptions(jsonTypeInfo.Options));
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in doc.RootElement.EnumerateArray())
                {
                    yield return Deserialize(item, jsonTypeInfo);
                }
            }
        }

        public static IAsyncEnumerable<TValue> DeserializeAsyncEnumerable<TValue>(
            PipeReader utf8Json,
            JsonTypeInfo<TValue> jsonTypeInfo,
            bool topLevelValues,
            CancellationToken cancellationToken = default)
        {
            if (utf8Json == null) throw new ArgumentNullException("utf8Json");
            _ = topLevelValues;
            return DeserializeAsyncEnumerable<TValue>(utf8Json, jsonTypeInfo, cancellationToken);
        }

        private static async ValueTask<byte[]> ReadPipeToEndAsync(PipeReader reader, CancellationToken cancellationToken)
        {
            using var ms = new MemoryStream();
            while (true)
            {
                ReadResult result = await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
                if (result.IsCanceled) break;
                ReadOnlySequence<byte> buffer = result.Buffer;
                if (!buffer.IsEmpty)
                {
                    byte[] chunk = buffer.ToArray();
                    ms.Write(chunk, 0, chunk.Length);
                }
                reader.AdvanceTo(buffer.End);
                if (result.IsCompleted) break;
            }
            return ms.ToArray();
        }

        private static void WriteUntypedWithTypeInfo(Utf8JsonWriter writer, object value, JsonTypeInfo jsonTypeInfo)
        {
            if (value == null)
            {
                writer.WriteNullValue();
                return;
            }
            if (jsonTypeInfo.Kind == JsonTypeInfoKind.Object && jsonTypeInfo.Properties.Count > 0)
            {
                jsonTypeInfo.OnSerializing?.Invoke(value);
                writer.WriteStartObject();
                for (int i = 0; i < jsonTypeInfo.Properties.Count; i++)
                {
                    JsonPropertyInfo prop = jsonTypeInfo.Properties[i];
                    if (prop.Get == null) continue;
                    object propVal = prop.Get(value);
                    if (prop.ShouldSerialize != null && !prop.ShouldSerialize(value, propVal)) continue;
                    writer.WritePropertyName(prop.Name);
                    if (propVal == null) writer.WriteNullValue();
                    else if (propVal is string ps) writer.WriteStringValue(ps);
                    else if (propVal is bool pb) writer.WriteBooleanValue(pb);
                    else if (propVal is int pi) writer.WriteNumberValue(pi);
                    else if (propVal is long pl) writer.WriteNumberValue(pl);
                    else if (propVal is double pd) writer.WriteNumberValue(pd);
                    else if (propVal is JsonNode pnode) pnode.WriteTo(writer, jsonTypeInfo.Options);
                    else if (propVal is JsonElement pel) pel.WriteTo(writer);
                    else writer.WriteStringValue(propVal.ToString());
                }
                writer.WriteEndObject();
                jsonTypeInfo.OnSerialized?.Invoke(value);
                return;
            }
            WriteValueCore(writer, value, jsonTypeInfo.Options);
        }
    }
}
