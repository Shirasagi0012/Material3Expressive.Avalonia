using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Overlays;
using Xunit;

namespace Material3Expressive.Tests;

public class OverlayAccessibleNameTests
{
    [AvaloniaTheory]
    [InlineData("en-US", "Alert", "Dismiss", "Dialog", "Navigation menu", "Close navigation menu")]
    [InlineData("fr-FR", "Alerte", "Fermer", "Boîte de dialogue", "Menu de navigation", "Fermer le menu de navigation")]
    [InlineData("fr-CA", "Alerte", "Fermer", "Dialogue", "Menu de navigation", "Fermer le menu de navigation")]
    [InlineData("zh-CN", "提醒", "关闭", "对话框", "导航菜单", "关闭导航菜单")]
    [InlineData("zh-Hant-HK", "警示", "關閉", "對話框", "導覽選單", "閂導覽選單")]
    [InlineData("zh-TW", "快訊", "關閉", "對話方塊", "導覽選單", "關閉導覽選單")]
    [InlineData("id-ID", "Pemberitahuan", "Tutup", "Dialog", "Menu navigasi", "Tutup menu navigasi")]
    [InlineData("ga-IE", "Alert", "Dismiss", "Dialog", "Navigation menu", "Close navigation menu")]
    public async Task PresentedControlsExposeLocalizedNamesAndKeepExplicitOverrides(string locale, string alert,
        string dismiss, string dialogName, string navigationMenu, string closeDrawer)
    {
        var oldCulture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(locale);
        try
        {
            using var clock = new MotionTestClockScope();
            var host = new SnackbarHost();
            var sheet = new ModalDrawerSheet { Content = new Button { Content = "Inbox" } };
            var drawer = new ModalNavigationDrawer
            {
                State = new DrawerState(DrawerValue.Open), DrawerContent = sheet, Content = host
            };
            var dialog = new AlertDialog { Title = "Confirm", ConfirmButton = new Button { Content = "OK" } };
            var window = DialogTests.Show(new Grid { Children = { drawer, dialog } });
            try
            {
                var result = host.State.ShowSnackbarAsync("Saved", withDismissAction: true,
                    duration: SnackbarDuration.Indefinite, cancellationToken: TestContext.Current.CancellationToken);
                Advance();
                var presenter = Assert.Single(host.GetVisualDescendants().OfType<SnackbarPresenter>());
                var snackbar = Assert.Single(presenter.GetVisualDescendants().OfType<Snackbar>());
                var button = snackbar.GetVisualDescendants().OfType<Button>().Single(c => c.Name == "PART_DataDismiss");
                var tooltipBox = snackbar.GetVisualDescendants().OfType<TooltipBox>().Single(c => c.Name == "PART_DismissTooltip");
                var tooltip = Assert.IsType<PlainTooltip>(tooltipBox.Tooltip);
                Assert.Equal(alert, Name(presenter));
                Assert.Equal(dismiss, snackbar.DismissActionText);
                Assert.Equal(dismiss, Name(button));
                Assert.Equal(dismiss, tooltip.Content);
                AssertOwnerName(host, presenter, alert);
                snackbar.DismissActionText = "Hide this message";
                Assert.Equal("Hide this message", Name(button));
                Assert.Equal("Hide this message", tooltip.Content);
                AssertExplicitName(button, "Hide this message");
                snackbar.ClearValue(Snackbar.DismissActionTextProperty);
                Assert.Equal(dismiss, Name(button));
                Assert.Equal(dismiss, tooltip.Content);
                ((IInvokeProvider)ControlAutomationPeer.CreatePeerForElement(button)!).Invoke();
                Advance();
                Assert.Equal(SnackbarResult.Dismissed, await result.WaitAsync(TimeSpan.FromSeconds(2)));

                AssertExplicitName(drawer, navigationMenu);
                AssertExplicitName(sheet, navigationMenu);
                AssertExplicitName(Assert.Single(drawer.GetVisualDescendants().OfType<DrawerScrim>()), closeDrawer);

                dialog.IsOpen = true;
                Advance();
                var pane = Assert.Single(window.GetVisualDescendants().OfType<DialogPresenter>(), p => p.IsEffectivelyVisible);
                AssertOwnerName(dialog, pane, dialogName);
            }
            finally { window.Close(); }

            void Advance()
            {
                for (var frame = 0; frame < 32; frame++)
                {
                    clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
                    window.UpdateLayout();
                    Dispatcher.UIThread.RunJobs();
                }
            }
        }
        finally { CultureInfo.CurrentUICulture = oldCulture; }
    }

