namespace System
{
    /// <summary>指定是否对字符串拆分操作的结果应用空子字符串移除与空白裁剪。</summary>
    [Flags]
    public enum StringSplitOptions
    {
        None = 0,
        RemoveEmptyEntries = 1,
        TrimEntries = 2
    }
}
