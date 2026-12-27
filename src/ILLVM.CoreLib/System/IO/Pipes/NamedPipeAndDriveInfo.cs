using System.Runtime.InteropServices;

namespace System.IO.Pipes
{
    public enum PipeDirection
    {
        In = 1,
        Out = 2,
        InOut = 3
    }

    public abstract class PipeStream : Stream
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_pipe_read")]          internal static extern int NativeRead(IntPtr h, byte[] buf, int off, int count);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pipe_write")]         internal static extern int NativeWrite(IntPtr h, byte[] buf, int off, int count);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pipe_flush")]         internal static extern void NativeFlush(IntPtr h);
        [DllImport("illvm_runtime", EntryPoint = "illvm_sysio_close_handle")] internal static extern void NativeClose(IntPtr h);

        protected IntPtr _handle;
        protected bool _isConnected;
        protected readonly PipeDirection _direction;
        protected bool _disposed;

        protected PipeStream(PipeDirection direction) { _direction = direction; }

        public bool IsConnected => _isConnected && !_disposed;
        public override bool CanRead => !_disposed && (_direction == PipeDirection.In || _direction == PipeDirection.InOut);
        public override bool CanWrite => !_disposed && (_direction == PipeDirection.Out || _direction == PipeDirection.InOut);
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException("PipeStream does not support Length.");
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_disposed) throw new ObjectDisposedException("PipeStream");
            if (buffer == null) throw new ArgumentNullException("buffer");
            return NativeRead(_handle, buffer, offset, count);
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (_disposed) throw new ObjectDisposedException("PipeStream");
            if (buffer == null) throw new ArgumentNullException("buffer");
            NativeWrite(_handle, buffer, offset, count);
        }

        public override void Flush()
        {
            if (!_disposed && (nint)_handle != (nint)0) NativeFlush(_handle);
        }

        public override void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                _isConnected = false;
                if ((nint)_handle != (nint)0)
                {
                    NativeClose(_handle);
                    _handle = default(IntPtr);
                }
            }
            base.Dispose();
        }
    }

    public enum PipeTransmissionMode
    {
        Byte = 0,
        Message = 1
    }

    [Flags]
    public enum PipeOptions
    {
        None = 0,
        WriteThrough = unchecked((int)0x80000000),
        Asynchronous = 0x40000000,
        CurrentUserOnly = 0x20000000,
        FirstPipeInstance = 0x00080000
    }

    /// <summary>命名管道服务端（纯 Win32 CreateNamedPipeW，零 CRT、ARC 自动关闭）。</summary>
    public sealed class NamedPipeServerStream : PipeStream
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_pipe_create_server")]   private static extern IntPtr NativeCreate(string fullName, int dir, int maxInst, int outBuf, int inBuf);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pipe_wait_connection")] private static extern bool NativeWait(IntPtr h);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pipe_disconnect")]      private static extern void NativeDisconnect(IntPtr h);

        public NamedPipeServerStream(string pipeName) : this(pipeName, PipeDirection.InOut, 1) { }
        public NamedPipeServerStream(string pipeName, PipeDirection direction, int maxNumberOfServerInstances = 1)
            : this(pipeName, direction, maxNumberOfServerInstances, PipeTransmissionMode.Byte, PipeOptions.None) { }

        public NamedPipeServerStream(string pipeName, PipeDirection direction, int maxNumberOfServerInstances, PipeTransmissionMode transmissionMode, PipeOptions options)
            : base(direction)
        {
            if (string.IsNullOrEmpty(pipeName)) throw new ArgumentException("Pipe name cannot be empty.", "pipeName");
            string fullName = pipeName.StartsWith(@"\\.\pipe\") ? pipeName : (@"\\.\pipe\" + pipeName);
            _handle = NativeCreate(fullName, (int)direction, maxNumberOfServerInstances, 4096, 4096);
            if ((nint)_handle == (nint)0) throw new IOException("CreateNamedPipeW failed: " + pipeName);
        }

        public void WaitForConnection()
        {
            if (_disposed) throw new ObjectDisposedException("NamedPipeServerStream");
            if (!NativeWait(_handle)) throw new IOException("ConnectNamedPipe failed.");
            _isConnected = true;
        }

        public Threading.Tasks.Task WaitForConnectionAsync(Threading.CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Threading.Tasks.Task.Run(() => WaitForConnection(), cancellationToken);
        }

        public void Disconnect()
        {
            if (!_disposed && (nint)_handle != (nint)0)
            {
                NativeDisconnect(_handle);
                _isConnected = false;
            }
        }
    }

    /// <summary>命名管道客户端（纯 Win32 CreateFileW + WaitNamedPipeW，零 CRT）。</summary>
    public sealed class NamedPipeClientStream : PipeStream
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_pipe_connect_client")] private static extern IntPtr NativeConnect(string fullName, int dir, int timeoutMs);

        private readonly string _fullName;

        public NamedPipeClientStream(string pipeName) : this(".", pipeName, PipeDirection.InOut) { }
        public NamedPipeClientStream(string serverName, string pipeName, PipeDirection direction = PipeDirection.InOut)
            : base(direction)
        {
            if (string.IsNullOrEmpty(pipeName)) throw new ArgumentException("Pipe name cannot be empty.", "pipeName");
            string srv = string.IsNullOrEmpty(serverName) ? "." : serverName;
            _fullName = @"\\" + srv + @"\pipe\" + pipeName;
        }

        public void Connect(int timeout = -1)
        {
            if (_disposed) throw new ObjectDisposedException("NamedPipeClientStream");
            _handle = NativeConnect(_fullName, (int)_direction, timeout);
            if ((nint)_handle == (nint)0) throw new TimeoutException("Could not connect to named pipe: " + _fullName);
            _isConnected = true;
        }
    }
}

