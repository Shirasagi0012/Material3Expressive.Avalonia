using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class StateTextFieldTests
{
    [Fact]
    public void EditIsAtomicAndCallbackFailureOrNestedEditLeavesOriginalValue()
    {
        var state = new TextFieldState("abcdef", new(5, 2));
        List<(string Text, TextSelection Selection)> seen = [];
        state.PropertyChanged += (_, _) => seen.Add((state.Text, state.Selection));
        state.Edit(edit =>
        {
            edit.Replace(3, 4, "XYZ");
            Assert.Equal(new TextSelection(2, 7), edit.Selection);
            edit.Delete(-10, 1);
            edit.Insert(900, "!");
            Assert.Equal("abcdef", edit.OriginalText);
            Assert.Equal(new TextSelection(5, 2), edit.OriginalSelection);
        });
        Assert.Equal("bcXYZef!", state.Text);
        Assert.Equal(new TextSelection(1, 6), state.Selection);
        Assert.All(seen, value => Assert.Equal((state.Text, state.Selection), value));
        Assert.Throws<InvalidOperationException>(() => state.Edit(e => { e.Delete(0, e.Length); state.ClearText(); }));
        Assert.Throws<ArgumentOutOfRangeException>(() => state.Edit(e => e.Selection = new(0, 500)));
        Assert.Equal("bcXYZef!", state.Text);
        state.Edit(e => { e.Delete(2, 5); e.RevertAllChanges(); });
        Assert.Equal(2, seen.Count);
        state.SetTextAndSelectAll("😀");
        Assert.Equal(new TextSelection(0, 2), state.Selection);
        state.ClearText();
        Assert.Equal(new TextSelection(0, 0), state.Selection);
    }

    [AvaloniaFact]
    public void SharedStateAcceptsNativeTextSelectionDeletionAndReplacement()
    {
        using var clock = new MotionTestClockScope();
        var state = new TextFieldState("abc", new(2, 1));
        var first = new StateTextField { State = state };
        var second = new StateTextField { State = state };
        var window = DialogTests.Show(new StackPanel { Children = { first, second } });
        try
        {
            first.Focus();
            first.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = "XY" });
            Assert.Equal("aXYc", state.Text);
            Assert.Equal(3, state.Selection.End);
            Assert.Equal((first.Text, first.SelectionEnd), (second.Text, second.SelectionEnd));
            window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
            window.KeyRelease(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
            Assert.Equal("aXc", state.Text);
            Assert.Equal(new TextSelection(2, 2), state.Selection);
            second.IsReadOnly = true;
            state.SetTextAndSelectAll("new");
            Assert.Equal("new", second.SelectedText);
            var replacement = new TextFieldState("paper", new(80, -1));
            second.State = replacement;
            Assert.Equal((5, 0), (second.SelectionStart, second.SelectionEnd));
            state.ClearText();
            Assert.Equal("paper", second.Text);
            second.IsReadOnly = false;
            second.CaretIndex = 1;
            Assert.Equal(new TextSelection(1, 1), replacement.Selection);
        }
        finally { window.Close(); }
    }
}
