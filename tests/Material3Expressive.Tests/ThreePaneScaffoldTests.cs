using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using ComposeAnimation;
using Material3Expressive.Components;
using Xunit;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Material3Expressive.Tests;

public class ThreePaneScaffoldTests
{
    [Fact]
    public void MostRecentDistinctRolesFillFirstAndOnlyTheCurrentDestinationCanLevitate()
    {
        var directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 2 };
        var value = ThreePaneScaffoldValue.Calculate(directive, ThreePaneAdaptStrategies.ListDetail,
            [Role.Primary, Role.Tertiary, Role.Secondary, Role.Secondary]);
        Assert.Equal(PaneAdaptedValue.Hidden, value.Primary);
        Assert.Equal(PaneAdaptedValue.Expanded, value.Secondary);
        Assert.Equal(PaneAdaptedValue.Expanded, value.Tertiary);
        var strategies = ThreePaneAdaptStrategies.ListDetail with { Secondary = new PaneAdaptStrategy.Levitate() };
        value = ThreePaneScaffoldValue.Calculate(directive, strategies, [Role.Primary, Role.Secondary]);
        Assert.IsType<PaneAdaptedValue.Levitated>(value.Secondary);
        Assert.Equal(PaneAdaptedValue.Expanded, value.Primary);
        Assert.Equal(PaneAdaptedValue.Expanded, value.Tertiary);
        value = ThreePaneScaffoldValue.Calculate(directive, strategies, [Role.Secondary, Role.Primary]);
        Assert.Equal(PaneAdaptedValue.Hidden, value.Secondary);
        Assert.Equal(PaneAdaptStrategy.Hide, new PaneAdaptStrategy.Levitate().OnlyIfSinglePane(directive));
    }

    [Fact]
    public void ReflowCanClaimItsAnchorBeforeTheAnchorAppearsInHistory()
    {
        var directive = PaneScaffoldDirective.Default with { MaxVerticalPartitions = 2 };
        var value = ThreePaneScaffoldValue.Calculate(directive, ThreePaneAdaptStrategies.Supporting, Role.Secondary);
        Assert.Equal(PaneAdaptedValue.Expanded, value.Primary);
        Assert.Equal(new PaneAdaptedValue.Reflowed(Role.Primary), value.Secondary);
        Assert.Equal(PaneAdaptedValue.Hidden, value.Tertiary);
        var unavailable = ThreePaneAdaptStrategies.Supporting with { Primary = new PaneAdaptStrategy.Levitate() };
        value = ThreePaneScaffoldValue.Calculate(directive, unavailable, Role.Secondary);
        Assert.Equal(PaneAdaptedValue.Hidden, value.Primary);
        Assert.Equal(PaneAdaptedValue.Hidden, value.Secondary);
        Assert.Equal(PaneAdaptedValue.Expanded, value.Tertiary);
    }

    [AvaloniaFact]
    public void ListDetailGivesSurplusToDetailAndScalesAndTruncatesOnShortage()
    {
        var list = new Border();
        var detail = new Border();
        var extra = new Border();
        var layout = new ListDetailPaneScaffold { ListPane = list, DetailPane = detail, ExtraPane = extra,
            Directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 3, HorizontalPartitionSpacerSize = 10 } };
        ThreePaneScaffold.SetPreferredWidth(list, 80);
        ThreePaneScaffold.SetPreferredWidth(detail, 90);
        ThreePaneScaffold.SetPreferredWidth(extra, 60);
        layout.Measure(new Size(401, 200));
        layout.Arrange(new Rect(0, 0, 401, 200));
        Assert.Equal(new Rect(0, 0, 80, 200), ((Control)list.Parent!).Bounds);
        Assert.Equal(new Rect(90, 0, 241, 200), ((Control)detail.Parent!).Bounds);
        Assert.Equal(new Rect(341, 0, 60, 200), ((Control)extra.Parent!).Bounds);
        layout.Measure(new Size(200, 200));
        layout.Arrange(new Rect(0, 0, 200, 200));
        Assert.Equal(62, list.Bounds.Width);
        Assert.Equal(70, detail.Bounds.Width);
        Assert.Equal(46, extra.Bounds.Width);
        layout.ExtraPane = null;
        Assert.Null(extra.Parent);
        ThreePaneScaffold.SetPreferredWidth(list, double.NaN);
        ThreePaneScaffold.SetPreferredWidthProportion(list, .25);
        layout.Arrange(new Rect(0, 0, 200, 200));
        Assert.Equal(50, list.Bounds.Width);
        Assert.Equal(140, detail.Bounds.Width);
    }

    [AvaloniaTheory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public async Task PlainValueIsComposedOnTheNextFrameAndCoalescesWithinAFrame(int rebuildAfterFrames)
    {
        using var clock = new MotionTestClockScope();
        ThreePaneScaffoldValue For(Role role) => ThreePaneScaffoldValue.Calculate(
            PaneScaffoldDirective.Default, ThreePaneAdaptStrategies.ListDetail, role);
        var detail = new Border();
        var list = new Border();
        var extra = new Border();
        var layout = new ListDetailPaneScaffold
        {
            Value = For(Role.Primary), DetailPane = detail, ListPane = list, ExtraPane = extra
        };
        var window = DialogTests.Show(layout);
        try
        {
            layout.Value = For(Role.Secondary);
            layout.Value = For(Role.Tertiary);
            if (rebuildAfterFrames == 0) await AnimationScope.Get(layout).Diagnostics.EndAsync();
            Frame(detail);
            if (rebuildAfterFrames == 1) await AnimationScope.Get(layout).Diagnostics.EndAsync();
            layout.Value = For(Role.Secondary);
            Frame(extra);
            Frame(list);
            layout.Value = For(Role.Primary);
            Frame(list);
            window.Content = null;
            layout.Value = For(Role.Tertiary);
            window.Content = layout;
            Frame(extra);
            Frame(extra);
        }
        finally { window.Close(); }

        void Frame(Control expected)
        {
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            window.UpdateLayout();
            Assert.Same(expected, Assert.Single(new[] { detail, list, extra }, p => p.IsEffectivelyVisible));
        }
    }

    [AvaloniaFact]
    public void SupportingPanesReflowAndRespectMarginsAgainstTheOutsideOfTheScaffold()
    {
        var main = new Border();
        var supporting = new Border();
        var layout = new SupportingPaneScaffold { MainPane = main, SupportingPane = supporting,
            Directive = PaneScaffoldDirective.Default with { MaxVerticalPartitions = 2, VerticalPartitionSpacerSize = 15 } };
        ThreePaneScaffold.SetPreferredHeight(supporting, 112);
        ThreePaneScaffold.SetPaneMargins(main, new Thickness(10, 8, 7, 20));
        layout.Measure(new Size(200, 200));
        layout.Arrange(new Rect(0, 0, 200, 200));
        Assert.Equal(new Rect(10, 8, 183, 84), ((Control)main.Parent!).Bounds);
        Assert.Equal(new Rect(0, 107, 200, 93), ((Control)supporting.Parent!).Bounds);
        layout.Value = ThreePaneScaffoldValue.Calculate(PaneScaffoldDirective.Default, ThreePaneAdaptStrategies.Supporting, Role.Secondary);
        layout.Arrange(new Rect(0, 0, 200, 200));
        Assert.False(main.IsEffectivelyVisible);
        Assert.True(main.IsVisible);
        Assert.Equal(new Size(200, 200), supporting.Bounds.Size);
    }
}
