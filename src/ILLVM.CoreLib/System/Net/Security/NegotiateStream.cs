// NegotiateStream.cs
#nullable enable

using System.Buffers;
using System.IO;
using System.Net;
using System.Security.Authentication;
using System.Security.Authentication.ExtendedProtection;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;

namespace System.Net.Security
{
    /// <summary>
    /// Authenticated stream built on <see cref="NegotiateAuthentication"/> using Windows SSPI.
    /// Handshake messages use the MS-NNS 5-byte header; protected data records use a
    /// 4-byte little-endian length prefix.
    /// </summary>
    public class NegotiateStream : AuthenticatedStream
    {
        private const int FrameHeaderSize = 4;
        private const int HandshakeHeaderSize = 5;
        private const byte HandshakeDone = 0x14;
        private const byte HandshakeError = 0x15;
        private const byte HandshakeProgress = 0x16;

        private bool _isServer;
        private NegotiateAuthentication? _auth;
        private bool _isDisposed;
        private bool _eof;
        private byte[]? _plainBuf;
        private int _plainOffset;
        private int _plainCount;

        public NegotiateStream(Stream innerStream)
            : this(innerStream, leaveInnerStreamOpen: false)
        {
        }

        public NegotiateStream(Stream innerStream, bool leaveInnerStreamOpen)
            : base(innerStream, leaveInnerStreamOpen)
        {
        }

        public virtual TokenImpersonationLevel ImpersonationLevel => _auth?.ImpersonationLevel ?? TokenImpersonationLevel.None;

        public virtual IIdentity RemoteIdentity => _auth?.RemoteIdentity!;

        public override bool IsAuthenticated => _auth?.IsAuthenticated ?? false;

        public override bool IsEncrypted => _auth?.IsEncrypted ?? false;

        public override bool IsSigned => _auth?.IsSigned ?? false;

        public override bool IsMutuallyAuthenticated => _auth?.IsMutuallyAuthenticated ?? false;

        public override bool IsServer => _isServer;

        public override bool CanRead => IsAuthenticated && InnerStream.CanRead;

        public override bool CanWrite => IsAuthenticated && InnerStream.CanWrite;

        public override bool CanSeek => false;

        public override bool CanTimeout => InnerStream.CanTimeout;

        public override int ReadTimeout
        {
            get => InnerStream.ReadTimeout;
            set => InnerStream.ReadTimeout = value;
        }

        public override int WriteTimeout
        {
            get => InnerStream.WriteTimeout;
            set => InnerStream.WriteTimeout = value;
        }

        public override long Length => throw new NotSupportedException("NegotiateStream does not support Length.");

        public override long Position
        {
            get => throw new NotSupportedException("NegotiateStream does not support Position.");
            set => throw new NotSupportedException("NegotiateStream does not support Position.");
        }

        public virtual void AuthenticateAsClient()
        {
            AuthenticateAsClient(credential: null, binding: null, targetName: string.Empty,
                requiredProtectionLevel: ProtectionLevel.EncryptAndSign,
                allowedImpersonationLevel: TokenImpersonationLevel.Identification);
        }

        public virtual void AuthenticateAsClient(NetworkCredential? credential, string targetName)
        {
            AuthenticateAsClient(credential, binding: null, targetName,
                requiredProtectionLevel: ProtectionLevel.EncryptAndSign,
                allowedImpersonationLevel: TokenImpersonationLevel.Identification);
        }

        public virtual void AuthenticateAsClient(NetworkCredential? credential, string targetName, ProtectionLevel requiredProtectionLevel, TokenImpersonationLevel allowedImpersonationLevel)
        {
            AuthenticateAsClient(credential, binding: null, targetName, requiredProtectionLevel, allowedImpersonationLevel);
        }

        public virtual void AuthenticateAsClient(NetworkCredential? credential, ChannelBinding? binding, string targetName)
        {
            AuthenticateAsClient(credential, binding, targetName,
                requiredProtectionLevel: ProtectionLevel.EncryptAndSign,
                allowedImpersonationLevel: TokenImpersonationLevel.Identification);
        }

