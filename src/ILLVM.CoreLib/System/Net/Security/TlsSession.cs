using System.Collections.Generic;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Authentication;
using System.Security.Authentication.ExtendedProtection;
using System.Security.Cryptography.X509Certificates;
using System.Threading;

namespace System.Net.Security
{
    public enum TlsOperationStatus
    {
        Complete = 0,
        DestinationTooSmall = 1,
        NeedMoreData = 2,
        Closed = 3,
        CertificateRequested = 4,
        NeedsCertificateValidation = 5,
        NeedsTlsContext = 6
    }

    public sealed class TlsContext : IDisposable
    {
        internal bool IsServer { get; }
        internal string TargetHost { get; }
        internal SslProtocols EnabledProtocols { get; }
        internal X509Certificate2 ServerCertificate { get; }
        internal bool ClientCertificateRequired { get; }
        internal bool IgnoreCertErrors { get; }
        internal SslApplicationProtocol SelectedApplicationProtocol { get; }

        private int _disposed;

        private TlsContext(
            bool isServer,
            string targetHost,
            SslProtocols enabledProtocols,
            X509Certificate2 serverCertificate,
            bool clientCertificateRequired,
            bool ignoreCertErrors,
            List<SslApplicationProtocol> appProtocols)
        {
            IsServer = isServer;
            TargetHost = targetHost;
            EnabledProtocols = enabledProtocols;
            ServerCertificate = serverCertificate;
            ClientCertificateRequired = clientCertificateRequired;
            IgnoreCertErrors = ignoreCertErrors;
            if (appProtocols != null && appProtocols.Count > 0)
            {
                SelectedApplicationProtocol = appProtocols[0];
            }
        }

        public static TlsContext CreateClient(SslClientAuthenticationOptions options)
        {
            if (options == null) throw new ArgumentNullException(nameof(options));
            return new TlsContext(
                isServer: false,
                targetHost: options.TargetHost,
                enabledProtocols: options.EnabledSslProtocols,
                serverCertificate: null,
                clientCertificateRequired: false,
                ignoreCertErrors: options.RemoteCertificateValidationCallback != null,
                appProtocols: options.ApplicationProtocols);
        }

        public static TlsContext CreateServer(SslServerAuthenticationOptions options)
        {
            if (options == null) throw new ArgumentNullException(nameof(options));
            X509Certificate2 cert = options.ServerCertificateContext != null
                ? options.ServerCertificateContext.TargetCertificate
                : (options.ServerCertificate is X509Certificate2 already ? already : new X509Certificate2(options.ServerCertificate));
            if (cert == null)
                throw new ArgumentException("ServerCertificate or ServerCertificateContext must be provided.", nameof(options));

            return new TlsContext(
                isServer: true,
                targetHost: null,
                enabledProtocols: options.EnabledSslProtocols,
                serverCertificate: cert,
                clientCertificateRequired: options.ClientCertificateRequired,
                ignoreCertErrors: options.RemoteCertificateValidationCallback != null,
                appProtocols: options.ApplicationProtocols);
        }

        internal bool IsDisposed => Volatile.Read(ref _disposed) != 0;

        public void Dispose()
        {
            Interlocked.Exchange(ref _disposed, 1);
        }
    }

    public abstract class TlsSession : IDisposable
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_tls_client_create")]
        internal static extern long NativeClientCreate(int ignoreCertErrors);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tls_server_create")]
        internal static extern long NativeServerCreate(long certContextHandle, int requireClientCert);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tls_client_handshake_step")]
        internal static extern int NativeClientHandshakeStep(
            long ctx, string targetHost, byte[] inBuf, int inOffset, int inCount,
            byte[] outBuf, out int outCount, out int outExtraCount);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tls_server_handshake_step")]
        internal static extern int NativeServerHandshakeStep(
            long ctx, int requireClientCert, byte[] inBuf, int inOffset, int inCount,
            byte[] outBuf, out int outCount, out int outExtraCount);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tls_encrypt")]
        internal static extern int NativeEncrypt(
            long ctx, byte[] plain, int offset, int count, byte[] outRecord, out int outCount);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tls_decrypt")]
        internal static extern int NativeDecrypt(
            long ctx, byte[] enc, int offset, int count, byte[] outPlain, out int outCount, out int outConsumed);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tls_get_protocol")]
        internal static extern int NativeGetProtocol(long ctx);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tls_destroy")]
        internal static extern void NativeDestroy(long ctx);

