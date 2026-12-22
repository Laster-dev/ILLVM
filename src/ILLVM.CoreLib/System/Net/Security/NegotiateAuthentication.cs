// NegotiateAuthentication.cs
#nullable enable

using System.Buffers;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Runtime.InteropServices;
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

    public sealed class ServiceNameCollection : IEnumerable<string>
    {
        private readonly List<string> _serviceNames = new List<string>();

        public ServiceNameCollection(ICollection serviceNames)
        {
            if (serviceNames is null) throw new ArgumentNullException(nameof(serviceNames));
            foreach (object? item in serviceNames)
            {
                if (item is not string name)
                {
                    throw new ArgumentException("Service names must be strings.", nameof(serviceNames));
                }
                AddNormalized(name);
            }
        }

        private ServiceNameCollection(List<string> names)
        {
            _serviceNames = names;
        }

        public int Count => _serviceNames.Count;

        public bool Contains(string searchServiceName)
        {
            if (searchServiceName is null) throw new ArgumentNullException(nameof(searchServiceName));
            for (int i = 0; i < _serviceNames.Count; i++)
            {
                if (string.Equals(_serviceNames[i], searchServiceName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public ServiceNameCollection Merge(string serviceName)
        {
            if (serviceName is null) throw new ArgumentNullException(nameof(serviceName));
            var merged = new List<string>(_serviceNames);
            if (!ContainsNormalized(merged, serviceName))
            {
                merged.Add(serviceName);
            }
            return new ServiceNameCollection(merged);
        }

        public ServiceNameCollection Merge(IEnumerable serviceNames)
        {
            if (serviceNames is null) throw new ArgumentNullException(nameof(serviceNames));
            var merged = new List<string>(_serviceNames);
            foreach (object? item in serviceNames)
            {
                if (item is not string name)
                {
                    throw new ArgumentException("Service names must be strings.", nameof(serviceNames));
                }
                if (!ContainsNormalized(merged, name))
                {
                    merged.Add(name);
                }
            }
            return new ServiceNameCollection(merged);
        }

        public IEnumerator<string> GetEnumerator() => _serviceNames.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        private void AddNormalized(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                throw new ArgumentException("Service name cannot be empty.", nameof(name));
            }
            if (!ContainsNormalized(_serviceNames, name))
            {
                _serviceNames.Add(name);
            }
        }

        private static bool ContainsNormalized(List<string> names, string candidate)
        {
            for (int i = 0; i < names.Count; i++)
            {
                if (string.Equals(names[i], candidate, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }
    }

    public sealed class ExtendedProtectionPolicy
    {
        public ExtendedProtectionPolicy(PolicyEnforcement policyEnforcement)
        {
            PolicyEnforcement = policyEnforcement;
            ProtectionScenario = ProtectionScenario.TransportSelected;
        }

        public ExtendedProtectionPolicy(PolicyEnforcement policyEnforcement, ChannelBinding customChannelBinding)
        {
            PolicyEnforcement = policyEnforcement;
            ProtectionScenario = ProtectionScenario.TransportSelected;
            CustomChannelBinding = customChannelBinding;
        }

        public ExtendedProtectionPolicy(PolicyEnforcement policyEnforcement, ProtectionScenario protectionScenario, ChannelBinding? customChannelBinding)
        {
            PolicyEnforcement = policyEnforcement;
            ProtectionScenario = protectionScenario;
            CustomChannelBinding = customChannelBinding;
        }

        public ExtendedProtectionPolicy(PolicyEnforcement policyEnforcement, ProtectionScenario protectionScenario, ICollection customServiceNames)
            : this(policyEnforcement, protectionScenario, new ServiceNameCollection(customServiceNames))
        {
        }

        public ExtendedProtectionPolicy(PolicyEnforcement policyEnforcement, ProtectionScenario protectionScenario, ServiceNameCollection? customServiceNames)
        {
            PolicyEnforcement = policyEnforcement;
            ProtectionScenario = protectionScenario;
            CustomServiceNames = customServiceNames;
        }

        public PolicyEnforcement PolicyEnforcement { get; }
        public ProtectionScenario ProtectionScenario { get; }
        public ChannelBinding? CustomChannelBinding { get; }
        public ServiceNameCollection? CustomServiceNames { get; }
        public bool OSSupportsExtendedProtection => false;

        public override string ToString()
            => "PolicyEnforcement=" + PolicyEnforcement.ToString() + ", ProtectionScenario=" + ProtectionScenario.ToString();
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
        SecurityQosFailed = 13,
        TargetUnknown = 14,
        ImpersonationValidationFailed = 15,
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
        public ChannelBinding? Binding { get; set; }
    }

    public sealed unsafe class NegotiateAuthentication : IDisposable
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

        private const uint SEC_E_OK = 0x00000000;
        private const uint SEC_I_CONTINUE_NEEDED = 0x00090312;
        private const uint SEC_I_COMPLETE_NEEDED = 0x00090313;
        private const uint SEC_I_COMPLETE_AND_CONTINUE = 0x00090314;
        private const uint SEC_E_UNSUPPORTED_FUNCTION = 0x80090302;
        private const uint SEC_E_TARGET_UNKNOWN = 0x80090303;
        private const uint SEC_E_SECPKG_NOT_FOUND = 0x80090305;
        private const uint SEC_E_INVALID_TOKEN = 0x80090308;
        private const uint SEC_E_QOP_NOT_SUPPORTED = 0x8009030A;
        private const uint SEC_E_LOGON_DENIED = 0x8009030C;
        private const uint SEC_E_UNKNOWN_CREDENTIALS = 0x8009030D;
        private const uint SEC_E_NO_CREDENTIALS = 0x8009030E;
        private const uint SEC_E_MESSAGE_ALTERED = 0x8009030F;
        private const uint SEC_E_OUT_OF_SEQUENCE = 0x80090310;
        private const uint SEC_E_NO_AUTHENTICATING_AUTHORITY = 0x80090311;
        private const uint SEC_E_CONTEXT_EXPIRED = 0x80090317;
        private const uint SEC_E_INCOMPLETE_MESSAGE = 0x80090318;
        private const uint SEC_E_INCOMPLETE_CREDENTIALS = 0x80090320;
        private const uint SEC_E_ILLEGAL_MESSAGE = 0x80090326;
        private const uint SEC_E_CERT_EXPIRED = 0x80090328;
        private const uint SEC_E_INVALID_HANDLE = 0x80090301;

        private const uint SECPKG_CRED_INBOUND = 1;
        private const uint SECPKG_CRED_OUTBOUND = 2;
        private const uint SECURITY_NETWORK_DREP = 0;
        private const uint SECQOP_WRAP_NO_ENCRYPT = 0x80000001;
        private const int SECBUFFER_VERSION = 0;

        private const uint SECBUFFER_DATA = 1;
        private const uint SECBUFFER_TOKEN = 2;
        private const uint SECBUFFER_PADDING = 9;
        private const uint SECBUFFER_STREAM = 10;

        private const uint SECPKG_ATTR_SIZES = 0;
        private const uint SECPKG_ATTR_NAMES = 1;

        private const uint ISC_REQ_MUTUAL_AUTH = 0x00000002;
        private const uint ISC_REQ_CONFIDENTIALITY = 0x00000010;
        private const uint ISC_RET_INTEGRITY_CLIENT = 0x00010000;
        private const uint ISC_REQ_INTEGRITY_CLIENT = 0x00010000;
        private const uint ISC_REQ_IDENTIFY = 0x00020000;
        private const uint ISC_REQ_DELEGATE = 0x00000001;
        private const uint ASC_REQ_MUTUAL_AUTH = 0x00000002;
        private const uint ASC_REQ_CONFIDENTIALITY = 0x00000010;
        private const uint ASC_REQ_INTEGRITY_SERVER = 0x00020000;
        private const uint ASC_REQ_IDENTIFY = 0x00080000;
        private const uint ASC_REQ_ALLOW_MISSING_BINDINGS = 0x10000000;
        private const uint ASC_REQ_PROXY_BINDINGS = 0x04000000;
        private const uint CONTEXT_CONFIDENTIALITY = 0x00000010;
        private const uint CONTEXT_MUTUAL_AUTH = 0x00000002;
        private const uint CONTEXT_DELEGATE = 0x00000001;

        [StructLayout(LayoutKind.Sequential)]
        private struct CredHandle
        {
            public IntPtr dwLower;
            public IntPtr dwUpper;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CtxtHandle
        {
            public IntPtr dwLower;
            public IntPtr dwUpper;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SecBuffer
        {
            public int cbBuffer;
            public uint BufferType;
            public IntPtr pvBuffer;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SecBufferDesc
        {
            public int ulVersion;
            public int cBuffers;
            public IntPtr pBuffers;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SecPkgContextSizes
        {
            public uint cbMaxToken;
            public uint cbMaxSignature;
            public uint cbBlockSize;
            public uint cbSecurityTrailer;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SecPkgContextNamesW
        {
            public IntPtr sUserName;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct AuthIdentityW
        {
            public uint Flags;
            public IntPtr User;
            public uint UserLength;
            public IntPtr Domain;
            public uint DomainLength;
            public IntPtr Password;
            public uint PasswordLength;
        }

        [DllImport("secur32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern uint AcquireCredentialsHandleW(
            [MarshalAs(UnmanagedType.LPWStr)] string? pszPrincipal,
            [MarshalAs(UnmanagedType.LPWStr)] string pszPackage,
            uint fCredentialUse,
            IntPtr pvLogonId,
            IntPtr pAuthData,
            IntPtr pGetKeyFn,
            IntPtr pvGetKeyArgument,
            CredHandle* phCredential,
            out long ptsExpiry);

        [DllImport("secur32.dll", ExactSpelling = true)]
        private static extern uint FreeCredentialsHandle(CredHandle* phCredential);

        [DllImport("secur32.dll", ExactSpelling = true)]
        private static extern uint DeleteSecurityContext(CtxtHandle* phContext);

        [DllImport("secur32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern uint InitializeSecurityContextW(
            CredHandle* phCredential,
            CtxtHandle* phContext,
            [MarshalAs(UnmanagedType.LPWStr)] string? pszTargetName,
            uint fContextReq,
            uint reserved1,
            uint targetDataRep,
            SecBufferDesc* pInput,
            uint reserved2,
            CtxtHandle* phNewContext,
            SecBufferDesc* pOutput,
            uint* pfContextAttr,
            out long ptsExpiry);

        [DllImport("secur32.dll", ExactSpelling = true)]
        private static extern uint AcceptSecurityContext(
            CredHandle* phCredential,
            CtxtHandle* phContext,
            SecBufferDesc* pInput,
            uint fContextReq,
            uint targetDataRep,
            CtxtHandle* phNewContext,
            SecBufferDesc* pOutput,
            uint* pfContextAttr,
            out long ptsExpiry);

        [DllImport("secur32.dll", ExactSpelling = true)]
        private static extern uint CompleteAuthToken(CtxtHandle* phContext, SecBufferDesc* pInput);

        [DllImport("secur32.dll", ExactSpelling = true)]
        private static extern uint EncryptMessage(
            CtxtHandle* phContext,
            uint fQOP,
            SecBufferDesc* pMessage,
            uint messageSeqNo);

        [DllImport("secur32.dll", ExactSpelling = true)]
        private static extern uint DecryptMessage(
            CtxtHandle* phContext,
            SecBufferDesc* pMessage,
            uint messageSeqNo,
            uint* pfQOP);

        [DllImport("secur32.dll", ExactSpelling = true)]
        private static extern uint QueryContextAttributesW(
            CtxtHandle* phContext,
            uint ulAttribute,
            void* pBuffer);

        [DllImport("secur32.dll", ExactSpelling = true)]
        private static extern uint MakeSignature(
            CtxtHandle* phContext,
            uint fQOP,
            SecBufferDesc* pMessage,
            uint messageSeqNo);

        [DllImport("secur32.dll", ExactSpelling = true)]
        private static extern uint VerifySignature(
            CtxtHandle* phContext,
            SecBufferDesc* pMessage,
            uint messageSeqNo,
            uint* pfQOP);

        [DllImport("secur32.dll", ExactSpelling = true)]
        private static extern uint FreeContextBuffer(IntPtr pvContextBuffer);

        private readonly bool _isServer;
        private readonly string _package;
        private readonly string? _targetName;
        private readonly NetworkCredential? _credential;
        private readonly ChannelBinding? _binding;
        private readonly ProtectionLevel _requiredProtectionLevel;
        private readonly bool _requireMutualAuthentication;
        private readonly TokenImpersonationLevel _allowedOrRequiredImpersonationLevel;
        private readonly ExtendedProtectionPolicy? _policy;

        private readonly uint _requestedContextFlags;
        private IntPtr _credHandlePtr;
        private IntPtr _ctxHandlePtr;
        private IntPtr _newCtxHandlePtr;
        private bool _hasCredential;
        private bool _hasContext;
        private bool _disposed;
        private uint _contextAttributes;
        private IIdentity _remoteIdentity;
        private byte[]? _tokenBuffer;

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
            _remoteIdentity = EmptyIdentity.Instance;

            uint flags = 0x00000800u; // ISC_REQ_CONNECTION
            if (_requiredProtectionLevel == ProtectionLevel.Sign)
            {
                flags |= ISC_REQ_INTEGRITY_CLIENT;
            }
            else if (_requiredProtectionLevel == ProtectionLevel.EncryptAndSign)
            {
                flags |= ISC_REQ_INTEGRITY_CLIENT | ISC_REQ_CONFIDENTIALITY;
            }
            if (_requireMutualAuthentication)
            {
                flags |= ISC_REQ_MUTUAL_AUTH;
            }
            if (_allowedOrRequiredImpersonationLevel == TokenImpersonationLevel.Identification)
            {
                flags |= ISC_REQ_IDENTIFY;
            }
            else if (_allowedOrRequiredImpersonationLevel == TokenImpersonationLevel.Delegation)
            {
                flags |= ISC_REQ_DELEGATE;
            }
            _requestedContextFlags = flags;
        }

        public NegotiateAuthentication(NegotiateAuthenticationServerOptions serverOptions)
        {
            ArgumentNullException.ThrowIfNull(serverOptions);
            _isServer = true;
            _package = string.IsNullOrEmpty(serverOptions.Package) ? "Negotiate" : serverOptions.Package;
            _credential = serverOptions.Credential;
            _targetName = null;
            _binding = serverOptions.Binding ?? serverOptions.Policy?.CustomChannelBinding;
            _requiredProtectionLevel = serverOptions.RequiredProtectionLevel;
            _requireMutualAuthentication = false;
            _allowedOrRequiredImpersonationLevel = serverOptions.RequiredImpersonationLevel;
            _policy = serverOptions.Policy;
            _remoteIdentity = EmptyIdentity.Instance;

            uint flags = 0x00000800u;
            if (_requiredProtectionLevel == ProtectionLevel.Sign)
            {
                flags |= ASC_REQ_INTEGRITY_SERVER;
            }
            else if (_requiredProtectionLevel == ProtectionLevel.EncryptAndSign)
            {
                flags |= ASC_REQ_INTEGRITY_SERVER | ASC_REQ_CONFIDENTIALITY;
            }
            if (serverOptions.RequiredImpersonationLevel == TokenImpersonationLevel.Identification)
            {
                flags |= ASC_REQ_IDENTIFY;
            }
            if (serverOptions.Policy is not null)
            {
                if (serverOptions.Policy.PolicyEnforcement == PolicyEnforcement.WhenSupported)
                {
                    flags |= ASC_REQ_ALLOW_MISSING_BINDINGS;
                }
                if (serverOptions.Policy.PolicyEnforcement != PolicyEnforcement.Never &&
                    serverOptions.Policy.ProtectionScenario == ProtectionScenario.TrustedProxy)
                {
                    flags |= ASC_REQ_PROXY_BINDINGS;
                }
            }
            _requestedContextFlags = flags;
        }

        public bool IsAuthenticated { get; private set; }
        public ProtectionLevel ProtectionLevel { get; private set; }
        public bool IsSigned
        {
            get
            {
                uint integrity = _isServer ? ASC_REQ_INTEGRITY_SERVER : ISC_RET_INTEGRITY_CLIENT;
                return IsAuthenticated && (_contextAttributes & integrity) != 0;
            }
        }
        public bool IsEncrypted => IsAuthenticated && (_contextAttributes & CONTEXT_CONFIDENTIALITY) != 0;
        public bool IsMutuallyAuthenticated => IsAuthenticated && (_contextAttributes & CONTEXT_MUTUAL_AUTH) != 0;
        public bool IsServer => _isServer;
        public string Package => _package;
        public string? TargetName => _targetName;
        public IIdentity RemoteIdentity => _remoteIdentity;
        public TokenImpersonationLevel ImpersonationLevel
        {
            get
            {
                if (!IsAuthenticated) return TokenImpersonationLevel.None;
                if ((_contextAttributes & CONTEXT_DELEGATE) != 0 && !string.Equals(_package, "NTLM", StringComparison.OrdinalIgnoreCase))
                    return TokenImpersonationLevel.Delegation;
                uint identify = _isServer ? ASC_REQ_IDENTIFY : ISC_REQ_IDENTIFY;
                return (_contextAttributes & identify) != 0
                    ? TokenImpersonationLevel.Identification
                    : TokenImpersonationLevel.Impersonation;
            }
        }

        public byte[]? GetOutgoingBlob(ReadOnlySpan<byte> incomingBlob, out NegotiateAuthenticationStatusCode statusCode)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (_policy is { PolicyEnforcement: PolicyEnforcement.Always } && _binding is null && incomingBlob.IsEmpty)
            {
                statusCode = NegotiateAuthenticationStatusCode.BadBinding;
                return null;
            }

            try
            {
                if (!_hasCredential)
                {
                    if (!AcquireCredential())
                    {
                        statusCode = NegotiateAuthenticationStatusCode.GenericFailure;
                        return null;
                    }
                }

                if (_credHandlePtr == IntPtr.Zero)
                {
                    _credHandlePtr = AllocZeroHandle();
                }
                if (_ctxHandlePtr == IntPtr.Zero)
                {
                    _ctxHandlePtr = AllocZeroHandle();
                }
                if (_newCtxHandlePtr == IntPtr.Zero)
                {
                    _newCtxHandlePtr = AllocZeroHandle();
                }
                ZeroHandle(_newCtxHandlePtr);

                byte[] incoming = new byte[incomingBlob.Length];
                incomingBlob.CopyTo(incoming);

                const int maxToken = 131072;
                if (_tokenBuffer == null)
                {
                    _tokenBuffer = new byte[maxToken];
                }
                IntPtr outPtr = Marshal.AllocHGlobal(maxToken);
                try
                {
                    SecBuffer outToken;
                    outToken.cbBuffer = maxToken;
                    outToken.BufferType = SECBUFFER_TOKEN;
                    outToken.pvBuffer = outPtr;
                    SecBufferDesc outDesc;
                    outDesc.ulVersion = SECBUFFER_VERSION;
                    outDesc.cBuffers = 1;
                    outDesc.pBuffers = (IntPtr)(&outToken);

                    SecBuffer inToken;
                    SecBufferDesc inDesc;
                    SecBufferDesc* pInDesc = null;
                    bool hasInput = incoming.Length > 0;
                    fixed (byte* inPtr = incoming)
                    {
                        if (hasInput)
                        {
                            inToken.cbBuffer = incoming.Length;
                            inToken.BufferType = SECBUFFER_TOKEN;
                            inToken.pvBuffer = (IntPtr)inPtr;
                            inDesc.ulVersion = SECBUFFER_VERSION;
                            inDesc.cBuffers = 1;
                            inDesc.pBuffers = (IntPtr)(&inToken);
                            pInDesc = &inDesc;
                        }

                        uint contextAttr = 0;
                        long expiry = 0;
                        uint status;
                        CtxtHandle* oldCtx = _hasContext ? (CtxtHandle*)_ctxHandlePtr : null;
                        CtxtHandle* newCtx = (CtxtHandle*)_newCtxHandlePtr;
                        bool firstTime = !_hasContext;

                        if (!_isServer)
                        {
                            status = InitializeSecurityContextW(
                                (CredHandle*)_credHandlePtr,
                                oldCtx,
                                _targetName,
                                _requestedContextFlags,
                                0,
                                SECURITY_NETWORK_DREP,
                                pInDesc,
                                0,
                                newCtx,
                                &outDesc,
                                &contextAttr,
                                out expiry);
                        }
                        else
                        {
                            status = AcceptSecurityContext(
                                (CredHandle*)_credHandlePtr,
                                oldCtx,
                                pInDesc,
                                _requestedContextFlags,
                                SECURITY_NETWORK_DREP,
                                newCtx,
                                &outDesc,
                                &contextAttr,
                                out expiry);

                            if (status == SEC_E_INVALID_HANDLE && oldCtx == null && hasInput)
                            {
                                status = SEC_E_INVALID_TOKEN;
                            }
                        }

                        _contextAttributes = contextAttr;
                        if (HandleNonZero((IntPtr)newCtx))
                        {
                            CtxtHandle current = * (CtxtHandle*)_ctxHandlePtr;
                            bool sameContext = _hasContext && current.dwLower == newCtx->dwLower && current.dwUpper == newCtx->dwUpper;
                            if (_hasContext && !sameContext)
                            {
                                DeleteSecurityContext((CtxtHandle*)_ctxHandlePtr);
                            }
                            if (!sameContext)
                            {
                                *(CtxtHandle*)_ctxHandlePtr = *newCtx;
                            }
                            *(CtxtHandle*)_newCtxHandlePtr = default;
                            _hasContext = true;
                        }

                        int resultLen = outToken.cbBuffer;
                        if (resultLen < 0 || resultLen > maxToken)
                        {
                            resultLen = 0;
                        }

                        if (!_isServer && status == SEC_I_COMPLETE_NEEDED)
                        {
                            status = CompleteAuthToken((CtxtHandle*)_ctxHandlePtr, &outDesc);
                            if (status == SEC_E_OK)
                            {
                                resultLen = 0;
                            }
                        }
                        else if (status == SEC_I_COMPLETE_AND_CONTINUE)
                        {
                            status = CompleteAuthToken((CtxtHandle*)_ctxHandlePtr, &outDesc);
                            if (status == SEC_E_OK)
                            {
                                status = SEC_I_CONTINUE_NEEDED;
                            }
                        }

                        if (status == SEC_E_OK || (_isServer && status == SEC_I_COMPLETE_NEEDED))
                        {
                            IsAuthenticated = true;
                            UpdateProtectionLevel(contextAttr);
                            UpdateRemoteIdentity();
                        }

                        byte[]? result = null;
                        if (resultLen > 0 &&
                            (status == SEC_E_OK || status == SEC_I_CONTINUE_NEEDED || status == SEC_I_COMPLETE_NEEDED || status == SEC_I_COMPLETE_AND_CONTINUE))
                        {
                            Buffer.BlockCopy(_tokenBuffer, 0, _tokenBuffer, 0, 0);
                            Marshal.Copy(outPtr, _tokenBuffer, 0, resultLen);
                            result = new byte[resultLen];
                            Buffer.BlockCopy(_tokenBuffer, 0, result, 0, resultLen);
                        }

                        if (firstTime)
                        {
                            _hasCredential = true;
                        }

                        statusCode = MapStatus(status);
                        if (statusCode == NegotiateAuthenticationStatusCode.Completed && IsAuthenticated && resultLen > 0)
                        {
                            // Final token may still be sent to the peer.
                        }
                        return result;
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(outPtr);
                }
            }
            catch
            {
                statusCode = NegotiateAuthenticationStatusCode.GenericFailure;
                return null;
            }
        }

        private bool AcquireCredential()
        {
            if (_credHandlePtr == IntPtr.Zero)
            {
                _credHandlePtr = AllocZeroHandle();
            }
            ZeroHandle(_credHandlePtr);

            IntPtr authData = IntPtr.Zero;
            IntPtr userPtr = IntPtr.Zero;
            IntPtr domainPtr = IntPtr.Zero;
            IntPtr passPtr = IntPtr.Zero;
            try
            {
                if (_credential != null && !string.IsNullOrEmpty(_credential.UserName))
                {
                    userPtr = Marshal.StringToHGlobalUni(_credential.UserName);
                    domainPtr = Marshal.StringToHGlobalUni(_credential.Domain ?? string.Empty);
                    passPtr = Marshal.StringToHGlobalUni(_credential.Password ?? string.Empty);
                    AuthIdentityW identity;
                    identity.Flags = 2; // SEC_WINNT_AUTH_IDENTITY_UNICODE
                    identity.User = userPtr;
                    identity.UserLength = (uint)_credential.UserName.Length;
                    identity.Domain = domainPtr;
                    identity.DomainLength = (uint)(_credential.Domain?.Length ?? 0);
                    identity.Password = passPtr;
                    identity.PasswordLength = (uint)(_credential.Password?.Length ?? 0);
                    authData = Marshal.AllocHGlobal(Marshal.SizeOf<AuthIdentityW>());
                    Marshal.StructureToPtr(identity, authData, false);
                }

                uint use = _isServer ? SECPKG_CRED_INBOUND : SECPKG_CRED_OUTBOUND;
                long expiry;
                uint status = AcquireCredentialsHandleW(
                    null,
                    _package,
                    use,
                    IntPtr.Zero,
                    authData,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    (CredHandle*)_credHandlePtr,
                    out expiry);
                if (status != SEC_E_OK)
                {
                    _hasCredential = false;
                    return false;
                }
                _hasCredential = true;
                return true;
            }
            finally
            {
                if (authData != IntPtr.Zero) Marshal.FreeHGlobal(authData);
                if (userPtr != IntPtr.Zero) Marshal.FreeHGlobal(userPtr);
                if (domainPtr != IntPtr.Zero) Marshal.FreeHGlobal(domainPtr);
                if (passPtr != IntPtr.Zero) Marshal.FreeHGlobal(passPtr);
            }
        }

        private void UpdateProtectionLevel(uint attrs)
        {
            if ((attrs & CONTEXT_CONFIDENTIALITY) != 0)
            {
                ProtectionLevel = ProtectionLevel.EncryptAndSign;
            }
            else
            {
                uint integrity = _isServer ? ASC_REQ_INTEGRITY_SERVER : ISC_RET_INTEGRITY_CLIENT;
                ProtectionLevel = (attrs & integrity) != 0 ? ProtectionLevel.Sign : ProtectionLevel.None;
            }
        }

        private void UpdateRemoteIdentity()
        {
            string? name = null;
            if (_isServer)
            {
                SecPkgContextNamesW names = default;
                uint st = QueryContextAttributesW((CtxtHandle*)_ctxHandlePtr, SECPKG_ATTR_NAMES, &names);
                if (st == SEC_E_OK && names.sUserName != IntPtr.Zero)
                {
                    name = Marshal.PtrToStringUni(names.sUserName);
                    FreeContextBuffer(names.sUserName);
                }
            }
            else
            {
                name = _targetName;
            }
            _remoteIdentity = new NegotiateIdentity(name ?? string.Empty, _package, IsAuthenticated);
        }

        private static NegotiateAuthenticationStatusCode MapStatus(uint status)
        {
            switch (status)
            {
                case SEC_E_OK:
                    return NegotiateAuthenticationStatusCode.Completed;
                case SEC_I_CONTINUE_NEEDED:
                case SEC_I_COMPLETE_AND_CONTINUE:
                case SEC_I_COMPLETE_NEEDED:
                    return NegotiateAuthenticationStatusCode.ContinueNeeded;
                case SEC_E_INVALID_TOKEN:
                case SEC_E_ILLEGAL_MESSAGE:
                case SEC_E_INCOMPLETE_MESSAGE:
                    return NegotiateAuthenticationStatusCode.InvalidToken;
                case SEC_E_LOGON_DENIED:
                case SEC_E_UNKNOWN_CREDENTIALS:
                case SEC_E_NO_CREDENTIALS:
                    return NegotiateAuthenticationStatusCode.UnknownCredentials;
                case SEC_E_MESSAGE_ALTERED:
                    return NegotiateAuthenticationStatusCode.MessageAltered;
                case SEC_E_OUT_OF_SEQUENCE:
                    return NegotiateAuthenticationStatusCode.OutOfSequence;
                case SEC_E_CONTEXT_EXPIRED:
                    return NegotiateAuthenticationStatusCode.ContextExpired;
                case SEC_E_QOP_NOT_SUPPORTED:
                    return NegotiateAuthenticationStatusCode.QopNotSupported;
                case SEC_E_TARGET_UNKNOWN:
                    return NegotiateAuthenticationStatusCode.TargetUnknown;
                case SEC_E_SECPKG_NOT_FOUND:
                case SEC_E_UNSUPPORTED_FUNCTION:
                    return NegotiateAuthenticationStatusCode.Unsupported;
                case SEC_E_NO_AUTHENTICATING_AUTHORITY:
                case SEC_E_INCOMPLETE_CREDENTIALS:
                    return NegotiateAuthenticationStatusCode.InvalidCredentials;
                case SEC_E_CERT_EXPIRED:
                    return NegotiateAuthenticationStatusCode.CredentialsExpired;
                default:
                    return NegotiateAuthenticationStatusCode.GenericFailure;
            }
        }

        public string? GetOutgoingBlob(string? incomingBlob, out NegotiateAuthenticationStatusCode statusCode)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            byte[]? incomingBytes = null;
            if (!string.IsNullOrEmpty(incomingBlob))
            {
                try
                {
                    incomingBytes = Convert.FromBase64String(incomingBlob);
                }
                catch (FormatException)
                {
                    statusCode = NegotiateAuthenticationStatusCode.InvalidToken;
                    return null;
                }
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
            isEncrypted = false;

            if (!IsAuthenticated || _ctxHandlePtr == IntPtr.Zero)
            {
                return NegotiateAuthenticationStatusCode.GenericFailure;
            }

            SecPkgContextSizes sizes = default;
            uint qs = QueryContextAttributesW((CtxtHandle*)_ctxHandlePtr, SECPKG_ATTR_SIZES, &sizes);
            if (qs != SEC_E_OK)
            {
                return NegotiateAuthenticationStatusCode.GenericFailure;
            }

            int trailer = (int)sizes.cbSecurityTrailer;
            int block = (int)sizes.cbBlockSize;
            int resultSize = input.Length + trailer + block;
            if (resultSize < 0)
            {
                return NegotiateAuthenticationStatusCode.GenericFailure;
            }
            Span<byte> outputBuffer = outputWriter.GetSpan(resultSize);
            input.CopyTo(outputBuffer.Slice(trailer, input.Length));

            fixed (byte* outputPtr = outputBuffer)
            {
                SecBuffer* buffers = stackalloc SecBuffer[3];
                buffers[0].BufferType = SECBUFFER_TOKEN;
                buffers[0].pvBuffer = (IntPtr)outputPtr;
                buffers[0].cbBuffer = trailer;
                buffers[1].BufferType = SECBUFFER_DATA;
                buffers[1].pvBuffer = (IntPtr)(outputPtr + trailer);
                buffers[1].cbBuffer = input.Length;
                buffers[2].BufferType = SECBUFFER_PADDING;
                buffers[2].pvBuffer = (IntPtr)(outputPtr + trailer + input.Length);
                buffers[2].cbBuffer = block;

                SecBufferDesc desc;
                desc.ulVersion = SECBUFFER_VERSION;
                desc.cBuffers = 3;
                desc.pBuffers = (IntPtr)buffers;

                uint qop = requestEncryption ? 0u : SECQOP_WRAP_NO_ENCRYPT;
                uint status = EncryptMessage((CtxtHandle*)_ctxHandlePtr, qop, &desc, 0);
                if (status != SEC_E_OK)
                {
                    isEncrypted = false;
                    return MapWrapStatus(status);
                }

                int tokenLen = buffers[0].cbBuffer;
                int dataLen = buffers[1].cbBuffer;
                int paddingLen = buffers[2].cbBuffer;
                int total = tokenLen + dataLen + paddingLen;
                if (tokenLen < 0 || dataLen < 0 || paddingLen < 0 || total > resultSize)
                {
                    isEncrypted = false;
                    return NegotiateAuthenticationStatusCode.GenericFailure;
                }

                if (tokenLen != trailer)
                {
                    outputBuffer.Slice(trailer, dataLen).CopyTo(outputBuffer.Slice(tokenLen, dataLen));
                }
                if (tokenLen != trailer || paddingLen != block)
                {
                    outputBuffer.Slice(trailer + input.Length, paddingLen).CopyTo(
                        outputBuffer.Slice(tokenLen + dataLen, paddingLen));
                }

                outputWriter.Advance(total);
                isEncrypted = requestEncryption;
                return NegotiateAuthenticationStatusCode.Completed;
            }
        }

        public NegotiateAuthenticationStatusCode Unwrap(
            ReadOnlySpan<byte> input,
            IBufferWriter<byte> outputWriter,
            out bool wasEncrypted)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentNullException.ThrowIfNull(outputWriter);
            wasEncrypted = false;

            if (!IsAuthenticated || _ctxHandlePtr == IntPtr.Zero)
            {
                return NegotiateAuthenticationStatusCode.GenericFailure;
            }
            if (input.IsEmpty)
            {
                return NegotiateAuthenticationStatusCode.InvalidToken;
            }

            Span<byte> outputBuffer = outputWriter.GetSpan(input.Length).Slice(0, input.Length);
            input.CopyTo(outputBuffer);
            NegotiateAuthenticationStatusCode statusCode =
                UnwrapInPlace(outputBuffer, out int unwrappedOffset, out int unwrappedLength, out wasEncrypted);
            if (statusCode == NegotiateAuthenticationStatusCode.Completed)
            {
                if (unwrappedOffset > 0)
                {
                    outputBuffer.Slice(unwrappedOffset, unwrappedLength).CopyTo(outputBuffer);
                }
                outputWriter.Advance(unwrappedLength);
            }
            return statusCode;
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

            if (!IsAuthenticated || _ctxHandlePtr == IntPtr.Zero)
            {
                return NegotiateAuthenticationStatusCode.GenericFailure;
            }
            if (input.IsEmpty)
            {
                return NegotiateAuthenticationStatusCode.InvalidToken;
            }

            fixed (byte* inputPtr = input)
            {
                SecBuffer* buffers = stackalloc SecBuffer[2];
                buffers[0].BufferType = SECBUFFER_STREAM;
                buffers[0].pvBuffer = (IntPtr)inputPtr;
                buffers[0].cbBuffer = input.Length;
                buffers[1].BufferType = SECBUFFER_DATA;
                buffers[1].pvBuffer = IntPtr.Zero;
                buffers[1].cbBuffer = 0;

                SecBufferDesc desc;
                desc.ulVersion = SECBUFFER_VERSION;
                desc.cBuffers = 2;
                desc.pBuffers = (IntPtr)buffers;

                uint qop = 0;
                uint status = DecryptMessage((CtxtHandle*)_ctxHandlePtr, &desc, 0, &qop);
                if (status != SEC_E_OK)
                {
                    return MapUnwrapStatus(status);
                }
                if (buffers[1].BufferType != SECBUFFER_DATA)
                {
                    return NegotiateAuthenticationStatusCode.InvalidToken;
                }

                wasEncrypted = qop != SECQOP_WRAP_NO_ENCRYPT;
                byte* dataPtr = (byte*)buffers[1].pvBuffer;
                if (dataPtr == null || dataPtr < inputPtr ||
                    dataPtr + buffers[1].cbBuffer > inputPtr + input.Length)
                {
                    return NegotiateAuthenticationStatusCode.InvalidToken;
                }
                unwrappedOffset = (int)(dataPtr - inputPtr);
                unwrappedLength = buffers[1].cbBuffer;
                return NegotiateAuthenticationStatusCode.Completed;
            }
        }

        public void ComputeIntegrityCheck(ReadOnlySpan<byte> message, IBufferWriter<byte> signatureWriter)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentNullException.ThrowIfNull(signatureWriter);

            if (!IsAuthenticated || _ctxHandlePtr == IntPtr.Zero)
            {
                throw new InvalidOperationException("The Negotiate authentication context is not established.");
            }
            SecPkgContextSizes sizes = default;
            uint qs = QueryContextAttributesW((CtxtHandle*)_ctxHandlePtr, SECPKG_ATTR_SIZES, &sizes);
            if (qs != SEC_E_OK)
            {
                throw new InvalidOperationException("Could not query Negotiate security context sizes.");
            }

            Span<byte> signatureBuffer = signatureWriter.GetSpan((int)sizes.cbMaxSignature);
            byte[] messageCopy = new byte[message.Length];
            message.CopyTo(messageCopy);
            fixed (byte* messagePtr = messageCopy)
            fixed (byte* signaturePtr = signatureBuffer)
            {
                SecBuffer* buffers = stackalloc SecBuffer[2];
                buffers[0].BufferType = SECBUFFER_TOKEN;
                buffers[0].pvBuffer = (IntPtr)signaturePtr;
                buffers[0].cbBuffer = (int)sizes.cbMaxSignature;
                buffers[1].BufferType = SECBUFFER_DATA;
                buffers[1].pvBuffer = (IntPtr)messagePtr;
                buffers[1].cbBuffer = message.Length;

                SecBufferDesc desc;
                desc.ulVersion = SECBUFFER_VERSION;
                desc.cBuffers = 2;
                desc.pBuffers = (IntPtr)buffers;

                uint status = MakeSignature((CtxtHandle*)_ctxHandlePtr, 0, &desc, 0);
                if (status != SEC_E_OK)
                {
                    throw new InvalidOperationException("MakeSignature failed with status 0x" + status.ToString("X8") + ".");
                }
                signatureWriter.Advance(buffers[0].cbBuffer);
            }
        }

        public bool VerifyIntegrityCheck(ReadOnlySpan<byte> message, ReadOnlySpan<byte> signature)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!IsAuthenticated || _ctxHandlePtr == IntPtr.Zero)
            {
                return false;
            }
            if (signature.IsEmpty)
            {
                return false;
            }

            byte[] messageCopy = new byte[message.Length];
            message.CopyTo(messageCopy);
            byte[] signatureCopy = new byte[signature.Length];
            signature.CopyTo(signatureCopy);
            fixed (byte* messagePtr = messageCopy)
            fixed (byte* signaturePtr = signatureCopy)
            {
                SecBuffer* buffers = stackalloc SecBuffer[2];
                buffers[0].BufferType = SECBUFFER_TOKEN;
                buffers[0].pvBuffer = (IntPtr)signaturePtr;
                buffers[0].cbBuffer = signature.Length;
                buffers[1].BufferType = SECBUFFER_DATA;
                buffers[1].pvBuffer = (IntPtr)messagePtr;
                buffers[1].cbBuffer = message.Length;

                SecBufferDesc desc;
                desc.ulVersion = SECBUFFER_VERSION;
                desc.cBuffers = 2;
                desc.pBuffers = (IntPtr)buffers;

                uint qop = 0;
                uint status = VerifySignature((CtxtHandle*)_ctxHandlePtr, &desc, 0, &qop);
                return status == SEC_E_OK;
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            if (_ctxHandlePtr != IntPtr.Zero && _hasContext)
            {
                DeleteSecurityContext((CtxtHandle*)_ctxHandlePtr);
            }
            if (_credHandlePtr != IntPtr.Zero && _hasCredential)
            {
                FreeCredentialsHandle((CredHandle*)_credHandlePtr);
            }
            if (_newCtxHandlePtr != IntPtr.Zero) Marshal.FreeHGlobal(_newCtxHandlePtr);
            if (_ctxHandlePtr != IntPtr.Zero) Marshal.FreeHGlobal(_ctxHandlePtr);
            if (_credHandlePtr != IntPtr.Zero) Marshal.FreeHGlobal(_credHandlePtr);
            _newCtxHandlePtr = IntPtr.Zero;
            _ctxHandlePtr = IntPtr.Zero;
            _credHandlePtr = IntPtr.Zero;
            _hasContext = false;
            _hasCredential = false;
            _tokenBuffer = null;
            _contextAttributes = 0;
            IsAuthenticated = false;
            ProtectionLevel = ProtectionLevel.None;
            _remoteIdentity = EmptyIdentity.Instance;
        }

        private static NegotiateAuthenticationStatusCode MapWrapStatus(uint status)
        {
            return status switch
            {
                SEC_E_CONTEXT_EXPIRED => NegotiateAuthenticationStatusCode.ContextExpired,
                SEC_E_QOP_NOT_SUPPORTED => NegotiateAuthenticationStatusCode.QopNotSupported,
                _ => NegotiateAuthenticationStatusCode.GenericFailure,
            };
        }

        private static NegotiateAuthenticationStatusCode MapUnwrapStatus(uint status)
        {
            return status switch
            {
                SEC_E_MESSAGE_ALTERED => NegotiateAuthenticationStatusCode.MessageAltered,
                SEC_E_OUT_OF_SEQUENCE => NegotiateAuthenticationStatusCode.OutOfSequence,
                SEC_E_CONTEXT_EXPIRED => NegotiateAuthenticationStatusCode.ContextExpired,
                _ => NegotiateAuthenticationStatusCode.InvalidToken,
            };
        }

        private static IntPtr AllocZeroHandle()
        {
            IntPtr p = Marshal.AllocHGlobal(sizeof(CredHandle));
            ZeroHandle(p);
            return p;
        }

        private static void ZeroHandle(IntPtr p)
        {
            Marshal.WriteIntPtr(p, IntPtr.Zero);
            Marshal.WriteIntPtr(new IntPtr(p.ToInt64() + IntPtr.Size), IntPtr.Zero);
        }

        private static bool HandleNonZero(IntPtr p)
        {
            return Marshal.ReadIntPtr(p, 0) != IntPtr.Zero ||
                   Marshal.ReadIntPtr(p, IntPtr.Size) != IntPtr.Zero;
        }
    }
}
