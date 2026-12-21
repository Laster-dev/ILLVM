namespace System
{
    /// <summary>表示世界上的任何时区（对齐 .NET 11 System.TimeZoneInfo 核心能力，支持 UTC / Local / 自定义偏移时区）。</summary>
    public sealed class TimeZoneInfo : IEquatable<TimeZoneInfo>
    {
        private static TimeZoneInfo s_utc;
        private static TimeZoneInfo s_local;

        private readonly string _id;
        private readonly TimeSpan _baseUtcOffset;
        private readonly string _displayName;
        private readonly string _standardName;

        private TimeZoneInfo(string id, TimeSpan baseUtcOffset, string displayName, string standardName)
        {
            _id = id ?? "UTC";
            _baseUtcOffset = baseUtcOffset;
            _displayName = displayName ?? _id;
            _standardName = standardName ?? _id;
        }

        public static TimeZoneInfo Utc => s_utc ?? (s_utc = new TimeZoneInfo("UTC", TimeSpan.Zero, "(UTC) Coordinated Universal Time", "Coordinated Universal Time"));
        public static TimeZoneInfo Local => s_local ?? (s_local = new TimeZoneInfo("Local", DateTimeOffset.Now.Offset, "Local", "Local"));

        public string Id => _id;
        public string DisplayName => _displayName;
        public string StandardName => _standardName;
        public string DaylightName => _standardName;
        public TimeSpan BaseUtcOffset => _baseUtcOffset;
        public bool SupportsDaylightSavingTime => false;

        public TimeSpan GetUtcOffset(DateTime dateTime) => _baseUtcOffset;
        public TimeSpan GetUtcOffset(DateTimeOffset dateTimeOffset) => _baseUtcOffset;
        public bool IsInvalidTime(DateTime dateTime) => false;
        public bool IsAmbiguousTime(DateTime dateTime) => false;
        public bool IsAmbiguousTime(DateTimeOffset dateTimeOffset) => false;
        public bool IsDaylightSavingTime(DateTime dateTime) => false;
        public bool IsDaylightSavingTime(DateTimeOffset dateTimeOffset) => false;
        public TimeSpan[] GetAmbiguousTimeOffsets(DateTime dateTime) => new TimeSpan[] { _baseUtcOffset };
        public TimeSpan[] GetAmbiguousTimeOffsets(DateTimeOffset dateTimeOffset) => new TimeSpan[] { _baseUtcOffset };

        public static TimeZoneInfo CreateCustomTimeZone(string id, TimeSpan baseUtcOffset, string displayName, string standardDisplayName)
            => new TimeZoneInfo(id, baseUtcOffset, displayName, standardDisplayName);

        public static DateTime ConvertTimeFromUtc(DateTime dateTime, TimeZoneInfo destinationTimeZone)
        {
            if (destinationTimeZone == null) throw new ArgumentNullException("destinationTimeZone");
            if (destinationTimeZone == Utc) return DateTime.SpecifyKind(dateTime, DateTimeKind.Utc);
            return new DateTime(dateTime.Ticks + destinationTimeZone._baseUtcOffset.Ticks, DateTimeKind.Unspecified);
        }

        public static DateTime ConvertTimeToUtc(DateTime dateTime)
            => ConvertTimeToUtc(dateTime, Local);

        public static DateTime ConvertTimeToUtc(DateTime dateTime, TimeZoneInfo sourceTimeZone)
        {
            if (sourceTimeZone == null) throw new ArgumentNullException("sourceTimeZone");
            if (dateTime.Kind == DateTimeKind.Utc) return dateTime;
            return new DateTime(dateTime.Ticks - sourceTimeZone._baseUtcOffset.Ticks, DateTimeKind.Utc);
        }

        public static DateTimeOffset ConvertTime(DateTimeOffset dateTimeOffset, TimeZoneInfo destinationTimeZone)
        {
            if (destinationTimeZone == null) throw new ArgumentNullException("destinationTimeZone");
            return dateTimeOffset.ToOffset(destinationTimeZone._baseUtcOffset);
        }

        public static DateTime ConvertTime(DateTime dateTime, TimeZoneInfo sourceTimeZone, TimeZoneInfo destinationTimeZone)
        {
            if (sourceTimeZone == null) throw new ArgumentNullException("sourceTimeZone");
            if (destinationTimeZone == null) throw new ArgumentNullException("destinationTimeZone");
            DateTime utc = ConvertTimeToUtc(dateTime, sourceTimeZone);
            return ConvertTimeFromUtc(utc, destinationTimeZone);
        }

        public bool Equals(TimeZoneInfo other)
            => other != null && _id == other._id && _baseUtcOffset == other._baseUtcOffset;

        public override bool Equals(object obj) => obj is TimeZoneInfo tz && Equals(tz);
        public override int GetHashCode() => _id.GetHashCode();
        public override string ToString() => _displayName;
    }
}
