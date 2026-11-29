using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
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
