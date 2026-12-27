using System.Threading;
using System.Threading.Tasks;
using System.Threading.Tasks.Sources;

namespace System.Runtime.CompilerServices
{
    public interface IAsyncStateMachine
    {
        void MoveNext();
        void SetStateMachine(IAsyncStateMachine stateMachine);
    }

    public interface INotifyCompletion
    {
        void OnCompleted(Action continuation);
    }

    public interface ICriticalNotifyCompletion : INotifyCompletion
    {
        void UnsafeOnCompleted(Action continuation);
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface | AttributeTargets.Delegate | AttributeTargets.Enum | AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
    public sealed class AsyncMethodBuilderAttribute : Attribute
    {
        public Type BuilderType { get; }
        public AsyncMethodBuilderAttribute(Type builderType) { BuilderType = builderType; }
    }

    [AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
    public class StateMachineAttribute : Attribute
    {
        public Type StateMachineType { get; }
        public StateMachineAttribute(Type stateMachineType) { StateMachineType = stateMachineType; }
    }

    [AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
    public sealed class AsyncStateMachineAttribute : StateMachineAttribute
    {
        public AsyncStateMachineAttribute(Type stateMachineType) : base(stateMachineType) { }
    }

    [AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
    public sealed class AsyncIteratorStateMachineAttribute : StateMachineAttribute
    {
        public AsyncIteratorStateMachineAttribute(Type stateMachineType) : base(stateMachineType) { }
    }

    [AttributeUsage(AttributeTargets.Parameter, Inherited = false)]
    public sealed class EnumeratorCancellationAttribute : Attribute { }

    /* === Awaiters === */
    public readonly struct TaskAwaiter : ICriticalNotifyCompletion
    {
        private readonly Task _task;
        internal TaskAwaiter(Task task) { _task = task; }
        public bool IsCompleted => _task == null || _task.IsCompleted;
        public void OnCompleted(Action continuation) => _task.AddContinuation(continuation);
        public void UnsafeOnCompleted(Action continuation) => _task.AddContinuation(continuation);
        public void GetResult() { if (_task != null) _task.Wait(); }
    }

    public readonly struct TaskAwaiter<TResult> : ICriticalNotifyCompletion
    {
        private readonly Task<TResult> _task;
        internal TaskAwaiter(Task<TResult> task) { _task = task; }
        public bool IsCompleted => _task == null || _task.IsCompleted;
        public void OnCompleted(Action continuation) => _task.AddContinuation(continuation);
        public void UnsafeOnCompleted(Action continuation) => _task.AddContinuation(continuation);
        public TResult GetResult() => _task != null ? _task.Result : default;
    }

    public readonly struct ConfiguredTaskAwaitable
    {
        private readonly Task _task;
        private readonly ConfigureAwaitOptions _options;
        internal ConfiguredTaskAwaitable(Task task) : this(task, ConfigureAwaitOptions.ContinueOnCapturedContext) { }
        internal ConfiguredTaskAwaitable(Task task, ConfigureAwaitOptions options) { _task = task; _options = options; }
        public ConfiguredTaskAwaiter GetAwaiter() => new ConfiguredTaskAwaiter(_task, _options);

        public readonly struct ConfiguredTaskAwaiter : ICriticalNotifyCompletion
        {
            private readonly Task _task;
            private readonly ConfigureAwaitOptions _options;
            internal ConfiguredTaskAwaiter(Task task) : this(task, ConfigureAwaitOptions.ContinueOnCapturedContext) { }
            internal ConfiguredTaskAwaiter(Task task, ConfigureAwaitOptions options) { _task = task; _options = options; }
            public bool IsCompleted => (_options & ConfigureAwaitOptions.ForceYielding) == 0 && (_task == null || _task.IsCompleted);
            public void OnCompleted(Action continuation) => ScheduleContinuation(_task, _options, continuation);
            public void UnsafeOnCompleted(Action continuation) => ScheduleContinuation(_task, _options, continuation);
            public void GetResult()
            {
                if (_task == null) return;
                if ((_options & ConfigureAwaitOptions.SuppressThrowing) != 0)
                {
                    if (!_task.IsCompleted)
                    {
                        try { _task.Wait(); } catch { }
                    }
                    return;
                }
                _task.Wait();
            }

            private static void ScheduleContinuation(Task task, ConfigureAwaitOptions options, Action continuation)
            {
                if (continuation == null) return;
                SynchronizationContext captured = (options & ConfigureAwaitOptions.ContinueOnCapturedContext) != 0
                    ? SynchronizationContext.Current
                    : null;
                Action dispatch = captured != null
                    ? () => captured.Post(_ => continuation(), null)
                    : continuation;

                bool forceYield = (options & ConfigureAwaitOptions.ForceYielding) != 0;
                if (forceYield)
                {
                    if (task != null && !task.IsCompleted)
                        task.AddContinuation(() => AsyncRuntimeNative.PostWork(dispatch));
                    else
                        AsyncRuntimeNative.PostWork(dispatch);
                }
                else if (task != null)
                {
                    task.AddContinuation(dispatch);
                }
                else
                {
                    AsyncRuntimeNative.PostWork(dispatch);
                }
            }
        }
    }

    public readonly struct ConfiguredTaskAwaitable<TResult>
    {
        private readonly Task<TResult> _task;
        private readonly ConfigureAwaitOptions _options;
        internal ConfiguredTaskAwaitable(Task<TResult> task) : this(task, ConfigureAwaitOptions.ContinueOnCapturedContext) { }
        internal ConfiguredTaskAwaitable(Task<TResult> task, ConfigureAwaitOptions options) { _task = task; _options = options; }
        public ConfiguredTaskAwaiter GetAwaiter() => new ConfiguredTaskAwaiter(_task, _options);

        public readonly struct ConfiguredTaskAwaiter : ICriticalNotifyCompletion
        {
            private readonly Task<TResult> _task;
            private readonly ConfigureAwaitOptions _options;
            internal ConfiguredTaskAwaiter(Task<TResult> task) : this(task, ConfigureAwaitOptions.ContinueOnCapturedContext) { }
            internal ConfiguredTaskAwaiter(Task<TResult> task, ConfigureAwaitOptions options) { _task = task; _options = options; }
            public bool IsCompleted => (_options & ConfigureAwaitOptions.ForceYielding) == 0 && (_task == null || _task.IsCompleted);
            public void OnCompleted(Action continuation) => ScheduleContinuation(_task, _options, continuation);
            public void UnsafeOnCompleted(Action continuation) => ScheduleContinuation(_task, _options, continuation);
            public TResult GetResult() => _task != null ? _task.Result : default;

            private static void ScheduleContinuation(Task<TResult> task, ConfigureAwaitOptions options, Action continuation)
            {
                if (continuation == null) return;
                SynchronizationContext captured = (options & ConfigureAwaitOptions.ContinueOnCapturedContext) != 0
                    ? SynchronizationContext.Current
                    : null;
                Action dispatch = captured != null
                    ? () => captured.Post(_ => continuation(), null)
                    : continuation;

                bool forceYield = (options & ConfigureAwaitOptions.ForceYielding) != 0;
                if (forceYield)
                {
                    if (task != null && !task.IsCompleted)
                        task.AddContinuation(() => AsyncRuntimeNative.PostWork(dispatch));
                    else
                        AsyncRuntimeNative.PostWork(dispatch);
                }
                else if (task != null)
                {
                    task.AddContinuation(dispatch);
                }
                else
                {
                    AsyncRuntimeNative.PostWork(dispatch);
                }
            }
        }
    }

    public readonly struct ValueTaskAwaiter : ICriticalNotifyCompletion
    {
        private readonly ValueTask _value;
        internal ValueTaskAwaiter(ValueTask value) { _value = value; }
        public bool IsCompleted => _value.IsCompleted;
        public void OnCompleted(Action continuation)
        {
            if (_value._source != null)
                _value._source.OnCompleted(s => ((Action)s)(), continuation, _value._token, ValueTaskSourceOnCompletedFlags.None);
            else if (_value._task != null)
                _value._task.AddContinuation(continuation);
            else
                AsyncRuntimeNative.RunOrEnqueueInline(continuation);
        }
        public void UnsafeOnCompleted(Action continuation) => OnCompleted(continuation);
        public void GetResult()
        {
            if (_value._source != null) _value._source.GetResult(_value._token);
            else if (_value._task != null) _value._task.Wait();
        }
    }

    public readonly struct ValueTaskAwaiter<TResult> : ICriticalNotifyCompletion
    {
        private readonly ValueTask<TResult> _value;
        internal ValueTaskAwaiter(ValueTask<TResult> value) { _value = value; }
        public bool IsCompleted => _value.IsCompleted;
        public void OnCompleted(Action continuation)
        {
            if (_value._source != null)
                _value._source.OnCompleted(s => ((Action)s)(), continuation, _value._token, ValueTaskSourceOnCompletedFlags.None);
            else if (_value._task != null)
                _value._task.AddContinuation(continuation);
            else
                AsyncRuntimeNative.RunOrEnqueueInline(continuation);
        }
        public void UnsafeOnCompleted(Action continuation) => OnCompleted(continuation);
        public TResult GetResult()
        {
            if (_value._source != null) return _value._source.GetResult(_value._token);
            return _value._task != null ? _value._task.Result : _value._result;
        }
    }

    public readonly struct ConfiguredValueTaskAwaitable
    {
        private readonly ValueTask _value;
        internal ConfiguredValueTaskAwaitable(ValueTask value) { _value = value; }
        public ConfiguredValueTaskAwaiter GetAwaiter() => new ConfiguredValueTaskAwaiter(_value);

        public readonly struct ConfiguredValueTaskAwaiter : ICriticalNotifyCompletion
        {
            private readonly ValueTask _value;
            internal ConfiguredValueTaskAwaiter(ValueTask value) { _value = value; }
            public bool IsCompleted => _value.IsCompleted;
            public void OnCompleted(Action continuation) => _value.GetAwaiter().OnCompleted(continuation);
            public void UnsafeOnCompleted(Action continuation) => _value.GetAwaiter().UnsafeOnCompleted(continuation);
            public void GetResult() => _value.GetAwaiter().GetResult();
        }
    }

    public readonly struct ConfiguredValueTaskAwaitable<TResult>
    {
        private readonly ValueTask<TResult> _value;
        internal ConfiguredValueTaskAwaitable(ValueTask<TResult> value) { _value = value; }
        public ConfiguredValueTaskAwaiter GetAwaiter() => new ConfiguredValueTaskAwaiter(_value);

        public readonly struct ConfiguredValueTaskAwaiter : ICriticalNotifyCompletion
        {
            private readonly ValueTask<TResult> _value;
            internal ConfiguredValueTaskAwaiter(ValueTask<TResult> value) { _value = value; }
            public bool IsCompleted => _value.IsCompleted;
            public void OnCompleted(Action continuation) => _value.GetAwaiter().OnCompleted(continuation);
            public void UnsafeOnCompleted(Action continuation) => _value.GetAwaiter().UnsafeOnCompleted(continuation);
            public TResult GetResult() => _value.GetAwaiter().GetResult();
        }
    }

    public readonly struct YieldAwaitable
    {
        public YieldAwaiter GetAwaiter() => default;

        public readonly struct YieldAwaiter : ICriticalNotifyCompletion
        {
            public bool IsCompleted => false;
            public void OnCompleted(Action continuation) => AsyncRuntimeNative.PostWork(continuation);
            public void UnsafeOnCompleted(Action continuation) => AsyncRuntimeNative.PostWork(continuation);
            public void GetResult() { }
        }
    }

    /* === 无装箱泛型状态机承载盒（ARC 自引用环自动打破：终态即清空 StateMachine = default） === */
    internal sealed class AsyncStateMachineBox<TStateMachine> : Task
        where TStateMachine : IAsyncStateMachine
    {
        public TStateMachine StateMachine;

        public void MoveNext()
        {
            StateMachine.MoveNext();
            if (IsCompleted)
            {
                // 关键 ARC 环破除：Task 进入终态后立即清空状态机字段（释放所有捕获对象与 builder._task 自引用）
                StateMachine = default;
            }
        }
    }

    internal sealed class AsyncStateMachineBox<TStateMachine, TResult> : Task<TResult>
        where TStateMachine : IAsyncStateMachine
    {
        public TStateMachine StateMachine;

        public void MoveNext()
        {
            StateMachine.MoveNext();
            if (IsCompleted)
            {
                // 关键 ARC 环破除：Task<TResult> 进入终态后立即清空状态机字段
                StateMachine = default;
            }
        }
    }

    internal sealed class AsyncVoidStateMachineBox<TStateMachine>
        where TStateMachine : IAsyncStateMachine
    {
        public TStateMachine StateMachine;

        public void MoveNext()
        {
            StateMachine.MoveNext();
        }
    }

    /* === Roslyn Async Method Builders（全程零装箱，同步完成 0 堆分配） === */
    public struct AsyncTaskMethodBuilder
    {
        private Task _task;

        public static AsyncTaskMethodBuilder Create() => default;

        public void Start<TStateMachine>(ref TStateMachine stateMachine) where TStateMachine : IAsyncStateMachine
        {
            stateMachine.MoveNext();
        }

        public void SetStateMachine(IAsyncStateMachine stateMachine) { }

        public Task Task => _task ?? (_task = new Task());

        public void SetResult()
        {
            if (_task == null)
            {
                _task = Task.CompletedTask;
            }
            else
            {
                _task.TrySetCompleted();
            }
        }

        public void SetException(Exception exception)
        {
            if (_task == null)
            {
                _task = Task.FromException(exception);
            }
            else
            {
                _task.TrySetException(exception);
            }
        }

        public void AwaitOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            if (_task is AsyncStateMachineBox<TStateMachine> existingBox)
            {
                awaiter.OnCompleted(existingBox.MoveNext);
                return;
            }
            var box = new AsyncStateMachineBox<TStateMachine>();
            _task = box;
            box.StateMachine = stateMachine;
            awaiter.OnCompleted(box.MoveNext);
        }

        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            if (_task is AsyncStateMachineBox<TStateMachine> existingBox)
            {
                awaiter.UnsafeOnCompleted(existingBox.MoveNext);
                return;
            }
            var box = new AsyncStateMachineBox<TStateMachine>();
            _task = box;
            box.StateMachine = stateMachine;
            awaiter.UnsafeOnCompleted(box.MoveNext);
        }
    }

    public struct AsyncTaskMethodBuilder<TResult>
    {
        private Task<TResult> _task;

        public static AsyncTaskMethodBuilder<TResult> Create() => default;

        public void Start<TStateMachine>(ref TStateMachine stateMachine) where TStateMachine : IAsyncStateMachine
        {
            stateMachine.MoveNext();
        }

        public void SetStateMachine(IAsyncStateMachine stateMachine) { }

        public Task<TResult> Task => _task ?? (_task = new Task<TResult>());

        public void SetResult(TResult result)
        {
            if (_task == null)
            {
                _task = System.Threading.Tasks.Task.FromResult(result);
            }
            else
            {
                _task.TrySetResult(result);
            }
        }

        public void SetException(Exception exception)
        {
            if (_task == null)
            {
                _task = System.Threading.Tasks.Task.FromException<TResult>(exception);
            }
            else
            {
                _task.TrySetException(exception);
            }
        }

        public void AwaitOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            if (_task is AsyncStateMachineBox<TStateMachine, TResult> existingBox)
            {
                awaiter.OnCompleted(existingBox.MoveNext);
                return;
            }
            var box = new AsyncStateMachineBox<TStateMachine, TResult>();
            _task = box;
            box.StateMachine = stateMachine;
            awaiter.OnCompleted(box.MoveNext);
        }

        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            if (_task is AsyncStateMachineBox<TStateMachine, TResult> existingBox)
            {
                awaiter.UnsafeOnCompleted(existingBox.MoveNext);
                return;
            }
            var box = new AsyncStateMachineBox<TStateMachine, TResult>();
            _task = box;
            box.StateMachine = stateMachine;
            awaiter.UnsafeOnCompleted(box.MoveNext);
        }
    }

