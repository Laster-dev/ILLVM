using System.Collections.Generic;
using System.Text;

namespace System
{
    public enum UriKind
    {
        RelativeOrAbsolute = 0,
        Absolute = 1,
        Relative = 2
    }

    public enum UriHostNameType
    {
        Unknown = 0,
        Basic = 1,
        Dns = 2,
        IPv4 = 3,
        IPv6 = 4
    }

    [Flags]
    public enum UriComponents
    {
        Scheme = 1,
        UserInfo = 2,
        Host = 4,
        Port = 8,
        Path = 16,
        Query = 32,
        Fragment = 64,
        StrongPort = 128,
        NormalizedHost = 256,
        KeepDelimiter = 0x40000000,
        SerializationInfoString = unchecked((int)0x80000000),
        AbsoluteUri = Scheme | UserInfo | Host | Port | Path | Query | Fragment,
        HostAndPort = Host | StrongPort,
        StrongAuthority = UserInfo | Host | StrongPort,
        SchemeAndServer = Scheme | Host | Port,
        HttpRequestUrl = Scheme | Host | Port | Path | Query,
        PathAndQuery = Path | Query
    }

    public enum UriFormat
    {
        UriEscaped = 1,
        Unescaped = 2,
        SafeUnescaped = 3
    }

    /// <summary>
    /// 标准 URI 解析与表示类（对齐 .NET 11 System.Uri 核心 API，零 GC、全 ARC 托管）。
    /// </summary>
    public partial class Uri : IEquatable<Uri>
    {
        public static readonly string UriSchemeFile = "file";
        public static readonly string UriSchemeFtp = "ftp";
        public static readonly string UriSchemeFtps = "ftps";
        public static readonly string UriSchemeGopher = "gopher";
        public static readonly string UriSchemeHttp = "http";
        public static readonly string UriSchemeHttps = "https";
        public static readonly string UriSchemeMailto = "mailto";
        public static readonly string UriSchemeNews = "news";
        public static readonly string UriSchemeNntp = "nntp";
        public static readonly string UriSchemeNetTcp = "net.tcp";
        public static readonly string UriSchemeNetPipe = "net.pipe";
        public static readonly string UriSchemeSftp = "sftp";
        public static readonly string UriSchemeSsh = "ssh";
        public static readonly string UriSchemeTelnet = "telnet";
        public static readonly string UriSchemeWs = "ws";
        public static readonly string UriSchemeWss = "wss";
        public static readonly string SchemeDelimiter = "://";

        public string OriginalString { get; }
        public bool IsAbsoluteUri { get; }
        public string Scheme { get; }
        public string UserInfo { get; }
        public string Host { get; }
        public string DnsSafeHost { get; }
        public int Port { get; }
        public UriHostNameType HostNameType { get; }
        public string AbsolutePath { get; }
        public string Query { get; }
        public string Fragment { get; }

        public string Authority
        {
            get
            {
                if (!IsAbsoluteUri) return string.Empty;
                if (IsDefaultPort || Port < 0) return Host;
                return Host + ":" + Port.ToString();
            }
        }

        public string LocalPath
        {
            get
            {
                string unescaped = UnescapeDataString(AbsolutePath);
                if (IsAbsoluteUri && Scheme == "file")
                {
                    if (!string.IsNullOrEmpty(Host))
                    {
                        return "\\\\" + Host + unescaped.Replace('/', '\\');
                    }
                    if (unescaped.Length >= 3 && unescaped[0] == '/' && IsAsciiLetter(unescaped[1]) && unescaped[2] == ':')
                    {
                        return unescaped.Substring(1).Replace('/', '\\');
                    }
                }
                return unescaped;
            }
        }

        public string[] Segments
        {
            get
            {
                string path = AbsolutePath;
                if (string.IsNullOrEmpty(path)) return Array.Empty<string>();
                var list = new List<string>();
                int start = 0;
                for (int i = 0; i < path.Length; i++)
                {
                    if (path[i] == '/')
                    {
                        list.Add(path.Substring(start, i - start + 1));
                        start = i + 1;
                    }
                }
                if (start < path.Length)
                {
                    list.Add(path.Substring(start));
                }
                return list.ToArray();
            }
        }

