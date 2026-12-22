using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace System.Net.Http
{
    public enum HttpCompletionOption
    {
        ResponseContentRead = 0,
        ResponseHeadersRead = 1
    }

    public enum HttpVersionPolicy
    {
        RequestVersionOrLower = 0,
        RequestVersionOrHigher = 1,
        RequestVersionExact = 2
    }

    public enum HttpRequestError
    {
        Unknown = 0,
        NameResolutionError = 1,
        ConnectionError = 2,
        SecureConnectionError = 3,
        HttpProtocolError = 4,
        ExtendedConnectNotSupported = 5,
        VersionNegotiationError = 6,
        UserAuthenticationError = 7,
        ProxyTunnelError = 8,
        InvalidResponse = 9,
        ResponseEnded = 10,
        ConfigurationLimitExceeded = 11
    }

    public enum ClientCertificateOption
    {
        Manual = 0,
        Automatic = 1
    }

    public enum HttpKeepAlivePingPolicy
    {
        WithActiveRequests = 0,
        Always = 1
    }

    public readonly struct HttpRequestOptionsKey<TValue>
    {
        public string Key { get; }

        public HttpRequestOptionsKey(string key)
        {
            Key = key;
        }
    }

    public sealed class HttpRequestOptions : IDictionary<string, object>
    {
        private readonly Dictionary<string, object> _options = new Dictionary<string, object>(StringComparer.Ordinal);

        public HttpRequestOptions() { }

        public bool TryGetValue<TValue>(HttpRequestOptionsKey<TValue> key, out TValue value)
        {
            if (key.Key == null) throw new ArgumentNullException("key");
            if (_options.TryGetValue(key.Key, out object obj) && obj is TValue typed)
            {
                value = typed;
                return true;
            }
            value = default;
            return false;
        }

        public void Set<TValue>(HttpRequestOptionsKey<TValue> key, TValue value)
        {
            if (key.Key == null) throw new ArgumentNullException("key");
            _options[key.Key] = value;
        }

        public object this[string key]
        {
            get => _options[key];
            set => _options[key] = value;
        }

        public ICollection<string> Keys => _options.Keys;
        public ICollection<object> Values => _options.Values;
        public int Count => _options.Count;
        public bool IsReadOnly => false;

        public void Add(string key, object value) => _options.Add(key, value);
        public void Add(KeyValuePair<string, object> item) => _options.Add(item.Key, item.Value);
        public void Clear() => _options.Clear();
        public bool Contains(KeyValuePair<string, object> item) => _options.TryGetValue(item.Key, out object v) && Equals(v, item.Value);
        public bool ContainsKey(string key) => _options.ContainsKey(key);
        public void CopyTo(KeyValuePair<string, object>[] array, int arrayIndex) => ((ICollection<KeyValuePair<string, object>>)_options).CopyTo(array, arrayIndex);
        public IEnumerator<KeyValuePair<string, object>> GetEnumerator() => ((IEnumerable<KeyValuePair<string, object>>)_options).GetEnumerator();
        public bool Remove(string key) => _options.Remove(key);
        public bool Remove(KeyValuePair<string, object> item) => Contains(item) && _options.Remove(item.Key);
        public bool TryGetValue(string key, out object value) => _options.TryGetValue(key, out value);
    }

    public class HttpIOException : IOException
    {
        public HttpRequestError HttpRequestError { get; }

        public HttpIOException(HttpRequestError httpRequestError, string message = null, Exception innerException = null)
            : base(message ?? "An HTTP I/O error occurred.", innerException)
        {
            HttpRequestError = httpRequestError;
        }

        public override string Message => base.Message;
    }

    public sealed class HttpProtocolException : HttpIOException
    {
        public long ErrorCode { get; }

        public HttpProtocolException(long errorCode, string message, Exception innerException)
            : base(HttpRequestError.HttpProtocolError, message ?? "An HTTP protocol error occurred.", innerException)
        {
            ErrorCode = errorCode;
        }
    }

    public abstract class HttpMessageHandler : IDisposable
    {
        protected internal virtual HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            throw new NotSupportedException("Synchronous Send is not supported by this HttpMessageHandler.");
        }

        protected internal abstract Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken);

        protected virtual void Dispose(bool disposing) { }

        public void Dispose()
        {
            Dispose(true);
        }
    }

    public class HttpMessageInvoker : IDisposable
    {
        private HttpMessageHandler _handler;
        private readonly bool _disposeHandler;
        private bool _disposed;

        public HttpMessageInvoker(HttpMessageHandler handler) : this(handler, true) { }

        public HttpMessageInvoker(HttpMessageHandler handler, bool disposeHandler)
        {
            if (handler == null) throw new ArgumentNullException("handler");
            _handler = handler;
            _disposeHandler = disposeHandler;
        }

        public virtual HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (_disposed) throw new ObjectDisposedException("HttpMessageInvoker");
            if (request == null) throw new ArgumentNullException("request");
            return _handler.Send(request, cancellationToken);
        }

        public virtual Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (_disposed) throw new ObjectDisposedException("HttpMessageInvoker");
            if (request == null) throw new ArgumentNullException("request");
            return _handler.SendAsync(request, cancellationToken);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (disposing && !_disposed)
            {
                _disposed = true;
                if (_disposeHandler)
                    _handler?.Dispose();
                _handler = null;
            }
        }

        public void Dispose()
        {
            Dispose(true);
        }
    }

    public abstract class DelegatingHandler : HttpMessageHandler
    {
        private HttpMessageHandler _innerHandler;

        public HttpMessageHandler InnerHandler
        {
            get => _innerHandler;
            set
            {
                if (value == null) throw new ArgumentNullException("value");
                _innerHandler = value;
            }
        }

        protected DelegatingHandler() { }

        protected DelegatingHandler(HttpMessageHandler innerHandler)
        {
            InnerHandler = innerHandler;
        }

        protected internal override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (_innerHandler == null)
                throw new InvalidOperationException("The inner handler has not been assigned.");
            return _innerHandler.Send(request, cancellationToken);
        }

        protected internal override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (_innerHandler == null)
                throw new InvalidOperationException("The inner handler has not been assigned.");
            return _innerHandler.SendAsync(request, cancellationToken);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _innerHandler != null)
            {
                _innerHandler.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    public class ReadOnlyMemoryContent : HttpContent
    {
        private readonly ReadOnlyMemory<byte> _content;

        public ReadOnlyMemoryContent(ReadOnlyMemory<byte> content)
        {
            _content = content;
        }

        public override byte[] ReadAsByteArray()
        {
            return _content.ToArray();
        }
    }

    public class MultipartContent : HttpContent, IEnumerable<HttpContent>
    {
        protected readonly string _boundary;
        protected readonly List<HttpContent> _nestedContent = new List<HttpContent>();

        public MultipartContent() : this("mixed") { }

        public MultipartContent(string subtype) : this(subtype, Guid.NewGuid().ToString()) { }

        public MultipartContent(string subtype, string boundary)
        {
            if (string.IsNullOrWhiteSpace(subtype))
                throw new ArgumentException("Subtype cannot be empty.", "subtype");
            if (string.IsNullOrWhiteSpace(boundary))
                throw new ArgumentException("Boundary cannot be empty.", "boundary");
            _boundary = boundary;
            Headers.Add("Content-Type", "multipart/" + subtype + "; boundary=\"" + _boundary + "\"");
        }

        public HeaderEncodingSelector<HttpContent> HeaderEncodingSelector { get; set; }

        public virtual void Add(HttpContent content)
        {
            if (content == null) throw new ArgumentNullException("content");
            _nestedContent.Add(content);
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
}
