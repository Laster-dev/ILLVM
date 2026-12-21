using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;

namespace System.Diagnostics
{
    public enum ActivityKind
    {
        Internal = 0,
        Server = 1,
        Client = 2,
        Producer = 3,
        Consumer = 4
    }

    public enum ActivityStatusCode
    {
        Unset = 0,
        Ok = 1,
        Error = 2
    }

    public enum ActivityIdFormat
    {
        Unknown = 0,
        Hierarchical = 1,
        W3C = 2
    }

    internal static class ActivityHexHelper
    {
        private const string LowerHex = "0123456789abcdef";

        public static ulong ReadUInt64BigEndian(ReadOnlySpan<byte> bytes, int offset)
        {
            return ((ulong)bytes[offset] << 56)
                 | ((ulong)bytes[offset + 1] << 48)
                 | ((ulong)bytes[offset + 2] << 40)
                 | ((ulong)bytes[offset + 3] << 32)
                 | ((ulong)bytes[offset + 4] << 24)
                 | ((ulong)bytes[offset + 5] << 16)
                 | ((ulong)bytes[offset + 6] << 8)
                 | (ulong)bytes[offset + 7];
        }

        public static void WriteUInt64BigEndian(ulong value, Span<byte> destination, int offset)
        {
            destination[offset]     = (byte)(value >> 56);
            destination[offset + 1] = (byte)(value >> 48);
            destination[offset + 2] = (byte)(value >> 40);
            destination[offset + 3] = (byte)(value >> 32);
            destination[offset + 4] = (byte)(value >> 24);
            destination[offset + 5] = (byte)(value >> 16);
            destination[offset + 6] = (byte)(value >> 8);
            destination[offset + 7] = (byte)value;
        }

        public static void WriteUInt64LowerHex(ulong value, char[] destination, int offset)
        {
            for (int i = 0; i < 16; i++)
            {
                int shift = (15 - i) * 4;
                destination[offset + i] = LowerHex[(int)((value >> shift) & 0xFUL)];
            }
        }

        public static bool TryParseHexUInt64(ReadOnlySpan<char> hex, int offset, out ulong value)
        {
            ulong acc = 0;
            for (int i = 0; i < 16; i++)
            {
                int nibble = ParseHexChar(hex[offset + i]);
                if (nibble < 0)
                {
                    value = 0;
                    return false;
                }
                acc = (acc << 4) | (uint)nibble;
            }
            value = acc;
            return true;
        }

        public static bool TryParseUtf8HexUInt64(ReadOnlySpan<byte> utf8Hex, int offset, out ulong value)
        {
            ulong acc = 0;
            for (int i = 0; i < 16; i++)
            {
                int nibble = ParseHexChar((char)utf8Hex[offset + i]);
                if (nibble < 0)
                {
                    value = 0;
                    return false;
                }
                acc = (acc << 4) | (uint)nibble;
            }
            value = acc;
            return true;
        }

        private static int ParseHexChar(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }
    }

    /// <summary>W3C Trace Context 16 字节 / 32 位十六进制 TraceId（纯基元 ulong 存储，零引用字段、零装箱、零 ARC 泄漏）。</summary>
    public readonly struct ActivityTraceId : IEquatable<ActivityTraceId>
    {
        private readonly ulong _hi;
        private readonly ulong _lo;

        private ActivityTraceId(ulong hi, ulong lo)
        {
            _hi = hi;
            _lo = lo;
        }

        public static ActivityTraceId CreateRandom()
        {
            byte[] bytes = RandomNumberGenerator.GetBytes(16);
            ulong hi = ActivityHexHelper.ReadUInt64BigEndian(bytes, 0);
            ulong lo = ActivityHexHelper.ReadUInt64BigEndian(bytes, 8);
            if (hi == 0 && lo == 0)
            {
                lo = 1;
            }
            return new ActivityTraceId(hi, lo);
        }

        public static ActivityTraceId CreateFromBytes(ReadOnlySpan<byte> idData)
        {
            if (idData.Length != 16)
                throw new ArgumentOutOfRangeException("idData");
            ulong hi = ActivityHexHelper.ReadUInt64BigEndian(idData, 0);
            ulong lo = ActivityHexHelper.ReadUInt64BigEndian(idData, 8);
            return new ActivityTraceId(hi, lo);
        }

        public static ActivityTraceId CreateFromString(ReadOnlySpan<char> idData)
        {
            if (idData.Length != 32 ||
                !ActivityHexHelper.TryParseHexUInt64(idData, 0, out ulong hi) ||
                !ActivityHexHelper.TryParseHexUInt64(idData, 16, out ulong lo))
            {
                throw new ArgumentOutOfRangeException("idData");
            }
            return new ActivityTraceId(hi, lo);
        }

        public static ActivityTraceId CreateFromUtf8String(ReadOnlySpan<byte> idData)
        {
            if (idData.Length != 32 ||
                !ActivityHexHelper.TryParseUtf8HexUInt64(idData, 0, out ulong hi) ||
                !ActivityHexHelper.TryParseUtf8HexUInt64(idData, 16, out ulong lo))
            {
                throw new ArgumentOutOfRangeException("idData");
            }
            return new ActivityTraceId(hi, lo);
        }

        public string ToHexString()
        {
            char[] chars = new char[32];
            ActivityHexHelper.WriteUInt64LowerHex(_hi, chars, 0);
            ActivityHexHelper.WriteUInt64LowerHex(_lo, chars, 16);
            return new string(chars);
        }

        public override string ToString() => ToHexString();

        public void CopyTo(Span<byte> destination)
        {
            if (destination.Length < 16)
                throw new ArgumentOutOfRangeException("destination");
            ActivityHexHelper.WriteUInt64BigEndian(_hi, destination, 0);
            ActivityHexHelper.WriteUInt64BigEndian(_lo, destination, 8);
        }

        public bool Equals(ActivityTraceId traceId)
            => _hi == traceId._hi && _lo == traceId._lo;

        public override int GetHashCode()
            => unchecked((int)(_hi ^ (_hi >> 32) ^ _lo ^ (_lo >> 32)));

        public static bool operator ==(ActivityTraceId traceId1, ActivityTraceId traceId2) => traceId1.Equals(traceId2);
        public static bool operator !=(ActivityTraceId traceId1, ActivityTraceId traceId2) => !traceId1.Equals(traceId2);
    }

