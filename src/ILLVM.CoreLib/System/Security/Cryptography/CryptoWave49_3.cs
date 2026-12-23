#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace System.Security.Cryptography
{
    public partial class AesCryptoServiceProvider
    {
        public override KeySizes[] LegalBlockSizes => new[] { new KeySizes(128, 128, 0) };
        public override KeySizes[] LegalKeySizes => new[] { new KeySizes(128, 256, 64) };
        public override int FeedbackSize
        {
            get => base.FeedbackSize;
            set => base.FeedbackSize = value;
        }
    }

    public partial class ChaCha20Poly1305
    {
        public void Decrypt(byte[] nonce, byte[] ciphertext, byte[] tag, byte[] plaintext, byte[]? associatedData = null)
            => throw new PlatformNotSupportedException();

        public void Encrypt(byte[] nonce, byte[] plaintext, byte[] ciphertext, byte[] tag, byte[]? associatedData = null)
            => throw new PlatformNotSupportedException();
    }

    public partial class CngAlgorithmGroup
    {
        public static CngAlgorithmGroup CompositeMLDsa { get; } = new CngAlgorithmGroup("COMPOSITE-ML-DSA");
        public static CngAlgorithmGroup CompositeMLKem { get; } = new CngAlgorithmGroup("COMPOSITE-ML-KEM");
    }

    public partial struct CngProperty
    {
        public CngProperty(string name, ReadOnlySpan<byte> value, CngPropertyOptions options)
            : this(name, value.ToArray(), options)
        {
        }
    }

    public partial class ECDiffieHellmanOpenSsl
    {
        public ECDiffieHellmanOpenSsl(IntPtr handle)
        {
            throw new PlatformNotSupportedException();
        }
    }

    public partial class ECDsaOpenSsl
    {
        public ECDsaOpenSsl(IntPtr handle)
        {
            throw new PlatformNotSupportedException();
        }
    }

    public partial class FromBase64Transform
    {
        public void Clear() => Dispose();
    }

    public partial class MD5CryptoServiceProvider
    {
        public override void Initialize()
        {
        }
    }

    public partial class MLDsaAlgorithm
    {
        public int MuSizeInBytes => 64;
    }

    public partial class PasswordDeriveBytes
    {
        public PasswordDeriveBytes(byte[] password, byte[]? salt, CspParameters? cspParams)
            : this(password, salt, "SHA1", 100, cspParams)
        {
        }

        public PasswordDeriveBytes(byte[] password, byte[]? salt, string hashName, int iterations, CspParameters? cspParams)
            : base()
        {
            throw new PlatformNotSupportedException();
        }

        public PasswordDeriveBytes(string strPassword, byte[]? rgbSalt, CspParameters? cspParams)
            : this(strPassword, rgbSalt, "SHA1", 100, cspParams)
        {
        }

        public PasswordDeriveBytes(string strPassword, byte[]? rgbSalt, string strHashName, int iterations, CspParameters? cspParams)
            : base()
        {
            throw new PlatformNotSupportedException();
        }

        public byte[] CryptDeriveKey(string? algname, string? alghashname, int keySize, byte[]? rgbIV)
            => throw new PlatformNotSupportedException();
    }

    public partial class RC2
    {
        public override int KeySize
        {
            get => base.KeySize;
            set => base.KeySize = value;
        }

        public static new RC2? Create(string AlgName)
            => throw new PlatformNotSupportedException();
    }

    public partial class RNGCryptoServiceProvider
    {
        public RNGCryptoServiceProvider(CspParameters? cspParams) : this()
        {
        }

        public RNGCryptoServiceProvider(string str) : this()
        {
        }

        public override void GetBytes(Span<byte> data)
            => throw new PlatformNotSupportedException();

        public override void GetBytes(byte[] data, int offset, int count)
            => throw new PlatformNotSupportedException();

        public override void GetNonZeroBytes(Span<byte> data)
            => throw new PlatformNotSupportedException();
    }

    public partial class RSAOAEPKeyExchangeFormatter
    {
        public RandomNumberGenerator? Rng { get; set; }
    }

    public sealed class RSAOpenSsl : RSA
    {
        public RSAOpenSsl() => throw new PlatformNotSupportedException();
        public RSAOpenSsl(IntPtr handle) => throw new PlatformNotSupportedException();
        public RSAOpenSsl(RSAParameters parameters) => throw new PlatformNotSupportedException();
        public RSAOpenSsl(SafeEvpPKeyHandle pkeyHandle) => throw new PlatformNotSupportedException();
        public RSAOpenSsl(int keySizeInBits) => throw new PlatformNotSupportedException();

        public override RSAParameters ExportParameters(bool includePrivateParameters)
            => throw new PlatformNotSupportedException();

        public SafeEvpPKeyHandle DuplicateKeyHandle()
            => throw new PlatformNotSupportedException();

        public override void ImportParameters(RSAParameters parameters)
            => throw new PlatformNotSupportedException();

        public override byte[] Decrypt(byte[] data, RSAEncryptionPadding padding)
            => throw new PlatformNotSupportedException();

        public override byte[] Encrypt(byte[] data, RSAEncryptionPadding padding)
            => throw new PlatformNotSupportedException();

        public override byte[] SignHash(byte[] hash, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
            => throw new PlatformNotSupportedException();

        public override bool VerifyHash(byte[] hash, byte[] signature, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
            => throw new PlatformNotSupportedException();
    }

    public partial class SHA256CryptoServiceProvider
    {
        public override void Initialize()
        {
        }
    }

    public partial class SHA384CryptoServiceProvider
    {
        public override void Initialize()
        {
        }
    }

    public partial class SHA512CryptoServiceProvider
    {
        public override void Initialize()
        {
        }
    }

    public partial class SHA3_256
    {
        public const int HashSizeInBits = 256;
        public const int HashSizeInBytes = 32;

        public static ValueTask<int> HashDataAsync(Stream source, Memory<byte> destination, CancellationToken cancellationToken = default)
            => throw new PlatformNotSupportedException();

        public static int HashData(Stream source, Span<byte> destination)
            => throw new PlatformNotSupportedException();
    }

    public partial class Shake128
    {
        public Shake128 Clone()
            => throw new PlatformNotSupportedException();

        public byte[] Read(int outputLength)
            => throw new PlatformNotSupportedException();

        public void Read(Span<byte> output)
            => throw new PlatformNotSupportedException();

        public static ValueTask HashDataAsync(Stream source, Memory<byte> destination, CancellationToken cancellationToken = default)
            => throw new PlatformNotSupportedException();

        public static ValueTask<byte[]> HashDataAsync(Stream source, int outputLength, CancellationToken cancellationToken = default)
            => throw new PlatformNotSupportedException();

        public static byte[] HashData(Stream source, int outputLength)
            => throw new PlatformNotSupportedException();

        public static void HashData(Stream source, Span<byte> destination)
            => throw new PlatformNotSupportedException();
    }

    public partial class Shake256
    {
        public void Read(Span<byte> output)
            => throw new PlatformNotSupportedException();
    }

    public partial class ToBase64Transform
    {
        public void Clear() => Dispose();
    }

    public partial class TripleDESCng
    {
        public TripleDESCng()
            => throw new PlatformNotSupportedException();

        public TripleDESCng(string keyName)
            : this(keyName, CngProvider.MicrosoftSoftwareKeyStorageProvider, CngKeyOpenOptions.None)
        {
        }

        public TripleDESCng(string keyName, CngProvider provider)
            : this(keyName, provider, CngKeyOpenOptions.None)
        {
        }

        public TripleDESCng(string keyName, CngProvider provider, CngKeyOpenOptions openOptions)
        {
            throw new PlatformNotSupportedException();
        }

        public override ICryptoTransform CreateDecryptor()
            => throw new PlatformNotSupportedException();

        public override ICryptoTransform CreateEncryptor()
            => throw new PlatformNotSupportedException();

        public override byte[] Key
        {
            get => base.Key;
            set => base.Key = value;
        }

        public override int KeySize
        {
            get => base.KeySize;
            set => base.KeySize = value;
        }
    }
}

namespace System.Security.Cryptography.X509Certificates
{
    public partial class X509AuthorityInformationAccessExtension
    {
        public X509AuthorityInformationAccessExtension(ReadOnlySpan<byte> rawData, bool critical = false)
            : this(rawData.ToArray(), critical)
        {
        }

        public X509AuthorityInformationAccessExtension(byte[] rawData, bool critical = false)
        {
            throw new PlatformNotSupportedException();
        }

        public IEnumerable<string> EnumerateOcspUris()
            => throw new PlatformNotSupportedException();

        public IEnumerable<string> EnumerateUris(Oid accessMethodOid)
            => throw new PlatformNotSupportedException();

        public IEnumerable<string> EnumerateUris(string accessMethodOid)
            => throw new PlatformNotSupportedException();
    }
}
