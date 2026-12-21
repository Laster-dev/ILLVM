namespace System
{
    /// <summary>无参数、无返回值的标准委托。</summary>
    public delegate void Action();

    /// <summary>1 个参数、无返回值的标准委托。</summary>
    public delegate void Action<in T>(T obj);

    /// <summary>2 个参数、无返回值的标准委托。</summary>
    public delegate void Action<in T1, in T2>(T1 arg1, T2 arg2);

    /// <summary>3 个参数、无返回值的标准委托。</summary>
    public delegate void Action<in T1, in T2, in T3>(T1 arg1, T2 arg2, T3 arg3);

    /// <summary>无参数、返回 TResult 的标准委托。</summary>
    public delegate TResult Func<out TResult>();

    /// <summary>1 个参数、返回 TResult 的标准委托。</summary>
    public delegate TResult Func<in T, out TResult>(T arg);

    /// <summary>2 个参数、返回 TResult 的标准委托。</summary>
    public delegate TResult Func<in T1, in T2, out TResult>(T1 arg1, T2 arg2);

    /// <summary>3 个参数、返回 TResult 的标准委托。</summary>
    public delegate TResult Func<in T1, in T2, in T3, out TResult>(T1 arg1, T2 arg2, T3 arg3);

    /// <summary>条件断言委托。</summary>
    public delegate bool Predicate<in T>(T obj);

    /// <summary>两元素比较委托。</summary>
    public delegate int Comparison<in T>(T x, T y);
}
