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
    public X509Certificate(SerializationInfo info, StreamingContext context) => throw new PlatformNotSupportedException("Binary serialization is not supported.");

    public static X509Certificate CreateFromCertFile(string filename) => new X509Certificate(filename);
    public static X509Certificate CreateFromSignedFile(string filename) => new X509Certificate(filename);

    public virtual string GetIssuerName() => Issuer;
    public virtual string GetName() => Subject;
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
    public X509AuthorityKeyIdentifierExtension(ReadOnlySpan<byte> rawData, bool critical = false)
        : this(rawData.ToArray(), critical)
    {
    }

    public static X509AuthorityKeyIdentifierExtension Create(
        ReadOnlySpan<byte> keyIdentifier,
        X500DistinguishedName? issuerName,
        ReadOnlySpan<byte> serialNumber)
    {
        if (keyIdentifier.IsEmpty && issuerName is null && serialNumber.IsEmpty)
            return new X509AuthorityKeyIdentifierExtension(DerHelper.WrapTlv(0x30, ReadOnlySpan<byte>.Empty), critical: false);

        int total = 0;
        byte[]? keyIdTlv = null;
        byte[]? genNames = null;
        byte[]? serialTlv = null;

        if (!keyIdentifier.IsEmpty)
        {
            keyIdTlv = DerHelper.WrapTlv(0x80, keyIdentifier);
            total += keyIdTlv.Length;
        }
        if (issuerName is not null)
        {
            byte[] dirName = DerHelper.WrapTlv(0xA4, issuerName.RawData);
            genNames = DerHelper.WrapTlv(0xA1, dirName);
            total += genNames.Length;
        }
        if (!serialNumber.IsEmpty)
        {
            serialTlv = DerHelper.WrapTlv(0x82, serialNumber);
            total += serialTlv.Length;
        }

        byte[] inner = new byte[total];
        int offset = 0;
        if (keyIdTlv is not null) { keyIdTlv.CopyTo(inner, offset); offset += keyIdTlv.Length; }
        if (genNames is not null) { genNames.CopyTo(inner, offset); offset += genNames.Length; }
        if (serialTlv is not null) { serialTlv.CopyTo(inner, offset); }
        return new X509AuthorityKeyIdentifierExtension(DerHelper.WrapTlv(0x30, inner), critical: false);
    }

    public static X509AuthorityKeyIdentifierExtension Create(
        byte[]? keyIdentifier,
        X500DistinguishedName? issuerName,
        byte[]? serialNumber) =>
        Create(keyIdentifier.AsSpan(), issuerName, serialNumber.AsSpan());

    public static X509AuthorityKeyIdentifierExtension CreateFromCertificate(
        X509Certificate2 certificate,
        bool includeKeyIdentifier,
        bool includeIssuerAndSerial)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        ReadOnlySpan<byte> keyId = includeKeyIdentifier
            ? SHA1.HashData(certificate.RawData)
            : ReadOnlySpan<byte>.Empty;
        X500DistinguishedName? issuer = includeIssuerAndSerial ? certificate.IssuerName : null;
        byte[]? serial = null;
        if (includeIssuerAndSerial)
        {
            serial = certificate.GetSerialNumber();
            Array.Reverse(serial);
        }
        return Create(keyId, issuer, serial);
    }

    public static X509AuthorityKeyIdentifierExtension CreateFromIssuerNameAndSerialNumber(
        X500DistinguishedName issuerName,
        byte[] serialNumber)
    {
        ArgumentNullException.ThrowIfNull(issuerName);
        ArgumentNullException.ThrowIfNull(serialNumber);
        return CreateFromIssuerNameAndSerialNumber(issuerName, serialNumber.AsSpan());
    }

    public static X509AuthorityKeyIdentifierExtension CreateFromSubjectKeyIdentifier(
        X509SubjectKeyIdentifierExtension subjectKeyIdentifier)
    {
        ArgumentNullException.ThrowIfNull(subjectKeyIdentifier);
        return CreateFromSubjectKeyIdentifier(subjectKeyIdentifier.SubjectKeyIdentifierBytes.Span);
    }

    public static X509AuthorityKeyIdentifierExtension CreateFromSubjectKeyIdentifier(
        byte[] subjectKeyIdentifier)
    {
        ArgumentNullException.ThrowIfNull(subjectKeyIdentifier);
        return CreateFromSubjectKeyIdentifier(subjectKeyIdentifier.AsSpan());
    }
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
    public bool RemoveEntry(ReadOnlySpan<byte> serialNumber)
        => RemoveEntry(serialNumber.ToArray());

    public byte[] Build(
        X500DistinguishedName issuerName,
        X509SignatureGenerator generator,
        BigInteger nextCrlNumber,
        DateTimeOffset nextUpdate,
        HashAlgorithmName hashAlgorithm,
        X509AuthorityKeyIdentifierExtension? authorityKeyIdentifier = null,
        DateTimeOffset? thisUpdate = null)
    {
        byte[]? aki = authorityKeyIdentifier?.KeyIdentifier is { } ki ? ki.ToArray() : null;
        return Build(
            issuerName,
            generator,
            nextCrlNumber,
            thisUpdate ?? DateTimeOffset.UtcNow,
            nextUpdate,
            hashAlgorithm,
            aki);
    }

    public byte[] Build(
        X509Certificate2 issuerCertificate,
        BigInteger nextCrlNumber,
        DateTimeOffset nextUpdate,
        HashAlgorithmName hashAlgorithm,
        RSASignaturePadding? signaturePadding = null,
        DateTimeOffset? thisUpdate = null) => throw new PlatformNotSupportedException("Certificate-keyed CRL signing without an explicit X509SignatureGenerator is not supported.");

    public static CertificateRevocationListBuilder Load(
        ReadOnlySpan<byte> currentCrl,
        out BigInteger nextCrlNumber,
        out int bytesConsumed) => throw new PlatformNotSupportedException("CRL loading with nextCrlNumber extraction is not supported.");

    public static CertificateRevocationListBuilder Load(
        byte[] currentCrl,
        out BigInteger nextCrlNumber)
    {
        ArgumentNullException.ThrowIfNull(currentCrl);
        return Load(currentCrl.AsSpan(), out nextCrlNumber, out _);
    }

    public static CertificateRevocationListBuilder LoadPem(
        ReadOnlySpan<char> currentCrlPem,
        out BigInteger nextCrlNumber) => throw new PlatformNotSupportedException("CRL PEM loading with nextCrlNumber extraction is not supported.");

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
        X509RevocationReason? reason = null)
        => AddEntry(serialNumber.ToArray(), revocationTime, reason);
}

