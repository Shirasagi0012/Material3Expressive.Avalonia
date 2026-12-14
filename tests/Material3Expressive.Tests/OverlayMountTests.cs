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

    private static void Flush(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }
}
