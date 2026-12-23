using System.Globalization;

namespace System
{
    /// <summary>表示不含日期部分的一天中的时间（00:00:00 ~ 23:59:59.9999999，对齐 .NET 11 System.TimeOnly）。</summary>
    public readonly struct TimeOnly : IComparable, IComparable<TimeOnly>, IEquatable<TimeOnly>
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

        public static TimeOnly MinValue => new TimeOnly(0);
        public static TimeOnly MaxValue => new TimeOnly(TimeSpan.TicksPerDay - 1);

        public TimeSpan ToTimeSpan() => new TimeSpan(_ticks);
        public static TimeOnly FromDateTime(DateTime dateTime) => new TimeOnly(dateTime.Ticks % TimeSpan.TicksPerDay);
        public static TimeOnly FromTimeSpan(TimeSpan timeSpan) => new TimeOnly(timeSpan.Ticks);

        public TimeOnly Add(TimeSpan value) => Add(value, out _);

        public TimeOnly Add(TimeSpan value, out int wrappedDays)
        {
            if (value.Ticks > long.MaxValue - _ticks || value.Ticks < long.MinValue + _ticks)
                throw new ArgumentOutOfRangeException("value", "The resulting time is out of range.");
            long total = _ticks + value.Ticks;
            long days;
            if (total >= 0) days = total / TimeSpan.TicksPerDay;
            else days = -((-total + TimeSpan.TicksPerDay - 1) / TimeSpan.TicksPerDay);
            wrappedDays = (int)days;
            long rem = total - days * TimeSpan.TicksPerDay;
            return new TimeOnly(rem);
        }

        public TimeOnly AddHours(double value) => AddHours(value, out _);

        public TimeOnly AddHours(double value, out int wrappedDays)
            => AddChecked(value * TimeSpan.TicksPerHour, out wrappedDays);

        public TimeOnly AddMinutes(double value) => AddMinutes(value, out _);

        public TimeOnly AddMinutes(double value, out int wrappedDays)
            => AddChecked(value * TimeSpan.TicksPerMinute, out wrappedDays);

        private TimeOnly AddChecked(double ticks, out int wrappedDays)
        {
            if (double.IsNaN(ticks) || double.IsInfinity(ticks) || ticks < (double)long.MinValue || ticks > (double)long.MaxValue)
            {
                wrappedDays = 0;
                throw new ArgumentOutOfRangeException("value", "The resulting time is out of range.");
            }
            long delta = (long)ticks;
            return Add(new TimeSpan(delta), out wrappedDays);
        }

        public bool IsBetween(TimeOnly start, TimeOnly end)
        {
            if (start._ticks <= end._ticks)
                return _ticks >= start._ticks && _ticks <= end._ticks;
            return _ticks >= start._ticks || _ticks <= end._ticks;
        }

        public int CompareTo(TimeOnly value) => _ticks < value._ticks ? -1 : (_ticks > value._ticks ? 1 : 0);

        public int CompareTo(object obj)
        {
            if (obj == null) return 1;
            if (obj is TimeOnly value) return CompareTo(value);
            throw new ArgumentException("Object must be of type TimeOnly.");
        }

        public bool Equals(TimeOnly value) => _ticks == value._ticks;
        public override bool Equals(object obj)
        {
            if (obj is TimeOnly value) return CompareTo(value) == 0;
            return false;
        }
        public override int GetHashCode() => (int)_ticks ^ (int)(_ticks >> 32);

        public static bool operator ==(TimeOnly left, TimeOnly right) => left._ticks == right._ticks;
        public static bool operator !=(TimeOnly left, TimeOnly right) => left._ticks != right._ticks;
        public static bool operator <(TimeOnly left, TimeOnly right) => left._ticks < right._ticks;
        public static bool operator <=(TimeOnly left, TimeOnly right) => left._ticks <= right._ticks;
        public static bool operator >(TimeOnly left, TimeOnly right) => left._ticks > right._ticks;
        public static bool operator >=(TimeOnly left, TimeOnly right) => left._ticks >= right._ticks;
        public static TimeSpan operator -(TimeOnly left, TimeOnly right) => new TimeSpan(left._ticks - right._ticks);

        public void Deconstruct(out int hour, out int minute)
        {
            hour = Hour;
            minute = Minute;
        }

        public void Deconstruct(out int hour, out int minute, out int second)
        {
            hour = Hour;
            minute = Minute;
            second = Second;
        }

        public void Deconstruct(out int hour, out int minute, out int second, out int millisecond)
        {
            hour = Hour;
            minute = Minute;
            second = Second;
            millisecond = Millisecond;
        }

        public void Deconstruct(out int hour, out int minute, out int second, out int millisecond, out int microsecond)
        {
            hour = Hour;
            minute = Minute;
            second = Second;
            millisecond = Millisecond;
            microsecond = Microsecond;
        }

        // ── Formatting ───────────────────────────────────────────────────────────

        public override string ToString() => ToString("t", null);
        public string ToString(IFormatProvider provider) => ToString("t", provider);
        public string ToString(string format) => ToString(format, null);
        public string ToString(string format, IFormatProvider provider) => DateOnlyTimeOnlyFormat.FormatTime(this, format, provider);
        public string ToShortTimeString() => ToString("t", null);
        public string ToLongTimeString() => ToString("T", null);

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

