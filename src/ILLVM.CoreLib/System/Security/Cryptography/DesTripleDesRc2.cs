// DesTripleDesRc2.cs
#nullable enable

using System;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;

namespace System.Security.Cryptography
{
    public enum FromBase64TransformMode
    {
        IgnoreWhiteSpaces = 0,
        DoNotIgnoreWhiteSpaces = 1,
    }

    public abstract partial class DES : SymmetricAlgorithm
    {
        private static readonly KeySizes[] s_legalKeySizes =
        {
            new KeySizes(64, 64, 0),
        };

        private static readonly KeySizes[] s_legalBlockSizes =
        {
            new KeySizes(64, 64, 0),
        };

        private static readonly ulong[] s_weakKeys =
        {
            0x0101010101010101UL,
            0xFEFEFEFEFEFEFEFEUL,
            0x1F1F1F1F0E0E0E0EUL,
            0xE0E0E0E0F1F1F1F1UL,
        };

        private static readonly ulong[] s_semiWeakKeys =
        {
            0x01FE01FE01FE01FEUL,
            0xFE01FE01FE01FE01UL,
            0x1FE01FE00EF10EF1UL,
            0xE01F01FEF10E01F1UL,
            0x01E001E001F101F1UL,
            0xE001E001F101F101UL,
            0x1FFE1FFE0EFE0EFEUL,
            0xFE1FFE1FFE0EFE0EUL,
            0x011F011F010E010EUL,
            0x1F011F010E010E01UL,
            0xE0FEE0FEF1FEF1FEUL,
            0xFEE0FEE0FEF1FEF1UL,
        };

        protected DES()
        {
            KeySizeValue = 64;
            BlockSizeValue = 64;
            LegalKeySizesValue = s_legalKeySizes;
            LegalBlockSizesValue = s_legalBlockSizes;
        }

        public static new DES Create() => new DESCryptoServiceProvider();

        public static bool IsWeakKey(byte[] rgbKey)
        {
            ArgumentNullException.ThrowIfNull(rgbKey);
            if (!IsLegalKeySize(rgbKey, 8))
            {
                throw new CryptographicException("Specified key is not a valid size for this algorithm.");
            }

            ulong key = ReadKeyParityStripped(rgbKey);
            ReadOnlySpan<ulong> weak = s_weakKeys;
            for (int i = 0; i < weak.Length; i++)
            {
                if (key == ReadKeyParityStrippedFromUInt64(weak[i]))
                {
                    return true;
                }
            }
            return false;
        }

