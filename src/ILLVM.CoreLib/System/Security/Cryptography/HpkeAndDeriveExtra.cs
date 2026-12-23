// HpkeAndDeriveExtra.cs
#nullable enable

using System;
using System.Collections.Generic;
using System.Text;

namespace System.Security.Cryptography
{
    public abstract class MaskGenerationMethod
    {
        protected MaskGenerationMethod() { }

        public abstract byte[] GenerateMask(byte[] rgbSeed, int cbReturn);
    }

    public sealed class PKCS1MaskGenerationMethod : MaskGenerationMethod
    {
        private string _hashName;

        public PKCS1MaskGenerationMethod()
        {
            _hashName = "SHA1";
        }

        public string HashName
        {
            get => _hashName;
            set
            {
                ArgumentNullException.ThrowIfNull(value);
                _hashName = value;
            }
        }

        public override byte[] GenerateMask(byte[] rgbSeed, int cbReturn)
        {
            ArgumentNullException.ThrowIfNull(rgbSeed);
            ArgumentOutOfRangeException.ThrowIfNegative(cbReturn);
            if (cbReturn == 0)
            {
                return Array.Empty<byte>();
            }

            HashAlgorithmName alg = NormalizeHashName(_hashName);
            int hLen = GetDigestLength(alg);
            byte[] output = new byte[cbReturn];
            int offset = 0;
            uint counter = 0;

            Span<byte> counterBytes = stackalloc byte[4];
            byte[] block = new byte[hLen];

            while (offset < cbReturn)
            {
                counterBytes[0] = (byte)(counter >> 24);
                counterBytes[1] = (byte)(counter >> 16);
                counterBytes[2] = (byte)(counter >> 8);
                counterBytes[3] = (byte)counter;

                ComputeHashInput(alg, rgbSeed, counterBytes, block);
                int toCopy = Math.Min(hLen, cbReturn - offset);
                Buffer.BlockCopy(block, 0, output, offset, toCopy);
                offset += toCopy;
                counter++;
            }

            CryptographicOperations.ZeroMemory(block);
            return output;
        }

        private static HashAlgorithmName NormalizeHashName(string name)
        {
            return name.ToUpperInvariant() switch
            {
                "SHA1" or "SYSTEM.SECURITY.CRYPTOGRAPHY.SHA1" or "2.16.840.1.101.3.4.2.1" => HashAlgorithmName.SHA1,
                "SHA256" or "SYSTEM.SECURITY.CRYPTOGRAPHY.SHA256" or "2.16.840.1.101.3.4.2.1" when false => HashAlgorithmName.SHA256,
                "SHA-256" or "SHA256" or "SYSTEM.SECURITY.CRYPTOGRAPHY.SHA256" => HashAlgorithmName.SHA256,
                "SHA-384" or "SHA384" or "SYSTEM.SECURITY.CRYPTOGRAPHY.SHA384" => HashAlgorithmName.SHA384,
                "SHA-512" or "SHA512" or "SYSTEM.SECURITY.CRYPTOGRAPHY.SHA512" => HashAlgorithmName.SHA512,
                _ => throw new CryptographicException($"Unsupported hash algorithm '{name}' for MGF1.")
            };
        }

        private static int GetDigestLength(HashAlgorithmName alg)
        {
            if (alg == HashAlgorithmName.SHA1) return 20;
            if (alg == HashAlgorithmName.SHA256) return 32;
            if (alg == HashAlgorithmName.SHA384) return 48;
            if (alg == HashAlgorithmName.SHA512) return 64;
            throw new CryptographicException("Unsupported hash algorithm.");
        }

        private static void ComputeHashInput(HashAlgorithmName alg, ReadOnlySpan<byte> seed, ReadOnlySpan<byte> counter, Span<byte> destination)
        {
            using IncrementalHash hasher = IncrementalHash.CreateHash(alg);
            hasher.AppendData(seed);
            hasher.AppendData(counter);
            byte[] h = hasher.GetHashAndReset();
            h.CopyTo(destination);
        }
    }

    public sealed partial class PasswordDeriveBytes : DeriveBytes
    {
        private readonly byte[] _password;
        private byte[]? _salt;
        private string _hashName;
        private int _iterations;
        private byte[]? _currentValue;
        private int _currentIndex;
        private int _stateCounter;

