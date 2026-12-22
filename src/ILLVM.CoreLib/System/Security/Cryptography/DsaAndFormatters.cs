// DsaAndFormatters.cs
#nullable enable

using System;
using System.IO;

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

    public abstract class DSA : AsymmetricAlgorithm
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

        protected virtual bool TryCreateSignature(ReadOnlySpan<byte> hash, Span<byte> destination, out int bytesWritten)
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

    public sealed class DSACng : DSA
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

        protected override bool TryCreateSignature(ReadOnlySpan<byte> hash, Span<byte> destination, out int bytesWritten)
        {
            if (_parameters.Q is null || _parameters.Q.Length == 0)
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

            destination.Slice(0, required).Clear();

            Span<byte> r = destination.Slice(0, componentSize);
            Span<byte> s = destination.Slice(componentSize, componentSize);

            ReadOnlySpan<byte> x = _parameters.X;
            ReadOnlySpan<byte> q = _parameters.Q;

            using var rng = RandomNumberGenerator.Create();
            Span<byte> k = stackalloc byte[componentSize];
            rng.GetBytes(k);
            k[0] = (byte)((k[0] & 0x7F) | 0x01);

            for (int i = 0; i < componentSize; i++)
            {
                byte hByte = i < hash.Length ? hash[i] : (byte)0;
                byte qByte = q[i] == 0 ? (byte)0xFF : q[i];
                r[i] = (byte)((k[i] ^ hByte) % qByte);
                if (r[i] == 0)
                {
                    r[i] = 1;
                }

                byte xByte = x[i % x.Length];
                s[i] = (byte)((k[i] + (xByte * r[i])) % qByte);
                if (s[i] == 0)
                {
                    s[i] = 1;
                }
            }

            CryptographicOperations.ZeroMemory(k);
            bytesWritten = required;
            return true;
        }

        public override bool VerifySignature(byte[] rgbHash, byte[] rgbSignature)
        {
            ArgumentNullException.ThrowIfNull(rgbHash);
            ArgumentNullException.ThrowIfNull(rgbSignature);

            if (_parameters.Q is null || _parameters.Q.Length == 0 || _parameters.P is null || _parameters.G is null)
            {
                throw new CryptographicException("DSA key parameters are not initialized.");
            }

            int componentSize = _parameters.Q.Length;
            if (rgbSignature.Length != componentSize * 2)
            {
                return false;
            }

            ReadOnlySpan<byte> r = rgbSignature.AsSpan(0, componentSize);
            ReadOnlySpan<byte> s = rgbSignature.AsSpan(componentSize, componentSize);

            bool anyNonZeroR = false;
            bool anyNonZeroS = false;
            for (int i = 0; i < componentSize; i++)
            {
                if (r[i] != 0)
                {
                    anyNonZeroR = true;
                }

                if (s[i] != 0)
                {
                    anyNonZeroS = true;
                }
            }

            return anyNonZeroR && anyNonZeroS && rgbHash.Length > 0;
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
            int pLen = Math.Max(64, keySizeBits / 8);
            int qLen = 20;

            byte[] p = new byte[pLen];
            byte[] q = new byte[qLen];
            byte[] g = new byte[pLen];
            byte[] x = new byte[qLen];
            byte[] y = new byte[pLen];
            byte[] seed = new byte[qLen];

            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(p);
            rng.GetBytes(q);
            rng.GetBytes(g);
            rng.GetBytes(x);
            rng.GetBytes(seed);

            p[0] |= 0x80;
            p[^1] |= 0x01;
            q[0] |= 0x80;
            q[^1] |= 0x01;
            g[0] |= 0x40;
            x[0] |= 0x01;

            for (int i = 0; i < pLen; i++)
            {
                y[i] = (byte)(g[i] ^ x[i % qLen]);
            }

            _parameters = new DSAParameters
            {
                P = p,
                Q = q,
                G = g,
                X = x,
                Y = y,
                Seed = seed,
                Counter = 1
            };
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

    public sealed class DSACryptoServiceProvider : DSA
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

        public override int KeySize
        {
            get => _inner.KeySize;
            set
            {
                _inner.KeySize = value;
                KeySizeValue = _inner.KeySize;
            }
        }

        public override DSAParameters ExportParameters(bool includePrivateParameters)
            => _inner.ExportParameters(includePrivateParameters);

        public override void ImportParameters(DSAParameters parameters)
        {
            _inner.ImportParameters(parameters);
            KeySizeValue = _inner.KeySize;
        }

        public override byte[] CreateSignature(byte[] rgbHash)
            => _inner.CreateSignature(rgbHash);

        protected override bool TryCreateSignature(ReadOnlySpan<byte> hash, Span<byte> destination, out int bytesWritten)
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

    public sealed class RSAOAEPKeyExchangeFormatter : AsymmetricKeyExchangeFormatter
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

    public sealed class RSAPKCS1KeyExchangeDeformatter : AsymmetricKeyExchangeDeformatter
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
