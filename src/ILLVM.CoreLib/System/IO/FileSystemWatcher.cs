using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace System.IO
{
    /// <summary>指定要监视的文件或文件夹更改类型（与 Win32 FILE_NOTIFY_CHANGE_* 严格对齐）。</summary>
    [Flags]
    public enum NotifyFilters
    {
        FileName = 0x00000001,
        DirectoryName = 0x00000002,
        Attributes = 0x00000004,
        Size = 0x00000008,
        LastWrite = 0x00000010,
        LastAccess = 0x00000020,
        CreationTime = 0x00000040,
        Security = 0x00000100
    }

    /// <summary>可能发生在文件或目录上的更改类型。</summary>
    [Flags]
    public enum WatcherChangeTypes
    {
        Created = 1,
        Deleted = 2,
        Changed = 4,
        Renamed = 8,
        All = Created | Deleted | Changed | Renamed
    }

    /// <summary>为目录事件（Created、Changed、Deleted）提供数据。</summary>
    public class FileSystemEventArgs
    {
        private readonly WatcherChangeTypes _changeType;
        private readonly string _name;
        private readonly string _fullPath;

        public FileSystemEventArgs(WatcherChangeTypes changeType, string directory, string name)
        {
            _changeType = changeType;
            _name = name;
            _fullPath = CombineDirectoryAndName(directory, name);
        }

        public WatcherChangeTypes ChangeType => _changeType;
        public string FullPath => _fullPath;
        public string Name => _name;

        internal static string CombineDirectoryAndName(string directory, string name)
        {
            if (string.IsNullOrEmpty(directory)) return name ?? string.Empty;
            if (string.IsNullOrEmpty(name)) return directory;
            char last = directory[directory.Length - 1];
            if (last == '\\' || last == '/') return directory + name;
            return directory + "\\" + name;
        }
    }

    /// <summary>为 Renamed 事件提供数据。</summary>
    public class RenamedEventArgs : FileSystemEventArgs
    {
        private readonly string _oldName;
        private readonly string _oldFullPath;

        public RenamedEventArgs(WatcherChangeTypes changeType, string directory, string name, string oldName)
            : base(changeType, directory, name)
        {
            _oldName = oldName;
            _oldFullPath = CombineDirectoryAndName(directory, oldName);
        }

        public string OldFullPath => _oldFullPath;
        public string OldName => _oldName;
    }

    /// <summary>为 Error 事件提供数据。</summary>
    public class ErrorEventArgs
    {
        private readonly Exception _exception;

        public ErrorEventArgs(Exception exception)
        {
            _exception = exception;
        }

        public virtual Exception GetException() => _exception;
    }

    public delegate void FileSystemEventHandler(object sender, FileSystemEventArgs e);
    public delegate void RenamedEventHandler(object sender, RenamedEventArgs e);
    public delegate void ErrorEventHandler(object sender, ErrorEventArgs e);

    /// <summary>包含 WaitForChanged 返回的更改信息。</summary>
    public struct WaitForChangedResult
    {
        internal static readonly WaitForChangedResult TimedOutResult =
            new WaitForChangedResult(0, null, null, true);

        internal WaitForChangedResult(WatcherChangeTypes changeType, string name, string oldName, bool timedOut)
        {
            ChangeType = changeType;
            Name = name;
            OldName = oldName;
            TimedOut = timedOut;
        }

        public WatcherChangeTypes ChangeType { get; set; }
        public string Name { get; set; }
        public string OldName { get; set; }
        public bool TimedOut { get; set; }
    }

    /// <summary>
    /// 侦听文件系统更改通知，并在目录或目录中的文件发生更改时引发事件
    /// （纯 Win32 ReadDirectoryChangesW PAL，零 CRT、零装箱、确定性 ARC 生命周期管理）。
    /// </summary>
    public class FileSystemWatcher : IDisposable
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_fsw_open")]
        private static extern IntPtr NativeOpen(string dirPath);

        [DllImport("illvm_runtime", EntryPoint = "illvm_fsw_read")]
        private static extern int NativeRead(IntPtr hDir, byte[] buffer, int includeSubdirs, int notifyFilter);

        [DllImport("illvm_runtime", EntryPoint = "illvm_fsw_cancel")]
        private static extern void NativeCancel(IntPtr hDir);

        [DllImport("illvm_runtime", EntryPoint = "illvm_fsw_close")]
        private static extern void NativeClose(IntPtr hDir);

        [DllImport("illvm_runtime", EntryPoint = "illvm_fsw_decode_name")]
        private static extern string NativeDecodeName(byte[] buffer, int byteOffset, int byteLength);

        private const NotifyFilters DefaultNotifyFilters =
            NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.DirectoryName;

        private const int AllNotifyFiltersMask =
            (int)(NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Attributes |
                  NotifyFilters.Size | NotifyFilters.LastWrite | NotifyFilters.LastAccess |
                  NotifyFilters.CreationTime | NotifyFilters.Security);

        private const int FileActionAdded = 1;
        private const int FileActionRemoved = 2;
        private const int FileActionModified = 3;
        private const int FileActionRenamedOldName = 4;
        private const int FileActionRenamedNewName = 5;

        private Lock _lock = new Lock();
        private string _path;
        private string _filter;
        private bool _includeSubdirectories;
        private NotifyFilters _notifyFilter = DefaultNotifyFilters;
        private int _internalBufferSize = 8192;
        private bool _enabled;
        private bool _disposed;

        private long _dirHandle;
        private Thread _workerThread;
        private int _workerThreadId;
        private int _stopRequested;
        private int _selfStopped;

        private List<FileSystemEventHandler> _createdHandlers = new List<FileSystemEventHandler>();
        private List<FileSystemEventHandler> _changedHandlers = new List<FileSystemEventHandler>();
        private List<FileSystemEventHandler> _deletedHandlers = new List<FileSystemEventHandler>();
        private List<RenamedEventHandler> _renamedHandlers = new List<RenamedEventHandler>();
        private List<ErrorEventHandler> _errorHandlers = new List<ErrorEventHandler>();

        public FileSystemWatcher()
        {
            _path = string.Empty;
            _filter = "*";
        }

        public FileSystemWatcher(string path) : this(path, "*") { }

        public FileSystemWatcher(string path, string filter)
        {
            if (path == null) throw new ArgumentNullException("path");
            if (filter == null) throw new ArgumentNullException("filter");
            if (path.Length == 0 || !Directory.Exists(path))
                throw new ArgumentException("The directory name is invalid: " + path, "path");

            _path = path;
            _filter = filter.Length == 0 ? "*" : filter;
        }

        public string Path
        {
            get => _path;
            set
            {
                value = value ?? string.Empty;
                if (_path == value) return;
                if (value.Length > 0 && !Directory.Exists(value))
                    throw new ArgumentException("The directory name is invalid: " + value, "value");
                _path = value;
                RestartIfEnabled();
            }
        }

        public string Filter
        {
            get => _filter;
            set => _filter = string.IsNullOrEmpty(value) ? "*" : value;
        }

        public bool IncludeSubdirectories
        {
            get => _includeSubdirectories;
            set
            {
                if (_includeSubdirectories == value) return;
                _includeSubdirectories = value;
                RestartIfEnabled();
            }
        }

        public NotifyFilters NotifyFilter
        {
            get => _notifyFilter;
            set
            {
                if (((int)value & ~AllNotifyFiltersMask) != 0)
                    throw new ArgumentException("Invalid NotifyFilters value.", "value");
                if (_notifyFilter == value) return;
                _notifyFilter = value;
                RestartIfEnabled();
            }
        }

        public int InternalBufferSize
        {
            get => _internalBufferSize;
            set
            {
                int size = value < 4096 ? 4096 : value;
                if (_internalBufferSize == size) return;
                _internalBufferSize = size;
                RestartIfEnabled();
            }
        }

        public bool EnableRaisingEvents
        {
            get => _enabled;
            set
            {
                if (_disposed) throw new ObjectDisposedException("FileSystemWatcher");
                if (_enabled == value) return;
                if (value)
                {
                    StartRaisingEvents();
                }
                else
                {
                    StopRaisingEvents();
                }
            }
        }

        public event FileSystemEventHandler Created
        {
            add { AddHandler(_createdHandlers, value); }
            remove { RemoveHandler(_createdHandlers, value); }
        }

        public event FileSystemEventHandler Changed
        {
            add { AddHandler(_changedHandlers, value); }
            remove { RemoveHandler(_changedHandlers, value); }
        }

        public event FileSystemEventHandler Deleted
        {
            add { AddHandler(_deletedHandlers, value); }
            remove { RemoveHandler(_deletedHandlers, value); }
        }

        public event RenamedEventHandler Renamed
        {
            add { AddRenamedHandler(value); }
            remove { RemoveRenamedHandler(value); }
        }

        public event ErrorEventHandler Error
        {
            add { AddErrorHandler(value); }
            remove { RemoveErrorHandler(value); }
        }

        private void AddHandler(List<FileSystemEventHandler> list, FileSystemEventHandler value)
        {
            if (value == null || _disposed) return;
            using (_lock.EnterScope())
            {
                list.Add(value);
            }
        }

        private void RemoveHandler(List<FileSystemEventHandler> list, FileSystemEventHandler value)
        {
            if (value == null || _disposed) return;
            using (_lock.EnterScope())
            {
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    if (list[i] == value)
                    {
                        list.RemoveAt(i);
                        break;
                    }
                }
            }
        }

        private void AddRenamedHandler(RenamedEventHandler value)
        {
            if (value == null || _disposed) return;
            using (_lock.EnterScope())
            {
                _renamedHandlers.Add(value);
            }
        }

        private void RemoveRenamedHandler(RenamedEventHandler value)
        {
            if (value == null || _disposed) return;
            using (_lock.EnterScope())
            {
                for (int i = _renamedHandlers.Count - 1; i >= 0; i--)
                {
                    if (_renamedHandlers[i] == value)
                    {
                        _renamedHandlers.RemoveAt(i);
                        break;
                    }
                }
            }
        }

        private void AddErrorHandler(ErrorEventHandler value)
        {
            if (value == null || _disposed) return;
            using (_lock.EnterScope())
            {
                _errorHandlers.Add(value);
            }
        }

        private void RemoveErrorHandler(ErrorEventHandler value)
        {
            if (value == null || _disposed) return;
            using (_lock.EnterScope())
            {
                for (int i = _errorHandlers.Count - 1; i >= 0; i--)
                {
                    if (_errorHandlers[i] == value)
                    {
                        _errorHandlers.RemoveAt(i);
                        break;
                    }
                }
            }
        }

        protected void OnCreated(FileSystemEventArgs e)
        {
            FileSystemEventHandler[] snapshot = SnapshotHandlers(_createdHandlers);
            for (int i = 0; i < snapshot.Length; i++)
                snapshot[i](this, e);
        }

        protected void OnChanged(FileSystemEventArgs e)
        {
            FileSystemEventHandler[] snapshot = SnapshotHandlers(_changedHandlers);
            for (int i = 0; i < snapshot.Length; i++)
                snapshot[i](this, e);
        }

        protected void OnDeleted(FileSystemEventArgs e)
        {
            FileSystemEventHandler[] snapshot = SnapshotHandlers(_deletedHandlers);
            for (int i = 0; i < snapshot.Length; i++)
                snapshot[i](this, e);
        }

        protected void OnRenamed(RenamedEventArgs e)
        {
            RenamedEventHandler[] snapshot;
            if (_disposed) return;
            using (_lock.EnterScope())
            {
                snapshot = _renamedHandlers.ToArray();
            }
            for (int i = 0; i < snapshot.Length; i++)
                snapshot[i](this, e);
        }

        protected void OnError(ErrorEventArgs e)
        {
            ErrorEventHandler[] snapshot;
            if (_disposed) return;
            using (_lock.EnterScope())
            {
                snapshot = _errorHandlers.ToArray();
            }
            for (int i = 0; i < snapshot.Length; i++)
                snapshot[i](this, e);
        }

        private FileSystemEventHandler[] SnapshotHandlers(List<FileSystemEventHandler> list)
        {
            if (_disposed) return Array.Empty<FileSystemEventHandler>();
            using (_lock.EnterScope())
            {
                return list.ToArray();
            }
        }

        public WaitForChangedResult WaitForChanged(WatcherChangeTypes changeType)
            => WaitForChanged(changeType, -1);

        public WaitForChangedResult WaitForChanged(WatcherChangeTypes changeType, TimeSpan timeout)
            => WaitForChanged(changeType, (int)timeout.TotalMilliseconds);

        public WaitForChangedResult WaitForChanged(WatcherChangeTypes changeType, int timeout)
        {
            if (_disposed) throw new ObjectDisposedException("FileSystemWatcher");
            if (timeout < -1) throw new ArgumentOutOfRangeException("timeout");

            var state = new WaitForChangedState();
            FileSystemEventHandler fsHandler = state.OnFileSystemEvent;
            RenamedEventHandler renameHandler = state.OnRenamedEvent;

            bool watchCreated = (changeType & WatcherChangeTypes.Created) != 0;
            bool watchDeleted = (changeType & WatcherChangeTypes.Deleted) != 0;
            bool watchChanged = (changeType & WatcherChangeTypes.Changed) != 0;
            bool watchRenamed = (changeType & WatcherChangeTypes.Renamed) != 0;

            if (watchCreated) Created += fsHandler;
            if (watchDeleted) Deleted += fsHandler;
            if (watchChanged) Changed += fsHandler;
            if (watchRenamed) Renamed += renameHandler;

            bool wasEnabled = EnableRaisingEvents;
            try
            {
                if (!wasEnabled) EnableRaisingEvents = true;
                bool signaled = state.Wait(timeout);
                return signaled ? state.Result : WaitForChangedResult.TimedOutResult;
            }
            finally
            {
                if (watchCreated) Created -= fsHandler;
                if (watchDeleted) Deleted -= fsHandler;
                if (watchChanged) Changed -= fsHandler;
                if (watchRenamed) Renamed -= renameHandler;
                if (!wasEnabled && !_disposed) EnableRaisingEvents = false;
                state.Dispose();
            }
        }

        private sealed class WaitForChangedState : IDisposable
        {
            private readonly ManualResetEvent _signal = new ManualResetEvent(false);
            private int _completed;
            public WaitForChangedResult Result;

            public void OnFileSystemEvent(object sender, FileSystemEventArgs e)
            {
                if (Interlocked.CompareExchange(ref _completed, 1, 0) == 0)
                {
                    Result = new WaitForChangedResult(e.ChangeType, e.Name, null, false);
                    _signal.Set();
                }
            }

            public void OnRenamedEvent(object sender, RenamedEventArgs e)
            {
                if (Interlocked.CompareExchange(ref _completed, 1, 0) == 0)
                {
                    Result = new WaitForChangedResult(e.ChangeType, e.Name, e.OldName, false);
                    _signal.Set();
                }
            }

            public bool Wait(int timeout) => _signal.WaitOne(timeout);

            public void Dispose() => _signal.Dispose();
        }

        private void RestartIfEnabled()
        {
            if (_enabled && !_disposed)
            {
                StopRaisingEvents();
                StartRaisingEvents();
            }
        }

        private void StartRaisingEvents()
        {
            if (_disposed) throw new ObjectDisposedException("FileSystemWatcher");
            if (string.IsNullOrEmpty(_path) || !Directory.Exists(_path))
                throw new IOException("Error reading the directory: " + _path);

            IntPtr handle = NativeOpen(_path);
            if ((nint)handle == (nint)0)
                throw new IOException("Failed to open directory for watching: " + _path);

            Volatile.Write(ref _dirHandle, (long)(nint)handle);
            Volatile.Write(ref _stopRequested, 0);
            Volatile.Write(ref _selfStopped, 0);
            Volatile.Write(ref _workerThreadId, 0);
            _enabled = true;

            var thread = new Thread(MonitorLoop);
            thread.IsBackground = true;
            _workerThread = thread;
            thread.Start();
        }

        private void StopRaisingEvents()
        {
            Thread t = _workerThread;
            if (!_enabled && Volatile.Read(ref _dirHandle) == 0L && t == null)
                return;

            _enabled = false;
            int workerId = Volatile.Read(ref _workerThreadId);
            bool isSelfStop = (workerId != 0 && workerId == Thread.CurrentThreadId);
            if (isSelfStop)
            {
                Volatile.Write(ref _selfStopped, 1);
            }
            Volatile.Write(ref _stopRequested, 1);

            long h = Volatile.Read(ref _dirHandle);
            if (h != 0L)
            {
                NativeCancel((IntPtr)(nint)h);
            }

            if (!isSelfStop)
            {
                if (t != null)
                {
                    t.Join();
                    _workerThread = null;
                }
                CloseDirectoryHandle();
            }
        }

        private void CloseDirectoryHandle()
        {
            long h = Interlocked.Exchange(ref _dirHandle, 0L);
            if (h != 0L)
            {
                NativeClose((IntPtr)(nint)h);
            }
        }

        private void MonitorLoop()
        {
            Volatile.Write(ref _workerThreadId, Thread.CurrentThreadId);
            byte[] buffer = new byte[_internalBufferSize];

            try
            {
                while (Volatile.Read(ref _stopRequested) == 0)
                {
                    long h = Volatile.Read(ref _dirHandle);
                    if (h == 0L) break;

                    int bytesRead = NativeRead(
                        (IntPtr)(nint)h,
                        buffer,
                        _includeSubdirectories ? 1 : 0,
                        (int)_notifyFilter);

                    if (Volatile.Read(ref _stopRequested) != 0) break;

                    if (bytesRead > 0)
                    {
                        ProcessNotifications(buffer, bytesRead);
                    }
                    else if (bytesRead == 0)
                    {
                        break;
                    }
                    else if (bytesRead == -2)
                    {
                        OnError(new ErrorEventArgs(new IOException("Too many changes at once in directory: " + _path)));
                    }
                    else
                    {
                        OnError(new ErrorEventArgs(new IOException("ReadDirectoryChangesW failed on: " + _path)));
                        break;
                    }
                }
            }
            finally
            {
                Volatile.Write(ref _workerThreadId, 0);
                if (Volatile.Read(ref _selfStopped) != 0)
                {
                    CloseDirectoryHandle();
                    _workerThread = null;
                }
            }
        }

        private void ProcessNotifications(byte[] buffer, int bytesRead)
        {
            int offset = 0;
            string pendingOldName = null;

            while (offset >= 0 && offset + 12 <= bytesRead)
            {
                int nextEntryOffset = ReadInt32LE(buffer, offset);
                int action = ReadInt32LE(buffer, offset + 4);
                int fileNameLength = ReadInt32LE(buffer, offset + 8);

                if (fileNameLength < 0 || offset + 12 + fileNameLength > bytesRead)
                    break;

                string name = NativeDecodeName(buffer, offset + 12, fileNameLength);

                if (action == FileActionRenamedOldName)
                {
                    if (pendingOldName != null)
                    {
                        DispatchRenamed(null, pendingOldName);
                    }
                    pendingOldName = name;
                }
                else if (action == FileActionRenamedNewName)
                {
                    DispatchRenamed(name, pendingOldName);
                    pendingOldName = null;
                }
                else
                {
                    if (pendingOldName != null)
                    {
                        DispatchRenamed(null, pendingOldName);
                        pendingOldName = null;
                    }

                    if (MatchesFilter(name, _filter))
                    {
                        if (action == FileActionAdded)
                            OnCreated(new FileSystemEventArgs(WatcherChangeTypes.Created, _path, name));
                        else if (action == FileActionRemoved)
                            OnDeleted(new FileSystemEventArgs(WatcherChangeTypes.Deleted, _path, name));
                        else if (action == FileActionModified)
                            OnChanged(new FileSystemEventArgs(WatcherChangeTypes.Changed, _path, name));
                    }
                }

                if (nextEntryOffset <= 0) break;
                offset += nextEntryOffset;
            }

            if (pendingOldName != null)
            {
                DispatchRenamed(null, pendingOldName);
            }
        }

        private void DispatchRenamed(string newName, string oldName)
        {
            string filter = _filter;
            bool matchNew = newName != null && MatchesFilter(newName, filter);
            bool matchOld = oldName != null && MatchesFilter(oldName, filter);
            if (matchNew || matchOld)
            {
                OnRenamed(new RenamedEventArgs(WatcherChangeTypes.Renamed, _path, newName, oldName));
            }
        }

        private static int ReadInt32LE(byte[] buf, int offset)
        {
            return buf[offset]
                 | (buf[offset + 1] << 8)
                 | (buf[offset + 2] << 16)
                 | (buf[offset + 3] << 24);
        }

        private static bool MatchesFilter(string relativePath, string filter)
        {
            if (string.IsNullOrEmpty(filter) || filter == "*" || filter == "*.*")
                return true;
            if (string.IsNullOrEmpty(relativePath))
                return false;

            // Match against file name segment (standard .NET FileSystemWatcher behavior)
            int start = 0;
            for (int i = relativePath.Length - 1; i >= 0; i--)
            {
                char c = relativePath[i];
                if (c == '\\' || c == '/')
                {
                    start = i + 1;
                    break;
                }
            }

            return WildcardMatch(relativePath, start, filter);
        }

        private static bool WildcardMatch(string text, int textStart, string pattern)
        {
            int ti = textStart;
            int pi = 0;
            int starIdx = -1;
            int matchIdx = textStart;

            while (ti < text.Length)
            {
                if (pi < pattern.Length && (pattern[pi] == '?' ||
                    char.ToUpperInvariant(pattern[pi]) == char.ToUpperInvariant(text[ti])))
                {
                    ti++;
                    pi++;
                }
                else if (pi < pattern.Length && pattern[pi] == '*')
                {
                    starIdx = pi;
                    matchIdx = ti;
                    pi++;
                }
                else if (starIdx != -1)
                {
                    pi = starIdx + 1;
                    matchIdx++;
                    ti = matchIdx;
                }
                else
                {
                    return false;
                }
            }

            while (pi < pattern.Length && pattern[pi] == '*')
                pi++;

            return pi == pattern.Length;
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                StopRaisingEvents();
                _disposed = true;
                if (disposing)
                {
                    if (_lock != null)
                    {
                        using (_lock.EnterScope())
                        {
                            _createdHandlers.Clear();
                            _changedHandlers.Clear();
                            _deletedHandlers.Clear();
                            _renamedHandlers.Clear();
                            _errorHandlers.Clear();
                        }
                        _lock.Dispose();
                        _lock = null;
                    }
                    _workerThread = null;
                }
            }
        }

        public void Dispose()
        {
            Dispose(true);
        }
    }
}
