using System.Globalization;
using System.Text;

namespace System
{
    /// <summary>DateOnly / TimeOnly 的格式化与解析引擎，对齐 .NET 11 标准格式与自定义格式行为。</summary>
    internal static class DateOnlyTimeOnlyFormat
    {
        private static readonly string[] s_dateFlexibleFormats = new string[]
        {
            "yyyy-MM-dd", "yyyy-M-d", "yyyy/MM/dd", "yyyy/M/d",
            "MM/dd/yyyy", "M/d/yyyy", "M/d/yy", "MM-dd-yyyy",
            "yyyyMMdd", "dd MMM yyyy", "d MMM yyyy", "MMM d, yyyy", "MMMM d, yyyy",
            "dddd, dd MMMM yyyy", "dddd, MMMM d, yyyy"
        };

        private static readonly string[] s_timeFlexibleFormats = new string[]
        {
            "HH:mm", "H:mm", "HH:mm:ss", "H:mm:ss",
            "HH:mm:ss.FFFFFFF", "H:mm:ss.FFFFFFF",
            "h:mm tt", "h:mm:ss tt", "hh:mm tt", "hh:mm:ss tt",
            "h:mmtt", "h:mm:sstt", "hh:mmtt", "hh:mm:sstt",
            "HHmm", "HHmmss"
        };

        private static DateTimeFormatInfo GetFormatInfo(IFormatProvider provider)
        {
            if (provider is DateTimeFormatInfo dfi) return dfi;
            if (provider is CultureInfo culture) return culture.DateTimeFormat;
            return CultureInfo.InvariantCulture.DateTimeFormat;
        }

        private static bool IsWhite(char c) => c == ' ' || c == '\t' || c == '\n' || c == '\r';

        private static string TrimWhite(string s)
        {
            int start = 0;
            int end = s.Length;
            while (start < end && IsWhite(s[start])) start++;
            while (end > start && IsWhite(s[end - 1])) end--;
            return start == 0 && end == s.Length ? s : s.Substring(start, end - start);
        }

        private static bool IsDigit(char c) => c >= '0' && c <= '9';

        private static bool EqualIgnoreCase(string a, int offset, string b)
        {
            if (offset < 0 || offset + b.Length > a.Length) return false;
            for (int i = 0; i < b.Length; i++)
            {
                char ca = a[offset + i];
                char cb = b[i];
                if (ca >= 'A' && ca <= 'Z') ca = (char)(ca + 32);
                if (cb >= 'A' && cb <= 'Z') cb = (char)(cb + 32);
                if (ca != cb) return false;
            }
            return true;
        }

        private static void AppendPad(StringBuilder sb, int value, int width)
        {
            string s = value.ToString();
            for (int i = s.Length; i < width; i++) sb.Append('0');
            sb.Append(s);
        }

        private static int CountRun(string format, int start, char c)
        {
            int i = start;
            while (i < format.Length && format[i] == c) i++;
            return i - start;
        }

        // ── Formatting ──────────────────────────────────────────────────────────

        internal static string FormatDate(DateOnly value, string format, IFormatProvider provider)
        {
            DateTimeFormatInfo dfi = GetFormatInfo(provider);
            if (format == null || format.Length == 0) format = "d";
            if (format.Length == 1)
            {
                char sc = format[0];
                if (sc == 'd') format = dfi.ShortDatePattern;
                else if (sc == 'D') format = dfi.LongDatePattern;
                else if (sc == 'o' || sc == 'O') format = "yyyy-MM-dd";
                else if (sc == 'r' || sc == 'R') format = "ddd, dd MMM yyyy";
                else if (sc == 'm' || sc == 'M') format = "MMMM dd";
                else if (sc == 'y' || sc == 'Y') format = "yyyy MMMM";
            }
            return RunDateFormat(value, format, dfi);
        }

