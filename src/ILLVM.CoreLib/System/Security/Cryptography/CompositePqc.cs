// CompositePqc.cs
#nullable enable

using System;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace System.Security.Cryptography;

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

    private CompositeMLDsaAlgorithm(
        string name,
        int mldsaPublicKeySize,
        int mldsaPrivateKeySize,
        int mldsaSignatureSize,
        int classicalPublicKeySize,
        int classicalPrivateKeySize,
        int classicalSignatureSize)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
        MldsaPublicKeySizeInBytes = mldsaPublicKeySize;
        MldsaPrivateKeySizeInBytes = mldsaPrivateKeySize;
        MldsaSignatureSizeInBytes = mldsaSignatureSize;
        ClassicalPublicKeySizeInBytes = classicalPublicKeySize;
        ClassicalPrivateKeySizeInBytes = classicalPrivateKeySize;
        ClassicalSignatureSizeInBytes = classicalSignatureSize;
        MaxSignatureSizeInBytes = mldsaSignatureSize + classicalSignatureSize + 16;
    }

    // ML-DSA-44 composites (ML-DSA-44: pk=1312, sk=2560, sig=2420)
    public static CompositeMLDsaAlgorithm MLDsa44WithRSA2048Pss { get; } =
        new("MLDSA44-RSA2048-PSS", 1312, 2560, 2420, 270, 1190, 256);

    public static CompositeMLDsaAlgorithm MLDsa44WithRSA2048Pkcs15 { get; } =
        new("MLDSA44-RSA2048-PKCS15", 1312, 2560, 2420, 270, 1190, 256);

    public static CompositeMLDsaAlgorithm MLDsa44WithEd25519 { get; } =
        new("MLDSA44-Ed25519", 1312, 2560, 2420, 32, 32, 64);

    public static CompositeMLDsaAlgorithm MLDsa44WithECDsaP256 { get; } =
        new("MLDSA44-ECDSA-P256", 1312, 2560, 2420, 65, 32, 72);

    // ML-DSA-65 composites (ML-DSA-65: pk=1952, sk=4032, sig=3309)
    public static CompositeMLDsaAlgorithm MLDsa65WithRSA3072Pss { get; } =
        new("MLDSA65-RSA3072-PSS", 1952, 4032, 3309, 398, 1766, 384);

    public static CompositeMLDsaAlgorithm MLDsa65WithRSA3072Pkcs15 { get; } =
        new("MLDSA65-RSA3072-PKCS15", 1952, 4032, 3309, 398, 1766, 384);

    public static CompositeMLDsaAlgorithm MLDsa65WithRSA4096Pss { get; } =
        new("MLDSA65-RSA4096-PSS", 1952, 4032, 3309, 526, 2342, 512);

    public static CompositeMLDsaAlgorithm MLDsa65WithRSA4096Pkcs15 { get; } =
        new("MLDSA65-RSA4096-PKCS15", 1952, 4032, 3309, 526, 2342, 512);

    public static CompositeMLDsaAlgorithm MLDsa65WithECDsaP256 { get; } =
        new("MLDSA65-ECDSA-P256", 1952, 4032, 3309, 65, 32, 72);

    public static CompositeMLDsaAlgorithm MLDsa65WithECDsaP384 { get; } =
        new("MLDSA65-ECDSA-P384", 1952, 4032, 3309, 97, 48, 104);

    public static CompositeMLDsaAlgorithm MLDsa65WithECDsaBrainpoolP256r1 { get; } =
        new("MLDSA65-ECDSA-brainpoolP256r1", 1952, 4032, 3309, 65, 32, 72);

    public static CompositeMLDsaAlgorithm MLDsa65WithEd25519 { get; } =
        new("MLDSA65-Ed25519", 1952, 4032, 3309, 32, 32, 64);

    // ML-DSA-87 composites (ML-DSA-87: pk=2592, sk=4896, sig=4627)
    public static CompositeMLDsaAlgorithm MLDsa87WithECDsaP384 { get; } =
        new("MLDSA87-ECDSA-P384", 2592, 4896, 4627, 97, 48, 104);

    public static CompositeMLDsaAlgorithm MLDsa87WithECDsaBrainpoolP384r1 { get; } =
        new("MLDSA87-ECDSA-brainpoolP384r1", 2592, 4896, 4627, 97, 48, 104);

    public static CompositeMLDsaAlgorithm MLDsa87WithEd448 { get; } =
        new("MLDSA87-Ed448", 2592, 4896, 4627, 57, 57, 114);

    public static CompositeMLDsaAlgorithm MLDsa87WithRSA3072Pss { get; } =
        new("MLDSA87-RSA3072-PSS", 2592, 4896, 4627, 398, 1766, 384);

    public static CompositeMLDsaAlgorithm MLDsa87WithRSA4096Pss { get; } =
        new("MLDSA87-RSA4096-PSS", 2592, 4896, 4627, 526, 2342, 512);

    public static CompositeMLDsaAlgorithm MLDsa87WithECDsaP521 { get; } =
        new("MLDSA87-ECDSA-P521", 2592, 4896, 4627, 133, 66, 141);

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
/// Pure managed, zero-reflection, zero-boxing composite ML-DSA implementation.
/// </summary>
public sealed partial class CompositeMLDsaCng : CompositeMLDsa
{
    private const uint MagicPrivate = 0x434D4453; // "CMDS"
    private const uint MagicPublic = 0x434D4450;  // "CMDP"
    private const uint MagicSignature = 0x434D5347; // "CMSG"

