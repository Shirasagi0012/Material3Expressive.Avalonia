using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Typography;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

public sealed record BadgeBaselineConfig(bool Tooltip = false, bool Rtl = false, bool Nested = false, double? Height = null, bool Composite = false);

[ParitySuite("badge-baseline")]
public sealed class BadgeBaselineCases
{
    public static IEnumerable<CaseData<BadgeBaselineConfig>> Configurations()
    {
        foreach (var tooltip in new[] { false, true })
        foreach (var rtl in new[] { false, true })
        foreach (var nested in new[] { false, true })
        foreach (var height in new double?[] { null, 64 })
        {
            var id = $"{(tooltip ? "tooltip" : "snackbar")}.{(rtl ? "rtl" : "ltr")}.{(nested ? "nested" : "single")}.{(height is null ? "natural" : "tall")}";
            yield return new(id, id, new(tooltip, rtl, nested, height));
            if (nested || height != null) continue;
            var composite = $"{(tooltip ? "tooltip" : "snackbar")}.{(rtl ? "rtl" : "ltr")}.composite";
            yield return new(composite, composite, new(tooltip, rtl, Composite: true));
        }
    }

    [ParityScenario("baseline", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<BadgeBaselineConfig>();
        await using var host = new AvaloniaHost(writer, 400, 240);
        CaseDefaults.SetThemeColors(host, false);
        // Match the fixed lightColorScheme inputs, as in SnackbarCases/RichTooltipCases;
        // CaseDefaults sets only the common button palette, not these container roles.
        CaseDefaults.SetColorRoles(host, false,
            Sys.Color.InverseSurface, Sys.Color.InverseOnSurface, Sys.Color.InversePrimary,
            Sys.Color.SurfaceContainer, Sys.Color.Surface, Sys.Color.SurfaceTint);
        host.Window.Resources[Sys.Color.Shadow] = Colors.Black;
        CaseDefaults.SetColorRoles(host, false, Sys.Color.Error, Sys.Color.OnError);
        host.Window.FlowDirection = config.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var anchor = new Marker(60, 32, Colors.Blue);
        var badgeMarker = new Marker(8, 16, Colors.Red);
        MaterialTextBaseline.SetFirst(anchor, 10); MaterialTextBaseline.SetLast(anchor, 26);
        MaterialTextBaseline.SetFirst(badgeMarker, 1); MaterialTextBaseline.SetLast(badgeMarker, 15);
        Control box = new BadgedBox { Content = anchor, Badge = badgeMarker };
        if (config.Nested) box = new BadgedBox { Content = box, Badge = new Badge() };
        if (config.Height is { } height) box.Height = height;
        var sibling = new Marker(36, 12, Colors.Magenta);
        if (config.Composite)
        {
            MaterialTextBaseline.SetFirst(sibling, 5);
            MaterialTextBaseline.SetLast(sibling, 9);
            box = new Composite { Children = { box, sibling } };
        }
        var other = new Marker(24, 24, Colors.Green);
        Control root = config.Tooltip
            ? new RichTooltip { Title = box, Content = other }
            : new Snackbar { Content = box, Action = other, ActionOnNewLine = true, Width = 320 };
        host.Mount(CaseDefaults.Center(root)); host.Frame(-1000); host.Frame(0);
        void Sample(string id)
        {
            Measurement[] Geometry(Control control) => AvaloniaMeasurements.Geometry(control, host.Window)
                .Where(m => m.Name is "box" or "size").ToArray();
            var baselines = MaterialTextBaseline.Read(box, 4);
            writer.Submit(host.Snapshot(id, id,
            [
                new("host", "host", null, Geometry(root)),
                new("box", "box", "host", [.. Geometry(box),
                    Measurement.Numeric("first", baselines.First, "px", definition: config.Composite ? "layout.merged-first-baseline" : "badge.anchor-first-baseline", source: "MaterialTextBaseline.Read(slot, density)"),
                    Measurement.Numeric("last", baselines.Last, "px", definition: config.Composite ? "layout.merged-last-baseline" : "badge.anchor-last-baseline", source: "MaterialTextBaseline.Read(slot, density)")]),
                new("anchor", "anchor", "box", Geometry(anchor)),
                new("badge", "badge", "box", Geometry(badgeMarker)),
                new("other", "other", "host", Geometry(other)),
                ..config.Composite ? new[] { new ProbePoint("sibling", "sibling", "box", Geometry(sibling)) } : []
            ]));
        }
        void Change(long time, string id, Action change)
        {
            host.AdvanceTo(time); change(); writer.Record(time, "mutation", id); host.Frame(time); Sample(id);
        }
        Sample("initial");
        if (box is Composite panel) Change(500, "swap", () => panel.Swapped = true);
        Change(1000, "first", () => MaterialTextBaseline.SetFirst(anchor, 6));
        Change(2000, "last", () => MaterialTextBaseline.SetLast(anchor, 20));
        Change(3000, "badge-only", () => MaterialTextBaseline.SetFirst(badgeMarker, 30));
        Change(4000, "no-anchor-lines", () => { MaterialTextBaseline.SetFirst(anchor, null); MaterialTextBaseline.SetLast(anchor, null); });
        Change(5000, "restore", () => { MaterialTextBaseline.SetFirst(anchor, 10); MaterialTextBaseline.SetLast(anchor, 26); });
        if (box is Composite reset) Change(6000, "reset", () => reset.Swapped = false);
    }

    private sealed class Composite : Panel
    {
        public bool Swapped
        {
            get;
            set { field = value; InvalidateArrange(); }
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            foreach (var child in Children) child.Measure(availableSize);
            return new Size(108, 52);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            Children[0].Arrange(new Rect(0, Swapped ? 20 : 0, 60, 32));
            Children[1].Arrange(new Rect(72, Swapped ? 0 : 36, 36, 12));
            return finalSize;
        }
    }

    private sealed class Marker(double width, double height, Color color) : Control
    {
        protected override Size MeasureOverride(Size availableSize) => new(Math.Min(width, availableSize.Width), Math.Min(height, availableSize.Height));
        public override void Render(DrawingContext context) => context.FillRectangle(new SolidColorBrush(color), new Rect(Bounds.Size));
    }
}
