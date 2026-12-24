#nullable enable
using System.Collections.Generic;

namespace System.Threading.Tasks
{
    public partial class TaskFactory
    {
        private CancellationToken _cancellationToken;
        private TaskCreationOptions _creationOptions;
        private TaskContinuationOptions _continuationOptions;
        private TaskScheduler _scheduler;

        public TaskFactory()
            : this(CancellationToken.None, TaskCreationOptions.None, TaskContinuationOptions.None, TaskScheduler.Current)
        {
        }

        public TaskFactory(CancellationToken cancellationToken)
            : this(cancellationToken, TaskCreationOptions.None, TaskContinuationOptions.None, TaskScheduler.Current)
        {
        }

        public TaskFactory(TaskScheduler scheduler)
            : this(CancellationToken.None, TaskCreationOptions.None, TaskContinuationOptions.None, scheduler ?? throw new ArgumentNullException(nameof(scheduler)))
        {
        }

        public TaskFactory(TaskCreationOptions creationOptions, TaskContinuationOptions continuationOptions)
            : this(CancellationToken.None, creationOptions, continuationOptions, TaskScheduler.Current)
        {
        }

        public TaskFactory(
            CancellationToken cancellationToken,
            TaskCreationOptions creationOptions,
            TaskContinuationOptions continuationOptions,
            TaskScheduler? scheduler)
        {
            CheckCreationOptions(creationOptions);
            CheckContinuationOptions(continuationOptions);

            _cancellationToken = cancellationToken;
            _creationOptions = creationOptions;
            _continuationOptions = continuationOptions;
            _scheduler = scheduler ?? TaskScheduler.Current;
        }

        public CancellationToken CancellationToken => _cancellationToken;
        public TaskCreationOptions CreationOptions => _creationOptions;
        public TaskContinuationOptions ContinuationOptions => _continuationOptions;
        public TaskScheduler Scheduler => _scheduler;

        private static void CheckCreationOptions(TaskCreationOptions creationOptions)
        {
            const TaskCreationOptions validMask =
                TaskCreationOptions.PreferFairness |
                TaskCreationOptions.LongRunning |
                TaskCreationOptions.AttachedToParent |
                TaskCreationOptions.DenyChildAttach |
                TaskCreationOptions.HideScheduler |
                TaskCreationOptions.RunContinuationsAsynchronously;

            if ((creationOptions & ~validMask) != 0)
                throw new ArgumentOutOfRangeException(nameof(creationOptions));
        }

        private static void CheckContinuationOptions(TaskContinuationOptions continuationOptions)
        {
            const TaskContinuationOptions validMask =
                TaskContinuationOptions.PreferFairness |
                TaskContinuationOptions.LongRunning |
                TaskContinuationOptions.AttachedToParent |
                TaskContinuationOptions.DenyChildAttach |
                TaskContinuationOptions.HideScheduler |
                TaskContinuationOptions.LazyCancellation |
                TaskContinuationOptions.RunContinuationsAsynchronously |
                TaskContinuationOptions.NotOnRanToCompletion |
                TaskContinuationOptions.NotOnFaulted |
                TaskContinuationOptions.NotOnCanceled;

            if ((continuationOptions & ~validMask) != 0)
                throw new ArgumentOutOfRangeException(nameof(continuationOptions));
        }

        private static void CheckMultiTaskContinuationTasks(Task[] tasks)
        {
            if (tasks == null)
                throw new ArgumentNullException(nameof(tasks));
            if (tasks.Length == 0)
                throw new ArgumentException("Tasks array must not be empty.", nameof(tasks));
            for (int i = 0; i < tasks.Length; i++)
            {
                if (tasks[i] == null)
                    throw new ArgumentException("Tasks array cannot contain null elements.", nameof(tasks));
            }
        }

        private static void CheckMultiTaskContinuationTasks<TAntecedentResult>(Task<TAntecedentResult>[] tasks)
        {
            if (tasks == null)
                throw new ArgumentNullException(nameof(tasks));
            if (tasks.Length == 0)
                throw new ArgumentException("Tasks array must not be empty.", nameof(tasks));
            for (int i = 0; i < tasks.Length; i++)
            {
                if (tasks[i] == null)
                    throw new ArgumentException("Tasks array cannot contain null elements.", nameof(tasks));
            }
        }

        private TaskScheduler EffectiveScheduler(TaskScheduler? scheduler) => scheduler ?? _scheduler;

        // --- StartNew (Action) ---

        public Task StartNew(Action action)
            => StartNew(action, _cancellationToken, _creationOptions, _scheduler);

        public Task StartNew(Action action, CancellationToken cancellationToken)
            => StartNew(action, cancellationToken, _creationOptions, _scheduler);

        public Task StartNew(Action action, TaskCreationOptions creationOptions)
            => StartNew(action, _cancellationToken, creationOptions, _scheduler);

        public Task StartNew(Action action, CancellationToken cancellationToken, TaskCreationOptions creationOptions, TaskScheduler scheduler)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (scheduler == null) throw new ArgumentNullException(nameof(scheduler));
            CheckCreationOptions(creationOptions);

            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled(cancellationToken);

