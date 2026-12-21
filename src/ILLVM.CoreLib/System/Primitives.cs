// ILLVM CoreLib 基元类型定义
namespace System
{
    /// <summary>所有引用类型的根基类（在 ILLVM 中由原子 ARC 自动管理生命周期）。</summary>
    public class Object
    {
        public Object() { }
    }

    /// <summary>所有值类型的基类。</summary>
    public abstract class ValueType : Object { }

    /// <summary>所有枚举类型的基类。</summary>
    public abstract class Enum : ValueType { }

    /// <summary>表示方法无返回值。</summary>
    public struct Void { }

    public struct IntPtr
    {
        public static readonly IntPtr Zero;
    }
    public struct UIntPtr { }

    public abstract class Delegate : Object { }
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
