#nullable enable

using System;
using System.Collections.Generic;
using System.Text;

namespace System.Security.Cryptography
{
    /// <summary>
    /// Standard RFC 5958 (PrivateKeyInfo / EncryptedPrivateKeyInfo), RFC 5280 (SubjectPublicKeyInfo),
    /// and RFC 8018 (PBES2 with PBKDF2 + AES-CBC / 3DES-CBC) ASN.1 DER codec.
    /// Zero GC, zero CRT, zero reflection.
    /// </summary>
    internal static class Pkcs8PbeCodec
    {
        internal const string OidPbes2 = "1.2.840.113549.1.5.13";
        internal const string OidPbkdf2 = "1.2.840.113549.1.5.12";
        internal const string OidHmacWithSha1 = "1.2.840.113549.2.7";
        internal const string OidHmacWithSha256 = "1.2.840.113549.2.9";
        internal const string OidHmacWithSha384 = "1.2.840.113549.2.10";
        internal const string OidHmacWithSha512 = "1.2.840.113549.2.11";
        internal const string OidAes128Cbc = "2.16.840.1.101.3.4.1.2";
        internal const string OidAes192Cbc = "2.16.840.1.101.3.4.1.22";
        internal const string OidAes256Cbc = "2.16.840.1.101.3.4.1.42";
        internal const string OidDesEde3Cbc = "1.2.840.113549.3.7";
        internal const string OidDsa = "1.2.840.10040.4.1";

        internal static byte[] EncodePrivateKeyInfo(string oid, byte[]? algorithmParamsDer, byte[] privateKeyBytes)
        {
            if (string.IsNullOrEmpty(oid))
                throw new ArgumentException("OID cannot be null or empty.", nameof(oid));
            ArgumentNullException.ThrowIfNull(privateKeyBytes);

            byte[] algId = EncodeAlgorithmIdentifier(oid, algorithmParamsDer);
            byte[] version = Asn1Helper.EncodeInteger(0);
            byte[] privOctet = Asn1Helper.EncodeOctetString(privateKeyBytes);
            return Asn1Helper.EncodeSequence(version, algId, privOctet);
        }

        internal static (string Oid, byte[]? AlgorithmParamsDer, byte[] PrivateKeyBytes, int BytesRead) DecodePrivateKeyInfo(ReadOnlySpan<byte> source)
        {
            int off = 0;
            ReadOnlySpan<byte> seq = Asn1Helper.ReadTlvExpect(source, ref off, Asn1Helper.TagSequence);
            int bytesRead = off;

            int seqOff = 0;
            if (!Asn1Helper.TryReadTlv(seq, ref seqOff, out byte verTag, out ReadOnlySpan<byte> verVal) || verTag != Asn1Helper.TagInteger)
                throw new CryptographicException("Invalid PKCS#8 PrivateKeyInfo version.");
            if (verVal.Length == 0 || (verVal[0] != 0 && verVal[0] != 1))
                throw new CryptographicException("Unsupported PKCS#8 PrivateKeyInfo version.");

            (string oid, byte[]? algParams) = ReadAlgorithmIdentifier(seq, ref seqOff);

            ReadOnlySpan<byte> privKeyVal = Asn1Helper.ReadTlvExpect(seq, ref seqOff, Asn1Helper.TagOctetString);
            return (oid, algParams, privKeyVal.ToArray(), bytesRead);
        }

        internal static byte[] EncodeSubjectPublicKeyInfo(string oid, byte[]? algorithmParamsDer, byte[] publicKeyBytes)
        {
            if (string.IsNullOrEmpty(oid))
                throw new ArgumentException("OID cannot be null or empty.", nameof(oid));
            ArgumentNullException.ThrowIfNull(publicKeyBytes);

            byte[] algId = EncodeAlgorithmIdentifier(oid, algorithmParamsDer);
            byte[] bitString = Asn1Helper.EncodeBitString(publicKeyBytes, 0);
            return Asn1Helper.EncodeSequence(algId, bitString);
        }

