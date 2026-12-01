using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Styles;
using Material3Expressive.Tokens;
using SkiaSharp;
using Xunit;

namespace Material3Expressive.Tests;

public sealed class NativeTabThemeTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MaterialOnly_StandaloneItemPresentsItsNativeSlot(bool stripItem)
    {
        var label = new TextBlock { Text = "Destination" };
        var page = new TextBlock { Text = "Page content" };
        TemplatedControl item = stripItem
            ? new TabStripItem { Content = label, IsSelected = true }
            : new TabItem { Header = label, Content = page, IsSelected = true };
        var window = Show(new StackPanel { Children = { item } });
        try
        {
            Assert.NotNull(item.Template);
            Assert.Contains(label, item.GetVisualDescendants());
            Assert.DoesNotContain(page, item.GetVisualDescendants());
            Assert.True(label.Bounds.Height > 0);
            Assert.Equal(48, item.Bounds.Height);

            var indicator = ItemIndicator(item);
            Assert.True(indicator.IsEffectivelyVisible);
            Assert.Equal(3, indicator.Bounds.Height);
            var light = IndicatorPixel(window, indicator);
            window.RequestedThemeVariant = ThemeVariant.Dark;
            Assert.NotEqual(light, IndicatorPixel(window, indicator));

            item.SetValue(SelectingItemsControl.IsSelectedProperty, false);
            Layout(window);
            Assert.False(indicator.IsEffectivelyVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TabStrip_NativeInputPreservesPanelAxesAndFocus(bool vertical, bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var before = new Button { Content = "Before" };
        var first = new TabStripItem { Content = "Weekday" };
        var disabled = new TabStripItem { Content = "Holiday", IsEnabled = false };
        var last = new TabStripItem { Content = "Weekend" };
        var strip = new TabStrip
        {
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            Items = { first, disabled, last },
            SelectedIndex = 0,
        };
        if (vertical)
            strip.ItemsPanel = new FuncTemplate<Panel?>(() => new StackPanel { Orientation = Orientation.Vertical });
        MaterialInteraction.SetFocusFeedback(strip, FocusFeedback.InsetRing);
        var window = Show(new StackPanel { Children = { before, strip } });
        try
        {
            var start = Center(first, window);
            var end = Center(last, window);
            if (vertical)
            {
                Assert.IsType<StackPanel>(strip.ItemsPanelRoot);
                Assert.True(start.Y < end.Y);
            }
            else
            {
                Assert.IsType<WrapPanel>(strip.ItemsPanelRoot);
                Assert.Equal(rtl, start.X > end.X);
            }

            Assert.True(before.Focus());
            Press(window, Key.Tab, PhysicalKey.Tab);
            Assert.True(first.IsFocused);
            for (var frame = 0; frame < 40; frame++)
                clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            var focusRing = Assert.Single(first.GetVisualDescendants().OfType<InsetFocusRingPresenter>());
            Assert.Equal(1f, focusRing.Progress);
            var light = ReadPixel(window, first, new Point(0.5, first.Bounds.Height / 2));
            window.RequestedThemeVariant = ThemeVariant.Dark;

            // WrapPanel uses logical item order even when its layout is mirrored.
            var next = vertical ? (Key.Down, PhysicalKey.ArrowDown) : (Key.Right, PhysicalKey.ArrowRight);
            Press(window, next.Item1, next.Item2);
            Assert.Same(last, strip.SelectedItem);
            Assert.True(last.IsFocused);
            for (var frame = 0; frame < 40; frame++)
                clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.Equal(1f, Assert.Single(last.GetVisualDescendants().OfType<InsetFocusRingPresenter>()).Progress);
            var dark = ReadPixel(window, last, new Point(0.5, last.Bounds.Height / 2));
            Assert.NotEqual(light, dark);
            Assert.True(ItemIndicator(last).IsEffectivelyVisible);
            Assert.False(ItemIndicator(disabled).IsEffectivelyVisible);

            window.MouseDown(start, MouseButton.Right);
            window.MouseUp(start, MouseButton.Right);
            Assert.Same(last, strip.SelectedItem);
            window.MouseDown(start, MouseButton.Left);
            window.MouseUp(start, MouseButton.Left);
            Layout(window);
            Assert.Same(first, strip.SelectedItem);
            Assert.True(ItemIndicator(first).IsEffectivelyVisible);
            Assert.False(ItemIndicator(last).IsEffectivelyVisible);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void TabStrip_GeneratedItemsRespectItemTemplateAndExplicitThemes()
    {
        var strip = new TabStrip
        {
            ItemsSource = new[] { "One", "Two" },
            ItemTemplate = new FuncDataTemplate<string>((item, _) => new TextBlock { Text = $"Route {item}" }),
        };
        var explicitItem = new TabStripItem { Content = "Explicit" };
        var declared = new TabStrip { Items = { explicitItem, new TabStripItem { Content = "Container themed" } } };
        var window = Show(new StackPanel { Children = { strip, declared } });
        try
        {
            var generated = Assert.IsType<TabStripItem>(strip.ContainerFromIndex(1));
            Assert.Equal("Route Two", Assert.IsType<TextBlock>(generated.Presenter!.Child).Text);
            var itemTheme = Theme(window, typeof(TabStripItem));
            var containerTheme = new ControlTheme(typeof(TabStripItem)) { BasedOn = itemTheme };
            containerTheme.Setters.Add(new Setter(TemplatedControl.PaddingProperty, new Thickness(22, 0)));
            strip.ItemContainerTheme = declared.ItemContainerTheme = containerTheme;
            explicitItem.Theme = itemTheme;
            Layout(window);

            generated = Assert.IsType<TabStripItem>(strip.ContainerFromIndex(1));
            Assert.Same(containerTheme, generated.Theme);
            Assert.Equal(new Thickness(22, 0), generated.Padding);
            Assert.Equal("Route Two", Assert.IsType<TextBlock>(generated.Presenter!.Child).Text);
            Assert.Same(itemTheme, explicitItem.Theme);
            Assert.Equal(new Thickness(16, 0), explicitItem.Padding);
            var point = Center(generated, window);
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Assert.Equal("Two", strip.SelectedItem);
            Assert.True(ItemIndicator(generated).IsEffectivelyVisible);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void MaterialTabControl_KeepsItsRowIndicatorAndNamedHeaderForNativePages()
    {
        using var clock = new MotionTestClockScope();
        var icon = new TextBlock { Text = "+" };
        var page = new TextBlock { Text = "Page" };
        var first = new TabItem { Header = "_First", Icon = icon, Content = page };
        var second = new TabItem { Header = "_Second", Content = "Another page" };
        var tabs = new TabControl { Items = { first, second } };
        MaterialInteraction.SetFocusFeedback(tabs, FocusFeedback.InsetRing);
        var window = Show(tabs);
        try
        {
            Assert.Same(Theme(window, "MaterialTabControlTheme"), Theme(window, typeof(TabControl)).BasedOn);
            Assert.Same(Theme(window, "MaterialTabItemTheme"), tabs.ItemContainerTheme);
            Assert.Same(tabs.ItemContainerTheme, first.Theme);
            Assert.Contains(icon, first.GetVisualDescendants());
            Assert.DoesNotContain(page, first.GetVisualDescendants());
            Assert.Same(page, tabs.SelectedContent);
            Assert.False(tabs.GetVisualDescendants().OfType<ContentPresenter>()
                .Single(p => p.Name == "PART_SelectedContentHost2").IsVisible);
            Assert.False(ItemIndicator(first).IsEffectivelyVisible);

            tabs.ItemContainerTheme = Theme(window, typeof(TabItem));
            Layout(window);
            Assert.Same(tabs.ItemContainerTheme, first.Theme);
            Assert.False(ItemIndicator(first).IsEffectivelyVisible);
            Assert.True(Assert.Single(tabs.GetVisualDescendants().OfType<TemplatedControl>(),
                part => part.Name == "PART_Indicator").IsEffectivelyVisible);

            Assert.True(first.Focus());
            Press(window, Key.Right, PhysicalKey.ArrowRight);
            Assert.Same(second, tabs.SelectedItem);
            Assert.Equal("Another page", tabs.SelectedContent);
            Assert.False(ItemIndicator(second).IsEffectivelyVisible);
            for (var frame = 0; frame < 40; frame++)
                clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.Equal(1f, Assert.Single(second.GetVisualDescendants().OfType<InsetFocusRingPresenter>()).Progress);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(Dock.Left, false)]
    [InlineData(Dock.Left, true)]
    [InlineData(Dock.Right, false)]
    [InlineData(Dock.Right, true)]
    [InlineData(Dock.Bottom, false)]
    public void TabItem_UsesNativePlacementWithAnExplicitHostTheme(Dock placement, bool rtl)
    {
        var fluent = new FluentTheme();
        Assert.True(fluent.TryGetResource(typeof(TabControl), ThemeVariant.Light, out var hostTheme));
        var item = new TabItem { Header = "Platform" };
        var tabs = new TabControl
        {
            Theme = Assert.IsType<ControlTheme>(hostTheme),
            TabStripPlacement = placement,
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            Items = { item },
        };
        var window = Show(tabs);
        try
        {
            Assert.Equal(placement, item.TabStripPlacement);
            var indicator = ItemIndicator(item);
            Assert.True(indicator.IsEffectivelyVisible);
            if (placement == Dock.Bottom)
            {
                Assert.Equal(new Size(24, 3), indicator.Bounds.Size);
                Assert.Equal(item.Bounds.Height - 3, indicator.Bounds.Y);
            }
            else
            {
                Assert.Equal(new Size(3, 24), indicator.Bounds.Size);
                Assert.Equal(item.Bounds.Height / 2 - 12, indicator.Bounds.Y);
                var towardLeft = (placement == Dock.Left) != rtl;
                Assert.Equal(towardLeft, Center(indicator, window).X < Center(item, window).X);
            }
        }
        finally { window.Close(); }
    }

    private static ControlTheme Theme(Control item, object key)
    {
        Assert.True(item.TryFindResource(key, out var resource));
        return Assert.IsType<ControlTheme>(resource);
    }

    private static Control ItemIndicator(Control item) =>
        Assert.Single(item.GetVisualDescendants().OfType<Control>(), part => part.Name == "PART_ItemIndicator");

    private static SKColor IndicatorPixel(Window window, Control indicator)
    {
        Layout(window);
        Assert.True(TokenResolver.TryResolve(indicator, MaterialTokens.Comp.TabRow.IndicatorColor,
            window.ActualThemeVariant, out var value));
        var color = Assert.IsType<Color>(value);
        var pixel = ReadPixel(window, indicator, new Point(indicator.Bounds.Width / 2, indicator.Bounds.Height / 2));
        Assert.Equal(new SKColor(color.R, color.G, color.B, color.A), pixel);
        return pixel;
    }

    private static SKColor ReadPixel(Window window, Control item, Point local)
    {
        Layout(window);
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        using var stream = new MemoryStream();
        frame.Save(stream, PngBitmapEncoderOptions.Default);
        stream.Position = 0;
        using var bitmap = SKBitmap.Decode(stream);
        var point = item.TranslatePoint(local, window)!.Value;
        return bitmap.GetPixel((int)point.X, (int)point.Y);
    }

    private static Point Center(Control item, Window window) =>
        item.TranslatePoint(new Point(item.Bounds.Width / 2, item.Bounds.Height / 2), window)!.Value;

    private static void Press(Window window, Key key, PhysicalKey physicalKey)
    {
        window.KeyPress(key, RawInputModifiers.None, physicalKey, null);
        window.KeyRelease(key, RawInputModifiers.None, physicalKey, null);
        Layout(window);
    }

    private static void Layout(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static Window Show(Control content)
    {
        var window = new MotionTestWindow
        {
            Width = 400,
            Height = 280,
            RequestedThemeVariant = ThemeVariant.Light,
        };
        window.Styles.Add(new MaterialTheme());
        window.Content = content;
        window.Show();
        Layout(window);
        return window;
    }
}
