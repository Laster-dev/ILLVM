#nullable enable

namespace System.Security.Cryptography
{
    public enum ECKeyXmlFormat
    {
        Rfc4050 = 0,
    }

    public enum ECDiffieHellmanKeyDerivationFunction
    {
        Hash = 0,
        Hmac = 1,
        Tls = 2,
    }

    public abstract class ECAlgorithm : AsymmetricAlgorithm
    {
        public virtual void GenerateKey(ECCurve curve)
        {
            throw new NotSupportedException();
        }

        public virtual ECParameters ExportParameters(bool includePrivateParameters)
        {
            throw new NotSupportedException();
        }

        public virtual ECParameters ExportExplicitParameters(bool includePrivateParameters)
        {
            throw new NotSupportedException();
        }

        public virtual void ImportParameters(ECParameters parameters)
        {
            throw new NotSupportedException();
        }

        public virtual byte[] ExportECPrivateKey()
        {
            throw new NotSupportedException();
        }

        public virtual bool TryExportECPrivateKey(Span<byte> destination, out int bytesWritten)
        {
            throw new NotSupportedException();
        }

        public virtual string ExportECPrivateKeyPem()
        {
            throw new NotSupportedException();
        }

        public virtual bool TryExportECPrivateKeyPem(Span<char> destination, out int charsWritten)
        {
            throw new NotSupportedException();
        }

        public virtual void ImportECPrivateKey(ReadOnlySpan<byte> source, out int bytesRead)
        {
            throw new NotSupportedException();
        }

        public override void ImportFromPem(ReadOnlySpan<char> input)
        {
            throw new NotSupportedException();
        }

        public override void ImportFromEncryptedPem(ReadOnlySpan<char> input, ReadOnlySpan<char> password)
        {
            throw new NotSupportedException();
        }

        public override void ImportFromEncryptedPem(ReadOnlySpan<char> input, ReadOnlySpan<byte> passwordBytes)
        {
            throw new NotSupportedException();
        }

        public new virtual bool TryExportPkcs8PrivateKey(Span<byte> destination, out int bytesWritten)
        {
            throw new NotSupportedException();
        }

        public new virtual bool TryExportEncryptedPkcs8PrivateKey(
            ReadOnlySpan<char> password,
            PbeParameters pbeParameters,
            Span<byte> destination,
            out int bytesWritten)
        {
            throw new NotSupportedException();
        }

        public new virtual bool TryExportEncryptedPkcs8PrivateKey(
            ReadOnlySpan<byte> passwordBytes,
            PbeParameters pbeParameters,
            Span<byte> destination,
            out int bytesWritten)
        {
            throw new NotSupportedException();
        }

        public new virtual bool TryExportSubjectPublicKeyInfo(Span<byte> destination, out int bytesWritten)
        {
            throw new NotSupportedException();
        }

        public new virtual void ImportPkcs8PrivateKey(ReadOnlySpan<byte> source, out int bytesRead)
        {
            throw new NotSupportedException();
        }

        public new virtual void ImportEncryptedPkcs8PrivateKey(
            ReadOnlySpan<char> password,
            ReadOnlySpan<byte> source,
            out int bytesRead)
        {
            throw new NotSupportedException();
        }

        public new virtual void ImportEncryptedPkcs8PrivateKey(
            ReadOnlySpan<byte> passwordBytes,
            ReadOnlySpan<byte> source,
            out int bytesRead)
        {
            throw new NotSupportedException();
        }

        public new virtual void ImportSubjectPublicKeyInfo(ReadOnlySpan<byte> source, out int bytesRead)
        {
            throw new NotSupportedException();
        }
    }
}