#nullable enable

using System;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace System.Runtime.CompilerServices
{
    public static class AsyncHelpers
    {
        public static T Await<T>(ConfiguredTaskAwaitable<T> awaitable)
            => awaitable.GetAwaiter().GetResult();

        public static T Await<T>(ConfiguredValueTaskAwaitable<T> awaitable)
            => awaitable.GetAwaiter().GetResult();

        public static T Await<T>(Task<T> task)
            => task.GetAwaiter().GetResult();

        public static T Await<T>(ValueTask<T> task)
            => task.GetAwaiter().GetResult();

        public static int HandleAsyncEntryPoint(Task<int> task)
            => task.GetAwaiter().GetResult();

        public static void Await(ConfiguredTaskAwaitable awaitable)
            => awaitable.GetAwaiter().GetResult();

        public static void Await(ConfiguredValueTaskAwaitable awaitable)
            => awaitable.GetAwaiter().GetResult();

        public static void Await(Task task)
            => task.GetAwaiter().GetResult();

        public static void Await(ValueTask task)
            => task.GetAwaiter().GetResult();

        public static void AwaitAwaiter<TAwaiter>(TAwaiter awaiter)
            where TAwaiter : INotifyCompletion
        {
            if (awaiter is ICriticalNotifyCompletion critical)
            {
                UnsafeAwaitAwaiter(critical);
                return;
            }

            using var done = new ManualResetEventSlim(false);
            awaiter.OnCompleted(() => done.Set());
            done.Wait();
        }

        public static void HandleAsyncEntryPoint(Task task)
            => task.GetAwaiter().GetResult();

        public static void UnsafeAwaitAwaiter<TAwaiter>(TAwaiter awaiter)
            where TAwaiter : ICriticalNotifyCompletion
        {
            using var done = new ManualResetEventSlim(false);
            awaiter.UnsafeOnCompleted(() => done.Set());
            done.Wait();
        }
    }

    [Serializable]
    public sealed class SwitchExpressionException : InvalidOperationException
    {
        private readonly object? _unmatchedValue;

        public SwitchExpressionException()
            : base("Non-exhaustive switch expression failed to match its input.")
        {
        }

        public SwitchExpressionException(Exception? innerException)
            : base("Non-exhaustive switch expression failed to match its input.", innerException)
        {
        }

        public SwitchExpressionException(object? unmatchedValue)
            : this()
        {
            _unmatchedValue = unmatchedValue;
        }

        public SwitchExpressionException(string? message)
            : base(message)
        {
        }

        public SwitchExpressionException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }

        public object? UnmatchedValue => _unmatchedValue;

        public override string Message
        {
            get
            {
                if (_unmatchedValue is null)
                {
                    return base.Message;
                }

                return base.Message + Environment.NewLine + "Unmatched value was " + _unmatchedValue;
            }
        }

        [Obsolete("This API supports obsolete formatter-based serialization.", DiagnosticId = "SYSLIB0051")]
        public override void GetObjectData(SerializationInfo info, StreamingContext context)
        {
            if (info is null)
            {
                throw new ArgumentNullException(nameof(info));
            }
            info.AddValue(nameof(UnmatchedValue), _unmatchedValue, typeof(object));
        }
    }

    public struct PoolingAsyncValueTaskMethodBuilder
    {
        private AsyncTaskMethodBuilder _methodBuilder;

        public ValueTask Task => new ValueTask(_methodBuilder.Task);

        public static PoolingAsyncValueTaskMethodBuilder Create()
            => new PoolingAsyncValueTaskMethodBuilder
            {
                _methodBuilder = AsyncTaskMethodBuilder.Create()
            };

        public void AwaitOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion
            where TStateMachine : IAsyncStateMachine
            => _methodBuilder.AwaitOnCompleted(ref awaiter, ref stateMachine);

        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion
            where TStateMachine : IAsyncStateMachine
            => _methodBuilder.AwaitUnsafeOnCompleted(ref awaiter, ref stateMachine);

        public void SetException(Exception exception)
            => _methodBuilder.SetException(exception);

        public void SetResult()
            => _methodBuilder.SetResult();

        public void SetStateMachine(IAsyncStateMachine stateMachine)
            => _methodBuilder.SetStateMachine(stateMachine);

        public void Start<TStateMachine>(ref TStateMachine stateMachine)
            where TStateMachine : IAsyncStateMachine
            => _methodBuilder.Start(ref stateMachine);
    }

    public struct PoolingAsyncValueTaskMethodBuilder<TResult>
    {
        private AsyncTaskMethodBuilder<TResult> _methodBuilder;

        public ValueTask<TResult> Task => new ValueTask<TResult>(_methodBuilder.Task);

        public static PoolingAsyncValueTaskMethodBuilder<TResult> Create()
            => new PoolingAsyncValueTaskMethodBuilder<TResult>
            {
                _methodBuilder = AsyncTaskMethodBuilder<TResult>.Create()
            };

        public void AwaitOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion
            where TStateMachine : IAsyncStateMachine
            => _methodBuilder.AwaitOnCompleted(ref awaiter, ref stateMachine);

        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion
            where TStateMachine : IAsyncStateMachine
            => _methodBuilder.AwaitUnsafeOnCompleted(ref awaiter, ref stateMachine);

        public void SetException(Exception exception)
            => _methodBuilder.SetException(exception);

        public void SetResult(TResult result)
            => _methodBuilder.SetResult(result);

        public void SetStateMachine(IAsyncStateMachine stateMachine)
            => _methodBuilder.SetStateMachine(stateMachine);

        public void Start<TStateMachine>(ref TStateMachine stateMachine)
            where TStateMachine : IAsyncStateMachine
            => _methodBuilder.Start(ref stateMachine);
    }

    public ref partial struct DefaultInterpolatedStringHandler
    {
        public ReadOnlySpan<char> Text => ToString().AsSpan();

        public override string ToString()
            => _builder is not null ? _builder.ToString() : string.Empty;

        public void AppendFormatted(string? value, int alignment = 0, string? format = null)
            => AppendFormatted<string?>(value, alignment, format);

        public void AppendFormatted<T>(T value, int alignment)
            => AppendFormatted(value, alignment, null);

        public void Clear()
            => _builder?.Clear();
    }
}

namespace System.Threading.Tasks
{
    public readonly partial struct ValueTask<TResult>
    {
        public ValueTask<TResult> Preserve()
            => this;

        public bool Equals(ValueTask<TResult> other)
            => _token == other._token &&
               ReferenceEquals(_source, other._source) &&
               ReferenceEquals(_task, other._task) &&
               System.Collections.Generic.EqualityComparer<TResult>.Default.Equals(_result, other._result);

        public override int GetHashCode()
            => _source is not null ? HashCode.Combine(_source, _token) :
               _task is not null ? _task.GetHashCode() :
               _result is not null ? _result.GetHashCode() :
               0;

        public static bool operator ==(ValueTask<TResult> left, ValueTask<TResult> right)
            => left.Equals(right);

        public static bool operator !=(ValueTask<TResult> left, ValueTask<TResult> right)
            => !left.Equals(right);

        public override string? ToString()
            => string.Empty;
    }

    public partial class TaskFactory
    {
    }
}
