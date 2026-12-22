using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

namespace System.Text.Json.Schema
{
    public readonly struct JsonSchemaExporterContext
    {
        internal JsonSchemaExporterContext(
            JsonTypeInfo typeInfo,
            JsonTypeInfo baseTypeInfo,
            JsonPropertyInfo propertyInfo,
            string[] path)
        {
            TypeInfo = typeInfo;
            BaseTypeInfo = baseTypeInfo;
            PropertyInfo = propertyInfo;
            _path = path;
        }

        private readonly string[] _path;

        public JsonTypeInfo TypeInfo { get; }
        public JsonTypeInfo BaseTypeInfo { get; }
        public JsonPropertyInfo PropertyInfo { get; }
        public ReadOnlySpan<string> Path => _path == null ? ReadOnlySpan<string>.Empty : new ReadOnlySpan<string>(_path);
    }

    public sealed class JsonSchemaExporterOptions
    {
        private static readonly JsonSchemaExporterOptions s_default = new JsonSchemaExporterOptions();

        public JsonSchemaExporterOptions() { }

        public static JsonSchemaExporterOptions Default => s_default;

        public bool TreatNullObliviousAsNonNullable { get; set; }
        public Func<JsonSchemaExporterContext, JsonNode, JsonNode> TransformSchemaNode { get; set; }
    }

    public static class JsonSchemaExporter
    {
        public static JsonNode GetJsonSchemaAsNode(
            JsonSerializerOptions options,
            Type type,
            JsonSchemaExporterOptions exporterOptions = null)
        {
            if (options == null) throw new ArgumentNullException("options");
            if (type == null) throw new ArgumentNullException("type");
            JsonTypeInfo typeInfo = options.GetTypeInfo(type);
            return GetJsonSchemaAsNode(typeInfo, exporterOptions);
        }

        public static JsonNode GetJsonSchemaAsNode(
            JsonTypeInfo typeInfo,
            JsonSchemaExporterOptions exporterOptions = null)
        {
            if (typeInfo == null) throw new ArgumentNullException("typeInfo");
            JsonSchemaExporterOptions opts = exporterOptions ?? JsonSchemaExporterOptions.Default;

            var schema = new JsonObject();
            Type t = typeInfo.Type;
            if (t == typeof(string) || t == typeof(char) || t == typeof(Guid) || t == typeof(DateTime) || t == typeof(DateTimeOffset))
            {
                schema["type"] = "string";
            }
            else if (t == typeof(bool))
            {
                schema["type"] = "boolean";
            }
            else if (t == typeof(int) || t == typeof(long) || t == typeof(short) || t == typeof(byte) ||
                     t == typeof(sbyte) || t == typeof(uint) || t == typeof(ulong) || t == typeof(ushort))
            {
                schema["type"] = "integer";
            }
            else if (t == typeof(float) || t == typeof(double) || t == typeof(decimal))
            {
                schema["type"] = "number";
            }
            else if (typeInfo.Kind == JsonTypeInfoKind.Enumerable)
            {
                schema["type"] = "array";
            }
            else
            {
                schema["type"] = "object";
                if (typeInfo.Properties != null && typeInfo.Properties.Count > 0)
                {
                    var props = new JsonObject();
                    var required = new JsonArray();
                    for (int i = 0; i < typeInfo.Properties.Count; i++)
                    {
                        JsonPropertyInfo p = typeInfo.Properties[i];
                        var propSchema = new JsonObject();
                        props[p.Name] = propSchema;
                        if (p.IsRequired) required.Add(p.Name);
                    }
                    schema["properties"] = props;
                    if (required.Count > 0) schema["required"] = required;
                }
            }

            if (opts.TransformSchemaNode != null)
            {
                var ctx = new JsonSchemaExporterContext(typeInfo, null, null, Array.Empty<string>());
                return opts.TransformSchemaNode(ctx, schema);
            }

            return schema;
        }
    }
}
