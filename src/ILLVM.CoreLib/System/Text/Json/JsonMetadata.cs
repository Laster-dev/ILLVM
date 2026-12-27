using System.Collections.Generic;
using System.Reflection;
using System.Text.Json.Nodes;

namespace System.Text.Json.Serialization.Metadata
{
    public enum JsonTypeInfoKind
    {
        None = 0,
        Object = 1,
        Enumerable = 2,
        Dictionary = 3,
        Union = 4
    }

    public interface IJsonTypeInfoResolver
    {
        JsonTypeInfo GetTypeInfo(Type type, JsonSerializerOptions options);
    }

    public class DefaultJsonTypeInfoResolver : IJsonTypeInfoResolver
    {
        private readonly List<Action<JsonTypeInfo>> _modifiers = new List<Action<JsonTypeInfo>>();

        public DefaultJsonTypeInfoResolver() { }

        public IList<Action<JsonTypeInfo>> Modifiers => _modifiers;

        public virtual JsonTypeInfo GetTypeInfo(Type type, JsonSerializerOptions options)
        {
            if (type == null) throw new ArgumentNullException("type");
            if (options == null) throw new ArgumentNullException("options");
            if (!SupportsObjectMetadata(type, options)) return null;

            JsonTypeInfo info = JsonTypeInfo.CreateJsonTypeInfo(type, options);
            PopulateObjectMetadata(info, type, options);
            for (int i = 0; i < _modifiers.Count; i++)
            {
                Action<JsonTypeInfo> modifier = _modifiers[i];
                if (modifier != null) modifier(info);
            }
            return info;
        }

        private static bool SupportsObjectMetadata(Type type, JsonSerializerOptions options)
        {
            if (type == typeof(object) || type == typeof(string) || type == typeof(Uri)
                || type == typeof(JsonDocument) || type == typeof(JsonElement)
                || type == typeof(JsonNode) || type == typeof(JsonObject)
                || type == typeof(JsonArray) || type == typeof(JsonValue)) return false;
            if (type.IsPrimitive || type.IsEnum || type.IsValueType || type.IsArray) return false;
            string ns = type.Namespace;
            if (ns != null && (ns == "System.Collections" || ns.StartsWith("System.Collections.", StringComparison.Ordinal) || ns == "System.Linq"))
                return false;
            if (options.GetConverter(type) != null) return false;
            return true;
        }

        private static void PopulateObjectMetadata(JsonTypeInfo info, Type type, JsonSerializerOptions options)
        {
            var seenNames = new HashSet<string>(StringComparer.Ordinal);
            var hierarchy = new List<Type>();
            for (Type cur = type; cur != null && cur != typeof(object); cur = cur.BaseType)
                hierarchy.Add(cur);
            for (int h = hierarchy.Count - 1; h >= 0; h--)
            {
                PropertyInfo[] allProps = hierarchy[h].GetProperties();
                for (int i = 0; i < allProps.Length; i++)
                {
                    PropertyInfo p = allProps[i];
                    if (p is RuntimePropertyInfo rp && rp.IsStatic) continue;
                    if (seenNames.Add(p.Name))
                        AddPropertyMetadata(info, p, options);
                }
            }

            ConstructorInfo[] ctors = type.GetConstructors();
            ConstructorInfo selected = null;
            ParameterInfo[] selectedParams = null;
            for (int i = 0; i < ctors.Length; i++)
            {
                ConstructorInfo c = ctors[i];
                if (c.IsStatic) continue;
                ParameterInfo[] ps = c.GetParameters();
                bool bindable = true;
                for (int pi = 0; pi < ps.Length; pi++)
                {
                    if (FindPropertyByName(info.Properties, ps[pi].Name) == null)
                    {
                        bindable = false;
                        break;
                    }
                }
                if (!bindable) continue;
                if (selected == null || ps.Length > selectedParams.Length)
                {
                    selected = c;
                    selectedParams = ps;
                }
            }
            info.Constructor = selected;
            info.ConstructorParameters = selectedParams ?? Array.Empty<ParameterInfo>();
            for (int pi = 0; pi < info.ConstructorParameters.Length; pi++)
            {
                ParameterInfo param = info.ConstructorParameters[pi];
                JsonPropertyInfo prop = FindPropertyByName(info.Properties, param.Name);
                if (prop == null) continue;
                var values = new JsonParameterInfoValues
                {
                    Name = param.Name,
                    ParameterType = param.ParameterType,
                    Position = param.Position
                };
                prop.AssociatedParameter = new JsonParameterInfo(values, type);
            }
        }

        private static void AddPropertyMetadata(JsonTypeInfo info, PropertyInfo property, JsonSerializerOptions options)
        {
            string name = property.Name;
            if (options.PropertyNamingPolicy != null)
                name = options.PropertyNamingPolicy.ConvertName(name);
            JsonPropertyInfo prop = info.CreateJsonPropertyInfo(property.PropertyType, name);
            prop.MemberName = property.Name;
            prop.Get = obj => property.GetValue(obj);
            if (property.CanWrite)
                prop.Set = (obj, val) => property.SetValue(obj, val);
            info.Properties.Add(prop);
        }

        private static JsonPropertyInfo FindPropertyByName(IList<JsonPropertyInfo> props, string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            for (int i = 0; i < props.Count; i++)
            {
                JsonPropertyInfo prop = props[i];
                if (string.Equals(prop.MemberName, name, StringComparison.OrdinalIgnoreCase)) return prop;
            }
            return null;
        }
    }

    public static class JsonTypeInfoResolver
    {
        public static IJsonTypeInfoResolver Combine(params IJsonTypeInfoResolver[] resolvers)
        {
            return new CombinedResolver(resolvers);
        }

