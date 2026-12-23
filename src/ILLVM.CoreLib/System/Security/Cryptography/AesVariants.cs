// AesVariants.cs
#nullable enable

using System;

namespace System.Security.Cryptography
{
    public sealed partial class AesManaged : Aes
    {
        private readonly Aes _inner;

        public AesManaged()
        {
            _inner = Create() ?? throw new CryptographicException("Failed to create Aes implementation.");
        }

        public override int KeySize
        {
            get => _inner.KeySize;
            set => _inner.KeySize = value;
        }

        public override int BlockSize
        {
            get => _inner.BlockSize;
            set => _inner.BlockSize = value;
        }

        public override CipherMode Mode
        {
            get => _inner.Mode;
            set => _inner.Mode = value;
        }

        public override PaddingMode Padding
        {
            get => _inner.Padding;
            set => _inner.Padding = value;
        }

        public override byte[] Key
        {
            get => _inner.Key;
            set => _inner.Key = value;
        }

        public override byte[] IV
        {
            get => _inner.IV;
            set => _inner.IV = value;
        }

        public override void GenerateKey() => _inner.GenerateKey();

        public override void GenerateIV() => _inner.GenerateIV();

        public override ICryptoTransform CreateEncryptor(byte[] rgbKey, byte[]? rgbIV) =>
            _inner.CreateEncryptor(rgbKey, rgbIV);

        public override ICryptoTransform CreateDecryptor(byte[] rgbKey, byte[]? rgbIV) =>
            _inner.CreateDecryptor(rgbKey, rgbIV);

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    public sealed partial class AesCryptoServiceProvider : Aes
    {
        private readonly Aes _inner;

        public AesCryptoServiceProvider()
        {
            _inner = Create() ?? throw new CryptographicException("Failed to create Aes implementation.");
        }

        public override int KeySize
        {
            get => _inner.KeySize;
            set => _inner.KeySize = value;
        }

        public override int BlockSize
        {
            get => _inner.BlockSize;
            set => _inner.BlockSize = value;
        }

        public override CipherMode Mode
        {
            get => _inner.Mode;
            set => _inner.Mode = value;
        }

        public override PaddingMode Padding
        {
            get => _inner.Padding;
            set => _inner.Padding = value;
        }

        public override byte[] Key
        {
            get => _inner.Key;
            set => _inner.Key = value;
        }

        public override byte[] IV
        {
            get => _inner.IV;
            set => _inner.IV = value;
        }

        public override void GenerateKey() => _inner.GenerateKey();

        public override void GenerateIV() => _inner.GenerateIV();

        public override ICryptoTransform CreateEncryptor(byte[] rgbKey, byte[]? rgbIV) =>
            _inner.CreateEncryptor(rgbKey, rgbIV);

        public override ICryptoTransform CreateDecryptor(byte[] rgbKey, byte[]? rgbIV) =>
            _inner.CreateDecryptor(rgbKey, rgbIV);

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    public sealed partial class AesCng : Aes
    {
        private readonly Aes _inner;

        public AesCng()
        {
            _inner = Create() ?? throw new CryptographicException("Failed to create Aes implementation.");
        }

        public override int KeySize
        {
            get => _inner.KeySize;
            set => _inner.KeySize = value;
        }

        public override int BlockSize
        {
            get => _inner.BlockSize;
            set => _inner.BlockSize = value;
        }

        public override CipherMode Mode
        {
            get => _inner.Mode;
            set => _inner.Mode = value;
        }

        public override PaddingMode Padding
        {
            get => _inner.Padding;
            set => _inner.Padding = value;
        }

        public override byte[] Key
        {
            get => _inner.Key;
            set => _inner.Key = value;
        }

        public override byte[] IV
        {
            get => _inner.IV;
            set => _inner.IV = value;
        }

        public override void GenerateKey() => _inner.GenerateKey();

        public override void GenerateIV() => _inner.GenerateIV();

        public override ICryptoTransform CreateEncryptor(byte[] rgbKey, byte[]? rgbIV) =>
            _inner.CreateEncryptor(rgbKey, rgbIV);

        public override ICryptoTransform CreateDecryptor(byte[] rgbKey, byte[]? rgbIV) =>
            _inner.CreateDecryptor(rgbKey, rgbIV);

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
