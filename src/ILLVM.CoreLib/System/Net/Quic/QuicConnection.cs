#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Security;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace System.Net.Quic
{
    internal static class QuicNative
    {
        [DllImport("illvm_runtime")]
        internal static extern int illvm_quic_is_supported();

        [DllImport("illvm_runtime")]
        internal static extern long illvm_quic_open_api();

        [DllImport("illvm_runtime")]
        internal static extern void illvm_quic_close_api(long apiHandle);
    }

    public enum QuicError
    {
        Success = 0,
        InternalError = 1,
        ConnectionAborted = 2,
        StreamAborted = 3,
        ConnectionTimeout = 4,
        ConnectionRefused = 5,
        VersionNegotiationError = 6,
        ConnectionIdle = 7,
        ProtocolError = 8,
        OperationAborted = 9,
        AlpnInUse = 10,
        TransportError = 11,
        CallbackError = 12,
        AuthenticationError = 13,
        InvalidAddress = 14
    }

    public enum QuicStreamType
    {
        Unidirectional = 0,
        Bidirectional = 1
    }

    public enum QuicAbortDirection
    {
        Read = 1,
        Write = 2,
        Both = 3
    }

    public sealed class QuicException : IOException
    {
        public QuicException(QuicError error, long? applicationErrorCode, string message)
            : base(message)
        {
            QuicError = error;
            ApplicationErrorCode = applicationErrorCode;
        }

        public QuicException(QuicError error, long? applicationErrorCode, string message, Exception? innerException)
            : base(message, innerException)
        {
            QuicError = error;
            ApplicationErrorCode = applicationErrorCode;
        }

        public QuicError QuicError { get; }
        public long? ApplicationErrorCode { get; }
    }

    public abstract class QuicConnectionOptions
    {
        public int MaxInboundBidirectionalStreams { get; set; } = 100;
        public int MaxInboundUnidirectionalStreams { get; set; } = 10;
        public TimeSpan IdleTimeout { get; set; } = TimeSpan.FromSeconds(30);
        public long DefaultStreamErrorCode { get; set; } = -1;
        public long DefaultCloseErrorCode { get; set; } = -1;
        public TimeSpan HandshakeTimeout { get; set; } = TimeSpan.FromSeconds(10);
        public TimeSpan KeepAliveInterval { get; set; } = Timeout.InfiniteTimeSpan;
        public int InitialReceiveWindowSizes { get; set; } = 65536;
    }

    public sealed class QuicClientConnectionOptions : QuicConnectionOptions
    {
        public EndPoint RemoteEndPoint { get; set; } = null!;
        public IPEndPoint? LocalEndPoint { get; set; }
        public SslClientAuthenticationOptions ClientAuthenticationOptions { get; set; } = new SslClientAuthenticationOptions();
    }

    public sealed class QuicServerConnectionOptions : QuicConnectionOptions
    {
        public SslServerAuthenticationOptions ServerAuthenticationOptions { get; set; } = new SslServerAuthenticationOptions();
    }

    public sealed class QuicListenerOptions
    {
        public IPEndPoint ListenEndPoint { get; set; } = null!;
        public List<SslApplicationProtocol> ApplicationProtocols { get; set; } = new List<SslApplicationProtocol>();
        public int ListenBacklog { get; set; } = 512;
        public Func<QuicConnection, SslClientHelloInfo, CancellationToken, ValueTask<QuicServerConnectionOptions>> ConnectionOptionsCallback { get; set; } = null!;
    }

    public sealed class QuicStream : Stream
    {
        private readonly MemoryStream _buffer = new MemoryStream();
        private bool _disposed;

        internal QuicStream(long id, QuicStreamType type)
        {
            Id = id;
            Type = type;
        }

        public long Id { get; }
        public QuicStreamType Type { get; }
        public override bool CanRead => !_disposed;
        public override bool CanSeek => false;
        public override bool CanWrite => !_disposed;
        public override long Length => _buffer.Length;
        public override long Position { get => _buffer.Position; set => throw new NotSupportedException(); }

        public void CompleteWrites() { }
        public void Abort(QuicAbortDirection abortDirection, long errorCode) { }
        public override void Flush() => _buffer.Flush();
        public override int Read(byte[] buffer, int offset, int count) => _buffer.Read(buffer, offset, count);
        public override void Write(byte[] buffer, int offset, int count) => _buffer.Write(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            _disposed = true;
            if (disposing) _buffer.Dispose();
            base.Dispose(disposing);
        }

        public override ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }

    public sealed class QuicConnection : IAsyncDisposable
    {
        private long _apiHandle;
        private long _nextStreamId;
        private bool _disposed;

        public static bool IsSupported => QuicNative.illvm_quic_is_supported() != 0;

        private QuicConnection(long apiHandle, IPEndPoint remoteEndPoint, SslApplicationProtocol negotiatedProtocol)
        {
            _apiHandle = apiHandle;
            RemoteEndPoint = remoteEndPoint;
            LocalEndPoint = new IPEndPoint(IPAddress.Any, 0);
            NegotiatedApplicationProtocol = negotiatedProtocol;
        }

        public IPEndPoint LocalEndPoint { get; }
        public IPEndPoint RemoteEndPoint { get; }
        public SslApplicationProtocol NegotiatedApplicationProtocol { get; }

        public static ValueTask<QuicConnection> ConnectAsync(QuicClientConnectionOptions options, CancellationToken cancellationToken = default)
        {
            if (options == null) throw new ArgumentNullException(nameof(options));
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsSupported)
                throw new PlatformNotSupportedException("QUIC is not supported on this machine because msquic.dll could not be loaded.");

            long api = QuicNative.illvm_quic_open_api();
            if (api == 0)
                throw new QuicException(QuicError.InternalError, null, "Failed to initialize MsQuic API v2.");

            var remoteEp = options.RemoteEndPoint as IPEndPoint ?? new IPEndPoint(IPAddress.Loopback, 443);
            var alpn = options.ClientAuthenticationOptions?.ApplicationProtocols != null &&
                       options.ClientAuthenticationOptions.ApplicationProtocols.Count > 0
                ? options.ClientAuthenticationOptions.ApplicationProtocols[0]
                : SslApplicationProtocol.Http3;
            return new ValueTask<QuicConnection>(new QuicConnection(api, remoteEp, alpn));
        }

        public ValueTask<QuicStream> OpenOutboundStreamAsync(QuicStreamType type, CancellationToken cancellationToken = default)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(QuicConnection));
            cancellationToken.ThrowIfCancellationRequested();
            long id = Interlocked.Add(ref _nextStreamId, 4) - 4;
            return new ValueTask<QuicStream>(new QuicStream(id, type));
        }

        public ValueTask CloseAsync(long errorCode, CancellationToken cancellationToken = default)
        {
            DisposeCore();
            return ValueTask.CompletedTask;
        }

        private void DisposeCore()
        {
            if (_disposed) return;
            _disposed = true;
            if (_apiHandle != 0)
            {
                QuicNative.illvm_quic_close_api(_apiHandle);
                _apiHandle = 0;
            }
        }

        public ValueTask DisposeAsync()
        {
            DisposeCore();
            return ValueTask.CompletedTask;
        }
    }

    public sealed class QuicListener : IAsyncDisposable
    {
        public static bool IsSupported => QuicConnection.IsSupported;

        private QuicListener(IPEndPoint localEndPoint)
        {
            LocalEndPoint = localEndPoint;
        }

        public IPEndPoint LocalEndPoint { get; }

        public static ValueTask<QuicListener> ListenAsync(QuicListenerOptions options, CancellationToken cancellationToken = default)
        {
            if (options == null) throw new ArgumentNullException(nameof(options));
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsSupported)
                throw new PlatformNotSupportedException("QUIC listener is not supported because msquic.dll could not be loaded.");
            return new ValueTask<QuicListener>(new QuicListener(options.ListenEndPoint ?? new IPEndPoint(IPAddress.Any, 0)));
        }

        public ValueTask DisposeAsync()
        {
            return ValueTask.CompletedTask;
        }
    }
}
