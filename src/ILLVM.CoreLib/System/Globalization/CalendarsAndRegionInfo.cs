#nullable enable
using System.Diagnostics.CodeAnalysis;

namespace System.Globalization
{
    public abstract partial class Calendar
    {
        internal const int CAL_GREGORIAN = 1;
        internal const int CAL_GREGORIAN_US = 2;
        internal const int CAL_JAPAN = 3;
        internal const int CAL_TAIWAN = 4;
        internal const int CAL_KOREA = 5;
        internal const int CAL_HIJRI = 6;
        internal const int CAL_THAI = 7;
        internal const int CAL_HEBREW = 8;
        internal const int CAL_GREGORIAN_ME_FRENCH = 9;
        internal const int CAL_GREGORIAN_ARABIC = 10;
        internal const int CAL_GREGORIAN_XLIT_ENGLISH = 11;
        internal const int CAL_GREGORIAN_XLIT_FRENCH = 12;
        internal const int CAL_JULIAN = 13;
        internal const int CAL_JAPANESELUNISOLAR = 14;
        internal const int CAL_CHINESELUNISOLAR = 15;
        internal const int CAL_SAKA = 16;
        internal const int CAL_LUNAR_ETO_CHN = 17;
        internal const int CAL_LUNAR_ETO_KOR = 18;
        internal const int CAL_LUNAR_ETO_ROKUYOU = 19;
        internal const int CAL_KOREANLUNISOLAR = 20;
        internal const int CAL_TAIWANLUNISOLAR = 21;
        internal const int CAL_PERSIAN = 22;
        internal const int CAL_UMALQURA = 23;

        internal static int GetSystemTwoDigitYearSetting(int calId, int defaultMax) => defaultMax;
    }

    public abstract class EastAsianLunisolarCalendar : Calendar
    {
        internal const int MaxCalendarYear = 9999;
        internal const int MinCalendarYear = 1;

        protected EastAsianLunisolarCalendar()
        {
        }

        public override CalendarAlgorithmType AlgorithmType => CalendarAlgorithmType.LunisolarCalendar;

        public override int TwoDigitYearMax
        {
            get
            {
                if (_twoDigitYearMax == -1)
                    _twoDigitYearMax = GetSystemTwoDigitYearSetting(BaseCalendarID, 2029);
                return _twoDigitYearMax;
            }
            set
            {
                VerifyWritable();
                if (value < 99 || value > MaxCalendarYear)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _twoDigitYearMax = value;
            }
        }

        protected virtual int BaseCalendarID => Calendar.CAL_GREGORIAN;

        public virtual int GetSexagenaryYear(DateTime time)
        {
            int year = GetYear(time);
            int rem = (year - 4) % 60;
            return rem < 0 ? rem + 60 + 1 : rem + 1;
        }

        public int GetCelestialStem(int sexagenaryYear)
        {
            if (sexagenaryYear < 1 || sexagenaryYear > 60)
                throw new ArgumentOutOfRangeException(nameof(sexagenaryYear));
            return ((sexagenaryYear - 1) % 10) + 1;
        }

        public int GetTerrestrialBranch(int sexagenaryYear)
        {
            if (sexagenaryYear < 1 || sexagenaryYear > 60)
                throw new ArgumentOutOfRangeException(nameof(sexagenaryYear));
            return ((sexagenaryYear - 1) % 12) + 1;
        }

        protected internal virtual int GetYearInfo(int LunarYear, int Index)
        {
            if (LunarYear < MinCalendarYear || LunarYear > MaxCalendarYear)
                throw new ArgumentOutOfRangeException(nameof(LunarYear));
            return 0;
        }

        public override int GetLeapMonth(int year, int era)
        {
            CheckEraRange(era);
            CheckYearRange(year, era);
            return 0;
        }

        public override bool IsLeapMonth(int year, int month, int era)
        {
            CheckEraRange(era);
            CheckYearRange(year, era);
            if (month < 1 || month > 13)
                throw new ArgumentOutOfRangeException(nameof(month));
            return false;
        }

        public override bool IsLeapYear(int year, int era)
        {
            CheckEraRange(era);
            CheckYearRange(year, era);
            return DateTime.IsLeapYear(year);
        }

        public override bool IsLeapDay(int year, int month, int day, int era)
        {
            CheckEraRange(era);
            CheckYearRange(year, era);
            int daysInMonth = GetDaysInMonth(year, month, era);
            if (day < 1 || day > daysInMonth)
                throw new ArgumentOutOfRangeException(nameof(day));
            return month == 2 && day == 29 && DateTime.IsLeapYear(year);
        }

        public override int GetMonthsInYear(int year, int era)
        {
            CheckEraRange(era);
            CheckYearRange(year, era);
            return 12;
        }

        public override int GetDaysInMonth(int year, int month, int era)
        {
            CheckEraRange(era);
            CheckYearRange(year, era);
            if (month < 1 || month > 12)
                throw new ArgumentOutOfRangeException(nameof(month));
            return DateTime.DaysInMonth(year, month);
        }

        public override int GetDaysInYear(int year, int era)
        {
            CheckEraRange(era);
            CheckYearRange(year, era);
            return DateTime.IsLeapYear(year) ? 366 : 365;
        }

        public override int GetDayOfMonth(DateTime time)
        {
            CheckRange(time);
            return time.Day;
        }

        public override DayOfWeek GetDayOfWeek(DateTime time)
        {
            CheckRange(time);
            return time.DayOfWeek;
        }

        public override int GetDayOfYear(DateTime time)
        {
            CheckRange(time);
            return time.DayOfYear;
        }

        public override int GetMonth(DateTime time)
        {
            CheckRange(time);
            return time.Month;
        }

        public override int GetYear(DateTime time)
        {
            CheckRange(time);
            return time.Year;
        }

        public override int GetEra(DateTime time)
        {
            CheckRange(time);
            return 1;
        }

        public override DateTime AddMonths(DateTime time, int months)
        {
            CheckRange(time);
            DateTime result = time.AddMonths(months);
            CheckRange(result);
            return result;
        }

        public override DateTime AddYears(DateTime time, int years)
        {
            CheckRange(time);
            DateTime result = time.AddYears(years);
            CheckRange(result);
            return result;
        }

        public override DateTime ToDateTime(int year, int month, int day, int hour, int minute, int second, int millisecond, int era)
        {
            CheckEraRange(era);
            CheckYearRange(year, era);
            DateTime result = new DateTime(year, month, day, hour, minute, second, millisecond);
            CheckRange(result);
            return result;
        }

        public override int ToFourDigitYear(int year)
        {
            if (year < 0)
                throw new ArgumentOutOfRangeException(nameof(year));
            if (year > 99)
                return year;
            int max = TwoDigitYearMax;
            int century = max / 100;
            int cutoff = max % 100;
            int candidate = century * 100 + year;
            if (year > cutoff)
                candidate -= 100;
            return candidate < 1 ? year : candidate;
        }

        internal void CheckRange(DateTime time)
        {
            if (time < MinSupportedDateTime || time > MaxSupportedDateTime)
                throw new ArgumentOutOfRangeException(nameof(time));
        }

        internal virtual void CheckEraRange(int era)
        {
            if (era != CurrentEra && era != 1)
                throw new ArgumentOutOfRangeException(nameof(era));
        }

        internal virtual void CheckYearRange(int year, int era)
        {
            if (year < MinCalendarYear || year > MaxCalendarYear)
                throw new ArgumentOutOfRangeException(nameof(year));
        }
    }

    public class ChineseLunisolarCalendar : EastAsianLunisolarCalendar
    {
        public const int ChineseEra = 1;

        public ChineseLunisolarCalendar()
        {
        }

        public override DateTime MinSupportedDateTime => new DateTime(1901, 2, 19);

        public override DateTime MaxSupportedDateTime => new DateTime(2101, 1, 28, 23, 59, 59, 999);

        public override int[] Eras => new int[] { ChineseEra };

        public override int GetEra(DateTime time)
        {
            CheckRange(time);
            return ChineseEra;
        }