        public static TimeOnly Parse(string s) => Parse(s, null, DateTimeStyles.None);
        public static TimeOnly Parse(string s, IFormatProvider provider) => Parse(s, provider, DateTimeStyles.None);
        public static TimeOnly Parse(string s, IFormatProvider provider, DateTimeStyles styles)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (!TryParse(s, provider, styles, out TimeOnly result))
                throw new FormatException("String was not recognized as a valid TimeOnly.");
            return result;
        }

        public static TimeOnly Parse(ReadOnlySpan<char> s, IFormatProvider provider = null) => Parse(s, provider, DateTimeStyles.None);
        public static TimeOnly Parse(ReadOnlySpan<char> s, IFormatProvider provider, DateTimeStyles styles)
            => Parse(new string(s), provider, styles);

        public static bool TryParse(string s, out TimeOnly result) => TryParse(s, null, DateTimeStyles.None, out result);
        public static bool TryParse(string s, IFormatProvider provider, out TimeOnly result) => TryParse(s, provider, DateTimeStyles.None, out result);
        public static bool TryParse(string s, IFormatProvider provider, DateTimeStyles styles, out TimeOnly result)
        {
            result = default;
            if (s == null) return false;
            return DateOnlyTimeOnlyFormat.TryParseTimeFlexible(s, provider, styles, out result);
        }

        public static bool TryParse(ReadOnlySpan<char> s, out TimeOnly result) => TryParse(s, null, DateTimeStyles.None, out result);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider provider, out TimeOnly result) => TryParse(s, provider, DateTimeStyles.None, out result);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider provider, DateTimeStyles styles, out TimeOnly result)
            => TryParse(new string(s), provider, styles, out result);

        private static DateTimeFormatInfo FormatInfo(IFormatProvider provider)
        {
            if (provider is DateTimeFormatInfo dfi) return dfi;
            if (provider is CultureInfo culture) return culture.DateTimeFormat;
            return CultureInfo.InvariantCulture.DateTimeFormat;
        }

        public static TimeOnly ParseExact(string s, string format)
            => ParseExact(s, format, null, DateTimeStyles.None);
        public static TimeOnly ParseExact(string s, string format, IFormatProvider provider, DateTimeStyles style)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (format == null) throw new ArgumentNullException("format");
            if (!DateOnlyTimeOnlyFormat.TryParseTimeFormat(s, format, FormatInfo(provider), style, true, out TimeOnly result))
                throw new FormatException("String was not recognized as a valid TimeOnly.");
            return result;
        }
        public static TimeOnly ParseExact(string s, string[] formats)
            => ParseExact(s, formats, null, DateTimeStyles.None);
        public static TimeOnly ParseExact(string s, string[] formats, IFormatProvider provider, DateTimeStyles style)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (formats == null) throw new ArgumentNullException("formats");
            DateTimeFormatInfo dfi = FormatInfo(provider);
            for (int i = 0; i < formats.Length; i++)
            {
                if (formats[i] != null && DateOnlyTimeOnlyFormat.TryParseTimeFormat(s, formats[i], dfi, style, true, out TimeOnly result))
                    return result;
            }
            throw new FormatException("String was not recognized as a valid TimeOnly.");
        }
        public static TimeOnly ParseExact(ReadOnlySpan<char> s, ReadOnlySpan<char> format, IFormatProvider provider = null, DateTimeStyles style = DateTimeStyles.None)
            => ParseExact(new string(s), new string(format), provider, style);
        public static TimeOnly ParseExact(ReadOnlySpan<char> s, string[] formats)
            => ParseExact(new string(s), formats, null, DateTimeStyles.None);
        public static TimeOnly ParseExact(ReadOnlySpan<char> s, string[] formats, IFormatProvider provider = null, DateTimeStyles style = DateTimeStyles.None)
            => ParseExact(new string(s), formats, provider, style);

        public static bool TryParseExact(string s, string format, out TimeOnly result)
            => TryParseExact(s, format, null, DateTimeStyles.None, out result);
        public static bool TryParseExact(string s, string format, IFormatProvider provider, DateTimeStyles style, out TimeOnly result)
        {
            result = default;
            if (s == null || format == null) return false;
            return DateOnlyTimeOnlyFormat.TryParseTimeFormat(s, format, FormatInfo(provider), style, true, out result);
        }
        public static bool TryParseExact(string s, string[] formats, out TimeOnly result)
            => TryParseExact(s, formats, null, DateTimeStyles.None, out result);
        public static bool TryParseExact(string s, string[] formats, IFormatProvider provider, DateTimeStyles style, out TimeOnly result)
        {
            result = default;
            if (s == null || formats == null) return false;
            DateTimeFormatInfo dfi = FormatInfo(provider);
            for (int i = 0; i < formats.Length; i++)
            {
                if (formats[i] != null && DateOnlyTimeOnlyFormat.TryParseTimeFormat(s, formats[i], dfi, style, true, out result))
                    return true;
            }
            return false;
        }
        public static bool TryParseExact(ReadOnlySpan<char> s, ReadOnlySpan<char> format, out TimeOnly result)
            => TryParseExact(new string(s), new string(format), null, DateTimeStyles.None, out result);
        public static bool TryParseExact(ReadOnlySpan<char> s, ReadOnlySpan<char> format, IFormatProvider provider, DateTimeStyles style, out TimeOnly result)
            => TryParseExact(new string(s), new string(format), provider, style, out result);
        public static bool TryParseExact(ReadOnlySpan<char> s, string[] formats, out TimeOnly result)
            => TryParseExact(new string(s), formats, null, DateTimeStyles.None, out result);
        public static bool TryParseExact(ReadOnlySpan<char> s, string[] formats, IFormatProvider provider, DateTimeStyles style, out TimeOnly result)
            => TryParseExact(new string(s), formats, provider, style, out result);
    }
}
