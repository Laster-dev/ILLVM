using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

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

    public enum ProcessWindowStyle
    {
        Normal = 0,
        Hidden = 1,
        Minimized = 2,
        Maximized = 3
    }

    public enum ThreadPriorityLevel
    {
        Idle = -15,
        Lowest = -2,
        BelowNormal = -1,
        Normal = 0,
        AboveNormal = 1,
        Highest = 2,
        TimeCritical = 15
    }

    public enum ThreadState
    {
        Initialized = 0,
        Ready = 1,
        Running = 2,
        Standby = 3,
        Terminated = 4,
        Wait = 5,
        Transition = 6,
        Unknown = 7
    }

    public enum ThreadWaitReason
    {
        Executive = 0,
        FreePage = 1,
        PageIn = 2,
        SystemAllocation = 3,
        ExecutionDelay = 4,
        Suspended = 5,
        UserRequest = 6,
        EventPairHigh = 7,
        EventPairLow = 8,
        LpcReceive = 9,
        LpcReply = 10,
        VirtualMemory = 11,
        PageOut = 12,
        Unknown = 13
    }

    [AttributeUsage(AttributeTargets.All)]
    public class MonitoringDescriptionAttribute : Attribute
    {
        public MonitoringDescriptionAttribute(string description)
        {
            Description = description ?? string.Empty;
        }

        public virtual string Description { get; }
    }

    public class DataReceivedEventArgs : EventArgs
    {
        internal DataReceivedEventArgs(string data)
        {
            Data = data;
        }

        public string Data { get; }
    }

    public delegate void DataReceivedEventHandler(object sender, DataReceivedEventArgs e);

    public readonly struct ProcessExitStatus
    {
        public ProcessExitStatus(int exitCode, bool canceled, PosixSignal? signal)
        {
            ExitCode = exitCode;
            Canceled = canceled;
            Signal = signal;
        }

        public int ExitCode { get; }
        public bool Canceled { get; }
        public PosixSignal? Signal { get; }
    }

    public readonly struct ProcessOutputLine
    {
        public ProcessOutputLine(string content, bool standardError)
        {
            Content = content ?? string.Empty;
            StandardError = standardError;
        }

        public string Content { get; }
        public bool StandardError { get; }
        public override string ToString() => Content;
    }

    public readonly struct ProcessTextOutput
    {
        public ProcessTextOutput(ProcessExitStatus exitStatus, string standardOutput, string standardError, int processId)
        {
            ExitStatus = exitStatus;
            StandardOutput = standardOutput ?? string.Empty;
            StandardError = standardError ?? string.Empty;
            ProcessId = processId;
        }

        public ProcessExitStatus ExitStatus { get; }
        public string StandardOutput { get; }
        public string StandardError { get; }
        public int ProcessId { get; }
    }

    public sealed class FileVersionInfo
    {
        private FileVersionInfo(string fileName)
        {
            FileName = fileName;
        }

        public string Comments { get; private set; }
        public string CompanyName { get; private set; }
        public int FileBuildPart { get; private set; }
        public string FileDescription { get; private set; }
        public int FileMajorPart { get; private set; }
        public int FileMinorPart { get; private set; }
        public string FileName { get; }
        public int FilePrivatePart { get; private set; }
        public string FileVersion { get; private set; }
        public string InternalName { get; private set; }
        public bool IsDebug { get; private set; }
        public bool IsPatched { get; private set; }
        public bool IsPreRelease { get; private set; }
        public bool IsPrivateBuild { get; private set; }
        public bool IsSpecialBuild { get; private set; }
        public string Language { get; private set; }
        public string LegalCopyright { get; private set; }
        public string LegalTrademarks { get; private set; }
        public string OriginalFilename { get; private set; }
        public string PrivateBuild { get; private set; }
        public int ProductBuildPart { get; private set; }
        public int ProductMajorPart { get; private set; }
        public int ProductMinorPart { get; private set; }
        public string ProductName { get; private set; }
        public int ProductPrivatePart { get; private set; }
        public string ProductVersion { get; private set; }
        public string SpecialBuild { get; private set; }

        public static FileVersionInfo GetVersionInfo(string fileName)
        {
            if (fileName == null) throw new ArgumentNullException("fileName");
            if (!File.Exists(fileName))
                throw new FileNotFoundException("File not found: " + fileName, fileName);

            return new FileVersionInfo(fileName);
        }

        public override string ToString()
        {
            return "File:             " + FileName + "\n"
                 + "InternalName:     " + (InternalName ?? string.Empty) + "\n"
                 + "OriginalFilename: " + (OriginalFilename ?? string.Empty) + "\n"
                 + "FileVersion:      " + (FileVersion ?? string.Empty) + "\n"
                 + "FileDescription:  " + (FileDescription ?? string.Empty) + "\n"
                 + "Product:          " + (ProductName ?? string.Empty) + "\n"
                 + "ProductVersion:   " + (ProductVersion ?? string.Empty) + "\n"
                 + "Debug:            " + IsDebug.ToString() + "\n"
                 + "Patched:          " + IsPatched.ToString() + "\n"
                 + "PreRelease:       " + IsPreRelease.ToString() + "\n"
                 + "PrivateBuild:     " + IsPrivateBuild.ToString() + "\n"
                 + "SpecialBuild:     " + IsSpecialBuild.ToString() + "\n"
                 + "Language:         " + (Language ?? string.Empty) + "\n";
        }
    }

    /// <summary>指定启动进程时使用的一组值（与原版 .NET ProcessStartInfo 对齐）。</summary>
    public sealed class ProcessStartInfo
    {
        private Collection<string> _argumentList;
        private Dictionary<string, string> _environment;
        private StringDictionary _environmentVariables;
        private string _domain = string.Empty;
        private string _userName = string.Empty;
        private string _verb = string.Empty;

        public string FileName { get; set; }
        public string Arguments { get; set; }
        public string WorkingDirectory { get; set; }
        public bool UseShellExecute { get; set; }
        public bool CreateNoWindow { get; set; }
        public bool RedirectStandardInput { get; set; }
        public bool RedirectStandardOutput { get; set; }
        public bool RedirectStandardError { get; set; }

        public Collection<string> ArgumentList => _argumentList ??= new Collection<string>();
        public IDictionary<string, string> Environment => _environment ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public StringDictionary EnvironmentVariables => _environmentVariables ??= new StringDictionary(Environment);
        public IList<SafeHandle> InheritedHandles { get; set; } = new List<SafeHandle>();
        public SafeFileHandle StandardInputHandle { get; set; }
        public SafeFileHandle StandardOutputHandle { get; set; }
        public SafeFileHandle StandardErrorHandle { get; set; }
        public ProcessWindowStyle WindowStyle { get; set; }
        public IntPtr ErrorDialogParentHandle { get; set; }
        public Encoding StandardErrorEncoding { get; set; }
        public Encoding StandardInputEncoding { get; set; }
        public Encoding StandardOutputEncoding { get; set; }
        public bool CreateNewProcessGroup { get; set; }
        public bool ErrorDialog { get; set; }
        public bool KillOnParentExit { get; set; }
        public bool LoadUserProfile { get; set; }
        public bool StartDetached { get; set; }
        public bool StartSuspended { get; set; }
        public bool UseCredentialsForNetworkingOnly { get; set; }
        public string Domain { get => _domain; set => _domain = value ?? string.Empty; }
        public string PasswordInClearText { get; set; }
        public string UserName { get => _userName; set => _userName = value ?? string.Empty; }
        public string Verb { get => _verb; set => _verb = value ?? string.Empty; }
        public string[] Verbs => Array.Empty<string>();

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

        public ProcessStartInfo(string fileName, IEnumerable<string> arguments) : this(fileName)
        {
            if (arguments == null) throw new ArgumentNullException("arguments");
            var list = ArgumentList;
            using var e = arguments.GetEnumerator();
            while (e.MoveNext())
                list.Add(e.Current);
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

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (_disposed) throw new ObjectDisposedException("AnonymousPipeStream");
            if (!_canRead) throw new NotSupportedException("Stream does not support reading.");
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (offset < 0) throw new ArgumentOutOfRangeException("offset");
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            if (offset > buffer.Length - count) throw new ArgumentException("Offset and length were out of bounds for the array.");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<int>(cancellationToken);
            if (count == 0) return Task.FromResult(0);

            var tcs = new TaskCompletionSource<int>();
            int ok = AsyncRuntimeNative.FileReadAsync((long)(nint)_handle, 0L, buffer, offset, count, (nbytes, err) =>
            {
                if (err != 0) tcs.TrySetException(new IOException("Async pipe read failed: " + err.ToString()));
                else tcs.TrySetResult(nbytes);
            });
            if (ok == 0)
            {
                int n = NativeRead(_handle, buffer, offset, count);
                if (n < 0) tcs.TrySetException(new IOException("Failed to read from process pipe."));
                else tcs.TrySetResult(n);
            }
            return cancellationToken.CanBeCanceled ? tcs.Task.WaitAsync(cancellationToken) : tcs.Task;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<int>(cancellationToken);
            if (MemoryMarshal.TryGetArray((ReadOnlyMemory<byte>)buffer, out ArraySegment<byte> seg))
                return new ValueTask<int>(ReadAsync(seg.Array, seg.Offset, seg.Count, cancellationToken));
            return ReadMemoryCopyAsync(buffer, cancellationToken);
        }

        private async ValueTask<int> ReadMemoryCopyAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            byte[] tmp = System.Buffers.ArrayPool<byte>.Shared.Rent(buffer.Length);
            try
            {
                int n = await ReadAsync(tmp, 0, buffer.Length, cancellationToken).ConfigureAwait(false);
                if (n > 0) tmp.AsSpan(0, n).CopyTo(buffer.Span);
                return n;
            }
            finally { System.Buffers.ArrayPool<byte>.Shared.Return(tmp); }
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
        public DateTime StartTime => DateTime.MinValue;
        public ThreadPriorityLevel PriorityLevel { get; set; } = ThreadPriorityLevel.Normal;
        public ThreadState ThreadState => ThreadState.Unknown;
        public ThreadWaitReason WaitReason => ThreadWaitReason.Unknown;
        public IntPtr ProcessorAffinity { set { } }
        public IntPtr StartAddress => IntPtr.Zero;
        public TimeSpan PrivilegedProcessorTime => TimeSpan.Zero;
        public TimeSpan TotalProcessorTime => TimeSpan.Zero;
        public TimeSpan UserProcessorTime => TimeSpan.Zero;
        public bool PriorityBoostEnabled { get; set; }
        public int IdealProcessor { set { } }
        public void ResetIdealProcessor() { }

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
        public FileVersionInfo FileVersionInfo => FileVersionInfo.GetVersionInfo(FileName);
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
        private DateTime _exitTime;
        private string _processName;
        private ProcessStartInfo _startInfo;
        private StreamWriter _standardInput;
        private StreamReader _standardOutput;
        private StreamReader _standardError;
        private SafeProcessHandle _safeHandle;
        private CancellationTokenSource _outputReadCts;
        private CancellationTokenSource _errorReadCts;

        public event DataReceivedEventHandler OutputDataReceived;
        public event DataReceivedEventHandler ErrorDataReceived;
        public event EventHandler Exited;

        public ISynchronizeInvoke SynchronizingObject { get; set; }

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
        public DateTime ExitTime => _exitTime;
        public IntPtr Handle => _handle;
        public SafeProcessHandle SafeHandle => _safeHandle ??= new SafeProcessHandle(_handle, ownsHandle: false, _pid);
        public IntPtr MainWindowHandle => IntPtr.Zero;
        public string MainWindowTitle => string.Empty;
        public IntPtr MaxWorkingSet { get; set; }
        public IntPtr MinWorkingSet { get; set; }
        public TimeSpan PrivilegedProcessorTime => TimeSpan.Zero;
        public TimeSpan UserProcessorTime => TotalProcessorTime;
        public bool EnableRaisingEvents { get; set; }
        public bool PriorityBoostEnabled { get; set; }
        public bool Responding => !_hasExited;
        public int BasePriority => 8;
        public int HandleCount => 0;
        public int SessionId => 0;
        public long NonpagedSystemMemorySize64 => 0L;
        public int NonpagedSystemMemorySize => 0;
        public long PagedMemorySize64 => PrivateMemorySize64;
        public int PagedMemorySize => (int)PagedMemorySize64;
        public long PagedSystemMemorySize64 => 0L;
        public int PagedSystemMemorySize => 0;
        public long PeakPagedMemorySize64 => PrivateMemorySize64;
        public int PeakPagedMemorySize => (int)PeakPagedMemorySize64;
        public long PeakVirtualMemorySize64 => VirtualMemorySize64;
        public int PeakVirtualMemorySize => (int)PeakVirtualMemorySize64;
        public int PeakWorkingSet => (int)PeakWorkingSet64;
        public int PrivateMemorySize => (int)PrivateMemorySize64;
        public int VirtualMemorySize => (int)VirtualMemorySize64;
        public int WorkingSet => (int)WorkingSet64;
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

        public static Process GetProcessById(int processId, string machineName)
        {
            _ = machineName;
            return GetProcessById(processId);
        }

        public static Process[] GetProcesses(string machineName)
        {
            _ = machineName;
            return GetProcesses();
        }

        public static Process[] GetProcessesByName(string processName, string machineName)
        {
            _ = machineName;
            return GetProcessesByName(processName);
        }

        public static void EnterDebugMode() { }
        public static void LeaveDebugMode() { }

        public bool CloseMainWindow() => false;
        public bool Signal(PosixSignal signal) => false;
        public bool WaitForInputIdle() => true;
        public bool WaitForInputIdle(int milliseconds) => true;
        public bool WaitForInputIdle(TimeSpan timeout) => true;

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
            string args = _startInfo.Arguments;
            if (string.IsNullOrEmpty(args) && _startInfo.ArgumentList.Count > 0)
            {
                var sb = new StringBuilder();
                for (int i = 0; i < _startInfo.ArgumentList.Count; i++)
                {
                    if (i > 0) sb.Append(' ');
                    string a = _startInfo.ArgumentList[i] ?? string.Empty;
                    if (a.Length == 0 || a.IndexOf(' ') >= 0 || a.IndexOf('\t') >= 0)
                    {
                        sb.Append('"').Append(a).Append('"');
                    }
                    else
                    {
                        sb.Append(a);
                    }
                }
                args = sb.ToString();
            }
            string cmd = string.IsNullOrEmpty(args)
                ? _startInfo.FileName
                : (_startInfo.FileName + " " + args);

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
            {
                MarkExited();
            }
        }

        public bool WaitForExit(int milliseconds)
        {
            if ((nint)_handle == (nint)0) return true;
            if (_hasExited) return true;
            if (NativeWait(_handle, milliseconds, out _exitCode))
            {
                MarkExited();
                return true;
            }
            return false;
        }

        public bool WaitForExit(TimeSpan timeout)
        {
            long totalMs = (long)timeout.TotalMilliseconds;
            if (totalMs < -1 || totalMs > int.MaxValue)
                throw new ArgumentOutOfRangeException("timeout");
            return WaitForExit((int)totalMs);
        }

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_process_wait_async")]
        private static extern int NativeWaitProcessAsync(IntPtr handle, Action onExit);

        public Task WaitForExitAsync(CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled(cancellationToken);
            if (_hasExited || (nint)_handle == (nint)0)
                return Task.CompletedTask;

            // 优先使用 Win32 RegisterWaitForSingleObject（零线程池线程占用）
            var tcs = new TaskCompletionSource();
            var weakSelf = new WeakReference<Process>(this);
            if (NativeWaitProcessAsync(_handle, () =>
            {
                if (weakSelf.TryGetTarget(out Process self))
                    self.WaitForExit(0);
                tcs.TrySetResult();
            }) != 0)
            {
                return cancellationToken.CanBeCanceled ? tcs.Task.WaitAsync(cancellationToken) : tcs.Task;
            }

            return Task.Run(() =>
            {
                while (!_hasExited && (nint)_handle != (nint)0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (WaitForExit(50))
                        break;
                }
            }, cancellationToken);
        }

        public ProcessExitStatus WaitForExitStatus()
        {
            WaitForExit();
            return new ProcessExitStatus(_exitCode, false, null);
        }

        public bool TryWaitForExitStatus(TimeSpan timeout, out ProcessExitStatus exitStatus)
        {
            if (WaitForExit(timeout))
            {
                exitStatus = new ProcessExitStatus(_exitCode, false, null);
                return true;
            }
            exitStatus = default;
            return false;
        }

        public async Task<ProcessExitStatus> WaitForExitStatusAsync(CancellationToken cancellationToken = default)
        {
            await WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            return new ProcessExitStatus(_exitCode, false, null);
        }

        private void MarkExited()
        {
            if (!_hasExited)
            {
                _hasExited = true;
                _exitTime = DateTime.Now;
                if (EnableRaisingEvents)
                    Exited?.Invoke(this, EventArgs.Empty);
            }
        }

        public void BeginOutputReadLine()
        {
            var reader = StandardOutput;
            _outputReadCts?.Cancel();
            var cts = new CancellationTokenSource();
            _outputReadCts = cts;
            _ = PumpLinesAsync(reader, isError: false, cts.Token);
        }

        public void CancelOutputRead()
        {
            _outputReadCts?.Cancel();
        }

        public void BeginErrorReadLine()
        {
            var reader = StandardError;
            _errorReadCts?.Cancel();
            var cts = new CancellationTokenSource();
            _errorReadCts = cts;
            _ = PumpLinesAsync(reader, isError: true, cts.Token);
        }

        private async Task PumpLinesAsync(StreamReader reader, bool isError, CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    string line = await reader.ReadLineAsync(token).ConfigureAwait(false);
                    if (line == null)
                    {
                        if (isError) ErrorDataReceived?.Invoke(this, new DataReceivedEventArgs(null));
                        else OutputDataReceived?.Invoke(this, new DataReceivedEventArgs(null));
                        break;
                    }
                    if (isError) ErrorDataReceived?.Invoke(this, new DataReceivedEventArgs(line));
                    else OutputDataReceived?.Invoke(this, new DataReceivedEventArgs(line));
                }
            }
            catch (OperationCanceledException) { }
        }

        public void CancelErrorRead()
        {
            _errorReadCts?.Cancel();
        }

        public (string StandardOutput, string StandardError) ReadAllText(TimeSpan? timeout = null)
        {
            string stdout = _standardOutput != null ? _standardOutput.ReadToEnd() : string.Empty;
            string stderr = _standardError != null ? _standardError.ReadToEnd() : string.Empty;
            if (timeout.HasValue)
            {
                if (!WaitForExit(timeout.Value))
                    Kill();
            }
            else
            {
                WaitForExit();
            }
            return (stdout, stderr);
        }

        public async Task<(string StandardOutput, string StandardError)> ReadAllTextAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Task<string> outTask = _standardOutput != null ? _standardOutput.ReadToEndAsync(cancellationToken) : Task.FromResult(string.Empty);
            Task<string> errTask = _standardError != null ? _standardError.ReadToEndAsync(cancellationToken) : Task.FromResult(string.Empty);
            string stdout = await outTask.ConfigureAwait(false);
            string stderr = await errTask.ConfigureAwait(false);
            await WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            return (stdout, stderr);
        }

        public (byte[] StandardOutput, byte[] StandardError) ReadAllBytes(TimeSpan? timeout = null)
        {
            byte[] stdout = ReadStreamBytes(_standardOutput?.BaseStream);
            byte[] stderr = ReadStreamBytes(_standardError?.BaseStream);
            if (timeout.HasValue)
            {
                if (!WaitForExit(timeout.Value))
                    Kill();
            }
            else
            {
                WaitForExit();
            }
            return (stdout, stderr);
        }

        public async Task<(byte[] StandardOutput, byte[] StandardError)> ReadAllBytesAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Task<byte[]> outTask = ReadStreamBytesAsync(_standardOutput?.BaseStream, cancellationToken);
            Task<byte[]> errTask = ReadStreamBytesAsync(_standardError?.BaseStream, cancellationToken);
            byte[] stdout = await outTask.ConfigureAwait(false);
            byte[] stderr = await errTask.ConfigureAwait(false);
            await WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            return (stdout, stderr);
        }

        private static async Task<byte[]> ReadStreamBytesAsync(Stream s, CancellationToken cancellationToken)
        {
            if (s == null) return Array.Empty<byte>();
            using var ms = new MemoryStream();
            byte[] buf = new byte[4096];
            while (true)
            {
                int n = await s.ReadAsync(buf, 0, buf.Length, cancellationToken).ConfigureAwait(false);
                if (n <= 0) break;
                ms.Write(buf, 0, n);
            }
            return ms.ToArray();
        }

        private static byte[] ReadStreamBytes(Stream s)
        {
            if (s == null) return Array.Empty<byte>();
            using var ms = new MemoryStream();
            byte[] buf = new byte[4096];
            int n;
            while ((n = s.Read(buf, 0, buf.Length)) > 0)
                ms.Write(buf, 0, n);
            return ms.ToArray();
        }

        public IEnumerable<ProcessOutputLine> ReadAllLines(TimeSpan? timeout = null)
        {
            var lines = new List<ProcessOutputLine>();
            if (_standardOutput != null)
            {
                string line;
                while ((line = _standardOutput.ReadLine()) != null)
                    lines.Add(new ProcessOutputLine(line, false));
            }
            if (_standardError != null)
            {
                string line;
                while ((line = _standardError.ReadLine()) != null)
                    lines.Add(new ProcessOutputLine(line, true));
            }
            if (timeout.HasValue)
            {
                if (!WaitForExit(timeout.Value))
                    Kill();
            }
            else
            {
                WaitForExit();
            }
            return lines;
        }

        public IAsyncEnumerable<ProcessOutputLine> ReadAllLinesAsync(CancellationToken cancellationToken = default)
            => new ProcessOutputLineAsyncEnumerable(this, cancellationToken);

        private sealed class ProcessOutputLineAsyncEnumerable : IAsyncEnumerable<ProcessOutputLine>, IAsyncEnumerator<ProcessOutputLine>
        {
            private readonly Process _process;
            private readonly CancellationToken _ct;
            private List<ProcessOutputLine> _lines;
            private int _index = -1;

            public ProcessOutputLineAsyncEnumerable(Process process, CancellationToken ct)
            {
                _process = process;
                _ct = ct;
            }

            public IAsyncEnumerator<ProcessOutputLine> GetAsyncEnumerator(CancellationToken cancellationToken = default)
            {
                return new ProcessOutputLineAsyncEnumerable(_process, cancellationToken.CanBeCanceled ? cancellationToken : _ct);
            }

            public ProcessOutputLine Current => _lines[_index];

            public ValueTask<bool> MoveNextAsync()
            {
                if (_ct.IsCancellationRequested)
                    return new ValueTask<bool>(Task.FromCanceled<bool>(_ct));
                if (_lines == null)
                {
                    _lines = new List<ProcessOutputLine>(_process.ReadAllLines(null));
                }
                _index++;
                return new ValueTask<bool>(_index < _lines.Count);
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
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

        public static ProcessExitStatus Run(ProcessStartInfo startInfo, TimeSpan? timeout = null)
        {
            using var p = Start(startInfo);
            if (timeout.HasValue)
            {
                if (!p.WaitForExit(timeout.Value))
                {
                    p.Kill();
                    return new ProcessExitStatus(p.ExitCode, true, null);
                }
            }
            else
            {
                p.WaitForExit();
            }
            return new ProcessExitStatus(p.ExitCode, false, null);
        }

        public static ProcessExitStatus Run(string fileName, IEnumerable<string> arguments, bool redirectStandardOutput = false, TimeSpan? timeout = null)
        {
            var psi = new ProcessStartInfo(fileName, arguments) { RedirectStandardOutput = redirectStandardOutput };
            return Run(psi, timeout);
        }

        public static Task<ProcessExitStatus> RunAsync(ProcessStartInfo startInfo, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled<ProcessExitStatus>(cancellationToken);
            return Task.Run(() =>
            {
                using var p = Start(startInfo);
                while (!p.HasExited)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        p.Kill();
                        return new ProcessExitStatus(p.ExitCode, true, null);
                    }
                    if (p.WaitForExit(50))
                        break;
                }
                return new ProcessExitStatus(p.ExitCode, false, null);
            }, cancellationToken);
        }

        public static Task<ProcessExitStatus> RunAsync(string fileName, IEnumerable<string> arguments, bool redirectStandardOutput = false, CancellationToken cancellationToken = default)
        {
            var psi = new ProcessStartInfo(fileName, arguments) { RedirectStandardOutput = redirectStandardOutput };
            return RunAsync(psi, cancellationToken);
        }

        public static ProcessTextOutput RunAndCaptureText(ProcessStartInfo startInfo, TimeSpan? timeout = null)
        {
            if (startInfo == null) throw new ArgumentNullException("startInfo");
            startInfo.RedirectStandardOutput = true;
            startInfo.RedirectStandardError = true;
            using var p = Start(startInfo);
            int pid = p.Id;
            (string stdout, string stderr) = p.ReadAllText(timeout);
            return new ProcessTextOutput(new ProcessExitStatus(p.ExitCode, false, null), stdout, stderr, pid);
        }

        public static ProcessTextOutput RunAndCaptureText(string fileName, IEnumerable<string> arguments, TimeSpan? timeout = null)
            => RunAndCaptureText(new ProcessStartInfo(fileName, arguments), timeout);

        public static Task<ProcessTextOutput> RunAndCaptureTextAsync(ProcessStartInfo startInfo, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled<ProcessTextOutput>(cancellationToken);
            return Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                return RunAndCaptureText(startInfo, null);
            }, cancellationToken);
        }

        public static Task<ProcessTextOutput> RunAndCaptureTextAsync(string fileName, IEnumerable<string> arguments, CancellationToken cancellationToken = default)
            => RunAndCaptureTextAsync(new ProcessStartInfo(fileName, arguments), cancellationToken);

        public static int StartAndForget(ProcessStartInfo startInfo)
        {
            using var p = Start(startInfo);
            return p.Id;
        }

        public static int StartAndForget(string fileName, IEnumerable<string> arguments = null)
            => StartAndForget(arguments != null ? new ProcessStartInfo(fileName, arguments) : new ProcessStartInfo(fileName));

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
            _outputReadCts?.Cancel();
            _errorReadCts?.Cancel();
            DisposeStreams();
            if ((nint)_handle != (nint)0)
            {
                NativeClose(_handle);
                _handle = default;
            }
        }
    }
}