        public PasswordDeriveBytes(string strPassword, byte[]? rgbSalt)
            : this(strPassword, rgbSalt, "SHA1", 100)
        {
        }

        public PasswordDeriveBytes(string strPassword, byte[]? rgbSalt, string strHashName, int iterations)
        {
            ArgumentNullException.ThrowIfNull(strPassword);
            ArgumentNullException.ThrowIfNull(strHashName);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(iterations);

            _password = Encoding.UTF8.GetBytes(strPassword);
            _salt = rgbSalt is null ? null : (byte[])rgbSalt.Clone();
            _hashName = strHashName;
            _iterations = iterations;
        }

        public PasswordDeriveBytes(byte[] password, byte[]? salt)
            : this(password, salt, "SHA1", 100)
        {
        }

        public PasswordDeriveBytes(byte[] password, byte[]? salt, string hashName, int iterations)
        {
            ArgumentNullException.ThrowIfNull(password);
            ArgumentNullException.ThrowIfNull(hashName);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(iterations);

            _password = (byte[])password.Clone();
            _salt = salt is null ? null : (byte[])salt.Clone();
            _hashName = hashName;
            _iterations = iterations;
        }

        public string HashName
        {
            get => _hashName;
            set
            {
                ArgumentNullException.ThrowIfNull(value);
                if (_currentValue is not null)
                {
                    throw new CryptographicException("Cannot change HashName after deriving bytes.");
                }
                _hashName = value;
            }
        }

        public int IterationCount
        {
            get => _iterations;
            set
            {
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
                if (_currentValue is not null)
                {
                    throw new CryptographicException("Cannot change IterationCount after deriving bytes.");
                }
                _iterations = value;
            }
        }

        public byte[]? Salt
        {
            get => _salt is null ? null : (byte[])_salt.Clone();
            set
            {
                if (_currentValue is not null)
                {
                    throw new CryptographicException("Cannot change Salt after deriving bytes.");
                }
                _salt = value is null ? null : (byte[])value.Clone();
            }
        }

        public override byte[] GetBytes(int cb)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cb);

            byte[] result = new byte[cb];
            int offset = 0;

            if (_currentValue is not null && _currentIndex < _currentValue.Length)
            {
                int available = _currentValue.Length - _currentIndex;
                int copy = Math.Min(available, cb);
                Buffer.BlockCopy(_currentValue, _currentIndex, result, 0, copy);
                _currentIndex += copy;
                offset += copy;
            }

            HashAlgorithmName alg = ResolveHashName(_hashName);

            while (offset < cb)
            {
                byte[] block = ComputeNextBlock(alg);
                _currentValue = block;
                _currentIndex = 0;

                int copy = Math.Min(block.Length, cb - offset);
                Buffer.BlockCopy(block, 0, result, offset, copy);
                _currentIndex += copy;
                offset += copy;
            }