        public static IJsonTypeInfoResolver Combine(params ReadOnlySpan<IJsonTypeInfoResolver> resolvers)
        {
            return new CombinedResolver(resolvers.ToArray());
        }

        public static IJsonTypeInfoResolver WithAddedModifier(this IJsonTypeInfoResolver resolver, Action<JsonTypeInfo> modifier)
        {
            if (resolver == null) throw new ArgumentNullException("resolver");
            if (modifier == null) throw new ArgumentNullException("modifier");
            return new ModifiedResolver(resolver, modifier);
        }

        private sealed class CombinedResolver : IJsonTypeInfoResolver
        {
            private readonly IJsonTypeInfoResolver[] _resolvers;

            public CombinedResolver(IJsonTypeInfoResolver[] resolvers)
            {
                _resolvers = resolvers ?? Array.Empty<IJsonTypeInfoResolver>();
            }

            public JsonTypeInfo GetTypeInfo(Type type, JsonSerializerOptions options)
            {
                for (int i = 0; i < _resolvers.Length; i++)
                {
                    IJsonTypeInfoResolver r = _resolvers[i];
                    if (r != null)
                    {
                        JsonTypeInfo info = r.GetTypeInfo(type, options);
                        if (info != null) return info;
                    }
                }
                return null;
            }
        }

        private sealed class ModifiedResolver : IJsonTypeInfoResolver
        {
            private readonly IJsonTypeInfoResolver _inner;
            private readonly Action<JsonTypeInfo> _modifier;

            public ModifiedResolver(IJsonTypeInfoResolver inner, Action<JsonTypeInfo> modifier)
            {
                _inner = inner;
                _modifier = modifier;
            }

            public JsonTypeInfo GetTypeInfo(Type type, JsonSerializerOptions options)
            {
                JsonTypeInfo info = _inner.GetTypeInfo(type, options);
                if (info != null && !info.IsReadOnly)
                    _modifier(info);
                return info;
            }
        }
    }

    public readonly struct JsonDerivedType
    {
        public JsonDerivedType(Type derivedType)
        {
            DerivedType = derivedType;
            TypeDiscriminator = null;
        }

        public JsonDerivedType(Type derivedType, int typeDiscriminator)
        {
            DerivedType = derivedType;
            TypeDiscriminator = typeDiscriminator;
        }

        public JsonDerivedType(Type derivedType, string typeDiscriminator)
        {
            DerivedType = derivedType;
            TypeDiscriminator = typeDiscriminator;
        }

        public Type DerivedType { get; }
        public object TypeDiscriminator { get; }
    }

    public class JsonPolymorphismOptions
    {
        private readonly List<JsonDerivedType> _derivedTypes = new List<JsonDerivedType>();

        public JsonPolymorphismOptions() { }

        public IList<JsonDerivedType> DerivedTypes => _derivedTypes;
        public JsonUnknownDerivedTypeHandling UnknownDerivedTypeHandling { get; set; }
        public bool IgnoreUnrecognizedTypeDiscriminators { get; set; }
        public string TypeDiscriminatorPropertyName { get; set; } = "$type";
    }

    public sealed class JsonUnionCaseInfo
    {
        public JsonUnionCaseInfo(Type caseType)
        {
            if (caseType == null) throw new ArgumentNullException("caseType");
            CaseType = caseType;
        }

        public Type CaseType { get; }
        public bool IsNullable { get; set; }
    }

    public sealed class JsonParameterInfoValues
    {
        public JsonParameterInfoValues() { }

        public Type ParameterType { get; set; }
        public bool HasDefaultValue { get; set; }
        public bool IsMemberInitializer { get; set; }
        public bool IsNullable { get; set; }
        public int Position { get; set; }
        public object DefaultValue { get; set; }
        public string Name { get; set; }
    }

    public sealed class JsonParameterInfo
    {
        internal JsonParameterInfo(JsonParameterInfoValues values, Type declaringType)
        {
            DeclaringType = declaringType;
            if (values != null)
            {
                ParameterType = values.ParameterType;
                HasDefaultValue = values.HasDefaultValue;
                IsMemberInitializer = values.IsMemberInitializer;
                IsNullable = values.IsNullable;
                Position = values.Position;
                DefaultValue = values.DefaultValue;
                Name = values.Name;
            }
        }

        public Type DeclaringType { get; }
        public Type ParameterType { get; }
        public bool HasDefaultValue { get; }
        public bool IsMemberInitializer { get; }
        public bool IsNullable { get; }
        public int Position { get; }
        public object DefaultValue { get; }
        public string Name { get; }
    }

    public sealed class JsonPropertyInfoValues<T>
    {
        public JsonPropertyInfoValues() { }

        public Action<object, T> Setter { get; set; }
        public Func<object, T> Getter { get; set; }
        public JsonIgnoreCondition? IgnoreCondition { get; set; }
        public JsonNumberHandling? NumberHandling { get; set; }
        public JsonConverter<T> Converter { get; set; }
        public JsonTypeInfo PropertyTypeInfo { get; set; }
        public Type DeclaringType { get; set; }
        public bool HasJsonInclude { get; set; }
        public bool IsExtensionData { get; set; }
        public bool IsProperty { get; set; }
        public bool IsPublic { get; set; }
        public bool IsVirtual { get; set; }
        public string JsonPropertyName { get; set; }
        public string PropertyName { get; set; }
    }

    public sealed class JsonPropertyInfo
    {
        [Runtime.CompilerServices.IllvmNonOwning]
        private readonly JsonSerializerOptions _options;

        internal JsonPropertyInfo(Type propertyType, string name, Type declaringType, JsonSerializerOptions options)
        {
            PropertyType = propertyType;
            Name = name;
            DeclaringType = declaringType;
            _options = options;
        }

