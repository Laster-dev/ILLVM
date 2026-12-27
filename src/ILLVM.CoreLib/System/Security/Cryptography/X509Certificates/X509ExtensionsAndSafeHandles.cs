// X509ExtensionsAndSafeHandles.cs
// Target: .NET 11, #nullable enable, ILLVM.CoreLib (Zero-Reflection, Zero-Boxing)

#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace System.Security.Cryptography.X509Certificates
{
    internal static class DerHelper
    {
        public static byte[] WrapTlv(byte tag, ReadOnlySpan<byte> content)
        {
            int len = content.Length;
            int lenBytes = len < 0x80 ? 1 : (len <= 0xFF ? 2 : (len <= 0xFFFF ? 3 : 4));
            byte[] res = new byte[1 + lenBytes + len];
            res[0] = tag;
            if (len < 0x80)
            {
                res[1] = (byte)len;
            }
            else if (len <= 0xFF)
            {
                res[1] = 0x81;
                res[2] = (byte)len;
            }
            else if (len <= 0xFFFF)
            {
                res[1] = 0x82;
                res[2] = (byte)(len >> 8);
                res[3] = (byte)len;
            }
            else
            {
                res[1] = 0x83;
                res[2] = (byte)(len >> 16);
                res[3] = (byte)(len >> 8);
                res[4] = (byte)len;
            }
            content.CopyTo(res.AsSpan(1 + lenBytes));
            return res;
        }

        public static byte[] EncodeOid(string oid)
        {
            string[] parts = oid.Split('.');
            using var ms = new MemoryStream();
            int first = int.Parse(parts[0]) * 40 + int.Parse(parts[1]);
            WriteBase128(ms, (uint)first);
            for (int i = 2; i < parts.Length; i++)
                WriteBase128(ms, uint.Parse(parts[i]));
            return WrapTlv(0x06, ms.ToArray());
        }

        private static void WriteBase128(MemoryStream ms, uint val)
        {
            Span<byte> buf = stackalloc byte[5];
            int idx = 4;
            buf[idx] = (byte)(val & 0x7F);
            val >>= 7;
            while (val > 0)
            {
                buf[--idx] = (byte)((val & 0x7F) | 0x80);
                val >>= 7;
            }
            ms.Write(buf.Slice(idx));
        }

        public static bool TryReadTlv(ReadOnlySpan<byte> data, ref int offset, out byte tag, out ReadOnlySpan<byte> value, out ReadOnlySpan<byte> fullTlv)
        {
            tag = 0; value = default; fullTlv = default;
            if (offset >= data.Length) return false;
            int start = offset;
            tag = data[offset++];
            if (offset >= data.Length) return false;
            byte l = data[offset++];
            int len;
            if ((l & 0x80) == 0)
            {
                len = l;
            }
            else
            {
                int count = l & 0x7F;
                if (count == 0 || count > 4 || offset + count > data.Length) return false;
                len = 0;
                for (int i = 0; i < count; i++) len = (len << 8) | data[offset++];
            }
            if (len < 0 || offset + len > data.Length) return false;
            value = data.Slice(offset, len);
            offset += len;
            fullTlv = data.Slice(start, offset - start);
            return true;
        }

        public static string DecodeOid(ReadOnlySpan<byte> value)
        {
            if (value.IsEmpty) return string.Empty;
            var sb = new StringBuilder();
            byte b0 = value[0];
            sb.Append(b0 / 40).Append('.').Append(b0 % 40);
            uint acc = 0;
            for (int i = 1; i < value.Length; i++)
            {
                byte b = value[i];
                acc = (acc << 7) | (uint)(b & 0x7F);
                if ((b & 0x80) == 0)
                {
                    sb.Append('.').Append(acc);
                    acc = 0;
                }
            }
            return sb.ToString();
        }
    }

    public sealed partial class X509AuthorityInformationAccessExtension : X509Extension
    {
        private const string AuthorityInformationAccessOid = "1.3.6.1.5.5.7.1.1";
        private const string CaIssuersOid = "1.3.6.1.5.5.7.48.2";
        private const string OcspOid = "1.3.6.1.5.5.7.48.1";

        private string[]? _caIssuersUris;
        private string[]? _ocspUris;
        private bool _decoded;

        public X509AuthorityInformationAccessExtension()
            : base(AuthorityInformationAccessOid, Array.Empty<byte>(), critical: false)
        {
            _caIssuersUris = Array.Empty<string>();
            _ocspUris = Array.Empty<string>();
            _decoded = true;
        }

        public X509AuthorityInformationAccessExtension(AsnEncodedData encodedExtension, bool critical)
            : base(encodedExtension.Oid ?? new Oid(AuthorityInformationAccessOid), encodedExtension.RawData, critical)
        {
            Oid = new Oid(AuthorityInformationAccessOid);
        }

        public X509AuthorityInformationAccessExtension(
            IEnumerable<string>? caIssuersUris,
            IEnumerable<string>? ocspUris,
            bool critical)
            : base(AuthorityInformationAccessOid, Encode(caIssuersUris, ocspUris), critical)
        {
            _caIssuersUris = CopyToArray(caIssuersUris);
            _ocspUris = CopyToArray(ocspUris);
            _decoded = true;
        }

        public override void CopyFrom(AsnEncodedData asnEncodedData)
        {
            ArgumentNullException.ThrowIfNull(asnEncodedData);
            base.CopyFrom(asnEncodedData);
            Oid = new Oid(AuthorityInformationAccessOid);
            _decoded = false;
            _caIssuersUris = null;
            _ocspUris = null;
        }

        public IEnumerable<string> EnumerateCAIssuersUris()
        {
            EnsureDecoded();
            return _caIssuersUris!;
        }

        public IEnumerable<string> EnumerateOCSPUris()
        {
            EnsureDecoded();
            return _ocspUris!;
        }

        private void EnsureDecoded()
        {
            if (_decoded)
            {
                return;
            }

            List<string>? caIssuers = null;
            List<string>? ocsp = null;

            ReadOnlySpan<byte> raw = RawData;
            if (!raw.IsEmpty)
            {
                int rootOff = 0;
                if (DerHelper.TryReadTlv(raw, ref rootOff, out byte rootTag, out ReadOnlySpan<byte> seqBytes, out _) && rootTag == 0x30)
                {
                    int seqOff = 0;
                    while (DerHelper.TryReadTlv(seqBytes, ref seqOff, out byte descTag, out ReadOnlySpan<byte> descBytes, out _))
                    {
                        if (descTag != 0x30) continue;
                        int descOff = 0;
                        if (DerHelper.TryReadTlv(descBytes, ref descOff, out byte oidTag, out ReadOnlySpan<byte> oidBytes, out _) && oidTag == 0x06)
                        {
                            string method = DerHelper.DecodeOid(oidBytes);
                            if (DerHelper.TryReadTlv(descBytes, ref descOff, out byte locTag, out ReadOnlySpan<byte> locBytes, out _) && locTag == 0x86)
                            {
                                string uri = Encoding.ASCII.GetString(locBytes);
                                if (string.Equals(method, CaIssuersOid, StringComparison.Ordinal))
                                {
                                    caIssuers ??= new List<string>();
                                    caIssuers.Add(uri);
                                }
                                else if (string.Equals(method, OcspOid, StringComparison.Ordinal))
                                {
                                    ocsp ??= new List<string>();
                                    ocsp.Add(uri);
                                }
                            }
                        }
                    }
                }
            }

            _caIssuersUris = caIssuers is { Count: > 0 } ? caIssuers.ToArray() : Array.Empty<string>();
            _ocspUris = ocsp is { Count: > 0 } ? ocsp.ToArray() : Array.Empty<string>();
            _decoded = true;
        }

        private static byte[] Encode(IEnumerable<string>? caIssuersUris, IEnumerable<string>? ocspUris)
        {
            using var ms = new MemoryStream();
            WriteAccessDescriptions(ms, CaIssuersOid, caIssuersUris);
            WriteAccessDescriptions(ms, OcspOid, ocspUris);
            return DerHelper.WrapTlv(0x30, ms.ToArray());
        }

        private static void WriteAccessDescriptions(MemoryStream ms, string methodOid, IEnumerable<string>? uris)
        {
            if (uris is null) return;
            byte[] oidTlv = DerHelper.EncodeOid(methodOid);
            foreach (string uri in uris)
            {
                if (uri is null) continue;
                byte[] uriTlv = DerHelper.WrapTlv(0x86, Encoding.ASCII.GetBytes(uri));
                byte[] inner = new byte[oidTlv.Length + uriTlv.Length];
                oidTlv.CopyTo(inner, 0);
                uriTlv.CopyTo(inner, oidTlv.Length);
                ms.Write(DerHelper.WrapTlv(0x30, inner));
            }
        }

        private static string[] CopyToArray(IEnumerable<string>? source)
        {
            if (source is null)
            {
                return Array.Empty<string>();
            }

            if (source is string[] arr)
            {
                return arr.Length == 0 ? Array.Empty<string>() : (string[])arr.Clone();
            }

            var list = new List<string>();
            foreach (string item in source)
            {
                if (item is not null)
                {
                    list.Add(item);
                }
            }

            return list.Count == 0 ? Array.Empty<string>() : list.ToArray();
        }
    }

    public sealed partial class X509AuthorityKeyIdentifierExtension : X509Extension
    {
        private const string AuthorityKeyIdentifierOid = "2.5.29.35";

        private byte[]? _keyIdentifier;
        private X500DistinguishedName? _namedIssuer;
        private byte[]? _rawIssuer;
        private byte[]? _serialNumber;
        private bool _decoded;

        public X509AuthorityKeyIdentifierExtension()
            : base(AuthorityKeyIdentifierOid, Array.Empty<byte>(), critical: false)
        {
            _decoded = true;
        }

        public X509AuthorityKeyIdentifierExtension(AsnEncodedData encodedExtension, bool critical)
            : base(encodedExtension.Oid ?? new Oid(AuthorityKeyIdentifierOid), encodedExtension.RawData, critical)
        {
            Oid = new Oid(AuthorityKeyIdentifierOid);
        }

        public X509AuthorityKeyIdentifierExtension(byte[] rawDer, bool critical)
            : base(AuthorityKeyIdentifierOid, rawDer, critical)
        {
        }

        public ReadOnlyMemory<byte>? KeyIdentifier
        {
            get
            {
                EnsureDecoded();
                return _keyIdentifier is null ? null : new ReadOnlyMemory<byte>(_keyIdentifier);
            }
        }

        public X500DistinguishedName? NamedIssuer
        {
            get
            {
                EnsureDecoded();
                return _namedIssuer;
            }
        }

        public ReadOnlyMemory<byte>? RawIssuer
        {
            get
            {
                EnsureDecoded();
                return _rawIssuer is null ? null : new ReadOnlyMemory<byte>(_rawIssuer);
            }
        }

        public ReadOnlyMemory<byte>? SerialNumber
        {
            get
            {
                EnsureDecoded();
                return _serialNumber is null ? null : new ReadOnlyMemory<byte>(_serialNumber);
            }
        }

        public override void CopyFrom(AsnEncodedData asnEncodedData)
        {
            ArgumentNullException.ThrowIfNull(asnEncodedData);
            base.CopyFrom(asnEncodedData);
            Oid = new Oid(AuthorityKeyIdentifierOid);
            _decoded = false;
            _keyIdentifier = null;
            _namedIssuer = null;
            _rawIssuer = null;
            _serialNumber = null;
        }

        public static X509AuthorityKeyIdentifierExtension CreateFromSubjectKeyIdentifier(
            ReadOnlySpan<byte> subjectKeyIdentifier)
        {
            byte[] keyIdTlv = DerHelper.WrapTlv(0x80, subjectKeyIdentifier);
            return new X509AuthorityKeyIdentifierExtension(DerHelper.WrapTlv(0x30, keyIdTlv), critical: false);
        }

        public static X509AuthorityKeyIdentifierExtension CreateFromIssuerNameAndSerialNumber(
            X500DistinguishedName issuerName,
            ReadOnlySpan<byte> serialNumber)
        {
            ArgumentNullException.ThrowIfNull(issuerName);
            byte[] dirName = DerHelper.WrapTlv(0xA4, issuerName.RawData);
            byte[] genNames = DerHelper.WrapTlv(0xA1, dirName);
            byte[] serialTlv = DerHelper.WrapTlv(0x82, serialNumber);
            byte[] inner = new byte[genNames.Length + serialTlv.Length];
            genNames.CopyTo(inner, 0);
            serialTlv.CopyTo(inner, genNames.Length);
            return new X509AuthorityKeyIdentifierExtension(DerHelper.WrapTlv(0x30, inner), critical: false);
        }

        public static X509AuthorityKeyIdentifierExtension CreateFromCertificate(
            X509Certificate2 certificate,
            X509SubjectKeyIdentifierHashAlgorithm hashAlgorithm,
            bool includeKeyIdentifier)
        {
            ArgumentNullException.ThrowIfNull(certificate);

            if (includeKeyIdentifier)
            {
                byte[] ski = ComputeSubjectKeyIdentifier(certificate, hashAlgorithm);
                return CreateFromSubjectKeyIdentifier(ski);
            }

            byte[] serial = certificate.GetSerialNumber();
            Array.Reverse(serial);
            return CreateFromIssuerNameAndSerialNumber(certificate.IssuerName, serial);
        }

        private static byte[] ComputeSubjectKeyIdentifier(
            X509Certificate2 certificate,
            X509SubjectKeyIdentifierHashAlgorithm hashAlgorithm)
        {
            byte[] raw = certificate.RawData;
            byte[] digest = SHA1.HashData(raw);

            return hashAlgorithm switch
            {
                X509SubjectKeyIdentifierHashAlgorithm.Sha1 => digest,
                X509SubjectKeyIdentifierHashAlgorithm.ShortSha1 => digest.AsSpan(0, 8).ToArray(),
                X509SubjectKeyIdentifierHashAlgorithm.CapiSha1 => digest,
                _ => digest,
            };
        }

        private void EnsureDecoded()
        {
            if (_decoded)
            {
                return;
            }

            ReadOnlySpan<byte> raw = RawData;
            if (!raw.IsEmpty)
            {
                int rootOff = 0;
                if (DerHelper.TryReadTlv(raw, ref rootOff, out byte rootTag, out ReadOnlySpan<byte> seqBytes, out _) && rootTag == 0x30)
                {
                    int seqOff = 0;
                    while (DerHelper.TryReadTlv(seqBytes, ref seqOff, out byte itemTag, out ReadOnlySpan<byte> itemVal, out _))
                    {
                        switch (itemTag)
                        {
                            case 0x80:
                                _keyIdentifier = itemVal.ToArray();
                                break;
                            case 0xA1:
                                int gnOff = 0;
                                if (DerHelper.TryReadTlv(itemVal, ref gnOff, out _, out ReadOnlySpan<byte> dirVal, out _))
                                {
                                    byte[] encoded = dirVal.ToArray();
                                    _rawIssuer = encoded;
                                    try { _namedIssuer = new X500DistinguishedName(encoded); }
                                    catch (CryptographicException) { _namedIssuer = null; }
                                }
                                break;
                            case 0x82:
                                _serialNumber = itemVal.ToArray();
                                break;
                        }
                    }
                }
            }

            _decoded = true;
        }
    }

    public sealed class X509RawDataExtension : X509Extension
    {
        public X509RawDataExtension(Oid oid, ReadOnlySpan<byte> rawData, bool critical)
            : base(oid ?? throw new ArgumentNullException(nameof(oid)), rawData.ToArray(), critical)
        {
        }
    }
}