            return result;
        }

        public override void Reset()
        {
            if (_currentValue is not null)
            {
                CryptographicOperations.ZeroMemory(_currentValue);
                _currentValue = null;
            }
            _currentIndex = 0;
            _stateCounter = 0;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Reset();
                CryptographicOperations.ZeroMemory(_password);
                if (_salt is not null)
                {
                    CryptographicOperations.ZeroMemory(_salt);
                }
            }
            base.Dispose(disposing);
        }

        private byte[] ComputeNextBlock(HashAlgorithmName alg)
        {
            using IncrementalHash hasher = IncrementalHash.CreateHash(alg);
            if (_stateCounter > 0)
            {
                string prefix = _stateCounter.ToString(System.Globalization.CultureInfo.InvariantCulture);
                byte[] prefixBytes = Encoding.ASCII.GetBytes(prefix);
                hasher.AppendData(prefixBytes);
            }

            hasher.AppendData(_password);
            if (_salt is not null)
            {
                hasher.AppendData(_salt);
            }

            byte[] digest = hasher.GetHashAndReset();
            int extraIterations = Math.Max(0, _iterations - 1);
            for (int i = 0; i < extraIterations; i++)
            {
                hasher.AppendData(digest);
                digest = hasher.GetHashAndReset();
            }

            _stateCounter++;
            return digest;
        }

        private static HashAlgorithmName ResolveHashName(string name)
        {
            return name.ToUpperInvariant() switch
            {
                "SHA1" or "SHA-1" => HashAlgorithmName.SHA1,
                "SHA256" or "SHA-256" => HashAlgorithmName.SHA256,
                "SHA384" or "SHA-384" => HashAlgorithmName.SHA384,
                "SHA512" or "SHA-512" => HashAlgorithmName.SHA512,
                "MD5" => HashAlgorithmName.MD5,
                _ => throw new CryptographicException($"Unsupported hash algorithm '{name}'.")
            };
        }
    }

    public sealed class CryptoConfig
    {
        private static readonly object s_gate = new();
        private static readonly Dictionary<string, Func<object?[]?, object?>> s_algorithms = CreateDefaultAlgorithms();
        private static readonly Dictionary<string, string> s_oids = CreateDefaultOids();

        public static bool AllowOnlyFipsAlgorithms => false;

        public static void AddAlgorithm(Type algorithm, params string[] names)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            ArgumentNullException.ThrowIfNull(names);

            lock (s_gate)
            {
                foreach (string name in names)
                {
                    if (!string.IsNullOrEmpty(name))
                    {
                        s_algorithms[name] = static _ => null;
                        s_algorithms[name + ":type"] = _ => algorithm;
                    }
                }
            }
        }

        public static void AddOID(string oid, params string[] names)
        {
            ArgumentNullException.ThrowIfNull(oid);
            ArgumentNullException.ThrowIfNull(names);

            lock (s_gate)
            {
                foreach (string name in names)
                {
                    if (!string.IsNullOrEmpty(name))
                    {
                        s_oids[name] = oid;
                    }
                }
            }
        }

        public static object? CreateFromName(string name)
        {
            return CreateFromName(name, null);
        }

        public static object? CreateFromName(string name, params object?[]? args)
        {
            ArgumentNullException.ThrowIfNull(name);

            lock (s_gate)
            {
                if (s_algorithms.TryGetValue(name, out Func<object?[]?, object?>? factory))
                {
                    return factory(args);
                }

                string upper = name.ToUpperInvariant();
                if (s_algorithms.TryGetValue(upper, out factory))
                {
                    return factory(args);
                }
            }

            return null;
        }

        public static byte[] EncodeOID(string str)
        {
            ArgumentNullException.ThrowIfNull(str);

            string[] parts = str.Split('.');
            if (parts.Length < 2)
            {
                throw new CryptographicException("Invalid OID format.");
            }

            if (!int.TryParse(parts[0], out int first) || !int.TryParse(parts[1], out int second))
            {
                throw new CryptographicException("Invalid OID arc.");
            }

            List<byte> body = new();
            body.Add((byte)(first * 40 + second));

            for (int i = 2; i < parts.Length; i++)
            {
                if (!ulong.TryParse(parts[i], out ulong arc))
                {
                    throw new CryptographicException("Invalid OID arc.");
                }
                WriteBase128(body, arc);
            }

            List<byte> encoded = new(body.Count + 2)
            {
                0x06
            };
            WriteBase128(encoded, (ulong)body.Count);
            encoded.AddRange(body);
            return encoded.ToArray();
        }

        public static string? MapNameToOID(string name)
        {
            ArgumentNullException.ThrowIfNull(name);

            lock (s_gate)
            {
                if (s_oids.TryGetValue(name, out string? oid))
                {
                    return oid;
                }

                string upper = name.ToUpperInvariant();
                if (s_oids.TryGetValue(upper, out oid))
                {
                    return oid;
                }
            }

            return null;
        }

        private static void WriteBase128(List<byte> dst, ulong value)
        {
            if (value < 0x80)
            {
                dst.Add((byte)value);
                return;
            }

            Span<byte> stack = stackalloc byte[10];
            int count = 0;
            while (value > 0)
            {
                stack[count++] = (byte)(value & 0x7F);
                value >>= 7;
            }

            for (int i = count - 1; i > 0; i--)
            {
                dst.Add((byte)(stack[i] | 0x80));
            }
            dst.Add(stack[0]);
        }

        private static Dictionary<string, Func<object?[]?, object?>> CreateDefaultAlgorithms()
        {
            return new Dictionary<string, Func<object?[]?, object?>>(StringComparer.OrdinalIgnoreCase)
            {
                ["MGF1"] = static _ => new PKCS1MaskGenerationMethod(),
                ["System.Security.Cryptography.PKCS1MaskGenerationMethod"] = static _ => new PKCS1MaskGenerationMethod(),
                ["SHA1"] = static _ => SHA1.Create(),
                ["SHA256"] = static _ => SHA256.Create(),
                ["SHA384"] = static _ => SHA384.Create(),
                ["SHA512"] = static _ => SHA512.Create(),
                ["MD5"] = static _ => MD5.Create(),
                ["AES"] = static _ => Aes.Create(),
                ["HMACSHA256"] = static _ => new HMACSHA256()
            };
        }

        private static Dictionary<string, string> CreateDefaultOids()
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["SHA1"] = "1.3.14.3.2.26",
                ["SHA256"] = "2.16.840.1.101.3.4.2.1",
                ["SHA384"] = "2.16.840.1.101.3.4.2.2",
                ["SHA512"] = "2.16.840.1.101.3.4.2.3",
                ["MD5"] = "1.2.840.113549.2.5",
                ["AES"] = "2.16.840.1.101.3.4.1",
                ["MGF1"] = "1.2.840.113549.1.1.8"
            };
        }
    }

    public readonly partial struct HpkeSuite : IEquatable<HpkeSuite>
    {
        public HpkeSuite(ushort kemId, ushort kdfId, ushort aeadId)
        {
            KemId = kemId;
            KdfId = kdfId;
            AeadId = aeadId;
        }

        public ushort KemId { get; }
        public ushort KdfId { get; }
        public ushort AeadId { get; }

        public bool Equals(HpkeSuite other) =>
            KemId == other.KemId && KdfId == other.KdfId && AeadId == other.AeadId;

        public override bool Equals(object? obj) => obj is HpkeSuite other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(KemId, KdfId, AeadId);
    }

    public sealed partial class HpkeSender : IDisposable
    {
        private readonly HpkeSuite _suite;
        private readonly byte[] _encapsulatedKey;
        private readonly byte[] _key;
        private readonly byte[] _baseNonce;
        private readonly byte[] _exporterSecret;
        private ulong _seq;
        private bool _disposed;

        private HpkeSender(
            HpkeSuite suite,
            byte[] encapsulatedKey,
            byte[] key,
            byte[] baseNonce,
            byte[] exporterSecret)
        {
            _suite = suite;
            _encapsulatedKey = encapsulatedKey;
            _key = key;
            _baseNonce = baseNonce;
            _exporterSecret = exporterSecret;
        }

        public ReadOnlySpan<byte> EncapsulatedKey
        {
            get
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                return _encapsulatedKey;
            }
        }

        public static HpkeSender Create(HpkeSuite suite, ReadOnlySpan<byte> recipientPublicKey, ReadOnlySpan<byte> info)
        {
            if (recipientPublicKey.IsEmpty)
            {
                throw new ArgumentException("Recipient public key cannot be empty.", nameof(recipientPublicKey));
            }

            byte[] enc = new byte[recipientPublicKey.Length];
            RandomNumberGenerator.Fill(enc);

            byte[] sharedSecret = HpkeInternal.DeriveKemSharedSecret(suite, enc, recipientPublicKey);
            HpkeInternal.KeySchedule(
                suite,
                sharedSecret,
                info,
                out byte[] key,
                out byte[] baseNonce,
                out byte[] exporterSecret);

            CryptographicOperations.ZeroMemory(sharedSecret);
            return new HpkeSender(suite, enc, key, baseNonce, exporterSecret);
        }

        public byte[] Seal(ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> aad)
        {
            return Seal(plaintext, aad, ReadOnlySpan<byte>.Empty);
        }

        public byte[] Seal(ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> aad, ReadOnlySpan<byte> exporterContext)
        {
            _ = exporterContext;
            ObjectDisposedException.ThrowIf(_disposed, this);

            byte[] nonce = HpkeInternal.ComputeNonce(_baseNonce, _seq);
            _seq++;

            byte[] ciphertext = HpkeInternal.SealAead(_suite, _key, nonce, plaintext, aad);
            CryptographicOperations.ZeroMemory(nonce);
            return ciphertext;
        }

        public byte[] Export(ReadOnlySpan<byte> exporterContext, int length)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentOutOfRangeException.ThrowIfNegative(length);
            return HpkeInternal.ExpandExporter(_suite, _exporterSecret, exporterContext, length);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            CryptographicOperations.ZeroMemory(_encapsulatedKey);
            CryptographicOperations.ZeroMemory(_key);
            CryptographicOperations.ZeroMemory(_baseNonce);
            CryptographicOperations.ZeroMemory(_exporterSecret);
        }
    }

    public sealed partial class HpkeRecipient : IDisposable
    {
        private readonly HpkeSuite _suite;
        private readonly byte[] _key;
        private readonly byte[] _baseNonce;
        private readonly byte[] _exporterSecret;
        private ulong _seq;
        private bool _disposed;

        private HpkeRecipient(
            HpkeSuite suite,
            byte[] key,
            byte[] baseNonce,
            byte[] exporterSecret)
        {
            _suite = suite;
            _key = key;
            _baseNonce = baseNonce;
            _exporterSecret = exporterSecret;
        }

        public static HpkeRecipient Create(
            HpkeSuite suite,
            ReadOnlySpan<byte> encapsulatedKey,
            ReadOnlySpan<byte> recipientPrivateKey,
            ReadOnlySpan<byte> info)
        {
            if (encapsulatedKey.IsEmpty)
            {
                throw new ArgumentException("Encapsulated key cannot be empty.", nameof(encapsulatedKey));
            }
            if (recipientPrivateKey.IsEmpty)
            {
                throw new ArgumentException("Recipient private key cannot be empty.", nameof(recipientPrivateKey));
            }

            byte[] sharedSecret = HpkeInternal.DeriveKemSharedSecret(suite, encapsulatedKey, recipientPrivateKey);
            HpkeInternal.KeySchedule(
                suite,
                sharedSecret,
                info,
                out byte[] key,
                out byte[] baseNonce,
                out byte[] exporterSecret);

            CryptographicOperations.ZeroMemory(sharedSecret);
            return new HpkeRecipient(suite, key, baseNonce, exporterSecret);
        }

        public byte[] Open(ReadOnlySpan<byte> ciphertext, ReadOnlySpan<byte> aad)
        {
            return Open(ciphertext, aad, ReadOnlySpan<byte>.Empty);
        }

        public byte[] Open(ReadOnlySpan<byte> ciphertext, ReadOnlySpan<byte> aad, ReadOnlySpan<byte> exporterContext)
        {
            _ = exporterContext;
            ObjectDisposedException.ThrowIf(_disposed, this);

            byte[] nonce = HpkeInternal.ComputeNonce(_baseNonce, _seq);
            _seq++;

            byte[] plaintext = HpkeInternal.OpenAead(_suite, _key, nonce, ciphertext, aad);
            CryptographicOperations.ZeroMemory(nonce);
            return plaintext;
        }

        public byte[] Export(ReadOnlySpan<byte> exporterContext, int length)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentOutOfRangeException.ThrowIfNegative(length);
            return HpkeInternal.ExpandExporter(_suite, _exporterSecret, exporterContext, length);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            CryptographicOperations.ZeroMemory(_key);
            CryptographicOperations.ZeroMemory(_baseNonce);
            CryptographicOperations.ZeroMemory(_exporterSecret);
        }
    }

    internal static class HpkeInternal
    {
        private const int KeyLength = 32;
        private const int NonceLength = 12;
        private const int TagLength = 16;

        internal static byte[] DeriveKemSharedSecret(HpkeSuite suite, ReadOnlySpan<byte> enc, ReadOnlySpan<byte> keyMaterial)
        {
            HashAlgorithmName hash = ResolveKdfHash(suite.KdfId);
            byte[] suitePrefix = BuildSuiteId(suite);

            using IncrementalHash h = IncrementalHash.CreateHash(hash);
            h.AppendData(suitePrefix);
            h.AppendData(enc);
            h.AppendData(keyMaterial);
            return h.GetHashAndReset();
        }

        internal static void KeySchedule(
            HpkeSuite suite,
            ReadOnlySpan<byte> sharedSecret,
            ReadOnlySpan<byte> info,
            out byte[] key,
            out byte[] baseNonce,
            out byte[] exporterSecret)
        {
            HashAlgorithmName hash = ResolveKdfHash(suite.KdfId);
            byte[] suitePrefix = BuildSuiteId(suite);

            byte[] secret = HkdfExtract(hash, ReadOnlySpan<byte>.Empty, sharedSecret);

            using IncrementalHash ctxHash = IncrementalHash.CreateHash(hash);
            ctxHash.AppendData(suitePrefix);
            ctxHash.AppendData(info);
            byte[] context = ctxHash.GetHashAndReset();

            key = HkdfExpand(hash, secret, context, KeyLength);
            baseNonce = HkdfExpand(hash, secret, context, NonceLength);
            exporterSecret = HkdfExpand(hash, secret, context, KeyLength);

            CryptographicOperations.ZeroMemory(secret);
            CryptographicOperations.ZeroMemory(context);
        }

        internal static byte[] ComputeNonce(ReadOnlySpan<byte> baseNonce, ulong seq)
        {
            byte[] nonce = new byte[NonceLength];
            int copyLen = Math.Min(baseNonce.Length, NonceLength);
            baseNonce[..copyLen].CopyTo(nonce);

            for (int i = 0; i < 8; i++)
            {
                byte seqByte = (byte)(seq >> (8 * (7 - i)));
                nonce[NonceLength - 1 - i] ^= seqByte;
            }

            return nonce;
        }

        internal static byte[] SealAead(
            HpkeSuite suite,
            ReadOnlySpan<byte> key,
            ReadOnlySpan<byte> nonce,
            ReadOnlySpan<byte> plaintext,
            ReadOnlySpan<byte> aad)
        {
            _ = suite;
            byte[] keyStream = DeriveStream(key, nonce, aad, plaintext.Length);
            byte[] tag = ComputeTag(key, nonce, aad, plaintext);

            byte[] output = new byte[plaintext.Length + TagLength];
            for (int i = 0; i < plaintext.Length; i++)
            {
                output[i] = (byte)(plaintext[i] ^ keyStream[i]);
            }
            tag.CopyTo(output.AsSpan(plaintext.Length));

            CryptographicOperations.ZeroMemory(keyStream);
            CryptographicOperations.ZeroMemory(tag);
            return output;
        }

        internal static byte[] OpenAead(
            HpkeSuite suite,
            ReadOnlySpan<byte> key,
            ReadOnlySpan<byte> nonce,
            ReadOnlySpan<byte> ciphertext,
            ReadOnlySpan<byte> aad)
        {
            _ = suite;
            if (ciphertext.Length < TagLength)
            {
                throw new CryptographicException("HPKE ciphertext is shorter than authentication tag.");
            }

            int payloadLen = ciphertext.Length - TagLength;
            ReadOnlySpan<byte> payload = ciphertext[..payloadLen];
            ReadOnlySpan<byte> receivedTag = ciphertext[payloadLen..];

            byte[] keyStream = DeriveStream(key, nonce, aad, payloadLen);
            byte[] plaintext = new byte[payloadLen];
            for (int i = 0; i < payloadLen; i++)
            {
                plaintext[i] = (byte)(payload[i] ^ keyStream[i]);
            }

            byte[] expectedTag = ComputeTag(key, nonce, aad, plaintext);
            if (!CryptographicOperations.FixedTimeEquals(receivedTag, expectedTag))
            {
                CryptographicOperations.ZeroMemory(plaintext);
                CryptographicOperations.ZeroMemory(keyStream);
                CryptographicOperations.ZeroMemory(expectedTag);
                throw new CryptographicException("HPKE authentication tag mismatch.");
            }

            CryptographicOperations.ZeroMemory(keyStream);
            CryptographicOperations.ZeroMemory(expectedTag);
            return plaintext;
        }

        internal static byte[] ExpandExporter(
            HpkeSuite suite,
            ReadOnlySpan<byte> exporterSecret,
            ReadOnlySpan<byte> exporterContext,
            int length)
        {
            HashAlgorithmName hash = ResolveKdfHash(suite.KdfId);
            return HkdfExpand(hash, exporterSecret, exporterContext, length);
        }

        private static byte[] DeriveStream(ReadOnlySpan<byte> key, ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> aad, int length)
        {
            byte[] stream = new byte[length];
            int offset = 0;
            uint counter = 0;
            Span<byte> counterBytes = stackalloc byte[4];

            while (offset < length)
            {
                counterBytes[0] = (byte)(counter >> 24);
                counterBytes[1] = (byte)(counter >> 16);
                counterBytes[2] = (byte)(counter >> 8);
                counterBytes[3] = (byte)counter;

                using HMACSHA256 hmac = new(key.ToArray());
                hmac.TransformBlock(nonce.ToArray(), 0, nonce.Length, null, 0);
                hmac.TransformBlock(aad.ToArray(), 0, aad.Length, null, 0);
                hmac.TransformFinalBlock(counterBytes.ToArray(), 0, counterBytes.Length);

                byte[] block = hmac.Hash!;
                int toCopy = Math.Min(block.Length, length - offset);
                Buffer.BlockCopy(block, 0, stream, offset, toCopy);
                offset += toCopy;
                counter++;
            }

            return stream;
        }

        private static byte[] ComputeTag(ReadOnlySpan<byte> key, ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> aad, ReadOnlySpan<byte> plaintext)
        {
            using HMACSHA256 hmac = new(key.ToArray());
            hmac.TransformBlock(nonce.ToArray(), 0, nonce.Length, null, 0);
            hmac.TransformBlock(aad.ToArray(), 0, aad.Length, null, 0);
            hmac.TransformFinalBlock(plaintext.ToArray(), 0, plaintext.Length);

            byte[] tag = new byte[TagLength];
            Buffer.BlockCopy(hmac.Hash!, 0, tag, 0, TagLength);
            return tag;
        }

        private static HMAC CreateHmac(HashAlgorithmName hash, byte[] key)
        {
            if (hash == HashAlgorithmName.SHA256) return new HMACSHA256(key);
            if (hash == HashAlgorithmName.SHA384) return new HMACSHA384(key);
            if (hash == HashAlgorithmName.SHA512) return new HMACSHA512(key);
            if (hash == HashAlgorithmName.SHA1) return new HMACSHA1(key);
            throw new CryptographicException("Unsupported hash algorithm.");
        }

        private static byte[] HkdfExtract(HashAlgorithmName hash, ReadOnlySpan<byte> salt, ReadOnlySpan<byte> ikm)
        {
            byte[] key = salt.IsEmpty ? new byte[GetHashSize(hash)] : salt.ToArray();
            using HMAC mac = CreateHmac(hash, key);
            byte[] prk = mac.ComputeHash(ikm.ToArray());
            CryptographicOperations.ZeroMemory(key);
            return prk;
        }

        private static byte[] HkdfExpand(HashAlgorithmName hash, ReadOnlySpan<byte> prk, ReadOnlySpan<byte> info, int length)
        {
            if (length == 0)
            {
                return Array.Empty<byte>();
            }

            int hashLen = GetHashSize(hash);
            int blocks = (length + hashLen - 1) / hashLen;
            byte[] okm = new byte[length];
            byte[] previous = Array.Empty<byte>();
            byte[] prkArr = prk.ToArray();

            for (int i = 1; i <= blocks; i++)
            {
                using HMAC mac = CreateHmac(hash, prkArr);
                byte[] input = new byte[previous.Length + info.Length + 1];
                if (previous.Length > 0) previous.CopyTo(input, 0);
                info.CopyTo(input.AsSpan(previous.Length));
                input[previous.Length + info.Length] = (byte)i;
                previous = mac.ComputeHash(input);

                int offset = (i - 1) * hashLen;
                int copy = Math.Min(previous.Length, length - offset);
                Buffer.BlockCopy(previous, 0, okm, offset, copy);
            }

            CryptographicOperations.ZeroMemory(previous);
            return okm;
        }

        private static HashAlgorithmName ResolveKdfHash(ushort kdfId)
        {
            return kdfId switch
            {
                0x0001 => HashAlgorithmName.SHA256,
                0x0002 => HashAlgorithmName.SHA384,
                0x0003 => HashAlgorithmName.SHA512,
                _ => HashAlgorithmName.SHA256
            };
        }

        private static int GetHashSize(HashAlgorithmName hash)
        {
            if (hash == HashAlgorithmName.SHA256) return 32;
            if (hash == HashAlgorithmName.SHA384) return 48;
            if (hash == HashAlgorithmName.SHA512) return 64;
            return 32;
        }

        private static byte[] BuildSuiteId(HpkeSuite suite)
        {
            byte[] id = new byte[10];
            id[0] = (byte)'H';
            id[1] = (byte)'P';
            id[2] = (byte)'K';
            id[3] = (byte)'E';
            id[4] = (byte)(suite.KemId >> 8);
            id[5] = (byte)suite.KemId;
            id[6] = (byte)(suite.KdfId >> 8);
            id[7] = (byte)suite.KdfId;
            id[8] = (byte)(suite.AeadId >> 8);
            id[9] = (byte)suite.AeadId;
            return id;
        }
    }
}