        public Action<object, object> Set { get; set; }
        public Func<object, object, bool> ShouldSerialize { get; set; }
        public Func<object, object> Get { get; set; }
        internal string MemberName { get; set; }
        public JsonNumberHandling? NumberHandling { get; set; }
        public JsonObjectCreationHandling? ObjectCreationHandling { get; set; }
        public JsonSerializerOptions Options => _options;
        public JsonConverter CustomConverter { get; set; }
        public JsonParameterInfo AssociatedParameter { get; internal set; }
        public Type DeclaringType { get; }
        public Type PropertyType { get; }
        public bool IsExtensionData { get; set; }
        public bool IsGetNullable { get; set; }
        public bool IsRequired { get; set; }
        public bool IsSetNullable { get; set; }
        public int Order { get; set; }
        public string Name { get; set; }
    }

    public sealed class JsonObjectInfoValues<T>
    {
        public JsonObjectInfoValues() { }

        public Action<Utf8JsonWriter, T> SerializeHandler { get; set; }
        public Func<JsonSerializerContext, JsonPropertyInfo[]> PropertyMetadataInitializer { get; set; }
        public Func<JsonParameterInfoValues[]> ConstructorParameterMetadataInitializer { get; set; }
        public Func<T> ObjectCreator { get; set; }
        public Func<object[], T> ObjectWithParameterizedConstructorCreator { get; set; }
        public JsonNumberHandling NumberHandling { get; set; }
        public JsonTypeClassifierFactory TypeClassifierFactory { get; set; }
        public JsonPolymorphismOptions PolymorphismOptions { get; set; }
    }

    public sealed class JsonCollectionInfoValues<TCollection>
    {
        public JsonCollectionInfoValues() { }

        public Action<Utf8JsonWriter, TCollection> SerializeHandler { get; set; }
        public Func<TCollection> ObjectCreator { get; set; }
        public JsonNumberHandling NumberHandling { get; set; }
        public JsonTypeClassifierFactory TypeClassifierFactory { get; set; }
        public JsonPolymorphismOptions PolymorphismOptions { get; set; }
        public JsonTypeInfo ElementInfo { get; set; }
        public JsonTypeInfo KeyInfo { get; set; }
    }

    public sealed class JsonUnionInfoValues<T>
    {
        public JsonUnionInfoValues() { }

        public IList<JsonUnionCaseInfo> UnionCases { get; set; }
        public Func<Type, object, T> UnionConstructor { get; set; }
        public Func<T, ValueTuple<Type, object>> UnionDeconstructor { get; set; }
        public JsonTypeClassifier TypeClassifier { get; set; }
        public JsonTypeClassifierFactory TypeClassifierFactory { get; set; }
    }

    public abstract class JsonTypeInfo
    {
        private readonly List<JsonPropertyInfo> _properties = new List<JsonPropertyInfo>();
        private readonly List<JsonUnionCaseInfo> _unionCases = new List<JsonUnionCaseInfo>();
        private bool _isReadOnly;
        // 元数据由 JsonSerializerOptions 拥有；此回指不增加引用，避免静态默认选项与缓存形成 ARC 环。
        [Runtime.CompilerServices.IllvmNonOwning]
        private readonly JsonSerializerOptions _options;

        internal JsonTypeInfo(Type type, JsonSerializerOptions options, JsonTypeInfoKind kind, JsonConverter converter)
        {
            Type = type;
            _options = options;
            Kind = kind;
            Converter = converter;
        }

        public Action<object> OnDeserialized { get; set; }
        public Action<object> OnDeserializing { get; set; }
        public Action<object> OnSerialized { get; set; }
        public Action<object> OnSerializing { get; set; }
        public IList<JsonPropertyInfo> Properties => _properties;
        public IList<JsonUnionCaseInfo> UnionCases => _unionCases;
        public Func<Type, object, object> UnionConstructor { get; set; }
        public Func<object, ValueTuple<Type, object>> UnionDeconstructor { get; set; }
        public Func<object> CreateObject { get; set; }
        public JsonNumberHandling? NumberHandling { get; set; }
        public JsonObjectCreationHandling? PreferredPropertyObjectCreationHandling { get; set; }
        public JsonUnmappedMemberHandling? UnmappedMemberHandling { get; set; }
        public JsonSerializerOptions Options => _options;
        public JsonConverter Converter { get; }
        public JsonTypeClassifier TypeClassifier { get; set; }
        public IJsonTypeInfoResolver OriginatingResolver { get; set; }
        public JsonPolymorphismOptions PolymorphismOptions { get; set; }
        public JsonTypeInfoKind Kind { get; }
        internal ConstructorInfo Constructor { get; set; }
        internal ParameterInfo[] ConstructorParameters { get; set; }
        public Type ElementType { get; internal set; }
        public Type KeyType { get; internal set; }
        public Type Type { get; }
        public bool IsReadOnly => _isReadOnly;

        public void MakeReadOnly() => _isReadOnly = true;

        public JsonPropertyInfo CreateJsonPropertyInfo(Type propertyType, string name)
        {
            if (propertyType == null) throw new ArgumentNullException("propertyType");
            if (name == null) throw new ArgumentNullException("name");
            return new JsonPropertyInfo(propertyType, name, Type, Options);
        }

        public static JsonTypeInfo CreateJsonTypeInfo(Type type, JsonSerializerOptions options)
        {
            if (type == null) throw new ArgumentNullException("type");
            if (options == null) throw new ArgumentNullException("options");
            return new ConcreteJsonTypeInfo(type, options, JsonTypeInfoKind.Object, options.GetConverter(type));
        }

