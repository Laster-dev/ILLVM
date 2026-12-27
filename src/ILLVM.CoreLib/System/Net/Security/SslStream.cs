using System.IO;
using System.Runtime.InteropServices;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;

namespace System.Security.Authentication
{
    [Flags]
    public enum SslProtocols
    {
        None = 0,
        Ssl2 = 12,
        Ssl3 = 48,
        Tls = 192,
        Default = 240,
        Tls11 = 768,
        Tls12 = 3072,
        Tls13 = 12288
    }

    public class AuthenticationException : IOException
    {
        public AuthenticationException()
            : base("Authentication failed.")
        {
        }

        public AuthenticationException(string message)
            : base(message)
        {
        }

        public AuthenticationException(string message, Exception innerException)
            : base(message)
        {
            _ = innerException;
        }
    }

    public class InvalidCredentialException : AuthenticationException
    {
        public InvalidCredentialException()
            : base("Invalid credentials.")
        {
        }

        public InvalidCredentialException(string message)
            : base(message)
        {
        }

        public InvalidCredentialException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}

namespace System.Net.Security
{
    [Flags]
    public enum SslPolicyErrors
    {
        None = 0,
        RemoteCertificateNotAvailable = 1,
        RemoteCertificateNameMismatch = 2,
        RemoteCertificateChainErrors = 4
    }

    public delegate bool RemoteCertificateValidationCallback(
        object sender,
        X509Certificate certificate,
        X509Chain chain,
        SslPolicyErrors sslPolicyErrors);

    /// <summary>
    /// 基于 Win32 Schannel（secur32.dll）的 TLS 客户端加密流，对齐 .NET 11 System.Net.Security.SslStream。
    /// </summary>
    public class SslStream : AuthenticatedStream
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_tls_client_create")]
        private static extern long NativeClientCreate(int ignoreCertErrors);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tls_server_create")]
        private static extern long NativeServerCreate(long certContextHandle, int requireClientCert);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tls_client_create_ex")]
        private static extern long NativeClientCreateEx(int ignoreCertErrors, uint enabledSslProtocols, int checkRevocation, long[] clientCertHandles);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tls_set_alpn")]
        private static extern int NativeSetAlpn(long ctx, byte[] alpnWireList);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tls_get_alpn")]
        private static extern string NativeGetAlpn(long ctx);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tls_server_create_ex")]
        private static extern long NativeServerCreateEx(long certContextHandle, int requireClientCert, uint enabledSslProtocols, int checkRevocation);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tls_remote_cert_size")]
        private static extern int NativeRemoteCertSize(long ctx);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tls_export_remote_cert")]
        private static extern int NativeExportRemoteCert(long ctx, byte[] outDer);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tls_server_handshake_step")]
        private static extern int NativeServerHandshakeStep(
            long ctx,
            int requireClientCert,
            byte[] inBuf,
            int inOffset,
            int inCount,
            byte[] outBuf,
            out int outCount,
            out int outExtraCount);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tls_client_handshake_step")]
        private static extern int NativeHandshakeStep(
            long ctx,
            string targetHost,
            byte[] inBuf,
            int inOffset,
            int inCount,
            byte[] outBuf,
            out int outCount,
            out int outExtraCount);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tls_encrypt")]
        private static extern int NativeEncrypt(
            long ctx,
            byte[] plain,
            int offset,
            int count,
            byte[] outRecord,
            out int outCount);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tls_decrypt")]
        private static extern int NativeDecrypt(
            long ctx,
            byte[] enc,
            int offset,
            int count,
            byte[] outPlain,
            out int outCount,
            out int outConsumed);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tls_get_protocol")]
        private static extern int NativeGetProtocol(long ctx);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tls_destroy")]
        private static extern void NativeDestroy(long ctx);

        private const int HandshakeOutBufSize = 32768;
        private const int InitialEncBufSize = 32768;
        private const int MaxEncBufSize = 262144;
        private const int MaxPlaintextChunk = 16384;
        private const int WriteRecordBufSize = MaxPlaintextChunk + 2048;
        private const int PlainBufSize = 32768;

        private const int SpProtTls10Client = 0x00000080;
        private const int SpProtTls11Client = 0x00000200;
        private const int SpProtTls12Client = 0x00000800;
        private const int SpProtTls13Client = 0x00002000;

        private readonly Stream _innerStream;
        private readonly bool _leaveInnerStreamOpen;
        private readonly RemoteCertificateValidationCallback _userCertificateValidationCallback;
        private readonly LocalCertificateSelectionCallback _userCertificateSelectionCallback;
        private readonly EncryptionPolicy _encryptionPolicy;

        private long _tlsCtx;
        private int _disposed;
        private int _innerClosed;
        private bool _isAuthenticated;
        private bool _isServer;
        private bool _eofReached;
        private SslProtocols _sslProtocol;
        private string _targetHostName = string.Empty;
        private bool _checkCertRevocationStatus;
        private SslApplicationProtocol _negotiatedApplicationProtocol;
        private TlsCipherSuite _negotiatedCipherSuite = default;
        private X509Certificate2 _localCertificate;
        private X509Certificate2 _remoteCertificate = null;

        private byte[] _encBuf;
        private int _encCount;
        private byte[] _plainBuf;
        private int _plainOffset;
        private int _plainCount;
        private byte[] _writeOutBuf;

