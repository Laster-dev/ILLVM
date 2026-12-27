namespace System.Security.Cryptography.X509Certificates
{
    public abstract partial class X509SignatureGenerator
    {
        private PublicKey _publicKey;

        protected X509SignatureGenerator() { }

        public PublicKey PublicKey
        {
            get
            {
                if (_publicKey == null)
                    _publicKey = BuildPublicKey();
                return _publicKey;
            }
        }

        protected abstract PublicKey BuildPublicKey();
        public abstract byte[] GetSignatureAlgorithmIdentifier(HashAlgorithmName hashAlgorithm);
        public abstract byte[] SignData(byte[] data, HashAlgorithmName hashAlgorithm);

        public static X509SignatureGenerator CreateForRSA(RSA key, RSASignaturePadding signaturePadding)
        {
            if (key == null) throw new ArgumentNullException("key");
            if (signaturePadding == null) throw new ArgumentNullException("signaturePadding");
            if (signaturePadding != RSASignaturePadding.Pkcs1 && signaturePadding != RSASignaturePadding.Pss)
                throw new ArgumentException("Unsupported RSA signature padding.", "signaturePadding");
            return new RsaSignatureGenerator(key, signaturePadding);
        }

        public static X509SignatureGenerator CreateForECDsa(ECDsa key)
        {
            if (key == null) throw new ArgumentNullException("key");
            return new ECDsaSignatureGenerator(key);
        }

        public static X509SignatureGenerator CreateForCompositeMLDsa(CompositeMLDsa key)
        {
            if (key == null) throw new ArgumentNullException("key");
            return new CompositeMLDsaSignatureGenerator(key);
        }

        public static X509SignatureGenerator CreateForMLDsa(MLDsa key)
        {
            if (key == null) throw new ArgumentNullException("key");
            return new MLDsaSignatureGenerator(key);
        }

        public static X509SignatureGenerator CreateForSlhDsa(SlhDsa key)
        {
            if (key == null) throw new ArgumentNullException("key");
            return new SlhDsaSignatureGenerator(key);
        }

        private sealed class CompositeMLDsaSignatureGenerator : X509SignatureGenerator
        {
            private readonly CompositeMLDsa _key;

            public CompositeMLDsaSignatureGenerator(CompositeMLDsa key) => _key = key;

            protected override PublicKey BuildPublicKey() => new PublicKey(_key);

            public override byte[] GetSignatureAlgorithmIdentifier(HashAlgorithmName hashAlgorithm)
            {
                (string oid, _, _, _) = Pkcs8PbeCodec.DecodeSubjectPublicKeyInfo(_key.ExportSubjectPublicKeyInfo());
                return Asn1Helper.EncodeSequence(Asn1Helper.EncodeOid(oid));
            }

            public override byte[] SignData(byte[] data, HashAlgorithmName hashAlgorithm)
                => _key.SignData(data);
        }

        private sealed class MLDsaSignatureGenerator : X509SignatureGenerator
        {
            private readonly MLDsa _key;

            public MLDsaSignatureGenerator(MLDsa key) => _key = key;

            protected override PublicKey BuildPublicKey() => new PublicKey(_key);

            public override byte[] GetSignatureAlgorithmIdentifier(HashAlgorithmName hashAlgorithm)
            {
                (string oid, _, _, _) = Pkcs8PbeCodec.DecodeSubjectPublicKeyInfo(_key.ExportSubjectPublicKeyInfo());
                return Asn1Helper.EncodeSequence(Asn1Helper.EncodeOid(oid));
            }

            public override byte[] SignData(byte[] data, HashAlgorithmName hashAlgorithm)
                => _key.SignData(data);
        }

        private sealed class SlhDsaSignatureGenerator : X509SignatureGenerator
        {
            private readonly SlhDsa _key;

            public SlhDsaSignatureGenerator(SlhDsa key) => _key = key;

            protected override PublicKey BuildPublicKey() => new PublicKey(_key);

            public override byte[] GetSignatureAlgorithmIdentifier(HashAlgorithmName hashAlgorithm)
            {
                (string oid, _, _, _) = Pkcs8PbeCodec.DecodeSubjectPublicKeyInfo(_key.ExportSubjectPublicKeyInfo());
                return Asn1Helper.EncodeSequence(Asn1Helper.EncodeOid(oid));
            }

            public override byte[] SignData(byte[] data, HashAlgorithmName hashAlgorithm)
                => _key.SignData(data);
        }

        private sealed class RsaSignatureGenerator : X509SignatureGenerator
        {
            private readonly RSA _key;
            private readonly RSASignaturePadding _padding;

            public RsaSignatureGenerator(RSA key, RSASignaturePadding padding)
            {
                _key = key;
                _padding = padding;
            }

            protected override PublicKey BuildPublicKey() => new PublicKey(_key);

            public override byte[] GetSignatureAlgorithmIdentifier(HashAlgorithmName hashAlgorithm)
            {
                if (_padding == RSASignaturePadding.Pkcs1)
                {
                    string oid;
                    if (hashAlgorithm == HashAlgorithmName.SHA256) oid = "1.2.840.113549.1.1.11";
                    else if (hashAlgorithm == HashAlgorithmName.SHA384) oid = "1.2.840.113549.1.1.12";
                    else if (hashAlgorithm == HashAlgorithmName.SHA512) oid = "1.2.840.113549.1.1.13";
                    else if (hashAlgorithm == HashAlgorithmName.SHA1) oid = "1.2.840.113549.1.1.5";
                    else throw new ArgumentOutOfRangeException("hashAlgorithm");
                    return Asn1Helper.EncodeSequence(Asn1Helper.EncodeOid(oid), Asn1Helper.EncodeNull());
                }
                throw new NotSupportedException("RSA-PSS signature algorithm identifier encoding is not supported.");
            }

            public override byte[] SignData(byte[] data, HashAlgorithmName hashAlgorithm)
                => _key.SignData(data, hashAlgorithm, _padding);
        }

        private sealed class ECDsaSignatureGenerator : X509SignatureGenerator
        {
            private readonly ECDsa _key;

            public ECDsaSignatureGenerator(ECDsa key)
            {
                _key = key;
            }

            protected override PublicKey BuildPublicKey() => new PublicKey(_key);

            public override byte[] GetSignatureAlgorithmIdentifier(HashAlgorithmName hashAlgorithm)
            {
                string oid;
                if (hashAlgorithm == HashAlgorithmName.SHA256) oid = "1.2.840.10045.4.3.2";
                else if (hashAlgorithm == HashAlgorithmName.SHA384) oid = "1.2.840.10045.4.3.3";
                else if (hashAlgorithm == HashAlgorithmName.SHA512) oid = "1.2.840.10045.4.3.4";
                else if (hashAlgorithm == HashAlgorithmName.SHA1) oid = "1.2.840.10045.4.1";
                else throw new ArgumentOutOfRangeException("hashAlgorithm");
                return Asn1Helper.EncodeSequence(Asn1Helper.EncodeOid(oid));
            }

            public override byte[] SignData(byte[] data, HashAlgorithmName hashAlgorithm)
                => _key.SignData(data, hashAlgorithm, DSASignatureFormat.Rfc3279DerSequence);
        }
    }

    public static class RSACertificateExtensions
    {
        public static RSA GetRSAPublicKey(this X509Certificate2 certificate)
        {
            if (certificate == null) throw new ArgumentNullException("certificate");
            return certificate.PublicKey?.GetRSAPublicKey();
        }

        public static RSA GetRSAPrivateKey(this X509Certificate2 certificate)
        {
            if (certificate == null) throw new ArgumentNullException("certificate");
            return certificate.PrivateKey as RSA;
        }

        public static X509Certificate2 CopyWithPrivateKey(this X509Certificate2 certificate, RSA privateKey)
        {
            if (certificate == null) throw new ArgumentNullException("certificate");
            if (privateKey == null) throw new ArgumentNullException("privateKey");
            var copy = new X509Certificate2(certificate.RawData);
            copy.PrivateKey = privateKey;
            return copy;
        }
    }

    public static class ECDsaCertificateExtensions
    {
        public static ECDsa GetECDsaPublicKey(this X509Certificate2 certificate)
        {
            if (certificate == null) throw new ArgumentNullException("certificate");
            return certificate.PublicKey?.GetECDsaPublicKey();
        }

        public static ECDsa GetECDsaPrivateKey(this X509Certificate2 certificate)
        {
            if (certificate == null) throw new ArgumentNullException("certificate");
            return certificate.PrivateKey as ECDsa;
        }

        public static X509Certificate2 CopyWithPrivateKey(this X509Certificate2 certificate, ECDsa privateKey)
        {
            if (certificate == null) throw new ArgumentNullException("certificate");
            if (privateKey == null) throw new ArgumentNullException("privateKey");
            var copy = new X509Certificate2(certificate.RawData);
            copy.PrivateKey = privateKey;
            return copy;
        }
    }

    public static class ECDiffieHellmanCertificateExtensions
    {
        public static ECDiffieHellman GetECDiffieHellmanPublicKey(this X509Certificate2 certificate)
        {
            if (certificate == null) throw new ArgumentNullException("certificate");
            return certificate.PublicKey?.GetECDiffieHellmanPublicKey();
        }

        public static ECDiffieHellman GetECDiffieHellmanPrivateKey(this X509Certificate2 certificate)
        {
            if (certificate == null) throw new ArgumentNullException("certificate");
            return certificate.PrivateKey as ECDiffieHellman;
        }

        public static X509Certificate2 CopyWithPrivateKey(this X509Certificate2 certificate, ECDiffieHellman privateKey)
        {
            if (certificate == null) throw new ArgumentNullException("certificate");
            if (privateKey == null) throw new ArgumentNullException("privateKey");
            var copy = new X509Certificate2(certificate.RawData);
            copy.PrivateKey = privateKey;
            return copy;
        }
    }
}
