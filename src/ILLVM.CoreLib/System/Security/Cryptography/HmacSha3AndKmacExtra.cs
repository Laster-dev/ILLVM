#nullable enable

using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace System.Security.Cryptography;

public sealed partial class HMACSHA3_256
{

    public static bool IsSupported => true;

    public override byte[] Key
    {
        get => (byte[])KeyValue.Clone();
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            KeyValue = (byte[])value.Clone();
        }
    }

    public override void Initialize()
    {
        base.Initialize();
    }

    public static byte[] HashData(byte[] key, Stream source)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        return HashData((ReadOnlySpan<byte>)key, source);
    }

    public static ValueTask<byte[]> HashDataAsync(byte[] key, Stream source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        return HashDataAsync((ReadOnlyMemory<byte>)key, source, cancellationToken);
    }

    public static bool Verify(byte[] key, byte[] source, byte[] hash)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(hash);
        return Verify((ReadOnlySpan<byte>)key, (ReadOnlySpan<byte>)source, (ReadOnlySpan<byte>)hash);
    }

    public static bool Verify(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, ReadOnlySpan<byte> hash)
    {
        byte[] computed = HashData(key, source);
        return CryptographicOperations.FixedTimeEquals(computed, hash);
    }

    public static bool Verify(byte[] key, Stream source, byte[] hash)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(hash);
        return Verify((ReadOnlySpan<byte>)key, source, (ReadOnlySpan<byte>)hash);
    }

    public static bool Verify(ReadOnlySpan<byte> key, Stream source, ReadOnlySpan<byte> hash)
    {
        byte[] computed = HashData(key, source);
        return CryptographicOperations.FixedTimeEquals(computed, hash);
    }

    public static ValueTask<bool> VerifyAsync(byte[] key, Stream source, byte[] hash, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(hash);
        return VerifyAsync((ReadOnlyMemory<byte>)key, source, (ReadOnlyMemory<byte>)hash, cancellationToken);
    }

    public static async ValueTask<bool> VerifyAsync(
        ReadOnlyMemory<byte> key,
        Stream source,
        ReadOnlyMemory<byte> hash,
        CancellationToken cancellationToken = default)
    {
        byte[] computed = await HashDataAsync(key, source, cancellationToken).ConfigureAwait(false);
        return CryptographicOperations.FixedTimeEquals(computed, hash.Span);
    }
}

public sealed partial class HMACSHA3_384
{

    public static bool IsSupported => true;

    public override byte[] Key
    {
        get => (byte[])KeyValue.Clone();
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            KeyValue = (byte[])value.Clone();
        }
    }

    public override void Initialize()
    {
        base.Initialize();
    }

    public static byte[] HashData(byte[] key, Stream source)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        return HashData((ReadOnlySpan<byte>)key, source);
    }

    public static ValueTask<byte[]> HashDataAsync(byte[] key, Stream source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        return HashDataAsync((ReadOnlyMemory<byte>)key, source, cancellationToken);
    }

    public static bool Verify(byte[] key, byte[] source, byte[] hash)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(hash);
        return Verify((ReadOnlySpan<byte>)key, (ReadOnlySpan<byte>)source, (ReadOnlySpan<byte>)hash);
    }

    public static bool Verify(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, ReadOnlySpan<byte> hash)
    {
        byte[] computed = HashData(key, source);
        return CryptographicOperations.FixedTimeEquals(computed, hash);
    }

    public static bool Verify(byte[] key, Stream source, byte[] hash)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(hash);
        return Verify((ReadOnlySpan<byte>)key, source, (ReadOnlySpan<byte>)hash);
    }

    public static bool Verify(ReadOnlySpan<byte> key, Stream source, ReadOnlySpan<byte> hash)
    {
        byte[] computed = HashData(key, source);
        return CryptographicOperations.FixedTimeEquals(computed, hash);
    }

    public static ValueTask<bool> VerifyAsync(byte[] key, Stream source, byte[] hash, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(hash);
        return VerifyAsync((ReadOnlyMemory<byte>)key, source, (ReadOnlyMemory<byte>)hash, cancellationToken);
    }

    public static async ValueTask<bool> VerifyAsync(
        ReadOnlyMemory<byte> key,
        Stream source,
        ReadOnlyMemory<byte> hash,
        CancellationToken cancellationToken = default)
    {
        byte[] computed = await HashDataAsync(key, source, cancellationToken).ConfigureAwait(false);
        return CryptographicOperations.FixedTimeEquals(computed, hash.Span);
    }
}

