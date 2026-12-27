// ILLVM CoreLib 基元类型定义
namespace System
{
    /// <summary>所有引用类型的根基类（在 ILLVM 中由原子 ARC 自动管理生命周期）。</summary>
    public class Object
    {
        public Object() { }
        ~Object() { }
        public virtual string ToString() => "";
        public virtual bool Equals(object obj) => this == obj;
        public virtual int GetHashCode() => Runtime.CompilerServices.RuntimeHelpers.ObjectHash(this);
        public Type GetType() => null; // 编译器内建：闭世界静态 Type 标识（按需零开销）
        protected object MemberwiseClone() => Runtime.CompilerServices.CompilerIntrinsics.MemberwiseClone(this);
        public static bool ReferenceEquals(object objA, object objB) => objA == objB;
        public static bool Equals(object objA, object objB)
        {
            if (objA == objB) return true;
            if (objA == null || objB == null) return false;
            return objA.Equals(objB);
        }
    }

    /// <summary>所有值类型的基类。</summary>
    public abstract class ValueType : Object { }

    /// <summary>所有枚举类型的基类。</summary>
    public abstract partial class Enum : ValueType
    {
        public bool HasFlag(Enum flag) => false; // 编译器零装箱内建
        public static TEnum[] GetValues<TEnum>() where TEnum : struct, Enum => Array.Empty<TEnum>();
        public static string[] GetNames<TEnum>() where TEnum : struct, Enum => Array.Empty<string>();
        public static bool IsDefined<TEnum>(TEnum value) where TEnum : struct, Enum => false;
        public static bool TryParse<TEnum>(string value, out TEnum result) where TEnum : struct, Enum { result = default; return false; }
        public static bool TryParse<TEnum>(string value, bool ignoreCase, out TEnum result) where TEnum : struct, Enum { result = default; return false; }
        public static bool TryParse<TEnum>(ReadOnlySpan<char> value, out TEnum result) where TEnum : struct, Enum { result = default; return false; }
        public static bool TryParse<TEnum>(ReadOnlySpan<char> value, bool ignoreCase, out TEnum result) where TEnum : struct, Enum { result = default; return false; }
    }

    /// <summary>表示方法无返回值。</summary>
    public struct Void { }

#pragma warning disable CS0660, CS0661
    public partial struct IntPtr : IEquatable<IntPtr>
    {
        public static readonly IntPtr Zero;
        public static int Size => 8;

        public unsafe IntPtr(void* value) { fixed (IntPtr* p = &this) *(void**)p = value; }
        public unsafe IntPtr(int value) { fixed (IntPtr* p = &this) *(void**)p = (void*)(long)value; }
        public unsafe IntPtr(long value) { fixed (IntPtr* p = &this) *(void**)p = (void*)value; }

        public unsafe void* ToPointer()
        {
            fixed (IntPtr* p = &this) return *(void**)p;
        }

        public unsafe long ToInt64() => (long)ToPointer();
        public unsafe int ToInt32() => (int)(long)ToPointer();
        public bool Equals(IntPtr other) => ToInt64() == other.ToInt64();
        public override int GetHashCode() => ToInt32();
        public override string ToString() => ToInt64().ToString();

        public static bool operator ==(IntPtr a, IntPtr b) => a.ToInt64() == b.ToInt64();
        public static bool operator !=(IntPtr a, IntPtr b) => a.ToInt64() != b.ToInt64();
        public static explicit operator long(IntPtr value) => value.ToInt64();
        public static explicit operator int(IntPtr value) => value.ToInt32();
        public static unsafe explicit operator void*(IntPtr value) => value.ToPointer();
        public static unsafe explicit operator IntPtr(long value) { void* p = (void*)value; return *(IntPtr*)&p; }
        public static unsafe explicit operator IntPtr(int value) { void* p = (void*)(long)value; return *(IntPtr*)&p; }
        public static unsafe explicit operator IntPtr(void* value) => *(IntPtr*)&value;
    }

