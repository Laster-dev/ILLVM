using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace System.Security.Cryptography.X509Certificates
{
    public partial class X509Certificate : IDisposable
    {
        protected byte[] _rawData;
        protected string _subject;
        protected string _issuer;
        protected byte[] _serialBigEndian;
        protected string _serialNumber;
        protected string _thumbprint;
        protected DateTime _notBefore;
        protected DateTime _notAfter;
        protected Oid _signatureAlgorithm;
        protected PublicKey _publicKey;
        protected bool _disposedFlag;

        public X509Certificate() { }

        public X509Certificate(byte[] data)
        {
            if (data == null) throw new ArgumentNullException("data");
            Import(data);
        }

        public X509Certificate(byte[] rawData, string password)
            : this(rawData, password, X509KeyStorageFlags.DefaultKeySet) { }

        public X509Certificate(byte[] rawData, string password, X509KeyStorageFlags keyStorageFlags)
        {
            if (rawData == null) throw new ArgumentNullException("rawData");
            Import(rawData, password, keyStorageFlags);
        }

        public X509Certificate(string fileName)
        {
            if (fileName == null) throw new ArgumentNullException("fileName");
            Import(fileName);
        }

        public X509Certificate(string fileName, string password)
            : this(fileName, password, X509KeyStorageFlags.DefaultKeySet) { }

        public X509Certificate(string fileName, string password, X509KeyStorageFlags keyStorageFlags)
        {
            if (fileName == null) throw new ArgumentNullException("fileName");
            Import(fileName, password, keyStorageFlags);
        }

        public X509Certificate(X509Certificate cert)
        {
            if (cert == null) throw new ArgumentNullException("cert");
            if (cert._rawData != null && cert._rawData.Length > 0)
                Import(cert._rawData);
        }

        public X509Certificate(IntPtr handle)
        {
            if (handle == IntPtr.Zero) throw new ArgumentException("Invalid certificate handle.", "handle");
            throw new NotSupportedException("Importing from native handle is not supported.");
        }

        public virtual IntPtr Handle => IntPtr.Zero;
        public string Issuer => _issuer ?? string.Empty;
        public string Subject => _subject ?? string.Empty;

        public ReadOnlyMemory<byte> SerialNumberBytes
            => _serialBigEndian != null ? new ReadOnlyMemory<byte>(_serialBigEndian) : ReadOnlyMemory<byte>.Empty;

        public virtual byte[] GetRawCertData()
        {
            if (_rawData == null) return Array.Empty<byte>();
            byte[] copy = new byte[_rawData.Length];
            for (int i = 0; i < _rawData.Length; i++) copy[i] = _rawData[i];
            return copy;
        }

        public virtual string GetRawCertDataString()
            => BytesToHex(_rawData);

        public virtual byte[] GetSerialNumber()
        {
            if (_serialBigEndian == null) return Array.Empty<byte>();
            // .NET GetSerialNumber() returns little-endian
            byte[] le = new byte[_serialBigEndian.Length];
            for (int i = 0; i < _serialBigEndian.Length; i++)
                le[i] = _serialBigEndian[_serialBigEndian.Length - 1 - i];
            return le;
        }

        public virtual string GetSerialNumberString() => _serialNumber ?? string.Empty;

        public virtual byte[] GetCertHash() => GetCertHash(HashAlgorithmName.SHA1);

        public virtual byte[] GetCertHash(HashAlgorithmName hashAlgorithm)
        {
            if (_rawData == null) throw new CryptographicException("Certificate is uninitialized.");
            return CryptographicOperations.HashData(hashAlgorithm, (ReadOnlySpan<byte>)_rawData);
        }

        public virtual bool TryGetCertHash(HashAlgorithmName hashAlgorithm, Span<byte> destination, out int bytesWritten)
        {
            byte[] hash = GetCertHash(hashAlgorithm);
            if (destination.Length < hash.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < hash.Length; i++) destination[i] = hash[i];
            bytesWritten = hash.Length;
            return true;
        }

        public virtual string GetCertHashString() => GetCertHashString(HashAlgorithmName.SHA1);

        public virtual string GetCertHashString(HashAlgorithmName hashAlgorithm)
            => BytesToHex(GetCertHash(hashAlgorithm));

        public virtual string GetEffectiveDateString() => _notBefore.ToString();
        public virtual string GetExpirationDateString() => _notAfter.ToString();
        public virtual string GetFormat() => "X509";
        public virtual string GetKeyAlgorithm() => _publicKey?.Oid?.Value ?? string.Empty;
        public virtual byte[] GetKeyAlgorithmParameters() => _publicKey?.EncodedParameters?.RawData ?? Array.Empty<byte>();
        public virtual string GetKeyAlgorithmParametersString() => BytesToHex(GetKeyAlgorithmParameters());
        public virtual byte[] GetPublicKey() => _publicKey?.EncodedKeyValue?.RawData ?? Array.Empty<byte>();
        public virtual string GetPublicKeyString() => BytesToHex(GetPublicKey());

        public virtual byte[] Export(X509ContentType contentType) => Export(contentType, (string)null);

        public virtual byte[] Export(X509ContentType contentType, string password)
        {
            if (contentType == X509ContentType.Cert) return GetRawCertData();
            throw new CryptographicException("Unsupported X.509 export content type.");
        }

        public byte[] ExportPkcs12(Pkcs12ExportPbeParameters exportParameters, string password)
        {
            PbeParameters pbe = exportParameters switch
            {
                Pkcs12ExportPbeParameters.Pkcs12TripleDesSha1 => new PbeParameters(PbeEncryptionAlgorithm.TripleDes3KeyPkcs12, HashAlgorithmName.SHA1, 2048),
                Pkcs12ExportPbeParameters.Pbes2Aes256Sha256 => new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 2048),
                _ => new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 2048)
            };
            return ExportPkcs12(pbe, password);
        }

        public byte[] ExportPkcs12(PbeParameters pbeParameters, string password)
        {
            ArgumentNullException.ThrowIfNull(pbeParameters);
            var col = new X509Certificate2Collection();
            if (this is X509Certificate2 c2)
                col.Add(c2);
            else
                col.Add(new X509Certificate2(GetRawCertData()));
            return Pkcs12Codec.Export(col, pbeParameters, password.AsSpan());
        }

        public virtual void Import(byte[] rawData) => Import(rawData, (string)null, X509KeyStorageFlags.DefaultKeySet);

        public virtual void Import(byte[] rawData, string password, X509KeyStorageFlags keyStorageFlags)
        {
            if (rawData == null) throw new ArgumentNullException("rawData");
            _rawData = (byte[])rawData.Clone();
        }

        public virtual void Import(string fileName) => Import(fileName, (string)null, X509KeyStorageFlags.DefaultKeySet);

        public virtual void Import(string fileName, string password, X509KeyStorageFlags keyStorageFlags)
        {
            if (string.IsNullOrEmpty(fileName)) throw new ArgumentNullException("fileName");
            Import(File.ReadAllBytes(fileName), password, keyStorageFlags);
        }

        public virtual void Reset()
        {
            _rawData = null;
            _subject = null;
            _issuer = null;
            _serialBigEndian = null;
            _serialNumber = null;
            _thumbprint = null;
            _signatureAlgorithm = null;
            _publicKey = null;
            _notBefore = default;
            _notAfter = default;
        }

        public override bool Equals(object obj) => Equals(obj as X509Certificate);

        public virtual bool Equals(X509Certificate other)
        {
            if (other is null) return false;
            if (ReferenceEquals(this, other)) return true;
            if (_rawData == null || other._rawData == null) return false;
            if (_rawData.Length != other._rawData.Length) return false;
            for (int i = 0; i < _rawData.Length; i++)
                if (_rawData[i] != other._rawData[i]) return false;
            return true;
        }

        public override int GetHashCode()
        {
            if (_rawData == null || _rawData.Length == 0) return 0;
            int h = 17;
            for (int i = 0; i < _rawData.Length && i < 16; i++)
                h = h * 31 + _rawData[i];
            return h;
        }

        public override string ToString() => ToString(false);

        public virtual string ToString(bool fVerbose)
        {
            if (_rawData == null) return "System.Security.Cryptography.X509Certificates.X509Certificate";
            var sb = new StringBuilder();
            sb.AppendLine("[Subject]");
            sb.AppendLine("  " + Subject);
            sb.AppendLine();
            sb.AppendLine("[Issuer]");
            sb.AppendLine("  " + Issuer);
            sb.AppendLine();
            sb.AppendLine("[Serial Number]");
            sb.AppendLine("  " + GetSerialNumberString());
            sb.AppendLine();
            sb.AppendLine("[Not Before]");
            sb.AppendLine("  " + _notBefore.ToString());
            sb.AppendLine();
            sb.AppendLine("[Not After]");
            sb.AppendLine("  " + _notAfter.ToString());
            sb.AppendLine();
            sb.AppendLine("[Thumbprint]");
            sb.AppendLine("  " + (_thumbprint ?? GetCertHashString()));
            return sb.ToString();
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            _disposedFlag = true;
        }

        internal static string BytesToHex(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return string.Empty;
            const string hex = "0123456789ABCDEF";
            char[] chars = new char[bytes.Length * 2];
            for (int i = 0; i < bytes.Length; i++)
            {
                byte b = bytes[i];
                chars[i * 2] = hex[(b >> 4) & 0x0F];
                chars[i * 2 + 1] = hex[b & 0x0F];
            }
            return new string(chars);
        }
    }

    public class X509CertificateCollection : IList, ICollection, IEnumerable
    {
        private readonly List<X509Certificate> _list = new List<X509Certificate>();

        public X509CertificateCollection() { }

        public X509CertificateCollection(X509CertificateCollection value)
        {
            AddRange(value);
        }

        public X509CertificateCollection(X509Certificate[] value)
        {
            AddRange(value);
        }

        public X509Certificate this[int index]
        {
            get => _list[index];
            set => _list[index] = value;
        }

        object IList.this[int index]
        {
            get => _list[index];
            set => _list[index] = (X509Certificate)value;
        }

        public int Count => _list.Count;
        public bool IsFixedSize => false;
        public bool IsReadOnly => false;
        public bool IsSynchronized => false;
        public object SyncRoot => this;

        public int Add(X509Certificate value)
        {
            _list.Add(value);
            return _list.Count - 1;
        }

        int IList.Add(object value) => Add((X509Certificate)value);
        public void Clear() => _list.Clear();

        public void AddRange(X509Certificate[] value)
        {
            if (value == null) throw new ArgumentNullException("value");
            for (int i = 0; i < value.Length; i++) _list.Add(value[i]);
        }

        public void AddRange(X509CertificateCollection value)
        {
            if (value == null) throw new ArgumentNullException("value");
            for (int i = 0; i < value.Count; i++) _list.Add(value[i]);
        }

        public bool Contains(X509Certificate value) => _list.Contains(value);
        bool IList.Contains(object value) => value is X509Certificate c && Contains(c);

        public void CopyTo(X509Certificate[] array, int index) => _list.CopyTo(array, index);

        void ICollection.CopyTo(Array array, int index)
        {
            if (array is X509Certificate[] typed) { CopyTo(typed, index); return; }
            if (array is object[] objArr)
            {
                for (int i = 0; i < _list.Count; i++) objArr[index + i] = _list[i];
                return;
            }
            throw new ArgumentException("Invalid array type.", "array");
        }

        public int IndexOf(X509Certificate value) => _list.IndexOf(value);
        int IList.IndexOf(object value) => value is X509Certificate c ? IndexOf(c) : -1;

        public void Insert(int index, X509Certificate value) => _list.Insert(index, value);
        void IList.Insert(int index, object value) => Insert(index, (X509Certificate)value);

        public void Remove(X509Certificate value) => _list.Remove(value);
        void IList.Remove(object value) { if (value is X509Certificate c) Remove(c); }
        public void RemoveAt(int index) => _list.RemoveAt(index);

        public override int GetHashCode()
        {
            int h = 0;
            for (int i = 0; i < _list.Count; i++) h ^= _list[i]?.GetHashCode() ?? 0;
            return h;
        }

        public X509CertificateEnumerator GetEnumerator() => new X509CertificateEnumerator(this);
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        public class X509CertificateEnumerator : IEnumerator
        {
            private readonly X509CertificateCollection _collection;
            private int _current = -1;

            public X509CertificateEnumerator(X509CertificateCollection mappings)
            {
                _collection = mappings;
            }

            public X509Certificate Current => _collection[_current];
            object IEnumerator.Current => Current;

            public bool MoveNext()
            {
                if (_current >= _collection.Count - 1) return false;
                _current++;
                return true;
            }

            public void Reset() => _current = -1;
        }
    }

    public class X509Certificate2Collection : X509CertificateCollection
    {
        public X509Certificate2Collection() { }

        public X509Certificate2Collection(X509Certificate2 certificate)
        {
            Add(certificate);
        }

        public X509Certificate2Collection(X509Certificate2Collection certificates)
        {
            AddRange(certificates);
        }

        public X509Certificate2Collection(X509Certificate2[] certificates)
        {
            AddRange(certificates);
        }

        public new X509Certificate2 this[int index]
        {
            get => (X509Certificate2)base[index];
            set => base[index] = value;
        }

        public int Add(X509Certificate2 certificate)
        {
            if (certificate == null) throw new ArgumentNullException("certificate");
            return base.Add(certificate);
        }

        public void AddRange(X509Certificate2[] certificates)
        {
            if (certificates == null) throw new ArgumentNullException("certificates");
            for (int i = 0; i < certificates.Length; i++) Add(certificates[i]);
        }

        public void AddRange(X509Certificate2Collection certificates)
        {
            if (certificates == null) throw new ArgumentNullException("certificates");
            for (int i = 0; i < certificates.Count; i++) Add(certificates[i]);
        }

        public bool Contains(X509Certificate2 certificate) => base.Contains(certificate);

        public void Insert(int index, X509Certificate2 certificate)
        {
            if (certificate == null) throw new ArgumentNullException("certificate");
            base.Insert(index, certificate);
        }

        public void Remove(X509Certificate2 certificate) => base.Remove(certificate);

        public void RemoveRange(X509Certificate2[] certificates)
        {
            if (certificates == null) throw new ArgumentNullException("certificates");
            for (int i = 0; i < certificates.Length; i++) Remove(certificates[i]);
        }

        public void RemoveRange(X509Certificate2Collection certificates)
        {
            if (certificates == null) throw new ArgumentNullException("certificates");
            for (int i = 0; i < certificates.Count; i++) Remove(certificates[i]);
        }

        public new X509Certificate2Enumerator GetEnumerator() => new X509Certificate2Enumerator(this);

        public X509Certificate2Collection Find(X509FindType findType, object findValue, bool validOnly)
        {
            if (findValue == null) throw new ArgumentNullException("findValue");
            var result = new X509Certificate2Collection();
            for (int i = 0; i < Count; i++)
            {
                X509Certificate2 cert = this[i];
                if (validOnly && !cert.Verify()) continue;
                bool match = false;
                switch (findType)
                {
                    case X509FindType.FindByThumbprint:
                        match = string.Equals(cert.Thumbprint, findValue as string, StringComparison.OrdinalIgnoreCase);
                        break;
                    case X509FindType.FindBySubjectName:
                        match = findValue is string s1 && cert.Subject.IndexOf(s1, StringComparison.OrdinalIgnoreCase) >= 0;
                        break;
                    case X509FindType.FindBySubjectDistinguishedName:
                        match = string.Equals(cert.Subject, findValue as string, StringComparison.OrdinalIgnoreCase);
                        break;
                    case X509FindType.FindByIssuerName:
                        match = findValue is string s2 && cert.Issuer.IndexOf(s2, StringComparison.OrdinalIgnoreCase) >= 0;
                        break;
                    case X509FindType.FindByIssuerDistinguishedName:
                        match = string.Equals(cert.Issuer, findValue as string, StringComparison.OrdinalIgnoreCase);
                        break;
                    case X509FindType.FindBySerialNumber:
                        match = string.Equals(cert.SerialNumber, findValue as string, StringComparison.OrdinalIgnoreCase);
                        break;
                    case X509FindType.FindByTimeValid:
                        if (findValue is DateTime dt1) match = dt1 >= cert.NotBefore && dt1 <= cert.NotAfter;
                        break;
                    case X509FindType.FindByTimeNotYetValid:
                        if (findValue is DateTime dt2) match = dt2 < cert.NotBefore;
                        break;
                    case X509FindType.FindByTimeExpired:
                        if (findValue is DateTime dt3) match = dt3 > cert.NotAfter;
                        break;
                    case X509FindType.FindByExtension:
                        if (findValue is string oid) match = cert.Extensions[oid] != null;
                        break;
                }
                if (match) result.Add(cert);
            }
            return result;
        }

        public X509Certificate2Collection FindByThumbprint(HashAlgorithmName hashAlgorithm, string thumbprint)
        {
            if (thumbprint == null) throw new ArgumentNullException("thumbprint");
            var result = new X509Certificate2Collection();
            for (int i = 0; i < Count; i++)
            {
                if (string.Equals(this[i].GetCertHashString(hashAlgorithm), thumbprint, StringComparison.OrdinalIgnoreCase))
                    result.Add(this[i]);
            }
            return result;
        }

        public X509Certificate2Collection FindByThumbprint(HashAlgorithmName hashAlgorithm, ReadOnlySpan<char> thumbprint)
            => FindByThumbprint(hashAlgorithm, new string(thumbprint));

        public X509Certificate2Collection FindByThumbprint(HashAlgorithmName hashAlgorithm, ReadOnlySpan<byte> thumbprint)
            => FindByThumbprint(hashAlgorithm, X509Certificate.BytesToHex(thumbprint.ToArray()));

        public string ExportCertificatePems()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < Count; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(this[i].ExportCertificatePem());
            }
            return sb.ToString();
        }

        public bool TryExportCertificatePems(Span<char> destination, out int charsWritten)
        {
            string s = ExportCertificatePems();
            if (destination.Length < s.Length) { charsWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) destination[i] = s[i];
            charsWritten = s.Length;
            return true;
        }

        public byte[] Export(X509ContentType contentType) => Export(contentType, null);

        public byte[] Export(X509ContentType contentType, string password)
        {
            if (contentType == X509ContentType.Cert && Count > 0) return this[0].RawData;
            throw new CryptographicException("Unsupported export content type.");
        }

        public byte[] ExportPkcs12(Pkcs12ExportPbeParameters exportParameters, string password)
        {
            PbeParameters pbe = exportParameters switch
            {
                Pkcs12ExportPbeParameters.Pkcs12TripleDesSha1 => new PbeParameters(PbeEncryptionAlgorithm.TripleDes3KeyPkcs12, HashAlgorithmName.SHA1, 2048),
                Pkcs12ExportPbeParameters.Pbes2Aes256Sha256 => new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 2048),
                _ => new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 2048)
            };
            return ExportPkcs12(pbe, password);
        }

        public byte[] ExportPkcs12(PbeParameters pbeParameters, string password)
        {
            ArgumentNullException.ThrowIfNull(pbeParameters);
            return Pkcs12Codec.Export(this, pbeParameters, password.AsSpan());
        }

        public string ExportPkcs7Pem() => throw new NotSupportedException("PKCS#7 PEM export is not supported.");
        public bool TryExportPkcs7Pem(Span<char> destination, out int charsWritten) { charsWritten = 0; return false; }

        public void Import(byte[] rawData) => Add(new X509Certificate2(rawData));
        public void Import(ReadOnlySpan<byte> rawData) => Add(new X509Certificate2(rawData));
        public void Import(byte[] rawData, string password, X509KeyStorageFlags keyStorageFlags) => Add(new X509Certificate2(rawData, password, keyStorageFlags));
        public void Import(ReadOnlySpan<byte> rawData, string password, X509KeyStorageFlags keyStorageFlags) => Add(new X509Certificate2(rawData, password.AsSpan(), keyStorageFlags));
        public void Import(ReadOnlySpan<byte> rawData, ReadOnlySpan<char> password, X509KeyStorageFlags keyStorageFlags) => Add(new X509Certificate2(rawData, password, keyStorageFlags));
        public void Import(string fileName) => Add(new X509Certificate2(fileName));
        public void Import(string fileName, string password, X509KeyStorageFlags keyStorageFlags) => Add(new X509Certificate2(fileName, password, keyStorageFlags));
        public void Import(string fileName, ReadOnlySpan<char> password, X509KeyStorageFlags keyStorageFlags) => Add(new X509Certificate2(fileName, password, keyStorageFlags));

        public void ImportFromPem(ReadOnlySpan<char> certPem)
        {
            int pos = 0;
            while (pos < certPem.Length)
            {
                ReadOnlySpan<char> slice = certPem.Slice(pos);
                if (!PemEncoding.TryFind(slice, out PemFields fields)) break;
                ReadOnlySpan<char> label = slice[fields.Label];
                if (label.SequenceEqual("CERTIFICATE".AsSpan()))
                {
                    byte[] der = Convert.FromBase64String(new string(slice[fields.Base64Data]));
                    Add(new X509Certificate2(der));
                }
                pos += fields.Location.End.GetOffset(slice.Length);
            }
        }

        public void ImportFromPemFile(string certPemFilePath)
        {
            if (certPemFilePath == null) throw new ArgumentNullException("certPemFilePath");
            ImportFromPem(File.ReadAllText(certPemFilePath).AsSpan());
        }
    }

    public sealed class X509Certificate2Enumerator : IEnumerator
    {
        private readonly X509Certificate2Collection _collection;
        private int _current = -1;

        internal X509Certificate2Enumerator(X509Certificate2Collection collection)
        {
            _collection = collection;
        }

        public X509Certificate2 Current => _collection[_current];
        object IEnumerator.Current => Current;

        public bool MoveNext()
        {
            if (_current >= _collection.Count - 1) return false;
            _current++;
            return true;
        }

        public void Reset() => _current = -1;
    }

    public static partial class X509CertificateLoader
    {
        public static X509Certificate2 LoadCertificate(byte[] data)
            => new X509Certificate2(data);

        public static X509Certificate2 LoadCertificate(ReadOnlySpan<byte> data)
            => new X509Certificate2(data);

        public static X509Certificate2 LoadCertificateFromFile(string path)
            => new X509Certificate2(path);
    }

    /// <summary>
    /// Minimal RFC 7292 PKCS#12 PFX DER builder and parser supporting CertBag, PKCS8ShroudedKeyBag (PBES2),
    /// RFC 7292 §B.2 MAC KDF (HMAC-SHA256 / HMAC-SHA1), and Pkcs12LoaderLimits enforcement.
    /// </summary>
    internal static class Pkcs12Codec
    {
        private const string OidData = "1.2.840.113549.1.7.1";
        private const string OidPkcs8ShroudedKeyBag = "1.2.840.113549.1.12.10.1.2";
        private const string OidCertBag = "1.2.840.113549.1.12.10.1.3";
        private const string OidX509Certificate = "1.2.840.113549.1.9.22.1";
        private const string OidSha1 = "1.3.14.3.2.26";
        private const string OidSha256 = "2.16.840.1.101.3.4.2.1";

        internal static byte[] Export(X509Certificate2Collection certificates, PbeParameters pbeParameters, ReadOnlySpan<char> password)
        {
            var bags = new List<byte[]>();
            for (int i = 0; i < certificates.Count; i++)
            {
                X509Certificate2 cert = certificates[i];
                byte[] certRaw = cert.RawData;
                if (certRaw != null && certRaw.Length > 0)
                {
                    byte[] certBagValue = Asn1Helper.EncodeSequence(
                        Asn1Helper.EncodeOid(OidX509Certificate),
                        Asn1Helper.EncodeContextSpecific(0, true, Asn1Helper.EncodeOctetString(certRaw)));
                    byte[] safeBag = Asn1Helper.EncodeSequence(
                        Asn1Helper.EncodeOid(OidCertBag),
                        Asn1Helper.EncodeContextSpecific(0, true, certBagValue));
                    bags.Add(safeBag);
                }

                AsymmetricAlgorithm priv = cert.PrivateKey;
                if (priv != null)
                {
                    byte[] encPkcs8 = ExportEncryptedPrivateKey(priv, password, pbeParameters);
                    if (encPkcs8 != null)
                    {
                        byte[] keyBag = Asn1Helper.EncodeSequence(
                            Asn1Helper.EncodeOid(OidPkcs8ShroudedKeyBag),
                            Asn1Helper.EncodeContextSpecific(0, true, encPkcs8));
                        bags.Add(keyBag);
                    }
                }
            }

            byte[] safeContents = Asn1Helper.EncodeSequence(bags);
            byte[] contentInfo = Asn1Helper.EncodeSequence(
                Asn1Helper.EncodeOid(OidData),
                Asn1Helper.EncodeContextSpecific(0, true, Asn1Helper.EncodeOctetString(safeContents)));
            byte[] authSafeBytes = Asn1Helper.EncodeSequence(contentInfo);

            byte[] authSafeCi = Asn1Helper.EncodeSequence(
                Asn1Helper.EncodeOid(OidData),
                Asn1Helper.EncodeContextSpecific(0, true, Asn1Helper.EncodeOctetString(authSafeBytes)));

            HashAlgorithmName macHash = pbeParameters.HashAlgorithm == HashAlgorithmName.SHA1
                ? HashAlgorithmName.SHA1
                : HashAlgorithmName.SHA256;
            string macOid = macHash == HashAlgorithmName.SHA1 ? OidSha1 : OidSha256;
            int macLen = macHash == HashAlgorithmName.SHA1 ? 20 : 32;
            byte[] macSalt = RandomNumberGenerator.GetBytes(16);
            int macIter = pbeParameters.IterationCount;
            byte[] macKey = DerivePkcs12MacKey(password, macSalt, macIter, macHash, macLen);
            byte[] macValue;
            try
            {
                macValue = CryptographicOperations.HmacData(macHash, macKey, authSafeBytes);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(macKey);
            }

            byte[] digestInfo = Asn1Helper.EncodeSequence(
                Pkcs8PbeCodec.EncodeAlgorithmIdentifier(macOid, Asn1Helper.EncodeNull()),
                Asn1Helper.EncodeOctetString(macValue));
            byte[] macData = Asn1Helper.EncodeSequence(
                digestInfo,
                Asn1Helper.EncodeOctetString(macSalt),
                Asn1Helper.EncodeInteger(macIter));

            return Asn1Helper.EncodeSequence(Asn1Helper.EncodeInteger(3), authSafeCi, macData);
        }

        internal static X509Certificate2Collection LoadCollection(
            ReadOnlySpan<byte> data,
            ReadOnlySpan<char> password,
            Pkcs12LoaderLimits loaderLimits)
        {
            Pkcs12LoaderLimits limits = loaderLimits ?? Pkcs12LoaderLimits.Defaults;
            int off = 0;
            ReadOnlySpan<byte> pfxSeq = Asn1Helper.ReadTlvExpect(data, ref off, Asn1Helper.TagSequence);

            int pOff = 0;
            ReadOnlySpan<byte> ver = Asn1Helper.ReadTlvExpect(pfxSeq, ref pOff, Asn1Helper.TagInteger);
            if (ver.Length == 0 || ver[0] != 3)
                throw new CryptographicException("Unsupported PKCS#12 PFX version.");

            ReadOnlySpan<byte> authSafeCi = Asn1Helper.ReadTlvExpect(pfxSeq, ref pOff, Asn1Helper.TagSequence);
            int ciOff = 0;
            string ciOid = Asn1Helper.ReadOid(authSafeCi, ref ciOff);
            if (!string.Equals(ciOid, OidData, StringComparison.Ordinal))
                throw new CryptographicException($"Unsupported PKCS#12 authSafe ContentInfo OID '{ciOid}'.");
            ReadOnlySpan<byte> ciCtx = Asn1Helper.ReadTlvExpect(authSafeCi, ref ciOff, 0xA0);
            int octOff = 0;
            ReadOnlySpan<byte> authSafeBytes = Asn1Helper.ReadTlvExpect(ciCtx, ref octOff, Asn1Helper.TagOctetString);

            // Optional MacData verification
            if (pOff < pfxSeq.Length && pfxSeq[pOff] == Asn1Helper.TagSequence)
            {
                ReadOnlySpan<byte> macSeq = Asn1Helper.ReadTlvExpect(pfxSeq, ref pOff, Asn1Helper.TagSequence);
                int mOff = 0;
                ReadOnlySpan<byte> digestInfo = Asn1Helper.ReadTlvExpect(macSeq, ref mOff, Asn1Helper.TagSequence);
                ReadOnlySpan<byte> macSalt = Asn1Helper.ReadTlvExpect(macSeq, ref mOff, Asn1Helper.TagOctetString);
                int macIter = 1;
                if (mOff < macSeq.Length && macSeq[mOff] == Asn1Helper.TagInteger)
                {
                    ReadOnlySpan<byte> iterVal = Asn1Helper.ReadTlvExpect(macSeq, ref mOff, Asn1Helper.TagInteger);
                    macIter = 0;
                    for (int i = 0; i < iterVal.Length; i++) macIter = (macIter << 8) | iterVal[i];
                }

                if (limits.MacIterationLimit.HasValue && macIter > limits.MacIterationLimit.Value)
                    throw new Pkcs12LoadLimitExceededException("PKCS#12 MAC iteration count exceeds limit.");

                int diOff = 0;
                (string macAlgOid, _) = Pkcs8PbeCodec.ReadAlgorithmIdentifier(digestInfo, ref diOff);
                ReadOnlySpan<byte> expectedMac = Asn1Helper.ReadTlvExpect(digestInfo, ref diOff, Asn1Helper.TagOctetString);
                HashAlgorithmName macHash = macAlgOid switch
                {
                    OidSha1 => HashAlgorithmName.SHA1,
                    OidSha256 => HashAlgorithmName.SHA256,
                    "2.16.840.1.101.3.4.2.2" => HashAlgorithmName.SHA384,
                    "2.16.840.1.101.3.4.2.3" => HashAlgorithmName.SHA512,
                    _ => throw new CryptographicException($"Unsupported PKCS#12 MAC digest OID '{macAlgOid}'.")
                };
                int macLen = expectedMac.Length;
                byte[] macKey = DerivePkcs12MacKey(password, macSalt.ToArray(), macIter, macHash, macLen);
                try
                {
                    byte[] computed = CryptographicOperations.HmacData(macHash, macKey, authSafeBytes);
                    if (!CryptographicOperations.FixedTimeEquals(computed, expectedMac))
                        throw new CryptographicException("The specified network password is not correct.");
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(macKey);
                }
            }

            var certs = new X509Certificate2Collection();
            AsymmetricAlgorithm pendingKey = null;
            int certCount = 0;
            int keyCount = 0;

            int asOff = 0;
            ReadOnlySpan<byte> asSeq = Asn1Helper.ReadTlvExpect(authSafeBytes, ref asOff, Asn1Helper.TagSequence);
            int innerOff = 0;
            while (innerOff < asSeq.Length)
            {
                ReadOnlySpan<byte> partCi = Asn1Helper.ReadTlvExpect(asSeq, ref innerOff, Asn1Helper.TagSequence);
                int pCiOff = 0;
                string partOid = Asn1Helper.ReadOid(partCi, ref pCiOff);
                if (!string.Equals(partOid, OidData, StringComparison.Ordinal))
                {
                    if (limits.IgnoreEncryptedAuthSafes) continue;
                    throw new CryptographicException($"Unsupported PKCS#12 SafeContent OID '{partOid}'.");
                }
                ReadOnlySpan<byte> pCtx = Asn1Helper.ReadTlvExpect(partCi, ref pCiOff, 0xA0);
                int pOctOff = 0;
                ReadOnlySpan<byte> safeContentsBytes = Asn1Helper.ReadTlvExpect(pCtx, ref pOctOff, Asn1Helper.TagOctetString);

                int scOff = 0;
                ReadOnlySpan<byte> scSeq = Asn1Helper.ReadTlvExpect(safeContentsBytes, ref scOff, Asn1Helper.TagSequence);
                int bagOff = 0;
                while (bagOff < scSeq.Length)
                {
                    ReadOnlySpan<byte> bagSeq = Asn1Helper.ReadTlvExpect(scSeq, ref bagOff, Asn1Helper.TagSequence);
                    int bOff = 0;
                    string bagId = Asn1Helper.ReadOid(bagSeq, ref bOff);
                    ReadOnlySpan<byte> bagValCtx = Asn1Helper.ReadTlvExpect(bagSeq, ref bOff, 0xA0);

                    if (string.Equals(bagId, OidCertBag, StringComparison.Ordinal))
                    {
                        certCount++;
                        if (limits.MaxCertificates.HasValue && certCount > limits.MaxCertificates.Value)
                            throw new Pkcs12LoadLimitExceededException("PKCS#12 certificate count exceeds limit.");

                        int cbOff = 0;
                        ReadOnlySpan<byte> cbSeq = Asn1Helper.ReadTlvExpect(bagValCtx, ref cbOff, Asn1Helper.TagSequence);
                        int cbiOff = 0;
                        string certTypeOid = Asn1Helper.ReadOid(cbSeq, ref cbiOff);
                        if (string.Equals(certTypeOid, OidX509Certificate, StringComparison.Ordinal))
                        {
                            ReadOnlySpan<byte> certCtx = Asn1Helper.ReadTlvExpect(cbSeq, ref cbiOff, 0xA0);
                            int cOctOff = 0;
                            ReadOnlySpan<byte> certDer = Asn1Helper.ReadTlvExpect(certCtx, ref cOctOff, Asn1Helper.TagOctetString);
                            certs.Add(new X509Certificate2(certDer));
                        }
                    }
                    else if (string.Equals(bagId, OidPkcs8ShroudedKeyBag, StringComparison.Ordinal) && !limits.IgnorePrivateKeys)
                    {
                        keyCount++;
                        if (limits.MaxKeys.HasValue && keyCount > limits.MaxKeys.Value)
                            throw new Pkcs12LoadLimitExceededException("PKCS#12 key count exceeds limit.");

                        byte[] pkcs8 = Pkcs8PbeCodec.DecryptPrivateKeyInfo(bagValCtx, password, out _);
                        try
                        {
                            pendingKey = ImportPrivateKeyFromPkcs8(pkcs8);
                        }
                        finally
                        {
                            CryptographicOperations.ZeroMemory(pkcs8);
                        }
                    }
                }
            }

            if (pendingKey != null && certs.Count > 0)
            {
                certs[0].PrivateKey = pendingKey;
            }

            return certs;
        }

        private static byte[] ExportEncryptedPrivateKey(AsymmetricAlgorithm priv, ReadOnlySpan<char> password, PbeParameters pbeParameters)
        {
            if (priv is RSA rsa)
                return rsa.ExportEncryptedPkcs8PrivateKey(password, pbeParameters);
            if (priv is ECDsa ecdsa)
                return ecdsa.ExportEncryptedPkcs8PrivateKey(password, pbeParameters);
            if (priv is DSA dsa)
                return dsa.ExportEncryptedPkcs8PrivateKey(password, pbeParameters);
            return null;
        }

        internal static AsymmetricAlgorithm ImportPrivateKeyFromPkcs8(ReadOnlySpan<byte> pkcs8)
        {
            (string oid, _, byte[] privBytes, _) = Pkcs8PbeCodec.DecodePrivateKeyInfo(pkcs8);
            if (string.Equals(oid, Asn1Helper.OidRsaEncryption, StringComparison.Ordinal))
            {
                RSA rsa = RSA.Create();
                rsa.ImportParameters(Asn1Helper.DecodeRsaPrivateKeyPkcs1(privBytes, out _));
                return rsa;
            }
            if (string.Equals(oid, Asn1Helper.OidEcPublicKey, StringComparison.Ordinal))
            {
                ECDsa ecdsa = ECDsa.Create();
                ecdsa.ImportParameters(Pkcs8PbeCodec.DecodeEcPrivateKeyInfo(pkcs8, out _));
                return ecdsa;
            }
            if (string.Equals(oid, Pkcs8PbeCodec.OidDsa, StringComparison.Ordinal))
            {
                DSA dsa = DSA.Create();
                dsa.ImportParameters(Pkcs8PbeCodec.DecodeDsaPrivateKeyInfo(pkcs8, out _));
                return dsa;
            }
            throw new CryptographicException($"Unsupported PKCS#8 private key OID '{oid}'.");
        }

        // RFC 7292 Appendix B.2 Key Derivation (id = 3 for MAC key)
        private static byte[] DerivePkcs12MacKey(ReadOnlySpan<char> password, byte[] salt, int iterations, HashAlgorithmName hashAlgorithm, int keyLength)
        {
            int v = (hashAlgorithm == HashAlgorithmName.SHA384 || hashAlgorithm == HashAlgorithmName.SHA512) ? 128 : 64;

            byte[] D = new byte[v];
            for (int i = 0; i < v; i++) D[i] = 3; // ID=3 (integrity/MAC key)

            byte[] passBytes = new byte[(password.Length + 1) * 2];
            for (int i = 0; i < password.Length; i++)
            {
                passBytes[i * 2] = (byte)(password[i] >> 8);
                passBytes[i * 2 + 1] = (byte)password[i];
            }

            int sLen = v * ((salt.Length + v - 1) / v);
            int pLen = v * ((passBytes.Length + v - 1) / v);
            byte[] I = new byte[sLen + pLen];
            for (int i = 0; i < sLen; i++) I[i] = salt[i % salt.Length];
            for (int i = 0; i < pLen; i++) I[sLen + i] = passBytes[i % passBytes.Length];

            byte[] derived = new byte[keyLength];
            int pos = 0;
            byte[] buf = new byte[D.Length + I.Length];
            while (pos < keyLength)
            {
                Buffer.BlockCopy(D, 0, buf, 0, D.Length);
                Buffer.BlockCopy(I, 0, buf, D.Length, I.Length);
                byte[] A = CryptographicOperations.HashData(hashAlgorithm, (ReadOnlySpan<byte>)buf);
                for (int r = 1; r < iterations; r++)
                    A = CryptographicOperations.HashData(hashAlgorithm, (ReadOnlySpan<byte>)A);

                int copy = Math.Min(A.Length, keyLength - pos);
                Buffer.BlockCopy(A, 0, derived, pos, copy);
                pos += copy;
            }
            CryptographicOperations.ZeroMemory(passBytes);
            CryptographicOperations.ZeroMemory(I);
            CryptographicOperations.ZeroMemory(buf);
            return derived;
        }
    }
}
