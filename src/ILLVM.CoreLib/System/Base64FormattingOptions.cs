namespace System
{
    /// <summary>指定相关 Convert.ToBase64* 方法是否在输出中插入换行符。</summary>
    [Flags]
    public enum Base64FormattingOptions
    {
        None = 0,
        InsertLineBreaks = 1
    }
}

namespace System.Buffers
{
    /// <summary>定义可从基于 Span 的操作返回的值。</summary>
    public enum OperationStatus
    {
        Done = 0,
        DestinationTooSmall = 1,
        NeedMoreData = 2,
        InvalidData = 3
    }

    /// <summary>封装一个方法，该方法接收 Span 与任意只读状态参数。</summary>
    public delegate void SpanAction<T, in TArg>(Span<T> span, TArg arg);

    /// <summary>封装一个方法，该方法接收 ReadOnlySpan 与任意只读状态参数。</summary>
    public delegate void ReadOnlySpanAction<T, in TArg>(ReadOnlySpan<T> span, TArg arg);
}
