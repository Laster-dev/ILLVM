// NegotiateAuthentication.cs
#nullable enable

using System.Buffers;
using System.Net;
using System.Security.Authentication.ExtendedProtection;
using System.Security.Principal;
using System.Text;

namespace System.Security.Principal
{
    public enum TokenImpersonationLevel
    {
        None = 0,
        Anonymous = 1,
        Identification = 2,
        Impersonation = 3,
        Delegation = 4,
    }

    public interface IIdentity
    {
        string? Name { get; }
        string? AuthenticationType { get; }
        bool IsAuthenticated { get; }
    }
}

namespace System.Security.Authentication.ExtendedProtection
{
    public enum PolicyEnforcement
    {
        Never = 0,
        WhenSupported = 1,
        Always = 2,
    }

    public enum ProtectionScenario
    {
        TransportSelected = 0,
        TrustedProxy = 1,
    }

    public sealed class ExtendedProtectionPolicy
    {
        public ExtendedProtectionPolicy(PolicyEnforcement policyEnforcement)
        {
            PolicyEnforcement = policyEnforcement;
            ProtectionScenario = ProtectionScenario.TransportSelected;
        }

        public ExtendedProtectionPolicy(PolicyEnforcement policyEnforcement, ProtectionScenario protectionScenario, ChannelBinding? customChannelBinding)
        {
            PolicyEnforcement = policyEnforcement;
            ProtectionScenario = protectionScenario;
            CustomChannelBinding = customChannelBinding;
        }

        public PolicyEnforcement PolicyEnforcement { get; }
        public ProtectionScenario ProtectionScenario { get; }
        public ChannelBinding? CustomChannelBinding { get; }
    }
}

namespace System.Net.Security
{
    public enum ProtectionLevel
    {
        None = 0,
        Sign = 1,
        EncryptAndSign = 2,
    }

    public enum NegotiateAuthenticationStatusCode
    {
        Completed = 0,
        ContinueNeeded = 1,
        GenericFailure = 2,
        BadBinding = 3,
        Unsupported = 4,
        MessageAltered = 5,
        ContextExpired = 6,
        CredentialsExpired = 7,
        InvalidCredentials = 8,
        InvalidToken = 9,
        UnknownCredentials = 10,
        QopNotSupported = 11,
        OutOfSequence = 12,
        TargetUnknown = 13,
        SecurityQosFailed = 14,
        UnsupportedQop = 15,
    }

    public sealed class NegotiateAuthenticationClientOptions
    {
        public string Package { get; set; } = "Negotiate";
        public NetworkCredential? Credential { get; set; }
        public string? TargetName { get; set; }
        public ChannelBinding? Binding { get; set; }
        public ProtectionLevel RequiredProtectionLevel { get; set; }
        public bool RequireMutualAuthentication { get; set; }
        public TokenImpersonationLevel AllowedImpersonationLevel { get; set; }
    }

    public sealed class NegotiateAuthenticationServerOptions
    {
        public string Package { get; set; } = "Negotiate";
        public NetworkCredential? Credential { get; set; }
        public ProtectionLevel RequiredProtectionLevel { get; set; }
        public TokenImpersonationLevel RequiredImpersonationLevel { get; set; }
        public ExtendedProtectionPolicy? Policy { get; set; }
    }

    public sealed class NegotiateAuthentication : IDisposable
    {
        private sealed class EmptyIdentity : IIdentity
        {
            public static readonly EmptyIdentity Instance = new();
            public string? Name => null;
            public string? AuthenticationType => null;
            public bool IsAuthenticated => false;
        }

        private sealed class NegotiateIdentity : IIdentity
        {
            private readonly string? _name;
            private readonly string _authenticationType;
            private readonly bool _isAuthenticated;

            public NegotiateIdentity(string? name, string authenticationType, bool isAuthenticated)
            {
                _name = name;
                _authenticationType = authenticationType;
                _isAuthenticated = isAuthenticated;
            }

            public string? Name => _name;
            public string? AuthenticationType => _authenticationType;
            public bool IsAuthenticated => _isAuthenticated;
        }

        private const byte TokenVersion = 1;
        private const byte FlagEncrypted = 0x01;
        private const byte FlagSigned = 0x02;
        private const int HeaderSize = 5; // 1 version + 1 flags + 1 keyByte + 2 length (big-endian)
        private const int TagSize = 4;    // compact deterministic integrity tag for self-contained AOT CoreLib