            if ((creationOptions & TaskCreationOptions.LongRunning) != 0)
                return Task.RunLongRunning(action, cancellationToken);
            return Task.Run(action, cancellationToken);
        }

        // --- StartNew (Action<object?>) ---

        public Task StartNew(Action<object?> action, object? state)
            => StartNew(action, state, _cancellationToken, _creationOptions, _scheduler);

        public Task StartNew(Action<object?> action, object? state, CancellationToken cancellationToken)
            => StartNew(action, state, cancellationToken, _creationOptions, _scheduler);

        public Task StartNew(Action<object?> action, object? state, TaskCreationOptions creationOptions)
            => StartNew(action, state, _cancellationToken, creationOptions, _scheduler);

        public Task StartNew(Action<object?> action, object? state, CancellationToken cancellationToken, TaskCreationOptions creationOptions, TaskScheduler scheduler)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (scheduler == null) throw new ArgumentNullException(nameof(scheduler));
            CheckCreationOptions(creationOptions);

            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled(cancellationToken);

            if ((creationOptions & TaskCreationOptions.LongRunning) != 0)
                return Task.RunLongRunning(() => action(state), cancellationToken);
            return Task.Run(() => action(state), cancellationToken);
        }

        // --- StartNew (Func<TResult>) ---

        public Task<TResult> StartNew<TResult>(Func<TResult> function)
            => StartNew(function, _cancellationToken, _creationOptions, _scheduler);

        public Task<TResult> StartNew<TResult>(Func<TResult> function, CancellationToken cancellationToken)
            => StartNew(function, cancellationToken, _creationOptions, _scheduler);

        public Task<TResult> StartNew<TResult>(Func<TResult> function, TaskCreationOptions creationOptions)
            => StartNew(function, _cancellationToken, creationOptions, _scheduler);

        public Task<TResult> StartNew<TResult>(Func<TResult> function, CancellationToken cancellationToken, TaskCreationOptions creationOptions, TaskScheduler scheduler)
        {
            if (function == null) throw new ArgumentNullException(nameof(function));
            if (scheduler == null) throw new ArgumentNullException(nameof(scheduler));
            CheckCreationOptions(creationOptions);

            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled<TResult>(cancellationToken);

            if ((creationOptions & TaskCreationOptions.LongRunning) != 0)
                return Task.RunLongRunning(function, cancellationToken);
            return Task.Run(function, cancellationToken);
        }

        // --- StartNew (Func<object?, TResult>) ---

        public Task<TResult> StartNew<TResult>(Func<object?, TResult> function, object? state)
            => StartNew(function, state, _cancellationToken, _creationOptions, _scheduler);

        public Task<TResult> StartNew<TResult>(Func<object?, TResult> function, object? state, CancellationToken cancellationToken)
            => StartNew(function, state, cancellationToken, _creationOptions, _scheduler);

        public Task<TResult> StartNew<TResult>(Func<object?, TResult> function, object? state, TaskCreationOptions creationOptions)
            => StartNew(function, state, _cancellationToken, creationOptions, _scheduler);

        public Task<TResult> StartNew<TResult>(Func<object?, TResult> function, object? state, CancellationToken cancellationToken, TaskCreationOptions creationOptions, TaskScheduler scheduler)
        {
            if (function == null) throw new ArgumentNullException(nameof(function));
            if (scheduler == null) throw new ArgumentNullException(nameof(scheduler));
            CheckCreationOptions(creationOptions);

            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled<TResult>(cancellationToken);

            if ((creationOptions & TaskCreationOptions.LongRunning) != 0)
                return Task.RunLongRunning(() => function(state), cancellationToken);
            return Task.Run(() => function(state), cancellationToken);
        }

        // --- ContinueWhenAll (Task[]) ---

        public Task ContinueWhenAll(Task[] tasks, Action<Task[]> continuationAction)
            => ContinueWhenAll(tasks, continuationAction, CancellationToken.None, _continuationOptions, _scheduler);

        public Task ContinueWhenAll(Task[] tasks, Action<Task[]> continuationAction, CancellationToken cancellationToken)
            => ContinueWhenAll(tasks, continuationAction, cancellationToken, _continuationOptions, _scheduler);

        public Task ContinueWhenAll(Task[] tasks, Action<Task[]> continuationAction, TaskContinuationOptions continuationOptions)
            => ContinueWhenAll(tasks, continuationAction, CancellationToken.None, continuationOptions, _scheduler);

        public Task ContinueWhenAll(Task[] tasks, Action<Task[]> continuationAction, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
        {
            CheckMultiTaskContinuationTasks(tasks);
            if (continuationAction == null) throw new ArgumentNullException(nameof(continuationAction));
            if (scheduler == null) throw new ArgumentNullException(nameof(scheduler));
            CheckContinuationOptions(continuationOptions);

            return Task.WhenAll(tasks).ContinueWith(_ => continuationAction(tasks), cancellationToken, continuationOptions, scheduler);
        }

        public Task<TResult> ContinueWhenAll<TResult>(Task[] tasks, Func<Task[], TResult> continuationFunction)
            => ContinueWhenAll(tasks, continuationFunction, CancellationToken.None, _continuationOptions, _scheduler);

        public Task<TResult> ContinueWhenAll<TResult>(Task[] tasks, Func<Task[], TResult> continuationFunction, CancellationToken cancellationToken)
            => ContinueWhenAll(tasks, continuationFunction, cancellationToken, _continuationOptions, _scheduler);

        public Task<TResult> ContinueWhenAll<TResult>(Task[] tasks, Func<Task[], TResult> continuationFunction, TaskContinuationOptions continuationOptions)
            => ContinueWhenAll(tasks, continuationFunction, CancellationToken.None, continuationOptions, _scheduler);

        public Task<TResult> ContinueWhenAll<TResult>(Task[] tasks, Func<Task[], TResult> continuationFunction, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
        {
            CheckMultiTaskContinuationTasks(tasks);
            if (continuationFunction == null) throw new ArgumentNullException(nameof(continuationFunction));
            if (scheduler == null) throw new ArgumentNullException(nameof(scheduler));
            CheckContinuationOptions(continuationOptions);

            var tcs = new TaskCompletionSource<TResult>();
            Task.WhenAll(tasks).ContinueWith(t =>
            {
                if (t.IsCanceled) tcs.TrySetCanceled();
                else if (t.IsFaulted && t.Exception != null) tcs.TrySetException(t.Exception);
                else { try { tcs.TrySetResult(continuationFunction(tasks)); } catch (Exception ex) { tcs.TrySetException(ex); } }
            }, cancellationToken, continuationOptions, scheduler);
            return tcs.Task;
        }

        // --- ContinueWhenAll (Task<TAntecedentResult>[]) ---

        public Task ContinueWhenAll<TAntecedentResult>(Task<TAntecedentResult>[] tasks, Action<Task<TAntecedentResult>[]> continuationAction)
            => ContinueWhenAll(tasks, continuationAction, CancellationToken.None, _continuationOptions, _scheduler);

        public Task ContinueWhenAll<TAntecedentResult>(Task<TAntecedentResult>[] tasks, Action<Task<TAntecedentResult>[]> continuationAction, CancellationToken cancellationToken)
            => ContinueWhenAll(tasks, continuationAction, cancellationToken, _continuationOptions, _scheduler);

        public Task ContinueWhenAll<TAntecedentResult>(Task<TAntecedentResult>[] tasks, Action<Task<TAntecedentResult>[]> continuationAction, TaskContinuationOptions continuationOptions)
            => ContinueWhenAll(tasks, continuationAction, CancellationToken.None, continuationOptions, _scheduler);

        public Task ContinueWhenAll<TAntecedentResult>(Task<TAntecedentResult>[] tasks, Action<Task<TAntecedentResult>[]> continuationAction, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
        {
            CheckMultiTaskContinuationTasks(tasks);
            if (continuationAction == null) throw new ArgumentNullException(nameof(continuationAction));
            if (scheduler == null) throw new ArgumentNullException(nameof(scheduler));
            CheckContinuationOptions(continuationOptions);

            return Task.WhenAll(tasks).ContinueWith(_ => continuationAction(tasks), cancellationToken, continuationOptions, scheduler);
        }

        public Task<TResult> ContinueWhenAll<TAntecedentResult, TResult>(Task<TAntecedentResult>[] tasks, Func<Task<TAntecedentResult>[], TResult> continuationFunction)
            => ContinueWhenAll(tasks, continuationFunction, CancellationToken.None, _continuationOptions, _scheduler);

        public Task<TResult> ContinueWhenAll<TAntecedentResult, TResult>(Task<TAntecedentResult>[] tasks, Func<Task<TAntecedentResult>[], TResult> continuationFunction, CancellationToken cancellationToken)
            => ContinueWhenAll(tasks, continuationFunction, cancellationToken, _continuationOptions, _scheduler);

        public Task<TResult> ContinueWhenAll<TAntecedentResult, TResult>(Task<TAntecedentResult>[] tasks, Func<Task<TAntecedentResult>[], TResult> continuationFunction, TaskContinuationOptions continuationOptions)
            => ContinueWhenAll(tasks, continuationFunction, CancellationToken.None, continuationOptions, _scheduler);

        public Task<TResult> ContinueWhenAll<TAntecedentResult, TResult>(Task<TAntecedentResult>[] tasks, Func<Task<TAntecedentResult>[], TResult> continuationFunction, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
        {
            CheckMultiTaskContinuationTasks(tasks);
            if (continuationFunction == null) throw new ArgumentNullException(nameof(continuationFunction));
            if (scheduler == null) throw new ArgumentNullException(nameof(scheduler));
            CheckContinuationOptions(continuationOptions);

            var tcs = new TaskCompletionSource<TResult>();
            Task.WhenAll(tasks).ContinueWith(t =>
            {
                if (t.IsCanceled) tcs.TrySetCanceled();
                else if (t.IsFaulted && t.Exception != null) tcs.TrySetException(t.Exception);
                else { try { tcs.TrySetResult(continuationFunction(tasks)); } catch (Exception ex) { tcs.TrySetException(ex); } }
            }, cancellationToken, continuationOptions, scheduler);
            return tcs.Task;
        }

        // --- ContinueWhenAny (Task[]) ---

        public Task ContinueWhenAny(Task[] tasks, Action<Task> continuationAction)
            => ContinueWhenAny(tasks, continuationAction, CancellationToken.None, _continuationOptions, _scheduler);

        public Task ContinueWhenAny(Task[] tasks, Action<Task> continuationAction, CancellationToken cancellationToken)
            => ContinueWhenAny(tasks, continuationAction, cancellationToken, _continuationOptions, _scheduler);

        public Task ContinueWhenAny(Task[] tasks, Action<Task> continuationAction, TaskContinuationOptions continuationOptions)
            => ContinueWhenAny(tasks, continuationAction, CancellationToken.None, continuationOptions, _scheduler);

        public Task ContinueWhenAny(Task[] tasks, Action<Task> continuationAction, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
        {
            CheckMultiTaskContinuationTasks(tasks);
            if (continuationAction == null) throw new ArgumentNullException(nameof(continuationAction));
            if (scheduler == null) throw new ArgumentNullException(nameof(scheduler));
            CheckContinuationOptions(continuationOptions);

            return Task.WhenAny(tasks).ContinueWith(completed => continuationAction(completed.Result), cancellationToken, continuationOptions, scheduler);
        }

        public Task<TResult> ContinueWhenAny<TResult>(Task[] tasks, Func<Task, TResult> continuationFunction)
            => ContinueWhenAny(tasks, continuationFunction, CancellationToken.None, _continuationOptions, _scheduler);

        public Task<TResult> ContinueWhenAny<TResult>(Task[] tasks, Func<Task, TResult> continuationFunction, CancellationToken cancellationToken)
            => ContinueWhenAny(tasks, continuationFunction, cancellationToken, _continuationOptions, _scheduler);

        public Task<TResult> ContinueWhenAny<TResult>(Task[] tasks, Func<Task, TResult> continuationFunction, TaskContinuationOptions continuationOptions)
            => ContinueWhenAny(tasks, continuationFunction, CancellationToken.None, continuationOptions, _scheduler);

        public Task<TResult> ContinueWhenAny<TResult>(Task[] tasks, Func<Task, TResult> continuationFunction, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
        {
            CheckMultiTaskContinuationTasks(tasks);
            if (continuationFunction == null) throw new ArgumentNullException(nameof(continuationFunction));
            if (scheduler == null) throw new ArgumentNullException(nameof(scheduler));
            CheckContinuationOptions(continuationOptions);

            var tcs = new TaskCompletionSource<TResult>();
            Task.WhenAny(tasks).ContinueWith(completed =>
            {
                try { tcs.TrySetResult(continuationFunction(completed.Result)); }
                catch (Exception ex) { tcs.TrySetException(ex); }
            }, cancellationToken, continuationOptions, scheduler);
            return tcs.Task;
        }

        // --- ContinueWhenAny (Task<TAntecedentResult>[]) ---

        public Task ContinueWhenAny<TAntecedentResult>(Task<TAntecedentResult>[] tasks, Action<Task<TAntecedentResult>> continuationAction)
            => ContinueWhenAny(tasks, continuationAction, CancellationToken.None, _continuationOptions, _scheduler);

        public Task ContinueWhenAny<TAntecedentResult>(Task<TAntecedentResult>[] tasks, Action<Task<TAntecedentResult>> continuationAction, CancellationToken cancellationToken)
            => ContinueWhenAny(tasks, continuationAction, cancellationToken, _continuationOptions, _scheduler);

        public Task ContinueWhenAny<TAntecedentResult>(Task<TAntecedentResult>[] tasks, Action<Task<TAntecedentResult>> continuationAction, TaskContinuationOptions continuationOptions)
            => ContinueWhenAny(tasks, continuationAction, CancellationToken.None, continuationOptions, _scheduler);

        public Task ContinueWhenAny<TAntecedentResult>(Task<TAntecedentResult>[] tasks, Action<Task<TAntecedentResult>> continuationAction, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
        {
            CheckMultiTaskContinuationTasks(tasks);
            if (continuationAction == null) throw new ArgumentNullException(nameof(continuationAction));
            if (scheduler == null) throw new ArgumentNullException(nameof(scheduler));
            CheckContinuationOptions(continuationOptions);

            return Task.WhenAny(tasks).ContinueWith(completed => continuationAction(completed.Result), cancellationToken, continuationOptions, scheduler);
        }

        public Task<TResult> ContinueWhenAny<TAntecedentResult, TResult>(Task<TAntecedentResult>[] tasks, Func<Task<TAntecedentResult>, TResult> continuationFunction)
            => ContinueWhenAny(tasks, continuationFunction, CancellationToken.None, _continuationOptions, _scheduler);

        public Task<TResult> ContinueWhenAny<TAntecedentResult, TResult>(Task<TAntecedentResult>[] tasks, Func<Task<TAntecedentResult>, TResult> continuationFunction, CancellationToken cancellationToken)
            => ContinueWhenAny(tasks, continuationFunction, cancellationToken, _continuationOptions, _scheduler);

        public Task<TResult> ContinueWhenAny<TAntecedentResult, TResult>(Task<TAntecedentResult>[] tasks, Func<Task<TAntecedentResult>, TResult> continuationFunction, TaskContinuationOptions continuationOptions)
            => ContinueWhenAny(tasks, continuationFunction, CancellationToken.None, continuationOptions, _scheduler);

        public Task<TResult> ContinueWhenAny<TAntecedentResult, TResult>(Task<TAntecedentResult>[] tasks, Func<Task<TAntecedentResult>, TResult> continuationFunction, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
        {
            CheckMultiTaskContinuationTasks(tasks);
            if (continuationFunction == null) throw new ArgumentNullException(nameof(continuationFunction));
            if (scheduler == null) throw new ArgumentNullException(nameof(scheduler));
            CheckContinuationOptions(continuationOptions);

            var tcs = new TaskCompletionSource<TResult>();
            Task.WhenAny(tasks).ContinueWith(completed =>
            {
                try { tcs.TrySetResult(continuationFunction(completed.Result)); }
                catch (Exception ex) { tcs.TrySetException(ex); }
            }, cancellationToken, continuationOptions, scheduler);
            return tcs.Task;
        }

        // --- FromAsync (APM interop) ---

        public Task FromAsync(IAsyncResult asyncResult, Action<IAsyncResult> endMethod)
            => FromAsync(asyncResult, endMethod, _creationOptions, _scheduler);

        public Task FromAsync(IAsyncResult asyncResult, Action<IAsyncResult> endMethod, TaskCreationOptions creationOptions)
            => FromAsync(asyncResult, endMethod, creationOptions, _scheduler);

        public Task FromAsync(IAsyncResult asyncResult, Action<IAsyncResult> endMethod, TaskCreationOptions creationOptions, TaskScheduler scheduler)
        {
            if (asyncResult == null) throw new ArgumentNullException(nameof(asyncResult));
            if (endMethod == null) throw new ArgumentNullException(nameof(endMethod));
            if (scheduler == null) throw new ArgumentNullException(nameof(scheduler));
            CheckCreationOptions(creationOptions);

            var tcs = new TaskCompletionSource<object?>();
            Action<IAsyncResult> complete = ar =>
            {
                try
                {
                    endMethod(ar);
                    tcs.TrySetResult(null);
                }
                catch (Exception ex)
                {
                    tcs.TrySetException(ex);
                }
            };

            if (asyncResult.IsCompleted)
                complete(asyncResult);
            else
                Task.Run(() =>
                {
                    asyncResult.AsyncWaitHandle.WaitOne();
                    complete(asyncResult);
                });

            return tcs.Task;
        }

        public Task FromAsync(Func<AsyncCallback?, object?, IAsyncResult> beginMethod, Action<IAsyncResult> endMethod, object? state)
            => FromAsync(beginMethod, endMethod, state, _creationOptions);

        public Task FromAsync(Func<AsyncCallback?, object?, IAsyncResult> beginMethod, Action<IAsyncResult> endMethod, object? state, TaskCreationOptions creationOptions)
        {
            if (beginMethod == null) throw new ArgumentNullException(nameof(beginMethod));
            if (endMethod == null) throw new ArgumentNullException(nameof(endMethod));
            CheckCreationOptions(creationOptions);

            var tcs = new TaskCompletionSource<object?>();
            try
            {
                IAsyncResult ar = beginMethod(callbackResult =>
                {
                    try
                    {
                        endMethod(callbackResult);
                        tcs.TrySetResult(null);
                    }
                    catch (Exception ex)
                    {
                        tcs.TrySetException(ex);
                    }
                }, state);

                if (ar.CompletedSynchronously)
                {
                    endMethod(ar);
                    tcs.TrySetResult(null);
                }
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }

            return tcs.Task;
        }

        public Task<TResult> FromAsync<TResult>(IAsyncResult asyncResult, Func<IAsyncResult, TResult> endMethod)
            => FromAsync(asyncResult, endMethod, _creationOptions, _scheduler);

        public Task<TResult> FromAsync<TResult>(IAsyncResult asyncResult, Func<IAsyncResult, TResult> endMethod, TaskCreationOptions creationOptions)
            => FromAsync(asyncResult, endMethod, creationOptions, _scheduler);

        public Task<TResult> FromAsync<TResult>(IAsyncResult asyncResult, Func<IAsyncResult, TResult> endMethod, TaskCreationOptions creationOptions, TaskScheduler scheduler)
        {
            if (asyncResult == null) throw new ArgumentNullException(nameof(asyncResult));
            if (endMethod == null) throw new ArgumentNullException(nameof(endMethod));
            if (scheduler == null) throw new ArgumentNullException(nameof(scheduler));
            CheckCreationOptions(creationOptions);

            var tcs = new TaskCompletionSource<TResult>();
            Action<IAsyncResult> complete = ar =>
            {
                try
                {
                    tcs.TrySetResult(endMethod(ar));
                }
                catch (Exception ex)
                {
                    tcs.TrySetException(ex);
                }
            };

            if (asyncResult.IsCompleted)
                complete(asyncResult);
            else
                Task.Run(() =>
                {
                    asyncResult.AsyncWaitHandle.WaitOne();
                    complete(asyncResult);
                });

            return tcs.Task;
        }

        public Task<TResult> FromAsync<TResult>(Func<AsyncCallback?, object?, IAsyncResult> beginMethod, Func<IAsyncResult, TResult> endMethod, object? state)
            => FromAsync(beginMethod, endMethod, state, _creationOptions);

        public Task<TResult> FromAsync<TResult>(Func<AsyncCallback?, object?, IAsyncResult> beginMethod, Func<IAsyncResult, TResult> endMethod, object? state, TaskCreationOptions creationOptions)
        {
            if (beginMethod == null) throw new ArgumentNullException(nameof(beginMethod));
            if (endMethod == null) throw new ArgumentNullException(nameof(endMethod));
            CheckCreationOptions(creationOptions);

            var tcs = new TaskCompletionSource<TResult>();
            try
            {
                IAsyncResult ar = beginMethod(callbackResult =>
                {
                    try
                    {
                        tcs.TrySetResult(endMethod(callbackResult));
                    }
                    catch (Exception ex)
                    {
                        tcs.TrySetException(ex);
                    }
                }, state);

                if (ar.CompletedSynchronously)
                    tcs.TrySetResult(endMethod(ar));
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }

            return tcs.Task;
        }

        public Task<TResult> FromAsync<TArg1, TResult>(Func<TArg1, AsyncCallback?, object?, IAsyncResult> beginMethod, Func<IAsyncResult, TResult> endMethod, TArg1 arg1, object? state)
            => FromAsync(beginMethod, endMethod, arg1, state, _creationOptions);

        public Task<TResult> FromAsync<TArg1, TResult>(Func<TArg1, AsyncCallback?, object?, IAsyncResult> beginMethod, Func<IAsyncResult, TResult> endMethod, TArg1 arg1, object? state, TaskCreationOptions creationOptions)
        {
            if (beginMethod == null) throw new ArgumentNullException(nameof(beginMethod));
            if (endMethod == null) throw new ArgumentNullException(nameof(endMethod));
            CheckCreationOptions(creationOptions);

            var tcs = new TaskCompletionSource<TResult>();
            try
            {
                IAsyncResult ar = beginMethod(arg1, callbackResult =>
                {
                    try
                    {
                        tcs.TrySetResult(endMethod(callbackResult));
                    }
                    catch (Exception ex)
                    {
                        tcs.TrySetException(ex);
                    }
                }, state);

                if (ar.CompletedSynchronously)
                    tcs.TrySetResult(endMethod(ar));
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }

            return tcs.Task;
        }

        public Task<TResult> FromAsync<TArg1, TArg2, TResult>(Func<TArg1, TArg2, AsyncCallback?, object?, IAsyncResult> beginMethod, Func<IAsyncResult, TResult> endMethod, TArg1 arg1, TArg2 arg2, object? state)
            => FromAsync(beginMethod, endMethod, arg1, arg2, state, _creationOptions);

        public Task<TResult> FromAsync<TArg1, TArg2, TResult>(Func<TArg1, TArg2, AsyncCallback?, object?, IAsyncResult> beginMethod, Func<IAsyncResult, TResult> endMethod, TArg1 arg1, TArg2 arg2, object? state, TaskCreationOptions creationOptions)
        {
            if (beginMethod == null) throw new ArgumentNullException(nameof(beginMethod));
            if (endMethod == null) throw new ArgumentNullException(nameof(endMethod));
            CheckCreationOptions(creationOptions);

            var tcs = new TaskCompletionSource<TResult>();
            try
            {
                IAsyncResult ar = beginMethod(arg1, arg2, callbackResult =>
                {
                    try
                    {
                        tcs.TrySetResult(endMethod(callbackResult));
                    }
                    catch (Exception ex)
                    {
                        tcs.TrySetException(ex);
                    }
                }, state);

                if (ar.CompletedSynchronously)
                    tcs.TrySetResult(endMethod(ar));
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }

            return tcs.Task;
        }

        public Task<TResult> FromAsync<TArg1, TArg2, TArg3, TResult>(Func<TArg1, TArg2, TArg3, AsyncCallback?, object?, IAsyncResult> beginMethod, Func<IAsyncResult, TResult> endMethod, TArg1 arg1, TArg2 arg2, TArg3 arg3, object? state)
            => FromAsync(beginMethod, endMethod, arg1, arg2, arg3, state, _creationOptions);

        public Task<TResult> FromAsync<TArg1, TArg2, TArg3, TResult>(Func<TArg1, TArg2, TArg3, AsyncCallback?, object?, IAsyncResult> beginMethod, Func<IAsyncResult, TResult> endMethod, TArg1 arg1, TArg2 arg2, TArg3 arg3, object? state, TaskCreationOptions creationOptions)
        {
            if (beginMethod == null) throw new ArgumentNullException(nameof(beginMethod));
            if (endMethod == null) throw new ArgumentNullException(nameof(endMethod));
            CheckCreationOptions(creationOptions);

            var tcs = new TaskCompletionSource<TResult>();
            try
            {
                IAsyncResult ar = beginMethod(arg1, arg2, arg3, callbackResult =>
                {
                    try
                    {
                        tcs.TrySetResult(endMethod(callbackResult));
                    }
                    catch (Exception ex)
                    {
                        tcs.TrySetException(ex);
                    }
                }, state);

                if (ar.CompletedSynchronously)
                    tcs.TrySetResult(endMethod(ar));
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }

            return tcs.Task;
        }
    }

    public partial class TaskFactory<TResult>
    {
        private readonly TaskFactory _factory;

        public TaskFactory()
            => _factory = new TaskFactory();

        public TaskFactory(CancellationToken cancellationToken)
            => _factory = new TaskFactory(cancellationToken);

        public TaskFactory(TaskScheduler scheduler)
            => _factory = new TaskFactory(scheduler);

        public TaskFactory(TaskCreationOptions creationOptions, TaskContinuationOptions continuationOptions)
            => _factory = new TaskFactory(creationOptions, continuationOptions);

        public TaskFactory(
            CancellationToken cancellationToken,
            TaskCreationOptions creationOptions,
            TaskContinuationOptions continuationOptions,
            TaskScheduler? scheduler)
            => _factory = new TaskFactory(cancellationToken, creationOptions, continuationOptions, scheduler);

        public CancellationToken CancellationToken => _factory.CancellationToken;
        public TaskCreationOptions CreationOptions => _factory.CreationOptions;
        public TaskContinuationOptions ContinuationOptions => _factory.ContinuationOptions;
        public TaskScheduler Scheduler => _factory.Scheduler;

        // --- StartNew ---

        public Task<TResult> StartNew(Func<TResult> function)
            => _factory.StartNew(function);

        public Task<TResult> StartNew(Func<TResult> function, CancellationToken cancellationToken)
            => _factory.StartNew(function, cancellationToken);

        public Task<TResult> StartNew(Func<TResult> function, TaskCreationOptions creationOptions)
            => _factory.StartNew(function, creationOptions);

        public Task<TResult> StartNew(Func<TResult> function, CancellationToken cancellationToken, TaskCreationOptions creationOptions, TaskScheduler scheduler)
            => _factory.StartNew(function, cancellationToken, creationOptions, scheduler);

        public Task<TResult> StartNew(Func<object?, TResult> function, object? state)
            => _factory.StartNew(function, state);

        public Task<TResult> StartNew(Func<object?, TResult> function, object? state, CancellationToken cancellationToken)
            => _factory.StartNew(function, state, cancellationToken);

        public Task<TResult> StartNew(Func<object?, TResult> function, object? state, TaskCreationOptions creationOptions)
            => _factory.StartNew(function, state, creationOptions);

        public Task<TResult> StartNew(Func<object?, TResult> function, object? state, CancellationToken cancellationToken, TaskCreationOptions creationOptions, TaskScheduler scheduler)
            => _factory.StartNew(function, state, cancellationToken, creationOptions, scheduler);

        // --- ContinueWhenAll ---

        public Task<TResult> ContinueWhenAll(Task[] tasks, Func<Task[], TResult> continuationFunction)
            => _factory.ContinueWhenAll(tasks, continuationFunction);

        public Task<TResult> ContinueWhenAll(Task[] tasks, Func<Task[], TResult> continuationFunction, CancellationToken cancellationToken)
            => _factory.ContinueWhenAll(tasks, continuationFunction, cancellationToken);

        public Task<TResult> ContinueWhenAll(Task[] tasks, Func<Task[], TResult> continuationFunction, TaskContinuationOptions continuationOptions)
            => _factory.ContinueWhenAll(tasks, continuationFunction, continuationOptions);

        public Task<TResult> ContinueWhenAll(Task[] tasks, Func<Task[], TResult> continuationFunction, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
            => _factory.ContinueWhenAll(tasks, continuationFunction, cancellationToken, continuationOptions, scheduler);

        public Task<TResult> ContinueWhenAll<TAntecedentResult>(Task<TAntecedentResult>[] tasks, Func<Task<TAntecedentResult>[], TResult> continuationFunction)
            => _factory.ContinueWhenAll(tasks, continuationFunction);

        public Task<TResult> ContinueWhenAll<TAntecedentResult>(Task<TAntecedentResult>[] tasks, Func<Task<TAntecedentResult>[], TResult> continuationFunction, CancellationToken cancellationToken)
            => _factory.ContinueWhenAll(tasks, continuationFunction, cancellationToken);

        public Task<TResult> ContinueWhenAll<TAntecedentResult>(Task<TAntecedentResult>[] tasks, Func<Task<TAntecedentResult>[], TResult> continuationFunction, TaskContinuationOptions continuationOptions)
            => _factory.ContinueWhenAll(tasks, continuationFunction, continuationOptions);

        public Task<TResult> ContinueWhenAll<TAntecedentResult>(Task<TAntecedentResult>[] tasks, Func<Task<TAntecedentResult>[], TResult> continuationFunction, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
            => _factory.ContinueWhenAll(tasks, continuationFunction, cancellationToken, continuationOptions, scheduler);

        // --- ContinueWhenAny ---

        public Task<TResult> ContinueWhenAny(Task[] tasks, Func<Task, TResult> continuationFunction)
            => _factory.ContinueWhenAny(tasks, continuationFunction);

        public Task<TResult> ContinueWhenAny(Task[] tasks, Func<Task, TResult> continuationFunction, CancellationToken cancellationToken)
            => _factory.ContinueWhenAny(tasks, continuationFunction, cancellationToken);

        public Task<TResult> ContinueWhenAny(Task[] tasks, Func<Task, TResult> continuationFunction, TaskContinuationOptions continuationOptions)
            => _factory.ContinueWhenAny(tasks, continuationFunction, continuationOptions);

        public Task<TResult> ContinueWhenAny(Task[] tasks, Func<Task, TResult> continuationFunction, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
            => _factory.ContinueWhenAny(tasks, continuationFunction, cancellationToken, continuationOptions, scheduler);

        public Task<TResult> ContinueWhenAny<TAntecedentResult>(Task<TAntecedentResult>[] tasks, Func<Task<TAntecedentResult>, TResult> continuationFunction)
            => _factory.ContinueWhenAny(tasks, continuationFunction);

        public Task<TResult> ContinueWhenAny<TAntecedentResult>(Task<TAntecedentResult>[] tasks, Func<Task<TAntecedentResult>, TResult> continuationFunction, CancellationToken cancellationToken)
            => _factory.ContinueWhenAny(tasks, continuationFunction, cancellationToken);

        public Task<TResult> ContinueWhenAny<TAntecedentResult>(Task<TAntecedentResult>[] tasks, Func<Task<TAntecedentResult>, TResult> continuationFunction, TaskContinuationOptions continuationOptions)
            => _factory.ContinueWhenAny(tasks, continuationFunction, continuationOptions);

        public Task<TResult> ContinueWhenAny<TAntecedentResult>(Task<TAntecedentResult>[] tasks, Func<Task<TAntecedentResult>, TResult> continuationFunction, CancellationToken cancellationToken, TaskContinuationOptions continuationOptions, TaskScheduler scheduler)
            => _factory.ContinueWhenAny(tasks, continuationFunction, cancellationToken, continuationOptions, scheduler);

        // --- FromAsync ---

        public Task<TResult> FromAsync(IAsyncResult asyncResult, Func<IAsyncResult, TResult> endMethod)
            => _factory.FromAsync(asyncResult, endMethod);

        public Task<TResult> FromAsync(IAsyncResult asyncResult, Func<IAsyncResult, TResult> endMethod, TaskCreationOptions creationOptions)
            => _factory.FromAsync(asyncResult, endMethod, creationOptions);

        public Task<TResult> FromAsync(IAsyncResult asyncResult, Func<IAsyncResult, TResult> endMethod, TaskCreationOptions creationOptions, TaskScheduler scheduler)
            => _factory.FromAsync(asyncResult, endMethod, creationOptions, scheduler);

        public Task<TResult> FromAsync(Func<AsyncCallback?, object?, IAsyncResult> beginMethod, Func<IAsyncResult, TResult> endMethod, object? state)
            => _factory.FromAsync(beginMethod, endMethod, state);

        public Task<TResult> FromAsync(Func<AsyncCallback?, object?, IAsyncResult> beginMethod, Func<IAsyncResult, TResult> endMethod, object? state, TaskCreationOptions creationOptions)
            => _factory.FromAsync(beginMethod, endMethod, state, creationOptions);

        public Task<TResult> FromAsync<TArg1>(Func<TArg1, AsyncCallback?, object?, IAsyncResult> beginMethod, Func<IAsyncResult, TResult> endMethod, TArg1 arg1, object? state)
            => _factory.FromAsync(beginMethod, endMethod, arg1, state);

        public Task<TResult> FromAsync<TArg1>(Func<TArg1, AsyncCallback?, object?, IAsyncResult> beginMethod, Func<IAsyncResult, TResult> endMethod, TArg1 arg1, object? state, TaskCreationOptions creationOptions)
            => _factory.FromAsync(beginMethod, endMethod, arg1, state, creationOptions);

        public Task<TResult> FromAsync<TArg1, TArg2>(Func<TArg1, TArg2, AsyncCallback?, object?, IAsyncResult> beginMethod, Func<IAsyncResult, TResult> endMethod, TArg1 arg1, TArg2 arg2, object? state)
            => _factory.FromAsync(beginMethod, endMethod, arg1, arg2, state);

        public Task<TResult> FromAsync<TArg1, TArg2>(Func<TArg1, TArg2, AsyncCallback?, object?, IAsyncResult> beginMethod, Func<IAsyncResult, TResult> endMethod, TArg1 arg1, TArg2 arg2, object? state, TaskCreationOptions creationOptions)
            => _factory.FromAsync(beginMethod, endMethod, arg1, arg2, state, creationOptions);

        public Task<TResult> FromAsync<TArg1, TArg2, TArg3>(Func<TArg1, TArg2, TArg3, AsyncCallback?, object?, IAsyncResult> beginMethod, Func<IAsyncResult, TResult> endMethod, TArg1 arg1, TArg2 arg2, TArg3 arg3, object? state)
            => _factory.FromAsync(beginMethod, endMethod, arg1, arg2, arg3, state);

        public Task<TResult> FromAsync<TArg1, TArg2, TArg3>(Func<TArg1, TArg2, TArg3, AsyncCallback?, object?, IAsyncResult> beginMethod, Func<IAsyncResult, TResult> endMethod, TArg1 arg1, TArg2 arg2, TArg3 arg3, object? state, TaskCreationOptions creationOptions)
            => _factory.FromAsync(beginMethod, endMethod, arg1, arg2, arg3, state, creationOptions);
    }
}