namespace System.Security.Cryptography.X509Certificates
{
    public sealed partial class PublicKey
    {
        private readonly Oid _oid;
        private readonly AsnEncodedData _encodedParameters;
        private readonly AsnEncodedData _encodedKeyValue;

        internal PublicKey(PublicKey other)
        {
            _oid = other._oid;
            _encodedParameters = other._encodedParameters;
            _encodedKeyValue = other._encodedKeyValue;
        }

        public PublicKey(Oid oid, AsnEncodedData parameters, AsnEncodedData keyValue)
        {
            if (oid == null) throw new ArgumentNullException("oid");
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (keyValue == null) throw new ArgumentNullException("keyValue");
            _oid = new Oid(oid);
            _encodedParameters = new AsnEncodedData(parameters);
            _encodedKeyValue = new AsnEncodedData(keyValue);
        }

        public PublicKey(AsymmetricAlgorithm key)
        {
            if (key == null) throw new ArgumentNullException("key");
            byte[] spki = key.ExportSubjectPublicKeyInfo();
            PublicKey parsed = CreateFromSubjectPublicKeyInfo(spki, out _);
            _oid = parsed._oid;
            _encodedParameters = parsed._encodedParameters;
            _encodedKeyValue = parsed._encodedKeyValue;
        }

        public Oid Oid => new Oid(_oid);
        public AsnEncodedData EncodedParameters => new AsnEncodedData(_encodedParameters);
        public AsnEncodedData EncodedKeyValue => new AsnEncodedData(_encodedKeyValue);

        public AsymmetricAlgorithm Key
        {
            get
            {
                if (_oid.Value == Asn1Helper.OidRsaEncryption) return GetRSAPublicKey();
                if (_oid.Value == Asn1Helper.OidEcPublicKey) return GetECDsaPublicKey();
                throw new NotSupportedException("Unsupported public key algorithm.");
            }
        }

        public RSA GetRSAPublicKey()
        {
            if (_oid.Value != Asn1Helper.OidRsaEncryption) return null;
            RSA rsa = RSA.Create();
            rsa.ImportSubjectPublicKeyInfo(ExportSubjectPublicKeyInfo(), out _);
            return rsa;
        }

        public ECDsa GetECDsaPublicKey()
        {
            if (_oid.Value != Asn1Helper.OidEcPublicKey) return null;
            ECDsa ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(ExportSubjectPublicKeyInfo(), out _);
            return ecdsa;
        }

        public ECDiffieHellman GetECDiffieHellmanPublicKey()
        {
            if (_oid.Value != Asn1Helper.OidEcPublicKey) return null;
            ECDiffieHellman ecdh = ECDiffieHellman.Create();
            ecdh.ImportSubjectPublicKeyInfo(ExportSubjectPublicKeyInfo(), out _);
            return ecdh;
        }

        public byte[] ExportSubjectPublicKeyInfo()
        {
            byte[] oidBytes = Asn1Helper.EncodeOid(_oid.Value);
            byte[] paramBytes = _encodedParameters.RawData;
            byte[] algId = (paramBytes != null && paramBytes.Length > 0)
                ? Asn1Helper.EncodeSequence(oidBytes, paramBytes)
                : Asn1Helper.EncodeSequence(oidBytes);
            return Asn1Helper.EncodeSequence(algId, Asn1Helper.EncodeBitString(_encodedKeyValue.RawData));
        }

        public bool TryExportSubjectPublicKeyInfo(Span<byte> destination, out int bytesWritten)
        {
            byte[] spki = ExportSubjectPublicKeyInfo();
            if (destination.Length < spki.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < spki.Length; i++) destination[i] = spki[i];
            bytesWritten = spki.Length;
            return true;
        }

        public static PublicKey CreateFromSubjectPublicKeyInfo(ReadOnlySpan<byte> source, out int bytesRead)
        {
            int off = 0;
            ReadOnlySpan<byte> seq = Asn1Helper.ReadTlvExpect(source, ref off, Asn1Helper.TagSequence);
            int seqOff = 0;
            ReadOnlySpan<byte> algId = Asn1Helper.ReadTlvExpect(seq, ref seqOff, Asn1Helper.TagSequence);
            int algOff = 0;
            string oid = Asn1Helper.ReadOid(algId, ref algOff);
            byte[] paramBytes = algOff < algId.Length ? algId.Slice(algOff).ToArray() : Array.Empty<byte>();
            byte[] keyBytes = Asn1Helper.ReadBitStringBytes(seq, ref seqOff);
            bytesRead = off;
            return new PublicKey(
                Oid.FromOidValue(oid, OidGroup.PublicKeyAlgorithm),
                new AsnEncodedData(paramBytes),
                new AsnEncodedData(keyBytes));
        }
    }
}
