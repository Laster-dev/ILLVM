using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace System.Net.Sockets
{
    /// <summary>
    /// 实现 Berkeley / Winsock2 套接字接口（按需链接 ws2_32.dll，零 CRT，ARC 自动 RAII 关闭套接字）。
    /// </summary>
    public class Socket : IDisposable
    {
        private long _handle;
        private bool _connected;
        private readonly AddressFamily _addressFamily;
        private readonly SocketType _socketType;
        private readonly ProtocolType _protocolType;

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_sock_create")]      private static extern long NativeCreate(int af, int type, int proto);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_sock_bind_v4")]     private static extern bool NativeBindV4(long sock, uint ipNet, int port);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_sock_listen")]      private static extern bool NativeListen(long sock, int backlog);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_sock_accept")]      private static extern long NativeAccept(long sock, out uint ipNet, out int port);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_sock_connect_v4")]  private static extern bool NativeConnectV4(long sock, uint ipNet, int port);
        [DllImport("illvm_runtime", EntryPoint = "illvm_sock_sendto_bytes")]    private static extern int NativeSendTo(long sock, byte[] data, int offset, int count, uint ipNet, int port);
        [DllImport("illvm_runtime", EntryPoint = "illvm_sock_recvfrom_bytes")]  private static extern int NativeRecvFrom(long sock, byte[] buf, int offset, int count, out uint ipNet, out int port);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_sock_shutdown")]    private static extern bool NativeShutdown(long sock, int how);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_sock_set_opt_int")] private static extern bool NativeSetOptInt(long sock, int level, int optname, int val);
        [DllImport("illvm_runtime", EntryPoint = "illvm_sock_get_opt_int")]     private static extern bool NativeGetOptInt(long sock, int level, int optname, out int val);
        [DllImport("illvm_runtime", EntryPoint = "illvm_sock_select_multi")]    private static extern int NativeSelectMulti(long[] rH, int rC, int[] rR, long[] wH, int wC, int[] wR, long[] eH, int eC, int[] eR, int microSeconds);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_sock_last_error")]  private static extern int NativeLastError();
        [DllImport("illvm_runtime", EntryPoint = "illvm_sock_poll")]            private static extern int NativePoll(long sock, int microSeconds, int mode);
        [DllImport("illvm_runtime", EntryPoint = "illvm_sock_available")]       private static extern int NativeAvailable(long sock);
        [DllImport("illvm_runtime", EntryPoint = "illvm_sock_last_error")]      private static extern int NativePollLastError();

        public Socket(AddressFamily addressFamily, SocketType socketType, ProtocolType protocolType)
        {
            _addressFamily = addressFamily;
            _socketType = socketType;
            _protocolType = protocolType;
            _handle = NativeCreate((int)addressFamily, (int)socketType, (int)protocolType);
            if (_handle < 0) throw new SocketException(NativeLastError());
        }

        internal Socket(long existingHandle, AddressFamily af, SocketType st, ProtocolType pt, bool connected)
        {
            _handle = existingHandle;
            _addressFamily = af;
            _socketType = st;
            _protocolType = pt;
            _connected = connected;
        }

        public AddressFamily AddressFamily => _addressFamily;
        public SocketType SocketType => _socketType;
        public ProtocolType ProtocolType => _protocolType;
        public bool Connected => _connected && _handle >= 0;
        public int Available
        {
            get
            {
                if (_handle < 0) throw new ObjectDisposedException("Socket");
                int avail = NativeAvailable(_handle);
                if (avail < 0) throw new SocketException(NativePollLastError());
                return avail;
            }
        }
        internal long Handle => _handle;

        public bool Poll(int microSeconds, SelectMode mode)
        {
            if (_handle < 0) throw new ObjectDisposedException("Socket");
            int m = (int)mode;
            if (m < 0 || m > 2) throw new ArgumentOutOfRangeException("mode");
            int rc = NativePoll(_handle, microSeconds, m);
            if (rc < 0) throw new SocketException(NativePollLastError());
            return rc > 0;
        }

        public void SetSocketOption(SocketOptionLevel optionLevel, SocketOptionName optionName, int optionValue)
        {
            if (!NativeSetOptInt(_handle, (int)optionLevel, (int)optionName, optionValue))
                throw new SocketException(NativeLastError());
        }

        public void SetSocketOption(SocketOptionLevel optionLevel, SocketOptionName optionName, bool optionValue)
            => SetSocketOption(optionLevel, optionName, optionValue ? 1 : 0);

        public int GetSocketOption(SocketOptionLevel optionLevel, SocketOptionName optionName)
        {
            if (_handle < 0) throw new ObjectDisposedException("Socket");
            if (!NativeGetOptInt(_handle, (int)optionLevel, (int)optionName, out int val))
                throw new SocketException(NativeLastError());
            return val;
        }

        public int SendBufferSize
        {
            get => GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.SendBuffer);
            set => SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.SendBuffer, value);
        }

        public int ReceiveBufferSize
        {
            get => GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReceiveBuffer);
            set => SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReceiveBuffer, value);
        }

        public int SendTimeout
        {
            get => GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.SendTimeout);
            set => SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.SendTimeout, value);
        }

        public int ReceiveTimeout
        {
            get => GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReceiveTimeout);
            set => SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReceiveTimeout, value);
        }

        public bool NoDelay
        {
            get => GetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.NoDelay) != 0;
            set => SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.NoDelay, value);
        }

        public bool DontFragment
        {
            get => GetSocketOption(SocketOptionLevel.IP, SocketOptionName.DontFragment) != 0;
            set => SetSocketOption(SocketOptionLevel.IP, SocketOptionName.DontFragment, value);
        }

        public short Ttl
        {
            get => (short)GetSocketOption(SocketOptionLevel.IP, SocketOptionName.IPTimeToLive);
            set => SetSocketOption(SocketOptionLevel.IP, SocketOptionName.IPTimeToLive, value);
        }

        public static void Select(
            Collections.Generic.List<Socket> checkRead,
            Collections.Generic.List<Socket> checkWrite,
            Collections.Generic.List<Socket> checkError,
            int microSeconds)
        {
            int rC = checkRead != null ? checkRead.Count : 0;
            int wC = checkWrite != null ? checkWrite.Count : 0;
            int eC = checkError != null ? checkError.Count : 0;
            if (rC == 0 && wC == 0 && eC == 0) return;

            long[] rH = rC > 0 ? new long[rC] : null;
            int[] rR = rC > 0 ? new int[rC] : null;
            for (int i = 0; i < rC; i++) rH[i] = checkRead[i] != null ? checkRead[i]._handle : -1;

            long[] wH = wC > 0 ? new long[wC] : null;
            int[] wR = wC > 0 ? new int[wC] : null;
            for (int i = 0; i < wC; i++) wH[i] = checkWrite[i] != null ? checkWrite[i]._handle : -1;

            long[] eH = eC > 0 ? new long[eC] : null;
            int[] eR = eC > 0 ? new int[eC] : null;
            for (int i = 0; i < eC; i++) eH[i] = checkError[i] != null ? checkError[i]._handle : -1;

            int rc = NativeSelectMulti(rH, rC, rR, wH, wC, wR, eH, eC, eR, microSeconds);
            if (rc < 0) throw new SocketException(NativeLastError());

            if (checkRead != null)
            {
                for (int i = rC - 1; i >= 0; i--)
                    if (rR[i] == 0) checkRead.RemoveAt(i);
            }
            if (checkWrite != null)
            {
                for (int i = wC - 1; i >= 0; i--)
                    if (wR[i] == 0) checkWrite.RemoveAt(i);
            }
            if (checkError != null)
            {
                for (int i = eC - 1; i >= 0; i--)
                    if (eR[i] == 0) checkError.RemoveAt(i);
            }
        }

        public void Bind(EndPoint localEP)
        {
            var ep = localEP as IPEndPoint;
            if (ep == null) throw new ArgumentException("Only IPEndPoint is supported.");
            if (!NativeBindV4(_handle, ep.Address.RawAddress, ep.Port))
                throw new SocketException(NativeLastError());
        }

        public void Listen(int backlog)
        {
            if (!NativeListen(_handle, backlog))
                throw new SocketException(NativeLastError());
        }

        public Socket Accept()
        {
            uint ip;
            int port;
            long client = NativeAccept(_handle, out ip, out port);
            if (client < 0) throw new SocketException(NativeLastError());
            return new Socket(client, _addressFamily, _socketType, _protocolType, connected: true);
        }

        public void Connect(EndPoint remoteEP)
        {
            var ep = remoteEP as IPEndPoint;
            if (ep == null) throw new ArgumentException("Only IPEndPoint is supported.");
            if (!NativeConnectV4(_handle, ep.Address.RawAddress, ep.Port))
                throw new SocketException(NativeLastError());
            _connected = true;
        }

        public void Connect(IPAddress address, int port) => Connect(new IPEndPoint(address, port));

        public void Connect(string host, int port)
        {
            IPAddress[] addrs = Dns.GetHostAddresses(host);
            Connect(addrs[0], port);
        }

        public int Send(byte[] buffer) => Send(buffer, 0, buffer != null ? buffer.Length : 0);

        public int Send(byte[] buffer, int offset, int size)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            int n = RuntimeHelpers.TcpSendBytes(_handle, buffer, offset, size);
            if (n < 0) throw new SocketException(NativeLastError());
            return n;
        }

        public int Receive(byte[] buffer) => Receive(buffer, 0, buffer != null ? buffer.Length : 0);

        public int Receive(byte[] buffer, int offset, int size)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            int n = RuntimeHelpers.TcpRecvBytes(_handle, buffer, offset, size);
            if (n < 0) throw new SocketException(NativeLastError());
            return n;
        }

        public int SendTo(byte[] buffer, int offset, int size, EndPoint remoteEP)
        {
            var ep = remoteEP as IPEndPoint;
            if (ep == null) throw new ArgumentException("Only IPEndPoint is supported.");
            int n = NativeSendTo(_handle, buffer, offset, size, ep.Address.RawAddress, ep.Port);
            if (n < 0) throw new SocketException(NativeLastError());
            return n;
        }

        public int ReceiveFrom(byte[] buffer, int offset, int size, ref EndPoint remoteEP)
        {
            uint ip;
            int port;
            int n = NativeRecvFrom(_handle, buffer, offset, size, out ip, out port);
            if (n < 0) throw new SocketException(NativeLastError());
            remoteEP = new IPEndPoint(new IPAddress(ip), port);
            return n;
        }

        public void Shutdown(SocketShutdown how) => NativeShutdown(_handle, (int)how);

        public Task<int> ReceiveAsync(byte[] buffer, int offset, int count)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            var tcs = new TaskCompletionSource<int>();
            int ok = AsyncRuntimeNative.SockRecvAsync(_handle, buffer, offset, count, (nbytes, err) =>
            {
                if (err != 0) tcs.TrySetException(new SocketException(err));
                else tcs.TrySetResult(nbytes);
            });
            if (ok == 0) tcs.TrySetException(new SocketException(-1));
            return tcs.Task;
        }

        public Task<int> SendAsync(byte[] buffer, int offset, int count)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            var tcs = new TaskCompletionSource<int>();
            int ok = AsyncRuntimeNative.SockSendAsync(_handle, buffer, offset, count, (nbytes, err) =>
            {
                if (err != 0) tcs.TrySetException(new SocketException(err));
                else tcs.TrySetResult(nbytes);
            });
            if (ok == 0) tcs.TrySetException(new SocketException(-1));
            return tcs.Task;
        }

        public void Close()
        {
            if (_handle >= 0)
            {
                _connected = false;
                RuntimeHelpers.TcpClose(_handle);
                _handle = -1;
            }
        }

        public void Dispose() => Close();
    }

    /// <summary>提供用于网络访问的基础数据流（继承自 System.IO.Stream，100% 对齐同步 NetworkStream）。</summary>
    public class NetworkStream : Stream
    {
        private Socket _socket;
        private readonly bool _ownsSocket;
        private readonly bool _readable;
        private readonly bool _writeable;
        private int _readTimeout = -1;
        private int _writeTimeout = -1;

        public NetworkStream(Socket socket) : this(socket, FileAccess.ReadWrite, ownsSocket: false) { }
        public NetworkStream(Socket socket, bool ownsSocket) : this(socket, FileAccess.ReadWrite, ownsSocket) { }
        public NetworkStream(Socket socket, FileAccess access) : this(socket, access, ownsSocket: false) { }

        public NetworkStream(Socket socket, FileAccess access, bool ownsSocket)
        {
            _socket = socket ?? throw new ArgumentNullException("socket");
            _ownsSocket = ownsSocket;
            _readable = (access & FileAccess.Read) != 0;
            _writeable = (access & FileAccess.Write) != 0;
        }

        public Socket Socket => _socket;
        public override bool CanRead => _socket != null && _readable;
        public override bool CanSeek => false;
        public override bool CanWrite => _socket != null && _writeable;
        public override bool CanTimeout => true;
        public virtual bool DataAvailable => _socket != null && _socket.Available > 0;
        public override int ReadTimeout { get => _readTimeout; set => _readTimeout = value; }
        public override int WriteTimeout { get => _writeTimeout; set => _writeTimeout = value; }
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => _socket.Receive(buffer, offset, count);
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<int>(cancellationToken);
            return _socket.ReceiveAsync(buffer, offset, count);
        }
        public override int Read(Span<byte> buffer) => base.Read(buffer);
        public override int ReadByte() => base.ReadByte();
        public override void Write(byte[] buffer, int offset, int count) => _socket.Send(buffer, offset, count);
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            return _socket.SendAsync(buffer, offset, count);
        }
        public override void Write(ReadOnlySpan<byte> buffer) => base.Write(buffer);
        public override void WriteByte(byte value) => base.WriteByte(value);
        public override void Flush() { }
        public override Task FlushAsync(CancellationToken cancellationToken) => cancellationToken.IsCancellationRequested ? Task.FromCanceled(cancellationToken) : Task.CompletedTask;
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => base.ReadAsync(buffer, cancellationToken);
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => base.WriteAsync(buffer, cancellationToken);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public void Close(int timeout) => Dispose();
        public void Close(TimeSpan timeout) => Dispose();

        public override void Dispose()
        {
            if (_socket != null)
            {
                if (_ownsSocket) _socket.Close();
                _socket = null;
            }
        }
    }

    public readonly struct UdpReceiveResult : IEquatable<UdpReceiveResult>
    {
        public byte[] Buffer { get; }
        public IPEndPoint RemoteEndPoint { get; }

        public UdpReceiveResult(byte[] buffer, IPEndPoint remoteEndPoint)
        {
            Buffer = buffer ?? throw new ArgumentNullException("buffer");
            RemoteEndPoint = remoteEndPoint ?? throw new ArgumentNullException("remoteEndPoint");
        }

        public bool Equals(UdpReceiveResult other)
            => ReferenceEquals(Buffer, other.Buffer) && Equals(RemoteEndPoint, other.RemoteEndPoint);
        public override bool Equals(object obj) => obj is UdpReceiveResult other && Equals(other);
        public override int GetHashCode() => (Buffer != null ? Buffer.GetHashCode() : 0) ^ (RemoteEndPoint != null ? RemoteEndPoint.GetHashCode() : 0);
        public static bool operator ==(UdpReceiveResult left, UdpReceiveResult right) => left.Equals(right);
        public static bool operator !=(UdpReceiveResult left, UdpReceiveResult right) => !left.Equals(right);
    }

    /// <summary>提供用户数据报协议 (UDP) 网络服务（100% 对齐同步 UdpClient，按需链接 ws2_32，ARC 自动 RAII 关闭）。</summary>
    public sealed class UdpClient : IDisposable
    {
        private Socket _client;
        private IPEndPoint _defaultRemote;

        public UdpClient() : this(AddressFamily.InterNetwork) { }

        public UdpClient(AddressFamily family)
        {
            _client = new Socket(family, SocketType.Dgram, ProtocolType.Udp);
        }

        public UdpClient(int port) : this(port, AddressFamily.InterNetwork) { }

        public UdpClient(int port, AddressFamily family)
        {
            _client = new Socket(family, SocketType.Dgram, ProtocolType.Udp);
            _client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _client.Bind(new IPEndPoint(IPAddress.Any, port));
        }

        public UdpClient(IPEndPoint localEP)
        {
            _client = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            _client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _client.Bind(localEP);
        }

        public UdpClient(string hostname, int port) : this()
        {
            Connect(hostname, port);
        }

        public Socket Client { get => _client; set => _client = value; }
        public int Available => _client != null ? _client.Available : 0;
        public bool DontFragment { get; set; }
        public bool EnableBroadcast { get; set; }
        public bool ExclusiveAddressUse { get; set; }
        public bool MulticastLoopback { get; set; } = true;
        public short Ttl { get; set; } = 128;

        public void AllowNatTraversal(bool allowed) { }
        public void Connect(IPEndPoint endPoint) { _defaultRemote = endPoint ?? throw new ArgumentNullException("endPoint"); }
        public void Connect(IPAddress addr, int port) => Connect(new IPEndPoint(addr, port));
        public void Connect(string hostname, int port) => Connect(new IPEndPoint(Dns.GetHostAddresses(hostname)[0], port));

        public void JoinMulticastGroup(IPAddress multicastAddr) { }
        public void JoinMulticastGroup(IPAddress multicastAddr, IPAddress localAddress) { }
        public void JoinMulticastGroup(IPAddress multicastAddr, int timeToLive) { }
        public void JoinMulticastGroup(int ifindex, IPAddress multicastAddr) { }
        public void DropMulticastGroup(IPAddress multicastAddr) { }
        public void DropMulticastGroup(IPAddress multicastAddr, int ifindex) { }

        public int Send(byte[] dgram, int bytes) => _client.SendTo(dgram, 0, bytes, _defaultRemote);
        public int Send(ReadOnlySpan<byte> datagram) => Send(datagram.ToArray(), datagram.Length);
        public int Send(ReadOnlySpan<byte> datagram, IPEndPoint endPoint) => Send(datagram.ToArray(), datagram.Length, endPoint);
        public int Send(ReadOnlySpan<byte> datagram, string hostname, int port) => Send(datagram.ToArray(), datagram.Length, hostname, port);

        public int Send(byte[] dgram, int bytes, IPEndPoint endPoint)
            => _client.SendTo(dgram, 0, bytes, endPoint);

        public int Send(byte[] dgram, int bytes, string hostname, int port)
            => _client.SendTo(dgram, 0, bytes, new IPEndPoint(Dns.GetHostAddresses(hostname)[0], port));

        public byte[] Receive(ref IPEndPoint remoteEP)
        {
            byte[] buf = new byte[65507];
            EndPoint ep = remoteEP ?? new IPEndPoint(IPAddress.Any, 0);
            int n = _client.ReceiveFrom(buf, 0, buf.Length, ref ep);
            remoteEP = ep as IPEndPoint;
            byte[] trimmed = new byte[n];
            for (int i = 0; i < n; i++) trimmed[i] = buf[i];
            return trimmed;
        }

        public Task<int> SendAsync(byte[] datagram, int bytes) => Task.Run(() => Send(datagram, bytes));
        public Task<int> SendAsync(byte[] datagram, int bytes, IPEndPoint endPoint) => Task.Run(() => Send(datagram, bytes, endPoint));
        public Task<int> SendAsync(byte[] datagram, int bytes, string hostname, int port) => Task.Run(() => Send(datagram, bytes, hostname, port));
        public ValueTask<int> SendAsync(ReadOnlyMemory<byte> datagram, CancellationToken cancellationToken = default)
            => cancellationToken.IsCancellationRequested ? ValueTask.FromCanceled<int>(cancellationToken) : new ValueTask<int>(Task.Run(() => Send(datagram.Span)));
        public ValueTask<int> SendAsync(ReadOnlyMemory<byte> datagram, IPEndPoint endPoint, CancellationToken cancellationToken = default)
            => cancellationToken.IsCancellationRequested ? ValueTask.FromCanceled<int>(cancellationToken) : new ValueTask<int>(Task.Run(() => Send(datagram.Span, endPoint)));
        public ValueTask<int> SendAsync(ReadOnlyMemory<byte> datagram, string hostname, int port, CancellationToken cancellationToken = default)
            => cancellationToken.IsCancellationRequested ? ValueTask.FromCanceled<int>(cancellationToken) : new ValueTask<int>(Task.Run(() => Send(datagram.Span, hostname, port)));

        public Task<UdpReceiveResult> ReceiveAsync() => Task.Run(() =>
        {
            IPEndPoint ep = new IPEndPoint(IPAddress.Any, 0);
            byte[] buf = Receive(ref ep);
            return new UdpReceiveResult(buf, ep);
        });

        public ValueTask<UdpReceiveResult> ReceiveAsync(CancellationToken cancellationToken)
            => cancellationToken.IsCancellationRequested ? ValueTask.FromCanceled<UdpReceiveResult>(cancellationToken) : new ValueTask<UdpReceiveResult>(ReceiveAsync());

        public void Close()
        {
            if (_client != null) { _client.Close(); _client = null; }
        }

        public void Dispose() => Close();
    }
}
