// SocketsHttpHandler.cs
#nullable enable

using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.IO;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;

namespace System.Net.Http
{
    /// <summary>
    /// HTTP message handler configured with SocketsHttpHandler-compatible options.
    /// The current transport is WinHTTP (see <see cref="HttpClientHandler"/>); all
    /// options are validated/stored and the shared subset is forwarded to the inner handler.
    /// </summary>
    public sealed class SocketsHttpHandler : HttpMessageHandler
    {
        private readonly HttpClientHandler _innerHandler = new HttpClientHandler();
        private readonly Dictionary<string, object> _properties = new Dictionary<string, object>(StringComparer.Ordinal);

        public SocketsHttpHandler()
        {
            SslOptions = new SslClientAuthenticationOptions();
        }

        public bool AllowAutoRedirect { get; set; } = true;
        public bool EnableMultipleHttp2Connections { get; set; }
        public bool EnableMultipleHttp3Connections { get; set; }
        public bool PreAuthenticate { get; set; }
        public bool UseCookies { get; set; } = true;
        public bool UseProxy { get; set; } = true;
        public int InitialHttp2MaxConcurrentStreams { get; set; }
        public int InitialHttp2StreamWindowSize { get; set; }
        public int MaxAutomaticRedirections
        {
            get => _innerHandler.MaxAutomaticRedirections;
            set => _innerHandler.MaxAutomaticRedirections = value;
        }
        public int MaxConnectionsPerServer
        {
            get => _innerHandler.MaxConnectionsPerServer;
            set => _innerHandler.MaxConnectionsPerServer = value;
        }
        private int _maxResponseDrainSize = 1024 * 1024;
        private TimeSpan _keepAlivePingDelay = TimeSpan.FromMilliseconds(-1);
        private TimeSpan _keepAlivePingTimeout = TimeSpan.FromSeconds(20);
        private HttpKeepAlivePingPolicy _keepAlivePingPolicy = HttpKeepAlivePingPolicy.WithActiveRequests;

        public int MaxResponseDrainSize
        {
            get => _maxResponseDrainSize;
            set
            {
                if (value < 0) throw new ArgumentOutOfRangeException(nameof(value));
                _maxResponseDrainSize = value;
            }
        }
        public int MaxResponseHeadersLength
        {
            get => _innerHandler.MaxResponseHeadersLength;
            set => _innerHandler.MaxResponseHeadersLength = value;
        }
        public TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromMilliseconds(-1);
        public TimeSpan Expect100ContinueTimeout { get; set; } = TimeSpan.FromSeconds(1);
        public TimeSpan KeepAlivePingDelay
        {
            get => _keepAlivePingDelay;
            set
            {
                if (value != TimeSpan.FromMilliseconds(-1) && value <= TimeSpan.Zero)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _keepAlivePingDelay = value;
            }
        }
        public TimeSpan KeepAlivePingTimeout
        {
            get => _keepAlivePingTimeout;
            set
            {
                if (value <= TimeSpan.Zero)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _keepAlivePingTimeout = value;
            }
        }
        public TimeSpan PooledConnectionIdleTimeout { get; set; } = TimeSpan.FromMinutes(1);
        public TimeSpan PooledConnectionLifetime { get; set; } = TimeSpan.FromMilliseconds(-1);
        public TimeSpan ResponseDrainTimeout { get; set; } = TimeSpan.FromSeconds(2);
        public DecompressionMethods AutomaticDecompression
        {
            get => _innerHandler.AutomaticDecompression;
            set => _innerHandler.AutomaticDecompression = value;
        }
        public CookieContainer CookieContainer
        {
            get => _innerHandler.CookieContainer;
            set => _innerHandler.CookieContainer = value;
        }
        public ICredentials? Credentials
        {
            get => _innerHandler.Credentials;
            set => _innerHandler.Credentials = value;
        }
        public ICredentials? DefaultProxyCredentials
        {
            get => _innerHandler.DefaultProxyCredentials;
            set => _innerHandler.DefaultProxyCredentials = value;
        }
        public IWebProxy? Proxy
        {
            get => _innerHandler.Proxy;
            set => _innerHandler.Proxy = value;
        }
        public HttpKeepAlivePingPolicy KeepAlivePingPolicy
        {
            get => _keepAlivePingPolicy;
            set
            {
                if (value != HttpKeepAlivePingPolicy.WithActiveRequests && value != HttpKeepAlivePingPolicy.Always)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _keepAlivePingPolicy = value;
            }
        }
        public SslClientAuthenticationOptions SslOptions { get; set; }
        public HeaderEncodingSelector<HttpRequestMessage>? RequestHeaderEncodingSelector { get; set; }
        public HeaderEncodingSelector<HttpRequestMessage>? ResponseHeaderEncodingSelector { get; set; }
        public Func<SocketsHttpConnectionContext, CancellationToken, ValueTask<Stream>>? ConnectCallback { get; set; }
        public Func<SocketsHttpConnectionEvictionContext, CancellationToken, Task<bool>>? ShouldEvictConnection { get; set; }
        public Func<SocketsHttpPlaintextStreamFilterContext, CancellationToken, ValueTask<Stream>>? PlaintextStreamFilter { get; set; }
        public IMeterFactory? MeterFactory { get; set; }
        public DistributedContextPropagator? ActivityHeadersPropagator { get; set; }
        public IDictionary<string, object> Properties => _properties;
        public bool IsSupported => true;