namespace Microsoft.Win32.SafeHandles
{
    using System;
    using System.Runtime.InteropServices;

    public sealed class SafeProcessHandle : IDisposable
    {
        private IntPtr _handle;
        private readonly bool _ownsHandle;
        private bool _closed;
        private int _processId;

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_process_wait")] private static extern bool NativeWait(IntPtr handle, int timeoutMs, out int exitCode);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_process_kill")] private static extern bool NativeKill(IntPtr handle);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_process_close")] private static extern void NativeClose(IntPtr handle);

        public SafeProcessHandle()
        {
            _handle = IntPtr.Zero;
            _ownsHandle = true;
        }

        public SafeProcessHandle(IntPtr existingHandle, bool ownsHandle)
        {
            _handle = existingHandle;
            _ownsHandle = ownsHandle;
        }

        internal SafeProcessHandle(IntPtr existingHandle, bool ownsHandle, int processId)
            : this(existingHandle, ownsHandle)
        {
            _processId = processId;
        }

        public int ProcessId => _processId;
        public bool IsInvalid => (nint)_handle == (nint)0 || (nint)_handle == (nint)(-1);
        public bool IsClosed => _closed;
        public IntPtr DangerousGetHandle() => _handle;

        public static SafeProcessHandle Open(int processId)
        {
            var p = System.Diagnostics.Process.GetProcessById(processId);
            return new SafeProcessHandle(p.Handle, false, processId);
        }

        public static bool TryOpen(int processId, out SafeProcessHandle handle)
        {
            if (System.Diagnostics.Process.TryGetProcessById(processId, out var p))
            {
                handle = new SafeProcessHandle(p.Handle, false, processId);
                return true;
            }
            handle = null;
            return false;
        }

        public static SafeProcessHandle Start(System.Diagnostics.ProcessStartInfo startInfo)
        {
            var p = System.Diagnostics.Process.Start(startInfo);
            return new SafeProcessHandle(p.Handle, false, p.Id);
        }

        public System.Diagnostics.ProcessExitStatus WaitForExit()
        {
            int code = 0;
            if (!IsInvalid) NativeWait(_handle, -1, out code);
            return new System.Diagnostics.ProcessExitStatus(code, false, null);
        }

        public bool TryWaitForExit(TimeSpan timeout, out System.Diagnostics.ProcessExitStatus exitStatus)
        {
            int ms = (int)timeout.TotalMilliseconds;
            if (!IsInvalid && NativeWait(_handle, ms, out int code))
            {
                exitStatus = new System.Diagnostics.ProcessExitStatus(code, false, null);
                return true;
            }
            exitStatus = default;
            return false;
        }

        public System.Diagnostics.ProcessExitStatus WaitForExitOrKillOnTimeout(TimeSpan timeout)
        {
            if (TryWaitForExit(timeout, out var status))
                return status;
            Kill();
            return new System.Diagnostics.ProcessExitStatus(-1, true, null);
        }

        public System.Threading.Tasks.Task<System.Diagnostics.ProcessExitStatus> WaitForExitAsync(System.Threading.CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return System.Threading.Tasks.Task.FromCanceled<System.Diagnostics.ProcessExitStatus>(cancellationToken);
            return System.Threading.Tasks.Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                return WaitForExit();
            }, cancellationToken);
        }

        public System.Threading.Tasks.Task<System.Diagnostics.ProcessExitStatus> WaitForExitOrKillOnCancellationAsync(System.Threading.CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                Kill();
                return System.Threading.Tasks.Task.FromResult(new System.Diagnostics.ProcessExitStatus(-1, true, null));
            }
            return System.Threading.Tasks.Task.Run(() =>
            {
                while (!IsInvalid)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        Kill();
                        return new System.Diagnostics.ProcessExitStatus(-1, true, null);
                    }
                    if (NativeWait(_handle, 50, out int code))
                        return new System.Diagnostics.ProcessExitStatus(code, false, null);
                }
                return new System.Diagnostics.ProcessExitStatus(0, false, null);
            }, cancellationToken);
        }

        public bool Signal(System.Runtime.InteropServices.PosixSignal signal) => false;

        public void Kill()
        {
            if (!IsInvalid) NativeKill(_handle);
        }

        public void Resume() { }

        public void Dispose()
        {
            if (!_closed)
            {
                _closed = true;
                if (_ownsHandle && !IsInvalid)
                {
                    NativeClose(_handle);
                    _handle = IntPtr.Zero;
                }
            }
        }
    }
}