    public partial struct UIntPtr : IEquatable<UIntPtr>
    {
        public static readonly UIntPtr Zero;
        public static int Size => 8;

        public unsafe UIntPtr(void* value) { fixed (UIntPtr* p = &this) *(void**)p = value; }
        public unsafe UIntPtr(uint value) { fixed (UIntPtr* p = &this) *(void**)p = (void*)(ulong)value; }
        public unsafe UIntPtr(ulong value) { fixed (UIntPtr* p = &this) *(void**)p = (void*)value; }

        public unsafe void* ToPointer()
        {
            fixed (UIntPtr* p = &this) return *(void**)p;
        }

        public unsafe ulong ToUInt64() => (ulong)ToPointer();
        public unsafe uint ToUInt32() => (uint)(ulong)ToPointer();
        public bool Equals(UIntPtr other) => ToUInt64() == other.ToUInt64();
        public override int GetHashCode() => (int)ToUInt32();
        public override string ToString() => ToUInt64().ToString();

        public static bool operator ==(UIntPtr a, UIntPtr b) => a.ToUInt64() == b.ToUInt64();
        public static bool operator !=(UIntPtr a, UIntPtr b) => a.ToUInt64() != b.ToUInt64();
        public static explicit operator ulong(UIntPtr value) => value.ToUInt64();
        public static explicit operator uint(UIntPtr value) => value.ToUInt32();
        public static unsafe explicit operator void*(UIntPtr value) => value.ToPointer();
        public static unsafe explicit operator UIntPtr(ulong value) { void* p = (void*)value; return *(UIntPtr*)&p; }
        public static unsafe explicit operator UIntPtr(uint value) { void* p = (void*)(ulong)value; return *(UIntPtr*)&p; }
        public static unsafe explicit operator UIntPtr(void* value) => *(UIntPtr*)&value;
    }
#pragma warning restore CS0660, CS0661

    public abstract partial class Delegate : Object
    {
        [Runtime.InteropServices.DllImport("illvm_runtime", EntryPoint = "illvm_delegate_get_target")]
        private static extern object NativeGetTarget(Delegate d);

        [Runtime.InteropServices.DllImport("illvm_runtime", EntryPoint = "illvm_delegate_combine")]
        private static extern Delegate NativeCombine(Delegate a, Delegate b);

        [Runtime.InteropServices.DllImport("illvm_runtime", EntryPoint = "illvm_delegate_remove")]
        private static extern Delegate NativeRemove(Delegate source, Delegate value);

        [Runtime.InteropServices.DllImport("illvm_runtime", EntryPoint = "illvm_delegate_equals")]
        private static extern int NativeEquals(Delegate a, Delegate b);

        [Runtime.InteropServices.DllImport("illvm_runtime", EntryPoint = "illvm_delegate_hash")]
        private static extern int NativeHash(Delegate d);

        public object Target => NativeGetTarget(this);
        public Reflection.MethodInfo Method => null;
        public static Delegate Combine(Delegate a, Delegate b) => NativeCombine(a, b);
        public static Delegate Remove(Delegate source, Delegate value) => NativeRemove(source, value);
        public override bool Equals(object obj) => obj is Delegate d && NativeEquals(this, d) != 0;
        public override int GetHashCode() => NativeHash(this);
        public static bool operator ==(Delegate d1, Delegate d2) => NativeEquals(d1, d2) != 0;
        public static bool operator !=(Delegate d1, Delegate d2) => NativeEquals(d1, d2) == 0;
    }
    public abstract partial class MulticastDelegate : Delegate { }
    public abstract partial class Attribute : Object { }

    [Flags]
    public enum AttributeTargets
    {
        Assembly = 1,
        Module = 2,
        Class = 4,
        Struct = 8,
        Enum = 16,
        Constructor = 32,
        Method = 64,
        Property = 128,
        Field = 256,
        Event = 512,
        Interface = 1024,
        Parameter = 2048,
        Delegate = 4096,
        ReturnValue = 8192,
        GenericParameter = 16384,
        All = 32767
    }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class AttributeUsageAttribute : Attribute
    {
        public AttributeTargets ValidOn { get; }
        public AttributeUsageAttribute(AttributeTargets validOn) { ValidOn = validOn; }
        public bool AllowMultiple { get; set; }
        public bool Inherited { get; set; }
    }

