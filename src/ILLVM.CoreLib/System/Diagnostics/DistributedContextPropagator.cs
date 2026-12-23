// DistributedContextPropagator.cs
#nullable enable

using System.Collections.Generic;
using System.Text;

namespace System.Diagnostics
{
    /// <summary>
    /// Provides methods to inject and extract distributed tracing context and baggage
    /// from/to carriers (aligned with .NET 11 System.Diagnostics.DistributedContextPropagator).
    /// </summary>
    public abstract class DistributedContextPropagator
    {
        private static DistributedContextPropagator? s_current;

        public static DistributedContextPropagator Current
        {
            get
            {
                if (s_current == null) s_current = CreateDefaultPropagator();
                return s_current;
            }
            set
            {
                if (value == null) throw new ArgumentNullException("value");
                s_current = value;
            }
        }

        public delegate void PropagatorGetterCallback(object? carrier, string fieldName, out string? fieldValue, out IEnumerable<string>? fieldValues);

        public delegate void PropagatorSetterCallback(object? carrier, string fieldName, string? fieldValue);

        public abstract IReadOnlyCollection<string> Fields { get; }

        public abstract void Inject(Activity? activity, object? carrier, PropagatorSetterCallback? setter);

        public abstract void ExtractTraceIdAndState(object? carrier, PropagatorGetterCallback? getter, out string? traceId, out string? traceState);

        public abstract IEnumerable<KeyValuePair<string, string>>? ExtractBaggage(object? carrier, PropagatorGetterCallback? getter);

        public static DistributedContextPropagator CreateDefaultPropagator() => CreateW3CPropagator();

        public static DistributedContextPropagator CreateW3CPropagator() => W3CPropagator.Instance;

        public static DistributedContextPropagator CreatePassThroughPropagator() => PassThroughPropagator.Instance;

        public static DistributedContextPropagator CreateNoOutputPropagator() => NoOutputPropagator.Instance;

        public static DistributedContextPropagator CreatePreW3CPropagator() => PreW3CPropagator.Instance;

        internal static string FormatTraceParent(Activity activity)
        {
            string? id = activity.Id;
            if (!string.IsNullOrEmpty(id) && id!.Length == 55 && id.StartsWith("00-", StringComparison.Ordinal))
                return id;
            return "00-" + activity.TraceId.ToHexString() + "-" + activity.SpanId.ToHexString() + "-01";
        }

        internal static string? GetFieldValue(object? carrier, PropagatorGetterCallback? getter, string fieldName)
        {
            if (getter == null) return null;
            string? value = null;
            IEnumerable<string>? values = null;
            getter(carrier, fieldName, out value, out values);
            if (!string.IsNullOrEmpty(value)) return value;
            if (values != null)
            {
                foreach (string candidate in values)
                {
                    if (!string.IsNullOrEmpty(candidate)) return candidate;
                }
            }
            return null;
        }

        internal static void AppendFieldValues(object? carrier, PropagatorGetterCallback? getter, string fieldName, List<string> sink)
        {
            if (getter == null) return;
            string? value = null;
            IEnumerable<string>? values = null;
            getter(carrier, fieldName, out value, out values);
            if (!string.IsNullOrEmpty(value)) sink.Add(value!);
            if (values != null)
            {
                foreach (string candidate in values)
                {
                    if (!string.IsNullOrEmpty(candidate)) sink.Add(candidate);
                }
            }
        }

        internal static List<KeyValuePair<string, string>> ParseBaggageValues(List<string> headers, bool urlDecode, bool trimComponents)
        {
            var result = new List<KeyValuePair<string, string>>();
            for (int h = 0; h < headers.Count; h++)
            {
                string header = headers[h];
                int start = 0;
                while (start <= header.Length)
                {
                    int comma = header.IndexOf(',', start);
                    int end = comma < 0 ? header.Length : comma;
                    if (end > start)
                    {
                        string entry = header.Substring(start, end - start);
                        if (trimComponents) entry = entry.Trim();
                        int eq = entry.IndexOf('=');
                        if (eq > 0)
                        {
                            // Ignore optional baggage properties after the first ';'.
                            int semicolon = entry.IndexOf(';');
                            if (semicolon >= 0 && semicolon < eq) { start = end + 1; continue; }
                            string key = entry.Substring(0, eq);
                            string val = entry.Substring(eq + 1);
                            if (semicolon >= 0) val = val.Substring(0, semicolon);
                            if (trimComponents)
                            {
                                key = key.Trim();
                                val = val.Trim();
                            }
                            if (urlDecode) val = UrlDecode(val);
                            if (key.Length > 0) result.Add(new KeyValuePair<string, string>(key, val));
                        }
                    }
                    if (comma < 0) break;
                    start = comma + 1;
                }
            }
            return result;
        }

