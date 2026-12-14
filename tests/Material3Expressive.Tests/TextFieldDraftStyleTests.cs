using System.Text.Json;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input.TextInput;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class TextFieldDraftStyleTests
{
    private static readonly TextFieldSpanStyle Bold = new() { FontWeight = FontWeight.Bold };
    private static readonly TextFieldSpanStyle Red = new() { Foreground = Color.FromArgb(180, 255, 40, 20) };

    [Theory]
    [InlineData(TextFieldStyleExpansion.InsideOnly, 2, 4)]
    [InlineData(TextFieldStyleExpansion.AtStart, 1, 4)]
    [InlineData(TextFieldStyleExpansion.AtEnd, 2, 5)]
    [InlineData(TextFieldStyleExpansion.AtBoth, 1, 5)]
    public void InsertionsAtBothEdgesFollowTheSavedPolicy(TextFieldStyleExpansion expansion, int start, int end)
    {
        var state = new TextFieldState("abcd", new(4, 0));
        state.Edit(b =>
        {
            var zero = b.AddStyle(Bold, new(2, 2), expansion);
            Assert.False(zero.IsValid);
            Assert.Empty(b.Changes);
            b.AddStyle(Red, new(1, 3), expansion);
        });
        var saved = state.Save();
        state = TextFieldState.Restore(JsonSerializer.Deserialize<TextFieldStateSnapshot>(JsonSerializer.Serialize(saved))!);
        Assert.Equal(new TextSelection(4, 0), state.Selection);
        Assert.Equal(new TextFieldStyleRange(Red, 1, 3, expansion), Assert.Single(state.GetSpanStyles(new(1, 1))));
        Assert.Empty(state.GetSpanStyles(new(3, 3)));
        Assert.Empty(state.GetSpanStyles(new(-10, 1)));
        Assert.Single(state.GetSpanStyles(new(10, -10)));
        state.Edit(b => { b.Insert(3, "R"); b.Insert(1, "L"); });
        Assert.Equal("aLbcRd", state.Text);
        Assert.Equal(new TextFieldStyleRange(Red, start, end, expansion), Assert.Single(state.TextStyles));
        Assert.Equal(1, Assert.Single(saved.TextStyles).Start);
    }

    [Fact]
    public void InvalidSnapshotsAreRejectedAndPlainLegacyJsonRemainsReadable()
    {
        var legacy = JsonSerializer.Deserialize<TextFieldStateSnapshot>(
            """{"Text":"abc","Selection":{"Start":2,"End":1},"Staging":null,"Undo":[],"Redo":[]}""")!;
        var restored = TextFieldState.Restore(legacy);
        Assert.Empty(restored.TextStyles);
        Assert.Equal(new TextSelection(2, 1), restored.Selection);
        foreach (var invalid in new TextFieldStyleRange[]
        {
            new(Bold, -1, 3), new(Bold, 2, 2), new(Bold, 3, 4), new(null!, 0, 1),
            new(Bold, 0, 1, (TextFieldStyleExpansion)99)
        })
            Assert.Throws<ArgumentException>(() => TextFieldState.Restore(legacy with { TextStyles = [invalid] }));
    }

    [Fact]
    public void LiveRangesPreserveOrderIdentityAndNeverEscapeAnEdit()
    {
        var state = new TextFieldState("abcd");
        TrackedTextFieldStyle? captured = null;
        state.Edit(b =>
        {
            captured = b.AddStyle(Red, new(1, 3), TextFieldStyleExpansion.AtEnd);
            b.AddStyle(Red, 1, 3);
            var both = b.GetSpanStyles(new(4, 0));
            Assert.Same(captured, both[0]);
            Assert.Equal(2, both.Count);
            Assert.Empty(b.GetSpanStyles(new(3, 3)));
            Assert.Throws<ArgumentOutOfRangeException>(() => captured.Range = new(3, 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => captured.Range = new(3, 3));
            Assert.Throws<ArgumentOutOfRangeException>(() => captured.Range = new(0, 5));
            captured.Style = Bold;
            captured.Range = new(0, 1);
            captured.Expansion = TextFieldStyleExpansion.AtStart;
            var other = new TextFieldState("abcd");
            other.Edit(o =>
            {
                o.AddStyle(Bold, 0, 1);
                Assert.False(o.RemoveStyle(captured));
            });
            Assert.True(b.RemoveStyle(both[1]));
            Assert.False(b.RemoveStyle(both[1]));
            Assert.False(both[1].IsValid);
            b.Insert(0, "L");
            Assert.Equal(new TextSelection(0, 2), captured.Range);
        });
        Assert.False(captured!.IsValid);
        captured.Style = Red;
        Assert.Equal(new TextFieldStyleRange(Bold, 0, 2, TextFieldStyleExpansion.AtStart), Assert.Single(state.TextStyles));
        state.Edit(b =>
        {
            var span = Assert.Single(b.GetSpanStyles(new(0, 1)));
            b.Delete(0, 2);
            Assert.False(span.IsValid);
            b.RevertAllChanges();
            Assert.False(span.IsValid);
            Assert.Equal(Bold, Assert.Single(b.GetSpanStyles(new(0, 1))).Style);
        });
        Assert.Throws<InvalidOperationException>(() => state.Edit(b =>
        {
            captured = b.AddStyle(Red, new(2, 4), TextFieldStyleExpansion.AtBoth);
            throw new InvalidOperationException();
        }));
        Assert.False(captured.IsValid);
        Assert.Single(state.TextStyles);
    }

    [Fact]
    public void FixedHistoryReplaysTextReplacementsAgainstTheLiveSpans()
    {
        var state = new TextFieldState("ABC");
        state.Edit(b => b.AddStyle(Bold, 0, 1));
        state.Edit(b => b.Insert(1, "!"));
        state = TextFieldState.Restore(state.Save());
        Assert.Equal(2, Assert.Single(state.TextStyles).End);
        state.UndoState.Undo();
        Assert.Equal(1, Assert.Single(state.TextStyles).End);
        state.UndoState.Redo();
        Assert.Equal(2, Assert.Single(state.TextStyles).End);
        state.Edit(b => b.Replace(0, 2, "Q"));
        state.UndoState.Undo();
        Assert.Equal("A!BC", state.Text);
        Assert.Empty(state.TextStyles);

        state = new("abc");
        state.Edit(b => b.AddStyle(Red, 0, 2));
        state.UndoState.Undo();
        Assert.Empty(state.TextStyles);
        state.UndoState.Redo();
        Assert.Empty(state.TextStyles);
    }

    [AvaloniaFact]
    public void SharedStyleOnlyEditsRefreshBothRenderersAndTheAutomationExport()
    {
        using var clock = new MotionTestClockScope();
        var state = new TextFieldState("ABC");
        var field = new StateTextField { EditingState = state };
        var preview = new StateTextField { EditingState = state, OutputTransformation = b => b.Insert(0, "#") };
        var window = DialogTests.Show(new Avalonia.Controls.StackPanel { Children = { field, preview } });
        try
        {
            var peer = ControlAutomationPeer.CreatePeerForElement(preview)!;
            var value = peer.GetProvider<IValueProvider>()!;
            var events = new List<(object?, object?)>();
            peer.PropertyChanged += (_, e) =>
            {
                if (e.Property == ValuePatternIdentifiers.ValueProperty) events.Add((e.OldValue, e.NewValue));
            };
            Assert.Equal("#ABC", value.Value);
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            var plain = Draw();
            state.Edit(b => b.AddStyle(Red, 0, 1));
            Assert.False(Draw().SequenceEqual(plain));
            var output = preview.FormatOutput(state.Text, state.Selection);
            Assert.Equal("#ABC", output.Text);
            Assert.Equal(new TextFieldStyleRange(Red, 1, 2), Assert.Single(output.Styles));
            Assert.Equal(0, Assert.Single(state.TextStyles).Start);
            Assert.Equal("ABC", value.Value);
            Assert.Equal(("#ABC", "ABC"), Assert.Single(events));
            state.Edit(b => b.RemoveStyle(Assert.Single(b.GetSpanStyles(new(0, 3)))));
            Assert.Equal(plain, Draw());
            Assert.Equal("#ABC", value.Value);
            Assert.Equal(2, events.Count);
            int[] Draw()
            {
                window.UpdateLayout();
                return OutputClusterForegroundTests.DrawPixels(presenter);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void InputFilterCanStyleAnAcceptedProposalOrRestoreAnOriginalSpan()
    {
        var state = new TextFieldState("ABC");
        var field = new StateTextField { EditingState = state, InputTransformation = new(b =>
        {
            if (b.ToString() == "XYZ") b.AddStyle(Bold, 0, 1);
            else b.RevertAllChanges();
        }) };
        var window = DialogTests.Show(field);
        try
        {
            var provider = ControlAutomationPeer.CreatePeerForElement(field)!.GetProvider<IValueProvider>()!;
            provider.SetValue("XYZ");
            var expected = new TextFieldStyleRange(Bold, 0, 1);
            Assert.Equal(expected, Assert.Single(state.TextStyles));
            provider.SetValue("no");
            Assert.Equal("XYZ", state.Text);
            Assert.Equal(expected, Assert.Single(state.TextStyles));
            var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = Avalonia.Input.InputElement.TextInputMethodClientRequestedEvent };
            field.RaiseEvent(request);
            field.InputTransformation = null;
            request.Client!.Selection = new(2, 0);
            Assert.Equal(expected, Assert.Single(state.TextStyles));
            Assert.Equal(new TextSelection(2, 0), state.Selection);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void PasswordProjectionDoesNotRevealStylePositionsEvenWithHistoryDisabled()
    {
        using var clock = new MotionTestClockScope();
        var state = new TextFieldState("ABC");
        var field = new SecureTextField { EditingState = state, TextObfuscationMode = TextObfuscationMode.Hidden, IsUndoEnabled = false };
        var window = DialogTests.Show(field);
        try
        {
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            var plain = OutputClusterForegroundTests.DrawPixels(presenter);
            state.Edit(b => b.AddStyle(Red, 1, 3));
            window.UpdateLayout();
            Assert.Equal(plain, OutputClusterForegroundTests.DrawPixels(presenter));
            field.Focus();
            state.Edit(b => b.PlaceCursorAtEnd());
            var inspected = false;
            field.InputTransformation = new(b =>
            {
                Assert.Empty(b.GetSpanStyles(new(0, b.Length)));
                Assert.Throws<InvalidOperationException>(() => b.AddStyle(Bold, 0, 1));
                inspected = true;
            });
            window.KeyTextInput("x");
            Assert.True(inspected);
            Assert.Equal("ABCx", state.Text);
            Assert.Equal(4, Assert.Single(state.TextStyles).End);
            Assert.False(state.UndoState.CanUndo);
        }
        finally { window.Close(); }
    }
}
