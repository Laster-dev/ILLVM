#nullable enable

using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Text;

namespace System
{
    public class AccessViolationException : SystemException
    {
        public AccessViolationException()
            : base("Attempted to read or write protected memory. This is often an indication that other memory is corrupt.")
        {
            HResult = unchecked((int)0x80004003);
        }

        public AccessViolationException(string? message)
            : base(message)
        {
            HResult = unchecked((int)0x80004003);
        }

        public AccessViolationException(string? message, Exception? innerException)
            : base(message, innerException)
        {
            HResult = unchecked((int)0x80004003);
        }
    }

    public static partial class AppContext
    {
        private static readonly object s_dataLock = new object();
        private static readonly Dictionary<string, object?> s_data = new Dictionary<string, object?>();

        public static string? TargetFrameworkName => ".NETCoreApp,Version=v11.0";

        public static void SetData(string name, object? data)
        {
            if (name is null)
            {
                throw new ArgumentNullException(nameof(name));
            }

            lock (s_dataLock)
            {
                s_data[name] = data;
            }
        }
    }

    public partial class AggregateException : Exception
    {
        public AggregateException(string? message)
            : base(message ?? "One or more errors occurred.")
        {
            _innerExceptions = Array.Empty<Exception>();
        }

        public AggregateException(string? message, Exception innerException)
            : base(message ?? "One or more errors occurred.", innerException)
        {
            if (innerException is null)
            {
                throw new ArgumentNullException(nameof(innerException));
            }

            _innerExceptions = new Exception[] { innerException };
        }

        public override string Message
        {
            get
            {
                if (_innerExceptions.Length == 0)
                {
                    return base.Message;
                }

                var sb = new StringBuilder(base.Message);
                for (int i = 0; i < _innerExceptions.Length; i++)
                {
                    sb.Append(" (");
                    sb.Append(_innerExceptions[i].Message);
                    sb.Append(')');
                }

                return sb.ToString();
            }
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.Append(base.ToString());

            for (int i = 0; i < _innerExceptions.Length; i++)
            {
                sb.AppendLine();
                sb.Append("---> (Inner Exception #");
                sb.Append(i);
                sb.Append(") ");
                sb.Append(_innerExceptions[i].ToString());
                sb.Append("<---");
            }

            return sb.ToString();
        }
    }
}

namespace System.Diagnostics.SymbolStore
{
    public interface ISymbolDocumentWriter
    {
        void SetCheckSum(Guid algorithmId, byte[] checkSum);
        void SetSource(byte[] source);
    }
}

namespace System.Diagnostics
{
    public static partial class Debug
    {
        private static readonly object s_lock = new object();
        private static bool s_autoFlush;
        private static int s_indentLevel;
        private static int s_indentSize = 4;

        public static bool AutoFlush
        {
            get => s_autoFlush;
            set => s_autoFlush = value;
        }

        public static int IndentLevel
        {
            get => s_indentLevel;
            set => s_indentLevel = value < 0 ? 0 : value;
        }

        public static int IndentSize
        {
            get => s_indentSize;
            set => s_indentSize = value < 0 ? 0 : value;
        }

        public static void Close()
        {
            Flush();
        }

        public static void Flush()
        {
            // Zero-CRT / zero-GC CoreLib hook: no-op unless backed by a listener.
        }

        public static void Indent()
        {
            lock (s_lock)
            {
                if (s_indentLevel < int.MaxValue)
                {
                    s_indentLevel++;
                }
            }
        }

        public static void Unindent()
        {
            lock (s_lock)
            {
                if (s_indentLevel > 0)
                {
                    s_indentLevel--;
                }
            }
        }

        [Conditional("DEBUG")]
        public static void Print(string? message)
        {
            WriteLine(message);
        }

        [Conditional("DEBUG")]
        public static void Print(string format, params object?[] args)
        {
            WriteLine(string.Format(format, args));
        }

        [Conditional("DEBUG")]
        public static void Assert(bool condition, string? message, string? detailMessage, params object?[] args)
        {
            if (condition)
            {
                return;
            }

            string formattedMessage = message ?? string.Empty;
            string formattedDetail = args.Length == 0
                ? (detailMessage ?? string.Empty)
                : string.Format(detailMessage ?? string.Empty, args);

            WriteLine(formattedDetail.Length == 0
                ? $"Assert Failed: {formattedMessage}"
                : $"Assert Failed: {formattedMessage} - {formattedDetail}");

            if (s_autoFlush)
            {
                Flush();
            }
        }

        [Conditional("DEBUG")]
        public static void Write(object? value)
        {
            Write(value?.ToString());
        }

        [Conditional("DEBUG")]
        public static void Write(object? value, string? category)
        {
            Write(FormatCategory(category, value?.ToString()));
        }

        [Conditional("DEBUG")]
        public static void WriteIf(bool condition, object? value)
        {
            if (condition)
            {
                Write(value);
            }
        }

        [Conditional("DEBUG")]
        public static void WriteIf(bool condition, object? value, string? category)
        {
            if (condition)
            {
                Write(value, category);
            }
        }

        [Conditional("DEBUG")]
        public static void WriteIf(bool condition, string? message, string? category)
        {
            if (condition)
            {
                Write(FormatCategory(category, message));
            }
        }

        [Conditional("DEBUG")]
        public static void WriteLine(object? value)
        {
            WriteLine(value?.ToString());
        }