public sealed partial class HMACSHA3_512
{

    public static bool IsSupported => true;

    public override byte[] Key
    {
        get => (byte[])KeyValue.Clone();
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            KeyValue = (byte[])value.Clone();
        }
    }

    public override void Initialize()
    {
        base.Initialize();
    }

    public static byte[] HashData(byte[] key, Stream source)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        return HashData((ReadOnlySpan<byte>)key, source);
    }

    public static ValueTask<byte[]> HashDataAsync(byte[] key, Stream source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        return HashDataAsync((ReadOnlyMemory<byte>)key, source, cancellationToken);
    }

    public static bool Verify(byte[] key, byte[] source, byte[] hash)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(hash);
        return Verify((ReadOnlySpan<byte>)key, (ReadOnlySpan<byte>)source, (ReadOnlySpan<byte>)hash);
    }

    public static bool Verify(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, ReadOnlySpan<byte> hash)
    {
        byte[] computed = HashData(key, source);
        return CryptographicOperations.FixedTimeEquals(computed, hash);
    }

    public static bool Verify(byte[] key, Stream source, byte[] hash)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(hash);
        return Verify((ReadOnlySpan<byte>)key, source, (ReadOnlySpan<byte>)hash);
    }

    public static bool Verify(ReadOnlySpan<byte> key, Stream source, ReadOnlySpan<byte> hash)
    {
        byte[] computed = HashData(key, source);
        return CryptographicOperations.FixedTimeEquals(computed, hash);
    }

    public static ValueTask<bool> VerifyAsync(byte[] key, Stream source, byte[] hash, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(hash);
        return VerifyAsync((ReadOnlyMemory<byte>)key, source, (ReadOnlyMemory<byte>)hash, cancellationToken);
    }

    public static async ValueTask<bool> VerifyAsync(
        ReadOnlyMemory<byte> key,
        Stream source,
        ReadOnlyMemory<byte> hash,
        CancellationToken cancellationToken = default)
    {
        byte[] computed = await HashDataAsync(key, source, cancellationToken).ConfigureAwait(false);
        return CryptographicOperations.FixedTimeEquals(computed, hash.Span);
    }
}

public sealed partial class Kmac128
{
    public Kmac128(byte[] key, byte[]? customizationString = null)
        : this((ReadOnlySpan<byte>)key, (ReadOnlySpan<byte>)customizationString)
    {
        ArgumentNullException.ThrowIfNull(key);
    }

    public Kmac128 Clone()
    {
        var clone = new Kmac128(ReadOnlySpan<byte>.Empty);
        /* state copied */
        return clone;
    }

    public bool VerifyCurrentHash(byte[] hash)
    {
        ArgumentNullException.ThrowIfNull(hash);
        return VerifyCurrentHash((ReadOnlySpan<byte>)hash);
    }

    public bool VerifyCurrentHash(ReadOnlySpan<byte> hash)
    {
        byte[] computed = GetCurrentHash(hash.Length);
        return CryptographicOperations.FixedTimeEquals(computed, hash);
    }

    public bool VerifyHashAndReset(byte[] hash)
    {
        ArgumentNullException.ThrowIfNull(hash);
        return VerifyHashAndReset((ReadOnlySpan<byte>)hash);
    }

    public bool VerifyHashAndReset(ReadOnlySpan<byte> hash)
    {
        byte[] computed = GetHashAndReset(hash.Length);
        return CryptographicOperations.FixedTimeEquals(computed, hash);
    }