        internal override void CheckEraRange(int era)
        {
            if (era != CurrentEra && era != ChineseEra)
                throw new ArgumentOutOfRangeException(nameof(era));
        }
    }

    public class JapaneseLunisolarCalendar : EastAsianLunisolarCalendar
    {
        public const int JapaneseEra = 1;

        public JapaneseLunisolarCalendar()
        {
        }

        public override DateTime MinSupportedDateTime => new DateTime(1901, 2, 19);

        public override DateTime MaxSupportedDateTime => new DateTime(2101, 1, 28, 23, 59, 59, 999);

        public override int[] Eras => new int[] { JapaneseEra };

        public override int GetEra(DateTime time)
        {
            CheckRange(time);
            return JapaneseEra;
        }

        internal override void CheckEraRange(int era)
        {
            if (era != CurrentEra && era != JapaneseEra)
                throw new ArgumentOutOfRangeException(nameof(era));
        }
    }

    public class KoreanLunisolarCalendar : EastAsianLunisolarCalendar
    {
        public const int GregorianEra = 1;

        public KoreanLunisolarCalendar()
        {
        }

        public override DateTime MinSupportedDateTime => new DateTime(1901, 2, 19);

        public override DateTime MaxSupportedDateTime => new DateTime(2101, 1, 28, 23, 59, 59, 999);

        public override int[] Eras => new int[] { GregorianEra };

        public override int GetEra(DateTime time)
        {
            CheckRange(time);
            return GregorianEra;
        }

        internal override void CheckEraRange(int era)
        {
            if (era != CurrentEra && era != GregorianEra)
                throw new ArgumentOutOfRangeException(nameof(era));
        }
    }

    public class TaiwanLunisolarCalendar : EastAsianLunisolarCalendar
    {
        public TaiwanLunisolarCalendar()
        {
        }

        public override DateTime MinSupportedDateTime => new DateTime(1912, 2, 18);

        public override DateTime MaxSupportedDateTime => new DateTime(2051, 2, 10, 23, 59, 59, 999);

        public override int[] Eras => new int[] { 1 };

        public override int GetEra(DateTime time)
        {
            CheckRange(time);
            return 1;
        }

        public override int GetYear(DateTime time)
        {
            CheckRange(time);
            return time.Year - 1911;
        }

        internal override void CheckYearRange(int year, int era)
        {
            int gregorianYear = year + 1911;
            if (gregorianYear < 1912 || gregorianYear > 2051)
                throw new ArgumentOutOfRangeException(nameof(year));
        }

        public override DateTime ToDateTime(int year, int month, int day, int hour, int minute, int second, int millisecond, int era)
        {
            CheckEraRange(era);
            CheckYearRange(year, era);
            return base.ToDateTime(year + 1911, month, day, hour, minute, second, millisecond, era);
        }
    }

    public class HebrewCalendar : Calendar
    {
        public static readonly int HebrewEra = 1;

        private const int HebrewYearOffset = 3760;

        public HebrewCalendar()
        {
        }

        public override DateTime MinSupportedDateTime => new DateTime(1583, 1, 1);

        public override DateTime MaxSupportedDateTime => new DateTime(2239, 9, 29, 23, 59, 59, 999);

        public override CalendarAlgorithmType AlgorithmType => CalendarAlgorithmType.LunisolarCalendar;

        public override int[] Eras => new int[] { HebrewEra };

        public override int TwoDigitYearMax
        {
            get
            {
                if (_twoDigitYearMax == -1)
                    _twoDigitYearMax = GetSystemTwoDigitYearSetting(Calendar.CAL_HEBREW, 5790);
                return _twoDigitYearMax;
            }
            set
            {
                VerifyWritable();
                if (value < 99 || value > 9999)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _twoDigitYearMax = value;
            }
        }

        public override DateTime AddMonths(DateTime time, int months)
        {
            CheckRange(time);
            DateTime r = time.AddMonths(months);
            CheckRange(r);
            return r;
        }

        public override DateTime AddYears(DateTime time, int years)
        {
            CheckRange(time);
            DateTime r = time.AddYears(years);
            CheckRange(r);
            return r;
        }

        public override int GetDayOfMonth(DateTime time)
        {
            CheckRange(time);
            return time.Day;
        }

        public override DayOfWeek GetDayOfWeek(DateTime time)
        {
            CheckRange(time);
            return time.DayOfWeek;
        }

        public override int GetDayOfYear(DateTime time)
        {
            CheckRange(time);
            return time.DayOfYear;
        }

        public override int GetDaysInMonth(int year, int month, int era)
        {
            CheckEra(era);
            int gYear = ToGregorianYear(year);
            if (month < 1 || month > 12)
                throw new ArgumentOutOfRangeException(nameof(month));
            return DateTime.DaysInMonth(gYear, month);
        }

        public override int GetDaysInYear(int year, int era)
        {
            CheckEra(era);
            int gYear = ToGregorianYear(year);
            return DateTime.IsLeapYear(gYear) ? 366 : 365;
        }

        public override int GetEra(DateTime time)
        {
            CheckRange(time);
            return HebrewEra;
        }

        public override int GetLeapMonth(int year, int era)
        {
            CheckEra(era);
            return IsLeapYear(year, era) ? 6 : 0;
        }

        public override int GetMonth(DateTime time)
        {
            CheckRange(time);
            return time.Month;
        }

        public override int GetMonthsInYear(int year, int era)
        {
            CheckEra(era);
            return IsLeapYear(year, era) ? 13 : 12;
        }

        public override int GetYear(DateTime time)
        {
            CheckRange(time);
            return time.Year + HebrewYearOffset;
        }

        public override bool IsLeapDay(int year, int month, int day, int era)
        {
            CheckEra(era);
            int gYear = ToGregorianYear(year);
            int days = GetDaysInMonth(year, month, era);
            if (day < 1 || day > days)
                throw new ArgumentOutOfRangeException(nameof(day));
            return month == 2 && day == 29 && DateTime.IsLeapYear(gYear);
        }

        public override bool IsLeapMonth(int year, int month, int era)
        {
            CheckEra(era);
            if (month < 1 || month > 13)
                throw new ArgumentOutOfRangeException(nameof(month));
            return IsLeapYear(year, era) && month == 6;
        }

        public override bool IsLeapYear(int year, int era)
        {
            CheckEra(era);
            int mod = (year * 7 + 1) % 19;
            return mod < 7;
        }

        public override DateTime ToDateTime(int year, int month, int day, int hour, int minute, int second, int millisecond, int era)
        {
            CheckEra(era);
            int gYear = ToGregorianYear(year);
            DateTime r = new DateTime(gYear, month, day, hour, minute, second, millisecond);
            CheckRange(r);
            return r;
        }

        public override int ToFourDigitYear(int year)
        {
            if (year < 0)
                throw new ArgumentOutOfRangeException(nameof(year));
            if (year > 99)
                return year;
            int max = TwoDigitYearMax;
            int century = max / 100;
            int cutoff = max % 100;
            int candidate = century * 100 + year;
            if (year > cutoff)
                candidate -= 100;
            return candidate;
        }

        private void CheckRange(DateTime time)
        {
            if (time < MinSupportedDateTime || time > MaxSupportedDateTime)
                throw new ArgumentOutOfRangeException(nameof(time));
        }

        private static void CheckEra(int era)
        {
            if (era != CurrentEra && era != HebrewEra)
                throw new ArgumentOutOfRangeException(nameof(era));
        }

        private static int ToGregorianYear(int hebrewYear)
        {
            int gYear = hebrewYear - HebrewYearOffset;
            if (gYear < 1 || gYear > 9999)
                throw new ArgumentOutOfRangeException(nameof(hebrewYear));
            return gYear;
        }
    }

    public class HijriCalendar : Calendar
    {
        public static readonly int HijriEra = 1;

        private const int HijriMinDays = 0;
        private const int HijriMaxDays = 2;
        private int _hijriAdjustment;

        public HijriCalendar()
        {
        }

