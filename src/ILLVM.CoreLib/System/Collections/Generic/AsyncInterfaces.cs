using System.Threading;
using System.Threading.Tasks;

namespace System
{
    /// <summary>提供用于异步释放非托管资源的机制（支持 await using，对齐 .NET 11）。</summary>
    public interface IAsyncDisposable
    {
        ValueTask DisposeAsync();
    }
}

namespace System.Collections.Generic
{
    /// <summary>公开异步枚举数，支持 await foreach（对齐 .NET 11）。</summary>
    public interface IAsyncEnumerable<out T>
    {
        IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default);
    }

    /// <summary>支持对泛型集合进行简单异步迭代（对齐 .NET 11）。</summary>
    public interface IAsyncEnumerator<out T> : IAsyncDisposable
    {
        ValueTask<bool> MoveNextAsync();
        T Current { get; }
    }
}
