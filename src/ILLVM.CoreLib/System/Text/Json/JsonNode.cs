using System.Collections.Generic;
using System.IO;

namespace System.Text.Json.Nodes
{
    /// <summary>
    /// 可变 JSON DOM 节点基类（对齐 System.Text.Json.Nodes.JsonNode，零反射、零 GC、全 ARC 托管）。
    /// </summary>
    public abstract class JsonNode
    {
        public abstract JsonValueKind GetValueKind();
        public abstract void WriteTo(Utf8JsonWriter writer);

        public string ToJsonString(bool indented = false)
        {
            using var ms = new MemoryStream();
            using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = indented }))
            {
                WriteTo(writer);
            }
            return Encoding.UTF8.GetString(ms.ToArray());
        }

        public JsonObject AsObject()
        {
            if (this is JsonObject obj) return obj;
            throw new InvalidOperationException("The node is not a JsonObject.");
        }

        public JsonArray AsArray()
        {
            if (this is JsonArray arr) return arr;
            throw new InvalidOperationException("The node is not a JsonArray.");
        }

        public JsonValue AsValue()
        {
            if (this is JsonValue val) return val;
            throw new InvalidOperationException("The node is not a JsonValue.");
        }

        public virtual JsonNode this[string propertyName]
        {
            get => AsObject()[propertyName];
            set => AsObject()[propertyName] = value;
        }

        public virtual JsonNode this[int index]
        {
            get => AsArray()[index];
            set => AsArray()[index] = value;
        }

        public static JsonNode Parse(string json, JsonDocumentOptions options = default)
        {
            using var doc = JsonDocument.Parse(json, options);
            return FromElement(doc.RootElement);
        }

        private static JsonNode FromElement(JsonElement elem)
        {
            switch (elem.ValueKind)
            {
                case JsonValueKind.Object:
                    var obj = new JsonObject();
                    foreach (JsonProperty p in elem.EnumerateObject())
                        obj[p.Name] = FromElement(p.Value);
                    return obj;
                case JsonValueKind.Array:
                    var arr = new JsonArray();
                    foreach (JsonElement item in elem.EnumerateArray())
                        arr.Add(FromElement(item));
                    return arr;
                case JsonValueKind.String:
                    return JsonValue.Create(elem.GetString());
                case JsonValueKind.Number:
                    return JsonValue.CreateRawNumber(elem.GetRawText());
                case JsonValueKind.True:
                    return JsonValue.Create(true);
                case JsonValueKind.False:
                    return JsonValue.Create(false);
                case JsonValueKind.Null:
                default:
                    return null;
            }
        }

        public static implicit operator JsonNode(string value) => value == null ? null : JsonValue.Create(value);
        public static implicit operator JsonNode(int value) => JsonValue.Create(value);
        public static implicit operator JsonNode(long value) => JsonValue.Create(value);
        public static implicit operator JsonNode(double value) => JsonValue.Create(value);
        public static implicit operator JsonNode(bool value) => JsonValue.Create(value);
    }

    public sealed class JsonObject : JsonNode
    {
        private readonly List<string> _keys = new List<string>();
        private readonly List<JsonNode> _values = new List<JsonNode>();

        public int Count => _keys.Count;

        public override JsonValueKind GetValueKind() => JsonValueKind.Object;

        public override JsonNode this[string propertyName]
        {
            get
            {
                int idx = FindIndex(propertyName);
                return idx >= 0 ? _values[idx] : null;
            }
            set
            {
                if (propertyName == null) throw new ArgumentNullException("propertyName");
                int idx = FindIndex(propertyName);
                if (idx >= 0) _values[idx] = value;
                else { _keys.Add(propertyName); _values.Add(value); }
            }
        }

        public void Add(string propertyName, JsonNode value)
        {
            if (propertyName == null) throw new ArgumentNullException("propertyName");
            if (FindIndex(propertyName) >= 0) throw new ArgumentException("Duplicate property name: " + propertyName);
            _keys.Add(propertyName);
            _values.Add(value);
        }

        public bool ContainsKey(string propertyName) => FindIndex(propertyName) >= 0;

        public bool TryGetPropertyValue(string propertyName, out JsonNode jsonNode)
        {
            int idx = FindIndex(propertyName);
            if (idx >= 0) { jsonNode = _values[idx]; return true; }
            jsonNode = null;
            return false;
        }

        public bool Remove(string propertyName)
        {
            int idx = FindIndex(propertyName);
            if (idx < 0) return false;
            _keys.RemoveAt(idx);
            _values.RemoveAt(idx);
            return true;
        }

        public void Clear() { _keys.Clear(); _values.Clear(); }

        private int FindIndex(string key)
        {
            if (key == null) return -1;
            for (int i = 0; i < _keys.Count; i++)
                if (_keys[i] == key) return i;
            return -1;
        }

        public override void WriteTo(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            for (int i = 0; i < _keys.Count; i++)
            {
                writer.WritePropertyName(_keys[i]);
                if (_values[i] == null) writer.WriteNullValue();
                else _values[i].WriteTo(writer);
            }
            writer.WriteEndObject();
        }
    }

    public sealed class JsonArray : JsonNode
    {
        private readonly List<JsonNode> _items = new List<JsonNode>();

        public int Count => _items.Count;

        public override JsonValueKind GetValueKind() => JsonValueKind.Array;

        public override JsonNode this[int index]
        {
            get => _items[index];
            set => _items[index] = value;
        }

        public void Add(JsonNode item) => _items.Add(item);
        public void Insert(int index, JsonNode item) => _items.Insert(index, item);
        public void RemoveAt(int index) => _items.RemoveAt(index);
        public void Clear() => _items.Clear();

        public override void WriteTo(Utf8JsonWriter writer)
        {
            writer.WriteStartArray();
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i] == null) writer.WriteNullValue();
                else _items[i].WriteTo(writer);
            }
            writer.WriteEndArray();
        }
    }

    public sealed class JsonValue : JsonNode
    {
        private readonly JsonValueKind _kind;
        private readonly string _str;

        private JsonValue(JsonValueKind kind, string str) { _kind = kind; _str = str; }

        public override JsonValueKind GetValueKind() => _kind;

        public static JsonValue Create(string value) => value == null ? null : new JsonValue(JsonValueKind.String, value);
        public static JsonValue Create(int value) => new JsonValue(JsonValueKind.Number, value.ToString());
        public static JsonValue Create(long value) => new JsonValue(JsonValueKind.Number, value.ToString());
        public static JsonValue Create(double value) => new JsonValue(JsonValueKind.Number, value.ToString());
        public static JsonValue Create(decimal value) => new JsonValue(JsonValueKind.Number, value.ToString());
        public static JsonValue Create(bool value) => new JsonValue(value ? JsonValueKind.True : JsonValueKind.False, value ? "true" : "false");
        public static JsonValue Create(Guid value) => new JsonValue(JsonValueKind.String, value.ToString());
        internal static JsonValue CreateRawNumber(string raw) => new JsonValue(JsonValueKind.Number, raw);

        public string GetString() => _kind == JsonValueKind.String ? _str : throw new InvalidOperationException("Not a string.");
        public int GetInt32() => int.Parse(_str);
        public long GetInt64() => long.Parse(_str);
        public double GetDouble() => double.Parse(_str);
        public bool GetBoolean() => _kind == JsonValueKind.True ? true : (_kind == JsonValueKind.False ? false : throw new InvalidOperationException("Not a boolean."));

        public override void WriteTo(Utf8JsonWriter writer)
        {
            switch (_kind)
            {
                case JsonValueKind.String: writer.WriteStringValue(_str); break;
                case JsonValueKind.Number: writer.WriteRawValue(_str, skipInputValidation: true); break;
                case JsonValueKind.True: writer.WriteBooleanValue(true); break;
                case JsonValueKind.False: writer.WriteBooleanValue(false); break;
                default: writer.WriteNullValue(); break;
            }
        }
    }
}
