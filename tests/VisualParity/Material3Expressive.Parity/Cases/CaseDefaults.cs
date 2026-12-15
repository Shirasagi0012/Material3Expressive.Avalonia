using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Material3Expressive.Baseline;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Tokens;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

public static partial class CaseDefaults
{
    // The reference uses a full-size Box(contentAlignment = Alignment.Center).
    // Its half-pixel tie is physical, even when the child changes direction.
    public static Control Center(Control control) => new MaterialCenter { Child = control };

    internal static void SetStandardMotion(AvaloniaHost host) =>
        host.Window.Resources.MergedDictionaries.Add(new MaterialResource { Children = { MotionTokenSource.Standard } });

    // Opt in only to the roles that the fixture wants to pin. Other roles
    // still come from the application's native palette, including overrides.
    internal static void SetColorRoles(AvaloniaHost host, bool dark, params ReadOnlySpan<MaterialTokenKey<Color>> roles)
    {
        foreach (var role in roles)
        {
            var pair = StockColors[role];
            host.Window.Resources[role] = dark ? pair.Dark : pair.Light;
        }
    }

    internal static void SetPrimaryContainerColors(AvaloniaHost host, bool dark) =>
        SetColorRoles(host, dark, Sys.Color.PrimaryContainer, Sys.Color.OnPrimaryContainer);

    public static void SetThemeColors(AvaloniaHost host, bool dark)
    {
        // Keep case-specific window and control resources ahead of the shared inputs.
        var dictionaries = host.Window.Resources.MergedDictionaries;
        if (!dictionaries.OfType<ComposeColors>().Any())
            dictionaries.Insert(0, new ComposeColors());
        host.Window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
    }

    // ColorScheme.kt lightColorScheme/darkColorScheme parameters in declaration order.
    private sealed class ComposeColors : ResourceDictionary
    {
        public ComposeColors()
        {
            var light = new ResourceDictionary();
            var dark = new ResourceDictionary();
            ThemeDictionaries[ThemeVariant.Light] = light;
            ThemeDictionaries[ThemeVariant.Dark] = dark;

            foreach (var (role, pair) in StockColors)
            {
                if (ReferenceEquals(role, Sys.Color.SurfaceTint))
                    this[role] = new TokenRef(Sys.Color.Primary);
                else if (pair.Light == pair.Dark)
                    this[role] = pair.Light;
                else
                {
                    light[role] = pair.Light;
                    dark[role] = pair.Dark;
                }
            }
        }
    }
}
