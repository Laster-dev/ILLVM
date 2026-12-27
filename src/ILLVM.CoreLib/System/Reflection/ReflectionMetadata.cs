namespace System.Reflection
{
    [Flags]
    public enum BindingFlags
    {
        Default = 0x00,
        IgnoreCase = 0x01,
        DeclaredOnly = 0x02,
        Instance = 0x04,
        Static = 0x08,
        Public = 0x10,
        NonPublic = 0x20,
        FlattenHierarchy = 0x40,
        InvokeMethod = 0x100,
        CreateInstance = 0x200,
        GetField = 0x400,
        SetField = 0x800,
        GetProperty = 0x1000,
        SetProperty = 0x2000,
        PutDispProperty = 0x4000,
        PutRefDispProperty = 0x8000,
        ExactBinding = 0x10000,
        SuppressChangeType = 0x20000,
        OptionalParamBinding = 0x40000,
        IgnoreReturn = 0x1000000,
    }

    [Flags]
    public enum MemberTypes
    {
        Constructor = 0x01,
        Event = 0x02,
        Field = 0x04,
        Method = 0x08,
        Property = 0x10,
        TypeInfo = 0x20,
        Custom = 0x40,
        NestedType = 0x80,
        All = Constructor | Event | Field | Method | Property | TypeInfo | NestedType,
    }

    public readonly struct CustomAttributeTypedArgument
    {
        public Type ArgumentType { get; }
        public object Value { get; }

        public CustomAttributeTypedArgument(Type argumentType, object value)
        {
            ArgumentType = argumentType ?? throw new ArgumentNullException(nameof(argumentType));
            Value = value;
        }

        public CustomAttributeTypedArgument(object value)
        {
            Value = value ?? throw new ArgumentNullException(nameof(value));
            ArgumentType = value.GetType();
        }
    }

    public readonly struct CustomAttributeNamedArgument
    {
        public MemberInfo MemberInfo { get; }
        public CustomAttributeTypedArgument TypedValue { get; }
        public string MemberName => MemberInfo?.Name ?? string.Empty;
        public bool IsField => MemberInfo is FieldInfo;

        public CustomAttributeNamedArgument(MemberInfo memberInfo, CustomAttributeTypedArgument typedArgument)
        {
            MemberInfo = memberInfo ?? throw new ArgumentNullException(nameof(memberInfo));
            TypedValue = typedArgument;
        }

        public CustomAttributeNamedArgument(MemberInfo memberInfo, object value)
        {
            MemberInfo = memberInfo ?? throw new ArgumentNullException(nameof(memberInfo));
            TypedValue = new CustomAttributeTypedArgument(typeof(object), value);
        }
    }

    public class CustomAttributeData
    {
        protected CustomAttributeData() { }

        public virtual Type AttributeType => Constructor?.DeclaringType ?? typeof(Attribute);
        public virtual ConstructorInfo Constructor => null;
        public virtual Collections.Generic.IList<CustomAttributeTypedArgument> ConstructorArguments => Array.Empty<CustomAttributeTypedArgument>();
        public virtual Collections.Generic.IList<CustomAttributeNamedArgument> NamedArguments => Array.Empty<CustomAttributeNamedArgument>();

        public static Collections.Generic.IList<CustomAttributeData> GetCustomAttributes(MemberInfo target)
            => target?.GetCustomAttributesData() ?? throw new ArgumentNullException(nameof(target));
        public static Collections.Generic.IList<CustomAttributeData> GetCustomAttributes(ParameterInfo target)
            => target?.GetCustomAttributesData() ?? throw new ArgumentNullException(nameof(target));
        public static Collections.Generic.IList<CustomAttributeData> GetCustomAttributes(Assembly target)
            => target?.GetCustomAttributesData() ?? throw new ArgumentNullException(nameof(target));
    }

    public sealed class TargetInvocationException : Exception
    {
        public TargetInvocationException(Exception inner) : base("Exception has been thrown by the target of an invocation.", inner) { }
        public TargetInvocationException(string message, Exception inner) : base(message, inner) { }
    }

    public sealed class ReflectionTypeLoadException : SystemException
    {
        public ReflectionTypeLoadException(Type[] classes, Exception[] exceptions) : base("Unable to load one or more of the requested types.")
        {
            Types = classes ?? Array.Empty<Type>();
            LoaderExceptions = exceptions ?? Array.Empty<Exception>();
        }
        public ReflectionTypeLoadException(Type[] classes, Exception[] exceptions, string message) : base(message)
        {
            Types = classes ?? Array.Empty<Type>();
            LoaderExceptions = exceptions ?? Array.Empty<Exception>();
        }
        public Type[] Types { get; }
        public Exception[] LoaderExceptions { get; }
    }

    public sealed class AssemblyName
    {
        public AssemblyName() { }
        public AssemblyName(string assemblyName) { Name = assemblyName; }
        public string Name { get; set; }
        public Version Version { get; set; }
        public string FullName => Name ?? string.Empty;
        public override string ToString() => FullName;
    }

    public abstract class MemberInfo
    {
        public virtual Type DeclaringType => null;
        public virtual Type ReflectedType => DeclaringType;
        public virtual string Name => string.Empty;
        public virtual MemberTypes MemberType => 0;
        public virtual int MetadataToken => 0;
        public virtual bool IsDefined(Type attributeType, bool inherit) => false;
        public virtual Collections.Generic.IList<CustomAttributeData> GetCustomAttributesData() => Array.Empty<CustomAttributeData>();
        public virtual Collections.Generic.IEnumerable<CustomAttributeData> CustomAttributes => GetCustomAttributesData();
    }

    public abstract class MethodBase : MemberInfo
    {
        public virtual bool IsPublic => false;
        public virtual bool IsPrivate => false;
        public virtual bool IsFamily => false;
        public virtual bool IsFamilyOrAssembly => false;
        public virtual bool IsAssembly => false;
        public virtual bool IsFamilyAndAssembly => false;
        public virtual bool IsStatic => false;
        public virtual bool IsAbstract => false;
        public virtual bool IsVirtual => false;
        public virtual ParameterInfo[] GetParameters() => Array.Empty<ParameterInfo>();
        public virtual object Invoke(object obj, object[] parameters) => throw new NotSupportedException();
    }

    public abstract class MethodInfo : MethodBase
    {
        public override MemberTypes MemberType => MemberTypes.Method;
        public virtual Type ReturnType => typeof(void);
        public virtual ParameterInfo ReturnParameter => null;
        public virtual MethodInfo GetBaseDefinition() => this;
        public virtual MethodInfo MakeGenericMethod(params Type[] typeArguments) => throw new NotSupportedException("Dynamic generic method instantiation is not supported in zero-reflection AOT.");
    }

    public abstract class ConstructorInfo : MethodBase
    {
        public override MemberTypes MemberType => MemberTypes.Constructor;
        public override string Name => IsStatic ? ".cctor" : ".ctor";
        public virtual object Invoke(object[] parameters) => Invoke(null, parameters);
    }

    public class TypeInfo : MemberInfo
    {
        private readonly Type _type;

        internal TypeInfo(Type type) { _type = type; }

        public override Type DeclaringType => _type;
        public override string Name => _type.Name;
        public virtual Type AsType() => _type;
        public virtual MethodInfo GetDeclaredMethod(string name)
        {
            if (name == null) throw new ArgumentNullException(nameof(name));
            MethodInfo[] candidates = Runtime.CompilerServices.CompilerIntrinsics.GetMethodsForType(_type._typeId);
            for (int i = 0; i < candidates.Length; i++)
            {
                if (candidates[i].Name == name && ReferenceEquals(candidates[i].DeclaringType, _type))
                    return candidates[i];
            }
            return null;
        }
    }

    public static class IntrospectionExtensions
    {
        public static TypeInfo GetTypeInfo(this Type type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            return new TypeInfo(type);
        }
    }

    public abstract class FieldInfo : MemberInfo
    {
        public override MemberTypes MemberType => MemberTypes.Field;
        public virtual Type FieldType => typeof(object);
        public virtual bool IsPublic => false;
        public virtual bool IsPrivate => false;
        public virtual bool IsStatic => false;
        public virtual bool IsInitOnly => false;
        public virtual bool IsLiteral => false;
        public abstract object GetValue(object obj);
        public abstract void SetValue(object obj, object value);
    }

    public abstract class ParameterInfo
    {
        public virtual Type ParameterType => typeof(object);
        public virtual string Name => string.Empty;
        public virtual int Position => -1;
        public virtual bool HasDefaultValue => false;
        public virtual object DefaultValue => null;
        public virtual bool IsOptional => false;
        public virtual bool IsIn => false;
        public virtual bool IsOut => false;
        public virtual bool IsRetval => false;
        public virtual Type[] GetRequiredCustomModifiers() => Type.EmptyTypes;
        public virtual Type[] GetOptionalCustomModifiers() => Type.EmptyTypes;
        public virtual Collections.Generic.IList<CustomAttributeData> GetCustomAttributesData() => Array.Empty<CustomAttributeData>();
        public virtual Collections.Generic.IEnumerable<CustomAttributeData> CustomAttributes => GetCustomAttributesData();
    }

    public abstract class PropertyInfo : MemberInfo
    {
        public override MemberTypes MemberType => MemberTypes.Property;
        public virtual Type PropertyType => typeof(object);
        public virtual bool CanRead => false;
        public virtual bool CanWrite => false;
        public virtual MethodInfo GetMethod => null;
        public virtual MethodInfo SetMethod => null;
        public virtual ParameterInfo[] GetIndexParameters() => Array.Empty<ParameterInfo>();
        public virtual object GetValue(object obj) => GetValue(obj, null);
        public virtual void SetValue(object obj, object value) => SetValue(obj, value, null);
        public abstract object GetValue(object obj, object[] index);
        public abstract void SetValue(object obj, object value, object[] index);
    }

    internal sealed unsafe class RuntimeMethodInfo : MethodInfo
    {
#pragma warning disable CS0649
        internal Type _declaringType;
        internal string _name;
        internal Type _returnType;
        internal int _flags; // bit0:IsPublic, bit1:IsStatic, bit2:IsPrivate
        internal int _paramCount;
        internal delegate*<object, object[], object> _invoker;
#pragma warning restore CS0649
        public override Type DeclaringType => _declaringType;
        public override string Name => _name ?? string.Empty;
        public override Type ReturnType => _returnType ?? typeof(void);
        public override bool IsPublic => (_flags & 1) != 0;
        public override bool IsStatic => (_flags & 2) != 0;
        public override bool IsPrivate => (_flags & 4) != 0;
        public override object Invoke(object obj, object[] parameters)
        {
            if (_invoker == null) throw new NotSupportedException("Method metadata not retained for invocation.");
            return _invoker(obj, parameters);
        }
    }

    internal sealed unsafe class RuntimeConstructorInfo : ConstructorInfo
    {
#pragma warning disable CS0649
        internal Type _declaringType;
        internal int _flags; // bit0:IsPublic, bit1:IsPrivate
        internal int _paramCount;
        internal delegate*<object[], object> _invoker;
        internal ParameterInfo[] _parameters;
#pragma warning restore CS0649
        public override Type DeclaringType => _declaringType;
        public override bool IsPublic => (_flags & 1) != 0;
        public override bool IsPrivate => (_flags & 2) != 0;
        public override object Invoke(object obj, object[] parameters) => Invoke(parameters);
        public override object Invoke(object[] parameters)
        {
            if (_invoker == null) throw new NotSupportedException("Constructor metadata not retained for invocation.");
            return _invoker(parameters);
        }
        public override ParameterInfo[] GetParameters() => RuntimeParameterInfo.CopyFromImmutable(_parameters);
    }

    internal sealed unsafe class RuntimeParameterInfo : ParameterInfo
    {
#pragma warning disable CS0649
        internal Type _parameterType;
        internal string _name;
        internal int _position;
#pragma warning restore CS0649
        public override Type ParameterType => _parameterType ?? typeof(object);
        public override string Name => _name ?? string.Empty;
        public override int Position => _position;

        internal static ParameterInfo[] CopyFromImmutable(ParameterInfo[] src)
        {
            if (src == null || src.Length == 0) return Array.Empty<ParameterInfo>();
            if (!(src[0] is RuntimeParameterInfo))
                throw new InvalidOperationException("Invalid constructor parameter metadata.");
            var copy = new ParameterInfo[src.Length];
            for (int i = 0; i < src.Length; i++) copy[i] = src[i];
            return copy;
        }
    }

    internal sealed unsafe class RuntimeFieldInfo : FieldInfo
    {
#pragma warning disable CS0649
        internal Type _declaringType;
        internal string _name;
        internal Type _fieldType;
        internal int _flags; // bit0:IsPublic, bit1:IsStatic, bit2:IsInitOnly, bit3:IsPrivate
        internal delegate*<object, object> _getter;
        internal delegate*<object, object, void> _setter;
#pragma warning restore CS0649
        public override Type DeclaringType => _declaringType;
        public override string Name => _name ?? string.Empty;
        public override Type FieldType => _fieldType ?? typeof(object);
        public override bool IsPublic => (_flags & 1) != 0;
        public override bool IsStatic => (_flags & 2) != 0;
        public override bool IsInitOnly => (_flags & 4) != 0;
        public override bool IsPrivate => (_flags & 8) != 0;
        public override object GetValue(object obj)
        {
            if (_getter == null) throw new NotSupportedException("Field getter metadata not retained.");
            return _getter(obj);
        }
        public override void SetValue(object obj, object value)
        {
            if (_setter == null) throw new NotSupportedException("Field setter metadata not retained.");
            _setter(obj, value);
        }
    }

    internal sealed unsafe class RuntimePropertyInfo : PropertyInfo
    {
#pragma warning disable CS0649
        internal Type _declaringType;
        internal string _name;
        internal Type _propertyType;
        internal int _flags; // bit0:CanRead, bit1:CanWrite, bit2:IsPublic, bit3:IsStatic
        internal delegate*<object, object> _getter;
        internal delegate*<object, object, void> _setter;
#pragma warning restore CS0649
        public override Type DeclaringType => _declaringType;
        public override string Name => _name ?? string.Empty;
        public override Type PropertyType => _propertyType ?? typeof(object);
        public override bool CanRead => (_flags & 1) != 0;
        public override bool CanWrite => (_flags & 2) != 0;
        internal bool IsPublic => (_flags & 4) != 0;
        internal bool IsStatic => (_flags & 8) != 0;

        public override object GetValue(object obj, object[] index)
        {
            if (_getter == null) throw new ArgumentException("Property Get method was not found.");
            return _getter(obj);
        }

        public override void SetValue(object obj, object value, object[] index)
        {
            if (_setter == null) throw new ArgumentException("Property Set method was not found.");
            _setter(obj, value);
        }
    }

    internal static class ReflectionFilter
    {
        public static bool Matches(bool isPublic, bool isStatic, Type declaringType, Type targetType, BindingFlags flags)
        {
            if ((flags & BindingFlags.DeclaredOnly) != 0 && !ReferenceEquals(declaringType, targetType))
                return false;
            bool wantPublic = (flags & BindingFlags.Public) != 0;
            bool wantNonPublic = (flags & BindingFlags.NonPublic) != 0;
            if (!wantPublic && !wantNonPublic) return false;
            if (isPublic && !wantPublic) return false;
            if (!isPublic && !wantNonPublic) return false;
            bool wantInstance = (flags & BindingFlags.Instance) != 0;
            bool wantStatic = (flags & BindingFlags.Static) != 0;
            if (!wantInstance && !wantStatic) return false;
            if (isStatic && !wantStatic) return false;
            if (!isStatic && !wantInstance) return false;
            return true;
        }

        public static bool NameEquals(string memberName, string query, BindingFlags flags)
        {
            var cmp = (flags & BindingFlags.IgnoreCase) != 0 ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            return string.Equals(memberName, query, cmp);
        }

        public static T[] Filter<T>(T[] source, Type targetType, BindingFlags flags, Func<T, (bool IsPublic, bool IsStatic, Type Declaring)> info)
            where T : MemberInfo
        {
            if (source == null || source.Length == 0) return Array.Empty<T>();
            int count = 0;
            for (int i = 0; i < source.Length; i++)
            {
                var (pub, stat, decl) = info(source[i]);
                if (Matches(pub, stat, decl, targetType, flags)) count++;
            }
            if (count == 0) return Array.Empty<T>();
            var res = new T[count];
            int idx = 0;
            for (int i = 0; i < source.Length; i++)
            {
                var (pub, stat, decl) = info(source[i]);
                if (Matches(pub, stat, decl, targetType, flags)) res[idx++] = source[i];
            }
            return res;
        }

        public static T FindByName<T>(T[] source, string name, Type targetType, BindingFlags flags, Func<T, (bool IsPublic, bool IsStatic, Type Declaring)> info)
            where T : MemberInfo
        {
            if (source == null) return null;
            for (int i = 0; i < source.Length; i++)
            {
                var item = source[i];
                var (pub, stat, decl) = info(item);
                if (Matches(pub, stat, decl, targetType, flags) && NameEquals(item.Name, name, flags))
                    return item;
            }
            return null;
        }
    }
}
