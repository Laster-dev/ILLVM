namespace System.Diagnostics.CodeAnalysis
{
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Parameter | AttributeTargets.Property, Inherited = false)]
    public sealed class AllowNullAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Parameter | AttributeTargets.Property, Inherited = false)]
    public sealed class DisallowNullAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Parameter | AttributeTargets.Property | AttributeTargets.ReturnValue, Inherited = false)]
    public sealed class MaybeNullAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Parameter | AttributeTargets.Property | AttributeTargets.ReturnValue, Inherited = false)]
    public sealed class NotNullAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Parameter, Inherited = false)]
    public sealed class MaybeNullWhenAttribute : Attribute
    {
        public bool ReturnValue { get; }
        public MaybeNullWhenAttribute(bool returnValue) { ReturnValue = returnValue; }
    }

    [AttributeUsage(AttributeTargets.Parameter, Inherited = false)]
    public sealed class NotNullWhenAttribute : Attribute
    {
        public bool ReturnValue { get; }
        public NotNullWhenAttribute(bool returnValue) { ReturnValue = returnValue; }
    }

    [AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property | AttributeTargets.ReturnValue, AllowMultiple = true, Inherited = false)]
    public sealed class NotNullIfNotNullAttribute : Attribute
    {
        public string ParameterName { get; }
        public NotNullIfNotNullAttribute(string parameterName) { ParameterName = parameterName; }
    }

    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class DoesNotReturnAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Parameter, Inherited = false)]
    public sealed class DoesNotReturnIfAttribute : Attribute
    {
        public bool ParameterValue { get; }
        public DoesNotReturnIfAttribute(bool parameterValue) { ParameterValue = parameterValue; }
    }

    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Property, Inherited = false, AllowMultiple = true)]
    public sealed class MemberNotNullAttribute : Attribute
    {
        public string[] Members { get; }
        public MemberNotNullAttribute(string member) { Members = new string[] { member }; }
        public MemberNotNullAttribute(params string[] members) { Members = members; }
    }

    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Property, Inherited = false, AllowMultiple = true)]
    public sealed class MemberNotNullWhenAttribute : Attribute
    {
        public bool ReturnValue { get; }
        public string[] Members { get; }
        public MemberNotNullWhenAttribute(bool returnValue, string member) { ReturnValue = returnValue; Members = new string[] { member }; }
        public MemberNotNullWhenAttribute(bool returnValue, params string[] members) { ReturnValue = returnValue; Members = members; }
    }

    [AttributeUsage(AttributeTargets.Constructor, AllowMultiple = false, Inherited = false)]
    public sealed class SetsRequiredMembersAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
    public sealed partial class StringSyntaxAttribute : Attribute
    {
        public string Syntax { get; }
        public object[] Arguments { get; }
        public StringSyntaxAttribute(string syntax) { Syntax = syntax; Arguments = new object[0]; }
        public StringSyntaxAttribute(string syntax, params object[] arguments) { Syntax = syntax; Arguments = arguments; }
        public const string CompositeFormat = "CompositeFormat";
        public const string DateOnlyFormat = "DateOnlyFormat";
        public const string DateTimeFormat = "DateTimeFormat";
        public const string EnumFormat = "EnumFormat";
        public const string GuidFormat = "GuidFormat";
        public const string Json = "Json";
        public const string NumericFormat = "NumericFormat";
        public const string Regex = "Regex";
        public const string TimeOnlyFormat = "TimeOnlyFormat";
        public const string TimeSpanFormat = "TimeSpanFormat";
        public const string Uri = "Uri";
        public const string Xml = "Xml";
    }

    [AttributeUsage(AttributeTargets.All, Inherited = false, AllowMultiple = true)]
    public sealed class SuppressMessageAttribute : Attribute
    {
        public string Category { get; }
        public string CheckId { get; }
        public string Scope { get; set; }
        public string Target { get; set; }
        public string MessageId { get; set; }
        public string Justification { get; set; }
        public SuppressMessageAttribute(string category, string checkId) { Category = category; CheckId = checkId; }
    }

    [AttributeUsage(AttributeTargets.All, Inherited = false, AllowMultiple = true)]
    public sealed class UnconditionalSuppressMessageAttribute : Attribute
    {
        public string Category { get; }
        public string CheckId { get; }
        public string Scope { get; set; }
        public string Target { get; set; }
        public string MessageId { get; set; }
        public string Justification { get; set; }
        public UnconditionalSuppressMessageAttribute(string category, string checkId) { Category = category; CheckId = checkId; }
    }

    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Constructor | AttributeTargets.Class, Inherited = false)]
    public sealed partial class RequiresUnreferencedCodeAttribute : Attribute
    {
        public string Message { get; }
        public string Url { get; set; }
        public RequiresUnreferencedCodeAttribute(string message) { Message = message; }
    }

    [Flags]
    public enum DynamicallyAccessedMemberTypes
    {
        None = 0,
        PublicParameterlessConstructor = 1 << 0,
        PublicConstructors = (1 << 1) | PublicParameterlessConstructor,
        NonPublicConstructors = 1 << 2,
        PublicMethods = 1 << 3,
        NonPublicMethods = 1 << 4,
        PublicFields = 1 << 5,
        NonPublicFields = 1 << 6,
        PublicNestedTypes = 1 << 7,
        NonPublicNestedTypes = 1 << 8,
        PublicProperties = 1 << 9,
        NonPublicProperties = 1 << 10,
        PublicEvents = 1 << 11,
        NonPublicEvents = 1 << 12,
        Interfaces = 1 << 13,
        PublicConstructorsWithInherited = 1048579,
        PublicMethodsWithInherited = 1 << 15,
        PublicFieldsWithInherited = 1 << 16,
        PublicNestedTypesWithInherited = 2097280,
        PublicPropertiesWithInherited = 1 << 18,
        PublicEventsWithInherited = 1 << 19,
        NonPublicConstructorsWithInherited = (1 << 14) | NonPublicConstructors,
        NonPublicMethodsWithInherited = (1 << 15) | NonPublicMethods,
        NonPublicFieldsWithInherited = (1 << 16) | NonPublicFields,
        NonPublicNestedTypesWithInherited = (1 << 17) | NonPublicNestedTypes,
        NonPublicPropertiesWithInherited = (1 << 18) | NonPublicProperties,
        NonPublicEventsWithInherited = (1 << 19) | NonPublicEvents,
        AllConstructors = PublicConstructorsWithInherited | NonPublicConstructorsWithInherited,
        AllMethods = PublicMethodsWithInherited | NonPublicMethodsWithInherited | PublicMethods | NonPublicMethods,
        AllFields = PublicFieldsWithInherited | NonPublicFieldsWithInherited | PublicFields | NonPublicFields,
        AllNestedTypes = 2228608,
        AllProperties = PublicPropertiesWithInherited | NonPublicPropertiesWithInherited | PublicProperties | NonPublicProperties,
        AllEvents = PublicEventsWithInherited | NonPublicEventsWithInherited | PublicEvents | NonPublicEvents,
        All = -1
    }

    [AttributeUsage(AttributeTargets.Field | AttributeTargets.ReturnValue | AttributeTargets.GenericParameter | AttributeTargets.Parameter | AttributeTargets.Property | AttributeTargets.Method | AttributeTargets.Class | AttributeTargets.Interface | AttributeTargets.Struct, Inherited = false)]
    public sealed class DynamicallyAccessedMembersAttribute : Attribute
    {
        public DynamicallyAccessedMemberTypes MemberTypes { get; }
        public DynamicallyAccessedMembersAttribute(DynamicallyAccessedMemberTypes memberTypes) { MemberTypes = memberTypes; }
    }

    [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Constructor | AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Event, Inherited = false, AllowMultiple = false)]
    public sealed class ExcludeFromCodeCoverageAttribute : Attribute
    {
        public string Justification { get; set; }
    }
}
