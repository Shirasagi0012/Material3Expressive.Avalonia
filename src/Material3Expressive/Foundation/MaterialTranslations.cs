using System.Globalization;
using System.Text.Json;

namespace Material3Expressive.Foundation;

internal sealed class MaterialTranslations(string resourceName)
{
    private readonly Dictionary<string, Dictionary<string, string>> Translations = Load(resourceName);
    private static Dictionary<string,Dictionary<string,string>> Load(string resourceName)
    {
        using var stream=typeof(MaterialTranslations).Assembly.GetManifestResourceStream(resourceName)!;
        return JsonSerializer.Deserialize<Dictionary<string,Dictionary<string,string>>>(stream)!;
    }
    internal string Get(string key,CultureInfo? culture=null,params object[] args)
    {
        culture ??= CultureInfo.CurrentUICulture;
        // Fixed Core localeTagChain uses language + region, then language, then English.
        // Scripts do not replace the region (zh-Hant-HK must still resolve zh-HK).
        var language=culture.TwoLetterISOLanguageName.ToLowerInvariant();
        language=language switch {"he"=>"iw","id"=>"in",_=>language};
        var region=!culture.IsNeutralCulture && culture.Name.Length>0
            ? new RegionInfo(culture.Name).TwoLetterISORegionName.ToLowerInvariant() : null;
        string? text=null;
        if(region is not null && Translations.TryGetValue($"{language}-{region}",out var regional))
            regional.TryGetValue(key,out text);
        if(text is null && Translations.TryGetValue(language,out var neutral))neutral.TryGetValue(key,out text);
        text ??= Translations["en"][key];
        return args.Length==0?text:string.Format(culture,text,args);
    }
}
