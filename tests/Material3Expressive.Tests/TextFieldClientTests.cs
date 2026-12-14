using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class TextFieldClientTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void APreviousClientCannotReadOrEditAnotherDraft(bool secure)
    {
        using var clock = new MotionTestClockScope();
        var field = new StateTextField { EditingState = new TextFieldState("ab") };
        var window = DialogTests.Show(field);
        try
        {
            field.Focus();
            TextInputMethodClient Client()
            {
                var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
                field.RaiseEvent(request);
                return Assert.IsAssignableFrom<TextInputMethodClient>(request.Client);
            }
            var old = Client();
            old.SetPreeditText("q");
            var presenter = field.GetVisualDescendants().OfType<TextPresenter>().Single();
            Assert.Equal("q", presenter.PreeditText);
            if (secure)
            {
                MaterialSecureTextField.SetIsSecure(field, true);
                field.EditingState.SetTextAndPlaceCursorAtEnd("new");
            }
            else field.EditingState = new TextFieldState("new");
            var active = Client();
            Assert.NotSame(old, active);
            Assert.Empty(old.SurroundingText);
            Assert.Equal(default, old.Selection);
            Assert.False(old.SupportsSurroundingText);
            old.Selection = new(1, 0);
            old.SetPreeditText("late");
            old.ExecuteContextMenuAction(ContextMenuAction.SelectAll);
            Assert.True(string.IsNullOrEmpty(presenter.PreeditText));
            Assert.Equal(new TextSelection(3, 3), field.EditingState.Selection);
            Assert.Equal(secure ? "" : "new", active.SurroundingText);
            active.SetPreeditText("x");
            Assert.Equal("x", presenter.PreeditText);
            if (secure)
            {
                MaterialSecureTextField.SetIsSecure(field, false);
                var reopened = Client();
                Assert.Equal("new", reopened.SurroundingText);
                Assert.Empty(old.SurroundingText);
                active.SetPreeditText("obsolete");
                Assert.True(string.IsNullOrEmpty(presenter.PreeditText));
            }
        }
        finally { window.Close(); }
    }
}