        public override DateTime MinSupportedDateTime => new DateTime(622, 7, 18);

        public override DateTime MaxSupportedDateTime => new DateTime(9999, 12, 31, 23, 59, 59, 999);

        public override CalendarAlgorithmType AlgorithmType => CalendarAlgorithmType.LunarCalendar;

        public override int[] Eras => new int[] { HijriEra };

        public int HijriAdjustment
        {
            get
            {
                VerifyWritable();
                return _hijriAdjustment;
            }
            set
            {
                VerifyWritable();
                if (value < HijriMinDays || value > HijriMaxDays)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _hijriAdjustment = value;
            }
        }

        public override int TwoDigitYearMax
        {
            get
            {
                if (_twoDigitYearMax == -1)
                    _twoDigitYearMax = GetSystemTwoDigitYearSetting(Calendar.CAL_HIJRI, 1451);
                return _twoDigitYearMax;
            }
            set
            {
                VerifyWritable();
                if (value < 99 || value > 9999)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _twoDigitYearMax = value;
            }
        }

        public override DateTime AddMonths(DateTime time, int months)
        {
            CheckRange(time);
            long totalDays = (long)(months * 29.530588);
            DateTime r = time.AddDays(totalDays);
            CheckRange(r);
            return r;
        }

        public override DateTime AddYears(DateTime time, int years)
        {
            CheckRange(time);
            return AddMonths(time, years * 12);
        }

        public override int GetDayOfMonth(DateTime time)
        {
            CheckRange(time);
            GetHijriDate(time, out _, out _, out int day);
            return day;
        }

        public override DayOfWeek GetDayOfWeek(DateTime time)
        {
            CheckRange(time);
            return time.DayOfWeek;
        }

        public override int GetDayOfYear(DateTime time)
        {
            CheckRange(time);
            GetHijriDate(time, out int year, out int month, out int day);
            int days = day;
            for (int m = 1; m < month; m++)
                days += GetDaysInMonth(year, m, HijriEra);
            return days;
        }

        public override int GetDaysInMonth(int year, int month, int era)
        {
            CheckEra(era);
            if (year < 1 || year > 9999)
                throw new ArgumentOutOfRangeException(nameof(year));
            if (month < 1 || month > 12)
                throw new ArgumentOutOfRangeException(nameof(month));
            if (month == 12 && IsLeapYear(year, era))
                return 30;
            return (month % 2 == 1) ? 30 : 29;
        }

        public override int GetDaysInYear(int year, int era)
        {
            CheckEra(era);
            if (year < 1 || year > 9999)
                throw new ArgumentOutOfRangeException(nameof(year));
            return IsLeapYear(year, era) ? 355 : 354;
        }

        public override int GetEra(DateTime time)
        {
            CheckRange(time);
            return HijriEra;
        }

        public override int GetLeapMonth(int year, int era)
        {
            CheckEra(era);
            return 0;
        }

        public override int GetMonth(DateTime time)
        {
            CheckRange(time);
            GetHijriDate(time, out _, out int month, out _);
            return month;
        }

        public override int GetMonthsInYear(int year, int era)
        {
            CheckEra(era);
            if (year < 1 || year > 9999)
                throw new ArgumentOutOfRangeException(nameof(year));
            return 12;
        }

        public override int GetYear(DateTime time)
        {
            CheckRange(time);
            GetHijriDate(time, out int year, out _, out _);
            return year;
        }

        public override bool IsLeapDay(int year, int month, int day, int era)
        {
            CheckEra(era);
            int daysInMonth = GetDaysInMonth(year, month, era);
            if (day < 1 || day > daysInMonth)
                throw new ArgumentOutOfRangeException(nameof(day));
            return month == 12 && day == 30 && IsLeapYear(year, era);
        }

        public override bool IsLeapMonth(int year, int month, int era)
        {
            CheckEra(era);
            if (month < 1 || month > 12)
                throw new ArgumentOutOfRangeException(nameof(month));
            return false;
        }

        public override bool IsLeapYear(int year, int era)
        {
            CheckEra(era);
            if (year < 1 || year > 9999)
                throw new ArgumentOutOfRangeException(nameof(year));
            int mod = (year * 11 + 14) % 30;
            return mod < 11;
        }

        public override DateTime ToDateTime(int year, int month, int day, int hour, int minute, int second, int millisecond, int era)
        {
            CheckEra(era);
            if (year < 1 || year > 9999)
                throw new ArgumentOutOfRangeException(nameof(year));
            if (month < 1 || month > 12)
                throw new ArgumentOutOfRangeException(nameof(month));
            int maxDay = GetDaysInMonth(year, month, era);
            if (day < 1 || day > maxDay)
                throw new ArgumentOutOfRangeException(nameof(day));

            long daysSinceEpoch = HijriToDays(year, month, day) + _hijriAdjustment;
            DateTime epoch = new DateTime(622, 7, 16);
            DateTime result = epoch.AddDays(daysSinceEpoch).Add(new TimeSpan(0, hour, minute, second, millisecond));
            CheckRange(result);
            return result;
        }

        public override int ToFourDigitYear(int year)
        {
            if (year < 0)
                throw new ArgumentOutOfRangeException(nameof(year));
            if (year > 99)
                return year;
            int max = TwoDigitYearMax;
            int century = max / 100;
            int cutoff = max % 100;
            int candidate = century * 100 + year;
            if (year > cutoff)
                candidate -= 100;
            return candidate;
        }

        private void CheckRange(DateTime time)
        {
            if (time < MinSupportedDateTime || time > MaxSupportedDateTime)
                throw new ArgumentOutOfRangeException(nameof(time));
        }

        private static void CheckEra(int era)
        {
            if (era != CurrentEra && era != HijriEra)
                throw new ArgumentOutOfRangeException(nameof(era));
        }

        private static long HijriToDays(int year, int month, int day)
        {
            long y = year - 1;
            long days = y * 354 + (3 + 11 * y) / 30;
            days += (long)Math.Floor(29.5 * (month - 1) + 0.5);
            days += day - 1;
            return days;
        }

        private void GetHijriDate(DateTime time, out int year, out int month, out int day)
        {
            DateTime epoch = new DateTime(622, 7, 16);
            long totalDays = (long)(time.Date - epoch).TotalDays - _hijriAdjustment;
            if (totalDays < 0)
                totalDays = 0;

            long cycle = totalDays / 10631;
            long rem = totalDays % 10631;
            long y = cycle * 30 + 1;

            int[] cycleLengths = new int[]
            {
                354, 354, 355, 354, 354, 355, 354, 355, 354, 354,
                355, 354, 354, 355, 354, 355, 354, 354, 355, 354,
                354, 355, 354, 354, 355, 354, 355, 354, 354, 355
            };

            for (int i = 0; i < 30; i++)
            {
                if (rem < cycleLengths[i])
                    break;
                rem -= cycleLengths[i];
                y++;
            }

            year = (int)y;
            month = 1;
            while (month <= 12)
            {
                int mDays = (month % 2 == 1) ? 30 : 29;
                if (month == 12 && IsLeapYear(year, HijriEra))
                    mDays = 30;
                if (rem < mDays)
                    break;
                rem -= mDays;
                month++;
            }

            day = (int)rem + 1;
        }
    }

    public partial class JapaneseCalendar : Calendar
    {
        private static readonly EraInfo[] s_eras = new EraInfo[]
        {
            new EraInfo(4, new DateTime(2019, 5, 1), 2019, 9999 - 2018),
            new EraInfo(3, new DateTime(1989, 1, 8), 1989, 2019 - 1988),
            new EraInfo(2, new DateTime(1926, 12, 25), 1926, 1989 - 1925),
            new EraInfo(1, new DateTime(1868, 9, 8), 1868, 1926 - 1911)
        };

        public JapaneseCalendar()
        {
        }

        public override DateTime MinSupportedDateTime => new DateTime(1868, 9, 8);

        public override DateTime MaxSupportedDateTime => new DateTime(9999, 12, 31, 23, 59, 59, 999);

