using System.Collections.Concurrent;
using Avalonia.Markup.Xaml;

namespace Material3Expressive.Foundation;

// Resolve the current UI culture when the theme resource or template is created.
// Only the embedded tables are shared across themes.
internal sealed class ThemeTextExtension(string table, string key) : MarkupExtension
{
    private static readonly ConcurrentDictionary<string, MaterialTranslations> Tables = new();

    public override string ProvideValue(IServiceProvider serviceProvider) =>
        Tables.GetOrAdd(table, static name => new($"Material3Expressive.Components.{name}.json")).Get(key);
}
