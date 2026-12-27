using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace System.Security.Cryptography.X509Certificates
{
    public enum X509ContentType
    {
        Unknown = 0,
        Cert = 1,
        SerializedCert = 2,
        Pfx = 3,
        Pkcs12 = 3,
        SerializedStore = 4,
        Pkcs7 = 5,
        Authenticode = 6
    }

    [Flags]
    public enum X509KeyStorageFlags
    {
        DefaultKeySet = 0,
        UserKeySet = 1,
        MachineKeySet = 2,
        Exportable = 4,
        UserProtected = 8,
        PersistKeySet = 16,
        EphemeralKeySet = 32
    }

    /// <summary>
    /// 表示 X.509 证书的 X.500 可分辨名称（Distinguished Name）。
    /// </summary>
    public sealed class X500DistinguishedName : AsnEncodedData
    {
        private readonly string _name;

        public X500DistinguishedName(string distinguishedName)
            : this(distinguishedName, X500DistinguishedNameFlags.Reversed) { }

        public X500DistinguishedName(string distinguishedName, X500DistinguishedNameFlags flag)
            : base(new Oid("2.5.4", "X500DistinguishedName"), DerEncoder.EncodeDistinguishedName(distinguishedName ?? throw new ArgumentNullException("distinguishedName")))
        {
            _name = distinguishedName;
        }

        public X500DistinguishedName(byte[] encodedDistinguishedName)
            : base(new Oid("2.5.4", "X500DistinguishedName"), encodedDistinguishedName ?? throw new ArgumentNullException("encodedDistinguishedName"))
        {
            _name = Decode(X500DistinguishedNameFlags.Reversed);
        }

        public X500DistinguishedName(ReadOnlySpan<byte> encodedDistinguishedName)
            : base(new Oid("2.5.4", "X500DistinguishedName"), encodedDistinguishedName)
        {
            _name = Decode(X500DistinguishedNameFlags.Reversed);
        }

        public X500DistinguishedName(AsnEncodedData encodedDistinguishedName)
            : base(encodedDistinguishedName ?? throw new ArgumentNullException("encodedDistinguishedName"))
        {
            _name = Decode(X500DistinguishedNameFlags.Reversed);
        }

        public X500DistinguishedName(X500DistinguishedName distinguishedName)
            : base(distinguishedName ?? throw new ArgumentNullException("distinguishedName"))
        {
            _name = distinguishedName._name;
        }

        internal X500DistinguishedName(string name, byte[] rawData)
            : base(new Oid("2.5.4", "X500DistinguishedName"), rawData ?? Array.Empty<byte>())
        {
            _name = name ?? string.Empty;
        }

        public string Name => _name;

        public string Decode(X500DistinguishedNameFlags flag)
        {
            if (!string.IsNullOrEmpty(_name)) return _name;
            if (RawData == null || RawData.Length == 0) return string.Empty;
            var parts = new List<string>();
            foreach (var rdn in EnumerateRelativeDistinguishedNames(reversed: (flag & X500DistinguishedNameFlags.Reversed) != 0))
            {
                if (!rdn.HasMultipleElements)
                {
                    string key = rdn.GetSingleElementType().FriendlyName ?? rdn.GetSingleElementType().Value;
                    parts.Add(key + "=" + rdn.GetSingleElementValue());
                }
            }
            string sep = (flag & X500DistinguishedNameFlags.UseNewLines) != 0 ? "\r\n"
                : ((flag & X500DistinguishedNameFlags.UseSemicolons) != 0 ? "; " : ", ");
            return string.Join(sep, parts);
        }

        public IEnumerable<X500RelativeDistinguishedName> EnumerateRelativeDistinguishedNames(bool reversed = true)
        {
            var list = new List<X500RelativeDistinguishedName>();
            if (RawData == null || RawData.Length == 0) return list;
            int off = 0;
            if (!Asn1Helper.TryReadTlv(RawData, ref off, out byte seqTag, out ReadOnlySpan<byte> seq) || seqTag != Asn1Helper.TagSequence)
                return list;
            int seqOff = 0;
            while (seqOff < seq.Length)
            {
                int rdnStart = seqOff;
                if (!Asn1Helper.TryReadTlv(seq, ref seqOff, out byte setTag, out ReadOnlySpan<byte> setVal) || setTag != Asn1Helper.TagSet)
                    break;
                byte[] rdnRaw = seq.Slice(rdnStart, seqOff - rdnStart).ToArray();
                int setOff = 0;
                if (Asn1Helper.TryReadTlv(setVal, ref setOff, out byte atvTag, out ReadOnlySpan<byte> atv) && atvTag == Asn1Helper.TagSequence)
                {
                    bool multi = setOff < setVal.Length;
                    int atvOff = 0;
                    string oid = Asn1Helper.ReadOid(atv, ref atvOff);
                    string val = string.Empty;
                    if (Asn1Helper.TryReadTlv(atv, ref atvOff, out _, out ReadOnlySpan<byte> valBytes))
                        val = Encoding.UTF8.GetString(valBytes.ToArray());
                    list.Add(new X500RelativeDistinguishedName(rdnRaw, Oid.FromOidValue(oid, OidGroup.All), val, multi));
                }
            }
            if (reversed) list.Reverse();
            return list;
        }

        public override string Format(bool multiLine)
        {
            string n = Name;
            if (!multiLine || string.IsNullOrEmpty(n)) return n;
            return n.Replace(", ", "\r\n");
        }
    }

    public partial class X509Certificate2 : X509Certificate
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_x509_create_context")]
        private static extern long NativeCreateContext(byte[] derBytes);

        [DllImport("illvm_runtime", EntryPoint = "illvm_x509_free_context")]
        private static extern void NativeFreeContext(long ctx);

        [DllImport("illvm_runtime", EntryPoint = "illvm_x509_get_name")]
        private static extern string NativeGetName(long ctx, int isIssuer);

        [DllImport("illvm_runtime", EntryPoint = "illvm_x509_get_info")]
        private static extern int NativeGetInfo(long ctx, out int outVersion, out long outNotBeforeTicks, out long outNotAfterTicks);

        [DllImport("illvm_runtime", EntryPoint = "illvm_x509_get_serial")]
        private static extern byte[] NativeGetSerial(long ctx);

        private const string PemBeginMarker = "-----BEGIN CERTIFICATE-----";
        private const string PemEndMarker = "-----END CERTIFICATE-----";
        private const string HexUpper = "0123456789ABCDEF";

        private long _ctx;
        internal long NativeContext => _ctx;
        private int _disposed;
        private X500DistinguishedName _subjectName;
        private X500DistinguishedName _issuerName;
        private int _version;
        private X509ExtensionCollection _extensions = new X509ExtensionCollection();
        private AsymmetricAlgorithm _privateKey;
        internal object _pqcPrivateKey;
        private string _friendlyName = string.Empty;
        private bool _archived;

        public X509Certificate2() : base() { }

        public X509Certificate2(IntPtr handle) : base(handle) { }

        public X509Certificate2(byte[] rawData)
        {
            if (rawData == null) throw new ArgumentNullException("rawData");
            if (rawData.Length == 0) throw new CryptographicException("Certificate data cannot be empty.");
            InitializeFromBytes(rawData);
        }

        public X509Certificate2(ReadOnlySpan<byte> rawData)
            : this(rawData.ToArray()) { }

        public X509Certificate2(byte[] rawData, string password)
            : this(rawData, password, X509KeyStorageFlags.DefaultKeySet) { }

        public X509Certificate2(byte[] rawData, string password, X509KeyStorageFlags keyStorageFlags)
            : this(rawData) { }

        public X509Certificate2(ReadOnlySpan<byte> rawData, ReadOnlySpan<char> password, X509KeyStorageFlags keyStorageFlags = X509KeyStorageFlags.DefaultKeySet)
            : this(rawData.ToArray()) { }

        public X509Certificate2(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) throw new ArgumentNullException("fileName");
            byte[] fileBytes = File.ReadAllBytes(fileName);
            if (fileBytes == null || fileBytes.Length == 0)
                throw new CryptographicException("Certificate file is empty or could not be read.");
            InitializeFromBytes(fileBytes);
        }

        public X509Certificate2(string fileName, string password)
            : this(fileName, password, X509KeyStorageFlags.DefaultKeySet) { }

        public X509Certificate2(string fileName, string password, X509KeyStorageFlags keyStorageFlags)
            : this(fileName) { }

        public X509Certificate2(string fileName, ReadOnlySpan<char> password, X509KeyStorageFlags keyStorageFlags = X509KeyStorageFlags.DefaultKeySet)
            : this(fileName) { }

        public X509Certificate2(X509Certificate certificate)
            : this(certificate?.GetRawCertData() ?? throw new ArgumentNullException("certificate")) { }

        public static X509Certificate2 CreateFromPem(ReadOnlySpan<char> certPem)
        {
            PemFields fields = PemEncoding.Find(certPem);
            byte[] der = Convert.FromBase64String(new string(certPem[fields.Base64Data]));
            return new X509Certificate2(der);
        }

        public static X509Certificate2 CreateFromPem(ReadOnlySpan<char> certPem, ReadOnlySpan<char> keyPem)
        {
            X509Certificate2 cert = CreateFromPem(certPem);
            if (!keyPem.IsEmpty)
            {
                PemFields keyFields = PemEncoding.Find(keyPem);
                ReadOnlySpan<char> label = keyPem[keyFields.Label];
                if (label.SequenceEqual("RSA PRIVATE KEY".AsSpan()) || label.SequenceEqual("PRIVATE KEY".AsSpan()))
                {
                    RSA rsa = RSA.Create();
                    rsa.ImportFromPem(keyPem);
                    return cert.CopyWithPrivateKey(rsa);
                }
            }
            return cert;
        }

        public static X509Certificate2 CreateFromPemFile(string certPemFilePath, string keyPemFilePath = null)
        {
            if (certPemFilePath == null) throw new ArgumentNullException("certPemFilePath");
            string certPem = File.ReadAllText(certPemFilePath);
            string keyPem = keyPemFilePath != null ? File.ReadAllText(keyPemFilePath) : null;
            return CreateFromPem(certPem.AsSpan(), keyPem != null ? keyPem.AsSpan() : ReadOnlySpan<char>.Empty);
        }

        public static X509ContentType GetCertContentType(byte[] rawData)
        {
            if (rawData == null) throw new ArgumentNullException("rawData");
            return GetCertContentType((ReadOnlySpan<byte>)rawData);
        }

        public static X509ContentType GetCertContentType(ReadOnlySpan<byte> rawData)
        {
            if (rawData.Length == 0) return X509ContentType.Unknown;
            if (rawData[0] == 0x30 || rawData[0] == (byte)'-') return X509ContentType.Cert;
            return X509ContentType.Unknown;
        }

        public static X509ContentType GetCertContentType(string fileName)
        {
            if (fileName == null) throw new ArgumentNullException("fileName");
            return GetCertContentType(File.ReadAllBytes(fileName));
        }

        private void InitializeFromBytes(byte[] rawData)
        {
            byte[] der = TryExtractPemBytes(rawData);
            if (der == null)
            {
                der = new byte[rawData.Length];
                for (int i = 0; i < rawData.Length; i++) der[i] = rawData[i];
            }

            long ctx = NativeCreateContext(der);
            if (ctx == 0L)
                throw new CryptographicException("Failed to decode X.509 certificate.");

            _ctx = ctx;
            _rawData = der;

            if (NativeGetInfo(ctx, out int version, out long notBeforeTicks, out long notAfterTicks) == 0)
            {
                Dispose();
                throw new CryptographicException("Failed to read X.509 certificate metadata.");
            }

            _version = version;
            _notBefore = new DateTime(notBeforeTicks, DateTimeKind.Utc);
            _notAfter = new DateTime(notAfterTicks, DateTimeKind.Utc);

            _subject = NativeGetName(ctx, 0) ?? string.Empty;
            _issuer = NativeGetName(ctx, 1) ?? string.Empty;
            _subjectName = new X500DistinguishedName(_subject, DerEncoder.EncodeDistinguishedName(_subject));
            _issuerName = new X500DistinguishedName(_issuer, DerEncoder.EncodeDistinguishedName(_issuer));

            byte[] serial = NativeGetSerial(ctx);
            _serialBigEndian = serial ?? Array.Empty<byte>();
            _serialNumber = BytesToHexUpper(_serialBigEndian);
            _thumbprint = BytesToHexUpper(SHA1.HashData(_rawData));
            ParseTbsMetadata(_rawData);
        }

        private void ParseTbsMetadata(byte[] der)
        {
            try
            {
                int off = 0;
                ReadOnlySpan<byte> cert = Asn1Helper.ReadTlvExpect(der, ref off, Asn1Helper.TagSequence);
                int certOff = 0;
                ReadOnlySpan<byte> tbs = Asn1Helper.ReadTlvExpect(cert, ref certOff, Asn1Helper.TagSequence);
                if (Asn1Helper.TryReadTlv(cert, ref certOff, out byte sigAlgTag, out ReadOnlySpan<byte> sigAlgSeq) && sigAlgTag == Asn1Helper.TagSequence)
                {
                    int saOff = 0;
                    string sigOid = Asn1Helper.ReadOid(sigAlgSeq, ref saOff);
                    _signatureAlgorithm = Oid.FromOidValue(sigOid, OidGroup.SignatureAlgorithm);
                }
                int tbsOff = 0;
                if (Asn1Helper.TryReadTlv(tbs, ref tbsOff, out byte t0, out _) && t0 == 0xA0)
                {
                    // version [0] skipped; next is serial
                    Asn1Helper.TryReadTlv(tbs, ref tbsOff, out _, out _);
                }
                // signature algId, issuer, validity, subject
                Asn1Helper.TryReadTlv(tbs, ref tbsOff, out _, out _);
                Asn1Helper.TryReadTlv(tbs, ref tbsOff, out _, out _);
                Asn1Helper.TryReadTlv(tbs, ref tbsOff, out _, out _);
                Asn1Helper.TryReadTlv(tbs, ref tbsOff, out _, out _);
                // SubjectPublicKeyInfo
                if (tbsOff < tbs.Length)
                {
                    _publicKey = PublicKey.CreateFromSubjectPublicKeyInfo(tbs.Slice(tbsOff), out _);
                }
            }
            catch
            {
                // Keep native metadata even if optional DER fields are non-standard
            }
        }

        private void ThrowIfDisposed()
        {
            if (Volatile.Read(ref _disposed) != 0)
                throw new ObjectDisposedException("X509Certificate2");
        }

        public new string Subject
        {
            get { ThrowIfDisposed(); return _subject; }
        }

        public new string Issuer
        {
            get { ThrowIfDisposed(); return _issuer; }
        }

        public X500DistinguishedName SubjectName
        {
            get { ThrowIfDisposed(); return _subjectName; }
        }

        public X500DistinguishedName IssuerName
        {
            get { ThrowIfDisposed(); return _issuerName; }
        }

        public int Version
        {
            get { ThrowIfDisposed(); return _version; }
        }

        public DateTime NotBefore
        {
            get { ThrowIfDisposed(); return _notBefore; }
        }

        public DateTime NotAfter
        {
            get { ThrowIfDisposed(); return _notAfter; }
        }

        public string SerialNumber
        {
            get { ThrowIfDisposed(); return _serialNumber; }
        }

        public string Thumbprint
        {
            get { ThrowIfDisposed(); return _thumbprint; }
        }

        public byte[] RawData
        {
            get
            {
                ThrowIfDisposed();
                byte[] copy = new byte[_rawData.Length];
                for (int i = 0; i < _rawData.Length; i++) copy[i] = _rawData[i];
                return copy;
            }
        }

        public ReadOnlyMemory<byte> RawDataMemory
        {
            get { ThrowIfDisposed(); return new ReadOnlyMemory<byte>(_rawData); }
        }

        public X509ExtensionCollection Extensions
        {
            get { ThrowIfDisposed(); return _extensions; }
        }

        public PublicKey PublicKey
        {
            get { ThrowIfDisposed(); return _publicKey; }
        }

        public Oid SignatureAlgorithm
        {
            get { ThrowIfDisposed(); return _signatureAlgorithm ?? new Oid("1.2.840.113549.1.1.11", "sha256RSA"); }
        }

        public bool HasPrivateKey
        {
            get { ThrowIfDisposed(); return _privateKey != null || _pqcPrivateKey != null; }
        }

        public AsymmetricAlgorithm PrivateKey
        {
            get { ThrowIfDisposed(); return _privateKey; }
            set { ThrowIfDisposed(); _privateKey = value; }
        }

        public string FriendlyName
        {
            get { ThrowIfDisposed(); return _friendlyName; }
            set { ThrowIfDisposed(); _friendlyName = value ?? string.Empty; }
        }

        public bool Archived
        {
            get { ThrowIfDisposed(); return _archived; }
            set { ThrowIfDisposed(); _archived = value; }
        }

        public ECDiffieHellman GetECDiffieHellmanPublicKey() => _publicKey?.GetECDiffieHellmanPublicKey();
        public ECDiffieHellman GetECDiffieHellmanPrivateKey() => _privateKey as ECDiffieHellman;

        public X509Certificate2 CopyWithPrivateKey(ECDiffieHellman privateKey)
        {
            if (privateKey == null) throw new ArgumentNullException("privateKey");
            var copy = new X509Certificate2(RawData);
            copy.PrivateKey = privateKey;
            return copy;
        }

        public string GetNameInfo(X509NameType nameType, bool forIssuer)
        {
            ThrowIfDisposed();
            X500DistinguishedName dn = forIssuer ? _issuerName : _subjectName;
            if (dn == null) return string.Empty;
            foreach (var rdn in dn.EnumerateRelativeDistinguishedNames(false))
            {
                if (!rdn.HasMultipleElements && rdn.GetSingleElementType().Value == "2.5.4.3")
                    return rdn.GetSingleElementValue();
            }
            return dn.Name ?? string.Empty;
        }

        public bool MatchesHostname(string hostname, bool allowWildcards = true, bool allowCommonName = true)
        {
            if (string.IsNullOrEmpty(hostname)) return false;
            string cn = GetNameInfo(X509NameType.SimpleName, false);
            return allowCommonName && string.Equals(cn, hostname, StringComparison.OrdinalIgnoreCase);
        }

        public bool Verify()
        {
            ThrowIfDisposed();
            using var chain = new X509Chain();
            return chain.Build(this);
        }

        public override void Import(byte[] rawData) => InitializeFromBytes(rawData);
        public override void Import(byte[] rawData, string password, X509KeyStorageFlags keyStorageFlags) => InitializeFromBytes(rawData);
        public override void Import(string fileName) => InitializeFromBytes(File.ReadAllBytes(fileName));
        public override void Import(string fileName, string password, X509KeyStorageFlags keyStorageFlags) => InitializeFromBytes(File.ReadAllBytes(fileName));

        public override void Reset()
        {
            base.Reset();
            _subjectName = null;
            _issuerName = null;
            _version = 0;
            _extensions = new X509ExtensionCollection();
            _privateKey = null;
            _friendlyName = string.Empty;
            _archived = false;
            long ctx = Interlocked.Exchange(ref _ctx, 0L);
            if (ctx != 0L) NativeFreeContext(ctx);
        }

        public override string ToString() => base.ToString();
        public override string ToString(bool verbose) => base.ToString(verbose);

        public override byte[] GetCertHash() => GetCertHash(HashAlgorithmName.SHA1);

        public override byte[] GetCertHash(HashAlgorithmName hashAlgorithm)
        {
            ThrowIfDisposed();
            return CryptographicOperations.HashData(hashAlgorithm, (ReadOnlySpan<byte>)_rawData);
        }

        public override string GetCertHashString() => GetCertHashString(HashAlgorithmName.SHA1);

        public override string GetCertHashString(HashAlgorithmName hashAlgorithm)
        {
            ThrowIfDisposed();
            return BytesToHexUpper(GetCertHash(hashAlgorithm));
        }

        public override byte[] Export(X509ContentType contentType)
        {
            ThrowIfDisposed();
            if (contentType == X509ContentType.Cert) return RawData;
            throw new CryptographicException("Unsupported X.509 export content type.");
        }

        public bool TryExportCertificatePem(Span<char> destination, out int charsWritten)
        {
            ThrowIfDisposed();
            return PemEncoding.TryWrite("CERTIFICATE", _rawData, destination, out charsWritten);
        }

        public string ExportCertificatePem()
        {
            ThrowIfDisposed();
            string b64 = Convert.ToBase64String(_rawData);
            var sb = new StringBuilder(b64.Length + (b64.Length / 64) + 64);
            sb.Append(PemBeginMarker);
            sb.Append('\n');
            for (int i = 0; i < b64.Length; i += 64)
            {
                int count = b64.Length - i;
                if (count > 64) count = 64;
                sb.Append(b64, i, count);
                sb.Append('\n');
            }
            sb.Append(PemEndMarker);
            return sb.ToString();
        }

        protected override void Dispose(bool disposing)
        {
            _pqcPrivateKey = null;
            Interlocked.Exchange(ref _disposed, 1);
            long ctx = Interlocked.Exchange(ref _ctx, 0L);
            if (ctx != 0L)
            {
                NativeFreeContext(ctx);
            }
            base.Dispose(disposing);
        }

        private static byte[] TryExtractPemBytes(byte[] rawData)
        {
            // Quick ASCII prefix scan for "-----BEGIN CERTIFICATE-----"
            if (rawData.Length < PemBeginMarker.Length + PemEndMarker.Length) return null;
            bool hasDash = false;
            for (int i = 0; i < rawData.Length && i < 64; i++)
            {
                byte b = rawData[i];
                if (b == (byte)'-') { hasDash = true; break; }
                if (b != (byte)' ' && b != (byte)'\t' && b != (byte)'\r' && b != (byte)'\n') return null;
            }
            if (!hasDash) return null;

            string text = Encoding.UTF8.GetString(rawData, 0, rawData.Length);
            if (text.IndexOf(PemBeginMarker, StringComparison.Ordinal) < 0) return null;
            return DecodePem(text);
        }

        private static byte[] DecodePem(string certPem)
        {
            int beginIdx = certPem.IndexOf(PemBeginMarker, StringComparison.Ordinal);
            if (beginIdx < 0)
                throw new CryptographicException("PEM does not contain a CERTIFICATE block.");
            int bodyStart = beginIdx + PemBeginMarker.Length;
            int endIdx = certPem.IndexOf(PemEndMarker, bodyStart, StringComparison.Ordinal);
            if (endIdx < 0)
                throw new CryptographicException("PEM CERTIFICATE block is missing end marker.");

            var sb = new StringBuilder(endIdx - bodyStart);
            for (int i = bodyStart; i < endIdx; i++)
            {
                char c = certPem[i];
                if (c != '\r' && c != '\n' && c != ' ' && c != '\t')
                {
                    sb.Append(c);
                }
            }

            if (sb.Length == 0)
                throw new CryptographicException("PEM CERTIFICATE block is empty.");

            return Convert.FromBase64String(sb.ToString());
        }

        private static string BytesToHexUpper(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return string.Empty;
            char[] chars = new char[bytes.Length * 2];
            for (int i = 0; i < bytes.Length; i++)
            {
                byte b = bytes[i];
                chars[i * 2] = HexUpper[(b >> 4) & 0x0F];
                chars[i * 2 + 1] = HexUpper[b & 0x0F];
            }
            return new string(chars);
        }
    }

    /// <summary>
    /// RFC 5280 X.509 v3 证书签名请求与自签名证书签发器。
    /// </summary>
    public sealed partial class CertificateRequest
    {
        private readonly X500DistinguishedName _subjectName;
        private readonly RSA _key;
        private readonly ECDsa _ecdsaKey;
        private readonly object _pqcKey;
        private readonly PublicKey _publicKey;
        private readonly HashAlgorithmName _hashAlgorithm;
        private readonly RSASignaturePadding _padding;
        private readonly System.Collections.ObjectModel.Collection<X509Extension> _extensions = new System.Collections.ObjectModel.Collection<X509Extension>();
        private readonly System.Collections.ObjectModel.Collection<AsnEncodedData> _attributes = new System.Collections.ObjectModel.Collection<AsnEncodedData>();

        public CertificateRequest(
            string subjectName,
            RSA key,
            HashAlgorithmName hashAlgorithm,
            RSASignaturePadding padding)
            : this(new X500DistinguishedName(subjectName), key, hashAlgorithm, padding)
        {
        }

        public CertificateRequest(
            X500DistinguishedName subjectName,
            RSA key,
            HashAlgorithmName hashAlgorithm,
            RSASignaturePadding padding)
        {
            if (subjectName == null) throw new ArgumentNullException("subjectName");
            if (key == null) throw new ArgumentNullException("key");
            if (padding == null) throw new ArgumentNullException("padding");
            if (string.IsNullOrEmpty(hashAlgorithm.Name))
                throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");

            _subjectName = subjectName;
            _key = key;
            _publicKey = new PublicKey(key);
            _hashAlgorithm = hashAlgorithm;
            _padding = padding;
        }

        public CertificateRequest(string subjectName, ECDsa key, HashAlgorithmName hashAlgorithm)
            : this(new X500DistinguishedName(subjectName), key, hashAlgorithm) { }

        public CertificateRequest(X500DistinguishedName subjectName, ECDsa key, HashAlgorithmName hashAlgorithm)
        {
            if (subjectName == null) throw new ArgumentNullException("subjectName");
            if (key == null) throw new ArgumentNullException("key");
            if (string.IsNullOrEmpty(hashAlgorithm.Name))
                throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");

            _subjectName = subjectName;
            _ecdsaKey = key;
            _publicKey = new PublicKey(key);
            _hashAlgorithm = hashAlgorithm;
        }

        public CertificateRequest(X500DistinguishedName subjectName, PublicKey publicKey, HashAlgorithmName hashAlgorithm)
            : this(subjectName, publicKey, hashAlgorithm, null) { }

        public CertificateRequest(X500DistinguishedName subjectName, PublicKey publicKey, HashAlgorithmName hashAlgorithm, RSASignaturePadding rsaSignaturePadding)
        {
            if (subjectName == null) throw new ArgumentNullException("subjectName");
            if (publicKey == null) throw new ArgumentNullException("publicKey");
            _subjectName = subjectName;
            _publicKey = publicKey;
            _hashAlgorithm = hashAlgorithm;
            _padding = rsaSignaturePadding;
        }

        public X500DistinguishedName SubjectName => _subjectName;
        public HashAlgorithmName HashAlgorithm => _hashAlgorithm;
        public PublicKey PublicKey => _publicKey;
        public System.Collections.ObjectModel.Collection<X509Extension> CertificateExtensions => _extensions;
        public System.Collections.ObjectModel.Collection<AsnEncodedData> OtherRequestAttributes => _attributes;

        public byte[] CreateSigningRequest()
        {
            X509SignatureGenerator gen;
            if (_key != null)
                gen = X509SignatureGenerator.CreateForRSA(_key, _padding);
            else if (_ecdsaKey != null)
                gen = X509SignatureGenerator.CreateForECDsa(_ecdsaKey);
            else if (_pqcKey is MLDsa mldsa)
                gen = X509SignatureGenerator.CreateForMLDsa(mldsa);
            else if (_pqcKey is SlhDsa slhdsa)
                gen = X509SignatureGenerator.CreateForSlhDsa(slhdsa);
            else if (_pqcKey is CompositeMLDsa comp)
                gen = X509SignatureGenerator.CreateForCompositeMLDsa(comp);
            else
                throw new InvalidOperationException("No private key available.");
            return CreateSigningRequest(gen);
        }

        public byte[] CreateSigningRequest(X509SignatureGenerator signatureGenerator)
        {
            if (signatureGenerator == null) throw new ArgumentNullException("signatureGenerator");
            byte[] cri = Asn1Helper.EncodeSequence(
                Asn1Helper.EncodeInteger(0),
                _subjectName.RawData,
                _publicKey.ExportSubjectPublicKeyInfo(),
                Asn1Helper.EncodeContextSpecific(0, true, Array.Empty<byte>()));
            byte[] sigAlg = signatureGenerator.GetSignatureAlgorithmIdentifier(_hashAlgorithm);
            byte[] sig = signatureGenerator.SignData(cri, _hashAlgorithm);
            return Asn1Helper.EncodeSequence(cri, sigAlg, Asn1Helper.EncodeBitString(sig));
        }

        public string CreateSigningRequestPem()
            => PemEncoding.WriteString("CERTIFICATE REQUEST", CreateSigningRequest());

        public string CreateSigningRequestPem(X509SignatureGenerator signatureGenerator)
            => PemEncoding.WriteString("CERTIFICATE REQUEST", CreateSigningRequest(signatureGenerator));

        public X509Certificate2 Create(X500DistinguishedName issuerName, X509SignatureGenerator generator, DateTimeOffset notBefore, DateTimeOffset notAfter, byte[] serialNumber)
            => Create(issuerName, generator, notBefore, notAfter, (ReadOnlySpan<byte>)(serialNumber ?? throw new ArgumentNullException("serialNumber")));

        public X509Certificate2 Create(X500DistinguishedName issuerName, X509SignatureGenerator generator, DateTimeOffset notBefore, DateTimeOffset notAfter, ReadOnlySpan<byte> serialNumber)
        {
            if (issuerName == null) throw new ArgumentNullException("issuerName");
            if (generator == null) throw new ArgumentNullException("generator");
            if (notAfter.UtcTicks <= notBefore.UtcTicks)
                throw new ArgumentException("notAfter must be greater than notBefore.", "notAfter");

            byte[] serial = serialNumber.IsEmpty ? RandomNumberGenerator.GetBytes(16) : serialNumber.ToArray();
            byte[] sigAlgDer = generator.GetSignatureAlgorithmIdentifier(_hashAlgorithm);
            byte[] validityDer = DerEncoder.EncodeValidity(notBefore.UtcDateTime, notAfter.UtcDateTime);
            byte[] spkiDer = _publicKey.ExportSubjectPublicKeyInfo();
            byte[] versionDer = DerEncoder.WrapTlv(0xA0, DerEncoder.EncodeSmallInteger(2));
            byte[] serialDer = DerEncoder.EncodePositiveInteger(serial);

            byte[] tbsCertDer = DerEncoder.EncodeSequence(
                versionDer,
                serialDer,
                sigAlgDer,
                issuerName.RawData,
                validityDer,
                _subjectName.RawData,
                spkiDer);

            byte[] signature = generator.SignData(tbsCertDer, _hashAlgorithm);
            byte[] certDer = DerEncoder.EncodeSequence(tbsCertDer, sigAlgDer, DerEncoder.EncodeBitString(signature));
            return new X509Certificate2(certDer);
        }

        public X509Certificate2 Create(X509Certificate2 issuerCertificate, DateTimeOffset notBefore, DateTimeOffset notAfter, byte[] serialNumber)
            => Create(issuerCertificate, notBefore, notAfter, (ReadOnlySpan<byte>)(serialNumber ?? throw new ArgumentNullException("serialNumber")));

        public X509Certificate2 Create(X509Certificate2 issuerCertificate, DateTimeOffset notBefore, DateTimeOffset notAfter, ReadOnlySpan<byte> serialNumber)
        {
            if (issuerCertificate == null) throw new ArgumentNullException("issuerCertificate");
            RSA rsa = issuerCertificate.GetRSAPrivateKey();
            if (rsa != null)
                return Create(issuerCertificate.SubjectName, X509SignatureGenerator.CreateForRSA(rsa, RSASignaturePadding.Pkcs1), notBefore, notAfter, serialNumber);
            ECDsa ecdsa = issuerCertificate.GetECDsaPrivateKey();
            if (ecdsa != null)
                return Create(issuerCertificate.SubjectName, X509SignatureGenerator.CreateForECDsa(ecdsa), notBefore, notAfter, serialNumber);
            throw new InvalidOperationException("Issuer certificate does not have a supported private key.");
        }

        public X509Certificate2 CreateSelfSigned(DateTimeOffset notBefore, DateTimeOffset notAfter)
        {
            if (notAfter.UtcTicks <= notBefore.UtcTicks)
                throw new ArgumentException("notAfter must be greater than notBefore.", "notAfter");

            // 1. Positive 16-byte random serial number (RFC 5280 section 4.1.2.2)
            byte[] serial = RandomNumberGenerator.GetBytes(16);
            serial[0] &= 0x7F;
            if (serial[0] == 0) serial[0] = 0x01;

            // 2. Signature AlgorithmIdentifier
            byte[] sigAlgDer = DerEncoder.EncodeSignatureAlgorithmIdentifier(_hashAlgorithm, _padding);

            // 3. Subject / Issuer X.500 Name DER
            byte[] nameDer = _subjectName.RawData;

            // 4. Validity SEQUENCE { notBefore, notAfter }
            byte[] validityDer = DerEncoder.EncodeValidity(notBefore.UtcDateTime, notAfter.UtcDateTime);

            // 5. SubjectPublicKeyInfo
            RSAParameters pubParams = _key.ExportParameters(false);
            byte[] spkiDer = DerEncoder.EncodeRsaSubjectPublicKeyInfo(pubParams.Modulus, pubParams.Exponent);

            // 6. TBSCertificate
            //    version [0] EXPLICIT INTEGER 2 (v3)
            byte[] versionDer = DerEncoder.WrapTlv(0xA0, DerEncoder.EncodeSmallInteger(2));
            byte[] serialDer = DerEncoder.EncodePositiveInteger(serial);

            byte[] tbsCertDer = DerEncoder.EncodeSequence(
                versionDer,
                serialDer,
                sigAlgDer,
                nameDer,
                validityDer,
                nameDer,
                spkiDer);

            // 7. Sign TBSCertificate with RSA
            byte[] signature = _key.SignData(tbsCertDer, _hashAlgorithm, _padding);
            byte[] sigBitString = DerEncoder.EncodeBitString(signature);

            // 8. Outer Certificate SEQUENCE
            byte[] certDer = DerEncoder.EncodeSequence(tbsCertDer, sigAlgDer, sigBitString);
            return new X509Certificate2(certDer);
        }
    }

    internal static class DerEncoder
    {
        private static readonly byte[] OidRsaEncryption = EncodeOidBytes(new uint[] { 1, 2, 840, 113549, 1, 1, 1 });
        private static readonly byte[] OidMd5WithRsa = EncodeOidBytes(new uint[] { 1, 2, 840, 113549, 1, 1, 4 });
        private static readonly byte[] OidSha1WithRsa = EncodeOidBytes(new uint[] { 1, 2, 840, 113549, 1, 1, 5 });
        private static readonly byte[] OidSha256WithRsa = EncodeOidBytes(new uint[] { 1, 2, 840, 113549, 1, 1, 11 });
        private static readonly byte[] OidSha384WithRsa = EncodeOidBytes(new uint[] { 1, 2, 840, 113549, 1, 1, 12 });
        private static readonly byte[] OidSha512WithRsa = EncodeOidBytes(new uint[] { 1, 2, 840, 113549, 1, 1, 13 });
        private static readonly byte[] OidRsaSsaPss = EncodeOidBytes(new uint[] { 1, 2, 840, 113549, 1, 1, 10 });
        private static readonly byte[] OidMgf1 = EncodeOidBytes(new uint[] { 1, 2, 840, 113549, 1, 1, 8 });

        private static readonly byte[] OidSha1 = EncodeOidBytes(new uint[] { 1, 3, 14, 3, 2, 26 });
        private static readonly byte[] OidSha256 = EncodeOidBytes(new uint[] { 2, 16, 840, 1, 101, 3, 4, 2, 1 });
        private static readonly byte[] OidSha384 = EncodeOidBytes(new uint[] { 2, 16, 840, 1, 101, 3, 4, 2, 2 });
        private static readonly byte[] OidSha512 = EncodeOidBytes(new uint[] { 2, 16, 840, 1, 101, 3, 4, 2, 3 });

        private static readonly byte[] DerNull = new byte[] { 0x05, 0x00 };

        public static byte[] WrapTlv(byte tag, byte[] content)
        {
            int len = content != null ? content.Length : 0;
            int lenBytes = GetLengthByteCount(len);
            byte[] result = new byte[1 + lenBytes + len];
            result[0] = tag;
            WriteLength(result, 1, len);
            if (len > 0)
            {
                int off = 1 + lenBytes;
                for (int i = 0; i < len; i++) result[off + i] = content[i];
            }
            return result;
        }

        public static byte[] EncodeSequence(params byte[][] elements)
        {
            return WrapTlv(0x30, Concat(elements));
        }

        public static byte[] EncodeSet(params byte[][] elements)
        {
            return WrapTlv(0x31, Concat(elements));
        }

        public static byte[] EncodeSmallInteger(int value)
        {
            if (value < 0 || value > 127)
                throw new ArgumentOutOfRangeException("value");
            return new byte[] { 0x02, 0x01, (byte)value };
        }

        public static byte[] EncodePositiveInteger(byte[] bigEndianBytes)
        {
            if (bigEndianBytes == null || bigEndianBytes.Length == 0)
                return new byte[] { 0x02, 0x01, 0x00 };

            int start = 0;
            while (start < bigEndianBytes.Length - 1 && bigEndianBytes[start] == 0)
            {
                start++;
            }

            int sigLen = bigEndianBytes.Length - start;
            bool needZeroPad = (bigEndianBytes[start] & 0x80) != 0;
            int contentLen = sigLen + (needZeroPad ? 1 : 0);

            byte[] content = new byte[contentLen];
            int dstOff = 0;
            if (needZeroPad) content[dstOff++] = 0x00;
            for (int i = 0; i < sigLen; i++)
            {
                content[dstOff + i] = bigEndianBytes[start + i];
            }
            return WrapTlv(0x02, content);
        }

        public static byte[] EncodeBitString(byte[] bits)
        {
            int len = bits != null ? bits.Length : 0;
            byte[] content = new byte[1 + len];
            content[0] = 0x00; // 0 unused bits
            for (int i = 0; i < len; i++) content[1 + i] = bits[i];
            return WrapTlv(0x03, content);
        }

        public static byte[] EncodeRsaSubjectPublicKeyInfo(byte[] modulus, byte[] exponent)
        {
            if (modulus == null || modulus.Length == 0 || exponent == null || exponent.Length == 0)
                throw new CryptographicException("Invalid RSA public key parameters.");

            byte[] rsaPubKey = EncodeSequence(
                EncodePositiveInteger(modulus),
                EncodePositiveInteger(exponent));

            byte[] algId = EncodeSequence(OidRsaEncryption, DerNull);
            return EncodeSequence(algId, EncodeBitString(rsaPubKey));
        }

        public static byte[] EncodeSignatureAlgorithmIdentifier(HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
        {
            if (padding == RSASignaturePadding.Pkcs1)
            {
                byte[] oid;
                if (hashAlgorithm == HashAlgorithmName.SHA256) oid = OidSha256WithRsa;
                else if (hashAlgorithm == HashAlgorithmName.SHA384) oid = OidSha384WithRsa;
                else if (hashAlgorithm == HashAlgorithmName.SHA512) oid = OidSha512WithRsa;
                else if (hashAlgorithm == HashAlgorithmName.SHA1) oid = OidSha1WithRsa;
                else if (hashAlgorithm == HashAlgorithmName.MD5) oid = OidMd5WithRsa;
                else throw new CryptographicException("Unsupported hash algorithm: " + hashAlgorithm.Name);

                return EncodeSequence(oid, DerNull);
            }

            if (padding == RSASignaturePadding.Pss)
            {
                byte[] hashOid;
                int saltLen;
                if (hashAlgorithm == HashAlgorithmName.SHA256) { hashOid = OidSha256; saltLen = 32; }
                else if (hashAlgorithm == HashAlgorithmName.SHA384) { hashOid = OidSha384; saltLen = 48; }
                else if (hashAlgorithm == HashAlgorithmName.SHA512) { hashOid = OidSha512; saltLen = 64; }
                else if (hashAlgorithm == HashAlgorithmName.SHA1) { hashOid = OidSha1; saltLen = 20; }
                else throw new CryptographicException("Unsupported PSS hash algorithm: " + hashAlgorithm.Name);

                byte[] hashAlgId = EncodeSequence(hashOid, DerNull);
                byte[] mgfAlgId = EncodeSequence(OidMgf1, hashAlgId);
                byte[] pssParams = EncodeSequence(
                    WrapTlv(0xA0, hashAlgId),
                    WrapTlv(0xA1, mgfAlgId),
                    WrapTlv(0xA2, EncodeSmallInteger(saltLen)));

                return EncodeSequence(OidRsaSsaPss, pssParams);
            }

            throw new CryptographicException("Unsupported RSA signature padding.");
        }

        public static byte[] EncodeValidity(DateTime notBeforeUtc, DateTime notAfterUtc)
        {
            return EncodeSequence(EncodeTime(notBeforeUtc), EncodeTime(notAfterUtc));
        }

        private static byte[] EncodeTime(DateTime utc)
        {
            int year = utc.Year;
            int month = utc.Month;
            int day = utc.Day;
            int hour = utc.Hour;
            int minute = utc.Minute;
            int second = utc.Second;

            if (year >= 1950 && year <= 2049)
            {
                int yy = year % 100;
                byte[] buf = new byte[13];
                WriteTwoDigits(buf, 0, yy);
                WriteTwoDigits(buf, 2, month);
                WriteTwoDigits(buf, 4, day);
                WriteTwoDigits(buf, 6, hour);
                WriteTwoDigits(buf, 8, minute);
                WriteTwoDigits(buf, 10, second);
                buf[12] = (byte)'Z';
                return WrapTlv(0x17, buf); // UTCTime
            }
            else
            {
                byte[] buf = new byte[15];
                WriteTwoDigits(buf, 0, year / 100);
                WriteTwoDigits(buf, 2, year % 100);
                WriteTwoDigits(buf, 4, month);
                WriteTwoDigits(buf, 6, day);
                WriteTwoDigits(buf, 8, hour);
                WriteTwoDigits(buf, 10, minute);
                WriteTwoDigits(buf, 12, second);
                buf[14] = (byte)'Z';
                return WrapTlv(0x18, buf); // GeneralizedTime
            }
        }

        public static byte[] EncodeDistinguishedName(string dn)
        {
            if (string.IsNullOrEmpty(dn))
                return WrapTlv(0x30, Array.Empty<byte>());

            var rdnList = new List<byte[]>();
            int i = 0;
            int n = dn.Length;

            while (i < n)
            {
                while (i < n && (dn[i] == ' ' || dn[i] == ',' || dn[i] == ';' || dn[i] == '+')) i++;
                if (i >= n) break;

                int eq = dn.IndexOf('=', i);
                if (eq < 0)
                    throw new CryptographicException("Invalid X.500 distinguished name: " + dn);

                string key = dn.Substring(i, eq - i).Trim();
                i = eq + 1;
                while (i < n && dn[i] == ' ') i++;

                string val;
                if (i < n && dn[i] == '"')
                {
                    i++;
                    var sb = new StringBuilder();
                    while (i < n)
                    {
                        if (dn[i] == '"' && i + 1 < n && dn[i + 1] == '"')
                        {
                            sb.Append('"');
                            i += 2;
                        }
                        else if (dn[i] == '"')
                        {
                            i++;
                            break;
                        }
                        else
                        {
                            sb.Append(dn[i++]);
                        }
                    }
                    val = sb.ToString();
                    while (i < n && dn[i] != ',' && dn[i] != ';' && dn[i] != '+') i++;
                }
                else
                {
                    var sb = new StringBuilder();
                    while (i < n && dn[i] != ',' && dn[i] != ';' && dn[i] != '+')
                    {
                        if (dn[i] == '\\' && i + 1 < n)
                        {
                            sb.Append(dn[i + 1]);
                            i += 2;
                        }
                        else
                        {
                            sb.Append(dn[i++]);
                        }
                    }
                    val = sb.ToString().TrimEnd();
                }

                byte[] oidDer = ResolveAttributeOid(key, out byte valueTag);
                byte[] valBytes = Encoding.UTF8.GetBytes(val);
                byte[] valDer = WrapTlv(valueTag, valBytes);
                byte[] atv = EncodeSequence(oidDer, valDer);
                rdnList.Add(EncodeSet(atv));
            }

            byte[][] rdns = new byte[rdnList.Count][];
            for (int idx = 0; idx < rdnList.Count; idx++) rdns[idx] = rdnList[idx];
            return EncodeSequence(rdns);
        }

        private static byte[] ResolveAttributeOid(string key, out byte valueTag)
        {
            string upper = key.ToUpperInvariant();
            if (upper == "CN") { valueTag = 0x0C; return EncodeOidBytes(new uint[] { 2, 5, 4, 3 }); }
            if (upper == "C") { valueTag = 0x13; return EncodeOidBytes(new uint[] { 2, 5, 4, 6 }); }
            if (upper == "L") { valueTag = 0x0C; return EncodeOidBytes(new uint[] { 2, 5, 4, 7 }); }
            if (upper == "S" || upper == "ST") { valueTag = 0x0C; return EncodeOidBytes(new uint[] { 2, 5, 4, 8 }); }
            if (upper == "O") { valueTag = 0x0C; return EncodeOidBytes(new uint[] { 2, 5, 4, 10 }); }
            if (upper == "OU") { valueTag = 0x0C; return EncodeOidBytes(new uint[] { 2, 5, 4, 11 }); }
            if (upper == "SERIALNUMBER") { valueTag = 0x13; return EncodeOidBytes(new uint[] { 2, 5, 4, 5 }); }
            if (upper == "E" || upper == "EMAIL" || upper == "EMAILADDRESS")
            {
                valueTag = 0x16;
                return EncodeOidBytes(new uint[] { 1, 2, 840, 113549, 1, 9, 1 });
            }
            if (upper == "DC")
            {
                valueTag = 0x16;
                return EncodeOidBytes(new uint[] { 0, 9, 2342, 19200300, 100, 1, 25 });
            }

            // Try parsing dotted numeric OID (e.g. "2.5.4.3" or "OID.2.5.4.3")
            string oidText = upper.StartsWith("OID.", StringComparison.Ordinal) ? upper.Substring(4) : upper;
            string[] parts = oidText.Split('.');
            if (parts.Length >= 2)
            {
                uint[] arcs = new uint[parts.Length];
                bool ok = true;
                for (int i = 0; i < parts.Length; i++)
                {
                    if (!TryParseUInt32(parts[i], out arcs[i])) { ok = false; break; }
                }
                if (ok)
                {
                    valueTag = 0x0C;
                    return EncodeOidBytes(arcs);
                }
            }

            throw new CryptographicException("Unsupported X.500 distinguished name attribute: " + key);
        }

        private static bool TryParseUInt32(string s, out uint value)
        {
            value = 0;
            if (string.IsNullOrEmpty(s)) return false;
            ulong acc = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c < '0' || c > '9') return false;
                acc = acc * 10UL + (ulong)(c - '0');
                if (acc > uint.MaxValue) return false;
            }
            value = (uint)acc;
            return true;
        }

        private static byte[] EncodeOidBytes(uint[] arcs)
        {
            var bytes = new List<byte>(16);
            bytes.Add((byte)(arcs[0] * 40u + arcs[1]));
            for (int i = 2; i < arcs.Length; i++)
            {
                uint v = arcs[i];
                if (v < 0x80u)
                {
                    bytes.Add((byte)v);
                }
                else
                {
                    byte[] tmp = new byte[5];
                    int count = 0;
                    tmp[count++] = (byte)(v & 0x7Fu);
                    v >>= 7;
                    while (v > 0u)
                    {
                        tmp[count++] = (byte)((v & 0x7Fu) | 0x80u);
                        v >>= 7;
                    }
                    for (int j = count - 1; j >= 0; j--) bytes.Add(tmp[j]);
                }
            }
            byte[] content = new byte[bytes.Count];
            for (int i = 0; i < bytes.Count; i++) content[i] = bytes[i];
            return WrapTlv(0x06, content);
        }

        private static void WriteTwoDigits(byte[] buf, int offset, int value)
        {
            buf[offset] = (byte)('0' + (value / 10));
            buf[offset + 1] = (byte)('0' + (value % 10));
        }

        private static int GetLengthByteCount(int length)
        {
            if (length < 128) return 1;
            if (length <= 0xFF) return 2;
            if (length <= 0xFFFF) return 3;
            if (length <= 0xFFFFFF) return 4;
            return 5;
        }

        private static void WriteLength(byte[] dst, int offset, int length)
        {
            if (length < 128)
            {
                dst[offset] = (byte)length;
            }
            else if (length <= 0xFF)
            {
                dst[offset] = 0x81;
                dst[offset + 1] = (byte)length;
            }
            else if (length <= 0xFFFF)
            {
                dst[offset] = 0x82;
                dst[offset + 1] = (byte)(length >> 8);
                dst[offset + 2] = (byte)length;
            }
            else if (length <= 0xFFFFFF)
            {
                dst[offset] = 0x83;
                dst[offset + 1] = (byte)(length >> 16);
                dst[offset + 2] = (byte)(length >> 8);
                dst[offset + 3] = (byte)length;
            }
            else
            {
                dst[offset] = 0x84;
                dst[offset + 1] = (byte)(length >> 24);
                dst[offset + 2] = (byte)(length >> 16);
                dst[offset + 3] = (byte)(length >> 8);
                dst[offset + 4] = (byte)length;
            }
        }

        private static byte[] Concat(byte[][] arrays)
        {
            int total = 0;
            for (int i = 0; i < arrays.Length; i++)
            {
                if (arrays[i] != null) total += arrays[i].Length;
            }
            byte[] dst = new byte[total];
            int off = 0;
            for (int i = 0; i < arrays.Length; i++)
            {
                byte[] a = arrays[i];
                if (a == null) continue;
                for (int j = 0; j < a.Length; j++) dst[off++] = a[j];
            }
            return dst;
        }
    }
}
