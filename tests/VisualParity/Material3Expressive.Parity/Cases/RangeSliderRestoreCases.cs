using Avalonia.Media;
using Material3Expressive.Components;

namespace Material3Expressive.Parity;

public sealed record RangeRestoreConfig(bool Rtl, bool Reconfigure);

[ParitySuite("range-slider-restore")]
public sealed class RangeSliderRestoreCases
{
    public static IEnumerable<CaseData<RangeRestoreConfig>> States()
    {
        foreach (var rtl in new[] { false, true })
        foreach (var reconfigure in new[] { false, true })
            yield return new($"{(reconfigure ? "new-bounds" : "same-bounds")}.{(rtl ? "rtl" : "ltr")}",
                "Restore current endpoints with current range and steps", new(rtl, reconfigure));
    }

    [ParityScenario("restore", Data = nameof(States))]
    public async Task Restore(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<RangeRestoreConfig>();
        await using var host = new AvaloniaHost(writer, 280, 100);
        CaseDefaults.SetThemeColors(host, false);
        var slider = new RangeSlider { Width = 200, State = new RangeSliderState(1.25f, 8.75f, 3, 0, 10) };
        if (c.Rtl) host.Window.FlowDirection = FlowDirection.RightToLeft;
        host.Mount(CaseDefaults.Center(slider));
        host.Frame(0);
        void Sample(string id)
        {
            var state = slider.ActualState;
            writer.Submit(host.Snapshot(id, id, [new("range", "range-slider", null, [
                Measurement.Numeric("start", state.ActiveRangeStart, "value"),
                Measurement.Numeric("end", state.ActiveRangeEnd, "value"),
                Measurement.Numeric("min", state.Minimum, "value"), Measurement.Numeric("max", state.Maximum, "value"),
                Measurement.Numeric("steps", state.Steps, "count")])]));
        }
        var saved = slider.ActualState.Save();
        Sample("initial");
        void Change(long time, string id, Action action)
        {
            host.AdvanceTo(time);
            action();
            writer.Record(time, "mutation", id);
            host.Frame(time);
            Sample(id);
        }
        Change(16000, "edit", () => slider.ActualState.ActiveRangeStart = 4);
        Change(32000, "restore", () => slider.State = c.Reconfigure
            ? RangeSliderState.Restore(saved, 4, 2, 9) : RangeSliderState.Restore(saved, 3, 0, 10));
        Change(48000, "snap", () => slider.ActualState.ActiveRangeEnd = 7);
    }
}