namespace System.Runtime.InteropServices
{
    public unsafe sealed class UnixProcessStartArguments
    {
        public System.Diagnostics.ProcessStartInfo ProcessStartInfo { get; }
        public IntPtr StandardInput { get; }
        public IntPtr StandardOutput { get; }
        public IntPtr StandardError { get; }
        public byte* ResolvedPath { get; private set; }
        public byte** Arguments { get; private set; }
        public byte** EnvironmentVariables { get; private set; }

        internal UnixProcessStartArguments(System.Diagnostics.ProcessStartInfo psi)
        {
            ProcessStartInfo = psi;
        }

        public static System.Diagnostics.Process Start(System.Diagnostics.ProcessStartInfo startInfo, Func<UnixProcessStartArguments, int> callback)
        {
            if (startInfo == null) throw new ArgumentNullException("startInfo");
            if (callback == null) throw new ArgumentNullException("callback");
            if (OperatingSystem.IsWindows())
            {
                throw new PlatformNotSupportedException("UnixProcessStartArguments.Start is not supported on Windows.");
            }

            if (startInfo.RedirectStandardInput || startInfo.RedirectStandardOutput || startInfo.RedirectStandardError)
            {
                throw new NotSupportedException("Standard stream redirection is not supported by UnixProcessStartArguments.Start.");
            }

            if (string.IsNullOrEmpty(startInfo.FileName))
            {
                throw new InvalidOperationException("The FileName property of ProcessStartInfo must be set.");
            }

            var args = new UnixProcessStartArguments(startInfo);
            try
            {
                args.Populate();
                int pid = callback(args);
                return System.Diagnostics.Process.GetProcessById(pid);
            }
            finally
            {
                args.Release();
            }
        }

