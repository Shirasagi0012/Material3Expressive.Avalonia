using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

public sealed record InlineSearchBarConfig(bool Initial, bool Reverse = false, bool Cut = false, bool Rtl = false, bool Insets = false, string? Back = null, bool Left = true);

[ParitySuite("inline-search-bar")]
public class InlineSearchBarCases
{
    public static IEnumerable<CaseData<InlineSearchBarConfig>> Configurations()
    {
        yield return new("dynamic.expand", "Full expansion and collapse", new(false));
        yield return new("dynamic.collapse", "Initially expanded with consumed window insets", new(true, Insets: true));
        yield return new("dynamic.reverse", "Interrupt expansion and reopen during collapse", new(false, Reverse: true));
        yield return new("dynamic.cut-rtl", "Explicit shape remains until full expansion", new(false, Cut: true, Rtl: true, Insets: true));
    }

    [ParityScenario("presentation", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<InlineSearchBarConfig>();
        await using var host = new AvaloniaHost(writer, 320, 224);
        CaseDefaults.SetThemeColors(host, false);
        host.Window.Resources[Sys.Color.SurfaceContainerHigh] = Color.Parse("#ECE6F0");
        host.Window.Resources[Sys.Color.Outline] = Color.Parse("#79747E");
        var input = new Border { MinWidth = 120, Height = 40, Child = new Border { Width = 16, Height = 12, Background = Brushes.Magenta,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(9, 0) } };
        var results = new Border { Height = 58, Background = Brushes.Blue };
        var bar = new InlineSearchBar { IsExpanded = config.Initial, InputField = input, Content = results,
            WindowInsets = config.Insets ? new Thickness(6, 20, 4, 10) : default,
            Shape = config.Cut ? new CutCornerShape(10) : null,
            FlowDirection = config.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        var requested = false;
        bar.CollapseRequested += (_, _) =>
        {
            requested = true;
            if (config.Back != "hold") bar.IsExpanded = false;
        };
        var root = new Grid { Background = Brushes.White, Children = { bar } };
        if (config.Insets) MaterialWindowInsets.SetConsumePadding(root, new Thickness(0, 7, 0, 0));
        host.Mount(root);
        host.Frame(0);
        void Sample(long t)
        {
            var present = results.IsAttachedToVisualTree();
            var points = new List<ProbePoint>
            {
                new("bar", "inline-search", null, AvaloniaMeasurements.Geometry(bar, host.Window).ToArray()),
                new("input", "input-slot", "bar", AvaloniaMeasurements.Geometry(input, host.Window).ToArray()),
                new("state", "search", null, [Measurement.Flag("present", present, definition: "inline-search.results.present")])
            };
            if (config.Back is not null) points.Add(new("gesture", "back", null,
                [Measurement.Flag("requested", requested), Measurement.Flag("expanded", bar.IsExpanded)]));
            if (present) points.Add(new("results", "results-slot", "bar", AvaloniaMeasurements.Geometry(results, host.Window).ToArray()));
            writer.Submit(host.Snapshot($"frame-{t}", $"frame-{t}", points.ToArray()));
        }
        Sample(0);
        if (config.Back is not null)
        {
            for (long t = 16000; t <= 512000; t += 16000)
            {
                host.AdvanceTo(t);
                switch (t)
                {
                    case 16000: bar.TryUpdateBackProgress(0, config.Left, 50); break;
                    case 32000: bar.TryUpdateBackProgress(.25f, config.Left, 50); break;
                    case 48000: bar.TryUpdateBackProgress(.8f, config.Left, 202); break;
                    case 64000: bar.TryUpdateBackProgress(.8f, config.Left, -75); break;
                    case 80000:
                        if (config.Back == "cancel") _ = bar.CancelBackProgressAsync();
                        else bar.CompleteBackProgress();
                        break;
                }
                host.Frame(t);
                if (t is 16000 or 32000 or 48000 or 64000 or 80000 or 96000 or 128000 or 192000 or 384000 or 512000)
                    Sample(t);
            }
            return;
        }
        for (long t = 16000; t <= 1792000; t += 16000)
        {
            host.AdvanceTo(t);
            if (t == 16000) bar.IsExpanded = !config.Initial;
            if (config.Reverse && t is 240000 or 336000) bar.IsExpanded = t == 336000;
            if (t == 1056000) bar.IsExpanded = config.Initial;
            host.Frame(t);
            if (t is 96000 or 144000 or 224000 or 288000 or 400000 or 592000 or 1024000 or 1200000 or 1376000 or 1792000)
                Sample(t);
        }
    }
}