        internal static (string Oid, byte[]? AlgorithmParamsDer, byte[] PublicKeyBytes, int BytesRead) DecodeSubjectPublicKeyInfo(ReadOnlySpan<byte> source)
        {
            int off = 0;
            ReadOnlySpan<byte> seq = Asn1Helper.ReadTlvExpect(source, ref off, Asn1Helper.TagSequence);
            int bytesRead = off;

            int seqOff = 0;
            (string oid, byte[]? algParams) = ReadAlgorithmIdentifier(seq, ref seqOff);
            byte[] pubKeyBytes = Asn1Helper.ReadBitStringBytes(seq, ref seqOff);
            return (oid, algParams, pubKeyBytes, bytesRead);
        }

        internal static byte[] EncryptPrivateKeyInfo(byte[] pkcs8Der, ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters)
        {
            ArgumentNullException.ThrowIfNull(pkcs8Der);
            ArgumentNullException.ThrowIfNull(pbeParameters);

            (string encOid, int keyLen, int ivLen, bool isTripleDes) = ResolveCipher(pbeParameters.EncryptionAlgorithm);
            string prfOid = GetPrfOid(pbeParameters.HashAlgorithm);
            HashAlgorithmName hashAlg = string.IsNullOrEmpty(pbeParameters.HashAlgorithm.Name)
                ? HashAlgorithmName.SHA256
                : pbeParameters.HashAlgorithm;

            byte[] salt = RandomNumberGenerator.GetBytes(16);
            byte[] iv = RandomNumberGenerator.GetBytes(ivLen);
            byte[] key = Rfc2898DeriveBytes.Pbkdf2(passwordBytes, salt, pbeParameters.IterationCount, hashAlg, keyLen);
            try
            {
                byte[] encrypted = EncryptCbc(pkcs8Der, key, iv, isTripleDes);

                byte[] kdfAlgId = EncodeAlgorithmIdentifier(
                    OidPbkdf2,
                    Asn1Helper.EncodeSequence(
                        Asn1Helper.EncodeOctetString(salt),
                        Asn1Helper.EncodeInteger(pbeParameters.IterationCount),
                        EncodeAlgorithmIdentifier(prfOid, Asn1Helper.EncodeNull())));

                byte[] encAlgId = EncodeAlgorithmIdentifier(encOid, Asn1Helper.EncodeOctetString(iv));
                byte[] pbes2Params = Asn1Helper.EncodeSequence(kdfAlgId, encAlgId);
                byte[] outerAlgId = EncodeAlgorithmIdentifier(OidPbes2, pbes2Params);

                return Asn1Helper.EncodeSequence(outerAlgId, Asn1Helper.EncodeOctetString(encrypted));
            }
            finally
            {
                CryptographicOperations.ZeroMemory(key);
            }
        }

        internal static byte[] EncryptPrivateKeyInfo(byte[] pkcs8Der, ReadOnlySpan<char> password, PbeParameters pbeParameters)
        {
            byte[] passwordBytes = Encoding.UTF8.GetBytes(password.ToString());
            try
            {
                return EncryptPrivateKeyInfo(pkcs8Der, (ReadOnlySpan<byte>)passwordBytes, pbeParameters);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(passwordBytes);
            }
        }

        internal static byte[] DecryptPrivateKeyInfo(ReadOnlySpan<byte> source, ReadOnlySpan<byte> passwordBytes, out int bytesRead)
        {
            int off = 0;
            ReadOnlySpan<byte> seq = Asn1Helper.ReadTlvExpect(source, ref off, Asn1Helper.TagSequence);
            bytesRead = off;

            int seqOff = 0;
            (string outerOid, byte[]? outerParams) = ReadAlgorithmIdentifier(seq, ref seqOff);
            if (!string.Equals(outerOid, OidPbes2, StringComparison.Ordinal))
                throw new CryptographicException($"Unsupported EncryptedPrivateKeyInfo algorithm OID '{outerOid}'.");
            if (outerParams is null)
                throw new CryptographicException("Missing PBES2 parameters.");

            ReadOnlySpan<byte> encryptedData = Asn1Helper.ReadTlvExpect(seq, ref seqOff, Asn1Helper.TagOctetString);
            return DecryptPbes2(outerParams, encryptedData, passwordBytes);
        }

        internal static byte[] DecryptPrivateKeyInfo(ReadOnlySpan<byte> source, ReadOnlySpan<char> password, out int bytesRead)
        {
            byte[] passwordBytes = Encoding.UTF8.GetBytes(password.ToString());
            try
            {
                return DecryptPrivateKeyInfo(source, (ReadOnlySpan<byte>)passwordBytes, out bytesRead);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(passwordBytes);
            }
        }