        private static string RunDateFormat(DateOnly value, string format, DateTimeFormatInfo dfi)
        {
            StringBuilder sb = new StringBuilder(format.Length + 8);
            int i = 0;
            while (i < format.Length)
            {
                char c = format[i];
                if (c == '\'' || c == '"')
                {
                    char quote = c;
                    i++;
                    while (i < format.Length && format[i] != quote)
                    {
                        sb.Append(format[i]);
                        i++;
                    }
                    if (i < format.Length) i++;
                    continue;
                }
                if (c == '\\')
                {
                    if (i + 1 < format.Length) sb.Append(format[i + 1]);
                    i += 2;
                    continue;
                }
                bool forceSingle = false;
                if (c == '%')
                {
                    i++;
                    if (i >= format.Length) break;
                    c = format[i];
                    forceSingle = true;
                }
                int run = forceSingle ? 1 : CountRun(format, i, c);
                if (c == 'y')
                {
                    int year = value.Year;
                    if (run <= 2) AppendPad(sb, year % 100, 2);
                    else AppendPad(sb, year, run);
                    i += run;
                }
                else if (c == 'M')
                {
                    int month = value.Month;
                    if (run >= 4) sb.Append(dfi.GetMonthName(month));
                    else if (run == 3) sb.Append(dfi.GetAbbreviatedMonthName(month));
                    else if (run == 2) AppendPad(sb, month, 2);
                    else sb.Append(month.ToString());
                    i += run;
                }
                else if (c == 'd')
                {
                    int day = value.Day;
                    if (run >= 4) sb.Append(dfi.GetDayName(value.DayOfWeek));
                    else if (run == 3) sb.Append(dfi.GetAbbreviatedDayName(value.DayOfWeek));
                    else if (run == 2) AppendPad(sb, day, 2);
                    else sb.Append(day.ToString());
                    i += run;
                }
                else if (c == 'g' && run >= 2)
                {
                    sb.Append("A.D.");
                    i += run;
                }
                else
                {
                    sb.Append(c);
                    i += run;
                }
            }
            return sb.ToString();
        }

        internal static string FormatTime(TimeOnly value, string format, IFormatProvider provider)
        {
            DateTimeFormatInfo dfi = GetFormatInfo(provider);
            if (format == null || format.Length == 0) format = "t";
            if (format.Length == 1)
            {
                char sc = format[0];
                if (sc == 't') format = dfi.ShortTimePattern;
                else if (sc == 'T') format = dfi.LongTimePattern;
                else if (sc == 'o' || sc == 'O') format = "HH:mm:ss.fffffff";
                else if (sc == 'r' || sc == 'R') format = "HH:mm:ss";
            }
            return RunTimeFormat(value, format);
        }

        private static string RunTimeFormat(TimeOnly value, string format)
        {
            StringBuilder sb = new StringBuilder(format.Length + 8);
            int hour = value.Hour;
            int minute = value.Minute;
            int second = value.Second;
            int fraction = (int)(value.Ticks % TimeSpan.TicksPerSecond);
            int i = 0;
            while (i < format.Length)
            {
                char c = format[i];
                if (c == '\'' || c == '"')
                {
                    char quote = c;
                    i++;
                    while (i < format.Length && format[i] != quote)
                    {
                        sb.Append(format[i]);
                        i++;
                    }
                    if (i < format.Length) i++;
                    continue;
                }
                if (c == '\\')
                {
                    if (i + 1 < format.Length) sb.Append(format[i + 1]);
                    i += 2;
                    continue;
                }
                bool forceSingle = false;
                if (c == '%')
                {
                    i++;
                    if (i >= format.Length) break;
                    c = format[i];
                    forceSingle = true;
                }
                int run = forceSingle ? 1 : CountRun(format, i, c);
                if (c == 'H')
                {
                    if (run >= 2) AppendPad(sb, hour, 2); else sb.Append(hour.ToString());
                    i += run;
                }
                else if (c == 'h')
                {
                    int h12 = hour % 12;
                    if (h12 == 0) h12 = 12;
                    if (run >= 2) AppendPad(sb, h12, 2); else sb.Append(h12.ToString());
                    i += run;
                }
                else if (c == 'm')
                {
                    if (run >= 2) AppendPad(sb, minute, 2); else sb.Append(minute.ToString());
                    i += run;
                }
                else if (c == 's')
                {
                    if (run >= 2) AppendPad(sb, second, 2); else sb.Append(second.ToString());
                    i += run;
                }
                else if (c == 'f' || c == 'F')
                {
                    AppendFraction(sb, fraction, run, c == 'F');
                    i += run;
                }
                else if (c == 't')
                {
                    bool pm = hour >= 12;
                    if (run >= 2) sb.Append(pm ? "PM" : "AM");
                    else sb.Append(pm ? 'P' : 'A');
                    i += run;
                }
                else
                {
                    sb.Append(c);
                    i += run;
                }
            }
            return sb.ToString();
        }

