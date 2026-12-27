using System.Collections.Generic;
using System.Text.Encodings.Web;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace System.Text.Json
{
    public sealed class JsonSerializerOptions
    {
        private static readonly JsonSerializerOptions s_default = CreateReadOnly(JsonSerializerDefaults.General);
        private static readonly JsonSerializerOptions s_web = CreateReadOnly(JsonSerializerDefaults.Web);
        private static readonly JsonSerializerOptions s_strict = CreateReadOnly(JsonSerializerDefaults.Strict);

        private readonly List<JsonConverter> _converters = new List<JsonConverter>();
        private readonly List<JsonTypeClassifierFactory> _typeClassifiers = new List<JsonTypeClassifierFactory>();
        private readonly List<IJsonTypeInfoResolver> _typeInfoResolverChain = new List<IJsonTypeInfoResolver>();
        private readonly Dictionary<Type, JsonTypeInfo> _typeInfoCache = new Dictionary<Type, JsonTypeInfo>();

        private JavaScriptEncoder _encoder;
        private JsonCommentHandling _readCommentHandling;
        private JsonNamingPolicy _dictionaryKeyPolicy;
        private JsonNamingPolicy _propertyNamingPolicy;
        private JsonIgnoreCondition _defaultIgnoreCondition;
        private JsonNumberHandling _numberHandling;
        private JsonObjectCreationHandling _preferredObjectCreationHandling;
        private JsonUnknownTypeHandling _unknownTypeHandling;
        private JsonUnmappedMemberHandling _unmappedMemberHandling;
        private IJsonTypeInfoResolver _typeInfoResolver;
        private ReferenceHandler _referenceHandler;
        private bool _allowDuplicateProperties = true;
        private bool _allowOutOfOrderMetadataProperties;
        private bool _allowTrailingCommas;
        private bool _ignoreNullValues;
        private bool _ignoreReadOnlyFields;
        private bool _ignoreReadOnlyProperties;
        private bool _includeFields;
        private bool _inferClosedTypePolymorphism;
        private bool _isReadOnly;
        private bool _propertyNameCaseInsensitive;
        private bool _respectNullableAnnotations;
        private bool _respectRequiredConstructorParameters;
        private bool _writeIndented;
        private char _indentCharacter = ' ';
        private int _defaultBufferSize = 16384;
        private int _indentSize = 2;
        private int _maxDepth;
        private string _newLine = "\n";

        public JsonSerializerOptions() { }

        public JsonSerializerOptions(JsonSerializerDefaults defaults)
        {
            if (defaults == JsonSerializerDefaults.Web)
            {
                _propertyNameCaseInsensitive = true;
                _propertyNamingPolicy = JsonNamingPolicy.CamelCase;
                _numberHandling = JsonNumberHandling.AllowReadingFromString;
            }
            else if (defaults == JsonSerializerDefaults.Strict)
            {
                _allowDuplicateProperties = false;
                _respectNullableAnnotations = true;
                _respectRequiredConstructorParameters = true;
                _unmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
            }
        }

        public JsonSerializerOptions(JsonSerializerOptions options)
        {
            if (options == null) throw new ArgumentNullException("options");
            _encoder = options._encoder;
            _readCommentHandling = options._readCommentHandling;
            _dictionaryKeyPolicy = options._dictionaryKeyPolicy;
            _propertyNamingPolicy = options._propertyNamingPolicy;
            _defaultIgnoreCondition = options._defaultIgnoreCondition;
            _numberHandling = options._numberHandling;
            _preferredObjectCreationHandling = options._preferredObjectCreationHandling;
            _unknownTypeHandling = options._unknownTypeHandling;
            _unmappedMemberHandling = options._unmappedMemberHandling;
            _typeInfoResolver = options._typeInfoResolver;
            _referenceHandler = options._referenceHandler;
            _allowDuplicateProperties = options._allowDuplicateProperties;
            _allowOutOfOrderMetadataProperties = options._allowOutOfOrderMetadataProperties;
            _allowTrailingCommas = options._allowTrailingCommas;
            _ignoreNullValues = options._ignoreNullValues;
            _ignoreReadOnlyFields = options._ignoreReadOnlyFields;
            _ignoreReadOnlyProperties = options._ignoreReadOnlyProperties;
            _includeFields = options._includeFields;
            _inferClosedTypePolymorphism = options._inferClosedTypePolymorphism;
            _propertyNameCaseInsensitive = options._propertyNameCaseInsensitive;
            _respectNullableAnnotations = options._respectNullableAnnotations;
            _respectRequiredConstructorParameters = options._respectRequiredConstructorParameters;
            _writeIndented = options._writeIndented;
            _indentCharacter = options._indentCharacter;
            _defaultBufferSize = options._defaultBufferSize;
            _indentSize = options._indentSize;
            _maxDepth = options._maxDepth;
            _newLine = options._newLine;
            for (int i = 0; i < options._converters.Count; i++) _converters.Add(options._converters[i]);
            for (int i = 0; i < options._typeClassifiers.Count; i++) _typeClassifiers.Add(options._typeClassifiers[i]);
            for (int i = 0; i < options._typeInfoResolverChain.Count; i++) _typeInfoResolverChain.Add(options._typeInfoResolverChain[i]);
        }

        private static JsonSerializerOptions CreateReadOnly(JsonSerializerDefaults defaults)
        {
            var opts = new JsonSerializerOptions(defaults);
            opts.MakeReadOnly();
            return opts;
        }

        public static JsonSerializerOptions Default => s_default;
        public static JsonSerializerOptions Web => s_web;
        public static JsonSerializerOptions Strict => s_strict;

        public IList<JsonConverter> Converters => _converters;
        public IList<JsonTypeClassifierFactory> TypeClassifiers => _typeClassifiers;
        public IList<IJsonTypeInfoResolver> TypeInfoResolverChain => _typeInfoResolverChain;

        public JavaScriptEncoder Encoder { get => _encoder; set { VerifyMutable(); _encoder = value; } }
        public JsonCommentHandling ReadCommentHandling { get => _readCommentHandling; set { VerifyMutable(); _readCommentHandling = value; } }
        public JsonNamingPolicy DictionaryKeyPolicy { get => _dictionaryKeyPolicy; set { VerifyMutable(); _dictionaryKeyPolicy = value; } }
        public JsonNamingPolicy PropertyNamingPolicy { get => _propertyNamingPolicy; set { VerifyMutable(); _propertyNamingPolicy = value; } }
        public JsonIgnoreCondition DefaultIgnoreCondition { get => _defaultIgnoreCondition; set { VerifyMutable(); _defaultIgnoreCondition = value; } }
        public JsonNumberHandling NumberHandling { get => _numberHandling; set { VerifyMutable(); _numberHandling = value; } }
        public JsonObjectCreationHandling PreferredObjectCreationHandling { get => _preferredObjectCreationHandling; set { VerifyMutable(); _preferredObjectCreationHandling = value; } }
        public JsonUnknownTypeHandling UnknownTypeHandling { get => _unknownTypeHandling; set { VerifyMutable(); _unknownTypeHandling = value; } }
        public JsonUnmappedMemberHandling UnmappedMemberHandling { get => _unmappedMemberHandling; set { VerifyMutable(); _unmappedMemberHandling = value; } }
        public IJsonTypeInfoResolver TypeInfoResolver
        {
            get => _typeInfoResolver;
            set
            {
                VerifyMutable();
                _typeInfoResolver = value;
                _typeInfoResolverChain.Clear();
                _typeInfoCache.Clear();
                if (value != null) _typeInfoResolverChain.Add(value);
            }
        }
        public ReferenceHandler ReferenceHandler { get => _referenceHandler; set { VerifyMutable(); _referenceHandler = value; } }
        public bool AllowDuplicateProperties { get => _allowDuplicateProperties; set { VerifyMutable(); _allowDuplicateProperties = value; } }
        public bool AllowOutOfOrderMetadataProperties { get => _allowOutOfOrderMetadataProperties; set { VerifyMutable(); _allowOutOfOrderMetadataProperties = value; } }
        public bool AllowTrailingCommas { get => _allowTrailingCommas; set { VerifyMutable(); _allowTrailingCommas = value; } }
        public bool IgnoreNullValues { get => _ignoreNullValues; set { VerifyMutable(); _ignoreNullValues = value; } }
        public bool IgnoreReadOnlyFields { get => _ignoreReadOnlyFields; set { VerifyMutable(); _ignoreReadOnlyFields = value; } }
        public bool IgnoreReadOnlyProperties { get => _ignoreReadOnlyProperties; set { VerifyMutable(); _ignoreReadOnlyProperties = value; } }
        public bool IncludeFields { get => _includeFields; set { VerifyMutable(); _includeFields = value; } }
        public bool InferClosedTypePolymorphism { get => _inferClosedTypePolymorphism; set { VerifyMutable(); _inferClosedTypePolymorphism = value; } }
        public bool IsReadOnly => _isReadOnly;
        public bool PropertyNameCaseInsensitive { get => _propertyNameCaseInsensitive; set { VerifyMutable(); _propertyNameCaseInsensitive = value; } }
        public bool RespectNullableAnnotations { get => _respectNullableAnnotations; set { VerifyMutable(); _respectNullableAnnotations = value; } }
        public bool RespectRequiredConstructorParameters { get => _respectRequiredConstructorParameters; set { VerifyMutable(); _respectRequiredConstructorParameters = value; } }
        public bool WriteIndented { get => _writeIndented; set { VerifyMutable(); _writeIndented = value; } }
        public char IndentCharacter { get => _indentCharacter; set { VerifyMutable(); _indentCharacter = value; } }
        public int DefaultBufferSize { get => _defaultBufferSize; set { VerifyMutable(); _defaultBufferSize = value; } }
        public int IndentSize { get => _indentSize; set { VerifyMutable(); _indentSize = value; } }
        public int MaxDepth { get => _maxDepth; set { VerifyMutable(); _maxDepth = value; } }
        public string NewLine { get => _newLine; set { VerifyMutable(); _newLine = value; } }

        private void VerifyMutable()
        {
            if (_isReadOnly) throw new InvalidOperationException("JsonSerializerOptions instance is read-only.");
            _typeInfoCache.Clear();
        }

        public void MakeReadOnly() => _isReadOnly = true;

        public void MakeReadOnly(bool populateMissingResolver)
        {
            if (populateMissingResolver && _typeInfoResolver == null && _typeInfoResolverChain.Count == 0)
            {
                var resolver = new DefaultJsonTypeInfoResolver();
                _typeInfoResolver = resolver;
                _typeInfoResolverChain.Add(resolver);
            }
            _isReadOnly = true;
        }

        public void AddContext<TContext>() where TContext : JsonSerializerContext, new()
        {
            VerifyMutable();
            var ctx = new TContext();
            _typeInfoResolverChain.Add(ctx);
            if (_typeInfoResolver == null) _typeInfoResolver = ctx;
        }

        public JsonConverter GetConverter(Type typeToConvert)
        {
            if (typeToConvert == null) throw new ArgumentNullException("typeToConvert");
            for (int i = 0; i < _converters.Count; i++)
            {
                JsonConverter conv = _converters[i];
                if (conv != null && conv.CanConvert(typeToConvert))
                {
                    if (conv is JsonConverterFactory factory)
                        return factory.CreateConverter(typeToConvert, this);
                    return conv;
                }
            }
            return null;
        }

        public JsonTypeInfo GetTypeInfo(Type type)
        {
            if (!TryGetTypeInfo(type, out JsonTypeInfo info))
                throw new NotSupportedException("JsonTypeInfo metadata is not available for type " + (type != null ? type.FullName : "null") + ".");
            return info;
        }

        public JsonTypeInfo<T> GetTypeInfo<T>()
        {
            return (JsonTypeInfo<T>)GetTypeInfo(typeof(T));
        }

        public bool TryGetTypeInfo(Type type, out JsonTypeInfo typeInfo)
        {
            if (type == null) throw new ArgumentNullException("type");
            if (_typeInfoCache.TryGetValue(type, out typeInfo) && typeInfo != null) return true;
            if (_typeInfoResolver == null && _typeInfoResolverChain.Count == 0)
            {
                var defaultResolver = new DefaultJsonTypeInfoResolver();
                _typeInfoResolver = defaultResolver;
                _typeInfoResolverChain.Add(defaultResolver);
            }
            if (_typeInfoResolver != null)
            {
                typeInfo = _typeInfoResolver.GetTypeInfo(type, this);
                if (typeInfo != null) { _typeInfoCache[type] = typeInfo; return true; }
            }
            for (int i = 0; i < _typeInfoResolverChain.Count; i++)
            {
                IJsonTypeInfoResolver r = _typeInfoResolverChain[i];
                if (r != null)
                {
                    typeInfo = r.GetTypeInfo(type, this);
                    if (typeInfo != null) { _typeInfoCache[type] = typeInfo; return true; }
                }
            }
            typeInfo = null;
            return false;
        }

        public bool TryGetTypeInfo<T>(out JsonTypeInfo<T> typeInfo)
        {
            if (TryGetTypeInfo(typeof(T), out JsonTypeInfo untyped) && untyped is JsonTypeInfo<T> typed)
            {
                typeInfo = typed;
                return true;
            }
            typeInfo = null;
            return false;
        }
    }
}

namespace System.Text.Json.Serialization
{
    public abstract class JsonSerializerContext : IJsonTypeInfoResolver
    {
        private readonly JsonSerializerOptions _options;

        protected JsonSerializerContext() : this(null) { }

        protected JsonSerializerContext(JsonSerializerOptions options)
        {
            _options = options ?? new JsonSerializerOptions();
        }

        public JsonSerializerOptions Options => _options;

        protected virtual JsonSerializerOptions GeneratedSerializerOptions => _options;

        public virtual JsonTypeInfo GetTypeInfo(Type type) => null;

        JsonTypeInfo IJsonTypeInfoResolver.GetTypeInfo(Type type, JsonSerializerOptions options) => GetTypeInfo(type);
    }
}
