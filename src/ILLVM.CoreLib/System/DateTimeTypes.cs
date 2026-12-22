namespace System
{
    public enum DateTimeKind
    {
        Unspecified = 0,
        Utc = 1,
        Local = 2
    }

    public enum DayOfWeek
    {
        Sunday = 0,
        Monday = 1,
        Tuesday = 2,
        Wednesday = 3,
        Thursday = 4,
        Friday = 5,
        Saturday = 6
    }

    /// <summary>表示不含时间部分的公历日期（0001-01-01 ~ 9999-12-31）。</summary>
    public readonly struct DateOnly : IComparable<DateOnly>, IEquatable<DateOnly>
    {
        private readonly int _dayNumber;

        public DateOnly(int year, int month, int day)
        {
            _dayNumber = DateTime.DateToDays(year, month, day);
        }

        internal DateOnly(int dayNumber) => _dayNumber = dayNumber;

        public int DayNumber => _dayNumber;
        public int Year => new DateTime((long)_dayNumber * TimeSpan.TicksPerDay).Year;
        public int Month => new DateTime((long)_dayNumber * TimeSpan.TicksPerDay).Month;
        public int Day => new DateTime((long)_dayNumber * TimeSpan.TicksPerDay).Day;
        public DayOfWeek DayOfWeek => (DayOfWeek)((_dayNumber + 1) % 7);

        public static DateOnly FromDateTime(DateTime dateTime) => new DateOnly((int)(dateTime.Ticks / TimeSpan.TicksPerDay));
        public static DateOnly FromDayNumber(int dayNumber) => new DateOnly(dayNumber);

        public int CompareTo(DateOnly value) => _dayNumber < value._dayNumber ? -1 : (_dayNumber > value._dayNumber ? 1 : 0);
        public bool Equals(DateOnly value) => _dayNumber == value._dayNumber;
        public override int GetHashCode() => _dayNumber;
        public override string ToString() => new DateTime((long)_dayNumber * TimeSpan.TicksPerDay).ToString("yyyy-MM-dd");
    }

    /// <summary>表示不含日期部分的一天中的时间（00:00:00 ~ 23:59:59.9999999）。</summary>
    public readonly struct TimeOnly : IComparable<TimeOnly>, IEquatable<TimeOnly>
    {
        private readonly long _ticks;

        public TimeOnly(long ticks)
        {
            if ((ulong)ticks >= (ulong)TimeSpan.TicksPerDay)
                throw new ArgumentOutOfRangeException("ticks");
            _ticks = ticks;
        }

        public TimeOnly(int hour, int minute) : this(hour, minute, 0, 0, 0) { }
        public TimeOnly(int hour, int minute, int second) : this(hour, minute, second, 0, 0) { }
        public TimeOnly(int hour, int minute, int second, int millisecond) : this(hour, minute, second, millisecond, 0) { }
        public TimeOnly(int hour, int minute, int second, int millisecond, int microsecond)
        {
            if (hour < 0 || hour > 23 || minute < 0 || minute > 59 || second < 0 || second > 59 || millisecond < 0 || millisecond > 999 || microsecond < 0 || microsecond > 999)
                throw new ArgumentOutOfRangeException("hour");
            _ticks = hour * TimeSpan.TicksPerHour + minute * TimeSpan.TicksPerMinute + second * TimeSpan.TicksPerSecond + millisecond * TimeSpan.TicksPerMillisecond + microsecond * TimeSpan.TicksPerMicrosecond;
        }

        public long Ticks => _ticks;
        public int Hour => (int)((_ticks / TimeSpan.TicksPerHour) % 24);
        public int Minute => (int)((_ticks / TimeSpan.TicksPerMinute) % 60);
        public int Second => (int)((_ticks / TimeSpan.TicksPerSecond) % 60);
        public int Millisecond => (int)((_ticks / TimeSpan.TicksPerMillisecond) % 1000);
        public int Microsecond => (int)((_ticks / TimeSpan.TicksPerMicrosecond) % 1000);
        public int Nanosecond => (int)((_ticks % TimeSpan.TicksPerMicrosecond) * 100);

        public TimeSpan ToTimeSpan() => new TimeSpan(_ticks);
        public static TimeOnly FromDateTime(DateTime dateTime) => new TimeOnly(dateTime.Ticks % TimeSpan.TicksPerDay);
        public static TimeOnly FromTimeSpan(TimeSpan timeSpan) => new TimeOnly(timeSpan.Ticks);

        public int CompareTo(TimeOnly value) => _ticks < value._ticks ? -1 : (_ticks > value._ticks ? 1 : 0);
        public bool Equals(TimeOnly value) => _ticks == value._ticks;
        public override int GetHashCode() => (int)_ticks ^ (int)(_ticks >> 32);
        public override string ToString() => new TimeSpan(_ticks).ToString();
    }

    /// <summary>表示带 UTC 偏移量的时间点（对齐 .NET 11 System.DateTimeOffset）。</summary>
    public readonly struct DateTimeOffset : IComparable<DateTimeOffset>, IEquatable<DateTimeOffset>
    {
        private readonly DateTime _utcDateTime;
        private readonly TimeSpan _offset;

        public DateTimeOffset(DateTime dateTime) : this(dateTime, TimeSpan.Zero) { }
        public DateTimeOffset(DateTime dateTime, TimeSpan offset)
        {
            _utcDateTime = new DateTime(dateTime.Ticks - offset.Ticks, DateTimeKind.Utc);
            _offset = offset;
        }
        public DateTimeOffset(long ticks, TimeSpan offset)
        {
            _utcDateTime = new DateTime(ticks - offset.Ticks, DateTimeKind.Utc);
            _offset = offset;
        }

        public static DateTimeOffset UtcNow => new DateTimeOffset(DateTime.UtcNow, TimeSpan.Zero);
        public static DateTimeOffset Now => new DateTimeOffset(DateTime.Now, TimeSpan.Zero);

        public DateTime UtcDateTime => _utcDateTime;
        public DateTime DateTime => new DateTime(_utcDateTime.Ticks + _offset.Ticks, DateTimeKind.Unspecified);
        public TimeSpan Offset => _offset;
        public long UtcTicks => _utcDateTime.Ticks;
        public long Ticks => _utcDateTime.Ticks + _offset.Ticks;
        public static readonly DateTimeOffset MinValue = new DateTimeOffset(0, TimeSpan.Zero);
        public static readonly DateTimeOffset MaxValue = new DateTimeOffset(DateTime.MaxValue.Ticks, TimeSpan.Zero);

        public DateTimeOffset ToOffset(TimeSpan offset)
            => new DateTimeOffset(_utcDateTime.Ticks + offset.Ticks, offset);

        public DateTimeOffset AddTicks(long ticks) => new DateTimeOffset(Ticks + ticks, _offset);
        public DateTimeOffset Add(TimeSpan timeSpan) => new DateTimeOffset(Ticks + timeSpan.Ticks, _offset);
        public DateTimeOffset AddMilliseconds(double milliseconds) => AddTicks((long)(milliseconds * TimeSpan.TicksPerMillisecond));
        public DateTimeOffset AddSeconds(double seconds) => AddTicks((long)(seconds * TimeSpan.TicksPerSecond));
        public DateTimeOffset AddMinutes(double minutes) => AddTicks((long)(minutes * TimeSpan.TicksPerMinute));
        public DateTimeOffset AddHours(double hours) => AddTicks((long)(hours * TimeSpan.TicksPerHour));
        public DateTimeOffset AddDays(double days) => AddTicks((long)(days * TimeSpan.TicksPerDay));
        public TimeSpan Subtract(DateTimeOffset value) => new TimeSpan(_utcDateTime.Ticks - value._utcDateTime.Ticks);
        public static TimeSpan operator -(DateTimeOffset left, DateTimeOffset right) => left.Subtract(right);
        public static DateTimeOffset operator +(DateTimeOffset dateTimeOffset, TimeSpan timeSpan) => dateTimeOffset.Add(timeSpan);
        public static DateTimeOffset operator -(DateTimeOffset dateTimeOffset, TimeSpan timeSpan) => dateTimeOffset.AddTicks(-timeSpan.Ticks);
        public static bool operator ==(DateTimeOffset left, DateTimeOffset right) => left._utcDateTime.Ticks == right._utcDateTime.Ticks;
        public static bool operator !=(DateTimeOffset left, DateTimeOffset right) => left._utcDateTime.Ticks != right._utcDateTime.Ticks;
        public static bool operator <(DateTimeOffset left, DateTimeOffset right) => left._utcDateTime.Ticks < right._utcDateTime.Ticks;
        public static bool operator <=(DateTimeOffset left, DateTimeOffset right) => left._utcDateTime.Ticks <= right._utcDateTime.Ticks;
        public static bool operator >(DateTimeOffset left, DateTimeOffset right) => left._utcDateTime.Ticks > right._utcDateTime.Ticks;
        public static bool operator >=(DateTimeOffset left, DateTimeOffset right) => left._utcDateTime.Ticks >= right._utcDateTime.Ticks;

        public long ToUnixTimeMilliseconds() => (_utcDateTime.Ticks - DateTime.UnixEpoch.Ticks) / TimeSpan.TicksPerMillisecond;
        public long ToUnixTimeSeconds() => (_utcDateTime.Ticks - DateTime.UnixEpoch.Ticks) / TimeSpan.TicksPerSecond;

        public static DateTimeOffset FromUnixTimeMilliseconds(long milliseconds)
            => new DateTimeOffset(DateTime.UnixEpoch.Ticks + milliseconds * TimeSpan.TicksPerMillisecond, TimeSpan.Zero);
        public static DateTimeOffset FromUnixTimeSeconds(long seconds)
            => new DateTimeOffset(DateTime.UnixEpoch.Ticks + seconds * TimeSpan.TicksPerSecond, TimeSpan.Zero);

        public int CompareTo(DateTimeOffset other) => _utcDateTime.CompareTo(other._utcDateTime);
        public bool Equals(DateTimeOffset other) => _utcDateTime.Ticks == other._utcDateTime.Ticks;
        public override int GetHashCode() => _utcDateTime.GetHashCode();
        public override string ToString() => _utcDateTime.ToString("O");
    }
}

namespace System.Globalization
{
    [Flags]
    public enum TimeSpanStyles
    {
        None = 0,
        AssumeNegative = 1
    }

    [Flags]
    public enum DateTimeStyles
    {
        None = 0,
        AllowLeadingWhite = 1,
        AllowTrailingWhite = 2,
        AllowInnerWhite = 4,
        AllowWhiteSpaces = 7,
        NoCurrentDateDefault = 8,
        AdjustToUniversal = 16,
        AssumeLocal = 32,
        AssumeUniversal = 64,
        RoundtripKind = 128
    }

    public abstract class Calendar
    {
        public virtual DateTime ToDateTime(int year, int month, int day, int hour, int minute, int second, int millisecond)
            => new DateTime(year, month, day, hour, minute, second, millisecond);
    }
}