        public SslStream(Stream innerStream)
            : this(innerStream, leaveInnerStreamOpen: false, userCertificateValidationCallback: null, userCertificateSelectionCallback: null, EncryptionPolicy.RequireEncryption)
        {
        }

        public SslStream(Stream innerStream, bool leaveInnerStreamOpen)
            : this(innerStream, leaveInnerStreamOpen, userCertificateValidationCallback: null, userCertificateSelectionCallback: null, EncryptionPolicy.RequireEncryption)
        {
        }

        public SslStream(
            Stream innerStream,
            bool leaveInnerStreamOpen,
            RemoteCertificateValidationCallback userCertificateValidationCallback)
            : this(innerStream, leaveInnerStreamOpen, userCertificateValidationCallback, userCertificateSelectionCallback: null, EncryptionPolicy.RequireEncryption)
        {
        }

        public SslStream(
            Stream innerStream,
            bool leaveInnerStreamOpen,
            RemoteCertificateValidationCallback userCertificateValidationCallback,
            LocalCertificateSelectionCallback userCertificateSelectionCallback)
            : this(innerStream, leaveInnerStreamOpen, userCertificateValidationCallback, userCertificateSelectionCallback, EncryptionPolicy.RequireEncryption)
        {
        }

        public SslStream(
            Stream innerStream,
            bool leaveInnerStreamOpen,
            RemoteCertificateValidationCallback userCertificateValidationCallback,
            LocalCertificateSelectionCallback userCertificateSelectionCallback,
            EncryptionPolicy encryptionPolicy)
            : base(innerStream, leaveInnerStreamOpen)
        {
            _innerStream = innerStream;
            _leaveInnerStreamOpen = leaveInnerStreamOpen;
            _userCertificateValidationCallback = userCertificateValidationCallback;
            _userCertificateSelectionCallback = userCertificateSelectionCallback;
            _encryptionPolicy = encryptionPolicy;
            _sslProtocol = SslProtocols.None;
        }

        public new Stream InnerStream => _innerStream;

        public override bool IsAuthenticated => _isAuthenticated;

        public override bool IsEncrypted => _isAuthenticated;

        public override bool IsSigned => _isAuthenticated;

        public override bool IsMutuallyAuthenticated => false;

        public override bool IsServer => _isServer;

        public SslProtocols SslProtocol => _sslProtocol;

        public SslApplicationProtocol NegotiatedApplicationProtocol => _negotiatedApplicationProtocol;

        public TlsCipherSuite NegotiatedCipherSuite => _negotiatedCipherSuite;

        public string TargetHostName => _targetHostName;

        public bool CheckCertRevocationStatus => _checkCertRevocationStatus;

        public X509Certificate LocalCertificate => _localCertificate;

        public X509Certificate RemoteCertificate => _remoteCertificate;

        public TransportContext TransportContext => null;

        public CipherAlgorithmType CipherAlgorithm => CipherAlgorithmType.None;

        public ExchangeAlgorithmType KeyExchangeAlgorithm => ExchangeAlgorithmType.None;

        public HashAlgorithmType HashAlgorithm => HashAlgorithmType.None;

        public int CipherStrength => 0;

        public int HashStrength => 0;

        public int KeyExchangeStrength => 0;

        public override bool CanRead => _isAuthenticated && _innerStream.CanRead;

        public override bool CanWrite => _isAuthenticated && _innerStream.CanWrite;

        public override bool CanSeek => false;

        public override bool CanTimeout => _innerStream.CanTimeout;

        public override int ReadTimeout
        {
            get => _innerStream.ReadTimeout;
            set => _innerStream.ReadTimeout = value;
        }

        public override int WriteTimeout
        {
            get => _innerStream.WriteTimeout;
            set => _innerStream.WriteTimeout = value;
        }

        public override long Length => throw new NotSupportedException("SslStream does not support Length.");

        public override long Position
        {
            get => throw new NotSupportedException("SslStream does not support Position.");
            set => throw new NotSupportedException("SslStream does not support Position.");
        }

        public void AuthenticateAsClient(string targetHost)
        {
            AuthenticateAsClientCore(targetHost, null, SslProtocols.None, _userCertificateValidationCallback, null, false, null, null);
        }

        public void AuthenticateAsClient(string targetHost, X509CertificateCollection clientCertificates, bool checkCertificateRevocation)
        {
            AuthenticateAsClientCore(targetHost, clientCertificates, SslProtocols.None, _userCertificateValidationCallback, null, checkCertificateRevocation, null, null);
        }

        public void AuthenticateAsClient(string targetHost, X509CertificateCollection clientCertificates, SslProtocols enabledSslProtocols, bool checkCertificateRevocation)
        {
            AuthenticateAsClientCore(targetHost, clientCertificates, enabledSslProtocols, _userCertificateValidationCallback, null, checkCertificateRevocation, null, null);
        }

        public void AuthenticateAsClient(SslClientAuthenticationOptions sslClientAuthenticationOptions)
        {
            if (sslClientAuthenticationOptions == null) throw new ArgumentNullException(nameof(sslClientAuthenticationOptions));
            bool checkRevocation = sslClientAuthenticationOptions.CertificateRevocationCheckMode != X509RevocationMode.NoCheck;
            AuthenticateAsClientCore(
                sslClientAuthenticationOptions.TargetHost ?? string.Empty,
                sslClientAuthenticationOptions.ClientCertificates,
                sslClientAuthenticationOptions.EnabledSslProtocols,
                sslClientAuthenticationOptions.RemoteCertificateValidationCallback ?? _userCertificateValidationCallback,
                sslClientAuthenticationOptions.ApplicationProtocols,
                checkRevocation,
                sslClientAuthenticationOptions.LocalCertificateSelectionCallback ?? _userCertificateSelectionCallback,
                sslClientAuthenticationOptions.CertificateChainPolicy);
        }

