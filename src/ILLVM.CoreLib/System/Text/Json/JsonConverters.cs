using System.Collections.Generic;
using System.Text.Json.Serialization.Metadata;

namespace System.Text.Json.Serialization
{
    public abstract class JsonConverter
    {
        internal JsonConverter() { }

        public virtual Type Type => null;
        public abstract bool CanConvert(Type typeToConvert);
    }

    public abstract class JsonConverter<T> : JsonConverter
    {
        protected JsonConverter() { }

        public override Type Type => typeof(T);
        public virtual bool HandleNull => false;

        public override bool CanConvert(Type typeToConvert) => typeToConvert == typeof(T);

        public abstract T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options);
        public abstract void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options);

        public virtual T ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            throw new NotSupportedException();
        }

        public virtual void WriteAsPropertyName(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        {
            throw new NotSupportedException();
        }
    }

    public abstract class JsonConverterFactory : JsonConverter
    {
        protected JsonConverterFactory() { }

        public override Type Type => null;

        public abstract JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options);
    }

    public class JsonStringEnumConverter : JsonConverterFactory
    {
        private readonly JsonNamingPolicy _namingPolicy;
        private readonly bool _allowIntegerValues;

        public JsonStringEnumConverter() : this(null, true) { }

        public JsonStringEnumConverter(JsonNamingPolicy namingPolicy = null, bool allowIntegerValues = true)
        {
            _namingPolicy = namingPolicy;
            _allowIntegerValues = allowIntegerValues;
        }

        public sealed override bool CanConvert(Type typeToConvert) => typeToConvert != null && typeToConvert.IsEnum;

        public sealed override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
        {
            return null;
        }
    }

    public class JsonStringEnumConverter<TEnum> : JsonConverterFactory where TEnum : struct, Enum
    {
        private readonly JsonNamingPolicy _namingPolicy;
        private readonly bool _allowIntegerValues;

        public JsonStringEnumConverter() : this(null, true) { }

        public JsonStringEnumConverter(JsonNamingPolicy namingPolicy = null, bool allowIntegerValues = true)
        {
            _namingPolicy = namingPolicy;
            _allowIntegerValues = allowIntegerValues;
        }

        public sealed override bool CanConvert(Type typeToConvert) => typeToConvert == typeof(TEnum);

        public sealed override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
        {
            return new EnumStringConverter(_namingPolicy, _allowIntegerValues);
        }

        private sealed class EnumStringConverter : JsonConverter<TEnum>
        {
            private readonly JsonNamingPolicy _namingPolicy;
            private readonly bool _allowIntegerValues;

            public EnumStringConverter(JsonNamingPolicy namingPolicy, bool allowIntegerValues)
            {
                _namingPolicy = namingPolicy;
                _allowIntegerValues = allowIntegerValues;
            }

            public override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                if (reader.TokenType == JsonTokenType.String)
                {
                    string s = reader.GetString();
                    if (Enum.TryParse<TEnum>(s, ignoreCase: true, out TEnum parsed))
                        return parsed;
                    throw new JsonException("Unable to convert string to enum " + typeof(TEnum).Name);
                }
                if (reader.TokenType == JsonTokenType.Number && _allowIntegerValues)
                {
                    long val = reader.GetInt64();
                    return EnumBitHelper.FromInt64<TEnum>(val);
                }
                throw new JsonException("Unexpected token for enum " + typeof(TEnum).Name);
            }

            public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options)
            {
                string name = value.ToString();
                if (_namingPolicy != null) name = _namingPolicy.ConvertName(name);
                writer.WriteStringValue(name);
            }
        }
    }

    public class JsonNumberEnumConverter<TEnum> : JsonConverterFactory where TEnum : struct, Enum
    {
        public JsonNumberEnumConverter() { }

        public sealed override bool CanConvert(Type typeToConvert) => typeToConvert == typeof(TEnum);

        public sealed override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
        {
            return new EnumNumberConverter();
        }

        private sealed class EnumNumberConverter : JsonConverter<TEnum>
        {
            public override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                if (reader.TokenType == JsonTokenType.Number)
                {
                    long val = reader.GetInt64();
                    return EnumBitHelper.FromInt64<TEnum>(val);
                }
                throw new JsonException("Unexpected token for numeric enum " + typeof(TEnum).Name);
            }

            public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options)
            {
                writer.WriteNumberValue(EnumBitHelper.ToInt64(value));
            }
        }
    }

    public abstract class ReferenceResolver
    {
        protected ReferenceResolver() { }

        public abstract void AddReference(string referenceId, object value);
        public abstract string GetReference(object value, out bool alreadyExists);
        public abstract object ResolveReference(string referenceId);
    }

    public abstract class ReferenceHandler
    {
        private static readonly ReferenceHandler s_preserve = new PreserveReferenceHandler();
        private static readonly ReferenceHandler s_ignoreCycles = new IgnoreCyclesReferenceHandler();

        protected ReferenceHandler() { }

        public static ReferenceHandler Preserve => s_preserve;
        public static ReferenceHandler IgnoreCycles => s_ignoreCycles;

        public abstract ReferenceResolver CreateResolver();

        private sealed class PreserveReferenceHandler : ReferenceHandler
        {
            public override ReferenceResolver CreateResolver() => new DefaultReferenceResolver();
        }

        private sealed class IgnoreCyclesReferenceHandler : ReferenceHandler
        {
            public override ReferenceResolver CreateResolver() => new DefaultReferenceResolver();
        }

        private sealed class DefaultReferenceResolver : ReferenceResolver
        {
            private readonly Dictionary<string, object> _idToObj = new Dictionary<string, object>(StringComparer.Ordinal);
            private readonly Dictionary<object, string> _objToId = new Dictionary<object, string>(ReferenceEqualityComparer.Instance);
            private int _count;

            public override void AddReference(string referenceId, object value)
            {
                _idToObj[referenceId] = value;
                if (value != null) _objToId[value] = referenceId;
            }

            public override string GetReference(object value, out bool alreadyExists)
            {
                if (value != null && _objToId.TryGetValue(value, out string existing))
                {
                    alreadyExists = true;
                    return existing;
                }
                alreadyExists = false;
                _count++;
                string id = _count.ToString();
                if (value != null)
                {
                    _objToId[value] = id;
                    _idToObj[id] = value;
                }
                return id;
            }

            public override object ResolveReference(string referenceId)
            {
                return _idToObj.TryGetValue(referenceId, out object val) ? val : null;
            }
        }
    }

    public sealed class ReferenceHandler<T> : ReferenceHandler where T : ReferenceResolver, new()
    {
        public ReferenceHandler() { }
        public override ReferenceResolver CreateResolver() => new T();
    }

    public delegate Type JsonTypeClassifier(ref Utf8JsonReader reader);

    public sealed class JsonTypeClassifierContext
    {
        internal JsonTypeClassifierContext(
            JsonTypeClassifierKind kind,
            Type declaringType,
            IReadOnlyList<JsonDerivedType> derivedTypes,
            IReadOnlyList<JsonUnionCaseInfo> unionCases,
            string typeDiscriminatorPropertyName)
        {
            Kind = kind;
            DeclaringType = declaringType;
            DerivedTypes = derivedTypes;
            UnionCases = unionCases;
            TypeDiscriminatorPropertyName = typeDiscriminatorPropertyName;
        }

        public JsonTypeClassifierKind Kind { get; }
        public Type DeclaringType { get; }
        public IReadOnlyList<JsonDerivedType> DerivedTypes { get; }
        public IReadOnlyList<JsonUnionCaseInfo> UnionCases { get; }
        public string TypeDiscriminatorPropertyName { get; }
    }

    public abstract class JsonTypeClassifierFactory
    {
        protected JsonTypeClassifierFactory() { }

        public abstract bool CanClassify(JsonTypeClassifierContext context);
        public abstract JsonTypeClassifier CreateJsonClassifier(JsonTypeClassifierContext context, JsonSerializerOptions options);
    }

    public abstract class JsonTypeClassifierFactory<T> : JsonTypeClassifierFactory
    {
        protected JsonTypeClassifierFactory() { }

        public override bool CanClassify(JsonTypeClassifierContext context)
        {
            return context != null && context.DeclaringType == typeof(T);
        }
    }

    public sealed class JsonUnionTypeStructuralClassifier : JsonTypeClassifierFactory
    {
        public JsonUnionTypeStructuralClassifier() { }

        public override bool CanClassify(JsonTypeClassifierContext context)
        {
            return context != null && context.Kind == JsonTypeClassifierKind.Union;
        }

        public override JsonTypeClassifier CreateJsonClassifier(JsonTypeClassifierContext context, JsonSerializerOptions options)
        {
            return null;
        }
    }

    internal static class EnumBitHelper
    {
        public static TEnum FromInt64<TEnum>(long value) where TEnum : struct, Enum
        {
            int size = Runtime.CompilerServices.Unsafe.SizeOf<TEnum>();
            if (size == 1) { byte v = (byte)value; return Runtime.CompilerServices.Unsafe.As<byte, TEnum>(ref v); }
            if (size == 2) { short v = (short)value; return Runtime.CompilerServices.Unsafe.As<short, TEnum>(ref v); }
            if (size == 4) { int v = (int)value; return Runtime.CompilerServices.Unsafe.As<int, TEnum>(ref v); }
            return Runtime.CompilerServices.Unsafe.As<long, TEnum>(ref value);
        }

        public static long ToInt64<TEnum>(TEnum value) where TEnum : struct, Enum
        {
            int size = Runtime.CompilerServices.Unsafe.SizeOf<TEnum>();
            if (size == 1) return Runtime.CompilerServices.Unsafe.As<TEnum, byte>(ref value);
            if (size == 2) return Runtime.CompilerServices.Unsafe.As<TEnum, short>(ref value);
            if (size == 4) return Runtime.CompilerServices.Unsafe.As<TEnum, int>(ref value);
            return Runtime.CompilerServices.Unsafe.As<TEnum, long>(ref value);
        }
    }
}
