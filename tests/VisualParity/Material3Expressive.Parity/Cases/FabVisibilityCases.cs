using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ComposeAnimation.Runtime;
using Material3Expressive.Components;

namespace Material3Expressive.Parity;

public sealed record FabVisibilityConfig(bool Rtl, string Action);

[ParitySuite("fab-visibility")]
public sealed class FabVisibilityCases
{
    public static IEnumerable<CaseData<FabVisibilityConfig>> Configurations()
    {
        foreach (var rtl in new[] { false, true })
        foreach (var action in new[] { "show", "hide", "reverse", "retarget" })
            yield return new($"{(rtl ? "rtl" : "ltr")}.{action}", "Standalone visibility modifier on layered content", new(rtl, action));
    }

    [ParityScenario("visibility", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<FabVisibilityConfig>();
        await using var host = new AvaloniaHost(writer, 160, 120);
        host.Window.FlowDirection = c.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var wrapper = new FloatingActionButtonVisibility
        {
            AnimatedVisible = c.Action != "show", HiddenScale = .35f,
            VisibilityAlignment = new RelativePoint(0, .5, RelativeUnit.Relative),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Content = new Grid
            {
                Width = 71, Height = 43, Background = Brushes.Navy,
                Children = { new Border { Width = 35, Height = 17, HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center, Background = Brushes.Gold } }
            }
        };
        host.Mount(new Grid { Background = Brushes.White, Children = { wrapper } });
        host.Frame(-1000); host.Frame(0);
        void Sample(string id) => writer.Submit(host.Snapshot(id, id,
            [new ProbePoint("wrapper", "fab-visibility", null, AvaloniaMeasurements.Geometry(wrapper, host.Window)
                .Where(m => m.Name is "box" or "size").ToArray())]));
        Sample("initial");
        for (long time = 0; time <= 800000; time += 16000)
        {
            host.Frame(time);
            if (time == 0 || time == 64000 && c.Action is "reverse" or "retarget")
            {
                if (time == 64000 && c.Action == "retarget")
                {
                    wrapper.VisibilityAlignment = new RelativePoint(1, 1, RelativeUnit.Relative);
                    wrapper.VisibilityAlphaSpec = new SpringSpec<float>(1, 140);
                }
                else wrapper.AnimatedVisible = !wrapper.AnimatedVisible;
                writer.Record(time, "mutation", time == 0 ? "toggle" : c.Action);
                host.Draw(); host.Frame(time);
            }
            if (time is 16000 or 32000 or 64000 or 80000 or 112000 or 160000 or 320000 or 800000)
                Sample($"time-{time}");
        }
    }
}