        internal static bool TryCopyTo(byte[] data, Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < data.Length)
            {
                bytesWritten = 0;
                return false;
            }
            data.AsSpan().CopyTo(destination);
            bytesWritten = data.Length;
            return true;
        }

        internal static byte[] EncodeEcPrivateKeyInfo(ECParameters p)
        {
            p.Validate();
            if (p.D is null)
                throw new CryptographicException("EC private key parameter D is required.");

            string curveOid = Asn1Helper.GetCurveOid(p.Curve);
            byte[] curveOidDer = Asn1Helper.EncodeOid(curveOid);

            var items = new List<byte[]>
            {
                Asn1Helper.EncodeInteger(1),
                Asn1Helper.EncodeOctetString(p.D)
            };

            if (p.Q.X is not null && p.Q.Y is not null)
            {
                byte[] pub = new byte[1 + p.Q.X.Length + p.Q.Y.Length];
                pub[0] = 0x04;
                Buffer.BlockCopy(p.Q.X, 0, pub, 1, p.Q.X.Length);
                Buffer.BlockCopy(p.Q.Y, 0, pub, 1 + p.Q.X.Length, p.Q.Y.Length);
                items.Add(Asn1Helper.EncodeContextSpecific(1, true, Asn1Helper.EncodeBitString(pub, 0)));
            }

            byte[] ecPrivKeyDer = Asn1Helper.EncodeSequence(items);
            return EncodePrivateKeyInfo(Asn1Helper.OidEcPublicKey, curveOidDer, ecPrivKeyDer);
        }

        internal static ECParameters DecodeEcPrivateKeyInfo(ReadOnlySpan<byte> source, out int bytesRead)
        {
            (string oid, byte[]? algParams, byte[] privBytes, int read) = DecodePrivateKeyInfo(source);
            bytesRead = read;

            if (!string.Equals(oid, Asn1Helper.OidEcPublicKey, StringComparison.Ordinal))
                throw new CryptographicException($"Expected EC OID '{Asn1Helper.OidEcPublicKey}', got '{oid}'.");

            string? curveOid = null;
            if (algParams is not null && algParams.Length > 0)
            {
                int pOff = 0;
                curveOid = Asn1Helper.ReadOid(algParams, ref pOff);
            }

            int ecOff = 0;
            ReadOnlySpan<byte> ecSeq = Asn1Helper.ReadTlvExpect(privBytes, ref ecOff, Asn1Helper.TagSequence);
            int innerOff = 0;
            ReadOnlySpan<byte> ver = Asn1Helper.ReadTlvExpect(ecSeq, ref innerOff, Asn1Helper.TagInteger);
            if (ver.Length == 0 || ver[0] != 1)
                throw new CryptographicException("Invalid ECPrivateKey version.");

            ReadOnlySpan<byte> dVal = Asn1Helper.ReadTlvExpect(ecSeq, ref innerOff, Asn1Helper.TagOctetString);
            byte[] d = dVal.ToArray();
            byte[]? qx = null;
            byte[]? qy = null;

            while (innerOff < ecSeq.Length)
            {
                if (!Asn1Helper.TryReadTlv(ecSeq, ref innerOff, out byte tag, out ReadOnlySpan<byte> val))
                    break;
                if (tag == 0xA0 && curveOid is null)
                {
                    int cOff = 0;
                    curveOid = Asn1Helper.ReadOid(val, ref cOff);
                }
                else if (tag == 0xA1)
                {
                    int bOff = 0;
                    byte[] pub = Asn1Helper.ReadBitStringBytes(val, ref bOff);
                    if (pub.Length >= 3 && pub[0] == 0x04)
                    {
                        int coordLen = (pub.Length - 1) / 2;
                        qx = new byte[coordLen];
                        qy = new byte[coordLen];
                        Buffer.BlockCopy(pub, 1, qx, 0, coordLen);
                        Buffer.BlockCopy(pub, 1 + coordLen, qy, 0, coordLen);
                    }
                }
            }

            if (string.IsNullOrEmpty(curveOid))
                throw new CryptographicException("Missing EC curve OID in PKCS#8 PrivateKeyInfo.");

            return new ECParameters
            {
                Curve = ECCurve.CreateFromValue(curveOid),
                D = d,
                Q = new ECPoint { X = qx, Y = qy }
            };
        }