        public Task AuthenticateAsClientAsync(string targetHost)
        {
            AuthenticateAsClient(targetHost);
            return Task.CompletedTask;
        }

        public Task AuthenticateAsClientAsync(string targetHost, X509CertificateCollection clientCertificates, bool checkCertificateRevocation)
        {
            AuthenticateAsClient(targetHost, clientCertificates, checkCertificateRevocation);
            return Task.CompletedTask;
        }

        public Task AuthenticateAsClientAsync(string targetHost, X509CertificateCollection clientCertificates, SslProtocols enabledSslProtocols, bool checkCertificateRevocation)
        {
            AuthenticateAsClient(targetHost, clientCertificates, enabledSslProtocols, checkCertificateRevocation);
            return Task.CompletedTask;
        }

        public Task AuthenticateAsClientAsync(
            SslClientAuthenticationOptions sslClientAuthenticationOptions,
            CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            AuthenticateAsClient(sslClientAuthenticationOptions);
            return Task.CompletedTask;
        }

        public void AuthenticateAsServer(X509Certificate2 serverCertificate)
            => AuthenticateAsServer(serverCertificate, clientCertificateRequired: false, enabledSslProtocols: SslProtocols.None, checkCertificateRevocation: false);

        public void AuthenticateAsServer(X509Certificate2 serverCertificate, bool clientCertificateRequired, bool checkCertificateRevocation)
            => AuthenticateAsServer(serverCertificate, clientCertificateRequired, SslProtocols.None, checkCertificateRevocation);

        public void AuthenticateAsServer(X509Certificate serverCertificate)
            => AuthenticateAsServer(ToX509Certificate2(serverCertificate));

        public void AuthenticateAsServer(X509Certificate serverCertificate, bool clientCertificateRequired, bool checkCertificateRevocation)
            => AuthenticateAsServer(ToX509Certificate2(serverCertificate), clientCertificateRequired, SslProtocols.None, checkCertificateRevocation);

        public void AuthenticateAsServer(X509Certificate serverCertificate, bool clientCertificateRequired, SslProtocols enabledSslProtocols, bool checkCertificateRevocation)
            => AuthenticateAsServer(ToX509Certificate2(serverCertificate), clientCertificateRequired, enabledSslProtocols, checkCertificateRevocation);

        public void AuthenticateAsServer(SslServerAuthenticationOptions sslServerAuthenticationOptions)
        {
            if (sslServerAuthenticationOptions == null) throw new ArgumentNullException(nameof(sslServerAuthenticationOptions));
            X509Certificate2 cert = sslServerAuthenticationOptions.ServerCertificateContext != null
                ? sslServerAuthenticationOptions.ServerCertificateContext.TargetCertificate
                : ToX509Certificate2(sslServerAuthenticationOptions.ServerCertificate);
            if (cert == null && sslServerAuthenticationOptions.ServerCertificateSelectionCallback != null)
            {
                cert = ToX509Certificate2(sslServerAuthenticationOptions.ServerCertificateSelectionCallback(this, string.Empty));
            }
            if (sslServerAuthenticationOptions.ApplicationProtocols != null && sslServerAuthenticationOptions.ApplicationProtocols.Count > 0)
            {
                _negotiatedApplicationProtocol = sslServerAuthenticationOptions.ApplicationProtocols[0];
            }
            AuthenticateAsServer(
                cert,
                sslServerAuthenticationOptions.ClientCertificateRequired,
                sslServerAuthenticationOptions.EnabledSslProtocols,
                sslServerAuthenticationOptions.CertificateRevocationCheckMode != X509RevocationMode.NoCheck);
        }

        public Task AuthenticateAsServerAsync(X509Certificate2 serverCertificate)
        {
            AuthenticateAsServer(serverCertificate);
            return Task.CompletedTask;
        }

        public Task AuthenticateAsServerAsync(X509Certificate serverCertificate)
        {
            AuthenticateAsServer(serverCertificate);
            return Task.CompletedTask;
        }

        public Task AuthenticateAsServerAsync(X509Certificate serverCertificate, bool clientCertificateRequired, bool checkCertificateRevocation)
        {
            AuthenticateAsServer(serverCertificate, clientCertificateRequired, checkCertificateRevocation);
            return Task.CompletedTask;
        }

        public Task AuthenticateAsServerAsync(X509Certificate serverCertificate, bool clientCertificateRequired, SslProtocols enabledSslProtocols, bool checkCertificateRevocation)
        {
            AuthenticateAsServer(serverCertificate, clientCertificateRequired, enabledSslProtocols, checkCertificateRevocation);
            return Task.CompletedTask;
        }

        public Task AuthenticateAsServerAsync(X509Certificate2 serverCertificate, bool clientCertificateRequired, bool checkCertificateRevocation)
        {
            AuthenticateAsServer(serverCertificate, clientCertificateRequired, checkCertificateRevocation);
            return Task.CompletedTask;
        }

