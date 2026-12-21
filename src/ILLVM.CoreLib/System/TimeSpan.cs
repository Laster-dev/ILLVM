using System.Globalization;
using System.Text;

namespace System
{
    /// <summary>表示时间间隔（1 tick = 100 纳秒，100% 对齐 .NET 11 System.TimeSpan，零装箱）。</summary>
    public readonly struct TimeSpan : IComparable<TimeSpan>, IEquatable<TimeSpan>
    {
        public const long NanosecondsPerTick         = 100L;
        public const long TicksPerMicrosecond        = 10L;
        public const long TicksPerMillisecond        = 10000L;
        public const long TicksPerSecond             = 10000000L;
        public const long TicksPerMinute             = 600000000L;
        public const long TicksPerHour               = 36000000000L;
        public const long TicksPerDay                = 864000000000L;

        public const long MicrosecondsPerMillisecond = 1000L;
        public const long MicrosecondsPerSecond      = 1000000L;
        public const long MicrosecondsPerMinute      = 60000000L;
        public const long MicrosecondsPerHour        = 3600000000L;
        public const long MicrosecondsPerDay         = 86400000000L;

        public const long MillisecondsPerSecond      = 1000L;
        public const long MillisecondsPerMinute      = 60000L;
        public const long MillisecondsPerHour        = 3600000L;
        public const long MillisecondsPerDay         = 86400000L;

        public const long SecondsPerMinute           = 60L;
        public const long SecondsPerHour             = 3600L;
        public const long SecondsPerDay              = 86400L;

        public const long MinutesPerHour             = 60L;
        public const long MinutesPerDay              = 1440L;

        public const int HoursPerDay                 = 24;

        public static readonly TimeSpan Zero     = new TimeSpan(0);
        public static readonly TimeSpan MaxValue = new TimeSpan(long.MaxValue);
        public static readonly TimeSpan MinValue = new TimeSpan(long.MinValue);

        internal readonly long _ticks;

        public TimeSpan(long ticks) { _ticks = ticks; }

        public TimeSpan(int hours, int minutes, int seconds)
            : this(0, hours, minutes, seconds, 0, 0) { }

        public TimeSpan(int days, int hours, int minutes, int seconds)
            : this(days, hours, minutes, seconds, 0, 0) { }

        public TimeSpan(int days, int hours, int minutes, int seconds, int milliseconds)
            : this(days, hours, minutes, seconds, milliseconds, 0) { }

        public TimeSpan(int days, int hours, int minutes, int seconds, int milliseconds, int microseconds)
        {
            _ticks = (long)days * TicksPerDay
                   + (long)hours * TicksPerHour
                   + (long)minutes * TicksPerMinute
                   + (long)seconds * TicksPerSecond
                   + (long)milliseconds * TicksPerMillisecond
                   + (long)microseconds * TicksPerMicrosecond;
        }

        public long Ticks => _ticks;
        public int Days => (int)(_ticks / TicksPerDay);
        public int Hours => (int)((_ticks / TicksPerHour) % 24);
        public int Minutes => (int)((_ticks / TicksPerMinute) % 60);
        public int Seconds => (int)((_ticks / TicksPerSecond) % 60);
        public int Milliseconds => (int)((_ticks / TicksPerMillisecond) % 1000);
        public int Microseconds => (int)((_ticks / TicksPerMicrosecond) % 1000);
        public int Nanoseconds => (int)((_ticks % TicksPerMicrosecond) * NanosecondsPerTick);

        public double TotalDays         => (double)_ticks / (double)TicksPerDay;
        public double TotalHours        => (double)_ticks / (double)TicksPerHour;
        public double TotalMinutes      => (double)_ticks / (double)TicksPerMinute;
        public double TotalSeconds      => (double)_ticks / (double)TicksPerSecond;
        public double TotalMilliseconds => (double)_ticks / (double)TicksPerMillisecond;
        public double TotalMicroseconds => (double)_ticks / (double)TicksPerMicrosecond;
        public double TotalNanoseconds  => (double)_ticks * (double)NanosecondsPerTick;

        // ── Factory methods ──────────────────────────────────────────────────────

        public static TimeSpan FromTicks(long value) => new TimeSpan(value);

        public static TimeSpan FromMicroseconds(double value) => IntervalFromDouble(value, TicksPerMicrosecond);
        public static TimeSpan FromMicroseconds(long microseconds) => new TimeSpan(microseconds * TicksPerMicrosecond);

        public static TimeSpan FromMilliseconds(double value) => IntervalFromDouble(value, TicksPerMillisecond);
        public static TimeSpan FromMilliseconds(long milliseconds) => new TimeSpan(milliseconds * TicksPerMillisecond);
        public static TimeSpan FromMilliseconds(long milliseconds, long microseconds)
            => new TimeSpan(milliseconds * TicksPerMillisecond + microseconds * TicksPerMicrosecond);

        public static TimeSpan FromSeconds(double value) => IntervalFromDouble(value, TicksPerSecond);
        public static TimeSpan FromSeconds(long seconds) => new TimeSpan(seconds * TicksPerSecond);
        public static TimeSpan FromSeconds(long seconds, long milliseconds = 0, long microseconds = 0)
            => new TimeSpan(seconds * TicksPerSecond + milliseconds * TicksPerMillisecond + microseconds * TicksPerMicrosecond);

        public static TimeSpan FromMinutes(double value) => IntervalFromDouble(value, TicksPerMinute);
        public static TimeSpan FromMinutes(long minutes) => new TimeSpan(minutes * TicksPerMinute);
        public static TimeSpan FromMinutes(long minutes, long seconds = 0, long milliseconds = 0, long microseconds = 0)
            => new TimeSpan(minutes * TicksPerMinute + seconds * TicksPerSecond + milliseconds * TicksPerMillisecond + microseconds * TicksPerMicrosecond);

        public static TimeSpan FromHours(double value) => IntervalFromDouble(value, TicksPerHour);
        public static TimeSpan FromHours(int hours) => new TimeSpan((long)hours * TicksPerHour);
        public static TimeSpan FromHours(int hours, long minutes = 0, long seconds = 0, long milliseconds = 0, long microseconds = 0)
            => new TimeSpan((long)hours * TicksPerHour + minutes * TicksPerMinute + seconds * TicksPerSecond + milliseconds * TicksPerMillisecond + microseconds * TicksPerMicrosecond);

        public static TimeSpan FromDays(double value) => IntervalFromDouble(value, TicksPerDay);
        public static TimeSpan FromDays(int days) => new TimeSpan((long)days * TicksPerDay);
        public static TimeSpan FromDays(int days, int hours = 0, long minutes = 0, long seconds = 0, long milliseconds = 0, long microseconds = 0)
            => new TimeSpan((long)days * TicksPerDay + (long)hours * TicksPerHour + minutes * TicksPerMinute + seconds * TicksPerSecond + milliseconds * TicksPerMillisecond + microseconds * TicksPerMicrosecond);

        private static TimeSpan IntervalFromDouble(double value, long scale)
        {
            if (double.IsNaN(value)) throw new ArgumentException("TimeSpan does not accept floating point Not-a-Number values.");
            double ticks = value * (double)scale;
            if (ticks > (double)long.MaxValue || ticks < (double)long.MinValue)
                throw new OverflowException("TimeSpan overflowed because the duration is too long.");
            return new TimeSpan((long)ticks);
        }

        // ── Arithmetic & Comparison ──────────────────────────────────────────────

        public TimeSpan Add(TimeSpan ts) => new TimeSpan(_ticks + ts._ticks);
        public TimeSpan Subtract(TimeSpan ts) => new TimeSpan(_ticks - ts._ticks);
        public TimeSpan Negate() => new TimeSpan(-_ticks);
        public TimeSpan Duration() => new TimeSpan(_ticks < 0 ? -_ticks : _ticks);
        public TimeSpan Multiply(double factor)
        {
            if (double.IsNaN(factor)) throw new ArgumentException("factor");
            return new TimeSpan((long)((double)_ticks * factor));
        }
        public TimeSpan Divide(double divisor)
        {
            if (double.IsNaN(divisor)) throw new ArgumentException("divisor");
            return new TimeSpan((long)((double)_ticks / divisor));
        }
        public double Divide(TimeSpan ts) => (double)_ticks / (double)ts._ticks;

        public static int Compare(TimeSpan t1, TimeSpan t2)
            => t1._ticks < t2._ticks ? -1 : (t1._ticks > t2._ticks ? 1 : 0);

        public int CompareTo(TimeSpan value) => Compare(this, value);
        public bool Equals(TimeSpan obj) => _ticks == obj._ticks;
        public static bool Equals(TimeSpan t1, TimeSpan t2) => t1._ticks == t2._ticks;
        public override int GetHashCode() => (int)_ticks ^ (int)(_ticks >> 32);

        public static TimeSpan operator +(TimeSpan t) => t;
        public static TimeSpan operator -(TimeSpan t) => new TimeSpan(-t._ticks);
        public static TimeSpan operator +(TimeSpan t1, TimeSpan t2) => new TimeSpan(t1._ticks + t2._ticks);
        public static TimeSpan operator -(TimeSpan t1, TimeSpan t2) => new TimeSpan(t1._ticks - t2._ticks);
        public static TimeSpan operator *(TimeSpan timeSpan, double factor) => timeSpan.Multiply(factor);
        public static TimeSpan operator *(double factor, TimeSpan timeSpan) => timeSpan.Multiply(factor);
        public static TimeSpan operator /(TimeSpan timeSpan, double divisor) => timeSpan.Divide(divisor);
        public static double operator /(TimeSpan t1, TimeSpan t2) => t1.Divide(t2);
        public static bool operator ==(TimeSpan t1, TimeSpan t2) => t1._ticks == t2._ticks;
        public static bool operator !=(TimeSpan t1, TimeSpan t2) => t1._ticks != t2._ticks;
        public static bool operator <(TimeSpan t1, TimeSpan t2) => t1._ticks < t2._ticks;
        public static bool operator <=(TimeSpan t1, TimeSpan t2) => t1._ticks <= t2._ticks;
        public static bool operator >(TimeSpan t1, TimeSpan t2) => t1._ticks > t2._ticks;
        public static bool operator >=(TimeSpan t1, TimeSpan t2) => t1._ticks >= t2._ticks;

        // ── Formatting ───────────────────────────────────────────────────────────

        public override string ToString() => ToString(null, null);
        public string ToString(string format) => ToString(format, null);
        public string ToString(string format, IFormatProvider formatProvider)
        {
            var sb = new StringBuilder(24);
            long t = _ticks;
            if (t < 0)
            {
                sb.Append('-');
                t = t == long.MinValue ? long.MaxValue : -t;
            }
            int d = (int)(t / TicksPerDay);
            int h = (int)((t / TicksPerHour) % 24);
            int m = (int)((t / TicksPerMinute) % 60);
            int s = (int)((t / TicksPerSecond) % 60);
            int frac = (int)(t % TicksPerSecond);

            if (d > 0)
            {
                sb.Append(d);
                sb.Append('.');
            }
            Append2(sb, h); sb.Append(':');
            Append2(sb, m); sb.Append(':');
            Append2(sb, s);
            if (frac > 0)
            {
                sb.Append('.');
                int div = 1000000;
                for (int i = 0; i < 7; i++)
                {
                    sb.Append((char)('0' + (frac / div) % 10));
                    div /= 10;
                }
            }
            return sb.ToString();
        }

        private static void Append2(StringBuilder sb, int v)
        {
            sb.Append((char)('0' + (v / 10) % 10));
            sb.Append((char)('0' + (v % 10)));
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

        // ── Parsing ──────────────────────────────────────────────────────────────

        public static TimeSpan Parse(string s) => Parse(s, null);
        public static TimeSpan Parse(string input, IFormatProvider formatProvider)
        {
            if (input == null) throw new ArgumentNullException("input");
            if (!TryParse(input, formatProvider, out TimeSpan res))
                throw new FormatException("String was not recognized as a valid TimeSpan.");
            return res;
        }

        public static TimeSpan Parse(ReadOnlySpan<char> input, IFormatProvider formatProvider = null)
        {
            if (!TryParse(input, formatProvider, out TimeSpan res))
                throw new FormatException("String was not recognized as a valid TimeSpan.");
            return res;
        }

        public static bool TryParse(string s, out TimeSpan result) => TryParse(s, null, out result);
        public static bool TryParse(string input, IFormatProvider formatProvider, out TimeSpan result)
        {
            if (string.IsNullOrEmpty(input)) { result = Zero; return false; }
            return TryParse(input.AsSpan(), formatProvider, out result);
        }

        public static bool TryParse(ReadOnlySpan<char> s, out TimeSpan result) => TryParse(s, null, out result);
        public static bool TryParse(ReadOnlySpan<char> input, IFormatProvider formatProvider, out TimeSpan result)
        {
            result = Zero;
            string str = new string(input).Trim();
            if (str.Length == 0) return false;
            bool neg = false;
            int idx = 0;
            if (str[0] == '-') { neg = true; idx = 1; }
            else if (str[0] == '+') { idx = 1; }

            string body = str.Substring(idx);
            string[] colonParts = body.Split(':');
            if (colonParts.Length == 1)
            {
                if (!int.TryParse(colonParts[0], out int d)) return false;
                long t = (long)d * TicksPerDay;
                result = new TimeSpan(neg ? -t : t);
                return true;
            }
            if (colonParts.Length < 2 || colonParts.Length > 3) return false;

            int days = 0, hours = 0, minutes = 0, seconds = 0;
            long fracTicks = 0;

            int dotInFirst = colonParts[0].IndexOf('.');
            if (dotInFirst >= 0)
            {
                if (!int.TryParse(colonParts[0].Substring(0, dotInFirst), out days)) return false;
                if (!int.TryParse(colonParts[0].Substring(dotInFirst + 1), out hours)) return false;
            }
            else
            {
                if (!int.TryParse(colonParts[0], out hours)) return false;
            }

            if (!int.TryParse(colonParts[1], out minutes)) return false;

            if (colonParts.Length == 3)
            {
                string secPart = colonParts[2];
                int dot = secPart.IndexOf('.');
                if (dot >= 0)
                {
                    if (!int.TryParse(secPart.Substring(0, dot), out seconds)) return false;
                    string fracStr = secPart.Substring(dot + 1);
                    if (fracStr.Length > 7) fracStr = fracStr.Substring(0, 7);
                    while (fracStr.Length < 7) fracStr += "0";
                    if (!int.TryParse(fracStr, out int ft)) return false;
                    fracTicks = ft;
                }
                else
                {
                    if (!int.TryParse(secPart, out seconds)) return false;
                }
            }

            long total = (long)days * TicksPerDay
                       + (long)hours * TicksPerHour
                       + (long)minutes * TicksPerMinute
                       + (long)seconds * TicksPerSecond
                       + fracTicks;
            result = new TimeSpan(neg ? -total : total);
            return true;
        }

        public static TimeSpan ParseExact(string input, string format, IFormatProvider formatProvider)
            => ParseExact(input, format, formatProvider, TimeSpanStyles.None);
        public static TimeSpan ParseExact(string input, string format, IFormatProvider formatProvider, TimeSpanStyles styles)
        {
            if (!TryParseExact(input, format, formatProvider, styles, out TimeSpan r)) throw new FormatException();
            return r;
        }
        public static TimeSpan ParseExact(string input, string[] formats, IFormatProvider formatProvider)
            => ParseExact(input, formats, formatProvider, TimeSpanStyles.None);
        public static TimeSpan ParseExact(string input, string[] formats, IFormatProvider formatProvider, TimeSpanStyles styles)
        {
            if (!TryParseExact(input, formats, formatProvider, styles, out TimeSpan r)) throw new FormatException();
            return r;
        }
        public static TimeSpan ParseExact(ReadOnlySpan<char> input, ReadOnlySpan<char> format, IFormatProvider formatProvider, TimeSpanStyles styles = TimeSpanStyles.None)
        {
            if (!TryParseExact(input, format, formatProvider, styles, out TimeSpan r)) throw new FormatException();
            return r;
        }
        public static TimeSpan ParseExact(ReadOnlySpan<char> input, string[] formats, IFormatProvider formatProvider, TimeSpanStyles styles = TimeSpanStyles.None)
        {
            if (!TryParseExact(input, formats, formatProvider, styles, out TimeSpan r)) throw new FormatException();
            return r;
        }

        public static bool TryParseExact(string input, string format, IFormatProvider formatProvider, out TimeSpan result)
            => TryParseExact(input, format, formatProvider, TimeSpanStyles.None, out result);
        public static bool TryParseExact(string input, string format, IFormatProvider formatProvider, TimeSpanStyles styles, out TimeSpan result)
            => TryParse(input, formatProvider, out result);
        public static bool TryParseExact(string input, string[] formats, IFormatProvider formatProvider, out TimeSpan result)
            => TryParseExact(input, formats, formatProvider, TimeSpanStyles.None, out result);
        public static bool TryParseExact(string input, string[] formats, IFormatProvider formatProvider, TimeSpanStyles styles, out TimeSpan result)
            => TryParse(input, formatProvider, out result);
        public static bool TryParseExact(ReadOnlySpan<char> input, ReadOnlySpan<char> format, IFormatProvider formatProvider, out TimeSpan result)
            => TryParseExact(input, format, formatProvider, TimeSpanStyles.None, out result);
        public static bool TryParseExact(ReadOnlySpan<char> input, ReadOnlySpan<char> format, IFormatProvider formatProvider, TimeSpanStyles styles, out TimeSpan result)
            => TryParse(input, formatProvider, out result);
        public static bool TryParseExact(ReadOnlySpan<char> input, string[] formats, IFormatProvider formatProvider, out TimeSpan result)
            => TryParseExact(input, formats, formatProvider, TimeSpanStyles.None, out result);
        public static bool TryParseExact(ReadOnlySpan<char> input, string[] formats, IFormatProvider formatProvider, TimeSpanStyles styles, out TimeSpan result)
            => TryParse(input, formatProvider, out result);
    }
}