namespace System.Security.Cryptography
{
    public sealed class Pkcs12LoaderLimits
    {
        private bool _ignorePrivateKeys;
        private bool _ignoreEncryptedAuthSafes;
        private bool _preserveUnknownCertificateAttributes;
        private int _macIterationLimit = 600_000;
        private int _individualKdfIterationLimit = 600_000;
        private int _totalKdfIterationLimit = 2_000_000;
        private int? _maxCertificates = 10_000;
        private int? _maxKeys = 1_000;

        public Pkcs12LoaderLimits()
        {
        }

        private Pkcs12LoaderLimits(bool isReadOnly, bool dangerousNoLimits)
        {
            IsReadOnly = isReadOnly;
            if (dangerousNoLimits)
            {
                _macIterationLimit = int.MaxValue;
                _individualKdfIterationLimit = int.MaxValue;
                _totalKdfIterationLimit = int.MaxValue;
                _maxCertificates = null;
                _maxKeys = null;
            }
        }

        public static Pkcs12LoaderLimits Defaults { get; } = new Pkcs12LoaderLimits(isReadOnly: true, dangerousNoLimits: false);

        public static Pkcs12LoaderLimits DangerousNoLimits { get; } = new Pkcs12LoaderLimits(isReadOnly: true, dangerousNoLimits: true);

