using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Threading;

namespace System.Net
{
    public enum HttpStatusCode
    {
        Continue = 100,
        SwitchingProtocols = 101,
        Processing = 102,
        EarlyHints = 103,
        OK = 200,
        Created = 201,
        Accepted = 202,
        NonAuthoritativeInformation = 203,
        NoContent = 204,
        ResetContent = 205,
        PartialContent = 206,
        MultiStatus = 207,
        AlreadyReported = 208,
        IMUsed = 226,
        MultipleChoices = 300,
        Ambiguous = 300,
        MovedPermanently = 301,
        Moved = 301,
        Found = 302,
        Redirect = 302,
        SeeOther = 303,
        RedirectMethod = 303,
        NotModified = 304,
        UseProxy = 305,
        Unused = 306,
        TemporaryRedirect = 307,
        RedirectKeepVerb = 307,
        PermanentRedirect = 308,
        BadRequest = 400,
        Unauthorized = 401,
        PaymentRequired = 402,
        Forbidden = 403,
        NotFound = 404,
        MethodNotAllowed = 405,
        NotAcceptable = 406,
        ProxyAuthenticationRequired = 407,
        RequestTimeout = 408,
        Conflict = 409,
        Gone = 410,
        LengthRequired = 411,
        PreconditionFailed = 412,
        RequestEntityTooLarge = 413,
        RequestUriTooLong = 414,
        UnsupportedMediaType = 415,
        RequestedRangeNotSatisfiable = 416,
        ExpectationFailed = 417,
        MisdirectedRequest = 421,
        UnprocessableEntity = 422,
        UnprocessableContent = 422,
        Locked = 423,
        FailedDependency = 424,
        UpgradeRequired = 426,
        PreconditionRequired = 428,
        TooManyRequests = 429,
        RequestHeaderFieldsTooLarge = 431,
        UnavailableForLegalReasons = 451,
        InternalServerError = 500,
        NotImplemented = 501,
        BadGateway = 502,
        ServiceUnavailable = 503,
        GatewayTimeout = 504,
        HttpVersionNotSupported = 505,
        VariantAlsoNegotiates = 506,
        InsufficientStorage = 507,
        LoopDetected = 508,
        NotExtended = 510,
        NetworkAuthenticationRequired = 511
    }

    public sealed class Cookie
    {
        public string Name { get; set; }
        public string Value { get; set; }
        public string Path { get; set; } = "/";
        public string Domain { get; set; } = string.Empty;
        public bool HttpOnly { get; set; }
        public bool Secure { get; set; }
        public bool Expired { get; set; }
        public DateTime Expires { get; set; } = DateTime.MinValue;

        public Cookie() { }
        public Cookie(string name, string value) : this(name, value, "/", string.Empty) { }
        public Cookie(string name, string value, string path) : this(name, value, path, string.Empty) { }
        public Cookie(string name, string value, string path, string domain)
        {
            Name = name ?? string.Empty;
            Value = value ?? string.Empty;
            Path = string.IsNullOrEmpty(path) ? "/" : path;
            Domain = domain ?? string.Empty;
        }

        public override string ToString() => Name + "=" + Value;
    }

    public sealed class CookieCollection : IEnumerable<Cookie>
    {
        private readonly List<Cookie> _items = new List<Cookie>();

        public int Count => _items.Count;
        public Cookie this[int index] => _items[index];
        public Cookie this[string name]
        {
            get
            {
                for (int i = 0; i < _items.Count; i++)
                    if (string.Equals(_items[i].Name, name, StringComparison.OrdinalIgnoreCase)) return _items[i];
                return null;
            }
        }