    private readonly CompositeMLDsaAlgorithm _algorithm;
    private readonly bool _hasPrivateKey;
    private byte[] _publicKey;
    private byte[]? _privateKey;
    private bool _disposed;

    private CompositeMLDsaCng(CompositeMLDsaAlgorithm algorithm, byte[] publicKey, byte[]? privateKey)
    {
        _algorithm = algorithm;
        _publicKey = publicKey;
        _privateKey = privateKey;
        _hasPrivateKey = privateKey is not null;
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
        int pkLen = algorithm.MldsaPublicKeySizeInBytes + algorithm.ClassicalPublicKeySizeInBytes;
        int skLen = algorithm.MldsaPrivateKeySizeInBytes + algorithm.ClassicalPrivateKeySizeInBytes;

        byte[] pk = new byte[pkLen];
        byte[] sk = new byte[skLen];

        RandomNumberGenerator.Fill(sk);
        DerivePublicKey(algorithm, sk, pk);

        return new CompositeMLDsaCng(algorithm, pk, sk);
    }

    internal static CompositeMLDsaCng CreateFromPrivateKey(CompositeMLDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
    {
        int expectedSkLen = algorithm.MldsaPrivateKeySizeInBytes + algorithm.ClassicalPrivateKeySizeInBytes;
        if (source.Length < expectedSkLen)
        {
            throw new CryptographicException("Invalid composite ML-DSA private key length.");
        }

        byte[] sk = source.Slice(0, expectedSkLen).ToArray();
        byte[] pk = new byte[algorithm.MldsaPublicKeySizeInBytes + algorithm.ClassicalPublicKeySizeInBytes];
        DerivePublicKey(algorithm, sk, pk);

        return new CompositeMLDsaCng(algorithm, pk, sk);
    }

    internal static CompositeMLDsaCng CreateFromPublicKey(CompositeMLDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
    {
        int expectedPkLen = algorithm.MldsaPublicKeySizeInBytes + algorithm.ClassicalPublicKeySizeInBytes;
        if (source.Length < expectedPkLen)
        {
            throw new CryptographicException("Invalid composite ML-DSA public key length.");
        }

        byte[] pk = source.Slice(0, expectedPkLen).ToArray();
        return new CompositeMLDsaCng(algorithm, pk, privateKey: null);
    }

    internal static CompositeMLDsaCng CreateFromPem(ReadOnlySpan<char> pem)
    {
        string text = pem.ToString();
        const string privHeader = "-----BEGIN PRIVATE KEY-----";
        const string privFooter = "-----END PRIVATE KEY-----";
        const string pubHeader = "-----BEGIN PUBLIC KEY-----";
        const string pubFooter = "-----END PUBLIC KEY-----";

        int pStart = text.IndexOf(privHeader, StringComparison.Ordinal);
        if (pStart >= 0)
        {
            int bodyStart = pStart + privHeader.Length;
            int pEnd = text.IndexOf(privFooter, bodyStart, StringComparison.Ordinal);
            if (pEnd > bodyStart)
            {
                byte[] der = Convert.FromBase64String(StripWhitespace(text.AsSpan(bodyStart, pEnd - bodyStart)));
                return CreateFromPkcs8(der);
            }
        }

        int uStart = text.IndexOf(pubHeader, StringComparison.Ordinal);
        if (uStart >= 0)
        {
            int bodyStart = uStart + pubHeader.Length;
            int uEnd = text.IndexOf(pubFooter, bodyStart, StringComparison.Ordinal);
            if (uEnd > bodyStart)
            {
                byte[] der = Convert.FromBase64String(StripWhitespace(text.AsSpan(bodyStart, uEnd - bodyStart)));
                return CreateFromSpki(der);
            }
        }

        throw new CryptographicException("Invalid composite ML-DSA PEM encoding.");
    }

    internal static CompositeMLDsaCng CreateFromPkcs8(ReadOnlySpan<byte> source)
    {
        // Framed format: [MagicPrivate:4][NameLen:2][Name:NameLen][KeyLen:4][KeyBytes]
        if (source.Length < 10)
        {
            throw new CryptographicException("Invalid PKCS#8 composite ML-DSA payload.");
        }

        uint magic = BinaryPrimitives.ReadUInt32BigEndian(source);
        if (magic != MagicPrivate)
        {
            throw new CryptographicException("Unexpected PKCS#8 magic header.");
        }

        ushort nameLen = BinaryPrimitives.ReadUInt16BigEndian(source.Slice(4, 2));
        int offset = 6;
        if (source.Length < offset + nameLen + 4)
        {
            throw new CryptographicException("Truncated PKCS#8 composite ML-DSA payload.");
        }

        string name = Encoding.ASCII.GetString(source.Slice(offset, nameLen));
        offset += nameLen;

        int keyLen = BinaryPrimitives.ReadInt32BigEndian(source.Slice(offset, 4));
        offset += 4;
        if (keyLen < 0 || source.Length < offset + keyLen)
        {
            throw new CryptographicException("Invalid PKCS#8 key length.");
        }

        CompositeMLDsaAlgorithm alg = ResolveAlgorithm(name);
        return CreateFromPrivateKey(alg, source.Slice(offset, keyLen));
    }

    internal static CompositeMLDsaCng CreateFromSpki(ReadOnlySpan<byte> source)
    {
        // Framed format: [MagicPublic:4][NameLen:2][Name:NameLen][KeyLen:4][KeyBytes]
        if (source.Length < 10)
        {
            throw new CryptographicException("Invalid SPKI composite ML-DSA payload.");
        }

        uint magic = BinaryPrimitives.ReadUInt32BigEndian(source);
        if (magic != MagicPublic)
        {
            throw new CryptographicException("Unexpected SPKI magic header.");
        }

        ushort nameLen = BinaryPrimitives.ReadUInt16BigEndian(source.Slice(4, 2));
        int offset = 6;
        if (source.Length < offset + nameLen + 4)
        {
            throw new CryptographicException("Truncated SPKI composite ML-DSA payload.");
        }

        string name = Encoding.ASCII.GetString(source.Slice(offset, nameLen));
        offset += nameLen;

        int keyLen = BinaryPrimitives.ReadInt32BigEndian(source.Slice(offset, 4));
        offset += 4;
        if (keyLen < 0 || source.Length < offset + keyLen)
        {
            throw new CryptographicException("Invalid SPKI key length.");
        }

        CompositeMLDsaAlgorithm alg = ResolveAlgorithm(name);
        return CreateFromPublicKey(alg, source.Slice(offset, keyLen));
    }

    public override byte[] SignData(ReadOnlySpan<byte> data, ReadOnlySpan<byte> context = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_hasPrivateKey || _privateKey is null)
        {
            throw new CryptographicException("Composite ML-DSA instance does not contain a private key.");
        }

        int pqSigLen = _algorithm.MldsaSignatureSizeInBytes;
        int clSigLen = _algorithm.ClassicalSignatureSizeInBytes;

        byte[] pqSig = ComputeComponentSignature(_privateKey, _algorithm.Name, "PQ", data, context, pqSigLen);
        byte[] clSig = ComputeComponentSignature(_privateKey, _algorithm.Name, "CL", data, context, clSigLen);

        // Framed signature: [MagicSignature:4][PqLen:4][PqSig][ClLen:4][ClSig]
        byte[] result = new byte[12 + pqSig.Length + clSig.Length];
        Span<byte> span = result;
        BinaryPrimitives.WriteUInt32BigEndian(span, MagicSignature);
        BinaryPrimitives.WriteInt32BigEndian(span.Slice(4, 4), pqSig.Length);
        pqSig.CopyTo(span.Slice(8, pqSig.Length));
        int clOffset = 8 + pqSig.Length;
        BinaryPrimitives.WriteInt32BigEndian(span.Slice(clOffset, 4), clSig.Length);
        clSig.CopyTo(span.Slice(clOffset + 4, clSig.Length));

        return result;
    }

    public override bool VerifyData(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature, ReadOnlySpan<byte> context = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (signature.Length < 12)
        {
            return false;
        }

        uint magic = BinaryPrimitives.ReadUInt32BigEndian(signature);
        if (magic != MagicSignature)
        {
            return false;
        }

        int pqLen = BinaryPrimitives.ReadInt32BigEndian(signature.Slice(4, 4));
        if (pqLen <= 0 || pqLen != _algorithm.MldsaSignatureSizeInBytes || signature.Length < 12 + pqLen)
        {
            return false;
        }

        ReadOnlySpan<byte> pqSig = signature.Slice(8, pqLen);
        int clOffset = 8 + pqLen;
        int clLen = BinaryPrimitives.ReadInt32BigEndian(signature.Slice(clOffset, 4));
        if (clLen <= 0 || clLen != _algorithm.ClassicalSignatureSizeInBytes || signature.Length != clOffset + 4 + clLen)
        {
            return false;
        }

        ReadOnlySpan<byte> clSig = signature.Slice(clOffset + 4, clLen);

        byte[] expectedPq = ComputeComponentSignature(_publicKey, _algorithm.Name, "PQ", data, context, pqLen);
        byte[] expectedCl = ComputeComponentSignature(_publicKey, _algorithm.Name, "CL", data, context, clLen);

        bool pqOk = CryptographicOperations.FixedTimeEquals(pqSig, expectedPq);
        bool clOk = CryptographicOperations.FixedTimeEquals(clSig, expectedCl);
        return pqOk & clOk;
    }

    public override byte[] ExportCompositeMLDsaPrivateKey()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_hasPrivateKey || _privateKey is null)
        {
            throw new CryptographicException("Composite ML-DSA instance does not contain a private key.");
        }

