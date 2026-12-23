using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Text;

namespace System.Security.Cryptography.X509Certificates
{
    public class X509Extension : AsnEncodedData
    {
        private bool _critical;

        protected X509Extension() : base() { }

        public X509Extension(AsnEncodedData encodedExtension, bool critical)
            : base(encodedExtension)
        {
            _critical = critical;
        }

        public X509Extension(Oid oid, byte[] rawData, bool critical)
            : base(oid, rawData)
        {
            _critical = critical;
        }

        public X509Extension(Oid oid, ReadOnlySpan<byte> rawData, bool critical)
            : base(oid, rawData)
        {
            _critical = critical;
        }

        public X509Extension(string oid, byte[] rawData, bool critical)
            : base(oid, rawData)
        {
            _critical = critical;
        }

        public X509Extension(string oid, ReadOnlySpan<byte> rawData, bool critical)
            : base(oid, rawData)
        {
            _critical = critical;
        }

        public bool Critical
        {
            get => _critical;
            set => _critical = value;
        }

        public override void CopyFrom(AsnEncodedData asnEncodedData)
        {
            base.CopyFrom(asnEncodedData);
            if (asnEncodedData is X509Extension ext)
                _critical = ext._critical;
        }
    }

    public sealed class X509ExtensionCollection : ICollection, IEnumerable
    {
        private readonly List<X509Extension> _list = new List<X509Extension>();

        public X509ExtensionCollection() { }

        public int Count => _list.Count;
        public bool IsSynchronized => false;
        public object SyncRoot => this;
        public X509Extension this[int index] => _list[index];

        public X509Extension this[string oid]
        {
            get
            {
                for (int i = 0; i < _list.Count; i++)
                {
                    X509Extension ext = _list[i];
                    if (ext.Oid != null &&
                        (string.Equals(ext.Oid.Value, oid, StringComparison.Ordinal) ||
                         string.Equals(ext.Oid.FriendlyName, oid, StringComparison.OrdinalIgnoreCase)))
                        return ext;
                }
                return null;
            }
        }

        public int Add(X509Extension extension)
        {
            if (extension == null) throw new ArgumentNullException("extension");
            _list.Add(extension);
            return _list.Count - 1;
        }

        public void CopyTo(X509Extension[] array, int index) => _list.CopyTo(array, index);

        void ICollection.CopyTo(Array array, int index)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (array.Rank != 1) throw new ArgumentException("Multidimensional array is not supported.", "array");
            if (index < 0 || index + _list.Count > array.Length) throw new ArgumentOutOfRangeException("index");
            if (array is X509Extension[] typed) { CopyTo(typed, index); return; }
            if (array is object[] objArr)
            {
                for (int i = 0; i < _list.Count; i++) objArr[index + i] = _list[i];
                return;
            }
            throw new ArgumentException("Invalid array type.", "array");
        }

        public X509ExtensionEnumerator GetEnumerator() => new X509ExtensionEnumerator(this);
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    public sealed class X509ExtensionEnumerator : IEnumerator
    {
        private readonly X509ExtensionCollection _collection;
        private int _current = -1;

        internal X509ExtensionEnumerator(X509ExtensionCollection collection)
        {
            _collection = collection;
        }

        public X509Extension Current => _collection[_current];
        object IEnumerator.Current => Current;

        public bool MoveNext()
        {
            if (_current >= _collection.Count - 1) return false;
            _current++;
            return true;
        }

        public void Reset() => _current = -1;
    }

    public sealed class X509BasicConstraintsExtension : X509Extension
    {
        private const string OidValue = "2.5.29.19";
        private bool _certificateAuthority;
        private bool _hasPathLengthConstraint;
        private int _pathLengthConstraint;
        private bool _decoded;

        public X509BasicConstraintsExtension()
        {
            Oid = new Oid(OidValue, "Basic Constraints");
        }

        public X509BasicConstraintsExtension(AsnEncodedData encodedBasicConstraints, bool critical)
            : base(encodedBasicConstraints, critical)
        {
            Oid = new Oid(OidValue, "Basic Constraints");
        }

