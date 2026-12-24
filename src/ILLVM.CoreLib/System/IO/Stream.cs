using System.Threading;
using System.Threading.Tasks;

namespace System.IO
{
    /// <summary>提供字节序列的通用视图（抽象流基类，与原版 .NET 11 System.IO.Stream 对齐）。</summary>
    public abstract class Stream : IDisposable, IAsyncDisposable
    {
        public static readonly Stream Null = new NullStream();

        public abstract bool CanRead { get; }
        public abstract bool CanSeek { get; }
        public abstract bool CanWrite { get; }
        public virtual bool CanTimeout => false;
        public virtual int ReadTimeout { get => throw new InvalidOperationException("Timeouts are not supported on this stream."); set => throw new InvalidOperationException("Timeouts are not supported on this stream."); }
        public virtual int WriteTimeout { get => throw new InvalidOperationException("Timeouts are not supported on this stream."); set => throw new InvalidOperationException("Timeouts are not supported on this stream."); }
        public abstract long Length { get; }
        public abstract long Position { get; set; }

        public abstract void Flush();
        public abstract int Read(byte[] buffer, int offset, int count);
        public abstract void Write(byte[] buffer, int offset, int count);
        public abstract long Seek(long offset, SeekOrigin origin);
        public abstract void SetLength(long value);

        public virtual int Read(Span<byte> buffer)
        {
            byte[] tmp = new byte[buffer.Length];
            int n = Read(tmp, 0, tmp.Length);
            for (int i = 0; i < n; i++) buffer[i] = tmp[i];
            return n;
        }

        public virtual void Write(ReadOnlySpan<byte> buffer)
        {
            byte[] tmp = new byte[buffer.Length];
            for (int i = 0; i < buffer.Length; i++) tmp[i] = buffer[i];
            Write(tmp, 0, tmp.Length);
        }

        public void ReadExactly(byte[] buffer, int offset, int count)
        {
            int total = 0;
            while (total < count)
            {
                int n = Read(buffer, offset + total, count - total);
                if (n == 0) throw new IOException("Attempted to read past the end of the stream.");
                total += n;
            }
        }

        public void ReadExactly(Span<byte> buffer)
            => ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: true);

        public int ReadAtLeast(Span<byte> buffer, int minimumBytes, bool throwOnEndOfStream = true)
        {
            if (minimumBytes < 0 || minimumBytes > buffer.Length) throw new ArgumentOutOfRangeException("minimumBytes");
            int total = 0;
            while (total < minimumBytes)
            {
                int n = Read(buffer.Slice(total));
                if (n == 0)
                {
                    if (throwOnEndOfStream) throw new IOException("Attempted to read past the end of the stream.");
                    return total;
                }
                total += n;
            }
            return total;
        }

        public static Stream Synchronized(Stream stream)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            return stream;
        }

        public virtual int ReadByte()
        {
            byte[] one = new byte[1];
            int n = Read(one, 0, 1);
            return n == 0 ? -1 : one[0];
        }

        public virtual void WriteByte(byte value)
        {
            byte[] one = new byte[1];
            one[0] = value;
            Write(one, 0, 1);
        }

        public void CopyTo(Stream destination) => CopyTo(destination, 81920);

        public virtual void CopyTo(Stream destination, int bufferSize)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            if (bufferSize <= 0) throw new ArgumentOutOfRangeException("bufferSize");
            byte[] buf = new byte[bufferSize];
            int read;
            while ((read = Read(buf, 0, buf.Length)) > 0)
                destination.Write(buf, 0, read);
        }

        public virtual Task<int> ReadAsync(byte[] buffer, int offset, int count)
            => ReadAsync(buffer, offset, count, CancellationToken.None);

        public virtual Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<int>(cancellationToken);
            return Task.FromResult(Read(buffer, offset, count));
        }

        public virtual Task WriteAsync(byte[] buffer, int offset, int count)
            => WriteAsync(buffer, offset, count, CancellationToken.None);

        public virtual Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            Write(buffer, offset, count);
            return Task.CompletedTask;
        }

        public virtual Task FlushAsync() => FlushAsync(CancellationToken.None);

        public virtual Task FlushAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            Flush();
            return Task.CompletedTask;
        }

        public virtual Task CopyToAsync(Stream destination) => CopyToAsync(destination, 81920, CancellationToken.None);
        public virtual Task CopyToAsync(Stream destination, int bufferSize) => CopyToAsync(destination, bufferSize, CancellationToken.None);

        public virtual async Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            if (bufferSize <= 0) throw new ArgumentOutOfRangeException("bufferSize");
            byte[] buf = new byte[bufferSize];
            while (true)
            {
                int read = await ReadAsync(buf, 0, buf.Length, cancellationToken);
                if (read <= 0) break;
                await destination.WriteAsync(buf, 0, read, cancellationToken);
            }
        }

        public Task CopyToAsync(Stream destination, CancellationToken cancellationToken)
            => CopyToAsync(destination, 81920, cancellationToken);

        public virtual ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<int>(cancellationToken);
            byte[] tmp = new byte[buffer.Length];
            int n = Read(tmp, 0, tmp.Length);
            new ReadOnlySpan<byte>(tmp, 0, n).CopyTo(buffer.Span);
            return new ValueTask<int>(n);
        }

        public virtual ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled(cancellationToken);
            byte[] tmp = buffer.ToArray();
            Write(tmp, 0, tmp.Length);
            return ValueTask.CompletedTask;
        }

        public ValueTask ReadExactlyAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled(cancellationToken);
            ReadExactly(buffer.Span);
            return ValueTask.CompletedTask;
        }

        public ValueTask ReadExactlyAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled(cancellationToken);
            ReadExactly(buffer, offset, count);
            return ValueTask.CompletedTask;
        }

        public ValueTask<int> ReadAtLeastAsync(Memory<byte> buffer, int minimumBytes, bool throwOnEndOfStream = true, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<int>(cancellationToken);
            int n = ReadAtLeast(buffer.Span, minimumBytes, throwOnEndOfStream);
            return new ValueTask<int>(n);
        }

        public virtual ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }

        public virtual void Close() => Dispose();
        public virtual void Dispose() => Dispose(true);
        protected virtual void Dispose(bool disposing) { }

        private sealed class NullStream : Stream
        {
            public override bool CanRead => true;
            public override bool CanSeek => true;
            public override bool CanWrite => true;
            public override long Length => 0;
            public override long Position { get => 0; set { } }
            public override void Flush() { }
            public override int Read(byte[] buffer, int offset, int count) => 0;
            public override void Write(byte[] buffer, int offset, int count) { }
            public override long Seek(long offset, SeekOrigin origin) => 0;
            public override void SetLength(long value) { }
        }
    }
}
