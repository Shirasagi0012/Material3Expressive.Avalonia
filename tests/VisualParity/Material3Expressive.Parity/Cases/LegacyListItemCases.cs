using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Typography;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

public sealed record LegacyListItemConfig(string Kind, bool Rtl);

[ParitySuite("legacy-list-item")]
public sealed class LegacyListItemCases
{
    public static IEnumerable<CaseData<LegacyListItemConfig>> Configurations()
    {
        foreach (var rtl in new[] { false, true })
        foreach (var kind in new[] { "one", "overline", "supporting", "three", "baselines", "tall", "constrained", "unbounded", "tonal", "slots" })
            yield return new($"{(rtl ? "rtl" : "ltr")}.{kind}", "Baseline list row and its five slots", new(kind, rtl));
    }

    [ParityScenario("row", Data = nameof(Configurations))]
    public async Task Row(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<LegacyListItemConfig>();
        await using var host = new AvaloniaHost(writer, 320, 180);
        ListItemCases.SetColors(host, c.Kind == "tonal");
        host.Window.Resources[Sys.Color.SurfaceTint] = Color.Parse(c.Kind == "tonal" ? "#D0BCFF" : "#6750A4");
        if (c.Rtl) host.Window.FlowDirection = FlowDirection.RightToLeft;
        var row = new LegacyListItem();
        if (c.Kind != "unbounded") row.Width = c.Kind == "constrained" ? 113 : 260;
        if (c.Kind == "constrained") row.Height = 51;
        if (c.Kind == "tonal") { row.TonalElevation = 3; row.ShadowElevation = 2; }
        var slots = new Dictionary<string, Control>();
        Control Slot(string name, double width, double height) => slots[name] = new ListItemCases.Marker(new Size(width, height));
        row.Content = Slot("headline", 54, 19);
        row.LeadingContent = Slot("leading", 25, c.Kind == "tall" ? 96 : 25);
        row.TrailingContent = Slot("trailing", 17, 13);
        if (c.Kind is "three" or "overline" or "constrained") row.OverlineContent = Slot("overline", 38, 17);
        if (c.Kind is "three" or "supporting" or "baselines" or "constrained")
        {
            var supporting = Slot("supporting", 61, c.Kind == "baselines" ? 34 : 21);
            row.SupportingContent = supporting;
            if (c.Kind == "baselines")
            {
                MaterialTextBaseline.SetFirst(supporting, 9);
                MaterialTextBaseline.SetLast(supporting, 27);
            }
        }
        var parent = new StackPanel
        {
            Orientation = c.Kind == "unbounded" ? Orientation.Horizontal : Orientation.Vertical,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Children = { row }
        };
        host.Mount(new Grid { Background = Brushes.White, Children = { parent } });
        host.Frame(-1000); host.Frame(0);
        void Sample(string id)
        {
            ProbePoint Point(string name, Control control) => new(name, name == "row" ? "legacy-list-item" : "content",
                name == "row" ? null : "row", AvaloniaMeasurements.Geometry(control, host.Window).Where(m => m.Name is "box" or "size").ToArray());
            writer.Submit(host.Snapshot(id, id, new[] { Point("row", row) }.Concat(slots.Select(s => Point(s.Key, s.Value))).ToArray()));
        }
        Sample("initial");
        if (c.Kind == "slots")
        {
            row.OverlineContent = Slot("overline", 38, 17);
            row.SupportingContent = Slot("supporting", 61, 21);
            host.Frame(16000); Sample("three");
            row.OverlineContent = null; slots.Remove("overline");
            row.LeadingContent = null; slots.Remove("leading");
            host.Frame(32000); Sample("two");
        }
    }
}
