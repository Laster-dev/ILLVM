// HttpExtraTypes.cs
#nullable enable

using System.IO;
using System.IO.Compression;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace System.Net.Http
{
    public delegate Encoding? HeaderEncodingSelector<in TContext>(string headerName, TContext context);

    public abstract class MessageProcessingHandler : DelegatingHandler
    {
        protected MessageProcessingHandler()
        {
        }

        protected MessageProcessingHandler(HttpMessageHandler innerHandler)
            : base(innerHandler)
        {
        }

        protected abstract HttpRequestMessage ProcessRequest(
            HttpRequestMessage request,
            CancellationToken cancellationToken);

        protected abstract HttpResponseMessage ProcessResponse(
            HttpResponseMessage response,
            CancellationToken cancellationToken);

        protected internal override HttpResponseMessage Send(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);

            HttpRequestMessage processedRequest = ProcessRequest(request, cancellationToken);
            Task<HttpResponseMessage> sendTask = base.SendAsync(processedRequest, cancellationToken);
            HttpResponseMessage response = sendTask.GetAwaiter().GetResult();
            return ProcessResponse(response, cancellationToken);
        }

        protected internal override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);

            HttpRequestMessage processedRequest = ProcessRequest(request, cancellationToken);
            HttpResponseMessage response = await base.SendAsync(processedRequest, cancellationToken).ConfigureAwait(false);
            return ProcessResponse(response, cancellationToken);
        }
    }

    public sealed class SocketsHttpConnectionContext
    {
        public SocketsHttpConnectionContext(
            DnsEndPoint dnsEndPoint,
            HttpRequestMessage initialRequestMessage,
            long connectionId)
        {
            DnsEndPoint = dnsEndPoint ?? throw new ArgumentNullException(nameof(dnsEndPoint));
            InitialRequestMessage = initialRequestMessage ?? throw new ArgumentNullException(nameof(initialRequestMessage));
            ConnectionId = connectionId;
        }

        public DnsEndPoint DnsEndPoint { get; }

        public HttpRequestMessage InitialRequestMessage { get; }

        public long ConnectionId { get; }
    }

    public sealed class SocketsHttpConnectionEvictionContext
    {
        public SocketsHttpConnectionEvictionContext(
            DnsEndPoint dnsEndPoint,
            IPEndPoint? remoteEndPoint,
            Version negotiatedHttpVersion,
            long connectionId,
            TimeSpan idleTime)
        {
            DnsEndPoint = dnsEndPoint ?? throw new ArgumentNullException(nameof(dnsEndPoint));
            RemoteEndPoint = remoteEndPoint;
            NegotiatedHttpVersion = negotiatedHttpVersion ?? throw new ArgumentNullException(nameof(negotiatedHttpVersion));
            ConnectionId = connectionId;
            IdleTime = idleTime;
        }

        public DnsEndPoint DnsEndPoint { get; }

        public IPEndPoint? RemoteEndPoint { get; }

        public Version NegotiatedHttpVersion { get; }

        public long ConnectionId { get; }

        public TimeSpan IdleTime { get; }

        public TimeSpan Age => IdleTime;

        public Version HttpVersion => NegotiatedHttpVersion;
    }

    public sealed class SocketsHttpPlaintextStreamFilterContext
    {
        public SocketsHttpPlaintextStreamFilterContext(
            Stream plaintextStream,
            HttpRequestMessage initialRequestMessage,
            Version negotiatedHttpVersion,
            long connectionId)
        {
            PlaintextStream = plaintextStream ?? throw new ArgumentNullException(nameof(plaintextStream));
            InitialRequestMessage = initialRequestMessage ?? throw new ArgumentNullException(nameof(initialRequestMessage));
            NegotiatedHttpVersion = negotiatedHttpVersion ?? throw new ArgumentNullException(nameof(negotiatedHttpVersion));
            ConnectionId = connectionId;
        }

        public Stream PlaintextStream { get; }

        public HttpRequestMessage InitialRequestMessage { get; }

        public Version NegotiatedHttpVersion { get; }

        public long ConnectionId { get; }
    }

    public sealed class BrotliCompressedContent : HttpContent
    {
        private readonly HttpContent _innerContent;
        private readonly CompressionLevel _compressionLevel;

        public BrotliCompressedContent(HttpContent content, CompressionLevel compressionLevel)
        {
            _innerContent = content ?? throw new ArgumentNullException(nameof(content));
            _compressionLevel = compressionLevel;
            Headers.ContentEncoding.Add("br");
        }

        public BrotliCompressedContent(HttpContent content, BrotliCompressionOptions compressionOptions)
        {
            _innerContent = content ?? throw new ArgumentNullException(nameof(content));
            if (compressionOptions is null) throw new ArgumentNullException(nameof(compressionOptions));
            _compressionLevel = CompressionLevel.Optimal;
            Headers.ContentEncoding.Add("br");
        }

        public override byte[] ReadAsByteArray()
        {
            byte[] raw = _innerContent.ReadAsByteArray();
            using MemoryStream ms = new MemoryStream();
            using (DeflateStream brotliFallback = new DeflateStream(ms, _compressionLevel, leaveOpen: true))
            {
                brotliFallback.Write(raw, 0, raw.Length);
            }
            return ms.ToArray();
        }
    }

    public sealed class GZipCompressedContent : HttpContent
    {
        private readonly HttpContent _innerContent;
        private readonly CompressionLevel _compressionLevel;

        public GZipCompressedContent(HttpContent content, CompressionLevel compressionLevel)
        {
            _innerContent = content ?? throw new ArgumentNullException(nameof(content));
            _compressionLevel = compressionLevel;
            Headers.ContentEncoding.Add("gzip");
        }

        public GZipCompressedContent(HttpContent content, ZLibCompressionOptions compressionOptions)
        {
            _innerContent = content ?? throw new ArgumentNullException(nameof(content));
            ArgumentNullException.ThrowIfNull(compressionOptions);
            _compressionLevel = compressionOptions.CompressionLevel >= 0
                ? (CompressionLevel)compressionOptions.CompressionLevel
                : CompressionLevel.Optimal;
            Headers.ContentEncoding.Add("gzip");
        }

        public override byte[] ReadAsByteArray()
        {
            byte[] raw = _innerContent.ReadAsByteArray();
            using MemoryStream ms = new MemoryStream();
            using (GZipStream gzip = new GZipStream(ms, _compressionLevel, leaveOpen: true))
            {
                gzip.Write(raw, 0, raw.Length);
            }
            return ms.ToArray();
        }
    }

    public sealed class ZstandardCompressedContent : HttpContent
    {
        private readonly HttpContent _innerContent;
        private readonly CompressionLevel _compressionLevel;

        public ZstandardCompressedContent(HttpContent content, CompressionLevel compressionLevel = CompressionLevel.Optimal)
        {
            _innerContent = content ?? throw new ArgumentNullException(nameof(content));
            _compressionLevel = compressionLevel;
            Headers.ContentEncoding.Add("zstd");
        }

        public ZstandardCompressedContent(HttpContent content, ZstandardCompressionOptions compressionOptions)
        {
            _innerContent = content ?? throw new ArgumentNullException(nameof(content));
            if (compressionOptions is null) throw new ArgumentNullException(nameof(compressionOptions));
            _compressionLevel = CompressionLevel.Optimal;
            Headers.ContentEncoding.Add("zstd");
        }

        public override byte[] ReadAsByteArray()
        {
            byte[] raw = _innerContent.ReadAsByteArray();
            using MemoryStream ms = new MemoryStream();
            using (ZLibStream zstdFallback = new ZLibStream(ms, _compressionLevel, leaveOpen: true))
            {
                zstdFallback.Write(raw, 0, raw.Length);
            }
            return ms.ToArray();
        }
    }
}
