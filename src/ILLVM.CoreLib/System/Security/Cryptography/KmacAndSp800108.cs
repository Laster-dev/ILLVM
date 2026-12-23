#nullable enable

using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace System.Security.Cryptography
{
    public sealed partial class SP800108HmacCounterKdf : IDisposable
    {
        private byte[] _key;
        private readonly HashAlgorithmName _hashAlgorithm;
        private readonly int _blockSize;
        private readonly int _digestSize;
        private bool _disposed;

        public SP800108HmacCounterKdf(byte[] key, HashAlgorithmName hashAlgorithm)
            : this(new ReadOnlySpan<byte>(key ?? throw new ArgumentNullException(nameof(key))), hashAlgorithm)
        {
        }

        public SP800108HmacCounterKdf(ReadOnlySpan<byte> key, HashAlgorithmName hashAlgorithm)
        {
            ValidateHashAlgorithm(hashAlgorithm, out _blockSize, out _digestSize);
            _hashAlgorithm = hashAlgorithm;
            _key = new byte[key.Length];
            if (key.Length > 0)
            {
                key.CopyTo(_key);
            }
        }

        public byte[] DeriveKey(byte[] label, byte[] context, int outputLength)
        {
            if (label is null) throw new ArgumentNullException(nameof(label));
            if (context is null) throw new ArgumentNullException(nameof(context));
            return DeriveKey(new ReadOnlySpan<byte>(label), new ReadOnlySpan<byte>(context), outputLength);
        }

        public byte[] DeriveKey(ReadOnlySpan<byte> label, ReadOnlySpan<byte> context, int outputLength)
        {
            if (outputLength < 0) throw new ArgumentOutOfRangeException(nameof(outputLength));
            byte[] output = new byte[outputLength];
            DeriveKey(label, context, output);
            return output;
        }

        public byte[] DeriveKey(ReadOnlySpan<byte> context, int outputLength)
            => DeriveKey(ReadOnlySpan<byte>.Empty, context, outputLength);

        public void DeriveKey(ReadOnlySpan<byte> label, ReadOnlySpan<byte> context, Span<byte> destination)
        {
            ThrowIfDisposed();
            DeriveKeyCore(_key, _hashAlgorithm, _digestSize, label, context, destination);
        }

        public void DeriveKey(ReadOnlySpan<byte> context, Span<byte> destination)
            => DeriveKey(ReadOnlySpan<byte>.Empty, context, destination);

        public static byte[] DeriveBytes(
            byte[] key,
            HashAlgorithmName hashAlgorithm,
            byte[] label,
            byte[] context,
            int outputLength)
        {
            if (key is null) throw new ArgumentNullException(nameof(key));
            if (label is null) throw new ArgumentNullException(nameof(label));
            if (context is null) throw new ArgumentNullException(nameof(context));
            return DeriveBytes(
                new ReadOnlySpan<byte>(key),
                hashAlgorithm,
                new ReadOnlySpan<byte>(label),
                new ReadOnlySpan<byte>(context),
                outputLength);
        }

        public static byte[] DeriveBytes(
            ReadOnlySpan<byte> key,
            HashAlgorithmName hashAlgorithm,
            ReadOnlySpan<byte> label,
            ReadOnlySpan<byte> context,
            int outputLength)
        {
            if (outputLength < 0) throw new ArgumentOutOfRangeException(nameof(outputLength));
            byte[] output = new byte[outputLength];
            DeriveBytes(key, hashAlgorithm, label, context, output);
            return output;
        }

        public static byte[] DeriveBytes(
            ReadOnlySpan<byte> key,
            HashAlgorithmName hashAlgorithm,
            ReadOnlySpan<byte> context,
            int outputLength)
            => DeriveBytes(key, hashAlgorithm, ReadOnlySpan<byte>.Empty, context, outputLength);

        public static void DeriveBytes(
            ReadOnlySpan<byte> key,
            HashAlgorithmName hashAlgorithm,
            ReadOnlySpan<byte> label,
            ReadOnlySpan<byte> context,
            Span<byte> destination)
        {
            ValidateHashAlgorithm(hashAlgorithm, out _, out int digestSize);
            DeriveKeyCore(key, hashAlgorithm, digestSize, label, context, destination);
        }

        public static void DeriveBytes(
            ReadOnlySpan<byte> key,
            HashAlgorithmName hashAlgorithm,
            ReadOnlySpan<byte> context,
            Span<byte> destination)
            => DeriveBytes(key, hashAlgorithm, ReadOnlySpan<byte>.Empty, context, destination);

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            CryptographicOperations.ZeroMemory(_key);
            _key = Array.Empty<byte>();
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(SP800108HmacCounterKdf));
            }
        }

        private static void ValidateHashAlgorithm(HashAlgorithmName hashAlgorithm, out int blockSize, out int digestSize)
        {
            if (string.IsNullOrEmpty(hashAlgorithm.Name))
            {
                throw new ArgumentException("Hash algorithm name cannot be null or empty.", nameof(hashAlgorithm));
            }

            if (hashAlgorithm == HashAlgorithmName.SHA256)
            {
                blockSize = 64;
                digestSize = 32;
                return;
            }
            if (hashAlgorithm == HashAlgorithmName.SHA384)
            {
                blockSize = 128;
                digestSize = 48;
                return;
            }
            if (hashAlgorithm == HashAlgorithmName.SHA512)
            {
                blockSize = 128;
                digestSize = 64;
                return;
            }
            if (hashAlgorithm == HashAlgorithmName.SHA1)
            {
                blockSize = 64;
                digestSize = 20;
                return;
            }

            throw new CryptographicException($"Unsupported hash algorithm '{hashAlgorithm.Name}' for SP800-108 KDF.");
        }

        private static void DeriveKeyCore(
            ReadOnlySpan<byte> key,
            HashAlgorithmName hashAlgorithm,
            int digestSize,
            ReadOnlySpan<byte> label,
            ReadOnlySpan<byte> context,
            Span<byte> destination)
        {
            if (destination.IsEmpty)
            {
                return;
            }

            // SP 800-108 counter mode: K(i) = PRF(KI, [i]_2 || Label || 0x00 || Context || [L]_2)
            int fixedInputLength = 4 + label.Length + 1 + context.Length + 4;
            byte[] inputBuffer = new byte[fixedInputLength];
            Span<byte> inputSpan = inputBuffer;

            label.CopyTo(inputSpan.Slice(4));
            inputSpan[4 + label.Length] = 0x00;
            context.CopyTo(inputSpan.Slice(4 + label.Length + 1));

            uint outputBits = (uint)destination.Length * 8u;
            WriteBigEndianUInt32(inputSpan.Slice(fixedInputLength - 4), outputBits);

            byte[] blockBuffer = new byte[digestSize];
            uint counter = 1;
            int offset = 0;

            while (offset < destination.Length)
            {
                if (counter == 0)
                {
                    throw new CryptographicException("SP800-108 KDF counter overflow.");
                }

                WriteBigEndianUInt32(inputSpan.Slice(0, 4), counter);
                CryptographicOperations.HmacData(hashAlgorithm, key, inputSpan, blockBuffer);

                int toCopy = destination.Length - offset;
                if (toCopy > digestSize)
                {
                    toCopy = digestSize;
                }

                blockBuffer.AsSpan(0, toCopy).CopyTo(destination.Slice(offset));
                offset += toCopy;
                counter++;
            }

            CryptographicOperations.ZeroMemory(inputBuffer);
            CryptographicOperations.ZeroMemory(blockBuffer);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void WriteBigEndianUInt32(Span<byte> dst, uint value)
        {
            dst[0] = (byte)(value >> 24);
            dst[1] = (byte)(value >> 16);
            dst[2] = (byte)(value >> 8);
            dst[3] = (byte)value;
        }
    }

}