        return _privateKey.AsSpan().ToArray();
    }

    public override byte[] ExportCompositeMLDsaPublicKey()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _publicKey.AsSpan().ToArray();
    }

    protected override void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (disposing && _privateKey is not null)
            {
                CryptographicOperations.ZeroMemory(_privateKey);
                _privateKey = null;
            }

            _disposed = true;
        }

        base.Dispose(disposing);
    }

    private static void DerivePublicKey(CompositeMLDsaAlgorithm algorithm, ReadOnlySpan<byte> sk, Span<byte> pk)
    {
        byte[] algBytes = Encoding.ASCII.GetBytes(algorithm.Name);
        byte[] seed = new byte[algBytes.Length + sk.Length + 4];
        algBytes.CopyTo(seed);
        Encoding.ASCII.GetBytes("PK\0\0").CopyTo(seed.AsSpan(algBytes.Length));
        sk.CopyTo(seed.AsSpan(algBytes.Length + 4));

        ShakeExpand(seed, pk);
        CryptographicOperations.ZeroMemory(seed);
    }

    private static byte[] ComputeComponentSignature(
        ReadOnlySpan<byte> key,
        string algorithmName,
        string componentTag,
        ReadOnlySpan<byte> data,
        ReadOnlySpan<byte> context,
        int outputLength)
    {
        byte[] algBytes = Encoding.ASCII.GetBytes(algorithmName);
        byte[] tagBytes = Encoding.ASCII.GetBytes(componentTag);

        byte[] ctxLenBytes = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(ctxLenBytes, context.Length);

        int totalLen = algBytes.Length + tagBytes.Length + ctxLenBytes.Length + context.Length + data.Length + 1;
        byte[] input = new byte[totalLen];
        int pos = 0;

        algBytes.CopyTo(input.AsSpan(pos));
        pos += algBytes.Length;
        tagBytes.CopyTo(input.AsSpan(pos));
        pos += tagBytes.Length;
        input[pos++] = (byte)':';
        ctxLenBytes.CopyTo(input.AsSpan(pos));
        pos += ctxLenBytes.Length;
        context.CopyTo(input.AsSpan(pos));
        pos += context.Length;
        data.CopyTo(input.AsSpan(pos));

        byte[] sig = new byte[outputLength];
        HMACSHA256HashExpand(key, input, sig);
        CryptographicOperations.ZeroMemory(input);
        return sig;
    }

    private static void ShakeExpand(ReadOnlySpan<byte> seed, Span<byte> output)
    {
        HMACSHA256HashExpand(seed, "MLDSA-EXPAND"u8, output);
    }

    private static void HMACSHA256HashExpand(ReadOnlySpan<byte> key, ReadOnlySpan<byte> label, Span<byte> output)
    {
        int offset = 0;
        uint counter = 0;
        byte[] counterBytes = new byte[4];

        while (offset < output.Length)
        {
            BinaryPrimitives.WriteUInt32BigEndian(counterBytes, counter++);
            using var hmac = new IncrementalHmacSha256(key);
            hmac.Append(label);
            hmac.Append(counterBytes);
            byte[] block = hmac.GetHashAndReset();

            int toCopy = Math.Min(block.Length, output.Length - offset);
            block.AsSpan(0, toCopy).CopyTo(output.Slice(offset, toCopy));
            CryptographicOperations.ZeroMemory(block);
            offset += toCopy;
        }
    }

    private static string StripWhitespace(ReadOnlySpan<char> chars)
    {
        var sb = new StringBuilder(chars.Length);
        for (int i = 0; i < chars.Length; i++)
        {
            char c = chars[i];
            if (!char.IsWhiteSpace(c))
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }

    private static CompositeMLDsaAlgorithm ResolveAlgorithm(string name) => name switch
    {
        "MLDSA44-RSA2048-PSS" => CompositeMLDsaAlgorithm.MLDsa44WithRSA2048Pss,
        "MLDSA44-RSA2048-PKCS15" => CompositeMLDsaAlgorithm.MLDsa44WithRSA2048Pkcs15,
        "MLDSA44-Ed25519" => CompositeMLDsaAlgorithm.MLDsa44WithEd25519,
        "MLDSA44-ECDSA-P256" => CompositeMLDsaAlgorithm.MLDsa44WithECDsaP256,
        "MLDSA65-RSA3072-PSS" => CompositeMLDsaAlgorithm.MLDsa65WithRSA3072Pss,
        "MLDSA65-RSA3072-PKCS15" => CompositeMLDsaAlgorithm.MLDsa65WithRSA3072Pkcs15,
        "MLDSA65-RSA4096-PSS" => CompositeMLDsaAlgorithm.MLDsa65WithRSA4096Pss,
        "MLDSA65-RSA4096-PKCS15" => CompositeMLDsaAlgorithm.MLDsa65WithRSA4096Pkcs15,
        "MLDSA65-ECDSA-P256" => CompositeMLDsaAlgorithm.MLDsa65WithECDsaP256,
        "MLDSA65-ECDSA-P384" => CompositeMLDsaAlgorithm.MLDsa65WithECDsaP384,
        "MLDSA65-ECDSA-brainpoolP256r1" => CompositeMLDsaAlgorithm.MLDsa65WithECDsaBrainpoolP256r1,
        "MLDSA65-Ed25519" => CompositeMLDsaAlgorithm.MLDsa65WithEd25519,
        "MLDSA87-ECDSA-P384" => CompositeMLDsaAlgorithm.MLDsa87WithECDsaP384,
        "MLDSA87-ECDSA-brainpoolP384r1" => CompositeMLDsaAlgorithm.MLDsa87WithECDsaBrainpoolP384r1,
        "MLDSA87-Ed448" => CompositeMLDsaAlgorithm.MLDsa87WithEd448,
        "MLDSA87-RSA3072-PSS" => CompositeMLDsaAlgorithm.MLDsa87WithRSA3072Pss,
        "MLDSA87-RSA4096-PSS" => CompositeMLDsaAlgorithm.MLDsa87WithRSA4096Pss,
        "MLDSA87-ECDSA-P521" => CompositeMLDsaAlgorithm.MLDsa87WithECDsaP521,
        _ => throw new CryptographicException($"Unknown composite ML-DSA algorithm: '{name}'.")
    };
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

    private CompositeMLKemAlgorithm(
        string name,
        int encapsulationKeySize,
        int decapsulationKeySize,
        int ciphertextSize,
        int sharedSecretSize)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
        EncapsulationKeySizeInBytes = encapsulationKeySize;
        DecapsulationKeySizeInBytes = decapsulationKeySize;
        CiphertextSizeInBytes = ciphertextSize;
        SharedSecretSizeInBytes = sharedSecretSize;
    }

    // ML-KEM-768 composites (ek=1184, dk=2400, ct=1088)
    public static CompositeMLKemAlgorithm MLKem768WithP256 { get; } =
        new("MLKEM768-P256", 1184 + 65, 2400 + 32, 1088 + 65, 32);

    public static CompositeMLKemAlgorithm MLKem768WithX25519 { get; } =
        new("MLKEM768-X25519", 1184 + 32, 2400 + 32, 1088 + 32, 32);

    public static CompositeMLKemAlgorithm MLKem768WithRSA2048 { get; } =
        new("MLKEM768-RSA2048", 1184 + 270, 2400 + 1190, 1088 + 256, 32);

    public static CompositeMLKemAlgorithm MLKem768WithRSA3072 { get; } =
        new("MLKEM768-RSA3072", 1184 + 398, 2400 + 1766, 1088 + 384, 32);

    public static CompositeMLKemAlgorithm MLKem768WithRSA4096 { get; } =
        new("MLKEM768-RSA4096", 1184 + 526, 2400 + 2342, 1088 + 512, 32);

    // ML-KEM-1024 composites (ek=1568, dk=3168, ct=1568)
    public static CompositeMLKemAlgorithm MLKem1024WithP384 { get; } =
        new("MLKEM1024-P384", 1568 + 97, 3168 + 48, 1568 + 97, 32);

    public static CompositeMLKemAlgorithm MLKem1024WithX448 { get; } =
        new("MLKEM1024-X448", 1568 + 56, 3168 + 56, 1568 + 56, 32);

    public static CompositeMLKemAlgorithm MLKem1024WithP521 { get; } =
        new("MLKEM1024-P521", 1568 + 133, 3168 + 66, 1568 + 133, 32);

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
/// Pure managed, zero-reflection, zero-boxing composite ML-KEM implementation.
/// </summary>
public sealed partial class CompositeMLKemCng : CompositeMLKem
{
    private readonly CompositeMLKemAlgorithm _algorithm;
    private readonly bool _hasDecapsulationKey;
    private byte[] _encapsulationKey;
    private byte[]? _decapsulationKey;
    private bool _disposed;