        public void Add(Cookie cookie)
        {
            if (cookie == null) throw new ArgumentNullException("cookie");
            for (int i = 0; i < _items.Count; i++)
            {
                if (string.Equals(_items[i].Name, cookie.Name, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(_items[i].Domain, cookie.Domain, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(_items[i].Path, cookie.Path, StringComparison.Ordinal))
                {
                    _items[i] = cookie;
                    return;
                }
            }
            _items.Add(cookie);
        }

        public void Add(CookieCollection cookies)
        {
            if (cookies == null) throw new ArgumentNullException("cookies");
            for (int i = 0; i < cookies.Count; i++) Add(cookies[i]);
        }

        public IEnumerator<Cookie> GetEnumerator() => _items.GetEnumerator();
    }

    public class CookieContainer
    {
        private readonly List<Cookie> _cookies = new List<Cookie>();
        public int Capacity { get; set; } = 300;
        public int PerDomainCapacity { get; set; } = 20;
        public int Count => _cookies.Count;

        public void Add(Cookie cookie)
        {
            if (cookie == null) throw new ArgumentNullException("cookie");
            for (int i = 0; i < _cookies.Count; i++)
            {
                var c = _cookies[i];
                if (string.Equals(c.Name, cookie.Name, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(c.Domain, cookie.Domain, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(c.Path, cookie.Path, StringComparison.Ordinal))
                {
                    _cookies[i] = cookie;
                    return;
                }
            }
            _cookies.Add(cookie);
        }

        public void Add(Uri uri, Cookie cookie)
        {
            if (uri == null) throw new ArgumentNullException("uri");
            if (cookie == null) throw new ArgumentNullException("cookie");
            if (string.IsNullOrEmpty(cookie.Domain)) cookie.Domain = uri.Host;
            Add(cookie);
        }

        public void Add(Uri uri, CookieCollection cookies)
        {
            if (uri == null) throw new ArgumentNullException("uri");
            if (cookies == null) throw new ArgumentNullException("cookies");
            for (int i = 0; i < cookies.Count; i++) Add(uri, cookies[i]);
        }

        public void SetCookies(Uri uri, string cookieHeader)
        {
            if (uri == null) throw new ArgumentNullException("uri");
            if (string.IsNullOrEmpty(cookieHeader)) return;
            string[] parts = cookieHeader.Split(';');
            if (parts.Length == 0) return;
            string nameVal = parts[0].Trim();
            int eq = nameVal.IndexOf('=');
            if (eq <= 0) return;
            var cookie = new Cookie(nameVal.Substring(0, eq).Trim(), nameVal.Substring(eq + 1).Trim(), "/", uri.Host);
            for (int i = 1; i < parts.Length; i++)
            {
                string attr = parts[i].Trim();
                if (string.Equals(attr, "HttpOnly", StringComparison.OrdinalIgnoreCase)) cookie.HttpOnly = true;
                else if (string.Equals(attr, "Secure", StringComparison.OrdinalIgnoreCase)) cookie.Secure = true;
                else if (attr.StartsWith("Path=", StringComparison.OrdinalIgnoreCase)) cookie.Path = attr.Substring(5).Trim();
                else if (attr.StartsWith("Domain=", StringComparison.OrdinalIgnoreCase))
                {
                    string d = attr.Substring(7).Trim();
                    if (d.StartsWith(".")) d = d.Substring(1);
                    cookie.Domain = d;
                }
            }
            Add(cookie);
        }

        public CookieCollection GetCookies(Uri uri)
        {
            if (uri == null) throw new ArgumentNullException("uri");
            var result = new CookieCollection();
            string host = uri.Host;
            string path = uri.AbsolutePath ?? "/";
            bool isHttps = string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase);
            for (int i = 0; i < _cookies.Count; i++)
            {
                var c = _cookies[i];
                if (c.Expired) continue;
                if (c.Secure && !isHttps) continue;
                if (!DomainMatches(host, c.Domain)) continue;
                if (!string.IsNullOrEmpty(c.Path) && !path.StartsWith(c.Path, StringComparison.Ordinal)) continue;
                result.Add(c);
            }
            return result;
        }

        public string GetCookieHeader(Uri uri)
        {
            CookieCollection cc = GetCookies(uri);
            if (cc.Count == 0) return string.Empty;
            var sb = new StringBuilder();
            for (int i = 0; i < cc.Count; i++)
            {
                if (i > 0) sb.Append("; ");
                sb.Append(cc[i].Name);
                sb.Append('=');
                sb.Append(cc[i].Value);
            }
            return sb.ToString();
        }

        private static bool DomainMatches(string host, string cookieDomain)
        {
            if (string.IsNullOrEmpty(cookieDomain)) return true;
            if (string.Equals(host, cookieDomain, StringComparison.OrdinalIgnoreCase)) return true;
            return host.EndsWith("." + cookieDomain, StringComparison.OrdinalIgnoreCase);
        }
    }
}

namespace System.Net.Http
{
    public class HttpRequestException : Exception
    {
        public HttpStatusCode? StatusCode { get; }
        public HttpRequestException() : base("An error occurred while sending the request.") { }
        public HttpRequestException(string message) : base(message) { }
        public HttpRequestException(string message, HttpStatusCode? statusCode) : base(message) { StatusCode = statusCode; }
    }

    public sealed class HttpMethod : IEquatable<HttpMethod>
    {
        public static HttpMethod Get { get; } = new HttpMethod("GET");
        public static HttpMethod Post { get; } = new HttpMethod("POST");
        public static HttpMethod Put { get; } = new HttpMethod("PUT");
        public static HttpMethod Delete { get; } = new HttpMethod("DELETE");
        public static HttpMethod Patch { get; } = new HttpMethod("PATCH");
        public static HttpMethod Head { get; } = new HttpMethod("HEAD");
        public static HttpMethod Options { get; } = new HttpMethod("OPTIONS");
        public static HttpMethod Trace { get; } = new HttpMethod("TRACE");
        public static HttpMethod Connect { get; } = new HttpMethod("CONNECT");
        public static HttpMethod Query { get; } = new HttpMethod("QUERY");

        public string Method { get; }

        public HttpMethod(string method)
        {
            if (string.IsNullOrWhiteSpace(method)) throw new ArgumentException("Method cannot be empty.", "method");
            Method = method;
        }

        public static HttpMethod Parse(ReadOnlySpan<char> method) => new HttpMethod(new string(method));

        public bool Equals(HttpMethod other)
            => other != null && string.Equals(Method, other.Method, StringComparison.OrdinalIgnoreCase);

        public override bool Equals(object obj) => obj is HttpMethod other && Equals(other);
        public override int GetHashCode() => Method.ToUpperInvariant().GetHashCode();

        public static bool operator ==(HttpMethod left, HttpMethod right)
            => ((object)left == (object)right) || ((object)left != null && left.Equals(right));

        public static bool operator !=(HttpMethod left, HttpMethod right) => !(left == right);
        public override string ToString() => Method;
    }

    public abstract class HttpHeaders : IEnumerable<KeyValuePair<string, IEnumerable<string>>>
    {
        private readonly List<string> _names = new List<string>();
        private readonly List<List<string>> _values = new List<List<string>>();

        public void Add(string name, string value)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Header name cannot be empty.", "name");
            int idx = FindIndex(name);
            if (idx >= 0) _values[idx].Add(value ?? string.Empty);
            else
            {
                _names.Add(name);
                var list = new List<string>();
                list.Add(value ?? string.Empty);
                _values.Add(list);
            }
        }

        public bool TryAddWithoutValidation(string name, string value)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            Add(name, value);
            return true;
        }

        public bool Contains(string name) => FindIndex(name) >= 0;

        public bool Remove(string name)
        {
            int idx = FindIndex(name);
            if (idx < 0) return false;
            _names.RemoveAt(idx);
            _values.RemoveAt(idx);
            return true;
        }

        public void Clear() { _names.Clear(); _values.Clear(); }

        public bool TryGetValues(string name, out IEnumerable<string> values)
        {
            int idx = FindIndex(name);
            if (idx >= 0) { values = _values[idx]; return true; }
            values = null;
            return false;
        }

        public IEnumerable<string> GetValues(string name)
        {
            if (!TryGetValues(name, out IEnumerable<string> vals))
                throw new InvalidOperationException("Header not found: " + name);
            return vals;
        }

        internal string FormatForWinHttp()
        {
            if (_names.Count == 0) return string.Empty;
            var sb = new StringBuilder();
            for (int i = 0; i < _names.Count; i++)
            {
                sb.Append(_names[i]);
                sb.Append(": ");
                List<string> vals = _values[i];
                for (int j = 0; j < vals.Count; j++)
                {
                    if (j > 0) sb.Append(", ");
                    sb.Append(vals[j]);
                }
                sb.Append("\r\n");
            }
            return sb.ToString();
        }

        internal string GetSingleHeader(string name)
        {
            int idx = FindIndex(name);
            if (idx < 0 || _values[idx].Count == 0) return null;
            return _values[idx][0];
        }

        internal void SetSingleHeader(string name, string value)
        {
            Remove(name);
            if (value != null)
                Add(name, value);
        }

        private int FindIndex(string name)
        {
            if (name == null) return -1;
            for (int i = 0; i < _names.Count; i++)
                if (string.Equals(_names[i], name, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        public IEnumerator<KeyValuePair<string, IEnumerable<string>>> GetEnumerator()
        {
            var list = new List<KeyValuePair<string, IEnumerable<string>>>(_names.Count);
            for (int i = 0; i < _names.Count; i++)
                list.Add(new KeyValuePair<string, IEnumerable<string>>(_names[i], _values[i]));
            return ((IEnumerable<KeyValuePair<string, IEnumerable<string>>>)list).GetEnumerator();
        }
    }

    public sealed class HttpRequestHeaders : HttpHeaders
    {
        public string Host
        {
            get => GetSingleHeader("Host");
            set => SetSingleHeader("Host", value);
        }

        public string UserAgent
        {
            get => GetSingleHeader("User-Agent");
            set => SetSingleHeader("User-Agent", value);
        }

        public string Authorization
        {
            get => GetSingleHeader("Authorization");
            set => SetSingleHeader("Authorization", value);
        }

        public string Accept
        {
            get => GetSingleHeader("Accept");
            set => SetSingleHeader("Accept", value);
        }

        public string CacheControl
        {
            get => GetSingleHeader("Cache-Control");
            set => SetSingleHeader("Cache-Control", value);
        }
    }

    public sealed class HttpResponseHeaders : HttpHeaders
    {
        public Uri Location
        {
            get
            {
                string val = GetSingleHeader("Location");
                if (string.IsNullOrEmpty(val)) return null;
                return new Uri(val, UriKind.RelativeOrAbsolute);
            }
            set => SetSingleHeader("Location", value != null ? value.OriginalString : null);
        }

        public string ETag
        {
            get => GetSingleHeader("ETag");
            set => SetSingleHeader("ETag", value);
        }

        public string Server
        {
            get => GetSingleHeader("Server");
            set => SetSingleHeader("Server", value);
        }

        public string WwwAuthenticate
        {
            get => GetSingleHeader("WWW-Authenticate");
            set => SetSingleHeader("WWW-Authenticate", value);
        }
    }

    public sealed class HttpContentHeaders : HttpHeaders
    {
        public long? ContentLength
        {
            get
            {
                string val = GetSingleHeader("Content-Length");
                if (val != null && long.TryParse(val, out long parsed)) return parsed;
                return null;
            }
            set => SetSingleHeader("Content-Length", value.HasValue ? value.Value.ToString() : null);
        }

        public string ContentType
        {
            get => GetSingleHeader("Content-Type");
            set => SetSingleHeader("Content-Type", value);
        }

        public string ContentDisposition
        {
            get => GetSingleHeader("Content-Disposition");
            set => SetSingleHeader("Content-Disposition", value);
        }

        public string ContentEncoding
        {
            get => GetSingleHeader("Content-Encoding");
            set => SetSingleHeader("Content-Encoding", value);
        }

        public string Allow
        {
            get => GetSingleHeader("Allow");
            set => SetSingleHeader("Allow", value);
        }
    }

    public abstract class HttpContent : IDisposable
    {
        public HttpContentHeaders Headers { get; } = new HttpContentHeaders();
        public abstract byte[] ReadAsByteArray();
        public virtual string ReadAsString() => Encoding.UTF8.GetString(ReadAsByteArray());
        public virtual Stream ReadAsStream() => new MemoryStream(ReadAsByteArray(), writable: false);
        public virtual Task<byte[]> ReadAsByteArrayAsync() => Task.FromResult(ReadAsByteArray());
        public virtual Task<string> ReadAsStringAsync() => Task.FromResult(ReadAsString());
        public virtual Task<Stream> ReadAsStreamAsync() => Task.FromResult(ReadAsStream());
        public virtual void Dispose() { }
    }

    public class ByteArrayContent : HttpContent
    {
        private readonly byte[] _data;

        public ByteArrayContent(byte[] content)
        {
            if (content == null) throw new ArgumentNullException("content");
            _data = content;
        }

        public ByteArrayContent(byte[] content, int offset, int count)
        {
            if (content == null) throw new ArgumentNullException("content");
            _data = new byte[count];
            for (int i = 0; i < count; i++) _data[i] = content[offset + i];
        }

        public override byte[] ReadAsByteArray() => _data;
    }

    public class StringContent : ByteArrayContent
    {
        public StringContent(string content) : this(content, Encoding.UTF8, "text/plain") { }
        public StringContent(string content, Encoding encoding) : this(content, encoding, "text/plain") { }
        public StringContent(string content, Encoding encoding, string mediaType)
            : base((encoding ?? Encoding.UTF8).GetBytes(content ?? string.Empty))
        {
            Headers.Add("Content-Type", (mediaType ?? "text/plain") + "; charset=utf-8");
        }
    }

    public class FormUrlEncodedContent : ByteArrayContent
    {
        public FormUrlEncodedContent(IEnumerable<KeyValuePair<string, string>> nameValueCollection)
            : base(GetContentByteArray(nameValueCollection))
        {
            Headers.Add("Content-Type", "application/x-www-form-urlencoded");
        }

        private static byte[] GetContentByteArray(IEnumerable<KeyValuePair<string, string>> nameValueCollection)
        {
            if (nameValueCollection == null) throw new ArgumentNullException("nameValueCollection");
            var sb = new StringBuilder();
            bool first = true;
            foreach (KeyValuePair<string, string> pair in nameValueCollection)
            {
                if (!first) sb.Append('&');
                first = false;
                sb.Append(Encode(pair.Key));
                sb.Append('=');
                sb.Append(Encode(pair.Value));
            }
            return Encoding.UTF8.GetBytes(sb.ToString());
        }

        private static string Encode(string data)
        {
            if (string.IsNullOrEmpty(data)) return string.Empty;
            return Uri.EscapeDataString(data).Replace("%20", "+");
        }
    }

    public class MultipartFormDataContent : HttpContent, IEnumerable<HttpContent>
    {
        private readonly string _boundary;
        private readonly List<HttpContent> _nestedContent = new List<HttpContent>();

        public MultipartFormDataContent() : this(Guid.NewGuid().ToString()) { }

        public MultipartFormDataContent(string boundary)
        {
            if (string.IsNullOrWhiteSpace(boundary))
                throw new ArgumentException("Boundary cannot be empty.", "boundary");
            _boundary = boundary;
            Headers.Add("Content-Type", "multipart/form-data; boundary=\"" + _boundary + "\"");
        }

        public void Add(HttpContent content)
        {
            if (content == null) throw new ArgumentNullException("content");
            _nestedContent.Add(content);
        }

        public void Add(HttpContent content, string name)
        {
            if (content == null) throw new ArgumentNullException("content");
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Name cannot be empty.", "name");
            if (!content.Headers.Contains("Content-Disposition"))
            {
                content.Headers.Add("Content-Disposition", "form-data; name=" + QuoteToken(name));
            }
            _nestedContent.Add(content);
        }

        public void Add(HttpContent content, string name, string fileName)
        {
            if (content == null) throw new ArgumentNullException("content");
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Name cannot be empty.", "name");
            if (string.IsNullOrWhiteSpace(fileName))
                throw new ArgumentException("File name cannot be empty.", "fileName");
            if (!content.Headers.Contains("Content-Disposition"))
            {
                content.Headers.Add("Content-Disposition", "form-data; name=" + QuoteToken(name) + "; filename=" + QuoteToken(fileName));
            }
            _nestedContent.Add(content);
        }

        private static string QuoteToken(string value)
        {
            if (value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"')
                return value;
            return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }

        public override byte[] ReadAsByteArray()
        {
            using var ms = new MemoryStream();
            byte[] crlf = Encoding.UTF8.GetBytes("\r\n");
            byte[] partPrefix = Encoding.UTF8.GetBytes("--" + _boundary + "\r\n");
            byte[] closingBoundary = Encoding.UTF8.GetBytes("--" + _boundary + "--\r\n");

            for (int i = 0; i < _nestedContent.Count; i++)
            {
                HttpContent part = _nestedContent[i];
                ms.Write(partPrefix, 0, partPrefix.Length);

                string headersText = part.Headers.FormatForWinHttp();
                if (headersText.Length > 0)
                {
                    byte[] hdrBytes = Encoding.UTF8.GetBytes(headersText);
                    ms.Write(hdrBytes, 0, hdrBytes.Length);
                }
                ms.Write(crlf, 0, crlf.Length);

                byte[] partData = part.ReadAsByteArray();
                if (partData != null && partData.Length > 0)
                {
                    ms.Write(partData, 0, partData.Length);
                }
                ms.Write(crlf, 0, crlf.Length);
            }

            ms.Write(closingBoundary, 0, closingBoundary.Length);
            return ms.ToArray();
        }

        public IEnumerator<HttpContent> GetEnumerator()
            => ((IEnumerable<HttpContent>)_nestedContent).GetEnumerator();

        public override void Dispose()
        {
            for (int i = 0; i < _nestedContent.Count; i++)
            {
                _nestedContent[i]?.Dispose();
            }
            _nestedContent.Clear();
        }
    }

    public class StreamContent : HttpContent
    {
        private readonly Stream _stream;
        public StreamContent(Stream content)
        {
            if (content == null) throw new ArgumentNullException("content");
            _stream = content;
        }

        public override byte[] ReadAsByteArray()
        {
            using var ms = new MemoryStream();
            byte[] buf = new byte[4096];
            int n;
            while ((n = _stream.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
            return ms.ToArray();
        }
    }

    public class HttpRequestMessage : IDisposable
    {
        public HttpMethod Method { get; set; }
        public Uri RequestUri { get; set; }
        public HttpContent Content { get; set; }
        public HttpRequestHeaders Headers { get; } = new HttpRequestHeaders();
        public Version Version { get; set; } = new Version(1, 1);

        public HttpRequestMessage() : this(HttpMethod.Get, (Uri)null) { }
        public HttpRequestMessage(HttpMethod method, string requestUri) : this(method, requestUri != null ? new Uri(requestUri, UriKind.RelativeOrAbsolute) : null) { }
        public HttpRequestMessage(HttpMethod method, Uri requestUri)
        {
            Method = method ?? HttpMethod.Get;
            RequestUri = requestUri;
        }

        public void Dispose() { Content?.Dispose(); }
    }

    public class HttpResponseMessage : IDisposable
    {
        public HttpStatusCode StatusCode { get; set; }
        public string ReasonPhrase { get; set; }
        public HttpResponseHeaders Headers { get; } = new HttpResponseHeaders();
        public HttpContent Content { get; set; }
        public HttpRequestMessage RequestMessage { get; set; }
        public Version Version { get; set; } = new Version(1, 1);

        public bool IsSuccessStatusCode => (int)StatusCode >= 200 && (int)StatusCode <= 299;

        public HttpResponseMessage() : this(HttpStatusCode.OK) { }
        public HttpResponseMessage(HttpStatusCode statusCode)
        {
            StatusCode = statusCode;
        }
        public override string ToString() => "StatusCode: " + ((int)StatusCode).ToString() + ", ReasonPhrase: '" + (ReasonPhrase ?? string.Empty) + "'";

        public HttpResponseMessage EnsureSuccessStatusCode()
        {
            if (!IsSuccessStatusCode)
                throw new HttpRequestException("Response status code does not indicate success: " + ((int)StatusCode).ToString(), StatusCode);
            return this;
        }

        public void Dispose() { Content?.Dispose(); }
    }

    public class HttpClientHandler : IDisposable
    {
        private int _maxAutomaticRedirections = 50;

        public bool AllowAutoRedirect { get; set; } = true;

        public int MaxAutomaticRedirections
        {
            get => _maxAutomaticRedirections;
            set
            {
                if (value <= 0)
                    throw new ArgumentOutOfRangeException("value", "MaxAutomaticRedirections must be greater than zero.");
                _maxAutomaticRedirections = value;
            }
        }

        public bool UseProxy { get; set; } = true;
        public bool UseCookies { get; set; } = true;
        public CookieContainer CookieContainer { get; set; } = new CookieContainer();

        public virtual void Dispose() { }
    }

    /// <summary>
    /// 标准同步 HTTP/HTTPS 客户端（基于 Win32 WinHTTP PAL，支持原生 TLS 1.2/1.3，零 CRT、零 GC、全 ARC 托管）。
    /// </summary>
    public class HttpClient : IDisposable
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_http_send")]
        private static extern bool NativeHttpSend(
            string method,
            string host,
            int port,
            int isHttps,
            string pathAndQuery,
            string reqHeaders,
            byte[] reqBody,
            int timeoutMs,
            out int outStatusCode,
            out string outRespHeaders,
            out byte[] outRespBody);

        private readonly HttpClientHandler _handler;
        private readonly bool _disposeHandler;

        public Uri BaseAddress { get; set; }
        public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(100);
        public HttpRequestHeaders DefaultRequestHeaders { get; } = new HttpRequestHeaders();
        public long MaxResponseContentBufferSize { get; set; } = int.MaxValue;

        public HttpClient() : this(new HttpClientHandler(), disposeHandler: true) { }

        public HttpClient(HttpClientHandler handler) : this(handler, disposeHandler: true) { }

        public HttpClient(HttpClientHandler handler, bool disposeHandler)
        {
            if (handler == null) throw new ArgumentNullException("handler");
            _handler = handler;
            _disposeHandler = disposeHandler;
        }

        public HttpResponseMessage Send(HttpRequestMessage request) => Send(request, CancellationToken.None);

        public HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request == null) throw new ArgumentNullException("request");
            cancellationToken.ThrowIfCancellationRequested();

            Uri uri = request.RequestUri;
            if (uri == null) uri = BaseAddress;
            else if (!uri.IsAbsoluteUri && BaseAddress != null) uri = new Uri(BaseAddress, uri.OriginalString);
            if (uri == null || !uri.IsAbsoluteUri)
                throw new InvalidOperationException("An invalid request URI was provided.");

            string method = request.Method.Method;
            HttpContent content = request.Content;
            int redirectsRemaining = _handler.AllowAutoRedirect ? _handler.MaxAutomaticRedirections : 0;

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                bool isHttps = uri.Scheme == "https";
                var hdrSb = new StringBuilder();
                hdrSb.Append(DefaultRequestHeaders.FormatForWinHttp());
                hdrSb.Append(request.Headers.FormatForWinHttp());
                if (_handler.UseCookies && _handler.CookieContainer != null)
                {
                    string cookieHdr = _handler.CookieContainer.GetCookieHeader(uri);
                    if (!string.IsNullOrEmpty(cookieHdr))
                    {
                        hdrSb.Append("Cookie: ");
                        hdrSb.Append(cookieHdr);
                        hdrSb.Append("\r\n");
                    }
                }
                byte[] body = null;
                if (content != null)
                {
                    hdrSb.Append(content.Headers.FormatForWinHttp());
                    body = content.ReadAsByteArray();
                }

                int timeoutMs = (int)Timeout.TotalMilliseconds;
                if (timeoutMs <= 0) timeoutMs = 100000;

                if (!NativeHttpSend(
                    method,
                    uri.DnsSafeHost,
                    uri.Port,
                    isHttps ? 1 : 0,
                    uri.PathAndQuery,
                    hdrSb.ToString(),
                    body,
                    timeoutMs,
                    out int statusCode,
                    out string respHeadersRaw,
                    out byte[] respBody))
                {
                    throw new HttpRequestException("WinHTTP request failed for " + uri.OriginalString);
                }

                var resp = new HttpResponseMessage((HttpStatusCode)statusCode)
                {
                    RequestMessage = request,
                    Content = new ByteArrayContent(respBody ?? Array.Empty<byte>())
                };

                if (!string.IsNullOrEmpty(respHeadersRaw))
                {
                    string[] lines = respHeadersRaw.Split('\n');
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string line = lines[i].Trim();
                        if (line.Length == 0) continue;
                        if (i == 0 && line.StartsWith("HTTP/"))
                        {
                            int sp1 = line.IndexOf(' ');
                            if (sp1 > 0)
                            {
                                int sp2 = line.IndexOf(' ', sp1 + 1);
                                if (sp2 > 0) resp.ReasonPhrase = line.Substring(sp2 + 1);
                            }
                            continue;
                        }
                        int colon = line.IndexOf(':');
                        if (colon > 0)
                        {
                            string k = line.Substring(0, colon).Trim();
                            string v = line.Substring(colon + 1).Trim();
                            resp.Headers.TryAddWithoutValidation(k, v);
                            if (_handler.UseCookies && _handler.CookieContainer != null &&
                                string.Equals(k, "Set-Cookie", StringComparison.OrdinalIgnoreCase))
                            {
                                _handler.CookieContainer.SetCookies(uri, v);
                            }
                        }
                    }
                }

                if (redirectsRemaining > 0 && IsRedirectStatusCode(statusCode) &&
                    resp.Headers.TryGetValues("Location", out IEnumerable<string> locations))
                {
                    string location = null;
                    foreach (string loc in locations) { location = loc; break; }
                    if (!string.IsNullOrEmpty(location))
                    {
                        resp.Dispose();
                        uri = new Uri(uri, location);
                        if (statusCode == 303 || ((statusCode == 301 || statusCode == 302) && string.Equals(method, "POST", StringComparison.OrdinalIgnoreCase)))
                        {
                            method = "GET";
                            content = null;
                        }
                        redirectsRemaining--;
                        continue;
                    }
                }

                return resp;
            }
        }

        private static bool IsRedirectStatusCode(int statusCode)
            => statusCode == 301 || statusCode == 302 || statusCode == 303 || statusCode == 307 || statusCode == 308;

        public HttpResponseMessage Get(string requestUri) => Send(new HttpRequestMessage(HttpMethod.Get, requestUri));
        public HttpResponseMessage Get(Uri requestUri) => Send(new HttpRequestMessage(HttpMethod.Get, requestUri));

        public string GetString(string requestUri)
        {
            using var resp = Get(requestUri);
            resp.EnsureSuccessStatusCode();
            return resp.Content.ReadAsString();
        }

        public string GetString(Uri requestUri)
        {
            using var resp = Get(requestUri);
            resp.EnsureSuccessStatusCode();
            return resp.Content.ReadAsString();
        }

        public byte[] GetByteArray(string requestUri)
        {
            using var resp = Get(requestUri);
            resp.EnsureSuccessStatusCode();
            return resp.Content.ReadAsByteArray();
        }

        public byte[] GetByteArray(Uri requestUri)
        {
            using var resp = Get(requestUri);
            resp.EnsureSuccessStatusCode();
            return resp.Content.ReadAsByteArray();
        }

        public Stream GetStream(string requestUri)
        {
            using var resp = Get(requestUri);
            resp.EnsureSuccessStatusCode();
            return resp.Content.ReadAsStream();
        }

        public Stream GetStream(Uri requestUri)
        {
            using var resp = Get(requestUri);
            resp.EnsureSuccessStatusCode();
            return resp.Content.ReadAsStream();
        }

        public HttpResponseMessage Post(string requestUri, HttpContent content)
            => Send(new HttpRequestMessage(HttpMethod.Post, requestUri) { Content = content });

        public HttpResponseMessage Post(Uri requestUri, HttpContent content)
            => Send(new HttpRequestMessage(HttpMethod.Post, requestUri) { Content = content });

        public HttpResponseMessage Put(string requestUri, HttpContent content)
            => Send(new HttpRequestMessage(HttpMethod.Put, requestUri) { Content = content });

        public HttpResponseMessage Put(Uri requestUri, HttpContent content)
            => Send(new HttpRequestMessage(HttpMethod.Put, requestUri) { Content = content });

        public HttpResponseMessage Patch(string requestUri, HttpContent content)
            => Send(new HttpRequestMessage(HttpMethod.Patch, requestUri) { Content = content });

        public HttpResponseMessage Patch(Uri requestUri, HttpContent content)
            => Send(new HttpRequestMessage(HttpMethod.Patch, requestUri) { Content = content });

        public HttpResponseMessage Delete(string requestUri)
            => Send(new HttpRequestMessage(HttpMethod.Delete, requestUri));

        public HttpResponseMessage Delete(Uri requestUri)
            => Send(new HttpRequestMessage(HttpMethod.Delete, requestUri));

        public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request)
            => Task.Run(() => Send(request));
        public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.Run(() => Send(request), cancellationToken);
        public Task<HttpResponseMessage> GetAsync(string requestUri)
            => Task.Run(() => Get(requestUri));
        public Task<HttpResponseMessage> GetAsync(Uri requestUri)
            => Task.Run(() => Get(requestUri));
        public Task<string> GetStringAsync(string requestUri)
            => Task.Run(() => GetString(requestUri));
        public Task<string> GetStringAsync(Uri requestUri)
            => Task.Run(() => GetString(requestUri));
        public Task<byte[]> GetByteArrayAsync(string requestUri)
            => Task.Run(() => GetByteArray(requestUri));
        public Task<byte[]> GetByteArrayAsync(Uri requestUri)
            => Task.Run(() => GetByteArray(requestUri));
        public Task<HttpResponseMessage> PostAsync(string requestUri, HttpContent content)
            => Task.Run(() => Post(requestUri, content));
        public Task<HttpResponseMessage> PostAsync(Uri requestUri, HttpContent content)
            => Task.Run(() => Post(requestUri, content));
        public Task<HttpResponseMessage> PutAsync(string requestUri, HttpContent content)
            => Task.Run(() => Put(requestUri, content));
        public Task<HttpResponseMessage> DeleteAsync(string requestUri)
            => Task.Run(() => Delete(requestUri));

        public void Dispose()
        {
            if (_disposeHandler) _handler?.Dispose();
        }
    }
}
