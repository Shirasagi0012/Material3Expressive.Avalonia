using System.Globalization;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Material3Expressive.Foundation;

// Resolve the current UI culture when the theme resource or template is created.
// Only the embedded tables are shared across themes.
internal sealed class ThemeTextExtension(string table, string key) : MarkupExtension
{
    public override string ProvideValue(IServiceProvider serviceProvider) =>
        MaterialTranslations.ForComponent(table).Get(key);
}

// Existing Avalonia resource keys must remain replaceable at any scope.
internal sealed class ThemeTextResources : ResourceDictionary
{
    public string Table
    {
        init
        {
            foreach (var (key, text) in MaterialTranslations.ForComponent(value).Table(CultureInfo.CurrentUICulture))
                Add(key, text);
        }
    }
}
