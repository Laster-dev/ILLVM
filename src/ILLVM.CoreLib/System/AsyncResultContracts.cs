// AsyncResultContracts.cs
#nullable enable

using System.Threading;

namespace System
{
    public interface IAsyncResult
    {
        object? AsyncState { get; }

        WaitHandle AsyncWaitHandle { get; }

        bool CompletedSynchronously { get; }

        bool IsCompleted { get; }
    }

    public delegate void AsyncCallback(IAsyncResult ar);
}
