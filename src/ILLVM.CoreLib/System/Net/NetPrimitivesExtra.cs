// NetPrimitivesExtra.cs
#nullable enable
#pragma warning disable CS8600, CS8602, CS8604, CS8625

using System;
using System.Runtime.InteropServices;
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

    /// <summary>
    /// Standard System.Net.WebProxy implementation.
    /// </summary>
    public class WebProxy : IWebProxy
    {
        private string[] _bypassList;

        public WebProxy()
            : this((Uri?)null, false, null, null)
        {
        }

        public WebProxy(string Address)
            : this(ParseAddress(Address), false, null, null)
        {
        }

        public WebProxy(string Address, bool BypassProxyOnLocal)
            : this(ParseAddress(Address), BypassProxyOnLocal, null, null)
        {
        }

        public WebProxy(string Address, bool BypassProxyOnLocal, string[] BypassList)
            : this(ParseAddress(Address), BypassProxyOnLocal, BypassList, null)
        {
        }

        public WebProxy(string Address, bool BypassProxyOnLocal, string[] BypassList, ICredentials Credentials)
            : this(ParseAddress(Address), BypassProxyOnLocal, BypassList, Credentials)
        {
        }

        public WebProxy(Uri Address)
            : this(Address, false, null, null)
        {
        }

        public WebProxy(Uri Address, bool BypassProxyOnLocal)
            : this(Address, BypassProxyOnLocal, null, null)
        {
        }

        public WebProxy(Uri Address, bool BypassProxyOnLocal, string[] BypassList)
            : this(Address, BypassProxyOnLocal, BypassList, null)
        {
        }

        public WebProxy(Uri Address, bool BypassProxyOnLocal, string[] BypassList, ICredentials Credentials)
        {
            this.Address = Address;
            this.BypassProxyOnLocal = BypassProxyOnLocal;
            _bypassList = BypassList ?? Array.Empty<string>();
            this.Credentials = Credentials;
        }

        public Uri? Address { get; set; }
        public bool BypassProxyOnLocal { get; set; }
        public string[] BypassList
        {
            get => _bypassList;
            set => _bypassList = value ?? Array.Empty<string>();
        }
        public ICredentials? Credentials { get; set; }

        public Uri? GetProxy(Uri destination)
        {
            if (destination is null) throw new ArgumentNullException(nameof(destination));
            if (IsBypassed(destination)) return destination;
            return Address;
        }

        public bool IsBypassed(Uri host)
        {
            if (host is null) throw new ArgumentNullException(nameof(host));
            if (Address is null) return true;
            if (BypassProxyOnLocal && (host.IsLoopback || string.Equals(host.Host, "localhost", StringComparison.OrdinalIgnoreCase)))
                return true;
            for (int i = 0; i < _bypassList.Length; i++)
            {
                string pattern = _bypassList[i];
                if (!string.IsNullOrEmpty(pattern) && WildcardMatch(host.Host, pattern))
                    return true;
            }
            return false;
        }

        private static Uri? ParseAddress(string? address)
        {
            if (string.IsNullOrEmpty(address)) return null;
            if (!address.Contains("://")) address = "http://" + address;
            return Uri.TryCreate(address, UriKind.Absolute, out Uri? result) ? result : null;
        }

        internal static bool WildcardMatch(string value, string pattern)
        {
            int vi = 0, pi = 0, star = -1, match = 0;
            while (vi < value.Length)
            {
                if (pi < pattern.Length && (pattern[pi] == '?' || char.ToLowerInvariant(pattern[pi]) == char.ToLowerInvariant(value[vi])))
                {
                    pi++;
                    vi++;
                }
                else if (pi < pattern.Length && pattern[pi] == '*')
                {
                    star = pi++;
                    match = vi;
                }
                else if (star >= 0)
                {
                    pi = star + 1;
                    vi = ++match;
                }
                else
                {
                    return false;
                }
            }
            while (pi < pattern.Length && pattern[pi] == '*') pi++;
            return pi == pattern.Length;
        }
    }

    /// <summary>
    /// Default HTTP proxy backed by the Windows WinHTTP/IE proxy configuration
    /// (WinHttpGetIEProxyConfigForCurrentUser), with http_proxy / https_proxy /
    /// no_proxy environment variables as a fallback.
    /// </summary>
    internal sealed class EnvironmentWebProxy : IWebProxy
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct WinHttpIeProxyConfig
        {
            [MarshalAs(UnmanagedType.Bool)]
            public bool AutoDetect;
            public IntPtr AutoConfigUrl;
            public IntPtr Proxy;
            public IntPtr ProxyBypass;
        }

        [DllImport("winhttp.dll", SetLastError = true)]
        private static extern bool WinHttpGetIEProxyConfigForCurrentUser(ref WinHttpIeProxyConfig config);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GlobalFree(IntPtr hMem);

        private sealed class SystemProxySnapshot
        {
            public string? HttpProxy;
            public string? HttpsProxy;
            public string? Bypass;
        }

        public ICredentials? Credentials { get; set; }

        public Uri? GetProxy(Uri destination)
        {
            if (destination is null) throw new ArgumentNullException(nameof(destination));
            if (IsBypassed(destination)) return destination;
            Uri? proxy = ResolveProxy(destination);
            return proxy ?? destination;
        }

        public bool IsBypassed(Uri host)
        {
            if (host is null) throw new ArgumentNullException(nameof(host));
            if (ResolveProxy(host) is null) return true;
            string? noProxy = Environment.GetEnvironmentVariable("no_proxy");
            if (string.IsNullOrEmpty(noProxy)) noProxy = Environment.GetEnvironmentVariable("NO_PROXY");
            if (!string.IsNullOrEmpty(noProxy) && BypassMatches(host.Host, noProxy)) return true;
            SystemProxySnapshot snapshot = ReadSystemProxy();
            if (!string.IsNullOrEmpty(snapshot.Bypass) && BypassMatches(host.Host, snapshot.Bypass)) return true;
            return false;
        }

        private static bool BypassMatches(string hostName, string entriesText)
        {
            string[] entries = entriesText.Split(',', ';');
            for (int i = 0; i < entries.Length; i++)
            {
                string entry = entries[i].Trim();
                if (entry.Length == 0) continue;
                if (entry == "*") return true;
                if (entry == "<local>")
                {
                    if (string.Equals(hostName, "localhost", StringComparison.OrdinalIgnoreCase) || hostName.IndexOf('.') < 0)
                        return true;
                    continue;
                }
                string candidate = entry.StartsWith(".") ? entry.Substring(1) : entry;
                if (string.Equals(hostName, candidate, StringComparison.OrdinalIgnoreCase) ||
                    hostName.EndsWith("." + candidate, StringComparison.OrdinalIgnoreCase) ||
                    WebProxy.WildcardMatch(hostName, entry))
                {
                    return true;
                }
            }
            return false;
        }

        private static Uri? ResolveProxy(Uri destination)
        {
            bool https = string.Equals(destination.Scheme, "https", StringComparison.OrdinalIgnoreCase);
            string? value = https
                ? (Environment.GetEnvironmentVariable("https_proxy") ?? Environment.GetEnvironmentVariable("HTTPS_PROXY"))
                : (Environment.GetEnvironmentVariable("http_proxy") ?? Environment.GetEnvironmentVariable("HTTP_PROXY"));
            if (string.IsNullOrEmpty(value))
            {
                SystemProxySnapshot snapshot = ReadSystemProxy();
                value = https ? snapshot.HttpsProxy : snapshot.HttpProxy;
                if (string.IsNullOrEmpty(value)) value = snapshot.HttpProxy;
            }
            if (string.IsNullOrEmpty(value)) return null;
            if (!value.Contains("://")) value = "http://" + value;
            return Uri.TryCreate(value, UriKind.Absolute, out Uri? result) ? result : null;
        }

        private static SystemProxySnapshot ReadSystemProxy()
        {
            var snapshot = new SystemProxySnapshot();
            try
            {
                WinHttpIeProxyConfig config = default;
                if (!WinHttpGetIEProxyConfigForCurrentUser(ref config))
                {
                    return snapshot;
                }
                try
                {
                    string? proxy = config.Proxy != IntPtr.Zero ? Marshal.PtrToStringUni(config.Proxy) : null;
                    snapshot.Bypass = config.ProxyBypass != IntPtr.Zero ? Marshal.PtrToStringUni(config.ProxyBypass) : null;
                    if (!string.IsNullOrEmpty(proxy))
                    {
                        string[] parts = proxy.Split(';');
                        for (int i = 0; i < parts.Length; i++)
                        {
                            string part = parts[i].Trim();
                            if (part.Length == 0) continue;
                            int eq = part.IndexOf('=');
                            if (eq > 0)
                            {
                                string scheme = part.Substring(0, eq).Trim();
                                string address = part.Substring(eq + 1).Trim();
                                if (string.Equals(scheme, "http", StringComparison.OrdinalIgnoreCase)) snapshot.HttpProxy = address;
                                else if (string.Equals(scheme, "https", StringComparison.OrdinalIgnoreCase)) snapshot.HttpsProxy = address;
                            }
                            else
                            {
                                snapshot.HttpProxy = part;
                                snapshot.HttpsProxy = part;
                            }
                        }
                    }
                }
                finally
                {
                    if (config.AutoConfigUrl != IntPtr.Zero) GlobalFree(config.AutoConfigUrl);
                    if (config.Proxy != IntPtr.Zero) GlobalFree(config.Proxy);
                    if (config.ProxyBypass != IntPtr.Zero) GlobalFree(config.ProxyBypass);
                }
            }
            catch
            {
                // System proxy lookup is best-effort; return whatever was parsed.
            }
            return snapshot;
        }
    }

#pragma warning restore CS8600, CS8602, CS8604, CS8625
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