        public string PathAndQuery => string.IsNullOrEmpty(Query) ? AbsolutePath : (AbsolutePath + Query);
        public string AbsoluteUri => IsAbsoluteUri ? OriginalString : throw new InvalidOperationException("URI is relative.");
        public bool IsDefaultPort => IsAbsoluteUri && Port == GetDefaultPort(Scheme);
        public bool IsFile => IsAbsoluteUri && Scheme == UriSchemeFile;
        public bool IsUnc => IsFile && !string.IsNullOrEmpty(Host);
        public bool IsLoopback => IsAbsoluteUri && (Host == "localhost" || Host == "127.0.0.1" || Host == "[::1]" || Host == "::1");

        public Uri(string uriString) : this(uriString, UriKind.Absolute) { }

        public Uri(string uriString, UriKind uriKind)
        {
            if (uriString == null) throw new ArgumentNullException("uriString");
            OriginalString = uriString;

            int schemeEnd = uriString.IndexOf("://");
            if (schemeEnd > 0)
            {
                if (uriKind == UriKind.Relative)
                    throw new FormatException("Invalid URI: A relative URI cannot have a scheme.");

                IsAbsoluteUri = true;
                Scheme = uriString.Substring(0, schemeEnd).ToLowerInvariant();
                int restStart = schemeEnd + 3;
                int pathStart = uriString.IndexOf('/', restStart);
                int queryStart = uriString.IndexOf('?', restStart);
                int fragStart = uriString.IndexOf('#', restStart);

                int authEnd = uriString.Length;
                if (pathStart >= 0 && pathStart < authEnd) authEnd = pathStart;
                if (queryStart >= 0 && queryStart < authEnd) authEnd = queryStart;
                if (fragStart >= 0 && fragStart < authEnd) authEnd = fragStart;

                string authority = uriString.Substring(restStart, authEnd - restStart);
                int atIdx = authority.LastIndexOf('@');
                if (atIdx >= 0)
                {
                    UserInfo = authority.Substring(0, atIdx);
                    authority = authority.Substring(atIdx + 1);
                }
                else
                {
                    UserInfo = string.Empty;
                }

                int defaultPort = GetDefaultPort(Scheme);
                if (authority.Length > 0 && authority[0] == '[')
                {
                    int closeBracket = authority.IndexOf(']');
                    if (closeBracket <= 1)
                        throw new FormatException("Invalid URI: Invalid IPv6 host literal.");

                    string inner = authority.Substring(1, closeBracket - 1);
                    if (!IsValidIPv6Literal(inner))
                        throw new FormatException("Invalid URI: Invalid IPv6 address.");

                    string innerLower = inner.ToLowerInvariant();
                    Host = "[" + innerLower + "]";
                    DnsSafeHost = innerLower;
                    HostNameType = UriHostNameType.IPv6;

                    if (closeBracket == authority.Length - 1)
                    {
                        Port = defaultPort;
                    }
                    else if (authority[closeBracket + 1] == ':')
                    {
                        string portStr = authority.Substring(closeBracket + 2);
                        Port = portStr.Length == 0 ? defaultPort : ParsePort(portStr);
                    }
                    else
                    {
                        throw new FormatException("Invalid URI: Unexpected characters after IPv6 host.");
                    }
                }
                else
                {
                    int colonIdx = authority.IndexOf(':');
                    if (colonIdx >= 0)
                    {
                        Host = authority.Substring(0, colonIdx).ToLowerInvariant();
                        string portStr = authority.Substring(colonIdx + 1);
                        Port = portStr.Length == 0 ? defaultPort : ParsePort(portStr);
                    }
                    else
                    {
                        Host = authority.ToLowerInvariant();
                        Port = defaultPort;
                    }
                    DnsSafeHost = Host;
                    HostNameType = ClassifyNonIPv6Host(Host, Scheme);
                }

                string tail = uriString.Substring(authEnd);
                int fIdx = tail.IndexOf('#');
                if (fIdx >= 0) { Fragment = tail.Substring(fIdx); tail = tail.Substring(0, fIdx); }
                else Fragment = string.Empty;

                int qIdx = tail.IndexOf('?');
                if (qIdx >= 0) { Query = tail.Substring(qIdx); AbsolutePath = qIdx == 0 ? "/" : tail.Substring(0, qIdx); }
                else { Query = string.Empty; AbsolutePath = tail.Length == 0 ? "/" : tail; }
            }
            else
            {
                if (uriKind == UriKind.Absolute)
                    throw new FormatException("Invalid URI: The format of the URI could not be determined.");
                IsAbsoluteUri = false;
                Scheme = string.Empty;
                UserInfo = string.Empty;
                Host = string.Empty;
                DnsSafeHost = string.Empty;
                Port = -1;
                HostNameType = UriHostNameType.Unknown;
                AbsolutePath = uriString;
                Query = string.Empty;
                Fragment = string.Empty;
            }
        }

