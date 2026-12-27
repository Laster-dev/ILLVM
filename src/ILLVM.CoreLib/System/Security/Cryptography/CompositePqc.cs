// CompositePqc.cs
#nullable enable

using System;
using System.Text;

namespace System.Security.Cryptography;

internal enum CompositeClassicalSigKind
{
    Unsupported = 0,
    RsaPss = 1,
    RsaPkcs1 = 2,
    ECDsaP256 = 3,
    ECDsaP384 = 4,
    ECDsaP521 = 5,
}

internal enum CompositeClassicalKemKind
{
    Unsupported = 0,
    X25519 = 1,
    EcdhP256 = 2,
    EcdhP384 = 3,
    EcdhP521 = 4,
    RsaOaep = 5,
}

/// <summary>
/// Represents a composite ML-DSA (FIPS 204 + classical signature) algorithm identifier.
/// </summary>
public sealed class CompositeMLDsaAlgorithm : IEquatable<CompositeMLDsaAlgorithm>
{
    public string Name { get; }
    public int MaxSignatureSizeInBytes { get; }
    public int ClassicalPublicKeySizeInBytes { get; }
    public int ClassicalPrivateKeySizeInBytes { get; }
    public int MldsaPublicKeySizeInBytes { get; }
    public int MldsaPrivateKeySizeInBytes { get; }
    public int MldsaSignatureSizeInBytes { get; }
    public int ClassicalSignatureSizeInBytes { get; }

    internal string Oid { get; }
    internal MLDsaAlgorithm MLDsaAlgorithm { get; }
    internal CompositeClassicalSigKind ClassicalKind { get; }
    internal int RsaKeySizeInBits { get; }
    internal HashAlgorithmName PreHashAlgorithm { get; }
    internal bool IsAlgorithmSupportedInternal => ClassicalKind != CompositeClassicalSigKind.Unsupported;

    private CompositeMLDsaAlgorithm(
        string name,
        string oid,
        MLDsaAlgorithm mlDsaAlgorithm,
        CompositeClassicalSigKind classicalKind,
        int rsaKeySizeInBits,
        HashAlgorithmName preHashAlgorithm,
        int classicalPublicKeySize,
        int classicalPrivateKeySize,
        int classicalSignatureSize)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
        Oid = oid;
        MLDsaAlgorithm = mlDsaAlgorithm;
        ClassicalKind = classicalKind;
        RsaKeySizeInBits = rsaKeySizeInBits;
        PreHashAlgorithm = preHashAlgorithm;
        MldsaPublicKeySizeInBytes = mlDsaAlgorithm.PublicKeySizeInBytes;
        MldsaPrivateKeySizeInBytes = mlDsaAlgorithm.PrivateKeySizeInBytes;
        MldsaSignatureSizeInBytes = mlDsaAlgorithm.SignatureSizeInBytes;
        ClassicalPublicKeySizeInBytes = classicalPublicKeySize;
        ClassicalPrivateKeySizeInBytes = classicalPrivateKeySize;
        ClassicalSignatureSizeInBytes = classicalSignatureSize;
        // 32-byte randomizer r || ML-DSA signature || classical signature
        MaxSignatureSizeInBytes = 32 + mlDsaAlgorithm.SignatureSizeInBytes + classicalSignatureSize;
    }

    // ML-DSA-44 composites (IETF draft-ietf-lamps-pq-composite-sigs OIDs 1.3.6.1.5.5.7.6.37..40)
    public static CompositeMLDsaAlgorithm MLDsa44WithRSA2048Pss { get; } =
        new("MLDSA44-RSA2048-PSS", "1.3.6.1.5.5.7.6.37", MLDsaAlgorithm.MLDsa44, CompositeClassicalSigKind.RsaPss, 2048, HashAlgorithmName.SHA256, 270, 1190, 256);

    public static CompositeMLDsaAlgorithm MLDsa44WithRSA2048Pkcs15 { get; } =
        new("MLDSA44-RSA2048-PKCS15", "1.3.6.1.5.5.7.6.38", MLDsaAlgorithm.MLDsa44, CompositeClassicalSigKind.RsaPkcs1, 2048, HashAlgorithmName.SHA256, 270, 1190, 256);

    public static CompositeMLDsaAlgorithm MLDsa44WithEd25519 { get; } =
        new("MLDSA44-Ed25519", "1.3.6.1.5.5.7.6.39", MLDsaAlgorithm.MLDsa44, CompositeClassicalSigKind.Unsupported, 0, HashAlgorithmName.SHA512, 32, 32, 64);

    public static CompositeMLDsaAlgorithm MLDsa44WithECDsaP256 { get; } =
        new("MLDSA44-ECDSA-P256", "1.3.6.1.5.5.7.6.40", MLDsaAlgorithm.MLDsa44, CompositeClassicalSigKind.ECDsaP256, 0, HashAlgorithmName.SHA256, 65, 32, 72);

    // ML-DSA-65 composites (OIDs 1.3.6.1.5.5.7.6.41..48)
    public static CompositeMLDsaAlgorithm MLDsa65WithRSA3072Pss { get; } =
        new("MLDSA65-RSA3072-PSS", "1.3.6.1.5.5.7.6.41", MLDsaAlgorithm.MLDsa65, CompositeClassicalSigKind.RsaPss, 3072, HashAlgorithmName.SHA512, 398, 1766, 384);

    public static CompositeMLDsaAlgorithm MLDsa65WithRSA3072Pkcs15 { get; } =
        new("MLDSA65-RSA3072-PKCS15", "1.3.6.1.5.5.7.6.42", MLDsaAlgorithm.MLDsa65, CompositeClassicalSigKind.RsaPkcs1, 3072, HashAlgorithmName.SHA512, 398, 1766, 384);

    public static CompositeMLDsaAlgorithm MLDsa65WithRSA4096Pss { get; } =
        new("MLDSA65-RSA4096-PSS", "1.3.6.1.5.5.7.6.43", MLDsaAlgorithm.MLDsa65, CompositeClassicalSigKind.RsaPss, 4096, HashAlgorithmName.SHA512, 526, 2342, 512);

    public static CompositeMLDsaAlgorithm MLDsa65WithRSA4096Pkcs15 { get; } =
        new("MLDSA65-RSA4096-PKCS15", "1.3.6.1.5.5.7.6.44", MLDsaAlgorithm.MLDsa65, CompositeClassicalSigKind.RsaPkcs1, 4096, HashAlgorithmName.SHA512, 526, 2342, 512);

    public static CompositeMLDsaAlgorithm MLDsa65WithECDsaP256 { get; } =
        new("MLDSA65-ECDSA-P256", "1.3.6.1.5.5.7.6.45", MLDsaAlgorithm.MLDsa65, CompositeClassicalSigKind.ECDsaP256, 0, HashAlgorithmName.SHA512, 65, 32, 72);

    public static CompositeMLDsaAlgorithm MLDsa65WithECDsaP384 { get; } =
        new("MLDSA65-ECDSA-P384", "1.3.6.1.5.5.7.6.46", MLDsaAlgorithm.MLDsa65, CompositeClassicalSigKind.ECDsaP384, 0, HashAlgorithmName.SHA512, 97, 48, 104);

    public static CompositeMLDsaAlgorithm MLDsa65WithECDsaBrainpoolP256r1 { get; } =
        new("MLDSA65-ECDSA-brainpoolP256r1", "1.3.6.1.5.5.7.6.47", MLDsaAlgorithm.MLDsa65, CompositeClassicalSigKind.Unsupported, 0, HashAlgorithmName.SHA512, 65, 32, 72);

    public static CompositeMLDsaAlgorithm MLDsa65WithEd25519 { get; } =
        new("MLDSA65-Ed25519", "1.3.6.1.5.5.7.6.48", MLDsaAlgorithm.MLDsa65, CompositeClassicalSigKind.Unsupported, 0, HashAlgorithmName.SHA512, 32, 32, 64);

    // ML-DSA-87 composites (OIDs 1.3.6.1.5.5.7.6.49..54)
    public static CompositeMLDsaAlgorithm MLDsa87WithECDsaP384 { get; } =
        new("MLDSA87-ECDSA-P384", "1.3.6.1.5.5.7.6.49", MLDsaAlgorithm.MLDsa87, CompositeClassicalSigKind.ECDsaP384, 0, HashAlgorithmName.SHA512, 97, 48, 104);

    public static CompositeMLDsaAlgorithm MLDsa87WithECDsaBrainpoolP384r1 { get; } =
        new("MLDSA87-ECDSA-brainpoolP384r1", "1.3.6.1.5.5.7.6.50", MLDsaAlgorithm.MLDsa87, CompositeClassicalSigKind.Unsupported, 0, HashAlgorithmName.SHA512, 97, 48, 104);

    public static CompositeMLDsaAlgorithm MLDsa87WithEd448 { get; } =
        new("MLDSA87-Ed448", "1.3.6.1.5.5.7.6.51", MLDsaAlgorithm.MLDsa87, CompositeClassicalSigKind.Unsupported, 0, HashAlgorithmName.SHA512, 57, 57, 114);

    public static CompositeMLDsaAlgorithm MLDsa87WithRSA3072Pss { get; } =
        new("MLDSA87-RSA3072-PSS", "1.3.6.1.5.5.7.6.52", MLDsaAlgorithm.MLDsa87, CompositeClassicalSigKind.RsaPss, 3072, HashAlgorithmName.SHA512, 398, 1766, 384);

    public static CompositeMLDsaAlgorithm MLDsa87WithRSA4096Pss { get; } =
        new("MLDSA87-RSA4096-PSS", "1.3.6.1.5.5.7.6.53", MLDsaAlgorithm.MLDsa87, CompositeClassicalSigKind.RsaPss, 4096, HashAlgorithmName.SHA512, 526, 2342, 512);

    public static CompositeMLDsaAlgorithm MLDsa87WithECDsaP521 { get; } =
        new("MLDSA87-ECDSA-P521", "1.3.6.1.5.5.7.6.54", MLDsaAlgorithm.MLDsa87, CompositeClassicalSigKind.ECDsaP521, 0, HashAlgorithmName.SHA512, 133, 66, 141);

    internal static CompositeMLDsaAlgorithm? TryGetByOid(string oid) => oid switch
    {
        "1.3.6.1.5.5.7.6.37" => MLDsa44WithRSA2048Pss,
        "1.3.6.1.5.5.7.6.38" => MLDsa44WithRSA2048Pkcs15,
        "1.3.6.1.5.5.7.6.39" => MLDsa44WithEd25519,
        "1.3.6.1.5.5.7.6.40" => MLDsa44WithECDsaP256,
        "1.3.6.1.5.5.7.6.41" => MLDsa65WithRSA3072Pss,
        "1.3.6.1.5.5.7.6.42" => MLDsa65WithRSA3072Pkcs15,
        "1.3.6.1.5.5.7.6.43" => MLDsa65WithRSA4096Pss,
        "1.3.6.1.5.5.7.6.44" => MLDsa65WithRSA4096Pkcs15,
        "1.3.6.1.5.5.7.6.45" => MLDsa65WithECDsaP256,
        "1.3.6.1.5.5.7.6.46" => MLDsa65WithECDsaP384,
        "1.3.6.1.5.5.7.6.47" => MLDsa65WithECDsaBrainpoolP256r1,
        "1.3.6.1.5.5.7.6.48" => MLDsa65WithEd25519,
        "1.3.6.1.5.5.7.6.49" => MLDsa87WithECDsaP384,
        "1.3.6.1.5.5.7.6.50" => MLDsa87WithECDsaBrainpoolP384r1,
        "1.3.6.1.5.5.7.6.51" => MLDsa87WithEd448,
        "1.3.6.1.5.5.7.6.52" => MLDsa87WithRSA3072Pss,
        "1.3.6.1.5.5.7.6.53" => MLDsa87WithRSA4096Pss,
        "1.3.6.1.5.5.7.6.54" => MLDsa87WithECDsaP521,
        _ => null,
    };

    public bool Equals(CompositeMLDsaAlgorithm? other) =>
        other is not null && StringComparer.Ordinal.Equals(Name, other.Name);

    public override bool Equals(object? obj) => obj is CompositeMLDsaAlgorithm other && Equals(other);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Name);

    public override string ToString() => Name;

    public static bool operator ==(CompositeMLDsaAlgorithm? left, CompositeMLDsaAlgorithm? right) =>
        Equals(left, right);

    public static bool operator !=(CompositeMLDsaAlgorithm? left, CompositeMLDsaAlgorithm? right) =>
        !Equals(left, right);
}

