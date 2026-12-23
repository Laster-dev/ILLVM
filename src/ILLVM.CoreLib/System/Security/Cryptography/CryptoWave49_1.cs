#nullable enable

using System;
using System.Formats.Asn1;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace System.Formats.Asn1
{
    public enum UniversalTagNumber
    {
        EndOfContents = 0,
        Boolean = 1,
        Integer = 2,
        BitString = 3,
        OctetString = 4,
        Null = 5,
        ObjectIdentifier = 6,
        ObjectDescriptor = 7,
        External = 8,
        InstanceOf = 8,
        Real = 9,
        Enumerated = 10,
        Embedded = 11,
        UTF8String = 12,
        RelativeObjectIdentifier = 13,
        Time = 14,
        Sequence = 16,
        SequenceOf = 16,
        Set = 17,
        SetOf = 17,
        NumericString = 18,
        PrintableString = 19,
        T61String = 20,
        TeletexString = 20,
        VideotexString = 21,
        IA5String = 22,
        UtcTime = 23,
        GeneralizedTime = 24,
        GraphicString = 25,
        VisibleString = 26,
        ISO646String = 26,
        GeneralString = 27,
        UniversalString = 28,
        UnrestrictedCharacterString = 29,
        BMPString = 30,
        Date = 31,
        TimeOfDay = 32,
        DateTime = 33,
        Duration = 34,
        ObjectIdentifierIRI = 35,
        RelativeObjectIdentifierIRI = 36,
    }
}

namespace System.Security.Cryptography
{
    // Note: CngKeyCreationOptions enum values skipped per instructions (add the 3 new enum values directly).

    public partial class AesCcm
    {
        public int KeySizeInBytes => throw new PlatformNotSupportedException();

        public void Decrypt(byte[] nonce, byte[] ciphertext, byte[] tag, byte[] plaintext, byte[]? associatedData = null) =>
            throw new PlatformNotSupportedException();

        public void Encrypt(byte[] nonce, byte[] plaintext, byte[] ciphertext, byte[] tag, byte[]? associatedData = null) =>
            throw new PlatformNotSupportedException();
    }

    public partial class AesManaged
    {
        public override KeySizes[] LegalBlockSizes => base.LegalBlockSizes;

        public override KeySizes[] LegalKeySizes => base.LegalKeySizes;

        public override int FeedbackSize
        {
            get => base.FeedbackSize;
            set => base.FeedbackSize = value;
        }
    }

    public partial class CngKey
    {
        public static CngKey Open(SafeNCryptKeyHandle keyHandle, CngKeyHandleOpenOptions keyHandleOpenOptions) =>
            throw new PlatformNotSupportedException();
    }

    public partial class DES
    {
        public override byte[] Key
        {
            get => base.Key;
            set => base.Key = value;
        }
    }

    public partial class ECDiffieHellmanCng
    {
        public SafeNCryptSecretHandle DeriveSecretAgreementHandle(CngKey otherPartyPublicKey) =>
            throw new PlatformNotSupportedException();

        public SafeNCryptSecretHandle DeriveSecretAgreementHandle(ECDiffieHellmanPublicKey otherPartyPublicKey) =>
            throw new PlatformNotSupportedException();

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public override bool TryExportPkcs8PrivateKey(Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public override byte[] DeriveKeyFromHmac(ECDiffieHellmanPublicKey otherPartyPublicKey, HashAlgorithmName hashAlgorithm, byte[]? hmacKey, byte[]? secretPrepend, byte[]? secretAppend) =>
            throw new PlatformNotSupportedException();

        public byte[] DeriveKeyMaterial(CngKey otherPartyPublicKey) =>
            throw new PlatformNotSupportedException();

        public override byte[] DeriveKeyTls(ECDiffieHellmanPublicKey otherPartyPublicKey, byte[] prfLabel, byte[] prfSeed) =>
            throw new PlatformNotSupportedException();

        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> password, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public override KeySizes[] LegalKeySizes => throw new PlatformNotSupportedException();

        public override int KeySize
        {
            get => throw new PlatformNotSupportedException();
            set => throw new PlatformNotSupportedException();
        }

        public string ToXmlString(ECKeyXmlFormat format) =>
            throw new PlatformNotSupportedException();

        public void FromXmlString(string xmlString, ECKeyXmlFormat format) =>
            throw new PlatformNotSupportedException();

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> password, ReadOnlySpan<byte> source, out int bytesRead) =>
            throw new PlatformNotSupportedException();

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source, out int bytesRead) =>
            throw new PlatformNotSupportedException();

