// PostQuantumCrypto.cs
#nullable enable

using System;
using System.Text;

namespace System.Security.Cryptography
{
    /// <summary>
    /// Represents an ML-DSA (FIPS 204) algorithm parameter set.
    /// </summary>
    public sealed partial class MLDsaAlgorithm : IEquatable<MLDsaAlgorithm>
    {
        private MLDsaAlgorithm(
            string name,
            int privateKeySizeInBytes,
            int publicKeySizeInBytes,
            int privateSeedSizeInBytes,
            int signatureSizeInBytes)
        {
            Name = name;
            PrivateKeySizeInBytes = privateKeySizeInBytes;
            PublicKeySizeInBytes = publicKeySizeInBytes;
            PrivateSeedSizeInBytes = privateSeedSizeInBytes;
            SignatureSizeInBytes = signatureSizeInBytes;
        }

        public string Name { get; }
        public int PrivateKeySizeInBytes { get; }
        public int PublicKeySizeInBytes { get; }
        public int PrivateSeedSizeInBytes { get; }
        public int SignatureSizeInBytes { get; }

        public static MLDsaAlgorithm MLDsa44 { get; } =
            new("ML-DSA-44", 2560, 1312, 32, 2420);

        public static MLDsaAlgorithm MLDsa65 { get; } =
            new("ML-DSA-65", 4032, 1952, 32, 3309);

        public static MLDsaAlgorithm MLDsa87 { get; } =
            new("ML-DSA-87", 4896, 2592, 32, 4627);

        public bool Equals(MLDsaAlgorithm? other)
        {
            if (ReferenceEquals(this, other))
                return true;
            if (other is null)
                return false;

            return PrivateKeySizeInBytes == other.PrivateKeySizeInBytes
                && PublicKeySizeInBytes == other.PublicKeySizeInBytes
                && PrivateSeedSizeInBytes == other.PrivateSeedSizeInBytes
                && SignatureSizeInBytes == other.SignatureSizeInBytes
                && string.Equals(Name, other.Name, StringComparison.Ordinal);
        }

        public override bool Equals(object? obj) => obj is MLDsaAlgorithm other && Equals(other);

        public override int GetHashCode() =>
            HashCode.Combine(Name, PrivateKeySizeInBytes, PublicKeySizeInBytes, PrivateSeedSizeInBytes, SignatureSizeInBytes);

        public override string ToString() => Name;

        public static bool operator ==(MLDsaAlgorithm? left, MLDsaAlgorithm? right) =>
            Equals(left, right);

        public static bool operator !=(MLDsaAlgorithm? left, MLDsaAlgorithm? right) =>
            !Equals(left, right);
    }

    /// <summary>
    /// Base class for ML-DSA (Module-Lattice-Based Digital Signature Algorithm, NIST FIPS 204) implementations.
    /// </summary>
    public abstract partial class MLDsa : IDisposable
    {
        protected MLDsa(MLDsaAlgorithm algorithm)
        {
            Algorithm = algorithm ?? throw new ArgumentNullException(nameof(algorithm));
        }

        public MLDsaAlgorithm Algorithm { get; }

        public static bool IsSupported => true;

        internal virtual bool HasPrivateSeed => false;

        public static MLDsa GenerateKey(MLDsaAlgorithm algorithm)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            return new MLDsaCng(algorithm, ManagedMLDsa.CreateGenerated(algorithm));
        }

        public static MLDsa ImportMLDsaPrivateKey(MLDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            if (source.Length != algorithm.PrivateKeySizeInBytes)
                throw new CryptographicException("Invalid ML-DSA private key length.");

            return new MLDsaCng(algorithm, ManagedMLDsa.CreateFromPrivateKey(algorithm, source));
        }

        public static MLDsa ImportMLDsaPublicKey(MLDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            if (source.Length != algorithm.PublicKeySizeInBytes)
                throw new CryptographicException("Invalid ML-DSA public key length.");

            return new MLDsaCng(algorithm, ManagedMLDsa.CreateFromPublicKey(algorithm, source));
        }

        public static MLDsa ImportFromPem(ReadOnlySpan<char> source)
        {
            PemFields fields = PemEncoding.Find(source);
            ReadOnlySpan<char> label = source[fields.Label];
            byte[] der = Convert.FromBase64String(source[fields.Base64Data].ToString());
            try
            {
                if (label.SequenceEqual("PRIVATE KEY".AsSpan()))
                    return ImportPkcs8PrivateKey(der);

                if (label.SequenceEqual("PUBLIC KEY".AsSpan()))
                    return ImportSubjectPublicKeyInfo(der);

                throw new CryptographicException("Unsupported PEM label for ML-DSA key.");
            }
            finally
            {
                CryptographicOperations.ZeroMemory(der);
            }
        }

