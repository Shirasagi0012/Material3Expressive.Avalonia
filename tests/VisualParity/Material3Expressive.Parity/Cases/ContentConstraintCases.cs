using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Material3Expressive.Components;

namespace Material3Expressive.Parity;

public sealed record ContentConstraintConfig(string Owner, bool Rtl);

[ParitySuite("content-constraint")]
public sealed class ContentConstraintCases
{
    public static IEnumerable<CaseData<ContentConstraintConfig>> Configurations()
    {
        foreach (var owner in new[] { "surface", "clickable", "card" })
        foreach (var rtl in new[] { false, true })
            yield return new($"{owner}.{(rtl ? "rtl" : "ltr")}", "Explicit child under changing parent constraints",
                new(owner, rtl));
    }

    [ParityScenario("dynamic", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<ContentConstraintConfig>();
        await using var host = new AvaloniaHost(writer, 320, 240);
        host.Window.FlowDirection = config.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var child = new Border { Width = 32, Height = 24, Background = Brushes.Blue };
        Control owner = config.Owner switch
        {
            "surface" => new MaterialSurface { Child = child, Background = Brushes.White },
            "clickable" => new ClickableSurface { Content = child, Background = Brushes.White },
            "card" => new Card { Content = new CardColumn { Children = { child } }, CornerRadius = default, Background = Brushes.White },
            _ => throw new ArgumentOutOfRangeException()
        };
        owner.Width = 120;
        owner.Height = 64;
        host.Mount(CaseDefaults.Center(owner));
        host.Frame(-1000);

        ProbePoint Geometry(string id, Control control) => new(id, id, null,
            AvaloniaMeasurements.Geometry(control, host.Window).Where(m => m.Name is "box" or "size").ToArray());
        string[] steps = ["fixed", "expand", "shrink", "minimum", "loose"];
        for (var i = 0; i < steps.Length; i++)
        {
            if (i > 0) host.AdvanceTo(i * 16000 - 1000);
            switch (i)
            {
                case 1: owner.Width = 200; owner.Height = 96; break;
                case 2: owner.Width = 28; owner.Height = 20; break;
                case 3:
                    owner.Width = owner.Height = double.NaN;
                    owner.MinWidth = 72;
                    owner.MinHeight = 52;
                    break;
                case 4: owner.MinWidth = owner.MinHeight = 0; break;
            }
            host.Frame(i * 16000);
            writer.Submit(host.Snapshot(steps[i], steps[i], [Geometry("owner", owner), Geometry("child", child)]));
        }
    }
}
