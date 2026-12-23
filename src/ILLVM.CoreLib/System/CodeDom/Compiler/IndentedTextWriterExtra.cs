#nullable enable

using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace System.CodeDom.Compiler;

public partial class IndentedTextWriter
{
    public override Task FlushAsync(CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromCanceled(cancellationToken);
        }

        return InnerWriter.FlushAsync(cancellationToken);
    }

    public override Task WriteAsync(StringBuilder? value, CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromCanceled(cancellationToken);
        }

        if (value is null)
        {
            return Task.CompletedTask;
        }

        return WriteStringBuilderAsync(value, appendNewLine: false, cancellationToken);
    }

    public override Task WriteLineAsync(StringBuilder? value, CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromCanceled(cancellationToken);
        }

        return WriteStringBuilderAsync(value, appendNewLine: true, cancellationToken);
    }

    public virtual Task WriteLineNoTabsAsync(string? s)
    {
        return InnerWriter.WriteLineAsync(s);
    }

    public override ValueTask DisposeAsync()
    {
        return InnerWriter.DisposeAsync();
    }

    public override void Write(string format, params ReadOnlySpan<object?> arg)
    {
        if (arg.Length == 0)
        {
            Write(format);
            return;
        }

        object?[] boxed = new object?[arg.Length];
        for (int i = 0; i < arg.Length; i++)
        {
            boxed[i] = arg[i];
        }

        Write(string.Format(FormatProvider, format, boxed));
    }

    public override void WriteLine(string format, params ReadOnlySpan<object?> arg)
    {
        if (arg.Length == 0)
        {
            WriteLine(format);
            return;
        }

        object?[] boxed = new object?[arg.Length];
        for (int i = 0; i < arg.Length; i++)
        {
            boxed[i] = arg[i];
        }

        WriteLine(string.Format(FormatProvider, format, boxed));
    }

    private async Task WriteStringBuilderAsync(
        StringBuilder? value,
        bool appendNewLine,
        CancellationToken cancellationToken)
    {
        if (value is not null && value.Length > 0)
        {
            await OutputTabsAsync(cancellationToken).ConfigureAwait(false);
            await InnerWriter.WriteAsync(value, cancellationToken).ConfigureAwait(false);
        }

        if (appendNewLine)
        {
            await InnerWriter.WriteLineAsync().ConfigureAwait(false);
        }
    }
}