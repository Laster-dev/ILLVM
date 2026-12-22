using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Security.Cryptography.X509Certificates;

namespace System.Net.Security
{
    public class SslStreamCertificateContext
    {
        private SslStreamCertificateContext(X509Certificate2 target, ReadOnlyCollection<X509Certificate2> intermediates)
        {
            TargetCertificate = target;
            IntermediateCertificates = intermediates;
        }

        public X509Certificate2 TargetCertificate { get; }

        public ReadOnlyCollection<X509Certificate2> IntermediateCertificates { get; }

        public SslCertificateTrust Trust { get; private set; }

        public static SslStreamCertificateContext Create(
            X509Certificate2 target,
            X509Certificate2[] additionalCertificates = null,
            bool offline = false)
        {
            _ = offline;
            if (target == null) throw new ArgumentNullException(nameof(target));
            var list = new List<X509Certificate2>();
            if (additionalCertificates != null)
            {
                for (int i = 0; i < additionalCertificates.Length; i++)
                {
                    if (additionalCertificates[i] != null)
                    {
                        list.Add(additionalCertificates[i]);
                    }
                }
            }
            return new SslStreamCertificateContext(target, new ReadOnlyCollection<X509Certificate2>(list));
        }

        public static SslStreamCertificateContext Create(
            X509Certificate2 target,
            X509Certificate2Collection additionalCertificates,
            bool offline = false)
            => Create(target, additionalCertificates, offline, trust: null);

        public static SslStreamCertificateContext Create(
            X509Certificate2 target,
            X509Certificate2Collection additionalCertificates,
            bool offline,
            SslCertificateTrust trust)
        {
            _ = offline;
            if (target == null) throw new ArgumentNullException(nameof(target));
            var list = new List<X509Certificate2>();
            if (additionalCertificates != null)
            {
                for (int i = 0; i < additionalCertificates.Count; i++)
                {
                    if (additionalCertificates[i] != null)
                    {
                        list.Add(additionalCertificates[i]);
                    }
                }
            }
            var context = new SslStreamCertificateContext(target, new ReadOnlyCollection<X509Certificate2>(list));
            context.Trust = trust;
            return context;
        }
    }
}