    public struct AsyncValueTaskMethodBuilder
    {
        private Task _task;
        private bool _haveResult;

        public static AsyncValueTaskMethodBuilder Create() => default;

        public void Start<TStateMachine>(ref TStateMachine stateMachine) where TStateMachine : IAsyncStateMachine
        {
            stateMachine.MoveNext();
        }

        public void SetStateMachine(IAsyncStateMachine stateMachine) { }

        public ValueTask Task
        {
            get
            {
                if (_haveResult) return ValueTask.CompletedTask;
                return new ValueTask(_task ?? (_task = new Task()));
            }
        }

        public void SetResult()
        {
            if (_task == null)
            {
                _haveResult = true;
            }
            else
            {
                _task.TrySetCompleted();
            }
        }

        public void SetException(Exception exception)
        {
            if (_task == null) _task = System.Threading.Tasks.Task.FromException(exception);
            else _task.TrySetException(exception);
        }

        public void AwaitOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            if (_task is AsyncStateMachineBox<TStateMachine> existingBox)
            {
                awaiter.OnCompleted(existingBox.MoveNext);
                return;
            }
            var box = new AsyncStateMachineBox<TStateMachine>();
            _task = box;
            box.StateMachine = stateMachine;
            awaiter.OnCompleted(box.MoveNext);
        }

        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            if (_task is AsyncStateMachineBox<TStateMachine> existingBox)
            {
                awaiter.UnsafeOnCompleted(existingBox.MoveNext);
                return;
            }
            var box = new AsyncStateMachineBox<TStateMachine>();
            _task = box;
            box.StateMachine = stateMachine;
            awaiter.UnsafeOnCompleted(box.MoveNext);
        }
    }

    public struct AsyncValueTaskMethodBuilder<TResult>
    {
        private Task<TResult> _task;
        private TResult _result;
        private bool _haveResult;

        public static AsyncValueTaskMethodBuilder<TResult> Create() => default;

        public void Start<TStateMachine>(ref TStateMachine stateMachine) where TStateMachine : IAsyncStateMachine
        {
            stateMachine.MoveNext();
        }

        public void SetStateMachine(IAsyncStateMachine stateMachine) { }

        public ValueTask<TResult> Task
        {
            get
            {
                if (_haveResult) return new ValueTask<TResult>(_result);
                return new ValueTask<TResult>(_task ?? (_task = new Task<TResult>()));
            }
        }

        public void SetResult(TResult result)
        {
            if (_task == null)
            {
                _result = result;
                _haveResult = true;
            }
            else
            {
                _task.TrySetResult(result);
            }
        }

        public void SetException(Exception exception)
        {
            if (_task == null) _task = System.Threading.Tasks.Task.FromException<TResult>(exception);
            else _task.TrySetException(exception);
        }

        public void AwaitOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            if (_task is AsyncStateMachineBox<TStateMachine, TResult> existingBox)
            {
                awaiter.OnCompleted(existingBox.MoveNext);
                return;
            }
            var box = new AsyncStateMachineBox<TStateMachine, TResult>();
            _task = box;
            box.StateMachine = stateMachine;
            awaiter.OnCompleted(box.MoveNext);
        }

        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            if (_task is AsyncStateMachineBox<TStateMachine, TResult> existingBox)
            {
                awaiter.UnsafeOnCompleted(existingBox.MoveNext);
                return;
            }
            var box = new AsyncStateMachineBox<TStateMachine, TResult>();
            _task = box;
            box.StateMachine = stateMachine;
            awaiter.UnsafeOnCompleted(box.MoveNext);
        }
    }

    public struct AsyncVoidMethodBuilder
    {
        private object _box;

        public static AsyncVoidMethodBuilder Create() => default;

        public void Start<TStateMachine>(ref TStateMachine stateMachine) where TStateMachine : IAsyncStateMachine
        {
            stateMachine.MoveNext();
        }

        public void SetStateMachine(IAsyncStateMachine stateMachine) { }
        public void SetResult() { }
        public void SetException(Exception exception) { throw exception; }

        public void AwaitOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            if (_box is AsyncVoidStateMachineBox<TStateMachine> existing)
            {
                awaiter.OnCompleted(existing.MoveNext);
                return;
            }
            var box = new AsyncVoidStateMachineBox<TStateMachine>();
            _box = box;
            box.StateMachine = stateMachine;
            awaiter.OnCompleted(box.MoveNext);
        }

        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            if (_box is AsyncVoidStateMachineBox<TStateMachine> existing)
            {
                awaiter.UnsafeOnCompleted(existing.MoveNext);
                return;
            }
            var box = new AsyncVoidStateMachineBox<TStateMachine>();
            _box = box;
            box.StateMachine = stateMachine;
            awaiter.UnsafeOnCompleted(box.MoveNext);
        }
    }

    /// <summary>支持 async IAsyncEnumerable&lt;T&gt; (yield return + await foreach) 的无装箱异步迭代器构建器。</summary>
    public struct AsyncIteratorMethodBuilder
    {
        public static AsyncIteratorMethodBuilder Create() => default;

        public void MoveNext<TStateMachine>(ref TStateMachine stateMachine)
            where TStateMachine : IAsyncStateMachine
        {
            stateMachine.MoveNext();
        }

        public void AwaitOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            // Roslyn 为 async IAsyncEnumerable<T> 生成的本身就是引用类型 class 状态机，直接回调 MoveNext 即可零装箱
            IAsyncStateMachine sm = stateMachine;
            awaiter.OnCompleted(sm.MoveNext);
        }

        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            IAsyncStateMachine sm = stateMachine;
            awaiter.UnsafeOnCompleted(sm.MoveNext);
        }

        public void Complete() { }
    }
}