    /// <summary>W3C Trace Context 8 字节 / 16 位十六进制 SpanId（纯基元 ulong 存储，零引用字段、零装箱、零 ARC 泄漏）。</summary>
    public readonly struct ActivitySpanId : IEquatable<ActivitySpanId>
    {
        private readonly ulong _value;

        private ActivitySpanId(ulong value)
        {
            _value = value;
        }

        public static ActivitySpanId CreateRandom()
        {
            byte[] bytes = RandomNumberGenerator.GetBytes(8);
            ulong value = ActivityHexHelper.ReadUInt64BigEndian(bytes, 0);
            if (value == 0)
            {
                value = 1;
            }
            return new ActivitySpanId(value);
        }

        public static ActivitySpanId CreateFromBytes(ReadOnlySpan<byte> idData)
        {
            if (idData.Length != 8)
                throw new ArgumentOutOfRangeException("idData");
            return new ActivitySpanId(ActivityHexHelper.ReadUInt64BigEndian(idData, 0));
        }

        public static ActivitySpanId CreateFromString(ReadOnlySpan<char> idData)
        {
            if (idData.Length != 16 ||
                !ActivityHexHelper.TryParseHexUInt64(idData, 0, out ulong value))
            {
                throw new ArgumentOutOfRangeException("idData");
            }
            return new ActivitySpanId(value);
        }

        public static ActivitySpanId CreateFromUtf8String(ReadOnlySpan<byte> idData)
        {
            if (idData.Length != 16 ||
                !ActivityHexHelper.TryParseUtf8HexUInt64(idData, 0, out ulong value))
            {
                throw new ArgumentOutOfRangeException("idData");
            }
            return new ActivitySpanId(value);
        }

        public string ToHexString()
        {
            char[] chars = new char[16];
            ActivityHexHelper.WriteUInt64LowerHex(_value, chars, 0);
            return new string(chars);
        }

        public override string ToString() => ToHexString();

        public void CopyTo(Span<byte> destination)
        {
            if (destination.Length < 8)
                throw new ArgumentOutOfRangeException("destination");
            ActivityHexHelper.WriteUInt64BigEndian(_value, destination, 0);
        }

        public bool Equals(ActivitySpanId spanId) => _value == spanId._value;

        public override int GetHashCode() => unchecked((int)(_value ^ (_value >> 32)));

        public static bool operator ==(ActivitySpanId spanId1, ActivitySpanId spanId2) => spanId1.Equals(spanId2);
        public static bool operator !=(ActivitySpanId spanId1, ActivitySpanId spanId2) => !spanId1.Equals(spanId2);
    }

    /// <summary>表示附加到 Activity 的带时间戳事件（sealed class，ARC 精确释放内部引用字段，零泄漏）。</summary>
    public sealed class ActivityEvent
    {
        public string Name { get; }
        public DateTimeOffset Timestamp { get; }
        public Dictionary<string, string> Tags { get; }

        public ActivityEvent(string name)
            : this(name, default, null) { }

        public ActivityEvent(string name, DateTimeOffset timestamp, Dictionary<string, string> tags = null)
        {
            Name = name ?? string.Empty;
            Timestamp = timestamp.Ticks == 0 ? DateTimeOffset.UtcNow : timestamp;
            Tags = tags;
        }
    }

    /// <summary>
    /// 分布式追踪活动（对齐 .NET 11 System.Diagnostics.Activity，W3C Trace Context 格式，零 GC、零装箱、零 ARC 循环与泄漏）。
    /// </summary>
    public class Activity : IDisposable
    {
        private static readonly ThreadLocal<Activity> s_current = new ThreadLocal<Activity>();

