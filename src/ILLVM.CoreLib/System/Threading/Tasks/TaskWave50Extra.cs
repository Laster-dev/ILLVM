#nullable enable

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;

namespace System.Threading.Tasks;

[Flags]
public enum ConfigureAwaitOptions
{
    None = 0,
    ContinueOnCapturedContext = 1,
    SuppressThrowing = 2,
    ForceYielding = 4
}

public partial class Task
{
    public Task(Action action)
        : this(action ?? throw new ArgumentNullException("action"), null, null, CancellationToken.None, TaskCreationOptions.None, isCreated: true) { }

    public Task(Action action, CancellationToken cancellationToken)
        : this(action ?? throw new ArgumentNullException("action"), null, null, cancellationToken, TaskCreationOptions.None, isCreated: true) { }

    public Task(Action action, CancellationToken cancellationToken, TaskCreationOptions creationOptions)
        : this(action ?? throw new ArgumentNullException("action"), null, null, cancellationToken, creationOptions, isCreated: true) { }

    public Task(Action action, TaskCreationOptions creationOptions)
        : this(action ?? throw new ArgumentNullException("action"), null, null, CancellationToken.None, creationOptions, isCreated: true) { }

    public Task(Action<object?> action, object? state)
        : this(null, action ?? throw new ArgumentNullException("action"), state, CancellationToken.None, TaskCreationOptions.None, isCreated: true) { }

    public Task(Action<object?> action, object? state, CancellationToken cancellationToken)
        : this(null, action ?? throw new ArgumentNullException("action"), state, cancellationToken, TaskCreationOptions.None, isCreated: true) { }

    public Task(Action<object?> action, object? state, CancellationToken cancellationToken, TaskCreationOptions creationOptions)
        : this(null, action ?? throw new ArgumentNullException("action"), state, cancellationToken, creationOptions, isCreated: true) { }

    public Task(Action<object?> action, object? state, TaskCreationOptions creationOptions)
        : this(null, action ?? throw new ArgumentNullException("action"), state, CancellationToken.None, creationOptions, isCreated: true) { }

    public static int? CurrentId
        => throw new PlatformNotSupportedException();

    public TaskCreationOptions CreationOptions => _creationOptions;

    public int Id
        => throw new PlatformNotSupportedException();

    public object? AsyncState => _asyncState;

    public ConfiguredTaskAwaitable ConfigureAwait(ConfigureAwaitOptions options)
        => throw new PlatformNotSupportedException();

    public Task ContinueWith(Action<Task, object?> continuationAction, object? state)
        => throw new PlatformNotSupportedException();

    public Task ContinueWith(Action<Task, object?> continuationAction, object? state, CancellationToken cancellationToken)
        => throw new PlatformNotSupportedException();