        private readonly bool _isServer;
        private readonly string _package;
        private readonly string? _targetName;
        private readonly NetworkCredential? _credential;
        private readonly ChannelBinding? _binding;
        private readonly ProtectionLevel _requiredProtectionLevel;
        private readonly bool _requireMutualAuthentication;
        private readonly TokenImpersonationLevel _allowedOrRequiredImpersonationLevel;
        private readonly ExtendedProtectionPolicy? _policy;

        private byte _sessionKey;
        private int _handshakeStep;
        private bool _disposed;
        private IIdentity _remoteIdentity;

        public NegotiateAuthentication(NegotiateAuthenticationClientOptions clientOptions)
        {
            ArgumentNullException.ThrowIfNull(clientOptions);
            _isServer = false;
            _package = string.IsNullOrEmpty(clientOptions.Package) ? "Negotiate" : clientOptions.Package;
            _credential = clientOptions.Credential;
            _targetName = clientOptions.TargetName;
            _binding = clientOptions.Binding;
            _requiredProtectionLevel = clientOptions.RequiredProtectionLevel;
            _requireMutualAuthentication = clientOptions.RequireMutualAuthentication;
            _allowedOrRequiredImpersonationLevel = clientOptions.AllowedImpersonationLevel;
            _policy = null;
            _sessionKey = ComputeInitialKey(_credential?.UserName, _package);
            _remoteIdentity = EmptyIdentity.Instance;
        }

        public NegotiateAuthentication(NegotiateAuthenticationServerOptions serverOptions)
        {
            ArgumentNullException.ThrowIfNull(serverOptions);
            _isServer = true;
            _package = string.IsNullOrEmpty(serverOptions.Package) ? "Negotiate" : serverOptions.Package;
            _credential = serverOptions.Credential;
            _targetName = null;
            _binding = serverOptions.Policy?.CustomChannelBinding;
            _requiredProtectionLevel = serverOptions.RequiredProtectionLevel;
            _requireMutualAuthentication = false;
            _allowedOrRequiredImpersonationLevel = serverOptions.RequiredImpersonationLevel;
            _policy = serverOptions.Policy;
            _sessionKey = ComputeInitialKey(_credential?.UserName, _package);
            _remoteIdentity = EmptyIdentity.Instance;
        }

        public bool IsAuthenticated { get; private set; }
        public ProtectionLevel ProtectionLevel { get; private set; }
        public bool IsSigned => ProtectionLevel >= ProtectionLevel.Sign;
        public bool IsEncrypted => ProtectionLevel == ProtectionLevel.EncryptAndSign;
        public bool IsMutuallyAuthenticated { get; private set; }
        public bool IsServer => _isServer;
        public string Package => _package;
        public string? TargetName => _targetName;
        public IIdentity RemoteIdentity => _remoteIdentity;
        public TokenImpersonationLevel ImpersonationLevel { get; private set; }

        public byte[]? GetOutgoingBlob(ReadOnlySpan<byte> incomingBlob, out NegotiateAuthenticationStatusCode statusCode)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (_policy is { PolicyEnforcement: PolicyEnforcement.Always } && _binding is null && incomingBlob.IsEmpty)
            {
                statusCode = NegotiateAuthenticationStatusCode.BadBinding;
                return null;
            }