        public Uri(Uri baseUri, string relativeUri)
            : this(Combine(baseUri, relativeUri), UriKind.Absolute) { }

        public Uri(Uri baseUri, Uri relativeUri)
            : this(Combine(baseUri, relativeUri != null ? relativeUri.OriginalString : string.Empty), UriKind.Absolute) { }

        internal static int GetDefaultPort(string scheme)
        {
            if (scheme == "http" || scheme == "ws") return 80;
            if (scheme == "https" || scheme == "wss") return 443;
            if (scheme == "ftp") return 21;
            if (scheme == "gopher") return 70;
            if (scheme == "nntp") return 119;
            if (scheme == "mailto") return 25;
            if (scheme == "ldap") return 389;
            if (scheme == "net.tcp") return 808;
            return -1;
        }

        private static int ParsePort(string portStr)
        {
            if (string.IsNullOrEmpty(portStr))
                throw new FormatException("Invalid URI: Empty port.");
            int port = 0;
            for (int i = 0; i < portStr.Length; i++)
            {
                char c = portStr[i];
                if (c < '0' || c > '9')
                    throw new FormatException("Invalid URI: Invalid port specified.");
                port = port * 10 + (c - '0');
                if (port > 65535)
                    throw new FormatException("Invalid URI: Port out of range.");
            }
            return port;
        }

