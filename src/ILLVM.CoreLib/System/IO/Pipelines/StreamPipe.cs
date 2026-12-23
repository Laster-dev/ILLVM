// StreamPipe.cs
#nullable enable

using System.Buffers;
using System.Threading;
using System.Threading.Tasks;

namespace System.IO.Pipelines
{
    /// <summary>Reads from a <see cref="Pipe"/> or stream using <see cref="PipeReader"/> semantics.</summary>
    internal sealed class StreamPipeReader : PipeReader
    {
        private readonly Stream _stream;
        private readonly StreamPipeReaderOptions _options;
        private readonly byte[] _buffer;
        private int _start;
        private int _end;
        private int _examined;
        private bool _streamDone;
        private bool _reading;
        private bool _completed;
        private bool _pendingCancel;
        private Exception? _completionException;

        public StreamPipeReader(Stream stream, StreamPipeReaderOptions options)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            if (!stream.CanRead) throw new ArgumentException("The stream does not support reading.", "stream");
            _stream = stream;
            _options = options ?? new StreamPipeReaderOptions();
            _buffer = new byte[_options.BufferSize];
        }

        private ReadResult BuildResultLocked()
        {
            if (_end <= _start)
                return new ReadResult(ReadOnlySequence<byte>.Empty, false, _streamDone);
            return new ReadResult(new ReadOnlySequence<byte>(_buffer, _start, _end - _start), false, _streamDone);
        }

        public override bool TryRead(out ReadResult result)
        {
            if (_completed) throw new InvalidOperationException("Reading is not allowed after reader was completed.");
            if (_reading) throw new InvalidOperationException("Reading is already in progress.");
            if (_pendingCancel)
            {
                _pendingCancel = false;
                _reading = true;
                result = new ReadResult(ReadOnlySequence<byte>.Empty, true, _streamDone);
                return true;
            }
            if (_end > _examined || _streamDone)
            {
                _reading = true;
                result = BuildResultLocked();
                return true;
            }
            result = default;
            return false;
        }

        public override ValueTask<ReadResult> ReadAsync(CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return ValueTask.FromCanceled<ReadResult>(cancellationToken);
            if (_completed) throw new InvalidOperationException("Reading is not allowed after reader was completed.");
            if (_reading) throw new InvalidOperationException("Reading is already in progress.");
            return ReadCoreAsync(cancellationToken);
        }

        private async ValueTask<ReadResult> ReadCoreAsync(CancellationToken cancellationToken)
        {
            while (true)
            {
                if (_pendingCancel)
                {
                    _pendingCancel = false;
                    _reading = true;
                    return new ReadResult(ReadOnlySequence<byte>.Empty, true, _streamDone);
                }

                if (_end > _examined || _streamDone)
                {
                    _reading = true;
                    return BuildResultLocked();
                }

                if (_completed) throw new InvalidOperationException("Reading is not allowed after reader was completed.");

                // All buffered data was examined; make room and read more from the stream.
                if (_end == _buffer.Length)
                {
                    int unread = _end - _start;
                    if (unread > 0) _buffer.AsSpan(_start, unread).CopyTo(_buffer.AsSpan(0, unread));
                    _start = 0;
                    _end = unread;
                    _examined = unread;
                }

                int free = _buffer.Length - _end;
                if (free <= 0)
                {
                    _streamDone = true;
                    _reading = true;
                    return BuildResultLocked();
                }

                int n = await _stream.ReadAsync(new Memory<byte>(_buffer, _end, free), cancellationToken).ConfigureAwait(false);
                if (n <= 0)
                {
                    _streamDone = true;
                    _reading = true;
                    return BuildResultLocked();
                }

                _end += n;
                if (_end - _start >= _options.MinimumReadSize)
                {
                    _reading = true;
                    return BuildResultLocked();
                }
            }
        }

        public override void AdvanceTo(SequencePosition consumed) => AdvanceTo(consumed, consumed);

        public override void AdvanceTo(SequencePosition consumed, SequencePosition examined)
        {
            if (_completed) throw new InvalidOperationException("AdvanceTo is not allowed after reader was completed.");

            int consumedIndex = GetIndex(consumed);
            int examinedIndex = GetIndex(examined);

            if (consumedIndex < _start || consumedIndex > _end)
                throw new ArgumentOutOfRangeException("consumed");
            if (examinedIndex < consumedIndex || examinedIndex > _end)
                throw new ArgumentOutOfRangeException("examined");

            _start = consumedIndex;
            if (examinedIndex > _examined) _examined = examinedIndex;
            _reading = false;
        }

