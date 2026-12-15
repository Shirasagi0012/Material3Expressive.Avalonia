using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Typography;
using Xunit;

namespace Material3Expressive.Tests;

public class MaterialTextBlockTests
{
    [AvaloniaFact]
    public void MaterialTextUsesDesktopSmoothingUnlessTheCallerChoosesAnotherMode()
    {
        var text = new MaterialTextBlock { Text = "Reading", FontSize = 16 };
        Assert.Equal(TextRenderingMode.Antialias, TextOptions.GetTextRenderingMode(text));
        TextOptions.SetTextRenderingMode(text, TextRenderingMode.Alias);
        text.Measure(Size.Infinity);
        text.Arrange(new Rect(text.DesiredSize));
        Assert.Equal(TextRenderingMode.Alias, TextOptions.GetTextRenderingMode(text));
        Assert.Equal(TextRenderingMode.Unspecified, TextOptions.GetTextRenderingMode(new TextBlock()));
    }

    [AvaloniaFact]
    public void TrimmedEdgesKeepEveryLineOnArrangeAndNativeMetricsAreReversible()
    {
        var block = new MaterialTextBlock
        {
            FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            FontSize = 16, LineHeight = 24, MinLines = 3, Text = "One", Padding = new Thickness(3),
        };
        MaterialTextLayoutEventArgs? result = null;
        block.TextLayoutChanged += (_, e) => result = e;
        block.Measure(Size.Infinity);
        // The pinned SkParagraph Roboto probe at 1x: first + last = 19, two lines = 43.
        Assert.Equal(73, block.DesiredSize.Height);
        Assert.Equal(67, result!.Size.Height);
        Assert.Equal(15, result.FirstBaseline);
        block.Text = "One\nTwo\nThree\nFour";
        block.Measure(Size.Infinity);
        Assert.Equal(97, block.DesiredSize.Height);
        block.Arrange(new Rect(block.DesiredSize));
        Assert.Equal(4, block.TextLayout.TextLines.Count);
        Assert.Equal(87, result!.LastBaseline);
        Assert.Equal(91, block.ParagraphHeight);
        block.UseNativeLineMetrics = true;
        block.Measure(Size.Infinity);
        Assert.Equal(102, block.DesiredSize.Height);
        block.UseNativeLineMetrics = false;
        block.Measure(Size.Infinity);
        Assert.Equal(97, block.DesiredSize.Height);
    }

    [AvaloniaFact]
    public void NumericFallbackRechecksTheSystemFaceAfterAnIntermediateWeight()
    {
        var block = new MaterialTextBlock
        {
            FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto, Roboto, $Default"),
            Text = "۰۷", FontSize = 57
        };
        foreach (var weight in new[] { 400, 450, 499, 500, 400 })
        {
            block.FontWeight = (FontWeight)weight;
            block.Measure(Size.Infinity);
            var run = block.TextLayout.TextLines[0].TextRuns.OfType<Avalonia.Media.TextFormatting.ShapedTextRun>().First();
            var actual = run.ShapedBuffer.GlyphTypeface;
            using var style = new SkiaSharp.SKFontStyle(weight, 5, SkiaSharp.SKFontStyleSlant.Upright);
            // The installed fallback family varies by platform. Match against its
            // available faces, independently of Avalonia's script-bucket cache.
            var fallback = run.Properties!.Typeface.FontFamily;
            using var expected = SkiaSharp.SKFontManager.Default.MatchFamily(fallback.Name, style);
            Assert.True(expected is not null && expected.FontWeight == (int)actual.Weight,
                $"Request {weight} resolved to {actual.FamilyName} {(int)actual.Weight}. " +
                $"Source {fallback}, system match {expected?.FamilyName} {expected?.FontWeight}.");
        }
    }

    [AvaloniaFact]
    public void InheritedRoleKeepsTheLineHeightPolicyAndWithdrawsItOnReparenting()
    {
        var label = new MaterialTextBlock
        {
            FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            FontSize = 16, Text = "AM"
        };
        var parent = new Border { Child = label };
        MaterialText.SetStyle(parent, new TextStyle { LineHeight = 32 });
        parent.Measure(Size.Infinity);
        Assert.Equal(32, label.LineHeight);
        Assert.Equal(32, label.ParagraphHeight);
        label.LineHeight = 29; // a standalone native line height uses Trim.Both
        Assert.Equal(29, label.LineHeight);
        label.Measure(Size.Infinity);
        Assert.Equal(19, label.ParagraphHeight);
        label.ClearValue(TextBlock.LineHeightProperty);
        label.Measure(Size.Infinity);
        Assert.Equal(32, label.ParagraphHeight);
        parent.Child = null;
        var other = new Border { Child = label };
        TextBlock.SetLineHeight(other, 32);
        other.Measure(Size.Infinity);
        Assert.Equal(32, label.LineHeight);
        Assert.Equal(19, label.ParagraphHeight);
    }