        public bool IsReadOnly { get; }

        public bool IgnorePrivateKeys
        {
            get => _ignorePrivateKeys;
            set
            {
                ThrowIfReadOnly();
                _ignorePrivateKeys = value;
            }
        }

        public bool IgnoreEncryptedAuthSafes
        {
            get => _ignoreEncryptedAuthSafes;
            set
            {
                ThrowIfReadOnly();
                _ignoreEncryptedAuthSafes = value;
            }
        }

        public bool PreserveUnknownCertificateAttributes
        {
            get => _preserveUnknownCertificateAttributes;
            set
            {
                ThrowIfReadOnly();
                _preserveUnknownCertificateAttributes = value;
            }
        }

        public int MacIterationLimit
        {
            get => _macIterationLimit;
            set
            {
                ThrowIfReadOnly();
                ArgumentOutOfRangeException.ThrowIfNegative(value);
                _macIterationLimit = value;
            }
        }

        public int IndividualKdfIterationLimit
        {
            get => _individualKdfIterationLimit;
            set
            {
                ThrowIfReadOnly();
                ArgumentOutOfRangeException.ThrowIfNegative(value);
                _individualKdfIterationLimit = value;
            }
        }

        public int TotalKdfIterationLimit
        {
            get => _totalKdfIterationLimit;
            set
            {
                ThrowIfReadOnly();
                ArgumentOutOfRangeException.ThrowIfNegative(value);
                _totalKdfIterationLimit = value;
            }
        }

