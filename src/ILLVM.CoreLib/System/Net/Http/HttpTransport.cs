// HttpTransport.cs
#nullable enable

using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using BrotliDecoderStream = ILLVM.CoreLib.System.IO.Compression.BrotliStream;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace System.Net.Http
{
    public partial class HttpClientHandler
    {
        internal Func<SocketsHttpConnectionContext, CancellationToken, ValueTask<Stream>>? ConnectCallback { get; set; }
        internal Func<SocketsHttpPlaintextStreamFilterContext, CancellationToken, ValueTask<Stream>>? PlaintextStreamFilter { get; set; }
        internal Func<SocketsHttpConnectionEvictionContext, CancellationToken, Task<bool>>? ShouldEvictConnection { get; set; }
        internal TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromMilliseconds(-1);
        internal TimeSpan PooledConnectionIdleTimeout { get; set; } = TimeSpan.FromMinutes(1);
        internal TimeSpan PooledConnectionLifetime { get; set; } = TimeSpan.FromMilliseconds(-1);
        internal TimeSpan Expect100ContinueTimeout { get; set; } = TimeSpan.FromSeconds(1);
        internal TimeSpan ResponseDrainTimeout { get; set; } = TimeSpan.FromSeconds(2);

        private sealed class PooledConnection
        {
            public Stream Stream = null!;
            public Socket? Socket;
            public DateTime CreatedUtc;
            public DateTime LastUsedUtc;
            public long Id;
            public DnsEndPoint EndPoint = null!;
            public IPEndPoint? RemoteEndPoint;
            public string Key = string.Empty;
            public bool SetupPending;
        }

        private readonly Dictionary<string, List<PooledConnection>> _connectionPool = new Dictionary<string, List<PooledConnection>>(StringComparer.Ordinal);
        private readonly object _poolLock = new object();
        private long _nextConnectionId;

        internal bool SendTransport(
            HttpRequestMessage request,
            string method,
            Uri uri,
            string headersRaw,
            byte[]? body,
            int timeoutMs,
            CancellationToken cancellationToken,
            out int statusCode,
            out string respHeadersRaw,
            out byte[] respBody)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (timeoutMs <= 0) timeoutMs = 100000;

            bool isHttps = string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase);
            IWebProxy? proxy = null;
            Uri? proxyUri = null;
            if (UseProxy)
            {
                proxy = Proxy ?? HttpClient.DefaultProxy;
                if (proxy != null && !proxy.IsBypassed(uri))
                {
                    Uri? candidate = proxy.GetProxy(uri);
                    if (candidate != null && candidate.IsAbsoluteUri && !UriEquals(candidate, uri))
                    {
                        proxyUri = candidate;
                    }
                }
            }

            string? authHeader = BuildAuthorizationHeader(uri, proxy, proxyUri);
            bool keepAlive = true;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                PooledConnection connection = GetConnection(request, uri, isHttps, proxyUri, cancellationToken);
                connection.LastUsedUtc = default;
                try
                {
                    if (connection.SetupPending)
                    {
                        if (isHttps && proxyUri != null)
                        {
                            SendConnectRequest(connection.Stream, uri, proxy, proxyUri, cancellationToken, timeoutMs);
                            connection.Stream = AuthenticateTls(request, connection.Stream, uri, cancellationToken);
                        }
                        else if (isHttps)
                        {
                            connection.Stream = AuthenticateTls(request, connection.Stream, uri, cancellationToken);
                        }
                        connection.SetupPending = false;
                    }

                    string target;
                    if (proxyUri != null && !isHttps)
                    {
                        target = uri.AbsoluteUri;
                    }
                    else
                    {
                        target = uri.PathAndQuery;
                        if (string.IsNullOrEmpty(target)) target = "/";
                    }

                    var sb = new StringBuilder();
                    sb.Append(method);
                    sb.Append(' ');
                    sb.Append(target);
                    sb.Append(" HTTP/1.1\r\n");
                    sb.Append("Host: ");
                    sb.Append(uri.Host);
                    if (!uri.IsDefaultPort)
                    {
                        sb.Append(':');
                        sb.Append(uri.Port);
                    }
                    sb.Append("\r\n");
                    sb.Append(headersRaw);
                    if (!ContainsHeader(headersRaw, "Connection:"))
                    {
                        sb.Append(keepAlive ? "Connection: keep-alive\r\n" : "Connection: close\r\n");
                    }
                    if (body != null && !ContainsHeader(headersRaw, "Content-Length:") && !ContainsHeader(headersRaw, "Transfer-Encoding:"))
                    {
                        sb.Append("Content-Length: ");
                        sb.Append(body.Length);
                        sb.Append("\r\n");
                    }
                    if (AutomaticDecompression != DecompressionMethods.None && !ContainsHeader(headersRaw, "Accept-Encoding:"))
                    {
                        string enc = BuildAcceptEncoding(AutomaticDecompression);
                        if (enc.Length > 0)
                        {
                            sb.Append("Accept-Encoding: ");
                            sb.Append(enc);
                            sb.Append("\r\n");
                        }
                    }
                    if (!string.IsNullOrEmpty(authHeader) && !ContainsHeader(headersRaw, "Authorization:"))
                    {
                        sb.Append("Authorization: ");
                        sb.Append(authHeader);
                        sb.Append("\r\n");
                    }
                    sb.Append("\r\n");

                    byte[] headerBytes = Encoding.UTF8.GetBytes(sb.ToString());
                    connection.Stream.Write(headerBytes, 0, headerBytes.Length);
                    if (body != null && body.Length > 0)
                    {
                        connection.Stream.Write(body, 0, body.Length);
                    }
                    connection.Stream.Flush();

                    ReadResponse(connection.Stream, method, out statusCode, out respHeadersRaw, out respBody,
                        out bool connectionClose, out bool hasLength, out bool chunked);

                    if (statusCode == 401 && attempt == 0)
                    {
                        string? newAuth = HandleUnauthorized(uri, respHeadersRaw, authHeader ?? string.Empty);
                        if (newAuth != null)
                        {
                            authHeader = newAuth;
                            DisposeConnection(connection);
                            continue;
                        }
                    }

                    bool reusable = !connectionClose && hasLength && !string.IsNullOrEmpty(respHeadersRaw)
                        && respHeadersRaw.StartsWith("HTTP/1.1 ", StringComparison.Ordinal);
                    if (AutomaticDecompression != DecompressionMethods.None)
                    {
                        respBody = DecompressResponse(respHeadersRaw, respBody, AutomaticDecompression);
                    }

                    if (reusable)
                    {
                        connection.LastUsedUtc = DateTime.UtcNow;
                        ReturnConnection(connection);
                    }
                    else
                    {
                        DisposeConnection(connection);
                    }
                    return true;
                }
                catch
                {
                    DisposeConnection(connection);
                    throw;
                }
            }
            statusCode = 0;
            respHeadersRaw = string.Empty;
            respBody = Array.Empty<byte>();
            return false;
        }

        private PooledConnection GetConnection(
            HttpRequestMessage request,
            Uri uri,
            bool isHttps,
            Uri? proxyUri,
            CancellationToken cancellationToken)
        {
            string connectHost = proxyUri != null ? proxyUri.DnsSafeHost : uri.DnsSafeHost;
            int connectPort = proxyUri != null ? (proxyUri.Port > 0 ? proxyUri.Port : 80) : uri.Port;
            string key = (isHttps ? "https://" : "http://") + connectHost + ":" + connectPort +
                         (proxyUri != null ? "|proxy=" + proxyUri.AbsoluteUri : string.Empty);

            PooledConnection? reused = null;
            lock (_poolLock)
            {
                if (_connectionPool.TryGetValue(key, out List<PooledConnection>? list))
                {
                    DateTime now = DateTime.UtcNow;
                    for (int i = list.Count - 1; i >= 0; i--)
                    {
                        PooledConnection c = list[i];
                        bool expired = (PooledConnectionIdleTimeout > TimeSpan.Zero && c.LastUsedUtc != default &&
                                        now - c.LastUsedUtc > PooledConnectionIdleTimeout) ||
                                       (PooledConnectionLifetime > TimeSpan.Zero &&
                                        now - c.CreatedUtc > PooledConnectionLifetime);
                        bool socketClosed = c.Socket != null && !c.Socket.Connected;
                        if (expired || socketClosed)
                        {
                            list.RemoveAt(i);
                            DisposeConnection(c);
                            continue;
                        }
                        if (ShouldEvictConnection != null)
                        {
                            DateTime last = c.LastUsedUtc == default ? now : c.LastUsedUtc;
                            var evictCtx = new SocketsHttpConnectionEvictionContext(
                                c.EndPoint, c.RemoteEndPoint, HttpVersion.Version11, c.Id, now - last);
                            Task<bool> evictTask = ShouldEvictConnection(evictCtx, cancellationToken);
                            if (!evictTask.IsCompleted) evictTask.GetAwaiter().GetResult();
                            if (evictTask.Result)
                            {
                                list.RemoveAt(i);
                                DisposeConnection(c);
                                continue;
                            }
                        }
                        reused = c;
                        list.RemoveAt(i);
                        break;
                    }
                }
            }
            if (reused != null) return reused;

            cancellationToken.ThrowIfCancellationRequested();
            long connectionId;
            lock (_poolLock)
            {
                _nextConnectionId++;
                connectionId = _nextConnectionId;
            }
            var endPoint = new DnsEndPoint(connectHost, connectPort);

            Stream stream;
            Socket? socket = null;
            if (ConnectCallback != null)
            {
                var ctx = new SocketsHttpConnectionContext(endPoint, request, connectionId);
                ValueTask<Stream> vt = ConnectCallback(ctx, cancellationToken);
                if (!vt.IsCompletedSuccessfully) vt.AsTask().GetAwaiter().GetResult();
                stream = vt.Result ?? throw new IOException("ConnectCallback returned a null stream.");
            }
            else
            {
                socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                try
                {
                    if (timeoutMsForSocket() > 0)
                    {
                        socket.SendTimeout = timeoutMsForSocket();
                        socket.ReceiveTimeout = timeoutMsForSocket();
                    }
                    socket.NoDelay = true;
                    socket.Connect(connectHost, connectPort);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
                stream = new NetworkStream(socket, ownsSocket: true);
            }

            if (PlaintextStreamFilter != null)
            {
                var filterCtx = new SocketsHttpPlaintextStreamFilterContext(
                    stream, request, HttpVersion.Version11, connectionId);
                ValueTask<Stream> vt = PlaintextStreamFilter(filterCtx, cancellationToken);
                if (!vt.IsCompletedSuccessfully) vt.AsTask().GetAwaiter().GetResult();
                stream = vt.Result ?? throw new IOException("PlaintextStreamFilter returned a null stream.");
            }

            return new PooledConnection
            {
                Stream = stream,
                Socket = socket,
                CreatedUtc = DateTime.UtcNow,
                LastUsedUtc = default,
                Id = connectionId,
                EndPoint = endPoint,
                RemoteEndPoint = socket?.RemoteEndPoint as IPEndPoint,
                Key = key,
                SetupPending = true,
            };
        }

        private int _socketTimeoutMs;

        private int timeoutMsForSocket()
        {
            return _socketTimeoutMs;
        }

        internal void SetTransportTimeout(int timeoutMs)
        {
            _socketTimeoutMs = timeoutMs;
        }

        private Stream AuthenticateTls(
            HttpRequestMessage request,
            Stream inner,
            Uri uri,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RemoteCertificateValidationCallback? validation = null;
            if (ServerCertificateCustomValidationCallback != null)
            {
                Func<HttpRequestMessage, X509Certificate2?, X509Chain?, SslPolicyErrors, bool> callback =
                    ServerCertificateCustomValidationCallback;
                validation = (sender, certificate, chain, errors) =>
                {
                    X509Certificate2? cert2 = certificate as X509Certificate2;
                    return callback(request, cert2, chain, errors);
                };
            }
            var ssl = new SslStream(inner, leaveInnerStreamOpen: false, validation);
            ssl.AuthenticateAsClient(uri.DnsSafeHost, ClientCertificates, SslProtocols, CheckCertificateRevocationList);
            return ssl;
        }

        private void SendConnectRequest(
            Stream stream,
            Uri target,
            IWebProxy? proxy,
            Uri proxyUri,
            CancellationToken cancellationToken,
            int timeoutMs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sb = new StringBuilder();
            sb.Append("CONNECT ");
            sb.Append(target.Host);
            sb.Append(':');
            sb.Append(target.Port);
            sb.Append(" HTTP/1.1\r\nHost: ");
            sb.Append(target.Host);
            sb.Append(':');
            sb.Append(target.Port);
            sb.Append("\r\n");
            string? proxyAuth = BuildProxyAuthorization(proxy, proxyUri);
            if (proxyAuth != null)
            {
                sb.Append("Proxy-Authorization: ");
                sb.Append(proxyAuth);
                sb.Append("\r\n");
            }
            sb.Append("Proxy-Connection: keep-alive\r\n\r\n");
            byte[] bytes = Encoding.UTF8.GetBytes(sb.ToString());
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush();
            string headers = ReadHeadersRaw(stream, out int status);
            if (status != 200)
            {
                throw new HttpRequestException("Proxy CONNECT failed with status " + status + ".");
            }
        }

        private static string ReadHeadersRaw(Stream stream, out int statusCode)
        {
            statusCode = 0;
            byte[] buf = new byte[4];
            int count = 0;
            var ms = new MemoryStream();
            while (true)
            {
                int b = stream.ReadByte();
                if (b < 0) throw new IOException("Unexpected end of stream while reading HTTP response headers.");
                ms.WriteByte((byte)b);
                buf[count++ & 3] = (byte)b;
                if (ms.Length > 1024 * 1024) throw new IOException("HTTP response headers are too large.");
                if (count >= 4 &&
                    buf[0] == (byte)'\r' && buf[1] == (byte)'\n' &&
                    buf[2] == (byte)'\r' && buf[3] == (byte)'\n')
                {
                    break;
                }
            }
            byte[] raw = ms.ToArray();
            string text = Encoding.UTF8.GetString(raw, 0, raw.Length);
            int firstLineEnd = text.IndexOf("\r\n", StringComparison.Ordinal);
            string statusLine = firstLineEnd >= 0 ? text.Substring(0, firstLineEnd) : text;
            if (statusLine.StartsWith("HTTP/", StringComparison.Ordinal))
            {
                int sp1 = statusLine.IndexOf(' ');
                if (sp1 > 0)
                {
                    int sp2 = statusLine.IndexOf(' ', sp1 + 1);
                    string codeText = sp2 > 0 ? statusLine.Substring(sp1 + 1, sp2 - sp1 - 1) : statusLine.Substring(sp1 + 1);
                    int.TryParse(codeText, out statusCode);
                }
            }
            // Strip trailing CRLFCRLF for callers that parse header lines.
            int end = text.Length;
            while (end > 0 && (text[end - 1] == '\r' || text[end - 1] == '\n')) end--;
            return text.Substring(0, end);
        }

        private void ReadResponse(
            Stream stream,
            string method,
            out int statusCode,
            out string headersRaw,
            out byte[] body,
            out bool connectionClose,
            out bool hasLength,
            out bool chunked)
        {
            headersRaw = ReadHeadersRaw(stream, out statusCode);
            connectionClose = false;
            hasLength = false;
            chunked = false;
            string? lengthValue = null;
            string? connectionValue = null;
            string? transferEncoding = null;

            string[] lines = headersRaw.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                int colon = line.IndexOf(':');
                if (colon <= 0) continue;
                string name = line.Substring(0, colon).Trim();
                string value = line.Substring(colon + 1).Trim();
                if (string.Equals(name, "Content-Length", StringComparison.OrdinalIgnoreCase)) lengthValue = value;
                else if (string.Equals(name, "Connection", StringComparison.OrdinalIgnoreCase)) connectionValue = value;
                else if (string.Equals(name, "Transfer-Encoding", StringComparison.OrdinalIgnoreCase)) transferEncoding = value;
            }

            if (connectionValue != null)
            {
                if (connectionValue.IndexOf("close", StringComparison.OrdinalIgnoreCase) >= 0) connectionClose = true;
                else if (connectionValue.IndexOf("keep-alive", StringComparison.OrdinalIgnoreCase) >= 0) connectionClose = false;
            }
            if (transferEncoding != null && transferEncoding.IndexOf("chunked", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                chunked = true;
            }

            bool noBody = string.Equals(method, "HEAD", StringComparison.OrdinalIgnoreCase) ||
                          (statusCode >= 100 && statusCode < 200) || statusCode == 204 || statusCode == 304;
            if (noBody)
            {
                body = Array.Empty<byte>();
                hasLength = true;
                return;
            }

            if (chunked)
            {
                body = ReadChunkedBody(stream);
                hasLength = true;
                return;
            }
            if (lengthValue != null && int.TryParse(lengthValue, out int contentLength) && contentLength >= 0)
            {
                body = new byte[contentLength];
                ReadExact(stream, body, 0, contentLength);
                hasLength = true;
                return;
            }

            using var ms = new MemoryStream();
            byte[] buffer = new byte[8192];
            while (true)
            {
                int n = stream.Read(buffer, 0, buffer.Length);
                if (n <= 0) break;
                ms.Write(buffer, 0, n);
            }
            body = ms.ToArray();
            hasLength = false;
            connectionClose = true;
        }

        private static string ReadAsciiLine(Stream stream)
        {
            var sb = new StringBuilder();
            while (true)
            {
                int b = stream.ReadByte();
                if (b < 0)
                {
                    if (sb.Length == 0) return string.Empty;
                    break;
                }
                if (b == '\n') break;
                if (b != '\r') sb.Append((char)b);
            }
            return sb.ToString();
        }

        private static byte[] ReadChunkedBody(Stream stream)
        {
            using var ms = new MemoryStream();
            while (true)
            {
                string line = ReadAsciiLine(stream);
                if (line.Length == 0) throw new IOException("Invalid chunked HTTP response.");
                int semi = line.IndexOf(';');
                string sizeText = (semi >= 0 ? line.Substring(0, semi) : line).Trim();
                int size = 0;
                try
                {
                    size = Convert.ToInt32(sizeText, 16);
                }
                catch
                {
                    throw new IOException("Invalid chunk size in HTTP response.");
                }
                if (size == 0)
                {
                    while (true)
                    {
                        string trailer = ReadAsciiLine(stream);
                        if (trailer.Length == 0) break;
                    }
                    break;
                }
                byte[] chunk = new byte[size];
                ReadExact(stream, chunk, 0, size);
                ms.Write(chunk, 0, size);
                string crlf = ReadAsciiLine(stream);
                if (crlf.Length != 0) throw new IOException("Invalid chunk terminator in HTTP response.");
            }
            return ms.ToArray();
        }

        private static void ReadExact(Stream stream, byte[] buffer, int offset, int count)
        {
            int total = 0;
            while (total < count)
            {
                int n = stream.Read(buffer, offset + total, count - total);
                if (n <= 0) throw new IOException("Unexpected end of stream while reading HTTP response body.");
                total += n;
            }
        }

        private static bool ContainsHeader(string headers, string name)
        {
            if (string.IsNullOrEmpty(headers)) return false;
            return headers.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool UriEquals(Uri a, Uri b)
        {
            return string.Equals(a.Scheme, b.Scheme, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(a.Host, b.Host, StringComparison.OrdinalIgnoreCase) &&
                   a.Port == b.Port &&
                   string.Equals(a.AbsolutePath.TrimEnd('/'), b.AbsolutePath.TrimEnd('/'), StringComparison.Ordinal);
        }

        private string? BuildAuthorizationHeader(Uri uri, IWebProxy? proxy, Uri? proxyUri)
        {
            if (proxyUri != null && string.Equals(uri.Scheme, "http", StringComparison.OrdinalIgnoreCase))
            {
                return BuildProxyAuthorization(proxy, proxyUri);
            }
            if (PreAuthenticate && Credentials != null)
            {
                NetworkCredential? cred = Credentials.GetCredential(uri, "Basic");
                return cred == null ? null : BuildBasicHeader(cred);
            }
            return null;
        }

        private string? BuildProxyAuthorization(IWebProxy? proxy, Uri proxyUri)
        {
            ICredentials? creds = DefaultProxyCredentials ?? proxy?.Credentials;
            NetworkCredential? cred = creds?.GetCredential(proxyUri, "Basic");
            return cred == null ? null : "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(cred.UserName + ":" + cred.Password));
        }

        private static string BuildBasicHeader(NetworkCredential cred)
        {
            return "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(cred.UserName + ":" + cred.Password));
        }

        private string? HandleUnauthorized(Uri uri, string headersRaw, string currentAuth)
        {
            bool basic = headersRaw.IndexOf("Basic", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!basic || Credentials == null)
            {
                return null;
            }
            NetworkCredential? cred = Credentials.GetCredential(uri, "Basic");
            if (cred == null) return null;
            string header = BuildBasicHeader(cred);
            return header == currentAuth ? null : header;
        }

        private static string BuildAcceptEncoding(DecompressionMethods methods)
        {
            var sb = new StringBuilder();
            if ((methods & DecompressionMethods.GZip) != 0) sb.Append("gzip");
            if ((methods & DecompressionMethods.Deflate) != 0)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append("deflate");
            }
            if ((methods & DecompressionMethods.Brotli) != 0)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append("br");
            }
            if ((methods & DecompressionMethods.Zstandard) != 0)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append("zstd");
            }
            return sb.ToString();
        }

        private static byte[] DecompressResponse(string headersRaw, byte[] body, DecompressionMethods methods)
        {
            string? encoding = null;
            string[] lines = headersRaw.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                int colon = line.IndexOf(':');
                if (colon <= 0) continue;
                if (string.Equals(line.Substring(0, colon).Trim(), "Content-Encoding", StringComparison.OrdinalIgnoreCase))
                {
                    encoding = line.Substring(colon + 1).Trim();
                    break;
                }
            }
            if (string.IsNullOrEmpty(encoding) || body.Length == 0) return body;

            string[] encodings = (encoding ?? string.Empty).Split(',');
            byte[] current = body;
            for (int i = encodings.Length - 1; i >= 0; i--)
            {
                string enc = encodings[i].Trim().ToLowerInvariant();
                if (enc.Length == 0 || enc == "identity")
                {
                    continue;
                }
                using var input = new MemoryStream(current, writable: false);
                Stream decompressor;
                if (enc == "gzip" && (methods & DecompressionMethods.GZip) != 0)
                {
                    decompressor = new GZipStream(input, CompressionMode.Decompress);
                }
                else if (enc == "deflate" && (methods & DecompressionMethods.Deflate) != 0)
                {
                    decompressor = new ZLibStream(input, CompressionMode.Decompress);
                }
                else if (enc == "br" && (methods & DecompressionMethods.Brotli) != 0)
                {
                    decompressor = new BrotliDecoderStream(input, ILLVM.CoreLib.System.IO.Compression.CompressionMode.Decompress);
                }
                else if (enc == "zstd" && (methods & DecompressionMethods.Zstandard) != 0)
                {
                    decompressor = new ZstandardStream(input, CompressionMode.Decompress);
                }
                else
                {
                    continue;
                }
                using (decompressor)
                using (var output = new MemoryStream())
                {
                    byte[] buffer = new byte[8192];
                    int n;
                    while ((n = decompressor.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        output.Write(buffer, 0, n);
                    }
                    current = output.ToArray();
                }
            }
            return current;
        }

        private void ReturnConnection(PooledConnection connection)
        {
            lock (_poolLock)
            {
                if (!_connectionPool.TryGetValue(connection.Key, out List<PooledConnection>? list))
                {
                    list = new List<PooledConnection>();
                    _connectionPool[connection.Key] = list;
                }
                if (list.Count >= MaxConnectionsPerServer)
                {
                    DisposeConnection(connection);
                    return;
                }
                list.Add(connection);
            }
        }

        private static void DisposeConnection(PooledConnection connection)
        {
            try { connection.Stream?.Dispose(); } catch { }
            connection.Stream = null!;
            connection.Socket = null;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ClearConnectionPool();
            }
            base.Dispose(disposing);
        }

        private void ClearConnectionPool()
        {
            lock (_poolLock)
            {
                foreach (var kv in _connectionPool)
                {
                    for (int i = 0; i < kv.Value.Count; i++)
                    {
                        DisposeConnection(kv.Value[i]);
                    }
                }
                _connectionPool.Clear();
            }
        }
    }
}
