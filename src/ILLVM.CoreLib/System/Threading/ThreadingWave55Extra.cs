#nullable enable

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace System.Threading
{
    public static class Timeout
    {
        public static readonly TimeSpan InfiniteTimeSpan = TimeSpan.FromMilliseconds(-1);
        public const int Infinite = -1;
    }

    public sealed partial class PeriodicTimer
    {
        private readonly TimeProvider? _timeProvider;

        public PeriodicTimer(TimeSpan period, TimeProvider timeProvider)
            : this(period)
        {
            ArgumentNullException.ThrowIfNull(timeProvider);
            _timeProvider = timeProvider;
        }

        public ValueTask<bool> WaitForNextTickAsync(CancellationToken cancellationToken = default)
        {
            if (Volatile.Read(ref _disposed) != 0)
                return new ValueTask<bool>(false);

            if (cancellationToken.IsCancellationRequested)
                return ValueTask.FromCanceled<bool>(cancellationToken);

            if (Interlocked.CompareExchange(ref _waiting, 1, 0) != 0)
                throw new InvalidOperationException("PeriodicTimer only supports one active waiter at a time.");

            long periodMs = Volatile.Read(ref _periodTicks) / TimeSpan.TicksPerMillisecond;
            if (periodMs < 1) periodMs = 1;
            long targetMs = _lastTickMs + periodMs;
            long now = Environment.TickCount64;
            long remainingMs = targetMs - now;

            if (remainingMs <= 0)
            {
                try
                {
                    if (Volatile.Read(ref _disposed) != 0)
                        return new ValueTask<bool>(false);
                    if (cancellationToken.IsCancellationRequested)
                        return ValueTask.FromCanceled<bool>(cancellationToken);
                    _lastTickMs = (now - targetMs >= periodMs) ? now : targetMs;
                    return new ValueTask<bool>(true);
                }
                finally
                {
                    Volatile.Write(ref _waiting, 0);
                }
            }

            int delayMs = remainingMs > int.MaxValue ? int.MaxValue : (int)remainingMs;
            var tcs = new TaskCompletionSource<bool>();
            ITimer? timer = null;
            CancellationTokenRegistration ctr = default;
            int finished = 0;

            void Finish(bool result, bool canceled)
            {
                if (Interlocked.Exchange(ref finished, 1) != 0)
                    return;

                timer?.Dispose();
                ctr.Dispose();
                Volatile.Write(ref _waiting, 0);
                if (canceled)
                    tcs.TrySetCanceled(cancellationToken);
                else
                    tcs.TrySetResult(result);
            }

            if (cancellationToken.CanBeCanceled)
            {
                ctr = cancellationToken.Register(() => Finish(result: false, canceled: true));
            }

            Action onTick = () =>
            {
                if (Volatile.Read(ref _disposed) != 0)
                {
                    Finish(result: false, canceled: false);
                    return;
                }
                if (cancellationToken.IsCancellationRequested)
                {
                    Finish(result: false, canceled: true);
                    return;
                }
                long firedNow = Environment.TickCount64;
                _lastTickMs = (firedNow - targetMs >= periodMs) ? firedNow : targetMs;
                Finish(result: true, canceled: false);
            };

            if (_timeProvider is not null)
            {
                timer = _timeProvider.CreateTimer(_ => onTick(), null, TimeSpan.FromMilliseconds(delayMs), Timeout.InfiniteTimeSpan);
            }
            else
            {
                AsyncRuntimeNative.ScheduleTimer(delayMs, onTick);
            }

            return new ValueTask<bool>(tcs.Task);
        }
    }

    public partial class CancellationTokenSource
    {
        public Task CancelAsync()
        {
            try
            {
                Cancel();
                return Task.CompletedTask;
            }
            catch (Exception ex)
            {
                return Task.FromException(ex);
            }
        }
    }

    public partial struct CancellationTokenRegistration
    {
        public ValueTask DisposeAsync()
        {
            Dispose();
            return default;
        }
    }

    public static class WaitHandleExtensions
    {
        public static SafeWaitHandle GetSafeWaitHandle(this WaitHandle waitHandle)
        {
            ArgumentNullException.ThrowIfNull(waitHandle);
            throw new PlatformNotSupportedException("WaitHandle does not yet have SafeWaitHandle backing storage.");
        }

        public static void SetSafeWaitHandle(this WaitHandle waitHandle, SafeWaitHandle? value)
        {
            ArgumentNullException.ThrowIfNull(waitHandle);
            throw new PlatformNotSupportedException("WaitHandle does not yet have SafeWaitHandle backing storage.");
        }
    }
}