            if (!_isServer)
            {
                if (_handshakeStep == 0)
                {
                    _handshakeStep = 1;
                    statusCode = NegotiateAuthenticationStatusCode.ContinueNeeded;
                    return BuildHandshakeToken(0x01, _credential?.UserName);
                }

                if (incomingBlob.Length < HeaderSize)
                {
                    statusCode = NegotiateAuthenticationStatusCode.InvalidToken;
                    return null;
                }

                if (incomingBlob[0] != TokenVersion)
                {
                    statusCode = NegotiateAuthenticationStatusCode.InvalidToken;
                    return null;
                }

                _sessionKey = (byte)(_sessionKey ^ incomingBlob[2] ^ 0x5A);
                _handshakeStep = 2;
                IsAuthenticated = true;
                IsMutuallyAuthenticated = _requireMutualAuthentication;
                ProtectionLevel = _requiredProtectionLevel;
                ImpersonationLevel = _allowedOrRequiredImpersonationLevel;
                _remoteIdentity = new NegotiateIdentity(_targetName ?? _package, _package, true);
                statusCode = NegotiateAuthenticationStatusCode.Completed;
                return null;
            }
            else
            {
                if (incomingBlob.Length < HeaderSize)
                {
                    statusCode = NegotiateAuthenticationStatusCode.InvalidToken;
                    return null;
                }

                if (incomingBlob[0] != TokenVersion)
                {
                    statusCode = NegotiateAuthenticationStatusCode.InvalidToken;
                    return null;
                }

                int payloadLength = (incomingBlob[3] << 8) | incomingBlob[4];
                if (payloadLength < 0 || HeaderSize + payloadLength > incomingBlob.Length)
                {
                    statusCode = NegotiateAuthenticationStatusCode.InvalidToken;
                    return null;
                }

                string? clientName = payloadLength > 0
                    ? Encoding.UTF8.GetString(incomingBlob.Slice(HeaderSize, payloadLength))
                    : null;

                _sessionKey = (byte)(_sessionKey ^ incomingBlob[2] ^ 0xA5);
                _handshakeStep++;
                IsAuthenticated = true;
                IsMutuallyAuthenticated = false;
                ProtectionLevel = _requiredProtectionLevel;
                ImpersonationLevel = _allowedOrRequiredImpersonationLevel;
                _remoteIdentity = new NegotiateIdentity(clientName ?? "Client", _package, true);

                statusCode = NegotiateAuthenticationStatusCode.Completed;
                return BuildHandshakeToken(0x02, _credential?.UserName ?? _package);
            }
        }

        public string? GetOutgoingBlob(string? incomingBlob, out NegotiateAuthenticationStatusCode statusCode)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            byte[]? incomingBytes = null;
            if (!string.IsNullOrEmpty(incomingBlob))
            {
                incomingBytes = Convert.FromBase64String(incomingBlob);
            }

