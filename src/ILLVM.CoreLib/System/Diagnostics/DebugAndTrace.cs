namespace System.Diagnostics
{
    public static class Debug
    {
        public static void Assert(bool condition)
        {
            if (!condition) Fail("Assertion failed.");
        }

        public static void Assert(bool condition, string message)
        {
            if (!condition) Fail(message ?? "Assertion failed.");
        }

        public static void Assert(bool condition, string message, string detailMessage)
        {
            if (!condition) Fail((message ?? "Assertion failed.") + " " + (detailMessage ?? string.Empty));
        }

        public static void Fail(string message)
            => throw new InvalidOperationException("Debug.Fail: " + (message ?? string.Empty));

        public static void Fail(string message, string detailMessage)
            => throw new InvalidOperationException("Debug.Fail: " + (message ?? string.Empty) + " " + (detailMessage ?? string.Empty));

        public static void Write(string message) => Console.Error.Write(message ?? string.Empty);
        public static void Write(string message, string category) => Console.Error.Write((category != null ? category + ": " : "") + (message ?? string.Empty));
        public static void WriteLine(string message) => Console.Error.WriteLine(message ?? string.Empty);
        public static void WriteLine(string message, string category) => Console.Error.WriteLine((category != null ? category + ": " : "") + (message ?? string.Empty));
        public static void WriteLine(string format, params object[] args) => Console.Error.WriteLine(string.Format(format, args));
        public static void WriteIf(bool condition, string message) { if (condition) Write(message); }
        public static void WriteLineIf(bool condition, string message) { if (condition) WriteLine(message); }
    }

    public static class Trace
    {
        public static bool AutoFlush { get; set; } = true;

        public static void Assert(bool condition) => Debug.Assert(condition);
        public static void Assert(bool condition, string message) => Debug.Assert(condition, message);
        public static void Fail(string message) => Debug.Fail(message);
        public static void Write(string message) => Console.Error.Write(message ?? string.Empty);
        public static void Write(string message, string category) => Console.Error.Write((category != null ? category + ": " : "") + (message ?? string.Empty));
        public static void WriteLine(string message) => Console.Error.WriteLine(message ?? string.Empty);
        public static void WriteLine(string message, string category) => Console.Error.WriteLine((category != null ? category + ": " : "") + (message ?? string.Empty));
        public static void WriteLine(string format, params object[] args) => Console.Error.WriteLine(string.Format(format, args));
        public static void WriteIf(bool condition, string message) { if (condition) Write(message); }
        public static void WriteLineIf(bool condition, string message) { if (condition) WriteLine(message); }
        public static void TraceInformation(string message) => Console.Error.WriteLine("[INFO] " + (message ?? string.Empty));
        public static void TraceWarning(string message) => Console.Error.WriteLine("[WARN] " + (message ?? string.Empty));
        public static void TraceError(string message) => Console.Error.WriteLine("[ERROR] " + (message ?? string.Empty));
        public static void Flush() => Console.Error.Flush();
    }

    public class StackFrame
    {
        public const int OFFSET_UNKNOWN = -1;
        private readonly string _fileName;
        private readonly int _lineNumber;
        private readonly int _columnNumber;

        public StackFrame() : this(0, false) { }
        public StackFrame(bool fNeedFileInfo) : this(0, fNeedFileInfo) { }
        public StackFrame(int skipFrames) : this(skipFrames, false) { }
        public StackFrame(int skipFrames, bool fNeedFileInfo)
        {
            _fileName = null;
            _lineNumber = 0;
            _columnNumber = 0;
        }

        public StackFrame(string fileName, int lineNumber) : this(fileName, lineNumber, 0) { }
        public StackFrame(string fileName, int lineNumber, int colNumber)
        {
            _fileName = fileName;
            _lineNumber = lineNumber;
            _columnNumber = colNumber;
        }

        public virtual int GetILOffset() => OFFSET_UNKNOWN;
        public virtual int GetNativeOffset() => OFFSET_UNKNOWN;
        public virtual int GetFileLineNumber() => _lineNumber;
        public virtual int GetFileColumnNumber() => _columnNumber;
        public virtual string GetFileName() => _fileName;

        public override string ToString()
        {
            if (string.IsNullOrEmpty(_fileName))
                return "<native-frame>";
            return _fileName + ":" + _lineNumber.ToString();
        }
    }

    public class StackTrace
    {
        public const int METHODS_TO_SKIP = 0;
        private readonly StackFrame[] _frames;

        public StackTrace() : this(0, false) { }
        public StackTrace(bool fNeedFileInfo) : this(0, fNeedFileInfo) { }
        public StackTrace(int skipFrames) : this(skipFrames, false) { }
        public StackTrace(int skipFrames, bool fNeedFileInfo)
        {
            _frames = Array.Empty<StackFrame>();
        }

        public StackTrace(Exception e) : this(e, 0, false) { }
        public StackTrace(Exception e, bool fNeedFileInfo) : this(e, 0, fNeedFileInfo) { }
        public StackTrace(Exception e, int skipFrames) : this(e, skipFrames, false) { }
        public StackTrace(Exception e, int skipFrames, bool fNeedFileInfo)
        {
            _frames = Array.Empty<StackFrame>();
        }

        public StackTrace(StackFrame frame)
        {
            _frames = frame != null ? new StackFrame[] { frame } : Array.Empty<StackFrame>();
        }

        public virtual int FrameCount => _frames.Length;

        public virtual StackFrame GetFrame(int index)
        {
            if (index < 0 || index >= _frames.Length) return null;
            return _frames[index];
        }

        public virtual StackFrame[] GetFrames()
        {
            if (_frames.Length == 0) return Array.Empty<StackFrame>();
            var copy = new StackFrame[_frames.Length];
            Array.Copy(_frames, copy, _frames.Length);
            return copy;
        }

        public override string ToString()
        {
            if (_frames.Length == 0) return string.Empty;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < _frames.Length; i++)
            {
                if (i > 0) sb.Append(Environment.NewLine);
                sb.Append("   at ");
                sb.Append(_frames[i].ToString());
            }
            return sb.ToString();
        }
    }
}
