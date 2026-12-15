using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Components;
using Xunit;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Material3Expressive.Tests;

public class AnimatedPaneTests
{
    [AvaloniaFact]
    public async Task PaneShapeClipsContentAndFollowsTheLevitatedShadowWithoutChangingLayout()
    {
        using var clock = new MotionTestClockScope();
        var shape = new CutCornerShape(16);
        var detail = new AnimatedPane { Shape = shape, Child = new Border() };
        var open = new ThreePaneScaffoldValue(new PaneAdaptedValue.Levitated(RelativePoint.Center),
            PaneAdaptedValue.Expanded, PaneAdaptedValue.Hidden);
        var state = new MutableThreePaneScaffoldState(open);
        var layout = new ListDetailPaneScaffold
        {
            DetailPane = detail, ListPane = new Border(), ScaffoldState = state,
            Directive = PaneScaffoldDirective.Default with { DefaultPanePreferredWidth = 120, DefaultPanePreferredHeight = 80 }
        };
        var window = DialogTests.Show(layout);
        try
        {
            var surface = detail.GetVisualChildren().OfType<MaterialSurface>().Single();
            Assert.Equal(15, surface.ShadowElevation);
            Assert.False(surface.ContainerGeometry!.FillContains(new(1, 1)));
            var bounds = detail.Bounds;
            detail.Shape = new RoundedCornerShape(12);
            window.UpdateLayout();
            Assert.Equal(bounds, detail.Bounds);
            Assert.Equal(new CornerRadius(12), surface.EffectiveCornerRadius);

            await state.SnapToAsync(open with { Primary = PaneAdaptedValue.Expanded, Secondary = PaneAdaptedValue.Hidden });
            window.UpdateLayout();
            Assert.Equal(0, surface.ShadowElevation);
            Assert.Equal(new CornerRadius(12), surface.EffectiveCornerRadius);
            detail.Shape = null;
            Assert.Equal(default, surface.EffectiveCornerRadius);
        }
        finally { window.Close(); }
    }

    [Fact]
    public void MotionUsesPhysicalNeighboursAndDistinguishesModalFromOrdinaryChanges()
    {
        Role[] order = [Role.Secondary, Role.Primary, Role.Tertiary];
        var shown = PaneAdaptedValue.Expanded;
        var hidden = PaneAdaptedValue.Hidden;
        var two = new ThreePaneScaffoldValue(hidden, shown, shown);
        var three = new ThreePaneScaffoldValue(shown, shown, shown);
        Assert.Equal(PaneMotion.EnterWithExpand, PaneMotions.Calculate(two, three, order)[0]);
        Assert.Equal(PaneMotion.ExitWithShrink, PaneMotions.Calculate(three, two, order)[0]);
        var single = new ThreePaneScaffoldValue(hidden, shown, hidden);
        var next = new ThreePaneScaffoldValue(shown, hidden, hidden);
        Assert.Equal(PaneMotion.EnterFromRight, PaneMotions.Calculate(single, next, order)[0]);
        Assert.Equal(PaneMotion.EnterFromLeft, PaneMotions.Calculate(single, next, order.Reverse().ToArray())[0]);
        var modal = single with { Primary = new PaneAdaptedValue.Levitated(Avalonia.RelativePoint.Center) };
        Assert.Equal(PaneMotion.EnterAsModal, PaneMotions.Calculate(single, modal, order)[0]);
        Assert.Equal(PaneMotion.ExitAsModal, PaneMotions.Calculate(modal, single, order)[0]);
    }

    [AvaloniaFact]
    public async Task TabSkipsCoveredPaneAndReachesItAgainAfterDismissal()
    {
        using var clock = new MotionTestClockScope();
        var before = new Button { Content = "Before" };
        var background = new Button { Content = "Message" };
        var overlay = new Button { Content = "Close" };
        var after = new Button { Content = "After" };
        var open = new ThreePaneScaffoldValue(PaneAdaptedValue.Expanded,
            new PaneAdaptedValue.Levitated(Avalonia.RelativePoint.Center, new Border()), PaneAdaptedValue.Hidden);
        var state = new MutableThreePaneScaffoldState(open);
        var panes = new ListDetailPaneScaffold
        {
            Height = 100, ScaffoldState = state,
            DetailPane = new AnimatedPane { Child = background }, ListPane = new AnimatedPane { Child = overlay }
        };
        var window = DialogTests.Show(new StackPanel { Children = { before, panes, after } });
        try
        {
            Assert.True(before.Focus());
            Assert.False(background.Focus());
            Tab();
            Assert.True(overlay.IsFocused);
            Tab();
            Assert.True(after.IsFocused);
            Tab(RawInputModifiers.Shift);
            Assert.True(overlay.IsFocused);
            Tab(RawInputModifiers.Shift);
            Assert.True(before.IsFocused);
            await state.SnapToAsync(open with { Secondary = PaneAdaptedValue.Hidden });
            window.UpdateLayout();
            Tab();
            Assert.True(background.IsFocused);
        }
        finally { window.Close(); }

        void Tab(RawInputModifiers modifiers = RawInputModifiers.None)
        {
            window.KeyPress(Key.Tab, modifiers, PhysicalKey.Tab, "\t");
            window.KeyRelease(Key.Tab, modifiers, PhysicalKey.Tab, "\t");
        }
    }

