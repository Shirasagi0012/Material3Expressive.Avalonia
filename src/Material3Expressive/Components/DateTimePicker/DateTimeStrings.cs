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
}
