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

        [DllImport("illvm_runtime")]
        internal static extern long illvm_quic_connect(string host, int port, string alpn, int ignoreCertErrors, int timeoutMs);

        [DllImport("illvm_runtime")]
        internal static extern void illvm_quic_close_conn(long hConn, long errorCode);

        [DllImport("illvm_runtime")]
        internal static extern long illvm_quic_stream_open(long hConn, int isUnidirectional);

        [DllImport("illvm_runtime")]
        internal static extern int illvm_quic_stream_send(long hStream, byte[] data, int offset, int count, int fin);

        [DllImport("illvm_runtime")]
        internal static extern int illvm_quic_stream_recv(long hStream, byte[] buffer, int offset, int count);

        [DllImport("illvm_runtime")]
        internal static extern void illvm_quic_stream_close(long hStream);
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
        private long _nativeStream;
        private bool _disposed;

        internal QuicStream(long id, QuicStreamType type, long nativeStream)
        {
            Id = id;
            Type = type;
            _nativeStream = nativeStream;
        }

        public long Id { get; }
        public QuicStreamType Type { get; }
        public override bool CanRead => !_disposed && Type == QuicStreamType.Bidirectional;
        public override bool CanSeek => false;
        public override bool CanWrite => !_disposed;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public void CompleteWrites()
        {
            if (!_disposed && _nativeStream != 0)
                QuicNative.illvm_quic_stream_send(_nativeStream, Array.Empty<byte>(), 0, 0, fin: 1);
        }

        public void Abort(QuicAbortDirection abortDirection, long errorCode) => Dispose();
        public override void Flush() { }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(QuicStream));
            if (_nativeStream == 0) return 0;
            return QuicNative.illvm_quic_stream_recv(_nativeStream, buffer, offset, count);
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(QuicStream));
            if (_nativeStream == 0) return;
            if (QuicNative.illvm_quic_stream_send(_nativeStream, buffer, offset, count, fin: 0) < 0)
                throw new QuicException(QuicError.StreamAborted, null, "QUIC stream send failed.");
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                _disposed = true;
                if (_nativeStream != 0)
                {
                    QuicNative.illvm_quic_stream_close(_nativeStream);
                    _nativeStream = 0;
                }
            }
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
        private long _nativeConn;
        private long _nextStreamId;
        private bool _disposed;

        public static bool IsSupported => QuicNative.illvm_quic_is_supported() != 0;

        private QuicConnection(long nativeConn, IPEndPoint remoteEndPoint, SslApplicationProtocol negotiatedProtocol)
        {
            _nativeConn = nativeConn;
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

            var remoteEp = options.RemoteEndPoint as IPEndPoint ?? new IPEndPoint(IPAddress.Loopback, 443);
            string host = !string.IsNullOrEmpty(options.ClientAuthenticationOptions?.TargetHost)
                ? options.ClientAuthenticationOptions!.TargetHost!
                : remoteEp.Address.ToString();
            var alpn = options.ClientAuthenticationOptions?.ApplicationProtocols != null &&
                       options.ClientAuthenticationOptions.ApplicationProtocols.Count > 0
                ? options.ClientAuthenticationOptions.ApplicationProtocols[0]
                : SslApplicationProtocol.Http3;
            string alpnStr = System.Text.Encoding.ASCII.GetString(alpn.Protocol.ToArray());
            int timeoutMs = options.HandshakeTimeout > TimeSpan.Zero ? (int)options.HandshakeTimeout.TotalMilliseconds : 10000;

            long hConn = QuicNative.illvm_quic_connect(host, remoteEp.Port, alpnStr, ignoreCertErrors: 0, timeoutMs);
            if (hConn == 0)
                throw new QuicException(QuicError.ConnectionRefused, null, $"QUIC connection to {host}:{remoteEp.Port} failed.");

            return new ValueTask<QuicConnection>(new QuicConnection(hConn, remoteEp, alpn));
        }

        public ValueTask<QuicStream> OpenOutboundStreamAsync(QuicStreamType type, CancellationToken cancellationToken = default)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(QuicConnection));
            cancellationToken.ThrowIfCancellationRequested();
            long hStream = QuicNative.illvm_quic_stream_open(_nativeConn, type == QuicStreamType.Unidirectional ? 1 : 0);
            if (hStream == 0)
                throw new QuicException(QuicError.StreamAborted, null, "Failed to open outbound QUIC stream.");
            long id = Interlocked.Add(ref _nextStreamId, 4) - 4;
            return new ValueTask<QuicStream>(new QuicStream(id, type, hStream));
        }

        public ValueTask CloseAsync(long errorCode, CancellationToken cancellationToken = default)
        {
            DisposeCore(errorCode);
            return ValueTask.CompletedTask;
        }

        private void DisposeCore(long errorCode = 0)
        {
            if (_disposed) return;
            _disposed = true;
            if (_nativeConn != 0)
            {
                QuicNative.illvm_quic_close_conn(_nativeConn, errorCode);
                _nativeConn = 0;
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
