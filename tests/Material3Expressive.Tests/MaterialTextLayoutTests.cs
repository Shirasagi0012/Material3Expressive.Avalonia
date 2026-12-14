using Avalonia;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Input.TextInput;
using Avalonia.Media;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class MaterialTextLayoutTests
{
    private static MaterialTextBlock Caption(string text) => new()
    {
        FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
        Text = text, FontSize = 16, Width = 160, TextWrapping = TextWrapping.Wrap
    };

    [AvaloniaFact]
    public void EmptyCenteredParagraphHasAnInsertionPointButNoSelectableCharacters()
    {
        var block = Caption(string.Empty);
        block.TextAlignment = TextAlignment.Center;
        var calls = 0;
        block.TextLayoutChanged += (_, e) =>
        {
            calls++;
            Assert.Equal(0, e.TextLength);
            Assert.Equal(0, e.GetLineEnd(0));
            Assert.Equal(0, e.GetLineForOffset(20));
            Assert.Equal(new TextSelection(0, 0), e.GetWordBoundary(0));
            Assert.Empty(e.GetRangeBounds(0, 0));
            Assert.Equal(80, e.GetCursorRect(0).X);
            Assert.Equal(0, e.GetOffsetForPosition(new(175, 25)));
        };
        block.Measure(Size.Infinity);
        Assert.Equal(1, calls);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ContentLocalCoordinatesAlignBeforeArrangeAndRetainHardBreaks(bool native)
    {
        var block = Caption("ABC  \r\nTwo");
        block.TextAlignment = TextAlignment.Center;
        block.Padding = new Thickness(8, 3);
        block.UseNativeLineMetrics = native;
        Rect measured = default;
        block.TextLayoutChanged += (_, e) =>
        {
            Assert.Equal(10, e.TextLength);
            Assert.Equal(2, e.LineCount);
            Assert.Equal(5, e.GetLineEnd(0));
            Assert.Equal(3, e.GetLineEnd(0, visibleEnd: true));
            Assert.Equal(7, e.GetLineStart(1));
            Assert.Equal(1, e.GetLineForOffset(7));
            Assert.Equal(0, e.GetLineForOffset(6));
            Assert.Equal(0, e.GetLineForVerticalPosition(-5));
            Assert.Equal(1, e.GetLineForVerticalPosition(500));
            Assert.Equal(e.LastBaseline, e.GetLineBaseline(1));
            var last = e.GetLineBounds(1);
            Assert.Equal(72, last.Center.X, 6);
            measured = e.GetBoundingBox(7);
            Assert.Equal(last.Left, measured.Left, 6);
            Assert.Equal(7, e.GetOffsetForPosition(new(measured.Left + 1, measured.Center.Y)));
            Assert.Equal(10, e.GetOffsetForPosition(new(500, measured.Center.Y)));
            Assert.Equal(new TextSelection(0, 3), e.GetWordBoundary(3));
            Assert.Equal(new TextSelection(4, 4), e.GetWordBoundary(4));
            Assert.Equal(new TextSelection(7, 10), e.GetWordBoundary(10));
        };
        block.Measure(Size.Infinity);
        block.Arrange(new Rect(block.DesiredSize));
        Assert.Equal(measured, block.ArrangedLayout().GetBoundingBox(7));
        Assert.True(measured.Width > 0);
    }

    [AvaloniaFact]
    public void LigatureUsesTheSameFractionalEdgesForBoxRangeAndPointer()
    {
        var block = Caption("office");
        block.TextLayoutChanged += (_, e) =>
        {
            var a = e.GetBoundingBox(1);
            var b = e.GetBoundingBox(2);
            var c = e.GetBoundingBox(3);
            Assert.Equal(13.677083015441895, a.Right);
            Assert.Equal(13.677083969116211, b.Left);
            Assert.Equal(18.22916603088379, b.Right);
            Assert.Equal(22.78125, c.Right);
            Assert.Equal(b.Left, e.GetCursorRect(2).X);
            Assert.Equal(b.Left, Assert.Single(e.GetRangeBounds(2, 4)).Left);
            Assert.Equal(2, e.GetOffsetForPosition(b.Center.WithX(b.Left + .25)));
            Assert.Equal(3, e.GetOffsetForPosition(b.Center.WithX(b.Right - .25)));
        };
        block.Measure(Size.Infinity);
    }

    [AvaloniaTheory]
    [InlineData("Ae\u0301\u0308B", 4)]
    [InlineData("A😀B", 3)]
    public void PartialGraphemesDoNotCreateSelectionOrLinkRegions(string text, int next)
    {
        var block = Caption(text);
        block.TextLayoutChanged += (_, e) =>
        {
            Assert.Empty(e.GetRangeBounds(1, 2));
            Assert.Empty(e.GetLinkBounds(2, next));
            Assert.Equal(e.GetBoundingBox(0).Right, Assert.Single(e.GetRangeBounds(0, 2)).Right);
            Assert.Equal(e.GetBoundingBox(next), e.GetBoundingBox(2));
            Assert.Equal(e.GetBoundingBox(next).Left, e.GetCursorRect(2).X);
            Assert.Equal(next, e.GetOffsetForPosition(e.GetBoundingBox(1).TopRight - new Vector(.25, -1)));
            Assert.Throws<ArgumentOutOfRangeException>(() => e.GetRangeBounds(2, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => e.GetBoundingBox(e.TextLength));
            Assert.Throws<ArgumentOutOfRangeException>(() => e.GetCursorRect(-1));
        };
        block.Measure(Size.Infinity);
    }

    [AvaloniaFact]
    public void BidiStopsUseParagraphDirectionAtTheFirstOppositeRunAndOfferBothEdgesAtItsEnd()
    {
        var block = Caption("AאבCD");
        block.TextLayoutChanged += (_, e) =>
        {
            var rtl = e.GetBoundingBox(1);
            Assert.Equal(FlowDirection.RightToLeft, e.GetBidiRunDirection(1));
            Assert.Equal(FlowDirection.LeftToRight, e.ParagraphDirection);
            Assert.Equal(rtl.Right, e.GetCursorRect(1).X);
            Assert.Equal(1, e.GetOffsetForPosition(new(rtl.Left + 1, rtl.Center.Y)));
            Assert.Equal(e.GetBoundingBox(2).Left, e.GetHorizontalPosition(3));
            Assert.Equal(e.GetBoundingBox(3).Left, e.GetHorizontalPosition(3, false));
            Assert.Equal(2, e.GetRangeBounds(0, 2).Count);
        };
        block.Measure(Size.Infinity);
    }

    [AvaloniaFact]
    public void EllipsisNeverCountsAsClickableSourceAndTheLastEmptyLineStillAcceptsACaret()
    {
        var block = Caption("Material layout");
        block.Width = 50;
        block.MaxLines = 1;
        block.TextTrimming = TextTrimming.CharacterEllipsis;
        var calls = 0;
        block.TextLayoutChanged += (_, e) =>
        {
            if (calls++ == 0)
            {
                Assert.True(e.IsLastLineEllipsized);
                Assert.True(e.HasVisualOverflow);
                Assert.True(e.DidOverflowHeight);
                var end = e.GetLineEnd(0, visibleEnd: true);
                Assert.InRange(end, 1, e.TextLength - 1);
                Assert.Empty(e.GetRangeBounds(end, e.TextLength));
                Assert.Empty(e.GetLinkBounds(end, e.TextLength));
                Assert.Equal(end, e.GetOffsetForPosition(new(200, 0)));
                Assert.Equal(0, e.GetBoundingBox(e.TextLength - 1).Width);
            }
            else
            {
                Assert.False(e.IsLastLineEllipsized);
                Assert.Equal(2, e.GetLineStart(1));
                Assert.Equal(2, e.GetLineEnd(1, visibleEnd: true));
                Assert.Equal(2, e.GetOffsetForPosition(e.GetCursorRect(2).Center));
            }
        };
        block.Measure(Size.Infinity);
        block.MaxLines = 2;
        block.Text = "X\n";
        block.Measure(Size.Infinity);
        Assert.Equal(2, calls);
    }

    [AvaloniaFact]
    public void InlineOffsetsIncludeTheObjectReplacementCharacterAndRefreshOnReplacement()
    {
        var block = Caption(string.Empty);
        block.Inlines!.Add(new Run("Go "));
        block.Inlines.Add(new InlineUIContainer { Child = new Avalonia.Controls.Border { Width = 12, Height = 10 } });
        var caption = new Run(" Link");
        block.Inlines.Add(caption);
        var counts = new List<int>();
        block.TextLayoutChanged += (_, e) =>
        {
            counts.Add(e.TextLength);
            Assert.Equal(12, e.GetBoundingBox(3).Width);
            Assert.Equal(5, e.GetWordBoundary(5).Start);
            Assert.Equal(e.TextLength, e.GetWordBoundary(5).End);
        };
        block.Measure(Size.Infinity);
        caption.Text = " ReadMore";
        block.Measure(Size.Infinity);
        Assert.Equal([9, 13], counts);
    }
}
