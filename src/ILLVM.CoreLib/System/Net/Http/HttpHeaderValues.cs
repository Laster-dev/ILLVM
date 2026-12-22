using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace System.Net.Http.Headers
{
    internal static class HeaderParsing
    {
        internal static bool IsNullOrWhiteSpace(string s) => string.IsNullOrWhiteSpace(s);

        internal static string Unquote(string value)
        {
            if (value == null) return null;
            string t = value.Trim();
            if (t.Length >= 2 && t[0] == '"' && t[t.Length - 1] == '"')
                return t.Substring(1, t.Length - 2).Replace("\\\"", "\"").Replace("\\\\", "\\");
            return t;
        }

        internal static string QuoteIfNeeded(string value)
        {
            if (value == null) return string.Empty;
            if (value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"')
                return value;
            bool needQuote = value.Length == 0;
            for (int i = 0; !needQuote && i < value.Length; i++)
            {
                char c = value[i];
                if (c <= ' ' || c == '"' || c == ';' || c == ',' || c == '=' || c == '\\' || c == '(' || c == ')')
                    needQuote = true;
            }
            if (!needQuote) return value;
            return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }

        internal static string FormatDouble(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        internal static bool TryParseDouble(string text, out double value)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                value = 0;
                return false;
            }
            return double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        internal static void ParseParameters(string input, int startIndex, ICollection<NameValueHeaderValue> parameters)
        {
            if (string.IsNullOrEmpty(input) || startIndex >= input.Length) return;
            string rest = input.Substring(startIndex);
            string[] parts = SplitRespectingQuotes(rest, ';');
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i].Trim();
                if (part.Length == 0) continue;
                if (NameValueHeaderValue.TryParse(part, out NameValueHeaderValue nv))
                    parameters.Add(nv);
            }
        }

        internal static string[] SplitRespectingQuotes(string input, char delimiter)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(input)) return result.ToArray();
            bool inQuotes = false;
            int start = 0;
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                if (c == '"' && (i == 0 || input[i - 1] != '\\'))
                {
                    inQuotes = !inQuotes;
                }
                else if (c == delimiter && !inQuotes)
                {
                    result.Add(input.Substring(start, i - start));
                    start = i + 1;
                }
            }
            result.Add(input.Substring(start));
            return result.ToArray();
        }

        internal static string GetParameter(ICollection<NameValueHeaderValue> parameters, string name)
        {
            foreach (var p in parameters)
            {
                if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
                    return p.Value;
            }
            return null;
        }

        internal static void SetParameter(ICollection<NameValueHeaderValue> parameters, string name, string value)
        {
            NameValueHeaderValue existing = null;
            foreach (var p in parameters)
            {
                if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    existing = p;
                    break;
                }
            }
            if (value == null)
            {
                if (existing != null) parameters.Remove(existing);
                return;
            }
            if (existing != null) existing.Value = value;
            else parameters.Add(new NameValueHeaderValue(name, value));
        }

        internal static bool ParametersEqual(ICollection<NameValueHeaderValue> a, ICollection<NameValueHeaderValue> b)
        {
            if (a.Count != b.Count) return false;
            foreach (var pa in a)
            {
                bool found = false;
                foreach (var pb in b)
                {
                    if (pa.Equals(pb)) { found = true; break; }
                }
                if (!found) return false;
            }
            return true;
        }

        internal static void AppendParameters(StringBuilder sb, ICollection<NameValueHeaderValue> parameters)
        {
            foreach (var p in parameters)
            {
                sb.Append("; ");
                sb.Append(p.ToString());
            }
        }

        private static readonly string[] DayNames = new string[] { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };
        private static readonly string[] MonthNames = new string[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };

        internal static string FormatHttpDate(DateTimeOffset dt)
        {
            DateTime u = dt.UtcDateTime;
            string dayName = DayNames[(int)u.DayOfWeek];
            string monthName = MonthNames[u.Month - 1];
            return dayName + ", " + u.Day.ToString("00") + " " + monthName + " " + u.Year.ToString("0000") + " " +
                   u.Hour.ToString("00") + ":" + u.Minute.ToString("00") + ":" + u.Second.ToString("00") + " GMT";
        }

        internal static bool TryParseHttpDate(string input, out DateTimeOffset result)
        {
            result = default;
            if (string.IsNullOrWhiteSpace(input)) return false;
            string s = input.Trim();
            // RFC 1123: "Sun, 06 Nov 1994 08:49:37 GMT"
            int comma = s.IndexOf(',');
            string body = comma >= 0 ? s.Substring(comma + 1).Trim() : s;
            string[] parts = body.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 4 &&
                int.TryParse(parts[0], out int day) &&
                TryParseMonth(parts[1], out int month) &&
                int.TryParse(parts[2], out int year))
            {
                string[] timeParts = parts[3].Split(':');
                if (timeParts.Length == 3 &&
                    int.TryParse(timeParts[0], out int hour) &&
                    int.TryParse(timeParts[1], out int minute) &&
                    int.TryParse(timeParts[2], out int second))
                {
                    if (year >= 1 && year <= 9999 && month >= 1 && month <= 12 && day >= 1 && day <= 31 &&
                        hour >= 0 && hour <= 23 && minute >= 0 && minute <= 59 && second >= 0 && second <= 59)
                    {
                        result = new DateTimeOffset(new DateTime(year, month, day, hour, minute, second, DateTimeKind.Utc), TimeSpan.Zero);
                        return true;
                    }
                }
            }
            return false;
        }

        private static bool TryParseMonth(string m, out int month)
        {
            for (int i = 0; i < MonthNames.Length; i++)
            {
                if (string.Equals(m, MonthNames[i], StringComparison.OrdinalIgnoreCase))
                {
                    month = i + 1;
                    return true;
                }
            }
            month = 0;
            return false;
        }

        internal static bool StringEqualsIgnoreCase(string a, string b)
            => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        internal static int IgnoreCaseHash(string s)
            => s == null ? 0 : s.ToUpperInvariant().GetHashCode();
    }

    public readonly struct HeaderStringValues : IEnumerable<string>
    {
        private readonly string[] _values;

        internal HeaderStringValues(string[] values)
        {
            _values = values ?? Array.Empty<string>();
        }

        internal HeaderStringValues(string single)
        {
            _values = single != null ? new string[] { single } : Array.Empty<string>();
        }

        public int Count => _values != null ? _values.Length : 0;

        public Enumerator GetEnumerator() => new Enumerator(_values);

        IEnumerator<string> IEnumerable<string>.GetEnumerator()
        {
            var list = new List<string>(Count);
            if (_values != null)
            {
                for (int i = 0; i < _values.Length; i++) list.Add(_values[i]);
            }
            return list.GetEnumerator();
        }

        public override string ToString()
        {
            if (_values == null || _values.Length == 0) return string.Empty;
            if (_values.Length == 1) return _values[0];
            var sb = new StringBuilder();
            for (int i = 0; i < _values.Length; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(_values[i]);
            }
            return sb.ToString();
        }

        public struct Enumerator : IEnumerator<string>
        {
            private readonly string[] _values;
            private int _index;

            internal Enumerator(string[] values)
            {
                _values = values;
                _index = -1;
            }

            public string Current => _values[_index];

            public bool MoveNext()
            {
                if (_values == null) return false;
                int next = _index + 1;
                if (next < _values.Length)
                {
                    _index = next;
                    return true;
                }
                return false;
            }

            public void Reset() => _index = -1;
            public void Dispose() { }
        }
    }

    public readonly struct HttpHeadersNonValidated : IEnumerable<KeyValuePair<string, HeaderStringValues>>
    {
        private readonly HttpHeaders _headers;

        internal HttpHeadersNonValidated(HttpHeaders headers)
        {
            _headers = headers;
        }

        public int Count => _headers != null ? _headers.HeaderCount : 0;

        public HeaderStringValues this[string headerName]
        {
            get
            {
                if (TryGetValues(headerName, out HeaderStringValues values)) return values;
                throw new InvalidOperationException("Header not found: " + headerName);
            }
        }

        public bool Contains(string headerName) => _headers != null && _headers.Contains(headerName);

        public bool TryGetValues(string headerName, out HeaderStringValues values)
        {
            if (_headers != null && _headers.TryGetRawValues(headerName, out string[] raw))
            {
                values = new HeaderStringValues(raw);
                return true;
            }
            values = default;
            return false;
        }

        public Enumerator GetEnumerator() => new Enumerator(_headers);

        IEnumerator<KeyValuePair<string, HeaderStringValues>> IEnumerable<KeyValuePair<string, HeaderStringValues>>.GetEnumerator()
        {
            var list = new List<KeyValuePair<string, HeaderStringValues>>();
            if (_headers != null)
            {
                foreach (var kv in _headers.GetRawEntries())
                    list.Add(kv);
            }
            return list.GetEnumerator();
        }

        public struct Enumerator : IEnumerator<KeyValuePair<string, HeaderStringValues>>
        {
            private readonly List<KeyValuePair<string, HeaderStringValues>> _entries;
            private int _index;

            internal Enumerator(HttpHeaders headers)
            {
                _entries = headers != null ? headers.GetRawEntries() : new List<KeyValuePair<string, HeaderStringValues>>();
                _index = -1;
            }

            public KeyValuePair<string, HeaderStringValues> Current => _entries[_index];

            public bool MoveNext()
            {
                int next = _index + 1;
                if (next < _entries.Count)
                {
                    _index = next;
                    return true;
                }
                return false;
            }

            public void Reset() => _index = -1;
            public void Dispose() { }
        }
    }

    public sealed class HttpHeaderValueCollection<T> : ICollection<T> where T : class
    {
        private readonly string _headerName;
        private readonly HttpHeaders _store;
        private readonly List<T> _items = new List<T>();
        private readonly Func<string, T> _parser;

        internal HttpHeaderValueCollection(string headerName, HttpHeaders store, Func<string, T> parser = null)
        {
            _headerName = headerName;
            _store = store;
            _parser = parser;
        }

        public int Count => _items.Count;
        public bool IsReadOnly => false;

        public void Add(T item)
        {
            if (item == null) throw new ArgumentNullException("item");
            _items.Add(item);
            SyncToStore();
        }

        public void ParseAdd(string input)
        {
            if (!TryParseAdd(input))
                throw new FormatException("The format of value '" + (input ?? string.Empty) + "' is invalid.");
        }

        public bool TryParseAdd(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return false;
            if (typeof(T) == typeof(string))
            {
                _items.Add((T)(object)input.Trim());
                SyncToStore();
                return true;
            }
            if (_parser != null)
            {
                T parsed = _parser(input);
                if (parsed != null)
                {
                    _items.Add(parsed);
                    SyncToStore();
                    return true;
                }
            }
            return false;
        }

        public void Clear()
        {
            _items.Clear();
            SyncToStore();
        }

        public bool Contains(T item) => _items.Contains(item);

        public void CopyTo(T[] array, int arrayIndex) => _items.CopyTo(array, arrayIndex);

        public bool Remove(T item)
        {
            bool removed = _items.Remove(item);
            if (removed) SyncToStore();
            return removed;
        }

        public IEnumerator<T> GetEnumerator() => _items.GetEnumerator();

        public override string ToString()
        {
            if (_items.Count == 0) return string.Empty;
            var sb = new StringBuilder();
            for (int i = 0; i < _items.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(_items[i].ToString());
            }
            return sb.ToString();
        }

        internal void AddParsedFromStore(string rawValue)
        {
            if (string.IsNullOrEmpty(rawValue)) return;
            string[] parts = HeaderParsing.SplitRespectingQuotes(rawValue, ',');
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i].Trim();
                if (p.Length == 0) continue;
                TryParseAdd(p);
            }
        }

        private void SyncToStore()
        {
            if (_store == null) return;
            _store.Remove(_headerName);
            if (_items.Count > 0)
            {
                for (int i = 0; i < _items.Count; i++)
                    _store.AddRaw(_headerName, _items[i].ToString());
            }
        }
    }

    public class NameValueHeaderValue
    {
        public string Name { get; }
        public string Value { get; set; }

        public NameValueHeaderValue(string name) : this(name, null) { }

        public NameValueHeaderValue(string name, string value)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Name cannot be empty.", "name");
            Name = name.Trim();
            Value = value;
        }

        public override string ToString()
        {
            if (string.IsNullOrEmpty(Value)) return Name;
            return Name + "=" + Value;
        }

        public override bool Equals(object obj)
        {
            if (!(obj is NameValueHeaderValue other)) return false;
            if (!HeaderParsing.StringEqualsIgnoreCase(Name, other.Name)) return false;
            if (string.IsNullOrEmpty(Value)) return string.IsNullOrEmpty(other.Value);
            return string.Equals(Value, other.Value, StringComparison.Ordinal);
        }

        public override int GetHashCode()
        {
            int h = HeaderParsing.IgnoreCaseHash(Name);
            if (!string.IsNullOrEmpty(Value)) h ^= Value.GetHashCode();
            return h;
        }

        public static NameValueHeaderValue Parse(string input)
        {
            if (!TryParse(input, out NameValueHeaderValue parsed))
                throw new FormatException("Invalid NameValueHeaderValue: " + input);
            return parsed;
        }

        public static bool TryParse(string input, out NameValueHeaderValue parsedValue)
        {
            parsedValue = null;
            if (string.IsNullOrWhiteSpace(input)) return false;
            string s = input.Trim();
            int eq = s.IndexOf('=');
            if (eq < 0)
            {
                parsedValue = new NameValueHeaderValue(s);
                return true;
            }
            if (eq == 0) return false;
            string name = s.Substring(0, eq).Trim();
            string val = s.Substring(eq + 1).Trim();
            if (name.Length == 0) return false;
            parsedValue = new NameValueHeaderValue(name, val);
            return true;
        }
    }

    public class NameValueWithParametersHeaderValue : NameValueHeaderValue
    {
        private readonly List<NameValueHeaderValue> _parameters = new List<NameValueHeaderValue>();

        public ICollection<NameValueHeaderValue> Parameters => _parameters;

        public NameValueWithParametersHeaderValue(string name) : base(name) { }
        public NameValueWithParametersHeaderValue(string name, string value) : base(name, value) { }

        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.Append(base.ToString());
            HeaderParsing.AppendParameters(sb, _parameters);
            return sb.ToString();
        }

        public override bool Equals(object obj)
        {
            if (!(obj is NameValueWithParametersHeaderValue other)) return false;
            return base.Equals(other) && HeaderParsing.ParametersEqual(_parameters, other._parameters);
        }

        public override int GetHashCode()
        {
            int h = base.GetHashCode();
            for (int i = 0; i < _parameters.Count; i++) h ^= _parameters[i].GetHashCode();
            return h;
        }

        public new static NameValueWithParametersHeaderValue Parse(string input)
        {
            if (!TryParse(input, out NameValueWithParametersHeaderValue parsed))
                throw new FormatException("Invalid NameValueWithParametersHeaderValue: " + input);
            return parsed;
        }

        public static bool TryParse(string input, out NameValueWithParametersHeaderValue parsedValue)
        {
            parsedValue = null;
            if (string.IsNullOrWhiteSpace(input)) return false;
            string s = input.Trim();
            int semi = s.IndexOf(';');
            string main = semi >= 0 ? s.Substring(0, semi).Trim() : s;
            if (!NameValueHeaderValue.TryParse(main, out NameValueHeaderValue baseVal)) return false;
            var result = new NameValueWithParametersHeaderValue(baseVal.Name, baseVal.Value);
            if (semi >= 0) HeaderParsing.ParseParameters(s, semi + 1, result._parameters);
            parsedValue = result;
            return true;
        }
    }

    public class MediaTypeHeaderValue
    {
        private string _mediaType;
        private readonly List<NameValueHeaderValue> _parameters = new List<NameValueHeaderValue>();

        public string MediaType
        {
            get => _mediaType;
            set
            {
                if (string.IsNullOrWhiteSpace(value))
                    throw new ArgumentException("MediaType cannot be empty.", "value");
                _mediaType = value.Trim();
            }
        }

        public string CharSet
        {
            get => HeaderParsing.GetParameter(_parameters, "charset");
            set => HeaderParsing.SetParameter(_parameters, "charset", value);
        }

        public ICollection<NameValueHeaderValue> Parameters => _parameters;

        public MediaTypeHeaderValue(string mediaType)
        {
            MediaType = mediaType;
        }

        public MediaTypeHeaderValue(string mediaType, string charSet) : this(mediaType)
        {
            if (charSet != null) CharSet = charSet;
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.Append(_mediaType);
            HeaderParsing.AppendParameters(sb, _parameters);
            return sb.ToString();
        }

        public override bool Equals(object obj)
        {
            if (!(obj is MediaTypeHeaderValue other)) return false;
            return HeaderParsing.StringEqualsIgnoreCase(_mediaType, other._mediaType) &&
                   HeaderParsing.ParametersEqual(_parameters, other._parameters);
        }

        public override int GetHashCode()
        {
            int h = HeaderParsing.IgnoreCaseHash(_mediaType);
            for (int i = 0; i < _parameters.Count; i++) h ^= _parameters[i].GetHashCode();
            return h;
        }

        public static MediaTypeHeaderValue Parse(string input)
        {
            if (!TryParse(input, out MediaTypeHeaderValue parsed))
                throw new FormatException("Invalid MediaTypeHeaderValue: " + input);
            return parsed;
        }

        public static bool TryParse(string input, out MediaTypeHeaderValue parsedValue)
        {
            parsedValue = null;
            if (string.IsNullOrWhiteSpace(input)) return false;
            string s = input.Trim();
            int semi = s.IndexOf(';');
            string mt = (semi >= 0 ? s.Substring(0, semi) : s).Trim();
            int slash = mt.IndexOf('/');
            if (slash <= 0 || slash >= mt.Length - 1) return false;
            var result = new MediaTypeHeaderValue(mt);
            if (semi >= 0) HeaderParsing.ParseParameters(s, semi + 1, result._parameters);
            parsedValue = result;
            return true;
        }
    }

    public sealed class MediaTypeWithQualityHeaderValue : MediaTypeHeaderValue
    {
        public double? Quality
        {
            get
            {
                string q = HeaderParsing.GetParameter(Parameters, "q");
                if (HeaderParsing.TryParseDouble(q, out double val)) return val;
                return null;
            }
            set
            {
                if (value.HasValue && (value.Value < 0.0 || value.Value > 1.0))
                    throw new ArgumentOutOfRangeException("value", "Quality must be between 0.0 and 1.0.");
                HeaderParsing.SetParameter(Parameters, "q", value.HasValue ? HeaderParsing.FormatDouble(value.Value) : null);
            }
        }

        public MediaTypeWithQualityHeaderValue(string mediaType) : base(mediaType) { }

        public MediaTypeWithQualityHeaderValue(string mediaType, double quality) : base(mediaType)
        {
            Quality = quality;
        }

        public new static MediaTypeWithQualityHeaderValue Parse(string input)
        {
            if (!TryParse(input, out MediaTypeWithQualityHeaderValue parsed))
                throw new FormatException("Invalid MediaTypeWithQualityHeaderValue: " + input);
            return parsed;
        }

        public static bool TryParse(string input, out MediaTypeWithQualityHeaderValue parsedValue)
        {
            parsedValue = null;
            if (!MediaTypeHeaderValue.TryParse(input, out MediaTypeHeaderValue baseVal)) return false;
            var result = new MediaTypeWithQualityHeaderValue(baseVal.MediaType);
            foreach (var p in baseVal.Parameters) result.Parameters.Add(p);
            parsedValue = result;
            return true;
        }
    }

    public class AuthenticationHeaderValue
    {
        public string Scheme { get; }
        public string Parameter { get; }

        public AuthenticationHeaderValue(string scheme) : this(scheme, null) { }

        public AuthenticationHeaderValue(string scheme, string parameter)
        {
            if (string.IsNullOrWhiteSpace(scheme))
                throw new ArgumentException("Scheme cannot be empty.", "scheme");
            Scheme = scheme.Trim();
            Parameter = parameter;
        }

        public override string ToString()
        {
            if (string.IsNullOrEmpty(Parameter)) return Scheme;
            return Scheme + " " + Parameter;
        }

        public override bool Equals(object obj)
        {
            if (!(obj is AuthenticationHeaderValue other)) return false;
            if (!HeaderParsing.StringEqualsIgnoreCase(Scheme, other.Scheme)) return false;
            if (string.IsNullOrEmpty(Parameter)) return string.IsNullOrEmpty(other.Parameter);
            return string.Equals(Parameter, other.Parameter, StringComparison.Ordinal);
        }

        public override int GetHashCode()
        {
            int h = HeaderParsing.IgnoreCaseHash(Scheme);
            if (!string.IsNullOrEmpty(Parameter)) h ^= Parameter.GetHashCode();
            return h;
        }

        public static AuthenticationHeaderValue Parse(string input)
        {
            if (!TryParse(input, out AuthenticationHeaderValue parsed))
                throw new FormatException("Invalid AuthenticationHeaderValue: " + input);
            return parsed;
        }

        public static bool TryParse(string input, out AuthenticationHeaderValue parsedValue)
        {
            parsedValue = null;
            if (string.IsNullOrWhiteSpace(input)) return false;
            string s = input.Trim();
            int sp = s.IndexOf(' ');
            if (sp < 0)
            {
                parsedValue = new AuthenticationHeaderValue(s);
                return true;
            }
            string scheme = s.Substring(0, sp).Trim();
            string param = s.Substring(sp + 1).Trim();
            if (scheme.Length == 0) return false;
            parsedValue = new AuthenticationHeaderValue(scheme, param.Length > 0 ? param : null);
            return true;
        }
    }

    public class EntityTagHeaderValue
    {
        public static EntityTagHeaderValue Any { get; } = new EntityTagHeaderValue();

        public string Tag { get; }
        public bool IsWeak { get; }

        private EntityTagHeaderValue()
        {
            Tag = "*";
            IsWeak = false;
        }

        public EntityTagHeaderValue(string tag) : this(tag, false) { }

        public EntityTagHeaderValue(string tag, bool isWeak)
        {
            if (string.IsNullOrEmpty(tag))
                throw new ArgumentException("Tag cannot be null or empty.", "tag");
            Tag = tag;
            IsWeak = isWeak;
        }

        public override string ToString()
        {
            return IsWeak ? "W/" + Tag : Tag;
        }

        public override bool Equals(object obj)
        {
            if (!(obj is EntityTagHeaderValue other)) return false;
            return IsWeak == other.IsWeak && string.Equals(Tag, other.Tag, StringComparison.Ordinal);
        }

        public override int GetHashCode()
        {
            return Tag.GetHashCode() ^ (IsWeak ? 1 : 0);
        }

        public static EntityTagHeaderValue Parse(string input)
        {
            if (!TryParse(input, out EntityTagHeaderValue parsed))
                throw new FormatException("Invalid EntityTagHeaderValue: " + input);
            return parsed;
        }

        public static bool TryParse(string input, out EntityTagHeaderValue parsedValue)
        {
            parsedValue = null;
            if (string.IsNullOrWhiteSpace(input)) return false;
            string s = input.Trim();
            if (s == "*")
            {
                parsedValue = Any;
                return true;
            }
            bool weak = false;
            if (s.StartsWith("W/", StringComparison.Ordinal))
            {
                weak = true;
                s = s.Substring(2).Trim();
            }
            if (s.Length >= 2 && s[0] == '"' && s[s.Length - 1] == '"')
            {
                parsedValue = new EntityTagHeaderValue(s, weak);
                return true;
            }
            return false;
        }
    }

    public class ProductHeaderValue
    {
        public string Name { get; }
        public string Version { get; }

        public ProductHeaderValue(string name) : this(name, null) { }

        public ProductHeaderValue(string name, string version)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Name cannot be empty.", "name");
            Name = name.Trim();
            Version = version;
        }

        public override string ToString()
        {
            if (string.IsNullOrEmpty(Version)) return Name;
            return Name + "/" + Version;
        }

        public override bool Equals(object obj)
        {
            if (!(obj is ProductHeaderValue other)) return false;
            return HeaderParsing.StringEqualsIgnoreCase(Name, other.Name) &&
                   HeaderParsing.StringEqualsIgnoreCase(Version, other.Version);
        }

        public override int GetHashCode()
        {
            int h = HeaderParsing.IgnoreCaseHash(Name);
            if (!string.IsNullOrEmpty(Version)) h ^= HeaderParsing.IgnoreCaseHash(Version);
            return h;
        }

        public static ProductHeaderValue Parse(string input)
        {
            if (!TryParse(input, out ProductHeaderValue parsed))
                throw new FormatException("Invalid ProductHeaderValue: " + input);
            return parsed;
        }

        public static bool TryParse(string input, out ProductHeaderValue parsedValue)
        {
            parsedValue = null;
            if (string.IsNullOrWhiteSpace(input)) return false;
            string s = input.Trim();
            int slash = s.IndexOf('/');
            if (slash < 0)
            {
                parsedValue = new ProductHeaderValue(s);
                return true;
            }
            if (slash == 0 || slash == s.Length - 1) return false;
            parsedValue = new ProductHeaderValue(s.Substring(0, slash).Trim(), s.Substring(slash + 1).Trim());
            return true;
        }
    }

    public class ProductInfoHeaderValue
    {
        public ProductHeaderValue Product { get; }
        public string Comment { get; }

        public ProductInfoHeaderValue(ProductHeaderValue product)
        {
            if (product == null) throw new ArgumentNullException("product");
            Product = product;
        }

        public ProductInfoHeaderValue(string productName, string productVersion)
            : this(new ProductHeaderValue(productName, productVersion)) { }

        public ProductInfoHeaderValue(string comment)
        {
            if (string.IsNullOrWhiteSpace(comment))
                throw new ArgumentException("Comment cannot be empty.", "comment");
            Comment = comment.Trim();
        }

        public override string ToString()
        {
            return Product != null ? Product.ToString() : Comment;
        }

        public override bool Equals(object obj)
        {
            if (!(obj is ProductInfoHeaderValue other)) return false;
            if (Product != null) return Product.Equals(other.Product);
            return string.Equals(Comment, other.Comment, StringComparison.Ordinal);
        }

        public override int GetHashCode()
        {
            return Product != null ? Product.GetHashCode() : (Comment != null ? Comment.GetHashCode() : 0);
        }

        public static ProductInfoHeaderValue Parse(string input)
        {
            if (!TryParse(input, out ProductInfoHeaderValue parsed))
                throw new FormatException("Invalid ProductInfoHeaderValue: " + input);
            return parsed;
        }

        public static bool TryParse(string input, out ProductInfoHeaderValue parsedValue)
        {
            parsedValue = null;
            if (string.IsNullOrWhiteSpace(input)) return false;
            string s = input.Trim();
            if (s[0] == '(' && s[s.Length - 1] == ')')
            {
                parsedValue = new ProductInfoHeaderValue(s);
                return true;
            }
            if (ProductHeaderValue.TryParse(s, out ProductHeaderValue prod))
            {
                parsedValue = new ProductInfoHeaderValue(prod);
                return true;
            }
            return false;
        }
    }

    public class StringWithQualityHeaderValue
    {
        public string Value { get; }
        public double? Quality { get; }

        public StringWithQualityHeaderValue(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Value cannot be empty.", "value");
            Value = value.Trim();
        }

        public StringWithQualityHeaderValue(string value, double quality) : this(value)
        {
            if (quality < 0.0 || quality > 1.0)
                throw new ArgumentOutOfRangeException("quality", "Quality must be between 0.0 and 1.0.");
            Quality = quality;
        }

        public override string ToString()
        {
            if (Quality.HasValue)
                return Value + "; q=" + HeaderParsing.FormatDouble(Quality.Value);
            return Value;
        }

        public override bool Equals(object obj)
        {
            if (!(obj is StringWithQualityHeaderValue other)) return false;
            return HeaderParsing.StringEqualsIgnoreCase(Value, other.Value) && Quality == other.Quality;
        }

        public override int GetHashCode()
        {
            int h = HeaderParsing.IgnoreCaseHash(Value);
            if (Quality.HasValue) h ^= Quality.Value.GetHashCode();
            return h;
        }

        public static StringWithQualityHeaderValue Parse(string input)
        {
            if (!TryParse(input, out StringWithQualityHeaderValue parsed))
                throw new FormatException("Invalid StringWithQualityHeaderValue: " + input);
            return parsed;
        }

        public static bool TryParse(string input, out StringWithQualityHeaderValue parsedValue)
        {
            parsedValue = null;
            if (string.IsNullOrWhiteSpace(input)) return false;
            string s = input.Trim();
            int semi = s.IndexOf(';');
            if (semi < 0)
            {
                parsedValue = new StringWithQualityHeaderValue(s);
                return true;
            }
            string val = s.Substring(0, semi).Trim();
            if (val.Length == 0) return false;
            var parms = new List<NameValueHeaderValue>();
            HeaderParsing.ParseParameters(s, semi + 1, parms);
            string qStr = HeaderParsing.GetParameter(parms, "q");
            if (qStr != null)
            {
                if (!HeaderParsing.TryParseDouble(qStr, out double q) || q < 0.0 || q > 1.0)
                    return false;
                parsedValue = new StringWithQualityHeaderValue(val, q);
                return true;
            }
            parsedValue = new StringWithQualityHeaderValue(val);
            return true;
        }
    }

    public class TransferCodingHeaderValue
    {
        private readonly List<NameValueHeaderValue> _parameters = new List<NameValueHeaderValue>();

        public string Value { get; }
        public ICollection<NameValueHeaderValue> Parameters => _parameters;

        public TransferCodingHeaderValue(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Value cannot be empty.", "value");
            Value = value.Trim();
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.Append(Value);
            HeaderParsing.AppendParameters(sb, _parameters);
            return sb.ToString();
        }

        public override bool Equals(object obj)
        {
            if (!(obj is TransferCodingHeaderValue other)) return false;
            return HeaderParsing.StringEqualsIgnoreCase(Value, other.Value) &&
                   HeaderParsing.ParametersEqual(_parameters, other._parameters);
        }

        public override int GetHashCode()
        {
            int h = HeaderParsing.IgnoreCaseHash(Value);
            for (int i = 0; i < _parameters.Count; i++) h ^= _parameters[i].GetHashCode();
            return h;
        }

        public static TransferCodingHeaderValue Parse(string input)
        {
            if (!TryParse(input, out TransferCodingHeaderValue parsed))
                throw new FormatException("Invalid TransferCodingHeaderValue: " + input);
            return parsed;
        }

        public static bool TryParse(string input, out TransferCodingHeaderValue parsedValue)
        {
            parsedValue = null;
            if (string.IsNullOrWhiteSpace(input)) return false;
            string s = input.Trim();
            int semi = s.IndexOf(';');
            string val = (semi >= 0 ? s.Substring(0, semi) : s).Trim();
            if (val.Length == 0) return false;
            var result = new TransferCodingHeaderValue(val);
            if (semi >= 0) HeaderParsing.ParseParameters(s, semi + 1, result._parameters);
            parsedValue = result;
            return true;
        }
    }

    public sealed class TransferCodingWithQualityHeaderValue : TransferCodingHeaderValue
    {
        public double? Quality
        {
            get
            {
                string q = HeaderParsing.GetParameter(Parameters, "q");
                if (HeaderParsing.TryParseDouble(q, out double val)) return val;
                return null;
            }
            set
            {
                if (value.HasValue && (value.Value < 0.0 || value.Value > 1.0))
                    throw new ArgumentOutOfRangeException("value", "Quality must be between 0.0 and 1.0.");
                HeaderParsing.SetParameter(Parameters, "q", value.HasValue ? HeaderParsing.FormatDouble(value.Value) : null);
            }
        }

        public TransferCodingWithQualityHeaderValue(string value) : base(value) { }

        public TransferCodingWithQualityHeaderValue(string value, double quality) : base(value)
        {
            Quality = quality;
        }

        public new static TransferCodingWithQualityHeaderValue Parse(string input)
        {
            if (!TryParse(input, out TransferCodingWithQualityHeaderValue parsed))
                throw new FormatException("Invalid TransferCodingWithQualityHeaderValue: " + input);
            return parsed;
        }

        public static bool TryParse(string input, out TransferCodingWithQualityHeaderValue parsedValue)
        {
            parsedValue = null;
            if (!TransferCodingHeaderValue.TryParse(input, out TransferCodingHeaderValue baseVal)) return false;
            var result = new TransferCodingWithQualityHeaderValue(baseVal.Value);
            foreach (var p in baseVal.Parameters) result.Parameters.Add(p);
            parsedValue = result;
            return true;
        }
    }

    public class RangeItemHeaderValue
    {
        public long? From { get; }
        public long? To { get; }

        public RangeItemHeaderValue(long? from, long? to)
        {
            if (!from.HasValue && !to.HasValue)
                throw new ArgumentException("At least one of 'from' or 'to' must be specified.");
            if (from.HasValue && from.Value < 0)
                throw new ArgumentOutOfRangeException("from");
            if (to.HasValue && to.Value < 0)
                throw new ArgumentOutOfRangeException("to");
            if (from.HasValue && to.HasValue && from.Value > to.Value)
                throw new ArgumentOutOfRangeException("from");
            From = from;
            To = to;
        }

        public override string ToString()
        {
            if (!From.HasValue) return "-" + To.Value.ToString();
            if (!To.HasValue) return From.Value.ToString() + "-";
            return From.Value.ToString() + "-" + To.Value.ToString();
        }

        public override bool Equals(object obj)
        {
            if (!(obj is RangeItemHeaderValue other)) return false;
            return From == other.From && To == other.To;
        }

        public override int GetHashCode()
        {
            return (From.HasValue ? From.Value.GetHashCode() : 0) ^ (To.HasValue ? To.Value.GetHashCode() * 397 : 0);
        }
    }

    public class RangeHeaderValue
    {
        private string _unit = "bytes";
        private readonly List<RangeItemHeaderValue> _ranges = new List<RangeItemHeaderValue>();

        public string Unit
        {
            get => _unit;
            set
            {
                if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("Unit cannot be empty.", "value");
                _unit = value.Trim();
            }
        }

        public ICollection<RangeItemHeaderValue> Ranges => _ranges;

        public RangeHeaderValue() { }

        public RangeHeaderValue(long? from, long? to)
        {
            _ranges.Add(new RangeItemHeaderValue(from, to));
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.Append(_unit);
            sb.Append('=');
            for (int i = 0; i < _ranges.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(_ranges[i].ToString());
            }
            return sb.ToString();
        }

        public override bool Equals(object obj)
        {
            if (!(obj is RangeHeaderValue other)) return false;
            if (!HeaderParsing.StringEqualsIgnoreCase(_unit, other._unit) || _ranges.Count != other._ranges.Count) return false;
            for (int i = 0; i < _ranges.Count; i++)
                if (!_ranges[i].Equals(other._ranges[i])) return false;
            return true;
        }

        public override int GetHashCode()
        {
            int h = HeaderParsing.IgnoreCaseHash(_unit);
            for (int i = 0; i < _ranges.Count; i++) h ^= _ranges[i].GetHashCode();
            return h;
        }

        public static RangeHeaderValue Parse(string input)
        {
            if (!TryParse(input, out RangeHeaderValue parsed))
                throw new FormatException("Invalid RangeHeaderValue: " + input);
            return parsed;
        }

        public static bool TryParse(string input, out RangeHeaderValue parsedValue)
        {
            parsedValue = null;
            if (string.IsNullOrWhiteSpace(input)) return false;
            string s = input.Trim();
            int eq = s.IndexOf('=');
            if (eq <= 0 || eq >= s.Length - 1) return false;
            string unit = s.Substring(0, eq).Trim();
            string[] items = s.Substring(eq + 1).Split(',');
            var result = new RangeHeaderValue { Unit = unit };
            for (int i = 0; i < items.Length; i++)
            {
                string item = items[i].Trim();
                int dash = item.IndexOf('-');
                if (dash < 0) return false;
                string fStr = item.Substring(0, dash).Trim();
                string tStr = item.Substring(dash + 1).Trim();
                long? f = null;
                long? t = null;
                if (fStr.Length > 0)
                {
                    if (!long.TryParse(fStr, out long fv) || fv < 0) return false;
                    f = fv;
                }
                if (tStr.Length > 0)
                {
                    if (!long.TryParse(tStr, out long tv) || tv < 0) return false;
                    t = tv;
                }
                if (!f.HasValue && !t.HasValue) return false;
                if (f.HasValue && t.HasValue && f.Value > t.Value) return false;
                result._ranges.Add(new RangeItemHeaderValue(f, t));
            }
            if (result._ranges.Count == 0) return false;
            parsedValue = result;
            return true;
        }
    }

    public class RangeConditionHeaderValue
    {
        public DateTimeOffset? Date { get; }
        public EntityTagHeaderValue EntityTag { get; }

        public RangeConditionHeaderValue(DateTimeOffset date)
        {
            Date = date;
        }

        public RangeConditionHeaderValue(EntityTagHeaderValue entityTag)
        {
            if (entityTag == null) throw new ArgumentNullException("entityTag");
            EntityTag = entityTag;
        }

        public RangeConditionHeaderValue(string entityTag) : this(new EntityTagHeaderValue(entityTag)) { }

        public override string ToString()
        {
            return EntityTag != null ? EntityTag.ToString() : HeaderParsing.FormatHttpDate(Date.Value);
        }

        public override bool Equals(object obj)
        {
            if (!(obj is RangeConditionHeaderValue other)) return false;
            if (EntityTag != null) return EntityTag.Equals(other.EntityTag);
            return Date == other.Date;
        }

        public override int GetHashCode()
        {
            return EntityTag != null ? EntityTag.GetHashCode() : (Date.HasValue ? Date.Value.GetHashCode() : 0);
        }

        public static RangeConditionHeaderValue Parse(string input)
        {
            if (!TryParse(input, out RangeConditionHeaderValue parsed))
                throw new FormatException("Invalid RangeConditionHeaderValue: " + input);
            return parsed;
        }

        public static bool TryParse(string input, out RangeConditionHeaderValue parsedValue)
        {
            parsedValue = null;
            if (string.IsNullOrWhiteSpace(input)) return false;
            if (EntityTagHeaderValue.TryParse(input, out EntityTagHeaderValue etag))
            {
                parsedValue = new RangeConditionHeaderValue(etag);
                return true;
            }
            if (HeaderParsing.TryParseHttpDate(input, out DateTimeOffset dt))
            {
                parsedValue = new RangeConditionHeaderValue(dt);
                return true;
            }
            return false;
        }
    }

    public class ContentRangeHeaderValue
    {
        private string _unit = "bytes";

        public string Unit
        {
            get => _unit;
            set
            {
                if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("Unit cannot be empty.", "value");
                _unit = value.Trim();
            }
        }

        public long? From { get; }
        public long? To { get; }
        public long? Length { get; }
        public bool HasLength => Length.HasValue;
        public bool HasRange => From.HasValue;

        public ContentRangeHeaderValue(long length)
        {
            if (length < 0) throw new ArgumentOutOfRangeException("length");
            Length = length;
        }

        public ContentRangeHeaderValue(long from, long to)
        {
            if (from < 0) throw new ArgumentOutOfRangeException("from");
            if (to < from) throw new ArgumentOutOfRangeException("to");
            From = from;
            To = to;
        }

        public ContentRangeHeaderValue(long from, long to, long length)
        {
            if (length < 0) throw new ArgumentOutOfRangeException("length");
            if (from < 0) throw new ArgumentOutOfRangeException("from");
            if (to < from || to >= length) throw new ArgumentOutOfRangeException("to");
            From = from;
            To = to;
            Length = length;
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.Append(_unit);
            sb.Append(' ');
            if (HasRange)
            {
                sb.Append(From.Value.ToString());
                sb.Append('-');
                sb.Append(To.Value.ToString());
            }
            else
            {
                sb.Append('*');
            }
            sb.Append('/');
            sb.Append(HasLength ? Length.Value.ToString() : "*");
            return sb.ToString();
        }

        public override bool Equals(object obj)
        {
            if (!(obj is ContentRangeHeaderValue other)) return false;
            return HeaderParsing.StringEqualsIgnoreCase(_unit, other._unit) &&
                   From == other.From && To == other.To && Length == other.Length;
        }

        public override int GetHashCode()
        {
            int h = HeaderParsing.IgnoreCaseHash(_unit);
            if (From.HasValue) h ^= From.Value.GetHashCode();
            if (To.HasValue) h ^= To.Value.GetHashCode() * 31;
            if (Length.HasValue) h ^= Length.Value.GetHashCode() * 397;
            return h;
        }

        public static ContentRangeHeaderValue Parse(string input)
        {
            if (!TryParse(input, out ContentRangeHeaderValue parsed))
                throw new FormatException("Invalid ContentRangeHeaderValue: " + input);
            return parsed;
        }

        public static bool TryParse(string input, out ContentRangeHeaderValue parsedValue)
        {
            parsedValue = null;
            if (string.IsNullOrWhiteSpace(input)) return false;
            string s = input.Trim();
            int sp = s.IndexOf(' ');
            if (sp <= 0) return false;
            string unit = s.Substring(0, sp).Trim();
            string rest = s.Substring(sp + 1).Trim();
            int slash = rest.IndexOf('/');
            if (slash <= 0 || slash >= rest.Length - 1) return false;
            string rangePart = rest.Substring(0, slash).Trim();
            string lenPart = rest.Substring(slash + 1).Trim();

            long? from = null, to = null, length = null;
            if (rangePart != "*")
            {
                int dash = rangePart.IndexOf('-');
                if (dash <= 0 || dash >= rangePart.Length - 1) return false;
                if (!long.TryParse(rangePart.Substring(0, dash).Trim(), out long f) || f < 0) return false;
                if (!long.TryParse(rangePart.Substring(dash + 1).Trim(), out long t) || t < f) return false;
                from = f;
                to = t;
            }
            if (lenPart != "*")
            {
                if (!long.TryParse(lenPart, out long l) || l < 0) return false;
                length = l;
            }

            if (from.HasValue && length.HasValue)
            {
                if (to.Value >= length.Value) return false;
                parsedValue = new ContentRangeHeaderValue(from.Value, to.Value, length.Value) { Unit = unit };
                return true;
            }
            if (from.HasValue)
            {
                parsedValue = new ContentRangeHeaderValue(from.Value, to.Value) { Unit = unit };
                return true;
            }
            if (length.HasValue)
            {
                parsedValue = new ContentRangeHeaderValue(length.Value) { Unit = unit };
                return true;
            }
            return false;
        }
    }

    public class RetryConditionHeaderValue
    {
        public DateTimeOffset? Date { get; }
        public TimeSpan? Delta { get; }

        public RetryConditionHeaderValue(DateTimeOffset date)
        {
            Date = date;
        }

        public RetryConditionHeaderValue(TimeSpan delta)
        {
            if (delta.TotalSeconds < 0) throw new ArgumentOutOfRangeException("delta");
            Delta = delta;
        }

        public override string ToString()
        {
            if (Delta.HasValue) return ((long)Delta.Value.TotalSeconds).ToString();
            return HeaderParsing.FormatHttpDate(Date.Value);
        }

        public override bool Equals(object obj)
        {
            if (!(obj is RetryConditionHeaderValue other)) return false;
            return Delta == other.Delta && Date == other.Date;
        }

        public override int GetHashCode()
        {
            return Delta.HasValue ? Delta.Value.GetHashCode() : (Date.HasValue ? Date.Value.GetHashCode() : 0);
        }

        public static RetryConditionHeaderValue Parse(string input)
        {
            if (!TryParse(input, out RetryConditionHeaderValue parsed))
                throw new FormatException("Invalid RetryConditionHeaderValue: " + input);
            return parsed;
        }

        public static bool TryParse(string input, out RetryConditionHeaderValue parsedValue)
        {
            parsedValue = null;
            if (string.IsNullOrWhiteSpace(input)) return false;
            string s = input.Trim();
            if (long.TryParse(s, out long seconds) && seconds >= 0)
            {
                parsedValue = new RetryConditionHeaderValue(TimeSpan.FromSeconds(seconds));
                return true;
            }
            if (HeaderParsing.TryParseHttpDate(s, out DateTimeOffset dt))
            {
                parsedValue = new RetryConditionHeaderValue(dt);
                return true;
            }
            return false;
        }
    }

    public class ViaHeaderValue
    {
        public string ProtocolName { get; }
        public string ProtocolVersion { get; }
        public string ReceivedBy { get; }
        public string Comment { get; }

        public ViaHeaderValue(string protocolVersion, string receivedBy)
            : this(protocolVersion, receivedBy, null, null) { }

        public ViaHeaderValue(string protocolVersion, string receivedBy, string protocolName)
            : this(protocolVersion, receivedBy, protocolName, null) { }

        public ViaHeaderValue(string protocolVersion, string receivedBy, string protocolName, string comment)
        {
            if (string.IsNullOrWhiteSpace(protocolVersion))
                throw new ArgumentException("Protocol version cannot be empty.", "protocolVersion");
            if (string.IsNullOrWhiteSpace(receivedBy))
                throw new ArgumentException("ReceivedBy cannot be empty.", "receivedBy");
            ProtocolVersion = protocolVersion.Trim();
            ReceivedBy = receivedBy.Trim();
            ProtocolName = string.IsNullOrWhiteSpace(protocolName) ? null : protocolName.Trim();
            Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(ProtocolName))
            {
                sb.Append(ProtocolName);
                sb.Append('/');
            }
            sb.Append(ProtocolVersion);
            sb.Append(' ');
            sb.Append(ReceivedBy);
            if (!string.IsNullOrEmpty(Comment))
            {
                sb.Append(' ');
                sb.Append(Comment);
            }
            return sb.ToString();
        }

        public override bool Equals(object obj)
        {
            if (!(obj is ViaHeaderValue other)) return false;
            return HeaderParsing.StringEqualsIgnoreCase(ProtocolName, other.ProtocolName) &&
                   HeaderParsing.StringEqualsIgnoreCase(ProtocolVersion, other.ProtocolVersion) &&
                   HeaderParsing.StringEqualsIgnoreCase(ReceivedBy, other.ReceivedBy) &&
                   string.Equals(Comment, other.Comment, StringComparison.Ordinal);
        }

        public override int GetHashCode()
        {
            return HeaderParsing.IgnoreCaseHash(ProtocolVersion) ^ HeaderParsing.IgnoreCaseHash(ReceivedBy);
        }

        public static ViaHeaderValue Parse(string input)
        {
            if (!TryParse(input, out ViaHeaderValue parsed))
                throw new FormatException("Invalid ViaHeaderValue: " + input);
            return parsed;
        }

        public static bool TryParse(string input, out ViaHeaderValue parsedValue)
        {
            parsedValue = null;
            if (string.IsNullOrWhiteSpace(input)) return false;
            string s = input.Trim();
            int sp = s.IndexOf(' ');
            if (sp <= 0) return false;
            string proto = s.Substring(0, sp).Trim();
            string rest = s.Substring(sp + 1).Trim();
            string protoName = null;
            string protoVer = proto;
            int slash = proto.IndexOf('/');
            if (slash > 0 && slash < proto.Length - 1)
            {
                protoName = proto.Substring(0, slash).Trim();
                protoVer = proto.Substring(slash + 1).Trim();
            }
            string comment = null;
            string receivedBy = rest;
            int paren = rest.IndexOf('(');
            if (paren > 0)
            {
                receivedBy = rest.Substring(0, paren).Trim();
                comment = rest.Substring(paren).Trim();
            }
            if (receivedBy.Length == 0) return false;
            parsedValue = new ViaHeaderValue(protoVer, receivedBy, protoName, comment);
            return true;
        }
    }

    public class WarningHeaderValue
    {
        public int Code { get; }
        public string Agent { get; }
        public string Text { get; }
        public DateTimeOffset? Date { get; }

        public WarningHeaderValue(int code, string agent, string text)
        {
            if (code < 0 || code > 999) throw new ArgumentOutOfRangeException("code");
            if (string.IsNullOrWhiteSpace(agent)) throw new ArgumentException("Agent cannot be empty.", "agent");
            if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("Text cannot be empty.", "text");
            Code = code;
            Agent = agent.Trim();
            Text = text;
        }

        public WarningHeaderValue(int code, string agent, string text, DateTimeOffset date)
            : this(code, agent, text)
        {
            Date = date;
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.Append(Code.ToString("000"));
            sb.Append(' ');
            sb.Append(Agent);
            sb.Append(' ');
            sb.Append(Text);
            if (Date.HasValue)
            {
                sb.Append(" \"");
                sb.Append(HeaderParsing.FormatHttpDate(Date.Value));
                sb.Append('"');
            }
            return sb.ToString();
        }

        public override bool Equals(object obj)
        {
            if (!(obj is WarningHeaderValue other)) return false;
            return Code == other.Code &&
                   HeaderParsing.StringEqualsIgnoreCase(Agent, other.Agent) &&
                   string.Equals(Text, other.Text, StringComparison.Ordinal) &&
                   Date == other.Date;
        }

        public override int GetHashCode()
        {
            return Code ^ HeaderParsing.IgnoreCaseHash(Agent) ^ Text.GetHashCode();
        }

        public static WarningHeaderValue Parse(string input)
        {
            if (!TryParse(input, out WarningHeaderValue parsed))
                throw new FormatException("Invalid WarningHeaderValue: " + input);
            return parsed;
        }

        public static bool TryParse(string input, out WarningHeaderValue parsedValue)
        {
            parsedValue = null;
            if (string.IsNullOrWhiteSpace(input)) return false;
            string s = input.Trim();
            int sp1 = s.IndexOf(' ');
            if (sp1 <= 0) return false;
            if (!int.TryParse(s.Substring(0, sp1), out int code) || code < 0 || code > 999) return false;
            string rest = s.Substring(sp1 + 1).Trim();
            int sp2 = rest.IndexOf(' ');
            if (sp2 <= 0) return false;
            string agent = rest.Substring(0, sp2).Trim();
            string afterAgent = rest.Substring(sp2 + 1).Trim();
            if (afterAgent.Length < 2 || afterAgent[0] != '"') return false;
            int endQuote = afterAgent.IndexOf('"', 1);
            if (endQuote < 0) return false;
            string text = afterAgent.Substring(0, endQuote + 1);
            string tail = afterAgent.Substring(endQuote + 1).Trim();
            if (tail.Length > 0)
            {
                string dateStr = HeaderParsing.Unquote(tail);
                if (!HeaderParsing.TryParseHttpDate(dateStr, out DateTimeOffset dt)) return false;
                parsedValue = new WarningHeaderValue(code, agent, text, dt);
                return true;
            }
            parsedValue = new WarningHeaderValue(code, agent, text);
            return true;
        }
    }

    public class CacheControlHeaderValue
    {
        private readonly List<string> _noCacheHeaders = new List<string>();
        private readonly List<string> _privateHeaders = new List<string>();
        private readonly List<NameValueHeaderValue> _extensions = new List<NameValueHeaderValue>();

        public bool NoCache { get; set; }
        public ICollection<string> NoCacheHeaders => _noCacheHeaders;
        public bool NoStore { get; set; }
        public TimeSpan? MaxAge { get; set; }
        public TimeSpan? SharedMaxAge { get; set; }
        public bool MaxStale { get; set; }
        public TimeSpan? MaxStaleLimit { get; set; }
        public TimeSpan? MinFresh { get; set; }
        public bool NoTransform { get; set; }
        public bool OnlyIfCached { get; set; }
        public bool Public { get; set; }
        public bool Private { get; set; }
        public ICollection<string> PrivateHeaders => _privateHeaders;
        public bool MustRevalidate { get; set; }
        public bool ProxyRevalidate { get; set; }
        public ICollection<NameValueHeaderValue> Extensions => _extensions;

        public CacheControlHeaderValue() { }

        public override string ToString()
        {
            var sb = new StringBuilder();
            void Sep() { if (sb.Length > 0) sb.Append(", "); }

            if (NoStore) { Sep(); sb.Append("no-store"); }
            if (NoTransform) { Sep(); sb.Append("no-transform"); }
            if (OnlyIfCached) { Sep(); sb.Append("only-if-cached"); }
            if (Public) { Sep(); sb.Append("public"); }
            if (MustRevalidate) { Sep(); sb.Append("must-revalidate"); }
            if (ProxyRevalidate) { Sep(); sb.Append("proxy-revalidate"); }
            if (NoCache)
            {
                Sep();
                sb.Append("no-cache");
                if (_noCacheHeaders.Count > 0)
                {
                    sb.Append("=\"");
                    for (int i = 0; i < _noCacheHeaders.Count; i++)
                    {
                        if (i > 0) sb.Append(", ");
                        sb.Append(_noCacheHeaders[i]);
                    }
                    sb.Append('"');
                }
            }
            if (MaxAge.HasValue) { Sep(); sb.Append("max-age="); sb.Append(((long)MaxAge.Value.TotalSeconds).ToString()); }
            if (SharedMaxAge.HasValue) { Sep(); sb.Append("s-maxage="); sb.Append(((long)SharedMaxAge.Value.TotalSeconds).ToString()); }
            if (MaxStale)
            {
                Sep();
                sb.Append("max-stale");
                if (MaxStaleLimit.HasValue) { sb.Append('='); sb.Append(((long)MaxStaleLimit.Value.TotalSeconds).ToString()); }
            }
            if (MinFresh.HasValue) { Sep(); sb.Append("min-fresh="); sb.Append(((long)MinFresh.Value.TotalSeconds).ToString()); }
            if (Private)
            {
                Sep();
                sb.Append("private");
                if (_privateHeaders.Count > 0)
                {
                    sb.Append("=\"");
                    for (int i = 0; i < _privateHeaders.Count; i++)
                    {
                        if (i > 0) sb.Append(", ");
                        sb.Append(_privateHeaders[i]);
                    }
                    sb.Append('"');
                }
            }
            for (int i = 0; i < _extensions.Count; i++)
            {
                Sep();
                sb.Append(_extensions[i].ToString());
            }
            return sb.ToString();
        }

        public override bool Equals(object obj)
        {
            if (!(obj is CacheControlHeaderValue other)) return false;
            return NoCache == other.NoCache && NoStore == other.NoStore &&
                   MaxAge == other.MaxAge && SharedMaxAge == other.SharedMaxAge &&
                   MaxStale == other.MaxStale && MaxStaleLimit == other.MaxStaleLimit &&
                   MinFresh == other.MinFresh && NoTransform == other.NoTransform &&
                   OnlyIfCached == other.OnlyIfCached && Public == other.Public &&
                   Private == other.Private && MustRevalidate == other.MustRevalidate &&
                   ProxyRevalidate == other.ProxyRevalidate &&
                   _noCacheHeaders.Count == other._noCacheHeaders.Count &&
                   _privateHeaders.Count == other._privateHeaders.Count &&
                   HeaderParsing.ParametersEqual(_extensions, other._extensions);
        }

        public override int GetHashCode()
        {
            return ToString().GetHashCode();
        }

        public static CacheControlHeaderValue Parse(string input)
        {
            if (!TryParse(input, out CacheControlHeaderValue parsed))
                throw new FormatException("Invalid CacheControlHeaderValue: " + input);
            return parsed;
        }

        public static bool TryParse(string input, out CacheControlHeaderValue parsedValue)
        {
            parsedValue = null;
            if (string.IsNullOrWhiteSpace(input)) return false;
            var result = new CacheControlHeaderValue();
            string[] parts = HeaderParsing.SplitRespectingQuotes(input, ',');
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i].Trim();
                if (part.Length == 0) continue;
                int eq = part.IndexOf('=');
                string key = (eq >= 0 ? part.Substring(0, eq) : part).Trim().ToLowerInvariant();
                string val = eq >= 0 ? part.Substring(eq + 1).Trim() : null;
                switch (key)
                {
                    case "no-cache":
                        result.NoCache = true;
                        if (val != null)
                        {
                            foreach (string h in HeaderParsing.Unquote(val).Split(','))
                            {
                                string ht = h.Trim();
                                if (ht.Length > 0) result._noCacheHeaders.Add(ht);
                            }
                        }
                        break;
                    case "no-store": result.NoStore = true; break;
                    case "no-transform": result.NoTransform = true; break;
                    case "only-if-cached": result.OnlyIfCached = true; break;
                    case "public": result.Public = true; break;
                    case "must-revalidate": result.MustRevalidate = true; break;
                    case "proxy-revalidate": result.ProxyRevalidate = true; break;
                    case "private":
                        result.Private = true;
                        if (val != null)
                        {
                            foreach (string h in HeaderParsing.Unquote(val).Split(','))
                            {
                                string ht = h.Trim();
                                if (ht.Length > 0) result._privateHeaders.Add(ht);
                            }
                        }
                        break;
                    case "max-age":
                        if (val == null || !long.TryParse(val, out long ma) || ma < 0) return false;
                        result.MaxAge = TimeSpan.FromSeconds(ma);
                        break;
                    case "s-maxage":
                        if (val == null || !long.TryParse(val, out long sma) || sma < 0) return false;
                        result.SharedMaxAge = TimeSpan.FromSeconds(sma);
                        break;
                    case "max-stale":
                        result.MaxStale = true;
                        if (val != null)
                        {
                            if (!long.TryParse(val, out long ms) || ms < 0) return false;
                            result.MaxStaleLimit = TimeSpan.FromSeconds(ms);
                        }
                        break;
                    case "min-fresh":
                        if (val == null || !long.TryParse(val, out long mf) || mf < 0) return false;
                        result.MinFresh = TimeSpan.FromSeconds(mf);
                        break;
                    default:
                        result._extensions.Add(new NameValueHeaderValue(key, val));
                        break;
                }
            }
            parsedValue = result;
            return true;
        }
    }

    public class ContentDispositionHeaderValue
    {
        private string _dispositionType;
        private readonly List<NameValueHeaderValue> _parameters = new List<NameValueHeaderValue>();

        public string DispositionType
        {
            get => _dispositionType;
            set
            {
                if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("DispositionType cannot be empty.", "value");
                _dispositionType = value.Trim();
            }
        }

        public ICollection<NameValueHeaderValue> Parameters => _parameters;

        public string Name
        {
            get => HeaderParsing.Unquote(HeaderParsing.GetParameter(_parameters, "name"));
            set => HeaderParsing.SetParameter(_parameters, "name", value != null ? HeaderParsing.QuoteIfNeeded(value) : null);
        }

        public string FileName
        {
            get => HeaderParsing.Unquote(HeaderParsing.GetParameter(_parameters, "filename"));
            set => HeaderParsing.SetParameter(_parameters, "filename", value != null ? HeaderParsing.QuoteIfNeeded(value) : null);
        }

        public string FileNameStar
        {
            get => HeaderParsing.GetParameter(_parameters, "filename*");
            set => HeaderParsing.SetParameter(_parameters, "filename*", value);
        }

        public DateTimeOffset? CreationDate
        {
            get
            {
                string v = HeaderParsing.Unquote(HeaderParsing.GetParameter(_parameters, "creation-date"));
                return HeaderParsing.TryParseHttpDate(v, out DateTimeOffset dt) ? dt : (DateTimeOffset?)null;
            }
            set => HeaderParsing.SetParameter(_parameters, "creation-date", value.HasValue ? "\"" + HeaderParsing.FormatHttpDate(value.Value) + "\"" : null);
        }

        public DateTimeOffset? ModificationDate
        {
            get
            {
                string v = HeaderParsing.Unquote(HeaderParsing.GetParameter(_parameters, "modification-date"));
                return HeaderParsing.TryParseHttpDate(v, out DateTimeOffset dt) ? dt : (DateTimeOffset?)null;
            }
            set => HeaderParsing.SetParameter(_parameters, "modification-date", value.HasValue ? "\"" + HeaderParsing.FormatHttpDate(value.Value) + "\"" : null);
        }

        public DateTimeOffset? ReadDate
        {
            get
            {
                string v = HeaderParsing.Unquote(HeaderParsing.GetParameter(_parameters, "read-date"));
                return HeaderParsing.TryParseHttpDate(v, out DateTimeOffset dt) ? dt : (DateTimeOffset?)null;
            }
            set => HeaderParsing.SetParameter(_parameters, "read-date", value.HasValue ? "\"" + HeaderParsing.FormatHttpDate(value.Value) + "\"" : null);
        }

        public long? Size
        {
            get
            {
                string v = HeaderParsing.GetParameter(_parameters, "size");
                return long.TryParse(v, out long s) ? s : (long?)null;
            }
            set => HeaderParsing.SetParameter(_parameters, "size", value.HasValue ? value.Value.ToString() : null);
        }

        public ContentDispositionHeaderValue(string dispositionType)
        {
            DispositionType = dispositionType;
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.Append(_dispositionType);
            HeaderParsing.AppendParameters(sb, _parameters);
            return sb.ToString();
        }

        public override bool Equals(object obj)
        {
            if (!(obj is ContentDispositionHeaderValue other)) return false;
            return HeaderParsing.StringEqualsIgnoreCase(_dispositionType, other._dispositionType) &&
                   HeaderParsing.ParametersEqual(_parameters, other._parameters);
        }

        public override int GetHashCode()
        {
            int h = HeaderParsing.IgnoreCaseHash(_dispositionType);
            for (int i = 0; i < _parameters.Count; i++) h ^= _parameters[i].GetHashCode();
            return h;
        }

        public static ContentDispositionHeaderValue Parse(string input)
        {
            if (!TryParse(input, out ContentDispositionHeaderValue parsed))
                throw new FormatException("Invalid ContentDispositionHeaderValue: " + input);
            return parsed;
        }

        public static bool TryParse(string input, out ContentDispositionHeaderValue parsedValue)
        {
            parsedValue = null;
            if (string.IsNullOrWhiteSpace(input)) return false;
            string s = input.Trim();
            int semi = s.IndexOf(';');
            string dt = (semi >= 0 ? s.Substring(0, semi) : s).Trim();
            if (dt.Length == 0) return false;
            var result = new ContentDispositionHeaderValue(dt);
            if (semi >= 0) HeaderParsing.ParseParameters(s, semi + 1, result._parameters);
            parsedValue = result;
            return true;
        }
    }
}