/// <summary>
/// Abstract base class for composite ML-DSA digital signatures.
/// </summary>
public abstract partial class CompositeMLDsa : IDisposable
{
    public abstract CompositeMLDsaAlgorithm Algorithm { get; }

    public static bool IsSupported => true;

    public static CompositeMLDsa GenerateKey(CompositeMLDsaAlgorithm algorithm)
    {
        ArgumentNullException.ThrowIfNull(algorithm);
        return CompositeMLDsaCng.CreateGenerated(algorithm);
    }

    public static CompositeMLDsa ImportCompositeMLDsaPrivateKey(CompositeMLDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
    {
        ArgumentNullException.ThrowIfNull(algorithm);
        return CompositeMLDsaCng.CreateFromPrivateKey(algorithm, source);
    }

    public static CompositeMLDsa ImportCompositeMLDsaPublicKey(CompositeMLDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
    {
        ArgumentNullException.ThrowIfNull(algorithm);
        return CompositeMLDsaCng.CreateFromPublicKey(algorithm, source);
    }

    public static CompositeMLDsa ImportFromPem(ReadOnlySpan<char> pem)
    {
        return CompositeMLDsaCng.CreateFromPem(pem);
    }

    public static CompositeMLDsa ImportPkcs8PrivateKey(ReadOnlySpan<byte> source)
    {
        return CompositeMLDsaCng.CreateFromPkcs8(source);
    }

    public static CompositeMLDsa ImportSubjectPublicKeyInfo(ReadOnlySpan<byte> source)
    {
        return CompositeMLDsaCng.CreateFromSpki(source);
    }

    public abstract byte[] SignData(ReadOnlySpan<byte> data, ReadOnlySpan<byte> context = default);

    public abstract bool VerifyData(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature, ReadOnlySpan<byte> context = default);

    public abstract byte[] ExportCompositeMLDsaPrivateKey();

    public abstract byte[] ExportCompositeMLDsaPublicKey();

    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
    }
}

/// <summary>
/// Real composite ML-DSA implementation combining NIST FIPS 204 <see cref="MLDsaCore"/>
/// with real classical <see cref="ECDsa"/> (NIST P-256/P-384/P-521) or <see cref="RSA"/> (PSS/PKCS#1 v1.5).
/// </summary>
public sealed partial class CompositeMLDsaCng : CompositeMLDsa
{
    private static readonly byte[] CompositeSigPrefix = Encoding.ASCII.GetBytes("CompositeAlgorithmSignatures2025");

    private readonly CompositeMLDsaAlgorithm _algorithm;
    private readonly byte[] _mlDsaPublicKey;
    private readonly byte[] _classicalPublicKey;
    private byte[]? _mlDsaPrivateKey;
    private byte[]? _classicalPrivateKey;
    private bool _disposed;

    private CompositeMLDsaCng(
        CompositeMLDsaAlgorithm algorithm,
        byte[] mlDsaPublicKey,
        byte[] classicalPublicKey,
        byte[]? mlDsaPrivateKey,
        byte[]? classicalPrivateKey)
    {
        _algorithm = algorithm;
        _mlDsaPublicKey = mlDsaPublicKey;
        _classicalPublicKey = classicalPublicKey;
        _mlDsaPrivateKey = mlDsaPrivateKey;
        _classicalPrivateKey = classicalPrivateKey;
    }