        private static void AppendFraction(StringBuilder sb, int fraction, int digits, bool trimTrailingZeros)
        {
            if (digits <= 0) return;
            if (digits > 7) digits = 7;
            int divisor = 1;
            for (int k = digits; k < 7; k++) divisor *= 10;
            int value = fraction / divisor;
            if (trimTrailingZeros)
            {
                int originalDigits = digits;
                while (digits > 0 && value % 10 == 0)
                {
                    value /= 10;
                    digits--;
                }
                if (digits == 0) return;
                if (digits < originalDigits) AppendPad(sb, value, digits); // leading zeros retained
                else AppendPad(sb, value, digits);
            }
            else
            {
                AppendPad(sb, value, digits);
            }
        }

        // ── Exact parsing ───────────────────────────────────────────────────────

        private static bool ReadNumber(string input, ref int pos, int end, int minDigits, int maxDigits, out int value)
        {
            value = 0;
            int start = pos;
            int count = 0;
            while (pos < end && count < maxDigits && IsDigit(input[pos]))
            {
                value = value * 10 + (input[pos] - '0');
                pos++;
                count++;
            }
            if (count < minDigits)
            {
                pos = start;
                return false;
            }
            return true;
        }

        private static bool MatchMonthName(string input, ref int pos, int end, DateTimeFormatInfo dfi, bool abbreviated, out int month)
        {
            month = 0;
            string[] names = abbreviated ? dfi.AbbreviatedMonthNames : dfi.MonthNames;
            for (int m = 1; m <= 12; m++)
            {
                string name = names[m - 1];
                if (name.Length == 0) continue;
                if (pos + name.Length <= end && EqualIgnoreCase(input.Substring(pos, name.Length), 0, name))
                {
                    pos += name.Length;
                    month = m;
                    return true;
                }
            }
            return false;
        }

        private static bool MatchDayName(string input, ref int pos, int end, DateTimeFormatInfo dfi, bool abbreviated)
        {
            string[] names = abbreviated ? dfi.AbbreviatedDayNames : dfi.DayNames;
            for (int d = 0; d < 7; d++)
            {
                string name = names[d];
                if (name.Length == 0) continue;
                if (pos + name.Length <= end && EqualIgnoreCase(input.Substring(pos, name.Length), 0, name))
                {
                    pos += name.Length;
                    return true;
                }
            }
            return false;
        }

