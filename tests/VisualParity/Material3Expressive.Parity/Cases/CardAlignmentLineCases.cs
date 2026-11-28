using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Material3Expressive.Components;

namespace Material3Expressive.Parity;

public sealed record CardAlignmentLineConfig(bool Rtl, bool Weighted);

[ParitySuite("card-alignment-line")]
public sealed class CardAlignmentLineCases
{
    public static IEnumerable<CaseData<CardAlignmentLineConfig>> Configurations()
    {
        foreach (var rtl in new[] { false, true })
        foreach (var weighted in new[] { false, true })
            yield return new($"{(weighted ? "weighted" : "natural")}.{(rtl ? "rtl" : "ltr")}",
                "Fixed, measured and unspecified alignment lines", new(rtl, weighted));
    }

    [ParityScenario("layout", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<CardAlignmentLineConfig>();
        await using var host = new AvaloniaHost(writer, 320, 224);
        host.Window.FlowDirection = c.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var first = new Border { Width = 52, Height = 16, Background = Brushes.Blue };
        var marker = new Border { Width = 24, Height = 18, Background = Brushes.Green };
        var second = new CardColumnItem { Child = marker, Weight = c.Weighted ? 1 : double.NaN };
        var third = new Border { Width = 32, Height = 12, Background = Brushes.Magenta };
        CardColumn.SetAlignmentLine(first, 6);
        CardColumn.SetAlignBy(second, size => size.Width - 4);
        CardColumn.SetAlignBy(third, _ => null);
        var column = new CardColumn { MaxHeight = 92, HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top, Children = { first, second, third } };
        host.Mount(new Grid { Background = Brushes.White, Children = { column } });
        host.Frame(-1000); host.Frame(0);

        void Sample(string id)
        {
            ProbePoint Box(string name, Control control) => new(name, name, null,
                AvaloniaMeasurements.Geometry(control, host.Window).Where(m => m.Name is "box" or "size").ToArray());
            writer.Submit(host.Snapshot(id, id, [Box("column", column), Box("first", first),
                Box("weighted-box", second), Box("marker", marker), Box("third", third)]));
        }
        Sample("initial");
        for (var step = 1; step <= 4; step++)
        {
            host.AdvanceTo(step * 16000 - 1000);
            switch (step)
            {
                case 1: CardColumn.SetAlignmentLine(first, 28.25); break;
                case 2: CardColumn.SetAlignBy(third, _ => -3.25); marker.Width = 40; break;
                case 3: CardColumn.SetAlignBy(second, null); break;
                case 4: host.Window.FlowDirection = c.Rtl ? FlowDirection.LeftToRight : FlowDirection.RightToLeft; break;
            }
            host.Frame(step * 16000); Sample($"step-{step}");
        }
    }
}
