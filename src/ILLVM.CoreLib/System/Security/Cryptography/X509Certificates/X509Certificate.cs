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
            => throw new PlatformNotSupportedException("PKCS#12 export is not supported.");

        public byte[] ExportPkcs12(PbeParameters pbeParameters, string password)
            => throw new PlatformNotSupportedException("PKCS#12 export is not supported.");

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
            => throw new PlatformNotSupportedException("PKCS#12 export is not supported.");

        public byte[] ExportPkcs12(PbeParameters pbeParameters, string password)
            => throw new PlatformNotSupportedException("PKCS#12 export is not supported.");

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
}
