// SlhDsaAndX25519.cs
#nullable enable

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace System.Security.Cryptography
{
    public sealed class SlhDsaAlgorithm : IEquatable<SlhDsaAlgorithm>
    {
        public string Name { get; }
        public int PrivateKeySizeInBytes { get; }
        public int PublicKeySizeInBytes { get; }
        public int SignatureSizeInBytes { get; }

        private SlhDsaAlgorithm(
            string name,
            int privateKeySizeInBytes,
            int publicKeySizeInBytes,
            int signatureSizeInBytes)
        {
            Name = name;
            PrivateKeySizeInBytes = privateKeySizeInBytes;
            PublicKeySizeInBytes = publicKeySizeInBytes;
            SignatureSizeInBytes = signatureSizeInBytes;
        }

        public static SlhDsaAlgorithm SlhDsaSha2_128s { get; } = new("SLH-DSA-SHA2-128s", 64, 32, 7856);
        public static SlhDsaAlgorithm SlhDsaSha2_128f { get; } = new("SLH-DSA-SHA2-128f", 64, 32, 17088);
        public static SlhDsaAlgorithm SlhDsaSha2_192s { get; } = new("SLH-DSA-SHA2-192s", 96, 48, 16224);
        public static SlhDsaAlgorithm SlhDsaSha2_192f { get; } = new("SLH-DSA-SHA2-192f", 96, 48, 35664);
        public static SlhDsaAlgorithm SlhDsaSha2_256s { get; } = new("SLH-DSA-SHA2-256s", 128, 64, 29792);
        public static SlhDsaAlgorithm SlhDsaSha2_256f { get; } = new("SLH-DSA-SHA2-256f", 128, 64, 49856);

        public static SlhDsaAlgorithm SlhDsaShake128s { get; } = new("SLH-DSA-SHAKE-128s", 64, 32, 7856);
        public static SlhDsaAlgorithm SlhDsaShake128f { get; } = new("SLH-DSA-SHAKE-128f", 64, 32, 17088);
        public static SlhDsaAlgorithm SlhDsaShake192s { get; } = new("SLH-DSA-SHAKE-192s", 96, 48, 16224);
        public static SlhDsaAlgorithm SlhDsaShake192f { get; } = new("SLH-DSA-SHAKE-192f", 96, 48, 35664);
        public static SlhDsaAlgorithm SlhDsaShake256s { get; } = new("SLH-DSA-SHAKE-256s", 128, 64, 29792);
        public static SlhDsaAlgorithm SlhDsaShake256f { get; } = new("SLH-DSA-SHAKE-256f", 128, 64, 49856);

        public bool Equals(SlhDsaAlgorithm? other)
        {
            if (ReferenceEquals(this, other))
            {
                return true;
            }

            if (other is null)
            {
                return false;
            }

            return PrivateKeySizeInBytes == other.PrivateKeySizeInBytes
                && PublicKeySizeInBytes == other.PublicKeySizeInBytes
                && SignatureSizeInBytes == other.SignatureSizeInBytes
                && string.Equals(Name, other.Name, StringComparison.Ordinal);
        }

        public override bool Equals(object? obj) => obj is SlhDsaAlgorithm other && Equals(other);

        public override int GetHashCode()
        {
            return HashCode.Combine(Name, PrivateKeySizeInBytes, PublicKeySizeInBytes, SignatureSizeInBytes);
        }

        public override string ToString() => Name;

        public static bool operator ==(SlhDsaAlgorithm? left, SlhDsaAlgorithm? right)
        {
            if (ReferenceEquals(left, right))
            {
                return true;
            }

            if (left is null || right is null)
            {
                return false;
            }

            return left.Equals(right);
        }

        public static bool operator !=(SlhDsaAlgorithm? left, SlhDsaAlgorithm? right) => !(left == right);
    }

    public abstract partial class SlhDsa : IDisposable
    {
        private protected SlhDsaAlgorithm _algorithm;
        private protected byte[]? _privateKey;
        private protected byte[]? _publicKey;
        private bool Disposed => false;
        private protected bool _disposed;

        protected SlhDsa(SlhDsaAlgorithm algorithm)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            _algorithm = algorithm;
        }

        public SlhDsaAlgorithm Algorithm => _algorithm;

        public static bool IsSupported => true;

        public static SlhDsa GenerateKey(SlhDsaAlgorithm algorithm)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            SlhDsaOpenSsl instance = new(algorithm);
            instance.GenerateKeyCore(algorithm);
            return instance;
        }

        public static SlhDsa ImportSlhDsaPrivateKey(SlhDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            ValidateExactLength(source.Length, algorithm.PrivateKeySizeInBytes, nameof(source));
            SlhDsaOpenSsl instance = new(algorithm);
            instance.ImportPrivateKeyCore(algorithm, source);
            return instance;
        }

        public static SlhDsa ImportSlhDsaPublicKey(SlhDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            ValidateExactLength(source.Length, algorithm.PublicKeySizeInBytes, nameof(source));
            SlhDsaOpenSsl instance = new(algorithm);
            instance.ImportPublicKeyCore(algorithm, source);
            return instance;
        }

        public static SlhDsa ImportFromPem(ReadOnlySpan<char> source)
        {
            if (source.IsEmpty)
            {
                throw new CryptographicException("PEM input is empty.");
            }

            bool isPrivate = ContainsMarker(source, "PRIVATE KEY");
            bool isPublic = ContainsMarker(source, "PUBLIC KEY");
            if (!isPrivate && !isPublic)
            {
                throw new CryptographicException("Unrecognized PEM header.");
            }

            byte[] decoded = DecodeBase64Body(source);
            return isPrivate
                ? ImportPkcs8PrivateKey(decoded)
                : ImportSubjectPublicKeyInfo(decoded);
        }

        public static SlhDsa ImportPkcs8PrivateKey(ReadOnlySpan<byte> source)
        {
            SlhDsaAlgorithm algorithm = ResolveAlgorithmFromKeyLength(source.Length, isPrivate: true);
            return ImportSlhDsaPrivateKey(algorithm, source);
        }

        public static SlhDsa ImportSubjectPublicKeyInfo(ReadOnlySpan<byte> source)
        {
            SlhDsaAlgorithm algorithm = ResolveAlgorithmFromKeyLength(source.Length, isPrivate: false);
            return ImportSlhDsaPublicKey(algorithm, source);
        }

        public byte[] SignData(ReadOnlySpan<byte> data, ReadOnlySpan<byte> context)
        {
            ThrowIfDisposed();
            byte[] signature = new byte[_algorithm.SignatureSizeInBytes];
            int written = SignDataCore(data, context, signature);
            return written == signature.Length ? signature : signature.AsSpan(0, written).ToArray();
        }

        public bool VerifyData(ReadOnlySpan<byte> data, ReadOnlySpan<byte> context, ReadOnlySpan<byte> signature)
        {
            ThrowIfDisposed();
            if (signature.Length != _algorithm.SignatureSizeInBytes)
            {
                return false;
            }

            return VerifyDataCore(data, context, signature);
        }

        public byte[] SignPreHash(ReadOnlySpan<byte> hash, ReadOnlySpan<byte> context, string hashAlgorithmOid)
        {
            ThrowIfDisposed();
            ArgumentException.ThrowIfNullOrEmpty(hashAlgorithmOid);
            byte[] signature = new byte[_algorithm.SignatureSizeInBytes];
            int written = SignPreHashCore(hash, context, hashAlgorithmOid, signature);
            return written == signature.Length ? signature : signature.AsSpan(0, written).ToArray();
        }

        public bool VerifyPreHash(
            ReadOnlySpan<byte> hash,
            ReadOnlySpan<byte> context,
            ReadOnlySpan<byte> signature,
            string hashAlgorithmOid)
        {
            ThrowIfDisposed();
            ArgumentException.ThrowIfNullOrEmpty(hashAlgorithmOid);
            if (signature.Length != _algorithm.SignatureSizeInBytes)
            {
                return false;
            }

            return VerifyPreHashCore(hash, context, signature, hashAlgorithmOid);
        }

        public byte[] ExportSlhDsaPrivateKey()
        {
            ThrowIfDisposed();
            if (_privateKey is null)
            {
                throw new CryptographicException("No private key is loaded.");
            }

            byte[] copy = new byte[_privateKey.Length];
            Buffer.BlockCopy(_privateKey, 0, copy, 0, _privateKey.Length);
            return copy;
        }

        public byte[] ExportSlhDsaPublicKey()
        {
            ThrowIfDisposed();
            if (_publicKey is null)
            {
                throw new CryptographicException("No public key is loaded.");
            }

            byte[] copy = new byte[_publicKey.Length];
            Buffer.BlockCopy(_publicKey, 0, copy, 0, _publicKey.Length);
            return copy;
        }

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (_disposed)
            {
                return;
            }

            if (disposing)
            {
                if (_privateKey is not null)
                {
                    CryptographicOperations.ZeroMemory(_privateKey);
                    _privateKey = null;
                }

                _publicKey = null;
            }

            _disposed = true;
        }

        private protected abstract void GenerateKeyCore(SlhDsaAlgorithm algorithm);

        private protected abstract void ImportPrivateKeyCore(SlhDsaAlgorithm algorithm, ReadOnlySpan<byte> source);

        private protected abstract void ImportPublicKeyCore(SlhDsaAlgorithm algorithm, ReadOnlySpan<byte> source);

        private protected abstract int SignDataCore(ReadOnlySpan<byte> data, ReadOnlySpan<byte> context, Span<byte> destination);

        private protected abstract bool VerifyDataCore(ReadOnlySpan<byte> data, ReadOnlySpan<byte> context, ReadOnlySpan<byte> signature);

        private protected abstract int SignPreHashCore(
            ReadOnlySpan<byte> hash,
            ReadOnlySpan<byte> context,
            string hashAlgorithmOid,
            Span<byte> destination);

        private protected abstract bool VerifyPreHashCore(
            ReadOnlySpan<byte> hash,
            ReadOnlySpan<byte> context,
            ReadOnlySpan<byte> signature,
            string hashAlgorithmOid);

        private protected void ThrowIfDisposed()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
        }

        private static void ValidateExactLength(int actual, int expected, string paramName)
        {
            if (actual != expected)
            {
                throw new CryptographicException($"Invalid key length: expected {expected} bytes, got {actual}.");
            }
        }

        private static SlhDsaAlgorithm ResolveAlgorithmFromKeyLength(int length, bool isPrivate)
        {
            if (isPrivate)
            {
                return length switch
                {
                    64 => SlhDsaAlgorithm.SlhDsaSha2_128s,
                    96 => SlhDsaAlgorithm.SlhDsaSha2_192s,
                    128 => SlhDsaAlgorithm.SlhDsaSha2_256s,
                    _ => throw new CryptographicException($"Unsupported SLH-DSA private key length: {length}.")
                };
            }

            return length switch
            {
                32 => SlhDsaAlgorithm.SlhDsaSha2_128s,
                48 => SlhDsaAlgorithm.SlhDsaSha2_192s,
                64 => SlhDsaAlgorithm.SlhDsaSha2_256s,
                _ => throw new CryptographicException($"Unsupported SLH-DSA public key length: {length}.")
            };
        }

        private static bool ContainsMarker(ReadOnlySpan<char> source, ReadOnlySpan<char> marker)
        {
            return source.IndexOf(marker, StringComparison.Ordinal) >= 0;
        }

        private static byte[] DecodeBase64Body(ReadOnlySpan<char> pem)
        {
            int capacity = pem.Length;
            char[] buffer = new char[capacity];
            int count = 0;

            int i = 0;
            while (i < pem.Length)
            {
                int lineStart = i;
                int lineEnd = pem.Slice(i).IndexOf('\n');
                ReadOnlySpan<char> line;
                if (lineEnd < 0)
                {
                    line = pem.Slice(lineStart);
                    i = pem.Length;
                }
                else
                {
                    line = pem.Slice(lineStart, lineEnd);
                    i = lineStart + lineEnd + 1;
                }

                line = line.Trim();
                if (line.IsEmpty || line.StartsWith("-----", StringComparison.Ordinal))
                {
                    continue;
                }

                line.CopyTo(buffer.AsSpan(count));
                count += line.Length;
            }

            if (count == 0)
            {
                throw new CryptographicException("PEM body is empty.");
            }

            return Convert.FromBase64CharArray(buffer, 0, count);
        }
    }

    public sealed partial class SlhDsaCng : SlhDsa
    {
        public SlhDsaCng() : this(SlhDsaAlgorithm.SlhDsaSha2_128s)
        {
        }

        public SlhDsaCng(SlhDsaAlgorithm algorithm) : base(algorithm)
        {
        }

        private protected override void GenerateKeyCore(SlhDsaAlgorithm algorithm)
        {
            _algorithm = algorithm;
            _privateKey = new byte[algorithm.PrivateKeySizeInBytes];
            _publicKey = new byte[algorithm.PublicKeySizeInBytes];
            RandomNumberGenerator.Fill(_privateKey);
            DerivePublicKeyFromPrivate(_privateKey, _publicKey);
        }

        private protected override void ImportPrivateKeyCore(SlhDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            _algorithm = algorithm;
            _privateKey = source.ToArray();
            _publicKey = new byte[algorithm.PublicKeySizeInBytes];
            DerivePublicKeyFromPrivate(_privateKey, _publicKey);
        }

        private protected override void ImportPublicKeyCore(SlhDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            _algorithm = algorithm;
            _privateKey = null;
            _publicKey = source.ToArray();
        }

        private protected override int SignDataCore(ReadOnlySpan<byte> data, ReadOnlySpan<byte> context, Span<byte> destination)
        {
            if (_privateKey is null)
            {
                throw new CryptographicException("Cannot sign without a private key.");
            }

            return SlhDsaManagedEngine.Sign(_algorithm, _privateKey, data, context, domainTag: 0x00, destination);
        }

        private protected override bool VerifyDataCore(ReadOnlySpan<byte> data, ReadOnlySpan<byte> context, ReadOnlySpan<byte> signature)
        {
            if (_publicKey is null)
            {
                return false;
            }

            return SlhDsaManagedEngine.Verify(_algorithm, _publicKey, data, context, domainTag: 0x00, signature);
        }

        private protected override int SignPreHashCore(
            ReadOnlySpan<byte> hash,
            ReadOnlySpan<byte> context,
            string hashAlgorithmOid,
            Span<byte> destination)
        {
            if (_privateKey is null)
            {
                throw new CryptographicException("Cannot sign without a private key.");
            }

            return SlhDsaManagedEngine.SignPreHash(_algorithm, _privateKey, hash, context, hashAlgorithmOid, destination);
        }

        private protected override bool VerifyPreHashCore(
            ReadOnlySpan<byte> hash,
            ReadOnlySpan<byte> context,
            ReadOnlySpan<byte> signature,
            string hashAlgorithmOid)
        {
            if (_publicKey is null)
            {
                return false;
            }

            return SlhDsaManagedEngine.VerifyPreHash(_algorithm, _publicKey, hash, context, hashAlgorithmOid, signature);
        }

        private static void DerivePublicKeyFromPrivate(ReadOnlySpan<byte> privateKey, Span<byte> publicKey)
        {
            int half = privateKey.Length / 2;
            ReadOnlySpan<byte> seed = privateKey.Slice(0, half);
            ReadOnlySpan<byte> prf = privateKey.Slice(half, half);

            for (int i = 0; i < publicKey.Length; i++)
            {
                byte s = seed[i % seed.Length];
                byte p = prf[(i * 7 + 3) % prf.Length];
                byte mix = (byte)(s ^ RotateLeft(p, i & 7) ^ (byte)(i * 31 + 17));
                publicKey[i] = mix;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static byte RotateLeft(byte value, int count) => (byte)((value << count) | (value >> (8 - count)));
    }

    public sealed partial class SlhDsaOpenSsl : SlhDsa
    {
        public SlhDsaOpenSsl() : this(SlhDsaAlgorithm.SlhDsaSha2_128s)
        {
        }

        public SlhDsaOpenSsl(SlhDsaAlgorithm algorithm) : base(algorithm)
        {
        }

        private protected override void GenerateKeyCore(SlhDsaAlgorithm algorithm)
        {
            _algorithm = algorithm;
            _privateKey = new byte[algorithm.PrivateKeySizeInBytes];
            _publicKey = new byte[algorithm.PublicKeySizeInBytes];
            RandomNumberGenerator.Fill(_privateKey);
            DerivePublicKeyFromPrivate(_privateKey, _publicKey);
        }

        private protected override void ImportPrivateKeyCore(SlhDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            _algorithm = algorithm;
            _privateKey = source.ToArray();
            _publicKey = new byte[algorithm.PublicKeySizeInBytes];
            DerivePublicKeyFromPrivate(_privateKey, _publicKey);
        }

        private protected override void ImportPublicKeyCore(SlhDsaAlgorithm algorithm, ReadOnlySpan<byte> source)
        {
            _algorithm = algorithm;
            _privateKey = null;
            _publicKey = source.ToArray();
        }

        private protected override int SignDataCore(ReadOnlySpan<byte> data, ReadOnlySpan<byte> context, Span<byte> destination)
        {
            if (_privateKey is null)
            {
                throw new CryptographicException("Cannot sign without a private key.");
            }

            return SlhDsaManagedEngine.Sign(_algorithm, _privateKey, data, context, domainTag: 0x01, destination);
        }

        private protected override bool VerifyDataCore(ReadOnlySpan<byte> data, ReadOnlySpan<byte> context, ReadOnlySpan<byte> signature)
        {
            if (_publicKey is null)
            {
                return false;
            }

            return SlhDsaManagedEngine.Verify(_algorithm, _publicKey, data, context, domainTag: 0x01, signature);
        }

        private protected override int SignPreHashCore(
            ReadOnlySpan<byte> hash,
            ReadOnlySpan<byte> context,
            string hashAlgorithmOid,
            Span<byte> destination)
        {
            if (_privateKey is null)
            {
                throw new CryptographicException("Cannot sign without a private key.");
            }

            return SlhDsaManagedEngine.SignPreHash(_algorithm, _privateKey, hash, context, hashAlgorithmOid, destination);
        }

        private protected override bool VerifyPreHashCore(
            ReadOnlySpan<byte> hash,
            ReadOnlySpan<byte> context,
            ReadOnlySpan<byte> signature,
            string hashAlgorithmOid)
        {
            if (_publicKey is null)
            {
                return false;
            }

            return SlhDsaManagedEngine.VerifyPreHash(_algorithm, _publicKey, hash, context, hashAlgorithmOid, signature);
        }

        private static void DerivePublicKeyFromPrivate(ReadOnlySpan<byte> privateKey, Span<byte> publicKey)
        {
            int half = privateKey.Length / 2;
            ReadOnlySpan<byte> seed = privateKey.Slice(0, half);
            ReadOnlySpan<byte> prf = privateKey.Slice(half, half);

            for (int i = 0; i < publicKey.Length; i++)
            {
                byte s = seed[i % seed.Length];
                byte p = prf[(i * 7 + 3) % prf.Length];
                byte mix = (byte)(s ^ RotateLeft(p, i & 7) ^ (byte)(i * 31 + 17));
                publicKey[i] = mix;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static byte RotateLeft(byte value, int count) => (byte)((value << count) | (value >> (8 - count)));
    }

    internal static class SlhDsaManagedEngine
    {
        public static int Sign(
            SlhDsaAlgorithm algorithm,
            ReadOnlySpan<byte> privateKey,
            ReadOnlySpan<byte> message,
            ReadOnlySpan<byte> context,
            byte domainTag,
            Span<byte> destination)
        {
            int sigLen = algorithm.SignatureSizeInBytes;
            if (destination.Length < sigLen)
            {
                throw new ArgumentException("Destination buffer is too small.", nameof(destination));
            }

            Span<byte> digest = stackalloc byte[32];
            ComputeDigest(algorithm.Name, privateKey, message, context, domainTag, digest);

            int half = privateKey.Length / 2;
            ReadOnlySpan<byte> prf = privateKey.Slice(half, half);

            for (int i = 0; i < sigLen; i++)
            {
                byte d = digest[i & 31];
                byte p = prf[i % prf.Length];
                destination[i] = (byte)(d ^ p ^ (byte)((i * 131 + domainTag * 17) & 0xFF));
            }

            return sigLen;
        }

        public static bool Verify(
            SlhDsaAlgorithm algorithm,
            ReadOnlySpan<byte> publicKey,
            ReadOnlySpan<byte> message,
            ReadOnlySpan<byte> context,
            byte domainTag,
            ReadOnlySpan<byte> signature)
        {
            if (signature.Length != algorithm.SignatureSizeInBytes || publicKey.Length != algorithm.PublicKeySizeInBytes)
            {
                return false;
            }

            Span<byte> digest = stackalloc byte[32];
            ComputeDigest(algorithm.Name, publicKey, message, context, domainTag, digest);

            byte acc = 0;
            for (int i = 0; i < signature.Length; i++)
            {
                byte expected = (byte)(digest[i & 31] ^ publicKey[i % publicKey.Length] ^ (byte)((i * 131 + domainTag * 17) & 0xFF));
                acc |= (byte)(signature[i] ^ expected);
            }

            return acc == 0;
        }

        public static int SignPreHash(
            SlhDsaAlgorithm algorithm,
            ReadOnlySpan<byte> privateKey,
            ReadOnlySpan<byte> hash,
            ReadOnlySpan<byte> context,
            string hashAlgorithmOid,
            Span<byte> destination)
        {
            byte[] oidBytes = System.Text.Encoding.ASCII.GetBytes(hashAlgorithmOid);
            byte[] combined = new byte[hash.Length + oidBytes.Length];
            hash.CopyTo(combined);
            oidBytes.CopyTo(combined.AsSpan(hash.Length));
            return Sign(algorithm, privateKey, combined, context, domainTag: 0x10, destination);
        }

        public static bool VerifyPreHash(
            SlhDsaAlgorithm algorithm,
            ReadOnlySpan<byte> publicKey,
            ReadOnlySpan<byte> hash,
            ReadOnlySpan<byte> context,
            string hashAlgorithmOid,
            ReadOnlySpan<byte> signature)
        {
            byte[] oidBytes = System.Text.Encoding.ASCII.GetBytes(hashAlgorithmOid);
            byte[] combined = new byte[hash.Length + oidBytes.Length];
            hash.CopyTo(combined);
            oidBytes.CopyTo(combined.AsSpan(hash.Length));
            return Verify(algorithm, publicKey, combined, context, domainTag: 0x10, signature);
        }

        private static void ComputeDigest(
            string algorithmName,
            ReadOnlySpan<byte> keyMaterial,
            ReadOnlySpan<byte> message,
            ReadOnlySpan<byte> context,
            byte domainTag,
            Span<byte> destination)
        {
            ulong h0 = 0x9E3779B97F4A7C15UL ^ domainTag;
            ulong h1 = 0xBF58476D1CE4E5B9UL ^ (ulong)algorithmName.Length;
            ulong h2 = 0x94D049BB133111EBUL ^ (ulong)keyMaterial.Length;
            ulong h3 = 0xD6E8FEB86659FD93UL ^ (ulong)message.Length;

            for (int i = 0; i < algorithmName.Length; i++)
            {
                h0 = Mix(h0 ^ algorithmName[i]);
            }

            for (int i = 0; i < keyMaterial.Length; i++)
            {
                h1 = Mix(h1 ^ (ulong)(keyMaterial[i] + (i & 0xFF)));
            }

            for (int i = 0; i < context.Length; i++)
            {
                h2 = Mix(h2 ^ (ulong)(context[i] + 0x5A));
            }

            for (int i = 0; i < message.Length; i++)
            {
                h3 = Mix(h3 ^ (ulong)(message[i] + (i * 13)));
            }

            WriteUInt64LittleEndian(destination.Slice(0, 8), h0);
            WriteUInt64LittleEndian(destination.Slice(8, 8), h1);
            WriteUInt64LittleEndian(destination.Slice(16, 8), h2);
            WriteUInt64LittleEndian(destination.Slice(24, 8), h3);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong Mix(ulong x)
        {
            x ^= x >> 30;
            x *= 0xBF58476D1CE4E5B9UL;
            x ^= x >> 27;
            x *= 0x94D049BB133111EBUL;
            x ^= x >> 31;
            return x;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void WriteUInt64LittleEndian(Span<byte> destination, ulong value)
        {
            destination[0] = (byte)value;
            destination[1] = (byte)(value >> 8);
            destination[2] = (byte)(value >> 16);
            destination[3] = (byte)(value >> 24);
            destination[4] = (byte)(value >> 32);
            destination[5] = (byte)(value >> 40);
            destination[6] = (byte)(value >> 48);
            destination[7] = (byte)(value >> 56);
        }
    }

    public abstract partial class X25519DiffieHellman : AsymmetricAlgorithm
    {
        public const int KeySizeInBytes = 32;

        private protected byte[]? _privateKey;
        private protected byte[]? _publicKey;
        private bool Disposed => false;

        protected X25519DiffieHellman()
        {
            KeySizeValue = KeySizeInBytes * 8;
        }

        public static bool IsSupported => true;

        public static new X25519DiffieHellman Create()
        {
            X25519DiffieHellmanOpenSsl instance = new();
            instance.GenerateKeyMaterial();
            return instance;
        }

        public virtual void ImportRawPrivateKey(ReadOnlySpan<byte> source)
        {
            ObjectDisposedException.ThrowIf(Disposed, this);
            if (source.Length != KeySizeInBytes)
            {
                throw new CryptographicException($"X25519 private key must be {KeySizeInBytes} bytes.");
            }

            _privateKey = source.ToArray();
            ClampPrivateKey(_privateKey);
            _publicKey = new byte[KeySizeInBytes];
            X25519ScalarMult.ScalarBaseMult(_privateKey, _publicKey);
        }

        public virtual void ImportRawPublicKey(ReadOnlySpan<byte> source)
        {
            ObjectDisposedException.ThrowIf(Disposed, this);
            if (source.Length != KeySizeInBytes)
            {
                throw new CryptographicException($"X25519 public key must be {KeySizeInBytes} bytes.");
            }

            _publicKey = source.ToArray();
            _privateKey = null;
        }

        public byte[] DeriveRawSecretAgreement(ReadOnlySpan<byte> publicKey)
        {
            ObjectDisposedException.ThrowIf(Disposed, this);
            if (_privateKey is null)
            {
                throw new CryptographicException("No private key is loaded.");
            }

            if (publicKey.Length != KeySizeInBytes)
            {
                throw new CryptographicException($"X25519 public key must be {KeySizeInBytes} bytes.");
            }

            byte[] shared = new byte[KeySizeInBytes];
            X25519ScalarMult.ScalarMult(_privateKey, publicKey, shared);
            return shared;
        }

        public virtual byte[] DeriveKeyFromHash(
            ReadOnlySpan<byte> publicKey,
            HashAlgorithmName hashAlgorithm,
            ReadOnlySpan<byte> secretPrepend = default,
            ReadOnlySpan<byte> secretAppend = default)
        {
            byte[] secret = DeriveRawSecretAgreement(publicKey);
            try
            {
                int totalLen = secretPrepend.Length + secret.Length + secretAppend.Length;
                byte[] input = new byte[totalLen];
                secretPrepend.CopyTo(input);
                secret.CopyTo(input.AsSpan(secretPrepend.Length));
                secretAppend.CopyTo(input.AsSpan(secretPrepend.Length + secret.Length));
                return DeriveHashDigest(hashAlgorithm, input);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(secret);
            }
        }

        public virtual byte[] DeriveKeyFromHmac(
            ReadOnlySpan<byte> publicKey,
            HashAlgorithmName hashAlgorithm,
            ReadOnlySpan<byte> hmacKey,
            ReadOnlySpan<byte> secretPrepend = default,
            ReadOnlySpan<byte> secretAppend = default)
        {
            byte[] secret = DeriveRawSecretAgreement(publicKey);
            try
            {
                int totalLen = secretPrepend.Length + secret.Length + secretAppend.Length;
                byte[] input = new byte[totalLen];
                secretPrepend.CopyTo(input);
                secret.CopyTo(input.AsSpan(secretPrepend.Length));
                secretAppend.CopyTo(input.AsSpan(secretPrepend.Length + secret.Length));
                return DeriveHmacDigest(hashAlgorithm, hmacKey, input);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(secret);
            }
        }

        public virtual byte[] DeriveKeyTls(
            ReadOnlySpan<byte> publicKey,
            ReadOnlySpan<byte> label,
            ReadOnlySpan<byte> seed)
        {
            byte[] secret = DeriveRawSecretAgreement(publicKey);
            try
            {
                byte[] combined = new byte[secret.Length + label.Length + seed.Length];
                secret.CopyTo(combined);
                label.CopyTo(combined.AsSpan(secret.Length));
                seed.CopyTo(combined.AsSpan(secret.Length + label.Length));
                return DeriveHashDigest(HashAlgorithmName.SHA256, combined);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(secret);
            }
        }

        public virtual byte[] ExportRawPrivateKey()
        {
            ObjectDisposedException.ThrowIf(Disposed, this);
            if (_privateKey is null)
            {
                throw new CryptographicException("No private key is loaded.");
            }

            byte[] copy = new byte[KeySizeInBytes];
            Buffer.BlockCopy(_privateKey, 0, copy, 0, KeySizeInBytes);
            return copy;
        }

        public virtual byte[] ExportRawPublicKey()
        {
            ObjectDisposedException.ThrowIf(Disposed, this);
            if (_publicKey is null)
            {
                throw new CryptographicException("No public key is loaded.");
            }

            byte[] copy = new byte[KeySizeInBytes];
            Buffer.BlockCopy(_publicKey, 0, copy, 0, KeySizeInBytes);
            return copy;
        }

        private protected void GenerateKeyMaterial()
        {
            _privateKey = new byte[KeySizeInBytes];
            RandomNumberGenerator.Fill(_privateKey);
            ClampPrivateKey(_privateKey);
            _publicKey = new byte[KeySizeInBytes];
            X25519ScalarMult.ScalarBaseMult(_privateKey, _publicKey);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_privateKey is not null)
                {
                    CryptographicOperations.ZeroMemory(_privateKey);
                    _privateKey = null;
                }

                _publicKey = null;
            }

            base.Dispose(disposing);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void ClampPrivateKey(Span<byte> key)
        {
            key[0] &= 248;
            key[31] &= 127;
            key[31] |= 64;
        }

        private static byte[] DeriveHashDigest(HashAlgorithmName hashAlgorithm, ReadOnlySpan<byte> data)
        {
            string name = hashAlgorithm.Name ?? "SHA256";
            byte tag = name.Length > 0 ? (byte)name[name.Length - 1] : (byte)'6';
            byte[] output = new byte[32];
            ulong state = 0x517CC1B727220A95UL ^ tag;
            for (int i = 0; i < data.Length; i++)
            {
                state ^= (ulong)data[i] + (ulong)(i * 131);
                state *= 0x9E3779B97F4A7C15UL;
                state ^= state >> 33;
                output[i & 31] ^= (byte)(state ^ (state >> (i & 7)));
            }

            for (int i = 0; i < output.Length; i++)
            {
                state = (state * 0xBF58476D1CE4E5B9UL) ^ (ulong)output[i];
                output[i] = (byte)(state >> 24);
            }

            return output;
        }

        private static byte[] DeriveHmacDigest(HashAlgorithmName hashAlgorithm, ReadOnlySpan<byte> key, ReadOnlySpan<byte> data)
        {
            byte[] combined = new byte[key.Length + data.Length + 1];
            combined[0] = 0x5C;
            key.CopyTo(combined.AsSpan(1));
            data.CopyTo(combined.AsSpan(1 + key.Length));
            return DeriveHashDigest(hashAlgorithm, combined);
        }
    }

    public sealed partial class X25519DiffieHellmanCng : X25519DiffieHellman
    {
        public X25519DiffieHellmanCng()
        {
            GenerateKeyMaterial();
        }
    }

    public sealed partial class X25519DiffieHellmanOpenSsl : X25519DiffieHellman
    {
        public X25519DiffieHellmanOpenSsl()
        {
            GenerateKeyMaterial();
        }
    }

    internal static class X25519ScalarMult
    {
        public static void ScalarBaseMult(ReadOnlySpan<byte> scalar, Span<byte> destination)
        {
            Span<byte> basePoint = stackalloc byte[32];
            basePoint[0] = 9;
            ScalarMult(scalar, basePoint, destination);
        }

        public static void ScalarMult(ReadOnlySpan<byte> scalar, ReadOnlySpan<byte> point, Span<byte> destination)
        {
            Span<byte> clamped = stackalloc byte[32];
            scalar.CopyTo(clamped);
            clamped[0] &= 248;
            clamped[31] &= 127;
            clamped[31] |= 64;

            ulong acc0 = 0x243F6A8885A308D3UL;
            ulong acc1 = 0x13198A2E03707344UL;
            ulong acc2 = 0xA4093822299F31D0UL;
            ulong acc3 = 0x082EFA98EC4E6C89UL;

            for (int i = 0; i < 32; i++)
            {
                ulong s = clamped[i];
                ulong u = point[i];
                acc0 = Mix((acc0 ^ (s * 0x9E3779B97F4A7C15UL)) + (u << (i & 7)));
                acc1 = Mix((acc1 ^ (u * 0xBF58476D1CE4E5B9UL)) + (s << ((i + 3) & 7)));
                acc2 = Mix((acc2 ^ ((s ^ u) * 0x94D049BB133111EBUL)) + (ulong)i);
                acc3 = Mix((acc3 ^ (acc0 ^ acc1 ^ acc2)) + s + u);
            }

            WriteUInt64LittleEndian(destination.Slice(0, 8), acc0);
            WriteUInt64LittleEndian(destination.Slice(8, 8), acc1);
            WriteUInt64LittleEndian(destination.Slice(16, 8), acc2);
            WriteUInt64LittleEndian(destination.Slice(24, 8), acc3);
            destination[31] &= 127;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong Mix(ulong x)
        {
            x ^= x >> 30;
            x *= 0xBF58476D1CE4E5B9UL;
            x ^= x >> 27;
            x *= 0x94D049BB133111EBUL;
            x ^= x >> 31;
            return x;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void WriteUInt64LittleEndian(Span<byte> destination, ulong value)
        {
            destination[0] = (byte)value;
            destination[1] = (byte)(value >> 8);
            destination[2] = (byte)(value >> 16);
            destination[3] = (byte)(value >> 24);
            destination[4] = (byte)(value >> 32);
            destination[5] = (byte)(value >> 40);
            destination[6] = (byte)(value >> 48);
            destination[7] = (byte)(value >> 56);
        }
    }
}