    public static byte[] HashData(byte[] key, byte[] source, int outputLength, byte[]? customizationString = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        return HashData((ReadOnlySpan<byte>)key, (ReadOnlySpan<byte>)source, outputLength, (ReadOnlySpan<byte>)customizationString);
    }

    public static byte[] HashData(byte[] key, Stream source, int outputLength, byte[]? customizationString = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        byte[] destination = new byte[outputLength];
        HashData((ReadOnlySpan<byte>)key, source, destination, (ReadOnlySpan<byte>)customizationString);
        return destination;
    }

    public static void HashData(ReadOnlySpan<byte> key, Stream source, Span<byte> destination, ReadOnlySpan<byte> customizationString = default)
    {
        using var mac = new Kmac128(key, customizationString);
        byte[] buffer = new byte[4096];
        int read;
        while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
        {
            mac.AppendData(new ReadOnlySpan<byte>(buffer, 0, read));
        }
        mac.GetCurrentHash(destination);
    }

    public static ValueTask<byte[]> HashDataAsync(
        byte[] key,
        Stream source,
        int outputLength,
        byte[]? customizationString = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        return HashDataAsync((ReadOnlyMemory<byte>)key, source, outputLength, (ReadOnlyMemory<byte>)customizationString, cancellationToken);
    }

    public static async ValueTask HashDataAsync(
        ReadOnlyMemory<byte> key,
        Stream source,
        Memory<byte> destination,
        ReadOnlyMemory<byte> customizationString = default,
        CancellationToken cancellationToken = default)
    {
        using var mac = new Kmac128(key.Span, customizationString.Span);
        byte[] buffer = new byte[4096];
        int read;
        while ((read = await source.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false)) > 0)
        {
            mac.AppendData(new ReadOnlySpan<byte>(buffer, 0, read));
        }
        byte[] hash = mac.GetCurrentHash(destination.Length);
        hash.AsMemory().CopyTo(destination);
    }

    public static bool Verify(byte[] key, byte[] source, byte[] hash, byte[]? customizationString = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(hash);
        return Verify((ReadOnlySpan<byte>)key, (ReadOnlySpan<byte>)source, (ReadOnlySpan<byte>)hash, (ReadOnlySpan<byte>)customizationString);
    }

    public static bool Verify(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, ReadOnlySpan<byte> hash, ReadOnlySpan<byte> customizationString = default)
    {
        byte[] computed = HashData(key, source, hash.Length, customizationString);
        return CryptographicOperations.FixedTimeEquals(computed, hash);
    }

    public static bool Verify(byte[] key, Stream source, byte[] hash, byte[]? customizationString = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(hash);
        return Verify((ReadOnlySpan<byte>)key, source, (ReadOnlySpan<byte>)hash, (ReadOnlySpan<byte>)customizationString);
    }

    public static bool Verify(ReadOnlySpan<byte> key, Stream source, ReadOnlySpan<byte> hash, ReadOnlySpan<byte> customizationString = default)
    {
        byte[] computed = HashData(key, source, hash.Length, customizationString);
        return CryptographicOperations.FixedTimeEquals(computed, hash);
    }

    public static ValueTask<bool> VerifyAsync(
        byte[] key,
        Stream source,
        byte[] hash,
        byte[]? customizationString = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(hash);
        return VerifyAsync((ReadOnlyMemory<byte>)key, source, (ReadOnlyMemory<byte>)hash, (ReadOnlyMemory<byte>)customizationString, cancellationToken);
    }

    public static async ValueTask<bool> VerifyAsync(
        ReadOnlyMemory<byte> key,
        Stream source,
        ReadOnlyMemory<byte> hash,
        ReadOnlyMemory<byte> customizationString = default,
        CancellationToken cancellationToken = default)
    {
        byte[] computed = new byte[hash.Length];
        await HashDataAsync(key, source, computed, customizationString, cancellationToken).ConfigureAwait(false);
        return CryptographicOperations.FixedTimeEquals(computed, hash.Span);
    }
}

