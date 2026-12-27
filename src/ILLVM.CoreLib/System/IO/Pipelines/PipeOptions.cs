// PipeOptions.cs
#nullable enable

using System.Buffers;
using System.Threading;

namespace System.IO.Pipelines
{
    /// <summary>Result passed to the callback of <see cref="PipeReader.CancelPendingRead"/> consumers.</summary>
    public readonly struct FlushResult
    {
        public bool IsCanceled { get; }
        public bool IsCompleted { get; }

        public FlushResult(bool isCanceled, bool isCompleted)
        {
            IsCanceled = isCanceled;
            IsCompleted = isCompleted;
        }
    }

    /// <summary>Result of a <see cref="PipeReader"/> read operation.</summary>
    public readonly struct ReadResult
    {
        public ReadResult(ReadOnlySequence<byte> buffer, bool isCanceled, bool isCompleted)
        {
            Buffer = buffer;
            IsCanceled = isCanceled;
            IsCompleted = isCompleted;
        }

        public ReadOnlySequence<byte> Buffer { get; }
        public bool IsCanceled { get; }
        public bool IsCompleted { get; }
    }

    /// <summary>Represents a pair of a reader and a writer (aligned with System.IO.Pipelines.IDuplexPipe).</summary>
    public interface IDuplexPipe
    {
        PipeReader Input { get; }
        PipeWriter Output { get; }
    }

    /// <summary>Abstract scheduler for pipe callbacks and async continuations.</summary>
    public abstract class PipeScheduler
    {
        private static PipeScheduler? s_inline;
        private static PipeScheduler? s_threadPool;

        public static PipeScheduler Inline
        {
            get
            {
                if (s_inline == null) s_inline = new InlineScheduler();
                return s_inline;
            }
        }

        public static PipeScheduler ThreadPool
        {
            get
            {
                if (s_threadPool == null) s_threadPool = new ThreadPoolScheduler();
                return s_threadPool;
            }
        }

        public abstract void Schedule(Action<object> action, object state);

        private sealed class InlineScheduler : PipeScheduler
        {
            public override void Schedule(Action<object> action, object state) => action(state);
        }

        private sealed class ThreadPoolScheduler : PipeScheduler
        {
            public override void Schedule(Action<object> action, object state)
            {
                var work = new ScheduledWork();
                work.Action = action;
                work.State = state;
                Threading.ThreadPool.QueueUserWorkItem(static w =>
                {
                    Action<object> act = w.Action;
                    object st = w.State;
                    w.Action = null!;
                    w.State = null!;
                    act(st);
                }, work, false);
            }

            private sealed class ScheduledWork
            {
                public Action<object> Action = null!;
                public object State = null!;
            }
        }
    }

    /// <summary>Options that control the behavior of a <see cref="Pipe"/> (aligned with .NET 11).</summary>
    public class PipeOptions
    {
        private const int DefaultMinimumSegmentSize = 4096;
        private const long DefaultPauseWriterThreshold = 65536;
        private const long DefaultResumeWriterThreshold = DefaultPauseWriterThreshold / 2;

        public static PipeOptions Default { get; } = new PipeOptions();

