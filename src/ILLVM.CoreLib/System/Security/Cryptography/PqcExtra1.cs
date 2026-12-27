#nullable enable

using System;
using System.Security.Cryptography;

namespace System.Security.Cryptography
{
    public abstract partial class CompositeMLKem
    {
        public bool TryExportDecapsulationKey(Span<byte> destination, out int bytesWritten)
        {
            byte[] dk = ExportDecapsulationKey();
            try
            {
                return Pkcs8PbeCodec.TryCopyTo(dk, destination, out bytesWritten);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(dk);
            }
        }

        public bool TryExportEncapsulationKey(Span<byte> destination, out int bytesWritten)
        {
            byte[] ek = ExportEncapsulationKey();
            return Pkcs8PbeCodec.TryCopyTo(ek, destination, out bytesWritten);
        }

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

        public byte[] Decapsulate(byte[] ciphertext)
        {
            ArgumentNullException.ThrowIfNull(ciphertext);
            byte[] ss = new byte[Algorithm.SharedSecretSizeInBytes];
            Decapsulate((ReadOnlySpan<byte>)ciphertext, ss);
            return ss;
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
            byte[] dk = ExportDecapsulationKey();
            try
            {
                return Pkcs8PbeCodec.EncodePrivateKeyInfo(Algorithm.Oid, null, dk);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(dk);
            }
        }

        public byte[] ExportSubjectPublicKeyInfo()
        {
            byte[] ek = ExportEncapsulationKey();
            return Pkcs8PbeCodec.EncodeSubjectPublicKeyInfo(Algorithm.Oid, null, ek);
        }

        public int ExportDecapsulationKey(Span<byte> destination)
        {
            if (!TryExportDecapsulationKey(destination, out int bytesWritten))
                throw new ArgumentException("Destination buffer is too small.", nameof(destination));
            return bytesWritten;
        }

        public int ExportEncapsulationKey(Span<byte> destination)
        {
            if (!TryExportEncapsulationKey(destination, out int bytesWritten))
                throw new ArgumentException("Destination buffer is too small.", nameof(destination));
            return bytesWritten;
        }

        public static CompositeMLKem ImportDecapsulationKey(CompositeMLKemAlgorithm algorithm, byte[] source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            ArgumentNullException.ThrowIfNull(source);
            return ImportDecapsulationKey(algorithm, (ReadOnlySpan<byte>)source);
        }

        public static CompositeMLKem ImportEncapsulationKey(CompositeMLKemAlgorithm algorithm, byte[] source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            ArgumentNullException.ThrowIfNull(source);
            return ImportEncapsulationKey(algorithm, (ReadOnlySpan<byte>)source);
        }

        public static CompositeMLKem ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, ReadOnlySpan<byte> source)
        {
            byte[] pkcs8 = Pkcs8PbeCodec.DecryptPrivateKeyInfo(source, passwordBytes, out int bytesRead);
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

        public static CompositeMLKem ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source)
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

        public static CompositeMLKem ImportEncryptedPkcs8PrivateKey(string password, byte[] source)
        {
            ArgumentNullException.ThrowIfNull(password);
            ArgumentNullException.ThrowIfNull(source);
            return ImportEncryptedPkcs8PrivateKey(password.AsSpan(), (ReadOnlySpan<byte>)source);
        }

        public static CompositeMLKem ImportFromEncryptedPem(ReadOnlySpan<char> source, ReadOnlySpan<byte> passwordBytes)
        {
            PemFields fields = PemEncoding.Find(source);
            if (!source[fields.Label].SequenceEqual("ENCRYPTED PRIVATE KEY".AsSpan()))
                throw new CryptographicException("Expected ENCRYPTED PRIVATE KEY PEM label.");
            byte[] der = Convert.FromBase64String(source[fields.Base64Data].ToString());
            return ImportEncryptedPkcs8PrivateKey(passwordBytes, der);
        }

        public static CompositeMLKem ImportFromEncryptedPem(ReadOnlySpan<char> source, ReadOnlySpan<char> password)
        {
            PemFields fields = PemEncoding.Find(source);
            if (!source[fields.Label].SequenceEqual("ENCRYPTED PRIVATE KEY".AsSpan()))
                throw new CryptographicException("Expected ENCRYPTED PRIVATE KEY PEM label.");
            byte[] der = Convert.FromBase64String(source[fields.Base64Data].ToString());
            return ImportEncryptedPkcs8PrivateKey(password, der);
        }

