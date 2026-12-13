using System.Collections.Frozen;
using System.Globalization;

namespace Material3Expressive.Components;

// PlatformDateFormat.desktop.kt has separate java.time display and SimpleDateFormat paths.
// The tables are generated together from the reference JDK by scripts/ExportDesktopDates.java.
internal static class DesktopDateFormat
{
    private sealed record Style(string Pattern, char Zero, string[] Months, string[] Weekdays, string[] Eras);
    internal sealed record Week(int First, string[] Narrow, string[] Full);
    private sealed record MonthStyle(string[] Names, string ShortPattern, string Calendar, Week Days);
    private static readonly FrozenDictionary<string, Style> Medium = LoadStyles("MediumDates");
    private static readonly FrozenDictionary<string, Style> Full = LoadStyles("FullDates");
    private static readonly Lazy<FrozenDictionary<string, Style>> Calendars = new(() => LoadStyles("CalendarDates"));
    private static readonly Lazy<FrozenDictionary<string, MonthStyle>> MonthStyles = new(() =>
        Rows("DesktopMonths").SelectMany(row =>
        {
            var days = new Week(int.Parse(row[4], CultureInfo.InvariantCulture), row[5].Split('|'), row[6].Split('|'));
            var style = new MonthStyle(row[1].Split('|'), row[2], row[3], days);
            return row[0].Split(' ').Select(tag => KeyValuePair.Create(tag, style));
        }).ToFrozenDictionary(StringComparer.OrdinalIgnoreCase));

    private readonly record struct Locale(string Tag, string? Calendar, bool ExplicitDigits, int? FirstDay = null)
    {
        internal static Locale From(CultureInfo culture)
        {
            var name = culture.Name;
            var start = name.IndexOf("-u-", StringComparison.OrdinalIgnoreCase);
            if (start < 0) return new(name, null, false);
            var tag = name[..start];
            var extensions = name[(start + 3)..].ToLowerInvariant().Split('-');
            string? calendar = null;
            int? firstDay = null;
            var explicitDigits = false;
            for (var i = 0; i < extensions.Length;)
            {
                var key = extensions[i++];
                var first = i;
                while (i < extensions.Length && extensions[i].Length > 2) i++;
                if (i == first) continue;
                if (key == "ca") calendar = string.Join('-', extensions, first, i - first);
                if (key == "nu") explicitDigits = true;
                if (key == "fw") firstDay = extensions[first] switch
                {
                    "sun" => 0, "mon" => 1, "tue" => 2, "wed" => 3, "thu" => 4, "fri" => 5, "sat" => 6, _ => null
                };
                if (key == "rg" && extensions[first] is { Length: 6 } region && region.EndsWith("zzzz", StringComparison.Ordinal))
                {
                    var parts = tag.Split('-');
                    var language = parts.Length > 1 && parts[1].Length == 4 ? parts[0] + "-" + parts[1] : parts[0];
                    tag = language + "-" + region[..2];
                }
            }
            return new(tag, calendar, explicitDigits, firstDay);
        }

        public T Find<T>(FrozenDictionary<string, T> data, string prefix = "")
        {
            var tag = Tag;
            while (true)
            {
                if (data.TryGetValue(prefix + tag, out var value)) return value;
                var separator = tag.LastIndexOf('-');
                if (separator < 0) return data[prefix + "und"];
                tag = tag[..separator];
            }
        }
    }

    internal static Week WeekFor(CultureInfo culture)
    {
        var locale = Locale.From(culture);
        var week = locale.Find(MonthStyles.Value).Days;
        // Preserve an application override made directly on a cloned CultureInfo.
        var first = culture.DateTimeFormat.FirstDayOfWeek;
        if (first != CultureInfo.GetCultureInfo(culture.Name).DateTimeFormat.FirstDayOfWeek)
            return week with { First = (int)first };
        return locale.FirstDay is { } explicitDay ? week with { First = explicitDay } : week;
    }

    internal static (string Pattern, DateTimeFormatInfo Format) NumericInput(CultureInfo culture)
    {
        var locale = Locale.From(culture);
        var style = locale.Find(MonthStyles.Value);
        // An eight-digit editor has no era field. Preserve the absolute year across Japanese
        // era boundaries, and use Thai Buddhist years for the JDK's Buddhist input calendar.
        var buddhist = (locale.Calendar ?? style.Calendar) == "buddhist";
        return (style.ShortPattern, buddhist ? CultureInfo.GetCultureInfo("th-TH").DateTimeFormat
            : DateTimeFormatInfo.InvariantInfo);
    }

    internal static string FormatMonth(DateOnly date, CultureInfo culture)
    {
        var locale = Locale.From(culture);
        var style = locale.Find(MonthStyles.Value);
        var year = (locale.Calendar ?? style.Calendar) switch
        {
            "japanese" when Japanese.TryResolve(date, out var eraYear, out _) =>
                eraYear == 1 && culture.TwoLetterISOLanguageName == "ja" ? "元" : eraYear.ToString(CultureInfo.InvariantCulture),
            "buddhist" => (date.Year + 543).ToString("D4", CultureInfo.InvariantCulture),
            _ => date.Year.ToString("D4", CultureInfo.InvariantCulture)
        };
        return style.Names[date.Month - 1] + " " + DateTimeStrings.LocalizeDigits(year, culture);
    }

