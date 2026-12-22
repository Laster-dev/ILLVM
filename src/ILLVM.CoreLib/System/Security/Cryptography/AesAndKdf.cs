using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace System.Security.Cryptography
{
    public enum PaddingMode
    {
        None = 1,
        PKCS7 = 2,
        Zeros = 3,
        ANSIX923 = 4,
        ISO10126 = 5
    }

    public enum CipherMode
    {
        CBC = 1,
        ECB = 2,
        OFB = 3,
        CFB = 4,
        CTR = 5,
        CTS = 5
    }

    /// <summary>
    /// 标准 SHA-384 哈希实现（RFC 6234，纯 C# 零 CRT）。
    /// </summary>
    public abstract class SHA384 : HashAlgorithm
    {
        public const int HashSizeInBits = 384;
        public const int HashSizeInBytes = 48;

        protected SHA384() { HashSizeValue = HashSizeInBits; }

        public static new SHA384 Create() => new Sha384Impl();
        public static new SHA384 Create(string hashName) => new Sha384Impl();
        public static byte[] HashData(byte[] source) => HashData((ReadOnlySpan<byte>)(source ?? throw new ArgumentNullException("source")));

        public static byte[] HashData(ReadOnlySpan<byte> source)
        {
            byte[] dst = new byte[HashSizeInBytes];
            ComputeCore(source, dst);
            return dst;
        }

        public static int HashData(ReadOnlySpan<byte> source, Span<byte> destination)
        {
            if (destination.Length < HashSizeInBytes) throw new ArgumentException("Destination is too short.", "destination");
            ComputeCore(source, destination);
            return HashSizeInBytes;
        }

        public static bool TryHashData(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < HashSizeInBytes) { bytesWritten = 0; return false; }
            ComputeCore(source, destination);
            bytesWritten = HashSizeInBytes;
            return true;
        }

        public static byte[] HashData(Stream source)
        {
            byte[] data = ReadAllStreamBytes(source);
            return HashData((ReadOnlySpan<byte>)data);
        }

        public static int HashData(Stream source, Span<byte> destination)
        {
            if (destination.Length < HashSizeInBytes) throw new ArgumentException("Destination is too short.", "destination");
            byte[] data = ReadAllStreamBytes(source);
            ComputeCore(data, destination);
            return HashSizeInBytes;
        }

        public static ValueTask<byte[]> HashDataAsync(Stream source, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<byte[]>(cancellationToken);
            return new ValueTask<byte[]>(HashData(source));
        }

        public static ValueTask<int> HashDataAsync(Stream source, Memory<byte> destination, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<int>(cancellationToken);
            return new ValueTask<int>(HashData(source, destination.Span));
        }

        private static readonly ulong[] K = new ulong[]
        {
            0x428a2f98d728ae22UL, 0x7137449123ef65cdUL, 0xb5c0fbcfec4d3b2fUL, 0xe9b5dba58189dbbcUL,
            0x3956c25bf348b538UL, 0x59f111f1b605d019UL, 0x923f82a4af194f9bUL, 0xab1c5ed5da6d8118UL,
            0xd807aa98a3030242UL, 0x12835b0145706fbeUL, 0x243185be4ee4b28cUL, 0x550c7dc3d5ffb4e2UL,
            0x72be5d74f27b896fUL, 0x80deb1fe3b1696b1UL, 0x9bdc06a725c71235UL, 0xc19bf174cf692694UL,
            0xe49b69c19ef14ad2UL, 0xefbe4786384f25e3UL, 0x0fc19dc68b8cd5b5UL, 0x240ca1cc77ac9c65UL,
            0x2de92c6f592b0275UL, 0x4a7484aa6ea6e483UL, 0x5cb0a9dcbd41fbd4UL, 0x76f988da831153b5UL,
            0x983e5152ee66dfabUL, 0xa831c66d2db43210UL, 0xb00327c898fb213fUL, 0xbf597fc7beef0ee4UL,
            0xc6e00bf33da88fc2UL, 0xd5a79147930aa725UL, 0x06ca6351e003826fUL, 0x142929670a0e6e70UL,
            0x27b70a8546d22ffcUL, 0x2e1b21385c26c926UL, 0x4d2c6dfc5ac42aedUL, 0x53380d139d95b3dfUL,
            0x650a73548baf63deUL, 0x766a0abb3c77b2a8UL, 0x81c2c92e47edaee6UL, 0x92722c851482353bUL,
            0xa2bfe8a14cf10364UL, 0xa81a664bbc423001UL, 0xc24b8b70d0f89791UL, 0xc76c51a30654be30UL,
            0xd192e819d6ef5218UL, 0xd69906245565a910UL, 0xf40e35855771202aUL, 0x106aa07032bbd1b8UL,
            0x19a4c116b8d2d0c8UL, 0x1e376c085141ab53UL, 0x2748774cdf8eeb99UL, 0x34b0bcb5e19b48a8UL,
            0x391c0cb3c5c95a63UL, 0x4ed8aa4ae3418acbUL, 0x5b9cca4f7763e373UL, 0x682e6ff3d6b2b8a3UL,
            0x748f82ee5defb2fcUL, 0x78a5636f43172f60UL, 0x84c87814a1f0ab72UL, 0x8cc702081a6439ecUL,
            0x90befffa23631e28UL, 0xa4506cebde82bde9UL, 0xbef9a3f7b2c67915UL, 0xc67178f2e372532bUL,
            0xca273eceea26619cUL, 0xd186b8c721c0c207UL, 0xeada7dd6cde0eb1eUL, 0xf57d4f7fee6ed178UL,
            0x06f067aa72176fbaUL, 0x0a637dc5a2c898a6UL, 0x113f9804bef90daeUL, 0x1b710b35131c471bUL,
            0x28db77f523047d84UL, 0x32caab7b40c72493UL, 0x3c9ebe0a15c9bebcUL, 0x431d67c49c100d4cUL,
            0x4cc5d4becb3e42b6UL, 0x597f299cfc657e2aUL, 0x5fcb6fab3ad6faecUL, 0x6c44198c4a475817UL
        };

        private static ulong RotR(ulong x, int n) => (x >> n) | (x << (64 - n));

        internal static void ComputeCore(ReadOnlySpan<byte> data, Span<byte> output)
        {
            ulong h0 = 0xcbbb9d5dc1059ed8UL, h1 = 0x629a292a367cd507UL, h2 = 0x9159015a3070dd17UL, h3 = 0x152fecd8f70e5939UL;
            ulong h4 = 0x67332667ffc00b31UL, h5 = 0x8eb44a8768581511UL, h6 = 0xdb0c2e0d64f98fa7UL, h7 = 0x47b5481dbefa4fa4UL;

            int len = data.Length;
            ulong bitLen = (ulong)len * 8UL;
            int totalBlocks = (len + 17 + 127) / 128;
            byte[] block = new byte[128];
            ulong[] w = new ulong[80];

            for (int b = 0; b < totalBlocks; b++)
            {
                int baseOff = b * 128;
                for (int i = 0; i < 128; i++)
                {
                    int idx = baseOff + i;
                    block[i] = idx < len ? data[idx] : (idx == len ? (byte)0x80 : (byte)0);
                }
                if (b == totalBlocks - 1)
                    for (int i = 0; i < 8; i++) block[120 + i] = (byte)(bitLen >> (56 - i * 8));

                for (int i = 0; i < 16; i++)
                {
                    int o = i * 8;
                    w[i] = ((ulong)block[o] << 56) | ((ulong)block[o + 1] << 48) | ((ulong)block[o + 2] << 40) | ((ulong)block[o + 3] << 32)
                         | ((ulong)block[o + 4] << 24) | ((ulong)block[o + 5] << 16) | ((ulong)block[o + 6] << 8) | block[o + 7];
                }
                for (int i = 16; i < 80; i++)
                {
                    ulong s0 = RotR(w[i - 15], 1) ^ RotR(w[i - 15], 8) ^ (w[i - 15] >> 7);
                    ulong s1 = RotR(w[i - 2], 19) ^ RotR(w[i - 2], 61) ^ (w[i - 2] >> 6);
                    w[i] = unchecked(w[i - 16] + s0 + w[i - 7] + s1);
                }

                ulong a = h0, bv = h1, c = h2, d = h3, e = h4, f = h5, g = h6, h = h7;
                for (int i = 0; i < 80; i++)
                {
                    ulong S1 = RotR(e, 14) ^ RotR(e, 18) ^ RotR(e, 41);
                    ulong ch = (e & f) ^ (~e & g);
                    ulong temp1 = unchecked(h + S1 + ch + K[i] + w[i]);
                    ulong S0 = RotR(a, 28) ^ RotR(a, 34) ^ RotR(a, 39);
                    ulong maj = (a & bv) ^ (a & c) ^ (bv & c);
                    ulong temp2 = unchecked(S0 + maj);

                    h = g; g = f; f = e; e = unchecked(d + temp1);
                    d = c; c = bv; bv = a; a = unchecked(temp1 + temp2);
                }

                h0 = unchecked(h0 + a); h1 = unchecked(h1 + bv); h2 = unchecked(h2 + c); h3 = unchecked(h3 + d);
                h4 = unchecked(h4 + e); h5 = unchecked(h5 + f); h6 = unchecked(h6 + g); h7 = unchecked(h7 + h);
            }

            WriteBE64(output, 0, h0); WriteBE64(output, 8, h1); WriteBE64(output, 16, h2);
            WriteBE64(output, 24, h3); WriteBE64(output, 32, h4); WriteBE64(output, 40, h5);
        }

        private static void WriteBE64(Span<byte> dst, int offset, ulong val)
        {
            for (int i = 0; i < 8; i++) dst[offset + i] = (byte)(val >> (56 - i * 8));
        }

        private sealed class Sha384Impl : SHA384
        {
            protected override byte[] ComputeHashCore(ReadOnlySpan<byte> source) => HashData(source);
        }
    }

    public class HMACSHA512 : HMAC
    {
        public const int HashSizeInBits = 512;
        public const int HashSizeInBytes = 64;
        private bool _useLegacyHmac;

        public HMACSHA512() : this(RandomNumberGenerator.GetBytes(128)) { }
        public HMACSHA512(byte[] key) { HashName = "SHA512"; HashSizeValue = HashSizeInBits; KeyValue = key ?? throw new ArgumentNullException("key"); }
        public bool ProduceLegacyHmacValues { get => _useLegacyHmac; set => _useLegacyHmac = value; }
        public override byte[] Key { get => base.Key; set => base.Key = value; }
        public override void Initialize() => base.Initialize();
        protected override byte[] ComputeHashCore(ReadOnlySpan<byte> source) => HashData(KeyValue, source);
        public static byte[] HashData(byte[] key, byte[] source) => CryptographicOperations.HmacData(HashAlgorithmName.SHA512, key, source);
        public static byte[] HashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source) => CryptographicOperations.HmacData(HashAlgorithmName.SHA512, key, source);
        public static int HashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, Span<byte> destination) => CryptographicOperations.HmacData(HashAlgorithmName.SHA512, key, source, destination);
        public static bool TryHashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten) => CryptographicOperations.TryHmacData(HashAlgorithmName.SHA512, key, source, destination, out bytesWritten);
        public static byte[] HashData(byte[] key, Stream source) => CryptographicOperations.HmacData(HashAlgorithmName.SHA512, key, source);
        public static byte[] HashData(ReadOnlySpan<byte> key, Stream source) => CryptographicOperations.HmacData(HashAlgorithmName.SHA512, key, source);
        public static int HashData(ReadOnlySpan<byte> key, Stream source, Span<byte> destination) => CryptographicOperations.HmacData(HashAlgorithmName.SHA512, key, source, destination);
        public static bool Verify(byte[] key, byte[] source, byte[] hash) => CryptographicOperations.VerifyHmac(HashAlgorithmName.SHA512, key, source, hash);
        public static bool Verify(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, ReadOnlySpan<byte> hash) => CryptographicOperations.VerifyHmac(HashAlgorithmName.SHA512, key, source, hash);
        public static bool Verify(byte[] key, Stream source, byte[] hash) => CryptographicOperations.VerifyHmac(HashAlgorithmName.SHA512, key, source, hash);
        public static bool Verify(ReadOnlySpan<byte> key, Stream source, ReadOnlySpan<byte> hash) => CryptographicOperations.VerifyHmac(HashAlgorithmName.SHA512, key, source, hash);
        public static ValueTask<byte[]> HashDataAsync(byte[] key, Stream source, CancellationToken cancellationToken = default) => CryptographicOperations.HmacDataAsync(HashAlgorithmName.SHA512, key, source, cancellationToken);
        public static ValueTask<byte[]> HashDataAsync(ReadOnlyMemory<byte> key, Stream source, CancellationToken cancellationToken = default) => CryptographicOperations.HmacDataAsync(HashAlgorithmName.SHA512, key, source, cancellationToken);
        public static ValueTask<int> HashDataAsync(ReadOnlyMemory<byte> key, Stream source, Memory<byte> destination, CancellationToken cancellationToken = default) => CryptographicOperations.HmacDataAsync(HashAlgorithmName.SHA512, key, source, destination, cancellationToken);
        public static ValueTask<bool> VerifyAsync(byte[] key, Stream source, byte[] hash, CancellationToken cancellationToken = default) => CryptographicOperations.VerifyHmacAsync(HashAlgorithmName.SHA512, key, source, hash, cancellationToken);
        public static ValueTask<bool> VerifyAsync(ReadOnlyMemory<byte> key, Stream source, ReadOnlyMemory<byte> hash, CancellationToken cancellationToken = default) => CryptographicOperations.VerifyHmacAsync(HashAlgorithmName.SHA512, key, source, hash, cancellationToken);
    }

    public class HMACSHA1 : HMAC
    {
        public const int HashSizeInBits = 160;
        public const int HashSizeInBytes = 20;

        public HMACSHA1() : this(RandomNumberGenerator.GetBytes(64)) { }
        public HMACSHA1(byte[] key) : this(key, false) { }
        public HMACSHA1(byte[] key, bool useManagedSha1) { HashName = "SHA1"; HashSizeValue = HashSizeInBits; KeyValue = key ?? throw new ArgumentNullException("key"); }
        public override byte[] Key { get => base.Key; set => base.Key = value; }
        public override void Initialize() => base.Initialize();
        protected override byte[] ComputeHashCore(ReadOnlySpan<byte> source) => HashData(KeyValue, source);
        public static byte[] HashData(byte[] key, byte[] source) => CryptographicOperations.HmacData(HashAlgorithmName.SHA1, key, source);
        public static byte[] HashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source) => CryptographicOperations.HmacData(HashAlgorithmName.SHA1, key, source);
        public static int HashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, Span<byte> destination) => CryptographicOperations.HmacData(HashAlgorithmName.SHA1, key, source, destination);
        public static bool TryHashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten) => CryptographicOperations.TryHmacData(HashAlgorithmName.SHA1, key, source, destination, out bytesWritten);
        public static byte[] HashData(byte[] key, Stream source) => CryptographicOperations.HmacData(HashAlgorithmName.SHA1, key, source);
        public static byte[] HashData(ReadOnlySpan<byte> key, Stream source) => CryptographicOperations.HmacData(HashAlgorithmName.SHA1, key, source);
        public static int HashData(ReadOnlySpan<byte> key, Stream source, Span<byte> destination) => CryptographicOperations.HmacData(HashAlgorithmName.SHA1, key, source, destination);
        public static bool Verify(byte[] key, byte[] source, byte[] hash) => CryptographicOperations.VerifyHmac(HashAlgorithmName.SHA1, key, source, hash);
        public static bool Verify(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, ReadOnlySpan<byte> hash) => CryptographicOperations.VerifyHmac(HashAlgorithmName.SHA1, key, source, hash);
        public static bool Verify(byte[] key, Stream source, byte[] hash) => CryptographicOperations.VerifyHmac(HashAlgorithmName.SHA1, key, source, hash);
        public static bool Verify(ReadOnlySpan<byte> key, Stream source, ReadOnlySpan<byte> hash) => CryptographicOperations.VerifyHmac(HashAlgorithmName.SHA1, key, source, hash);
        public static ValueTask<byte[]> HashDataAsync(byte[] key, Stream source, CancellationToken cancellationToken = default) => CryptographicOperations.HmacDataAsync(HashAlgorithmName.SHA1, key, source, cancellationToken);
        public static ValueTask<byte[]> HashDataAsync(ReadOnlyMemory<byte> key, Stream source, CancellationToken cancellationToken = default) => CryptographicOperations.HmacDataAsync(HashAlgorithmName.SHA1, key, source, cancellationToken);
        public static ValueTask<int> HashDataAsync(ReadOnlyMemory<byte> key, Stream source, Memory<byte> destination, CancellationToken cancellationToken = default) => CryptographicOperations.HmacDataAsync(HashAlgorithmName.SHA1, key, source, destination, cancellationToken);
        public static ValueTask<bool> VerifyAsync(byte[] key, Stream source, byte[] hash, CancellationToken cancellationToken = default) => CryptographicOperations.VerifyHmacAsync(HashAlgorithmName.SHA1, key, source, hash, cancellationToken);
        public static ValueTask<bool> VerifyAsync(ReadOnlyMemory<byte> key, Stream source, ReadOnlyMemory<byte> hash, CancellationToken cancellationToken = default) => CryptographicOperations.VerifyHmacAsync(HashAlgorithmName.SHA1, key, source, hash, cancellationToken);
    }

    /// <summary>
    /// 标准 PBKDF2 密钥派生函数（RFC 2898，支持 SHA1/SHA256/SHA384/SHA512，纯 C# 零 CRT）。
    /// </summary>
    public class Rfc2898DeriveBytes : DeriveBytes
    {
        private readonly byte[] _password;
        private byte[] _salt;
        private int _iterations;
        private readonly HashAlgorithmName _hashAlgorithm;
        private int _bytesReturned;

        public Rfc2898DeriveBytes(byte[] password, byte[] salt, int iterations)
            : this(password, salt, iterations, HashAlgorithmName.SHA1) { }

        public Rfc2898DeriveBytes(byte[] password, byte[] salt, int iterations, HashAlgorithmName hashAlgorithm)
        {
            if (password == null) throw new ArgumentNullException("password");
            if (salt == null) throw new ArgumentNullException("salt");
            if (iterations <= 0) throw new ArgumentOutOfRangeException("iterations");
            _password = new byte[password.Length];
            for (int i = 0; i < password.Length; i++) _password[i] = password[i];
            _salt = new byte[salt.Length];
            for (int i = 0; i < salt.Length; i++) _salt[i] = salt[i];
            _iterations = iterations;
            _hashAlgorithm = hashAlgorithm;
        }

        public Rfc2898DeriveBytes(string password, byte[] salt)
            : this(password, salt, 1000, HashAlgorithmName.SHA1) { }

        public Rfc2898DeriveBytes(string password, byte[] salt, int iterations)
            : this(password, salt, iterations, HashAlgorithmName.SHA1) { }

        public Rfc2898DeriveBytes(string password, byte[] salt, int iterations, HashAlgorithmName hashAlgorithm)
            : this(Encoding.UTF8.GetBytes(password ?? throw new ArgumentNullException("password")), salt, iterations, hashAlgorithm) { }

        public Rfc2898DeriveBytes(string password, int saltSize)
            : this(password, saltSize, 1000, HashAlgorithmName.SHA1) { }

        public Rfc2898DeriveBytes(string password, int saltSize, int iterations)
            : this(password, saltSize, iterations, HashAlgorithmName.SHA1) { }

        public Rfc2898DeriveBytes(string password, int saltSize, int iterations, HashAlgorithmName hashAlgorithm)
        {
            if (password == null) throw new ArgumentNullException("password");
            if (saltSize < 0) throw new ArgumentOutOfRangeException("saltSize");
            if (iterations <= 0) throw new ArgumentOutOfRangeException("iterations");
            _password = Encoding.UTF8.GetBytes(password);
            _salt = RandomNumberGenerator.GetBytes(saltSize);
            _iterations = iterations;
            _hashAlgorithm = hashAlgorithm;
        }

        public HashAlgorithmName HashAlgorithm => _hashAlgorithm;

        public int IterationCount
        {
            get => _iterations;
            set
            {
                if (value <= 0) throw new ArgumentOutOfRangeException("value");
                _iterations = value;
                Reset();
            }
        }

        public byte[] Salt
        {
            get
            {
                byte[] copy = new byte[_salt.Length];
                for (int i = 0; i < _salt.Length; i++) copy[i] = _salt[i];
                return copy;
            }
            set
            {
                if (value == null) throw new ArgumentNullException("value");
                _salt = new byte[value.Length];
                for (int i = 0; i < value.Length; i++) _salt[i] = value[i];
                Reset();
            }
        }

        public override byte[] GetBytes(int cb)
        {
            if (cb < 0) throw new ArgumentOutOfRangeException("cb");
            if (cb == 0) return Array.Empty<byte>();
            int total = _bytesReturned + cb;
            byte[] all = Pbkdf2((ReadOnlySpan<byte>)_password, (ReadOnlySpan<byte>)_salt, _iterations, _hashAlgorithm, total);
            byte[] res = new byte[cb];
            for (int i = 0; i < cb; i++) res[i] = all[_bytesReturned + i];
            _bytesReturned = total;
            return res;
        }

        public override void Reset() => _bytesReturned = 0;

        public byte[] CryptDeriveKey(string algname, string alghashname, int keySize, byte[] rgbIV)
            => throw new NotSupportedException("CryptDeriveKey is not supported.");

        protected override void Dispose(bool disposing)
        {
            if (disposing && _password != null)
            {
                CryptographicOperations.ZeroMemory(_password);
            }
            base.Dispose(disposing);
        }

        public static byte[] Pbkdf2(byte[] password, byte[] salt, int iterations, HashAlgorithmName hashAlgorithm, int outputLength)
            => Pbkdf2((ReadOnlySpan<byte>)(password ?? throw new ArgumentNullException("password")), (ReadOnlySpan<byte>)(salt ?? throw new ArgumentNullException("salt")), iterations, hashAlgorithm, outputLength);

        public static byte[] Pbkdf2(string password, byte[] salt, int iterations, HashAlgorithmName hashAlgorithm, int outputLength)
            => Pbkdf2(Encoding.UTF8.GetBytes(password ?? throw new ArgumentNullException("password")), salt, iterations, hashAlgorithm, outputLength);

        public static byte[] Pbkdf2(ReadOnlySpan<char> password, ReadOnlySpan<byte> salt, int iterations, HashAlgorithmName hashAlgorithm, int outputLength)
            => Pbkdf2((ReadOnlySpan<byte>)Encoding.UTF8.GetBytes(new string(password)), salt, iterations, hashAlgorithm, outputLength);

        public static void Pbkdf2(ReadOnlySpan<byte> password, ReadOnlySpan<byte> salt, Span<byte> destination, int iterations, HashAlgorithmName hashAlgorithm)
        {
            byte[] res = Pbkdf2(password, salt, iterations, hashAlgorithm, destination.Length);
            for (int i = 0; i < res.Length; i++) destination[i] = res[i];
        }

        public static void Pbkdf2(ReadOnlySpan<char> password, ReadOnlySpan<byte> salt, Span<byte> destination, int iterations, HashAlgorithmName hashAlgorithm)
            => Pbkdf2((ReadOnlySpan<byte>)Encoding.UTF8.GetBytes(new string(password)), salt, destination, iterations, hashAlgorithm);

        public static byte[] Pbkdf2(ReadOnlySpan<byte> password, ReadOnlySpan<byte> salt, int iterations, HashAlgorithmName hashAlgorithm, int outputLength)
        {
            if (iterations <= 0) throw new ArgumentOutOfRangeException("iterations");
            if (outputLength < 0) throw new ArgumentOutOfRangeException("outputLength");
            if (outputLength == 0) return Array.Empty<byte>();

            byte[] result = new byte[outputLength];
            int pos = 0;
            uint blockIndex = 1;
            byte[] saltAndIdx = new byte[salt.Length + 4];
            for (int i = 0; i < salt.Length; i++) saltAndIdx[i] = salt[i];

            while (pos < outputLength)
            {
                saltAndIdx[salt.Length] = (byte)(blockIndex >> 24);
                saltAndIdx[salt.Length + 1] = (byte)(blockIndex >> 16);
                saltAndIdx[salt.Length + 2] = (byte)(blockIndex >> 8);
                saltAndIdx[salt.Length + 3] = (byte)blockIndex;

                byte[] u = CryptographicOperations.HmacData(hashAlgorithm, password, (ReadOnlySpan<byte>)saltAndIdx);
                byte[] t = new byte[u.Length];
                for (int i = 0; i < u.Length; i++) t[i] = u[i];

                for (int iter = 1; iter < iterations; iter++)
                {
                    u = CryptographicOperations.HmacData(hashAlgorithm, password, (ReadOnlySpan<byte>)u);
                    for (int i = 0; i < t.Length; i++) t[i] ^= u[i];
                }

                int take = outputLength - pos;
                if (take > t.Length) take = t.Length;
                for (int i = 0; i < take; i++) result[pos + i] = t[i];
                pos += take;
                blockIndex++;
            }
            return result;
        }
    }

    /// <summary>
    /// 标准 HKDF 密钥派生函数（RFC 5869，纯 C# 零 CRT）。
    /// </summary>
    public static class HKDF
    {
        public static byte[] Extract(HashAlgorithmName hashAlgorithmName, byte[] ikm, byte[] salt = null)
            => Extract(hashAlgorithmName, (ReadOnlySpan<byte>)(ikm ?? throw new ArgumentNullException("ikm")), salt == null ? ReadOnlySpan<byte>.Empty : (ReadOnlySpan<byte>)salt);

        public static byte[] Extract(HashAlgorithmName hashAlgorithmName, ReadOnlySpan<byte> ikm, ReadOnlySpan<byte> salt = default)
        {
            if (salt.Length == 0)
            {
                int hashLen = hashAlgorithmName == HashAlgorithmName.SHA512 ? 64 : (hashAlgorithmName == HashAlgorithmName.SHA384 ? 48 : (hashAlgorithmName == HashAlgorithmName.SHA1 ? 20 : 32));
                byte[] zeroSalt = new byte[hashLen];
                return CryptographicOperations.HmacData(hashAlgorithmName, (ReadOnlySpan<byte>)zeroSalt, ikm);
            }
            return CryptographicOperations.HmacData(hashAlgorithmName, salt, ikm);
        }

        public static int Extract(HashAlgorithmName hashAlgorithmName, ReadOnlySpan<byte> ikm, ReadOnlySpan<byte> salt, Span<byte> prk)
        {
            byte[] res = Extract(hashAlgorithmName, ikm, salt);
            if (prk.Length < res.Length) throw new ArgumentException("Destination is too short.", "prk");
            for (int i = 0; i < res.Length; i++) prk[i] = res[i];
            return res.Length;
        }

        public static byte[] Expand(HashAlgorithmName hashAlgorithmName, byte[] prk, int outputLength, byte[] info = null)
            => Expand(hashAlgorithmName, (ReadOnlySpan<byte>)(prk ?? throw new ArgumentNullException("prk")), outputLength, info == null ? ReadOnlySpan<byte>.Empty : (ReadOnlySpan<byte>)info);

        public static byte[] Expand(HashAlgorithmName hashAlgorithmName, ReadOnlySpan<byte> prk, int outputLength, ReadOnlySpan<byte> info = default)
        {
            if (outputLength < 0) throw new ArgumentOutOfRangeException("outputLength");
            if (outputLength == 0) return Array.Empty<byte>();
            byte[] okm = new byte[outputLength];
            byte[] prev = Array.Empty<byte>();
            int pos = 0;
            byte counter = 1;
            while (pos < outputLength)
            {
                byte[] input = new byte[prev.Length + info.Length + 1];
                for (int i = 0; i < prev.Length; i++) input[i] = prev[i];
                for (int i = 0; i < info.Length; i++) input[prev.Length + i] = info[i];
                input[prev.Length + info.Length] = counter++;
                prev = CryptographicOperations.HmacData(hashAlgorithmName, prk, (ReadOnlySpan<byte>)input);
                int take = outputLength - pos;
                if (take > prev.Length) take = prev.Length;
                for (int i = 0; i < take; i++) okm[pos + i] = prev[i];
                pos += take;
            }
            return okm;
        }

        public static void Expand(HashAlgorithmName hashAlgorithmName, ReadOnlySpan<byte> prk, Span<byte> output, ReadOnlySpan<byte> info = default)
        {
            byte[] okm = Expand(hashAlgorithmName, prk, output.Length, info);
            for (int i = 0; i < okm.Length; i++) output[i] = okm[i];
        }

        public static byte[] DeriveKey(HashAlgorithmName hashAlgorithmName, byte[] ikm, int outputLength, byte[] salt = null, byte[] info = null)
            => Expand(hashAlgorithmName, Extract(hashAlgorithmName, ikm, salt), outputLength, info);

        public static void DeriveKey(HashAlgorithmName hashAlgorithmName, ReadOnlySpan<byte> ikm, Span<byte> output, ReadOnlySpan<byte> salt = default, ReadOnlySpan<byte> info = default)
        {
            byte[] prk = Extract(hashAlgorithmName, ikm, salt);
            Expand(hashAlgorithmName, (ReadOnlySpan<byte>)prk, output, info);
        }
    }

    /// <summary>
    /// 标准 FIPS-197 AES-128/192/256 对称分组加密（支持 CBC/ECB + PKCS7 填充，纯 C# 零 CRT）。
    /// </summary>
    public class Aes : SymmetricAlgorithm
    {
        private static readonly byte[] SBox = new byte[256]
        {
            0x63,0x7c,0x77,0x7b,0xf2,0x6b,0x6f,0xc5,0x30,0x01,0x67,0x2b,0xfe,0xd7,0xab,0x76,
            0xca,0x82,0xc9,0x7d,0xfa,0x59,0x47,0xf0,0xad,0xd4,0xa2,0xaf,0x9c,0xa4,0x72,0xc0,
            0xb7,0xfd,0x93,0x26,0x36,0x3f,0xf7,0xcc,0x34,0xa5,0xe5,0xf1,0x71,0xd8,0x31,0x15,
            0x04,0xc7,0x23,0xc3,0x18,0x96,0x05,0x9a,0x07,0x12,0x80,0xe2,0xeb,0x27,0xb2,0x75,
            0x09,0x83,0x2c,0x1a,0x1b,0x6e,0x5a,0xa0,0x52,0x3b,0xd6,0xb3,0x29,0xe3,0x2f,0x84,
            0x53,0xd1,0x00,0xed,0x20,0xfc,0xb1,0x5b,0x6a,0xcb,0xbe,0x39,0x4a,0x4c,0x58,0xcf,
            0xd0,0xef,0xaa,0xfb,0x43,0x4d,0x33,0x85,0x45,0xf9,0x02,0x7f,0x50,0x3c,0x9f,0xa8,
            0x51,0xa3,0x40,0x8f,0x92,0x9d,0x38,0xf5,0xbc,0xb6,0xda,0x21,0x10,0xff,0xf3,0xd2,
            0xcd,0x0c,0x13,0xec,0x5f,0x97,0x44,0x17,0xc4,0xa7,0x7e,0x3d,0x64,0x5d,0x19,0x73,
            0x60,0x81,0x4f,0xdc,0x22,0x2a,0x90,0x88,0x46,0xee,0xb8,0x14,0xde,0x5e,0x0b,0xdb,
            0xe0,0x32,0x3a,0x0a,0x49,0x06,0x24,0x5c,0xc2,0xd3,0xac,0x62,0x91,0x95,0xe4,0x79,
            0xe7,0xc8,0x37,0x6d,0x8d,0xd5,0x4e,0xa9,0x6c,0x56,0xf4,0xea,0x65,0x7a,0xae,0x08,
            0xba,0x78,0x25,0x2e,0x1c,0xa6,0xb4,0xc6,0xe8,0xdd,0x74,0x1f,0x4b,0xbd,0x8b,0x8a,
            0x70,0x3e,0xb5,0x66,0x48,0x03,0xf6,0x0e,0x61,0x35,0x57,0xb9,0x86,0xc1,0x1d,0x9e,
            0xe1,0xf8,0x98,0x11,0x69,0xd9,0x8e,0x94,0x9b,0x1e,0x87,0xe9,0xce,0x55,0x28,0xdf,
            0x8c,0xa1,0x89,0x0d,0xbf,0xe6,0x42,0x68,0x41,0x99,0x2d,0x0f,0xb0,0x54,0xbb,0x16
        };

        private static readonly byte[] InvSBox = new byte[256]
        {
            0x52,0x09,0x6a,0xd5,0x30,0x36,0xa5,0x38,0xbf,0x40,0xa3,0x9e,0x81,0xf3,0xd7,0xfb,
            0x7c,0xe3,0x39,0x82,0x9b,0x2f,0xff,0x87,0x34,0x8e,0x43,0x44,0xc4,0xde,0xe9,0xcb,
            0x54,0x7b,0x94,0x32,0xa6,0xc2,0x23,0x3d,0xee,0x4c,0x95,0x0b,0x42,0xfa,0xc3,0x4e,
            0x08,0x2e,0xa1,0x66,0x28,0xd9,0x24,0xb2,0x76,0x5b,0xa2,0x49,0x6d,0x8b,0xd1,0x25,
            0x72,0xf8,0xf6,0x64,0x86,0x68,0x98,0x16,0xd4,0xa4,0x5c,0xcc,0x5d,0x65,0xb6,0x92,
            0x6c,0x70,0x48,0x50,0xfd,0xed,0xb9,0xda,0x5e,0x15,0x46,0x57,0xa7,0x8d,0x9d,0x84,
            0x90,0xd8,0xab,0x00,0x8c,0xbc,0xd3,0x0a,0xf7,0xe4,0x58,0x05,0xb8,0xb3,0x45,0x06,
            0xd0,0x2c,0x1e,0x8f,0xca,0x3f,0x0f,0x02,0xc1,0xaf,0xbd,0x03,0x01,0x13,0x8a,0x6b,
            0x3a,0x91,0x11,0x41,0x4f,0x67,0xdc,0xea,0x97,0xf2,0xcf,0xce,0xf0,0xb4,0xe6,0x73,
            0x96,0xac,0x74,0x22,0xe7,0xad,0x35,0x85,0xe2,0xf9,0x37,0xe8,0x1c,0x75,0xdf,0x6e,
            0x47,0xf1,0x1a,0x71,0x1d,0x29,0xc5,0x89,0x6f,0xb7,0x62,0x0e,0xaa,0x18,0xbe,0x1b,
            0xfc,0x56,0x3e,0x4b,0xc6,0xd2,0x79,0x20,0x9a,0xdb,0xc0,0xfe,0x78,0xcd,0x5a,0xf4,
            0x1f,0xdd,0xa8,0x33,0x88,0x07,0xc7,0x31,0xb1,0x12,0x10,0x59,0x27,0x80,0xec,0x5f,
            0x60,0x51,0x7f,0xa9,0x19,0xb5,0x4a,0x0d,0x2d,0xe5,0x7a,0x9f,0x93,0xc9,0x9c,0xef,
            0xa0,0xe0,0x3b,0x4d,0xae,0x2a,0xf5,0xb0,0xc8,0xeb,0xbb,0x3c,0x83,0x53,0x99,0x61,
            0x17,0x2b,0x04,0x7e,0xba,0x77,0xd6,0x26,0xe1,0x69,0x14,0x63,0x55,0x21,0x0c,0x7d
        };

        private static readonly byte[] Rcon = new byte[] { 0x00, 0x01, 0x02, 0x04, 0x08, 0x10, 0x20, 0x40, 0x80, 0x1b, 0x36 };

        protected Aes()
        {
            BlockSizeValue = 128;
            FeedbackSizeValue = 8;
            KeySizeValue = 256;
            LegalBlockSizesValue = new KeySizes[] { new KeySizes(128, 128, 0) };
            LegalKeySizesValue = new KeySizes[] { new KeySizes(128, 256, 64) };
            ModeValue = CipherMode.CBC;
            PaddingValue = PaddingMode.PKCS7;
            GenerateKey();
            GenerateIV();
        }

        public static new Aes Create() => new Aes();
        public static new Aes Create(string algorithmName) => new Aes();
        public override void GenerateKey() => KeyValue = RandomNumberGenerator.GetBytes(KeySizeValue / 8);
        public override void GenerateIV() => IVValue = RandomNumberGenerator.GetBytes(16);

        public override ICryptoTransform CreateEncryptor(byte[] rgbKey, byte[] rgbIV)
            => new AesTransform(rgbKey, rgbIV, ModeValue, PaddingValue, encrypt: true);

        public override ICryptoTransform CreateDecryptor(byte[] rgbKey, byte[] rgbIV)
            => new AesTransform(rgbKey, rgbIV, ModeValue, PaddingValue, encrypt: false);

        protected override bool TryEncryptEcbCore(ReadOnlySpan<byte> plaintext, Span<byte> destination, PaddingMode paddingMode, out int bytesWritten)
        {
            byte[] res = EncryptEcb(plaintext.ToArray(), paddingMode);
            if (destination.Length < res.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < res.Length; i++) destination[i] = res[i];
            bytesWritten = res.Length;
            return true;
        }

        protected override bool TryDecryptEcbCore(ReadOnlySpan<byte> ciphertext, Span<byte> destination, PaddingMode paddingMode, out int bytesWritten)
        {
            byte[] res = DecryptEcb(ciphertext.ToArray(), paddingMode);
            if (destination.Length < res.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < res.Length; i++) destination[i] = res[i];
            bytesWritten = res.Length;
            return true;
        }

        protected override bool TryEncryptCbcCore(ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> iv, Span<byte> destination, PaddingMode paddingMode, out int bytesWritten)
        {
            byte[] res = EncryptCbc(plaintext.ToArray(), iv.ToArray(), paddingMode);
            if (destination.Length < res.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < res.Length; i++) destination[i] = res[i];
            bytesWritten = res.Length;
            return true;
        }

        protected override bool TryDecryptCbcCore(ReadOnlySpan<byte> ciphertext, ReadOnlySpan<byte> iv, Span<byte> destination, PaddingMode paddingMode, out int bytesWritten)
        {
            byte[] res = DecryptCbc(ciphertext.ToArray(), iv.ToArray(), paddingMode);
            if (destination.Length < res.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < res.Length; i++) destination[i] = res[i];
            bytesWritten = res.Length;
            return true;
        }

        protected override bool TryEncryptCfbCore(ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> iv, Span<byte> destination, PaddingMode paddingMode, int feedbackSizeInBits, out int bytesWritten)
        {
            byte[] res = EncryptCfb(plaintext.ToArray(), iv.ToArray(), paddingMode, feedbackSizeInBits);
            if (destination.Length < res.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < res.Length; i++) destination[i] = res[i];
            bytesWritten = res.Length;
            return true;
        }

        protected override bool TryDecryptCfbCore(ReadOnlySpan<byte> ciphertext, ReadOnlySpan<byte> iv, Span<byte> destination, PaddingMode paddingMode, int feedbackSizeInBits, out int bytesWritten)
        {
            byte[] res = DecryptCfb(ciphertext.ToArray(), iv.ToArray(), paddingMode, feedbackSizeInBits);
            if (destination.Length < res.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < res.Length; i++) destination[i] = res[i];
            bytesWritten = res.Length;
            return true;
        }

        private sealed class AesTransform : ICryptoTransform
        {
            private readonly byte[] _roundKeys;
            private readonly int _nr;
            private readonly byte[] _iv;
            private readonly CipherMode _mode;
            private readonly PaddingMode _padding;
            private readonly bool _encrypt;

            public AesTransform(byte[] key, byte[] iv, CipherMode mode, PaddingMode padding, bool encrypt)
            {
                if (key == null) throw new ArgumentNullException("rgbKey");
                _roundKeys = ExpandKey(key, out _nr);
                _mode = mode;
                _padding = padding;
                _encrypt = encrypt;
                _iv = new byte[16];
                if (iv != null)
                {
                    if (iv.Length != 16) throw new CryptographicException("IV must be 16 bytes.");
                    for (int i = 0; i < 16; i++) _iv[i] = iv[i];
                }
            }

            public int InputBlockSize => 16;
            public int OutputBlockSize => 16;
            public bool CanTransformMultipleBlocks => true;
            public bool CanReuseTransform => false;

            public int TransformBlock(byte[] inputBuffer, int inputOffset, int inputCount, byte[] outputBuffer, int outputOffset)
            {
                if (inputBuffer == null) throw new ArgumentNullException("inputBuffer");
                if (outputBuffer == null) throw new ArgumentNullException("outputBuffer");
                if ((inputCount % 16) != 0) throw new CryptographicException("Input count must be a multiple of block size.");

                byte[] block = new byte[16];
                for (int off = 0; off < inputCount; off += 16)
                {
                    if (_encrypt)
                    {
                        for (int i = 0; i < 16; i++)
                            block[i] = _mode == CipherMode.CBC ? (byte)(inputBuffer[inputOffset + off + i] ^ _iv[i]) : inputBuffer[inputOffset + off + i];
                        EncryptBlock(block, _roundKeys, _nr);
                        for (int i = 0; i < 16; i++)
                        {
                            outputBuffer[outputOffset + off + i] = block[i];
                            if (_mode == CipherMode.CBC) _iv[i] = block[i];
                        }
                    }
                    else
                    {
                        for (int i = 0; i < 16; i++) block[i] = inputBuffer[inputOffset + off + i];
                        DecryptBlock(block, _roundKeys, _nr);
                        for (int i = 0; i < 16; i++)
                        {
                            byte plain = _mode == CipherMode.CBC ? (byte)(block[i] ^ _iv[i]) : block[i];
                            if (_mode == CipherMode.CBC) _iv[i] = inputBuffer[inputOffset + off + i];
                            outputBuffer[outputOffset + off + i] = plain;
                        }
                    }
                }
                return inputCount;
            }

            public byte[] TransformFinalBlock(byte[] inputBuffer, int inputOffset, int inputCount)
            {
                if (inputBuffer == null) throw new ArgumentNullException("inputBuffer");
                byte[] slice = new byte[inputCount];
                for (int i = 0; i < inputCount; i++) slice[i] = inputBuffer[inputOffset + i];
                if (_encrypt)
                {
                    byte[] padded = ApplyPadding(slice, _padding);
                    byte[] output = new byte[padded.Length];
                    if (padded.Length > 0) TransformBlock(padded, 0, padded.Length, output, 0);
                    return output;
                }
                else
                {
                    if ((inputCount % 16) != 0) throw new CryptographicException("Invalid AES ciphertext length.");
                    if (inputCount == 0) return Array.Empty<byte>();
                    byte[] output = new byte[inputCount];
                    TransformBlock(slice, 0, inputCount, output, 0);
                    return RemovePadding(output, _padding);
                }
            }

            public void Dispose()
            {
                CryptographicOperations.ZeroMemory(_roundKeys);
                CryptographicOperations.ZeroMemory(_iv);
            }
        }

        // RFC 3394 AES Key Wrap & RFC 5649 AES Key Wrap with Padding
        public static int GetKeyWrapLength(int plaintextLength)
        {
            if (plaintextLength < 16 || (plaintextLength % 8) != 0)
                throw new ArgumentException("Plaintext length must be at least 16 bytes and a multiple of 8 bytes.", "plaintextLength");
            return plaintextLength + 8;
        }

        public static int GetKeyWrapPaddedLength(int plaintextLength)
        {
            if (plaintextLength <= 0)
                throw new ArgumentOutOfRangeException("plaintextLength");
            int padded = (plaintextLength + 7) & ~7;
            return padded + 8;
        }

        public byte[] EncryptKeyWrap(byte[] plaintext)
        {
            if (plaintext == null) throw new ArgumentNullException("plaintext");
            return EncryptKeyWrap((ReadOnlySpan<byte>)plaintext);
        }

        public byte[] EncryptKeyWrap(ReadOnlySpan<byte> plaintext)
        {
            byte[] dst = new byte[GetKeyWrapLength(plaintext.Length)];
            EncryptKeyWrap(plaintext, dst);
            return dst;
        }

        public void EncryptKeyWrap(ReadOnlySpan<byte> plaintext, Span<byte> destination)
        {
            int len = GetKeyWrapLength(plaintext.Length);
            if (destination.Length < len) throw new ArgumentException("Destination is too short.", "destination");
            byte[] rk = ExpandKey(Key, out int nr);
            int n = plaintext.Length / 8;
            byte[] a = new byte[8] { 0xA6, 0xA6, 0xA6, 0xA6, 0xA6, 0xA6, 0xA6, 0xA6 };
            byte[] r = new byte[n * 8];
            for (int i = 0; i < plaintext.Length; i++) r[i] = plaintext[i];
            byte[] b = new byte[16];
            for (int j = 0; j < 6; j++)
            {
                for (int i = 0; i < n; i++)
                {
                    for (int k = 0; k < 8; k++) { b[k] = a[k]; b[8 + k] = r[i * 8 + k]; }
                    EncryptBlock(b, rk, nr);
                    ulong t = (ulong)(n * j + i + 1);
                    for (int k = 0; k < 8; k++) { a[k] = (byte)(b[k] ^ (byte)(t >> (56 - k * 8))); r[i * 8 + k] = b[8 + k]; }
                }
            }
            for (int k = 0; k < 8; k++) destination[k] = a[k];
            for (int i = 0; i < r.Length; i++) destination[8 + i] = r[i];
        }

        public byte[] DecryptKeyWrap(byte[] ciphertext)
        {
            if (ciphertext == null) throw new ArgumentNullException("ciphertext");
            return DecryptKeyWrap((ReadOnlySpan<byte>)ciphertext);
        }

        public byte[] DecryptKeyWrap(ReadOnlySpan<byte> ciphertext)
        {
            if (ciphertext.Length < 24 || (ciphertext.Length % 8) != 0)
                throw new CryptographicException("Invalid AES key wrap ciphertext length.");
            byte[] dst = new byte[ciphertext.Length - 8];
            int written = DecryptKeyWrap(ciphertext, dst);
            if (written == dst.Length) return dst;
            byte[] trimmed = new byte[written];
            for (int i = 0; i < written; i++) trimmed[i] = dst[i];
            return trimmed;
        }

        public int DecryptKeyWrap(ReadOnlySpan<byte> ciphertext, Span<byte> destination)
        {
            if (!TryDecryptKeyWrap(ciphertext, destination, out int written))
                throw new CryptographicException("AES key wrap integrity check failed.");
            return written;
        }

        public bool TryDecryptKeyWrap(ReadOnlySpan<byte> ciphertext, Span<byte> destination, out int bytesWritten)
        {
            bytesWritten = 0;
            if (ciphertext.Length < 24 || (ciphertext.Length % 8) != 0) return false;
            int outLen = ciphertext.Length - 8;
            if (destination.Length < outLen) return false;
            byte[] rk = ExpandKey(Key, out int nr);
            int n = outLen / 8;
            byte[] a = new byte[8];
            for (int k = 0; k < 8; k++) a[k] = ciphertext[k];
            byte[] r = new byte[outLen];
            for (int i = 0; i < outLen; i++) r[i] = ciphertext[8 + i];
            byte[] b = new byte[16];
            for (int j = 5; j >= 0; j--)
            {
                for (int i = n - 1; i >= 0; i--)
                {
                    ulong t = (ulong)(n * j + i + 1);
                    for (int k = 0; k < 8; k++) { b[k] = (byte)(a[k] ^ (byte)(t >> (56 - k * 8))); b[8 + k] = r[i * 8 + k]; }
                    DecryptBlock(b, rk, nr);
                    for (int k = 0; k < 8; k++) { a[k] = b[k]; r[i * 8 + k] = b[8 + k]; }
                }
            }
            for (int k = 0; k < 8; k++) if (a[k] != 0xA6) return false;
            for (int i = 0; i < outLen; i++) destination[i] = r[i];
            bytesWritten = outLen;
            return true;
        }

        public byte[] EncryptKeyWrapPadded(byte[] plaintext)
        {
            if (plaintext == null) throw new ArgumentNullException("plaintext");
            return EncryptKeyWrapPadded((ReadOnlySpan<byte>)plaintext);
        }

        public byte[] EncryptKeyWrapPadded(ReadOnlySpan<byte> plaintext)
        {
            byte[] dst = new byte[GetKeyWrapPaddedLength(plaintext.Length)];
            EncryptKeyWrapPadded(plaintext, dst);
            return dst;
        }

        public void EncryptKeyWrapPadded(ReadOnlySpan<byte> plaintext, Span<byte> destination)
        {
            int outLen = GetKeyWrapPaddedLength(plaintext.Length);
            if (destination.Length < outLen) throw new ArgumentException("Destination is too short.", "destination");
            int mli = plaintext.Length;
            int paddedLen = (mli + 7) & ~7;
            byte[] padded = new byte[paddedLen];
            for (int i = 0; i < mli; i++) padded[i] = plaintext[i];
            byte[] a = new byte[8] { 0xA6, 0x59, 0x59, 0xA6, (byte)(mli >> 24), (byte)(mli >> 16), (byte)(mli >> 8), (byte)mli };
            byte[] rk = ExpandKey(Key, out int nr);
            if (paddedLen == 8)
            {
                byte[] block = new byte[16];
                for (int k = 0; k < 8; k++) { block[k] = a[k]; block[8 + k] = padded[k]; }
                EncryptBlock(block, rk, nr);
                for (int k = 0; k < 16; k++) destination[k] = block[k];
                return;
            }
            int n = paddedLen / 8;
            byte[] b = new byte[16];
            for (int j = 0; j < 6; j++)
            {
                for (int i = 0; i < n; i++)
                {
                    for (int k = 0; k < 8; k++) { b[k] = a[k]; b[8 + k] = padded[i * 8 + k]; }
                    EncryptBlock(b, rk, nr);
                    ulong t = (ulong)(n * j + i + 1);
                    for (int k = 0; k < 8; k++) { a[k] = (byte)(b[k] ^ (byte)(t >> (56 - k * 8))); padded[i * 8 + k] = b[8 + k]; }
                }
            }
            for (int k = 0; k < 8; k++) destination[k] = a[k];
            for (int i = 0; i < paddedLen; i++) destination[8 + i] = padded[i];
        }

        public byte[] DecryptKeyWrapPadded(byte[] ciphertext)
        {
            if (ciphertext == null) throw new ArgumentNullException("ciphertext");
            return DecryptKeyWrapPadded((ReadOnlySpan<byte>)ciphertext);
        }

        public byte[] DecryptKeyWrapPadded(ReadOnlySpan<byte> ciphertext)
        {
            if (ciphertext.Length < 16 || (ciphertext.Length % 8) != 0)
                throw new CryptographicException("Invalid AES padded key wrap ciphertext length.");
            byte[] tmp = new byte[ciphertext.Length - 8];
            int written = DecryptKeyWrapPadded(ciphertext, tmp);
            byte[] res = new byte[written];
            for (int i = 0; i < written; i++) res[i] = tmp[i];
            return res;
        }

        public int DecryptKeyWrapPadded(ReadOnlySpan<byte> ciphertext, Span<byte> destination)
        {
            if (!TryDecryptKeyWrapPadded(ciphertext, destination, out int written))
                throw new CryptographicException("AES padded key wrap integrity check failed.");
            return written;
        }

        public bool TryDecryptKeyWrapPadded(ReadOnlySpan<byte> ciphertext, Span<byte> destination, out int bytesWritten)
        {
            bytesWritten = 0;
            if (ciphertext.Length < 16 || (ciphertext.Length % 8) != 0) return false;
            byte[] rk = ExpandKey(Key, out int nr);
            byte[] a = new byte[8];
            byte[] r = new byte[ciphertext.Length - 8];
            if (ciphertext.Length == 16)
            {
                byte[] block = new byte[16];
                for (int k = 0; k < 16; k++) block[k] = ciphertext[k];
                DecryptBlock(block, rk, nr);
                for (int k = 0; k < 8; k++) { a[k] = block[k]; r[k] = block[8 + k]; }
            }
            else
            {
                int n = r.Length / 8;
                for (int k = 0; k < 8; k++) a[k] = ciphertext[k];
                for (int i = 0; i < r.Length; i++) r[i] = ciphertext[8 + i];
                byte[] b = new byte[16];
                for (int j = 5; j >= 0; j--)
                {
                    for (int i = n - 1; i >= 0; i--)
                    {
                        ulong t = (ulong)(n * j + i + 1);
                        for (int k = 0; k < 8; k++) { b[k] = (byte)(a[k] ^ (byte)(t >> (56 - k * 8))); b[8 + k] = r[i * 8 + k]; }
                        DecryptBlock(b, rk, nr);
                        for (int k = 0; k < 8; k++) { a[k] = b[k]; r[i * 8 + k] = b[8 + k]; }
                    }
                }
            }
            if (a[0] != 0xA6 || a[1] != 0x59 || a[2] != 0x59 || a[3] != 0xA6) return false;
            int mli = (a[4] << 24) | (a[5] << 16) | (a[6] << 8) | a[7];
            if (mli <= 0 || mli > r.Length || r.Length - mli > 7) return false;
            for (int i = mli; i < r.Length; i++) if (r[i] != 0) return false;
            if (destination.Length < mli) return false;
            for (int i = 0; i < mli; i++) destination[i] = r[i];
            bytesWritten = mli;
            return true;
        }

        public new byte[] EncryptCbc(byte[] plaintext, byte[] iv, PaddingMode paddingMode = PaddingMode.PKCS7)
        {
            if (plaintext == null) throw new ArgumentNullException("plaintext");
            if (iv == null || iv.Length != 16) throw new ArgumentException("IV must be 16 bytes.", "iv");
            byte[] padded = ApplyPadding(plaintext, paddingMode);
            byte[] roundKeys = ExpandKey(Key, out int nr);
            byte[] output = new byte[padded.Length];
            byte[] prev = new byte[16];
            for (int i = 0; i < 16; i++) prev[i] = iv[i];

            byte[] block = new byte[16];
            for (int off = 0; off < padded.Length; off += 16)
            {
                for (int i = 0; i < 16; i++) block[i] = (byte)(padded[off + i] ^ prev[i]);
                EncryptBlock(block, roundKeys, nr);
                for (int i = 0; i < 16; i++) { output[off + i] = block[i]; prev[i] = block[i]; }
            }
            return output;
        }

        public new byte[] DecryptCbc(byte[] ciphertext, byte[] iv, PaddingMode paddingMode = PaddingMode.PKCS7)
        {
            if (ciphertext == null || (ciphertext.Length % 16) != 0) throw new CryptographicException("Invalid AES ciphertext length.");
            if (iv == null || iv.Length != 16) throw new ArgumentException("IV must be 16 bytes.", "iv");
            byte[] roundKeys = ExpandKey(Key, out int nr);
            byte[] output = new byte[ciphertext.Length];
            byte[] prev = new byte[16];
            for (int i = 0; i < 16; i++) prev[i] = iv[i];

            byte[] block = new byte[16];
            for (int off = 0; off < ciphertext.Length; off += 16)
            {
                for (int i = 0; i < 16; i++) block[i] = ciphertext[off + i];
                DecryptBlock(block, roundKeys, nr);
                for (int i = 0; i < 16; i++)
                {
                    output[off + i] = (byte)(block[i] ^ prev[i]);
                    prev[i] = ciphertext[off + i];
                }
            }
            return RemovePadding(output, paddingMode);
        }

        public new byte[] EncryptEcb(byte[] plaintext, PaddingMode paddingMode = PaddingMode.PKCS7)
        {
            byte[] padded = ApplyPadding(plaintext ?? throw new ArgumentNullException("plaintext"), paddingMode);
            byte[] roundKeys = ExpandKey(Key, out int nr);
            byte[] output = new byte[padded.Length];
            byte[] block = new byte[16];
            for (int off = 0; off < padded.Length; off += 16)
            {
                for (int i = 0; i < 16; i++) block[i] = padded[off + i];
                EncryptBlock(block, roundKeys, nr);
                for (int i = 0; i < 16; i++) output[off + i] = block[i];
            }
            return output;
        }

        public new byte[] DecryptEcb(byte[] ciphertext, PaddingMode paddingMode = PaddingMode.PKCS7)
        {
            if (ciphertext == null || (ciphertext.Length % 16) != 0) throw new CryptographicException("Invalid AES ciphertext length.");
            byte[] roundKeys = ExpandKey(Key, out int nr);
            byte[] output = new byte[ciphertext.Length];
            byte[] block = new byte[16];
            for (int off = 0; off < ciphertext.Length; off += 16)
            {
                for (int i = 0; i < 16; i++) block[i] = ciphertext[off + i];
                DecryptBlock(block, roundKeys, nr);
                for (int i = 0; i < 16; i++) output[off + i] = block[i];
            }
            return RemovePadding(output, paddingMode);
        }

        public new byte[] EncryptCfb(byte[] plaintext, byte[] iv, PaddingMode paddingMode = PaddingMode.None, int feedbackSizeInBits = 128)
        {
            if (plaintext == null) throw new ArgumentNullException("plaintext");
            if (iv == null || iv.Length != 16) throw new ArgumentException("IV must be 16 bytes.", "iv");
            if (feedbackSizeInBits < 8 || feedbackSizeInBits > 128 || (feedbackSizeInBits % 8) != 0)
                throw new ArgumentOutOfRangeException("feedbackSizeInBits", "Feedback size must be a multiple of 8 between 8 and 128 bits.");

            int feedbackBytes = feedbackSizeInBits / 8;
            byte[] input = paddingMode == PaddingMode.None ? plaintext : ApplyPadding(plaintext, paddingMode);
            if (input.Length == 0) return Array.Empty<byte>();

            byte[] roundKeys = ExpandKey(Key, out int nr);
            byte[] output = new byte[input.Length];
            byte[] feedback = new byte[16];
            for (int i = 0; i < 16; i++) feedback[i] = iv[i];
            byte[] keystream = new byte[16];

            for (int off = 0; off < input.Length; off += feedbackBytes)
            {
                for (int i = 0; i < 16; i++) keystream[i] = feedback[i];
                EncryptBlock(keystream, roundKeys, nr);

                int take = input.Length - off;
                if (take > feedbackBytes) take = feedbackBytes;

                for (int i = 0; i < take; i++)
                    output[off + i] = (byte)(input[off + i] ^ keystream[i]);

                if (feedbackBytes == 16)
                {
                    for (int i = 0; i < take; i++) feedback[i] = output[off + i];
                }
                else
                {
                    int keep = 16 - take;
                    for (int i = 0; i < keep; i++) feedback[i] = feedback[i + take];
                    for (int i = 0; i < take; i++) feedback[keep + i] = output[off + i];
                }
            }
            return output;
        }

        public new byte[] DecryptCfb(byte[] ciphertext, byte[] iv, PaddingMode paddingMode = PaddingMode.None, int feedbackSizeInBits = 128)
        {
            if (ciphertext == null) throw new ArgumentNullException("ciphertext");
            if (iv == null || iv.Length != 16) throw new ArgumentException("IV must be 16 bytes.", "iv");
            if (feedbackSizeInBits < 8 || feedbackSizeInBits > 128 || (feedbackSizeInBits % 8) != 0)
                throw new ArgumentOutOfRangeException("feedbackSizeInBits", "Feedback size must be a multiple of 8 between 8 and 128 bits.");
            if (paddingMode != PaddingMode.None && (ciphertext.Length % 16) != 0)
                throw new CryptographicException("Invalid AES ciphertext length.");
            if (ciphertext.Length == 0) return Array.Empty<byte>();

            int feedbackBytes = feedbackSizeInBits / 8;
            byte[] roundKeys = ExpandKey(Key, out int nr);
            byte[] output = new byte[ciphertext.Length];
            byte[] feedback = new byte[16];
            for (int i = 0; i < 16; i++) feedback[i] = iv[i];
            byte[] keystream = new byte[16];

            for (int off = 0; off < ciphertext.Length; off += feedbackBytes)
            {
                for (int i = 0; i < 16; i++) keystream[i] = feedback[i];
                EncryptBlock(keystream, roundKeys, nr);

                int take = ciphertext.Length - off;
                if (take > feedbackBytes) take = feedbackBytes;

                for (int i = 0; i < take; i++)
                    output[off + i] = (byte)(ciphertext[off + i] ^ keystream[i]);

                if (feedbackBytes == 16)
                {
                    for (int i = 0; i < take; i++) feedback[i] = ciphertext[off + i];
                }
                else
                {
                    int keep = 16 - take;
                    for (int i = 0; i < keep; i++) feedback[i] = feedback[i + take];
                    for (int i = 0; i < take; i++) feedback[keep + i] = ciphertext[off + i];
                }
            }
            return RemovePadding(output, paddingMode);
        }

        public byte[] EncryptCtr(byte[] plaintext, byte[] nonceCounter)
        {
            if (plaintext == null) throw new ArgumentNullException("plaintext");
            return TransformCtr(plaintext, nonceCounter);
        }

        public byte[] DecryptCtr(byte[] ciphertext, byte[] nonceCounter)
        {
            if (ciphertext == null) throw new ArgumentNullException("ciphertext");
            return TransformCtr(ciphertext, nonceCounter);
        }

        private byte[] TransformCtr(byte[] input, byte[] nonceCounter)
        {
            if (nonceCounter == null || nonceCounter.Length != 16)
                throw new ArgumentException("Nonce/counter must be 16 bytes.", "nonceCounter");
            if (input.Length == 0) return Array.Empty<byte>();

            byte[] roundKeys = ExpandKey(Key, out int nr);
            byte[] output = new byte[input.Length];
            byte[] counter = new byte[16];
            for (int i = 0; i < 16; i++) counter[i] = nonceCounter[i];
            byte[] keystream = new byte[16];

            for (int off = 0; off < input.Length; off += 16)
            {
                for (int i = 0; i < 16; i++) keystream[i] = counter[i];
                EncryptBlock(keystream, roundKeys, nr);

                int take = input.Length - off;
                if (take > 16) take = 16;
                for (int i = 0; i < take; i++)
                    output[off + i] = (byte)(input[off + i] ^ keystream[i]);

                for (int i = 15; i >= 0; i--)
                {
                    counter[i]++;
                    if (counter[i] != 0) break;
                }
            }
            return output;
        }

        private static byte[] ApplyPadding(byte[] data, PaddingMode mode)
        {
            if (mode == PaddingMode.None)
            {
                if ((data.Length % 16) != 0) throw new CryptographicException("Data length must be a multiple of 16 bytes when PaddingMode.None.");
                return data;
            }
            int pad = 16 - (data.Length % 16);
            byte[] res = new byte[data.Length + pad];
            for (int i = 0; i < data.Length; i++) res[i] = data[i];
            byte pv = mode == PaddingMode.PKCS7 ? (byte)pad : (byte)0;
            for (int i = data.Length; i < res.Length; i++) res[i] = pv;
            return res;
        }

        private static byte[] RemovePadding(byte[] data, PaddingMode mode)
        {
            if (mode != PaddingMode.PKCS7 || data.Length == 0) return data;
            int pad = data[data.Length - 1];
            if (pad < 1 || pad > 16 || pad > data.Length) throw new CryptographicException("Invalid PKCS7 padding.");
            for (int i = 0; i < pad; i++)
                if (data[data.Length - 1 - i] != pad) throw new CryptographicException("Invalid PKCS7 padding.");
            byte[] res = new byte[data.Length - pad];
            for (int i = 0; i < res.Length; i++) res[i] = data[i];
            return res;
        }

        private static byte[] ExpandKey(byte[] key, out int nr)
        {
            if (key == null || (key.Length != 16 && key.Length != 24 && key.Length != 32))
                throw new CryptographicException("AES key must be 128, 192, or 256 bits.");
            int nk = key.Length / 4;
            nr = nk + 6;
            byte[] w = new byte[16 * (nr + 1)];
            for (int i = 0; i < key.Length; i++) w[i] = key[i];
            int bytesGen = key.Length;
            int rconIdx = 1;
            byte[] temp = new byte[4];
            while (bytesGen < w.Length)
            {
                for (int i = 0; i < 4; i++) temp[i] = w[bytesGen - 4 + i];
                if (bytesGen % key.Length == 0)
                {
                    byte t = temp[0]; temp[0] = SBox[temp[1]]; temp[1] = SBox[temp[2]]; temp[2] = SBox[temp[3]]; temp[3] = SBox[t];
                    temp[0] ^= Rcon[rconIdx++];
                }
                else if (nk > 6 && (bytesGen % key.Length) == 16)
                {
                    for (int i = 0; i < 4; i++) temp[i] = SBox[temp[i]];
                }
                for (int i = 0; i < 4; i++) { w[bytesGen] = (byte)(w[bytesGen - key.Length] ^ temp[i]); bytesGen++; }
            }
            return w;
        }

        private static byte GMul(byte a, byte b)
        {
            byte p = 0;
            for (int i = 0; i < 8; i++)
            {
                if ((b & 1) != 0) p ^= a;
                bool hi = (a & 0x80) != 0;
                a <<= 1;
                if (hi) a ^= 0x1b;
                b >>= 1;
            }
            return p;
        }

        private static void EncryptBlock(byte[] s, byte[] rk, int nr)
        {
            for (int i = 0; i < 16; i++) s[i] ^= rk[i];
            for (int r = 1; r <= nr; r++)
            {
                for (int i = 0; i < 16; i++) s[i] = SBox[s[i]];
                // ShiftRows
                byte t = s[1]; s[1] = s[5]; s[5] = s[9]; s[9] = s[13]; s[13] = t;
                t = s[2]; s[2] = s[10]; s[10] = t; t = s[6]; s[6] = s[14]; s[14] = t;
                t = s[15]; s[15] = s[11]; s[11] = s[7]; s[7] = s[3]; s[3] = t;
                if (r < nr)
                {
                    for (int c = 0; c < 4; c++)
                    {
                        int o = c * 4;
                        byte a0 = s[o], a1 = s[o + 1], a2 = s[o + 2], a3 = s[o + 3];
                        s[o] = (byte)(GMul(a0, 2) ^ GMul(a1, 3) ^ a2 ^ a3);
                        s[o + 1] = (byte)(a0 ^ GMul(a1, 2) ^ GMul(a2, 3) ^ a3);
                        s[o + 2] = (byte)(a0 ^ a1 ^ GMul(a2, 2) ^ GMul(a3, 3));
                        s[o + 3] = (byte)(GMul(a0, 3) ^ a1 ^ a2 ^ GMul(a3, 2));
                    }
                }
                int ro = r * 16;
                for (int i = 0; i < 16; i++) s[i] ^= rk[ro + i];
            }
        }

        private static void DecryptBlock(byte[] s, byte[] rk, int nr)
        {
            int ro = nr * 16;
            for (int i = 0; i < 16; i++) s[i] ^= rk[ro + i];
            for (int r = nr - 1; r >= 0; r--)
            {
                // InvShiftRows
                byte t = s[13]; s[13] = s[9]; s[9] = s[5]; s[5] = s[1]; s[1] = t;
                t = s[2]; s[2] = s[10]; s[10] = t; t = s[6]; s[6] = s[14]; s[14] = t;
                t = s[3]; s[3] = s[7]; s[7] = s[11]; s[11] = s[15]; s[15] = t;
                for (int i = 0; i < 16; i++) s[i] = InvSBox[s[i]];
                ro = r * 16;
                for (int i = 0; i < 16; i++) s[i] ^= rk[ro + i];
                if (r > 0)
                {
                    for (int c = 0; c < 4; c++)
                    {
                        int o = c * 4;
                        byte a0 = s[o], a1 = s[o + 1], a2 = s[o + 2], a3 = s[o + 3];
                        s[o] = (byte)(GMul(a0, 0x0e) ^ GMul(a1, 0x0b) ^ GMul(a2, 0x0d) ^ GMul(a3, 0x09));
                        s[o + 1] = (byte)(GMul(a0, 0x09) ^ GMul(a1, 0x0e) ^ GMul(a2, 0x0b) ^ GMul(a3, 0x0d));
                        s[o + 2] = (byte)(GMul(a0, 0x0d) ^ GMul(a1, 0x09) ^ GMul(a2, 0x0e) ^ GMul(a3, 0x0b));
                        s[o + 3] = (byte)(GMul(a0, 0x0b) ^ GMul(a1, 0x0d) ^ GMul(a2, 0x09) ^ GMul(a3, 0x0e));
                    }
                }
            }
        }

    }
}
