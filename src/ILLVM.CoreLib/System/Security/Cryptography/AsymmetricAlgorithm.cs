using System.Text;

namespace System.Security.Cryptography
{
    public abstract class AsymmetricAlgorithm : IDisposable
    {
        protected int KeySizeValue;
        protected KeySizes[] LegalKeySizesValue;

        protected AsymmetricAlgorithm() { }

        public virtual int KeySize
        {
            get => KeySizeValue;
            set
            {
                if (LegalKeySizesValue != null)
                {
                    bool valid = false;
                    for (int i = 0; i < LegalKeySizesValue.Length; i++)
                    {
                        KeySizes ks = LegalKeySizesValue[i];
                        if (ks.SkipSize == 0)
                        {
                            if (ks.MinSize == value) { valid = true; break; }
                        }
                        else if (value >= ks.MinSize && value <= ks.MaxSize && (value - ks.MinSize) % ks.SkipSize == 0)
                        {
                            valid = true;
                            break;
                        }
                    }
                    if (!valid)
                        throw new CryptographicException("Specified key size is not valid for this algorithm.");
                }
                KeySizeValue = value;
            }
        }

        public virtual KeySizes[] LegalKeySizes => (KeySizes[])LegalKeySizesValue?.Clone();
        public virtual string KeyExchangeAlgorithm => null;
        public virtual string SignatureAlgorithm => null;

        public static AsymmetricAlgorithm Create() => RSA.Create();

        public static AsymmetricAlgorithm Create(string algName)
        {
            if (algName == null) throw new ArgumentNullException("algName");
            switch (algName)
            {
                case "RSA":
                case "System.Security.Cryptography.RSA":
                    return RSA.Create();
                case "ECDsa":
                case "System.Security.Cryptography.ECDsa":
                    return ECDsa.Create();
                case "ECDiffieHellman":
                case "System.Security.Cryptography.ECDiffieHellman":
                    return ECDiffieHellman.Create();
                default:
                    return null;
            }
        }

        public void Clear() => Dispose();

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing) { }

        public virtual void FromXmlString(string xmlString) => throw new NotSupportedException();
        public virtual string ToXmlString(bool includePrivateParameters) => throw new NotSupportedException();

        public virtual byte[] ExportPkcs8PrivateKey() => throw new NotSupportedException();
        public virtual bool TryExportPkcs8PrivateKey(Span<byte> destination, out int bytesWritten) => throw new NotSupportedException();
        public virtual byte[] ExportSubjectPublicKeyInfo() => throw new NotSupportedException();
        public virtual bool TryExportSubjectPublicKeyInfo(Span<byte> destination, out int bytesWritten) => throw new NotSupportedException();

        public virtual byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters)
            => throw new NotSupportedException();
        public virtual byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters)
            => throw new NotSupportedException();
        public virtual bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten)
            => throw new NotSupportedException();
        public virtual bool TryExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeParameters pbeParameters, Span<byte> destination, out int bytesWritten)
            => throw new NotSupportedException();

        public virtual string ExportPkcs8PrivateKeyPem()
            => PemEncoding.WriteString("PRIVATE KEY", ExportPkcs8PrivateKey());

        public virtual bool TryExportPkcs8PrivateKeyPem(Span<char> destination, out int charsWritten)
            => PemEncoding.TryWrite("PRIVATE KEY", ExportPkcs8PrivateKey(), destination, out charsWritten);

        public virtual string ExportSubjectPublicKeyInfoPem()
            => PemEncoding.WriteString("PUBLIC KEY", ExportSubjectPublicKeyInfo());

        public virtual bool TryExportSubjectPublicKeyInfoPem(Span<char> destination, out int charsWritten)
            => PemEncoding.TryWrite("PUBLIC KEY", ExportSubjectPublicKeyInfo(), destination, out charsWritten);

        public virtual string ExportEncryptedPkcs8PrivateKeyPem(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters)
            => PemEncoding.WriteString("ENCRYPTED PRIVATE KEY", ExportEncryptedPkcs8PrivateKey(passwordBytes, pbeParameters));

        public virtual string ExportEncryptedPkcs8PrivateKeyPem(ReadOnlySpan<char> password, PbeParameters pbeParameters)
            => PemEncoding.WriteString("ENCRYPTED PRIVATE KEY", ExportEncryptedPkcs8PrivateKey(password, pbeParameters));

        public virtual bool TryExportEncryptedPkcs8PrivateKeyPem(ReadOnlySpan<byte> passwordBytes, PbeParameters pbeParameters, Span<char> destination, out int charsWritten)
            => PemEncoding.TryWrite("ENCRYPTED PRIVATE KEY", ExportEncryptedPkcs8PrivateKey(passwordBytes, pbeParameters), destination, out charsWritten);

        public virtual bool TryExportEncryptedPkcs8PrivateKeyPem(ReadOnlySpan<char> password, PbeParameters pbeParameters, Span<char> destination, out int charsWritten)
            => PemEncoding.TryWrite("ENCRYPTED PRIVATE KEY", ExportEncryptedPkcs8PrivateKey(password, pbeParameters), destination, out charsWritten);

        public virtual void ImportPkcs8PrivateKey(ReadOnlySpan<byte> source, out int bytesRead) => throw new NotSupportedException();
        public virtual void ImportSubjectPublicKeyInfo(ReadOnlySpan<byte> source, out int bytesRead) => throw new NotSupportedException();
        public virtual void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> passwordBytes, ReadOnlySpan<byte> source, out int bytesRead) => throw new NotSupportedException();
        public virtual void ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source, out int bytesRead) => throw new NotSupportedException();

        public virtual void ImportFromPem(ReadOnlySpan<char> input)
        {
            PemFields fields = PemEncoding.Find(input);
            ReadOnlySpan<char> label = input[fields.Label];
            byte[] der = Convert.FromBase64String(new string(input[fields.Base64Data]));
            if (label.SequenceEqual("PUBLIC KEY".AsSpan()))
            {
                ImportSubjectPublicKeyInfo(der, out _);
                return;
            }
            if (label.SequenceEqual("PRIVATE KEY".AsSpan()))
            {
                ImportPkcs8PrivateKey(der, out _);
                return;
            }
            throw new ArgumentException("Unsupported PEM label.", "input");
        }

        public virtual void ImportFromEncryptedPem(ReadOnlySpan<char> input, ReadOnlySpan<char> password)
        {
            PemFields fields = PemEncoding.Find(input);
            ReadOnlySpan<char> label = input[fields.Label];
            if (!label.SequenceEqual("ENCRYPTED PRIVATE KEY".AsSpan()))
                throw new ArgumentException("Unsupported PEM label.", "input");
            byte[] der = Convert.FromBase64String(new string(input[fields.Base64Data]));
            ImportEncryptedPkcs8PrivateKey(password, der, out _);
        }

        public virtual void ImportFromEncryptedPem(ReadOnlySpan<char> input, ReadOnlySpan<byte> passwordBytes)
        {
            PemFields fields = PemEncoding.Find(input);
            ReadOnlySpan<char> label = input[fields.Label];
            if (!label.SequenceEqual("ENCRYPTED PRIVATE KEY".AsSpan()))
                throw new ArgumentException("Unsupported PEM label.", "input");
            byte[] der = Convert.FromBase64String(new string(input[fields.Base64Data]));
            ImportEncryptedPkcs8PrivateKey(passwordBytes, der, out _);
        }
    }
}