        public override CalendarAlgorithmType AlgorithmType => CalendarAlgorithmType.SolarCalendar;

        public override int[] Eras => new int[] { 4, 3, 2, 1 };

        public override int TwoDigitYearMax
        {
            get
            {
                if (_twoDigitYearMax == -1)
                    _twoDigitYearMax = GetSystemTwoDigitYearSetting(Calendar.CAL_JAPAN, 99);
                return _twoDigitYearMax;
            }
            set
            {
                VerifyWritable();
                if (value < 99 || value > 9999)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _twoDigitYearMax = value;
            }
        }

        public override DateTime AddMonths(DateTime time, int months)
        {
            CheckRange(time);
            DateTime r = time.AddMonths(months);
            CheckRange(r);
            return r;
        }

        public override DateTime AddYears(DateTime time, int years)
        {
            CheckRange(time);
            DateTime r = time.AddYears(years);
            CheckRange(r);
            return r;
        }

        public override int GetDayOfMonth(DateTime time)
        {
            CheckRange(time);
            return time.Day;
        }

        public override DayOfWeek GetDayOfWeek(DateTime time)
        {
            CheckRange(time);
            return time.DayOfWeek;
        }

        public override int GetDayOfYear(DateTime time)
        {
            CheckRange(time);
            return time.DayOfYear;
        }

        public override int GetDaysInMonth(int year, int month, int era)
        {
            EraInfo info = GetEraInfo(era);
            int gYear = ToGregorianYear(year, info);
            return DateTime.DaysInMonth(gYear, month);
        }

        public override int GetDaysInYear(int year, int era)
        {
            EraInfo info = GetEraInfo(era);
            int gYear = ToGregorianYear(year, info);
            return DateTime.IsLeapYear(gYear) ? 366 : 365;
        }

        public override int GetEra(DateTime time)
        {
            CheckRange(time);
            for (int i = 0; i < s_eras.Length; i++)
            {
                if (time >= s_eras[i].StartDate)
                    return s_eras[i].Era;
            }
            return 1;
        }

        public override int GetLeapMonth(int year, int era)
        {
            GetEraInfo(era);
            return 0;
        }

        public override int GetMonth(DateTime time)
        {
            CheckRange(time);
            return time.Month;
        }

        public override int GetMonthsInYear(int year, int era)
        {
            GetEraInfo(era);
            return 12;
        }

        public override int GetYear(DateTime time)
        {
            CheckRange(time);
            EraInfo info = GetEraInfo(GetEra(time));
            return time.Year - info.YearOffset;
        }

        public override bool IsLeapDay(int year, int month, int day, int era)
        {
            EraInfo info = GetEraInfo(era);
            int gYear = ToGregorianYear(year, info);
            int days = DateTime.DaysInMonth(gYear, month);
            if (day < 1 || day > days)
                throw new ArgumentOutOfRangeException(nameof(day));
            return month == 2 && day == 29 && DateTime.IsLeapYear(gYear);
        }

        public override bool IsLeapMonth(int year, int month, int era)
        {
            GetEraInfo(era);
            if (month < 1 || month > 12)
                throw new ArgumentOutOfRangeException(nameof(month));
            return false;
        }

        public override bool IsLeapYear(int year, int era)
        {
            EraInfo info = GetEraInfo(era);
            int gYear = ToGregorianYear(year, info);
            return DateTime.IsLeapYear(gYear);
        }

        public override DateTime ToDateTime(int year, int month, int day, int hour, int minute, int second, int millisecond, int era)
        {
            EraInfo info = GetEraInfo(era);
            int gYear = ToGregorianYear(year, info);
            DateTime r = new DateTime(gYear, month, day, hour, minute, second, millisecond);
            CheckRange(r);
            return r;
        }

        public override int ToFourDigitYear(int year)
        {
            if (year < 0)
                throw new ArgumentOutOfRangeException(nameof(year));
            if (year > 99)
                return year;
            int max = TwoDigitYearMax;
            return year <= max ? year : year;
        }

        private void CheckRange(DateTime time)
        {
            if (time < MinSupportedDateTime || time > MaxSupportedDateTime)
                throw new ArgumentOutOfRangeException(nameof(time));
        }

        private static EraInfo GetEraInfo(int era)
        {
            if (era == CurrentEra)
                return s_eras[0];
            for (int i = 0; i < s_eras.Length; i++)
            {
                if (s_eras[i].Era == era)
                    return s_eras[i];
            }
            throw new ArgumentOutOfRangeException(nameof(era));
        }

        private static int ToGregorianYear(int year, EraInfo info)
        {
            if (year < 1 || year > info.MaxYearInEra)
                throw new ArgumentOutOfRangeException(nameof(year));
            return year + info.YearOffset;
        }

        private readonly struct EraInfo
        {
            public readonly int Era;
            public readonly DateTime StartDate;
            public readonly int YearOffset;
            public readonly int MaxYearInEra;

            public EraInfo(int era, DateTime startDate, int startYear, int maxYearInEra)
            {
                Era = era;
                StartDate = startDate;
                YearOffset = startYear - 1;
                MaxYearInEra = maxYearInEra;
            }
        }
    }

    public class JulianCalendar : Calendar
    {
        public static readonly int JulianEra = 1;

        public JulianCalendar()
        {
        }

        public override DateTime MinSupportedDateTime => DateTime.MinValue;

        public override DateTime MaxSupportedDateTime => DateTime.MaxValue;

        public override CalendarAlgorithmType AlgorithmType => CalendarAlgorithmType.SolarCalendar;

        public override int[] Eras => new int[] { JulianEra };

        public override int TwoDigitYearMax
        {
            get
            {
                if (_twoDigitYearMax == -1)
                    _twoDigitYearMax = GetSystemTwoDigitYearSetting(Calendar.CAL_JULIAN, 2029);
                return _twoDigitYearMax;
            }
            set
            {
                VerifyWritable();
                if (value < 99 || value > 9999)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _twoDigitYearMax = value;
            }
        }

        public override DateTime AddMonths(DateTime time, int months)
        {
            return time.AddMonths(months);
        }

        public override DateTime AddYears(DateTime time, int years)
        {
            return time.AddYears(years);
        }

        public override int GetDayOfMonth(DateTime time) => time.Day;

        public override DayOfWeek GetDayOfWeek(DateTime time) => time.DayOfWeek;

        public override int GetDayOfYear(DateTime time) => time.DayOfYear;

        public override int GetDaysInMonth(int year, int month, int era)
        {
            CheckEra(era);
            if (year < 1 || year > 9999)
                throw new ArgumentOutOfRangeException(nameof(year));
            if (month < 1 || month > 12)
                throw new ArgumentOutOfRangeException(nameof(month));
            if (month == 2)
                return IsLeapYear(year, era) ? 29 : 28;
            return DateTime.DaysInMonth(year, month);
        }

        public override int GetDaysInYear(int year, int era)
        {
            CheckEra(era);
            if (year < 1 || year > 9999)
                throw new ArgumentOutOfRangeException(nameof(year));
            return IsLeapYear(year, era) ? 366 : 365;
        }

        public override int GetEra(DateTime time) => JulianEra;

        public override int GetLeapMonth(int year, int era)
        {
            CheckEra(era);
            return 0;
        }

        public override int GetMonth(DateTime time) => time.Month;

        public override int GetMonthsInYear(int year, int era)
        {
            CheckEra(era);
            return 12;
        }

        public override int GetYear(DateTime time) => time.Year;

        public override bool IsLeapDay(int year, int month, int day, int era)
        {
            CheckEra(era);
            int days = GetDaysInMonth(year, month, era);
            if (day < 1 || day > days)
                throw new ArgumentOutOfRangeException(nameof(day));
            return month == 2 && day == 29 && IsLeapYear(year, era);
        }

        public override bool IsLeapMonth(int year, int month, int era)
        {
            CheckEra(era);
            if (month < 1 || month > 12)
                throw new ArgumentOutOfRangeException(nameof(month));
            return false;
        }