        internal static bool TryParseDateFormat(string input, string format, DateTimeFormatInfo dfi, DateTimeStyles styles, bool exact, out DateOnly result)
        {
            result = default;
            if (input == null || format == null) return false;
            int pos = 0;
            int end = input.Length;
            if (exact)
            {
                if ((styles & (DateTimeStyles.AllowLeadingWhite | DateTimeStyles.AllowWhiteSpaces)) != 0)
                    while (pos < end && IsWhite(input[pos])) pos++;
            }
            int year = 1, month = 1, day = 1;
            int f = 0;
            while (f < format.Length)
            {
                char fc = format[f];
                if (fc == '\'' || fc == '"')
                {
                    char quote = fc;
                    f++;
                    while (f < format.Length && format[f] != quote)
                    {
                        if (pos >= end || input[pos] != format[f]) return false;
                        pos++;
                        f++;
                    }
                    if (f >= format.Length) return false;
                    f++;
                    continue;
                }
                if (fc == '\\')
                {
                    f++;
                    if (f >= format.Length) return false;
                    if (pos >= end || input[pos] != format[f]) return false;
                    pos++;
                    f++;
                    continue;
                }
                bool forceSingle = false;
                if (fc == '%')
                {
                    f++;
                    if (f >= format.Length) return false;
                    fc = format[f];
                    forceSingle = true;
                }
                else if (fc == 'y' || fc == 'M' || fc == 'd' || fc == 'g')
                {
                    // token below
                }
                int run = forceSingle ? 1 : (fc == 'y' || fc == 'M' || fc == 'd' || fc == 'g' ? CountRun(format, f, fc) : 1);
                if (fc == 'y')
                {
                    int minDigits = run == 2 ? 2 : (run >= 3 ? run : 1);
                    int maxDigits = run == 2 ? 2 : (run >= 3 ? run : 4);
                    if (!ReadNumber(input, ref pos, end, minDigits, maxDigits, out int y)) return false;
                    if (run == 2) year = y <= 29 ? 2000 + y : 1900 + y;
                    else year = y;
                    f += run;
                }
                else if (fc == 'M')
                {
                    if (run >= 3)
                    {
                        if (!MatchMonthName(input, ref pos, end, dfi, run == 3, out month)) return false;
                    }
                    else
                    {
                        int minDigits = run == 2 ? 2 : 1;
                        int maxDigits = run == 2 ? 2 : 2;
                        if (!ReadNumber(input, ref pos, end, minDigits, maxDigits, out month)) return false;
                    }
                    f += run;
                }
                else if (fc == 'd')
                {
                    if (run >= 3)
                    {
                        if (!MatchDayName(input, ref pos, end, dfi, run == 3)) return false;
                    }
                    else
                    {
                        int minDigits = run == 2 ? 2 : 1;
                        int maxDigits = run == 2 ? 2 : 2;
                        if (!ReadNumber(input, ref pos, end, minDigits, maxDigits, out day)) return false;
                    }
                    f += run;
                }
                else if (fc == 'g')
                {
                    string era = "A.D.";
                    if (run >= 2)
                    {
                        if (pos + era.Length > end || !EqualIgnoreCase(input.Substring(pos, era.Length), 0, era)) return false;
                        pos += era.Length;
                    }
                    else
                    {
                        if (pos >= end || (input[pos] != 'A' && input[pos] != 'a')) return false;
                        pos++;
                    }
                    f += run;
                }
                else if (fc == '/' || fc == ':')
                {
                    if (pos >= end || input[pos] != fc) return false;
                    pos++;
                    f++;
                }
                else if (IsWhite(fc))
                {
                    if (pos >= end || !IsWhite(input[pos])) return false;
                    pos++;
                    f++;
                }
                else
                {
                    if (pos >= end || input[pos] != fc) return false;
                    pos++;
                    f++;
                }
            }
            if (exact)
            {
                if ((styles & (DateTimeStyles.AllowTrailingWhite | DateTimeStyles.AllowWhiteSpaces)) != 0)
                    while (pos < end && IsWhite(input[pos])) pos++;
            }
            if (pos != end) return false;
            if (year < 1 || year > 9999 || month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth(year, month)) return false;
            result = new DateOnly(year, month, day);
            return true;
        }

