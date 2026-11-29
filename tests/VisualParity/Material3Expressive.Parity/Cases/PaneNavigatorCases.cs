using Avalonia.Controls;
using Avalonia.Media;
using Material3Expressive.Components;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Material3Expressive.Parity;

public sealed record PaneNavConfig(string Behavior, bool TwoPanes, bool HistoryAware, bool Resize);
[ParitySuite("pane-navigator")]
public sealed class PaneNavigatorCases
{
    public static IEnumerable<CaseData<PaneNavConfig>> Configurations()
    {
        foreach (var behavior in Enum.GetValues<BackNavigationBehavior>())
            yield return new(behavior.ToString().ToLowerInvariant(), "Navigate duplicate keys and roles, preview, cancel and pop", new(behavior.ToString(), false, true, false));
        yield return new("two-aware", "Two-pane role history", new("PopUntilScaffoldValueChange", true, true, false));
        yield return new("two-latest", "Two panes with current destination only", new("PopUntilScaffoldValueChange", true, false, false));
        yield return new("resize", "Synchronize scaffold state after directive changes", new("PopLatest", false, true, true));
    }

    [ParityScenario("history", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<PaneNavConfig>();
        var behavior = Enum.Parse<BackNavigationBehavior>(config.Behavior);
        await using var host = new AvaloniaHost(writer, 306, 140);
        var directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = config.TwoPanes ? 2 : 1, HorizontalPartitionSpacerSize = 10 };
        var nav = new ThreePaneScaffoldNavigator<string>(directive, ThreePaneAdaptStrategies.ListDetail, [new(Role.Secondary)], config.HistoryAware);
        var layout = new ListDetailPaneScaffold { Directive = directive, ScaffoldState = nav.ScaffoldState,
            ListPane = new Border { Background = Brushes.Red }, DetailPane = new Border { Background = Brushes.Blue }, ExtraPane = new Border { Background = Brushes.Green } };
        host.Mount(new Border { Background = Brushes.White, Child = layout });
        int Mask(ThreePaneScaffoldValue v) => Enum.GetValues<Role>().Sum(r => v[r] == PaneAdaptedValue.Expanded ? 1 << (int)r : 0);
        for (var frame = 0; frame <= 108; frame++)
        {
            var time = frame * 16000;
            host.AdvanceTo(time);
            switch (frame)
            {
                case 4: _ = nav.NavigateToAsync(Role.Primary, "A"); break;
                case 10: _ = nav.NavigateToAsync(Role.Tertiary, "A"); break;
                case 16: _ = nav.NavigateToAsync(Role.Primary, "B"); break;
                case 22: _ = nav.NavigateToAsync(Role.Primary, "C"); break;
                case 28: _ = nav.NavigateToAsync(Role.Primary, "C"); break;
                case 36: _ = nav.SeekBackAsync(.24f, behavior); break;
                case 42: _ = nav.SeekBackAsync(.78f, behavior); break;
                case 48: _ = nav.SeekBackAsync(0, behavior); break;
                case 74: _ = nav.NavigateBackAsync(behavior); break;
                case 85 when config.Resize: layout.Directive = nav.ScaffoldDirective = directive with { MaxHorizontalPartitions = 2 }; break;
                case 92: _ = nav.NavigateBackAsync(behavior); break;
            }
            host.Frame(time);
            if (frame is not (0 or 7 or 13 or 19 or 25 or 33 or 38 or 44 or 49 or 55 or 72 or 80 or 89 or 99 or 108)) continue;
            var state = nav.ScaffoldState;
            writer.Submit(host.Snapshot($"frame-{frame}", $"frame-{frame}", [new("navigator","navigation",null,[
                Measurement.Numeric("pane", (int?)nav.CurrentDestination?.Pane ?? -1,"index"),
                Measurement.Numeric("key", nav.CurrentDestination?.ContentKey is { } key ? key[0] - 'A' : -1,"index"),
                Measurement.Numeric("layout",Mask(nav.ScaffoldValue),"mask"), Measurement.Numeric("peek",Mask(nav.PeekPreviousScaffoldValue(behavior)),"mask"),
                Measurement.Numeric("current",Mask(state.CurrentState),"mask"), Measurement.Numeric("target",Mask(state.TargetState),"mask"),
                Measurement.Numeric("fraction",state.ProgressFraction,"ratio"), Measurement.Flag("predictive",state.IsPredictiveBackInProgress),
                Measurement.Flag("canBack",nav.CanNavigateBack(behavior))])]));
        }
    }
}