    public interface IDisposable
    {
        void Dispose();
    }

    public struct RuntimeTypeHandle
    {
        public IntPtr Value => IntPtr.Zero;
    }
    public struct RuntimeFieldHandle { }
    public struct RuntimeMethodHandle { }

    /// <summary>
    /// 闭世界静态类型标识（第一层零反射 Type：仅包含 .rdata 永生常量元数据，0 堆分配，未调用时 0 字节开销）。
    /// 字段布局（与编译器 IrModuleContext.GetOrCreateTypeGlobal 严格一致）：
    /// [1]=_typeId, [2]=_baseType, [3]=_name, [4]=_fullName, [5]=_flags
    /// </summary>
    public abstract class Type : Object, IEquatable<Type>
    {
#pragma warning disable CS0649
        internal int _typeId;
        internal Type _baseType;
        internal string _name;
        internal Type _underlyingType;
        internal int _flags; // bit0:ValueType, bit1:Interface, bit2:Enum, bit3:Abstract, bit4:Sealed, bit5:Array, bit6:Primitive, bit7:CompilerGenerated, bit8:Flags
#pragma warning restore CS0649

        public virtual string Name => _name ?? string.Empty;
        public virtual string FullName => _name ?? string.Empty;
        public virtual string Namespace
        {
            get
            {
                string fn = FullName;
                int dot = fn.LastIndexOf('.');
                return dot > 0 ? fn.Substring(0, dot) : string.Empty;
            }
        }
        public virtual Type BaseType => _baseType;
        public virtual Reflection.Assembly Assembly => Reflection.Assembly.GetExecutingAssembly();
        public virtual RuntimeTypeHandle TypeHandle
        {
            get
            {
                IntPtr p = (IntPtr)_typeId;
                return Runtime.CompilerServices.Unsafe.As<IntPtr, RuntimeTypeHandle>(ref p);
            }
        }

        public static RuntimeTypeHandle GetTypeHandle(object o)
        {
            if (o == null) throw new ArgumentNullException("o");
            return o.GetType().TypeHandle;
        }

        public virtual bool IsSubclassOf(Type c)
        {
            if (c == null || ReferenceEquals(this, c)) return false;
            for (Type cur = _baseType; cur != null; cur = cur._baseType)
            {
                if (ReferenceEquals(cur, c)) return true;
            }
            return false;
        }

        public bool IsValueType => (_flags & 1) != 0;
        public bool IsInterface => (_flags & 2) != 0;
        public bool IsEnum => (_flags & 4) != 0;
        public bool IsAbstract => (_flags & 8) != 0;
        public bool IsSealed => (_flags & 16) != 0;
        public bool IsArray => (_flags & 32) != 0;
        public bool IsPrimitive => (_flags & 64) != 0;
        public bool IsClass => (_flags & 3) == 0;

        public virtual bool IsAssignableFrom(Type c)
        {
            if (c == null) return false;
            if (ReferenceEquals(this, c)) return true;
            for (Type cur = c._baseType; cur != null; cur = cur._baseType)
                if (ReferenceEquals(this, cur)) return true;
            if (IsInterface)
                return Runtime.CompilerServices.CompilerIntrinsics.TypeImplementsInterface(c._typeId, _typeId);
            return false;
        }

        public bool IsAssignableTo(Type targetType) => targetType != null && targetType.IsAssignableFrom(this);
        public virtual bool IsInstanceOfType(object o)
        {
            if (o == null) return false;
            Type ot = o.GetType();
            if (IsAssignableFrom(ot)) return true;
            return _underlyingType != null && ReferenceEquals(_underlyingType, ot);
        }
        public virtual bool IsDefined(Type attributeType, bool inherit)
        {
            if (attributeType == typeof(Runtime.CompilerServices.CompilerGeneratedAttribute))
                return (_flags & 128) != 0;
            if (attributeType == typeof(FlagsAttribute))
                return (_flags & 256) != 0;
            return false;
        }