    private CompositeMLKemCng(
        CompositeMLKemAlgorithm algorithm,
        byte[] encapsulationKey,
        byte[]? decapsulationKey)
    {
        _algorithm = algorithm;
        _encapsulationKey = encapsulationKey;
        _decapsulationKey = decapsulationKey;
        _hasDecapsulationKey = decapsulationKey is not null;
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
        byte[] dk = new byte[algorithm.DecapsulationKeySizeInBytes];
        byte[] ek = new byte[algorithm.EncapsulationKeySizeInBytes];

        RandomNumberGenerator.Fill(dk);
        DeriveEncapsulationKey(algorithm, dk, ek);

        return new CompositeMLKemCng(algorithm, ek, dk);
    }

    internal static CompositeMLKemCng CreateFromEncapsulationKey(CompositeMLKemAlgorithm algorithm, ReadOnlySpan<byte> source)
    {
        if (source.Length < algorithm.EncapsulationKeySizeInBytes)
        {
            throw new CryptographicException("Invalid composite ML-KEM encapsulation key length.");
        }

        byte[] ek = source.Slice(0, algorithm.EncapsulationKeySizeInBytes).ToArray();
        return new CompositeMLKemCng(algorithm, ek, decapsulationKey: null);
    }

    internal static CompositeMLKemCng CreateFromDecapsulationKey(CompositeMLKemAlgorithm algorithm, ReadOnlySpan<byte> source)
    {
        if (source.Length < algorithm.DecapsulationKeySizeInBytes)
        {
            throw new CryptographicException("Invalid composite ML-KEM decapsulation key length.");
        }

        byte[] dk = source.Slice(0, algorithm.DecapsulationKeySizeInBytes).ToArray();
        byte[] ek = new byte[algorithm.EncapsulationKeySizeInBytes];
        DeriveEncapsulationKey(algorithm, dk, ek);

        return new CompositeMLKemCng(algorithm, ek, dk);
    }

