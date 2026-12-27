#nullable enable

using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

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
        {
            byte[] pkcs8 = Pkcs8PbeCodec.EncodeDsaPrivateKeyInfo(ExportParameters(includePrivateParameters: true));
            try
            {
                return Pkcs8PbeCodec.TryCopyTo(Pkcs8PbeCodec.EncryptPrivateKeyInfo(pkcs8, passwordBytes, pbeParameters), destination, out bytesWritten);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten)
        {
            byte[] pkcs8 = Pkcs8PbeCodec.EncodeDsaPrivateKeyInfo(ExportParameters(includePrivateParameters: true));
            try
            {
                return Pkcs8PbeCodec.TryCopyTo(Pkcs8PbeCodec.EncryptPrivateKeyInfo(pkcs8, password, pbeParameters), destination, out bytesWritten);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public override bool TryExportPkcs8PrivateKey(Span<byte> destination, out int bytesWritten)
            => Pkcs8PbeCodec.TryCopyTo(Pkcs8PbeCodec.EncodeDsaPrivateKeyInfo(ExportParameters(includePrivateParameters: true)), destination, out bytesWritten);

        public override byte[] ExportPkcs8PrivateKey()
            => Pkcs8PbeCodec.EncodeDsaPrivateKeyInfo(ExportParameters(includePrivateParameters: true));

        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters)
        {
            byte[] pkcs8 = Pkcs8PbeCodec.EncodeDsaPrivateKeyInfo(ExportParameters(includePrivateParameters: true));
            try
            {
                return Pkcs8PbeCodec.EncryptPrivateKeyInfo(pkcs8, passwordBytes, pbeParameters);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters)
        {
            byte[] pkcs8 = Pkcs8PbeCodec.EncodeDsaPrivateKeyInfo(ExportParameters(includePrivateParameters: true));
            try
            {
                return Pkcs8PbeCodec.EncryptPrivateKeyInfo(pkcs8, password, pbeParameters);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public override byte[] ExportSubjectPublicKeyInfo()
            => Pkcs8PbeCodec.EncodeDsaSubjectPublicKeyInfo(ExportParameters(includePrivateParameters: false));

        public override bool TryExportSubjectPublicKeyInfo(Span<byte> destination, out int bytesWritten)
            => Pkcs8PbeCodec.TryCopyTo(Pkcs8PbeCodec.EncodeDsaSubjectPublicKeyInfo(ExportParameters(includePrivateParameters: false)), destination, out bytesWritten);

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
        {
            DSAParameters p = ExportParameters(includePrivateParameters);
            var sb = new StringBuilder();
            sb.Append("<DSAKeyValue>");
            if (p.P is not null) sb.Append("<P>").Append(Convert.ToBase64String(p.P)).Append("</P>");
            if (p.Q is not null) sb.Append("<Q>").Append(Convert.ToBase64String(p.Q)).Append("</Q>");
            if (p.G is not null) sb.Append("<G>").Append(Convert.ToBase64String(p.G)).Append("</G>");
            if (p.Y is not null) sb.Append("<Y>").Append(Convert.ToBase64String(p.Y)).Append("</Y>");
            if (p.J is not null) sb.Append("<J>").Append(Convert.ToBase64String(p.J)).Append("</J>");
            if (p.Seed is not null)
            {
                sb.Append("<Seed>").Append(Convert.ToBase64String(p.Seed)).Append("</Seed>");
                sb.Append("<PgenCounter>").Append(Convert.ToBase64String(BitConverter.GetBytes(p.Counter))).Append("</PgenCounter>");
            }
            if (includePrivateParameters && p.X is not null)
                sb.Append("<X>").Append(Convert.ToBase64String(p.X)).Append("</X>");
            sb.Append("</DSAKeyValue>");
            return sb.ToString();
        }

        public override void FromXmlString(string xmlString)
        {
            ArgumentNullException.ThrowIfNull(xmlString);
            DSAParameters p = new DSAParameters
            {
                P = ReadXmlBase64(xmlString, "P"),
                Q = ReadXmlBase64(xmlString, "Q"),
                G = ReadXmlBase64(xmlString, "G"),
                Y = ReadXmlBase64(xmlString, "Y"),
                J = ReadXmlBase64(xmlString, "J"),
                X = ReadXmlBase64(xmlString, "X"),
                Seed = ReadXmlBase64(xmlString, "Seed")
            };
            byte[]? counterBytes = ReadXmlBase64(xmlString, "PgenCounter");
            if (counterBytes is not null && counterBytes.Length >= 4)
                p.Counter = BitConverter.ToInt32(counterBytes, 0);
            ImportParameters(p);
        }

        private static byte[]? ReadXmlBase64(string xml, string tag)
        {
            string open = "<" + tag + ">";
            string close = "</" + tag + ">";
            int s = xml.IndexOf(open, StringComparison.Ordinal);
            if (s < 0) return null;
            s += open.Length;
            int e = xml.IndexOf(close, s, StringComparison.Ordinal);
            if (e < 0) return null;
            string inner = xml.Substring(s, e - s).Trim();
            return inner.Length == 0 ? null : Convert.FromBase64String(inner);
        }

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, ReadOnlySpan<byte> source, out int bytesRead)
        {
            byte[] pkcs8 = Pkcs8PbeCodec.DecryptPrivateKeyInfo(source, passwordBytes, out bytesRead);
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

        public override void ImportFromEncryptedPem(ReadOnlySpan<char> input, ReadOnlySpan<byte> passwordBytes)
        {
            if (!PemEncoding.TryFind(input, out PemFields fields))
                throw new ArgumentException("No PEM-encoded data found.", nameof(input));
            ReadOnlySpan<char> label = input[fields.Label];
            if (!label.SequenceEqual("ENCRYPTED PRIVATE KEY".AsSpan()))
                throw new ArgumentException("Expected ENCRYPTED PRIVATE KEY PEM block.", nameof(input));
            byte[] der = Convert.FromBase64String(input[fields.Base64Data].ToString());
            ImportEncryptedPkcs8PrivateKey(passwordBytes, der, out _);
        }

        public override void ImportFromEncryptedPem(ReadOnlySpan<char> input, ReadOnlySpan<char> password)
        {
            if (!PemEncoding.TryFind(input, out PemFields fields))
                throw new ArgumentException("No PEM-encoded data found.", nameof(input));
            ReadOnlySpan<char> label = input[fields.Label];
            if (!label.SequenceEqual("ENCRYPTED PRIVATE KEY".AsSpan()))
                throw new ArgumentException("Expected ENCRYPTED PRIVATE KEY PEM block.", nameof(input));
            byte[] der = Convert.FromBase64String(input[fields.Base64Data].ToString());
            ImportEncryptedPkcs8PrivateKey(password, der, out _);
        }

        public override void ImportFromPem(ReadOnlySpan<char> input)
        {
            if (!PemEncoding.TryFind(input, out PemFields fields))
                throw new ArgumentException("No PEM-encoded data found.", nameof(input));
            ReadOnlySpan<char> label = input[fields.Label];
            byte[] der = Convert.FromBase64String(input[fields.Base64Data].ToString());
            if (label.SequenceEqual("PRIVATE KEY".AsSpan()))
            {
                ImportPkcs8PrivateKey(der, out _);
                return;
            }
            if (label.SequenceEqual("PUBLIC KEY".AsSpan()))
            {
                ImportSubjectPublicKeyInfo(der, out _);
                return;
            }
            throw new ArgumentException($"Unsupported PEM label '{label.ToString()}' for DSA.", nameof(input));
        }

        public override void ImportPkcs8PrivateKey(ReadOnlySpan<byte> source, out int bytesRead)
        {
            DSAParameters p = Pkcs8PbeCodec.DecodeDsaPrivateKeyInfo(source, out bytesRead);
            ImportParameters(p);
        }

        public override void ImportSubjectPublicKeyInfo(ReadOnlySpan<byte> source, out int bytesRead)
        {
            DSAParameters p = Pkcs8PbeCodec.DecodeDsaSubjectPublicKeyInfo(source, out bytesRead);
            ImportParameters(p);
        }
    }

    public sealed partial class DSACng
    {
        private CngKey? _key;

        public DSACng(CngKey key)
        {
            _key = key ?? throw new ArgumentNullException(nameof(key));
        }

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten)
            => base.TryExportEncryptedPkcs8PrivateKey(passwordBytes, pbeParameters, destination, out bytesWritten);

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten)
            => base.TryExportEncryptedPkcs8PrivateKey(password, pbeParameters, destination, out bytesWritten);

        public override bool TryExportPkcs8PrivateKey(Span<byte> destination, out int bytesWritten)
            => base.TryExportPkcs8PrivateKey(destination, out bytesWritten);

        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters)
        {
            byte[] pkcs8 = Pkcs8PbeCodec.EncodeDsaPrivateKeyInfo(ExportParameters(includePrivateParameters: true));
            try
            {
                return Pkcs8PbeCodec.EncryptPrivateKeyInfo(pkcs8, passwordBytes, pbeParameters);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters)
        {
            byte[] pkcs8 = Pkcs8PbeCodec.EncodeDsaPrivateKeyInfo(ExportParameters(includePrivateParameters: true));
            try
            {
                return Pkcs8PbeCodec.EncryptPrivateKeyInfo(pkcs8, password, pbeParameters);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        public CngKey Key => _key ??= CngKey.Create(new CngAlgorithm("DSA"));

        public override KeySizes[] LegalKeySizes => new[] { new KeySizes(512, 1024, 64), new KeySizes(2048, 3072, 1024) };

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, ReadOnlySpan<byte> source, out int bytesRead)
            => base.ImportEncryptedPkcs8PrivateKey(passwordBytes, source, out bytesRead);

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source, out int bytesRead)
            => base.ImportEncryptedPkcs8PrivateKey(password, source, out bytesRead);
    }

    public sealed partial class DSACryptoServiceProvider
    {
        private static volatile bool s_useMachineKeyStore;

        private CspParameters? _cspParameters;
        private long _cspHandle;

        public DSACryptoServiceProvider(CspParameters parameters)
            : this(1024, parameters)
        {
        }

        public DSACryptoServiceProvider(int dwKeySize, CspParameters parameters)
            : this(dwKeySize)
        {
            _cspParameters = parameters ?? new CspParameters(13);
            const int CRYPT_VERIFYCONTEXT = unchecked((int)0xF0000000);
            int provType = _cspParameters.ProviderType != 0 ? _cspParameters.ProviderType : 13; // PROV_DSS_DH
            _cspHandle = NCryptWin32Native.illvm_csp_acquire_context(
                _cspParameters.KeyContainerName,
                _cspParameters.ProviderName,
                provType,
                string.IsNullOrEmpty(_cspParameters.KeyContainerName) ? CRYPT_VERIFYCONTEXT : 0);
        }

        public bool VerifyData(byte[] buffer, byte[] signature)
            => VerifyData(buffer, signature, HashAlgorithmName.SHA1);

        public byte[] ExportCspBlob(bool includePrivateParameters)
        {
            DSAParameters p = ExportParameters(includePrivateParameters);
            if (p.P is null || p.Q is null || p.G is null)
                throw new CryptographicException("DSA parameters P, Q, and G are required.");
            int pLen = p.P.Length;
            int qLen = p.Q.Length;
            using var ms = new MemoryStream();
            using var bw = new BinaryWriter(ms);
            // Win32 PUBLICKEYSTRUC (8 bytes) + DSSPUBKEY (8 bytes)
            bw.Write(includePrivateParameters ? (byte)0x07 : (byte)0x06); // PRIVATEKEYBLOB / PUBLICKEYBLOB
            bw.Write((byte)0x02); // CUR_BLOB_VERSION
            bw.Write((ushort)0);  // reserved
            bw.Write(0x00002200u); // CALG_DSS_SIGN
            bw.Write(includePrivateParameters ? 0x32535344u : 0x31535344u); // "DSS2" / "DSS1"
            bw.Write((uint)(pLen * 8));
            WriteReversedFixed(bw, p.P, pLen);
            WriteReversedFixed(bw, p.Q, qLen);
            WriteReversedFixed(bw, p.G, pLen);
            if (includePrivateParameters)
            {
                if (p.X is null) throw new CryptographicException("DSA private key parameter X is required.");
                WriteReversedFixed(bw, p.X, qLen);
            }
            else
            {
                if (p.Y is null) throw new CryptographicException("DSA public key parameter Y is required.");
                WriteReversedFixed(bw, p.Y, pLen);
            }
            bw.Write((uint)p.Counter);
            byte[] seed = new byte[20];
            if (p.Seed is not null)
                Array.Copy(p.Seed, seed, Math.Min(p.Seed.Length, 20));
            WriteReversedFixed(bw, seed, 20);
            bw.Flush();
            return ms.ToArray();
        }

        private static void WriteReversedFixed(BinaryWriter bw, byte[] bigEndian, int length)
        {
            for (int i = 0; i < length; i++)
            {
                int srcIdx = bigEndian.Length - 1 - i;
                bw.Write(srcIdx >= 0 ? bigEndian[srcIdx] : (byte)0);
            }
        }

        private static byte[] ReadReversedFixed(BinaryReader br, int length)
        {
            byte[] raw = br.ReadBytes(length);
            if (raw.Length != length) throw new CryptographicException("Truncated DSA CSP blob.");
            Array.Reverse(raw);
            return raw;
        }

        public byte[] SignData(Stream inputStream)
            => SignData(inputStream, HashAlgorithmName.SHA1);

        public byte[] SignData(byte[] buffer)
            => SignData(buffer, HashAlgorithmName.SHA1);

        public byte[] SignData(byte[] buffer, int offset, int count)
            => SignData(buffer, offset, count, HashAlgorithmName.SHA1);

        public CspKeyContainerInfo CspKeyContainerInfo => new CspKeyContainerInfo(_cspParameters ?? new CspParameters(13));

        public override KeySizes[] LegalKeySizes => new[] { new KeySizes(512, 1024, 64) };

        public static bool UseMachineKeyStore
        {
            get => s_useMachineKeyStore;
            set => s_useMachineKeyStore = value;
        }

        public void ImportCspBlob(byte[] keyBlob)
        {
            ArgumentNullException.ThrowIfNull(keyBlob);
            if (keyBlob.Length < 16)
                throw new CryptographicException("Invalid DSA CSP blob.");
            using var ms = new MemoryStream(keyBlob);
            using var br = new BinaryReader(ms);
            byte bType = br.ReadByte();
            _ = br.ReadByte();   // version
            _ = br.ReadUInt16(); // reserved
            _ = br.ReadUInt32(); // aiKeyAlg
            uint magic = br.ReadUInt32();
            bool isPrivate = bType == 0x07 && magic == 0x32535344u;
            if (!isPrivate && !(bType == 0x06 && magic == 0x31535344u))
                throw new CryptographicException("Invalid DSA CSP blob header.");

            int pLen = (int)(br.ReadUInt32() / 8);
            const int qLen = 20;
            byte[] p = ReadReversedFixed(br, pLen);
            byte[] q = ReadReversedFixed(br, qLen);
            byte[] g = ReadReversedFixed(br, pLen);
            DSAParameters parms = new DSAParameters { P = p, Q = q, G = g };
            if (isPrivate)
                parms.X = ReadReversedFixed(br, qLen);
            else
                parms.Y = ReadReversedFixed(br, pLen);
            if (ms.Length - ms.Position >= 24)
            {
                parms.Counter = (int)br.ReadUInt32();
                parms.Seed = ReadReversedFixed(br, 20);
            }
            ImportParameters(parms);
        }

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, ReadOnlySpan<byte> source, out int bytesRead)
            => base.ImportEncryptedPkcs8PrivateKey(passwordBytes, source, out bytesRead);

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source, out int bytesRead)
            => base.ImportEncryptedPkcs8PrivateKey(password, source, out bytesRead);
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
        {
            ArgumentNullException.ThrowIfNull(certificate);
            return certificate.PrivateKey as DSA;
        }

        public static DSA? GetDSAPublicKey(this X509Certificate2 certificate)
        {
            ArgumentNullException.ThrowIfNull(certificate);
            return certificate.PublicKey?.GetDSAPublicKey();
        }

        public static X509Certificate2 CopyWithPrivateKey(this X509Certificate2 certificate, DSA privateKey)
        {
            ArgumentNullException.ThrowIfNull(certificate);
            ArgumentNullException.ThrowIfNull(privateKey);
            var copy = new X509Certificate2(certificate.RawData);
            copy.PrivateKey = privateKey;
            return copy;
        }
    }

    public sealed class Pkcs12LoadLimitExceededException : CryptographicException
    {
        public Pkcs12LoadLimitExceededException(string? message) : base(message) { }
    }
}
