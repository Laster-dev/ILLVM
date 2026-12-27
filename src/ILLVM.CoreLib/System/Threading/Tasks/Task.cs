using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace System.Threading.Tasks
{
    public enum TaskStatus
    {
        Created = 0,
        WaitingForActivation = 1,
        WaitingToRun = 2,
        Running = 3,
        WaitingForChildrenToComplete = 4,
        RanToCompletion = 5,
        Canceled = 6,
        Faulted = 7
    }

    [Flags]
    public enum TaskCreationOptions
    {
        None = 0,
        PreferFairness = 1,
        LongRunning = 2,
        AttachedToParent = 4,
        DenyChildAttach = 8,
        HideScheduler = 16,
        RunContinuationsAsynchronously = 64
    }

    [Flags]
    public enum TaskContinuationOptions
    {
        None = 0,
        PreferFairness = 1,
        LongRunning = 2,
        AttachedToParent = 4,
        DenyChildAttach = 8,
        HideScheduler = 16,
        LazyCancellation = 32,
        RunContinuationsAsynchronously = 64,
        NotOnRanToCompletion = 65536,
        NotOnFaulted = 131072,
        NotOnCanceled = 262144,
        OnlyOnRanToCompletion = 393216,
        OnlyOnFaulted = 327680,
        OnlyOnCanceled = 196608,
        ExecuteSynchronously = 524288
    }

    public partial class TaskCanceledException : OperationCanceledException
    {
        private readonly WeakReference<Task> _task;

        public TaskCanceledException() : base("A task was canceled.") { }
        public TaskCanceledException(string message) : base(message) { }
        public TaskCanceledException(string message, Exception innerException) : base(message) { }
        public TaskCanceledException(Task task) : base("A task was canceled.")
        {
            if (task != null) _task = new WeakReference<Task>(task);
        }

        public Task Task => _task != null && _task.TryGetTarget(out Task t) ? t : null;
    }

    /// <summary>内部异步运行时 C 桥接（线程池、计时器、对称转移 Trampoline、Zero-Pin IOCP）。</summary>
    internal static class AsyncRuntimeNative
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_async_post_work")]
        internal static extern void PostWork(Action action);

        internal static void PostWorkWithFlow(Action action)
        {
            ExecutionContext ec = ExecutionContext.CaptureForFlow();
            PostWork(ExecutionContext.WrapIfNeeded(ec, action));
        }

        [DllImport("illvm_runtime", EntryPoint = "illvm_async_schedule_timer")]
        internal static extern void ScheduleTimer(int delayMs, Action action);

        [DllImport("illvm_runtime", EntryPoint = "illvm_async_run_or_enqueue_inline")]
        internal static extern void RunOrEnqueueInline(Action action);

        [DllImport("illvm_runtime", EntryPoint = "illvm_async_is_pool_thread")]
        internal static extern int IsPoolThread();

        [DllImport("illvm_runtime", EntryPoint = "illvm_async_sock_recv")]
        internal static extern int SockRecvAsync(long sock, byte[] buffer, int offset, int count, Action<int, int> onComplete);

        [DllImport("illvm_runtime", EntryPoint = "illvm_async_sock_send")]
        internal static extern int SockSendAsync(long sock, byte[] buffer, int offset, int count, Action<int, int> onComplete);

        [DllImport("illvm_runtime", EntryPoint = "illvm_async_sock_accept")]
        internal static extern int SockAcceptAsync(long listenSock, Action<long, int> onComplete);

        [DllImport("illvm_runtime", EntryPoint = "illvm_async_sock_connect_v4")]
        internal static extern int SockConnectV4Async(long sock, uint ipNet, int port, Action<int, int> onComplete);

        [DllImport("illvm_runtime", EntryPoint = "illvm_async_sock_recvfrom_v4")]
        internal static extern int SockRecvFromV4Async(long sock, byte[] buffer, int offset, int count, Action<int, uint, int, int> onComplete);

        [DllImport("illvm_runtime", EntryPoint = "illvm_async_sock_sendto_v4")]
        internal static extern int SockSendToV4Async(long sock, byte[] buffer, int offset, int count, uint ipNet, int port, Action<int, int> onComplete);

        [DllImport("illvm_runtime", EntryPoint = "illvm_async_file_open")]
        internal static extern long FileOpenAsync(string path, int mode, int access, int share);

        [DllImport("illvm_runtime", EntryPoint = "illvm_async_file_read")]
        internal static extern int FileReadAsync(long handle, long offset, byte[] buffer, int offsetInBuf, int count, Action<int, int> onComplete);

        [DllImport("illvm_runtime", EntryPoint = "illvm_async_file_write")]
        internal static extern int FileWriteAsync(long handle, long offset, byte[] buffer, int offsetInBuf, int count, Action<int, int> onComplete);

        [DllImport("illvm_runtime", EntryPoint = "illvm_async_file_close")]
        internal static extern void FileCloseAsync(long handle);
    }

    /// <summary>
    /// 零 GC / ARC 类型擦除异步任务基类（对齐 .NET 11 System.Threading.Tasks.Task）：
    /// - 进入终态时原子消费并清空 continuation 链表（Consume-once），消除 ARC 引用残留；
    /// - 同步阻塞等待仅在显式调用 Wait()/GetResult() 时惰性创建 OS Event，热路径 0 内核对象分配。
    /// </summary>
    public partial class Task
    {
        private const int StateCreated = -1;
        private const int StateRunning = 0;
        private const int StateRanToCompletion = 1;
        private const int StateFaulted = 2;
        private const int StateCanceled = 3;

        private sealed class ContinuationNode
        {
            public Action Action;
            public ExecutionContext Context;
            public ContinuationNode Next;
        }

        private static Task s_completedTask;
        private static TaskFactory s_factory;

        [ThreadStatic]
        private protected static int? s_currentTaskId;

        public static TaskFactory Factory => s_factory ?? (s_factory = new TaskFactory());

        private int _state;
        private Exception _exception;
        private readonly Lock _sync = new Lock();
        private ContinuationNode _continuations;
        private ManualResetEventSlim _waitEvent;
        private Action _scheduledAction;
        private Action<object> _scheduledStateAction;
        private protected object _asyncState;
        private protected CancellationToken _creationToken;
        private protected TaskCreationOptions _creationOptions;

        internal Task()
        {
            _state = StateRunning;
        }

        internal Task(Action action, Action<object> stateAction, object state, CancellationToken cancellationToken, TaskCreationOptions creationOptions, bool isCreated)
        {
            _asyncState = state;
            _creationToken = cancellationToken;
            _creationOptions = creationOptions;
            if (isCreated && cancellationToken.IsCancellationRequested)
            {
                _exception = new TaskCanceledException(this);
                _state = StateCanceled;
            }
            else
            {
                _scheduledAction = action;
                _scheduledStateAction = stateAction;
                _state = isCreated ? StateCreated : StateRunning;
            }
        }

        private Task(int completedState, Exception ex)
        {
            _state = completedState;
            _exception = ex;
        }

        private static bool IsCompletedState(int s)
            => s == StateRanToCompletion || s == StateFaulted || s == StateCanceled;

        internal virtual void ClearScheduledWork()
        {
            _scheduledAction = null;
            _scheduledStateAction = null;
        }

        private void SyncCreatedCancellation()
        {
            if (Volatile.Read(ref _state) != StateCreated || !_creationToken.IsCancellationRequested)
                return;

            ContinuationNode toRun = null;
            _sync.Enter();
            if (Interlocked.CompareExchange(ref _state, StateCanceled, StateCreated) == StateCreated)
            {
                _exception = new TaskCanceledException(this);
                ClearScheduledWork();
                toRun = _continuations;
                _continuations = null;
                if (_waitEvent != null) _waitEvent.Set();
            }
            _sync.Exit();

            if (toRun != null) RunContinuations(toRun);
        }

        public static Task CompletedTask => s_completedTask ?? (s_completedTask = new Task(StateRanToCompletion, null));

        public TaskStatus Status
        {
            get
            {
                SyncCreatedCancellation();
                int s = Volatile.Read(ref _state);
                if (s == StateCreated) return TaskStatus.Created;
                if (s == StateRanToCompletion) return TaskStatus.RanToCompletion;
                if (s == StateFaulted) return TaskStatus.Faulted;
                if (s == StateCanceled) return TaskStatus.Canceled;
                return TaskStatus.Running;
            }
        }

        public bool IsCompleted { get { SyncCreatedCancellation(); return IsCompletedState(Volatile.Read(ref _state)); } }
        public bool IsCompletedSuccessfully => Volatile.Read(ref _state) == StateRanToCompletion;
        public bool IsFaulted => Volatile.Read(ref _state) == StateFaulted;
        public bool IsCanceled { get { SyncCreatedCancellation(); return Volatile.Read(ref _state) == StateCanceled; } }

        public AggregateException Exception
        {
            get
            {
                Exception ex = _exception;
                if (ex == null) return null;
                if (ex is AggregateException agg) return agg;
                return new AggregateException(ex);
            }
        }

        internal Exception RawException => _exception;

        public TaskAwaiter GetAwaiter() => new TaskAwaiter(this);
        public ConfiguredTaskAwaitable ConfigureAwait(bool continueOnCapturedContext)
            => new ConfiguredTaskAwaitable(this, continueOnCapturedContext ? ConfigureAwaitOptions.ContinueOnCapturedContext : ConfigureAwaitOptions.None);

        internal bool TrySetCompleted()
        {
            ContinuationNode toRun = null;
            _sync.Enter();
            if (IsCompletedState(_state))
            {
                _sync.Exit();
                return false;
            }
            Volatile.Write(ref _state, StateRanToCompletion);
            toRun = _continuations;
            _continuations = null;
            if (_waitEvent != null) _waitEvent.Set();
            _sync.Exit();

            RunContinuations(toRun);
            return true;
        }

        internal bool TrySetException(Exception exception)
        {
            if (exception == null) exception = new Exception("Task faulted.");
            ContinuationNode toRun = null;
            _sync.Enter();
            if (IsCompletedState(_state))
            {
                _sync.Exit();
                return false;
            }
            _exception = exception;
            Volatile.Write(ref _state, StateFaulted);
            toRun = _continuations;
            _continuations = null;
            if (_waitEvent != null) _waitEvent.Set();
            _sync.Exit();

            RunContinuations(toRun);
            return true;
        }

        internal bool TrySetCanceled()
        {
            ContinuationNode toRun = null;
            _sync.Enter();
            if (IsCompletedState(_state))
            {
                _sync.Exit();
                return false;
            }
            _exception = new TaskCanceledException(this);
            Volatile.Write(ref _state, StateCanceled);
            toRun = _continuations;
            _continuations = null;
            if (_waitEvent != null) _waitEvent.Set();
            _sync.Exit();

            RunContinuations(toRun);
            return true;
        }

        internal void AddContinuation(Action continuation)
        {
            if (continuation == null) return;
            SyncCreatedCancellation();
            ExecutionContext ec = ExecutionContext.CaptureForFlow();
            bool completedNow = false;
            _sync.Enter();
            if (IsCompletedState(_state))
            {
                completedNow = true;
            }
            else
            {
                var node = new ContinuationNode { Action = continuation, Context = ec, Next = _continuations };
                _continuations = node;
            }
            _sync.Exit();

            if (completedNow)
            {
                AsyncRuntimeNative.RunOrEnqueueInline(ExecutionContext.WrapIfNeeded(ec, continuation));
            }
        }

        private static void RunContinuations(ContinuationNode head)
        {
            // 按注册顺序反转后依次通过对称转移 Trampoline 派发，避免深层链爆栈
            ContinuationNode rev = null;
            while (head != null)
            {
                ContinuationNode next = head.Next;
                head.Next = rev;
                rev = head;
                head = next;
            }
            while (rev != null)
            {
                Action act = rev.Action;
                ExecutionContext ec = rev.Context;
                rev.Action = null;
                rev.Context = null;
                ContinuationNode next = rev.Next;
                rev.Next = null;
                rev = next;
                if (act != null)
                {
                    Action dispatch = ExecutionContext.WrapIfNeeded(ec, act);
                    // 默认 TaskScheduler 只允许在线程池线程上内联执行 continuation；
                    // 非线程池线程（如 LongRunning 专职线程）完成 Task 时必须派发到线程池，
                    // 避免 continuation 占用完成线程的栈帧并阻塞其展开。
                    if (AsyncRuntimeNative.IsPoolThread() != 0)
                        AsyncRuntimeNative.RunOrEnqueueInline(dispatch);
                    else
                        AsyncRuntimeNative.PostWork(dispatch);
                }
            }
        }

        public void Wait()
        {
            if (!IsCompleted)
            {
                ManualResetEventSlim ev = null;
                _sync.Enter();
                if (!IsCompletedState(_state))
                {
                    if (_waitEvent == null) _waitEvent = new ManualResetEventSlim(false);
                    ev = _waitEvent;
                }
                _sync.Exit();
                if (ev != null) ev.Wait();
            }
            ThrowIfExceptional();
        }

        public bool Wait(int millisecondsTimeout)
        {
            if (IsCompleted)
            {
                ThrowIfExceptionalWrapped();
                return true;
            }
            ManualResetEventSlim ev = null;
            _sync.Enter();
            if (!IsCompletedState(_state))
            {
                if (_waitEvent == null) _waitEvent = new ManualResetEventSlim(false);
                ev = _waitEvent;
            }
            _sync.Exit();
            if (ev != null && !ev.Wait(millisecondsTimeout)) return false;
            ThrowIfExceptionalWrapped();
            return true;
        }

        internal virtual bool HasScheduledWork => _scheduledAction != null || _scheduledStateAction != null;

        internal void StartCore()
        {
            SyncCreatedCancellation();
            if (IsCompletedState(Volatile.Read(ref _state)))
                throw new InvalidOperationException("Start may not be called on a task that has completed.");
            if (!HasScheduledWork)
                throw new InvalidOperationException("Start may not be called on a promise-style task.");
            if (Interlocked.CompareExchange(ref _state, StateRunning, StateCreated) != StateCreated)
                throw new InvalidOperationException("Start may not be called on a task that was already started.");
            if ((_creationOptions & TaskCreationOptions.LongRunning) != 0)
            {
                var thread = new Thread(ExecuteScheduledWork);
                thread.IsBackground = true;
                thread.Start();
            }
            else
            {
                AsyncRuntimeNative.PostWorkWithFlow(ExecuteScheduledWork);
            }
        }

        internal void RunSynchronouslyCore()
        {
            SyncCreatedCancellation();
            if (IsCompletedState(Volatile.Read(ref _state)))
                throw new InvalidOperationException("RunSynchronously may not be called on a task that has completed.");
            if (!HasScheduledWork)
                throw new InvalidOperationException("RunSynchronously may not be called on a task not bound to a delegate.");
            if (Interlocked.CompareExchange(ref _state, StateRunning, StateCreated) != StateCreated)
                throw new InvalidOperationException("RunSynchronously may not be called on a task that was already started.");
            ExecuteScheduledWork();
        }

        internal virtual void ExecuteScheduledWork()
        {
            Action act = _scheduledAction;
            Action<object> stateAct = _scheduledStateAction;
            object state = _asyncState;
            CancellationToken ct = _creationToken;
            _scheduledAction = null;
            _scheduledStateAction = null;

            if (ct.IsCancellationRequested)
            {
                TrySetCanceled();
                return;
            }
            int? previousTaskId = s_currentTaskId;
            s_currentTaskId = Id;
            try
            {
                if (act != null) act();
                else if (stateAct != null) stateAct(state);
                TrySetCompleted();
            }
            catch (Exception ex)
            {
                TrySetException(ex);
            }
            finally
            {
                s_currentTaskId = previousTaskId;
            }
        }

        internal void DisposeCore()
        {
            if (!IsCompleted)
                throw new InvalidOperationException("A task may only be disposed if it is in a completion state.");
            ManualResetEventSlim ev;
            _sync.Enter();
            ev = _waitEvent;
            _waitEvent = null;
            _sync.Exit();
            if (ev != null) ev.Dispose();
        }

        internal void ThrowIfExceptionalWrapped()
        {
            int s = Volatile.Read(ref _state);
            if (s == StateFaulted || s == StateCanceled)
            {
                Exception ex = _exception;
                if (ex != null)
                {
                    if (ex is AggregateException) throw ex;
                    throw new AggregateException(ex);
                }
                if (s == StateCanceled) throw new AggregateException(new TaskCanceledException(this));
            }
        }

        internal void ThrowIfExceptional()
        {
            int s = Volatile.Read(ref _state);
            if (s == StateFaulted || s == StateCanceled)
            {
                Exception ex = _exception;
                if (ex != null) throw ex;
                throw new TaskCanceledException(this);
            }
        }

        /* === 静态工厂与组合原语 === */
        public static Task<TResult> FromResult<TResult>(TResult result)
        {
            var t = new Task<TResult>();
            t.TrySetResult(result);
            return t;
        }

        public static Task FromException(Exception exception)
        {
            var t = new Task();
            t.TrySetException(exception);
            return t;
        }

        public static Task<TResult> FromException<TResult>(Exception exception)
        {
            var t = new Task<TResult>();
            t.TrySetException(exception);
            return t;
        }

        public static Task FromCanceled(CancellationToken cancellationToken)
        {
            var t = new Task();
            t.TrySetCanceled();
            return t;
        }

        public static Task<TResult> FromCanceled<TResult>(CancellationToken cancellationToken)
        {
            var t = new Task<TResult>();
            t.TrySetCanceled();
            return t;
        }

        public static YieldAwaitable Yield() => default;

        public static Task Delay(int millisecondsDelay) => Delay(millisecondsDelay, CancellationToken.None);
        public static Task Delay(TimeSpan delay) => Delay((int)delay.TotalMilliseconds, CancellationToken.None);
        public static Task Delay(TimeSpan delay, CancellationToken cancellationToken) => Delay((int)delay.TotalMilliseconds, cancellationToken);

        public static Task Delay(int millisecondsDelay, CancellationToken cancellationToken)
        {
            if (millisecondsDelay < -1) throw new ArgumentOutOfRangeException("millisecondsDelay");
            if (cancellationToken.IsCancellationRequested) return FromCanceled(cancellationToken);
            if (millisecondsDelay == 0) return CompletedTask;

            var t = new Task();
            if (cancellationToken.CanBeCanceled)
            {
                cancellationToken.Register(() => t.TrySetCanceled());
            }
            if (millisecondsDelay > 0)
            {
                AsyncRuntimeNative.ScheduleTimer(millisecondsDelay, () => t.TrySetCompleted());
            }
            return t;
        }

        public static Task Run(Action action) => Run(action, CancellationToken.None);

        internal static Task RunLongRunning(Action action, CancellationToken cancellationToken)
        {
            if (action == null) throw new ArgumentNullException("action");
            if (cancellationToken.IsCancellationRequested) return FromCanceled(cancellationToken);
            var t = new Task();
            var thread = new Thread(() =>
            {
                Action act = action;
                action = null;
                if (cancellationToken.IsCancellationRequested) { t.TrySetCanceled(); return; }
                int? previousTaskId = s_currentTaskId;
                s_currentTaskId = t.Id;
                try
                {
                    act();
                    act = null;
                    t.TrySetCompleted();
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
            thread.IsBackground = true;
            thread.Start();
            return t;
        }

        internal static Task<TResult> RunLongRunning<TResult>(Func<TResult> function, CancellationToken cancellationToken)
        {
            if (function == null) throw new ArgumentNullException("function");
            if (cancellationToken.IsCancellationRequested) return FromCanceled<TResult>(cancellationToken);
            var t = new Task<TResult>();
            var thread = new Thread(() =>
            {
                Func<TResult> fn = function;
                function = null;
                if (cancellationToken.IsCancellationRequested) { t.TrySetCanceled(); return; }
                int? previousTaskId = s_currentTaskId;
                s_currentTaskId = t.Id;
                try
                {
                    TResult res = fn();
                    fn = null;
                    t.TrySetResult(res);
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
            thread.IsBackground = true;
            thread.Start();
            return t;
        }

        public static Task Run(Action action, CancellationToken cancellationToken)
        {
            if (action == null) throw new ArgumentNullException("action");
            if (cancellationToken.IsCancellationRequested) return FromCanceled(cancellationToken);
            var t = new Task();
            AsyncRuntimeNative.PostWorkWithFlow(() =>
            {
                Action act = action;
                action = null;
                if (cancellationToken.IsCancellationRequested) { t.TrySetCanceled(); return; }
                int? previousTaskId = s_currentTaskId;
                s_currentTaskId = t.Id;
                try
                {
                    act();
                    act = null;
                    t.TrySetCompleted();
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

        public static Task<TResult> Run<TResult>(Func<TResult> function) => Run(function, CancellationToken.None);

        public static Task<TResult> Run<TResult>(Func<TResult> function, CancellationToken cancellationToken)
        {
            if (function == null) throw new ArgumentNullException("function");
            if (cancellationToken.IsCancellationRequested) return FromCanceled<TResult>(cancellationToken);
            var t = new Task<TResult>();
            AsyncRuntimeNative.PostWorkWithFlow(() =>
            {
                Func<TResult> fn = function;
                function = null;
                if (cancellationToken.IsCancellationRequested) { t.TrySetCanceled(); return; }
                int? previousTaskId = s_currentTaskId;
                s_currentTaskId = t.Id;
                try
                {
                    TResult res = fn();
                    fn = null;
                    t.TrySetResult(res);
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

        public static Task Run(Func<Task> function)
        {
            if (function == null) throw new ArgumentNullException("function");
            var t = new Task();
            AsyncRuntimeNative.PostWorkWithFlow(() =>
            {
                Func<Task> fn = function;
                function = null;
                int? previousTaskId = s_currentTaskId;
                s_currentTaskId = t.Id;
                try
                {
                    Task inner = fn();
                    fn = null;
                    if (inner == null) { t.TrySetCompleted(); return; }
                    inner.AddContinuation(() =>
                    {
                        Task done = inner;
                        inner = null;
                        if (done.IsFaulted) t.TrySetException(done.RawException);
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

        public static Task<TResult> Run<TResult>(Func<Task<TResult>> function)
        {
            if (function == null) throw new ArgumentNullException("function");
            var t = new Task<TResult>();
            AsyncRuntimeNative.PostWorkWithFlow(() =>
            {
                Func<Task<TResult>> fn = function;
                function = null;
                int? previousTaskId = s_currentTaskId;
                s_currentTaskId = t.Id;
                try
                {
                    Task<TResult> inner = fn();
                    fn = null;
                    if (inner == null) { t.TrySetResult(default); return; }
                    inner.AddContinuation(() =>
                    {
                        Task<TResult> done = inner;
                        inner = null;
                        if (done.IsFaulted) t.TrySetException(done.RawException);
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

        public static Task WhenAll(params Task[] tasks)
        {
            if (tasks == null) throw new ArgumentNullException("tasks");
            if (tasks.Length == 0) return CompletedTask;
            var combined = new Task();
            int remaining = tasks.Length;
            Exception firstEx = null;
            bool anyCanceled = false;
            var gate = new Lock();

            for (int i = 0; i < tasks.Length; i++)
            {
                Task item = tasks[i];
                if (item == null) throw new ArgumentException("Null task in WhenAll.");
                item.AddContinuation(() =>
                {
                    if (item.IsFaulted)
                    {
                        gate.Enter();
                        if (firstEx == null) firstEx = item.RawException;
                        gate.Exit();
                    }
                    else if (item.IsCanceled)
                    {
                        gate.Enter();
                        anyCanceled = true;
                        gate.Exit();
                    }
                    if (Interlocked.Decrement(ref remaining) == 0)
                    {
                        if (firstEx != null) combined.TrySetException(firstEx);
                        else if (anyCanceled) combined.TrySetCanceled();
                        else combined.TrySetCompleted();
                    }
                });
            }
            return combined;
        }

        public static Task<TResult[]> WhenAll<TResult>(params Task<TResult>[] tasks)
        {
            if (tasks == null) throw new ArgumentNullException("tasks");
            if (tasks.Length == 0) return FromResult(new TResult[0]);
            var combined = new Task<TResult[]>();
            var results = new TResult[tasks.Length];
            int remaining = tasks.Length;
            Exception firstEx = null;
            bool anyCanceled = false;
            var gate = new Lock();

            for (int i = 0; i < tasks.Length; i++)
            {
                int idx = i;
                Task<TResult> item = tasks[idx];
                if (item == null) throw new ArgumentException("Null task in WhenAll.");
                item.AddContinuation(() =>
                {
                    if (item.IsFaulted)
                    {
                        gate.Enter();
                        if (firstEx == null) firstEx = item.RawException;
                        gate.Exit();
                    }
                    else if (item.IsCanceled)
                    {
                        gate.Enter();
                        anyCanceled = true;
                        gate.Exit();
                    }
                    else
                    {
                        results[idx] = item.GetResultCore();
                    }
                    if (Interlocked.Decrement(ref remaining) == 0)
                    {
                        if (firstEx != null) combined.TrySetException(firstEx);
                        else if (anyCanceled) combined.TrySetCanceled();
                        else combined.TrySetResult(results);
                    }
                });
            }
            return combined;
        }

        public static Task WhenAll(IEnumerable<Task> tasks)
        {
            if (tasks == null) throw new ArgumentNullException("tasks");
            var list = new List<Task>();
            foreach (Task t in tasks) list.Add(t);
            return WhenAll(list.ToArray());
        }

        public static Task<TResult[]> WhenAll<TResult>(IEnumerable<Task<TResult>> tasks)
        {
            if (tasks == null) throw new ArgumentNullException("tasks");
            var list = new List<Task<TResult>>();
            foreach (Task<TResult> t in tasks) list.Add(t);
            return WhenAll(list.ToArray());
        }

        public Task ContinueWith(Action<Task> continuationAction)
        {
            if (continuationAction == null) throw new ArgumentNullException("continuationAction");
            var next = new Task();
            AddContinuation(() =>
            {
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
            return next;
        }

        public Task WaitAsync(CancellationToken cancellationToken)
            => WaitAsync(Timeout.InfiniteTimeSpan, cancellationToken);

        public Task WaitAsync(TimeSpan timeout)
            => WaitAsync(timeout, CancellationToken.None);

        public Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
        {
            long totalMs = (long)timeout.TotalMilliseconds;
            if (totalMs < -1 || totalMs > int.MaxValue)
                throw new ArgumentOutOfRangeException("timeout");
            int timeoutMs = (int)totalMs;

            if (IsCompleted) return this;
            if (cancellationToken.IsCancellationRequested) return FromCanceled(cancellationToken);
            if (timeoutMs == 0) return FromException(new TimeoutException());
            if (timeoutMs == -1 && !cancellationToken.CanBeCanceled) return this;

            var tcs = new TaskCompletionSource();
            Task target = this;
            CancellationTokenRegistration ctr = default;

            AddContinuation(() =>
            {
                Task self = Interlocked.Exchange(ref target, null);
                if (self != null)
                {
                    if (self.IsFaulted) tcs.TrySetException(self.RawException ?? self.Exception);
                    else if (self.IsCanceled) tcs.TrySetCanceled();
                    else tcs.TrySetResult();
                }
                ctr.Dispose();
            });

            if (cancellationToken.CanBeCanceled)
            {
                ctr = cancellationToken.Register(() =>
                {
                    Interlocked.Exchange(ref target, null);
                    tcs.TrySetCanceled();
                    ctr.Dispose();
                });
                if (tcs.Task.IsCompleted) ctr.Dispose();
            }

            if (timeoutMs > 0)
            {
                var weakTcs = new WeakReference<TaskCompletionSource>(tcs);
                AsyncRuntimeNative.ScheduleTimer(timeoutMs, () =>
                {
                    Interlocked.Exchange(ref target, null);
                    if (weakTcs.TryGetTarget(out TaskCompletionSource pending))
                        pending.TrySetException(new TimeoutException());
                });
            }

            return tcs.Task;
        }

        public Task ContinueWith(Action<Task> continuationAction, TaskScheduler scheduler)
            => ContinueWith(continuationAction);
        public Task ContinueWith(Action<Task> continuationAction, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
            => ContinueWith(continuationAction);

        public static Task<Task> WhenAny(params Task[] tasks)
        {
            if (tasks == null || tasks.Length == 0) throw new ArgumentException("tasks");
            var winner = new Task<Task>();
            for (int i = 0; i < tasks.Length; i++)
            {
                Task item = tasks[i];
                if (item == null) throw new ArgumentException("Null task in WhenAny.");
                item.AddContinuation(() => winner.TrySetResult(item));
            }
            return winner;
        }

        public static Task<Task<TResult>> WhenAny<TResult>(params Task<TResult>[] tasks)
        {
            if (tasks == null || tasks.Length == 0) throw new ArgumentException("tasks");
            var winner = new Task<Task<TResult>>();
            for (int i = 0; i < tasks.Length; i++)
            {
                Task<TResult> item = tasks[i];
                if (item == null) throw new ArgumentException("Null task in WhenAny.");
                item.AddContinuation(() => winner.TrySetResult(item));
            }
            return winner;
        }
    }

    /// <summary>表示可返回值的异步操作（对齐 .NET 11 System.Threading.Tasks.Task&lt;TResult&gt;）。</summary>
    public partial class Task<TResult> : Task
    {
        private TResult _result;
        private Func<TResult> _scheduledFunc;
        private Func<object, TResult> _scheduledStateFunc;

        internal Task() : base() { }

        internal Task(Func<TResult> function, Func<object, TResult> stateFunction, object state, CancellationToken cancellationToken, TaskCreationOptions creationOptions)
            : base(null, null, state, cancellationToken, creationOptions, isCreated: true)
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                _scheduledFunc = function;
                _scheduledStateFunc = stateFunction;
            }
        }

        internal override bool HasScheduledWork => _scheduledFunc != null || _scheduledStateFunc != null;

        internal override void ClearScheduledWork()
        {
            _scheduledFunc = null;
            _scheduledStateFunc = null;
        }

        internal override void ExecuteScheduledWork()
        {
            Func<TResult> fn = _scheduledFunc;
            Func<object, TResult> stateFn = _scheduledStateFunc;
            object state = _asyncState;
            CancellationToken ct = _creationToken;
            _scheduledFunc = null;
            _scheduledStateFunc = null;

            if (ct.IsCancellationRequested)
            {
                TrySetCanceled();
                return;
            }
            int? previousTaskId = s_currentTaskId;
            s_currentTaskId = Id;
            try
            {
                TResult res = fn != null ? fn() : stateFn(state);
                TrySetResult(res);
            }
            catch (Exception ex)
            {
                TrySetException(ex);
            }
            finally
            {
                s_currentTaskId = previousTaskId;
            }
        }

        public TResult Result
        {
            get
            {
                Wait();
                return _result;
            }
        }

        internal TResult GetResultCore()
        {
            ThrowIfExceptional();
            return _result;
        }

        internal bool TrySetResult(TResult result)
        {
            _result = result;
            return TrySetCompleted();
        }

        public new TaskAwaiter<TResult> GetAwaiter() => new TaskAwaiter<TResult>(this);
        public new ConfiguredTaskAwaitable<TResult> ConfigureAwait(bool continueOnCapturedContext)
            => new ConfiguredTaskAwaitable<TResult>(this, continueOnCapturedContext ? ConfigureAwaitOptions.ContinueOnCapturedContext : ConfigureAwaitOptions.None);
        public new Task<TResult> WaitAsync(CancellationToken cancellationToken)
            => WaitAsync(Timeout.InfiniteTimeSpan, cancellationToken);
        public Task ContinueWith(Action<Task<TResult>> continuationAction)
        {
            if (continuationAction == null) throw new ArgumentNullException("continuationAction");
            var next = new Task();
            AddContinuation(() =>
            {
                try { continuationAction(this); next.TrySetCompleted(); }
                catch (Exception ex) { next.TrySetException(ex); }
            });
            return next;
        }
        public Task ContinueWith(Action<Task<TResult>> continuationAction, TaskScheduler scheduler) => ContinueWith(continuationAction);
        public Task ContinueWith(Action<Task<TResult>> continuationAction, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler) => ContinueWith(continuationAction);
    }

    public partial class TaskCompletionSource
    {
        private readonly Task _task = new Task();
        public TaskCompletionSource() { }
        public TaskCompletionSource(TaskCreationOptions creationOptions) { }
        public Task Task => _task;
        public bool TrySetResult() => _task.TrySetCompleted();
        public void SetResult() { if (!TrySetResult()) throw new InvalidOperationException("Task already completed."); }
        public bool TrySetException(Exception exception) => _task.TrySetException(exception);
        public void SetException(Exception exception) { if (!TrySetException(exception)) throw new InvalidOperationException("Task already completed."); }
        public bool TrySetCanceled() => _task.TrySetCanceled();
        public void SetCanceled() { if (!TrySetCanceled()) throw new InvalidOperationException("Task already completed."); }
    }

    public partial class TaskCompletionSource<TResult>
    {
        private readonly Task<TResult> _task = new Task<TResult>();
        public TaskCompletionSource() { }
        public TaskCompletionSource(TaskCreationOptions creationOptions) { }
        public Task<TResult> Task => _task;
        public bool TrySetResult(TResult result) => _task.TrySetResult(result);
        public void SetResult(TResult result) { if (!TrySetResult(result)) throw new InvalidOperationException("Task already completed."); }
        public bool TrySetException(Exception exception) => _task.TrySetException(exception);
        public void SetException(Exception exception) { if (!TrySetException(exception)) throw new InvalidOperationException("Task already completed."); }
        public bool TrySetCanceled() => _task.TrySetCanceled();
        public void SetCanceled() { if (!TrySetCanceled()) throw new InvalidOperationException("Task already completed."); }
    }

    /// <summary>
    /// 结构化并发作用域（方案 F ARC 安全护栏）：
    /// 在 using 块内追踪所有派生子任务，离开作用域时确定性取消并等待全部子任务结束，杜绝孤儿任务 ARC 泄漏。
    /// </summary>
    public sealed class TaskScope : IDisposable
    {
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private readonly List<Task> _tasks = new List<Task>();
        private bool _disposed;

        public CancellationToken Token => _cts.Token;

        public Task Run(Action<CancellationToken> action)
        {
            if (action == null) throw new ArgumentNullException("action");
            CancellationToken tok = _cts.Token;
            Task t = Task.Run(() => action(tok), tok);
            _tasks.Add(t);
            return t;
        }

        public Task Track(Task task)
        {
            if (task != null) _tasks.Add(task);
            return task;
        }

        public void Cancel() => _cts.Cancel();

        public void WaitAll()
        {
            for (int i = 0; i < _tasks.Count; i++)
            {
                try { _tasks[i].Wait(); } catch { }
            }
            _tasks.Clear();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _cts.Cancel();
            WaitAll();
            _cts.Dispose();
        }
    }
}
