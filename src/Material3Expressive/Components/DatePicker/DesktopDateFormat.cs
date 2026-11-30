using System.Collections.Frozen;
using System.Globalization;

namespace Material3Expressive.Components;

// Desktop Compose uses the JDK's localized MEDIUM display and FULL accessible date styles.
internal static class DesktopDateFormat
{
    private sealed record Style(string Pattern, char Zero, string[] Months, string[] Weekdays, string Era);
    private static readonly FrozenDictionary<string, Style> Medium = LoadStyles("MediumDates");
    private static readonly FrozenDictionary<string, Style> Full = LoadStyles("FullDates");

    internal static string Format(DateOnly date, CultureInfo culture, bool description)
    {
        var tag = culture.Name;
        var styles = description ? Full : Medium;
        Style? selected;
        while (!styles.TryGetValue(tag, out selected))
        {
            var separator = tag.LastIndexOf('-');
            tag = separator < 0 ? "und" : tag[..separator];
        }
        var digits = culture.Name.Contains("-u-", StringComparison.OrdinalIgnoreCase) &&
            culture.Name.Contains("-nu-", StringComparison.OrdinalIgnoreCase) ? culture.NumberFormat.NativeDigits : null;
        string Number(int value, string format)
        {
            var number = value.ToString(format, CultureInfo.InvariantCulture);
            if (digits is not null) return string.Concat(number.Select(ch => digits[ch - '0']));
            if (selected.Zero == '0') return number;
            return string.Create(number.Length, (number, selected.Zero), static (span, state) =>
            {
                for (var i = 0; i < span.Length; i++) span[i] = (char)(state.Zero + state.number[i] - '0');
            });
        }
        return string.Format(CultureInfo.InvariantCulture, selected.Pattern, Number(date.Year, "D"),
            Number(date.Month, "D"), Number(date.Month, "D2"), Number(date.Day, "D"), Number(date.Day, "D2"),
            selected.Months.Length == 0 ? "" : selected.Months[date.Month - 1],
            selected.Weekdays.Length == 0 ? "" : selected.Weekdays[(int)date.DayOfWeek], selected.Era);
    }

    private static FrozenDictionary<string, Style> LoadStyles(string resource)
    {
        using var stream = typeof(DesktopDateFormat).Assembly.GetManifestResourceStream(
            $"Material3Expressive.Components.DatePicker.{resource}.tsv")!;
        using var reader = new StreamReader(stream);
        var styles = new Dictionary<string, Style>(StringComparer.OrdinalIgnoreCase);
        while (reader.ReadLine() is { } row)
        {
            var fields = row.Split('\t');
            var style = new Style(fields[5], fields[1][0],
                fields[2].Split('|', StringSplitOptions.RemoveEmptyEntries),
                fields[3].Split('|', StringSplitOptions.RemoveEmptyEntries), fields[4]);
            foreach (var tag in fields[0].Split(' ')) styles.Add(tag, style);
        }
        return styles.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }
}
