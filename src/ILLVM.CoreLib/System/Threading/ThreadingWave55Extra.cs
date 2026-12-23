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
            if (_timeProvider is not null)
            {
                return WaitForNextTickCoreAsync(cancellationToken);
            }

            throw new PlatformNotSupportedException();
        }

        private async ValueTask<bool> WaitForNextTickCoreAsync(CancellationToken cancellationToken)
        {
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            throw new PlatformNotSupportedException();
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
            throw new PlatformNotSupportedException();
        }

        public static void SetSafeWaitHandle(this WaitHandle waitHandle, SafeWaitHandle? value)
        {
            ArgumentNullException.ThrowIfNull(waitHandle);
            throw new PlatformNotSupportedException();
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
            throw new PlatformNotSupportedException();
#pragma warning disable CS0162
            yield break;
#pragma warning restore CS0162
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

        public static TaskScheduler FromCurrentSynchronizationContext()
        {
            throw new PlatformNotSupportedException();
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
            throw new PlatformNotSupportedException();
        }

        public static Exception SetRemoteStackTrace(Exception source, string stackTrace)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(stackTrace);
            throw new PlatformNotSupportedException();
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
            throw new PlatformNotSupportedException();
        }
    }

    public sealed class MemoryFailPoint : IDisposable
    {
        public MemoryFailPoint(int sizeInMegabytes)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sizeInMegabytes);
            throw new PlatformNotSupportedException();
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