        private static bool IsAsciiLetter(char c)
            => (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');

        private static bool IsValidIPv6Literal(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            bool hasColon = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == ':') { hasColon = true; continue; }
                if ((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F') || c == '.') continue;
                if (c == '%') return hasColon; // optional zone id
                return false;
            }
            return hasColon;
        }

        private static bool IsIPv4Address(string host)
        {
            if (string.IsNullOrEmpty(host)) return false;
            int parts = 0;
            int idx = 0;
            while (idx < host.Length)
            {
                if (parts == 4) return false;
                int val = 0;
                int digits = 0;
                while (idx < host.Length && host[idx] != '.')
                {
                    char c = host[idx];
                    if (c < '0' || c > '9') return false;
                    val = val * 10 + (c - '0');
                    if (val > 255) return false;
                    digits++;
                    idx++;
                }
                if (digits == 0) return false;
                parts++;
                if (idx < host.Length)
                {
                    if (host[idx] != '.') return false;
                    idx++;
                    if (idx == host.Length) return false;
                }
            }
            return parts == 4;
        }

        private static UriHostNameType ClassifyNonIPv6Host(string host, string scheme)
        {
            if (string.IsNullOrEmpty(host))
                return scheme == "file" ? UriHostNameType.Basic : UriHostNameType.Unknown;
            if (IsIPv4Address(host)) return UriHostNameType.IPv4;
            return UriHostNameType.Dns;
        }

        private static string Combine(Uri baseUri, string relativeUri)
        {
            if (baseUri == null) throw new ArgumentNullException("baseUri");
            if (!baseUri.IsAbsoluteUri) throw new InvalidOperationException("Base URI must be absolute.");
            if (string.IsNullOrEmpty(relativeUri)) return baseUri.OriginalString;
            if (relativeUri.IndexOf("://") > 0) return relativeUri;
            if (relativeUri.StartsWith("//")) return baseUri.Scheme + ":" + relativeUri;

            string userPart = string.IsNullOrEmpty(baseUri.UserInfo) ? string.Empty : (baseUri.UserInfo + "@");
            string origin = baseUri.Scheme + "://" + userPart + baseUri.Host + (baseUri.IsDefaultPort || baseUri.Port < 0 ? string.Empty : (":" + baseUri.Port.ToString()));

            if (relativeUri[0] == '?') return origin + baseUri.AbsolutePath + relativeUri;
            if (relativeUri[0] == '#') return origin + baseUri.PathAndQuery + relativeUri;
            if (relativeUri[0] == '/') return origin + NormalizePath(relativeUri);

            string basePath = baseUri.AbsolutePath;
            int lastSlash = basePath.LastIndexOf('/');
            string prefix = lastSlash >= 0 ? basePath.Substring(0, lastSlash + 1) : "/";
            return origin + NormalizePath(prefix + relativeUri);
        }

        private static string NormalizePath(string pathAndSuffix)
        {
            int suffixIdx = pathAndSuffix.Length;
            int qIdx = pathAndSuffix.IndexOf('?');
            int fIdx = pathAndSuffix.IndexOf('#');
            if (qIdx >= 0 && qIdx < suffixIdx) suffixIdx = qIdx;
            if (fIdx >= 0 && fIdx < suffixIdx) suffixIdx = fIdx;

            string path = pathAndSuffix.Substring(0, suffixIdx);
            string suffix = pathAndSuffix.Substring(suffixIdx);

            if (path.IndexOf("/.") < 0) return pathAndSuffix;

            bool trailingSlash = path.EndsWith("/") || path.EndsWith("/.") || path.EndsWith("/..");
            string[] raw = path.Split('/');
            var stack = new List<string>(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                string seg = raw[i];
                if (seg.Length == 0 || seg == ".") continue;
                if (seg == "..")
                {
                    if (stack.Count > 0) stack.RemoveAt(stack.Count - 1);
                }
                else
                {
                    stack.Add(seg);
                }
            }

            var sb = new StringBuilder();
            sb.Append('/');
            for (int i = 0; i < stack.Count; i++)
            {
                if (i > 0) sb.Append('/');
                sb.Append(stack[i]);
            }
            if (trailingSlash && stack.Count > 0) sb.Append('/');
            sb.Append(suffix);
            return sb.ToString();
        }

        public Uri MakeRelativeUri(Uri uri)
        {
            if (uri == null) throw new ArgumentNullException("uri");
            if (!IsAbsoluteUri || !uri.IsAbsoluteUri)
                throw new InvalidOperationException("This operation is not supported for a relative URI.");

            if (!string.Equals(Scheme, uri.Scheme, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(Host, uri.Host, StringComparison.OrdinalIgnoreCase) ||
                Port != uri.Port ||
                !string.Equals(UserInfo, uri.UserInfo, StringComparison.Ordinal))
            {
                return uri;
            }

            if (string.Equals(AbsolutePath, uri.AbsolutePath, StringComparison.Ordinal))
            {
                if (string.Equals(Query, uri.Query, StringComparison.Ordinal))
                {
                    if (string.Equals(Fragment, uri.Fragment, StringComparison.Ordinal))
                        return new Uri(string.Empty, UriKind.Relative);
                    return new Uri(uri.Fragment, UriKind.Relative);
                }
                return new Uri(uri.Query + uri.Fragment, UriKind.Relative);
            }

            List<string> baseDirs = GetDirectorySegments(AbsolutePath, out string baseFile);
            List<string> targetDirs = GetDirectorySegments(uri.AbsolutePath, out string targetFile);

            int common = 0;
            int minLen = baseDirs.Count < targetDirs.Count ? baseDirs.Count : targetDirs.Count;
            while (common < minLen && string.Equals(baseDirs[common], targetDirs[common], StringComparison.Ordinal))
            {
                common++;
            }

            var sb = new StringBuilder();
            for (int i = common; i < baseDirs.Count; i++)
            {
                sb.Append("../");
            }
            for (int i = common; i < targetDirs.Count; i++)
            {
                sb.Append(targetDirs[i]);
                sb.Append('/');
            }
            sb.Append(targetFile);

            if (sb.Length == 0 && baseFile.Length > 0 && targetFile.Length == 0)
            {
                sb.Append("./");
            }

            sb.Append(uri.Query);
            sb.Append(uri.Fragment);
            return new Uri(sb.ToString(), UriKind.Relative);
        }

        private static List<string> GetDirectorySegments(string path, out string fileName)
        {
            var dirs = new List<string>();
            int lastSlash = path.LastIndexOf('/');
            if (lastSlash < 0)
            {
                fileName = path;
                return dirs;
            }
            fileName = path.Substring(lastSlash + 1);
            int start = 0;
            for (int i = 0; i <= lastSlash; i++)
            {
                if (path[i] == '/')
                {
                    if (i > start)
                    {
                        dirs.Add(path.Substring(start, i - start));
                    }
                    start = i + 1;
                }
            }
            return dirs;
        }

        public bool Equals(Uri other)
        {
            if ((object)this == (object)other) return true;
            if ((object)other == null) return false;
            if (IsAbsoluteUri != other.IsAbsoluteUri) return false;
            if (!IsAbsoluteUri)
                return string.Equals(OriginalString, other.OriginalString, StringComparison.Ordinal);

            return string.Equals(Scheme, other.Scheme, StringComparison.OrdinalIgnoreCase)
                && string.Equals(Host, other.Host, StringComparison.OrdinalIgnoreCase)
                && Port == other.Port
                && string.Equals(AbsolutePath, other.AbsolutePath, StringComparison.Ordinal)
                && string.Equals(Query, other.Query, StringComparison.Ordinal);
        }

        public override int GetHashCode()
        {
            if (!IsAbsoluteUri) return OriginalString.GetHashCode();
            unchecked
            {
                int h = 17;
                h = h * 31 + Scheme.GetHashCode();
                h = h * 31 + Host.GetHashCode();
                h = h * 31 + Port;
                h = h * 31 + AbsolutePath.GetHashCode();
                h = h * 31 + Query.GetHashCode();
                return h;
            }
        }

        public static bool operator ==(Uri left, Uri right)
            => ((object)left == (object)right) || ((object)left != null && left.Equals(right));

        public static bool operator !=(Uri left, Uri right) => !(left == right);

        public static bool TryCreate(string uriString, UriKind uriKind, out Uri result)
        {
            try { result = new Uri(uriString, uriKind); return true; }
            catch { result = null; return false; }
        }

        public static bool TryCreate(Uri baseUri, string relativeUri, out Uri result)
        {
            try { result = new Uri(baseUri, relativeUri); return true; }
            catch { result = null; return false; }
        }

        public static bool TryCreate(Uri baseUri, Uri relativeUri, out Uri result)
        {
            try { result = new Uri(baseUri, relativeUri); return true; }
            catch { result = null; return false; }
        }

        public static bool CheckSchemeName(string schemeName)
        {
            if (string.IsNullOrEmpty(schemeName) || !IsAsciiLetter(schemeName[0])) return false;
            for (int i = 1; i < schemeName.Length; i++)
            {
                char c = schemeName[i];
                if (!IsAsciiLetter(c) && !(c >= '0' && c <= '9') && c != '+' && c != '-' && c != '.')
                    return false;
            }
            return true;
        }

        public static UriHostNameType CheckHostName(string name)
        {
            if (string.IsNullOrEmpty(name)) return UriHostNameType.Unknown;
            if (name[0] == '[' && name[name.Length - 1] == ']')
                return IsValidIPv6Literal(name.Substring(1, name.Length - 2)) ? UriHostNameType.IPv6 : UriHostNameType.Unknown;
            if (IsValidIPv6Literal(name)) return UriHostNameType.IPv6;
            if (IsIPv4Address(name)) return UriHostNameType.IPv4;
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (!IsAsciiLetter(c) && !(c >= '0' && c <= '9') && c != '-' && c != '.' && c != '_')
                    return UriHostNameType.Unknown;
            }
            return UriHostNameType.Dns;
        }

        public static bool IsWellFormedUriString(string uriString, UriKind uriKind)
        {
            if (uriString == null) return false;
            return TryCreate(uriString, uriKind, out _);
        }

        public bool IsWellFormedOriginalString() => IsWellFormedUriString(OriginalString, IsAbsoluteUri ? UriKind.Absolute : UriKind.Relative);

        public bool IsBaseOf(Uri uri)
        {
            if (uri == null || !IsAbsoluteUri || !uri.IsAbsoluteUri) return false;
            if (!string.Equals(Scheme, uri.Scheme, StringComparison.OrdinalIgnoreCase)) return false;
            if (!string.Equals(Host, uri.Host, StringComparison.OrdinalIgnoreCase)) return false;
            if (Port != uri.Port) return false;
            string bp = AbsolutePath;
            int slash = bp.LastIndexOf('/');
            string prefix = slash >= 0 ? bp.Substring(0, slash + 1) : "/";
            return uri.AbsolutePath.StartsWith(prefix, StringComparison.Ordinal);
        }

        public static int Compare(Uri uri1, Uri uri2, UriComponents partsToCompare, UriFormat compareFormat, StringComparison comparisonType)
        {
            if ((object)uri1 == (object)uri2) return 0;
            if ((object)uri1 == null) return -1;
            if ((object)uri2 == null) return 1;
            if (!uri1.IsAbsoluteUri && !uri2.IsAbsoluteUri)
                return string.Compare(uri1.OriginalString, uri2.OriginalString, comparisonType);
            string s1 = uri1.IsAbsoluteUri ? uri1.GetComponents(partsToCompare, compareFormat) : uri1.OriginalString;
            string s2 = uri2.IsAbsoluteUri ? uri2.GetComponents(partsToCompare, compareFormat) : uri2.OriginalString;
            return string.Compare(s1, s2, comparisonType);
        }

        public static bool IsHexDigit(char character) => HexVal(character) >= 0;

        public static int FromHex(char digit)
        {
            int v = HexVal(digit);
            if (v < 0) throw new ArgumentException("Invalid hex digit.", "digit");
            return v;
        }

        public static bool IsHexEncoding(string pattern, int index)
        {
            if (pattern == null || index < 0 || index + 2 >= pattern.Length) return false;
            return pattern[index] == '%' && IsHexDigit(pattern[index + 1]) && IsHexDigit(pattern[index + 2]);
        }

        public static string HexEscape(char character)
        {
            if (character > 0xFF) throw new ArgumentOutOfRangeException("character");
            const string hex = "0123456789ABCDEF";
            return "%" + hex[(character >> 4) & 0xF] + hex[character & 0xF];
        }

        public static char HexUnescape(string pattern, ref int index)
        {
            if (pattern == null) throw new ArgumentNullException("pattern");
            if (index < 0 || index >= pattern.Length) throw new ArgumentOutOfRangeException("index");
            if (IsHexEncoding(pattern, index))
            {
                char c = (char)((HexVal(pattern[index + 1]) << 4) | HexVal(pattern[index + 2]));
                index += 3;
                return c;
            }
            return pattern[index++];
        }

        public static string EscapeDataString(ReadOnlySpan<char> stringToEscape) => EscapeDataString(new string(stringToEscape));
        public static string UnescapeDataString(ReadOnlySpan<char> stringToUnescape) => UnescapeDataString(new string(stringToUnescape));

        public override bool Equals(object comparand)
        {
            if (comparand == null) return false;
            if (comparand is Uri other) return Equals(other);
            if (comparand is string str && TryCreate(str, IsAbsoluteUri ? UriKind.Absolute : UriKind.Relative, out Uri parsed))
                return Equals(parsed);
            return false;
        }

        public static string EscapeDataString(string stringToEscape)
        {
            if (stringToEscape == null) throw new ArgumentNullException("stringToEscape");
            byte[] utf8 = Encoding.UTF8.GetBytes(stringToEscape);
            var sb = new StringBuilder(utf8.Length);
            const string hex = "0123456789ABCDEF";
            for (int i = 0; i < utf8.Length; i++)
            {
                byte b = utf8[i];
                if ((b >= 'A' && b <= 'Z') || (b >= 'a' && b <= 'z') || (b >= '0' && b <= '9') || b == '-' || b == '_' || b == '.' || b == '~')
                {
                    sb.Append((char)b);
                }
                else
                {
                    sb.Append('%');
                    sb.Append(hex[(b >> 4) & 0xF]);
                    sb.Append(hex[b & 0xF]);
                }
            }
            return sb.ToString();
        }

        public static string UnescapeDataString(string stringToUnescape)
        {
            if (stringToUnescape == null) throw new ArgumentNullException("stringToUnescape");
            var ms = new IO.MemoryStream();
            for (int i = 0; i < stringToUnescape.Length; i++)
            {
                if (stringToUnescape[i] == '%' && i + 2 < stringToUnescape.Length)
                {
                    int hi = HexVal(stringToUnescape[i + 1]);
                    int lo = HexVal(stringToUnescape[i + 2]);
                    if (hi >= 0 && lo >= 0)
                    {
                        ms.WriteByte((byte)((hi << 4) | lo));
                        i += 2;
                        continue;
                    }
                }
                byte[] b = Encoding.UTF8.GetBytes(stringToUnescape.Substring(i, 1));
                ms.Write(b, 0, b.Length);
            }
            return Encoding.UTF8.GetString(ms.ToArray());
        }

        private static int HexVal(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return 10 + (c - 'a');
            if (c >= 'A' && c <= 'F') return 10 + (c - 'A');
            return -1;
        }

        public string GetComponents(UriComponents components, UriFormat format)
        {
            if (!IsAbsoluteUri)
                throw new InvalidOperationException("This operation is not supported for a relative URI.");

            bool keepDelim = (components & UriComponents.KeepDelimiter) != 0;
            bool unescape = format == UriFormat.Unescaped || format == UriFormat.SafeUnescaped;
            bool hasScheme = (components & UriComponents.Scheme) != 0 && !string.IsNullOrEmpty(Scheme);
            bool hasUserInfo = (components & UriComponents.UserInfo) != 0 && !string.IsNullOrEmpty(UserInfo);
            bool hasHost = (components & (UriComponents.Host | UriComponents.NormalizedHost)) != 0 && !string.IsNullOrEmpty(Host);
            bool hasPort = (components & (UriComponents.Port | UriComponents.StrongPort)) != 0;
            bool strongPort = (components & UriComponents.StrongPort) != 0;
            bool hasPath = (components & UriComponents.Path) != 0;
            bool hasQuery = (components & UriComponents.Query) != 0 && !string.IsNullOrEmpty(Query);
            bool hasFragment = (components & UriComponents.Fragment) != 0 && !string.IsNullOrEmpty(Fragment);

            bool showPort = hasPort && Port >= 0 && (strongPort || !IsDefaultPort);
            bool singleComponent = !hasScheme && !hasUserInfo && !hasHost && !hasPort && !hasPath && !hasQuery && !hasFragment;
            if (singleComponent) return string.Empty;

            bool multi = ((hasScheme ? 1 : 0) + (hasUserInfo ? 1 : 0) + (hasHost ? 1 : 0) +
                          (showPort ? 1 : 0) + (hasPath ? 1 : 0) + (hasQuery ? 1 : 0) + (hasFragment ? 1 : 0)) > 1;

            var sb = new StringBuilder();
            if (hasScheme)
            {
                sb.Append(Scheme);
                if (keepDelim || multi)
                    sb.Append(hasHost || hasUserInfo ? "://" : ":");
            }
            if (hasUserInfo)
            {
                sb.Append(unescape ? UnescapeDataString(UserInfo) : UserInfo);
                if (keepDelim || hasHost)
                    sb.Append('@');
            }
            if (hasHost)
            {
                sb.Append(Host);
            }
            if (showPort)
            {
                if (hasHost) sb.Append(':');
                sb.Append(Port.ToString());
            }
            if (hasPath)
            {
                string path = AbsolutePath ?? string.Empty;
                if (unescape) path = UnescapeDataString(path);
                if (!keepDelim && !multi && path.Length > 0 && path[0] == '/' && (components & UriComponents.Path) == UriComponents.Path)
                {
                    path = path.Substring(1);
                }
                sb.Append(path);
            }
            if (hasQuery)
            {
                string q = Query;
                if (!keepDelim && !multi && q.Length > 0 && q[0] == '?')
                    q = q.Substring(1);
                sb.Append(unescape ? UnescapeDataString(q) : q);
            }
            if (hasFragment)
            {
                string f = Fragment;
                if (!keepDelim && !multi && f.Length > 0 && f[0] == '#')
                    f = f.Substring(1);
                sb.Append(unescape ? UnescapeDataString(f) : f);
            }
            return sb.ToString();
        }

        public override string ToString() => OriginalString;
    }

