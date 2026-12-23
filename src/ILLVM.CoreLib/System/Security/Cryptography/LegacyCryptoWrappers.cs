// LegacyCryptoWrappers.cs
#nullable enable

using System;

namespace System.Security.Cryptography
{
    public sealed partial class SHA1CryptoServiceProvider : SHA1
    {
        private readonly SHA1 _inner;
        private bool _disposed;

        public SHA1CryptoServiceProvider()
        {
            _inner = Create();
            HashSizeValue = _inner.HashSize;
        }

        protected override byte[] ComputeHashCore(ReadOnlySpan<byte> data)
        {
            ThrowIfDisposed();
            return _inner.ComputeHash(data.ToArray());
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    _inner.Dispose();
                }
                _disposed = true;
            }
            base.Dispose(disposing);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(SHA1CryptoServiceProvider));
            }
        }
    }

    public partial class SHA1Managed : SHA1
    {
        private readonly SHA1 _inner;
        private bool _disposed;

        public SHA1Managed()
        {
            _inner = Create();
            HashSizeValue = _inner.HashSize;
        }

        protected override byte[] ComputeHashCore(ReadOnlySpan<byte> data)
        {
            ThrowIfDisposed();
            return _inner.ComputeHash(data.ToArray());
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    _inner.Dispose();
                }
                _disposed = true;
            }
            base.Dispose(disposing);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(SHA1Managed));
            }
        }
    }

    public sealed partial class SHA256CryptoServiceProvider : SHA256
    {
        private readonly SHA256 _inner;
        private bool _disposed;

        public SHA256CryptoServiceProvider()
        {
            _inner = Create();
            HashSizeValue = _inner.HashSize;
        }

        protected override byte[] ComputeHashCore(ReadOnlySpan<byte> data)
        {
            ThrowIfDisposed();
            return _inner.ComputeHash(data.ToArray());
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    _inner.Dispose();
                }
                _disposed = true;
            }
            base.Dispose(disposing);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(SHA256CryptoServiceProvider));
            }
        }
    }

    public partial class SHA256Managed : SHA256
    {
        private readonly SHA256 _inner;
        private bool _disposed;

        public SHA256Managed()
        {
            _inner = Create();
            HashSizeValue = _inner.HashSize;
        }

        protected override byte[] ComputeHashCore(ReadOnlySpan<byte> data)
        {
            ThrowIfDisposed();
            return _inner.ComputeHash(data.ToArray());
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    _inner.Dispose();
                }
                _disposed = true;
            }
            base.Dispose(disposing);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(SHA256Managed));
            }
        }
    }

    public sealed partial class SHA384CryptoServiceProvider : SHA384
    {
        private readonly SHA384 _inner;
        private bool _disposed;

        public SHA384CryptoServiceProvider()
        {
            _inner = Create();
            HashSizeValue = _inner.HashSize;
        }

        protected override byte[] ComputeHashCore(ReadOnlySpan<byte> data)
        {
            ThrowIfDisposed();
            return _inner.ComputeHash(data.ToArray());
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    _inner.Dispose();
                }
                _disposed = true;
            }
            base.Dispose(disposing);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(SHA384CryptoServiceProvider));
            }
        }
    }

    public partial class SHA384Managed : SHA384
    {
        private readonly SHA384 _inner;
        private bool _disposed;

        public SHA384Managed()
        {
            _inner = Create();
            HashSizeValue = _inner.HashSize;
        }

        protected override byte[] ComputeHashCore(ReadOnlySpan<byte> data)
        {
            ThrowIfDisposed();
            return _inner.ComputeHash(data.ToArray());
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    _inner.Dispose();
                }
                _disposed = true;
            }
            base.Dispose(disposing);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(SHA384Managed));
            }
        }
    }

    public sealed partial class SHA512CryptoServiceProvider : SHA512
    {
        private readonly SHA512 _inner;
        private bool _disposed;

        public SHA512CryptoServiceProvider()
        {
            _inner = Create();
            HashSizeValue = _inner.HashSize;
        }

        protected override byte[] ComputeHashCore(ReadOnlySpan<byte> data)
        {
            ThrowIfDisposed();
            return _inner.ComputeHash(data.ToArray());
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    _inner.Dispose();
                }
                _disposed = true;
            }
            base.Dispose(disposing);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(SHA512CryptoServiceProvider));
            }
        }
    }

    public partial class SHA512Managed : SHA512
    {
        private readonly SHA512 _inner;
        private bool _disposed;

        public SHA512Managed()
        {
            _inner = Create();
            HashSizeValue = _inner.HashSize;
        }

        protected override byte[] ComputeHashCore(ReadOnlySpan<byte> data)
        {
            ThrowIfDisposed();
            return _inner.ComputeHash(data.ToArray());
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    _inner.Dispose();
                }
                _disposed = true;
            }
            base.Dispose(disposing);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(SHA512Managed));
            }
        }
    }

    public sealed partial class MD5CryptoServiceProvider : MD5
    {
        private readonly MD5 _inner;
        private bool _disposed;

        public MD5CryptoServiceProvider()
        {
            _inner = Create();
            HashSizeValue = _inner.HashSize;
        }

        protected override byte[] ComputeHashCore(ReadOnlySpan<byte> data)
        {
            ThrowIfDisposed();
            return _inner.ComputeHash(data.ToArray());
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    _inner.Dispose();
                }
                _disposed = true;
            }
            base.Dispose(disposing);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(MD5CryptoServiceProvider));
            }
        }
    }

    public sealed partial class RNGCryptoServiceProvider : RandomNumberGenerator
    {
        private readonly RandomNumberGenerator _inner;
        private bool _disposed;

        public RNGCryptoServiceProvider()
        {
            _inner = Create();
        }

        public RNGCryptoServiceProvider(byte[]? rgb)
        {
            _inner = Create();
            if (rgb is not null && rgb.Length > 0)
            {
                byte[] scratch = new byte[rgb.Length];
                _inner.GetBytes(scratch);
                Array.Clear(scratch, 0, scratch.Length);
            }
        }

        public override void GetBytes(byte[] data)
        {
            ThrowIfDisposed();
            ArgumentNullException.ThrowIfNull(data);
            _inner.GetBytes(data);
        }

        public override void GetNonZeroBytes(byte[] data)
        {
            ThrowIfDisposed();
            ArgumentNullException.ThrowIfNull(data);
            _inner.GetNonZeroBytes(data);
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    _inner.Dispose();
                }
                _disposed = true;
            }
            base.Dispose(disposing);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(RNGCryptoServiceProvider));
            }
        }
    }

    public abstract class Rijndael : SymmetricAlgorithm
    {
        protected Rijndael()
        {
            KeySizeValue = 256;
            BlockSizeValue = 128;
            FeedbackSizeValue = BlockSizeValue;
            LegalKeySizesValue = new[] { new KeySizes(128, 256, 64) };
            LegalBlockSizesValue = new[] { new KeySizes(128, 128, 0) };
        }

        public new static Rijndael Create() => new RijndaelManaged();

        public new static Rijndael? Create(string algName)
        {
            ArgumentNullException.ThrowIfNull(algName);
            if (algName.Equals(nameof(Rijndael), StringComparison.OrdinalIgnoreCase) ||
                algName.Equals(nameof(RijndaelManaged), StringComparison.OrdinalIgnoreCase) ||
                algName.Equals("System.Security.Cryptography.Rijndael", StringComparison.OrdinalIgnoreCase) ||
                algName.Equals("System.Security.Cryptography.RijndaelManaged", StringComparison.OrdinalIgnoreCase))
            {
                return new RijndaelManaged();
            }
            return null;
        }
    }

    public partial class RijndaelManaged : Rijndael
    {
        private readonly Aes _inner;
        private bool _disposed;

        public RijndaelManaged()
        {
            _inner = Aes.Create();
            KeySizeValue = _inner.KeySize;
            BlockSizeValue = _inner.BlockSize;
            FeedbackSizeValue = _inner.FeedbackSize;
            ModeValue = _inner.Mode;
            PaddingValue = _inner.Padding;
            LegalKeySizesValue = _inner.LegalKeySizes;
            LegalBlockSizesValue = _inner.LegalBlockSizes;
        }

        public override byte[] Key
        {
            get
            {
                ThrowIfDisposed();
                return _inner.Key;
            }
            set
            {
                ThrowIfDisposed();
                _inner.Key = value;
                KeySizeValue = _inner.KeySize;
            }
        }

        public override byte[] IV
        {
            get
            {
                ThrowIfDisposed();
                return _inner.IV;
            }
            set
            {
                ThrowIfDisposed();
                _inner.IV = value;
            }
        }

        public override int KeySize
        {
            get => _inner.KeySize;
            set
            {
                ThrowIfDisposed();
                _inner.KeySize = value;
                KeySizeValue = value;
            }
        }

        public override int BlockSize
        {
            get => _inner.BlockSize;
            set
            {
                ThrowIfDisposed();
                _inner.BlockSize = value;
                BlockSizeValue = value;
            }
        }

        public override CipherMode Mode
        {
            get => _inner.Mode;
            set
            {
                ThrowIfDisposed();
                _inner.Mode = value;
                ModeValue = value;
            }
        }

        public override PaddingMode Padding
        {
            get => _inner.Padding;
            set
            {
                ThrowIfDisposed();
                _inner.Padding = value;
                PaddingValue = value;
            }
        }

        public override ICryptoTransform CreateEncryptor(byte[] rgbKey, byte[]? rgbIV)
        {
            ThrowIfDisposed();
            return _inner.CreateEncryptor(rgbKey, rgbIV);
        }

        public override ICryptoTransform CreateDecryptor(byte[] rgbKey, byte[]? rgbIV)
        {
            ThrowIfDisposed();
            return _inner.CreateDecryptor(rgbKey, rgbIV);
        }

        public override void GenerateKey()
        {
            ThrowIfDisposed();
            _inner.GenerateKey();
            KeySizeValue = _inner.KeySize;
        }

        public override void GenerateIV()
        {
            ThrowIfDisposed();
            _inner.GenerateIV();
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    _inner.Dispose();
                }
                _disposed = true;
            }
            base.Dispose(disposing);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(RijndaelManaged));
            }
        }
    }
}
