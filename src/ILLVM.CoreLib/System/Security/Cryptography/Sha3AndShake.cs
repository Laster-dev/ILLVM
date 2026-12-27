// Sha3AndShake.cs
#nullable enable

using System.Buffers;
using System.IO;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace System.Security.Cryptography
{
    internal static class Keccak1600
    {
        private const int StateLaneCount = 25;
        private const int StateByteCount = StateLaneCount * sizeof(ulong); // 200
        private const int RoundCount = 24;

        private static readonly ulong[] RoundConstants = new ulong[]
        {
            0x0000000000000001UL, 0x0000000000008082UL, 0x800000000000808AUL, 0x8000000080008000UL,
            0x000000000000808BUL, 0x0000000080000001UL, 0x8000000080008081UL, 0x8000000000008009UL,
            0x000000000000008AUL, 0x0000000000000088UL, 0x0000000080008009UL, 0x000000008000000AUL,
            0x000000008000808BUL, 0x000000000000008BUL, 0x0000000000008089UL, 0x0000000000008003UL,
            0x0000000000008002UL, 0x0000000000000080UL, 0x000000000000800AUL, 0x800000008000000AUL,
            0x8000000080008081UL, 0x8000000000008080UL, 0x0000000080000001UL, 0x8000000080008008UL
        };

        private static readonly int[] RhoOffsets = new int[]
        {
            0,  1, 62, 28, 27,
           36, 44,  6, 55, 20,
            3, 10, 43, 25, 39,
           41, 45, 15, 21,  8,
           18,  2, 61, 56, 14
        };

        private static readonly int[] PiIndices = new int[]
        {
             0, 10, 20,  5, 15,
            16,  1, 11, 21,  6,
             7, 17,  2, 12, 22,
            23,  8, 18,  3, 13,
            14, 24,  9, 19,  4
        };

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void Permute(Span<ulong> state)
        {
            ReadOnlySpan<ulong> rc = RoundConstants;
            ReadOnlySpan<int> rho = RhoOffsets;
            ReadOnlySpan<int> pi = PiIndices;

            Span<ulong> c = stackalloc ulong[5];
            Span<ulong> d = stackalloc ulong[5];
            Span<ulong> b = stackalloc ulong[StateLaneCount];

            for (int round = 0; round < RoundCount; round++)
            {
                // Theta
                for (int x = 0; x < 5; x++)
                {
                    c[x] = state[x] ^ state[x + 5] ^ state[x + 10] ^ state[x + 15] ^ state[x + 20];
                }

                for (int x = 0; x < 5; x++)
                {
                    d[x] = c[(x + 4) % 5] ^ BitOperations.RotateLeft(c[(x + 1) % 5], 1);
                }

                for (int i = 0; i < StateLaneCount; i++)
                {
                    state[i] ^= d[i % 5];
                }

                // Rho and Pi
                for (int i = 0; i < StateLaneCount; i++)
                {
                    b[pi[i]] = BitOperations.RotateLeft(state[i], rho[i]);
                }

                // Chi
                for (int y = 0; y < 25; y += 5)
                {
                    ulong b0 = b[y];
                    ulong b1 = b[y + 1];
                    ulong b2 = b[y + 2];
                    ulong b3 = b[y + 3];
                    ulong b4 = b[y + 4];

                    state[y]     = b0 ^ ((~b1) & b2);
                    state[y + 1] = b1 ^ ((~b2) & b3);
                    state[y + 2] = b2 ^ ((~b3) & b4);
                    state[y + 3] = b3 ^ ((~b4) & b0);
                    state[y + 4] = b4 ^ ((~b0) & b1);
                }

                // Iota
                state[0] ^= rc[round];
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void AbsorbBlock(Span<ulong> state, ReadOnlySpan<byte> block, int rateBytes)
        {
            int lanes = rateBytes >> 3;
            ReadOnlySpan<ulong> blockLanes = MemoryMarshal.Cast<byte, ulong>(block[..(lanes * sizeof(ulong))]);
            for (int i = 0; i < lanes; i++)
            {
                state[i] ^= BitConverter.IsLittleEndian
                    ? blockLanes[i]
                    : BinaryPrimitivesReverseEndianness(blockLanes[i]);
            }

            int remainderStart = lanes * sizeof(ulong);
            for (int i = remainderStart; i < rateBytes; i++)
            {
                int laneIndex = i >> 3;
                int shift = (i & 7) << 3;
                state[laneIndex] ^= (ulong)block[i] << shift;
            }

            Permute(state);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void ExtractBlock(ReadOnlySpan<ulong> state, Span<byte> destination, int rateBytes)
        {
            int toCopy = Math.Min(destination.Length, rateBytes);
            int fullLanes = toCopy >> 3;

            if (BitConverter.IsLittleEndian && fullLanes > 0)
            {
                ReadOnlySpan<ulong> stateLanes = state[..fullLanes];
                MemoryMarshal.AsBytes(stateLanes).CopyTo(destination);
            }
            else
            {
                for (int i = 0; i < fullLanes; i++)
                {
                    ulong v = state[i];
                    int offset = i * sizeof(ulong);
                    destination[offset]     = (byte)v;
                    destination[offset + 1] = (byte)(v >> 8);
                    destination[offset + 2] = (byte)(v >> 16);
                    destination[offset + 3] = (byte)(v >> 24);
                    destination[offset + 4] = (byte)(v >> 32);
                    destination[offset + 5] = (byte)(v >> 40);
                    destination[offset + 6] = (byte)(v >> 48);
                    destination[offset + 7] = (byte)(v >> 56);
                }
            }

            int remainderStart = fullLanes * sizeof(ulong);
            for (int i = remainderStart; i < toCopy; i++)
            {
                int laneIndex = i >> 3;
                int shift = (i & 7) << 3;
                destination[i] = (byte)(state[laneIndex] >> shift);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong BinaryPrimitivesReverseEndianness(ulong value)
        {
            return ((value & 0x00000000000000FFUL) << 56) |
                   ((value & 0x000000000000FF00UL) << 40) |
                   ((value & 0x0000000000FF0000UL) << 24) |
                   ((value & 0x00000000FF000000UL) << 8)  |
                   ((value & 0x000000FF00000000UL) >> 8)  |
                   ((value & 0x0000FF0000000000UL) >> 24) |
                   ((value & 0x00FF000000000000UL) >> 40) |
                   ((value & 0xFF00000000000000UL) >> 56);
        }

        internal static void SpongeHash(
            ReadOnlySpan<byte> source,
            Span<byte> destination,
            int rateBytes,
            byte domainSeparator)
        {
            Span<ulong> state = stackalloc ulong[StateLaneCount];
            state.Clear();

            Span<byte> block = stackalloc byte[StateByteCount];

            int offset = 0;
            while (source.Length - offset >= rateBytes)
            {
                AbsorbBlock(state, source.Slice(offset, rateBytes), rateBytes);
                offset += rateBytes;
            }

            int remaining = source.Length - offset;
            block[..rateBytes].Clear();
            if (remaining > 0)
            {
                source.Slice(offset, remaining).CopyTo(block);
            }

            block[remaining] ^= domainSeparator;
            block[rateBytes - 1] ^= 0x80;

            AbsorbBlock(state, block[..rateBytes], rateBytes);

            int outOffset = 0;
            while (outOffset < destination.Length)
            {
                int chunk = Math.Min(destination.Length - outOffset, rateBytes);
                ExtractBlock(state, block[..rateBytes], rateBytes);
                block[..chunk].CopyTo(destination.Slice(outOffset, chunk));
                outOffset += chunk;

                if (outOffset < destination.Length)
                {
                    Permute(state);
                }
            }

            state.Clear();
            block.Clear();
        }
    }

    internal struct KeccakSpongeState
    {
        private ulong[] _state;
        private byte[] _buffer;
        private int _bufferCount;
        private readonly int _rateBytes;
        private readonly byte _domainSeparator;
        private bool _squeezed;
        private int _squeezeOffset;

        public KeccakSpongeState(int rateBytes, byte domainSeparator)
        {
            _state = new ulong[25];
            _buffer = new byte[rateBytes];
            _bufferCount = 0;
            _rateBytes = rateBytes;
            _domainSeparator = domainSeparator;
            _squeezed = false;
            _squeezeOffset = 0;
        }

        private KeccakSpongeState(ulong[] state, byte[] buffer, int bufferCount, int rateBytes, byte domainSeparator, bool squeezed, int squeezeOffset)
        {
            _state = state;
            _buffer = buffer;
            _bufferCount = bufferCount;
            _rateBytes = rateBytes;
            _domainSeparator = domainSeparator;
            _squeezed = squeezed;
            _squeezeOffset = squeezeOffset;
        }

        public readonly KeccakSpongeState Clone()
        {
            ulong[] stateCopy = new ulong[_state.Length];
            Array.Copy(_state, stateCopy, _state.Length);
            byte[] bufferCopy = new byte[_buffer.Length];
            Array.Copy(_buffer, bufferCopy, _buffer.Length);
            return new KeccakSpongeState(stateCopy, bufferCopy, _bufferCount, _rateBytes, _domainSeparator, _squeezed, _squeezeOffset);
        }

        public void Reset()
        {
            Array.Clear(_state);
            Array.Clear(_buffer);
            _bufferCount = 0;
            _squeezed = false;
            _squeezeOffset = 0;
        }

        public void AppendData(ReadOnlySpan<byte> source)
        {
            if (_squeezed)
            {
                throw new InvalidOperationException("Cannot append data after squeezing has started.");
            }

            if (source.IsEmpty)
            {
                return;
            }

            int rate = _rateBytes;
            int offset = 0;

            if (_bufferCount > 0)
            {
                int needed = rate - _bufferCount;
                if (source.Length < needed)
                {
                    source.CopyTo(_buffer.AsSpan(_bufferCount));
                    _bufferCount += source.Length;
                    return;
                }

                source[..needed].CopyTo(_buffer.AsSpan(_bufferCount));
                Keccak1600.AbsorbBlock(_state, _buffer.AsSpan(0, rate), rate);
                _bufferCount = 0;
                offset += needed;
            }

            while (source.Length - offset >= rate)
            {
                Keccak1600.AbsorbBlock(_state, source.Slice(offset, rate), rate);
                offset += rate;
            }

            int remaining = source.Length - offset;
            if (remaining > 0)
            {
                source.Slice(offset, remaining).CopyTo(_buffer);
                _bufferCount = remaining;
            }
        }

        public void FinalizeAndSqueeze(Span<byte> destination)
        {
            int rate = _rateBytes;

            if (!_squeezed)
            {
                Span<byte> block = stackalloc byte[200];
                block[..rate].Clear();
                if (_bufferCount > 0)
                {
                    _buffer.AsSpan(0, _bufferCount).CopyTo(block);
                }

                block[_bufferCount] ^= _domainSeparator;
                block[rate - 1] ^= 0x80;

                Keccak1600.AbsorbBlock(_state, block[..rate], rate);
                _bufferCount = 0;
                _squeezed = true;
                _squeezeOffset = 0;
                Keccak1600.ExtractBlock(_state, _buffer.AsSpan(0, rate), rate);
            }

            Span<ulong> workingState = stackalloc ulong[25];
            _state.AsSpan().CopyTo(workingState);

            Span<byte> outBlock = stackalloc byte[200];
            int outOffset = 0;
            while (outOffset < destination.Length)
            {
                int chunk = Math.Min(destination.Length - outOffset, rate);
                Keccak1600.ExtractBlock(workingState, outBlock[..rate], rate);
                outBlock[..chunk].CopyTo(destination.Slice(outOffset, chunk));
                outOffset += chunk;

                if (outOffset < destination.Length)
                {
                    Keccak1600.Permute(workingState);
                }
            }

            workingState.Clear();
            outBlock.Clear();
        }

        public void Squeeze(Span<byte> destination)
        {
            int rate = _rateBytes;

            if (!_squeezed)
            {
                Span<byte> block = stackalloc byte[200];
                block[..rate].Clear();
                if (_bufferCount > 0)
                {
                    _buffer.AsSpan(0, _bufferCount).CopyTo(block);
                }

                block[_bufferCount] ^= _domainSeparator;
                block[rate - 1] ^= 0x80;

                Keccak1600.AbsorbBlock(_state, block[..rate], rate);
                _bufferCount = 0;
                _squeezed = true;
                _squeezeOffset = 0;
                Keccak1600.ExtractBlock(_state, _buffer.AsSpan(0, rate), rate);
                block.Clear();
            }

            int outOffset = 0;
            while (outOffset < destination.Length)
            {
                if (_squeezeOffset == rate)
                {
                    Keccak1600.Permute(_state);
                    Keccak1600.ExtractBlock(_state, _buffer.AsSpan(0, rate), rate);
                    _squeezeOffset = 0;
                }

                int available = rate - _squeezeOffset;
                int chunk = Math.Min(destination.Length - outOffset, available);
                _buffer.AsSpan(_squeezeOffset, chunk).CopyTo(destination.Slice(outOffset, chunk));
                _squeezeOffset += chunk;
                outOffset += chunk;
            }
        }
    }

    public sealed partial class SHA3_256 : HashAlgorithm
    {
        private const int RateBytes = 136; // (1600 - 512) / 8
        private const int DigestBytes = 32;
        private const byte DomainSeparator = 0x06;

        private KeccakSpongeState _sponge;

        public static bool IsSupported => true;

        public SHA3_256()
        {
            HashSizeValue = DigestBytes * 8;
            _sponge = new KeccakSpongeState(RateBytes, DomainSeparator);
        }

        public new static SHA3_256 Create() => new SHA3_256();

        protected override byte[] ComputeHashCore(ReadOnlySpan<byte> data) => HashData(data);

        public static byte[] HashData(byte[] source)
        {
            ArgumentNullException.ThrowIfNull(source);
            return HashData(source.AsSpan());
        }

        public static byte[] HashData(ReadOnlySpan<byte> source)
        {
            byte[] destination = new byte[DigestBytes];
            Keccak1600.SpongeHash(source, destination, RateBytes, DomainSeparator);
            return destination;
        }

        public static int HashData(ReadOnlySpan<byte> source, Span<byte> destination)
        {
            if (destination.Length < DigestBytes)
            {
                throw new ArgumentException("Destination buffer is too small.", nameof(destination));
            }

            Keccak1600.SpongeHash(source, destination[..DigestBytes], RateBytes, DomainSeparator);
            return DigestBytes;
        }

        public static bool TryHashData(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < DigestBytes)
            {
                bytesWritten = 0;
                return false;
            }

            Keccak1600.SpongeHash(source, destination[..DigestBytes], RateBytes, DomainSeparator);
            bytesWritten = DigestBytes;
            return true;
        }

        public static byte[] HashData(Stream source)
        {
            ArgumentNullException.ThrowIfNull(source);
            using SHA3_256 hasher = new SHA3_256();
            byte[] buffer = ArrayPool<byte>.Shared.Rent(65536);
            try
            {
                int read;
                while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
                {
                    hasher._sponge.AppendData(buffer.AsSpan(0, read));
                }

                byte[] res = new byte[DigestBytes]; hasher._sponge.FinalizeAndSqueeze(res); return res;
            }
            finally
            {
                Array.Clear(buffer, 0, buffer.Length);
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        public static async ValueTask<byte[]> HashDataAsync(Stream source, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            using SHA3_256 hasher = new SHA3_256();
            byte[] buffer = ArrayPool<byte>.Shared.Rent(65536);
            try
            {
                int read;
                while ((read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false)) > 0)
                {
                    hasher._sponge.AppendData(buffer.AsSpan(0, read));
                }

                byte[] res = new byte[DigestBytes]; hasher._sponge.FinalizeAndSqueeze(res); return res;
            }
            finally
            {
                Array.Clear(buffer, 0, buffer.Length);
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }
    }

    public sealed partial class SHA3_384 : HashAlgorithm
    {
        private const int RateBytes = 104; // (1600 - 768) / 8
        private const int DigestBytes = 48;
        private const byte DomainSeparator = 0x06;

        private KeccakSpongeState _sponge;

        public static bool IsSupported => true;

        public SHA3_384()
        {
            HashSizeValue = DigestBytes * 8;
            _sponge = new KeccakSpongeState(RateBytes, DomainSeparator);
        }

        public new static SHA3_384 Create() => new SHA3_384();

        protected override byte[] ComputeHashCore(ReadOnlySpan<byte> data) => HashData(data);

        public static byte[] HashData(byte[] source)
        {
            ArgumentNullException.ThrowIfNull(source);
            return HashData(source.AsSpan());
        }

        public static byte[] HashData(ReadOnlySpan<byte> source)
        {
            byte[] destination = new byte[DigestBytes];
            Keccak1600.SpongeHash(source, destination, RateBytes, DomainSeparator);
            return destination;
        }

        public static int HashData(ReadOnlySpan<byte> source, Span<byte> destination)
        {
            if (destination.Length < DigestBytes)
            {
                throw new ArgumentException("Destination buffer is too small.", nameof(destination));
            }

            Keccak1600.SpongeHash(source, destination[..DigestBytes], RateBytes, DomainSeparator);
            return DigestBytes;
        }

        public static bool TryHashData(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < DigestBytes)
            {
                bytesWritten = 0;
                return false;
            }

            Keccak1600.SpongeHash(source, destination[..DigestBytes], RateBytes, DomainSeparator);
            bytesWritten = DigestBytes;
            return true;
        }

        public static byte[] HashData(Stream source)
        {
            ArgumentNullException.ThrowIfNull(source);
            using SHA3_384 hasher = new SHA3_384();
            byte[] buffer = ArrayPool<byte>.Shared.Rent(65536);
            try
            {
                int read;
                while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
                {
                    hasher._sponge.AppendData(buffer.AsSpan(0, read));
                }

                byte[] res = new byte[DigestBytes]; hasher._sponge.FinalizeAndSqueeze(res); return res;
            }
            finally
            {
                Array.Clear(buffer, 0, buffer.Length);
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        public static async ValueTask<byte[]> HashDataAsync(Stream source, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            using SHA3_384 hasher = new SHA3_384();
            byte[] buffer = ArrayPool<byte>.Shared.Rent(65536);
            try
            {
                int read;
                while ((read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false)) > 0)
                {
                    hasher._sponge.AppendData(buffer.AsSpan(0, read));
                }

                byte[] res = new byte[DigestBytes]; hasher._sponge.FinalizeAndSqueeze(res); return res;
            }
            finally
            {
                Array.Clear(buffer, 0, buffer.Length);
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }
    }

    public sealed partial class SHA3_512 : HashAlgorithm
    {
        private const int RateBytes = 72; // (1600 - 1024) / 8
        private const int DigestBytes = 64;
        private const byte DomainSeparator = 0x06;

        private KeccakSpongeState _sponge;

        public static bool IsSupported => true;

        public SHA3_512()
        {
            HashSizeValue = DigestBytes * 8;
            _sponge = new KeccakSpongeState(RateBytes, DomainSeparator);
        }

        public new static SHA3_512 Create() => new SHA3_512();

        protected override byte[] ComputeHashCore(ReadOnlySpan<byte> data) => HashData(data);

        public static byte[] HashData(byte[] source)
        {
            ArgumentNullException.ThrowIfNull(source);
            return HashData(source.AsSpan());
        }

        public static byte[] HashData(ReadOnlySpan<byte> source)
        {
            byte[] destination = new byte[DigestBytes];
            Keccak1600.SpongeHash(source, destination, RateBytes, DomainSeparator);
            return destination;
        }

        public static int HashData(ReadOnlySpan<byte> source, Span<byte> destination)
        {
            if (destination.Length < DigestBytes)
            {
                throw new ArgumentException("Destination buffer is too small.", nameof(destination));
            }

            Keccak1600.SpongeHash(source, destination[..DigestBytes], RateBytes, DomainSeparator);
            return DigestBytes;
        }

        public static bool TryHashData(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < DigestBytes)
            {
                bytesWritten = 0;
                return false;
            }

            Keccak1600.SpongeHash(source, destination[..DigestBytes], RateBytes, DomainSeparator);
            bytesWritten = DigestBytes;
            return true;
        }

        public static byte[] HashData(Stream source)
        {
            ArgumentNullException.ThrowIfNull(source);
            using SHA3_512 hasher = new SHA3_512();
            byte[] buffer = ArrayPool<byte>.Shared.Rent(65536);
            try
            {
                int read;
                while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
                {
                    hasher._sponge.AppendData(buffer.AsSpan(0, read));
                }

                byte[] res = new byte[DigestBytes]; hasher._sponge.FinalizeAndSqueeze(res); return res;
            }
            finally
            {
                Array.Clear(buffer, 0, buffer.Length);
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        public static async ValueTask<byte[]> HashDataAsync(Stream source, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            using SHA3_512 hasher = new SHA3_512();
            byte[] buffer = ArrayPool<byte>.Shared.Rent(65536);
            try
            {
                int read;
                while ((read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false)) > 0)
                {
                    hasher._sponge.AppendData(buffer.AsSpan(0, read));
                }

                byte[] res = new byte[DigestBytes]; hasher._sponge.FinalizeAndSqueeze(res); return res;
            }
            finally
            {
                Array.Clear(buffer, 0, buffer.Length);
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }
    }

    public sealed partial class Shake128 : IDisposable
    {
        private const int RateBytes = 168; // (1600 - 256) / 8
        private const byte DomainSeparator = 0x1F;

        private KeccakSpongeState _sponge;
        private bool _disposed;

        public static bool IsSupported => true;

        public Shake128()
        {
            _sponge = new KeccakSpongeState(RateBytes, DomainSeparator);
        }

        private Shake128(KeccakSpongeState sponge)
        {
            _sponge = sponge;
        }

        public void AppendData(byte[] source)
        {
            ArgumentNullException.ThrowIfNull(source);
            AppendData(source.AsSpan());
        }

        public void AppendData(ReadOnlySpan<byte> source)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _sponge.AppendData(source);
        }

        public byte[] GetCurrentHash(int outputLength)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(outputLength);
            ObjectDisposedException.ThrowIf(_disposed, this);

            byte[] output = new byte[outputLength];
            _sponge.FinalizeAndSqueeze(output);
            return output;
        }

        public void GetCurrentHash(Span<byte> destination)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _sponge.FinalizeAndSqueeze(destination);
        }

        public byte[] GetHashAndReset(int outputLength)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(outputLength);
            ObjectDisposedException.ThrowIf(_disposed, this);

            byte[] output = new byte[outputLength];
            _sponge.FinalizeAndSqueeze(output);
            _sponge.Reset();
            return output;
        }

        public void GetHashAndReset(Span<byte> destination)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _sponge.FinalizeAndSqueeze(destination);
            _sponge.Reset();
        }

        public void Reset()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _sponge.Reset();
        }

        public static byte[] HashData(byte[] source, int outputLength)
        {
            ArgumentNullException.ThrowIfNull(source);
            return HashData(source.AsSpan(), outputLength);
        }

        public static byte[] HashData(ReadOnlySpan<byte> source, int outputLength)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(outputLength);
            byte[] output = new byte[outputLength];
            Keccak1600.SpongeHash(source, output, RateBytes, DomainSeparator);
            return output;
        }

        public static void HashData(ReadOnlySpan<byte> source, Span<byte> destination)
        {
            Keccak1600.SpongeHash(source, destination, RateBytes, DomainSeparator);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _sponge.Reset();
            _disposed = true;
        }
    }

    public sealed partial class Shake256 : IDisposable
    {
        private const int RateBytes = 136; // (1600 - 512) / 8
        private const byte DomainSeparator = 0x1F;

        private KeccakSpongeState _sponge;
        private bool _disposed;

        public static bool IsSupported => true;

        public Shake256()
        {
            _sponge = new KeccakSpongeState(RateBytes, DomainSeparator);
        }

        private Shake256(KeccakSpongeState sponge)
        {
            _sponge = sponge;
        }

        public void AppendData(byte[] source)
        {
            ArgumentNullException.ThrowIfNull(source);
            AppendData(source.AsSpan());
        }

        public void AppendData(ReadOnlySpan<byte> source)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _sponge.AppendData(source);
        }

        public byte[] GetCurrentHash(int outputLength)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(outputLength);
            ObjectDisposedException.ThrowIf(_disposed, this);

            byte[] output = new byte[outputLength];
            _sponge.FinalizeAndSqueeze(output);
            return output;
        }

        public void GetCurrentHash(Span<byte> destination)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _sponge.FinalizeAndSqueeze(destination);
        }

        public byte[] GetHashAndReset(int outputLength)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(outputLength);
            ObjectDisposedException.ThrowIf(_disposed, this);

            byte[] output = new byte[outputLength];
            _sponge.FinalizeAndSqueeze(output);
            _sponge.Reset();
            return output;
        }

        public void GetHashAndReset(Span<byte> destination)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _sponge.FinalizeAndSqueeze(destination);
            _sponge.Reset();
        }

        public void Reset()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _sponge.Reset();
        }

        public static byte[] HashData(byte[] source, int outputLength)
        {
            ArgumentNullException.ThrowIfNull(source);
            return HashData(source.AsSpan(), outputLength);
        }

        public static byte[] HashData(ReadOnlySpan<byte> source, int outputLength)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(outputLength);
            byte[] output = new byte[outputLength];
            Keccak1600.SpongeHash(source, output, RateBytes, DomainSeparator);
            return output;
        }

        public static void HashData(ReadOnlySpan<byte> source, Span<byte> destination)
        {
            Keccak1600.SpongeHash(source, destination, RateBytes, DomainSeparator);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _sponge.Reset();
            _disposed = true;
        }
    }
}
