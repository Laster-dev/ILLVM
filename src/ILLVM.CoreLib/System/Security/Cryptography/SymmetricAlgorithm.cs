namespace System.Security.Cryptography
{
    public abstract class SymmetricAlgorithm : IDisposable
    {
        protected int BlockSizeValue;
        protected int FeedbackSizeValue;
        protected byte[] IVValue;
        protected byte[] KeyValue;
        protected KeySizes[] LegalBlockSizesValue;
        protected KeySizes[] LegalKeySizesValue;
        protected int KeySizeValue;
        protected CipherMode ModeValue = CipherMode.CBC;
        protected PaddingMode PaddingValue = PaddingMode.PKCS7;

        protected SymmetricAlgorithm() { }

        public virtual int BlockSize
        {
            get => BlockSizeValue;
            set
            {
                if (!ValidSize(LegalBlockSizesValue, value))
                    throw new CryptographicException("Specified block size is not valid for this algorithm.");
                if (BlockSizeValue != value)
                {
                    BlockSizeValue = value;
                    IVValue = null;
                }
            }
        }

        public virtual int FeedbackSize
        {
            get => FeedbackSizeValue;
            set
            {
                if (value <= 0 || value > BlockSizeValue || (value % 8) != 0)
                    throw new CryptographicException("Specified feedback size is not valid for this algorithm.");
                FeedbackSizeValue = value;
            }
        }

        public virtual byte[] IV
        {
            get
            {
                if (IVValue == null) GenerateIV();
                return (byte[])IVValue.Clone();
            }
            set
            {
                if (value == null) throw new ArgumentNullException("value");
                if (value.Length != BlockSizeValue / 8)
                    throw new CryptographicException("Specified initialization vector (IV) does not match the block size for this algorithm.");
                IVValue = (byte[])value.Clone();
            }
        }

        public virtual byte[] Key
        {
            get
            {
                if (KeyValue == null) GenerateKey();
                return (byte[])KeyValue.Clone();
            }
            set
            {
                if (value == null) throw new ArgumentNullException("value");
                if (!ValidKeySize(value.Length * 8))
                    throw new CryptographicException("Specified key is not a valid size for this algorithm.");
                KeyValue = (byte[])value.Clone();
                KeySizeValue = value.Length * 8;
            }
        }

        public virtual KeySizes[] LegalBlockSizes => (KeySizes[])LegalBlockSizesValue?.Clone();
        public virtual KeySizes[] LegalKeySizes => (KeySizes[])LegalKeySizesValue?.Clone();

        public virtual int KeySize
        {
            get => KeySizeValue;
            set
            {
                if (!ValidKeySize(value))
                    throw new CryptographicException("Specified key size is not valid for this algorithm.");
                KeySizeValue = value;
                KeyValue = null;
            }
        }

        public virtual CipherMode Mode
        {
            get => ModeValue;
            set
            {
                if (value < CipherMode.CBC || value > CipherMode.CTS)
                    throw new CryptographicException("Specified cipher mode is not valid for this algorithm.");
                ModeValue = value;
            }
        }

        public virtual PaddingMode Padding
        {
            get => PaddingValue;
            set
            {
                if (value < PaddingMode.None || value > PaddingMode.ISO10126)
                    throw new CryptographicException("Specified padding mode is not valid for this algorithm.");
                PaddingValue = value;
            }
        }

        public static SymmetricAlgorithm Create() => Aes.Create();

        public static SymmetricAlgorithm Create(string algName)
        {
            if (algName == null) throw new ArgumentNullException("algName");
            switch (algName)
            {
                case "AES":
                case "Aes":
                case "Rijndael":
                case "System.Security.Cryptography.Aes":
                    return Aes.Create();
                default:
                    return null;
            }
        }

        public bool ValidKeySize(int bitLength) => ValidSize(LegalKeySizesValue, bitLength);

        private static bool ValidSize(KeySizes[] sizes, int bitLength)
        {
            if (sizes == null) return false;
            for (int i = 0; i < sizes.Length; i++)
            {
                KeySizes ks = sizes[i];
                if (ks.SkipSize == 0)
                {
                    if (ks.MinSize == bitLength) return true;
                }
                else if (bitLength >= ks.MinSize && bitLength <= ks.MaxSize && (bitLength - ks.MinSize) % ks.SkipSize == 0)
                {
                    return true;
                }
            }
            return false;
        }

        public void Clear() => Dispose();

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (KeyValue != null) { CryptographicOperations.ZeroMemory(KeyValue); KeyValue = null; }
                if (IVValue != null) { CryptographicOperations.ZeroMemory(IVValue); IVValue = null; }
            }
        }

        public void SetKey(ReadOnlySpan<byte> key)
        {
            if (!ValidKeySize(key.Length * 8))
                throw new CryptographicException("Specified key is not a valid size for this algorithm.");
            KeyValue = key.ToArray();
            KeySizeValue = key.Length * 8;
        }

        public abstract void GenerateIV();
        public abstract void GenerateKey();

        public virtual ICryptoTransform CreateEncryptor() => CreateEncryptor(Key, IV);
        public abstract ICryptoTransform CreateEncryptor(byte[] rgbKey, byte[] rgbIV);
        public virtual ICryptoTransform CreateDecryptor() => CreateDecryptor(Key, IV);
        public abstract ICryptoTransform CreateDecryptor(byte[] rgbKey, byte[] rgbIV);

        public int GetCiphertextLengthEcb(int plaintextLength, PaddingMode paddingMode)
            => GetCiphertextLengthBlockAligned(plaintextLength, paddingMode);

        public int GetCiphertextLengthCbc(int plaintextLength, PaddingMode paddingMode = PaddingMode.PKCS7)
            => GetCiphertextLengthBlockAligned(plaintextLength, paddingMode);

        public int GetCiphertextLengthCfb(int plaintextLength, PaddingMode paddingMode = PaddingMode.None, int feedbackSizeInBits = 8)
        {
            if (plaintextLength < 0) throw new ArgumentOutOfRangeException("plaintextLength");
            if (paddingMode == PaddingMode.None) return plaintextLength;
            return GetCiphertextLengthBlockAligned(plaintextLength, paddingMode);
        }

        private int GetCiphertextLengthBlockAligned(int plaintextLength, PaddingMode paddingMode)
        {
            if (plaintextLength < 0) throw new ArgumentOutOfRangeException("plaintextLength");
            int blockBytes = BlockSize / 8;
            if (blockBytes <= 0) blockBytes = 16;
            if (paddingMode == PaddingMode.None)
            {
                if (plaintextLength % blockBytes != 0)
                    throw new ArgumentException("Plaintext length must be a multiple of the block size when PaddingMode.None is used.", "plaintextLength");
                return plaintextLength;
            }
            if (paddingMode == PaddingMode.Zeros)
            {
                int rem = plaintextLength % blockBytes;
                return rem == 0 ? plaintextLength : plaintextLength + (blockBytes - rem);
            }
            return ((plaintextLength / blockBytes) + 1) * blockBytes;
        }

        public byte[] EncryptEcb(byte[] plaintext, PaddingMode paddingMode)
        {
            if (plaintext == null) throw new ArgumentNullException("plaintext");
            return EncryptEcb((ReadOnlySpan<byte>)plaintext, paddingMode);
        }

        public byte[] EncryptEcb(ReadOnlySpan<byte> plaintext, PaddingMode paddingMode)
        {
            byte[] dst = new byte[GetCiphertextLengthEcb(plaintext.Length, paddingMode)];
            int written = EncryptEcb(plaintext, dst, paddingMode);
            if (written == dst.Length) return dst;
            byte[] trimmed = new byte[written];
            for (int i = 0; i < written; i++) trimmed[i] = dst[i];
            return trimmed;
        }

        public int EncryptEcb(ReadOnlySpan<byte> plaintext, Span<byte> destination, PaddingMode paddingMode)
        {
            if (!TryEncryptEcb(plaintext, destination, paddingMode, out int written))
                throw new ArgumentException("Destination is too short.", "destination");
            return written;
        }

        public virtual bool TryEncryptEcb(ReadOnlySpan<byte> plaintext, Span<byte> destination, PaddingMode paddingMode, out int bytesWritten)
            => TryEncryptEcbCore(plaintext, destination, paddingMode, out bytesWritten);

        protected virtual bool TryEncryptEcbCore(ReadOnlySpan<byte> plaintext, Span<byte> destination, PaddingMode paddingMode, out int bytesWritten)
            => throw new NotSupportedException();

        public byte[] DecryptEcb(byte[] ciphertext, PaddingMode paddingMode)
        {
            if (ciphertext == null) throw new ArgumentNullException("ciphertext");
            return DecryptEcb((ReadOnlySpan<byte>)ciphertext, paddingMode);
        }

        public byte[] DecryptEcb(ReadOnlySpan<byte> ciphertext, PaddingMode paddingMode)
        {
            byte[] dst = new byte[ciphertext.Length];
            int written = DecryptEcb(ciphertext, dst, paddingMode);
            if (written == dst.Length) return dst;
            byte[] trimmed = new byte[written];
            for (int i = 0; i < written; i++) trimmed[i] = dst[i];
            return trimmed;
        }

        public int DecryptEcb(ReadOnlySpan<byte> ciphertext, Span<byte> destination, PaddingMode paddingMode)
        {
            if (!TryDecryptEcb(ciphertext, destination, paddingMode, out int written))
                throw new ArgumentException("Destination is too short.", "destination");
            return written;
        }

        public virtual bool TryDecryptEcb(ReadOnlySpan<byte> ciphertext, Span<byte> destination, PaddingMode paddingMode, out int bytesWritten)
            => TryDecryptEcbCore(ciphertext, destination, paddingMode, out bytesWritten);

        protected virtual bool TryDecryptEcbCore(ReadOnlySpan<byte> ciphertext, Span<byte> destination, PaddingMode paddingMode, out int bytesWritten)
            => throw new NotSupportedException();

        public byte[] EncryptCbc(byte[] plaintext, byte[] iv, PaddingMode paddingMode = PaddingMode.PKCS7)
        {
            if (plaintext == null) throw new ArgumentNullException("plaintext");
            if (iv == null) throw new ArgumentNullException("iv");
            return EncryptCbc((ReadOnlySpan<byte>)plaintext, (ReadOnlySpan<byte>)iv, paddingMode);
        }

        public byte[] EncryptCbc(ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> iv, PaddingMode paddingMode = PaddingMode.PKCS7)
        {
            byte[] dst = new byte[GetCiphertextLengthCbc(plaintext.Length, paddingMode)];
            int written = EncryptCbc(plaintext, iv, dst, paddingMode);
            if (written == dst.Length) return dst;
            byte[] trimmed = new byte[written];
            for (int i = 0; i < written; i++) trimmed[i] = dst[i];
            return trimmed;
        }

        public int EncryptCbc(ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> iv, Span<byte> destination, PaddingMode paddingMode = PaddingMode.PKCS7)
        {
            if (!TryEncryptCbc(plaintext, iv, destination, out int written, paddingMode))
                throw new ArgumentException("Destination is too short.", "destination");
            return written;
        }

        public virtual bool TryEncryptCbc(ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> iv, Span<byte> destination, out int bytesWritten, PaddingMode paddingMode = PaddingMode.PKCS7)
            => TryEncryptCbcCore(plaintext, iv, destination, paddingMode, out bytesWritten);

        protected virtual bool TryEncryptCbcCore(ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> iv, Span<byte> destination, PaddingMode paddingMode, out int bytesWritten)
            => throw new NotSupportedException();

        public byte[] DecryptCbc(byte[] ciphertext, byte[] iv, PaddingMode paddingMode = PaddingMode.PKCS7)
        {
            if (ciphertext == null) throw new ArgumentNullException("ciphertext");
            if (iv == null) throw new ArgumentNullException("iv");
            return DecryptCbc((ReadOnlySpan<byte>)ciphertext, (ReadOnlySpan<byte>)iv, paddingMode);
        }

        public byte[] DecryptCbc(ReadOnlySpan<byte> ciphertext, ReadOnlySpan<byte> iv, PaddingMode paddingMode = PaddingMode.PKCS7)
        {
            byte[] dst = new byte[ciphertext.Length];
            int written = DecryptCbc(ciphertext, iv, dst, paddingMode);
            if (written == dst.Length) return dst;
            byte[] trimmed = new byte[written];
            for (int i = 0; i < written; i++) trimmed[i] = dst[i];
            return trimmed;
        }

        public int DecryptCbc(ReadOnlySpan<byte> ciphertext, ReadOnlySpan<byte> iv, Span<byte> destination, PaddingMode paddingMode = PaddingMode.PKCS7)
        {
            if (!TryDecryptCbc(ciphertext, iv, destination, out int written, paddingMode))
                throw new ArgumentException("Destination is too short.", "destination");
            return written;
        }

        public virtual bool TryDecryptCbc(ReadOnlySpan<byte> ciphertext, ReadOnlySpan<byte> iv, Span<byte> destination, out int bytesWritten, PaddingMode paddingMode = PaddingMode.PKCS7)
            => TryDecryptCbcCore(ciphertext, iv, destination, paddingMode, out bytesWritten);

        protected virtual bool TryDecryptCbcCore(ReadOnlySpan<byte> ciphertext, ReadOnlySpan<byte> iv, Span<byte> destination, PaddingMode paddingMode, out int bytesWritten)
            => throw new NotSupportedException();

        public byte[] EncryptCfb(byte[] plaintext, byte[] iv, PaddingMode paddingMode = PaddingMode.None, int feedbackSizeInBits = 8)
        {
            if (plaintext == null) throw new ArgumentNullException("plaintext");
            if (iv == null) throw new ArgumentNullException("iv");
            return EncryptCfb((ReadOnlySpan<byte>)plaintext, (ReadOnlySpan<byte>)iv, paddingMode, feedbackSizeInBits);
        }

        public byte[] EncryptCfb(ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> iv, PaddingMode paddingMode = PaddingMode.None, int feedbackSizeInBits = 8)
        {
            byte[] dst = new byte[GetCiphertextLengthCfb(plaintext.Length, paddingMode, feedbackSizeInBits)];
            int written = EncryptCfb(plaintext, iv, dst, paddingMode, feedbackSizeInBits);
            if (written == dst.Length) return dst;
            byte[] trimmed = new byte[written];
            for (int i = 0; i < written; i++) trimmed[i] = dst[i];
            return trimmed;
        }

        public int EncryptCfb(ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> iv, Span<byte> destination, PaddingMode paddingMode = PaddingMode.None, int feedbackSizeInBits = 8)
        {
            if (!TryEncryptCfb(plaintext, iv, destination, out int written, paddingMode, feedbackSizeInBits))
                throw new ArgumentException("Destination is too short.", "destination");
            return written;
        }

        public virtual bool TryEncryptCfb(ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> iv, Span<byte> destination, out int bytesWritten, PaddingMode paddingMode = PaddingMode.None, int feedbackSizeInBits = 8)
            => TryEncryptCfbCore(plaintext, iv, destination, paddingMode, feedbackSizeInBits, out bytesWritten);

        protected virtual bool TryEncryptCfbCore(ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> iv, Span<byte> destination, PaddingMode paddingMode, int feedbackSizeInBits, out int bytesWritten)
            => throw new NotSupportedException();

        public byte[] DecryptCfb(byte[] ciphertext, byte[] iv, PaddingMode paddingMode = PaddingMode.None, int feedbackSizeInBits = 8)
        {
            if (ciphertext == null) throw new ArgumentNullException("ciphertext");
            if (iv == null) throw new ArgumentNullException("iv");
            return DecryptCfb((ReadOnlySpan<byte>)ciphertext, (ReadOnlySpan<byte>)iv, paddingMode, feedbackSizeInBits);
        }

        public byte[] DecryptCfb(ReadOnlySpan<byte> ciphertext, ReadOnlySpan<byte> iv, PaddingMode paddingMode = PaddingMode.None, int feedbackSizeInBits = 8)
        {
            byte[] dst = new byte[ciphertext.Length];
            int written = DecryptCfb(ciphertext, iv, dst, paddingMode, feedbackSizeInBits);
            if (written == dst.Length) return dst;
            byte[] trimmed = new byte[written];
            for (int i = 0; i < written; i++) trimmed[i] = dst[i];
            return trimmed;
        }

        public int DecryptCfb(ReadOnlySpan<byte> ciphertext, ReadOnlySpan<byte> iv, Span<byte> destination, PaddingMode paddingMode = PaddingMode.None, int feedbackSizeInBits = 8)
        {
            if (!TryDecryptCfb(ciphertext, iv, destination, out int written, paddingMode, feedbackSizeInBits))
                throw new ArgumentException("Destination is too short.", "destination");
            return written;
        }

        public virtual bool TryDecryptCfb(ReadOnlySpan<byte> ciphertext, ReadOnlySpan<byte> iv, Span<byte> destination, out int bytesWritten, PaddingMode paddingMode = PaddingMode.None, int feedbackSizeInBits = 8)
            => TryDecryptCfbCore(ciphertext, iv, destination, paddingMode, feedbackSizeInBits, out bytesWritten);

        protected virtual bool TryDecryptCfbCore(ReadOnlySpan<byte> ciphertext, ReadOnlySpan<byte> iv, Span<byte> destination, PaddingMode paddingMode, int feedbackSizeInBits, out int bytesWritten)
            => throw new NotSupportedException();
    }
}