    /// <summary>
    /// 提供自定义构造函数以构建和修改 URI（对齐 .NET 11 System.UriBuilder，零 GC、全 ARC 托管）。
    /// </summary>
    public partial class UriBuilder
    {
        private string _scheme = "http";
        private string _host = "localhost";
        private int _port = -1;
        private string _path = "/";
        private string _query = string.Empty;
        private string _fragment = string.Empty;
        private string _userName = string.Empty;
        private string _password = string.Empty;

        public UriBuilder() { }

        public UriBuilder(string uri)
        {
            if (uri == null) throw new ArgumentNullException("uri");
            string normalized = uri.IndexOf("://") > 0 ? uri : ("http://" + uri);
            InitFromUri(new Uri(normalized, UriKind.Absolute));
        }

        public UriBuilder(Uri uri)
        {
            if (uri == null) throw new ArgumentNullException("uri");
            if (!uri.IsAbsoluteUri) throw new ArgumentException("URI must be absolute.", "uri");
            InitFromUri(uri);
        }

        public UriBuilder(string schemeName, string hostName)
        {
            Scheme = schemeName;
            Host = hostName;
        }

        public UriBuilder(string scheme, string host, int portNumber) : this(scheme, host)
        {
            Port = portNumber;
        }

        public UriBuilder(string scheme, string host, int port, string pathValue) : this(scheme, host, port)
        {
            Path = pathValue;
        }

