using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Material3Expressive.Components;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Material3Expressive.Parity;

public sealed record ThreePaneConfig(string Mode, bool Rtl, bool Supporting);

[ParitySuite("three-pane-scaffold")]
public sealed class ThreePaneScaffoldCases
{
    public static IEnumerable<CaseData<ThreePaneConfig>> Configurations()
    {
        foreach (var rtl in new[] { false, true })
        foreach (var mode in new[] { "preferred", "hinges", "reflow", "levitated" })
            yield return new($"{mode}.{(rtl ? "rtl" : "ltr")}", "Actual pane bounds across changing partitions and destinations",
                new(mode, rtl, mode is "reflow" or "levitated"));
    }

    [ParityScenario("layout", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<ThreePaneConfig>();
        await using var host = new AvaloniaHost(writer, 369, 245);
        var panes = new[] { new Border { Background = Brushes.Blue }, new Border { Background = Brushes.Red }, new Border { Background = Brushes.Green } };
        ThreePaneScaffold.SetPreferredWidth(panes[0], 141);
        ThreePaneScaffold.SetPreferredWidthProportion(panes[1], .25);
        ThreePaneScaffold.SetPreferredWidth(panes[2], 83);
        ThreePaneScaffold.SetPreferredHeight(panes[0], 101);
        ThreePaneScaffold.SetPreferredHeight(panes[1], 74);
        ThreePaneScaffold.SetPaneMargins(panes[0], new Thickness(6, 4, 13, 9));
        ThreePaneScaffold layout = config.Supporting ? new SupportingPaneScaffold { MainPane = panes[0], SupportingPane = panes[1] }
            : new ListDetailPaneScaffold { DetailPane = panes[0], ListPane = panes[1] };
        layout.ExtraPane = panes[2];
        var wrapper = new Border { Background = Brushes.White, Padding = new Thickness(11, 7, 17, 9), Child = layout,
            FlowDirection = config.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        var scrim = new Border { Background = new SolidColorBrush(Color.FromArgb(80, 0, 0, 0)) };
        for (var step = 0; step <= 6; step++)
        {
            var columns = config.Mode == "reflow" ? (step == 3 ? 2 : 1) : config.Mode == "levitated" ? 1 : step == 4 ? 2 : 3;
            var directive = new PaneScaffoldDirective { MaxHorizontalPartitions = columns, HorizontalPartitionSpacerSize = 13,
                MaxVerticalPartitions = step == 4 ? 1 : 2, VerticalPartitionSpacerSize = 11,
                ExcludedBounds = config.Mode != "hinges" ? [] : step switch {
                    0 => [new Rect(76, 0, 3, 245)], 1 => [new Rect(229, 0, 0, 245)],
                    2 => [new Rect(60, 0, 16, 245), new Rect(188, 0, 8, 245)], 3 => [new Rect(0, 0, 44, 245)],
                    4 => [new Rect(295, 0, 74, 245)], _ => [new Rect(0, 0, 369, 245)] } };
            var strategies = config.Supporting ? ThreePaneAdaptStrategies.Supporting : ThreePaneAdaptStrategies.ListDetail;
            if (config.Mode == "levitated") strategies = strategies with { Primary = new PaneAdaptStrategy.Levitate(RelativePoint.BottomRight, scrim) };
            var role = step == 2 ? Role.Tertiary : step == 4 ? Role.Secondary : Role.Primary;
            layout.Directive = directive;
            layout.Value = ThreePaneScaffoldValue.Calculate(directive, strategies, role);
            if (step == 1) ThreePaneScaffold.SetPreferredWidth(panes[0], 260);
            if (step == 3) layout.ExtraPane = null;
            if (step == 4) layout.ExtraPane = panes[2];
            if (step == 0) host.Mount(wrapper);
            if (step == 6)
                for (var frame = 6; frame < 25; frame++) host.Frame(frame * 16000);
            host.Frame(step == 6 ? 400000 : step * 16000);
            var points = new List<ProbePoint>();
            for (var i = 0; i < panes.Length; i++)
            {
                var id = ((Role)i).ToString();
                var pane = panes[i];
                var visible = pane.Parent is not null && pane.IsEffectivelyVisible && pane.Bounds.Width > 0 && pane.Bounds.Height > 0;
                var fields = new List<Measurement> { Measurement.Flag("placed", visible) };
                if (visible) fields.AddRange(AvaloniaMeasurements.Geometry(pane, host.Window).Where(m => m.Name is "box" or "size"));
                points.Add(new(id.ToLowerInvariant(), "pane", null, fields.ToArray()));
            }
            writer.Submit(host.Snapshot($"step-{step}", $"step-{step}", points.ToArray()));
        }
    }
}
