using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Styles;
using Material3Expressive.Tokens;
using Xunit;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Tests;

public class ComboBoxDensityTests
{
    [AvaloniaFact]
    public void OpenExpressiveMenuUsesScopedMinimaAndKeepsTheStandardMenuTokenOverrides()
    {
        using var clock = new MotionTestClockScope();
        var box = Combo();
        var baseline = Combo();
        MaterialComboBox.SetMenuVariant(baseline, ComboBoxMenuVariant.Baseline);
        var sibling = Combo();
        var menuItem = new MenuItem { Header = "File" };
        var menu = new Menu { Items = { menuItem } };
        var scope = new StackPanel { Children = { menu, box, baseline } };
        var resources = new MaterialResource();
        scope.Resources.MergedDictionaries.Add(resources);
        var window = Show(new StackPanel { Children = { scope, sibling } });
        try
        {
            var menuBarChrome = Part<MenuItemChrome>(menuItem);
            Assert.Equal(48, menuBarChrome.MinimumContainerWidth);
            var popup = Open(box, window, clock);
            AssertRows(box, popup, rowHeight: 48, surfaceHeight: 44, fullRows: 5);

            scope.Resources[Comp.Menu.VerticalItemHeight] = 42d;
            box.Resources[Comp.Menu.MinimumInteractiveSize] = 54d;
            Settle(window, clock);
            AssertRows(box, popup, rowHeight: 54, surfaceHeight: 42, fullRows: 4);
            resources.Children.Add(new CompactDensityTokenSource());
            Settle(window, clock);
            AssertRows(box, popup, rowHeight: 54, surfaceHeight: 42, fullRows: 4, viewportHeight: 252);
            Assert.Equal(28, menuBarChrome.MinimumContainerWidth);
            Assert.Equal(28, menuBarChrome.MinimumContainerHeight);
            scope.Resources.Remove(Comp.Menu.VerticalItemHeight);
            box.Resources.Remove(Comp.Menu.MinimumInteractiveSize);
            Settle(window, clock);
            AssertRows(box, popup, rowHeight: 28, surfaceHeight: 28, fullRows: 9, viewportHeight: 252);

            box.Resources[Comp.ComboBox.ItemMinimumContainerHeight] = 46d;
            box.Resources[Comp.ComboBox.ItemMinimumInteractiveHeight] = 48d;
            Settle(window, clock);
            AssertRows(box, popup, rowHeight: 48, surfaceHeight: 46, fullRows: 5, viewportHeight: 252);
            Close(box, popup, window, clock);
            AssertRows(box, Open(box, window, clock), rowHeight: 48, surfaceHeight: 46, fullRows: 5, viewportHeight: 252);
            box.Resources.Remove(Comp.ComboBox.ItemMinimumContainerHeight);
            box.Resources.Remove(Comp.ComboBox.ItemMinimumInteractiveHeight);
            Settle(window, clock);
            AssertRows(box, popup, rowHeight: 28, surfaceHeight: 28, fullRows: 9, viewportHeight: 252);
            resources.Children.Clear();
            Settle(window, clock);
            AssertRows(box, popup, rowHeight: 48, surfaceHeight: 44, fullRows: 5);
            Close(box, popup, window, clock);
            resources.Children.Add(new CompactDensityTokenSource());
            AssertRows(box, Open(box, window, clock), rowHeight: 28, surfaceHeight: 28, fullRows: 9, viewportHeight: 252);
            Close(box, popup, window, clock);

            var baselinePopup = Open(baseline, window, clock);
            AssertRows(baseline, baselinePopup, rowHeight: 28, surfaceHeight: 28, fullRows: 9, viewportHeight: 252);
            Close(baseline, baselinePopup, window, clock);
            AssertRows(sibling, Open(sibling, window, clock), rowHeight: 48, surfaceHeight: 44, fullRows: 5);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompactAdjacentRowsSelectOnMouseOrTouchRelease(bool touch)
    {
        using var clock = new MotionTestClockScope();
        var box = Combo();
        AddCompact(box);
        var window = Show(box);
        try
        {
            foreach (var (offset, index) in new[] { (-1d, 1), (1d, 2) })
            {
                box.SelectedIndex = 0;
                var anchor = box.TranslatePoint(new Rect(box.Bounds.Size).Center, window)!.Value;
                window.MouseDown(anchor, MouseButton.Left);
                window.MouseUp(anchor, MouseButton.Left);
                Settle(window, clock);
                var popup = Part<Popup>(box);
                Assert.True(popup.IsOpen);
                Assert.Contains(popup.Child!.GetVisualAncestors(), visual => visual is OverlayPopupHost);
                var row = (ComboBoxItem)box.ContainerFromIndex(2)!;
                var point = row.TranslatePoint(new Point(32, offset), window)!.Value;
                if (touch)
                {
                    using var contact = window.TouchBegin(point);
                    Assert.Equal(0, box.SelectedIndex);
                    window.TouchEnd(contact, point);
                }
                else
                {
                    window.MouseDown(point, MouseButton.Left);
                    Assert.Equal(0, box.SelectedIndex);
                    window.MouseUp(point, MouseButton.Left);
                }
                Assert.Equal(index, box.SelectedIndex);
                Assert.False(box.IsDropDownOpen);
                Settle(window, clock);
                Assert.False(popup.IsOpen);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CompactMenuKeepsKeyboardFocusAndSelectionBehavior()
    {
        using var clock = new MotionTestClockScope();
        var box = Combo();
        AddCompact(box);
        var window = Show(box);
        try
        {
            Assert.True(box.Focus());
            KeyStroke(Key.F4);
            Assert.True(box.IsDropDownOpen);
            Assert.True(((ComboBoxItem)box.ContainerFromIndex(0)!).IsFocused);

            KeyStroke(Key.Down);
            Assert.True(((ComboBoxItem)box.ContainerFromIndex(1)!).IsFocused);
            Assert.Equal(0, box.SelectedIndex);
            KeyStroke(Key.Enter);
            Assert.Equal(1, box.SelectedIndex);
            Assert.False(Part<Popup>(box).IsOpen);
            Assert.True(box.IsFocused);

            KeyStroke(Key.F4);
            Assert.True(((ComboBoxItem)box.ContainerFromIndex(1)!).IsFocused);
            KeyStroke(Key.Down);
            Assert.True(((ComboBoxItem)box.ContainerFromIndex(2)!).IsFocused);
            KeyStroke(Key.Escape);
            Assert.Equal(1, box.SelectedIndex);
            Assert.False(Part<Popup>(box).IsOpen);
            Assert.True(box.IsFocused);
        }
        finally { window.Close(); }

        void KeyStroke(Key key)
        {
            window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
            window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
            Settle(window, clock);
        }
    }

    [AvaloniaFact]
    public void CompactRtlRowGrowsForWrappedAndSupportingText()
    {
        using var clock = new MotionTestClockScope();
        var row = new ComboBoxItem
        {
            Content = "A long option with room to wrap over several lines",
            ContentTemplate = new FuncDataTemplate<string>((text, _) => new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }),
        };
        AutomationProperties.SetName(row, "Long option");
        MenuAppearance.SetSupportingText(row, "Supporting details");
        var box = new ComboBox { Width = 200, FlowDirection = FlowDirection.RightToLeft, Items = { row } };
        var window = Show(box);
        try
        {
            box.SelectedIndex = 0;
            Open(box, window, clock);
            var surface = Part<MaterialSurface>(row);
            var label = Part<ContentPresenter>(row, "PART_ContentPresenter");
            var support = Part<ContentPresenter>(row, "PART_SupportingPresenter");
            var check = Part<Viewbox>(row, "PART_Check");
            var height = row.Bounds.Height;
            var fontSize = label.FontSize;
            var checkSize = check.Bounds.Size;
            AddCompact(box);
            Settle(window, clock);

            Assert.True(height > 48);
            Assert.InRange(row.Bounds.Height, 29, height);
            Assert.Equal(16, fontSize);
            Assert.Equal(13, label.FontSize);
            Assert.Equal(new Size(20, 20), checkSize);
            Assert.Equal(new Size(18, 18), check.Bounds.Size);
            Assert.Equal(new Thickness(8, 0), row.Padding);
            box.Resources[Sys.TypeScale.FontScale] = 1.25d;
            Settle(window, clock);
            Assert.Equal(16.25, label.FontSize);
            Assert.Equal(FlowDirection.RightToLeft, row.FlowDirection);
            Assert.True(label.TranslatePoint(new Point(0, label.Bounds.Height), surface)!.Value.Y <=
                support.TranslatePoint(default, surface)!.Value.Y);
            Assert.True(support.TranslatePoint(new Point(0, support.Bounds.Height), surface)!.Value.Y <= surface.Bounds.Height);
            var peer = ControlAutomationPeer.CreatePeerForElement(row)!;
            Assert.Equal("Long option", peer.GetName());
            Assert.Equal(AutomationControlType.ComboBoxItem, peer.GetAutomationControlType());
        }
        finally { window.Close(); }
    }

    private static ComboBox Combo() => new()
    {
        Width = 200, MaxDropDownHeight = 256, SelectedIndex = 0,
        ItemsSource = Enumerable.Range(1, 12).Select(index => $"Option {index}").ToArray(),
    };

    private static void AddCompact(Control scope)
    {
        var resources = new MaterialResource();
        resources.Children.Add(new CompactDensityTokenSource());
        scope.Resources.MergedDictionaries.Add(resources);
    }

    private static Window Show(Control content)
    {
        var window = new MotionTestWindow { Width = 620, Height = 640 };
        window.Styles.Add(new MaterialTheme());
        window.Content = new StackPanel { Margin = new Thickness(24), Children = { content } };
        window.Show();
        window.UpdateLayout();
        return window;
    }

    private static Popup Open(ComboBox box, Window window, MotionTestClockScope clock)
    {
        box.IsDropDownOpen = true;
        Settle(window, clock);
        var popup = Part<Popup>(box);
        Assert.True(popup.IsOpen);
        return popup;
    }

    private static void Close(ComboBox box, Popup popup, Window window, MotionTestClockScope clock)
    {
        box.IsDropDownOpen = false;
        Settle(window, clock);
        Assert.False(popup.IsOpen);
    }

    private static void AssertRows(ComboBox box, Popup popup, double rowHeight, double surfaceHeight, int fullRows,
        double viewportHeight = 240)
    {
        var scroll = Part<ScrollViewer>(popup.Child!);
        var viewport = Assert.IsAssignableFrom<Control>(scroll.Presenter);
        var row = (ComboBoxItem)box.ContainerFromIndex(0)!;
        Assert.Equal(viewportHeight, scroll.Viewport.Height);
        Assert.Equal(rowHeight, row.Bounds.Height);
        Assert.Equal(surfaceHeight, Part<MaterialSurface>(row).Bounds.Height);
        Assert.Equal(fullRows, viewport.GetVisualDescendants().OfType<ComboBoxItem>().Count(item =>
            item.Bounds.Height > 0 && item.TranslatePoint(default, viewport) is { } origin &&
            origin.Y >= -.001 && origin.Y + item.Bounds.Height <= viewport.Bounds.Height + .001));
    }

    private static T Part<T>(Control root, string? name = null) where T : Control =>
        root.GetVisualDescendants().OfType<T>().Single(control => name is null || control.Name == name);

    private static void Settle(Window window, MotionTestClockScope clock)
    {
        for (var i = 0; i < 24; i++)
        {
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            window.UpdateLayout();
        }
        Dispatcher.UIThread.RunJobs();
    }
}
