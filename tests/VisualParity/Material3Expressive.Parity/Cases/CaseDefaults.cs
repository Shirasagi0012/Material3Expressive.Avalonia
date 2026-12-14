using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Material3Expressive.Foundation.Tokens;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

public static class CaseDefaults
{
    public static Control Center(Control control)
    {
        control.HorizontalAlignment = HorizontalAlignment.Center;
        control.VerticalAlignment = VerticalAlignment.Center;
        return new Grid { Children = { control } };
    }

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

            void Set(MaterialTokenKey<Color> role, string lightRgb, string darkRgb)
            {
                light[role] = Color.Parse(lightRgb);
                dark[role] = Color.Parse(darkRgb);
            }

            Set(Sys.Color.Primary, "#6750A4", "#D0BCFF");
            Set(Sys.Color.OnPrimary, "#FFFFFF", "#381E72");
            Set(Sys.Color.PrimaryContainer, "#EADDFF", "#4F378B");
            Set(Sys.Color.OnPrimaryContainer, "#21005D", "#EADDFF");
            Set(Sys.Color.InversePrimary, "#D0BCFF", "#6750A4");

            Set(Sys.Color.Secondary, "#625B71", "#CCC2DC");
            Set(Sys.Color.OnSecondary, "#FFFFFF", "#332D41");
            Set(Sys.Color.SecondaryContainer, "#E8DEF8", "#4A4458");
            Set(Sys.Color.OnSecondaryContainer, "#1D192B", "#E8DEF8");

            Set(Sys.Color.Tertiary, "#7D5260", "#EFB8C8");
            Set(Sys.Color.OnTertiary, "#FFFFFF", "#492532");
            Set(Sys.Color.TertiaryContainer, "#FFD8E4", "#633B48");
            Set(Sys.Color.OnTertiaryContainer, "#31111D", "#FFD8E4");

            Set(Sys.Color.Background, "#FEF7FF", "#141218");
            Set(Sys.Color.OnBackground, "#1D1B20", "#E6E0E9");
            Set(Sys.Color.Surface, "#FEF7FF", "#141218");
            Set(Sys.Color.OnSurface, "#1D1B20", "#E6E0E9");
            Set(Sys.Color.SurfaceVariant, "#E7E0EC", "#49454F");
            Set(Sys.Color.OnSurfaceVariant, "#49454F", "#CAC4D0");
            this[Sys.Color.SurfaceTint] = new TokenRef(Sys.Color.Primary);
            Set(Sys.Color.InverseSurface, "#322F35", "#E6E0E9");
            Set(Sys.Color.InverseOnSurface, "#F5EFF7", "#322F35");

            Set(Sys.Color.Error, "#B3261E", "#F2B8B5");
            Set(Sys.Color.OnError, "#FFFFFF", "#601410");
            Set(Sys.Color.ErrorContainer, "#F9DEDC", "#8C1D18");
            Set(Sys.Color.OnErrorContainer, "#410E0B", "#F9DEDC");
            Set(Sys.Color.Outline, "#79747E", "#938F99");
            Set(Sys.Color.OutlineVariant, "#CAC4D0", "#49454F");
            this[Sys.Color.Scrim] = Color.Parse("#000000");

            Set(Sys.Color.SurfaceBright, "#FEF7FF", "#3B383E");
            Set(Sys.Color.SurfaceContainer, "#F3EDF7", "#211F26");
            Set(Sys.Color.SurfaceContainerHigh, "#ECE6F0", "#2B2930");
            Set(Sys.Color.SurfaceContainerHighest, "#E6E0E9", "#36343B");
            Set(Sys.Color.SurfaceContainerLow, "#F7F2FA", "#1D1B20");
            Set(Sys.Color.SurfaceContainerLowest, "#FFFFFF", "#0F0D13");
            Set(Sys.Color.SurfaceDim, "#DED8E1", "#141218");

            this[Sys.Color.PrimaryFixed] = Color.Parse("#EADDFF");
            this[Sys.Color.PrimaryFixedDim] = Color.Parse("#D0BCFF");
            this[Sys.Color.OnPrimaryFixed] = Color.Parse("#21005D");
            this[Sys.Color.OnPrimaryFixedVariant] = Color.Parse("#4F378B");
            this[Sys.Color.SecondaryFixed] = Color.Parse("#E8DEF8");
            this[Sys.Color.SecondaryFixedDim] = Color.Parse("#CCC2DC");
            this[Sys.Color.OnSecondaryFixed] = Color.Parse("#1D192B");
            this[Sys.Color.OnSecondaryFixedVariant] = Color.Parse("#4A4458");
            this[Sys.Color.TertiaryFixed] = Color.Parse("#FFD8E4");
            this[Sys.Color.TertiaryFixedDim] = Color.Parse("#EFB8C8");
            this[Sys.Color.OnTertiaryFixed] = Color.Parse("#31111D");
            this[Sys.Color.OnTertiaryFixedVariant] = Color.Parse("#633B48");
        }
    }
}
