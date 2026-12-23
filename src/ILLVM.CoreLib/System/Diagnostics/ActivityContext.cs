// ActivityContext.cs
#nullable enable

namespace System.Diagnostics
{
    /// <summary>Flags that describe the trace state of an <see cref="Activity"/>.</summary>
    [Flags]
    public enum ActivityTraceFlags
    {
        None = 0,
        Recorded = 1,
        RandomTraceId = 2
    }

    /// <summary>
    /// Represents the W3C Trace Context carried by an incoming traceparent header
    /// (aligned with .NET 11 System.Diagnostics.ActivityContext).
    /// </summary>
    public readonly struct ActivityContext : IEquatable<ActivityContext>
    {
        private readonly ActivityTraceId _traceId;
        private readonly ActivitySpanId _spanId;
        private readonly ActivityTraceFlags _traceFlags;
        private readonly string? _traceState;
        private readonly bool _isRemote;

        public ActivityContext(
            ActivityTraceId traceId,
            ActivitySpanId spanId,
            ActivityTraceFlags traceFlags,
            string? traceState = null,
            bool isRemote = false)
        {
            _traceId = traceId;
            _spanId = spanId;
            _traceFlags = traceFlags;
            _traceState = traceState;
            _isRemote = isRemote;
        }

        public ActivityTraceId TraceId => _traceId;
        public ActivitySpanId SpanId => _spanId;
        public ActivityTraceFlags TraceFlags => _traceFlags;
        public string? TraceState => _traceState;
        public bool IsRemote => _isRemote;

        public static ActivityContext Parse(string traceParent, string? traceState = null)
        {
            if (!TryParse(traceParent, traceState, out ActivityContext context))
                throw new ArgumentException("The traceParent value is not in a valid W3C traceparent format.", "traceParent");
            return context;
        }

        public static bool TryParse(string traceParent, string? traceState, out ActivityContext context)
            => TryParse(traceParent, traceState, false, out context);

        public static bool TryParse(string traceParent, string? traceState, bool isRemote, out ActivityContext context)
        {
            context = default;
            if (traceParent == null) return false;

            int length = traceParent.Length;
            if (length < 55) return false;
            if (traceParent[2] != '-' || traceParent[35] != '-' || traceParent[52] != '-') return false;

            char v0 = traceParent[0];
            char v1 = traceParent[1];
            if (!IsHex(v0) || !IsHex(v1)) return false;
            char lv0 = ToLowerHex(v0);
            char lv1 = ToLowerHex(v1);
            if (lv0 == 'f' && lv1 == 'f') return false;
            bool versionZero = lv0 == '0' && lv1 == '0';
            if (versionZero && length != 55) return false;
            if (!versionZero && length > 55 && traceParent[55] != '-') return false;

            for (int i = 3; i < 35; i++)
                if (!IsHex(traceParent[i])) return false;
            for (int i = 36; i < 52; i++)
                if (!IsHex(traceParent[i])) return false;
            if (!IsHex(traceParent[53]) || !IsHex(traceParent[54])) return false;

            bool traceAllZero = true;
            for (int i = 3; i < 35; i++)
            {
                if (traceParent[i] != '0') { traceAllZero = false; break; }
            }
            if (traceAllZero) return false;

            bool spanAllZero = true;
            for (int i = 36; i < 52; i++)
            {
                if (traceParent[i] != '0') { spanAllZero = false; break; }
            }
            if (spanAllZero) return false;

            if (traceState != null)
            {
                for (int i = 0; i < traceState.Length; i++)
                {
                    char c = traceState[i];
                    if (c == '\r' || c == '\n') return false;
                }
            }

            ActivityTraceId traceId = ActivityTraceId.CreateFromString(traceParent.AsSpan(3, 32));
            ActivitySpanId spanId = ActivitySpanId.CreateFromString(traceParent.AsSpan(36, 16));
            int flags = (HexValue(traceParent[53]) << 4) | HexValue(traceParent[54]);
            context = new ActivityContext(traceId, spanId, (ActivityTraceFlags)flags, traceState, isRemote);
            return true;
        }

        private static bool IsHex(char c)
            => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');

        private static char ToLowerHex(char c)
            => (c >= 'A' && c <= 'F') ? (char)(c + 32) : c;

        private static int HexValue(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return 0;
        }

        public bool Equals(ActivityContext value)
        {
            return _isRemote == value._isRemote
                && _traceFlags == value._traceFlags
                && _traceId.Equals(value._traceId)
                && _spanId.Equals(value._spanId)
                && string.Equals(_traceState, value._traceState, StringComparison.Ordinal);
        }

        public override bool Equals(object? obj) => obj is ActivityContext other && Equals(other);

        public override int GetHashCode()
        {
            int hash = _traceId.GetHashCode();
            hash = (hash * 31) ^ _spanId.GetHashCode();
            hash = (hash * 31) ^ (int)_traceFlags;
            hash = (hash * 31) ^ (_isRemote ? 1 : 0);
            if (_traceState != null) hash = (hash * 31) ^ _traceState.GetHashCode();
            return hash;
        }

        public static bool operator ==(ActivityContext value1, ActivityContext value2) => value1.Equals(value2);
        public static bool operator !=(ActivityContext value1, ActivityContext value2) => !value1.Equals(value2);
    }
}
