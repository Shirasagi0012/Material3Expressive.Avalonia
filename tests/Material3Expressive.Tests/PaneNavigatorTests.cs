using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Material3Expressive.Components;
using Xunit;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Material3Expressive.Tests;

public class PaneNavigatorTests
{
    [Fact]
    public async Task ReconfigurationSnapsOnlyWhenTheNewLayoutDiffersFromTheTransitionTarget()
    {
        var token = TestContext.Current.CancellationToken;
        var nav = ThreePaneScaffoldNavigator<string>.ListDetail();
        var state = nav.ScaffoldState;
        var list = nav.ScaffoldValue;
        await nav.NavigateToAsync(Role.Primary, "A", token);
        var history = nav.Save();

        await state.SnapToAsync(list, token);
        await state.SeekToAsync(.4f, nav.ScaffoldValue, cancellationToken: token);
        nav.ScaffoldDirective = nav.ScaffoldDirective with { DefaultPanePreferredWidth = 280 };
        Assert.Equal(list, state.CurrentState);
        Assert.Equal(.4f, state.ProgressFraction);

        nav.AdaptStrategies = nav.AdaptStrategies with { Primary = new PaneAdaptStrategy.Levitate() };
        Assert.IsType<PaneAdaptedValue.Levitated>(state.CurrentState.Primary);
        Assert.Equal(nav.ScaffoldValue, state.CurrentState);
        Assert.Equal(nav.ScaffoldValue, state.TargetState);
        Assert.Equal(0, state.ProgressFraction);
        Assert.Equal(history, nav.Save());
    }

    [Theory]
    [InlineData(BackNavigationBehavior.PopLatest, 4)]
    [InlineData(BackNavigationBehavior.PopUntilCurrentDestinationChange, 2)]
    [InlineData(BackNavigationBehavior.PopUntilScaffoldValueChange, 2)]
    [InlineData(BackNavigationBehavior.PopUntilContentChange, 3)]
    public async Task BackUsesMatchingHistoryPrefix(BackNavigationBehavior behavior, int remaining)
    {
        ThreePaneScaffoldDestinationItem<string>[] history = [new(Role.Secondary), new(Role.Tertiary, "A"),
            new(Role.Primary, "B"), new(Role.Primary, "C"), new(Role.Primary, "C")];
        var nav = new ThreePaneScaffoldNavigator<string>(PaneScaffoldDirective.Default, ThreePaneAdaptStrategies.ListDetail, history);
        var expected = nav.PeekPreviousScaffoldValue(behavior);
        Assert.True(nav.CanNavigateBack(behavior));
        Assert.True(await nav.NavigateBackAsync(behavior, TestContext.Current.CancellationToken));
        Assert.Equal(history.Take(remaining), nav.Save());
        Assert.Equal(expected, nav.ScaffoldState.CurrentState);
        var saved = nav.Save();
        await nav.NavigateToAsync(Role.Primary, "D", TestContext.Current.CancellationToken);
        Assert.Equal(remaining, saved.Length);
    }

    [Fact]
    public async Task FailedContentPopClearsHistoryAndReconfigurationSynchronizesTarget()
    {
        var nav = ThreePaneScaffoldNavigator<int?>.Supporting();
        Assert.False(await nav.NavigateBackAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Null(nav.CurrentDestination);
        await nav.NavigateToAsync(Role.Tertiary, 1, TestContext.Current.CancellationToken);
        await nav.NavigateToAsync(Role.Secondary, 2, TestContext.Current.CancellationToken);
        nav.ScaffoldDirective = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 2 };
        Assert.Equal(PaneAdaptedValue.Expanded, nav.ScaffoldState.CurrentState.Tertiary);
        nav.IsDestinationHistoryAware = false;
        Assert.Equal(PaneAdaptedValue.Hidden, nav.ScaffoldState.CurrentState.Tertiary);
        Assert.Equal(PaneAdaptedValue.Expanded, nav.ScaffoldState.CurrentState.Primary);
        Assert.Equal(nav.ScaffoldValue, nav.ScaffoldState.TargetState);
        Assert.Equal(2, nav.CurrentDestination!.ContentKey);
    }

    [AvaloniaFact]
    public async Task PredictivePreviewKeepsHistoryAndCancellationReturnsToCurrentDestination()
    {
        using var clock = new MotionTestClockScope();
        var nav = ThreePaneScaffoldNavigator<string>.ListDetail();
        var list = new Border();
        var detail = new Border();
        var layout = new ListDetailPaneScaffold { ScaffoldState = nav.ScaffoldState, ListPane = list, DetailPane = detail };
        var window = DialogTests.Show(layout);
        try
        {
            await nav.NavigateToAsync(Role.Primary, "A");
            await nav.SeekBackAsync(.65f);
            window.UpdateLayout();
            Assert.True(nav.ScaffoldState.IsPredictiveBackInProgress);
            Assert.Equal(.65f, nav.ScaffoldState.ProgressFraction);
            Assert.Equal(Role.Primary, nav.CurrentDestination!.Pane);
            Assert.True(list.IsEffectivelyVisible);
            Assert.False(detail.IsEffectivelyVisible);
            await nav.SeekBackAsync(0);
            window.UpdateLayout();
            Assert.False(nav.ScaffoldState.IsPredictiveBackInProgress);
            Assert.True(detail.IsEffectivelyVisible);
            Assert.Equal(2, nav.Save().Length);
            for (var i = 0; i < 60; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        }
        finally { window.Close(); }
    }
}
