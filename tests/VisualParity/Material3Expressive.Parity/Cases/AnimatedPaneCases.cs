using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Material3Expressive.Components;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Material3Expressive.Parity;

public sealed record AnimatedPaneConfig(string Mode, bool Rtl);
[ParitySuite("animated-pane")]
public sealed class AnimatedPaneCases
{
    public static IEnumerable<CaseData<AnimatedPaneConfig>> Configurations()
    {
        foreach (var mode in new[] { "slide", "middle", "modal", "interrupt" })
        foreach (var rtl in new[] { false, true })
            yield return new($"{mode}.{(rtl ? "rtl" : "ltr")}", "Visible panes during forward, reverse and seekable motion", new(mode, rtl));
    }

    [ParityScenario("motion", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<AnimatedPaneConfig>();
        await using var host = new AvaloniaHost(writer, 300, 150);
        var directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = c.Mode == "middle" ? 2 : 1,
            HorizontalPartitionSpacerSize = 12, DefaultPanePreferredWidth = 72, DefaultPanePreferredHeight = 80 };
        var strategies = ThreePaneAdaptStrategies.ListDetail;
        if (c.Mode == "modal") strategies = strategies with { Primary = new PaneAdaptStrategy.Levitate(RelativePoint.Center,
            new Border { Background = new SolidColorBrush(Color.FromArgb(64, 0, 0, 0)) }) };
        var initial = ThreePaneScaffoldValue.Calculate(directive, strategies, (Role[])[Role.Tertiary, Role.Secondary]);
        var target = c.Mode == "middle"
            ? ThreePaneScaffoldValue.Calculate(directive with { MaxHorizontalPartitions = 3 }, strategies, Role.Primary)
            : ThreePaneScaffoldValue.Calculate(directive, strategies, Role.Primary);
        var state = new MutableThreePaneScaffoldState(initial);
        var panes = new[] { new Border { Background = Brushes.Blue }, new Border { Background = Brushes.Red }, new Border { Background = Brushes.Green } };
        var layout = new ListDetailPaneScaffold { Directive = directive, ScaffoldState = state,
            DetailPane = new AnimatedPane { Child = panes[0] }, ListPane = new AnimatedPane { Child = panes[1] }, ExtraPane = new AnimatedPane { Child = panes[2] } };
        host.Mount(new Border { Background = Brushes.White, ClipToBounds = true, Child = layout, FlowDirection = c.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight });
        for (var i = 0; i <= 94; i++)
        {
            var time = i * 16000;
            host.AdvanceTo(time);
            if (i == 3) _ = state.AnimateToAsync(target);
            if (i == 9 && c.Mode == "interrupt") _ = state.AnimateToAsync(initial);
            if (i == 43) _ = state.SeekToAsync(.35f, c.Mode == "interrupt" ? target : initial);
            if (i == 47) _ = state.SeekToAsync(.72f);
            if (i == 52) _ = state.AnimateToAsync();
            host.Frame(time);
            if (i is not (0 or 3 or 4 or 6 or 9 or 12 or 19 or 32 or 41 or 45 or 50 or 54 or 62 or 94)) continue;
            writer.Submit(host.Snapshot($"frame-{i}", $"frame-{i}", [new("motion","scaffold",null,[
                Measurement.Numeric("progress",state.ProgressFraction,"ratio"),
                Measurement.Flag("idle",state.CurrentState == state.TargetState)])]));
        }
    }
}