        internal static byte[] EncodeDsaSubjectPublicKeyInfo(DSAParameters p)
        {
            if (p.P is null || p.Q is null || p.G is null || p.Y is null)
                throw new CryptographicException("DSA parameters P, Q, G, and Y are required.");

            byte[] dssParams = Asn1Helper.EncodeSequence(
                Asn1Helper.EncodeUnsignedInteger(p.P),
                Asn1Helper.EncodeUnsignedInteger(p.Q),
                Asn1Helper.EncodeUnsignedInteger(p.G));
            byte[] yDer = Asn1Helper.EncodeUnsignedInteger(p.Y);
            return EncodeSubjectPublicKeyInfo(OidDsa, dssParams, yDer);
        }

        internal static DSAParameters DecodeDsaSubjectPublicKeyInfo(ReadOnlySpan<byte> source, out int bytesRead)
        {
            (string oid, byte[]? algParams, byte[] pubBytes, int read) = DecodeSubjectPublicKeyInfo(source);
            bytesRead = read;

            if (!string.Equals(oid, OidDsa, StringComparison.Ordinal))
                throw new CryptographicException($"Expected DSA OID '{OidDsa}', got '{oid}'.");
            if (algParams is null)
                throw new CryptographicException("Missing DSA Dss-Parms in SubjectPublicKeyInfo.");

            int pOff = 0;
            ReadOnlySpan<byte> paramSeq = Asn1Helper.ReadTlvExpect(algParams, ref pOff, Asn1Helper.TagSequence);
            int dOff = 0;
            byte[] p = Asn1Helper.ReadUnsignedInteger(paramSeq, ref dOff);
            byte[] q = Asn1Helper.ReadUnsignedInteger(paramSeq, ref dOff);
            byte[] g = Asn1Helper.ReadUnsignedInteger(paramSeq, ref dOff);

            int yOff = 0;
            byte[] y = Asn1Helper.ReadUnsignedInteger(pubBytes, ref yOff);

            return new DSAParameters { P = p, Q = q, G = g, Y = y };
        }

        internal static byte[] EncodeDsaPrivateKeyInfo(DSAParameters p)
        {
            if (p.P is null || p.Q is null || p.G is null || p.X is null)
                throw new CryptographicException("DSA parameters P, Q, G, and X are required.");

            byte[] dssParams = Asn1Helper.EncodeSequence(
                Asn1Helper.EncodeUnsignedInteger(p.P),
                Asn1Helper.EncodeUnsignedInteger(p.Q),
                Asn1Helper.EncodeUnsignedInteger(p.G));
            byte[] xDer = Asn1Helper.EncodeUnsignedInteger(p.X);
            return EncodePrivateKeyInfo(OidDsa, dssParams, xDer);
        }

        internal static DSAParameters DecodeDsaPrivateKeyInfo(ReadOnlySpan<byte> source, out int bytesRead)
        {
            (string oid, byte[]? algParams, byte[] privBytes, int read) = DecodePrivateKeyInfo(source);
            bytesRead = read;

            if (!string.Equals(oid, OidDsa, StringComparison.Ordinal))
                throw new CryptographicException($"Expected DSA OID '{OidDsa}', got '{oid}'.");
            if (algParams is null)
                throw new CryptographicException("Missing DSA Dss-Parms in PrivateKeyInfo.");

            int pOff = 0;
            ReadOnlySpan<byte> paramSeq = Asn1Helper.ReadTlvExpect(algParams, ref pOff, Asn1Helper.TagSequence);
            int dOff = 0;
            byte[] p = Asn1Helper.ReadUnsignedInteger(paramSeq, ref dOff);
            byte[] q = Asn1Helper.ReadUnsignedInteger(paramSeq, ref dOff);
            byte[] g = Asn1Helper.ReadUnsignedInteger(paramSeq, ref dOff);

            int xOff = 0;
            byte[] x = Asn1Helper.ReadUnsignedInteger(privBytes, ref xOff);

            return new DSAParameters { P = p, Q = q, G = g, X = x };
        }