        public virtual void AuthenticateAsClient(NetworkCredential? credential, ChannelBinding? binding, string targetName, ProtectionLevel requiredProtectionLevel, TokenImpersonationLevel allowedImpersonationLevel)
        {
            ThrowIfDisposed();
            _isServer = false;
            if (IsAuthenticated) throw new InvalidOperationException("The stream is already authenticated.");

            var options = new NegotiateAuthenticationClientOptions
            {
                Package = "Negotiate",
                Credential = credential,
                TargetName = targetName,
                Binding = binding,
                RequiredProtectionLevel = requiredProtectionLevel,
                RequireMutualAuthentication = false,
                AllowedImpersonationLevel = allowedImpersonationLevel,
            };

            _auth = new NegotiateAuthentication(options);
            RunHandshake(isServer: false);
        }

        public virtual void AuthenticateAsServer()
        {
            AuthenticateAsServer(credential: null, policy: null,
                requiredProtectionLevel: ProtectionLevel.EncryptAndSign,
                requiredImpersonationLevel: TokenImpersonationLevel.Identification);
        }

        public virtual void AuthenticateAsServer(ExtendedProtectionPolicy? policy)
        {
            AuthenticateAsServer(credential: null, policy: policy,
                requiredProtectionLevel: ProtectionLevel.EncryptAndSign,
                requiredImpersonationLevel: TokenImpersonationLevel.Identification);
        }

        public virtual void AuthenticateAsServer(NetworkCredential? credential, ProtectionLevel requiredProtectionLevel, TokenImpersonationLevel requiredImpersonationLevel)
        {
            AuthenticateAsServer(credential, policy: null, requiredProtectionLevel, requiredImpersonationLevel);
        }

        public virtual void AuthenticateAsServer(NetworkCredential? credential, ExtendedProtectionPolicy? policy, ProtectionLevel requiredProtectionLevel, TokenImpersonationLevel requiredImpersonationLevel)
        {
            ThrowIfDisposed();
            _isServer = true;
            if (IsAuthenticated) throw new InvalidOperationException("The stream is already authenticated.");

            var options = new NegotiateAuthenticationServerOptions
            {
                Package = "Negotiate",
                Credential = credential,
                Policy = policy,
                Binding = policy?.CustomChannelBinding,
                RequiredProtectionLevel = requiredProtectionLevel,
                RequiredImpersonationLevel = requiredImpersonationLevel,
            };

            _auth = new NegotiateAuthentication(options);
            RunHandshake(isServer: true);
        }

        public virtual Task AuthenticateAsClientAsync()
        {
            AuthenticateAsClient();
            return Task.CompletedTask;
        }

        public virtual Task AuthenticateAsClientAsync(NetworkCredential? credential, string targetName)
        {
            AuthenticateAsClient(credential, targetName);
            return Task.CompletedTask;
        }

        public virtual Task AuthenticateAsClientAsync(NetworkCredential? credential, string targetName, ProtectionLevel requiredProtectionLevel, TokenImpersonationLevel allowedImpersonationLevel)
        {
            AuthenticateAsClient(credential, targetName, requiredProtectionLevel, allowedImpersonationLevel);
            return Task.CompletedTask;
        }

        public virtual Task AuthenticateAsClientAsync(NetworkCredential? credential, ChannelBinding? binding, string targetName)
        {
            AuthenticateAsClient(credential, binding, targetName);
            return Task.CompletedTask;
        }

        public virtual Task AuthenticateAsClientAsync(NetworkCredential? credential, ChannelBinding? binding, string targetName, ProtectionLevel requiredProtectionLevel, TokenImpersonationLevel allowedImpersonationLevel)
        {
            AuthenticateAsClient(credential, binding, targetName, requiredProtectionLevel, allowedImpersonationLevel);
            return Task.CompletedTask;
        }

        public virtual Task AuthenticateAsServerAsync()
        {
            AuthenticateAsServer();
            return Task.CompletedTask;
        }

        public virtual Task AuthenticateAsServerAsync(ExtendedProtectionPolicy? policy)
        {
            AuthenticateAsServer(policy);
            return Task.CompletedTask;
        }

        public virtual Task AuthenticateAsServerAsync(NetworkCredential? credential, ProtectionLevel requiredProtectionLevel, TokenImpersonationLevel requiredImpersonationLevel)
        {
            AuthenticateAsServer(credential, requiredProtectionLevel, requiredImpersonationLevel);
            return Task.CompletedTask;
        }