    public override CompositeMLDsaAlgorithm Algorithm
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _algorithm;
        }
    }

    internal static CompositeMLDsaCng CreateGenerated(CompositeMLDsaAlgorithm algorithm)
    {
        EnsureSupported(algorithm);

        MLDsaAlgorithm mlAlg = algorithm.MLDsaAlgorithm;
        byte[] mlSeed = new byte[mlAlg.PrivateSeedSizeInBytes];
        byte[] mlPk = new byte[mlAlg.PublicKeySizeInBytes];
        byte[] mlSk = new byte[mlAlg.PrivateKeySizeInBytes];
        try
        {
            MLDsaCore.KeyGen(mlAlg, mlSeed, mlPk, mlSk);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(mlSeed);
        }

        GenerateClassicalKey(algorithm, out byte[] clPk, out byte[] clSk);
        return new CompositeMLDsaCng(algorithm, mlPk, clPk, mlSk, clSk);
    }

    internal static CompositeMLDsaCng CreateFromPrivateKey(CompositeMLDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
    {
        EnsureSupported(algorithm);

        int mlSkLen = algorithm.MldsaPrivateKeySizeInBytes;
        if (source.Length <= mlSkLen)
            throw new CryptographicException("Invalid composite ML-DSA private key length.");

        byte[] mlSk = source.Slice(0, mlSkLen).ToArray();
        byte[] mlPk = new byte[algorithm.MldsaPublicKeySizeInBytes];
        try
        {
            MLDsaCore.ExtractPkFromSk(algorithm.MLDsaAlgorithm, mlSk, mlPk);
            ImportClassicalPrivateKey(algorithm, source.Slice(mlSkLen), out byte[] clPk, out byte[] clSk);
            return new CompositeMLDsaCng(algorithm, mlPk, clPk, mlSk, clSk);
        }
        catch
        {
            CryptographicOperations.ZeroMemory(mlSk);
            throw;
        }
    }

    internal static CompositeMLDsaCng CreateFromPublicKey(CompositeMLDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
    {
        EnsureSupported(algorithm);

        int mlPkLen = algorithm.MldsaPublicKeySizeInBytes;
        if (source.Length <= mlPkLen)
            throw new CryptographicException("Invalid composite ML-DSA public key length.");

        byte[] mlPk = source.Slice(0, mlPkLen).ToArray();
        byte[] clPk = ValidateClassicalPublicKey(algorithm, source.Slice(mlPkLen));
        return new CompositeMLDsaCng(algorithm, mlPk, clPk, mlDsaPrivateKey: null, classicalPrivateKey: null);
    }

    internal static CompositeMLDsaCng CreateFromPem(ReadOnlySpan<char> pem)
    {
        PemFields fields = PemEncoding.Find(pem);
        ReadOnlySpan<char> label = pem[fields.Label];
        byte[] der = Convert.FromBase64String(pem[fields.Base64Data].ToString());
        try
        {
            if (label.SequenceEqual("PRIVATE KEY".AsSpan()))
                return CreateFromPkcs8(der);

            if (label.SequenceEqual("PUBLIC KEY".AsSpan()))
                return CreateFromSpki(der);

            throw new CryptographicException("Unsupported PEM label for composite ML-DSA key.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(der);
        }
    }

    internal static CompositeMLDsaCng CreateFromPkcs8(ReadOnlySpan<byte> source)
    {
        (string oid, byte[]? algParams, byte[] privBytes, int bytesRead) = Pkcs8PbeCodec.DecodePrivateKeyInfo(source);
        try
        {
            if (bytesRead != source.Length)
                throw new CryptographicException("ASN1 trailing data in PKCS#8 PrivateKeyInfo.");

            if (algParams is not null)
                throw new CryptographicException("Composite ML-DSA AlgorithmIdentifier must not contain parameters.");

            CompositeMLDsaAlgorithm? alg = CompositeMLDsaAlgorithm.TryGetByOid(oid);
            if (alg is null)
                throw new CryptographicException($"Unsupported composite ML-DSA algorithm OID '{oid}'.");

            return CreateFromPrivateKey(alg, privBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(privBytes);
        }
    }

    internal static CompositeMLDsaCng CreateFromSpki(ReadOnlySpan<byte> source)
    {
        (string oid, byte[]? algParams, byte[] pubBytes, int bytesRead) = Pkcs8PbeCodec.DecodeSubjectPublicKeyInfo(source);
        if (bytesRead != source.Length)
            throw new CryptographicException("ASN1 trailing data in SubjectPublicKeyInfo.");

        if (algParams is not null)
            throw new CryptographicException("Composite ML-DSA AlgorithmIdentifier must not contain parameters.");

        CompositeMLDsaAlgorithm? alg = CompositeMLDsaAlgorithm.TryGetByOid(oid);
        if (alg is null)
            throw new CryptographicException($"Unsupported composite ML-DSA algorithm OID '{oid}'.");

        return CreateFromPublicKey(alg, pubBytes);
    }

    public override byte[] SignData(ReadOnlySpan<byte> data, ReadOnlySpan<byte> context = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_mlDsaPrivateKey is null || _classicalPrivateKey is null)
            throw new CryptographicException("Composite ML-DSA instance does not contain a private key.");
        if (context.Length > 255)
            throw new ArgumentOutOfRangeException(nameof(context), "Composite ML-DSA context length must not exceed 255 bytes.");

        byte[] r = new byte[32];
        RandomNumberGenerator.Fill(r);

        byte[] mPrime = BuildCompositeMessage(_algorithm, data, context, r);

        int pqSigLen = _algorithm.MldsaSignatureSizeInBytes;
        byte[] pqSig = new byte[pqSigLen];
        MLDsaCore.SignData(_algorithm.MLDsaAlgorithm, _mlDsaPrivateKey, mPrime, ReadOnlySpan<byte>.Empty, pqSig);

        byte[] clSig = SignClassical(_algorithm, _classicalPrivateKey, mPrime);

        byte[] result = new byte[32 + pqSig.Length + clSig.Length];
        Buffer.BlockCopy(r, 0, result, 0, 32);
        Buffer.BlockCopy(pqSig, 0, result, 32, pqSig.Length);
        Buffer.BlockCopy(clSig, 0, result, 32 + pqSig.Length, clSig.Length);
        return result;
    }

    public override bool VerifyData(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature, ReadOnlySpan<byte> context = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (context.Length > 255)
            throw new ArgumentOutOfRangeException(nameof(context), "Composite ML-DSA context length must not exceed 255 bytes.");

        int pqSigLen = _algorithm.MldsaSignatureSizeInBytes;
        if (signature.Length <= 32 + pqSigLen)
            return false;

        ReadOnlySpan<byte> r = signature.Slice(0, 32);
        ReadOnlySpan<byte> pqSig = signature.Slice(32, pqSigLen);
        ReadOnlySpan<byte> clSig = signature.Slice(32 + pqSigLen);

        byte[] mPrime = BuildCompositeMessage(_algorithm, data, context, r);

        bool pqOk = MLDsaCore.VerifyData(_algorithm.MLDsaAlgorithm, _mlDsaPublicKey, mPrime, ReadOnlySpan<byte>.Empty, pqSig);
        bool clOk = VerifyClassical(_algorithm, _classicalPublicKey, mPrime, clSig);
        return pqOk & clOk;
    }

    public override byte[] ExportCompositeMLDsaPrivateKey()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_mlDsaPrivateKey is null || _classicalPrivateKey is null)
            throw new CryptographicException("Composite ML-DSA instance does not contain a private key.");

        byte[] combined = new byte[_mlDsaPrivateKey.Length + _classicalPrivateKey.Length];
        Buffer.BlockCopy(_mlDsaPrivateKey, 0, combined, 0, _mlDsaPrivateKey.Length);
        Buffer.BlockCopy(_classicalPrivateKey, 0, combined, _mlDsaPrivateKey.Length, _classicalPrivateKey.Length);
        return combined;
    }

    public override byte[] ExportCompositeMLDsaPublicKey()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        byte[] combined = new byte[_mlDsaPublicKey.Length + _classicalPublicKey.Length];
        Buffer.BlockCopy(_mlDsaPublicKey, 0, combined, 0, _mlDsaPublicKey.Length);
        Buffer.BlockCopy(_classicalPublicKey, 0, combined, _mlDsaPublicKey.Length, _classicalPublicKey.Length);
        return combined;
    }

    protected override void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (disposing)
            {
                if (_mlDsaPrivateKey is not null)
                {
                    CryptographicOperations.ZeroMemory(_mlDsaPrivateKey);
                    _mlDsaPrivateKey = null;
                }

                if (_classicalPrivateKey is not null)
                {
                    CryptographicOperations.ZeroMemory(_classicalPrivateKey);
                    _classicalPrivateKey = null;
                }
            }

            _disposed = true;
        }

        base.Dispose(disposing);
    }

    private static void EnsureSupported(CompositeMLDsaAlgorithm algorithm)
    {
        if (!algorithm.IsAlgorithmSupportedInternal)
            throw new CryptographicException($"Composite ML-DSA algorithm '{algorithm.Name}' is not supported on this platform.");
    }

    private static byte[] BuildCompositeMessage(
        CompositeMLDsaAlgorithm algorithm,
        ReadOnlySpan<byte> data,
        ReadOnlySpan<byte> context,
        ReadOnlySpan<byte> r)
    {
        byte[] domain = Asn1Helper.EncodeOid(algorithm.Oid);
        byte[] preHash = CryptographicOperations.HashData(algorithm.PreHashAlgorithm, data);

        byte[] mPrime = new byte[CompositeSigPrefix.Length + domain.Length + 1 + context.Length + r.Length + preHash.Length];
        int pos = 0;
        Buffer.BlockCopy(CompositeSigPrefix, 0, mPrime, pos, CompositeSigPrefix.Length);
        pos += CompositeSigPrefix.Length;
        Buffer.BlockCopy(domain, 0, mPrime, pos, domain.Length);
        pos += domain.Length;
        mPrime[pos++] = (byte)context.Length;
        context.CopyTo(mPrime.AsSpan(pos));
        pos += context.Length;
        r.CopyTo(mPrime.AsSpan(pos));
        pos += r.Length;
        Buffer.BlockCopy(preHash, 0, mPrime, pos, preHash.Length);
        return mPrime;
    }

    private static void GenerateClassicalKey(CompositeMLDsaAlgorithm algorithm, out byte[] clPk, out byte[] clSk)
    {
        switch (algorithm.ClassicalKind)
        {
            case CompositeClassicalSigKind.RsaPss:
            case CompositeClassicalSigKind.RsaPkcs1:
            {
                using RSA rsa = RSA.Create(algorithm.RsaKeySizeInBits);
                clPk = rsa.ExportRSAPublicKey();
                clSk = rsa.ExportRSAPrivateKey();
                return;
            }
            case CompositeClassicalSigKind.ECDsaP256:
            case CompositeClassicalSigKind.ECDsaP384:
            case CompositeClassicalSigKind.ECDsaP521:
            {
                ECCurve curve = CompositeEcHelpers.ResolveCurve(algorithm.ClassicalKind, out int coordSize);
                using ECDsa ecdsa = ECDsa.Create(curve);
                ECParameters p = ecdsa.ExportParameters(true);
                clPk = CompositeEcHelpers.EncodeUncompressedPoint(p.Q, coordSize);
                clSk = CompositeEcHelpers.RightAlign(p.D!, coordSize);
                if (p.D is not null) CryptographicOperations.ZeroMemory(p.D);
                return;
            }
            default:
                throw new CryptographicException($"Unsupported composite classical signature kind for '{algorithm.Name}'.");
        }
    }

    private static void ImportClassicalPrivateKey(
        CompositeMLDsaAlgorithm algorithm,
        ReadOnlySpan<byte> clSkSpan,
        out byte[] clPk,
        out byte[] clSk)
    {
        switch (algorithm.ClassicalKind)
        {
            case CompositeClassicalSigKind.RsaPss:
            case CompositeClassicalSigKind.RsaPkcs1:
            {
                using RSA rsa = RSA.Create();
                rsa.ImportRSAPrivateKey(clSkSpan, out int bytesRead);
                if (bytesRead != clSkSpan.Length || rsa.KeySize != algorithm.RsaKeySizeInBits)
                    throw new CryptographicException("Invalid RSA classical private key for composite ML-DSA.");
                clPk = rsa.ExportRSAPublicKey();
                clSk = clSkSpan.ToArray();
                return;
            }
            case CompositeClassicalSigKind.ECDsaP256:
            case CompositeClassicalSigKind.ECDsaP384:
            case CompositeClassicalSigKind.ECDsaP521:
            {
                ECCurve curve = CompositeEcHelpers.ResolveCurve(algorithm.ClassicalKind, out int coordSize);
                if (clSkSpan.Length != coordSize)
                    throw new CryptographicException($"Invalid ECDSA private key length: expected {coordSize} bytes.");
                ECParameters p = new ECParameters { Curve = curve, D = clSkSpan.ToArray() };
                try
                {
                    using ECDsa ecdsa = ECDsa.Create(p);
                    ECParameters pub = ecdsa.ExportParameters(false);
                    clPk = CompositeEcHelpers.EncodeUncompressedPoint(pub.Q, coordSize);
                    clSk = clSkSpan.ToArray();
                    return;
                }
                finally
                {
                    if (p.D is not null) CryptographicOperations.ZeroMemory(p.D);
                }
            }
            default:
                throw new CryptographicException($"Unsupported composite classical signature kind for '{algorithm.Name}'.");
        }
    }

    private static byte[] ValidateClassicalPublicKey(CompositeMLDsaAlgorithm algorithm, ReadOnlySpan<byte> clPkSpan)
    {
        switch (algorithm.ClassicalKind)
        {
            case CompositeClassicalSigKind.RsaPss:
            case CompositeClassicalSigKind.RsaPkcs1:
            {
                using RSA rsa = RSA.Create();
                rsa.ImportRSAPublicKey(clPkSpan, out int bytesRead);
                if (bytesRead != clPkSpan.Length || rsa.KeySize != algorithm.RsaKeySizeInBits)
                    throw new CryptographicException("Invalid RSA classical public key for composite ML-DSA.");
                return clPkSpan.ToArray();
            }
            case CompositeClassicalSigKind.ECDsaP256:
            case CompositeClassicalSigKind.ECDsaP384:
            case CompositeClassicalSigKind.ECDsaP521:
            {
                ECCurve curve = CompositeEcHelpers.ResolveCurve(algorithm.ClassicalKind, out int coordSize);
                ECParameters p = CompositeEcHelpers.DecodeUncompressedPoint(curve, clPkSpan, coordSize);
                using ECDsa ecdsa = ECDsa.Create(p);
                return clPkSpan.ToArray();
            }
            default:
                throw new CryptographicException($"Unsupported composite classical signature kind for '{algorithm.Name}'.");
        }
    }

    private static byte[] SignClassical(CompositeMLDsaAlgorithm algorithm, byte[] clSk, byte[] mPrime)
    {
        switch (algorithm.ClassicalKind)
        {
            case CompositeClassicalSigKind.RsaPss:
            case CompositeClassicalSigKind.RsaPkcs1:
            {
                RSASignaturePadding padding = algorithm.ClassicalKind == CompositeClassicalSigKind.RsaPss
                    ? RSASignaturePadding.Pss
                    : RSASignaturePadding.Pkcs1;
                using RSA rsa = RSA.Create();
                rsa.ImportRSAPrivateKey(clSk, out _);
                return rsa.SignData(mPrime, algorithm.PreHashAlgorithm, padding);
            }
            case CompositeClassicalSigKind.ECDsaP256:
            case CompositeClassicalSigKind.ECDsaP384:
            case CompositeClassicalSigKind.ECDsaP521:
            {
                ECCurve curve = CompositeEcHelpers.ResolveCurve(algorithm.ClassicalKind, out _);
                ECParameters p = new ECParameters { Curve = curve, D = (byte[])clSk.Clone() };
                try
                {
                    using ECDsa ecdsa = ECDsa.Create(p);
                    byte[] ieeeSig = ecdsa.SignData(mPrime, algorithm.PreHashAlgorithm);
                    return Asn1Helper.ConvertIeeeP1363ToDer(ieeeSig);
                }
                finally
                {
                    if (p.D is not null) CryptographicOperations.ZeroMemory(p.D);
                }
            }
            default:
                throw new CryptographicException($"Unsupported composite classical signature kind for '{algorithm.Name}'.");
        }
    }

    private static bool VerifyClassical(CompositeMLDsaAlgorithm algorithm, byte[] clPk, byte[] mPrime, ReadOnlySpan<byte> clSig)
    {
        try
        {
            switch (algorithm.ClassicalKind)
            {
                case CompositeClassicalSigKind.RsaPss:
                case CompositeClassicalSigKind.RsaPkcs1:
                {
                    RSASignaturePadding padding = algorithm.ClassicalKind == CompositeClassicalSigKind.RsaPss
                        ? RSASignaturePadding.Pss
                        : RSASignaturePadding.Pkcs1;
                    using RSA rsa = RSA.Create();
                    rsa.ImportRSAPublicKey(clPk, out _);
                    return rsa.VerifyData(mPrime, clSig, algorithm.PreHashAlgorithm, padding);
                }
                case CompositeClassicalSigKind.ECDsaP256:
                case CompositeClassicalSigKind.ECDsaP384:
                case CompositeClassicalSigKind.ECDsaP521:
                {
                    ECCurve curve = CompositeEcHelpers.ResolveCurve(algorithm.ClassicalKind, out int coordSize);
                    ECParameters p = CompositeEcHelpers.DecodeUncompressedPoint(curve, clPk, coordSize);
                    byte[] ieeeSig = Asn1Helper.ConvertDerToIeeeP1363(clSig.ToArray(), coordSize);
                    using ECDsa ecdsa = ECDsa.Create(p);
                    return ecdsa.VerifyData(mPrime, ieeeSig, algorithm.PreHashAlgorithm);
                }
                default:
                    return false;
            }
        }
        catch (CryptographicException)
        {
            return false;
        }
    }
}

