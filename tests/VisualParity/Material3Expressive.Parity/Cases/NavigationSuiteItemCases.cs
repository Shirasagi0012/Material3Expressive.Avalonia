using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;

namespace Material3Expressive.Parity;

public sealed record NavigationSuiteItemConfig(string Kind, bool Rtl, bool Custom, bool FixedInputs = false);

[ParitySuite("navigation-suite-item")]
public sealed class NavigationSuiteItemCases
{
    public static IEnumerable<CaseData<NavigationSuiteItemConfig>> Configurations()
    {
        foreach (var kind in Enum.GetValues<NavigationSuiteType>().Where(kind => kind != NavigationSuiteType.None))
        {
            var config = new NavigationSuiteItemConfig(kind.ToString(),
                kind is NavigationSuiteType.ShortNavigationBarMedium or NavigationSuiteType.WideNavigationRailExpanded,
                kind is NavigationSuiteType.NavigationDrawer or NavigationSuiteType.NavigationRail or NavigationSuiteType.NavigationBar);
            var name = kind.ToString().ToLowerInvariant();
            yield return new(name, "Selection, badge, disable and switch family", config);
            yield return new(name + ".fixed", "Select under the same parent content color", config with { FixedInputs = true });
        }
    }

    [ParityScenario("destination", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<NavigationSuiteItemConfig>();
        await using var host = new AvaloniaHost(writer, 256, 128);
        CaseDefaults.SetThemeColors(host, false);
        var icon = new Border { Width = 24, Height = 24, Background = Brushes.Blue };
        var label = new Border { Width = 32, Height = 16, Background = Brushes.Green };
        var badge = new Border { Width = 10, Height = 8, Background = Brushes.Red };
        var item = new NavigationSuiteItem { Width = 180, Icon = icon, Label = label, Badge = badge,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            NavigationSuiteType = Enum.Parse<NavigationSuiteType>(c.Kind) };
        if (c.Custom) item.Colors = new(Colors.Blue, Colors.Red, Colors.Green, Colors.Yellow, Colors.Black, Colors.Gray, Colors.Magenta, Colors.Cyan);
        var clicks = 0;
        item.Click += (_, _) => { clicks++; item.IsSelected = !item.IsSelected; };
        var root = new Grid { Background = Brushes.White,
            FlowDirection = c.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, Children = { item } };
        if (c.FixedInputs) TextElement.SetForeground(root, Brushes.Teal);
        host.Mount(root);
        void Sample(long t)
        {
            var points = new List<ProbePoint> { new("state", "destination", null,
                [Measurement.Numeric("clicks", clicks, "count"), Measurement.Flag("selected", item.IsSelected)]) };
            foreach (var (id, control) in new[] { ("icon", icon), ("label", label), ("badge", badge) })
                if (control.IsAttachedToVisualTree()) points.Add(new(id, id, null,
                    AvaloniaMeasurements.Geometry(control, host.Window).Where(m => m.Name is "box" or "size").ToArray()));
            writer.Submit(host.Snapshot($"frame-{t}", $"frame-{t}", points.ToArray()));
        }
        for (long t = 0; t <= 1120000; t += 16000)
        {
            host.AdvanceTo(t);
            if (t is 16000 or 480000)
            {
                var point = icon.TranslatePoint(new Point(12,12), host.Window)!.Value;
                host.Input("move", point); host.Input("down", point); host.Input("up", point);
            }
            if (t == 400000) item.ItemEnabled = false;
            if (t == 560000) item.Badge = null;
            if (t == 640000) { item.ItemEnabled = true; item.NavigationSuiteType = NavigationSuiteType.ShortNavigationBarMedium; }
            if (t == 1056000) item.NavigationSuiteType = NavigationSuiteType.None;
            host.Frame(t);
            if (t is 0 or 16000 or 64000 or 256000 or 400000 or 480000 or 560000 or 640000 or 800000 or 1024000 or 1120000) Sample(t);
        }
    }
}
