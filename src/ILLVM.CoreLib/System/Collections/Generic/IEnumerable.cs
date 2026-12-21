namespace System.Collections.Generic
{
    /// <summary>支持在泛型集合上进行简单迭代。</summary>
    public interface IEnumerator<out T> : IDisposable
    {
        T Current { get; }
        bool MoveNext();
        void Reset();
    }

    /// <summary>公开枚举数，该枚举数支持在指定类型的集合上进行简单迭代。</summary>
    public interface IEnumerable<out T>
    {
        IEnumerator<T> GetEnumerator();
    }
}