        public override bool IsLeapYear(int year, int era)
        {
            CheckEra(era);
            if (year < 1 || year > 9999)
                throw new ArgumentOutOfRangeException(nameof(year));
            return (year % 4) == 0;
        }

        public override DateTime ToDateTime(int year, int month, int day, int hour, int minute, int second, int millisecond, int era)
        {
            CheckEra(era);
            return new DateTime(year, month, day, hour, minute, second, millisecond);
        }

        public override int ToFourDigitYear(int year)
        {
            if (year < 0)
                throw new ArgumentOutOfRangeException(nameof(year));
            if (year > 99)
                return year;
            int max = TwoDigitYearMax;
            int century = max / 100;
            int cutoff = max % 100;
            int candidate = century * 100 + year;
            if (year > cutoff)
                candidate -= 100;
            return candidate;
        }

        private static void CheckEra(int era)
        {
            if (era != CurrentEra && era != JulianEra)
                throw new ArgumentOutOfRangeException(nameof(era));
        }
    }

    public partial class KoreanCalendar : Calendar
    {
        public const int KoreanEra = 1;
        private const int KoreanYearOffset = 2333;

        public KoreanCalendar()
        {
        }

        public override DateTime MinSupportedDateTime => DateTime.MinValue;

        public override DateTime MaxSupportedDateTime => DateTime.MaxValue;

        public override CalendarAlgorithmType AlgorithmType => CalendarAlgorithmType.SolarCalendar;

        public override int[] Eras => new int[] { KoreanEra };

        public override int TwoDigitYearMax
        {
            get
            {
                if (_twoDigitYearMax == -1)
                    _twoDigitYearMax = GetSystemTwoDigitYearSetting(Calendar.CAL_KOREA, 4362);
                return _twoDigitYearMax;
            }
            set
            {
                VerifyWritable();
                if (value < 99 || value > 9999)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _twoDigitYearMax = value;
            }
        }

        public override DateTime AddMonths(DateTime time, int months) => time.AddMonths(months);

        public override DateTime AddYears(DateTime time, int years) => time.AddYears(years);

        public override int GetDayOfMonth(DateTime time) => time.Day;

        public override DayOfWeek GetDayOfWeek(DateTime time) => time.DayOfWeek;

        public override int GetDayOfYear(DateTime time) => time.DayOfYear;

        public override int GetDaysInMonth(int year, int month, int era)
        {
            CheckEra(era);
            return DateTime.DaysInMonth(ToGregorianYear(year), month);
        }

        public override int GetDaysInYear(int year, int era)
        {
            CheckEra(era);
            int gYear = ToGregorianYear(year);
            return DateTime.IsLeapYear(gYear) ? 366 : 365;
        }

        public override int GetEra(DateTime time) => KoreanEra;

        public override int GetLeapMonth(int year, int era)
        {
            CheckEra(era);
            return 0;
        }

        public override int GetMonth(DateTime time) => time.Month;

        public override int GetMonthsInYear(int year, int era)
        {
            CheckEra(era);
            return 12;
        }

        public override int GetYear(DateTime time) => time.Year + KoreanYearOffset;

        public override bool IsLeapDay(int year, int month, int day, int era)
        {
            CheckEra(era);
            int gYear = ToGregorianYear(year);
            int days = DateTime.DaysInMonth(gYear, month);
            if (day < 1 || day > days)
                throw new ArgumentOutOfRangeException(nameof(day));
            return month == 2 && day == 29 && DateTime.IsLeapYear(gYear);
        }

        public override bool IsLeapMonth(int year, int month, int era)
        {
            CheckEra(era);
            if (month < 1 || month > 12)
                throw new ArgumentOutOfRangeException(nameof(month));
            return false;
        }

        public override bool IsLeapYear(int year, int era)
        {
            CheckEra(era);
            return DateTime.IsLeapYear(ToGregorianYear(year));
        }

        public override DateTime ToDateTime(int year, int month, int day, int hour, int minute, int second, int millisecond, int era)
        {
            CheckEra(era);
            return new DateTime(ToGregorianYear(year), month, day, hour, minute, second, millisecond);
        }

        public override int ToFourDigitYear(int year)
        {
            if (year < 0)
                throw new ArgumentOutOfRangeException(nameof(year));
            if (year > 99)
                return year;
            int max = TwoDigitYearMax;
            int century = max / 100;
            int cutoff = max % 100;
            int candidate = century * 100 + year;
            if (year > cutoff)
                candidate -= 100;
            return candidate;
        }

        private static void CheckEra(int era)
        {
            if (era != CurrentEra && era != KoreanEra)
                throw new ArgumentOutOfRangeException(nameof(era));
        }

        private static int ToGregorianYear(int koreanYear)
        {
            int gYear = koreanYear - KoreanYearOffset;
            if (gYear < 1 || gYear > 9999)
                throw new ArgumentOutOfRangeException(nameof(koreanYear));
            return gYear;
        }
    }

    public class PersianCalendar : Calendar
    {
        public static readonly int PersianEra = 1;
        private const int PersianYearOffset = 621;

        public PersianCalendar()
        {
        }

        public override DateTime MinSupportedDateTime => new DateTime(622, 3, 21);

        public override DateTime MaxSupportedDateTime => new DateTime(9999, 12, 31, 23, 59, 59, 999);

        public override CalendarAlgorithmType AlgorithmType => CalendarAlgorithmType.SolarCalendar;

        public override int[] Eras => new int[] { PersianEra };

        public override int TwoDigitYearMax
        {
            get
            {
                if (_twoDigitYearMax == -1)
                    _twoDigitYearMax = GetSystemTwoDigitYearSetting(Calendar.CAL_PERSIAN, 1408);
                return _twoDigitYearMax;
            }
            set
            {
                VerifyWritable();
                if (value < 99 || value > 9999)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _twoDigitYearMax = value;
            }
        }

        public override DateTime AddMonths(DateTime time, int months)
        {
            CheckRange(time);
            DateTime r = time.AddMonths(months);
            CheckRange(r);
            return r;
        }

        public override DateTime AddYears(DateTime time, int years)
        {
            CheckRange(time);
            DateTime r = time.AddYears(years);
            CheckRange(r);
            return r;
        }

        public override int GetDayOfMonth(DateTime time)
        {
            CheckRange(time);
            return time.Day;
        }

        public override DayOfWeek GetDayOfWeek(DateTime time)
        {
            CheckRange(time);
            return time.DayOfWeek;
        }

        public override int GetDayOfYear(DateTime time)
        {
            CheckRange(time);
            return time.DayOfYear;
        }

        public override int GetDaysInMonth(int year, int month, int era)
        {
            CheckEra(era);
            if (year < 1 || year > 9378)
                throw new ArgumentOutOfRangeException(nameof(year));
            if (month < 1 || month > 12)
                throw new ArgumentOutOfRangeException(nameof(month));
            if (month <= 6)
                return 31;
            if (month <= 11)
                return 30;
            return IsLeapYear(year, era) ? 30 : 29;
        }

        public override int GetDaysInYear(int year, int era)
        {
            CheckEra(era);
            if (year < 1 || year > 9378)
                throw new ArgumentOutOfRangeException(nameof(year));
            return IsLeapYear(year, era) ? 366 : 365;
        }

        public override int GetEra(DateTime time)
        {
            CheckRange(time);
            return PersianEra;
        }

        public override int GetLeapMonth(int year, int era)
        {
            CheckEra(era);
            return 0;
        }

        public override int GetMonth(DateTime time)
        {
            CheckRange(time);
            return time.Month;
        }

        public override int GetMonthsInYear(int year, int era)
        {
            CheckEra(era);
            return 12;
        }

        public override int GetYear(DateTime time)
        {
            CheckRange(time);
            int year = time.Year - PersianYearOffset;
            if (time < new DateTime(time.Year, 3, 21))
                year--;
            return year;
        }

