#nullable enable

using System;
using System.Buffers;
using System.Formats.Asn1;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace System.Formats.Asn1
{
    public enum UniversalTagNumber
    {
        EndOfContents = 0,
        Boolean = 1,
        Integer = 2,
        BitString = 3,
        OctetString = 4,
        Null = 5,
        ObjectIdentifier = 6,
        ObjectDescriptor = 7,
        External = 8,
        InstanceOf = 8,
        Real = 9,
        Enumerated = 10,
        Embedded = 11,
        UTF8String = 12,
        RelativeObjectIdentifier = 13,
        Time = 14,
        Sequence = 16,
        SequenceOf = 16,
        Set = 17,
        SetOf = 17,
        NumericString = 18,
        PrintableString = 19,
        T61String = 20,
        TeletexString = 20,
        VideotexString = 21,
        IA5String = 22,
        UtcTime = 23,
        GeneralizedTime = 24,
        GraphicString = 25,
        VisibleString = 26,
        ISO646String = 26,
        GeneralString = 27,
        UniversalString = 28,
        UnrestrictedCharacterString = 29,
        BMPString = 30,
        Date = 31,
        TimeOfDay = 32,
        DateTime = 33,
        Duration = 34,
        ObjectIdentifierIRI = 35,
        RelativeObjectIdentifierIRI = 36,
    }
}

namespace System.Security.Cryptography
{
    // Note: CngKeyCreationOptions enum values skipped per instructions (add the 3 new enum values directly).

    public partial class AesCcm
    {
        public int KeySizeInBytes => _key.Length;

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

    public partial class AesManaged
    {
        public override KeySizes[] LegalBlockSizes => base.LegalBlockSizes;

        public override KeySizes[] LegalKeySizes => base.LegalKeySizes;

        public override int FeedbackSize
        {
            get => base.FeedbackSize;
            set => base.FeedbackSize = value;
        }
    }

    internal static class NCryptWin32Native
    {
        [DllImport("illvm_runtime")]
        internal static extern long illvm_ncrypt_open_provider(string? providerName);

        [DllImport("illvm_runtime")]
        internal static extern long illvm_ncrypt_open_key(long hProv, string keyName, int openFlags);

        [DllImport("illvm_runtime")]
        internal static extern long illvm_ncrypt_create_key(long hProv, string algName, string? keyName, int flags);

        [DllImport("illvm_runtime")]
        internal static extern int illvm_ncrypt_finalize_key(long hKey);

        [DllImport("illvm_runtime")]
        internal static extern void illvm_ncrypt_free_object(long hObject);

        [DllImport("illvm_runtime")]
        internal static extern string illvm_ncrypt_get_string_prop(long hObj, string propName);

        [DllImport("illvm_runtime")]
        internal static extern byte[] illvm_ncrypt_export_key(long hKey, string blobType);

        [DllImport("illvm_runtime")]
        internal static extern long illvm_ncrypt_secret_agreement(long hPrivKey, long hPubKey);

        [DllImport("illvm_runtime")]
        internal static extern long illvm_csp_acquire_context(string? container, string? provider, int provType, int flags);

        [DllImport("illvm_runtime")]
        internal static extern void illvm_csp_release_context(long hProv);

        [DllImport("illvm_runtime")]
        internal static extern int illvm_ncrypt_delete_key(long hKey);

        [DllImport("illvm_runtime")]
        internal static extern byte[] illvm_ncrypt_sign_hash(long hKey, byte[] hash, int flags);

        [DllImport("illvm_runtime")]
        internal static extern int illvm_ncrypt_verify_signature(long hKey, byte[] hash, byte[] signature, int flags);

        [DllImport("illvm_runtime")]
        internal static extern byte[] illvm_ncrypt_encrypt(long hKey, byte[] data, int flags);

        [DllImport("illvm_runtime")]
        internal static extern byte[] illvm_ncrypt_decrypt(long hKey, byte[] data, int flags);
    }