        private static string UrlDecode(string value)
        {
            if (value.IndexOf('%') < 0) return value;
            var sb = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c == '%' && i + 2 < value.Length)
                {
                    int hi = HexDigit(value[i + 1]);
                    int lo = HexDigit(value[i + 2]);
                    if (hi >= 0 && lo >= 0)
                    {
                        sb.Append((char)((hi << 4) | lo));
                        i += 2;
                        continue;
                    }
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        private static int HexDigit(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }

        private static readonly string[] s_w3cFields = { "traceparent", "tracestate", "baggage", "Correlation-Context" };
        private static readonly string[] s_legacyFields = { "traceparent", "Request-Id", "tracestate", "baggage", "Correlation-Context" };

        private sealed class W3CPropagator : DistributedContextPropagator
        {
            public static readonly W3CPropagator Instance = new W3CPropagator();

            public override IReadOnlyCollection<string> Fields => s_w3cFields;

            public override void Inject(Activity? activity, object? carrier, PropagatorSetterCallback? setter)
            {
                if (activity == null || setter == null) return;
                setter(carrier, "traceparent", FormatTraceParent(activity));
            }

            public override void ExtractTraceIdAndState(object? carrier, PropagatorGetterCallback? getter, out string? traceId, out string? traceState)
            {
                traceId = GetFieldValue(carrier, getter, "traceparent");
                traceState = GetFieldValue(carrier, getter, "tracestate");
            }

            public override IEnumerable<KeyValuePair<string, string>>? ExtractBaggage(object? carrier, PropagatorGetterCallback? getter)
            {
                var headers = new List<string>();
                AppendFieldValues(carrier, getter, "baggage", headers);
                if (headers.Count == 0)
                    AppendFieldValues(carrier, getter, "Correlation-Context", headers);
                return ParseBaggageValues(headers, true, true);
            }
        }

        private sealed class PassThroughPropagator : DistributedContextPropagator
        {
            public static readonly PassThroughPropagator Instance = new PassThroughPropagator();

            public override IReadOnlyCollection<string> Fields => s_legacyFields;

            public override void Inject(Activity? activity, object? carrier, PropagatorSetterCallback? setter)
            {
                if (activity == null || setter == null) return;
                Activity root = activity;
                while (root.Parent != null) root = root.Parent;
                setter(carrier, "traceparent", FormatTraceParent(root));
            }

            public override void ExtractTraceIdAndState(object? carrier, PropagatorGetterCallback? getter, out string? traceId, out string? traceState)
            {
                traceId = GetFieldValue(carrier, getter, "traceparent");
                if (string.IsNullOrEmpty(traceId)) traceId = GetFieldValue(carrier, getter, "Request-Id");
                traceState = GetFieldValue(carrier, getter, "tracestate");
            }

            public override IEnumerable<KeyValuePair<string, string>>? ExtractBaggage(object? carrier, PropagatorGetterCallback? getter)
            {
                var headers = new List<string>();
                AppendFieldValues(carrier, getter, "baggage", headers);
                if (headers.Count == 0)
                    AppendFieldValues(carrier, getter, "Correlation-Context", headers);
                return ParseBaggageValues(headers, true, true);
            }
        }

        private sealed class NoOutputPropagator : DistributedContextPropagator
        {
            public static readonly NoOutputPropagator Instance = new NoOutputPropagator();

            public override IReadOnlyCollection<string> Fields => s_legacyFields;

            public override void Inject(Activity? activity, object? carrier, PropagatorSetterCallback? setter)
            {
                // This propagator does not transmit any context in outbound messages.
            }

            public override void ExtractTraceIdAndState(object? carrier, PropagatorGetterCallback? getter, out string? traceId, out string? traceState)
            {
                traceId = GetFieldValue(carrier, getter, "traceparent");
                if (string.IsNullOrEmpty(traceId)) traceId = GetFieldValue(carrier, getter, "Request-Id");
                traceState = GetFieldValue(carrier, getter, "tracestate");
            }

            public override IEnumerable<KeyValuePair<string, string>>? ExtractBaggage(object? carrier, PropagatorGetterCallback? getter)
            {
                var headers = new List<string>();
                AppendFieldValues(carrier, getter, "Correlation-Context", headers);
                if (headers.Count == 0)
                    AppendFieldValues(carrier, getter, "baggage", headers);
                return ParseBaggageValues(headers, false, true);
            }
        }

        private sealed class PreW3CPropagator : DistributedContextPropagator
        {
            public static readonly PreW3CPropagator Instance = new PreW3CPropagator();

            public override IReadOnlyCollection<string> Fields => s_legacyFields;

            public override void Inject(Activity? activity, object? carrier, PropagatorSetterCallback? setter)
            {
                if (activity == null || setter == null) return;
                setter(carrier, "traceparent", FormatTraceParent(activity));
            }

            public override void ExtractTraceIdAndState(object? carrier, PropagatorGetterCallback? getter, out string? traceId, out string? traceState)
            {
                traceId = GetFieldValue(carrier, getter, "traceparent");
                if (string.IsNullOrEmpty(traceId)) traceId = GetFieldValue(carrier, getter, "Request-Id");
                traceState = GetFieldValue(carrier, getter, "tracestate");
            }

            public override IEnumerable<KeyValuePair<string, string>>? ExtractBaggage(object? carrier, PropagatorGetterCallback? getter)
            {
                var headers = new List<string>();
                AppendFieldValues(carrier, getter, "Correlation-Context", headers);
                if (headers.Count == 0)
                    AppendFieldValues(carrier, getter, "baggage", headers);
                return ParseBaggageValues(headers, false, true);
            }
        }
    }
}