        public static JsonTypeInfo<T> CreateJsonTypeInfo<T>(JsonSerializerOptions options)
        {
            if (options == null) throw new ArgumentNullException("options");
            return new JsonTypeInfo<T>(options, JsonTypeInfoKind.Object, options.GetConverter(typeof(T)));
        }

        private sealed class ConcreteJsonTypeInfo : JsonTypeInfo
        {
            public ConcreteJsonTypeInfo(Type type, JsonSerializerOptions options, JsonTypeInfoKind kind, JsonConverter converter)
                : base(type, options, kind, converter) { }
        }
    }

    public sealed class JsonTypeInfo<T> : JsonTypeInfo
    {
        internal JsonTypeInfo(JsonSerializerOptions options, JsonTypeInfoKind kind, JsonConverter converter)
            : base(typeof(T), options, kind, converter) { }

        public Action<Utf8JsonWriter, T> SerializeHandler { get; internal set; }
        public new Func<Type, object, T> UnionConstructor { get; set; }
        public new Func<T, ValueTuple<Type, object>> UnionDeconstructor { get; set; }
        public new Func<T> CreateObject { get; set; }
    }

    public static class JsonMetadataServices
    {
        private static readonly JsonConverter<bool> s_booleanConverter = new BoolConverter();
        private static readonly JsonConverter<byte> s_byteConverter = new ByteConverterImpl();
        private static readonly JsonConverter<byte[]> s_byteArrayConverter = new ByteArrayConverterImpl();
        private static readonly JsonConverter<sbyte> s_sbyteConverter = new SByteConverterImpl();
        private static readonly JsonConverter<short> s_int16Converter = new Int16ConverterImpl();
        private static readonly JsonConverter<ushort> s_uint16Converter = new UInt16ConverterImpl();
        private static readonly JsonConverter<int> s_int32Converter = new Int32ConverterImpl();
        private static readonly JsonConverter<uint> s_uint32Converter = new UInt32ConverterImpl();
        private static readonly JsonConverter<long> s_int64Converter = new Int64ConverterImpl();
        private static readonly JsonConverter<ulong> s_uint64Converter = new UInt64ConverterImpl();
        private static readonly JsonConverter<float> s_singleConverter = new SingleConverterImpl();
        private static readonly JsonConverter<double> s_doubleConverter = new DoubleConverterImpl();
        private static readonly JsonConverter<decimal> s_decimalConverter = new DecimalConverterImpl();
        private static readonly JsonConverter<char> s_charConverter = new CharConverterImpl();
        private static readonly JsonConverter<string> s_stringConverter = new StringConverterImpl();
        private static readonly JsonConverter<Guid> s_guidConverter = new GuidConverterImpl();
        private static readonly JsonConverter<DateTime> s_dateTimeConverter = new DateTimeConverterImpl();
        private static readonly JsonConverter<DateTimeOffset> s_dateTimeOffsetConverter = new DateTimeOffsetConverterImpl();
        private static readonly JsonConverter<DateOnly> s_dateOnlyConverter = new UnsupportedConverter<DateOnly>();
        private static readonly JsonConverter<TimeOnly> s_timeOnlyConverter = new UnsupportedConverter<TimeOnly>();
        private static readonly JsonConverter<TimeSpan> s_timeSpanConverter = new UnsupportedConverter<TimeSpan>();
        private static readonly JsonConverter<Half> s_halfConverter = new UnsupportedConverter<Half>();
        private static readonly JsonConverter<Int128> s_int128Converter = new UnsupportedConverter<Int128>();
        private static readonly JsonConverter<UInt128> s_uint128Converter = new UnsupportedConverter<UInt128>();
        private static readonly JsonConverter<Numerics.BFloat16> s_bfloat16Converter = new UnsupportedConverter<Numerics.BFloat16>();
        private static readonly JsonConverter<Numerics.Decimal32> s_decimal32Converter = new UnsupportedConverter<Numerics.Decimal32>();
        private static readonly JsonConverter<Numerics.Decimal64> s_decimal64Converter = new UnsupportedConverter<Numerics.Decimal64>();
        private static readonly JsonConverter<Numerics.Decimal128> s_decimal128Converter = new UnsupportedConverter<Numerics.Decimal128>();
        private static readonly JsonConverter<Memory<byte>> s_memoryByteConverter = new UnsupportedConverter<Memory<byte>>();
        private static readonly JsonConverter<ReadOnlyMemory<byte>> s_readOnlyMemoryByteConverter = new UnsupportedConverter<ReadOnlyMemory<byte>>();
        private static readonly JsonConverter<Uri> s_uriConverter = new UriConverterImpl();
        private static readonly JsonConverter<Version> s_versionConverter = new UnsupportedConverter<Version>();
        private static readonly JsonConverter<object> s_objectConverter = new UnsupportedConverter<object>();
        private static readonly JsonConverter<JsonDocument> s_jsonDocumentConverter = new JsonDocumentConverterImpl();
        private static readonly JsonConverter<JsonElement> s_jsonElementConverter = new JsonElementConverterImpl();
        private static readonly JsonConverter<JsonNode> s_jsonNodeConverter = new JsonNodeConverterImpl<JsonNode>();
        private static readonly JsonConverter<JsonObject> s_jsonObjectConverter = new JsonNodeConverterImpl<JsonObject>();
        private static readonly JsonConverter<JsonArray> s_jsonArrayConverter = new JsonNodeConverterImpl<JsonArray>();
        private static readonly JsonConverter<JsonValue> s_jsonValueConverter = new JsonNodeConverterImpl<JsonValue>();

