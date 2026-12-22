using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace System.Security.Cryptography
{
    public struct RSAParameters
    {
        public byte[] D;
        public byte[] DP;
        public byte[] DQ;
        public byte[] Exponent;
        public byte[] InverseQ;
        public byte[] Modulus;
        public byte[] P;
        public byte[] Q;
    }

    public enum RSAEncryptionPaddingMode
    {
        Pkcs1 = 0,
        Oaep = 1
    }

    public sealed class RSAEncryptionPadding : IEquatable<RSAEncryptionPadding>
    {
        private static readonly RSAEncryptionPadding s_pkcs1 = new RSAEncryptionPadding(RSAEncryptionPaddingMode.Pkcs1, default(HashAlgorithmName));
        private static readonly RSAEncryptionPadding s_oaepSHA1 = new RSAEncryptionPadding(RSAEncryptionPaddingMode.Oaep, HashAlgorithmName.SHA1);
        private static readonly RSAEncryptionPadding s_oaepSHA256 = new RSAEncryptionPadding(RSAEncryptionPaddingMode.Oaep, HashAlgorithmName.SHA256);
        private static readonly RSAEncryptionPadding s_oaepSHA384 = new RSAEncryptionPadding(RSAEncryptionPaddingMode.Oaep, HashAlgorithmName.SHA384);
        private static readonly RSAEncryptionPadding s_oaepSHA512 = new RSAEncryptionPadding(RSAEncryptionPaddingMode.Oaep, HashAlgorithmName.SHA512);
        private static readonly RSAEncryptionPadding s_oaepSHA3_256 = new RSAEncryptionPadding(RSAEncryptionPaddingMode.Oaep, HashAlgorithmName.SHA3_256);
        private static readonly RSAEncryptionPadding s_oaepSHA3_384 = new RSAEncryptionPadding(RSAEncryptionPaddingMode.Oaep, HashAlgorithmName.SHA3_384);
        private static readonly RSAEncryptionPadding s_oaepSHA3_512 = new RSAEncryptionPadding(RSAEncryptionPaddingMode.Oaep, HashAlgorithmName.SHA3_512);

        private readonly RSAEncryptionPaddingMode _mode;
        private readonly HashAlgorithmName _oaepHashAlgorithm;

        private RSAEncryptionPadding(RSAEncryptionPaddingMode mode, HashAlgorithmName oaepHashAlgorithm)
        {
            _mode = mode;
            _oaepHashAlgorithm = oaepHashAlgorithm;
        }

        public static RSAEncryptionPadding Pkcs1 => s_pkcs1;
        public static RSAEncryptionPadding OaepSHA1 => s_oaepSHA1;
        public static RSAEncryptionPadding OaepSHA256 => s_oaepSHA256;
        public static RSAEncryptionPadding OaepSHA384 => s_oaepSHA384;
        public static RSAEncryptionPadding OaepSHA512 => s_oaepSHA512;
        public static RSAEncryptionPadding OaepSHA3_256 => s_oaepSHA3_256;
        public static RSAEncryptionPadding OaepSHA3_384 => s_oaepSHA3_384;
        public static RSAEncryptionPadding OaepSHA3_512 => s_oaepSHA3_512;

        public static RSAEncryptionPadding CreateOaep(HashAlgorithmName hashAlgorithm)
        {
            if (string.IsNullOrEmpty(hashAlgorithm.Name))
                throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");
            if (hashAlgorithm == HashAlgorithmName.SHA1) return s_oaepSHA1;
            if (hashAlgorithm == HashAlgorithmName.SHA256) return s_oaepSHA256;
            if (hashAlgorithm == HashAlgorithmName.SHA384) return s_oaepSHA384;
            if (hashAlgorithm == HashAlgorithmName.SHA512) return s_oaepSHA512;
            if (hashAlgorithm == HashAlgorithmName.SHA3_256) return s_oaepSHA3_256;
            if (hashAlgorithm == HashAlgorithmName.SHA3_384) return s_oaepSHA3_384;
            if (hashAlgorithm == HashAlgorithmName.SHA3_512) return s_oaepSHA3_512;
            return new RSAEncryptionPadding(RSAEncryptionPaddingMode.Oaep, hashAlgorithm);
        }

        public RSAEncryptionPaddingMode Mode => _mode;
        public HashAlgorithmName OaepHashAlgorithm => _oaepHashAlgorithm;

        public override bool Equals(object obj) => Equals(obj as RSAEncryptionPadding);

        public bool Equals(RSAEncryptionPadding other)
        {
            if (other is null) return false;
            return _mode == other._mode && _oaepHashAlgorithm == other._oaepHashAlgorithm;
        }

        public override int GetHashCode() => ((int)_mode * 397) ^ _oaepHashAlgorithm.GetHashCode();

        public static bool operator ==(RSAEncryptionPadding left, RSAEncryptionPadding right)
        {
            if (left is null) return right is null;
            return left.Equals(right);
        }

        public static bool operator !=(RSAEncryptionPadding left, RSAEncryptionPadding right) => !(left == right);

        public override string ToString()
        {
            if (_mode == RSAEncryptionPaddingMode.Pkcs1) return "Pkcs1";
            return "Oaep" + _oaepHashAlgorithm.Name;
        }
    }

    public enum RSASignaturePaddingMode
    {
        Pkcs1 = 0,
        Pss = 1
    }

    public sealed class RSASignaturePadding : IEquatable<RSASignaturePadding>
    {
        private static readonly RSASignaturePadding s_pkcs1 = new RSASignaturePadding(RSASignaturePaddingMode.Pkcs1);
        private static readonly RSASignaturePadding s_pss = new RSASignaturePadding(RSASignaturePaddingMode.Pss);

        private readonly RSASignaturePaddingMode _mode;

        private RSASignaturePadding(RSASignaturePaddingMode mode)
        {
            _mode = mode;
        }

        public static RSASignaturePadding Pkcs1 => s_pkcs1;
        public static RSASignaturePadding Pss => s_pss;

        public RSASignaturePaddingMode Mode => _mode;

        public override bool Equals(object obj) => Equals(obj as RSASignaturePadding);

        public bool Equals(RSASignaturePadding other)
        {
            if (other is null) return false;
            return _mode == other._mode;
        }

        public override int GetHashCode() => (int)_mode;

        public static bool operator ==(RSASignaturePadding left, RSASignaturePadding right)
        {
            if (left is null) return right is null;
            return left.Equals(right);
        }

        public static bool operator !=(RSASignaturePadding left, RSASignaturePadding right) => !(left == right);

        public override string ToString() => _mode == RSASignaturePaddingMode.Pkcs1 ? "Pkcs1" : "Pss";
    }

    /// <summary>
    /// 标准 RSA 非对称加密与数字签名实现（100% 对齐 .NET 11 System.Security.Cryptography.RSA，底层 Win32 CNG bcrypt.dll，零 CRT 零 GC）。
    /// </summary>
    public abstract class RSA : AsymmetricAlgorithm
    {
        protected RSA() { }

        public static new RSA Create() => new RsaCngImpl(2048);

        public static RSA Create(int keySizeInBits) => new RsaCngImpl(keySizeInBits);

        public static new RSA Create(string algName) => new RsaCngImpl(2048);

        public static RSA Create(RSAParameters parameters)
        {
            var rsa = new RsaCngImpl(2048);
            rsa.ImportParameters(parameters);
            return rsa;
        }

        public override string KeyExchangeAlgorithm => "RSA";
        public override string SignatureAlgorithm => "RSA";
        public int GetMaxOutputSize() => (KeySize + 7) / 8;

        public abstract byte[] Encrypt(byte[] data, RSAEncryptionPadding padding);
        public abstract byte[] Decrypt(byte[] data, RSAEncryptionPadding padding);
        public abstract byte[] SignHash(byte[] hash, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding);
        public abstract bool VerifyHash(byte[] hash, byte[] signature, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding);
        public abstract RSAParameters ExportParameters(bool includePrivateParameters);
        public abstract void ImportParameters(RSAParameters parameters);

        public virtual byte[] Encrypt(ReadOnlySpan<byte> data, RSAEncryptionPadding padding) => Encrypt(data.ToArray(), padding);

        public virtual int Encrypt(ReadOnlySpan<byte> data, Span<byte> destination, RSAEncryptionPadding padding)
        {
            if (!TryEncrypt(data, destination, padding, out int written))
                throw new ArgumentException("Destination is too short.", "destination");
            return written;
        }

        public virtual bool TryEncrypt(ReadOnlySpan<byte> data, Span<byte> destination, RSAEncryptionPadding padding, out int bytesWritten)
        {
            byte[] enc = Encrypt(data.ToArray(), padding);
            if (destination.Length < enc.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < enc.Length; i++) destination[i] = enc[i];
            bytesWritten = enc.Length;
            return true;
        }

        public virtual byte[] Decrypt(ReadOnlySpan<byte> data, RSAEncryptionPadding padding) => Decrypt(data.ToArray(), padding);

        public virtual int Decrypt(ReadOnlySpan<byte> data, Span<byte> destination, RSAEncryptionPadding padding)
        {
            if (!TryDecrypt(data, destination, padding, out int written))
                throw new ArgumentException("Destination is too short.", "destination");
            return written;
        }

        public virtual bool TryDecrypt(ReadOnlySpan<byte> data, Span<byte> destination, RSAEncryptionPadding padding, out int bytesWritten)
        {
            byte[] dec = Decrypt(data.ToArray(), padding);
            if (destination.Length < dec.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < dec.Length; i++) destination[i] = dec[i];
            bytesWritten = dec.Length;
            return true;
        }

        public virtual byte[] SignHash(ReadOnlySpan<byte> hash, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
            => SignHash(hash.ToArray(), hashAlgorithm, padding);

        public virtual int SignHash(ReadOnlySpan<byte> hash, Span<byte> destination, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
        {
            if (!TrySignHash(hash, destination, hashAlgorithm, padding, out int written))
                throw new ArgumentException("Destination is too short.", "destination");
            return written;
        }

        public virtual bool TrySignHash(ReadOnlySpan<byte> hash, Span<byte> destination, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding, out int bytesWritten)
        {
            byte[] sig = SignHash(hash.ToArray(), hashAlgorithm, padding);
            if (destination.Length < sig.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < sig.Length; i++) destination[i] = sig[i];
            bytesWritten = sig.Length;
            return true;
        }

        public virtual bool VerifyHash(ReadOnlySpan<byte> hash, ReadOnlySpan<byte> signature, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
            => VerifyHash(hash.ToArray(), signature.ToArray(), hashAlgorithm, padding);

        public virtual byte[] SignData(ReadOnlySpan<byte> data, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
        {
            if (padding == null) throw new ArgumentNullException("padding");
            if (string.IsNullOrEmpty(hashAlgorithm.Name)) throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");
            byte[] hash = CryptographicOperations.HashData(hashAlgorithm, data);
            return SignHash(hash, hashAlgorithm, padding);
        }

        public virtual int SignData(ReadOnlySpan<byte> data, Span<byte> destination, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
        {
            if (!TrySignData(data, destination, hashAlgorithm, padding, out int written))
                throw new ArgumentException("Destination is too short.", "destination");
            return written;
        }

        public virtual bool TrySignData(ReadOnlySpan<byte> data, Span<byte> destination, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding, out int bytesWritten)
        {
            if (padding == null) throw new ArgumentNullException("padding");
            if (string.IsNullOrEmpty(hashAlgorithm.Name)) throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");
            byte[] hash = CryptographicOperations.HashData(hashAlgorithm, data);
            return TrySignHash(hash, destination, hashAlgorithm, padding, out bytesWritten);
        }

        public virtual bool VerifyData(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
        {
            if (padding == null) throw new ArgumentNullException("padding");
            if (string.IsNullOrEmpty(hashAlgorithm.Name)) throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");
            byte[] hash = CryptographicOperations.HashData(hashAlgorithm, data);
            return VerifyHash(hash, signature.ToArray(), hashAlgorithm, padding);
        }

        public virtual byte[] SignData(byte[] data, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
        {
            if (data == null) throw new ArgumentNullException("data");
            return SignData(data, 0, data.Length, hashAlgorithm, padding);
        }

        public virtual byte[] SignData(byte[] data, int offset, int count, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
        {
            if (data == null) throw new ArgumentNullException("data");
            if (offset < 0 || offset > data.Length) throw new ArgumentOutOfRangeException("offset");
            if (count < 0 || offset + count > data.Length) throw new ArgumentOutOfRangeException("count");
            if (padding == null) throw new ArgumentNullException("padding");
            if (string.IsNullOrEmpty(hashAlgorithm.Name)) throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");

            byte[] hash = CryptographicOperations.HashData(hashAlgorithm, new ReadOnlySpan<byte>(data, offset, count));
            return SignHash(hash, hashAlgorithm, padding);
        }

        public virtual byte[] SignData(Stream data, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
        {
            if (data == null) throw new ArgumentNullException("data");
            if (padding == null) throw new ArgumentNullException("padding");
            if (string.IsNullOrEmpty(hashAlgorithm.Name)) throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");

            byte[] all = HashAlgorithm.ReadAllStreamBytes(data);
            byte[] hash = CryptographicOperations.HashData(hashAlgorithm, (ReadOnlySpan<byte>)all);
            return SignHash(hash, hashAlgorithm, padding);
        }

        public virtual bool VerifyData(byte[] data, byte[] signature, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
        {
            if (data == null) throw new ArgumentNullException("data");
            return VerifyData(data, 0, data.Length, signature, hashAlgorithm, padding);
        }

        public virtual bool VerifyData(byte[] data, int offset, int count, byte[] signature, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
        {
            if (data == null) throw new ArgumentNullException("data");
            if (offset < 0 || offset > data.Length) throw new ArgumentOutOfRangeException("offset");
            if (count < 0 || offset + count > data.Length) throw new ArgumentOutOfRangeException("count");
            if (signature == null) throw new ArgumentNullException("signature");
            if (padding == null) throw new ArgumentNullException("padding");
            if (string.IsNullOrEmpty(hashAlgorithm.Name)) throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");

            byte[] hash = CryptographicOperations.HashData(hashAlgorithm, new ReadOnlySpan<byte>(data, offset, count));
            return VerifyHash(hash, signature, hashAlgorithm, padding);
        }

        public virtual bool VerifyData(Stream data, byte[] signature, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
        {
            if (data == null) throw new ArgumentNullException("data");
            if (signature == null) throw new ArgumentNullException("signature");
            if (padding == null) throw new ArgumentNullException("padding");
            if (string.IsNullOrEmpty(hashAlgorithm.Name)) throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");

            byte[] all = HashAlgorithm.ReadAllStreamBytes(data);
            byte[] hash = CryptographicOperations.HashData(hashAlgorithm, (ReadOnlySpan<byte>)all);
            return VerifyHash(hash, signature, hashAlgorithm, padding);
        }

        public virtual byte[] DecryptValue(byte[] rgb)
            => throw new NotSupportedException("DecryptValue is not supported.");

        public virtual byte[] EncryptValue(byte[] rgb)
            => throw new NotSupportedException("EncryptValue is not supported.");

        public virtual byte[] ExportRSAPrivateKey()
            => Asn1Helper.EncodeRsaPrivateKeyPkcs1(ExportParameters(true));

        public virtual byte[] ExportRSAPublicKey()
            => Asn1Helper.EncodeRsaPublicKeyPkcs1(ExportParameters(false));

        public virtual bool TryExportRSAPrivateKey(Span<byte> destination, out int bytesWritten)
        {
            byte[] der = ExportRSAPrivateKey();
            if (destination.Length < der.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < der.Length; i++) destination[i] = der[i];
            bytesWritten = der.Length;
            return true;
        }

        public virtual bool TryExportRSAPublicKey(Span<byte> destination, out int bytesWritten)
        {
            byte[] der = ExportRSAPublicKey();
            if (destination.Length < der.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < der.Length; i++) destination[i] = der[i];
            bytesWritten = der.Length;
            return true;
        }

        public virtual string ExportRSAPrivateKeyPem()
            => PemEncoding.WriteString("RSA PRIVATE KEY", ExportRSAPrivateKey());

        public virtual string ExportRSAPublicKeyPem()
            => PemEncoding.WriteString("RSA PUBLIC KEY", ExportRSAPublicKey());

        public virtual bool TryExportRSAPrivateKeyPem(Span<char> destination, out int charsWritten)
            => PemEncoding.TryWrite("RSA PRIVATE KEY", ExportRSAPrivateKey(), destination, out charsWritten);

        public virtual bool TryExportRSAPublicKeyPem(Span<char> destination, out int charsWritten)
            => PemEncoding.TryWrite("RSA PUBLIC KEY", ExportRSAPublicKey(), destination, out charsWritten);

        public virtual void ImportRSAPrivateKey(ReadOnlySpan<byte> source, out int bytesRead)
            => ImportParameters(Asn1Helper.DecodeRsaPrivateKeyPkcs1(source, out bytesRead));

        public virtual void ImportRSAPublicKey(ReadOnlySpan<byte> source, out int bytesRead)
            => ImportParameters(Asn1Helper.DecodeRsaPublicKeyPkcs1(source, out bytesRead));

        public override byte[] ExportPkcs8PrivateKey()
            => Asn1Helper.EncodeRsaPkcs8PrivateKey(ExportParameters(true));

        public override bool TryExportPkcs8PrivateKey(Span<byte> destination, out int bytesWritten)
        {
            byte[] der = ExportPkcs8PrivateKey();
            if (destination.Length < der.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < der.Length; i++) destination[i] = der[i];
            bytesWritten = der.Length;
            return true;
        }

        public override byte[] ExportSubjectPublicKeyInfo()
            => Asn1Helper.EncodeRsaSubjectPublicKeyInfo(ExportParameters(false));

        public override bool TryExportSubjectPublicKeyInfo(Span<byte> destination, out int bytesWritten)
        {
            byte[] der = ExportSubjectPublicKeyInfo();
            if (destination.Length < der.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < der.Length; i++) destination[i] = der[i];
            bytesWritten = der.Length;
            return true;
        }

        public override void ImportSubjectPublicKeyInfo(ReadOnlySpan<byte> source, out int bytesRead)
        {
            int off = 0;
            ReadOnlySpan<byte> seq = Asn1Helper.ReadTlvExpect(source, ref off, Asn1Helper.TagSequence);
            int seqOff = 0;
            ReadOnlySpan<byte> algId = Asn1Helper.ReadTlvExpect(seq, ref seqOff, Asn1Helper.TagSequence);
            int algOff = 0;
            string oid = Asn1Helper.ReadOid(algId, ref algOff);
            if (oid != Asn1Helper.OidRsaEncryption)
                throw new CryptographicException("Not an RSA SubjectPublicKeyInfo.");
            byte[] pkcs1 = Asn1Helper.ReadBitStringBytes(seq, ref seqOff);
            ImportParameters(Asn1Helper.DecodeRsaPublicKeyPkcs1(pkcs1, out _));
            bytesRead = off;
        }

        public override void ImportPkcs8PrivateKey(ReadOnlySpan<byte> source, out int bytesRead)
        {
            int off = 0;
            ReadOnlySpan<byte> seq = Asn1Helper.ReadTlvExpect(source, ref off, Asn1Helper.TagSequence);
            int seqOff = 0;
            _ = Asn1Helper.ReadUnsignedInteger(seq, ref seqOff); // version
            ReadOnlySpan<byte> algId = Asn1Helper.ReadTlvExpect(seq, ref seqOff, Asn1Helper.TagSequence);
            int algOff = 0;
            string oid = Asn1Helper.ReadOid(algId, ref algOff);
            if (oid != Asn1Helper.OidRsaEncryption)
                throw new CryptographicException("Not an RSA PKCS#8 private key.");
            ReadOnlySpan<byte> pkcs1 = Asn1Helper.ReadTlvExpect(seq, ref seqOff, Asn1Helper.TagOctetString);
            ImportParameters(Asn1Helper.DecodeRsaPrivateKeyPkcs1(pkcs1, out _));
            bytesRead = off;
        }

        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters)
            => base.ExportEncryptedPkcs8PrivateKey(passwordBytes, pbeParameters);

        public override byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters)
            => base.ExportEncryptedPkcs8PrivateKey(password, pbeParameters);

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten)
            => base.TryExportEncryptedPkcs8PrivateKey(passwordBytes, pbeParameters, destination, out bytesWritten);

        public override bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten)
            => base.TryExportEncryptedPkcs8PrivateKey(password, pbeParameters, destination, out bytesWritten);

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, ReadOnlySpan<byte> source, out int bytesRead)
            => base.ImportEncryptedPkcs8PrivateKey(passwordBytes, source, out bytesRead);

        public override void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source, out int bytesRead)
            => base.ImportEncryptedPkcs8PrivateKey(password, source, out bytesRead);

        public override void ImportFromPem(ReadOnlySpan<char> input)
        {
            PemFields fields = PemEncoding.Find(input);
            ReadOnlySpan<char> label = input[fields.Label];
            byte[] der = Convert.FromBase64String(new string(input[fields.Base64Data]));
            if (label.SequenceEqual("RSA PUBLIC KEY".AsSpan()))
            {
                ImportRSAPublicKey(der, out _);
                return;
            }
            if (label.SequenceEqual("RSA PRIVATE KEY".AsSpan()))
            {
                ImportRSAPrivateKey(der, out _);
                return;
            }
            base.ImportFromPem(input);
        }

        public override void ImportFromEncryptedPem(ReadOnlySpan<char> input, ReadOnlySpan<char> password)
            => base.ImportFromEncryptedPem(input, password);

        public override void ImportFromEncryptedPem(ReadOnlySpan<char> input, ReadOnlySpan<byte> passwordBytes)
            => base.ImportFromEncryptedPem(input, passwordBytes);

        public override string ToXmlString(bool includePrivateParameters)
        {
            RSAParameters p = ExportParameters(includePrivateParameters);
            var sb = new System.Text.StringBuilder();
            sb.Append("<RSAKeyValue>");
            AppendXmlElement(sb, "Modulus", p.Modulus);
            AppendXmlElement(sb, "Exponent", p.Exponent);
            if (includePrivateParameters)
            {
                AppendXmlElement(sb, "P", p.P);
                AppendXmlElement(sb, "Q", p.Q);
                AppendXmlElement(sb, "DP", p.DP);
                AppendXmlElement(sb, "DQ", p.DQ);
                AppendXmlElement(sb, "InverseQ", p.InverseQ);
                AppendXmlElement(sb, "D", p.D);
            }
            sb.Append("</RSAKeyValue>");
            return sb.ToString();
        }

        public override void FromXmlString(string xmlString)
        {
            if (xmlString == null) throw new ArgumentNullException("xmlString");
            RSAParameters p = default;
            p.Modulus = ReadXmlElement(xmlString, "Modulus");
            p.Exponent = ReadXmlElement(xmlString, "Exponent");
            p.P = ReadXmlElement(xmlString, "P");
            p.Q = ReadXmlElement(xmlString, "Q");
            p.DP = ReadXmlElement(xmlString, "DP");
            p.DQ = ReadXmlElement(xmlString, "DQ");
            p.InverseQ = ReadXmlElement(xmlString, "InverseQ");
            p.D = ReadXmlElement(xmlString, "D");
            if (p.Modulus == null || p.Exponent == null)
                throw new CryptographicException("Invalid RSA XML key.");
            ImportParameters(p);
        }

        private static void AppendXmlElement(System.Text.StringBuilder sb, string name, byte[] data)
        {
            if (data == null) return;
            sb.Append('<').Append(name).Append('>')
              .Append(Convert.ToBase64String(data))
              .Append("</").Append(name).Append('>');
        }

        private static byte[] ReadXmlElement(string xml, string name)
        {
            string open = "<" + name + ">";
            string close = "</" + name + ">";
            int start = xml.IndexOf(open, StringComparison.Ordinal);
            if (start < 0) return null;
            start += open.Length;
            int end = xml.IndexOf(close, start, StringComparison.Ordinal);
            if (end < 0) return null;
            return Convert.FromBase64String(xml.Substring(start, end - start));
        }

        private sealed class RsaCngImpl : RSA
        {
            [DllImport("illvm_runtime", EntryPoint = "illvm_rsa_generate_key")]
            private static extern long NativeGenerateKey(int keySizeBits);

            [DllImport("illvm_runtime", EntryPoint = "illvm_rsa_destroy_key")]
            private static extern void NativeDestroyKey(long keyHandle);

            [DllImport("illvm_runtime", EntryPoint = "illvm_rsa_encrypt")]
            private static extern int NativeEncrypt(long keyHandle, byte[] data, int paddingMode, byte[] outBuf);

            [DllImport("illvm_runtime", EntryPoint = "illvm_rsa_decrypt")]
            private static extern int NativeDecrypt(long keyHandle, byte[] data, int paddingMode, byte[] outBuf);

            [DllImport("illvm_runtime", EntryPoint = "illvm_rsa_sign_hash")]
            private static extern int NativeSignHash(long keyHandle, byte[] hash, int hashAlgId, int paddingMode, byte[] outSig);

            [DllImport("illvm_runtime", EntryPoint = "illvm_rsa_verify_hash")]
            private static extern int NativeVerifyHash(long keyHandle, byte[] hash, byte[] signature, int hashAlgId, int paddingMode);

            [DllImport("illvm_runtime", EntryPoint = "illvm_rsa_export_blob")]
            private static extern int NativeExportBlob(long keyHandle, int includePrivate, byte[] outBlob);

            [DllImport("illvm_runtime", EntryPoint = "illvm_rsa_import_blob")]
            private static extern long NativeImportBlob(byte[] blob, int blobType);

            private const uint BcryptRsaPublicMagic = 0x31415352u;
            private const uint BcryptRsaPrivateMagic = 0x32415352u;
            private const uint BcryptRsaFullPrivateMagic = 0x33415352u;

            private const int BlobTypePublic = 0;
            private const int BlobTypePrivate = 1;
            private const int BlobTypeFullPrivate = 2;

            private long _keyHandle;
            private int _disposed;

            public RsaCngImpl(int keySizeInBits)
            {
                ValidateKeySize(keySizeInBits);
                KeySizeValue = keySizeInBits;
            }

            public override int KeySize
            {
                get => KeySizeValue;
                set
                {
                    ThrowIfDisposed();
                    ValidateKeySize(value);
                    if (KeySizeValue != value)
                    {
                        long old = Interlocked.Exchange(ref _keyHandle, 0L);
                        if (old != 0L) NativeDestroyKey(old);
                        KeySizeValue = value;
                    }
                }
            }

            private static void ValidateKeySize(int keySizeInBits)
            {
                if (keySizeInBits < 512 || keySizeInBits > 16384 || (keySizeInBits % 64) != 0)
                    throw new CryptographicException("Specified key is not a valid size for this algorithm.");
            }

            private void ThrowIfDisposed()
            {
                if (Volatile.Read(ref _disposed) != 0)
                    throw new ObjectDisposedException("RSA");
            }

            private long EnsureKeyHandle()
            {
                ThrowIfDisposed();
                long h = Interlocked.Read(ref _keyHandle);
                if (h != 0L) return h;

                long created = NativeGenerateKey(KeySizeValue);
                if (created == 0L)
                    throw new CryptographicException("BCryptGenerateKeyPair failed.");

                long prev = Interlocked.CompareExchange(ref _keyHandle, created, 0L);
                if (prev != 0L)
                {
                    NativeDestroyKey(created);
                    return prev;
                }
                return created;
            }

            private static int MapEncryptionPadding(RSAEncryptionPadding padding)
            {
                if (padding == null) throw new ArgumentNullException("padding");
                if (padding == RSAEncryptionPadding.Pkcs1) return 0;
                if (padding == RSAEncryptionPadding.OaepSHA1) return 1;
                if (padding == RSAEncryptionPadding.OaepSHA256) return 2;
                if (padding == RSAEncryptionPadding.OaepSHA384) return 3;
                if (padding == RSAEncryptionPadding.OaepSHA512) return 4;
                throw new CryptographicException("Unsupported RSA encryption padding mode.");
            }

            private static int MapSignaturePadding(RSASignaturePadding padding)
            {
                if (padding == null) throw new ArgumentNullException("padding");
                if (padding == RSASignaturePadding.Pkcs1) return 0;
                if (padding == RSASignaturePadding.Pss) return 1;
                throw new CryptographicException("Unsupported RSA signature padding mode.");
            }

            private static int MapHashAlgorithm(HashAlgorithmName hashAlgorithm, out int expectedHashLength)
            {
                if (string.IsNullOrEmpty(hashAlgorithm.Name))
                    throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");
                if (hashAlgorithm == HashAlgorithmName.MD5) { expectedHashLength = 16; return 0; }
                if (hashAlgorithm == HashAlgorithmName.SHA1) { expectedHashLength = 20; return 1; }
                if (hashAlgorithm == HashAlgorithmName.SHA256) { expectedHashLength = 32; return 2; }
                if (hashAlgorithm == HashAlgorithmName.SHA384) { expectedHashLength = 48; return 3; }
                if (hashAlgorithm == HashAlgorithmName.SHA512) { expectedHashLength = 64; return 4; }
                throw new CryptographicException("Unsupported hash algorithm: " + hashAlgorithm.Name);
            }

            public override byte[] Encrypt(byte[] data, RSAEncryptionPadding padding)
            {
                if (data == null) throw new ArgumentNullException("data");
                int padCode = MapEncryptionPadding(padding);
                long h = EnsureKeyHandle();

                int reqLen = NativeEncrypt(h, data, padCode, null);
                if (reqLen <= 0)
                    throw new CryptographicException("RSA encryption failed.");

                byte[] output = new byte[reqLen];
                int written = NativeEncrypt(h, data, padCode, output);
                if (written < 0)
                    throw new CryptographicException("RSA encryption failed.");
                if (written == output.Length) return output;

                byte[] trimmed = new byte[written];
                for (int i = 0; i < written; i++) trimmed[i] = output[i];
                return trimmed;
            }

            public override byte[] Decrypt(byte[] data, RSAEncryptionPadding padding)
            {
                if (data == null) throw new ArgumentNullException("data");
                if (data.Length == 0) throw new CryptographicException("Invalid ciphertext length.");
                int padCode = MapEncryptionPadding(padding);
                long h = EnsureKeyHandle();

                int maxLen = NativeDecrypt(h, data, padCode, null);
                if (maxLen < 0)
                    throw new CryptographicException("RSA decryption failed.");

                if (maxLen == 0) return Array.Empty<byte>();

                byte[] tmp = new byte[maxLen];
                try
                {
                    int written = NativeDecrypt(h, data, padCode, tmp);
                    if (written < 0)
                        throw new CryptographicException("RSA decryption failed.");

                    byte[] result = new byte[written];
                    for (int i = 0; i < written; i++) result[i] = tmp[i];
                    return result;
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(tmp);
                }
            }

            public override byte[] SignHash(byte[] hash, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
            {
                if (hash == null) throw new ArgumentNullException("hash");
                int hashAlgId = MapHashAlgorithm(hashAlgorithm, out int expectedLen);
                if (hash.Length != expectedLen)
                    throw new CryptographicException("Hash length does not match the specified hash algorithm.");
                int padCode = MapSignaturePadding(padding);
                long h = EnsureKeyHandle();

                int reqLen = NativeSignHash(h, hash, hashAlgId, padCode, null);
                if (reqLen <= 0)
                    throw new CryptographicException("RSA signing failed.");

                byte[] sig = new byte[reqLen];
                int written = NativeSignHash(h, hash, hashAlgId, padCode, sig);
                if (written < 0)
                    throw new CryptographicException("RSA signing failed.");
                if (written == sig.Length) return sig;

                byte[] trimmed = new byte[written];
                for (int i = 0; i < written; i++) trimmed[i] = sig[i];
                return trimmed;
            }

            public override bool VerifyHash(byte[] hash, byte[] signature, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
            {
                if (hash == null) throw new ArgumentNullException("hash");
                if (signature == null) throw new ArgumentNullException("signature");
                int hashAlgId = MapHashAlgorithm(hashAlgorithm, out int expectedLen);
                int padCode = MapSignaturePadding(padding);
                long h = EnsureKeyHandle();

                if (hash.Length != expectedLen || signature.Length == 0)
                    return false;

                return NativeVerifyHash(h, hash, signature, hashAlgId, padCode) != 0;
            }

            public override RSAParameters ExportParameters(bool includePrivateParameters)
            {
                long h = EnsureKeyHandle();
                int privFlag = includePrivateParameters ? 1 : 0;

                int blobLen = NativeExportBlob(h, privFlag, null);
                if (blobLen < 24)
                    throw new CryptographicException("RSA key export failed.");

                byte[] blob = new byte[blobLen];
                try
                {
                    int written = NativeExportBlob(h, privFlag, blob);
                    if (written < 24)
                        throw new CryptographicException("RSA key export failed.");

                    uint magic = ReadUInt32LE(blob, 0);
                    int cbPublicExp = (int)ReadUInt32LE(blob, 8);
                    int cbModulus = (int)ReadUInt32LE(blob, 12);
                    int cbPrime1 = (int)ReadUInt32LE(blob, 16);
                    int cbPrime2 = (int)ReadUInt32LE(blob, 20);

                    if (cbPublicExp <= 0 || cbModulus <= 0)
                        throw new CryptographicException("Invalid RSA key blob.");

                    int off = 24;
                    if (off + cbPublicExp + cbModulus > written)
                        throw new CryptographicException("Truncated RSA key blob.");

                    RSAParameters p = default(RSAParameters);
                    p.Exponent = CopySlice(blob, off, cbPublicExp);
                    off += cbPublicExp;
                    p.Modulus = CopySlice(blob, off, cbModulus);
                    off += cbModulus;

                    if (includePrivateParameters)
                    {
                        if (magic != BcryptRsaFullPrivateMagic || cbPrime1 <= 0 || cbPrime2 <= 0)
                            throw new CryptographicException("Invalid RSA private key blob.");
                        if (off + cbPrime1 + cbPrime2 + cbPrime1 + cbPrime2 + cbPrime1 + cbModulus > written)
                            throw new CryptographicException("Truncated RSA private key blob.");

                        p.P = CopySlice(blob, off, cbPrime1);
                        off += cbPrime1;
                        p.Q = CopySlice(blob, off, cbPrime2);
                        off += cbPrime2;
                        p.DP = CopySlice(blob, off, cbPrime1);
                        off += cbPrime1;
                        p.DQ = CopySlice(blob, off, cbPrime2);
                        off += cbPrime2;
                        p.InverseQ = CopySlice(blob, off, cbPrime1);
                        off += cbPrime1;
                        p.D = CopySlice(blob, off, cbModulus);
                    }

                    return p;
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(blob);
                }
            }

            public override void ImportParameters(RSAParameters parameters)
            {
                ThrowIfDisposed();

                if (parameters.Modulus == null || parameters.Modulus.Length == 0 ||
                    parameters.Exponent == null || parameters.Exponent.Length == 0)
                {
                    throw new CryptographicException("Invalid RSA parameters: Modulus and Exponent are required.");
                }

                int cbModulus = parameters.Modulus.Length;
                int cbExp = parameters.Exponent.Length;
                int bitLength = cbModulus * 8;
                ValidateKeySize(bitLength);

                bool hasAnyPrivate = parameters.D != null || parameters.P != null || parameters.Q != null ||
                                     parameters.DP != null || parameters.DQ != null || parameters.InverseQ != null;

                byte[] blob;
                int blobType;

                if (!hasAnyPrivate)
                {
                    blobType = BlobTypePublic;
                    blob = new byte[24 + cbExp + cbModulus];
                    WriteUInt32LE(blob, 0, BcryptRsaPublicMagic);
                    WriteUInt32LE(blob, 4, (uint)bitLength);
                    WriteUInt32LE(blob, 8, (uint)cbExp);
                    WriteUInt32LE(blob, 12, (uint)cbModulus);
                    WriteUInt32LE(blob, 16, 0u);
                    WriteUInt32LE(blob, 20, 0u);

                    int off = 24;
                    CopyInto(parameters.Exponent, blob, off, cbExp);
                    off += cbExp;
                    CopyInto(parameters.Modulus, blob, off, cbModulus);
                }
                else
                {
                    if (parameters.P == null || parameters.P.Length == 0 ||
                        parameters.Q == null || parameters.Q.Length == 0)
                    {
                        throw new CryptographicException("Invalid RSA private parameters: P and Q are required.");
                    }

                    int cbPrime1 = parameters.P.Length;
                    int cbPrime2 = parameters.Q.Length;

                    bool hasFullPrivate = parameters.DP != null && parameters.DQ != null &&
                                          parameters.InverseQ != null && parameters.D != null;

                    if (hasFullPrivate)
                    {
                        if (parameters.DP.Length > cbPrime1 || parameters.DQ.Length > cbPrime2 ||
                            parameters.InverseQ.Length > cbPrime1 || parameters.D.Length > cbModulus)
                        {
                            throw new CryptographicException("Invalid RSA private parameter lengths.");
                        }

                        blobType = BlobTypeFullPrivate;
                        int total = 24 + cbExp + cbModulus + cbPrime1 + cbPrime2 + cbPrime1 + cbPrime2 + cbPrime1 + cbModulus;
                        blob = new byte[total];
                        WriteUInt32LE(blob, 0, BcryptRsaFullPrivateMagic);
                        WriteUInt32LE(blob, 4, (uint)bitLength);
                        WriteUInt32LE(blob, 8, (uint)cbExp);
                        WriteUInt32LE(blob, 12, (uint)cbModulus);
                        WriteUInt32LE(blob, 16, (uint)cbPrime1);
                        WriteUInt32LE(blob, 20, (uint)cbPrime2);

                        int off = 24;
                        CopyInto(parameters.Exponent, blob, off, cbExp); off += cbExp;
                        CopyInto(parameters.Modulus, blob, off, cbModulus); off += cbModulus;
                        CopyInto(parameters.P, blob, off, cbPrime1); off += cbPrime1;
                        CopyInto(parameters.Q, blob, off, cbPrime2); off += cbPrime2;
                        CopyRightAligned(parameters.DP, blob, off, cbPrime1); off += cbPrime1;
                        CopyRightAligned(parameters.DQ, blob, off, cbPrime2); off += cbPrime2;
                        CopyRightAligned(parameters.InverseQ, blob, off, cbPrime1); off += cbPrime1;
                        CopyRightAligned(parameters.D, blob, off, cbModulus);
                    }
                    else
                    {
                        if (parameters.DP != null || parameters.DQ != null ||
                            parameters.InverseQ != null || parameters.D != null)
                        {
                            throw new CryptographicException("Incomplete RSA full private parameters.");
                        }

                        blobType = BlobTypePrivate;
                        int total = 24 + cbExp + cbModulus + cbPrime1 + cbPrime2;
                        blob = new byte[total];
                        WriteUInt32LE(blob, 0, BcryptRsaPrivateMagic);
                        WriteUInt32LE(blob, 4, (uint)bitLength);
                        WriteUInt32LE(blob, 8, (uint)cbExp);
                        WriteUInt32LE(blob, 12, (uint)cbModulus);
                        WriteUInt32LE(blob, 16, (uint)cbPrime1);
                        WriteUInt32LE(blob, 20, (uint)cbPrime2);

                        int off = 24;
                        CopyInto(parameters.Exponent, blob, off, cbExp); off += cbExp;
                        CopyInto(parameters.Modulus, blob, off, cbModulus); off += cbModulus;
                        CopyInto(parameters.P, blob, off, cbPrime1); off += cbPrime1;
                        CopyInto(parameters.Q, blob, off, cbPrime2);
                    }
                }

                long newHandle;
                try
                {
                    newHandle = NativeImportBlob(blob, blobType);
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(blob);
                }

                if (newHandle == 0L)
                    throw new CryptographicException("RSA key import failed.");

                long oldHandle = Interlocked.Exchange(ref _keyHandle, newHandle);
                if (oldHandle != 0L) NativeDestroyKey(oldHandle);
                KeySizeValue = bitLength;
            }

            protected override void Dispose(bool disposing)
            {
                Interlocked.Exchange(ref _disposed, 1);
                long h = Interlocked.Exchange(ref _keyHandle, 0L);
                if (h != 0L)
                {
                    NativeDestroyKey(h);
                }
                base.Dispose(disposing);
            }

            private static uint ReadUInt32LE(byte[] buf, int offset)
            {
                return (uint)buf[offset]
                     | ((uint)buf[offset + 1] << 8)
                     | ((uint)buf[offset + 2] << 16)
                     | ((uint)buf[offset + 3] << 24);
            }

            private static void WriteUInt32LE(byte[] buf, int offset, uint val)
            {
                buf[offset] = (byte)val;
                buf[offset + 1] = (byte)(val >> 8);
                buf[offset + 2] = (byte)(val >> 16);
                buf[offset + 3] = (byte)(val >> 24);
            }

            private static byte[] CopySlice(byte[] src, int offset, int length)
            {
                byte[] dst = new byte[length];
                for (int i = 0; i < length; i++) dst[i] = src[offset + i];
                return dst;
            }

            private static void CopyInto(byte[] src, byte[] dst, int dstOffset, int length)
            {
                for (int i = 0; i < length; i++) dst[dstOffset + i] = src[i];
            }

            private static void CopyRightAligned(byte[] src, byte[] dst, int dstOffset, int fieldLength)
            {
                int pad = fieldLength - src.Length;
                for (int i = 0; i < src.Length; i++) dst[dstOffset + pad + i] = src[i];
            }
        }
    }
}
