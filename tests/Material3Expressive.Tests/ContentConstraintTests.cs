using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Threading;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;
using Xunit;

namespace Material3Expressive.Tests;

public class ContentConstraintTests
{
    [AvaloniaFact]
    public void SurfaceBoundsApplyInsidePaddingAndMarginWithoutReplacingLiveBindings()
    {
        var source = new Border { Width = 32, Height = 90 };
        var content = new Border
        {
            [!Control.WidthProperty] = source[!Control.WidthProperty],
            [!Control.HeightProperty] = source[!Control.HeightProperty],
            Margin = new Thickness(3, 4)
        };
        var owner = new MaterialSurface
        {
            Width = 120, Height = 64, Padding = new Thickness(8), Child = content
        };
        Layout(owner);
        Assert.Equal(new Size(98, 40), content.Bounds.Size);
        Assert.Equal(32, content.Width);
        Assert.Equal(90, content.Height);
        source.Width = 180;
        source.Height = 25;
        Layout(owner);
        Assert.Equal(new Size(98, 40), content.Bounds.Size);
        Assert.Equal(180, content.Width);
        Assert.Equal(25, content.Height);
        owner.Width = owner.Height = double.NaN;
        Layout(owner);
        Assert.Equal(new Size(180, 25), content.Bounds.Size);
        Assert.False(content.IsSet(Control.MaxWidthProperty));
        Assert.False(content.IsSet(Control.MinHeightProperty));
        owner.Width = 64;
        owner.Height = 100;
        Layout(owner);
        Assert.Equal(new Size(42, 76), content.Bounds.Size);
        owner.Child = null;
        Assert.False(content.IsSet(Control.MaxWidthProperty));
        Assert.False(content.IsSet(Control.MinHeightProperty));
        source.Width = 53;
        source.Height = 33;
        Layout(content);
        Assert.Equal(new Size(53, 33), content.Bounds.Size);
    }

    [AvaloniaTheory]
    [InlineData("click")]
    [InlineData("select")]
    [InlineData("toggle")]
    public void TemplateUsesOwnerConstraintsAndReleasesOldContent(string kind)
    {
        using var clock = new MotionTestClockScope();
        ClickableSurface owner = kind switch
        {
            "select" => new SelectableSurface(),
            "toggle" => new ToggleableSurface(),
            _ => new ClickableSurface()
        };
        owner.Width = 120;
        owner.Height = 64;
        owner.Padding = new Thickness(8);
        var first = new Border { Width = 32, Height = 24 };
        owner.Content = first;
        var window = DialogTests.Show(owner);
        try
        {
            Assert.Equal(new Size(104, 48), first.Bounds.Size);
            owner.HorizontalContentAlignment = HorizontalAlignment.Left;
            window.UpdateLayout();
            Assert.Equal(new Size(32, 48), first.Bounds.Size);
            var second = new Border { Width = 164, Height = 88 };
            owner.Content = second;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Equal(new Size(104, 48), second.Bounds.Size);
            Assert.False(first.IsSet(Control.MinHeightProperty));
            owner.Width = owner.Height = double.NaN;
            owner.MinHeight = 110;
            window.UpdateLayout();
            Assert.Equal(new Size(164, 94), second.Bounds.Size);
            owner.MinHeight = 0;
            window.UpdateLayout();
            Assert.Equal(new Size(164, 88), second.Bounds.Size);
            owner.Content = first;
            owner.Padding = default;
            window.UpdateLayout();
            Assert.Equal(new Size(32, 24), first.Bounds.Size);
            Assert.Equal(new Size(48, 48), owner.Bounds.Size);
            Assert.False(second.IsSet(Control.MaxWidthProperty));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ColumnUsesRemainingHeightAndWeightedBoxConsumesItsOwnMinimum()
    {
        var first = new Border { Width = 32, Height = 24 };
        var large = new Border { Width = 120, Height = 90 };
        var last = new CardColumnItem { Child = large, Weight = 1 };
        var column = new CardColumn { Width = 72, Height = 52, Children = { first, last } };
        Layout(column);
        Assert.Equal(new Size(32, 24), first.Bounds.Size);
        Assert.Equal(new Size(72, 28), last.Bounds.Size);
        Assert.Equal(new Size(72, 28), large.Bounds.Size);
        column.Height = 24;
        Layout(column);
        Assert.Equal(0, large.Bounds.Height);
        column.Height = 180;
        Layout(column);
        Assert.Equal(156, last.Bounds.Height);
        Assert.Equal(90, large.Bounds.Height);
        column.Children.Remove(last);
        Layout(last);
        Assert.Equal(new Size(120, 90), large.Bounds.Size);
    }

    [AvaloniaFact]
    public void ExplicitSizeCannotEscapeAnUnchangedDesiredSizeAndNativeLimitsAreRestored()
    {
        var child = new Border { Width = 29, Height = 13, MinHeight = 20, MaxWidth = 90 };
        var owner = new MinimumInteractiveComponent { MaxWidth = 29, MaxHeight = 18, Child = child };
        var window = DialogTests.Show(owner);
        try
        {
            Assert.Equal(new Size(29, 18), child.Bounds.Size);
            child.Width = 82;
            window.UpdateLayout();
            Assert.Equal(new Size(29, 18), child.Bounds.Size);
            child.Width = 16;
            window.UpdateLayout();
            Assert.Equal(new Size(16, 18), child.Bounds.Size);
            child.Width = 100;
            owner.Child = null;
            Assert.Equal(90, child.MaxWidth);
            Assert.Equal(20, child.MinHeight);
            Layout(child);
            Assert.Equal(new Size(90, 20), child.Bounds.Size);
        }
        finally { window.Close(); }
    }

    private static void Layout(Control owner)
    {
        owner.Measure(new Size(400, 300));
        owner.Arrange(new Rect(owner.DesiredSize));
    }
}