/// <summary>
/// Represents a composite ML-KEM (FIPS 203 + classical KEM) algorithm identifier.
/// </summary>
public sealed partial class CompositeMLKemAlgorithm : IEquatable<CompositeMLKemAlgorithm>
{
    public string Name { get; }
    public int EncapsulationKeySizeInBytes { get; }
    public int DecapsulationKeySizeInBytes { get; }
    public int CiphertextSizeInBytes { get; }
    public int SharedSecretSizeInBytes { get; }

    internal string Oid { get; }
    internal MLKemAlgorithm MLKemAlgorithm { get; }
    internal CompositeClassicalKemKind ClassicalKind { get; }
    internal int RsaKeySizeInBits { get; }
    internal int ClassicalCiphertextSizeInBytes { get; }
    internal bool IsAlgorithmSupportedInternal => ClassicalKind != CompositeClassicalKemKind.Unsupported;

    private CompositeMLKemAlgorithm(
        string name,
        string oid,
        MLKemAlgorithm mlKemAlgorithm,
        CompositeClassicalKemKind classicalKind,
        int rsaKeySizeInBits,
        int classicalPublicKeySize,
        int classicalPrivateKeySize,
        int classicalCiphertextSize)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
        Oid = oid;
        MLKemAlgorithm = mlKemAlgorithm;
        ClassicalKind = classicalKind;
        RsaKeySizeInBits = rsaKeySizeInBits;
        ClassicalCiphertextSizeInBytes = classicalCiphertextSize;
        EncapsulationKeySizeInBytes = mlKemAlgorithm.EncapsulationKeySizeInBytes + classicalPublicKeySize;
        DecapsulationKeySizeInBytes = mlKemAlgorithm.DecapsulationKeySizeInBytes + classicalPrivateKeySize;
        CiphertextSizeInBytes = mlKemAlgorithm.CiphertextSizeInBytes + classicalCiphertextSize;
        SharedSecretSizeInBytes = 32;
    }

    // ML-KEM-768 composites (IETF draft-ietf-lamps-pq-composite-kem OIDs 1.3.6.1.5.5.7.6.55..61)
    public static CompositeMLKemAlgorithm MLKem768WithRSA2048 { get; } =
        new("MLKEM768-RSA2048", "1.3.6.1.5.5.7.6.55", MLKemAlgorithm.MLKem768, CompositeClassicalKemKind.RsaOaep, 2048, 270, 1190, 256);

    public static CompositeMLKemAlgorithm MLKem768WithRSA3072 { get; } =
        new("MLKEM768-RSA3072", "1.3.6.1.5.5.7.6.56", MLKemAlgorithm.MLKem768, CompositeClassicalKemKind.RsaOaep, 3072, 398, 1766, 384);

    public static CompositeMLKemAlgorithm MLKem768WithRSA4096 { get; } =
        new("MLKEM768-RSA4096", "1.3.6.1.5.5.7.6.57", MLKemAlgorithm.MLKem768, CompositeClassicalKemKind.RsaOaep, 4096, 526, 2342, 512);

    public static CompositeMLKemAlgorithm MLKem768WithX25519 { get; } =
        new("MLKEM768-X25519", "1.3.6.1.5.5.7.6.58", MLKemAlgorithm.MLKem768, CompositeClassicalKemKind.X25519, 0, 32, 32, 32);

    public static CompositeMLKemAlgorithm MLKem768WithP256 { get; } =
        new("MLKEM768-P256", "1.3.6.1.5.5.7.6.59", MLKemAlgorithm.MLKem768, CompositeClassicalKemKind.EcdhP256, 0, 65, 32, 65);

    internal static CompositeMLKemAlgorithm MLKem768WithP384Instance { get; } =
        new("MLKEM768-P384", "1.3.6.1.5.5.7.6.60", MLKemAlgorithm.MLKem768, CompositeClassicalKemKind.EcdhP384, 0, 97, 48, 97);

    internal static CompositeMLKemAlgorithm MLKem768WithBrainpoolP256r1Instance { get; } =
        new("MLKEM768-brainpoolP256r1", "1.3.6.1.5.5.7.6.61", MLKemAlgorithm.MLKem768, CompositeClassicalKemKind.Unsupported, 0, 65, 32, 65);

    // ML-KEM-1024 composites (OIDs 1.3.6.1.5.5.7.6.62..66)
    internal static CompositeMLKemAlgorithm MLKem1024WithRSA3072Instance { get; } =
        new("MLKEM1024-RSA3072", "1.3.6.1.5.5.7.6.62", MLKemAlgorithm.MLKem1024, CompositeClassicalKemKind.RsaOaep, 3072, 398, 1766, 384);

    public static CompositeMLKemAlgorithm MLKem1024WithP384 { get; } =
        new("MLKEM1024-P384", "1.3.6.1.5.5.7.6.63", MLKemAlgorithm.MLKem1024, CompositeClassicalKemKind.EcdhP384, 0, 97, 48, 97);

    internal static CompositeMLKemAlgorithm MLKem1024WithBrainpoolP384r1Instance { get; } =
        new("MLKEM1024-brainpoolP384r1", "1.3.6.1.5.5.7.6.64", MLKemAlgorithm.MLKem1024, CompositeClassicalKemKind.Unsupported, 0, 97, 48, 97);

    public static CompositeMLKemAlgorithm MLKem1024WithX448 { get; } =
        new("MLKEM1024-X448", "1.3.6.1.5.5.7.6.65", MLKemAlgorithm.MLKem1024, CompositeClassicalKemKind.Unsupported, 0, 56, 56, 56);

    public static CompositeMLKemAlgorithm MLKem1024WithP521 { get; } =
        new("MLKEM1024-P521", "1.3.6.1.5.5.7.6.66", MLKemAlgorithm.MLKem1024, CompositeClassicalKemKind.EcdhP521, 0, 133, 66, 133);

    internal static CompositeMLKemAlgorithm? TryGetByOid(string oid) => oid switch
    {
        "1.3.6.1.5.5.7.6.55" => MLKem768WithRSA2048,
        "1.3.6.1.5.5.7.6.56" => MLKem768WithRSA3072,
        "1.3.6.1.5.5.7.6.57" => MLKem768WithRSA4096,
        "1.3.6.1.5.5.7.6.58" => MLKem768WithX25519,
        "1.3.6.1.5.5.7.6.59" => MLKem768WithP256,
        "1.3.6.1.5.5.7.6.60" => MLKem768WithP384Instance,
        "1.3.6.1.5.5.7.6.61" => MLKem768WithBrainpoolP256r1Instance,
        "1.3.6.1.5.5.7.6.62" => MLKem1024WithRSA3072Instance,
        "1.3.6.1.5.5.7.6.63" => MLKem1024WithP384,
        "1.3.6.1.5.5.7.6.64" => MLKem1024WithBrainpoolP384r1Instance,
        "1.3.6.1.5.5.7.6.65" => MLKem1024WithX448,
        "1.3.6.1.5.5.7.6.66" => MLKem1024WithP521,
        _ => null,
    };

    public bool Equals(CompositeMLKemAlgorithm? other) =>
        other is not null && StringComparer.Ordinal.Equals(Name, other.Name);

    public override bool Equals(object? obj) => obj is CompositeMLKemAlgorithm other && Equals(other);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Name);

    public override string ToString() => Name;

    public static bool operator ==(CompositeMLKemAlgorithm? left, CompositeMLKemAlgorithm? right) =>
        Equals(left, right);

    public static bool operator !=(CompositeMLKemAlgorithm? left, CompositeMLKemAlgorithm? right) =>
        !Equals(left, right);
}

