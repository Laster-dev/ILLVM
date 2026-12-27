// DsaAndFormatters.cs
#nullable enable

using System;
using System.IO;
using System.Numerics;

namespace System.Security.Cryptography
{
    public struct DSAParameters
    {
        public byte[]? P;
        public byte[]? Q;
        public byte[]? G;
        public byte[]? Y;
        public byte[]? J;
        public byte[]? X;
        public byte[]? Seed;
        public int Counter;
    }

    public abstract partial class DSA : AsymmetricAlgorithm
    {
        public static new DSA Create() => new DSACng();

        public static new DSA Create(string algName)
        {
            ArgumentNullException.ThrowIfNull(algName);
            return algName switch
            {
                "DSA" or "System.Security.Cryptography.DSA" or "DSACng" or "System.Security.Cryptography.DSACng" => new DSACng(),
                "DSACryptoServiceProvider" or "System.Security.Cryptography.DSACryptoServiceProvider" => new DSACryptoServiceProvider(),
                _ => throw new CryptographicException($"Unknown DSA algorithm '{algName}'.")
            };
        }

        public abstract byte[] CreateSignature(byte[] rgbHash);

        public abstract bool VerifySignature(byte[] rgbHash, byte[] rgbSignature);

        public virtual byte[] SignData(byte[] data, HashAlgorithmName hashAlgorithm)
        {
            ArgumentNullException.ThrowIfNull(data);
            return SignData(data, 0, data.Length, hashAlgorithm);
        }

        public virtual byte[] SignData(byte[] data, int offset, int count, HashAlgorithmName hashAlgorithm)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentOutOfRangeException.ThrowIfNegative(offset);
            ArgumentOutOfRangeException.ThrowIfNegative(count);
            if (count > data.Length - offset)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            byte[] hash = HashData(data.AsSpan(offset, count), hashAlgorithm);
            return CreateSignature(hash);
        }

        public virtual byte[] SignData(Stream data, HashAlgorithmName hashAlgorithm)
        {
            ArgumentNullException.ThrowIfNull(data);
            byte[] hash = HashData(data, hashAlgorithm);
            return CreateSignature(hash);
        }

        public virtual bool TrySignData(ReadOnlySpan<byte> data, Span<byte> destination, HashAlgorithmName hashAlgorithm, out int bytesWritten)
        {
            byte[] hash = HashData(data, hashAlgorithm);
            return TryCreateSignature(hash, destination, out bytesWritten);
        }

        public virtual bool TryCreateSignature(ReadOnlySpan<byte> hash, Span<byte> destination, out int bytesWritten)
        {
            byte[] signature = CreateSignature(hash.ToArray());
            if (signature.Length <= destination.Length)
            {
                signature.AsSpan().CopyTo(destination);
                bytesWritten = signature.Length;
                return true;
            }

            bytesWritten = 0;
            return false;
        }

