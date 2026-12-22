// ISynchronizeInvoke.cs
#nullable enable

namespace System.ComponentModel
{
    /// <summary>
    /// Provides a way to synchronize asynchronous operations with the thread that owns an object.
    /// </summary>
    public interface ISynchronizeInvoke
    {
        bool InvokeRequired { get; }

        IAsyncResult BeginInvoke(Delegate method, object?[]? args);

        object? EndInvoke(IAsyncResult result);

        object? Invoke(Delegate method, object?[]? args);
    }
}
