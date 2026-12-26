using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace System.Text.Json.Nodes
{
    public struct JsonNodeOptions
    {
        public bool PropertyNameCaseInsensitive { get; set; }
    }

    /// <summary>
    /// 可变 JSON DOM 节点基类（基于懒加载 JsonElement + 强类型 JsonValue，零反射、零 GC、全 ARC 托管）。
    /// </summary>
    internal static class JsonNodeHandles
    {
        // 子节点在父节点容器中以裸句柄保存，仅作为 CWSO 同一群组内的内部引用，不增加外部引用计数；
        // 读取时再转为拥有 +1 引用的托管引用。
        [DllImport("illvm_runtime", EntryPoint = "illvm_node_handle_to_ptr")]
        internal static extern IntPtr ToPtr(object node);

        [DllImport("illvm_runtime", EntryPoint = "illvm_node_handle_from_ptr")]
        internal static extern object FromPtr(IntPtr handle);
    }

    public abstract class JsonNode
    {
        // 父节点强引用：在无 GC 的确定性 ARC 下，子节点只要存活就保持父节点可用；
        // JsonNode 具体类型经 CWSO Layer 3 群组引用计数整体回收，避免强引用环泄漏。
        private JsonNode _parent;
        private JsonNodeOptions? _options;

        internal JsonNode(JsonNodeOptions? options = null)
        {
            _options = options;
        }

        public JsonNodeOptions? Options => _options;
        public JsonNode Parent => GetParent();

        private JsonNode GetParent() => _parent;

        public JsonNode Root
        {
            get
            {
                JsonNode current = this;
                JsonNode parent = GetParent();
                while (parent != null)
                {
                    current = parent;
                    parent = current.GetParent();
                }
                return current;
            }
        }

        internal void AssignParent(JsonNode parent)
        {
            JsonNode existing = GetParent();
            if (existing != null)
                throw new InvalidOperationException("The node already has a parent.");
            if (parent != null)
            {
                for (JsonNode anc = parent; anc != null; anc = anc._parent)
                {
                    if (ReferenceEquals(anc, this))
                        throw new InvalidOperationException("A cycle was detected in the JsonNode hierarchy.");
                }
                if (_options == null && parent._options != null)
                    _options = parent._options;
            }
            _parent = parent;
        }

        internal void ClearParent() => _parent = null;

        public abstract JsonValueKind GetValueKind();
        public abstract void WriteTo(Utf8JsonWriter writer);
        public virtual void WriteTo(Utf8JsonWriter writer, JsonSerializerOptions options) => WriteTo(writer);
        public abstract JsonNode DeepClone();

        public string ToJsonString(bool indented = false)
        {
            using var ms = new MemoryStream();
            using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = indented }))
            {
                WriteTo(writer);
            }
            return Encoding.UTF8.GetString(ms.ToArray());
        }

        public string ToJsonString(JsonSerializerOptions options)
        {
            var writerOptions = new JsonWriterOptions
            {
                Encoder = options != null ? options.Encoder : null,
                Indented = options != null && options.WriteIndented,
                IndentCharacter = options != null ? options.IndentCharacter : ' ',
                IndentSize = options != null ? options.IndentSize : 2,
                MaxDepth = options != null ? options.MaxDepth : 0,
                NewLine = options != null ? options.NewLine : null
            };
            using var ms = new MemoryStream();
            using (var writer = new Utf8JsonWriter(ms, writerOptions))
            {
                WriteTo(writer, options);
            }
            return Encoding.UTF8.GetString(ms.ToArray());
        }

        public override string ToString()
        {
            if (this is JsonValue val && val.GetValueKind() == JsonValueKind.String)
                return val.GetString();
            return ToJsonString(indented: true);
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

        public virtual T GetValue<T>() => AsValue().GetValueInternal<T>();

        public string GetPropertyName()
        {
            JsonNode parent = Parent;
            if (parent is JsonObject obj)
            {
                string name = obj.FindPropertyName(this);
                if (name != null) return name;
            }
            throw new InvalidOperationException("The node parent should be a JsonObject.");
        }

        public int GetElementIndex()
        {
            JsonNode parent = Parent;
            if (parent is JsonArray arr)
            {
                int idx = arr.IndexOf(this);
                if (idx >= 0) return idx;
            }
            throw new InvalidOperationException("The node parent should be a JsonArray.");
        }

        public string GetPath()
        {
            if (Parent == null) return "$";
            var parts = new List<string>();
            JsonNode cur = this;
            JsonNode parent = cur.GetParent();
            while (parent != null)
            {
                if (parent is JsonArray arr)
                {
                    parts.Add("[" + arr.IndexOf(cur).ToString() + "]");
                }
                else if (parent is JsonObject obj)
                {
                    string name = obj.FindPropertyName(cur) ?? string.Empty;
                    if (NeedsBracketPath(name))
                        parts.Add("['" + EscapePathPropertyName(name) + "']");
                    else
                        parts.Add("." + name);
                }
                cur = parent;
                parent = cur.GetParent();
            }
            var sb = new StringBuilder("$");
            for (int i = parts.Count - 1; i >= 0; i--) sb.Append(parts[i]);
            return sb.ToString();
        }

        private static string EscapePathPropertyName(string name)
        {
            var sb = new StringBuilder(name.Length + 4);
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (c == '\\') sb.Append("\\\\");
                else if (c == '\'') sb.Append("\\'");
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private static bool NeedsBracketPath(string name)
        {
            if (name.Length == 0) return true;
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (c == '.' || c == '[' || c == ']' || c == '\'' || c == '"' || c == '\\' || c == '$' || c <= ' ')
                    return true;
            }
            return false;
        }

        public void ReplaceWith<T>(T value)
        {
            JsonNode parent = Parent;
            if (parent == null) return;
            JsonNode replacement = FromValue(value, parent._options);
            if (parent is JsonObject obj)
            {
                string name = obj.FindPropertyName(this);
                if (name != null) obj[name] = replacement;
            }
            else if (parent is JsonArray arr)
            {
                int idx = arr.IndexOf(this);
                if (idx >= 0) arr[idx] = replacement;
            }
        }

        public static bool DeepEquals(JsonNode node1, JsonNode node2)
        {
            if (ReferenceEquals(node1, node2)) return true;
            if (node1 == null || node2 == null) return false;
            JsonValueKind k1 = node1.GetValueKind();
            JsonValueKind k2 = node2.GetValueKind();
            if (k1 != k2) return false;

            if (node1 is JsonObject o1 && node2 is JsonObject o2)
            {
                if (o1.Count != o2.Count) return false;
                foreach (KeyValuePair<string, JsonNode> kv in o1)
                {
                    if (!o2.TryGetPropertyValue(kv.Key, out JsonNode other)) return false;
                    if (!DeepEquals(kv.Value, other)) return false;
                }
                return true;
            }
            if (node1 is JsonArray a1 && node2 is JsonArray a2)
            {
                if (a1.Count != a2.Count) return false;
                for (int i = 0; i < a1.Count; i++)
                    if (!DeepEquals(a1[i], a2[i])) return false;
                return true;
            }
            if (node1 is JsonValue v1 && node2 is JsonValue v2)
            {
                if (k1 == JsonValueKind.Number)
                    return JsonParser.JsonNumbersEqual(v1.RawValue, v2.RawValue);
                if (k1 == JsonValueKind.Array || k1 == JsonValueKind.Object)
                {
                    JsonNode m1 = v1.ToStructuralNode();
                    JsonNode m2 = v2.ToStructuralNode();
                    if (ReferenceEquals(m1, v1) && ReferenceEquals(m2, v2))
                        return v1.RawValue == v2.RawValue;
                    return DeepEquals(m1, m2);
                }
                return v1.RawValue == v2.RawValue;
            }
            // Cross-comparison: JsonArray/JsonObject vs JsonValue wrapping an Array/Object JsonElement or collection
            if (k1 == JsonValueKind.Array || k1 == JsonValueKind.Object)
            {
                JsonNode n1 = node1 is JsonValue jv1 ? jv1.ToStructuralNode() : node1;
                JsonNode n2 = node2 is JsonValue jv2 ? jv2.ToStructuralNode() : node2;
                if (!ReferenceEquals(n1, node1) || !ReferenceEquals(n2, node2))
                    return DeepEquals(n1, n2);
            }
            return false;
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

        public static JsonNode Parse(string json, JsonNodeOptions? nodeOptions = null, JsonDocumentOptions documentOptions = default)
        {
            using var doc = JsonDocument.Parse(json, documentOptions);
            return FromElement(doc.RootElement, nodeOptions);
        }

        public static JsonNode Parse(ReadOnlySpan<byte> utf8Json, JsonNodeOptions? nodeOptions = null, JsonDocumentOptions documentOptions = default)
        {
            using var doc = JsonDocument.Parse(Encoding.UTF8.GetString(utf8Json), documentOptions);
            return FromElement(doc.RootElement, nodeOptions);
        }

        public static JsonNode Parse(Stream utf8Json, JsonNodeOptions? nodeOptions = null, JsonDocumentOptions documentOptions = default)
        {
            using var doc = JsonDocument.Parse(utf8Json, documentOptions);
            return FromElement(doc.RootElement, nodeOptions);
        }

        public static JsonNode Parse(ref Utf8JsonReader reader, JsonNodeOptions? nodeOptions = null)
        {
            using var doc = JsonDocument.ParseValue(ref reader);
            return FromElement(doc.RootElement, nodeOptions);
        }

        public static Task<JsonNode> ParseAsync(Stream utf8Json, JsonNodeOptions? nodeOptions = null, JsonDocumentOptions documentOptions = default, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<JsonNode>(cancellationToken);
            return Task.FromResult(Parse(utf8Json, nodeOptions, documentOptions));
        }

        internal static JsonNode FromElement(JsonElement elem, JsonNodeOptions? options = null)
        {
            switch (elem.ValueKind)
            {
                case JsonValueKind.Object:
                    return new JsonObject(elem.Clone(), options);
                case JsonValueKind.Array:
                    return new JsonArray(elem.Clone(), options);
                case JsonValueKind.String:
                case JsonValueKind.Number:
                case JsonValueKind.True:
                case JsonValueKind.False:
                    return JsonValue.CreateFromElement(elem.Clone(), options);
                case JsonValueKind.Null:
                default:
                    return null;
            }
        }

        internal static JsonNode FromValue<T>(T value, JsonNodeOptions? options = null)
        {
            if (value == null) return null;
            if (value is JsonNode node) return node;
            if (value is JsonElement elem) return FromElement(elem, options);
            return JsonValue.Create(value, options);
        }

        // Implicit conversions to JsonNode
        public static implicit operator JsonNode(bool value) => JsonValue.Create(value);
        public static implicit operator JsonNode(byte value) => JsonValue.Create(value);
        public static implicit operator JsonNode(sbyte value) => JsonValue.Create(value);
        public static implicit operator JsonNode(short value) => JsonValue.Create(value);
        public static implicit operator JsonNode(ushort value) => JsonValue.Create(value);
        public static implicit operator JsonNode(int value) => JsonValue.Create(value);
        public static implicit operator JsonNode(uint value) => JsonValue.Create(value);
        public static implicit operator JsonNode(long value) => JsonValue.Create(value);
        public static implicit operator JsonNode(ulong value) => JsonValue.Create(value);
        public static implicit operator JsonNode(float value) => JsonValue.Create(value);
        public static implicit operator JsonNode(double value) => JsonValue.Create(value);
        public static implicit operator JsonNode(decimal value) => JsonValue.Create(value);
        public static implicit operator JsonNode(char value) => JsonValue.Create(value);
        public static implicit operator JsonNode(string value) => value == null ? null : JsonValue.Create(value);
        public static implicit operator JsonNode(Guid value) => JsonValue.Create(value);
        public static implicit operator JsonNode(DateTime value) => JsonValue.Create(value);
        public static implicit operator JsonNode(DateTimeOffset value) => JsonValue.Create(value);

        public static implicit operator JsonNode(bool? value) => value.HasValue ? JsonValue.Create(value.Value) : null;
        public static implicit operator JsonNode(byte? value) => value.HasValue ? JsonValue.Create(value.Value) : null;
        public static implicit operator JsonNode(sbyte? value) => value.HasValue ? JsonValue.Create(value.Value) : null;
        public static implicit operator JsonNode(short? value) => value.HasValue ? JsonValue.Create(value.Value) : null;
        public static implicit operator JsonNode(ushort? value) => value.HasValue ? JsonValue.Create(value.Value) : null;
        public static implicit operator JsonNode(int? value) => value.HasValue ? JsonValue.Create(value.Value) : null;
        public static implicit operator JsonNode(uint? value) => value.HasValue ? JsonValue.Create(value.Value) : null;
        public static implicit operator JsonNode(long? value) => value.HasValue ? JsonValue.Create(value.Value) : null;
        public static implicit operator JsonNode(ulong? value) => value.HasValue ? JsonValue.Create(value.Value) : null;
        public static implicit operator JsonNode(float? value) => value.HasValue ? JsonValue.Create(value.Value) : null;
        public static implicit operator JsonNode(double? value) => value.HasValue ? JsonValue.Create(value.Value) : null;
        public static implicit operator JsonNode(decimal? value) => value.HasValue ? JsonValue.Create(value.Value) : null;
        public static implicit operator JsonNode(char? value) => value.HasValue ? JsonValue.Create(value.Value) : null;
        public static implicit operator JsonNode(Guid? value) => value.HasValue ? JsonValue.Create(value.Value) : null;
        public static implicit operator JsonNode(DateTime? value) => value.HasValue ? JsonValue.Create(value.Value) : null;
        public static implicit operator JsonNode(DateTimeOffset? value) => value.HasValue ? JsonValue.Create(value.Value) : null;

        // Explicit conversions from JsonNode
        public static explicit operator bool(JsonNode value) => value.GetValue<bool>();
        public static explicit operator byte(JsonNode value) => value.GetValue<byte>();
        public static explicit operator sbyte(JsonNode value) => value.GetValue<sbyte>();
        public static explicit operator short(JsonNode value) => value.GetValue<short>();
        public static explicit operator ushort(JsonNode value) => value.GetValue<ushort>();
        public static explicit operator int(JsonNode value) => value.GetValue<int>();
        public static explicit operator uint(JsonNode value) => value.GetValue<uint>();
        public static explicit operator long(JsonNode value) => value.GetValue<long>();
        public static explicit operator ulong(JsonNode value) => value.GetValue<ulong>();
        public static explicit operator float(JsonNode value) => value.GetValue<float>();
        public static explicit operator double(JsonNode value) => value.GetValue<double>();
        public static explicit operator decimal(JsonNode value) => value.GetValue<decimal>();
        public static explicit operator char(JsonNode value) => value.GetValue<char>();
        public static explicit operator string(JsonNode value) => value == null ? null : value.GetValue<string>();
        public static explicit operator Guid(JsonNode value) => value.GetValue<Guid>();
        public static explicit operator DateTime(JsonNode value) => value.GetValue<DateTime>();
        public static explicit operator DateTimeOffset(JsonNode value) => value.GetValue<DateTimeOffset>();

        public static explicit operator bool?(JsonNode value) => value == null ? (bool?)null : value.GetValue<bool>();
        public static explicit operator byte?(JsonNode value) => value == null ? (byte?)null : value.GetValue<byte>();
        public static explicit operator sbyte?(JsonNode value) => value == null ? (sbyte?)null : value.GetValue<sbyte>();
        public static explicit operator short?(JsonNode value) => value == null ? (short?)null : value.GetValue<short>();
        public static explicit operator ushort?(JsonNode value) => value == null ? (ushort?)null : value.GetValue<ushort>();
        public static explicit operator int?(JsonNode value) => value == null ? (int?)null : value.GetValue<int>();
        public static explicit operator uint?(JsonNode value) => value == null ? (uint?)null : value.GetValue<uint>();
        public static explicit operator long?(JsonNode value) => value == null ? (long?)null : value.GetValue<long>();
        public static explicit operator ulong?(JsonNode value) => value == null ? (ulong?)null : value.GetValue<ulong>();
        public static explicit operator float?(JsonNode value) => value == null ? (float?)null : value.GetValue<float>();
        public static explicit operator double?(JsonNode value) => value == null ? (double?)null : value.GetValue<double>();
        public static explicit operator decimal?(JsonNode value) => value == null ? (decimal?)null : value.GetValue<decimal>();
        public static explicit operator char?(JsonNode value) => value == null ? (char?)null : value.GetValue<char>();
        public static explicit operator Guid?(JsonNode value) => value == null ? (Guid?)null : value.GetValue<Guid>();
        public static explicit operator DateTime?(JsonNode value) => value == null ? (DateTime?)null : value.GetValue<DateTime>();
        public static explicit operator DateTimeOffset?(JsonNode value) => value == null ? (DateTimeOffset?)null : value.GetValue<DateTimeOffset>();
    }

    public sealed class JsonObject : JsonNode, IDictionary<string, JsonNode>, IEnumerable<KeyValuePair<string, JsonNode>>
    {
        private sealed class PropertyStorage
        {
            public readonly List<string> Keys;
            public readonly List<IntPtr> Values;
            public readonly Dictionary<string, int> KeyIndex;

            public PropertyStorage(bool caseInsensitive)
            {
                Keys = new List<string>();
                Values = new List<IntPtr>();
                KeyIndex = caseInsensitive
                    ? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, int>(StringComparer.Ordinal);
            }
        }

        private JsonElement? _jsonElement;
        private PropertyStorage _storage;

        private bool IsCaseInsensitive => Options.HasValue && Options.Value.PropertyNameCaseInsensitive;

        public JsonObject(JsonNodeOptions? options = null) : base(options)
        {
            _storage = new PropertyStorage(IsCaseInsensitive);
        }

        internal JsonObject(JsonElement element, JsonNodeOptions? options = null) : base(options)
        {
            _jsonElement = element;
        }

        public JsonObject(IEnumerable<KeyValuePair<string, JsonNode>> properties, JsonNodeOptions? options = null)
            : base(options)
        {
            if (properties == null) throw new ArgumentNullException("properties");
            _storage = new PropertyStorage(IsCaseInsensitive);
            foreach (KeyValuePair<string, JsonNode> kv in properties)
                Add(kv.Key, kv.Value);
        }

        private PropertyStorage EnsureInitialized()
        {
            PropertyStorage storage = Volatile.Read(ref _storage);
            if (storage != null) return storage;

            var built = new PropertyStorage(IsCaseInsensitive);
            var builtNodes = new List<JsonNode>();
            JsonElement? elem = _jsonElement;
            if (elem.HasValue)
            {
                foreach (JsonProperty p in elem.Value.EnumerateObject())
                {
                    JsonNode child = FromElement(p.Value, Options);
                    if (built.KeyIndex.TryGetValue(p.Name, out int existing))
                    {
                        built.Keys[existing] = p.Name;
                        built.Values[existing] = JsonNodeHandles.ToPtr(child);
                        builtNodes[existing] = child;
                    }
                    else
                    {
                        built.KeyIndex[p.Name] = built.Keys.Count;
                        built.Keys.Add(p.Name);
                        built.Values.Add(JsonNodeHandles.ToPtr(child));
                        builtNodes.Add(child);
                    }
                }
            }
            PropertyStorage winner = Interlocked.CompareExchange(ref _storage, built, null);
            if (winner != null) return winner;
            _jsonElement = null;
            for (int i = 0; i < builtNodes.Count; i++)
                if (builtNodes[i] != null) builtNodes[i].AssignParent(this);
            return built;
        }

        private List<string> _keys => EnsureInitialized().Keys;
        private List<IntPtr> _values => EnsureInitialized().Values;
        private Dictionary<string, int> _keyIndex => EnsureInitialized().KeyIndex;

        private JsonNode GetValueAt(int index) => (JsonNode)JsonNodeHandles.FromPtr(_values[index]);
        private static JsonNode GetStoredValue(PropertyStorage s, int index) => (JsonNode)JsonNodeHandles.FromPtr(s.Values[index]);

        public static JsonObject Create(JsonElement element, JsonNodeOptions? options = null)
        {
            if (element.ValueKind == JsonValueKind.Null) return null;
            if (element.ValueKind != JsonValueKind.Object)
                throw new InvalidOperationException("JsonElement is not an Object.");
            return new JsonObject(element.Clone(), options);
        }

        public int Count
        {
            get
            {
                EnsureInitialized();
                return _keys.Count;
            }
        }

        public override JsonValueKind GetValueKind() => JsonValueKind.Object;

        public override JsonNode this[int index]
        {
            get => GetAt(index).Value;
            set => SetAt(index, value);
        }

        public override JsonNode this[string propertyName]
        {
            get
            {
                EnsureInitialized();
                int idx = FindIndex(propertyName);
                return idx >= 0 ? GetValueAt(idx) : null;
            }
            set
            {
                if (propertyName == null) throw new ArgumentNullException("propertyName");
                EnsureInitialized();
                int idx = FindIndex(propertyName);
                if (idx >= 0)
                {
                    JsonNode oldValue = GetValueAt(idx);
                    if (oldValue != null) oldValue.ClearParent();
                    if (value != null) value.AssignParent(this);
                    _values[idx] = JsonNodeHandles.ToPtr(value);
                }
                else
                {
                    if (value != null) value.AssignParent(this);
                    _keyIndex[propertyName] = _keys.Count;
                    _keys.Add(propertyName);
                    _values.Add(JsonNodeHandles.ToPtr(value));
                }
            }
        }

        public void Add(string propertyName, JsonNode value)
        {
            if (propertyName == null) throw new ArgumentNullException("propertyName");
            EnsureInitialized();
            if (FindIndex(propertyName) >= 0) throw new ArgumentException("Duplicate property name: " + propertyName);
            if (value != null) value.AssignParent(this);
            _keyIndex[propertyName] = _keys.Count;
            _keys.Add(propertyName);
            _values.Add(JsonNodeHandles.ToPtr(value));
        }

        public void Add(KeyValuePair<string, JsonNode> property) => Add(property.Key, property.Value);

        public bool TryAdd(string propertyName, JsonNode value)
            => TryAdd(propertyName, value, out _);

        public bool TryAdd(string propertyName, JsonNode value, out int index)
        {
            if (propertyName == null) throw new ArgumentNullException("propertyName");
            EnsureInitialized();
            int existing = FindIndex(propertyName);
            if (existing >= 0)
            {
                index = existing;
                return false;
            }
            if (value != null) value.AssignParent(this);
            index = _keys.Count;
            _keyIndex[propertyName] = index;
            _keys.Add(propertyName);
            _values.Add(JsonNodeHandles.ToPtr(value));
            return true;
        }

        public bool ContainsKey(string propertyName)
        {
            EnsureInitialized();
            return FindIndex(propertyName) >= 0;
        }

        public int IndexOf(string propertyName)
        {
            EnsureInitialized();
            return FindIndex(propertyName);
        }

        public bool TryGetPropertyValue(string propertyName, out JsonNode jsonNode)
            => TryGetPropertyValue(propertyName, out jsonNode, out _);

        public bool TryGetPropertyValue(string propertyName, out JsonNode jsonNode, out int index)
        {
            EnsureInitialized();
            int idx = FindIndex(propertyName);
            if (idx >= 0)
            {
                jsonNode = GetValueAt(idx);
                index = idx;
                return true;
            }
            jsonNode = null;
            index = -1;
            return false;
        }

        public void Insert(int index, string propertyName, JsonNode value)
        {
            if (propertyName == null) throw new ArgumentNullException("propertyName");
            EnsureInitialized();
            if (FindIndex(propertyName) >= 0) throw new ArgumentException("Duplicate property name: " + propertyName);
            if (value != null) value.AssignParent(this);
            _keys.Insert(index, propertyName);
            _values.Insert(index, JsonNodeHandles.ToPtr(value));
            for (int i = index; i < _keys.Count; i++) _keyIndex[_keys[i]] = i;
        }

        public bool Remove(string propertyName)
        {
            EnsureInitialized();
            int idx = FindIndex(propertyName);
            if (idx < 0) return false;
            RemoveAt(idx);
            return true;
        }

        public void RemoveAt(int index)
        {
            EnsureInitialized();
            JsonNode oldValue = GetValueAt(index);
            if (oldValue != null) oldValue.ClearParent();
            string removedKey = _keys[index];
            _keys.RemoveAt(index);
            _values.RemoveAt(index);
            _keyIndex.Remove(removedKey);
            for (int i = index; i < _keys.Count; i++) _keyIndex[_keys[i]] = i;
        }

        public KeyValuePair<string, JsonNode> GetAt(int index)
        {
            EnsureInitialized();
            return new KeyValuePair<string, JsonNode>(_keys[index], GetValueAt(index));
        }

        public void SetAt(int index, JsonNode value)
        {
            EnsureInitialized();
            JsonNode oldValue = GetValueAt(index);
            if (oldValue != null) oldValue.ClearParent();
            if (value != null) value.AssignParent(this);
            _values[index] = JsonNodeHandles.ToPtr(value);
        }

        public void SetAt(int index, string propertyName, JsonNode value)
        {
            if (propertyName == null) throw new ArgumentNullException("propertyName");
            EnsureInitialized();
            int existing = FindIndex(propertyName);
            if (existing >= 0 && existing != index)
                throw new ArgumentException("Duplicate property name: " + propertyName);
            JsonNode oldValue = GetValueAt(index);
            if (oldValue != null) oldValue.ClearParent();
            if (value != null) value.AssignParent(this);
            _keyIndex.Remove(_keys[index]);
            _keys[index] = propertyName;
            _keyIndex[propertyName] = index;
            _values[index] = JsonNodeHandles.ToPtr(value);
        }

        public void Clear()
        {
            EnsureInitialized();
            for (int i = 0; i < _values.Count; i++)
            {
                JsonNode oldValue = GetValueAt(i);
                if (oldValue != null) oldValue.ClearParent();
            }
            _keys.Clear();
            _values.Clear();
            _keyIndex.Clear();
        }

        public IEnumerator<KeyValuePair<string, JsonNode>> GetEnumerator()
        {
            EnsureInitialized();
            for (int i = 0; i < _keys.Count; i++)
                yield return new KeyValuePair<string, JsonNode>(_keys[i], GetValueAt(i));
        }

        Collections.IEnumerator Collections.IEnumerable.GetEnumerator() => GetEnumerator();

        ICollection<string> IDictionary<string, JsonNode>.Keys
        {
            get { EnsureInitialized(); return new List<string>(_keys); }
        }
        ICollection<JsonNode> IDictionary<string, JsonNode>.Values
        {
            get
            {
                EnsureInitialized();
                var list = new List<JsonNode>(_values.Count);
                for (int i = 0; i < _values.Count; i++) list.Add(GetValueAt(i));
                return list;
            }
        }
        bool IDictionary<string, JsonNode>.TryGetValue(string propertyName, out JsonNode value) => TryGetPropertyValue(propertyName, out value);
        bool ICollection<KeyValuePair<string, JsonNode>>.IsReadOnly => false;

        bool ICollection<KeyValuePair<string, JsonNode>>.Contains(KeyValuePair<string, JsonNode> item)
        {
            EnsureInitialized();
            int idx = FindIndex(item.Key);
            return idx >= 0 && ReferenceEquals(GetValueAt(idx), item.Value);
        }

        void ICollection<KeyValuePair<string, JsonNode>>.CopyTo(KeyValuePair<string, JsonNode>[] array, int arrayIndex)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (arrayIndex < 0) throw new ArgumentOutOfRangeException("arrayIndex");
            EnsureInitialized();
            if (arrayIndex + _keys.Count > array.Length) throw new ArgumentException("Destination array is not long enough.");
            for (int i = 0; i < _keys.Count; i++)
                array[arrayIndex + i] = new KeyValuePair<string, JsonNode>(_keys[i], GetValueAt(i));
        }

        bool ICollection<KeyValuePair<string, JsonNode>>.Remove(KeyValuePair<string, JsonNode> item)
        {
            EnsureInitialized();
            int idx = FindIndex(item.Key);
            if (idx < 0 || !ReferenceEquals(GetValueAt(idx), item.Value)) return false;
            RemoveAt(idx);
            return true;
        }

        internal string FindPropertyName(JsonNode node)
        {
            EnsureInitialized();
            IntPtr target = JsonNodeHandles.ToPtr(node);
            for (int i = 0; i < _values.Count; i++)
                if (_values[i] == target) return _keys[i];
            return null;
        }

        private int FindIndex(string key)
        {
            if (key == null) return -1;
            return _keyIndex.TryGetValue(key, out int idx) ? idx : -1;
        }

        public override JsonNode DeepClone()
        {
            if (Volatile.Read(ref _storage) == null && _jsonElement.HasValue)
                return new JsonObject(_jsonElement.Value.Clone(), Options);
            PropertyStorage s = EnsureInitialized();
            var copy = new JsonObject(Options);
            for (int i = 0; i < s.Keys.Count; i++)
            {
                JsonNode value = GetStoredValue(s, i);
                copy.Add(s.Keys[i], value == null ? null : value.DeepClone());
            }
            return copy;
        }

        public override void WriteTo(Utf8JsonWriter writer) => WriteTo(writer, null);

        public override void WriteTo(Utf8JsonWriter writer, JsonSerializerOptions options)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            if (Volatile.Read(ref _storage) == null && _jsonElement.HasValue && (options == null || options.NumberHandling == Serialization.JsonNumberHandling.Strict))
            {
                _jsonElement.Value.WriteTo(writer);
                return;
            }
            PropertyStorage s = EnsureInitialized();
            writer.WriteStartObject();
            for (int i = 0; i < s.Keys.Count; i++)
            {
                writer.WritePropertyName(s.Keys[i]);
                JsonNode value = GetStoredValue(s, i);
                if (value == null) writer.WriteNullValue();
                else value.WriteTo(writer, options);
            }
            writer.WriteEndObject();
        }
    }

    public sealed class JsonArray : JsonNode, IList<JsonNode>, IEnumerable<JsonNode>
    {
        private JsonElement? _jsonElement;
        private List<IntPtr> _items;

        public JsonArray(JsonNodeOptions? options = null) : base(options)
        {
            _items = new List<IntPtr>();
        }

        internal JsonArray(JsonElement element, JsonNodeOptions? options = null) : base(options)
        {
            _jsonElement = element;
        }

        public JsonArray(params JsonNode[] items) : base(null)
        {
            _items = new List<IntPtr>();
            if (items != null)
            {
                for (int i = 0; i < items.Length; i++) Add(items[i]);
            }
        }

        public JsonArray(JsonNodeOptions options, params JsonNode[] items) : base(options)
        {
            _items = new List<IntPtr>();
            if (items != null)
            {
                for (int i = 0; i < items.Length; i++) Add(items[i]);
            }
        }

        public JsonArray(params ReadOnlySpan<JsonNode> items) : base(null)
        {
            _items = new List<IntPtr>();
            for (int i = 0; i < items.Length; i++) Add(items[i]);
        }

        public JsonArray(JsonNodeOptions options, params ReadOnlySpan<JsonNode> items) : base(options)
        {
            _items = new List<IntPtr>();
            for (int i = 0; i < items.Length; i++) Add(items[i]);
        }

        private List<IntPtr> EnsureInitialized()
        {
            List<IntPtr> items = Volatile.Read(ref _items);
            if (items != null) return items;

            var list = new List<IntPtr>();
            var builtNodes = new List<JsonNode>();
            JsonElement? elem = _jsonElement;
            if (elem.HasValue)
            {
                foreach (JsonElement item in elem.Value.EnumerateArray())
                {
                    JsonNode child = FromElement(item, Options);
                    builtNodes.Add(child);
                    list.Add(JsonNodeHandles.ToPtr(child));
                }
            }
            List<IntPtr> winner = Interlocked.CompareExchange(ref _items, list, null);
            if (winner != null) return winner;
            _jsonElement = null;
            for (int i = 0; i < builtNodes.Count; i++)
                if (builtNodes[i] != null) builtNodes[i].AssignParent(this);
            return list;
        }

        private JsonNode GetItemAt(int index) => (JsonNode)JsonNodeHandles.FromPtr(_items[index]);

        public static JsonArray Create(JsonElement element, JsonNodeOptions? options = null)
        {
            if (element.ValueKind == JsonValueKind.Null) return null;
            if (element.ValueKind != JsonValueKind.Array)
                throw new InvalidOperationException("JsonElement is not an Array.");
            return new JsonArray(element.Clone(), options);
        }

        public int Count
        {
            get
            {
                EnsureInitialized();
                return _items.Count;
            }
        }

        public override JsonValueKind GetValueKind() => JsonValueKind.Array;

        public override JsonNode this[int index]
        {
            get
            {
                EnsureInitialized();
                return GetItemAt(index);
            }
            set
            {
                EnsureInitialized();
                JsonNode oldItem = GetItemAt(index);
                if (oldItem != null) oldItem.ClearParent();
                if (value != null) value.AssignParent(this);
                _items[index] = JsonNodeHandles.ToPtr(value);
            }
        }

        public void Add(JsonNode item)
        {
            EnsureInitialized();
            if (item != null) item.AssignParent(this);
            _items.Add(JsonNodeHandles.ToPtr(item));
        }

        public void Add<T>(T value) => Add(FromValue(value, Options));

        public void Insert(int index, JsonNode item)
        {
            EnsureInitialized();
            if (item != null) item.AssignParent(this);
            _items.Insert(index, JsonNodeHandles.ToPtr(item));
        }

        public bool Contains(JsonNode item) => IndexOf(item) >= 0;

        public int IndexOf(JsonNode item)
        {
            EnsureInitialized();
            IntPtr target = JsonNodeHandles.ToPtr(item);
            for (int i = 0; i < _items.Count; i++)
                if (_items[i] == target) return i;
            return -1;
        }

        public bool Remove(JsonNode item)
        {
            EnsureInitialized();
            int idx = IndexOf(item);
            if (idx < 0) return false;
            RemoveAt(idx);
            return true;
        }

        public void RemoveAt(int index)
        {
            EnsureInitialized();
            JsonNode oldItem = GetItemAt(index);
            if (oldItem != null) oldItem.ClearParent();
            _items.RemoveAt(index);
        }

        public void RemoveRange(int index, int count)
        {
            EnsureInitialized();
            for (int i = index; i < index + count; i++)
            {
                JsonNode oldItem = GetItemAt(i);
                if (oldItem != null) oldItem.ClearParent();
            }
            _items.RemoveRange(index, count);
        }

        public int RemoveAll(Func<JsonNode, bool> match)
        {
            if (match == null) throw new ArgumentNullException("match");
            EnsureInitialized();
            int removed = 0;
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                JsonNode item = GetItemAt(i);
                if (match(item))
                {
                    if (item != null) item.ClearParent();
                    _items.RemoveAt(i);
                    removed++;
                }
            }
            return removed;
        }

        public void Clear()
        {
            EnsureInitialized();
            for (int i = 0; i < _items.Count; i++)
            {
                JsonNode oldItem = GetItemAt(i);
                if (oldItem != null) oldItem.ClearParent();
            }
            _items.Clear();
        }

        public IEnumerable<T> GetValues<T>()
        {
            EnsureInitialized();
            for (int i = 0; i < _items.Count; i++)
            {
                JsonNode item = GetItemAt(i);
                if (item == null)
                {
                    if (default(T) != null) throw new NullReferenceException();
                    yield return default;
                }
                else yield return item.GetValue<T>();
            }
        }

        public IEnumerator<JsonNode> GetEnumerator()
        {
            EnsureInitialized();
            return GetEnumeratorCore();
        }

        private IEnumerator<JsonNode> GetEnumeratorCore()
        {
            for (int i = 0; i < _items.Count; i++)
                yield return GetItemAt(i);
        }

        Collections.IEnumerator Collections.IEnumerable.GetEnumerator() => GetEnumerator();

        bool ICollection<JsonNode>.IsReadOnly => false;

        void ICollection<JsonNode>.CopyTo(JsonNode[] array, int arrayIndex)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (arrayIndex < 0) throw new ArgumentOutOfRangeException("arrayIndex");
            EnsureInitialized();
            if (arrayIndex + _items.Count > array.Length) throw new ArgumentException("Destination array is not long enough.");
            for (int i = 0; i < _items.Count; i++)
                array[arrayIndex + i] = GetItemAt(i);
        }

        public override JsonNode DeepClone()
        {
            if (_items == null && _jsonElement.HasValue)
                return new JsonArray(_jsonElement.Value.Clone(), Options);
            EnsureInitialized();
            var copy = new JsonArray(Options);
            for (int i = 0; i < _items.Count; i++)
            {
                JsonNode item = GetItemAt(i);
                copy.Add(item == null ? null : item.DeepClone());
            }
            return copy;
        }

        public override void WriteTo(Utf8JsonWriter writer) => WriteTo(writer, null);

        public override void WriteTo(Utf8JsonWriter writer, JsonSerializerOptions options)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            if (_items == null && _jsonElement.HasValue && (options == null || options.NumberHandling == Serialization.JsonNumberHandling.Strict))
            {
                _jsonElement.Value.WriteTo(writer);
                return;
            }
            EnsureInitialized();
            writer.WriteStartArray();
            for (int i = 0; i < _items.Count; i++)
            {
                JsonNode item = GetItemAt(i);
                if (item == null) writer.WriteNullValue();
                else item.WriteTo(writer, options);
            }
            writer.WriteEndArray();
        }
    }

    public sealed class JsonValue : JsonNode
    {
        private readonly JsonValueKind _kind;
        private readonly JsonElement? _element;
        private readonly object _typedValue;
        private readonly string _str;
        private readonly bool _rawUnescapedString;

        private JsonValue(JsonValueKind kind, string str, object typedValue, JsonNodeOptions? options = null, bool rawUnescapedString = false)
            : base(options)
        {
            _kind = kind;
            _str = str;
            _typedValue = typedValue;
            _rawUnescapedString = rawUnescapedString;
        }

        private JsonValue(JsonElement element, JsonNodeOptions? options = null)
            : base(options)
        {
            _element = element;
            _kind = element.ValueKind;
            _str = _kind == JsonValueKind.String ? element.GetString() :
                   (_kind == JsonValueKind.Number ? element.GetRawText() :
                   (_kind == JsonValueKind.True ? "true" :
                   (_kind == JsonValueKind.False ? "false" : null)));
        }

        internal static JsonValue CreateFromElement(JsonElement element, JsonNodeOptions? options = null)
            => new JsonValue(element, options);

        internal string RawValue => _str;

        private static JsonArray BuildArray<TItem>(TItem[] items, JsonNodeOptions? options)
        {
            JsonArray arr = new JsonArray(options);
            for (int i = 0; i < items.Length; i++)
                arr.Add(FromValue(items[i], options));
            return arr;
        }

        private static JsonNode TryConvertTypedArray(object value, JsonNodeOptions? options)
        {
            if (value is JsonNode[] nodes) return BuildArray(nodes, options);
            if (value is JsonElement[] elems) return BuildArray(elems, options);
            if (value is string[] strs) return BuildArray(strs, options);
            if (value is int[] i32) return BuildArray(i32, options);
            if (value is long[] i64) return BuildArray(i64, options);
            if (value is double[] f64) return BuildArray(f64, options);
            if (value is float[] f32) return BuildArray(f32, options);
            if (value is decimal[] dec) return BuildArray(dec, options);
            if (value is bool[] bools) return BuildArray(bools, options);
            if (value is byte[] u8) return BuildArray(u8, options);
            if (value is sbyte[] i8) return BuildArray(i8, options);
            if (value is short[] i16) return BuildArray(i16, options);
            if (value is ushort[] u16) return BuildArray(u16, options);
            if (value is uint[] u32) return BuildArray(u32, options);
            if (value is ulong[] u64) return BuildArray(u64, options);
            if (value is char[] chars) return BuildArray(chars, options);
            if (value is Guid[] guids) return BuildArray(guids, options);
            if (value is DateTime[] dates) return BuildArray(dates, options);
            if (value is DateTimeOffset[] offsets) return BuildArray(offsets, options);
            return null;
        }

        internal JsonNode ToStructuralNode()
        {
            if (_element.HasValue)
            {
                if (_element.Value.ValueKind == JsonValueKind.Array || _element.Value.ValueKind == JsonValueKind.Object)
                    return FromElement(_element.Value, Options);
            }
            if (_typedValue is IEnumerable seq && !(_typedValue is string))
            {
                JsonNode converted = TryConvertTypedArray(_typedValue, Options);
                if (converted != null) return converted;
                if (_typedValue is Array) return this;
                var arr = new JsonArray(Options);
                foreach (object item in seq)
                    arr.Add(FromValue(item, Options));
                return arr;
            }
            return this;
        }

        public override JsonValueKind GetValueKind() => _kind;

        public static JsonValue Create(bool value, JsonNodeOptions? options = null)
            => new JsonValue(value ? JsonValueKind.True : JsonValueKind.False, value ? "true" : "false", value, options);
        public static JsonValue Create(byte value, JsonNodeOptions? options = null)
            => new JsonValue(JsonValueKind.Number, value.ToString(), value, options);
        public static JsonValue Create(sbyte value, JsonNodeOptions? options = null)
            => new JsonValue(JsonValueKind.Number, value.ToString(), value, options);
        public static JsonValue Create(short value, JsonNodeOptions? options = null)
            => new JsonValue(JsonValueKind.Number, value.ToString(), value, options);
        public static JsonValue Create(ushort value, JsonNodeOptions? options = null)
            => new JsonValue(JsonValueKind.Number, value.ToString(), value, options);
        public static JsonValue Create(int value, JsonNodeOptions? options = null)
            => new JsonValue(JsonValueKind.Number, value.ToString(), value, options);
        public static JsonValue Create(uint value, JsonNodeOptions? options = null)
            => new JsonValue(JsonValueKind.Number, value.ToString(), value, options);
        public static JsonValue Create(long value, JsonNodeOptions? options = null)
            => new JsonValue(JsonValueKind.Number, value.ToString(), value, options);
        public static JsonValue Create(ulong value, JsonNodeOptions? options = null)
            => new JsonValue(JsonValueKind.Number, value.ToString(), value, options);
        public static JsonValue Create(float value, JsonNodeOptions? options = null)
            => new JsonValue(JsonValueKind.Number, value.ToString(), value, options);
        public static JsonValue Create(double value, JsonNodeOptions? options = null)
            => new JsonValue(JsonValueKind.Number, value.ToString(), value, options);
        public static JsonValue Create(decimal value, JsonNodeOptions? options = null)
            => new JsonValue(JsonValueKind.Number, value.ToString(), value, options);
        public static JsonValue Create(char value, JsonNodeOptions? options = null)
            => new JsonValue(JsonValueKind.String, value.ToString(), value, options);
        public static JsonValue Create(string value, JsonNodeOptions? options = null)
            => value == null ? null : new JsonValue(JsonValueKind.String, value, value, options);
        public static JsonValue Create(Guid value, JsonNodeOptions? options = null)
            => new JsonValue(JsonValueKind.String, value.ToString(), value, options);
        public static JsonValue Create(DateTime value, JsonNodeOptions? options = null)
            => new JsonValue(JsonValueKind.String, FormatIso8601(value), value, options, rawUnescapedString: true);
        public static JsonValue Create(DateTimeOffset value, JsonNodeOptions? options = null)
            => new JsonValue(JsonValueKind.String, FormatIso8601(value), value, options, rawUnescapedString: true);

        private static string FormatIso8601DateCore(DateTime dt)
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
            string s = FormatIso8601DateCore(dt);
            if (dt.Kind == DateTimeKind.Utc) s += "Z";
            return s;
        }

        private static string FormatIso8601(DateTimeOffset dto)
        {
            string s = FormatIso8601DateCore(dto.DateTime);
            TimeSpan off = dto.Offset;
            if (off == TimeSpan.Zero) return s + "+00:00";
            char sign = off < TimeSpan.Zero ? '-' : '+';
            TimeSpan abs = off < TimeSpan.Zero ? off.Negate() : off;
            return s + sign + abs.Hours.ToString("D2") + ":" + abs.Minutes.ToString("D2");
        }

        public static JsonValue Create(JsonElement value, JsonNodeOptions? options = null)
        {
            if (value.ValueKind == JsonValueKind.Null || value.ValueKind == JsonValueKind.Undefined)
                return null;
            return new JsonValue(value.Clone(), options);
        }

        public static JsonValue Create(bool? value, JsonNodeOptions? options = null) => value.HasValue ? Create(value.Value, options) : null;
        public static JsonValue Create(byte? value, JsonNodeOptions? options = null) => value.HasValue ? Create(value.Value, options) : null;
        public static JsonValue Create(sbyte? value, JsonNodeOptions? options = null) => value.HasValue ? Create(value.Value, options) : null;
        public static JsonValue Create(short? value, JsonNodeOptions? options = null) => value.HasValue ? Create(value.Value, options) : null;
        public static JsonValue Create(ushort? value, JsonNodeOptions? options = null) => value.HasValue ? Create(value.Value, options) : null;
        public static JsonValue Create(int? value, JsonNodeOptions? options = null) => value.HasValue ? Create(value.Value, options) : null;
        public static JsonValue Create(uint? value, JsonNodeOptions? options = null) => value.HasValue ? Create(value.Value, options) : null;
        public static JsonValue Create(long? value, JsonNodeOptions? options = null) => value.HasValue ? Create(value.Value, options) : null;
        public static JsonValue Create(ulong? value, JsonNodeOptions? options = null) => value.HasValue ? Create(value.Value, options) : null;
        public static JsonValue Create(float? value, JsonNodeOptions? options = null) => value.HasValue ? Create(value.Value, options) : null;
        public static JsonValue Create(double? value, JsonNodeOptions? options = null) => value.HasValue ? Create(value.Value, options) : null;
        public static JsonValue Create(decimal? value, JsonNodeOptions? options = null) => value.HasValue ? Create(value.Value, options) : null;
        public static JsonValue Create(char? value, JsonNodeOptions? options = null) => value.HasValue ? Create(value.Value, options) : null;
        public static JsonValue Create(Guid? value, JsonNodeOptions? options = null) => value.HasValue ? Create(value.Value, options) : null;
        public static JsonValue Create(DateTime? value, JsonNodeOptions? options = null) => value.HasValue ? Create(value.Value, options) : null;
        public static JsonValue Create(DateTimeOffset? value, JsonNodeOptions? options = null) => value.HasValue ? Create(value.Value, options) : null;
        public static JsonValue Create(JsonElement? value, JsonNodeOptions? options = null) => value.HasValue ? Create(value.Value, options) : null;

        public static JsonValue Create<T>(T value, Serialization.Metadata.JsonTypeInfo<T> jsonTypeInfo, JsonNodeOptions? options = null)
        {
            if (jsonTypeInfo == null) throw new ArgumentNullException("jsonTypeInfo");
            if (value == null) return null;
            if (jsonTypeInfo.SerializeHandler != null || jsonTypeInfo.Converter != null)
            {
                using var ms = new MemoryStream();
                using (var writer = new Utf8JsonWriter(ms))
                {
                    if (jsonTypeInfo.SerializeHandler != null)
                        jsonTypeInfo.SerializeHandler(writer, value);
                    else if (jsonTypeInfo.Converter is Serialization.JsonConverter<T> typedConverter)
                        typedConverter.Write(writer, value, jsonTypeInfo.Options);
                }
                using var doc = JsonDocument.Parse(ms.ToArray());
                return new JsonValue(doc.RootElement.Clone(), options);
            }
            return Create(value, options);
        }

        public static JsonValue Create<T>(T value, JsonNodeOptions? options = null)
        {
            if (value == null) return null;
            if (value is string s) return Create(s, options);
            if (value is bool b) return Create(b, options);
            if (value is byte u8) return Create(u8, options);
            if (value is sbyte i8) return Create(i8, options);
            if (value is short i16) return Create(i16, options);
            if (value is ushort u16) return Create(u16, options);
            if (value is int i32) return Create(i32, options);
            if (value is uint u32) return Create(u32, options);
            if (value is long i64) return Create(i64, options);
            if (value is ulong u64) return Create(u64, options);
            if (value is float f32) return Create(f32, options);
            if (value is double f64) return Create(f64, options);
            if (value is decimal dec) return Create(dec, options);
            if (value is char ch) return Create(ch, options);
            if (value is Guid g) return Create(g, options);
            if (value is DateTime dt) return Create(dt, options);
            if (value is DateTimeOffset dto) return Create(dto, options);
            if (value is JsonElement el) return Create(el, options);
            JsonValueKind kind = (value is IEnumerable) ? JsonValueKind.Array : JsonValueKind.Object;
            return new JsonValue(kind, value.ToString(), value, options);
        }

        internal static JsonValue CreateRawNumber(string raw, JsonNodeOptions? options = null)
            => new JsonValue(JsonValueKind.Number, raw, null, options);

        public string GetString() => _kind == JsonValueKind.String ? _str : throw new InvalidOperationException("Not a string.");
        public int GetInt32() => _typedValue is int i ? i : int.Parse(_str);
        public long GetInt64() => _typedValue is long l ? l : long.Parse(_str);
        public double GetDouble() => _typedValue is double d ? d : double.Parse(_str);
        public bool GetBoolean() => _kind == JsonValueKind.True ? true : (_kind == JsonValueKind.False ? false : throw new InvalidOperationException("Not a boolean."));

        public bool TryGetValue<T>(out T value)
        {
            // Fast path: exact typed value match (zero string roundtrip, supports arbitrary reference/value types and object boxing)
            if (_typedValue != null)
            {
                if (typeof(T) == typeof(object))
                {
                    value = (T)_typedValue;
                    return true;
                }
                if (_typedValue is T exact)
                {
                    value = exact;
                    return true;
                }
                value = default;
                return false;
            }

            if (typeof(T) == typeof(JsonElement) || typeof(T) == typeof(JsonElement?))
            {
                if (_element.HasValue)
                {
                    value = (T)(object)_element.Value.Clone();
                    return true;
                }
                JsonElement el = JsonElement.Parse(ToJsonString());
                value = (T)(object)el;
                return true;
            }

            if (typeof(T) == typeof(object) && _element.HasValue)
            {
                value = (T)(object)_element.Value.Clone();
                return true;
            }

            if (typeof(T) == typeof(string) && _kind == JsonValueKind.String)
            {
                value = (T)(object)_str;
                return true;
            }
            if (typeof(T) == typeof(bool) || typeof(T) == typeof(bool?))
            {
                if (_kind == JsonValueKind.True) { value = (T)(object)true; return true; }
                if (_kind == JsonValueKind.False) { value = (T)(object)false; return true; }
                value = default; return false;
            }
            if (typeof(T) == typeof(byte) || typeof(T) == typeof(byte?))
            {
                if (_kind == JsonValueKind.Number && byte.TryParse(_str, out byte v)) { value = (T)(object)v; return true; }
                value = default; return false;
            }
            if (typeof(T) == typeof(sbyte) || typeof(T) == typeof(sbyte?))
            {
                if (_kind == JsonValueKind.Number && sbyte.TryParse(_str, out sbyte v)) { value = (T)(object)v; return true; }
                value = default; return false;
            }
            if (typeof(T) == typeof(short) || typeof(T) == typeof(short?))
            {
                if (_kind == JsonValueKind.Number && short.TryParse(_str, out short v)) { value = (T)(object)v; return true; }
                value = default; return false;
            }
            if (typeof(T) == typeof(ushort) || typeof(T) == typeof(ushort?))
            {
                if (_kind == JsonValueKind.Number && ushort.TryParse(_str, out ushort v)) { value = (T)(object)v; return true; }
                value = default; return false;
            }
            if (typeof(T) == typeof(int) || typeof(T) == typeof(int?))
            {
                if (_kind == JsonValueKind.Number && int.TryParse(_str, out int v)) { value = (T)(object)v; return true; }
                value = default; return false;
            }
            if (typeof(T) == typeof(uint) || typeof(T) == typeof(uint?))
            {
                if (_kind == JsonValueKind.Number && uint.TryParse(_str, out uint v)) { value = (T)(object)v; return true; }
                value = default; return false;
            }
            if (typeof(T) == typeof(long) || typeof(T) == typeof(long?))
            {
                if (_kind == JsonValueKind.Number && long.TryParse(_str, out long v)) { value = (T)(object)v; return true; }
                value = default; return false;
            }
            if (typeof(T) == typeof(ulong) || typeof(T) == typeof(ulong?))
            {
                if (_kind == JsonValueKind.Number && ulong.TryParse(_str, out ulong v)) { value = (T)(object)v; return true; }
                value = default; return false;
            }
            if (typeof(T) == typeof(float) || typeof(T) == typeof(float?))
            {
                if (_kind == JsonValueKind.Number && float.TryParse(_str, out float v)) { value = (T)(object)v; return true; }
                value = default; return false;
            }
            if (typeof(T) == typeof(double) || typeof(T) == typeof(double?))
            {
                if (_kind == JsonValueKind.Number && double.TryParse(_str, out double v)) { value = (T)(object)v; return true; }
                value = default; return false;
            }
            if (typeof(T) == typeof(decimal) || typeof(T) == typeof(decimal?))
            {
                if (_kind == JsonValueKind.Number && decimal.TryParse(_str, out decimal v)) { value = (T)(object)v; return true; }
                value = default; return false;
            }
            if (typeof(T) == typeof(char) || typeof(T) == typeof(char?))
            {
                if (_kind == JsonValueKind.String && _str != null && _str.Length == 1) { value = (T)(object)_str[0]; return true; }
                value = default; return false;
            }
            if (typeof(T) == typeof(Guid) || typeof(T) == typeof(Guid?))
            {
                if (_kind == JsonValueKind.String && Guid.TryParse(_str, out Guid v)) { value = (T)(object)v; return true; }
                value = default; return false;
            }
            if (typeof(T) == typeof(DateTime) || typeof(T) == typeof(DateTime?))
            {
                if (_kind == JsonValueKind.String && TryParseIso8601DateTime(_str, out DateTime v)) { value = (T)(object)v; return true; }
                value = default; return false;
            }
            if (typeof(T) == typeof(DateTimeOffset) || typeof(T) == typeof(DateTimeOffset?))
            {
                if (_kind == JsonValueKind.String && TryParseIso8601DateTimeOffset(_str, out DateTimeOffset dto))
                {
                    value = (T)(object)dto;
                    return true;
                }
                value = default; return false;
            }
            value = default;
            return false;
        }

        internal T GetValueInternal<T>()
        {
            if (_typedValue != null)
            {
                if (typeof(T) == typeof(object)) return (T)_typedValue;
                if (_typedValue is T exact) return exact;
                throw new InvalidOperationException("A value of type '" + _typedValue.GetType().ToString() + "' cannot be converted to a '" + typeof(T).ToString() + "'.");
            }
            if (TryGetValue<T>(out T value)) return value;
            throw new InvalidOperationException("Cannot convert JsonValue of kind " + _kind.ToString() + " to " + typeof(T).Name + ".");
        }

        private static bool TryParseIso8601DateTime(string s, out DateTime result)
        {
            if (TryParseIso8601Parts(s, out DateTime dt, out bool hasZ, out bool hasOffset, out TimeSpan offset))
            {
                if (hasZ) result = new DateTime(dt.Ticks, DateTimeKind.Utc);
                else if (hasOffset) result = new DateTime(dt.Ticks - offset.Ticks, DateTimeKind.Utc).ToLocalTime();
                else result = new DateTime(dt.Ticks, DateTimeKind.Unspecified);
                return true;
            }
            return DateTime.TryParse(s, out result);
        }

        private static bool TryParseIso8601DateTimeOffset(string s, out DateTimeOffset result)
        {
            if (TryParseIso8601Parts(s, out DateTime dt, out bool hasZ, out bool hasOffset, out TimeSpan offset))
            {
                if (hasZ) result = new DateTimeOffset(dt.Ticks, TimeSpan.Zero);
                else if (hasOffset) result = new DateTimeOffset(dt.Ticks, offset);
                else result = new DateTimeOffset(dt, TimeSpan.Zero);
                return true;
            }
            if (DateTime.TryParse(s, out DateTime fallback))
            {
                result = new DateTimeOffset(fallback, TimeSpan.Zero);
                return true;
            }
            result = default;
            return false;
        }

        private static bool TryParseIso8601Parts(string s, out DateTime dt, out bool hasZ, out bool hasOffset, out TimeSpan offset)
        {
            dt = default; hasZ = false; hasOffset = false; offset = TimeSpan.Zero;
            if (string.IsNullOrEmpty(s) || s.Length < 10) return false;
            if (s[4] != '-' || s[7] != '-') return false;
            if (!int.TryParse(s.Substring(0, 4), out int y) ||
                !int.TryParse(s.Substring(5, 2), out int m) ||
                !int.TryParse(s.Substring(8, 2), out int d)) return false;
            int hh = 0, mm = 0, ss = 0;
            long fracTicks = 0;
            int pos = 10;
            if (pos < s.Length && (s[pos] == 'T' || s[pos] == 't' || s[pos] == ' '))
            {
                pos++;
                if (pos + 5 > s.Length || s[pos + 2] != ':') return false;
                if (!int.TryParse(s.Substring(pos, 2), out hh) || !int.TryParse(s.Substring(pos + 3, 2), out mm)) return false;
                pos += 5;
                if (pos < s.Length && s[pos] == ':')
                {
                    pos++;
                    if (pos + 2 > s.Length || !int.TryParse(s.Substring(pos, 2), out ss)) return false;
                    pos += 2;
                    if (pos < s.Length && s[pos] == '.')
                    {
                        pos++;
                        int fStart = pos;
                        while (pos < s.Length && s[pos] >= '0' && s[pos] <= '9') pos++;
                        int fLen = pos - fStart;
                        if (fLen > 0)
                        {
                            string fracStr = s.Substring(fStart, fLen > 7 ? 7 : fLen);
                            while (fracStr.Length < 7) fracStr += "0";
                            long.TryParse(fracStr, out fracTicks);
                        }
                    }
                }
            }
            if (pos < s.Length)
            {
                if (s[pos] == 'Z' || s[pos] == 'z')
                {
                    hasZ = true;
                    pos++;
                }
                else if ((s[pos] == '+' || s[pos] == '-') && pos + 6 <= s.Length && s[pos + 3] == ':')
                {
                    int sign = s[pos] == '-' ? -1 : 1;
                    if (!int.TryParse(s.Substring(pos + 1, 2), out int oh) || !int.TryParse(s.Substring(pos + 4, 2), out int om)) return false;
                    hasOffset = true;
                    offset = new TimeSpan(sign * oh, sign * om, 0);
                    pos += 6;
                }
            }
            if (pos != s.Length) return false;
            dt = new DateTime(y, m, d, hh, mm, ss).AddTicks(fracTicks);
            return true;
        }

        public override JsonNode DeepClone()
        {
            if (_element.HasValue)
                return new JsonValue(_element.Value.Clone(), Options);
            return new JsonValue(_kind, _str, _typedValue, Options, _rawUnescapedString);
        }

        public override void WriteTo(Utf8JsonWriter writer) => WriteTo(writer, null);

        public override void WriteTo(Utf8JsonWriter writer, JsonSerializerOptions options)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            if (_element.HasValue && (options == null || options.NumberHandling == Serialization.JsonNumberHandling.Strict))
            {
                _element.Value.WriteTo(writer);
                return;
            }
            switch (_kind)
            {
                case JsonValueKind.String:
                    if (_rawUnescapedString)
                        writer.WriteRawValue("\"" + _str + "\"", skipInputValidation: true);
                    else
                        writer.WriteStringValue(_str);
                    break;
                case JsonValueKind.Number:
                    if (options != null && (options.NumberHandling & Serialization.JsonNumberHandling.WriteAsString) != 0)
                        writer.WriteStringValue(_str);
                    else
                        writer.WriteRawValue(_str, skipInputValidation: true);
                    break;
                case JsonValueKind.True: writer.WriteBooleanValue(true); break;
                case JsonValueKind.False: writer.WriteBooleanValue(false); break;
                case JsonValueKind.Array:
                    JsonNode structural = ToStructuralNode();
                    if (!ReferenceEquals(structural, this))
                    {
                        structural.WriteTo(writer, options);
                    }
                    else if (_typedValue is IEnumerable seq && !(_typedValue is string) && !(_typedValue is Array))
                    {
                        writer.WriteStartArray();
                        foreach (object item in seq)
                        {
                            JsonNode n = FromValue(item, Options);
                            if (n == null) writer.WriteNullValue();
                            else n.WriteTo(writer, options);
                        }
                        writer.WriteEndArray();
                    }
                    else
                    {
                        writer.WriteNullValue();
                    }
                    break;
                default: writer.WriteNullValue(); break;
            }
        }
    }
}
