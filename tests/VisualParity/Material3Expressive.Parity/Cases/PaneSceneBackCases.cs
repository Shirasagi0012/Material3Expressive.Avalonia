using Avalonia.Controls;
using Avalonia.Media;
using Material3Expressive.Components;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Material3Expressive.Parity;

public sealed record PaneSceneBackConfig(int Partitions, bool Supporting);

[ParitySuite("pane-scene-back")]
public sealed class PaneSceneBackCases
{
    public static IEnumerable<CaseData<PaneSceneBackConfig>> Configurations()
    {
        foreach (var partitions in new[] { 1, 2, 3 })
        foreach (var supporting in new[] { false, true })
            yield return new($"{(supporting ? "supporting" : "list-detail")}.{partitions}", "Scene back progress, reversal and multi-entry completion", new(partitions, supporting));
    }

    [ParityScenario("gesture", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<PaneSceneBackConfig>();
        await using var host = new AvaloniaHost(writer, 320, 144);
        var display = new PaneSceneHost();
        var strategy = new PaneSceneStrategy(c.Supporting ? PaneSceneLayout.Supporting : PaneSceneLayout.ListDetail)
        {
            Directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = c.Partitions, HorizontalPartitionSpacerSize = 8 },
            ShouldHandleSinglePaneLayout = true, BackBehavior = BackNavigationBehavior.PopUntilContentChange
        };
        PaneSceneEntry Entry(int id, Role role, IBrush brush) => new(id, () => new Border { Background = brush })
        { ListDetailPane = new(role), SupportingPane = new(role), PreferredWidth = 80 };
        var extra = Entry(3, Role.Tertiary, Brushes.Green);
        List<PaneSceneEntry> stack = [Entry(1, Role.Secondary, Brushes.Red), Entry(2, Role.Primary, Brushes.Blue), extra, extra];
        var pops = 0;
        display.PopEntryRequested += (_, _) =>
        {
            pops++;
            stack.RemoveAt(stack.Count - 1);
            display.Scene = strategy.CalculateScene(stack);
        };
        display.Scene = strategy.CalculateScene(stack);
        host.Mount(new Border { Child = display, Background = Brushes.White, ClipToBounds = true });
        for (var frame = 0; frame <= 100; frame++)
        {
            var time = frame * 16000L;
            host.AdvanceTo(time);
            switch (frame)
            {
                case 3: case 50: display.TryUpdateBackProgress(0); break;
                case 6: display.TryUpdateBackProgress(.25f); break;
                case 9: display.TryUpdateBackProgress(1); break;
                case 12: display.TryCancelBackProgress(); break;
                case 53: display.TryUpdateBackProgress(.5f); break;
                case 56: display.TryCompleteBack(); break;
            }
            host.Frame(time);
            if (frame is not (0 or 4 or 7 or 10 or 13 or 18 or 49 or 51 or 54 or 57 or 65 or 100)) continue;
            var state = display.ScaffoldState!;
            writer.Submit(host.Snapshot($"frame-{frame}", $"frame-{frame}", [new("scene", "back", null, [
                Measurement.Numeric("stack", stack.Count, "count"), Measurement.Numeric("pops", pops, "count"),
                Measurement.Numeric("motion", state.MotionProgress, "fraction")
            ])]));
        }
    }
}
