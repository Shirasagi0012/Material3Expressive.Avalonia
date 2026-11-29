using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Material3Expressive.Components;

namespace Material3Expressive.Parity;

public sealed record PaneDirectiveConfig(bool Dense, bool Tabletop, string Policy, bool LargeWidths);

[ParitySuite("pane-scaffold-directive")]
public sealed class PaneDirectiveCases
{
    public static IEnumerable<CaseData<PaneDirectiveConfig>> Configurations()
    {
        yield return new("default", "Default partitions and separating hinges", new(false, false, "AvoidSeparating", true));
        yield return new("tabletop", "Tabletop partitions with all vertical hinges", new(false, true, "AlwaysAvoid", true));
        yield return new("dense", "Two panes on medium width with occluding hinges", new(true, false, "AvoidOccluding", true));
        yield return new("dense.tabletop", "Dense tabletop with no excluded bounds", new(true, true, "NeverAvoid", true));
        yield return new("legacy", "Three width classifications without large and extra large widths", new(false, false, "AvoidSeparating", false));
    }

    [ParityScenario("classify", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<PaneDirectiveConfig>();
        await using var host = new AvaloniaHost(writer, 24, 24);
        host.Mount(new Border { Background = Brushes.White });
        var hinges = new HingeInfo[] {
            new(new Rect(24, 0, 0, 90), false, true, true, false), new(new Rect(30, 0, 4, 90), true, true, false, true),
            new(new Rect(0, 54, 90, 2), false, false, true, true) };
        Size[] sizes = [new(599.75, 480), new(600, 900), new(840, 899.75), new(1199.75, 900), new(1200, 480), new(1600, 420)];
        for (var i = 0; i < sizes.Length; i++)
        {
            host.Frame(i * 16000);
            var info = WindowAdaptiveInfo.CalculateFromSize(sizes[i], new WindowPosture(config.Tabletop, hinges), config.LargeWidths);
            var policy = Enum.Parse<HingePolicy>(config.Policy);
            var directive = config.Dense ? PaneScaffoldDirective.CalculateWithTwoPanesOnMediumWidth(info, policy) : PaneScaffoldDirective.Calculate(info, policy);
            writer.Submit(host.Snapshot($"size-{i}", $"size-{i}", [new("directive", "layout", null,
                [Measurement.Text("widthClass", info.WindowSizeClass.WidthSizeClass.ToString()),
                 Measurement.Numeric("columns", directive.MaxHorizontalPartitions, "count"), Measurement.Numeric("rows", directive.MaxVerticalPartitions, "count"),
                 Measurement.Numeric("columnGap", directive.HorizontalPartitionSpacerSize, "dip"), Measurement.Numeric("rowGap", directive.VerticalPartitionSpacerSize, "dip"),
                 Measurement.Numeric("preferredWidth", directive.DefaultPanePreferredWidth, "dip"), Measurement.Numeric("preferredHeight", directive.DefaultPanePreferredHeight, "dip"),
                 Measurement.Text("excludedLefts", string.Join(",", directive.ExcludedBounds.Select(b => (int)b.Left))),
                 Measurement.Text("navigation", NavigationSuiteScaffoldDefaults.NavigationSuiteTypeFor(info).ToString())])], image: false));
        }
    }
}
