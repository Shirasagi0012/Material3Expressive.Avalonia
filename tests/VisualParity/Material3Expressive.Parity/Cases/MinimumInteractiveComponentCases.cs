using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Parity;

public sealed record MinimumComponentConfig(bool Rtl, bool Tight, bool InitiallyDisabled, bool Flexible = false);

[ParitySuite("minimum-interactive-component")]
public sealed class MinimumInteractiveComponentCases
{
    public static IEnumerable<CaseData<MinimumComponentConfig>> Configurations()
    {
        foreach (var rtl in new[] { false, true })
        {
            foreach (var (tight, disabled) in new[] { (false, false), (true, false), (false, true) })
                yield return new($"{(rtl ? "rtl" : "ltr")}.{(tight ? "tight" : disabled ? "disabled" : "normal")}",
                    "Custom visual, inherited size and alignment-line lifetime", new(rtl, tight, disabled));
            yield return new($"{(rtl ? "rtl" : "ltr")}.tight-responsive", "Tight parent with a responsive child",
                new(rtl, true, false, Flexible: true));
        }
    }

    [ParityScenario("layout", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<MinimumComponentConfig>();
        await using var host = new AvaloniaHost(writer, 200, 140);
        host.Window.FlowDirection = c.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var marker = new Border { Height = 13, Background = Brushes.Blue };
        void SetWidth(double width)
        {
            if (c.Flexible) marker.Child = new SizedMarker(width);
            else marker.Width = width;
        }
        SetWidth(17.25);
        var wrapper = new MinimumInteractiveComponent { Child = marker, HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top, MaxWidth = c.Tight ? 29 : double.PositiveInfinity,
            MaxHeight = c.Tight ? 25 : double.PositiveInfinity };
        var panel = new Grid { Background = Brushes.White, Children = { wrapper } };
        MaterialInteractiveSize.SetMinimum(panel, c.InitiallyDisabled ? 0 : 48);
        host.Mount(panel); host.Frame(0);
        void Sample(string id)
        {
            ProbePoint Box(string name, Control control) => new(name, name, null,
                AvaloniaMeasurements.Geometry(control, host.Window).Where(m => m.Name is "box" or "size").ToArray());
            var line = wrapper.AlignmentLineOffset;
            var readings = new List<Measurement> { Measurement.Flag("defined", line.HasValue, definition: "minimum-size.line-present") };
            if (line is { } pt)
            {
                readings.Add(Measurement.Numeric("left", pt.X, "dip", definition: "minimum-size.left"));
                readings.Add(Measurement.Numeric("top", pt.Y, "dip", definition: "minimum-size.top"));
            }
            writer.Submit(host.Snapshot(id, id, [Box("outer", wrapper), Box("content", marker), new("lines", "alignment", null, readings.ToArray())]));
        }
        Sample("initial");
        for (var i = 1; i <= 4; i++)
        {
            host.AdvanceTo(i * 16000);
            if (i == 1) MaterialInteractiveSize.SetMinimum(panel, 63.25);
            if (i == 2) MaterialInteractiveSize.SetMinimum(panel, 0);
            if (i == 3) SetWidth(38.5);
            if (i == 4) MaterialInteractiveSize.SetMinimum(panel, 20);
            host.Frame(i * 16000); Sample($"step-{i}");
        }
    }
    private sealed class SizedMarker(double preferredWidth) : Control
    {
        protected override Size MeasureOverride(Size availableSize) => new(Math.Min(availableSize.Width, preferredWidth), 13);
    }
}
