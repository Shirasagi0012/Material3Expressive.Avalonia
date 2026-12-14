using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using ControlCatalog.Pages.Shared;
using Material3Expressive.Components;
using Xunit;

namespace Catalog.Tests;

public class PasswordExampleTests
{
    [AvaloniaFact]
    public void TheShowPasswordToggleChangesOnlyThePresentation()
    {
        var page = new SecureTextFieldPage();
        var window = new Window { Content = page, Width = 640, Height = 800 };
        try
        {
            window.Show();
            window.UpdateLayout();
            var reveal = page.FindControl<CheckBox>("ShowPassword")!;
            var field = page.FindControl<SecureTextField>("RevealExample")!;
            field.Text = "example";
            var provider = ControlAutomationPeer.CreatePeerForElement(field).GetProvider<IValueProvider>()!;
            Assert.Equal(TextObfuscationMode.Hidden, field.TextObfuscationMode);
            reveal.IsChecked = true;
            Assert.Equal(TextObfuscationMode.Visible, field.TextObfuscationMode);
            Assert.Empty(provider.Value!);
            reveal.IsChecked = false;
            Assert.Equal(TextObfuscationMode.Hidden, field.TextObfuscationMode);
            Assert.Equal("example", field.Text);
        }
        finally { window.Close(); }
    }
}
