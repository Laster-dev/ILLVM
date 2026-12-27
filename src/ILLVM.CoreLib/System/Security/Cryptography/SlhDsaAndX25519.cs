// SlhDsaAndX25519.cs
#nullable enable

using System;
using System.Runtime.CompilerServices;

namespace System.Security.Cryptography
{
    public sealed class SlhDsaAlgorithm : IEquatable<SlhDsaAlgorithm>
    {
        public string Name { get; }
        public int PrivateKeySizeInBytes { get; }
        public int PublicKeySizeInBytes { get; }
        public int SignatureSizeInBytes { get; }

        private SlhDsaAlgorithm(
            string name,
            int privateKeySizeInBytes,
            int publicKeySizeInBytes,
            int signatureSizeInBytes)
        {
            Name = name;
            PrivateKeySizeInBytes = privateKeySizeInBytes;
            PublicKeySizeInBytes = publicKeySizeInBytes;
            SignatureSizeInBytes = signatureSizeInBytes;
        }

        public static SlhDsaAlgorithm SlhDsaSha2_128s { get; } = new("SLH-DSA-SHA2-128s", 64, 32, 7856);
        public static SlhDsaAlgorithm SlhDsaSha2_128f { get; } = new("SLH-DSA-SHA2-128f", 64, 32, 17088);
        public static SlhDsaAlgorithm SlhDsaSha2_192s { get; } = new("SLH-DSA-SHA2-192s", 96, 48, 16224);
        public static SlhDsaAlgorithm SlhDsaSha2_192f { get; } = new("SLH-DSA-SHA2-192f", 96, 48, 35664);
        public static SlhDsaAlgorithm SlhDsaSha2_256s { get; } = new("SLH-DSA-SHA2-256s", 128, 64, 29792);
        public static SlhDsaAlgorithm SlhDsaSha2_256f { get; } = new("SLH-DSA-SHA2-256f", 128, 64, 49856);

        public static SlhDsaAlgorithm SlhDsaShake128s { get; } = new("SLH-DSA-SHAKE-128s", 64, 32, 7856);
        public static SlhDsaAlgorithm SlhDsaShake128f { get; } = new("SLH-DSA-SHAKE-128f", 64, 32, 17088);
        public static SlhDsaAlgorithm SlhDsaShake192s { get; } = new("SLH-DSA-SHAKE-192s", 96, 48, 16224);
        public static SlhDsaAlgorithm SlhDsaShake192f { get; } = new("SLH-DSA-SHAKE-192f", 96, 48, 35664);
        public static SlhDsaAlgorithm SlhDsaShake256s { get; } = new("SLH-DSA-SHAKE-256s", 128, 64, 29792);
        public static SlhDsaAlgorithm SlhDsaShake256f { get; } = new("SLH-DSA-SHAKE-256f", 128, 64, 49856);

        public bool Equals(SlhDsaAlgorithm? other)
        {
            if (ReferenceEquals(this, other))
            {
                return true;
            }

            if (other is null)
            {
                return false;
            }

            return PrivateKeySizeInBytes == other.PrivateKeySizeInBytes
                && PublicKeySizeInBytes == other.PublicKeySizeInBytes
                && SignatureSizeInBytes == other.SignatureSizeInBytes
                && string.Equals(Name, other.Name, StringComparison.Ordinal);
        }

        public override bool Equals(object? obj) => obj is SlhDsaAlgorithm other && Equals(other);

        public override int GetHashCode()
        {
            return HashCode.Combine(Name, PrivateKeySizeInBytes, PublicKeySizeInBytes, SignatureSizeInBytes);
        }

        public override string ToString() => Name;

        public static bool operator ==(SlhDsaAlgorithm? left, SlhDsaAlgorithm? right)
        {
            if (ReferenceEquals(left, right))
            {
                return true;
            }

            if (left is null || right is null)
            {
                return false;
            }

            return left.Equals(right);
        }

        public static bool operator !=(SlhDsaAlgorithm? left, SlhDsaAlgorithm? right) => !(left == right);
    }

