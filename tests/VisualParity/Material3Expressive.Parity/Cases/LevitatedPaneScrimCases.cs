using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Material3Expressive.Components;

namespace Material3Expressive.Parity;

public sealed record LevitatedScrimConfig(bool Dismiss, bool CustomColor);

[ParitySuite("levitated-pane-scrim")]
public sealed class LevitatedPaneScrimCases
{
    public static IEnumerable<CaseData<LevitatedScrimConfig>> Configurations()
    {
        foreach (var dismiss in new[] { false, true })
        foreach (var custom in new[] { false, true })
            yield return new($"{(dismiss ? "dismiss" : "block")}.{(custom ? "custom" : "default")}",
                "Overlay intercepts presses and optionally dismisses", new(dismiss, custom));
    }

    [ParityScenario("click", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<LevitatedScrimConfig>();
        await using var host = new AvaloniaHost(writer, 120, 80);
        var background = new Border { Background = Brushes.White };
        var scrim = new LevitatedPaneScrim();
        if (c.CustomColor) scrim.Background = new SolidColorBrush(Color.FromArgb(128, 0, 0, 255));
        var dismissals = 0;
        var clicks = 0;
        background.PointerReleased += (_, _) => clicks++;
        if (c.Dismiss) scrim.DismissAction = () => { dismissals++; scrim.IsVisible = false; };
        host.Mount(new Grid { Children = { background, scrim } });
        for (var i = 0; i < 7; i++)
        {
            var time = i * 16000;
            host.AdvanceTo(time);
            var point = new Point(24, 40);
            if (i == 1) host.Input("move", point);
            if (i is 2 or 5) host.Input("down", point);
            if (i is 3 or 6) host.Input("up", point);
            host.Frame(time);
            writer.Submit(host.Snapshot($"frame-{i}", $"frame-{i}", [new("scrim", "overlay", null, [
                Measurement.Numeric("dismissals", dismissals, "count"), Measurement.Numeric("backgroundClicks", clicks, "count")])]));
        }
    }
}