    internal static string Format(DateOnly date, CultureInfo culture, bool description)
    {
        var locale = Locale.From(culture);
        var year = date.Year;
        var month = date.Month;
        var day = date.Day;
        var era = 0;
        var weekYear = year;
        var firstDay = date.DayNumber - date.DayOfYear + 1;
        var yearLength = DateTime.IsLeapYear(year) ? 366 : 365;
        switch (locale.Calendar)
        {
            case "japanese" when Japanese.TryResolve(date, out var eraYear, out var eraIndex):
                year = eraYear;
                era = eraIndex;
                break;
            case "buddhist":
                year = weekYear = year + 543;
                era = 1;
                break;
            case "roc":
                weekYear = year - 1911;
                era = weekYear > 0 ? 1 : 0;
                year = weekYear > 0 ? weekYear : 1 - weekYear;
                break;
            case "islamic-umalqura" when UmmAlQura.TryResolve(date, out var hijrah):
                (year, month, day, firstDay, yearLength) = hijrah;
                weekYear = year;
                break;
            default:
                // JDK localizedBy throws for unsupported chronologies and dates outside
                // their range. Keep the existing ISO fallback instead of losing the date.
                locale = locale with { Calendar = null };
                break;
        }
        var style = locale.Calendar is null ? locale.Find(description ? Full : Medium)
            : locale.Find(Calendars.Value, locale.Calendar + (description ? "-FULL-" : "-MEDIUM-"));

        // Only the Galician non-ISO FULL patterns contain Y (week year) instead of y.
        if (style.Pattern.Contains("{8}", StringComparison.Ordinal))
        {
            var spain = locale.Tag.EndsWith("-ES", StringComparison.OrdinalIgnoreCase);
            int WeekStart(int dayNumber)
            {
                // DayNumber zero was Monday. gl-ES uses Monday/four days, gl uses Sunday/one.
                var shift = spain ? 3 : 0;
                return dayNumber + shift - (dayNumber + shift + (spain ? 0 : 1)) % 7;
            }
            if (date.DayNumber < WeekStart(firstDay)) weekYear--;
            else if (date.DayNumber >= WeekStart(firstDay + yearLength)) weekYear++;
        }
        string Number(int value, string format = "D")
        {
            var number = value.ToString(format, CultureInfo.InvariantCulture);
            if (locale.ExplicitDigits) return DateTimeStrings.LocalizeDigits(number, culture);
            if (style.Zero == '0') return number;
            return string.Create(number.Length, (number, style.Zero), static (span, state) =>
            {
                for (var i = 0; i < span.Length; i++)
                    span[i] = char.IsAsciiDigit(state.number[i]) ? (char)(state.Zero + state.number[i] - '0') : state.number[i];
            });
        }
        return string.Format(CultureInfo.InvariantCulture, style.Pattern, Number(year),
            Number(month), Number(month, "D2"), Number(day), Number(day, "D2"),
            style.Months.Length == 0 ? "" : style.Months[month - 1],
            style.Weekdays.Length == 0 ? "" : style.Weekdays[(int)date.DayOfWeek],
            style.Eras.Length == 0 ? "" : style.Eras[era], Number(weekYear));
    }

    private static IEnumerable<string[]> Rows(string resource)
    {
        using var stream = typeof(DesktopDateFormat).Assembly.GetManifestResourceStream(
            $"Material3Expressive.Components.DatePicker.{resource}.tsv")!;
        using var reader = new StreamReader(stream);
        while (reader.ReadLine() is { } row) yield return row.Split('\t');
    }

    private static FrozenDictionary<string, Style> LoadStyles(string resource)
    {
        var styles = new Dictionary<string, Style>(StringComparer.OrdinalIgnoreCase);
        foreach (var fields in Rows(resource))
        {
            var prefix = fields.Length == 8 ? fields[1] + "-" + fields[2] + "-" : "";
            var style = new Style(fields[^1], fields[^5][0],
                fields[^4].Split('|', StringSplitOptions.RemoveEmptyEntries),
                fields[^3].Split('|', StringSplitOptions.RemoveEmptyEntries),
                fields[^2].Split('|', StringSplitOptions.RemoveEmptyEntries));
            foreach (var tag in fields[0].Split(' ')) styles.Add(prefix + tag, style);
        }
        return styles.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }

    private static class Japanese
    {
        private static readonly (DateOnly Start, int FirstYear)[] Eras = Rows("JapaneseEras")
            .Select(row => (DateOnly.ParseExact(row[0], "yyyy-MM-dd", CultureInfo.InvariantCulture),
                int.Parse(row[1], CultureInfo.InvariantCulture))).ToArray();

        internal static bool TryResolve(DateOnly date, out int year, out int era)
        {
            era = Array.FindLastIndex(Eras, item => item.Start <= date);
            year = era < 0 ? date.Year : date.Year - Eras[era].FirstYear + 1;
            return era >= 0;
        }
    }

    private static class UmmAlQura
    {
        // Rows contain the Unix day of each month start followed by the last month's length.
        private static readonly int[][] Years = Rows("UmmAlQura")
            .Select(row => row.Select(x => int.Parse(x, CultureInfo.InvariantCulture)).ToArray()).ToArray();
        private static readonly int[] Starts = Years.Select(y => y[1]).ToArray();
        private static readonly int Epoch = new DateOnly(1970, 1, 1).DayNumber;

        public static bool TryResolve(DateOnly date, out (int Year, int Month, int Day, int Start, int Length) result)
        {
            result = default;
            var offset = date.DayNumber - Epoch;
            var index = Array.BinarySearch(Starts, offset);
            if (index < 0) index = ~index - 1;
            if (index < 0) return false;
            var row = Years[index];
            var end = row[12] + row[13];
            if (offset >= end) return false;
            var month = 12;
            while (row[month] > offset) month--;
            result = (row[0], month, offset - row[month] + 1, Epoch + row[1], end - row[1]);
            return true;
        }
    }
}
