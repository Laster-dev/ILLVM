#nullable enable

using System;
using System.Diagnostics.CodeAnalysis;

namespace System.Security.Cryptography
{
    public enum HpkeAead : ushort
    {
        AES_128_GCM = 1,
        AES_256_GCM = 2,
        ChaCha20Poly1305 = 3,
    }

    public enum HpkeKdf : ushort
    {
        HKDF_SHA256 = 1,
        HKDF_SHA384 = 2,
        HKDF_SHA512 = 3,
        SHAKE128 = 16,
        SHAKE256 = 17,
    }

    public enum HpkeKem : ushort
    {
        DHKEM_P256_HKDF_SHA256 = 16,
        DHKEM_P384_HKDF_SHA384 = 17,
        DHKEM_P521_HKDF_SHA512 = 18,
        DHKEM_X25519_HKDF_SHA256 = 32,
        MLKEM_512 = 64,
        MLKEM_768 = 65,
        MLKEM_1024 = 66,
        MLKEM768_P256 = 80,
        MLKEM1024_P384 = 81,
    }

    public readonly partial struct HpkeSuite : IEquatable<HpkeSuite>
    {
        public HpkeSuite(HpkeKem kem, HpkeKdf kdf, HpkeAead aead)
            : this((ushort)kem, (ushort)kdf, (ushort)aead)
        {
        }

        public HpkeKem KemAlgorithm => (HpkeKem)KemId;
        public HpkeKdf KdfAlgorithm => (HpkeKdf)KdfId;
        public HpkeAead AeadAlgorithm => (HpkeAead)AeadId;

        public int AeadTagSizeInBytes => AeadAlgorithm switch
        {
            HpkeAead.AES_128_GCM => 16,
            HpkeAead.AES_256_GCM => 16,
            HpkeAead.ChaCha20Poly1305 => 16,
            _ => throw new CryptographicException($"Unsupported HPKE AEAD algorithm: {AeadAlgorithm}"),
        };

        public int EncapsulatedSecretSizeInBytes => KemAlgorithm switch
        {
            HpkeKem.DHKEM_P256_HKDF_SHA256 => 65,
            HpkeKem.DHKEM_P384_HKDF_SHA384 => 97,
            HpkeKem.DHKEM_P521_HKDF_SHA512 => 133,
            HpkeKem.DHKEM_X25519_HKDF_SHA256 => 32,
            HpkeKem.MLKEM_512 => 768,
            HpkeKem.MLKEM_768 => 1088,
            HpkeKem.MLKEM_1024 => 1568,
            HpkeKem.MLKEM768_P256 => 1184,
            HpkeKem.MLKEM1024_P384 => 1696,
            _ => throw new CryptographicException($"Unsupported HPKE KEM algorithm: {KemAlgorithm}"),
        };

        public int EncapsulationKeySizeInBytes => KemAlgorithm switch
        {
            HpkeKem.DHKEM_P256_HKDF_SHA256 => 65,
            HpkeKem.DHKEM_P384_HKDF_SHA384 => 97,
            HpkeKem.DHKEM_P521_HKDF_SHA512 => 133,
            HpkeKem.DHKEM_X25519_HKDF_SHA256 => 32,
            HpkeKem.MLKEM_512 => 800,
            HpkeKem.MLKEM_768 => 1184,
            HpkeKem.MLKEM_1024 => 1568,
            HpkeKem.MLKEM768_P256 => 1281,
            HpkeKem.MLKEM1024_P384 => 1697,
            _ => throw new CryptographicException($"Unsupported HPKE KEM algorithm: {KemAlgorithm}"),
        };

        public int DecapsulationKeySizeInBytes => KemAlgorithm switch
        {
            HpkeKem.DHKEM_P256_HKDF_SHA256 => 32,
            HpkeKem.DHKEM_P384_HKDF_SHA384 => 48,
            HpkeKem.DHKEM_P521_HKDF_SHA512 => 66,
            HpkeKem.DHKEM_X25519_HKDF_SHA256 => 32,
            HpkeKem.MLKEM_512 => 1632,
            HpkeKem.MLKEM_768 => 2400,
            HpkeKem.MLKEM_1024 => 3168,
            HpkeKem.MLKEM768_P256 => 2432,
            HpkeKem.MLKEM1024_P384 => 3216,
            _ => throw new CryptographicException($"Unsupported HPKE KEM algorithm: {KemAlgorithm}"),
        };

        public string Name => $"{KemAlgorithm}/{KdfAlgorithm}/{AeadAlgorithm}";

        public int GetCiphertextLength(int plaintextLength)
        {
            if (plaintextLength < 0)
                throw new ArgumentOutOfRangeException(nameof(plaintextLength));

            checked
            {
                return plaintextLength + AeadTagSizeInBytes;
            }
        }

        public static bool operator ==(HpkeSuite left, HpkeSuite right) =>
            left.KemId == right.KemId && left.KdfId == right.KdfId && left.AeadId == right.AeadId;

        public static bool operator !=(HpkeSuite left, HpkeSuite right) => !(left == right);

        public override string ToString() => Name;
    }

    public sealed partial class HpkeSender : IDisposable
    {
        public HpkeSuite Suite => _suite;

