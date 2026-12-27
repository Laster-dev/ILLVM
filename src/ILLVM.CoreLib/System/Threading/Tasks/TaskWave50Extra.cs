#nullable enable

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks.Sources;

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
    private static int s_taskIdCounter;
    private int _taskId;

    private const TaskContinuationOptions ValidContinuationOptionsMask =
        TaskContinuationOptions.PreferFairness |
        TaskContinuationOptions.LongRunning |
        TaskContinuationOptions.AttachedToParent |
        TaskContinuationOptions.DenyChildAttach |
        TaskContinuationOptions.HideScheduler |
        TaskContinuationOptions.LazyCancellation |
        TaskContinuationOptions.RunContinuationsAsynchronously |
        TaskContinuationOptions.NotOnRanToCompletion |
        TaskContinuationOptions.NotOnFaulted |
        TaskContinuationOptions.NotOnCanceled |
        TaskContinuationOptions.ExecuteSynchronously;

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

    public static int? CurrentId => s_currentTaskId;

    public TaskCreationOptions CreationOptions => _creationOptions;

    public int Id
    {
        get
        {
            int id = Volatile.Read(ref _taskId);
            if (id == 0)
            {
                int newId;
                do
                {
                    newId = Interlocked.Increment(ref s_taskIdCounter);
                } while (newId == 0);

                id = Interlocked.CompareExchange(ref _taskId, newId, 0);
                if (id == 0)
                {
                    id = newId;
                }
            }
            return id;
        }
    }

    public object? AsyncState => _asyncState;

    internal void SetCreationMetadata(object? state, TaskCreationOptions creationOptions)
    {
        _asyncState = state;
        _creationOptions = creationOptions;
    }

    public ConfiguredTaskAwaitable ConfigureAwait(ConfigureAwaitOptions options)
    {
        const ConfigureAwaitOptions validMask =
            ConfigureAwaitOptions.ContinueOnCapturedContext |
            ConfigureAwaitOptions.SuppressThrowing |
            ConfigureAwaitOptions.ForceYielding;
        if ((options & ~validMask) != 0)
            throw new ArgumentOutOfRangeException("options");
        return new ConfiguredTaskAwaitable(this, options);
    }

    private protected static void CheckContinuationOptions(TaskContinuationOptions continuationOptions)
    {
        if ((continuationOptions & ~ValidContinuationOptionsMask) != 0)
            throw new ArgumentOutOfRangeException("continuationOptions");
    }

    private protected static int ValidateTimeoutMilliseconds(TimeSpan timeout, string paramName)
    {
        long totalMilliseconds = (long)timeout.TotalMilliseconds;
        if (totalMilliseconds < -1 || totalMilliseconds > int.MaxValue)
            throw new ArgumentOutOfRangeException(paramName);
        return (int)totalMilliseconds;
    }

    private protected bool ShouldRunContinuation(TaskContinuationOptions continuationOptions)
    {
        if (IsCompletedSuccessfully && (continuationOptions & TaskContinuationOptions.NotOnRanToCompletion) != 0)
            return false;
        if (IsFaulted && (continuationOptions & TaskContinuationOptions.NotOnFaulted) != 0)
            return false;
        if (IsCanceled && (continuationOptions & TaskContinuationOptions.NotOnCanceled) != 0)
            return false;
        return true;
    }

    private protected static void ScheduleContinuationWork(TaskContinuationOptions continuationOptions, TaskScheduler? scheduler, Action work)
    {
        if ((continuationOptions & TaskContinuationOptions.LongRunning) != 0)
        {
            var thread = new Thread(() => work());
            thread.IsBackground = true;
            thread.Start();
        }
        else if ((continuationOptions & TaskContinuationOptions.ExecuteSynchronously) != 0)
        {
            work();
        }
        else if (scheduler != null && scheduler != TaskScheduler.Default)
        {
            scheduler.QueueTaskInternal(work);
        }
        else
        {
            AsyncRuntimeNative.PostWork(work);
        }
    }

    private Task ContinueWithCore(Action<Task, object?> continuationAction, object? state, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
    {
        if (continuationAction == null) throw new ArgumentNullException("continuationAction");
        if (scheduler == null) throw new ArgumentNullException("scheduler");
        CheckContinuationOptions(continuationOptions);

        if (cancellationToken.IsCancellationRequested)
            return FromCanceled(cancellationToken);

        var next = new Task();
        AddContinuation(() =>
        {
            if (cancellationToken.IsCancellationRequested || !ShouldRunContinuation(continuationOptions))
            {
                next.TrySetCanceled();
                return;
            }

            ScheduleContinuationWork(continuationOptions, scheduler, () =>
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    next.TrySetCanceled();
                    return;
                }
                try
                {
                    continuationAction(this, state);
                    next.TrySetCompleted();
                }
                catch (Exception ex)
                {
                    next.TrySetException(ex);
                }
            });
        });
        return next;
    }

    private Task ContinueWithCore(Action<Task> continuationAction, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
    {
        if (continuationAction == null) throw new ArgumentNullException("continuationAction");
        if (scheduler == null) throw new ArgumentNullException("scheduler");
        CheckContinuationOptions(continuationOptions);

        if (cancellationToken.IsCancellationRequested)
            return FromCanceled(cancellationToken);

        var next = new Task();
        AddContinuation(() =>
        {
            if (cancellationToken.IsCancellationRequested || !ShouldRunContinuation(continuationOptions))
            {
                next.TrySetCanceled();
                return;
            }

            ScheduleContinuationWork(continuationOptions, scheduler, () =>
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    next.TrySetCanceled();
                    return;
                }
                try
                {
                    continuationAction(this);
                    next.TrySetCompleted();
                }
                catch (Exception ex)
                {
                    next.TrySetException(ex);
                }
            });
        });
        return next;
    }

    private Task<TResult> ContinueWithFuncCore<TResult>(Func<Task, TResult> continuationFunction, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
    {
        if (continuationFunction == null) throw new ArgumentNullException("continuationFunction");
        if (scheduler == null) throw new ArgumentNullException("scheduler");
        CheckContinuationOptions(continuationOptions);

        if (cancellationToken.IsCancellationRequested)
            return FromCanceled<TResult>(cancellationToken);

        var next = new Task<TResult>();
        AddContinuation(() =>
        {
            if (cancellationToken.IsCancellationRequested || !ShouldRunContinuation(continuationOptions))
            {
                next.TrySetCanceled();
                return;
            }

            ScheduleContinuationWork(continuationOptions, scheduler, () =>
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    next.TrySetCanceled();
                    return;
                }
                try
                {
                    next.TrySetResult(continuationFunction(this));
                }
                catch (Exception ex)
                {
                    next.TrySetException(ex);
                }
            });
        });
        return next;
    }

    private Task<TResult> ContinueWithFuncCore<TResult>(Func<Task, object?, TResult> continuationFunction, object? state, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
    {
        if (continuationFunction == null) throw new ArgumentNullException("continuationFunction");
        if (scheduler == null) throw new ArgumentNullException("scheduler");
        CheckContinuationOptions(continuationOptions);

        if (cancellationToken.IsCancellationRequested)
            return FromCanceled<TResult>(cancellationToken);

        var next = new Task<TResult>();
        AddContinuation(() =>
        {
            if (cancellationToken.IsCancellationRequested || !ShouldRunContinuation(continuationOptions))
            {
                next.TrySetCanceled();
                return;
            }

            ScheduleContinuationWork(continuationOptions, scheduler, () =>
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    next.TrySetCanceled();
                    return;
                }
                try
                {
                    next.TrySetResult(continuationFunction(this, state));
                }
                catch (Exception ex)
                {
                    next.TrySetException(ex);
                }
            });
        });
        return next;
    }

    public Task ContinueWith(Action<Task, object?> continuationAction, object? state)
        => ContinueWithCore(continuationAction, state, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Current);

    public Task ContinueWith(Action<Task, object?> continuationAction, object? state, CancellationToken cancellationToken)
        => ContinueWithCore(continuationAction, state, cancellationToken, TaskContinuationOptions.None, TaskScheduler.Current);

    public Task ContinueWith(Action<Task, object?> continuationAction, object? state, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
        => ContinueWithCore(continuationAction, state, cancellationToken, continuationOptions, scheduler);

    public Task ContinueWith(Action<Task, object?> continuationAction, object? state, TaskContinuationOptions continuationOptions)
        => ContinueWithCore(continuationAction, state, CancellationToken.None, continuationOptions, TaskScheduler.Current);

    public Task ContinueWith(Action<Task, object?> continuationAction, object? state, TaskScheduler scheduler)
        => ContinueWithCore(continuationAction, state, CancellationToken.None, TaskContinuationOptions.None, scheduler);

    public Task ContinueWith(Action<Task> continuationAction, CancellationToken cancellationToken)
        => ContinueWithCore(continuationAction, cancellationToken, TaskContinuationOptions.None, TaskScheduler.Current);

    public Task ContinueWith(Action<Task> continuationAction, TaskContinuationOptions continuationOptions)
        => ContinueWithCore(continuationAction, CancellationToken.None, continuationOptions, TaskScheduler.Current);

    public Task<TResult> ContinueWith<TResult>(Func<Task, TResult> continuationFunction)
        => ContinueWithFuncCore(continuationFunction, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Current);

    public Task<TResult> ContinueWith<TResult>(Func<Task, TResult> continuationFunction, CancellationToken cancellationToken)
        => ContinueWithFuncCore(continuationFunction, cancellationToken, TaskContinuationOptions.None, TaskScheduler.Current);

    public Task<TResult> ContinueWith<TResult>(Func<Task, TResult> continuationFunction, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
        => ContinueWithFuncCore(continuationFunction, cancellationToken, continuationOptions, scheduler);

    public Task<TResult> ContinueWith<TResult>(Func<Task, TResult> continuationFunction, TaskContinuationOptions continuationOptions)
        => ContinueWithFuncCore(continuationFunction, CancellationToken.None, continuationOptions, TaskScheduler.Current);

    public Task<TResult> ContinueWith<TResult>(Func<Task, TResult> continuationFunction, TaskScheduler scheduler)
        => ContinueWithFuncCore(continuationFunction, CancellationToken.None, TaskContinuationOptions.None, scheduler);

    public Task<TResult> ContinueWith<TResult>(Func<Task, object?, TResult> continuationFunction, object? state)
        => ContinueWithFuncCore(continuationFunction, state, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Current);

    public Task<TResult> ContinueWith<TResult>(Func<Task, object?, TResult> continuationFunction, object? state, CancellationToken cancellationToken)
        => ContinueWithFuncCore(continuationFunction, state, cancellationToken, TaskContinuationOptions.None, TaskScheduler.Current);

    public Task<TResult> ContinueWith<TResult>(Func<Task, object?, TResult> continuationFunction, object? state, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
        => ContinueWithFuncCore(continuationFunction, state, cancellationToken, continuationOptions, scheduler);

    public Task<TResult> ContinueWith<TResult>(Func<Task, object?, TResult> continuationFunction, object? state, TaskContinuationOptions continuationOptions)
        => ContinueWithFuncCore(continuationFunction, state, CancellationToken.None, continuationOptions, TaskScheduler.Current);

    public Task<TResult> ContinueWith<TResult>(Func<Task, object?, TResult> continuationFunction, object? state, TaskScheduler scheduler)
        => ContinueWithFuncCore(continuationFunction, state, CancellationToken.None, TaskContinuationOptions.None, scheduler);

    public Task WaitAsync(TimeSpan timeout, TimeProvider timeProvider)
        => WaitAsync(timeout, timeProvider, CancellationToken.None);

    public Task WaitAsync(TimeSpan timeout, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        if (timeProvider == null) throw new ArgumentNullException("timeProvider");
        int timeoutMs = ValidateTimeoutMilliseconds(timeout, "timeout");

        if (IsCompleted) return this;
        if (cancellationToken.IsCancellationRequested) return FromCanceled(cancellationToken);
        if (timeoutMs == 0) return FromException(new TimeoutException());

        var tcs = new TaskCompletionSource();
        ITimer? timer = null;
        CancellationTokenRegistration ctr = default;

        void Cleanup()
        {
            ITimer? t = Interlocked.Exchange(ref timer, null);
            t?.Dispose();
            ctr.Dispose();
        }

        AddContinuation(() =>
        {
            if (IsFaulted) tcs.TrySetException(RawException ?? Exception!);
            else if (IsCanceled) tcs.TrySetCanceled();
            else tcs.TrySetResult();
            Cleanup();
        });

        if (cancellationToken.CanBeCanceled)
        {
            ctr = cancellationToken.Register(() =>
            {
                tcs.TrySetCanceled(cancellationToken);
                Cleanup();
            });
        }

        if (timeoutMs > 0)
        {
            ITimer created = timeProvider.CreateTimer(_ =>
            {
                tcs.TrySetException(new TimeoutException());
                Cleanup();
            }, null, timeout, Timeout.InfiniteTimeSpan);
            if (tcs.Task.IsCompleted)
                created.Dispose();
            else
                Volatile.Write(ref timer, created);
        }

        return tcs.Task;
    }

    public bool Wait(TimeSpan timeout)
        => Wait(ValidateTimeoutMilliseconds(timeout, "timeout"), CancellationToken.None);

    public bool Wait(TimeSpan timeout, CancellationToken cancellationToken)
        => Wait(ValidateTimeoutMilliseconds(timeout, "timeout"), cancellationToken);

    public bool Wait(int millisecondsTimeout, CancellationToken cancellationToken)
    {
        if (millisecondsTimeout < -1) throw new ArgumentOutOfRangeException("millisecondsTimeout");
        if (IsCompleted)
        {
            ThrowIfExceptionalWrapped();
            return true;
        }
        cancellationToken.ThrowIfCancellationRequested();

        if (!cancellationToken.CanBeCanceled)
            return Wait(millisecondsTimeout);

        long deadline = millisecondsTimeout == Timeout.Infinite ? -1 : Environment.TickCount64 + millisecondsTimeout;
        while (!IsCompleted)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int slice;
            if (deadline < 0)
            {
                slice = 10;
            }
            else
            {
                long remaining = deadline - Environment.TickCount64;
                if (remaining <= 0)
                {
                    if (IsCompleted) break;
                    return false;
                }
                slice = remaining > 10 ? 10 : (int)remaining;
            }
            if (Wait(slice))
                return true;
        }

        ThrowIfExceptionalWrapped();
        return true;
    }

    public void Wait(CancellationToken cancellationToken)
    {
        if (IsCompleted)
        {
            ThrowIfExceptional();
            return;
        }
        cancellationToken.ThrowIfCancellationRequested();

        if (!cancellationToken.CanBeCanceled)
        {
            Wait();
            return;
        }

        while (!IsCompleted)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Wait(10);
        }
        ThrowIfExceptional();
    }

    private sealed class WhenEachEnumerable<TTask> : IAsyncEnumerable<TTask> where TTask : Task
    {
        private readonly Queue<TTask> _completed = new Queue<TTask>();
        private readonly Lock _lock = new Lock();
        private TaskCompletionSource<bool>? _waiter;
        private int _remaining;
        private bool _done;

        public WhenEachEnumerable(TTask[] tasks)
        {
            if (tasks.Length == 0)
            {
                _done = true;
                return;
            }
            _remaining = tasks.Length;
            for (int i = 0; i < tasks.Length; i++)
            {
                TTask task = tasks[i];
                if (task == null) throw new ArgumentException("The tasks argument contains a null reference.", "tasks");
                task.AddContinuation(() => OnTaskCompleted(task));
            }
        }

        private void OnTaskCompleted(TTask task)
        {
            TaskCompletionSource<bool>? toSignal = null;
            _lock.Enter();
            try
            {
                _completed.Enqueue(task);
                if (Interlocked.Decrement(ref _remaining) == 0)
                {
                    _done = true;
                }
                toSignal = _waiter;
                _waiter = null;
            }
            finally
            {
                _lock.Exit();
            }
            toSignal?.TrySetResult(true);
        }

        private Task<bool> WaitForNextAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled<bool>(cancellationToken);

            _lock.Enter();
            try
            {
                if (_completed.Count > 0) return Task.FromResult(true);
                if (_done) return Task.FromResult(false);
                var tcs = new TaskCompletionSource<bool>();
                _waiter = tcs;
                return tcs.Task;
            }
            finally
            {
                _lock.Exit();
            }
        }

        private bool TryDequeue(out TTask item)
        {
            _lock.Enter();
            try
            {
                if (_completed.Count > 0)
                {
                    item = _completed.Dequeue();
                    return true;
                }
                item = null!;
                return false;
            }
            finally
            {
                _lock.Exit();
            }
        }

        public IAsyncEnumerator<TTask> GetAsyncEnumerator(CancellationToken cancellationToken = default)
            => new Enumerator(this, cancellationToken);

        private sealed class Enumerator : IAsyncEnumerator<TTask>
        {
            private readonly WhenEachEnumerable<TTask> _owner;
            private readonly CancellationToken _cancellationToken;
            private TTask _current = null!;

            public Enumerator(WhenEachEnumerable<TTask> owner, CancellationToken cancellationToken)
            {
                _owner = owner;
                _cancellationToken = cancellationToken;
            }

            public TTask Current => _current;

            public ValueTask<bool> MoveNextAsync()
            {
                _cancellationToken.ThrowIfCancellationRequested();
                if (_owner.TryDequeue(out TTask item))
                {
                    _current = item;
                    return new ValueTask<bool>(true);
                }

                var tcs = new TaskCompletionSource<bool>();
                _ = WaitNextLoopAsync(tcs);
                return new ValueTask<bool>(tcs.Task);
            }

            private async Task WaitNextLoopAsync(TaskCompletionSource<bool> result)
            {
                try
                {
                    while (true)
                    {
                        _cancellationToken.ThrowIfCancellationRequested();
                        if (_owner.TryDequeue(out TTask item))
                        {
                            _current = item;
                            result.TrySetResult(true);
                            return;
                        }
                        bool hasMore = await _owner.WaitForNextAsync(_cancellationToken).ConfigureAwait(false);
                        if (!hasMore && !_owner.TryDequeue(out item))
                        {
                            result.TrySetResult(false);
                            return;
                        }
                        if (hasMore && _owner.TryDequeue(out item))
                        {
                            _current = item;
                            result.TrySetResult(true);
                            return;
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    result.TrySetCanceled(_cancellationToken);
                }
                catch (Exception ex)
                {
                    result.TrySetException(ex);
                }
            }

            public ValueTask DisposeAsync()
            {
                _current = null!;
                return default;
            }
        }
    }

    public static IAsyncEnumerable<Task<TResult>> WhenEach<TResult>(IEnumerable<Task<TResult>> tasks)
    {
        if (tasks == null) throw new ArgumentNullException("tasks");
        var list = new List<Task<TResult>>();
        foreach (Task<TResult> t in tasks)
        {
            if (t == null) throw new ArgumentException("The tasks argument contains a null reference.", "tasks");
            list.Add(t);
        }
        return new WhenEachEnumerable<Task<TResult>>(list.ToArray());
    }

    public static IAsyncEnumerable<Task<TResult>> WhenEach<TResult>(ReadOnlySpan<Task<TResult>> tasks)
        => WhenEach(tasks.ToArray());

    public static IAsyncEnumerable<Task<TResult>> WhenEach<TResult>(params Task<TResult>[] tasks)
    {
        if (tasks == null) throw new ArgumentNullException("tasks");
        var copy = new Task<TResult>[tasks.Length];
        for (int i = 0; i < tasks.Length; i++)
        {
            if (tasks[i] == null) throw new ArgumentException("The tasks argument contains a null reference.", "tasks");
            copy[i] = tasks[i];
        }
        return new WhenEachEnumerable<Task<TResult>>(copy);
    }

    public static IAsyncEnumerable<Task> WhenEach(IEnumerable<Task> tasks)
    {
        if (tasks == null) throw new ArgumentNullException("tasks");
        var list = new List<Task>();
        foreach (Task t in tasks)
        {
            if (t == null) throw new ArgumentException("The tasks argument contains a null reference.", "tasks");
            list.Add(t);
        }
        return new WhenEachEnumerable<Task>(list.ToArray());
    }

    public static IAsyncEnumerable<Task> WhenEach(ReadOnlySpan<Task> tasks)
        => WhenEach(tasks.ToArray());

    public static IAsyncEnumerable<Task> WhenEach(params Task[] tasks)
    {
        if (tasks == null) throw new ArgumentNullException("tasks");
        var copy = new Task[tasks.Length];
        for (int i = 0; i < tasks.Length; i++)
        {
            if (tasks[i] == null) throw new ArgumentException("The tasks argument contains a null reference.", "tasks");
            copy[i] = tasks[i];
        }
        return new WhenEachEnumerable<Task>(copy);
    }

    public static Task Delay(TimeSpan delay, TimeProvider timeProvider)
        => Delay(delay, timeProvider, CancellationToken.None);

    public static Task Delay(TimeSpan delay, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        if (timeProvider == null) throw new ArgumentNullException("timeProvider");
        int delayMs = ValidateTimeoutMilliseconds(delay, "delay");
        if (cancellationToken.IsCancellationRequested) return FromCanceled(cancellationToken);
        if (delayMs == 0) return CompletedTask;

        var tcs = new TaskCompletionSource();
        ITimer? timer = null;
        CancellationTokenRegistration ctr = default;

        void Cleanup()
        {
            ITimer? t = Interlocked.Exchange(ref timer, null);
            t?.Dispose();
            ctr.Dispose();
        }

        if (cancellationToken.CanBeCanceled)
        {
            ctr = cancellationToken.Register(() =>
            {
                tcs.TrySetCanceled(cancellationToken);
                Cleanup();
            });
        }

        if (delayMs > 0)
        {
            ITimer created = timeProvider.CreateTimer(_ =>
            {
                tcs.TrySetResult();
                Cleanup();
            }, null, delay, Timeout.InfiniteTimeSpan);
            if (tcs.Task.IsCompleted)
                created.Dispose();
            else
                Volatile.Write(ref timer, created);
        }

        return tcs.Task;
    }

    public static Task Run(Func<Task?> function, CancellationToken cancellationToken)
    {
        if (function == null) throw new ArgumentNullException("function");
        if (cancellationToken.IsCancellationRequested) return FromCanceled(cancellationToken);
        var t = new Task();
        AsyncRuntimeNative.PostWork(() =>
        {
            Func<Task?>? fn = function;
            function = null!;
            if (cancellationToken.IsCancellationRequested) { t.TrySetCanceled(); return; }
            int? previousTaskId = s_currentTaskId;
            s_currentTaskId = t.Id;
            try
            {
                Task? inner = fn!();
                fn = null;
                if (inner == null) { t.TrySetCompleted(); return; }
                inner.AddContinuation(() =>
                {
                    Task done = inner;
                    inner = null;
                    if (done.IsFaulted) t.TrySetException(done.RawException ?? done.Exception!);
                    else if (done.IsCanceled) t.TrySetCanceled();
                    else t.TrySetCompleted();
                });
            }
            catch (Exception ex)
            {
                t.TrySetException(ex);
            }
            finally
            {
                s_currentTaskId = previousTaskId;
            }
        });
        return t;
    }

    public static Task<TResult> Run<TResult>(Func<Task<TResult>?> function, CancellationToken cancellationToken)
    {
        if (function == null) throw new ArgumentNullException("function");
        if (cancellationToken.IsCancellationRequested) return FromCanceled<TResult>(cancellationToken);
        var t = new Task<TResult>();
        AsyncRuntimeNative.PostWork(() =>
        {
            Func<Task<TResult>?>? fn = function;
            function = null!;
            if (cancellationToken.IsCancellationRequested) { t.TrySetCanceled(); return; }
            int? previousTaskId = s_currentTaskId;
            s_currentTaskId = t.Id;
            try
            {
                Task<TResult>? inner = fn!();
                fn = null;
                if (inner == null) { t.TrySetResult(default!); return; }
                inner.AddContinuation(() =>
                {
                    Task<TResult> done = inner;
                    inner = null;
                    if (done.IsFaulted) t.TrySetException(done.RawException ?? done.Exception!);
                    else if (done.IsCanceled) t.TrySetCanceled();
                    else t.TrySetResult(done.GetResultCore());
                });
            }
            catch (Exception ex)
            {
                t.TrySetException(ex);
            }
            finally
            {
                s_currentTaskId = previousTaskId;
            }
        });
        return t;
    }

    public static Task WhenAll(params ReadOnlySpan<Task> tasks)
        => WhenAll(tasks.ToArray());

    public static Task<TResult[]> WhenAll<TResult>(params ReadOnlySpan<Task<TResult>> tasks)
        => WhenAll(tasks.ToArray());

    public static Task<Task<TResult>> WhenAny<TResult>(IEnumerable<Task<TResult>> tasks)
    {
        if (tasks == null) throw new ArgumentNullException("tasks");
        var list = new List<Task<TResult>>();
        foreach (Task<TResult> t in tasks)
        {
            if (t == null) throw new ArgumentException("The tasks argument contains a null reference.", "tasks");
            list.Add(t);
        }
        return WhenAny(list.ToArray());
    }

    public static Task<Task<TResult>> WhenAny<TResult>(params ReadOnlySpan<Task<TResult>> tasks)
        => WhenAny(tasks.ToArray());

    public static Task<Task<TResult>> WhenAny<TResult>(Task<TResult> task1, Task<TResult> task2)
    {
        if (task1 == null) throw new ArgumentNullException("task1");
        if (task2 == null) throw new ArgumentNullException("task2");
        return WhenAny(new Task<TResult>[] { task1, task2 });
    }

    public static Task<Task> WhenAny(IEnumerable<Task> tasks)
    {
        if (tasks == null) throw new ArgumentNullException("tasks");
        var list = new List<Task>();
        foreach (Task t in tasks)
        {
            if (t == null) throw new ArgumentException("The tasks argument contains a null reference.", "tasks");
            list.Add(t);
        }
        return WhenAny(list.ToArray());
    }

    public static Task<Task> WhenAny(params ReadOnlySpan<Task> tasks)
        => WhenAny(tasks.ToArray());

    public static Task<Task> WhenAny(Task task1, Task task2)
    {
        if (task1 == null) throw new ArgumentNullException("task1");
        if (task2 == null) throw new ArgumentNullException("task2");
        return WhenAny(new Task[] { task1, task2 });
    }

    public static bool WaitAll(Task[] tasks, TimeSpan timeout)
        => WaitAll(tasks, ValidateTimeoutMilliseconds(timeout, "timeout"), CancellationToken.None);

    public static bool WaitAll(Task[] tasks, int millisecondsTimeout)
        => WaitAll(tasks, millisecondsTimeout, CancellationToken.None);

    public static bool WaitAll(Task[] tasks, int millisecondsTimeout, CancellationToken cancellationToken)
    {
        if (tasks == null) throw new ArgumentNullException("tasks");
        if (millisecondsTimeout < -1) throw new ArgumentOutOfRangeException("millisecondsTimeout");
        for (int i = 0; i < tasks.Length; i++)
        {
            if (tasks[i] == null) throw new ArgumentException("The tasks argument contains a null reference.", "tasks");
        }
        cancellationToken.ThrowIfCancellationRequested();

        long deadline = millisecondsTimeout == Timeout.Infinite ? -1 : Environment.TickCount64 + millisecondsTimeout;
        Exception[]? errors = null;
        for (int i = 0; i < tasks.Length; i++)
        {
            Task task = tasks[i];
            while (!task.IsCompleted)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int slice;
                if (deadline < 0)
                {
                    slice = 10;
                }
                else
                {
                    long remaining = deadline - Environment.TickCount64;
                    if (remaining <= 0)
                    {
                        if (task.IsCompleted) break;
                        return false;
                    }
                    slice = remaining > 10 ? 10 : (int)remaining;
                }
                task.Wait(slice);
            }
            if (task.IsFaulted || task.IsCanceled)
            {
                try { task.Wait(); }
                catch (Exception ex)
                {
                    if (errors == null)
                    {
                        errors = new Exception[tasks.Length];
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
        return true;
    }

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
        => WaitAny(tasks, Timeout.Infinite, CancellationToken.None);

    public static int WaitAny(Task[] tasks, CancellationToken cancellationToken)
        => WaitAny(tasks, Timeout.Infinite, cancellationToken);

    public static int WaitAny(Task[] tasks, TimeSpan timeout)
        => WaitAny(tasks, ValidateTimeoutMilliseconds(timeout, "timeout"), CancellationToken.None);

    public static int WaitAny(Task[] tasks, int millisecondsTimeout)
        => WaitAny(tasks, millisecondsTimeout, CancellationToken.None);

    public static int WaitAny(Task[] tasks, int millisecondsTimeout, CancellationToken cancellationToken)
    {
        if (tasks == null) throw new ArgumentNullException("tasks");
        if (millisecondsTimeout < -1) throw new ArgumentOutOfRangeException("millisecondsTimeout");
        for (int i = 0; i < tasks.Length; i++)
        {
            if (tasks[i] == null) throw new ArgumentException("The tasks argument contains a null reference.", "tasks");
        }
        if (tasks.Length == 0) return -1;

        for (int i = 0; i < tasks.Length; i++)
        {
            if (tasks[i].IsCompleted) return i;
        }
        cancellationToken.ThrowIfCancellationRequested();
        if (millisecondsTimeout == 0) return -1;

        var winner = new TaskCompletionSource<int>();
        for (int i = 0; i < tasks.Length; i++)
        {
            int index = i;
            tasks[i].AddContinuation(() => winner.TrySetResult(index));
        }

        if (!winner.Task.Wait(millisecondsTimeout, cancellationToken))
            return -1;

        return winner.Task.Result;
    }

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
    private static TaskFactory<TResult>? s_factory;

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
        => s_factory ?? (s_factory = new TaskFactory<TResult>());

    public new ConfiguredTaskAwaitable<TResult> ConfigureAwait(ConfigureAwaitOptions options)
    {
        const ConfigureAwaitOptions validMask =
            ConfigureAwaitOptions.ContinueOnCapturedContext |
            ConfigureAwaitOptions.ForceYielding;
        if ((options & ~validMask) != 0)
            throw new ArgumentOutOfRangeException("options");
        return new ConfiguredTaskAwaitable<TResult>(this, options);
    }

    private Task ContinueWithTypedCore(Action<Task<TResult>, object?> continuationAction, object? state, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
    {
        if (continuationAction == null) throw new ArgumentNullException("continuationAction");
        if (scheduler == null) throw new ArgumentNullException("scheduler");
        CheckContinuationOptions(continuationOptions);

        if (cancellationToken.IsCancellationRequested)
            return FromCanceled(cancellationToken);

        var next = new Task();
        AddContinuation(() =>
        {
            if (cancellationToken.IsCancellationRequested || !ShouldRunContinuation(continuationOptions))
            {
                next.TrySetCanceled();
                return;
            }

            ScheduleContinuationWork(continuationOptions, scheduler, () =>
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    next.TrySetCanceled();
                    return;
                }
                try
                {
                    continuationAction(this, state);
                    next.TrySetCompleted();
                }
                catch (Exception ex)
                {
                    next.TrySetException(ex);
                }
            });
        });
        return next;
    }

    private Task ContinueWithTypedCore(Action<Task<TResult>> continuationAction, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
    {
        if (continuationAction == null) throw new ArgumentNullException("continuationAction");
        if (scheduler == null) throw new ArgumentNullException("scheduler");
        CheckContinuationOptions(continuationOptions);

        if (cancellationToken.IsCancellationRequested)
            return FromCanceled(cancellationToken);

        var next = new Task();
        AddContinuation(() =>
        {
            if (cancellationToken.IsCancellationRequested || !ShouldRunContinuation(continuationOptions))
            {
                next.TrySetCanceled();
                return;
            }

            ScheduleContinuationWork(continuationOptions, scheduler, () =>
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    next.TrySetCanceled();
                    return;
                }
                try
                {
                    continuationAction(this);
                    next.TrySetCompleted();
                }
                catch (Exception ex)
                {
                    next.TrySetException(ex);
                }
            });
        });
        return next;
    }

    private Task<TNewResult> ContinueWithTypedFuncCore<TNewResult>(Func<Task<TResult>, TNewResult> continuationFunction, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
    {
        if (continuationFunction == null) throw new ArgumentNullException("continuationFunction");
        if (scheduler == null) throw new ArgumentNullException("scheduler");
        CheckContinuationOptions(continuationOptions);

        if (cancellationToken.IsCancellationRequested)
            return FromCanceled<TNewResult>(cancellationToken);

        var next = new Task<TNewResult>();
        AddContinuation(() =>
        {
            if (cancellationToken.IsCancellationRequested || !ShouldRunContinuation(continuationOptions))
            {
                next.TrySetCanceled();
                return;
            }

            ScheduleContinuationWork(continuationOptions, scheduler, () =>
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    next.TrySetCanceled();
                    return;
                }
                try
                {
                    next.TrySetResult(continuationFunction(this));
                }
                catch (Exception ex)
                {
                    next.TrySetException(ex);
                }
            });
        });
        return next;
    }

    private Task<TNewResult> ContinueWithTypedFuncCore<TNewResult>(Func<Task<TResult>, object?, TNewResult> continuationFunction, object? state, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
    {
        if (continuationFunction == null) throw new ArgumentNullException("continuationFunction");
        if (scheduler == null) throw new ArgumentNullException("scheduler");
        CheckContinuationOptions(continuationOptions);

        if (cancellationToken.IsCancellationRequested)
            return FromCanceled<TNewResult>(cancellationToken);

        var next = new Task<TNewResult>();
        AddContinuation(() =>
        {
            if (cancellationToken.IsCancellationRequested || !ShouldRunContinuation(continuationOptions))
            {
                next.TrySetCanceled();
                return;
            }

            ScheduleContinuationWork(continuationOptions, scheduler, () =>
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    next.TrySetCanceled();
                    return;
                }
                try
                {
                    next.TrySetResult(continuationFunction(this, state));
                }
                catch (Exception ex)
                {
                    next.TrySetException(ex);
                }
            });
        });
        return next;
    }

    public Task ContinueWith(Action<Task<TResult>, object?> continuationAction, object? state)
        => ContinueWithTypedCore(continuationAction, state, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Current);

    public Task ContinueWith(Action<Task<TResult>, object?> continuationAction, object? state, CancellationToken cancellationToken)
        => ContinueWithTypedCore(continuationAction, state, cancellationToken, TaskContinuationOptions.None, TaskScheduler.Current);

    public Task ContinueWith(Action<Task<TResult>, object?> continuationAction, object? state, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
        => ContinueWithTypedCore(continuationAction, state, cancellationToken, continuationOptions, scheduler);

    public Task ContinueWith(Action<Task<TResult>, object?> continuationAction, object? state, TaskContinuationOptions continuationOptions)
        => ContinueWithTypedCore(continuationAction, state, CancellationToken.None, continuationOptions, TaskScheduler.Current);

    public Task ContinueWith(Action<Task<TResult>, object?> continuationAction, object? state, TaskScheduler scheduler)
        => ContinueWithTypedCore(continuationAction, state, CancellationToken.None, TaskContinuationOptions.None, scheduler);

    public Task ContinueWith(Action<Task<TResult>> continuationAction, CancellationToken cancellationToken)
        => ContinueWithTypedCore(continuationAction, cancellationToken, TaskContinuationOptions.None, TaskScheduler.Current);

    public Task ContinueWith(Action<Task<TResult>> continuationAction, TaskContinuationOptions continuationOptions)
        => ContinueWithTypedCore(continuationAction, CancellationToken.None, continuationOptions, TaskScheduler.Current);

    public Task<TNewResult> ContinueWith<TNewResult>(Func<Task<TResult>, TNewResult> continuationFunction)
        => ContinueWithTypedFuncCore(continuationFunction, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Current);

    public Task<TNewResult> ContinueWith<TNewResult>(Func<Task<TResult>, TNewResult> continuationFunction, CancellationToken cancellationToken)
        => ContinueWithTypedFuncCore(continuationFunction, cancellationToken, TaskContinuationOptions.None, TaskScheduler.Current);

    public Task<TNewResult> ContinueWith<TNewResult>(Func<Task<TResult>, TNewResult> continuationFunction, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
        => ContinueWithTypedFuncCore(continuationFunction, cancellationToken, continuationOptions, scheduler);

    public Task<TNewResult> ContinueWith<TNewResult>(Func<Task<TResult>, TNewResult> continuationFunction, TaskContinuationOptions continuationOptions)
        => ContinueWithTypedFuncCore(continuationFunction, CancellationToken.None, continuationOptions, TaskScheduler.Current);

    public Task<TNewResult> ContinueWith<TNewResult>(Func<Task<TResult>, TNewResult> continuationFunction, TaskScheduler scheduler)
        => ContinueWithTypedFuncCore(continuationFunction, CancellationToken.None, TaskContinuationOptions.None, scheduler);

    public Task<TNewResult> ContinueWith<TNewResult>(Func<Task<TResult>, object?, TNewResult> continuationFunction, object? state)
        => ContinueWithTypedFuncCore(continuationFunction, state, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Current);

    public Task<TNewResult> ContinueWith<TNewResult>(Func<Task<TResult>, object?, TNewResult> continuationFunction, object? state, CancellationToken cancellationToken)
        => ContinueWithTypedFuncCore(continuationFunction, state, cancellationToken, TaskContinuationOptions.None, TaskScheduler.Current);

    public Task<TNewResult> ContinueWith<TNewResult>(Func<Task<TResult>, object?, TNewResult> continuationFunction, object? state, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
        => ContinueWithTypedFuncCore(continuationFunction, state, cancellationToken, continuationOptions, scheduler);

    public Task<TNewResult> ContinueWith<TNewResult>(Func<Task<TResult>, object?, TNewResult> continuationFunction, object? state, TaskContinuationOptions continuationOptions)
        => ContinueWithTypedFuncCore(continuationFunction, state, CancellationToken.None, continuationOptions, TaskScheduler.Current);

    public Task<TNewResult> ContinueWith<TNewResult>(Func<Task<TResult>, object?, TNewResult> continuationFunction, object? state, TaskScheduler scheduler)
        => ContinueWithTypedFuncCore(continuationFunction, state, CancellationToken.None, TaskContinuationOptions.None, scheduler);

    public new Task<TResult> WaitAsync(TimeSpan timeout)
        => WaitAsync(timeout, CancellationToken.None);

    public new Task<TResult> WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        int timeoutMs = ValidateTimeoutMilliseconds(timeout, "timeout");
        if (IsCompleted) return this;
        if (cancellationToken.IsCancellationRequested) return FromCanceled<TResult>(cancellationToken);
        if (timeoutMs == 0) return FromException<TResult>(new TimeoutException());

        var tcs = new TaskCompletionSource<TResult>();
        Task<TResult>? target = this;
        CancellationTokenRegistration ctr = default;

        AddContinuation(() =>
        {
            Task<TResult>? self = Interlocked.Exchange(ref target, null);
            if (self != null)
            {
                if (self.IsFaulted) tcs.TrySetException(self.RawException ?? self.Exception!);
                else if (self.IsCanceled) tcs.TrySetCanceled();
                else tcs.TrySetResult(self.GetResultCore());
            }
            ctr.Dispose();
        });

        if (cancellationToken.CanBeCanceled)
        {
            ctr = cancellationToken.Register(() =>
            {
                Interlocked.Exchange(ref target, null);
                tcs.TrySetCanceled(cancellationToken);
                ctr.Dispose();
            });
        }

        if (timeoutMs > 0)
        {
            AsyncRuntimeNative.ScheduleTimer(timeoutMs, () =>
            {
                Interlocked.Exchange(ref target, null);
                tcs.TrySetException(new TimeoutException());
                ctr.Dispose();
            });
        }

        return tcs.Task;
    }

    public new Task<TResult> WaitAsync(TimeSpan timeout, TimeProvider timeProvider)
        => WaitAsync(timeout, timeProvider, CancellationToken.None);

    public new Task<TResult> WaitAsync(TimeSpan timeout, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        if (timeProvider == null) throw new ArgumentNullException("timeProvider");
        int timeoutMs = ValidateTimeoutMilliseconds(timeout, "timeout");
        if (IsCompleted) return this;
        if (cancellationToken.IsCancellationRequested) return FromCanceled<TResult>(cancellationToken);
        if (timeoutMs == 0) return FromException<TResult>(new TimeoutException());

        var tcs = new TaskCompletionSource<TResult>();
        ITimer? timer = null;
        CancellationTokenRegistration ctr = default;

        void Cleanup()
        {
            ITimer? t = Interlocked.Exchange(ref timer, null);
            t?.Dispose();
            ctr.Dispose();
        }

        AddContinuation(() =>
        {
            if (IsFaulted) tcs.TrySetException(RawException ?? Exception!);
            else if (IsCanceled) tcs.TrySetCanceled();
            else tcs.TrySetResult(GetResultCore());
            Cleanup();
        });

        if (cancellationToken.CanBeCanceled)
        {
            ctr = cancellationToken.Register(() =>
            {
                tcs.TrySetCanceled(cancellationToken);
                Cleanup();
            });
        }

        if (timeoutMs > 0)
        {
            ITimer created = timeProvider.CreateTimer(_ =>
            {
                tcs.TrySetException(new TimeoutException());
                Cleanup();
            }, null, timeout, Timeout.InfiniteTimeSpan);
            if (tcs.Task.IsCompleted)
                created.Dispose();
            else
                Volatile.Write(ref timer, created);
        }

        return tcs.Task;
    }
}

public partial struct ValueTask
{
    public ValueTask Preserve()
    {
        if (_source == null)
            return this;

        IValueTaskSource source = _source;
        short token = _token;
        var tcs = new TaskCompletionSource();
        source.OnCompleted(_ =>
        {
            try
            {
                source.GetResult(token);
                tcs.TrySetResult();
            }
            catch (OperationCanceledException)
            {
                tcs.TrySetCanceled();
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
        }, null!, token, ValueTaskSourceOnCompletedFlags.None);
        return new ValueTask(tcs.Task);
    }

    public bool Equals(ValueTask other)
        => _token == other._token && ReferenceEquals(_task ?? (object?)_source, other._task ?? (object?)other._source);

    public override int GetHashCode()
        => _source != null ? HashCode.Combine(_source, _token) : (_task != null ? _task.GetHashCode() : 0);

    public static ValueTask FromException(Exception exception)
        => new ValueTask(Task.FromException(exception));

    public static ValueTask<TResult> FromException<TResult>(Exception exception)
        => new ValueTask<TResult>(Task.FromException<TResult>(exception));

    public static bool operator ==(ValueTask left, ValueTask right)
        => left.Equals(right);

    public static bool operator !=(ValueTask left, ValueTask right)
        => !left.Equals(right);
}

public partial class TaskCompletionSource
{
    public TaskCompletionSource(object? state)
    {
        _task.SetCreationMetadata(state, TaskCreationOptions.None);
    }

    public TaskCompletionSource(object? state, TaskCreationOptions creationOptions)
    {
        _task.SetCreationMetadata(state, creationOptions);
    }

    public bool TrySetCanceled(CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        return _task.TrySetCanceled();
    }

    public bool TrySetException(IEnumerable<Exception> exceptions)
    {
        if (exceptions == null) throw new ArgumentNullException("exceptions");
        var list = new List<Exception>();
        foreach (Exception ex in exceptions)
        {
            if (ex == null) throw new ArgumentException("The exceptions collection included at least one null element.", "exceptions");
            list.Add(ex);
        }
        if (list.Count == 0) throw new ArgumentException("The exceptions collection was empty.", "exceptions");
        return _task.TrySetException(new AggregateException(list.ToArray()));
    }

    public bool TrySetFromTask(Task completedTask)
    {
        if (completedTask == null) throw new ArgumentNullException("completedTask");
        if (!completedTask.IsCompleted)
            throw new ArgumentException("The task has not yet completed.", "completedTask");

        if (completedTask.IsFaulted)
            return _task.TrySetException(completedTask.RawException ?? completedTask.Exception!);
        if (completedTask.IsCanceled)
            return _task.TrySetCanceled();
        return _task.TrySetCompleted();
    }

    public void SetCanceled(CancellationToken cancellationToken)
    {
        if (!TrySetCanceled(cancellationToken))
            throw new InvalidOperationException("Task already completed.");
    }

    public void SetException(IEnumerable<Exception> exceptions)
    {
        if (!TrySetException(exceptions))
            throw new InvalidOperationException("Task already completed.");
    }

    public void SetFromTask(Task completedTask)
    {
        if (!TrySetFromTask(completedTask))
            throw new InvalidOperationException("Task already completed.");
    }
}

public partial class TaskCompletionSource<TResult>
{
    public TaskCompletionSource(object? state)
    {
        _task.SetCreationMetadata(state, TaskCreationOptions.None);
    }

    public TaskCompletionSource(object? state, TaskCreationOptions creationOptions)
    {
        _task.SetCreationMetadata(state, creationOptions);
    }

    public bool TrySetCanceled(CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        return _task.TrySetCanceled();
    }

    public bool TrySetException(IEnumerable<Exception> exceptions)
    {
        if (exceptions == null) throw new ArgumentNullException("exceptions");
        var list = new List<Exception>();
        foreach (Exception ex in exceptions)
        {
            if (ex == null) throw new ArgumentException("The exceptions collection included at least one null element.", "exceptions");
            list.Add(ex);
        }
        if (list.Count == 0) throw new ArgumentException("The exceptions collection was empty.", "exceptions");
        return _task.TrySetException(new AggregateException(list.ToArray()));
    }

    public bool TrySetFromTask(Task<TResult> completedTask)
    {
        if (completedTask == null) throw new ArgumentNullException("completedTask");
        if (!completedTask.IsCompleted)
            throw new ArgumentException("The task has not yet completed.", "completedTask");

        if (completedTask.IsFaulted)
            return _task.TrySetException(completedTask.RawException ?? completedTask.Exception!);
        if (completedTask.IsCanceled)
            return _task.TrySetCanceled();
        return _task.TrySetResult(completedTask.GetResultCore());
    }

    public void SetCanceled(CancellationToken cancellationToken)
    {
        if (!TrySetCanceled(cancellationToken))
            throw new InvalidOperationException("Task already completed.");
    }

    public void SetException(IEnumerable<Exception> exceptions)
    {
        if (!TrySetException(exceptions))
            throw new InvalidOperationException("Task already completed.");
    }

    public void SetFromTask(Task<TResult> completedTask)
    {
        if (!TrySetFromTask(completedTask))
            throw new InvalidOperationException("Task already completed.");
    }
}
