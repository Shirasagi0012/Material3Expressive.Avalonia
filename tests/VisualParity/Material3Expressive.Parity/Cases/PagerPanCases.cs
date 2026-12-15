using Avalonia;
using Avalonia.Controls;
using Material3Expressive.Foundation.Input;

namespace Material3Expressive.Parity;

public sealed record PagerPanConfig(double[] Deltas, ScrollFieldConfig? Field = null, CarouselConfig? Carousel = null)
{
    internal void Replay(AvaloniaHost host, Control target, CaptureWriter writer, Action<string> sample)
    {
        for (var tick = 1; tick <= 80; tick++)
        {
            var time = tick * 16000L;
            host.AdvanceTo(time);
            if (tick <= Deltas.Length)
            {
                var phase = tick == 1 ? PanPhase.Begin : tick == Deltas.Length ? PanPhase.End : PanPhase.Update;
                var amount = Deltas[tick - 1];
                var delta = Field is not null ? new Vector(0, amount) : new Vector(amount, 0);
                var handled = MaterialScrollInput.RaisePan(target, 1, phase, new(delta, (ulong)(1000 + time / 1000)));
                // Match ComposeHost.scheduler.runCurrent() and AvaloniaHost.Input.
                // Resume queued events at the input timestamp, before the next frame.
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                writer.Record(time, "input", $"{phase} {delta} handled={handled}");
                if (phase != PanPhase.Begin && !handled)
                    throw new InvalidOperationException($"The pager did not accept {phase} at {time} us.");
            }
            host.Frame(time);
            if (tick <= 12 || tick % 5 == 0) sample($"time-{time}");
        }
    }
}

[ParitySuite("pager-pan")]
public sealed class PagerPanCases
{
    public static IEnumerable<CaseData<PagerPanConfig>> Configurations()
    {
        yield return Data("field.fast", new([0, 4, 8, 12, 16, 0], Field: new()));
        yield return Data("field.reverse", new([0, 10, 15, -10, -20, -15, 0], Field: new(Rtl: true)));
        yield return Data("carousel.snap", new([0, 12, 18, 32, 32, 0], Carousel: new(Item: 2)));
        yield return Data("carousel.rtl", new([0, -12, -18, -32, -32, 0], Carousel: new(Item: 2, Rtl: true)));
        yield return Data("carousel.coast", new([0, 10, 14, 22, 18, 0], Carousel: new("Uncontained", Item: 1)));

        static CaseData<PagerPanConfig> Data(string id, PagerPanConfig config) => new("dynamic." + id, id, config);
    }

    [ParityScenario("dynamic", Data = nameof(Configurations))]
    public async Task Dynamic(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<PagerPanConfig>();
        if (config.Field is not null) await ScrollFieldCases.Capture(writer, config);
        else await CarouselCases.Capture(writer, config);
        if (writer.LastSampleId != "time-1280000")
            throw new InvalidOperationException("Pan replay ended before the last release sample.");
    }
}