        public X509BasicConstraintsExtension(bool certificateAuthority, bool hasPathLengthConstraint, int pathLengthConstraint, bool critical)
            : base(new Oid(OidValue, "Basic Constraints"), Encode(certificateAuthority, hasPathLengthConstraint, pathLengthConstraint), critical)
        {
            _certificateAuthority = certificateAuthority;
            _hasPathLengthConstraint = hasPathLengthConstraint;
            _pathLengthConstraint = pathLengthConstraint;
            _decoded = true;
        }

        public bool CertificateAuthority { get { EnsureDecoded(); return _certificateAuthority; } }
        public bool HasPathLengthConstraint { get { EnsureDecoded(); return _hasPathLengthConstraint; } }
        public int PathLengthConstraint { get { EnsureDecoded(); return _pathLengthConstraint; } }

        public override void CopyFrom(AsnEncodedData asnEncodedData)
        {
            base.CopyFrom(asnEncodedData);
            _decoded = false;
        }

        private void EnsureDecoded()
        {
            if (_decoded) return;
            _decoded = true;
            _certificateAuthority = false;
            _hasPathLengthConstraint = false;
            _pathLengthConstraint = 0;
            if (RawData == null || RawData.Length == 0) return;
            int off = 0;
            ReadOnlySpan<byte> seq = Asn1Helper.ReadTlvExpect(RawData, ref off, Asn1Helper.TagSequence);
            int seqOff = 0;
            if (seqOff < seq.Length && Asn1Helper.TryReadTlv(seq, ref seqOff, out byte tag1, out ReadOnlySpan<byte> val1))
            {
                if (tag1 == Asn1Helper.TagBoolean)
                {
                    _certificateAuthority = val1.Length > 0 && val1[0] != 0;
                    if (seqOff < seq.Length && Asn1Helper.TryReadTlv(seq, ref seqOff, out byte tag2, out ReadOnlySpan<byte> val2) && tag2 == Asn1Helper.TagInteger)
                    {
                        _hasPathLengthConstraint = true;
                        _pathLengthConstraint = ReadInt(val2);
                    }
                }
                else if (tag1 == Asn1Helper.TagInteger)
                {
                    _hasPathLengthConstraint = true;
                    _pathLengthConstraint = ReadInt(val1);
                }
            }
        }

        private static int ReadInt(ReadOnlySpan<byte> val)
        {
            int acc = 0;
            for (int i = 0; i < val.Length; i++) acc = (acc << 8) | val[i];
            return acc;
        }

        private static byte[] Encode(bool ca, bool hasPathLen, int pathLen)
        {
            if (hasPathLen && pathLen < 0) throw new ArgumentOutOfRangeException("pathLengthConstraint");
            var items = new List<byte[]>(2);
            if (ca) items.Add(Asn1Helper.EncodeBoolean(true));
            if (hasPathLen) items.Add(Asn1Helper.EncodeInteger(pathLen));
            return Asn1Helper.EncodeSequence(items);
        }

        public static X509BasicConstraintsExtension CreateForCertificateAuthority(int? pathLengthConstraint = null)
            => new X509BasicConstraintsExtension(true, pathLengthConstraint.HasValue, pathLengthConstraint ?? 0, true);

        public static X509BasicConstraintsExtension CreateForEndEntity(bool critical = false)
            => new X509BasicConstraintsExtension(false, false, 0, critical);
    }

    public sealed class X509KeyUsageExtension : X509Extension
    {
        private const string OidValue = "2.5.29.15";
        private X509KeyUsageFlags _keyUsages;
        private bool _decoded;

        public X509KeyUsageExtension()
        {
            Oid = new Oid(OidValue, "Key Usage");
        }

        public X509KeyUsageExtension(AsnEncodedData encodedKeyUsage, bool critical)
            : base(encodedKeyUsage, critical)
        {
            Oid = new Oid(OidValue, "Key Usage");
        }

        public X509KeyUsageExtension(X509KeyUsageFlags keyUsages, bool critical)
            : base(new Oid(OidValue, "Key Usage"), Encode(keyUsages), critical)
        {
            _keyUsages = keyUsages;
            _decoded = true;
        }

        public X509KeyUsageFlags KeyUsages { get { EnsureDecoded(); return _keyUsages; } }

        public override void CopyFrom(AsnEncodedData asnEncodedData)
        {
            base.CopyFrom(asnEncodedData);
            _decoded = false;
        }