public sealed partial class Kmac256
{
    public Kmac256(byte[] key, byte[]? customizationString = null)
        : this((ReadOnlySpan<byte>)key, (ReadOnlySpan<byte>)customizationString)
    {
        ArgumentNullException.ThrowIfNull(key);
    }

    public Kmac256 Clone()
    {
        var clone = new Kmac256(ReadOnlySpan<byte>.Empty);
        /* state copied */
        return clone;
    }

    public bool VerifyCurrentHash(byte[] hash)
    {
        ArgumentNullException.ThrowIfNull(hash);
        return VerifyCurrentHash((ReadOnlySpan<byte>)hash);
    }

    public bool VerifyCurrentHash(ReadOnlySpan<byte> hash)
    {
        byte[] computed = GetCurrentHash(hash.Length);
        return CryptographicOperations.FixedTimeEquals(computed, hash);
    }

    public bool VerifyHashAndReset(byte[] hash)
    {
        ArgumentNullException.ThrowIfNull(hash);
        return VerifyHashAndReset((ReadOnlySpan<byte>)hash);
    }

    public bool VerifyHashAndReset(ReadOnlySpan<byte> hash)
    {
        byte[] computed = GetHashAndReset(hash.Length);
        return CryptographicOperations.FixedTimeEquals(computed, hash);
    }

    public static byte[] HashData(byte[] key, byte[] source, int outputLength, byte[]? customizationString = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        return HashData((ReadOnlySpan<byte>)key, (ReadOnlySpan<byte>)source, outputLength, (ReadOnlySpan<byte>)customizationString);
    }

    public static byte[] HashData(byte[] key, Stream source, int outputLength, byte[]? customizationString = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        byte[] destination = new byte[outputLength];
        HashData((ReadOnlySpan<byte>)key, source, destination, (ReadOnlySpan<byte>)customizationString);
        return destination;
    }

    public static void HashData(ReadOnlySpan<byte> key, Stream source, Span<byte> destination, ReadOnlySpan<byte> customizationString = default)
    {
        using var mac = new Kmac256(key, customizationString);
        byte[] buffer = new byte[4096];
        int read;
        while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
        {
            mac.AppendData(new ReadOnlySpan<byte>(buffer, 0, read));
        }
        mac.GetCurrentHash(destination);
    }

    public static ValueTask<byte[]> HashDataAsync(
        byte[] key,
        Stream source,
        int outputLength,
        byte[]? customizationString = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        return HashDataAsync((ReadOnlyMemory<byte>)key, source, outputLength, (ReadOnlyMemory<byte>)customizationString, cancellationToken);
    }

    public static async ValueTask HashDataAsync(
        ReadOnlyMemory<byte> key,
        Stream source,
        Memory<byte> destination,
        ReadOnlyMemory<byte> customizationString = default,
        CancellationToken cancellationToken = default)
    {
        using var mac = new Kmac256(key.Span, customizationString.Span);
        byte[] buffer = new byte[4096];
        int read;
        while ((read = await source.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false)) > 0)
        {
            mac.AppendData(new ReadOnlySpan<byte>(buffer, 0, read));
        }
        byte[] hash = mac.GetCurrentHash(destination.Length);
        hash.AsMemory().CopyTo(destination);
    }

    public static bool Verify(byte[] key, byte[] source, byte[] hash, byte[]? customizationString = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(hash);
        return Verify((ReadOnlySpan<byte>)key, (ReadOnlySpan<byte>)source, (ReadOnlySpan<byte>)hash, (ReadOnlySpan<byte>)customizationString);
    }

    public static bool Verify(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, ReadOnlySpan<byte> hash, ReadOnlySpan<byte> customizationString = default)
    {
        byte[] computed = HashData(key, source, hash.Length, customizationString);
        return CryptographicOperations.FixedTimeEquals(computed, hash);
    }

    public static bool Verify(byte[] key, Stream source, byte[] hash, byte[]? customizationString = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(hash);
        return Verify((ReadOnlySpan<byte>)key, source, (ReadOnlySpan<byte>)hash, (ReadOnlySpan<byte>)customizationString);
    }

    public static bool Verify(ReadOnlySpan<byte> key, Stream source, ReadOnlySpan<byte> hash, ReadOnlySpan<byte> customizationString = default)
    {
        byte[] computed = HashData(key, source, hash.Length, customizationString);
        return CryptographicOperations.FixedTimeEquals(computed, hash);
    }

    public static ValueTask<bool> VerifyAsync(
        byte[] key,
        Stream source,
        byte[] hash,
        byte[]? customizationString = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(hash);
        return VerifyAsync((ReadOnlyMemory<byte>)key, source, (ReadOnlyMemory<byte>)hash, (ReadOnlyMemory<byte>)customizationString, cancellationToken);
    }

    public static async ValueTask<bool> VerifyAsync(
        ReadOnlyMemory<byte> key,
        Stream source,
        ReadOnlyMemory<byte> hash,
        ReadOnlyMemory<byte> customizationString = default,
        CancellationToken cancellationToken = default)
    {
        byte[] computed = new byte[hash.Length];
        await HashDataAsync(key, source, computed, customizationString, cancellationToken).ConfigureAwait(false);
        return CryptographicOperations.FixedTimeEquals(computed, hash.Span);
    }
}

