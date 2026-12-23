#nullable enable

using System.Numerics;
using System.Runtime.Serialization;

namespace System.Security.Cryptography.X509Certificates;

public partial class X509Certificate2
{
    public CompositeMLDsa? GetCompositeMLDsaPrivateKey() => throw new PlatformNotSupportedException();
    public CompositeMLDsa? GetCompositeMLDsaPublicKey() => throw new PlatformNotSupportedException();
    public CompositeMLKem? GetCompositeMLKemPrivateKey() => throw new PlatformNotSupportedException();
    public CompositeMLKem? GetCompositeMLKemPublicKey() => throw new PlatformNotSupportedException();
    public MLDsa? GetMLDsaPrivateKey() => throw new PlatformNotSupportedException();
    public MLDsa? GetMLDsaPublicKey() => throw new PlatformNotSupportedException();
    public MLKem? GetMLKemPrivateKey() => throw new PlatformNotSupportedException();
    public MLKem? GetMLKemPublicKey() => throw new PlatformNotSupportedException();
    public SlhDsa? GetSlhDsaPrivateKey() => throw new PlatformNotSupportedException();
    public SlhDsa? GetSlhDsaPublicKey() => throw new PlatformNotSupportedException();

    public X509Certificate2 CopyWithPrivateKey(CompositeMLDsa privateKey) => throw new PlatformNotSupportedException();
    public X509Certificate2 CopyWithPrivateKey(CompositeMLKem privateKey) => throw new PlatformNotSupportedException();
    public X509Certificate2 CopyWithPrivateKey(MLDsa privateKey) => throw new PlatformNotSupportedException();
    public X509Certificate2 CopyWithPrivateKey(MLKem privateKey) => throw new PlatformNotSupportedException();
    public X509Certificate2 CopyWithPrivateKey(SlhDsa privateKey) => throw new PlatformNotSupportedException();

    public static X509Certificate2 CreateFromEncryptedPem(
        ReadOnlySpan<char> certPem,
        ReadOnlySpan<char> keyPem,
        ReadOnlySpan<char> password = default) => throw new PlatformNotSupportedException();

    public static X509Certificate2 CreateFromEncryptedPemFile(
        string certPemFilePath,
        ReadOnlySpan<char> password,
        string? keyPemFilePath = null) => throw new PlatformNotSupportedException();
}

public partial class X509Certificate
{
    public X509Certificate(SerializationInfo info, StreamingContext context) => throw new PlatformNotSupportedException();

    public static X509Certificate CreateFromCertFile(string filename) => throw new PlatformNotSupportedException();
    public static X509Certificate CreateFromSignedFile(string filename) => throw new PlatformNotSupportedException();

    public virtual string GetIssuerName() => throw new PlatformNotSupportedException();
    public virtual string GetName() => throw new PlatformNotSupportedException();
}

public partial class CertificateRequest
{
    public CertificateRequest(X500DistinguishedName subjectName, CompositeMLDsa key) => throw new PlatformNotSupportedException();
    public CertificateRequest(X500DistinguishedName subjectName, MLDsa key) => throw new PlatformNotSupportedException();
    public CertificateRequest(X500DistinguishedName subjectName, SlhDsa key) => throw new PlatformNotSupportedException();

    public CertificateRequest(string subjectName, CompositeMLDsa key) => throw new PlatformNotSupportedException();
    public CertificateRequest(string subjectName, MLDsa key) => throw new PlatformNotSupportedException();
    public CertificateRequest(string subjectName, SlhDsa key) => throw new PlatformNotSupportedException();

    public static CertificateRequest LoadSigningRequest(
        ReadOnlySpan<byte> pkcs10,
        HashAlgorithmName signerHashAlgorithm,
        out int bytesConsumed,
        CertificateRequestLoadOptions options = CertificateRequestLoadOptions.Default,
        RSASignaturePadding? signerSignaturePadding = null) => throw new PlatformNotSupportedException();

    public static CertificateRequest LoadSigningRequest(
        byte[] pkcs10,
        HashAlgorithmName signerHashAlgorithm,
        CertificateRequestLoadOptions options = CertificateRequestLoadOptions.Default,
        RSASignaturePadding? signerSignaturePadding = null)
    {
        ArgumentNullException.ThrowIfNull(pkcs10);
        return LoadSigningRequest(pkcs10.AsSpan(), signerHashAlgorithm, out _, options, signerSignaturePadding);
    }

