using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Parity;

public sealed record NavigationSuitePageConfig(bool Rtl, bool Rail, bool Window = false);

[ParitySuite("navigation-suite-scaffold")]
public sealed class NavigationSuiteScaffoldCases
{
    public static IEnumerable<CaseData<NavigationSuitePageConfig>> Configurations()
    {
        yield return new("bar.ltr", "Bottom navigation and consumed body insets", new(false, false));
        yield return new("bar.rtl", "RTL short bar, hide and move action to rail", new(true, false));
        yield return new("rail.ltr", "Leading rail, hide and move action to bottom bar", new(false, true));
        yield return new("window.bar.ltr", "System bars across bottom and start consumption", new(false, false, true));
        yield return new("window.rail.rtl", "RTL start inset and bottom bar changes", new(true, true, true));
        yield return new("rail.rtl", "RTL leading rail and consumed body insets", new(true, true));
    }

    [ParityScenario("page", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<NavigationSuitePageConfig>();
        await using var host = new AvaloniaHost(writer, 337, 247);
        if (c.Window) MaterialWindowInsets.SetSystemBarsOverride(host.Window, new Thickness(13, 7, 5, 11));
        CaseDefaults.SetThemeColors(host, false);
        var marker = new Border { Background = Brushes.Green };
        var action = new Border { Width = 30, Height = 19, Background = Brushes.Red };
        var icon = new Border { Width = 20, Height = 20, Background = Brushes.Blue };
        var page = new NavigationSuiteScaffold {
            Background = Brushes.White, PrimaryActionContent = action,
            NavigationSuiteType = c.Rail ? NavigationSuiteType.NavigationRail : NavigationSuiteType.ShortNavigationBarCompact,
            FlowDirection = c.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            NavigationColors = new NavigationSuiteColors(ShortNavigationBarContainerColor: Colors.Beige,
                NavigationRailContainerColor: Colors.Plum, NavigationBarContainerColor: Colors.Pink),
            NavigationItems = { new NavigationSuiteItem { Icon = icon } },
            Content = new MaterialWindowInsetsPadding { Insets = new Thickness(10, 9, 15, 90), Child = marker }
        };
        host.Mount(page);
        ProbePoint Box(string id, Control control) => new(id, id, null, AvaloniaMeasurements.Geometry(control, host.Window)
            .Where(m => m.Name is "box" or "size").ToArray());
        for (long t = 0; t <= 1408000; t += 16000)
        {
            host.AdvanceTo(t);
            if (t == 16000) _ = page.State.HideAsync();
            if (t == 624000) page.NavigationSuiteType = c.Rail ? NavigationSuiteType.NavigationBar : NavigationSuiteType.NavigationRail;
            if (t == 640000) _ = page.State.ShowAsync();
            if (t == 1376000) page.NavigationSuiteType = NavigationSuiteType.None;
            host.Frame(t);
            if (t is 0 or 32000 or 128000 or 512000 or 624000 or 640000 or 800000 or 1024000 or 1344000 or 1408000)
            {
                var points = new List<ProbePoint> { Box("body", marker), new("state", "page", null,
                    [Measurement.Text("current", page.State.CurrentValue.ToString()), Measurement.Flag("animating", page.State.IsAnimating)]) };
                if (page.NavigationSuiteType != NavigationSuiteType.None) { points.Add(Box("action", action)); points.Add(Box("icon", icon)); }
                writer.Submit(host.Snapshot($"frame-{t}", $"frame-{t}", points.ToArray()));
            }
        }
    }
}
