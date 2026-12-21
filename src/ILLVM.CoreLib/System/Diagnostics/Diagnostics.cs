using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace System.Diagnostics
{
    /// <summary>基于 Win32 QueryPerformanceCounter 的高精度计时器（绝对零 CRT）。</summary>
    public class Stopwatch
    {
        public static readonly long Frequency = RuntimeHelpers.QpcFreq();
        public static readonly bool IsHighResolution = true;

        private long _elapsed;
        private long _startTimestamp;
        private bool _isRunning;

        public bool IsRunning => _isRunning;

        public static long GetTimestamp() => RuntimeHelpers.QpcTicks();

        public static TimeSpan GetElapsedTime(long startingTimestamp)
            => GetElapsedTime(startingTimestamp, GetTimestamp());

        public static TimeSpan GetElapsedTime(long startingTimestamp, long endingTimestamp)
        {
            long freq = Frequency;
            if (freq <= 0) return TimeSpan.Zero;
            long delta = endingTimestamp - startingTimestamp;
            return new TimeSpan((long)((double)delta * (double)TimeSpan.TicksPerSecond / (double)freq));
        }

        public string ToString() => Elapsed.ToString();

        public static Stopwatch StartNew()
        {
            var sw = new Stopwatch();
            sw.Start();
            return sw;
        }

        public void Start()
        {
            if (!_isRunning)
            {
                _startTimestamp = GetTimestamp();
                _isRunning = true;
            }
        }

        public void Stop()
        {
            if (_isRunning)
            {
                long delta = GetTimestamp() - _startTimestamp;
                if (delta > 0) _elapsed += delta;
                _isRunning = false;
            }
        }

        public void Reset()
        {
            _elapsed = 0;
            _isRunning = false;
            _startTimestamp = 0;
        }

        public void Restart()
        {
            _elapsed = 0;
            _startTimestamp = GetTimestamp();
            _isRunning = true;
        }

        public long ElapsedTicks
        {
            get
            {
                long total = _elapsed;
                if (_isRunning)
                {
                    long delta = GetTimestamp() - _startTimestamp;
                    if (delta > 0) total += delta;
                }
                return total;
            }
        }

        public long ElapsedMilliseconds => (ElapsedTicks * 1000L) / Frequency;
        public TimeSpan Elapsed => new TimeSpan((ElapsedTicks * TimeSpan.TicksPerSecond) / Frequency);
    }

    /// <summary>指定启动进程时使用的一组值（与原版 .NET ProcessStartInfo 对齐）。</summary>
    public sealed class ProcessStartInfo
    {
        public string FileName { get; set; }
        public string Arguments { get; set; }
        public string WorkingDirectory { get; set; }
        public bool UseShellExecute { get; set; }
        public bool CreateNoWindow { get; set; }

        public ProcessStartInfo()
        {
            FileName = "";
            Arguments = "";
            WorkingDirectory = "";
        }

        public ProcessStartInfo(string fileName) : this()
        {
            FileName = fileName ?? "";
        }

        public ProcessStartInfo(string fileName, string arguments) : this(fileName)
        {
            Arguments = arguments ?? "";
        }
    }

    /// <summary>提供对本地进程的访问并能够启动和停止本地系统进程（纯 Win32 CreateProcessA，ARC 自动 RAII 关闭句柄）。</summary>
    public sealed class Process : IDisposable
    {
        private IntPtr _handle;
        private int _pid;
        private int _exitCode;
        private bool _hasExited;
        private ProcessStartInfo _startInfo;

        [DllImport("illvm_runtime", EntryPoint = "illvm_process_start")]     private static extern IntPtr NativeStart(string cmdLine, string workingDir, out int pid);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_process_wait")]  private static extern bool NativeWait(IntPtr handle, int timeoutMs, out int exitCode);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_process_kill")]  private static extern bool NativeKill(IntPtr handle);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_process_close")] private static extern void NativeClose(IntPtr handle);

        public Process()
        {
            _startInfo = new ProcessStartInfo();
        }

        public ProcessStartInfo StartInfo
        {
            get => _startInfo;
            set => _startInfo = value ?? new ProcessStartInfo();
        }

        public int Id => _pid;
        public bool HasExited => _hasExited;
        public int ExitCode => _exitCode;
        public string MachineName => ".";
        public string ProcessName => Path.GetFileNameWithoutExtension(_startInfo != null && !string.IsNullOrEmpty(_startInfo.FileName) ? _startInfo.FileName : (Environment.ProcessPath ?? string.Empty));
        public string ToString() => "System.Diagnostics.Process (" + ProcessName + ")";

        public static Process GetCurrentProcess()
        {
            var p = new Process();
            p._pid = Environment.ProcessId;
            p._startInfo.FileName = Environment.ProcessPath ?? string.Empty;
            return p;
        }

        public static Process Start(string fileName) => Start(new ProcessStartInfo(fileName));

        public static Process Start(string fileName, IEnumerable<string> arguments)
        {
            var argsList = new List<string>();
            if (arguments != null)
            {
                using var e = arguments.GetEnumerator();
                while (e.MoveNext()) argsList.Add(e.Current);
            }
            return Start(new ProcessStartInfo(fileName, string.Join(" ", argsList.ToArray())));
        }

        public void Refresh() { }
        public void Kill(bool entireProcessTree) => Kill();

        public bool Start()
        {
            if (string.IsNullOrEmpty(_startInfo.FileName))
                throw new InvalidOperationException("ProcessStartInfo.FileName must be set.");
            string cmd = string.IsNullOrEmpty(_startInfo.Arguments)
                ? _startInfo.FileName
                : (_startInfo.FileName + " " + _startInfo.Arguments);
            _handle = NativeStart(cmd, _startInfo.WorkingDirectory, out _pid);
            _hasExited = false;
            return (nint)_handle != (nint)0;
        }

        public static Process Start(ProcessStartInfo startInfo)
        {
            if (startInfo == null) throw new ArgumentNullException("startInfo");
            var p = new Process();
            p.StartInfo = startInfo;
            if (!p.Start()) throw new IOException("Failed to start process: " + startInfo.FileName);
            return p;
        }

        public static Process Start(string fileName, string arguments = "")
            => Start(new ProcessStartInfo(fileName, arguments));

        public void WaitForExit()
        {
            if ((nint)_handle == (nint)0 || _hasExited) return;
            if (NativeWait(_handle, -1, out _exitCode))
                _hasExited = true;
        }

        public bool WaitForExit(int milliseconds)
        {
            if ((nint)_handle == (nint)0) return true;
            if (_hasExited) return true;
            if (NativeWait(_handle, milliseconds, out _exitCode))
            {
                _hasExited = true;
                return true;
            }
            return false;
        }

        public void Kill()
        {
            if ((nint)_handle != (nint)0 && !_hasExited)
            {
                NativeKill(_handle);
                WaitForExit();
            }
        }

        /// <summary>便捷同步运行子进程并返回退出码。</summary>
        public static int Run(string fileName, string arguments = "")
        {
            using var p = Start(fileName, arguments);
            p.WaitForExit();
            return p.ExitCode;
        }

        public void Close() => Dispose();

        public void Dispose()
        {
            if ((nint)_handle != (nint)0)
            {
                NativeClose(_handle);
                _handle = default;
            }
        }
    }

    /// <summary>提供用于帮助调试代码的一组方法和属性。</summary>
    public static class Debug
    {
        public static void Assert(bool condition, string message = "Assertion failed.")
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        public static void WriteLine(string message) => Console.Error.WriteLine(message ?? "");
        public static void Write(string message) => Console.Error.Write(message ?? "");
    }
}
