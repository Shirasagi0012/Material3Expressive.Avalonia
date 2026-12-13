using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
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
    public void SceneBackSeeksWithoutScaleAndPopsEverySkippedEntryOnEscape()
    {
        using var clock = new MotionTestClockScope();
        var strategy = new PaneSceneStrategy(PaneSceneLayout.ListDetail)
            { ShouldHandleSinglePaneLayout = true, BackBehavior = BackNavigationBehavior.PopUntilContentChange };
        var extra = Entry(3, Role.Tertiary);
        List<PaneSceneEntry> stack = [Entry(1, Role.Secondary), Entry(2, Role.Primary), extra, extra];
        var host = new PaneSceneHost { Scene = strategy.CalculateScene(stack) };
        Assert.False(host.TryUpdateBackProgress(.5f));
        var window = DialogTests.Show(host);
        try
        {
            Assert.False(host.TryCompleteBack());
            host.PopEntryRequested += (_, _) =>
            {
                stack.RemoveAt(stack.Count - 1);
                host.Scene = strategy.CalculateScene(stack);
            };
            var state = host.ScaffoldState!;
            Assert.Contains(host.GetVisualDescendants().OfType<Border>(), b => PaneSceneHost.GetSceneHost(b) == host);
            Assert.True(host.TryUpdateBackProgress(1));
            Assert.Equal(.1f, state.MotionProgress, 5);
            Assert.False(state.IsPredictiveBackInProgress);
            Assert.Equal(4, stack.Count);
            Assert.True(host.TryCancelBackProgress());
            for (var i = 0; i < 80; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); window.UpdateLayout(); }
            Assert.Equal(1, state.MotionProgress);
            Assert.True(host.TryUpdateBackProgress(.5f));
            var key = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape };
            host.RaiseEvent(key);
            Assert.True(key.Handled);
            Assert.Equal(2, stack.Count);
            Assert.Equal(host.Scene!.ScaffoldValue, state.TargetState);
            host.IsEnabled = false;
            Assert.False(host.TryCompleteBack());
            host.IsEnabled = true;
            host.Scene = strategy.CalculateScene([stack[0]]);
            Assert.False(host.TryUpdateBackProgress(0));
            Assert.False(host.TryCompleteBack());
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SceneEffectComposesEnteringContentOnTheFollowingFrameUnlessRemoved(bool remove)
    {
        using var clock = new MotionTestClockScope();
        var strategy = new PaneSceneStrategy(PaneSceneLayout.ListDetail)
        {
            Directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 2 }
        };
        var list = Entry(1, Role.Secondary);
        var detail = Entry(2, Role.Primary);
        var created = 0;
        var extra = Entry(3, Role.Tertiary) with { CreateContent = () => { created++; return new Border(); } };
        var host = new PaneSceneHost { Scene = strategy.CalculateScene([list, detail]) };
        var window = DialogTests.Show(host);
        try
        {
            host.Scene = strategy.CalculateScene([list, detail, extra]);
            Frame();
            Assert.Equal(0, created);
            if (remove) host.Scene = null;
            Frame();
            Assert.Equal(remove ? 0 : 1, created);
        }
        finally { window.Close(); }

        void Frame()
        {
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            window.UpdateLayout();
        }
    }

    [AvaloniaFact]
    public void DetailBoundsStayContinuousWhenCancellingAndRepeatingAPreview()
    {
        using var clock = new MotionTestClockScope();
        var strategy = new PaneSceneStrategy(PaneSceneLayout.ListDetail)
        {
            Directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 2, HorizontalPartitionSpacerSize = 8 },
            BackBehavior = BackNavigationBehavior.PopUntilContentChange
        };
        var list = Entry(1, Role.Secondary) with { PreferredWidth = 80 };
        var detail = Entry(2, Role.Primary) with { PreferredWidth = 80 };
        var extra = Entry(3, Role.Tertiary) with { PreferredWidth = 80 };
        var host = new PaneSceneHost { Scene = strategy.CalculateScene([list, detail, extra, extra]) };
        host.PopEntryRequested += (_, _) => throw new InvalidOperationException("A preview cannot pop an entry.");
        var window = DialogTests.Show(host, height: 144, width: 320);
        try
        {
            var pane = Assert.IsType<ListDetailPaneScaffold>(host.Scaffold).DetailPane!;
            double Left() => pane.TranslatePoint(default, host)!.Value.X;
            void Frame()
            {
                clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
                window.UpdateLayout();
            }

            Assert.Equal(0, Left());
            Assert.True(host.TryUpdateBackProgress(1));
            Frame();
            var visible = Left();
            Assert.InRange(visible, 1, 87);
            Assert.True(host.TryCancelBackProgress());
            Frame();
            Frame();
            Assert.Equal(visible, Left());
            for (var i = 0; i < 60; i++) Frame();
            Assert.Equal(0, Left());
            Assert.True(host.TryUpdateBackProgress(0));
            Frame();
            Assert.Equal(0, Left());
            Assert.Equal(232, pane.Bounds.Width);
        }
        finally { window.Close(); }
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
