using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Overlays;
using Xunit;

namespace Material3Expressive.Tests;

public class OverlayMountTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CollapsingTheModalRailUnmountsTheExpandedHeaderAndItsWindowHosts(bool hide)
    {
        using var clock = new MotionTestClockScope();
        var nested = OpenDialog(new Button { Content = "Nested" });
        var rail = new ModalWideNavigationRail
        {
            HideOnCollapse = hide, State = new WideNavigationRailState(WideNavigationRailValue.Expanded),
            ExpandedHeader = new Grid { Width = 48, Height = 48, Children = { nested } },
            Items = { new WideNavigationRailItem { Icon = new Border { Width = 24, Height = 24 } } }
        };
        var window = DialogTests.Show(new Grid { Children = { rail } });
        try
        {
            Settle(clock, window);
            Assert.True(nested.IsPresented);
            Assert.Equal(2, window.GetVisualDescendants().OfType<OverlayPopupHost>().Count());
            _ = rail.State.CollapseAsync();
            Settle(clock, window);
            Assert.False(rail.IsModalVisible);
            Assert.False(nested.IsAttachedToVisualTree());
            Assert.True(nested.IsOpen);
            Assert.False(nested.IsPresented);
            Assert.Empty(window.GetVisualDescendants().OfType<OverlayPopupHost>());
            _ = rail.State.ExpandAsync();
            Settle(clock, window);
            Assert.True(nested.IsPresented);
            Assert.Equal(2, window.GetVisualDescendants().OfType<OverlayPopupHost>().Count());
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void HidingTheInlineRailRemovesItsLiveHeaderAndItemHosts()
    {
        using var clock = new MotionTestClockScope();
        var menu = OpenDialog(new Button());
        var details = OpenDialog(new Button());
        var item = new WideNavigationRailItem
        {
            Icon = new Grid { Width = 24, Height = 24, Children = { details } }
        };
        var header = new Grid { Width = 48, Height = 48, Children = { menu } };
        var rail = new ModalWideNavigationRail
        {
            Header = header, ExpandedHeader = new Border(), Items = { item }
        };
        var window = DialogTests.Show(new Grid { Children = { rail } });
        try
        {
            Flush(window);
            Assert.True(menu.IsPresented && details.IsPresented);
            rail.HideOnCollapse = true;
            Flush(window);
            Assert.Empty(window.GetVisualDescendants().OfType<OverlayPopupHost>());
            Assert.False(menu.IsAttachedToVisualTree() || details.IsAttachedToVisualTree());
            Assert.True(menu.IsOpen && details.IsOpen);
            _ = rail.State.ExpandAsync();
            Settle(clock, window);
            Assert.True(rail.IsModalVisible && details.IsPresented);
            Assert.False(menu.IsPresented);
            Assert.Equal(2, window.GetVisualDescendants().OfType<OverlayPopupHost>().Count());
            _ = rail.State.CollapseAsync();
            Settle(clock, window);
            Assert.Empty(window.GetVisualDescendants().OfType<OverlayPopupHost>());
            var template = rail.Template;
            rail.Template = null;
            Flush(window);
            Assert.Null(header.GetVisualParent());
            Assert.Null(item.GetVisualParent());
            rail.Template = template;
            rail.HideOnCollapse = false;
            Flush(window);
            Assert.True(menu.IsPresented && details.IsPresented);
            Assert.Equal(2, window.GetVisualDescendants().OfType<OverlayPopupHost>().Count());
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CancelledWindowCloseKeepsNestedModalsUntilTheWindowActuallyDetaches()
    {
        using var clock = new MotionTestClockScope();
        var inner = OpenDialog(new Button());
        var outer = OpenDialog(new Grid { Children = { inner } });
        var window = DialogTests.Show(new Grid { Children = { outer } });
        window.Closing += Cancel;
        window.Close();
        Assert.True(outer.IsPresented && inner.IsPresented);
        Assert.Equal(2, window.GetVisualDescendants().OfType<OverlayPopupHost>().Count());
        window.Closing -= Cancel;
        window.Close();
        Assert.False(inner.IsPresented);
        Assert.False(outer.IsPresented);
        Assert.True(inner.IsOpen && outer.IsOpen);
        Assert.Null(window.MotionRoot.Diagnostics.LastError);

        static void Cancel(object? sender, WindowClosingEventArgs e) => e.Cancel = true;
    }

    [AvaloniaFact]
    public void InitiallyOpenNestedDialogsAndTooltipMountOnceInOwnerOrder()
    {
        using var clock = new MotionTestClockScope();
        var input = new Button { Content = "Input" };
        var tip = new TooltipBox
        {
            Content = input, Tooltip = new PlainTooltip { Content = "Hint" },
            State = new(initialIsVisible: true, isPersistent: true, mutatorMutex: new())
        };
        var inner = OpenDialog(tip);
        var outer = OpenDialog(new Grid { Children = { inner } });
        var window = DialogTests.Show(new Grid { Children = { outer } });
        try
        {
            Assert.True(outer.IsPresented && inner.IsPresented && tip.IsPresented);
            Assert.True(input.IsFocused);
            Assert.Equal(3, window.GetVisualDescendants().OfType<OverlayPopupHost>().Count());
            outer.IsOpen = false;
            Flush(window);
            Assert.False(inner.IsPresented);
            Assert.False(tip.IsPresented);
            Assert.Empty(window.GetVisualDescendants().OfType<OverlayPopupHost>());
            outer.IsOpen = true;
            Flush(window);
            Assert.True(inner.IsPresented && tip.IsPresented);
            Assert.Equal(3, window.GetVisualDescendants().OfType<OverlayPopupHost>().Count());
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void NestedRequestMayBeWithdrawnOrDetachedBeforeLoaded(bool remove)
    {
        using var clock = new MotionTestClockScope();
        var inner = OpenDialog(new Button());
        var page = new Grid { Children = { inner } };
        var outer = OpenDialog(page);
        outer.IsOpen = false;
        var window = DialogTests.Show(new Grid { Children = { outer } });
        try
        {
            outer.IsOpen = true;
            window.UpdateLayout();
            Assert.True(inner.IsAttachedToVisualTree());
            Assert.False(inner.IsPresented);
            if (remove) page.Children.Remove(inner);
            else inner.IsOpen = false;
            Flush(window);
            Assert.False(inner.IsPresented);
            Assert.Single(window.GetVisualDescendants().OfType<OverlayPopupHost>());
            if (remove) page.Children.Add(inner);
            else inner.IsOpen = true;
            Flush(window);
            Assert.True(inner.IsPresented);
            Assert.Equal(2, window.GetVisualDescendants().OfType<OverlayPopupHost>().Count());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ClosedDialogMayReplaceItsTemplateAndReleaseAnExplicitChild()
    {
        using var clock = new MotionTestClockScope();
        var editor = new TextBox { Text = "retained" };
        var first = OpenDialog(editor);
        var second = OpenDialog(new Button());
        second.IsOpen = false;
        var window = DialogTests.Show(new Grid { Children = { first, second } });
        try
        {
            var template = first.Template;
            first.IsOpen = false;
            first.Template = null;
            Flush(window);
            Assert.False(editor.IsAttachedToVisualTree());
            first.Template = template;
            first.IsOpen = true;
            Flush(window);
            Assert.True(editor.IsAttachedToVisualTree());
            first.IsOpen = false;
            first.Content = null;
            second.Content = editor;
            second.IsOpen = true;
            Flush(window);
            Assert.True(editor.IsAttachedToVisualTree());
            Assert.Equal("retained", editor.Text);
            Assert.True(editor.IsFocused);
            Assert.Single(window.GetVisualDescendants().OfType<OverlayPopupHost>());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void RemovingLiveTemplateReleasesAllDialogSlotsAndKeepsOpenRequest()
    {
        using var clock = new MotionTestClockScope();
        var body = new TextBox { Text = "body" };
        var confirm = new Button { Content = "OK" };
        var dialog = new AlertDialog { Content = body, ConfirmButton = confirm, IsOpen = true };
        var window = DialogTests.Show(new Grid { Children = { dialog } });
        try
        {
            var template = dialog.Template;
            Assert.True(body.IsAttachedToVisualTree() && confirm.IsAttachedToVisualTree());
            dialog.Template = null;
            Flush(window);
            Assert.True(dialog.IsOpen);
            Assert.False(dialog.IsPresented);
            Assert.Null(body.GetVisualParent());
            Assert.Null(confirm.GetVisualParent());
            Assert.Empty(window.GetVisualDescendants().OfType<OverlayPopupHost>());
            dialog.Template = template;
            Flush(window);
            Assert.True(body.IsAttachedToVisualTree() && confirm.IsAttachedToVisualTree());
            Assert.Equal("body", body.Text);
            Assert.Single(window.GetVisualDescendants().OfType<OverlayPopupHost>());
        }
        finally { window.Close(); }
    }

    private static Dialog OpenDialog(Control content) =>
        new() { IsOpen = true, Content = content, AnimateTransition = false, Width = 280, Height = 160 };

    private static void Settle(MotionTestClockScope clock, Window window)
    {
        for (var i = 0; i < 60; i++)
        {
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Flush(window);
        }
    }

    private static void Flush(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }
}
