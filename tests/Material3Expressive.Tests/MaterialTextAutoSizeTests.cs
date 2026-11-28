using Avalonia;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class MaterialTextAutoSizeTests
{
    [AvaloniaFact]
    public void ResizesOnTheGridAndRestoresCallerFontSize()
    {
        var block = new MaterialTextBlock { Text = "The long caption", FontSize = 17, TextWrapping = TextWrapping.NoWrap,
            AutoSize = new() { MinFontSize = 10, MaxFontSize = 37, StepSize = 4 } };
        block.Measure(Size.Infinity);
        Assert.Equal(34, block.FontSize);
        block.Measure(new Size(110, 80));
        var small = block.FontSize;
        Assert.InRange(small, 10, 30);
        Assert.Equal(0, (small - 10) % 4);
        block.FontSize = 21;
        block.Measure(new Size(400, 100));
        Assert.Equal(34, block.FontSize);
        block.AutoSize = null;
        Assert.Equal(21, block.FontSize);
    }

    [AvaloniaFact]
    public void KeepsExplicitSpanSizesAndDetectsOmittedLines()
    {
        var fixedRun = new Run("A") { FontSize = 15 };
        var inherited = new Run(" wide caption on two lines");
        var block = new MaterialTextBlock { TextWrapping = TextWrapping.Wrap, MaxLines = 2,
            AutoSize = new() { MinFontSize = 9, MaxFontSize = 34, StepSize = 1 } };
        block.Inlines!.Add(fixedRun); block.Inlines.Add(inherited);
        block.Measure(new Size(102, 100));
        Assert.InRange(block.FontSize, 9, 26);
        Assert.Equal(block.FontSize, inherited.FontSize);
        Assert.Equal(15, fixedRun.FontSize);
        block.TextTrimming = TextTrimming.CharacterEllipsis;
        block.Measure(new Size(62, 40));
        Assert.InRange(block.FontSize, 9, 18);
        Assert.True(block.FontSize == 9 || !block.TextLayout.TextLines[^1].HasCollapsed);
    }

    [AvaloniaFact]
    public void RichFitAgreesWithFullNativeLayoutsAtEveryCandidate()
    {
        MaterialTextBlock Make(double size)
        {
            var block = new MaterialTextBlock { FontSize = size, TextWrapping = TextWrapping.Wrap };
            block.Inlines!.Add(new Run("Fixed") { FontSize = 18 });
            block.Inlines.Add(new Run(" size, fitting caption"));
            return block;
        }
        var expected = Enumerable.Range(0, 13).Select(i => 10 + i * 2).Where(size => {
            var sample = Make(size);
            sample.Measure(new Size(160, double.PositiveInfinity));
            return sample.TextLayout.TextLines.Count <= 2 && sample.DesiredSize.Height <= 50;
        }).Last();
        var actual = Make(16);
        actual.MaxLines = 2;
        actual.AutoSize = new() { MinFontSize = 10, MaxFontSize = 34, StepSize = 2 };
        actual.Measure(new Size(160, 50));
        Assert.Equal(expected, actual.FontSize);
    }

    [AvaloniaFact]
    public void StepSelectionHandlesAnOversizedStepAndClampsReversedBounds()
    {
        Assert.Equal(24f, new TextAutoSize { MinFontSize = 30, MaxFontSize = 24 }.Fit(4, _ => false));
        Assert.Equal(12f, new TextAutoSize { MaxFontSize = 16, StepSize = 8 }.Fit(2, _ => true));
        Assert.Equal(16f, new TextAutoSize { MaxFontSize = 16, StepSize = 2 }.Fit(4, _ => true));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextAutoSize { StepSize = .00001 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextAutoSize { MinFontSize = 0 });
    }
}
