using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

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

        public override string ToString() => Elapsed.ToString();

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
        public bool RedirectStandardInput { get; set; }
        public bool RedirectStandardOutput { get; set; }
        public bool RedirectStandardError { get; set; }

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

    /// <summary>包装子进程匿名管道句柄的流（纯 Win32 匿名管道，零 CRT）。</summary>
    internal sealed class AnonymousPipeStream : Stream
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_pipe_read")]  private static extern int NativeRead(IntPtr handle, byte[] buffer, int offset, int count);
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_pipe_write")] private static extern int NativeWrite(IntPtr handle, byte[] buffer, int offset, int count);
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_pipe_close")] private static extern void NativeClose(IntPtr handle);

        private IntPtr _handle;
        private readonly bool _canRead;
        private readonly bool _canWrite;
        private bool _disposed;

        internal AnonymousPipeStream(IntPtr handle, bool canRead, bool canWrite)
        {
            _handle = handle;
            _canRead = canRead;
            _canWrite = canWrite;
        }

        public override bool CanRead => !_disposed && _canRead;
        public override bool CanWrite => !_disposed && _canWrite;
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException("AnonymousPipeStream does not support seeking.");
        public override long Position
        {
            get => throw new NotSupportedException("AnonymousPipeStream does not support seeking.");
            set => throw new NotSupportedException("AnonymousPipeStream does not support seeking.");
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException("AnonymousPipeStream does not support seeking.");
        public override void SetLength(long value) => throw new NotSupportedException("AnonymousPipeStream does not support seeking.");

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_disposed) throw new ObjectDisposedException("AnonymousPipeStream");
            if (!_canRead) throw new NotSupportedException("Stream does not support reading.");
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (offset < 0) throw new ArgumentOutOfRangeException("offset");
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            if (offset > buffer.Length - count) throw new ArgumentException("Offset and length were out of bounds for the array.");
            if (count == 0) return 0;

            int n = NativeRead(_handle, buffer, offset, count);
            if (n < 0) throw new IOException("Failed to read from process pipe.");
            return n;
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (_disposed) throw new ObjectDisposedException("AnonymousPipeStream");
            if (!_canWrite) throw new NotSupportedException("Stream does not support writing.");
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (offset < 0) throw new ArgumentOutOfRangeException("offset");
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            if (offset > buffer.Length - count) throw new ArgumentException("Offset and length were out of bounds for the array.");
            if (count == 0) return;

            int n = NativeWrite(_handle, buffer, offset, count);
            if (n < 0) throw new IOException("Failed to write to process pipe.");
        }

        public override void Flush()
        {
            // 匿名管道每次 Write 直接进入内核管道缓冲区；不调用 FlushFileBuffers 以避免对端未读取时死锁。
        }

        public override void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                if ((nint)_handle != (nint)0)
                {
                    NativeClose(_handle);
                    _handle = default;
                }
            }
            base.Dispose();
        }
    }

    public enum ProcessPriorityClass
    {
        Normal = 0x20,
        Idle = 0x40,
        High = 0x80,
        RealTime = 0x100,
        BelowNormal = 0x4000,
        AboveNormal = 0x8000
    }

    public sealed class ProcessThread
    {
        public int Id { get; }
        public int BasePriority { get; }
        public int CurrentPriority => BasePriority;
        internal ProcessThread(int id, int basePriority) { Id = id; BasePriority = basePriority; }
    }

    public sealed class ProcessThreadCollection : IEnumerable<ProcessThread>
    {
        private readonly List<ProcessThread> _items;
        public ProcessThreadCollection(ProcessThread[] processThreads)
        {
            _items = processThreads != null ? new List<ProcessThread>(processThreads) : new List<ProcessThread>();
        }
        public int Count => _items.Count;
        public ProcessThread this[int index] => _items[index];
        public int Add(ProcessThread thread) { _items.Add(thread); return _items.Count - 1; }
        public void Insert(int index, ProcessThread thread) => _items.Insert(index, thread);
        public void Remove(ProcessThread thread) => _items.Remove(thread);
        public bool Contains(ProcessThread thread) => _items.Contains(thread);
        public int IndexOf(ProcessThread thread) => _items.IndexOf(thread);
        public void CopyTo(ProcessThread[] array, int index) => _items.CopyTo(array, index);
        public IEnumerator<ProcessThread> GetEnumerator() => _items.GetEnumerator();
    }

    public sealed class ProcessModule
    {
        public string ModuleName { get; }
        public string FileName { get; }
        public IntPtr BaseAddress { get; }
        public int ModuleMemorySize { get; }
        public IntPtr EntryPointAddress { get; }
        internal ProcessModule(string moduleName, string fileName, IntPtr baseAddress, int moduleMemorySize)
        {
            ModuleName = moduleName ?? string.Empty;
            FileName = fileName ?? string.Empty;
            BaseAddress = baseAddress;
            ModuleMemorySize = moduleMemorySize;
        }
        public override string ToString() => ModuleName;
    }

    public sealed class ProcessModuleCollection : IEnumerable<ProcessModule>
    {
        private readonly ProcessModule[] _items;
        public ProcessModuleCollection(ProcessModule[] processModules) { _items = processModules ?? Array.Empty<ProcessModule>(); }
        public int Count => _items.Length;
        public ProcessModule this[int index] => _items[index];
        public bool Contains(ProcessModule module) => IndexOf(module) >= 0;
        public int IndexOf(ProcessModule module)
        {
            for (int i = 0; i < _items.Length; i++)
                if (ReferenceEquals(_items[i], module)) return i;
            return -1;
        }
        public void CopyTo(ProcessModule[] array, int index) => Array.Copy(_items, 0, array, index, _items.Length);
        public IEnumerator<ProcessModule> GetEnumerator() => ((IEnumerable<ProcessModule>)_items).GetEnumerator();
    }

    /// <summary>提供对本地进程的访问并能够启动和停止本地系统进程（纯 Win32 CreateProcess，ARC 自动 RAII 关闭句柄）。</summary>
    public sealed class Process : IDisposable
    {
        private IntPtr _handle;
        private int _pid;
        private int _exitCode;
        private bool _hasExited;
        private string _processName;
        private ProcessStartInfo _startInfo;
        private StreamWriter _standardInput;
        private StreamReader _standardOutput;
        private StreamReader _standardError;

        [DllImport("illvm_runtime", EntryPoint = "illvm_process_start")]
        private static extern IntPtr NativeStart(string cmdLine, string workingDir, out int pid);
        [DllImport("illvm_runtime", EntryPoint = "illvm_process_start_redirected")]
        private static extern IntPtr NativeStartRedirected(
            string cmdLine, string workingDir,
            int redirectIn, int redirectOut, int redirectErr,
            out int pid, out IntPtr stdinWrite, out IntPtr stdoutRead, out IntPtr stderrRead);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_process_wait")]  private static extern bool NativeWait(IntPtr handle, int timeoutMs, out int exitCode);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_process_kill")]  private static extern bool NativeKill(IntPtr handle);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_process_close")] private static extern void NativeClose(IntPtr handle);
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_enum_create")]   private static extern long NativeEnumCreate();
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_enum_count")]    private static extern int NativeEnumCount(long snap);
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_enum_get_pid")]  private static extern int NativeEnumGetPid(long snap, int idx);
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_enum_get_name")] private static extern string NativeEnumGetName(long snap, int idx);
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_enum_free")]     private static extern void NativeEnumFree(long snap);
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_get_memory")]    private static extern int NativeGetMemory(int pid, out long workingSet, out long privateBytes, out long peakWorkingSet);
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_get_times")]     private static extern int NativeGetTimes(int pid, out long startTicksUtc, out long totalCpuTicks);
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_threads_create")]      private static extern long NativeThreadsCreate(int pid);
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_threads_count")]       private static extern int NativeThreadsCount(long snap);
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_threads_get_tid")]     private static extern int NativeThreadsGetTid(long snap, int idx);
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_threads_get_priority")]private static extern int NativeThreadsGetPriority(long snap, int idx);
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_threads_free")]        private static extern void NativeThreadsFree(long snap);
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_modules_create")]      private static extern long NativeModulesCreate(int pid);
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_modules_count")]       private static extern int NativeModulesCount(long snap);
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_modules_get_base")]    private static extern long NativeModulesGetBase(long snap, int idx);
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_modules_get_size")]    private static extern int NativeModulesGetSize(long snap, int idx);
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_modules_get_name")]    private static extern string NativeModulesGetName(long snap, int idx);
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_modules_get_path")]    private static extern string NativeModulesGetPath(long snap, int idx);
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_modules_free")]        private static extern void NativeModulesFree(long snap);
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_get_priority_class")]  private static extern int NativeGetPriorityClass(int pid);
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_set_priority_class")]  private static extern int NativeSetPriorityClass(int pid, int priClass);
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_get_affinity")]        private static extern long NativeGetAffinity(int pid);
        [DllImport("illvm_runtime", EntryPoint = "illvm_proc_set_affinity")]        private static extern int NativeSetAffinity(int pid, long mask);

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
        public string ProcessName => _processName != null
            ? _processName
            : Path.GetFileNameWithoutExtension(_startInfo != null && !string.IsNullOrEmpty(_startInfo.FileName) ? _startInfo.FileName : (Environment.ProcessPath ?? string.Empty));
        public long WorkingSet64 => NativeGetMemory(_pid, out long ws, out _, out _) != 0 ? ws : 0L;
        public long PrivateMemorySize64 => NativeGetMemory(_pid, out _, out long priv, out _) != 0 ? priv : 0L;
        public long VirtualMemorySize64 => PrivateMemorySize64;
        public long PeakWorkingSet64 => NativeGetMemory(_pid, out _, out _, out long peak) != 0 ? peak : 0L;
        public DateTime StartTime => (NativeGetTimes(_pid, out long startTicksUtc, out _) != 0 && startTicksUtc > 0)
            ? new DateTime(startTicksUtc, DateTimeKind.Utc).ToLocalTime()
            : DateTime.MinValue;
        public TimeSpan TotalProcessorTime => (NativeGetTimes(_pid, out _, out long totalCpuTicks) != 0 && totalCpuTicks >= 0)
            ? new TimeSpan(totalCpuTicks)
            : TimeSpan.Zero;
        public ProcessPriorityClass PriorityClass
        {
            get => (ProcessPriorityClass)NativeGetPriorityClass(_pid);
            set => NativeSetPriorityClass(_pid, (int)value);
        }
        public IntPtr ProcessorAffinity
        {
            get => (IntPtr)(nint)NativeGetAffinity(_pid);
            set => NativeSetAffinity(_pid, (long)(nint)value);
        }
        public ProcessThreadCollection Threads
        {
            get
            {
                long snap = NativeThreadsCreate(_pid);
                if (snap == 0) return new ProcessThreadCollection(Array.Empty<ProcessThread>());
                try
                {
                    int count = NativeThreadsCount(snap);
                    var arr = new ProcessThread[count];
                    for (int i = 0; i < count; i++)
                        arr[i] = new ProcessThread(NativeThreadsGetTid(snap, i), NativeThreadsGetPriority(snap, i));
                    return new ProcessThreadCollection(arr);
                }
                finally { NativeThreadsFree(snap); }
            }
        }
        public ProcessModuleCollection Modules
        {
            get
            {
                long snap = NativeModulesCreate(_pid);
                if (snap == 0) return new ProcessModuleCollection(Array.Empty<ProcessModule>());
                try
                {
                    int count = NativeModulesCount(snap);
                    var arr = new ProcessModule[count];
                    for (int i = 0; i < count; i++)
                        arr[i] = new ProcessModule(NativeModulesGetName(snap, i), NativeModulesGetPath(snap, i), (IntPtr)(nint)NativeModulesGetBase(snap, i), NativeModulesGetSize(snap, i));
                    return new ProcessModuleCollection(arr);
                }
                finally { NativeModulesFree(snap); }
            }
        }
        public ProcessModule MainModule
        {
            get
            {
                ProcessModuleCollection mods = Modules;
                return mods.Count > 0 ? mods[0] : null;
            }
        }
        public StreamWriter StandardInput => _standardInput ?? throw new InvalidOperationException("StandardInput has not been redirected.");
        public StreamReader StandardOutput => _standardOutput ?? throw new InvalidOperationException("StandardOutput has not been redirected.");
        public StreamReader StandardError => _standardError ?? throw new InvalidOperationException("StandardError has not been redirected.");
        public override string ToString() => "System.Diagnostics.Process (" + ProcessName + ")";

        private static Process CreateFromSnapshot(int pid, string name)
        {
            var p = new Process();
            p._pid = pid;
            p._processName = name ?? string.Empty;
            return p;
        }

        public static Process GetCurrentProcess()
        {
            var p = new Process();
            p._pid = Environment.ProcessId;
            p._startInfo.FileName = Environment.ProcessPath ?? string.Empty;
            return p;
        }

        public static Process[] GetProcesses()
        {
            long snap = NativeEnumCreate();
            if (snap == 0) return new Process[0];
            try
            {
                int count = NativeEnumCount(snap);
                if (count <= 0) return new Process[0];
                var result = new Process[count];
                for (int i = 0; i < count; i++)
                {
                    int pid = NativeEnumGetPid(snap, i);
                    string name = NativeEnumGetName(snap, i);
                    result[i] = CreateFromSnapshot(pid, name);
                }
                return result;
            }
            finally
            {
                NativeEnumFree(snap);
            }
        }

        public static bool TryGetProcessById(int processId, out Process process)
        {
            process = null;
            if (processId < 0) return false;
            long snap = NativeEnumCreate();
            if (snap == 0) return false;
            try
            {
                int count = NativeEnumCount(snap);
                for (int i = 0; i < count; i++)
                {
                    if (NativeEnumGetPid(snap, i) == processId)
                    {
                        string name = NativeEnumGetName(snap, i);
                        process = CreateFromSnapshot(processId, name);
                        return true;
                    }
                }
                return false;
            }
            finally
            {
                NativeEnumFree(snap);
            }
        }

        public static Process GetProcessById(int processId)
        {
            if (TryGetProcessById(processId, out Process process))
                return process;
            throw new ArgumentException("Process with an Id of " + processId.ToString() + " is not running.");
        }

        public static Process[] GetProcessesByName(string processName)
        {
            if (string.IsNullOrEmpty(processName)) return new Process[0];
            long snap = NativeEnumCreate();
            if (snap == 0) return new Process[0];
            try
            {
                int count = NativeEnumCount(snap);
                var list = new List<Process>();
                for (int i = 0; i < count; i++)
                {
                    string name = NativeEnumGetName(snap, i);
                    if (string.Equals(name, processName, StringComparison.OrdinalIgnoreCase))
                    {
                        int pid = NativeEnumGetPid(snap, i);
                        list.Add(CreateFromSnapshot(pid, name));
                    }
                }
                return list.ToArray();
            }
            finally
            {
                NativeEnumFree(snap);
            }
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
            DisposeStreams();
            _processName = null;
            if ((nint)_handle != (nint)0)
            {
                NativeClose(_handle);
                _handle = default;
            }
            string cmd = string.IsNullOrEmpty(_startInfo.Arguments)
                ? _startInfo.FileName
                : (_startInfo.FileName + " " + _startInfo.Arguments);

            if (_startInfo.RedirectStandardInput || _startInfo.RedirectStandardOutput || _startInfo.RedirectStandardError)
            {
                _handle = NativeStartRedirected(
                    cmd,
                    _startInfo.WorkingDirectory,
                    _startInfo.RedirectStandardInput ? 1 : 0,
                    _startInfo.RedirectStandardOutput ? 1 : 0,
                    _startInfo.RedirectStandardError ? 1 : 0,
                    out _pid,
                    out IntPtr stdinWrite,
                    out IntPtr stdoutRead,
                    out IntPtr stderrRead);

                if ((nint)_handle != (nint)0)
                {
                    if ((nint)stdinWrite != (nint)0)
                        _standardInput = new StreamWriter(new AnonymousPipeStream(stdinWrite, false, true), Encoding.UTF8, 4096, false);
                    if ((nint)stdoutRead != (nint)0)
                        _standardOutput = new StreamReader(new AnonymousPipeStream(stdoutRead, true, false), Encoding.UTF8, true, 4096, false);
                    if ((nint)stderrRead != (nint)0)
                        _standardError = new StreamReader(new AnonymousPipeStream(stderrRead, true, false), Encoding.UTF8, true, 4096, false);
                }
            }
            else
            {
                _handle = NativeStart(cmd, _startInfo.WorkingDirectory, out _pid);
            }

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

        private void DisposeStreams()
        {
            if (_standardInput != null)
            {
                _standardInput.Dispose();
                _standardInput = null;
            }
            if (_standardOutput != null)
            {
                _standardOutput.Dispose();
                _standardOutput = null;
            }
            if (_standardError != null)
            {
                _standardError.Dispose();
                _standardError = null;
            }
        }

        public void Dispose()
        {
            DisposeStreams();
            if ((nint)_handle != (nint)0)
            {
                NativeClose(_handle);
                _handle = default;
            }
        }
    }
}