        public virtual Task AuthenticateAsServerAsync(NetworkCredential? credential, ExtendedProtectionPolicy? policy, ProtectionLevel requiredProtectionLevel, TokenImpersonationLevel requiredImpersonationLevel)
        {
            AuthenticateAsServer(credential, policy, requiredProtectionLevel, requiredImpersonationLevel);
            return Task.CompletedTask;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            ThrowIfDisposed();
            if (buffer == null) throw new ArgumentNullException("buffer");
            ValidateBufferArgs(buffer, offset, count);
            if (!IsAuthenticated) throw new InvalidOperationException("The stream is not authenticated.");
            if (count == 0) return 0;

            if (_plainCount > 0)
            {
                return DrainPlain(buffer, offset, count);
            }

            if (_eof) return 0;

            ProtectionLevel protectionLevel = ProtectionLevelOf();
            if (protectionLevel == ProtectionLevel.None)
            {
                int read = InnerStream.Read(buffer, offset, count);
                if (read <= 0) _eof = true;
                return read;
            }

            while (true)
            {
                byte[]? frame = ReadRecord(out bool eof);
                if (frame == null)
                {
                    _eof = eof;
                    return 0;
                }

                if (_auth is null) return 0;
                byte[] unwrapped = UnwrapFrame(frame, out bool wasEncrypted);
                _ = wasEncrypted;
                if (unwrapped.Length == 0) continue;

                if (_plainBuf == null || _plainBuf.Length < unwrapped.Length)
                {
                    _plainBuf = new byte[unwrapped.Length];
                }
                Buffer.BlockCopy(unwrapped, 0, _plainBuf, 0, unwrapped.Length);
                _plainOffset = 0;
                _plainCount = unwrapped.Length;
                return DrainPlain(buffer, offset, count);
            }
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            ThrowIfDisposed();
            if (buffer == null) throw new ArgumentNullException("buffer");
            ValidateBufferArgs(buffer, offset, count);
            if (!IsAuthenticated) throw new InvalidOperationException("The stream is not authenticated.");
            if (count == 0) return;

            if (ProtectionLevelOf() == ProtectionLevel.None)
            {
                InnerStream.Write(buffer, offset, count);
                InnerStream.Flush();
                return;
            }

            if (_auth is null) throw new InvalidOperationException("The stream is not authenticated.");

            var writer = new ArrayBufferWriter<byte>(count + 16);
            NegotiateAuthenticationStatusCode status = _auth.Wrap(
                new ReadOnlySpan<byte>(buffer, offset, count),
                writer,
                requestEncryption: ProtectionLevelOf() == ProtectionLevel.EncryptAndSign,
                out bool isEncrypted);
            _ = isEncrypted;
            if (status != NegotiateAuthenticationStatusCode.Completed)
            {
                throw new AuthenticationException("Negotiate wrap failed with status: " + status.ToString());
            }

            byte[] protectedBytes = writer.WrittenSpan.ToArray();
            WriteFrame(protectedBytes);
            InnerStream.Flush();
        }

        public override void Flush()
        {
            ThrowIfDisposed();
            InnerStream.Flush();
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException("NegotiateStream does not support seeking.");

        public override void SetLength(long value) => throw new NotSupportedException("NegotiateStream does not support SetLength.");

        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            Flush();
            return Task.CompletedTask;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<int>(cancellationToken);
            return Task.FromResult(Read(buffer, offset, count));
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<int>(cancellationToken);
            if (buffer.Length == 0) return new ValueTask<int>(0);
            byte[] tmp = new byte[buffer.Length];
            int n = Read(tmp, 0, tmp.Length);
            for (int i = 0; i < n; i++) buffer.Span[i] = tmp[i];
            return new ValueTask<int>(n);
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            Write(buffer, offset, count);
            return Task.CompletedTask;
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled(cancellationToken);
            if (buffer.Length == 0) return ValueTask.CompletedTask;
            byte[] tmp = buffer.ToArray();
            Write(tmp, 0, tmp.Length);
            return ValueTask.CompletedTask;
        }

        public override ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }

