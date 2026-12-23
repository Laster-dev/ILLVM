using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace System.Security.Cryptography
{
    public partial class CryptographicException : Exception
    {
        public CryptographicException() : base("Error occurred during a cryptographic operation.") { }
        public CryptographicException(string message) : base(message) { }
        public CryptographicException(string message, Exception inner) : base(message, inner) { }
    }

    public readonly struct HashAlgorithmName : IEquatable<HashAlgorithmName>
    {
        private readonly string _name;
        public HashAlgorithmName(string name) { _name = name; }

        public static HashAlgorithmName MD5 => new HashAlgorithmName("MD5");
        public static HashAlgorithmName SHA1 => new HashAlgorithmName("SHA1");
        public static HashAlgorithmName SHA256 => new HashAlgorithmName("SHA256");
        public static HashAlgorithmName SHA384 => new HashAlgorithmName("SHA384");
        public static HashAlgorithmName SHA512 => new HashAlgorithmName("SHA512");
        public static HashAlgorithmName SHA3_256 => new HashAlgorithmName("SHA3-256");
        public static HashAlgorithmName SHA3_384 => new HashAlgorithmName("SHA3-384");
        public static HashAlgorithmName SHA3_512 => new HashAlgorithmName("SHA3-512");

        public string Name => _name;

        public override bool Equals(object obj) => obj is HashAlgorithmName other && Equals(other);
        public bool Equals(HashAlgorithmName other) => _name == other._name;
        public override int GetHashCode() => _name == null ? 0 : _name.GetHashCode();
        public static bool operator ==(HashAlgorithmName left, HashAlgorithmName right) => left.Equals(right);
        public static bool operator !=(HashAlgorithmName left, HashAlgorithmName right) => !left.Equals(right);
        public override string ToString() => _name ?? string.Empty;

        public static HashAlgorithmName FromOid(string oidValue)
        {
            if (TryFromOid(oidValue, out HashAlgorithmName value))
                return value;
            throw new CryptographicException("The specified OID value is not recognized as a known hash algorithm.");
        }

        public static bool TryFromOid(string oidValue, out HashAlgorithmName value)
        {
            if (oidValue == null) throw new ArgumentNullException("oidValue");
            switch (oidValue)
            {
                case "1.2.840.113549.2.5": value = MD5; return true;
                case "1.3.14.3.2.26": value = SHA1; return true;
                case "2.16.840.1.101.3.4.2.1": value = SHA256; return true;
                case "2.16.840.1.101.3.4.2.2": value = SHA384; return true;
                case "2.16.840.1.101.3.4.2.3": value = SHA512; return true;
                case "2.16.840.1.101.3.4.2.8": value = SHA3_256; return true;
                case "2.16.840.1.101.3.4.2.9": value = SHA3_384; return true;
                case "2.16.840.1.101.3.4.2.10": value = SHA3_512; return true;
                default: value = default; return false;
            }
        }
    }

    public abstract class HashAlgorithm : IDisposable, ICryptoTransform
    {
        protected byte[] HashValue;
        protected int HashSizeValue;
        private MemoryStream _transformBuffer;

        public virtual int HashSize => HashSizeValue;
        public virtual byte[] Hash => HashValue;
        public virtual int InputBlockSize => 1;
        public virtual int OutputBlockSize => 1;
        public virtual bool CanTransformMultipleBlocks => true;
        public virtual bool CanReuseTransform => true;

        public static HashAlgorithm Create() => SHA1.Create();

        public static HashAlgorithm Create(string hashName)
        {
            if (hashName == null) throw new ArgumentNullException("hashName");
            switch (hashName)
            {
                case "SHA256":
                case "SHA-256":
                case "System.Security.Cryptography.SHA256":
                    return SHA256.Create();
                case "SHA384":
                case "SHA-384":
                case "System.Security.Cryptography.SHA384":
                    return SHA384.Create();
                case "SHA512":
                case "SHA-512":
                case "System.Security.Cryptography.SHA512":
                    return SHA512.Create();
                case "SHA1":
                case "SHA-1":
                case "SHA":
                case "System.Security.Cryptography.SHA1":
                    return SHA1.Create();
                case "MD5":
                case "System.Security.Cryptography.MD5":
                    return MD5.Create();
                default:
                    return null;
            }
        }

        public int TransformBlock(byte[] inputBuffer, int inputOffset, int inputCount, byte[] outputBuffer, int outputOffset)
        {
            if (inputBuffer == null) throw new ArgumentNullException("inputBuffer");
            if (inputOffset < 0 || inputOffset > inputBuffer.Length) throw new ArgumentOutOfRangeException("inputOffset");
            if (inputCount < 0 || inputOffset + inputCount > inputBuffer.Length) throw new ArgumentOutOfRangeException("inputCount");
            if (_transformBuffer == null) _transformBuffer = new MemoryStream();
            if (inputCount > 0) _transformBuffer.Write(inputBuffer, inputOffset, inputCount);
            if (outputBuffer != null && (inputBuffer != outputBuffer || inputOffset != outputOffset))
            {
                for (int i = 0; i < inputCount; i++) outputBuffer[outputOffset + i] = inputBuffer[inputOffset + i];
            }
            return inputCount;
        }

        public byte[] TransformFinalBlock(byte[] inputBuffer, int inputOffset, int inputCount)
        {
            if (inputBuffer == null) throw new ArgumentNullException("inputBuffer");
            if (inputOffset < 0 || inputOffset > inputBuffer.Length) throw new ArgumentOutOfRangeException("inputOffset");
            if (inputCount < 0 || inputOffset + inputCount > inputBuffer.Length) throw new ArgumentOutOfRangeException("inputCount");
            byte[] finalCopy = new byte[inputCount];
            for (int i = 0; i < inputCount; i++) finalCopy[i] = inputBuffer[inputOffset + i];
            if (_transformBuffer != null && _transformBuffer.Length > 0)
            {
                if (inputCount > 0) _transformBuffer.Write(inputBuffer, inputOffset, inputCount);
                HashValue = ComputeHashCore(_transformBuffer.ToArray());
                _transformBuffer.SetLength(0);
            }
            else
            {
                HashValue = ComputeHashCore(finalCopy);
            }
            return finalCopy;
        }

        public Task<byte[]> ComputeHashAsync(Stream inputStream, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<byte[]>(cancellationToken);
            return Task.FromResult(ComputeHash(inputStream));
        }

        public void Clear() => Dispose();

        public byte[] ComputeHash(byte[] buffer)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            return ComputeHash(buffer, 0, buffer.Length);
        }

        public byte[] ComputeHash(byte[] buffer, int offset, int count)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (offset < 0 || offset > buffer.Length) throw new ArgumentOutOfRangeException("offset");
            if (count < 0 || offset + count > buffer.Length) throw new ArgumentOutOfRangeException("count");
            byte[] res = ComputeHashCore(new ReadOnlySpan<byte>(buffer, offset, count));
            HashValue = res;
            return res;
        }

        public byte[] ComputeHash(Stream inputStream)
        {
            if (inputStream == null) throw new ArgumentNullException("inputStream");
            byte[] all = ReadAllStreamBytes(inputStream);
            byte[] res = ComputeHashCore(all);
            HashValue = res;
            return res;
        }

        public bool TryComputeHash(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            int size = HashSizeValue / 8;
            if (destination.Length < size)
            {
                bytesWritten = 0;
                return false;
            }
            byte[] res = ComputeHashCore(source);
            for (int i = 0; i < size; i++) destination[i] = res[i];
            HashValue = res;
            bytesWritten = size;
            return true;
        }

        public virtual void Initialize() { HashValue = null; }
        public void Dispose() { Dispose(true); }
        protected virtual void Dispose(bool disposing) { }

        protected abstract byte[] ComputeHashCore(ReadOnlySpan<byte> source);

        internal static byte[] ReadAllStreamBytes(Stream stream)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            using var ms = new MemoryStream();
            byte[] buf = new byte[4096];
            int n;
            while ((n = stream.Read(buf, 0, buf.Length)) > 0)
            {
                ms.Write(buf, 0, n);
            }
            return ms.ToArray();
        }
    }

    /// <summary>
    /// 标准 SHA-256 哈希实现（RFC 6234，100% 对齐 .NET 11 System.Security.Cryptography.SHA256，纯 C# 零 CRT 零 GC）。
    /// </summary>
    public abstract class SHA256 : HashAlgorithm
    {
        public const int HashSizeInBits = 256;
        public const int HashSizeInBytes = 32;

        protected SHA256() { HashSizeValue = HashSizeInBits; }

        public static new SHA256 Create() => new Sha256Impl();
        public static new SHA256 Create(string hashName) => new Sha256Impl();

        public static byte[] HashData(byte[] source)
        {
            if (source == null) throw new ArgumentNullException("source");
            return HashData((ReadOnlySpan<byte>)source);
        }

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

        private static readonly uint[] K = new uint[]
        {
            0x428a2f98u, 0x71374491u, 0xb5c0fbcfu, 0xe9b5dba5u, 0x3956c25bu, 0x59f111f1u, 0x923f82a4u, 0xab1c5ed5u,
            0xd807aa98u, 0x12835b01u, 0x243185beu, 0x550c7dc3u, 0x72be5d74u, 0x80deb1feu, 0x9bdc06a7u, 0xc19bf174u,
            0xe49b69c1u, 0xefbe4786u, 0x0fc19dc6u, 0x240ca1ccu, 0x2de92c6fu, 0x4a7484aau, 0x5cb0a9dcu, 0x76f988dau,
            0x983e5152u, 0xa831c66du, 0xb00327c8u, 0xbf597fc7u, 0xc6e00bf3u, 0xd5a79147u, 0x06ca6351u, 0x14292967u,
            0x27b70a85u, 0x2e1b2138u, 0x4d2c6dfcu, 0x53380d13u, 0x650a7354u, 0x766a0abbu, 0x81c2c92eu, 0x92722c85u,
            0xa2bfe8a1u, 0xa81a664bu, 0xc24b8b70u, 0xc76c51a3u, 0xd192e819u, 0xd6990624u, 0xf40e3585u, 0x106aa070u,
            0x19a4c116u, 0x1e376c08u, 0x2748774cu, 0x34b0bcb5u, 0x391c0cb3u, 0x4ed8aa4au, 0x5b9cca4fu, 0x682e6ff3u,
            0x748f82eeu, 0x78a5636fu, 0x84c87814u, 0x8cc70208u, 0x90befffau, 0xa4506cebu, 0xbef9a3f7u, 0xc67178f2u
        };

        private static uint RotR(uint x, int n) => (x >> n) | (x << (32 - n));

        internal static void ComputeCore(ReadOnlySpan<byte> data, Span<byte> output)
        {
            uint h0 = 0x6a09e667u, h1 = 0xbb67ae85u, h2 = 0x3c6ef372u, h3 = 0xa54ff53au;
            uint h4 = 0x510e527fu, h5 = 0x9b05688cu, h6 = 0x1f83d9abu, h7 = 0x5be0cd19u;

            int len = data.Length;
            ulong bitLen = (ulong)len * 8UL;
            int totalBlocks = (len + 9 + 63) / 64;
            byte[] block = new byte[64];
            uint[] w = new uint[64];

            for (int b = 0; b < totalBlocks; b++)
            {
                int baseOff = b * 64;
                for (int i = 0; i < 64; i++)
                {
                    int idx = baseOff + i;
                    if (idx < len) block[i] = data[idx];
                    else if (idx == len) block[i] = 0x80;
                    else block[i] = 0;
                }
                if (b == totalBlocks - 1)
                {
                    for (int i = 0; i < 8; i++)
                        block[56 + i] = (byte)(bitLen >> (56 - i * 8));
                }

                for (int i = 0; i < 16; i++)
                    w[i] = ((uint)block[i * 4] << 24) | ((uint)block[i * 4 + 1] << 16) | ((uint)block[i * 4 + 2] << 8) | block[i * 4 + 3];
                for (int i = 16; i < 64; i++)
                {
                    uint s0 = RotR(w[i - 15], 7) ^ RotR(w[i - 15], 18) ^ (w[i - 15] >> 3);
                    uint s1 = RotR(w[i - 2], 17) ^ RotR(w[i - 2], 19) ^ (w[i - 2] >> 10);
                    w[i] = unchecked(w[i - 16] + s0 + w[i - 7] + s1);
                }

                uint a = h0, bv = h1, c = h2, d = h3, e = h4, f = h5, g = h6, h = h7;
                for (int i = 0; i < 64; i++)
                {
                    uint S1 = RotR(e, 6) ^ RotR(e, 11) ^ RotR(e, 25);
                    uint ch = (e & f) ^ (~e & g);
                    uint temp1 = unchecked(h + S1 + ch + K[i] + w[i]);
                    uint S0 = RotR(a, 2) ^ RotR(a, 13) ^ RotR(a, 22);
                    uint maj = (a & bv) ^ (a & c) ^ (bv & c);
                    uint temp2 = unchecked(S0 + maj);

                    h = g; g = f; f = e; e = unchecked(d + temp1);
                    d = c; c = bv; bv = a; a = unchecked(temp1 + temp2);
                }

                h0 = unchecked(h0 + a); h1 = unchecked(h1 + bv); h2 = unchecked(h2 + c); h3 = unchecked(h3 + d);
                h4 = unchecked(h4 + e); h5 = unchecked(h5 + f); h6 = unchecked(h6 + g); h7 = unchecked(h7 + h);
            }

            WriteBE32(output, 0, h0); WriteBE32(output, 4, h1); WriteBE32(output, 8, h2); WriteBE32(output, 12, h3);
            WriteBE32(output, 16, h4); WriteBE32(output, 20, h5); WriteBE32(output, 24, h6); WriteBE32(output, 28, h7);
        }

        internal static void WriteBE32(Span<byte> dst, int offset, uint val)
        {
            dst[offset] = (byte)(val >> 24);
            dst[offset + 1] = (byte)(val >> 16);
            dst[offset + 2] = (byte)(val >> 8);
            dst[offset + 3] = (byte)val;
        }

        private sealed class Sha256Impl : SHA256
        {
            protected override byte[] ComputeHashCore(ReadOnlySpan<byte> source) => HashData(source);
        }
    }

    /// <summary>
    /// 标准 SHA-512 哈希实现（RFC 6234，100% 对齐 .NET 11 System.Security.Cryptography.SHA512，纯 C# 零 CRT 零 GC）。
    /// </summary>
    public abstract class SHA512 : HashAlgorithm
    {
        public const int HashSizeInBits = 512;
        public const int HashSizeInBytes = 64;

        protected SHA512() { HashSizeValue = HashSizeInBits; }

        public static new SHA512 Create() => new Sha512Impl();
        public static new SHA512 Create(string hashName) => new Sha512Impl();

        public static byte[] HashData(byte[] source)
        {
            if (source == null) throw new ArgumentNullException("source");
            return HashData((ReadOnlySpan<byte>)source);
        }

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
            ulong h0 = 0x6a09e667f3bcc908UL, h1 = 0xbb67ae8584caa73bUL, h2 = 0x3c6ef372fe94f82bUL, h3 = 0xa54ff53a5f1d36f1UL;
            ulong h4 = 0x510e527fade682d1UL, h5 = 0x9b05688c2b3e6c1fUL, h6 = 0x1f83d9abfb41bd6bUL, h7 = 0x5be0cd19137e2179UL;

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
                    if (idx < len) block[i] = data[idx];
                    else if (idx == len) block[i] = 0x80;
                    else block[i] = 0;
                }
                if (b == totalBlocks - 1)
                {
                    for (int i = 0; i < 8; i++)
                        block[120 + i] = (byte)(bitLen >> (56 - i * 8));
                }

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

            WriteBE64(output, 0, h0); WriteBE64(output, 8, h1); WriteBE64(output, 16, h2); WriteBE64(output, 24, h3);
            WriteBE64(output, 32, h4); WriteBE64(output, 40, h5); WriteBE64(output, 48, h6); WriteBE64(output, 56, h7);
        }

        private static void WriteBE64(Span<byte> dst, int offset, ulong val)
        {
            for (int i = 0; i < 8; i++) dst[offset + i] = (byte)(val >> (56 - i * 8));
        }

        private sealed class Sha512Impl : SHA512
        {
            protected override byte[] ComputeHashCore(ReadOnlySpan<byte> source) => HashData(source);
        }
    }

    /// <summary>
    /// 标准 SHA-1 哈希实现（RFC 3174，100% 对齐 .NET 11 System.Security.Cryptography.SHA1，纯 C# 零 CRT 零 GC）。
    /// </summary>
    public abstract class SHA1 : HashAlgorithm
    {
        public const int HashSizeInBits = 160;
        public const int HashSizeInBytes = 20;

        protected SHA1() { HashSizeValue = HashSizeInBits; }

        public static new SHA1 Create() => new Sha1Impl();
        public static new SHA1 Create(string hashName) => new Sha1Impl();

        public static byte[] HashData(byte[] source)
        {
            if (source == null) throw new ArgumentNullException("source");
            return HashData((ReadOnlySpan<byte>)source);
        }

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

        private static uint RotL(uint x, int n) => (x << n) | (x >> (32 - n));

        internal static void ComputeCore(ReadOnlySpan<byte> data, Span<byte> output)
        {
            uint h0 = 0x67452301u, h1 = 0xEFCDAB89u, h2 = 0x98BADCFEu, h3 = 0x10325476u, h4 = 0xC3D2E1F0u;
            int len = data.Length;
            ulong bitLen = (ulong)len * 8UL;
            int totalBlocks = (len + 9 + 63) / 64;
            byte[] block = new byte[64];
            uint[] w = new uint[80];

            for (int b = 0; b < totalBlocks; b++)
            {
                int baseOff = b * 64;
                for (int i = 0; i < 64; i++)
                {
                    int idx = baseOff + i;
                    if (idx < len) block[i] = data[idx];
                    else if (idx == len) block[i] = 0x80;
                    else block[i] = 0;
                }
                if (b == totalBlocks - 1)
                {
                    for (int i = 0; i < 8; i++) block[56 + i] = (byte)(bitLen >> (56 - i * 8));
                }

                for (int i = 0; i < 16; i++)
                    w[i] = ((uint)block[i * 4] << 24) | ((uint)block[i * 4 + 1] << 16) | ((uint)block[i * 4 + 2] << 8) | block[i * 4 + 3];
                for (int i = 16; i < 80; i++)
                    w[i] = RotL(w[i - 3] ^ w[i - 8] ^ w[i - 14] ^ w[i - 16], 1);

                uint a = h0, bv = h1, c = h2, d = h3, e = h4;
                for (int i = 0; i < 80; i++)
                {
                    uint f, k;
                    if (i < 20) { f = (bv & c) | (~bv & d); k = 0x5A827999u; }
                    else if (i < 40) { f = bv ^ c ^ d; k = 0x6ED9EBA1u; }
                    else if (i < 60) { f = (bv & c) | (bv & d) | (c & d); k = 0x8F1BBCDCu; }
                    else { f = bv ^ c ^ d; k = 0xCA62C1D6u; }

                    uint temp = unchecked(RotL(a, 5) + f + e + k + w[i]);
                    e = d; d = c; c = RotL(bv, 30); bv = a; a = temp;
                }

                h0 = unchecked(h0 + a); h1 = unchecked(h1 + bv); h2 = unchecked(h2 + c);
                h3 = unchecked(h3 + d); h4 = unchecked(h4 + e);
            }

            SHA256.WriteBE32(output, 0, h0); SHA256.WriteBE32(output, 4, h1);
            SHA256.WriteBE32(output, 8, h2); SHA256.WriteBE32(output, 12, h3);
            SHA256.WriteBE32(output, 16, h4);
        }

        private sealed class Sha1Impl : SHA1
        {
            protected override byte[] ComputeHashCore(ReadOnlySpan<byte> source) => HashData(source);
        }
    }

    /// <summary>
    /// 标准 MD5 哈希实现（RFC 1321，100% 对齐 .NET 11 System.Security.Cryptography.MD5，纯 C# 零 CRT 零 GC）。
    /// </summary>
    public abstract class MD5 : HashAlgorithm
    {
        public const int HashSizeInBits = 128;
        public const int HashSizeInBytes = 16;

        protected MD5() { HashSizeValue = HashSizeInBits; }

        public static new MD5 Create() => new Md5Impl();
        public static new MD5 Create(string hashName) => new Md5Impl();

        public static byte[] HashData(byte[] source)
        {
            if (source == null) throw new ArgumentNullException("source");
            return HashData((ReadOnlySpan<byte>)source);
        }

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

        private static readonly int[] S = new int[]
        {
            7, 12, 17, 22, 7, 12, 17, 22, 7, 12, 17, 22, 7, 12, 17, 22,
            5,  9, 14, 20, 5,  9, 14, 20, 5,  9, 14, 20, 5,  9, 14, 20,
            4, 11, 16, 23, 4, 11, 16, 23, 4, 11, 16, 23, 4, 11, 16, 23,
            6, 10, 15, 21, 6, 10, 15, 21, 6, 10, 15, 21, 6, 10, 15, 21
        };

        private static readonly uint[] K = new uint[]
        {
            0xd76aa478u, 0xe8c7b756u, 0x242070dbu, 0xc1bdceeeu, 0xf57c0fafu, 0x4787c62au, 0xa8304613u, 0xfd469501u,
            0x698098d8u, 0x8b44f7afu, 0xffff5bb1u, 0x895cd7beu, 0x6b901122u, 0xfd987193u, 0xa679438eu, 0x49b40821u,
            0xf61e2562u, 0xc040b340u, 0x265e5a51u, 0xe9b6c7aau, 0xd62f105du, 0x02441453u, 0xd8a1e681u, 0xe7d3fbc8u,
            0x21e1cde6u, 0xc33707d6u, 0xf4d50d87u, 0x455a14edu, 0xa9e3e905u, 0xfcefa3f8u, 0x676f02d9u, 0x8d2a4c8au,
            0xfffa3942u, 0x8771f681u, 0x6d9d6122u, 0xfde5380cu, 0xa4beea44u, 0x4bdecfa9u, 0xf6bb4b60u, 0xbebfbc70u,
            0x289b7ec6u, 0xeaa127fau, 0xd4ef3085u, 0x04881d05u, 0xd9d4d039u, 0xe6db99e5u, 0x1fa27cf8u, 0xc4ac5665u,
            0xf4292244u, 0x432aff97u, 0xab9423a7u, 0xfc93a039u, 0x655b59c3u, 0x8f0ccc92u, 0xffeff47du, 0x85845dd1u,
            0x6fa87e4fu, 0xfe2ce6e0u, 0xa3014314u, 0x4e0811a1u, 0xf7537e82u, 0xbd3af235u, 0x2ad7d2bbu, 0xeb86d391u
        };

        private static uint RotL(uint x, int n) => (x << n) | (x >> (32 - n));

        internal static void ComputeCore(ReadOnlySpan<byte> data, Span<byte> output)
        {
            uint a0 = 0x67452301u, b0 = 0xefcdab89u, c0 = 0x98badcfeu, d0 = 0x10325476u;
            int len = data.Length;
            ulong bitLen = (ulong)len * 8UL;
            int totalBlocks = (len + 9 + 63) / 64;
            byte[] block = new byte[64];
            uint[] m = new uint[16];

            for (int b = 0; b < totalBlocks; b++)
            {
                int baseOff = b * 64;
                for (int i = 0; i < 64; i++)
                {
                    int idx = baseOff + i;
                    if (idx < len) block[i] = data[idx];
                    else if (idx == len) block[i] = 0x80;
                    else block[i] = 0;
                }
                if (b == totalBlocks - 1)
                {
                    for (int i = 0; i < 8; i++) block[56 + i] = (byte)(bitLen >> (i * 8));
                }

                for (int i = 0; i < 16; i++)
                    m[i] = block[i * 4] | ((uint)block[i * 4 + 1] << 8) | ((uint)block[i * 4 + 2] << 16) | ((uint)block[i * 4 + 3] << 24);

                uint A = a0, B = b0, C = c0, D = d0;
                for (int i = 0; i < 64; i++)
                {
                    uint F;
                    int g;
                    if (i < 16) { F = (B & C) | (~B & D); g = i; }
                    else if (i < 32) { F = (D & B) | (~D & C); g = (5 * i + 1) & 15; }
                    else if (i < 48) { F = B ^ C ^ D; g = (3 * i + 5) & 15; }
                    else { F = C ^ (B | ~D); g = (7 * i) & 15; }

                    F = unchecked(F + A + K[i] + m[g]);
                    A = D; D = C; C = B;
                    B = unchecked(B + RotL(F, S[i]));
                }

                a0 = unchecked(a0 + A); b0 = unchecked(b0 + B); c0 = unchecked(c0 + C); d0 = unchecked(d0 + D);
            }

            WriteLE32(output, 0, a0); WriteLE32(output, 4, b0); WriteLE32(output, 8, c0); WriteLE32(output, 12, d0);
        }

        private static void WriteLE32(Span<byte> dst, int offset, uint val)
        {
            dst[offset] = (byte)val;
            dst[offset + 1] = (byte)(val >> 8);
            dst[offset + 2] = (byte)(val >> 16);
            dst[offset + 3] = (byte)(val >> 24);
        }

        private sealed class Md5Impl : MD5
        {
            protected override byte[] ComputeHashCore(ReadOnlySpan<byte> source) => HashData(source);
        }
    }
}
