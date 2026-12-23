#nullable enable

using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace System.Security.Cryptography
{
    public abstract partial class DSA
    {
        public virtual bool TryCreateSignature(ReadOnlySpan<byte> hash, Span<byte> destination, DSASignatureFormat signatureFormat, out int bytesWritten)
            => throw new PlatformNotSupportedException();

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten)
            => throw new PlatformNotSupportedException();

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten)
            => throw new PlatformNotSupportedException();

        public override bool TryExportPkcs8PrivateKey(Span<byte> destination, out int bytesWritten)
            => throw new PlatformNotSupportedException();

        public override bool TryExportSubjectPublicKeyInfo(Span<byte> destination, out int bytesWritten)
            => throw new PlatformNotSupportedException();

        public virtual bool TrySignData(ReadOnlySpan<byte> data, Span<byte> destination, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat, out int bytesWritten)
            => throw new PlatformNotSupportedException();

        public virtual bool VerifyData(Stream data, byte[] signature, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat)
            => throw new PlatformNotSupportedException();

        public virtual bool VerifyData(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat)
            => throw new PlatformNotSupportedException();

        public virtual bool VerifyData(byte[] data, byte[] signature, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat)
            => throw new PlatformNotSupportedException();

        public virtual bool VerifyData(byte[] data, int offset, int count, byte[] signature, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat)
            => throw new PlatformNotSupportedException();

        public virtual bool VerifySignature(ReadOnlySpan<byte> rgbHash, ReadOnlySpan<byte> rgbSignature)
            => throw new PlatformNotSupportedException();

        public virtual bool VerifySignature(ReadOnlySpan<byte> rgbHash, ReadOnlySpan<byte> rgbSignature, DSASignatureFormat signatureFormat)
            => throw new PlatformNotSupportedException();

        public virtual bool VerifySignature(byte[] rgbHash, byte[] rgbSignature, DSASignatureFormat signatureFormat)
            => throw new PlatformNotSupportedException();

        public virtual byte[] CreateSignature(byte[] rgbHash, DSASignatureFormat signatureFormat)
            => throw new PlatformNotSupportedException();

        public virtual byte[] SignData(Stream data, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat)
            => throw new PlatformNotSupportedException();

        public virtual byte[] SignData(byte[] data, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat)
            => throw new PlatformNotSupportedException();

        public virtual byte[] SignData(byte[] data, int offset, int count, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat)
            => throw new PlatformNotSupportedException();

        public int GetMaxSignatureSize(DSASignatureFormat signatureFormat)
            => throw new PlatformNotSupportedException();

        public static DSA Create(DSAParameters parameters)
            => throw new PlatformNotSupportedException();

        public static DSA Create(int keySizeInBits)
            => throw new PlatformNotSupportedException();

        public override string ToXmlString(bool includePrivateParameters)
            => throw new PlatformNotSupportedException();

        public override void FromXmlString(string xmlString)
            => throw new PlatformNotSupportedException();

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, ReadOnlySpan<byte> source, out int bytesRead)
            => throw new PlatformNotSupportedException();

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source, out int bytesRead)
            => throw new PlatformNotSupportedException();

        public override void ImportFromEncryptedPem(ReadOnlySpan<char> input, ReadOnlySpan<byte> passwordBytes)
            => throw new PlatformNotSupportedException();

        public override void ImportFromEncryptedPem(ReadOnlySpan<char> input, ReadOnlySpan<char> password)
            => throw new PlatformNotSupportedException();

        public override void ImportFromPem(ReadOnlySpan<char> input)
            => throw new PlatformNotSupportedException();

        public override void ImportPkcs8PrivateKey(ReadOnlySpan<byte> source, out int bytesRead)
            => throw new PlatformNotSupportedException();

        public override void ImportSubjectPublicKeyInfo(ReadOnlySpan<byte> source, out int bytesRead)
            => throw new PlatformNotSupportedException();
    }

    public sealed partial class DSACng
    {
        public DSACng(CngKey key)
            => throw new PlatformNotSupportedException();

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten)
            => throw new PlatformNotSupportedException();

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten)
            => throw new PlatformNotSupportedException();

        public override bool TryExportPkcs8PrivateKey(Span<byte> destination, out int bytesWritten)
            => throw new PlatformNotSupportedException();

        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters)
            => throw new PlatformNotSupportedException();

        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters)
            => throw new PlatformNotSupportedException();

        public CngKey Key => throw new PlatformNotSupportedException();

        public override KeySizes[] LegalKeySizes => throw new PlatformNotSupportedException();

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, ReadOnlySpan<byte> source, out int bytesRead)
            => throw new PlatformNotSupportedException();

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source, out int bytesRead)
            => throw new PlatformNotSupportedException();
    }

    public sealed partial class DSACryptoServiceProvider
    {
        public DSACryptoServiceProvider(CspParameters parameters)
            => throw new PlatformNotSupportedException();

        public DSACryptoServiceProvider(int dwKeySize, CspParameters parameters)
            => throw new PlatformNotSupportedException();

        public bool VerifyData(byte[] buffer, byte[] signature)
            => throw new PlatformNotSupportedException();

        public byte[] ExportCspBlob(bool includePrivateParameters)
            => throw new PlatformNotSupportedException();

        public byte[] SignData(Stream inputStream)
            => throw new PlatformNotSupportedException();

        public byte[] SignData(byte[] buffer)
            => throw new PlatformNotSupportedException();

        public byte[] SignData(byte[] buffer, int offset, int count)
            => throw new PlatformNotSupportedException();

        public CspKeyContainerInfo CspKeyContainerInfo => throw new PlatformNotSupportedException();

        public override KeySizes[] LegalKeySizes => throw new PlatformNotSupportedException();

        public static bool UseMachineKeyStore
        {
            get => throw new PlatformNotSupportedException();
            set => throw new PlatformNotSupportedException();
        }

        public void ImportCspBlob(byte[] keyBlob)
            => throw new PlatformNotSupportedException();

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, ReadOnlySpan<byte> source, out int bytesRead)
            => throw new PlatformNotSupportedException();

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source, out int bytesRead)
            => throw new PlatformNotSupportedException();
    }

    public sealed partial class DSAOpenSsl
    {
        public DSAOpenSsl(IntPtr handle)
            => throw new PlatformNotSupportedException();
    }
}

namespace System.Security.Cryptography.X509Certificates
{
    [Flags]
    public enum CertificateRequestLoadOptions
    {
        Default = 0,
        SkipSignatureValidation = 1,
        UnsafeLoadCertificateExtensions = 2
    }

    public static class DSACertificateExtensions
    {
        public static DSA? GetDSAPrivateKey(this X509Certificate2 certificate)
            => throw new PlatformNotSupportedException();

        public static DSA? GetDSAPublicKey(this X509Certificate2 certificate)
            => throw new PlatformNotSupportedException();

        public static X509Certificate2 CopyWithPrivateKey(this X509Certificate2 certificate, DSA privateKey)
            => throw new PlatformNotSupportedException();
    }

    public sealed class Pkcs12LoadLimitExceededException : CryptographicException
    {
        public Pkcs12LoadLimitExceededException(string? message) : base(message) { }
    }
}