        internal TlsContext _context;
        internal long _tlsCtx;
        internal int _disposed;
        internal bool _handshakeComplete;
        internal bool _clientHelloSent;
        internal SslProtocols _negotiatedProtocol;
        internal TlsCipherSuite _negotiatedCipherSuite = default;
        internal SslApplicationProtocol _negotiatedAppProtocol;
        internal X509Certificate2 _localCertificate;
        internal SslClientHelloInfo? _clientHelloInfo = null;
        internal byte[] _pendingOut = Array.Empty<byte>();
        internal int _pendingOutOffset;
        internal int _pendingOutCount;

        public SslApplicationProtocol NegotiatedApplicationProtocol => _negotiatedAppProtocol;
        public TlsCipherSuite NegotiatedCipherSuite => _negotiatedCipherSuite;
        public SslClientHelloInfo? ClientHelloInfo => _clientHelloInfo;
        public SslProtocols NegotiatedProtocol => _negotiatedProtocol;
        public X509Certificate2 LocalCertificate => _localCertificate;
        public bool HasPendingOutput => _pendingOutCount > 0;
        public bool IsHandshakeComplete => _handshakeComplete;
        public string TargetHostName { get; set; }

        public void SetContext(TlsContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            _context = context;
            if (context.TargetHost != null) TargetHostName = context.TargetHost;
            if (context.ServerCertificate != null) _localCertificate = context.ServerCertificate;

            long native = context.IsServer
                ? NativeServerCreate(context.ServerCertificate.NativeContext, context.ClientCertificateRequired ? 1 : 0)
                : NativeClientCreate(context.IgnoreCertErrors ? 1 : 0);

            if (native == 0L)
                throw new AuthenticationException("Failed to create native TLS session context.");

            long prev = Interlocked.Exchange(ref _tlsCtx, native);
            if (prev != 0L) NativeDestroy(prev);
        }

        public void SetClientCertificateContext(SslStreamCertificateContext certificateContext)
        {
            _localCertificate = certificateContext?.TargetCertificate;
        }

        public void SetRemoteCertificateValidationResult(SslPolicyErrors validationResult)
        {
            if (validationResult != SslPolicyErrors.None)
                throw new AuthenticationException("Remote certificate validation failed: " + validationResult.ToString());
        }

        public SslPolicyErrors AcceptWithDefaultValidation() => SslPolicyErrors.None;

        public IReadOnlyList<string> GetAcceptableIssuers() => Array.Empty<string>();

        public X509Certificate2 GetRemoteCertificate() => null;

        public virtual X509Certificate2Collection GetRemoteCertificates()
        {
            var collection = new X509Certificate2Collection();
            X509Certificate2 remote = GetRemoteCertificate();
            if (remote != null)
            {
                collection.Add(remote);
            }
            return collection;
        }

        public virtual ChannelBinding GetChannelBinding(ChannelBindingKind kind)
        {
            _ = kind;
            return null;
        }

        public int GetClientHelloLength() => 0;

        public bool TryGetClientHelloBytes(Span<byte> destination, out int bytesWritten)
        {
            bytesWritten = 0;
            return false;
        }

        protected void EnsureContextInitialized()
        {
            if (Volatile.Read(ref _disposed) != 0) throw new ObjectDisposedException(nameof(TlsSession));
        }

        internal static SslProtocols MapProtocolBits(int spProtBits)
        {
            if ((spProtBits & 0x00002000) != 0) return SslProtocols.Tls13;
            if ((spProtBits & 0x00000800) != 0) return SslProtocols.Tls12;
            if ((spProtBits & 0x00000200) != 0) return SslProtocols.Tls11;
            if ((spProtBits & 0x00000080) != 0) return SslProtocols.Tls;
            return SslProtocols.None;
        }

