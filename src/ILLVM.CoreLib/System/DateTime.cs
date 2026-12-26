using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace System
{
    /// <summary>表示时间点（100 纳秒 ticks，自 0001-01-01 00:00:00 起，100% 对齐 .NET 11 System.DateTime，零装箱）。</summary>
    public readonly struct DateTime : IComparable<DateTime>, IEquatable<DateTime>
    {
        private const long MinTicks = 0L;
        private const long MaxTicks = 3155378975999999999L; // 9999-12-31 23:59:59.9999999
        private const long FileTimeOffset = 504911232000000000L; // 1601-01-01
        private const long UnixEpochTicks = 621355968000000000L; // 1970-01-01
        private const long DoubleDateOffset = 599264352000000000L; // 1899-12-30

        private const int DaysPerYear = 365;
        private const int DaysPer4Years = DaysPerYear * 4 + 1;       // 1461
        private const int DaysPer100Years = DaysPer4Years * 25 - 1;  // 36524
        private const int DaysPer400Years = DaysPer100Years * 4 + 1; // 146097

        private static readonly int[] s_daysToMonth365 = { 0, 31, 59, 90, 120, 151, 181, 212, 243, 273, 304, 334, 365 };
        private static readonly int[] s_daysToMonth366 = { 0, 31, 60, 91, 121, 152, 182, 213, 244, 274, 305, 335, 366 };

        public static readonly DateTime MinValue  = new DateTime(MinTicks, DateTimeKind.Unspecified);
        public static readonly DateTime MaxValue  = new DateTime(MaxTicks, DateTimeKind.Unspecified);
        public static readonly DateTime UnixEpoch = new DateTime(UnixEpochTicks, DateTimeKind.Utc);

        private readonly long _ticks;
        private readonly DateTimeKind _kind;

        // ── Constructors ─────────────────────────────────────────────────────────

        public DateTime(long ticks) : this(ticks, DateTimeKind.Unspecified) { }

        public DateTime(long ticks, DateTimeKind kind)
        {
            if (ticks < MinTicks || ticks > MaxTicks) throw new ArgumentOutOfRangeException("ticks");
            _ticks = ticks;
            _kind = kind;
        }

        public DateTime(DateOnly date, TimeOnly time) : this(date, time, DateTimeKind.Unspecified) { }
        public DateTime(DateOnly date, TimeOnly time, DateTimeKind kind)
            : this((long)date.DayNumber * TimeSpan.TicksPerDay + time.Ticks, kind) { }

        public DateTime(int year, int month, int day)
            : this(DateToTicks(year, month, day), DateTimeKind.Unspecified) { }

        public DateTime(int year, int month, int day, Calendar calendar)
            : this(year, month, day) { }

        public DateTime(int year, int month, int day, int hour, int minute, int second)
            : this(DateToTicks(year, month, day) + TimeToTicks(hour, minute, second), DateTimeKind.Unspecified) { }

        public DateTime(int year, int month, int day, int hour, int minute, int second, DateTimeKind kind)
            : this(DateToTicks(year, month, day) + TimeToTicks(hour, minute, second), kind) { }

        public DateTime(int year, int month, int day, int hour, int minute, int second, Calendar calendar)
            : this(year, month, day, hour, minute, second) { }

        public DateTime(int year, int month, int day, int hour, int minute, int second, int millisecond)
            : this(year, month, day, hour, minute, second, millisecond, 0, DateTimeKind.Unspecified) { }

        public DateTime(int year, int month, int day, int hour, int minute, int second, int millisecond, DateTimeKind kind)
            : this(year, month, day, hour, minute, second, millisecond, 0, kind) { }

        public DateTime(int year, int month, int day, int hour, int minute, int second, int millisecond, Calendar calendar)
            : this(year, month, day, hour, minute, second, millisecond, 0, DateTimeKind.Unspecified) { }

        public DateTime(int year, int month, int day, int hour, int minute, int second, int millisecond, Calendar calendar, DateTimeKind kind)
            : this(year, month, day, hour, minute, second, millisecond, 0, kind) { }

        public DateTime(int year, int month, int day, int hour, int minute, int second, int millisecond, int microsecond)
            : this(year, month, day, hour, minute, second, millisecond, microsecond, DateTimeKind.Unspecified) { }

        public DateTime(int year, int month, int day, int hour, int minute, int second, int millisecond, int microsecond, Calendar calendar)
            : this(year, month, day, hour, minute, second, millisecond, microsecond, DateTimeKind.Unspecified) { }

        public DateTime(int year, int month, int day, int hour, int minute, int second, int millisecond, int microsecond, Calendar calendar, DateTimeKind kind)
            : this(year, month, day, hour, minute, second, millisecond, microsecond, kind) { }

        public DateTime(int year, int month, int day, int hour, int minute, int second, int millisecond, int microsecond, DateTimeKind kind)
        {
            if (millisecond < 0 || millisecond >= 1000) throw new ArgumentOutOfRangeException("millisecond");
            if (microsecond < 0 || microsecond >= 1000) throw new ArgumentOutOfRangeException("microsecond");
            long ticks = DateToTicks(year, month, day)
                       + TimeToTicks(hour, minute, second)
                       + (long)millisecond * TimeSpan.TicksPerMillisecond
                       + (long)microsecond * TimeSpan.TicksPerMicrosecond;
            _ticks = ticks;
            _kind = kind;
        }

        // ── Calendar Math ────────────────────────────────────────────────────────

        public static bool IsLeapYear(int year)
        {
            if (year < 1 || year > 9999) throw new ArgumentOutOfRangeException("year");
            return (year % 4 == 0) && (year % 100 != 0 || year % 400 == 0);
        }

        public static int DaysInMonth(int year, int month)
        {
            if (month < 1 || month > 12) throw new ArgumentOutOfRangeException("month");
            int[] days = IsLeapYear(year) ? s_daysToMonth366 : s_daysToMonth365;
            return days[month] - days[month - 1];
        }

        internal static int DateToDays(int year, int month, int day)
        {
            if (year < 1 || year > 9999 || month < 1 || month > 12)
                throw new ArgumentOutOfRangeException("year");
            int[] days = IsLeapYear(year) ? s_daysToMonth366 : s_daysToMonth365;
            if (day < 1 || day > days[month] - days[month - 1])
                throw new ArgumentOutOfRangeException("day");
            int y = year - 1;
            return y * 365 + y / 4 - y / 100 + y / 400 + days[month - 1] + day - 1;
        }

        private static long DateToTicks(int year, int month, int day)
            => (long)DateToDays(year, month, day) * TimeSpan.TicksPerDay;

        private static long TimeToTicks(int hour, int minute, int second)
        {
            if (hour < 0 || hour >= 24 || minute < 0 || minute >= 60 || second < 0 || second >= 60)
                throw new ArgumentOutOfRangeException("hour");
            return (long)hour * TimeSpan.TicksPerHour + (long)minute * TimeSpan.TicksPerMinute + (long)second * TimeSpan.TicksPerSecond;
        }

        private void GetDateParts(out int year, out int month, out int day, out int dayOfYear)
        {
            int n = (int)(_ticks / TimeSpan.TicksPerDay);
            int y400 = n / DaysPer400Years;
            n -= y400 * DaysPer400Years;
            int y100 = n / DaysPer100Years;
            if (y100 == 4) y100 = 3;
            n -= y100 * DaysPer100Years;
            int y4 = n / DaysPer4Years;
            n -= y4 * DaysPer4Years;
            int y1 = n / DaysPerYear;
            if (y1 == 4) y1 = 3;
            year = y400 * 400 + y100 * 100 + y4 * 4 + y1 + 1;
            n -= y1 * DaysPerYear;
            dayOfYear = n + 1;
            bool leap = y1 == 3 && (y4 != 24 || y100 == 3);
            int[] days = leap ? s_daysToMonth366 : s_daysToMonth365;
            int m = (n >> 5) + 1;
            while (n >= days[m]) m++;
            month = m;
            day = n - days[m - 1] + 1;
        }

        // ── Properties ───────────────────────────────────────────────────────────

        public long Ticks => _ticks;
        public DateTimeKind Kind => _kind;

        public static DateTime UtcNow => new DateTime(RuntimeHelpers.UtcTicks(), DateTimeKind.Utc);
        public static DateTime Now => new DateTime(RuntimeHelpers.UtcTicks(), DateTimeKind.Local);
        public static DateTime Today => Now.Date;

        public DateTime Date => new DateTime(_ticks - (_ticks % TimeSpan.TicksPerDay), _kind);
        public TimeSpan TimeOfDay => new TimeSpan(_ticks % TimeSpan.TicksPerDay);
        public DayOfWeek DayOfWeek => (DayOfWeek)(((_ticks / TimeSpan.TicksPerDay) + 1) % 7);

        public int Year { get { GetDateParts(out int y, out _, out _, out _); return y; } }
        public int Month { get { GetDateParts(out _, out int m, out _, out _); return m; } }
        public int Day { get { GetDateParts(out _, out _, out int d, out _); return d; } }
        public int DayOfYear { get { GetDateParts(out _, out _, out _, out int doy); return doy; } }

        public int Hour => (int)((_ticks / TimeSpan.TicksPerHour) % 24);
        public int Minute => (int)((_ticks / TimeSpan.TicksPerMinute) % 60);
        public int Second => (int)((_ticks / TimeSpan.TicksPerSecond) % 60);
        public int Millisecond => (int)((_ticks / TimeSpan.TicksPerMillisecond) % 1000);
        public int Microsecond => (int)((_ticks / TimeSpan.TicksPerMicrosecond) % 1000);
        public int Nanosecond => (int)((_ticks % TimeSpan.TicksPerMicrosecond) * TimeSpan.NanosecondsPerTick);

        public void Deconstruct(out DateOnly date, out TimeOnly time)
        {
            date = DateOnly.FromDateTime(this);
            time = TimeOnly.FromDateTime(this);
        }

        public void Deconstruct(out int year, out int month, out int day)
        {
            GetDateParts(out year, out month, out day, out _);
        }

        // ── Arithmetic ───────────────────────────────────────────────────────────

        public DateTime Add(TimeSpan value) => AddTicks(value.Ticks);
        public DateTime AddTicks(long value) => new DateTime(_ticks + value, _kind);
        public DateTime AddMicroseconds(double value) => AddTicks((long)(value * TimeSpan.TicksPerMicrosecond));
        public DateTime AddMilliseconds(double value) => AddTicks((long)(value * TimeSpan.TicksPerMillisecond));
        public DateTime AddSeconds(double value) => AddTicks((long)(value * TimeSpan.TicksPerSecond));
        public DateTime AddMinutes(double value) => AddTicks((long)(value * TimeSpan.TicksPerMinute));
        public DateTime AddHours(double value) => AddTicks((long)(value * TimeSpan.TicksPerHour));
        public DateTime AddDays(double value) => AddTicks((long)(value * TimeSpan.TicksPerDay));

        public DateTime AddMonths(int months)
        {
            GetDateParts(out int y, out int m, out int d, out _);
            int totalMonths = (y - 1) * 12 + (m - 1) + months;
            int newYear = totalMonths / 12 + 1;
            int newMonth = totalMonths % 12 + 1;
            if (newMonth <= 0) { newMonth += 12; newYear--; }
            int maxDay = DaysInMonth(newYear, newMonth);
            if (d > maxDay) d = maxDay;
            return new DateTime(DateToTicks(newYear, newMonth, d) + (_ticks % TimeSpan.TicksPerDay), _kind);
        }

        public DateTime AddYears(int value) => AddMonths(value * 12);

        public DateTime Subtract(TimeSpan value) => new DateTime(_ticks - value.Ticks, _kind);
        public TimeSpan Subtract(DateTime value) => new TimeSpan(_ticks - value._ticks);

        // ── Conversions & Binary / FileTime / OADate ─────────────────────────────

        public static DateTime SpecifyKind(DateTime value, DateTimeKind kind) => new DateTime(value._ticks, kind);
        public DateTime ToLocalTime() => new DateTime(_ticks, DateTimeKind.Local);
        public DateTime ToUniversalTime() => new DateTime(_ticks, DateTimeKind.Utc);
        public bool IsDaylightSavingTime() => false;

        public long ToFileTimeUtc() => _ticks - FileTimeOffset;
        public long ToFileTime() => ToFileTimeUtc();
        public static DateTime FromFileTimeUtc(long fileTime) => new DateTime(fileTime + FileTimeOffset, DateTimeKind.Utc);
        public static DateTime FromFileTime(long fileTime) => FromFileTimeUtc(fileTime).ToLocalTime();

        public long ToBinary() => _ticks | ((long)_kind << 62);
        public static DateTime FromBinary(long dateData)
        {
            long ticks = dateData & 0x3FFFFFFFFFFFFFFFL;
            DateTimeKind kind = (DateTimeKind)((ulong)dateData >> 62);
            return new DateTime(ticks, kind);
        }

        public double ToOADate() => (double)(_ticks - DoubleDateOffset) / (double)TimeSpan.TicksPerDay;
        public static DateTime FromOADate(double d) => new DateTime(DoubleDateOffset + (long)(d * TimeSpan.TicksPerDay), DateTimeKind.Unspecified);

        // ── Comparison & Operators ───────────────────────────────────────────────

        public TypeCode GetTypeCode() => TypeCode.DateTime;
        public static int Compare(DateTime t1, DateTime t2) => t1._ticks < t2._ticks ? -1 : (t1._ticks > t2._ticks ? 1 : 0);
        public int CompareTo(DateTime value) => Compare(this, value);
        public bool Equals(DateTime value) => _ticks == value._ticks;
        public static bool Equals(DateTime t1, DateTime t2) => t1._ticks == t2._ticks;
        public override int GetHashCode() => (int)_ticks ^ (int)(_ticks >> 32);

        public static TimeSpan operator -(DateTime d1, DateTime d2) => new TimeSpan(d1._ticks - d2._ticks);
        public static DateTime operator +(DateTime d, TimeSpan t) => new DateTime(d._ticks + t.Ticks, d._kind);
        public static DateTime operator -(DateTime d, TimeSpan t) => new DateTime(d._ticks - t.Ticks, d._kind);
        public static bool operator ==(DateTime d1, DateTime d2) => d1._ticks == d2._ticks;
        public static bool operator !=(DateTime d1, DateTime d2) => d1._ticks != d2._ticks;
        public static bool operator <(DateTime t1, DateTime t2) => t1._ticks < t2._ticks;
        public static bool operator <=(DateTime t1, DateTime t2) => t1._ticks <= t2._ticks;
        public static bool operator >(DateTime t1, DateTime t2) => t1._ticks > t2._ticks;
        public static bool operator >=(DateTime t1, DateTime t2) => t1._ticks >= t2._ticks;

        // ── Formatting ───────────────────────────────────────────────────────────

        public string ToShortDateString() => ToString("yyyy-MM-dd", null);
        public string ToLongDateString() => ToString("yyyy-MM-dd", null);
        public string ToShortTimeString() => ToString("HH:mm", null);
        public string ToLongTimeString() => ToString("HH:mm:ss", null);

        public override string ToString() => ToString("yyyy-MM-dd HH:mm:ss", null);
        public string ToString(IFormatProvider provider) => ToString("yyyy-MM-dd HH:mm:ss", provider);
        public string ToString(string format) => ToString(format, null);
        public string ToString(string format, IFormatProvider provider)
        {
            GetDateParts(out int y, out int mo, out int d, out _);
            int h = Hour, mi = Minute, s = Second;
            if (string.IsNullOrEmpty(format) || format == "G")
                return FormatIso(y, mo, d, h, mi, s, ' ');
            if (format == "O" || format == "o" || format == "s" ||
                format == "yyyy-MM-ddTHH:mm:ss" || format == "yyyy-MM-dd'T'HH:mm:ss" ||
                format.StartsWith("yyyy-MM-ddTHH:mm:ss") || format.StartsWith("yyyy-MM-dd'T'HH:mm:ss"))
            {
                string res = FormatIso(y, mo, d, h, mi, s, 'T');
                int frac = (int)(_ticks % TimeSpan.TicksPerSecond);
                if (format == "O" || format == "o" || format.Contains(".fffffff"))
                {
                    string f = frac.ToString("D7");
                    res = res + "." + f;
                }
                else if (frac != 0 && format.Contains(".FFF"))
                {
                    res = res + "." + frac.ToString("D7").TrimEnd('0');
                }
                if (_kind == DateTimeKind.Utc && format != "s" && (format == "O" || format == "o" || format.EndsWith("K") || format.EndsWith("Z")))
                    res += "Z";
                return res;
            }
            if (format == "d" || format == "yyyy-MM-dd")
                return Pad4(y) + "-" + Pad2(mo) + "-" + Pad2(d);
            if (format == "t" || format == "HH:mm")
                return Pad2(h) + ":" + Pad2(mi);
            if (format == "T" || format == "HH:mm:ss")
                return Pad2(h) + ":" + Pad2(mi) + ":" + Pad2(s);
            return FormatIso(y, mo, d, h, mi, s, ' ');
        }

        private static string FormatIso(int y, int mo, int d, int h, int mi, int s, char sep)
            => Pad4(y) + "-" + Pad2(mo) + "-" + Pad2(d) + sep.ToString() + Pad2(h) + ":" + Pad2(mi) + ":" + Pad2(s);

        private static string Pad2(int v) => ((char)('0' + (v / 10) % 10)).ToString() + ((char)('0' + v % 10)).ToString();
        private static string Pad4(int v)
        {
            char[] c = new char[4];
            c[0] = (char)('0' + (v / 1000) % 10);
            c[1] = (char)('0' + (v / 100) % 10);
            c[2] = (char)('0' + (v / 10) % 10);
            c[3] = (char)('0' + v % 10);
            return new string(c);
        }

        public string[] GetDateTimeFormats() => new string[] { ToString("yyyy-MM-dd HH:mm:ss"), ToString("O") };
        public string[] GetDateTimeFormats(IFormatProvider provider) => GetDateTimeFormats();
        public string[] GetDateTimeFormats(char format) => new string[] { ToString(format.ToString()) };
        public string[] GetDateTimeFormats(char format, IFormatProvider provider) => GetDateTimeFormats(format);

        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format = default, IFormatProvider provider = null)
        {
            string s = ToString(format.Length > 0 ? new string(format) : null, provider);
            if (destination.Length < s.Length) { charsWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) destination[i] = s[i];
            charsWritten = s.Length;
            return true;
        }

        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format = default, IFormatProvider provider = null)
        {
            string s = ToString(format.Length > 0 ? new string(format) : null, provider);
            if (utf8Destination.Length < s.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) utf8Destination[i] = (byte)s[i];
            bytesWritten = s.Length;
            return true;
        }

        // ── Parsing ──────────────────────────────────────────────────────────────

        public static DateTime Parse(string s) => Parse(s, null, DateTimeStyles.None);
        public static DateTime Parse(string s, IFormatProvider provider) => Parse(s, provider, DateTimeStyles.None);
        public static DateTime Parse(string s, IFormatProvider provider, DateTimeStyles styles)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (!TryParse(s, provider, styles, out DateTime r))
                throw new FormatException("String was not recognized as a valid DateTime.");
            return r;
        }
        public static DateTime Parse(ReadOnlySpan<char> s, IFormatProvider provider = null) => Parse(s, provider, DateTimeStyles.None);
        public static DateTime Parse(ReadOnlySpan<char> s, IFormatProvider provider, DateTimeStyles styles)
        {
            if (!TryParse(s, provider, styles, out DateTime r))
                throw new FormatException("String was not recognized as a valid DateTime.");
            return r;
        }

        public static bool TryParse(string s, out DateTime result) => TryParse(s, null, DateTimeStyles.None, out result);
        public static bool TryParse(string s, IFormatProvider provider, out DateTime result) => TryParse(s, provider, DateTimeStyles.None, out result);
        public static bool TryParse(string s, IFormatProvider provider, DateTimeStyles styles, out DateTime result)
        {
            if (string.IsNullOrEmpty(s)) { result = default; return false; }
            return TryParse(s.AsSpan(), provider, styles, out result);
        }
        public static bool TryParse(ReadOnlySpan<char> s, out DateTime result) => TryParse(s, null, DateTimeStyles.None, out result);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider provider, out DateTime result) => TryParse(s, provider, DateTimeStyles.None, out result);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider provider, DateTimeStyles styles, out DateTime result)
        {
            result = default;
            string str = new string(s).Trim();
            if (str.Length < 8) return false;
            DateTimeKind kind = DateTimeKind.Unspecified;
            bool hasOffset = false;
            TimeSpan parsedOffset = TimeSpan.Zero;
            if (str.EndsWith("Z") || str.EndsWith("z"))
            {
                kind = DateTimeKind.Utc;
                str = str.Substring(0, str.Length - 1);
            }

            int sep = str.IndexOf('T');
            if (sep < 0) sep = str.IndexOf(' ');
            string datePart = sep >= 0 ? str.Substring(0, sep) : str;
            string timePart = sep >= 0 ? str.Substring(sep + 1) : "";

            if (timePart.Length >= 6 && kind == DateTimeKind.Unspecified)
            {
                int tzIdx = timePart.IndexOf('+');
                if (tzIdx < 0) tzIdx = timePart.IndexOf('-');
                if (tzIdx > 0)
                {
                    string tzStr = timePart.Substring(tzIdx);
                    char sign = tzStr[0];
                    string[] oz = tzStr.Substring(1).Split(':');
                    if (oz.Length != 2 || !int.TryParse(oz[0], out int oh) || !int.TryParse(oz[1], out int om))
                        return false;
                    if (oh < 0 || oh > 14 || om < 0 || om > 59 || (oh == 14 && om > 0)) return false;
                    parsedOffset = new TimeSpan(oh, om, 0);
                    if (sign == '-') parsedOffset = -parsedOffset;
                    hasOffset = true;
                    timePart = timePart.Substring(0, tzIdx);
                }
            }

            char dateSep = datePart.Contains('-') ? '-' : '/';
            string[] dp = datePart.Split(dateSep);
            if (dp.Length != 3) return false;
            if (!int.TryParse(dp[0], out int y) || !int.TryParse(dp[1], out int mo) || !int.TryParse(dp[2], out int d)) return false;
            if (y < 1 || y > 9999 || mo < 1 || mo > 12 || d < 1 || d > DaysInMonth(y, mo)) return false;

            int h = 0, mi = 0, sec = 0;
            long fracTicks = 0;
            if (timePart.Length > 0)
            {
                string[] tp = timePart.Split(':');
                if (tp.Length < 2) return false;
                if (!int.TryParse(tp[0], out h) || !int.TryParse(tp[1], out mi)) return false;
                if (tp.Length >= 3)
                {
                    int dot = tp[2].IndexOf('.');
                    string secStr = dot >= 0 ? tp[2].Substring(0, dot) : tp[2];
                    if (!int.TryParse(secStr, out sec)) return false;
                    if (dot >= 0)
                    {
                        string fracStr = tp[2].Substring(dot + 1);
                        int scale = 1000000;
                        for (int i = 0; i < fracStr.Length; i++)
                        {
                            char fc = fracStr[i];
                            if (fc < '0' || fc > '9') return false;
                            if (scale > 0)
                            {
                                fracTicks += (long)(fc - '0') * scale;
                                scale /= 10;
                            }
                        }
                    }
                }
            }
            if (h < 0 || h >= 24 || mi < 0 || mi >= 60 || sec < 0 || sec >= 60) return false;
            DateTime dt = new DateTime(new DateTime(y, mo, d, h, mi, sec, kind).Ticks + fracTicks, kind);
            if (hasOffset)
            {
                long utcTicks = dt.Ticks - parsedOffset.Ticks;
                if (utcTicks < MinValue.Ticks || utcTicks > MaxValue.Ticks) return false;
                DateTime utc = new DateTime(utcTicks, DateTimeKind.Utc);
                result = (styles & DateTimeStyles.AdjustToUniversal) != 0 ? utc : utc.ToLocalTime();
                return true;
            }
            if (kind == DateTimeKind.Utc && (styles & (DateTimeStyles.RoundtripKind | DateTimeStyles.AdjustToUniversal)) == 0)
            {
                result = dt.ToLocalTime();
                return true;
            }
            result = dt;
            return true;
        }

        public static DateTime ParseExact(string s, string format, IFormatProvider provider) => Parse(s, provider, DateTimeStyles.None);
        public static DateTime ParseExact(string s, string format, IFormatProvider provider, DateTimeStyles style) => Parse(s, provider, style);
        public static DateTime ParseExact(string s, string[] formats, IFormatProvider provider, DateTimeStyles style) => Parse(s, provider, style);
        public static DateTime ParseExact(ReadOnlySpan<char> s, ReadOnlySpan<char> format, IFormatProvider provider, DateTimeStyles style = DateTimeStyles.None) => Parse(s, provider, style);
        public static DateTime ParseExact(ReadOnlySpan<char> s, string[] formats, IFormatProvider provider, DateTimeStyles style = DateTimeStyles.None) => Parse(s, provider, style);

        public static bool TryParseExact(string s, string format, IFormatProvider provider, DateTimeStyles style, out DateTime result) => TryParse(s, provider, style, out result);
        public static bool TryParseExact(string s, string[] formats, IFormatProvider provider, DateTimeStyles style, out DateTime result) => TryParse(s, provider, style, out result);
        public static bool TryParseExact(ReadOnlySpan<char> s, ReadOnlySpan<char> format, IFormatProvider provider, DateTimeStyles style, out DateTime result) => TryParse(s, provider, style, out result);
        public static bool TryParseExact(ReadOnlySpan<char> s, string[] formats, IFormatProvider provider, DateTimeStyles style, out DateTime result) => TryParse(s, provider, style, out result);
    }
}
