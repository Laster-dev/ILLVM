using System;

namespace System.Text.Json
{
    public enum JsonSerializerDefaults
    {
        General = 0,
        Web = 1,
        Strict = 2
    }
}

namespace System.Text.Json.Serialization
{
    public interface IJsonOnDeserialized
    {
        void OnDeserialized();
    }

    public interface IJsonOnDeserializing
    {
        void OnDeserializing();
    }

    public interface IJsonOnSerialized
    {
        void OnSerialized();
    }

    public interface IJsonOnSerializing
    {
        void OnSerializing();
    }

    public abstract class JsonAttribute : Attribute
    {
    }

    public enum JsonIgnoreCondition
    {
        Never = 0,
        Always = 1,
        WhenWritingDefault = 2,
        WhenWritingNull = 3,
        WhenWriting = 4,
        WhenReading = 5
    }

    public enum JsonKnownNamingPolicy
    {
        Unspecified = 0,
        CamelCase = 1,
        SnakeCaseLower = 2,
        SnakeCaseUpper = 3,
        KebabCaseLower = 4,
        KebabCaseUpper = 5,
        PascalCase = 6
    }

    public enum JsonKnownReferenceHandler
    {
        Unspecified = 0,
        Preserve = 1,
        IgnoreCycles = 2
    }

    [Flags]
    public enum JsonNumberHandling
    {
        Strict = 0,
        AllowReadingFromString = 1,
        WriteAsString = 2,
        AllowNamedFloatingPointLiterals = 4
    }

    public enum JsonObjectCreationHandling
    {
        Replace = 0,
        Populate = 1
    }

    [Flags]
    public enum JsonSourceGenerationMode
    {
        Default = 0,
        Metadata = 1,
        Serialization = 2
    }

    public enum JsonTypeClassifierKind
    {
        None = 0,
        Union = 1,
        PolymorphicType = 2
    }

    public enum JsonUnknownDerivedTypeHandling
    {
        FailSerialization = 0,
        FallBackToBaseType = 1,
        FallBackToNearestAncestor = 2
    }

    public enum JsonUnknownTypeHandling
    {
        JsonElement = 0,
        JsonNode = 1
    }

    public enum JsonUnmappedMemberHandling
    {
        Skip = 0,
        Disallow = 1
    }