/// <summary>
/// Abstract base class for composite ML-KEM key encapsulation mechanisms.
/// </summary>
public abstract partial class CompositeMLKem : IDisposable
{
    public abstract CompositeMLKemAlgorithm Algorithm { get; }

    public static bool IsSupported => true;

    public static CompositeMLKem GenerateKey(CompositeMLKemAlgorithm algorithm)
    {
        ArgumentNullException.ThrowIfNull(algorithm);
        return CompositeMLKemCng.CreateGenerated(algorithm);
    }

    public static CompositeMLKem ImportEncapsulationKey(CompositeMLKemAlgorithm algorithm, ReadOnlySpan<byte> source)
    {
        ArgumentNullException.ThrowIfNull(algorithm);
        return CompositeMLKemCng.CreateFromEncapsulationKey(algorithm, source);
    }

    public static CompositeMLKem ImportDecapsulationKey(CompositeMLKemAlgorithm algorithm, ReadOnlySpan<byte> source)
    {
        ArgumentNullException.ThrowIfNull(algorithm);
        return CompositeMLKemCng.CreateFromDecapsulationKey(algorithm, source);
    }

    public abstract void Encapsulate(Span<byte> ciphertext, Span<byte> sharedSecret);

    public abstract void Decapsulate(ReadOnlySpan<byte> ciphertext, Span<byte> sharedSecret);

