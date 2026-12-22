using System.Security.Authentication;

namespace System.Net.Security
{
    public readonly struct SslClientHelloInfo
    {
        public SslClientHelloInfo(string serverName, SslProtocols sslProtocols)
        {
            ServerName = serverName ?? string.Empty;
            SslProtocols = sslProtocols;
        }

        public string ServerName { get; }
        public SslProtocols SslProtocols { get; }
    }
}