        public virtual void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                long cur = Interlocked.Exchange(ref _tlsCtx, 0L);
                if (cur != 0L) NativeDestroy(cur);
            }
        }
    }

    public sealed class TlsBufferSession : TlsSession
    {
        public TlsBufferSession()
        {
        }

        public TlsOperationStatus DrainPendingOutput(Span<byte> destination, out int bytesWritten)
        {
            EnsureContextInitialized();
            if (_pendingOutCount == 0)
            {
                bytesWritten = 0;
                return TlsOperationStatus.Complete;
            }

            int toCopy = _pendingOutCount < destination.Length ? _pendingOutCount : destination.Length;
            for (int i = 0; i < toCopy; i++)
            {
                destination[i] = _pendingOut[_pendingOutOffset + i];
            }
            _pendingOutOffset += toCopy;
            _pendingOutCount -= toCopy;
            if (_pendingOutCount == 0) _pendingOutOffset = 0;
            bytesWritten = toCopy;
            return _pendingOutCount > 0 ? TlsOperationStatus.DestinationTooSmall : TlsOperationStatus.Complete;
        }

        public TlsOperationStatus Handshake(
            ReadOnlySpan<byte> input,
            Span<byte> output,
            out int bytesConsumed,
            out int bytesWritten)
        {
            EnsureContextInitialized();
            bytesConsumed = 0;
            bytesWritten = 0;
            if (_context == null || _tlsCtx == 0L)
                return TlsOperationStatus.NeedsTlsContext;
            if (_handshakeComplete)
                return TlsOperationStatus.Complete;

            byte[] inArr = input.Length > 0 ? input.ToArray() : Array.Empty<byte>();
            byte[] outArr = new byte[32768];
            int status;
            int outCount;
            int extraCount;

            if (_context.IsServer)
            {
                if (inArr.Length == 0) return TlsOperationStatus.NeedMoreData;
                status = NativeServerHandshakeStep(
                    _tlsCtx, _context.ClientCertificateRequired ? 1 : 0,
                    inArr, 0, inArr.Length, outArr, out outCount, out extraCount);
            }
            else
            {
                if (!_clientHelloSent && inArr.Length == 0)
                {
                    status = NativeClientHandshakeStep(
                        _tlsCtx, TargetHostName ?? string.Empty,
                        null, 0, 0, outArr, out outCount, out extraCount);
                    _clientHelloSent = true;
                }
                else
                {
                    status = NativeClientHandshakeStep(
                        _tlsCtx, TargetHostName ?? string.Empty,
                        inArr, 0, inArr.Length, outArr, out outCount, out extraCount);
                }
            }

            if (status < 0)
                throw new AuthenticationException("TLS handshake failed with status: " + status.ToString());

            bytesConsumed = inArr.Length - (extraCount > 0 && extraCount <= inArr.Length ? extraCount : 0);

            if (outCount > 0)
            {
                int copy = outCount < output.Length ? outCount : output.Length;
                for (int i = 0; i < copy; i++) output[i] = outArr[i];
                bytesWritten = copy;
                if (copy < outCount)
                {
                    int rem = outCount - copy;
                    _pendingOut = new byte[rem];
                    for (int i = 0; i < rem; i++) _pendingOut[i] = outArr[copy + i];
                    _pendingOutOffset = 0;
                    _pendingOutCount = rem;
                    return TlsOperationStatus.DestinationTooSmall;
                }
            }

            if (status == 0)
            {
                _handshakeComplete = true;
                _negotiatedProtocol = MapProtocolBits(NativeGetProtocol(_tlsCtx));
                _negotiatedAppProtocol = _context.SelectedApplicationProtocol;
                return TlsOperationStatus.Complete;
            }

            return TlsOperationStatus.NeedMoreData;
        }

        public TlsOperationStatus Read(
            ReadOnlySpan<byte> input,
            Span<byte> output,
            out int bytesConsumed,
            out int bytesWritten)
        {
            EnsureContextInitialized();
            bytesConsumed = 0;
            bytesWritten = 0;
            if (_tlsCtx == 0L) return TlsOperationStatus.NeedsTlsContext;
            if (input.Length == 0) return TlsOperationStatus.NeedMoreData;

            byte[] inArr = input.ToArray();
            byte[] outArr = new byte[32768];
            int res = NativeDecrypt(_tlsCtx, inArr, 0, inArr.Length, outArr, out int plainLen, out int consumed);
            if (res == 2) return TlsOperationStatus.Closed;
            if (res == 1) return TlsOperationStatus.NeedMoreData;
            if (res < 0) throw new System.IO.IOException("TLS decryption failed with status: " + res.ToString());

            bytesConsumed = consumed;
            if (plainLen > output.Length) return TlsOperationStatus.DestinationTooSmall;
            for (int i = 0; i < plainLen; i++) output[i] = outArr[i];
            bytesWritten = plainLen;
            return TlsOperationStatus.Complete;
        }

        public TlsOperationStatus Write(
            ReadOnlySpan<byte> input,
            Span<byte> output,
            out int bytesConsumed,
            out int bytesWritten)
        {
            EnsureContextInitialized();
            bytesConsumed = 0;
            bytesWritten = 0;
            if (_tlsCtx == 0L) return TlsOperationStatus.NeedsTlsContext;

            int chunk = input.Length > 16384 ? 16384 : input.Length;
            byte[] inArr = input.Slice(0, chunk).ToArray();
            byte[] outArr = new byte[chunk + 2048];
            int res = NativeEncrypt(_tlsCtx, inArr, 0, chunk, outArr, out int recordLen);
            if (res != 0) throw new System.IO.IOException("TLS encryption failed with status: " + res.ToString());

            if (recordLen > output.Length) return TlsOperationStatus.DestinationTooSmall;
            for (int i = 0; i < recordLen; i++) output[i] = outArr[i];
            bytesConsumed = chunk;
            bytesWritten = recordLen;
            return TlsOperationStatus.Complete;
        }

        public TlsOperationStatus RequestClientCertificate(Span<byte> output, out int bytesWritten)
        {
            _ = output;
            EnsureContextInitialized();
            bytesWritten = 0;
            return TlsOperationStatus.Complete;
        }

        public TlsOperationStatus Shutdown(Span<byte> output, out int bytesWritten)
        {
            _ = output;
            EnsureContextInitialized();
            bytesWritten = 0;
            return TlsOperationStatus.Closed;
        }
    }

    public sealed class TlsSocketSession : TlsSession
    {
        private readonly SafeSocketHandle _socket;
        private readonly TlsBufferSession _buffer = new TlsBufferSession();
        private readonly byte[] _recvBuf = new byte[32768];
        private int _recvCount;

        public TlsSocketSession(SafeSocketHandle socket)
        {
            if (socket == null) throw new ArgumentNullException(nameof(socket));
            _socket = socket;
        }

        public SafeSocketHandle Socket => _socket;

        public TlsOperationStatus Handshake()
        {
            EnsureContextInitialized();
            if (_context == null || _tlsCtx == 0L) return TlsOperationStatus.NeedsTlsContext;
            if (_handshakeComplete) return TlsOperationStatus.Complete;

            long fd = (long)_socket.DangerousGetHandle();
            byte[] outBuf = new byte[32768];

            if (!_context.IsServer && !_clientHelloSent)
            {
                int status = NativeClientHandshakeStep(
                    _tlsCtx, TargetHostName ?? string.Empty, null, 0, 0, outBuf, out int initOutLen, out _);
                _clientHelloSent = true;
                if (status < 0) throw new AuthenticationException("TLS ClientHello failed.");
                if (initOutLen > 0) RuntimeHelpers.TcpSendBytes(fd, outBuf, 0, initOutLen);
            }

            while (true)
            {
                int n = RuntimeHelpers.TcpRecvBytes(fd, _recvBuf, _recvCount, _recvBuf.Length - _recvCount);
                if (n <= 0) throw new AuthenticationException("Unexpected EOF during TLS socket handshake.");
                _recvCount += n;

                int outLen;
                int extra;
                int status = _context.IsServer
                    ? NativeServerHandshakeStep(_tlsCtx, _context.ClientCertificateRequired ? 1 : 0, _recvBuf, 0, _recvCount, outBuf, out outLen, out extra)
                    : NativeClientHandshakeStep(_tlsCtx, TargetHostName ?? string.Empty, _recvBuf, 0, _recvCount, outBuf, out outLen, out extra);

                if (status < 0) throw new AuthenticationException("TLS handshake failed with status: " + status.ToString());
                if (status == 2) continue;

                if (outLen > 0) RuntimeHelpers.TcpSendBytes(fd, outBuf, 0, outLen);

                if (extra > 0 && extra <= _recvCount)
                {
                    int consumed = _recvCount - extra;
                    for (int i = 0; i < extra; i++) _recvBuf[i] = _recvBuf[consumed + i];
                    _recvCount = extra;
                }
                else
                {
                    _recvCount = 0;
                }

                if (status == 0)
                {
                    _handshakeComplete = true;
                    _negotiatedProtocol = MapProtocolBits(NativeGetProtocol(_tlsCtx));
                    return TlsOperationStatus.Complete;
                }
            }
        }

        public TlsOperationStatus Read(Span<byte> buffer, out int bytesRead)
        {
            EnsureContextInitialized();
            bytesRead = 0;
            if (_tlsCtx == 0L) return TlsOperationStatus.NeedsTlsContext;

            long fd = (long)_socket.DangerousGetHandle();
            byte[] plain = new byte[32768];
            while (true)
            {
                if (_recvCount > 0)
                {
                    int res = NativeDecrypt(_tlsCtx, _recvBuf, 0, _recvCount, plain, out int plainLen, out int consumed);
                    if (res == 0)
                    {
                        if (consumed > 0 && consumed < _recvCount)
                        {
                            int rem = _recvCount - consumed;
                            for (int i = 0; i < rem; i++) _recvBuf[i] = _recvBuf[consumed + i];
                            _recvCount = rem;
                        }
                        else if (consumed >= _recvCount)
                        {
                            _recvCount = 0;
                        }

                        if (plainLen > 0)
                        {
                            int copy = plainLen < buffer.Length ? plainLen : buffer.Length;
                            for (int i = 0; i < copy; i++) buffer[i] = plain[i];
                            bytesRead = copy;
                            return TlsOperationStatus.Complete;
                        }
                        continue;
                    }
                    if (res == 2) return TlsOperationStatus.Closed;
                    if (res < 0) throw new System.IO.IOException("TLS decryption failed.");
                }

                int n = RuntimeHelpers.TcpRecvBytes(fd, _recvBuf, _recvCount, _recvBuf.Length - _recvCount);
                if (n <= 0) return TlsOperationStatus.Closed;
                _recvCount += n;
            }
        }

        public TlsOperationStatus Write(ReadOnlySpan<byte> buffer, out int bytesWritten)
        {
            EnsureContextInitialized();
            bytesWritten = 0;
            if (_tlsCtx == 0L) return TlsOperationStatus.NeedsTlsContext;

            long fd = (long)_socket.DangerousGetHandle();
            int total = 0;
            byte[] outBuf = new byte[16384 + 2048];
            while (total < buffer.Length)
            {
                int chunk = buffer.Length - total;
                if (chunk > 16384) chunk = 16384;
                byte[] inArr = buffer.Slice(total, chunk).ToArray();
                int res = NativeEncrypt(_tlsCtx, inArr, 0, chunk, outBuf, out int recLen);
                if (res != 0) throw new System.IO.IOException("TLS encryption failed.");
                if (recLen > 0) RuntimeHelpers.TcpSendBytes(fd, outBuf, 0, recLen);
                total += chunk;
            }
            bytesWritten = total;
            return TlsOperationStatus.Complete;
        }

        public TlsOperationStatus RequestClientCertificate()
        {
            EnsureContextInitialized();
            return TlsOperationStatus.Complete;
        }

        public TlsOperationStatus Shutdown()
        {
            EnsureContextInitialized();
            return TlsOperationStatus.Closed;
        }
    }
}
