namespace System
{
    /// <summary>表示键盘上的 Shift、Alt 和 Ctrl 修饰键。</summary>
    [Flags]
    public enum ConsoleModifiers
    {
        None = 0,
        Alt = 1,
        Shift = 2,
        Control = 4
    }
}
