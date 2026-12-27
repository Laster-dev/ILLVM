using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipelines;
using System.Reflection;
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
            if (options != null && options.GetConverter(typeof(TValue)) is JsonConverter<TValue> custom)
            {
                custom.Write(writer, value, options);
                return;
            }
            if (TryWriteKnownValue(writer, value, options))
                return;
            JsonSerializerOptions effective = options ?? JsonSerializerOptions.Default;
            if (effective.TryGetTypeInfo(typeof(TValue), out JsonTypeInfo typeInfo))
            {
                WriteWithTypeInfoObject(writer, value, typeInfo);
                return;
            }
            throw new NotSupportedException("Serialization of type " + typeof(TValue).FullName + " requires a JsonTypeInfo<T> or JsonConverter<T>.");
        }

        internal static string FormatDictionaryKey(string key, JsonSerializerOptions options)
        {
            if (options != null && options.DictionaryKeyPolicy != null)
                return options.DictionaryKeyPolicy.ConvertName(key);
            return key;
        }

        private static bool TryWriteKnownValue(Utf8JsonWriter writer, object value, JsonSerializerOptions options)
        {
            if (value is string s) { writer.WriteStringValue(s); return true; }
            if (value is bool b) { writer.WriteBooleanValue(b); return true; }
            if (value is int i32) { writer.WriteNumberValue(i32); return true; }
            if (value is long i64) { writer.WriteNumberValue(i64); return true; }
            if (value is uint u32) { writer.WriteNumberValue(u32); return true; }
            if (value is ulong u64) { writer.WriteNumberValue(u64); return true; }
            if (value is double f64) { writer.WriteNumberValue(f64); return true; }
            if (value is float f32) { writer.WriteNumberValue(f32); return true; }
            if (value is decimal dec) { writer.WriteNumberValue(dec); return true; }
            if (value is byte u8) { writer.WriteNumberValue(u8); return true; }
            if (value is sbyte i8) { writer.WriteNumberValue(i8); return true; }
            if (value is short i16) { writer.WriteNumberValue(i16); return true; }
            if (value is ushort u16) { writer.WriteNumberValue(u16); return true; }
            if (value is char ch) { writer.WriteStringValue(ch.ToString()); return true; }
            if (value is Guid g) { writer.WriteStringValue(g); return true; }
            if (value is DateTime dt) { writer.WriteStringValue(dt); return true; }
            if (value is DateTimeOffset dto) { writer.WriteStringValue(dto); return true; }
            if (value is byte[] bytes) { writer.WriteBase64StringValue(bytes); return true; }
            if (value is Uri uri) { writer.WriteStringValue(uri.OriginalString); return true; }
            if (value is JsonDocument doc) { doc.WriteTo(writer); return true; }
            if (value is JsonElement el) { el.WriteTo(writer); return true; }
            if (value is JsonNode node) { node.WriteTo(writer, options); return true; }

            // 字典集合（必须在 IEnumerable 之前检查）
            if (value is IDictionary<string, string> dictStr)
            {
                writer.WriteStartObject();
                foreach (KeyValuePair<string, string> kv in dictStr)
                {
                    writer.WritePropertyName(FormatDictionaryKey(kv.Key, options));
                    if (kv.Value == null) writer.WriteNullValue(); else writer.WriteStringValue(kv.Value);
                }
                writer.WriteEndObject();
                return true;
            }
            if (value is IDictionary<string, int> dictInt)
            {
                writer.WriteStartObject();
                foreach (KeyValuePair<string, int> kv in dictInt) { writer.WritePropertyName(FormatDictionaryKey(kv.Key, options)); writer.WriteNumberValue(kv.Value); }
                writer.WriteEndObject();
                return true;
            }
            if (value is IDictionary<string, long> dictLong)
            {
                writer.WriteStartObject();
                foreach (KeyValuePair<string, long> kv in dictLong) { writer.WritePropertyName(FormatDictionaryKey(kv.Key, options)); writer.WriteNumberValue(kv.Value); }
                writer.WriteEndObject();
                return true;
            }
            if (value is IDictionary<string, double> dictDbl)
            {
                writer.WriteStartObject();
                foreach (KeyValuePair<string, double> kv in dictDbl) { writer.WritePropertyName(FormatDictionaryKey(kv.Key, options)); writer.WriteNumberValue(kv.Value); }
                writer.WriteEndObject();
                return true;
            }
            if (value is IDictionary<string, bool> dictBool)
            {
                writer.WriteStartObject();
                foreach (KeyValuePair<string, bool> kv in dictBool) { writer.WritePropertyName(FormatDictionaryKey(kv.Key, options)); writer.WriteBooleanValue(kv.Value); }
                writer.WriteEndObject();
                return true;
            }
            if (value is IDictionary<string, JsonNode> dictNode)
            {
                writer.WriteStartObject();
                foreach (KeyValuePair<string, JsonNode> kv in dictNode)
                {
                    writer.WritePropertyName(FormatDictionaryKey(kv.Key, options));
                    if (kv.Value == null) writer.WriteNullValue(); else kv.Value.WriteTo(writer, options);
                }
                writer.WriteEndObject();
                return true;
            }
            if (value is IDictionary<string, object> dictObj)
            {
                writer.WriteStartObject();
                foreach (KeyValuePair<string, object> kv in dictObj)
                {
                    writer.WritePropertyName(FormatDictionaryKey(kv.Key, options));
                    WritePropertyValue(writer, kv.Value, options);
                }
                writer.WriteEndObject();
                return true;
            }
            if (value is IReadOnlyDictionary<string, string> roDictStr)
            {
                writer.WriteStartObject();
                foreach (KeyValuePair<string, string> kv in roDictStr)
                {
                    writer.WritePropertyName(FormatDictionaryKey(kv.Key, options));
                    if (kv.Value == null) writer.WriteNullValue(); else writer.WriteStringValue(kv.Value);
                }
                writer.WriteEndObject();
                return true;
            }
            if (value is IReadOnlyDictionary<string, object> roDictObj)
            {
                writer.WriteStartObject();
                foreach (KeyValuePair<string, object> kv in roDictObj)
                {
                    writer.WritePropertyName(FormatDictionaryKey(kv.Key, options));
                    WritePropertyValue(writer, kv.Value, options);
                }
                writer.WriteEndObject();
                return true;
            }
            if (value is IJsonDictionarySerializable anyDict)
            {
                anyDict.WriteJsonObject(writer, options);
                return true;
            }

            // 强类型 IEnumerable<T> 零装箱数组序列化
            if (value is IEnumerable<string> strSeq)
            {
                writer.WriteStartArray();
                foreach (string item in strSeq) { if (item == null) writer.WriteNullValue(); else writer.WriteStringValue(item); }
                writer.WriteEndArray();
                return true;
            }
            if (value is IEnumerable<double> dblSeq)
            {
                writer.WriteStartArray();
                foreach (double item in dblSeq) writer.WriteNumberValue(item);
                writer.WriteEndArray();
                return true;
            }
            if (value is IEnumerable<float> fltSeq)
            {
                writer.WriteStartArray();
                foreach (float item in fltSeq) writer.WriteNumberValue(item);
                writer.WriteEndArray();
                return true;
            }
            if (value is IEnumerable<decimal> decSeq)
            {
                writer.WriteStartArray();
                foreach (decimal item in decSeq) writer.WriteNumberValue(item);
                writer.WriteEndArray();
                return true;
            }
            if (value is IEnumerable<int> intSeq)
            {
                writer.WriteStartArray();
                foreach (int item in intSeq) writer.WriteNumberValue(item);
                writer.WriteEndArray();
                return true;
            }
            if (value is IEnumerable<long> longSeq)
            {
                writer.WriteStartArray();
                foreach (long item in longSeq) writer.WriteNumberValue(item);
                writer.WriteEndArray();
                return true;
            }
            if (value is IEnumerable<uint> uintSeq)
            {
                writer.WriteStartArray();
                foreach (uint item in uintSeq) writer.WriteNumberValue(item);
                writer.WriteEndArray();
                return true;
            }
            if (value is IEnumerable<ulong> ulongSeq)
            {
                writer.WriteStartArray();
                foreach (ulong item in ulongSeq) writer.WriteNumberValue(item);
                writer.WriteEndArray();
                return true;
            }
            if (value is IEnumerable<bool> boolSeq)
            {
                writer.WriteStartArray();
                foreach (bool item in boolSeq) writer.WriteBooleanValue(item);
                writer.WriteEndArray();
                return true;
            }
            if (value is IEnumerable<short> i16Seq)
            {
                writer.WriteStartArray();
                foreach (short item in i16Seq) writer.WriteNumberValue(item);
                writer.WriteEndArray();
                return true;
            }
            if (value is IEnumerable<ushort> u16Seq)
            {
                writer.WriteStartArray();
                foreach (ushort item in u16Seq) writer.WriteNumberValue(item);
                writer.WriteEndArray();
                return true;
            }
            if (value is IEnumerable<sbyte> i8Seq)
            {
                writer.WriteStartArray();
                foreach (sbyte item in i8Seq) writer.WriteNumberValue(item);
                writer.WriteEndArray();
                return true;
            }
            if (value is IEnumerable<byte> u8Seq)
            {
                writer.WriteStartArray();
                foreach (byte item in u8Seq) writer.WriteNumberValue(item);
                writer.WriteEndArray();
                return true;
            }
            if (value is IEnumerable<Guid> guidSeq)
            {
                writer.WriteStartArray();
                foreach (Guid item in guidSeq) writer.WriteStringValue(item);
                writer.WriteEndArray();
                return true;
            }
            if (value is IEnumerable<DateTime> dtSeq)
            {
                writer.WriteStartArray();
                foreach (DateTime item in dtSeq) writer.WriteStringValue(item);
                writer.WriteEndArray();
                return true;
            }
            if (value is IEnumerable<DateTimeOffset> dtoSeq)
            {
                writer.WriteStartArray();
                foreach (DateTimeOffset item in dtoSeq) writer.WriteStringValue(item);
                writer.WriteEndArray();
                return true;
            }
            if (value is IEnumerable<JsonElement> elSeq)
            {
                writer.WriteStartArray();
                foreach (JsonElement item in elSeq) item.WriteTo(writer);
                writer.WriteEndArray();
                return true;
            }
            if (value is IEnumerable<JsonNode> nodeSeq)
            {
                writer.WriteStartArray();
                foreach (JsonNode item in nodeSeq) { if (item == null) writer.WriteNullValue(); else item.WriteTo(writer, options); }
                writer.WriteEndArray();
                return true;
            }
            if (value is IEnumerable<object> objSeq)
            {
                writer.WriteStartArray();
                foreach (object item in objSeq) WritePropertyValue(writer, item, options);
                writer.WriteEndArray();
                return true;
            }
            if (value is Collections.IEnumerable nonGenSeq)
            {
                writer.WriteStartArray();
                Collections.IEnumerator en = nonGenSeq.GetEnumerator();
                while (en.MoveNext()) WritePropertyValue(writer, en.Current, options);
                writer.WriteEndArray();
                return true;
            }
            return false;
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
            if (jsonTypeInfo.Kind == JsonTypeInfoKind.Object)
            {
                WriteWithTypeInfoObject(writer, value, jsonTypeInfo);
                return;
            }
            WriteValueCore(writer, value, jsonTypeInfo.Options);
        }

        [ThreadStatic]
        private static ReferenceResolver t_activeRefResolver;
        [ThreadStatic]
        private static bool t_ignoreCycles;

        private static void WriteWithTypeInfoObject(Utf8JsonWriter writer, object value, JsonTypeInfo jsonTypeInfo)
        {
            if (value == null)
            {
                writer.WriteNullValue();
                return;
            }
            if (jsonTypeInfo.Converter != null && jsonTypeInfo.Kind != JsonTypeInfoKind.Object)
            {
                WriteValueCore(writer, value, jsonTypeInfo.Options);
                return;
            }
            if (jsonTypeInfo.Kind == JsonTypeInfoKind.Object)
            {
                bool ownsRefScope = false;
                ReferenceResolver refResolver = t_activeRefResolver;
                bool ignoreCycles = t_ignoreCycles;
                if (refResolver == null && jsonTypeInfo.Options?.ReferenceHandler != null)
                {
                    refResolver = jsonTypeInfo.Options.ReferenceHandler.CreateResolver();
                    ignoreCycles = ReferenceEquals(jsonTypeInfo.Options.ReferenceHandler, ReferenceHandler.IgnoreCycles);
                    t_activeRefResolver = refResolver;
                    t_ignoreCycles = ignoreCycles;
                    ownsRefScope = true;
                }

                try
                {
                    string refIdToWrite = null;
                    if (refResolver != null)
                    {
                        string id = refResolver.GetReference(value, out bool alreadyExists);
                        if (alreadyExists)
                        {
                            if (ignoreCycles)
                            {
                                writer.WriteNullValue();
                                return;
                            }
                            writer.WriteStartObject();
                            writer.WriteString("$ref", id);
                            writer.WriteEndObject();
                            return;
                        }
                        if (!ignoreCycles) refIdToWrite = id;
                    }

                    JsonTypeInfo effectiveInfo = jsonTypeInfo;
                    object discriminator = null;
                    string discriminatorPropName = null;

                    JsonPolymorphismOptions poly = jsonTypeInfo.PolymorphismOptions;
                    if (poly != null && poly.DerivedTypes != null && poly.DerivedTypes.Count > 0)
                    {
                        Type runtimeType = value.GetType();
                        bool matched = false;
                        for (int i = 0; i < poly.DerivedTypes.Count; i++)
                        {
                            JsonDerivedType dt = poly.DerivedTypes[i];
                            if (dt.DerivedType == runtimeType)
                            {
                                matched = true;
                                discriminator = dt.TypeDiscriminator;
                                discriminatorPropName = string.IsNullOrEmpty(poly.TypeDiscriminatorPropertyName) ? "$type" : poly.TypeDiscriminatorPropertyName;
                                if (runtimeType != jsonTypeInfo.Type)
                                {
                                    JsonSerializerOptions opt = jsonTypeInfo.Options ?? JsonSerializerOptions.Default;
                                    if (opt.TryGetTypeInfo(runtimeType, out JsonTypeInfo derivedInfo) && derivedInfo.Kind == JsonTypeInfoKind.Object)
                                        effectiveInfo = derivedInfo;
                                }
                                break;
                            }
                        }

                        if (!matched && runtimeType != jsonTypeInfo.Type)
                        {
                            if (poly.UnknownDerivedTypeHandling == JsonUnknownDerivedTypeHandling.FailSerialization)
                                throw new NotSupportedException("Runtime type '" + runtimeType.FullName + "' is not supported by polymorphic type '" + jsonTypeInfo.Type.FullName + "'.");

                            if (poly.UnknownDerivedTypeHandling == JsonUnknownDerivedTypeHandling.FallBackToNearestAncestor)
                            {
                                Type cur = runtimeType.BaseType;
                                while (cur != null && cur != typeof(object))
                                {
                                    for (int i = 0; i < poly.DerivedTypes.Count; i++)
                                    {
                                        JsonDerivedType dt = poly.DerivedTypes[i];
                                        if (dt.DerivedType == cur)
                                        {
                                            discriminator = dt.TypeDiscriminator;
                                            discriminatorPropName = string.IsNullOrEmpty(poly.TypeDiscriminatorPropertyName) ? "$type" : poly.TypeDiscriminatorPropertyName;
                                            JsonSerializerOptions opt = jsonTypeInfo.Options ?? JsonSerializerOptions.Default;
                                            if (opt.TryGetTypeInfo(cur, out JsonTypeInfo ancInfo) && ancInfo.Kind == JsonTypeInfoKind.Object)
                                                effectiveInfo = ancInfo;
                                            matched = true;
                                            break;
                                        }
                                    }
                                    if (matched) break;
                                    cur = cur.BaseType;
                                }
                            }
                        }
                    }

                    effectiveInfo.OnSerializing?.Invoke(value);
                    bool ignoreNull = effectiveInfo.Options != null &&
                        (effectiveInfo.Options.DefaultIgnoreCondition == JsonIgnoreCondition.WhenWritingNull || effectiveInfo.Options.IgnoreNullValues);
                    writer.WriteStartObject();
                    if (refIdToWrite != null)
                        writer.WriteString("$id", refIdToWrite);
                    if (discriminator != null && discriminatorPropName != null)
                    {
                        if (discriminator is string sDisc)
                            writer.WriteString(discriminatorPropName, sDisc);
                        else if (discriminator is int iDisc)
                            writer.WriteNumber(discriminatorPropName, iDisc);
                        else
                            writer.WriteString(discriminatorPropName, discriminator.ToString());
                    }
                    for (int i = 0; i < effectiveInfo.Properties.Count; i++)
                    {
                        JsonPropertyInfo prop = effectiveInfo.Properties[i];
                        if (prop.Get == null) continue;
                        object propVal = prop.Get(value);
                        if (propVal == null && ignoreNull) continue;
                        if (prop.ShouldSerialize != null && !prop.ShouldSerialize(value, propVal)) continue;
                        writer.WritePropertyName(prop.Name);
                        WritePropertyValue(writer, propVal, effectiveInfo.Options, prop.PropertyType);
                    }
                    writer.WriteEndObject();
                    effectiveInfo.OnSerialized?.Invoke(value);
                    return;
                }
                finally
                {
                    if (ownsRefScope)
                    {
                        t_activeRefResolver = null;
                        t_ignoreCycles = false;
                    }
                }
            }
            WriteValueCore(writer, value, jsonTypeInfo.Options);
        }

        internal static void WritePropertyValue(Utf8JsonWriter writer, object propVal, JsonSerializerOptions options, Type declaredType = null)
        {
            if (propVal == null) { writer.WriteNullValue(); return; }
            if (TryWriteKnownValue(writer, propVal, options)) return;
            JsonSerializerOptions effective = options ?? JsonSerializerOptions.Default;
            if (declaredType != null && effective.TryGetTypeInfo(declaredType, out JsonTypeInfo declaredInfo) &&
                declaredInfo.Kind == JsonTypeInfoKind.Object && declaredInfo.PolymorphismOptions != null)
            {
                WriteWithTypeInfoObject(writer, propVal, declaredInfo);
                return;
            }
            JsonTypeInfo nested;
            if (effective.TryGetTypeInfo(propVal.GetType(), out nested) && nested.Kind == JsonTypeInfoKind.Object)
            {
                WriteWithTypeInfoObject(writer, propVal, nested);
                return;
            }
            throw new NotSupportedException("Serialization of type " + propVal.GetType().FullName + " is not supported.");
        }

        private static TValue ReadValueCore<TValue>(ref Utf8JsonReader reader, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.None && !reader.Read())
                throw new JsonException("Unexpected end of JSON.");

            if (options != null && options.GetConverter(typeof(TValue)) is JsonConverter<TValue> custom)
                return custom.Read(ref reader, typeof(TValue), options);

            Type t = typeof(TValue);
            // JsonDocument / JsonElement 显式承载 JSON null 字面量（HandleNull = true），不能直接返回 default
            if (t == typeof(JsonDocument)) return (TValue)(object)JsonDocument.ParseValue(ref reader);
            if (t == typeof(JsonElement)) return (TValue)(object)JsonElement.ParseValue(ref reader);

            if (reader.TokenType == JsonTokenType.Null)
                return default;

            if (t == typeof(JsonNode) || t == typeof(JsonObject) || t == typeof(JsonArray) || t == typeof(JsonValue))
            {
                if (t == typeof(JsonArray) && reader.TokenType != JsonTokenType.StartArray)
                    throw new JsonException("The JSON value could not be converted to JsonArray.");
                if (t == typeof(JsonObject) && reader.TokenType != JsonTokenType.StartObject)
                    throw new JsonException("The JSON value could not be converted to JsonObject.");
                if (t == typeof(JsonValue) && (reader.TokenType == JsonTokenType.StartArray || reader.TokenType == JsonTokenType.StartObject))
                    throw new JsonException("The JSON value could not be converted to JsonValue.");
                JsonNode node = JsonNode.Parse(ref reader);
                return (TValue)(object)node;
            }
            if (t == typeof(object))
            {
                if (options != null && options.UnknownTypeHandling == Serialization.JsonUnknownTypeHandling.JsonNode)
                    return (TValue)(object)JsonNode.Parse(ref reader);
                return (TValue)(object)JsonElement.ParseValue(ref reader);
            }
            if (t == typeof(JsonNode[])) return (TValue)(object)ReadNodeArray<JsonNode>(ref reader);
            if (t == typeof(JsonArray[])) return (TValue)(object)ReadNodeArray<JsonArray>(ref reader);
            if (t == typeof(JsonObject[])) return (TValue)(object)ReadNodeArray<JsonObject>(ref reader);
            if (t == typeof(JsonValue[])) return (TValue)(object)ReadNodeArray<JsonValue>(ref reader);
            if (t == typeof(IReadOnlyDictionary<string, JsonNode>) || t == typeof(Dictionary<string, JsonNode>))
                return (TValue)(object)ReadNodeDictionary<JsonNode>(ref reader);
            if (t == typeof(IReadOnlyDictionary<string, JsonArray>) || t == typeof(Dictionary<string, JsonArray>))
                return (TValue)(object)ReadNodeDictionary<JsonArray>(ref reader);
            if (t == typeof(IReadOnlyDictionary<string, JsonObject>) || t == typeof(Dictionary<string, JsonObject>))
                return (TValue)(object)ReadNodeDictionary<JsonObject>(ref reader);
            if (t == typeof(IReadOnlyDictionary<string, JsonValue>) || t == typeof(Dictionary<string, JsonValue>))
                return (TValue)(object)ReadNodeDictionary<JsonValue>(ref reader);

            // 标准数组 / List / Dictionary<string, T> 反序列化
            if (t == typeof(string[])) return (TValue)(object)ReadPrimitiveArray<string>(ref reader, options);
            if (t == typeof(int[])) return (TValue)(object)ReadPrimitiveArray<int>(ref reader, options);
            if (t == typeof(long[])) return (TValue)(object)ReadPrimitiveArray<long>(ref reader, options);
            if (t == typeof(uint[])) return (TValue)(object)ReadPrimitiveArray<uint>(ref reader, options);
            if (t == typeof(ulong[])) return (TValue)(object)ReadPrimitiveArray<ulong>(ref reader, options);
            if (t == typeof(double[])) return (TValue)(object)ReadPrimitiveArray<double>(ref reader, options);
            if (t == typeof(float[])) return (TValue)(object)ReadPrimitiveArray<float>(ref reader, options);
            if (t == typeof(decimal[])) return (TValue)(object)ReadPrimitiveArray<decimal>(ref reader, options);
            if (t == typeof(bool[])) return (TValue)(object)ReadPrimitiveArray<bool>(ref reader, options);
            if (t == typeof(short[])) return (TValue)(object)ReadPrimitiveArray<short>(ref reader, options);
            if (t == typeof(ushort[])) return (TValue)(object)ReadPrimitiveArray<ushort>(ref reader, options);
            if (t == typeof(sbyte[])) return (TValue)(object)ReadPrimitiveArray<sbyte>(ref reader, options);
            if (t == typeof(Guid[])) return (TValue)(object)ReadPrimitiveArray<Guid>(ref reader, options);
            if (t == typeof(DateTime[])) return (TValue)(object)ReadPrimitiveArray<DateTime>(ref reader, options);
            if (t == typeof(DateTimeOffset[])) return (TValue)(object)ReadPrimitiveArray<DateTimeOffset>(ref reader, options);
            if (t == typeof(JsonElement[])) return (TValue)(object)ReadPrimitiveArray<JsonElement>(ref reader, options);
            if (t == typeof(List<string>) || t == typeof(IList<string>) || t == typeof(IReadOnlyList<string>) || t == typeof(IEnumerable<string>))
                return (TValue)(object)ReadPrimitiveList<string>(ref reader, options);
            if (t == typeof(List<int>) || t == typeof(IList<int>) || t == typeof(IReadOnlyList<int>) || t == typeof(IEnumerable<int>))
                return (TValue)(object)ReadPrimitiveList<int>(ref reader, options);
            if (t == typeof(List<long>) || t == typeof(IList<long>) || t == typeof(IReadOnlyList<long>) || t == typeof(IEnumerable<long>))
                return (TValue)(object)ReadPrimitiveList<long>(ref reader, options);
            if (t == typeof(List<double>) || t == typeof(IList<double>) || t == typeof(IReadOnlyList<double>) || t == typeof(IEnumerable<double>))
                return (TValue)(object)ReadPrimitiveList<double>(ref reader, options);
            if (t == typeof(List<float>) || t == typeof(IList<float>) || t == typeof(IReadOnlyList<float>) || t == typeof(IEnumerable<float>))
                return (TValue)(object)ReadPrimitiveList<float>(ref reader, options);
            if (t == typeof(List<decimal>) || t == typeof(IList<decimal>) || t == typeof(IReadOnlyList<decimal>) || t == typeof(IEnumerable<decimal>))
                return (TValue)(object)ReadPrimitiveList<decimal>(ref reader, options);
            if (t == typeof(List<bool>) || t == typeof(IList<bool>) || t == typeof(IReadOnlyList<bool>) || t == typeof(IEnumerable<bool>))
                return (TValue)(object)ReadPrimitiveList<bool>(ref reader, options);
            if (t == typeof(Dictionary<string, string>) || t == typeof(IDictionary<string, string>) || t == typeof(IReadOnlyDictionary<string, string>))
                return (TValue)(object)ReadTypedDictionary<string>(ref reader, options);
            if (t == typeof(Dictionary<string, int>) || t == typeof(IDictionary<string, int>) || t == typeof(IReadOnlyDictionary<string, int>))
                return (TValue)(object)ReadTypedDictionary<int>(ref reader, options);
            if (t == typeof(Dictionary<string, long>) || t == typeof(IDictionary<string, long>) || t == typeof(IReadOnlyDictionary<string, long>))
                return (TValue)(object)ReadTypedDictionary<long>(ref reader, options);
            if (t == typeof(Dictionary<string, double>) || t == typeof(IDictionary<string, double>) || t == typeof(IReadOnlyDictionary<string, double>))
                return (TValue)(object)ReadTypedDictionary<double>(ref reader, options);
            if (t == typeof(Dictionary<string, float>) || t == typeof(IDictionary<string, float>) || t == typeof(IReadOnlyDictionary<string, float>))
                return (TValue)(object)ReadTypedDictionary<float>(ref reader, options);
            if (t == typeof(Dictionary<string, decimal>) || t == typeof(IDictionary<string, decimal>) || t == typeof(IReadOnlyDictionary<string, decimal>))
                return (TValue)(object)ReadTypedDictionary<decimal>(ref reader, options);
            if (t == typeof(Dictionary<string, bool>) || t == typeof(IDictionary<string, bool>) || t == typeof(IReadOnlyDictionary<string, bool>))
                return (TValue)(object)ReadTypedDictionary<bool>(ref reader, options);
            if (t == typeof(Dictionary<string, JsonElement>) || t == typeof(IDictionary<string, JsonElement>) || t == typeof(IReadOnlyDictionary<string, JsonElement>))
                return (TValue)(object)ReadTypedDictionary<JsonElement>(ref reader, options);
            if (t == typeof(Dictionary<string, object>) || t == typeof(IDictionary<string, object>) || t == typeof(IReadOnlyDictionary<string, object>))
                return (TValue)(object)ReadTypedDictionary<object>(ref reader, options);
            if (t == typeof(object[]))
            {
                if (reader.TokenType != JsonTokenType.StartArray)
                    throw new JsonException("The JSON value could not be converted to object[].");
                bool useNode = options != null && options.UnknownTypeHandling == Serialization.JsonUnknownTypeHandling.JsonNode;
                using JsonDocument arrayDoc = JsonDocument.ParseValue(ref reader);
                JsonElement arrayRoot = arrayDoc.RootElement;
                int arrayLen = arrayRoot.GetArrayLength();
                object[] objArray = new object[arrayLen];
                int arrayIdx = 0;
                foreach (JsonElement arrayItem in arrayRoot.EnumerateArray())
                {
                    objArray[arrayIdx++] = useNode ? (object)JsonNode.FromElement(arrayItem, null) : (object)arrayItem.Clone();
                }
                return (TValue)(object)objArray;
            }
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

            JsonSerializerOptions effective = options ?? JsonSerializerOptions.Default;
            if (effective.TryGetTypeInfo(t, out JsonTypeInfo typeInfo))
                return (TValue)ReadObjectWithTypeInfo(ref reader, typeInfo);

            throw new NotSupportedException("Deserialization of type " + t.FullName + " requires a JsonTypeInfo<T> or JsonConverter<T>.");
        }

        private static TElem[] ReadPrimitiveArray<TElem>(ref Utf8JsonReader reader, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartArray)
                throw new JsonException("The JSON value could not be converted to " + typeof(TElem).Name + "[].");
            var list = new List<TElem>();
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndArray)
                    return list.ToArray();
                list.Add(ReadValueCore<TElem>(ref reader, options));
            }
            throw new JsonException("Unexpected end of JSON array.");
        }

        private static List<TElem> ReadPrimitiveList<TElem>(ref Utf8JsonReader reader, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartArray)
                throw new JsonException("The JSON value could not be converted to List<" + typeof(TElem).Name + ">.");
            var list = new List<TElem>();
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndArray)
                    return list;
                list.Add(ReadValueCore<TElem>(ref reader, options));
            }
            throw new JsonException("Unexpected end of JSON array.");
        }

        private static Dictionary<string, TVal> ReadTypedDictionary<TVal>(ref Utf8JsonReader reader, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartObject)
                throw new JsonException("The JSON value could not be converted to Dictionary<string, " + typeof(TVal).Name + ">.");
            var dict = new Dictionary<string, TVal>();
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndObject)
                    return dict;
                if (reader.TokenType != JsonTokenType.PropertyName)
                    throw new JsonException("Expected property name in JSON object.");
                string key = reader.GetString();
                if (!reader.Read())
                    throw new JsonException("Unexpected end of JSON object.");
                dict[key] = ReadValueCore<TVal>(ref reader, options);
            }
            throw new JsonException("Unexpected end of JSON object.");
        }

        private static object ReadObjectWithTypeInfo(ref Utf8JsonReader reader, JsonTypeInfo jsonTypeInfo)
        {
            if (jsonTypeInfo.Kind == JsonTypeInfoKind.Object)
            {
                using JsonDocument objectDoc = JsonDocument.ParseValue(ref reader);
                bool ownsRefScope = false;
                if (t_activeRefResolver == null && jsonTypeInfo.Options?.ReferenceHandler != null)
                {
                    t_activeRefResolver = jsonTypeInfo.Options.ReferenceHandler.CreateResolver();
                    ownsRefScope = true;
                }
                try
                {
                    return ReadObjectFromElement(objectDoc.RootElement, jsonTypeInfo);
                }
                finally
                {
                    if (ownsRefScope) t_activeRefResolver = null;
                }
            }
            throw new NotSupportedException("Deserialization of type " + jsonTypeInfo.Type.FullName + " is not supported by this JsonTypeInfo.");
        }

        // 闭世界静态元数据驱动的对象反序列化：属性与构造参数全部来自 JsonTypeInfo（DefaultJsonTypeInfoResolver 生成），
        // 序列化器本身不再直接调用 Type.GetProperties/GetConstructors。
        private static object ReadObjectFromElement(JsonElement root, JsonTypeInfo jsonTypeInfo)
        {
            if (root.ValueKind != JsonValueKind.Object)
                throw new JsonException("The JSON value could not be converted to " + jsonTypeInfo.Type.Name + ".");

            ReferenceResolver refResolver = t_activeRefResolver;
            if (refResolver != null && root.TryGetProperty("$ref", out JsonElement refEl) && refEl.ValueKind == JsonValueKind.String)
            {
                return refResolver.ResolveReference(refEl.GetString());
            }

            string preservedId = null;
            if (refResolver != null && root.TryGetProperty("$id", out JsonElement idEl) && idEl.ValueKind == JsonValueKind.String)
            {
                preservedId = idEl.GetString();
            }

            JsonPolymorphismOptions poly = jsonTypeInfo.PolymorphismOptions;
            if (poly != null && poly.DerivedTypes != null && poly.DerivedTypes.Count > 0)
            {
                string discPropName = string.IsNullOrEmpty(poly.TypeDiscriminatorPropertyName) ? "$type" : poly.TypeDiscriminatorPropertyName;
                if (root.TryGetProperty(discPropName, out JsonElement discEl))
                {
                    Type matchedDerived = null;
                    for (int i = 0; i < poly.DerivedTypes.Count; i++)
                    {
                        JsonDerivedType dt = poly.DerivedTypes[i];
                        if (dt.TypeDiscriminator is string sDisc && discEl.ValueKind == JsonValueKind.String &&
                            string.Equals(discEl.GetString(), sDisc, StringComparison.Ordinal))
                        {
                            matchedDerived = dt.DerivedType;
                            break;
                        }
                        if (dt.TypeDiscriminator is int iDisc && discEl.ValueKind == JsonValueKind.Number &&
                            discEl.TryGetInt32(out int parsedDisc) && parsedDisc == iDisc)
                        {
                            matchedDerived = dt.DerivedType;
                            break;
                        }
                    }

                    if (matchedDerived != null)
                    {
                        if (matchedDerived != jsonTypeInfo.Type)
                        {
                            JsonSerializerOptions opt = jsonTypeInfo.Options ?? JsonSerializerOptions.Default;
                            if (!opt.TryGetTypeInfo(matchedDerived, out JsonTypeInfo derivedInfo) || derivedInfo.Kind != JsonTypeInfoKind.Object)
                                throw new NotSupportedException("Derived type '" + matchedDerived.FullName + "' has no object JsonTypeInfo.");
                            return ReadObjectFromElement(root, derivedInfo);
                        }
                    }
                    else if (!poly.IgnoreUnrecognizedTypeDiscriminators)
                    {
                        throw new JsonException("Unrecognized type discriminator for polymorphic type '" + jsonTypeInfo.Type.Name + "'.");
                    }
                }
            }

            IList<JsonPropertyInfo> props = jsonTypeInfo.Properties;
            ParameterInfo[] ctorParams = jsonTypeInfo.ConstructorParameters ?? Array.Empty<ParameterInfo>();
            bool[] boundByCtor = new bool[props.Count];
            object[] args = ctorParams.Length == 0 ? new object[0] : new object[ctorParams.Length];

            for (int i = 0; i < ctorParams.Length; i++)
            {
                ParameterInfo param = ctorParams[i];
                int propIndex = -1;
                for (int j = 0; j < props.Count; j++)
                {
                    JsonPropertyInfo candidate = props[j];
                    if (candidate.AssociatedParameter != null && candidate.AssociatedParameter.Position == param.Position)
                    {
                        propIndex = j;
                        break;
                    }
                }
                if (propIndex < 0)
                {
                    for (int j = 0; j < props.Count; j++)
                    {
                        if (string.Equals(props[j].MemberName, param.Name, StringComparison.OrdinalIgnoreCase))
                        {
                            propIndex = j;
                            break;
                        }
                    }
                }
                if (propIndex < 0)
                    throw new NotSupportedException("No JSON property metadata for constructor parameter '" + param.Name + "'.");

                boundByCtor[propIndex] = true;
                JsonPropertyInfo prop = props[propIndex];
                JsonElement val;
                bool found = TryGetJsonProperty(root, prop.Name, jsonTypeInfo.Options, out val);
                if (!found)
                {
                    if (!param.ParameterType.IsValueType || Nullable.GetUnderlyingType(param.ParameterType) != null)
                    {
                        args[i] = null;
                        continue;
                    }
                    throw new JsonException("Missing required constructor parameter '" + param.Name + "'.");
                }
                args[i] = ConvertElementToObject(val, param.ParameterType, jsonTypeInfo.Options);
            }

            object instance;
            if (jsonTypeInfo.Constructor != null)
                instance = jsonTypeInfo.Constructor.Invoke(args);
            else if (jsonTypeInfo.CreateObject != null)
                instance = jsonTypeInfo.CreateObject();
            else
                throw new NotSupportedException("Deserialization of type " + jsonTypeInfo.Type.FullName + " requires a parameterless or matching constructor.");
            if (preservedId != null && refResolver != null)
                refResolver.AddReference(preservedId, instance);
            jsonTypeInfo.OnDeserializing?.Invoke(instance);

            for (int i = 0; i < props.Count; i++)
            {
                if (boundByCtor[i]) continue;
                JsonPropertyInfo prop = props[i];
                if (prop.Set == null) continue;
                JsonElement val;
                if (!TryGetJsonProperty(root, prop.Name, jsonTypeInfo.Options, out val)) continue;
                prop.Set(instance, ConvertElementToObject(val, prop.PropertyType, jsonTypeInfo.Options));
            }
            jsonTypeInfo.OnDeserialized?.Invoke(instance);
            return instance;
        }

        private static bool TryGetJsonProperty(JsonElement root, string name, JsonSerializerOptions options, out JsonElement value)
        {
            bool ignoreCase = options != null && options.PropertyNameCaseInsensitive;
            StringComparison cmp = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            foreach (JsonProperty p in root.EnumerateObject())
            {
                if (string.Equals(p.Name, name, cmp))
                {
                    value = p.Value;
                    return true;
                }
            }
            value = default;
            return false;
        }

        private static object ConvertElementToObject(JsonElement elem, Type targetType, JsonSerializerOptions options)
        {
            if (targetType == typeof(JsonDocument)) return JsonDocument.Parse(elem.GetRawText());
            if (targetType == typeof(JsonElement)) return elem.Clone();

            if (elem.ValueKind == JsonValueKind.Null)
            {
                if (!targetType.IsValueType || Nullable.GetUnderlyingType(targetType) != null)
                    return null;
                throw new JsonException("The JSON value null could not be converted to " + targetType.Name + ".");
            }

            Type underlying = Nullable.GetUnderlyingType(targetType);
            if (underlying != null) targetType = underlying;

            if (targetType == typeof(JsonElement)) return elem.Clone();
            if (targetType == typeof(JsonNode) || targetType == typeof(JsonObject) || targetType == typeof(JsonArray) || targetType == typeof(JsonValue))
            {
                JsonNode node = JsonNode.FromElement(elem, null);
                if (targetType == typeof(JsonNode)) return node;
                if (targetType == typeof(JsonArray) && node is JsonArray arr) return arr;
                if (targetType == typeof(JsonObject) && node is JsonObject obj) return obj;
                if (targetType == typeof(JsonValue) && node is JsonValue val) return val;
                throw new JsonException("The JSON value could not be converted to " + targetType.Name + ".");
            }
            if (targetType == typeof(object)) return elem.Clone();
            if (targetType == typeof(string)) return elem.GetString();
            if (targetType == typeof(bool)) return elem.GetBoolean();
            if (targetType == typeof(int)) return elem.GetInt32();
            if (targetType == typeof(long)) return elem.GetInt64();
            if (targetType == typeof(uint)) return elem.GetUInt32();
            if (targetType == typeof(ulong)) return elem.GetUInt64();
            if (targetType == typeof(double)) return elem.GetDouble();
            if (targetType == typeof(float)) return elem.GetSingle();
            if (targetType == typeof(decimal)) return elem.GetDecimal();
            if (targetType == typeof(byte)) return elem.GetByte();
            if (targetType == typeof(sbyte)) return elem.GetSByte();
            if (targetType == typeof(short)) return elem.GetInt16();
            if (targetType == typeof(ushort)) return elem.GetUInt16();
            if (targetType == typeof(Guid)) return elem.GetGuid();
            if (targetType == typeof(DateTime)) return elem.GetDateTime();
            if (targetType == typeof(DateTimeOffset)) return elem.GetDateTimeOffset();
            if (targetType == typeof(byte[])) return elem.GetBytesFromBase64();
            if (targetType == typeof(char) && elem.ValueKind == JsonValueKind.String)
            {
                string s = elem.GetString();
                if (s != null && s.Length == 1) return s[0];
            }
            if (targetType == typeof(string[])) return ConvertElementToArray<string>(elem, options);
            if (targetType == typeof(int[])) return ConvertElementToArray<int>(elem, options);
            if (targetType == typeof(long[])) return ConvertElementToArray<long>(elem, options);
            if (targetType == typeof(double[])) return ConvertElementToArray<double>(elem, options);
            if (targetType == typeof(float[])) return ConvertElementToArray<float>(elem, options);
            if (targetType == typeof(decimal[])) return ConvertElementToArray<decimal>(elem, options);
            if (targetType == typeof(bool[])) return ConvertElementToArray<bool>(elem, options);
            if (targetType == typeof(object[])) return ConvertElementToArray<object>(elem, options);
            if (targetType == typeof(List<string>) || targetType == typeof(IList<string>) || targetType == typeof(IReadOnlyList<string>) || targetType == typeof(IEnumerable<string>))
                return ConvertElementToList<string>(elem, options);
            if (targetType == typeof(List<int>) || targetType == typeof(IList<int>) || targetType == typeof(IReadOnlyList<int>) || targetType == typeof(IEnumerable<int>))
                return ConvertElementToList<int>(elem, options);
            if (targetType == typeof(List<long>) || targetType == typeof(IList<long>) || targetType == typeof(IReadOnlyList<long>) || targetType == typeof(IEnumerable<long>))
                return ConvertElementToList<long>(elem, options);
            if (targetType == typeof(List<double>) || targetType == typeof(IList<double>) || targetType == typeof(IReadOnlyList<double>) || targetType == typeof(IEnumerable<double>))
                return ConvertElementToList<double>(elem, options);
            if (targetType == typeof(List<float>) || targetType == typeof(IList<float>) || targetType == typeof(IReadOnlyList<float>) || targetType == typeof(IEnumerable<float>))
                return ConvertElementToList<float>(elem, options);
            if (targetType == typeof(List<decimal>) || targetType == typeof(IList<decimal>) || targetType == typeof(IReadOnlyList<decimal>) || targetType == typeof(IEnumerable<decimal>))
                return ConvertElementToList<decimal>(elem, options);
            if (targetType == typeof(List<bool>) || targetType == typeof(IList<bool>) || targetType == typeof(IReadOnlyList<bool>) || targetType == typeof(IEnumerable<bool>))
                return ConvertElementToList<bool>(elem, options);
            if (targetType == typeof(Dictionary<string, string>) || targetType == typeof(IDictionary<string, string>) || targetType == typeof(IReadOnlyDictionary<string, string>))
                return ConvertElementToDictionary<string>(elem, options);
            if (targetType == typeof(Dictionary<string, int>) || targetType == typeof(IDictionary<string, int>) || targetType == typeof(IReadOnlyDictionary<string, int>))
                return ConvertElementToDictionary<int>(elem, options);
            if (targetType == typeof(Dictionary<string, long>) || targetType == typeof(IDictionary<string, long>) || targetType == typeof(IReadOnlyDictionary<string, long>))
                return ConvertElementToDictionary<long>(elem, options);
            if (targetType == typeof(Dictionary<string, double>) || targetType == typeof(IDictionary<string, double>) || targetType == typeof(IReadOnlyDictionary<string, double>))
                return ConvertElementToDictionary<double>(elem, options);
            if (targetType == typeof(Dictionary<string, float>) || targetType == typeof(IDictionary<string, float>) || targetType == typeof(IReadOnlyDictionary<string, float>))
                return ConvertElementToDictionary<float>(elem, options);
            if (targetType == typeof(Dictionary<string, decimal>) || targetType == typeof(IDictionary<string, decimal>) || targetType == typeof(IReadOnlyDictionary<string, decimal>))
                return ConvertElementToDictionary<decimal>(elem, options);
            if (targetType == typeof(Dictionary<string, bool>) || targetType == typeof(IDictionary<string, bool>) || targetType == typeof(IReadOnlyDictionary<string, bool>))
                return ConvertElementToDictionary<bool>(elem, options);
            if (targetType == typeof(Dictionary<string, JsonElement>) || targetType == typeof(IDictionary<string, JsonElement>) || targetType == typeof(IReadOnlyDictionary<string, JsonElement>))
                return ConvertElementToDictionary<JsonElement>(elem, options);
            if (targetType == typeof(Dictionary<string, object>) || targetType == typeof(IDictionary<string, object>) || targetType == typeof(IReadOnlyDictionary<string, object>))
                return ConvertElementToDictionary<object>(elem, options);
            if ((targetType.IsClass || targetType.IsInterface) && elem.ValueKind == JsonValueKind.Object)
            {
                JsonSerializerOptions effective = options ?? JsonSerializerOptions.Default;
                if (effective.TryGetTypeInfo(targetType, out JsonTypeInfo nestedInfo) && nestedInfo.Kind == JsonTypeInfoKind.Object)
                    return ReadObjectFromElement(elem, nestedInfo);
            }

            throw new NotSupportedException("Deserialization of type " + targetType.FullName + " requires a JsonTypeInfo<T> or JsonConverter<T>.");
        }

        private static TElem[] ConvertElementToArray<TElem>(JsonElement elem, JsonSerializerOptions options)
        {
            if (elem.ValueKind != JsonValueKind.Array)
                throw new JsonException("The JSON value could not be converted to " + typeof(TElem).Name + "[].");
            int len = elem.GetArrayLength();
            var arr = new TElem[len];
            int idx = 0;
            foreach (JsonElement item in elem.EnumerateArray())
                arr[idx++] = (TElem)ConvertElementToObject(item, typeof(TElem), options);
            return arr;
        }

        private static List<TElem> ConvertElementToList<TElem>(JsonElement elem, JsonSerializerOptions options)
        {
            if (elem.ValueKind != JsonValueKind.Array)
                throw new JsonException("The JSON value could not be converted to List<" + typeof(TElem).Name + ">.");
            var list = new List<TElem>(elem.GetArrayLength());
            foreach (JsonElement item in elem.EnumerateArray())
                list.Add((TElem)ConvertElementToObject(item, typeof(TElem), options));
            return list;
        }

        private static Dictionary<string, TVal> ConvertElementToDictionary<TVal>(JsonElement elem, JsonSerializerOptions options)
        {
            if (elem.ValueKind != JsonValueKind.Object)
                throw new JsonException("The JSON value could not be converted to Dictionary<string, " + typeof(TVal).Name + ">.");
            var dict = new Dictionary<string, TVal>();
            foreach (JsonProperty prop in elem.EnumerateObject())
                dict[prop.Name] = (TVal)ConvertElementToObject(prop.Value, typeof(TVal), options);
            return dict;
        }

        private static TNode[] ReadNodeArray<TNode>(ref Utf8JsonReader reader) where TNode : JsonNode
        {
            if (reader.TokenType != JsonTokenType.StartArray)
                throw new JsonException("The JSON value could not be converted to " + typeof(TNode).Name + "[].");
            using JsonDocument arrayDoc = JsonDocument.ParseValue(ref reader);
            JsonElement arrayRoot = arrayDoc.RootElement;
            int arrayLen = arrayRoot.GetArrayLength();
            TNode[] result = new TNode[arrayLen];
            int idx = 0;
            foreach (JsonElement item in arrayRoot.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.Null)
                {
                    result[idx++] = null;
                    continue;
                }
                JsonNode node = JsonNode.FromElement(item, null);
                if (node is TNode typed)
                    result[idx++] = typed;
                else
                    throw new JsonException("The JSON value could not be converted to " + typeof(TNode).Name + "[]");
            }
            return result;
        }

        private static Dictionary<string, TNode> ReadNodeDictionary<TNode>(ref Utf8JsonReader reader) where TNode : JsonNode
        {
            if (reader.TokenType != JsonTokenType.StartObject)
                throw new JsonException("The JSON value could not be converted to a dictionary of " + typeof(TNode).Name + ".");
            using JsonDocument objDoc = JsonDocument.ParseValue(ref reader);
            JsonElement objRoot = objDoc.RootElement;
            var result = new Dictionary<string, TNode>();
            foreach (JsonProperty prop in objRoot.EnumerateObject())
            {
                if (prop.Value.ValueKind == JsonValueKind.Null)
                {
                    result[prop.Name] = null;
                    continue;
                }
                JsonNode node = JsonNode.FromElement(prop.Value, null);
                if (node is TNode typed)
                    result[prop.Name] = typed;
                else
                    throw new JsonException("The JSON value could not be converted to a dictionary of " + typeof(TNode).Name + ".");
            }
            return result;
        }

        private static TValue ReadWithTypeInfo<TValue>(ref Utf8JsonReader reader, JsonTypeInfo<TValue> jsonTypeInfo)
        {
            if (reader.TokenType == JsonTokenType.None && !reader.Read())
                throw new JsonException("Unexpected end of JSON.");
            if (jsonTypeInfo.Converter is JsonConverter<TValue> typedConverter)
                return typedConverter.Read(ref reader, typeof(TValue), jsonTypeInfo.Options);
            if (jsonTypeInfo.Kind == JsonTypeInfoKind.Object)
                return (TValue)ReadObjectWithTypeInfo(ref reader, jsonTypeInfo);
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
