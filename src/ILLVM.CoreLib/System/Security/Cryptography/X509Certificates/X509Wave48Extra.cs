#nullable enable

using System.IO;
using System.Numerics;
using System.Runtime.Serialization;

namespace System.Security.Cryptography.X509Certificates;

public partial class X509Certificate2
{
    public CompositeMLDsa? GetCompositeMLDsaPrivateKey() => _pqcPrivateKey as CompositeMLDsa;
    public CompositeMLDsa? GetCompositeMLDsaPublicKey() => PublicKey?.GetCompositeMLDsaPublicKey();
    public CompositeMLKem? GetCompositeMLKemPrivateKey() => _pqcPrivateKey as CompositeMLKem;
    public CompositeMLKem? GetCompositeMLKemPublicKey()
    {
        byte[]? spki = PublicKey?.ExportSubjectPublicKeyInfo();
        if (spki is null) return null;
        try
        {
            (string oid, _, _, _) = Pkcs8PbeCodec.DecodeSubjectPublicKeyInfo(spki);
            return oid.StartsWith("1.3.6.1.5.5.7.6.", StringComparison.Ordinal) ||
                   oid.StartsWith("1.3.6.1.4.1.2.267.12.", StringComparison.Ordinal)
                ? CompositeMLKem.ImportSubjectPublicKeyInfo(spki)
                : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
    public MLDsa? GetMLDsaPrivateKey() => _pqcPrivateKey as MLDsa;
    public MLDsa? GetMLDsaPublicKey() => PublicKey?.GetMLDsaPublicKey();
    public MLKem? GetMLKemPrivateKey() => _pqcPrivateKey as MLKem;
    public MLKem? GetMLKemPublicKey() => PublicKey?.GetMLKemPublicKey();
    public SlhDsa? GetSlhDsaPrivateKey() => _pqcPrivateKey as SlhDsa;
    public SlhDsa? GetSlhDsaPublicKey() => PublicKey?.GetSlhDsaPublicKey();

    public X509Certificate2 CopyWithPrivateKey(CompositeMLDsa privateKey)
    {
        ArgumentNullException.ThrowIfNull(privateKey);
        ValidateSpkiMatch(privateKey.ExportSubjectPublicKeyInfo());
        X509Certificate2 copy = new X509Certificate2(RawData);
        copy._pqcPrivateKey = privateKey;
        return copy;
    }
    public X509Certificate2 CopyWithPrivateKey(CompositeMLKem privateKey)
    {
        ArgumentNullException.ThrowIfNull(privateKey);
        ValidateSpkiMatch(privateKey.ExportSubjectPublicKeyInfo());
        X509Certificate2 copy = new X509Certificate2(RawData);
        copy._pqcPrivateKey = privateKey;
        return copy;
    }
    public X509Certificate2 CopyWithPrivateKey(MLDsa privateKey)
    {
        ArgumentNullException.ThrowIfNull(privateKey);
        ValidateSpkiMatch(privateKey.ExportSubjectPublicKeyInfo());
        X509Certificate2 copy = new X509Certificate2(RawData);
        copy._pqcPrivateKey = privateKey;
        return copy;
    }
    public X509Certificate2 CopyWithPrivateKey(MLKem privateKey)
    {
        ArgumentNullException.ThrowIfNull(privateKey);
        ValidateSpkiMatch(privateKey.ExportSubjectPublicKeyInfo());
        X509Certificate2 copy = new X509Certificate2(RawData);
        copy._pqcPrivateKey = privateKey;
        return copy;
    }
    public X509Certificate2 CopyWithPrivateKey(SlhDsa privateKey)
    {
        ArgumentNullException.ThrowIfNull(privateKey);
        ValidateSpkiMatch(privateKey.ExportSubjectPublicKeyInfo());
        X509Certificate2 copy = new X509Certificate2(RawData);
        copy._pqcPrivateKey = privateKey;
        return copy;
    }

    private void ValidateSpkiMatch(byte[] keySpki)
    {
        byte[]? certSpki = PublicKey?.ExportSubjectPublicKeyInfo();
        if (certSpki is null || certSpki.Length == 0)
            return;
        if (!certSpki.AsSpan().SequenceEqual(keySpki))
            throw new ArgumentException("The certificate's public key does not match the provided private key.", "privateKey");
    }

    public static X509Certificate2 CreateFromEncryptedPem(
        ReadOnlySpan<char> certPem,
        ReadOnlySpan<char> keyPem,
        ReadOnlySpan<char> password = default)
    {
        X509Certificate2 cert = X509Certificate2.CreateFromPem(certPem);
        if (!PemEncoding.TryFind(keyPem, out PemFields fields))
            throw new ArgumentException("No PEM-encoded key found.", nameof(keyPem));
        ReadOnlySpan<char> label = keyPem[fields.Label];
        byte[] der = Convert.FromBase64String(keyPem[fields.Base64Data].ToString());
        byte[] pkcs8;
        if (label.SequenceEqual("ENCRYPTED PRIVATE KEY".AsSpan()))
        {
            pkcs8 = Pkcs8PbeCodec.DecryptPrivateKeyInfo(der, password, out _);
        }
        else if (label.SequenceEqual("PRIVATE KEY".AsSpan()))
        {
            pkcs8 = der;
        }
        else
        {
            throw new ArgumentException($"Unsupported PEM key label '{label.ToString()}'.", nameof(keyPem));
        }
        try
        {
            AsymmetricAlgorithm privKey = Pkcs12Codec.ImportPrivateKeyFromPkcs8(pkcs8);
            cert.PrivateKey = privKey;
            return cert;
        }
        finally
        {
            if (!ReferenceEquals(pkcs8, der))
                CryptographicOperations.ZeroMemory(pkcs8);
        }
    }

    public static X509Certificate2 CreateFromEncryptedPemFile(
        string certPemFilePath,
        ReadOnlySpan<char> password,
        string? keyPemFilePath = null)
    {
        ArgumentNullException.ThrowIfNull(certPemFilePath);
        string certPem = File.ReadAllText(certPemFilePath);
        string keyPem = keyPemFilePath is not null ? File.ReadAllText(keyPemFilePath) : certPem;
        return CreateFromEncryptedPem(certPem.AsSpan(), keyPem.AsSpan(), password);
    }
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
    public CertificateRequest(X500DistinguishedName subjectName, CompositeMLDsa key)
        : this(subjectName, new PublicKey(key ?? throw new ArgumentNullException(nameof(key))), HashAlgorithmName.SHA512)
    {
        _pqcKey = key;
    }
    public CertificateRequest(X500DistinguishedName subjectName, MLDsa key)
        : this(subjectName, new PublicKey(key ?? throw new ArgumentNullException(nameof(key))), HashAlgorithmName.SHA512)
    {
        _pqcKey = key;
    }
    public CertificateRequest(X500DistinguishedName subjectName, SlhDsa key)
        : this(subjectName, new PublicKey(key ?? throw new ArgumentNullException(nameof(key))), HashAlgorithmName.SHA512)
    {
        _pqcKey = key;
    }

    public CertificateRequest(string subjectName, CompositeMLDsa key)
        : this(new X500DistinguishedName(subjectName), key)
    {
    }
    public CertificateRequest(string subjectName, MLDsa key)
        : this(new X500DistinguishedName(subjectName), key)
    {
    }
    public CertificateRequest(string subjectName, SlhDsa key)
        : this(new X500DistinguishedName(subjectName), key)
    {
    }

    public static CertificateRequest LoadSigningRequest(
        ReadOnlySpan<byte> pkcs10,
        HashAlgorithmName signerHashAlgorithm,
        out int bytesConsumed,
        CertificateRequestLoadOptions options = CertificateRequestLoadOptions.Default,
        RSASignaturePadding? signerSignaturePadding = null)
    {
        int off = 0;
        ReadOnlySpan<byte> csrSeq = Asn1Helper.ReadTlvExpect(pkcs10, ref off, Asn1Helper.TagSequence);
        bytesConsumed = off;

        int cOff = 0;
        int criStart = cOff;
        ReadOnlySpan<byte> certReqInfo = Asn1Helper.ReadTlvExpect(csrSeq, ref cOff, Asn1Helper.TagSequence);
        ReadOnlySpan<byte> certReqInfoTlv = csrSeq.Slice(criStart, cOff - criStart);
        (string sigOid, _) = Pkcs8PbeCodec.ReadAlgorithmIdentifier(csrSeq, ref cOff);
        byte[] signature = Asn1Helper.ReadBitStringBytes(csrSeq, ref cOff);

        int infoOff = 0;
        _ = Asn1Helper.ReadTlvExpect(certReqInfo, ref infoOff, Asn1Helper.TagInteger); // version 0
        ReadOnlySpan<byte> subjectTlvStart = certReqInfo.Slice(infoOff);
        int subjLenOff = 0;
        _ = Asn1Helper.ReadTlvExpect(subjectTlvStart, ref subjLenOff, Asn1Helper.TagSequence);
        X500DistinguishedName subject = new X500DistinguishedName(subjectTlvStart.Slice(0, subjLenOff).ToArray());
        infoOff += subjLenOff;

        ReadOnlySpan<byte> spkiSlice = certReqInfo.Slice(infoOff);
        (string spkiOid, byte[]? spkiParams, byte[] spkiKeyBytes, _) = Pkcs8PbeCodec.DecodeSubjectPublicKeyInfo(spkiSlice);
        PublicKey pubKey = new PublicKey(
            new Oid(spkiOid),
            new AsnEncodedData(spkiOid, spkiParams ?? Array.Empty<byte>()),
            new AsnEncodedData(spkiOid, spkiKeyBytes));

        if ((options & CertificateRequestLoadOptions.SkipSignatureValidation) == 0)
        {
            VerifyCsrSignature(pubKey, certReqInfoTlv, sigOid, signature, signerHashAlgorithm, signerSignaturePadding);
        }

        return signerSignaturePadding is not null
            ? new CertificateRequest(subject, pubKey, signerHashAlgorithm, signerSignaturePadding)
            : new CertificateRequest(subject, pubKey, signerHashAlgorithm);
    }

    private static void VerifyCsrSignature(
        PublicKey pubKey,
        ReadOnlySpan<byte> certReqInfoTlv,
        string sigOid,
        byte[] signature,
        HashAlgorithmName fallbackHash,
        RSASignaturePadding? fallbackPadding)
    {
        HashAlgorithmName hashAlg = sigOid switch
        {
            "1.2.840.113549.1.1.5" or "1.2.840.10045.4.1" => HashAlgorithmName.SHA1,
            "1.2.840.113549.1.1.11" or "1.2.840.10045.4.3.2" => HashAlgorithmName.SHA256,
            "1.2.840.113549.1.1.12" or "1.2.840.10045.4.3.3" => HashAlgorithmName.SHA384,
            "1.2.840.113549.1.1.13" or "1.2.840.10045.4.3.4" => HashAlgorithmName.SHA512,
            _ => fallbackHash
        };

        bool valid;
        if (string.Equals(pubKey.Oid?.Value, Asn1Helper.OidRsaEncryption, StringComparison.Ordinal))
        {
            using RSA rsa = pubKey.GetRSAPublicKey();
            valid = rsa.VerifyData(certReqInfoTlv, signature, hashAlg, fallbackPadding ?? RSASignaturePadding.Pkcs1);
        }
        else if (string.Equals(pubKey.Oid?.Value, Asn1Helper.OidEcPublicKey, StringComparison.Ordinal))
        {
            using ECDsa ecdsa = pubKey.GetECDsaPublicKey();
            valid = ecdsa.VerifyData(certReqInfoTlv, signature, hashAlg, DSASignatureFormat.Rfc3279DerSequence);
        }
        else if (pubKey.GetMLDsaPublicKey() is MLDsa mldsa)
        {
            using (mldsa)
                valid = mldsa.VerifyData(certReqInfoTlv, signature);
        }
        else if (pubKey.GetSlhDsaPublicKey() is SlhDsa slhdsa)
        {
            using (slhdsa)
                valid = slhdsa.VerifyData(certReqInfoTlv, signature);
        }
        else if (pubKey.GetCompositeMLDsaPublicKey() is CompositeMLDsa comp)
        {
            using (comp)
                valid = comp.VerifyData(certReqInfoTlv, signature);
        }
        else
        {
            throw new CryptographicException($"Unsupported CSR public key algorithm OID '{pubKey.Oid?.Value}'.");
        }

        if (!valid)
            throw new CryptographicException("The PKCS#10 certificate signing request signature is invalid.");
    }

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
        RSASignaturePadding? signerSignaturePadding = null)
    {
        if (!PemEncoding.TryFind(pkcs10Pem, out PemFields fields))
            throw new ArgumentException("No PEM-encoded certificate request found.", nameof(pkcs10Pem));
        ReadOnlySpan<char> label = pkcs10Pem[fields.Label];
        if (!label.SequenceEqual("CERTIFICATE REQUEST".AsSpan()))
            throw new ArgumentException("Expected CERTIFICATE REQUEST PEM block.", nameof(pkcs10Pem));
        byte[] der = Convert.FromBase64String(pkcs10Pem[fields.Base64Data].ToString());
        return LoadSigningRequest(der, signerHashAlgorithm, out _, options, signerSignaturePadding);
    }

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
    public PublicKey(CompositeMLDsa key)
        : this(CreateFromSubjectPublicKeyInfo((key ?? throw new ArgumentNullException(nameof(key))).ExportSubjectPublicKeyInfo(), out _))
    {
    }
    public PublicKey(MLDsa key)
        : this(CreateFromSubjectPublicKeyInfo((key ?? throw new ArgumentNullException(nameof(key))).ExportSubjectPublicKeyInfo(), out _))
    {
    }
    public PublicKey(MLKem key)
        : this(CreateFromSubjectPublicKeyInfo((key ?? throw new ArgumentNullException(nameof(key))).ExportSubjectPublicKeyInfo(), out _))
    {
    }
    public PublicKey(SlhDsa key)
        : this(CreateFromSubjectPublicKeyInfo((key ?? throw new ArgumentNullException(nameof(key))).ExportSubjectPublicKeyInfo(), out _))
    {
    }

    public CompositeMLDsa? GetCompositeMLDsaPublicKey()
    {
        try
        {
            return CompositeMLDsa.ImportSubjectPublicKeyInfo(ExportSubjectPublicKeyInfo());
        }
        catch (CryptographicException)
        {
            return null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
    public DSA? GetDSAPublicKey()
    {
        string? oidVal = Oid?.Value;
        if (!string.Equals(oidVal, Pkcs8PbeCodec.OidDsa, StringComparison.Ordinal))
            return null;
        byte[] spki = Pkcs8PbeCodec.EncodeSubjectPublicKeyInfo(oidVal!, EncodedParameters.RawData, EncodedKeyValue.RawData);
        DSAParameters p = Pkcs8PbeCodec.DecodeDsaSubjectPublicKeyInfo(spki, out _);
        return DSA.Create(p);
    }
    public MLDsa? GetMLDsaPublicKey()
    {
        try
        {
            return MLDsa.ImportSubjectPublicKeyInfo(ExportSubjectPublicKeyInfo());
        }
        catch (CryptographicException)
        {
            return null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
    public MLKem? GetMLKemPublicKey()
    {
        try
        {
            return MLKem.ImportSubjectPublicKeyInfo(ExportSubjectPublicKeyInfo());
        }
        catch (CryptographicException)
        {
            return null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
    public SlhDsa? GetSlhDsaPublicKey()
    {
        try
        {
            return SlhDsa.ImportSubjectPublicKeyInfo(ExportSubjectPublicKeyInfo());
        }
        catch (CryptographicException)
        {
            return null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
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
        Pkcs12LoaderLimits? loaderLimits)
    {
        _ = keyStorageFlags;
        X509Certificate2Collection col = Pkcs12Codec.LoadCollection(data, password, loaderLimits ?? Pkcs12LoaderLimits.Defaults);
        if (col.Count == 0)
            throw new CryptographicException("No certificates found in PKCS#12 archive.");
        return col[0];
    }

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
        Pkcs12LoaderLimits? loaderLimits)
    {
        ArgumentNullException.ThrowIfNull(path);
        return LoadPkcs12(File.ReadAllBytes(path), password, keyStorageFlags, loaderLimits);
    }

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
        Pkcs12LoaderLimits? loaderLimits)
    {
        _ = keyStorageFlags;
        return Pkcs12Codec.LoadCollection(data, password, loaderLimits ?? Pkcs12LoaderLimits.Defaults);
    }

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
        Pkcs12LoaderLimits? loaderLimits)
    {
        ArgumentNullException.ThrowIfNull(path);
        return LoadPkcs12Collection(File.ReadAllBytes(path), password, keyStorageFlags, loaderLimits);
    }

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
        DateTimeOffset? thisUpdate = null)
    {
        ArgumentNullException.ThrowIfNull(issuerCertificate);
        X509SignatureGenerator generator;
        if (issuerCertificate.PrivateKey is RSA rsa)
            generator = X509SignatureGenerator.CreateForRSA(rsa, signaturePadding ?? RSASignaturePadding.Pkcs1);
        else if (issuerCertificate.PrivateKey is ECDsa ecdsa)
            generator = X509SignatureGenerator.CreateForECDsa(ecdsa);
        else
            throw new CryptographicException("Issuer certificate does not have a supported RSA or ECDsa private key.");

        return Build(issuerCertificate.SubjectName, generator, nextCrlNumber, nextUpdate, hashAlgorithm, null, thisUpdate);
    }

    public static CertificateRevocationListBuilder Load(
        ReadOnlySpan<byte> currentCrl,
        out BigInteger nextCrlNumber,
        out int bytesConsumed)
    {
        CertificateRevocationListBuilder builder = Load(currentCrl, out bytesConsumed);
        nextCrlNumber = BigInteger.One;
        int off = 0;
        ReadOnlySpan<byte> crlSeq = Asn1Helper.ReadTlvExpect(currentCrl, ref off, Asn1Helper.TagSequence);
        int cOff = 0;
        ReadOnlySpan<byte> tbs = Asn1Helper.ReadTlvExpect(crlSeq, ref cOff, Asn1Helper.TagSequence);
        int tOff = 0;
        while (tOff < tbs.Length)
        {
            if (!Asn1Helper.TryReadTlv(tbs, ref tOff, out byte tag, out ReadOnlySpan<byte> val))
                break;
            if (tag == 0xA0) // [0] EXPLICIT extensions
            {
                int exSeqOff = 0;
                ReadOnlySpan<byte> exSeq = Asn1Helper.ReadTlvExpect(val, ref exSeqOff, Asn1Helper.TagSequence);
                int eOff = 0;
                while (eOff < exSeq.Length)
                {
                    ReadOnlySpan<byte> ext = Asn1Helper.ReadTlvExpect(exSeq, ref eOff, Asn1Helper.TagSequence);
                    int iOff = 0;
                    string oid = Asn1Helper.ReadOid(ext, ref iOff);
                    if (string.Equals(oid, "2.5.29.20", StringComparison.Ordinal))
                    {
                        if (iOff < ext.Length && ext[iOff] == Asn1Helper.TagBoolean)
                            _ = Asn1Helper.ReadTlvExpect(ext, ref iOff, Asn1Helper.TagBoolean);
                        if (iOff < ext.Length && ext[iOff] == Asn1Helper.TagOctetString)
                        {
                            ReadOnlySpan<byte> oct = Asn1Helper.ReadTlvExpect(ext, ref iOff, Asn1Helper.TagOctetString);
                            int nOff = 0;
                            if (Asn1Helper.TryReadTlv(oct, ref nOff, out byte nTag, out ReadOnlySpan<byte> nVal) && nTag == Asn1Helper.TagInteger)
                            {
                                nextCrlNumber = new BigInteger(nVal.ToArray(), isUnsigned: true, isBigEndian: true) + BigInteger.One;
                                return builder;
                            }
                        }
                        else if (iOff < ext.Length && ext[iOff] == Asn1Helper.TagInteger)
                        {
                            ReadOnlySpan<byte> nVal = Asn1Helper.ReadTlvExpect(ext, ref iOff, Asn1Helper.TagInteger);
                            nextCrlNumber = new BigInteger(nVal.ToArray(), isUnsigned: true, isBigEndian: true) + BigInteger.One;
                            return builder;
                        }
                    }
                }
            }
        }
        return builder;
    }

    public static CertificateRevocationListBuilder Load(
        byte[] currentCrl,
        out BigInteger nextCrlNumber)
    {
        ArgumentNullException.ThrowIfNull(currentCrl);
        return Load(currentCrl.AsSpan(), out nextCrlNumber, out _);
    }

    public static CertificateRevocationListBuilder LoadPem(
        ReadOnlySpan<char> currentCrlPem,
        out BigInteger nextCrlNumber)
    {
        if (!PemEncoding.TryFind(currentCrlPem, out PemFields fields))
            throw new ArgumentException("No PEM-encoded CRL found.", nameof(currentCrlPem));
        ReadOnlySpan<char> label = currentCrlPem[fields.Label];
        if (!label.SequenceEqual("X509 CRL".AsSpan()))
            throw new ArgumentException("Expected X509 CRL PEM block.", nameof(currentCrlPem));
        byte[] der = Convert.FromBase64String(currentCrlPem[fields.Base64Data].ToString());
        return Load(der, out nextCrlNumber, out _);
    }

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