        public bool VerifyData(byte[] data, byte[] signature, HashAlgorithmName hashAlgorithm)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(signature);
            return VerifyData(data, 0, data.Length, signature, hashAlgorithm);
        }

        public virtual bool VerifyData(byte[] data, int offset, int count, byte[] signature, HashAlgorithmName hashAlgorithm)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(signature);
            ArgumentOutOfRangeException.ThrowIfNegative(offset);
            ArgumentOutOfRangeException.ThrowIfNegative(count);
            if (count > data.Length - offset)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            byte[] hash = HashData(data.AsSpan(offset, count), hashAlgorithm);
            return VerifySignature(hash, signature);
        }

        public virtual bool VerifyData(Stream data, byte[] signature, HashAlgorithmName hashAlgorithm)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(signature);
            byte[] hash = HashData(data, hashAlgorithm);
            return VerifySignature(hash, signature);
        }

        public virtual bool VerifyData(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature, HashAlgorithmName hashAlgorithm)
        {
            byte[] hash = HashData(data, hashAlgorithm);
            return VerifySignature(hash, signature.ToArray());
        }

        protected virtual byte[] HashData(ReadOnlySpan<byte> data, HashAlgorithmName hashAlgorithm)
        {
            if (string.IsNullOrEmpty(hashAlgorithm.Name))
            {
                throw new ArgumentException("Hash algorithm name cannot be null or empty.", nameof(hashAlgorithm));
            }

            using HashAlgorithm hasher = CreateHashAlgorithm(hashAlgorithm);
            return hasher.ComputeHash(data.ToArray());
        }

        protected virtual byte[] HashData(Stream data, HashAlgorithmName hashAlgorithm)
        {
            if (string.IsNullOrEmpty(hashAlgorithm.Name))
            {
                throw new ArgumentException("Hash algorithm name cannot be null or empty.", nameof(hashAlgorithm));
            }

            using HashAlgorithm hasher = CreateHashAlgorithm(hashAlgorithm);
            return hasher.ComputeHash(data);
        }

        public abstract DSAParameters ExportParameters(bool includePrivateParameters);

        public abstract void ImportParameters(DSAParameters parameters);

        private static HashAlgorithm CreateHashAlgorithm(HashAlgorithmName hashAlgorithm)
        {
            string? name = hashAlgorithm.Name;
            if (string.Equals(name, "SHA1", StringComparison.OrdinalIgnoreCase))
            {
                return SHA1.Create();
            }

            if (string.Equals(name, "SHA256", StringComparison.OrdinalIgnoreCase))
            {
                return SHA256.Create();
            }

            if (string.Equals(name, "SHA384", StringComparison.OrdinalIgnoreCase))
            {
                return SHA384.Create();
            }

            if (string.Equals(name, "SHA512", StringComparison.OrdinalIgnoreCase))
            {
                return SHA512.Create();
            }

            throw new CryptographicException($"Unsupported hash algorithm '{name}'.");
        }
    }

    public sealed partial class DSACng : DSA
    {
        private DSAParameters _parameters;

        public DSACng()
            : this(2048)
        {
        }

        public DSACng(int keySize)
        {
            KeySizeValue = keySize;
            InitializeDefaultParameters(keySize);
        }

        public override string? KeyExchangeAlgorithm => null;

        public override string? SignatureAlgorithm => "DSA";

        public override int KeySize
        {
            get => KeySizeValue;
            set
            {
                KeySizeValue = value;
                InitializeDefaultParameters(value);
            }
        }

        public override DSAParameters ExportParameters(bool includePrivateParameters)
        {
            return new DSAParameters
            {
                P = CloneOrNull(_parameters.P),
                Q = CloneOrNull(_parameters.Q),
                G = CloneOrNull(_parameters.G),
                Y = CloneOrNull(_parameters.Y),
                J = CloneOrNull(_parameters.J),
                X = includePrivateParameters ? CloneOrNull(_parameters.X) : null,
                Seed = CloneOrNull(_parameters.Seed),
                Counter = _parameters.Counter
            };
        }

        public override void ImportParameters(DSAParameters parameters)
        {
            if (parameters.P is null || parameters.Q is null || parameters.G is null)
            {
                throw new CryptographicException("DSA parameters P, Q, and G are required.");
            }

            _parameters = new DSAParameters
            {
                P = CloneOrNull(parameters.P),
                Q = CloneOrNull(parameters.Q),
                G = CloneOrNull(parameters.G),
                Y = CloneOrNull(parameters.Y),
                J = CloneOrNull(parameters.J),
                X = CloneOrNull(parameters.X),
                Seed = CloneOrNull(parameters.Seed),
                Counter = parameters.Counter
            };

            KeySizeValue = parameters.P.Length * 8;
        }

        public override byte[] CreateSignature(byte[] rgbHash)
        {
            ArgumentNullException.ThrowIfNull(rgbHash);
            if (_parameters.Q is null || _parameters.Q.Length == 0)
            {
                throw new CryptographicException("DSA key parameters are not initialized.");
            }

            if (_parameters.X is null || _parameters.X.Length == 0)
            {
                throw new CryptographicException("DSA private key parameter X is required to sign.");
            }

            int componentSize = _parameters.Q.Length;
            byte[] signature = new byte[componentSize * 2];
            TryCreateSignature(rgbHash, signature, out int bytesWritten);
            if (bytesWritten == signature.Length)
            {
                return signature;
            }

            byte[] exact = new byte[bytesWritten];
            signature.AsSpan(0, bytesWritten).CopyTo(exact);
            return exact;
        }

        public override bool TryCreateSignature(ReadOnlySpan<byte> hash, Span<byte> destination, out int bytesWritten)
        {
            if (_parameters.P is null || _parameters.Q is null || _parameters.G is null ||
                _parameters.P.Length == 0 || _parameters.Q.Length == 0 || _parameters.G.Length == 0)
            {
                throw new CryptographicException("DSA key parameters are not initialized.");
            }

            if (_parameters.X is null || _parameters.X.Length == 0)
            {
                throw new CryptographicException("DSA private key parameter X is required to sign.");
            }

            int componentSize = _parameters.Q.Length;
            int required = componentSize * 2;
            if (destination.Length < required)
            {
                bytesWritten = 0;
                return false;
            }

            BigInteger p = BytesToBigInt(_parameters.P);
            BigInteger q = BytesToBigInt(_parameters.Q);
            BigInteger g = BytesToBigInt(_parameters.G);
            BigInteger x = BytesToBigInt(_parameters.X);
            BigInteger z = HashToBigInt(hash, q);

            BigInteger r = BigInteger.Zero;
            BigInteger s = BigInteger.Zero;
            byte[] kBuf = new byte[componentSize];
            try
            {
                while (r.IsZero || s.IsZero)
                {
                    RandomNumberGenerator.Fill(kBuf);
                    BigInteger k = BytesToBigInt(kBuf) % (q - BigInteger.One) + BigInteger.One;
                    r = BigInteger.ModPow(g, k, p) % q;
                    if (r.IsZero) continue;
                    BigInteger kInv = ModInverse(k, q);
                    s = (kInv * (z + x * r)) % q;
                }
            }
            finally
            {
                CryptographicOperations.ZeroMemory(kBuf);
            }

            BigIntToFixedBytes(r, destination.Slice(0, componentSize));
            BigIntToFixedBytes(s, destination.Slice(componentSize, componentSize));
            bytesWritten = required;
            return true;
        }

        public override bool VerifySignature(byte[] rgbHash, byte[] rgbSignature)
        {
            ArgumentNullException.ThrowIfNull(rgbHash);
            ArgumentNullException.ThrowIfNull(rgbSignature);

            if (_parameters.P is null || _parameters.Q is null || _parameters.G is null ||
                _parameters.P.Length == 0 || _parameters.Q.Length == 0 || _parameters.G.Length == 0)
            {
                throw new CryptographicException("DSA key parameters are not initialized.");
            }

            int componentSize = _parameters.Q.Length;
            if (rgbSignature.Length != componentSize * 2)
                return false;

            BigInteger p = BytesToBigInt(_parameters.P);
            BigInteger q = BytesToBigInt(_parameters.Q);
            BigInteger g = BytesToBigInt(_parameters.G);
            BigInteger y;
            if (_parameters.Y is not null && _parameters.Y.Length > 0)
                y = BytesToBigInt(_parameters.Y);
            else if (_parameters.X is not null && _parameters.X.Length > 0)
                y = BigInteger.ModPow(g, BytesToBigInt(_parameters.X), p);
            else
                throw new CryptographicException("DSA public key parameter Y is required to verify.");

            BigInteger r = BytesToBigInt(rgbSignature.AsSpan(0, componentSize));
            BigInteger s = BytesToBigInt(rgbSignature.AsSpan(componentSize, componentSize));
            if (r <= BigInteger.Zero || r >= q || s <= BigInteger.Zero || s >= q)
                return false;

            BigInteger z = HashToBigInt(rgbHash, q);
            BigInteger w = ModInverse(s, q);
            if (w.IsZero) return false;
            BigInteger u1 = (z * w) % q;
            BigInteger u2 = (r * w) % q;
            BigInteger v = ((BigInteger.ModPow(g, u1, p) * BigInteger.ModPow(y, u2, p)) % p) % q;
            return v == r;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ZeroArray(_parameters.P);
                ZeroArray(_parameters.Q);
                ZeroArray(_parameters.G);
                ZeroArray(_parameters.Y);
                ZeroArray(_parameters.J);
                ZeroArray(_parameters.X);
                ZeroArray(_parameters.Seed);
            }

            base.Dispose(disposing);
        }

        private void InitializeDefaultParameters(int keySizeBits)
        {
            // Standard RFC 5114 / FIPS 186-4 1024-bit MODP group (1024-bit p, 160-bit q)
            // for fast, deterministic, mathematically valid DSA domain parameters.
            byte[] pBytes;
            byte[] qBytes;
            byte[] gBytes;
            if (keySizeBits <= 1024)
            {
                pBytes = Convert.FromHexString(
                    "B10B8F96A080E01DDE92DE5EAE5D54EC52C99FBCFB06A3C6" +
                    "9A6A9DCA52D23B616073E28675A23D189838EF1E2EE652C0" +
                    "13ECB4AEA906112324975C3CD49B83BFACCBDD7D90C4BD70" +
                    "98488E9C219A73724EFFD6FAE5644738FAA31A4FF55BCCC0" +
                    "A151AF5F0DC8B4BD45BF37DF365C1A65E68CFDA76D4DA708" +
                    "DF1FB2BC2E4A4371");
                qBytes = Convert.FromHexString("F518AA8781A8DF278ABA4E7D64B7CB9D49462353");
                gBytes = Convert.FromHexString(
                    "A4D1CBD5C3FD34126765A442EFB99905F8104DD258AC507F" +
                    "D6406CFF14266D31266FEA1E5C41564B777E690F5504F213" +
                    "160217B4B01B886A5E91547F9E2749F4D7FBD7D3B9A92EE1" +
                    "909D0D2263F80A76A6A24C087A091F531DBF0A0169B6A28A" +
                    "D662A4D18E73AFA32D779D5918D08BC8858F4DCEF97C2A24" +
                    "855E6EEB22B3B2E5");
            }
            else
            {
                // RFC 5114 Section 2.2 (2048-bit p, 224-bit q)
                pBytes = Convert.FromHexString(
                    "AD107E1E9123A9D0D660FAA79559C51FA20D64E5683B9FD1" +
                    "B54B1597B61D0A75E6FA141DF95A56DBAF9A3C407BA1DF15" +
                    "EB3D688A309C180E1DE6B85A1274A0A66D3F8152AD6AC212" +
                    "9037C9EDEFDA4DF8D91E8FEF55B7394B7AD5B7D0B6C12207" +
                    "C9F98D11ED34DBF6C6BA0B2C8BBC27BE6A00E0A0B9C49708" +
                    "B3BF8A317091883681286130BC8985DB1602E714415D9330" +
                    "278273C7DE31EFDC7310F7121FD5A07415987D9ADC0A486D" +
                    "CDF93ACC44328387315D75E198C641A480CD86A1B9E587E8" +
                    "BE60E69CC928B2B9C52172E413042E9B23F10B0E16E79763" +
                    "C9B53DCF4BA80A29E3FB73C16B8E75B97EF363E2FFA31F71" +
                    "CF9DE5384E71B81C0AC4DFFE0C10E64F");
                qBytes = Convert.FromHexString("801C0D34C58D93FE997177101F80535A4738CEBCBF389A99B36371EB");
                gBytes = Convert.FromHexString(
                    "AC4032EF4F2D9AE39DF30B5C8FFDAC506CDEBE7B89998CAF" +
                    "74866A08CFE4FFE3A6824A4E10B9A6F0DD921F01A70C4AFA" +
                    "AB739D7700C29F52C57DB17C620A8652BE5E9001A8D66AD7" +
                    "C17669101999024AF4D027275AC1348BB8A762D0521BC98A" +
                    "E247150422EA1ED409939D54DA7460CDB5F6C6B250717CBE" +
                    "F180EB34118E98D119529A45D6F834566E3025E316A330EF" +
                    "BB77A86F0C1AB15B051AE3D428C8F8ACB70A8137150B8EEB" +
                    "10E183EDD19963DDD9E263E4770589EF6AA21E7F5F2FF381" +
                    "B539CCE3409D13CD566AFBB48D6C019181E1BCFE94B30269" +
                    "EDFE72FE9B6AA4BD7B5A0F1C71CFFF4C19C418E1F6EC0179" +
                    "81BC087F2A7065B384B890D3191F2BFA");
            }

            BigInteger p = BytesToBigInt(pBytes);
            BigInteger q = BytesToBigInt(qBytes);
            BigInteger g = BytesToBigInt(gBytes);

            byte[] xBuf = new byte[qBytes.Length];
            RandomNumberGenerator.Fill(xBuf);
            BigInteger x = BytesToBigInt(xBuf) % (q - BigInteger.One) + BigInteger.One;
            CryptographicOperations.ZeroMemory(xBuf);

            BigInteger y = BigInteger.ModPow(g, x, p);
            byte[] xBytes = new byte[qBytes.Length];
            byte[] yBytes = new byte[pBytes.Length];
            BigIntToFixedBytes(x, xBytes);
            BigIntToFixedBytes(y, yBytes);

            _parameters = new DSAParameters
            {
                P = pBytes,
                Q = qBytes,
                G = gBytes,
                X = xBytes,
                Y = yBytes,
                Counter = 0
            };
        }

        private static BigInteger BytesToBigInt(ReadOnlySpan<byte> bigEndianUnsigned)
            => new BigInteger(bigEndianUnsigned.ToArray(), isUnsigned: true, isBigEndian: true);

        private static void BigIntToFixedBytes(BigInteger value, Span<byte> destination)
        {
            destination.Clear();
            byte[] raw = value.ToByteArray(isUnsigned: true, isBigEndian: true);
            if (raw.Length <= destination.Length)
            {
                raw.AsSpan().CopyTo(destination.Slice(destination.Length - raw.Length));
            }
            else
            {
                raw.AsSpan(raw.Length - destination.Length).CopyTo(destination);
            }
        }

        private static BigInteger HashToBigInt(ReadOnlySpan<byte> hash, BigInteger q)
        {
            int qBytes = q.GetByteCount(isUnsigned: true);
            ReadOnlySpan<byte> slice = hash.Length > qBytes ? hash.Slice(0, qBytes) : hash;
            return BytesToBigInt(slice) % q;
        }

        private static BigInteger ModInverse(BigInteger a, BigInteger m)
        {
            BigInteger t = BigInteger.Zero, newT = BigInteger.One;
            BigInteger r = m, newR = a % m;
            if (newR < BigInteger.Zero) newR += m;
            while (!newR.IsZero)
            {
                BigInteger quotient = r / newR;
                BigInteger tmpT = t - quotient * newT;
                t = newT;
                newT = tmpT;
                BigInteger tmpR = r - quotient * newR;
                r = newR;
                newR = tmpR;
            }
            if (r > BigInteger.One)
                return BigInteger.Zero;
            if (t < BigInteger.Zero)
                t += m;
            return t;
        }

        private static byte[]? CloneOrNull(byte[]? source)
        {
            if (source is null)
            {
                return null;
            }

            byte[] copy = new byte[source.Length];
            source.AsSpan().CopyTo(copy);
            return copy;
        }

        private static void ZeroArray(byte[]? buffer)
        {
            if (buffer is not null)
            {
                CryptographicOperations.ZeroMemory(buffer);
            }
        }
    }

    public sealed partial class DSACryptoServiceProvider : DSA
    {
        private readonly DSACng _inner;

        public DSACryptoServiceProvider()
            : this(2048)
        {
        }

        public DSACryptoServiceProvider(int keySize)
        {
            _inner = new DSACng(keySize);
            KeySizeValue = _inner.KeySize;
        }

        public bool PublicOnly
        {
            get
            {
                DSAParameters p = _inner.ExportParameters(includePrivateParameters: true);
                return p.X is null || p.X.Length == 0;
            }
        }

        public bool PersistKeyInCsp { get; set; }

        public override string? KeyExchangeAlgorithm => _inner.KeyExchangeAlgorithm;

        public override string? SignatureAlgorithm => _inner.SignatureAlgorithm;

        public override int KeySize => _inner.KeySize;

        public override DSAParameters ExportParameters(bool includePrivateParameters)
            => _inner.ExportParameters(includePrivateParameters);

        public override void ImportParameters(DSAParameters parameters)
        {
            _inner.ImportParameters(parameters);
            KeySizeValue = _inner.KeySize;
        }

        public override byte[] CreateSignature(byte[] rgbHash)
            => _inner.CreateSignature(rgbHash);

        public override bool TryCreateSignature(ReadOnlySpan<byte> hash, Span<byte> destination, out int bytesWritten)
        {
            byte[] sig = _inner.CreateSignature(hash.ToArray());
            if (sig.Length > destination.Length)
            {
                bytesWritten = 0;
                return false;
            }
            sig.CopyTo(destination);
            bytesWritten = sig.Length;
            return true;
        }

        public override bool VerifySignature(byte[] rgbHash, byte[] rgbSignature)
            => _inner.VerifySignature(rgbHash, rgbSignature);

        public byte[] SignHash(byte[] rgbHash, string? str)
        {
            ArgumentNullException.ThrowIfNull(rgbHash);
            _ = str;
            return CreateSignature(rgbHash);
        }

        public bool VerifyHash(byte[] rgbHash, string? str, byte[] rgbSignature)
        {
            ArgumentNullException.ThrowIfNull(rgbHash);
            ArgumentNullException.ThrowIfNull(rgbSignature);
            _ = str;
            return VerifySignature(rgbHash, rgbSignature);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    public abstract class AsymmetricSignatureFormatter
    {
        public abstract void SetKey(AsymmetricAlgorithm key);

        public abstract void SetHashAlgorithm(string strName);

        public virtual byte[] CreateSignature(HashAlgorithm hash)
        {
            ArgumentNullException.ThrowIfNull(hash);
            byte[]? hashValue = hash.Hash;
            if (hashValue is null)
            {
                throw new CryptographicException("Hash algorithm has not computed a hash value.");
            }

            return CreateSignature(hashValue);
        }

        public abstract byte[] CreateSignature(byte[] rgbHash);
    }

    public abstract class AsymmetricSignatureDeformatter
    {
        public abstract void SetKey(AsymmetricAlgorithm key);

        public abstract void SetHashAlgorithm(string strName);

        public virtual bool VerifySignature(HashAlgorithm hash, byte[] rgbSignature)
        {
            ArgumentNullException.ThrowIfNull(hash);
            ArgumentNullException.ThrowIfNull(rgbSignature);

            byte[]? hashValue = hash.Hash;
            if (hashValue is null)
            {
                throw new CryptographicException("Hash algorithm has not computed a hash value.");
            }

            return VerifySignature(hashValue, rgbSignature);
        }

        public abstract bool VerifySignature(byte[] rgbHash, byte[] rgbSignature);
    }

    public abstract class AsymmetricKeyExchangeFormatter
    {
        public abstract string? Parameters { get; }

        public abstract void SetKey(AsymmetricAlgorithm key);

        public abstract byte[] CreateKeyExchange(byte[] data);

        public abstract byte[] CreateKeyExchange(byte[] data, Type symAlgType);
    }

    public abstract class AsymmetricKeyExchangeDeformatter
    {
        public abstract string? Parameters { get; set; }

        public abstract void SetKey(AsymmetricAlgorithm key);

        public abstract byte[] DecryptKeyExchange(byte[] rgb);
    }

    public sealed class RSAPKCS1SignatureFormatter : AsymmetricSignatureFormatter
    {
        private RSA? _rsaKey;
        private string? _hashAlgorithm;

        public RSAPKCS1SignatureFormatter()
        {
        }

        public RSAPKCS1SignatureFormatter(AsymmetricAlgorithm key)
        {
            SetKey(key);
        }

        public override void SetKey(AsymmetricAlgorithm key)
        {
            ArgumentNullException.ThrowIfNull(key);
            _rsaKey = key as RSA ?? throw new ArgumentException("Key must be an RSA instance.", nameof(key));
        }

        public override void SetHashAlgorithm(string strName)
        {
            ArgumentException.ThrowIfNullOrEmpty(strName);
            _hashAlgorithm = strName;
        }

        public override byte[] CreateSignature(byte[] rgbHash)
        {
            ArgumentNullException.ThrowIfNull(rgbHash);
            if (_rsaKey is null)
            {
                throw new CryptographicUnexpectedOperationException("RSA key is not set.");
            }

            if (string.IsNullOrEmpty(_hashAlgorithm))
            {
                throw new CryptographicUnexpectedOperationException("Hash algorithm is not set.");
            }

            return _rsaKey.SignHash(rgbHash, new HashAlgorithmName(_hashAlgorithm), RSASignaturePadding.Pkcs1);
        }
    }

    public sealed class RSAPKCS1SignatureDeformatter : AsymmetricSignatureDeformatter
    {
        private RSA? _rsaKey;
        private string? _hashAlgorithm;

        public RSAPKCS1SignatureDeformatter()
        {
        }

        public RSAPKCS1SignatureDeformatter(AsymmetricAlgorithm key)
        {
            SetKey(key);
        }

        public override void SetKey(AsymmetricAlgorithm key)
        {
            ArgumentNullException.ThrowIfNull(key);
            _rsaKey = key as RSA ?? throw new ArgumentException("Key must be an RSA instance.", nameof(key));
        }

        public override void SetHashAlgorithm(string strName)
        {
            ArgumentException.ThrowIfNullOrEmpty(strName);
            _hashAlgorithm = strName;
        }

        public override bool VerifySignature(byte[] rgbHash, byte[] rgbSignature)
        {
            ArgumentNullException.ThrowIfNull(rgbHash);
            ArgumentNullException.ThrowIfNull(rgbSignature);
            if (_rsaKey is null)
            {
                throw new CryptographicUnexpectedOperationException("RSA key is not set.");
            }

            if (string.IsNullOrEmpty(_hashAlgorithm))
            {
                throw new CryptographicUnexpectedOperationException("Hash algorithm is not set.");
            }

            return _rsaKey.VerifyHash(rgbHash, rgbSignature, new HashAlgorithmName(_hashAlgorithm), RSASignaturePadding.Pkcs1);
        }
    }

    public sealed partial class RSAOAEPKeyExchangeFormatter : AsymmetricKeyExchangeFormatter
    {
        private RSA? _rsaKey;
        private byte[]? _parameter;

        public RSAOAEPKeyExchangeFormatter()
        {
        }

        public RSAOAEPKeyExchangeFormatter(AsymmetricAlgorithm key)
        {
            SetKey(key);
        }

        public byte[]? Parameter
        {
            get => _parameter is null ? null : (byte[])_parameter.Clone();
            set => _parameter = value is null ? null : (byte[])value.Clone();
        }

        public override string? Parameters => null;

        public override void SetKey(AsymmetricAlgorithm key)
        {
            ArgumentNullException.ThrowIfNull(key);
            _rsaKey = key as RSA ?? throw new ArgumentException("Key must be an RSA instance.", nameof(key));
        }

        public override byte[] CreateKeyExchange(byte[] data)
        {
            ArgumentNullException.ThrowIfNull(data);
            if (_rsaKey is null)
            {
                throw new CryptographicUnexpectedOperationException("RSA key is not set.");
            }

            return _rsaKey.Encrypt(data, RSAEncryptionPadding.OaepSHA1);
        }

        public override byte[] CreateKeyExchange(byte[] data, Type symAlgType)
        {
            _ = symAlgType;
            return CreateKeyExchange(data);
        }
    }

    public sealed class RSAOAEPKeyExchangeDeformatter : AsymmetricKeyExchangeDeformatter
    {
        private RSA? _rsaKey;

        public RSAOAEPKeyExchangeDeformatter()
        {
        }

        public RSAOAEPKeyExchangeDeformatter(AsymmetricAlgorithm key)
        {
            SetKey(key);
        }

        public override string? Parameters { get; set; }

        public override void SetKey(AsymmetricAlgorithm key)
        {
            ArgumentNullException.ThrowIfNull(key);
            _rsaKey = key as RSA ?? throw new ArgumentException("Key must be an RSA instance.", nameof(key));
        }

        public override byte[] DecryptKeyExchange(byte[] rgb)
        {
            ArgumentNullException.ThrowIfNull(rgb);
            if (_rsaKey is null)
            {
                throw new CryptographicUnexpectedOperationException("RSA key is not set.");
            }

            return _rsaKey.Decrypt(rgb, RSAEncryptionPadding.OaepSHA1);
        }
    }

    public sealed class RSAPKCS1KeyExchangeFormatter : AsymmetricKeyExchangeFormatter
    {
        private RSA? _rsaKey;

        public RSAPKCS1KeyExchangeFormatter()
        {
        }

        public RSAPKCS1KeyExchangeFormatter(AsymmetricAlgorithm key)
        {
            SetKey(key);
        }

        public RandomNumberGenerator? Rng { get; set; }

        public override string? Parameters => null;

        public override void SetKey(AsymmetricAlgorithm key)
        {
            ArgumentNullException.ThrowIfNull(key);
            _rsaKey = key as RSA ?? throw new ArgumentException("Key must be an RSA instance.", nameof(key));
        }

        public override byte[] CreateKeyExchange(byte[] data)
        {
            ArgumentNullException.ThrowIfNull(data);
            if (_rsaKey is null)
            {
                throw new CryptographicUnexpectedOperationException("RSA key is not set.");
            }

            return _rsaKey.Encrypt(data, RSAEncryptionPadding.Pkcs1);
        }

        public override byte[] CreateKeyExchange(byte[] data, Type symAlgType)
        {
            _ = symAlgType;
            return CreateKeyExchange(data);
        }
    }

    public sealed partial class RSAPKCS1KeyExchangeDeformatter : AsymmetricKeyExchangeDeformatter
    {
        private RSA? _rsaKey;

        public RSAPKCS1KeyExchangeDeformatter()
        {
        }

        public RSAPKCS1KeyExchangeDeformatter(AsymmetricAlgorithm key)
        {
            SetKey(key);
        }

        public override string? Parameters { get; set; }

        public override void SetKey(AsymmetricAlgorithm key)
        {
            ArgumentNullException.ThrowIfNull(key);
            _rsaKey = key as RSA ?? throw new ArgumentException("Key must be an RSA instance.", nameof(key));
        }

        public override byte[] DecryptKeyExchange(byte[] rgb)
        {
            ArgumentNullException.ThrowIfNull(rgb);
            if (_rsaKey is null)
            {
                throw new CryptographicUnexpectedOperationException("RSA key is not set.");
            }

            return _rsaKey.Decrypt(rgb, RSAEncryptionPadding.Pkcs1);
        }
    }

    public sealed class DSASignatureFormatter : AsymmetricSignatureFormatter
    {
        private DSA? _dsaKey;

        public DSASignatureFormatter()
        {
        }

        public DSASignatureFormatter(AsymmetricAlgorithm key)
        {
            SetKey(key);
        }

        public override void SetKey(AsymmetricAlgorithm key)
        {
            ArgumentNullException.ThrowIfNull(key);
            _dsaKey = key as DSA ?? throw new ArgumentException("Key must be a DSA instance.", nameof(key));
        }

        public override void SetHashAlgorithm(string strName)
        {
            ArgumentException.ThrowIfNullOrEmpty(strName);
            if (!string.Equals(strName, "SHA1", StringComparison.OrdinalIgnoreCase))
            {
                throw new CryptographicUnexpectedOperationException($"DSA formatter only supports SHA1, got '{strName}'.");
            }
        }

        public override byte[] CreateSignature(byte[] rgbHash)
        {
            ArgumentNullException.ThrowIfNull(rgbHash);
            if (_dsaKey is null)
            {
                throw new CryptographicUnexpectedOperationException("DSA key is not set.");
            }

            return _dsaKey.CreateSignature(rgbHash);
        }
    }

    public sealed class DSASignatureDeformatter : AsymmetricSignatureDeformatter
    {
        private DSA? _dsaKey;

        public DSASignatureDeformatter()
        {
        }

        public DSASignatureDeformatter(AsymmetricAlgorithm key)
        {
            SetKey(key);
        }

        public override void SetKey(AsymmetricAlgorithm key)
        {
            ArgumentNullException.ThrowIfNull(key);
            _dsaKey = key as DSA ?? throw new ArgumentException("Key must be a DSA instance.", nameof(key));
        }

        public override void SetHashAlgorithm(string strName)
        {
            ArgumentException.ThrowIfNullOrEmpty(strName);
            if (!string.Equals(strName, "SHA1", StringComparison.OrdinalIgnoreCase))
            {
                throw new CryptographicUnexpectedOperationException($"DSA deformatter only supports SHA1, got '{strName}'.");
            }
        }

        public override bool VerifySignature(byte[] rgbHash, byte[] rgbSignature)
        {
            ArgumentNullException.ThrowIfNull(rgbHash);
            ArgumentNullException.ThrowIfNull(rgbSignature);
            if (_dsaKey is null)
            {
                throw new CryptographicUnexpectedOperationException("DSA key is not set.");
            }

            return _dsaKey.VerifySignature(rgbHash, rgbSignature);
        }
    }
}
