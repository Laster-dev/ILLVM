using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace System.IO
{
    /// <summary>表示可以编写一个有序字符系列的编写器（与原版 .NET System.IO.TextWriter 对齐）。</summary>
    public abstract partial class TextWriter : IDisposable, IAsyncDisposable
    {
        protected string CoreNewLine = "\r\n";

        public abstract Encoding Encoding { get; }

        public virtual string NewLine
        {
            get => CoreNewLine;
            set => CoreNewLine = value ?? "\r\n";
        }

        public virtual void Close() => Dispose();
        public virtual void Dispose() { }
        public virtual void Flush() { }

        public virtual void Write(char value) { }

        public virtual void Write(char[] buffer)
        {
            if (buffer != null) Write(buffer, 0, buffer.Length);
        }

        public virtual void Write(char[] buffer, int index, int count)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (index < 0 || count < 0 || index + count > buffer.Length)
                throw new ArgumentOutOfRangeException("count");
            for (int i = 0; i < count; i++)
                Write(buffer[index + i]);
        }

        public virtual void Write(ReadOnlySpan<char> buffer)
        {
            for (int i = 0; i < buffer.Length; i++)
                Write(buffer[i]);
        }

        public virtual void Write(string value)
        {
            if (value == null) return;
            for (int i = 0; i < value.Length; i++)
                Write(value[i]);
        }

        public virtual void Write(bool value) => Write(value ? "True" : "False");
        public virtual void Write(int value) => Write(value.ToString());
        public virtual void Write(uint value) => Write(value.ToString());
        public virtual void Write(long value) => Write(value.ToString());
        public virtual void Write(ulong value) => Write(value.ToString());
        public virtual void Write(float value) => Write(value.ToString());
        public virtual void Write(double value) => Write(value.ToString());
        public virtual void Write(decimal value) => Write(value.ToString());
        public virtual void Write(object value) { if (value != null) Write(value.ToString()); }
        public virtual void Write(string format, object arg0) => Write(string.Format(format, arg0));
        public virtual void Write(string format, object arg0, object arg1) => Write(string.Format(format, arg0, arg1));
        public virtual void Write(string format, object arg0, object arg1, object arg2) => Write(string.Format(format, arg0, arg1, arg2));
        public virtual void Write(string format, params object[] arg) => Write(string.Format(format, arg));

        public virtual void WriteLine() => Write(CoreNewLine);
        public virtual void WriteLine(char value) { Write(value); WriteLine(); }
        public virtual void WriteLine(char[] buffer) { Write(buffer); WriteLine(); }
        public virtual void WriteLine(char[] buffer, int index, int count) { Write(buffer, index, count); WriteLine(); }
        public virtual void WriteLine(ReadOnlySpan<char> buffer) { Write(buffer); WriteLine(); }
        public virtual void WriteLine(string value) { if (value != null) Write(value); WriteLine(); }
        public virtual void WriteLine(bool value) { Write(value); WriteLine(); }
        public virtual void WriteLine(int value) { Write(value); WriteLine(); }
        public virtual void WriteLine(uint value) { Write(value); WriteLine(); }
        public virtual void WriteLine(long value) { Write(value); WriteLine(); }
        public virtual void WriteLine(ulong value) { Write(value); WriteLine(); }
        public virtual void WriteLine(float value) { Write(value); WriteLine(); }
        public virtual void WriteLine(double value) { Write(value); WriteLine(); }
        public virtual void WriteLine(decimal value) { Write(value); WriteLine(); }
        public virtual void WriteLine(object value) { Write(value); WriteLine(); }
        public virtual void WriteLine(string format, object arg0) { Write(format, arg0); WriteLine(); }
        public virtual void WriteLine(string format, object arg0, object arg1) { Write(format, arg0, arg1); WriteLine(); }
        public virtual void WriteLine(string format, object arg0, object arg1, object arg2) { Write(format, arg0, arg1, arg2); WriteLine(); }
        public virtual void WriteLine(string format, params object[] arg) { Write(format, arg); WriteLine(); }

        public virtual void Write(StringBuilder value)
        {
            if (value != null) Write(value.ToString());
        }

        public virtual void WriteLine(StringBuilder value)
        {
            if (value != null) Write(value.ToString());
            WriteLine();
        }

        public virtual Task WriteAsync(char value) { Write(value); return Task.CompletedTask; }
        public virtual Task WriteAsync(string value) { Write(value); return Task.CompletedTask; }
        public virtual Task WriteAsync(char[] buffer, int index, int count) { Write(buffer, index, count); return Task.CompletedTask; }
        public virtual Task WriteAsync(ReadOnlyMemory<char> buffer, CancellationToken cancellationToken = default) { Write(buffer.Span); return Task.CompletedTask; }
        public virtual Task WriteAsync(StringBuilder value, CancellationToken cancellationToken = default) { Write(value); return Task.CompletedTask; }

        public virtual Task WriteLineAsync() { WriteLine(); return Task.CompletedTask; }
        public virtual Task WriteLineAsync(char value) { WriteLine(value); return Task.CompletedTask; }
        public virtual Task WriteLineAsync(string value) { WriteLine(value); return Task.CompletedTask; }
        public virtual Task WriteLineAsync(char[] buffer, int index, int count) { WriteLine(buffer, index, count); return Task.CompletedTask; }
        public virtual Task WriteLineAsync(ReadOnlyMemory<char> buffer, CancellationToken cancellationToken = default) { WriteLine(buffer.Span); return Task.CompletedTask; }
        public virtual Task WriteLineAsync(StringBuilder value, CancellationToken cancellationToken = default) { WriteLine(value); return Task.CompletedTask; }

        public virtual Task FlushAsync() { Flush(); return Task.CompletedTask; }
        public virtual Task FlushAsync(CancellationToken cancellationToken) { if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken); Flush(); return Task.CompletedTask; }
        public virtual ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
    }
}
