using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Runtime.InteropServices;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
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
        public DateTime TimeStamp { get; private set; }
        public string Comment { get; set; }
        public Uri CommentUri { get; set; }
        public bool Discard { get; set; }
        public int Version { get; set; }
        public string Port { get; set; }

        public Cookie() { TimeStamp = DateTime.Now; }
        public Cookie(string name, string value) : this(name, value, "/", string.Empty) { }
        public Cookie(string name, string value, string path) : this(name, value, path, string.Empty) { }
        public Cookie(string name, string value, string path, string domain)
        {
            Name = name ?? string.Empty;
            Value = value ?? string.Empty;
            Path = string.IsNullOrEmpty(path) ? "/" : path;
            Domain = domain ?? string.Empty;
            TimeStamp = DateTime.Now;
        }

        public override string ToString() => Name + "=" + Value;

        public override bool Equals(object obj)
        {
            if (!(obj is Cookie other)) return false;
            return string.Equals(Name, other.Name, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(Value, other.Value, StringComparison.Ordinal) &&
                string.Equals(Path, other.Path, StringComparison.Ordinal) &&
                string.Equals(Domain, other.Domain, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(Port, other.Port, StringComparison.Ordinal) &&
                string.Equals(Comment, other.Comment, StringComparison.Ordinal);
        }

        public override int GetHashCode()
        {
            int hash = (Name ?? string.Empty).ToLowerInvariant().GetHashCode();
            hash = (hash * 31) + (Value ?? string.Empty).GetHashCode();
            hash = (hash * 31) + (Path ?? string.Empty).GetHashCode();
            hash = (hash * 31) + (Domain ?? string.Empty).ToLowerInvariant().GetHashCode();
            return hash;
        }
    }

    public sealed class CookieCollection : ICollection<Cookie>, ICollection, IEnumerable<Cookie>
    {
        private readonly List<Cookie> _items = new List<Cookie>();

        public int Count => _items.Count;
        public bool IsReadOnly => false;
        public bool IsSynchronized => false;
        public object SyncRoot => this;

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

        public void Clear() => _items.Clear();

        public bool Contains(Cookie cookie)
        {
            if (cookie == null) return false;
            for (int i = 0; i < _items.Count; i++)
            {
                if (string.Equals(_items[i].Name, cookie.Name, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(_items[i].Domain, cookie.Domain, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(_items[i].Path, cookie.Path, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        public bool Remove(Cookie cookie)
        {
            if (cookie == null) return false;
            for (int i = 0; i < _items.Count; i++)
            {
                if (string.Equals(_items[i].Name, cookie.Name, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(_items[i].Domain, cookie.Domain, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(_items[i].Path, cookie.Path, StringComparison.Ordinal))
                {
                    _items.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        public void CopyTo(Cookie[] array, int index) => _items.CopyTo(array, index);

        public void CopyTo(Array array, int index)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (array is Cookie[] typed)
            {
                CopyTo(typed, index);
                return;
            }
            if (array is object[] objects)
            {
                for (int i = 0; i < _items.Count; i++) objects[index + i] = _items[i];
                return;
            }
            throw new ArgumentException("Invalid array type.", "array");
        }

        public IEnumerator GetEnumerator() => _items.GetEnumerator();

        IEnumerator<Cookie> IEnumerable<Cookie>.GetEnumerator() => _items.GetEnumerator();
    }

    public class CookieContainer
    {
        public const int DefaultCookieLimit = 300;
        public const int DefaultPerDomainCookieLimit = 20;
        public const int DefaultCookieLengthLimit = 4096;

        private readonly List<Cookie> _cookies = new List<Cookie>();
        private int _capacity = DefaultCookieLimit;
        private int _perDomainCapacity = DefaultPerDomainCookieLimit;
        private int _maxCookieSize = DefaultCookieLengthLimit;

        public CookieContainer() { }

        public CookieContainer(int capacity)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            _capacity = capacity;
        }

        public CookieContainer(int capacity, int perDomainCapacity, int maxCookieSize)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            if (perDomainCapacity < 0 || perDomainCapacity > capacity)
                throw new ArgumentOutOfRangeException(nameof(perDomainCapacity));
            if (maxCookieSize <= 0) throw new ArgumentOutOfRangeException(nameof(maxCookieSize));
            _capacity = capacity;
            _perDomainCapacity = perDomainCapacity;
            _maxCookieSize = maxCookieSize;
        }

        public int Capacity
        {
            get => _capacity;
            set
            {
                if (value <= 0) throw new ArgumentOutOfRangeException(nameof(value));
                _capacity = value;
            }
        }

        public int PerDomainCapacity
        {
            get => _perDomainCapacity;
            set
            {
                if (value < 0) throw new ArgumentOutOfRangeException(nameof(value));
                _perDomainCapacity = value;
            }
        }

        public int MaxCookieSize
        {
            get => _maxCookieSize;
            set
            {
                if (value <= 0) throw new ArgumentOutOfRangeException(nameof(value));
                _maxCookieSize = value;
            }
        }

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

        public void Add(CookieCollection cookies)
        {
            if (cookies == null) throw new ArgumentNullException("cookies");
            for (int i = 0; i < cookies.Count; i++) Add(cookies[i]);
        }

        public CookieCollection GetAllCookies()
        {
            var result = new CookieCollection();
            for (int i = 0; i < _cookies.Count; i++)
            {
                if (!_cookies[i].Expired)
                {
                    result.Add(_cookies[i]);
                }
            }
            return result;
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
        public HttpRequestError HttpRequestError { get; }

        public HttpRequestException() : base("An error occurred while sending the request.") { }
        public HttpRequestException(string message) : base(message) { }
        public HttpRequestException(string message, Exception inner) : base(message, inner) { }
        public HttpRequestException(string message, HttpStatusCode? statusCode) : base(message) { StatusCode = statusCode; }
        public HttpRequestException(string message, Exception inner, HttpStatusCode? statusCode) : base(message, inner) { StatusCode = statusCode; }
        public HttpRequestException(HttpRequestError httpRequestError, string message = null, Exception inner = null, HttpStatusCode? statusCode = null)
            : base(message ?? "An error occurred while sending the request.", inner)
        {
            HttpRequestError = httpRequestError;
            StatusCode = statusCode;
        }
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

    public abstract class HttpContent : IDisposable
    {
        private byte[] _bufferedBytes;

        public HttpContentHeaders Headers { get; } = new HttpContentHeaders();
        public abstract byte[] ReadAsByteArray();
        public virtual string ReadAsString() => Encoding.UTF8.GetString(ReadAsByteArray());
        public virtual Stream ReadAsStream() => new MemoryStream(ReadAsByteArray(), writable: false);
        public virtual Stream ReadAsStream(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ReadAsStream();
        }
        public virtual Task<byte[]> ReadAsByteArrayAsync() => Task.FromResult(ReadAsByteArray());
        public virtual Task<byte[]> ReadAsByteArrayAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(ReadAsByteArray());
        }
        public virtual Task<string> ReadAsStringAsync() => Task.FromResult(ReadAsString());
        public virtual Task<string> ReadAsStringAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(ReadAsString());
        }
        public virtual Task<Stream> ReadAsStreamAsync() => Task.FromResult(ReadAsStream());
        public virtual Task<Stream> ReadAsStreamAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(ReadAsStream(cancellationToken));
        }

        public Task CopyToAsync(Stream stream) => CopyToAsync(stream, CancellationToken.None);
        public Task CopyToAsync(Stream stream, CancellationToken cancellationToken)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            cancellationToken.ThrowIfCancellationRequested();
            byte[] data = _bufferedBytes ?? ReadAsByteArray();
            if (data != null && data.Length > 0)
                stream.Write(data, 0, data.Length);
            return Task.CompletedTask;
        }

        public void CopyTo(Stream stream, TransportContext context, CancellationToken cancellationToken)
        {
            CopyToAsync(stream, context, cancellationToken).GetAwaiter().GetResult();
        }

        public Task CopyToAsync(Stream stream, TransportContext context)
            => CopyToAsync(stream, context, CancellationToken.None);

        public Task CopyToAsync(Stream stream, TransportContext context, CancellationToken cancellationToken)
        {
            _ = context;
            return CopyToAsync(stream, cancellationToken);
        }

        public Task LoadIntoBufferAsync() => LoadIntoBufferAsync(int.MaxValue, CancellationToken.None);
        public Task LoadIntoBufferAsync(CancellationToken cancellationToken) => LoadIntoBufferAsync(int.MaxValue, cancellationToken);
        public Task LoadIntoBufferAsync(long maxBufferSize) => LoadIntoBufferAsync(maxBufferSize, CancellationToken.None);
        public Task LoadIntoBufferAsync(long maxBufferSize, CancellationToken cancellationToken)
        {
            if (maxBufferSize < 0) throw new ArgumentOutOfRangeException("maxBufferSize");
            cancellationToken.ThrowIfCancellationRequested();
            byte[] data = _bufferedBytes ?? ReadAsByteArray();
            if (data != null && data.Length > maxBufferSize)
                throw new HttpRequestException("Cannot write more bytes to the buffer than the configured maximum buffer size: " + maxBufferSize.ToString() + ".");
            _bufferedBytes = data;
            return Task.CompletedTask;
        }

        public virtual void Dispose() { _bufferedBytes = null; }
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
        public StringContent(string content, MediaTypeHeaderValue mediaType)
            : this(content, Encoding.UTF8, mediaType) { }
        public StringContent(string content, Encoding encoding, MediaTypeHeaderValue mediaType)
            : base((encoding ?? Encoding.UTF8).GetBytes(content ?? string.Empty))
        {
            if (mediaType != null)
                Headers.ContentType = mediaType;
            else
                Headers.Add("Content-Type", "text/plain; charset=utf-8");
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
        private readonly int _bufferSize;

        public StreamContent(Stream content) : this(content, 4096) { }

        public StreamContent(Stream content, int bufferSize)
        {
            if (content == null) throw new ArgumentNullException("content");
            if (bufferSize <= 0) throw new ArgumentOutOfRangeException("bufferSize");
            _stream = content;
            _bufferSize = bufferSize;
        }

        public override byte[] ReadAsByteArray()
        {
            using var ms = new MemoryStream();
            byte[] buf = new byte[_bufferSize];
            int n;
            while ((n = _stream.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
            return ms.ToArray();
        }
    }

    public class HttpRequestMessage : IDisposable
    {
        private HttpRequestOptions _options;

        public HttpMethod Method { get; set; }
        public Uri RequestUri { get; set; }
        public HttpContent Content { get; set; }
        public HttpRequestHeaders Headers { get; } = new HttpRequestHeaders();
        public Version Version { get; set; } = new Version(1, 1);
        public HttpVersionPolicy VersionPolicy { get; set; } = HttpVersionPolicy.RequestVersionOrLower;
        public long? ConnectionId { get; set; }
        public HttpRequestOptions Options => _options ?? (_options = new HttpRequestOptions());
        public IDictionary<string, object> Properties => Options;

        public HttpRequestMessage() : this(HttpMethod.Get, (Uri)null) { }
        public HttpRequestMessage(HttpMethod method, string requestUri) : this(method, requestUri != null ? new Uri(requestUri, UriKind.RelativeOrAbsolute) : null) { }
        public HttpRequestMessage(HttpMethod method, Uri requestUri)
        {
            Method = method ?? HttpMethod.Get;
            RequestUri = requestUri;
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.Append("Method: ");
            sb.Append(Method.ToString());
            sb.Append(", RequestUri: '");
            sb.Append(RequestUri != null ? RequestUri.OriginalString : "<null>");
            sb.Append("', Version: ");
            sb.Append(Version != null ? Version.ToString() : "<null>");
            return sb.ToString();
        }

        public void Dispose() { Content?.Dispose(); }
    }

    public class HttpResponseMessage : IDisposable
    {
        private HttpResponseHeaders _trailingHeaders;

        public HttpStatusCode StatusCode { get; set; }
        public string ReasonPhrase { get; set; }
        public HttpResponseHeaders Headers { get; } = new HttpResponseHeaders();
        public HttpResponseHeaders TrailingHeaders => _trailingHeaders ?? (_trailingHeaders = new HttpResponseHeaders());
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

    public partial class HttpClientHandler : HttpMessageHandler
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_http_send")]
        internal static extern bool NativeHttpSend(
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

        private int _maxAutomaticRedirections = 50;
        private int _maxConnectionsPerServer = int.MaxValue;
        private int _maxResponseHeadersLength = 64;
        private long _maxRequestContentBufferSize;
        private IDictionary<string, object> _properties;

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
        public bool UseDefaultCredentials { get; set; }
        public bool PreAuthenticate { get; set; }
        public bool CheckCertificateRevocationList { get; set; }
        public ClientCertificateOption ClientCertificateOptions { get; set; } = ClientCertificateOption.Manual;
        public CookieContainer CookieContainer { get; set; } = new CookieContainer();
        public virtual bool SupportsAutomaticDecompression => true;
        public virtual bool SupportsProxy => true;
        public virtual bool SupportsRedirectConfiguration => true;
        public IDictionary<string, object> Properties => _properties ?? (_properties = new Dictionary<string, object>(StringComparer.Ordinal));
        public DecompressionMethods AutomaticDecompression { get; set; } = DecompressionMethods.None;
        public ICredentials Credentials { get; set; }
        public ICredentials DefaultProxyCredentials { get; set; }
        public IWebProxy Proxy { get; set; }
        public SslProtocols SslProtocols { get; set; } = SslProtocols.None;
        public X509CertificateCollection ClientCertificates { get; } = new X509CertificateCollection();
        public Func<HttpRequestMessage, X509Certificate2, X509Chain, SslPolicyErrors, bool> ServerCertificateCustomValidationCallback { get; set; }
        public static Func<HttpRequestMessage, X509Certificate2, X509Chain, SslPolicyErrors, bool> DangerousAcceptAnyServerCertificateValidator { get; } =
            (request, certificate, chain, errors) => true;

        public int MaxConnectionsPerServer
        {
            get => _maxConnectionsPerServer;
            set
            {
                if (value < 1) throw new ArgumentOutOfRangeException("value");
                _maxConnectionsPerServer = value;
            }
        }

        public int MaxResponseHeadersLength
        {
            get => _maxResponseHeadersLength;
            set
            {
                if (value <= 0) throw new ArgumentOutOfRangeException("value");
                _maxResponseHeadersLength = value;
            }
        }

        public long MaxRequestContentBufferSize
        {
            get => _maxRequestContentBufferSize;
            set
            {
                if (value < 0) throw new ArgumentOutOfRangeException("value");
                _maxRequestContentBufferSize = value;
            }
        }

        protected internal override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request == null) throw new ArgumentNullException("request");
            cancellationToken.ThrowIfCancellationRequested();

            Uri uri = request.RequestUri;
            if (uri == null || !uri.IsAbsoluteUri)
                throw new InvalidOperationException("An invalid request URI was provided.");

            string method = request.Method.Method;
            HttpContent content = request.Content;
            int redirectsRemaining = AllowAutoRedirect ? MaxAutomaticRedirections : 0;

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var hdrSb = new StringBuilder();
                hdrSb.Append(request.Headers.FormatForWinHttp());
                if (UseCookies && CookieContainer != null)
                {
                    string cookieHdr = CookieContainer.GetCookieHeader(uri);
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

                SetTransportTimeout(100000);
                long metricsStart = System.Diagnostics.Stopwatch.GetTimestamp();
                if (!SendTransport(request, method, uri, hdrSb.ToString(), body, 100000, cancellationToken,
                    out int statusCode, out string respHeadersRaw, out byte[] respBody))
                {
                    RecordHttpRequestMetrics(request, 0, System.Diagnostics.Stopwatch.GetElapsedTime(metricsStart));
                    throw new HttpRequestException("HTTP request failed for " + uri.OriginalString);
                }
                RecordHttpRequestMetrics(request, statusCode, System.Diagnostics.Stopwatch.GetElapsedTime(metricsStart));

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
                            if (UseCookies && CookieContainer != null &&
                                string.Equals(k, "Set-Cookie", StringComparison.OrdinalIgnoreCase))
                            {
                                CookieContainer.SetCookies(uri, v);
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

        protected internal override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request == null) throw new ArgumentNullException("request");
            cancellationToken.ThrowIfCancellationRequested();
            Uri uri = request.RequestUri;
            if (uri == null || !uri.IsAbsoluteUri)
                throw new InvalidOperationException("An invalid request URI was provided.");

            string method = request.Method.Method;
            HttpContent content = request.Content;
            int redirectsRemaining = AllowAutoRedirect ? MaxAutomaticRedirections : 0;

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var hdrSb = new StringBuilder();
                hdrSb.Append(request.Headers.FormatForWinHttp());
                if (UseCookies && CookieContainer != null)
                {
                    string cookieHdr = CookieContainer.GetCookieHeader(uri);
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
                    body = await content.ReadAsByteArrayAsync().ConfigureAwait(false);
                }

                var result = await SendTransportAsync(request, method, uri, hdrSb.ToString(), body, 100000, cancellationToken).ConfigureAwait(false);
                if (!result.Ok)
                    throw new HttpRequestException("HTTP request failed for " + uri.OriginalString);

                int statusCode = result.StatusCode;
                string respHeadersRaw = result.RespHeadersRaw;
                byte[] respBody = result.RespBody;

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
                            if (UseCookies && CookieContainer != null &&
                                string.Equals(k, "Set-Cookie", StringComparison.OrdinalIgnoreCase))
                            {
                                CookieContainer.SetCookies(uri, v);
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
    }

    /// <summary>
    /// 标准同步 HTTP/HTTPS 客户端（基于 Win32 WinHTTP PAL，支持原生 TLS 1.2/1.3，零 CRT、零 GC、全 ARC 托管）。
    /// </summary>
    public class HttpClient : HttpMessageInvoker
    {
        private readonly HttpMessageHandler _handler;
        private readonly HttpClientHandler _clientHandler;
        private CancellationTokenSource _pendingRequestsCts = new CancellationTokenSource();

        public Uri BaseAddress { get; set; }
        public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(100);
        public HttpRequestHeaders DefaultRequestHeaders { get; } = new HttpRequestHeaders();
        public Version DefaultRequestVersion { get; set; } = new Version(1, 1);
        public HttpVersionPolicy DefaultVersionPolicy { get; set; } = HttpVersionPolicy.RequestVersionOrLower;
        public long MaxResponseContentBufferSize { get; set; } = int.MaxValue;

        public static IWebProxy DefaultProxy
        {
            get => _defaultProxy;
            set => _defaultProxy = value ?? throw new ArgumentNullException(nameof(value));
        }
        private static IWebProxy _defaultProxy = new EnvironmentWebProxy();

        public HttpClient() : this(new HttpClientHandler(), disposeHandler: true) { }

        public HttpClient(HttpMessageHandler handler) : this(handler, disposeHandler: true) { }

        public HttpClient(HttpMessageHandler handler, bool disposeHandler) : base(handler, disposeHandler)
        {
            _handler = handler;
            _clientHandler = handler as HttpClientHandler;
        }

        public void CancelPendingRequests()
        {
            CancellationTokenSource oldCts = _pendingRequestsCts;
            _pendingRequestsCts = new CancellationTokenSource();
            oldCts.Cancel();
            oldCts.Dispose();
        }

        public HttpResponseMessage Send(HttpRequestMessage request) => Send(request, HttpCompletionOption.ResponseContentRead, CancellationToken.None);

        public override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
            => Send(request, HttpCompletionOption.ResponseContentRead, cancellationToken);

        public HttpResponseMessage Send(HttpRequestMessage request, HttpCompletionOption completionOption)
            => Send(request, completionOption, CancellationToken.None);

        public HttpResponseMessage Send(HttpRequestMessage request, HttpCompletionOption completionOption, CancellationToken cancellationToken)
        {
            if (request == null) throw new ArgumentNullException("request");
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _pendingRequestsCts.Token);
            CancellationToken token = linkedCts.Token;
            token.ThrowIfCancellationRequested();

            Uri uri = request.RequestUri;
            if (uri == null) uri = BaseAddress;
            else if (!uri.IsAbsoluteUri && BaseAddress != null) uri = new Uri(BaseAddress, uri.OriginalString);
            if (uri == null || !uri.IsAbsoluteUri)
                throw new InvalidOperationException("An invalid request URI was provided.");

            request.RequestUri = uri;
            foreach (var kv in DefaultRequestHeaders)
            {
                if (!request.Headers.Contains(kv.Key))
                    request.Headers.TryAddWithoutValidation(kv.Key, kv.Value);
            }

            if (_clientHandler != null)
            {
                string method = request.Method.Method;
                HttpContent content = request.Content;
                int redirectsRemaining = _clientHandler.AllowAutoRedirect ? _clientHandler.MaxAutomaticRedirections : 0;

                while (true)
                {
                    token.ThrowIfCancellationRequested();
                    var hdrSb = new StringBuilder();
                    hdrSb.Append(request.Headers.FormatForWinHttp());
                    if (_clientHandler.UseCookies && _clientHandler.CookieContainer != null)
                    {
                        string cookieHdr = _clientHandler.CookieContainer.GetCookieHeader(uri);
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

                    _clientHandler.SetTransportTimeout(timeoutMs);
                    if (!_clientHandler.SendTransport(request, method, uri, hdrSb.ToString(), body, timeoutMs, token,
                        out int statusCode, out string respHeadersRaw, out byte[] respBody))
                    {
                        throw new HttpRequestException("HTTP request failed for " + uri.OriginalString);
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
                                if (_clientHandler.UseCookies && _clientHandler.CookieContainer != null &&
                                    string.Equals(k, "Set-Cookie", StringComparison.OrdinalIgnoreCase))
                                {
                                    _clientHandler.CookieContainer.SetCookies(uri, v);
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

            return base.Send(request, token);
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
            => SendAsync(request, HttpCompletionOption.ResponseContentRead, CancellationToken.None);
        public override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken);
        public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, HttpCompletionOption completionOption)
            => SendAsync(request, completionOption, CancellationToken.None);
        public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, HttpCompletionOption completionOption, CancellationToken cancellationToken)
        {
            if (request == null) throw new ArgumentNullException("request");
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _pendingRequestsCts.Token);
            CancellationToken token = linkedCts.Token;
            token.ThrowIfCancellationRequested();

            Uri uri = request.RequestUri;
            if (uri == null) uri = BaseAddress;
            else if (!uri.IsAbsoluteUri && BaseAddress != null) uri = new Uri(BaseAddress, uri.OriginalString);
            if (uri == null || !uri.IsAbsoluteUri)
                throw new InvalidOperationException("An invalid request URI was provided.");

            request.RequestUri = uri;
            foreach (var kv in DefaultRequestHeaders)
            {
                if (!request.Headers.Contains(kv.Key))
                    request.Headers.TryAddWithoutValidation(kv.Key, kv.Value);
            }

            if (_clientHandler == null)
            {
                return await _handler.SendAsync(request, token).ConfigureAwait(false);
            }

            int timeoutMs = (int)Timeout.TotalMilliseconds;
            if (timeoutMs <= 0) timeoutMs = 100000;
            _clientHandler.SetTransportTimeout(timeoutMs);
            return await _clientHandler.SendAsync(request, token).ConfigureAwait(false);
        }

        public Task<HttpResponseMessage> GetAsync(string requestUri)
            => GetAsync(requestUri, HttpCompletionOption.ResponseContentRead, CancellationToken.None);
        public Task<HttpResponseMessage> GetAsync(string requestUri, CancellationToken cancellationToken)
            => GetAsync(requestUri, HttpCompletionOption.ResponseContentRead, cancellationToken);
        public Task<HttpResponseMessage> GetAsync(string requestUri, HttpCompletionOption completionOption)
            => GetAsync(requestUri, completionOption, CancellationToken.None);
        public Task<HttpResponseMessage> GetAsync(string requestUri, HttpCompletionOption completionOption, CancellationToken cancellationToken)
            => SendAsync(new HttpRequestMessage(HttpMethod.Get, requestUri), completionOption, cancellationToken);

        public Task<HttpResponseMessage> GetAsync(Uri requestUri)
            => GetAsync(requestUri, HttpCompletionOption.ResponseContentRead, CancellationToken.None);
        public Task<HttpResponseMessage> GetAsync(Uri requestUri, CancellationToken cancellationToken)
            => GetAsync(requestUri, HttpCompletionOption.ResponseContentRead, cancellationToken);
        public Task<HttpResponseMessage> GetAsync(Uri requestUri, HttpCompletionOption completionOption)
            => GetAsync(requestUri, completionOption, CancellationToken.None);
        public Task<HttpResponseMessage> GetAsync(Uri requestUri, HttpCompletionOption completionOption, CancellationToken cancellationToken)
            => SendAsync(new HttpRequestMessage(HttpMethod.Get, requestUri), completionOption, cancellationToken);

        public Task<string> GetStringAsync(string requestUri)
            => GetStringAsync(requestUri, CancellationToken.None);
        public async Task<string> GetStringAsync(string requestUri, CancellationToken cancellationToken)
        {
            using var resp = await SendAsync(new HttpRequestMessage(HttpMethod.Get, requestUri), HttpCompletionOption.ResponseContentRead, cancellationToken).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            return await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
        }

        public Task<string> GetStringAsync(Uri requestUri)
            => GetStringAsync(requestUri, CancellationToken.None);
        public async Task<string> GetStringAsync(Uri requestUri, CancellationToken cancellationToken)
        {
            using var resp = await SendAsync(new HttpRequestMessage(HttpMethod.Get, requestUri), HttpCompletionOption.ResponseContentRead, cancellationToken).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            return await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
        }

        public Task<byte[]> GetByteArrayAsync(string requestUri)
            => GetByteArrayAsync(requestUri, CancellationToken.None);
        public async Task<byte[]> GetByteArrayAsync(string requestUri, CancellationToken cancellationToken)
        {
            using var resp = await SendAsync(new HttpRequestMessage(HttpMethod.Get, requestUri), HttpCompletionOption.ResponseContentRead, cancellationToken).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            return await resp.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
        }

        public Task<byte[]> GetByteArrayAsync(Uri requestUri)
            => GetByteArrayAsync(requestUri, CancellationToken.None);
        public async Task<byte[]> GetByteArrayAsync(Uri requestUri, CancellationToken cancellationToken)
        {
            using var resp = await SendAsync(new HttpRequestMessage(HttpMethod.Get, requestUri), HttpCompletionOption.ResponseContentRead, cancellationToken).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            return await resp.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
        }

        public Task<Stream> GetStreamAsync(string requestUri)
            => GetStreamAsync(requestUri, CancellationToken.None);
        public async Task<Stream> GetStreamAsync(string requestUri, CancellationToken cancellationToken)
        {
            using var resp = await SendAsync(new HttpRequestMessage(HttpMethod.Get, requestUri), HttpCompletionOption.ResponseContentRead, cancellationToken).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            return await resp.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        }

        public Task<Stream> GetStreamAsync(Uri requestUri)
            => GetStreamAsync(requestUri, CancellationToken.None);
        public async Task<Stream> GetStreamAsync(Uri requestUri, CancellationToken cancellationToken)
        {
            using var resp = await SendAsync(new HttpRequestMessage(HttpMethod.Get, requestUri), HttpCompletionOption.ResponseContentRead, cancellationToken).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            return await resp.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        }

        public Task<HttpResponseMessage> PostAsync(string requestUri, HttpContent content)
            => PostAsync(requestUri, content, CancellationToken.None);
        public Task<HttpResponseMessage> PostAsync(string requestUri, HttpContent content, CancellationToken cancellationToken)
            => SendAsync(new HttpRequestMessage(HttpMethod.Post, requestUri) { Content = content }, HttpCompletionOption.ResponseContentRead, cancellationToken);

        public Task<HttpResponseMessage> PostAsync(Uri requestUri, HttpContent content)
            => PostAsync(requestUri, content, CancellationToken.None);
        public Task<HttpResponseMessage> PostAsync(Uri requestUri, HttpContent content, CancellationToken cancellationToken)
            => SendAsync(new HttpRequestMessage(HttpMethod.Post, requestUri) { Content = content }, HttpCompletionOption.ResponseContentRead, cancellationToken);

        public Task<HttpResponseMessage> PutAsync(string requestUri, HttpContent content)
            => PutAsync(requestUri, content, CancellationToken.None);
        public Task<HttpResponseMessage> PutAsync(string requestUri, HttpContent content, CancellationToken cancellationToken)
            => SendAsync(new HttpRequestMessage(HttpMethod.Put, requestUri) { Content = content }, HttpCompletionOption.ResponseContentRead, cancellationToken);

        public Task<HttpResponseMessage> PutAsync(Uri requestUri, HttpContent content)
            => PutAsync(requestUri, content, CancellationToken.None);
        public Task<HttpResponseMessage> PutAsync(Uri requestUri, HttpContent content, CancellationToken cancellationToken)
            => SendAsync(new HttpRequestMessage(HttpMethod.Put, requestUri) { Content = content }, HttpCompletionOption.ResponseContentRead, cancellationToken);

        public Task<HttpResponseMessage> PatchAsync(string requestUri, HttpContent content)
            => PatchAsync(requestUri, content, CancellationToken.None);
        public Task<HttpResponseMessage> PatchAsync(string requestUri, HttpContent content, CancellationToken cancellationToken)
            => SendAsync(new HttpRequestMessage(HttpMethod.Patch, requestUri) { Content = content }, HttpCompletionOption.ResponseContentRead, cancellationToken);

        public Task<HttpResponseMessage> PatchAsync(Uri requestUri, HttpContent content)
            => PatchAsync(requestUri, content, CancellationToken.None);
        public Task<HttpResponseMessage> PatchAsync(Uri requestUri, HttpContent content, CancellationToken cancellationToken)
            => SendAsync(new HttpRequestMessage(HttpMethod.Patch, requestUri) { Content = content }, HttpCompletionOption.ResponseContentRead, cancellationToken);

        public Task<HttpResponseMessage> DeleteAsync(string requestUri)
            => DeleteAsync(requestUri, CancellationToken.None);
        public Task<HttpResponseMessage> DeleteAsync(string requestUri, CancellationToken cancellationToken)
            => SendAsync(new HttpRequestMessage(HttpMethod.Delete, requestUri), HttpCompletionOption.ResponseContentRead, cancellationToken);

        public Task<HttpResponseMessage> DeleteAsync(Uri requestUri)
            => DeleteAsync(requestUri, CancellationToken.None);
        public Task<HttpResponseMessage> DeleteAsync(Uri requestUri, CancellationToken cancellationToken)
            => SendAsync(new HttpRequestMessage(HttpMethod.Delete, requestUri), HttpCompletionOption.ResponseContentRead, cancellationToken);

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _pendingRequestsCts?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