    public abstract byte[] ExportEncapsulationKey();

    public abstract byte[] ExportDecapsulationKey();

    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
    }
}

/// <summary>
/// Real composite ML-KEM implementation combining NIST FIPS 203 <see cref="MLKemCore"/>
/// with real classical X25519 / ECDH (NIST P-256/P-384/P-521) / RSA-OAEP-SHA256 and a SHA3-256 combiner.
/// </summary>
public sealed partial class CompositeMLKemCng : CompositeMLKem
{
    private readonly CompositeMLKemAlgorithm _algorithm;
    private readonly byte[] _mlKemEk;
    private readonly byte[] _classicalPk;
    private byte[]? _mlKemDk;
    private byte[]? _classicalSk;
    private bool _disposed;

    private CompositeMLKemCng(
        CompositeMLKemAlgorithm algorithm,
        byte[] mlKemEk,
        byte[] classicalPk,
        byte[]? mlKemDk,
        byte[]? classicalSk)
    {
        _algorithm = algorithm;
        _mlKemEk = mlKemEk;
        _classicalPk = classicalPk;
        _mlKemDk = mlKemDk;
        _classicalSk = classicalSk;
    }

    public override CompositeMLKemAlgorithm Algorithm
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _algorithm;
        }
    }

    internal static CompositeMLKemCng CreateGenerated(CompositeMLKemAlgorithm algorithm)
    {
        EnsureSupported(algorithm);

        MLKemAlgorithm mlAlg = algorithm.MLKemAlgorithm;
        byte[] mlSeed = new byte[mlAlg.PrivateSeedSizeInBytes];
        byte[] mlEk = new byte[mlAlg.EncapsulationKeySizeInBytes];
        byte[] mlDk = new byte[mlAlg.DecapsulationKeySizeInBytes];
        try
        {
            MLKemCore.KeyGen(mlAlg, mlSeed, mlEk, mlDk);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(mlSeed);
        }

        GenerateClassicalKemKey(algorithm, out byte[] clPk, out byte[] clSk);
        return new CompositeMLKemCng(algorithm, mlEk, clPk, mlDk, clSk);
    }

    internal static CompositeMLKemCng CreateFromEncapsulationKey(CompositeMLKemAlgorithm algorithm, ReadOnlySpan<byte> source)
    {
        EnsureSupported(algorithm);

        int mlEkLen = algorithm.MLKemAlgorithm.EncapsulationKeySizeInBytes;
        if (source.Length <= mlEkLen)
            throw new CryptographicException("Invalid composite ML-KEM encapsulation key length.");

        ReadOnlySpan<byte> mlEkSpan = source.Slice(0, mlEkLen);
        if (!MLKemCore.ValidateEncapsulationKey(algorithm.MLKemAlgorithm, mlEkSpan))
            throw new CryptographicException("Invalid ML-KEM encapsulation key component.");

        byte[] clPk = ValidateClassicalKemPublicKey(algorithm, source.Slice(mlEkLen));
        return new CompositeMLKemCng(algorithm, mlEkSpan.ToArray(), clPk, mlKemDk: null, classicalSk: null);
    }

    internal static CompositeMLKemCng CreateFromDecapsulationKey(CompositeMLKemAlgorithm algorithm, ReadOnlySpan<byte> source)
    {
        EnsureSupported(algorithm);

        int mlDkLen = algorithm.MLKemAlgorithm.DecapsulationKeySizeInBytes;
        if (source.Length <= mlDkLen)
            throw new CryptographicException("Invalid composite ML-KEM decapsulation key length.");

        ReadOnlySpan<byte> mlDkSpan = source.Slice(0, mlDkLen);
        if (!MLKemCore.ValidateDecapsulationKey(algorithm.MLKemAlgorithm, mlDkSpan))
            throw new CryptographicException("Invalid ML-KEM decapsulation key component.");

        byte[] mlDk = mlDkSpan.ToArray();
        byte[] mlEk = new byte[algorithm.MLKemAlgorithm.EncapsulationKeySizeInBytes];
        try
        {
            MLKemCore.ExtractEkFromDk(algorithm.MLKemAlgorithm, mlDk, mlEk);
            ImportClassicalKemPrivateKey(algorithm, source.Slice(mlDkLen), out byte[] clPk, out byte[] clSk);
            return new CompositeMLKemCng(algorithm, mlEk, clPk, mlDk, clSk);
        }
        catch
        {
            CryptographicOperations.ZeroMemory(mlDk);
            throw;
        }
    }

    internal static CompositeMLKemCng CreateFromPkcs8(ReadOnlySpan<byte> source)
    {
        (string oid, byte[]? algParams, byte[] privBytes, int bytesRead) = Pkcs8PbeCodec.DecodePrivateKeyInfo(source);
        try
        {
            if (bytesRead != source.Length)
                throw new CryptographicException("ASN1 trailing data in PKCS#8 PrivateKeyInfo.");

            if (algParams is not null)
                throw new CryptographicException("Composite ML-KEM AlgorithmIdentifier must not contain parameters.");

            CompositeMLKemAlgorithm? alg = CompositeMLKemAlgorithm.TryGetByOid(oid);
            if (alg is null)
                throw new CryptographicException($"Unsupported composite ML-KEM algorithm OID '{oid}'.");

            return CreateFromDecapsulationKey(alg, privBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(privBytes);
        }
    }

    internal static CompositeMLKemCng CreateFromSpki(ReadOnlySpan<byte> source)
    {
        (string oid, byte[]? algParams, byte[] pubBytes, int bytesRead) = Pkcs8PbeCodec.DecodeSubjectPublicKeyInfo(source);
        if (bytesRead != source.Length)
            throw new CryptographicException("ASN1 trailing data in SubjectPublicKeyInfo.");

        if (algParams is not null)
            throw new CryptographicException("Composite ML-KEM AlgorithmIdentifier must not contain parameters.");

        CompositeMLKemAlgorithm? alg = CompositeMLKemAlgorithm.TryGetByOid(oid);
        if (alg is null)
            throw new CryptographicException($"Unsupported composite ML-KEM algorithm OID '{oid}'.");

        return CreateFromEncapsulationKey(alg, pubBytes);
    }

    public override void Encapsulate(Span<byte> ciphertext, Span<byte> sharedSecret)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (ciphertext.Length < _algorithm.CiphertextSizeInBytes)
            throw new ArgumentException("Ciphertext buffer is too small.", nameof(ciphertext));
        if (sharedSecret.Length < _algorithm.SharedSecretSizeInBytes)
            throw new ArgumentException("Shared secret buffer is too small.", nameof(sharedSecret));

        int mlCtLen = _algorithm.MLKemAlgorithm.CiphertextSizeInBytes;
        int clCtLen = _algorithm.ClassicalCiphertextSizeInBytes;

        Span<byte> mlSs = stackalloc byte[32];
        byte[]? clSs = null;
        try
        {
            MLKemCore.Encaps(_algorithm.MLKemAlgorithm, _mlKemEk, ciphertext.Slice(0, mlCtLen), mlSs);
            EncapsulateClassical(_algorithm, _classicalPk, ciphertext.Slice(mlCtLen, clCtLen), out clSs);
            CombineSecrets(_algorithm, mlSs, clSs, ciphertext.Slice(mlCtLen, clCtLen), _classicalPk, sharedSecret.Slice(0, 32));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(mlSs);
            if (clSs is not null) CryptographicOperations.ZeroMemory(clSs);
        }
    }

    public override void Decapsulate(ReadOnlySpan<byte> ciphertext, Span<byte> sharedSecret)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_mlKemDk is null || _classicalSk is null)
            throw new CryptographicException("Composite ML-KEM instance does not contain a decapsulation key.");
        if (ciphertext.Length != _algorithm.CiphertextSizeInBytes)
            throw new CryptographicException("Invalid composite ML-KEM ciphertext length.");
        if (sharedSecret.Length < _algorithm.SharedSecretSizeInBytes)
            throw new ArgumentException("Shared secret buffer is too small.", nameof(sharedSecret));

        int mlCtLen = _algorithm.MLKemAlgorithm.CiphertextSizeInBytes;
        int clCtLen = _algorithm.ClassicalCiphertextSizeInBytes;
        ReadOnlySpan<byte> mlCt = ciphertext.Slice(0, mlCtLen);
        ReadOnlySpan<byte> clCt = ciphertext.Slice(mlCtLen, clCtLen);

        Span<byte> mlSs = stackalloc byte[32];
        byte[]? clSs = null;
        try
        {
            MLKemCore.Decaps(_algorithm.MLKemAlgorithm, _mlKemDk, mlCt, mlSs);
            clSs = DecapsulateClassical(_algorithm, _classicalSk, clCt);
            CombineSecrets(_algorithm, mlSs, clSs, clCt, _classicalPk, sharedSecret.Slice(0, 32));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(mlSs);
            if (clSs is not null) CryptographicOperations.ZeroMemory(clSs);
        }
    }

    public override byte[] ExportEncapsulationKey()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        byte[] combined = new byte[_mlKemEk.Length + _classicalPk.Length];
        Buffer.BlockCopy(_mlKemEk, 0, combined, 0, _mlKemEk.Length);
        Buffer.BlockCopy(_classicalPk, 0, combined, _mlKemEk.Length, _classicalPk.Length);
        return combined;
    }

    public override byte[] ExportDecapsulationKey()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_mlKemDk is null || _classicalSk is null)
            throw new CryptographicException("Composite ML-KEM instance does not contain a decapsulation key.");

        byte[] combined = new byte[_mlKemDk.Length + _classicalSk.Length];
        Buffer.BlockCopy(_mlKemDk, 0, combined, 0, _mlKemDk.Length);
        Buffer.BlockCopy(_classicalSk, 0, combined, _mlKemDk.Length, _classicalSk.Length);
        return combined;
    }

    protected override void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (disposing)
            {
                if (_mlKemDk is not null)
                {
                    CryptographicOperations.ZeroMemory(_mlKemDk);
                    _mlKemDk = null;
                }

                if (_classicalSk is not null)
                {
                    CryptographicOperations.ZeroMemory(_classicalSk);
                    _classicalSk = null;
                }
            }

            _disposed = true;
        }

        base.Dispose(disposing);
    }

    private static void EnsureSupported(CompositeMLKemAlgorithm algorithm)
    {
        if (!algorithm.IsAlgorithmSupportedInternal)
            throw new CryptographicException($"Composite ML-KEM algorithm '{algorithm.Name}' is not supported on this platform.");
    }

    private static void CombineSecrets(
        CompositeMLKemAlgorithm algorithm,
        ReadOnlySpan<byte> mlSs,
        ReadOnlySpan<byte> tradSs,
        ReadOnlySpan<byte> tradCt,
        ReadOnlySpan<byte> tradPk,
        Span<byte> destination)
    {
        // draft-ietf-lamps-pq-composite-kem combiner: SHA3-256(mlkemSS || tradSS || tradCT || tradPK || Domain)
        byte[] domain = Encoding.ASCII.GetBytes(algorithm.Oid);
        byte[] input = new byte[mlSs.Length + tradSs.Length + tradCt.Length + tradPk.Length + domain.Length];
        try
        {
            int pos = 0;
            mlSs.CopyTo(input.AsSpan(pos)); pos += mlSs.Length;
            tradSs.CopyTo(input.AsSpan(pos)); pos += tradSs.Length;
            tradCt.CopyTo(input.AsSpan(pos)); pos += tradCt.Length;
            tradPk.CopyTo(input.AsSpan(pos)); pos += tradPk.Length;
            Buffer.BlockCopy(domain, 0, input, pos, domain.Length);
            SHA3_256.HashData((ReadOnlySpan<byte>)input, destination);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(input);
        }
    }

    private static void GenerateClassicalKemKey(CompositeMLKemAlgorithm algorithm, out byte[] clPk, out byte[] clSk)
    {
        switch (algorithm.ClassicalKind)
        {
            case CompositeClassicalKemKind.X25519:
            {
                clSk = RandomNumberGenerator.GetBytes(32);
                clPk = new byte[32];
                X25519Math.ScalarBaseMult(clSk, clPk);
                return;
            }
            case CompositeClassicalKemKind.EcdhP256:
            case CompositeClassicalKemKind.EcdhP384:
            case CompositeClassicalKemKind.EcdhP521:
            {
                ECCurve curve = CompositeEcHelpers.ResolveCurve(algorithm.ClassicalKind, out int coordSize);
                using ECDiffieHellman ecdh = ECDiffieHellman.Create(curve);
                ECParameters p = ecdh.ExportParameters(true);
                clPk = CompositeEcHelpers.EncodeUncompressedPoint(p.Q, coordSize);
                clSk = CompositeEcHelpers.RightAlign(p.D!, coordSize);
                if (p.D is not null) CryptographicOperations.ZeroMemory(p.D);
                return;
            }
            case CompositeClassicalKemKind.RsaOaep:
            {
                using RSA rsa = RSA.Create(algorithm.RsaKeySizeInBits);
                clPk = rsa.ExportRSAPublicKey();
                clSk = rsa.ExportRSAPrivateKey();
                return;
            }
            default:
                throw new CryptographicException($"Unsupported composite classical KEM kind for '{algorithm.Name}'.");
        }
    }

    private static byte[] ValidateClassicalKemPublicKey(CompositeMLKemAlgorithm algorithm, ReadOnlySpan<byte> clPkSpan)
    {
        switch (algorithm.ClassicalKind)
        {
            case CompositeClassicalKemKind.X25519:
            {
                if (clPkSpan.Length != 32)
                    throw new CryptographicException("Invalid X25519 public key length.");
                return clPkSpan.ToArray();
            }
            case CompositeClassicalKemKind.EcdhP256:
            case CompositeClassicalKemKind.EcdhP384:
            case CompositeClassicalKemKind.EcdhP521:
            {
                ECCurve curve = CompositeEcHelpers.ResolveCurve(algorithm.ClassicalKind, out int coordSize);
                ECParameters p = CompositeEcHelpers.DecodeUncompressedPoint(curve, clPkSpan, coordSize);
                using ECDiffieHellman ecdh = ECDiffieHellman.Create(p);
                return clPkSpan.ToArray();
            }
            case CompositeClassicalKemKind.RsaOaep:
            {
                using RSA rsa = RSA.Create();
                rsa.ImportRSAPublicKey(clPkSpan, out int bytesRead);
                if (bytesRead != clPkSpan.Length || rsa.KeySize != algorithm.RsaKeySizeInBits)
                    throw new CryptographicException("Invalid RSA classical public key for composite ML-KEM.");
                return clPkSpan.ToArray();
            }
            default:
                throw new CryptographicException($"Unsupported composite classical KEM kind for '{algorithm.Name}'.");
        }
    }

    private static void ImportClassicalKemPrivateKey(
        CompositeMLKemAlgorithm algorithm,
        ReadOnlySpan<byte> clSkSpan,
        out byte[] clPk,
        out byte[] clSk)
    {
        switch (algorithm.ClassicalKind)
        {
            case CompositeClassicalKemKind.X25519:
            {
                if (clSkSpan.Length != 32)
                    throw new CryptographicException("Invalid X25519 private key length.");
                clSk = clSkSpan.ToArray();
                clPk = new byte[32];
                X25519Math.ScalarBaseMult(clSk, clPk);
                return;
            }
            case CompositeClassicalKemKind.EcdhP256:
            case CompositeClassicalKemKind.EcdhP384:
            case CompositeClassicalKemKind.EcdhP521:
            {
                ECCurve curve = CompositeEcHelpers.ResolveCurve(algorithm.ClassicalKind, out int coordSize);
                if (clSkSpan.Length != coordSize)
                    throw new CryptographicException($"Invalid ECDH private key length: expected {coordSize} bytes.");
                ECParameters p = new ECParameters { Curve = curve, D = clSkSpan.ToArray() };
                try
                {
                    using ECDiffieHellman ecdh = ECDiffieHellman.Create(p);
                    ECParameters pub = ecdh.ExportParameters(false);
                    clPk = CompositeEcHelpers.EncodeUncompressedPoint(pub.Q, coordSize);
                    clSk = clSkSpan.ToArray();
                    return;
                }
                finally
                {
                    if (p.D is not null) CryptographicOperations.ZeroMemory(p.D);
                }
            }
            case CompositeClassicalKemKind.RsaOaep:
            {
                using RSA rsa = RSA.Create();
                rsa.ImportRSAPrivateKey(clSkSpan, out int bytesRead);
                if (bytesRead != clSkSpan.Length || rsa.KeySize != algorithm.RsaKeySizeInBits)
                    throw new CryptographicException("Invalid RSA classical private key for composite ML-KEM.");
                clPk = rsa.ExportRSAPublicKey();
                clSk = clSkSpan.ToArray();
                return;
            }
            default:
                throw new CryptographicException($"Unsupported composite classical KEM kind for '{algorithm.Name}'.");
        }
    }

    private static void EncapsulateClassical(
        CompositeMLKemAlgorithm algorithm,
        byte[] clPk,
        Span<byte> tradCt,
        out byte[] tradSs)
    {
        switch (algorithm.ClassicalKind)
        {
            case CompositeClassicalKemKind.X25519:
            {
                Span<byte> ephSk = stackalloc byte[32];
                RandomNumberGenerator.Fill(ephSk);
                try
                {
                    X25519Math.ScalarBaseMult(ephSk, tradCt);
                    tradSs = new byte[32];
                    if (!X25519Math.ScalarMult(ephSk, clPk, tradSs))
                        throw new CryptographicException("X25519 shared secret is all zeros.");
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(ephSk);
                }
                return;
            }
            case CompositeClassicalKemKind.EcdhP256:
            case CompositeClassicalKemKind.EcdhP384:
            case CompositeClassicalKemKind.EcdhP521:
            {
                ECCurve curve = CompositeEcHelpers.ResolveCurve(algorithm.ClassicalKind, out int coordSize);
                ECParameters peerParams = CompositeEcHelpers.DecodeUncompressedPoint(curve, clPk, coordSize);
                using ECDiffieHellman peer = ECDiffieHellman.Create(peerParams);
                using ECDiffieHellman eph = ECDiffieHellman.Create(curve);
                ECParameters ephPub = eph.ExportParameters(false);
                byte[] ctPoint = CompositeEcHelpers.EncodeUncompressedPoint(ephPub.Q, coordSize);
                ctPoint.CopyTo(tradCt);
                tradSs = eph.DeriveKeyFromHash(peer.PublicKey, HashAlgorithmName.SHA256, null!, null!);
                return;
            }
            case CompositeClassicalKemKind.RsaOaep:
            {
                tradSs = RandomNumberGenerator.GetBytes(32);
                using RSA rsa = RSA.Create();
                rsa.ImportRSAPublicKey(clPk, out _);
                byte[] encrypted = rsa.Encrypt(tradSs, RSAEncryptionPadding.OaepSHA256);
                if (encrypted.Length != tradCt.Length)
                    throw new CryptographicException("Unexpected RSA-OAEP ciphertext length.");
                encrypted.CopyTo(tradCt);
                return;
            }
            default:
                throw new CryptographicException($"Unsupported composite classical KEM kind for '{algorithm.Name}'.");
        }
    }

    private static byte[] DecapsulateClassical(
        CompositeMLKemAlgorithm algorithm,
        byte[] clSk,
        ReadOnlySpan<byte> tradCt)
    {
        switch (algorithm.ClassicalKind)
        {
            case CompositeClassicalKemKind.X25519:
            {
                byte[] ss = new byte[32];
                if (!X25519Math.ScalarMult(clSk, tradCt, ss))
                {
                    CryptographicOperations.ZeroMemory(ss);
                    throw new CryptographicException("X25519 shared secret is all zeros.");
                }
                return ss;
            }
            case CompositeClassicalKemKind.EcdhP256:
            case CompositeClassicalKemKind.EcdhP384:
            case CompositeClassicalKemKind.EcdhP521:
            {
                ECCurve curve = CompositeEcHelpers.ResolveCurve(algorithm.ClassicalKind, out int coordSize);
                ECParameters ephParams = CompositeEcHelpers.DecodeUncompressedPoint(curve, tradCt, coordSize);
                ECParameters ownParams = new ECParameters { Curve = curve, D = (byte[])clSk.Clone() };
                try
                {
                    using ECDiffieHellman eph = ECDiffieHellman.Create(ephParams);
                    using ECDiffieHellman own = ECDiffieHellman.Create(ownParams);
                    return own.DeriveKeyFromHash(eph.PublicKey, HashAlgorithmName.SHA256, null!, null!);
                }
                finally
                {
                    if (ownParams.D is not null) CryptographicOperations.ZeroMemory(ownParams.D);
                }
            }
            case CompositeClassicalKemKind.RsaOaep:
            {
                using RSA rsa = RSA.Create();
                rsa.ImportRSAPrivateKey(clSk, out _);
                return rsa.Decrypt(tradCt.ToArray(), RSAEncryptionPadding.OaepSHA256);
            }
            default:
                throw new CryptographicException($"Unsupported composite classical KEM kind for '{algorithm.Name}'.");
        }
    }
}

