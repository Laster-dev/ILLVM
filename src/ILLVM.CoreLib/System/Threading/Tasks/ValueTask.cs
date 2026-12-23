using System.Runtime.CompilerServices;
using System.Threading.Tasks.Sources;

namespace System.Threading.Tasks.Sources
{
    public enum ValueTaskSourceStatus
    {
        Pending = 0,
        Succeeded = 1,
        Faulted = 2,
        Canceled = 3
    }

    [Flags]
    public enum ValueTaskSourceOnCompletedFlags
    {
        None = 0,
        UseSchedulingContext = 1,
        FlowExecutionContext = 2
    }

    public interface IValueTaskSource
    {
        ValueTaskSourceStatus GetStatus(short token);
        void OnCompleted(Action<object> continuation, object state, short token, ValueTaskSourceOnCompletedFlags flags);
        void GetResult(short token);
    }

    public interface IValueTaskSource<out TResult>
    {
        ValueTaskSourceStatus GetStatus(short token);
        void OnCompleted(Action<object> continuation, object state, short token, ValueTaskSourceOnCompletedFlags flags);
        TResult GetResult(short token);
    }
}

namespace System.Threading.Tasks
{

    /// <summary>同步完成零堆分配的轻量值类型异步任务（对齐 .NET 11 System.Threading.Tasks.ValueTask）。</summary>
    [AsyncMethodBuilder(typeof(AsyncValueTaskMethodBuilder))]
    public readonly partial struct ValueTask
    {
        internal readonly Task _task;
        internal readonly IValueTaskSource _source;
        internal readonly short _token;

        public ValueTask(Task task)
        {
            _task = task;
            _source = null;
            _token = 0;
        }

        public ValueTask(IValueTaskSource source, short token)
        {
            _task = null;
            _source = source ?? throw new ArgumentNullException("source");
            _token = token;
        }

        public static ValueTask CompletedTask => default;
        public static ValueTask FromCanceled(CancellationToken cancellationToken) => new ValueTask(Task.FromCanceled(cancellationToken));
        public static ValueTask<TResult> FromCanceled<TResult>(CancellationToken cancellationToken) => new ValueTask<TResult>(Task.FromCanceled<TResult>(cancellationToken));
        public static ValueTask<TResult> FromResult<TResult>(TResult result) => new ValueTask<TResult>(result);

        public bool IsCompleted => _source != null ? _source.GetStatus(_token) != ValueTaskSourceStatus.Pending : (_task == null || _task.IsCompleted);
        public bool IsCompletedSuccessfully => _source != null ? _source.GetStatus(_token) == ValueTaskSourceStatus.Succeeded : (_task == null || _task.IsCompletedSuccessfully);
        public bool IsFaulted => _source != null ? _source.GetStatus(_token) == ValueTaskSourceStatus.Faulted : (_task != null && _task.IsFaulted);
        public bool IsCanceled => _source != null ? _source.GetStatus(_token) == ValueTaskSourceStatus.Canceled : (_task != null && _task.IsCanceled);

        public Task AsTask() => _task ?? Task.CompletedTask;
        public ValueTaskAwaiter GetAwaiter() => new ValueTaskAwaiter(this);
        public ConfiguredValueTaskAwaitable ConfigureAwait(bool continueOnCapturedContext) => new ConfiguredValueTaskAwaitable(this);
    }

    /// <summary>同步完成零堆分配的泛型值类型异步任务（对齐 .NET 11 System.Threading.Tasks.ValueTask&lt;TResult&gt;）。</summary>
    [AsyncMethodBuilder(typeof(AsyncValueTaskMethodBuilder<>))]
    public readonly partial struct ValueTask<TResult>
    {
        internal readonly Task<TResult> _task;
        internal readonly IValueTaskSource<TResult> _source;
        internal readonly TResult _result;
        internal readonly short _token;

        public ValueTask(TResult result)
        {
            _task = null;
            _source = null;
            _result = result;
            _token = 0;
        }

        public ValueTask(Task<TResult> task)
        {
            _task = task;
            _source = null;
            _result = default;
            _token = 0;
        }

        public ValueTask(IValueTaskSource<TResult> source, short token)
        {
            _task = null;
            _source = source ?? throw new ArgumentNullException("source");
            _result = default;
            _token = token;
        }

        public bool IsCompleted => _source != null ? _source.GetStatus(_token) != ValueTaskSourceStatus.Pending : (_task == null || _task.IsCompleted);
        public bool IsCompletedSuccessfully => _source != null ? _source.GetStatus(_token) == ValueTaskSourceStatus.Succeeded : (_task == null || _task.IsCompletedSuccessfully);
        public bool IsFaulted => _source != null ? _source.GetStatus(_token) == ValueTaskSourceStatus.Faulted : (_task != null && _task.IsFaulted);
        public bool IsCanceled => _source != null ? _source.GetStatus(_token) == ValueTaskSourceStatus.Canceled : (_task != null && _task.IsCanceled);

        public TResult Result => _source != null ? _source.GetResult(_token) : (_task != null ? _task.Result : _result);

        public Task<TResult> AsTask() => _task ?? Task.FromResult(Result);
        public ValueTaskAwaiter<TResult> GetAwaiter() => new ValueTaskAwaiter<TResult>(this);
        public ConfiguredValueTaskAwaitable<TResult> ConfigureAwait(bool continueOnCapturedContext) => new ConfiguredValueTaskAwaitable<TResult>(this);
    }
}
