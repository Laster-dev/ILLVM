// AeadAlgorithms.cs
#nullable enable

using System;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace System.Security.Cryptography
{
    public sealed partial class ChaCha20Poly1305 : IDisposable
    {
        private const int KeySize = 32;
        private const int NonceSize = 12;
        private const int TagSize = 16;

        private byte[] _key;
        private bool _disposed;

        public static bool IsSupported => true;

        public ChaCha20Poly1305(ReadOnlySpan<byte> key)
        {
            if (key.Length != KeySize)
                throw new ArgumentException("ChaCha20-Poly1305 key must be 32 bytes.", nameof(key));

            _key = new byte[KeySize];
            key.CopyTo(_key);
        }

        public ChaCha20Poly1305(byte[] key)
            : this(key is null ? throw new ArgumentNullException(nameof(key)) : new ReadOnlySpan<byte>(key))
        {
        }

        public void Encrypt(ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> plaintext, Span<byte> ciphertext, Span<byte> tag)
            => Encrypt(nonce, plaintext, ciphertext, tag, ReadOnlySpan<byte>.Empty);

        public void Encrypt(ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> plaintext, Span<byte> ciphertext, Span<byte> tag, ReadOnlySpan<byte> associatedData)
        {
            ThrowIfDisposed();
            ValidateLengths(nonce, plaintext, ciphertext, tag);

            Span<byte> polyKey = stackalloc byte[32];
            try
            {
                ChaCha20Block(_key, 0, nonce, polyKey);
                ChaCha20Xor(_key, 1, nonce, plaintext, ciphertext);
                ComputePoly1305Tag(polyKey, associatedData, ciphertext, tag);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(polyKey);
            }
        }

        public void Decrypt(ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> ciphertext, ReadOnlySpan<byte> tag, Span<byte> plaintext)
            => Decrypt(nonce, ciphertext, tag, plaintext, ReadOnlySpan<byte>.Empty);

        public void Decrypt(ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> ciphertext, ReadOnlySpan<byte> tag, Span<byte> plaintext, ReadOnlySpan<byte> associatedData)
        {
            ThrowIfDisposed();
            ValidateLengths(nonce, ciphertext, plaintext, tag);

            Span<byte> polyKey = stackalloc byte[32];
            Span<byte> computedTag = stackalloc byte[TagSize];
            try
            {
                ChaCha20Block(_key, 0, nonce, polyKey);
                ComputePoly1305Tag(polyKey, associatedData, ciphertext, computedTag);

                if (!CryptographicOperations.FixedTimeEquals(tag, computedTag))
                {
                    plaintext.Clear();
                    throw new CryptographicException("The computed authentication tag did not match the input authentication tag.");
                }

                ChaCha20Xor(_key, 1, nonce, ciphertext, plaintext);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(polyKey);
                CryptographicOperations.ZeroMemory(computedTag);
            }
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                CryptographicOperations.ZeroMemory(_key);
                _disposed = true;
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(ChaCha20Poly1305));
        }

        private static void ValidateLengths(ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> input, ReadOnlySpan<byte> output, ReadOnlySpan<byte> tag)
        {
            if (nonce.Length != NonceSize)
                throw new ArgumentException("ChaCha20-Poly1305 nonce must be 12 bytes.", nameof(nonce));
            if (tag.Length != TagSize)
                throw new ArgumentException("ChaCha20-Poly1305 tag must be 16 bytes.", nameof(tag));
            if (output.Length < input.Length)
                throw new ArgumentException("Output buffer is too small.", nameof(output));
        }

        private static void ChaCha20Xor(ReadOnlySpan<byte> key, uint initialCounter, ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> input, Span<byte> output)
        {
            uint counter = initialCounter;
            int offset = 0;
            Span<byte> block = stackalloc byte[64];

            try
            {
                while (offset < input.Length)
                {
                    ChaCha20Block(key, counter++, nonce, block);
                    int remaining = input.Length - offset;
                    int take = remaining < 64 ? remaining : 64;

                    ReadOnlySpan<byte> src = input.Slice(offset, take);
                    Span<byte> dst = output.Slice(offset, take);
                    for (int i = 0; i < take; i++)
                    {
                        dst[i] = (byte)(src[i] ^ block[i]);
                    }

                    offset += take;
                }
            }
            finally
            {
                CryptographicOperations.ZeroMemory(block);
            }
        }

        private static void ChaCha20Block(ReadOnlySpan<byte> key, uint counter, ReadOnlySpan<byte> nonce, Span<byte> output)
        {
            Span<uint> state = stackalloc uint[16];
            state[0] = 0x61707865u;
            state[1] = 0x3320646eu;
            state[2] = 0x79622d32u;
            state[3] = 0x6b206574u;

            for (int i = 0; i < 8; i++)
            {
                state[4 + i] = BinaryPrimitives.ReadUInt32LittleEndian(key.Slice(i * 4, 4));
            }

            state[12] = counter;
            state[13] = BinaryPrimitives.ReadUInt32LittleEndian(nonce.Slice(0, 4));
            state[14] = BinaryPrimitives.ReadUInt32LittleEndian(nonce.Slice(4, 4));
            state[15] = BinaryPrimitives.ReadUInt32LittleEndian(nonce.Slice(8, 4));

            Span<uint> working = stackalloc uint[16];
            state.CopyTo(working);

            for (int i = 0; i < 10; i++)
            {
                QuarterRound(ref working[0], ref working[4], ref working[8], ref working[12]);
                QuarterRound(ref working[1], ref working[5], ref working[9], ref working[13]);
                QuarterRound(ref working[2], ref working[6], ref working[10], ref working[14]);
                QuarterRound(ref working[3], ref working[7], ref working[11], ref working[15]);

                QuarterRound(ref working[0], ref working[5], ref working[10], ref working[15]);
                QuarterRound(ref working[1], ref working[6], ref working[11], ref working[12]);
                QuarterRound(ref working[2], ref working[7], ref working[8], ref working[13]);
                QuarterRound(ref working[3], ref working[4], ref working[9], ref working[14]);
            }

            for (int i = 0; i < 16; i++)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(output.Slice(i * 4, 4), working[i] + state[i]);
            }

            CryptographicOperations.ZeroMemory(MemoryMarshal.AsBytes(working));
            CryptographicOperations.ZeroMemory(MemoryMarshal.AsBytes(state));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void QuarterRound(ref uint a, ref uint b, ref uint c, ref uint d)
        {
            a += b; d ^= a; d = RotateLeft(d, 16);
            c += d; b ^= c; b = RotateLeft(b, 12);
            a += b; d ^= a; d = RotateLeft(d, 8);
            c += d; b ^= c; b = RotateLeft(b, 7);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static uint RotateLeft(uint value, int offset) => (value << offset) | (value >> (32 - offset));

        private static void ComputePoly1305Tag(ReadOnlySpan<byte> key, ReadOnlySpan<byte> aad, ReadOnlySpan<byte> ciphertext, Span<byte> tag)
        {
            Poly1305State state = default;
            state.Initialize(key);

            if (!aad.IsEmpty)
            {
                state.Update(aad);
                int aadPad = (16 - (aad.Length & 15)) & 15;
                if (aadPad != 0)
                {
                    Span<byte> zeros = stackalloc byte[16];
                    zeros.Clear();
                    state.Update(zeros.Slice(0, aadPad));
                }
            }

            if (!ciphertext.IsEmpty)
            {
                state.Update(ciphertext);
                int ctPad = (16 - (ciphertext.Length & 15)) & 15;
                if (ctPad != 0)
                {
                    Span<byte> zeros = stackalloc byte[16];
                    zeros.Clear();
                    state.Update(zeros.Slice(0, ctPad));
                }
            }

            Span<byte> lengths = stackalloc byte[16];
            BinaryPrimitives.WriteUInt64LittleEndian(lengths.Slice(0, 8), (ulong)aad.Length);
            BinaryPrimitives.WriteUInt64LittleEndian(lengths.Slice(8, 8), (ulong)ciphertext.Length);
            state.Update(lengths);

            state.Finish(tag);
        }

        private struct Poly1305State
        {
            private uint _r0, _r1, _r2, _r3, _r4;
            private uint _s1, _s2, _s3, _s4;
            private uint _h0, _h1, _h2, _h3, _h4;
            private uint _pad0, _pad1, _pad2, _pad3;
            private byte _buffer0, _buffer1, _buffer2, _buffer3, _buffer4, _buffer5, _buffer6, _buffer7,
                         _buffer8, _buffer9, _buffer10, _buffer11, _buffer12, _buffer13, _buffer14, _buffer15;
            private int _bufferUsed;
            private bool _finalized;

            public void Initialize(ReadOnlySpan<byte> key)
            {
                uint t0 = BinaryPrimitives.ReadUInt32LittleEndian(key.Slice(0, 4));
                uint t1 = BinaryPrimitives.ReadUInt32LittleEndian(key.Slice(4, 4));
                uint t2 = BinaryPrimitives.ReadUInt32LittleEndian(key.Slice(8, 4));
                uint t3 = BinaryPrimitives.ReadUInt32LittleEndian(key.Slice(12, 4));

                _r0 = t0 & 0x3ffffffu;
                _r1 = ((t0 >> 26) | (t1 << 6)) & 0x3ffff03u;
                _r2 = ((t1 >> 20) | (t2 << 12)) & 0x3ffc0ffu;
                _r3 = ((t2 >> 14) | (t3 << 18)) & 0x3f03fffu;
                _r4 = (t3 >> 8) & 0x00fffffu;

                _s1 = _r1 * 5;
                _s2 = _r2 * 5;
                _s3 = _r3 * 5;
                _s4 = _r4 * 5;

                _h0 = _h1 = _h2 = _h3 = _h4 = 0;

                _pad0 = BinaryPrimitives.ReadUInt32LittleEndian(key.Slice(16, 4));
                _pad1 = BinaryPrimitives.ReadUInt32LittleEndian(key.Slice(20, 4));
                _pad2 = BinaryPrimitives.ReadUInt32LittleEndian(key.Slice(24, 4));
                _pad3 = BinaryPrimitives.ReadUInt32LittleEndian(key.Slice(28, 4));

                _bufferUsed = 0;
                _finalized = false;
            }

            public void Update(ReadOnlySpan<byte> data)
            {
                int offset = 0;

                if (_bufferUsed > 0)
                {
                    int needed = 16 - _bufferUsed;
                    int take = data.Length < needed ? data.Length : needed;
                    CopyToBuffer(_bufferUsed, data.Slice(0, take));
                    _bufferUsed += take;
                    offset += take;

                    if (_bufferUsed == 16)
                    {
                        Span<byte> block = stackalloc byte[16];
                        ReadBuffer(block);
                        ProcessBlock(block, isFinal: false);
                        _bufferUsed = 0;
                    }
                }

                while (data.Length - offset >= 16)
                {
                    ProcessBlock(data.Slice(offset, 16), isFinal: false);
                    offset += 16;
                }

                if (offset < data.Length)
                {
                    ReadOnlySpan<byte> rem = data.Slice(offset);
                    CopyToBuffer(0, rem);
                    _bufferUsed = rem.Length;
                }
            }

            public void Finish(Span<byte> mac)
            {
                if (_finalized)
                    return;

                if (_bufferUsed > 0)
                {
                    Span<byte> block = stackalloc byte[16];
                    ReadBuffer(block);
                    block.Slice(_bufferUsed).Clear();
                    ProcessBlock(block, isFinal: true);
                    _bufferUsed = 0;
                }

                uint h0 = _h0, h1 = _h1, h2 = _h2, h3 = _h3, h4 = _h4;

                uint c = h1 >> 26; h1 &= 0x3ffffffu; h2 += c;
                c = h2 >> 26; h2 &= 0x3ffffffu; h3 += c;
                c = h3 >> 26; h3 &= 0x3ffffffu; h4 += c;
                c = h4 >> 26; h4 &= 0x3ffffffu; h0 += c * 5;
                c = h0 >> 26; h0 &= 0x3ffffffu; h1 += c;

                uint g0 = h0 + 5; c = g0 >> 26; g0 &= 0x3ffffffu;
                uint g1 = h1 + c; c = g1 >> 26; g1 &= 0x3ffffffu;
                uint g2 = h2 + c; c = g2 >> 26; g2 &= 0x3ffffffu;
                uint g3 = h3 + c; c = g3 >> 26; g3 &= 0x3ffffffu;
                uint g4 = h4 + c - (1u << 26);

                uint mask = (g4 >> 31) - 1;
                g0 &= mask;
                g1 &= mask;
                g2 &= mask;
                g3 &= mask;
                g4 &= mask;
                mask = ~mask;
                h0 = (h0 & mask) | g0;
                h1 = (h1 & mask) | g1;
                h2 = (h2 & mask) | g2;
                h3 = (h3 & mask) | g3;
                h4 = (h4 & mask) | g4;

                h0 = (h0 | (h1 << 26)) & 0xffffffffu;
                h1 = ((h1 >> 6) | (h2 << 20)) & 0xffffffffu;
                h2 = ((h2 >> 12) | (h3 << 14)) & 0xffffffffu;
                h3 = ((h3 >> 18) | (h4 << 8)) & 0xffffffffu;

                ulong f = (ulong)h0 + _pad0; h0 = (uint)f;
                f = (ulong)h1 + _pad1 + (f >> 32); h1 = (uint)f;
                f = (ulong)h2 + _pad2 + (f >> 32); h2 = (uint)f;
                f = (ulong)h3 + _pad3 + (f >> 32); h3 = (uint)f;

                BinaryPrimitives.WriteUInt32LittleEndian(mac.Slice(0, 4), h0);
                BinaryPrimitives.WriteUInt32LittleEndian(mac.Slice(4, 4), h1);
                BinaryPrimitives.WriteUInt32LittleEndian(mac.Slice(8, 4), h2);
                BinaryPrimitives.WriteUInt32LittleEndian(mac.Slice(12, 4), h3);

                _r0 = _r1 = _r2 = _r3 = _r4 = 0;
                _s1 = _s2 = _s3 = _s4 = 0;
                _h0 = _h1 = _h2 = _h3 = _h4 = 0;
                _pad0 = _pad1 = _pad2 = _pad3 = 0;
                _finalized = true;
            }

            private void ProcessBlock(ReadOnlySpan<byte> block, bool isFinal)
            {
                uint hibit = isFinal ? 0u : (1u << 24);

                uint t0 = BinaryPrimitives.ReadUInt32LittleEndian(block.Slice(0, 4));
                uint t1 = BinaryPrimitives.ReadUInt32LittleEndian(block.Slice(4, 4));
                uint t2 = BinaryPrimitives.ReadUInt32LittleEndian(block.Slice(8, 4));
                uint t3 = BinaryPrimitives.ReadUInt32LittleEndian(block.Slice(12, 4));

                _h0 += t0 & 0x3ffffffu;
                _h1 += ((t0 >> 26) | (t1 << 6)) & 0x3ffffffu;
                _h2 += ((t1 >> 20) | (t2 << 12)) & 0x3ffffffu;
                _h3 += ((t2 >> 14) | (t3 << 18)) & 0x3ffffffu;
                _h4 += (t3 >> 8) | hibit;

                ulong d0 = (ulong)_h0 * _r0 + (ulong)_h1 * _s4 + (ulong)_h2 * _s3 + (ulong)_h3 * _s2 + (ulong)_h4 * _s1;
                ulong d1 = (ulong)_h0 * _r1 + (ulong)_h1 * _r0 + (ulong)_h2 * _s4 + (ulong)_h3 * _s3 + (ulong)_h4 * _s2;
                ulong d2 = (ulong)_h0 * _r2 + (ulong)_h1 * _r1 + (ulong)_h2 * _r0 + (ulong)_h3 * _s4 + (ulong)_h4 * _s3;
                ulong d3 = (ulong)_h0 * _r3 + (ulong)_h1 * _r2 + (ulong)_h2 * _r1 + (ulong)_h3 * _r0 + (ulong)_h4 * _s4;
                ulong d4 = (ulong)_h0 * _r4 + (ulong)_h1 * _r3 + (ulong)_h2 * _r2 + (ulong)_h3 * _r1 + (ulong)_h4 * _r0;

                uint c = (uint)(d0 >> 26); _h0 = (uint)d0 & 0x3ffffffu;
                d1 += c; c = (uint)(d1 >> 26); _h1 = (uint)d1 & 0x3ffffffu;
                d2 += c; c = (uint)(d2 >> 26); _h2 = (uint)d2 & 0x3ffffffu;
                d3 += c; c = (uint)(d3 >> 26); _h3 = (uint)d3 & 0x3ffffffu;
                d4 += c; c = (uint)(d4 >> 26); _h4 = (uint)d4 & 0x3ffffffu;
                _h0 += c * 5;
                c = _h0 >> 26; _h0 &= 0x3ffffffu;
                _h1 += c;
            }

            private void CopyToBuffer(int start, ReadOnlySpan<byte> src)
            {
                for (int i = 0; i < src.Length; i++)
                {
                    SetBufferByte(start + i, src[i]);
                }
            }

            private void ReadBuffer(Span<byte> dst)
            {
                for (int i = 0; i < 16; i++)
                {
                    dst[i] = GetBufferByte(i);
                }
            }

            private void SetBufferByte(int index, byte value)
            {
                switch (index)
                {
                    case 0: _buffer0 = value; break;
                    case 1: _buffer1 = value; break;
                    case 2: _buffer2 = value; break;
                    case 3: _buffer3 = value; break;
                    case 4: _buffer4 = value; break;
                    case 5: _buffer5 = value; break;
                    case 6: _buffer6 = value; break;
                    case 7: _buffer7 = value; break;
                    case 8: _buffer8 = value; break;
                    case 9: _buffer9 = value; break;
                    case 10: _buffer10 = value; break;
                    case 11: _buffer11 = value; break;
                    case 12: _buffer12 = value; break;
                    case 13: _buffer13 = value; break;
                    case 14: _buffer14 = value; break;
                    case 15: _buffer15 = value; break;
                }
            }

            private byte GetBufferByte(int index) => index switch
            {
                0 => _buffer0,
                1 => _buffer1,
                2 => _buffer2,
                3 => _buffer3,
                4 => _buffer4,
                5 => _buffer5,
                6 => _buffer6,
                7 => _buffer7,
                8 => _buffer8,
                9 => _buffer9,
                10 => _buffer10,
                11 => _buffer11,
                12 => _buffer12,
                13 => _buffer13,
                14 => _buffer14,
                15 => _buffer15,
                _ => 0,
            };
        }
    }

    public sealed partial class AesCcm : IDisposable
    {
        private const int BlockSize = 16;

        private byte[] _key;
        private readonly int _tagSizeInBytes;
        private bool _disposed;

        public static bool IsSupported => true;

        public static KeySizes NonceByteSizes => new KeySizes(7, 13, 1);

        public static KeySizes TagByteSizes => new KeySizes(4, 16, 2);

        public AesCcm(ReadOnlySpan<byte> key)
            : this(key, 16)
        {
        }

        public AesCcm(byte[] key)
            : this(key is null ? throw new ArgumentNullException(nameof(key)) : new ReadOnlySpan<byte>(key), 16)
        {
        }

        public AesCcm(ReadOnlySpan<byte> key, int tagSizeInBytes)
        {
            if (key.Length != 16 && key.Length != 24 && key.Length != 32)
                throw new ArgumentException("AES key must be 16, 24, or 32 bytes.", nameof(key));
            if (tagSizeInBytes < 4 || tagSizeInBytes > 16 || (tagSizeInBytes & 1) != 0)
                throw new ArgumentOutOfRangeException(nameof(tagSizeInBytes), "AES-CCM tag size must be an even number of bytes from 4 to 16.");

            _key = new byte[key.Length];
            key.CopyTo(_key);
            _tagSizeInBytes = tagSizeInBytes;
        }

        public void Encrypt(ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> plaintext, Span<byte> ciphertext, Span<byte> tag)
            => Encrypt(nonce, plaintext, ciphertext, tag, ReadOnlySpan<byte>.Empty);

        public void Encrypt(ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> plaintext, Span<byte> ciphertext, Span<byte> tag, ReadOnlySpan<byte> associatedData)
        {
            ThrowIfDisposed();
            ValidateArguments(nonce, plaintext, ciphertext, tag);

            using Aes aes = Aes.Create();
            aes.Mode = CipherMode.ECB;
            aes.Padding = PaddingMode.None;
            aes.Key = _key;

            Span<byte> computedTag = stackalloc byte[BlockSize];
            try
            {
                ComputeCbcMac(aes, nonce, associatedData, plaintext, tag.Length, computedTag);
                computedTag.Slice(0, tag.Length).CopyTo(tag);
                CtrCrypt(aes, nonce, plaintext, ciphertext);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(computedTag);
            }
        }

        public void Decrypt(ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> ciphertext, ReadOnlySpan<byte> tag, Span<byte> plaintext)
            => Decrypt(nonce, ciphertext, tag, plaintext, ReadOnlySpan<byte>.Empty);

        public void Decrypt(ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> ciphertext, ReadOnlySpan<byte> tag, Span<byte> plaintext, ReadOnlySpan<byte> associatedData)
        {
            ThrowIfDisposed();
            ValidateArguments(nonce, ciphertext, plaintext, tag);

            using Aes aes = Aes.Create();
            aes.Mode = CipherMode.ECB;
            aes.Padding = PaddingMode.None;
            aes.Key = _key;

            Span<byte> computedTag = stackalloc byte[BlockSize];
            try
            {
                CtrCrypt(aes, nonce, ciphertext, plaintext);
                ComputeCbcMac(aes, nonce, associatedData, plaintext, tag.Length, computedTag);

                if (!CryptographicOperations.FixedTimeEquals(tag, computedTag.Slice(0, tag.Length)))
                {
                    plaintext.Clear();
                    throw new CryptographicException("The computed authentication tag did not match the input authentication tag.");
                }
            }
            finally
            {
                CryptographicOperations.ZeroMemory(computedTag);
            }
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                CryptographicOperations.ZeroMemory(_key);
                _disposed = true;
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(AesCcm));
        }

        private void ValidateArguments(ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> input, ReadOnlySpan<byte> output, ReadOnlySpan<byte> tag)
        {
            if (nonce.Length < 7 || nonce.Length > 13)
                throw new ArgumentException("AES-CCM nonce must be between 7 and 13 bytes.", nameof(nonce));
            if (tag.Length != _tagSizeInBytes)
                throw new ArgumentException($"Tag length must match configured tag size ({_tagSizeInBytes} bytes).", nameof(tag));
            if (output.Length < input.Length)
                throw new ArgumentException("Output buffer is too small.", nameof(output));
        }

        private static void ComputeCbcMac(Aes aes, ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> aad, ReadOnlySpan<byte> payload, int tagLength, Span<byte> macOut)
        {
            int q = 15 - nonce.Length;
            Span<byte> b0 = stackalloc byte[BlockSize];
            b0.Clear();

            byte flags = (byte)((aad.IsEmpty ? 0 : 0x40) | (((tagLength - 2) / 2) << 3) | (q - 1));
            b0[0] = flags;
            nonce.CopyTo(b0.Slice(1, nonce.Length));
            WriteLengthBigEndian(b0.Slice(1 + nonce.Length, q), (ulong)payload.Length);

            Span<byte> x = stackalloc byte[BlockSize];
            Span<byte> block = stackalloc byte[BlockSize];
            try
            {
                EncryptBlock(aes, b0, x);

                if (!aad.IsEmpty)
                {
                    int aadOffset = 0;
                    block.Clear();

                    if (aad.Length < 0xff00)
                    {
                        BinaryPrimitives.WriteUInt16BigEndian(block.Slice(0, 2), (ushort)aad.Length);
                        int take = Math.Min(aad.Length, 14);
                        aad.Slice(0, take).CopyTo(block.Slice(2, take));
                        aadOffset = take;
                    }
                    else if (aad.Length <= int.MaxValue)
                    {
                        block[0] = 0xff;
                        block[1] = 0xfe;
                        BinaryPrimitives.WriteUInt32BigEndian(block.Slice(2, 4), (uint)aad.Length);
                        int take = Math.Min(aad.Length, 10);
                        aad.Slice(0, take).CopyTo(block.Slice(6, take));
                        aadOffset = take;
                    }

                    XorBlock(x, block);
                    EncryptBlock(aes, x, x);

                    while (aadOffset < aad.Length)
                    {
                        block.Clear();
                        int take = Math.Min(aad.Length - aadOffset, BlockSize);
                        aad.Slice(aadOffset, take).CopyTo(block);
                        XorBlock(x, block);
                        EncryptBlock(aes, x, x);
                        aadOffset += take;
                    }
                }

                int offset = 0;
                while (offset < payload.Length)
                {
                    block.Clear();
                    int take = Math.Min(payload.Length - offset, BlockSize);
                    payload.Slice(offset, take).CopyTo(block);
                    XorBlock(x, block);
                    EncryptBlock(aes, x, x);
                    offset += take;
                }

                x.CopyTo(macOut);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(b0);
                CryptographicOperations.ZeroMemory(x);
                CryptographicOperations.ZeroMemory(block);
            }
        }

        private static void CtrCrypt(Aes aes, ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> input, Span<byte> output)
        {
            int q = 15 - nonce.Length;
            ulong counter = 1;

            Span<byte> ctrBlock = stackalloc byte[BlockSize];
            Span<byte> keystream = stackalloc byte[BlockSize];
            try
            {
                ctrBlock[0] = (byte)(q - 1);
                nonce.CopyTo(ctrBlock.Slice(1, nonce.Length));

                int offset = 0;
                while (offset < input.Length)
                {
                    WriteLengthBigEndian(ctrBlock.Slice(1 + nonce.Length, q), counter++);
                    EncryptBlock(aes, ctrBlock, keystream);

                    int take = Math.Min(input.Length - offset, BlockSize);
                    for (int i = 0; i < take; i++)
                    {
                        output[offset + i] = (byte)(input[offset + i] ^ keystream[i]);
                    }
                    offset += take;
                }
            }
            finally
            {
                CryptographicOperations.ZeroMemory(ctrBlock);
                CryptographicOperations.ZeroMemory(keystream);
            }
        }

        private static void EncryptBlock(Aes aes, ReadOnlySpan<byte> input, Span<byte> output)
        {
            using ICryptoTransform encryptor = aes.CreateEncryptor();
            Span<byte> src = stackalloc byte[BlockSize];
            Span<byte> dst = stackalloc byte[BlockSize];
            input.CopyTo(src);
            byte[] srcArr = src.ToArray();
            byte[] dstArr = new byte[BlockSize];
            try
            {
                encryptor.TransformBlock(srcArr, 0, BlockSize, dstArr, 0);
                dstArr.AsSpan().CopyTo(output);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(src);
                CryptographicOperations.ZeroMemory(dst);
                CryptographicOperations.ZeroMemory(srcArr);
                CryptographicOperations.ZeroMemory(dstArr);
            }
        }

        private static void XorBlock(Span<byte> destination, ReadOnlySpan<byte> source)
        {
            for (int i = 0; i < BlockSize; i++)
            {
                destination[i] ^= source[i];
            }
        }

        private static void WriteLengthBigEndian(Span<byte> destination, ulong value)
        {
            destination.Clear();
            for (int i = destination.Length - 1; i >= 0; i--)
            {
                destination[i] = (byte)(value & 0xffUL);
                value >>= 8;
            }
        }
    }

    public partial class SignatureDescription
    {
        public SignatureDescription()
        {
        }

        public string? KeyAlgorithm { get; set; }

        public string? DigestAlgorithm { get; set; }

        public string? FormatterAlgorithm { get; set; }

        public string? DeformatterAlgorithm { get; set; }
    }
}
