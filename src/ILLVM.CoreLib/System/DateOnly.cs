using System.Globalization;

namespace System
{
    /// <summary>表示不含时间部分的公历日期（0001-01-01 ~ 9999-12-31，对齐 .NET 11 System.DateOnly）。</summary>
    public readonly struct DateOnly : IComparable, IComparable<DateOnly>, IEquatable<DateOnly>
    {
        private readonly int _dayNumber;

        public DateOnly(int year, int month, int day)
        {
            _dayNumber = DateTime.DateToDays(year, month, day);
        }

        public DateOnly(int year, int month, int day, Calendar calendar)
        {
            if (calendar == null) throw new ArgumentNullException("calendar");
            DateTime dt = calendar.ToDateTime(year, month, day, 0, 0, 0, 0);
            _dayNumber = (int)(dt.Ticks / TimeSpan.TicksPerDay);
        }

        internal DateOnly(int dayNumber) => _dayNumber = dayNumber;

        public int DayNumber => _dayNumber;
        public int Year => new DateTime((long)_dayNumber * TimeSpan.TicksPerDay).Year;
        public int Month => new DateTime((long)_dayNumber * TimeSpan.TicksPerDay).Month;
        public int Day => new DateTime((long)_dayNumber * TimeSpan.TicksPerDay).Day;
        public DayOfWeek DayOfWeek => (DayOfWeek)((_dayNumber + 1) % 7);
        public int DayOfYear => _dayNumber - DateTime.DateToDays(Year, 1, 1) + 1;

        public static DateOnly MinValue => new DateOnly(DateTime.DateToDays(1, 1, 1));
        public static DateOnly MaxValue => new DateOnly(DateTime.DateToDays(9999, 12, 31));

        public static DateOnly FromDateTime(DateTime dateTime) => new DateOnly((int)(dateTime.Ticks / TimeSpan.TicksPerDay));
        public static DateOnly FromDayNumber(int dayNumber)
        {
            if (dayNumber < MinValue._dayNumber || dayNumber > MaxValue._dayNumber)
                throw new ArgumentOutOfRangeException("dayNumber");
            return new DateOnly(dayNumber);
        }

        public DateTime ToDateTime(TimeOnly time) => ToDateTime(time, DateTimeKind.Unspecified);

        public DateTime ToDateTime(TimeOnly time, DateTimeKind kind)
            => new DateTime((long)_dayNumber * TimeSpan.TicksPerDay + time.Ticks, kind);

        public DateOnly AddDays(int value)
        {
            long n = (long)_dayNumber + value;
            if (n < MinValue._dayNumber || n > MaxValue._dayNumber)
                throw new ArgumentOutOfRangeException("value", "The resulting date is out of range.");
            return new DateOnly((int)n);
        }

        public DateOnly AddMonths(int value)
        {
            int year = Year;
            int month = Month;
            int day = Day;
            long total = (long)(year - 1) * 12 + (month - 1) + value;
            if (total < 0 || total >= 9999L * 12)
                throw new ArgumentOutOfRangeException("value", "The resulting date is out of range.");
            int newYear = (int)(total / 12) + 1;
            int newMonth = (int)(total % 12) + 1;
            int maxDay = DateTime.DaysInMonth(newYear, newMonth);
            if (day > maxDay) day = maxDay;
            return new DateOnly(newYear, newMonth, day);
        }

        public DateOnly AddYears(int value)
        {
            long total = (long)Year - 1 + value;
            if (total < 0 || total > 9998)
                throw new ArgumentOutOfRangeException("value", "The resulting date is out of range.");
            return AddMonths(value * 12);
        }

        public int CompareTo(DateOnly value) => _dayNumber < value._dayNumber ? -1 : (_dayNumber > value._dayNumber ? 1 : 0);

        public int CompareTo(object obj)
        {
            if (obj == null) return 1;
            if (obj is DateOnly value) return CompareTo(value);
            throw new ArgumentException("Object must be of type DateOnly.");
        }

        public bool Equals(DateOnly value) => _dayNumber == value._dayNumber;
        public override bool Equals(object obj)
        {
            if (obj is DateOnly value) return CompareTo(value) == 0;
            return false;
        }
        public override int GetHashCode() => _dayNumber;

        public static bool operator ==(DateOnly left, DateOnly right) => left._dayNumber == right._dayNumber;
        public static bool operator !=(DateOnly left, DateOnly right) => left._dayNumber != right._dayNumber;
        public static bool operator <(DateOnly left, DateOnly right) => left._dayNumber < right._dayNumber;
        public static bool operator <=(DateOnly left, DateOnly right) => left._dayNumber <= right._dayNumber;
        public static bool operator >(DateOnly left, DateOnly right) => left._dayNumber > right._dayNumber;
        public static bool operator >=(DateOnly left, DateOnly right) => left._dayNumber >= right._dayNumber;

        public void Deconstruct(out int year, out int month, out int day)
        {
            year = Year;
            month = Month;
            day = Day;
        }

        // ── Formatting ───────────────────────────────────────────────────────────

        public override string ToString() => ToString("d", null);
        public string ToString(IFormatProvider provider) => ToString("d", provider);
        public string ToString(string format) => ToString(format, null);
        public string ToString(string format, IFormatProvider provider) => DateOnlyTimeOnlyFormat.FormatDate(this, format, provider);
        public string ToShortDateString() => ToString("d", null);
        public string ToLongDateString() => ToString("D", null);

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

        public static DateOnly Parse(string s) => Parse(s, null, DateTimeStyles.None);
        public static DateOnly Parse(string s, IFormatProvider provider) => Parse(s, provider, DateTimeStyles.None);
        public static DateOnly Parse(string s, IFormatProvider provider, DateTimeStyles styles)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (!TryParse(s, provider, styles, out DateOnly result))
                throw new FormatException("String was not recognized as a valid DateOnly.");
            return result;
        }

