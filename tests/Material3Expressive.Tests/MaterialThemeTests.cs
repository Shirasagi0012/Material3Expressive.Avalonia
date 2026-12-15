using System.Reflection;
using System.Xml.Linq;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Styles;
using Material3Expressive.Tokens;
using Xunit;

namespace Material3Expressive.Tests;

public class MaterialThemeTests
{
    [AvaloniaFact]
    public void PublicThemeUriResolvesTheSameCompiledStylesAsTheConstructor()
    {
        var direct = new MaterialTheme();
        var resource = Assert.IsType<MaterialTheme>(
            AvaloniaXamlLoader.Load(new Uri("avares://Material3Expressive/MaterialTheme.axaml")));
        Assert.NotSame(direct, resource);
        Assert.NotEmpty(resource);
        Assert.Equal(direct.Select(style => style.GetType()), resource.Select(style => style.GetType()));
        Assert.Single(resource.Resources.MergedDictionaries.OfType<MaterialResource>());
    }

    [Fact]
    public void ThemeIncludesEachComponentAndFoundationStyleOnce()
    {
        var assembly = typeof(MaterialThemeTests).Assembly;
        var styles = assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(a => a.Key == "ThemeStyles").Value!.Replace('\\', '/').Split(';');

        using var stream = assembly.GetManifestResourceStream("MaterialTheme.axaml");
        var root = XDocument.Load(stream!).Root!;
        var sources = root.Elements(root.Name.Namespace + "StyleInclude")
            .Select(include => (string)include.Attribute("Source")!);
        Assert.Equal(styles.Order(StringComparer.Ordinal), sources.Order(StringComparer.Ordinal));
    }

    [AvaloniaFact]
    public void DefaultThemeRegistersEachBuiltInSourceOnceAndLeavesCompactDensityOptIn()
    {
        var sources = new MaterialTheme().Resources.MergedDictionaries.OfType<MaterialResource>().Single().Children;
        var defaults = typeof(MaterialTheme).Assembly.GetExportedTypes()
            .Where(t => !t.IsAbstract && t.IsAssignableTo(typeof(ITokenSource)) && t != typeof(CompactDensityTokenSource));

        Assert.Equal(defaults.Select(t => t.FullName).Order(StringComparer.Ordinal),
            sources.Select(s => s.GetType().FullName).Order(StringComparer.Ordinal));
    }

    [AvaloniaFact]
    public void PublishedKeysHaveOneProviderInTheDefaultTheme()
    {
        var sources = new MaterialTheme().Resources.MergedDictionaries.OfType<MaterialResource>().Single().Children;
        var keys = TokenScan.KeysUnder(typeof(MaterialTokens));
        Assert.NotEmpty(keys);

        foreach (var theme in new[] { null, ThemeVariant.Default, ThemeVariant.Light, ThemeVariant.Dark })
        foreach (var key in keys)
        {
            var owners = sources.Where(s => s.TryGetToken(key, theme, out _)).Select(s => s.GetType().Name).ToArray();
            Assert.True(owners.Length == 1, $"{key.DebugName} ({theme?.Key ?? "unspecified"}): [{string.Join(", ", owners)}]");
        }
    }
}