namespace System.IO
{
    public enum DriveType
    {
        Unknown = 0,
        NoRootDirectory = 1,
        Removable = 2,
        Fixed = 3,
        Network = 4,
        CDRom = 5,
        Ram = 6
    }

    /// <summary>提供逻辑驱动器信息（纯 Win32 GetLogicalDrives / GetDriveTypeW / GetDiskFreeSpaceExW，零 CRT）。</summary>
    public sealed class DriveInfo
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_drive_get_mask")]  private static extern int NativeGetMask();
        [DllImport("illvm_runtime", EntryPoint = "illvm_drive_get_type")]  private static extern int NativeGetType(string rootPath);
        [DllImport("illvm_runtime", EntryPoint = "illvm_drive_get_space")] private static extern bool NativeGetSpace(string rootPath, out long avail, out long total, out long free);

        public string Name { get; }

        public DriveInfo(string driveName)
        {
            if (string.IsNullOrWhiteSpace(driveName)) throw new ArgumentException("Drive name cannot be empty.", "driveName");
            char c = char.ToUpperInvariant(driveName[0]);
            Name = c.ToString() + @":\";
        }

        public DriveType DriveType => (DriveType)NativeGetType(Name);
        public DirectoryInfo RootDirectory => new DirectoryInfo(Name);

        public bool IsReady => NativeGetSpace(Name, out _, out _, out _);

        public long AvailableFreeSpace => NativeGetSpace(Name, out long a, out _, out _) ? a : throw new IOException("Drive not ready: " + Name);
        public long TotalSize => NativeGetSpace(Name, out _, out long t, out _) ? t : throw new IOException("Drive not ready: " + Name);
        public long TotalFreeSpace => NativeGetSpace(Name, out _, out _, out long f) ? f : throw new IOException("Drive not ready: " + Name);

        public static DriveInfo[] GetDrives()
        {
            int mask = NativeGetMask();
            var list = new Collections.Generic.List<DriveInfo>();
            for (int i = 0; i < 26; i++)
            {
                if ((mask & (1 << i)) != 0)
                {
                    char c = (char)('A' + i);
                    list.Add(new DriveInfo(c.ToString() + @":\"));
                }
            }
            return list.ToArray();
        }

        public override string ToString() => Name;
    }
}
