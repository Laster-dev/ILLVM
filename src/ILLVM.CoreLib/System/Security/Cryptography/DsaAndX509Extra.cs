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
        {
            byte[] sig = CreateSignature(hash.ToArray(), signatureFormat);
            if (sig.Length > destination.Length)
            {
                bytesWritten = 0;
                return false;
            }
            sig.AsSpan().CopyTo(destination);
            bytesWritten = sig.Length;
            return true;
        }

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten)
            => throw new PlatformNotSupportedException("PKCS#8 export is not supported for DSA.");

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten)
            => throw new PlatformNotSupportedException("PKCS#8 export is not supported for DSA.");

        public override bool TryExportPkcs8PrivateKey(Span<byte> destination, out int bytesWritten)
            => throw new PlatformNotSupportedException("PKCS#8 export is not supported for DSA.");

        public override bool TryExportSubjectPublicKeyInfo(Span<byte> destination, out int bytesWritten)
            => throw new PlatformNotSupportedException("SPKI export is not supported for DSA.");

        public virtual bool TrySignData(ReadOnlySpan<byte> data, Span<byte> destination, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat, out int bytesWritten)
        {
            byte[] hash = HashData(data, hashAlgorithm);
            return TryCreateSignature(hash, destination, signatureFormat, out bytesWritten);
        }

        public virtual bool VerifyData(Stream data, byte[] signature, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(signature);
            byte[] hash = HashData(data, hashAlgorithm);
            return VerifySignature(hash, signature, signatureFormat);
        }

        public virtual bool VerifyData(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat)
        {
            byte[] hash = HashData(data, hashAlgorithm);
            return VerifySignature(hash, signature, signatureFormat);
        }

        public virtual bool VerifyData(byte[] data, byte[] signature, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(signature);
            return VerifyData(data, 0, data.Length, signature, hashAlgorithm, signatureFormat);
        }

        public virtual bool VerifyData(byte[] data, int offset, int count, byte[] signature, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(signature);
            ArgumentOutOfRangeException.ThrowIfNegative(offset);
            ArgumentOutOfRangeException.ThrowIfNegative(count);
            if (count > data.Length - offset)
                throw new ArgumentOutOfRangeException(nameof(count));
            byte[] hash = HashData(data.AsSpan(offset, count), hashAlgorithm);
            return VerifySignature(hash, signature, signatureFormat);
        }

        public virtual bool VerifySignature(ReadOnlySpan<byte> rgbHash, ReadOnlySpan<byte> rgbSignature)
            => VerifySignature(rgbHash.ToArray(), rgbSignature.ToArray());

        public virtual bool VerifySignature(ReadOnlySpan<byte> rgbHash, ReadOnlySpan<byte> rgbSignature, DSASignatureFormat signatureFormat)
            => VerifySignature(rgbHash.ToArray(), rgbSignature.ToArray(), signatureFormat);

        public virtual bool VerifySignature(byte[] rgbHash, byte[] rgbSignature, DSASignatureFormat signatureFormat)
        {
            ArgumentNullException.ThrowIfNull(rgbHash);
            ArgumentNullException.ThrowIfNull(rgbSignature);
            if (signatureFormat == DSASignatureFormat.IeeeP1363FixedFieldConcatenation)
                return VerifySignature(rgbHash, rgbSignature);
            if (signatureFormat == DSASignatureFormat.Rfc3279DerSequence)
            {
                byte[]? q = ExportParameters(includePrivateParameters: false).Q;
                int fieldSize = q is { Length: > 0 } ? q.Length : (KeySize <= 1024 ? 20 : 32);
                byte[] ieee = Asn1Helper.ConvertDerToIeeeP1363(rgbSignature, fieldSize);
                return VerifySignature(rgbHash, ieee);
            }
            throw new ArgumentOutOfRangeException(nameof(signatureFormat));
        }

        public virtual byte[] CreateSignature(byte[] rgbHash, DSASignatureFormat signatureFormat)
        {
            ArgumentNullException.ThrowIfNull(rgbHash);
            byte[] ieee = CreateSignature(rgbHash);
            if (signatureFormat == DSASignatureFormat.IeeeP1363FixedFieldConcatenation)
                return ieee;
            if (signatureFormat == DSASignatureFormat.Rfc3279DerSequence)
                return Asn1Helper.ConvertIeeeP1363ToDer(ieee);
            throw new ArgumentOutOfRangeException(nameof(signatureFormat));
        }

        public virtual byte[] SignData(Stream data, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat)
        {
            ArgumentNullException.ThrowIfNull(data);
            byte[] hash = HashData(data, hashAlgorithm);
            return CreateSignature(hash, signatureFormat);
        }

        public virtual byte[] SignData(byte[] data, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat)
        {
            ArgumentNullException.ThrowIfNull(data);
            return SignData(data, 0, data.Length, hashAlgorithm, signatureFormat);
        }

        public virtual byte[] SignData(byte[] data, int offset, int count, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentOutOfRangeException.ThrowIfNegative(offset);
            ArgumentOutOfRangeException.ThrowIfNegative(count);
            if (count > data.Length - offset)
                throw new ArgumentOutOfRangeException(nameof(count));
            byte[] hash = HashData(data.AsSpan(offset, count), hashAlgorithm);
            return CreateSignature(hash, signatureFormat);
        }

        public int GetMaxSignatureSize(DSASignatureFormat signatureFormat)
        {
            byte[]? q = ExportParameters(includePrivateParameters: false).Q;
            int fieldSize = q is { Length: > 0 } ? q.Length : (KeySize <= 1024 ? 20 : 32);
            int ieee = 2 * fieldSize;
            return signatureFormat switch
            {
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation => ieee,
                DSASignatureFormat.Rfc3279DerSequence => ieee + 9,
                _ => throw new ArgumentOutOfRangeException(nameof(signatureFormat))
            };
        }

        public static DSA Create(DSAParameters parameters)
        {
            DSACng dsa = new DSACng();
            dsa.ImportParameters(parameters);
            return dsa;
        }

        public static DSA Create(int keySizeInBits)
            => new DSACng(keySizeInBits);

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

        public CngKey Key => throw new PlatformNotSupportedException("DSACng Key property requires native NCrypt interop.");

        public override KeySizes[] LegalKeySizes => new[] { new KeySizes(512, 1024, 64), new KeySizes(2048, 3072, 1024) };

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, ReadOnlySpan<byte> source, out int bytesRead)
            => throw new PlatformNotSupportedException();

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source, out int bytesRead)
            => throw new PlatformNotSupportedException();
    }

    public sealed partial class DSACryptoServiceProvider
    {
        private static volatile bool s_useMachineKeyStore;

        public DSACryptoServiceProvider(CspParameters parameters)
            => throw new PlatformNotSupportedException("CSP parameter-based DSA key containers require native CryptoAPI interop.");

        public DSACryptoServiceProvider(int dwKeySize, CspParameters parameters)
            => throw new PlatformNotSupportedException("CSP parameter-based DSA key containers require native CryptoAPI interop.");

        public bool VerifyData(byte[] buffer, byte[] signature)
            => VerifyData(buffer, signature, HashAlgorithmName.SHA1);

        public byte[] ExportCspBlob(bool includePrivateParameters)
            => throw new PlatformNotSupportedException("Legacy CryptoAPI DSA CSP blob export is not supported.");

        public byte[] SignData(Stream inputStream)
            => SignData(inputStream, HashAlgorithmName.SHA1);

        public byte[] SignData(byte[] buffer)
            => SignData(buffer, HashAlgorithmName.SHA1);

        public byte[] SignData(byte[] buffer, int offset, int count)
            => SignData(buffer, offset, count, HashAlgorithmName.SHA1);

        public CspKeyContainerInfo CspKeyContainerInfo => throw new PlatformNotSupportedException("Legacy CryptoAPI DSA CSP container info is not supported.");

        public override KeySizes[] LegalKeySizes => new[] { new KeySizes(512, 1024, 64) };

        public static bool UseMachineKeyStore
        {
            get => s_useMachineKeyStore;
            set => s_useMachineKeyStore = value;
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