    public static CertificateRequest LoadSigningRequestPem(
        ReadOnlySpan<char> pkcs10Pem,
        HashAlgorithmName signerHashAlgorithm,
        CertificateRequestLoadOptions options = CertificateRequestLoadOptions.Default,
        RSASignaturePadding? signerSignaturePadding = null) => throw new PlatformNotSupportedException();

    public static CertificateRequest LoadSigningRequestPem(
        string pkcs10Pem,
        HashAlgorithmName signerHashAlgorithm,
        CertificateRequestLoadOptions options = CertificateRequestLoadOptions.Default,
        RSASignaturePadding? signerSignaturePadding = null)
    {
        ArgumentNullException.ThrowIfNull(pkcs10Pem);
        return LoadSigningRequestPem(pkcs10Pem.AsSpan(), signerHashAlgorithm, options, signerSignaturePadding);
    }
}

public partial class PublicKey
{
    public PublicKey(CompositeMLDsa key) => throw new PlatformNotSupportedException();
    public PublicKey(MLDsa key) => throw new PlatformNotSupportedException();
    public PublicKey(MLKem key) => throw new PlatformNotSupportedException();
    public PublicKey(SlhDsa key) => throw new PlatformNotSupportedException();

    public CompositeMLDsa? GetCompositeMLDsaPublicKey() => throw new PlatformNotSupportedException();
    public DSA? GetDSAPublicKey() => throw new PlatformNotSupportedException();
    public MLDsa? GetMLDsaPublicKey() => throw new PlatformNotSupportedException();
    public MLKem? GetMLKemPublicKey() => throw new PlatformNotSupportedException();
    public SlhDsa? GetSlhDsaPublicKey() => throw new PlatformNotSupportedException();
}

public partial class X509AuthorityKeyIdentifierExtension
{
    public X509AuthorityKeyIdentifierExtension(ReadOnlySpan<byte> rawData, bool critical = false) => throw new PlatformNotSupportedException();

    public static X509AuthorityKeyIdentifierExtension Create(
        ReadOnlySpan<byte> keyIdentifier,
        X500DistinguishedName? issuerName,
        ReadOnlySpan<byte> serialNumber) => throw new PlatformNotSupportedException();

    public static X509AuthorityKeyIdentifierExtension Create(
        byte[]? keyIdentifier,
        X500DistinguishedName? issuerName,
        byte[]? serialNumber) =>
        Create(keyIdentifier.AsSpan(), issuerName, serialNumber.AsSpan());

    public static X509AuthorityKeyIdentifierExtension CreateFromCertificate(
        X509Certificate2 certificate,
        bool includeKeyIdentifier,
        bool includeIssuerAndSerial) => throw new PlatformNotSupportedException();

    public static X509AuthorityKeyIdentifierExtension CreateFromIssuerNameAndSerialNumber(
        X500DistinguishedName issuerName,
        byte[] serialNumber) => throw new PlatformNotSupportedException();

    public static X509AuthorityKeyIdentifierExtension CreateFromSubjectKeyIdentifier(
        X509SubjectKeyIdentifierExtension subjectKeyIdentifier) => throw new PlatformNotSupportedException();

    public static X509AuthorityKeyIdentifierExtension CreateFromSubjectKeyIdentifier(
        byte[] subjectKeyIdentifier) => throw new PlatformNotSupportedException();
}

public static partial class X509CertificateLoader
{
    public static X509Certificate2 LoadPkcs12(
        ReadOnlySpan<byte> data,
        ReadOnlySpan<char> password,
        X509KeyStorageFlags keyStorageFlags,
        Pkcs12LoaderLimits? loaderLimits) => throw new PlatformNotSupportedException();

    public static X509Certificate2 LoadPkcs12(
        byte[] data,
        string? password,
        X509KeyStorageFlags keyStorageFlags,
        Pkcs12LoaderLimits? loaderLimits)
    {
        ArgumentNullException.ThrowIfNull(data);
        return LoadPkcs12(data.AsSpan(), password.AsSpan(), keyStorageFlags, loaderLimits);
    }

