// HpkeAndSp800108.cs
#nullable enable

using System;
using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;

namespace ILLVM.CoreLib.Security.Cryptography
{
    public enum HpkeAead : ushort
    {
        AesGcm128 = 1,
        AesGcm256 = 2,
        ChaCha20Poly1305 = 3,
        ExportOnly = 65535
    }

    public enum HpkeKdf : ushort
    {
        HkdfSha256 = 1,
        HkdfSha384 = 2,
        HkdfSha512 = 3
    }

    public enum HpkeKem : ushort
    {
        DhkemP256HkdfSha256 = 16,
        DhkemP384HkdfSha384 = 17,
        DhkemP521HkdfSha512 = 18,
        DhkemX25519HkdfSha256 = 32
    }

    public sealed class HpkeSuite : IEquatable<HpkeSuite>
    {
        public HpkeSuite(HpkeKem kem, HpkeKdf kdf, HpkeAead aead)
        {
            ValidateKem(kem);
            ValidateKdf(kdf);
            ValidateAead(aead);

            Kem = kem;
            Kdf = kdf;
            Aead = aead;
        }

        public HpkeKem Kem { get; }
        public HpkeKdf Kdf { get; }
        public HpkeAead Aead { get; }

        public static bool IsSupported => true;

        public int AeadKeyLength => Aead switch
        {
            HpkeAead.AesGcm128 => 16,
            HpkeAead.AesGcm256 => 32,
            HpkeAead.ChaCha20Poly1305 => 32,
            HpkeAead.ExportOnly => 0,
            _ => throw new ArgumentOutOfRangeException(nameof(Aead))
        };

        public int AeadNonceLength => Aead switch
        {
            HpkeAead.AesGcm128 => 12,
            HpkeAead.AesGcm256 => 12,
            HpkeAead.ChaCha20Poly1305 => 12,
            HpkeAead.ExportOnly => 0,
            _ => throw new ArgumentOutOfRangeException(nameof(Aead))
        };

        public int AeadTagLength => Aead switch
        {
            HpkeAead.AesGcm128 => 16,
            HpkeAead.AesGcm256 => 16,
            HpkeAead.ChaCha20Poly1305 => 16,
            HpkeAead.ExportOnly => 0,
            _ => throw new ArgumentOutOfRangeException(nameof(Aead))
        };

        public int KdfExtractLength => Kdf switch
        {
            HpkeKdf.HkdfSha256 => 32,
            HpkeKdf.HkdfSha384 => 48,
            HpkeKdf.HkdfSha512 => 64,
            _ => throw new ArgumentOutOfRangeException(nameof(Kdf))
        };

        public int KemEncapsulatedLength => Kem switch
        {
            HpkeKem.DhkemP256HkdfSha256 => 65,
            HpkeKem.DhkemP384HkdfSha384 => 97,
            HpkeKem.DhkemP521HkdfSha512 => 133,
            HpkeKem.DhkemX25519HkdfSha256 => 32,
            _ => throw new ArgumentOutOfRangeException(nameof(Kem))
        };

        public int KemSecretLength => Kem switch
        {
            HpkeKem.DhkemP256HkdfSha256 => 32,
            HpkeKem.DhkemP384HkdfSha384 => 48,
            HpkeKem.DhkemP521HkdfSha512 => 66,
            HpkeKem.DhkemX25519HkdfSha256 => 32,
            _ => throw new ArgumentOutOfRangeException(nameof(Kem))
        };

        public bool Equals(HpkeSuite? other) =>
            other is not null &&
            Kem == other.Kem &&
            Kdf == other.Kdf &&
            Aead == other.Aead;

        public override bool Equals(object? obj) => obj is HpkeSuite other && Equals(other);

        public override int GetHashCode() => HashCode.Combine((ushort)Kem, (ushort)Kdf, (ushort)Aead);

        public override string ToString() =>
            string.Create(
                CultureInfo.InvariantCulture,
                $"HpkeSuite(Kem={Kem}, Kdf={Kdf}, Aead={Aead})");

        public static bool operator ==(HpkeSuite? left, HpkeSuite? right) =>
            left is null ? right is null : left.Equals(right);

