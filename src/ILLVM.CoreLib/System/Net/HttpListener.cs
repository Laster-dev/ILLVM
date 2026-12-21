using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;

namespace System.Net
{
    internal sealed class CaseInsensitiveHeaderComparer : IEqualityComparer<string>
    {
        public static readonly CaseInsensitiveHeaderComparer Instance = new CaseInsensitiveHeaderComparer();

        public bool Equals(string x, string y)
            => string.Equals(x, y, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode(string obj)
            => obj == null ? 0 : obj.ToUpperInvariant().GetHashCode();
    }

    /// <summary>存储 HttpListener 监听的 URI 前缀集合（无反向引用，零 ARC 循环）。</summary>
    public sealed class HttpListenerPrefixCollection : IEnumerable<string>
    {
        private readonly List<string> _prefixes = new List<string>();

        internal HttpListenerPrefixCollection() { }

        public int Count => _prefixes.Count;
        public bool IsReadOnly => false;
        public bool IsSynchronized => false;

        public void Add(string uriPrefix)
        {
            if (string.IsNullOrEmpty(uriPrefix))
                throw new ArgumentNullException("uriPrefix");
            if (!uriPrefix.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Only 'http://' prefixes are supported.", "uriPrefix");
            if (!uriPrefix.EndsWith("/"))
                throw new ArgumentException("Prefix must end with '/'.", "uriPrefix");

            if (!Contains(uriPrefix))
            {
                _prefixes.Add(uriPrefix);
            }
        }

        public bool Contains(string uriPrefix)
        {
            if (uriPrefix == null) return false;
            for (int i = 0; i < _prefixes.Count; i++)
            {
                if (string.Equals(_prefixes[i], uriPrefix, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public bool Remove(string uriPrefix)
        {
            if (uriPrefix == null) return false;
            for (int i = 0; i < _prefixes.Count; i++)
            {
                if (string.Equals(_prefixes[i], uriPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    _prefixes.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        public void Clear() => _prefixes.Clear();

        public void CopyTo(string[] array, int offset)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (offset < 0 || offset + _prefixes.Count > array.Length)
                throw new ArgumentOutOfRangeException("offset");
            for (int i = 0; i < _prefixes.Count; i++)
            {
                array[offset + i] = _prefixes[i];
            }
        }

        internal string GetAt(int index) => _prefixes[index];

        public List<string>.Enumerator GetEnumerator() => _prefixes.GetEnumerator();
        IEnumerator<string> IEnumerable<string>.GetEnumerator() => ((IEnumerable<string>)_prefixes).GetEnumerator();
    }

    /// <summary>表示传入的 HTTP/1.1 请求（无 Context/Response 反向引用，零 ARC 循环）。</summary>
    public sealed class HttpListenerRequest
    {
        public string HttpMethod { get; }
        public string RawUrl { get; }
        public Uri Url { get; }
        public Dictionary<string, string> Headers { get; }
        public long ContentLength64 { get; }
        public Stream InputStream { get; }
        public bool HasEntityBody => ContentLength64 > 0;
        public string ContentType => Headers.TryGetValue("Content-Type", out string ct) ? ct : null;
        public string UserAgent => Headers.TryGetValue("User-Agent", out string ua) ? ua : null;
        public string UserHostName => Headers.TryGetValue("Host", out string h) ? h : null;
        public Encoding ContentEncoding => Encoding.UTF8;

        internal HttpListenerRequest(
            string httpMethod,
            string rawUrl,
            Uri url,
            Dictionary<string, string> headers,
            long contentLength64,
            byte[] bodyBytes)
        {
            HttpMethod = httpMethod;
            RawUrl = rawUrl;
            Url = url;
            Headers = headers;
            ContentLength64 = contentLength64;
            InputStream = bodyBytes != null && bodyBytes.Length > 0
                ? new MemoryStream(bodyBytes, writable: false)
                : new MemoryStream(0);
        }
    }

    /// <summary>表示发送给客户端的 HTTP/1.1 响应（独占底层 TcpClient 与 NetworkStream，Close/Dispose 写出响应并释放套接字，零 ARC 循环）。</summary>
    public sealed class HttpListenerResponse : IDisposable
    {
        private TcpClient _client;
        private NetworkStream _networkStream;
        private MemoryStream _outputStream;
        private bool _closed;

        public int StatusCode { get; set; } = 200;
        public string StatusDescription { get; set; }
        public string ContentType { get; set; }
        public long ContentLength64 { get; set; } = -1;
        public Dictionary<string, string> Headers { get; }
        public Encoding ContentEncoding { get; set; } = Encoding.UTF8;
        public bool KeepAlive { get; set; }

        public Stream OutputStream => _outputStream;

        internal HttpListenerResponse(TcpClient client, NetworkStream networkStream)
        {
            _client = client;
            _networkStream = networkStream;
            _outputStream = new MemoryStream();
            Headers = new Dictionary<string, string>(CaseInsensitiveHeaderComparer.Instance);
        }

        public void AddHeader(string name, string value)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentNullException("name");
            Headers[name] = value ?? string.Empty;
        }

        public void Close(byte[] responseEntity, bool willBlock)
        {
            if (_closed) return;
            if (responseEntity != null && responseEntity.Length > 0)
            {
                _outputStream.Write(responseEntity, 0, responseEntity.Length);
            }
            Close();
        }

        public void Close()
        {
            if (_closed) return;
            _closed = true;

            try
            {
                if (_networkStream != null)
                {
                    byte[] body = _outputStream != null ? _outputStream.ToArray() : Array.Empty<byte>();
                    long contentLength = ContentLength64 >= 0 ? ContentLength64 : body.Length;
                    string reason = !string.IsNullOrEmpty(StatusDescription)
                        ? StatusDescription
                        : GetDefaultStatusDescription(StatusCode);

                    var sb = new StringBuilder(256);
                    sb.Append("HTTP/1.1 ");
                    sb.Append(StatusCode.ToString());
                    sb.Append(' ');
                    sb.Append(reason);
                    sb.Append("\r\n");

                    if (!string.IsNullOrEmpty(ContentType) && !Headers.ContainsKey("Content-Type"))
                    {
                        sb.Append("Content-Type: ");
                        sb.Append(ContentType);
                        sb.Append("\r\n");
                    }

                    if (!Headers.ContainsKey("Content-Length"))
                    {
                        sb.Append("Content-Length: ");
                        sb.Append(contentLength.ToString());
                        sb.Append("\r\n");
                    }

                    if (!Headers.ContainsKey("Connection"))
                    {
                        sb.Append(KeepAlive ? "Connection: keep-alive\r\n" : "Connection: close\r\n");
                    }

                    foreach (KeyValuePair<string, string> kv in Headers)
                    {
                        sb.Append(kv.Key);
                        sb.Append(": ");
                        sb.Append(kv.Value);
                        sb.Append("\r\n");
                    }

                    sb.Append("\r\n");

                    byte[] headerBytes = Encoding.UTF8.GetBytes(sb.ToString());
                    _networkStream.Write(headerBytes, 0, headerBytes.Length);
                    if (body.Length > 0)
                    {
                        _networkStream.Write(body, 0, body.Length);
                    }
                    _networkStream.Flush();
                }
            }
            finally
            {
                CleanupTransport();
            }
        }

        public void Abort()
        {
            if (_closed) return;
            _closed = true;
            CleanupTransport();
        }

        private void CleanupTransport()
        {
            if (_outputStream != null)
            {
                _outputStream.Dispose();
                _outputStream = null;
            }
            _networkStream = null;
            if (_client != null)
            {
                _client.Close();
                _client = null;
            }
        }

        public void Dispose() => Close();

        private static string GetDefaultStatusDescription(int statusCode)
        {
            switch (statusCode)
            {
                case 100: return "Continue";
                case 101: return "Switching Protocols";
                case 200: return "OK";
                case 201: return "Created";
                case 202: return "Accepted";
                case 204: return "No Content";
                case 206: return "Partial Content";
                case 301: return "Moved Permanently";
                case 302: return "Found";
                case 303: return "See Other";
                case 304: return "Not Modified";
                case 307: return "Temporary Redirect";
                case 308: return "Permanent Redirect";
                case 400: return "Bad Request";
                case 401: return "Unauthorized";
                case 403: return "Forbidden";
                case 404: return "Not Found";
                case 405: return "Method Not Allowed";
                case 408: return "Request Timeout";
                case 409: return "Conflict";
                case 410: return "Gone";
                case 411: return "Length Required";
                case 413: return "Payload Too Large";
                case 415: return "Unsupported Media Type";
                case 429: return "Too Many Requests";
                case 500: return "Internal Server Error";
                case 501: return "Not Implemented";
                case 502: return "Bad Gateway";
                case 503: return "Service Unavailable";
                case 504: return "Gateway Timeout";
                default: return "OK";
            }
        }
    }

    /// <summary>提供对 HttpListener 使用的请求和响应对象的访问（严格单向 DAG，零 ARC 循环）。</summary>
    public sealed class HttpListenerContext
    {
        public HttpListenerRequest Request { get; }
        public HttpListenerResponse Response { get; }

        internal HttpListenerContext(HttpListenerRequest request, HttpListenerResponse response)
        {
            Request = request;
            Response = response;
        }
    }

    /// <summary>
    /// 基于 TcpListener + NetworkStream 的轻量级 HTTP/1.1 服务端监听器（对齐 .NET 11 System.Net.HttpListener 核心 API，零 CRT、零 GC、零 ARC 循环）。
    /// </summary>
    public sealed class HttpListener : IDisposable
    {
        private const int MaxHeaderBytes = 65536;

        private readonly HttpListenerPrefixCollection _prefixes = new HttpListenerPrefixCollection();
        private TcpListener _tcpListener;
        private string _boundHost = "localhost";
        private int _boundPort = 80;
        private bool _isListening;
        private bool _disposed;

        public static bool IsSupported => true;
        public HttpListenerPrefixCollection Prefixes => _prefixes;
        public bool IsListening => _isListening;

        public void Start()
        {
            if (_disposed) throw new ObjectDisposedException("HttpListener");
            if (_isListening) return;
            if (_prefixes.Count == 0)
                throw new InvalidOperationException("At least one prefix must be added before starting HttpListener.");

            ParsePrefix(_prefixes.GetAt(0), out IPAddress bindAddress, out string hostDisplay, out int port);
            _boundHost = hostDisplay;
            _boundPort = port;

            _tcpListener = new TcpListener(bindAddress, port);
            _tcpListener.Start();
            _isListening = true;
        }

        public void Stop()
        {
            _isListening = false;
            if (_tcpListener != null)
            {
                _tcpListener.Stop();
                _tcpListener = null;
            }
        }

        public void Close()
        {
            Stop();
            _disposed = true;
        }

        public void Dispose() => Close();

        public HttpListenerContext GetContext()
        {
            if (_disposed) throw new ObjectDisposedException("HttpListener");
            if (!_isListening || _tcpListener == null)
                throw new InvalidOperationException("HttpListener has not been started.");

            TcpClient client = _tcpListener.AcceptTcpClient();
            try
            {
                NetworkStream stream = client.GetStream();
                HttpListenerRequest request = ReadHttpRequest(stream);
                HttpListenerResponse response = new HttpListenerResponse(client, stream);
                return new HttpListenerContext(request, response);
            }
            catch
            {
                client.Close();
                throw;
            }
        }

        private HttpListenerRequest ReadHttpRequest(NetworkStream stream)
        {
            byte[] readBuf = new byte[4096];
            byte[] accum = new byte[4096];
            int total = 0;
            int headerEnd = -1;

            while (headerEnd < 0)
            {
                int n = stream.Read(readBuf, 0, readBuf.Length);
                if (n <= 0)
                {
                    if (total == 0)
                        throw new IOException("Connection closed before receiving HTTP request.");
                    break;
                }

                if (total + n > MaxHeaderBytes)
                    throw new IOException("HTTP request headers exceeded maximum allowed size.");

                if (total + n > accum.Length)
                {
                    int newCap = accum.Length * 2;
                    while (newCap < total + n) newCap *= 2;
                    byte[] next = new byte[newCap];
                    for (int i = 0; i < total; i++) next[i] = accum[i];
                    accum = next;
                }

                for (int i = 0; i < n; i++) accum[total + i] = readBuf[i];
                int searchFrom = total >= 3 ? total - 3 : 0;
                total += n;

                headerEnd = FindHeaderTerminator(accum, searchFrom, total);
            }

            if (headerEnd < 0)
                throw new IOException("Malformed HTTP request: missing header terminator.");

            string headerBlock = Encoding.UTF8.GetString(accum, 0, headerEnd);
            int bodyStart = headerEnd + 4;
            int alreadyReadBody = total - bodyStart;

            string[] lines = headerBlock.Split(new string[] { "\r\n" }, StringSplitOptions.None);
            if (lines.Length == 0 || string.IsNullOrWhiteSpace(lines[0]))
                throw new IOException("Malformed HTTP request line.");

            string[] requestLineParts = lines[0].Split(' ');
            if (requestLineParts.Length < 2)
                throw new IOException("Malformed HTTP request line: " + lines[0]);

            string method = requestLineParts[0].Trim();
            string rawUrl = requestLineParts[1].Trim();

            var headers = new Dictionary<string, string>(CaseInsensitiveHeaderComparer.Instance);
            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrEmpty(line)) continue;
                int colon = line.IndexOf(':');
                if (colon <= 0) continue;
                string name = line.Substring(0, colon).Trim();
                string val = line.Substring(colon + 1).Trim();
                if (headers.TryGetValue(name, out string existing))
                {
                    headers[name] = existing + ", " + val;
                }
                else
                {
                    headers[name] = val;
                }
            }

            long contentLength = 0;
            if (headers.TryGetValue("Content-Length", out string clValue))
            {
                if (long.TryParse(clValue.Trim(), out long parsedLen) && parsedLen > 0)
                {
                    contentLength = parsedLen;
                }
            }

            byte[] bodyBytes = null;
            if (contentLength > 0)
            {
                int targetLen = (int)contentLength;
                bodyBytes = new byte[targetLen];
                int copied = alreadyReadBody < targetLen ? alreadyReadBody : targetLen;
                for (int i = 0; i < copied; i++)
                {
                    bodyBytes[i] = accum[bodyStart + i];
                }

                while (copied < targetLen)
                {
                    int n = stream.Read(bodyBytes, copied, targetLen - copied);
                    if (n <= 0) break;
                    copied += n;
                }
            }

            Uri url = BuildRequestUri(rawUrl, headers);
            return new HttpListenerRequest(method, rawUrl, url, headers, contentLength, bodyBytes);
        }

        private Uri BuildRequestUri(string rawUrl, Dictionary<string, string> headers)
        {
            if (rawUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                rawUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                return new Uri(rawUrl, UriKind.Absolute);
            }

            string authority;
            if (headers.TryGetValue("Host", out string hostHeader) && !string.IsNullOrWhiteSpace(hostHeader))
            {
                authority = hostHeader.Trim();
            }
            else
            {
                authority = _boundPort == 80 ? _boundHost : (_boundHost + ":" + _boundPort.ToString());
            }

            string path = rawUrl.StartsWith("/") ? rawUrl : ("/" + rawUrl);
            return new Uri("http://" + authority + path, UriKind.Absolute);
        }

        private static int FindHeaderTerminator(byte[] buffer, int startIndex, int length)
        {
            int limit = length - 3;
            for (int i = startIndex; i < limit; i++)
            {
                if (buffer[i] == (byte)'\r' &&
                    buffer[i + 1] == (byte)'\n' &&
                    buffer[i + 2] == (byte)'\r' &&
                    buffer[i + 3] == (byte)'\n')
                {
                    return i;
                }
            }
            return -1;
        }

        private static void ParsePrefix(string prefix, out IPAddress bindAddress, out string hostDisplay, out int port)
        {
            // prefix is validated to start with "http://" and end with "/"
            string rest = prefix.Substring(7);
            int slash = rest.IndexOf('/');
            string authority = slash >= 0 ? rest.Substring(0, slash) : rest;

            string host = authority;
            port = 80;
            int colon = authority.LastIndexOf(':');
            if (colon >= 0)
            {
                host = authority.Substring(0, colon);
                string portStr = authority.Substring(colon + 1);
                if (!int.TryParse(portStr, out port) || port <= 0 || port > 65535)
                    throw new ArgumentException("Invalid port in HttpListener prefix: " + prefix);
            }

            if (string.IsNullOrEmpty(host) || host == "*" || host == "+" || host == "0.0.0.0")
            {
                bindAddress = IPAddress.Any;
                hostDisplay = "localhost";
            }
            else if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase))
            {
                bindAddress = IPAddress.Loopback;
                hostDisplay = "localhost";
            }
            else if (IPAddress.TryParse(host, out IPAddress parsed))
            {
                bindAddress = parsed;
                hostDisplay = host;
            }
            else
            {
                bindAddress = IPAddress.Loopback;
                hostDisplay = host;
            }
        }
    }
}
