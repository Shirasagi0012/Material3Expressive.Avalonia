using System.Globalization;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class TextMenuThemeTests
{
    [AvaloniaTheory]
    [InlineData("en-US", "Cut", "Copy", "Paste", "Select all")]
    [InlineData("zh-Hans-CN", "剪切", "复制", "粘贴", "全选")]
    [InlineData("zh-Hant-TW", "剪下", "複製", "貼上", "全部選取")]
    public void DesktopTextMenusFollowPlatformLabelsAndRestrictSecureActions(
        string locale, string cut, string copy, string paste, string selectAll)
    {
        using var clock = new MotionTestClockScope();
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(locale);
        try
        {
            var field = new TextBox();
            var secure = new SecureTextField();
            var legacy = new TextBox();
            var selection = new SelectableTextBlock();
            var custom = new MenuFlyout();
            var own = new TextBox { ContextFlyout = custom };
            var window = DialogTests.Show(new StackPanel { Children = { field, secure, legacy, selection, own } }, fluent: true);
            try
            {
                legacy.Theme = (ControlTheme)window.FindResource("MaterialOutlinedSecureTextFieldTheme")!;
                window.UpdateLayout();
                Assert.Equal(new[] { copy }, Labels(selection));
                Assert.Equal(new[] { paste, selectAll }, Labels(secure));
                Assert.Equal(new[] { paste, selectAll }, Labels(legacy));
                Assert.Equal(new[] { cut, copy, paste, selectAll }, Labels(field));
                Assert.Same(custom, own.ContextFlyout);
            }
            finally { window.Close(); }
        }
        finally { CultureInfo.CurrentUICulture = previous; }

        static IEnumerable<string> Labels(Control control) => Assert.IsType<MenuFlyout>(control.ContextFlyout)
            .Items.Cast<MenuItem>().Select(item => Assert.IsType<string>(item.Header));
    }

    [AvaloniaFact]
    public async Task CompiledTextActionsFollowTheSelectionAndReadOnlyState()
    {
        using var clock = new MotionTestClockScope();
        var label = new SelectableTextBlock { Text = "label" };
        var field = new TextBox { Text = "draft" };
        var secret = new SecureTextField { Text = "safe" };
        var window = DialogTests.Show(new StackPanel { Children = { label, field, secret } }, fluent: true);
        try
        {
            var clipboard = window.Clipboard!;
            await clipboard.SetTextAsync("sentinel");
            var copyMenu = Open(label);
            label.SelectionStart = 1;
            label.SelectionEnd = 4;
            Execute(copyMenu, 0);
            Assert.Equal("abe", await clipboard.TryGetTextAsync());
            copyMenu.Hide();

            var edit = Open(field);
            field.SelectionStart = 0;
            field.SelectionEnd = 3;
            field.IsReadOnly = true;
            Assert.False(edit.Items.Cast<MenuItem>().First().IsEnabled);
            Assert.False(edit.Items.Cast<MenuItem>().ElementAt(2).IsEnabled);
            Execute(edit, 1);
            Assert.Equal("dra", await clipboard.TryGetTextAsync());
            field.IsReadOnly = false;
            field.SelectionStart = 1;
            Execute(edit, 0);
            Assert.Equal("ra", await clipboard.TryGetTextAsync());
            Assert.Equal("dft", field.Text);
            edit.Hide();

            var paste = Open(secret);
            secret.SelectAll();
            Execute(paste, 0);
            Assert.Equal("ra", secret.Text);
            Assert.Equal("ra", await clipboard.TryGetTextAsync());
            paste.Hide();
        }
        finally { window.Close(); }

        static MenuFlyout Open(Control target)
        {
            var menu = Assert.IsType<MenuFlyout>(target.ContextFlyout);
            menu.Popup.ShouldUseOverlayLayer = true;
            menu.ShowAt(target);
            Dispatcher.UIThread.RunJobs();
            return menu;
        }

        static void Execute(MenuFlyout menu, int index)
        {
            var item = Assert.IsType<MenuItem>(menu.Items[index]);
            Assert.True(item.IsEnabled);
            Assert.NotNull(item.Command);
            item.Command.Execute(null);
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelectAllUsesTheCurrentOwnerAndDisablesForEmptyOrFullSelections(bool secure)
    {
        using var clock = new MotionTestClockScope();
        TextBox Create() => secure ? new SecureTextField() : new StateTextField();
        var first = Create();
        var second = Create();
        first.Text = "12345";
        var window = DialogTests.Show(new StackPanel { Children = { first, second } }, fluent: true);
        try
        {
            var menu = Assert.IsType<MenuFlyout>(first.ContextFlyout);
            Assert.Equal(secure ? 2 : 4, menu.Items.Count);
            menu.Popup.ShouldUseOverlayLayer = true;
            var all = menu.Items.Cast<MenuItem>().Last();
            menu.ShowAt(first);
            Dispatcher.UIThread.RunJobs();
            Assert.True(all.IsEnabled);
            Assert.NotNull(all.Command);
            all.Command.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((0, 5), (first.SelectionStart, first.SelectionEnd));
            Assert.False(all.IsEnabled);
            first.SelectionStart = 5;
            first.SelectionEnd = 0;
            Assert.False(all.IsEnabled);
            first.SelectionStart = 2;
            Assert.True(all.IsEnabled);
            menu.Hide();
            menu.ShowAt(second);
            Dispatcher.UIThread.RunJobs();
            Assert.False(all.IsEnabled);
            second.Text = "ab";
            second.SelectionStart = second.SelectionEnd = 1;
            Assert.True(all.IsEnabled);
            all.Command!.Execute(null);
            Assert.Equal((0, 2), (second.SelectionStart, second.SelectionEnd));
            Assert.Equal(2, Math.Abs(first.SelectionEnd - first.SelectionStart));
            menu.Hide();
        }
        finally { window.Close(); }
    }
}
