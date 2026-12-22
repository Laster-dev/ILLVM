// SslCertificateTrust.cs
#nullable enable

using System.Security.Cryptography.X509Certificates;

namespace System.Net.Security
{
    /// <summary>
    /// Specifies the certificates or store used to validate remote TLS certificates.
    /// </summary>
    public sealed class SslCertificateTrust
    {
        private SslCertificateTrust(
            X509Certificate2Collection? trustList,
            X509Store? store,
            bool sendTrustInHandshake)
        {
            TrustedCertificates = trustList;
            Store = store;
            SendTrustInHandshake = sendTrustInHandshake;
        }

        public X509Certificate2Collection? TrustedCertificates { get; }

        public X509Store? Store { get; }

        public bool SendTrustInHandshake { get; }

        public static SslCertificateTrust CreateForX509Collection(
            X509Certificate2Collection trustList,
            bool sendTrustInHandshake = false)
        {
            if (trustList is null) throw new ArgumentNullException(nameof(trustList));
            return new SslCertificateTrust(trustList, null, sendTrustInHandshake);
        }

        public static SslCertificateTrust CreateForX509Store(
            X509Store store,
            bool sendTrustInHandshake = false)
        {
            if (store is null) throw new ArgumentNullException(nameof(store));
            return new SslCertificateTrust(null, store, sendTrustInHandshake);
        }
    }
}
