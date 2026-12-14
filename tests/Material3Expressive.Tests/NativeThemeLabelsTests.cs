using System.Globalization;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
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

    private static Control Part(Control parent, string name) =>
        Assert.Single(parent.GetVisualDescendants().OfType<Control>(), c => c.Name == name);

    private static string? Name(Control control) => ControlAutomationPeer.CreatePeerForElement(control)!.GetName();
}
