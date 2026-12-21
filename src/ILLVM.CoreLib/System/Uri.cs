using System.Text;

namespace System
{
    public enum UriKind
    {
        RelativeOrAbsolute = 0,
        Absolute = 1,
        Relative = 2
    }

    /// <summary>
    /// 标准 URI 解析与表示类（对齐 .NET 11 System.Uri 核心 API，零 GC、全 ARC 托管）。
    /// </summary>
    public class Uri
    {
        public string OriginalString { get; }
        public bool IsAbsoluteUri { get; }
        public string Scheme { get; }
        public string Host { get; }
        public int Port { get; }
        public string AbsolutePath { get; }
        public string Query { get; }
        public string Fragment { get; }
        public string PathAndQuery => string.IsNullOrEmpty(Query) ? AbsolutePath : (AbsolutePath + Query);
        public string AbsoluteUri => IsAbsoluteUri ? OriginalString : throw new InvalidOperationException("URI is relative.");
        public bool IsDefaultPort => (Scheme == "http" && Port == 80) || (Scheme == "https" && Port == 443);

        public Uri(string uriString) : this(uriString, UriKind.Absolute) { }

        public Uri(string uriString, UriKind uriKind)
        {
            if (uriString == null) throw new ArgumentNullException("uriString");
            OriginalString = uriString;

            int schemeEnd = uriString.IndexOf("://");
            if (schemeEnd > 0)
            {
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
                int atIdx = authority.IndexOf('@');
                if (atIdx >= 0) authority = authority.Substring(atIdx + 1);

                int colonIdx = authority.LastIndexOf(':');
                if (colonIdx > 0 && !authority.EndsWith("]"))
                {
                    Host = authority.Substring(0, colonIdx);
                    Port = int.Parse(authority.Substring(colonIdx + 1));
                }
                else
                {
                    Host = authority;
                    Port = Scheme == "https" ? 443 : (Scheme == "http" ? 80 : 0);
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
                Host = string.Empty;
                Port = -1;
                AbsolutePath = uriString;
                Query = string.Empty;
                Fragment = string.Empty;
            }
        }

        public Uri(Uri baseUri, string relativeUri)
            : this(Combine(baseUri, relativeUri), UriKind.Absolute) { }

        private static string Combine(Uri baseUri, string relativeUri)
        {
            if (baseUri == null) throw new ArgumentNullException("baseUri");
            if (string.IsNullOrEmpty(relativeUri)) return baseUri.OriginalString;
            if (relativeUri.IndexOf("://") > 0) return relativeUri;
            string origin = baseUri.Scheme + "://" + baseUri.Host + (baseUri.IsDefaultPort ? string.Empty : (":" + baseUri.Port.ToString()));
            if (relativeUri.StartsWith("/")) return origin + relativeUri;
            string basePath = baseUri.AbsolutePath;
            int lastSlash = basePath.LastIndexOf('/');
            string prefix = lastSlash >= 0 ? basePath.Substring(0, lastSlash + 1) : "/";
            return origin + prefix + relativeUri;
        }

        public static bool TryCreate(string uriString, UriKind uriKind, out Uri result)
        {
            try { result = new Uri(uriString, uriKind); return true; }
            catch { result = null; return false; }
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

        public string ToString() => OriginalString;
    }
}