    public abstract partial class SlhDsa : IDisposable
    {
        private protected SlhDsaAlgorithm _algorithm;
        private protected byte[]? _privateKey;
        private protected byte[]? _publicKey;
        private protected bool _disposed;

        protected SlhDsa(SlhDsaAlgorithm algorithm)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            _algorithm = algorithm;
        }

        public SlhDsaAlgorithm Algorithm => _algorithm;

        public static bool IsSupported => true;

        public static SlhDsa GenerateKey(SlhDsaAlgorithm algorithm)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            ManagedSlhDsa instance = new(algorithm);
            instance.GenerateKeyCore(algorithm);
            return instance;
        }

        public static SlhDsa ImportSlhDsaPrivateKey(SlhDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            ValidateExactLength(source.Length, algorithm.PrivateKeySizeInBytes, nameof(source));
            ManagedSlhDsa instance = new(algorithm);
            instance.ImportPrivateKeyCore(algorithm, source);
            return instance;
        }

        public static SlhDsa ImportSlhDsaPublicKey(SlhDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            ValidateExactLength(source.Length, algorithm.PublicKeySizeInBytes, nameof(source));
            ManagedSlhDsa instance = new(algorithm);
            instance.ImportPublicKeyCore(algorithm, source);
            return instance;
        }

        public static SlhDsa ImportFromPem(ReadOnlySpan<char> source)
        {
            PemFields fields = PemEncoding.Find(source);
            ReadOnlySpan<char> label = source[fields.Label];
            byte[] der = Convert.FromBase64String(source[fields.Base64Data].ToString());
            try
            {
                if (label.SequenceEqual("PRIVATE KEY".AsSpan()))
                {
                    return ImportPkcs8PrivateKey(der);
                }

                if (label.SequenceEqual("PUBLIC KEY".AsSpan()))
                {
                    return ImportSubjectPublicKeyInfo(der);
                }

                throw new CryptographicException("Unrecognized PEM label for SLH-DSA key.");
            }
            finally
            {
                CryptographicOperations.ZeroMemory(der);
            }
        }

        public static SlhDsa ImportPkcs8PrivateKey(ReadOnlySpan<byte> source)
        {
            (string oid, byte[]? algParams, byte[] privBytes, int bytesRead) = Pkcs8PbeCodec.DecodePrivateKeyInfo(source);
            try
            {
                if (bytesRead != source.Length)
                {
                    throw new CryptographicException("ASN1 trailing data in PKCS#8 PrivateKeyInfo.");
                }

                if (algParams is not null)
                {
                    throw new CryptographicException("SLH-DSA AlgorithmIdentifier must not contain parameters.");
                }

                SlhDsaAlgorithm algorithm = SlhDsaCore.GetAlgorithmFromOid(oid);
                ReadOnlySpan<byte> rawKey = UnwrapSlhDsaPrivateKey(privBytes, algorithm.PrivateKeySizeInBytes);
                return ImportSlhDsaPrivateKey(algorithm, rawKey);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(privBytes);
            }
        }

        public static SlhDsa ImportSubjectPublicKeyInfo(ReadOnlySpan<byte> source)
        {
            (string oid, byte[]? algParams, byte[] pubBytes, int bytesRead) = Pkcs8PbeCodec.DecodeSubjectPublicKeyInfo(source);
            if (bytesRead != source.Length)
            {
                throw new CryptographicException("ASN1 trailing data in SubjectPublicKeyInfo.");
            }

            if (algParams is not null)
            {
                throw new CryptographicException("SLH-DSA AlgorithmIdentifier must not contain parameters.");
            }

            SlhDsaAlgorithm algorithm = SlhDsaCore.GetAlgorithmFromOid(oid);
            return ImportSlhDsaPublicKey(algorithm, pubBytes);
        }

        public byte[] SignData(ReadOnlySpan<byte> data, ReadOnlySpan<byte> context = default)
        {
            ThrowIfDisposed();
            byte[] signature = new byte[_algorithm.SignatureSizeInBytes];
            int written = SignDataCore(data, context, signature);
            return written == signature.Length ? signature : signature.AsSpan(0, written).ToArray();
        }

        public bool VerifyData(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature, ReadOnlySpan<byte> context = default)
        {
            ThrowIfDisposed();
            if (context.Length > 255)
            {
                throw new ArgumentOutOfRangeException(nameof(context), "SLH-DSA context length must not exceed 255 bytes.");
            }

            if (signature.Length != _algorithm.SignatureSizeInBytes)
            {
                return false;
            }

            return VerifyDataCore(data, context, signature);
        }

        public byte[] SignPreHash(ReadOnlySpan<byte> hash, ReadOnlySpan<byte> context, string hashAlgorithmOid)
        {
            ThrowIfDisposed();
            ArgumentException.ThrowIfNullOrEmpty(hashAlgorithmOid);
            byte[] signature = new byte[_algorithm.SignatureSizeInBytes];
            int written = SignPreHashCore(hash, context, hashAlgorithmOid, signature);
            return written == signature.Length ? signature : signature.AsSpan(0, written).ToArray();
        }

        public bool VerifyPreHash(
            ReadOnlySpan<byte> hash,
            ReadOnlySpan<byte> context,
            ReadOnlySpan<byte> signature,
            string hashAlgorithmOid)
        {
            ThrowIfDisposed();
            ArgumentException.ThrowIfNullOrEmpty(hashAlgorithmOid);
            if (context.Length > 255)
            {
                throw new ArgumentOutOfRangeException(nameof(context), "SLH-DSA context length must not exceed 255 bytes.");
            }

            if (signature.Length != _algorithm.SignatureSizeInBytes)
            {
                return false;
            }

            return VerifyPreHashCore(hash, context, signature, hashAlgorithmOid);
        }

        public byte[] ExportSlhDsaPrivateKey()
        {
            ThrowIfDisposed();
            if (_privateKey is null)
            {
                throw new CryptographicException("No private key is loaded.");
            }

            byte[] copy = new byte[_privateKey.Length];
            Buffer.BlockCopy(_privateKey, 0, copy, 0, _privateKey.Length);
            return copy;
        }

        public byte[] ExportSlhDsaPublicKey()
        {
            ThrowIfDisposed();
            if (_publicKey is null)
            {
                throw new CryptographicException("No public key is loaded.");
            }

            byte[] copy = new byte[_publicKey.Length];
            Buffer.BlockCopy(_publicKey, 0, copy, 0, _publicKey.Length);
            return copy;
        }

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (_disposed)
            {
                return;
            }

            if (disposing)
            {
                if (_privateKey is not null)
                {
                    CryptographicOperations.ZeroMemory(_privateKey);
                    _privateKey = null;
                }

                _publicKey = null;
            }

            _disposed = true;
        }

        private protected abstract void GenerateKeyCore(SlhDsaAlgorithm algorithm);

        private protected abstract void ImportPrivateKeyCore(SlhDsaAlgorithm algorithm, ReadOnlySpan<byte> source);

        private protected abstract void ImportPublicKeyCore(SlhDsaAlgorithm algorithm, ReadOnlySpan<byte> source);

        private protected abstract int SignDataCore(ReadOnlySpan<byte> data, ReadOnlySpan<byte> context, Span<byte> destination);

        private protected abstract bool VerifyDataCore(ReadOnlySpan<byte> data, ReadOnlySpan<byte> context, ReadOnlySpan<byte> signature);

        private protected abstract int SignPreHashCore(
            ReadOnlySpan<byte> hash,
            ReadOnlySpan<byte> context,
            string hashAlgorithmOid,
            Span<byte> destination);

        private protected abstract bool VerifyPreHashCore(
            ReadOnlySpan<byte> hash,
            ReadOnlySpan<byte> context,
            ReadOnlySpan<byte> signature,
            string hashAlgorithmOid);

        private protected void ThrowIfDisposed()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
        }

        private static void ValidateExactLength(int actual, int expected, string paramName)
        {
            if (actual != expected)
            {
                throw new CryptographicException($"Invalid key length: expected {expected} bytes, got {actual}.");
            }
        }

        private static ReadOnlySpan<byte> UnwrapSlhDsaPrivateKey(byte[] privBytes, int expectedLength)
        {
            if (privBytes.Length == expectedLength)
            {
                return privBytes;
            }

            // Also accept legacy draft OCTET STRING-wrapped privateKey payload.
            int off = 0;
            if (Asn1Helper.TryReadTlv(privBytes, ref off, out byte tag, out ReadOnlySpan<byte> inner)
                && tag == Asn1Helper.TagOctetString
                && off == privBytes.Length
                && inner.Length == expectedLength)
            {
                return privBytes.AsSpan(privBytes.Length - expectedLength, expectedLength);
            }

            throw new CryptographicException($"Invalid SLH-DSA private key length in PKCS#8: expected {expectedLength} bytes, got {privBytes.Length}.");
        }
    }

    internal sealed class ManagedSlhDsa : SlhDsa
    {
        internal ManagedSlhDsa(SlhDsaAlgorithm algorithm) : base(algorithm)
        {
        }

        private protected override void GenerateKeyCore(SlhDsaAlgorithm algorithm)
        {
            _algorithm = algorithm;
            SlhDsaCore.GenerateKey(algorithm, out _privateKey, out _publicKey);
        }

        private protected override void ImportPrivateKeyCore(SlhDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            _algorithm = algorithm;
            _privateKey = source.ToArray();
            int pkLen = algorithm.PublicKeySizeInBytes;
            _publicKey = source.Slice(pkLen, pkLen).ToArray();
        }

        private protected override void ImportPublicKeyCore(SlhDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            _algorithm = algorithm;
            _privateKey = null;
            _publicKey = source.ToArray();
        }

        private protected override int SignDataCore(ReadOnlySpan<byte> data, ReadOnlySpan<byte> context, Span<byte> destination)
        {
            if (_privateKey is null)
            {
                throw new CryptographicException("Cannot sign without a private key.");
            }

            SlhDsaCore.SignData(_algorithm, _privateKey, data, context, destination);
            return _algorithm.SignatureSizeInBytes;
        }

        private protected override bool VerifyDataCore(ReadOnlySpan<byte> data, ReadOnlySpan<byte> context, ReadOnlySpan<byte> signature)
        {
            if (_publicKey is null)
            {
                return false;
            }

            return SlhDsaCore.VerifyData(_algorithm, _publicKey, data, context, signature);
        }

        private protected override int SignPreHashCore(
            ReadOnlySpan<byte> hash,
            ReadOnlySpan<byte> context,
            string hashAlgorithmOid,
            Span<byte> destination)
        {
            if (_privateKey is null)
            {
                throw new CryptographicException("Cannot sign without a private key.");
            }

            SlhDsaCore.SignPreHash(_algorithm, _privateKey, hash, context, hashAlgorithmOid, destination);
            return _algorithm.SignatureSizeInBytes;
        }

        private protected override bool VerifyPreHashCore(
            ReadOnlySpan<byte> hash,
            ReadOnlySpan<byte> context,
            ReadOnlySpan<byte> signature,
            string hashAlgorithmOid)
        {
            if (_publicKey is null)
            {
                return false;
            }

            return SlhDsaCore.VerifyPreHash(_algorithm, _publicKey, hash, context, hashAlgorithmOid, signature);
        }
    }

    public sealed partial class SlhDsaCng : SlhDsa
    {
        public SlhDsaCng() : this(SlhDsaAlgorithm.SlhDsaSha2_128s)
        {
        }

        public SlhDsaCng(SlhDsaAlgorithm algorithm) : base(algorithm)
        {
            GenerateKeyCore(algorithm);
        }

        private protected override void GenerateKeyCore(SlhDsaAlgorithm algorithm)
        {
            _algorithm = algorithm;
            SlhDsaCore.GenerateKey(algorithm, out _privateKey, out _publicKey);
        }

        private protected override void ImportPrivateKeyCore(SlhDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            _algorithm = algorithm;
            _privateKey = source.ToArray();
            int pkLen = algorithm.PublicKeySizeInBytes;
            _publicKey = source.Slice(pkLen, pkLen).ToArray();
        }

        private protected override void ImportPublicKeyCore(SlhDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            _algorithm = algorithm;
            _privateKey = null;
            _publicKey = source.ToArray();
        }

        private protected override int SignDataCore(ReadOnlySpan<byte> data, ReadOnlySpan<byte> context, Span<byte> destination)
        {
            if (_privateKey is null)
            {
                throw new CryptographicException("Cannot sign without a private key.");
            }

            SlhDsaCore.SignData(_algorithm, _privateKey, data, context, destination);
            return _algorithm.SignatureSizeInBytes;
        }

        private protected override bool VerifyDataCore(ReadOnlySpan<byte> data, ReadOnlySpan<byte> context, ReadOnlySpan<byte> signature)
        {
            if (_publicKey is null)
            {
                return false;
            }

            return SlhDsaCore.VerifyData(_algorithm, _publicKey, data, context, signature);
        }

        private protected override int SignPreHashCore(
            ReadOnlySpan<byte> hash,
            ReadOnlySpan<byte> context,
            string hashAlgorithmOid,
            Span<byte> destination)
        {
            if (_privateKey is null)
            {
                throw new CryptographicException("Cannot sign without a private key.");
            }

            SlhDsaCore.SignPreHash(_algorithm, _privateKey, hash, context, hashAlgorithmOid, destination);
            return _algorithm.SignatureSizeInBytes;
        }

        private protected override bool VerifyPreHashCore(
            ReadOnlySpan<byte> hash,
            ReadOnlySpan<byte> context,
            ReadOnlySpan<byte> signature,
            string hashAlgorithmOid)
        {
            if (_publicKey is null)
            {
                return false;
            }

            return SlhDsaCore.VerifyPreHash(_algorithm, _publicKey, hash, context, hashAlgorithmOid, signature);
        }
    }

    public sealed partial class SlhDsaOpenSsl : SlhDsa
    {
        public SlhDsaOpenSsl() : this(SlhDsaAlgorithm.SlhDsaSha2_128s)
        {
        }

        public SlhDsaOpenSsl(SlhDsaAlgorithm algorithm) : base(algorithm)
        {
            GenerateKeyCore(algorithm);
        }

        private protected override void GenerateKeyCore(SlhDsaAlgorithm algorithm)
        {
            _algorithm = algorithm;
            SlhDsaCore.GenerateKey(algorithm, out _privateKey, out _publicKey);
        }

        private protected override void ImportPrivateKeyCore(SlhDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            _algorithm = algorithm;
            _privateKey = source.ToArray();
            int pkLen = algorithm.PublicKeySizeInBytes;
            _publicKey = source.Slice(pkLen, pkLen).ToArray();
        }

        private protected override void ImportPublicKeyCore(SlhDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            _algorithm = algorithm;
            _privateKey = null;
            _publicKey = source.ToArray();
        }

        private protected override int SignDataCore(ReadOnlySpan<byte> data, ReadOnlySpan<byte> context, Span<byte> destination)
        {
            if (_privateKey is null)
            {
                throw new CryptographicException("Cannot sign without a private key.");
            }

            SlhDsaCore.SignData(_algorithm, _privateKey, data, context, destination);
            return _algorithm.SignatureSizeInBytes;
        }

        private protected override bool VerifyDataCore(ReadOnlySpan<byte> data, ReadOnlySpan<byte> context, ReadOnlySpan<byte> signature)
        {
            if (_publicKey is null)
            {
                return false;
            }

            return SlhDsaCore.VerifyData(_algorithm, _publicKey, data, context, signature);
        }

        private protected override int SignPreHashCore(
            ReadOnlySpan<byte> hash,
            ReadOnlySpan<byte> context,
            string hashAlgorithmOid,
            Span<byte> destination)
        {
            if (_privateKey is null)
            {
                throw new CryptographicException("Cannot sign without a private key.");
            }

            SlhDsaCore.SignPreHash(_algorithm, _privateKey, hash, context, hashAlgorithmOid, destination);
            return _algorithm.SignatureSizeInBytes;
        }

        private protected override bool VerifyPreHashCore(
            ReadOnlySpan<byte> hash,
            ReadOnlySpan<byte> context,
            ReadOnlySpan<byte> signature,
            string hashAlgorithmOid)
        {
            if (_publicKey is null)
            {
                return false;
            }

            return SlhDsaCore.VerifyPreHash(_algorithm, _publicKey, hash, context, hashAlgorithmOid, signature);
        }
    }

    public abstract partial class X25519DiffieHellman : AsymmetricAlgorithm
    {
        public const int KeySizeInBytes = 32;
        internal const string OidX25519 = "1.3.101.110";

        private protected byte[]? _privateKey;
        private protected byte[]? _publicKey;
        private protected bool _disposed;

        protected X25519DiffieHellman()
        {
            KeySizeValue = KeySizeInBytes * 8;
        }

        public static bool IsSupported => true;

        public static new X25519DiffieHellman Create() => GenerateKey();

        public virtual void ImportRawPrivateKey(ReadOnlySpan<byte> source)
        {
            ThrowIfDisposed();
            if (source.Length != KeySizeInBytes)
            {
                throw new CryptographicException($"X25519 private key must be {KeySizeInBytes} bytes.");
            }

            byte[]? oldPriv = _privateKey;
            byte[] newPriv = source.ToArray();
            byte[] newPub = new byte[KeySizeInBytes];
            X25519Math.ScalarBaseMult(newPriv, newPub);

            _privateKey = newPriv;
            _publicKey = newPub;
            if (oldPriv is not null)
            {
                CryptographicOperations.ZeroMemory(oldPriv);
            }
        }

        public virtual void ImportRawPublicKey(ReadOnlySpan<byte> source)
        {
            ThrowIfDisposed();
            if (source.Length != KeySizeInBytes)
            {
                throw new CryptographicException($"X25519 public key must be {KeySizeInBytes} bytes.");
            }

            if (_privateKey is not null)
            {
                CryptographicOperations.ZeroMemory(_privateKey);
                _privateKey = null;
            }

            _publicKey = source.ToArray();
        }

        public override void ImportPkcs8PrivateKey(ReadOnlySpan<byte> source, out int bytesRead)
        {
            ThrowIfDisposed();
            (string oid, byte[]? algParams, byte[] privBytes, int read) = Pkcs8PbeCodec.DecodePrivateKeyInfo(source);
            try
            {
                if (!string.Equals(oid, OidX25519, StringComparison.Ordinal))
                {
                    throw new CryptographicException($"Unexpected algorithm OID '{oid}' for X25519 PKCS#8 private key.");
                }

                if (algParams is not null)
                {
                    throw new CryptographicException("X25519 AlgorithmIdentifier must not contain parameters.");
                }

                // RFC 8410 Section 7: CurvePrivateKey ::= OCTET STRING (SIZE(32))
                int innerOff = 0;
                ReadOnlySpan<byte> innerKey = Asn1Helper.ReadTlvExpect(privBytes, ref innerOff, Asn1Helper.TagOctetString);
                if (innerOff != privBytes.Length || innerKey.Length != KeySizeInBytes)
                {
                    throw new CryptographicException("Invalid RFC 8410 X25519 CurvePrivateKey encoding.");
                }

                ImportRawPrivateKey(innerKey);
                bytesRead = read;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(privBytes);
            }
        }

        public override void ImportSubjectPublicKeyInfo(ReadOnlySpan<byte> source, out int bytesRead)
        {
            ThrowIfDisposed();
            (string oid, byte[]? algParams, byte[] pubBytes, int read) = Pkcs8PbeCodec.DecodeSubjectPublicKeyInfo(source);
            if (!string.Equals(oid, OidX25519, StringComparison.Ordinal))
            {
                throw new CryptographicException($"Unexpected algorithm OID '{oid}' for X25519 SubjectPublicKeyInfo.");
            }

            if (algParams is not null)
            {
                throw new CryptographicException("X25519 AlgorithmIdentifier must not contain parameters.");
            }

            if (pubBytes.Length != KeySizeInBytes)
            {
                throw new CryptographicException($"Invalid X25519 public key length: expected {KeySizeInBytes} bytes, got {pubBytes.Length}.");
            }

            ImportRawPublicKey(pubBytes);
            bytesRead = read;
        }

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, ReadOnlySpan<byte> source, out int bytesRead)
        {
            ThrowIfDisposed();
            byte[] pkcs8 = Pkcs8PbeCodec.DecryptPrivateKeyInfo(source, passwordBytes, out int read);
            try
            {
                ImportPkcs8PrivateKey(pkcs8, out int innerRead);
                if (innerRead != pkcs8.Length)
                {
                    throw new CryptographicException("ASN1 trailing data in decrypted PKCS#8 PrivateKeyInfo.");
                }

                bytesRead = read;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source, out int bytesRead)
        {
            ThrowIfDisposed();
            byte[] pkcs8 = Pkcs8PbeCodec.DecryptPrivateKeyInfo(source, password, out int read);
            try
            {
                ImportPkcs8PrivateKey(pkcs8, out int innerRead);
                if (innerRead != pkcs8.Length)
                {
                    throw new CryptographicException("ASN1 trailing data in decrypted PKCS#8 PrivateKeyInfo.");
                }

                bytesRead = read;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public byte[] DeriveRawSecretAgreement(ReadOnlySpan<byte> publicKey)
        {
            byte[] shared = new byte[KeySizeInBytes];
            DeriveRawSecretAgreement(publicKey, shared);
            return shared;
        }

        public virtual byte[] DeriveKeyFromHash(
            ReadOnlySpan<byte> publicKey,
            HashAlgorithmName hashAlgorithm,
            ReadOnlySpan<byte> secretPrepend = default,
            ReadOnlySpan<byte> secretAppend = default)
        {
            byte[] secret = DeriveRawSecretAgreement(publicKey);
            byte[] input = new byte[secretPrepend.Length + secret.Length + secretAppend.Length];
            try
            {
                secretPrepend.CopyTo(input);
                secret.CopyTo(input.AsSpan(secretPrepend.Length));
                secretAppend.CopyTo(input.AsSpan(secretPrepend.Length + secret.Length));
                return CryptographicOperations.HashData(hashAlgorithm, (ReadOnlySpan<byte>)input);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(secret);
                CryptographicOperations.ZeroMemory(input);
            }
        }

        public virtual byte[] DeriveKeyFromHmac(
            ReadOnlySpan<byte> publicKey,
            HashAlgorithmName hashAlgorithm,
            ReadOnlySpan<byte> hmacKey,
            ReadOnlySpan<byte> secretPrepend = default,
            ReadOnlySpan<byte> secretAppend = default)
        {
            byte[] secret = DeriveRawSecretAgreement(publicKey);
            byte[] input = new byte[secretPrepend.Length + secret.Length + secretAppend.Length];
            try
            {
                secretPrepend.CopyTo(input);
                secret.CopyTo(input.AsSpan(secretPrepend.Length));
                secretAppend.CopyTo(input.AsSpan(secretPrepend.Length + secret.Length));
                return CryptographicOperations.HmacData(hashAlgorithm, hmacKey, (ReadOnlySpan<byte>)input);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(secret);
                CryptographicOperations.ZeroMemory(input);
            }
        }

        public virtual byte[] DeriveKeyTls(
            ReadOnlySpan<byte> publicKey,
            ReadOnlySpan<byte> label,
            ReadOnlySpan<byte> seed)
        {
            byte[] secret = DeriveRawSecretAgreement(publicKey);
            try
            {
                // RFC 4346 TLS 1.1 PRF: P_MD5(S1, label || seed) XOR P_SHA1(S2, label || seed) (48 bytes)
                int half = (secret.Length + 1) / 2;
                ReadOnlySpan<byte> s1 = secret.AsSpan(0, half);
                ReadOnlySpan<byte> s2 = secret.AsSpan(secret.Length - half, half);

                byte[] labelSeed = new byte[label.Length + seed.Length];
                label.CopyTo(labelSeed);
                seed.CopyTo(labelSeed.AsSpan(label.Length));

                byte[] pMd5 = ExpandTlsP(HashAlgorithmName.MD5, s1, labelSeed, 48);
                byte[] pSha1 = ExpandTlsP(HashAlgorithmName.SHA1, s2, labelSeed, 48);
                byte[] result = new byte[48];
                for (int i = 0; i < 48; i++)
                {
                    result[i] = (byte)(pMd5[i] ^ pSha1[i]);
                }

                CryptographicOperations.ZeroMemory(pMd5);
                CryptographicOperations.ZeroMemory(pSha1);
                return result;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(secret);
            }
        }

        private static byte[] ExpandTlsP(HashAlgorithmName hashAlg, ReadOnlySpan<byte> key, ReadOnlySpan<byte> seed, int length)
        {
            byte[] output = new byte[length];
            byte[] a = CryptographicOperations.HmacData(hashAlg, key, seed);
            int offset = 0;
            while (offset < length)
            {
                byte[] aSeed = new byte[a.Length + seed.Length];
                Buffer.BlockCopy(a, 0, aSeed, 0, a.Length);
                seed.CopyTo(aSeed.AsSpan(a.Length));
                byte[] chunk = CryptographicOperations.HmacData(hashAlg, key, (ReadOnlySpan<byte>)aSeed);
                int take = Math.Min(chunk.Length, length - offset);
                Buffer.BlockCopy(chunk, 0, output, offset, take);
                offset += take;
                CryptographicOperations.ZeroMemory(chunk);
                CryptographicOperations.ZeroMemory(aSeed);
                if (offset < length)
                {
                    byte[] nextA = CryptographicOperations.HmacData(hashAlg, key, (ReadOnlySpan<byte>)a);
                    CryptographicOperations.ZeroMemory(a);
                    a = nextA;
                }
            }

            CryptographicOperations.ZeroMemory(a);
            return output;
        }

        public virtual byte[] ExportRawPrivateKey()
        {
            ThrowIfDisposed();
            if (_privateKey is null)
            {
                throw new CryptographicException("No private key is loaded.");
            }

            byte[] copy = new byte[KeySizeInBytes];
            Buffer.BlockCopy(_privateKey, 0, copy, 0, KeySizeInBytes);
            return copy;
        }

        public virtual byte[] ExportRawPublicKey()
        {
            ThrowIfDisposed();
            if (_publicKey is null)
            {
                throw new CryptographicException("No public key is loaded.");
            }

            byte[] copy = new byte[KeySizeInBytes];
            Buffer.BlockCopy(_publicKey, 0, copy, 0, KeySizeInBytes);
            return copy;
        }

        private protected void GenerateKeyMaterial()
        {
            byte[] priv = new byte[KeySizeInBytes];
            RandomNumberGenerator.Fill(priv);
            byte[] pub = new byte[KeySizeInBytes];
            X25519Math.ScalarBaseMult(priv, pub);

            if (_privateKey is not null)
            {
                CryptographicOperations.ZeroMemory(_privateKey);
            }

            _privateKey = priv;
            _publicKey = pub;
        }

        private protected void ThrowIfDisposed()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    if (_privateKey is not null)
                    {
                        CryptographicOperations.ZeroMemory(_privateKey);
                        _privateKey = null;
                    }

                    _publicKey = null;
                }

                _disposed = true;
            }

            base.Dispose(disposing);
        }
    }

    internal sealed class ManagedX25519DiffieHellman : X25519DiffieHellman
    {
        internal ManagedX25519DiffieHellman()
        {
        }

        internal static ManagedX25519DiffieHellman CreateGenerated()
        {
            ManagedX25519DiffieHellman key = new();
            key.GenerateKeyMaterial();
            return key;
        }
    }

    public sealed partial class X25519DiffieHellmanCng : X25519DiffieHellman
    {
        public X25519DiffieHellmanCng()
        {
            GenerateKeyMaterial();
        }
    }

    public sealed partial class X25519DiffieHellmanOpenSsl : X25519DiffieHellman
    {
        public X25519DiffieHellmanOpenSsl()
        {
            GenerateKeyMaterial();
        }
    }
}
