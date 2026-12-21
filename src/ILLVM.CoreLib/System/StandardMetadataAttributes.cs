namespace System
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum | AttributeTargets.Delegate, Inherited = false)]
    public sealed class SerializableAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Field, Inherited = false)]
    public sealed class ThreadStaticAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Field, Inherited = false)]
    public sealed class NonSerializedAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.All, Inherited = false)]
    public sealed class CLSCompliantAttribute : Attribute
    {
        public bool IsCompliant { get; }
        public CLSCompliantAttribute(bool isCompliant) { IsCompliant = isCompliant; }
    }
}

namespace System.Collections
{
    public interface IComparer
    {
        int Compare(object x, object y);
    }

    public interface IEqualityComparer
    {
        bool Equals(object x, object y);
        int GetHashCode(object obj);
    }
}

namespace System.Diagnostics
{
    public enum DebuggerBrowsableState
    {
        Never = 0,
        Collapsed = 2,
        RootHidden = 3
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Delegate | AttributeTargets.Enum | AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Assembly, AllowMultiple = true)]
    public sealed class DebuggerDisplayAttribute : Attribute
    {
        public string Value { get; }
        public string Name { get; set; }
        public string Type { get; set; }
        public Type Target { get; set; }
        public string TargetTypeName { get; set; }
        public DebuggerDisplayAttribute(string value) { Value = value ?? ""; }
    }

    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false)]
    public sealed class DebuggerBrowsableAttribute : Attribute
    {
        public DebuggerBrowsableState State { get; }
        public DebuggerBrowsableAttribute(DebuggerBrowsableState state) { State = state; }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Method | AttributeTargets.Constructor, Inherited = false)]
    public sealed class DebuggerStepThroughAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Constructor | AttributeTargets.Property, Inherited = false)]
    public sealed class DebuggerHiddenAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Constructor | AttributeTargets.Method | AttributeTargets.Property, Inherited = false)]
    public sealed class DebuggerNonUserCodeAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = true)]
    public sealed class ConditionalAttribute : Attribute
    {
        public string ConditionString { get; }
        public ConditionalAttribute(string conditionString) { ConditionString = conditionString; }
    }

    [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = true)]
    public sealed class DebuggerTypeProxyAttribute : Attribute
    {
        public string ProxyTypeName { get; }
        public Type Target { get; set; }
        public string TargetTypeName { get; set; }
        public DebuggerTypeProxyAttribute(Type type) { ProxyTypeName = ""; }
        public DebuggerTypeProxyAttribute(string typeName) { ProxyTypeName = typeName; }
    }
}

namespace System.Runtime.CompilerServices
{
    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true, Inherited = false)]
    public sealed class InternalsVisibleToAttribute : Attribute
    {
        public string AssemblyName { get; }
        public bool AllInternalsVisible { get; set; } = true;
        public InternalsVisibleToAttribute(string assemblyName) { AssemblyName = assemblyName; }
    }
}

namespace System.Runtime.InteropServices
{
    [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Interface | AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Delegate | AttributeTargets.Enum | AttributeTargets.Field | AttributeTargets.Method | AttributeTargets.Property, Inherited = false)]
    public sealed class ComVisibleAttribute : Attribute
    {
        public bool Value { get; }
        public ComVisibleAttribute(bool visibility) { Value = visibility; }
    }

    [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Interface | AttributeTargets.Class | AttributeTargets.Enum | AttributeTargets.Struct | AttributeTargets.Delegate, Inherited = false)]
    public sealed class GuidAttribute : Attribute
    {
        public string Value { get; }
        public GuidAttribute(string guid) { Value = guid; }
    }

    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class UnmanagedCallersOnlyAttribute : Attribute
    {
        public Type[] CallConvs;
        public string EntryPoint;
    }

    [AttributeUsage(AttributeTargets.Delegate, AllowMultiple = false, Inherited = false)]
    public sealed class UnmanagedFunctionPointerAttribute : Attribute
    {
        public CallingConvention CallingConvention { get; }
        public CharSet CharSet;
        public bool BestFitMapping;
        public bool ThrowOnUnmappableChar;
        public bool SetLastError;
        public UnmanagedFunctionPointerAttribute(CallingConvention callingConvention) { CallingConvention = callingConvention; }
    }
}

namespace System.Security
{
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class | AttributeTargets.Interface | AttributeTargets.Delegate, AllowMultiple = true, Inherited = false)]
    public sealed class SuppressUnmanagedCodeSecurityAttribute : Attribute { }
}