        public static bool operator !=(HpkeSuite? left, HpkeSuite? right) => !(left == right);

        private static void ValidateKem(HpkeKem kem)
        {
            switch (kem)
            {
                case HpkeKem.DhkemP256HkdfSha256:
                case HpkeKem.DhkemP384HkdfSha384:
                case HpkeKem.DhkemP521HkdfSha512:
                case HpkeKem.DhkemX25519HkdfSha256:
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kem), kem, "Unsupported HPKE KEM.");
            }
        }

        private static void ValidateKdf(HpkeKdf kdf)
        {
            switch (kdf)
            {
                case HpkeKdf.HkdfSha256:
                case HpkeKdf.HkdfSha384:
                case HpkeKdf.HkdfSha512:
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kdf), kdf, "Unsupported HPKE KDF.");
            }
        }

        private static void ValidateAead(HpkeAead aead)
        {
            switch (aead)
            {
                case HpkeAead.AesGcm128:
                case HpkeAead.AesGcm256:
                case HpkeAead.ChaCha20Poly1305:
                case HpkeAead.ExportOnly:
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(aead), aead, "Unsupported HPKE AEAD.");
            }
        }
    }

    public sealed class SP800108HmacCounterKdf : IDisposable
    {
        private readonly KeyedHashAlgorithm _hmac;
        private readonly int _hashSizeBytes;
        private bool _disposed;

        public SP800108HmacCounterKdf(HashAlgorithmName hashAlgorithm, ReadOnlySpan<byte> key)
        {
            _hmac = CreateHmac(hashAlgorithm, key, out _hashSizeBytes);
        }

        public SP800108HmacCounterKdf(HashAlgorithmName hashAlgorithm, byte[] key)
        {
            ArgumentNullException.ThrowIfNull(key);
            _hmac = CreateHmac(hashAlgorithm, key.AsSpan(), out _hashSizeBytes);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _hmac.Dispose();
        }

        public byte[] DeriveKey(ReadOnlySpan<byte> label, ReadOnlySpan<byte> context, int length)
        {
            ThrowIfDisposed();
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);

            byte[] result = new byte[length];
            DeriveBytesCore(_hmac, _hashSizeBytes, label, context, result);
            return result;
        }

        public void DeriveBytes(ReadOnlySpan<byte> label, ReadOnlySpan<byte> context, Span<byte> destination)
        {
            ThrowIfDisposed();
            if (destination.IsEmpty)
            {
                throw new ArgumentException("Destination span must not be empty.", nameof(destination));
            }

            DeriveBytesCore(_hmac, _hashSizeBytes, label, context, destination);
        }

        public static byte[] DeriveKey(
            HashAlgorithmName hashAlgorithm,
            ReadOnlySpan<byte> key,
            ReadOnlySpan<byte> label,
            ReadOnlySpan<byte> context,
            int length)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);

            using SP800108HmacCounterKdf kdf = new(hashAlgorithm, key);
            byte[] result = new byte[length];
            DeriveBytesCore(kdf._hmac, kdf._hashSizeBytes, label, context, result);
            return result;
        }

        public static byte[] DeriveKey(
            HashAlgorithmName hashAlgorithm,
            byte[] key,
            byte[] label,
            byte[] context,
            int length)
        {
            ArgumentNullException.ThrowIfNull(key);
            ArgumentNullException.ThrowIfNull(label);
            ArgumentNullException.ThrowIfNull(context);

            return DeriveKey(hashAlgorithm, key.AsSpan(), label.AsSpan(), context.AsSpan(), length);
        }

        public static void DeriveBytes(
            HashAlgorithmName hashAlgorithm,
            ReadOnlySpan<byte> key,
            ReadOnlySpan<byte> label,
            ReadOnlySpan<byte> context,
            Span<byte> destination)
        {
            if (destination.IsEmpty)
            {
                throw new ArgumentException("Destination span must not be empty.", nameof(destination));
            }

            using SP800108HmacCounterKdf kdf = new(hashAlgorithm, key);
            DeriveBytesCore(kdf._hmac, kdf._hashSizeBytes, label, context, destination);
        }

        private void ThrowIfDisposed()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
        }

        private static KeyedHashAlgorithm CreateHmac(
            HashAlgorithmName hashAlgorithm,
            ReadOnlySpan<byte> key,
            out int hashSizeBytes)
        {
            byte[] keyCopy = key.ToArray();
            try
            {
                if (hashAlgorithm == HashAlgorithmName.SHA256)
                {
                    hashSizeBytes = 32;
                    return new HMACSHA256(keyCopy);
                }

                if (hashAlgorithm == HashAlgorithmName.SHA384)
                {
                    hashSizeBytes = 48;
                    return new HMACSHA384(keyCopy);
                }

                if (hashAlgorithm == HashAlgorithmName.SHA512)
                {
                    hashSizeBytes = 64;
                    return new HMACSHA512(keyCopy);
                }

                throw new CryptographicException(
                    $"Unsupported hash algorithm '{hashAlgorithm.Name}' for SP 800-108 HMAC counter KDF.");
            }
            finally
            {
                CryptographicOperations.ZeroMemory(keyCopy);
            }
        }

        private static void DeriveBytesCore(
            KeyedHashAlgorithm hmac,
            int hashSizeBytes,
            ReadOnlySpan<byte> label,
            ReadOnlySpan<byte> context,
            Span<byte> destination)
        {
            // NIST SP 800-108 Section 4.1 (Counter Mode):
            // K(i) = PRF(KI, [i]_2 || Label || 0x00 || Context || [L]_2)
            const int CounterSize = 4;
            const int SeparatorSize = 1;
            const int LengthSize = 4;

            long totalInputLength = (long)CounterSize + label.Length + SeparatorSize + context.Length + LengthSize;
            uint counter = 1;
            int written = 0;

            Span<byte> blockBuf = stackalloc byte[64];
            byte[]? rentedInput = null;
            Span<byte> input = totalInputLength <= 1024
                ? stackalloc byte[(int)totalInputLength]
                : (rentedInput = new byte[(int)totalInputLength]);

            try
            {
                int offset = 0;
                offset += CounterSize; // Counter written per iteration
                label.CopyTo(input.Slice(offset));
                offset += label.Length;
                input[offset++] = 0x00;
                context.CopyTo(input.Slice(offset));
                offset += context.Length;

                long outputBits = (long)destination.Length * 8L;
                uint lField = outputBits > uint.MaxValue ? uint.MaxValue : (uint)outputBits;
                BinaryPrimitives.WriteUInt32BigEndian(input.Slice(offset, LengthSize), lField);

                while (written < destination.Length)
                {
                    if (counter == 0)
                    {
                        throw new CryptographicException("SP 800-108 counter overflow.");
                    }

                    BinaryPrimitives.WriteUInt32BigEndian(input.Slice(0, CounterSize), counter);
                    counter++;

                    int computedLength;
                    if (hmac is HMACSHA256 h256 && h256.TryComputeHash(input, blockBuf, out computedLength))
                    {
                        // Fast path without allocation
                    }
                    else if (hmac is HMACSHA384 h384 && h384.TryComputeHash(input, blockBuf, out computedLength))
                    {
                        // Fast path without allocation
                    }
                    else if (hmac is HMACSHA512 h512 && h512.TryComputeHash(input, blockBuf, out computedLength))
                    {
                        // Fast path without allocation
                    }
                    else
                    {
                        byte[] digest = hmac.ComputeHash(input.ToArray());
                        computedLength = digest.Length;
                        digest.AsSpan().CopyTo(blockBuf);
                        CryptographicOperations.ZeroMemory(digest);
                    }

                    int toCopy = Math.Min(computedLength, destination.Length - written);
                    blockBuf.Slice(0, toCopy).CopyTo(destination.Slice(written, toCopy));
                    written += toCopy;
                }
            }
            finally
            {
                CryptographicOperations.ZeroMemory(blockBuf.Slice(0, hashSizeBytes));
                if (rentedInput is not null)
                {
                    CryptographicOperations.ZeroMemory(rentedInput);
                }
            }
        }
    }
}