    [AvaloniaFact]
    public async Task LevitatedPaneClipsContentInsideTheUnclippedShadow()
    {
        using var clock = new MotionTestClockScope();
        var closed = new ThreePaneScaffoldValue(PaneAdaptedValue.Hidden, PaneAdaptedValue.Expanded, PaneAdaptedValue.Hidden);
        var open = closed with { Primary = new PaneAdaptedValue.Levitated(Avalonia.RelativePoint.Center) };
        var state = new MutableThreePaneScaffoldState(closed);
        var overlay = new AnimatedPane { Shape = new RoundedCornerShape(12), Child = new Border() };
        var layout = new ListDetailPaneScaffold { ScaffoldState = state, ListPane = new Border(), DetailPane = overlay };
        var window = DialogTests.Show(layout);
        try
        {
            await state.SeekToAsync(.2f, open);
            window.UpdateLayout();
            var surface = Assert.Single(overlay.GetVisualChildren().OfType<MaterialSurface>());
            Assert.False(overlay.ClipToBounds);
            Assert.Equal(15, surface.ShadowElevation);
            var contentClip = Assert.IsType<Border>(overlay.Visibility.GetVisualParent());
            Assert.True(contentClip.ClipToBounds);
            Assert.Equal(new Avalonia.CornerRadius(12), contentClip.CornerRadius);
            Assert.NotNull(overlay.Visibility.Clip);
            Assert.Null(overlay.Clip);

            await state.SnapToAsync(open);
            var cut = new CutCornerShape(8);
            overlay.Shape = cut;
            window.UpdateLayout();
            var first = Assert.IsType<Avalonia.Media.PathGeometry>(overlay.Visibility.Clip);
            Assert.Same(surface.ContainerGeometry, first);
            cut.TopStart = new(.75, Avalonia.RelativeUnit.Relative);
            var changed = Assert.IsType<Avalonia.Media.PathGeometry>(overlay.Visibility.Clip);
            Assert.NotSame(first, changed);
            Assert.Same(surface.ContainerGeometry, changed);
            overlay.Shape = null;
            Assert.Null(overlay.Visibility.Clip);
            overlay.Shape = cut;
            Assert.Same(surface.ContainerGeometry, overlay.Visibility.Clip);
            await state.SeekToAsync(.2f, closed);
            window.UpdateLayout();
            Assert.Equal(0, surface.ShadowElevation);
            Assert.Null(overlay.Visibility.Clip);
            Assert.True(overlay.Visibility.IsContentPresent);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task FirstSeekMeasuresBothPanesBeforeSamplingTheTimeline()
    {
        using var clock = new MotionTestClockScope();
        var directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 1 };
        var strategies = ThreePaneAdaptStrategies.ListDetail;
        var list = ThreePaneScaffoldValue.Calculate(directive, strategies, Role.Secondary);
        var detail = ThreePaneScaffoldValue.Calculate(directive, strategies, Role.Primary);
        var state = new MutableThreePaneScaffoldState(list);
        var incoming = new AnimatedPane { Child = new Border() };
        var outgoing = new AnimatedPane { Child = new Border() };
        var window = DialogTests.Show(new ListDetailPaneScaffold
        {
            Directive = directive, ScaffoldState = state, ListPane = outgoing, DetailPane = incoming
        }, width: 300);
        try
        {
            await state.SeekToAsync(.35f, detail);
            var beforeLayout = state.Transition.TotalDuration;
            window.UpdateLayout();
            // Equal-width incoming and outgoing slides start together. Layout cannot
            // charge 35% of the first slide again as a delay on the second one.
            Assert.Equal(beforeLayout, state.Transition.TotalDuration);
            var first = Assert.Single(incoming.Visibility.Scope!.Transition.Animations);
            var second = Assert.Single(outgoing.Visibility.Scope!.Transition.Animations);
            Assert.Equal(first.Duration, second.Duration);
            Assert.True(beforeLayout > TimeSpan.Zero);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void PaneBoundsFollowTheScaffoldFractionAndForgetThePreviousRole()
    {
        var pane = new AnimatedPane
        {
            BoundsAnimationSpec = new TweenSpec<Rect>(TimeSpan.FromMilliseconds(200), easing: new LinearEasing())
        };
        var start = new PixelRect(-9, -5, 21, 19);
        var target = new PixelRect(20, 10, 60, 30);
        pane.ConfigureMotion(PaneMotion.AnimateBounds, 0, 1);
        Assert.Equal(start, pane.Approach(start, 1));
        // The two horizontal edges round independently to 6 and 46.
        Assert.Equal(new PixelRect(6, 3, 40, 24), pane.Approach(target, .5f));
        var moved = new PixelRect(40, 30, 60, 30);
        Assert.Equal(new PixelRect(6, 3, 21, 19), pane.Approach(moved, 0));

        pane.Connect(null, Role.Secondary);
        Assert.Equal(target, pane.Approach(target, .25f));
        pane.ConfigureMotion(PaneMotion.EnterFromLeft, -20, 1);
        Assert.Equal(start, pane.Approach(start, .25f));
    }

    [AvaloniaFact]
    public void PaneWithAnUnchangedDestinationStillFollowsItsCustomKeyframe()
    {
        var path = new KeyframesSpecConfig<Rect> { Duration = TimeSpan.FromMilliseconds(200) };
        path.At(100, new Rect(47.5, 11.5, 20, 18));
        var pane = new AnimatedPane { BoundsAnimationSpec = new KeyframesSpec<Rect>(path) };
        var target = new PixelRect(0, 0, 100, 80);
        pane.ConfigureMotion(PaneMotion.AnimateBounds, 0, 1);

        Assert.Equal(target, pane.Approach(target, 1));
        Assert.Equal(new PixelRect(48, 12, 20, 18), pane.Approach(target, .5f));
        Assert.Equal(target, pane.Approach(target, 1));
    }

    [AvaloniaFact]
    public async Task EnteringMiddlePaneAndShrinkingNeighbourCanSeekAndFinish()
    {
        using var clock = new MotionTestClockScope();
        var a = PaneAdaptedValue.Expanded;
        var two = new ThreePaneScaffoldValue(PaneAdaptedValue.Hidden, a, a);
        var three = new ThreePaneScaffoldValue(a, a, a);
        var state = new MutableThreePaneScaffoldState(two);
        var detail = new AnimatedPane { Child = new Border() };
        var list = new AnimatedPane { Child = new Border() };
        var layout = new ListDetailPaneScaffold { ScaffoldState = state, ListPane = list,
            DetailPane = detail, ExtraPane = new AnimatedPane { Child = new Border() },
            Directive = PaneScaffoldDirective.Default with { DefaultPanePreferredWidth = 72, HorizontalPartitionSpacerSize = 12 } };
        var window = DialogTests.Show(layout, width: 300);
        try
        {
            var initial = list.Bounds.Width;
            await state.SeekToAsync(.24f, three);
            window.UpdateLayout();
            Assert.True(detail.Visibility.IsContentPresent);
            Assert.Equal(PaneMotion.EnterWithExpand, detail.Motion);
            Assert.InRange(list.Bounds.Width, 72, initial - 1);
            var completing = state.AnimateToAsync();
            for (var i = 0; i < 60; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); window.UpdateLayout(); }
            await completing;
            Assert.Equal(three, state.CurrentState);
            Assert.Equal(72, list.Bounds.Width);
            Assert.Equal(132, detail.Bounds.Width);
            await state.SnapToAsync(two);
            window.UpdateLayout();
            Assert.False(detail.IsEffectivelyVisible);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ValueDrivenScaffoldRetainsExitingContentUntilTheLastFrame(bool move)
    {
        using var clock = new MotionTestClockScope();
        var list = new AnimatedPane { Child = new Border() };
        var detail = new AnimatedPane { Child = new Border() };
        var initial = ThreePaneScaffoldValue.Calculate(PaneScaffoldDirective.Default, ThreePaneAdaptStrategies.ListDetail, Role.Secondary);
        var layout = new ListDetailPaneScaffold { ListPane = list, DetailPane = detail, Value = initial };
        if (move) layout.Height = 300; // Match the window inside the move helper's vertical stack.
        var window = move ? clock.ShowAfterMove(layout) : DialogTests.Show(layout);
        try
        {
            layout.Value = ThreePaneScaffoldValue.Calculate(layout.Directive, ThreePaneAdaptStrategies.ListDetail, Role.Primary);
            for (var i = 0; i < 4; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); window.UpdateLayout(); }
            Assert.True(list.Visibility.IsContentPresent);
            Assert.True(detail.Visibility.IsContentPresent);
            for (var i = 0; i < 60; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); window.UpdateLayout(); }
            Assert.False(list.Visibility.IsContentPresent);
            Assert.True(detail.IsEffectivelyVisible);
        }
        finally { window.Close(); }
    }
}
