// HttpTransport.cs
#nullable enable

using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using BrotliDecoderStream = ILLVM.CoreLib.System.IO.Compression.BrotliStream;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Principal;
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
        internal int MaxResponseDrainSize { get; set; } = 1024 * 1024;
        internal TimeSpan KeepAlivePingDelay { get; set; } = TimeSpan.FromMilliseconds(-1);
        internal TimeSpan KeepAlivePingTimeout { get; set; } = TimeSpan.FromSeconds(20);
        internal HttpKeepAlivePingPolicy KeepAlivePingPolicy { get; set; } = HttpKeepAlivePingPolicy.WithActiveRequests;

        private sealed class PooledConnection
        {
            public Stream Stream = null!;
            public Socket? Socket;
            public Http2Connection? Http2;
            public bool IsHttp2;
            public DateTime CreatedUtc;
            public DateTime LastUsedUtc;
            public long Id;
            public DnsEndPoint EndPoint = null!;
            public IPEndPoint? RemoteEndPoint;
            public string Key = string.Empty;
            public bool SetupPending;
            public bool SlotHeld;
        }

        private readonly Dictionary<string, List<PooledConnection>> _connectionPool = new Dictionary<string, List<PooledConnection>>(StringComparer.Ordinal);
        private readonly Dictionary<string, PooledConnection> _sharedHttp2Connections = new Dictionary<string, PooledConnection>(StringComparer.Ordinal);
        private readonly object _poolLock = new object();
        private long _nextConnectionId;
        private readonly Dictionary<string, int> _connectionCounts = new Dictionary<string, int>(StringComparer.Ordinal);

        private static List<(string Name, string Value)> ParseRawHeaderLines(string? headersRaw)
        {
            var list = new List<(string, string)>();
            if (string.IsNullOrEmpty(headersRaw)) return list;
            string raw = headersRaw!;
            int pos = 0;
            while (pos < raw.Length)
            {
                int nl = raw.IndexOf('\n', pos);
                int end = nl >= 0 ? nl : raw.Length;
                string line = raw.Substring(pos, end - pos).Trim('\r', ' ');
                pos = nl >= 0 ? nl + 1 : raw.Length;
                int colon = line.IndexOf(':');
                if (colon > 0)
                    list.Add((line.Substring(0, colon).Trim(), line.Substring(colon + 1).Trim()));
            }
            return list;
        }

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
            if (isHttps && request.Version != null && request.Version.Major >= 3)
            {
                if (Http3Connection.IsSupported)
                {
                    var h3Headers = ParseRawHeaderLines(headersRaw);
                    using var h3 = Http3Connection.Connect(uri, cancellationToken);
                    h3.SendRequest(method, uri, h3Headers, body, out statusCode, out respHeadersRaw, out respBody);
                    return true;
                }
                if (request.VersionPolicy == HttpVersionPolicy.RequestVersionExact)
                {
                    throw new HttpRequestException("HTTP/3 was explicitly requested (RequestVersionExact), but msquic.dll is not available on this machine.");
                }
            }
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

            string? proxyAuthHeader = proxyUri != null ? BuildProxyAuthorization(proxy, proxyUri) : null;
            string? authHeader = null;
            NegotiateAuthentication? negotiateAuth = null;
            bool keepAlive = true;
            int authAttempts = 0;

            if (PreAuthenticate)
            {
                if (UseDefaultCredentials)
                {
                    authHeader = CreateNegotiateHeader(uri, ref negotiateAuth, ReadOnlySpan<byte>.Empty, out NegotiateAuthenticationStatusCode preStatus);
                    if (preStatus != NegotiateAuthenticationStatusCode.Completed && preStatus != NegotiateAuthenticationStatusCode.ContinueNeeded)
                    {
                        negotiateAuth?.Dispose();
                        negotiateAuth = null;
                        authHeader = null;
                    }
                }
                else if (Credentials != null)
                {
                    NetworkCredential? cred = Credentials.GetCredential(uri, "Basic");
                    if (cred != null && !string.IsNullOrEmpty(cred.UserName))
                    {
                        authHeader = BuildBasicHeader(cred);
                    }
                }
            }

            try
            {
                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    PooledConnection connection = GetConnection(request, uri, isHttps, proxyUri, timeoutMs, cancellationToken);
                    connection.LastUsedUtc = default;
                    try
                    {
                        if (connection.SetupPending)
                        {
                            if (isHttps && proxyUri != null)
                            {
                                SendConnectRequest(connection.Stream, uri, proxyUri, proxyAuthHeader);
                                connection.Stream = AuthenticateTls(request, connection.Stream, uri, cancellationToken);
                            }
                            else if (isHttps)
                            {
                                connection.Stream = AuthenticateTls(request, connection.Stream, uri, cancellationToken);
                            }
                            if (connection.Stream is SslStream sslConn &&
                                sslConn.NegotiatedApplicationProtocol.Equals(SslApplicationProtocol.Http2))
                            {
                                connection.IsHttp2 = true;
                                connection.Http2 = new Http2Connection(connection.Stream);
                            }
                            else if (!isHttps && request.Version != null && request.Version.Major == 2 &&
                                     request.VersionPolicy == HttpVersionPolicy.RequestVersionExact)
                            {
                                connection.IsHttp2 = true;
                                connection.Http2 = new Http2Connection(connection.Stream);
                            }
                            connection.SetupPending = false;
                        }

                        if (connection.IsHttp2 && connection.Http2 != null)
                        {
                            lock (_poolLock)
                            {
                                _sharedHttp2Connections[connection.Key] = connection;
                            }
                            var h2Headers = ParseRawHeaderLines(headersRaw);
                            if (!string.IsNullOrEmpty(authHeader))
                                h2Headers.Add(("authorization", authHeader!));
                            if (KeepAlivePingDelay > TimeSpan.Zero && connection.LastUsedUtc != default)
                            {
                                connection.Http2.SendPingAndWaitAck();
                            }
                            connection.Http2.SendRequest(method, uri, h2Headers, body, out statusCode, out respHeadersRaw, out respBody);
                            connection.LastUsedUtc = DateTime.UtcNow;
                            if (connection.Http2.IsClosed)
                            {
                                lock (_poolLock)
                                {
                                    if (_sharedHttp2Connections.TryGetValue(connection.Key, out var cur) && ReferenceEquals(cur, connection))
                                        _sharedHttp2Connections.Remove(connection.Key);
                                }
                                DisposeConnection(connection);
                            }
                            return true;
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
                        if (proxyUri != null && !isHttps && !string.IsNullOrEmpty(proxyAuthHeader) &&
                            !ContainsHeader(headersRaw, "Proxy-Authorization:"))
                        {
                            sb.Append("Proxy-Authorization: ");
                            sb.Append(proxyAuthHeader);
                            sb.Append("\r\n");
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

                        if (statusCode == 407 && authAttempts < 4)
                        {
                            string? nextProxy = HandleProxyUnauthorized(proxyUri, respHeadersRaw, proxyAuthHeader ?? string.Empty);
                            if (nextProxy != null)
                            {
                                proxyAuthHeader = nextProxy;
                                authAttempts++;
                                DisposeConnection(connection);
                                continue;
                            }
                        }
                        if (statusCode == 401 && authAttempts < 5)
                        {
                            string? nextAuth = BuildUnauthorizedHeader(uri, respHeadersRaw, authHeader ?? string.Empty, ref negotiateAuth);
                            if (nextAuth != null)
                            {
                                authHeader = nextAuth;
                                authAttempts++;
                                DisposeConnection(connection);
                                continue;
                            }
                        }

                        bool reusable = !connectionClose && hasLength && !string.IsNullOrEmpty(respHeadersRaw)
                            && (respHeadersRaw.StartsWith("HTTP/1.1 ", StringComparison.Ordinal) ||
                                respHeadersRaw.StartsWith("HTTP/1.0 ", StringComparison.Ordinal));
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
            }
            finally
            {
                negotiateAuth?.Dispose();
            }
        }

        internal async Task<(bool Ok, int StatusCode, string RespHeadersRaw, byte[] RespBody)> SendTransportAsync(
            HttpRequestMessage request,
            string method,
            Uri uri,
            string headersRaw,
            byte[]? body,
            int timeoutMs,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (timeoutMs <= 0) timeoutMs = 100000;

            bool isHttps = string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase);
            if (isHttps && request.Version != null && request.Version.Major >= 3)
            {
                if (Http3Connection.IsSupported)
                {
                    var h3Headers = ParseRawHeaderLines(headersRaw);
                    using var h3 = Http3Connection.Connect(uri, cancellationToken);
                    h3.SendRequest(method, uri, h3Headers, body, out int h3Status, out string h3RespHdrs, out byte[] h3RespBody);
                    return (true, h3Status, h3RespHdrs, h3RespBody);
                }
                if (request.VersionPolicy == HttpVersionPolicy.RequestVersionExact)
                {
                    throw new HttpRequestException("HTTP/3 was explicitly requested (RequestVersionExact), but msquic.dll is not available on this machine.");
                }
            }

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

            string? proxyAuthHeader = proxyUri != null ? BuildProxyAuthorization(proxy, proxyUri) : null;
            string? authHeader = null;
            NegotiateAuthentication? negotiateAuth = null;
            bool keepAlive = true;
            int authAttempts = 0;

            if (PreAuthenticate)
            {
                if (UseDefaultCredentials)
                {
                    authHeader = CreateNegotiateHeader(uri, ref negotiateAuth, ReadOnlySpan<byte>.Empty, out NegotiateAuthenticationStatusCode preStatus);
                    if (preStatus != NegotiateAuthenticationStatusCode.Completed && preStatus != NegotiateAuthenticationStatusCode.ContinueNeeded)
                    {
                        negotiateAuth?.Dispose();
                        negotiateAuth = null;
                        authHeader = null;
                    }
                }
                else if (Credentials != null)
                {
                    NetworkCredential? cred = Credentials.GetCredential(uri, "Basic");
                    if (cred != null && !string.IsNullOrEmpty(cred.UserName))
                    {
                        authHeader = BuildBasicHeader(cred);
                    }
                }
            }

            try
            {
                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    PooledConnection connection = await GetConnectionAsync(request, uri, isHttps, proxyUri, timeoutMs, cancellationToken).ConfigureAwait(false);
                    connection.LastUsedUtc = default;
                    try
                    {
                        if (connection.SetupPending)
                        {
                            if (isHttps && proxyUri != null)
                            {
                                SendConnectRequest(connection.Stream, uri, proxyUri, proxyAuthHeader);
                                connection.Stream = AuthenticateTls(request, connection.Stream, uri, cancellationToken);
                            }
                            else if (isHttps)
                            {
                                connection.Stream = AuthenticateTls(request, connection.Stream, uri, cancellationToken);
                            }
                            if (connection.Stream is SslStream sslConn &&
                                sslConn.NegotiatedApplicationProtocol.Equals(SslApplicationProtocol.Http2))
                            {
                                connection.IsHttp2 = true;
                                connection.Http2 = new Http2Connection(connection.Stream);
                            }
                            else if (!isHttps && request.Version != null && request.Version.Major == 2 &&
                                     request.VersionPolicy == HttpVersionPolicy.RequestVersionExact)
                            {
                                connection.IsHttp2 = true;
                                connection.Http2 = new Http2Connection(connection.Stream);
                            }
                            connection.SetupPending = false;
                        }

                        if (connection.IsHttp2 && connection.Http2 != null)
                        {
                            lock (_poolLock)
                            {
                                _sharedHttp2Connections[connection.Key] = connection;
                            }
                            var h2Headers = ParseRawHeaderLines(headersRaw);
                            if (!string.IsNullOrEmpty(authHeader))
                                h2Headers.Add(("authorization", authHeader!));
                            if (KeepAlivePingDelay > TimeSpan.Zero && connection.LastUsedUtc != default)
                            {
                                connection.Http2.SendPingAndWaitAck();
                            }
                            connection.Http2.SendRequest(method, uri, h2Headers, body, out int h2Status, out string h2RespHdrs, out byte[] h2RespBody);
                            connection.LastUsedUtc = DateTime.UtcNow;
                            if (connection.Http2.IsClosed)
                            {
                                lock (_poolLock)
                                {
                                    if (_sharedHttp2Connections.TryGetValue(connection.Key, out var cur) && ReferenceEquals(cur, connection))
                                        _sharedHttp2Connections.Remove(connection.Key);
                                }
                                DisposeConnection(connection);
                            }
                            return (true, h2Status, h2RespHdrs, h2RespBody);
                        }

                        string target = (proxyUri != null && !isHttps)
                            ? uri.AbsoluteUri
                            : (string.IsNullOrEmpty(uri.PathAndQuery) ? "/" : uri.PathAndQuery);

                        var sb = new StringBuilder();
                        sb.Append(method);
                        sb.Append(' ');
                        sb.Append(target);
                        sb.Append(" HTTP/1.1\r\nHost: ");
                        sb.Append(uri.Host);
                        if (!uri.IsDefaultPort) { sb.Append(':'); sb.Append(uri.Port); }
                        sb.Append("\r\n");
                        sb.Append(headersRaw);
                        if (!ContainsHeader(headersRaw, "Connection:"))
                            sb.Append(keepAlive ? "Connection: keep-alive\r\n" : "Connection: close\r\n");
                        if (body != null && !ContainsHeader(headersRaw, "Content-Length:") && !ContainsHeader(headersRaw, "Transfer-Encoding:"))
                        {
                            sb.Append("Content-Length: ");
                            sb.Append(body.Length);
                            sb.Append("\r\n");
                        }
                        if (AutomaticDecompression != DecompressionMethods.None && !ContainsHeader(headersRaw, "Accept-Encoding:"))
                        {
                            string enc = BuildAcceptEncoding(AutomaticDecompression);
                            if (enc.Length > 0) { sb.Append("Accept-Encoding: "); sb.Append(enc); sb.Append("\r\n"); }
                        }
                        if (proxyUri != null && !isHttps && !string.IsNullOrEmpty(proxyAuthHeader) &&
                            !ContainsHeader(headersRaw, "Proxy-Authorization:"))
                        {
                            sb.Append("Proxy-Authorization: "); sb.Append(proxyAuthHeader); sb.Append("\r\n");
                        }
                        if (!string.IsNullOrEmpty(authHeader) && !ContainsHeader(headersRaw, "Authorization:"))
                        {
                            sb.Append("Authorization: "); sb.Append(authHeader); sb.Append("\r\n");
                        }
                        sb.Append("\r\n");

                        byte[] headerBytes = Encoding.UTF8.GetBytes(sb.ToString());
                        await connection.Stream.WriteAsync(new ReadOnlyMemory<byte>(headerBytes), cancellationToken).ConfigureAwait(false);
                        if (body != null && body.Length > 0)
                        {
                            await connection.Stream.WriteAsync(new ReadOnlyMemory<byte>(body), cancellationToken).ConfigureAwait(false);
                        }
                        await connection.Stream.FlushAsync(cancellationToken).ConfigureAwait(false);

                        var respData = await ReadResponseAsync(connection.Stream, method, cancellationToken).ConfigureAwait(false);
                        int statusCode = respData.StatusCode;
                        string respHeadersRaw = respData.HeadersRaw;
                        byte[] respBody = respData.Body;

                        if (statusCode == 407 && authAttempts < 4)
                        {
                            string? nextProxy = HandleProxyUnauthorized(proxyUri, respHeadersRaw, proxyAuthHeader ?? string.Empty);
                            if (nextProxy != null)
                            {
                                proxyAuthHeader = nextProxy;
                                authAttempts++;
                                DisposeConnection(connection);
                                continue;
                            }
                        }
                        if (statusCode == 401 && authAttempts < 5)
                        {
                            string? nextAuth = BuildUnauthorizedHeader(uri, respHeadersRaw, authHeader ?? string.Empty, ref negotiateAuth);
                            if (nextAuth != null)
                            {
                                authHeader = nextAuth;
                                authAttempts++;
                                DisposeConnection(connection);
                                continue;
                            }
                        }

                        bool reusable = !respData.ConnectionClose && respData.HasLength && !string.IsNullOrEmpty(respHeadersRaw)
                            && (respHeadersRaw.StartsWith("HTTP/1.1 ", StringComparison.Ordinal) ||
                                respHeadersRaw.StartsWith("HTTP/1.0 ", StringComparison.Ordinal));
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
                        return (true, statusCode, respHeadersRaw, respBody);
                    }
                    catch
                    {
                        DisposeConnection(connection);
                        throw;
                    }
                }
            }
            finally
            {
                negotiateAuth?.Dispose();
            }
        }

        private async Task<PooledConnection> GetConnectionAsync(
            HttpRequestMessage request,
            Uri uri,
            bool isHttps,
            Uri? proxyUri,
            int timeoutMs,
            CancellationToken cancellationToken)
        {
            string connectHost = proxyUri != null ? proxyUri.DnsSafeHost : uri.DnsSafeHost;
            int connectPort = proxyUri != null ? (proxyUri.Port > 0 ? proxyUri.Port : 80) : uri.Port;
            string key = (isHttps ? "https://" : "http://") + connectHost + ":" + connectPort +
                         (proxyUri != null ? "|proxy=" + proxyUri.AbsoluteUri : string.Empty);
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs > 0 ? timeoutMs : 100000);
            long connectionId = 0;

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                PooledConnection? candidate = null;
                bool acquiredSlot = false;
                lock (_poolLock)
                {
                    if (request.Version != null && request.Version.Major >= 2 &&
                        _sharedHttp2Connections.TryGetValue(key, out PooledConnection? h2Shared))
                    {
                        if (h2Shared.Http2 != null && !h2Shared.Http2.IsClosed)
                            return h2Shared;
                        _sharedHttp2Connections.Remove(key);
                        DisposeConnection(h2Shared);
                    }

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
                            bool socketClosed = c.IsHttp2
                                ? (c.Http2 == null || c.Http2.IsClosed)
                                : !IsPooledConnectionHealthy(c, now);
                            if (expired || socketClosed)
                            {
                                list.RemoveAt(i);
                                DisposeConnection(c);
                                continue;
                            }
                            list.RemoveAt(i);
                            candidate = c;
                            break;
                        }
                    }

                    if (candidate == null)
                    {
                        int count = _connectionCounts.TryGetValue(key, out int existing) ? existing : 0;
                        if (MaxConnectionsPerServer <= 0 || count < MaxConnectionsPerServer)
                        {
                            _connectionCounts[key] = count + 1;
                            _nextConnectionId++;
                            connectionId = _nextConnectionId;
                            acquiredSlot = true;
                        }
                    }
                }

                if (candidate != null)
                {
                    if (ShouldEvictConnection != null)
                    {
                        DateTime now = DateTime.UtcNow;
                        DateTime last = candidate.LastUsedUtc == default ? now : candidate.LastUsedUtc;
                        var evictCtx = new SocketsHttpConnectionEvictionContext(
                            candidate.EndPoint, candidate.RemoteEndPoint, HttpVersion.Version11, candidate.Id, now - last);
                        if (await ShouldEvictConnection(evictCtx, cancellationToken).ConfigureAwait(false))
                        {
                            DisposeConnection(candidate);
                            continue;
                        }
                    }
                    return candidate;
                }

                if (acquiredSlot)
                    break;

                if (DateTime.UtcNow >= deadline)
                    throw new TimeoutException("Timed out waiting for an HTTP connection slot for " + key + ".");
                await Task.Delay(10, cancellationToken).ConfigureAwait(false);
            }

            var endPoint = new DnsEndPoint(connectHost, connectPort);
            try
            {
                Stream stream;
                Socket? socket = null;
                if (ConnectCallback != null)
                {
                    var ctx = new SocketsHttpConnectionContext(endPoint, request, connectionId);
                    stream = await ConnectCallback(ctx, cancellationToken).ConfigureAwait(false)
                        ?? throw new IOException("ConnectCallback returned a null stream.");
                }
                else
                {
                    socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                    try
                    {
                        int socketTimeout = timeoutMs > 0 ? timeoutMs : timeoutMsForSocket();
                        if (socketTimeout > 0)
                        {
                            socket.SendTimeout = socketTimeout;
                            socket.ReceiveTimeout = socketTimeout;
                        }
                        socket.NoDelay = true;
                        await socket.ConnectAsync(connectHost, connectPort, cancellationToken).ConfigureAwait(false);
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
                    stream = await PlaintextStreamFilter(filterCtx, cancellationToken).ConfigureAwait(false)
                        ?? throw new IOException("PlaintextStreamFilter returned a null stream.");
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
                    SlotHeld = true,
                };
            }
            catch
            {
                ReleaseConnectionSlot(key);
                throw;
            }
        }

        private async Task<(int StatusCode, string HeadersRaw, byte[] Body, bool ConnectionClose, bool HasLength)> ReadResponseAsync(
            Stream stream,
            string method,
            CancellationToken cancellationToken)
        {
            byte[] buf = new byte[8192];
            int bufPos = 0;
            int bufLen = 0;

            using var headerMs = new MemoryStream(512);
            int headerEndInBuf = -1;
            while (headerEndInBuf < 0)
            {
                int n = await stream.ReadAsync(buf, 0, buf.Length, cancellationToken).ConfigureAwait(false);
                if (n <= 0) throw new IOException("Unexpected end of stream while reading HTTP response headers.");
                int prevLen = (int)headerMs.Length;
                headerMs.Write(buf, 0, n);
                if (headerMs.Length > 1024 * 1024) throw new IOException("HTTP response headers are too large.");

                byte[] arr = headerMs.ToArray();
                int scanStart = prevLen >= 3 ? prevLen - 3 : 0;
                for (int i = scanStart; i <= arr.Length - 4; i++)
                {
                    if (arr[i] == (byte)'\r' && arr[i + 1] == (byte)'\n' && arr[i + 2] == (byte)'\r' && arr[i + 3] == (byte)'\n')
                    {
                        int bodyStartTotal = i + 4;
                        int leftover = arr.Length - bodyStartTotal;
                        if (leftover > 0)
                        {
                            Array.Copy(arr, bodyStartTotal, buf, 0, leftover);
                            bufPos = 0;
                            bufLen = leftover;
                        }
                        else
                        {
                            bufPos = 0;
                            bufLen = 0;
                        }
                        headerEndInBuf = i;
                        break;
                    }
                }
            }

            byte[] rawHdrBytes = headerMs.ToArray();
            string text = Encoding.UTF8.GetString(rawHdrBytes, 0, headerEndInBuf);
            int statusCode = 0;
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

            bool connectionClose = false;
            bool chunked = false;
            string? lengthValue = null;
            string? connectionValue = null;
            string? transferEncoding = null;

            string[] lines = text.Split('\n');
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
                chunked = true;

            bool noBody = string.Equals(method, "HEAD", StringComparison.OrdinalIgnoreCase) ||
                          (statusCode >= 100 && statusCode < 200) || statusCode == 204 || statusCode == 304;
            if (noBody)
                return (statusCode, text, Array.Empty<byte>(), connectionClose, true);

            if (chunked)
            {
                using var bodyMs = new MemoryStream();
                while (true)
                {
                    var lineSb = new StringBuilder();
                    while (true)
                    {
                        if (bufPos >= bufLen)
                        {
                            bufLen = await stream.ReadAsync(buf, 0, buf.Length, cancellationToken).ConfigureAwait(false);
                            bufPos = 0;
                            if (bufLen <= 0) break;
                        }
                        byte b = buf[bufPos++];
                        if (b == (byte)'\n') break;
                        if (b != (byte)'\r') lineSb.Append((char)b);
                    }
                    string sizeLine = lineSb.ToString().Trim();
                    int semi = sizeLine.IndexOf(';');
                    if (semi >= 0) sizeLine = sizeLine.Substring(0, semi).Trim();
                    int chunkSize = int.Parse(sizeLine, System.Globalization.NumberStyles.HexNumber);
                    if (chunkSize == 0)
                    {
                        // Drain trailer until empty line
                        while (true)
                        {
                            var trSb = new StringBuilder();
                            while (true)
                            {
                                if (bufPos >= bufLen)
                                {
                                    bufLen = await stream.ReadAsync(buf, 0, buf.Length, cancellationToken).ConfigureAwait(false);
                                    bufPos = 0;
                                    if (bufLen <= 0) break;
                                }
                                byte b = buf[bufPos++];
                                if (b == (byte)'\n') break;
                                if (b != (byte)'\r') trSb.Append((char)b);
                            }
                            if (trSb.Length == 0) break;
                        }
                        break;
                    }
                    int rem = chunkSize;
                    while (rem > 0)
                    {
                        if (bufPos >= bufLen)
                        {
                            bufLen = await stream.ReadAsync(buf, 0, buf.Length, cancellationToken).ConfigureAwait(false);
                            bufPos = 0;
                            if (bufLen <= 0) throw new IOException("Unexpected end of stream in chunked body.");
                        }
                        int take = Math.Min(rem, bufLen - bufPos);
                        bodyMs.Write(buf, bufPos, take);
                        bufPos += take;
                        rem -= take;
                    }
                    // Consume trailing CRLF after chunk data
                    int crlf = 0;
                    while (crlf < 2)
                    {
                        if (bufPos >= bufLen)
                        {
                            bufLen = await stream.ReadAsync(buf, 0, buf.Length, cancellationToken).ConfigureAwait(false);
                            bufPos = 0;
                            if (bufLen <= 0) break;
                        }
                        byte b = buf[bufPos++];
                        if (b == (byte)'\n') break;
                        crlf++;
                    }
                }
                return (statusCode, text, bodyMs.ToArray(), connectionClose, true);
            }

            if (lengthValue != null && int.TryParse(lengthValue, out int contentLength) && contentLength >= 0)
            {
                byte[] body = new byte[contentLength];
                int copied = 0;
                if (bufPos < bufLen)
                {
                    int take = Math.Min(contentLength, bufLen - bufPos);
                    Array.Copy(buf, bufPos, body, 0, take);
                    bufPos += take;
                    copied += take;
                }
                while (copied < contentLength)
                {
                    int n = await stream.ReadAsync(body, copied, contentLength - copied, cancellationToken).ConfigureAwait(false);
                    if (n <= 0) throw new IOException("Unexpected end of stream while reading HTTP response body.");
                    copied += n;
                }
                return (statusCode, text, body, connectionClose, true);
            }

            using var eofMs = new MemoryStream();
            if (bufPos < bufLen)
                eofMs.Write(buf, bufPos, bufLen - bufPos);
            while (true)
            {
                int n = await stream.ReadAsync(buf, 0, buf.Length, cancellationToken).ConfigureAwait(false);
                if (n <= 0) break;
                eofMs.Write(buf, 0, n);
            }
            return (statusCode, text, eofMs.ToArray(), true, false);
        }

        private string? BuildUnauthorizedHeader(
            Uri uri,
            string headersRaw,
            string currentAuth,
            ref NegotiateAuthentication? negotiateAuth)
        {
            bool hasNegotiate = false;
            bool hasBasic = false;
            string negotiateToken = string.Empty;
            string[] lines = headersRaw.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                int colon = line.IndexOf(':');
                if (colon <= 0) continue;
                string name = line.Substring(0, colon).Trim();
                if (!string.Equals(name, "WWW-Authenticate", StringComparison.OrdinalIgnoreCase)) continue;
                string value = line.Substring(colon + 1).Trim();
                if (value.StartsWith("Negotiate", StringComparison.OrdinalIgnoreCase))
                {
                    hasNegotiate = true;
                    if (value.Length > 9) negotiateToken = value.Substring(9).Trim();
                }
                else if (value.StartsWith("NTLM", StringComparison.OrdinalIgnoreCase))
                {
                    hasNegotiate = true;
                    if (value.Length > 4) negotiateToken = value.Substring(4).Trim();
                }
                else if (value.StartsWith("Basic", StringComparison.OrdinalIgnoreCase))
                {
                    hasBasic = true;
                }
            }

            if (hasNegotiate && (UseDefaultCredentials || Credentials != null))
            {
                bool canUse = UseDefaultCredentials;
                if (!canUse && Credentials != null)
                {
                    NetworkCredential? negotiateCred = Credentials.GetCredential(uri, "Negotiate");
                    canUse = negotiateCred != null;
                }
                if (canUse)
                {
                    byte[] incoming = Array.Empty<byte>();
                    if (!string.IsNullOrEmpty(negotiateToken))
                    {
                        try { incoming = Convert.FromBase64String(negotiateToken); }
                        catch (FormatException) { incoming = Array.Empty<byte>(); }
                    }
                    string? header = CreateNegotiateHeader(uri, ref negotiateAuth, incoming, out NegotiateAuthenticationStatusCode status);
                    if (status == NegotiateAuthenticationStatusCode.Completed || status == NegotiateAuthenticationStatusCode.ContinueNeeded)
                    {
                        if (status == NegotiateAuthenticationStatusCode.Completed)
                        {
                            negotiateAuth?.Dispose();
                            negotiateAuth = null;
                        }
                        return header;
                    }
                    negotiateAuth?.Dispose();
                    negotiateAuth = null;
                }
            }

            if (hasBasic && Credentials != null)
            {
                NetworkCredential? cred = Credentials.GetCredential(uri, "Basic");
                if (cred != null && !string.IsNullOrEmpty(cred.UserName))
                {
                    string header = BuildBasicHeader(cred);
                    if (header != currentAuth) return header;
                }
            }
            return null;
        }

        private string? CreateNegotiateHeader(
            Uri uri,
            ref NegotiateAuthentication? negotiateAuth,
            ReadOnlySpan<byte> incoming,
            out NegotiateAuthenticationStatusCode status)
        {
            if (negotiateAuth == null)
            {
                NetworkCredential? cred = null;
                if (!UseDefaultCredentials && Credentials != null)
                {
                    cred = Credentials.GetCredential(uri, "Negotiate");
                }
                var options = new NegotiateAuthenticationClientOptions
                {
                    Package = "Negotiate",
                    Credential = cred,
                    TargetName = "HTTP/" + uri.DnsSafeHost,
                    RequiredProtectionLevel = ProtectionLevel.None,
                    RequireMutualAuthentication = false,
                    AllowedImpersonationLevel = TokenImpersonationLevel.Identification,
                };
                negotiateAuth = new NegotiateAuthentication(options);
            }
            byte[]? outgoing = negotiateAuth.GetOutgoingBlob(incoming, out status);
            if (outgoing == null || outgoing.Length == 0) return null;
            return "Negotiate " + Convert.ToBase64String(outgoing);
        }

        private string? HandleProxyUnauthorized(Uri? proxyUri, string headersRaw, string currentAuth)
        {
            if (proxyUri == null) return null;
            bool basic = headersRaw.IndexOf("Basic", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!basic) return null;
            IWebProxy? proxy = Proxy ?? HttpClient.DefaultProxy;
            ICredentials? creds = DefaultProxyCredentials ?? proxy?.Credentials;
            NetworkCredential? cred = creds?.GetCredential(proxyUri, "Basic");
            if (cred == null || string.IsNullOrEmpty(cred.UserName)) return null;
            string header = BuildBasicHeader(cred);
            return header == currentAuth ? null : header;
        }

        private PooledConnection GetConnection(
            HttpRequestMessage request,
            Uri uri,
            bool isHttps,
            Uri? proxyUri,
            int timeoutMs,
            CancellationToken cancellationToken)
        {
            string connectHost = proxyUri != null ? proxyUri.DnsSafeHost : uri.DnsSafeHost;
            int connectPort = proxyUri != null ? (proxyUri.Port > 0 ? proxyUri.Port : 80) : uri.Port;
            string key = (isHttps ? "https://" : "http://") + connectHost + ":" + connectPort +
                         (proxyUri != null ? "|proxy=" + proxyUri.AbsoluteUri : string.Empty);
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs > 0 ? timeoutMs : 100000);
            long connectionId = 0;

            lock (_poolLock)
            {
                if (request.Version != null && request.Version.Major >= 2 &&
                    _sharedHttp2Connections.TryGetValue(key, out PooledConnection? h2Shared))
                {
                    if (h2Shared.Http2 != null && !h2Shared.Http2.IsClosed)
                        return h2Shared;
                    _sharedHttp2Connections.Remove(key);
                    DisposeConnection(h2Shared);
                }

                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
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
                            bool socketClosed = c.IsHttp2
                                ? (c.Http2 == null || c.Http2.IsClosed)
                                : !IsPooledConnectionHealthy(c, now);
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
                            list.RemoveAt(i);
                            return c;
                        }
                    }

                    int count = _connectionCounts.TryGetValue(key, out int existing) ? existing : 0;
                    if (MaxConnectionsPerServer > 0 && count >= MaxConnectionsPerServer)
                    {
                        int waitMs = 50;
                        DateTime nowWait = DateTime.UtcNow;
                        if (nowWait >= deadline)
                        {
                            throw new TimeoutException("Timed out waiting for an HTTP connection slot for " + key + ".");
                        }
                        int remain = (int)Math.Min(waitMs, Math.Max(1.0, (deadline - nowWait).TotalMilliseconds));
                        Monitor.Wait(_poolLock, remain);
                        continue;
                    }

                    _connectionCounts[key] = count + 1;
                    _nextConnectionId++;
                    connectionId = _nextConnectionId;
                    break;
                }
            }

            var endPoint = new DnsEndPoint(connectHost, connectPort);
            try
            {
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
                        int socketTimeout = timeoutMs > 0 ? timeoutMs : timeoutMsForSocket();
                        if (socketTimeout > 0)
                        {
                            socket.SendTimeout = socketTimeout;
                            socket.ReceiveTimeout = socketTimeout;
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
                    SlotHeld = true,
                };
            }
            catch
            {
                ReleaseConnectionSlot(key);
                throw;
            }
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
            if (request.Version != null && request.Version.Major >= 2)
            {
                var sslOpts = new SslClientAuthenticationOptions
                {
                    TargetHost = uri.DnsSafeHost,
                    ClientCertificates = ClientCertificates,
                    EnabledSslProtocols = SslProtocols,
                    CertificateRevocationCheckMode = CheckCertificateRevocationList ? X509RevocationMode.Online : X509RevocationMode.NoCheck,
                    ApplicationProtocols = new List<SslApplicationProtocol> { SslApplicationProtocol.Http2, SslApplicationProtocol.Http11 }
                };
                ssl.AuthenticateAsClient(sslOpts);
            }
            else
            {
                ssl.AuthenticateAsClient(uri.DnsSafeHost, ClientCertificates, SslProtocols, CheckCertificateRevocationList);
            }
            return ssl;
        }

        private void SendConnectRequest(
            Stream stream,
            Uri target,
            Uri proxyUri,
            string? proxyAuthHeader)
        {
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
            if (!string.IsNullOrEmpty(proxyAuthHeader))
            {
                sb.Append("Proxy-Authorization: ");
                sb.Append(proxyAuthHeader);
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
                buf[0] = buf[1];
                buf[1] = buf[2];
                buf[2] = buf[3];
                buf[3] = (byte)b;
                count++;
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

        private string? BuildProxyAuthorization(IWebProxy? proxy, Uri proxyUri)
        {
            ICredentials? creds = DefaultProxyCredentials ?? proxy?.Credentials;
            NetworkCredential? cred = creds?.GetCredential(proxyUri, "Basic");
            return cred == null || string.IsNullOrEmpty(cred.UserName) ? null : BuildBasicHeader(cred);
        }

        private static string BuildBasicHeader(NetworkCredential cred)
        {
            string user = string.IsNullOrEmpty(cred.Domain) ? cred.UserName : cred.Domain + "\\" + cred.UserName;
            return "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(user + ":" + cred.Password));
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

        private bool IsPooledConnectionHealthy(PooledConnection c, DateTime now)
        {
            if (c.Socket != null)
            {
                if (!c.Socket.Connected) return false;
                try
                {
                    if (c.Socket.Poll(0, SelectMode.SelectRead) && c.Socket.Available == 0)
                        return false;
                }
                catch
                {
                    return false;
                }
            }

            if (KeepAlivePingDelay != TimeSpan.FromMilliseconds(-1) &&
                KeepAlivePingDelay > TimeSpan.Zero &&
                KeepAlivePingPolicy == HttpKeepAlivePingPolicy.Always &&
                c.LastUsedUtc != default)
            {
                TimeSpan maxIdle = KeepAlivePingDelay + KeepAlivePingTimeout;
                if (now - c.LastUsedUtc >= maxIdle)
                    return false;
            }

            return true;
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

        private void DisposeConnection(PooledConnection connection)
        {
            var h2 = connection.Http2;
            connection.Http2 = null;
            if (h2 != null)
            {
                try { h2.Dispose(); } catch { }
            }
            try { connection.Stream?.Dispose(); } catch { }
            if (h2 != null)
            {
                try { h2.WaitReaderExit(500); } catch { }
            }
            connection.Stream = null!;
            connection.Socket = null;
            if (connection.SlotHeld)
            {
                connection.SlotHeld = false;
                ReleaseConnectionSlot(connection.Key);
            }
        }

        private void ReleaseConnectionSlot(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            lock (_poolLock)
            {
                if (_connectionCounts.TryGetValue(key, out int count))
                {
                    if (count <= 1) _connectionCounts.Remove(key);
                    else _connectionCounts[key] = count - 1;
                }
                Monitor.PulseAll(_poolLock);
            }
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
            var toDispose = new List<PooledConnection>();
            lock (_poolLock)
            {
                foreach (var kv in _connectionPool)
                {
                    for (int i = 0; i < kv.Value.Count; i++)
                        toDispose.Add(kv.Value[i]);
                }
                _connectionPool.Clear();
                foreach (var kv in _sharedHttp2Connections)
                    toDispose.Add(kv.Value);
                _sharedHttp2Connections.Clear();
            }
            for (int i = 0; i < toDispose.Count; i++)
                DisposeConnection(toDispose[i]);
        }
    }
}
