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
            => throw new PlatformNotSupportedException();

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten)
            => throw new PlatformNotSupportedException();

        public bool TryExportEncryptedPkcs8PrivateKey(string password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten)
            => throw new PlatformNotSupportedException();

        public override bool TryExportPkcs8PrivateKey(Span<byte> destination, out int bytesWritten)
            => throw new PlatformNotSupportedException();

        public override bool TryExportSubjectPublicKeyInfo(Span<byte> destination, out int bytesWritten)
            => throw new PlatformNotSupportedException();

        public virtual byte[] DeriveRawSecretAgreement(X25519DiffieHellman otherParty)
            => throw new PlatformNotSupportedException();

        public virtual byte[] DeriveRawSecretAgreement(byte[] publicKey)
            => throw new PlatformNotSupportedException();

        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters)
            => throw new PlatformNotSupportedException();

        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters)
            => throw new PlatformNotSupportedException();

        public byte[] ExportEncryptedPkcs8PrivateKey(string password, PbeParameters pbeParameters)
            => throw new PlatformNotSupportedException();

        public override byte[] ExportPkcs8PrivateKey()
            => throw new PlatformNotSupportedException();

        public virtual byte[] ExportPrivateKey()
            => throw new PlatformNotSupportedException();

        public virtual byte[] ExportPublicKey()
            => throw new PlatformNotSupportedException();

        public override byte[] ExportSubjectPublicKeyInfo()
            => throw new PlatformNotSupportedException();

        public static X25519DiffieHellman GenerateKey()
            => throw new PlatformNotSupportedException();

        public static X25519DiffieHellman ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, ReadOnlySpan<byte> source)
            => throw new PlatformNotSupportedException();

        public static X25519DiffieHellman ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source)
            => throw new PlatformNotSupportedException();

        public static X25519DiffieHellman ImportEncryptedPkcs8PrivateKey(string password, byte[] source)
            => throw new PlatformNotSupportedException();

        public static new X25519DiffieHellman ImportFromEncryptedPem(ReadOnlySpan<char> input, ReadOnlySpan<byte> passwordBytes)
            => throw new PlatformNotSupportedException();

        public static new X25519DiffieHellman ImportFromEncryptedPem(ReadOnlySpan<char> input, ReadOnlySpan<char> password)
            => throw new PlatformNotSupportedException();

        public static X25519DiffieHellman ImportFromEncryptedPem(string input, byte[] passwordBytes)
            => throw new PlatformNotSupportedException();

        public static X25519DiffieHellman ImportFromEncryptedPem(string input, string password)
            => throw new PlatformNotSupportedException();

        public static new X25519DiffieHellman ImportFromPem(ReadOnlySpan<char> input)
            => throw new PlatformNotSupportedException();

        public static X25519DiffieHellman ImportFromPem(string input)
            => throw new PlatformNotSupportedException();

        public static X25519DiffieHellman ImportPkcs8PrivateKey(ReadOnlySpan<byte> source)
            => throw new PlatformNotSupportedException();

        public static X25519DiffieHellman ImportPkcs8PrivateKey(byte[] source)
            => throw new PlatformNotSupportedException();

        public static X25519DiffieHellman ImportPrivateKey(ReadOnlySpan<byte> source)
            => throw new PlatformNotSupportedException();

        public static X25519DiffieHellman ImportPrivateKey(byte[] source)
            => throw new PlatformNotSupportedException();

        public static X25519DiffieHellman ImportPublicKey(ReadOnlySpan<byte> source)
            => throw new PlatformNotSupportedException();

        public static X25519DiffieHellman ImportPublicKey(byte[] source)
            => throw new PlatformNotSupportedException();

        public static X25519DiffieHellman ImportSubjectPublicKeyInfo(ReadOnlySpan<byte> source)
            => throw new PlatformNotSupportedException();

        public static X25519DiffieHellman ImportSubjectPublicKeyInfo(byte[] source)
            => throw new PlatformNotSupportedException();

        public override string ExportEncryptedPkcs8PrivateKeyPem(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters)
            => throw new PlatformNotSupportedException();

        public override string ExportEncryptedPkcs8PrivateKeyPem(ReadOnlySpan<char> password, PbeParameters pbeParameters)
            => throw new PlatformNotSupportedException();

        public string ExportEncryptedPkcs8PrivateKeyPem(string password, PbeParameters pbeParameters)
            => throw new PlatformNotSupportedException();

        public override string ExportPkcs8PrivateKeyPem()
            => throw new PlatformNotSupportedException();

        public override string ExportSubjectPublicKeyInfoPem()
            => throw new PlatformNotSupportedException();

        public virtual void DeriveRawSecretAgreement(ReadOnlySpan<byte> publicKey, Span<byte> destination)
            => throw new PlatformNotSupportedException();

        public virtual void DeriveRawSecretAgreement(X25519DiffieHellman otherParty, Span<byte> destination)
            => throw new PlatformNotSupportedException();

        public new void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        public virtual void ExportPrivateKey(Span<byte> destination)
            => throw new PlatformNotSupportedException();

        public virtual void ExportPublicKey(Span<byte> destination)
            => throw new PlatformNotSupportedException();
    }

    public partial class SlhDsa
    {
        public bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten)
            => throw new PlatformNotSupportedException();

        public bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten)
            => throw new PlatformNotSupportedException();

        public bool TryExportEncryptedPkcs8PrivateKey(string password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten)
            => throw new PlatformNotSupportedException();

        public bool TryExportPkcs8PrivateKey(Span<byte> destination, out int bytesWritten)
            => throw new PlatformNotSupportedException();

        public bool TryExportSubjectPublicKeyInfo(Span<byte> destination, out int bytesWritten)
            => throw new PlatformNotSupportedException();

        public bool VerifyData(byte[] data, byte[] signature, byte[] context)
            => throw new PlatformNotSupportedException();

        public bool VerifyPreHash(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature, string hashAlgorithmOid, ReadOnlySpan<byte> context)
            => throw new PlatformNotSupportedException();

        public bool VerifyPreHash(byte[] data, byte[] signature, string hashAlgorithmOid, byte[] context)
            => throw new PlatformNotSupportedException();

        public byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters)
            => throw new PlatformNotSupportedException();

        public byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters)
            => throw new PlatformNotSupportedException();

        public byte[] ExportEncryptedPkcs8PrivateKey(string password, PbeParameters pbeParameters)
            => throw new PlatformNotSupportedException();

        public byte[] ExportPkcs8PrivateKey()
            => throw new PlatformNotSupportedException();

        public byte[] ExportSubjectPublicKeyInfo()
            => throw new PlatformNotSupportedException();

        public byte[] SignData(byte[] data, byte[] context)
            => throw new PlatformNotSupportedException();

        public byte[] SignPreHash(byte[] data, string hashAlgorithmOid, byte[] context)
            => throw new PlatformNotSupportedException();

        public static SlhDsa ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, ReadOnlySpan<byte> source)
            => throw new PlatformNotSupportedException();

        public static SlhDsa ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source)
            => throw new PlatformNotSupportedException();

        public static SlhDsa ImportEncryptedPkcs8PrivateKey(string password, byte[] source)
            => throw new PlatformNotSupportedException();

        public static SlhDsa ImportFromEncryptedPem(ReadOnlySpan<char> input, ReadOnlySpan<byte> passwordBytes)
            => throw new PlatformNotSupportedException();

        public static SlhDsa ImportFromEncryptedPem(ReadOnlySpan<char> input, ReadOnlySpan<char> password)
            => throw new PlatformNotSupportedException();

        public static SlhDsa ImportFromEncryptedPem(string input, byte[] passwordBytes)
            => throw new PlatformNotSupportedException();

        public static SlhDsa ImportFromEncryptedPem(string input, string password)
            => throw new PlatformNotSupportedException();

        public static SlhDsa ImportFromPem(string input)
            => throw new PlatformNotSupportedException();

        public static SlhDsa ImportPkcs8PrivateKey(byte[] source)
            => throw new PlatformNotSupportedException();

        public static SlhDsa ImportSlhDsaPrivateKey(SlhDsaAlgorithm algorithm, byte[] source)
            => throw new PlatformNotSupportedException();

        public static SlhDsa ImportSlhDsaPublicKey(SlhDsaAlgorithm algorithm, byte[] source)
            => throw new PlatformNotSupportedException();

        public static SlhDsa ImportSubjectPublicKeyInfo(byte[] source)
            => throw new PlatformNotSupportedException();

        public string ExportEncryptedPkcs8PrivateKeyPem(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters)
            => throw new PlatformNotSupportedException();

        public string ExportEncryptedPkcs8PrivateKeyPem(ReadOnlySpan<char> password, PbeParameters pbeParameters)
            => throw new PlatformNotSupportedException();

        public string ExportEncryptedPkcs8PrivateKeyPem(string password, PbeParameters pbeParameters)
            => throw new PlatformNotSupportedException();

        public string ExportPkcs8PrivateKeyPem()
            => throw new PlatformNotSupportedException();

        public string ExportSubjectPublicKeyInfoPem()
            => throw new PlatformNotSupportedException();

        public void ExportSlhDsaPrivateKey(Span<byte> destination)
            => throw new PlatformNotSupportedException();

        public void ExportSlhDsaPublicKey(Span<byte> destination)
            => throw new PlatformNotSupportedException();

        public void SignData(ReadOnlySpan<byte> data, Span<byte> destination, ReadOnlySpan<byte> context)
            => throw new PlatformNotSupportedException();

        public void SignPreHash(ReadOnlySpan<byte> data, Span<byte> destination, string hashAlgorithmOid, ReadOnlySpan<byte> context)
            => throw new PlatformNotSupportedException();
    }





    public partial class SlhDsaCng
    {
        public SlhDsaCng(CngKey key)
            : base(SlhDsaAlgorithm.SlhDsaSha2_128s)
            => throw new PlatformNotSupportedException();

        public CngKey GetKey()
            => throw new PlatformNotSupportedException();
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