namespace System.Threading.Tasks.Sources
{
    /// <summary>支持 async IAsyncEnumerable&lt;T&gt; 复用的值类型手动重置异步源（零 GC / Consume-once ARC）。</summary>
    public struct ManualResetValueTaskSourceCore<TResult>
    {
        private Task<TResult> _task;
        private TResult _result;
        private Exception _error;
        private bool _completed;
        private short _version;

        public bool RunContinuationsAsynchronously { get; set; }
        public short Version => _version;

        public void Reset()
        {
            _version++;
            _task = null;
            _result = default;
            _error = null;
            _completed = false;
        }

        public void SetResult(TResult result)
        {
            _result = result;
            _completed = true;
            var t = _task;
            if (t != null) t.TrySetResult(result);
        }

        public void SetException(Exception error)
        {
            _error = error;
            _completed = true;
            var t = _task;
            if (t != null) t.TrySetException(error);
        }

        public ValueTaskSourceStatus GetStatus(short token)
        {
            if (token != _version) throw new InvalidOperationException("Invalid ValueTask token.");
            if (!_completed) return ValueTaskSourceStatus.Pending;
            return _error != null ? ValueTaskSourceStatus.Faulted : ValueTaskSourceStatus.Succeeded;
        }

        public TResult GetResult(short token)
        {
            if (token != _version) throw new InvalidOperationException("Invalid ValueTask token.");
            if (!_completed && _task != null) return _task.Result;
            if (_error != null) throw _error;
            return _result;
        }

        public void OnCompleted(Action<object> continuation, object state, short token, ValueTaskSourceOnCompletedFlags flags)
        {
            if (token != _version) throw new InvalidOperationException("Invalid ValueTask token.");
            if (_completed)
            {
                AsyncRuntimeNative.RunOrEnqueueInline(() => continuation(state));
                return;
            }
            if (_task == null) _task = new Task<TResult>();
            _task.AddContinuation(() => continuation(state));
        }
    }
}