        [Conditional("DEBUG")]
        public static void WriteLine(object? value, string? category)
        {
            WriteLine(FormatCategory(category, value?.ToString()));
        }

        [Conditional("DEBUG")]
        public static void WriteLineIf(bool condition, object? value)
        {
            if (condition)
            {
                WriteLine(value);
            }
        }

        [Conditional("DEBUG")]
        public static void WriteLineIf(bool condition, object? value, string? category)
        {
            if (condition)
            {
                WriteLine(value, category);
            }
        }

        [Conditional("DEBUG")]
        public static void WriteLineIf(bool condition, string? message, string? category)
        {
            if (condition)
            {
                WriteLine(FormatCategory(category, message));
            }
        }

        [Conditional("DEBUG")]
        public static void Assert(
            bool condition,
            [System.Runtime.CompilerServices.InterpolatedStringHandlerArgument("condition")] ref AssertInterpolatedStringHandler message)
        {
            if (!condition)
            {
                WriteLine($"Assert Failed: {message.ToStringAndClear()}");
                if (s_autoFlush)
                {
                    Flush();
                }
            }
        }

        [Conditional("DEBUG")]
        public static void Assert(
            bool condition,
            [System.Runtime.CompilerServices.InterpolatedStringHandlerArgument("condition")] ref AssertInterpolatedStringHandler message,
            [System.Runtime.CompilerServices.InterpolatedStringHandlerArgument("condition")] ref AssertInterpolatedStringHandler detailMessage)
        {
            if (!condition)
            {
                string msg = message.ToStringAndClear();
                string detail = detailMessage.ToStringAndClear();
                WriteLine(detail.Length == 0
                    ? $"Assert Failed: {msg}"
                    : $"Assert Failed: {msg} - {detail}");

                if (s_autoFlush)
                {
                    Flush();
                }
            }
        }

        [Conditional("DEBUG")]
        public static void WriteIf(bool condition, ref WriteIfInterpolatedStringHandler message)
        {
            if (condition && message.IsEnabled)
            {
                Write(message.ToStringAndClear());
            }
        }

        [Conditional("DEBUG")]
        public static void WriteIf(bool condition, ref WriteIfInterpolatedStringHandler message, string? category)
        {
            if (condition && message.IsEnabled)
            {
                Write(FormatCategory(category, message.ToStringAndClear()));
            }
        }

        [Conditional("DEBUG")]
        public static void WriteLineIf(bool condition, ref WriteIfInterpolatedStringHandler message)
        {
            if (condition && message.IsEnabled)
            {
                WriteLine(message.ToStringAndClear());
            }
        }

        [Conditional("DEBUG")]
        public static void WriteLineIf(bool condition, ref WriteIfInterpolatedStringHandler message, string? category)
        {
            if (condition && message.IsEnabled)
            {
                WriteLine(FormatCategory(category, message.ToStringAndClear()));
            }
        }

        private static string FormatCategory(string? category, string? message)
        {
            if (string.IsNullOrEmpty(category))
            {
                return message ?? string.Empty;
            }

            return $"{category}: {message}";
        }

        [InterpolatedStringHandler]
        public ref struct AssertInterpolatedStringHandler
        {
            private StringBuilder? _builder;
            private readonly bool _enabled;

            public AssertInterpolatedStringHandler(int literalLength, int formattedCount, bool condition, out bool shouldAppend)
            {
                _enabled = !condition;
                shouldAppend = _enabled;
                if (_enabled)
                {
                    _builder = new StringBuilder(literalLength + formattedCount * 8);
                }
            }

            public void AppendLiteral(string value)
            {
                if (_enabled)
                {
                    _builder?.Append(value);
                }
            }

            public void AppendFormatted<T>(T value)
            {
                if (_enabled)
                {
                    _builder?.Append(value);
                }
            }

            public void AppendFormatted<T>(T value, string? format)
            {
                if (_enabled)
                {
                    if (value is IFormattable formattable)
                    {
                        _builder?.Append(formattable.ToString(format, null));
                    }
                    else
                    {
                        _builder?.Append(value);
                    }
                }
            }

            internal string ToStringAndClear()
            {
                string result = _builder?.ToString() ?? string.Empty;
                _builder = null;
                return result;
            }
        }

        [InterpolatedStringHandler]
        public ref struct WriteIfInterpolatedStringHandler
        {
            private StringBuilder? _builder;
            internal readonly bool IsEnabled;

            public WriteIfInterpolatedStringHandler(int literalLength, int formattedCount, bool condition, out bool shouldAppend)
            {
                IsEnabled = condition;
                shouldAppend = condition;
                if (condition)
                {
                    _builder = new StringBuilder(literalLength + formattedCount * 8);
                }
            }

            public void AppendLiteral(string value)
            {
                if (IsEnabled)
                {
                    _builder?.Append(value);
                }
            }

            public void AppendFormatted<T>(T value)
            {
                if (IsEnabled)
                {
                    _builder?.Append(value);
                }
            }

            public void AppendFormatted<T>(T value, string? format)
            {
                if (IsEnabled)
                {
                    if (value is IFormattable formattable)
                    {
                        _builder?.Append(formattable.ToString(format, null));
                    }
                    else
                    {
                        _builder?.Append(value);
                    }
                }
            }

            internal string ToStringAndClear()
            {
                string result = _builder?.ToString() ?? string.Empty;
                _builder = null;
                return result;
            }
        }
    }
}