namespace System.Threading.Tasks
{
    public static class TaskAsyncEnumerableExtensions
    {
        public static IEnumerable<T> ToBlockingEnumerable<T>(this IAsyncEnumerable<T> source, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            return ToBlockingEnumerableCore(source, cancellationToken);
        }

        private static IEnumerable<T> ToBlockingEnumerableCore<T>(IAsyncEnumerable<T> source, CancellationToken cancellationToken)
        {
            IAsyncEnumerator<T> enumerator = source.GetAsyncEnumerator(cancellationToken);
            try
            {
                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    ValueTask<bool> moveNext = enumerator.MoveNextAsync();
                    ValueTaskAwaiter<bool> moveNextAwaiter = moveNext.GetAwaiter();
                    bool hasNext;
                    if (moveNextAwaiter.IsCompleted)
                    {
                        hasNext = moveNextAwaiter.GetResult();
                    }
                    else
                    {
                        var tcs = new TaskCompletionSource<bool>();
                        moveNextAwaiter.OnCompleted(() =>
                        {
                            try { tcs.TrySetResult(moveNextAwaiter.GetResult()); }
                            catch (OperationCanceledException) { tcs.TrySetCanceled(cancellationToken); }
                            catch (Exception ex) { tcs.TrySetException(ex); }
                        });
                        tcs.Task.Wait(cancellationToken);
                        hasNext = tcs.Task.Result;
                    }
                    if (!hasNext)
                    {
                        yield break;
                    }
                    yield return enumerator.Current;
                }
            }
            finally
            {
                ValueTask disposeTask = enumerator.DisposeAsync();
                ValueTaskAwaiter disposeAwaiter = disposeTask.GetAwaiter();
                if (disposeAwaiter.IsCompleted)
                {
                    disposeAwaiter.GetResult();
                }
                else
                {
                    var tcs = new TaskCompletionSource();
                    disposeAwaiter.OnCompleted(() =>
                    {
                        try
                        {
                            disposeAwaiter.GetResult();
                            tcs.TrySetResult();
                        }
                        catch (OperationCanceledException) { tcs.TrySetCanceled(); }
                        catch (Exception ex) { tcs.TrySetException(ex); }
                    });
                    tcs.Task.Wait();
                }
            }
        }

        public static ConfiguredAsyncDisposable ConfigureAwait(this IAsyncDisposable source, bool continueOnCapturedContext)
        {
            ArgumentNullException.ThrowIfNull(source);
            return source.ConfigureAwait(continueOnCapturedContext);
        }

        public static ConfiguredCancelableAsyncEnumerable<T> ConfigureAwait<T>(this IAsyncEnumerable<T> source, bool continueOnCapturedContext)
        {
            ArgumentNullException.ThrowIfNull(source);
            return source.ConfigureAwait(continueOnCapturedContext);
        }

