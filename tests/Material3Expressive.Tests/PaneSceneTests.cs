using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using ComposeAnimation.Runtime;
using Material3Expressive.Components;
using Xunit;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Material3Expressive.Tests;

public class PaneSceneTests
{
    private static PaneSceneEntry Entry(int id, Role role, string group = "work") =>
        new(id, () => new Border()) { ListDetailPane = new(role, group), SupportingPane = new(role, group) };

    [Fact]
    public void GroupSelectionSkipsOtherKeysStopsAtUnmarkedContentAndSnapshotsTheBackStack()
    {
        var strategy = new PaneSceneStrategy(PaneSceneLayout.ListDetail) { ShouldHandleSinglePaneLayout = true };
        var barrier = new PaneSceneEntry(-1, () => new Border());
        var list = Entry(1, Role.Secondary);
        var foreign = Entry(2, Role.Primary, "personal");
        var detail = Entry(3, Role.Primary);
        var stack = new List<PaneSceneEntry> { Entry(99, Role.Tertiary), barrier, list, foreign, detail };
        var scene = strategy.CalculateScene(stack)!;
        Assert.Equal([list, detail], scene.Entries);
        Assert.Equal(stack.Take(4), scene.PreviousEntries);
        Assert.Null(scene.PreviousScaffoldValue);
        Assert.Equal(1, scene.PopCount);
        stack.Clear();
        Assert.Same(list, scene.GetEntry(Role.Secondary));
        Assert.Equal(4, scene.PreviousEntries.Length);
        Assert.Null(strategy.CalculateScene([list, barrier]));
        Assert.Null(strategy.CalculateScene([]));
    }

    [Theory]
    [InlineData(BackNavigationBehavior.PopLatest, 3)]
    [InlineData(BackNavigationBehavior.PopUntilScaffoldValueChange, 1)]
    [InlineData(BackNavigationBehavior.PopUntilCurrentDestinationChange, 1)]
    [InlineData(BackNavigationBehavior.PopUntilContentChange, 2)]
    public void BackPoliciesUseEntryKeysAndRoles(BackNavigationBehavior behavior, int previousCount)
    {
        var strategy = new PaneSceneStrategy(PaneSceneLayout.ListDetail) { ShouldHandleSinglePaneLayout = true, BackBehavior = behavior };
        var scene = strategy.CalculateScene([Entry(1, Role.Secondary), Entry(2, Role.Primary),
            Entry(3, Role.Primary), Entry(3, Role.Primary)])!;
        Assert.Equal(previousCount, scene.PreviousEntries.Length);
        Assert.NotNull(scene.PreviousScaffoldValue);
        Assert.Equal(4 - previousCount, scene.PopCount);
    }

    [Fact]
    public void SinglePaneFallbackCountsReflowedPanesAndCanBeEnabledPerStrategy()
    {
        var entry = Entry(1, Role.Secondary);
        var strategy = new PaneSceneStrategy(PaneSceneLayout.Supporting);
        Assert.Null(strategy.CalculateScene([entry]));
        Assert.NotNull((strategy with { ShouldHandleSinglePaneLayout = true }).CalculateScene([entry]));
        var tabletop = strategy with { Directive = strategy.Directive with { MaxVerticalPartitions = 2 } };
        Assert.IsType<PaneAdaptedValue.Reflowed>(tabletop.CalculateScene([entry])!.ScaffoldValue.Secondary);
        Assert.Null(tabletop.CalculateScene([entry with { SupportingPane = null }]));
    }

    [AvaloniaFact]
    public void DetailPlaceholderAndBoundsUseTheSpecifiedListEntriesAndControlIdentitySurvivesRecalculation()
    {
        using var clock = new MotionTestClockScope();
        var strategy = new PaneSceneStrategy(PaneSceneLayout.ListDetail)
            { Directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 2 } };
        var first = Entry(1, Role.Secondary) with { DetailPlaceholder = () => new Border { Name = "FirstPlaceholder" } };
        var last = Entry(2, Role.Secondary) with { DetailPlaceholder = () => new Border { Name = "LastPlaceholder" },
            PreferredWidth = 80, BoundsAnimationSpec = new TweenSpec<Rect>() };
        var created = 0;
        var detail = Entry(3, Role.Primary) with { CreateContent = () => { created++; return new Border { Name = "Detail" }; },
            BoundsAnimationSpec = new SpringSpec<Rect>() };
        var host = new PaneSceneHost { Scene = strategy.CalculateScene([first, last]) };
        var window = DialogTests.Show(host);
        try
        {
            var layout = Assert.IsType<ListDetailPaneScaffold>(host.Scaffold);
            var pane = Assert.IsType<AnimatedPane>(layout.DetailPane);
            Assert.Contains(pane.GetVisualDescendants().OfType<Border>(), b => b.Name == "FirstPlaceholder");
            Assert.Same(last.BoundsAnimationSpec, pane.BoundsAnimationSpec);
            host.Scene = strategy.CalculateScene([first, last, detail]);
            window.UpdateLayout();
            Assert.Single(pane.GetVisualDescendants().OfType<Border>(), b => b.Name == "Detail");
            Assert.Same(last.BoundsAnimationSpec, pane.BoundsAnimationSpec);
            host.Scene = strategy.CalculateScene([last, detail]);
            Assert.Same(layout, host.Scaffold);
            Assert.Same(pane, layout.DetailPane);
            Assert.Equal(1, created);
            host.Scene = null;
            Assert.Null(host.Scaffold);
        }
        finally { window.Close(); }
    }
}