    public Task ContinueWith(Action<Task, object?> continuationAction, object? state, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
        => throw new PlatformNotSupportedException();

    public Task ContinueWith(Action<Task, object?> continuationAction, object? state, TaskContinuationOptions continuationOptions)
        => throw new PlatformNotSupportedException();

    public Task ContinueWith(Action<Task, object?> continuationAction, object? state, TaskScheduler scheduler)
        => throw new PlatformNotSupportedException();

    public Task ContinueWith(Action<Task> continuationAction, CancellationToken cancellationToken)
        => throw new PlatformNotSupportedException();

    public Task ContinueWith(Action<Task> continuationAction, TaskContinuationOptions continuationOptions)
        => throw new PlatformNotSupportedException();

    public Task<TResult> ContinueWith<TResult>(Func<Task, TResult> continuationFunction)
        => throw new PlatformNotSupportedException();

    public Task<TResult> ContinueWith<TResult>(Func<Task, TResult> continuationFunction, CancellationToken cancellationToken)
        => throw new PlatformNotSupportedException();

    public Task<TResult> ContinueWith<TResult>(Func<Task, TResult> continuationFunction, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
        => throw new PlatformNotSupportedException();

    public Task<TResult> ContinueWith<TResult>(Func<Task, TResult> continuationFunction, TaskContinuationOptions continuationOptions)
        => throw new PlatformNotSupportedException();

    public Task<TResult> ContinueWith<TResult>(Func<Task, TResult> continuationFunction, TaskScheduler scheduler)
        => throw new PlatformNotSupportedException();

    public Task<TResult> ContinueWith<TResult>(Func<Task, object?, TResult> continuationFunction, object? state)
        => throw new PlatformNotSupportedException();

    public Task<TResult> ContinueWith<TResult>(Func<Task, object?, TResult> continuationFunction, object? state, CancellationToken cancellationToken)
        => throw new PlatformNotSupportedException();

    public Task<TResult> ContinueWith<TResult>(Func<Task, object?, TResult> continuationFunction, object? state, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
        => throw new PlatformNotSupportedException();

    public Task<TResult> ContinueWith<TResult>(Func<Task, object?, TResult> continuationFunction, object? state, TaskContinuationOptions continuationOptions)
        => throw new PlatformNotSupportedException();

    public Task<TResult> ContinueWith<TResult>(Func<Task, object?, TResult> continuationFunction, object? state, TaskScheduler scheduler)
        => throw new PlatformNotSupportedException();

    public Task WaitAsync(TimeSpan timeout, TimeProvider timeProvider)
        => throw new PlatformNotSupportedException();

    public Task WaitAsync(TimeSpan timeout, TimeProvider timeProvider, CancellationToken cancellationToken)
        => throw new PlatformNotSupportedException();

    public bool Wait(TimeSpan timeout)
        => throw new PlatformNotSupportedException();

    public bool Wait(TimeSpan timeout, CancellationToken cancellationToken)
        => throw new PlatformNotSupportedException();

    public bool Wait(int millisecondsTimeout, CancellationToken cancellationToken)
        => throw new PlatformNotSupportedException();

    public void Wait(CancellationToken cancellationToken)
        => throw new PlatformNotSupportedException();

    public static IAsyncEnumerable<Task<TResult>> WhenEach<TResult>(IEnumerable<Task<TResult>> tasks)
        => throw new PlatformNotSupportedException();

    public static IAsyncEnumerable<Task<TResult>> WhenEach<TResult>(ReadOnlySpan<Task<TResult>> tasks)
        => throw new PlatformNotSupportedException();

    public static IAsyncEnumerable<Task<TResult>> WhenEach<TResult>(params Task<TResult>[] tasks)
        => throw new PlatformNotSupportedException();

    public static IAsyncEnumerable<Task> WhenEach(IEnumerable<Task> tasks)
        => throw new PlatformNotSupportedException();

    public static IAsyncEnumerable<Task> WhenEach(ReadOnlySpan<Task> tasks)
        => throw new PlatformNotSupportedException();

    public static IAsyncEnumerable<Task> WhenEach(params Task[] tasks)
        => throw new PlatformNotSupportedException();

    public static Task Delay(TimeSpan delay, TimeProvider timeProvider)
        => throw new PlatformNotSupportedException();

    public static Task Delay(TimeSpan delay, TimeProvider timeProvider, CancellationToken cancellationToken)
        => throw new PlatformNotSupportedException();

    public static Task Run(Func<Task?> function, CancellationToken cancellationToken)
        => throw new PlatformNotSupportedException();

    public static Task<TResult> Run<TResult>(Func<Task<TResult>?> function, CancellationToken cancellationToken)
        => throw new PlatformNotSupportedException();

    public static Task WhenAll(params ReadOnlySpan<Task> tasks)
        => WhenAll(tasks.ToArray());

    public static Task<TResult[]> WhenAll<TResult>(params ReadOnlySpan<Task<TResult>> tasks)
        => WhenAll(tasks.ToArray());

    public static Task<Task<TResult>> WhenAny<TResult>(IEnumerable<Task<TResult>> tasks)
        => throw new PlatformNotSupportedException();

    public static Task<Task<TResult>> WhenAny<TResult>(params ReadOnlySpan<Task<TResult>> tasks)
        => throw new PlatformNotSupportedException();

    public static Task<Task<TResult>> WhenAny<TResult>(Task<TResult> task1, Task<TResult> task2)
        => throw new PlatformNotSupportedException();

    public static Task<Task> WhenAny(IEnumerable<Task> tasks)
        => throw new PlatformNotSupportedException();

    public static Task<Task> WhenAny(params ReadOnlySpan<Task> tasks)
        => throw new PlatformNotSupportedException();

    public static Task<Task> WhenAny(Task task1, Task task2)
        => throw new PlatformNotSupportedException();

    public static bool WaitAll(Task[] tasks, TimeSpan timeout)
        => throw new PlatformNotSupportedException();

    public static bool WaitAll(Task[] tasks, int millisecondsTimeout)
        => throw new PlatformNotSupportedException();

    public static bool WaitAll(Task[] tasks, int millisecondsTimeout, CancellationToken cancellationToken)
        => throw new PlatformNotSupportedException();

    public static void WaitAll(IEnumerable<Task> tasks, CancellationToken cancellationToken)
    {
        if (tasks == null) throw new ArgumentNullException("tasks");
        if (cancellationToken.IsCancellationRequested) throw new OperationCanceledException(cancellationToken);
        var list = new List<Task>();
        foreach (Task task in tasks)
        {
            if (task == null) throw new ArgumentException("The tasks argument contains a null reference.", "tasks");
            list.Add(task);
        }
        Exception[]? errors = null;
        for (int i = 0; i < list.Count; i++)
        {
            Task task = list[i];
            while (!task.IsCompleted)
            {
                if (cancellationToken.IsCancellationRequested) throw new OperationCanceledException(cancellationToken);
                task.Wait(10);
            }
            if (task.IsFaulted || task.IsCanceled)
            {
                try { task.Wait(); }
                catch (Exception ex)
                {
                    if (errors == null)
                    {
                        errors = new Exception[list.Count];
                    }
                    errors[i] = ex;
                }
            }
        }
        if (errors != null)
        {
            var actual = new List<Exception>();
            for (int i = 0; i < errors.Length; i++)
            {
                if (errors[i] != null) actual.Add(errors[i]);
            }
            throw new AggregateException(actual.ToArray());
        }
    }

    public static void WaitAll(IEnumerable<Task> tasks) => WaitAll(tasks, CancellationToken.None);

    public static void WaitAll(params ReadOnlySpan<Task> tasks) => WaitAll(tasks.ToArray(), CancellationToken.None);

    public static void WaitAll(params Task[] tasks) => WaitAll((IEnumerable<Task>)tasks, CancellationToken.None);

    public static void WaitAll(Task[] tasks, CancellationToken cancellationToken) => WaitAll((IEnumerable<Task>)tasks, cancellationToken);

    public static int WaitAny(params Task[] tasks)
        => throw new PlatformNotSupportedException();

    public static int WaitAny(Task[] tasks, CancellationToken cancellationToken)
        => throw new PlatformNotSupportedException();

    public static int WaitAny(Task[] tasks, TimeSpan timeout)
        => throw new PlatformNotSupportedException();

    public static int WaitAny(Task[] tasks, int millisecondsTimeout)
        => throw new PlatformNotSupportedException();

    public static int WaitAny(Task[] tasks, int millisecondsTimeout, CancellationToken cancellationToken)
        => throw new PlatformNotSupportedException();

    public void Dispose() => DisposeCore();

    public void RunSynchronously() => RunSynchronouslyCore();

    public void RunSynchronously(TaskScheduler scheduler)
    {
        if (scheduler == null) throw new ArgumentNullException("scheduler");
        RunSynchronouslyCore();
    }

    public void Start() => StartCore();

    public void Start(TaskScheduler scheduler)
    {
        if (scheduler == null) throw new ArgumentNullException("scheduler");
        StartCore();
    }
}

public partial class Task<TResult>
{
    public Task(Func<TResult> function)
        : this(function ?? throw new ArgumentNullException("function"), null, null, CancellationToken.None, TaskCreationOptions.None) { }

    public Task(Func<TResult> function, CancellationToken cancellationToken)
        : this(function ?? throw new ArgumentNullException("function"), null, null, cancellationToken, TaskCreationOptions.None) { }

    public Task(Func<TResult> function, CancellationToken cancellationToken, TaskCreationOptions creationOptions)
        : this(function ?? throw new ArgumentNullException("function"), null, null, cancellationToken, creationOptions) { }

    public Task(Func<TResult> function, TaskCreationOptions creationOptions)
        : this(function ?? throw new ArgumentNullException("function"), null, null, CancellationToken.None, creationOptions) { }

    public Task(Func<object?, TResult> function, object? state)
        : this(null, function ?? throw new ArgumentNullException("function"), state, CancellationToken.None, TaskCreationOptions.None) { }

    public Task(Func<object?, TResult> function, object? state, CancellationToken cancellationToken)
        : this(null, function ?? throw new ArgumentNullException("function"), state, cancellationToken, TaskCreationOptions.None) { }

    public Task(Func<object?, TResult> function, object? state, CancellationToken cancellationToken, TaskCreationOptions creationOptions)
        : this(null, function ?? throw new ArgumentNullException("function"), state, cancellationToken, creationOptions) { }

    public Task(Func<object?, TResult> function, object? state, TaskCreationOptions creationOptions)
        : this(null, function ?? throw new ArgumentNullException("function"), state, CancellationToken.None, creationOptions) { }

    public static new TaskFactory<TResult> Factory
        => throw new PlatformNotSupportedException();

    public new ConfiguredTaskAwaitable<TResult> ConfigureAwait(ConfigureAwaitOptions options)
        => throw new PlatformNotSupportedException();

    public Task ContinueWith(Action<Task<TResult>, object?> continuationAction, object? state)
        => throw new PlatformNotSupportedException();

    public Task ContinueWith(Action<Task<TResult>, object?> continuationAction, object? state, CancellationToken cancellationToken)
        => throw new PlatformNotSupportedException();

    public Task ContinueWith(Action<Task<TResult>, object?> continuationAction, object? state, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
        => throw new PlatformNotSupportedException();

    public Task ContinueWith(Action<Task<TResult>, object?> continuationAction, object? state, TaskContinuationOptions continuationOptions)
        => throw new PlatformNotSupportedException();

    public Task ContinueWith(Action<Task<TResult>, object?> continuationAction, object? state, TaskScheduler scheduler)
        => throw new PlatformNotSupportedException();

    public Task ContinueWith(Action<Task<TResult>> continuationAction, CancellationToken cancellationToken)
        => throw new PlatformNotSupportedException();

    public Task ContinueWith(Action<Task<TResult>> continuationAction, TaskContinuationOptions continuationOptions)
        => throw new PlatformNotSupportedException();

    public Task<TNewResult> ContinueWith<TNewResult>(Func<Task<TResult>, TNewResult> continuationFunction)
        => throw new PlatformNotSupportedException();

    public Task<TNewResult> ContinueWith<TNewResult>(Func<Task<TResult>, TNewResult> continuationFunction, CancellationToken cancellationToken)
        => throw new PlatformNotSupportedException();

    public Task<TNewResult> ContinueWith<TNewResult>(Func<Task<TResult>, TNewResult> continuationFunction, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
        => throw new PlatformNotSupportedException();

    public Task<TNewResult> ContinueWith<TNewResult>(Func<Task<TResult>, TNewResult> continuationFunction, TaskContinuationOptions continuationOptions)
        => throw new PlatformNotSupportedException();

    public Task<TNewResult> ContinueWith<TNewResult>(Func<Task<TResult>, TNewResult> continuationFunction, TaskScheduler scheduler)
        => throw new PlatformNotSupportedException();

    public Task<TNewResult> ContinueWith<TNewResult>(Func<Task<TResult>, object?, TNewResult> continuationFunction, object? state)
        => throw new PlatformNotSupportedException();

    public Task<TNewResult> ContinueWith<TNewResult>(Func<Task<TResult>, object?, TNewResult> continuationFunction, object? state, CancellationToken cancellationToken)
        => throw new PlatformNotSupportedException();

    public Task<TNewResult> ContinueWith<TNewResult>(Func<Task<TResult>, object?, TNewResult> continuationFunction, object? state, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
        => throw new PlatformNotSupportedException();

    public Task<TNewResult> ContinueWith<TNewResult>(Func<Task<TResult>, object?, TNewResult> continuationFunction, object? state, TaskContinuationOptions continuationOptions)
        => throw new PlatformNotSupportedException();

    public Task<TNewResult> ContinueWith<TNewResult>(Func<Task<TResult>, object?, TNewResult> continuationFunction, object? state, TaskScheduler scheduler)
        => throw new PlatformNotSupportedException();

    public new Task<TResult> WaitAsync(TimeSpan timeout)
        => throw new PlatformNotSupportedException();

    public new Task<TResult> WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
        => throw new PlatformNotSupportedException();

    public new Task<TResult> WaitAsync(TimeSpan timeout, TimeProvider timeProvider)
        => throw new PlatformNotSupportedException();

    public new Task<TResult> WaitAsync(TimeSpan timeout, TimeProvider timeProvider, CancellationToken cancellationToken)
        => throw new PlatformNotSupportedException();
}

public partial struct ValueTask
{
    public ValueTask Preserve()
        => throw new PlatformNotSupportedException();

    public bool Equals(ValueTask other)
        => throw new PlatformNotSupportedException();

    public override int GetHashCode()
        => throw new PlatformNotSupportedException();

    public static ValueTask FromException(Exception exception)
        => new ValueTask(Task.FromException(exception));

    public static ValueTask<TResult> FromException<TResult>(Exception exception)
        => throw new PlatformNotSupportedException();

    public static bool operator ==(ValueTask left, ValueTask right)
        => throw new PlatformNotSupportedException();

    public static bool operator !=(ValueTask left, ValueTask right)
        => throw new PlatformNotSupportedException();
}

public partial class TaskCompletionSource
{
    public TaskCompletionSource(object? state)
        => throw new PlatformNotSupportedException();

    public TaskCompletionSource(object? state, TaskCreationOptions creationOptions)
        => throw new PlatformNotSupportedException();

    public bool TrySetCanceled(CancellationToken cancellationToken)
        => throw new PlatformNotSupportedException();

    public bool TrySetException(IEnumerable<Exception> exceptions)
        => throw new PlatformNotSupportedException();

    public bool TrySetFromTask(Task completedTask)
        => throw new PlatformNotSupportedException();

    public void SetCanceled(CancellationToken cancellationToken)
        => throw new PlatformNotSupportedException();

    public void SetException(IEnumerable<Exception> exceptions)
        => throw new PlatformNotSupportedException();

    public void SetFromTask(Task completedTask)
        => throw new PlatformNotSupportedException();
}

public partial class TaskCompletionSource<TResult>
{
    public TaskCompletionSource(object? state)
        => throw new PlatformNotSupportedException();

    public TaskCompletionSource(object? state, TaskCreationOptions creationOptions)
        => throw new PlatformNotSupportedException();

    public bool TrySetCanceled(CancellationToken cancellationToken)
        => throw new PlatformNotSupportedException();

    public bool TrySetException(IEnumerable<Exception> exceptions)
        => throw new PlatformNotSupportedException();

    public bool TrySetFromTask(Task<TResult> completedTask)
        => throw new PlatformNotSupportedException();

    public void SetCanceled(CancellationToken cancellationToken)
        => throw new PlatformNotSupportedException();

    public void SetException(IEnumerable<Exception> exceptions)
        => throw new PlatformNotSupportedException();

    public void SetFromTask(Task<TResult> completedTask)
        => throw new PlatformNotSupportedException();
}