        public Task AuthenticateAsServerAsync(X509Certificate2 serverCertificate, bool clientCertificateRequired, SslProtocols enabledSslProtocols, bool checkCertificateRevocation)
        {
            AuthenticateAsServer(serverCertificate, clientCertificateRequired, enabledSslProtocols, checkCertificateRevocation);
            return Task.CompletedTask;
        }

        public Task AuthenticateAsServerAsync(
            SslServerAuthenticationOptions sslServerAuthenticationOptions,
            CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            AuthenticateAsServer(sslServerAuthenticationOptions);
            return Task.CompletedTask;
        }

        public async Task AuthenticateAsServerAsync(
            ServerOptionsSelectionCallback optionsCallback,
            object state,
            CancellationToken cancellationToken = default)
        {
            if (optionsCallback == null) throw new ArgumentNullException(nameof(optionsCallback));
            cancellationToken.ThrowIfCancellationRequested();
            var helloInfo = new SslClientHelloInfo(string.Empty, SslProtocols.None);
            SslServerAuthenticationOptions options = await optionsCallback(this, helloInfo, state, cancellationToken);
            AuthenticateAsServer(options);
        }

        public Task NegotiateClientCertificateAsync(CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            ThrowIfDisposed();
            if (!_isAuthenticated) throw new InvalidOperationException("SslStream must be authenticated.");
            return Task.CompletedTask;
        }

        public Task ShutdownAsync()
        {
            ThrowIfDisposed();
            _eofReached = true;
            return Task.CompletedTask;
        }

        public void AuthenticateAsServer(X509Certificate2 serverCertificate, bool clientCertificateRequired, SslProtocols enabledSslProtocols, bool checkCertificateRevocation)
        {
            ThrowIfDisposed();
            if (serverCertificate == null) throw new ArgumentNullException("serverCertificate");
            if (_isAuthenticated)
                throw new InvalidOperationException("SslStream is already authenticated.");

            long ctx = NativeServerCreateEx(serverCertificate.NativeContext, clientCertificateRequired ? 1 : 0, (uint)enabledSslProtocols, checkCertificateRevocation ? 1 : 0);
            if (ctx == 0L)
                throw new AuthenticationException("Failed to initialize Schannel TLS server credentials (ensure certificate has an associated private key).");

            long prev = Interlocked.Exchange(ref _tlsCtx, ctx);
            if (prev != 0L) NativeDestroy(prev);

            try
            {
                if (_encBuf == null) _encBuf = new byte[InitialEncBufSize];
                if (_plainBuf == null) _plainBuf = new byte[PlainBufSize];
                if (_writeOutBuf == null) _writeOutBuf = new byte[WriteRecordBufSize];
                _encCount = 0;
                _plainOffset = 0;
                _plainCount = 0;
                _eofReached = false;

                byte[] handshakeOut = new byte[HandshakeOutBufSize];
                int status = 2; // need ClientHello first

                while (status != 0)
                {
                    if (status == 2 || _encCount == 0)
                    {
                        EnsureEncCapacity();
                        int read = _innerStream.Read(_encBuf, _encCount, _encBuf.Length - _encCount);
                        if (read <= 0)
                            throw new AuthenticationException("Unexpected EOF during TLS server handshake.");
                        _encCount += read;
                    }

                    status = NativeServerHandshakeStep(
                        ctx,
                        clientCertificateRequired ? 1 : 0,
                        _encBuf,
                        0,
                        _encCount,
                        handshakeOut,
                        out int outCount,
                        out int extraCount);

                    if (status < 0)
                        throw new AuthenticationException("TLS server handshake failed with status: " + status.ToString());

                    if (status == 2) continue;

                    if (outCount > 0)
                    {
                        _innerStream.Write(handshakeOut, 0, outCount);
                        _innerStream.Flush();
                    }

                    if (extraCount > 0 && extraCount <= _encCount)
                    {
                        int consumed = _encCount - extraCount;
                        ShiftLeft(_encBuf, consumed, extraCount);
                        _encCount = extraCount;
                    }
                    else
                    {
                        _encCount = 0;
                    }
                }

                _isServer = true;
                _isAuthenticated = true;
                _localCertificate = serverCertificate;
                _checkCertRevocationStatus = checkCertificateRevocation;
                _sslProtocol = MapProtocol(NativeGetProtocol(ctx));
                CaptureRemoteCertificate(ctx);
                if (enabledSslProtocols != SslProtocols.None && _sslProtocol != SslProtocols.None &&
                    (_sslProtocol & enabledSslProtocols) == 0)
                {
                    throw new AuthenticationException("The negotiated TLS protocol is not in the enabled protocol set.");
                }
            }
            catch
            {
                long cur = Interlocked.Exchange(ref _tlsCtx, 0L);
                if (cur != 0L) NativeDestroy(cur);
                throw;
            }
        }

        public void AuthenticateAsClient(string targetHost, SslProtocols enabledSslProtocols)
        {
            AuthenticateAsClientCore(targetHost, null, enabledSslProtocols, _userCertificateValidationCallback, null, false, null, null);
        }