        public int? MaxCertificates
        {
            get => _maxCertificates;
            set
            {
                ThrowIfReadOnly();
                if (value.HasValue)
                {
                    ArgumentOutOfRangeException.ThrowIfNegative(value.Value);
                }
                _maxCertificates = value;
            }
        }

        public int? MaxKeys
        {
            get => _maxKeys;
            set
            {
                ThrowIfReadOnly();
                if (value.HasValue)
                {
                    ArgumentOutOfRangeException.ThrowIfNegative(value.Value);
                }
                _maxKeys = value;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void ThrowIfReadOnly()
        {
            if (IsReadOnly)
            {
                throw new InvalidOperationException("This Pkcs12LoaderLimits instance is read-only.");
            }
        }
    }
}

namespace Microsoft.Win32.SafeHandles
{
    public abstract partial class SafeNCryptHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        protected SafeNCryptHandle()
            : base(ownsHandle: true)
        {
        }

        protected SafeNCryptHandle(IntPtr handle, bool ownsHandle)
            : base(ownsHandle)
        {
            SetHandle(handle);
        }

        private bool _isNativeNCryptHandle;

        protected override bool ReleaseHandle()
        {
            return ReleaseNativeHandle();
        }

        internal bool IsNativeNCryptHandle => _isNativeNCryptHandle;