        private const Reflection.BindingFlags DefaultLookup = Reflection.BindingFlags.Instance | Reflection.BindingFlags.Static | Reflection.BindingFlags.Public;

        public Reflection.PropertyInfo[] GetProperties() => GetProperties(DefaultLookup);
        public virtual Reflection.PropertyInfo[] GetProperties(Reflection.BindingFlags bindingAttr)
            => Reflection.ReflectionFilter.Filter(
                Runtime.CompilerServices.CompilerIntrinsics.GetPropertiesForType(_typeId),
                this, bindingAttr,
                static p => p is Reflection.RuntimePropertyInfo rp ? (rp.IsPublic, rp.IsStatic, rp._declaringType) : (true, false, p.DeclaringType));

        public Reflection.PropertyInfo GetProperty(string name) => GetProperty(name, DefaultLookup);
        public virtual Reflection.PropertyInfo GetProperty(string name, Reflection.BindingFlags bindingAttr)
        {
            if (name == null) throw new ArgumentNullException(nameof(name));
            return Reflection.ReflectionFilter.FindByName(
                Runtime.CompilerServices.CompilerIntrinsics.GetPropertiesForType(_typeId),
                name, this, bindingAttr,
                static p => p is Reflection.RuntimePropertyInfo rp ? (rp.IsPublic, rp.IsStatic, rp._declaringType) : (true, false, p.DeclaringType));
        }

        public Reflection.FieldInfo[] GetFields() => GetFields(DefaultLookup);
        public virtual Reflection.FieldInfo[] GetFields(Reflection.BindingFlags bindingAttr)
            => Reflection.ReflectionFilter.Filter(
                Runtime.CompilerServices.CompilerIntrinsics.GetFieldsForType(_typeId),
                this, bindingAttr,
                static f => (f.IsPublic, f.IsStatic, f.DeclaringType));

        public Reflection.FieldInfo GetField(string name) => GetField(name, DefaultLookup);
        public virtual Reflection.FieldInfo GetField(string name, Reflection.BindingFlags bindingAttr)
        {
            if (name == null) throw new ArgumentNullException(nameof(name));
            return Reflection.ReflectionFilter.FindByName(
                Runtime.CompilerServices.CompilerIntrinsics.GetFieldsForType(_typeId),
                name, this, bindingAttr,
                static f => (f.IsPublic, f.IsStatic, f.DeclaringType));
        }

        public Reflection.ConstructorInfo[] GetConstructors() => GetConstructors(Reflection.BindingFlags.Public | Reflection.BindingFlags.Instance);
        public virtual Reflection.ConstructorInfo[] GetConstructors(Reflection.BindingFlags bindingAttr)
            => Reflection.ReflectionFilter.Filter(
                Runtime.CompilerServices.CompilerIntrinsics.GetConstructorsForType(_typeId),
                this, bindingAttr,
                static c => (c.IsPublic, c.IsStatic, c.DeclaringType));

        public Reflection.MethodInfo[] GetMethods() => GetMethods(DefaultLookup);
        public virtual Reflection.MethodInfo[] GetMethods(Reflection.BindingFlags bindingAttr)
            => Reflection.ReflectionFilter.Filter(
                Runtime.CompilerServices.CompilerIntrinsics.GetMethodsForType(_typeId),
                this, bindingAttr,
                static m => (m.IsPublic, m.IsStatic, m.DeclaringType));