        private void Populate()
        {
            string fileName = ProcessStartInfo.FileName;
            ResolvedPath = AllocUtf8(ResolveExecutable(fileName));

            var argv = new System.Collections.Generic.List<string> { fileName };
            if (ProcessStartInfo.ArgumentList.Count > 0)
            {
                argv.AddRange(ProcessStartInfo.ArgumentList);
            }
            else if (!string.IsNullOrEmpty(ProcessStartInfo.Arguments))
            {
                argv.AddRange(ProcessStartInfo.Arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries));
            }

            Arguments = AllocUtf8Array(argv);

            var envp = new System.Collections.Generic.List<string>();
            foreach (System.Collections.Generic.KeyValuePair<string, string> kv in ProcessStartInfo.Environment)
            {
                if (kv.Value != null)
                {
                    envp.Add(kv.Key + "=" + kv.Value);
                }
            }

            EnvironmentVariables = AllocUtf8Array(envp);
        }

        private void Release()
        {
            FreeUtf8Array(Arguments);
            FreeUtf8Array(EnvironmentVariables);
            if (ResolvedPath != null)
            {
                NativeMemory.Free(ResolvedPath);
            }

            ResolvedPath = null;
            Arguments = null;
            EnvironmentVariables = null;
        }

        private static string ResolveExecutable(string fileName)
        {
            if (fileName.IndexOf('/') >= 0)
            {
                return fileName;
            }

            string path = System.Environment.GetEnvironmentVariable("PATH");
            if (!string.IsNullOrEmpty(path))
            {
                foreach (string dir in path.Split(':', StringSplitOptions.RemoveEmptyEntries))
                {
                    string candidate = dir + "/" + fileName;
                    if (System.IO.File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
            }

            return fileName;
        }

        private static byte* AllocUtf8(string value)
        {
            byte[] bytes = System.Text.Encoding.UTF8.GetBytes(value);
            byte* p = (byte*)NativeMemory.Alloc((UIntPtr)(uint)(bytes.Length + 1));
            for (int i = 0; i < bytes.Length; i++)
            {
                p[i] = bytes[i];
            }

            p[bytes.Length] = 0;
            return p;
        }

        private static byte** AllocUtf8Array(System.Collections.Generic.List<string> values)
        {
            byte** array = (byte**)NativeMemory.Alloc((UIntPtr)(uint)(values.Count + 1), (UIntPtr)(uint)sizeof(byte*));
            for (int i = 0; i < values.Count; i++)
            {
                array[i] = AllocUtf8(values[i]);
            }

            array[values.Count] = null;
            return array;
        }

        private static void FreeUtf8Array(byte** array)
        {
            if (array == null)
            {
                return;
            }

            for (byte** p = array; *p != null; p++)
            {
                NativeMemory.Free(*p);
            }

            NativeMemory.Free(array);
        }
    }

    public unsafe sealed class WindowsProcessStartArguments
    {
        public System.Diagnostics.ProcessStartInfo ProcessStartInfo { get; }
        public IntPtr StandardInput { get; }
        public IntPtr StandardOutput { get; }
        public IntPtr StandardError { get; }
        public char* Arguments { get; }
        public char* EnvironmentVariables { get; }

        internal WindowsProcessStartArguments(System.Diagnostics.ProcessStartInfo psi)
        {
            ProcessStartInfo = psi;
        }

        public static System.Diagnostics.Process Start(System.Diagnostics.ProcessStartInfo startInfo, Func<WindowsProcessStartArguments, IntPtr> callback)
        {
            if (startInfo == null) throw new ArgumentNullException("startInfo");
            if (callback == null) throw new ArgumentNullException("callback");
            int pid = 0;
            var args = new WindowsProcessStartArguments(startInfo);
            IntPtr h = callback(args);
            _ = pid;
            _ = h;
            return new System.Diagnostics.Process { StartInfo = startInfo };
        }
    }
}