        private void AuthenticateAsClientCore(
            string targetHost,
            X509CertificateCollection clientCertificates,
            SslProtocols enabledSslProtocols,
            RemoteCertificateValidationCallback validationCallback,
            System.Collections.Generic.List<SslApplicationProtocol> appProtocols,
            bool checkCertificateRevocation,
            LocalCertificateSelectionCallback selectionCallback,
            X509ChainPolicy chainPolicy)
        {
            ThrowIfDisposed();
            if (targetHost == null) throw new ArgumentNullException("targetHost");
            if (_isAuthenticated)
                throw new InvalidOperationException("SslStream is already authenticated.");

            bool hasCustomCallback = validationCallback != null;
            var keepAliveCerts = new System.Collections.Generic.List<X509Certificate2>();
            long[] certHandles = BuildClientCertificateHandles(
                targetHost, clientCertificates, selectionCallback, keepAliveCerts);

            long ctx = NativeClientCreateEx(
                hasCustomCallback ? 1 : 0,
                (uint)enabledSslProtocols,
                checkCertificateRevocation ? 1 : 0,
                certHandles);
            if (ctx == 0L)
                throw new AuthenticationException("Failed to initialize Schannel TLS client credentials.");

            long prev = Interlocked.Exchange(ref _tlsCtx, ctx);
            if (prev != 0L)
            {
                NativeDestroy(prev);
            }

            try
            {
                if (_encBuf == null) _encBuf = new byte[InitialEncBufSize];
                if (_plainBuf == null) _plainBuf = new byte[PlainBufSize];
                if (_writeOutBuf == null) _writeOutBuf = new byte[WriteRecordBufSize];
                _encCount = 0;
                _plainOffset = 0;
                _plainCount = 0;
                _eofReached = false;

                byte[] handshakeOut = new byte[HandshakeOutBufSize];

                if (appProtocols != null && appProtocols.Count > 0)
                {
                    using var alpnMs = new MemoryStream(32);
                    for (int i = 0; i < appProtocols.Count; i++)
                    {
                        var protoSpan = appProtocols[i].Protocol.Span;
                        if (protoSpan.Length > 0 && protoSpan.Length <= 255)
                        {
                            alpnMs.WriteByte((byte)protoSpan.Length);
                            for (int j = 0; j < protoSpan.Length; j++) alpnMs.WriteByte(protoSpan[j]);
                        }
                    }
                    byte[] wire = alpnMs.ToArray();
                    if (wire.Length > 0) NativeSetAlpn(ctx, wire);
                }

                int status = NativeHandshakeStep(
                    ctx,
                    targetHost,
                    null,
                    0,
                    0,
                    handshakeOut,
                    out int outCount,
                    out int extraCount);

                if (status < 0)
                    throw new AuthenticationException("TLS ClientHello failed with status: " + status.ToString());

                if (outCount > 0)
                {
                    _innerStream.Write(handshakeOut, 0, outCount);
                    _innerStream.Flush();
                }

                while (status != 0)
                {
                    if (status == 2 || _encCount == 0)
                    {
                        EnsureEncCapacity();
                        int read = _innerStream.Read(_encBuf, _encCount, _encBuf.Length - _encCount);
                        if (read <= 0)
                            throw new AuthenticationException("Unexpected EOF during TLS handshake.");
                        _encCount += read;
                    }

                    status = NativeHandshakeStep(
                        ctx,
                        targetHost,
                        _encBuf,
                        0,
                        _encCount,
                        handshakeOut,
                        out outCount,
                        out extraCount);

                    if (status < 0)
                        throw new AuthenticationException("TLS handshake failed with status: " + status.ToString());

                    if (status == 2)
                    {
                        continue;
                    }

                    if (outCount > 0)
                    {
                        _innerStream.Write(handshakeOut, 0, outCount);
                        _innerStream.Flush();
                    }

                    if (extraCount > 0 && extraCount <= _encCount)
                    {
                        int consumed = _encCount - extraCount;
                        ShiftLeft(_encBuf, consumed, extraCount);
                        _encCount = extraCount;
                    }
                    else
                    {
                        _encCount = 0;
                    }
                }

                CaptureRemoteCertificate(ctx);
                string negotiatedAlpn = NativeGetAlpn(ctx);
                if (!string.IsNullOrEmpty(negotiatedAlpn))
                {
                    _negotiatedApplicationProtocol = new SslApplicationProtocol(negotiatedAlpn);
                }
                int protoBits = NativeGetProtocol(ctx);
                _sslProtocol = MapProtocol(protoBits);
                _targetHostName = targetHost;
                _checkCertRevocationStatus = checkCertificateRevocation;
                if (enabledSslProtocols != SslProtocols.None && _sslProtocol != SslProtocols.None &&
                    (_sslProtocol & enabledSslProtocols) == 0)
                {
                    throw new AuthenticationException("The negotiated TLS protocol is not in the enabled protocol set.");
                }

                if (hasCustomCallback)
                {
                    X509Chain chain = null;
                    SslPolicyErrors errors = SslPolicyErrors.None;
                    if (_remoteCertificate == null)
                    {
                        errors |= SslPolicyErrors.RemoteCertificateNotAvailable;
                    }
                    else
                    {
                        chain = new X509Chain();
                        if (chainPolicy != null) chain.ChainPolicy = chainPolicy;
                        if (!chain.Build(_remoteCertificate))
                        {
                            errors |= SslPolicyErrors.RemoteCertificateChainErrors;
                        }
                        if (!CertificateMatchesHost(_remoteCertificate, targetHost))
                        {
                            errors |= SslPolicyErrors.RemoteCertificateNameMismatch;
                        }
                    }
                    bool accepted;
                    try
                    {
                        accepted = validationCallback(this, _remoteCertificate, chain, errors);
                    }
                    finally
                    {
                        chain?.Dispose();
                    }
                    if (!accepted)
                        throw new AuthenticationException("The remote certificate is invalid according to the validation procedure.");
                }

                if (appProtocols != null && appProtocols.Count > 0)
                {
                    _negotiatedApplicationProtocol = appProtocols[0];
                }
                _isAuthenticated = true;
            }
            catch
            {
                long failedCtx = Interlocked.Exchange(ref _tlsCtx, 0L);
                if (failedCtx != 0L)
                {
                    NativeDestroy(failedCtx);
                }
                _isAuthenticated = false;
                _sslProtocol = SslProtocols.None;
                throw;
            }
            finally
            {
                keepAliveCerts.Clear();
            }
        }

