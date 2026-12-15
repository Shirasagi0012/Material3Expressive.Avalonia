using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Typography;
using Xunit;

namespace Material3Expressive.Tests;

public class LineHeightStyleTests
{
    private const string Roboto = "avares://MaterialTypography.Roboto/Assets#Roboto";

    // Locked SkParagraph, Roboto Regular 64 px on a 96 px line. Keep the fractional
    // reference baselines independent of the metric calculation under test.
    [AvaloniaTheory]
    [InlineData(0, LineHeightTrim.None, 192, 60.8125, 156.8125)]
    [InlineData(.25f, LineHeightTrim.None, 192, 65.609375, 161.609375)]
    [InlineData(.25f, LineHeightTrim.FirstLineTop, 187, 60.609375, 156.609375)]
    [InlineData(.25f, LineHeightTrim.LastLineBottom, 178, 65.609375, 162)]
    [InlineData(.25f, LineHeightTrim.Both, 173, 60.609375, 157)]
    [InlineData(.5f, LineHeightTrim.Both, 172, 60.40625, 156)]
    [InlineData(1, LineHeightTrim.None, 192, 80, 176)]
    [InlineData(LineHeightStyle.Proportional, LineHeightTrim.Both, 173, 61.003254, 157)]
    public void LayoutBoundsAndBaselinesUseTheChosenEdges(float ratio, LineHeightTrim trim, double height, double first, double last)
    {
        var block = new MaterialTextBlock { Text = "H\nH", FontFamily = new FontFamily(Roboto), FontSize = 64, LineHeight = 96 };
        MaterialText.SetLineHeightStyle(block, new() { TopRatio = ratio, Trim = trim });
        MaterialTextLayoutEventArgs? measured = null;
        block.TextLayoutChanged += (_, e) => measured = e;
        block.Measure(Size.Infinity);
        Assert.Equal(height, measured!.Size.Height);
        Assert.Equal(first, measured.FirstBaseline, 4);
        Assert.Equal(last, measured.LastBaseline, 4);
        Assert.Equal(1, measured.GetLineForVerticalPosition(height - 1));
    }

    [AvaloniaFact]
    public void SmallLineHeightsProtectTheOuterGlyphsWithoutRewritingTheReportedTrim()
    {
        var block = new MaterialTextBlock { Text = "H\nH", FontFamily = new FontFamily(Roboto), FontSize = 64, LineHeight = 64 };
        MaterialText.SetLineHeightStyle(block, LineHeightStyle.Material);
        block.Measure(Size.Infinity);
        var measured = block.ArrangedLayout();
        Assert.Equal(140, block.ParagraphHeight);
        Assert.Equal(6, measured.GetLineBounds(0).Top);
        Assert.Equal(133, measured.GetLineBounds(1).Bottom);
    }

    [AvaloniaFact]
    public void ChangingOnlyThePolicyInvalidatesMinimumLinesAndRemovingItExposesTheParent()
    {
        var block = new MaterialTextBlock
        {
            Text = "H", MinLines = 3, FontFamily = new FontFamily(Roboto), FontSize = 16, LineHeight = 24
        };
        var panel = new StackPanel { Children = { block } };
        var style = new TextStyle { LineHeightStyle = LineHeightStyle.Material };
        MaterialText.SetStyle(panel, style);
        MaterialText.SetStyle(block, new() { FontWeight = FontWeight.Normal });
        using var clock = new MotionTestClockScope();
        var window = DialogTests.Show(panel);
        try
        {
            window.UpdateLayout();
            Assert.Equal(72, block.DesiredSize.Height);
            var custom = new LineHeightStyle { TopRatio = .5f };
            MaterialText.SetStyle(block, style.Merge(new() { LineHeightStyle = custom }));
            Assert.Equal(custom, block.LineStyle);
            Assert.False(block.IsMeasureValid);
            window.UpdateLayout();
            // MinLinesConstrainer extrapolates from independently rounded one-
            // and two-line heights. The actual three-line paragraph is 68 px.
            Assert.Equal(19 + 2 * (44 - 19), block.DesiredSize.Height);
            block.Text = "H\nH\nH";
            window.UpdateLayout();
            Assert.Equal(68, block.ParagraphHeight);
            Assert.Equal(69, block.DesiredSize.Height);
            block.Text = "H";
            MaterialText.SetLineHeightStyle(block, LineHeightStyle.Default);
            window.UpdateLayout();
            Assert.Equal(67, block.DesiredSize.Height);
            block.ClearValue(MaterialText.LineHeightStyleProperty);
            MaterialText.SetStyle(block, null);
            window.UpdateLayout();
            Assert.Equal(72, block.DesiredSize.Height);
        }
        finally { window.Close(); }
        Assert.Throws<ArgumentOutOfRangeException>(() => new LineHeightStyle { TopRatio = float.NaN });
        Assert.Throws<ArgumentOutOfRangeException>(() => new LineHeightStyle { TopRatio = -.1f });
        Assert.Throws<ArgumentOutOfRangeException>(() => new LineHeightStyle { Trim = (LineHeightTrim)4 });
    }

    [AvaloniaFact]
    public void SavedParagraphPolicyOverridesTheEditorUntilRemoved()
    {
        using var clock = new MotionTestClockScope();
        var state = new TextFieldState("H\nH");
        var style = new LineHeightStyle { TopRatio = .25f, Trim = LineHeightTrim.FirstLineTop };
        state.Edit(b => b.AddParagraphStyle(new() { LineHeightStyle = style }, 0, 3));
        state = TextFieldState.Restore(JsonSerializer.Deserialize<TextFieldStateSnapshot>(JsonSerializer.Serialize(state.Save()))!);
        var editor = new StateTextField
        {
            FontFamily = new FontFamily(Roboto), FontSize = 16, LineHeight = 24, EditingState = state
        };
        MaterialText.SetLineHeightStyle(editor, LineHeightStyle.Material);
        var window = DialogTests.Show(editor);
        try
        {
            window.SetRenderScaling(4);
            window.UpdateLayout();
            var presenter = editor.FindDescendantOfType<SecureTextPresenter>()!;
            Assert.Equal(187.0 / 4, presenter.TextLayout.Height);
            Assert.Equal(60.609375 / 4, presenter.TextLayout.Baseline);
            state.Edit(b => b.RemoveStyle(Assert.Single(b.GetParagraphStyles(new(0, 3)))));
            window.UpdateLayout();
            Assert.Equal(48, presenter.TextLayout.Height);
            MaterialText.SetLineHeightStyle(editor, LineHeightStyle.Default);
            window.UpdateLayout();
            Assert.Equal(173.0 / 4, presenter.TextLayout.Height);
        }
        finally { window.Close(); }
    }
}
