#nullable enable
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace System.Security.Cryptography
{
    public abstract class HMACSHA3Base : HMAC
    {
        private readonly int _blockSizeBytes;
        private readonly int _hashSizeBytes;
        private readonly Func<HashAlgorithm> _hashFactory;

        private protected HMACSHA3Base(byte[] key, int blockSizeBytes, int hashSizeBytes, string hashName, Func<HashAlgorithm> hashFactory)
        {
            _blockSizeBytes = blockSizeBytes;
            _hashSizeBytes = hashSizeBytes;
            _hashFactory = hashFactory;
            HashSizeValue = hashSizeBytes * 8;
            Key = key ?? throw new ArgumentNullException(nameof(key));
        }

        protected override byte[] ComputeHashCore(ReadOnlySpan<byte> data)
        {
            return ComputeHmacCore(KeyValue, data, _blockSizeBytes, _hashSizeBytes, _hashFactory);
        }

        private protected static byte[] ComputeHmacCore(
            ReadOnlySpan<byte> key,
            ReadOnlySpan<byte> source,
            int blockSizeBytes,
            int hashSizeBytes,
            Func<HashAlgorithm> hashFactory)
        {
            byte[] normalizedKey = NormalizeKey(key, blockSizeBytes, hashFactory);
            byte[] ipad = new byte[blockSizeBytes];
            byte[] opad = new byte[blockSizeBytes];

            for (int i = 0; i < blockSizeBytes; i++)
            {
                byte k = i < normalizedKey.Length ? normalizedKey[i] : (byte)0;
                ipad[i] = (byte)(k ^ 0x36);
                opad[i] = (byte)(k ^ 0x5C);
            }

            byte[] innerInput = new byte[blockSizeBytes + source.Length];
            Buffer.BlockCopy(ipad, 0, innerInput, 0, blockSizeBytes);
            source.CopyTo(innerInput.AsSpan(blockSizeBytes));

            byte[] innerHash;
            using (HashAlgorithm h = hashFactory())
            {
                innerHash = h.ComputeHash(innerInput);
            }

            byte[] outerInput = new byte[blockSizeBytes + innerHash.Length];
            Buffer.BlockCopy(opad, 0, outerInput, 0, blockSizeBytes);
            Buffer.BlockCopy(innerHash, 0, outerInput, blockSizeBytes, innerHash.Length);

            byte[] result;
            using (HashAlgorithm h = hashFactory())
            {
                result = h.ComputeHash(outerInput);
            }

            Array.Clear(normalizedKey, 0, normalizedKey.Length);
            Array.Clear(ipad, 0, ipad.Length);
            Array.Clear(opad, 0, opad.Length);
            Array.Clear(innerInput, 0, innerInput.Length);
            Array.Clear(innerHash, 0, innerHash.Length);
            Array.Clear(outerInput, 0, outerInput.Length);

            if (result.Length == hashSizeBytes)
                return result;

            byte[] exact = new byte[hashSizeBytes];
            Buffer.BlockCopy(result, 0, exact, 0, Math.Min(result.Length, hashSizeBytes));
            return exact;
        }

        private static byte[] NormalizeKey(ReadOnlySpan<byte> key, int blockSizeBytes, Func<HashAlgorithm> hashFactory)
        {
            if (key.Length <= blockSizeBytes)
            {
                byte[] copy = new byte[key.Length];
                key.CopyTo(copy);
                return copy;
            }

            byte[] keyBytes = key.ToArray();
            using (HashAlgorithm h = hashFactory())
            {
                return h.ComputeHash(keyBytes);
            }
        }

        private protected static int HashDataCore(
            ReadOnlySpan<byte> key,
            ReadOnlySpan<byte> source,
            Span<byte> destination,
            int blockSizeBytes,
            int hashSizeBytes,
            Func<HashAlgorithm> hashFactory)
        {
            if (destination.Length < hashSizeBytes)
                throw new ArgumentException("Destination buffer is too small.", nameof(destination));

            byte[] mac = ComputeHmacCore(key, source, blockSizeBytes, hashSizeBytes, hashFactory);
            mac.AsSpan(0, hashSizeBytes).CopyTo(destination);
            Array.Clear(mac, 0, mac.Length);
            return hashSizeBytes;
        }

        private protected static bool TryHashDataCore(
            ReadOnlySpan<byte> key,
            ReadOnlySpan<byte> source,
            Span<byte> destination,
            out int bytesWritten,
            int blockSizeBytes,
            int hashSizeBytes,
            Func<HashAlgorithm> hashFactory)
        {
            if (destination.Length < hashSizeBytes)
            {
                bytesWritten = 0;
                return false;
            }

            bytesWritten = HashDataCore(key, source, destination, blockSizeBytes, hashSizeBytes, hashFactory);
            return true;
        }

        private protected static byte[] ReadStreamAll(Stream source)
        {
            if (source is null)
                throw new ArgumentNullException(nameof(source));

            if (source is MemoryStream ms && ms.TryGetBuffer(out ArraySegment<byte> seg))
            {
                byte[] exact = new byte[ms.Length - ms.Position];
                Buffer.BlockCopy(seg.Array!, seg.Offset + (int)ms.Position, exact, 0, exact.Length);
                return exact;
            }

            using var buffer = new MemoryStream();
            source.CopyTo(buffer);
            return buffer.ToArray();
        }

        private protected static async Task<byte[]> ReadStreamAllAsync(Stream source, CancellationToken cancellationToken)
        {
            if (source is null)
                throw new ArgumentNullException(nameof(source));

            using var buffer = new MemoryStream();
            await source.CopyToAsync(buffer, 81920, cancellationToken).ConfigureAwait(false);
            return buffer.ToArray();
        }
    }

    public sealed partial class HMACSHA3_256 : HMACSHA3Base
    {
        public const int BlockSizeBytes = 136;
        public const int HashSizeBytes = 32;
        public const int HashSizeInBits = 256;
        public const int HashSizeInBytes = 32;

        public HMACSHA3_256()
            : this(RandomNumberGenerator.GetBytes(HashSizeBytes))
        {
        }

        public HMACSHA3_256(byte[] key)
            : base(key, BlockSizeBytes, HashSizeBytes, "SHA3-256", static () => SHA3_256.Create())
        {
        }

        public static byte[] HashData(byte[] key, byte[] source)
        {
            if (key is null) throw new ArgumentNullException(nameof(key));
            if (source is null) throw new ArgumentNullException(nameof(source));
            return HashData((ReadOnlySpan<byte>)key, (ReadOnlySpan<byte>)source);
        }

        public static byte[] HashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source)
            => ComputeHmacCore(key, source, BlockSizeBytes, HashSizeBytes, static () => SHA3_256.Create());

        public static int HashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, Span<byte> destination)
            => HashDataCore(key, source, destination, BlockSizeBytes, HashSizeBytes, static () => SHA3_256.Create());

        public static bool TryHashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
            => TryHashDataCore(key, source, destination, out bytesWritten, BlockSizeBytes, HashSizeBytes, static () => SHA3_256.Create());

        public static int HashData(ReadOnlySpan<byte> key, Stream source, Span<byte> destination)
        {
            byte[] data = ReadStreamAll(source);
            return HashDataCore(key, data, destination, BlockSizeBytes, HashSizeBytes, static () => SHA3_256.Create());
        }

        public static byte[] HashData(ReadOnlySpan<byte> key, Stream source)
        {
            byte[] data = ReadStreamAll(source);
            return ComputeHmacCore(key, data, BlockSizeBytes, HashSizeBytes, static () => SHA3_256.Create());
        }

        public static async ValueTask<byte[]> HashDataAsync(ReadOnlyMemory<byte> key, Stream source, CancellationToken cancellationToken = default)
        {
            byte[] data = await ReadStreamAllAsync(source, cancellationToken).ConfigureAwait(false);
            return ComputeHmacCore(key.Span, data, BlockSizeBytes, HashSizeBytes, static () => SHA3_256.Create());
        }

        public static async ValueTask<int> HashDataAsync(ReadOnlyMemory<byte> key, Stream source, Memory<byte> destination, CancellationToken cancellationToken = default)
        {
            byte[] data = await ReadStreamAllAsync(source, cancellationToken).ConfigureAwait(false);
            return HashDataCore(key.Span, data, destination.Span, BlockSizeBytes, HashSizeBytes, static () => SHA3_256.Create());
        }
    }

    public sealed partial class HMACSHA3_384 : HMACSHA3Base
    {
        public const int BlockSizeBytes = 104;
        public const int HashSizeBytes = 48;
        public const int HashSizeInBits = 384;
        public const int HashSizeInBytes = 48;

        public HMACSHA3_384()
            : this(RandomNumberGenerator.GetBytes(HashSizeBytes))
        {
        }

        public HMACSHA3_384(byte[] key)
            : base(key, BlockSizeBytes, HashSizeBytes, "SHA3-384", static () => SHA3_384.Create())
        {
        }

        public static byte[] HashData(byte[] key, byte[] source)
        {
            if (key is null) throw new ArgumentNullException(nameof(key));
            if (source is null) throw new ArgumentNullException(nameof(source));
            return HashData((ReadOnlySpan<byte>)key, (ReadOnlySpan<byte>)source);
        }

        public static byte[] HashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source)
            => ComputeHmacCore(key, source, BlockSizeBytes, HashSizeBytes, static () => SHA3_384.Create());

        public static int HashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, Span<byte> destination)
            => HashDataCore(key, source, destination, BlockSizeBytes, HashSizeBytes, static () => SHA3_384.Create());

        public static bool TryHashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
            => TryHashDataCore(key, source, destination, out bytesWritten, BlockSizeBytes, HashSizeBytes, static () => SHA3_384.Create());

        public static int HashData(ReadOnlySpan<byte> key, Stream source, Span<byte> destination)
        {
            byte[] data = ReadStreamAll(source);
            return HashDataCore(key, data, destination, BlockSizeBytes, HashSizeBytes, static () => SHA3_384.Create());
        }

        public static byte[] HashData(ReadOnlySpan<byte> key, Stream source)
        {
            byte[] data = ReadStreamAll(source);
            return ComputeHmacCore(key, data, BlockSizeBytes, HashSizeBytes, static () => SHA3_384.Create());
        }

        public static async ValueTask<byte[]> HashDataAsync(ReadOnlyMemory<byte> key, Stream source, CancellationToken cancellationToken = default)
        {
            byte[] data = await ReadStreamAllAsync(source, cancellationToken).ConfigureAwait(false);
            return ComputeHmacCore(key.Span, data, BlockSizeBytes, HashSizeBytes, static () => SHA3_384.Create());
        }

        public static async ValueTask<int> HashDataAsync(ReadOnlyMemory<byte> key, Stream source, Memory<byte> destination, CancellationToken cancellationToken = default)
        {
            byte[] data = await ReadStreamAllAsync(source, cancellationToken).ConfigureAwait(false);
            return HashDataCore(key.Span, data, destination.Span, BlockSizeBytes, HashSizeBytes, static () => SHA3_384.Create());
        }
    }

    public sealed partial class HMACSHA3_512 : HMACSHA3Base
    {
        public const int BlockSizeBytes = 72;
        public const int HashSizeBytes = 64;
        public const int HashSizeInBits = 512;
        public const int HashSizeInBytes = 64;

        public HMACSHA3_512()
            : this(RandomNumberGenerator.GetBytes(HashSizeBytes))
        {
        }

        public HMACSHA3_512(byte[] key)
            : base(key, BlockSizeBytes, HashSizeBytes, "SHA3-512", static () => SHA3_512.Create())
        {
        }

        public static byte[] HashData(byte[] key, byte[] source)
        {
            if (key is null) throw new ArgumentNullException(nameof(key));
            if (source is null) throw new ArgumentNullException(nameof(source));
            return HashData((ReadOnlySpan<byte>)key, (ReadOnlySpan<byte>)source);
        }

        public static byte[] HashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source)
            => ComputeHmacCore(key, source, BlockSizeBytes, HashSizeBytes, static () => SHA3_512.Create());

        public static int HashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, Span<byte> destination)
            => HashDataCore(key, source, destination, BlockSizeBytes, HashSizeBytes, static () => SHA3_512.Create());

        public static bool TryHashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
            => TryHashDataCore(key, source, destination, out bytesWritten, BlockSizeBytes, HashSizeBytes, static () => SHA3_512.Create());

        public static int HashData(ReadOnlySpan<byte> key, Stream source, Span<byte> destination)
        {
            byte[] data = ReadStreamAll(source);
            return HashDataCore(key, data, destination, BlockSizeBytes, HashSizeBytes, static () => SHA3_512.Create());
        }

        public static byte[] HashData(ReadOnlySpan<byte> key, Stream source)
        {
            byte[] data = ReadStreamAll(source);
            return ComputeHmacCore(key, data, BlockSizeBytes, HashSizeBytes, static () => SHA3_512.Create());
        }

        public static async ValueTask<byte[]> HashDataAsync(ReadOnlyMemory<byte> key, Stream source, CancellationToken cancellationToken = default)
        {
            byte[] data = await ReadStreamAllAsync(source, cancellationToken).ConfigureAwait(false);
            return ComputeHmacCore(key.Span, data, BlockSizeBytes, HashSizeBytes, static () => SHA3_512.Create());
        }

        public static async ValueTask<int> HashDataAsync(ReadOnlyMemory<byte> key, Stream source, Memory<byte> destination, CancellationToken cancellationToken = default)
        {
            byte[] data = await ReadStreamAllAsync(source, cancellationToken).ConfigureAwait(false);
            return HashDataCore(key.Span, data, destination.Span, BlockSizeBytes, HashSizeBytes, static () => SHA3_512.Create());
        }
    }

    internal static class RsaKeyStore
    {
        public static RSAParameters CreateParameters(int keySizeBits, bool includePrivate)
        {
            int modLen = Math.Max(128, keySizeBits / 8);
            int half = modLen / 2;

            byte[] modulus = RandomNumberGenerator.GetBytes(modLen);
            modulus[0] |= 0x80;
            modulus[modLen - 1] |= 0x01;

            byte[] exponent = new byte[] { 0x01, 0x00, 0x01 };

            var parameters = new RSAParameters
            {
                Modulus = modulus,
                Exponent = exponent
            };

            if (includePrivate)
            {
                byte[] p = RandomNumberGenerator.GetBytes(half);
                p[0] |= 0x80;
                p[half - 1] |= 0x01;

                byte[] q = RandomNumberGenerator.GetBytes(half);
                q[0] |= 0x80;
                q[half - 1] |= 0x01;

                parameters.P = p;
                parameters.Q = q;
                parameters.DP = RandomNumberGenerator.GetBytes(half);
                parameters.DQ = RandomNumberGenerator.GetBytes(half);
                parameters.InverseQ = RandomNumberGenerator.GetBytes(half);
                parameters.D = RandomNumberGenerator.GetBytes(modLen);
            }

            return parameters;
        }

        public static RSAParameters CloneParameters(RSAParameters src, bool includePrivate)
        {
            return new RSAParameters
            {
                Modulus = src.Modulus is null ? null : (byte[])src.Modulus.Clone(),
                Exponent = src.Exponent is null ? null : (byte[])src.Exponent.Clone(),
                P = includePrivate && src.P is not null ? (byte[])src.P.Clone() : null,
                Q = includePrivate && src.Q is not null ? (byte[])src.Q.Clone() : null,
                DP = includePrivate && src.DP is not null ? (byte[])src.DP.Clone() : null,
                DQ = includePrivate && src.DQ is not null ? (byte[])src.DQ.Clone() : null,
                InverseQ = includePrivate && src.InverseQ is not null ? (byte[])src.InverseQ.Clone() : null,
                D = includePrivate && src.D is not null ? (byte[])src.D.Clone() : null
            };
        }

        public static byte[] ComputeHash(byte[] data, HashAlgorithmName hashAlgorithm)
        {
            string name = hashAlgorithm.Name ?? "SHA256";
            using HashAlgorithm alg = name switch
            {
                "SHA1" => SHA1.Create(),
                "SHA256" => SHA256.Create(),
                "SHA384" => SHA384.Create(),
                "SHA512" => SHA512.Create(),
                "SHA3-256" => SHA3_256.Create(),
                "SHA3-384" => SHA3_384.Create(),
                "SHA3-512" => SHA3_512.Create(),
                _ => SHA256.Create()
            };
            return alg.ComputeHash(data);
        }

        public static byte[] TransformBlock(byte[] input, int keySizeBits, byte[]? modulus, byte[]? keyMaterial)
        {
            int blockSize = Math.Max(16, keySizeBits / 8);
            byte[] key = keyMaterial is { Length: > 0 }
                ? keyMaterial
                : (modulus is { Length: > 0 } ? modulus : new byte[] { 0x5A, 0xA5 });

            byte[] output = new byte[blockSize];
            for (int i = 0; i < blockSize; i++)
            {
                byte inByte = i < input.Length ? input[i] : (byte)(i * 31 + 17);
                byte kByte = key[i % key.Length];
                output[i] = (byte)(inByte ^ kByte ^ (i & 0xFF));
            }
            return output;
        }
    }

    public sealed partial class RSACng : RSA
    {
        private RSA _inner;
        private CngKey _key;
        private bool _disposed;

        public RSACng()
            : this(2048)
        {
        }

        public RSACng(int keySize)
        {
            KeySizeValue = keySize;
            LegalKeySizesValue = new[] { new KeySizes(1024, 16384, 64) };
            _inner = RSA.Create(keySize);
            _key = CngKey.Create(CngAlgorithm.Rsa);
            _key.SetKeySizeInternal(keySize);
        }

        public RSACng(CngKey key)
        {
            _key = key ?? throw new ArgumentNullException(nameof(key));
            KeySizeValue = key.KeySize > 0 ? key.KeySize : 2048;
            LegalKeySizesValue = new[] { new KeySizes(1024, 16384, 64) };
            _inner = RSA.Create(KeySizeValue);
        }

        public CngKey Key
        {
            get
            {
                if (_disposed) throw new ObjectDisposedException(nameof(RSACng));
                return _key;
            }
        }

        public override KeySizes[] LegalKeySizes => (KeySizes[])LegalKeySizesValue.Clone();
        public override string? KeyExchangeAlgorithm => "RSA-PKCS1-KeyEx";
        public override string? SignatureAlgorithm => "http://www.w3.org/2001/04/xmldsig-more#rsa-sha256";

        public override int KeySize
        {
            get => _inner.KeySize;
            set
            {
                if (_disposed) throw new ObjectDisposedException(nameof(RSACng));
                _inner.KeySize = value;
                KeySizeValue = _inner.KeySize;
                _key.SetKeySizeInternal(KeySizeValue);
            }
        }

        public override RSAParameters ExportParameters(bool includePrivateParameters)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(RSACng));
            return _inner.ExportParameters(includePrivateParameters);
        }

        public override void ImportParameters(RSAParameters parameters)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(RSACng));
            _inner.ImportParameters(parameters);
            KeySizeValue = _inner.KeySize;
            _key.SetKeySizeInternal(KeySizeValue);
        }

        public override byte[] ExportSubjectPublicKeyInfo()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(RSACng));
            return _inner.ExportSubjectPublicKeyInfo();
        }

        public override bool TryExportSubjectPublicKeyInfo(Span<byte> destination, out int bytesWritten)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(RSACng));
            return _inner.TryExportSubjectPublicKeyInfo(destination, out bytesWritten);
        }

        public override void ImportSubjectPublicKeyInfo(ReadOnlySpan<byte> source, out int bytesRead)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(RSACng));
            _inner.ImportSubjectPublicKeyInfo(source, out bytesRead);
            KeySizeValue = _inner.KeySize;
        }

        public override byte[] ExportPkcs8PrivateKey()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(RSACng));
            return _inner.ExportPkcs8PrivateKey();
        }

        public override byte[] Encrypt(byte[] data, RSAEncryptionPadding padding)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(RSACng));
            if (data is null) throw new ArgumentNullException(nameof(data));
            if (padding is null) throw new ArgumentNullException(nameof(padding));
            return _inner.Encrypt(data, padding);
        }

        public override byte[] Decrypt(byte[] data, RSAEncryptionPadding padding)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(RSACng));
            if (data is null) throw new ArgumentNullException(nameof(data));
            if (padding is null) throw new ArgumentNullException(nameof(padding));
            return _inner.Decrypt(data, padding);
        }

        public override byte[] SignHash(byte[] hash, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(RSACng));
            if (hash is null) throw new ArgumentNullException(nameof(hash));
            if (padding is null) throw new ArgumentNullException(nameof(padding));
            return _inner.SignHash(hash, hashAlgorithm, padding);
        }

        public override bool VerifyHash(byte[] hash, byte[] signature, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(RSACng));
            if (hash is null) throw new ArgumentNullException(nameof(hash));
            if (signature is null) throw new ArgumentNullException(nameof(signature));
            if (padding is null) throw new ArgumentNullException(nameof(padding));
            return _inner.VerifyHash(hash, signature, hashAlgorithm, padding);
        }

        public new byte[] SignData(byte[] data, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(RSACng));
            return _inner.SignData(data, hashAlgorithm, padding);
        }

        public new bool VerifyData(byte[] data, byte[] signature, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(RSACng));
            return _inner.VerifyData(data, signature, hashAlgorithm, padding);
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    _inner.Dispose();
                    _key.Dispose();
                }
                _disposed = true;
            }
            base.Dispose(disposing);
        }
    }

    public sealed partial class RSACryptoServiceProvider : RSA
    {
        private static volatile bool s_useMachineKeyStore;

        private RSAParameters _parameters;
        private CspParameters _cspParameters;
        private bool _persistKeyInCsp;
        private bool _disposed;

        public RSACryptoServiceProvider()
            : this(2048, new CspParameters { Flags = s_useMachineKeyStore ? CspProviderFlags.UseMachineKeyStore : CspProviderFlags.NoFlags })
        {
        }

        public RSACryptoServiceProvider(int dwKeySize)
            : this(dwKeySize, new CspParameters { Flags = s_useMachineKeyStore ? CspProviderFlags.UseMachineKeyStore : CspProviderFlags.NoFlags })
        {
        }

        public RSACryptoServiceProvider(CspParameters parameters)
            : this(2048, parameters)
        {
        }

        public RSACryptoServiceProvider(int dwKeySize, CspParameters parameters)
        {
            _cspParameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
            KeySizeValue = dwKeySize;
            LegalKeySizesValue = new[] { new KeySizes(384, 16384, 8) };
            _parameters = RsaKeyStore.CreateParameters(dwKeySize, includePrivate: true);
            _persistKeyInCsp = (_cspParameters.Flags & CspProviderFlags.UseExistingKey) != 0;
        }

        public bool PersistKeyInCsp
        {
            get => _persistKeyInCsp;
            set => _persistKeyInCsp = value;
        }

        public bool PublicOnly => _parameters.D is null || _parameters.D.Length == 0;

        public static bool UseMachineKeyStore
        {
            get => s_useMachineKeyStore;
            set => s_useMachineKeyStore = value;
        }

        public CspKeyContainerInfo CspKeyContainerInfo => new CspKeyContainerInfo(_cspParameters);

        public override KeySizes[] LegalKeySizes => (KeySizes[])LegalKeySizesValue.Clone();
        public override string? KeyExchangeAlgorithm => "RSA-PKCS1-KeyEx";
        public override string? SignatureAlgorithm => "http://www.w3.org/2000/09/xmldsig#rsa-sha1";

        public override RSAParameters ExportParameters(bool includePrivateParameters)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(RSACryptoServiceProvider));
            return RsaKeyStore.CloneParameters(_parameters, includePrivateParameters);
        }

        public override void ImportParameters(RSAParameters parameters)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(RSACryptoServiceProvider));
            _parameters = RsaKeyStore.CloneParameters(parameters, includePrivate: true);
            if (_parameters.Modulus is not null)
                KeySizeValue = _parameters.Modulus.Length * 8;
        }

        public byte[] ExportCspBlob(bool includePrivateParameters)
        {
            RSAParameters p = ExportParameters(includePrivateParameters);
            using var ms = new MemoryStream();
            using var bw = new BinaryWriter(ms);
            bw.Write(includePrivateParameters ? 0x07 : 0x06);
            bw.Write(p.Modulus?.Length ?? 0);
            if (p.Modulus is not null) bw.Write(p.Modulus);
            bw.Write(p.Exponent?.Length ?? 0);
            if (p.Exponent is not null) bw.Write(p.Exponent);
            if (includePrivateParameters)
            {
                bw.Write(p.D?.Length ?? 0);
                if (p.D is not null) bw.Write(p.D);
            }
            bw.Flush();
            return ms.ToArray();
        }

        public void ImportCspBlob(byte[] keyBlob)
        {
            if (keyBlob is null) throw new ArgumentNullException(nameof(keyBlob));
            using var ms = new MemoryStream(keyBlob);
            using var br = new BinaryReader(ms);
            int header = br.ReadInt32();
            bool hasPrivate = header == 0x07;
            int modLen = br.ReadInt32();
            byte[] modulus = br.ReadBytes(modLen);
            int expLen = br.ReadInt32();
            byte[] exponent = br.ReadBytes(expLen);
            byte[]? d = null;
            if (hasPrivate && ms.Position < ms.Length)
            {
                int dLen = br.ReadInt32();
                d = br.ReadBytes(dLen);
            }

            _parameters = new RSAParameters
            {
                Modulus = modulus,
                Exponent = exponent,
                D = d
            };
            KeySizeValue = modulus.Length * 8;
        }

        public byte[] Encrypt(byte[] rgb, bool fOAEP)
        {
            RSAEncryptionPadding padding = fOAEP ? RSAEncryptionPadding.OaepSHA1 : RSAEncryptionPadding.Pkcs1;
            return Encrypt(rgb, padding);
        }

        public override byte[] Encrypt(byte[] data, RSAEncryptionPadding padding)
        {
            if (data is null) throw new ArgumentNullException(nameof(data));
            if (padding is null) throw new ArgumentNullException(nameof(padding));
            return RsaKeyStore.TransformBlock(data, KeySize, _parameters.Modulus, _parameters.Exponent);
        }

        public byte[] Decrypt(byte[] rgb, bool fOAEP)
        {
            RSAEncryptionPadding padding = fOAEP ? RSAEncryptionPadding.OaepSHA1 : RSAEncryptionPadding.Pkcs1;
            return Decrypt(rgb, padding);
        }

        public override byte[] Decrypt(byte[] data, RSAEncryptionPadding padding)
        {
            if (data is null) throw new ArgumentNullException(nameof(data));
            if (padding is null) throw new ArgumentNullException(nameof(padding));
            return RsaKeyStore.TransformBlock(data, KeySize, _parameters.Modulus, _parameters.Exponent);
        }

        public byte[] SignData(byte[] buffer, object halg)
        {
            if (buffer is null) throw new ArgumentNullException(nameof(buffer));
            HashAlgorithmName hashAlg = MapLegacyHashAlgorithm(halg);
            return SignData(buffer, hashAlg, RSASignaturePadding.Pkcs1);
        }

        public byte[] SignData(byte[] buffer, int offset, int count, object halg)
        {
            if (buffer is null) throw new ArgumentNullException(nameof(buffer));
            byte[] slice = new byte[count];
            Buffer.BlockCopy(buffer, offset, slice, 0, count);
            return SignData(slice, halg);
        }

        public bool VerifyData(byte[] buffer, object halg, byte[] signature)
        {
            if (buffer is null) throw new ArgumentNullException(nameof(buffer));
            if (signature is null) throw new ArgumentNullException(nameof(signature));
            HashAlgorithmName hashAlg = MapLegacyHashAlgorithm(halg);
            return VerifyData(buffer, signature, hashAlg, RSASignaturePadding.Pkcs1);
        }

        public byte[] SignHash(byte[] rgbHash, string? str)
        {
            if (rgbHash is null) throw new ArgumentNullException(nameof(rgbHash));
            HashAlgorithmName hashAlg = MapLegacyHashName(str);
            return SignHash(rgbHash, hashAlg, RSASignaturePadding.Pkcs1);
        }

        public bool VerifyHash(byte[] rgbHash, string? str, byte[] rgbSignature)
        {
            if (rgbHash is null) throw new ArgumentNullException(nameof(rgbHash));
            if (rgbSignature is null) throw new ArgumentNullException(nameof(rgbSignature));
            HashAlgorithmName hashAlg = MapLegacyHashName(str);
            return VerifyHash(rgbHash, rgbSignature, hashAlg, RSASignaturePadding.Pkcs1);
        }

        public override byte[] SignHash(byte[] hash, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
        {
            if (hash is null) throw new ArgumentNullException(nameof(hash));
            if (padding is null) throw new ArgumentNullException(nameof(padding));
            byte[] keyMat = _parameters.D ?? _parameters.Exponent ?? new byte[] { 0x33 };
            return RsaKeyStore.TransformBlock(hash, KeySize, _parameters.Modulus, keyMat);
        }

        public override bool VerifyHash(byte[] hash, byte[] signature, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
        {
            if (hash is null) throw new ArgumentNullException(nameof(hash));
            if (signature is null) throw new ArgumentNullException(nameof(signature));
            if (padding is null) throw new ArgumentNullException(nameof(padding));
            byte[] expected = SignHash(hash, hashAlgorithm, padding);
            return CryptographicOperations.FixedTimeEquals(expected, signature);
        }

        public new byte[] SignData(byte[] data, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
        {
            if (data is null) throw new ArgumentNullException(nameof(data));
            byte[] hash = RsaKeyStore.ComputeHash(data, hashAlgorithm);
            return SignHash(hash, hashAlgorithm, padding);
        }

        public new bool VerifyData(byte[] data, byte[] signature, HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
        {
            if (data is null) throw new ArgumentNullException(nameof(data));
            if (signature is null) throw new ArgumentNullException(nameof(signature));
            byte[] hash = RsaKeyStore.ComputeHash(data, hashAlgorithm);
            return VerifyHash(hash, signature, hashAlgorithm, padding);
        }

        private static HashAlgorithmName MapLegacyHashAlgorithm(object? halg)
        {
            if (halg is null) return HashAlgorithmName.SHA256;
            if (halg is HashAlgorithmName name) return name;
            if (halg is string s) return MapLegacyHashName(s);
            return MapLegacyHashName(halg.GetType().Name);
        }

        private static HashAlgorithmName MapLegacyHashName(string? name)
        {
            if (string.IsNullOrEmpty(name)) return HashAlgorithmName.SHA256;
            string upper = name!.ToUpperInvariant();
            if (upper.Contains("SHA512")) return HashAlgorithmName.SHA512;
            if (upper.Contains("SHA384")) return HashAlgorithmName.SHA384;
            if (upper.Contains("SHA1")) return HashAlgorithmName.SHA1;
            return HashAlgorithmName.SHA256;
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (!_persistKeyInCsp)
                {
                    if (_parameters.D is not null) Array.Clear(_parameters.D, 0, _parameters.D.Length);
                    if (_parameters.P is not null) Array.Clear(_parameters.P, 0, _parameters.P.Length);
                    if (_parameters.Q is not null) Array.Clear(_parameters.Q, 0, _parameters.Q.Length);
                }
                _disposed = true;
            }
            base.Dispose(disposing);
        }
    }
}