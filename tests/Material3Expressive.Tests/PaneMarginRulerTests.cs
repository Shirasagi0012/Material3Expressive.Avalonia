using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class PaneMarginRulerTests
{
    [AvaloniaFact]
    public void EachEdgeUsesItsNearestProviderAndCombinesWithOtherRulersAndFixedMargins()
    {
        var safe = new PaneMarginRuler();
        var tools = new PaneMarginRuler();
        var pane = new Border();
        var layout = new SupportingPaneScaffold { MainPane = pane };
        var inner = new Border { Child = layout, Padding = new Thickness(5) };
        var outer = new Border { Child = inner, Padding = new Thickness(11) };
        safe.SetInsets(outer, new Thickness(45, 25, 40, 32));
        safe.SetInsets(inner, new Thickness(double.NaN, 0, 16, double.NaN));
        tools.SetInsets(inner, new Thickness(1, 34, 1, 0));
        ThreePaneScaffold.SetPaneMargins(pane, new Thickness(0, 0, 17, 0));
        ThreePaneScaffold.SetPaneMarginRulers(pane, safe, tools);
        var window = DialogTests.Show(outer, width: 320, height: 140);
        try
        {
            Rect SceneBounds() => new(pane.TranslatePoint(default, window)!.Value, pane.Bounds.Size);
            Assert.Equal(new Rect(45, 45, 242, 63), SceneBounds());
            safe.ClearInsets(inner);
            window.UpdateLayout();
            Assert.Equal(new Rect(45, 45, 235, 63), SceneBounds());
            ThreePaneScaffold.SetPaneMarginRulers(pane);
            window.UpdateLayout();
            Assert.Equal(new Rect(16, 16, 271, 108), SceneBounds());
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(FlowDirection.LeftToRight)]
    [InlineData(FlowDirection.RightToLeft)]
    public void WindowEdgesArePhysicalAndOnlyConsumeTheRemainingInset(FlowDirection direction)
    {
        var ruler = new PaneMarginRuler { UsePlatformInsets = true, UseSoftwareKeyboardInset = true };
        var pane = new Border();
        var layout = new SupportingPaneScaffold { MainPane = pane, FlowDirection = direction };
        var outer = new Border { Child = layout, Padding = new Thickness(10) };
        var window = DialogTests.Show(outer, width: 320, height: 140);
        try
        {
            Rect SceneBounds()
            {
                window.UpdateLayout();
                return new Rect(pane.Bounds.Size).TransformToAABB(pane.TransformToVisual(window)!.Value);
            }

            MaterialWindowInsets.SetSystemBarsOverride(window, new Thickness(29, 20, 17, 12));
            MaterialWindowInsets.SetSoftwareKeyboardOverride(window, new Thickness(0, 0, 0, 40));
            Assert.Equal(new Rect(10, 10, 300, 120), SceneBounds());
            ThreePaneScaffold.SetPaneMarginRulers(pane, ruler);
            Assert.Equal(new Rect(29, 20, 274, 80), SceneBounds());

            // Explicit providers can replace one edge without freezing the rest.
            ruler.SetInsets(outer, new Thickness(15, double.NaN, double.NaN, double.NaN));
            MaterialWindowInsets.SetSystemBarsOverride(window, new Thickness(30, 18, 23, 43));
            Assert.Equal(new Rect(15, 18, 282, 79), SceneBounds());
            ruler.ClearInsets(outer);
            Assert.Equal(new Rect(30, 18, 267, 79), SceneBounds());
            MaterialWindowInsets.SetSoftwareKeyboardOverride(window, new Thickness(0, 0, 0, 51));
            Assert.Equal(new Rect(30, 18, 267, 71), SceneBounds());
            ThreePaneScaffold.SetPaneMarginRulers(pane);
            Assert.Equal(new Rect(10, 10, 300, 120), SceneBounds());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void WindowRulerFollowsTheScaffoldAndDoesNotLeakBetweenWindows()
    {
        var ruler = new PaneMarginRuler { UsePlatformInsets = true };
        var pane = new Border();
        var layout = new SupportingPaneScaffold { MainPane = pane };
        ThreePaneScaffold.SetPaneMarginRulers(pane, ruler);
        var host = new Border { Child = layout };
        var next = new Border();
        var first = DialogTests.Show(host, width: 320, height: 140);
        var second = DialogTests.Show(next, width: 320, height: 140);
        try
        {
            MaterialWindowInsets.SetSystemBarsOverride(first, new Thickness(11));
            MaterialWindowInsets.SetSystemBarsOverride(second, new Thickness(17));
            MaterialWindowInsets.SetSoftwareKeyboardOverride(second, new Thickness(0, 0, 0, 55));
            first.UpdateLayout();
            Assert.Equal(new Size(298, 118), pane.Bounds.Size);
            host.Child = null;
            next.Child = layout;
            second.UpdateLayout();
            Assert.Equal(new Size(286, 106), pane.Bounds.Size);
            MaterialWindowInsets.SetSystemBarsOverride(first, new Thickness(45));
            Assert.True(layout.IsArrangeValid);
            MaterialWindowInsets.SetSystemBarsOverride(second, new Thickness(22));
            second.UpdateLayout();
            Assert.Equal(new Size(276, 96), pane.Bounds.Size);

            ThreePaneScaffold.SetPaneMarginRulers(pane, new PaneMarginRuler { UseSoftwareKeyboardInset = true });
            second.UpdateLayout();
            Assert.Equal(new Size(320, 85), pane.Bounds.Size);
        }
        finally { first.Close(); second.Close(); }
    }

    [AvaloniaFact]
    public void ReparentingMovesTheReaderToTheNewAncestorAndIgnoresTheOldOne()
    {
        var ruler = new PaneMarginRuler();
        var pane = new Border();
        var layout = new SupportingPaneScaffold { MainPane = pane };
        ThreePaneScaffold.SetPaneMarginRulers(pane, ruler);
        var left = new Border { Child = layout };
        var right = new Border();
        var parent = new Panel { Children = { left, right } };
        ruler.SetInsets(left, new Thickness(30));
        ruler.SetInsets(right, new Thickness(5));
        var window = DialogTests.Show(parent, width: 300, height: 150);
        try
        {
            Assert.Equal(new Size(240, 90), pane.Bounds.Size);
            left.Child = null;
            right.Child = layout;
            window.UpdateLayout();
            Assert.Equal(new Size(290, 140), pane.Bounds.Size);
            ruler.SetInsets(left, new Thickness(100));
            window.UpdateLayout();
            Assert.Equal(new Size(290, 140), pane.Bounds.Size);
        }
        finally { window.Close(); }
    }
}
