using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Input.TextInput;
using Avalonia.Media;
using Avalonia.Threading;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class StyledOutputExportTests
{
    private static readonly TextFieldSpanStyle Accent = new() { FontWeight = FontWeight.Bold };

    private static void Group(TextFieldBuffer buffer)
    {
        if (buffer.Length > 3) buffer.Insert(3, "-");
    }

    private static void StyleFirstLetter(TextFieldBuffer buffer)
    {
        Group(buffer);
        if (buffer.Length > 0) buffer.AddStyle(Accent, 0, 1);
    }

    [AvaloniaTheory]
    [InlineData(false, "BC-12")]
    [InlineData(true, "BC12")]
    public async Task SearchKeyboardCopyAndContextMenuCutRespectEffectiveStyles(bool styled, string expected)
    {
        using var clock = new MotionTestClockScope();
        var state = new TextFieldState("ABC123");
        var field = new SearchBarInputField { EditingState = state, OutputTransformation = buffer =>
        {
            Group(buffer);
            // The style is outside the selection. Its zero-length version has no visual effect.
            buffer.AddStyle(Accent, 0, styled && buffer.Length > 0 ? 1 : 0);
        }};
        var window = DialogTests.Show(field);
        try
        {
            field.Focus();
            state.Edit(b => b.Selection = new(5, 1));
            var clipboard = window.Clipboard!;
            await clipboard.SetTextAsync("sentinel");
            window.KeyPress(Key.C, RawInputModifiers.Control, PhysicalKey.C, null);
            window.KeyRelease(Key.C, RawInputModifiers.Control, PhysicalKey.C, null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(expected, await clipboard.TryGetTextAsync());
            Assert.Equal(new TextSelection(5, 1), state.Selection);

            var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
            field.RaiseEvent(request);
            await clipboard.SetTextAsync("sentinel");
            request.Client!.ExecuteContextMenuAction(ContextMenuAction.Cut);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(expected, await clipboard.TryGetTextAsync());
            Assert.Equal("A3", state.Text);
            field.Undo();
            Assert.Equal(("ABC123", new TextSelection(5, 1)), (state.Text, state.Selection));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void AutomationReportsSourceForStylesAndFormattedTextForLegacyOutput()
    {
        var mirror = new TextBox { Text = "ABC123" };
        var field = new StateTextField { OutputTransformation = Group };
        field.Bind(TextBox.TextProperty, new Binding(nameof(TextBox.Text)) { Source = mirror, Mode = BindingMode.TwoWay });
        var window = DialogTests.Show(field);
        try
        {
            var peer = ControlAutomationPeer.CreatePeerForElement(field)!;
            var value = peer.GetProvider<IValueProvider>()!;
            var changes = new List<(object?, object?)>();
            peer.PropertyChanged += (_, e) =>
            {
                if (e.Property == ValuePatternIdentifiers.ValueProperty) changes.Add((e.OldValue, e.NewValue));
            };
            Assert.Equal("ABC-123", value.Value);
            field.OutputTransformation = StyleFirstLetter;
            Assert.Equal("ABC123", value.Value);
            Assert.Equal(("ABC-123", "ABC123"), Assert.Single(changes));
            changes.Clear();

            value.SetValue("NYC456");
            Assert.Equal(("NYC456", "NYC456", "NYC456"), (value.Value, field.EditingState.Text, mirror.Text));
            Assert.Equal(("ABC123", "NYC456"), Assert.Single(changes));
            var restored = TextFieldState.Restore(field.EditingState.Save());
            Assert.Equal(("NYC456", field.EditingState.Selection), (restored.Text, restored.Selection));
            changes.Clear();
            field.OutputTransformation = Group;
            Assert.Equal("NYC-456", value.Value);
            Assert.Equal(("NYC456", "NYC-456"), Assert.Single(changes));
            Assert.Equal("NYC456", mirror.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void StylingAnInsertedPlaceholderPublishesTheEmptySource()
    {
        var field = new StateTextField { OutputTransformation = buffer =>
        {
            buffer.Append("—");
            buffer.AddStyle(Accent, 0, 1);
        }};
        var window = DialogTests.Show(field);
        try
        {
            Assert.Equal("—", field.PresentedText);
            Assert.Equal(string.Empty, ControlAutomationPeer.CreatePeerForElement(field)!.GetProvider<IValueProvider>()!.Value);
            Assert.Equal(string.Empty, field.EditingState.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task StyledOutputRespectsReadOnlyDisabledAndRejectedEdits()
    {
        var field = new StateTextField { EditingState = new("ABC123"), OutputTransformation = StyleFirstLetter };
        var window = DialogTests.Show(field);
        try
        {
            var clipboard = window.Clipboard!;
            var value = ControlAutomationPeer.CreatePeerForElement(field)!.GetProvider<IValueProvider>()!;
            field.SelectAll();
            field.IsReadOnly = true;
            field.Copy();
            Assert.Equal("ABC123", await clipboard.TryGetTextAsync());
            await clipboard.SetTextAsync("sentinel");
            field.Cut();
            field.Paste();
            value.SetValue("DEN123");
            Assert.Equal("sentinel", await clipboard.TryGetTextAsync());
            Assert.Equal("ABC123", field.EditingState.Text);

            field.IsReadOnly = false;
            field.IsEnabled = false;
            field.Copy();
            field.Cut();
            field.Paste();
            value.SetValue("DEN123");
            Assert.Equal("sentinel", await clipboard.TryGetTextAsync());
            Assert.Equal("ABC123", field.EditingState.Text);

            field.IsEnabled = true;
            field.InputTransformation = new(b => b.RevertAllChanges());
            field.Cut();
            Assert.Equal("ABC123", await clipboard.TryGetTextAsync());
            Assert.Equal(("ABC123", new TextSelection(0, 6)), (field.EditingState.Text, field.EditingState.Selection));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PasswordGatePrecedesStyledClipboardAndAutomationExports(bool reveal)
    {
        var field = new StateTextField { EditingState = new("ABC123"), PasswordChar = '*',
            RevealPassword = reveal, OutputTransformation = StyleFirstLetter };
        var window = DialogTests.Show(field);
        try
        {
            var clipboard = window.Clipboard!;
            await clipboard.SetTextAsync("sentinel");
            field.SelectAll();
            field.Copy();
            field.Cut();
            Assert.Equal("sentinel", await clipboard.TryGetTextAsync());
            Assert.Equal("ABC123", field.EditingState.Text);
            var value = ControlAutomationPeer.CreatePeerForElement(field)!.GetProvider<IValueProvider>()!;
            Assert.Equal(reveal ? "ABC123" : "******", value.Value);
        }
        finally { window.Close(); }
    }
}