        public static ConfiguredCancelableAsyncEnumerable<T> WithCancellation<T>(this IAsyncEnumerable<T> source, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(source);
            return source.ConfigureAwait(continueOnCapturedContext: true).WithCancellation(cancellationToken);
        }
    }

    public partial class TaskCanceledException
    {
        public TaskCanceledException(string? message, Exception? innerException, CancellationToken token)
            : base(message, innerException, token)
        {
        }
    }

    public static class TaskExtensions
    {
        public static Task Unwrap(this Task<Task> task)
        {
            ArgumentNullException.ThrowIfNull(task);
            return UnwrapCore(task);
        }

        private static async Task UnwrapCore(Task<Task> task)
        {
            Task inner = await task.ConfigureAwait(false);
            if (inner is not null)
            {
                await inner.ConfigureAwait(false);
            }
        }

        public static Task<TResult> Unwrap<TResult>(this Task<Task<TResult>> task)
        {
            ArgumentNullException.ThrowIfNull(task);
            return UnwrapCore(task);
        }

        private static async Task<TResult> UnwrapCore<TResult>(Task<Task<TResult>> task)
        {
            Task<TResult> inner = await task.ConfigureAwait(false);
            return inner is not null
                ? await inner.ConfigureAwait(false)
                : default!;
        }
    }

    public abstract partial class TaskScheduler
    {
#pragma warning disable CS0067
        public static event EventHandler<UnobservedTaskExceptionEventArgs>? UnobservedTaskException;
#pragma warning restore CS0067

        public int Id
        {
            get => Environment.CurrentManagedThreadId;
        }

        public virtual int MaximumConcurrencyLevel => int.MaxValue;

        internal virtual void QueueTaskInternal(Action work) => AsyncRuntimeNative.PostWork(work);

        private sealed class SynchronizationContextTaskScheduler : TaskScheduler
        {
            private readonly SynchronizationContext _syncContext;

            public SynchronizationContextTaskScheduler(SynchronizationContext syncContext)
            {
                _syncContext = syncContext;
            }

            public override int MaximumConcurrencyLevel => 1;

            internal override void QueueTaskInternal(Action work)
                => _syncContext.Post(_ => work(), null);
        }

        public static TaskScheduler FromCurrentSynchronizationContext()
        {
            SynchronizationContext? current = SynchronizationContext.Current;
            if (current is null)
                throw new InvalidOperationException("The current SynchronizationContext may not be used as a TaskScheduler.");
            return new SynchronizationContextTaskScheduler(current);
        }
    }

    public class TaskSchedulerException : Exception
    {
        public TaskSchedulerException()
        {
        }

        public TaskSchedulerException(Exception? innerException)
            : base(null, innerException)
        {
        }

        public TaskSchedulerException(string? message)
            : base(message)
        {
        }

        public TaskSchedulerException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }

    public class UnobservedTaskExceptionEventArgs : EventArgs
    {
        public UnobservedTaskExceptionEventArgs(AggregateException exception)
        {
            ArgumentNullException.ThrowIfNull(exception);
            Exception = exception;
        }

        public AggregateException Exception { get; }

        public bool Observed { get; private set; }

        public void SetObserved() => Observed = true;
    }
}

namespace System.Runtime.ExceptionServices
{
    public sealed partial class ExceptionDispatchInfo
    {
        public static Exception SetCurrentStackTrace(Exception source)
        {
            ArgumentNullException.ThrowIfNull(source);
            throw new PlatformNotSupportedException("Runtime stack trace capture/mutation on Exception is not supported.");
        }

        public static Exception SetRemoteStackTrace(Exception source, string stackTrace)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(stackTrace);
            throw new PlatformNotSupportedException("Remote stack trace storage on Exception is not supported.");
        }
    }

    public class FirstChanceExceptionEventArgs : EventArgs
    {
        public FirstChanceExceptionEventArgs(Exception exception)
        {
            ArgumentNullException.ThrowIfNull(exception);
            Exception = exception;
        }

        public Exception Exception { get; }
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    public sealed class HandleProcessCorruptedStateExceptionsAttribute : Attribute
    {
        public HandleProcessCorruptedStateExceptionsAttribute()
        {
        }
    }
}

namespace System.Runtime
{
    public static class ControlledExecution
    {
        public static void Run(Action action, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(action);
            throw new PlatformNotSupportedException("Asynchronous thread abort/interruption is not supported in the ARC runtime.");
        }
    }

    public sealed class MemoryFailPoint : IDisposable
    {
        public MemoryFailPoint(int sizeInMegabytes)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sizeInMegabytes);
            throw new PlatformNotSupportedException("OS virtual memory reservation/commit-charge query API is not yet exposed in PAL.");
        }

        ~MemoryFailPoint()
        {
            Dispose(disposing: false);
        }

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        private void Dispose(bool disposing)
        {
        }
    }

    public sealed class AmbiguousImplementationException : Exception
    {
        public AmbiguousImplementationException()
        {
        }

        public AmbiguousImplementationException(string? message)
            : base(message)
        {
        }

        public AmbiguousImplementationException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }

    [AttributeUsage(AttributeTargets.Constructor | AttributeTargets.Method, Inherited = false)]
    public sealed class TargetedPatchingOptOutAttribute : Attribute
    {
        public TargetedPatchingOptOutAttribute(string reason)
        {
            Reason = reason;
        }

        public string Reason { get; }
    }

    [AttributeUsage(AttributeTargets.Assembly, Inherited = false)]
    public sealed class AssemblyTargetedPatchBandAttribute : Attribute
    {
        public AssemblyTargetedPatchBandAttribute(string targetedPatchBand)
        {
            TargetedPatchBand = targetedPatchBand;
        }

        public string TargetedPatchBand { get; }
    }
}