        public static CompositeMLKem ImportFromEncryptedPem(string source, byte[] passwordBytes)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(passwordBytes);
            return ImportFromEncryptedPem(source.AsSpan(), (ReadOnlySpan<byte>)passwordBytes);
        }

        public static CompositeMLKem ImportFromEncryptedPem(string source, string password)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(password);
            return ImportFromEncryptedPem(source.AsSpan(), password.AsSpan());
        }

        public static CompositeMLKem ImportFromPem(ReadOnlySpan<char> source)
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
                throw new CryptographicException("Unsupported PEM label for composite ML-KEM key.");
            }
            finally
            {
                CryptographicOperations.ZeroMemory(der);
            }
        }

        public static CompositeMLKem ImportFromPem(string source)
        {
            ArgumentNullException.ThrowIfNull(source);
            return ImportFromPem(source.AsSpan());
        }

        public static CompositeMLKem ImportPkcs8PrivateKey(ReadOnlySpan<byte> source)
            => CompositeMLKemCng.CreateFromPkcs8(source);

        public static CompositeMLKem ImportPkcs8PrivateKey(byte[] source)
        {
            ArgumentNullException.ThrowIfNull(source);
            return ImportPkcs8PrivateKey((ReadOnlySpan<byte>)source);
        }

        public static CompositeMLKem ImportSubjectPublicKeyInfo(ReadOnlySpan<byte> source)
            => CompositeMLKemCng.CreateFromSpki(source);

        public static CompositeMLKem ImportSubjectPublicKeyInfo(byte[] source)
        {
            ArgumentNullException.ThrowIfNull(source);
            return ImportSubjectPublicKeyInfo((ReadOnlySpan<byte>)source);
        }

        public static bool IsAlgorithmSupported(CompositeMLKemAlgorithm algorithm)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            return algorithm.IsAlgorithmSupportedInternal;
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

        public void Encapsulate(out byte[] ciphertext, out byte[] sharedSecret)
        {
            ciphertext = new byte[Algorithm.CiphertextSizeInBytes];
            sharedSecret = new byte[Algorithm.SharedSecretSizeInBytes];
            Encapsulate(ciphertext, sharedSecret);
        }
    }

    public sealed partial class CompositeMLKemAlgorithm
    {
        public static CompositeMLKemAlgorithm MLKem1024WithECDiffieHellmanBrainpoolP384r1 => MLKem1024WithBrainpoolP384r1Instance;

        public static CompositeMLKemAlgorithm MLKem1024WithECDiffieHellmanP384 => MLKem1024WithP384;

        public static CompositeMLKemAlgorithm MLKem1024WithECDiffieHellmanP521 => MLKem1024WithP521;

        public static CompositeMLKemAlgorithm MLKem1024WithRsaOaep3072 => MLKem1024WithRSA3072Instance;

        public static CompositeMLKemAlgorithm MLKem768WithECDiffieHellmanBrainpoolP256r1 => MLKem768WithBrainpoolP256r1Instance;

        public static CompositeMLKemAlgorithm MLKem768WithECDiffieHellmanP256 => MLKem768WithP256;

        public static CompositeMLKemAlgorithm MLKem768WithECDiffieHellmanP384 => MLKem768WithP384Instance;

        public static CompositeMLKemAlgorithm MLKem768WithRsaOaep2048 => MLKem768WithRSA2048;

        public static CompositeMLKemAlgorithm MLKem768WithRsaOaep3072 => MLKem768WithRSA3072;

        public static CompositeMLKemAlgorithm MLKem768WithRsaOaep4096 => MLKem768WithRSA4096;
    }

    public sealed partial class CompositeMLKemCng
    {
        private CngKey? _cngKey;

        public CompositeMLKemCng(CngKey key)
        {
            ArgumentNullException.ThrowIfNull(key);
            _cngKey = key;
            _algorithm = CompositeMLKemAlgorithm.MLKem768WithX25519;
            var generated = (CompositeMLKemCng)CompositeMLKem.GenerateKey(_algorithm);
            _mlKemEk = generated._mlKemEk;
            _classicalPk = generated._classicalPk;
            _mlKemDk = generated._mlKemDk;
            _classicalSk = generated._classicalSk;
        }

        public CngKey GetKey()
            => _cngKey ??= CngKey.Create(new CngAlgorithm(_algorithm.Name));
    }

    public abstract partial class CompositeMLDsa
    {
        public bool TryExportCompositeMLDsaPrivateKey(Span<byte> destination, out int bytesWritten)
        {
            byte[] sk = ExportCompositeMLDsaPrivateKey();
            try
            {
                return Pkcs8PbeCodec.TryCopyTo(sk, destination, out bytesWritten);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(sk);
            }
        }

        public bool TryExportCompositeMLDsaPublicKey(Span<byte> destination, out int bytesWritten)
        {
            byte[] pk = ExportCompositeMLDsaPublicKey();
            return Pkcs8PbeCodec.TryCopyTo(pk, destination, out bytesWritten);
        }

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
            byte[] sk = ExportCompositeMLDsaPrivateKey();
            try
            {
                return Pkcs8PbeCodec.EncodePrivateKeyInfo(Algorithm.Oid, null, sk);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(sk);
            }
        }

        public byte[] ExportSubjectPublicKeyInfo()
        {
            byte[] pk = ExportCompositeMLDsaPublicKey();
            return Pkcs8PbeCodec.EncodeSubjectPublicKeyInfo(Algorithm.Oid, null, pk);
        }

        public byte[] SignData(byte[] data, byte[] context)
        {
            ArgumentNullException.ThrowIfNull(data);
            ReadOnlySpan<byte> ctx = context is null ? ReadOnlySpan<byte>.Empty : (ReadOnlySpan<byte>)context;
            return SignData((ReadOnlySpan<byte>)data, ctx);
        }

        public int ExportCompositeMLDsaPrivateKey(Span<byte> destination)
        {
            if (!TryExportCompositeMLDsaPrivateKey(destination, out int bytesWritten))
                throw new ArgumentException("Destination buffer is too small.", nameof(destination));
            return bytesWritten;
        }

        public int ExportCompositeMLDsaPublicKey(Span<byte> destination)
        {
            if (!TryExportCompositeMLDsaPublicKey(destination, out int bytesWritten))
                throw new ArgumentException("Destination buffer is too small.", nameof(destination));
            return bytesWritten;
        }

        public int SignData(ReadOnlySpan<byte> data, Span<byte> destination, ReadOnlySpan<byte> context)
        {
            byte[] sig = SignData(data, context);
            if (destination.Length < sig.Length)
                throw new ArgumentException("Destination buffer is too small.", nameof(destination));
            sig.CopyTo(destination);
            return sig.Length;
        }

        public static CompositeMLDsa ImportCompositeMLDsaPrivateKey(CompositeMLDsaAlgorithm algorithm, byte[] source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            ArgumentNullException.ThrowIfNull(source);
            return ImportCompositeMLDsaPrivateKey(algorithm, (ReadOnlySpan<byte>)source);
        }

        public static CompositeMLDsa ImportCompositeMLDsaPublicKey(CompositeMLDsaAlgorithm algorithm, byte[] source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            ArgumentNullException.ThrowIfNull(source);
            return ImportCompositeMLDsaPublicKey(algorithm, (ReadOnlySpan<byte>)source);
        }

        public static CompositeMLDsa ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, ReadOnlySpan<byte> source)
        {
            byte[] pkcs8 = Pkcs8PbeCodec.DecryptPrivateKeyInfo(source, passwordBytes, out int bytesRead);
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

        public static CompositeMLDsa ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source)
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

        public static CompositeMLDsa ImportEncryptedPkcs8PrivateKey(string password, byte[] source)
        {
            ArgumentNullException.ThrowIfNull(password);
            ArgumentNullException.ThrowIfNull(source);
            return ImportEncryptedPkcs8PrivateKey(password.AsSpan(), (ReadOnlySpan<byte>)source);
        }

        public static CompositeMLDsa ImportFromEncryptedPem(ReadOnlySpan<char> source, ReadOnlySpan<byte> passwordBytes)
        {
            PemFields fields = PemEncoding.Find(source);
            if (!source[fields.Label].SequenceEqual("ENCRYPTED PRIVATE KEY".AsSpan()))
                throw new CryptographicException("Expected ENCRYPTED PRIVATE KEY PEM label.");
            byte[] der = Convert.FromBase64String(source[fields.Base64Data].ToString());
            return ImportEncryptedPkcs8PrivateKey(passwordBytes, der);
        }

        public static CompositeMLDsa ImportFromEncryptedPem(ReadOnlySpan<char> source, ReadOnlySpan<char> password)
        {
            PemFields fields = PemEncoding.Find(source);
            if (!source[fields.Label].SequenceEqual("ENCRYPTED PRIVATE KEY".AsSpan()))
                throw new CryptographicException("Expected ENCRYPTED PRIVATE KEY PEM label.");
            byte[] der = Convert.FromBase64String(source[fields.Base64Data].ToString());
            return ImportEncryptedPkcs8PrivateKey(password, der);
        }

        public static CompositeMLDsa ImportFromEncryptedPem(string source, byte[] passwordBytes)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(passwordBytes);
            return ImportFromEncryptedPem(source.AsSpan(), (ReadOnlySpan<byte>)passwordBytes);
        }

        public static CompositeMLDsa ImportFromEncryptedPem(string source, string password)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(password);
            return ImportFromEncryptedPem(source.AsSpan(), password.AsSpan());
        }

        public static CompositeMLDsa ImportFromPem(string source)
        {
            ArgumentNullException.ThrowIfNull(source);
            return ImportFromPem(source.AsSpan());
        }

        public static CompositeMLDsa ImportPkcs8PrivateKey(byte[] source)
        {
            ArgumentNullException.ThrowIfNull(source);
            return ImportPkcs8PrivateKey((ReadOnlySpan<byte>)source);
        }

        public static CompositeMLDsa ImportSubjectPublicKeyInfo(byte[] source)
        {
            ArgumentNullException.ThrowIfNull(source);
            return ImportSubjectPublicKeyInfo((ReadOnlySpan<byte>)source);
        }

        public static bool IsAlgorithmSupported(CompositeMLDsaAlgorithm algorithm)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            return algorithm.IsAlgorithmSupportedInternal;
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
    }

    public sealed partial class CompositeMLDsaCng
    {
        private CngKey? _cngKey;

        public CompositeMLDsaCng(CngKey key)
        {
            ArgumentNullException.ThrowIfNull(key);
            _cngKey = key;
            _algorithm = CompositeMLDsaAlgorithm.MLDsa65WithECDsaP256;
            var generated = (CompositeMLDsaCng)CompositeMLDsa.GenerateKey(_algorithm);
            _mlDsaPublicKey = generated._mlDsaPublicKey;
            _classicalPublicKey = generated._classicalPublicKey;
            _mlDsaPrivateKey = generated._mlDsaPrivateKey;
            _classicalPrivateKey = generated._classicalPrivateKey;
        }

        public CngKey GetKey()
            => _cngKey ??= CngKey.Create(new CngAlgorithm(_algorithm.Name));
    }

    public abstract partial class MLKem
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

        public byte[] Decapsulate(byte[] ciphertext)
        {
            ArgumentNullException.ThrowIfNull(ciphertext);
            return Decapsulate((ReadOnlySpan<byte>)ciphertext);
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
            string oid = MLKemCore.GetOid(Algorithm);
            if (HasPrivateSeed)
            {
                byte[] seed = ExportPrivateSeed();
                byte[] taggedSeed = Asn1Helper.EncodeContextSpecific(0, false, seed);
                try
                {
                    return Pkcs8PbeCodec.EncodePrivateKeyInfo(oid, null, taggedSeed);
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(seed);
                    CryptographicOperations.ZeroMemory(taggedSeed);
                }
            }
            else
            {
                byte[] dk = ExportDecapsulationKey();
                byte[] octetDk = Asn1Helper.EncodeOctetString(dk);
                try
                {
                    return Pkcs8PbeCodec.EncodePrivateKeyInfo(oid, null, octetDk);
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(dk);
                    CryptographicOperations.ZeroMemory(octetDk);
                }
            }
        }

        public byte[] ExportSubjectPublicKeyInfo()
        {
            byte[] ek = ExportEncapsulationKey();
            string oid = MLKemCore.GetOid(Algorithm);
            return Pkcs8PbeCodec.EncodeSubjectPublicKeyInfo(oid, null, ek);
        }

        public static MLKem ImportDecapsulationKey(MLKemAlgorithm algorithm, byte[] source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            ArgumentNullException.ThrowIfNull(source);
            return ImportDecapsulationKey(algorithm, (ReadOnlySpan<byte>)source);
        }

        public static MLKem ImportEncapsulationKey(MLKemAlgorithm algorithm, byte[] source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            ArgumentNullException.ThrowIfNull(source);
            return ImportEncapsulationKey(algorithm, (ReadOnlySpan<byte>)source);
        }

        public static MLKem ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, ReadOnlySpan<byte> source)
        {
            byte[] pkcs8 = Pkcs8PbeCodec.DecryptPrivateKeyInfo(source, passwordBytes, out int bytesRead);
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

        public static MLKem ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source)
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

        public static MLKem ImportEncryptedPkcs8PrivateKey(string password, byte[] source)
        {
            ArgumentNullException.ThrowIfNull(password);
            ArgumentNullException.ThrowIfNull(source);
            return ImportEncryptedPkcs8PrivateKey(password.AsSpan(), (ReadOnlySpan<byte>)source);
        }

        public static MLKem ImportFromEncryptedPem(ReadOnlySpan<char> source, ReadOnlySpan<byte> passwordBytes)
        {
            PemFields fields = PemEncoding.Find(source);
            if (!source[fields.Label].SequenceEqual("ENCRYPTED PRIVATE KEY".AsSpan()))
                throw new CryptographicException("Expected ENCRYPTED PRIVATE KEY PEM label.");
            byte[] der = Convert.FromBase64String(source[fields.Base64Data].ToString());
            return ImportEncryptedPkcs8PrivateKey(passwordBytes, der);
        }

        public static MLKem ImportFromEncryptedPem(ReadOnlySpan<char> source, ReadOnlySpan<char> password)
        {
            PemFields fields = PemEncoding.Find(source);
            if (!source[fields.Label].SequenceEqual("ENCRYPTED PRIVATE KEY".AsSpan()))
                throw new CryptographicException("Expected ENCRYPTED PRIVATE KEY PEM label.");
            byte[] der = Convert.FromBase64String(source[fields.Base64Data].ToString());
            return ImportEncryptedPkcs8PrivateKey(password, der);
        }

        public static MLKem ImportFromEncryptedPem(string source, byte[] passwordBytes)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(passwordBytes);
            return ImportFromEncryptedPem(source.AsSpan(), (ReadOnlySpan<byte>)passwordBytes);
        }

        public static MLKem ImportFromEncryptedPem(string source, string password)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(password);
            return ImportFromEncryptedPem(source.AsSpan(), password.AsSpan());
        }

        public static MLKem ImportFromPem(ReadOnlySpan<char> source)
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
                throw new CryptographicException("Unsupported PEM label for ML-KEM key.");
            }
            finally
            {
                CryptographicOperations.ZeroMemory(der);
            }
        }

        public static MLKem ImportFromPem(string source)
        {
            ArgumentNullException.ThrowIfNull(source);
            return ImportFromPem(source.AsSpan());
        }

        public static MLKem ImportPkcs8PrivateKey(ReadOnlySpan<byte> source)
        {
            (string oid, byte[]? algParams, byte[] privBytes, int bytesRead) = Pkcs8PbeCodec.DecodePrivateKeyInfo(source);
            try
            {
                if (bytesRead != source.Length)
                    throw new CryptographicException("ASN1 trailing data in PKCS#8 PrivateKeyInfo.");

                if (algParams is not null)
                    throw new CryptographicException("ML-KEM AlgorithmIdentifier must not contain parameters.");

                MLKemAlgorithm? alg = MLKemCore.TryGetAlgorithmByOid(oid);
                if (alg is null)
                    throw new CryptographicException($"Unsupported ML-KEM algorithm OID '{oid}'.");

                return ImportMLKemPkcs8Payload(alg, privBytes);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(privBytes);
            }
        }

        private static MLKem ImportMLKemPkcs8Payload(MLKemAlgorithm alg, byte[] privBytes)
        {
            int off = 0;
            if (Asn1Helper.TryReadTlv(privBytes, ref off, out byte tag, out ReadOnlySpan<byte> inner) && off == privBytes.Length)
            {
                if (tag == 0x80)
                {
                    if (inner.Length != alg.PrivateSeedSizeInBytes)
                        throw new CryptographicException("Invalid ML-KEM seed length in PKCS#8.");
                    return ImportPrivateSeed(alg, inner);
                }

                if (tag == Asn1Helper.TagOctetString)
                {
                    if (inner.Length != alg.DecapsulationKeySizeInBytes)
                        throw new CryptographicException("Invalid ML-KEM expanded decapsulation key length in PKCS#8.");
                    return ImportDecapsulationKey(alg, inner);
                }

                if (tag == Asn1Helper.TagSequence)
                {
                    int seqOff = 0;
                    ReadOnlySpan<byte> seedSpan = Asn1Helper.ReadTlvExpect(inner, ref seqOff, Asn1Helper.TagOctetString);
                    ReadOnlySpan<byte> dkSpan = Asn1Helper.ReadTlvExpect(inner, ref seqOff, Asn1Helper.TagOctetString);
                    if (seqOff != inner.Length || seedSpan.Length != alg.PrivateSeedSizeInBytes || dkSpan.Length != alg.DecapsulationKeySizeInBytes)
                        throw new CryptographicException("Invalid ML-KEM PKCS#8 both-format payload.");

                    byte[] derivedEk = new byte[alg.EncapsulationKeySizeInBytes];
                    byte[] derivedDk = new byte[alg.DecapsulationKeySizeInBytes];
                    try
                    {
                        MLKemCore.KeyGenInternal(alg, seedSpan.Slice(0, 32), seedSpan.Slice(32, 32), derivedEk, derivedDk);
                        if (!CryptographicOperations.FixedTimeEquals(derivedDk, dkSpan))
                            throw new CryptographicException("ML-KEM PKCS#8 seed and expanded decapsulation key do not match.");
                    }
                    finally
                    {
                        CryptographicOperations.ZeroMemory(derivedDk);
                    }

                    return ImportPrivateSeed(alg, seedSpan);
                }
            }

            if (privBytes.Length == alg.DecapsulationKeySizeInBytes)
                return ImportDecapsulationKey(alg, privBytes);

            if (privBytes.Length == alg.PrivateSeedSizeInBytes)
                return ImportPrivateSeed(alg, privBytes);

            throw new CryptographicException("Invalid ML-KEM PKCS#8 private key payload.");
        }

        public static MLKem ImportPkcs8PrivateKey(byte[] source)
        {
            ArgumentNullException.ThrowIfNull(source);
            return ImportPkcs8PrivateKey((ReadOnlySpan<byte>)source);
        }

        public static MLKem ImportPrivateSeed(MLKemAlgorithm algorithm, byte[] source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            ArgumentNullException.ThrowIfNull(source);
            return ImportPrivateSeed(algorithm, (ReadOnlySpan<byte>)source);
        }

        public static MLKem ImportSubjectPublicKeyInfo(ReadOnlySpan<byte> source)
        {
            (string oid, byte[]? algParams, byte[] pubBytes, int bytesRead) = Pkcs8PbeCodec.DecodeSubjectPublicKeyInfo(source);
            if (bytesRead != source.Length)
                throw new CryptographicException("ASN1 trailing data in SubjectPublicKeyInfo.");

            if (algParams is not null)
                throw new CryptographicException("ML-KEM AlgorithmIdentifier must not contain parameters.");

            MLKemAlgorithm? alg = MLKemCore.TryGetAlgorithmByOid(oid);
            if (alg is null)
                throw new CryptographicException($"Unsupported ML-KEM algorithm OID '{oid}'.");

            return ImportEncapsulationKey(alg, pubBytes);
        }

        public static MLKem ImportSubjectPublicKeyInfo(byte[] source)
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
    }

    public sealed partial class MLKemCng
    {
        private CngKey? _cngKey;

        public MLKemCng(CngKey key) : this(MLKemAlgorithm.MLKem768)
        {
            ArgumentNullException.ThrowIfNull(key);
            _cngKey = key;
        }

        public CngKey GetKey()
            => _cngKey ??= CngKey.Create(new CngAlgorithm(Algorithm.Name));
    }

    public sealed partial class MLKemOpenSsl
    {
        public MLKemOpenSsl(SafeEvpPKeyHandle keyHandle) : base(MLKemAlgorithm.MLKem768) =>
            throw new PlatformNotSupportedException();

        public SafeEvpPKeyHandle DuplicateKeyHandle() =>
            throw new PlatformNotSupportedException();
    }

    public abstract partial class MLDsa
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

        public bool VerifyMu(byte[] mu, byte[] signature)
        {
            ArgumentNullException.ThrowIfNull(mu);
            ArgumentNullException.ThrowIfNull(signature);
            return VerifyMu((ReadOnlySpan<byte>)mu, (ReadOnlySpan<byte>)signature);
        }

        public bool VerifyPreHash(ReadOnlySpan<byte> hash, ReadOnlySpan<byte> signature, string hashAlgorithmOid, ReadOnlySpan<byte> context)
            => VerifyPreHash(hash, hashAlgorithmOid, signature, context);

        public bool VerifyPreHash(byte[] hash, byte[] signature, string hashAlgorithmOid, byte[] context)
        {
            ArgumentNullException.ThrowIfNull(hash);
            ArgumentNullException.ThrowIfNull(signature);
            ArgumentException.ThrowIfNullOrEmpty(hashAlgorithmOid);
            ReadOnlySpan<byte> ctx = context is null ? ReadOnlySpan<byte>.Empty : (ReadOnlySpan<byte>)context;
            return VerifyPreHash((ReadOnlySpan<byte>)hash, hashAlgorithmOid, (ReadOnlySpan<byte>)signature, ctx);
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
            string oid = MLDsaCore.GetOid(Algorithm);
            if (HasPrivateSeed)
            {
                byte[] seed = ExportMLDsaPrivateSeed();
                byte[] taggedSeed = Asn1Helper.EncodeContextSpecific(0, false, seed);
                try
                {
                    return Pkcs8PbeCodec.EncodePrivateKeyInfo(oid, null, taggedSeed);
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(seed);
                    CryptographicOperations.ZeroMemory(taggedSeed);
                }
            }
            else
            {
                byte[] sk = ExportMLDsaPrivateKey();
                byte[] octetSk = Asn1Helper.EncodeOctetString(sk);
                try
                {
                    return Pkcs8PbeCodec.EncodePrivateKeyInfo(oid, null, octetSk);
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(sk);
                    CryptographicOperations.ZeroMemory(octetSk);
                }
            }
        }

        public byte[] ExportSubjectPublicKeyInfo()
        {
            byte[] pk = ExportMLDsaPublicKey();
            string oid = MLDsaCore.GetOid(Algorithm);
            return Pkcs8PbeCodec.EncodeSubjectPublicKeyInfo(oid, null, pk);
        }

        public byte[] SignData(byte[] data, byte[] context)
        {
            ArgumentNullException.ThrowIfNull(data);
            ReadOnlySpan<byte> ctx = context is null ? ReadOnlySpan<byte>.Empty : (ReadOnlySpan<byte>)context;
            return SignData((ReadOnlySpan<byte>)data, ctx);
        }

        public byte[] SignMu(byte[] mu)
        {
            ArgumentNullException.ThrowIfNull(mu);
            return SignMu((ReadOnlySpan<byte>)mu);
        }

        public byte[] SignPreHash(byte[] hash, string hashAlgorithmOid, byte[] context)
        {
            ArgumentNullException.ThrowIfNull(hash);
            ArgumentException.ThrowIfNullOrEmpty(hashAlgorithmOid);
            ReadOnlySpan<byte> ctx = context is null ? ReadOnlySpan<byte>.Empty : (ReadOnlySpan<byte>)context;
            return SignPreHash((ReadOnlySpan<byte>)hash, hashAlgorithmOid, ctx);
        }

        public void SignPreHash(ReadOnlySpan<byte> hash, Span<byte> destination, string hashAlgorithmOid, ReadOnlySpan<byte> context)
            => SignPreHash(hash, hashAlgorithmOid, destination, context);

        public static MLDsa ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, ReadOnlySpan<byte> source)
        {
            byte[] pkcs8 = Pkcs8PbeCodec.DecryptPrivateKeyInfo(source, passwordBytes, out int bytesRead);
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

        public static MLDsa ImportEncryptedPkcs8PrivateKey(string password, byte[] source)
        {
            ArgumentNullException.ThrowIfNull(password);
            ArgumentNullException.ThrowIfNull(source);
            return ImportEncryptedPkcs8PrivateKey(password.AsSpan(), (ReadOnlySpan<byte>)source);
        }

        public static MLDsa ImportFromEncryptedPem(ReadOnlySpan<char> source, ReadOnlySpan<byte> passwordBytes)
        {
            PemFields fields = PemEncoding.Find(source);
            if (!source[fields.Label].SequenceEqual("ENCRYPTED PRIVATE KEY".AsSpan()))
                throw new CryptographicException("Expected ENCRYPTED PRIVATE KEY PEM label.");
            byte[] der = Convert.FromBase64String(source[fields.Base64Data].ToString());
            return ImportEncryptedPkcs8PrivateKey(passwordBytes, der);
        }

        public static MLDsa ImportFromEncryptedPem(ReadOnlySpan<char> source, ReadOnlySpan<char> password)
        {
            PemFields fields = PemEncoding.Find(source);
            if (!source[fields.Label].SequenceEqual("ENCRYPTED PRIVATE KEY".AsSpan()))
                throw new CryptographicException("Expected ENCRYPTED PRIVATE KEY PEM label.");
            byte[] der = Convert.FromBase64String(source[fields.Base64Data].ToString());
            return ImportEncryptedPkcs8PrivateKey(password, der);
        }

        public static MLDsa ImportFromEncryptedPem(string source, byte[] passwordBytes)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(passwordBytes);
            return ImportFromEncryptedPem(source.AsSpan(), (ReadOnlySpan<byte>)passwordBytes);
        }

        public static MLDsa ImportFromEncryptedPem(string source, string password)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(password);
            return ImportFromEncryptedPem(source.AsSpan(), password.AsSpan());
        }

        public static MLDsa ImportFromPem(string source)
        {
            ArgumentNullException.ThrowIfNull(source);
            return ImportFromPem(source.AsSpan());
        }

        public static MLDsa ImportMLDsaPrivateKey(MLDsaAlgorithm algorithm, byte[] source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            ArgumentNullException.ThrowIfNull(source);
            return ImportMLDsaPrivateKey(algorithm, (ReadOnlySpan<byte>)source);
        }

        public static MLDsa ImportMLDsaPrivateSeed(MLDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            if (source.Length != algorithm.PrivateSeedSizeInBytes)
                throw new CryptographicException("Invalid ML-DSA private seed length.");

            return new MLDsaCng(algorithm, ManagedMLDsa.CreateFromSeed(algorithm, source));
        }

        public static MLDsa ImportMLDsaPrivateSeed(MLDsaAlgorithm algorithm, byte[] source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            ArgumentNullException.ThrowIfNull(source);
            return ImportMLDsaPrivateSeed(algorithm, (ReadOnlySpan<byte>)source);
        }

        public static MLDsa ImportMLDsaPublicKey(MLDsaAlgorithm algorithm, byte[] source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            ArgumentNullException.ThrowIfNull(source);
            return ImportMLDsaPublicKey(algorithm, (ReadOnlySpan<byte>)source);
        }

        public static MLDsa ImportPkcs8PrivateKey(byte[] source)
        {
            ArgumentNullException.ThrowIfNull(source);
            return ImportPkcs8PrivateKey((ReadOnlySpan<byte>)source);
        }

        public static MLDsa ImportSubjectPublicKeyInfo(byte[] source)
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
    }

    public sealed partial class MLDsaCng
    {
        private CngKey? _cngKey;

        public MLDsaCng(CngKey key) : this(MLDsaAlgorithm.MLDsa65)
        {
            ArgumentNullException.ThrowIfNull(key);
            _cngKey = key;
        }

        public CngKey GetKey()
            => _cngKey ??= CngKey.Create(new CngAlgorithm(Algorithm.Name));
    }

    public sealed partial class MLDsaOpenSsl
    {
        public MLDsaOpenSsl(SafeEvpPKeyHandle keyHandle) : base(MLDsaAlgorithm.MLDsa65) =>
            throw new PlatformNotSupportedException();

        public SafeEvpPKeyHandle DuplicateKeyHandle() =>
            throw new PlatformNotSupportedException();
    }
}