        public override bool IsLeapDay(int year, int month, int day, int era)
        {
            CheckEra(era);
            int days = GetDaysInMonth(year, month, era);
            if (day < 1 || day > days)
                throw new ArgumentOutOfRangeException(nameof(day));
            return month == 12 && day == 30 && IsLeapYear(year, era);
        }

        public override bool IsLeapMonth(int year, int month, int era)
        {
            CheckEra(era);
            if (month < 1 || month > 12)
                throw new ArgumentOutOfRangeException(nameof(month));
            return false;
        }

        public override bool IsLeapYear(int year, int era)
        {
            CheckEra(era);
            if (year < 1 || year > 9378)
                throw new ArgumentOutOfRangeException(nameof(year));
            int mod = ((year * 25) + 11) % 33;
            return mod < 8;
        }

        public override DateTime ToDateTime(int year, int month, int day, int hour, int minute, int second, int millisecond, int era)
        {
            CheckEra(era);
            if (year < 1 || year > 9378)
                throw new ArgumentOutOfRangeException(nameof(year));
            int gYear = year + PersianYearOffset;
            DateTime r = new DateTime(gYear, month, day, hour, minute, second, millisecond);
            CheckRange(r);
            return r;
        }

        public override int ToFourDigitYear(int year)
        {
            if (year < 0)
                throw new ArgumentOutOfRangeException(nameof(year));
            if (year > 99)
                return year;
            int max = TwoDigitYearMax;
            int century = max / 100;
            int cutoff = max % 100;
            int candidate = century * 100 + year;
            if (year > cutoff)
                candidate -= 100;
            return candidate;
        }

        private void CheckRange(DateTime time)
        {
            if (time < MinSupportedDateTime || time > MaxSupportedDateTime)
                throw new ArgumentOutOfRangeException(nameof(time));
        }

        private static void CheckEra(int era)
        {
            if (era != CurrentEra && era != PersianEra)
                throw new ArgumentOutOfRangeException(nameof(era));
        }
    }

    public partial class TaiwanCalendar : Calendar
    {
        private const int TaiwanYearOffset = 1911;

        public TaiwanCalendar()
        {
        }

        public override DateTime MinSupportedDateTime => new DateTime(1912, 1, 1);

        public override DateTime MaxSupportedDateTime => DateTime.MaxValue;

        public override CalendarAlgorithmType AlgorithmType => CalendarAlgorithmType.SolarCalendar;

        public override int[] Eras => new int[] { 1 };

        public override int TwoDigitYearMax
        {
            get
            {
                if (_twoDigitYearMax == -1)
                    _twoDigitYearMax = GetSystemTwoDigitYearSetting(Calendar.CAL_TAIWAN, 99);
                return _twoDigitYearMax;
            }
            set
            {
                VerifyWritable();
                if (value < 99 || value > 9999)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _twoDigitYearMax = value;
            }
        }

        public override DateTime AddMonths(DateTime time, int months)
        {
            CheckRange(time);
            DateTime r = time.AddMonths(months);
            CheckRange(r);
            return r;
        }

        public override DateTime AddYears(DateTime time, int years)
        {
            CheckRange(time);
            DateTime r = time.AddYears(years);
            CheckRange(r);
            return r;
        }

        public override int GetDayOfMonth(DateTime time)
        {
            CheckRange(time);
            return time.Day;
        }

        public override DayOfWeek GetDayOfWeek(DateTime time)
        {
            CheckRange(time);
            return time.DayOfWeek;
        }

        public override int GetDayOfYear(DateTime time)
        {
            CheckRange(time);
            return time.DayOfYear;
        }

        public override int GetDaysInMonth(int year, int month, int era)
        {
            CheckEra(era);
            return DateTime.DaysInMonth(ToGregorianYear(year), month);
        }

        public override int GetDaysInYear(int year, int era)
        {
            CheckEra(era);
            int gYear = ToGregorianYear(year);
            return DateTime.IsLeapYear(gYear) ? 366 : 365;
        }

        public override int GetEra(DateTime time)
        {
            CheckRange(time);
            return 1;
        }

        public override int GetLeapMonth(int year, int era)
        {
            CheckEra(era);
            return 0;
        }

        public override int GetMonth(DateTime time)
        {
            CheckRange(time);
            return time.Month;
        }

        public override int GetMonthsInYear(int year, int era)
        {
            CheckEra(era);
            return 12;
        }

        public override int GetYear(DateTime time)
        {
            CheckRange(time);
            return time.Year - TaiwanYearOffset;
        }

        public override bool IsLeapDay(int year, int month, int day, int era)
        {
            CheckEra(era);
            int gYear = ToGregorianYear(year);
            int days = DateTime.DaysInMonth(gYear, month);
            if (day < 1 || day > days)
                throw new ArgumentOutOfRangeException(nameof(day));
            return month == 2 && day == 29 && DateTime.IsLeapYear(gYear);
        }

        public override bool IsLeapMonth(int year, int month, int era)
        {
            CheckEra(era);
            if (month < 1 || month > 12)
                throw new ArgumentOutOfRangeException(nameof(month));
            return false;
        }

        public override bool IsLeapYear(int year, int era)
        {
            CheckEra(era);
            return DateTime.IsLeapYear(ToGregorianYear(year));
        }

        public override DateTime ToDateTime(int year, int month, int day, int hour, int minute, int second, int millisecond, int era)
        {
            CheckEra(era);
            DateTime r = new DateTime(ToGregorianYear(year), month, day, hour, minute, second, millisecond);
            CheckRange(r);
            return r;
        }

        public override int ToFourDigitYear(int year)
        {
            if (year < 0)
                throw new ArgumentOutOfRangeException(nameof(year));
            if (year > 99)
                return year;
            int max = TwoDigitYearMax;
            return year <= max ? year : year;
        }

        private void CheckRange(DateTime time)
        {
            if (time < MinSupportedDateTime || time > MaxSupportedDateTime)
                throw new ArgumentOutOfRangeException(nameof(time));
        }

        private static void CheckEra(int era)
        {
            if (era != CurrentEra && era != 1)
                throw new ArgumentOutOfRangeException(nameof(era));
        }

        private static int ToGregorianYear(int taiwanYear)
        {
            int gYear = taiwanYear + TaiwanYearOffset;
            if (gYear < 1912 || gYear > 9999)
                throw new ArgumentOutOfRangeException(nameof(taiwanYear));
            return gYear;
        }
    }

    public partial class ThaiBuddhistCalendar : Calendar
    {
        public const int ThaiBuddhistEra = 1;
        private const int ThaiBuddhistYearOffset = 543;

        public ThaiBuddhistCalendar()
        {
        }

        public override DateTime MinSupportedDateTime => DateTime.MinValue;

        public override DateTime MaxSupportedDateTime => DateTime.MaxValue;

        public override CalendarAlgorithmType AlgorithmType => CalendarAlgorithmType.SolarCalendar;

        public override int[] Eras => new int[] { ThaiBuddhistEra };

        public override int TwoDigitYearMax
        {
            get
            {
                if (_twoDigitYearMax == -1)
                    _twoDigitYearMax = GetSystemTwoDigitYearSetting(Calendar.CAL_THAI, 2572);
                return _twoDigitYearMax;
            }
            set
            {
                VerifyWritable();
                if (value < 99 || value > 9999)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _twoDigitYearMax = value;
            }
        }

        public override DateTime AddMonths(DateTime time, int months) => time.AddMonths(months);

        public override DateTime AddYears(DateTime time, int years) => time.AddYears(years);

        public override int GetDayOfMonth(DateTime time) => time.Day;

        public override DayOfWeek GetDayOfWeek(DateTime time) => time.DayOfWeek;

        public override int GetDayOfYear(DateTime time) => time.DayOfYear;

        public override int GetDaysInMonth(int year, int month, int era)
        {
            CheckEra(era);
            return DateTime.DaysInMonth(ToGregorianYear(year), month);
        }

        public override int GetDaysInYear(int year, int era)
        {
            CheckEra(era);
            int gYear = ToGregorianYear(year);
            return DateTime.IsLeapYear(gYear) ? 366 : 365;
        }

