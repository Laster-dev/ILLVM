// ILLVM CoreLib 基元类型定义
namespace System
{
    /// <summary>所有引用类型的根基类（在 ILLVM 中由原子 ARC 自动管理生命周期）。</summary>
    public class Object
    {
        public Object() { }
        public virtual string ToString() => "";
        public virtual bool Equals(object obj) => this == obj;
        public virtual int GetHashCode() => 0;
        protected object MemberwiseClone() => throw new NotSupportedException("Object.MemberwiseClone requires runtime type metadata and is not supported in ILLVM.");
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
    public abstract class Enum : ValueType { }

    /// <summary>表示方法无返回值。</summary>
    public struct Void { }

#pragma warning disable CS0660, CS0661
    public struct IntPtr : IEquatable<IntPtr>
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

    public struct UIntPtr : IEquatable<UIntPtr>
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

    public abstract class Delegate : Object
    {
        public static Delegate Combine(Delegate a, Delegate b) => b ?? a;
        public static Delegate Remove(Delegate source, Delegate value) => ReferenceEquals(source, value) ? null : source;
    }
    public abstract class MulticastDelegate : Delegate { }
    public abstract class Attribute : Object { }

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
        public AttributeUsageAttribute(AttributeTargets validOn) { }
        public bool AllowMultiple { get; set; }
        public bool Inherited { get; set; }
    }

    public interface IDisposable
    {
        void Dispose();
    }

    /* Roslyn 编译期必需的占位句柄类型（运行期反射已禁用?*/
    public struct RuntimeTypeHandle { }
    public struct RuntimeFieldHandle { }
    public struct RuntimeMethodHandle { }
    public abstract class Type : Object { }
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