        private void SyncInnerHandler()
        {
            _innerHandler.AllowAutoRedirect = AllowAutoRedirect;
            _innerHandler.UseCookies = UseCookies;
            _innerHandler.UseProxy = UseProxy;
            _innerHandler.PreAuthenticate = PreAuthenticate;
            _innerHandler.MaxAutomaticRedirections = MaxAutomaticRedirections;
            _innerHandler.MaxConnectionsPerServer = MaxConnectionsPerServer;
            _innerHandler.MaxResponseHeadersLength = MaxResponseHeadersLength;
            _innerHandler.AutomaticDecompression = AutomaticDecompression;
            _innerHandler.CookieContainer = CookieContainer;
            _innerHandler.Credentials = Credentials;
            _innerHandler.DefaultProxyCredentials = DefaultProxyCredentials;
            _innerHandler.Proxy = Proxy;
            if (SslOptions != null)
            {
                _innerHandler.SslProtocols = SslOptions.EnabledSslProtocols;
                _innerHandler.CheckCertificateRevocationList =
                    SslOptions.CertificateRevocationCheckMode != X509RevocationMode.NoCheck;
                if (SslOptions.ClientCertificates != null)
                {
                    _innerHandler.ClientCertificates.Clear();
                    for (int i = 0; i < SslOptions.ClientCertificates.Count; i++)
                    {
                        if (SslOptions.ClientCertificates[i] is X509Certificate2 cert2)
                        {
                            _innerHandler.ClientCertificates.Add(cert2);
                        }
                    }
                }
                if (SslOptions.RemoteCertificateValidationCallback is RemoteCertificateValidationCallback remoteCallback)
                {
                    _innerHandler.ServerCertificateCustomValidationCallback =
                        (request, certificate, chain, errors) => remoteCallback(this, certificate, chain, errors);
                }
            }
            _innerHandler.MeterFactory = MeterFactory;
            _innerHandler.ConnectCallback = ConnectCallback;
            _innerHandler.PlaintextStreamFilter = PlaintextStreamFilter;
            _innerHandler.ShouldEvictConnection = ShouldEvictConnection;
            _innerHandler.ConnectTimeout = ConnectTimeout;
            _innerHandler.PooledConnectionIdleTimeout = PooledConnectionIdleTimeout;
            _innerHandler.PooledConnectionLifetime = PooledConnectionLifetime;
            _innerHandler.Expect100ContinueTimeout = Expect100ContinueTimeout;
            _innerHandler.ResponseDrainTimeout = ResponseDrainTimeout;
            _innerHandler.MaxResponseDrainSize = MaxResponseDrainSize;
            _innerHandler.KeepAlivePingDelay = KeepAlivePingDelay;
            _innerHandler.KeepAlivePingTimeout = KeepAlivePingTimeout;
            _innerHandler.KeepAlivePingPolicy = KeepAlivePingPolicy;
        }

        private void InjectActivityHeaders(HttpRequestMessage request)
        {
            if (request == null) return;
            DistributedContextPropagator propagator = ActivityHeadersPropagator ?? DistributedContextPropagator.Current;
            if (propagator == null) return;
            Activity? activity = Activity.Current;
            if (activity == null) return;
            propagator.Inject(activity, request.Headers, static (carrier, name, value) =>
            {
                if (value == null) return;
                if (carrier is HttpRequestHeaders headers && !headers.Contains(name))
                    headers.TryAddWithoutValidation(name, value);
            });
        }

        protected internal override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            InjectActivityHeaders(request);
            SyncInnerHandler();
            return _innerHandler.Send(request, cancellationToken);
        }

        protected internal override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            InjectActivityHeaders(request);
            SyncInnerHandler();
            return _innerHandler.SendAsync(request, cancellationToken);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _innerHandler.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
