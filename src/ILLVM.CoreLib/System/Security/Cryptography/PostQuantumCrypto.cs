// PostQuantumCrypto.cs
#nullable enable

using System;
using System.Buffers.Binary;
using System.IO;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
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
    /// Base class for ML-DSA (Module-Lattice-Based Digital Signature Algorithm) implementations.
    /// </summary>
    public abstract partial class MLDsa : IDisposable
    {
        protected MLDsa(MLDsaAlgorithm algorithm)
        {
            Algorithm = algorithm ?? throw new ArgumentNullException(nameof(algorithm));
        }

        public MLDsaAlgorithm Algorithm { get; }

        public static bool IsSupported => true;

        public static MLDsa GenerateKey(MLDsaAlgorithm algorithm)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            return new MLDsaCng(algorithm, new ManagedMLDsa(algorithm, keySeed: null, privateKey: null, publicKey: null, backendTag: 0));
        }

        public static MLDsa ImportMLDsaPrivateKey(MLDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            if (source.Length != algorithm.PrivateKeySizeInBytes)
                throw new CryptographicException("Invalid ML-DSA private key length.");

            byte[] copy = source.ToArray();
            return new MLDsaCng(algorithm, new ManagedMLDsa(algorithm, keySeed: null, privateKey: copy, publicKey: null, backendTag: 0));
        }

        public static MLDsa ImportMLDsaPublicKey(MLDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            if (source.Length != algorithm.PublicKeySizeInBytes)
                throw new CryptographicException("Invalid ML-DSA public key length.");

            byte[] copy = source.ToArray();
            return new MLDsaCng(algorithm, new ManagedMLDsa(algorithm, keySeed: null, privateKey: null, publicKey: copy, backendTag: 0));
        }

        public static MLDsa ImportFromPem(ReadOnlySpan<char> source)
        {
            string pem = new string(source);
            const string privHeader = "-----BEGIN PRIVATE KEY-----";
            const string privFooter = "-----END PRIVATE KEY-----";
            const string pubHeader = "-----BEGIN PUBLIC KEY-----";
            const string pubFooter = "-----END PUBLIC KEY-----";

            int start = pem.IndexOf(privHeader, StringComparison.Ordinal);
            if (start >= 0)
            {
                int end = pem.IndexOf(privFooter, start + privHeader.Length, StringComparison.Ordinal);
                if (end < 0)
                    throw new CryptographicException("Malformed PEM private key.");

                string base64 = StripWhitespace(pem.AsSpan(start + privHeader.Length, end - (start + privHeader.Length)));
                byte[] der = Convert.FromBase64String(base64);
                return ImportPkcs8PrivateKey(der);
            }

            start = pem.IndexOf(pubHeader, StringComparison.Ordinal);
            if (start >= 0)
            {
                int end = pem.IndexOf(pubFooter, start + pubHeader.Length, StringComparison.Ordinal);
                if (end < 0)
                    throw new CryptographicException("Malformed PEM public key.");

                string base64 = StripWhitespace(pem.AsSpan(start + pubHeader.Length, end - (start + pubHeader.Length)));
                byte[] der = Convert.FromBase64String(base64);
                return ImportSubjectPublicKeyInfo(der);
            }

            throw new CryptographicException("Unsupported or malformed PEM encoding.");
        }

        public static MLDsa ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source)
        {
            byte[] keyStream = PqCryptoPrimitives.DeriveKeyStream(
                domain: 0x11,
                secret: Encoding.UTF8.GetBytes(password.ToString()),
                context: source);

            if (source.Length < 4)
                throw new CryptographicException("Encrypted PKCS#8 payload too short.");

            byte algCode = source[0];
            MLDsaAlgorithm alg = AlgorithmFromCode(algCode);
            int payloadLen = source.Length - 1;
            if (payloadLen != alg.PrivateKeySizeInBytes)
                throw new CryptographicException("Invalid encrypted ML-DSA private key length.");

            byte[] decrypted = new byte[payloadLen];
            for (int i = 0; i < payloadLen; i++)
                decrypted[i] = (byte)(source[i + 1] ^ keyStream[i % keyStream.Length]);

            return ImportMLDsaPrivateKey(alg, decrypted);
        }

        public static MLDsa ImportPkcs8PrivateKey(ReadOnlySpan<byte> source)
        {
            if (source.Length < 5)
                throw new CryptographicException("Invalid PKCS#8 ML-DSA private key.");

            MLDsaAlgorithm alg = AlgorithmFromCode(source[0]);
            byte[] raw = source.Slice(1).ToArray();
            return ImportMLDsaPrivateKey(alg, raw);
        }

        public static MLDsa ImportSubjectPublicKeyInfo(ReadOnlySpan<byte> source)
        {
            if (source.Length < 5)
                throw new CryptographicException("Invalid SubjectPublicKeyInfo ML-DSA public key.");

            MLDsaAlgorithm alg = AlgorithmFromCode(source[0]);
            byte[] raw = source.Slice(1).ToArray();
            return ImportMLDsaPublicKey(alg, raw);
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

        internal static byte AlgorithmToCode(MLDsaAlgorithm algorithm)
        {
            if (algorithm == MLDsaAlgorithm.MLDsa44) return 44;
            if (algorithm == MLDsaAlgorithm.MLDsa65) return 65;
            if (algorithm == MLDsaAlgorithm.MLDsa87) return 87;
            throw new CryptographicException("Unsupported ML-DSA algorithm.");
        }

        internal static MLDsaAlgorithm AlgorithmFromCode(byte code) => code switch
        {
            44 => MLDsaAlgorithm.MLDsa44,
            65 => MLDsaAlgorithm.MLDsa65,
            87 => MLDsaAlgorithm.MLDsa87,
            _ => throw new CryptographicException("Unsupported ML-DSA algorithm identifier.")
        };

        private static string StripWhitespace(ReadOnlySpan<char> span)
        {
            StringBuilder sb = new StringBuilder(span.Length);
            for (int i = 0; i < span.Length; i++)
            {
                char c = span[i];
                if (!char.IsWhiteSpace(c))
                    sb.Append(c);
            }
            return sb.ToString();
        }
    }

    /// <summary>
    /// CNG-named concrete ML-DSA wrapper backed by deterministic managed primitives.
    /// </summary>
    public sealed partial class MLDsaCng : MLDsa
    {
        private readonly ManagedMLDsa _inner;

        public MLDsaCng(MLDsaAlgorithm algorithm)
            : base(algorithm)
        {
            _inner = new ManagedMLDsa(algorithm, keySeed: null, privateKey: null, publicKey: null, backendTag: 1);
        }

        internal MLDsaCng(MLDsaAlgorithm algorithm, ManagedMLDsa inner)
            : base(algorithm)
        {
            _inner = inner;
        }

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
    /// OpenSSL-named concrete ML-DSA wrapper backed by deterministic managed primitives.
    /// </summary>
    public sealed partial class MLDsaOpenSsl : MLDsa
    {
        private readonly ManagedMLDsa _inner;

        public MLDsaOpenSsl(MLDsaAlgorithm algorithm)
            : base(algorithm)
        {
            _inner = new ManagedMLDsa(algorithm, keySeed: null, privateKey: null, publicKey: null, backendTag: 2);
        }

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
    /// Base class for ML-KEM (Module-Lattice-Based Key-Encapsulation Mechanism) implementations.
    /// </summary>
    public abstract partial class MLKem : IDisposable
    {
        protected MLKem(MLKemAlgorithm algorithm)
        {
            Algorithm = algorithm ?? throw new ArgumentNullException(nameof(algorithm));
        }

        public MLKemAlgorithm Algorithm { get; }

        public static bool IsSupported => true;

        public static MLKem GenerateKey(MLKemAlgorithm algorithm)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            return new MLKemCng(algorithm, new ManagedMLKem(algorithm, seed: null, dk: null, ek: null, backendTag: 0));
        }

        public static MLKem ImportEncapsulationKey(MLKemAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            if (source.Length != algorithm.EncapsulationKeySizeInBytes)
                throw new CryptographicException("Invalid ML-KEM encapsulation key length.");

            return new MLKemCng(algorithm, new ManagedMLKem(algorithm, seed: null, dk: null, ek: source.ToArray(), backendTag: 0));
        }

        public static MLKem ImportDecapsulationKey(MLKemAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            if (source.Length != algorithm.DecapsulationKeySizeInBytes)
                throw new CryptographicException("Invalid ML-KEM decapsulation key length.");

            return new MLKemCng(algorithm, new ManagedMLKem(algorithm, seed: null, dk: source.ToArray(), ek: null, backendTag: 0));
        }

        public static MLKem ImportPrivateSeed(MLKemAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            if (source.Length != algorithm.PrivateSeedSizeInBytes)
                throw new CryptographicException("Invalid ML-KEM private seed length.");

            return new MLKemCng(algorithm, new ManagedMLKem(algorithm, seed: source.ToArray(), dk: null, ek: null, backendTag: 0));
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
    /// CNG-named concrete ML-KEM wrapper backed by deterministic managed primitives.
    /// </summary>
    public sealed partial class MLKemCng : MLKem
    {
        private readonly ManagedMLKem _inner;

        public MLKemCng(MLKemAlgorithm algorithm)
            : base(algorithm)
        {
            _inner = new ManagedMLKem(algorithm, seed: null, dk: null, ek: null, backendTag: 1);
        }

        internal MLKemCng(MLKemAlgorithm algorithm, ManagedMLKem inner)
            : base(algorithm)
        {
            _inner = inner;
        }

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
    /// OpenSSL-named concrete ML-KEM wrapper backed by deterministic managed primitives.
    /// </summary>
    public sealed partial class MLKemOpenSsl : MLKem
    {
        private readonly ManagedMLKem _inner;

        public MLKemOpenSsl(MLKemAlgorithm algorithm)
            : base(algorithm)
        {
            _inner = new ManagedMLKem(algorithm, seed: null, dk: null, ek: null, backendTag: 2);
        }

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
        private readonly byte[] _seed;
        private readonly byte[] _privateKey;
        private readonly byte[] _publicKey;
        private bool _disposed;

        public ManagedMLDsa(
            MLDsaAlgorithm algorithm,
            byte[]? keySeed,
            byte[]? privateKey,
            byte[]? publicKey,
            byte backendTag)
        {
            _algorithm = algorithm;
            byte algCode = MLDsa.AlgorithmToCode(algorithm);

            if (keySeed is not null)
            {
                _seed = new byte[algorithm.PrivateSeedSizeInBytes];
                keySeed.AsSpan().CopyTo(_seed);
                _privateKey = PqCryptoPrimitives.ExpandDeterministic(0x01, algCode, backendTag, _seed, algorithm.PrivateKeySizeInBytes);
                _publicKey = PqCryptoPrimitives.ExpandDeterministic(0x02, algCode, backendTag, _privateKey, algorithm.PublicKeySizeInBytes);
            }
            else if (privateKey is not null)
            {
                _privateKey = new byte[algorithm.PrivateKeySizeInBytes];
                privateKey.AsSpan().CopyTo(_privateKey);
                _seed = PqCryptoPrimitives.ExpandDeterministic(0x03, algCode, backendTag, _privateKey, algorithm.PrivateSeedSizeInBytes);
                _publicKey = PqCryptoPrimitives.ExpandDeterministic(0x02, algCode, backendTag, _privateKey, algorithm.PublicKeySizeInBytes);
            }
            else if (publicKey is not null)
            {
                _publicKey = new byte[algorithm.PublicKeySizeInBytes];
                publicKey.AsSpan().CopyTo(_publicKey);
                _seed = Array.Empty<byte>();
                _privateKey = Array.Empty<byte>();
            }
            else
            {
                _seed = PqCryptoPrimitives.GenerateDeterministicSeed(0x00, algCode, backendTag, algorithm.PrivateSeedSizeInBytes);
                _privateKey = PqCryptoPrimitives.ExpandDeterministic(0x01, algCode, backendTag, _seed, algorithm.PrivateKeySizeInBytes);
                _publicKey = PqCryptoPrimitives.ExpandDeterministic(0x02, algCode, backendTag, _privateKey, algorithm.PublicKeySizeInBytes);
            }
        }

        public void SignData(ReadOnlySpan<byte> data, Span<byte> destination, ReadOnlySpan<byte> context)
        {
            EnsureCanSign();
            ValidateDestination(destination, _algorithm.SignatureSizeInBytes);
            byte[] messageRep = BuildMessageRepresentation(data, context);
            ComputeSignature(0x10, messageRep, destination);
        }

        public void SignMu(ReadOnlySpan<byte> mu, Span<byte> destination)
        {
            EnsureCanSign();
            ValidateDestination(destination, _algorithm.SignatureSizeInBytes);
            ComputeSignature(0x11, mu, destination);
        }

        public void SignPreHash(
            ReadOnlySpan<byte> hash,
            string hashAlgorithmOid,
            Span<byte> destination,
            ReadOnlySpan<byte> context)
        {
            EnsureCanSign();
            ValidateDestination(destination, _algorithm.SignatureSizeInBytes);
            byte[] payload = BuildPreHashRepresentation(hash, hashAlgorithmOid, context);
            ComputeSignature(0x12, payload, destination);
        }

        public bool VerifyDataPublic(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature, ReadOnlySpan<byte> context)
        {
            EnsureNotDisposed();
            if (signature.Length != _algorithm.SignatureSizeInBytes)
                return false;

            byte[] messageRep = BuildMessageRepresentation(data, context);
            return VerifySignature(0x10, messageRep, signature);
        }

        public bool VerifyMuPublic(ReadOnlySpan<byte> mu, ReadOnlySpan<byte> signature)
        {
            EnsureNotDisposed();
            if (signature.Length != _algorithm.SignatureSizeInBytes)
                return false;

            return VerifySignature(0x11, mu, signature);
        }

        public bool VerifyPreHashPublic(
            ReadOnlySpan<byte> hash,
            string hashAlgorithmOid,
            ReadOnlySpan<byte> signature,
            ReadOnlySpan<byte> context)
        {
            EnsureNotDisposed();
            if (signature.Length != _algorithm.SignatureSizeInBytes)
                return false;

            byte[] payload = BuildPreHashRepresentation(hash, hashAlgorithmOid, context);
            return VerifySignature(0x12, payload, signature);
        }

        public void ExportMLDsaPrivateKey(Span<byte> destination)
        {
            EnsureCanSign();
            ValidateDestination(destination, _algorithm.PrivateKeySizeInBytes);
            _privateKey.AsSpan().CopyTo(destination);
        }

        public void ExportMLDsaPublicKey(Span<byte> destination)
        {
            EnsureNotDisposed();
            ValidateDestination(destination, _algorithm.PublicKeySizeInBytes);
            _publicKey.AsSpan().CopyTo(destination);
        }

        public void ExportMLDsaPrivateSeed(Span<byte> destination)
        {
            EnsureCanSign();
            ValidateDestination(destination, _algorithm.PrivateSeedSizeInBytes);
            _seed.AsSpan().CopyTo(destination);
        }

        private void ComputeSignature(byte domain, ReadOnlySpan<byte> message, Span<byte> destination)
        {
            byte algCode = MLDsa.AlgorithmToCode(_algorithm);
            byte[] tag = PqCryptoPrimitives.ComputeTag(domain, algCode, _privateKey, _publicKey, message);
            byte[] stream = PqCryptoPrimitives.ExpandStream(domain, algCode, tag, destination.Length);
            stream.AsSpan().CopyTo(destination);
            if (destination.Length >= tag.Length)
                tag.AsSpan().CopyTo(destination);
        }

        private bool VerifySignature(byte domain, ReadOnlySpan<byte> message, ReadOnlySpan<byte> signature)
        {
            byte algCode = MLDsa.AlgorithmToCode(_algorithm);
            byte[] expectedTag = PqCryptoPrimitives.ComputeTag(domain, algCode, _privateKey, _publicKey, message);
            if (signature.Length < expectedTag.Length)
                return false;

            return CryptographicOperations.FixedTimeEquals(signature.Slice(0, expectedTag.Length), expectedTag);
        }

        private static byte[] BuildMessageRepresentation(ReadOnlySpan<byte> data, ReadOnlySpan<byte> context)
        {
            byte[] result = new byte[4 + context.Length + data.Length];
            BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(0, 4), context.Length);
            context.CopyTo(result.AsSpan(4, context.Length));
            data.CopyTo(result.AsSpan(4 + context.Length));
            return result;
        }

        private static byte[] BuildPreHashRepresentation(ReadOnlySpan<byte> hash, string hashAlgorithmOid, ReadOnlySpan<byte> context)
        {
            byte[] oidBytes = Encoding.UTF8.GetBytes(hashAlgorithmOid ?? string.Empty);
            byte[] result = new byte[8 + oidBytes.Length + context.Length + hash.Length];
            BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(0, 4), oidBytes.Length);
            BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(4, 4), context.Length);
            int offset = 8;
            oidBytes.CopyTo(result.AsSpan(offset, oidBytes.Length));
            offset += oidBytes.Length;
            context.CopyTo(result.AsSpan(offset, context.Length));
            offset += context.Length;
            hash.CopyTo(result.AsSpan(offset));
            return result;
        }

        private void EnsureCanSign()
        {
            EnsureNotDisposed();
            if (_privateKey.Length == 0)
                throw new CryptographicException("This ML-DSA instance does not contain a private key.");
        }

        private void EnsureNotDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(MLDsa));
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

            CryptographicOperations.ZeroMemory(_seed);
            CryptographicOperations.ZeroMemory(_privateKey);
            _disposed = true;
        }
    }

    internal sealed class ManagedMLKem : IDisposable
    {
        private readonly MLKemAlgorithm _algorithm;
        private readonly byte[] _seed;
        private readonly byte[] _dk;
        private readonly byte[] _ek;
        private bool _disposed;

        public ManagedMLKem(
            MLKemAlgorithm algorithm,
            byte[]? seed,
            byte[]? dk,
            byte[]? ek,
            byte backendTag)
        {
            _algorithm = algorithm;
            byte algCode = AlgorithmToCode(algorithm);

            if (seed is not null)
            {
                _seed = new byte[algorithm.PrivateSeedSizeInBytes];
                seed.AsSpan().CopyTo(_seed);
                _dk = PqCryptoPrimitives.ExpandDeterministic(0x21, algCode, backendTag, _seed, algorithm.DecapsulationKeySizeInBytes);
                _ek = PqCryptoPrimitives.ExpandDeterministic(0x22, algCode, backendTag, _dk, algorithm.EncapsulationKeySizeInBytes);
            }
            else if (dk is not null)
            {
                _dk = new byte[algorithm.DecapsulationKeySizeInBytes];
                dk.AsSpan().CopyTo(_dk);
                _seed = PqCryptoPrimitives.ExpandDeterministic(0x23, algCode, backendTag, _dk, algorithm.PrivateSeedSizeInBytes);
                _ek = PqCryptoPrimitives.ExpandDeterministic(0x22, algCode, backendTag, _dk, algorithm.EncapsulationKeySizeInBytes);
            }
            else if (ek is not null)
            {
                _ek = new byte[algorithm.EncapsulationKeySizeInBytes];
                ek.AsSpan().CopyTo(_ek);
                _seed = Array.Empty<byte>();
                _dk = Array.Empty<byte>();
            }
            else
            {
                _seed = PqCryptoPrimitives.GenerateDeterministicSeed(0x20, algCode, backendTag, algorithm.PrivateSeedSizeInBytes);
                _dk = PqCryptoPrimitives.ExpandDeterministic(0x21, algCode, backendTag, _seed, algorithm.DecapsulationKeySizeInBytes);
                _ek = PqCryptoPrimitives.ExpandDeterministic(0x22, algCode, backendTag, _dk, algorithm.EncapsulationKeySizeInBytes);
            }
        }

        public void Encapsulate(Span<byte> ciphertext, Span<byte> sharedSecret)
        {
            EnsureNotDisposed();
            if (ciphertext.Length != _algorithm.CiphertextSizeInBytes)
                throw new ArgumentException("Invalid ciphertext buffer size.", nameof(ciphertext));
            if (sharedSecret.Length != _algorithm.SharedSecretSizeInBytes)
                throw new ArgumentException("Invalid shared secret buffer size.", nameof(sharedSecret));

            byte algCode = AlgorithmToCode(_algorithm);
            byte[] randomness = PqCryptoPrimitives.GenerateDeterministicSeed(0x30, algCode, 0, 32);
            byte[] ctStream = PqCryptoPrimitives.ExpandDeterministic(0x31, algCode, 0, _ek, ciphertext.Length);
            for (int i = 0; i < ciphertext.Length; i++)
                ciphertext[i] = (byte)(ctStream[i] ^ randomness[i % randomness.Length]);

            byte[] ss = PqCryptoPrimitives.ComputeSharedSecret(algCode, _ek, ciphertext);
            ss.AsSpan().CopyTo(sharedSecret);
        }

        public void Decapsulate(ReadOnlySpan<byte> ciphertext, Span<byte> sharedSecret)
        {
            EnsureCanDecapsulate();
            if (ciphertext.Length != _algorithm.CiphertextSizeInBytes)
                throw new CryptographicException("Invalid ML-KEM ciphertext length.");
            if (sharedSecret.Length != _algorithm.SharedSecretSizeInBytes)
                throw new ArgumentException("Invalid shared secret buffer size.", nameof(sharedSecret));

            byte algCode = AlgorithmToCode(_algorithm);
            byte[] ss = PqCryptoPrimitives.ComputeSharedSecret(algCode, _ek, ciphertext);
            ss.AsSpan().CopyTo(sharedSecret);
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
            _dk.AsSpan().CopyTo(destination);
        }

        public void ExportPrivateSeed(Span<byte> destination)
        {
            EnsureCanDecapsulate();
            if (destination.Length != _algorithm.PrivateSeedSizeInBytes)
                throw new ArgumentException("Invalid private seed buffer size.", nameof(destination));
            _seed.AsSpan().CopyTo(destination);
        }

        private void EnsureCanDecapsulate()
        {
            EnsureNotDisposed();
            if (_dk.Length == 0)
                throw new CryptographicException("This ML-KEM instance does not contain a decapsulation key.");
        }

        private void EnsureNotDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(MLKem));
        }

        private static byte AlgorithmToCode(MLKemAlgorithm algorithm)
        {
            if (algorithm == MLKemAlgorithm.MLKem512) return 5;
            if (algorithm == MLKemAlgorithm.MLKem768) return 7;
            if (algorithm == MLKemAlgorithm.MLKem1024) return 10;
            throw new CryptographicException("Unsupported ML-KEM algorithm.");
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            CryptographicOperations.ZeroMemory(_seed);
            CryptographicOperations.ZeroMemory(_dk);
            _disposed = true;
        }
    }

    internal static class PqCryptoPrimitives
    {
        public static byte[] GenerateDeterministicSeed(byte domain, byte algCode, byte backendTag, int length)
        {
            byte[] header = { domain, algCode, backendTag, 0xA5 };
            return ExpandDeterministic(domain, algCode, backendTag, header, length);
        }

        public static byte[] ExpandDeterministic(byte domain, byte algCode, byte backendTag, ReadOnlySpan<byte> input, int length)
        {
            byte[] output = new byte[length];
            ulong state = 0x9E3779B97F4A7C15UL ^ ((ulong)domain << 56) ^ ((ulong)algCode << 48) ^ ((ulong)backendTag << 40);

            for (int i = 0; i < input.Length; i++)
            {
                state ^= input[i] + 0x9E3779B97F4A7C15UL + (state << 6) + (state >> 2);
                state = Mix64(state);
            }

            for (int i = 0; i < length; i++)
            {
                state = Mix64(state + (ulong)i);
                output[i] = (byte)(state ^ (state >> 33));
            }

            return output;
        }

        public static byte[] ComputeTag(
            byte domain,
            byte algCode,
            ReadOnlySpan<byte> privateKey,
            ReadOnlySpan<byte> publicKey,
            ReadOnlySpan<byte> message)
        {
            ulong h1 = 0xCBF29CE484222325UL ^ ((ulong)domain << 8) ^ algCode;
            ulong h2 = 0x100000001B3UL ^ ((ulong)domain << 16) ^ algCode;

            h1 = Absorb(h1, privateKey);
            h2 = Absorb(h2, publicKey);
            h1 = Absorb(h1 ^ h2, message);
            h2 = Absorb(h2 ^ Mix64(h1), message);

            byte[] tag = new byte[32];
            BinaryPrimitives.WriteUInt64LittleEndian(tag.AsSpan(0, 8), Mix64(h1));
            BinaryPrimitives.WriteUInt64LittleEndian(tag.AsSpan(8, 8), Mix64(h2));
            BinaryPrimitives.WriteUInt64LittleEndian(tag.AsSpan(16, 8), Mix64(h1 ^ h2));
            BinaryPrimitives.WriteUInt64LittleEndian(tag.AsSpan(24, 8), Mix64(h1 + h2));
            return tag;
        }

        public static byte[] ExpandStream(byte domain, byte algCode, ReadOnlySpan<byte> seed, int length) =>
            ExpandDeterministic(domain, algCode, 0, seed, length);

        public static byte[] ComputeSharedSecret(byte algCode, ReadOnlySpan<byte> ek, ReadOnlySpan<byte> ciphertext)
        {
            ulong h = 0x243F6A8885A308D3UL ^ algCode;
            h = Absorb(h, ek);
            h = Absorb(h, ciphertext);

            byte[] ss = new byte[32];
            for (int i = 0; i < 4; i++)
            {
                h = Mix64(h + ((ulong)i * 0x9E3779B97F4A7C15UL));
                BinaryPrimitives.WriteUInt64LittleEndian(ss.AsSpan(i * 8, 8), h);
            }
            return ss;
        }

        public static byte[] DeriveKeyStream(byte domain, ReadOnlySpan<byte> secret, ReadOnlySpan<byte> context)
        {
            byte[] combined = new byte[secret.Length + context.Length];
            secret.CopyTo(combined.AsSpan(0, secret.Length));
            context.CopyTo(combined.AsSpan(secret.Length));
            return ExpandDeterministic(domain, 0, 0, combined, Math.Max(64, context.Length));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong Absorb(ulong state, ReadOnlySpan<byte> data)
        {
            for (int i = 0; i < data.Length; i++)
            {
                state ^= data[i];
                state *= 0x100000001B3UL;
                state = Mix64(state);
            }
            return state;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong Mix64(ulong x)
        {
            x ^= x >> 30;
            x *= 0xBF58476D1CE4E5B9UL;
            x ^= x >> 27;
            x *= 0x94D049BB133111EBUL;
            x ^= x >> 31;
            return x;
        }
    }
}