        public static JsonConverter<DateOnly> DateOnlyConverter => s_dateOnlyConverter;
        public static JsonConverter<DateTime> DateTimeConverter => s_dateTimeConverter;
        public static JsonConverter<DateTimeOffset> DateTimeOffsetConverter => s_dateTimeOffsetConverter;
        public static JsonConverter<Guid> GuidConverter => s_guidConverter;
        public static JsonConverter<Half> HalfConverter => s_halfConverter;
        public static JsonConverter<Int128> Int128Converter => s_int128Converter;
        public static JsonConverter<Memory<byte>> MemoryByteConverter => s_memoryByteConverter;
        public static JsonConverter<Numerics.BFloat16> BFloat16Converter => s_bfloat16Converter;
        public static JsonConverter<Numerics.Decimal32> Decimal32Converter => s_decimal32Converter;
        public static JsonConverter<Numerics.Decimal64> Decimal64Converter => s_decimal64Converter;
        public static JsonConverter<Numerics.Decimal128> Decimal128Converter => s_decimal128Converter;
        public static JsonConverter<ReadOnlyMemory<byte>> ReadOnlyMemoryByteConverter => s_readOnlyMemoryByteConverter;
        public static JsonConverter<JsonDocument> JsonDocumentConverter => s_jsonDocumentConverter;
        public static JsonConverter<JsonElement> JsonElementConverter => s_jsonElementConverter;
        public static JsonConverter<JsonArray> JsonArrayConverter => s_jsonArrayConverter;
        public static JsonConverter<JsonNode> JsonNodeConverter => s_jsonNodeConverter;
        public static JsonConverter<JsonObject> JsonObjectConverter => s_jsonObjectConverter;
        public static JsonConverter<JsonValue> JsonValueConverter => s_jsonValueConverter;
        public static JsonConverter<TimeOnly> TimeOnlyConverter => s_timeOnlyConverter;
        public static JsonConverter<TimeSpan> TimeSpanConverter => s_timeSpanConverter;
        public static JsonConverter<UInt128> UInt128Converter => s_uint128Converter;
        public static JsonConverter<Uri> UriConverter => s_uriConverter;
        public static JsonConverter<Version> VersionConverter => s_versionConverter;
        public static JsonConverter<bool> BooleanConverter => s_booleanConverter;
        public static JsonConverter<byte> ByteConverter => s_byteConverter;
        public static JsonConverter<byte[]> ByteArrayConverter => s_byteArrayConverter;
        public static JsonConverter<char> CharConverter => s_charConverter;
        public static JsonConverter<decimal> DecimalConverter => s_decimalConverter;
        public static JsonConverter<double> DoubleConverter => s_doubleConverter;
        public static JsonConverter<float> SingleConverter => s_singleConverter;
        public static JsonConverter<int> Int32Converter => s_int32Converter;
        public static JsonConverter<long> Int64Converter => s_int64Converter;
        public static JsonConverter<object> ObjectConverter => s_objectConverter;
        public static JsonConverter<sbyte> SByteConverter => s_sbyteConverter;
        public static JsonConverter<short> Int16Converter => s_int16Converter;
        public static JsonConverter<string> StringConverter => s_stringConverter;
        public static JsonConverter<uint> UInt32Converter => s_uint32Converter;
        public static JsonConverter<ulong> UInt64Converter => s_uint64Converter;
        public static JsonConverter<ushort> UInt16Converter => s_uint16Converter;

        public static JsonConverter<T?> GetNullableConverter<T>(JsonSerializerOptions options) where T : struct
            => new NullableConverter<T>(options != null ? options.GetConverter(typeof(T)) as JsonConverter<T> : null);

        public static JsonConverter<T?> GetNullableConverter<T>(JsonTypeInfo<T> underlyingTypeInfo) where T : struct
            => new NullableConverter<T>(underlyingTypeInfo != null ? underlyingTypeInfo.Converter as JsonConverter<T> : null);

        public static JsonConverter<T> GetEnumConverter<T>(JsonSerializerOptions options) where T : struct, Enum
            => new EnumConverter<T>();

        public static JsonConverter<T> GetUnsupportedTypeConverter<T>() => new UnsupportedConverter<T>();

        public static JsonPropertyInfo CreatePropertyInfo<T>(JsonSerializerOptions options, JsonPropertyInfoValues<T> propertyInfo)
        {
            if (propertyInfo == null) throw new ArgumentNullException("propertyInfo");
            string name = propertyInfo.JsonPropertyName ?? propertyInfo.PropertyName ?? string.Empty;
            var info = new JsonPropertyInfo(typeof(T), name, propertyInfo.DeclaringType, options)
            {
                CustomConverter = propertyInfo.Converter,
                IsExtensionData = propertyInfo.IsExtensionData,
                NumberHandling = propertyInfo.NumberHandling
            };
            if (propertyInfo.Getter != null)
                info.Get = obj => propertyInfo.Getter(obj);
            if (propertyInfo.Setter != null)
                info.Set = (obj, val) => propertyInfo.Setter(obj, val is T typed ? typed : default);
            return info;
        }

        public static JsonTypeInfo<T> CreateObjectInfo<T>(JsonSerializerOptions options, JsonObjectInfoValues<T> objectInfo)
        {
            var info = new JsonTypeInfo<T>(options, JsonTypeInfoKind.Object, null);
            if (objectInfo != null)
            {
                info.SerializeHandler = objectInfo.SerializeHandler;
                info.CreateObject = objectInfo.ObjectCreator;
                info.NumberHandling = objectInfo.NumberHandling;
                info.PolymorphismOptions = objectInfo.PolymorphismOptions;
            }
            return info;
        }

