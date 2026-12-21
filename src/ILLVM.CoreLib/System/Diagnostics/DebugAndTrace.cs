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
}