        private long[] BuildClientCertificateHandles(
            string targetHost,
            X509CertificateCollection clientCertificates,
            LocalCertificateSelectionCallback selectionCallback,
            System.Collections.Generic.List<X509Certificate2> keepAlive)
        {
            var selected = new System.Collections.Generic.List<X509Certificate2>();
            if (selectionCallback != null)
            {
                X509CertificateCollection candidates = clientCertificates ?? new X509CertificateCollection();
                X509Certificate chosen = selectionCallback(this, targetHost, candidates, _remoteCertificate, Array.Empty<string>());
                if (chosen != null)
                {
                    X509Certificate2 chosen2 = chosen as X509Certificate2 ?? new X509Certificate2(chosen);
                    keepAlive.Add(chosen2);
                    selected.Add(chosen2);
                }
            }
            if (selected.Count == 0 && clientCertificates != null)
            {
                for (int i = 0; i < clientCertificates.Count; i++)
                {
                    X509Certificate c = clientCertificates[i];
                    if (c == null) continue;
                    X509Certificate2 c2 = c as X509Certificate2 ?? new X509Certificate2(c);
                    if (!(c is X509Certificate2)) keepAlive.Add(c2);
                    selected.Add(c2);
                }
            }
            if (selected.Count == 0) return Array.Empty<long>();
            long[] handles = new long[selected.Count];
            for (int i = 0; i < selected.Count; i++)
            {
                handles[i] = selected[i].NativeContext;
            }
            return handles;
        }

        private void CaptureRemoteCertificate(long ctx)
        {
            _remoteCertificate = null;
            int size = NativeRemoteCertSize(ctx);
            if (size <= 0) return;
            byte[] der = new byte[size];
            int written = NativeExportRemoteCert(ctx, der);
            if (written <= 0) return;
            byte[] exact = written == size ? der : CopyPrefix(der, written);
            try
            {
                _remoteCertificate = new X509Certificate2(exact);
            }
            catch
            {
                _remoteCertificate = null;
            }
        }

        private static byte[] CopyPrefix(byte[] src, int length)
        {
            byte[] dst = new byte[length];
            for (int i = 0; i < length; i++) dst[i] = src[i];
            return dst;
        }

        private static bool CertificateMatchesHost(X509Certificate2 cert, string host)
        {
            if (cert == null || string.IsNullOrEmpty(host)) return false;
            string subject = cert.Subject ?? string.Empty;
            string cn = ExtractCommonName(subject);
            if (string.IsNullOrEmpty(cn)) return true;
            return HostNameMatches(host, cn);
        }

