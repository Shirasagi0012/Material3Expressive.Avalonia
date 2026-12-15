using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Input.Raw;
using Avalonia.Input.TextInput;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.TextFormatting;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation;
using Material3Expressive.Styles;
using Xunit;

namespace Material3Expressive.Tests;

public class SecureTextFieldTests
{
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void NativePresentationAndRevealPreserveEditorSelectionAndUndo(bool outlined, bool state)
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box, outlined, state);
        box.Focus(); window.KeyTextInput("p@ss"); window.UpdateLayout();
        var presenter = box.GetVisualDescendants().OfType<TextPresenter>().Single();
        Assert.Equal('\u2022', box.PasswordChar);
        Assert.True(MaterialSecureTextField.GetIsSecure(box));
        Assert.Equal("••••", DisplayText(presenter));
        box.SelectAll(); box.RevealPassword = true; window.UpdateLayout();
        Assert.Equal(state ? "p@ss" : "••••", DisplayText(presenter));
        Assert.Equal(0, box.SelectionStart); Assert.Equal(4, box.SelectionEnd);
        box.PasswordChar = '*'; box.RevealPassword = false; window.UpdateLayout();
        Assert.Equal(state ? "****" : "••••", DisplayText(presenter));
        if (box is StateTextField editor) { Assert.True(editor.CanUndo); editor.Undo(); }
        else { Assert.True(box.CanUndo); box.Undo(); }
        Assert.True(string.IsNullOrEmpty(box.Text));
        window.Close(); Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task DirectCallsAndPlatformShortcutsCannotExportEvenWhileVisible(bool outlined, bool reveal)
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box, outlined);
        var clipboard = window.Clipboard!;
        await clipboard.SetTextAsync("sentinel");
        box.Focus(); box.Text = "secret"; box.RevealPassword = reveal; box.SelectAll();
        box.Copy(); box.Cut();
        var keys = Application.Current!.PlatformSettings!.HotkeyConfiguration;
        foreach (var gesture in keys.Copy.Concat(keys.Cut))
        {
            var modifiers = RawInputModifiers.None;
            if (gesture.KeyModifiers.HasFlag(KeyModifiers.Control)) modifiers |= RawInputModifiers.Control;
            if (gesture.KeyModifiers.HasFlag(KeyModifiers.Shift)) modifiers |= RawInputModifiers.Shift;
            if (gesture.KeyModifiers.HasFlag(KeyModifiers.Alt)) modifiers |= RawInputModifiers.Alt;
            if (gesture.KeyModifiers.HasFlag(KeyModifiers.Meta)) modifiers |= RawInputModifiers.Meta;
            window.KeyPress(gesture.Key, modifiers, PhysicalKey.None, null);
            window.KeyRelease(gesture.Key, modifiers, PhysicalKey.None, null);
            Assert.Equal("secret", box.Text);
        }
        Assert.Equal("sentinel", await clipboard.TryGetTextAsync());
        Assert.Equal("secret", box.Text);
        Assert.Equal(0, box.SelectionStart); Assert.Equal(6, box.SelectionEnd);
        var flyout = Assert.IsType<MenuFlyout>(box.ContextFlyout);
        var labels = new MaterialTranslations("Material3Expressive.Components.Text.ContextMenuStrings.json");
        Assert.Equal(new[] { labels.Get("Paste"), labels.Get("SelectAll") }, flyout.Items.Cast<MenuItem>().Select(item => item.Header));
        // The policy protects the base TextBox entry points, not just our context menu.
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PasteSelectionReplacementSingleLineAndUndoStayNative(bool outlined)
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box, outlined);
        box.Focus(); window.KeyTextInput("abc"); box.SelectAll();
        await window.Clipboard!.SetTextAsync("xyz\nnext");
        box.Paste();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.Equal("xyz", box.Text); // TextBox retains only the first pasted line.
        box.Undo(); Assert.Equal("abc", box.Text);
        box.Redo(); Assert.Equal("xyz", box.Text);
        box.IsReadOnly = true; window.KeyTextInput("!"); box.Paste();
        Assert.Equal("xyz", box.Text);
        box.IsReadOnly = false; box.IsEnabled = false; window.KeyTextInput("!");
        Assert.Equal("xyz", box.Text);
        window.Close();
    }

    [AvaloniaFact]
    public async Task RestrictionsSurviveRevealThemeAndDetachAndReleaseToOrdinaryTextBox()
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        box.AcceptsReturn = true; box.AcceptsTab = true; box.MinLines = 3; box.MaxLines = 5;
        box.TextWrapping = TextWrapping.Wrap;
        Assert.False(box.AcceptsReturn); Assert.False(box.AcceptsTab);
        Assert.Equal(1, box.MinLines); Assert.Equal(1, box.MaxLines);
        Assert.Equal(TextWrapping.NoWrap, box.TextWrapping);
        var options = TextInputOptions.FromStyledElement(box);
        Assert.Equal(TextInputContentType.Password, options.ContentType);
        Assert.True(options.IsSensitive); Assert.False(options.ShowSuggestions);
        Assert.False(options.AutoCapitalization); Assert.False(options.Multiline);
        box.Text = "secret"; box.RevealPassword = true; box.SelectAll();
        var panel = (StackPanel)window.Content!;
        panel.Children.Remove(box); panel.Children.Add(box);
        window.RequestedThemeVariant = ThemeVariant.Dark;
        await window.Clipboard!.SetTextAsync("sentinel");
        box.Copy(); box.Cut(); Assert.Equal("sentinel", await window.Clipboard!.TryGetTextAsync());
        Assert.Equal("secret", box.Text);
        // Replacing Theme removes the secure policy, while preserving the caller's local properties.
        box.Theme = (ControlTheme)window.FindResource("MaterialFilledTextFieldTheme")!;
        window.UpdateLayout();
        Assert.False(MaterialSecureTextField.GetIsSecure(box));
        Assert.True(box.AcceptsReturn); Assert.True(box.AcceptsTab);
        Assert.Equal(3, box.MinLines); Assert.Equal(5, box.MaxLines);
        Assert.Equal(TextWrapping.Wrap, box.TextWrapping);
        box.RevealPassword = true; box.SelectAll(); box.Copy();
        Assert.Equal("secret", await window.Clipboard!.TryGetTextAsync());
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AttachmentUsesTheFinalPolicyWhenBindingsChangeItDuringActivation(bool reenable)
    {
        var box = new TextBox { AcceptsReturn = true, RevealPassword = true };
        var switched = false;
        box.PropertyChanged += (_, e) =>
        {
            if (switched || e.Property != TextBox.PasswordCharProperty) return;
            switched = true;
            MaterialSecureTextField.SetIsSecure(box, false);
            if (reenable) MaterialSecureTextField.SetIsSecure(box, true);
        };

        MaterialSecureTextField.SetIsSecure(box, true);

        Assert.True(switched);
        Assert.Equal(reenable, MaterialSecureTextField.GetIsSecure(box));
        Assert.Equal(reenable, box.GetValue(TextInputOptions.IsSensitiveProperty));
        Assert.Equal(reenable, box.PasswordChar != default);
        Assert.Equal(!reenable, box.RevealPassword);
        Assert.Equal(!reenable, box.AcceptsReturn);
        MaterialSecureTextField.SetIsSecure(box, false);
        Assert.True(box.RevealPassword);
        Assert.True(box.AcceptsReturn);
        Assert.Equal(default, box.PasswordChar);
    }

    [AvaloniaFact]
    public void ReopeningWhileRestoringBindingsCapturesTheCurrentMaskOnlyOnce()
    {
        var box = new TextBox { PasswordChar = '*', RevealPassword = true };
        var other = new StateTextField();
        MaterialSecureTextField.SetIsSecure(box, true);
        box.PasswordChar = '#';
        var reopened = false;
        box.PropertyChanged += (_, e) =>
        {
            if (reopened || e.Property != TextBox.RevealPasswordProperty || !box.RevealPassword) return;
            reopened = true;
            MaterialSecureTextField.SetIsSecure(other, true);
            Assert.True(other.GetValue(TextInputOptions.IsSensitiveProperty));
            MaterialSecureTextField.SetIsSecure(box, true);
        };

        MaterialSecureTextField.SetIsSecure(box, false);

        Assert.True(reopened);
        Assert.False(box.RevealPassword);
        Assert.Equal('#', box.PasswordChar);
        box.PasswordChar = 'X';
        Assert.Equal('#', box.PasswordChar);
        MaterialSecureTextField.SetIsSecure(box, false);
        Assert.True(box.RevealPassword);
        Assert.Equal('X', box.PasswordChar);
        MaterialSecureTextField.SetIsSecure(other, false);
        Assert.False(other.GetValue(TextInputOptions.IsSensitiveProperty));
    }

    [AvaloniaFact]
    public void AttachedRestrictionsPreserveLiveBindingsAndCanBeReactivated()
    {
        var source = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
        var box = new TextBox();
        ScrollViewer.SetHorizontalScrollBarVisibility(source, ScrollBarVisibility.Auto);
        ScrollViewer.SetVerticalScrollBarVisibility(source, ScrollBarVisibility.Visible);
        using var horizontal = box.Bind(ScrollViewer.HorizontalScrollBarVisibilityProperty, source.GetObservable(ScrollViewer.HorizontalScrollBarVisibilityProperty));
        using var vertical = box.Bind(ScrollViewer.VerticalScrollBarVisibilityProperty, source.GetObservable(ScrollViewer.VerticalScrollBarVisibilityProperty));
        using var acceptsReturn = box.Bind(TextBox.AcceptsReturnProperty, source.GetObservable(TextBox.AcceptsReturnProperty));
        using var wrapping = box.Bind(TextBox.TextWrappingProperty, source.GetObservable(TextBox.TextWrappingProperty));
        Assert.True(box.AcceptsReturn);
        MaterialSecureTextField.SetIsSecure(box, true);
        Assert.False(box.AcceptsReturn); Assert.Equal(TextWrapping.NoWrap, box.TextWrapping);
        Assert.Equal(ScrollBarVisibility.Hidden, ScrollViewer.GetHorizontalScrollBarVisibility(box));
        Assert.Equal(ScrollBarVisibility.Disabled, ScrollViewer.GetVerticalScrollBarVisibility(box));
        ScrollViewer.SetHorizontalScrollBarVisibility(source, ScrollBarVisibility.Visible);
        ScrollViewer.SetVerticalScrollBarVisibility(source, ScrollBarVisibility.Auto);
        Assert.Equal(ScrollBarVisibility.Hidden, ScrollViewer.GetHorizontalScrollBarVisibility(box));
        Assert.Equal(ScrollBarVisibility.Disabled, ScrollViewer.GetVerticalScrollBarVisibility(box));
        source.AcceptsReturn = false; source.TextWrapping = TextWrapping.NoWrap;
        MaterialSecureTextField.SetIsSecure(box, false);
        Assert.False(box.AcceptsReturn); Assert.Equal(TextWrapping.NoWrap, box.TextWrapping);
        Assert.Equal(ScrollBarVisibility.Visible, ScrollViewer.GetHorizontalScrollBarVisibility(box));
        Assert.Equal(ScrollBarVisibility.Auto, ScrollViewer.GetVerticalScrollBarVisibility(box));
        source.AcceptsReturn = true; source.TextWrapping = TextWrapping.Wrap;
        Assert.True(box.AcceptsReturn); Assert.Equal(TextWrapping.Wrap, box.TextWrapping);
        MaterialSecureTextField.SetIsSecure(box, true);
        Assert.False(box.AcceptsReturn);
        MaterialSecureTextField.SetIsSecure(box, false);
        Assert.True(box.AcceptsReturn);
    }

    [AvaloniaFact]
    public void NativeAutomationAndImeBoundariesRemainExplicit()
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box);
        box.Text = "secret";
        Assert.Equal("Password", AutomationProperties.GetName(box));
        var peer = ControlAutomationPeer.CreatePeerForElement(box);
        var valueProvider = Assert.IsAssignableFrom<IValueProvider>(peer);
        // Avalonia 12.1.5 now exposes the displayed text, including masked value-change
        // notifications. Keep this as a regression assertion, not an expected leak.
        Assert.Equal("••••••", valueProvider.Value);
        var changes = new List<AutomationPropertyChangedEventArgs>();
        peer!.PropertyChanged += (_, e) => {
            if (e.Property == ValuePatternIdentifiers.ValueProperty) changes.Add(e);
        };
        box.Text = "changed";
        Assert.Equal("•••••••", valueProvider.Value);
        Assert.Equal("••••••", Assert.Single(changes).OldValue);
        Assert.Equal("•••••••", Assert.Single(changes).NewValue);
        changes.Clear();
        box.PasswordChar = '*';
        // A stock peer reports the effective display, even to listeners
        // registered before the secure theme. Pin both native properties.
        Assert.Equal("•••••••", valueProvider.Value);
        box.RevealPassword = true;
        Assert.Equal("•••••••", valueProvider.Value);
        box.RevealPassword = false;
        Assert.Equal("•••••••", valueProvider.Value);
        Assert.Empty(changes);
        var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
        box.RaiseEvent(request);
        Assert.NotNull(request.Client);
        Assert.False(request.Client.SupportsSurroundingText);
        Assert.Empty(request.Client.SurroundingText);
        Assert.Equal(default, request.Client.Selection);
        request.Client.SetPreeditText("a", 1);
        Assert.Equal("a", box.FindDescendantOfType<TextPresenter>()!.PreeditText);
        request.Client.SetPreeditText(null);
        box.Focus();
        var requeries = 0;
        box.AddHandler(InputMethod.TextInputMethodClientRequeryRequestedEvent, (_, _) => requeries++);
        box.Theme = (ControlTheme)window.FindResource("MaterialFilledTextFieldTheme")!;
        window.UpdateLayout();
        request = new() { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
        box.RaiseEvent(request);
        Assert.True(request.Client!.SupportsSurroundingText);
        Assert.Equal(box.Text, request.Client.SurroundingText);
        Assert.True(requeries > 0);
        var previous = requeries;
        MaterialSecureTextField.SetIsSecure(box, true);
        Assert.True(requeries > previous);
        request = new() { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
        box.RaiseEvent(request);
        Assert.False(request.Client!.SupportsSurroundingText);
        Assert.Empty(request.Client.SurroundingText);
        window.Close();
    }

    [AvaloniaFact]
    public void CaptureStatesAndNativeSupplementaryCharacterMasking()
    {
        using var clock = new MotionTestClockScope();
        var window = Show(out var box, true, state: true);
        box.Text = "a😀"; window.UpdateLayout();
        Assert.Equal("•••", DisplayText(box.GetVisualDescendants().OfType<TextPresenter>().Single()));
        var directory = Path.GetFullPath("../../../../../artifacts/secure-text-field", AppContext.BaseDirectory);
        Directory.CreateDirectory(directory);
        void Save(string name)
        {
            // Text and state changes animate the shared decoration. Capture its final layout,
            // rather than a floating label that has not yet received any animation frames.
            for (var i = 0; i < 70; i++)
            {
                clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); window.UpdateLayout();
            }
            using var bitmap = window.CaptureRenderedFrame();
            Assert.NotNull(bitmap); bitmap.Save(Path.Combine(directory, name), PngBitmapEncoderOptions.Default);
        }
        Save("outlined-hidden.png"); box.RevealPassword = true; Save("outlined-visible.png");
        MaterialTextField.SetIsError(box, true); Save("outlined-error.png");
        box.IsEnabled = false; Save("outlined-disabled.png");
        window.Close();
    }

    private static string DisplayText(TextPresenter presenter) => string.Concat(presenter.TextLayout.TextLines
        .SelectMany(line => line.TextRuns).OfType<ShapedTextRun>().Select(run => run.Text.ToString()));

    private static Window Show(out TextBox box, bool outlined = false, bool state = false)
    {
        var window = new MotionTestWindow { Width = 420, Height = 180 };
        window.Styles.Add(new FluentTheme()); window.Styles.Add(new MaterialTheme());
        box = state ? new StateTextField() : new TextBox();
        box.Theme = (ControlTheme)window.FindResource(outlined
            ? "MaterialOutlinedSecureTextFieldTheme" : "MaterialFilledSecureTextFieldTheme")!;
        MaterialTextField.SetLabel(box, "Password");
        window.Content = new StackPanel { Margin = new Thickness(24), Children = { box } };
        window.Show(); window.UpdateLayout(); return window;
    }
}
