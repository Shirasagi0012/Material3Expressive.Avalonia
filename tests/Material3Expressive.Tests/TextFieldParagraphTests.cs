using System.Text.Json;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Typography;
using Xunit;

namespace Material3Expressive.Tests;

public class TextFieldParagraphTests
{
    private static readonly TextFieldParagraphStyle Center = new()
    {
        Alignment = TextAlignment.Center, Direction = FlowDirection.LeftToRight, LineHeight = 30
    };

    [Theory]
    [InlineData(TextFieldStyleExpansion.InsideOnly, 2, 4)]
    [InlineData(TextFieldStyleExpansion.AtStart, 1, 4)]
    [InlineData(TextFieldStyleExpansion.AtEnd, 2, 5)]
    [InlineData(TextFieldStyleExpansion.AtBoth, 1, 5)]
    public void ParagraphBoundariesExpandLikeTheReferenceAndKeepSeparateCharacterStyles(
        TextFieldStyleExpansion policy, int left, int right)
    {
        var state = new TextFieldState("abcd");
        TrackedTextFieldParagraph? captured = null;
        state.Edit(b =>
        {
            Assert.False(b.AddParagraphStyle(Center, new(1, 1), policy).IsValid);
            captured = b.AddParagraphStyle(Center, new(1, 3), policy);
            b.AddStyle(new() { FontWeight = FontWeight.Bold }, 1, 3);
            Assert.Same(captured, Assert.Single(b.GetParagraphStyles(new(4, 0))));
            Assert.Single(b.GetSpanStyles(new(1, 1)));
            Assert.Empty(b.GetParagraphStyles(new(3, 3)));
        });
        Assert.False(captured!.IsValid);
        state.Edit(b => b.Insert(3, "R"));
        state.Edit(b => b.Insert(1, "L"));
        var saved = JsonSerializer.Serialize(state.Save());
        var restored = TextFieldState.Restore(JsonSerializer.Deserialize<TextFieldStateSnapshot>(saved)!);
        Assert.Equal("aLbcRd", restored.Text);
        Assert.Equal(new TextFieldParagraphRange(Center, left, right, policy), Assert.Single(restored.ParagraphStyles));
        Assert.Single(restored.GetParagraphStyles(new(left, left)));
        Assert.Empty(restored.GetParagraphStyles(new(right, right)));
        Assert.Equal((2, 5), (restored.TextStyles[0].Start, restored.TextStyles[0].End));
    }