        private static string ExtractCommonName(string subject)
        {
            int idx = subject.IndexOf("CN=", StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return string.Empty;
            int start = idx + 3;
            int end = start;
            while (end < subject.Length && subject[end] != ',' && subject[end] != ';') end++;
            string value = subject.Substring(start, end - start).Trim();
            if (value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"')
                value = value.Substring(1, value.Length - 2);
            return value;
        }

        private static bool HostNameMatches(string host, string pattern)
        {
            if (string.Equals(host, pattern, StringComparison.OrdinalIgnoreCase)) return true;
            if (pattern.StartsWith("*.", StringComparison.Ordinal))
            {
                string suffix = pattern.Substring(1);
                if (host.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    int dot = host.IndexOf('.');
                    return dot > 0 && dot == host.Length - suffix.Length;
                }
            }
            return false;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            ThrowIfDisposed();
            ValidateBufferArgs(buffer, offset, count);
            if (!_isAuthenticated)
                throw new InvalidOperationException("SslStream must be authenticated before reading.");
            if (count == 0) return 0;

            if (_plainCount > 0)
            {
                return DrainPlainBuffer(buffer, offset, count);
            }

            if (_eofReached) return 0;

            long ctx = Volatile.Read(ref _tlsCtx);
            if (ctx == 0L)
                throw new ObjectDisposedException("SslStream");

            while (true)
            {
                if (_encCount > 0)
                {
                    int res = NativeDecrypt(
                        ctx,
                        _encBuf,
                        0,
                        _encCount,
                        _plainBuf,
                        out int plainLen,
                        out int consumed);

                    if (res == 0)
                    {
                        if (consumed > 0 && consumed < _encCount)
                        {
                            int rem = _encCount - consumed;
                            ShiftLeft(_encBuf, consumed, rem);
                            _encCount = rem;
                        }
                        else if (consumed >= _encCount)
                        {
                            _encCount = 0;
                        }

                        if (plainLen > 0)
                        {
                            _plainOffset = 0;
                            _plainCount = plainLen;
                            return DrainPlainBuffer(buffer, offset, count);
                        }

                        // 例如 TLS 1.3 NewSessionTicket（消耗了密文记录但明文为 0 字节），继续循环
                        continue;
                    }

                    if (res == 2)
                    {
                        _encCount = 0;
                        _eofReached = true;
                        return 0;
                    }

                    if (res < 0)
                    {
                        throw new IOException("TLS decryption failed with status: " + res.ToString());
                    }
                    // res == 1: 记录不完整，需从底层流继续读取
                }

                EnsureEncCapacity();
                int read = _innerStream.Read(_encBuf, _encCount, _encBuf.Length - _encCount);
                if (read <= 0)
                {
                    _eofReached = true;
                    return 0;
                }
                _encCount += read;
            }
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            ThrowIfDisposed();
            ValidateBufferArgs(buffer, offset, count);
            if (!_isAuthenticated)
                throw new InvalidOperationException("SslStream must be authenticated before writing.");
            if (count == 0) return;

            long ctx = Volatile.Read(ref _tlsCtx);
            if (ctx == 0L)
                throw new ObjectDisposedException("SslStream");

            int written = 0;
            while (written < count)
            {
                int chunk = count - written;
                if (chunk > MaxPlaintextChunk) chunk = MaxPlaintextChunk;

                int res = NativeEncrypt(ctx, buffer, offset + written, chunk, _writeOutBuf, out int recordLen);
                if (res != 0)
                    throw new IOException("TLS encryption failed with status: " + res.ToString());

                if (recordLen > 0)
                {
                    _innerStream.Write(_writeOutBuf, 0, recordLen);
                }
                written += chunk;
            }
        }

        public override int ReadByte()
        {
            byte[] one = new byte[1];
            int n = Read(one, 0, 1);
            return n == 0 ? -1 : one[0];
        }

        public override int Read(Span<byte> buffer)
        {
            if (buffer.Length == 0) return 0;
            byte[] tmp = new byte[buffer.Length];
            int n = Read(tmp, 0, tmp.Length);
            for (int i = 0; i < n; i++) buffer[i] = tmp[i];
            return n;
        }

        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            ValidateBufferArgs(buffer, offset, count);
            if (!_isAuthenticated)
                throw new InvalidOperationException("SslStream must be authenticated before reading.");
            if (cancellationToken.IsCancellationRequested)
                throw new OperationCanceledException(cancellationToken);
            if (count == 0) return 0;

            if (_plainCount > 0)
                return DrainPlainBuffer(buffer, offset, count);

            if (_eofReached) return 0;

            long ctx = Volatile.Read(ref _tlsCtx);
            if (ctx == 0L)
                throw new ObjectDisposedException("SslStream");

            while (true)
            {
                if (_encCount > 0)
                {
                    int res = NativeDecrypt(
                        ctx,
                        _encBuf,
                        0,
                        _encCount,
                        _plainBuf,
                        out int plainLen,
                        out int consumed);

                    if (res == 0)
                    {
                        if (consumed > 0 && consumed < _encCount)
                        {
                            int rem = _encCount - consumed;
                            ShiftLeft(_encBuf, consumed, rem);
                            _encCount = rem;
                        }
                        else if (consumed >= _encCount)
                        {
                            _encCount = 0;
                        }

                        if (plainLen > 0)
                        {
                            _plainOffset = 0;
                            _plainCount = plainLen;
                            return DrainPlainBuffer(buffer, offset, count);
                        }
                        continue;
                    }

                    if (res == 2)
                    {
                        _encCount = 0;
                        _eofReached = true;
                        return 0;
                    }

                    if (res < 0)
                        throw new IOException("TLS decryption failed with status: " + res.ToString());
                }

                EnsureEncCapacity();
                int read = await _innerStream.ReadAsync(_encBuf, _encCount, _encBuf.Length - _encCount, cancellationToken).ConfigureAwait(false);
                if (read <= 0)
                {
                    _eofReached = true;
                    return 0;
                }
                _encCount += read;
            }
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<int>(cancellationToken);
            if (System.Runtime.InteropServices.MemoryMarshal.TryGetArray((ReadOnlyMemory<byte>)buffer, out ArraySegment<byte> seg))
                return new ValueTask<int>(ReadAsync(seg.Array, seg.Offset, seg.Count, cancellationToken));
            return ReadMemoryAsyncCore(buffer, cancellationToken);
        }

        private async ValueTask<int> ReadMemoryAsyncCore(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (buffer.Length == 0) return 0;
            byte[] rented = System.Buffers.ArrayPool<byte>.Shared.Rent(buffer.Length);
            try
            {
                int n = await ReadAsync(rented, 0, buffer.Length, cancellationToken).ConfigureAwait(false);
                if (n > 0) new ReadOnlySpan<byte>(rented, 0, n).CopyTo(buffer.Span);
                return n;
            }
            finally
            {
                System.Buffers.ArrayPool<byte>.Shared.Return(rented);
            }
        }

        public void Write(byte[] buffer)
        {
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));
            Write(buffer, 0, buffer.Length);
        }