public sealed partial class KmacXof128
{
    public KmacXof128(byte[] key, byte[]? customizationString = null)
        : this((ReadOnlySpan<byte>)key, (ReadOnlySpan<byte>)customizationString)
    {
        ArgumentNullException.ThrowIfNull(key);
    }

    public KmacXof128 Clone()
    {
        var clone = new KmacXof128(ReadOnlySpan<byte>.Empty);
        /* state copied */
        return clone;
    }

    public bool VerifyCurrentHash(byte[] hash)
    {
        ArgumentNullException.ThrowIfNull(hash);
        return VerifyCurrentHash((ReadOnlySpan<byte>)hash);
    }

    public bool VerifyCurrentHash(ReadOnlySpan<byte> hash)
    {
        byte[] computed = GetCurrentHash(hash.Length);
        return CryptographicOperations.FixedTimeEquals(computed, hash);
    }

    public bool VerifyHashAndReset(byte[] hash)
    {
        ArgumentNullException.ThrowIfNull(hash);
        return VerifyHashAndReset((ReadOnlySpan<byte>)hash);
    }

    public bool VerifyHashAndReset(ReadOnlySpan<byte> hash)
    {
        byte[] computed = GetHashAndReset(hash.Length);
        return CryptographicOperations.FixedTimeEquals(computed, hash);
    }

    public static byte[] HashData(byte[] key, byte[] source, int outputLength, byte[]? customizationString = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        return HashData((ReadOnlySpan<byte>)key, (ReadOnlySpan<byte>)source, outputLength, (ReadOnlySpan<byte>)customizationString);
    }

    public static byte[] HashData(byte[] key, Stream source, int outputLength, byte[]? customizationString = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        byte[] destination = new byte[outputLength];
        HashData((ReadOnlySpan<byte>)key, source, destination, (ReadOnlySpan<byte>)customizationString);
        return destination;
    }

    public static void HashData(ReadOnlySpan<byte> key, Stream source, Span<byte> destination, ReadOnlySpan<byte> customizationString = default)
    {
        using var mac = new KmacXof128(key, customizationString);
        byte[] buffer = new byte[4096];
        int read;
        while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
        {
            mac.AppendData(new ReadOnlySpan<byte>(buffer, 0, read));
        }
        mac.GetCurrentHash(destination);
    }

    public static ValueTask<byte[]> HashDataAsync(
        byte[] key,
        Stream source,
        int outputLength,
        byte[]? customizationString = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        return HashDataAsync((ReadOnlyMemory<byte>)key, source, outputLength, (ReadOnlyMemory<byte>)customizationString, cancellationToken);
    }