        public static JsonTypeInfo<T> CreateValueInfo<T>(JsonSerializerOptions options, JsonConverter converter)
            => new JsonTypeInfo<T>(options, JsonTypeInfoKind.None, converter);

        public static JsonTypeInfo<T> CreateUnionInfo<T>(JsonSerializerOptions options, JsonUnionInfoValues<T> unionInfo)
        {
            var info = new JsonTypeInfo<T>(options, JsonTypeInfoKind.Union, null);
            if (unionInfo != null)
            {
                info.UnionConstructor = unionInfo.UnionConstructor;
                info.UnionDeconstructor = unionInfo.UnionDeconstructor;
                info.TypeClassifier = unionInfo.TypeClassifier;
                if (unionInfo.UnionCases != null)
                {
                    for (int i = 0; i < unionInfo.UnionCases.Count; i++)
                        info.UnionCases.Add(unionInfo.UnionCases[i]);
                }
            }
            return info;
        }

        private static JsonTypeInfo<TCollection> CreateCollectionInfo<TCollection>(JsonSerializerOptions options, JsonTypeInfoKind kind, JsonCollectionInfoValues<TCollection> collectionInfo, Type elementType, Type keyType = null)
        {
            var info = new JsonTypeInfo<TCollection>(options, kind, null)
            {
                ElementType = elementType,
                KeyType = keyType
            };
            if (collectionInfo != null)
            {
                info.SerializeHandler = collectionInfo.SerializeHandler;
                info.CreateObject = collectionInfo.ObjectCreator;
                info.NumberHandling = collectionInfo.NumberHandling;
                info.PolymorphismOptions = collectionInfo.PolymorphismOptions;
            }
            return info;
        }

        public static JsonTypeInfo<TElement[]> CreateArrayInfo<TElement>(JsonSerializerOptions options, JsonCollectionInfoValues<TElement[]> collectionInfo)
            => CreateCollectionInfo(options, JsonTypeInfoKind.Enumerable, collectionInfo, typeof(TElement));

        public static JsonTypeInfo<TCollection> CreateListInfo<TCollection, TElement>(JsonSerializerOptions options, JsonCollectionInfoValues<TCollection> collectionInfo)
            => CreateCollectionInfo(options, JsonTypeInfoKind.Enumerable, collectionInfo, typeof(TElement));

        public static JsonTypeInfo<TCollection> CreateICollectionInfo<TCollection, TElement>(JsonSerializerOptions options, JsonCollectionInfoValues<TCollection> collectionInfo)
            => CreateCollectionInfo(options, JsonTypeInfoKind.Enumerable, collectionInfo, typeof(TElement));

        public static JsonTypeInfo<TCollection> CreateIEnumerableInfo<TCollection, TElement>(JsonSerializerOptions options, JsonCollectionInfoValues<TCollection> collectionInfo)
            => CreateCollectionInfo(options, JsonTypeInfoKind.Enumerable, collectionInfo, typeof(TElement));

        public static JsonTypeInfo<TCollection> CreateIEnumerableInfo<TCollection>(JsonSerializerOptions options, JsonCollectionInfoValues<TCollection> collectionInfo)
            => CreateCollectionInfo(options, JsonTypeInfoKind.Enumerable, collectionInfo, typeof(object));

        public static JsonTypeInfo<TCollection> CreateIListInfo<TCollection, TElement>(JsonSerializerOptions options, JsonCollectionInfoValues<TCollection> collectionInfo)
            => CreateCollectionInfo(options, JsonTypeInfoKind.Enumerable, collectionInfo, typeof(TElement));

        public static JsonTypeInfo<TCollection> CreateIListInfo<TCollection>(JsonSerializerOptions options, JsonCollectionInfoValues<TCollection> collectionInfo)
            => CreateCollectionInfo(options, JsonTypeInfoKind.Enumerable, collectionInfo, typeof(object));

        public static JsonTypeInfo<TCollection> CreateISetInfo<TCollection, TElement>(JsonSerializerOptions options, JsonCollectionInfoValues<TCollection> collectionInfo)
            => CreateCollectionInfo(options, JsonTypeInfoKind.Enumerable, collectionInfo, typeof(TElement));

        public static JsonTypeInfo<TCollection> CreateIReadOnlySetInfo<TCollection, TElement>(JsonSerializerOptions options, JsonCollectionInfoValues<TCollection> collectionInfo)
            => CreateCollectionInfo(options, JsonTypeInfoKind.Enumerable, collectionInfo, typeof(TElement));

        public static JsonTypeInfo<TCollection> CreateQueueInfo<TCollection, TElement>(JsonSerializerOptions options, JsonCollectionInfoValues<TCollection> collectionInfo)
            => CreateCollectionInfo(options, JsonTypeInfoKind.Enumerable, collectionInfo, typeof(TElement));

        public static JsonTypeInfo<TCollection> CreateQueueInfo<TCollection>(JsonSerializerOptions options, JsonCollectionInfoValues<TCollection> collectionInfo, Action<TCollection, object> addFunc)
            => CreateCollectionInfo(options, JsonTypeInfoKind.Enumerable, collectionInfo, typeof(object));

        public static JsonTypeInfo<TCollection> CreateStackInfo<TCollection, TElement>(JsonSerializerOptions options, JsonCollectionInfoValues<TCollection> collectionInfo)
            => CreateCollectionInfo(options, JsonTypeInfoKind.Enumerable, collectionInfo, typeof(TElement));

        public static JsonTypeInfo<TCollection> CreateStackInfo<TCollection>(JsonSerializerOptions options, JsonCollectionInfoValues<TCollection> collectionInfo, Action<TCollection, object> addFunc)
            => CreateCollectionInfo(options, JsonTypeInfoKind.Enumerable, collectionInfo, typeof(object));

