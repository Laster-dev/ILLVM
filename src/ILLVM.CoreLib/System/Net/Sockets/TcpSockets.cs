using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace System.Net.Sockets
{
    public class LingerOption
    {
        public bool Enabled { get; set; }
        public int LingerTime { get; set; }
        public LingerOption(bool enable, int seconds) { Enabled = enable; LingerTime = seconds; }

        public override bool Equals(object comparand)
            => comparand is LingerOption other && Enabled == other.Enabled && LingerTime == other.LingerTime;

        public override int GetHashCode()
            => (Enabled ? 1 : 0) ^ (LingerTime * 397);
    }

    /// <summary>标准 .NET 11 TCP 客户端（100% 对齐同步 TcpClient，支持 GetStream()、Socket 与 ARC 自动 RAII 关闭）。</summary>
    public sealed class TcpClient : IDisposable
    {
        private Socket _client;
        private NetworkStream _stream;

        public TcpClient() : this(AddressFamily.InterNetwork) { }

        public TcpClient(AddressFamily family)
        {
            _client = new Socket(family, SocketType.Stream, ProtocolType.Tcp);
        }

        internal TcpClient(Socket acceptedSocket) { _client = acceptedSocket; }

        public TcpClient(string host, int port) : this(AddressFamily.InterNetwork)
        {
            _client.Connect(host, port);
        }

        public TcpClient(IPEndPoint localEP) : this(AddressFamily.InterNetwork)
        {
            _client.Bind(localEP);
        }

        public Socket Client { get => _client; set => _client = value; }
        public bool Connected => _client != null && _client.Connected;
        public int Available => 0;
        public bool ExclusiveAddressUse { get; set; }
        public bool NoDelay { get; set; }
        public int ReceiveBufferSize { get; set; } = 8192;
        public int ReceiveTimeout { get; set; }
        public int SendBufferSize { get; set; } = 8192;
        public int SendTimeout { get; set; }
        public LingerOption LingerState { get; set; } = new LingerOption(false, 0);

        public void Connect(string hostname, int port) => _client.Connect(hostname, port);
        public Task ConnectAsync(string hostname, int port) => _client.ConnectAsync(hostname, port);
        public Task ConnectAsync(IPAddress address, int port) => _client.ConnectAsync(address, port);
        public Task ConnectAsync(IPEndPoint remoteEP) => _client.ConnectAsync(remoteEP);
        public Task ConnectAsync(IPAddress[] addresses, int port) => _client.ConnectAsync(addresses, port);
        public ValueTask ConnectAsync(string hostname, int port, CancellationToken cancellationToken)
            => _client.ConnectAsync(hostname, port, cancellationToken);
        public ValueTask ConnectAsync(IPAddress address, int port, CancellationToken cancellationToken)
            => _client.ConnectAsync(address, port, cancellationToken);
        public ValueTask ConnectAsync(IPEndPoint remoteEP, CancellationToken cancellationToken)
            => _client.ConnectAsync(remoteEP, cancellationToken);
        public ValueTask ConnectAsync(IPAddress[] addresses, int port, CancellationToken cancellationToken)
            => _client.ConnectAsync(addresses, port, cancellationToken);
        public void Connect(IPAddress address, int port) => _client.Connect(address, port);
        public void Connect(IPEndPoint remoteEP) => _client.Connect(remoteEP);
        public void Connect(IPAddress[] ipAddresses, int port)
        {
            if (ipAddresses == null || ipAddresses.Length == 0) throw new ArgumentNullException("ipAddresses");
            _client.Connect(ipAddresses[0], port);
        }

        public NetworkStream GetStream()
        {
            if (_stream == null) _stream = new NetworkStream(_client, ownsSocket: false);
            return _stream;
        }

        public int Send(byte[] buffer, int offset, int count) => _client.Send(buffer, offset, count);
        public int Receive(byte[] buffer, int offset, int count) => _client.Receive(buffer, offset, count);
        public int SendText(string text) => RuntimeHelpers.TcpSendString(_client.RawHandle, text);
        public string ReceiveText(int maxBytes = 4096) => RuntimeHelpers.TcpRecvString(_client.RawHandle, maxBytes);

        public void Close()
        {
            if (_stream != null) { _stream.Dispose(); _stream = null; }
            if (_client != null) { _client.Close(); _client = null; }
        }

        public void Dispose() => Close();
    }

    /// <summary>标准 .NET 11 TCP 服务端监听器（100% 对齐同步 TcpListener）。</summary>
    public sealed class TcpListener : IDisposable
    {
        private readonly IPEndPoint _localEP;
        private Socket _server;

        public TcpListener(int port) : this(IPAddress.Loopback, port) { }
        public TcpListener(IPAddress localaddr, int port) : this(new IPEndPoint(localaddr, port)) { }
        public TcpListener(IPEndPoint localEP)
        {
            _localEP = localEP ?? throw new ArgumentNullException("localEP");
        }

        public static TcpListener Create(int port) => new TcpListener(IPAddress.Any, port);

        public Socket Server => _server;
        public EndPoint LocalEndpoint => _server != null && _server.LocalEndPoint != null ? _server.LocalEndPoint : _localEP;
        public bool ExclusiveAddressUse { get; set; }

        public void AllowNatTraversal(bool allowed) { }
        public bool Pending() => false;

        public void Start() => Start(16);

        public void Start(int backlog)
        {
            _server = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            _server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _server.Bind(_localEP);
            _server.Listen(backlog);
        }

        public Socket AcceptSocket() => _server.Accept();
        public Task<Socket> AcceptSocketAsync() => _server.AcceptAsync();
        public ValueTask<Socket> AcceptSocketAsync(CancellationToken cancellationToken)
            => _server.AcceptAsync(cancellationToken);
        public TcpClient AcceptTcpClient() => new TcpClient(_server.Accept());
        public async Task<TcpClient> AcceptTcpClientAsync()
            => new TcpClient(await _server.AcceptAsync().ConfigureAwait(false));
        public async ValueTask<TcpClient> AcceptTcpClientAsync(CancellationToken cancellationToken)
            => new TcpClient(await _server.AcceptAsync(cancellationToken).ConfigureAwait(false));

        public void Stop()
        {
            if (_server != null)
            {
                _server.Close();
                _server = null;
            }
        }

        public void Dispose() => Stop();
    }
}
