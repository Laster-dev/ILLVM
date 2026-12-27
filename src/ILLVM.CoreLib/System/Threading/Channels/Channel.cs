using System.Collections.Generic;
using System.Threading.Tasks;

namespace System.Threading.Channels
{
    public enum BoundedChannelFullMode
    {
        Wait = 0,
        DropNewest = 1,
        DropOldest = 2,
        DropWrite = 3
    }

    public abstract class ChannelOptions
    {
        public bool AllowSynchronousContinuations { get; set; }
        public bool SingleReader { get; set; }
        public bool SingleWriter { get; set; }
    }

    public sealed class BoundedChannelOptions : ChannelOptions
    {
        private int _capacity;
        public int Capacity
        {
            get => _capacity;
            set
            {
                if (value < 1) throw new ArgumentOutOfRangeException("value");
                _capacity = value;
            }
        }
        public BoundedChannelFullMode FullMode { get; set; } = BoundedChannelFullMode.Wait;

        public BoundedChannelOptions(int capacity)
        {
            Capacity = capacity;
        }
    }

    public sealed class UnboundedChannelOptions : ChannelOptions { }

    public sealed class UnboundedPrioritizedChannelOptions<T> : ChannelOptions
    {
        public IComparer<T> Comparer { get; set; }
        public UnboundedPrioritizedChannelOptions() { }
    }

    public class ChannelClosedException : InvalidOperationException
    {
        public ChannelClosedException() : base("The channel has been closed.") { }
        public ChannelClosedException(string message) : base(message) { }
        public ChannelClosedException(Exception innerException) : base("The channel has been closed.") { _ = innerException; }
        public ChannelClosedException(string message, Exception innerException) : base(message) { _ = innerException; }
    }

    internal sealed class ChannelState<T>
    {
        public readonly Lock Sync = new Lock();
        public readonly Queue<T> Queue = new Queue<T>();
        public readonly Queue<TaskCompletionSource<bool>> ReadWaiters = new Queue<TaskCompletionSource<bool>>();
        public readonly Queue<TaskCompletionSource<bool>> WriteWaiters = new Queue<TaskCompletionSource<bool>>();
        public readonly TaskCompletionSource CompletionTcs = new TaskCompletionSource();
        public readonly int Capacity; // 0 = unbounded
        public readonly BoundedChannelFullMode FullMode;
        public bool Completed;
        public Exception CompletionError;

        public ChannelState(int capacity, BoundedChannelFullMode fullMode)
        {
            Capacity = capacity;
            FullMode = fullMode;
        }

        public void TrySignalCompletionLocked()
        {
            if (Completed && Queue.Count == 0)
            {
                if (CompletionError != null) CompletionTcs.TrySetException(CompletionError);
                else CompletionTcs.TrySetResult();
            }
        }
    }

