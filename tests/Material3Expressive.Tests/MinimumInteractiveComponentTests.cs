using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;
using Xunit;

namespace Material3Expressive.Tests;

public class MinimumInteractiveComponentTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MeasuresChildFirstCentersOddPixelsAndPublishesItsLines(bool rtl)
    {
        var marker = new Border { Width = 15, Height = 13 };
        var item = new MinimumInteractiveComponent { Child = marker, HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top };
        item.Measure(Size.Infinity);
        Assert.Null(item.AlignmentLineOffset);
        Assert.Equal(new Size(15, 13), item.DesiredSize);
        var panel = new Grid { Children = { item }, FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        var window = DialogTests.Show(panel);
        try
        {
            Assert.Equal(new Size(48, 48), item.Bounds.Size);
            Assert.Equal(new Point(17, 18), item.AlignmentLineOffset);
            Assert.Equal(rtl ? 16 : 17, marker.Bounds.X);
            Assert.Equal(18, marker.Bounds.Y);
            Assert.True(MaterialInteractiveSize.TryGetAlignmentLines(item, out var line));
            Assert.Equal(item.AlignmentLineOffset, line);
            MaterialInteractiveSize.SetMinimum(panel, 0);
            window.UpdateLayout();
            Assert.Equal(new Size(15, 13), item.Bounds.Size);
            Assert.Equal(default(Point), marker.Bounds.Position);
            Assert.Equal(new Point(17, 18), item.AlignmentLineOffset);
            MaterialInteractiveSize.SetMinimum(panel, 64);
            window.UpdateLayout();
            Assert.Equal(new Point(25, 26), item.AlignmentLineOffset);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ReportedLinesIncludeTheCurrentCoercionOffsetEvenWhenEnforcementChanges()
    {
        var item = new MinimumInteractiveComponent { MaxWidth = 30, MaxHeight = 20, Child = new Border { Width = 10, Height = 10 } };
        var window = DialogTests.Show(item);
        try
        {
            Assert.Equal(new Point(10, 5), item.AlignmentLineOffset);
            MaterialInteractiveSize.SetMinimum(item, 0);
            window.UpdateLayout();
            Assert.Equal(new Point(19, 19), item.AlignmentLineOffset);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void UnspecifiedLineAndZeroAreDistinctAndCardCanAlignMeasuredVisualContent()
    {
        var small = new MinimumInteractiveComponent { Child = new Border { Width = 20, Height = 20 } };
        var wide = new MinimumInteractiveComponent { Child = new Border { Width = 64, Height = 30 } };
        MaterialInteractiveSize.SetMinimum(small, 0);
        CardColumn.SetAlignBy(small, _ => small.AlignmentLineOffset?.X);
        CardColumn.SetAlignBy(wide, _ => wide.AlignmentLineOffset?.X);
        var column = new CardColumn { Children = { small, wide }, HorizontalAlignment = HorizontalAlignment.Left };
        var window = DialogTests.Show(column);
        try
        {
            Assert.False(MaterialInteractiveSize.TryGetAlignmentLines(small, out _));
            Assert.Equal(new Point(0, 9), wide.AlignmentLineOffset);
            MaterialInteractiveSize.SetMinimum(small, 48);
            window.UpdateLayout();
            Assert.Equal(14, wide.Bounds.X);
            Assert.Equal(0, small.Bounds.X);
            Assert.Equal(78, column.Bounds.Width);
            var a = small.Child!.TranslatePoint(default, column)!.Value;
            var b = wide.Child!.TranslatePoint(default, column)!.Value;
            Assert.Equal(a.X, b.X);
            Assert.True(MaterialInteractiveSize.TryGetAlignmentLines(column, out var result));
            Assert.Equal(new Point(14, 14), result);
        }
        finally { window.Close(); }
    }
}
