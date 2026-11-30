// Date/time subset of Compose Multiplatform Core material3/l10n/*.kt,
// a9e47e8aa04c95cfe572ab4297c770f3cbfb234e. Copyright The Android Open Source Project.
// Licensed under Apache-2.0 (LICENSE.txt). JSON preserves upstream translations;
// positional printf placeholders are converted to .NET composite-format placeholders.
using System.Globalization;
using Material3Expressive.Foundation;

namespace Material3Expressive.Components;

internal static class DateTimeStrings
{
    private static readonly MaterialTranslations Translations = new("Material3Expressive.Components.DateTimePicker.DateTimeStrings.json");
    internal static string Get(string key, CultureInfo? culture = null, params object[] args) => Translations.Get(key, culture, args);

    internal static string FormatNumber(int value, int minimumDigits)
    {
        var culture = CultureInfo.CurrentCulture;
        return LocalizeDigits(value.ToString($"D{minimumDigits}", culture), culture);
    }

    // Desktop Core substitutes the integer's toString() in translated descriptions.
    internal static string DescribeTimeNumber(int value, bool hour, bool clock24) => Get(
        hour ? clock24 ? "TimePicker24HourSuffix" : "TimePickerHourSuffix" : "TimePickerMinuteSuffix",
        null, value.ToString(CultureInfo.InvariantCulture));

    // .NET numeric formatters emit ASCII digits, including for cultures with native digits.
    internal static string LocalizeDigits(string text, CultureInfo culture)
    {
        var digits = culture.NumberFormat.NativeDigits;
        // JVM DecimalFormat uses a single UTF-16 decimal zero. Other numbering systems fall back to ASCII.
        if (digits[0].Length != 1 || !char.IsDigit(digits[0][0])) return text;
        return string.Concat(text.Select(c => char.IsAsciiDigit(c) ? digits[c - '0'] : c.ToString()));
    }

    internal static string NormalizeDigits(string text) => string.Create(text.Length, text, static (span, source) =>
    {
        for (int i = 0; i < span.Length; i++)
        {
            var digit = CharUnicodeInfo.GetDecimalDigitValue(source[i]);
            span[i] = digit < 0 ? source[i] : (char)('0' + digit);
        }
    });
}
