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

    internal string Get(string key, CultureInfo? culture = null, params object[] args)
    {
        culture ??= CultureInfo.CurrentUICulture;
        // Fixed Core localeTagChain uses language + region, then language, then English.
        // Scripts do not replace the region (zh-Hant-HK must still resolve zh-HK).
        var language = culture.TwoLetterISOLanguageName.ToLowerInvariant();
        language = language switch { "he" => "iw", "id" => "in", _ => language };
        var region = !culture.IsNeutralCulture && culture.Name.Length > 0
            ? new RegionInfo(culture.Name).TwoLetterISORegionName.ToLowerInvariant() : null;
        // localeTagChain chooses one complete translation, never a mixture of
        // per-key fallbacks. SyncDesktopStrings.ps1 checks the component's key set.
        if (region is null || !_translations.TryGetValue($"{language}-{region}", out var table))
            table = _translations.GetValueOrDefault(language) ?? _translations["en"];
        var text = table[key];
        return args.Length == 0 ? text : string.Format(culture, text, args);
    }
}