    [AvaloniaFact]
    public void CenteredBoxRoundsOddPixelRemaindersTowardThePositiveAxis()
    {
        var content = new Border { Width = 9, Height = 13 };
        var box = new Material3Expressive.Foundation.MaterialCenter { Child = content };
        box.Measure(new Size(18, 26));
        box.Arrange(new Rect(0, 0, 18, 26));
        Assert.Equal(new Rect(5, 7, 9, 13), content.Bounds);
        Assert.Equal(.75, Material3Expressive.Foundation.MathUtils.CenterOffset(18, 16.75, 4));
    }

    [AvaloniaFact]
    public void CenteredAutomaticLabelUsesTheSamePhysicalTiesAsABox()
    {
        var presenter = new MaterialLabelPresenter
        {
            HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Center,
            Content = "00", Padding = new Thickness(3, 4)
        };
        presenter.UpdateChild();
        presenter.Measure(Size.Infinity);
        var desired = presenter.DesiredSize;
        presenter.Arrange(new Rect(0, 0, desired.Width + 5, desired.Height + 9));
        var label = Assert.IsType<MaterialTextBlock>(presenter.Child);
        Assert.Equal(new Point(6, 9), label.Bounds.Position);
        Assert.Equal(label.DesiredSize, label.Bounds.Size);
    }

    [AvaloniaFact]
    public void CenteredLinesKeepTheRoundedDefaultDescentAlongsideTheShapedRun()
    {
        // Fixed Core SkParagraph, 45sp at 4x with the DisplayMedium role. The
        // default font reserves 41 px below the baseline, including leading.
        var block = new MaterialTextBlock
        {
            FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            FontSize = 180, Text = "07"
        };
        MaterialText.SetStyle(block, new TextStyle { LineHeight = 208 });
        MaterialTextLayoutEventArgs? result = null;
        block.TextLayoutChanged += (_, layout) => result = layout;
        block.Measure(Size.Infinity);
        Assert.Equal(208, result!.Size.Height);
        Assert.Equal(167, result.FirstBaseline);
        block.FontSize = 187.018173;
        MaterialText.SetStyle(block, new TextStyle { LineHeight = 215.018173 });
        block.Measure(Size.Infinity);
        Assert.Equal(215, result!.Size.Height);
        Assert.Equal(172.73637, result.FirstBaseline, 4);
    }

    [AvaloniaFact]
    public void ThemeLineHeightKeepsTheCenteredLineAndFixedParentOffsetsTheBaseline()
    {
        var block = new MaterialTextBlock
        {
            FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            FontSize = 16, LineHeight = 24, MinLines = 3, Text = "Hi", Height = 120,
        };
        block.Measure(Size.Infinity);
        var bounds = block.ArrangedLayout().GetLinkBounds(0, 2).Single();
        Assert.Equal(26, bounds.Y); // (120 - 67) / 2, truncated by Placeable
        Assert.Equal(19, bounds.Height);
        Assert.Equal((41, 41), MaterialTextBaseline.Read(block, 1));
        MaterialText.SetStyle(block, new TextStyle { LineHeight = 24 });
        block.Measure(Size.Infinity);
        bounds = block.ArrangedLayout().GetLinkBounds(0, 2).Single();
        Assert.Equal(24, bounds.Y);
        Assert.Equal(24, bounds.Height);
        Assert.Equal((42, 42), MaterialTextBaseline.Read(block, 1));
    }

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

    [AvaloniaTheory]
    [InlineData(true, 72)]
    [InlineData(false, 67)]
    public void MinimumLinesSetTheReportedParagraphHeightInsideAFixedHeightControl(bool native, double expected)
    {
        var block = new MaterialTextBlock { Text = "x", Height = 120, LineHeight = 24, MinLines = 3, UseNativeLineMetrics = native };
        if (!native)
        {
            block.FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto");
            block.FontSize = 16;
        }
        MaterialTextLayoutEventArgs? result = null;
        block.TextLayoutChanged += (_, e) => result = e;
        block.Measure(Size.Infinity);
        Assert.Equal(120, block.DesiredSize.Height);
        Assert.Equal(expected, result!.Size.Height);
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
            Text = "x", FontSize = 12, LineHeight = 16, MinLines = 2, UseNativeLineMetrics = true,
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

    [AvaloniaTheory]
    [InlineData(true, 78, 102)]
    [InlineData(false, 73, 97)]
    public void ContentCanExceedMinimumAndParentCanConstrainIt(bool native, double minimum, double fourLines)
    {
        var block = new MaterialTextBlock { MinLines = 3, LineHeight = 24, Text = "x", Padding = new Thickness(3),
            UseNativeLineMetrics = native };
        if (!native)
        {
            block.FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto");
            block.FontSize = 16;
        }
        block.Measure(Size.Infinity);
        Assert.Equal(minimum, block.DesiredSize.Height);
        block.Text = "a\nb\nc\nd";
        block.Measure(Size.Infinity);
        Assert.Equal(fourLines, block.DesiredSize.Height);
        block.Measure(new Size(100, 41));
        Assert.Equal(41, block.DesiredSize.Height);
        block.MaxLines = 2;
        Assert.Throws<InvalidOperationException>(() => block.Measure(Size.Infinity));
    }
}