    public partial class CngKey
    {
        public static CngKey Open(SafeNCryptKeyHandle keyHandle, CngKeyHandleOpenOptions keyHandleOpenOptions)
        {
            if (keyHandle == null) throw new ArgumentNullException(nameof(keyHandle));
            if (keyHandle.IsInvalid) throw new ArgumentException("Invalid NCrypt key handle.", nameof(keyHandle));
            long raw = keyHandle.DangerousGetHandle().ToInt64();
            string algName = NCryptWin32Native.illvm_ncrypt_get_string_prop(raw, "Algorithm Name");
            string keyName = NCryptWin32Native.illvm_ncrypt_get_string_prop(raw, "Name");
            var alg = !string.IsNullOrEmpty(algName) ? new CngAlgorithm(algName) : CngAlgorithm.Rsa;
            var key = CngKey.Create(alg, string.IsNullOrEmpty(keyName) ? null : keyName);
            key.SetNativeHandlesInternal(keyHandle, new SafeNCryptProviderHandle());
            return key;
        }
    }

    public partial class DES
    {
        public override byte[] Key
        {
            get => base.Key;
            set => base.Key = value;
        }
    }

    public partial class ECDiffieHellmanCng
    {
        public SafeNCryptSecretHandle DeriveSecretAgreementHandle(CngKey otherPartyPublicKey)
        {
            if (otherPartyPublicKey == null) throw new ArgumentNullException(nameof(otherPartyPublicKey));
            long privH = Key.Handle.IsInvalid ? 0 : Key.Handle.DangerousGetHandle().ToInt64();
            long pubH = otherPartyPublicKey.Handle.IsInvalid ? 0 : otherPartyPublicKey.Handle.DangerousGetHandle().ToInt64();
            long hSecret = (privH != 0 && pubH != 0) ? NCryptWin32Native.illvm_ncrypt_secret_agreement(privH, pubH) : 0;
            var handle = new SafeNCryptSecretHandle();
            if (hSecret != 0) handle.SetNativeHandleInternal(new IntPtr(hSecret));
            return handle;
        }

        public SafeNCryptSecretHandle DeriveSecretAgreementHandle(ECDiffieHellmanPublicKey otherPartyPublicKey)
        {
            if (otherPartyPublicKey == null) throw new ArgumentNullException(nameof(otherPartyPublicKey));
            if (otherPartyPublicKey is ECDiffieHellmanCngPublicKey cngPub)
                return DeriveSecretAgreementHandle(cngPub.Import());
            return new SafeNCryptSecretHandle();
        }

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) =>
            Pkcs8PbeCodec.TryCopyTo(ExportEncryptedPkcs8PrivateKey(password, pbeParameters), destination, out bytesWritten);

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) =>
            Pkcs8PbeCodec.TryCopyTo(ExportEncryptedPkcs8PrivateKey(password, pbeParameters), destination, out bytesWritten);

        public override bool TryExportPkcs8PrivateKey(Span<byte> destination, out int bytesWritten) =>
            Pkcs8PbeCodec.TryCopyTo(Pkcs8PbeCodec.EncodeEcPrivateKeyInfo(ExportParameters(includePrivateParameters: true)), destination, out bytesWritten);

        public override byte[] ExportPkcs8PrivateKey() =>
            Pkcs8PbeCodec.EncodeEcPrivateKeyInfo(ExportParameters(includePrivateParameters: true));

        public override byte[] ExportSubjectPublicKeyInfo() =>
            Asn1Helper.EncodeEcSubjectPublicKeyInfo(ExportParameters(includePrivateParameters: false));

        public override bool TryExportSubjectPublicKeyInfo(Span<byte> destination, out int bytesWritten) =>
            Pkcs8PbeCodec.TryCopyTo(ExportSubjectPublicKeyInfo(), destination, out bytesWritten);

        public override void ImportSubjectPublicKeyInfo(ReadOnlySpan<byte> source, out int bytesRead)
        {
            ECParameters p = Asn1Helper.DecodeEcSubjectPublicKeyInfo(source, out bytesRead);
            ImportParameters(p);
        }