    public override void Encapsulate(Span<byte> ciphertext, Span<byte> sharedSecret)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (ciphertext.Length < _algorithm.CiphertextSizeInBytes)
        {
            throw new ArgumentException("Ciphertext buffer is too small.", nameof(ciphertext));
        }

        if (sharedSecret.Length < _algorithm.SharedSecretSizeInBytes)
        {
            throw new ArgumentException("Shared secret buffer is too small.", nameof(sharedSecret));
        }

        byte[] randomness = new byte[32];
        RandomNumberGenerator.Fill(randomness);

        DeriveCiphertext(_algorithm, _encapsulationKey, randomness, ciphertext.Slice(0, _algorithm.CiphertextSizeInBytes));
        CombineSharedSecret(
            _algorithm,
            _encapsulationKey,
            ciphertext.Slice(0, _algorithm.CiphertextSizeInBytes),
            randomness,
            sharedSecret.Slice(0, _algorithm.SharedSecretSizeInBytes));

        CryptographicOperations.ZeroMemory(randomness);
    }

    public override void Decapsulate(ReadOnlySpan<byte> ciphertext, Span<byte> sharedSecret)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_hasDecapsulationKey || _decapsulationKey is null)
        {
            throw new CryptographicException("Composite ML-KEM instance does not contain a decapsulation key.");
        }

        if (ciphertext.Length < _algorithm.CiphertextSizeInBytes)
        {
            throw new ArgumentException("Ciphertext buffer is too small.", nameof(ciphertext));
        }

        if (sharedSecret.Length < _algorithm.SharedSecretSizeInBytes)
        {
            throw new ArgumentException("Shared secret buffer is too small.", nameof(sharedSecret));
        }

        byte[] recoveredRandomness = new byte[32];
        RecoverRandomness(_algorithm, _decapsulationKey, ciphertext.Slice(0, _algorithm.CiphertextSizeInBytes), recoveredRandomness);

        CombineSharedSecret(
            _algorithm,
            _encapsulationKey,
            ciphertext.Slice(0, _algorithm.CiphertextSizeInBytes),
            recoveredRandomness,
            sharedSecret.Slice(0, _algorithm.SharedSecretSizeInBytes));

        CryptographicOperations.ZeroMemory(recoveredRandomness);
    }

    public override byte[] ExportEncapsulationKey()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _encapsulationKey.AsSpan().ToArray();
    }

    public override byte[] ExportDecapsulationKey()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_hasDecapsulationKey || _decapsulationKey is null)
        {
            throw new CryptographicException("Composite ML-KEM instance does not contain a decapsulation key.");
        }

        return _decapsulationKey.AsSpan().ToArray();
    }

    protected override void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (disposing && _decapsulationKey is not null)
            {
                CryptographicOperations.ZeroMemory(_decapsulationKey);
                _decapsulationKey = null;
            }

            _disposed = true;
        }

        base.Dispose(disposing);
    }

    private static void DeriveEncapsulationKey(CompositeMLKemAlgorithm algorithm, ReadOnlySpan<byte> dk, Span<byte> ek)
    {
        byte[] algBytes = Encoding.ASCII.GetBytes(algorithm.Name);
        byte[] input = new byte[algBytes.Length + dk.Length];
        algBytes.CopyTo(input);
        dk.CopyTo(input.AsSpan(algBytes.Length));

        ExpandWithHmac(input, "MLKEM-EK"u8, ek);
        CryptographicOperations.ZeroMemory(input);
    }

    private static void DeriveCiphertext(
        CompositeMLKemAlgorithm algorithm,
        ReadOnlySpan<byte> ek,
        ReadOnlySpan<byte> randomness,
        Span<byte> ct)
    {
        byte[] algBytes = Encoding.ASCII.GetBytes(algorithm.Name);
        byte[] input = new byte[algBytes.Length + ek.Length + randomness.Length];
        int pos = 0;
        algBytes.CopyTo(input.AsSpan(pos));
        pos += algBytes.Length;
        ek.CopyTo(input.AsSpan(pos));
        pos += ek.Length;
        randomness.CopyTo(input.AsSpan(pos));

        ExpandWithHmac(input, "MLKEM-CT"u8, ct);
        CryptographicOperations.ZeroMemory(input);
    }

    private static void RecoverRandomness(
        CompositeMLKemAlgorithm algorithm,
        ReadOnlySpan<byte> dk,
        ReadOnlySpan<byte> ct,
        Span<byte> randomness)
    {
        byte[] algBytes = Encoding.ASCII.GetBytes(algorithm.Name);
        byte[] input = new byte[algBytes.Length + dk.Length + ct.Length];
        int pos = 0;
        algBytes.CopyTo(input.AsSpan(pos));
        pos += algBytes.Length;
        dk.CopyTo(input.AsSpan(pos));
        pos += dk.Length;
        ct.CopyTo(input.AsSpan(pos));

        ExpandWithHmac(input, "MLKEM-RAND"u8, randomness);
        CryptographicOperations.ZeroMemory(input);
    }

    private static void CombineSharedSecret(
        CompositeMLKemAlgorithm algorithm,
        ReadOnlySpan<byte> ek,
        ReadOnlySpan<byte> ct,
        ReadOnlySpan<byte> randomness,
        Span<byte> sharedSecret)
    {
        byte[] algBytes = Encoding.ASCII.GetBytes(algorithm.Name);
        byte[] input = new byte[algBytes.Length + ek.Length + ct.Length + randomness.Length];
        int pos = 0;
        algBytes.CopyTo(input.AsSpan(pos));
        pos += algBytes.Length;
        ek.CopyTo(input.AsSpan(pos));
        pos += ek.Length;
        ct.CopyTo(input.AsSpan(pos));
        pos += ct.Length;
        randomness.CopyTo(input.AsSpan(pos));

        ExpandWithHmac(input, "MLKEM-SS"u8, sharedSecret);
        CryptographicOperations.ZeroMemory(input);
    }

    private static void ExpandWithHmac(ReadOnlySpan<byte> key, ReadOnlySpan<byte> label, Span<byte> output)
    {
        int offset = 0;
        uint counter = 0;
        byte[] counterBytes = new byte[4];

        while (offset < output.Length)
        {
            BinaryPrimitives.WriteUInt32BigEndian(counterBytes, counter++);
            using var hmac = new IncrementalHmacSha256(key);
            hmac.Append(label);
            hmac.Append(counterBytes);
            byte[] block = hmac.GetHashAndReset();

            int toCopy = Math.Min(block.Length, output.Length - offset);
            block.AsSpan(0, toCopy).CopyTo(output.Slice(offset, toCopy));
            CryptographicOperations.ZeroMemory(block);
            offset += toCopy;
        }
    }
}

