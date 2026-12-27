#nullable enable

using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace System.Security.Cryptography
{
    public sealed partial class AesCng
    {
        public AesCng(CngKey key) => throw new PlatformNotSupportedException();
        public AesCng(string keyName) => throw new PlatformNotSupportedException();
        public AesCng(string keyName, CngProvider provider) => throw new PlatformNotSupportedException();
        public AesCng(string keyName, CngProvider provider, CngKeyOpenOptions openOptions) => throw new PlatformNotSupportedException();
    }

    public sealed partial class CngAlgorithm
    {
        public static CngAlgorithm CompositeMLDsa => throw new PlatformNotSupportedException();
        public static CngAlgorithm CompositeMLKem => throw new PlatformNotSupportedException();
    }

    public sealed partial class CngKeyBlobFormat
    {
        public static CngKeyBlobFormat MLKemPrivateBlob => throw new PlatformNotSupportedException();
        public static CngKeyBlobFormat MLKemPrivateSeedBlob => throw new PlatformNotSupportedException();
        public static CngKeyBlobFormat MLKemPublicBlob => throw new PlatformNotSupportedException();
        public static CngKeyBlobFormat PQDsaPrivateBlob => throw new PlatformNotSupportedException();
        public static CngKeyBlobFormat PQDsaPrivateSeedBlob => throw new PlatformNotSupportedException();
        public static CngKeyBlobFormat PQDsaPublicBlob => throw new PlatformNotSupportedException();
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

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) => throw new PlatformNotSupportedException("PKCS#8 export is not supported for ECDsaCng.");
        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) => throw new PlatformNotSupportedException("PKCS#8 export is not supported for ECDsaCng.");
        public override bool TryExportPkcs8PrivateKey(Span<byte> destination, out int bytesWritten) => throw new PlatformNotSupportedException("PKCS#8 export is not supported for ECDsaCng.");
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
        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters) => throw new PlatformNotSupportedException("PKCS#8 export is not supported for ECDsaCng.");
        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters) => throw new PlatformNotSupportedException("PKCS#8 export is not supported for ECDsaCng.");
        public byte[] SignData(byte[] data, int offset, int count)
        {
            ArgumentNullException.ThrowIfNull(data);
            return SignData(data, offset, count, HashAlgorithmName.SHA256);
        }
        public string ToXmlString(ECKeyXmlFormat format) => throw new PlatformNotSupportedException("XML key export is not supported for ECDsaCng.");
        public void FromXmlString(string xmlString, ECKeyXmlFormat format) => throw new PlatformNotSupportedException("XML key import is not supported for ECDsaCng.");
        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, ReadOnlySpan<byte> source, out int bytesRead) => throw new PlatformNotSupportedException("PKCS#8 import is not supported for ECDsaCng.");
        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source, out int bytesRead) => throw new PlatformNotSupportedException("PKCS#8 import is not supported for ECDsaCng.");
        public override void ImportPkcs8PrivateKey(ReadOnlySpan<byte> source, out int bytesRead) => throw new PlatformNotSupportedException("PKCS#8 import is not supported for ECDsaCng.");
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
        public byte[] SignData(Stream inputStream, object halg) => throw new PlatformNotSupportedException();
        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, ReadOnlySpan<byte> source, out int bytesRead) => throw new PlatformNotSupportedException();
        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source, out int bytesRead) => throw new PlatformNotSupportedException();
    }

    public partial class RSAPKCS1KeyExchangeDeformatter
    {
        public RandomNumberGenerator? RNG
        {
            get => throw new PlatformNotSupportedException();
            set => throw new PlatformNotSupportedException();
        }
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
        public SignatureDescription(System.Security.SecurityElement el) => throw new PlatformNotSupportedException("SecurityElement-based SignatureDescription is not supported.");
        public virtual AsymmetricSignatureDeformatter CreateDeformatter(AsymmetricAlgorithm key) => throw new PlatformNotSupportedException("Reflection-based CreateDeformatter is not supported.");
        public virtual AsymmetricSignatureFormatter CreateFormatter(AsymmetricAlgorithm key) => throw new PlatformNotSupportedException("Reflection-based CreateFormatter is not supported.");
        public virtual HashAlgorithm? CreateDigest() => throw new PlatformNotSupportedException("Reflection-based CreateDigest is not supported.");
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
        public X25519DiffieHellmanCng(CngKey key) => throw new PlatformNotSupportedException();
        public CngKey GetKey() => throw new PlatformNotSupportedException();
    }
}
