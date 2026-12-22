// NetPrimitivesExtra.cs
#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using System.Net.NetworkInformation;
using System.Security.Authentication.ExtendedProtection;

namespace System.Net
{
    [Flags]
    public enum AuthenticationSchemes
    {
        None = 0,
        Digest = 1,
        Negotiate = 2,
        Ntlm = 4,
        IntegratedWindowsAuthentication = 6,
        Basic = 8,
        Anonymous = 32768
    }

    [Flags]
    public enum DecompressionMethods
    {
        None = 0,
        GZip = 1,
        Deflate = 2,
        Brotli = 4,
        Zstandard = 8,
        All = -1
    }

    public static class HttpVersion
    {
        public static readonly Version Unknown = new Version(0, 0);
        public static readonly Version Version10 = new Version(1, 0);
        public static readonly Version Version11 = new Version(1, 1);
        public static readonly Version Version20 = new Version(2, 0);
        public static readonly Version Version30 = new Version(3, 0);
    }

    public interface ICredentials
    {
        NetworkCredential? GetCredential(Uri uri, string authType);
    }

    public interface ICredentialsByHost
    {
        NetworkCredential? GetCredential(string host, int port, string authenticationType);
    }

    public interface IWebProxy
    {
        ICredentials? Credentials { get; set; }
        Uri? GetProxy(Uri destination);
        bool IsBypassed(Uri host);
    }

    public sealed class CookieException : FormatException
    {
        public CookieException()
        {
        }

        public CookieException(string? message)
            : base(message)
        {
        }

        public CookieException(string? message, Exception? inner)
            : base(message, inner)
        {
        }
    }

    public class NetworkCredential : ICredentials, ICredentialsByHost
    {
        public NetworkCredential()
            : this(string.Empty, string.Empty, string.Empty)
        {
        }

        public NetworkCredential(string? userName, string? password)
            : this(userName, password, string.Empty)
        {
        }

        public NetworkCredential(string? userName, string? password, string? domain)
        {
            UserName = userName ?? string.Empty;
            Password = password ?? string.Empty;
            Domain = domain ?? string.Empty;
        }

        public string UserName { get; set; }
        public string Password { get; set; }
        public string Domain { get; set; }

        public NetworkCredential? GetCredential(Uri uri, string authType) => this;

        public NetworkCredential? GetCredential(string host, int port, string authenticationType) => this;
    }

    public class CredentialCache : ICredentials, ICredentialsByHost, IEnumerable
    {
        private readonly Dictionary<(string Host, int Port, string AuthType), NetworkCredential> _entries =
            new Dictionary<(string Host, int Port, string AuthType), NetworkCredential>();

        public CredentialCache()
        {
        }

        public static ICredentials DefaultCredentials => new NetworkCredential();

        public static NetworkCredential DefaultNetworkCredentials => new NetworkCredential();

        public void Add(Uri uri, string authType, NetworkCredential cred)
        {
            if (uri is null)
            {
                throw new ArgumentNullException(nameof(uri));
            }

            if (authType is null)
            {
                throw new ArgumentNullException(nameof(authType));
            }

            if (cred is null)
            {
                throw new ArgumentNullException(nameof(cred));
            }

            int port = uri.Port > 0 ? uri.Port : (string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase) ? 443 : 80);
            string host = uri.Host;
            _entries[(NormalizeKey(host), port, NormalizeKey(authType))] = cred;
        }

        public void Add(string host, int port, string authenticationType, NetworkCredential cred)
        {
            if (host is null)
            {
                throw new ArgumentNullException(nameof(host));
            }

            if (authenticationType is null)
            {
                throw new ArgumentNullException(nameof(authenticationType));
            }

            if (cred is null)
            {
                throw new ArgumentNullException(nameof(cred));
            }

            _entries[(NormalizeKey(host), port, NormalizeKey(authenticationType))] = cred;
        }

        public void Remove(Uri uri, string authType)
        {
            if (uri is null || authType is null)
            {
                return;
            }

            int port = uri.Port > 0 ? uri.Port : (string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase) ? 443 : 80);
            _entries.Remove((NormalizeKey(uri.Host), port, NormalizeKey(authType)));
        }

        public void Remove(string host, int port, string authenticationType)
        {
            if (host is null || authenticationType is null)
            {
                return;
            }

            _entries.Remove((NormalizeKey(host), port, NormalizeKey(authenticationType)));
        }

        public NetworkCredential? GetCredential(Uri uri, string authType)
        {
            if (uri is null || authType is null)
            {
                return null;
            }

            int port = uri.Port > 0 ? uri.Port : (string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase) ? 443 : 80);
            return _entries.TryGetValue((NormalizeKey(uri.Host), port, NormalizeKey(authType)), out NetworkCredential? cred)
                ? cred
                : null;
        }

        public NetworkCredential? GetCredential(string host, int port, string authenticationType)
        {
            if (host is null || authenticationType is null)
            {
                return null;
            }

            return _entries.TryGetValue((NormalizeKey(host), port, NormalizeKey(authenticationType)), out NetworkCredential? cred)
                ? cred
                : null;
        }

        public IEnumerator GetEnumerator() => ((IEnumerable)_entries.Values).GetEnumerator();

        private static string NormalizeKey(string value) => value.ToLowerInvariant();
    }

    public abstract class TransportContext
    {
        public virtual ChannelBinding? GetChannelBinding(ChannelBindingKind kind) => null;
    }

    namespace Cache
    {
        public enum RequestCacheLevel
        {
            Default = 0,
            BypassCache = 1,
            CacheOnly = 2,
            CacheIfAvailable = 3,
            Revalidate = 4,
            Reload = 5,
            NoCacheNoStore = 6
        }

        public class RequestCachePolicy
        {
            public RequestCachePolicy()
                : this(RequestCacheLevel.Default)
            {
            }

            public RequestCachePolicy(RequestCacheLevel level)
            {
                Level = level;
            }

            public RequestCacheLevel Level { get; }

            public override string ToString() => "Level:" + Level;
        }
    }

    namespace Security
    {
        public enum AuthenticationLevel
        {
            None = 0,
            MutualAuthRequested = 1,
            MutualAuthRequired = 2
        }
    }

    namespace NetworkInformation
    {
        public class IPAddressCollection : ICollection<IPAddress>, IEnumerable<IPAddress>, IEnumerable
        {
            private readonly List<IPAddress> _addresses = new List<IPAddress>();

            public int Count => _addresses.Count;

            public bool IsReadOnly => false;

            public IPAddress this[int index] => _addresses[index];

            public void Add(IPAddress item)
            {
                if (item is null)
                {
                    throw new ArgumentNullException(nameof(item));
                }

                _addresses.Add(item);
            }

            public void Clear() => _addresses.Clear();

            public bool Contains(IPAddress item) => _addresses.Contains(item);

            public void CopyTo(IPAddress[] array, int arrayIndex) => _addresses.CopyTo(array, arrayIndex);

            public IEnumerator<IPAddress> GetEnumerator() => _addresses.GetEnumerator();

            public bool Remove(IPAddress item) => _addresses.Remove(item);

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }
    }
}
