using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Material3Expressive.Parity;

public sealed record PaneSceneConfig(bool Supporting, bool Rtl);

[ParitySuite("pane-scene")]
public sealed class PaneSceneCases
{
    public static IEnumerable<CaseData<PaneSceneConfig>> Configurations()
    {
        foreach (var supporting in new[] { false, true })
        foreach (var rtl in new[] { false, true })
            yield return new($"{(supporting ? "supporting" : "list-detail")}.{(rtl ? "rtl" : "ltr")}",
                "Scene grouping, placeholder, pane sizes, transitions and fallback", new(supporting, rtl));
    }

    [ParityScenario("entries", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<PaneSceneConfig>();
        await using var host = new AvaloniaHost(writer, 320, 144);
        var display = new PaneSceneHost();
        var strategy = new PaneSceneStrategy(c.Supporting ? PaneSceneLayout.Supporting : PaneSceneLayout.ListDetail)
        {
            Directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 2, HorizontalPartitionSpacerSize = 12 },
            BackBehavior = BackNavigationBehavior.PopUntilContentChange
        };
        var markers = new Control?[5];
        Control Marker(int key, IBrush brush) => markers[key] = new Border { Background = brush };
        PaneSceneEntry Entry(int key, Role role, IBrush brush, string group = "mail") =>
            new(key, () => Marker(key, brush))
            {
                ListDetailPane = new(role, group),
                SupportingPane = new(role == Role.Tertiary ? role : role == Role.Primary ? Role.Secondary : Role.Primary, group),
                DetailPlaceholder = () => Marker(0, new SolidColorBrush(Color.FromRgb(136, 136, 136))),
                PreferredWidth = role == Role.Secondary ? 74 : double.NaN,
                PreferredWidthProportion = role == Role.Tertiary ? .3 : double.NaN
            };
        var list = Entry(1, Role.Secondary, Brushes.Red);
        var detail = Entry(2, Role.Primary, Brushes.Blue);
        var extra = Entry(3, Role.Tertiary, Brushes.Green);
        var foreign = Entry(4, Role.Primary, Brushes.Purple, "other");
        var barrier = new PaneSceneEntry(0, () => new Border());
        PaneSceneEntry[] entries = [barrier, list];
        void Present() => display.Scene = strategy.CalculateScene(entries);
        Present();
        host.Mount(new Border { Child = display, Background = Brushes.White, ClipToBounds = true,
            FlowDirection = c.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight });
        for (var frame = 0; frame <= 115; frame++)
        {
            var time = frame * 16000;
            host.AdvanceTo(time);
            switch (frame)
            {
                case 3: entries = [barrier, list, detail]; Present(); break;
                case 8: entries = [barrier, list, detail, extra]; Present(); break;
                case 46: entries = [barrier, list, detail, foreign, extra]; Present(); break;
                case 50: entries = [barrier, list, detail, foreign]; Present(); break;
                case 56: entries = [barrier, list, detail]; Present(); break;
                case 60: strategy = strategy with { Directive = strategy.Directive with { MaxHorizontalPartitions = 1 } }; Present(); break;
                case 64: strategy = strategy with { ShouldHandleSinglePaneLayout = true }; Present(); break;
                case 68: entries = [barrier, list]; Present(); break;
            }
            host.Frame(time);
            if (frame is not (0 or 3 or 8 or 9 or 11 or 18 or 34 or 45 or 46 or 50 or 56 or 60 or 64 or 68 or 72 or 90 or 115)) continue;
            var scene = display.Scene;
            var points = new List<ProbePoint> { new("scene", "stack", null, [
                Measurement.Numeric("entries", scene?.Entries.Length ?? 0, "count"),
                Measurement.Numeric("previous", scene?.PreviousEntries.Length ?? 0, "count"),
                Measurement.Numeric("lastPrevious", scene?.PreviousEntries.LastOrDefault()?.ContentKey is int key ? key : -1, "key")
            ]) };
            for (var i = 0; i < markers.Length; i++)
                if (markers[i] is { IsEffectivelyVisible: true } marker && marker.IsAttachedToVisualTree() && marker.Bounds.Width > 0)
                    points.Add(new($"entry-{i}", "content", null, AvaloniaMeasurements.Geometry(marker, host.Window)
                        .Where(m => m.Name == "box").ToArray()));
            writer.Submit(host.Snapshot($"frame-{frame}", $"frame-{frame}", points.ToArray()));
        }
    }
}
