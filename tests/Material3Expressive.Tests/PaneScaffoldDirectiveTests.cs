using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class PaneScaffoldDirectiveTests
{
    [Theory]
    [InlineData(599.75, WindowWidthSizeClass.Compact, 1, 360)]
    [InlineData(600, WindowWidthSizeClass.Medium, 1, 360)]
    [InlineData(840, WindowWidthSizeClass.Expanded, 2, 360)]
    [InlineData(1199.75, WindowWidthSizeClass.Expanded, 2, 360)]
    [InlineData(1200, WindowWidthSizeClass.Large, 3, 412)]
    [InlineData(1599.75, WindowWidthSizeClass.Large, 3, 412)]
    [InlineData(1600, WindowWidthSizeClass.ExtraLarge, 3, 412)]
    public void UsesInclusiveV2BreakpointsWithoutChangingLegacyDefaults(double width, WindowWidthSizeClass expectedClass,
        int partitions, double preferred)
    {
        var size = new Size(width, 900);
        var info = WindowAdaptiveInfo.CalculateFromSize(size);
        Assert.Equal(WindowPosture.Flat, info.WindowPosture);
        Assert.Equal(expectedClass, info.WindowSizeClass.WidthSizeClass);
        var directive = PaneScaffoldDirective.Calculate(info);
        Assert.Equal(partitions, directive.MaxHorizontalPartitions);
        Assert.Equal(partitions > 1 ? 24 : 0, directive.HorizontalPartitionSpacerSize);
        Assert.Equal(partitions == 1 ? 2 : 1, directive.MaxVerticalPartitions);
        Assert.Equal(preferred, directive.DefaultPanePreferredWidth);
        Assert.Equal(420, directive.DefaultPanePreferredHeight);
        Assert.Equal(WindowSizeClass.CalculateFromSize(size), WindowAdaptiveInfo.CalculateFromSize(size, supportLargeWidths: false).WindowSizeClass);
        if (width >= 840) Assert.Equal(WindowWidthSizeClass.Expanded, WindowSizeClass.CalculateFromSize(size).WidthSizeClass);
    }

    [Theory]
    [InlineData(false, 1, 0)]
    [InlineData(true, 2, 24)]
    public void DenseMediumResetsOnlyTheNonTabletopVerticalPartition(bool tabletop, int vertical, int gap)
    {
        var info = WindowAdaptiveInfo.CalculateFromSize(new Size(600, 900), new WindowPosture(tabletop));
        var dense = PaneScaffoldDirective.CalculateWithTwoPanesOnMediumWidth(info);
        Assert.Equal(2, dense.MaxHorizontalPartitions);
        Assert.Equal(24, dense.HorizontalPartitionSpacerSize);
        Assert.Equal(vertical, dense.MaxVerticalPartitions);
        Assert.Equal(gap, dense.VerticalPartitionSpacerSize);
    }

    [Fact]
    public void FiltersVerticalHingesInWindowOrderAndSnapshotsExternalCollections()
    {
        var a = new Rect(20, 0, 0, 200);
        var b = new Rect(30, 0, 5, 200);
        var c = new Rect(0, 20, 100, 8);
        var hinges = new List<HingeInfo> { new(a, false, true, true, false), new(c, false, false, true, true), new(b, true, true, false, true) };
        var posture = new WindowPosture(true, hinges);
        Assert.Equal(posture, new WindowPosture(true, hinges.ToArray()));
        hinges.Clear();
        Assert.Equal([c], posture.AllHorizontalHingeBounds);
        Assert.Equal([c], posture.SeparatingHorizontalHingeBounds);
        Assert.Equal([c], posture.OccludingHorizontalHingeBounds);
        var info = WindowAdaptiveInfo.CalculateFromSize(new Size(1200, 500), posture);
        Assert.Equal([a], PaneScaffoldDirective.Calculate(info).ExcludedBounds);
        Assert.Equal([b], PaneScaffoldDirective.Calculate(info, HingePolicy.AvoidOccluding).ExcludedBounds);
        Assert.Equal([a, b], PaneScaffoldDirective.Calculate(info, HingePolicy.AlwaysAvoid).ExcludedBounds);
        Assert.Empty(PaneScaffoldDirective.Calculate(info, HingePolicy.NeverAvoid).ExcludedBounds);
        Assert.Equal(PaneScaffoldDirective.Calculate(info), PaneScaffoldDirective.Calculate(info) with { ShouldAutoFocusCurrentDestination = false });
    }

    [AvaloniaFact]
    public void AutomaticNavigationReactsToPostureWhileExplicitLayoutWins()
    {
        using var clock = new MotionTestClockScope();
        var page = new NavigationSuiteScaffold { Content = new Border() };
        var window = DialogTests.Show(page, height: 660, width: 940);
        try
        {
            var nav = page.GetVisualDescendants().OfType<NavigationSuite>().Single();
            Assert.Equal(NavigationSuiteType.WideNavigationRailCollapsed, nav.EffectiveNavigationSuiteType);
            page.WindowPosture = new WindowPosture(true);
            window.UpdateLayout();
            Assert.Equal(NavigationSuiteType.ShortNavigationBarMedium, nav.EffectiveNavigationSuiteType);
            page.Variant = NavigationSuiteVariant.Classic;
            window.UpdateLayout();
            Assert.Equal(NavigationSuiteType.NavigationBar, nav.EffectiveNavigationSuiteType);
            page.NavigationSuiteType = NavigationSuiteType.NavigationDrawer;
            page.WindowPosture = null;
            window.UpdateLayout();
            Assert.Equal(NavigationSuiteType.NavigationDrawer, nav.EffectiveNavigationSuiteType);
        }
        finally { window.Close(); }
    }
}