        private int GetIndex(SequencePosition position)
        {
            object? obj = position.GetObject();
            if (obj == null) return _start;
            return position.GetInteger();
        }

        public override void CancelPendingRead()
        {
            _pendingCancel = true;
        }

        public override void Complete(Exception? exception = null)
        {
            if (_completed) return;
            _completed = true;
            _completionException = exception;
            _start = 0;
            _end = 0;
            _examined = 0;
            if (!_options.LeaveOpen) _stream.Dispose();
        }
    }

    /// <summary>Fixed <see cref="ReadOnlySequence{T}"/> backed <see cref="PipeReader"/>.</summary>
    internal sealed class SequencePipeReader : PipeReader
    {
        private ReadOnlySequence<byte> _sequence;
        private bool _reading;
        private bool _completed;
        private bool _pendingCancel;

        public SequencePipeReader(ReadOnlySequence<byte> sequence)
        {
            _sequence = sequence;
        }

        public override bool TryRead(out ReadResult result)
        {
            if (_completed) throw new InvalidOperationException("Reading is not allowed after reader was completed.");
            if (_reading) throw new InvalidOperationException("Reading is already in progress.");
            if (_pendingCancel)
            {
                _pendingCancel = false;
                _reading = true;
                result = new ReadResult(ReadOnlySequence<byte>.Empty, true, true);
                return true;
            }
            _reading = true;
            result = new ReadResult(_sequence, false, true);
            return true;
        }

        public override ValueTask<ReadResult> ReadAsync(CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return ValueTask.FromCanceled<ReadResult>(cancellationToken);
            if (_completed) throw new InvalidOperationException("Reading is not allowed after reader was completed.");
            if (_reading) throw new InvalidOperationException("Reading is already in progress.");
            if (_pendingCancel)
            {
                _pendingCancel = false;
                _reading = true;
                return new ValueTask<ReadResult>(new ReadResult(ReadOnlySequence<byte>.Empty, true, true));
            }
            _reading = true;
            return new ValueTask<ReadResult>(new ReadResult(_sequence, false, true));
        }

        public override void AdvanceTo(SequencePosition consumed) => AdvanceTo(consumed, consumed);

        public override void AdvanceTo(SequencePosition consumed, SequencePosition examined)
        {
            if (_completed) throw new InvalidOperationException("AdvanceTo is not allowed after reader was completed.");
            _ = examined;
            _sequence = _sequence.Slice(consumed, _sequence.End);
            _reading = false;
        }

        public override void CancelPendingRead()
        {
            _pendingCancel = true;
        }

        public override void Complete(Exception? exception = null)
        {
            _completed = true;
            _sequence = ReadOnlySequence<byte>.Empty;
        }
    }

    /// <summary>Writes <see cref="PipeWriter"/> data into an underlying <see cref="Stream"/>.</summary>
    internal sealed class StreamPipeWriter : PipeWriter
    {
        private readonly Stream _stream;
        private readonly StreamPipeWriterOptions _options;
        private byte[] _buffer;
        private int _count;
        private bool _completed;

        public StreamPipeWriter(Stream stream, StreamPipeWriterOptions options)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            if (!stream.CanWrite) throw new ArgumentException("The stream does not support writing.", "stream");
            _stream = stream;
            _options = options ?? new StreamPipeWriterOptions();
            _buffer = new byte[_options.MinimumBufferSize];
        }

        public override bool CanGetUnflushedBytes => true;
        public override long UnflushedBytes => _count;

        public override Memory<byte> GetMemory(int sizeHint = 0)
        {
            if (_completed) throw new InvalidOperationException("Writing is not allowed after writer was completed.");
            if (sizeHint < 0) throw new ArgumentOutOfRangeException("sizeHint");
            if (sizeHint == 0) sizeHint = _options.MinimumBufferSize;
            int required = _count + sizeHint;
            if (required > _buffer.Length)
            {
                int newSize = _buffer.Length * 2;
                while (newSize < required) newSize *= 2;
                if (newSize < _options.MinimumBufferSize) newSize = _options.MinimumBufferSize;
                byte[] next = new byte[newSize];
                if (_count > 0) _buffer.AsSpan(0, _count).CopyTo(next.AsSpan(0, _count));
                _buffer = next;
            }
            return new Memory<byte>(_buffer, _count, _buffer.Length - _count);
        }

        public override Span<byte> GetSpan(int sizeHint = 0) => GetMemory(sizeHint).Span;

        public override void Advance(int bytes)
        {
            if (_completed) throw new InvalidOperationException("Writing is not allowed after writer was completed.");
            if (bytes < 0 || _count + bytes > _buffer.Length)
                throw new ArgumentOutOfRangeException("bytes");
            _count += bytes;
        }

        public override ValueTask<FlushResult> FlushAsync(CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return ValueTask.FromCanceled<FlushResult>(cancellationToken);
            if (_completed) throw new InvalidOperationException("Writing is not allowed after writer was completed.");
            return FlushCoreAsync(cancellationToken);
        }

        private async ValueTask<FlushResult> FlushCoreAsync(CancellationToken cancellationToken)
        {
            if (_count > 0)
            {
                await _stream.WriteAsync(new ReadOnlyMemory<byte>(_buffer, 0, _count), cancellationToken).ConfigureAwait(false);
                _count = 0;
            }
            return new FlushResult(false, false);
        }

        public override void CancelPendingFlush()
        {
            // Synchronous stream writes complete immediately; nothing pending to cancel.
        }

        public override void Complete(Exception? exception = null)
        {
            if (_completed) return;
            CompleteCore(exception);
        }

        public override ValueTask CompleteAsync(Exception? exception = null)
        {
            if (_completed) throw new InvalidOperationException("Writing is not allowed after writer was completed.");
            CompleteCore(exception);
            return default;
        }

        private void CompleteCore(Exception? exception)
        {
            _ = exception;
            try
            {
                if (_count > 0)
                {
                    _stream.Write(_buffer, 0, _count);
                    _count = 0;
                }
                _stream.Flush();
            }
            finally
            {
                _completed = true;
                if (!_options.LeaveOpen) _stream.Dispose();
            }
        }
    }

    internal sealed class PipeWriterAsStream : Stream
    {
        private readonly PipeWriter _writer;
        private readonly bool _leaveOpen;
        private bool _disposed;

        public PipeWriterAsStream(PipeWriter writer, bool leaveOpen)
        {
            _writer = writer;
            _leaveOpen = leaveOpen;
        }

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override void Flush() => _writer.FlushAsync().GetAwaiter().GetResult();

        public override Task FlushAsync(CancellationToken cancellationToken)
            => _writer.FlushAsync(cancellationToken).AsTask();

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count)
        {
            _writer.WriteAsync(new ReadOnlyMemory<byte>(buffer, offset, count)).GetAwaiter().GetResult();
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            byte[] tmp = buffer.ToArray();
            _writer.WriteAsync(new ReadOnlyMemory<byte>(tmp)).GetAwaiter().GetResult();
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => _writer.WriteAsync(new ReadOnlyMemory<byte>(buffer, offset, count), cancellationToken).AsTask();

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await _writer.WriteAsync(buffer, cancellationToken).ConfigureAwait(false);
        }

        public override void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (!_leaveOpen) _writer.Complete();
            base.Dispose();
        }

        public override ValueTask DisposeAsync()
        {
            if (_disposed) return default;
            _disposed = true;
            if (_leaveOpen) return default;
            return _writer.CompleteAsync();
        }
    }

    internal sealed class PipeReaderAsStream : Stream
    {
        private readonly PipeReader _reader;
        private readonly bool _leaveOpen;
        private ReadOnlySequence<byte> _current;
        private bool _hasCurrent;
        private bool _disposed;

        public PipeReaderAsStream(PipeReader reader, bool leaveOpen)
        {
            _reader = reader;
            _leaveOpen = leaveOpen;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override void Flush() { }
        public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();

        private void EnsureCurrent()
        {
            if (_hasCurrent) return;
            ReadResult result = _reader.ReadAsync().GetAwaiter().GetResult();
            if (result.IsCanceled)
            {
                _current = ReadOnlySequence<byte>.Empty;
                _hasCurrent = true;
                return;
            }
            _current = result.Buffer;
            _hasCurrent = true;
            if (_current.IsEmpty && result.IsCompleted)
            {
                _reader.AdvanceTo(_current.End);
                _hasCurrent = false;
            }
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (count == 0) return 0;
            EnsureCurrent();
            if (!_hasCurrent || _current.IsEmpty) return 0;
            int toCopy = (int)Math.Min(count, _current.Length);
            _current.Slice(0, toCopy).CopyTo(buffer.AsSpan(offset, toCopy));
            SequencePosition consumed = _current.GetPosition(toCopy);
            _reader.AdvanceTo(consumed);
            _current = _current.Slice(consumed, _current.End);
            if (_current.IsEmpty) _hasCurrent = false;
            return toCopy;
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (buffer.Length == 0) return 0;
            if (!_hasCurrent)
            {
                ReadResult result = await _reader.ReadAsync(cancellationToken).ConfigureAwait(false);
                if (result.IsCanceled) return 0;
                _current = result.Buffer;
                _hasCurrent = true;
                if (_current.IsEmpty && result.IsCompleted)
                {
                    _reader.AdvanceTo(_current.End);
                    _hasCurrent = false;
                    return 0;
                }
            }
            if (_current.IsEmpty) return 0;
            int toCopy = (int)Math.Min(buffer.Length, _current.Length);
            _current.Slice(0, toCopy).CopyTo(buffer.Span);
            SequencePosition consumed = _current.GetPosition(toCopy);
            _reader.AdvanceTo(consumed);
            _current = _current.Slice(consumed, _current.End);
            if (_current.IsEmpty) _hasCurrent = false;
            return toCopy;
        }

        public override void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (!_leaveOpen) _reader.Complete();
            base.Dispose();
        }

        public override ValueTask DisposeAsync()
        {
            if (_disposed) return default;
            _disposed = true;
            if (_leaveOpen) return default;
            return _reader.CompleteAsync();
        }
    }

    /// <summary>Stream extensions for <see cref="PipeWriter"/>.</summary>
    public static class StreamPipeExtensions
    {
        public static async Task CopyToAsync(this Stream source, PipeWriter destination, CancellationToken cancellationToken = default)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (destination == null) throw new ArgumentNullException("destination");
            byte[] buffer = new byte[81920];
            while (true)
            {
                int read = await source.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false);
                if (read <= 0) break;
                FlushResult flush = await destination.WriteAsync(new ReadOnlyMemory<byte>(buffer, 0, read), cancellationToken).ConfigureAwait(false);
                if (flush.IsCompleted || flush.IsCanceled) return;
            }
            await destination.CompleteAsync().ConfigureAwait(false);
        }
    }

    /// <summary>A <see cref="Pipe"/> combining a reader and writer (aligned with .NET 11 System.IO.Pipelines.Pipe).</summary>
    public sealed class Pipe : IDuplexPipe
    {
        private readonly PipeOptions _options;
        private PipeState _state;

        public Pipe() : this(PipeOptions.Default) { }

        public Pipe(PipeOptions options)
        {
            if (options == null) throw new ArgumentNullException("options");
            _options = options;
            _state = new PipeState(options);
            Reader = new DefaultPipeReader(_state);
            Writer = new DefaultPipeWriter(_state);
        }

        public PipeReader Reader { get; private set; }
        public PipeWriter Writer { get; private set; }

        PipeReader IDuplexPipe.Input => Reader;
        PipeWriter IDuplexPipe.Output => Writer;

        public void Reset()
        {
            PipeState old = _state;
            using (old.Sync.EnterScope())
            {
                PipeSegment? seg = old.Head;
                while (seg != null)
                {
                    PipeSegment? next = (PipeSegment?)seg.Next;
                    seg.Release();
                    seg = next;
                }
                old.Head = null;
                old.Tail = null;
                old.HeadOffset = 0;
                old.WriterCompleted = true;
                old.ReaderCompleted = true;
                old.ReaderTcs = null;
                old.WriterTcs = null;
            }
            _state = new PipeState(_options);
            Reader = new DefaultPipeReader(_state);
            Writer = new DefaultPipeWriter(_state);
        }
    }
}