        internal static bool TryParseTimeFormat(string input, string format, DateTimeFormatInfo dfi, DateTimeStyles styles, bool exact, out TimeOnly result)
        {
            result = default;
            if (input == null || format == null) return false;
            int pos = 0;
            int end = input.Length;
            if (exact)
            {
                if ((styles & (DateTimeStyles.AllowLeadingWhite | DateTimeStyles.AllowWhiteSpaces)) != 0)
                    while (pos < end && IsWhite(input[pos])) pos++;
            }
            int hour = 0, minute = 0, second = 0;
            bool hasHour = false;
            bool is12Hour = false;
            bool hasAmPm = false;
            bool pm = false;
            int fractionTicks = 0;
            int f = 0;
            while (f < format.Length)
            {
                char fc = format[f];
                if (fc == '\'' || fc == '"')
                {
                    char quote = fc;
                    f++;
                    while (f < format.Length && format[f] != quote)
                    {
                        if (pos >= end || input[pos] != format[f]) return false;
                        pos++;
                        f++;
                    }
                    if (f >= format.Length) return false;
                    f++;
                    continue;
                }
                if (fc == '\\')
                {
                    f++;
                    if (f >= format.Length) return false;
                    if (pos >= end || input[pos] != format[f]) return false;
                    pos++;
                    f++;
                    continue;
                }
                bool forceSingle = false;
                if (fc == '%')
                {
                    f++;
                    if (f >= format.Length) return false;
                    fc = format[f];
                    forceSingle = true;
                }
                int run = forceSingle ? 1 : (fc == 'H' || fc == 'h' || fc == 'm' || fc == 's' || fc == 'f' || fc == 'F' || fc == 't' ? CountRun(format, f, fc) : 1);
                if (fc == 'H')
                {
                    int minDigits = run >= 2 ? 2 : 1;
                    int maxDigits = run >= 2 ? 2 : 2;
                    if (!ReadNumber(input, ref pos, end, minDigits, maxDigits, out hour)) return false;
                    hasHour = true;
                    f += run;
                }
                else if (fc == 'h')
                {
                    int minDigits = run >= 2 ? 2 : 1;
                    int maxDigits = 2;
                    if (!ReadNumber(input, ref pos, end, minDigits, maxDigits, out hour)) return false;
                    hasHour = true;
                    is12Hour = true;
                    f += run;
                }
                else if (fc == 'm')
                {
                    int minDigits = run >= 2 ? 2 : 1;
                    if (!ReadNumber(input, ref pos, end, minDigits, 2, out minute)) return false;
                    f += run;
                }
                else if (fc == 's')
                {
                    int minDigits = run >= 2 ? 2 : 1;
                    if (!ReadNumber(input, ref pos, end, minDigits, 2, out second)) return false;
                    f += run;
                }
                else if (fc == 'f' || fc == 'F')
                {
                    if (run > 7) return false;
                    int value = 0;
                    int count = 0;
                    int minDigits = fc == 'f' ? run : 0;
                    while (pos < end && count < run && IsDigit(input[pos]))
                    {
                        value = value * 10 + (input[pos] - '0');
                        pos++;
                        count++;
                    }
                    if (count < minDigits) return false;
                    int multiplier = 1;
                    for (int k = count; k < 7; k++) multiplier *= 10;
                    fractionTicks = value * multiplier;
                    f += run;
                }
                else if (fc == 't')
                {
                    if (run >= 2)
                    {
                        if (pos + 2 > end) return false;
                        string ap = input.Substring(pos, 2);
                        if (EqualIgnoreCase(ap, 0, "AM")) pm = false;
                        else if (EqualIgnoreCase(ap, 0, "PM")) pm = true;
                        else return false;
                        pos += 2;
                    }
                    else
                    {
                        if (pos >= end) return false;
                        char ap = input[pos];
                        if (ap == 'A' || ap == 'a') pm = false;
                        else if (ap == 'P' || ap == 'p') pm = true;
                        else return false;
                        pos++;
                    }
                    hasAmPm = true;
                    f += run;
                }
                else if (fc == '/' || fc == ':')
                {
                    if (pos >= end || input[pos] != fc) return false;
                    pos++;
                    f++;
                }
                else if (IsWhite(fc))
                {
                    if (pos >= end || !IsWhite(input[pos])) return false;
                    pos++;
                    f++;
                }
                else
                {
                    if (pos >= end || input[pos] != fc) return false;
                    pos++;
                    f++;
                }
            }
            if (exact)
            {
                if ((styles & (DateTimeStyles.AllowTrailingWhite | DateTimeStyles.AllowWhiteSpaces)) != 0)
                    while (pos < end && IsWhite(input[pos])) pos++;
            }
            if (pos != end) return false;
            if (is12Hour)
            {
                if (hour < 1 || hour > 12) return false;
                if (hasAmPm) hour = (hour % 12) + (pm ? 12 : 0);
                else hour = hour % 12;
            }
            else
            {
                if (hour < 0 || hour > 23) return false;
                if (hasAmPm)
                {
                    if (hour < 1 || hour > 12) return false;
                    hour = (hour % 12) + (pm ? 12 : 0);
                }
            }
            if (!hasHour && hour != 0) return false;
            if (minute < 0 || minute > 59 || second < 0 || second > 59) return false;
            long ticks = (long)hour * TimeSpan.TicksPerHour + (long)minute * TimeSpan.TicksPerMinute + (long)second * TimeSpan.TicksPerSecond + fractionTicks;
            result = new TimeOnly(ticks);
            return true;
        }

