using System.Collections.Generic;
using System.Text;

namespace System.Net.Http.Headers
{
    public abstract class HttpHeaders : IEnumerable<KeyValuePair<string, IEnumerable<string>>>
    {
        private readonly List<string> _names = new List<string>();
        private readonly List<List<string>> _values = new List<List<string>>();

        public HttpHeadersNonValidated NonValidated => new HttpHeadersNonValidated(this);

        internal int HeaderCount => _names.Count;

        public void Add(string name, string value)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Header name cannot be empty.", "name");
            AddRaw(name, value ?? string.Empty);
        }

        public void Add(string name, IEnumerable<string> values)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Header name cannot be empty.", "name");
            if (values == null) throw new ArgumentNullException("values");
            foreach (string v in values)
                AddRaw(name, v ?? string.Empty);
        }

        public bool TryAddWithoutValidation(string name, string value)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            AddRaw(name, value ?? string.Empty);
            return true;
        }

        public bool TryAddWithoutValidation(string name, IEnumerable<string> values)
        {
            if (string.IsNullOrWhiteSpace(name) || values == null) return false;
            foreach (string v in values)
                AddRaw(name, v ?? string.Empty);
            return true;
        }

        public bool Contains(string name) => FindIndex(name) >= 0;

        public bool Remove(string name)
        {
            int idx = FindIndex(name);
            if (idx < 0) return false;
            _names.RemoveAt(idx);
            _values.RemoveAt(idx);
            return true;
        }

        public void Clear() { _names.Clear(); _values.Clear(); }

        public bool TryGetValues(string name, out IEnumerable<string> values)
        {
            int idx = FindIndex(name);
            if (idx >= 0) { values = _values[idx]; return true; }
            values = null;
            return false;
        }

        public IEnumerable<string> GetValues(string name)
        {
            if (!TryGetValues(name, out IEnumerable<string> vals))
                throw new InvalidOperationException("Header not found: " + name);
            return vals;
        }

        public override string ToString() => FormatForWinHttp();

        internal void AddRaw(string name, string value)
        {
            int idx = FindIndex(name);
            if (idx >= 0) _values[idx].Add(value ?? string.Empty);
            else
            {
                _names.Add(name);
                var list = new List<string>();
                list.Add(value ?? string.Empty);
                _values.Add(list);
            }
        }

        internal bool TryGetRawValues(string name, out string[] values)
        {
            int idx = FindIndex(name);
            if (idx >= 0)
            {
                values = _values[idx].ToArray();
                return true;
            }
            values = null;
            return false;
        }

        internal List<KeyValuePair<string, HeaderStringValues>> GetRawEntries()
        {
            var list = new List<KeyValuePair<string, HeaderStringValues>>(_names.Count);
            for (int i = 0; i < _names.Count; i++)
                list.Add(new KeyValuePair<string, HeaderStringValues>(_names[i], new HeaderStringValues(_values[i].ToArray())));
            return list;
        }

        internal string FormatForWinHttp()
        {
            if (_names.Count == 0) return string.Empty;
            var sb = new StringBuilder();
            for (int i = 0; i < _names.Count; i++)
            {
                sb.Append(_names[i]);
                sb.Append(": ");
                List<string> vals = _values[i];
                for (int j = 0; j < vals.Count; j++)
                {
                    if (j > 0) sb.Append(", ");
                    sb.Append(vals[j]);
                }
                sb.Append("\r\n");
            }
            return sb.ToString();
        }

        internal string GetSingleHeader(string name)
        {
            int idx = FindIndex(name);
            if (idx < 0 || _values[idx].Count == 0) return null;
            return _values[idx][0];
        }

        internal void SetSingleHeader(string name, string value)
        {
            Remove(name);
            if (value != null)
                AddRaw(name, value);
        }

        internal ICollection<string> GetStringCollection(string name)
        {
            var list = new List<string>();
            int idx = FindIndex(name);
            if (idx >= 0)
            {
                for (int i = 0; i < _values[idx].Count; i++)
                    list.Add(_values[idx][i]);
            }
            return list;
        }

        private int FindIndex(string name)
        {
            if (name == null) return -1;
            for (int i = 0; i < _names.Count; i++)
                if (string.Equals(_names[i], name, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        public IEnumerator<KeyValuePair<string, IEnumerable<string>>> GetEnumerator()
        {
            var list = new List<KeyValuePair<string, IEnumerable<string>>>(_names.Count);
            for (int i = 0; i < _names.Count; i++)
                list.Add(new KeyValuePair<string, IEnumerable<string>>(_names[i], _values[i]));
            return ((IEnumerable<KeyValuePair<string, IEnumerable<string>>>)list).GetEnumerator();
        }
    }

    public sealed class HttpRequestHeaders : HttpHeaders
    {
        private HttpHeaderValueCollection<MediaTypeWithQualityHeaderValue> _accept;
        private HttpHeaderValueCollection<StringWithQualityHeaderValue> _acceptCharset;
        private HttpHeaderValueCollection<StringWithQualityHeaderValue> _acceptEncoding;
        private HttpHeaderValueCollection<StringWithQualityHeaderValue> _acceptLanguage;
        private HttpHeaderValueCollection<string> _connection;
        private HttpHeaderValueCollection<NameValueWithParametersHeaderValue> _expect;
        private HttpHeaderValueCollection<EntityTagHeaderValue> _ifMatch;
        private HttpHeaderValueCollection<EntityTagHeaderValue> _ifNoneMatch;
        private HttpHeaderValueCollection<NameValueHeaderValue> _pragma;
        private HttpHeaderValueCollection<TransferCodingWithQualityHeaderValue> _te;
        private HttpHeaderValueCollection<string> _trailer;
        private HttpHeaderValueCollection<TransferCodingHeaderValue> _transferEncoding;
        private HttpHeaderValueCollection<ProductHeaderValue> _upgrade;
        private HttpHeaderValueCollection<ProductInfoHeaderValue> _userAgent;
        private HttpHeaderValueCollection<ViaHeaderValue> _via;
        private HttpHeaderValueCollection<WarningHeaderValue> _warning;

        public HttpHeaderValueCollection<MediaTypeWithQualityHeaderValue> Accept
            => _accept ?? (_accept = new HttpHeaderValueCollection<MediaTypeWithQualityHeaderValue>("Accept", this, s => MediaTypeWithQualityHeaderValue.TryParse(s, out var v) ? v : null));

        public HttpHeaderValueCollection<StringWithQualityHeaderValue> AcceptCharset
            => _acceptCharset ?? (_acceptCharset = new HttpHeaderValueCollection<StringWithQualityHeaderValue>("Accept-Charset", this, s => StringWithQualityHeaderValue.TryParse(s, out var v) ? v : null));

        public HttpHeaderValueCollection<StringWithQualityHeaderValue> AcceptEncoding
            => _acceptEncoding ?? (_acceptEncoding = new HttpHeaderValueCollection<StringWithQualityHeaderValue>("Accept-Encoding", this, s => StringWithQualityHeaderValue.TryParse(s, out var v) ? v : null));

        public HttpHeaderValueCollection<StringWithQualityHeaderValue> AcceptLanguage
            => _acceptLanguage ?? (_acceptLanguage = new HttpHeaderValueCollection<StringWithQualityHeaderValue>("Accept-Language", this, s => StringWithQualityHeaderValue.TryParse(s, out var v) ? v : null));

        public AuthenticationHeaderValue Authorization
        {
            get => AuthenticationHeaderValue.TryParse(GetSingleHeader("Authorization"), out var v) ? v : null;
            set => SetSingleHeader("Authorization", value != null ? value.ToString() : null);
        }

        public CacheControlHeaderValue CacheControl
        {
            get => CacheControlHeaderValue.TryParse(GetSingleHeader("Cache-Control"), out var v) ? v : null;
            set => SetSingleHeader("Cache-Control", value != null ? value.ToString() : null);
        }

        public HttpHeaderValueCollection<string> Connection
            => _connection ?? (_connection = new HttpHeaderValueCollection<string>("Connection", this));

        public bool? ConnectionClose
        {
            get
            {
                string val = GetSingleHeader("Connection");
                if (val == null) return null;
                return val.IndexOf("close", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            set
            {
                if (value == true) SetSingleHeader("Connection", "close");
                else if (value == false) Remove("Connection");
                else Remove("Connection");
            }
        }

        public DateTimeOffset? Date
        {
            get => HeaderParsing.TryParseHttpDate(GetSingleHeader("Date"), out var dt) ? dt : (DateTimeOffset?)null;
            set => SetSingleHeader("Date", value.HasValue ? HeaderParsing.FormatHttpDate(value.Value) : null);
        }

        public HttpHeaderValueCollection<NameValueWithParametersHeaderValue> Expect
            => _expect ?? (_expect = new HttpHeaderValueCollection<NameValueWithParametersHeaderValue>("Expect", this, s => NameValueWithParametersHeaderValue.TryParse(s, out var v) ? v : null));

        public bool? ExpectContinue
        {
            get
            {
                string val = GetSingleHeader("Expect");
                if (val == null) return null;
                return val.IndexOf("100-continue", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            set
            {
                if (value == true) SetSingleHeader("Expect", "100-continue");
                else Remove("Expect");
            }
        }

        public string From
        {
            get => GetSingleHeader("From");
            set => SetSingleHeader("From", value);
        }

        public string Host
        {
            get => GetSingleHeader("Host");
            set => SetSingleHeader("Host", value);
        }

        public HttpHeaderValueCollection<EntityTagHeaderValue> IfMatch
            => _ifMatch ?? (_ifMatch = new HttpHeaderValueCollection<EntityTagHeaderValue>("If-Match", this, s => EntityTagHeaderValue.TryParse(s, out var v) ? v : null));

        public DateTimeOffset? IfModifiedSince
        {
            get => HeaderParsing.TryParseHttpDate(GetSingleHeader("If-Modified-Since"), out var dt) ? dt : (DateTimeOffset?)null;
            set => SetSingleHeader("If-Modified-Since", value.HasValue ? HeaderParsing.FormatHttpDate(value.Value) : null);
        }

        public HttpHeaderValueCollection<EntityTagHeaderValue> IfNoneMatch
            => _ifNoneMatch ?? (_ifNoneMatch = new HttpHeaderValueCollection<EntityTagHeaderValue>("If-None-Match", this, s => EntityTagHeaderValue.TryParse(s, out var v) ? v : null));

        public RangeConditionHeaderValue IfRange
        {
            get => RangeConditionHeaderValue.TryParse(GetSingleHeader("If-Range"), out var v) ? v : null;
            set => SetSingleHeader("If-Range", value != null ? value.ToString() : null);
        }

        public DateTimeOffset? IfUnmodifiedSince
        {
            get => HeaderParsing.TryParseHttpDate(GetSingleHeader("If-Unmodified-Since"), out var dt) ? dt : (DateTimeOffset?)null;
            set => SetSingleHeader("If-Unmodified-Since", value.HasValue ? HeaderParsing.FormatHttpDate(value.Value) : null);
        }

        public int? MaxForwards
        {
            get => int.TryParse(GetSingleHeader("Max-Forwards"), out int v) ? v : (int?)null;
            set => SetSingleHeader("Max-Forwards", value.HasValue ? value.Value.ToString() : null);
        }

        public HttpHeaderValueCollection<NameValueHeaderValue> Pragma
            => _pragma ?? (_pragma = new HttpHeaderValueCollection<NameValueHeaderValue>("Pragma", this, s => NameValueHeaderValue.TryParse(s, out var v) ? v : null));

        public string Protocol
        {
            get => GetSingleHeader(":protocol");
            set => SetSingleHeader(":protocol", value);
        }

        public AuthenticationHeaderValue ProxyAuthorization
        {
            get => AuthenticationHeaderValue.TryParse(GetSingleHeader("Proxy-Authorization"), out var v) ? v : null;
            set => SetSingleHeader("Proxy-Authorization", value != null ? value.ToString() : null);
        }

        public RangeHeaderValue Range
        {
            get => RangeHeaderValue.TryParse(GetSingleHeader("Range"), out var v) ? v : null;
            set => SetSingleHeader("Range", value != null ? value.ToString() : null);
        }

        public Uri Referrer
        {
            get
            {
                string val = GetSingleHeader("Referer");
                return string.IsNullOrEmpty(val) ? null : new Uri(val, UriKind.RelativeOrAbsolute);
            }
            set => SetSingleHeader("Referer", value != null ? value.OriginalString : null);
        }

        public HttpHeaderValueCollection<TransferCodingWithQualityHeaderValue> TE
            => _te ?? (_te = new HttpHeaderValueCollection<TransferCodingWithQualityHeaderValue>("TE", this, s => TransferCodingWithQualityHeaderValue.TryParse(s, out var v) ? v : null));

        public HttpHeaderValueCollection<string> Trailer
            => _trailer ?? (_trailer = new HttpHeaderValueCollection<string>("Trailer", this));

        public HttpHeaderValueCollection<TransferCodingHeaderValue> TransferEncoding
            => _transferEncoding ?? (_transferEncoding = new HttpHeaderValueCollection<TransferCodingHeaderValue>("Transfer-Encoding", this, s => TransferCodingHeaderValue.TryParse(s, out var v) ? v : null));

        public bool? TransferEncodingChunked
        {
            get
            {
                string val = GetSingleHeader("Transfer-Encoding");
                if (val == null) return null;
                return val.IndexOf("chunked", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            set
            {
                if (value == true) SetSingleHeader("Transfer-Encoding", "chunked");
                else Remove("Transfer-Encoding");
            }
        }

        public HttpHeaderValueCollection<ProductHeaderValue> Upgrade
            => _upgrade ?? (_upgrade = new HttpHeaderValueCollection<ProductHeaderValue>("Upgrade", this, s => ProductHeaderValue.TryParse(s, out var v) ? v : null));

        public HttpHeaderValueCollection<ProductInfoHeaderValue> UserAgent
            => _userAgent ?? (_userAgent = new HttpHeaderValueCollection<ProductInfoHeaderValue>("User-Agent", this, s => ProductInfoHeaderValue.TryParse(s, out var v) ? v : null));

        public HttpHeaderValueCollection<ViaHeaderValue> Via
            => _via ?? (_via = new HttpHeaderValueCollection<ViaHeaderValue>("Via", this, s => ViaHeaderValue.TryParse(s, out var v) ? v : null));

        public HttpHeaderValueCollection<WarningHeaderValue> Warning
            => _warning ?? (_warning = new HttpHeaderValueCollection<WarningHeaderValue>("Warning", this, s => WarningHeaderValue.TryParse(s, out var v) ? v : null));
    }

    public sealed class HttpResponseHeaders : HttpHeaders
    {
        private HttpHeaderValueCollection<string> _acceptRanges;
        private HttpHeaderValueCollection<string> _connection;
        private HttpHeaderValueCollection<NameValueHeaderValue> _pragma;
        private HttpHeaderValueCollection<AuthenticationHeaderValue> _proxyAuthenticate;
        private HttpHeaderValueCollection<ProductInfoHeaderValue> _server;
        private HttpHeaderValueCollection<string> _trailer;
        private HttpHeaderValueCollection<TransferCodingHeaderValue> _transferEncoding;
        private HttpHeaderValueCollection<ProductHeaderValue> _upgrade;
        private HttpHeaderValueCollection<string> _vary;
        private HttpHeaderValueCollection<ViaHeaderValue> _via;
        private HttpHeaderValueCollection<WarningHeaderValue> _warning;
        private HttpHeaderValueCollection<AuthenticationHeaderValue> _wwwAuthenticate;

        public HttpHeaderValueCollection<string> AcceptRanges
            => _acceptRanges ?? (_acceptRanges = new HttpHeaderValueCollection<string>("Accept-Ranges", this));

        public TimeSpan? Age
        {
            get => long.TryParse(GetSingleHeader("Age"), out long secs) && secs >= 0 ? TimeSpan.FromSeconds(secs) : (TimeSpan?)null;
            set => SetSingleHeader("Age", value.HasValue ? ((long)value.Value.TotalSeconds).ToString() : null);
        }

        public CacheControlHeaderValue CacheControl
        {
            get => CacheControlHeaderValue.TryParse(GetSingleHeader("Cache-Control"), out var v) ? v : null;
            set => SetSingleHeader("Cache-Control", value != null ? value.ToString() : null);
        }

        public HttpHeaderValueCollection<string> Connection
            => _connection ?? (_connection = new HttpHeaderValueCollection<string>("Connection", this));

        public bool? ConnectionClose
        {
            get
            {
                string val = GetSingleHeader("Connection");
                if (val == null) return null;
                return val.IndexOf("close", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            set
            {
                if (value == true) SetSingleHeader("Connection", "close");
                else Remove("Connection");
            }
        }

        public DateTimeOffset? Date
        {
            get => HeaderParsing.TryParseHttpDate(GetSingleHeader("Date"), out var dt) ? dt : (DateTimeOffset?)null;
            set => SetSingleHeader("Date", value.HasValue ? HeaderParsing.FormatHttpDate(value.Value) : null);
        }

        public EntityTagHeaderValue ETag
        {
            get => EntityTagHeaderValue.TryParse(GetSingleHeader("ETag"), out var v) ? v : null;
            set => SetSingleHeader("ETag", value != null ? value.ToString() : null);
        }

        public Uri Location
        {
            get
            {
                string val = GetSingleHeader("Location");
                if (string.IsNullOrEmpty(val)) return null;
                return new Uri(val, UriKind.RelativeOrAbsolute);
            }
            set => SetSingleHeader("Location", value != null ? value.OriginalString : null);
        }

        public HttpHeaderValueCollection<NameValueHeaderValue> Pragma
            => _pragma ?? (_pragma = new HttpHeaderValueCollection<NameValueHeaderValue>("Pragma", this, s => NameValueHeaderValue.TryParse(s, out var v) ? v : null));

        public HttpHeaderValueCollection<AuthenticationHeaderValue> ProxyAuthenticate
            => _proxyAuthenticate ?? (_proxyAuthenticate = new HttpHeaderValueCollection<AuthenticationHeaderValue>("Proxy-Authenticate", this, s => AuthenticationHeaderValue.TryParse(s, out var v) ? v : null));

        public RetryConditionHeaderValue RetryAfter
        {
            get => RetryConditionHeaderValue.TryParse(GetSingleHeader("Retry-After"), out var v) ? v : null;
            set => SetSingleHeader("Retry-After", value != null ? value.ToString() : null);
        }

        public HttpHeaderValueCollection<ProductInfoHeaderValue> Server
            => _server ?? (_server = new HttpHeaderValueCollection<ProductInfoHeaderValue>("Server", this, s => ProductInfoHeaderValue.TryParse(s, out var v) ? v : null));

        public HttpHeaderValueCollection<string> Trailer
            => _trailer ?? (_trailer = new HttpHeaderValueCollection<string>("Trailer", this));

        public HttpHeaderValueCollection<TransferCodingHeaderValue> TransferEncoding
            => _transferEncoding ?? (_transferEncoding = new HttpHeaderValueCollection<TransferCodingHeaderValue>("Transfer-Encoding", this, s => TransferCodingHeaderValue.TryParse(s, out var v) ? v : null));

        public bool? TransferEncodingChunked
        {
            get
            {
                string val = GetSingleHeader("Transfer-Encoding");
                if (val == null) return null;
                return val.IndexOf("chunked", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            set
            {
                if (value == true) SetSingleHeader("Transfer-Encoding", "chunked");
                else Remove("Transfer-Encoding");
            }
        }

        public HttpHeaderValueCollection<ProductHeaderValue> Upgrade
            => _upgrade ?? (_upgrade = new HttpHeaderValueCollection<ProductHeaderValue>("Upgrade", this, s => ProductHeaderValue.TryParse(s, out var v) ? v : null));

        public HttpHeaderValueCollection<string> Vary
            => _vary ?? (_vary = new HttpHeaderValueCollection<string>("Vary", this));

        public HttpHeaderValueCollection<ViaHeaderValue> Via
            => _via ?? (_via = new HttpHeaderValueCollection<ViaHeaderValue>("Via", this, s => ViaHeaderValue.TryParse(s, out var v) ? v : null));

        public HttpHeaderValueCollection<WarningHeaderValue> Warning
            => _warning ?? (_warning = new HttpHeaderValueCollection<WarningHeaderValue>("Warning", this, s => WarningHeaderValue.TryParse(s, out var v) ? v : null));

        public HttpHeaderValueCollection<AuthenticationHeaderValue> WwwAuthenticate
            => _wwwAuthenticate ?? (_wwwAuthenticate = new HttpHeaderValueCollection<AuthenticationHeaderValue>("WWW-Authenticate", this, s => AuthenticationHeaderValue.TryParse(s, out var v) ? v : null));
    }

    public sealed class HttpContentHeaders : HttpHeaders
    {
        private byte[] _contentMd5;

        public ICollection<string> Allow => GetStringCollection("Allow");

        public ContentDispositionHeaderValue ContentDisposition
        {
            get => ContentDispositionHeaderValue.TryParse(GetSingleHeader("Content-Disposition"), out var v) ? v : null;
            set => SetSingleHeader("Content-Disposition", value != null ? value.ToString() : null);
        }

        public ICollection<string> ContentEncoding => GetStringCollection("Content-Encoding");

        public ICollection<string> ContentLanguage => GetStringCollection("Content-Language");

        public long? ContentLength
        {
            get
            {
                string val = GetSingleHeader("Content-Length");
                if (val != null && long.TryParse(val, out long parsed)) return parsed;
                return null;
            }
            set => SetSingleHeader("Content-Length", value.HasValue ? value.Value.ToString() : null);
        }

        public Uri ContentLocation
        {
            get
            {
                string val = GetSingleHeader("Content-Location");
                return string.IsNullOrEmpty(val) ? null : new Uri(val, UriKind.RelativeOrAbsolute);
            }
            set => SetSingleHeader("Content-Location", value != null ? value.OriginalString : null);
        }

        public byte[] ContentMD5
        {
            get => _contentMd5;
            set
            {
                _contentMd5 = value;
                SetSingleHeader("Content-MD5", value != null ? Convert.ToBase64String(value) : null);
            }
        }

        public ContentRangeHeaderValue ContentRange
        {
            get => ContentRangeHeaderValue.TryParse(GetSingleHeader("Content-Range"), out var v) ? v : null;
            set => SetSingleHeader("Content-Range", value != null ? value.ToString() : null);
        }

        public MediaTypeHeaderValue ContentType
        {
            get => MediaTypeHeaderValue.TryParse(GetSingleHeader("Content-Type"), out var v) ? v : null;
            set => SetSingleHeader("Content-Type", value != null ? value.ToString() : null);
        }

        public DateTimeOffset? Expires
        {
            get => HeaderParsing.TryParseHttpDate(GetSingleHeader("Expires"), out var dt) ? dt : (DateTimeOffset?)null;
            set => SetSingleHeader("Expires", value.HasValue ? HeaderParsing.FormatHttpDate(value.Value) : null);
        }

        public DateTimeOffset? LastModified
        {
            get => HeaderParsing.TryParseHttpDate(GetSingleHeader("Last-Modified"), out var dt) ? dt : (DateTimeOffset?)null;
            set => SetSingleHeader("Last-Modified", value.HasValue ? HeaderParsing.FormatHttpDate(value.Value) : null);
        }
    }
}