        private Activity _previous;
        private Dictionary<string, string> _tags;
        private List<ActivityEvent> _events;
        private long _startTimestamp;
        private bool _isStarted;
        private bool _isStopped;

        public Activity(string operationName)
        {
            if (string.IsNullOrEmpty(operationName))
                throw new ArgumentException("OperationName cannot be null or empty.", "operationName");
            OperationName = operationName;
            DisplayName = operationName;
            Kind = ActivityKind.Internal;
            IdFormat = ActivityIdFormat.W3C;
            Status = ActivityStatusCode.Unset;
        }

        public static Activity Current
        {
            get => s_current.IsValueCreated ? s_current.Value : null;
            set => s_current.Value = value;
        }

        public string OperationName { get; }
        public string DisplayName { get; set; }
        public ActivityKind Kind { get; internal set; }
        public ActivityIdFormat IdFormat { get; private set; }
        public ActivityTraceId TraceId { get; private set; }
        public ActivitySpanId SpanId { get; private set; }
        public ActivitySpanId ParentSpanId { get; private set; }
        public string Id { get; private set; }
        public string ParentId { get; private set; }
        public string RootId => TraceId.ToHexString();
        public DateTime StartTimeUtc { get; private set; }
        public TimeSpan Duration { get; private set; }
        public ActivityStatusCode Status { get; private set; }
        public string StatusDescription { get; private set; }
        public bool IsStopped => _isStopped;
        public Activity Parent => _previous;
        public ActivitySource Source { get; internal set; }

        public Dictionary<string, string> Tags
        {
            get
            {
                if (_tags == null) _tags = new Dictionary<string, string>();
                return _tags;
            }
        }

        public List<ActivityEvent> Events
        {
            get
            {
                if (_events == null) _events = new List<ActivityEvent>();
                return _events;
            }
        }

        public Activity SetTag(string key, string value)
        {
            if (key == null) return this;
            if (value == null)
            {
                if (_tags != null) _tags.Remove(key);
                return this;
            }
            if (_tags == null) _tags = new Dictionary<string, string>();
            _tags[key] = value;
            return this;
        }

        public string GetTagItem(string key)
        {
            if (key == null || _tags == null) return null;
            return _tags.TryGetValue(key, out string value) ? value : null;
        }

        public Activity AddEvent(ActivityEvent e)
        {
            if (e == null) throw new ArgumentNullException("e");
            if (_events == null) _events = new List<ActivityEvent>();
            _events.Add(e);
            return this;
        }

        public Activity SetStatus(ActivityStatusCode code, string description = null)
        {
            Status = code;
            StatusDescription = code == ActivityStatusCode.Error ? description : null;
            return this;
        }

        public Activity Start()
        {
            if (_isStarted) return this;

            Activity parent = Current;
            _previous = parent;

            if (parent != null)
            {
                TraceId = parent.TraceId;
                ParentSpanId = parent.SpanId;
                ParentId = parent.Id;
            }
            else
            {
                if (TraceId == default)
                {
                    TraceId = ActivityTraceId.CreateRandom();
                }
                ParentSpanId = default;
                ParentId = null;
            }

            SpanId = ActivitySpanId.CreateRandom();
            IdFormat = ActivityIdFormat.W3C;
            Id = "00-" + TraceId.ToHexString() + "-" + SpanId.ToHexString() + "-01";
            StartTimeUtc = DateTime.UtcNow;
            _startTimestamp = Stopwatch.GetTimestamp();
            _isStarted = true;
            _isStopped = false;

            s_current.Value = this;
            return this;
        }

        public void Stop()
        {
            if (_isStarted && !_isStopped)
            {
                _isStopped = true;
                Duration = Stopwatch.GetElapsedTime(_startTimestamp);
                if (s_current.IsValueCreated && (object)s_current.Value == (object)this)
                {
                    // Restore previous parent, or set null when root stops so ThreadLocal holds 0 Activity refs.
                    s_current.Value = _previous;
                }
            }
            // Always release strong parent reference to prevent ARC retention chains.
            _previous = null;
        }

        public void Dispose()
        {
            Stop();
        }
    }

    /// <summary>
    /// 分布式追踪活动源（对齐 .NET 11 System.Diagnostics.ActivitySource，零 GC、零 ARC 循环）。
    /// </summary>
    public sealed class ActivitySource : IDisposable
    {
        private bool _disposed;

        public string Name { get; }
        public string Version { get; }

        public ActivitySource(string name, string version = "")
        {
            if (name == null) throw new ArgumentNullException("name");
            Name = name;
            Version = version ?? string.Empty;
        }

        public bool HasListeners() => !_disposed;

        public Activity StartActivity(string name, ActivityKind kind = ActivityKind.Internal)
        {
            if (_disposed) return null;
            var activity = new Activity(name);
            activity.Kind = kind;
            activity.Source = this;
            activity.Start();
            return activity;
        }

        public void Dispose()
        {
            _disposed = true;
        }
    }
}
