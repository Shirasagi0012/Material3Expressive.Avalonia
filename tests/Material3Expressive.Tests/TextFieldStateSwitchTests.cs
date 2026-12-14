using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Threading;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class TextFieldStateSwitchTests
{
    [AvaloniaTheory]
    [InlineData(true, false, false)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, true)]
    [InlineData(false, false, true)]
    [InlineData(true, true, true)]
    [InlineData(false, true, true)]
    public void SupersededProposalCannotOverwriteAnotherDraft(bool fromFilter, bool sameState, bool secure)
    {
        using var clock = new MotionTestClockScope();
        var original = new TextFieldState("ab");
        var next = sameState ? original : new TextFieldState("new", new(3, 1));
        TextBox field = secure ? new SecureTextField { EditingState = original } : new StateTextField { EditingState = original };
        var window = DialogTests.Show(field);
        try
        {
            field.Focus();
            void Replace()
            {
                if (sameState) original.Edit(b =>
                {
                    b.Replace(0, b.Length, "new");
                    b.Selection = new(3, 1);
                });
                else if (field is SecureTextField password) password.EditingState = next;
                else ((StateTextField)field).EditingState = next;
            }
            if (fromFilter)
            {
                var filter = new TextFieldInputTransformation(_ => Replace());
                if (field is SecureTextField password) password.InputTransformation = filter;
                else ((StateTextField)field).InputTransformation = filter;
            }
            else field.TextChanging += (_, _) =>
            {
                if (field.Text == "abx") Replace();
            };
            window.KeyTextInput("x");
            Assert.Same(next, field is SecureTextField entry ? entry.EditingState : ((StateTextField)field).EditingState);
            Assert.Equal(("new", new TextSelection(3, 1)), (next.Text, next.Selection));
            Assert.Equal(("new", 3, 1), (field.Text, field.SelectionStart, field.SelectionEnd));
            Assert.Equal(sameState, next.UndoState.CanUndo);
            if (sameState) next.UndoState.Undo();
            Assert.Equal("ab", original.Text);
            Assert.False(original.UndoState.CanUndo);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DelayedPasteCannotApplyToANewerRevisionOfTheSameDraft(bool secure)
    {
        using var clock = new MotionTestClockScope();
        var state = new TextFieldState("draft");
        TextBox field = secure ? new SecureTextField { EditingState = state } : new StateTextField { EditingState = state };
        var window = DialogTests.Show(field);
        try
        {
            field.Focus();
            var data = new DataTransfer();
            data.Add(DataTransferItem.Create(DataFormat.Text, () =>
            {
                state.SetTextAndSelectAll("updated");
                return "stale";
            }));
            var clipboard = window.Clipboard!;
            await clipboard.SetDataAsync(data);
            try
            {
                Assert.Equal("draft", state.Text);
                field.Paste();
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(("updated", new TextSelection(0, 7)), (state.Text, state.Selection));
                Assert.Equal("updated", field.SelectedText);
                state.UndoState.Undo();
                Assert.Equal("draft", field.Text);
                Assert.False(state.UndoState.CanUndo);
            }
            finally { await clipboard.ClearAsync(); }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ReplacingStateWhileDeletingDoesNotChangeTheNewSelectionOrHistory()
    {
        using var clock = new MotionTestClockScope();
        var field = new StateTextField { EditingState = new TextFieldState("ab") };
        var window = DialogTests.Show(field);
        try
        {
            field.Focus();
            var next = new TextFieldState("new", new(3, 1));
            field.TextChanging += (_, _) =>
            {
                if (field.Text == "a") field.EditingState = next;
            };
            window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
            window.KeyRelease(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
            Assert.Same(next, field.EditingState);
            Assert.Equal(("new", new TextSelection(3, 1)), (next.Text, next.Selection));
            Assert.Equal(("new", 3, 1), (field.Text, field.SelectionStart, field.SelectionEnd));
            Assert.False(next.UndoState.CanUndo);
        }
        finally { window.Close(); }
    }
}
