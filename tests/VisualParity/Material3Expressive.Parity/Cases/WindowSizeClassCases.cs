using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Material3Expressive.Components;

namespace Material3Expressive.Parity;

public sealed record WindowSizeClassConfig(bool Subset);

[ParitySuite("window-size-class")]
public sealed class WindowSizeClassCases
{
    public static IEnumerable<CaseData<WindowSizeClassConfig>> Configurations()
    {
        yield return new("default", "Inclusive Material window breakpoints", new(false));
        yield return new("subset", "Classify using only supported breakpoints", new(true));
    }

    [ParityScenario("sizes", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var subset = writer.Metadata.ReadConfig<WindowSizeClassConfig>().Subset;
        await using var host = new AvaloniaHost(writer, 96, 48);
        host.Mount(new Border { Background = Brushes.White });
        var widths = subset ? new HashSet<WindowWidthSizeClass> { WindowWidthSizeClass.Compact, WindowWidthSizeClass.Expanded } : null;
        var heights = subset ? new HashSet<WindowHeightSizeClass> { WindowHeightSizeClass.Medium, WindowHeightSizeClass.Expanded } : null;
        Size[] sizes = [new(0, 0), new(599.75, 479.75), new(600, 480), new(839.75, 899.75), new(840, 900), new(1200, 300)];
        for (var i = 0; i < sizes.Length; i++)
        {
            host.Frame(i * 16000);
            var value = WindowSizeClass.CalculateFromSize(sizes[i], widths, heights);
            writer.Submit(host.Snapshot($"size-{i}", $"size-{i}", [new("window", "size-class", null,
                [Measurement.Text("width", value.WidthSizeClass.ToString()), Measurement.Text("height", value.HeightSizeClass.ToString())])]));
        }
    }
}