namespace System.Runtime.Serialization
{
    [Flags]
    public enum StreamingContextStates
    {
        CrossProcess = 1,
        CrossMachine = 2,
        File = 4,
        Persistence = 8,
        Remoting = 16,
        Other = 32,
        Clone = 64,
        CrossAppDomain = 128,
        All = 255
    }

    public readonly struct StreamingContext
    {
        public StreamingContextStates State { get; }
        public object Context { get; }
        public StreamingContext(StreamingContextStates state) { State = state; Context = null; }
        public StreamingContext(StreamingContextStates state, object additional) { State = state; Context = additional; }
    }

    public sealed class SerializationInfo
    {
        public string FullTypeName { get; set; }
        public string AssemblyName { get; set; }
        public void AddValue(string name, object value) { }
        public void AddValue(string name, string value) { }
        public void AddValue(string name, int value) { }
        public void AddValue(string name, long value) { }
        public void AddValue(string name, bool value) { }
        public string GetString(string name) => null;
        public int GetInt32(string name) => 0;
        public long GetInt64(string name) => 0;
        public bool GetBoolean(string name) => false;
    }

    public interface ISerializable
    {
        void GetObjectData(SerializationInfo info, StreamingContext context);
    }

    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = false, AllowMultiple = false)]
    public sealed class IgnoreDataMemberAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = false, AllowMultiple = false)]
    public sealed class DataMemberAttribute : Attribute
    {
        public string Name { get; set; }
        public int Order { get; set; }
        public bool IsRequired { get; set; }
        public bool EmitDefaultValue { get; set; } = true;
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum, Inherited = false, AllowMultiple = false)]
    public sealed class DataContractAttribute : Attribute
    {
        public string Name { get; set; }
        public string Namespace { get; set; }
    }
}

namespace System.ComponentModel
{
    public enum EditorBrowsableState
    {
        Always = 0,
        Never = 1,
        Advanced = 2
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum | AttributeTargets.Constructor | AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Event | AttributeTargets.Delegate | AttributeTargets.Interface)]
    public sealed class EditorBrowsableAttribute : Attribute
    {
        public EditorBrowsableState State { get; }
        public EditorBrowsableAttribute() { State = EditorBrowsableState.Always; }
        public EditorBrowsableAttribute(EditorBrowsableState state) { State = state; }
    }

    public class TypeConverter
    {
        public virtual bool CanConvertFrom(ITypeDescriptorContext context, Type sourceType) => false;
        public virtual bool CanConvertTo(ITypeDescriptorContext context, Type destinationType) => false;
        public virtual object ConvertFrom(ITypeDescriptorContext context, Globalization.CultureInfo culture, object value) => throw new NotSupportedException();
        public virtual object ConvertTo(ITypeDescriptorContext context, Globalization.CultureInfo culture, object value, Type destinationType) => throw new NotSupportedException();
    }

    public interface ITypeDescriptorContext { }

    [AttributeUsage(AttributeTargets.All)]
    public sealed class TypeConverterAttribute : Attribute
    {
        public string ConverterTypeName { get; }
        public TypeConverterAttribute() { ConverterTypeName = ""; }
        public TypeConverterAttribute(Type type) { ConverterTypeName = ""; }
        public TypeConverterAttribute(string typeName) { ConverterTypeName = typeName ?? ""; }
    }
}

namespace System.Security.Permissions
{
    public enum SecurityAction
    {
        Demand = 2,
        Assert = 3,
        Deny = 4,
        PermitOnly = 5,
        LinkDemand = 6,
        InheritanceDemand = 7,
        RequestMinimum = 8,
        RequestOptional = 9,
        RequestRefuse = 10
    }

    [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Constructor | AttributeTargets.Method, AllowMultiple = true, Inherited = false)]
    public sealed class SecurityPermissionAttribute : Attribute
    {
        public SecurityAction Action { get; }
        public bool SerializationFormatter { get; set; }
        public SecurityPermissionAttribute(SecurityAction action) { Action = action; }
    }
}

namespace System.Data
{
    public class DataException : Exception
    {
        public DataException() : base("Data exception.") { }
        public DataException(string message) : base(message) { }
        public DataException(string message, Exception innerException) : base(message, innerException) { }
    }
}

namespace System.Data.SqlTypes
{
    public class SqlTypeException : Exception
    {
        public SqlTypeException() : base("SQL type exception.") { }
        public SqlTypeException(string message) : base(message) { }
        public SqlTypeException(string message, Exception innerException) : base(message, innerException) { }
    }
}
