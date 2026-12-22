using System.Collections.Generic;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;

namespace System.Net.Security
{
    public delegate X509Certificate2 LocalCertificateSelectionCallback(
        object sender,
        string targetHost,
        X509Certificate2[] localCertificates,
        X509Certificate2 remoteCertificate,
        string[] acceptableIssuers);

    public delegate X509Certificate2 ServerCertificateSelectionCallback(
        object sender,
        string hostName);

    public delegate ValueTask<SslServerAuthenticationOptions> ServerOptionsSelectionCallback(
        SslStream stream,
        SslClientHelloInfo clientHelloInfo,
        object state,
        CancellationToken cancellationToken);

    public class SslClientAuthenticationOptions
    {
        public bool AllowRenegotiation { get; set; } = true;
        public bool AllowRsaPkcs1Padding { get; set; } = true;
        public bool AllowRsaPssPadding { get; set; } = true;
        public bool AllowTlsResume { get; set; } = true;
        public List<SslApplicationProtocol> ApplicationProtocols { get; set; }
        public CipherSuitesPolicy CipherSuitesPolicy { get; set; }
        public SslStreamCertificateContext ClientCertificateContext { get; set; }
        public SslProtocols EnabledSslProtocols { get; set; } = SslProtocols.None;
        public EncryptionPolicy EncryptionPolicy { get; set; } = EncryptionPolicy.RequireEncryption;
        public LocalCertificateSelectionCallback LocalCertificateSelectionCallback { get; set; }
        public RemoteCertificateValidationCallback RemoteCertificateValidationCallback { get; set; }
        public string TargetHost { get; set; }
    }

    public class SslServerAuthenticationOptions
    {
        public bool AllowRenegotiation { get; set; } = true;
        public bool AllowRsaPkcs1Padding { get; set; } = true;
        public bool AllowRsaPssPadding { get; set; } = true;
        public bool AllowTlsResume { get; set; } = true;
        public List<SslApplicationProtocol> ApplicationProtocols { get; set; }
        public CipherSuitesPolicy CipherSuitesPolicy { get; set; }
        public bool ClientCertificateRequired { get; set; }
        public SslProtocols EnabledSslProtocols { get; set; } = SslProtocols.None;
        public EncryptionPolicy EncryptionPolicy { get; set; } = EncryptionPolicy.RequireEncryption;
        public RemoteCertificateValidationCallback RemoteCertificateValidationCallback { get; set; }
        public X509Certificate2 ServerCertificate { get; set; }
        public SslStreamCertificateContext ServerCertificateContext { get; set; }
        public ServerCertificateSelectionCallback ServerCertificateSelectionCallback { get; set; }
    }
}