        public override byte[] DeriveKeyFromHmac(ECDiffieHellmanPublicKey otherPartyPublicKey, HashAlgorithmName hashAlgorithm, byte[]? hmacKey, byte[]? secretPrepend, byte[]? secretAppend)
        {
            ArgumentNullException.ThrowIfNull(otherPartyPublicKey);
            if (string.IsNullOrEmpty(hashAlgorithm.Name))
                throw new ArgumentException("Hash algorithm name cannot be null or empty.", nameof(hashAlgorithm));

            byte[] raw = DeriveRawSecretAgreement(otherPartyPublicKey);
            byte[] key = hmacKey ?? raw;
            int total = (secretPrepend?.Length ?? 0) + raw.Length + (secretAppend?.Length ?? 0);
            byte[] combined = new byte[total];
            int offset = 0;
            if (secretPrepend is not null)
            {
                Buffer.BlockCopy(secretPrepend, 0, combined, offset, secretPrepend.Length);
                offset += secretPrepend.Length;
            }
            Buffer.BlockCopy(raw, 0, combined, offset, raw.Length);
            offset += raw.Length;
            if (secretAppend is not null)
            {
                Buffer.BlockCopy(secretAppend, 0, combined, offset, secretAppend.Length);
            }
            try
            {
                return CryptographicOperations.HmacData(hashAlgorithm, key, combined);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(raw);
                CryptographicOperations.ZeroMemory(combined);
            }
        }

        public byte[] DeriveKeyMaterial(CngKey otherPartyPublicKey)
        {
            ArgumentNullException.ThrowIfNull(otherPartyPublicKey);
            using var otherEcdh = new ECDiffieHellmanCng(otherPartyPublicKey);
            return DeriveKeyMaterial(otherEcdh.PublicKey);
        }