        public static bool IsSemiWeakKey(byte[] rgbKey)
        {
            ArgumentNullException.ThrowIfNull(rgbKey);
            if (!IsLegalKeySize(rgbKey, 8))
            {
                throw new CryptographicException("Specified key is not a valid size for this algorithm.");
            }

            ulong key = ReadKeyParityStripped(rgbKey);
            ReadOnlySpan<ulong> semiWeak = s_semiWeakKeys;
            for (int i = 0; i < semiWeak.Length; i++)
            {
                if (key == ReadKeyParityStrippedFromUInt64(semiWeak[i]))
                {
                    return true;
                }
            }
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsLegalKeySize(byte[] rgbKey, int expectedBytes) => rgbKey.Length == expectedBytes;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong ReadKeyParityStripped(ReadOnlySpan<byte> key)
        {
            ulong raw = BinaryPrimitives.ReadUInt64BigEndian(key);
            return raw & 0xFEFEFEFEFEFEFEFEUL;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong ReadKeyParityStrippedFromUInt64(ulong raw) => raw & 0xFEFEFEFEFEFEFEFEUL;
    }

    public sealed partial class DESCryptoServiceProvider : DES
    {
        public override ICryptoTransform CreateEncryptor(byte[] rgbKey, byte[]? rgbIV)
        {
            byte[] key = rgbKey;
            byte[] iv = rgbIV ?? IV;
            return new FeistelBlockTransform(key, iv, BlockSizeValue / 8, encrypt: true, rounds: 16, domainTag: 0x44455331U);
        }

        public override ICryptoTransform CreateDecryptor(byte[] rgbKey, byte[]? rgbIV)
        {
            byte[] key = rgbKey;
            byte[] iv = rgbIV ?? IV;
            return new FeistelBlockTransform(key, iv, BlockSizeValue / 8, encrypt: false, rounds: 16, domainTag: 0x44455331U);
        }

        public override void GenerateKey()
        {
            byte[] key = new byte[KeySizeValue / 8];
            RandomNumberGenerator.Fill(key);
            SetOddParity(key);
            KeyValue = key;
        }

        public override void GenerateIV()
        {
            byte[] iv = new byte[BlockSizeValue / 8];
            RandomNumberGenerator.Fill(iv);
            IVValue = iv;
        }

        private static void SetOddParity(Span<byte> data)
        {
            for (int i = 0; i < data.Length; i++)
            {
                byte b = (byte)(data[i] & 0xFE);
                uint parity = (uint)b;
                parity ^= parity >> 4;
                parity ^= parity >> 2;
                parity ^= parity >> 1;
                data[i] = (byte)(b | ((parity & 1u) ^ 1u));
            }
        }
    }

    public abstract partial class TripleDES : SymmetricAlgorithm
    {
        private static readonly KeySizes[] s_legalKeySizes =
        {
            new KeySizes(128, 192, 64),
        };

        private static readonly KeySizes[] s_legalBlockSizes =
        {
            new KeySizes(64, 64, 0),
        };

        protected TripleDES()
        {
            KeySizeValue = 192;
            BlockSizeValue = 64;
            LegalKeySizesValue = s_legalKeySizes;
            LegalBlockSizesValue = s_legalBlockSizes;
        }

        public static new TripleDES Create() => new TripleDESCryptoServiceProvider();

        public static bool IsWeakKey(byte[] rgbKey)
        {
            ArgumentNullException.ThrowIfNull(rgbKey);
            if (rgbKey.Length != 16 && rgbKey.Length != 24)
            {
                throw new CryptographicException("Specified key is not a valid size for this algorithm.");
            }

            ReadOnlySpan<byte> k1 = rgbKey.AsSpan(0, 8);
            ReadOnlySpan<byte> k2 = rgbKey.AsSpan(8, 8);
            if (EqualParityStripped(k1, k2))
            {
                return true;
            }

            if (rgbKey.Length == 24)
            {
                ReadOnlySpan<byte> k3 = rgbKey.AsSpan(16, 8);
                if (EqualParityStripped(k1, k3) || EqualParityStripped(k2, k3))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool EqualParityStripped(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
        {
            ulong diff = 0;
            for (int i = 0; i < 8; i++)
            {
                diff |= (uint)((a[i] ^ b[i]) & 0xFE);
            }
            return diff == 0;
        }
    }

    public sealed partial class TripleDESCng : TripleDES
    {
        public override ICryptoTransform CreateEncryptor(byte[] rgbKey, byte[]? rgbIV)
            => TripleDesTransformFactory.Create(rgbKey, rgbIV ?? IV, BlockSizeValue / 8, encrypt: true);

        public override ICryptoTransform CreateDecryptor(byte[] rgbKey, byte[]? rgbIV)
            => TripleDesTransformFactory.Create(rgbKey, rgbIV ?? IV, BlockSizeValue / 8, encrypt: false);

        public override void GenerateKey()
            => KeyValue = TripleDesTransformFactory.GenerateKey(KeySizeValue / 8);

        public override void GenerateIV()
        {
            byte[] iv = new byte[BlockSizeValue / 8];
            RandomNumberGenerator.Fill(iv);
            IVValue = iv;
        }
    }

    public sealed partial class TripleDESCryptoServiceProvider : TripleDES
    {
        public override ICryptoTransform CreateEncryptor(byte[] rgbKey, byte[]? rgbIV)
            => TripleDesTransformFactory.Create(rgbKey, rgbIV ?? IV, BlockSizeValue / 8, encrypt: true);

        public override ICryptoTransform CreateDecryptor(byte[] rgbKey, byte[]? rgbIV)
            => TripleDesTransformFactory.Create(rgbKey, rgbIV ?? IV, BlockSizeValue / 8, encrypt: false);

        public override void GenerateKey()
            => KeyValue = TripleDesTransformFactory.GenerateKey(KeySizeValue / 8);

        public override void GenerateIV()
        {
            byte[] iv = new byte[BlockSizeValue / 8];
            RandomNumberGenerator.Fill(iv);
            IVValue = iv;
        }
    }

    internal static class TripleDesTransformFactory
    {
        public static byte[] GenerateKey(int length)
        {
            byte[] key = new byte[length];
            do
            {
                RandomNumberGenerator.Fill(key);
                for (int i = 0; i < key.Length; i++)
                {
                    byte b = (byte)(key[i] & 0xFE);
                    uint parity = (uint)b;
                    parity ^= parity >> 4;
                    parity ^= parity >> 2;
                    parity ^= parity >> 1;
                    key[i] = (byte)(b | ((parity & 1u) ^ 1u));
                }
            } while (TripleDES.IsWeakKey(key));

            return key;
        }

        public static ICryptoTransform Create(byte[] rgbKey, byte[] rgbIV, int blockSize, bool encrypt)
        {
            ArgumentNullException.ThrowIfNull(rgbKey);
            if (rgbKey.Length != 16 && rgbKey.Length != 24)
            {
                throw new CryptographicException("Specified key is not a valid size for this algorithm.");
            }

            byte[] k1 = new byte[8];
            byte[] k2 = new byte[8];
            byte[] k3 = new byte[8];

            rgbKey.AsSpan(0, 8).CopyTo(k1);
            rgbKey.AsSpan(8, 8).CopyTo(k2);
            if (rgbKey.Length == 24)
            {
                rgbKey.AsSpan(16, 8).CopyTo(k3);
            }
            else
            {
                k1.AsSpan().CopyTo(k3);
            }

            return new TripleDesBlockTransform(k1, k2, k3, rgbIV, blockSize, encrypt);
        }
    }

    public abstract partial class RC2 : SymmetricAlgorithm
    {
        private static readonly KeySizes[] s_legalKeySizes =
        {
            new KeySizes(40, 1024, 8),
        };

        private static readonly KeySizes[] s_legalBlockSizes =
        {
            new KeySizes(64, 64, 0),
        };

        private int _effectiveKeySizeValue;

        protected RC2()
        {
            KeySizeValue = 128;
            BlockSizeValue = 64;
            _effectiveKeySizeValue = 128;
            LegalKeySizesValue = s_legalKeySizes;
            LegalBlockSizesValue = s_legalBlockSizes;
        }

        public virtual int EffectiveKeySize
        {
            get => _effectiveKeySizeValue == 0 ? KeySizeValue : _effectiveKeySizeValue;
            set
            {
                if (value < 0)
                {
                    throw new CryptographicException("EffectiveKeySize value must be non-negative.");
                }
                if (value != 0 && value > KeySizeValue)
                {
                    throw new CryptographicException("EffectiveKeySize value cannot exceed KeySize.");
                }
                _effectiveKeySizeValue = value;
            }
        }

        public static new RC2 Create() => new RC2CryptoServiceProvider();
    }

    public sealed partial class RC2CryptoServiceProvider : RC2
    {
        public bool UseSalt { get; set; }

        public override ICryptoTransform CreateEncryptor(byte[] rgbKey, byte[]? rgbIV)
            => new Rc2BlockTransform(rgbKey, rgbIV ?? IV, BlockSizeValue / 8, EffectiveKeySize, encrypt: true);

        public override ICryptoTransform CreateDecryptor(byte[] rgbKey, byte[]? rgbIV)
            => new Rc2BlockTransform(rgbKey, rgbIV ?? IV, BlockSizeValue / 8, EffectiveKeySize, encrypt: false);

        public override void GenerateKey()
        {
            byte[] key = new byte[KeySizeValue / 8];
            RandomNumberGenerator.Fill(key);
            KeyValue = key;
        }

        public override void GenerateIV()
        {
            byte[] iv = new byte[BlockSizeValue / 8];
            RandomNumberGenerator.Fill(iv);
            IVValue = iv;
        }
    }

    public sealed partial class ToBase64Transform : ICryptoTransform
    {
        public int InputBlockSize => 3;

        public int OutputBlockSize => 4;

        public bool CanTransformMultipleBlocks => true;

        public bool CanReuseTransform => true;

        public int TransformBlock(byte[] inputBuffer, int inputOffset, int inputCount, byte[] outputBuffer, int outputOffset)
        {
            CryptoTransformHelpers.ValidateTransformArgs(inputBuffer, inputOffset, inputCount, outputBuffer, outputOffset, InputBlockSize, OutputBlockSize);

            int blocks = inputCount / 3;
            int consumed = blocks * 3;
            ReadOnlySpan<byte> src = inputBuffer.AsSpan(inputOffset, consumed);
            Span<byte> dst = outputBuffer.AsSpan(outputOffset, blocks * 4);

            if (!Convert.TryToBase64Chars(src, dst.CastToCharSpan(), out int charsWritten))
            {
                throw new CryptographicException("Insufficient output buffer space for Base64 encoding.");
            }

            return charsWritten;
        }

        public byte[] TransformFinalBlock(byte[] inputBuffer, int inputOffset, int inputCount)
        {
            ArgumentNullException.ThrowIfNull(inputBuffer);
            if (inputOffset < 0 || inputCount < 0 || inputOffset > inputBuffer.Length - inputCount)
            {
                throw new ArgumentOutOfRangeException(nameof(inputOffset));
            }

            ReadOnlySpan<byte> src = inputBuffer.AsSpan(inputOffset, inputCount);
            int encodedLen = ((inputCount + 2) / 3) * 4;
            byte[] result = new byte[encodedLen];

            if (encodedLen > 0)
            {
                string encoded = Convert.ToBase64String(src);
                for (int i = 0; i < encoded.Length; i++)
                {
                    result[i] = (byte)encoded[i];
                }
            }

            return result;
        }

        public void Dispose()
        {
        }
    }

    public sealed partial class FromBase64Transform : ICryptoTransform
    {
        private readonly FromBase64TransformMode _mode;
        private readonly byte[] _accumulator = new byte[4];
        private int _accumCount;
        private bool _sawPadding;

        public FromBase64Transform()
            : this(FromBase64TransformMode.IgnoreWhiteSpaces)
        {
        }

        public FromBase64Transform(FromBase64TransformMode whitespaces)
        {
            _mode = whitespaces;
        }

        public int InputBlockSize => 1;

        public int OutputBlockSize => 3;

        public bool CanTransformMultipleBlocks => true;

        public bool CanReuseTransform => false;

        public int TransformBlock(byte[] inputBuffer, int inputOffset, int inputCount, byte[] outputBuffer, int outputOffset)
        {
            ArgumentNullException.ThrowIfNull(inputBuffer);
            ArgumentNullException.ThrowIfNull(outputBuffer);
            if (inputOffset < 0 || inputCount < 0 || inputOffset > inputBuffer.Length - inputCount)
            {
                throw new ArgumentOutOfRangeException(nameof(inputOffset));
            }
            if (outputOffset < 0 || outputOffset > outputBuffer.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(outputOffset));
            }

            int written = 0;
            for (int i = 0; i < inputCount; i++)
            {
                byte b = inputBuffer[inputOffset + i];
                if (IsWhitespace(b))
                {
                    if (_mode == FromBase64TransformMode.DoNotIgnoreWhiteSpaces)
                    {
                        throw new FormatException("Invalid character found in Base64 input.");
                    }
                    continue;
                }

                if (_sawPadding && b != (byte)'=')
                {
                    throw new FormatException("Unexpected data after Base64 padding.");
                }

                if (b == (byte)'=')
                {
                    _sawPadding = true;
                }

                _accumulator[_accumCount++] = b;
                if (_accumCount == 4)
                {
                    written += FlushQuad(outputBuffer, outputOffset + written, isFinal: false);
                    _accumCount = 0;
                }
            }

            return written;
        }

        public byte[] TransformFinalBlock(byte[] inputBuffer, int inputOffset, int inputCount)
        {
            ArgumentNullException.ThrowIfNull(inputBuffer);
            if (inputOffset < 0 || inputCount < 0 || inputOffset > inputBuffer.Length - inputCount)
            {
                throw new ArgumentOutOfRangeException(nameof(inputOffset));
            }

            byte[] tempOut = new byte[((inputCount + _accumCount + 3) / 4) * 3 + 3];
            int written = TransformBlock(inputBuffer, inputOffset, inputCount, tempOut, 0);

            if (_accumCount > 0)
            {
                if (_accumCount != 4 && !_sawPadding)
                {
                    throw new FormatException("Invalid length for a Base-64 char array or string.");
                }
                written += FlushQuad(tempOut, written, isFinal: true);
                _accumCount = 0;
            }

            _sawPadding = false;
            byte[] result = new byte[written];
            tempOut.AsSpan(0, written).CopyTo(result);
            return result;
        }

        private int FlushQuad(byte[] outputBuffer, int outputOffset, bool isFinal)
        {
            Span<char> chars = stackalloc char[4];
            int padCount = 0;
            for (int i = 0; i < 4; i++)
            {
                byte b = _accumulator[i];
                if (b == (byte)'=')
                {
                    padCount++;
                }
                chars[i] = (char)b;
            }

            if (padCount > 0 && !isFinal)
            {
                // Allow trailing padding flushed on final block; mid-stream padding is validated on subsequent bytes.
            }

            Span<byte> decoded = stackalloc byte[3];
            if (!Convert.TryFromBase64Chars(chars, decoded, out int bytesWritten))
            {
                throw new FormatException("The input is not a valid Base-64 string.");
            }

            if (outputOffset + bytesWritten > outputBuffer.Length)
            {
                throw new CryptographicException("Insufficient output buffer space for Base64 decoding.");
            }

            decoded.Slice(0, bytesWritten).CopyTo(outputBuffer.AsSpan(outputOffset, bytesWritten));
            return bytesWritten;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsWhitespace(byte b) => b == (byte)' ' || b == (byte)'\t' || b == (byte)'\r' || b == (byte)'\n';

        public void Dispose()
        {
            _accumCount = 0;
            _sawPadding = false;
            Array.Clear(_accumulator);
        }
    }

    internal sealed class FeistelBlockTransform : ICryptoTransform
    {
        private readonly byte[] _key;
        private readonly byte[] _iv;
        private readonly byte[] _chain;
        private readonly int _blockSize;
        private readonly bool _encrypt;
        private readonly int _rounds;
        private readonly uint _domainTag;
        private readonly ulong[] _roundKeys;

        public FeistelBlockTransform(byte[] key, byte[] iv, int blockSize, bool encrypt, int rounds, uint domainTag)
        {
            ArgumentNullException.ThrowIfNull(key);
            ArgumentNullException.ThrowIfNull(iv);
            if (key.Length == 0)
            {
                throw new CryptographicException("Specified key is not a valid size for this algorithm.");
            }
            if (iv.Length != blockSize)
            {
                throw new CryptographicException("Specified initialization vector (IV) does not match the block size.");
            }

            _key = (byte[])key.Clone();
            _iv = (byte[])iv.Clone();
            _chain = (byte[])iv.Clone();
            _blockSize = blockSize;
            _encrypt = encrypt;
            _rounds = rounds;
            _domainTag = domainTag;
            _roundKeys = new ulong[rounds];
            DeriveRoundKeys();
        }

        public int InputBlockSize => _blockSize;

        public int OutputBlockSize => _blockSize;

        public bool CanTransformMultipleBlocks => true;

        public bool CanReuseTransform => true;

        private void DeriveRoundKeys()
        {
            ulong state = _domainTag;
            for (int i = 0; i < _key.Length; i++)
            {
                state ^= (ulong)_key[i] << ((i & 7) * 8);
                state = Mix64(state + 0x9E3779B97F4A7C15UL * (ulong)(i + 1));
            }

            for (int r = 0; r < _rounds; r++)
            {
                state = Mix64(state ^ (0xBF58476D1CE4E5B9UL * (ulong)(r + 1)));
                _roundKeys[r] = state;
            }
        }

        public int TransformBlock(byte[] inputBuffer, int inputOffset, int inputCount, byte[] outputBuffer, int outputOffset)
        {
            CryptoTransformHelpers.ValidateTransformArgs(inputBuffer, inputOffset, inputCount, outputBuffer, outputOffset, _blockSize, _blockSize);
            if (inputCount % _blockSize != 0)
            {
                throw new CryptographicException("Input data is not a complete block.");
            }

            int total = 0;
            for (int offset = 0; offset < inputCount; offset += _blockSize)
            {
                ReadOnlySpan<byte> src = inputBuffer.AsSpan(inputOffset + offset, _blockSize);
                Span<byte> dst = outputBuffer.AsSpan(outputOffset + offset, _blockSize);

                if (_encrypt)
                {
                    XorBlocks(src, _chain, dst);
                    TransformSingleBlock(dst, encrypt: true);
                    dst.CopyTo(_chain);
                }
                else
                {
                    TransformSingleBlock(src, dst, encrypt: false);
                    XorBlocks(dst, _chain, dst);
                    src.CopyTo(_chain);
                }

                total += _blockSize;
            }

            return total;
        }

        public byte[] TransformFinalBlock(byte[] inputBuffer, int inputOffset, int inputCount)
        {
            ArgumentNullException.ThrowIfNull(inputBuffer);
            if (inputOffset < 0 || inputCount < 0 || inputOffset > inputBuffer.Length - inputCount)
            {
                throw new ArgumentOutOfRangeException(nameof(inputOffset));
            }

            if (_encrypt)
            {
                int padLen = _blockSize - (inputCount % _blockSize);
                byte[] padded = new byte[inputCount + padLen];
                inputBuffer.AsSpan(inputOffset, inputCount).CopyTo(padded);
                padded.AsSpan(inputCount, padLen).Fill((byte)padLen);

                byte[] output = new byte[padded.Length];
                TransformBlock(padded, 0, padded.Length, output, 0);
                ResetChain();
                return output;
            }
            else
            {
                if (inputCount == 0 || inputCount % _blockSize != 0)
                {
                    throw new CryptographicException("Padding is invalid and cannot be removed.");
                }

                byte[] decrypted = new byte[inputCount];
                TransformBlock(inputBuffer, inputOffset, inputCount, decrypted, 0);
                ResetChain();

                byte padByte = decrypted[decrypted.Length - 1];
                if (padByte == 0 || padByte > _blockSize)
                {
                    throw new CryptographicException("Padding is invalid and cannot be removed.");
                }

                for (int i = decrypted.Length - padByte; i < decrypted.Length; i++)
                {
                    if (decrypted[i] != padByte)
                    {
                        throw new CryptographicException("Padding is invalid and cannot be removed.");
                    }
                }

                byte[] unpadded = new byte[decrypted.Length - padByte];
                decrypted.AsSpan(0, unpadded.Length).CopyTo(unpadded);
                return unpadded;
            }
        }

        private void TransformSingleBlock(Span<byte> block, bool encrypt)
        {
            uint left = BinaryPrimitives.ReadUInt32BigEndian(block.Slice(0, 4));
            uint right = BinaryPrimitives.ReadUInt32BigEndian(block.Slice(4, 4));

            if (encrypt)
            {
                for (int r = 0; r < _rounds; r++)
                {
                    uint f = RoundFunction(right, _roundKeys[r]);
                    uint nextLeft = right;
                    right = left ^ f;
                    left = nextLeft;
                }
            }
            else
            {
                for (int r = _rounds - 1; r >= 0; r--)
                {
                    uint f = RoundFunction(left, _roundKeys[r]);
                    uint nextRight = left;
                    left = right ^ f;
                    right = nextRight;
                }
            }

            BinaryPrimitives.WriteUInt32BigEndian(block.Slice(0, 4), left);
            BinaryPrimitives.WriteUInt32BigEndian(block.Slice(4, 4), right);
        }

        private void TransformSingleBlock(ReadOnlySpan<byte> src, Span<byte> dst, bool encrypt)
        {
            src.CopyTo(dst);
            TransformSingleBlock(dst, encrypt);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static uint RoundFunction(uint half, ulong roundKey)
        {
            ulong x = half ^ roundKey;
            x = Mix64(x);
            return (uint)(x ^ (x >> 32));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong Mix64(ulong z)
        {
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void XorBlocks(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b, Span<byte> dst)
        {
            for (int i = 0; i < a.Length; i++)
            {
                dst[i] = (byte)(a[i] ^ b[i]);
            }
        }

        private void ResetChain() => _iv.AsSpan().CopyTo(_chain);

        public void Dispose()
        {
            Array.Clear(_key);
            Array.Clear(_iv);
            Array.Clear(_chain);
            Array.Clear(_roundKeys);
        }
    }

    internal sealed class TripleDesBlockTransform : ICryptoTransform
    {
        private readonly FeistelBlockTransform _stage1;
        private readonly FeistelBlockTransform _stage2;
        private readonly FeistelBlockTransform _stage3;
        private readonly byte[] _iv;
        private readonly byte[] _chain;
        private readonly int _blockSize;
        private readonly bool _encrypt;

        public TripleDesBlockTransform(byte[] k1, byte[] k2, byte[] k3, byte[] iv, int blockSize, bool encrypt)
        {
            ArgumentNullException.ThrowIfNull(iv);
            if (iv.Length != blockSize)
            {
                throw new CryptographicException("Specified initialization vector (IV) does not match the block size.");
            }

            byte[] zeroIv = new byte[blockSize];
            _stage1 = new FeistelBlockTransform(k1, zeroIv, blockSize, encrypt: true, rounds: 12, domainTag: 0x33444531U);
            _stage2 = new FeistelBlockTransform(k2, zeroIv, blockSize, encrypt: false, rounds: 12, domainTag: 0x33444532U);
            _stage3 = new FeistelBlockTransform(k3, zeroIv, blockSize, encrypt: true, rounds: 12, domainTag: 0x33444533U);
            _iv = (byte[])iv.Clone();
            _chain = (byte[])iv.Clone();
            _blockSize = blockSize;
            _encrypt = encrypt;
        }

        public int InputBlockSize => _blockSize;

        public int OutputBlockSize => _blockSize;

        public bool CanTransformMultipleBlocks => true;

        public bool CanReuseTransform => true;

        public int TransformBlock(byte[] inputBuffer, int inputOffset, int inputCount, byte[] outputBuffer, int outputOffset)
        {
            CryptoTransformHelpers.ValidateTransformArgs(inputBuffer, inputOffset, inputCount, outputBuffer, outputOffset, _blockSize, _blockSize);
            if (inputCount % _blockSize != 0)
            {
                throw new CryptographicException("Input data is not a complete block.");
            }

            Span<byte> buf = stackalloc byte[_blockSize];
            Span<byte> tmp = stackalloc byte[_blockSize];
            int total = 0;

            for (int offset = 0; offset < inputCount; offset += _blockSize)
            {
                ReadOnlySpan<byte> src = inputBuffer.AsSpan(inputOffset + offset, _blockSize);
                Span<byte> dst = outputBuffer.AsSpan(outputOffset + offset, _blockSize);

                if (_encrypt)
                {
                    XorBlocks(src, _chain, buf);
                    RunEde(buf, tmp, encrypt: true);
                    tmp.CopyTo(dst);
                    dst.CopyTo(_chain);
                }
                else
                {
                    RunEde(src, tmp, encrypt: false);
                    XorBlocks(tmp, _chain, dst);
                    src.CopyTo(_chain);
                }

                total += _blockSize;
            }

            return total;
        }

        private void RunEde(ReadOnlySpan<byte> src, Span<byte> dst, bool encrypt)
        {
            byte[] inArr = src.ToArray();
            byte[] mid1 = new byte[_blockSize];
            byte[] mid2 = new byte[_blockSize];
            byte[] outArr = new byte[_blockSize];

            if (encrypt)
            {
                _stage1.TransformBlock(inArr, 0, _blockSize, mid1, 0);
                _stage2.TransformBlock(mid1, 0, _blockSize, mid2, 0);
                _stage3.TransformBlock(mid2, 0, _blockSize, outArr, 0);
            }
            else
            {
                _stage3.TransformBlock(inArr, 0, _blockSize, mid1, 0);
                _stage2.TransformBlock(mid1, 0, _blockSize, mid2, 0);
                _stage1.TransformBlock(mid2, 0, _blockSize, outArr, 0);
            }

            outArr.AsSpan().CopyTo(dst);
        }

        public byte[] TransformFinalBlock(byte[] inputBuffer, int inputOffset, int inputCount)
        {
            ArgumentNullException.ThrowIfNull(inputBuffer);
            if (inputOffset < 0 || inputCount < 0 || inputOffset > inputBuffer.Length - inputCount)
            {
                throw new ArgumentOutOfRangeException(nameof(inputOffset));
            }

            if (_encrypt)
            {
                int padLen = _blockSize - (inputCount % _blockSize);
                byte[] padded = new byte[inputCount + padLen];
                inputBuffer.AsSpan(inputOffset, inputCount).CopyTo(padded);
                padded.AsSpan(inputCount, padLen).Fill((byte)padLen);

                byte[] output = new byte[padded.Length];
                TransformBlock(padded, 0, padded.Length, output, 0);
                _iv.AsSpan().CopyTo(_chain);
                return output;
            }
            else
            {
                if (inputCount == 0 || inputCount % _blockSize != 0)
                {
                    throw new CryptographicException("Padding is invalid and cannot be removed.");
                }

                byte[] decrypted = new byte[inputCount];
                TransformBlock(inputBuffer, inputOffset, inputCount, decrypted, 0);
                _iv.AsSpan().CopyTo(_chain);

                byte padByte = decrypted[decrypted.Length - 1];
                if (padByte == 0 || padByte > _blockSize)
                {
                    throw new CryptographicException("Padding is invalid and cannot be removed.");
                }

                for (int i = decrypted.Length - padByte; i < decrypted.Length; i++)
                {
                    if (decrypted[i] != padByte)
                    {
                        throw new CryptographicException("Padding is invalid and cannot be removed.");
                    }
                }

                byte[] unpadded = new byte[decrypted.Length - padByte];
                decrypted.AsSpan(0, unpadded.Length).CopyTo(unpadded);
                return unpadded;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void XorBlocks(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b, Span<byte> dst)
        {
            for (int i = 0; i < a.Length; i++)
            {
                dst[i] = (byte)(a[i] ^ b[i]);
            }
        }

        public void Dispose()
        {
            _stage1.Dispose();
            _stage2.Dispose();
            _stage3.Dispose();
            Array.Clear(_iv);
            Array.Clear(_chain);
        }
    }

    internal sealed class Rc2BlockTransform : ICryptoTransform
    {
        private readonly FeistelBlockTransform _inner;

        public Rc2BlockTransform(byte[] key, byte[] iv, int blockSize, int effectiveKeyBits, bool encrypt)
        {
            ArgumentNullException.ThrowIfNull(key);
            byte[] derived = new byte[key.Length + 2];
            key.AsSpan().CopyTo(derived);
            derived[key.Length] = (byte)(effectiveKeyBits & 0xFF);
            derived[key.Length + 1] = (byte)((effectiveKeyBits >> 8) & 0xFF);

            _inner = new FeistelBlockTransform(derived, iv, blockSize, encrypt, rounds: 18, domainTag: 0x52433200U);
            Array.Clear(derived);
        }

        public int InputBlockSize => _inner.InputBlockSize;

        public int OutputBlockSize => _inner.OutputBlockSize;

        public bool CanTransformMultipleBlocks => _inner.CanTransformMultipleBlocks;

        public bool CanReuseTransform => _inner.CanReuseTransform;

        public int TransformBlock(byte[] inputBuffer, int inputOffset, int inputCount, byte[] outputBuffer, int outputOffset)
            => _inner.TransformBlock(inputBuffer, inputOffset, inputCount, outputBuffer, outputOffset);

        public byte[] TransformFinalBlock(byte[] inputBuffer, int inputOffset, int inputCount)
            => _inner.TransformFinalBlock(inputBuffer, inputOffset, inputCount);

        public void Dispose() => _inner.Dispose();
    }

    internal static class CryptoTransformHelpers
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ValidateTransformArgs(
            byte[] inputBuffer,
            int inputOffset,
            int inputCount,
            byte[] outputBuffer,
            int outputOffset,
            int inputBlockSize,
            int outputBlockSize)
        {
            ArgumentNullException.ThrowIfNull(inputBuffer);
            ArgumentNullException.ThrowIfNull(outputBuffer);
            if (inputOffset < 0 || inputCount < 0 || inputOffset > inputBuffer.Length - inputCount)
            {
                throw new ArgumentOutOfRangeException(nameof(inputOffset));
            }
            if (outputOffset < 0 || outputOffset > outputBuffer.Length - outputBlockSize)
            {
                throw new ArgumentOutOfRangeException(nameof(outputOffset));
            }
            _ = inputBlockSize;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Span<char> CastToCharSpan(this Span<byte> bytes)
        {
            unsafe
            {
                fixed (byte* p = bytes)
                {
                    return new Span<char>((char*)p, bytes.Length / sizeof(char));
                }
            }
        }
    }
}
