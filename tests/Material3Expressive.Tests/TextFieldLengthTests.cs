using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input.Platform;
using Avalonia.Input.TextInput;
using Avalonia.Threading;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class TextFieldLengthTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AutomationUsesTheSameWholeScalarPrefixAsTypedInput(bool secure)
    {
        using var clock = new MotionTestClockScope();
        var state = new TextFieldState("ab", new(2, 1));
        TextBox field = secure ? new SecureTextField { EditingState = state } : new StateTextField { EditingState = state };
        field.MaxLength = 1;
        var window = DialogTests.Show(field);
        try
        {
            var provider = ControlAutomationPeer.CreatePeerForElement(field)!.GetProvider<IValueProvider>()!;
            state.Edit(b => b.Selection = new(2, 1));
            provider.SetValue("😀");
            Assert.Equal(("ab", new TextSelection(2, 1)), (state.Text, state.Selection));
            Assert.False(state.UndoState.CanUndo);
            field.MaxLength = 3;
            provider.SetValue("x😀Z");
            Assert.Equal("x😀", state.Text);
            state.UndoState.Undo();
            Assert.Equal("ab", state.Text);
            provider.SetValue(string.Empty);
            Assert.Equal("", state.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void PasswordAutomationKeepsTheOriginalSelectionWhenNoWholeUnitFits(bool filtered)
    {
        using var clock = new MotionTestClockScope();
        var field = new SecureTextField
        {
            MaxLength = 1,
            Text = "A",
            InputTransformation = filtered ? TextFieldInputTransformation.MaxLength(6) : null
        };
        var window = DialogTests.Show(field);
        try
        {
            field.Focus();
            field.CaretIndex = 1;
            var provider = ControlAutomationPeer.CreatePeerForElement(field)!.GetProvider<IValueProvider>()!;
            provider.SetValue("😀");
            Assert.Equal(("A", 1, 1), (field.Text, field.SelectionStart, field.SelectionEnd));
            field.MaxLength = 2;
            provider.SetValue("😀x");
            Assert.Equal("😀", field.Text);
            Assert.Empty(provider.Value!);
            field.Undo();
            Assert.Equal("A", field.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task PartialInputStopsBeforeASplitPairAndLeavesTheSelectionIntact(bool secure, bool filtered)
    {
        using var clock = new MotionTestClockScope();
        var state = new TextFieldState("aZ");
        TextBox field = secure
            ? new SecureTextField
            {
                EditingState = state,
                InputTransformation = filtered ? TextFieldInputTransformation.MaxLength(6) : null
            }
            : new StateTextField { EditingState = state };
        field.MaxLength = 2;
        var window = DialogTests.Show(field);
        try
        {
            field.Focus();
            state.Edit(buffer => buffer.Selection = new(2, 1));
            window.KeyTextInput("😀");
            Assert.Equal(("aZ", new TextSelection(2, 1)), (state.Text, state.Selection));
            Assert.Equal("aZ", field.Text);
            Assert.False(state.UndoState.CanUndo);

            field.MaxLength = 3;
            await window.Clipboard!.SetTextAsync("x😀");
            field.Paste();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(("ax", new TextSelection(2, 2)), (state.Text, state.Selection));
            state.UndoState.Undo();
            Assert.Equal(("aZ", new TextSelection(2, 1)), (state.Text, state.Selection));

            field.MaxLength = 2;
            window.KeyTextInput("😀");
            Assert.True(state.UndoState.CanRedo);
            field.MaxLength = 3;
            window.KeyTextInput("😀!");
            Assert.Equal(("a😀", new TextSelection(3, 3)), (state.Text, state.Selection));
            Assert.False(state.UndoState.CanRedo);
        }
        finally { window.Close(); }
    }
}
