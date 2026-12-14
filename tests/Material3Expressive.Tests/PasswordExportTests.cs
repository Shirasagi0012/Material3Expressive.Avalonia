using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless.XUnit;
using Avalonia.Input.Platform;
using Avalonia.Input.TextInput;
using Avalonia.Media.TextFormatting;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class PasswordExportTests
{
    [AvaloniaTheory]
    [InlineData("legacy")]
    [InlineData("state")]
    [InlineData("secure")]
    public void VisualRevealNeverExportsThroughAPreexistingPeer(string kind)
    {
        using var clock = new MotionTestClockScope();
        TextBox box = kind switch
        {
            "state" => new StateTextField(),
            "secure" => new SecureTextField { TextObfuscationMode = TextObfuscationMode.Visible },
            _ => new TextBox()
        };
        var peer = ControlAutomationPeer.CreatePeerForElement(box)!;
        var value = peer.GetProvider<IValueProvider>()!;
        MaterialSecureTextField.SetIsSecure(box, true);
        var window = DialogTests.Show(box);
        try
        {
            var changes = new List<object?>();
            peer.PropertyChanged += (_, e) =>
            {
                if (e.Property != ValuePatternIdentifiers.ValueProperty) return;
                changes.Add(e.OldValue);
                changes.Add(e.NewValue);
            };
            box.Text = "mock1";
            box.RevealPassword = true;
            Assert.DoesNotContain("mock", value.Value!);
            box.Text = "mock2";
            window.UpdateLayout();
            var presenter = box.FindDescendantOfType<TextPresenter>()!;
            var displayed = string.Concat(presenter.TextLayout.TextLines.SelectMany(line =>
                line.TextRuns.OfType<ShapedTextRun>()).Select(run => run.Text.ToString()));
            Assert.Equal(kind == "legacy" ? "•••••" : "mock2", displayed);
            box.PasswordChar = default;
            Assert.DoesNotContain("mock", value.Value!);
            box.RevealPassword = false;
            Assert.DoesNotContain(changes, x => x is string s && s.Contains("mock"));
            Assert.Same(peer, ControlAutomationPeer.CreatePeerForElement(box));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DetachingAndChangingThePaletteDoesNotPublishAVisiblePassword(bool state)
    {
        using var clock = new MotionTestClockScope();
        TextBox field = state ? new StateTextField() : new TextBox();
        var panel = new StackPanel { Children = { field } };
        var window = DialogTests.Show(panel);
        try
        {
            var peer = ControlAutomationPeer.CreatePeerForElement(field);
            var provider = peer.GetProvider<IValueProvider>()!;
            field.Theme = (ControlTheme)window.FindResource("MaterialFilledSecureTextFieldTheme")!;
            window.UpdateLayout();
            var values = new List<object?>();
            peer.PropertyChanged += (_, e) =>
            {
                if (e.Property != ValuePatternIdentifiers.ValueProperty) return;
                values.Add(e.OldValue);
                values.Add(e.NewValue);
            };
            field.Text = "mock1";
            field.RevealPassword = true;
            panel.Children.Remove(field);
            Assert.DoesNotContain("mock", provider.Value!);
            panel.Children.Add(field);
            window.RequestedThemeVariant = ThemeVariant.Dark;
            window.UpdateLayout();
            Assert.DoesNotContain("mock", provider.Value!);
            Assert.DoesNotContain(values, value => value is string text && text.Contains("mock"));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void AStockPeerKeepsTheInitialMaskAndReleasesBothBindingsWhenProtectionEnds()
    {
        var options = new TextBox { PasswordChar = '*', RevealPassword = true };
        var box = new TextBox();
        using var mask = box.Bind(TextBox.PasswordCharProperty, options.GetObservable(TextBox.PasswordCharProperty));
        using var reveal = box.Bind(TextBox.RevealPasswordProperty, options.GetObservable(TextBox.RevealPasswordProperty));
        var peer = ControlAutomationPeer.CreatePeerForElement(box);
        var value = peer.GetProvider<IValueProvider>()!;
        MaterialSecureTextField.SetIsSecure(box, true);
        box.Text = "demo";
        Assert.Equal("****", value.Value);
        options.PasswordChar = default;
        options.RevealPassword = false;
        options.PasswordChar = '#';
        options.RevealPassword = true;
        Assert.Equal("****", value.Value);
        Assert.False(box.RevealPassword);
        box.Text = string.Empty;
        MaterialSecureTextField.SetIsSecure(box, false);
        Assert.Equal('#', box.PasswordChar);
        Assert.True(box.RevealPassword);
        box.Text = "ordinary";
        Assert.Equal("ordinary", value.Value);
    }

    [AvaloniaTheory]
    [InlineData("mask")]
    [InlineData("pin")]
    [InlineData("sensitive")]
    [InlineData("password")]
    public async Task ProtectedStateCannotCopyCutOrDiscloseTextInValueChanges(string mode)
    {
        using var clock = new MotionTestClockScope();
        var box = new StateTextField { EditingState = new("mock1") };
        var window = DialogTests.Show(box);
        try
        {
            var peer = ControlAutomationPeer.CreatePeerForElement(box)!;
            var provider = peer.GetProvider<IValueProvider>()!;
            Assert.Equal("mock1", provider.Value);
            var exported = new List<object?>();
            peer.PropertyChanged += (_, e) =>
            {
                if (e.Property != ValuePatternIdentifiers.ValueProperty) return;
                exported.Add(e.OldValue);
                exported.Add(e.NewValue);
            };
            var client = InputClient();
            Assert.True(client.SupportsSurroundingText);
            switch (mode)
            {
                case "mask": box.PasswordChar = '*'; break;
                case "pin": TextInputOptions.SetContentType(box, TextInputContentType.Pin); break;
                case "sensitive": TextInputOptions.SetIsSensitive(box, true); break;
                case "password": TextInputOptions.SetContentType(box, TextInputContentType.Password); break;
            }
            box.RevealPassword = true;
            Assert.False(client.SupportsSurroundingText);
            Assert.Empty(client.SurroundingText);
            var protectedClient = InputClient();
            Assert.False(protectedClient.SupportsSurroundingText);
            Assert.Empty(protectedClient.SurroundingText);
            Assert.Equal(default, protectedClient.Selection);
            provider.SetValue("mock2");
            box.SelectAll();
            await window.Clipboard!.SetTextAsync("sentinel");
            box.Copy();
            box.Cut();
            Assert.Equal("sentinel", await window.Clipboard!.TryGetTextAsync());
            Assert.Equal("mock2", box.Text);
            Assert.DoesNotContain("mock", provider.Value!);
            Assert.DoesNotContain(exported, x => x is string s && s.Contains("mock"));

            TextInputMethodClient InputClient()
            {
                var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = Avalonia.Input.InputElement.TextInputMethodClientRequestedEvent };
                box.RaiseEvent(request);
                return Assert.IsAssignableFrom<TextInputMethodClient>(request.Client);
            }
        }
        finally { window.Close(); }
    }
}
