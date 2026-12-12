using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class NavigationSelectionAnimationTests
{
    [AvaloniaFact]
    public void BarAndRail_KeepMatchingSelectionTracks_DuringReversalAndDisable()
    {
        using var clock = new MotionTestClockScope();
        var barItem = new NavigationBarItem { Label = "Bar", Icon = new Border { Width = 24, Height = 24 } };
        var railItem = new NavigationRailItem { Label = "Rail", Icon = new Border { Width = 24, Height = 24 } };
        var window = new MotionTestWindow
        {
            Width = 300,
            Height = 240
        };
        window.Styles.Add((Avalonia.Styling.Styles)AvaloniaXamlLoader.Load(
            new Uri("avares://Material3Expressive/MaterialTheme.axaml")));
        window.Content = new StackPanel { Children = { barItem, railItem } };

        try
        {
            window.Show();
            window.UpdateLayout();
            var barLayout = barItem.GetVisualDescendants().OfType<NavigationBarItemLayout>().Single();
            var railLayout = railItem.GetVisualDescendants().OfType<NavigationRailItemLayout>().Single();

            AssertMatchingFrames(1);
            barItem.IsSelected = railItem.IsSelected = true;
            AssertMatchingFrames(5);
            Assert.InRange(barLayout.AlphaProgress, 0.001f, 0.999f);

            // Reverse before settling, then change only color targets while selection is running.
            barItem.IsSelected = railItem.IsSelected = false;
            AssertMatchingFrames(3);
            barItem.IsEnabled = railItem.IsEnabled = false;
            AssertMatchingFrames(100);
            Assert.Equal(0, barLayout.SizeProgress);
            Assert.Equal(0, barLayout.AlphaProgress);
            Assert.Equal(barItem.DisabledIconColor, ColorOf(barItem, "PART_Icon"));
            Assert.Equal(barItem.DisabledTextColor, ColorOf(barItem, "PART_Label"));

            barItem.IsEnabled = railItem.IsEnabled = true;
            barItem.IsSelected = railItem.IsSelected = true;
            AssertMatchingFrames(100);
            Assert.Equal(1, barLayout.SizeProgress);
            Assert.Equal(1, barLayout.AlphaProgress);
            Assert.Equal(barItem.SelectedIconColor, ColorOf(barItem, "PART_Icon"));
            Assert.Equal(barItem.SelectedTextColor, ColorOf(barItem, "PART_Label"));
            Assert.Null(window.MotionRoot.Diagnostics.LastError);

            void AssertMatchingFrames(int count)
            {
                for (var frame = 0; frame < count; frame++)
                {
                    clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
                    window.UpdateLayout();
                    Assert.Equal(barLayout.AlphaProgress, railLayout.AlphaProgress);
                    Assert.Equal(barLayout.SizeProgress, railLayout.SizeProgress);
                    Assert.Equal(ColorOf(barItem, "PART_Icon"), ColorOf(railItem, "PART_Icon"));
                    Assert.Equal(ColorOf(barItem, "PART_Label"), ColorOf(railItem, "PART_Label"));
                }
            }
        }
        finally
        {
            window.Close();
        }

        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void BarAndRail_InvalidateTheirOwnIndicatorGeometryAndRetainIndependentTargets()
    {
        using var clock = new MotionTestClockScope();
        var bar = new NavigationBarItem { Label = "Bar", Icon = new Border { Width = 24, Height = 24 }, IsSelected = true };
        var rail = new NavigationRailItem { Label = "Rail", Icon = new Border { Width = 24, Height = 24 }, IsSelected = true };
        var window = DialogTests.Show(new StackPanel { Children = { bar, rail } });
        try
        {
            var bottom = bar.GetVisualDescendants().OfType<NavigationBarItemLayout>().Single();
            var side = rail.GetVisualDescendants().OfType<NavigationRailItemLayout>().Single();
            var originalRailWidth = side.Children[0].Bounds.Width;
            bottom.IndicatorWidth = 68;
            Assert.False(bottom.IsMeasureValid);
            Assert.True(side.IsMeasureValid);
            window.UpdateLayout();
            Assert.Equal(68, bottom.Children[0].Bounds.Width);
            Assert.Equal(originalRailWidth, side.Children[0].Bounds.Width);

            side.IndicatorWidth = 42;
            bar.IsSelected = false;
            for (var i = 0; i < 100; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            window.UpdateLayout();
            Assert.Equal(0, bottom.SizeProgress);
            Assert.Equal(1, side.SizeProgress);
            Assert.Equal(42, side.Children[0].Bounds.Width);
            Assert.Equal(68, bottom.IndicatorWidth);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReplacingTemplateDuringSelectionRebindsOnlyCurrentPresenters(bool rail)
    {
        using var clock = new MotionTestClockScope();
        Button item = rail ? new NavigationRailItem { Label = "Home" } : new NavigationBarItem { Label = "Home" };
        var selected = rail ? NavigationRailItem.IsSelectedProperty : NavigationBarItem.IsSelectedProperty;
        var iconColor = rail ? NavigationRailItem.SelectedIconColorProperty : NavigationBarItem.SelectedIconColorProperty;
        var indicatorColor = rail ? NavigationRailItem.IndicatorColorProperty : NavigationBarItem.IndicatorColorProperty;
        var window = DialogTests.Show(item);
        try
        {
            Border Indicator() => item.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_Indicator");
            var original = Indicator();
            clock.SendFrame(TimeSpan.FromSeconds(1));
            item.SetValue(selected, true);
            for (var i = 0; i < 5; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.InRange(original.Opacity, 0.001, 0.999);

            item.Template = new FuncControlTemplate<Button>((_, _) => new Border());
            item.ApplyTemplate();
            window.UpdateLayout();
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.Equal(0, clock.PendingFrameCount);
            var oldBrush = original.Background;
            item.SetValue(iconColor, Colors.Red);
            item.SetValue(indicatorColor, Colors.Green);
            item.ClearValue(TemplatedControl.TemplateProperty);
            item.ApplyTemplate();
            window.UpdateLayout();

            var replacement = Indicator();
            Assert.NotSame(original, replacement);
            Assert.Same(oldBrush, original.Background);
            Assert.Equal(1, replacement.Opacity);
            Assert.Equal(Colors.Green, Assert.IsAssignableFrom<ISolidColorBrush>(replacement.Background).Color);
            Assert.Equal(Colors.Red, ColorOf(item, "PART_Icon"));
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    private static Color ColorOf(Control item, string partName)
    {
        var presenter = item.GetVisualDescendants()
            .OfType<ContentPresenter>()
            .Single(control => control.Name == partName);
        return Assert.IsAssignableFrom<ISolidColorBrush>(presenter.Foreground).Color;
    }
}
