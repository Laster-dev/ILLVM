// Pipe.cs
#nullable enable

using System.Buffers;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace System.IO.Pipelines
{
    internal sealed class PipeSegment : ReadOnlySequenceSegment<byte>
    {
        public IMemoryOwner<byte>? Owner;
        public Memory<byte> Buffer;
        public int Written;

        public PipeSegment(IMemoryOwner<byte> owner, long runningIndex)
        {
            Owner = owner;
            Buffer = owner.Memory;
            RunningIndex = runningIndex;
            Memory = Buffer;
        }

        public void Freeze()
        {
            Memory<byte> frozen = Buffer.Slice(0, Written);
            Buffer = frozen;
            Memory = frozen;
        }

        public void Chain(PipeSegment next)
        {
            Next = next;
        }

        public void Release()
        {
            IMemoryOwner<byte>? owner = Owner;
            Owner = null;
            Buffer = Memory<byte>.Empty;
            Memory = ReadOnlyMemory<byte>.Empty;
            Written = 0;
            Next = null;
            if (owner != null) owner.Dispose();
        }
    }

    internal sealed class PipeState
    {
        public readonly Lock Sync = new Lock();
        public readonly PipeOptions Options;
        public readonly MemoryPool<byte> Pool;

        public PipeSegment? Head;
        public int HeadOffset;
        public PipeSegment? Tail;

        public long TotalWritten;
        public long CommittedEnd;
        public long ReadCursor;
        public long ExaminedEnd;

        public bool WriterCompleted;
        public Exception? WriterException;
        public bool ReaderCompleted;
        public Exception? ReaderException;

        public bool ReadInProgress;
        public bool PendingReadCanceled;
        public TaskCompletionSource<ReadResult>? ReaderTcs;

        public bool FlushInProgress;
        public bool PendingFlushCanceled;
        public TaskCompletionSource<FlushResult>? WriterTcs;

        public Action<Exception, object>? OnWriterCompletedCallback;
        public object? OnWriterCompletedState;
        public Action<Exception, object>? OnReaderCompletedCallback;
        public object? OnReaderCompletedState;

        public PipeState(PipeOptions options)
        {
            Options = options;
            Pool = options.Pool;
        }

        public long UnflushedBytes => TotalWritten - CommittedEnd;
        public long UnconsumedBytes => CommittedEnd - ReadCursor;

        public PipeSegment GetWriterSegmentLocked(int sizeHint)
        {
            int minSeg = Options.MinimumSegmentSize;
            if (minSeg < 1) minSeg = 1;

            if (Tail != null)
            {
                int free = Tail.Buffer.Length - Tail.Written;
                if (free > 0 && free >= sizeHint) return Tail;
                if (Tail.Written == 0)
                {
                    // Replace an empty tail segment instead of chaining an empty segment.
                    long running = Tail.RunningIndex;
                    PipeSegment old = Tail;
                    var replacement = new PipeSegment(Pool.Rent(sizeHint > minSeg ? sizeHint : minSeg), running);
                    if (Head == old)
                    {
                        Head = replacement;
                        HeadOffset = 0;
                    }
                    else
                    {
                        PipeSegment? prev = Head;
                        while (prev != null && prev.Next != old) prev = (PipeSegment?)prev.Next;
                        if (prev != null) prev.Chain(replacement);
                    }
                    Tail = replacement;
                    old.Release();
                    return replacement;
                }

                // Seal the partially filled tail segment and append a new one.
                Tail.Freeze();
                long nextRunning = Tail.RunningIndex + Tail.Written;
                var next = new PipeSegment(Pool.Rent(sizeHint > minSeg ? sizeHint : minSeg), nextRunning);
                PipeSegment oldTail = Tail;
                oldTail.Chain(next);
                Tail = next;
                if (Head == oldTail && HeadOffset == oldTail.Written)
                {
                    Head = next;
                    HeadOffset = 0;
                }
                return next;
            }

            var first = new PipeSegment(Pool.Rent(sizeHint > minSeg ? sizeHint : minSeg), TotalWritten);
            Head = first;
            HeadOffset = 0;
            Tail = first;
            return first;
        }

        public void CommitLocked()
        {
            CommittedEnd = TotalWritten;
        }

        public ReadOnlySequence<byte> BuildSequenceLocked()
        {
            if (CommittedEnd <= ReadCursor || Head == null) return ReadOnlySequence<byte>.Empty;

            PipeSegment startSeg = Head;
            int startOff = HeadOffset;

            PipeSegment endSeg = Head;
            int endOff = HeadOffset;
            PipeSegment? cur = Head;
            while (cur != null)
            {
                long segStart = cur.RunningIndex;
                long segEnd = segStart + cur.Written;
                if (CommittedEnd <= segEnd)
                {
                    endSeg = cur;
                    endOff = (int)(CommittedEnd - segStart);
                    break;
                }
                if (cur == Tail)
                {
                    endSeg = cur;
                    endOff = cur.Written;
                    break;
                }
                cur = (PipeSegment?)cur.Next;
            }

            if (endSeg == startSeg && endOff <= startOff) return ReadOnlySequence<byte>.Empty;
            return new ReadOnlySequence<byte>(startSeg, startOff, endSeg, endOff);
        }

        public long GetPositionAbsolute(SequencePosition position)
        {
            object? obj = position.GetObject();
            if (obj == null) return ReadCursor;
            int index = position.GetInteger() & 0x7FFFFFFF;
            if (obj is PipeSegment seg) return seg.RunningIndex + index;
            if (obj is byte[] arr && arr.Length == 0 && index == 0) return ReadCursor;
            throw new ArgumentOutOfRangeException("position");
        }
    }

    internal sealed class ReaderWake
    {
        public TaskCompletionSource<ReadResult> Tcs = null!;
        public ReadResult Result;
    }

    internal sealed class WriterWake
    {
        public TaskCompletionSource<FlushResult> Tcs = null!;
        public FlushResult Result;
    }

    /// <summary>Reads data from a <see cref="Pipe"/> (aligned with .NET 11 System.IO.Pipelines.PipeReader).</summary>
    public abstract class PipeReader
    {
        public abstract bool TryRead(out ReadResult result);

        public abstract ValueTask<ReadResult> ReadAsync(CancellationToken cancellationToken = default);

        public virtual async ValueTask<ReadResult> ReadAtLeastAsync(int minimumSize, CancellationToken cancellationToken = default)
        {
            if (minimumSize < 0) throw new ArgumentOutOfRangeException("minimumSize");
            if (minimumSize == 0) return await ReadAsync(cancellationToken).ConfigureAwait(false);

            while (true)
            {
                ReadResult result = await ReadAsync(cancellationToken).ConfigureAwait(false);
                if (result.IsCanceled) return result;
                if (result.Buffer.Length >= minimumSize || result.IsCompleted) return result;

                SequencePosition start = result.Buffer.Start;
                SequencePosition examined = result.Buffer.End;
                AdvanceTo(start, examined);
            }
        }

        public abstract void AdvanceTo(SequencePosition consumed);

        public abstract void AdvanceTo(SequencePosition consumed, SequencePosition examined);

        public virtual Stream AsStream(bool leaveOpen = false) => new PipeReaderAsStream(this, leaveOpen);

        public abstract void CancelPendingRead();

        public abstract void Complete(Exception? exception = null);

        public virtual ValueTask CompleteAsync(Exception? exception = null)
        {
            Complete(exception);
            return default;
        }

        public virtual void OnWriterCompleted(Action<Exception, object> callback, object state)
            => SetOnWriterCompleted(callback, state);

        internal virtual void SetOnWriterCompleted(Action<Exception, object> callback, object state) { }

        public static PipeReader Create(Stream stream, StreamPipeReaderOptions? readerOptions = null)
            => new StreamPipeReader(stream, readerOptions ?? new StreamPipeReaderOptions());

        public static PipeReader Create(ReadOnlySequence<byte> sequence)
            => new SequencePipeReader(sequence);

        public virtual async Task CopyToAsync(PipeWriter destination, CancellationToken cancellationToken = default)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            try
            {
                while (true)
                {
                    ReadResult result = await ReadAsync(cancellationToken).ConfigureAwait(false);
                    if (result.IsCanceled) break;
                    ReadOnlySequence<byte> buffer = result.Buffer;
                    SequencePosition position = buffer.Start;
                    while (buffer.TryGet(ref position, out ReadOnlyMemory<byte> memory))
                    {
                        if (memory.Length > 0)
                        {
                            FlushResult flush = await destination.WriteAsync(memory, cancellationToken).ConfigureAwait(false);
                            if (flush.IsCompleted || flush.IsCanceled) return;
                        }
                    }
                    AdvanceTo(buffer.End);
                    if (result.IsCompleted) break;
                }
                await destination.CompleteAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                await destination.CompleteAsync(ex).ConfigureAwait(false);
                throw;
            }
        }

        public virtual async Task CopyToAsync(Stream destination, CancellationToken cancellationToken = default)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            while (true)
            {
                ReadResult result = await ReadAsync(cancellationToken).ConfigureAwait(false);
                if (result.IsCanceled) break;
                ReadOnlySequence<byte> buffer = result.Buffer;
                SequencePosition position = buffer.Start;
                while (buffer.TryGet(ref position, out ReadOnlyMemory<byte> memory))
                {
                    if (memory.Length > 0)
                        await destination.WriteAsync(memory, cancellationToken).ConfigureAwait(false);
                }
                AdvanceTo(buffer.End);
                if (result.IsCompleted) break;
            }
        }
    }

    /// <summary>Writes data to a <see cref="Pipe"/> (aligned with .NET 11 System.IO.Pipelines.PipeWriter).</summary>
    public abstract class PipeWriter : IBufferWriter<byte>
    {
        public virtual bool CanGetUnflushedBytes => false;
        public virtual long UnflushedBytes => throw new NotSupportedException();

        public abstract void Complete(Exception? exception = null);

        public virtual ValueTask CompleteAsync(Exception? exception = null)
        {
            Complete(exception);
            return default;
        }

        public abstract void CancelPendingFlush();

        public virtual void OnReaderCompleted(Action<Exception, object> callback, object state)
            => SetOnReaderCompleted(callback, state);

        internal virtual void SetOnReaderCompleted(Action<Exception, object> callback, object state) { }

        public abstract ValueTask<FlushResult> FlushAsync(CancellationToken cancellationToken = default);

        public abstract void Advance(int bytes);

        public abstract Memory<byte> GetMemory(int sizeHint = 0);

        public abstract Span<byte> GetSpan(int sizeHint = 0);

        public virtual Stream AsStream(bool leaveOpen = false) => new PipeWriterAsStream(this, leaveOpen);

        public static PipeWriter Create(Stream stream, StreamPipeWriterOptions? writerOptions = null)
            => new StreamPipeWriter(stream, writerOptions ?? new StreamPipeWriterOptions());

        public virtual async ValueTask<FlushResult> WriteAsync(ReadOnlyMemory<byte> source, CancellationToken cancellationToken = default)
        {
            if (source.Length > 0)
            {
                Memory<byte> destination = GetMemory(source.Length);
                source.Span.CopyTo(destination.Span);
                Advance(source.Length);
            }
            return await FlushAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    internal sealed class DefaultPipeReader : PipeReader
    {
        private readonly PipeState _state;

        public DefaultPipeReader(PipeState state)
        {
            _state = state;
        }

        public override bool TryRead(out ReadResult result)
        {
            using (_state.Sync.EnterScope())
            {
                if (_state.ReaderCompleted)
                    throw new InvalidOperationException("Reading is not allowed after reader was completed.");
                if (_state.ReadInProgress)
                    throw new InvalidOperationException("Reading is already in progress.");

                if (_state.PendingReadCanceled)
                {
                    _state.PendingReadCanceled = false;
                    _state.ReadInProgress = true;
                    result = new ReadResult(ReadOnlySequence<byte>.Empty, true, _state.WriterCompleted);
                    return true;
                }

                if (_state.CommittedEnd > _state.ExaminedEnd || _state.WriterCompleted)
                {
                    if (_state.WriterCompleted && _state.WriterException != null && _state.CommittedEnd <= _state.ReadCursor)
                        throw _state.WriterException;
                    result = CreateResultLocked(false);
                    return true;
                }

                result = default;
                return false;
            }
        }

        public override ValueTask<ReadResult> ReadAsync(CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return ValueTask.FromCanceled<ReadResult>(cancellationToken);

            TaskCompletionSource<ReadResult>? tcs = null;
            using (_state.Sync.EnterScope())
            {
                if (_state.ReaderCompleted)
                    throw new InvalidOperationException("Reading is not allowed after reader was completed.");
                if (_state.ReadInProgress)
                    throw new InvalidOperationException("Reading is already in progress.");

                if (_state.PendingReadCanceled)
                {
                    _state.PendingReadCanceled = false;
                    _state.ReadInProgress = true;
                    return new ValueTask<ReadResult>(new ReadResult(ReadOnlySequence<byte>.Empty, true, _state.WriterCompleted));
                }

                if (_state.CommittedEnd > _state.ExaminedEnd || _state.WriterCompleted)
                {
                    if (_state.WriterCompleted && _state.WriterException != null && _state.CommittedEnd <= _state.ReadCursor)
                        throw _state.WriterException;
                    _state.ReadInProgress = true;
                    return new ValueTask<ReadResult>(CreateResultLocked(false));
                }

                tcs = new TaskCompletionSource<ReadResult>();
                _state.ReaderTcs = tcs;
                _state.ReadInProgress = true;
            }
            if (!cancellationToken.CanBeCanceled)
                return new ValueTask<ReadResult>(tcs.Task);
            return AwaitReadAsync(tcs, cancellationToken);
        }

        private async ValueTask<ReadResult> AwaitReadAsync(TaskCompletionSource<ReadResult> tcs, CancellationToken cancellationToken)
        {
            CancellationTokenRegistration registration = default;
            if (cancellationToken.CanBeCanceled)
            {
                registration = cancellationToken.Register(() =>
                {
                    bool cancel = false;
                    using (_state.Sync.EnterScope())
                    {
                        if (_state.ReaderTcs == tcs)
                        {
                            _state.ReaderTcs = null;
                            _state.ReadInProgress = false;
                            cancel = true;
                        }
                    }
                    if (cancel) tcs.TrySetCanceled();
                });
            }

            try
            {
                return await tcs.Task.ConfigureAwait(false);
            }
            finally
            {
                registration.Dispose();
            }
        }

        private ReadResult CreateResultLocked(bool canceled)
        {
            if (canceled) return new ReadResult(ReadOnlySequence<byte>.Empty, true, _state.WriterCompleted);
            return new ReadResult(_state.BuildSequenceLocked(), false, _state.WriterCompleted);
        }

        public override void AdvanceTo(SequencePosition consumed) => AdvanceTo(consumed, consumed);

        public override void AdvanceTo(SequencePosition consumed, SequencePosition examined)
        {
            TaskCompletionSource<FlushResult>? writerTcs = null;
            using (_state.Sync.EnterScope())
            {
                if (_state.ReaderCompleted)
                    throw new InvalidOperationException("AdvanceTo is not allowed after reader was completed.");

                long consumedAbs = _state.GetPositionAbsolute(consumed);
                long examinedAbs = _state.GetPositionAbsolute(examined);

                if (consumedAbs < _state.ReadCursor || consumedAbs > _state.CommittedEnd)
                    throw new ArgumentOutOfRangeException("consumed");
                if (examinedAbs < consumedAbs || examinedAbs > _state.CommittedEnd)
                    throw new ArgumentOutOfRangeException("examined");

                _state.ReadCursor = consumedAbs;
                if (examinedAbs > _state.ExaminedEnd) _state.ExaminedEnd = examinedAbs;

                while (_state.Head != null && _state.Head != _state.Tail &&
                       _state.Head.RunningIndex + _state.Head.Written <= _state.ReadCursor)
                {
                    PipeSegment old = _state.Head;
                    PipeSegment? next = (PipeSegment?)old.Next;
                    old.Release();
                    _state.Head = next;
                }

                if (_state.Head != null)
                    _state.HeadOffset = (int)(_state.ReadCursor - _state.Head.RunningIndex);

                _state.ReadInProgress = false;

                if (_state.WriterTcs != null &&
                    _state.UnconsumedBytes <= _state.Options.ResumeWriterThreshold)
                {
                    writerTcs = _state.WriterTcs;
                    _state.WriterTcs = null;
                }
            }

            if (writerTcs != null)
                PipeWakeScheduler.ScheduleWriter(_state, writerTcs, new FlushResult(false, false));
        }

        public override void CancelPendingRead()
        {
            TaskCompletionSource<ReadResult>? tcs = null;
            ReadResult result = default;
            using (_state.Sync.EnterScope())
            {
                if (_state.ReaderCompleted)
                    throw new InvalidOperationException("CancelPendingRead is not allowed after reader was completed.");

                if (_state.ReaderTcs != null)
                {
                    tcs = _state.ReaderTcs;
                    _state.ReaderTcs = null;
                    result = new ReadResult(ReadOnlySequence<byte>.Empty, true, _state.WriterCompleted);
                }
                else
                {
                    _state.PendingReadCanceled = true;
                }
            }

            if (tcs != null) PipeWakeScheduler.ScheduleReader(_state, tcs, result);
        }

        public override void Complete(Exception? exception = null)
        {
            TaskCompletionSource<FlushResult>? writerTcs = null;
            Action<Exception, object>? callback = null;
            object? state = null;
            using (_state.Sync.EnterScope())
            {
                if (_state.ReaderCompleted) return;
                _state.ReaderCompleted = true;
                _state.ReaderException = exception;

                if (_state.ReaderTcs != null)
                {
                    TaskCompletionSource<ReadResult> readerTcs = _state.ReaderTcs;
                    _state.ReaderTcs = null;
                    _state.ReadInProgress = false;
                    if (exception != null) readerTcs.TrySetException(exception);
                    else readerTcs.TrySetCanceled();
                }

                if (_state.WriterTcs != null)
                {
                    writerTcs = _state.WriterTcs;
                    _state.WriterTcs = null;
                }

                callback = _state.OnReaderCompletedCallback;
                state = _state.OnReaderCompletedState;
                _state.OnReaderCompletedCallback = null;

                ReleaseAllIfCompletedLocked();
            }

            if (writerTcs != null)
                PipeWakeScheduler.ScheduleWriter(_state, writerTcs, new FlushResult(false, true));
            if (callback != null) callback(exception!, state!);
        }

        internal override void SetOnWriterCompleted(Action<Exception, object> callback, object state)
        {
            bool invokeNow = false;
            Exception? existingException = null;
            using (_state.Sync.EnterScope())
            {
                if (_state.WriterCompleted)
                {
                    invokeNow = true;
                    existingException = _state.WriterException;
                }
                else
                {
                    _state.OnWriterCompletedCallback = callback;
                    _state.OnWriterCompletedState = state;
                }
            }
            if (invokeNow) callback(existingException!, state!);
        }

        private void ReleaseAllIfCompletedLocked()
        {
            if (!_state.ReaderCompleted || !_state.WriterCompleted) return;
            PipeSegment? seg = _state.Head;
            while (seg != null)
            {
                PipeSegment? next = (PipeSegment?)seg.Next;
                seg.Release();
                seg = next;
            }
            _state.Head = null;
            _state.Tail = null;
            _state.HeadOffset = 0;
        }
    }

    internal sealed class DefaultPipeWriter : PipeWriter
    {
        private readonly PipeState _state;

        public DefaultPipeWriter(PipeState state)
        {
            _state = state;
        }

        public override bool CanGetUnflushedBytes => true;

        public override long UnflushedBytes => _state.UnflushedBytes;

        public override Memory<byte> GetMemory(int sizeHint = 0)
        {
            if (sizeHint < 0) throw new ArgumentOutOfRangeException("sizeHint");
            using (_state.Sync.EnterScope())
            {
                if (_state.WriterCompleted)
                    throw new InvalidOperationException("Writing is not allowed after writer was completed.");
                PipeSegment seg = _state.GetWriterSegmentLocked(sizeHint);
                return seg.Buffer.Slice(seg.Written);
            }
        }

        public override Span<byte> GetSpan(int sizeHint = 0) => GetMemory(sizeHint).Span;

        public override void Advance(int bytes)
        {
            if (bytes < 0) throw new ArgumentOutOfRangeException("bytes");
            using (_state.Sync.EnterScope())
            {
                if (_state.WriterCompleted)
                    throw new InvalidOperationException("Writing is not allowed after writer was completed.");
                PipeSegment? tail = _state.Tail;
                if (tail == null)
                {
                    if (bytes == 0) return;
                    throw new InvalidOperationException("GetMemory must be called before Advance.");
                }
                int free = tail.Buffer.Length - tail.Written;
                if (bytes > free)
                    throw new InvalidOperationException("Advance called with more bytes than available in the current memory buffer.");
                tail.Written += bytes;
                _state.TotalWritten += bytes;
            }
        }

        public override ValueTask<FlushResult> FlushAsync(CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return ValueTask.FromCanceled<FlushResult>(cancellationToken);

            TaskCompletionSource<FlushResult>? tcs = null;
            TaskCompletionSource<ReadResult>? readerTcs = null;
            ReadResult readerResult = default;
            bool readerCompleted = false;
            bool flushCanceled = false;
            using (_state.Sync.EnterScope())
            {
                if (_state.WriterCompleted)
                    throw new InvalidOperationException("Writing is not allowed after writer was completed.");
                if (_state.FlushInProgress)
                    throw new InvalidOperationException("Flushing is already in progress.");

                _state.CommitLocked();
                if (_state.ReaderTcs != null && (_state.CommittedEnd > _state.ExaminedEnd || _state.WriterCompleted))
                {
                    readerTcs = _state.ReaderTcs;
                    _state.ReaderTcs = null;
                    readerResult = new ReadResult(_state.BuildSequenceLocked(), false, _state.WriterCompleted);
                }

                if (_state.ReaderCompleted)
                {
                    readerCompleted = true;
                }
                else if (_state.PendingFlushCanceled)
                {
                    _state.PendingFlushCanceled = false;
                    flushCanceled = true;
                }
                else if (_state.Options.PauseWriterThreshold > 0 &&
                    _state.UnconsumedBytes > _state.Options.PauseWriterThreshold)
                {
                    tcs = new TaskCompletionSource<FlushResult>();
                    _state.WriterTcs = tcs;
                    _state.FlushInProgress = true;
                }
            }

            if (readerTcs != null)
                PipeWakeScheduler.ScheduleReader(_state, readerTcs, readerResult);

            if (tcs == null)
            {
                if (readerCompleted)
                    return new ValueTask<FlushResult>(new FlushResult(false, true));
                if (flushCanceled)
                    return new ValueTask<FlushResult>(new FlushResult(true, false));
                return new ValueTask<FlushResult>(new FlushResult(false, false));
            }

            return AwaitFlushAsync(tcs, cancellationToken);
        }

        private async ValueTask<FlushResult> AwaitFlushAsync(TaskCompletionSource<FlushResult> tcs, CancellationToken cancellationToken)
        {
            CancellationTokenRegistration registration = default;
            if (cancellationToken.CanBeCanceled)
            {
                registration = cancellationToken.Register(() =>
                {
                    bool cancel = false;
                    using (_state.Sync.EnterScope())
                    {
                        if (_state.WriterTcs == tcs)
                        {
                            _state.WriterTcs = null;
                            _state.FlushInProgress = false;
                            cancel = true;
                        }
                    }
                    if (cancel) tcs.TrySetCanceled();
                });
            }

            try
            {
                return await tcs.Task.ConfigureAwait(false);
            }
            finally
            {
                registration.Dispose();
                using (_state.Sync.EnterScope())
                {
                    if (_state.WriterTcs == null) _state.FlushInProgress = false;
                }
            }
        }

        public override void CancelPendingFlush()
        {
            TaskCompletionSource<FlushResult>? tcs = null;
            using (_state.Sync.EnterScope())
            {
                if (_state.WriterCompleted)
                    throw new InvalidOperationException("CancelPendingFlush is not allowed after writer was completed.");

                if (_state.WriterTcs != null)
                {
                    tcs = _state.WriterTcs;
                    _state.WriterTcs = null;
                }
                else
                {
                    _state.PendingFlushCanceled = true;
                }
            }

            if (tcs != null) PipeWakeScheduler.ScheduleWriter(_state, tcs, new FlushResult(true, false));
        }

        public override void Complete(Exception? exception = null)
        {
            TaskCompletionSource<ReadResult>? readerTcs = null;
            ReadResult readerResult = default;
            TaskCompletionSource<FlushResult>? writerTcs = null;
            Action<Exception, object>? callback = null;
            object? state = null;
            using (_state.Sync.EnterScope())
            {
                if (_state.WriterCompleted) return;
                _state.WriterCompleted = true;
                _state.WriterException = exception;
                _state.CommitLocked();

                if (_state.ReaderTcs != null)
                {
                    readerTcs = _state.ReaderTcs;
                    _state.ReaderTcs = null;
                    readerResult = new ReadResult(_state.BuildSequenceLocked(), false, true);
                }

                if (_state.WriterTcs != null)
                {
                    writerTcs = _state.WriterTcs;
                    _state.WriterTcs = null;
                }

                callback = _state.OnWriterCompletedCallback;
                state = _state.OnWriterCompletedState;
                _state.OnWriterCompletedCallback = null;

                ReleaseAllIfCompletedLocked();
            }

            if (readerTcs != null) PipeWakeScheduler.ScheduleReader(_state, readerTcs, readerResult);
            if (writerTcs != null) PipeWakeScheduler.ScheduleWriter(_state, writerTcs, new FlushResult(false, true));
            if (callback != null) callback(exception!, state!);
        }

        internal override void SetOnReaderCompleted(Action<Exception, object> callback, object state)
        {
            bool invokeNow = false;
            Exception? existingException = null;
            using (_state.Sync.EnterScope())
            {
                if (_state.ReaderCompleted)
                {
                    invokeNow = true;
                    existingException = _state.ReaderException;
                }
                else
                {
                    _state.OnReaderCompletedCallback = callback;
                    _state.OnReaderCompletedState = state;
                }
            }
            if (invokeNow) callback(existingException!, state!);
        }

        private void SignalReaderAfterCommitLocked()
        {
            if (_state.ReaderTcs == null) return;
            if (_state.CommittedEnd <= _state.ExaminedEnd && !_state.WriterCompleted) return;

            TaskCompletionSource<ReadResult> tcs = _state.ReaderTcs;
            _state.ReaderTcs = null;
            ReadResult result = new ReadResult(_state.BuildSequenceLocked(), false, _state.WriterCompleted);
            PipeWakeScheduler.ScheduleReader(_state, tcs, result);
        }

        private void ReleaseAllIfCompletedLocked()
        {
            if (!_state.ReaderCompleted || !_state.WriterCompleted) return;
            PipeSegment? seg = _state.Head;
            while (seg != null)
            {
                PipeSegment? next = (PipeSegment?)seg.Next;
                seg.Release();
                seg = next;
            }
            _state.Head = null;
            _state.Tail = null;
            _state.HeadOffset = 0;
        }
    }

    internal static class PipeWakeScheduler
    {
        public static void ScheduleReader(PipeState state, TaskCompletionSource<ReadResult> tcs, ReadResult result)
        {
            var wake = new ReaderWake();
            wake.Tcs = tcs;
            wake.Result = result;
            state.Options.ReaderScheduler.Schedule(static s =>
            {
                var w = (ReaderWake)s;
                TaskCompletionSource<ReadResult> target = w.Tcs;
                ReadResult res = w.Result;
                w.Tcs = null!;
                w.Result = default;
                target.TrySetResult(res);
            }, wake);
        }

        public static void ScheduleWriter(PipeState state, TaskCompletionSource<FlushResult> tcs, FlushResult result)
        {
            var wake = new WriterWake();
            wake.Tcs = tcs;
            wake.Result = result;
            state.Options.WriterScheduler.Schedule(static s =>
            {
                var w = (WriterWake)s;
                TaskCompletionSource<FlushResult> target = w.Tcs;
                FlushResult res = w.Result;
                w.Tcs = null!;
                w.Result = default;
                target.TrySetResult(res);
            }, wake);
        }
    }
}
