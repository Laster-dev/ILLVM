#nullable enable
using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Text;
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
        {
            ArgumentNullException.ThrowIfNull(nonce);
            ArgumentNullException.ThrowIfNull(ciphertext);
            ArgumentNullException.ThrowIfNull(tag);
            ArgumentNullException.ThrowIfNull(plaintext);
            Decrypt(nonce.AsSpan(), ciphertext.AsSpan(), tag.AsSpan(), plaintext.AsSpan(), associatedData.AsSpan());
        }

        public void Encrypt(byte[] nonce, byte[] plaintext, byte[] ciphertext, byte[] tag, byte[]? associatedData = null)
        {
            ArgumentNullException.ThrowIfNull(nonce);
            ArgumentNullException.ThrowIfNull(plaintext);
            ArgumentNullException.ThrowIfNull(ciphertext);
            ArgumentNullException.ThrowIfNull(tag);
            Encrypt(nonce.AsSpan(), plaintext.AsSpan(), ciphertext.AsSpan(), tag.AsSpan(), associatedData.AsSpan());
        }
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
            : this(password, salt, hashName, iterations)
        {
            _ = cspParams;
        }

        public PasswordDeriveBytes(string strPassword, byte[]? rgbSalt, CspParameters? cspParams)
            : this(strPassword, rgbSalt, "SHA1", 100, cspParams)
        {
        }

        public PasswordDeriveBytes(string strPassword, byte[]? rgbSalt, string strHashName, int iterations, CspParameters? cspParams)
            : this(strPassword, rgbSalt, strHashName, iterations)
        {
            _ = cspParams;
        }

        public byte[] CryptDeriveKey(string? algname, string? alghashname, int keySize, byte[]? rgbIV)
        {
            int keyBytes = keySize > 0 ? (keySize + 7) / 8 : 16;
            string savedHash = _hashName;
            try
            {
                if (!string.IsNullOrEmpty(alghashname))
                    _hashName = alghashname!;
                Reset();
                return GetBytes(keyBytes);
            }
            finally
            {
                _hashName = savedHash;
            }
        }
    }

    public partial class RC2
    {
        public override int KeySize
        {
            get => base.KeySize;
            set => base.KeySize = value;
        }

        public static new RC2? Create(string AlgName)
        {
            ArgumentNullException.ThrowIfNull(AlgName);
            if (AlgName.Equals(nameof(RC2), StringComparison.OrdinalIgnoreCase) ||
                AlgName.Equals(nameof(RC2CryptoServiceProvider), StringComparison.OrdinalIgnoreCase) ||
                AlgName.Equals("System.Security.Cryptography.RC2", StringComparison.OrdinalIgnoreCase) ||
                AlgName.Equals("System.Security.Cryptography.RC2CryptoServiceProvider", StringComparison.OrdinalIgnoreCase))
            {
                return new RC2CryptoServiceProvider();
            }
            return null;
        }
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
        {
            ThrowIfDisposed();
            _inner.GetBytes(data);
        }

        public override void GetBytes(byte[] data, int offset, int count)
        {
            ThrowIfDisposed();
            _inner.GetBytes(data, offset, count);
        }

        public override void GetNonZeroBytes(Span<byte> data)
        {
            ThrowIfDisposed();
            _inner.GetNonZeroBytes(data);
        }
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

        public static async ValueTask<int> HashDataAsync(Stream source, Memory<byte> destination, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            if (destination.Length < HashSizeInBytes)
                throw new ArgumentException("Destination buffer is too small.", nameof(destination));

            byte[] hash = await HashDataAsync(source, cancellationToken).ConfigureAwait(false);
            hash.AsSpan().CopyTo(destination.Span);
            return HashSizeInBytes;
        }

        public static int HashData(Stream source, Span<byte> destination)
        {
            ArgumentNullException.ThrowIfNull(source);
            if (destination.Length < HashSizeInBytes)
                throw new ArgumentException("Destination buffer is too small.", nameof(destination));

            byte[] hash = HashData(source);
            hash.AsSpan().CopyTo(destination);
            return HashSizeInBytes;
        }
    }

    public partial class Shake128
    {
        public Shake128 Clone()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return new Shake128(_sponge.Clone());
        }

        public byte[] Read(int outputLength)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(outputLength);
            ObjectDisposedException.ThrowIf(_disposed, this);
            byte[] output = new byte[outputLength];
            _sponge.Squeeze(output);
            return output;
        }

        public void Read(Span<byte> output)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _sponge.Squeeze(output);
        }

        public static async ValueTask HashDataAsync(Stream source, Memory<byte> destination, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            using Shake128 hasher = new Shake128();
            byte[] buffer = ArrayPool<byte>.Shared.Rent(65536);
            try
            {
                int read;
                while ((read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false)) > 0)
                {
                    hasher.AppendData(buffer.AsSpan(0, read));
                }
                hasher.GetCurrentHash(destination.Span);
            }
            finally
            {
                Array.Clear(buffer, 0, buffer.Length);
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        public static async ValueTask<byte[]> HashDataAsync(Stream source, int outputLength, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentOutOfRangeException.ThrowIfNegative(outputLength);
            byte[] output = new byte[outputLength];
            await HashDataAsync(source, output.AsMemory(), cancellationToken).ConfigureAwait(false);
            return output;
        }

        public static byte[] HashData(Stream source, int outputLength)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentOutOfRangeException.ThrowIfNegative(outputLength);
            byte[] output = new byte[outputLength];
            HashData(source, output.AsSpan());
            return output;
        }

        public static void HashData(Stream source, Span<byte> destination)
        {
            ArgumentNullException.ThrowIfNull(source);
            using Shake128 hasher = new Shake128();
            byte[] buffer = ArrayPool<byte>.Shared.Rent(65536);
            try
            {
                int read;
                while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
                {
                    hasher.AppendData(buffer.AsSpan(0, read));
                }
                hasher.GetCurrentHash(destination);
            }
            finally
            {
                Array.Clear(buffer, 0, buffer.Length);
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }
    }

    public partial class Shake256
    {
        public void Read(Span<byte> output)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _sponge.Squeeze(output);
        }
    }

    public partial class ToBase64Transform
    {
        public void Clear() => Dispose();
    }

    public partial class TripleDESCng
    {
        public TripleDESCng()
        {
        }

        public TripleDESCng(string keyName)
            : this(keyName, CngProvider.MicrosoftSoftwareKeyStorageProvider, CngKeyOpenOptions.None)
        {
        }

        public TripleDESCng(string keyName, CngProvider provider)
            : this(keyName, provider, CngKeyOpenOptions.None)
        {
        }

        private CngKey? _cngKey;

        public TripleDESCng(string keyName, CngProvider provider, CngKeyOpenOptions openOptions)
        {
            if (string.IsNullOrEmpty(keyName)) throw new ArgumentNullException(nameof(keyName));
            if (provider == null) throw new ArgumentNullException(nameof(provider));
            long hProv = NCryptWin32Native.illvm_ncrypt_open_provider(provider.Provider);
            if (hProv == 0) throw new CryptographicException("Unable to open CNG storage provider '" + provider.Provider + "'.");
            long hKey = NCryptWin32Native.illvm_ncrypt_open_key(hProv, keyName, (int)openOptions);
            if (hKey == 0)
            {
                NCryptWin32Native.illvm_ncrypt_free_object(hProv);
                throw new CryptographicException("Key '" + keyName + "' does not exist in CNG provider '" + provider.Provider + "'.");
            }
            var kh = new Microsoft.Win32.SafeHandles.SafeNCryptKeyHandle();
            kh.SetNativeHandleInternal(new IntPtr(hKey));
            var ph = new Microsoft.Win32.SafeHandles.SafeNCryptProviderHandle();
            ph.SetNativeHandleInternal(new IntPtr(hProv));
            _cngKey = CngKey.Create(new CngAlgorithm("3DES"), keyName);
            _cngKey.SetNativeHandlesInternal(kh, ph);
        }

        public override ICryptoTransform CreateDecryptor()
            => base.CreateDecryptor();

        public override ICryptoTransform CreateEncryptor()
            => base.CreateEncryptor();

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
            : this(new AsnEncodedData(AuthorityInformationAccessOid, rawData ?? throw new ArgumentNullException(nameof(rawData))), critical)
        {
        }

        public IEnumerable<string> EnumerateOcspUris()
            => EnumerateOCSPUris();

        public IEnumerable<string> EnumerateUris(Oid accessMethodOid)
        {
            ArgumentNullException.ThrowIfNull(accessMethodOid);
            return EnumerateUris(accessMethodOid.Value);
        }

        public IEnumerable<string> EnumerateUris(string accessMethodOid)
        {
            ArgumentNullException.ThrowIfNull(accessMethodOid);
            List<string> results = new List<string>();
            ReadOnlySpan<byte> raw = RawData;
            if (!raw.IsEmpty)
            {
                int rootOff = 0;
                if (DerHelper.TryReadTlv(raw, ref rootOff, out byte rootTag, out ReadOnlySpan<byte> seqBytes, out _) && rootTag == 0x30)
                {
                    int seqOff = 0;
                    while (DerHelper.TryReadTlv(seqBytes, ref seqOff, out byte descTag, out ReadOnlySpan<byte> descBytes, out _))
                    {
                        if (descTag != 0x30) continue;
                        int descOff = 0;
                        if (DerHelper.TryReadTlv(descBytes, ref descOff, out byte oidTag, out ReadOnlySpan<byte> oidBytes, out _) && oidTag == 0x06)
                        {
                            string method = DerHelper.DecodeOid(oidBytes);
                            if (string.Equals(method, accessMethodOid, StringComparison.Ordinal) &&
                                DerHelper.TryReadTlv(descBytes, ref descOff, out byte locTag, out ReadOnlySpan<byte> locBytes, out _) && locTag == 0x86)
                            {
                                results.Add(Encoding.ASCII.GetString(locBytes));
                            }
                        }
                    }
                }
            }
            return results;
        }
    }
}