    [AvaloniaFact]
    public async Task ReusedSnackbarReadsNewMessageCultureWithoutReplacingAnExplicitLabel()
    {
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        var snackbar = new Snackbar();
        var window = DialogTests.Show(snackbar);
        try
        {
            var state = new SnackbarHostState();
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fr-FR");
            await Show("Fermer");
            var dismissStyle = new Style(s => s.OfType<Snackbar>())
            {
                Setters = { new Setter(Snackbar.DismissActionTextProperty, "Styled dismiss") }
            };
            snackbar.Styles.Add(dismissStyle);
            snackbar.ApplyStyling();
            AssertCloseLabel("Styled dismiss");
            snackbar.Styles.Remove(dismissStyle);
            snackbar.ApplyStyling();
            AssertCloseLabel("Fermer");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            await Show("Dismiss");
            snackbar.DismissActionText = "Hide message";
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("zh-CN");
            await Show("Hide message");
            snackbar.ClearValue(Snackbar.DismissActionTextProperty);
            AssertCloseLabel("关闭");

            void AssertCloseLabel(string expected)
            {
                var close = snackbar.GetVisualDescendants().OfType<Button>().Single(c => c.Name == "PART_DataDismiss");
                var tooltipBox = snackbar.GetVisualDescendants().OfType<TooltipBox>().Single(c => c.Name == "PART_DismissTooltip");
                Assert.Equal(expected, Name(close));
                Assert.Equal(expected, Assert.IsType<PlainTooltip>(tooltipBox.Tooltip).Content);
            }

            async Task Show(string expected)
            {
                var request = state.ShowSnackbarAsync("Saved", withDismissAction: true,
                    cancellationToken: TestContext.Current.CancellationToken);
                snackbar.Data = state.CurrentSnackbarData;
                Assert.Equal(expected, snackbar.DismissActionText);
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                AssertCloseLabel(expected);
                snackbar.Data!.Dismiss();
                await request.WaitAsync(TimeSpan.FromSeconds(2));
            }
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
            window.Close();
        }
    }

    private static string? Name(Control control) => ControlAutomationPeer.CreatePeerForElement(control)!.GetName();

    private static void AssertExplicitName(Control control, string fallback)
    {
        Assert.Equal(fallback, Name(control));
        AutomationProperties.SetName(control, "My label");
        Assert.Equal("My label", Name(control));
        control.ClearValue(AutomationProperties.NameProperty);
        Assert.Equal(fallback, Name(control));
    }

    private static void AssertOwnerName(Control owner, Control pane, string fallback)
    {
        Assert.Equal(fallback, Name(pane));
        var style = new Style(s => s.Is<Control>())
        {
            Setters = { new Setter(AutomationProperties.NameProperty, "Styled pane") }
        };
        pane.Styles.Add(style);
        pane.ApplyStyling();
        Assert.Equal("Styled pane", Name(pane));
        var label = new TextBlock { Text = "Bound owner" };
        using (owner.Bind(AutomationProperties.NameProperty, label.GetObservable(TextBlock.TextProperty)))
        {
            Assert.Equal("Styled pane", Name(pane));
            pane.Styles.Remove(style);
            pane.ApplyStyling();
            Assert.Equal("Bound owner", Name(pane));
            var peer = ControlAutomationPeer.CreatePeerForElement(pane)!;
            var changes = new List<(object?, object?)>();
            void NameChanged(object? sender, AutomationPropertyChangedEventArgs e)
            {
                if (e.Property == AutomationElementIdentifiers.NameProperty) changes.Add((e.OldValue, e.NewValue));
            }
            peer.PropertyChanged += NameChanged;
            label.Text = "Changed owner";
            peer.PropertyChanged -= NameChanged;
            Assert.Equal("Changed owner", Name(pane));
            Assert.Equal(("Bound owner", "Changed owner"), Assert.Single(changes));
        }
        Assert.Equal(fallback, Name(pane));
        AutomationProperties.SetName(owner, "My pane");
        AssertExplicitName(pane, "My pane");
        owner.ClearValue(AutomationProperties.NameProperty);
        Assert.Equal(fallback, Name(pane));
    }
}
