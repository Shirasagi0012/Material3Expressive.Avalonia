using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class MaterialTextBlockTests
{
    [AvaloniaFact]
    public void LayoutCallbackUsesOnlyTheFinalAutoSizeAndRetainsScalarResults()
    {
        var trialCount = 0;
        var block = new MaterialTextBlock
        {
            Text = "First line\nSecond line", Width = 160, Height = 72, Padding = new Thickness(3),
            TextWrapping = TextWrapping.Wrap, AutoSize = TextAutoSize.Custom(scope =>
            {
                trialCount++;
                scope.PerformLayout(22); scope.PerformLayout(16);
                return 14;
            })
        };
        var results = new List<MaterialTextLayoutEventArgs>();
        block.TextLayoutChanged += (_, e) =>
        {
            Assert.Same(block.TextLayout, e.Layout);
            Assert.Equal(14, block.FontSize);
            Assert.Equal(e.Layout.TextLines.Count, e.LineCount);
            results.Add(e);
        };
        block.Measure(Size.Infinity);
        var first = Assert.Single(results);
        Assert.Equal(1, trialCount);
        Assert.Equal(2, first.LineCount);
        Assert.True(first.LastBaseline > first.FirstBaseline);
        Assert.Equal(new Size(154, 66), first.Size);
        block.Measure(Size.Infinity);
        Assert.Single(results);
        block.Text = "One";
        block.Measure(Size.Infinity);
        Assert.Equal(2, results.Count);
        Assert.Equal(1, results[^1].LineCount);
        Assert.Equal(2, first.LineCount);
        Assert.False(first.IsLastLineEllipsized);
    }

    [AvaloniaFact]
    public void MinimumLinesSetTheReportedParagraphHeightInsideAFixedHeightControl()
    {
        var block = new MaterialTextBlock { Text = "x", Height = 120, LineHeight = 24, MinLines = 3 };
        MaterialTextLayoutEventArgs? result = null;
        block.TextLayoutChanged += (_, e) => result = e;
        block.Measure(Size.Infinity);
        Assert.Equal(120, block.DesiredSize.Height);
        Assert.Equal(72, result!.Size.Height);
        Assert.Equal(1, result.LineCount);
    }

    [AvaloniaTheory]
    [InlineData(0, 42)]
    [InlineData(2, 48)]
    public void MinimumLinesAreRoundedOnceAtFractionalScale(double padding, int expectedPixels)
    {
        const double scale = 1.3;
        var block = new MaterialTextBlock
        {
            Text = "x", FontSize = 12, LineHeight = 16, MinLines = 2,
            Padding = new Thickness(padding), VerticalAlignment = VerticalAlignment.Center
        };
        MaterialTextLayoutEventArgs? result = null;
        block.TextLayoutChanged += (_, e) => result = e;
        var window = new Window { Width = 160, Height = 100, Content = new Grid { Children = { block } } };
        window.SetRenderScaling(scale);
        try
        {
            window.Show();
            window.UpdateLayout();
            // 2 × 16 DIP × 1.3 rounds to 42 px before adding the rounded padding.
            Assert.Equal(expectedPixels, block.Bounds.Height * scale, 6);
            Assert.Equal(42, result!.Size.Height * scale, 6);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(2)]
    [InlineData(5)]
    public void MinimumHeightUsesActualLineMetricsAndIncludesPadding(int lines)
    {
        var block = new MaterialTextBlock { Text = "x", FontSize = 18, LineSpacing = 3, Padding = new Thickness(4) };
        var reference = new TextBlock { Text = string.Join("\n", Enumerable.Repeat("HHHHHHHHHH", lines)),
            FontSize = 18, LineSpacing = 3, Padding = block.Padding };
        block.MinLines = lines;
        block.Measure(Size.Infinity);
        reference.Measure(Size.Infinity);
        Assert.InRange(Math.Abs(reference.DesiredSize.Height - block.DesiredSize.Height), 0, 1);
        Assert.True(block.DesiredSize.Width < reference.DesiredSize.Width);
        block.MinLines = 1;
        block.Measure(Size.Infinity);
        Assert.True(block.DesiredSize.Height < reference.DesiredSize.Height);
        Assert.Equal("x", block.Text);
    }

    [AvaloniaFact]
    public void ContentCanExceedMinimumAndParentCanConstrainIt()
    {
        var block = new MaterialTextBlock { MinLines = 3, LineHeight = 24, Text = "x", Padding = new Thickness(3) };
        block.Measure(Size.Infinity);
        Assert.Equal(78, block.DesiredSize.Height);
        block.Text = "a\nb\nc\nd";
        block.Measure(Size.Infinity);
        Assert.Equal(102, block.DesiredSize.Height);
        block.Measure(new Size(100, 41));
        Assert.Equal(41, block.DesiredSize.Height);
        block.MaxLines = 2;
        Assert.Throws<InvalidOperationException>(() => block.Measure(Size.Infinity));
    }
}