        public static DateOnly Parse(ReadOnlySpan<char> s, IFormatProvider provider = null) => Parse(s, provider, DateTimeStyles.None);
        public static DateOnly Parse(ReadOnlySpan<char> s, IFormatProvider provider, DateTimeStyles styles)
            => Parse(new string(s), provider, styles);

        public static bool TryParse(string s, out DateOnly result) => TryParse(s, null, DateTimeStyles.None, out result);
        public static bool TryParse(string s, IFormatProvider provider, out DateOnly result) => TryParse(s, provider, DateTimeStyles.None, out result);
        public static bool TryParse(string s, IFormatProvider provider, DateTimeStyles styles, out DateOnly result)
        {
            result = default;
            if (s == null) return false;
            return DateOnlyTimeOnlyFormat.TryParseDateFlexible(s, provider, styles, out result);
        }

        public static bool TryParse(ReadOnlySpan<char> s, out DateOnly result) => TryParse(s, null, DateTimeStyles.None, out result);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider provider, out DateOnly result) => TryParse(s, provider, DateTimeStyles.None, out result);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider provider, DateTimeStyles styles, out DateOnly result)
            => TryParse(new string(s), provider, styles, out result);

        private static DateTimeFormatInfo FormatInfo(IFormatProvider provider)
        {
            if (provider is DateTimeFormatInfo dfi) return dfi;
            if (provider is CultureInfo culture) return culture.DateTimeFormat;
            return CultureInfo.InvariantCulture.DateTimeFormat;
        }

        public static DateOnly ParseExact(string s, string format)
            => ParseExact(s, format, null, DateTimeStyles.None);
        public static DateOnly ParseExact(string s, string format, IFormatProvider provider, DateTimeStyles style)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (format == null) throw new ArgumentNullException("format");
            if (!DateOnlyTimeOnlyFormat.TryParseDateFormat(s, format, FormatInfo(provider), style, true, out DateOnly result))
                throw new FormatException("String was not recognized as a valid DateOnly.");
            return result;
        }
        public static DateOnly ParseExact(string s, string[] formats)
            => ParseExact(s, formats, null, DateTimeStyles.None);
        public static DateOnly ParseExact(string s, string[] formats, IFormatProvider provider, DateTimeStyles style)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (formats == null) throw new ArgumentNullException("formats");
            DateTimeFormatInfo dfi = FormatInfo(provider);
            for (int i = 0; i < formats.Length; i++)
            {
                if (formats[i] != null && DateOnlyTimeOnlyFormat.TryParseDateFormat(s, formats[i], dfi, style, true, out DateOnly result))
                    return result;
            }
            throw new FormatException("String was not recognized as a valid DateOnly.");
        }
        public static DateOnly ParseExact(ReadOnlySpan<char> s, ReadOnlySpan<char> format, IFormatProvider provider = null, DateTimeStyles style = DateTimeStyles.None)
            => ParseExact(new string(s), new string(format), provider, style);
        public static DateOnly ParseExact(ReadOnlySpan<char> s, string[] formats)
            => ParseExact(new string(s), formats, null, DateTimeStyles.None);
        public static DateOnly ParseExact(ReadOnlySpan<char> s, string[] formats, IFormatProvider provider = null, DateTimeStyles style = DateTimeStyles.None)
            => ParseExact(new string(s), formats, provider, style);

        public static bool TryParseExact(string s, string format, out DateOnly result)
            => TryParseExact(s, format, null, DateTimeStyles.None, out result);
        public static bool TryParseExact(string s, string format, IFormatProvider provider, DateTimeStyles style, out DateOnly result)
        {
            result = default;
            if (s == null || format == null) return false;
            return DateOnlyTimeOnlyFormat.TryParseDateFormat(s, format, FormatInfo(provider), style, true, out result);
        }
        public static bool TryParseExact(string s, string[] formats, out DateOnly result)
            => TryParseExact(s, formats, null, DateTimeStyles.None, out result);
        public static bool TryParseExact(string s, string[] formats, IFormatProvider provider, DateTimeStyles style, out DateOnly result)
        {
            result = default;
            if (s == null || formats == null) return false;
            DateTimeFormatInfo dfi = FormatInfo(provider);
            for (int i = 0; i < formats.Length; i++)
            {
                if (formats[i] != null && DateOnlyTimeOnlyFormat.TryParseDateFormat(s, formats[i], dfi, style, true, out result))
                    return true;
            }
            return false;
        }
        public static bool TryParseExact(ReadOnlySpan<char> s, ReadOnlySpan<char> format, out DateOnly result)
            => TryParseExact(new string(s), new string(format), null, DateTimeStyles.None, out result);
        public static bool TryParseExact(ReadOnlySpan<char> s, ReadOnlySpan<char> format, IFormatProvider provider, DateTimeStyles style, out DateOnly result)
            => TryParseExact(new string(s), new string(format), provider, style, out result);
        public static bool TryParseExact(ReadOnlySpan<char> s, string[] formats, out DateOnly result)
            => TryParseExact(new string(s), formats, null, DateTimeStyles.None, out result);
        public static bool TryParseExact(ReadOnlySpan<char> s, string[] formats, IFormatProvider provider, DateTimeStyles style, out DateOnly result)
            => TryParseExact(new string(s), formats, provider, style, out result);
    }
}