    [AttributeUsage(AttributeTargets.Constructor, AllowMultiple = false)]
    public sealed class JsonConstructorAttribute : JsonAttribute
    {
        public JsonConstructorAttribute() { }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum | AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Interface, AllowMultiple = false)]
    public class JsonConverterAttribute : JsonAttribute
    {
        public JsonConverterAttribute(Type converterType)
        {
            ConverterType = converterType;
        }

        protected JsonConverterAttribute() { }

        public Type ConverterType { get; }

        public virtual JsonConverter CreateConverter(Type typeToConvert) => null;
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, AllowMultiple = true, Inherited = false)]
    public class JsonDerivedTypeAttribute : JsonAttribute
    {
        public JsonDerivedTypeAttribute(Type derivedType)
        {
            DerivedType = derivedType;
        }

        public JsonDerivedTypeAttribute(Type derivedType, int typeDiscriminator)
        {
            DerivedType = derivedType;
            TypeDiscriminator = typeDiscriminator;
        }

        public JsonDerivedTypeAttribute(Type derivedType, string typeDiscriminator)
        {
            DerivedType = derivedType;
            TypeDiscriminator = typeDiscriminator;
        }

        public Type DerivedType { get; }
        public object TypeDiscriminator { get; }
    }

    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false)]
    public sealed class JsonExtensionDataAttribute : JsonAttribute
    {
        public JsonExtensionDataAttribute() { }
    }

    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false)]
    public sealed class JsonIgnoreAttribute : JsonAttribute
    {
        public JsonIgnoreAttribute() { }
        public JsonIgnoreCondition Condition { get; set; } = JsonIgnoreCondition.Always;
    }

    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false)]
    public sealed class JsonIncludeAttribute : JsonAttribute
    {
        public JsonIncludeAttribute() { }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum | AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Interface, AllowMultiple = false)]
    public sealed class JsonNamingPolicyAttribute : JsonAttribute
    {
        public JsonNamingPolicyAttribute(JsonKnownNamingPolicy namingPolicy)
        {
            NamingPolicy = namingPolicy switch
            {
                JsonKnownNamingPolicy.CamelCase => JsonNamingPolicy.CamelCase,
                JsonKnownNamingPolicy.SnakeCaseLower => JsonNamingPolicy.SnakeCaseLower,
                JsonKnownNamingPolicy.SnakeCaseUpper => JsonNamingPolicy.SnakeCaseUpper,
                JsonKnownNamingPolicy.KebabCaseLower => JsonNamingPolicy.KebabCaseLower,
                JsonKnownNamingPolicy.KebabCaseUpper => JsonNamingPolicy.KebabCaseUpper,
                JsonKnownNamingPolicy.PascalCase => JsonNamingPolicy.PascalCase,
                _ => null
            };
        }

        public JsonNamingPolicy NamingPolicy { get; }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false)]
    public sealed class JsonNumberHandlingAttribute : JsonAttribute
    {
        public JsonNumberHandlingAttribute(JsonNumberHandling handling)
        {
            Handling = handling;
        }

        public JsonNumberHandling Handling { get; }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false)]
    public sealed class JsonObjectCreationHandlingAttribute : JsonAttribute
    {
        public JsonObjectCreationHandlingAttribute(JsonObjectCreationHandling handling)
        {
            Handling = handling;
        }

        public JsonObjectCreationHandling Handling { get; }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, AllowMultiple = false, Inherited = false)]
    public sealed class JsonPolymorphicAttribute : JsonAttribute
    {
        public JsonPolymorphicAttribute() { }

        public JsonUnknownDerivedTypeHandling UnknownDerivedTypeHandling { get; set; }
        public Type TypeClassifier { get; set; }
        public bool IgnoreUnrecognizedTypeDiscriminators { get; set; }
        public bool InferClosedTypePolymorphism { get; set; }
        public string TypeDiscriminatorPropertyName { get; set; }
    }

    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false)]
    public sealed class JsonPropertyNameAttribute : JsonAttribute
    {
        public JsonPropertyNameAttribute(string name)
        {
            Name = name;
        }

        public string Name { get; }
    }

    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false)]
    public sealed class JsonPropertyOrderAttribute : JsonAttribute
    {
        public JsonPropertyOrderAttribute(int order)
        {
            Order = order;
        }

        public int Order { get; }
    }

    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false)]
    public sealed class JsonRequiredAttribute : JsonAttribute
    {
        public JsonRequiredAttribute() { }
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public sealed class JsonSerializableAttribute : JsonAttribute
    {
        public JsonSerializableAttribute(Type type)
        {
            if (type == null) throw new ArgumentNullException("type");
        }

        public JsonSourceGenerationMode GenerationMode { get; set; }
        public string TypeInfoPropertyName { get; set; }
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
    public sealed class JsonSourceGenerationOptionsAttribute : JsonAttribute
    {
        public JsonSourceGenerationOptionsAttribute() { }

        public JsonSourceGenerationOptionsAttribute(JsonSerializerDefaults defaults)
        {
            if (defaults == JsonSerializerDefaults.Web)
            {
                PropertyNameCaseInsensitive = true;
                PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase;
                NumberHandling = JsonNumberHandling.AllowReadingFromString;
            }
            else if (defaults == JsonSerializerDefaults.Strict)
            {
                AllowDuplicateProperties = false;
                RespectNullableAnnotations = true;
                RespectRequiredConstructorParameters = true;
                UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
            }
        }

        public JsonCommentHandling ReadCommentHandling { get; set; }
        public JsonIgnoreCondition DefaultIgnoreCondition { get; set; }
        public JsonKnownNamingPolicy DictionaryKeyPolicy { get; set; }
        public JsonKnownNamingPolicy PropertyNamingPolicy { get; set; }
        public JsonKnownReferenceHandler ReferenceHandler { get; set; }
        public JsonNumberHandling NumberHandling { get; set; }
        public JsonObjectCreationHandling PreferredObjectCreationHandling { get; set; }
        public JsonSourceGenerationMode GenerationMode { get; set; }
        public JsonUnknownTypeHandling UnknownTypeHandling { get; set; }
        public JsonUnmappedMemberHandling UnmappedMemberHandling { get; set; }
        public Type[] Converters { get; set; }
        public Type[] TypeClassifiers { get; set; }
        public bool AllowDuplicateProperties { get; set; } = true;
        public bool AllowOutOfOrderMetadataProperties { get; set; }
        public bool AllowTrailingCommas { get; set; }
        public bool IgnoreReadOnlyFields { get; set; }
        public bool IgnoreReadOnlyProperties { get; set; }
        public bool IncludeFields { get; set; }
        public bool InferClosedTypePolymorphism { get; set; }
        public bool PropertyNameCaseInsensitive { get; set; }
        public bool RespectNullableAnnotations { get; set; }
        public bool RespectRequiredConstructorParameters { get; set; }
        public bool UseStringEnumConverter { get; set; }
        public bool WriteIndented { get; set; }
        public char IndentCharacter { get; set; } = ' ';
        public int DefaultBufferSize { get; set; } = 16384;
        public int IndentSize { get; set; } = 2;
        public int MaxDepth { get; set; }
        public string NewLine { get; set; }
    }

    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
    public sealed class JsonStringEnumMemberNameAttribute : JsonAttribute
    {
        public JsonStringEnumMemberNameAttribute(string name)
        {
            Name = name;
        }

        public string Name { get; }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface, AllowMultiple = false, Inherited = false)]
    public sealed class JsonUnionAttribute : JsonAttribute
    {
        public JsonUnionAttribute() { }
        public Type TypeClassifier { get; set; }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface, AllowMultiple = false, Inherited = false)]
    public sealed class JsonUnmappedMemberHandlingAttribute : JsonAttribute
    {
        public JsonUnmappedMemberHandlingAttribute(JsonUnmappedMemberHandling unmappedMemberHandling)
        {
            UnmappedMemberHandling = unmappedMemberHandling;
        }

        public JsonUnmappedMemberHandling UnmappedMemberHandling { get; }
    }
}