        public PipeOptions(
            MemoryPool<byte>? pool = null,
            PipeScheduler? readerScheduler = null,
            PipeScheduler? writerScheduler = null,
            long pauseWriterThreshold = -1,
            long resumeWriterThreshold = -1,
            int minimumSegmentSize = -1,
            bool useSynchronizationContext = true)
        {
            MinimumSegmentSize = minimumSegmentSize == -1 ? DefaultMinimumSegmentSize : minimumSegmentSize;

            if (pauseWriterThreshold == -1)
            {
                pauseWriterThreshold = DefaultPauseWriterThreshold;
            }
            else if (pauseWriterThreshold < 0)
            {
                throw new ArgumentOutOfRangeException("pauseWriterThreshold");
            }

            if (resumeWriterThreshold == -1)
            {
                resumeWriterThreshold = DefaultResumeWriterThreshold;
            }
            else if (resumeWriterThreshold == 0)
            {
                resumeWriterThreshold = 1;
            }

            if (resumeWriterThreshold < 0 ||
                (pauseWriterThreshold > 0 && resumeWriterThreshold > pauseWriterThreshold))
            {
                throw new ArgumentOutOfRangeException("resumeWriterThreshold");
            }

            Pool = pool ?? MemoryPool<byte>.Shared;
            ReaderScheduler = readerScheduler ?? PipeScheduler.ThreadPool;
            WriterScheduler = writerScheduler ?? PipeScheduler.ThreadPool;
            PauseWriterThreshold = pauseWriterThreshold;
            ResumeWriterThreshold = resumeWriterThreshold;
            UseSynchronizationContext = useSynchronizationContext;
        }

        public bool UseSynchronizationContext { get; }
        public long PauseWriterThreshold { get; }
        public long ResumeWriterThreshold { get; }
        public int MinimumSegmentSize { get; }
        public PipeScheduler ReaderScheduler { get; }
        public PipeScheduler WriterScheduler { get; }
        public MemoryPool<byte> Pool { get; }
    }

    /// <summary>Options for <see cref="PipeReader.Create(Stream, StreamPipeReaderOptions)"/>.</summary>
    public class StreamPipeReaderOptions
    {
        private const int DefaultBufferSize = 4096;
        private const int DefaultMinimumReadSize = 1024;

        public StreamPipeReaderOptions(MemoryPool<byte> pool, int bufferSize, int minimumReadSize, bool leaveOpen)
            : this(pool, bufferSize, minimumReadSize, leaveOpen, false)
        {
        }

        public StreamPipeReaderOptions(
            MemoryPool<byte>? pool = null,
            int bufferSize = -1,
            int minimumReadSize = -1,
            bool leaveOpen = false,
            bool useZeroByteReads = false)
        {
            Pool = pool ?? MemoryPool<byte>.Shared;

            if (bufferSize == -1)
            {
                bufferSize = DefaultBufferSize;
            }
            else if (bufferSize < 1)
            {
                throw new ArgumentOutOfRangeException("bufferSize");
            }

            if (minimumReadSize == -1)
            {
                minimumReadSize = DefaultMinimumReadSize;
            }
            else if (minimumReadSize < 1 || minimumReadSize > bufferSize)
            {
                throw new ArgumentOutOfRangeException("minimumReadSize");
            }

            BufferSize = bufferSize;
            MinimumReadSize = minimumReadSize;
            LeaveOpen = leaveOpen;
            UseZeroByteReads = useZeroByteReads;
        }

        public MemoryPool<byte> Pool { get; }
        public int BufferSize { get; }
        public int MinimumReadSize { get; }
        public bool LeaveOpen { get; }
        public bool UseZeroByteReads { get; }
    }

    /// <summary>Options for <see cref="PipeWriter.Create(Stream, StreamPipeWriterOptions)"/>.</summary>
    public class StreamPipeWriterOptions
    {
        private const int DefaultMinimumBufferSize = 4096;

        public StreamPipeWriterOptions(
            MemoryPool<byte>? pool = null,
            int minimumBufferSize = -1,
            bool leaveOpen = false)
        {
            Pool = pool ?? MemoryPool<byte>.Shared;

            if (minimumBufferSize == -1)
            {
                minimumBufferSize = DefaultMinimumBufferSize;
            }
            else if (minimumBufferSize < 1)
            {
                throw new ArgumentOutOfRangeException("minimumBufferSize");
            }

            MinimumBufferSize = minimumBufferSize;
            LeaveOpen = leaveOpen;
        }

        public MemoryPool<byte> Pool { get; }
        public int MinimumBufferSize { get; }
        public bool LeaveOpen { get; }
    }
}