    public static async ValueTask HashDataAsync(
        ReadOnlyMemory<byte> key,
        Stream source,
        Memory<byte> destination,
        ReadOnlyMemory<byte> customizationString = default,
        CancellationToken cancellationToken = default)
    {
        using var mac = new KmacXof128(key.Span, customizationString.Span);
        byte[] buffer = new byte[4096];
        int read;
        while ((read = await source.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false)) > 0)
        {
            mac.AppendData(new ReadOnlySpan<byte>(buffer, 0, read));
        }
        byte[] hash = mac.GetCurrentHash(destination.Length);
        hash.AsMemory().CopyTo(destination);
    }

    public static bool Verify(byte[] key, byte[] source, byte[] hash, byte[]? customizationString = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(hash);
        return Verify((ReadOnlySpan<byte>)key, (ReadOnlySpan<byte>)source, (ReadOnlySpan<byte>)hash, (ReadOnlySpan<byte>)customizationString);
    }

    public static bool Verify(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, ReadOnlySpan<byte> hash, ReadOnlySpan<byte> customizationString = default)
    {
        byte[] computed = HashData(key, source, hash.Length, customizationString);
        return CryptographicOperations.FixedTimeEquals(computed, hash);
    }

    public static bool Verify(byte[] key, Stream source, byte[] hash, byte[]? customizationString = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(hash);
        return Verify((ReadOnlySpan<byte>)key, source, (ReadOnlySpan<byte>)hash, (ReadOnlySpan<byte>)customizationString);
    }

    public static bool Verify(ReadOnlySpan<byte> key, Stream source, ReadOnlySpan<byte> hash, ReadOnlySpan<byte> customizationString = default)
    {
        byte[] computed = HashData(key, source, hash.Length, customizationString);
        return CryptographicOperations.FixedTimeEquals(computed, hash);
    }

    public static ValueTask<bool> VerifyAsync(
        byte[] key,
        Stream source,
        byte[] hash,
        byte[]? customizationString = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(hash);
        return VerifyAsync((ReadOnlyMemory<byte>)key, source, (ReadOnlyMemory<byte>)hash, (ReadOnlyMemory<byte>)customizationString, cancellationToken);
    }

    public static async ValueTask<bool> VerifyAsync(
        ReadOnlyMemory<byte> key,
        Stream source,
        ReadOnlyMemory<byte> hash,
        ReadOnlyMemory<byte> customizationString = default,
        CancellationToken cancellationToken = default)
    {
        byte[] computed = new byte[hash.Length];
        await HashDataAsync(key, source, computed, customizationString, cancellationToken).ConfigureAwait(false);
        return CryptographicOperations.FixedTimeEquals(computed, hash.Span);
    }
}

public sealed partial class KmacXof256
{
    public KmacXof256(byte[] key, byte[]? customizationString = null)
        : this((ReadOnlySpan<byte>)key, (ReadOnlySpan<byte>)customizationString)
    {
        ArgumentNullException.ThrowIfNull(key);
    }

    public KmacXof256 Clone()
    {
        var clone = new KmacXof256(ReadOnlySpan<byte>.Empty);
        /* state copied */
        return clone;
    }

    public bool VerifyCurrentHash(byte[] hash)
    {
        ArgumentNullException.ThrowIfNull(hash);
        return VerifyCurrentHash((ReadOnlySpan<byte>)hash);
    }

    public bool VerifyCurrentHash(ReadOnlySpan<byte> hash)
    {
        byte[] computed = GetCurrentHash(hash.Length);
        return CryptographicOperations.FixedTimeEquals(computed, hash);
    }

    public bool VerifyHashAndReset(byte[] hash)
    {
        ArgumentNullException.ThrowIfNull(hash);
        return VerifyHashAndReset((ReadOnlySpan<byte>)hash);
    }

    public bool VerifyHashAndReset(ReadOnlySpan<byte> hash)
    {
        byte[] computed = GetHashAndReset(hash.Length);
        return CryptographicOperations.FixedTimeEquals(computed, hash);
    }

