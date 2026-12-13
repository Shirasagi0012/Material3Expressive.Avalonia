using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

public sealed record NavigationSuiteConfig(string Kind, bool Rtl, bool FixedInputs = false);

[ParitySuite("navigation-suite")]
public sealed class NavigationSuiteCases
{
    public static IEnumerable<CaseData<NavigationSuiteConfig>> Configurations()
    {
        foreach (var kind in Enum.GetValues<NavigationSuiteType>().Where(k => k != NavigationSuiteType.None))
        {
            var config = new NavigationSuiteConfig(kind.ToString(),
                kind is NavigationSuiteType.ShortNavigationBarMedium or NavigationSuiteType.WideNavigationRailExpanded or NavigationSuiteType.NavigationDrawer);
            var name = kind.ToString().ToLowerInvariant();
            yield return new(name, "Present destinations, arrange and replace the navigation host", config);
            yield return new(name + ".fixed", "Matched stock container colors and custom overrides", config with { FixedInputs = true });
        }
    }

    [ParityScenario("container", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<NavigationSuiteConfig>();
        var initial = Enum.Parse<NavigationSuiteType>(c.Kind);
        await using var host = new AvaloniaHost(writer, 344, 239);
        CaseDefaults.SetThemeColors(host, false);
        if (c.FixedInputs) CaseDefaults.SetColorRoles(host, false, Sys.Color.Surface, Sys.Color.SurfaceContainer);
        var header = new Border { Width = 43, Height = 31, Background = Brushes.Red };
        var suite = new NavigationSuite { NavigationSuiteType = initial, PrimaryActionContent = header,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var icons = new List<Border>();
        for (var i = 0; i < 2; i++)
        {
            var icon = new Border { Width = 20, Height = 20, Background = Brushes.Blue };
            icons.Add(icon);
            suite.Items.Add(new NavigationSuiteItem { Icon = icon, IsSelected = i == 0,
                Label = new Border { Width = 32, Height = 12, Background = Brushes.Green } });
        }
        host.Mount(new Grid { Background = Brushes.White, FlowDirection = c.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, Children = { suite } });
        for (var i = 0; i < 7; i++)
        {
            if (i == 1) suite.VerticalArrangement = NavigationRailArrangement.Center;
            if (i == 2) suite.VerticalArrangement = NavigationRailArrangement.Bottom;
            if (i == 3) suite.NavigationSuiteType = NavigationSuiteType.None;
            if (i == 4) suite.NavigationSuiteType = initial;
            if (i == 5) suite.Colors = new NavigationSuiteColors(
                ShortNavigationBarContainerColor: Colors.Aquamarine, WideNavigationRailContainerColor: Colors.Beige,
                NavigationBarContainerColor: Colors.Pink, NavigationRailContainerColor: Colors.Plum,
                NavigationDrawerContainerColor: Colors.Cornsilk);
            if (i == 6) suite.Colors = null;
            host.Frame(i * 16000);
            var points = new List<ProbePoint> { new("state", "container", null, [Measurement.Text("kind", suite.EffectiveNavigationSuiteType.ToString())]) };
            void Box(string id, Control? ctrl)
            {
                if (ctrl?.IsAttachedToVisualTree() == true) points.Add(new(id, id, null, AvaloniaMeasurements.Geometry(ctrl, host.Window)
                    .Where(m => m.Name is "box" or "size").ToArray()));
            }
            Box("nav", suite.Child); Box("header", header); Box("first", icons[0]); Box("second", icons[1]);
            writer.Submit(host.Snapshot($"step-{i}", $"step-{i}", points.ToArray()));
        }
    }
}