public partial class Pkcs12LoaderLimits
{
    public Pkcs12LoaderLimits(Pkcs12LoaderLimits copyFrom)
    {
        ArgumentNullException.ThrowIfNull(copyFrom);
        _ignorePrivateKeys = copyFrom._ignorePrivateKeys;
        _ignoreEncryptedAuthSafes = copyFrom._ignoreEncryptedAuthSafes;
        _macIterationLimit = copyFrom._macIterationLimit;
        _individualKdfIterationLimit = copyFrom._individualKdfIterationLimit;
        _totalKdfIterationLimit = copyFrom._totalKdfIterationLimit;
        _maxCertificates = copyFrom._maxCertificates;
        _maxKeys = copyFrom._maxKeys;
        _allowDuplicateAttributes = copyFrom._allowDuplicateAttributes;
        _allowDuplicateProperties = copyFrom._allowDuplicateProperties;
        _preserveUnknownAttributes = copyFrom._preserveUnknownAttributes;
        _preserveCertificateAlias = copyFrom._preserveCertificateAlias;
        _preserveKeyName = copyFrom._preserveKeyName;
        _preserveStorageProvider = copyFrom._preserveStorageProvider;
        _preserveUnknownCertificateAttributes = copyFrom._preserveUnknownCertificateAttributes;
        _isReadOnly = false;
    }
}