        public Reflection.MethodInfo GetMethod(string name) => GetMethod(name, DefaultLookup);
        public virtual Reflection.MethodInfo GetMethod(string name, Reflection.BindingFlags bindingAttr)
        {
            if (name == null) throw new ArgumentNullException(nameof(name));
            return Reflection.ReflectionFilter.FindByName(
                Runtime.CompilerServices.CompilerIntrinsics.GetMethodsForType(_typeId),
                name, this, bindingAttr,
                static m => (m.IsPublic, m.IsStatic, m.DeclaringType));
        }

        public static Type GetTypeFromHandle(RuntimeTypeHandle handle) => null; // 编译器内建

        public static bool operator ==(Type left, Type right) => ReferenceEquals(left, right);
        public static bool operator !=(Type left, Type right) => !ReferenceEquals(left, right);
        public override bool Equals(object o) => ReferenceEquals(this, o);
        public static readonly Type[] EmptyTypes = Array.Empty<Type>();
        public virtual bool IsGenericType => false;
        public virtual bool IsGenericTypeDefinition => false;
        public virtual bool IsByRefLike => false;
        public virtual bool IsPointer => false;
        public virtual bool IsFunctionPointer => false;
        public virtual bool ContainsGenericParameters => false;
        public virtual Type[] GetInterfaces() => EmptyTypes;
        public virtual Type GetElementType() => null;
        public virtual int GetArrayRank() => throw new ArgumentException("Must be an array type.");
        public virtual Type[] GetGenericArguments() => EmptyTypes;
        public virtual Type GetGenericTypeDefinition() => throw new InvalidOperationException("This operation is only valid on generic types.");
        public virtual Type MakeGenericType(params Type[] typeArguments) => throw new NotSupportedException("Dynamic generic type instantiation is not supported in zero-reflection AOT.");
        public virtual Reflection.ConstructorInfo GetConstructor(Type[] types)
        {
            if (types == null) throw new ArgumentNullException(nameof(types));
            Reflection.ConstructorInfo[] ctors = GetConstructors();
            for (int i = 0; i < ctors.Length; i++)
            {
                Reflection.ParameterInfo[] ps = ctors[i].GetParameters();
                if (ps.Length != types.Length) continue;
                bool match = true;
                for (int j = 0; j < ps.Length; j++)
                {
                    if (!ReferenceEquals(ps[j].ParameterType, types[j])) { match = false; break; }
                }
                if (match) return ctors[i];
            }
            return null;
        }
        public virtual Reflection.ConstructorInfo GetConstructor(Reflection.BindingFlags bindingAttr, object binder, Type[] types, object modifiers)
            => GetConstructor(types);
        public virtual Reflection.MethodInfo GetMethod(string name, Reflection.BindingFlags bindingAttr, object binder, Type[] types, object modifiers)
            => GetMethod(name);
        public virtual object[] GetCustomAttributes(bool inherit) => Array.Empty<object>();
        public virtual object[] GetCustomAttributes(Type attributeType, bool inherit) => Array.Empty<object>();
        public virtual Collections.Generic.IList<Reflection.CustomAttributeData> GetCustomAttributesData() => Array.Empty<Reflection.CustomAttributeData>();
        public virtual Collections.Generic.IEnumerable<Reflection.CustomAttributeData> CustomAttributes => GetCustomAttributesData();

        public bool Equals(Type o) => ReferenceEquals(this, o);
        public override int GetHashCode() => _typeId;
        public override string ToString() => FullName;
    }
    public class ParamArrayAttribute : Attribute { }
}

namespace System.Reflection
{
    /// <summary>?C# 。</summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface)]
    public sealed class DefaultMemberAttribute : Attribute
    {
        public string MemberName { get; }
        public DefaultMemberAttribute(string memberName) { MemberName = memberName; }
    }
}

namespace System.Collections
{
    /// <summary>?C# 编译器验?foreach 语法所需的接口声明（数组 foreach 。</summary>
    public interface IEnumerator
    {
        object Current { get; }
        bool MoveNext();
        void Reset();
    }

    /// <summary>?C# 编译器验?foreach 。</summary>
    public interface IEnumerable
    {
        IEnumerator GetEnumerator();
    }
}
