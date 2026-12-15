using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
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
using ComposeAnimation;
using Material3Expressive.Components;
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
            Advance(clock, 5);
            var moving = Center(StripIndicator(strip), window);
            if (vertical)
                Assert.InRange(moving.Y, start.Y + first.Bounds.Height / 2, end.Y + last.Bounds.Height / 2 - 2);
            else
                Assert.InRange(moving.X, Math.Min(start.X, end.X) + 2, Math.Max(start.X, end.X) - 2);

            for (var frame = 0; frame < 40; frame++)
                clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.Equal(1f, Assert.Single(last.GetVisualDescendants().OfType<InsetFocusRingPresenter>()).Progress);
            var dark = ReadPixel(window, last, new Point(0.5, last.Bounds.Height / 2));
            Assert.NotEqual(light, dark);
            Assert.Equal(0, ItemIndicator(last).Opacity);
            Assert.False(ItemIndicator(disabled).IsEffectivelyVisible);
            AssertIndicatorAt(strip, last);

            window.MouseDown(start, MouseButton.Right);
            window.MouseUp(start, MouseButton.Right);
            Assert.Same(last, strip.SelectedItem);
            window.MouseDown(start, MouseButton.Left);
            window.MouseUp(start, MouseButton.Left);
            Layout(window);
            Assert.Same(first, strip.SelectedItem);
            Assert.Equal(0, ItemIndicator(first).Opacity);
            Assert.False(ItemIndicator(last).IsEffectivelyVisible);
            Advance(clock, 40);
            AssertIndicatorAt(strip, first);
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
            AssertIndicatorAt(strip, Assert.IsType<TabStripItem>(strip.ContainerFromIndex(0)));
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
            Assert.Equal(1, ItemIndicator(generated).Opacity);
            Assert.Equal(0, StripIndicator(strip).Opacity);
            AssertIndicatorAt(declared, explicitItem);
            var themedItem = Assert.IsType<TabStripItem>(declared.ContainerFromIndex(1));
            Click(window, themedItem);
            Assert.Equal(0, StripIndicator(declared).Opacity);
            Assert.Equal(1, ItemIndicator(explicitItem).Opacity);
            Assert.True(ItemIndicator(themedItem).IsEffectivelyVisible);
            Assert.Equal(1, ItemIndicator(themedItem).Opacity);
            Click(window, explicitItem);
            AssertIndicatorAt(declared, explicitItem);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TabStrip_ClickAndBoundSelectionRetargetFromTheRunningPositionAndVelocity(bool rebuildScope)
    {
        using var clock = new MotionTestClockScope();
        var first = new TabStripItem { Content = "One", Width = 70 };
        var middle = new TabStripItem { Content = "Two", Width = 110 };
        var last = new TabStripItem { Content = "Three", Width = 130 };
        var selection = new Border { Tag = 0 };
        var strip = new TabStrip { Items = { first, middle, last } };
        using var binding = strip.Bind(SelectingItemsControl.SelectedIndexProperty,
            new Binding(nameof(Control.Tag)) { Source = selection, Mode = BindingMode.TwoWay });
        var window = Show(strip);
        try
        {
            AssertIndicatorAt(strip, first);
            var start = BoundsIn(first, strip);
            var end = BoundsIn(last, strip);
            Click(window, last);
            Assert.Equal(2, Assert.IsType<int>(selection.Tag));
            Assert.Equal(start.Left, BoundsIn(StripIndicator(strip), strip).Left);
            Advance(clock, 5);
            var moving = BoundsIn(StripIndicator(strip), strip);
            Assert.InRange(moving.Left, start.Left + 2, end.Left - 2);
            Assert.InRange(moving.Width, start.Width + 2, end.Width - 2);
            IndicatorPixel(window, StripIndicator(strip));
            if (rebuildScope) await AnimationScope.Get(StripIndicator(strip).GetVisualParent()!).Diagnostics.EndAsync();

            // A layout pass with the same selected slot must preserve the in-flight spring.
            strip.InvalidateArrange();
            Layout(window);
            Assert.Equal(moving, BoundsIn(StripIndicator(strip), strip));

            selection.Tag = 0;
            Layout(window);
            Assert.Same(first, strip.SelectedItem);
            Assert.Equal(moving, BoundsIn(StripIndicator(strip), strip));
            Advance(clock, 2);
            // The spring still travels toward the former target briefly after reversal.
            Assert.True(BoundsIn(StripIndicator(strip), strip).Left > moving.Left);
            Advance(clock, 60);
            AssertIndicatorAt(strip, first);
            Assert.Equal(0, clock.PendingFrameCount);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void TabStrip_WrapSnapsBetweenRowsAndTracksResizeAndRemount()
    {
        using var clock = new MotionTestClockScope();
        var first = new TabStripItem { Content = "One", Width = 80 };
        var second = new TabStripItem { Content = "Two", Width = 80 };
        var third = new TabStripItem { Content = "Three", Width = 80 };
        var fourth = new TabStripItem { Content = "Four", Width = 80 };
        var strip = new TabStrip { Items = { first, second, third, fourth } };
        var host = new StackPanel { Children = { strip } };
        var window = Show(host);
        try
        {
            window.Width = 170;
            Layout(window);
            AssertIndicatorAt(strip, first);
            Assert.Equal(BoundsIn(first, strip).Left, BoundsIn(third, strip).Left);
            Assert.True(BoundsIn(third, strip).Top > BoundsIn(first, strip).Top);
            Click(window, third);
            AssertIndicatorAt(strip, third);

            Click(window, fourth);
            Advance(clock, 5);
            Assert.InRange(BoundsIn(StripIndicator(strip), strip).Left, 2, 78);
            window.Width = 360;
            Layout(window);
            AssertIndicatorAt(strip, fourth);
            Assert.Equal(BoundsIn(first, strip).Top, BoundsIn(fourth, strip).Top);

            Click(window, first);
            Advance(clock, 5);
            var indicator = StripIndicator(strip);
            host.Children.Clear();
            Layout(window);
            Assert.Equal(0, indicator.Opacity);
            Assert.Equal(1, ItemIndicator(first).Opacity);
            host.Children.Add(strip);
            Layout(window);
            AssertIndicatorAt(strip, first);

            var defaultTemplate = strip.Template;
            strip.Template = new FuncControlTemplate<TabStrip>((_, scope) =>
                new ItemsPresenter { Name = "PART_ItemsPresenter", ItemsPanel = strip.ItemsPanel }.RegisterInNameScope(scope));
            Layout(window);
            Assert.Equal(1, ItemIndicator(first).Opacity);
            Assert.DoesNotContain(strip.GetTemplateDescendants().OfType<Control>(), part => part.Name == "PART_Indicator");
            strip.Template = defaultTemplate;
            Layout(window);
            AssertIndicatorAt(strip, first);

            window.Width = 90;
            Layout(window);
            Assert.Equal(BoundsIn(first, strip).Left, BoundsIn(second, strip).Left);
            Click(window, second);
            AssertIndicatorAt(strip, second);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void TabStrip_HidesForAnUnrealizedOrEmptySelectionAndSnapsOnRealization()
    {
        using var clock = new MotionTestClockScope();
        var strip = new TabStrip
        {
            ItemsPanel = new FuncTemplate<Panel?>(() => new VirtualizingStackPanel()),
            AutoScrollToSelectedItem = false,
            ItemsSource = Enumerable.Range(0, 60).Select(index => $"Route {index}").ToArray(),
        };
        var scroll = new ScrollViewer { Content = strip };
        var window = Show(scroll);
        try
        {
            AssertIndicatorAt(strip, Assert.IsType<TabStripItem>(strip.ContainerFromIndex(0)));
            strip.SelectedIndex = 50;
            Layout(window);
            Assert.Null(strip.ContainerFromIndex(50));
            Assert.Equal(0, StripIndicator(strip).Opacity);

            strip.ScrollIntoView(50);
            Layout(window);
            var realized = Assert.IsType<TabStripItem>(strip.ContainerFromIndex(50));
            AssertIndicatorAt(strip, realized);
            Advance(clock, 5);
            AssertIndicatorAt(strip, realized);

            strip.ItemsSource = Array.Empty<string>();
            Layout(window);
            Assert.Equal(-1, strip.SelectedIndex);
            Assert.Equal(0, StripIndicator(strip).Opacity);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(Dock.Top, false)]
    [InlineData(Dock.Bottom, false)]
    [InlineData(Dock.Bottom, true)]
    [InlineData(Dock.Left, false)]
    [InlineData(Dock.Left, true)]
    [InlineData(Dock.Right, false)]
    [InlineData(Dock.Right, true)]
    public void MaterialTabControl_PlacesTheStripOnTheRequestedEdgeAndKeepsNativeSelection(Dock placement, bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var first = new TabItem { Header = "A", Content = "First" };
        var middle = new TabItem { Header = "Middle", IsEnabled = false };
        var last = new TabItem { Header = "Last", Content = "Selected" };
        var tabs = new TabControl
        {
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            TabStripPlacement = placement,
            Items = { first, middle, last },
        };
        var window = Show(tabs);
        try
        {
            var strip = Part("PART_TabRowSurface");
            var page = Part("PART_SelectedContentHost");
            var divider = Part("PART_Divider");
            var row = Part("PART_Indicator");
            var horizontal = placement is Dock.Top or Dock.Bottom;
            Assert.True(strip.Bounds.Width > 0 && strip.Bounds.Height > 0);
            Assert.True(page.Bounds.Width > 0 && page.Bounds.Height > 0);
            var physical = (placement, rtl) switch
            {
                (Dock.Left, true) => Dock.Right,
                (Dock.Right, true) => Dock.Left,
                _ => placement,
            };
            var rail = BoundsInWindow(strip);
            var body = BoundsInWindow(page);
            var line = BoundsInWindow(divider);
            double Inside(Rect bounds) => physical switch
            {
                Dock.Left => bounds.Right, Dock.Right => bounds.Left,
                Dock.Top => bounds.Bottom, _ => bounds.Top,
            };
            Assert.Equal(physical switch
            {
                Dock.Left => body.Left, Dock.Right => body.Right,
                Dock.Top => body.Top, _ => body.Bottom,
            }, Inside(rail));
            Assert.Equal(Inside(rail), Inside(line));
            Assert.Equal(1, horizontal ? line.Height : line.Width);
            Assert.Equal(horizontal ? 3 : 0, TabRowAppearance.GetTabPositions(tabs).Count);
            Assert.Equal(horizontal, row.IsEffectivelyVisible);
            if (horizontal)
            {
                Assert.Equal(Inside(rail), Inside(BoundsInWindow(row)));
                Assert.False(ItemIndicator(first).IsEffectivelyVisible);
                Click(window, last);
            }
            else
            {
                Assert.True(BoundsInWindow(first).Bottom < BoundsInWindow(last).Top);
                Assert.True(first.IsEffectivelyEnabled);
                Assert.True(first.Focus());
                Press(window, Key.Down, PhysicalKey.ArrowDown);
                Assert.False(ItemIndicator(first).IsEffectivelyVisible);
                var indicator = ItemIndicator(last);
                Assert.True(indicator.IsEffectivelyVisible);
                Assert.Equal(new Size(3, 24), indicator.Bounds.Size);
                IndicatorPixel(window, indicator);
            }
            Assert.Same(last, tabs.SelectedItem);
            Assert.Equal("Selected", tabs.SelectedContent);

            Control Part(string name) => tabs.GetTemplateDescendants().OfType<Control>().Single(c => c.Name == name);
            Rect BoundsInWindow(Control control) => BoundsIn(control, window);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void MaterialTabControl_ChangingEdgeRetainsThePageAndSuspendsHorizontalScrolling()
    {
        using var clock = new MotionTestClockScope();
        var tabs = new TabControl();
        var items = Enumerable.Range(0, 8)
            .Select(i => new TabItem { Header = $"Tab {i}", Content = new TextBlock { Text = $"Page {i}" } })
            .ToArray();
        foreach (var item in items) tabs.Items.Add(item);
        var scroll = new TabRowScrollState();
        TabRowAppearance.SetIsScrollable(tabs, true);
        TabRowAppearance.SetScrollState(tabs, scroll);
        var window = Show(tabs);
        try
        {
            var chrome = Assert.Single(tabs.GetVisualDescendants().OfType<TabRowChrome>());
            var hosts = tabs.GetTemplateDescendants().OfType<ContentPresenter>().ToArray();
            Assert.Equal(2, hosts.Length);
            Assert.True(scroll.MaxValue > 100);
            tabs.SelectedIndex = 6;
            Layout(window);
            Advance(clock, 6);
            Layout(window);
            Assert.True(scroll.Value > 0);
            Assert.True(scroll.IsScrollInProgress);

            Move(Dock.Left);
            Assert.False(scroll.IsScrollInProgress);
            Assert.Equal(default, chrome.Scroller.Offset);
            Assert.Empty(TabRowAppearance.GetTabPositions(tabs));
            Assert.True(BoundsIn(items[0], window).Right <= BoundsIn(items[6], window).Left);
            IndicatorPixel(window, ItemIndicator(items[6]));
            scroll.ScrollTo(100);
            Advance(clock, 10);
            Move(Dock.Right);
            Assert.Equal(100, scroll.Value);
            Assert.Equal(default, chrome.Scroller.Offset);
            Assert.Empty(TabRowAppearance.GetTabPositions(tabs));
            Assert.True(items[6].Focus());
            Press(window, Key.Up, PhysicalKey.ArrowUp);
            Assert.Equal(5, tabs.SelectedIndex);
            IndicatorPixel(window, ItemIndicator(items[5]));

            Move(Dock.Bottom);
            Assert.Equal(items.Length, TabRowAppearance.GetTabPositions(tabs).Count);
            Assert.False(ItemIndicator(items[5]).IsEffectivelyVisible);
            Assert.True(chrome.Indicator.IsEffectivelyVisible);
            Advance(clock, 55);
            Layout(window);
            Assert.True(scroll.Value > 100);
            Move(Dock.Top);
            Assert.Equal(scroll.Value, chrome.Scroller.Offset.X);
            Assert.True(items[5].Focus());
            Press(window, Key.Left, PhysicalKey.ArrowLeft);
            Assert.Equal(4, tabs.SelectedIndex);

            void Move(Dock placement)
            {
                var selected = tabs.SelectedItem;
                var page = tabs.SelectedContent;
                tabs.TabStripPlacement = placement;
                Layout(window);
                Assert.Equal(hosts, tabs.GetTemplateDescendants().OfType<ContentPresenter>());
                Assert.Same(selected, tabs.SelectedItem);
                Assert.Same(page, tabs.SelectedContent);
                Assert.Contains(Assert.IsType<TextBlock>(page), tabs.GetVisualDescendants());
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(Dock.Bottom, PageSlide.SlideAxis.Horizontal)]
    [InlineData(Dock.Left, PageSlide.SlideAxis.Vertical)]
    public async Task NativeSlidePaintsBothPagesAndDiscardsTheInterruptedTarget(Dock dock, PageSlide.SlideAxis axis)
    {
        var red = new Border { Background = Brushes.Red };
        var blue = new Border { Background = Brushes.Blue };
        var green = new Border { Background = Brushes.Lime };
        var tabs = new TabControl
        {
            TabStripPlacement = dock,
            PageTransition = new PageSlide(TimeSpan.FromMinutes(1), axis)
            {
                SlideInEasing = new Halfway(), SlideOutEasing = new Halfway(),
            },
            Items =
            {
                new TabItem { Header = "Start", Content = red },
                new TabItem { Header = "Finish", Content = green },
                new TabItem { Header = "Skip", Content = blue },
            },
        };
        var window = Show(tabs);
        try
        {
            var hosts = tabs.GetTemplateDescendants().OfType<ContentPresenter>().ToArray();
            var body = Assert.IsAssignableFrom<Panel>(hosts[0].GetVisualParent());
            Assert.Same(body, hosts[1].GetVisualParent());
            Assert.True(body.ClipToBounds);
            Assert.Equal(SKColors.Red, Pixel(.75));
            tabs.SelectedIndex = 2;
            Layout(window);
            await PumpUntil(() => BoundsIn(blue, body).Position == PointOnAxis(.5, 0));
            Assert.Equal(SKColors.Red, Pixel(.25));
            Assert.Equal(SKColors.Blue, Pixel(.75));

            tabs.PageTransition = new PageSlide(TimeSpan.FromMilliseconds(20), axis);
            tabs.SelectedIndex = 1;
            Layout(window);
            await PumpUntil(() => hosts.Count(h => h.IsVisible) == 1 && green.IsAttachedToVisualTree());
            var current = Assert.Single(hosts, h => h.IsVisible);
            Assert.Same(green, current.Content);
            Assert.Null(current.RenderTransform);
            Assert.Null(Assert.Single(hosts, h => !h.IsVisible).Content);
            Assert.False(blue.IsAttachedToVisualTree());
            Assert.False(red.IsAttachedToVisualTree());
            Assert.Equal(SKColors.Lime, Pixel(.25));
            Assert.Equal(SKColors.Lime, Pixel(.75));

            Point PointOnAxis(double progress, double cross) => axis == PageSlide.SlideAxis.Horizontal
                ? new Point(body.Bounds.Width * progress, body.Bounds.Height * cross)
                : new Point(body.Bounds.Width * cross, body.Bounds.Height * progress);
            SKColor Pixel(double progress) => ReadPixel(window, body, PointOnAxis(progress, .5));

            async Task PumpUntil(Func<bool> ready)
            {
                for (var i = 0; i < 100 && !ready(); i++)
                {
                    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                    await Task.Delay(10);
                    Layout(window);
                }
                Assert.True(ready());
            }
        }
        finally { window.Close(); }
    }

    // Keep the real transition at a known frame until selection cancels it.
    private sealed class Halfway : Avalonia.Animation.Easings.Easing
    {
        public override double Ease(double progress) => .5;
    }

    [AvaloniaFact]
    public void NativeSideIndicatorUsesTheCurrentTemplateAndYieldsToTheHorizontalRow()
    {
        var tab = new TabItem { Header = "Page", DataContext = "key" };
        var tabs = new TabControl
        {
            Items = { tab }, TabStripPlacement = Dock.Right, IndicatorTemplate = Template(Brushes.Blue),
        };
        var window = Show(tabs);
        try
        {
            Check(SKColors.Blue);
            tabs.IndicatorTemplate = Template(Brushes.Red);
            Check(SKColors.Red);
            tab.IndicatorTemplate = Template(Brushes.Lime);
            tabs.IndicatorTemplate = Template(Brushes.Yellow);
            Check(SKColors.Lime);
            tab.ClearValue(TabItem.IndicatorTemplateProperty);
            Check(SKColors.Yellow);

            tabs.TabStripPlacement = Dock.Top;
            Layout(window);
            Assert.False(Pipe().IsEffectivelyVisible);
            Assert.False(ItemIndicator(tab).IsEffectivelyVisible);
            Assert.True(Assert.Single(tabs.GetVisualDescendants().OfType<TabRowChrome>()).Indicator.IsEffectivelyVisible);
            tabs.TabStripPlacement = Dock.Left;
            Check(SKColors.Yellow);
            tabs.IndicatorTemplate = null;
            Layout(window);
            Assert.False(Pipe().IsEffectivelyVisible);
            Assert.True(ItemIndicator(tab).IsEffectivelyVisible);
            IndicatorPixel(window, ItemIndicator(tab));

            ContentPresenter Pipe() => tab.GetTemplateDescendants().OfType<ContentPresenter>()
                .Single(p => p.Name == "PART_SelectedPipe");

            void Check(SKColor color)
            {
                Layout(window);
                var pipe = Pipe();
                Assert.True(pipe.IsEffectivelyVisible);
                Assert.False(ItemIndicator(tab).IsEffectivelyVisible);
                Assert.Equal(new Size(3, 24), pipe.Bounds.Size);
                Assert.Equal("key", Assert.IsType<Border>(pipe.Child).Tag);
                Assert.Equal(color, ReadPixel(window, pipe, new Point(1, 12)));
            }
        }
        finally { window.Close(); }

        static IDataTemplate Template(IBrush brush) =>
            new FuncDataTemplate<string>((key, _) => new Border { Tag = key, Background = brush });
    }

    [AvaloniaTheory]
    [InlineData(TabRowVariant.Primary, false)]
    [InlineData(TabRowVariant.Legacy, true)]
    public void HorizontalRowsNeverPaintIndividualIndicatorsOnSelectionReversal(TabRowVariant variant, bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var tabs = new TabControl { Width = 352, FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        TabRowAppearance.SetVariant(tabs, variant);
        TabRowAppearance.SetIsScrollable(tabs, true);
        var items = Enumerable.Range(0, 5).Select(i => new TabItem { Header = $"Page {i}" }).ToArray();
        foreach (var item in items) tabs.Items.Add(item);
        var window = Show(tabs);
        try
        {
            var chrome = Assert.Single(tabs.GetVisualDescendants().OfType<TabRowChrome>());
            foreach (var index in new[] { 4, 0, 2, 4, 0 })
            {
                tabs.SelectedIndex = index;
                Layout(window);
                Advance(clock, 4);
                Layout(window);
                Assert.True(chrome.Indicator.IsEffectivelyVisible);
                Assert.True(items[index].IsSelected);
                Assert.All(items, item => Assert.False(ItemIndicator(item).IsEffectivelyVisible));
            }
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

    private static Control StripIndicator(TabStrip strip) =>
        Assert.Single(strip.GetTemplateDescendants().OfType<Control>(), part => part.Name == "PART_Indicator");

    private static void AssertIndicatorAt(TabStrip strip, TabStripItem item)
    {
        var indicator = StripIndicator(strip);
        Assert.Equal(1, indicator.Opacity);
        Assert.Equal(0, ItemIndicator(item).Opacity);
        var tab = BoundsIn(item, strip);
        var actual = BoundsIn(indicator, strip);
        Assert.Equal(new Rect(tab.Left, tab.Bottom - 3, tab.Width, 3), actual);
    }

    private static Rect BoundsIn(Control item, Visual relativeTo) =>
        new Rect(item.Bounds.Size).TransformToAABB(item.TransformToVisual(relativeTo)!.Value);

    private static void Advance(MotionTestClockScope clock, int frames)
    {
        for (var frame = 0; frame < frames; frame++)
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
    }

    private static void Click(Window window, Control item)
    {
        var point = Center(item, window);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Layout(window);
    }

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
