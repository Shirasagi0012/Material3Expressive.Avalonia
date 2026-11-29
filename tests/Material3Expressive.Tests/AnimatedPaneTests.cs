using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Material3Expressive.Components;
using Xunit;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Material3Expressive.Tests;

public class AnimatedPaneTests
{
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

    [AvaloniaFact]
    public void ValueDrivenScaffoldRetainsExitingContentUntilTheLastFrame()
    {
        using var clock = new MotionTestClockScope();
        var list = new AnimatedPane { Child = new Border() };
        var detail = new AnimatedPane { Child = new Border() };
        var initial = ThreePaneScaffoldValue.Calculate(PaneScaffoldDirective.Default, ThreePaneAdaptStrategies.ListDetail, Role.Secondary);
        var layout = new ListDetailPaneScaffold { ListPane = list, DetailPane = detail, Value = initial };
        var window = DialogTests.Show(layout);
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