        // ── Flexible parsing ────────────────────────────────────────────────────

        internal static bool TryParseDateFlexible(string input, IFormatProvider provider, DateTimeStyles styles, out DateOnly result)
        {
            result = default;
            if (input == null) return false;
            string s = TrimWhite(input);
            if (s.Length == 0) return false;
            DateTimeFormatInfo dfi = GetFormatInfo(provider);
            if (TryParseDateWithFormats(s, dfi, styles, out result)) return true;
            int sep = -1;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == 'T' || s[i] == 't' || IsWhite(s[i])) { sep = i; break; }
            }
            if (sep > 0)
            {
                string datePart = TrimWhite(s.Substring(0, sep));
                if (datePart.Length > 0 && TryParseDateWithFormats(datePart, dfi, styles, out result)) return true;
            }
            return false;
        }

        private static bool TryParseDateWithFormats(string s, DateTimeFormatInfo dfi, DateTimeStyles styles, out DateOnly result)
        {
            result = default;
            if (dfi.ShortDatePattern != null && TryParseDateFormat(s, dfi.ShortDatePattern, dfi, styles | DateTimeStyles.AllowWhiteSpaces, true, out result)) return true;
            if (dfi.LongDatePattern != null && TryParseDateFormat(s, dfi.LongDatePattern, dfi, styles | DateTimeStyles.AllowWhiteSpaces, true, out result)) return true;
            for (int i = 0; i < s_dateFlexibleFormats.Length; i++)
            {
                if (TryParseDateFormat(s, s_dateFlexibleFormats[i], dfi, styles | DateTimeStyles.AllowWhiteSpaces, true, out result)) return true;
            }
            return false;
        }

        internal static bool TryParseTimeFlexible(string input, IFormatProvider provider, DateTimeStyles styles, out TimeOnly result)
        {
            result = default;
            if (input == null) return false;
            string s = TrimWhite(input);
            if (s.Length == 0) return false;
            DateTimeFormatInfo dfi = GetFormatInfo(provider);
            if (dfi.ShortTimePattern != null && TryParseTimeFormat(s, dfi.ShortTimePattern, dfi, styles | DateTimeStyles.AllowWhiteSpaces, true, out result)) return true;
            if (dfi.LongTimePattern != null && TryParseTimeFormat(s, dfi.LongTimePattern, dfi, styles | DateTimeStyles.AllowWhiteSpaces, true, out result)) return true;
            for (int i = 0; i < s_timeFlexibleFormats.Length; i++)
            {
                if (TryParseTimeFormat(s, s_timeFlexibleFormats[i], dfi, styles | DateTimeStyles.AllowWhiteSpaces, true, out result)) return true;
            }
            int sep = s.IndexOf('T');
            if (sep > 0 && sep + 1 < s.Length)
            {
                string timePart = TrimWhite(s.Substring(sep + 1));
                if (timePart.Length > 0 && TryParseTimeFlexible(timePart, provider, styles, out result)) return true;
            }
            return false;
        }
    }
}
