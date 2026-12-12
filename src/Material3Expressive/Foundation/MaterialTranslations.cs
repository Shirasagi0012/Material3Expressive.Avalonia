using System.Globalization;
using System.Text.Json;

namespace Material3Expressive.Foundation;

internal sealed class MaterialTranslations
{
    private readonly Dictionary<string, Dictionary<string, string>> _translations;

    internal MaterialTranslations(string resourceName)
    {
        using var stream = typeof(MaterialTranslations).Assembly.GetManifestResourceStream(resourceName)!;
        _translations = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(stream)!;
    }

    // SearchBar and BottomSheet select a whole table by CultureInfo.Name and its parents.
    // In particular, the parents of zh-Hant-HK do not include zh-HK.
    internal string GetByCultureName(string key)
    {
        for (var culture = CultureInfo.CurrentUICulture; culture.Name.Length > 0; culture = culture.Parent)
            if (_translations.TryGetValue(culture.Name.ToLowerInvariant(), out var values))
                return values[key];

        return _translations["en"][key];
    }

    internal string Get(string key, CultureInfo? culture = null, params object[] args)
    {
        culture ??= CultureInfo.CurrentUICulture;
        // Fixed Core localeTagChain uses language + region, then language, then English.
        // Scripts do not replace the region (zh-Hant-HK must still resolve zh-HK).
        var language = culture.TwoLetterISOLanguageName.ToLowerInvariant();
        language = language switch { "he" => "iw", "id" => "in", _ => language };
        var region = !culture.IsNeutralCulture && culture.Name.Length > 0
            ? new RegionInfo(culture.Name).TwoLetterISORegionName.ToLowerInvariant() : null;
        string? text = null;
        if (region is not null && _translations.TryGetValue($"{language}-{region}", out var regional))
            regional.TryGetValue(key, out text);
        if (text is null && _translations.TryGetValue(language, out var neutral))
            neutral.TryGetValue(key, out text);
        text ??= _translations["en"][key];
        return args.Length == 0 ? text : string.Format(culture, text, args);
    }
}
