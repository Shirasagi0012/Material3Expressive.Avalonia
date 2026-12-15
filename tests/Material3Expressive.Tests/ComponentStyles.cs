using Avalonia.Markup.Xaml;
using Material3Expressive.Styles;
using Xunit;

namespace Material3Expressive.Tests;

// Use only for tests that deliberately load a partial theme. Avalonia 12.1.5
// resolves avares by prefix among *loaded* assemblies. A first native-control
// test could otherwise bind Material3Expressive to Material3Expressive.Tests.
internal static class ComponentStyles
{
    public static Avalonia.Styling.Styles Load(string path)
    {
        var assembly = typeof(MaterialTheme).Assembly.GetName().Name;
        return Assert.IsType<Avalonia.Styling.Styles>(
            AvaloniaXamlLoader.Load(new Uri($"avares://{assembly}/{path}")));
    }
}