        private void EnsureDecoded()
        {
            if (_decoded) return;
            _decoded = true;
            _keyUsages = X509KeyUsageFlags.None;
            if (RawData == null || RawData.Length == 0) return;
            int off = 0;
            byte[] bits = Asn1Helper.ReadBitStringBytes(RawData, ref off);
            int val = 0;
            if (bits.Length >= 1) val |= bits[0];
            if (bits.Length >= 2) val |= (bits[1] << 8);
            _keyUsages = (X509KeyUsageFlags)val;
        }

        private static byte[] Encode(X509KeyUsageFlags flags)
        {
            ushort v = (ushort)flags;
            if ((v & 0xFF00) != 0)
                return Asn1Helper.EncodeBitString(new byte[] { (byte)(v & 0xFF), (byte)(v >> 8) }, 0);
            return Asn1Helper.EncodeBitString(new byte[] { (byte)(v & 0xFF) }, 0);
        }
    }

    public sealed class X509EnhancedKeyUsageExtension : X509Extension
    {
        private const string OidValue = "2.5.29.37";
        private OidCollection _oids;

        public X509EnhancedKeyUsageExtension()
        {
            Oid = new Oid(OidValue, "Enhanced Key Usage");
        }

        public X509EnhancedKeyUsageExtension(AsnEncodedData encodedEnhancedKeyUsages, bool critical)
            : base(encodedEnhancedKeyUsages, critical)
        {
            Oid = new Oid(OidValue, "Enhanced Key Usage");
        }

        public X509EnhancedKeyUsageExtension(OidCollection enhancedKeyUsages, bool critical)
            : base(new Oid(OidValue, "Enhanced Key Usage"), Encode(enhancedKeyUsages), critical)
        {
        }

        public OidCollection EnhancedKeyUsages
        {
            get
            {
                if (_oids != null) return _oids;
                var col = new OidCollection();
                if (RawData != null && RawData.Length > 0)
                {
                    int off = 0;
                    ReadOnlySpan<byte> seq = Asn1Helper.ReadTlvExpect(RawData, ref off, Asn1Helper.TagSequence);
                    int seqOff = 0;
                    while (seqOff < seq.Length)
                        col.Add(new Oid(Asn1Helper.ReadOid(seq, ref seqOff)));
                }
                _oids = col;
                return col;
            }
        }

        public override void CopyFrom(AsnEncodedData asnEncodedData)
        {
            base.CopyFrom(asnEncodedData);
            _oids = null;
        }

        private static byte[] Encode(OidCollection oids)
        {
            if (oids == null) throw new ArgumentNullException("enhancedKeyUsages");
            var items = new List<byte[]>(oids.Count);
            for (int i = 0; i < oids.Count; i++)
                items.Add(Asn1Helper.EncodeOid(oids[i].Value));
            return Asn1Helper.EncodeSequence(items);
        }
    }

    public sealed class X509SubjectKeyIdentifierExtension : X509Extension
    {
        private const string OidValue = "2.5.29.14";
        private byte[] _ski;

        public X509SubjectKeyIdentifierExtension()
        {
            Oid = new Oid(OidValue, "Subject Key Identifier");
        }

        public X509SubjectKeyIdentifierExtension(AsnEncodedData encodedSubjectKeyIdentifier, bool critical)
            : base(encodedSubjectKeyIdentifier, critical)
        {
            Oid = new Oid(OidValue, "Subject Key Identifier");
        }

        public X509SubjectKeyIdentifierExtension(byte[] subjectKeyIdentifier, bool critical)
            : this((ReadOnlySpan<byte>)(subjectKeyIdentifier ?? throw new ArgumentNullException("subjectKeyIdentifier")), critical) { }

        public X509SubjectKeyIdentifierExtension(ReadOnlySpan<byte> subjectKeyIdentifier, bool critical)
            : base(new Oid(OidValue, "Subject Key Identifier"), Asn1Helper.EncodeOctetString(subjectKeyIdentifier.ToArray()), critical)
        {
            _ski = subjectKeyIdentifier.ToArray();
        }

        public X509SubjectKeyIdentifierExtension(string subjectKeyIdentifier, bool critical)
            : this(FromHex(subjectKeyIdentifier), critical) { }

