using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Material3Expressive.Components;
using Material3Expressive.Foundation;

namespace Material3Expressive.Parity;

public sealed record AppBarWeightConfig(string Variant, bool Rtl, double Width = 213.25, double Spacing = 0, bool Lines = false);

[ParitySuite("appbar-weight")]
public sealed class AppBarWeightCases
{
    public static IEnumerable<CaseData<AppBarWeightConfig>> Configurations()
    {
        foreach (var variant in new[] { "top", "bottom", "flexible" })
        foreach (var rtl in new[] { false, true })
            yield return new($"{variant}.{(rtl ? "rtl" : "ltr")}", "Fixed and weighted actions with live fill and alignment", new(variant, rtl));
        yield return new("flexible.spaced", "Fractional spacing and allocation remainder", new("flexible", false, Spacing: 7.25));
        yield return new("flexible.overlap", "Overlapping actions in RTL", new("flexible", true, Spacing: -3.25));
        yield return new("bottom.exhausted", "FAB and fixed action exhaust the available width", new("bottom", false, 68));
    }

    [ParityScenario("layout", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<AppBarWeightConfig>();
        await using var host = new AvaloniaHost(writer, 320, 160);
        var first = new AppBarActionBox { Weight = 1, VerticalAlignment = VerticalAlignment.Top, Child = new Marker(7, 9, Brushes.Red) };
        var fixedItem = new Marker(17, 30, Brushes.Green);
        var second = new AppBarActionBox { Weight = 2, VerticalAlignment = VerticalAlignment.Bottom, Child = new Marker(13, 12, Brushes.Blue) };
        if (c.Lines)
        {
            first.AlignByBaseline = true;
            Material3Expressive.Foundation.Typography.MaterialTextBaseline.SetFirst(first.Child!, 4.25);
            second.AlignmentLine = 20.25;
        }
        ItemsControl bar = c.Variant switch
        {
            "top" => new TopAppBar { ContentPadding = default },
            "bottom" => new BottomAppBar { ContentPadding = default, FloatingActionButton = new Marker(16, 20, Brushes.Black) },
            _ => new FlexibleBottomAppBar { ContentPadding = default, HorizontalArrangement = MaterialHorizontalArrangement.SpacedBy(c.Spacing) }
        };
        bar.Background = Brushes.White;
        bar.Width = c.Width;
        bar.FlowDirection = c.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        bar.HorizontalAlignment = HorizontalAlignment.Left;
        bar.VerticalAlignment = VerticalAlignment.Top;
        bar.Items.Add(first);
        bar.Items.Add(fixedItem);
        bar.Items.Add(second);
        host.Mount(new Grid { Background = Brushes.White, Children = { bar } });
        host.Frame(0);

        ProbePoint Box(string id, Control control) => new(id, id, null,
            AvaloniaMeasurements.Geometry(control, host.Window).Where(m => m.Name is "box" or "size").ToArray());
        void Sample(string id) => writer.Submit(host.Snapshot(id, id,
            [Box("bar", bar), Box("first", first), Box("first-content", first.Child!), Box("fixed", fixedItem),
             Box("second", second), Box("second-content", second.Child!)]));
        Sample("filled");
        if (c.Lines)
        {
            Material3Expressive.Foundation.Typography.MaterialTextBaseline.SetFirst(first.Child!, -2.25);
            second.AlignBy = size => Math.Min(15.5, size.Width / 8);
        }
        first.Fill = false;
        host.Frame(16000);
        Sample("unfilled");
        if (c.Lines) first.AlignBy = _ => null;
        first.Weight = double.NaN;
        second.Weight = 1;
        second.VerticalAlignment = VerticalAlignment.Top;
        host.Frame(32000);
        Sample("unweighted-first");
    }

    private sealed class Marker(double width, double height, IBrush brush) : Control
    {
        protected override Size MeasureOverride(Size availableSize) => new Size(width, height).Constrain(availableSize);
        public override void Render(DrawingContext context) => context.FillRectangle(brush, new Rect(Bounds.Size));
    }
}