        protected override void Dispose(bool disposing)
        {
            if (!_isDisposed)
            {
                _isDisposed = true;
                if (disposing)
                {
                    _auth?.Dispose();
                    _auth = null;
                }
            }
            base.Dispose(disposing);
        }

        private void RunHandshake(bool isServer)
        {
            if (_auth is null) throw new InvalidOperationException("NegotiateAuthentication is not initialized.");

            if (!isServer)
            {
                byte[]? outgoing = _auth.GetOutgoingBlob(ReadOnlySpan<byte>.Empty, out NegotiateAuthenticationStatusCode status);
                if (status != NegotiateAuthenticationStatusCode.ContinueNeeded && status != NegotiateAuthenticationStatusCode.Completed)
                {
                    throw new AuthenticationException("Negotiate handshake failed with status: " + status.ToString());
                }

                while (true)
                {
                    if (status == NegotiateAuthenticationStatusCode.Completed)
                    {
                        WriteHandshakeMessage(HandshakeDone, outgoing ?? Array.Empty<byte>());
                        ReadHandshakePayload(out byte ackId);
                        if (ackId == HandshakeError)
                        {
                            throw new AuthenticationException("The server rejected the Negotiate handshake.");
                        }
                        break;
                    }

                    WriteHandshakeMessage(HandshakeProgress, outgoing ?? Array.Empty<byte>());
                    byte[] incoming = ReadHandshakePayload(out byte messageId);
                    if (messageId == HandshakeError)
                    {
                        throw new AuthenticationException("The server rejected the Negotiate handshake.");
                    }

                    outgoing = _auth.GetOutgoingBlob(incoming, out status);
                    if (messageId == HandshakeDone)
                    {
                        WriteHandshakeMessage(HandshakeDone, outgoing ?? Array.Empty<byte>());
                        break;
                    }
                    if (status != NegotiateAuthenticationStatusCode.ContinueNeeded && status != NegotiateAuthenticationStatusCode.Completed)
                    {
                        throw new AuthenticationException("Negotiate handshake failed with status: " + status.ToString());
                    }
                }
            }
            else
            {
                while (true)
                {
                    byte[] incoming = ReadHandshakePayload(out byte messageId);
                    if (messageId == HandshakeError)
                    {
                        throw new AuthenticationException("The client aborted the Negotiate handshake.");
                    }

                    byte[]? outgoing = _auth.GetOutgoingBlob(incoming, out NegotiateAuthenticationStatusCode status);
                    if (status == NegotiateAuthenticationStatusCode.Completed)
                    {
                        WriteHandshakeMessage(HandshakeDone, outgoing ?? Array.Empty<byte>());
                        if (messageId == HandshakeProgress)
                        {
                            // Consume the client's final Done acknowledgement.
                            ReadHandshakePayload(out byte ackId);
                            if (ackId == HandshakeError)
                            {
                                throw new AuthenticationException("The client aborted the Negotiate handshake.");
                            }
                        }
                        break;
                    }
                    if (status != NegotiateAuthenticationStatusCode.ContinueNeeded)
                    {
                        throw new AuthenticationException("Negotiate handshake failed with status: " + status.ToString());
                    }

                    WriteHandshakeMessage(HandshakeProgress, outgoing ?? Array.Empty<byte>());
                }
            }

            if (!_auth.IsAuthenticated)
            {
                throw new AuthenticationException("Negotiate handshake completed without authentication.");
            }
            InnerStream.Flush();
        }

        private void WriteHandshakeMessage(byte messageId, byte[] payload)
        {
            if (payload.Length > ushort.MaxValue)
            {
                throw new AuthenticationException("Negotiate handshake token exceeds the MS-NNS message size limit.");
            }
            byte[] header = new byte[HandshakeHeaderSize];
            header[0] = messageId;
            header[1] = 1;
            header[2] = 0;
            header[3] = (byte)((payload.Length >> 8) & 0xFF);
            header[4] = (byte)(payload.Length & 0xFF);
            InnerStream.Write(header, 0, HandshakeHeaderSize);
            if (payload.Length > 0)
            {
                InnerStream.Write(payload, 0, payload.Length);
            }
        }

