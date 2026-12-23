// IndentedTextWriter.cs
#nullable enable

using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace System.CodeDom.Compiler
{
    public partial class IndentedTextWriter : TextWriter
    {
        public const string DefaultTabString = "    ";

        private readonly TextWriter _writer;
        private readonly string _tabString;
        private int _indentLevel;
        private bool _tabsPending;
        private string? _tabStringCache;

        public IndentedTextWriter(TextWriter writer)
            : this(writer, DefaultTabString)
        {
        }

        public IndentedTextWriter(TextWriter writer, string tabString)
            : base()
        {
            _writer = writer ?? throw new ArgumentNullException(nameof(writer));
            _tabString = tabString ?? DefaultTabString;
            _indentLevel = 0;
            _tabsPending = false;
        }

        public override Encoding Encoding => _writer.Encoding;

        public override IFormatProvider FormatProvider => CultureInfo.InvariantCulture;

        public override string NewLine
        {
            get => _writer.NewLine;
            set => _writer.NewLine = value;
        }

        public int Indent
        {
            get => _indentLevel;
            set => _indentLevel = value < 0 ? 0 : value;
        }

        public TextWriter InnerWriter => _writer;

        internal bool TabsPending
        {
            get => _tabsPending;
            set => _tabsPending = value;
        }

        public override void Close() => _writer.Close();

        public override void Flush() => _writer.Flush();

        public override Task FlushAsync() => _writer.FlushAsync();

        protected virtual void OutputTabs()
        {
            if (!_tabsPending)
            {
                return;
            }

            if (_indentLevel > 0)
            {
                if (_tabString.Length == 0)
                {
                    _tabsPending = false;
                    return;
                }

                if (_tabString == DefaultTabString && _indentLevel <= 8)
                {
                    int spaces = _indentLevel * 4;
                    _writer.Write("                                ".AsSpan(0, spaces));
                }
                else
                {
                    string cache = _tabStringCache ??= BuildTabCache();
                    for (int i = 0; i < _indentLevel; i++)
                    {
                        _writer.Write(_tabString);
                    }
                    _ = cache;
                }
            }

            _tabsPending = false;
        }

        private string BuildTabCache()
        {
            if (_indentLevel <= 0 || _tabString.Length == 0)
            {
                return string.Empty;
            }

            var sb = new StringBuilder(_tabString.Length * _indentLevel);
            for (int i = 0; i < _indentLevel; i++)
            {
                sb.Append(_tabString);
            }
            return sb.ToString();
        }

        public override void Write(string? s)
        {
            OutputTabs();
            _writer.Write(s);
        }

        public override void Write(bool value)
        {
            OutputTabs();
            _writer.Write(value);
        }

        public override void Write(char value)
        {
            OutputTabs();
            _writer.Write(value);
        }

        public override void Write(char[]? buffer)
        {
            OutputTabs();
            _writer.Write(buffer);
        }

        public override void Write(char[] buffer, int index, int count)
        {
            OutputTabs();
            _writer.Write(buffer, index, count);
        }

        public override void Write(ReadOnlySpan<char> buffer)
        {
            OutputTabs();
            _writer.Write(buffer);
        }

        public override void Write(double value)
        {
            OutputTabs();
            _writer.Write(value);
        }

        public override void Write(float value)
        {
            OutputTabs();
            _writer.Write(value);
        }

        public override void Write(int value)
        {
            OutputTabs();
            _writer.Write(value);
        }

        public override void Write(long value)
        {
            OutputTabs();
            _writer.Write(value);
        }

        public override void Write(object? value)
        {
            OutputTabs();
            _writer.Write(value);
        }

        public override void Write(string format, object? arg0)
        {
            OutputTabs();
            _writer.Write(format, arg0);
        }

        public override void Write(string format, object? arg0, object? arg1)
        {
            OutputTabs();
            _writer.Write(format, arg0, arg1);
        }

        public override void Write(string format, object? arg0, object? arg1, object? arg2)
        {
            OutputTabs();
            _writer.Write(format, arg0, arg1, arg2);
        }

        public override void Write(string format, params object?[] arg)
        {
            OutputTabs();
            _writer.Write(format, arg);
        }

        public override void Write(uint value)
        {
            OutputTabs();
            _writer.Write(value);
        }

        public override void Write(ulong value)
        {
            OutputTabs();
            _writer.Write(value);
        }

        public void WriteLineNoTabs(string? s)
        {
            _writer.WriteLine(s);
            _tabsPending = true;
        }

        public override void WriteLine()
        {
            OutputTabs();
            _writer.WriteLine();
            _tabsPending = true;
        }

        public override void WriteLine(string? s)
        {
            OutputTabs();
            _writer.WriteLine(s);
            _tabsPending = true;
        }

        public override void WriteLine(bool value)
        {
            OutputTabs();
            _writer.WriteLine(value);
            _tabsPending = true;
        }

        public override void WriteLine(char value)
        {
            OutputTabs();
            _writer.WriteLine(value);
            _tabsPending = true;
        }

        public override void WriteLine(char[]? buffer)
        {
            OutputTabs();
            _writer.WriteLine(buffer);
            _tabsPending = true;
        }

        public override void WriteLine(char[] buffer, int index, int count)
        {
            OutputTabs();
            _writer.WriteLine(buffer, index, count);
            _tabsPending = true;
        }

        public override void WriteLine(ReadOnlySpan<char> buffer)
        {
            OutputTabs();
            _writer.WriteLine(buffer);
            _tabsPending = true;
        }

        public override void WriteLine(double value)
        {
            OutputTabs();
            _writer.WriteLine(value);
            _tabsPending = true;
        }

        public override void WriteLine(float value)
        {
            OutputTabs();
            _writer.WriteLine(value);
            _tabsPending = true;
        }

        public override void WriteLine(int value)
        {
            OutputTabs();
            _writer.WriteLine(value);
            _tabsPending = true;
        }

        public override void WriteLine(long value)
        {
            OutputTabs();
            _writer.WriteLine(value);
            _tabsPending = true;
        }

        public override void WriteLine(object? value)
        {
            OutputTabs();
            _writer.WriteLine(value);
            _tabsPending = true;
        }

        public override void WriteLine(string format, object? arg0)
        {
            OutputTabs();
            _writer.WriteLine(format, arg0);
            _tabsPending = true;
        }

        public override void WriteLine(string format, object? arg0, object? arg1)
        {
            OutputTabs();
            _writer.WriteLine(format, arg0, arg1);
            _tabsPending = true;
        }

        public override void WriteLine(string format, object? arg0, object? arg1, object? arg2)
        {
            OutputTabs();
            _writer.WriteLine(format, arg0, arg1, arg2);
            _tabsPending = true;
        }

        public override void WriteLine(string format, params object?[] arg)
        {
            OutputTabs();
            _writer.WriteLine(format, arg);
            _tabsPending = true;
        }

        public override void WriteLine(uint value)
        {
            OutputTabs();
            _writer.WriteLine(value);
            _tabsPending = true;
        }

        public override void WriteLine(ulong value)
        {
            OutputTabs();
            _writer.WriteLine(value);
            _tabsPending = true;
        }

        public override async Task WriteAsync(char value)
        {
            await OutputTabsAsync().ConfigureAwait(false);
            await _writer.WriteAsync(value).ConfigureAwait(false);
        }

        public override async Task WriteAsync(string? value)
        {
            await OutputTabsAsync().ConfigureAwait(false);
            await _writer.WriteAsync(value).ConfigureAwait(false);
        }

        public override async Task WriteAsync(char[] buffer, int index, int count)
        {
            await OutputTabsAsync().ConfigureAwait(false);
            await _writer.WriteAsync(buffer, index, count).ConfigureAwait(false);
        }

        public override async Task WriteAsync(ReadOnlyMemory<char> buffer, CancellationToken cancellationToken = default)
        {
            await OutputTabsAsync(cancellationToken).ConfigureAwait(false);
            await _writer.WriteAsync(buffer, cancellationToken).ConfigureAwait(false);
        }

        public override async Task WriteLineAsync()
        {
            await OutputTabsAsync().ConfigureAwait(false);
            await _writer.WriteLineAsync().ConfigureAwait(false);
            _tabsPending = true;
        }

        public override async Task WriteLineAsync(char value)
        {
            await OutputTabsAsync().ConfigureAwait(false);
            await _writer.WriteLineAsync(value).ConfigureAwait(false);
            _tabsPending = true;
        }

        public override async Task WriteLineAsync(string? value)
        {
            await OutputTabsAsync().ConfigureAwait(false);
            await _writer.WriteLineAsync(value).ConfigureAwait(false);
            _tabsPending = true;
        }

        public override async Task WriteLineAsync(char[] buffer, int index, int count)
        {
            await OutputTabsAsync().ConfigureAwait(false);
            await _writer.WriteLineAsync(buffer, index, count).ConfigureAwait(false);
            _tabsPending = true;
        }

        public override async Task WriteLineAsync(ReadOnlyMemory<char> buffer, CancellationToken cancellationToken = default)
        {
            await OutputTabsAsync(cancellationToken).ConfigureAwait(false);
            await _writer.WriteLineAsync(buffer, cancellationToken).ConfigureAwait(false);
            _tabsPending = true;
        }

        private Task OutputTabsAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            OutputTabs();
            return Task.CompletedTask;
        }

        public new void Dispose()
        {
            _writer.Dispose();
            base.Dispose();
        }
    }
}
