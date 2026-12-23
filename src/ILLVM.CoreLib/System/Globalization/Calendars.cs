using System;

namespace System.Globalization
{
    public enum CalendarAlgorithmType
    {
        Unknown = 0,
        SolarCalendar = 1,
        LunarCalendar = 2,
        LunisolarCalendar = 3
    }

    public enum CalendarWeekRule
    {
        FirstDay = 0,
        FirstFullWeek = 1,
        FirstFourDayWeek = 2
    }

    public enum GregorianCalendarTypes
    {
        Localized = 1,
        USEnglish = 2,
        MiddleEastFrench = 9,
        Arabic = 10,
        TransliteratedEnglish = 11,
        TransliteratedFrench = 12
    }

    public class DaylightTime
    {
        private readonly DateTime _start;
        private readonly DateTime _end;
        private readonly TimeSpan _delta;

        public DaylightTime(DateTime start, DateTime end, TimeSpan delta)
        {
            _start = start;
            _end = end;
            _delta = delta;
        }

        public DateTime Start => _start;
        public DateTime End => _end;
        public TimeSpan Delta => _delta;
    }

    public enum DigitShapes
    {
        None = 1,
        Context = 0,
        NativeNational = 2
    }

    public static class GlobalizationExtensions
    {
        public static StringComparer GetStringComparer(this CompareInfo compareInfo, CompareOptions options)
        {
            if (compareInfo == null) throw new ArgumentNullException("compareInfo");
            if (options == CompareOptions.Ordinal) return StringComparer.Ordinal;
            if (options == CompareOptions.OrdinalIgnoreCase) return StringComparer.OrdinalIgnoreCase;
            return new CultureAwareComparer(compareInfo, options);
        }
    }

    /// <summary>表示按特定历法划分的时间（与 .NET 11 System.Globalization.Calendar 对齐）。</summary>
    public abstract partial class Calendar : ICloneable
    {
        internal const long MaxMillis = 315537897600000L; // 10000 年的毫秒数
        public const int CurrentEra = 0;

        internal int _twoDigitYearMax = -1;
        private bool _isReadOnly;

        protected Calendar() { }

        public virtual DateTime MinSupportedDateTime => DateTime.MinValue;
        public virtual DateTime MaxSupportedDateTime => DateTime.MaxValue;
        public virtual CalendarAlgorithmType AlgorithmType => CalendarAlgorithmType.Unknown;
        public bool IsReadOnly => _isReadOnly;

        internal void VerifyWritable()
        {
            if (_isReadOnly) throw new InvalidOperationException("Instance is read-only.");
        }

        internal void SetReadOnlyState(bool readOnly) => _isReadOnly = readOnly;

        internal virtual Calendar CloneInternal()
            => throw new NotSupportedException("Calendar.Clone is not supported for custom calendars.");

        public virtual object Clone()
        {
            Calendar copy = CloneInternal();
            copy._isReadOnly = false;
            return copy;
        }

        public static Calendar ReadOnly(Calendar calendar)
        {
            if (calendar == null) throw new ArgumentNullException("calendar");
            if (calendar.IsReadOnly) return calendar;
            Calendar clone = calendar.CloneInternal();
            clone.SetReadOnlyState(true);
            return clone;
        }

        internal static void CheckAddResult(long ticks, DateTime minValue, DateTime maxValue)
        {
            if (ticks < minValue.Ticks || ticks > maxValue.Ticks)
                throw new ArgumentException("The result is out of the supported range for this calendar.");
        }

        private DateTime Add(DateTime time, double value, int scale)
        {
            double tempMillis = value * scale + (value >= 0 ? 0.5 : -0.5);
            if (!(tempMillis > -(double)MaxMillis) && !(tempMillis < (double)MaxMillis))
                throw new ArgumentOutOfRangeException("value");
            long millis = (long)tempMillis;
            long ticks = time.Ticks + millis * TimeSpan.TicksPerMillisecond;
            CheckAddResult(ticks, MinSupportedDateTime, MaxSupportedDateTime);
            return new DateTime(ticks);
        }