        public static MLDsa ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source)
        {
            byte[] pkcs8 = Pkcs8PbeCodec.DecryptPrivateKeyInfo(source, password, out int bytesRead);
            try
            {
                if (bytesRead != source.Length)
                    throw new CryptographicException("ASN1 trailing data in EncryptedPrivateKeyInfo.");

                return ImportPkcs8PrivateKey(pkcs8);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public static MLDsa ImportPkcs8PrivateKey(ReadOnlySpan<byte> source)
        {
            (string oid, byte[]? algParams, byte[] privBytes, int bytesRead) = Pkcs8PbeCodec.DecodePrivateKeyInfo(source);
            try
            {
                if (bytesRead != source.Length)
                    throw new CryptographicException("ASN1 trailing data in PKCS#8 PrivateKeyInfo.");

                if (algParams is not null)
                    throw new CryptographicException("ML-DSA AlgorithmIdentifier must not contain parameters.");

                MLDsaAlgorithm? alg = MLDsaCore.TryGetAlgorithmByOid(oid);
                if (alg is null)
                    throw new CryptographicException($"Unsupported ML-DSA algorithm OID '{oid}'.");

                return ImportMLDsaPkcs8Payload(alg, privBytes);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(privBytes);
            }
        }

        public static MLDsa ImportSubjectPublicKeyInfo(ReadOnlySpan<byte> source)
        {
            (string oid, byte[]? algParams, byte[] pubBytes, int bytesRead) = Pkcs8PbeCodec.DecodeSubjectPublicKeyInfo(source);
            if (bytesRead != source.Length)
                throw new CryptographicException("ASN1 trailing data in SubjectPublicKeyInfo.");

            if (algParams is not null)
                throw new CryptographicException("ML-DSA AlgorithmIdentifier must not contain parameters.");

            MLDsaAlgorithm? alg = MLDsaCore.TryGetAlgorithmByOid(oid);
            if (alg is null)
                throw new CryptographicException($"Unsupported ML-DSA algorithm OID '{oid}'.");

            return ImportMLDsaPublicKey(alg, pubBytes);
        }

        private static MLDsa ImportMLDsaPkcs8Payload(MLDsaAlgorithm alg, byte[] privBytes)
        {
            // RFC 9881 CHOICE:
            //   seed [0] IMPLICIT OCTET STRING (SIZE(32))
            //   expandedKey OCTET STRING (SIZE(skLen))
            //   both SEQUENCE { seed OCTET STRING (SIZE(32)), expandedKey OCTET STRING (SIZE(skLen)) }
            int off = 0;
            if (Asn1Helper.TryReadTlv(privBytes, ref off, out byte tag, out ReadOnlySpan<byte> inner) && off == privBytes.Length)
            {
                if (tag == 0x80)
                {
                    if (inner.Length != alg.PrivateSeedSizeInBytes)
                        throw new CryptographicException("Invalid ML-DSA seed length in PKCS#8.");
                    return ImportMLDsaPrivateSeed(alg, inner);
                }

                if (tag == Asn1Helper.TagOctetString)
                {
                    if (inner.Length != alg.PrivateKeySizeInBytes)
                        throw new CryptographicException("Invalid ML-DSA expanded private key length in PKCS#8.");
                    return ImportMLDsaPrivateKey(alg, inner);
                }

                if (tag == Asn1Helper.TagSequence)
                {
                    int seqOff = 0;
                    ReadOnlySpan<byte> seedSpan = Asn1Helper.ReadTlvExpect(inner, ref seqOff, Asn1Helper.TagOctetString);
                    ReadOnlySpan<byte> expandedSpan = Asn1Helper.ReadTlvExpect(inner, ref seqOff, Asn1Helper.TagOctetString);
                    if (seqOff != inner.Length || seedSpan.Length != alg.PrivateSeedSizeInBytes || expandedSpan.Length != alg.PrivateKeySizeInBytes)
                        throw new CryptographicException("Invalid ML-DSA PKCS#8 both-format payload.");

                    byte[] derivedPk = new byte[alg.PublicKeySizeInBytes];
                    byte[] derivedSk = new byte[alg.PrivateKeySizeInBytes];
                    try
                    {
                        MLDsaCore.KeyGenInternal(alg, seedSpan, derivedPk, derivedSk);
                        if (!CryptographicOperations.FixedTimeEquals(derivedSk, expandedSpan))
                            throw new CryptographicException("ML-DSA PKCS#8 seed and expanded key do not match.");
                    }
                    finally
                    {
                        CryptographicOperations.ZeroMemory(derivedSk);
                    }

                    return ImportMLDsaPrivateSeed(alg, seedSpan);
                }
            }

            if (privBytes.Length == alg.PrivateKeySizeInBytes)
                return ImportMLDsaPrivateKey(alg, privBytes);

            if (privBytes.Length == alg.PrivateSeedSizeInBytes)
                return ImportMLDsaPrivateSeed(alg, privBytes);

            throw new CryptographicException("Invalid ML-DSA PKCS#8 private key payload.");
        }

        public byte[] SignData(ReadOnlySpan<byte> data, ReadOnlySpan<byte> context = default)
        {
            byte[] signature = new byte[Algorithm.SignatureSizeInBytes];
            SignData(data, signature, context);
            return signature;
        }

        public abstract void SignData(ReadOnlySpan<byte> data, Span<byte> destination, ReadOnlySpan<byte> context = default);

        public bool VerifyData(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature, ReadOnlySpan<byte> context = default) =>
            VerifyDataCore(data, signature, context);

        public byte[] SignMu(ReadOnlySpan<byte> mu)
        {
            byte[] signature = new byte[Algorithm.SignatureSizeInBytes];
            SignMu(mu, signature);
            return signature;
        }

        public abstract void SignMu(ReadOnlySpan<byte> mu, Span<byte> destination);

        public bool VerifyMu(ReadOnlySpan<byte> mu, ReadOnlySpan<byte> signature) =>
            VerifyMuCore(mu, signature);

        public byte[] SignPreHash(ReadOnlySpan<byte> hash, string hashAlgorithmOid, ReadOnlySpan<byte> context = default)
        {
            byte[] signature = new byte[Algorithm.SignatureSizeInBytes];
            SignPreHash(hash, hashAlgorithmOid, signature, context);
            return signature;
        }

        public abstract void SignPreHash(
            ReadOnlySpan<byte> hash,
            string hashAlgorithmOid,
            Span<byte> destination,
            ReadOnlySpan<byte> context = default);

        public bool VerifyPreHash(
            ReadOnlySpan<byte> hash,
            string hashAlgorithmOid,
            ReadOnlySpan<byte> signature,
            ReadOnlySpan<byte> context = default) =>
            VerifyPreHashCore(hash, hashAlgorithmOid, signature, context);

        public byte[] ExportMLDsaPrivateKey()
        {
            byte[] destination = new byte[Algorithm.PrivateKeySizeInBytes];
            ExportMLDsaPrivateKey(destination);
            return destination;
        }

        public abstract void ExportMLDsaPrivateKey(Span<byte> destination);

        public byte[] ExportMLDsaPublicKey()
        {
            byte[] destination = new byte[Algorithm.PublicKeySizeInBytes];
            ExportMLDsaPublicKey(destination);
            return destination;
        }

        public abstract void ExportMLDsaPublicKey(Span<byte> destination);

        public byte[] ExportMLDsaPrivateSeed()
        {
            byte[] destination = new byte[Algorithm.PrivateSeedSizeInBytes];
            ExportMLDsaPrivateSeed(destination);
            return destination;
        }

        public abstract void ExportMLDsaPrivateSeed(Span<byte> destination);

        protected abstract bool VerifyDataCore(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature, ReadOnlySpan<byte> context);
        protected abstract bool VerifyMuCore(ReadOnlySpan<byte> mu, ReadOnlySpan<byte> signature);
        protected abstract bool VerifyPreHashCore(
            ReadOnlySpan<byte> hash,
            string hashAlgorithmOid,
            ReadOnlySpan<byte> signature,
            ReadOnlySpan<byte> context);

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
        }
    }

    /// <summary>
    /// Concrete ML-DSA implementation backed by NIST FIPS 204 <see cref="MLDsaCore"/>.
    /// </summary>
    public sealed partial class MLDsaCng : MLDsa
    {
        private readonly ManagedMLDsa _inner;

        public MLDsaCng(MLDsaAlgorithm algorithm)
            : base(algorithm)
        {
            _inner = ManagedMLDsa.CreateGenerated(algorithm);
        }

        internal MLDsaCng(MLDsaAlgorithm algorithm, ManagedMLDsa inner)
            : base(algorithm)
        {
            _inner = inner;
        }

        internal override bool HasPrivateSeed => _inner.HasPrivateSeed;

        public override void SignData(ReadOnlySpan<byte> data, Span<byte> destination, ReadOnlySpan<byte> context = default) =>
            _inner.SignData(data, destination, context);

        public override void SignMu(ReadOnlySpan<byte> mu, Span<byte> destination) =>
            _inner.SignMu(mu, destination);

        public override void SignPreHash(
            ReadOnlySpan<byte> hash,
            string hashAlgorithmOid,
            Span<byte> destination,
            ReadOnlySpan<byte> context = default) =>
            _inner.SignPreHash(hash, hashAlgorithmOid, destination, context);

        public override void ExportMLDsaPrivateKey(Span<byte> destination) =>
            _inner.ExportMLDsaPrivateKey(destination);

        public override void ExportMLDsaPublicKey(Span<byte> destination) =>
            _inner.ExportMLDsaPublicKey(destination);

        public override void ExportMLDsaPrivateSeed(Span<byte> destination) =>
            _inner.ExportMLDsaPrivateSeed(destination);

        protected override bool VerifyDataCore(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature, ReadOnlySpan<byte> context) =>
            _inner.VerifyDataPublic(data, signature, context);

        protected override bool VerifyMuCore(ReadOnlySpan<byte> mu, ReadOnlySpan<byte> signature) =>
            _inner.VerifyMuPublic(mu, signature);

        protected override bool VerifyPreHashCore(
            ReadOnlySpan<byte> hash,
            string hashAlgorithmOid,
            ReadOnlySpan<byte> signature,
            ReadOnlySpan<byte> context) =>
            _inner.VerifyPreHashPublic(hash, hashAlgorithmOid, signature, context);

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _inner.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// OpenSSL-named ML-DSA wrapper backed by NIST FIPS 204 <see cref="MLDsaCore"/>.
    /// </summary>
    public sealed partial class MLDsaOpenSsl : MLDsa
    {
        private readonly ManagedMLDsa _inner;

        public MLDsaOpenSsl(MLDsaAlgorithm algorithm)
            : base(algorithm)
        {
            _inner = ManagedMLDsa.CreateGenerated(algorithm);
        }

        internal override bool HasPrivateSeed => _inner.HasPrivateSeed;

        public override void SignData(ReadOnlySpan<byte> data, Span<byte> destination, ReadOnlySpan<byte> context = default) =>
            _inner.SignData(data, destination, context);

        public override void SignMu(ReadOnlySpan<byte> mu, Span<byte> destination) =>
            _inner.SignMu(mu, destination);

        public override void SignPreHash(
            ReadOnlySpan<byte> hash,
            string hashAlgorithmOid,
            Span<byte> destination,
            ReadOnlySpan<byte> context = default) =>
            _inner.SignPreHash(hash, hashAlgorithmOid, destination, context);

        public override void ExportMLDsaPrivateKey(Span<byte> destination) =>
            _inner.ExportMLDsaPrivateKey(destination);

        public override void ExportMLDsaPublicKey(Span<byte> destination) =>
            _inner.ExportMLDsaPublicKey(destination);

        public override void ExportMLDsaPrivateSeed(Span<byte> destination) =>
            _inner.ExportMLDsaPrivateSeed(destination);

        protected override bool VerifyDataCore(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature, ReadOnlySpan<byte> context) =>
            _inner.VerifyDataPublic(data, signature, context);

        protected override bool VerifyMuCore(ReadOnlySpan<byte> mu, ReadOnlySpan<byte> signature) =>
            _inner.VerifyMuPublic(mu, signature);

        protected override bool VerifyPreHashCore(
            ReadOnlySpan<byte> hash,
            string hashAlgorithmOid,
            ReadOnlySpan<byte> signature,
            ReadOnlySpan<byte> context) =>
            _inner.VerifyPreHashPublic(hash, hashAlgorithmOid, signature, context);

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _inner.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// Represents an ML-KEM (FIPS 203) algorithm parameter set.
    /// </summary>
    public sealed class MLKemAlgorithm : IEquatable<MLKemAlgorithm>
    {
        private MLKemAlgorithm(
            string name,
            int encapsulationKeySizeInBytes,
            int decapsulationKeySizeInBytes,
            int privateSeedSizeInBytes,
            int ciphertextSizeInBytes,
            int sharedSecretSizeInBytes)
        {
            Name = name;
            EncapsulationKeySizeInBytes = encapsulationKeySizeInBytes;
            DecapsulationKeySizeInBytes = decapsulationKeySizeInBytes;
            PrivateSeedSizeInBytes = privateSeedSizeInBytes;
            CiphertextSizeInBytes = ciphertextSizeInBytes;
            SharedSecretSizeInBytes = sharedSecretSizeInBytes;
        }

        public string Name { get; }
        public int EncapsulationKeySizeInBytes { get; }
        public int DecapsulationKeySizeInBytes { get; }
        public int PrivateSeedSizeInBytes { get; }
        public int CiphertextSizeInBytes { get; }
        public int SharedSecretSizeInBytes { get; }

        public static MLKemAlgorithm MLKem512 { get; } =
            new("ML-KEM-512", 800, 1632, 64, 768, 32);

        public static MLKemAlgorithm MLKem768 { get; } =
            new("ML-KEM-768", 1184, 2400, 64, 1088, 32);

        public static MLKemAlgorithm MLKem1024 { get; } =
            new("ML-KEM-1024", 1568, 3168, 64, 1568, 32);

        public bool Equals(MLKemAlgorithm? other)
        {
            if (ReferenceEquals(this, other))
                return true;
            if (other is null)
                return false;

            return EncapsulationKeySizeInBytes == other.EncapsulationKeySizeInBytes
                && DecapsulationKeySizeInBytes == other.DecapsulationKeySizeInBytes
                && PrivateSeedSizeInBytes == other.PrivateSeedSizeInBytes
                && CiphertextSizeInBytes == other.CiphertextSizeInBytes
                && SharedSecretSizeInBytes == other.SharedSecretSizeInBytes
                && string.Equals(Name, other.Name, StringComparison.Ordinal);
        }

        public override bool Equals(object? obj) => obj is MLKemAlgorithm other && Equals(other);

        public override int GetHashCode() =>
            HashCode.Combine(
                Name,
                EncapsulationKeySizeInBytes,
                DecapsulationKeySizeInBytes,
                PrivateSeedSizeInBytes,
                CiphertextSizeInBytes,
                SharedSecretSizeInBytes);

        public override string ToString() => Name;

        public static bool operator ==(MLKemAlgorithm? left, MLKemAlgorithm? right) =>
            Equals(left, right);

        public static bool operator !=(MLKemAlgorithm? left, MLKemAlgorithm? right) =>
            !Equals(left, right);
    }

    /// <summary>
    /// Base class for ML-KEM (Module-Lattice-Based Key-Encapsulation Mechanism, NIST FIPS 203) implementations.
    /// </summary>
    public abstract partial class MLKem : IDisposable
    {
        protected MLKem(MLKemAlgorithm algorithm)
        {
            Algorithm = algorithm ?? throw new ArgumentNullException(nameof(algorithm));
        }

        public MLKemAlgorithm Algorithm { get; }

        public static bool IsSupported => true;

        internal virtual bool HasPrivateSeed => false;

        public static MLKem GenerateKey(MLKemAlgorithm algorithm)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            return new MLKemCng(algorithm, ManagedMLKem.CreateGenerated(algorithm));
        }

        public static MLKem ImportEncapsulationKey(MLKemAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            if (!MLKemCore.ValidateEncapsulationKey(algorithm, source))
                throw new CryptographicException("Invalid ML-KEM encapsulation key.");

            return new MLKemCng(algorithm, ManagedMLKem.CreateFromEncapsulationKey(algorithm, source));
        }

        public static MLKem ImportDecapsulationKey(MLKemAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            if (!MLKemCore.ValidateDecapsulationKey(algorithm, source))
                throw new CryptographicException("Invalid ML-KEM decapsulation key.");

            return new MLKemCng(algorithm, ManagedMLKem.CreateFromDecapsulationKey(algorithm, source));
        }

        public static MLKem ImportPrivateSeed(MLKemAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            if (source.Length != algorithm.PrivateSeedSizeInBytes)
                throw new CryptographicException("Invalid ML-KEM private seed length.");

            return new MLKemCng(algorithm, ManagedMLKem.CreateFromSeed(algorithm, source));
        }

        public void Encapsulate(out byte[] ciphertext, out byte[] sharedSecret)
        {
            ciphertext = new byte[Algorithm.CiphertextSizeInBytes];
            sharedSecret = new byte[Algorithm.SharedSecretSizeInBytes];
            Encapsulate(ciphertext, sharedSecret);
        }

        public abstract void Encapsulate(Span<byte> ciphertext, Span<byte> sharedSecret);

        public byte[] Decapsulate(ReadOnlySpan<byte> ciphertext)
        {
            byte[] sharedSecret = new byte[Algorithm.SharedSecretSizeInBytes];
            Decapsulate(ciphertext, sharedSecret);
            return sharedSecret;
        }

        public abstract void Decapsulate(ReadOnlySpan<byte> ciphertext, Span<byte> sharedSecret);

        public byte[] ExportEncapsulationKey()
        {
            byte[] destination = new byte[Algorithm.EncapsulationKeySizeInBytes];
            ExportEncapsulationKey(destination);
            return destination;
        }

        public abstract void ExportEncapsulationKey(Span<byte> destination);

        public byte[] ExportDecapsulationKey()
        {
            byte[] destination = new byte[Algorithm.DecapsulationKeySizeInBytes];
            ExportDecapsulationKey(destination);
            return destination;
        }

        public abstract void ExportDecapsulationKey(Span<byte> destination);

        public byte[] ExportPrivateSeed()
        {
            byte[] destination = new byte[Algorithm.PrivateSeedSizeInBytes];
            ExportPrivateSeed(destination);
            return destination;
        }

        public abstract void ExportPrivateSeed(Span<byte> destination);

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
        }
    }

    /// <summary>
    /// Concrete ML-KEM implementation backed by NIST FIPS 203 <see cref="MLKemCore"/>.
    /// </summary>
    public sealed partial class MLKemCng : MLKem
    {
        private readonly ManagedMLKem _inner;

        public MLKemCng(MLKemAlgorithm algorithm)
            : base(algorithm)
        {
            _inner = ManagedMLKem.CreateGenerated(algorithm);
        }

        internal MLKemCng(MLKemAlgorithm algorithm, ManagedMLKem inner)
            : base(algorithm)
        {
            _inner = inner;
        }

        internal override bool HasPrivateSeed => _inner.HasPrivateSeed;

        public override void Encapsulate(Span<byte> ciphertext, Span<byte> sharedSecret) =>
            _inner.Encapsulate(ciphertext, sharedSecret);

        public override void Decapsulate(ReadOnlySpan<byte> ciphertext, Span<byte> sharedSecret) =>
            _inner.Decapsulate(ciphertext, sharedSecret);

        public override void ExportEncapsulationKey(Span<byte> destination) =>
            _inner.ExportEncapsulationKey(destination);

        public override void ExportDecapsulationKey(Span<byte> destination) =>
            _inner.ExportDecapsulationKey(destination);

        public override void ExportPrivateSeed(Span<byte> destination) =>
            _inner.ExportPrivateSeed(destination);

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _inner.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// OpenSSL-named ML-KEM wrapper backed by NIST FIPS 203 <see cref="MLKemCore"/>.
    /// </summary>
    public sealed partial class MLKemOpenSsl : MLKem
    {
        private readonly ManagedMLKem _inner;

        public MLKemOpenSsl(MLKemAlgorithm algorithm)
            : base(algorithm)
        {
            _inner = ManagedMLKem.CreateGenerated(algorithm);
        }

        internal override bool HasPrivateSeed => _inner.HasPrivateSeed;

        public override void Encapsulate(Span<byte> ciphertext, Span<byte> sharedSecret) =>
            _inner.Encapsulate(ciphertext, sharedSecret);

        public override void Decapsulate(ReadOnlySpan<byte> ciphertext, Span<byte> sharedSecret) =>
            _inner.Decapsulate(ciphertext, sharedSecret);

        public override void ExportEncapsulationKey(Span<byte> destination) =>
            _inner.ExportEncapsulationKey(destination);

        public override void ExportDecapsulationKey(Span<byte> destination) =>
            _inner.ExportDecapsulationKey(destination);

        public override void ExportPrivateSeed(Span<byte> destination) =>
            _inner.ExportPrivateSeed(destination);

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _inner.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed class ManagedMLDsa : IDisposable
    {
        private readonly MLDsaAlgorithm _algorithm;
        private byte[]? _seed;
        private byte[]? _privateKey;
        private readonly byte[] _publicKey;
        private bool _disposed;

        private ManagedMLDsa(MLDsaAlgorithm algorithm, byte[]? seed, byte[]? privateKey, byte[] publicKey)
        {
            _algorithm = algorithm;
            _seed = seed;
            _privateKey = privateKey;
            _publicKey = publicKey;
        }

        public bool HasPrivateSeed => !_disposed && _seed is not null;

        public static ManagedMLDsa CreateGenerated(MLDsaAlgorithm algorithm)
        {
            byte[] seed = new byte[algorithm.PrivateSeedSizeInBytes];
            byte[] pk = new byte[algorithm.PublicKeySizeInBytes];
            byte[] sk = new byte[algorithm.PrivateKeySizeInBytes];
            MLDsaCore.KeyGen(algorithm, seed, pk, sk);
            return new ManagedMLDsa(algorithm, seed, sk, pk);
        }

        public static ManagedMLDsa CreateFromSeed(MLDsaAlgorithm algorithm, ReadOnlySpan<byte> seed)
        {
            byte[] seedCopy = seed.ToArray();
            byte[] pk = new byte[algorithm.PublicKeySizeInBytes];
            byte[] sk = new byte[algorithm.PrivateKeySizeInBytes];
            MLDsaCore.KeyGenInternal(algorithm, seedCopy, pk, sk);
            return new ManagedMLDsa(algorithm, seedCopy, sk, pk);
        }

        public static ManagedMLDsa CreateFromPrivateKey(MLDsaAlgorithm algorithm, ReadOnlySpan<byte> privateKey)
        {
            byte[] skCopy = privateKey.ToArray();
            byte[] pk = new byte[algorithm.PublicKeySizeInBytes];
            MLDsaCore.ExtractPkFromSk(algorithm, skCopy, pk);
            return new ManagedMLDsa(algorithm, seed: null, skCopy, pk);
        }

        public static ManagedMLDsa CreateFromPublicKey(MLDsaAlgorithm algorithm, ReadOnlySpan<byte> publicKey)
        {
            return new ManagedMLDsa(algorithm, seed: null, privateKey: null, publicKey.ToArray());
        }

        public void SignData(ReadOnlySpan<byte> data, Span<byte> destination, ReadOnlySpan<byte> context)
        {
            EnsureCanSign();
            ValidateDestination(destination, _algorithm.SignatureSizeInBytes);
            if (context.Length > 255)
                throw new ArgumentOutOfRangeException(nameof(context), "ML-DSA context length must not exceed 255 bytes.");

            MLDsaCore.SignData(_algorithm, _privateKey!, data, context, destination);
        }

        public void SignMu(ReadOnlySpan<byte> mu, Span<byte> destination)
        {
            EnsureCanSign();
            ValidateDestination(destination, _algorithm.SignatureSizeInBytes);
            if (mu.Length != 64)
                throw new ArgumentException("ML-DSA external mu must be exactly 64 bytes.", nameof(mu));

            MLDsaCore.SignMu(_algorithm, _privateKey!, mu, destination);
        }

        public void SignPreHash(
            ReadOnlySpan<byte> hash,
            string hashAlgorithmOid,
            Span<byte> destination,
            ReadOnlySpan<byte> context)
        {
            EnsureCanSign();
            ArgumentException.ThrowIfNullOrEmpty(hashAlgorithmOid);
            ValidateDestination(destination, _algorithm.SignatureSizeInBytes);
            if (context.Length > 255)
                throw new ArgumentOutOfRangeException(nameof(context), "ML-DSA context length must not exceed 255 bytes.");

            MLDsaCore.SignPreHash(_algorithm, _privateKey!, hash, context, hashAlgorithmOid, destination);
        }

        public bool VerifyDataPublic(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature, ReadOnlySpan<byte> context)
        {
            EnsureNotDisposed();
            if (context.Length > 255)
                throw new ArgumentOutOfRangeException(nameof(context), "ML-DSA context length must not exceed 255 bytes.");
            if (signature.Length != _algorithm.SignatureSizeInBytes)
                return false;

            return MLDsaCore.VerifyData(_algorithm, _publicKey, data, context, signature);
        }

        public bool VerifyMuPublic(ReadOnlySpan<byte> mu, ReadOnlySpan<byte> signature)
        {
            EnsureNotDisposed();
            if (mu.Length != 64)
                throw new ArgumentException("ML-DSA external mu must be exactly 64 bytes.", nameof(mu));
            if (signature.Length != _algorithm.SignatureSizeInBytes)
                return false;

            return MLDsaCore.VerifyMu(_algorithm, _publicKey, mu, signature);
        }

        public bool VerifyPreHashPublic(
            ReadOnlySpan<byte> hash,
            string hashAlgorithmOid,
            ReadOnlySpan<byte> signature,
            ReadOnlySpan<byte> context)
        {
            EnsureNotDisposed();
            ArgumentException.ThrowIfNullOrEmpty(hashAlgorithmOid);
            if (context.Length > 255)
                throw new ArgumentOutOfRangeException(nameof(context), "ML-DSA context length must not exceed 255 bytes.");
            if (signature.Length != _algorithm.SignatureSizeInBytes)
                return false;

            return MLDsaCore.VerifyPreHash(_algorithm, _publicKey, hash, context, hashAlgorithmOid, signature);
        }

        public void ExportMLDsaPrivateKey(Span<byte> destination)
        {
            EnsureCanSign();
            ValidateDestination(destination, _algorithm.PrivateKeySizeInBytes);
            _privateKey!.AsSpan().CopyTo(destination);
        }

        public void ExportMLDsaPublicKey(Span<byte> destination)
        {
            EnsureNotDisposed();
            ValidateDestination(destination, _algorithm.PublicKeySizeInBytes);
            _publicKey.AsSpan().CopyTo(destination);
        }

        public void ExportMLDsaPrivateSeed(Span<byte> destination)
        {
            EnsureNotDisposed();
            if (_seed is null)
                throw new CryptographicException("This ML-DSA instance does not contain a private seed.");
            ValidateDestination(destination, _algorithm.PrivateSeedSizeInBytes);
            _seed.AsSpan().CopyTo(destination);
        }

        private void EnsureCanSign()
        {
            EnsureNotDisposed();
            if (_privateKey is null)
                throw new CryptographicException("This ML-DSA instance does not contain a private key.");
        }

        private void EnsureNotDisposed()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
        }

        private static void ValidateDestination(Span<byte> destination, int expectedLength)
        {
            if (destination.Length != expectedLength)
                throw new ArgumentException($"Destination buffer must be {expectedLength} bytes.", nameof(destination));
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            if (_seed is not null)
            {
                CryptographicOperations.ZeroMemory(_seed);
                _seed = null;
            }

            if (_privateKey is not null)
            {
                CryptographicOperations.ZeroMemory(_privateKey);
                _privateKey = null;
            }

            _disposed = true;
        }
    }

    internal sealed class ManagedMLKem : IDisposable
    {
        private readonly MLKemAlgorithm _algorithm;
        private byte[]? _seed;
        private byte[]? _dk;
        private readonly byte[] _ek;
        private bool _disposed;

        private ManagedMLKem(MLKemAlgorithm algorithm, byte[]? seed, byte[]? dk, byte[] ek)
        {
            _algorithm = algorithm;
            _seed = seed;
            _dk = dk;
            _ek = ek;
        }

        public bool HasPrivateSeed => !_disposed && _seed is not null;

        public static ManagedMLKem CreateGenerated(MLKemAlgorithm algorithm)
        {
            byte[] seed = new byte[algorithm.PrivateSeedSizeInBytes];
            byte[] ek = new byte[algorithm.EncapsulationKeySizeInBytes];
            byte[] dk = new byte[algorithm.DecapsulationKeySizeInBytes];
            MLKemCore.KeyGen(algorithm, seed, ek, dk);
            return new ManagedMLKem(algorithm, seed, dk, ek);
        }

        public static ManagedMLKem CreateFromSeed(MLKemAlgorithm algorithm, ReadOnlySpan<byte> seed)
        {
            byte[] seedCopy = seed.ToArray();
            byte[] ek = new byte[algorithm.EncapsulationKeySizeInBytes];
            byte[] dk = new byte[algorithm.DecapsulationKeySizeInBytes];
            MLKemCore.KeyGenInternal(algorithm, seedCopy.AsSpan(0, 32), seedCopy.AsSpan(32, 32), ek, dk);
            return new ManagedMLKem(algorithm, seedCopy, dk, ek);
        }

        public static ManagedMLKem CreateFromDecapsulationKey(MLKemAlgorithm algorithm, ReadOnlySpan<byte> dk)
        {
            byte[] dkCopy = dk.ToArray();
            byte[] ek = new byte[algorithm.EncapsulationKeySizeInBytes];
            MLKemCore.ExtractEkFromDk(algorithm, dkCopy, ek);
            return new ManagedMLKem(algorithm, seed: null, dkCopy, ek);
        }

        public static ManagedMLKem CreateFromEncapsulationKey(MLKemAlgorithm algorithm, ReadOnlySpan<byte> ek)
        {
            return new ManagedMLKem(algorithm, seed: null, dk: null, ek.ToArray());
        }

        public void Encapsulate(Span<byte> ciphertext, Span<byte> sharedSecret)
        {
            EnsureNotDisposed();
            if (ciphertext.Length != _algorithm.CiphertextSizeInBytes)
                throw new ArgumentException("Invalid ciphertext buffer size.", nameof(ciphertext));
            if (sharedSecret.Length != _algorithm.SharedSecretSizeInBytes)
                throw new ArgumentException("Invalid shared secret buffer size.", nameof(sharedSecret));

            MLKemCore.Encaps(_algorithm, _ek, ciphertext, sharedSecret);
        }

        public void Decapsulate(ReadOnlySpan<byte> ciphertext, Span<byte> sharedSecret)
        {
            EnsureCanDecapsulate();
            if (ciphertext.Length != _algorithm.CiphertextSizeInBytes)
                throw new CryptographicException("Invalid ML-KEM ciphertext length.");
            if (sharedSecret.Length != _algorithm.SharedSecretSizeInBytes)
                throw new ArgumentException("Invalid shared secret buffer size.", nameof(sharedSecret));

            MLKemCore.Decaps(_algorithm, _dk!, ciphertext, sharedSecret);
        }

        public void ExportEncapsulationKey(Span<byte> destination)
        {
            EnsureNotDisposed();
            if (destination.Length != _algorithm.EncapsulationKeySizeInBytes)
                throw new ArgumentException("Invalid encapsulation key buffer size.", nameof(destination));
            _ek.AsSpan().CopyTo(destination);
        }

        public void ExportDecapsulationKey(Span<byte> destination)
        {
            EnsureCanDecapsulate();
            if (destination.Length != _algorithm.DecapsulationKeySizeInBytes)
                throw new ArgumentException("Invalid decapsulation key buffer size.", nameof(destination));
            _dk!.AsSpan().CopyTo(destination);
        }

        public void ExportPrivateSeed(Span<byte> destination)
        {
            EnsureNotDisposed();
            if (_seed is null)
                throw new CryptographicException("This ML-KEM instance does not contain a private seed.");
            if (destination.Length != _algorithm.PrivateSeedSizeInBytes)
                throw new ArgumentException("Invalid private seed buffer size.", nameof(destination));
            _seed.AsSpan().CopyTo(destination);
        }

        private void EnsureCanDecapsulate()
        {
            EnsureNotDisposed();
            if (_dk is null)
                throw new CryptographicException("This ML-KEM instance does not contain a decapsulation key.");
        }

        private void EnsureNotDisposed()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            if (_seed is not null)
            {
                CryptographicOperations.ZeroMemory(_seed);
                _seed = null;
            }

            if (_dk is not null)
            {
                CryptographicOperations.ZeroMemory(_dk);
                _dk = null;
            }

            _disposed = true;
        }
    }
}