        internal void SetNativeHandleInternal(IntPtr value)
        {
            _isNativeNCryptHandle = value != IntPtr.Zero && value != new IntPtr(-1);
            SetHandle(value);
        }

        protected abstract bool ReleaseNativeHandle();
    }

    public sealed class SafeNCryptKeyHandle : SafeNCryptHandle
    {
        public SafeNCryptKeyHandle()
        {
        }

        public SafeNCryptKeyHandle(IntPtr handle, SafeHandle parentHandle)
            : base(handle, ownsHandle: true)
        {
            ArgumentNullException.ThrowIfNull(parentHandle);
        }

        protected override bool ReleaseNativeHandle()
        {
            if (IsNativeNCryptHandle && handle != IntPtr.Zero && handle != new IntPtr(-1))
                NCryptWin32Native.illvm_ncrypt_free_object(handle.ToInt64());
            return true;
        }
    }

    public sealed class SafeNCryptProviderHandle : SafeNCryptHandle
    {
        public SafeNCryptProviderHandle()
        {
        }

        protected override bool ReleaseNativeHandle()
        {
            if (IsNativeNCryptHandle && handle != IntPtr.Zero && handle != new IntPtr(-1))
                NCryptWin32Native.illvm_ncrypt_free_object(handle.ToInt64());
            return true;
        }
    }

    public sealed class SafeNCryptSecretHandle : SafeNCryptHandle
    {
        public SafeNCryptSecretHandle()
        {
        }

        protected override bool ReleaseNativeHandle()
        {
            if (IsNativeNCryptHandle && handle != IntPtr.Zero && handle != new IntPtr(-1))
                NCryptWin32Native.illvm_ncrypt_free_object(handle.ToInt64());
            return true;
        }
    }

    public sealed partial class SafeX509ChainHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        public static SafeX509ChainHandle InvalidHandle { get; } = new SafeX509ChainHandle();

        public SafeX509ChainHandle()
            : base(ownsHandle: true)
        {
        }

        public SafeX509ChainHandle(IntPtr handle)
            : base(ownsHandle: true)
        {
            SetHandle(handle);
        }

        protected override bool ReleaseHandle()
        {
            if (handle != IntPtr.Zero && handle != new IntPtr(-1))
                X509Win32Native.illvm_x509_chain_free(handle.ToInt64());
            return true;
        }
    }
}
