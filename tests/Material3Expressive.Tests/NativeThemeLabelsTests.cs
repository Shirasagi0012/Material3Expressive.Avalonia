using System.Globalization;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Controls.Primitives;
using Avalonia.Dialogs;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Xunit;

namespace Material3Expressive.Tests;

public class NativeThemeLabelsTests
{
    [AvaloniaTheory]
    [InlineData("en-US", "Increase", "Decrease", "More commands", "Close notification")]
    [InlineData("zh-CN", "增加", "减少", "更多命令", "关闭通知")]
    [InlineData("zh-Hant-HK", "增加", "減少", "更多命令", "關閉通知")]
    [InlineData("fr-CA", "Augmenter", "Diminuer", "Plus de commandes", "Fermer la notification")]
    public void NativeButtonsApplyLocalizedNamesAndKeepExplicitOverrides(
        string locale, string increase, string decrease, string commands, string close)
    {
        using var clock = new MotionTestClockScope();
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(locale);
        try
        {
            var spinner = new ButtonSpinner { Content = "x" };
            var number = new NumericUpDown();
            var bar = new CommandBar { SecondaryCommands = [new CommandBarButton { Label = "Pin" }] };
            var card = new NotificationCard { Content = "Saved" };
            var ordinary = new CommandBarButton { Label = "Pin", IsCompact = true };
            var window = DialogTests.Show(new StackPanel { Children = { spinner, number, bar, card, ordinary } }, height: 480);
            try
            {
                foreach (var root in new Control[] { spinner, number })
                {
                    Assert.Equal(increase, Name(Part(root, "PART_IncreaseButton")));
                    Assert.Equal(decrease, Name(Part(root, "PART_DecreaseButton")));
                }
                var overflow = Assert.IsType<CommandBarButton>(Part(bar, "PART_OverflowButton"));
                Assert.Equal(commands, overflow.Label);
                Assert.Equal(commands, Name(overflow));
                Assert.Equal(commands, ToolTip.GetTip(overflow));
                Assert.Equal("Pin", ToolTip.GetTip(ordinary));
                ToolTip.SetTip(ordinary, "Custom");
                ordinary.Label = "Undo";
                Assert.Equal("Custom", ToolTip.GetTip(ordinary));
                var button = Part(card, "CloseButton");
                Assert.Equal(close, Name(button));
                AutomationProperties.SetName(button, "Dismiss this item");
                Assert.Equal("Dismiss this item", Name(button));
            }
            finally { window.Close(); }
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }

    [AvaloniaTheory]
    [InlineData("en-US", "Page Down", "Page Right", "Position", "File name", "{0} already exists. Do you want to replace it?")]
    [InlineData("zh-CN", "向下翻页", "向右翻页", "位置", "文件名", "“{0}”已存在。是否替换？")]
    [InlineData("de-DE", "Bild ab", "Seite nach rechts", "Position", "Dateiname", "„{0}“ ist bereits vorhanden. Möchten Sie die Datei ersetzen?")]
    public void NativeDynamicResourcesFollowTheThemeAndPreserveScopedOverrides(
        string locale, string down, string right, string position, string file, string prompt)
    {
        using var clock = new MotionTestClockScope();
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(locale);
        try
        {
            var bar = new ScrollBar { Orientation = Orientation.Vertical, Height = 120, Maximum = 90, ViewportSize = 10 };
            var confirm = new ManagedFileChooserOverwritePrompt { FileName = "invoice{1}.txt" };
            var window = DialogTests.Show(new StackPanel { Children = { bar, confirm } }, height: 400);
            try
            {
                Assert.Equal(file, window.FindResource("StringManagedFileChooserFileNamePlaceholder"));
                var message = Assert.IsType<TextBlock>(Part(confirm, "Message"));
                Assert.Equal(string.Format(prompt, confirm.FileName), message.Text);
                confirm.FileName = "b.txt";
                Assert.Equal(string.Format(prompt, "b.txt"), message.Text);
                const string key = "StringManagedFileChooserOverwritePromptFileAlreadyExistsText";
                confirm.Resources[key] = "Replace <{0}>?";
                Assert.Equal("Replace <b.txt>?", message.Text);
                confirm.Resources.Remove(key);
                Assert.Equal(string.Format(prompt, "b.txt"), message.Text);

                Assert.Equal(position, AutomationProperties.GetName(Part(bar, "PART_Thumb")));
                Assert.Equal(down, AutomationProperties.GetName(Part(bar, "PART_PageDownButton")));
                bar.Resources["StringScrollBarPageDown"] = "Jump";
                Assert.Equal("Jump", AutomationProperties.GetName(Part(bar, "PART_PageDownButton")));
                bar.Orientation = Orientation.Horizontal;
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(right, AutomationProperties.GetName(Part(bar, "PART_PageDownButton")));
            }
            finally { window.Close(); }
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }

    private static Control Part(Control parent, string name) =>
        Assert.Single(parent.GetVisualDescendants().OfType<Control>(), c => c.Name == name);

    private static string? Name(Control control) => ControlAutomationPeer.CreatePeerForElement(control)!.GetName();
}