        public override int GetEra(DateTime time) => ThaiBuddhistEra;

        public override int GetLeapMonth(int year, int era)
        {
            CheckEra(era);
            return 0;
        }

        public override int GetMonth(DateTime time) => time.Month;

        public override int GetMonthsInYear(int year, int era)
        {
            CheckEra(era);
            return 12;
        }

        public override int GetYear(DateTime time) => time.Year + ThaiBuddhistYearOffset;

        public override bool IsLeapDay(int year, int month, int day, int era)
        {
            CheckEra(era);
            int gYear = ToGregorianYear(year);
            int days = DateTime.DaysInMonth(gYear, month);
            if (day < 1 || day > days)
                throw new ArgumentOutOfRangeException(nameof(day));
            return month == 2 && day == 29 && DateTime.IsLeapYear(gYear);
        }

        public override bool IsLeapMonth(int year, int month, int era)
        {
            CheckEra(era);
            if (month < 1 || month > 12)
                throw new ArgumentOutOfRangeException(nameof(month));
            return false;
        }

        public override bool IsLeapYear(int year, int era)
        {
            CheckEra(era);
            return DateTime.IsLeapYear(ToGregorianYear(year));
        }

        public override DateTime ToDateTime(int year, int month, int day, int hour, int minute, int second, int millisecond, int era)
        {
            CheckEra(era);
            return new DateTime(ToGregorianYear(year), month, day, hour, minute, second, millisecond);
        }

        public override int ToFourDigitYear(int year)
        {
            if (year < 0)
                throw new ArgumentOutOfRangeException(nameof(year));
            if (year > 99)
                return year;
            int max = TwoDigitYearMax;
            int century = max / 100;
            int cutoff = max % 100;
            int candidate = century * 100 + year;
            if (year > cutoff)
                candidate -= 100;
            return candidate;
        }

        private static void CheckEra(int era)
        {
            if (era != CurrentEra && era != ThaiBuddhistEra)
                throw new ArgumentOutOfRangeException(nameof(era));
        }

        private static int ToGregorianYear(int thaiYear)
        {
            int gYear = thaiYear - ThaiBuddhistYearOffset;
            if (gYear < 1 || gYear > 9999)
                throw new ArgumentOutOfRangeException(nameof(thaiYear));
            return gYear;
        }
    }

    public class UmAlQuraCalendar : Calendar
    {
        public const int UmAlQuraEra = 1;

        public UmAlQuraCalendar()
        {
        }

        public override DateTime MinSupportedDateTime => new DateTime(1900, 4, 30);

        public override DateTime MaxSupportedDateTime => new DateTime(2077, 11, 16, 23, 59, 59, 999);

        public override CalendarAlgorithmType AlgorithmType => CalendarAlgorithmType.LunarCalendar;

        public override int[] Eras => new int[] { UmAlQuraEra };

        public override int TwoDigitYearMax
        {
            get
            {
                if (_twoDigitYearMax == -1)
                    _twoDigitYearMax = GetSystemTwoDigitYearSetting(Calendar.CAL_UMALQURA, 1451);
                return _twoDigitYearMax;
            }
            set
            {
                VerifyWritable();
                if (value < 99 || value > 9999)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _twoDigitYearMax = value;
            }
        }

        public override DateTime AddMonths(DateTime time, int months)
        {
            CheckRange(time);
            long days = (long)(months * 29.530588);
            DateTime r = time.AddDays(days);
            CheckRange(r);
            return r;
        }

        public override DateTime AddYears(DateTime time, int years)
        {
            CheckRange(time);
            return AddMonths(time, years * 12);
        }

        public override int GetDayOfMonth(DateTime time)
        {
            CheckRange(time);
            GetUmAlQuraDate(time, out _, out _, out int day);
            return day;
        }

        public override DayOfWeek GetDayOfWeek(DateTime time)
        {
            CheckRange(time);
            return time.DayOfWeek;
        }

        public override int GetDayOfYear(DateTime time)
        {
            CheckRange(time);
            GetUmAlQuraDate(time, out int year, out int month, out int day);
            int days = day;
            for (int m = 1; m < month; m++)
                days += GetDaysInMonth(year, m, UmAlQuraEra);
            return days;
        }

        public override int GetDaysInMonth(int year, int month, int era)
        {
            CheckEra(era);
            if (year < 1318 || year > 1500)
                throw new ArgumentOutOfRangeException(nameof(year));
            if (month < 1 || month > 12)
                throw new ArgumentOutOfRangeException(nameof(month));
            if (month == 12 && IsLeapYear(year, era))
                return 30;
            return (month % 2 == 1) ? 30 : 29;
        }

        public override int GetDaysInYear(int year, int era)
        {
            CheckEra(era);
            if (year < 1318 || year > 1500)
                throw new ArgumentOutOfRangeException(nameof(year));
            return IsLeapYear(year, era) ? 355 : 354;
        }

        public override int GetEra(DateTime time)
        {
            CheckRange(time);
            return UmAlQuraEra;
        }

        public override int GetLeapMonth(int year, int era)
        {
            CheckEra(era);
            return 0;
        }

        public override int GetMonth(DateTime time)
        {
            CheckRange(time);
            GetUmAlQuraDate(time, out _, out int month, out _);
            return month;
        }

        public override int GetMonthsInYear(int year, int era)
        {
            CheckEra(era);
            if (year < 1318 || year > 1500)
                throw new ArgumentOutOfRangeException(nameof(year));
            return 12;
        }

        public override int GetYear(DateTime time)
        {
            CheckRange(time);
            GetUmAlQuraDate(time, out int year, out _, out _);
            return year;
        }

        public override bool IsLeapDay(int year, int month, int day, int era)
        {
            CheckEra(era);
            int days = GetDaysInMonth(year, month, era);
            if (day < 1 || day > days)
                throw new ArgumentOutOfRangeException(nameof(day));
            return month == 12 && day == 30 && IsLeapYear(year, era);
        }

        public override bool IsLeapMonth(int year, int month, int era)
        {
            CheckEra(era);
            if (month < 1 || month > 12)
                throw new ArgumentOutOfRangeException(nameof(month));
            return false;
        }

        public override bool IsLeapYear(int year, int era)
        {
            CheckEra(era);
            if (year < 1318 || year > 1500)
                throw new ArgumentOutOfRangeException(nameof(year));
            int mod = (year * 11 + 14) % 30;
            return mod < 11;
        }

        public override DateTime ToDateTime(int year, int month, int day, int hour, int minute, int second, int millisecond, int era)
        {
            CheckEra(era);
            if (year < 1318 || year > 1500)
                throw new ArgumentOutOfRangeException(nameof(year));
            if (month < 1 || month > 12)
                throw new ArgumentOutOfRangeException(nameof(month));
            int maxDay = GetDaysInMonth(year, month, era);
            if (day < 1 || day > maxDay)
                throw new ArgumentOutOfRangeException(nameof(day));

            long daysSinceEpoch = (long)((year - 1318) * 354.367) + (long)((month - 1) * 29.53) + (day - 1);
            DateTime r = MinSupportedDateTime.AddDays(daysSinceEpoch).Add(new TimeSpan(0, hour, minute, second, millisecond));
            CheckRange(r);
            return r;
        }

        public override int ToFourDigitYear(int year)
        {
            if (year < 0)
                throw new ArgumentOutOfRangeException(nameof(year));
            if (year > 99)
                return year;
            int max = TwoDigitYearMax;
            int century = max / 100;
            int cutoff = max % 100;
            int candidate = century * 100 + year;
            if (year > cutoff)
                candidate -= 100;
            return candidate;
        }

        private void CheckRange(DateTime time)
        {
            if (time < MinSupportedDateTime || time > MaxSupportedDateTime)
                throw new ArgumentOutOfRangeException(nameof(time));
        }

        private static void CheckEra(int era)
        {
            if (era != CurrentEra && era != UmAlQuraEra)
                throw new ArgumentOutOfRangeException(nameof(era));
        }

