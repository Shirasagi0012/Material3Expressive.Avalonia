using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Material3Expressive.Components;

namespace Material3Expressive.Parity;

public sealed record NavigationSuiteLayoutConfig(string Kind, bool Rtl = false, string Alignment = "End", bool Reverse = false);

[ParitySuite("navigation-suite-layout")]
public sealed class NavigationSuiteLayoutCases
{
    public static IEnumerable<CaseData<NavigationSuiteLayoutConfig>> Configurations()
    {
        yield return new("short.end", "End action above a short bar", new("ShortNavigationBarCompact"));
        yield return new("short.center-rtl", "Centered action and mid-flight reversal", new("ShortNavigationBarMedium", true, "Center", true));
        yield return new("traditional.start-rtl", "Logical start above a traditional bar", new("NavigationBar", true, "Start"));
        yield return new("rail.ltr", "Reveal the leading rail after state reaches Visible", new("WideNavigationRailCollapsed"));
        yield return new("rail.rtl", "Reverse an expanded leading rail", new("WideNavigationRailExpanded", true, Reverse: true));
        yield return new("none", "Explicit None with an empty navigation slot", new("None"));
    }

    [ParityScenario("layout", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<NavigationSuiteLayoutConfig>();
        await using var host = new AvaloniaHost(writer, 241, 167);
        var kind = Enum.Parse<NavigationSuiteType>(c.Kind);
        var bottom = kind is NavigationSuiteType.ShortNavigationBarCompact or NavigationSuiteType.ShortNavigationBarMedium or NavigationSuiteType.NavigationBar;
        var state = new NavigationSuiteScaffoldState();
        var nav = new Border { Width = bottom ? 241 : 53.25, Height = bottom ? 41.75 : 167, Background = Brushes.Blue };
        var action = new Border { Width = 23.25, Height = 18.75, Background = Brushes.Red };
        var content = new Border { Background = Brushes.Green };
        var layout = new NavigationSuiteScaffoldLayout
        {
            NavigationSuiteType = kind, NavigationSuite = kind == NavigationSuiteType.None ? null : nav,
            PrimaryActionContent = action, Content = content, State = state,
            PrimaryActionContentHorizontalAlignment = c.Alignment switch { "Center" => HorizontalAlignment.Center, "Start" => HorizontalAlignment.Left, _ => HorizontalAlignment.Right },
            FlowDirection = c.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight
        };
        host.Mount(layout);
        ProbePoint Box(string name, Control control) => new(name, name, null,
            AvaloniaMeasurements.Geometry(control, host.Window).Where(m => m.Name is "box" or "size").ToArray());
        void Sample(long t)
        {
            var points = new List<ProbePoint> { Box("body", content),
                new("state", "suite", null, [Measurement.Text("current", state.CurrentValue.ToString()),
                    Measurement.Text("target", state.TargetValue.ToString()), Measurement.Flag("animating", state.IsAnimating)]) };
            if (kind != NavigationSuiteType.None) points.Add(Box("navigation", nav));
            if (bottom) points.Add(Box("primary", action));
            writer.Submit(host.Snapshot($"frame-{t}", $"frame-{t}", points.ToArray()));
        }
        for (long t = 0; t <= 1392000; t += 16000)
        {
            host.AdvanceTo(t);
            if (t == 16000) _ = state.HideAsync();
            if (c.Reverse && t == 112000) _ = state.ToggleAsync();
            if (t == 624000) _ = state.SnapToAsync(NavigationSuiteScaffoldValue.Hidden);
            if (t == 704000) _ = state.ShowAsync();
            host.Frame(t);
            if (t is 0 or 16000 or 32000 or 64000 or 112000 or 160000 or 320000 or 608000 or 656000 or 704000 or 896000 or 1040000 or 1392000)
                Sample(t);
        }
    }
}