        public static JsonTypeInfo<TCollection> CreateConcurrentQueueInfo<TCollection, TElement>(JsonSerializerOptions options, JsonCollectionInfoValues<TCollection> collectionInfo)
            => CreateCollectionInfo(options, JsonTypeInfoKind.Enumerable, collectionInfo, typeof(TElement));

        public static JsonTypeInfo<TCollection> CreateConcurrentStackInfo<TCollection, TElement>(JsonSerializerOptions options, JsonCollectionInfoValues<TCollection> collectionInfo)
            => CreateCollectionInfo(options, JsonTypeInfoKind.Enumerable, collectionInfo, typeof(TElement));

        public static JsonTypeInfo<TCollection> CreateIAsyncEnumerableInfo<TCollection, TElement>(JsonSerializerOptions options, JsonCollectionInfoValues<TCollection> collectionInfo)
            => CreateCollectionInfo(options, JsonTypeInfoKind.Enumerable, collectionInfo, typeof(TElement));

        public static JsonTypeInfo<Memory<TElement>> CreateMemoryInfo<TElement>(JsonSerializerOptions options, JsonCollectionInfoValues<Memory<TElement>> collectionInfo)
            => CreateCollectionInfo(options, JsonTypeInfoKind.Enumerable, collectionInfo, typeof(TElement));

        public static JsonTypeInfo<ReadOnlyMemory<TElement>> CreateReadOnlyMemoryInfo<TElement>(JsonSerializerOptions options, JsonCollectionInfoValues<ReadOnlyMemory<TElement>> collectionInfo)
            => CreateCollectionInfo(options, JsonTypeInfoKind.Enumerable, collectionInfo, typeof(TElement));

        public static JsonTypeInfo<TCollection> CreateImmutableEnumerableInfo<TCollection, TElement>(JsonSerializerOptions options, JsonCollectionInfoValues<TCollection> collectionInfo, Func<IEnumerable<TElement>, TCollection> createRangeFunc)
            => CreateCollectionInfo(options, JsonTypeInfoKind.Enumerable, collectionInfo, typeof(TElement));

        public static JsonTypeInfo<TCollection> CreateDictionaryInfo<TCollection, TKey, TValue>(JsonSerializerOptions options, JsonCollectionInfoValues<TCollection> collectionInfo)
            => CreateCollectionInfo(options, JsonTypeInfoKind.Dictionary, collectionInfo, typeof(TValue), typeof(TKey));

        public static JsonTypeInfo<TCollection> CreateIDictionaryInfo<TCollection, TKey, TValue>(JsonSerializerOptions options, JsonCollectionInfoValues<TCollection> collectionInfo)
            => CreateCollectionInfo(options, JsonTypeInfoKind.Dictionary, collectionInfo, typeof(TValue), typeof(TKey));

        public static JsonTypeInfo<TCollection> CreateIDictionaryInfo<TCollection>(JsonSerializerOptions options, JsonCollectionInfoValues<TCollection> collectionInfo)
            => CreateCollectionInfo(options, JsonTypeInfoKind.Dictionary, collectionInfo, typeof(object), typeof(string));

        public static JsonTypeInfo<TCollection> CreateIReadOnlyDictionaryInfo<TCollection, TKey, TValue>(JsonSerializerOptions options, JsonCollectionInfoValues<TCollection> collectionInfo)
            => CreateCollectionInfo(options, JsonTypeInfoKind.Dictionary, collectionInfo, typeof(TValue), typeof(TKey));

        public static JsonTypeInfo<TCollection> CreateImmutableDictionaryInfo<TCollection, TKey, TValue>(JsonSerializerOptions options, JsonCollectionInfoValues<TCollection> collectionInfo, Func<IEnumerable<KeyValuePair<TKey, TValue>>, TCollection> createRangeFunc)
            => CreateCollectionInfo(options, JsonTypeInfoKind.Dictionary, collectionInfo, typeof(TValue), typeof(TKey));

        // Built-in converter implementations
        private sealed class BoolConverter : JsonConverter<bool>
        {
            public override bool Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetBoolean();
            public override void Write(Utf8JsonWriter writer, bool value, JsonSerializerOptions options) => writer.WriteBooleanValue(value);
        }

        private sealed class ByteConverterImpl : JsonConverter<byte>
        {
            public override byte Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetByte();
            public override void Write(Utf8JsonWriter writer, byte value, JsonSerializerOptions options) => writer.WriteNumberValue(value);
        }

        private sealed class ByteArrayConverterImpl : JsonConverter<byte[]>
        {
            public override byte[] Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetBytesFromBase64();
            public override void Write(Utf8JsonWriter writer, byte[] value, JsonSerializerOptions options)
            {
                if (value == null) writer.WriteNullValue();
                else writer.WriteBase64StringValue(value);
            }
        }

        private sealed class SByteConverterImpl : JsonConverter<sbyte>
        {
            public override sbyte Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetSByte();
            public override void Write(Utf8JsonWriter writer, sbyte value, JsonSerializerOptions options) => writer.WriteNumberValue(value);
        }

        private sealed class Int16ConverterImpl : JsonConverter<short>
        {
            public override short Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetInt16();
            public override void Write(Utf8JsonWriter writer, short value, JsonSerializerOptions options) => writer.WriteNumberValue(value);
        }

        private sealed class UInt16ConverterImpl : JsonConverter<ushort>
        {
            public override ushort Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetUInt16();
            public override void Write(Utf8JsonWriter writer, ushort value, JsonSerializerOptions options) => writer.WriteNumberValue(value);
        }

        private sealed class Int32ConverterImpl : JsonConverter<int>
        {
            public override int Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetInt32();
            public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options) => writer.WriteNumberValue(value);
        }

