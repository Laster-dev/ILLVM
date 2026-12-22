using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace System.Security.Cryptography
{
    public class CryptographicUnexpectedOperationException : CryptographicException
    {
        public CryptographicUnexpectedOperationException() : base("Unexpected cryptographic operation.") { }
        public CryptographicUnexpectedOperationException(string message) : base(message) { }
        public CryptographicUnexpectedOperationException(string message, Exception inner) : base(message, inner) { }
        public CryptographicUnexpectedOperationException(string format, string insert) : base(string.Format(format, insert)) { }
    }

    public class HMACSHA384 : HMAC
    {
        public const int HashSizeInBits = 384;
        public const int HashSizeInBytes = 48;
        private bool _useLegacyHmac;

        public HMACSHA384() : this(RandomNumberGenerator.GetBytes(128)) { }
        public HMACSHA384(byte[] key)
        {
            if (key == null) throw new ArgumentNullException("key");
            HashName = "SHA384";
            HashSizeValue = HashSizeInBits;
            KeyValue = (byte[])key.Clone();
        }

        public bool ProduceLegacyHmacValues { get => _useLegacyHmac; set => _useLegacyHmac = value; }
        public override byte[] Key { get => base.Key; set => base.Key = value; }
        public override void Initialize() => base.Initialize();
        protected override byte[] ComputeHashCore(ReadOnlySpan<byte> source) => HashData(KeyValue, source);

        public static byte[] HashData(byte[] key, byte[] source) => CryptographicOperations.HmacData(HashAlgorithmName.SHA384, key, source);
        public static byte[] HashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source) => CryptographicOperations.HmacData(HashAlgorithmName.SHA384, key, source);
        public static int HashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, Span<byte> destination) => CryptographicOperations.HmacData(HashAlgorithmName.SHA384, key, source, destination);
        public static bool TryHashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten) => CryptographicOperations.TryHmacData(HashAlgorithmName.SHA384, key, source, destination, out bytesWritten);
        public static byte[] HashData(byte[] key, Stream source) => CryptographicOperations.HmacData(HashAlgorithmName.SHA384, key, source);
        public static byte[] HashData(ReadOnlySpan<byte> key, Stream source) => CryptographicOperations.HmacData(HashAlgorithmName.SHA384, key, source);
        public static int HashData(ReadOnlySpan<byte> key, Stream source, Span<byte> destination) => CryptographicOperations.HmacData(HashAlgorithmName.SHA384, key, source, destination);
        public static bool Verify(byte[] key, byte[] source, byte[] hash) => CryptographicOperations.VerifyHmac(HashAlgorithmName.SHA384, key, source, hash);
        public static bool Verify(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, ReadOnlySpan<byte> hash) => CryptographicOperations.VerifyHmac(HashAlgorithmName.SHA384, key, source, hash);
        public static bool Verify(byte[] key, Stream source, byte[] hash) => CryptographicOperations.VerifyHmac(HashAlgorithmName.SHA384, key, source, hash);
        public static bool Verify(ReadOnlySpan<byte> key, Stream source, ReadOnlySpan<byte> hash) => CryptographicOperations.VerifyHmac(HashAlgorithmName.SHA384, key, source, hash);
        public static ValueTask<byte[]> HashDataAsync(byte[] key, Stream source, CancellationToken cancellationToken = default) => CryptographicOperations.HmacDataAsync(HashAlgorithmName.SHA384, key, source, cancellationToken);
        public static ValueTask<byte[]> HashDataAsync(ReadOnlyMemory<byte> key, Stream source, CancellationToken cancellationToken = default) => CryptographicOperations.HmacDataAsync(HashAlgorithmName.SHA384, key, source, cancellationToken);
        public static ValueTask<int> HashDataAsync(ReadOnlyMemory<byte> key, Stream source, Memory<byte> destination, CancellationToken cancellationToken = default) => CryptographicOperations.HmacDataAsync(HashAlgorithmName.SHA384, key, source, destination, cancellationToken);
        public static ValueTask<bool> VerifyAsync(byte[] key, Stream source, byte[] hash, CancellationToken cancellationToken = default) => CryptographicOperations.VerifyHmacAsync(HashAlgorithmName.SHA384, key, source, hash, cancellationToken);
        public static ValueTask<bool> VerifyAsync(ReadOnlyMemory<byte> key, Stream source, ReadOnlyMemory<byte> hash, CancellationToken cancellationToken = default) => CryptographicOperations.VerifyHmacAsync(HashAlgorithmName.SHA384, key, source, hash, cancellationToken);
    }

    public class HMACMD5 : HMAC
    {
        public const int HashSizeInBits = 128;
        public const int HashSizeInBytes = 16;

        public HMACMD5() : this(RandomNumberGenerator.GetBytes(64)) { }
        public HMACMD5(byte[] key)
        {
            if (key == null) throw new ArgumentNullException("key");
            HashName = "MD5";
            HashSizeValue = HashSizeInBits;
            KeyValue = (byte[])key.Clone();
        }

        public override byte[] Key { get => base.Key; set => base.Key = value; }
        public override void Initialize() => base.Initialize();
        protected override byte[] ComputeHashCore(ReadOnlySpan<byte> source) => HashData(KeyValue, source);

        public static byte[] HashData(byte[] key, byte[] source) => CryptographicOperations.HmacData(HashAlgorithmName.MD5, key, source);
        public static byte[] HashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source) => CryptographicOperations.HmacData(HashAlgorithmName.MD5, key, source);
        public static int HashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, Span<byte> destination) => CryptographicOperations.HmacData(HashAlgorithmName.MD5, key, source, destination);
        public static bool TryHashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten) => CryptographicOperations.TryHmacData(HashAlgorithmName.MD5, key, source, destination, out bytesWritten);
        public static byte[] HashData(byte[] key, Stream source) => CryptographicOperations.HmacData(HashAlgorithmName.MD5, key, source);
        public static byte[] HashData(ReadOnlySpan<byte> key, Stream source) => CryptographicOperations.HmacData(HashAlgorithmName.MD5, key, source);
        public static int HashData(ReadOnlySpan<byte> key, Stream source, Span<byte> destination) => CryptographicOperations.HmacData(HashAlgorithmName.MD5, key, source, destination);
        public static bool Verify(byte[] key, byte[] source, byte[] hash) => CryptographicOperations.VerifyHmac(HashAlgorithmName.MD5, key, source, hash);
        public static bool Verify(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, ReadOnlySpan<byte> hash) => CryptographicOperations.VerifyHmac(HashAlgorithmName.MD5, key, source, hash);
        public static bool Verify(byte[] key, Stream source, byte[] hash) => CryptographicOperations.VerifyHmac(HashAlgorithmName.MD5, key, source, hash);
        public static bool Verify(ReadOnlySpan<byte> key, Stream source, ReadOnlySpan<byte> hash) => CryptographicOperations.VerifyHmac(HashAlgorithmName.MD5, key, source, hash);
        public static ValueTask<byte[]> HashDataAsync(byte[] key, Stream source, CancellationToken cancellationToken = default) => CryptographicOperations.HmacDataAsync(HashAlgorithmName.MD5, key, source, cancellationToken);
        public static ValueTask<byte[]> HashDataAsync(ReadOnlyMemory<byte> key, Stream source, CancellationToken cancellationToken = default) => CryptographicOperations.HmacDataAsync(HashAlgorithmName.MD5, key, source, cancellationToken);
        public static ValueTask<int> HashDataAsync(ReadOnlyMemory<byte> key, Stream source, Memory<byte> destination, CancellationToken cancellationToken = default) => CryptographicOperations.HmacDataAsync(HashAlgorithmName.MD5, key, source, destination, cancellationToken);
        public static ValueTask<bool> VerifyAsync(byte[] key, Stream source, byte[] hash, CancellationToken cancellationToken = default) => CryptographicOperations.VerifyHmacAsync(HashAlgorithmName.MD5, key, source, hash, cancellationToken);
        public static ValueTask<bool> VerifyAsync(ReadOnlyMemory<byte> key, Stream source, ReadOnlyMemory<byte> hash, CancellationToken cancellationToken = default) => CryptographicOperations.VerifyHmacAsync(HashAlgorithmName.MD5, key, source, hash, cancellationToken);
    }
}
