using System.IO;
using System.Runtime.InteropServices;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Threading;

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
        X509Certificate2 certificate,
        object chain,
        SslPolicyErrors sslPolicyErrors);

    /// <summary>
    /// 基于 Win32 Schannel（secur32.dll）的 TLS 客户端加密流，对齐 .NET 11 System.Net.Security.SslStream。
    /// </summary>
    public class SslStream : Stream
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_tls_client_create")]
        private static extern long NativeClientCreate(int ignoreCertErrors);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tls_server_create")]
        private static extern long NativeServerCreate(long certContextHandle, int requireClientCert);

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

        private long _tlsCtx;
        private int _disposed;
        private int _innerClosed;
        private bool _isAuthenticated;
        private bool _isServer;
        private bool _eofReached;
        private SslProtocols _sslProtocol;

        private byte[] _encBuf;
        private int _encCount;
        private byte[] _plainBuf;
        private int _plainOffset;
        private int _plainCount;
        private byte[] _writeOutBuf;

        public SslStream(
            Stream innerStream,
            bool leaveInnerStreamOpen = false,
            RemoteCertificateValidationCallback userCertificateValidationCallback = null)
        {
            if (innerStream == null) throw new ArgumentNullException("innerStream");
            _innerStream = innerStream;
            _leaveInnerStreamOpen = leaveInnerStreamOpen;
            _userCertificateValidationCallback = userCertificateValidationCallback;
            _sslProtocol = SslProtocols.None;
        }

        public Stream InnerStream => _innerStream;

        public bool IsAuthenticated => _isAuthenticated;

        public bool IsEncrypted => _isAuthenticated;

        public bool IsSigned => _isAuthenticated;

        public bool IsMutuallyAuthenticated => false;

        public bool IsServer => _isServer;

        public SslProtocols SslProtocol => _sslProtocol;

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
            AuthenticateAsClient(targetHost, SslProtocols.None);
        }

        public void AuthenticateAsServer(X509Certificate2 serverCertificate)
            => AuthenticateAsServer(serverCertificate, clientCertificateRequired: false, enabledSslProtocols: SslProtocols.None, checkCertificateRevocation: false);

        public void AuthenticateAsServer(X509Certificate2 serverCertificate, bool clientCertificateRequired, SslProtocols enabledSslProtocols, bool checkCertificateRevocation)
        {
            ThrowIfDisposed();
            if (serverCertificate == null) throw new ArgumentNullException("serverCertificate");
            if (_isAuthenticated)
                throw new InvalidOperationException("SslStream is already authenticated.");

            long ctx = NativeServerCreate(serverCertificate.NativeContext, clientCertificateRequired ? 1 : 0);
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
                _sslProtocol = MapProtocol(NativeGetProtocol(ctx));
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
            ThrowIfDisposed();
            if (targetHost == null) throw new ArgumentNullException("targetHost");
            if (_isAuthenticated)
                throw new InvalidOperationException("SslStream is already authenticated.");

            bool hasCustomCallback = _userCertificateValidationCallback != null;
            long ctx = NativeClientCreate(hasCustomCallback ? 1 : 0);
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

                // Step 1: 生成 ClientHello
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

                // Step 2: 驱动剩余握手步骤直到完成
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
                        // 数据不完整，保留 _encBuf 中已有字节继续读取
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

                if (hasCustomCallback)
                {
                    if (!_userCertificateValidationCallback(this, null, null, SslPolicyErrors.None))
                        throw new AuthenticationException("The remote certificate is invalid according to the validation procedure.");
                }

                int protoBits = NativeGetProtocol(ctx);
                _sslProtocol = MapProtocol(protoBits);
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

        public override void Flush()
        {
            ThrowIfDisposed();
            _innerStream.Flush();
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException("SslStream does not support seeking.");
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException("SslStream does not support SetLength.");
        }

        public override void Dispose()
        {
            Interlocked.Exchange(ref _disposed, 1);
            _isAuthenticated = false;
            _sslProtocol = SslProtocols.None;

            long ctx = Interlocked.Exchange(ref _tlsCtx, 0L);
            if (ctx != 0L)
            {
                NativeDestroy(ctx);
            }

            if (!_leaveInnerStreamOpen && Interlocked.Exchange(ref _innerClosed, 1) == 0)
            {
                _innerStream.Dispose();
            }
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

        private static SslProtocols MapProtocol(int spProtBits)
        {
            if ((spProtBits & SpProtTls13Client) != 0) return SslProtocols.Tls13;
            if ((spProtBits & SpProtTls12Client) != 0) return SslProtocols.Tls12;
            if ((spProtBits & SpProtTls11Client) != 0) return SslProtocols.Tls11;
            if ((spProtBits & SpProtTls10Client) != 0) return SslProtocols.Tls;
            return SslProtocols.None;
        }
    }
}
