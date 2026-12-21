namespace System.Collections.Generic
{
    /// <summary>支持在泛型集合上进行简单迭代（对齐 .NET 11：继承 IDisposable 与 IEnumerator）。</summary>
    public interface IEnumerator<out T> : IDisposable, IEnumerator
    {
        new T Current { get; }
        object IEnumerator.Current => throw new NotSupportedException("Non-generic IEnumerator.Current boxing is forbidden in ILLVM.");
    }

    /// <summary>公开枚举数，该枚举数支持在指定类型的集合上进行简单迭代（对齐 .NET 11：继承 IEnumerable）。</summary>
    public interface IEnumerable<out T> : IEnumerable
    {
        new IEnumerator<T> GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
