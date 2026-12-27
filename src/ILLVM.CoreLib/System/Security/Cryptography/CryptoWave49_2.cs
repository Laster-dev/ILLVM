#nullable enable

using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace System.Security.Cryptography
{
    public sealed partial class AesCng
    {
        private CngKey? _cngKey;

        public AesCng(CngKey key) : this()
        {
            _cngKey = key ?? throw new ArgumentNullException(nameof(key));
            if (key.KeySize is 128 or 192 or 256) KeySize = key.KeySize;
        }

        public AesCng(string keyName)
            : this(keyName, CngProvider.MicrosoftSoftwareKeyStorageProvider, CngKeyOpenOptions.None)
        {
        }

        public AesCng(string keyName, CngProvider provider)
            : this(keyName, provider, CngKeyOpenOptions.None)
        {
        }

        public AesCng(string keyName, CngProvider provider, CngKeyOpenOptions openOptions) : this()
        {
            if (string.IsNullOrEmpty(keyName)) throw new ArgumentNullException(nameof(keyName));
            if (provider == null) throw new ArgumentNullException(nameof(provider));
            long hProv = NCryptWin32Native.illvm_ncrypt_open_provider(provider.Provider);
            if (hProv == 0) throw new CryptographicException("Unable to open CNG storage provider '" + provider.Provider + "'.");
            long hKey = NCryptWin32Native.illvm_ncrypt_open_key(hProv, keyName, (int)openOptions);
            if (hKey == 0)
            {
                NCryptWin32Native.illvm_ncrypt_free_object(hProv);
                throw new CryptographicException("Key '" + keyName + "' does not exist in CNG provider '" + provider.Provider + "'.");
            }
            var kh = new SafeNCryptKeyHandle();
            kh.SetNativeHandleInternal(new IntPtr(hKey));
            var ph = new SafeNCryptProviderHandle();
            ph.SetNativeHandleInternal(new IntPtr(hProv));
            _cngKey = CngKey.Create(new CngAlgorithm("AES"), keyName);
            _cngKey.SetNativeHandlesInternal(kh, ph);
        }
    }

    public sealed partial class CngAlgorithm
    {
        public static CngAlgorithm CompositeMLDsa => field ??= new CngAlgorithm("COMPOSITE-ML-DSA");
        public static CngAlgorithm CompositeMLKem => field ??= new CngAlgorithm("COMPOSITE-ML-KEM");
    }

    public sealed partial class CngKeyBlobFormat
    {
        public static CngKeyBlobFormat MLKemPrivateBlob => field ??= new CngKeyBlobFormat("MLKEMPRIVATEBLOB");
        public static CngKeyBlobFormat MLKemPrivateSeedBlob => field ??= new CngKeyBlobFormat("MLKEMPRIVATESEEDBLOB");
        public static CngKeyBlobFormat MLKemPublicBlob => field ??= new CngKeyBlobFormat("MLKEMPUBLICBLOB");
        public static CngKeyBlobFormat PQDsaPrivateBlob => field ??= new CngKeyBlobFormat("PQDSAPRIVATEBLOB");
        public static CngKeyBlobFormat PQDsaPrivateSeedBlob => field ??= new CngKeyBlobFormat("PQDSAPRIVATESEEDBLOB");
        public static CngKeyBlobFormat PQDsaPublicBlob => field ??= new CngKeyBlobFormat("PQDSAPUBLICBLOB");
    }

    public sealed partial class DESCryptoServiceProvider
    {
        public override ICryptoTransform CreateDecryptor() => base.CreateDecryptor();
        public override ICryptoTransform CreateEncryptor() => base.CreateEncryptor();
    }

    public sealed partial class ECDsaCng
    {
        public override KeySizes[] LegalKeySizes => new[] { new KeySizes(256, 384, 128), new KeySizes(521, 521, 0) };

        public override int KeySize
        {
            get => KeySizeValue;
            set
            {
                if (value != 256 && value != 384 && value != 521)
                    throw new CryptographicException("Specified key is not a valid size for this algorithm.");
                if (KeySizeValue != value)
                {
                    KeySizeValue = value;
                    _key = CngKey.Create(AlgorithmForKeySize(value));
                    _key.SetKeySizeInternal(value);
                }
            }
        }

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) =>
            Pkcs8PbeCodec.TryCopyTo(ExportEncryptedPkcs8PrivateKey(passwordBytes, pbeParameters), destination, out bytesWritten);
        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) =>
            Pkcs8PbeCodec.TryCopyTo(ExportEncryptedPkcs8PrivateKey(password, pbeParameters), destination, out bytesWritten);
        public override bool TryExportPkcs8PrivateKey(Span<byte> destination, out int bytesWritten) =>
            Pkcs8PbeCodec.TryCopyTo(Pkcs8PbeCodec.EncodeEcPrivateKeyInfo(ExportParameters(includePrivateParameters: true)), destination, out bytesWritten);
        public override byte[] ExportPkcs8PrivateKey() =>
            Pkcs8PbeCodec.EncodeEcPrivateKeyInfo(ExportParameters(includePrivateParameters: true));
        public override byte[] ExportSubjectPublicKeyInfo() =>
            Asn1Helper.EncodeEcSubjectPublicKeyInfo(ExportParameters(includePrivateParameters: false));
        public override bool TryExportSubjectPublicKeyInfo(Span<byte> destination, out int bytesWritten) =>
            Pkcs8PbeCodec.TryCopyTo(ExportSubjectPublicKeyInfo(), destination, out bytesWritten);
        public override void ImportSubjectPublicKeyInfo(ReadOnlySpan<byte> source, out int bytesRead)
        {
            ECParameters p = Asn1Helper.DecodeEcSubjectPublicKeyInfo(source, out bytesRead);
            ImportParameters(p);
        }
        public override bool TrySignHash(ReadOnlySpan<byte> hash, Span<byte> destination, out int bytesWritten)
        {
            byte[] signature = SignHash(hash.ToArray());
            if (signature.Length > destination.Length)
            {
                bytesWritten = 0;
                return false;
            }
            signature.AsSpan().CopyTo(destination);
            bytesWritten = signature.Length;
            return true;
        }
        public bool VerifyData(Stream data, byte[] signature)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(signature);
            return VerifyData(data, signature, HashAlgorithmName.SHA256);
        }
        public bool VerifyData(byte[] data, int offset, int count, byte[] signature)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(signature);
            return VerifyData(data, offset, count, signature, HashAlgorithmName.SHA256);
        }
        public override bool VerifyHash(ReadOnlySpan<byte> hash, ReadOnlySpan<byte> signature) =>
            VerifyHash(hash.ToArray(), signature.ToArray());
        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters)
        {
            byte[] pkcs8 = Pkcs8PbeCodec.EncodeEcPrivateKeyInfo(ExportParameters(includePrivateParameters: true));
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
            byte[] pkcs8 = Pkcs8PbeCodec.EncodeEcPrivateKeyInfo(ExportParameters(includePrivateParameters: true));
            try
            {
                return Pkcs8PbeCodec.EncryptPrivateKeyInfo(pkcs8, password, pbeParameters);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }
        public byte[] SignData(byte[] data, int offset, int count)
        {
            ArgumentNullException.ThrowIfNull(data);
            return SignData(data, offset, count, HashAlgorithmName.SHA256);
        }
        public string ToXmlString(ECKeyXmlFormat format)
        {
            if (format != ECKeyXmlFormat.Rfc4050)
                throw new ArgumentOutOfRangeException(nameof(format));
            return EcXmlHelper.ToRfc4050Xml("ECDSAKeyValue", ExportParameters(includePrivateParameters: false));
        }
        public void FromXmlString(string xmlString, ECKeyXmlFormat format)
        {
            ArgumentNullException.ThrowIfNull(xmlString);
            if (format != ECKeyXmlFormat.Rfc4050)
                throw new ArgumentOutOfRangeException(nameof(format));
            ImportParameters(EcXmlHelper.FromRfc4050Xml(xmlString));
        }
        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, ReadOnlySpan<byte> source, out int bytesRead)
        {
            byte[] pkcs8 = Pkcs8PbeCodec.DecryptPrivateKeyInfo(source, passwordBytes, out bytesRead);
            try
            {
                ImportPkcs8PrivateKey(pkcs8, out _);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }
        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source, out int bytesRead)
        {
            byte[] pkcs8 = Pkcs8PbeCodec.DecryptPrivateKeyInfo(source, password, out bytesRead);
            try
            {
                ImportPkcs8PrivateKey(pkcs8, out _);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }
        public override void ImportPkcs8PrivateKey(ReadOnlySpan<byte> source, out int bytesRead)
        {
            ECParameters p = Pkcs8PbeCodec.DecodeEcPrivateKeyInfo(source, out bytesRead);
            ImportParameters(p);
        }
    }

    public sealed partial class RijndaelManaged
    {
        public override KeySizes[] LegalKeySizes => _inner.LegalKeySizes;

        public override int FeedbackSize
        {
            get => _inner.FeedbackSize;
            set
            {
                ThrowIfDisposed();
                _inner.FeedbackSize = value;
                FeedbackSizeValue = value;
            }
        }

        public override ICryptoTransform CreateDecryptor()
        {
            ThrowIfDisposed();
            return _inner.CreateDecryptor();
        }

        public override ICryptoTransform CreateEncryptor()
        {
            ThrowIfDisposed();
            return _inner.CreateEncryptor();
        }
    }

    public sealed partial class RSACryptoServiceProvider
    {
        public override int KeySize => KeySizeValue;
        public override byte[] DecryptValue(byte[] rgb) => throw new PlatformNotSupportedException();
        public override byte[] EncryptValue(byte[] rgb) => throw new PlatformNotSupportedException();
        public byte[] SignData(Stream inputStream, object halg)
        {
            ArgumentNullException.ThrowIfNull(inputStream);
            ArgumentNullException.ThrowIfNull(halg);
            HashAlgorithmName hashAlg = halg switch
            {
                HashAlgorithmName h => h,
                SHA1 => HashAlgorithmName.SHA1,
                SHA256 => HashAlgorithmName.SHA256,
                SHA384 => HashAlgorithmName.SHA384,
                SHA512 => HashAlgorithmName.SHA512,
                MD5 => HashAlgorithmName.MD5,
                string s => s.ToUpperInvariant() switch
                {
                    "SHA1" or "SHA-1" or "1.3.14.3.2.26" => HashAlgorithmName.SHA1,
                    "SHA256" or "SHA-256" or "2.16.840.1.101.3.4.2.1" => HashAlgorithmName.SHA256,
                    "SHA384" or "SHA-384" or "2.16.840.1.101.3.4.2.2" => HashAlgorithmName.SHA384,
                    "SHA512" or "SHA-512" or "2.16.840.1.101.3.4.2.3" => HashAlgorithmName.SHA512,
                    "MD5" or "1.2.840.113549.2.5" => HashAlgorithmName.MD5,
                    _ => throw new CryptographicException($"Unsupported hash algorithm '{s}'.")
                },
                _ => throw new ArgumentException("Hash algorithm must be a HashAlgorithm instance, HashAlgorithmName, or algorithm name/OID string.", nameof(halg))
            };
            return SignData(inputStream, hashAlg, RSASignaturePadding.Pkcs1);
        }
        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, ReadOnlySpan<byte> source, out int bytesRead)
        {
            byte[] pkcs8 = Pkcs8PbeCodec.DecryptPrivateKeyInfo(source, passwordBytes, out bytesRead);
            try
            {
                ImportPkcs8PrivateKey(pkcs8, out _);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }
        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source, out int bytesRead)
        {
            byte[] pkcs8 = Pkcs8PbeCodec.DecryptPrivateKeyInfo(source, password, out bytesRead);
            try
            {
                ImportPkcs8PrivateKey(pkcs8, out _);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }
    }

    public partial class RSAPKCS1KeyExchangeDeformatter
    {
        public RandomNumberGenerator? RNG { get; set; }
    }

    public sealed partial class SafeEvpPKeyHandle
    {
        public override bool IsInvalid => throw new PlatformNotSupportedException();
        public static long OpenSslVersion => throw new PlatformNotSupportedException();
        public SafeEvpPKeyHandle DuplicateHandle() => throw new PlatformNotSupportedException();
        public static SafeEvpPKeyHandle OpenKeyFromProvider(IEnumerable<string> algorithms, string providerName, string? label) => throw new PlatformNotSupportedException();
        public static SafeEvpPKeyHandle OpenKeyFromProvider(string algorithm, string label) => throw new PlatformNotSupportedException();
        public static SafeEvpPKeyHandle OpenPrivateKeyFromEngine(string engineName, string keyId) => throw new PlatformNotSupportedException();
        public static SafeEvpPKeyHandle OpenPublicKeyFromEngine(string engineName, string keyId) => throw new PlatformNotSupportedException();
    }

    public sealed partial class SHA3_512
    {
        public const int HashSizeInBits = 512;
        public const int HashSizeInBytes = 64;
        public static async ValueTask<int> HashDataAsync(Stream source, Memory<byte> destination, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            if (destination.Length < HashSizeInBytes)
                throw new ArgumentException("Destination buffer is too small.", nameof(destination));

            byte[] hash = await HashDataAsync(source, cancellationToken).ConfigureAwait(false);
            hash.AsSpan().CopyTo(destination.Span);
            return HashSizeInBytes;
        }
        public static int HashData(Stream source, Span<byte> destination)
        {
            ArgumentNullException.ThrowIfNull(source);
            if (destination.Length < HashSizeInBytes)
                throw new ArgumentException("Destination buffer is too small.", nameof(destination));

            byte[] hash = HashData(source);
            hash.AsSpan().CopyTo(destination);
            return HashSizeInBytes;
        }
    }

    public partial class SignatureDescription
    {
        public SignatureDescription(System.Security.SecurityElement el)
        {
            ArgumentNullException.ThrowIfNull(el);
            KeyAlgorithm = el.SearchForTextOfTag("Key");
            DigestAlgorithm = el.SearchForTextOfTag("Digest");
            FormatterAlgorithm = el.SearchForTextOfTag("Formatter");
            DeformatterAlgorithm = el.SearchForTextOfTag("Deformatter");
        }

        public virtual AsymmetricSignatureDeformatter CreateDeformatter(AsymmetricAlgorithm key)
        {
            ArgumentNullException.ThrowIfNull(key);
            AsymmetricSignatureDeformatter def;
            if (key is RSA)
                def = new RSAPKCS1SignatureDeformatter(key);
            else if (key is DSA)
                def = new DSASignatureDeformatter(key);
            else
                throw new CryptographicException($"Unsupported signature deformatter algorithm '{DeformatterAlgorithm ?? key.GetType().Name}'.");
            return def;
        }

        public virtual AsymmetricSignatureFormatter CreateFormatter(AsymmetricAlgorithm key)
        {
            ArgumentNullException.ThrowIfNull(key);
            AsymmetricSignatureFormatter fmt;
            if (key is RSA)
                fmt = new RSAPKCS1SignatureFormatter(key);
            else if (key is DSA)
                fmt = new DSASignatureFormatter(key);
            else
                throw new CryptographicException($"Unsupported signature formatter algorithm '{FormatterAlgorithm ?? key.GetType().Name}'.");
            return fmt;
        }

        public virtual HashAlgorithm? CreateDigest()
        {
            if (string.IsNullOrEmpty(DigestAlgorithm))
                return null;
            string alg = DigestAlgorithm!;
            if (alg.IndexOf("SHA512", StringComparison.OrdinalIgnoreCase) >= 0) return SHA512.Create();
            if (alg.IndexOf("SHA384", StringComparison.OrdinalIgnoreCase) >= 0) return SHA384.Create();
            if (alg.IndexOf("SHA256", StringComparison.OrdinalIgnoreCase) >= 0) return SHA256.Create();
            if (alg.IndexOf("SHA1", StringComparison.OrdinalIgnoreCase) >= 0) return SHA1.Create();
            if (alg.IndexOf("MD5", StringComparison.OrdinalIgnoreCase) >= 0) return MD5.Create();
            return null;
        }
    }

    public sealed partial class SP800108HmacCounterKdf
    {
        public byte[] DeriveKey(ReadOnlySpan<char> label, ReadOnlySpan<char> context, int keyLengthInBytes)
        {
            byte[] labelBytes = Encoding.UTF8.GetBytes(label.ToString());
            byte[] contextBytes = Encoding.UTF8.GetBytes(context.ToString());
            return DeriveKey((ReadOnlySpan<byte>)labelBytes, (ReadOnlySpan<byte>)contextBytes, keyLengthInBytes);
        }

        public byte[] DeriveKey(string label, string context, int keyLengthInBytes)
        {
            ArgumentNullException.ThrowIfNull(label);
            ArgumentNullException.ThrowIfNull(context);
            return DeriveKey(label.AsSpan(), context.AsSpan(), keyLengthInBytes);
        }

        public static byte[] DeriveBytes(ReadOnlySpan<byte> key, HashAlgorithmName hashAlgorithm, ReadOnlySpan<char> label, ReadOnlySpan<char> context, int keyLengthInBytes)
        {
            byte[] labelBytes = Encoding.UTF8.GetBytes(label.ToString());
            byte[] contextBytes = Encoding.UTF8.GetBytes(context.ToString());
            return DeriveBytes(key, hashAlgorithm, (ReadOnlySpan<byte>)labelBytes, (ReadOnlySpan<byte>)contextBytes, keyLengthInBytes);
        }

        public static byte[] DeriveBytes(byte[] key, HashAlgorithmName hashAlgorithm, string label, string context, int keyLengthInBytes)
        {
            ArgumentNullException.ThrowIfNull(key);
            ArgumentNullException.ThrowIfNull(label);
            ArgumentNullException.ThrowIfNull(context);
            return DeriveBytes((ReadOnlySpan<byte>)key, hashAlgorithm, label.AsSpan(), context.AsSpan(), keyLengthInBytes);
        }

        public static void DeriveBytes(ReadOnlySpan<byte> key, HashAlgorithmName hashAlgorithm, ReadOnlySpan<char> label, ReadOnlySpan<char> context, Span<byte> destination)
        {
            byte[] labelBytes = Encoding.UTF8.GetBytes(label.ToString());
            byte[] contextBytes = Encoding.UTF8.GetBytes(context.ToString());
            DeriveBytes(key, hashAlgorithm, (ReadOnlySpan<byte>)labelBytes, (ReadOnlySpan<byte>)contextBytes, destination);
        }

        public void DeriveKey(ReadOnlySpan<char> label, ReadOnlySpan<char> context, Span<byte> destination)
        {
            byte[] labelBytes = Encoding.UTF8.GetBytes(label.ToString());
            byte[] contextBytes = Encoding.UTF8.GetBytes(context.ToString());
            DeriveKey((ReadOnlySpan<byte>)labelBytes, (ReadOnlySpan<byte>)contextBytes, destination);
        }
    }

    public sealed partial class X25519DiffieHellmanCng
    {
        private CngKey? _cngKey;

        public X25519DiffieHellmanCng(CngKey key)
        {
            _cngKey = key ?? throw new ArgumentNullException(nameof(key));
        }

        public CngKey GetKey() => _cngKey ??= CngKey.Create(new CngAlgorithm("X25519"));
    }
}
