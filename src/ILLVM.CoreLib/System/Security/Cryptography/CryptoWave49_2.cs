#nullable enable

using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography.X509Certificates;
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
        public override ICryptoTransform CreateDecryptor() => throw new PlatformNotSupportedException();
        public override ICryptoTransform CreateEncryptor() => throw new PlatformNotSupportedException();
    }

    public sealed partial class ECDsaCng
    {
        public override KeySizes[] LegalKeySizes => throw new PlatformNotSupportedException();

        public override int KeySize
        {
            get => throw new PlatformNotSupportedException();
            set => throw new PlatformNotSupportedException();
        }

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) => throw new PlatformNotSupportedException();
        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) => throw new PlatformNotSupportedException();
        public override bool TryExportPkcs8PrivateKey(Span<byte> destination, out int bytesWritten) => throw new PlatformNotSupportedException();
        public override bool TrySignHash(ReadOnlySpan<byte> hash, Span<byte> destination, out int bytesWritten) => throw new PlatformNotSupportedException();
        public bool VerifyData(Stream data, byte[] signature) => throw new PlatformNotSupportedException();
        public bool VerifyData(byte[] data, int offset, int count, byte[] signature) => throw new PlatformNotSupportedException();
        public override bool VerifyHash(ReadOnlySpan<byte> hash, ReadOnlySpan<byte> signature) => throw new PlatformNotSupportedException();
        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters) => throw new PlatformNotSupportedException();
        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters) => throw new PlatformNotSupportedException();
        public byte[] SignData(byte[] data, int offset, int count) => throw new PlatformNotSupportedException();
        public string ToXmlString(ECKeyXmlFormat format) => throw new PlatformNotSupportedException();
        public void FromXmlString(string xmlString, ECKeyXmlFormat format) => throw new PlatformNotSupportedException();
        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, ReadOnlySpan<byte> source, out int bytesRead) => throw new PlatformNotSupportedException();
        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source, out int bytesRead) => throw new PlatformNotSupportedException();
        public override void ImportPkcs8PrivateKey(ReadOnlySpan<byte> source, out int bytesRead) => throw new PlatformNotSupportedException();
    }

    public sealed partial class RijndaelManaged
    {
        public override KeySizes[] LegalKeySizes => throw new PlatformNotSupportedException();

        public override int FeedbackSize
        {
            get => throw new PlatformNotSupportedException();
            set => throw new PlatformNotSupportedException();
        }

        public override ICryptoTransform CreateDecryptor() => throw new PlatformNotSupportedException();
        public override ICryptoTransform CreateEncryptor() => throw new PlatformNotSupportedException();
    }

    public sealed partial class RSACryptoServiceProvider
    {
        public override int KeySize => throw new PlatformNotSupportedException();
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
        public static ValueTask<int> HashDataAsync(Stream source, Memory<byte> destination, CancellationToken cancellationToken = default) => throw new PlatformNotSupportedException();
        public static int HashData(Stream source, Span<byte> destination) => throw new PlatformNotSupportedException();
    }

    public partial class SignatureDescription
    {
        public SignatureDescription(System.Security.SecurityElement el) => throw new PlatformNotSupportedException();
        public virtual AsymmetricSignatureDeformatter CreateDeformatter(AsymmetricAlgorithm key) => throw new PlatformNotSupportedException();
        public virtual AsymmetricSignatureFormatter CreateFormatter(AsymmetricAlgorithm key) => throw new PlatformNotSupportedException();
        public virtual HashAlgorithm? CreateDigest() => throw new PlatformNotSupportedException();
    }

    public sealed partial class SP800108HmacCounterKdf
    {
        public byte[] DeriveKey(ReadOnlySpan<char> label, ReadOnlySpan<char> context, int keyLengthInBytes) => throw new PlatformNotSupportedException();
        public byte[] DeriveKey(string label, string context, int keyLengthInBytes) => throw new PlatformNotSupportedException();
        public static byte[] DeriveBytes(ReadOnlySpan<byte> key, HashAlgorithmName hashAlgorithm, ReadOnlySpan<char> label, ReadOnlySpan<char> context, int keyLengthInBytes) => throw new PlatformNotSupportedException();
        public static byte[] DeriveBytes(byte[] key, HashAlgorithmName hashAlgorithm, string label, string context, int keyLengthInBytes) => throw new PlatformNotSupportedException();
        public static void DeriveBytes(ReadOnlySpan<byte> key, HashAlgorithmName hashAlgorithm, ReadOnlySpan<char> label, ReadOnlySpan<char> context, Span<byte> destination) => throw new PlatformNotSupportedException();
        public void DeriveKey(ReadOnlySpan<char> label, ReadOnlySpan<char> context, Span<byte> destination) => throw new PlatformNotSupportedException();
    }

    public sealed partial class X25519DiffieHellmanCng
    {
        public X25519DiffieHellmanCng(CngKey key) => throw new PlatformNotSupportedException();
        public CngKey GetKey() => throw new PlatformNotSupportedException();
    }
}
