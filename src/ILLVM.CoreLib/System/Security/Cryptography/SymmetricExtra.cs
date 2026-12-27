// System/Security/Cryptography/SymmetricExtra.cs
#nullable enable

using System;

namespace System.Security.Cryptography
{
    public sealed partial class AesCcm
    {
    }

    public sealed partial class AesCng
    {
        public override KeySizes[] LegalKeySizes => base.LegalKeySizes;

        public override KeySizes[] LegalBlockSizes => base.LegalBlockSizes;

        public override ICryptoTransform CreateDecryptor() => base.CreateDecryptor();

        public override ICryptoTransform CreateEncryptor() => base.CreateEncryptor();
    }

    public sealed partial class AesCryptoServiceProvider
    {
        public override ICryptoTransform CreateDecryptor() => base.CreateDecryptor();

        public override ICryptoTransform CreateEncryptor() => base.CreateEncryptor();
    }

    public sealed partial class AesManaged
    {
        public override ICryptoTransform CreateDecryptor() => base.CreateDecryptor();

        public override ICryptoTransform CreateEncryptor() => base.CreateEncryptor();
    }

    public sealed partial class ChaCha20Poly1305
    {
        public static KeySizes NonceByteSizes => new KeySizes(12, 12, 1);

        public static KeySizes TagByteSizes => new KeySizes(16, 16, 1);
    }

    public abstract partial class DES
    {
        public new static DES? Create(string algName)
        {
            ArgumentNullException.ThrowIfNull(algName);
            if (algName.Equals(nameof(DES), StringComparison.OrdinalIgnoreCase) ||
                algName.Equals(nameof(DESCryptoServiceProvider), StringComparison.OrdinalIgnoreCase) ||
                algName.Equals("System.Security.Cryptography.DES", StringComparison.OrdinalIgnoreCase) ||
                algName.Equals("System.Security.Cryptography.DESCryptoServiceProvider", StringComparison.OrdinalIgnoreCase))
            {
                return new DESCryptoServiceProvider();
            }
            return null;
        }
    }

    public sealed partial class DESCryptoServiceProvider
    {
        public new static DES Create() => new DESCryptoServiceProvider();

        public new static DES? Create(string algName) => DES.Create(algName);
    }

    public sealed partial class TripleDESCryptoServiceProvider
    {
        public override KeySizes[] LegalKeySizes => base.LegalKeySizes;

        public override KeySizes[] LegalBlockSizes => base.LegalBlockSizes;

        public override ICryptoTransform CreateDecryptor() => base.CreateDecryptor();

        public override ICryptoTransform CreateEncryptor() => base.CreateEncryptor();

        public override int KeySize
        {
            get => base.KeySize;
            set => base.KeySize = value;
        }

        public override int BlockSize
        {
            get => base.BlockSize;
            set => base.BlockSize = value;
        }

        public override CipherMode Mode
        {
            get => base.Mode;
            set => base.Mode = value;
        }

        public override PaddingMode Padding
        {
            get => base.Padding;
            set => base.Padding = value;
        }

        public override int FeedbackSize
        {
            get => base.FeedbackSize;
            set => base.FeedbackSize = value;
        }
    }
}