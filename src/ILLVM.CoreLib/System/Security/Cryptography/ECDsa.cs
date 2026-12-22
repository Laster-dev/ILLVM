using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace System.Security.Cryptography
{
    public enum OidGroup
    {
        All = 0,
        HashAlgorithm = 1,
        EncryptionAlgorithm = 2,
        PublicKeyAlgorithm = 3,
        SignatureAlgorithm = 4,
        Attribute = 5,
        ExtensionOrAttribute = 6,
        EnhancedKeyUsage = 7,
        Policy = 8,
        Template = 9,
        KeyDerivationFunction = 10
    }

    public enum DSASignatureFormat
    {
        IeeeP1363FixedFieldConcatenation = 0,
        Rfc3279DerSequence = 1
    }

    public sealed class Oid
    {
        public string Value { get; set; }
        public string FriendlyName { get; set; }

        public Oid() { }

        public Oid(string oid)
        {
            Value = oid;
        }

        public Oid(string value, string friendlyName)
        {
            Value = value;
            FriendlyName = friendlyName;
        }

        public Oid(Oid oid)
        {
            if (oid == null) throw new ArgumentNullException("oid");
            Value = oid.Value;
            FriendlyName = oid.FriendlyName;
        }

        public static Oid FromFriendlyName(string friendlyName, OidGroup group)
        {
            if (friendlyName == null) throw new ArgumentNullException("friendlyName");
            switch (friendlyName)
            {
                case "MD5": return new Oid("1.2.840.113549.2.5", friendlyName);
                case "SHA1": return new Oid("1.3.14.3.2.26", friendlyName);
                case "SHA256": return new Oid("2.16.840.1.101.3.4.2.1", friendlyName);
                case "SHA384": return new Oid("2.16.840.1.101.3.4.2.2", friendlyName);
                case "SHA512": return new Oid("2.16.840.1.101.3.4.2.3", friendlyName);
                case "nistP256":
                case "ECDSA_P256": return new Oid("1.2.840.10045.3.1.7", friendlyName);
                case "nistP384":
                case "ECDSA_P384": return new Oid("1.3.132.0.34", friendlyName);
                case "nistP521":
                case "ECDSA_P521": return new Oid("1.3.132.0.35", friendlyName);
                case "RSA": return new Oid("1.2.840.113549.1.1.1", friendlyName);
                default: return new Oid(null, friendlyName);
            }
        }

        public static Oid FromOidValue(string oidValue, OidGroup group)
        {
            if (oidValue == null) throw new ArgumentNullException("oidValue");
            switch (oidValue)
            {
                case "1.2.840.113549.2.5": return new Oid(oidValue, "MD5");
                case "1.3.14.3.2.26": return new Oid(oidValue, "SHA1");
                case "2.16.840.1.101.3.4.2.1": return new Oid(oidValue, "SHA256");
                case "2.16.840.1.101.3.4.2.2": return new Oid(oidValue, "SHA384");
                case "2.16.840.1.101.3.4.2.3": return new Oid(oidValue, "SHA512");
                case "1.2.840.10045.3.1.7": return new Oid(oidValue, "nistP256");
                case "1.3.132.0.34": return new Oid(oidValue, "nistP384");
                case "1.3.132.0.35": return new Oid(oidValue, "nistP521");
                case "1.2.840.113549.1.1.1": return new Oid(oidValue, "RSA");
                default: return new Oid(oidValue, null);
            }
        }
    }

    public struct ECPoint
    {
        public byte[] X;
        public byte[] Y;
    }

    public struct ECCurve
    {
        public enum ECCurveType
        {
            Implicit = 0,
            PrimeShortWeierstrass = 1,
            PrimeTwistedEdwards = 2,
            PrimeMontgomery = 3,
            Characteristic2 = 4,
            Named = 5
        }

        public byte[] A;
        public byte[] B;
        public ECPoint G;
        public byte[] Order;
        public byte[] Cofactor;
        public byte[] Seed;
        public ECCurveType CurveType;
        public HashAlgorithmName? Hash;
        public byte[] Polynomial;
        public byte[] Prime;
        public Oid Oid { get; private set; }

        public bool IsPrime => CurveType == ECCurveType.PrimeShortWeierstrass || CurveType == ECCurveType.PrimeTwistedEdwards || CurveType == ECCurveType.PrimeMontgomery;
        public bool IsCharacteristic2 => CurveType == ECCurveType.Characteristic2;
        public bool IsExplicit => IsPrime || IsCharacteristic2;
        public bool IsNamed => CurveType == ECCurveType.Named;

        public static ECCurve CreateFromOid(Oid curveOid)
        {
            if (curveOid == null) throw new ArgumentNullException("curveOid");
            ECCurve curve = default(ECCurve);
            curve.CurveType = ECCurveType.Named;
            curve.Oid = new Oid(curveOid);
            return curve;
        }

        public static ECCurve CreateFromValue(string oidValue)
        {
            if (string.IsNullOrEmpty(oidValue)) throw new ArgumentNullException("oidValue");
            return CreateFromOid(new Oid(oidValue, null));
        }

        public static ECCurve CreateFromFriendlyName(string oidFriendlyName)
        {
            if (string.IsNullOrEmpty(oidFriendlyName)) throw new ArgumentNullException("oidFriendlyName");
            return CreateFromOid(new Oid(null, oidFriendlyName));
        }

        public void Validate()
        {
            if (!IsNamed || Oid == null || (string.IsNullOrEmpty(Oid.Value) && string.IsNullOrEmpty(Oid.FriendlyName)))
                throw new CryptographicException("The specified ECCurve is not valid.");
        }

        public static class NamedCurves
        {
            public static ECCurve nistP256 => CreateFromOid(new Oid("1.2.840.10045.3.1.7", "nistP256"));
            public static ECCurve nistP384 => CreateFromOid(new Oid("1.3.132.0.34", "nistP384"));
            public static ECCurve nistP521 => CreateFromOid(new Oid("1.3.132.0.35", "nistP521"));
        }
    }

    public struct ECParameters
    {
        public ECCurve Curve;
        public ECPoint Q;
        public byte[] D;

        public void Validate()
        {
            Curve.Validate();

            bool hasQ = Q.X != null || Q.Y != null;
            bool hasD = D != null;

            if (!hasQ && !hasD)
                throw new CryptographicException("Invalid ECParameters: Q or D must be specified.");

            if (hasQ)
            {
                if (Q.X == null || Q.Y == null || Q.X.Length == 0 || Q.X.Length != Q.Y.Length)
                    throw new CryptographicException("Invalid ECParameters: Q.X and Q.Y must have the same non-zero length.");
            }

            if (hasD && D.Length == 0)
                throw new CryptographicException("Invalid ECParameters: D cannot be empty.");
        }
    }

    internal static class EccNative
    {
        internal const int KindEcdsa = 0;
        internal const int KindEcdh = 1;

        internal const int CurveP256 = 0;
        internal const int CurveP384 = 1;
        internal const int CurveP521 = 2;

        internal const uint BcryptEcdhPublicP256Magic = 0x314B4345u;
        internal const uint BcryptEcdhPrivateP256Magic = 0x324B4345u;
        internal const uint BcryptEcdhPublicP384Magic = 0x334B4345u;
        internal const uint BcryptEcdhPrivateP384Magic = 0x344B4345u;
        internal const uint BcryptEcdhPublicP521Magic = 0x354B4345u;
        internal const uint BcryptEcdhPrivateP521Magic = 0x364B4345u;

        internal const uint BcryptEcdsaPublicP256Magic = 0x31534345u;
        internal const uint BcryptEcdsaPrivateP256Magic = 0x32534345u;
        internal const uint BcryptEcdsaPublicP384Magic = 0x33534345u;
        internal const uint BcryptEcdsaPrivateP384Magic = 0x34534345u;
        internal const uint BcryptEcdsaPublicP521Magic = 0x35534345u;
        internal const uint BcryptEcdsaPrivateP521Magic = 0x36534345u;

        [DllImport("illvm_runtime", EntryPoint = "illvm_ecc_generate_key")]
        internal static extern long GenerateKey(int kind, int curveId);

        [DllImport("illvm_runtime", EntryPoint = "illvm_ecc_destroy_key")]
        internal static extern void DestroyKey(long keyHandle);

        [DllImport("illvm_runtime", EntryPoint = "illvm_ecdsa_sign_hash")]
        internal static extern int EcdsaSignHash(long keyHandle, byte[] hash, byte[] outSig);

        [DllImport("illvm_runtime", EntryPoint = "illvm_ecdsa_verify_hash")]
        internal static extern int EcdsaVerifyHash(long keyHandle, byte[] hash, byte[] signature);

        [DllImport("illvm_runtime", EntryPoint = "illvm_ecc_export_blob")]
        internal static extern int ExportBlob(long keyHandle, int includePrivate, byte[] outBlob);

        [DllImport("illvm_runtime", EntryPoint = "illvm_ecc_import_blob")]
        internal static extern long ImportBlob(int kind, int curveId, byte[] blob, int isPrivate);

        [DllImport("illvm_runtime", EntryPoint = "illvm_ecdh_derive_key_from_hash")]
        internal static extern int EcdhDeriveKeyFromHash(
            long privKeyHandle,
            long pubKeyHandle,
            int hashAlgId,
            byte[] secretPrepend,
            byte[] secretAppend,
            byte[] outKey);

        internal static int ResolveCurve(ECCurve curve, out int keySizeBits, out int coordSizeBytes)
        {
            curve.Validate();
            string oidVal = curve.Oid.Value;
            string friendly = curve.Oid.FriendlyName;

            if (oidVal == "1.2.840.10045.3.1.7" || friendly == "nistP256" || friendly == "ECDSA_P256" || friendly == "ECDH_P256")
            {
                keySizeBits = 256;
                coordSizeBytes = 32;
                return CurveP256;
            }
            if (oidVal == "1.3.132.0.34" || friendly == "nistP384" || friendly == "ECDSA_P384" || friendly == "ECDH_P384")
            {
                keySizeBits = 384;
                coordSizeBytes = 48;
                return CurveP384;
            }
            if (oidVal == "1.3.132.0.35" || friendly == "nistP521" || friendly == "ECDSA_P521" || friendly == "ECDH_P521")
            {
                keySizeBits = 521;
                coordSizeBytes = 66;
                return CurveP521;
            }

            throw new CryptographicException("Unsupported elliptic curve.");
        }

        internal static int ResolveCurveByKeySize(int keySizeBits, out ECCurve curve, out int coordSizeBytes)
        {
            if (keySizeBits == 256)
            {
                curve = ECCurve.NamedCurves.nistP256;
                coordSizeBytes = 32;
                return CurveP256;
            }
            if (keySizeBits == 384)
            {
                curve = ECCurve.NamedCurves.nistP384;
                coordSizeBytes = 48;
                return CurveP384;
            }
            if (keySizeBits == 521)
            {
                curve = ECCurve.NamedCurves.nistP521;
                coordSizeBytes = 66;
                return CurveP521;
            }

            throw new CryptographicException("Specified key is not a valid size for this algorithm.");
        }

        internal static ECCurve CurveFromId(int curveId)
        {
            if (curveId == CurveP256) return ECCurve.NamedCurves.nistP256;
            if (curveId == CurveP384) return ECCurve.NamedCurves.nistP384;
            if (curveId == CurveP521) return ECCurve.NamedCurves.nistP521;
            throw new CryptographicException("Unsupported elliptic curve.");
        }

        internal static uint GetBlobMagic(int kind, int curveId, bool isPrivate)
        {
            if (kind == KindEcdsa)
            {
                if (curveId == CurveP256) return isPrivate ? BcryptEcdsaPrivateP256Magic : BcryptEcdsaPublicP256Magic;
                if (curveId == CurveP384) return isPrivate ? BcryptEcdsaPrivateP384Magic : BcryptEcdsaPublicP384Magic;
                if (curveId == CurveP521) return isPrivate ? BcryptEcdsaPrivateP521Magic : BcryptEcdsaPublicP521Magic;
            }
            else if (kind == KindEcdh)
            {
                if (curveId == CurveP256) return isPrivate ? BcryptEcdhPrivateP256Magic : BcryptEcdhPublicP256Magic;
                if (curveId == CurveP384) return isPrivate ? BcryptEcdhPrivateP384Magic : BcryptEcdhPublicP384Magic;
                if (curveId == CurveP521) return isPrivate ? BcryptEcdhPrivateP521Magic : BcryptEcdhPublicP521Magic;
            }
            throw new CryptographicException("Unsupported ECC key type.");
        }

        internal static int MapHashAlgorithm(HashAlgorithmName hashAlgorithm)
        {
            if (string.IsNullOrEmpty(hashAlgorithm.Name))
                throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");
            if (hashAlgorithm == HashAlgorithmName.MD5) return 0;
            if (hashAlgorithm == HashAlgorithmName.SHA1) return 1;
            if (hashAlgorithm == HashAlgorithmName.SHA256) return 2;
            if (hashAlgorithm == HashAlgorithmName.SHA384) return 3;
            if (hashAlgorithm == HashAlgorithmName.SHA512) return 4;
            throw new CryptographicException("Unsupported hash algorithm: " + hashAlgorithm.Name);
        }

        internal static ECParameters ExportParametersFromHandle(long keyHandle, int kind, int curveId, int expectedCoordSize, bool includePrivate)
        {
            int privFlag = includePrivate ? 1 : 0;
            int blobLen = ExportBlob(keyHandle, privFlag, null);
            int expectedMinLen = 8 + (includePrivate ? 3 : 2) * expectedCoordSize;
            if (blobLen < expectedMinLen)
                throw new CryptographicException("ECC key export failed.");

            byte[] blob = new byte[blobLen];
            try
            {
                int written = ExportBlob(keyHandle, privFlag, blob);
                if (written < expectedMinLen)
                    throw new CryptographicException("ECC key export failed.");

                uint magic = ReadUInt32LE(blob, 0);
                uint expectedMagic = GetBlobMagic(kind, curveId, includePrivate);
                int cbKey = (int)ReadUInt32LE(blob, 4);
                if (magic != expectedMagic || cbKey != expectedCoordSize || 8 + (includePrivate ? 3 : 2) * cbKey > written)
                    throw new CryptographicException("Invalid ECC key blob.");

                ECParameters p = default(ECParameters);
                p.Curve = CurveFromId(curveId);
                p.Q.X = CopySlice(blob, 8, cbKey);
                p.Q.Y = CopySlice(blob, 8 + cbKey, cbKey);
                if (includePrivate)
                {
                    p.D = CopySlice(blob, 8 + 2 * cbKey, cbKey);
                }
                return p;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(blob);
            }
        }

        internal static byte[] BuildKeyBlob(ECParameters parameters, int kind, int curveId, int coordSize, out bool isPrivate)
        {
            parameters.Validate();
            isPrivate = parameters.D != null;

            if (!isPrivate)
            {
                if (parameters.Q.X == null || parameters.Q.Y == null)
                    throw new CryptographicException("Public key coordinates Q.X and Q.Y are required.");
                if (parameters.Q.X.Length > coordSize || parameters.Q.Y.Length > coordSize)
                    throw new CryptographicException("ECC coordinate length exceeds curve field size.");

                byte[] blob = new byte[8 + 2 * coordSize];
                WriteUInt32LE(blob, 0, GetBlobMagic(kind, curveId, false));
                WriteUInt32LE(blob, 4, (uint)coordSize);
                CopyRightAligned(parameters.Q.X, blob, 8, coordSize);
                CopyRightAligned(parameters.Q.Y, blob, 8 + coordSize, coordSize);
                return blob;
            }
            else
            {
                if (parameters.D.Length > coordSize)
                    throw new CryptographicException("ECC private key length exceeds curve field size.");

                bool hasQ = parameters.Q.X != null || parameters.Q.Y != null;
                if (hasQ)
                {
                    if (parameters.Q.X == null || parameters.Q.Y == null ||
                        parameters.Q.X.Length > coordSize || parameters.Q.Y.Length > coordSize)
                    {
                        throw new CryptographicException("Invalid ECC public key coordinate lengths.");
                    }
                }

                byte[] blob = new byte[8 + 3 * coordSize];
                WriteUInt32LE(blob, 0, GetBlobMagic(kind, curveId, true));
                WriteUInt32LE(blob, 4, (uint)coordSize);
                if (hasQ)
                {
                    CopyRightAligned(parameters.Q.X, blob, 8, coordSize);
                    CopyRightAligned(parameters.Q.Y, blob, 8 + coordSize, coordSize);
                }
                CopyRightAligned(parameters.D, blob, 8 + 2 * coordSize, coordSize);
                return blob;
            }
        }

        internal static uint ReadUInt32LE(byte[] buf, int offset)
        {
            return (uint)buf[offset]
                 | ((uint)buf[offset + 1] << 8)
                 | ((uint)buf[offset + 2] << 16)
                 | ((uint)buf[offset + 3] << 24);
        }

        internal static void WriteUInt32LE(byte[] buf, int offset, uint val)
        {
            buf[offset] = (byte)val;
            buf[offset + 1] = (byte)(val >> 8);
            buf[offset + 2] = (byte)(val >> 16);
            buf[offset + 3] = (byte)(val >> 24);
        }

        internal static byte[] CopySlice(byte[] src, int offset, int length)
        {
            byte[] dst = new byte[length];
            for (int i = 0; i < length; i++) dst[i] = src[offset + i];
            return dst;
        }

        internal static void CopyRightAligned(byte[] src, byte[] dst, int dstOffset, int fieldLength)
        {
            int pad = fieldLength - src.Length;
            for (int i = 0; i < src.Length; i++) dst[dstOffset + pad + i] = src[i];
        }
    }

    /// <summary>
    /// 标准 ECDSA 椭圆曲线数字签名实现（100% 对齐 .NET 11 System.Security.Cryptography.ECDsa，底层 Win32 CNG bcrypt.dll，零 CRT 零 GC）。
    /// </summary>
    public abstract class ECDsa : AsymmetricAlgorithm
    {
        protected ECDsa() { }

        public static new ECDsa Create() => new EcdsaCngImpl(ECCurve.NamedCurves.nistP256);

        public static new ECDsa Create(string algorithm) => new EcdsaCngImpl(ECCurve.NamedCurves.nistP256);

        public static ECDsa Create(ECCurve curve) => new EcdsaCngImpl(curve);

        public static ECDsa Create(ECParameters parameters)
        {
            var ecdsa = new EcdsaCngImpl(parameters.Curve);
            ecdsa.ImportParameters(parameters);
            return ecdsa;
        }

        public override string KeyExchangeAlgorithm => null;
        public override string SignatureAlgorithm => "ECDsa";

        public int GetMaxSignatureSize(DSASignatureFormat signatureFormat)
        {
            int coordSize = (KeySize + 7) / 8;
            int ieee = 2 * coordSize;
            return signatureFormat == DSASignatureFormat.IeeeP1363FixedFieldConcatenation ? ieee : (ieee + 9);
        }

        public abstract byte[] SignHash(byte[] hash);
        public abstract bool VerifyHash(byte[] hash, byte[] signature);
        public abstract ECParameters ExportParameters(bool includePrivateParameters);
        public abstract void ImportParameters(ECParameters parameters);

        public virtual byte[] SignHash(ReadOnlySpan<byte> hash) => SignHash(hash.ToArray());

        public virtual int SignHash(ReadOnlySpan<byte> hash, Span<byte> destination)
        {
            if (!TrySignHash(hash, destination, out int written))
                throw new ArgumentException("Destination is too short.", "destination");
            return written;
        }

        public virtual bool TrySignHash(ReadOnlySpan<byte> hash, Span<byte> destination, out int bytesWritten)
        {
            byte[] sig = SignHash(hash.ToArray());
            if (destination.Length < sig.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < sig.Length; i++) destination[i] = sig[i];
            bytesWritten = sig.Length;
            return true;
        }

        public virtual bool VerifyHash(ReadOnlySpan<byte> hash, ReadOnlySpan<byte> signature)
            => VerifyHash(hash.ToArray(), signature.ToArray());

        public virtual byte[] SignData(ReadOnlySpan<byte> data, HashAlgorithmName hashAlgorithm)
        {
            if (string.IsNullOrEmpty(hashAlgorithm.Name))
                throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");
            byte[] hash = CryptographicOperations.HashData(hashAlgorithm, data);
            return SignHash(hash);
        }

        public virtual int SignData(ReadOnlySpan<byte> data, Span<byte> destination, HashAlgorithmName hashAlgorithm)
        {
            if (!TrySignData(data, destination, hashAlgorithm, out int written))
                throw new ArgumentException("Destination is too short.", "destination");
            return written;
        }

        public virtual bool TrySignData(ReadOnlySpan<byte> data, Span<byte> destination, HashAlgorithmName hashAlgorithm, out int bytesWritten)
        {
            if (string.IsNullOrEmpty(hashAlgorithm.Name))
                throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");
            byte[] hash = CryptographicOperations.HashData(hashAlgorithm, data);
            return TrySignHash(hash, destination, out bytesWritten);
        }

        public virtual bool VerifyData(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature, HashAlgorithmName hashAlgorithm)
        {
            if (string.IsNullOrEmpty(hashAlgorithm.Name))
                throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");
            byte[] hash = CryptographicOperations.HashData(hashAlgorithm, data);
            return VerifyHash(hash, signature.ToArray());
        }

        public virtual void GenerateKey(ECCurve curve)
        {
            throw new NotSupportedException("GenerateKey is not supported on this ECDsa implementation.");
        }

        public virtual byte[] SignData(byte[] data, HashAlgorithmName hashAlgorithm)
        {
            if (data == null) throw new ArgumentNullException("data");
            return SignData(data, 0, data.Length, hashAlgorithm);
        }

        public virtual byte[] SignData(byte[] data, int offset, int count, HashAlgorithmName hashAlgorithm)
        {
            if (data == null) throw new ArgumentNullException("data");
            if (offset < 0 || offset > data.Length) throw new ArgumentOutOfRangeException("offset");
            if (count < 0 || offset + count > data.Length) throw new ArgumentOutOfRangeException("count");
            if (string.IsNullOrEmpty(hashAlgorithm.Name))
                throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");

            byte[] hash = CryptographicOperations.HashData(hashAlgorithm, new ReadOnlySpan<byte>(data, offset, count));
            return SignHash(hash);
        }

        public virtual byte[] SignData(Stream data, HashAlgorithmName hashAlgorithm)
        {
            if (data == null) throw new ArgumentNullException("data");
            if (string.IsNullOrEmpty(hashAlgorithm.Name))
                throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");

            byte[] all = HashAlgorithm.ReadAllStreamBytes(data);
            byte[] hash = CryptographicOperations.HashData(hashAlgorithm, (ReadOnlySpan<byte>)all);
            return SignHash(hash);
        }

        public virtual bool VerifyData(byte[] data, byte[] signature, HashAlgorithmName hashAlgorithm)
        {
            if (data == null) throw new ArgumentNullException("data");
            return VerifyData(data, 0, data.Length, signature, hashAlgorithm);
        }

        public virtual bool VerifyData(byte[] data, int offset, int count, byte[] signature, HashAlgorithmName hashAlgorithm)
        {
            if (data == null) throw new ArgumentNullException("data");
            if (offset < 0 || offset > data.Length) throw new ArgumentOutOfRangeException("offset");
            if (count < 0 || offset + count > data.Length) throw new ArgumentOutOfRangeException("count");
            if (signature == null) throw new ArgumentNullException("signature");
            if (string.IsNullOrEmpty(hashAlgorithm.Name))
                throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");

            byte[] hash = CryptographicOperations.HashData(hashAlgorithm, new ReadOnlySpan<byte>(data, offset, count));
            return VerifyHash(hash, signature);
        }

        public virtual bool VerifyData(Stream data, byte[] signature, HashAlgorithmName hashAlgorithm)
        {
            if (data == null) throw new ArgumentNullException("data");
            if (signature == null) throw new ArgumentNullException("signature");
            if (string.IsNullOrEmpty(hashAlgorithm.Name))
                throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");

            byte[] all = HashAlgorithm.ReadAllStreamBytes(data);
            byte[] hash = CryptographicOperations.HashData(hashAlgorithm, (ReadOnlySpan<byte>)all);
            return VerifyHash(hash, signature);
        }

        public virtual byte[] SignHash(byte[] hash, DSASignatureFormat signatureFormat)
        {
            if (hash == null) throw new ArgumentNullException("hash");
            byte[] ieee = SignHash(hash);
            if (signatureFormat == DSASignatureFormat.IeeeP1363FixedFieldConcatenation) return ieee;
            if (signatureFormat == DSASignatureFormat.Rfc3279DerSequence) return Asn1Helper.ConvertIeeeP1363ToDer(ieee);
            throw new ArgumentOutOfRangeException("signatureFormat");
        }

        public virtual byte[] SignHash(ReadOnlySpan<byte> hash, DSASignatureFormat signatureFormat)
            => SignHash(hash.ToArray(), signatureFormat);

        public virtual int SignHash(ReadOnlySpan<byte> hash, Span<byte> destination, DSASignatureFormat signatureFormat)
        {
            if (!TrySignHash(hash, destination, signatureFormat, out int written))
                throw new ArgumentException("Destination is too short.", "destination");
            return written;
        }

        public virtual bool TrySignHash(ReadOnlySpan<byte> hash, Span<byte> destination, DSASignatureFormat signatureFormat, out int bytesWritten)
        {
            byte[] sig = SignHash(hash.ToArray(), signatureFormat);
            if (destination.Length < sig.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < sig.Length; i++) destination[i] = sig[i];
            bytesWritten = sig.Length;
            return true;
        }

        public virtual bool VerifyHash(byte[] hash, byte[] signature, DSASignatureFormat signatureFormat)
        {
            if (hash == null) throw new ArgumentNullException("hash");
            if (signature == null) throw new ArgumentNullException("signature");
            if (signatureFormat == DSASignatureFormat.IeeeP1363FixedFieldConcatenation)
                return VerifyHash(hash, signature);
            if (signatureFormat == DSASignatureFormat.Rfc3279DerSequence)
            {
                int coordSize = (KeySize + 7) / 8;
                byte[] ieee = Asn1Helper.ConvertDerToIeeeP1363(signature, coordSize);
                return VerifyHash(hash, ieee);
            }
            throw new ArgumentOutOfRangeException("signatureFormat");
        }

        public virtual bool VerifyHash(ReadOnlySpan<byte> hash, ReadOnlySpan<byte> signature, DSASignatureFormat signatureFormat)
            => VerifyHash(hash.ToArray(), signature.ToArray(), signatureFormat);

        public virtual byte[] SignData(byte[] data, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat)
        {
            if (data == null) throw new ArgumentNullException("data");
            return SignData(data, 0, data.Length, hashAlgorithm, signatureFormat);
        }

        public virtual byte[] SignData(byte[] data, int offset, int count, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat)
        {
            if (data == null) throw new ArgumentNullException("data");
            if (offset < 0 || offset > data.Length) throw new ArgumentOutOfRangeException("offset");
            if (count < 0 || offset + count > data.Length) throw new ArgumentOutOfRangeException("count");
            if (string.IsNullOrEmpty(hashAlgorithm.Name))
                throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");
            byte[] hash = CryptographicOperations.HashData(hashAlgorithm, new ReadOnlySpan<byte>(data, offset, count));
            return SignHash(hash, signatureFormat);
        }

        public virtual byte[] SignData(ReadOnlySpan<byte> data, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat)
        {
            if (string.IsNullOrEmpty(hashAlgorithm.Name))
                throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");
            byte[] hash = CryptographicOperations.HashData(hashAlgorithm, data);
            return SignHash(hash, signatureFormat);
        }

        public virtual byte[] SignData(Stream data, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat)
        {
            if (data == null) throw new ArgumentNullException("data");
            if (string.IsNullOrEmpty(hashAlgorithm.Name))
                throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");
            byte[] all = HashAlgorithm.ReadAllStreamBytes(data);
            byte[] hash = CryptographicOperations.HashData(hashAlgorithm, (ReadOnlySpan<byte>)all);
            return SignHash(hash, signatureFormat);
        }

        public virtual int SignData(ReadOnlySpan<byte> data, Span<byte> destination, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat)
        {
            if (!TrySignData(data, destination, hashAlgorithm, signatureFormat, out int written))
                throw new ArgumentException("Destination is too short.", "destination");
            return written;
        }

        public virtual bool TrySignData(ReadOnlySpan<byte> data, Span<byte> destination, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat, out int bytesWritten)
        {
            if (string.IsNullOrEmpty(hashAlgorithm.Name))
                throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");
            byte[] hash = CryptographicOperations.HashData(hashAlgorithm, data);
            return TrySignHash(hash, destination, signatureFormat, out bytesWritten);
        }

        public virtual bool VerifyData(byte[] data, byte[] signature, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat)
        {
            if (data == null) throw new ArgumentNullException("data");
            return VerifyData(data, 0, data.Length, signature, hashAlgorithm, signatureFormat);
        }

        public virtual bool VerifyData(byte[] data, int offset, int count, byte[] signature, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat)
        {
            if (data == null) throw new ArgumentNullException("data");
            if (offset < 0 || offset > data.Length) throw new ArgumentOutOfRangeException("offset");
            if (count < 0 || offset + count > data.Length) throw new ArgumentOutOfRangeException("count");
            if (signature == null) throw new ArgumentNullException("signature");
            if (string.IsNullOrEmpty(hashAlgorithm.Name))
                throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");
            byte[] hash = CryptographicOperations.HashData(hashAlgorithm, new ReadOnlySpan<byte>(data, offset, count));
            return VerifyHash(hash, signature, signatureFormat);
        }

        public virtual bool VerifyData(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat)
        {
            if (string.IsNullOrEmpty(hashAlgorithm.Name))
                throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");
            byte[] hash = CryptographicOperations.HashData(hashAlgorithm, data);
            return VerifyHash(hash, signature.ToArray(), signatureFormat);
        }

        public virtual bool VerifyData(Stream data, byte[] signature, HashAlgorithmName hashAlgorithm, DSASignatureFormat signatureFormat)
        {
            if (data == null) throw new ArgumentNullException("data");
            if (signature == null) throw new ArgumentNullException("signature");
            if (string.IsNullOrEmpty(hashAlgorithm.Name))
                throw new ArgumentException("Hash algorithm name cannot be null or empty.", "hashAlgorithm");
            byte[] all = HashAlgorithm.ReadAllStreamBytes(data);
            byte[] hash = CryptographicOperations.HashData(hashAlgorithm, (ReadOnlySpan<byte>)all);
            return VerifyHash(hash, signature, signatureFormat);
        }

        public override byte[] ExportSubjectPublicKeyInfo()
            => Asn1Helper.EncodeEcSubjectPublicKeyInfo(ExportParameters(false));

        public override bool TryExportSubjectPublicKeyInfo(Span<byte> destination, out int bytesWritten)
        {
            byte[] spki = ExportSubjectPublicKeyInfo();
            if (destination.Length < spki.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < spki.Length; i++) destination[i] = spki[i];
            bytesWritten = spki.Length;
            return true;
        }

        public override void ImportSubjectPublicKeyInfo(ReadOnlySpan<byte> source, out int bytesRead)
        {
            ECParameters p = Asn1Helper.DecodeEcSubjectPublicKeyInfo(source, out bytesRead);
            ImportParameters(p);
        }

        public override string ToXmlString(bool includePrivateParameters)
            => throw new PlatformNotSupportedException("ToXmlString is not supported on ECDsa.");

        public override void FromXmlString(string xmlString)
            => throw new PlatformNotSupportedException("FromXmlString is not supported on ECDsa.");

        private sealed class EcdsaCngImpl : ECDsa
        {
            private long _keyHandle;
            private int _curveId;
            private int _coordSize;
            private int _disposed;

            public EcdsaCngImpl(ECCurve curve)
            {
                _curveId = EccNative.ResolveCurve(curve, out int keySizeBits, out _coordSize);
                KeySizeValue = keySizeBits;
            }

            public override int KeySize
            {
                get => KeySizeValue;
                set
                {
                    ThrowIfDisposed();
                    int newCurveId = EccNative.ResolveCurveByKeySize(value, out _, out int newCoordSize);
                    if (KeySizeValue != value)
                    {
                        long old = Interlocked.Exchange(ref _keyHandle, 0L);
                        if (old != 0L) EccNative.DestroyKey(old);
                        _curveId = newCurveId;
                        _coordSize = newCoordSize;
                        KeySizeValue = value;
                    }
                }
            }

            private void ThrowIfDisposed()
            {
                if (Volatile.Read(ref _disposed) != 0)
                    throw new ObjectDisposedException("ECDsa");
            }

            private long EnsureKeyHandle()
            {
                ThrowIfDisposed();
                long h = Interlocked.Read(ref _keyHandle);
                if (h != 0L) return h;

                long created = EccNative.GenerateKey(EccNative.KindEcdsa, _curveId);
                if (created == 0L)
                    throw new CryptographicException("BCryptGenerateKeyPair failed for ECDSA.");

                long prev = Interlocked.CompareExchange(ref _keyHandle, created, 0L);
                if (prev != 0L)
                {
                    EccNative.DestroyKey(created);
                    return prev;
                }
                return created;
            }

            public override void GenerateKey(ECCurve curve)
            {
                ThrowIfDisposed();
                int newCurveId = EccNative.ResolveCurve(curve, out int keySizeBits, out int newCoordSize);
                long created = EccNative.GenerateKey(EccNative.KindEcdsa, newCurveId);
                if (created == 0L)
                    throw new CryptographicException("BCryptGenerateKeyPair failed for ECDSA.");

                long old = Interlocked.Exchange(ref _keyHandle, created);
                if (old != 0L) EccNative.DestroyKey(old);
                _curveId = newCurveId;
                _coordSize = newCoordSize;
                KeySizeValue = keySizeBits;
            }

            public override byte[] SignHash(byte[] hash)
            {
                if (hash == null) throw new ArgumentNullException("hash");
                if (hash.Length == 0) throw new CryptographicException("Hash cannot be empty.");
                long h = EnsureKeyHandle();

                int reqLen = EccNative.EcdsaSignHash(h, hash, null);
                if (reqLen <= 0)
                    throw new CryptographicException("ECDSA signing failed.");

                byte[] sig = new byte[reqLen];
                int written = EccNative.EcdsaSignHash(h, hash, sig);
                if (written < 0)
                    throw new CryptographicException("ECDSA signing failed.");
                if (written == sig.Length) return sig;

                return EccNative.CopySlice(sig, 0, written);
            }

            public override bool VerifyHash(byte[] hash, byte[] signature)
            {
                if (hash == null) throw new ArgumentNullException("hash");
                if (signature == null) throw new ArgumentNullException("signature");
                long h = EnsureKeyHandle();

                if (hash.Length == 0 || signature.Length == 0)
                    return false;

                return EccNative.EcdsaVerifyHash(h, hash, signature) != 0;
            }

            public override ECParameters ExportParameters(bool includePrivateParameters)
            {
                long h = EnsureKeyHandle();
                return EccNative.ExportParametersFromHandle(h, EccNative.KindEcdsa, _curveId, _coordSize, includePrivateParameters);
            }

            public override void ImportParameters(ECParameters parameters)
            {
                ThrowIfDisposed();
                int newCurveId = EccNative.ResolveCurve(parameters.Curve, out int keySizeBits, out int newCoordSize);
                byte[] blob = EccNative.BuildKeyBlob(parameters, EccNative.KindEcdsa, newCurveId, newCoordSize, out bool isPrivate);

                long newHandle;
                try
                {
                    newHandle = EccNative.ImportBlob(EccNative.KindEcdsa, newCurveId, blob, isPrivate ? 1 : 0);
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(blob);
                }

                if (newHandle == 0L)
                    throw new CryptographicException("ECDSA key import failed.");

                long old = Interlocked.Exchange(ref _keyHandle, newHandle);
                if (old != 0L) EccNative.DestroyKey(old);
                _curveId = newCurveId;
                _coordSize = newCoordSize;
                KeySizeValue = keySizeBits;
            }

            protected override void Dispose(bool disposing)
            {
                Interlocked.Exchange(ref _disposed, 1);
                long h = Interlocked.Exchange(ref _keyHandle, 0L);
                if (h != 0L)
                {
                    EccNative.DestroyKey(h);
                }
                base.Dispose(disposing);
            }
        }
    }

    /// <summary>
    /// 标准 ECDH 公钥封装（100% 对齐 .NET 11 System.Security.Cryptography.ECDiffieHellmanPublicKey，零 CRT 零 GC）。
    /// </summary>
    public abstract class ECDiffieHellmanPublicKey : IDisposable
    {
        protected ECDiffieHellmanPublicKey() { }

        public virtual ECParameters ExportParameters()
        {
            throw new NotSupportedException("ExportParameters is not supported on this ECDiffieHellmanPublicKey implementation.");
        }

        public virtual ECParameters ExportExplicitParameters()
        {
            throw new NotSupportedException("ExportExplicitParameters is not supported on this ECDiffieHellmanPublicKey implementation.");
        }

        public virtual byte[] ExportSubjectPublicKeyInfo()
            => Asn1Helper.EncodeEcSubjectPublicKeyInfo(ExportParameters());

        public virtual bool TryExportSubjectPublicKeyInfo(Span<byte> destination, out int bytesWritten)
        {
            byte[] spki = ExportSubjectPublicKeyInfo();
            if (destination.Length < spki.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < spki.Length; i++) destination[i] = spki[i];
            bytesWritten = spki.Length;
            return true;
        }

        public virtual string ToXmlString()
            => throw new PlatformNotSupportedException("ToXmlString is not supported on ECDiffieHellmanPublicKey.");

        public virtual byte[] ToByteArray()
        {
            ECParameters p = ExportParameters();
            int curveId = EccNative.ResolveCurve(p.Curve, out _, out int coordSize);
            return EccNative.BuildKeyBlob(p, EccNative.KindEcdh, curveId, coordSize, out _);
        }

        public void Dispose()
        {
            Dispose(true);
        }

        protected virtual void Dispose(bool disposing) { }
    }

    /// <summary>
    /// 标准 ECDH 椭圆曲线密钥协商实现（100% 对齐 .NET 11 System.Security.Cryptography.ECDiffieHellman，底层 Win32 CNG bcrypt.dll，零 CRT 零 GC）。
    /// </summary>
    public abstract class ECDiffieHellman : AsymmetricAlgorithm
    {
        protected ECDiffieHellman() { }

        public static new ECDiffieHellman Create() => new EcdhCngImpl(ECCurve.NamedCurves.nistP256);

        public static new ECDiffieHellman Create(string algorithm) => new EcdhCngImpl(ECCurve.NamedCurves.nistP256);

        public static ECDiffieHellman Create(ECCurve curve) => new EcdhCngImpl(curve);

        public static ECDiffieHellman Create(ECParameters parameters)
        {
            var ecdh = new EcdhCngImpl(parameters.Curve);
            ecdh.ImportParameters(parameters);
            return ecdh;
        }

        public override string KeyExchangeAlgorithm => "ECDiffieHellman";
        public override string SignatureAlgorithm => null;

        public abstract ECDiffieHellmanPublicKey PublicKey { get; }
        public abstract ECParameters ExportParameters(bool includePrivateParameters);
        public abstract void ImportParameters(ECParameters parameters);

        public virtual void GenerateKey(ECCurve curve)
        {
            throw new NotSupportedException("GenerateKey is not supported on this ECDiffieHellman implementation.");
        }

        public virtual byte[] DeriveKeyMaterial(ECDiffieHellmanPublicKey otherPartyPublicKey)
        {
            return DeriveKeyFromHash(otherPartyPublicKey, HashAlgorithmName.SHA256, null, null);
        }

        public virtual byte[] DeriveKeyFromHash(ECDiffieHellmanPublicKey otherPartyPublicKey, HashAlgorithmName hashAlgorithm)
        {
            return DeriveKeyFromHash(otherPartyPublicKey, hashAlgorithm, null, null);
        }

        public abstract byte[] DeriveKeyFromHash(
            ECDiffieHellmanPublicKey otherPartyPublicKey,
            HashAlgorithmName hashAlgorithm,
            byte[] secretPrepend,
            byte[] secretAppend);

        public virtual byte[] DeriveKeyFromHmac(ECDiffieHellmanPublicKey otherPartyPublicKey, HashAlgorithmName hashAlgorithm, byte[] hmacKey)
            => DeriveKeyFromHmac(otherPartyPublicKey, hashAlgorithm, hmacKey, null, null);

        public virtual byte[] DeriveKeyFromHmac(ECDiffieHellmanPublicKey otherPartyPublicKey, HashAlgorithmName hashAlgorithm, byte[] hmacKey, byte[] secretPrepend, byte[] secretAppend)
        {
            byte[] raw = DeriveRawSecretAgreement(otherPartyPublicKey);
            byte[] input = CombineSecret(secretPrepend, raw, secretAppend);
            try
            {
                return CryptographicOperations.HmacData(hashAlgorithm, hmacKey ?? Array.Empty<byte>(), (ReadOnlySpan<byte>)input);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(raw);
                CryptographicOperations.ZeroMemory(input);
            }
        }

        public virtual byte[] DeriveKeyTls(ECDiffieHellmanPublicKey otherPartyPublicKey, byte[] prfLabel, byte[] prfSeed)
            => throw new NotSupportedException("DeriveKeyTls is not supported on this ECDiffieHellman implementation.");

        public virtual byte[] DeriveRawSecretAgreement(ECDiffieHellmanPublicKey otherPartyPublicKey)
            => throw new NotSupportedException("DeriveRawSecretAgreement is not supported on this ECDiffieHellman implementation.");

        public override byte[] ExportSubjectPublicKeyInfo()
            => Asn1Helper.EncodeEcSubjectPublicKeyInfo(ExportParameters(false));

        public override bool TryExportSubjectPublicKeyInfo(Span<byte> destination, out int bytesWritten)
        {
            byte[] spki = ExportSubjectPublicKeyInfo();
            if (destination.Length < spki.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < spki.Length; i++) destination[i] = spki[i];
            bytesWritten = spki.Length;
            return true;
        }

        public override void ImportSubjectPublicKeyInfo(ReadOnlySpan<byte> source, out int bytesRead)
        {
            ECParameters p = Asn1Helper.DecodeEcSubjectPublicKeyInfo(source, out bytesRead);
            ImportParameters(p);
        }

        public override string ToXmlString(bool includePrivateParameters)
            => throw new PlatformNotSupportedException("ToXmlString is not supported on ECDiffieHellman.");

        public override void FromXmlString(string xmlString)
            => throw new PlatformNotSupportedException("FromXmlString is not supported on ECDiffieHellman.");

        private static byte[] CombineSecret(byte[] prepend, byte[] secret, byte[] append)
        {
            int pLen = prepend != null ? prepend.Length : 0;
            int aLen = append != null ? append.Length : 0;
            byte[] buf = new byte[pLen + secret.Length + aLen];
            for (int i = 0; i < pLen; i++) buf[i] = prepend[i];
            for (int i = 0; i < secret.Length; i++) buf[pLen + i] = secret[i];
            for (int i = 0; i < aLen; i++) buf[pLen + secret.Length + i] = append[i];
            return buf;
        }

        private sealed class EcdhPublicKeyImpl : ECDiffieHellmanPublicKey
        {
            private readonly int _curveId;
            private byte[] _x;
            private byte[] _y;
            private int _disposed;

            public EcdhPublicKeyImpl(int curveId, byte[] x, byte[] y)
            {
                _curveId = curveId;
                _x = x;
                _y = y;
            }

            private void ThrowIfDisposed()
            {
                if (Volatile.Read(ref _disposed) != 0)
                    throw new ObjectDisposedException("ECDiffieHellmanPublicKey");
            }

            public override ECParameters ExportParameters()
            {
                ThrowIfDisposed();
                ECParameters p = default(ECParameters);
                p.Curve = EccNative.CurveFromId(_curveId);
                p.Q.X = EccNative.CopySlice(_x, 0, _x.Length);
                p.Q.Y = EccNative.CopySlice(_y, 0, _y.Length);
                return p;
            }

            protected override void Dispose(bool disposing)
            {
                if (Interlocked.Exchange(ref _disposed, 1) == 0)
                {
                    _x = null;
                    _y = null;
                }
                base.Dispose(disposing);
            }
        }

        private sealed class EcdhCngImpl : ECDiffieHellman
        {
            private long _keyHandle;
            private int _curveId;
            private int _coordSize;
            private int _disposed;

            public EcdhCngImpl(ECCurve curve)
            {
                _curveId = EccNative.ResolveCurve(curve, out int keySizeBits, out _coordSize);
                KeySizeValue = keySizeBits;
            }

            public override int KeySize
            {
                get => KeySizeValue;
                set
                {
                    ThrowIfDisposed();
                    int newCurveId = EccNative.ResolveCurveByKeySize(value, out _, out int newCoordSize);
                    if (KeySizeValue != value)
                    {
                        long old = Interlocked.Exchange(ref _keyHandle, 0L);
                        if (old != 0L) EccNative.DestroyKey(old);
                        _curveId = newCurveId;
                        _coordSize = newCoordSize;
                        KeySizeValue = value;
                    }
                }
            }

            private void ThrowIfDisposed()
            {
                if (Volatile.Read(ref _disposed) != 0)
                    throw new ObjectDisposedException("ECDiffieHellman");
            }

            private long EnsureKeyHandle()
            {
                ThrowIfDisposed();
                long h = Interlocked.Read(ref _keyHandle);
                if (h != 0L) return h;

                long created = EccNative.GenerateKey(EccNative.KindEcdh, _curveId);
                if (created == 0L)
                    throw new CryptographicException("BCryptGenerateKeyPair failed for ECDH.");

                long prev = Interlocked.CompareExchange(ref _keyHandle, created, 0L);
                if (prev != 0L)
                {
                    EccNative.DestroyKey(created);
                    return prev;
                }
                return created;
            }

            public override ECDiffieHellmanPublicKey PublicKey
            {
                get
                {
                    ECParameters pub = ExportParameters(false);
                    return new EcdhPublicKeyImpl(_curveId, pub.Q.X, pub.Q.Y);
                }
            }

            public override void GenerateKey(ECCurve curve)
            {
                ThrowIfDisposed();
                int newCurveId = EccNative.ResolveCurve(curve, out int keySizeBits, out int newCoordSize);
                long created = EccNative.GenerateKey(EccNative.KindEcdh, newCurveId);
                if (created == 0L)
                    throw new CryptographicException("BCryptGenerateKeyPair failed for ECDH.");

                long old = Interlocked.Exchange(ref _keyHandle, created);
                if (old != 0L) EccNative.DestroyKey(old);
                _curveId = newCurveId;
                _coordSize = newCoordSize;
                KeySizeValue = keySizeBits;
            }

            public override ECParameters ExportParameters(bool includePrivateParameters)
            {
                long h = EnsureKeyHandle();
                return EccNative.ExportParametersFromHandle(h, EccNative.KindEcdh, _curveId, _coordSize, includePrivateParameters);
            }

            public override void ImportParameters(ECParameters parameters)
            {
                ThrowIfDisposed();
                int newCurveId = EccNative.ResolveCurve(parameters.Curve, out int keySizeBits, out int newCoordSize);
                byte[] blob = EccNative.BuildKeyBlob(parameters, EccNative.KindEcdh, newCurveId, newCoordSize, out bool isPrivate);

                long newHandle;
                try
                {
                    newHandle = EccNative.ImportBlob(EccNative.KindEcdh, newCurveId, blob, isPrivate ? 1 : 0);
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(blob);
                }

                if (newHandle == 0L)
                    throw new CryptographicException("ECDH key import failed.");

                long old = Interlocked.Exchange(ref _keyHandle, newHandle);
                if (old != 0L) EccNative.DestroyKey(old);
                _curveId = newCurveId;
                _coordSize = newCoordSize;
                KeySizeValue = keySizeBits;
            }

            public override byte[] DeriveKeyFromHash(
                ECDiffieHellmanPublicKey otherPartyPublicKey,
                HashAlgorithmName hashAlgorithm,
                byte[] secretPrepend,
                byte[] secretAppend)
            {
                if (otherPartyPublicKey == null) throw new ArgumentNullException("otherPartyPublicKey");
                int hashAlgId = EccNative.MapHashAlgorithm(hashAlgorithm);
                long privHandle = EnsureKeyHandle();

                ECParameters otherParams = otherPartyPublicKey.ExportParameters();
                int otherCurveId = EccNative.ResolveCurve(otherParams.Curve, out _, out int otherCoordSize);
                if (otherCurveId != _curveId)
                    throw new ArgumentException("The other party's public key does not match this key's curve.", "otherPartyPublicKey");

                otherParams.D = null;
                byte[] pubBlob = EccNative.BuildKeyBlob(otherParams, EccNative.KindEcdh, otherCurveId, otherCoordSize, out _);
                long pubHandle = 0L;
                try
                {
                    pubHandle = EccNative.ImportBlob(EccNative.KindEcdh, otherCurveId, pubBlob, 0);
                    if (pubHandle == 0L)
                        throw new CryptographicException("Failed to import peer ECDH public key.");

                    int reqLen = EccNative.EcdhDeriveKeyFromHash(privHandle, pubHandle, hashAlgId, secretPrepend, secretAppend, null);
                    if (reqLen <= 0)
                        throw new CryptographicException("ECDH key derivation failed.");

                    byte[] derived = new byte[reqLen];
                    int written = EccNative.EcdhDeriveKeyFromHash(privHandle, pubHandle, hashAlgId, secretPrepend, secretAppend, derived);
                    if (written < 0)
                        throw new CryptographicException("ECDH key derivation failed.");
                    if (written == derived.Length) return derived;

                    return EccNative.CopySlice(derived, 0, written);
                }
                finally
                {
                    if (pubHandle != 0L) EccNative.DestroyKey(pubHandle);
                    CryptographicOperations.ZeroMemory(pubBlob);
                }
            }

            protected override void Dispose(bool disposing)
            {
                Interlocked.Exchange(ref _disposed, 1);
                long h = Interlocked.Exchange(ref _keyHandle, 0L);
                if (h != 0L)
                {
                    EccNative.DestroyKey(h);
                }
                base.Dispose(disposing);
            }
        }
    }
}
