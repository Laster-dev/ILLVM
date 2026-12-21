namespace System.Runtime.CompilerServices
{
    /// <summary>指示某值类型包含非托管固定大小缓冲区数组（Roslyn fixed 缓冲区必需）。</summary>
    [AttributeUsage(AttributeTargets.Struct)]
    public sealed class UnsafeValueTypeAttribute : Attribute
    {
    }

    /// <summary>标记由 C# fixed 关键字生成的固定大小缓冲区字段元数据（编译期特性）。</summary>
    [AttributeUsage(AttributeTargets.Field, Inherited = false)]
    public sealed class FixedBufferAttribute : Attribute
    {
        public Type ElementType { get; }
        public int Length { get; }

        public FixedBufferAttribute(Type elementType, int length)
        {
            ElementType = elementType;
            Length = length;
        }
    }

    /// <summary>标记字段为 volatile 的修饰符类型（Roslyn 生成 modreq(IsVolatile) 与 volatile. 前缀所需）。</summary>
    public static class IsVolatile
    {
    }

    /// <summary>指示非托管函数指针使用 Cdecl 调用约定。</summary>
    public class CallConvCdecl
    {
        public CallConvCdecl() { }
    }

    /// <summary>指示非托管函数指针使用 Stdcall 调用约定。</summary>
    public class CallConvStdcall
    {
        public CallConvStdcall() { }
    }

    /// <summary>指示非托管函数指针使用 Fastcall 调用约定。</summary>
    public class CallConvFastcall
    {
        public CallConvFastcall() { }
    }

    /// <summary>指示非托管函数指针使用 Thiscall 调用约定。</summary>
    public class CallConvThiscall
    {
        public CallConvThiscall() { }
    }
}