        internal static byte[] EncodeAlgorithmIdentifier(string oid, byte[]? paramsDer)
        {
            byte[] oidDer = Asn1Helper.EncodeOid(oid);
            if (paramsDer is null || paramsDer.Length == 0)
                return Asn1Helper.EncodeSequence(oidDer);
            return Asn1Helper.EncodeSequence(oidDer, paramsDer);
        }

        internal static (string Oid, byte[]? ParamsDer) ReadAlgorithmIdentifier(ReadOnlySpan<byte> data, ref int offset)
        {
            ReadOnlySpan<byte> seq = Asn1Helper.ReadTlvExpect(data, ref offset, Asn1Helper.TagSequence);
            int seqOff = 0;
            string oid = Asn1Helper.ReadOid(seq, ref seqOff);
            byte[]? paramsDer = null;
            if (seqOff < seq.Length)
            {
                paramsDer = seq.Slice(seqOff).ToArray();
            }
            return (oid, paramsDer);
        }

        private static byte[] DecryptPbes2(ReadOnlySpan<byte> pbes2ParamsDer, ReadOnlySpan<byte> encryptedData, ReadOnlySpan<byte> passwordBytes)
        {
            int pOff = 0;
            ReadOnlySpan<byte> pbes2Seq = Asn1Helper.ReadTlvExpect(pbes2ParamsDer, ref pOff, Asn1Helper.TagSequence);

            int sOff = 0;
            (string kdfOid, byte[]? kdfParams) = ReadAlgorithmIdentifier(pbes2Seq, ref sOff);
            if (!string.Equals(kdfOid, OidPbkdf2, StringComparison.Ordinal))
                throw new CryptographicException($"Unsupported PBES2 KDF OID '{kdfOid}'.");
            if (kdfParams is null)
                throw new CryptographicException("Missing PBKDF2 parameters.");

            (string encOid, byte[]? encParams) = ReadAlgorithmIdentifier(pbes2Seq, ref sOff);
            if (encParams is null)
                throw new CryptographicException("Missing PBES2 encryption parameters.");

            int kOff = 0;
            ReadOnlySpan<byte> kdfSeq = Asn1Helper.ReadTlvExpect(kdfParams, ref kOff, Asn1Helper.TagSequence);
            int kInner = 0;
            ReadOnlySpan<byte> salt = Asn1Helper.ReadTlvExpect(kdfSeq, ref kInner, Asn1Helper.TagOctetString);
            int iterations = ReadSmallPositiveInt(kdfSeq, ref kInner);

            HashAlgorithmName hashAlg = HashAlgorithmName.SHA1;
            if (kInner < kdfSeq.Length && kdfSeq[kInner] == Asn1Helper.TagInteger)
            {
                _ = ReadSmallPositiveInt(kdfSeq, ref kInner); // optional keyLength
            }
            if (kInner < kdfSeq.Length && kdfSeq[kInner] == Asn1Helper.TagSequence)
            {
                (string prfOid, _) = ReadAlgorithmIdentifier(kdfSeq, ref kInner);
                hashAlg = PrfOidToHashAlgorithm(prfOid);
            }

            (int keyLen, int ivLen, bool isTripleDes) = ResolveCipherOid(encOid);
            int ivOff = 0;
            ReadOnlySpan<byte> iv = Asn1Helper.ReadTlvExpect(encParams, ref ivOff, Asn1Helper.TagOctetString);
            if (iv.Length != ivLen)
                throw new CryptographicException("Invalid PBES2 IV length.");

            byte[] key = Rfc2898DeriveBytes.Pbkdf2(passwordBytes, salt, iterations, hashAlg, keyLen);
            try
            {
                return DecryptCbc(encryptedData.ToArray(), key, iv.ToArray(), isTripleDes);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(key);
            }
        }

        private static int ReadSmallPositiveInt(ReadOnlySpan<byte> data, ref int offset)
        {
            ReadOnlySpan<byte> val = Asn1Helper.ReadTlvExpect(data, ref offset, Asn1Helper.TagInteger);
            if (val.Length == 0 || val.Length > 4)
                throw new CryptographicException("Invalid ASN.1 integer.");
            int result = 0;
            for (int i = 0; i < val.Length; i++)
                result = (result << 8) | val[i];
            if (result <= 0)
                throw new CryptographicException("Expected positive ASN.1 integer.");
            return result;
        }