        private sealed class UInt32ConverterImpl : JsonConverter<uint>
        {
            public override uint Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetUInt32();
            public override void Write(Utf8JsonWriter writer, uint value, JsonSerializerOptions options) => writer.WriteNumberValue(value);
        }

        private sealed class Int64ConverterImpl : JsonConverter<long>
        {
            public override long Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetInt64();
            public override void Write(Utf8JsonWriter writer, long value, JsonSerializerOptions options) => writer.WriteNumberValue(value);
        }

        private sealed class UInt64ConverterImpl : JsonConverter<ulong>
        {
            public override ulong Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetUInt64();
            public override void Write(Utf8JsonWriter writer, ulong value, JsonSerializerOptions options) => writer.WriteNumberValue(value);
        }

        private sealed class SingleConverterImpl : JsonConverter<float>
        {
            public override float Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetSingle();
            public override void Write(Utf8JsonWriter writer, float value, JsonSerializerOptions options) => writer.WriteNumberValue(value);
        }

        private sealed class DoubleConverterImpl : JsonConverter<double>
        {
            public override double Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetDouble();
            public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options) => writer.WriteNumberValue(value);
        }

        private sealed class DecimalConverterImpl : JsonConverter<decimal>
        {
            public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetDecimal();
            public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options) => writer.WriteNumberValue(value);
        }

        private sealed class CharConverterImpl : JsonConverter<char>
        {
            public override char Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                string s = reader.GetString();
                if (string.IsNullOrEmpty(s) || s.Length != 1) throw new JsonException("Expected single char.");
                return s[0];
            }
            public override void Write(Utf8JsonWriter writer, char value, JsonSerializerOptions options) => writer.WriteStringValue(value.ToString());
        }

        private sealed class StringConverterImpl : JsonConverter<string>
        {
            public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetString();
            public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) => writer.WriteStringValue(value);
        }

        private sealed class GuidConverterImpl : JsonConverter<Guid>
        {
            public override Guid Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetGuid();
            public override void Write(Utf8JsonWriter writer, Guid value, JsonSerializerOptions options) => writer.WriteStringValue(value);
        }

        private sealed class DateTimeConverterImpl : JsonConverter<DateTime>
        {
            public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetDateTime();
            public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options) => writer.WriteStringValue(value);
        }

        private sealed class DateTimeOffsetConverterImpl : JsonConverter<DateTimeOffset>
        {
            public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetDateTimeOffset();
            public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) => writer.WriteStringValue(value);
        }

        private sealed class UriConverterImpl : JsonConverter<Uri>
        {
            public override Uri Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                string s = reader.GetString();
                return s == null ? null : new Uri(s, UriKind.RelativeOrAbsolute);
            }
            public override void Write(Utf8JsonWriter writer, Uri value, JsonSerializerOptions options)
            {
                if (value == null) writer.WriteNullValue();
                else writer.WriteStringValue(value.OriginalString);
            }
        }

        private sealed class JsonDocumentConverterImpl : JsonConverter<JsonDocument>
        {
            public override JsonDocument Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => JsonDocument.ParseValue(ref reader);
            public override void Write(Utf8JsonWriter writer, JsonDocument value, JsonSerializerOptions options)
            {
                if (value == null) writer.WriteNullValue();
                else value.WriteTo(writer);
            }
        }

        private sealed class JsonElementConverterImpl : JsonConverter<JsonElement>
        {
            public override JsonElement Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => JsonElement.ParseValue(ref reader);
            public override void Write(Utf8JsonWriter writer, JsonElement value, JsonSerializerOptions options) => value.WriteTo(writer);
        }

        private sealed class JsonNodeConverterImpl<TNode> : JsonConverter<TNode> where TNode : JsonNode
        {
            public override TNode Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                JsonElement el = JsonElement.ParseValue(ref reader);
                return JsonNode.Parse(el.GetRawText()) as TNode;
            }
            public override void Write(Utf8JsonWriter writer, TNode value, JsonSerializerOptions options)
            {
                if (value == null) writer.WriteNullValue();
                else value.WriteTo(writer, options);
            }
        }

        private sealed class NullableConverter<T> : JsonConverter<T?> where T : struct
        {
            private readonly JsonConverter<T> _inner;
            public NullableConverter(JsonConverter<T> inner) { _inner = inner; }
            public override T? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                if (reader.TokenType == JsonTokenType.Null) return null;
                if (_inner == null) throw new NotSupportedException();
                return _inner.Read(ref reader, typeof(T), options);
            }
            public override void Write(Utf8JsonWriter writer, T? value, JsonSerializerOptions options)
            {
                if (!value.HasValue) writer.WriteNullValue();
                else if (_inner != null) _inner.Write(writer, value.Value, options);
                else throw new NotSupportedException();
            }
        }

        private sealed class EnumConverter<T> : JsonConverter<T> where T : struct, Enum
        {
            public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                if (reader.TokenType == JsonTokenType.Number)
                    return EnumBitHelper.FromInt64<T>(reader.GetInt64());
                if (reader.TokenType == JsonTokenType.String && Enum.TryParse<T>(reader.GetString(), true, out T val))
                    return val;
                throw new JsonException("Invalid enum value.");
            }
            public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
            {
                writer.WriteNumberValue(EnumBitHelper.ToInt64(value));
            }
        }

        private sealed class UnsupportedConverter<T> : JsonConverter<T>
        {
            public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => throw new NotSupportedException("Serialization of type " + typeof(T).FullName + " is not supported without a JsonTypeInfo.");
            public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) => throw new NotSupportedException("Serialization of type " + typeof(T).FullName + " is not supported without a JsonTypeInfo.");
        }
    }
}