        public override void WriteByte(byte value)
        {
            byte[] one = new byte[1];
            one[0] = value;
            Write(one, 0, 1);
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            if (buffer.Length == 0) return;
            byte[] tmp = buffer.ToArray();
            Write(tmp, 0, tmp.Length);
        }

        public override async Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            ValidateBufferArgs(buffer, offset, count);
            if (!_isAuthenticated)
                throw new InvalidOperationException("SslStream must be authenticated before writing.");
            if (cancellationToken.IsCancellationRequested)
                throw new OperationCanceledException(cancellationToken);
            if (count == 0) return;

            long ctx = Volatile.Read(ref _tlsCtx);
            if (ctx == 0L)
                throw new ObjectDisposedException("SslStream");

            int written = 0;
            while (written < count)
            {
                int chunk = count - written;
                if (chunk > MaxPlaintextChunk) chunk = MaxPlaintextChunk;

                int res = NativeEncrypt(ctx, buffer, offset + written, chunk, _writeOutBuf, out int recordLen);
                if (res != 0)
                    throw new IOException("TLS encryption failed with status: " + res.ToString());

                if (recordLen > 0)
                {
                    await _innerStream.WriteAsync(_writeOutBuf, 0, recordLen, cancellationToken).ConfigureAwait(false);
                }
                written += chunk;
            }
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled(cancellationToken);
            if (System.Runtime.InteropServices.MemoryMarshal.TryGetArray(buffer, out ArraySegment<byte> seg))
                return new ValueTask(WriteAsync(seg.Array, seg.Offset, seg.Count, cancellationToken));
            return WriteMemoryAsyncCore(buffer, cancellationToken);
        }

        private async ValueTask WriteMemoryAsyncCore(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            if (buffer.Length == 0) return;
            byte[] rented = System.Buffers.ArrayPool<byte>.Shared.Rent(buffer.Length);
            try
            {
                buffer.Span.CopyTo(rented);
                await WriteAsync(rented, 0, buffer.Length, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                System.Buffers.ArrayPool<byte>.Shared.Return(rented);
            }
        }

        public override void Flush()
        {
            ThrowIfDisposed();
            _innerStream.Flush();
        }

        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            Flush();
            return Task.CompletedTask;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException("SslStream does not support seeking.");
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException("SslStream does not support SetLength.");
        }

        protected override void Dispose(bool disposing)
        {
            Interlocked.Exchange(ref _disposed, 1);
            _isAuthenticated = false;
            _sslProtocol = SslProtocols.None;

            long ctx = Interlocked.Exchange(ref _tlsCtx, 0L);
            if (ctx != 0L)
            {
                NativeDestroy(ctx);
            }

            if (disposing && !_leaveInnerStreamOpen && Interlocked.Exchange(ref _innerClosed, 1) == 0)
            {
                _innerStream.Dispose();
            }
            base.Dispose(disposing);
        }

        public override ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }

        private void ThrowIfDisposed()
        {
            if (Volatile.Read(ref _disposed) != 0)
                throw new ObjectDisposedException("SslStream");
        }

        private int DrainPlainBuffer(byte[] dst, int dstOffset, int count)
        {
            int toCopy = _plainCount < count ? _plainCount : count;
            for (int i = 0; i < toCopy; i++)
            {
                dst[dstOffset + i] = _plainBuf[_plainOffset + i];
            }
            _plainOffset += toCopy;
            _plainCount -= toCopy;
            if (_plainCount == 0)
            {
                _plainOffset = 0;
            }
            return toCopy;
        }

        private void EnsureEncCapacity()
        {
            if (_encCount < _encBuf.Length) return;
            if (_encBuf.Length >= MaxEncBufSize)
                throw new IOException("TLS record exceeds maximum buffer size.");

            int newSize = _encBuf.Length * 2;
            if (newSize > MaxEncBufSize) newSize = MaxEncBufSize;
            byte[] grown = new byte[newSize];
            for (int i = 0; i < _encCount; i++)
            {
                grown[i] = _encBuf[i];
            }
            _encBuf = grown;
        }

        private static void ShiftLeft(byte[] buf, int srcOffset, int length)
        {
            if (srcOffset <= 0 || length <= 0) return;
            for (int i = 0; i < length; i++)
            {
                buf[i] = buf[srcOffset + i];
            }
        }

        private static void ValidateBufferArgs(byte[] buffer, int offset, int count)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (offset < 0) throw new ArgumentOutOfRangeException("offset");
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            if (offset > buffer.Length || count > buffer.Length - offset)
                throw new ArgumentException("Offset and length were out of bounds for the array.");
        }

        private static X509Certificate2 ToX509Certificate2(X509Certificate serverCertificate)
        {
            if (serverCertificate == null) return null;
            if (serverCertificate is X509Certificate2 already) return already;
            return new X509Certificate2(serverCertificate);
        }

        private static SslProtocols MapProtocol(int spProtBits)
        {
            if ((spProtBits & (SpProtTls13Client | 0x00001000)) != 0) return SslProtocols.Tls13;
            if ((spProtBits & (SpProtTls12Client | 0x00000400)) != 0) return SslProtocols.Tls12;
            if ((spProtBits & (SpProtTls11Client | 0x00000100)) != 0) return SslProtocols.Tls11;
            if ((spProtBits & (SpProtTls10Client | 0x00000040)) != 0) return SslProtocols.Tls;
            return SslProtocols.None;
        }
    }
}