    public abstract class ChannelReader<T>
    {
        public abstract int Count { get; }
        public virtual bool CanCount => true;
        public virtual bool CanPeek => true;
        public virtual Task Completion => Task.CompletedTask;
        public abstract bool TryRead(out T item);
        public abstract bool TryPeek(out T item);
        public abstract bool WaitToRead(CancellationToken cancellationToken = default);
        public abstract T Read(CancellationToken cancellationToken = default);
        public virtual ValueTask<bool> WaitToReadAsync(CancellationToken cancellationToken = default)
            => new ValueTask<bool>(Task.Run(() => WaitToRead(cancellationToken), cancellationToken));
        public virtual async ValueTask<T> ReadAsync(CancellationToken cancellationToken = default)
        {
            while (await WaitToReadAsync(cancellationToken))
            {
                if (TryRead(out T item)) return item;
            }
            throw new ChannelClosedException();
        }
        public virtual async IAsyncEnumerable<T> ReadAllAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            while (await WaitToReadAsync(cancellationToken))
            {
                while (TryRead(out T item))
                {
                    yield return item;
                }
            }
        }
    }

    public abstract class ChannelWriter<T>
    {
        public abstract bool TryWrite(T item);
        public abstract bool WaitToWrite(CancellationToken cancellationToken = default);
        public abstract void Write(T item, CancellationToken cancellationToken = default);
        public virtual ValueTask<bool> WaitToWriteAsync(CancellationToken cancellationToken = default)
            => new ValueTask<bool>(Task.Run(() => WaitToWrite(cancellationToken), cancellationToken));
        public virtual async ValueTask WriteAsync(T item, CancellationToken cancellationToken = default)
        {
            while (await WaitToWriteAsync(cancellationToken))
            {
                if (TryWrite(item)) return;
            }
            throw new ChannelClosedException();
        }
        public abstract bool TryComplete();
        public virtual bool TryComplete(Exception error) => TryComplete();
        public void Complete() { if (!TryComplete()) throw new ChannelClosedException(); }
        public void Complete(Exception error) { if (!TryComplete(error)) throw new ChannelClosedException(); }
    }

    public abstract class Channel<TWrite, TRead>
    {
        public ChannelReader<TRead> Reader { get; protected set; }
        public ChannelWriter<TWrite> Writer { get; protected set; }
        public static implicit operator ChannelReader<TRead>(Channel<TWrite, TRead> channel) => channel?.Reader;
        public static implicit operator ChannelWriter<TWrite>(Channel<TWrite, TRead> channel) => channel?.Writer;
    }

    public abstract class Channel<T> : Channel<T, T> { }

    internal sealed class DefaultChannelReader<T> : ChannelReader<T>
    {
        private readonly ChannelState<T> _state;
        public DefaultChannelReader(ChannelState<T> state) { _state = state; }

        public override Task Completion => _state.CompletionTcs.Task;

        public override int Count
        {
            get { _state.Sync.Enter(); try { return _state.Queue.Count; } finally { _state.Sync.Exit(); } }
        }

        public override bool TryRead(out T item)
        {
            TaskCompletionSource<bool> writerToWake = null;
            bool gotItem = false;
            item = default(T);
            _state.Sync.Enter();
            try
            {
                if (_state.Queue.Count > 0)
                {
                    item = _state.Queue.Dequeue();
                    gotItem = true;
                    while (_state.WriteWaiters.Count > 0)
                    {
                        var candidate = _state.WriteWaiters.Dequeue();
                        if (!candidate.Task.IsCompleted)
                        {
                            writerToWake = candidate;
                            break;
                        }
                    }
                    _state.TrySignalCompletionLocked();
                }
            }
            finally { _state.Sync.Exit(); }

            if (writerToWake != null) writerToWake.TrySetResult(true);
            return gotItem;
        }

        public override bool TryPeek(out T item)
        {
            _state.Sync.Enter();
            try
            {
                if (_state.Queue.Count > 0) { item = _state.Queue.Peek(); return true; }
                item = default(T);
                return false;
            }
            finally { _state.Sync.Exit(); }
        }

        public override ValueTask<bool> WaitToReadAsync(CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return ValueTask.FromCanceled<bool>(cancellationToken);

            TaskCompletionSource<bool> tcs = null;
            _state.Sync.Enter();
            try
            {
                if (_state.Queue.Count > 0)
                    return new ValueTask<bool>(true);
                if (_state.Completed)
                {
                    if (_state.CompletionError != null)
                        return new ValueTask<bool>(Task.FromException<bool>(_state.CompletionError));
                    return new ValueTask<bool>(false);
                }
                tcs = new TaskCompletionSource<bool>();
                _state.ReadWaiters.Enqueue(tcs);
            }
            finally { _state.Sync.Exit(); }

            if (cancellationToken.CanBeCanceled)
            {
                var weakTcs = new WeakReference<TaskCompletionSource<bool>>(tcs);
                CancellationTokenRegistration reg = cancellationToken.Register(() =>
                {
                    if (weakTcs.TryGetTarget(out TaskCompletionSource<bool> target))
                        target.TrySetCanceled();
                });
                tcs.Task.AddContinuation(() => reg.Dispose());
            }

            return new ValueTask<bool>(tcs.Task);
        }

        public override bool WaitToRead(CancellationToken cancellationToken = default)
            => WaitToReadAsync(cancellationToken).AsTask().GetAwaiter().GetResult();

        public override T Read(CancellationToken cancellationToken = default)
        {
            while (WaitToRead(cancellationToken))
            {
                if (TryRead(out T item)) return item;
            }
            throw new ChannelClosedException();
        }
    }

    internal sealed class DefaultChannelWriter<T> : ChannelWriter<T>
    {
        private readonly ChannelState<T> _state;
        public DefaultChannelWriter(ChannelState<T> state) { _state = state; }

        public override bool TryWrite(T item)
        {
            TaskCompletionSource<bool> readerToWake = null;
            bool wrote = false;
            _state.Sync.Enter();
            try
            {
                if (_state.Completed) return false;
                if (_state.Capacity > 0 && _state.Queue.Count >= _state.Capacity)
                {
                    if (_state.FullMode == BoundedChannelFullMode.Wait) return false;
                    if (_state.FullMode == BoundedChannelFullMode.DropWrite) return true;
                    if (_state.FullMode == BoundedChannelFullMode.DropOldest)
                    {
                        _state.Queue.Dequeue();
                        _state.Queue.Enqueue(item);
                        wrote = true;
                    }
                    else if (_state.FullMode == BoundedChannelFullMode.DropNewest)
                    {
                        T[] arr = _state.Queue.ToArray();
                        _state.Queue.Clear();
                        for (int i = 0; i < arr.Length - 1; i++) _state.Queue.Enqueue(arr[i]);
                        _state.Queue.Enqueue(item);
                        wrote = true;
                    }
                }
                else
                {
                    _state.Queue.Enqueue(item);
                    wrote = true;
                }

                if (wrote)
                {
                    while (_state.ReadWaiters.Count > 0)
                    {
                        var candidate = _state.ReadWaiters.Dequeue();
                        if (!candidate.Task.IsCompleted)
                        {
                            readerToWake = candidate;
                            break;
                        }
                    }
                }
            }
            finally { _state.Sync.Exit(); }

            if (readerToWake != null) readerToWake.TrySetResult(true);
            return wrote;
        }

        public override ValueTask<bool> WaitToWriteAsync(CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return ValueTask.FromCanceled<bool>(cancellationToken);

            TaskCompletionSource<bool> tcs = null;
            _state.Sync.Enter();
            try
            {
                if (_state.Completed)
                    return new ValueTask<bool>(false);
                if (_state.Capacity == 0 || _state.Queue.Count < _state.Capacity || _state.FullMode != BoundedChannelFullMode.Wait)
                    return new ValueTask<bool>(true);
                tcs = new TaskCompletionSource<bool>();
                _state.WriteWaiters.Enqueue(tcs);
            }
            finally { _state.Sync.Exit(); }

            if (cancellationToken.CanBeCanceled)
            {
                var weakTcs = new WeakReference<TaskCompletionSource<bool>>(tcs);
                CancellationTokenRegistration reg = cancellationToken.Register(() =>
                {
                    if (weakTcs.TryGetTarget(out TaskCompletionSource<bool> target))
                        target.TrySetCanceled();
                });
                tcs.Task.AddContinuation(() => reg.Dispose());
            }

            return new ValueTask<bool>(tcs.Task);
        }

        public override bool WaitToWrite(CancellationToken cancellationToken = default)
            => WaitToWriteAsync(cancellationToken).AsTask().GetAwaiter().GetResult();

        public override void Write(T item, CancellationToken cancellationToken = default)
        {
            while (WaitToWrite(cancellationToken))
            {
                if (TryWrite(item)) return;
            }
            throw new ChannelClosedException();
        }

        public override bool TryComplete() => TryComplete(null);

        public override bool TryComplete(Exception error)
        {
            List<TaskCompletionSource<bool>> readers = null;
            List<TaskCompletionSource<bool>> writers = null;
            _state.Sync.Enter();
            try
            {
                if (_state.Completed) return false;
                _state.Completed = true;
                _state.CompletionError = error;
                if (_state.ReadWaiters.Count > 0)
                {
                    readers = new List<TaskCompletionSource<bool>>(_state.ReadWaiters.Count);
                    while (_state.ReadWaiters.Count > 0) readers.Add(_state.ReadWaiters.Dequeue());
                }
                if (_state.WriteWaiters.Count > 0)
                {
                    writers = new List<TaskCompletionSource<bool>>(_state.WriteWaiters.Count);
                    while (_state.WriteWaiters.Count > 0) writers.Add(_state.WriteWaiters.Dequeue());
                }
                _state.TrySignalCompletionLocked();
            }
            finally { _state.Sync.Exit(); }

            if (readers != null)
            {
                for (int i = 0; i < readers.Count; i++)
                {
                    if (error != null) readers[i].TrySetException(error);
                    else readers[i].TrySetResult(false);
                }
            }
            if (writers != null)
            {
                for (int i = 0; i < writers.Count; i++)
                    writers[i].TrySetResult(false);
            }
            return true;
        }
    }

    internal sealed class DefaultChannel<T> : Channel<T>
    {
        public DefaultChannel(int capacity, BoundedChannelFullMode fullMode)
        {
            var state = new ChannelState<T>(capacity, fullMode);
            Reader = new DefaultChannelReader<T>(state);
            Writer = new DefaultChannelWriter<T>(state);
        }
    }

    /// <summary>生产-消费并发通道工厂（对齐 System.Threading.Channels.Channel，零 GC、无循环引用 ARC）。</summary>
    public static class Channel
    {
        public static Channel<T> CreateUnbounded<T>() => new DefaultChannel<T>(0, BoundedChannelFullMode.Wait);
        public static Channel<T> CreateUnbounded<T>(UnboundedChannelOptions options) => new DefaultChannel<T>(0, BoundedChannelFullMode.Wait);
        public static Channel<T> CreateBounded<T>(int capacity) => CreateBounded<T>(new BoundedChannelOptions(capacity));
        public static Channel<T> CreateBounded<T>(BoundedChannelOptions options)
        {
            if (options == null) throw new ArgumentNullException("options");
            return new DefaultChannel<T>(options.Capacity, options.FullMode);
        }
        public static Channel<T> CreateBounded<T>(BoundedChannelOptions options, Action<T> itemDropped)
        {
            _ = itemDropped;
            return CreateBounded<T>(options);
        }
        public static Channel<T> CreateUnboundedPrioritized<T>() => new DefaultChannel<T>(0, BoundedChannelFullMode.Wait);
        public static Channel<T> CreateUnboundedPrioritized<T>(UnboundedPrioritizedChannelOptions<T> options)
        {
            _ = options;
            return new DefaultChannel<T>(0, BoundedChannelFullMode.Wait);
        }
    }
}
