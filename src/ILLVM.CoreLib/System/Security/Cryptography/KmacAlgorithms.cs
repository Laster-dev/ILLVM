// KmacAlgorithms.cs
#nullable enable

using System;
using System.Buffers;
using System.IO;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace System.Security.Cryptography
{
    /// <summary>
    /// Computes a Keyed-MAC (KMAC128) using NIST SP 800-185 cSHAKE128 with Keccak-f[1600].
    /// </summary>
    public sealed class Kmac128 : IDisposable
    {
        private KmacEngine _engine;
        private bool _disposed;

        /// <summary>Gets a value that indicates whether KMAC128 is supported in this environment.</summary>
        public static bool IsSupported => true;

        /// <summary>Initializes a new instance of <see cref="Kmac128"/>.</summary>
        public Kmac128(byte[] key, ReadOnlySpan<byte> customizationString = default)
            : this(key.AsSpan(), customizationString)
        {
        }

        /// <summary>Initializes a new instance of <see cref="Kmac128"/>.</summary>
        public Kmac128(ReadOnlySpan<byte> key, ReadOnlySpan<byte> customizationString = default)
        {
            _engine = new KmacEngine(key, customizationString, rateBytes: 168, cshakePrefix: "KMAC"u8, isXof: false);
        }

        /// <summary>Appends data to the KMAC128 computation.</summary>
        public void AppendData(byte[] source)
        {
            ArgumentNullException.ThrowIfNull(source);
            AppendData(source.AsSpan());
        }

        /// <summary>Appends data to the KMAC128 computation.</summary>
        public void AppendData(ReadOnlySpan<byte> source)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _engine.AppendData(source);
        }

        /// <summary>Gets the current MAC value without resetting the state.</summary>
        public byte[] GetCurrentHash(int outputLength = 32)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputLength);
            byte[] result = new byte[outputLength];
            _engine.GetCurrentHash(result);
            return result;
        }

        /// <summary>Writes the current MAC value into <paramref name="destination"/> without resetting the state.</summary>
        public int GetCurrentHash(Span<byte> destination)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _engine.GetCurrentHash(destination);
        }

        /// <summary>Tries to write the current MAC value into <paramref name="destination"/> without resetting the state.</summary>
        public bool TryGetCurrentHash(Span<byte> destination, out int bytesWritten)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _engine.TryGetCurrentHash(destination, out bytesWritten);
        }

        /// <summary>Gets the current MAC value and resets the instance for reuse.</summary>
        public byte[] GetHashAndReset(int outputLength = 32)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputLength);
            byte[] result = new byte[outputLength];
            _engine.GetHashAndReset(result);
            return result;
        }

        /// <summary>Writes the current MAC value into <paramref name="destination"/> and resets the instance.</summary>
        public int GetHashAndReset(Span<byte> destination)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _engine.GetHashAndReset(destination);
        }

        /// <summary>Tries to write the current MAC value into <paramref name="destination"/> and resets the instance.</summary>
        public bool TryGetHashAndReset(Span<byte> destination, out int bytesWritten)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _engine.TryGetHashAndReset(destination, out bytesWritten);
        }

        /// <summary>Resets the instance to its initial keyed state.</summary>
        public void Reset()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _engine.Reset();
        }

        /// <summary>Releases resources used by this instance and wipes sensitive state.</summary>
        public void Dispose()
        {
            if (!_disposed)
            {
                _engine.Dispose();
                _disposed = true;
            }
        }

        /// <summary>Computes KMAC128 in one shot.</summary>
        public static byte[] HashData(byte[] key, byte[] source, int outputLength = 32, ReadOnlySpan<byte> customizationString = default)
        {
            ArgumentNullException.ThrowIfNull(key);
            ArgumentNullException.ThrowIfNull(source);
            return HashData(key.AsSpan(), source.AsSpan(), outputLength, customizationString);
        }

        /// <summary>Computes KMAC128 in one shot.</summary>
        public static byte[] HashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, int outputLength = 32, ReadOnlySpan<byte> customizationString = default)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputLength);
            byte[] result = new byte[outputLength];
            HashData(key, source, result, customizationString);
            return result;
        }

        /// <summary>Computes KMAC128 into <paramref name="destination"/>.</summary>
        public static int HashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, Span<byte> destination, ReadOnlySpan<byte> customizationString = default)
        {
            return KmacEngine.HashOneShot(key, source, destination, customizationString, rateBytes: 168, cshakePrefix: "KMAC"u8, isXof: false);
        }

        /// <summary>Computes KMAC128 over a stream.</summary>
        public static byte[] HashData(ReadOnlySpan<byte> key, Stream source, int outputLength = 32, ReadOnlySpan<byte> customizationString = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputLength);
            using var kmac = new Kmac128(key, customizationString);
            byte[] buffer = ArrayPool<byte>.Shared.Rent(8192);
            try
            {
                int read;
                while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
                {
                    kmac.AppendData(buffer.AsSpan(0, read));
                }
                return kmac.GetHashAndReset(outputLength);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(buffer);
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        /// <summary>Asynchronously computes KMAC128 over a stream.</summary>
        public static async ValueTask<byte[]> HashDataAsync(ReadOnlyMemory<byte> key, Stream source, int outputLength = 32, ReadOnlyMemory<byte> customizationString = default, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputLength);
            using var kmac = new Kmac128(key.Span, customizationString.Span);
            byte[] buffer = ArrayPool<byte>.Shared.Rent(8192);
            try
            {
                int read;
                while ((read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false)) > 0)
                {
                    kmac.AppendData(buffer.AsSpan(0, read));
                }
                return kmac.GetHashAndReset(outputLength);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(buffer);
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }
    }

    /// <summary>
    /// Computes a Keyed-MAC (KMAC256) using NIST SP 800-185 cSHAKE256 with Keccak-f[1600].
    /// </summary>
    public sealed class Kmac256 : IDisposable
    {
        private KmacEngine _engine;
        private bool _disposed;

        /// <summary>Gets a value that indicates whether KMAC256 is supported in this environment.</summary>
        public static bool IsSupported => true;

        /// <summary>Initializes a new instance of <see cref="Kmac256"/>.</summary>
        public Kmac256(byte[] key, ReadOnlySpan<byte> customizationString = default)
            : this(key.AsSpan(), customizationString)
        {
        }

        /// <summary>Initializes a new instance of <see cref="Kmac256"/>.</summary>
        public Kmac256(ReadOnlySpan<byte> key, ReadOnlySpan<byte> customizationString = default)
        {
            _engine = new KmacEngine(key, customizationString, rateBytes: 136, cshakePrefix: "KMAC"u8, isXof: false);
        }

        /// <summary>Appends data to the KMAC256 computation.</summary>
        public void AppendData(byte[] source)
        {
            ArgumentNullException.ThrowIfNull(source);
            AppendData(source.AsSpan());
        }

        /// <summary>Appends data to the KMAC256 computation.</summary>
        public void AppendData(ReadOnlySpan<byte> source)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _engine.AppendData(source);
        }

        /// <summary>Gets the current MAC value without resetting the state.</summary>
        public byte[] GetCurrentHash(int outputLength = 64)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputLength);
            byte[] result = new byte[outputLength];
            _engine.GetCurrentHash(result);
            return result;
        }

        /// <summary>Writes the current MAC value into <paramref name="destination"/> without resetting the state.</summary>
        public int GetCurrentHash(Span<byte> destination)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _engine.GetCurrentHash(destination);
        }

        /// <summary>Tries to write the current MAC value into <paramref name="destination"/> without resetting the state.</summary>
        public bool TryGetCurrentHash(Span<byte> destination, out int bytesWritten)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _engine.TryGetCurrentHash(destination, out bytesWritten);
        }

        /// <summary>Gets the current MAC value and resets the instance for reuse.</summary>
        public byte[] GetHashAndReset(int outputLength = 64)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputLength);
            byte[] result = new byte[outputLength];
            _engine.GetHashAndReset(result);
            return result;
        }

        /// <summary>Writes the current MAC value into <paramref name="destination"/> and resets the instance.</summary>
        public int GetHashAndReset(Span<byte> destination)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _engine.GetHashAndReset(destination);
        }

        /// <summary>Tries to write the current MAC value into <paramref name="destination"/> and resets the instance.</summary>
        public bool TryGetHashAndReset(Span<byte> destination, out int bytesWritten)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _engine.TryGetHashAndReset(destination, out bytesWritten);
        }

        /// <summary>Resets the instance to its initial keyed state.</summary>
        public void Reset()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _engine.Reset();
        }

        /// <summary>Releases resources used by this instance and wipes sensitive state.</summary>
        public void Dispose()
        {
            if (!_disposed)
            {
                _engine.Dispose();
                _disposed = true;
            }
        }

        /// <summary>Computes KMAC256 in one shot.</summary>
        public static byte[] HashData(byte[] key, byte[] source, int outputLength = 64, ReadOnlySpan<byte> customizationString = default)
        {
            ArgumentNullException.ThrowIfNull(key);
            ArgumentNullException.ThrowIfNull(source);
            return HashData(key.AsSpan(), source.AsSpan(), outputLength, customizationString);
        }

        /// <summary>Computes KMAC256 in one shot.</summary>
        public static byte[] HashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, int outputLength = 64, ReadOnlySpan<byte> customizationString = default)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputLength);
            byte[] result = new byte[outputLength];
            HashData(key, source, result, customizationString);
            return result;
        }

        /// <summary>Computes KMAC256 into <paramref name="destination"/>.</summary>
        public static int HashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, Span<byte> destination, ReadOnlySpan<byte> customizationString = default)
        {
            return KmacEngine.HashOneShot(key, source, destination, customizationString, rateBytes: 136, cshakePrefix: "KMAC"u8, isXof: false);
        }

        /// <summary>Computes KMAC256 over a stream.</summary>
        public static byte[] HashData(ReadOnlySpan<byte> key, Stream source, int outputLength = 64, ReadOnlySpan<byte> customizationString = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputLength);
            using var kmac = new Kmac256(key, customizationString);
            byte[] buffer = ArrayPool<byte>.Shared.Rent(8192);
            try
            {
                int read;
                while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
                {
                    kmac.AppendData(buffer.AsSpan(0, read));
                }
                return kmac.GetHashAndReset(outputLength);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(buffer);
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        /// <summary>Asynchronously computes KMAC256 over a stream.</summary>
        public static async ValueTask<byte[]> HashDataAsync(ReadOnlyMemory<byte> key, Stream source, int outputLength = 64, ReadOnlyMemory<byte> customizationString = default, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputLength);
            using var kmac = new Kmac256(key.Span, customizationString.Span);
            byte[] buffer = ArrayPool<byte>.Shared.Rent(8192);
            try
            {
                int read;
                while ((read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false)) > 0)
                {
                    kmac.AppendData(buffer.AsSpan(0, read));
                }
                return kmac.GetHashAndReset(outputLength);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(buffer);
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }
    }

    /// <summary>
    /// Computes an extendable-output Keyed-MAC (KMACXOF128) using NIST SP 800-185 cSHAKE128.
    /// </summary>
    public sealed class KmacXof128 : IDisposable
    {
        private KmacEngine _engine;
        private bool _disposed;

        /// <summary>Gets a value that indicates whether KMACXOF128 is supported in this environment.</summary>
        public static bool IsSupported => true;

        /// <summary>Initializes a new instance of <see cref="KmacXof128"/>.</summary>
        public KmacXof128(byte[] key, ReadOnlySpan<byte> customizationString = default)
            : this(key.AsSpan(), customizationString)
        {
        }

        /// <summary>Initializes a new instance of <see cref="KmacXof128"/>.</summary>
        public KmacXof128(ReadOnlySpan<byte> key, ReadOnlySpan<byte> customizationString = default)
        {
            _engine = new KmacEngine(key, customizationString, rateBytes: 168, cshakePrefix: "KMAC"u8, isXof: true);
        }

        /// <summary>Appends data to the KMACXOF128 computation.</summary>
        public void AppendData(byte[] source)
        {
            ArgumentNullException.ThrowIfNull(source);
            AppendData(source.AsSpan());
        }

        /// <summary>Appends data to the KMACXOF128 computation.</summary>
        public void AppendData(ReadOnlySpan<byte> source)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _engine.AppendData(source);
        }

        /// <summary>Gets the current MAC value without resetting the state.</summary>
        public byte[] GetCurrentHash(int outputLength = 32)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputLength);
            byte[] result = new byte[outputLength];
            _engine.GetCurrentHash(result);
            return result;
        }

        /// <summary>Writes the current MAC value into <paramref name="destination"/> without resetting the state.</summary>
        public int GetCurrentHash(Span<byte> destination)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _engine.GetCurrentHash(destination);
        }

        /// <summary>Tries to write the current MAC value into <paramref name="destination"/> without resetting the state.</summary>
        public bool TryGetCurrentHash(Span<byte> destination, out int bytesWritten)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _engine.TryGetCurrentHash(destination, out bytesWritten);
        }

        /// <summary>Gets the current MAC value and resets the instance for reuse.</summary>
        public byte[] GetHashAndReset(int outputLength = 32)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputLength);
            byte[] result = new byte[outputLength];
            _engine.GetHashAndReset(result);
            return result;
        }

        /// <summary>Writes the current MAC value into <paramref name="destination"/> and resets the instance.</summary>
        public int GetHashAndReset(Span<byte> destination)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _engine.GetHashAndReset(destination);
        }

        /// <summary>Tries to write the current MAC value into <paramref name="destination"/> and resets the instance.</summary>
        public bool TryGetHashAndReset(Span<byte> destination, out int bytesWritten)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _engine.TryGetHashAndReset(destination, out bytesWritten);
        }

        /// <summary>Resets the instance to its initial keyed state.</summary>
        public void Reset()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _engine.Reset();
        }

        /// <summary>Releases resources used by this instance and wipes sensitive state.</summary>
        public void Dispose()
        {
            if (!_disposed)
            {
                _engine.Dispose();
                _disposed = true;
            }
        }

        /// <summary>Computes KMACXOF128 in one shot.</summary>
        public static byte[] HashData(byte[] key, byte[] source, int outputLength = 32, ReadOnlySpan<byte> customizationString = default)
        {
            ArgumentNullException.ThrowIfNull(key);
            ArgumentNullException.ThrowIfNull(source);
            return HashData(key.AsSpan(), source.AsSpan(), outputLength, customizationString);
        }

        /// <summary>Computes KMACXOF128 in one shot.</summary>
        public static byte[] HashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, int outputLength = 32, ReadOnlySpan<byte> customizationString = default)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputLength);
            byte[] result = new byte[outputLength];
            HashData(key, source, result, customizationString);
            return result;
        }

        /// <summary>Computes KMACXOF128 into <paramref name="destination"/>.</summary>
        public static int HashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, Span<byte> destination, ReadOnlySpan<byte> customizationString = default)
        {
            return KmacEngine.HashOneShot(key, source, destination, customizationString, rateBytes: 168, cshakePrefix: "KMAC"u8, isXof: true);
        }

        /// <summary>Computes KMACXOF128 over a stream.</summary>
        public static byte[] HashData(ReadOnlySpan<byte> key, Stream source, int outputLength = 32, ReadOnlySpan<byte> customizationString = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputLength);
            using var kmac = new KmacXof128(key, customizationString);
            byte[] buffer = ArrayPool<byte>.Shared.Rent(8192);
            try
            {
                int read;
                while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
                {
                    kmac.AppendData(buffer.AsSpan(0, read));
                }
                return kmac.GetHashAndReset(outputLength);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(buffer);
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        /// <summary>Asynchronously computes KMACXOF128 over a stream.</summary>
        public static async ValueTask<byte[]> HashDataAsync(ReadOnlyMemory<byte> key, Stream source, int outputLength = 32, ReadOnlyMemory<byte> customizationString = default, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputLength);
            using var kmac = new KmacXof128(key.Span, customizationString.Span);
            byte[] buffer = ArrayPool<byte>.Shared.Rent(8192);
            try
            {
                int read;
                while ((read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false)) > 0)
                {
                    kmac.AppendData(buffer.AsSpan(0, read));
                }
                return kmac.GetHashAndReset(outputLength);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(buffer);
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }
    }

    /// <summary>
    /// Computes an extendable-output Keyed-MAC (KMACXOF256) using NIST SP 800-185 cSHAKE256.
    /// </summary>
    public sealed class KmacXof256 : IDisposable
    {
        private KmacEngine _engine;
        private bool _disposed;

        /// <summary>Gets a value that indicates whether KMACXOF256 is supported in this environment.</summary>
        public static bool IsSupported => true;

        /// <summary>Initializes a new instance of <see cref="KmacXof256"/>.</summary>
        public KmacXof256(byte[] key, ReadOnlySpan<byte> customizationString = default)
            : this(key.AsSpan(), customizationString)
        {
        }

        /// <summary>Initializes a new instance of <see cref="KmacXof256"/>.</summary>
        public KmacXof256(ReadOnlySpan<byte> key, ReadOnlySpan<byte> customizationString = default)
        {
            _engine = new KmacEngine(key, customizationString, rateBytes: 136, cshakePrefix: "KMAC"u8, isXof: true);
        }

        /// <summary>Appends data to the KMACXOF256 computation.</summary>
        public void AppendData(byte[] source)
        {
            ArgumentNullException.ThrowIfNull(source);
            AppendData(source.AsSpan());
        }

        /// <summary>Appends data to the KMACXOF256 computation.</summary>
        public void AppendData(ReadOnlySpan<byte> source)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _engine.AppendData(source);
        }

        /// <summary>Gets the current MAC value without resetting the state.</summary>
        public byte[] GetCurrentHash(int outputLength = 64)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputLength);
            byte[] result = new byte[outputLength];
            _engine.GetCurrentHash(result);
            return result;
        }

        /// <summary>Writes the current MAC value into <paramref name="destination"/> without resetting the state.</summary>
        public int GetCurrentHash(Span<byte> destination)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _engine.GetCurrentHash(destination);
        }

        /// <summary>Tries to write the current MAC value into <paramref name="destination"/> without resetting the state.</summary>
        public bool TryGetCurrentHash(Span<byte> destination, out int bytesWritten)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _engine.TryGetCurrentHash(destination, out bytesWritten);
        }

        /// <summary>Gets the current MAC value and resets the instance for reuse.</summary>
        public byte[] GetHashAndReset(int outputLength = 64)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputLength);
            byte[] result = new byte[outputLength];
            _engine.GetHashAndReset(result);
            return result;
        }

        /// <summary>Writes the current MAC value into <paramref name="destination"/> and resets the instance.</summary>
        public int GetHashAndReset(Span<byte> destination)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _engine.GetHashAndReset(destination);
        }

        /// <summary>Tries to write the current MAC value into <paramref name="destination"/> and resets the instance.</summary>
        public bool TryGetHashAndReset(Span<byte> destination, out int bytesWritten)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _engine.TryGetHashAndReset(destination, out bytesWritten);
        }

        /// <summary>Resets the instance to its initial keyed state.</summary>
        public void Reset()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _engine.Reset();
        }

        /// <summary>Releases resources used by this instance and wipes sensitive state.</summary>
        public void Dispose()
        {
            if (!_disposed)
            {
                _engine.Dispose();
                _disposed = true;
            }
        }

        /// <summary>Computes KMACXOF256 in one shot.</summary>
        public static byte[] HashData(byte[] key, byte[] source, int outputLength = 64, ReadOnlySpan<byte> customizationString = default)
        {
            ArgumentNullException.ThrowIfNull(key);
            ArgumentNullException.ThrowIfNull(source);
            return HashData(key.AsSpan(), source.AsSpan(), outputLength, customizationString);
        }

        /// <summary>Computes KMACXOF256 in one shot.</summary>
        public static byte[] HashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, int outputLength = 64, ReadOnlySpan<byte> customizationString = default)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputLength);
            byte[] result = new byte[outputLength];
            HashData(key, source, result, customizationString);
            return result;
        }

        /// <summary>Computes KMACXOF256 into <paramref name="destination"/>.</summary>
        public static int HashData(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, Span<byte> destination, ReadOnlySpan<byte> customizationString = default)
        {
            return KmacEngine.HashOneShot(key, source, destination, customizationString, rateBytes: 136, cshakePrefix: "KMAC"u8, isXof: true);
        }

        /// <summary>Computes KMACXOF256 over a stream.</summary>
        public static byte[] HashData(ReadOnlySpan<byte> key, Stream source, int outputLength = 64, ReadOnlySpan<byte> customizationString = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputLength);
            using var kmac = new KmacXof256(key, customizationString);
            byte[] buffer = ArrayPool<byte>.Shared.Rent(8192);
            try
            {
                int read;
                while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
                {
                    kmac.AppendData(buffer.AsSpan(0, read));
                }
                return kmac.GetHashAndReset(outputLength);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(buffer);
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        /// <summary>Asynchronously computes KMACXOF256 over a stream.</summary>
        public static async ValueTask<byte[]> HashDataAsync(ReadOnlyMemory<byte> key, Stream source, int outputLength = 64, ReadOnlyMemory<byte> customizationString = default, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputLength);
            using var kmac = new KmacXof256(key.Span, customizationString.Span);
            byte[] buffer = ArrayPool<byte>.Shared.Rent(8192);
            try
            {
                int read;
                while ((read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false)) > 0)
                {
                    kmac.AppendData(buffer.AsSpan(0, read));
                }
                return kmac.GetHashAndReset(outputLength);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(buffer);
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }
    }

    internal struct KmacEngine : IDisposable
    {
        private const int StateLaneCount = 25;
        private const int MaxRateBytes = 168;

        private static readonly ulong[] RoundConstants =
        [
            0x0000000000000001UL, 0x0000000000008082UL, 0x800000000000808AUL, 0x8000000080008000UL,
            0x000000000000808BUL, 0x0000000080000001UL, 0x8000000080008081UL, 0x8000000000008009UL,
            0x000000000000008AUL, 0x0000000000000088UL, 0x0000000080008009UL, 0x000000008000000AUL,
            0x000000008000808BUL, 0x800000000000008BUL, 0x8000000000008089UL, 0x8000000000008003UL,
            0x8000000000008002UL, 0x8000000000000080UL, 0x000000000000800AUL, 0x800000008000000AUL,
            0x8000000080008081UL, 0x8000000000008080UL, 0x0000000080000001UL, 0x8000000080008008UL
        ];

        private readonly int _rateBytes;
        private readonly bool _isXof;
        private byte[] _key;
        private byte[] _customization;
        private ulong[] _state;
        private byte[] _buffer;
        private int _bufferOffset;
        private bool _useCshake;

        public KmacEngine(ReadOnlySpan<byte> key, ReadOnlySpan<byte> customization, int rateBytes, ReadOnlySpan<byte> cshakePrefix, bool isXof)
        {
            _rateBytes = rateBytes;
            _isXof = isXof;
            _key = key.ToArray();
            _customization = customization.ToArray();
            _state = new ulong[StateLaneCount];
            _buffer = new byte[MaxRateBytes];
            _bufferOffset = 0;
            _useCshake = cshakePrefix.Length > 0 || customization.Length > 0;
            Reset();
        }

        public void Reset()
        {
            Array.Clear(_state);
            Array.Clear(_buffer);
            _bufferOffset = 0;

            if (_useCshake)
            {
                AbsorbLeftEncoded(_rateBytes);
                AbsorbEncodedString("KMAC"u8);
                AbsorbEncodedString(_customization);
                FlushPad((byte)_rateBytes, domainByte: 0x04);
                Array.Clear(_state);
                AbsorbLeftEncoded(_rateBytes);
                AbsorbEncodedString("KMAC"u8);
                AbsorbEncodedString(_customization);
                FlushPad((byte)_rateBytes, domainByte: 0x04);
                // Re-initialize cleanly for cSHAKE prefix + customization + bytepad(encode_string(K), rate)
                Array.Clear(_state);
                AbsorbBytepadCShake("KMAC"u8, _customization, _rateBytes);
            }

            AbsorbBytepadKey(_key, _rateBytes);
        }

        public void AppendData(ReadOnlySpan<byte> source)
        {
            int offset = 0;
            while (offset < source.Length)
            {
                int toCopy = Math.Min(_rateBytes - _bufferOffset, source.Length - offset);
                source.Slice(offset, toCopy).CopyTo(_buffer.AsSpan(_bufferOffset));
                _bufferOffset += toCopy;
                offset += toCopy;

                if (_bufferOffset == _rateBytes)
                {
                    XorRateBlock(_buffer.AsSpan(0, _rateBytes));
                    KeccakF1600(_state);
                    _bufferOffset = 0;
                }
            }
        }

        public int GetCurrentHash(Span<byte> destination)
        {
            if (destination.IsEmpty)
            {
                throw new ArgumentException("Destination span cannot be empty.", nameof(destination));
            }

            ulong[] stateCopy = new ulong[StateLaneCount];
            _state.CopyTo(stateCopy.AsSpan());
            byte[] bufCopy = new byte[_rateBytes];
            _buffer.AsSpan(0, _bufferOffset).CopyTo(bufCopy);

            try
            {
                return FinalizeInto(stateCopy, bufCopy, _bufferOffset, destination);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(MemoryMarshal.AsBytes(stateCopy.AsSpan()));
                CryptographicOperations.ZeroMemory(bufCopy);
            }
        }

        public bool TryGetCurrentHash(Span<byte> destination, out int bytesWritten)
        {
            if (destination.IsEmpty)
            {
                bytesWritten = 0;
                return false;
            }
            bytesWritten = GetCurrentHash(destination);
            return true;
        }

        public int GetHashAndReset(Span<byte> destination)
        {
            int written = GetCurrentHash(destination);
            Reset();
            return written;
        }

        public bool TryGetHashAndReset(Span<byte> destination, out int bytesWritten)
        {
            if (destination.IsEmpty)
            {
                bytesWritten = 0;
                return false;
            }
            bytesWritten = GetHashAndReset(destination);
            return true;
        }

        public void Dispose()
        {
            CryptographicOperations.ZeroMemory(_key);
            CryptographicOperations.ZeroMemory(_customization);
            CryptographicOperations.ZeroMemory(_buffer);
            CryptographicOperations.ZeroMemory(MemoryMarshal.AsBytes(_state.AsSpan()));
        }

        public static int HashOneShot(ReadOnlySpan<byte> key, ReadOnlySpan<byte> source, Span<byte> destination, ReadOnlySpan<byte> customization, int rateBytes, ReadOnlySpan<byte> cshakePrefix, bool isXof)
        {
            var engine = new KmacEngine(key, customization, rateBytes, cshakePrefix, isXof);
            try
            {
                engine.AppendData(source);
                return engine.GetCurrentHash(destination);
            }
            finally
            {
                engine.Dispose();
            }
        }

        private void AbsorbBytepadCShake(ReadOnlySpan<byte> functionName, ReadOnlySpan<byte> customization, int rateBytes)
        {
            Span<byte> scratch = stackalloc byte[MaxRateBytes];
            int pos = 0;
            pos += WriteLeftEncoded(scratch[pos..], rateBytes);
            pos += WriteEncodedString(scratch[pos..], functionName);
            pos += WriteEncodedString(scratch[pos..], customization);
            while (pos % rateBytes != 0)
            {
                scratch[pos++] = 0;
            }
            AbsorbAligned(scratch[..pos], rateBytes);
            CryptographicOperations.ZeroMemory(scratch);
        }

        private void AbsorbBytepadKey(ReadOnlySpan<byte> key, int rateBytes)
        {
            int encodedLen = 2 + key.Length;
            int paddedLen = ((encodedLen + rateBytes - 1) / rateBytes) * rateBytes;
            byte[] block = ArrayPool<byte>.Shared.Rent(paddedLen);
            try
            {
                Span<byte> span = block.AsSpan(0, paddedLen);
                span.Clear();
                int pos = WriteLeftEncoded(span, rateBytes);
                pos += WriteEncodedString(span[pos..], key);
                _ = pos;
                AbsorbAligned(span, rateBytes);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(block.AsSpan(0, paddedLen));
                ArrayPool<byte>.Shared.Return(block);
            }
        }

        private void AbsorbLeftEncoded(int value)
        {
            Span<byte> buf = stackalloc byte[9];
            int len = WriteLeftEncoded(buf, value);
            AppendData(buf[..len]);
        }

        private void AbsorbEncodedString(ReadOnlySpan<byte> value)
        {
            Span<byte> prefix = stackalloc byte[9];
            int len = WriteLeftEncoded(prefix, value.Length * 8);
            AppendData(prefix[..len]);
            AppendData(value);
        }

        private void FlushPad(int rateBytes, byte domainByte)
        {
            Span<byte> tail = stackalloc byte[MaxRateBytes];
            _buffer.AsSpan(0, _bufferOffset).CopyTo(tail);
            tail[_bufferOffset] = domainByte;
            tail.Slice(_bufferOffset + 1, rateBytes - _bufferOffset - 1).Clear();
            tail[rateBytes - 1] |= 0x80;
            XorRateBlock(tail[..rateBytes]);
            KeccakF1600(_state);
            _bufferOffset = 0;
            CryptographicOperations.ZeroMemory(tail);
        }

        private void AbsorbAligned(ReadOnlySpan<byte> data, int rateBytes)
        {
            for (int i = 0; i < data.Length; i += rateBytes)
            {
                XorRateBlock(data.Slice(i, rateBytes));
                KeccakF1600(_state);
            }
        }

        private int FinalizeInto(ulong[] state, ReadOnlySpan<byte> pending, int pendingLen, Span<byte> destination)
        {
            Span<byte> rightEncode = stackalloc byte[9];
            int rightLen = _isXof ? WriteRightEncoded(rightEncode, 0) : WriteRightEncoded(rightEncode, destination.Length * 8);
            byte domainByte = _useCshake ? (byte)0x04 : (byte)0x1F;

            Span<byte> block = stackalloc byte[MaxRateBytes];
            int pos = 0;
            for (int i = 0; i < pendingLen; i++)
            {
                block[pos++] = pending[i];
                if (pos == _rateBytes)
                {
                    XorRateBlockOn(state, block[.._rateBytes]);
                    KeccakF1600(state);
                    pos = 0;
                }
            }
            for (int i = 0; i < rightLen; i++)
            {
                block[pos++] = rightEncode[i];
                if (pos == _rateBytes)
                {
                    XorRateBlockOn(state, block[.._rateBytes]);
                    KeccakF1600(state);
                    pos = 0;
                }
            }

            block[pos] = domainByte;
            block.Slice(pos + 1, _rateBytes - pos - 1).Clear();
            block[_rateBytes - 1] |= 0x80;
            XorRateBlockOn(state, block[.._rateBytes]);
            KeccakF1600(state);

            int written = 0;
            while (written < destination.Length)
            {
                ReadOnlySpan<byte> stateBytes = MemoryMarshal.AsBytes(state.AsSpan());
                int toCopy = Math.Min(_rateBytes, destination.Length - written);
                stateBytes[..toCopy].CopyTo(destination.Slice(written, toCopy));
                written += toCopy;
                if (written < destination.Length)
                {
                    KeccakF1600(state);
                }
            }

            CryptographicOperations.ZeroMemory(block);
            return written;
        }

        private void XorRateBlock(ReadOnlySpan<byte> block) => XorRateBlockOn(_state, block);

        private static void XorRateBlockOn(ulong[] state, ReadOnlySpan<byte> block)
        {
            int lanes = block.Length / 8;
            ReadOnlySpan<ulong> laneSpan = MemoryMarshal.Cast<byte, ulong>(block);
            for (int i = 0; i < lanes; i++)
            {
                state[i] ^= laneSpan[i];
            }
            int remainder = block.Length % 8;
            if (remainder > 0)
            {
                ulong tail = 0;
                for (int i = 0; i < remainder; i++)
                {
                    tail |= (ulong)block[lanes * 8 + i] << (i * 8);
                }
                state[lanes] ^= tail;
            }
        }

        private static int WriteLeftEncoded(Span<byte> destination, int value)
        {
            Span<byte> tmp = stackalloc byte[8];
            int n = 0;
            ulong v = (ulong)value;
            do
            {
                tmp[n++] = (byte)(v & 0xFF);
                v >>= 8;
            } while (v > 0);

            destination[0] = (byte)n;
            for (int i = 0; i < n; i++)
            {
                destination[1 + i] = tmp[n - 1 - i];
            }
            return n + 1;
        }

        private static int WriteRightEncoded(Span<byte> destination, int value)
        {
            Span<byte> tmp = stackalloc byte[8];
            int n = 0;
            ulong v = (ulong)value;
            do
            {
                tmp[n++] = (byte)(v & 0xFF);
                v >>= 8;
            } while (v > 0);

            for (int i = 0; i < n; i++)
            {
                destination[i] = tmp[n - 1 - i];
            }
            destination[n] = (byte)n;
            return n + 1;
        }

        private static int WriteEncodedString(Span<byte> destination, ReadOnlySpan<byte> value)
        {
            int len = WriteLeftEncoded(destination, value.Length * 8);
            value.CopyTo(destination[len..]);
            return len + value.Length;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void KeccakF1600(ulong[] a)
        {
            ulong a00 = a[0], a01 = a[1], a02 = a[2], a03 = a[3], a04 = a[4];
            ulong a05 = a[5], a06 = a[6], a07 = a[7], a08 = a[8], a09 = a[9];
            ulong a10 = a[10], a11 = a[11], a12 = a[12], a13 = a[13], a14 = a[14];
            ulong a15 = a[15], a16 = a[16], a17 = a[17], a18 = a[18], a19 = a[19];
            ulong a20 = a[20], a21 = a[21], a22 = a[22], a23 = a[23], a24 = a[24];

            for (int round = 0; round < 24; round++)
            {
                ulong c0 = a00 ^ a05 ^ a10 ^ a15 ^ a20;
                ulong c1 = a01 ^ a06 ^ a11 ^ a16 ^ a21;
                ulong c2 = a02 ^ a07 ^ a12 ^ a17 ^ a22;
                ulong c3 = a03 ^ a08 ^ a13 ^ a18 ^ a23;
                ulong c4 = a04 ^ a09 ^ a14 ^ a19 ^ a24;

                ulong d0 = c4 ^ BitOperations.RotateLeft(c1, 1);
                ulong d1 = c0 ^ BitOperations.RotateLeft(c2, 1);
                ulong d2 = c1 ^ BitOperations.RotateLeft(c3, 1);
                ulong d3 = c2 ^ BitOperations.RotateLeft(c4, 1);
                ulong d4 = c3 ^ BitOperations.RotateLeft(c0, 1);

                a00 ^= d0; a05 ^= d0; a10 ^= d0; a15 ^= d0; a20 ^= d0;
                a01 ^= d1; a06 ^= d1; a11 ^= d1; a16 ^= d1; a21 ^= d1;
                a02 ^= d2; a07 ^= d2; a12 ^= d2; a17 ^= d2; a22 ^= d2;
                a03 ^= d3; a08 ^= d3; a13 ^= d3; a18 ^= d3; a23 ^= d3;
                a04 ^= d4; a09 ^= d4; a14 ^= d4; a19 ^= d4; a24 ^= d4;

                ulong b00 = a00;
                ulong b01 = BitOperations.RotateLeft(a06, 44);
                ulong b02 = BitOperations.RotateLeft(a12, 43);
                ulong b03 = BitOperations.RotateLeft(a18, 21);
                ulong b04 = BitOperations.RotateLeft(a24, 14);
                ulong b05 = BitOperations.RotateLeft(a03, 28);
                ulong b06 = BitOperations.RotateLeft(a09, 20);
                ulong b07 = BitOperations.RotateLeft(a15, 3);
                ulong b08 = BitOperations.RotateLeft(a21, 45);
                ulong b09 = BitOperations.RotateLeft(a01, 61);
                ulong b10 = BitOperations.RotateLeft(a07, 6);
                ulong b11 = BitOperations.RotateLeft(a13, 25);
                ulong b12 = BitOperations.RotateLeft(a19, 8);
                ulong b13 = BitOperations.RotateLeft(a20, 18);
                ulong b14 = BitOperations.RotateLeft(a02, 62);
                ulong b15 = BitOperations.RotateLeft(a08, 56);
                ulong b16 = BitOperations.RotateLeft(a14, 41);
                ulong b17 = BitOperations.RotateLeft(a22, 27);
                ulong b18 = BitOperations.RotateLeft(a04, 2);
                ulong b19 = BitOperations.RotateLeft(a10, 55);
                ulong b20 = BitOperations.RotateLeft(a16, 39);
                ulong b21 = BitOperations.RotateLeft(a23, 56);
                ulong b22 = BitOperations.RotateLeft(a05, 14);
                ulong b23 = BitOperations.RotateLeft(a11, 15);
                ulong b24 = BitOperations.RotateLeft(a17, 20);

                a00 = b00 ^ (~b01 & b02);
                a01 = b01 ^ (~b02 & b03);
                a02 = b02 ^ (~b03 & b04);
                a03 = b03 ^ (~b04 & b00);
                a04 = b04 ^ (~b00 & b01);

                a05 = b05 ^ (~b06 & b07);
                a06 = b06 ^ (~b07 & b08);
                a07 = b07 ^ (~b08 & b09);
                a08 = b08 ^ (~b09 & b05);
                a09 = b09 ^ (~b05 & b06);

                a10 = b10 ^ (~b11 & b12);
                a11 = b11 ^ (~b12 & b13);
                a12 = b12 ^ (~b13 & b14);
                a13 = b13 ^ (~b14 & b10);
                a14 = b14 ^ (~b10 & b11);

                a15 = b15 ^ (~b16 & b17);
                a16 = b16 ^ (~b17 & b18);
                a17 = b17 ^ (~b18 & b19);
                a18 = b18 ^ (~b19 & b15);
                a19 = b19 ^ (~b15 & b16);

                a20 = b20 ^ (~b21 & b22);
                a21 = b21 ^ (~b22 & b23);
                a22 = b22 ^ (~b23 & b24);
                a23 = b23 ^ (~b24 & b20);
                a24 = b24 ^ (~b20 & b21);

                a00 ^= RoundConstants[round];
            }

            a[0] = a00; a[1] = a01; a[2] = a02; a[3] = a03; a[4] = a04;
            a[5] = a05; a[6] = a06; a[7] = a07; a[8] = a08; a[9] = a09;
            a[10] = a10; a[11] = a11; a[12] = a12; a[13] = a13; a[14] = a14;
            a[15] = a15; a[16] = a16; a[17] = a17; a[18] = a18; a[19] = a19;
            a[20] = a20; a[21] = a21; a[22] = a22; a[23] = a23; a[24] = a24;
        }
    }
}