    [Fact]
    public void TheStyleHandleIsBoundToTheEditAndRemovingOneOccurrenceDoesNotRemoveTheOther()
    {
        var state = new TextFieldState("abcd");
        state.Edit(b =>
        {
            b.AddParagraphStyle(Center, 0, 2);
            b.AddParagraphStyle(Center, 0, 2);
            var styles = b.GetParagraphStyles(new(0, 2));
            Assert.Equal(2, styles.Count);
            Assert.True(b.RemoveStyle(styles[0]));
            Assert.False(styles[0].IsValid);
            Assert.False(b.RemoveStyle(styles[0]));
            styles[1].Style = Center with { Alignment = TextAlignment.Right };
            styles[1].Range = new(1, 3);
            styles[1].Expansion = TextFieldStyleExpansion.AtBoth;
        });
        var range = Assert.Single(state.ParagraphStyles);
        Assert.Equal(new TextFieldParagraphRange(Center with { Alignment = TextAlignment.Right },
            1, 3, TextFieldStyleExpansion.AtBoth), range);
        state.Edit(b =>
        {
            var item = Assert.Single(b.GetParagraphStyles(new(1, 2)));
            b.Replace(1, 3, "ABC");
            Assert.False(item.IsValid);
            b.RevertAllChanges();
            Assert.Single(b.GetParagraphStyles(new(1, 3)));
        });
        Assert.Equal(range, Assert.Single(state.ParagraphStyles));
        Assert.Throws<ArgumentException>(() => TextFieldState.Restore(state.Save() with
            { ParagraphStyles = [range with { End = 5 }] }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextFieldParagraphStyle { LineHeight = double.NaN });
    }

    [Fact]
    public void PureStyleUndoAndWholeReplacementMatchTheDesktopSaver()
    {
        var state = new TextFieldState("ABC");
        state.Edit(b => b.AddParagraphStyle(Center, 0, 1));
        state.Edit(b => b.Insert(1, "!"));
        var restored = TextFieldState.Restore(state.Save());
        Assert.Equal(2, Assert.Single(restored.ParagraphStyles).End);
        restored.UndoState.Undo();
        Assert.Equal(1, Assert.Single(restored.ParagraphStyles).End);
        restored.UndoState.Redo();
        Assert.Equal(2, Assert.Single(restored.ParagraphStyles).End);
        restored.Edit(b => b.Replace(0, 2, "Q"));
        Assert.Empty(restored.ParagraphStyles);
        restored.UndoState.Undo();
        Assert.Equal("A!BC", restored.Text);
        Assert.Empty(restored.ParagraphStyles);
        state.UndoState.Undo();
        state.UndoState.Undo();
        Assert.Empty(state.ParagraphStyles);
        state.UndoState.Redo();
        Assert.Empty(state.ParagraphStyles);
    }

    [AvaloniaFact]
    public void AParagraphFromTheFilterBelongsToTheDraftAndAnOutputOverrideDoesNot()
    {
        using var clock = new MotionTestClockScope();
        var state = new TextFieldState();
        var field = new StateTextField
        {
            EditingState = state,
            InputTransformation = new(b =>
            {
                if (b.ToString().EndsWith('!')) b.RevertAllChanges();
                else if (b.Length > 0) b.AddParagraphStyle(Center, 0, b.Length);
            }),
            OutputTransformation = b =>
            {
                b.Insert(0, "$");
                b.AddParagraphStyle(new() { Alignment = TextAlignment.Right }, 0, b.Length);
            }
        };
        var window = DialogTests.Show(field);
        try
        {
            field.Focus();
            window.KeyTextInput("AB");
            window.KeyTextInput("!");
            Assert.Equal("AB", state.Text);
            Assert.Single(state.ParagraphStyles);
            var output = field.FormatOutput(state.Text, state.Selection);
            Assert.Equal("$AB", output.Text);
            Assert.Equal(2, output.Paragraphs.Count);
            Assert.Equal(1, output.Paragraphs[0].Start);
            var peer = ControlAutomationPeer.CreatePeerForElement(field).GetProvider<IValueProvider>()!;
            Assert.Equal("AB", peer.Value);
            state.Edit(b => Assert.True(b.RemoveStyle(Assert.Single(b.GetParagraphStyles(new(0, 2))))));
            Assert.Single(field.FormatOutput(state.Text, state.Selection).Paragraphs);
            Assert.Empty(state.ParagraphStyles);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void AnInsertionAcrossOutputAndNestedDraftRangesKeepsAllTheSourceOffsets()
    {
        using var clock = new MotionTestClockScope();
        var state = new TextFieldState("ABCDEF");
        state.Edit(b =>
        {
            b.AddParagraphStyle(Center, 2, 4);
            b.AddParagraphStyle(new() { Alignment = TextAlignment.End, LineHeight = 30 }, 0, b.Length);
            b.AddStyle(new() { FontWeight = FontWeight.Bold }, 2, 4);
        });
        var editor = new StateTextField
        {
            EditingState = state,
            OutputTransformation = b =>
                b.AddParagraphStyle(new() { Alignment = TextAlignment.Start, Direction = FlowDirection.RightToLeft }, 4, b.Length)
        };
        var window = DialogTests.Show(editor, 200, width: 320);
        try
        {
            var presenter = editor.FindDescendantOfType<SecureTextPresenter>()!;
            var original = presenter.TextLayout.TextLines;
            Assert.Equal([0, 2, 4], original.Select(line => line.FirstTextSourceIndex));
            Assert.True(original[0].Start > original[1].Start);
            var center = original[1].Start;
            state.Edit(b => b.Insert(4, "X"));
            window.UpdateLayout();
            var layout = presenter.TextLayout;
            Assert.Equal("ABCDXEF", state.Text);
            Assert.Equal([(2, 5), (0, 7)], state.ParagraphStyles.Select(p => (p.Start, p.End)));
            Assert.Equal([0, 2, 4, 5], layout.TextLines.Select(line => line.FirstTextSourceIndex));
            Assert.Equal([2, 2, 1, 2], layout.TextLines.Select(line => line.Length));
            Assert.Equal(2, layout.GetLineIndexFromCharacterIndex(4, false));
            Assert.Equal(3, layout.GetLineIndexFromCharacterIndex(5, false));
            Assert.All(layout.TextLines.Skip(2), line => Assert.True(line.Start > center));
            state.UndoState.Undo();
            window.UpdateLayout();
            Assert.Equal("ABCDEF", state.Text);
            Assert.Equal([0, 2, 4], presenter.TextLayout.TextLines.Select(line => line.FirstTextSourceIndex));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void AFinalBreakKeepsThePhysicalParagraphHeightAndDistinctEditingPositions()
    {
        using var clock = new MotionTestClockScope();
        var state = new TextFieldState("LeadTail\n");
        state.Edit(b => b.AddParagraphStyle(new() { Alignment = TextAlignment.End, LineHeight = 28 }, 4, 9));
        var editor = new StateTextField
        {
            EditingState = state, FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            FontSize = 16, LineHeight = 24, LetterSpacing = 0
        };
        MaterialText.SetStyle(editor, null);
        var window = DialogTests.Show(editor, 200, width: 320);
        try
        {
            window.SetRenderScaling(4);
            window.UpdateLayout();
            var layout = editor.FindDescendantOfType<SecureTextPresenter>()!.TextLayout;
            Assert.Equal([0, 4, 9], layout.TextLines.Select(line => line.FirstTextSourceIndex));
            Assert.Equal(1, layout.GetLineIndexFromCharacterIndex(8, false));
            Assert.Equal(2, layout.GetLineIndexFromCharacterIndex(9, false));
            Assert.Equal(59.5, layout.Height);
            Assert.Equal(55.5, layout.TextLines.Take(2).Sum(l => l.Height) + layout.TextLines[2].Baseline);
            Assert.Equal(9, layout.HitTestPoint(new Point(layout.MaxWidth, 55)).TextPosition);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void OnlySoftBreaksAreStretchedInALaterJustifiedParagraph()
    {
        using var clock = new MotionTestClockScope();
        var state = new TextFieldState("LeadA long piece of text with a few short words for wrapping.\nEnd");
        state.Edit(b => b.AddParagraphStyle(new() { Alignment = TextAlignment.Justify }, 4, b.Length));
        var editor = new StateTextField
        {
            EditingState = state, FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            FontSize = 16, LetterSpacing = 0
        };
        var window = DialogTests.Show(editor, 240, width: 280);
        try
        {
            window.SetRenderScaling(4);
            editor.Focus();
            state.Edit(b => b.Selection = new(3, 3));
            window.UpdateLayout();
            var presenter = editor.FindDescendantOfType<SecureTextPresenter>()!;
            var layout = presenter.TextLayout;
            Assert.Equal([0, 4, 36, 62], layout.TextLines.Select(line => line.FirstTextSourceIndex));
            Assert.Equal(layout.MaxWidth, layout.TextLines[1].Width, 7);
            Assert.True(layout.TextLines[2].Width < layout.MaxWidth);
            Assert.True(layout.TextLines[3].Width < layout.MaxWidth);
            foreach (var offset in new[] { 4, 5 })
            {
                window.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
                window.KeyRelease(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
                Assert.Equal(new TextSelection(offset, offset), state.Selection);
            }
            window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
            window.KeyRelease(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
            Assert.StartsWith("Lead long", state.Text);
            Assert.Equal(4, Assert.Single(state.ParagraphStyles).Start);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ParagraphCutsDoNotSplitASurrogatePairOrLoseTheNextRange()
    {
        using var clock = new MotionTestClockScope();
        var state = new TextFieldState("A😀BCD");
        state.Edit(b => b.AddParagraphStyle(Center, 2, 4));
        var editor = new StateTextField { EditingState = state, OutputTransformation = b => b.Insert(0, "$") };
        var window = DialogTests.Show(editor, 200, width: 320);
        try
        {
            var presenter = editor.FindDescendantOfType<SecureTextPresenter>()!;
            var lines = presenter.TextLayout.TextLines;
            Assert.Equal([0, 3, 4], lines.Select(line => line.FirstTextSourceIndex));
            Assert.Equal([3, 1, 2], lines.Select(line => line.Length));
            Assert.Equal("$A😀BCD", presenter.DisplayedText);
            Assert.Equal(2, Assert.Single(state.ParagraphStyles).Start);
        }
        finally { window.Close(); }
    }
}