internal static class CompositeEcHelpers
{
    internal static ECCurve ResolveCurve(CompositeClassicalSigKind kind, out int coordSize)
    {
        switch (kind)
        {
            case CompositeClassicalSigKind.ECDsaP256: coordSize = 32; return ECCurve.NamedCurves.nistP256;
            case CompositeClassicalSigKind.ECDsaP384: coordSize = 48; return ECCurve.NamedCurves.nistP384;
            case CompositeClassicalSigKind.ECDsaP521: coordSize = 66; return ECCurve.NamedCurves.nistP521;
            default: throw new CryptographicException("Unsupported EC curve.");
        }
    }

    internal static ECCurve ResolveCurve(CompositeClassicalKemKind kind, out int coordSize)
    {
        switch (kind)
        {
            case CompositeClassicalKemKind.EcdhP256: coordSize = 32; return ECCurve.NamedCurves.nistP256;
            case CompositeClassicalKemKind.EcdhP384: coordSize = 48; return ECCurve.NamedCurves.nistP384;
            case CompositeClassicalKemKind.EcdhP521: coordSize = 66; return ECCurve.NamedCurves.nistP521;
            default: throw new CryptographicException("Unsupported EC curve.");
        }
    }

    internal static byte[] EncodeUncompressedPoint(ECPoint q, int coordSize)
    {
        if (q.X is null || q.Y is null || q.X.Length > coordSize || q.Y.Length > coordSize)
            throw new CryptographicException("Invalid EC public point coordinates.");

        byte[] point = new byte[1 + 2 * coordSize];
        point[0] = 0x04;
        Buffer.BlockCopy(q.X, 0, point, 1 + (coordSize - q.X.Length), q.X.Length);
        Buffer.BlockCopy(q.Y, 0, point, 1 + coordSize + (coordSize - q.Y.Length), q.Y.Length);
        return point;
    }

    internal static ECParameters DecodeUncompressedPoint(ECCurve curve, ReadOnlySpan<byte> point, int coordSize)
    {
        if (point.Length != 1 + 2 * coordSize || point[0] != 0x04)
            throw new CryptographicException("Invalid uncompressed SEC1 EC point.");

        ECParameters p = new ECParameters
        {
            Curve = curve,
            Q = new ECPoint
            {
                X = point.Slice(1, coordSize).ToArray(),
                Y = point.Slice(1 + coordSize, coordSize).ToArray(),
            },
        };
        return p;
    }

    internal static byte[] RightAlign(byte[] src, int exactSize)
    {
        if (src.Length > exactSize)
            throw new CryptographicException("EC scalar exceeds curve coordinate size.");
        byte[] dst = new byte[exactSize];
        Buffer.BlockCopy(src, 0, dst, exactSize - src.Length, src.Length);
        return dst;
    }
}
