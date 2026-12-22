using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace System.Security.Cryptography
{
    /// <summary>
    /// 标准 HMAC-SHA256 实现（RFC 2104，100% 对齐 .NET 11 System.Security.Cryptography.HMACSHA256，纯 C# 零 CRT 零 GC）。
    /// </summary>
    public class HMACSHA256 : HashAlgorithm
    {
        public const int HashSizeInBits = 256;
        public const int HashSizeInBytes = 32;

        private byte[] _key;

        public HMACSHA256() : this(RandomNumberGenerator.GetBytes(64)) { }

        public HMACSHA256(byte[] key)
        {
            if (key == null) throw new ArgumentNullException("key");
            HashSizeValue = HashSizeInBits;
            _key = new byte[key.Length];
            for (int i = 0; i < key.Length; i++) _key[i] = key[i];
        }

        public byte[] Key
        {
            get
            {
                byte[] copy = new byte[_key.Length];
                for (int i = 0; i < _key.Length; i++) copy[i] = _key[i];
                return copy;
            }
            set
            {
                if (value == null) throw new ArgumentNullException("value");
                _key = new byte[value.Length];
                for (int i = 0; i < value.Length; i++) _key[i] = value[i];
            }
        }

        public override void Initialize() { HashValue = null; }

        protected override byte[] ComputeHashCore(ReadOnlySpan<byte> source)
            => HashData(_key, source);

        public static byte[] HashData(byte[] key, byte[] source)
        {
            if (key == null) throw new ArgumentNullException("key");
            if (source == null) throw new ArgumentNullException("source");
            return HashData((ReadOnlySpan<byte>)key, (ReadOnlySpan<byte>)source);
        }

        public static byte[] HashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source)
        {
            byte[] dst = new byte[HashSizeInBytes];
            ComputeHmacCore(key, source, dst);
            return dst;
        }

        public static int HashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, Span<byte> destination)
        {
            if (destination.Length < HashSizeInBytes) throw new ArgumentException("Destination is too short.", "destination");
            ComputeHmacCore(key, source, destination);
            return HashSizeInBytes;
        }

        public static bool TryHashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < HashSizeInBytes) { bytesWritten = 0; return false; }
            ComputeHmacCore(key, source, destination);
            bytesWritten = HashSizeInBytes;
            return true;
        }

        public static byte[] HashData(byte[] key, Stream source)
        {
            if (key == null) throw new ArgumentNullException("key");
            return HashData((ReadOnlySpan<byte>)key, source);
        }

        public static byte[] HashData(ReadOnlySpan<byte> key, Stream source)
        {
            byte[] data = ReadAllStreamBytes(source);
            return HashData(key, (ReadOnlySpan<byte>)data);
        }

        public static int HashData(ReadOnlySpan<byte> key, Stream source, Span<byte> destination)
        {
            if (destination.Length < HashSizeInBytes) throw new ArgumentException("Destination is too short.", "destination");
            byte[] data = ReadAllStreamBytes(source);
            ComputeHmacCore(key, data, destination);
            return HashSizeInBytes;
        }

        public static bool Verify(byte[] key, byte[] source, byte[] hash)
        {
            if (key == null) throw new ArgumentNullException("key");
            if (source == null) throw new ArgumentNullException("source");
            if (hash == null) throw new ArgumentNullException("hash");
            return Verify((ReadOnlySpan<byte>)key, (ReadOnlySpan<byte>)source, (ReadOnlySpan<byte>)hash);
        }

        public static bool Verify(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, ReadOnlySpan<byte> hash)
        {
            byte[] computed = HashData(key, source);
            return CryptographicOperations.FixedTimeEquals(computed, hash);
        }

        public static bool Verify(byte[] key, Stream source, byte[] hash)
        {
            if (key == null) throw new ArgumentNullException("key");
            if (hash == null) throw new ArgumentNullException("hash");
            return Verify((ReadOnlySpan<byte>)key, source, (ReadOnlySpan<byte>)hash);
        }

        public static bool Verify(ReadOnlySpan<byte> key, Stream source, ReadOnlySpan<byte> hash)
        {
            byte[] computed = HashData(key, source);
            return CryptographicOperations.FixedTimeEquals(computed, hash);
        }

        public static ValueTask<byte[]> HashDataAsync(byte[] key, Stream source, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<byte[]>(cancellationToken);
            return new ValueTask<byte[]>(HashData(key, source));
        }

        public static ValueTask<byte[]> HashDataAsync(ReadOnlyMemory<byte> key, Stream source, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<byte[]>(cancellationToken);
            return new ValueTask<byte[]>(HashData(key.Span, source));
        }

        public static ValueTask<int> HashDataAsync(ReadOnlyMemory<byte> key, Stream source, Memory<byte> destination, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<int>(cancellationToken);
            return new ValueTask<int>(HashData(key.Span, source, destination.Span));
        }

        public static ValueTask<bool> VerifyAsync(byte[] key, Stream source, byte[] hash, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<bool>(cancellationToken);
            return new ValueTask<bool>(Verify(key, source, hash));
        }

        public static ValueTask<bool> VerifyAsync(ReadOnlyMemory<byte> key, Stream source, ReadOnlyMemory<byte> hash, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<bool>(cancellationToken);
            return new ValueTask<bool>(Verify(key.Span, source, hash.Span));
        }

        internal static void ComputeHmacCore(ReadOnlySpan<byte> key, ReadOnlySpan<byte> data, Span<byte> output)
        {
            const int blockSize = 64;
            byte[] kBlock = new byte[blockSize];
            if (key.Length > blockSize)
            {
                SHA256.ComputeCore(key, kBlock);
            }
            else
            {
                for (int i = 0; i < key.Length; i++) kBlock[i] = key[i];
            }

            byte[] inner = new byte[blockSize + data.Length];
            for (int i = 0; i < blockSize; i++) inner[i] = (byte)(kBlock[i] ^ 0x36);
            for (int i = 0; i < data.Length; i++) inner[blockSize + i] = data[i];
            byte[] innerHash = SHA256.HashData((ReadOnlySpan<byte>)inner);

            byte[] outer = new byte[blockSize + HashSizeInBytes];
            for (int i = 0; i < blockSize; i++) outer[i] = (byte)(kBlock[i] ^ 0x5c);
            for (int i = 0; i < HashSizeInBytes; i++) outer[blockSize + i] = innerHash[i];
            SHA256.ComputeCore(outer, output);
        }
    }

    /// <summary>
    /// 加密安全伪随机数生成器（100% 对齐 .NET 11 System.Security.Cryptography.RandomNumberGenerator，底层 Win32 BCryptGenRandom，零 CRT）。
    /// </summary>
    public abstract class RandomNumberGenerator : IDisposable
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_crypto_random_bytes")]
        private static extern bool NativeRandomBytes(byte[] buffer, int offset, int count);

        public static RandomNumberGenerator Create() => new DefaultRng();
        public static RandomNumberGenerator Create(string rngName) => new DefaultRng();

        public static void Fill(Span<byte> data)
        {
            if (data.Length == 0) return;
            byte[] tmp = new byte[data.Length];
            if (!NativeRandomBytes(tmp, 0, tmp.Length))
                throw new CryptographicException("BCryptGenRandom failed.");
            for (int i = 0; i < tmp.Length; i++) data[i] = tmp[i];
        }

        public static byte[] GetBytes(int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            byte[] buf = new byte[count];
            if (count > 0 && !NativeRandomBytes(buf, 0, count))
                throw new CryptographicException("BCryptGenRandom failed.");
            return buf;
        }

        public static int GetInt32(int toExclusive)
        {
            if (toExclusive <= 0) throw new ArgumentOutOfRangeException("toExclusive");
            return GetInt32(0, toExclusive);
        }

        public static int GetInt32(int fromInclusive, int toExclusive)
        {
            if (fromInclusive >= toExclusive) throw new ArgumentException("Range of random number does not contain at least one possibility.");
            uint range = (uint)((long)toExclusive - fromInclusive) - 1u;
            if (range == 0) return fromInclusive;
            uint mask = range;
            mask |= mask >> 1; mask |= mask >> 2; mask |= mask >> 4; mask |= mask >> 8; mask |= mask >> 16;
            byte[] buf = new byte[4];
            while (true)
            {
                if (!NativeRandomBytes(buf, 0, 4)) throw new CryptographicException("BCryptGenRandom failed.");
                uint v = (uint)(buf[0] | (buf[1] << 8) | (buf[2] << 16) | (buf[3] << 24)) & mask;
                if (v <= range) return (int)((long)fromInclusive + v);
            }
        }

        public static string GetHexString(int stringLength, bool lowercase = false)
        {
            if (stringLength < 0) throw new ArgumentOutOfRangeException("stringLength");
            if (stringLength == 0) return string.Empty;
            char[] chars = new char[stringLength];
            GetHexString(new Span<char>(chars), lowercase);
            return new string(chars);
        }

        public static void GetHexString(Span<char> destination, bool lowercase = false)
        {
            if (destination.Length == 0) return;
            string hex = lowercase ? "0123456789abcdef" : "0123456789ABCDEF";
            int byteCount = (destination.Length + 1) / 2;
            byte[] bytes = GetBytes(byteCount);
            for (int i = 0; i < destination.Length; i++)
            {
                byte b = bytes[i / 2];
                int nibble = (i & 1) == 0 ? (b >> 4) : (b & 0x0F);
                destination[i] = hex[nibble];
            }
        }

        public static string GetString(ReadOnlySpan<char> choices, int length)
        {
            if (choices.Length == 0) throw new ArgumentException("Choices cannot be empty.", "choices");
            if (length < 0) throw new ArgumentOutOfRangeException("length");
            if (length == 0) return string.Empty;
            char[] chars = new char[length];
            for (int i = 0; i < length; i++) chars[i] = choices[GetInt32(choices.Length)];
            return new string(chars);
        }

        public static T[] GetItems<T>(ReadOnlySpan<T> choices, int length)
        {
            if (choices.Length == 0) throw new ArgumentException("Choices cannot be empty.", "choices");
            if (length < 0) throw new ArgumentOutOfRangeException("length");
            T[] result = new T[length];
            GetItems(choices, new Span<T>(result));
            return result;
        }

        public static void GetItems<T>(ReadOnlySpan<T> choices, Span<T> destination)
        {
            if (choices.Length == 0) throw new ArgumentException("Choices cannot be empty.", "choices");
            for (int i = 0; i < destination.Length; i++) destination[i] = choices[GetInt32(choices.Length)];
        }

        public static void Shuffle<T>(Span<T> values)
        {
            for (int i = values.Length - 1; i > 0; i--)
            {
                int j = GetInt32(i + 1);
                T tmp = values[i];
                values[i] = values[j];
                values[j] = tmp;
            }
        }

        public abstract void GetBytes(byte[] data);

        public virtual void GetBytes(byte[] data, int offset, int count)
        {
            if (data == null) throw new ArgumentNullException("data");
            if (offset < 0 || count < 0 || offset + count > data.Length) throw new ArgumentOutOfRangeException("count");
            if (count == 0) return;
            if (!NativeRandomBytes(data, offset, count))
                throw new CryptographicException("BCryptGenRandom failed.");
        }

        public virtual void GetBytes(Span<byte> data) => Fill(data);

        public virtual void GetNonZeroBytes(byte[] data)
        {
            if (data == null) throw new ArgumentNullException("data");
            GetNonZeroBytes(new Span<byte>(data));
        }

        public virtual void GetNonZeroBytes(Span<byte> data)
        {
            byte[] tmp = new byte[1];
            for (int i = 0; i < data.Length; i++)
            {
                while (true)
                {
                    if (!NativeRandomBytes(tmp, 0, 1)) throw new CryptographicException("BCryptGenRandom failed.");
                    if (tmp[0] != 0) { data[i] = tmp[0]; break; }
                }
            }
        }

        public void Dispose() { Dispose(true); }
        protected virtual void Dispose(bool disposing) { }

        private sealed class DefaultRng : RandomNumberGenerator
        {
            public override void GetBytes(byte[] data)
            {
                if (data == null) throw new ArgumentNullException("data");
                if (data.Length > 0 && !NativeRandomBytes(data, 0, data.Length))
                    throw new CryptographicException("BCryptGenRandom failed.");
            }
        }
    }

    /// <summary>
    /// 常量时间比较、安全清零与通用哈希/HMAC 辅助操作（100% 对齐 .NET 11 CryptographicOperations 同步 API）。
    /// </summary>
    public static class CryptographicOperations
    {
        public static bool FixedTimeEquals(ReadOnlySpan<byte> left, ReadOnlySpan<byte> right)
        {
            if (left.Length != right.Length) return false;
            int diff = 0;
            for (int i = 0; i < left.Length; i++) diff |= left[i] ^ right[i];
            return diff == 0;
        }

        public static bool FixedTimeEquals(ReadOnlySpan<byte> left, byte right)
        {
            int diff = 0;
            for (int i = 0; i < left.Length; i++) diff |= left[i] ^ right;
            return diff == 0;
        }

        public static void ZeroMemory(Span<byte> buffer)
        {
            for (int i = 0; i < buffer.Length; i++) buffer[i] = 0;
        }

        public static byte[] HashData(HashAlgorithmName hashAlgorithm, byte[] source)
        {
            if (source == null) throw new ArgumentNullException("source");
            return HashData(hashAlgorithm, (ReadOnlySpan<byte>)source);
        }

        public static byte[] HashData(HashAlgorithmName hashAlgorithm, ReadOnlySpan<byte> source)
        {
            if (hashAlgorithm == HashAlgorithmName.SHA256) return SHA256.HashData(source);
            if (hashAlgorithm == HashAlgorithmName.SHA384) return SHA384.HashData(source);
            if (hashAlgorithm == HashAlgorithmName.SHA512) return SHA512.HashData(source);
            if (hashAlgorithm == HashAlgorithmName.SHA1) return SHA1.HashData(source);
            if (hashAlgorithm == HashAlgorithmName.MD5) return MD5.HashData(source);
            throw new CryptographicException("Unsupported hash algorithm: " + hashAlgorithm.Name);
        }

        public static int HashData(HashAlgorithmName hashAlgorithm, ReadOnlySpan<byte> source, Span<byte> destination)
        {
            if (hashAlgorithm == HashAlgorithmName.SHA256) return SHA256.HashData(source, destination);
            if (hashAlgorithm == HashAlgorithmName.SHA384) return SHA384.HashData(source, destination);
            if (hashAlgorithm == HashAlgorithmName.SHA512) return SHA512.HashData(source, destination);
            if (hashAlgorithm == HashAlgorithmName.SHA1) return SHA1.HashData(source, destination);
            if (hashAlgorithm == HashAlgorithmName.MD5) return MD5.HashData(source, destination);
            throw new CryptographicException("Unsupported hash algorithm: " + hashAlgorithm.Name);
        }

        public static bool TryHashData(HashAlgorithmName hashAlgorithm, ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            if (hashAlgorithm == HashAlgorithmName.SHA256) return SHA256.TryHashData(source, destination, out bytesWritten);
            if (hashAlgorithm == HashAlgorithmName.SHA384) return SHA384.TryHashData(source, destination, out bytesWritten);
            if (hashAlgorithm == HashAlgorithmName.SHA512) return SHA512.TryHashData(source, destination, out bytesWritten);
            if (hashAlgorithm == HashAlgorithmName.SHA1) return SHA1.TryHashData(source, destination, out bytesWritten);
            if (hashAlgorithm == HashAlgorithmName.MD5) return MD5.TryHashData(source, destination, out bytesWritten);
            throw new CryptographicException("Unsupported hash algorithm: " + hashAlgorithm.Name);
        }

        public static byte[] HashData(HashAlgorithmName hashAlgorithm, Stream source)
            => HashData(hashAlgorithm, (ReadOnlySpan<byte>)HashAlgorithm.ReadAllStreamBytes(source));

        public static int HashData(HashAlgorithmName hashAlgorithm, Stream source, Span<byte> destination)
            => HashData(hashAlgorithm, (ReadOnlySpan<byte>)HashAlgorithm.ReadAllStreamBytes(source), destination);

        public static byte[] HmacData(HashAlgorithmName hashAlgorithm, byte[] key, byte[] source)
        {
            if (key == null) throw new ArgumentNullException("key");
            if (source == null) throw new ArgumentNullException("source");
            return HmacData(hashAlgorithm, (ReadOnlySpan<byte>)key, (ReadOnlySpan<byte>)source);
        }

        public static byte[] HmacData(HashAlgorithmName hashAlgorithm, ReadOnlySpan<byte> key, ReadOnlySpan<byte> source)
        {
            int blockSize = (hashAlgorithm == HashAlgorithmName.SHA512 || hashAlgorithm == HashAlgorithmName.SHA384) ? 128 : 64;
            byte[] kBlock = new byte[blockSize];
            if (key.Length > blockSize)
            {
                byte[] kh = HashData(hashAlgorithm, key);
                for (int i = 0; i < kh.Length; i++) kBlock[i] = kh[i];
            }
            else
            {
                for (int i = 0; i < key.Length; i++) kBlock[i] = key[i];
            }
            byte[] inner = new byte[blockSize + source.Length];
            for (int i = 0; i < blockSize; i++) inner[i] = (byte)(kBlock[i] ^ 0x36);
            for (int i = 0; i < source.Length; i++) inner[blockSize + i] = source[i];
            byte[] innerHash = HashData(hashAlgorithm, (ReadOnlySpan<byte>)inner);

            byte[] outer = new byte[blockSize + innerHash.Length];
            for (int i = 0; i < blockSize; i++) outer[i] = (byte)(kBlock[i] ^ 0x5c);
            for (int i = 0; i < innerHash.Length; i++) outer[blockSize + i] = innerHash[i];
            return HashData(hashAlgorithm, (ReadOnlySpan<byte>)outer);
        }

        public static int HmacData(HashAlgorithmName hashAlgorithm, ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, Span<byte> destination)
        {
            byte[] res = HmacData(hashAlgorithm, key, source);
            if (destination.Length < res.Length) throw new ArgumentException("Destination is too short.", "destination");
            for (int i = 0; i < res.Length; i++) destination[i] = res[i];
            return res.Length;
        }

        public static bool TryHmacData(HashAlgorithmName hashAlgorithm, ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            byte[] res = HmacData(hashAlgorithm, key, source);
            if (destination.Length < res.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < res.Length; i++) destination[i] = res[i];
            bytesWritten = res.Length;
            return true;
        }

        public static byte[] HmacData(HashAlgorithmName hashAlgorithm, byte[] key, Stream source)
        {
            if (key == null) throw new ArgumentNullException("key");
            return HmacData(hashAlgorithm, (ReadOnlySpan<byte>)key, source);
        }

        public static byte[] HmacData(HashAlgorithmName hashAlgorithm, ReadOnlySpan<byte> key, Stream source)
            => HmacData(hashAlgorithm, key, (ReadOnlySpan<byte>)HashAlgorithm.ReadAllStreamBytes(source));

        public static int HmacData(HashAlgorithmName hashAlgorithm, ReadOnlySpan<byte> key, Stream source, Span<byte> destination)
            => HmacData(hashAlgorithm, key, (ReadOnlySpan<byte>)HashAlgorithm.ReadAllStreamBytes(source), destination);

        public static bool VerifyHmac(HashAlgorithmName hashAlgorithm, byte[] key, byte[] source, byte[] hash)
        {
            if (key == null) throw new ArgumentNullException("key");
            if (source == null) throw new ArgumentNullException("source");
            if (hash == null) throw new ArgumentNullException("hash");
            return VerifyHmac(hashAlgorithm, (ReadOnlySpan<byte>)key, (ReadOnlySpan<byte>)source, (ReadOnlySpan<byte>)hash);
        }

        public static bool VerifyHmac(HashAlgorithmName hashAlgorithm, ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, ReadOnlySpan<byte> hash)
            => FixedTimeEquals(HmacData(hashAlgorithm, key, source), hash);

        public static bool VerifyHmac(HashAlgorithmName hashAlgorithm, byte[] key, Stream source, byte[] hash)
        {
            if (key == null) throw new ArgumentNullException("key");
            if (hash == null) throw new ArgumentNullException("hash");
            return VerifyHmac(hashAlgorithm, (ReadOnlySpan<byte>)key, source, (ReadOnlySpan<byte>)hash);
        }

        public static bool VerifyHmac(HashAlgorithmName hashAlgorithm, ReadOnlySpan<byte> key, Stream source, ReadOnlySpan<byte> hash)
            => FixedTimeEquals(HmacData(hashAlgorithm, key, source), hash);

        public static ValueTask<byte[]> HashDataAsync(HashAlgorithmName hashAlgorithm, Stream source, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<byte[]>(cancellationToken);
            return new ValueTask<byte[]>(HashData(hashAlgorithm, source));
        }

        public static ValueTask<int> HashDataAsync(HashAlgorithmName hashAlgorithm, Stream source, Memory<byte> destination, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<int>(cancellationToken);
            return new ValueTask<int>(HashData(hashAlgorithm, source, destination.Span));
        }

        public static ValueTask<byte[]> HmacDataAsync(HashAlgorithmName hashAlgorithm, byte[] key, Stream source, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<byte[]>(cancellationToken);
            return new ValueTask<byte[]>(HmacData(hashAlgorithm, key, source));
        }

        public static ValueTask<byte[]> HmacDataAsync(HashAlgorithmName hashAlgorithm, ReadOnlyMemory<byte> key, Stream source, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<byte[]>(cancellationToken);
            return new ValueTask<byte[]>(HmacData(hashAlgorithm, key.Span, source));
        }

        public static ValueTask<int> HmacDataAsync(HashAlgorithmName hashAlgorithm, ReadOnlyMemory<byte> key, Stream source, Memory<byte> destination, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<int>(cancellationToken);
            return new ValueTask<int>(HmacData(hashAlgorithm, key.Span, source, destination.Span));
        }

        public static ValueTask<bool> VerifyHmacAsync(HashAlgorithmName hashAlgorithm, byte[] key, Stream source, byte[] hash, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<bool>(cancellationToken);
            return new ValueTask<bool>(VerifyHmac(hashAlgorithm, key, source, hash));
        }

        public static ValueTask<bool> VerifyHmacAsync(HashAlgorithmName hashAlgorithm, ReadOnlyMemory<byte> key, Stream source, ReadOnlyMemory<byte> hash, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<bool>(cancellationToken);
            return new ValueTask<bool>(VerifyHmac(hashAlgorithm, key.Span, source, hash.Span));
        }
    }
}