        public virtual DateTime AddMilliseconds(DateTime time, double milliseconds) => Add(time, milliseconds, 1);
        public virtual DateTime AddDays(DateTime time, int days) => Add(time, days, (int)TimeSpan.MillisecondsPerDay);
        public virtual DateTime AddHours(DateTime time, int hours) => Add(time, hours, (int)TimeSpan.MillisecondsPerHour);
        public virtual DateTime AddMinutes(DateTime time, int minutes) => Add(time, minutes, (int)TimeSpan.MillisecondsPerMinute);
        public abstract DateTime AddMonths(DateTime time, int months);
        public virtual DateTime AddSeconds(DateTime time, int seconds) => Add(time, seconds, (int)TimeSpan.MillisecondsPerSecond);
        public virtual DateTime AddWeeks(DateTime time, int weeks) => AddDays(time, weeks * 7);
        public abstract DateTime AddYears(DateTime time, int years);

        public abstract int GetDayOfMonth(DateTime time);
        public abstract DayOfWeek GetDayOfWeek(DateTime time);
        public abstract int GetDayOfYear(DateTime time);

        public virtual int GetDaysInMonth(int year, int month) => GetDaysInMonth(year, month, CurrentEra);
        public abstract int GetDaysInMonth(int year, int month, int era);

        public virtual int GetDaysInYear(int year) => GetDaysInYear(year, CurrentEra);
        public abstract int GetDaysInYear(int year, int era);

        public abstract int GetEra(DateTime time);
        public abstract int[] Eras { get; }

        public virtual int GetHour(DateTime time) => time.Hour;
        public virtual double GetMilliseconds(DateTime time) => time.Millisecond;
        public virtual int GetMinute(DateTime time) => time.Minute;
        public abstract int GetMonth(DateTime time);

        public virtual int GetMonthsInYear(int year) => GetMonthsInYear(year, CurrentEra);
        public abstract int GetMonthsInYear(int year, int era);

        public virtual int GetSecond(DateTime time) => time.Second;

        private int GetFirstDayWeekOfYear(DateTime time, int firstDayOfWeek)
        {
            int dayOfYear = GetDayOfYear(time) - 1;
            int dayForJan1 = (int)GetDayOfWeek(time) - (dayOfYear % 7);
            int offset = (dayForJan1 - firstDayOfWeek + 14) % 7;
            return (dayOfYear + offset) / 7 + 1;
        }

        private int GetWeekOfYearFullDays(DateTime time, int firstDayOfWeek, int fullDays)
        {
            int dayOfYear = GetDayOfYear(time) - 1;
            int dayForJan1 = (int)GetDayOfWeek(time) - (dayOfYear % 7);
            int offset = (firstDayOfWeek - dayForJan1 + 14) % 7;
            if (offset != 0 && offset >= fullDays) offset -= 7;
            int day = dayOfYear - offset;
            if (day >= 0) return day / 7 + 1;

            TimeSpan timeSinceMinimum = time - MinSupportedDateTime;
            if (timeSinceMinimum < TimeSpan.FromDays(dayOfYear + 1))
                return GetWeekOfYearOfMinSupportedDateTime(firstDayOfWeek, fullDays);

            return GetWeekOfYearFullDays(time.AddDays(-(dayOfYear + 1)), firstDayOfWeek, fullDays);
        }

        private int GetWeekOfYearOfMinSupportedDateTime(int firstDayOfWeek, int minimumDaysInFirstWeek)
        {
            int dayOfYear = GetDayOfYear(MinSupportedDateTime) - 1;
            int dayOfWeekOfFirstOfYear = (int)GetDayOfWeek(MinSupportedDateTime) - (dayOfYear % 7);
            int offset = (firstDayOfWeek + 7 - dayOfWeekOfFirstOfYear) % 7;
            if (offset == 0 || offset >= minimumDaysInFirstWeek) return 1;

            int daysInYearBeforeMinSupportedYear = DaysInYearBeforeMinSupportedYear - 1;
            int dayOfWeekOfFirstOfPreviousYear = dayOfWeekOfFirstOfYear - 1 - (daysInYearBeforeMinSupportedYear % 7);
            int daysInInitialPartialWeek = (firstDayOfWeek - dayOfWeekOfFirstOfPreviousYear + 14) % 7;
            int day = daysInYearBeforeMinSupportedYear - daysInInitialPartialWeek;
            if (daysInInitialPartialWeek >= minimumDaysInFirstWeek) day += 7;
            return day / 7 + 1;
        }