        private static (string Oid, int KeyLen, int IvLen, bool IsTripleDes) ResolveCipher(PbeEncryptionAlgorithm alg) => alg switch
        {
            PbeEncryptionAlgorithm.Aes128Cbc => (OidAes128Cbc, 16, 16, false),
            PbeEncryptionAlgorithm.Aes192Cbc => (OidAes192Cbc, 24, 16, false),
            PbeEncryptionAlgorithm.Aes256Cbc => (OidAes256Cbc, 32, 16, false),
            PbeEncryptionAlgorithm.TripleDes3KeyPkcs12 => (OidDesEde3Cbc, 24, 8, true),
            _ => throw new CryptographicException($"Unsupported PBE encryption algorithm: {alg}.")
        };

        private static (int KeyLen, int IvLen, bool IsTripleDes) ResolveCipherOid(string oid) => oid switch
        {
            OidAes128Cbc => (16, 16, false),
            OidAes192Cbc => (24, 16, false),
            OidAes256Cbc => (32, 16, false),
            OidDesEde3Cbc => (24, 8, true),
            _ => throw new CryptographicException($"Unsupported PBES2 encryption OID '{oid}'.")
        };

        private static string GetPrfOid(HashAlgorithmName hashAlgorithm)
        {
            string? name = hashAlgorithm.Name;
            if (string.IsNullOrEmpty(name) || string.Equals(name, "SHA256", StringComparison.OrdinalIgnoreCase))
                return OidHmacWithSha256;
            if (string.Equals(name, "SHA1", StringComparison.OrdinalIgnoreCase))
                return OidHmacWithSha1;
            if (string.Equals(name, "SHA384", StringComparison.OrdinalIgnoreCase))
                return OidHmacWithSha384;
            if (string.Equals(name, "SHA512", StringComparison.OrdinalIgnoreCase))
                return OidHmacWithSha512;
            throw new CryptographicException($"Unsupported PBKDF2 PRF hash algorithm '{name}'.");
        }

        private static HashAlgorithmName PrfOidToHashAlgorithm(string oid) => oid switch
        {
            OidHmacWithSha1 => HashAlgorithmName.SHA1,
            OidHmacWithSha256 => HashAlgorithmName.SHA256,
            OidHmacWithSha384 => HashAlgorithmName.SHA384,
            OidHmacWithSha512 => HashAlgorithmName.SHA512,
            _ => throw new CryptographicException($"Unsupported PBKDF2 PRF OID '{oid}'.")
        };

        private static byte[] EncryptCbc(byte[] plaintext, byte[] key, byte[] iv, bool isTripleDes)
        {
            if (isTripleDes)
            {
                using TripleDES tdes = TripleDES.Create();
                tdes.Mode = CipherMode.CBC;
                tdes.Padding = PaddingMode.PKCS7;
                tdes.Key = key;
                tdes.IV = iv;
                using ICryptoTransform enc = tdes.CreateEncryptor();
                return enc.TransformFinalBlock(plaintext, 0, plaintext.Length);
            }
            else
            {
                using Aes aes = Aes.Create();
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = key;
                aes.IV = iv;
                using ICryptoTransform enc = aes.CreateEncryptor();
                return enc.TransformFinalBlock(plaintext, 0, plaintext.Length);
            }
        }

        private static byte[] DecryptCbc(byte[] ciphertext, byte[] key, byte[] iv, bool isTripleDes)
        {
            if (isTripleDes)
            {
                using TripleDES tdes = TripleDES.Create();
                tdes.Mode = CipherMode.CBC;
                tdes.Padding = PaddingMode.PKCS7;
                tdes.Key = key;
                tdes.IV = iv;
                using ICryptoTransform dec = tdes.CreateDecryptor();
                return dec.TransformFinalBlock(ciphertext, 0, ciphertext.Length);
            }
            else
            {
                using Aes aes = Aes.Create();
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = key;
                aes.IV = iv;
                using ICryptoTransform dec = aes.CreateDecryptor();
                return dec.TransformFinalBlock(ciphertext, 0, ciphertext.Length);
            }
        }
    }
}