        public UriBuilder(string scheme, string host, int port, string path, string extraValue) : this(scheme, host, port, path)
        {
            if (!string.IsNullOrEmpty(extraValue))
            {
                if (extraValue[0] == '#')
                {
                    Fragment = extraValue;
                }
                else if (extraValue[0] == '?')
                {
                    int fIdx = extraValue.IndexOf('#');
                    if (fIdx >= 0)
                    {
                        Query = extraValue.Substring(0, fIdx);
                        Fragment = extraValue.Substring(fIdx);
                    }
                    else
                    {
                        Query = extraValue;
                    }
                }
                else
                {
                    throw new ArgumentException("Extra value must start with '?' or '#'.", "extraValue");
                }
            }
        }

        private void InitFromUri(Uri uri)
        {
            _scheme = uri.Scheme;
            _host = uri.Host;
            _port = uri.Port;
            _path = string.IsNullOrEmpty(uri.AbsolutePath) ? "/" : uri.AbsolutePath;
            _query = uri.Query ?? string.Empty;
            _fragment = uri.Fragment ?? string.Empty;
            if (!string.IsNullOrEmpty(uri.UserInfo))
            {
                int colon = uri.UserInfo.IndexOf(':');
                if (colon >= 0)
                {
                    _userName = uri.UserInfo.Substring(0, colon);
                    _password = uri.UserInfo.Substring(colon + 1);
                }
                else
                {
                    _userName = uri.UserInfo;
                    _password = string.Empty;
                }
            }
        }