        public override byte[] DeriveKeyTls(ECDiffieHellmanPublicKey otherPartyPublicKey, byte[] prfLabel, byte[] prfSeed)
        {
            ArgumentNullException.ThrowIfNull(otherPartyPublicKey);
            ArgumentNullException.ThrowIfNull(prfLabel);
            ArgumentNullException.ThrowIfNull(prfSeed);
            byte[] raw = DeriveRawSecretAgreement(otherPartyPublicKey);
            try
            {
                return DeriveKeyTls(raw, prfLabel, prfSeed);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(raw);
            }
        }

        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> password, PbeParameters pbeParameters)
        {
            byte[] pkcs8 = Pkcs8PbeCodec.EncodeEcPrivateKeyInfo(ExportParameters(includePrivateParameters: true));
            try
            {
                return Pkcs8PbeCodec.EncryptPrivateKeyInfo(pkcs8, password, pbeParameters);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters)
        {
            byte[] pkcs8 = Pkcs8PbeCodec.EncodeEcPrivateKeyInfo(ExportParameters(includePrivateParameters: true));
            try
            {
                return Pkcs8PbeCodec.EncryptPrivateKeyInfo(pkcs8, password, pbeParameters);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public override KeySizes[] LegalKeySizes => new[] { new KeySizes(256, 384, 128), new KeySizes(521, 521, 0) };

        public override int KeySize
        {
            get => KeySizeValue;
            set
            {
                if (value != 256 && value != 384 && value != 521)
                    throw new CryptographicException("Specified key is not a valid size for this algorithm.");
                if (KeySizeValue != value)
                {
                    KeySizeValue = value;
                    _key = CngKey.Create(AlgorithmForKeySize(value, isEcdsa: false));
                    _key.SetKeySizeInternal(value);
                }
            }
        }

        public string ToXmlString(ECKeyXmlFormat format)
        {
            if (format != ECKeyXmlFormat.Rfc4050)
                throw new ArgumentOutOfRangeException(nameof(format));
            ECParameters p = ExportParameters(includePrivateParameters: false);
            return EcXmlHelper.ToRfc4050Xml("ECDHKeyValue", p);
        }

        public void FromXmlString(string xmlString, ECKeyXmlFormat format)
        {
            ArgumentNullException.ThrowIfNull(xmlString);
            if (format != ECKeyXmlFormat.Rfc4050)
                throw new ArgumentOutOfRangeException(nameof(format));
            ImportParameters(EcXmlHelper.FromRfc4050Xml(xmlString));
        }

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> password, ReadOnlySpan<byte> source, out int bytesRead)
        {
            byte[] pkcs8 = Pkcs8PbeCodec.DecryptPrivateKeyInfo(source, password, out bytesRead);
            try
            {
                ImportPkcs8PrivateKey(pkcs8, out _);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source, out int bytesRead)
        {
            byte[] pkcs8 = Pkcs8PbeCodec.DecryptPrivateKeyInfo(source, password, out bytesRead);
            try
            {
                ImportPkcs8PrivateKey(pkcs8, out _);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public override void ImportPkcs8PrivateKey(ReadOnlySpan<byte> source, out int bytesRead)
        {
            ECParameters p = Pkcs8PbeCodec.DecodeEcPrivateKeyInfo(source, out bytesRead);
            ImportParameters(p);
        }
    }

    public partial class RC2CryptoServiceProvider
    {
        public override int EffectiveKeySize
        {
            get => base.EffectiveKeySize;
            set => base.EffectiveKeySize = value;
        }
    }

    public partial class RSACng
    {
        public override bool TryDecrypt(ReadOnlySpan<byte> data, Span<byte> destination, RSAEncryptionPadding padding, out int bytesWritten)
        {
            byte[] decrypted = Decrypt(data.ToArray(), padding);
            if (decrypted.Length > destination.Length)
            {
                bytesWritten = 0;
                return false;
            }
            decrypted.AsSpan().CopyTo(destination);
            bytesWritten = decrypted.Length;
            return true;
        }

        public override bool TryEncrypt(ReadOnlySpan<byte> data, Span<byte> destination, RSAEncryptionPadding padding, out int bytesWritten)
        {
            byte[] encrypted = Encrypt(data.ToArray(), padding);
            if (encrypted.Length > destination.Length)
            {
                bytesWritten = 0;
                return false;
            }
            encrypted.AsSpan().CopyTo(destination);
            bytesWritten = encrypted.Length;
            return true;
        }

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) =>
            Pkcs8PbeCodec.TryCopyTo(ExportEncryptedPkcs8PrivateKey(password, pbeParameters), destination, out bytesWritten);

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten) =>
            Pkcs8PbeCodec.TryCopyTo(ExportEncryptedPkcs8PrivateKey(password, pbeParameters), destination, out bytesWritten);

        public override bool TryExportPkcs8PrivateKey(Span<byte> destination, out int bytesWritten) =>
            Pkcs8PbeCodec.TryCopyTo(Asn1Helper.EncodeRsaPkcs8PrivateKey(ExportParameters(includePrivateParameters: true)), destination, out bytesWritten);

        public override bool TrySignHash(ReadOnlySpan<byte> hash, Span<byte> destination, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding, out int bytesWritten)
        {
            byte[] signature = SignHash(hash.ToArray(), hashAlgorithm, padding);
            if (signature.Length > destination.Length)
            {
                bytesWritten = 0;
                return false;
            }
            signature.AsSpan().CopyTo(destination);
            bytesWritten = signature.Length;
            return true;
        }

        public override bool VerifyHash(ReadOnlySpan<byte> hash, ReadOnlySpan<byte> signature, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding) =>
            VerifyHash(hash.ToArray(), signature.ToArray(), hashAlgorithm, padding);

        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> password, PbeParameters pbeParameters)
        {
            byte[] pkcs8 = Asn1Helper.EncodeRsaPkcs8PrivateKey(ExportParameters(includePrivateParameters: true));
            try
            {
                return Pkcs8PbeCodec.EncryptPrivateKeyInfo(pkcs8, password, pbeParameters);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters)
        {
            byte[] pkcs8 = Asn1Helper.EncodeRsaPkcs8PrivateKey(ExportParameters(includePrivateParameters: true));
            try
            {
                return Pkcs8PbeCodec.EncryptPrivateKeyInfo(pkcs8, password, pbeParameters);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> password, ReadOnlySpan<byte> source, out int bytesRead)
        {
            byte[] pkcs8 = Pkcs8PbeCodec.DecryptPrivateKeyInfo(source, password, out bytesRead);
            try
            {
                ImportPkcs8PrivateKey(pkcs8, out _);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source, out int bytesRead)
        {
            byte[] pkcs8 = Pkcs8PbeCodec.DecryptPrivateKeyInfo(source, password, out bytesRead);
            try
            {
                ImportPkcs8PrivateKey(pkcs8, out _);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public override void ImportPkcs8PrivateKey(ReadOnlySpan<byte> source, out int bytesRead)
        {
            (string oid, _, byte[] privKeyBytes, int read) = Pkcs8PbeCodec.DecodePrivateKeyInfo(source);
            if (!string.Equals(oid, Asn1Helper.OidRsaEncryption, StringComparison.Ordinal))
                throw new CryptographicException($"Expected RSA OID '{Asn1Helper.OidRsaEncryption}', got '{oid}'.");
            RSAParameters p = Asn1Helper.DecodeRsaPrivateKeyPkcs1(privKeyBytes, out _);
            ImportParameters(p);
            bytesRead = read;
        }
    }

    public partial class SHA1CryptoServiceProvider
    {
        public override void Initialize() { }
    }

    public partial class SHA1Managed
    {
        public override void Initialize() { }
    }

    public partial class SHA256Managed
    {
        public override void Initialize() { }
    }

    public partial class SHA384Managed
    {
        public override void Initialize() { }
    }

    public partial class SHA512Managed
    {
        public override void Initialize() { }
    }

    public partial class SHA3_384
    {
        public const int HashSizeInBits = 384;
        public const int HashSizeInBytes = 48;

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

    public partial class Shake256
    {
        public Shake256 Clone()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return new Shake256(_sponge.Clone());
        }

        public byte[] Read(int outputLength)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(outputLength);
            ObjectDisposedException.ThrowIf(_disposed, this);
            byte[] output = new byte[outputLength];
            _sponge.Squeeze(output);
            return output;
        }

        public static async ValueTask HashDataAsync(Stream source, Memory<byte> destination, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            using Shake256 hasher = new Shake256();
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
            using Shake256 hasher = new Shake256();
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

    public partial class TripleDES
    {
        public override byte[] Key
        {
            get => base.Key;
            set => base.Key = value;
        }

        public static new TripleDES? Create(string str)
        {
            ArgumentNullException.ThrowIfNull(str);
            if (str.Equals(nameof(TripleDES), StringComparison.OrdinalIgnoreCase) ||
                str.Equals("3DES", StringComparison.OrdinalIgnoreCase) ||
                str.Equals(nameof(TripleDESCryptoServiceProvider), StringComparison.OrdinalIgnoreCase) ||
                str.Equals("System.Security.Cryptography.TripleDES", StringComparison.OrdinalIgnoreCase) ||
                str.Equals("System.Security.Cryptography.TripleDESCryptoServiceProvider", StringComparison.OrdinalIgnoreCase))
            {
                return new TripleDESCryptoServiceProvider();
            }
            return null;
        }
    }

    public partial class TripleDESCryptoServiceProvider
    {
        public override byte[] IV
        {
            get => base.IV;
            set => base.IV = value;
        }

        public override byte[] Key
        {
            get => base.Key;
            set => base.Key = value;
        }
    }

    internal static class EcXmlHelper
    {
        public static string ToRfc4050Xml(string rootElement, ECParameters p)
        {
            string curveOid = Asn1Helper.GetCurveOid(p.Curve);
            string urn = curveOid switch
            {
                Asn1Helper.OidNistP256 => "urn:oid:1.2.840.10045.3.1.7",
                Asn1Helper.OidNistP384 => "urn:oid:1.3.132.0.34",
                Asn1Helper.OidNistP521 => "urn:oid:1.3.132.0.35",
                _ => "urn:oid:" + curveOid
            };
            string xStr = p.Q.X is not null ? Convert.ToBase64String(p.Q.X) : string.Empty;
            string yStr = p.Q.Y is not null ? Convert.ToBase64String(p.Q.Y) : string.Empty;
            return $"<{rootElement} xmlns=\"http://www.w3.org/2001/04/xmldsig-more#\"><DomainParameters><NamedCurve URN=\"{urn}\" /></DomainParameters><PublicKey><X Value=\"{xStr}\" xsi:type=\"PrimeFieldElemType\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" /><Y Value=\"{yStr}\" xsi:type=\"PrimeFieldElemType\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" /></PublicKey></{rootElement}>";
        }

        public static ECParameters FromRfc4050Xml(string xml)
        {
            string? urn = ExtractAttribute(xml, "URN=\"");
            if (string.IsNullOrEmpty(urn))
                throw new CryptographicException("Missing NamedCurve URN in RFC 4050 XML.");
            string oid = urn!.StartsWith("urn:oid:", StringComparison.OrdinalIgnoreCase) ? urn.Substring(8) : urn;

            int xIdx = xml.IndexOf("<X ", StringComparison.Ordinal);
            int yIdx = xml.IndexOf("<Y ", StringComparison.Ordinal);
            if (xIdx < 0 || yIdx < 0)
                throw new CryptographicException("Missing PublicKey X/Y elements in RFC 4050 XML.");

            string? xB64 = ExtractAttribute(xml.Substring(xIdx), "Value=\"");
            string? yB64 = ExtractAttribute(xml.Substring(yIdx), "Value=\"");
            if (xB64 is null || yB64 is null)
                throw new CryptographicException("Missing PublicKey X/Y Value attributes in RFC 4050 XML.");

            return new ECParameters
            {
                Curve = ECCurve.CreateFromValue(oid),
                Q = new ECPoint
                {
                    X = Convert.FromBase64String(xB64),
                    Y = Convert.FromBase64String(yB64)
                }
            };
        }

        private static string? ExtractAttribute(string xml, string prefix)
        {
            int start = xml.IndexOf(prefix, StringComparison.Ordinal);
            if (start < 0) return null;
            start += prefix.Length;
            int end = xml.IndexOf('"', start);
            if (end < 0) return null;
            return xml.Substring(start, end - start);
        }
    }

    public partial class X25519DiffieHellmanOpenSsl
    {
        public X25519DiffieHellmanOpenSsl(SafeEvpPKeyHandle pkeyHandle) =>
            throw new PlatformNotSupportedException();

        public SafeEvpPKeyHandle DuplicateKeyHandle() =>
            throw new PlatformNotSupportedException();
    }

    namespace X509Certificates
    {
        public partial class SubjectAlternativeNameBuilder
        {
            public void AddRegisteredId(string oid)
            {
                if (string.IsNullOrEmpty(oid))
                    throw new ArgumentException("OID cannot be null or empty.", nameof(oid));

                byte[] oidTlv = Asn1Helper.EncodeOid(oid);
                oidTlv[0] = 0x88; // RFC 5280 GeneralName registeredID [8] IMPLICIT OBJECT IDENTIFIER
                _entries.Add(oidTlv);
            }
        }

        public partial class X500DistinguishedNameBuilder
        {
            public void Add(Oid oid, string value, UniversalTagNumber? stringEncodingType = null)
            {
                ArgumentNullException.ThrowIfNull(oid);
                ArgumentNullException.ThrowIfNull(value);

                byte tag;
                byte[] valBytes;
                switch (stringEncodingType)
                {
                    case null:
                    case UniversalTagNumber.UTF8String:
                        tag = Asn1Helper.TagUtf8String;
                        valBytes = Encoding.UTF8.GetBytes(value);
                        break;
                    case UniversalTagNumber.PrintableString:
                        tag = 0x13;
                        valBytes = Encoding.ASCII.GetBytes(value);
                        break;
                    case UniversalTagNumber.IA5String:
                        tag = 0x16;
                        valBytes = Encoding.ASCII.GetBytes(value);
                        break;
                    case UniversalTagNumber.BMPString:
                        tag = 0x1E;
                        valBytes = Encoding.BigEndianUnicode.GetBytes(value);
                        break;
                    case UniversalTagNumber.T61String:
                        tag = 0x14;
                        valBytes = Encoding.ASCII.GetBytes(value);
                        break;
                    default:
                        throw new ArgumentException($"Unsupported UniversalTagNumber '{stringEncodingType}' for X.500 distinguished name.", nameof(stringEncodingType));
                }

                byte[] oidBytes = Asn1Helper.EncodeOid(oid.Value);
                byte[] atv = Asn1Helper.EncodeSequence(oidBytes, Asn1Helper.EncodeTlv(tag, valBytes));
                _rdns.Add(Asn1Helper.EncodeSet(atv));
            }

            public void Add(string oid, string value, UniversalTagNumber? stringEncodingType = null)
            {
                ArgumentNullException.ThrowIfNull(oid);
                Add(new Oid(oid), value, stringEncodingType);
            }
        }

    }
}
