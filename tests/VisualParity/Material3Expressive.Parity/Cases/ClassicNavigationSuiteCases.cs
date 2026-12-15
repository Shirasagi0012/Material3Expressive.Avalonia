using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Parity;

[ParitySuite("classic-navigation-suite")]
public sealed class ClassicNavigationSuiteCases
{
    public static IEnumerable<CaseData<NavigationSuiteConfig>> Configurations()
    {
        foreach (var kind in Enum.GetValues<NavigationSuiteType>().Where(kind => kind != NavigationSuiteType.None))
        {
            var name = kind.ToString().ToLowerInvariant();
            var config = new NavigationSuiteConfig(kind.ToString(), kind is NavigationSuiteType.NavigationRail
                or NavigationSuiteType.ShortNavigationBarMedium or NavigationSuiteType.WideNavigationRailExpanded);
            yield return new(name, "Classic destinations, selection and layout replacement", config);
            if (kind is NavigationSuiteType.NavigationBar or NavigationSuiteType.NavigationRail)
                yield return new(name + ".fixed", "Custom containers inherit the caller's content color", config with { FixedInputs = true });
        }
    }

    [ParityScenario("page", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<NavigationSuiteConfig>();
        await using var host = new AvaloniaHost(writer, 371, 245);
        CaseDefaults.SetThemeColors(host, false);
        var icon = new Border { Width = 24, Height = 24, Background = Brushes.Blue };
        var label = new Border { Width = 32, Height = 16, Background = Brushes.Green };
        var marker = new Border { Background = Brushes.Teal };
        var palette = new NavigationItemColors(Colors.Blue, Colors.Green, Colors.Green, Colors.Yellow,
            Colors.Blue, Colors.Green, Colors.Blue, Colors.Green);
        var destination = new NavigationSuiteItem { Icon = icon, Label = label, AlwaysShowLabel = false,
            ClassicColors = new(palette, palette, new(SelectedContainerColor: Colors.Yellow, SelectedIconColor: Colors.Blue,
                UnselectedIconColor: Colors.Blue, SelectedTextColor: Colors.Green, UnselectedTextColor: Colors.Green)), Badge = new Border { Width = 8, Height = 8, Background = Brushes.Red } };
        var clicks = 0;
        destination.Click += (_, _) => { clicks++; destination.IsSelected = !destination.IsSelected; };
        var page = new NavigationSuiteScaffold {
            Variant = NavigationSuiteVariant.Classic, NavigationSuiteType = Enum.Parse<NavigationSuiteType>(config.Kind),
            NavigationColors = new(Colors.Beige, null, Colors.Beige, null, Colors.Beige, null, Colors.Beige, null, Colors.Beige),
            Background = Brushes.White, FlowDirection = config.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            NavigationItems = { destination, new NavigationSuiteItem { Icon = new Border { Width = 16, Height = 16, Background = Brushes.Red } } },
            Content = new MaterialWindowInsetsPadding { Insets = new Thickness(4, 8, 10, 90), Child = marker }
        };
        if (config.FixedInputs)
        {
            var parent = new Border { Child = page };
            TextElement.SetForeground(parent, Brushes.Teal);
            host.Mount(parent);
        }
        else host.Mount(page);
        for (long t = 0; t <= 880000; t += 16000)
        {
            host.AdvanceTo(t);
            if (t is 16000 or 448000)
            {
                var point = icon.TranslatePoint(new Point(12, 12), host.Window)!.Value;
                host.Input("move", point);
                host.Input("down", point);
                host.Input("up", point);
            }
            if (t == 416000) destination.ItemEnabled = false;
            if (t == 544000) page.NavigationSuiteType = NavigationSuiteType.NavigationBar;
            if (t == 688000) page.NavigationSuiteType = NavigationSuiteType.None;
            if (t == 752000) page.NavigationSuiteType = NavigationSuiteType.NavigationRail;
            host.Frame(t);
            if (t is 0 or 16000 or 80000 or 256000 or 416000 or 448000 or 544000 or 688000 or 752000 or 880000)
            {
                var points = new List<ProbePoint> { new("state", "destination", null,
                    [Measurement.Numeric("clicks", clicks, "count"), Measurement.Flag("selected", destination.IsSelected)]) };
                foreach (var (id, control) in new[] { ("body", marker), ("icon", icon) })
                    if (control.IsAttachedToVisualTree()) points.Add(new(id, id, null, AvaloniaMeasurements.Geometry(control, host.Window)
                        .Where(m => m.Name is "box" or "size").ToArray()));
                writer.Submit(host.Snapshot($"frame-{t}", $"frame-{t}", points.ToArray()));
            }
        }
    }
}