        public override void ImportPkcs8PrivateKey(ReadOnlySpan<byte> source, out int bytesRead) =>
            throw new PlatformNotSupportedException();
    }

    public partial class RC2CryptoServiceProvider
    {
        public override int EffectiveKeySize
        {
            get => throw new PlatformNotSupportedException();
            set => throw new PlatformNotSupportedException();
        }
    }

    public partial class RSACng
    {
        public override bool TryDecrypt(ReadOnlySpan<byte> data, Span<byte> destination, RSAEncryptionPadding padding, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public override bool TryEncrypt(ReadOnlySpan<byte> data, Span<byte> destination, RSAEncryptionPadding padding, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public override bool TryExportPkcs8PrivateKey(Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public override bool TrySignHash(ReadOnlySpan<byte> hash, Span<byte> destination, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public override bool VerifyHash(ReadOnlySpan<byte> hash, ReadOnlySpan<byte> signature, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding) =>
            throw new PlatformNotSupportedException();

        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> password, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> password, ReadOnlySpan<byte> source, out int bytesRead) =>
            throw new PlatformNotSupportedException();

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source, out int bytesRead) =>
            throw new PlatformNotSupportedException();

        public override void ImportPkcs8PrivateKey(ReadOnlySpan<byte> source, out int bytesRead) =>
            throw new PlatformNotSupportedException();
    }

    public partial class SHA1CryptoServiceProvider
    {
        public override void Initialize() => throw new PlatformNotSupportedException();
    }

    public partial class SHA1Managed
    {
        public override void Initialize() => throw new PlatformNotSupportedException();
    }

    public partial class SHA256Managed
    {
        public override void Initialize() => throw new PlatformNotSupportedException();
    }

    public partial class SHA384Managed
    {
        public override void Initialize() => throw new PlatformNotSupportedException();
    }

    public partial class SHA512Managed
    {
        public override void Initialize() => throw new PlatformNotSupportedException();
    }

    public partial class SHA3_384
    {
        public const int HashSizeInBits = 384;
        public const int HashSizeInBytes = 48;

        public static ValueTask<int> HashDataAsync(Stream source, Memory<byte> destination, CancellationToken cancellationToken = default) =>
            new ValueTask<int>(Task.FromException<int>(new PlatformNotSupportedException()));

        public static int HashData(Stream source, Span<byte> destination) =>
            throw new PlatformNotSupportedException();
    }

    public partial class Shake256
    {
        public Shake256 Clone() => throw new PlatformNotSupportedException();

        public byte[] Read(int outputLength) => throw new PlatformNotSupportedException();

        public static ValueTask HashDataAsync(Stream source, Memory<byte> destination, CancellationToken cancellationToken = default) =>
            new ValueTask(Task.FromException(new PlatformNotSupportedException()));

        public static ValueTask<byte[]> HashDataAsync(Stream source, int outputLength, CancellationToken cancellationToken = default) =>
            new ValueTask<byte[]>(Task.FromException<byte[]>(new PlatformNotSupportedException()));

        public static byte[] HashData(Stream source, int outputLength) =>
            throw new PlatformNotSupportedException();

        public static void HashData(Stream source, Span<byte> destination) =>
            throw new PlatformNotSupportedException();
    }

    public partial class TripleDES
    {
        public override byte[] Key
        {
            get => throw new PlatformNotSupportedException();
            set => throw new PlatformNotSupportedException();
        }

        public static new TripleDES? Create(string str) =>
            throw new PlatformNotSupportedException();
    }

    public partial class TripleDESCryptoServiceProvider
    {
        public override byte[] IV
        {
            get => throw new PlatformNotSupportedException();
            set => throw new PlatformNotSupportedException();
        }

        public override byte[] Key
        {
            get => throw new PlatformNotSupportedException();
            set => throw new PlatformNotSupportedException();
        }
    }

    public partial class X25519DiffieHellmanOpenSsl
    {
        public X25519DiffieHellmanOpenSsl(SafeEvpPKeyHandle pkeyHandle) =>
            throw new PlatformNotSupportedException();

        public SafeEvpPKeyHandle DuplicateKeyHandle() =>
            throw new PlatformNotSupportedException();
    }

    namespace X509Certificates
    {
        public partial class SubjectAlternativeNameBuilder
        {
            public void AddRegisteredId(string oid) =>
                throw new PlatformNotSupportedException();
        }

        public partial class X500DistinguishedNameBuilder
        {
            public void Add(Oid oid, string value, UniversalTagNumber? stringEncodingType = null) =>
                throw new PlatformNotSupportedException();

            public void Add(string oid, string value, UniversalTagNumber? stringEncodingType = null) =>
                throw new PlatformNotSupportedException();
        }

        public partial class X509Chain
        {
            public SafeX509ChainHandle SafeHandle => throw new PlatformNotSupportedException();
        }
    }
}