        public X509SubjectKeyIdentifierExtension(PublicKey key, bool critical)
            : this(key, X509SubjectKeyIdentifierHashAlgorithm.Sha1, critical) { }

        public X509SubjectKeyIdentifierExtension(PublicKey key, X509SubjectKeyIdentifierHashAlgorithm algorithm, bool critical)
            : this(ComputeHash(key, algorithm), critical) { }

        public ReadOnlyMemory<byte> SubjectKeyIdentifierBytes
        {
            get
            {
                EnsureDecoded();
                return new ReadOnlyMemory<byte>(_ski);
            }
        }

        public string SubjectKeyIdentifier
        {
            get
            {
                EnsureDecoded();
                const string hex = "0123456789ABCDEF";
                char[] chars = new char[_ski.Length * 2];
                for (int i = 0; i < _ski.Length; i++)
                {
                    chars[i * 2] = hex[_ski[i] >> 4];
                    chars[i * 2 + 1] = hex[_ski[i] & 0x0F];
                }
                return new string(chars);
            }
        }

        public override void CopyFrom(AsnEncodedData asnEncodedData)
        {
            base.CopyFrom(asnEncodedData);
            _ski = null;
        }

        private void EnsureDecoded()
        {
            if (_ski != null) return;
            if (RawData == null || RawData.Length == 0) { _ski = Array.Empty<byte>(); return; }
            int off = 0;
            _ski = Asn1Helper.ReadTlvExpect(RawData, ref off, Asn1Helper.TagOctetString).ToArray();
        }

        private static byte[] FromHex(string hex)
        {
            if (hex == null) throw new ArgumentNullException("subjectKeyIdentifier");
            if ((hex.Length % 2) != 0) throw new FormatException("Invalid hex string.");
            byte[] res = new byte[hex.Length / 2];
            for (int i = 0; i < res.Length; i++)
                res[i] = (byte)((ParseHexNibble(hex[i * 2]) << 4) | ParseHexNibble(hex[i * 2 + 1]));
            return res;
        }

        private static int ParseHexNibble(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            throw new FormatException("Invalid hex character.");
        }

        private static byte[] ComputeHash(PublicKey key, X509SubjectKeyIdentifierHashAlgorithm algorithm)
        {
            if (key == null) throw new ArgumentNullException("key");
            byte[] data = key.EncodedKeyValue.RawData;
            switch (algorithm)
            {
                case X509SubjectKeyIdentifierHashAlgorithm.Sha1:
                case X509SubjectKeyIdentifierHashAlgorithm.CapiSha1:
                    return SHA1.HashData(data);
                case X509SubjectKeyIdentifierHashAlgorithm.ShortSha1:
                {
                    byte[] h = SHA1.HashData(data);
                    byte[] s = new byte[8];
                    for (int i = 0; i < 8; i++) s[i] = h[12 + i];
                    s[0] = (byte)((s[0] & 0x0F) | 0x40);
                    return s;
                }
                case X509SubjectKeyIdentifierHashAlgorithm.Sha256:
                    return SHA256.HashData(data);
                case X509SubjectKeyIdentifierHashAlgorithm.Sha384:
                    return SHA384.HashData(data);
                case X509SubjectKeyIdentifierHashAlgorithm.Sha512:
                    return SHA512.HashData(data);
                case X509SubjectKeyIdentifierHashAlgorithm.ShortSha256:
                    return Truncate8(SHA256.HashData(data));
                case X509SubjectKeyIdentifierHashAlgorithm.ShortSha384:
                    return Truncate8(SHA384.HashData(data));
                case X509SubjectKeyIdentifierHashAlgorithm.ShortSha512:
                    return Truncate8(SHA512.HashData(data));
                default:
                    throw new ArgumentOutOfRangeException("algorithm");
            }
        }

        private static byte[] Truncate8(byte[] hash)
        {
            byte[] r = new byte[8];
            for (int i = 0; i < 8; i++) r[i] = hash[i];
            return r;
        }
    }

    public sealed class X509SubjectAlternativeNameExtension : X509Extension
    {
        private const string OidValue = "2.5.29.17";

        public X509SubjectAlternativeNameExtension()
        {
            Oid = new Oid(OidValue, "Subject Alternative Name");
        }

