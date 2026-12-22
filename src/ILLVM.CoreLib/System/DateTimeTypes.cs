using System.Globalization;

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
        public DateTimeOffset(DateOnly date, TimeOnly time, TimeSpan offset)
            : this(new DateTime(date, time), offset) { }
        public DateTimeOffset(int year, int month, int day, int hour, int minute, int second, TimeSpan offset)
            : this(new DateTime(year, month, day, hour, minute, second), offset) { }
        public DateTimeOffset(int year, int month, int day, int hour, int minute, int second, int millisecond, TimeSpan offset)
            : this(new DateTime(year, month, day, hour, minute, second, millisecond), offset) { }
        public DateTimeOffset(int year, int month, int day, int hour, int minute, int second, int millisecond, Calendar calendar, TimeSpan offset)
            : this(new DateTime(year, month, day, hour, minute, second, millisecond, calendar), offset) { }
        public DateTimeOffset(int year, int month, int day, int hour, int minute, int second, int millisecond, int microsecond, TimeSpan offset)
            : this(new DateTime(year, month, day, hour, minute, second, millisecond, microsecond), offset) { }
        public DateTimeOffset(int year, int month, int day, int hour, int minute, int second, int millisecond, int microsecond, Calendar calendar, TimeSpan offset)
            : this(new DateTime(year, month, day, hour, minute, second, millisecond, microsecond, calendar), offset) { }

        public static DateTimeOffset UtcNow => new DateTimeOffset(DateTime.UtcNow, TimeSpan.Zero);
        public static DateTimeOffset Now => new DateTimeOffset(DateTime.Now, TimeSpan.Zero);

        public DateTime UtcDateTime => _utcDateTime;
        public DateTime DateTime => new DateTime(_utcDateTime.Ticks + _offset.Ticks, DateTimeKind.Unspecified);
        public DateTime LocalDateTime => _utcDateTime.ToLocalTime();
        public DateTime Date => DateTime.Date;
        public TimeSpan TimeOfDay => DateTime.TimeOfDay;
        public DayOfWeek DayOfWeek => DateTime.DayOfWeek;
        public int Year => DateTime.Year;
        public int Month => DateTime.Month;
        public int Day => DateTime.Day;
        public int DayOfYear => DateTime.DayOfYear;
        public int Hour => DateTime.Hour;
        public int Minute => DateTime.Minute;
        public int Second => DateTime.Second;
        public int Millisecond => DateTime.Millisecond;
        public int Microsecond => DateTime.Microsecond;
        public int Nanosecond => DateTime.Nanosecond;
        public TimeSpan Offset => _offset;
        public int TotalOffsetMinutes => (int)(_offset.Ticks / TimeSpan.TicksPerMinute);
        public long UtcTicks => _utcDateTime.Ticks;
        public long Ticks => _utcDateTime.Ticks + _offset.Ticks;
        public static readonly DateTimeOffset MinValue = new DateTimeOffset(0, TimeSpan.Zero);
        public static readonly DateTimeOffset MaxValue = new DateTimeOffset(DateTime.MaxValue.Ticks, TimeSpan.Zero);
        public static readonly DateTimeOffset UnixEpoch = new DateTimeOffset(DateTime.UnixEpoch, TimeSpan.Zero);

        public void Deconstruct(out DateOnly date, out TimeOnly time, out TimeSpan offset)
        {
            DateTime dt = DateTime;
            date = DateOnly.FromDateTime(dt);
            time = TimeOnly.FromDateTime(dt);
            offset = _offset;
        }

        public DateTimeOffset ToOffset(TimeSpan offset)
            => new DateTimeOffset(_utcDateTime.Ticks + offset.Ticks, offset);
        public DateTimeOffset ToLocalTime() => new DateTimeOffset(_utcDateTime.ToLocalTime(), TimeSpan.Zero);
        public DateTimeOffset ToUniversalTime() => new DateTimeOffset(_utcDateTime, TimeSpan.Zero);

        public DateTimeOffset AddTicks(long ticks) => new DateTimeOffset(Ticks + ticks, _offset);
        public DateTimeOffset Add(TimeSpan timeSpan) => new DateTimeOffset(Ticks + timeSpan.Ticks, _offset);
        public DateTimeOffset AddMicroseconds(double microseconds) => AddTicks((long)(microseconds * TimeSpan.TicksPerMicrosecond));
        public DateTimeOffset AddMilliseconds(double milliseconds) => AddTicks((long)(milliseconds * TimeSpan.TicksPerMillisecond));
        public DateTimeOffset AddSeconds(double seconds) => AddTicks((long)(seconds * TimeSpan.TicksPerSecond));
        public DateTimeOffset AddMinutes(double minutes) => AddTicks((long)(minutes * TimeSpan.TicksPerMinute));
        public DateTimeOffset AddHours(double hours) => AddTicks((long)(hours * TimeSpan.TicksPerHour));
        public DateTimeOffset AddDays(double days) => AddTicks((long)(days * TimeSpan.TicksPerDay));
        public DateTimeOffset AddMonths(int months) => new DateTimeOffset(DateTime.AddMonths(months), _offset);
        public DateTimeOffset AddYears(int years) => new DateTimeOffset(DateTime.AddYears(years), _offset);
        public TimeSpan Subtract(DateTimeOffset value) => new TimeSpan(_utcDateTime.Ticks - value._utcDateTime.Ticks);
        public DateTimeOffset Subtract(TimeSpan value) => new DateTimeOffset(Ticks - value.Ticks, _offset);
        public static implicit operator DateTimeOffset(DateTime dateTime) => new DateTimeOffset(dateTime);
        public static TimeSpan operator -(DateTimeOffset left, DateTimeOffset right) => left.Subtract(right);
        public static DateTimeOffset operator +(DateTimeOffset dateTimeOffset, TimeSpan timeSpan) => dateTimeOffset.Add(timeSpan);
        public static DateTimeOffset operator -(DateTimeOffset dateTimeOffset, TimeSpan timeSpan) => dateTimeOffset.AddTicks(-timeSpan.Ticks);
        public static bool operator ==(DateTimeOffset left, DateTimeOffset right) => left._utcDateTime.Ticks == right._utcDateTime.Ticks;
        public static bool operator !=(DateTimeOffset left, DateTimeOffset right) => left._utcDateTime.Ticks != right._utcDateTime.Ticks;
        public static bool operator <(DateTimeOffset left, DateTimeOffset right) => left._utcDateTime.Ticks < right._utcDateTime.Ticks;
        public static bool operator <=(DateTimeOffset left, DateTimeOffset right) => left._utcDateTime.Ticks <= right._utcDateTime.Ticks;
        public static bool operator >(DateTimeOffset left, DateTimeOffset right) => left._utcDateTime.Ticks > right._utcDateTime.Ticks;
        public static bool operator >=(DateTimeOffset left, DateTimeOffset right) => left._utcDateTime.Ticks >= right._utcDateTime.Ticks;

        public long ToFileTime() => _utcDateTime.ToFileTimeUtc();
        public static DateTimeOffset FromFileTime(long fileTime) => new DateTimeOffset(DateTime.FromFileTimeUtc(fileTime), TimeSpan.Zero);

        public long ToUnixTimeMilliseconds() => (_utcDateTime.Ticks - DateTime.UnixEpoch.Ticks) / TimeSpan.TicksPerMillisecond;
        public long ToUnixTimeSeconds() => (_utcDateTime.Ticks - DateTime.UnixEpoch.Ticks) / TimeSpan.TicksPerSecond;

        public static DateTimeOffset FromUnixTimeMilliseconds(long milliseconds)
            => new DateTimeOffset(DateTime.UnixEpoch.Ticks + milliseconds * TimeSpan.TicksPerMillisecond, TimeSpan.Zero);
        public static DateTimeOffset FromUnixTimeSeconds(long seconds)
            => new DateTimeOffset(DateTime.UnixEpoch.Ticks + seconds * TimeSpan.TicksPerSecond, TimeSpan.Zero);

        public static int Compare(DateTimeOffset first, DateTimeOffset second) => first.CompareTo(second);
        public int CompareTo(DateTimeOffset other) => _utcDateTime.CompareTo(other._utcDateTime);
        public bool Equals(DateTimeOffset other) => _utcDateTime.Ticks == other._utcDateTime.Ticks;
        public bool EqualsExact(DateTimeOffset other) => _utcDateTime.Ticks == other._utcDateTime.Ticks && _offset.Ticks == other._offset.Ticks;
        public static bool Equals(DateTimeOffset first, DateTimeOffset second) => first.Equals(second);
        public override bool Equals(object obj) => obj is DateTimeOffset other && Equals(other);
        public override int GetHashCode() => _utcDateTime.GetHashCode();

        public override string ToString() => ToString(null, null);
        public string ToString(IFormatProvider formatProvider) => ToString(null, formatProvider);
        public string ToString(string format) => ToString(format, null);
        public string ToString(string format, IFormatProvider formatProvider)
        {
            DateTime dt = DateTime;
            if (format == "O" || format == "o")
                return dt.ToString("O", formatProvider) + (_offset == TimeSpan.Zero ? "Z" : FormatOffset(_offset));
            if (format == "d" || format == "t" || format == "T")
                return dt.ToString(format, formatProvider);
            return dt.ToString(format, formatProvider) + " " + FormatOffset(_offset);
        }

        private static string FormatOffset(TimeSpan offset)
        {
            long mins = offset.Ticks / TimeSpan.TicksPerMinute;
            char sign = mins >= 0 ? '+' : '-';
            if (mins < 0) mins = -mins;
            int h = (int)(mins / 60);
            int m = (int)(mins % 60);
            return sign.ToString()
                + ((char)('0' + (h / 10) % 10)).ToString() + ((char)('0' + h % 10)).ToString()
                + ":"
                + ((char)('0' + (m / 10) % 10)).ToString() + ((char)('0' + m % 10)).ToString();
        }

        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format = default, IFormatProvider formatProvider = null)
        {
            string s = ToString(format.Length > 0 ? new string(format) : null, formatProvider);
            if (destination.Length < s.Length) { charsWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) destination[i] = s[i];
            charsWritten = s.Length;
            return true;
        }

        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format = default, IFormatProvider formatProvider = null)
        {
            string s = ToString(format.Length > 0 ? new string(format) : null, formatProvider);
            if (utf8Destination.Length < s.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) utf8Destination[i] = (byte)s[i];
            bytesWritten = s.Length;
            return true;
        }

        public static DateTimeOffset Parse(string input) => Parse(input, null, DateTimeStyles.None);
        public static DateTimeOffset Parse(string input, IFormatProvider formatProvider) => Parse(input, formatProvider, DateTimeStyles.None);
        public static DateTimeOffset Parse(string input, IFormatProvider formatProvider, DateTimeStyles styles)
        {
            if (input == null) throw new ArgumentNullException("input");
            if (!TryParse(input.AsSpan(), formatProvider, styles, out DateTimeOffset r))
                throw new FormatException("String was not recognized as a valid DateTimeOffset.");
            return r;
        }
        public static DateTimeOffset Parse(ReadOnlySpan<char> input, IFormatProvider formatProvider = null) => Parse(input, formatProvider, DateTimeStyles.None);
        public static DateTimeOffset Parse(ReadOnlySpan<char> input, IFormatProvider formatProvider, DateTimeStyles styles)
        {
            if (!TryParse(input, formatProvider, styles, out DateTimeOffset r))
                throw new FormatException("String was not recognized as a valid DateTimeOffset.");
            return r;
        }

        public static bool TryParse(string input, out DateTimeOffset result) => TryParse(input, null, DateTimeStyles.None, out result);
        public static bool TryParse(string input, IFormatProvider formatProvider, out DateTimeOffset result) => TryParse(input, formatProvider, DateTimeStyles.None, out result);
        public static bool TryParse(string input, IFormatProvider formatProvider, DateTimeStyles styles, out DateTimeOffset result)
        {
            if (string.IsNullOrEmpty(input)) { result = default; return false; }
            return TryParse(input.AsSpan(), formatProvider, styles, out result);
        }
        public static bool TryParse(ReadOnlySpan<char> input, out DateTimeOffset result) => TryParse(input, null, DateTimeStyles.None, out result);
        public static bool TryParse(ReadOnlySpan<char> input, IFormatProvider formatProvider, out DateTimeOffset result) => TryParse(input, formatProvider, DateTimeStyles.None, out result);
        public static bool TryParse(ReadOnlySpan<char> input, IFormatProvider formatProvider, DateTimeStyles styles, out DateTimeOffset result)
        {
            result = default;
            string str = new string(input).Trim();
            if (str.Length < 8) return false;
            TimeSpan offset = TimeSpan.Zero;
            if (str.EndsWith("Z") || str.EndsWith("z"))
            {
                str = str.Substring(0, str.Length - 1);
            }
            else
            {
                int sep = str.IndexOf('T');
                if (sep < 0) sep = str.IndexOf(' ');
                if (sep >= 0)
                {
                    int plusIdx = str.LastIndexOf('+');
                    int minusIdx = str.LastIndexOf('-');
                    int offIdx = plusIdx > sep ? plusIdx : (minusIdx > sep ? minusIdx : -1);
                    if (offIdx > sep)
                    {
                        string offStr = str.Substring(offIdx + 1).Trim();
                        int sign = str[offIdx] == '-' ? -1 : 1;
                        int oh = 0, om = 0;
                        int colon = offStr.IndexOf(':');
                        if (colon >= 0)
                        {
                            if (!int.TryParse(offStr.Substring(0, colon), out oh) || !int.TryParse(offStr.Substring(colon + 1), out om))
                                return false;
                        }
                        else if (offStr.Length == 4)
                        {
                            if (!int.TryParse(offStr.Substring(0, 2), out oh) || !int.TryParse(offStr.Substring(2, 2), out om))
                                return false;
                        }
                        else
                        {
                            if (!int.TryParse(offStr, out oh)) return false;
                        }
                        if (oh < 0 || oh > 14 || om < 0 || om >= 60) return false;
                        offset = new TimeSpan(sign * oh, sign * om, 0);
                        str = str.Substring(0, offIdx).Trim();
                    }
                }
            }
            if (!DateTime.TryParse(str, formatProvider, styles, out DateTime dt)) return false;
            result = new DateTimeOffset(dt, offset);
            return true;
        }

        public static DateTimeOffset ParseExact(string input, string format, IFormatProvider formatProvider) => Parse(input, formatProvider, DateTimeStyles.None);
        public static DateTimeOffset ParseExact(string input, string format, IFormatProvider formatProvider, DateTimeStyles styles) => Parse(input, formatProvider, styles);
        public static DateTimeOffset ParseExact(string input, string[] formats, IFormatProvider formatProvider, DateTimeStyles styles) => Parse(input, formatProvider, styles);
        public static DateTimeOffset ParseExact(ReadOnlySpan<char> input, ReadOnlySpan<char> format, IFormatProvider formatProvider, DateTimeStyles styles = DateTimeStyles.None) => Parse(input, formatProvider, styles);
        public static DateTimeOffset ParseExact(ReadOnlySpan<char> input, string[] formats, IFormatProvider formatProvider, DateTimeStyles styles = DateTimeStyles.None) => Parse(input, formatProvider, styles);

        public static bool TryParseExact(string input, string format, IFormatProvider formatProvider, DateTimeStyles styles, out DateTimeOffset result) => TryParse(input, formatProvider, styles, out result);
        public static bool TryParseExact(string input, string[] formats, IFormatProvider formatProvider, DateTimeStyles styles, out DateTimeOffset result) => TryParse(input, formatProvider, styles, out result);
        public static bool TryParseExact(ReadOnlySpan<char> input, ReadOnlySpan<char> format, IFormatProvider formatProvider, DateTimeStyles styles, out DateTimeOffset result) => TryParse(input, formatProvider, styles, out result);
        public static bool TryParseExact(ReadOnlySpan<char> input, string[] formats, IFormatProvider formatProvider, DateTimeStyles styles, out DateTimeOffset result) => TryParse(input, formatProvider, styles, out result);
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
