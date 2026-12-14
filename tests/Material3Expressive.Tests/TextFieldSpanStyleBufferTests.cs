using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Headless.XUnit;
using Avalonia.Input.TextInput;
using Avalonia.Media;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class TextFieldSpanStyleBufferTests
{
    private static readonly TextFieldSpanStyle Bold = new() { FontWeight = FontWeight.Bold };

    [Theory]
    [InlineData(3, 3, "-", "ABC-123", 4, 7)]
    [InlineData(4, 4, "X", "ABC1X23", 3, 7)]
    [InlineData(6, 6, "X", "ABC123X", 3, 7)]
    [InlineData(3, 6, "", "ABC", -1, -1)]
    [InlineData(3, 6, "R", "ABCR", -1, -1)]
    [InlineData(2, 4, "X", "ABX23", 3, 5)]
    [InlineData(5, 6, "XY", "ABC12XY", 3, 7)]
    [InlineData(0, 2, "", "C123", 1, 4)]
    public void OutputRangesFollowDeletionThenInsertion(int start, int end, string replacement, string text,
        int styleStart, int styleEnd)
    {
        var buffer = new TextFieldBuffer("ABC123", new(6, 0), new());
        buffer.AddStyle(Bold, 3, 6);
        buffer.Replace(start, end, replacement);
        Assert.Equal(text, buffer.ToString());
        if (styleStart < 0) Assert.Empty(buffer.OutputStyles);
        else Assert.Equal(new TextFieldStyleRange(Bold, styleStart, styleEnd), Assert.Single(buffer.OutputStyles));
    }

    [Fact]
    public void StyleChangesKeepTheirOrderWithoutMovingTextOrSelection()
    {
        var map = new OutputOffsetMapping();
        var original = new TextSelection(6, 1);
        var buffer = new TextFieldBuffer("ABC123", original, map);
        var red = new TextFieldSpanStyle { Foreground = Colors.Red };
        buffer.AddStyle(Bold, 3, 6);
        buffer.AddStyle(red, 4, 6);
        Assert.Equal(new TextFieldChange(new(3, 6), new(3, 6)), Assert.Single(buffer.Changes));
        Assert.Equal(original, buffer.Selection);
        for (var i = 0; i <= buffer.Length; i++)
        {
            Assert.Equal(new TextSelection(i, i), map.FromSource(i));
            Assert.Equal(new TextSelection(i, i), map.FromDisplay(i));
        }
        buffer.Insert(3, "-");
        Assert.Equal(new TextFieldChange(new(3, 7), new(3, 6)), Assert.Single(buffer.Changes));
        Assert.Equal([new TextFieldStyleRange(Bold, 4, 7), new(red, 5, 7)], buffer.OutputStyles);
        Assert.Equal(new TextSelection(3, 4), map.FromSource(3));
        var previous = buffer.OutputStyles;
        buffer.RevertAllChanges();
        Assert.Equal("ABC123", buffer.ToString());
        Assert.Equal(original, buffer.Selection);
        Assert.Empty(buffer.Changes);
        Assert.Empty(buffer.OutputStyles);
        buffer.AddStyle(red, 0, 1);
        for (var i = 0; i <= buffer.Length; i++) Assert.Equal(new TextSelection(i, i), map.FromSource(i));
        Assert.Equal([new TextFieldStyleRange(Bold, 4, 7), new(red, 5, 7)], previous);
    }

    [Fact]
    public void InheritedStyleReportsItsRangeWithoutCreatingAnEffectiveOverride()
    {
        var map = new OutputOffsetMapping();
        var buffer = new TextFieldBuffer("ABC", new(0, 1), map);
        buffer.AddStyle(new TextFieldSpanStyle(), 0, 2);
        Assert.Empty(buffer.OutputStyles);
        Assert.Equal(new TextFieldChange(new(0, 2), new(0, 2)), Assert.Single(buffer.Changes));
        Assert.Equal(new TextSelection(1, 1), map.FromSource(1));
    }

    [Fact]
    public void OutputStylesValidateCurrentUtf16OffsetsWithoutSnappingToGraphemes()
    {
        var buffer = new TextFieldBuffer("A😃e\u0301Z", new(0, 0), new());
        Assert.Throws<ArgumentNullException>(() => buffer.AddStyle(null!, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer.AddStyle(Bold, -1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer.AddStyle(Bold, 0, 7));
        Assert.Throws<ArgumentException>(() => buffer.AddStyle(Bold, 3, 2));
        buffer.AddStyle(Bold, 2, 2);
        Assert.Empty(buffer.OutputStyles);
        Assert.Empty(buffer.Changes);
        buffer.Insert(2, "X");
        Assert.Empty(buffer.OutputStyles);
        buffer.RevertAllChanges();
        buffer.AddStyle(Bold, 2, 3);
        buffer.AddStyle(Bold, 4, 5);
        Assert.Equal([new TextFieldStyleRange(Bold, 2, 3), new(Bold, 4, 5)], buffer.OutputStyles);
        Assert.Equal(2, buffer.Changes.Count);
    }

    [Fact]
    public void CompletedOutputCannotChangePublishedOffsetsOrStyleSnapshots()
    {
        var map = new OutputOffsetMapping();
        var buffer = new TextFieldBuffer("1234", new(3, 3), map);
        buffer.Insert(2, "-");
        buffer.AddStyle(Bold, 3, 5);
        var snapshot = buffer.OutputStyles;
        buffer.FinishOutput();
        Assert.Throws<InvalidOperationException>(() => buffer.AddStyle(Bold, 0, 1));
        buffer.RevertAllChanges();
        buffer.Insert(0, "late");
        Assert.Equal(new TextSelection(2, 3), map.FromSource(2));
        Assert.Equal(new TextFieldStyleRange(Bold, 3, 5), Assert.Single(snapshot));
    }

    [AvaloniaFact]
    public void StateAndUserStylesParticipateInTransactionalEdits()
    {
        var state = new TextFieldState("ABC");
        Assert.Throws<InvalidOperationException>(() => state.Edit(b =>
        {
            b.Append("B");
            b.AddStyle(Bold, 0, 1);
            throw new InvalidOperationException("Discard this change.");
        }));
        Assert.Equal("ABC", state.Text);
        Assert.False(state.UndoState.CanUndo);
        Assert.Empty(state.TextStyles);
        state.Edit(b => b.AddStyle(Bold, 0, 1));
        Assert.True(state.UndoState.CanUndo);
        state.UndoState.ClearHistory();
        var attempts = 0;
        var field = new StateTextField
        {
            EditingState = state,
            InputTransformation = new(b =>
            {
                b.AddStyle(Bold, 0, 1);
                attempts++;
                b.RevertAllChanges();
            })
        };
        var window = DialogTests.Show(field);
        try
        {
            ControlAutomationPeer.CreatePeerForElement(field)!.GetProvider<IValueProvider>()!.SetValue("XYZ");
            Assert.Equal(1, attempts);
            Assert.Equal("ABC", state.Text);
            Assert.Equal(new TextFieldStyleRange(Bold, 0, 1), Assert.Single(state.TextStyles));
            Assert.False(state.UndoState.CanUndo);
        }
        finally { window.Close(); }
    }
}