        public X509SubjectAlternativeNameExtension(byte[] rawData, bool critical = false)
            : base(new Oid(OidValue, "Subject Alternative Name"), rawData, critical) { }

        public X509SubjectAlternativeNameExtension(ReadOnlySpan<byte> rawData, bool critical = false)
            : base(new Oid(OidValue, "Subject Alternative Name"), rawData, critical) { }

        public IEnumerable<string> EnumerateDnsNames()
        {
            var list = new List<string>();
            if (RawData == null || RawData.Length == 0) return list;
            int off = 0;
            ReadOnlySpan<byte> seq = Asn1Helper.ReadTlvExpect(RawData, ref off, Asn1Helper.TagSequence);
            int seqOff = 0;
            while (seqOff < seq.Length)
            {
                if (!Asn1Helper.TryReadTlv(seq, ref seqOff, out byte tag, out ReadOnlySpan<byte> val)) break;
                if (tag == 0x82) list.Add(Encoding.ASCII.GetString(val.ToArray()));
            }
            return list;
        }

        public IEnumerable<IPAddress> EnumerateIPAddresses()
        {
            var list = new List<IPAddress>();
            if (RawData == null || RawData.Length == 0) return list;
            int off = 0;
            ReadOnlySpan<byte> seq = Asn1Helper.ReadTlvExpect(RawData, ref off, Asn1Helper.TagSequence);
            int seqOff = 0;
            while (seqOff < seq.Length)
            {
                if (!Asn1Helper.TryReadTlv(seq, ref seqOff, out byte tag, out ReadOnlySpan<byte> val)) break;
                if (tag == 0x87) list.Add(new IPAddress(val.ToArray()));
            }
            return list;
        }

        public override void CopyFrom(AsnEncodedData asnEncodedData) => base.CopyFrom(asnEncodedData);
    }

    public sealed partial class SubjectAlternativeNameBuilder
    {
        private readonly List<byte[]> _entries = new List<byte[]>();

        public SubjectAlternativeNameBuilder() { }

        public void AddDnsName(string dnsName)
        {
            if (string.IsNullOrEmpty(dnsName)) throw new ArgumentException("DNS name cannot be null or empty.", "dnsName");
            _entries.Add(Asn1Helper.EncodeContextSpecific(2, false, Encoding.ASCII.GetBytes(dnsName)));
        }

        public void AddEmailAddress(string emailAddress)
        {
            if (string.IsNullOrEmpty(emailAddress)) throw new ArgumentException("Email address cannot be null or empty.", "emailAddress");
            _entries.Add(Asn1Helper.EncodeContextSpecific(1, false, Encoding.ASCII.GetBytes(emailAddress)));
        }

        public void AddIpAddress(IPAddress ipAddress)
        {
            if (ipAddress == null) throw new ArgumentNullException("ipAddress");
            _entries.Add(Asn1Helper.EncodeContextSpecific(7, false, ipAddress.GetAddressBytes()));
        }

        public void AddUri(Uri uri)
        {
            if (uri == null) throw new ArgumentNullException("uri");
            _entries.Add(Asn1Helper.EncodeContextSpecific(6, false, Encoding.ASCII.GetBytes(uri.OriginalString)));
        }

        public void AddUserPrincipalName(string upn)
        {
            if (string.IsNullOrEmpty(upn)) throw new ArgumentException("UPN cannot be null or empty.", "upn");
            byte[] oid = Asn1Helper.EncodeOid("1.3.6.1.4.1.311.20.2.3");
            byte[] val = Asn1Helper.EncodeContextSpecific(0, true, Asn1Helper.EncodeTlv(Asn1Helper.TagUtf8String, Encoding.UTF8.GetBytes(upn)));
            byte[] seq = new byte[oid.Length + val.Length];
            for (int i = 0; i < oid.Length; i++) seq[i] = oid[i];
            for (int i = 0; i < val.Length; i++) seq[oid.Length + i] = val[i];
            _entries.Add(Asn1Helper.EncodeContextSpecific(0, true, seq));
        }

        public X509Extension Build(bool critical = false)
            => new X509SubjectAlternativeNameExtension(Asn1Helper.EncodeSequence(_entries), critical);
    }
}
