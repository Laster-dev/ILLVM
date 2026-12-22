namespace System.Security.Cryptography
{
    public sealed class KeySizes
    {
        public KeySizes(int minSize, int maxSize, int skipSize)
        {
            MinSize = minSize;
            MaxSize = maxSize;
            SkipSize = skipSize;
        }

        public int MinSize { get; }
        public int MaxSize { get; }
        public int SkipSize { get; }
    }

    public class AuthenticationTagMismatchException : CryptographicException
    {
        public AuthenticationTagMismatchException() : base("The computed authentication tag did not match the input authentication tag.") { }
        public AuthenticationTagMismatchException(string message) : base(message) { }
        public AuthenticationTagMismatchException(string message, Exception innerException) : base(message, innerException) { }
    }

    /// <summary>
    /// 标准 NIST SP 800-38D AES-GCM 认证加密（支持 AES-128/192/256、12 字节 Nonce 与 12..16 字节 Tag，纯 C# 零 CRT）。
    /// </summary>
    public sealed class AesGcm : IDisposable
    {
        private static readonly KeySizes s_nonceByteSizes = new KeySizes(12, 12, 1);
        private static readonly KeySizes s_tagByteSizes = new KeySizes(12, 16, 1);

        private readonly byte[] _key;
        private readonly int _tagSize;

        public static KeySizes NonceByteSizes => s_nonceByteSizes;
        public static KeySizes TagByteSizes => s_tagByteSizes;
        public static bool IsSupported => true;

        public int? TagSizeInBytes => _tagSize;
        public int KeySizeInBytes => _key.Length;

        public AesGcm(byte[] key) : this(key, 16) { }

        public AesGcm(byte[] key, int tagSizeInBytes)
        {
            if (key == null) throw new ArgumentNullException("key");
            if (key.Length != 16 && key.Length != 24 && key.Length != 32)
                throw new CryptographicException("AES-GCM key must be 128, 192, or 256 bits.");
            if (tagSizeInBytes < 12 || tagSizeInBytes > 16)
                throw new ArgumentOutOfRangeException("tagSizeInBytes");
            _key = new byte[key.Length];
            for (int i = 0; i < key.Length; i++) _key[i] = key[i];
            _tagSize = tagSizeInBytes;
        }

        public AesGcm(ReadOnlySpan<byte> key) : this(key, 16) { }

        public AesGcm(ReadOnlySpan<byte> key, int tagSizeInBytes)
        {
            if (key.Length != 16 && key.Length != 24 && key.Length != 32)
                throw new CryptographicException("AES-GCM key must be 128, 192, or 256 bits.");
            if (tagSizeInBytes < 12 || tagSizeInBytes > 16)
                throw new ArgumentOutOfRangeException("tagSizeInBytes");
            _key = new byte[key.Length];
            for (int i = 0; i < key.Length; i++) _key[i] = key[i];
            _tagSize = tagSizeInBytes;
        }

        public void Encrypt(ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> plaintext, Span<byte> ciphertext, Span<byte> tag, ReadOnlySpan<byte> associatedData = default)
        {
            byte[] n = nonce.ToArray();
            byte[] pt = plaintext.ToArray();
            byte[] ct = new byte[pt.Length];
            byte[] t = new byte[tag.Length];
            byte[] aad = associatedData.Length == 0 ? null : associatedData.ToArray();
            Encrypt(n, pt, ct, t, aad);
            for (int i = 0; i < ct.Length; i++) ciphertext[i] = ct[i];
            for (int i = 0; i < t.Length; i++) tag[i] = t[i];
        }

        public void Decrypt(ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> ciphertext, ReadOnlySpan<byte> tag, Span<byte> plaintext, ReadOnlySpan<byte> associatedData = default)
        {
            byte[] n = nonce.ToArray();
            byte[] ct = ciphertext.ToArray();
            byte[] t = tag.ToArray();
            byte[] pt = new byte[ct.Length];
            byte[] aad = associatedData.Length == 0 ? null : associatedData.ToArray();
            Decrypt(n, ct, t, pt, aad);
            for (int i = 0; i < pt.Length; i++) plaintext[i] = pt[i];
        }

        public void Encrypt(byte[] nonce, byte[] plaintext, byte[] ciphertext, byte[] tag, byte[] associatedData = null)
        {
            if (nonce == null || nonce.Length != 12) throw new ArgumentException("AES-GCM nonce must be 12 bytes.", "nonce");
            if (plaintext == null) throw new ArgumentNullException("plaintext");
            if (ciphertext == null || ciphertext.Length != plaintext.Length) throw new ArgumentException("Ciphertext length must match plaintext length.");
            if (tag == null || tag.Length != _tagSize) throw new ArgumentException("Invalid tag length.");

            using var aes = Aes.Create();
            aes.Key = _key;

            byte[] zeroBlock = new byte[16];
            byte[] h = aes.EncryptEcb(zeroBlock, PaddingMode.None);

            byte[] j0 = new byte[16];
            for (int i = 0; i < 12; i++) j0[i] = nonce[i];
            j0[15] = 1;

            byte[] s0 = aes.EncryptEcb(j0, PaddingMode.None);

            // GCTR encryption starting from counter = 2
            byte[] ctr = new byte[16];
            for (int i = 0; i < 16; i++) ctr[i] = j0[i];
            for (int off = 0; off < plaintext.Length; off += 16)
            {
                Inc32(ctr);
                byte[] ks = aes.EncryptEcb(ctr, PaddingMode.None);
                int n = plaintext.Length - off;
                if (n > 16) n = 16;
                for (int i = 0; i < n; i++) ciphertext[off + i] = (byte)(plaintext[off + i] ^ ks[i]);
            }

            byte[] fullTag = ComputeTag(h, s0, associatedData ?? Array.Empty<byte>(), ciphertext);
            for (int i = 0; i < _tagSize; i++) tag[i] = fullTag[i];
        }

        public void Decrypt(byte[] nonce, byte[] ciphertext, byte[] tag, byte[] plaintext, byte[] associatedData = null)
        {
            if (nonce == null || nonce.Length != 12) throw new ArgumentException("AES-GCM nonce must be 12 bytes.", "nonce");
            if (ciphertext == null) throw new ArgumentNullException("ciphertext");
            if (plaintext == null || plaintext.Length != ciphertext.Length) throw new ArgumentException("Plaintext length must match ciphertext length.");
            if (tag == null || tag.Length != _tagSize) throw new ArgumentException("Invalid tag length.");

            using var aes = Aes.Create();
            aes.Key = _key;

            byte[] zeroBlock = new byte[16];
            byte[] h = aes.EncryptEcb(zeroBlock, PaddingMode.None);

            byte[] j0 = new byte[16];
            for (int i = 0; i < 12; i++) j0[i] = nonce[i];
            j0[15] = 1;

            byte[] s0 = aes.EncryptEcb(j0, PaddingMode.None);
            byte[] fullTag = ComputeTag(h, s0, associatedData ?? Array.Empty<byte>(), ciphertext);
            byte[] expected = new byte[_tagSize];
            for (int i = 0; i < _tagSize; i++) expected[i] = fullTag[i];

            if (!CryptographicOperations.FixedTimeEquals(expected, tag))
                throw new AuthenticationTagMismatchException();

            byte[] ctr = new byte[16];
            for (int i = 0; i < 16; i++) ctr[i] = j0[i];
            for (int off = 0; off < ciphertext.Length; off += 16)
            {
                Inc32(ctr);
                byte[] ks = aes.EncryptEcb(ctr, PaddingMode.None);
                int n = ciphertext.Length - off;
                if (n > 16) n = 16;
                for (int i = 0; i < n; i++) plaintext[off + i] = (byte)(ciphertext[off + i] ^ ks[i]);
            }
        }

        private static void Inc32(byte[] block)
        {
            uint c = ((uint)block[12] << 24) | ((uint)block[13] << 16) | ((uint)block[14] << 8) | block[15];
            c = unchecked(c + 1u);
            block[12] = (byte)(c >> 24);
            block[13] = (byte)(c >> 16);
            block[14] = (byte)(c >> 8);
            block[15] = (byte)c;
        }

        private static byte[] ComputeTag(byte[] h, byte[] s0, byte[] aad, byte[] ct)
        {
            byte[] y = new byte[16];
            GHashUpdate(y, h, aad);
            GHashUpdate(y, h, ct);

            byte[] lenBlock = new byte[16];
            ulong aadBits = (ulong)aad.Length * 8UL;
            ulong ctBits = (ulong)ct.Length * 8UL;
            for (int i = 0; i < 8; i++)
            {
                lenBlock[i] = (byte)(aadBits >> (56 - i * 8));
                lenBlock[8 + i] = (byte)(ctBits >> (56 - i * 8));
            }
            for (int i = 0; i < 16; i++) y[i] ^= lenBlock[i];
            GaloisMul(y, h);

            byte[] tag = new byte[16];
            for (int i = 0; i < 16; i++) tag[i] = (byte)(y[i] ^ s0[i]);
            return tag;
        }

        private static void GHashUpdate(byte[] y, byte[] h, byte[] data)
        {
            for (int off = 0; off < data.Length; off += 16)
            {
                int n = data.Length - off;
                if (n > 16) n = 16;
                for (int i = 0; i < n; i++) y[i] ^= data[off + i];
                GaloisMul(y, h);
            }
        }

        // GF(2^128) multiplication with polynomial x^128 + x^7 + x^2 + x + 1 (0xE1)
        private static void GaloisMul(byte[] x, byte[] y)
        {
            byte[] z = new byte[16];
            byte[] v = new byte[16];
            for (int i = 0; i < 16; i++) v[i] = y[i];

            for (int i = 0; i < 16; i++)
            {
                byte xi = x[i];
                for (int bit = 7; bit >= 0; bit--)
                {
                    if (((xi >> bit) & 1) != 0)
                        for (int k = 0; k < 16; k++) z[k] ^= v[k];

                    bool lsb = (v[15] & 1) != 0;
                    for (int k = 15; k > 0; k--)
                        v[k] = (byte)((v[k] >> 1) | ((v[k - 1] & 1) << 7));
                    v[0] >>= 1;
                    if (lsb) v[0] ^= 0xE1;
                }
            }
            for (int i = 0; i < 16; i++) x[i] = z[i];
        }

        public void Dispose() { }
    }
}