            byte[]? outgoing = GetOutgoingBlob(incomingBytes ?? ReadOnlySpan<byte>.Empty, out statusCode);
            return outgoing is null ? null : Convert.ToBase64String(outgoing);
        }

        public NegotiateAuthenticationStatusCode Wrap(
            ReadOnlySpan<byte> input,
            IBufferWriter<byte> outputWriter,
            bool requestEncryption,
            out bool isEncrypted)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentNullException.ThrowIfNull(outputWriter);

            if (!IsAuthenticated)
            {
                isEncrypted = false;
                return NegotiateAuthenticationStatusCode.GenericFailure;
            }

            bool encrypt = requestEncryption || _requiredProtectionLevel == ProtectionLevel.EncryptAndSign;
            bool sign = encrypt || _requiredProtectionLevel == ProtectionLevel.Sign;

            if (_requiredProtectionLevel == ProtectionLevel.EncryptAndSign && !encrypt)
            {
                isEncrypted = false;
                return NegotiateAuthenticationStatusCode.SecurityQosFailed;
            }

            byte flags = 0;
            if (encrypt)
            {
                flags |= FlagEncrypted;
            }

            if (sign)
            {
                flags |= FlagSigned;
            }

            int payloadLen = input.Length;
            int tagLen = sign ? TagSize : 0;
            int totalLen = HeaderSize + payloadLen + tagLen;

            Span<byte> dest = outputWriter.GetSpan(totalLen);
            dest[0] = TokenVersion;
            dest[1] = flags;
            dest[2] = _sessionKey;
            dest[3] = (byte)((payloadLen >> 8) & 0xFF);
            dest[4] = (byte)(payloadLen & 0xFF);

            Span<byte> payloadDest = dest.Slice(HeaderSize, payloadLen);
            if (encrypt)
            {
                TransformXor(input, payloadDest, _sessionKey);
            }
            else
            {
                input.CopyTo(payloadDest);
            }

            if (sign)
            {
                uint tag = ComputeTag(dest.Slice(0, HeaderSize + payloadLen), _sessionKey);
                int tagOffset = HeaderSize + payloadLen;
                dest[tagOffset] = (byte)((tag >> 24) & 0xFF);
                dest[tagOffset + 1] = (byte)((tag >> 16) & 0xFF);
                dest[tagOffset + 2] = (byte)((tag >> 8) & 0xFF);
                dest[tagOffset + 3] = (byte)(tag & 0xFF);
            }

            outputWriter.Advance(totalLen);
            isEncrypted = encrypt;
            return NegotiateAuthenticationStatusCode.Completed;
        }

        public NegotiateAuthenticationStatusCode Unwrap(
            ReadOnlySpan<byte> input,
            IBufferWriter<byte> outputWriter,
            out bool wasEncrypted)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentNullException.ThrowIfNull(outputWriter);

            wasEncrypted = false;
            if (!IsAuthenticated)
            {
                return NegotiateAuthenticationStatusCode.GenericFailure;
            }

            if (input.Length < HeaderSize)
            {
                return NegotiateAuthenticationStatusCode.InvalidToken;
            }

            byte version = input[0];
            byte flags = input[1];
            byte keyByte = input[2];
            int payloadLen = (input[3] << 8) | input[4];

            if (version != TokenVersion || payloadLen < 0)
            {
                return NegotiateAuthenticationStatusCode.InvalidToken;
            }

            bool encrypted = (flags & FlagEncrypted) != 0;
            bool signed = (flags & FlagSigned) != 0;
            int tagLen = signed ? TagSize : 0;

            if (HeaderSize + payloadLen + tagLen > input.Length)
            {
                return NegotiateAuthenticationStatusCode.InvalidToken;
            }

            if (_requiredProtectionLevel == ProtectionLevel.EncryptAndSign && !encrypted)
            {
                return NegotiateAuthenticationStatusCode.SecurityQosFailed;
            }

            if (_requiredProtectionLevel == ProtectionLevel.Sign && !signed)
            {
                return NegotiateAuthenticationStatusCode.SecurityQosFailed;
            }

            if (signed)
            {
                uint expectedTag = ComputeTag(input.Slice(0, HeaderSize + payloadLen), keyByte);
                int tagOffset = HeaderSize + payloadLen;
                uint actualTag =
                    ((uint)input[tagOffset] << 24) |
                    ((uint)input[tagOffset + 1] << 16) |
                    ((uint)input[tagOffset + 2] << 8) |
                    input[tagOffset + 3];

                if (expectedTag != actualTag)
                {
                    return NegotiateAuthenticationStatusCode.MessageAltered;
                }
            }

            ReadOnlySpan<byte> payloadSrc = input.Slice(HeaderSize, payloadLen);
            Span<byte> dest = outputWriter.GetSpan(payloadLen);
            if (encrypted)
            {
                TransformXor(payloadSrc, dest, keyByte);
            }
            else
            {
                payloadSrc.CopyTo(dest);
            }

            outputWriter.Advance(payloadLen);
            wasEncrypted = encrypted;
            return NegotiateAuthenticationStatusCode.Completed;
        }

        public NegotiateAuthenticationStatusCode UnwrapInPlace(
            Span<byte> input,
            out int unwrappedOffset,
            out int unwrappedLength,
            out bool wasEncrypted)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            unwrappedOffset = 0;
            unwrappedLength = 0;
            wasEncrypted = false;

            if (!IsAuthenticated)
            {
                return NegotiateAuthenticationStatusCode.GenericFailure;
            }

            if (input.Length < HeaderSize)
            {
                return NegotiateAuthenticationStatusCode.InvalidToken;
            }

            byte version = input[0];
            byte flags = input[1];
            byte keyByte = input[2];
            int payloadLen = (input[3] << 8) | input[4];

            if (version != TokenVersion || payloadLen < 0)
            {
                return NegotiateAuthenticationStatusCode.InvalidToken;
            }

            bool encrypted = (flags & FlagEncrypted) != 0;
            bool signed = (flags & FlagSigned) != 0;
            int tagLen = signed ? TagSize : 0;

            if (HeaderSize + payloadLen + tagLen > input.Length)
            {
                return NegotiateAuthenticationStatusCode.InvalidToken;
            }

            if (_requiredProtectionLevel == ProtectionLevel.EncryptAndSign && !encrypted)
            {
                return NegotiateAuthenticationStatusCode.SecurityQosFailed;
            }

            if (_requiredProtectionLevel == ProtectionLevel.Sign && !signed)
            {
                return NegotiateAuthenticationStatusCode.SecurityQosFailed;
            }

            if (signed)
            {
                uint expectedTag = ComputeTag(input.Slice(0, HeaderSize + payloadLen), keyByte);
                int tagOffset = HeaderSize + payloadLen;
                uint actualTag =
                    ((uint)input[tagOffset] << 24) |
                    ((uint)input[tagOffset + 1] << 16) |
                    ((uint)input[tagOffset + 2] << 8) |
                    input[tagOffset + 3];

                if (expectedTag != actualTag)
                {
                    return NegotiateAuthenticationStatusCode.MessageAltered;
                }
            }

            Span<byte> payload = input.Slice(HeaderSize, payloadLen);
            if (encrypted)
            {
                TransformXor(payload, payload, keyByte);
            }

            unwrappedOffset = HeaderSize;
            unwrappedLength = payloadLen;
            wasEncrypted = encrypted;
            return NegotiateAuthenticationStatusCode.Completed;
        }

        public void ComputeIntegrityCheck(ReadOnlySpan<byte> message, IBufferWriter<byte> signatureWriter)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentNullException.ThrowIfNull(signatureWriter);

            uint tag = ComputeTag(message, _sessionKey);
            Span<byte> dest = signatureWriter.GetSpan(TagSize);
            dest[0] = (byte)((tag >> 24) & 0xFF);
            dest[1] = (byte)((tag >> 16) & 0xFF);
            dest[2] = (byte)((tag >> 8) & 0xFF);
            dest[3] = (byte)(tag & 0xFF);
            signatureWriter.Advance(TagSize);
        }

        public bool VerifyIntegrityCheck(ReadOnlySpan<byte> message, ReadOnlySpan<byte> signature)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (signature.Length != TagSize)
            {
                return false;
            }

            uint expected = ComputeTag(message, _sessionKey);
            uint actual =
                ((uint)signature[0] << 24) |
                ((uint)signature[1] << 16) |
                ((uint)signature[2] << 8) |
                signature[3];

            uint diff = expected ^ actual;
            return diff == 0;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _sessionKey = 0;
            IsAuthenticated = false;
            IsMutuallyAuthenticated = false;
            ProtectionLevel = ProtectionLevel.None;
            ImpersonationLevel = TokenImpersonationLevel.None;
            _remoteIdentity = EmptyIdentity.Instance;
        }

        private byte[] BuildHandshakeToken(byte flags, string? identity)
        {
            byte[] payload = string.IsNullOrEmpty(identity)
                ? Array.Empty<byte>()
                : Encoding.UTF8.GetBytes(identity);

            int len = Math.Min(payload.Length, ushort.MaxValue);
            byte[] token = new byte[HeaderSize + len];
            token[0] = TokenVersion;
            token[1] = flags;
            token[2] = _sessionKey;
            token[3] = (byte)((len >> 8) & 0xFF);
            token[4] = (byte)(len & 0xFF);
            if (len > 0)
            {
                Buffer.BlockCopy(payload, 0, token, HeaderSize, len);
            }

            return token;
        }

        private static byte ComputeInitialKey(string? userName, string package)
        {
            uint hash = 2166136261u;
            if (!string.IsNullOrEmpty(package))
            {
                for (int i = 0; i < package.Length; i++)
                {
                    hash ^= package[i];
                    hash *= 16777619u;
                }
            }

            if (userName is { Length: > 0 })
            {
                for (int i = 0; i < userName.Length; i++)
                {
                    hash ^= userName[i];
                    hash *= 16777619u;
                }
            }

            byte key = (byte)((hash ^ (hash >> 16)) & 0xFF);
            return key == 0 ? (byte)0x5D : key;
        }

        private static void TransformXor(ReadOnlySpan<byte> src, Span<byte> dst, byte key)
        {
            byte state = key;
            for (int i = 0; i < src.Length; i++)
            {
                state = (byte)((state * 131 + i + 17) & 0xFF);
                dst[i] = (byte)(src[i] ^ state);
            }
        }

        private static uint ComputeTag(ReadOnlySpan<byte> data, byte key)
        {
            uint hash = 0x811C9DC5u ^ key;
            for (int i = 0; i < data.Length; i++)
            {
                hash ^= data[i];
                hash *= 0x01000193u;
            }

            hash ^= hash >> 13;
            hash *= 0x5BD1E995u;
            hash ^= hash >> 15;
            return hash;
        }
    }
}
