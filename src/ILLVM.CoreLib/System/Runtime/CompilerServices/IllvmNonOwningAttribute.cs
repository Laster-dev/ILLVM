namespace System.Runtime.CompilerServices
{
    /// <summary>
    /// 标记父对象拥有、子对象只读回指的 ARC 字段。此类字段不 retain/release 目标，
    /// 用于打破“父 -> 子 -> 父”的生命周期环，由 OwnershipAnalyzer 识别并降级为无所有权边。
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    internal sealed class IllvmNonOwningAttribute : Attribute
    {
    }
}