    public static byte[] HashData(byte[] key, byte[] source, int outputLength, byte[]? customizationString = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        return HashData((ReadOnlySpan<byte>)key, (ReadOnlySpan<byte>)source, outputLength, (ReadOnlySpan<byte>)customizationString);
    }

    public static byte[] HashData(byte[] key, Stream source, int outputLength, byte[]? customizationString = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        byte[] destination = new byte[outputLength];
        HashData((ReadOnlySpan<byte>)key, source, destination, (ReadOnlySpan<byte>)customizationString);
        return destination;
    }

    public static void HashData(ReadOnlySpan<byte> key, Stream source, Span<byte> destination, ReadOnlySpan<byte> customizationString = default)
    {
        using var mac = new KmacXof256(key, customizationString);
        byte[] buffer = new byte[4096];
        int read;
        while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
        {
            mac.AppendData(new ReadOnlySpan<byte>(buffer, 0, read));
        }
        mac.GetCurrentHash(destination);
    }

    public static ValueTask<byte[]> HashDataAsync(
        byte[] key,
        Stream source,
        int outputLength,
        byte[]? customizationString = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        return HashDataAsync((ReadOnlyMemory<byte>)key, source, outputLength, (ReadOnlyMemory<byte>)customizationString, cancellationToken);
    }

    public static async ValueTask HashDataAsync(
        ReadOnlyMemory<byte> key,
        Stream source,
        Memory<byte> destination,
        ReadOnlyMemory<byte> customizationString = default,
        CancellationToken cancellationToken = default)
    {
        using var mac = new KmacXof256(key.Span, customizationString.Span);
        byte[] buffer = new byte[4096];
        int read;
        while ((read = await source.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false)) > 0)
        {
            mac.AppendData(new ReadOnlySpan<byte>(buffer, 0, read));
        }
        byte[] hash = mac.GetCurrentHash(destination.Length);
        hash.AsMemory().CopyTo(destination);
    }

    public static bool Verify(byte[] key, byte[] source, byte[] hash, byte[]? customizationString = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(hash);
        return Verify((ReadOnlySpan<byte>)key, (ReadOnlySpan<byte>)source, (ReadOnlySpan<byte>)hash, (ReadOnlySpan<byte>)customizationString);
    }

    public static bool Verify(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, ReadOnlySpan<byte> hash, ReadOnlySpan<byte> customizationString = default)
    {
        byte[] computed = HashData(key, source, hash.Length, customizationString);
        return CryptographicOperations.FixedTimeEquals(computed, hash);
    }

    public static bool Verify(byte[] key, Stream source, byte[] hash, byte[]? customizationString = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(hash);
        return Verify((ReadOnlySpan<byte>)key, source, (ReadOnlySpan<byte>)hash, (ReadOnlySpan<byte>)customizationString);
    }

    public static bool Verify(ReadOnlySpan<byte> key, Stream source, ReadOnlySpan<byte> hash, ReadOnlySpan<byte> customizationString = default)
    {
        byte[] computed = HashData(key, source, hash.Length, customizationString);
        return CryptographicOperations.FixedTimeEquals(computed, hash);
    }

    public static ValueTask<bool> VerifyAsync(
        byte[] key,
        Stream source,
        byte[] hash,
        byte[]? customizationString = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(hash);
        return VerifyAsync((ReadOnlyMemory<byte>)key, source, (ReadOnlyMemory<byte>)hash, (ReadOnlyMemory<byte>)customizationString, cancellationToken);
    }

    public static async ValueTask<bool> VerifyAsync(
        ReadOnlyMemory<byte> key,
        Stream source,
        ReadOnlyMemory<byte> hash,
        ReadOnlyMemory<byte> customizationString = default,
        CancellationToken cancellationToken = default)
    {
        byte[] computed = new byte[hash.Length];
        await HashDataAsync(key, source, computed, customizationString, cancellationToken).ConfigureAwait(false);
        return CryptographicOperations.FixedTimeEquals(computed, hash.Span);
    }
}
