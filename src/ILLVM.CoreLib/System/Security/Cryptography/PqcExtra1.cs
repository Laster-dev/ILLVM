#nullable enable

using System;
using System.Security.Cryptography;

namespace System.Security.Cryptography
{
    public abstract partial class CompositeMLKem
    {
        public bool TryExportDecapsulationKey(Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public bool TryExportEncapsulationKey(Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public bool TryExportEncryptedPkcs8PrivateKey(string password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public bool TryExportPkcs8PrivateKey(Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public bool TryExportSubjectPublicKeyInfo(Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public byte[] Decapsulate(byte[] ciphertext) =>
            throw new PlatformNotSupportedException();

        public byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public byte[] ExportEncryptedPkcs8PrivateKey(string password, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public byte[] ExportPkcs8PrivateKey() =>
            throw new PlatformNotSupportedException();

        public byte[] ExportSubjectPublicKeyInfo() =>
            throw new PlatformNotSupportedException();

        public int ExportDecapsulationKey(Span<byte> destination) =>
            throw new PlatformNotSupportedException();

        public int ExportEncapsulationKey(Span<byte> destination) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLKem ImportDecapsulationKey(CompositeMLKemAlgorithm algorithm, byte[] source) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLKem ImportEncapsulationKey(CompositeMLKemAlgorithm algorithm, byte[] source) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLKem ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> source, ReadOnlySpan<byte> passwordBytes) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLKem ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> source, ReadOnlySpan<byte> passwordBytes) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLKem ImportEncryptedPkcs8PrivateKey(string source, byte[] passwordBytes) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLKem ImportFromEncryptedPem(ReadOnlySpan<char> source, ReadOnlySpan<byte> passwordBytes) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLKem ImportFromEncryptedPem(ReadOnlySpan<char> source, ReadOnlySpan<char> password) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLKem ImportFromEncryptedPem(string source, byte[] passwordBytes) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLKem ImportFromEncryptedPem(string source, string password) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLKem ImportFromPem(ReadOnlySpan<char> source) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLKem ImportFromPem(string source) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLKem ImportPkcs8PrivateKey(ReadOnlySpan<byte> source) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLKem ImportPkcs8PrivateKey(byte[] source) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLKem ImportSubjectPublicKeyInfo(ReadOnlySpan<byte> source) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLKem ImportSubjectPublicKeyInfo(byte[] source) =>
            throw new PlatformNotSupportedException();

        public static bool IsAlgorithmSupported(CompositeMLKemAlgorithm algorithm) =>
            false;

        public string ExportEncryptedPkcs8PrivateKeyPem(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public string ExportEncryptedPkcs8PrivateKeyPem(ReadOnlySpan<char> password, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public string ExportEncryptedPkcs8PrivateKeyPem(string password, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public string ExportPkcs8PrivateKeyPem() =>
            throw new PlatformNotSupportedException();

        public string ExportSubjectPublicKeyInfoPem() =>
            throw new PlatformNotSupportedException();

        public void Encapsulate(out byte[] ciphertext, out byte[] sharedSecret) =>
            throw new PlatformNotSupportedException();
    }

    public sealed partial class CompositeMLKemAlgorithm
    {
        public static CompositeMLKemAlgorithm MLKem1024WithECDiffieHellmanBrainpoolP384r1 =>
            throw new PlatformNotSupportedException();

        public static CompositeMLKemAlgorithm MLKem1024WithECDiffieHellmanP384 =>
            throw new PlatformNotSupportedException();

        public static CompositeMLKemAlgorithm MLKem1024WithECDiffieHellmanP521 =>
            throw new PlatformNotSupportedException();

        public static CompositeMLKemAlgorithm MLKem1024WithRsaOaep3072 =>
            throw new PlatformNotSupportedException();

        public static CompositeMLKemAlgorithm MLKem768WithECDiffieHellmanBrainpoolP256r1 =>
            throw new PlatformNotSupportedException();

        public static CompositeMLKemAlgorithm MLKem768WithECDiffieHellmanP256 =>
            throw new PlatformNotSupportedException();

        public static CompositeMLKemAlgorithm MLKem768WithECDiffieHellmanP384 =>
            throw new PlatformNotSupportedException();

        public static CompositeMLKemAlgorithm MLKem768WithRsaOaep2048 =>
            throw new PlatformNotSupportedException();

        public static CompositeMLKemAlgorithm MLKem768WithRsaOaep3072 =>
            throw new PlatformNotSupportedException();

        public static CompositeMLKemAlgorithm MLKem768WithRsaOaep4096 =>
            throw new PlatformNotSupportedException();
    }

    public sealed partial class CompositeMLKemCng
    {
        public CompositeMLKemCng(CngKey key) =>
            throw new PlatformNotSupportedException();

        public CngKey GetKey() =>
            throw new PlatformNotSupportedException();
    }

    public abstract partial class CompositeMLDsa
    {
        public bool TryExportCompositeMLDsaPrivateKey(Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public bool TryExportCompositeMLDsaPublicKey(Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public bool TryExportEncryptedPkcs8PrivateKey(string password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public bool TryExportPkcs8PrivateKey(Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public bool TryExportSubjectPublicKeyInfo(Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public bool VerifyData(byte[] data, byte[] signature, byte[] context) =>
            throw new PlatformNotSupportedException();

        public byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public byte[] ExportEncryptedPkcs8PrivateKey(string password, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public byte[] ExportPkcs8PrivateKey() =>
            throw new PlatformNotSupportedException();

        public byte[] ExportSubjectPublicKeyInfo() =>
            throw new PlatformNotSupportedException();

        public byte[] SignData(byte[] data, byte[] context) =>
            throw new PlatformNotSupportedException();

        public int ExportCompositeMLDsaPrivateKey(Span<byte> destination) =>
            throw new PlatformNotSupportedException();

        public int ExportCompositeMLDsaPublicKey(Span<byte> destination) =>
            throw new PlatformNotSupportedException();

        public int SignData(ReadOnlySpan<byte> data, Span<byte> destination, ReadOnlySpan<byte> context) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLDsa ImportCompositeMLDsaPrivateKey(CompositeMLDsaAlgorithm algorithm, byte[] source) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLDsa ImportCompositeMLDsaPublicKey(CompositeMLDsaAlgorithm algorithm, byte[] source) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLDsa ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> source, ReadOnlySpan<byte> passwordBytes) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLDsa ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> source, ReadOnlySpan<byte> passwordBytes) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLDsa ImportEncryptedPkcs8PrivateKey(string source, byte[] passwordBytes) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLDsa ImportFromEncryptedPem(ReadOnlySpan<char> source, ReadOnlySpan<byte> passwordBytes) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLDsa ImportFromEncryptedPem(ReadOnlySpan<char> source, ReadOnlySpan<char> password) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLDsa ImportFromEncryptedPem(string source, byte[] passwordBytes) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLDsa ImportFromEncryptedPem(string source, string password) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLDsa ImportFromPem(string source) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLDsa ImportPkcs8PrivateKey(byte[] source) =>
            throw new PlatformNotSupportedException();

        public static CompositeMLDsa ImportSubjectPublicKeyInfo(byte[] source) =>
            throw new PlatformNotSupportedException();

        public static bool IsAlgorithmSupported(CompositeMLDsaAlgorithm algorithm) =>
            false;

        public string ExportEncryptedPkcs8PrivateKeyPem(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public string ExportEncryptedPkcs8PrivateKeyPem(ReadOnlySpan<char> password, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public string ExportEncryptedPkcs8PrivateKeyPem(string password, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public string ExportPkcs8PrivateKeyPem() =>
            throw new PlatformNotSupportedException();

        public string ExportSubjectPublicKeyInfoPem() =>
            throw new PlatformNotSupportedException();
    }

    public sealed partial class CompositeMLDsaCng
    {
        public CompositeMLDsaCng(CngKey key) =>
            throw new PlatformNotSupportedException();

        public CngKey GetKey() =>
            throw new PlatformNotSupportedException();
    }

    public abstract partial class MLKem
    {
        public bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public bool TryExportEncryptedPkcs8PrivateKey(string password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public bool TryExportPkcs8PrivateKey(Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public bool TryExportSubjectPublicKeyInfo(Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public byte[] Decapsulate(byte[] ciphertext) =>
            throw new PlatformNotSupportedException();

        public byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public byte[] ExportEncryptedPkcs8PrivateKey(string password, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public byte[] ExportPkcs8PrivateKey() =>
            throw new PlatformNotSupportedException();

        public byte[] ExportSubjectPublicKeyInfo() =>
            throw new PlatformNotSupportedException();

        public static MLKem ImportDecapsulationKey(MLKemAlgorithm algorithm, byte[] source) =>
            throw new PlatformNotSupportedException();

        public static MLKem ImportEncapsulationKey(MLKemAlgorithm algorithm, byte[] source) =>
            throw new PlatformNotSupportedException();

        public static MLKem ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> source, ReadOnlySpan<byte> passwordBytes) =>
            throw new PlatformNotSupportedException();

        public static MLKem ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> source, ReadOnlySpan<byte> passwordBytes) =>
            throw new PlatformNotSupportedException();

        public static MLKem ImportEncryptedPkcs8PrivateKey(string source, byte[] passwordBytes) =>
            throw new PlatformNotSupportedException();

        public static MLKem ImportFromEncryptedPem(ReadOnlySpan<char> source, ReadOnlySpan<byte> passwordBytes) =>
            throw new PlatformNotSupportedException();

        public static MLKem ImportFromEncryptedPem(ReadOnlySpan<char> source, ReadOnlySpan<char> password) =>
            throw new PlatformNotSupportedException();

        public static MLKem ImportFromEncryptedPem(string source, byte[] passwordBytes) =>
            throw new PlatformNotSupportedException();

        public static MLKem ImportFromEncryptedPem(string source, string password) =>
            throw new PlatformNotSupportedException();

        public static MLKem ImportFromPem(ReadOnlySpan<char> source) =>
            throw new PlatformNotSupportedException();

        public static MLKem ImportFromPem(string source) =>
            throw new PlatformNotSupportedException();

        public static MLKem ImportPkcs8PrivateKey(ReadOnlySpan<byte> source) =>
            throw new PlatformNotSupportedException();

        public static MLKem ImportPkcs8PrivateKey(byte[] source) =>
            throw new PlatformNotSupportedException();

        public static MLKem ImportPrivateSeed(MLKemAlgorithm algorithm, byte[] source) =>
            throw new PlatformNotSupportedException();

        public static MLKem ImportSubjectPublicKeyInfo(ReadOnlySpan<byte> source) =>
            throw new PlatformNotSupportedException();

        public static MLKem ImportSubjectPublicKeyInfo(byte[] source) =>
            throw new PlatformNotSupportedException();

        public string ExportEncryptedPkcs8PrivateKeyPem(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public string ExportEncryptedPkcs8PrivateKeyPem(ReadOnlySpan<char> password, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public string ExportEncryptedPkcs8PrivateKeyPem(string password, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public string ExportPkcs8PrivateKeyPem() =>
            throw new PlatformNotSupportedException();

        public string ExportSubjectPublicKeyInfoPem() =>
            throw new PlatformNotSupportedException();
    }

    public sealed partial class MLKemCng
    {
        public MLKemCng(CngKey key) : base(MLKemAlgorithm.MLKem768) =>
            throw new PlatformNotSupportedException();

        public CngKey GetKey() =>
            throw new PlatformNotSupportedException();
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
        public bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public bool TryExportEncryptedPkcs8PrivateKey(string password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public bool TryExportPkcs8PrivateKey(Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public bool TryExportSubjectPublicKeyInfo(Span<byte> destination, out int bytesWritten) =>
            throw new PlatformNotSupportedException();

        public bool VerifyData(byte[] data, byte[] signature, byte[] context) =>
            throw new PlatformNotSupportedException();

        public bool VerifyMu(byte[] mu, byte[] signature) =>
            throw new PlatformNotSupportedException();

        public bool VerifyPreHash(ReadOnlySpan<byte> hash, ReadOnlySpan<byte> signature, string hashAlgorithmOid, ReadOnlySpan<byte> context) =>
            throw new PlatformNotSupportedException();

        public bool VerifyPreHash(byte[] hash, byte[] signature, string hashAlgorithmOid, byte[] context) =>
            throw new PlatformNotSupportedException();

        public byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public byte[] ExportEncryptedPkcs8PrivateKey(string password, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public byte[] ExportPkcs8PrivateKey() =>
            throw new PlatformNotSupportedException();

        public byte[] ExportSubjectPublicKeyInfo() =>
            throw new PlatformNotSupportedException();

        public byte[] SignData(byte[] data, byte[] context) =>
            throw new PlatformNotSupportedException();

        public byte[] SignMu(byte[] mu) =>
            throw new PlatformNotSupportedException();

        public byte[] SignPreHash(byte[] hash, string hashAlgorithmOid, byte[] context) =>
            throw new PlatformNotSupportedException();

        public void SignPreHash(ReadOnlySpan<byte> hash, Span<byte> destination, string hashAlgorithmOid, ReadOnlySpan<byte> context) =>
            throw new PlatformNotSupportedException();

        public static MLDsa ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> source, ReadOnlySpan<byte> passwordBytes) =>
            throw new PlatformNotSupportedException();

        public static MLDsa ImportEncryptedPkcs8PrivateKey(string source, byte[] passwordBytes) =>
            throw new PlatformNotSupportedException();

        public static MLDsa ImportFromEncryptedPem(ReadOnlySpan<char> source, ReadOnlySpan<byte> passwordBytes) =>
            throw new PlatformNotSupportedException();

        public static MLDsa ImportFromEncryptedPem(ReadOnlySpan<char> source, ReadOnlySpan<char> password) =>
            throw new PlatformNotSupportedException();

        public static MLDsa ImportFromEncryptedPem(string source, byte[] passwordBytes) =>
            throw new PlatformNotSupportedException();

        public static MLDsa ImportFromEncryptedPem(string source, string password) =>
            throw new PlatformNotSupportedException();

        public static MLDsa ImportFromPem(string source) =>
            throw new PlatformNotSupportedException();

        public static MLDsa ImportMLDsaPrivateKey(MLDsaAlgorithm algorithm, byte[] source) =>
            throw new PlatformNotSupportedException();

        public static MLDsa ImportMLDsaPrivateSeed(MLDsaAlgorithm algorithm, ReadOnlySpan<byte> source) =>
            throw new PlatformNotSupportedException();

        public static MLDsa ImportMLDsaPrivateSeed(MLDsaAlgorithm algorithm, byte[] source) =>
            throw new PlatformNotSupportedException();

        public static MLDsa ImportMLDsaPublicKey(MLDsaAlgorithm algorithm, byte[] source) =>
            throw new PlatformNotSupportedException();

        public static MLDsa ImportPkcs8PrivateKey(byte[] source) =>
            throw new PlatformNotSupportedException();

        public static MLDsa ImportSubjectPublicKeyInfo(byte[] source) =>
            throw new PlatformNotSupportedException();

        public string ExportEncryptedPkcs8PrivateKeyPem(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public string ExportEncryptedPkcs8PrivateKeyPem(ReadOnlySpan<char> password, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public string ExportEncryptedPkcs8PrivateKeyPem(string password, PbeParameters pbeParameters) =>
            throw new PlatformNotSupportedException();

        public string ExportPkcs8PrivateKeyPem() =>
            throw new PlatformNotSupportedException();

        public string ExportSubjectPublicKeyInfoPem() =>
            throw new PlatformNotSupportedException();
    }

    public sealed partial class MLDsaCng
    {
        public MLDsaCng(CngKey key) : base(MLDsaAlgorithm.MLDsa65) =>
            throw new PlatformNotSupportedException();

        public CngKey GetKey() =>
            throw new PlatformNotSupportedException();
    }

    public sealed partial class MLDsaOpenSsl
    {
        public MLDsaOpenSsl(SafeEvpPKeyHandle keyHandle) : base(MLDsaAlgorithm.MLDsa65) =>
            throw new PlatformNotSupportedException();

        public SafeEvpPKeyHandle DuplicateKeyHandle() =>
            throw new PlatformNotSupportedException();
    }
}
