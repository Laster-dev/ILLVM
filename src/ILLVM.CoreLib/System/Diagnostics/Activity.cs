using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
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
            destination[offset] = (byte)(value >> 56);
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

        public static char ToLowerHexChar(int value)
        {
            return LowerHex[value & 0xF];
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

        public static int ParseHexChar(char c)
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

        public override bool Equals(object obj) => obj is ActivityTraceId other && Equals(other);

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

        public override bool Equals(object obj) => obj is ActivitySpanId other && Equals(other);

        public override int GetHashCode() => unchecked((int)(_value ^ (_value >> 32)));

        public static bool operator ==(ActivitySpanId spanId1, ActivitySpanId spanId2) => spanId1.Equals(spanId2);
        public static bool operator !=(ActivitySpanId spanId1, ActivitySpanId spanId2) => !spanId1.Equals(spanId2);
    }

    /// <summary>Key/value tag collection used by Activity, ActivityEvent and ActivityLink (aligned with .NET 11 ActivityTagsCollection).</summary>
    public class ActivityTagsCollection : IDictionary<string, object>, IReadOnlyCollection<KeyValuePair<string, object>>
    {
        private readonly List<KeyValuePair<string, object>> _list;

        public ActivityTagsCollection()
        {
            _list = new List<KeyValuePair<string, object>>();
        }

        public ActivityTagsCollection(IEnumerable<KeyValuePair<string, object>> list)
        {
            if (list == null) throw new ArgumentNullException("list");
            _list = new List<KeyValuePair<string, object>>();
            foreach (KeyValuePair<string, object> item in list)
            {
                _list.Add(item);
            }
        }

        public object this[string key]
        {
            get
            {
                for (int i = 0; i < _list.Count; i++)
                {
                    if (string.Equals(_list[i].Key, key, StringComparison.Ordinal))
                        return _list[i].Value;
                }
                return null;
            }
            set
            {
                if (key == null) throw new ArgumentNullException("key");
                for (int i = 0; i < _list.Count; i++)
                {
                    if (string.Equals(_list[i].Key, key, StringComparison.Ordinal))
                    {
                        if (value == null)
                            _list.RemoveAt(i);
                        else
                            _list[i] = new KeyValuePair<string, object>(key, value);
                        return;
                    }
                }
                if (value != null)
                    _list.Add(new KeyValuePair<string, object>(key, value));
            }
        }

        public ICollection<string> Keys
        {
            get
            {
                var keys = new List<string>(_list.Count);
                for (int i = 0; i < _list.Count; i++) keys.Add(_list[i].Key);
                return keys;
            }
        }

        public ICollection<object> Values
        {
            get
            {
                var values = new List<object>(_list.Count);
                for (int i = 0; i < _list.Count; i++) values.Add(_list[i].Value);
                return values;
            }
        }

        public int Count => _list.Count;

        public bool IsReadOnly => false;

        public void Add(string key, object value)
        {
            if (key == null) throw new ArgumentNullException("key");
            if (ContainsKey(key))
                throw new InvalidOperationException("An item with the same key has already been added.");
            _list.Add(new KeyValuePair<string, object>(key, value));
        }

        public void Add(KeyValuePair<string, object> item)
        {
            Add(item.Key, item.Value);
        }

        public void Clear()
        {
            _list.Clear();
        }

        public bool Contains(KeyValuePair<string, object> item)
        {
            for (int i = 0; i < _list.Count; i++)
            {
                if (string.Equals(_list[i].Key, item.Key, StringComparison.Ordinal) &&
                    EqualityComparer<object>.Default.Equals(_list[i].Value, item.Value))
                    return true;
            }
            return false;
        }

        public bool ContainsKey(string key)
        {
            for (int i = 0; i < _list.Count; i++)
            {
                if (string.Equals(_list[i].Key, key, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        public void CopyTo(KeyValuePair<string, object>[] array, int arrayIndex)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (arrayIndex < 0) throw new ArgumentOutOfRangeException("arrayIndex");
            if (array.Length - arrayIndex < _list.Count) throw new ArgumentException("Destination array is too short.", "array");
            for (int i = 0; i < _list.Count; i++) array[arrayIndex + i] = _list[i];
        }

        public bool Remove(string key)
        {
            for (int i = 0; i < _list.Count; i++)
            {
                if (string.Equals(_list[i].Key, key, StringComparison.Ordinal))
                {
                    _list.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        public bool Remove(KeyValuePair<string, object> item)
        {
            for (int i = 0; i < _list.Count; i++)
            {
                if (string.Equals(_list[i].Key, item.Key, StringComparison.Ordinal) &&
                    EqualityComparer<object>.Default.Equals(_list[i].Value, item.Value))
                {
                    _list.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        public bool TryGetValue(string key, out object value)
        {
            for (int i = 0; i < _list.Count; i++)
            {
                if (string.Equals(_list[i].Key, key, StringComparison.Ordinal))
                {
                    value = _list[i].Value;
                    return true;
                }
            }
            value = null;
            return false;
        }

        public Enumerator GetEnumerator() => new Enumerator(_list);

        IEnumerator<KeyValuePair<string, object>> IEnumerable<KeyValuePair<string, object>>.GetEnumerator() => GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        internal KeyValuePair<string, object>[] ToArrayInternal()
        {
            if (_list.Count == 0) return Array.Empty<KeyValuePair<string, object>>();
            KeyValuePair<string, object>[] result = new KeyValuePair<string, object>[_list.Count];
            for (int i = 0; i < _list.Count; i++) result[i] = _list[i];
            return result;
        }

        /// <summary>Enumerates tags in insertion order (classes avoid boxing the enumerator).</summary>
        public sealed class Enumerator : IEnumerator<KeyValuePair<string, object>>, IEnumerator
        {
            private readonly List<KeyValuePair<string, object>> _list;
            private int _index;
            private KeyValuePair<string, object> _current;

            internal Enumerator(List<KeyValuePair<string, object>> list)
            {
                _list = list;
                _index = -1;
            }

            public KeyValuePair<string, object> Current => _current;

            object IEnumerator.Current => _current;

            public bool MoveNext()
            {
                int next = _index + 1;
                if (_list != null && next < _list.Count)
                {
                    _index = next;
                    _current = _list[next];
                    return true;
                }
                _index = _list == null ? 0 : _list.Count;
                _current = default;
                return false;
            }

            public void Reset()
            {
                _index = -1;
                _current = default;
            }

            public void Dispose() { }
        }
    }

    /// <summary>Represents a timestamped event attached to an Activity (aligned with .NET 11 ActivityEvent).</summary>
    public readonly struct ActivityEvent
    {
        private readonly ActivityTagsCollection _tags;

        public string Name { get; }
        public DateTimeOffset Timestamp { get; }

        public IEnumerable<KeyValuePair<string, object>> Tags
            => _tags != null ? (IEnumerable<KeyValuePair<string, object>>)_tags.ToArrayInternal() : Array.Empty<KeyValuePair<string, object>>();

        public ActivityEvent(string name)
            : this(name, DateTimeOffset.UtcNow, (ActivityTagsCollection)null) { }

        public ActivityEvent(string name, DateTimeOffset timestamp, ActivityTagsCollection tags)
        {
            Name = name ?? string.Empty;
            Timestamp = timestamp == default ? DateTimeOffset.UtcNow : timestamp;
            _tags = tags;
        }

        internal ActivityEvent(string name, DateTimeOffset timestamp, ref TagList tags)
            : this(name, timestamp, new ActivityTagsCollection(TagList.ToArray(ref tags))) { }

        public Activity.Enumerator<KeyValuePair<string, object>> EnumerateTagObjects()
        {
            if (_tags == null) return new Activity.Enumerator<KeyValuePair<string, object>>(Array.Empty<KeyValuePair<string, object>>());
            return new Activity.Enumerator<KeyValuePair<string, object>>(_tags.ToArrayInternal());
        }
    }

    /// <summary>Represents a link to another Activity context (aligned with .NET 11 ActivityLink).</summary>
    public readonly struct ActivityLink : IEquatable<ActivityLink>
    {
        private readonly ActivityTagsCollection _tags;

        public ActivityContext Context { get; }

        public IEnumerable<KeyValuePair<string, object>> Tags
            => _tags != null ? (IEnumerable<KeyValuePair<string, object>>)_tags.ToArrayInternal() : Array.Empty<KeyValuePair<string, object>>();

        public ActivityLink(ActivityContext context, ActivityTagsCollection tags)
        {
            Context = context;
            _tags = tags;
        }

        public Activity.Enumerator<KeyValuePair<string, object>> EnumerateTagObjects()
        {
            if (_tags == null) return new Activity.Enumerator<KeyValuePair<string, object>>(Array.Empty<KeyValuePair<string, object>>());
            return new Activity.Enumerator<KeyValuePair<string, object>>(_tags.ToArrayInternal());
        }

        public bool Equals(ActivityLink value)
            => Context.Equals(value.Context) && ReferenceEquals(_tags, value._tags);

        public override bool Equals(object obj) => obj is ActivityLink other && Equals(other);

        public override int GetHashCode()
        {
            int hash = Context.GetHashCode();
            if (_tags != null) hash = (hash * 31) ^ _tags.GetHashCode();
            return hash;
        }

        public static bool operator ==(ActivityLink left, ActivityLink right) => left.Equals(right);
        public static bool operator !=(ActivityLink left, ActivityLink right) => !left.Equals(right);
    }

    /// <summary>事件参数：Activity.Current 发生变化时触发（对齐 .NET 11 ActivityChangedEventArgs）。</summary>
    public struct ActivityChangedEventArgs
    {
        public Activity Previous { get; set; }
        public Activity Current { get; set; }

        internal ActivityChangedEventArgs(Activity previous, Activity current)
        {
            Previous = previous;
            Current = current;
        }
    }

    /// <summary>
    /// 分布式追踪活动（对齐 .NET 11 System.Diagnostics.Activity，W3C Trace Context 格式，零 GC、零 ARC 循环与泄漏）。
    /// </summary>
    public class Activity : IDisposable
    {
        private static readonly ThreadLocal<Activity> s_current = new ThreadLocal<Activity>();
        private static readonly KeyValuePair<string, object>[] s_emptyTags = Array.Empty<KeyValuePair<string, object>>();
        private static readonly KeyValuePair<string, string>[] s_emptyStringTags = Array.Empty<KeyValuePair<string, string>>();

        private static ActivityIdFormat s_defaultIdFormat = ActivityIdFormat.W3C;
        private static bool s_forceDefaultIdFormat;
        private static Func<ActivityTraceId> s_traceIdGenerator;
        private static EventHandler<ActivityChangedEventArgs> s_currentChanged;

        private Activity _previous;
        private List<KeyValuePair<string, object>> _tagObjects;
        private List<ActivityEvent> _events;
        private List<ActivityLink> _links;
        private List<KeyValuePair<string, string>> _baggage;
        private Dictionary<string, object> _customProperties;

        private long _startTimestamp;
        private bool _isStarted;
        private bool _isStopped;
        private bool _hasRemoteParent;
        private bool _hasRandomizedTraceId;
        private bool _isAllDataRequested = true;
        private bool _samplingApplied;
        private bool _samplingRecorded;
        private ActivityIdFormat _idFormatOverride = ActivityIdFormat.Unknown;

        private bool _hasExplicitParentContext;
        private ActivityTraceId _parentContextTraceId;
        private ActivitySpanId _parentContextSpanId;
        private ActivityTraceFlags _parentContextFlags;
        private string _parentContextTraceState;
        private string _explicitParentId;

        private DateTime _startTimeOverride;
        private DateTime _endTimeOverride;

        public Activity(string operationName)
        {
            if (string.IsNullOrEmpty(operationName))
                throw new ArgumentException("OperationName cannot be null or empty.", "operationName");
            OperationName = operationName;
            DisplayName = operationName;
            Kind = ActivityKind.Internal;
            IdFormat = ActivityIdFormat.Unknown;
            Status = ActivityStatusCode.Unset;
            _isAllDataRequested = true;
        }

        internal Activity(string operationName, bool bypassValidation)
        {
            OperationName = operationName ?? string.Empty;
            DisplayName = OperationName;
            Kind = ActivityKind.Internal;
            IdFormat = ActivityIdFormat.Unknown;
            Status = ActivityStatusCode.Unset;
            _isAllDataRequested = true;
        }

        public static Activity Current
        {
            get => s_current.IsValueCreated ? s_current.Value : null;
            set
            {
                Activity previous = s_current.IsValueCreated ? s_current.Value : null;
                s_current.Value = value;
                if (!ReferenceEquals(previous, value))
                {
                    EventHandler<ActivityChangedEventArgs> handler = s_currentChanged;
                    if (handler != null)
                        handler(null, new ActivityChangedEventArgs(previous, value));
                }
            }
        }

        public static event EventHandler<ActivityChangedEventArgs> CurrentChanged
        {
            add => s_currentChanged = (EventHandler<ActivityChangedEventArgs>)Delegate.Combine(s_currentChanged, value);
            remove => s_currentChanged = (EventHandler<ActivityChangedEventArgs>)Delegate.Remove(s_currentChanged, value);
        }

        public static ActivityIdFormat DefaultIdFormat
        {
            get => s_defaultIdFormat;
            set => s_defaultIdFormat = value;
        }

        public static bool ForceDefaultIdFormat
        {
            get => s_forceDefaultIdFormat;
            set => s_forceDefaultIdFormat = value;
        }

        public static Func<ActivityTraceId> TraceIdGenerator
        {
            get => s_traceIdGenerator;
            set => s_traceIdGenerator = value;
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
        public bool HasRemoteParent => _hasRemoteParent;
        public bool HasRandomizedTraceId => _hasRandomizedTraceId;
        public bool Recorded => (ActivityTraceFlags & ActivityTraceFlags.Recorded) != 0;

        public bool IsAllDataRequested
        {
            get => _isAllDataRequested;
            set => _isAllDataRequested = value;
        }

        public ActivityTraceFlags ActivityTraceFlags { get; set; }

        public string TraceStateString { get; set; }

        public ActivityContext Context
            => new ActivityContext(TraceId, SpanId, ActivityTraceFlags, TraceStateString, _hasRemoteParent);

        public IEnumerable<KeyValuePair<string, string>> Tags
        {
            get
            {
                if (_tagObjects == null || _tagObjects.Count == 0) return s_emptyStringTags;
                var result = new List<KeyValuePair<string, string>>();
                for (int i = 0; i < _tagObjects.Count; i++)
                {
                    KeyValuePair<string, object> pair = _tagObjects[i];
                    if (pair.Value == null || pair.Value is string)
                        result.Add(new KeyValuePair<string, string>(pair.Key, (string)pair.Value));
                }
                return result;
            }
        }

        public IEnumerable<KeyValuePair<string, object>> TagObjects
            => _tagObjects != null ? (IEnumerable<KeyValuePair<string, object>>)_tagObjects : s_emptyTags;

        public IEnumerable<ActivityEvent> Events
            => _events != null ? (IEnumerable<ActivityEvent>)_events : Array.Empty<ActivityEvent>();

        public IEnumerable<ActivityLink> Links
            => _links != null ? (IEnumerable<ActivityLink>)_links : Array.Empty<ActivityLink>();

        public IEnumerable<KeyValuePair<string, string>> Baggage
            => _baggage != null ? (IEnumerable<KeyValuePair<string, string>>)_baggage : s_emptyStringTags;

        public Activity.Enumerator<KeyValuePair<string, object>> EnumerateTagObjects()
        {
            if (_tagObjects == null || _tagObjects.Count == 0)
                return new Activity.Enumerator<KeyValuePair<string, object>>(s_emptyTags);
            return new Activity.Enumerator<KeyValuePair<string, object>>(_tagObjects.ToArray());
        }

        public Activity.Enumerator<ActivityEvent> EnumerateEvents()
        {
            if (_events == null || _events.Count == 0)
                return new Activity.Enumerator<ActivityEvent>(Array.Empty<ActivityEvent>());
            return new Activity.Enumerator<ActivityEvent>(_events.ToArray());
        }

        public Activity.Enumerator<ActivityLink> EnumerateLinks()
        {
            if (_links == null || _links.Count == 0)
                return new Activity.Enumerator<ActivityLink>(Array.Empty<ActivityLink>());
            return new Activity.Enumerator<ActivityLink>(_links.ToArray());
        }

        public Activity AddTag(string key, object value)
        {
            if (_tagObjects == null) _tagObjects = new List<KeyValuePair<string, object>>();
            _tagObjects.Add(new KeyValuePair<string, object>(key, value));
            return this;
        }

        public Activity AddTag(string key, string value) => AddTag(key, (object)value);

        public Activity SetTag(string key, object value)
        {
            int index = FindTagIndex(key);
            if (index >= 0)
            {
                if (value == null)
                    _tagObjects.RemoveAt(index);
                else
                    _tagObjects[index] = new KeyValuePair<string, object>(key, value);
                return this;
            }
            if (value != null)
            {
                if (_tagObjects == null) _tagObjects = new List<KeyValuePair<string, object>>();
                _tagObjects.Add(new KeyValuePair<string, object>(key, value));
            }
            return this;
        }

        public Activity SetTag(string key, string value) => SetTag(key, (object)value);

        public object GetTagItem(string key)
        {
            int index = FindTagIndex(key);
            return index >= 0 ? _tagObjects[index].Value : null;
        }

        private int FindTagIndex(string key)
        {
            if (_tagObjects == null) return -1;
            for (int i = 0; i < _tagObjects.Count; i++)
            {
                if (string.Equals(_tagObjects[i].Key, key, StringComparison.Ordinal))
                    return i;
            }
            return -1;
        }

        public Activity AddBaggage(string key, string value)
        {
            if (key == null) throw new ArgumentNullException("key");
            if (value == null) throw new ArgumentNullException("value");
            if (_baggage == null) _baggage = new List<KeyValuePair<string, string>>();
            _baggage.Insert(0, new KeyValuePair<string, string>(key, value));
            return this;
        }

        public Activity SetBaggage(string key, string value)
        {
            if (key == null) throw new ArgumentNullException("key");
            if (_baggage != null)
            {
                for (int i = _baggage.Count - 1; i >= 0; i--)
                {
                    if (string.Equals(_baggage[i].Key, key, StringComparison.Ordinal))
                        _baggage.RemoveAt(i);
                }
            }
            if (value != null)
            {
                if (_baggage == null) _baggage = new List<KeyValuePair<string, string>>();
                _baggage.Insert(0, new KeyValuePair<string, string>(key, value));
            }
            return this;
        }

        public string GetBaggageItem(string key)
        {
            if (key == null || _baggage == null) return null;
            for (int i = 0; i < _baggage.Count; i++)
            {
                if (string.Equals(_baggage[i].Key, key, StringComparison.Ordinal))
                    return _baggage[i].Value;
            }
            return null;
        }

        public Activity AddEvent(ActivityEvent e)
        {
            if (_events == null) _events = new List<ActivityEvent>();
            _events.Add(e);
            return this;
        }

        public Activity AddLink(ActivityLink link)
        {
            if (_links == null) _links = new List<ActivityLink>();
            _links.Add(link);
            return this;
        }

        public Activity AddException(Exception exception, in TagList tags = default, DateTimeOffset timestamp = default)
        {
            if (exception == null) throw new ArgumentNullException("exception");

            TagList working = tags;
            KeyValuePair<string, object>[] seed = TagList.ToArray(ref working);
            ActivityListener[] recorders = Source != null ? ActivityListenerRegistry.SnapshotForSource(Source) : Array.Empty<ActivityListener>();
            bool invokedRecorder = false;
            working = new TagList(seed);
            for (int i = 0; i < recorders.Length; i++)
            {
                ExceptionRecorder recorder = recorders[i].ExceptionRecorder;
                if (recorder != null)
                {
                    invokedRecorder = true;
                    recorder(this, exception, ref working);
                }
            }
            KeyValuePair<string, object>[] collected = TagList.ToArray(ref working);
            var collection = new ActivityTagsCollection();
            for (int i = 0; i < collected.Length; i++) collection.Add(collected[i]);

            if (!invokedRecorder)
            {
                Type exceptionType = exception.GetType();
                collection["exception.type"] = exceptionType.FullName ?? exceptionType.Name;
                collection["exception.message"] = exception.Message;
                collection["exception.stacktrace"] = exception.ToString();
            }

            ActivityEvent evt = new ActivityEvent("exception", timestamp == default ? DateTimeOffset.UtcNow : timestamp, collection);
            return AddEvent(evt);
        }

        public Activity SetStatus(ActivityStatusCode code, string description = null)
        {
            Status = code;
            StatusDescription = code == ActivityStatusCode.Error ? description : null;
            return this;
        }

        public Activity SetParentId(string parentId)
        {
            if (parentId == null) throw new ArgumentNullException("parentId");
            _explicitParentId = parentId;
            _hasExplicitParentContext = false;
            return this;
        }

        public Activity SetParentId(ActivityTraceId traceId, ActivitySpanId spanId, ActivityTraceFlags activityTraceFlags = ActivityTraceFlags.None)
        {
            _hasExplicitParentContext = true;
            _parentContextTraceId = traceId;
            _parentContextSpanId = spanId;
            _parentContextFlags = activityTraceFlags;
            _parentContextTraceState = TraceStateString;
            ParentId = FormatTraceParent(traceId, spanId, (int)activityTraceFlags & 0xFF);
            return this;
        }

        public Activity SetIdFormat(ActivityIdFormat format)
        {
            _idFormatOverride = format;
            return this;
        }

        public Activity SetStartTime(DateTime startTimeUtc)
        {
            _startTimeOverride = startTimeUtc;
            return this;
        }

        public Activity SetEndTime(DateTime endTimeUtc)
        {
            _endTimeOverride = endTimeUtc;
            if (_isStopped && StartTimeUtc != default)
                Duration = endTimeUtc - StartTimeUtc;
            return this;
        }

        public void SetCustomProperty(string propertyName, object propertyValue)
        {
            if (propertyName == null) throw new ArgumentNullException("propertyName");
            if (_customProperties == null) _customProperties = new Dictionary<string, object>();
            _customProperties[propertyName] = propertyValue;
        }

        public object GetCustomProperty(string propertyName)
        {
            if (propertyName == null || _customProperties == null) return null;
            return _customProperties.TryGetValue(propertyName, out object value) ? value : null;
        }

        internal void ConfigureParentContext(ActivityContext context, bool hasContext)
        {
            _hasExplicitParentContext = hasContext;
            _explicitParentId = null;
            if (hasContext)
            {
                _parentContextTraceId = context.TraceId;
                _parentContextSpanId = context.SpanId;
                _parentContextFlags = context.TraceFlags;
                _parentContextTraceState = context.TraceState;
                _hasRemoteParent = context.IsRemote;
                ParentId = FormatTraceParent(context.TraceId, context.SpanId, (int)context.TraceFlags & 0xFF);
            }
            else
            {
                ParentId = null;
                _hasRemoteParent = false;
            }
        }

        internal void ConfigureParentId(string parentId)
        {
            _explicitParentId = parentId;
            _hasExplicitParentContext = false;
        }

        internal void ApplySamplingTrace(ActivityTraceId traceId, bool randomized)
        {
            TraceId = traceId;
            if (randomized)
            {
                _hasRandomizedTraceId = true;
                ActivityTraceFlags = (ActivityTraceFlags)((int)ActivityTraceFlags | (int)ActivityTraceFlags.RandomTraceId);
            }
        }

        internal void SetAllDataRequestedInternal(bool value) => _isAllDataRequested = value;

        internal void SetSamplingOutcome(bool allData, bool recorded)
        {
            _isAllDataRequested = allData;
            _samplingApplied = true;
            _samplingRecorded = recorded;
        }

        private static string FormatTraceParent(ActivityTraceId traceId, ActivitySpanId spanId, int flags)
        {
            return "00-" + traceId.ToHexString() + "-" + spanId.ToHexString() + "-"
                + ActivityHexHelper.ToLowerHexChar(flags >> 4) + ActivityHexHelper.ToLowerHexChar(flags);
        }

        private static bool TryParseTraceParent(string parentId, out ActivityTraceId traceId, out ActivitySpanId spanId, out ActivityTraceFlags flags)
        {
            traceId = default;
            spanId = default;
            flags = ActivityTraceFlags.None;
            if (parentId == null || parentId.Length != 55 || parentId[2] != '-' || parentId[35] != '-' || parentId[52] != '-')
                return false;
            for (int i = 3; i < 35; i++)
            {
                if (ActivityHexHelper.ParseHexChar(parentId[i]) < 0) return false;
            }
            for (int i = 36; i < 52; i++)
            {
                if (ActivityHexHelper.ParseHexChar(parentId[i]) < 0) return false;
            }
            int f0 = ActivityHexHelper.ParseHexChar(parentId[53]);
            int f1 = ActivityHexHelper.ParseHexChar(parentId[54]);
            if (f0 < 0 || f1 < 0) return false;
            traceId = ActivityTraceId.CreateFromString(parentId.AsSpan(3, 32));
            spanId = ActivitySpanId.CreateFromString(parentId.AsSpan(36, 16));
            flags = (ActivityTraceFlags)((f0 << 4) | f1);
            return true;
        }

        public Activity Start()
        {
            if (_isStarted) return this;

            Activity parent = Current;
            if (ReferenceEquals(parent, this)) parent = null;
            _previous = parent;
            if (parent != null && parent._baggage != null)
                _baggage = new List<KeyValuePair<string, string>>(parent._baggage);

            ActivityIdFormat resolvedFormat = ActivityIdFormat.Unknown;
            bool useHierarchical = false;
            bool traceFromExplicit = false;

            if (_hasExplicitParentContext && _parentContextTraceId != default)
            {
                TraceId = _parentContextTraceId;
                ParentSpanId = _parentContextSpanId;
                ActivityTraceFlags = _parentContextFlags;
                TraceStateString = _parentContextTraceState ?? TraceStateString;
                resolvedFormat = ActivityIdFormat.W3C;
                traceFromExplicit = true;
            }
            else if (_explicitParentId != null)
            {
                if (TryParseTraceParent(_explicitParentId, out ActivityTraceId parsedTrace, out ActivitySpanId parsedSpan, out ActivityTraceFlags parsedFlags))
                {
                    TraceId = parsedTrace;
                    ParentSpanId = parsedSpan;
                    ActivityTraceFlags = parsedFlags;
                    ParentId = _explicitParentId;
                    resolvedFormat = ActivityIdFormat.W3C;
                    traceFromExplicit = true;
                }
                else
                {
                    ParentId = _explicitParentId;
                    useHierarchical = true;
                    resolvedFormat = ActivityIdFormat.Hierarchical;
                }
            }
            else if (_hasExplicitParentContext)
            {
                // explicit default context means a root activity
                ParentId = null;
            }
            else if (parent != null)
            {
                TraceId = parent.TraceId;
                ParentSpanId = parent.SpanId;
                ParentId = parent.Id;
                ActivityTraceFlags = parent.ActivityTraceFlags;
                TraceStateString = parent.TraceStateString;
                _hasRemoteParent = parent.HasRemoteParent;
                resolvedFormat = parent.IdFormat == ActivityIdFormat.Unknown ? ActivityIdFormat.W3C : parent.IdFormat;
                traceFromExplicit = TraceId != default;
            }

            if (_idFormatOverride != ActivityIdFormat.Unknown)
            {
                resolvedFormat = _idFormatOverride;
                useHierarchical = _idFormatOverride == ActivityIdFormat.Hierarchical;
            }
            if (ForceDefaultIdFormat && DefaultIdFormat != ActivityIdFormat.Unknown)
            {
                resolvedFormat = DefaultIdFormat;
                useHierarchical = resolvedFormat == ActivityIdFormat.Hierarchical;
            }
            if (resolvedFormat == ActivityIdFormat.Unknown)
            {
                ActivityIdFormat configured = DefaultIdFormat == ActivityIdFormat.Unknown ? ActivityIdFormat.W3C : DefaultIdFormat;
                resolvedFormat = configured;
                useHierarchical = configured == ActivityIdFormat.Hierarchical;
            }

            if (useHierarchical)
            {
                SpanId = default;
                ParentSpanId = default;
                TraceId = default;
                ActivityTraceFlags = ActivityTraceFlags.None;
                _hasRandomizedTraceId = false;
                string suffix = ActivitySpanId.CreateRandom().ToHexString().Substring(0, 8);
                string prefix = ParentId ?? "0000000000000000";
                if (_samplingApplied && _samplingRecorded)
                    ActivityTraceFlags = (ActivityTraceFlags)((int)ActivityTraceFlags | (int)ActivityTraceFlags.Recorded);
                Id = "|" + prefix + "." + suffix + "_";
                IdFormat = ActivityIdFormat.Hierarchical;
            }
            else
            {
                if (TraceId == default)
                {
                    Func<ActivityTraceId> generator = s_traceIdGenerator;
                    TraceId = generator != null ? generator() : ActivityTraceId.CreateRandom();
                    _hasRandomizedTraceId = true;
                    ActivityTraceFlags = (ActivityTraceFlags)((int)ActivityTraceFlags | (int)ActivityTraceFlags.RandomTraceId);
                }
                else if (!traceFromExplicit)
                {
                    _hasRandomizedTraceId = true;
                }
                if (_samplingApplied)
                {
                    int flags = (int)ActivityTraceFlags & ~(int)ActivityTraceFlags.Recorded;
                    if (_samplingRecorded) flags |= (int)ActivityTraceFlags.Recorded;
                    ActivityTraceFlags = (ActivityTraceFlags)flags;
                }
                SpanId = ActivitySpanId.CreateRandom();
                IdFormat = ActivityIdFormat.W3C;
                Id = FormatTraceParent(TraceId, SpanId, (int)ActivityTraceFlags & 0xFF);
            }

            StartTimeUtc = _startTimeOverride != default ? _startTimeOverride : DateTime.UtcNow;
            _startTimestamp = Stopwatch.GetTimestamp();
            _isStarted = true;
            _isStopped = false;

            Current = this;
            return this;
        }

        public void Stop()
        {
            if (!_isStarted || _isStopped) return;
            _isStopped = true;
            if (_endTimeOverride != default && StartTimeUtc != default)
                Duration = _endTimeOverride - StartTimeUtc;
            else
                Duration = Stopwatch.GetElapsedTime(_startTimestamp);

            ActivitySource source = Source;
            if (source != null) source.NotifyActivityStopped(this);

            Activity previous = _previous;
            if (ReferenceEquals(Current, this))
            {
                Current = previous;
            }
            _previous = null;
        }

        public void Dispose()
        {
            Stop();
        }

        /// <summary>Zero-allocation struct enumerator used by EnumerateTagObjects/EnumerateEvents/EnumerateLinks.</summary>
        public struct Enumerator<T>
        {
            private readonly T[] _items;
            private int _index;

            internal Enumerator(T[] items)
            {
                _items = items ?? Array.Empty<T>();
                _index = -1;
            }

            public ref T Current => ref _items[_index];

            public bool MoveNext()
            {
                int next = _index + 1;
                if (next < _items.Length)
                {
                    _index = next;
                    return true;
                }
                _index = _items.Length;
                return false;
            }

            public Enumerator<T> GetEnumerator() => this;

            public void Dispose() { }
        }
    }
}