        private byte[] ReadHandshakePayload(out byte messageId)
        {
            byte[] header = new byte[HandshakeHeaderSize];
            if (!ReadExactBytes(header, 0, HandshakeHeaderSize))
            {
                throw new AuthenticationException("Negotiate handshake failed: unexpected end of stream.");
            }
            messageId = header[0];
            if (header[1] != 1 || header[2] != 0)
            {
                throw new AuthenticationException("Unsupported Negotiate handshake protocol version.");
            }
            int length = (header[3] << 8) | header[4];
            byte[] payload = new byte[length];
            if (length > 0 && !ReadExactBytes(payload, 0, length))
            {
                throw new AuthenticationException("Unexpected end of stream during Negotiate handshake.");
            }
            return payload;
        }

        private void WriteFrame(byte[] payload)
        {
            byte[] header = new byte[FrameHeaderSize];
            header[0] = (byte)(payload.Length & 0xFF);
            header[1] = (byte)((payload.Length >> 8) & 0xFF);
            header[2] = (byte)((payload.Length >> 16) & 0xFF);
            header[3] = (byte)((payload.Length >> 24) & 0xFF);
            InnerStream.Write(header, 0, FrameHeaderSize);
            if (payload.Length > 0)
            {
                InnerStream.Write(payload, 0, payload.Length);
            }
        }

        private byte[]? ReadRecord(out bool eof)
        {
            eof = false;
            byte[] header = new byte[FrameHeaderSize];
            int read = 0;
            while (read < FrameHeaderSize)
            {
                int n = InnerStream.Read(header, read, FrameHeaderSize - read);
                if (n <= 0)
                {
                    if (read == 0)
                    {
                        eof = true;
                        return null;
                    }
                    throw new IOException("Unexpected end of stream while reading a protected record.");
                }
                read += n;
            }
            int payloadLength = header[0] | (header[1] << 8) | (header[2] << 16) | (header[3] << 24);
            if (payloadLength < 0 || payloadLength > 128 * 1024 * 1024)
            {
                throw new IOException("Invalid Negotiate protected record length.");
            }
            byte[] frame = new byte[payloadLength];
            if (payloadLength > 0 && !ReadExactBytes(frame, 0, payloadLength))
            {
                throw new IOException("Unexpected end of stream while reading a protected record.");
            }
            return frame;
        }

        private byte[] UnwrapFrame(byte[] frame, out bool wasEncrypted)
        {
            if (_auth is null) throw new InvalidOperationException("The stream is not authenticated.");
            var writer = new ArrayBufferWriter<byte>(frame.Length);
            NegotiateAuthenticationStatusCode status = _auth.Unwrap(
                new ReadOnlySpan<byte>(frame, 0, frame.Length),
                writer,
                out wasEncrypted);
            if (status != NegotiateAuthenticationStatusCode.Completed)
            {
                throw new AuthenticationException("Negotiate unwrap failed with status: " + status.ToString());
            }
            return writer.WrittenSpan.ToArray();
        }

        private bool ReadExactBytes(byte[] buffer, int offset, int count)
        {
            int total = 0;
            while (total < count)
            {
                int read = InnerStream.Read(buffer, offset + total, count - total);
                if (read <= 0) return false;
                total += read;
            }
            return true;
        }

        private ProtectionLevel ProtectionLevelOf()
            => _auth?.ProtectionLevel ?? ProtectionLevel.None;

        private int DrainPlain(byte[] dst, int dstOffset, int count)
        {
            int toCopy = _plainCount < count ? _plainCount : count;
            for (int i = 0; i < toCopy; i++)
            {
                dst[dstOffset + i] = _plainBuf![_plainOffset + i];
            }
            _plainOffset += toCopy;
            _plainCount -= toCopy;
            if (_plainCount == 0) _plainOffset = 0;
            return toCopy;
        }

        private static void ValidateBufferArgs(byte[] buffer, int offset, int count)
        {
            if (offset < 0) throw new ArgumentOutOfRangeException("offset");
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            if (offset > buffer.Length || count > buffer.Length - offset)
                throw new ArgumentException("Offset and length were out of bounds for the array.");
        }

        private void ThrowIfDisposed()
        {
            if (_isDisposed) throw new ObjectDisposedException("NegotiateStream");
        }
    }
}