        protected virtual int DaysInYearBeforeMinSupportedYear => 365;

        public virtual int GetWeekOfYear(DateTime time, CalendarWeekRule rule, DayOfWeek firstDayOfWeek)
        {
            if (firstDayOfWeek < DayOfWeek.Sunday || firstDayOfWeek > DayOfWeek.Saturday)
                throw new ArgumentOutOfRangeException("firstDayOfWeek");
            if (rule == CalendarWeekRule.FirstDay)
                return GetFirstDayWeekOfYear(time, (int)firstDayOfWeek);
            if (rule == CalendarWeekRule.FirstFullWeek)
                return GetWeekOfYearFullDays(time, (int)firstDayOfWeek, 7);
            if (rule == CalendarWeekRule.FirstFourDayWeek)
                return GetWeekOfYearFullDays(time, (int)firstDayOfWeek, 4);
            throw new ArgumentOutOfRangeException("rule");
        }

        public abstract int GetYear(DateTime time);

        public virtual bool IsLeapDay(int year, int month, int day) => IsLeapDay(year, month, day, CurrentEra);
        public abstract bool IsLeapDay(int year, int month, int day, int era);

        public virtual bool IsLeapMonth(int year, int month) => IsLeapMonth(year, month, CurrentEra);
        public abstract bool IsLeapMonth(int year, int month, int era);

        public virtual int GetLeapMonth(int year) => GetLeapMonth(year, CurrentEra);

        public virtual int GetLeapMonth(int year, int era)
        {
            if (!IsLeapYear(year, era)) return 0;
            int monthsCount = GetMonthsInYear(year, era);
            for (int month = 1; month <= monthsCount; month++)
            {
                if (IsLeapMonth(year, month, era)) return month;
            }
            return 0;
        }

        public virtual bool IsLeapYear(int year) => IsLeapYear(year, CurrentEra);
        public abstract bool IsLeapYear(int year, int era);

        public virtual DateTime ToDateTime(int year, int month, int day, int hour, int minute, int second, int millisecond)
            => ToDateTime(year, month, day, hour, minute, second, millisecond, CurrentEra);

        public abstract DateTime ToDateTime(int year, int month, int day, int hour, int minute, int second, int millisecond, int era);

        public virtual int TwoDigitYearMax
        {
            get => _twoDigitYearMax;
            set
            {
                VerifyWritable();
                _twoDigitYearMax = value;
            }
        }

        public virtual int ToFourDigitYear(int year)
        {
            if (year < 0) throw new ArgumentOutOfRangeException("year");
            if (year < 100)
            {
                int max = TwoDigitYearMax;
                return (max / 100 - (year > max % 100 ? 1 : 0)) * 100 + year;
            }
            return year;
        }
    }

    /// <summary>公历（与 .NET 11 System.Globalization.GregorianCalendar 对齐）。</summary>
    public class GregorianCalendar : Calendar
    {
        public const int ADEra = 1;
        internal const int MinYear = 1;
        internal const int MaxYear = 9999;
        private const int DefaultTwoDigitYearMax = 2049;

        private GregorianCalendarTypes _type;

        public GregorianCalendar() : this(GregorianCalendarTypes.Localized) { }

        public GregorianCalendar(GregorianCalendarTypes type)
        {
            if (type < GregorianCalendarTypes.Localized || type > GregorianCalendarTypes.TransliteratedFrench)
                throw new ArgumentOutOfRangeException("type");
            _type = type;
        }

        public override DateTime MinSupportedDateTime => DateTime.MinValue;
        public override DateTime MaxSupportedDateTime => DateTime.MaxValue;
        public override CalendarAlgorithmType AlgorithmType => CalendarAlgorithmType.SolarCalendar;