        private void GetUmAlQuraDate(DateTime time, out int year, out int month, out int day)
        {
            long totalDays = (long)(time.Date - MinSupportedDateTime).TotalDays;
            if (totalDays < 0)
                totalDays = 0;

            year = 1318 + (int)(totalDays / 354.367);
            long rem = totalDays - (long)((year - 1318) * 354.367);
            if (rem < 0)
            {
                year--;
                rem = totalDays - (long)((year - 1318) * 354.367);
            }

            month = 1;
            while (month <= 12)
            {
                int mDays = (month % 2 == 1) ? 30 : 29;
                if (month == 12 && IsLeapYear(year, UmAlQuraEra))
                    mDays = 30;
                if (rem < mDays)
                    break;
                rem -= mDays;
                month++;
            }

            day = (int)rem + 1;
        }
    }

    public class RegionInfo
    {
        private readonly string _name;
        private readonly string _englishName;
        private readonly string _displayName;
        private readonly string _nativeName;
        private readonly string _twoLetterIso;
        private readonly string _threeLetterIso;
        private readonly string _threeLetterWindows;
        private readonly bool _isMetric;
        private readonly int _geoId;
        private readonly string _currencyEnglishName;
        private readonly string _currencyNativeName;
        private readonly string _currencySymbol;
        private readonly string _isoCurrencySymbol;

        private RegionInfo(
            string name,
            string englishName,
            string displayName,
            string nativeName,
            string twoLetterIso,
            string threeLetterIso,
            string threeLetterWindows,
            bool isMetric,
            int geoId,
            string currencyEnglishName,
            string currencyNativeName,
            string currencySymbol,
            string isoCurrencySymbol)
        {
            _name = name;
            _englishName = englishName;
            _displayName = displayName;
            _nativeName = nativeName;
            _twoLetterIso = twoLetterIso;
            _threeLetterIso = threeLetterIso;
            _threeLetterWindows = threeLetterWindows;
            _isMetric = isMetric;
            _geoId = geoId;
            _currencyEnglishName = currencyEnglishName;
            _currencyNativeName = currencyNativeName;
            _currencySymbol = currencySymbol;
            _isoCurrencySymbol = isoCurrencySymbol;
        }

        public RegionInfo(string name)
        {
            if (name is null)
                throw new ArgumentNullException(nameof(name));
            if (name.Length == 0)
                throw new ArgumentException("Region name cannot be empty.", nameof(name));

            RegionInfo resolved = ResolveByName(name);
            _name = resolved._name;
            _englishName = resolved._englishName;
            _displayName = resolved._displayName;
            _nativeName = resolved._nativeName;
            _twoLetterIso = resolved._twoLetterIso;
            _threeLetterIso = resolved._threeLetterIso;
            _threeLetterWindows = resolved._threeLetterWindows;
            _isMetric = resolved._isMetric;
            _geoId = resolved._geoId;
            _currencyEnglishName = resolved._currencyEnglishName;
            _currencyNativeName = resolved._currencyNativeName;
            _currencySymbol = resolved._currencySymbol;
            _isoCurrencySymbol = resolved._isoCurrencySymbol;
        }

        public RegionInfo(int culture)
            : this(CultureToRegionName(culture))
        {
        }

        public static RegionInfo CurrentRegion => new RegionInfo("US");

        public virtual string Name => _name;

        public virtual string EnglishName => _englishName;

        public virtual string DisplayName => _displayName;

        public virtual string NativeName => _nativeName;

        public virtual string TwoLetterISORegionName => _twoLetterIso;

        public virtual string ThreeLetterISORegionName => _threeLetterIso;

        public virtual string ThreeLetterWindowsRegionName => _threeLetterWindows;

        public virtual bool IsMetric => _isMetric;

        public virtual int GeoId => _geoId;

        public virtual string CurrencyEnglishName => _currencyEnglishName;

        public virtual string CurrencyNativeName => _currencyNativeName;

        public virtual string CurrencySymbol => _currencySymbol;

        public virtual string ISOCurrencySymbol => _isoCurrencySymbol;

        public override bool Equals([NotNullWhen(true)] object? value)
        {
            return value is RegionInfo other && string.Equals(_name, other._name, StringComparison.OrdinalIgnoreCase);
        }

        public override int GetHashCode()
        {
            return StringComparer.OrdinalIgnoreCase.GetHashCode(_name);
        }

        public override string ToString() => _name;

        private static string CultureToRegionName(int culture)
        {
            return culture switch
            {
                0x0409 => "US",
                0x0809 => "GB",
                0x0411 => "JP",
                0x0412 => "KR",
                0x0404 => "TW",
                0x0804 => "CN",
                0x0407 => "DE",
                0x040C => "FR",
                0x0410 => "IT",
                0x0C0A => "ES",
                0x041E => "TH",
                0x0429 => "IR",
                0x0401 => "SA",
                0x040D => "IL",
                _ => throw new ArgumentException($"Unknown culture LCID: {culture}", nameof(culture))
            };
        }

        private static RegionInfo ResolveByName(string name)
        {
            string normalized = name.ToUpperInvariant();
            if (normalized.Contains('-'))
            {
                string[] parts = normalized.Split('-');
                normalized = parts[^1];
            }

            return normalized switch
            {
                "US" => new RegionInfo("US", "United States", "United States", "United States", "US", "USA", "USA", false, 244, "US Dollar", "US Dollar", "$", "USD"),
                "GB" or "UK" => new RegionInfo("GB", "United Kingdom", "United Kingdom", "United Kingdom", "GB", "GBR", "GBR", true, 242, "British Pound", "Pound Sterling", "£", "GBP"),
                "JP" => new RegionInfo("JP", "Japan", "Japan", "日本", "JP", "JPN", "JPN", true, 122, "Japanese Yen", "円", "¥", "JPY"),
                "KR" => new RegionInfo("KR", "Korea", "Korea", "대한민국", "KR", "KOR", "KOR", true, 134, "Korean Won", "원", "₩", "KRW"),
                "TW" => new RegionInfo("TW", "Taiwan", "Taiwan", "台灣", "TW", "TWN", "TWN", true, 237, "New Taiwan Dollar", "新台幣", "NT$", "TWD"),
                "CN" => new RegionInfo("CN", "China", "China", "中国", "CN", "CHN", "CHN", true, 45, "Chinese Yuan", "人民币", "¥", "CNY"),
                "DE" => new RegionInfo("DE", "Germany", "Germany", "Deutschland", "DE", "DEU", "DEU", true, 94, "Euro", "Euro", "€", "EUR"),
                "FR" => new RegionInfo("FR", "France", "France", "France", "FR", "FRA", "FRA", true, 84, "Euro", "Euro", "€", "EUR"),
                "IT" => new RegionInfo("IT", "Italy", "Italy", "Italia", "IT", "ITA", "ITA", true, 118, "Euro", "Euro", "€", "EUR"),
                "ES" => new RegionInfo("ES", "Spain", "Spain", "España", "ES", "ESP", "ESP", true, 217, "Euro", "Euro", "€", "EUR"),
                "TH" => new RegionInfo("TH", "Thailand", "Thailand", "ประเทศไทย", "TH", "THA", "THA", true, 227, "Thai Baht", "บาท", "฿", "THB"),
                "IR" => new RegionInfo("IR", "Iran", "Iran", "ایران", "IR", "IRN", "IRN", true, 116, "Iranian Rial", "ریال", "﷼", "IRR"),
                "SA" => new RegionInfo("SA", "Saudi Arabia", "Saudi Arabia", "المملكة العربية السعودية", "SA", "SAU", "SAU", true, 205, "Saudi Riyal", "ريال سعودي", "﷼", "SAR"),
                "IL" => new RegionInfo("IL", "Israel", "Israel", "ישראל", "IL", "ISR", "ISR", true, 117, "Israeli New Shekel", "שקל חדש", "₪", "ILS"),
                _ => throw new ArgumentException($"Unknown region name: {name}", nameof(name))
            };
        }
    }
}
