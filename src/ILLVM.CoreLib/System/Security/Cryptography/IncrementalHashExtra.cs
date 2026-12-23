// System/Security/Cryptography/IncrementalHashExtra.cs
#nullable enable

using System.Buffers;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace System.Security.Cryptography
{
    public sealed partial class IncrementalHash : IDisposable
    {
        private readonly HashAlgorithmName _algorithmName;
        private readonly byte[]? _hmacKey;
        private byte[]? _buffer;
        private int _bufferLength;
        private readonly bool _disposed = false;

        public HashAlgorithmName AlgorithmName
        {
            get
            {
                ThrowIfDisposed();
                return _algorithmName;
            }
        }

        public int HashLengthInBytes
        {
            get
            {
                ThrowIfDisposed();
                return GetHashLength(_algorithmName);
            }
        }

        public static IncrementalHash CreateHMAC(HashAlgorithmName hashAlgorithm, byte[] key)
        {
            ArgumentNullException.ThrowIfNull(key);
            return CreateHMAC(hashAlgorithm, new ReadOnlySpan<byte>(key));
        }

        public static IncrementalHash CreateHMAC(HashAlgorithmName hashAlgorithm, ReadOnlySpan<byte> key)
        {
            ValidateAlgorithm(hashAlgorithm);
            byte[]? keyCopy = key.IsEmpty ? Array.Empty<byte>() : key.ToArray();
            return new IncrementalHash(hashAlgorithm, keyCopy);
        }

        public IncrementalHash Clone()
        {
            ThrowIfDisposed();
            var clone = new IncrementalHash(_algorithmName, _hmacKey is null ? null : (byte[])_hmacKey.Clone());
            if (_bufferLength > 0 && _buffer is not null)
            {
                clone._buffer = new byte[_bufferLength];
                Buffer.BlockCopy(_buffer, 0, clone._buffer, 0, _bufferLength);
                clone._bufferLength = _bufferLength;
            }
            return clone;
        }

        public byte[] GetCurrentHash()
        {
            ThrowIfDisposed();
            int len = GetHashLength(_algorithmName);
            byte[] result = new byte[len];
            ComputeHashInto(result, reset: false);
            return result;
        }

        public int GetCurrentHash(Span<byte> destination)
        {
            ThrowIfDisposed();
            int len = GetHashLength(_algorithmName);
            if (destination.Length < len)
            {
                throw new ArgumentException("Destination span is too short.", nameof(destination));
            }
            ComputeHashInto(destination, reset: false);
            return len;
        }

        public bool TryGetCurrentHash(Span<byte> destination, out int bytesWritten)
        {
            ThrowIfDisposed();
            int len = GetHashLength(_algorithmName);
            if (destination.Length < len)
            {
                bytesWritten = 0;
                return false;
            }
            ComputeHashInto(destination, reset: false);
            bytesWritten = len;
            return true;
        }

        public int GetHashAndReset(Span<byte> destination)
        {
            ThrowIfDisposed();
            int len = GetHashLength(_algorithmName);
            if (destination.Length < len)
            {
                throw new ArgumentException("Destination span is too short.", nameof(destination));
            }
            ComputeHashInto(destination, reset: true);
            return len;
        }

        public bool TryGetHashAndReset(Span<byte> destination, out int bytesWritten)
        {
            ThrowIfDisposed();
            int len = GetHashLength(_algorithmName);
            if (destination.Length < len)
            {
                bytesWritten = 0;
                return false;
            }
            ComputeHashInto(destination, reset: true);
            bytesWritten = len;
            return true;
        }

        public bool VerifyCurrentHash(ReadOnlySpan<byte> hash)
        {
            ThrowIfDisposed();
            int len = GetHashLength(_algorithmName);
            if (hash.Length != len)
            {
                return false;
            }
            Span<byte> actual = len <= 64 ? stackalloc byte[len] : new byte[len];
            ComputeHashInto(actual, reset: false);
            return CryptographicOperations.FixedTimeEquals(actual, hash);
        }

        public bool VerifyCurrentHash(byte[] hash)
        {
            ArgumentNullException.ThrowIfNull(hash);
            return VerifyCurrentHash(new ReadOnlySpan<byte>(hash));
        }

        public bool VerifyHashAndReset(ReadOnlySpan<byte> hash)
        {
            ThrowIfDisposed();
            int len = GetHashLength(_algorithmName);
            if (hash.Length != len)
            {
                ResetBuffer();
                return false;
            }
            Span<byte> actual = len <= 64 ? stackalloc byte[len] : new byte[len];
            ComputeHashInto(actual, reset: true);
            return CryptographicOperations.FixedTimeEquals(actual, hash);
        }

        public bool VerifyHashAndReset(byte[] hash)
        {
            ArgumentNullException.ThrowIfNull(hash);
            return VerifyHashAndReset(new ReadOnlySpan<byte>(hash));
        }

        private IncrementalHash(HashAlgorithmName algorithmName, byte[]? hmacKey)
        {
            _algorithmName = algorithmName;
            _hmacKey = hmacKey;
        }

        private void ThrowIfDisposed()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
        }

        private void ResetBuffer()
        {
            if (_buffer is not null && _bufferLength > 0)
            {
                Array.Clear(_buffer, 0, _bufferLength);
            }
            _bufferLength = 0;
        }

        private void ComputeHashInto(Span<byte> destination, bool reset)
        {
            ReadOnlySpan<byte> source = _buffer is null || _bufferLength == 0
                ? ReadOnlySpan<byte>.Empty
                : new ReadOnlySpan<byte>(_buffer, 0, _bufferLength);

            int written;
            if (_hmacKey is not null)
            {
                written = CryptographicOperations.HmacData(_algorithmName, _hmacKey, source, destination);
            }
            else
            {
                written = CryptographicOperations.HashData(_algorithmName, source, destination);
            }

            if (reset)
            {
                ResetBuffer();
            }

            if (written != destination.Length && destination.Length > written)
            {
                destination.Slice(written).Clear();
            }
        }

        private static void ValidateAlgorithm(HashAlgorithmName name)
        {
            if (string.IsNullOrEmpty(name.Name))
            {
                throw new ArgumentException("Hash algorithm name cannot be null or empty.", nameof(name));
            }
            _ = GetHashLength(name);
        }

        private static int GetHashLength(HashAlgorithmName name)
        {
            string? n = name.Name;
            if (n == "MD5") return 16;
            if (n == "SHA1") return 20;
            if (n == "SHA256") return 32;
            if (n == "SHA3_256") return 32;
            if (n == "SHA384") return 48;
            if (n == "SHA3_384") return 48;
            if (n == "SHA512") return 64;
            if (n == "SHA3_512") return 64;
            throw new CryptographicException($"'{n}' is not a known hash algorithm.");
        }
    }
}