        internal override Calendar CloneInternal()
        {
            var copy = new GregorianCalendar(_type);
            copy._twoDigitYearMax = _twoDigitYearMax;
            return copy;
        }

        public virtual GregorianCalendarTypes CalendarType
        {
            get => _type;
            set
            {
                VerifyWritable();
                if (value < GregorianCalendarTypes.Localized || value > GregorianCalendarTypes.TransliteratedFrench)
                    throw new ArgumentOutOfRangeException("value");
                _type = value;
            }
        }

        public override DateTime AddMonths(DateTime time, int months)
        {
            if (months < -120000 || months > 120000)
                throw new ArgumentOutOfRangeException("months");

            int y = time.Year;
            int m = time.Month;
            int d = time.Day;
            int i = m - 1 + months;
            if (i >= 0)
            {
                m = i % 12 + 1;
                y += i / 12;
            }
            else
            {
                m = 12 + (i + 1) % 12;
                y += (i - 11) / 12;
            }

            int days = DateTime.DaysInMonth(y, m);
            if (d > days) d = days;
            long ticks = new DateTime(y, m, d).Ticks + time.Ticks % TimeSpan.TicksPerDay;
            CheckAddResult(ticks, MinSupportedDateTime, MaxSupportedDateTime);
            return new DateTime(ticks);
        }

        public override DateTime AddYears(DateTime time, int years) => AddMonths(time, years * 12);

        public override int GetDayOfMonth(DateTime time) => time.Day;
        public override DayOfWeek GetDayOfWeek(DateTime time) => time.DayOfWeek;
        public override int GetDayOfYear(DateTime time) => time.DayOfYear;

        public override int GetDaysInMonth(int year, int month, int era)
        {
            if (era != CurrentEra && era != ADEra)
                throw new ArgumentOutOfRangeException("era");
            return DateTime.DaysInMonth(year, month);
        }

        public override int GetDaysInYear(int year, int era)
        {
            if (era != CurrentEra && era != ADEra)
                throw new ArgumentOutOfRangeException("era");
            return DateTime.IsLeapYear(year) ? 366 : 365;
        }

        public override int GetEra(DateTime time) => ADEra;
        public override int[] Eras => new int[] { ADEra };
        public override int GetMonth(DateTime time) => time.Month;

        public override int GetMonthsInYear(int year, int era)
        {
            if (era != CurrentEra && era != ADEra)
                throw new ArgumentOutOfRangeException("era");
            if (year < MinYear || year > MaxYear)
                throw new ArgumentOutOfRangeException("year");
            return 12;
        }

        public override int GetYear(DateTime time) => time.Year;

        public override bool IsLeapDay(int year, int month, int day, int era)
        {
            if (month < 1 || month > 12) throw new ArgumentOutOfRangeException("month");
            if (era != CurrentEra && era != ADEra) throw new ArgumentOutOfRangeException("era");
            if (year < MinYear || year > MaxYear) throw new ArgumentOutOfRangeException("year");
            if (day < 1 || day > GetDaysInMonth(year, month))
                throw new ArgumentOutOfRangeException("day");
            return IsLeapYear(year) && month == 2 && day == 29;
        }

        public override int GetLeapMonth(int year, int era)
        {
            if (era != CurrentEra && era != ADEra) throw new ArgumentOutOfRangeException("era");
            if (year < MinYear || year > MaxYear) throw new ArgumentOutOfRangeException("year");
            return 0;
        }

        public override bool IsLeapMonth(int year, int month, int era)
        {
            if (era != CurrentEra && era != ADEra) throw new ArgumentOutOfRangeException("era");
            if (year < MinYear || year > MaxYear) throw new ArgumentOutOfRangeException("year");
            if (month < 1 || month > 12) throw new ArgumentOutOfRangeException("month");
            return false;
        }

        public override bool IsLeapYear(int year, int era)
        {
            if (era != CurrentEra && era != ADEra) throw new ArgumentOutOfRangeException("era");
            return DateTime.IsLeapYear(year);
        }