        public string Scheme
        {
            get => _scheme;
            set
            {
                if (string.IsNullOrEmpty(value)) { _scheme = string.Empty; return; }
                string s = value;
                int colon = s.IndexOf(':');
                if (colon >= 0) s = s.Substring(0, colon);
                _scheme = s.ToLowerInvariant();
            }
        }

        public string Host
        {
            get => _host;
            set
            {
                if (string.IsNullOrEmpty(value)) { _host = string.Empty; return; }
                if (value.IndexOf(':') >= 0 && value[0] != '[')
                    _host = "[" + value + "]";
                else
                    _host = value;
            }
        }

        public int Port
        {
            get => _port;
            set
            {
                if (value < -1 || value > 65535)
                    throw new ArgumentOutOfRangeException("value", "Port must be between -1 and 65535.");
                _port = value;
            }
        }

        public string Path
        {
            get => _path;
            set => _path = string.IsNullOrEmpty(value) ? "/" : value;
        }

        public string Query
        {
            get => _query;
            set
            {
                if (string.IsNullOrEmpty(value)) _query = string.Empty;
                else _query = value[0] == '?' ? value : ("?" + value);
            }
        }

        public string Fragment
        {
            get => _fragment;
            set
            {
                if (string.IsNullOrEmpty(value)) _fragment = string.Empty;
                else _fragment = value[0] == '#' ? value : ("#" + value);
            }
        }

