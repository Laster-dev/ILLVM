#nullable enable

using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace System.Globalization
{
    public partial class DateTimeFormatInfo
    {
        private static DateTimeFormatInfo? s_invariantInfo;
        private Calendar? _calendar;
        private CalendarWeekRule _calendarWeekRule = CalendarWeekRule.FirstDay;
        private bool _isReadOnly;
        private string _amDesignator = "AM";
        private string _pmDesignator = "PM";
        private string _dateSeparator = "/";
        private string _timeSeparator = ":";
        private string _fullDateTimePattern = "dddd, MMMM d, yyyy h:mm:ss tt";
        private string _monthDayPattern = "MMMM d";
        private string _yearMonthPattern = "MMMM yyyy";
        private string[] _abbreviatedMonthGenitiveNames = Array.Empty<string>();
        private string[] _monthGenitiveNames = Array.Empty<string>();

        public static DateTimeFormatInfo InvariantInfo =>
            s_invariantInfo ??= new DateTimeFormatInfo { _isReadOnly = true };

        public static DateTimeFormatInfo CurrentInfo =>
            CultureInfo.CurrentCulture?.DateTimeFormat ?? InvariantInfo;

        public bool IsReadOnly => _isReadOnly;

        public Calendar Calendar
        {
            get => _calendar ??= new GregorianCalendar();
            set
            {
                EnsureWritable();
                _calendar = value ?? throw new ArgumentNullException(nameof(value));
            }
        }

        public CalendarWeekRule CalendarWeekRule
        {
            get => _calendarWeekRule;
            set
            {
                EnsureWritable();
                _calendarWeekRule = value;
            }
        }

        public string AMDesignator
        {
            get => _amDesignator;
            set { EnsureWritable(); _amDesignator = value ?? throw new ArgumentNullException(nameof(value)); }
        }

        public string PMDesignator
        {
            get => _pmDesignator;
            set { EnsureWritable(); _pmDesignator = value ?? throw new ArgumentNullException(nameof(value)); }
        }

        public string DateSeparator
        {
            get => _dateSeparator;
            set { EnsureWritable(); _dateSeparator = value ?? throw new ArgumentNullException(nameof(value)); }
        }

        public string TimeSeparator
        {
            get => _timeSeparator;
            set { EnsureWritable(); _timeSeparator = value ?? throw new ArgumentNullException(nameof(value)); }
        }

        public string FullDateTimePattern
        {
            get => _fullDateTimePattern;
            set { EnsureWritable(); _fullDateTimePattern = value ?? throw new ArgumentNullException(nameof(value)); }
        }

        public string MonthDayPattern
        {
            get => _monthDayPattern;
            set { EnsureWritable(); _monthDayPattern = value ?? throw new ArgumentNullException(nameof(value)); }
        }

        public string NativeCalendarName => "Gregorian Calendar";

        public string RFC1123Pattern => "ddd, dd MMM yyyy HH':'mm':'ss 'GMT'";

        public string SortableDateTimePattern => "yyyy'-'MM'-'dd'T'HH':'mm':'ss";

        public string UniversalSortableDateTimePattern => "yyyy'-'MM'-'dd HH':'mm':'ss'Z'";

        public string YearMonthPattern
        {
            get => _yearMonthPattern;
            set { EnsureWritable(); _yearMonthPattern = value ?? throw new ArgumentNullException(nameof(value)); }
        }

        public string[] AbbreviatedMonthGenitiveNames
        {
            get => (string[])_abbreviatedMonthGenitiveNames.Clone();
            set { EnsureWritable(); _abbreviatedMonthGenitiveNames = (string[])(value ?? throw new ArgumentNullException(nameof(value))).Clone(); }
        }

        public string[] MonthGenitiveNames
        {
            get => (string[])_monthGenitiveNames.Clone();
            set { EnsureWritable(); _monthGenitiveNames = (string[])(value ?? throw new ArgumentNullException(nameof(value))).Clone(); }
        }

        public object Clone()
        {
            var copy = (DateTimeFormatInfo)MemberwiseClone();
            copy._isReadOnly = false;
            copy._calendar = (Calendar?)_calendar?.Clone();
            copy._abbreviatedMonthGenitiveNames = (string[])_abbreviatedMonthGenitiveNames.Clone();
            copy._monthGenitiveNames = (string[])_monthGenitiveNames.Clone();
            return copy;
        }

        public static DateTimeFormatInfo GetInstance(IFormatProvider? provider)
        {
            if (provider is DateTimeFormatInfo dtfi)
                return dtfi;
            if (provider is CultureInfo ci && ci.DateTimeFormat is not null)
                return ci.DateTimeFormat;
            return provider?.GetFormat(typeof(DateTimeFormatInfo)) as DateTimeFormatInfo ?? CurrentInfo;
        }

        public static DateTimeFormatInfo ReadOnly(DateTimeFormatInfo dtfi)
        {
            if (dtfi is null)
                throw new ArgumentNullException(nameof(dtfi));
            if (dtfi.IsReadOnly)
                return dtfi;
            var copy = (DateTimeFormatInfo)dtfi.Clone();
            copy._isReadOnly = true;
            return copy;
        }

        public int GetEra(string eraName)
        {
            if (eraName is null)
                throw new ArgumentNullException(nameof(eraName));
            if (eraName.Length == 0)
                return 0;
            if (string.Equals(eraName, "A.D.", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(eraName, "AD", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(eraName, "CE", StringComparison.OrdinalIgnoreCase))
                return 1;
            return 0;
        }

        public string GetAbbreviatedEraName(int era) => era == 1 ? "AD" : string.Empty;

        public string GetEraName(int era) => era == 1 ? "A.D." : string.Empty;

        public string GetShortestDayName(DayOfWeek dayOfWeek) => dayOfWeek switch
        {
            DayOfWeek.Sunday => "Su",
            DayOfWeek.Monday => "Mo",
            DayOfWeek.Tuesday => "Tu",
            DayOfWeek.Wednesday => "We",
            DayOfWeek.Thursday => "Th",
            DayOfWeek.Friday => "Fr",
            DayOfWeek.Saturday => "Sa",
            _ => throw new ArgumentOutOfRangeException(nameof(dayOfWeek)),
        };

        public string[] GetAllDateTimePatterns() => new[]
        {
            "yyyy-MM-dd",
            "MM/dd/yyyy",
            _fullDateTimePattern,
            _monthDayPattern,
            RFC1123Pattern,
            SortableDateTimePattern,
            UniversalSortableDateTimePattern,
            _yearMonthPattern,
        };

        public string[] GetAllDateTimePatterns(char format) => format switch
        {
            'd' => new[] { "MM/dd/yyyy", "yyyy-MM-dd" },
            'D' => new[] { "dddd, MMMM d, yyyy" },
            'f' => new[] { "dddd, MMMM d, yyyy h:mm tt" },
            'F' => new[] { _fullDateTimePattern },
            'g' => new[] { "MM/dd/yyyy h:mm tt" },
            'G' => new[] { "MM/dd/yyyy HH:mm:ss" },
            'm' or 'M' => new[] { _monthDayPattern },
            'r' or 'R' => new[] { RFC1123Pattern },
            's' => new[] { SortableDateTimePattern },
            't' => new[] { "h:mm tt" },
            'T' => new[] { "HH:mm:ss" },
            'u' => new[] { UniversalSortableDateTimePattern },
            'y' or 'Y' => new[] { _yearMonthPattern },
            _ => throw new ArgumentException($"Invalid format character '{format}'.", nameof(format)),
        };

        public void SetAllDateTimePatterns(string[] patterns, char format)
        {
            EnsureWritable();
            if (patterns is null)
                throw new ArgumentNullException(nameof(patterns));
            if (patterns.Length == 0)
                throw new ArgumentException("Patterns array must not be empty.", nameof(patterns));

            switch (format)
            {
                case 'F':
                    _fullDateTimePattern = patterns[0];
                    break;
                case 'm':
                case 'M':
                    _monthDayPattern = patterns[0];
                    break;
                case 'y':
                case 'Y':
                    _yearMonthPattern = patterns[0];
                    break;
                default:
                    throw new ArgumentException($"Unsupported format character '{format}'.", nameof(format));
            }
        }

        private void EnsureWritable()
        {
            if (_isReadOnly)
                throw new InvalidOperationException("Instance is read-only.");
        }
    }

    public partial class CultureInfo
    {
        private static CultureInfo? s_defaultThreadCurrentCulture;
        private static CultureInfo? s_defaultThreadCurrentUICulture;
        private static CultureInfo? s_installedUICulture;

        private int _lcid = 0x0409;
        private bool _useUserOverride = true;
        private NumberFormatInfo? _numberFormat;
        private Calendar? _calendar;

        public CultureInfo(int culture)
            : this(culture, useUserOverride: true)
        {
        }

        public CultureInfo(int culture, bool useUserOverride)
        {
            _lcid = culture == 0 ? 0x007F : culture;
            _useUserOverride = useUserOverride;
        }

        public static CultureInfo? DefaultThreadCurrentCulture
        {
            get => s_defaultThreadCurrentCulture;
            set => s_defaultThreadCurrentCulture = value;
        }

        public static CultureInfo? DefaultThreadCurrentUICulture
        {
            get => s_defaultThreadCurrentUICulture;
            set => s_defaultThreadCurrentUICulture = value;
        }

        public static CultureInfo InstalledUICulture =>
            s_installedUICulture ??= new CultureInfo("en-US");

        public virtual Calendar Calendar => _calendar ??= new GregorianCalendar();

        public virtual Calendar[] OptionalCalendars => new Calendar[] { new GregorianCalendar() };

        public virtual CultureTypes CultureTypes =>
            _lcid == 0x007F ? CultureTypes.SpecificCultures : CultureTypes.InstalledWin32Cultures;

        public virtual NumberFormatInfo NumberFormat
        {
            get => _numberFormat ??= new NumberFormatInfo();
            set => _numberFormat = value ?? throw new ArgumentNullException(nameof(value));
        }

        public virtual bool UseUserOverride => _useUserOverride;

        public virtual int KeyboardLayoutId => _lcid;

        public virtual int LCID => _lcid;

        public virtual string IetfLanguageTag => _lcid == 0x007F ? string.Empty : "en-US";

        public virtual string ThreeLetterISOLanguageName => _lcid == 0x007F ? "IVL" : "eng";

        public virtual string ThreeLetterWindowsLanguageName => _lcid == 0x007F ? "IVL" : "ENU";

        public CultureInfo GetConsoleFallbackUICulture() =>
            new CultureInfo("en-US");

        public override bool Equals(object? value)
        {
            if (ReferenceEquals(this, value))
                return true;
            if (value is not CultureInfo other)
                return false;
            return _lcid == other._lcid && _useUserOverride == other._useUserOverride;
        }

        public static CultureInfo GetCultureInfo(int culture) =>
            new CultureInfo(culture, useUserOverride: false);

        public static CultureInfo GetCultureInfo(string name, bool predefinedOnly)
        {
            if (name is null)
                throw new ArgumentNullException(nameof(name));
            return new CultureInfo(name);
        }

        public static CultureInfo GetCultureInfo(string name, string altName)
        {
            if (name is null)
                throw new ArgumentNullException(nameof(name));
            if (altName is null)
                throw new ArgumentNullException(nameof(altName));
            return new CultureInfo(name);
        }

        public static CultureInfo GetCultureInfoByIetfLanguageTag(string name)
        {
            if (name is null)
                throw new ArgumentNullException(nameof(name));
            return new CultureInfo(name);
        }

        public void ClearCachedData()
        {
            s_defaultThreadCurrentCulture = null;
            s_defaultThreadCurrentUICulture = null;
            s_installedUICulture = null;
        }
    }

    public partial class TextInfo
    {
        public virtual int ANSICodePage => 1252;

        public virtual int EBCDICCodePage => 37;

        public virtual int LCID => 0x007F;

        public virtual int MacCodePage => 10000;

        public virtual int OEMCodePage => 437;

        public Rune ToLower(Rune value) => Rune.ToLowerInvariant(value);

        public Rune ToUpper(Rune value) => Rune.ToUpperInvariant(value);

        public override bool Equals(object? obj)
        {
            if (ReferenceEquals(this, obj))
                return true;
            return obj is TextInfo other &&
                   ANSICodePage == other.ANSICodePage &&
                   LCID == other.LCID;
        }
    }
}

namespace System
{
    public partial class TimeZoneInfo
    {
        public sealed class AdjustmentRule
        {
            public DateTime DateStart { get; }
            public DateTime DateEnd { get; }
            public TimeSpan DaylightDelta { get; }
            public bool NoDaylightTransitions { get; }

            internal AdjustmentRule(DateTime dateStart, DateTime dateEnd, TimeSpan daylightDelta, bool noDaylightTransitions)
            {
                DateStart = dateStart;
                DateEnd = dateEnd;
                DaylightDelta = daylightDelta;
                NoDaylightTransitions = noDaylightTransitions;
            }
        }

        private static readonly object s_cacheLock = new();
        private static Dictionary<string, TimeZoneInfo>? s_customTimeZones;
        private AdjustmentRule[]? _adjustmentRules;
        private bool _disableDaylightSavingTime;
        private string? _standardDisplayName;
        private string? _daylightDisplayName;

        public bool HasIanaId => Id.Contains('/');

        public AdjustmentRule[] GetAdjustmentRules() =>
            _adjustmentRules is null ? Array.Empty<AdjustmentRule>() : (AdjustmentRule[])_adjustmentRules.Clone();

        public bool HasSameRules(TimeZoneInfo other)
        {
            if (other is null)
                throw new ArgumentNullException(nameof(other));
            if (BaseUtcOffset != other.BaseUtcOffset || SupportsDaylightSavingTime != other.SupportsDaylightSavingTime)
                return false;

            var a = _adjustmentRules ?? Array.Empty<AdjustmentRule>();
            var b = other._adjustmentRules ?? Array.Empty<AdjustmentRule>();
            if (a.Length != b.Length)
                return false;

            for (int i = 0; i < a.Length; i++)
            {
                if (a[i].DateStart != b[i].DateStart ||
                    a[i].DateEnd != b[i].DateEnd ||
                    a[i].DaylightDelta != b[i].DaylightDelta ||
                    a[i].NoDaylightTransitions != b[i].NoDaylightTransitions)
                    return false;
            }
            return true;
        }

        public static ReadOnlyCollection<TimeZoneInfo> GetSystemTimeZones(bool skipSystemFiles)
        {
            lock (s_cacheLock)
            {
                EnsureSystemTimeZonesLoaded(skipSystemFiles);
                return new ReadOnlyCollection<TimeZoneInfo>(new List<TimeZoneInfo>(s_customTimeZones!.Values));
            }
        }

        public static DateTime ConvertTime(DateTime dateTime, TimeZoneInfo destinationTimeZone)
        {
            if (destinationTimeZone is null)
                throw new ArgumentNullException(nameof(destinationTimeZone));

            DateTime utc = dateTime.Kind switch
            {
                DateTimeKind.Utc => dateTime,
                DateTimeKind.Local => dateTime.ToUniversalTime(),
                _ => DateTime.SpecifyKind(dateTime - Local.BaseUtcOffset, DateTimeKind.Utc),
            };

            if (destinationTimeZone.Id == Utc.Id)
                return utc;

            TimeSpan offset = destinationTimeZone.GetUtcOffset(utc);
            DateTime converted = utc + offset;
            DateTimeKind kind = destinationTimeZone.Id == Local.Id ? DateTimeKind.Local : DateTimeKind.Unspecified;
            return DateTime.SpecifyKind(converted, kind);
        }

        public static DateTime ConvertTimeBySystemTimeZoneId(DateTime dateTime, string destinationTimeZoneId)
        {
            if (destinationTimeZoneId is null)
                throw new ArgumentNullException(nameof(destinationTimeZoneId));
            TimeZoneInfo dest = FindSystemTimeZoneById(destinationTimeZoneId);
            return ConvertTime(dateTime, dest);
        }

        public static DateTime ConvertTimeBySystemTimeZoneId(DateTime dateTime, string sourceTimeZoneId, string destinationTimeZoneId)
        {
            if (sourceTimeZoneId is null)
                throw new ArgumentNullException(nameof(sourceTimeZoneId));
            if (destinationTimeZoneId is null)
                throw new ArgumentNullException(nameof(destinationTimeZoneId));
            if (dateTime.Kind == DateTimeKind.Local && string.Compare(sourceTimeZoneId, Local.Id, StringComparison.OrdinalIgnoreCase) != 0)
                throw new ArgumentException("Source time zone does not match local DateTime kind.", nameof(sourceTimeZoneId));
            if (dateTime.Kind == DateTimeKind.Utc && string.Compare(sourceTimeZoneId, Utc.Id, StringComparison.OrdinalIgnoreCase) != 0)
                throw new ArgumentException("Source time zone does not match UTC DateTime kind.", nameof(sourceTimeZoneId));

            TimeZoneInfo source = FindSystemTimeZoneById(sourceTimeZoneId);
            TimeZoneInfo dest = FindSystemTimeZoneById(destinationTimeZoneId);
            DateTime utc = DateTime.SpecifyKind(dateTime - source.GetUtcOffset(dateTime), DateTimeKind.Utc);
            return ConvertTime(utc, dest);
        }

        public static DateTimeOffset ConvertTimeBySystemTimeZoneId(DateTimeOffset dateTimeOffset, string destinationTimeZoneId)
        {
            if (destinationTimeZoneId is null)
                throw new ArgumentNullException(nameof(destinationTimeZoneId));
            TimeZoneInfo dest = FindSystemTimeZoneById(destinationTimeZoneId);
            DateTime utc = dateTimeOffset.UtcDateTime;
            TimeSpan offset = dest.GetUtcOffset(utc);
            return new DateTimeOffset(utc + offset, offset);
        }

        public static TimeZoneInfo CreateCustomTimeZone(
            string id,
            TimeSpan baseUtcOffset,
            string? displayName,
            string? standardDisplayName,
            string? daylightDisplayName,
            AdjustmentRule[]? adjustmentRules) =>
            CreateCustomTimeZone(id, baseUtcOffset, displayName, standardDisplayName, daylightDisplayName, adjustmentRules, disableDaylightSavingTime: false);

        public static TimeZoneInfo CreateCustomTimeZone(
            string id,
            TimeSpan baseUtcOffset,
            string? displayName,
            string? standardDisplayName,
            string? daylightDisplayName,
            AdjustmentRule[]? adjustmentRules,
            bool disableDaylightSavingTime)
        {
            if (id is null)
                throw new ArgumentNullException(nameof(id));
            if (id.Length == 0)
                throw new ArgumentException("Time zone id cannot be empty.", nameof(id));
            if (baseUtcOffset.Ticks % TimeSpan.TicksPerMinute != 0)
                throw new ArgumentException("Base UTC offset must be a whole number of minutes.", nameof(baseUtcOffset));
            if (baseUtcOffset < TimeSpan.FromHours(-14) || baseUtcOffset > TimeSpan.FromHours(14))
                throw new ArgumentOutOfRangeException(nameof(baseUtcOffset));

            var tz = new TimeZoneInfo(id, baseUtcOffset, displayName ?? id, standardDisplayName ?? displayName ?? id)
            {
                _standardDisplayName = standardDisplayName ?? displayName ?? id,
                _daylightDisplayName = disableDaylightSavingTime ? null : (daylightDisplayName ?? standardDisplayName ?? id),
                _adjustmentRules = disableDaylightSavingTime || adjustmentRules is null ? null : (AdjustmentRule[])adjustmentRules.Clone(),
                _disableDaylightSavingTime = disableDaylightSavingTime,
            };
            return tz;
        }

        public static TimeZoneInfo FromSerializedString(string source)
        {
            if (source is null)
                throw new ArgumentNullException(nameof(source));
            string[] parts = source.Split(';');
            if (parts.Length < 3)
                throw new ArgumentException("Invalid serialized TimeZoneInfo string.", nameof(source));

            string id = parts[0];
            if (!double.TryParse(parts[1], out double offsetMinutes))
                throw new ArgumentException("Invalid UTC offset in serialized TimeZoneInfo string.", nameof(source));

            TimeSpan offset = TimeSpan.FromMinutes(offsetMinutes);
            string displayName = parts[2];
            string standardName = parts.Length > 3 ? parts[3] : displayName;
            string? daylightName = parts.Length > 4 && parts[4].Length > 0 ? parts[4] : null;
            bool disableDst = parts.Length > 5 && parts[5] == "1";

            return CreateCustomTimeZone(id, offset, displayName, standardName, daylightName, adjustmentRules: null, disableDaylightSavingTime: disableDst);
        }

        public string ToSerializedString()
        {
            double offsetMinutes = BaseUtcOffset.TotalMinutes;
            string std = _standardDisplayName ?? StandardName;
            string dst = _daylightDisplayName ?? string.Empty;
            string dstFlag = _disableDaylightSavingTime ? "1" : "0";
            return $"{Id};{offsetMinutes};{DisplayName};{std};{dst};{dstFlag}";
        }

        public static bool TryConvertIanaIdToWindowsId(string ianaId, [NotNullWhen(true)] out string? windowsId)
        {
            windowsId = null;
            if (string.IsNullOrEmpty(ianaId))
                return false;

            windowsId = ianaId switch
            {
                "Etc/UTC" or "Etc/GMT" or "UTC" => "UTC",
                "America/New_York" => "Eastern Standard Time",
                "America/Chicago" => "Central Standard Time",
                "America/Denver" => "Mountain Standard Time",
                "America/Los_Angeles" => "Pacific Standard Time",
                "Europe/London" => "GMT Standard Time",
                "Europe/Berlin" or "Europe/Paris" => "W. Europe Standard Time",
                "Asia/Tokyo" => "Tokyo Standard Time",
                "Asia/Seoul" => "Korea Standard Time",
                "Asia/Shanghai" => "China Standard Time",
                "Australia/Sydney" => "AUS Eastern Standard Time",
                _ => null,
            };
            return windowsId is not null;
        }

        public static bool TryConvertWindowsIdToIanaId(string windowsId, [NotNullWhen(true)] out string? ianaId) =>
            TryConvertWindowsIdToIanaId(windowsId, region: null, out ianaId);

        public static bool TryConvertWindowsIdToIanaId(string windowsId, string? region, [NotNullWhen(true)] out string? ianaId)
        {
            ianaId = null;
            if (string.IsNullOrEmpty(windowsId))
                return false;

            ianaId = windowsId switch
            {
                "UTC" => "Etc/UTC",
                "Eastern Standard Time" => "America/New_York",
                "Central Standard Time" => "America/Chicago",
                "Mountain Standard Time" => "America/Denver",
                "Pacific Standard Time" => "America/Los_Angeles",
                "GMT Standard Time" => "Europe/London",
                "W. Europe Standard Time" => "Europe/Berlin",
                "Tokyo Standard Time" => "Asia/Tokyo",
                "Korea Standard Time" => "Asia/Seoul",
                "China Standard Time" => "Asia/Shanghai",
                "AUS Eastern Standard Time" => "Australia/Sydney",
                _ => null,
            };
            return ianaId is not null;
        }

        public static bool TryFindSystemTimeZoneById(string id, [NotNullWhen(true)] out TimeZoneInfo? timeZoneInfo)
        {
            timeZoneInfo = null;
            if (string.IsNullOrEmpty(id))
                return false;

            lock (s_cacheLock)
            {
                EnsureSystemTimeZonesLoaded(skipSystemFiles: false);
                if (s_customTimeZones!.TryGetValue(id, out var found))
                {
                    timeZoneInfo = found;
                    return true;
                }
            }

            if (string.Equals(id, Utc.Id, StringComparison.OrdinalIgnoreCase))
            {
                timeZoneInfo = Utc;
                return true;
            }
            if (string.Equals(id, Local.Id, StringComparison.OrdinalIgnoreCase))
            {
                timeZoneInfo = Local;
                return true;
            }
            return false;
        }

        public static void ClearCachedData()
        {
            lock (s_cacheLock)
            {
                s_customTimeZones = null;
            }
        }

        private static void EnsureSystemTimeZonesLoaded(bool skipSystemFiles)
        {
            if (s_customTimeZones is not null)
                return;

            var dict = new Dictionary<string, TimeZoneInfo>(StringComparer.OrdinalIgnoreCase)
            {
                [Utc.Id] = Utc,
                [Local.Id] = Local,
            };

            if (!skipSystemFiles)
            {
                string[] builtinIds =
                {
                    "Etc/UTC",
                    "America/New_York",
                    "America/Chicago",
                    "America/Denver",
                    "America/Los_Angeles",
                    "Europe/London",
                    "Europe/Berlin",
                    "Asia/Tokyo",
                    "Asia/Seoul",
                    "Asia/Shanghai",
                    "Australia/Sydney",
                };

                foreach (string tzId in builtinIds)
                {
                    if (!dict.ContainsKey(tzId) && TryConvertIanaIdToWindowsId(tzId, out string? winId))
                    {
                        TimeSpan offset = winId switch
                        {
                            "UTC" => TimeSpan.Zero,
                            "Eastern Standard Time" => TimeSpan.FromHours(-5),
                            "Central Standard Time" => TimeSpan.FromHours(-6),
                            "Mountain Standard Time" => TimeSpan.FromHours(-7),
                            "Pacific Standard Time" => TimeSpan.FromHours(-8),
                            "GMT Standard Time" => TimeSpan.Zero,
                            "W. Europe Standard Time" => TimeSpan.FromHours(1),
                            "Tokyo Standard Time" => TimeSpan.FromHours(9),
                            "Korea Standard Time" => TimeSpan.FromHours(9),
                            "China Standard Time" => TimeSpan.FromHours(8),
                            "AUS Eastern Standard Time" => TimeSpan.FromHours(10),
                            _ => TimeSpan.Zero,
                        };
                        dict[tzId] = CreateCustomTimeZone(tzId, offset, tzId, tzId, daylightDisplayName: null, adjustmentRules: null, disableDaylightSavingTime: true);
                    }
                }
            }

            s_customTimeZones = dict;
        }
    }
}