        public override DateTime ToDateTime(int year, int month, int day, int hour, int minute, int second, int millisecond, int era)
        {
            if (era != CurrentEra && era != ADEra) throw new ArgumentOutOfRangeException("era");
            return new DateTime(year, month, day, hour, minute, second, millisecond);
        }

        public override int TwoDigitYearMax
        {
            get
            {
                if (_twoDigitYearMax == -1) _twoDigitYearMax = DefaultTwoDigitYearMax;
                return _twoDigitYearMax;
            }
            set
            {
                VerifyWritable();
                if (value < 99 || value > MaxYear) throw new ArgumentOutOfRangeException("value");
                _twoDigitYearMax = value;
            }
        }

        public override int ToFourDigitYear(int year)
        {
            if (year < 0) throw new ArgumentOutOfRangeException("year");
            if (year > MaxYear) throw new ArgumentOutOfRangeException("year");
            return base.ToFourDigitYear(year);
        }
    }

    /// <summary>ISO 8601 周日期计算（与 .NET 11 System.Globalization.ISOWeek 对齐）。</summary>
    public static class ISOWeek
    {
        private const int WeeksInLongYear = 53;
        private const int WeeksInShortYear = 52;
        private const int MinWeek = 1;
        private const int MaxWeek = WeeksInLongYear;

        public static int GetWeekOfYear(DateTime date)
        {
            int week = GetWeekNumber(date);
            if (week < MinWeek) return GetWeeksInYear(date.Year - 1);
            if (week > WeeksInShortYear && GetWeeksInYear(date.Year) == WeeksInShortYear)
                return MinWeek;
            return week;
        }

        public static int GetWeekOfYear(DateOnly date)
            => GetWeekOfYear(new DateTime((long)date.DayNumber * TimeSpan.TicksPerDay));

        public static int GetYear(DateTime date)
        {
            int week = GetWeekNumber(date);
            int year = date.Year;
            if (week < MinWeek)
                year--;
            else if (week > WeeksInShortYear && GetWeeksInYear(year) == WeeksInShortYear)
                year++;
            return year;
        }

        public static int GetYear(DateOnly date)
            => GetYear(new DateTime((long)date.DayNumber * TimeSpan.TicksPerDay));

        public static DateTime GetYearStart(int year) => ToDateTime(year, MinWeek, DayOfWeek.Monday);

        public static DateTime GetYearEnd(int year) => ToDateTime(year, GetWeeksInYear(year), DayOfWeek.Sunday);

        public static int GetWeeksInYear(int year)
        {
            if (year < 1 || year > 9999) throw new ArgumentOutOfRangeException("year");
            uint y = (uint)year;
            if (P(y) == 4 || P(y - 1) == 3) return WeeksInLongYear;
            return WeeksInShortYear;
        }

        private static uint P(uint y)
        {
            uint cent = y / 100;
            return (y + (y / 4) - cent + cent / 4) % 7;
        }

        public static DateTime ToDateTime(int year, int week, DayOfWeek dayOfWeek)
        {
            if (year < 1 || year > 9999) throw new ArgumentOutOfRangeException("year");
            if (week < MinWeek || week > MaxWeek) throw new ArgumentOutOfRangeException("week");
            if ((int)dayOfWeek < 0 || (int)dayOfWeek > 7) throw new ArgumentOutOfRangeException("dayOfWeek");

            var jan4 = new DateTime(year, 1, 4);
            int correction = GetWeekday(jan4.DayOfWeek) + 3;
            int ordinal = week * 7 + GetWeekday(dayOfWeek) - correction;
            return jan4.AddTicks((ordinal - 4) * TimeSpan.TicksPerDay);
        }

        public static DateOnly ToDateOnly(int year, int week, DayOfWeek dayOfWeek)
            => DateOnly.FromDateTime(ToDateTime(year, week, dayOfWeek));

        private static int GetWeekNumber(DateTime date)
            => (int)((uint)(date.DayOfYear - GetWeekday(date.DayOfWeek) + 10) / 7);

        private static int GetWeekday(DayOfWeek dayOfWeek)
            => dayOfWeek == DayOfWeek.Sunday ? 7 : (int)dayOfWeek;
    }
}
