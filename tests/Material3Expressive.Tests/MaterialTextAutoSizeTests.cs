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
    public void CustomPolicyUsesActualRichTextAndCanTryIndependentConstraints()
    {
        var fixedRun = new Run("Fixed") { FontSize = 17 };
        var block = new MaterialTextBlock { FontSize = 16, MaxLines = 2, TextWrapping = TextWrapping.Wrap };
        block.Inlines!.Add(fixedRun);
        block.Inlines.Add(new Run(" caption"));
        TextAutoSizeLayoutResult narrow = default, wide = default;
        block.AutoSize = TextAutoSize.Custom(scope =>
        {
            Assert.Equal("Fixed caption", scope.Text);
            Assert.Equal(new Size(160, 60), scope.AvailableSize);
            Assert.True(scope.LayoutScale > 0);
            narrow = scope.PerformLayout(new Size(22, 22), 32);
            wide = scope.PerformLayout(12);
            return 22; // The chosen size need not be the most recent trial.
        });
        block.Measure(new Size(160, 60));
        Assert.True(narrow.HasVisualOverflow);
        Assert.InRange(narrow.Size.Height, 0, 22);
        Assert.False(wide.HasVisualOverflow);
        Assert.Equal(1, wide.LineCount);
        Assert.Equal(22, block.FontSize);
        Assert.Equal(17, fixedRun.FontSize);
        Assert.InRange(block.DesiredSize.Width, wide.Size.Width, 160);
        block.AutoSize = null;
        Assert.Equal(16, block.FontSize);
    }

    [AvaloniaFact]
    public void CustomPolicyDistinguishesEllipsisAndRestoresFontAfterAFailedTrial()
    {
        var block = new MaterialTextBlock { Text = "A long unwrapped phrase", FontSize = 21,
            MaxLines = 1, TextTrimming = TextTrimming.CharacterEllipsis };
        var invalid = false;
        block.AutoSize = TextAutoSize.Custom(scope =>
        {
            var result = scope.PerformLayout(28);
            Assert.True(result.IsLastLineEllipsized);
            Assert.True(result.HasVisualOverflow);
            return invalid ? double.NaN : 14;
        });
        block.Measure(new Size(32, 40));
        Assert.Equal(14, block.FontSize);
        invalid = true;
        Assert.Throws<ArgumentOutOfRangeException>(() => block.Measure(new Size(40, 40)));
        Assert.Equal(14, block.FontSize);
        block.AutoSize = null;
        Assert.Equal(21, block.FontSize);
        block.AutoSize = TextAutoSize.Custom(scope =>
        {
            scope.PerformLayout(12);
            throw new InvalidOperationException("policy failure");
        });
        Assert.Throws<InvalidOperationException>(() => block.Measure(new Size(50, 40)));
        Assert.Equal(21, block.FontSize);
        Assert.Throws<ArgumentNullException>(() => TextAutoSize.Custom(null!));
    }

    [AvaloniaFact]
    public void ChangingConstraintsAndTextReevaluatesTheCustomPolicy()
    {
        var block = new MaterialTextBlock { Text = "Title", MinLines = 2 };
        block.AutoSize = TextAutoSize.Custom(scope =>
            scope.Text.Length < 8 && scope.AvailableSize.Width >= 180 ? 28 : 14);
        block.Measure(new Size(90, 100)); Assert.Equal(14, block.FontSize);
        block.Measure(new Size(200, 100)); Assert.Equal(28, block.FontSize);
        block.Text = "A longer title";
        block.Measure(new Size(200, 100)); Assert.Equal(14, block.FontSize);
    }

    [AvaloniaFact]
    public void EmBoundsRespondToLocalAndInheritedBaseChangesWhileFitted()
    {
        var block = new MaterialTextBlock { Text = "M", AutoSize = new()
            { MinFontSize = TextFontSize.Em(.5), MaxFontSize = TextFontSize.Em(.5), StepSize = 1 } };
        var parent = new Avalonia.Controls.Border { Child = block };
        parent.SetValue(MaterialTextBlock.FontSizeProperty, 32);
        block.Measure(Size.Infinity);
        Assert.Equal(16, block.FontSize);
        parent.SetValue(MaterialTextBlock.FontSizeProperty, 40);
        block.Measure(Size.Infinity);
        Assert.Equal(20, block.FontSize);
        block.FontSize = 48;
        block.Measure(Size.Infinity);
        Assert.Equal(24, block.FontSize);
        block.ClearValue(MaterialTextBlock.FontSizeProperty);
        block.Measure(Size.Infinity);
        Assert.Equal(20, block.FontSize);
        block.AutoSize = null;
        Assert.Equal(40, block.FontSize);
    }

    [AvaloniaFact]
    public void RelativeFitKeepsAnExistingBindingAndRestoresItsLatestValue()
    {
        var source = new Avalonia.Controls.TextBlock { FontSize = 20 };
        var block = new MaterialTextBlock { Text = "One", AutoSize = new() {
            MinFontSize = TextFontSize.Em(.5), MaxFontSize = TextFontSize.Em(.5) } };
        block[!MaterialTextBlock.FontSizeProperty] = source[!MaterialTextBlock.FontSizeProperty];
        block.Measure(Size.Infinity);
        Assert.Equal(10, block.FontSize);
        source.FontSize = 28;
        block.Measure(Size.Infinity);
        Assert.Equal(14, block.FontSize);
        block.AutoSize = null;
        Assert.Equal(28, block.FontSize);
        source.FontSize = 36;
        Assert.Equal(36, block.FontSize);
    }

    [AvaloniaFact]
    public void MixedUnitsCompareBoundsOnlyWhenUnitsMatchAndResolveCustomTrialsOnce()
    {
        var em = TextFontSize.Parse(" 1.5em ");
        Assert.Equal(TextFontSize.Em(1.5), em);
        Assert.Equal("1.5em", em.ToString());
        Assert.Equal(10d, TextFontSize.Parse("10").Value);
        var mixed = new TextAutoSize { MinFontSize = em, MaxFontSize = 12, StepSize = .5 };
        Assert.Equal(30, mixed.Fit(2, _ => true, 20));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextAutoSize { StepSize = TextFontSize.Em(0) });
        var block = new MaterialTextBlock { Text = "M", FontSize = 20 };
        block.AutoSize = TextAutoSize.Custom(scope =>
        {
            scope.PerformLayout(TextFontSize.Em(2));
            scope.PerformLayout(scope.AvailableSize, TextFontSize.Em(.5));
            return scope.Resolve(em);
        });
        block.Measure(Size.Infinity);
        Assert.Equal(30, block.FontSize);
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