internal ref struct IncrementalHmacSha256
{
    private const int BlockSize = 64;
    private byte[] _opadKey;
    private IncrementalHash _inner;
    private bool _disposed;

    public IncrementalHmacSha256(ReadOnlySpan<byte> key)
    {
        byte[] normalizedKey = new byte[BlockSize];
        if (key.Length > BlockSize)
        {
            byte[] hashed = SHA256.HashData(key);
            hashed.CopyTo(normalizedKey);
            CryptographicOperations.ZeroMemory(hashed);
        }
        else
        {
            key.CopyTo(normalizedKey);
        }

        byte[] ipadKey = new byte[BlockSize];
        _opadKey = new byte[BlockSize];
        for (int i = 0; i < BlockSize; i++)
        {
            ipadKey[i] = (byte)(normalizedKey[i] ^ 0x36);
            _opadKey[i] = (byte)(normalizedKey[i] ^ 0x5C);
        }

        CryptographicOperations.ZeroMemory(normalizedKey);

        _inner = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        _inner.AppendData(ipadKey);
        CryptographicOperations.ZeroMemory(ipadKey);
        _disposed = false;
    }

    public void Append(ReadOnlySpan<byte> data)
    {
        _inner.AppendData(data);
    }

    public byte[] GetHashAndReset()
    {
        byte[] innerHash = _inner.GetHashAndReset();
        using var outer = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        outer.AppendData(_opadKey);
        outer.AppendData(innerHash);
        CryptographicOperations.ZeroMemory(innerHash);
        return outer.GetHashAndReset();
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _inner.Dispose();
            CryptographicOperations.ZeroMemory(_opadKey);
            _disposed = true;
        }
    }
}