        public string UserName
        {
            get => _userName;
            set => _userName = value ?? string.Empty;
        }

        public string Password
        {
            get => _password;
            set => _password = value ?? string.Empty;
        }

        public Uri Uri => new Uri(ToString(), UriKind.Absolute);

        public override string ToString()
        {
            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(_scheme))
            {
                sb.Append(_scheme);
                sb.Append("://");
            }
            if (!string.IsNullOrEmpty(_userName))
            {
                sb.Append(_userName);
                if (!string.IsNullOrEmpty(_password))
                {
                    sb.Append(':');
                    sb.Append(_password);
                }
                sb.Append('@');
            }
            sb.Append(_host);
            if (_port >= 0 && !string.IsNullOrEmpty(_host))
            {
                sb.Append(':');
                sb.Append(_port.ToString());
            }
            if (!string.IsNullOrEmpty(_path))
            {
                if (_path[0] != '/' && !string.IsNullOrEmpty(_host))
                    sb.Append('/');
                sb.Append(_path);
            }
            else if (!string.IsNullOrEmpty(_host))
            {
                sb.Append('/');
            }
            if (!string.IsNullOrEmpty(_query)) sb.Append(_query);
            if (!string.IsNullOrEmpty(_fragment)) sb.Append(_fragment);
            return sb.ToString();
        }
    }
}
