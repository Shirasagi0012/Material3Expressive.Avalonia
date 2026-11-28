using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class MaterialTextBlockTests
{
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
