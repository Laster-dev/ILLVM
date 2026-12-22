using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace System.Security.Cryptography
{
    /// <summary>
    /// 指定加密流的模式（100% 对齐 System.Security.Cryptography.CryptoStreamMode）。
    /// </summary>
    public enum CryptoStreamMode
    {
        Read = 0,
        Write = 1
    }

    /// <summary>
    /// 定义加密转换的基本操作（100% 对齐 System.Security.Cryptography.ICryptoTransform）。
    /// </summary>
    public interface ICryptoTransform : IDisposable
    {
        int InputBlockSize { get; }
        int OutputBlockSize { get; }
        bool CanTransformMultipleBlocks { get; }
        bool CanReuseTransform { get; }
        int TransformBlock(byte[] inputBuffer, int inputOffset, int inputCount, byte[] outputBuffer, int outputOffset);
        byte[] TransformFinalBlock(byte[] inputBuffer, int inputOffset, int inputCount);
    }

    /// <summary>
    /// 将数据流链接到加密转换的流（100% 对齐 System.Security.Cryptography.CryptoStream，纯 C# 零 CRT 零 GC 确定性释放）。
    /// </summary>
    public class CryptoStream : Stream
    {
        private const int MaxMultiBlockChunk = 256;

        private Stream _stream;
        private ICryptoTransform _transform;
        private readonly CryptoStreamMode _transformMode;
        private readonly bool _leaveOpen;

        private byte[] _inputBuffer;
        private int _inputBufferIndex;
        private readonly int _inputBlockSize;

        private byte[] _outputBuffer;
        private int _outputBufferPos;
        private int _outputBufferCount;
        private readonly int _outputBlockSize;

        private bool _canRead;
        private bool _canWrite;
        private bool _finalBlockTransformed;
        private bool _disposed;

        public CryptoStream(Stream stream, ICryptoTransform transform, CryptoStreamMode mode)
            : this(stream, transform, mode, false)
        {
        }

        public CryptoStream(Stream stream, ICryptoTransform transform, CryptoStreamMode mode, bool leaveOpen)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            if (transform == null) throw new ArgumentNullException("transform");

            _stream = stream;
            _transform = transform;
            _transformMode = mode;
            _leaveOpen = leaveOpen;

            if (mode == CryptoStreamMode.Read)
            {
                if (!stream.CanRead) throw new ArgumentException("Stream was not readable.", "stream");
                _canRead = true;
            }
            else if (mode == CryptoStreamMode.Write)
            {
                if (!stream.CanWrite) throw new ArgumentException("Stream was not writable.", "stream");
                _canWrite = true;
            }
            else
            {
                throw new ArgumentException("Invalid CryptoStreamMode.", "mode");
            }

            _inputBlockSize = transform.InputBlockSize;
            _outputBlockSize = transform.OutputBlockSize;
            if (_inputBlockSize <= 0) throw new CryptographicException("Invalid InputBlockSize.");
            if (_outputBlockSize <= 0) throw new CryptographicException("Invalid OutputBlockSize.");

            _inputBuffer = new byte[_inputBlockSize];
            _outputBuffer = new byte[_outputBlockSize];
        }

        public override bool CanRead => _canRead;
        public override bool CanSeek => false;
        public override bool CanWrite => _canWrite;

        public override long Length => throw new NotSupportedException("CryptoStream does not support seeking.");

        public override long Position
        {
            get => throw new NotSupportedException("CryptoStream does not support seeking.");
            set => throw new NotSupportedException("CryptoStream does not support seeking.");
        }

        public bool HasFlushedFinalBlock => _finalBlockTransformed;

        public void FlushFinalBlock()
        {
            if (_disposed) throw new ObjectDisposedException("CryptoStream");
            if (_finalBlockTransformed)
                throw new NotSupportedException("FlushFinalBlock() method was called twice on a CryptoStream. It can only be called once.");

            byte[] finalBytes = _transform.TransformFinalBlock(_inputBuffer, 0, _inputBufferIndex);
            _finalBlockTransformed = true;
            _inputBufferIndex = 0;

            if (_canWrite && finalBytes != null && finalBytes.Length > 0)
            {
                _stream.Write(finalBytes, 0, finalBytes.Length);
            }

            if (_stream is CryptoStream innerCryptoStream)
            {
                if (!innerCryptoStream.HasFlushedFinalBlock)
                {
                    innerCryptoStream.FlushFinalBlock();
                }
            }
            else
            {
                _stream.Flush();
            }

            if (_inputBuffer != null) ClearBytes(_inputBuffer);
            if (_outputBuffer != null) ClearBytes(_outputBuffer);
            _outputBufferPos = 0;
            _outputBufferCount = 0;
        }

        public override void Flush()
        {
            if (_disposed) throw new ObjectDisposedException("CryptoStream");
        }

        public override long Seek(long offset, SeekOrigin origin)
            => throw new NotSupportedException("CryptoStream does not support seeking.");

        public override void SetLength(long value)
            => throw new NotSupportedException("CryptoStream does not support seeking.");

        public override int ReadByte()
        {
            byte[] buf = new byte[1];
            return Read(buf, 0, 1) == 0 ? -1 : buf[0];
        }

        public override void WriteByte(byte value)
        {
            byte[] buf = new byte[1] { value };
            Write(buf, 0, 1);
        }

        public override void CopyTo(Stream destination, int bufferSize)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            if (bufferSize <= 0) throw new ArgumentOutOfRangeException("bufferSize");
            byte[] buffer = new byte[bufferSize];
            int read;
            while ((read = Read(buffer, 0, buffer.Length)) != 0)
                destination.Write(buffer, 0, read);
        }

        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            Flush();
            return Task.CompletedTask;
        }

        public ValueTask FlushFinalBlockAsync(CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled(cancellationToken);
            FlushFinalBlock();
            return ValueTask.CompletedTask;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<int>(cancellationToken);
            return Task.FromResult(Read(buffer, offset, count));
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<int>(cancellationToken);
            byte[] tmp = new byte[buffer.Length];
            int n = Read(tmp, 0, tmp.Length);
            for (int i = 0; i < n; i++) buffer.Span[i] = tmp[i];
            return new ValueTask<int>(n);
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            Write(buffer, offset, count);
            return Task.CompletedTask;
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled(cancellationToken);
            byte[] tmp = buffer.ToArray();
            Write(tmp, 0, tmp.Length);
            return ValueTask.CompletedTask;
        }

        public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            CopyTo(destination, bufferSize);
            return Task.CompletedTask;
        }

        public override ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_disposed) throw new ObjectDisposedException("CryptoStream");
            if (!_canRead) throw new NotSupportedException("Stream does not support reading.");
            ValidateBufferArgs(buffer, offset, count);
            if (count == 0) return 0;

            int bytesToDeliver = count;
            int currentOutputIndex = offset;

            while (bytesToDeliver > 0)
            {
                if (_outputBufferCount > 0)
                {
                    int take = bytesToDeliver < _outputBufferCount ? bytesToDeliver : _outputBufferCount;
                    CopyBytes(_outputBuffer, _outputBufferPos, buffer, currentOutputIndex, take);
                    _outputBufferPos += take;
                    _outputBufferCount -= take;
                    currentOutputIndex += take;
                    bytesToDeliver -= take;
                    if (bytesToDeliver == 0) break;
                }

                if (_finalBlockTransformed) break;

                while (_inputBufferIndex < _inputBlockSize)
                {
                    int read = _stream.Read(_inputBuffer, _inputBufferIndex, _inputBlockSize - _inputBufferIndex);
                    if (read == 0)
                    {
                        byte[] finalBytes = _transform.TransformFinalBlock(_inputBuffer, 0, _inputBufferIndex);
                        _inputBufferIndex = 0;
                        _finalBlockTransformed = true;
                        if (finalBytes != null && finalBytes.Length > 0)
                        {
                            _outputBuffer = finalBytes;
                            _outputBufferPos = 0;
                            _outputBufferCount = finalBytes.Length;
                        }
                        else
                        {
                            _outputBufferPos = 0;
                            _outputBufferCount = 0;
                        }
                        break;
                    }
                    _inputBufferIndex += read;
                }

                if (!_finalBlockTransformed && _inputBufferIndex == _inputBlockSize)
                {
                    int written = _transform.TransformBlock(_inputBuffer, 0, _inputBlockSize, _outputBuffer, 0);
                    _inputBufferIndex = 0;
                    _outputBufferPos = 0;
                    _outputBufferCount = written;
                }
            }

            return count - bytesToDeliver;
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (_disposed) throw new ObjectDisposedException("CryptoStream");
            if (!_canWrite) throw new NotSupportedException("Stream does not support writing.");
            if (_finalBlockTransformed) throw new NotSupportedException("Cannot write to a CryptoStream after FlushFinalBlock has been called.");
            ValidateBufferArgs(buffer, offset, count);
            if (count == 0) return;

            int bytesToWrite = count;
            int currentInputIndex = offset;

            if (_inputBufferIndex > 0)
            {
                int space = _inputBlockSize - _inputBufferIndex;
                if (bytesToWrite < space)
                {
                    CopyBytes(buffer, currentInputIndex, _inputBuffer, _inputBufferIndex, bytesToWrite);
                    _inputBufferIndex += bytesToWrite;
                    return;
                }

                CopyBytes(buffer, currentInputIndex, _inputBuffer, _inputBufferIndex, space);
                currentInputIndex += space;
                bytesToWrite -= space;
                _inputBufferIndex = 0;

                int written = _transform.TransformBlock(_inputBuffer, 0, _inputBlockSize, _outputBuffer, 0);
                if (written > 0) _stream.Write(_outputBuffer, 0, written);
            }

            if (_transform.CanTransformMultipleBlocks && bytesToWrite >= _inputBlockSize)
            {
                while (bytesToWrite >= _inputBlockSize)
                {
                    int wholeBlocks = bytesToWrite / _inputBlockSize;
                    if (wholeBlocks > MaxMultiBlockChunk) wholeBlocks = MaxMultiBlockChunk;
                    int chunkInBytes = wholeBlocks * _inputBlockSize;
                    byte[] tempOut = new byte[wholeBlocks * _outputBlockSize];
                    int written = _transform.TransformBlock(buffer, currentInputIndex, chunkInBytes, tempOut, 0);
                    if (written > 0) _stream.Write(tempOut, 0, written);
                    ClearBytes(tempOut);
                    currentInputIndex += chunkInBytes;
                    bytesToWrite -= chunkInBytes;
                }
            }
            else
            {
                while (bytesToWrite >= _inputBlockSize)
                {
                    int written = _transform.TransformBlock(buffer, currentInputIndex, _inputBlockSize, _outputBuffer, 0);
                    if (written > 0) _stream.Write(_outputBuffer, 0, written);
                    currentInputIndex += _inputBlockSize;
                    bytesToWrite -= _inputBlockSize;
                }
            }

            if (bytesToWrite > 0)
            {
                CopyBytes(buffer, currentInputIndex, _inputBuffer, 0, bytesToWrite);
                _inputBufferIndex = bytesToWrite;
            }
        }

        public void Clear() => Close();

        public override void Dispose()
        {
            if (_disposed) return;
            try
            {
                if (_canWrite && !_finalBlockTransformed)
                {
                    FlushFinalBlock();
                }
            }
            finally
            {
                _disposed = true;
                _canRead = false;
                _canWrite = false;

                if (_inputBuffer != null)
                {
                    ClearBytes(_inputBuffer);
                    _inputBuffer = null;
                }
                if (_outputBuffer != null)
                {
                    ClearBytes(_outputBuffer);
                    _outputBuffer = null;
                }

                if (!_leaveOpen && _stream != null)
                {
                    _stream.Dispose();
                }
                _stream = null;
                _transform = null;
            }
        }

        public static ICryptoTransform CreateAesEncryptor(Aes aes)
        {
            if (aes == null) throw new ArgumentNullException("aes");
            return new AesCryptoTransform(aes.Key, aes.IV, aes.Mode, aes.Padding, true);
        }

        public static ICryptoTransform CreateAesEncryptor(byte[] key, byte[] iv, CipherMode mode = CipherMode.CBC, PaddingMode padding = PaddingMode.PKCS7)
            => new AesCryptoTransform(key, iv, mode, padding, true);

        public static ICryptoTransform CreateAesDecryptor(Aes aes)
        {
            if (aes == null) throw new ArgumentNullException("aes");
            return new AesCryptoTransform(aes.Key, aes.IV, aes.Mode, aes.Padding, false);
        }

        public static ICryptoTransform CreateAesDecryptor(byte[] key, byte[] iv, CipherMode mode = CipherMode.CBC, PaddingMode padding = PaddingMode.PKCS7)
            => new AesCryptoTransform(key, iv, mode, padding, false);

        private static void ValidateBufferArgs(byte[] buffer, int offset, int count)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (offset < 0) throw new ArgumentOutOfRangeException("offset");
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            if (buffer.Length - offset < count) throw new ArgumentException("Offset and length were out of bounds for the array.");
        }

        internal static void CopyBytes(byte[] src, int srcOffset, byte[] dst, int dstOffset, int count)
        {
            for (int i = 0; i < count; i++) dst[dstOffset + i] = src[srcOffset + i];
        }

        internal static void ClearBytes(byte[] buffer)
        {
            for (int i = 0; i < buffer.Length; i++) buffer[i] = 0;
        }
    }

    /// <summary>
    /// 基于 FIPS-197 Aes 的标准块加密转换实现（支持 CBC/ECB、PKCS7/Zeros/None 填充与多块流式转换，纯 C# 零 CRT）。
    /// </summary>
    public sealed class AesCryptoTransform : ICryptoTransform
    {
        private const int BlockSizeBytes = 16;

        private Aes _aes;
        private byte[] _iv;
        private byte[] _depadBuffer;
        private bool _hasDepadBuffer;
        private readonly CipherMode _mode;
        private readonly PaddingMode _padding;
        private readonly bool _encrypting;
        private bool _disposed;

        public AesCryptoTransform(byte[] key, byte[] iv, CipherMode mode, PaddingMode padding, bool encrypting)
        {
            if (key == null) throw new ArgumentNullException("key");
            if (key.Length != 16 && key.Length != 24 && key.Length != 32)
                throw new CryptographicException("AES key must be 128, 192, or 256 bits.");
            if (mode != CipherMode.CBC && mode != CipherMode.ECB)
                throw new CryptographicException("Unsupported AES cipher mode.");
            if (mode == CipherMode.CBC)
            {
                if (iv == null) throw new ArgumentNullException("iv");
                if (iv.Length != BlockSizeBytes)
                    throw new ArgumentException("IV must be 16 bytes.", "iv");
            }

            byte[] keyCopy = new byte[key.Length];
            CryptoStream.CopyBytes(key, 0, keyCopy, 0, key.Length);

            _aes = Aes.Create();
            _aes.KeySize = key.Length * 8;
            _aes.Key = keyCopy;
            _aes.Mode = mode;
            _aes.Padding = padding;

            if (mode == CipherMode.CBC)
            {
                _iv = new byte[BlockSizeBytes];
                CryptoStream.CopyBytes(iv, 0, _iv, 0, BlockSizeBytes);
                byte[] aesIv = new byte[BlockSizeBytes];
                CryptoStream.CopyBytes(iv, 0, aesIv, 0, BlockSizeBytes);
                _aes.IV = aesIv;
            }

            _mode = mode;
            _padding = padding;
            _encrypting = encrypting;
        }

        public int InputBlockSize => BlockSizeBytes;
        public int OutputBlockSize => BlockSizeBytes;
        public bool CanTransformMultipleBlocks => true;
        public bool CanReuseTransform => false;

        public int TransformBlock(byte[] inputBuffer, int inputOffset, int inputCount, byte[] outputBuffer, int outputOffset)
        {
            if (_disposed) throw new ObjectDisposedException("AesCryptoTransform");
            if (inputBuffer == null) throw new ArgumentNullException("inputBuffer");
            if (outputBuffer == null) throw new ArgumentNullException("outputBuffer");
            if (inputOffset < 0 || inputCount < 0 || inputBuffer.Length - inputOffset < inputCount)
                throw new ArgumentOutOfRangeException("inputCount");
            if (outputOffset < 0 || outputOffset > outputBuffer.Length)
                throw new ArgumentOutOfRangeException("outputOffset");
            if ((inputCount % BlockSizeBytes) != 0)
                throw new CryptographicException("Input count must be a multiple of 16 bytes.");
            if (inputCount == 0) return 0;

            if (_encrypting)
            {
                if (outputBuffer.Length - outputOffset < inputCount)
                    throw new ArgumentException("Output buffer is too small.", "outputBuffer");

                byte[] chunk = new byte[inputCount];
                CryptoStream.CopyBytes(inputBuffer, inputOffset, chunk, 0, inputCount);
                byte[] encrypted = _mode == CipherMode.CBC
                    ? _aes.EncryptCbc(chunk, _iv, PaddingMode.None)
                    : _aes.EncryptEcb(chunk, PaddingMode.None);

                if (_mode == CipherMode.CBC)
                {
                    CryptoStream.CopyBytes(encrypted, encrypted.Length - BlockSizeBytes, _iv, 0, BlockSizeBytes);
                }

                CryptoStream.CopyBytes(encrypted, 0, outputBuffer, outputOffset, encrypted.Length);
                CryptoStream.ClearBytes(chunk);
                return encrypted.Length;
            }
            else
            {
                if (_padding == PaddingMode.PKCS7)
                {
                    if (!_hasDepadBuffer)
                    {
                        _depadBuffer = new byte[BlockSizeBytes];
                        if (inputCount == BlockSizeBytes)
                        {
                            CryptoStream.CopyBytes(inputBuffer, inputOffset, _depadBuffer, 0, BlockSizeBytes);
                            _hasDepadBuffer = true;
                            return 0;
                        }

                        int decryptLen = inputCount - BlockSizeBytes;
                        if (outputBuffer.Length - outputOffset < decryptLen)
                            throw new ArgumentException("Output buffer is too small.", "outputBuffer");

                        byte[] chunk = new byte[decryptLen];
                        CryptoStream.CopyBytes(inputBuffer, inputOffset, chunk, 0, decryptLen);
                        byte[] decrypted = _mode == CipherMode.CBC
                            ? _aes.DecryptCbc(chunk, _iv, PaddingMode.None)
                            : _aes.DecryptEcb(chunk, PaddingMode.None);

                        if (_mode == CipherMode.CBC)
                        {
                            CryptoStream.CopyBytes(chunk, decryptLen - BlockSizeBytes, _iv, 0, BlockSizeBytes);
                        }

                        CryptoStream.CopyBytes(decrypted, 0, outputBuffer, outputOffset, decryptLen);
                        CryptoStream.CopyBytes(inputBuffer, inputOffset + decryptLen, _depadBuffer, 0, BlockSizeBytes);
                        _hasDepadBuffer = true;
                        CryptoStream.ClearBytes(chunk);
                        CryptoStream.ClearBytes(decrypted);
                        return decryptLen;
                    }
                    else
                    {
                        if (outputBuffer.Length - outputOffset < inputCount)
                            throw new ArgumentException("Output buffer is too small.", "outputBuffer");

                        byte[] chunk = new byte[inputCount];
                        CryptoStream.CopyBytes(_depadBuffer, 0, chunk, 0, BlockSizeBytes);
                        if (inputCount > BlockSizeBytes)
                        {
                            CryptoStream.CopyBytes(inputBuffer, inputOffset, chunk, BlockSizeBytes, inputCount - BlockSizeBytes);
                        }

                        byte[] decrypted = _mode == CipherMode.CBC
                            ? _aes.DecryptCbc(chunk, _iv, PaddingMode.None)
                            : _aes.DecryptEcb(chunk, PaddingMode.None);

                        if (_mode == CipherMode.CBC)
                        {
                            CryptoStream.CopyBytes(chunk, inputCount - BlockSizeBytes, _iv, 0, BlockSizeBytes);
                        }

                        CryptoStream.CopyBytes(decrypted, 0, outputBuffer, outputOffset, inputCount);
                        CryptoStream.CopyBytes(inputBuffer, inputOffset + inputCount - BlockSizeBytes, _depadBuffer, 0, BlockSizeBytes);
                        CryptoStream.ClearBytes(chunk);
                        CryptoStream.ClearBytes(decrypted);
                        return inputCount;
                    }
                }
                else
                {
                    if (outputBuffer.Length - outputOffset < inputCount)
                        throw new ArgumentException("Output buffer is too small.", "outputBuffer");

                    byte[] chunk = new byte[inputCount];
                    CryptoStream.CopyBytes(inputBuffer, inputOffset, chunk, 0, inputCount);
                    byte[] decrypted = _mode == CipherMode.CBC
                        ? _aes.DecryptCbc(chunk, _iv, PaddingMode.None)
                        : _aes.DecryptEcb(chunk, PaddingMode.None);

                    if (_mode == CipherMode.CBC)
                    {
                        CryptoStream.CopyBytes(chunk, inputCount - BlockSizeBytes, _iv, 0, BlockSizeBytes);
                    }

                    CryptoStream.CopyBytes(decrypted, 0, outputBuffer, outputOffset, inputCount);
                    CryptoStream.ClearBytes(chunk);
                    CryptoStream.ClearBytes(decrypted);
                    return inputCount;
                }
            }
        }

        public byte[] TransformFinalBlock(byte[] inputBuffer, int inputOffset, int inputCount)
        {
            if (_disposed) throw new ObjectDisposedException("AesCryptoTransform");
            if (inputBuffer == null) throw new ArgumentNullException("inputBuffer");
            if (inputOffset < 0 || inputCount < 0 || inputBuffer.Length - inputOffset < inputCount)
                throw new ArgumentOutOfRangeException("inputCount");

            if (_encrypting)
            {
                byte[] chunk = new byte[inputCount];
                if (inputCount > 0) CryptoStream.CopyBytes(inputBuffer, inputOffset, chunk, 0, inputCount);
                byte[] encrypted = _mode == CipherMode.CBC
                    ? _aes.EncryptCbc(chunk, _iv, _padding)
                    : _aes.EncryptEcb(chunk, _padding);

                if (_mode == CipherMode.CBC && encrypted.Length >= BlockSizeBytes)
                {
                    CryptoStream.CopyBytes(encrypted, encrypted.Length - BlockSizeBytes, _iv, 0, BlockSizeBytes);
                }

                CryptoStream.ClearBytes(chunk);
                return encrypted;
            }
            else
            {
                if ((inputCount % BlockSizeBytes) != 0)
                    throw new CryptographicException("Invalid AES ciphertext length.");

                int depadLen = _hasDepadBuffer ? BlockSizeBytes : 0;
                int totalLen = depadLen + inputCount;
                if (totalLen == 0) return Array.Empty<byte>();

                byte[] combined = new byte[totalLen];
                if (_hasDepadBuffer)
                {
                    CryptoStream.CopyBytes(_depadBuffer, 0, combined, 0, BlockSizeBytes);
                    CryptoStream.ClearBytes(_depadBuffer);
                    _hasDepadBuffer = false;
                }
                if (inputCount > 0)
                {
                    CryptoStream.CopyBytes(inputBuffer, inputOffset, combined, depadLen, inputCount);
                }

                byte[] decrypted = _mode == CipherMode.CBC
                    ? _aes.DecryptCbc(combined, _iv, _padding)
                    : _aes.DecryptEcb(combined, _padding);

                if (_mode == CipherMode.CBC && combined.Length >= BlockSizeBytes)
                {
                    CryptoStream.CopyBytes(combined, combined.Length - BlockSizeBytes, _iv, 0, BlockSizeBytes);
                }

                CryptoStream.ClearBytes(combined);
                return decrypted;
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_iv != null) { CryptoStream.ClearBytes(_iv); _iv = null; }
            if (_depadBuffer != null) { CryptoStream.ClearBytes(_depadBuffer); _depadBuffer = null; }
            _hasDepadBuffer = false;
            if (_aes != null)
            {
                if (_aes.Key != null) CryptoStream.ClearBytes(_aes.Key);
                if (_aes.IV != null) CryptoStream.ClearBytes(_aes.IV);
                _aes.Dispose();
                _aes = null;
            }
        }
    }
}