    public static X509Certificate2 LoadPkcs12FromFile(
        string path,
        ReadOnlySpan<char> password,
        X509KeyStorageFlags keyStorageFlags,
        Pkcs12LoaderLimits? loaderLimits) => throw new PlatformNotSupportedException();

    public static X509Certificate2 LoadPkcs12FromFile(
        string path,
        string? password,
        X509KeyStorageFlags keyStorageFlags,
        Pkcs12LoaderLimits? loaderLimits) =>
        LoadPkcs12FromFile(path, password.AsSpan(), keyStorageFlags, loaderLimits);

    public static X509Certificate2Collection LoadPkcs12Collection(
        ReadOnlySpan<byte> data,
        ReadOnlySpan<char> password,
        X509KeyStorageFlags keyStorageFlags,
        Pkcs12LoaderLimits? loaderLimits) => throw new PlatformNotSupportedException();

    public static X509Certificate2Collection LoadPkcs12Collection(
        byte[] data,
        string? password,
        X509KeyStorageFlags keyStorageFlags,
        Pkcs12LoaderLimits? loaderLimits)
    {
        ArgumentNullException.ThrowIfNull(data);
        return LoadPkcs12Collection(data.AsSpan(), password.AsSpan(), keyStorageFlags, loaderLimits);
    }

    public static X509Certificate2Collection LoadPkcs12CollectionFromFile(
        string path,
        ReadOnlySpan<char> password,
        X509KeyStorageFlags keyStorageFlags,
        Pkcs12LoaderLimits? loaderLimits) => throw new PlatformNotSupportedException();

    public static X509Certificate2Collection LoadPkcs12CollectionFromFile(
        string path,
        string? password,
        X509KeyStorageFlags keyStorageFlags,
        Pkcs12LoaderLimits? loaderLimits) =>
        LoadPkcs12CollectionFromFile(path, password.AsSpan(), keyStorageFlags, loaderLimits);
}

public partial class CertificateRevocationListBuilder
{
    public bool RemoveEntry(ReadOnlySpan<byte> serialNumber) => throw new PlatformNotSupportedException();

    public byte[] Build(
        X500DistinguishedName issuerName,
        X509SignatureGenerator generator,
        BigInteger nextCrlNumber,
        DateTimeOffset nextUpdate,
        HashAlgorithmName hashAlgorithm,
        X509AuthorityKeyIdentifierExtension? authorityKeyIdentifier = null,
        DateTimeOffset? thisUpdate = null) => throw new PlatformNotSupportedException();

    public byte[] Build(
        X509Certificate2 issuerCertificate,
        BigInteger nextCrlNumber,
        DateTimeOffset nextUpdate,
        HashAlgorithmName hashAlgorithm,
        RSASignaturePadding? signaturePadding = null,
        DateTimeOffset? thisUpdate = null) => throw new PlatformNotSupportedException();

    public static CertificateRevocationListBuilder Load(
        ReadOnlySpan<byte> currentCrl,
        out BigInteger nextCrlNumber,
        out int bytesConsumed) => throw new PlatformNotSupportedException();

    public static CertificateRevocationListBuilder Load(
        byte[] currentCrl,
        out BigInteger nextCrlNumber)
    {
        ArgumentNullException.ThrowIfNull(currentCrl);
        return Load(currentCrl.AsSpan(), out nextCrlNumber, out _);
    }

    public static CertificateRevocationListBuilder LoadPem(
        ReadOnlySpan<char> currentCrlPem,
        out BigInteger nextCrlNumber) => throw new PlatformNotSupportedException();

    public static CertificateRevocationListBuilder LoadPem(
        string currentCrlPem,
        out BigInteger nextCrlNumber)
    {
        ArgumentNullException.ThrowIfNull(currentCrlPem);
        return LoadPem(currentCrlPem.AsSpan(), out nextCrlNumber);
    }

    public void AddEntry(
        ReadOnlySpan<byte> serialNumber,
        DateTimeOffset? revocationTime = null,
        X509RevocationReason? reason = null) => throw new PlatformNotSupportedException();
}

public partial class Pkcs12LoaderLimits
{
    public Pkcs12LoaderLimits(Pkcs12LoaderLimits copyFrom) => throw new PlatformNotSupportedException();
}