        public byte[] Seal(byte[] plaintext, byte[] associatedData)
        {
            ArgumentNullException.ThrowIfNull(plaintext);
            associatedData ??= Array.Empty<byte>();

            byte[] ciphertext = new byte[_suite.GetCiphertextLength(plaintext.Length)];
            Seal(plaintext, ciphertext, associatedData);
            return ciphertext;
        }

        public void Seal(ReadOnlySpan<byte> plaintext, Span<byte> ciphertext, ReadOnlySpan<byte> associatedData)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            int expectedLen = _suite.GetCiphertextLength(plaintext.Length);
            if (ciphertext.Length < expectedLen)
                throw new ArgumentException("Ciphertext buffer is too small.", nameof(ciphertext));

            HpkeCryptoHelpers.AeadSeal(
                _suite.AeadAlgorithm,
                _key,
                _baseNonce,
                _seq,
                associatedData,
                plaintext,
                ciphertext.Slice(0, expectedLen));

            _seq++;
        }

        public byte[] Export(byte[] exporterContext, int length)
        {
            exporterContext ??= Array.Empty<byte>();
            byte[] result = new byte[length];
            Export((ReadOnlySpan<byte>)exporterContext, (Span<byte>)result);
            return result;
        }

        public void Export(ReadOnlySpan<byte> exporterContext, Span<byte> destination)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            HpkeCryptoHelpers.ExpandWithLabel(
                _suite.KdfAlgorithm,
                _exporterSecret,
                "sec",
                exporterContext,
                destination);
        }

        internal static HpkeSender CreateInternal(HpkeSuite suite, byte[] encapsulatedKey, byte[] key, byte[] baseNonce, byte[] exporterSecret)
            => new HpkeSender(suite, encapsulatedKey, key, baseNonce, exporterSecret);
    }

    public sealed partial class HpkeRecipient : IDisposable
    {
        public HpkeSuite Suite => _suite;

        public byte[] Open(byte[] ciphertext, byte[] associatedData)
        {
            ArgumentNullException.ThrowIfNull(ciphertext);
            associatedData ??= Array.Empty<byte>();

            int tagSize = _suite.AeadTagSizeInBytes;
            if (ciphertext.Length < tagSize)
                throw new CryptographicException("Ciphertext is shorter than the AEAD tag size.");

            byte[] plaintext = new byte[ciphertext.Length - tagSize];
            Open(ciphertext, plaintext, associatedData);
            return plaintext;
        }

        public void Open(ReadOnlySpan<byte> ciphertext, Span<byte> plaintext, ReadOnlySpan<byte> associatedData)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            int tagSize = _suite.AeadTagSizeInBytes;
            if (ciphertext.Length < tagSize)
                throw new CryptographicException("Ciphertext is shorter than the AEAD tag size.");

            int expectedPlaintextLen = ciphertext.Length - tagSize;
            if (plaintext.Length < expectedPlaintextLen)
                throw new ArgumentException("Plaintext buffer is too small.", nameof(plaintext));

            HpkeCryptoHelpers.AeadOpen(
                _suite.AeadAlgorithm,
                _key,
                _baseNonce,
                _seq,
                associatedData,
                ciphertext,
                plaintext.Slice(0, expectedPlaintextLen));

            _seq++;
        }

        public byte[] Export(byte[] exporterContext, int length)
        {
            exporterContext ??= Array.Empty<byte>();
            byte[] result = new byte[length];
            Export((ReadOnlySpan<byte>)exporterContext, (Span<byte>)result);
            return result;
        }

        public void Export(ReadOnlySpan<byte> exporterContext, Span<byte> destination)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            HpkeCryptoHelpers.ExpandWithLabel(
                _suite.KdfAlgorithm,
                _exporterSecret,
                "sec",
                exporterContext,
                destination);
        }

        internal static HpkeRecipient CreateInternal(HpkeSuite suite, byte[] key, byte[] baseNonce, byte[] exporterSecret)
            => new HpkeRecipient(suite, key, baseNonce, exporterSecret);
    }

    public sealed class Hpke : IDisposable
    {
        private readonly HpkeSuite _suite;
        private byte[]? _encapsulationKey;
        private byte[]? _decapsulationKey;
        private bool _disposed;

        private Hpke(HpkeSuite suite, byte[]? encapsulationKey, byte[]? decapsulationKey)
        {
            _suite = suite;
            _encapsulationKey = encapsulationKey;
            _decapsulationKey = decapsulationKey;
        }

        public HpkeSuite Suite => _suite;

        public static bool IsSupported(HpkeSuite suite)
        {
            bool kemOk = suite.KemAlgorithm switch
            {
                HpkeKem.DHKEM_P256_HKDF_SHA256 => true,
                HpkeKem.DHKEM_P384_HKDF_SHA384 => true,
                HpkeKem.DHKEM_P521_HKDF_SHA512 => true,
                HpkeKem.DHKEM_X25519_HKDF_SHA256 => false,
                _ => false,
            };

            bool kdfOk = suite.KdfAlgorithm switch
            {
                HpkeKdf.HKDF_SHA256 => true,
                HpkeKdf.HKDF_SHA384 => true,
                HpkeKdf.HKDF_SHA512 => true,
                _ => false,
            };

            bool aeadOk = suite.AeadAlgorithm switch
            {
                HpkeAead.AES_128_GCM => true,
                HpkeAead.AES_256_GCM => true,
                HpkeAead.ChaCha20Poly1305 => true,
                _ => false,
            };

            return kemOk && kdfOk && aeadOk;
        }

        public static Hpke GenerateKey(HpkeSuite suite)
        {
            EnsureSupported(suite);

            ECCurve curve = HpkeCryptoHelpers.GetCurve(suite.KemAlgorithm);
            using ECDiffieHellman ecdh = ECDiffieHellman.Create(curve);
            ECParameters parameters = ecdh.ExportParameters(includePrivateParameters: true);

            byte[] encKey = HpkeCryptoHelpers.EncodeUncompressedPoint(parameters);
            byte[] decKey = (byte[])parameters.D!.Clone();

            return new Hpke(suite, encKey, decKey);
        }

        public static Hpke DeriveKey(HpkeSuite suite, byte[] ikm)
        {
            ArgumentNullException.ThrowIfNull(ikm);
            return DeriveKey(suite, (ReadOnlySpan<byte>)ikm);
        }

        public static Hpke DeriveKey(HpkeSuite suite, ReadOnlySpan<byte> ikm)
        {
            EnsureSupported(suite);

            ECCurve curve = HpkeCryptoHelpers.GetCurve(suite.KemAlgorithm);
            int keySize = suite.DecapsulationKeySizeInBytes;

            byte[] dkpPrk = HpkeCryptoHelpers.LabeledExtract(
                suite.KdfAlgorithm,
                ReadOnlySpan<byte>.Empty,
                suite.KemAlgorithm,
                "dkp_prk",
                ikm);

            byte[] sk = HpkeCryptoHelpers.DeriveKeyPairScalar(suite.KdfAlgorithm, curve, dkpPrk, keySize);
            CryptographicOperations.ZeroMemory(dkpPrk);

            using ECDiffieHellman ecdh = HpkeCryptoHelpers.CreateFromScalar(curve, sk);
            ECParameters pubParams = ecdh.ExportParameters(includePrivateParameters: false);
            byte[] encKey = HpkeCryptoHelpers.EncodeUncompressedPoint(pubParams);

            return new Hpke(suite, encKey, sk);
        }

        public static Hpke ImportDecapsulationKey(HpkeSuite suite, byte[] pkcs8PrivateKey)
        {
            ArgumentNullException.ThrowIfNull(pkcs8PrivateKey);
            return ImportDecapsulationKey(suite, (ReadOnlySpan<byte>)pkcs8PrivateKey);
        }

        public static Hpke ImportDecapsulationKey(HpkeSuite suite, ReadOnlySpan<byte> pkcs8PrivateKey)
        {
            EnsureSupported(suite);

            ECCurve curve = HpkeCryptoHelpers.GetCurve(suite.KemAlgorithm);
            using ECDiffieHellman ecdh = ECDiffieHellman.Create(curve);
            ecdh.ImportPkcs8PrivateKey(pkcs8PrivateKey, out _);

            ECParameters parameters = ecdh.ExportParameters(includePrivateParameters: true);
            byte[] encKey = HpkeCryptoHelpers.EncodeUncompressedPoint(parameters);
            byte[] decKey = (byte[])parameters.D!.Clone();

            return new Hpke(suite, encKey, decKey);
        }

        public static Hpke ImportEncapsulationKey(HpkeSuite suite, byte[] subjectPublicKeyInfo)
        {
            ArgumentNullException.ThrowIfNull(subjectPublicKeyInfo);
            return ImportEncapsulationKey(suite, (ReadOnlySpan<byte>)subjectPublicKeyInfo);
        }

        public static Hpke ImportEncapsulationKey(HpkeSuite suite, ReadOnlySpan<byte> subjectPublicKeyInfo)
        {
            EnsureSupported(suite);

            ECCurve curve = HpkeCryptoHelpers.GetCurve(suite.KemAlgorithm);
            using ECDiffieHellman ecdh = ECDiffieHellman.Create(curve);
            ecdh.ImportSubjectPublicKeyInfo(subjectPublicKeyInfo, out _);

            ECParameters parameters = ecdh.ExportParameters(includePrivateParameters: false);
            byte[] encKey = HpkeCryptoHelpers.EncodeUncompressedPoint(parameters);

            return new Hpke(suite, encKey, decapsulationKey: null);
        }

        public byte[] ExportDecapsulationKey()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_decapsulationKey is null)
                throw new CryptographicException("No decapsulation key is available.");

            byte[] result = new byte[_decapsulationKey.Length];
            ExportDecapsulationKey(result);
            return result;
        }

        public void ExportDecapsulationKey(Span<byte> destination)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_decapsulationKey is null)
                throw new CryptographicException("No decapsulation key is available.");

            if (destination.Length < _decapsulationKey.Length)
                throw new ArgumentException("Destination buffer is too small.", nameof(destination));

            _decapsulationKey.AsSpan().CopyTo(destination);
        }

        public byte[] ExportEncapsulationKey()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_encapsulationKey is null)
                throw new CryptographicException("No encapsulation key is available.");

            byte[] result = new byte[_encapsulationKey.Length];
            ExportEncapsulationKey(result);
            return result;
        }

        public void ExportEncapsulationKey(Span<byte> destination)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_encapsulationKey is null)
                throw new CryptographicException("No encapsulation key is available.");

            if (destination.Length < _encapsulationKey.Length)
                throw new ArgumentException("Destination buffer is too small.", nameof(destination));

            _encapsulationKey.AsSpan().CopyTo(destination);
        }

        public HpkeSender CreateSender(out byte[] encapsulatedSecret, ReadOnlySpan<byte> info)
        {
            encapsulatedSecret = new byte[_suite.EncapsulatedSecretSizeInBytes];
            return CreateSender(encapsulatedSecret, info);
        }

        public HpkeSender CreateSender(Span<byte> encapsulatedSecret, ReadOnlySpan<byte> info)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            EnsureSupported(_suite);
            if (_encapsulationKey is null)
                throw new CryptographicException("No encapsulation key is available.");

            byte[] sharedSecret = HpkeCryptoHelpers.Encap(_suite, _encapsulationKey, encapsulatedSecret);
            return HpkeCryptoHelpers.CreateSenderContext(
                _suite,
                sharedSecret,
                info,
                mode: 0x00,
                psk: ReadOnlySpan<byte>.Empty,
                pskId: ReadOnlySpan<byte>.Empty);
        }

        public HpkeSender CreatePskSender(byte[] info, byte[] psk, out byte[] encapsulatedSecret, byte[] pskId)
        {
            ArgumentNullException.ThrowIfNull(info);
            ArgumentNullException.ThrowIfNull(psk);
            ArgumentNullException.ThrowIfNull(pskId);
            return CreatePskSender((ReadOnlySpan<byte>)info, (ReadOnlySpan<byte>)psk, out encapsulatedSecret, (ReadOnlySpan<byte>)pskId);
        }

        public HpkeSender CreatePskSender(ReadOnlySpan<byte> info, ReadOnlySpan<byte> psk, out byte[] encapsulatedSecret, ReadOnlySpan<byte> pskId)
        {
            encapsulatedSecret = new byte[_suite.EncapsulatedSecretSizeInBytes];
            return CreatePskSender(info, psk, encapsulatedSecret, pskId);
        }

        public HpkeSender CreatePskSender(ReadOnlySpan<byte> info, ReadOnlySpan<byte> psk, Span<byte> encapsulatedSecret, ReadOnlySpan<byte> pskId)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            EnsureSupported(_suite);
            if (_encapsulationKey is null)
                throw new CryptographicException("No encapsulation key is available.");

            byte[] sharedSecret = HpkeCryptoHelpers.Encap(_suite, _encapsulationKey, encapsulatedSecret);
            return HpkeCryptoHelpers.CreateSenderContext(
                _suite,
                sharedSecret,
                info,
                mode: 0x01,
                psk: psk,
                pskId: pskId);
        }

        public HpkeRecipient CreateRecipient(byte[] encapsulatedSecret, byte[] info)
        {
            ArgumentNullException.ThrowIfNull(encapsulatedSecret);
            ArgumentNullException.ThrowIfNull(info);
            return CreateRecipient((ReadOnlySpan<byte>)encapsulatedSecret, (ReadOnlySpan<byte>)info);
        }

        public HpkeRecipient CreateRecipient(ReadOnlySpan<byte> encapsulatedSecret, ReadOnlySpan<byte> info)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            EnsureSupported(_suite);
            if (_decapsulationKey is null || _encapsulationKey is null)
                throw new CryptographicException("No decapsulation key is available.");

            byte[] sharedSecret = HpkeCryptoHelpers.Decap(_suite, _decapsulationKey, _encapsulationKey, encapsulatedSecret);
            return HpkeCryptoHelpers.CreateRecipientContext(
                _suite,
                sharedSecret,
                info,
                mode: 0x00,
                psk: ReadOnlySpan<byte>.Empty,
                pskId: ReadOnlySpan<byte>.Empty);
        }

        public HpkeRecipient CreatePskRecipient(byte[] encapsulatedSecret, byte[] info, byte[] psk, byte[] pskId)
        {
            ArgumentNullException.ThrowIfNull(encapsulatedSecret);
            ArgumentNullException.ThrowIfNull(info);
            ArgumentNullException.ThrowIfNull(psk);
            ArgumentNullException.ThrowIfNull(pskId);
            return CreatePskRecipient((ReadOnlySpan<byte>)encapsulatedSecret, (ReadOnlySpan<byte>)info, (ReadOnlySpan<byte>)psk, (ReadOnlySpan<byte>)pskId);
        }

        public HpkeRecipient CreatePskRecipient(ReadOnlySpan<byte> encapsulatedSecret, ReadOnlySpan<byte> info, ReadOnlySpan<byte> psk, ReadOnlySpan<byte> pskId)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            EnsureSupported(_suite);
            if (_decapsulationKey is null || _encapsulationKey is null)
                throw new CryptographicException("No decapsulation key is available.");

            byte[] sharedSecret = HpkeCryptoHelpers.Decap(_suite, _decapsulationKey, _encapsulationKey, encapsulatedSecret);
            return HpkeCryptoHelpers.CreateRecipientContext(
                _suite,
                sharedSecret,
                info,
                mode: 0x01,
                psk: psk,
                pskId: pskId);
        }

        public void Seal(ReadOnlySpan<byte> info, out byte[] encapsulatedSecret, out byte[] ciphertext, ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> associatedData)
        {
            encapsulatedSecret = new byte[_suite.EncapsulatedSecretSizeInBytes];
            ciphertext = new byte[_suite.GetCiphertextLength(plaintext.Length)];
            Seal(info, encapsulatedSecret, ciphertext, plaintext, associatedData);
        }

        public void Seal(byte[] info, out byte[] encapsulatedSecret, out byte[] ciphertext, byte[] plaintext, byte[] associatedData)
        {
            ArgumentNullException.ThrowIfNull(info);
            ArgumentNullException.ThrowIfNull(plaintext);
            associatedData ??= Array.Empty<byte>();
            Seal((ReadOnlySpan<byte>)info, out encapsulatedSecret, out ciphertext, (ReadOnlySpan<byte>)plaintext, (ReadOnlySpan<byte>)associatedData);
        }

        public void Seal(ReadOnlySpan<byte> info, Span<byte> encapsulatedSecret, Span<byte> ciphertext, ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> associatedData)
        {
            using HpkeSender sender = CreateSender(encapsulatedSecret, info);
            sender.Seal(plaintext, ciphertext, associatedData);
        }

        public byte[] Open(byte[] encapsulatedSecret, byte[] info, byte[] ciphertext, byte[] associatedData)
        {
            ArgumentNullException.ThrowIfNull(encapsulatedSecret);
            ArgumentNullException.ThrowIfNull(info);
            ArgumentNullException.ThrowIfNull(ciphertext);
            associatedData ??= Array.Empty<byte>();
            return Open((ReadOnlySpan<byte>)encapsulatedSecret, (ReadOnlySpan<byte>)info, (ReadOnlySpan<byte>)ciphertext, (ReadOnlySpan<byte>)associatedData);
        }

        public byte[] Open(ReadOnlySpan<byte> encapsulatedSecret, ReadOnlySpan<byte> info, ReadOnlySpan<byte> ciphertext, ReadOnlySpan<byte> associatedData)
        {
            int tagSize = _suite.AeadTagSizeInBytes;
            if (ciphertext.Length < tagSize)
                throw new CryptographicException("Ciphertext is shorter than the AEAD tag size.");

            byte[] plaintext = new byte[ciphertext.Length - tagSize];
            Open(encapsulatedSecret, info, plaintext, ciphertext, associatedData);
            return plaintext;
        }

        public void Open(ReadOnlySpan<byte> encapsulatedSecret, ReadOnlySpan<byte> info, Span<byte> plaintext, ReadOnlySpan<byte> ciphertext, ReadOnlySpan<byte> associatedData)
        {
            using HpkeRecipient recipient = CreateRecipient(encapsulatedSecret, info);
            recipient.Open(ciphertext, plaintext, associatedData);
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                if (_encapsulationKey is not null)
                    CryptographicOperations.ZeroMemory(_encapsulationKey);
                if (_decapsulationKey is not null)
                    CryptographicOperations.ZeroMemory(_decapsulationKey);
                _encapsulationKey = null;
                _decapsulationKey = null;
                _disposed = true;
            }
        }

        private static void EnsureSupported(HpkeSuite suite)
        {
            if (!IsSupported(suite))
                throw new PlatformNotSupportedException($"HPKE suite '{suite}' is not supported.");
        }
    }

    internal static class HpkeCryptoHelpers
    {
        private static readonly byte[] HpkeV1Prefix = "HPKE-v1"u8.ToArray();
        private static readonly byte[] KemPrefix = "KEM"u8.ToArray();

        public static ECCurve GetCurve(HpkeKem kem) => kem switch
        {
            HpkeKem.DHKEM_P256_HKDF_SHA256 => ECCurve.NamedCurves.nistP256,
            HpkeKem.DHKEM_P384_HKDF_SHA384 => ECCurve.NamedCurves.nistP384,
            HpkeKem.DHKEM_P521_HKDF_SHA512 => ECCurve.NamedCurves.nistP521,
            _ => throw new PlatformNotSupportedException($"DHKEM curve not supported for {kem}."),
        };

        public static HashAlgorithmName GetKemHash(HpkeKem kem) => kem switch
        {
            HpkeKem.DHKEM_P256_HKDF_SHA256 => HashAlgorithmName.SHA256,
            HpkeKem.DHKEM_P384_HKDF_SHA384 => HashAlgorithmName.SHA384,
            HpkeKem.DHKEM_P521_HKDF_SHA512 => HashAlgorithmName.SHA512,
            _ => throw new PlatformNotSupportedException($"KEM hash not supported for {kem}."),
        };

        public static HashAlgorithmName GetKdfHash(HpkeKdf kdf) => kdf switch
        {
            HpkeKdf.HKDF_SHA256 => HashAlgorithmName.SHA256,
            HpkeKdf.HKDF_SHA384 => HashAlgorithmName.SHA384,
            HpkeKdf.HKDF_SHA512 => HashAlgorithmName.SHA512,
            _ => throw new PlatformNotSupportedException($"KDF hash not supported for {kdf}."),
        };

        public static byte[] EncodeUncompressedPoint(ECParameters parameters)
        {
            int coordSize = parameters.Q.X!.Length;
            byte[] encoded = new byte[1 + coordSize * 2];
            encoded[0] = 0x04;
            parameters.Q.X.CopyTo(encoded, 1);
            parameters.Q.Y!.CopyTo(encoded, 1 + coordSize);
            return encoded;
        }

        public static ECDiffieHellman CreateFromScalar(ECCurve curve, byte[] scalar)
        {
            ECParameters parameters = new ECParameters
            {
                Curve = curve,
                D = scalar,
            };
            ECDiffieHellman ecdh = ECDiffieHellman.Create(parameters);
            return ecdh;
        }

        public static byte[] DeriveKeyPairScalar(HpkeKdf kdf, ECCurve curve, byte[] dkpPrk, int keySize)
        {
            byte[] candidate = new byte[keySize];
            byte counter = 0;
            byte[] counterBuf = new byte[1];

            while (true)
            {
                counterBuf[0] = counter;
                ExpandWithLabel(kdf, dkpPrk, "candidate", counterBuf, candidate);

                if (curve.Oid?.Value == ECCurve.NamedCurves.nistP521.Oid?.Value)
                {
                    candidate[0] &= 0x01;
                }

                // Basic non-zero check; full RFC 9180 rejection sampling would also check < order.
                bool nonZero = false;
                for (int i = 0; i < candidate.Length; i++)
                {
                    if (candidate[i] != 0)
                    {
                        nonZero = true;
                        break;
                    }
                }

                if (nonZero)
                    return candidate;

                counter++;
                if (counter == 0)
                    throw new CryptographicException("Failed to derive valid KEM scalar.");
            }
        }

        public static byte[] Encap(HpkeSuite suite, byte[] recipientEncKey, Span<byte> encapsulatedSecret)
        {
            ECCurve curve = GetCurve(suite.KemAlgorithm);
            using ECDiffieHellman ephemeral = ECDiffieHellman.Create(curve);
            ECParameters ephParams = ephemeral.ExportParameters(includePrivateParameters: true);
            byte[] ephEncKey = EncodeUncompressedPoint(ephParams);

            if (encapsulatedSecret.Length < ephEncKey.Length)
                throw new ArgumentException("Encapsulated secret buffer is too small.", nameof(encapsulatedSecret));
            ephEncKey.CopyTo(encapsulatedSecret);

            using ECDiffieHellman recipientKey = DecodePublicKey(curve, recipientEncKey);
            byte[] dh = ephemeral.DeriveRawSecretAgreement(recipientKey.PublicKey);

            byte[] kemContext = new byte[ephEncKey.Length + recipientEncKey.Length];
            ephEncKey.CopyTo(kemContext.AsSpan(0));
            recipientEncKey.CopyTo(kemContext.AsSpan(ephEncKey.Length));

            byte[] sharedSecret = ExtractAndExpandKem(suite.KemAlgorithm, dh, kemContext);
            CryptographicOperations.ZeroMemory(dh);
            return sharedSecret;
        }

        public static byte[] Decap(HpkeSuite suite, byte[] recipientDecKey, byte[] recipientEncKey, ReadOnlySpan<byte> encapsulatedSecret)
        {
            ECCurve curve = GetCurve(suite.KemAlgorithm);
            int encLen = suite.EncapsulationKeySizeInBytes;
            if (encapsulatedSecret.Length < encLen)
                throw new CryptographicException("Encapsulated secret is too short.");

            ReadOnlySpan<byte> ephEncKey = encapsulatedSecret.Slice(0, encLen);
            using ECDiffieHellman recipientKey = CreateFromScalar(curve, recipientDecKey);
            using ECDiffieHellman ephemeralKey = DecodePublicKey(curve, ephEncKey);

            byte[] dh = recipientKey.DeriveRawSecretAgreement(ephemeralKey.PublicKey);

            byte[] kemContext = new byte[ephEncKey.Length + recipientEncKey.Length];
            ephEncKey.CopyTo(kemContext.AsSpan(0));
            recipientEncKey.CopyTo(kemContext.AsSpan(ephEncKey.Length));

            byte[] sharedSecret = ExtractAndExpandKem(suite.KemAlgorithm, dh, kemContext);
            CryptographicOperations.ZeroMemory(dh);
            return sharedSecret;
        }

        private static ECDiffieHellman DecodePublicKey(ECCurve curve, ReadOnlySpan<byte> encoded)
        {
            if (encoded.Length < 3 || encoded[0] != 0x04)
                throw new CryptographicException("Invalid uncompressed EC public key.");

            int coordSize = (encoded.Length - 1) / 2;
            byte[] x = encoded.Slice(1, coordSize).ToArray();
            byte[] y = encoded.Slice(1 + coordSize, coordSize).ToArray();

            ECParameters parameters = new ECParameters
            {
                Curve = curve,
                Q = new ECPoint { X = x, Y = y },
            };
            return ECDiffieHellman.Create(parameters);
        }

        private static byte[] ExtractAndExpandKem(HpkeKem kem, byte[] dh, byte[] kemContext)
        {
            HashAlgorithmName hash = GetKemHash(kem);
            ushort kemId = (ushort)kem;

            byte[] suiteId = new byte[KemPrefix.Length + 2];
            KemPrefix.CopyTo(suiteId, 0);
            suiteId[KemPrefix.Length] = (byte)(kemId >> 8);
            suiteId[KemPrefix.Length + 1] = (byte)(kemId & 0xFF);

            byte[] eaePrk = LabeledExtractRaw(hash, ReadOnlySpan<byte>.Empty, suiteId, "eae_prk", dh);
            int nSecret = hash.Name == "SHA256" ? 32 : hash.Name == "SHA384" ? 48 : 64;
            byte[] sharedSecret = new byte[nSecret];
            LabeledExpandRaw(hash, eaePrk, suiteId, "shared_secret", kemContext, sharedSecret);
            CryptographicOperations.ZeroMemory(eaePrk);
            return sharedSecret;
        }

        public static byte[] LabeledExtract(HpkeKdf kdf, ReadOnlySpan<byte> salt, HpkeKem kem, string label, ReadOnlySpan<byte> ikm)
        {
            HashAlgorithmName hash = GetKdfHash(kdf);
            ushort kemId = (ushort)kem;
            byte[] suiteId = new byte[KemPrefix.Length + 2];
            KemPrefix.CopyTo(suiteId, 0);
            suiteId[KemPrefix.Length] = (byte)(kemId >> 8);
            suiteId[KemPrefix.Length + 1] = (byte)(kemId & 0xFF);
            return LabeledExtractRaw(hash, salt, suiteId, label, ikm);
        }

        private static byte[] LabeledExtractRaw(HashAlgorithmName hash, ReadOnlySpan<byte> salt, byte[] suiteId, string label, ReadOnlySpan<byte> ikm)
        {
            byte[] labelBytes = System.Text.Encoding.ASCII.GetBytes(label);
            byte[] labeledIkm = new byte[HpkeV1Prefix.Length + suiteId.Length + labelBytes.Length + ikm.Length];
            int offset = 0;
            HpkeV1Prefix.CopyTo(labeledIkm, offset); offset += HpkeV1Prefix.Length;
            suiteId.CopyTo(labeledIkm, offset); offset += suiteId.Length;
            labelBytes.CopyTo(labeledIkm, offset); offset += labelBytes.Length;
            ikm.CopyTo(labeledIkm.AsSpan(offset));

            return HKDF.Extract(hash, labeledIkm, salt.Length == 0 ? ReadOnlySpan<byte>.Empty : salt);
        }

        public static void ExpandWithLabel(HpkeKdf kdf, byte[] prk, string label, ReadOnlySpan<byte> info, Span<byte> destination)
        {
            HashAlgorithmName hash = GetKdfHash(kdf);
            byte[] suiteId = BuildHpkeSuiteId(kdf, HpkeAead.AES_128_GCM);
            LabeledExpandRaw(hash, prk, suiteId, label, info, destination);
        }

        private static void LabeledExpandRaw(HashAlgorithmName hash, byte[] prk, byte[] suiteId, string label, ReadOnlySpan<byte> info, Span<byte> destination)
        {
            byte[] labelBytes = System.Text.Encoding.ASCII.GetBytes(label);
            ushort len = (ushort)destination.Length;

            byte[] labeledInfo = new byte[2 + HpkeV1Prefix.Length + suiteId.Length + labelBytes.Length + info.Length];
            int offset = 0;
            labeledInfo[offset++] = (byte)(len >> 8);
            labeledInfo[offset++] = (byte)(len & 0xFF);
            HpkeV1Prefix.CopyTo(labeledInfo, offset); offset += HpkeV1Prefix.Length;
            suiteId.CopyTo(labeledInfo, offset); offset += suiteId.Length;
            labelBytes.CopyTo(labeledInfo, offset); offset += labelBytes.Length;
            info.CopyTo(labeledInfo.AsSpan(offset));

            byte[] expanded = HKDF.Expand(hash, prk, destination.Length, labeledInfo);
            expanded.CopyTo(destination);
            CryptographicOperations.ZeroMemory(expanded);
        }

        private static byte[] BuildHpkeSuiteId(HpkeKdf kdf, HpkeAead aead)
        {
            byte[] id = new byte[4 + 2 + 2];
            id[0] = (byte)'H'; id[1] = (byte)'P'; id[2] = (byte)'K'; id[3] = (byte)'E';
            ushort k = (ushort)kdf;
            ushort a = (ushort)aead;
            id[4] = (byte)(k >> 8); id[5] = (byte)(k & 0xFF);
            id[6] = (byte)(a >> 8); id[7] = (byte)(a & 0xFF);
            return id;
        }

        public static HpkeSender CreateSenderContext(
            HpkeSuite suite,
            byte[] sharedSecret,
            ReadOnlySpan<byte> info,
            byte mode,
            ReadOnlySpan<byte> psk,
            ReadOnlySpan<byte> pskId)
        {
            DeriveKeySchedule(suite, sharedSecret, info, mode, psk, pskId, out byte[] key, out byte[] baseNonce, out byte[] exporterSecret);
            CryptographicOperations.ZeroMemory(sharedSecret);
            return HpkeSender.CreateInternal(suite, Array.Empty<byte>(), key, baseNonce, exporterSecret);
        }

        public static HpkeRecipient CreateRecipientContext(
            HpkeSuite suite,
            byte[] sharedSecret,
            ReadOnlySpan<byte> info,
            byte mode,
            ReadOnlySpan<byte> psk,
            ReadOnlySpan<byte> pskId)
        {
            DeriveKeySchedule(suite, sharedSecret, info, mode, psk, pskId, out byte[] key, out byte[] baseNonce, out byte[] exporterSecret);
            CryptographicOperations.ZeroMemory(sharedSecret);
            return HpkeRecipient.CreateInternal(suite, key, baseNonce, exporterSecret);
        }

        private static void DeriveKeySchedule(
            HpkeSuite suite,
            byte[] sharedSecret,
            ReadOnlySpan<byte> info,
            byte mode,
            ReadOnlySpan<byte> psk,
            ReadOnlySpan<byte> pskId,
            out byte[] key,
            out byte[] baseNonce,
            out byte[] exporterSecret)
        {
            HashAlgorithmName hash = GetKdfHash(suite.KdfAlgorithm);
            byte[] suiteId = BuildHpkeSuiteId(suite.KdfAlgorithm, suite.AeadAlgorithm);

            byte[] pskIdHash = LabeledExtractRaw(hash, ReadOnlySpan<byte>.Empty, suiteId, "psk_id_hash", pskId);
            byte[] infoHash = LabeledExtractRaw(hash, ReadOnlySpan<byte>.Empty, suiteId, "info_hash", info);

            byte[] ksContext = new byte[1 + pskIdHash.Length + infoHash.Length];
            ksContext[0] = mode;
            pskIdHash.CopyTo(ksContext, 1);
            infoHash.CopyTo(ksContext, 1 + pskIdHash.Length);

            byte[] secret = LabeledExtractRaw(hash, psk, suiteId, "secret", sharedSecret);

            int keyLen = suite.AeadAlgorithm == HpkeAead.AES_128_GCM ? 16 : 32;
            key = new byte[keyLen];
            LabeledExpandRaw(hash, secret, suiteId, "key", ksContext, key);

            baseNonce = new byte[12];
            LabeledExpandRaw(hash, secret, suiteId, "base_nonce", ksContext, baseNonce);

            int nh = hash.Name == "SHA256" ? 32 : hash.Name == "SHA384" ? 48 : 64;
            exporterSecret = new byte[nh];
            LabeledExpandRaw(hash, secret, suiteId, "exp", ksContext, exporterSecret);

            CryptographicOperations.ZeroMemory(secret);
        }

        public static void AeadSeal(
            HpkeAead aead,
            byte[] key,
            byte[] baseNonce,
            ulong seq,
            ReadOnlySpan<byte> aad,
            ReadOnlySpan<byte> plaintext,
            Span<byte> ciphertextWithTag)
        {
            Span<byte> nonce = stackalloc byte[12];
            ComputeNonce(baseNonce, seq, nonce);

            int tagSize = 16;
            Span<byte> ct = ciphertextWithTag.Slice(0, plaintext.Length);
            Span<byte> tag = ciphertextWithTag.Slice(plaintext.Length, tagSize);

            if (aead == HpkeAead.AES_128_GCM || aead == HpkeAead.AES_256_GCM)
            {
                using var aes = new AesGcm(key, tagSize);
                aes.Encrypt(nonce, plaintext, ct, tag, aad);
            }
            else if (aead == HpkeAead.ChaCha20Poly1305)
            {
                using var chacha = new ChaCha20Poly1305(key);
                chacha.Encrypt(nonce, plaintext, ct, tag, aad);
            }
            else
            {
                throw new PlatformNotSupportedException($"AEAD algorithm {aead} is not supported.");
            }
        }

        public static void AeadOpen(
            HpkeAead aead,
            byte[] key,
            byte[] baseNonce,
            ulong seq,
            ReadOnlySpan<byte> aad,
            ReadOnlySpan<byte> ciphertextWithTag,
            Span<byte> plaintext)
        {
            Span<byte> nonce = stackalloc byte[12];
            ComputeNonce(baseNonce, seq, nonce);

            int tagSize = 16;
            ReadOnlySpan<byte> ct = ciphertextWithTag.Slice(0, ciphertextWithTag.Length - tagSize);
            ReadOnlySpan<byte> tag = ciphertextWithTag.Slice(ciphertextWithTag.Length - tagSize, tagSize);

            if (aead == HpkeAead.AES_128_GCM || aead == HpkeAead.AES_256_GCM)
            {
                using var aes = new AesGcm(key, tagSize);
                aes.Decrypt(nonce, ct, tag, plaintext, aad);
            }
            else if (aead == HpkeAead.ChaCha20Poly1305)
            {
                using var chacha = new ChaCha20Poly1305(key);
                chacha.Decrypt(nonce, ct, tag, plaintext, aad);
            }
            else
            {
                throw new PlatformNotSupportedException($"AEAD algorithm {aead} is not supported.");
            }
        }

        private static void ComputeNonce(byte[] baseNonce, ulong seq, Span<byte> nonce)
        {
            baseNonce.AsSpan().CopyTo(nonce);
            for (int i = 0; i < 8; i++)
            {
                nonce[12 - 1 - i] ^= (byte)(seq >> (i * 8));
            }
        }
    }
}
