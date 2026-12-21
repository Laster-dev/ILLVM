namespace System.Runtime.CompilerServices
{
    /// <summary>指示方法为 C# 扩展方法（编译期特性，零运行时开销）。</summary>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class | AttributeTargets.Assembly)]
    public sealed class ExtensionAttribute : Attribute
    {
        public ExtensionAttribute() { }
    }
}
