#nullable enable

using System.Diagnostics.CodeAnalysis;
using Microsoft.Win32.SafeHandles;

namespace System.Security.Cryptography
{
    public partial class X25519DiffieHellman
    {
        public const int PrivateKeySizeInBytes = 32;
        public const int PublicKeySizeInBytes = 32;
        public const int SecretAgreementSizeInBytes = 32;

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten)
        {
            byte[] encrypted = ExportEncryptedPkcs8PrivateKey(passwordBytes, pbeParameters);
            return Pkcs8PbeCodec.TryCopyTo(encrypted, destination, out bytesWritten);
        }

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten)
        {
            byte[] encrypted = ExportEncryptedPkcs8PrivateKey(password, pbeParameters);
            return Pkcs8PbeCodec.TryCopyTo(encrypted, destination, out bytesWritten);
        }

        public bool TryExportEncryptedPkcs8PrivateKey(string password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten)
        {
            ArgumentNullException.ThrowIfNull(password);
            return TryExportEncryptedPkcs8PrivateKey(password.AsSpan(), pbeParameters, destination, out bytesWritten);
        }

        public override bool TryExportPkcs8PrivateKey(Span<byte> destination, out int bytesWritten)
        {
            byte[] pkcs8 = ExportPkcs8PrivateKey();
            try
            {
                return Pkcs8PbeCodec.TryCopyTo(pkcs8, destination, out bytesWritten);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public override bool TryExportSubjectPublicKeyInfo(Span<byte> destination, out int bytesWritten)
        {
            byte[] spki = ExportSubjectPublicKeyInfo();
            return Pkcs8PbeCodec.TryCopyTo(spki, destination, out bytesWritten);
        }

        public virtual byte[] DeriveRawSecretAgreement(X25519DiffieHellman otherParty)
        {
            ArgumentNullException.ThrowIfNull(otherParty);
            byte[] shared = new byte[SecretAgreementSizeInBytes];
            DeriveRawSecretAgreement(otherParty, shared);
            return shared;
        }

        public virtual byte[] DeriveRawSecretAgreement(byte[] publicKey)
        {
            ArgumentNullException.ThrowIfNull(publicKey);
            byte[] shared = new byte[SecretAgreementSizeInBytes];
            DeriveRawSecretAgreement((ReadOnlySpan<byte>)publicKey, shared);
            return shared;
        }

        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters)
        {
            ArgumentNullException.ThrowIfNull(pbeParameters);
            byte[] pkcs8 = ExportPkcs8PrivateKey();
            try
            {
                return Pkcs8PbeCodec.EncryptPrivateKeyInfo(pkcs8, passwordBytes, pbeParameters);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters)
        {
            ArgumentNullException.ThrowIfNull(pbeParameters);
            byte[] pkcs8 = ExportPkcs8PrivateKey();
            try
            {
                return Pkcs8PbeCodec.EncryptPrivateKeyInfo(pkcs8, password, pbeParameters);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public byte[] ExportEncryptedPkcs8PrivateKey(string password, PbeParameters pbeParameters)
        {
            ArgumentNullException.ThrowIfNull(password);
            return ExportEncryptedPkcs8PrivateKey(password.AsSpan(), pbeParameters);
        }

        public override byte[] ExportPkcs8PrivateKey()
        {
            byte[] priv = ExportRawPrivateKey();
            byte[] curvePrivateKey = Asn1Helper.EncodeOctetString(priv);
            try
            {
                // RFC 8410 Section 7: OID 1.3.101.110, parameters ABSENT, privateKey = DER(OCTET STRING(32 bytes))
                return Pkcs8PbeCodec.EncodePrivateKeyInfo(OidX25519, null, curvePrivateKey);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(priv);
                CryptographicOperations.ZeroMemory(curvePrivateKey);
            }
        }

        public virtual byte[] ExportPrivateKey() => ExportRawPrivateKey();

        public virtual byte[] ExportPublicKey() => ExportRawPublicKey();

        public override byte[] ExportSubjectPublicKeyInfo()
        {
            byte[] pub = ExportRawPublicKey();
            return Pkcs8PbeCodec.EncodeSubjectPublicKeyInfo(OidX25519, null, pub);
        }

        public static X25519DiffieHellman GenerateKey() => ManagedX25519DiffieHellman.CreateGenerated();

        public static X25519DiffieHellman ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, ReadOnlySpan<byte> source)
        {
            ManagedX25519DiffieHellman key = new();
            try
            {
                key.ImportEncryptedPkcs8PrivateKey(passwordBytes, source, out int bytesRead);
                if (bytesRead != source.Length)
                {
                    throw new CryptographicException("ASN1 trailing data in EncryptedPrivateKeyInfo.");
                }

                return key;
            }
            catch
            {
                key.Dispose();
                throw;
            }
        }

        public static X25519DiffieHellman ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source)
        {
            ManagedX25519DiffieHellman key = new();
            try
            {
                key.ImportEncryptedPkcs8PrivateKey(password, source, out int bytesRead);
                if (bytesRead != source.Length)
                {
                    throw new CryptographicException("ASN1 trailing data in EncryptedPrivateKeyInfo.");
                }

                return key;
            }
            catch
            {
                key.Dispose();
                throw;
            }
        }

        public static X25519DiffieHellman ImportEncryptedPkcs8PrivateKey(string password, byte[] source)
        {
            ArgumentNullException.ThrowIfNull(password);
            ArgumentNullException.ThrowIfNull(source);
            return ImportEncryptedPkcs8PrivateKey(password.AsSpan(), (ReadOnlySpan<byte>)source);
        }

        public static new X25519DiffieHellman ImportFromEncryptedPem(ReadOnlySpan<char> input, ReadOnlySpan<byte> passwordBytes)
        {
            PemFields fields = PemEncoding.Find(input);
            if (!input[fields.Label].SequenceEqual("ENCRYPTED PRIVATE KEY".AsSpan()))
            {
                throw new CryptographicException("Expected ENCRYPTED PRIVATE KEY PEM label.");
            }

            byte[] der = Convert.FromBase64String(input[fields.Base64Data].ToString());
            return ImportEncryptedPkcs8PrivateKey(passwordBytes, der);
        }

        public static new X25519DiffieHellman ImportFromEncryptedPem(ReadOnlySpan<char> input, ReadOnlySpan<char> password)
        {
            PemFields fields = PemEncoding.Find(input);
            if (!input[fields.Label].SequenceEqual("ENCRYPTED PRIVATE KEY".AsSpan()))
            {
                throw new CryptographicException("Expected ENCRYPTED PRIVATE KEY PEM label.");
            }

            byte[] der = Convert.FromBase64String(input[fields.Base64Data].ToString());
            return ImportEncryptedPkcs8PrivateKey(password, der);
        }

        public static X25519DiffieHellman ImportFromEncryptedPem(string input, byte[] passwordBytes)
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(passwordBytes);
            return ImportFromEncryptedPem(input.AsSpan(), (ReadOnlySpan<byte>)passwordBytes);
        }

        public static X25519DiffieHellman ImportFromEncryptedPem(string input, string password)
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(password);
            return ImportFromEncryptedPem(input.AsSpan(), password.AsSpan());
        }

        public static new X25519DiffieHellman ImportFromPem(ReadOnlySpan<char> input)
        {
            PemFields fields = PemEncoding.Find(input);
            ReadOnlySpan<char> label = input[fields.Label];
            byte[] der = Convert.FromBase64String(input[fields.Base64Data].ToString());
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

                throw new CryptographicException("Unsupported PEM label for X25519 key.");
            }
            finally
            {
                CryptographicOperations.ZeroMemory(der);
            }
        }

        public static X25519DiffieHellman ImportFromPem(string input)
        {
            ArgumentNullException.ThrowIfNull(input);
            return ImportFromPem(input.AsSpan());
        }

        public static X25519DiffieHellman ImportPkcs8PrivateKey(ReadOnlySpan<byte> source)
        {
            ManagedX25519DiffieHellman key = new();
            try
            {
                key.ImportPkcs8PrivateKey(source, out int bytesRead);
                if (bytesRead != source.Length)
                {
                    throw new CryptographicException("ASN1 trailing data in PKCS#8 PrivateKeyInfo.");
                }

                return key;
            }
            catch
            {
                key.Dispose();
                throw;
            }
        }

        public static X25519DiffieHellman ImportPkcs8PrivateKey(byte[] source)
        {
            ArgumentNullException.ThrowIfNull(source);
            return ImportPkcs8PrivateKey((ReadOnlySpan<byte>)source);
        }

        public static X25519DiffieHellman ImportPrivateKey(ReadOnlySpan<byte> source)
        {
            ManagedX25519DiffieHellman key = new();
            try
            {
                key.ImportRawPrivateKey(source);
                return key;
            }
            catch
            {
                key.Dispose();
                throw;
            }
        }

        public static X25519DiffieHellman ImportPrivateKey(byte[] source)
        {
            ArgumentNullException.ThrowIfNull(source);
            return ImportPrivateKey((ReadOnlySpan<byte>)source);
        }

        public static X25519DiffieHellman ImportPublicKey(ReadOnlySpan<byte> source)
        {
            ManagedX25519DiffieHellman key = new();
            try
            {
                key.ImportRawPublicKey(source);
                return key;
            }
            catch
            {
                key.Dispose();
                throw;
            }
        }

        public static X25519DiffieHellman ImportPublicKey(byte[] source)
        {
            ArgumentNullException.ThrowIfNull(source);
            return ImportPublicKey((ReadOnlySpan<byte>)source);
        }

        public static X25519DiffieHellman ImportSubjectPublicKeyInfo(ReadOnlySpan<byte> source)
        {
            ManagedX25519DiffieHellman key = new();
            try
            {
                key.ImportSubjectPublicKeyInfo(source, out int bytesRead);
                if (bytesRead != source.Length)
                {
                    throw new CryptographicException("ASN1 trailing data in SubjectPublicKeyInfo.");
                }

                return key;
            }
            catch
            {
                key.Dispose();
                throw;
            }
        }

        public static X25519DiffieHellman ImportSubjectPublicKeyInfo(byte[] source)
        {
            ArgumentNullException.ThrowIfNull(source);
            return ImportSubjectPublicKeyInfo((ReadOnlySpan<byte>)source);
        }

        public override string ExportEncryptedPkcs8PrivateKeyPem(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters)
            => PemEncoding.WriteString("ENCRYPTED PRIVATE KEY", ExportEncryptedPkcs8PrivateKey(passwordBytes, pbeParameters));

        public override string ExportEncryptedPkcs8PrivateKeyPem(ReadOnlySpan<char> password, PbeParameters pbeParameters)
            => PemEncoding.WriteString("ENCRYPTED PRIVATE KEY", ExportEncryptedPkcs8PrivateKey(password, pbeParameters));

        public string ExportEncryptedPkcs8PrivateKeyPem(string password, PbeParameters pbeParameters)
        {
            ArgumentNullException.ThrowIfNull(password);
            return ExportEncryptedPkcs8PrivateKeyPem(password.AsSpan(), pbeParameters);
        }

        public override string ExportPkcs8PrivateKeyPem()
        {
            byte[] pkcs8 = ExportPkcs8PrivateKey();
            try
            {
                return PemEncoding.WriteString("PRIVATE KEY", pkcs8);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public override string ExportSubjectPublicKeyInfoPem()
            => PemEncoding.WriteString("PUBLIC KEY", ExportSubjectPublicKeyInfo());

        public virtual void DeriveRawSecretAgreement(ReadOnlySpan<byte> publicKey, Span<byte> destination)
        {
            ThrowIfDisposed();
            if (_privateKey is null)
            {
                throw new CryptographicException("No private key is loaded.");
            }

            if (publicKey.Length != PublicKeySizeInBytes)
            {
                throw new CryptographicException($"X25519 public key must be {PublicKeySizeInBytes} bytes.");
            }

            if (destination.Length != SecretAgreementSizeInBytes)
            {
                throw new ArgumentException($"Destination buffer must be {SecretAgreementSizeInBytes} bytes.", nameof(destination));
            }

            if (!X25519Math.ScalarMult(_privateKey, publicKey, destination))
            {
                CryptographicOperations.ZeroMemory(destination);
                throw new CryptographicException("The computed X25519 shared secret is all zeros (low-order public key).");
            }
        }

        public virtual void DeriveRawSecretAgreement(X25519DiffieHellman otherParty, Span<byte> destination)
        {
            ArgumentNullException.ThrowIfNull(otherParty);
            Span<byte> peerPublicKey = stackalloc byte[PublicKeySizeInBytes];
            otherParty.ExportPublicKey(peerPublicKey);
            DeriveRawSecretAgreement(peerPublicKey, destination);
        }

        public new void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        public virtual void ExportPrivateKey(Span<byte> destination)
        {
            ThrowIfDisposed();
            if (_privateKey is null)
            {
                throw new CryptographicException("No private key is loaded.");
            }

            if (destination.Length != PrivateKeySizeInBytes)
            {
                throw new ArgumentException($"Destination buffer must be {PrivateKeySizeInBytes} bytes.", nameof(destination));
            }

            _privateKey.CopyTo(destination);
        }

        public virtual void ExportPublicKey(Span<byte> destination)
        {
            ThrowIfDisposed();
            if (_publicKey is null)
            {
                throw new CryptographicException("No public key is loaded.");
            }

            if (destination.Length != PublicKeySizeInBytes)
            {
                throw new ArgumentException($"Destination buffer must be {PublicKeySizeInBytes} bytes.", nameof(destination));
            }

            _publicKey.CopyTo(destination);
        }
    }

    public partial class SlhDsa
    {
        public bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten)
        {
            byte[] encrypted = ExportEncryptedPkcs8PrivateKey(passwordBytes, pbeParameters);
            return Pkcs8PbeCodec.TryCopyTo(encrypted, destination, out bytesWritten);
        }

        public bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten)
        {
            byte[] encrypted = ExportEncryptedPkcs8PrivateKey(password, pbeParameters);
            return Pkcs8PbeCodec.TryCopyTo(encrypted, destination, out bytesWritten);
        }

        public bool TryExportEncryptedPkcs8PrivateKey(string password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten)
        {
            ArgumentNullException.ThrowIfNull(password);
            return TryExportEncryptedPkcs8PrivateKey(password.AsSpan(), pbeParameters, destination, out bytesWritten);
        }

        public bool TryExportPkcs8PrivateKey(Span<byte> destination, out int bytesWritten)
        {
            byte[] pkcs8 = ExportPkcs8PrivateKey();
            try
            {
                return Pkcs8PbeCodec.TryCopyTo(pkcs8, destination, out bytesWritten);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public bool TryExportSubjectPublicKeyInfo(Span<byte> destination, out int bytesWritten)
        {
            byte[] spki = ExportSubjectPublicKeyInfo();
            return Pkcs8PbeCodec.TryCopyTo(spki, destination, out bytesWritten);
        }

        public bool VerifyData(byte[] data, byte[] signature, byte[] context)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(signature);
            ReadOnlySpan<byte> ctx = context is null ? ReadOnlySpan<byte>.Empty : (ReadOnlySpan<byte>)context;
            return VerifyData((ReadOnlySpan<byte>)data, (ReadOnlySpan<byte>)signature, ctx);
        }

        public bool VerifyPreHash(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature, string hashAlgorithmOid, ReadOnlySpan<byte> context)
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

            return VerifyPreHashCore(data, context, signature, hashAlgorithmOid);
        }

        public bool VerifyPreHash(byte[] data, byte[] signature, string hashAlgorithmOid, byte[] context)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(signature);
            ArgumentException.ThrowIfNullOrEmpty(hashAlgorithmOid);
            ReadOnlySpan<byte> ctx = context is null ? ReadOnlySpan<byte>.Empty : (ReadOnlySpan<byte>)context;
            return VerifyPreHash((ReadOnlySpan<byte>)data, (ReadOnlySpan<byte>)signature, hashAlgorithmOid, ctx);
        }

        public byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters)
        {
            ArgumentNullException.ThrowIfNull(pbeParameters);
            byte[] pkcs8 = ExportPkcs8PrivateKey();
            try
            {
                return Pkcs8PbeCodec.EncryptPrivateKeyInfo(pkcs8, passwordBytes, pbeParameters);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters)
        {
            ArgumentNullException.ThrowIfNull(pbeParameters);
            byte[] pkcs8 = ExportPkcs8PrivateKey();
            try
            {
                return Pkcs8PbeCodec.EncryptPrivateKeyInfo(pkcs8, password, pbeParameters);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public byte[] ExportEncryptedPkcs8PrivateKey(string password, PbeParameters pbeParameters)
        {
            ArgumentNullException.ThrowIfNull(password);
            return ExportEncryptedPkcs8PrivateKey(password.AsSpan(), pbeParameters);
        }

        public byte[] ExportPkcs8PrivateKey()
        {
            byte[] priv = ExportSlhDsaPrivateKey();
            try
            {
                string oid = SlhDsaCore.GetOid(_algorithm);
                return Pkcs8PbeCodec.EncodePrivateKeyInfo(oid, null, priv);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(priv);
            }
        }

        public byte[] ExportSubjectPublicKeyInfo()
        {
            byte[] pub = ExportSlhDsaPublicKey();
            string oid = SlhDsaCore.GetOid(_algorithm);
            return Pkcs8PbeCodec.EncodeSubjectPublicKeyInfo(oid, null, pub);
        }

        public byte[] SignData(byte[] data, byte[] context)
        {
            ArgumentNullException.ThrowIfNull(data);
            ReadOnlySpan<byte> ctx = context is null ? ReadOnlySpan<byte>.Empty : (ReadOnlySpan<byte>)context;
            return SignData((ReadOnlySpan<byte>)data, ctx);
        }

        public byte[] SignPreHash(byte[] data, string hashAlgorithmOid, byte[] context)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentException.ThrowIfNullOrEmpty(hashAlgorithmOid);
            ReadOnlySpan<byte> ctx = context is null ? ReadOnlySpan<byte>.Empty : (ReadOnlySpan<byte>)context;
            return SignPreHash((ReadOnlySpan<byte>)data, ctx, hashAlgorithmOid);
        }

        public static SlhDsa ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, ReadOnlySpan<byte> source)
        {
            byte[] pkcs8 = Pkcs8PbeCodec.DecryptPrivateKeyInfo(source, passwordBytes, out int bytesRead);
            try
            {
                if (bytesRead != source.Length)
                {
                    throw new CryptographicException("ASN1 trailing data in EncryptedPrivateKeyInfo.");
                }

                return ImportPkcs8PrivateKey(pkcs8);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public static SlhDsa ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source)
        {
            byte[] pkcs8 = Pkcs8PbeCodec.DecryptPrivateKeyInfo(source, password, out int bytesRead);
            try
            {
                if (bytesRead != source.Length)
                {
                    throw new CryptographicException("ASN1 trailing data in EncryptedPrivateKeyInfo.");
                }

                return ImportPkcs8PrivateKey(pkcs8);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public static SlhDsa ImportEncryptedPkcs8PrivateKey(string password, byte[] source)
        {
            ArgumentNullException.ThrowIfNull(password);
            ArgumentNullException.ThrowIfNull(source);
            return ImportEncryptedPkcs8PrivateKey(password.AsSpan(), (ReadOnlySpan<byte>)source);
        }

        public static SlhDsa ImportFromEncryptedPem(ReadOnlySpan<char> input, ReadOnlySpan<byte> passwordBytes)
        {
            PemFields fields = PemEncoding.Find(input);
            if (!input[fields.Label].SequenceEqual("ENCRYPTED PRIVATE KEY".AsSpan()))
            {
                throw new CryptographicException("Expected ENCRYPTED PRIVATE KEY PEM label.");
            }

            byte[] der = Convert.FromBase64String(input[fields.Base64Data].ToString());
            return ImportEncryptedPkcs8PrivateKey(passwordBytes, der);
        }

        public static SlhDsa ImportFromEncryptedPem(ReadOnlySpan<char> input, ReadOnlySpan<char> password)
        {
            PemFields fields = PemEncoding.Find(input);
            if (!input[fields.Label].SequenceEqual("ENCRYPTED PRIVATE KEY".AsSpan()))
            {
                throw new CryptographicException("Expected ENCRYPTED PRIVATE KEY PEM label.");
            }

            byte[] der = Convert.FromBase64String(input[fields.Base64Data].ToString());
            return ImportEncryptedPkcs8PrivateKey(password, der);
        }

        public static SlhDsa ImportFromEncryptedPem(string input, byte[] passwordBytes)
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(passwordBytes);
            return ImportFromEncryptedPem(input.AsSpan(), (ReadOnlySpan<byte>)passwordBytes);
        }

        public static SlhDsa ImportFromEncryptedPem(string input, string password)
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(password);
            return ImportFromEncryptedPem(input.AsSpan(), password.AsSpan());
        }

        public static SlhDsa ImportFromPem(string input)
        {
            ArgumentNullException.ThrowIfNull(input);
            return ImportFromPem(input.AsSpan());
        }

        public static SlhDsa ImportPkcs8PrivateKey(byte[] source)
        {
            ArgumentNullException.ThrowIfNull(source);
            return ImportPkcs8PrivateKey((ReadOnlySpan<byte>)source);
        }

        public static SlhDsa ImportSlhDsaPrivateKey(SlhDsaAlgorithm algorithm, byte[] source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            ArgumentNullException.ThrowIfNull(source);
            return ImportSlhDsaPrivateKey(algorithm, (ReadOnlySpan<byte>)source);
        }

        public static SlhDsa ImportSlhDsaPublicKey(SlhDsaAlgorithm algorithm, byte[] source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            ArgumentNullException.ThrowIfNull(source);
            return ImportSlhDsaPublicKey(algorithm, (ReadOnlySpan<byte>)source);
        }

        public static SlhDsa ImportSubjectPublicKeyInfo(byte[] source)
        {
            ArgumentNullException.ThrowIfNull(source);
            return ImportSubjectPublicKeyInfo((ReadOnlySpan<byte>)source);
        }

        public string ExportEncryptedPkcs8PrivateKeyPem(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters)
            => PemEncoding.WriteString("ENCRYPTED PRIVATE KEY", ExportEncryptedPkcs8PrivateKey(passwordBytes, pbeParameters));

        public string ExportEncryptedPkcs8PrivateKeyPem(ReadOnlySpan<char> password, PbeParameters pbeParameters)
            => PemEncoding.WriteString("ENCRYPTED PRIVATE KEY", ExportEncryptedPkcs8PrivateKey(password, pbeParameters));

        public string ExportEncryptedPkcs8PrivateKeyPem(string password, PbeParameters pbeParameters)
        {
            ArgumentNullException.ThrowIfNull(password);
            return ExportEncryptedPkcs8PrivateKeyPem(password.AsSpan(), pbeParameters);
        }

        public string ExportPkcs8PrivateKeyPem()
        {
            byte[] pkcs8 = ExportPkcs8PrivateKey();
            try
            {
                return PemEncoding.WriteString("PRIVATE KEY", pkcs8);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public string ExportSubjectPublicKeyInfoPem()
            => PemEncoding.WriteString("PUBLIC KEY", ExportSubjectPublicKeyInfo());

        public void ExportSlhDsaPrivateKey(Span<byte> destination)
        {
            ThrowIfDisposed();
            if (_privateKey is null)
            {
                throw new CryptographicException("No private key is loaded.");
            }

            if (destination.Length != _algorithm.PrivateKeySizeInBytes)
            {
                throw new ArgumentException($"Destination buffer must be {_algorithm.PrivateKeySizeInBytes} bytes.", nameof(destination));
            }

            _privateKey.CopyTo(destination);
        }

        public void ExportSlhDsaPublicKey(Span<byte> destination)
        {
            ThrowIfDisposed();
            if (_publicKey is null)
            {
                throw new CryptographicException("No public key is loaded.");
            }

            if (destination.Length != _algorithm.PublicKeySizeInBytes)
            {
                throw new ArgumentException($"Destination buffer must be {_algorithm.PublicKeySizeInBytes} bytes.", nameof(destination));
            }

            _publicKey.CopyTo(destination);
        }

        public void SignData(ReadOnlySpan<byte> data, Span<byte> destination, ReadOnlySpan<byte> context)
        {
            ThrowIfDisposed();
            if (destination.Length != _algorithm.SignatureSizeInBytes)
            {
                throw new ArgumentException($"Destination buffer must be {_algorithm.SignatureSizeInBytes} bytes.", nameof(destination));
            }

            SignDataCore(data, context, destination);
        }

        public void SignPreHash(ReadOnlySpan<byte> data, Span<byte> destination, string hashAlgorithmOid, ReadOnlySpan<byte> context)
        {
            ThrowIfDisposed();
            ArgumentException.ThrowIfNullOrEmpty(hashAlgorithmOid);
            if (destination.Length != _algorithm.SignatureSizeInBytes)
            {
                throw new ArgumentException($"Destination buffer must be {_algorithm.SignatureSizeInBytes} bytes.", nameof(destination));
            }

            SignPreHashCore(data, context, hashAlgorithmOid, destination);
        }
    }

    public partial class SlhDsaCng
    {
        private CngKey? _cngKey;

        public SlhDsaCng(CngKey key)
            : this(SlhDsaAlgorithm.SlhDsaSha2_128s)
        {
            ArgumentNullException.ThrowIfNull(key);
            _cngKey = key;
        }

        public CngKey GetKey()
            => _cngKey ??= CngKey.Create(new CngAlgorithm(Algorithm.Name));
    }

    public partial class SlhDsaOpenSsl
    {
        public SlhDsaOpenSsl(SafeEvpPKeyHandle pkeyHandle)
            : base(SlhDsaAlgorithm.SlhDsaSha2_128s)
            => throw new PlatformNotSupportedException();

        public SafeEvpPKeyHandle DuplicateKeyHandle()
            => throw new PlatformNotSupportedException();
    }
}
