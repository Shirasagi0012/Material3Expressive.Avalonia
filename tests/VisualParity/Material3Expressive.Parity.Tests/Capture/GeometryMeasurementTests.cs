using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Xunit;

namespace Material3Expressive.Parity.Tests;

public sealed class GeometryMeasurementTests
{
    [AvaloniaTheory]
    [InlineData(false, true, false, false)]
    [InlineData(true, false, false, false)]
    [InlineData(true, true, false, false)]
    [InlineData(true, true, true, false)]
    [InlineData(false, false, false, true)]
    [InlineData(true, true, false, true)]
    public void OrderedPhysicalCornersKeepExplicitReflections(bool parentRtl, bool childRtl, bool bypass, bool flip)
    {
        Border child = bypass ? new PhysicalBorder() : new Border();
        child.Width = 20;
        child.Height = 10;
        child.FlowDirection = childRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        if (flip) child.RenderTransform = new ScaleTransform(-1, 1);
        Canvas.SetLeft(child, 13);
        Canvas.SetTop(child, 7);
        var parent = new Canvas { FlowDirection = parentRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            Children = { child } };
        var window = new Window { Content = parent, Width = 90, Height = 50 };
        try
        {
            window.Show();
            window.UpdateLayout();
            var geometry = AvaloniaMeasurements.Geometry(child, window);
            var left = parentRtl ? 90d - 13 - 20 : 13;
            var x0 = flip ? left + 20 : left;
            var x1 = flip ? left : left + 20;
            Assert.Equal(new double[] { left, 7, 20, 10 }, geometry.Single(m => m.Name == "box").Numbers);
            Assert.Equal(new double[] { x0, 7, x1, 7, x1, 17, x0, 17 }, geometry.Single(m => m.Name == "corners").Numbers);
        }
        finally { window.Close(); }
    }

    private sealed class PhysicalBorder : Border
    {
        protected override bool BypassFlowDirectionPolicies => true;
    }
}
