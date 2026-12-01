using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Styles;
using SkiaSharp;
using Xunit;

namespace Material3Expressive.Tests;

public sealed class NativeSelectingPageThemeTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CarouselPageKeepsNativeSelectionLifecycleAndCollectionChanges(bool fluent)
    {
        var first = CreatePage("First");
        var second = CreatePage("Second");
        var third = CreatePage("Third");
        var pages = new AvaloniaList<Page> { first, second };
        var page = new CarouselPage { Pages = pages };
        var window = Show(page, fluent);
        try
        {
            Assert.Null(page.Theme);
            var carousel = Part<Carousel>(page, "PART_Carousel");
            Assert.IsType<VirtualizingCarouselPanel>(carousel.ItemsPanelRoot);
            Assert.Same(pages, carousel.ItemsSource);
            CheckSelection(0, first);

            var events = new List<string>();
            page.SelectionChanged += (_, args) => events.Add($"{args.PreviousPage?.Header}->{args.CurrentPage?.Header}");
            first.NavigatedFrom += (_, args) => events.Add($"From {args.DestinationPage?.Header}");
            second.NavigatedTo += (_, args) => events.Add($"From {args.PreviousPage?.Header} to Second");
            page.SelectedIndex = 1;
            Layout(window);
            CheckSelection(1, second);
            Assert.Equal(new[] { "First->Second", "From Second", "From First to Second" }, events);

            carousel.SelectedIndex = 0;
            Layout(window);
            CheckSelection(0, first);
            pages.Add(third);
            Assert.True(page.Focus(NavigationMethod.Tab));
            Press(window, Key.End, PhysicalKey.End);
            CheckSelection(2, third);
            pages.RemoveAt(1);
            Layout(window);
            Assert.Equal(2, carousel.ItemCount);
            Assert.Equal(1, carousel.SelectedIndex);
            Assert.Same(third, carousel.ContainerFromIndex(1));
            Assert.Equal(BoundsIn(carousel, page), BoundsIn(third, page));
            // In 12.1.5, a new index for the same selected item does not raise Carousel.SelectionChanged.
            Assert.Equal(2, page.SelectedIndex);
            Assert.Null(page.SelectedPage);
            Assert.Null(page.CurrentPage);
            page.SelectedIndex = 0;
            Layout(window);
            CheckSelection(0, first);

            void CheckSelection(int index, ContentPage selected)
            {
                Assert.Equal(index, carousel.SelectedIndex);
                Assert.Equal(index, page.SelectedIndex);
                Assert.Same(selected, page.SelectedPage);
                Assert.Same(selected, page.CurrentPage);
                Assert.Same(selected, carousel.ContainerFromIndex(index));
                Assert.Equal(BoundsIn(carousel, page), BoundsIn(selected, page));
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CarouselPageConnectsPageTemplateItemsPanelAndTransition()
    {
        var items = new ObservableCollection<string> { "First", "Second" };
        var template = new FuncDataTemplate<string>((label, _) => CreatePage(label));
        var panel = new FuncTemplate<Panel?>(() => new VirtualizingCarouselPanel());
        var transition = new RecordingTransition();
        var page = new CarouselPage
        {
            ItemsSource = items, PageTemplate = template, ItemsPanel = panel, PageTransition = transition,
        };
        var window = Show(page);
        try
        {
            var carousel = Part<Carousel>(page, "PART_Carousel");
            Assert.Same(items, carousel.ItemsSource);
            Assert.Same(template, carousel.ItemTemplate);
            Assert.Same(panel, carousel.ItemsPanel);
            Assert.Same(transition, carousel.PageTransition);
            var firstPanel = Assert.IsType<VirtualizingCarouselPanel>(carousel.ItemsPanelRoot);
            CheckDisplayedPage(0, "First");

            items.Add("Third");
            page.SelectedIndex = 1;
            Layout(window);
            CheckDisplayedPage(1, "Second");
            Assert.Contains(transition.Calls, call => call.From is not null && call.To is not null && call.Forward);

            var replacementPanel = new FuncTemplate<Panel?>(() => new VirtualizingCarouselPanel());
            var replacementTemplate = new FuncDataTemplate<string>((label, _) => CreatePage($"Stop {label}"));
            page.ItemsPanel = replacementPanel;
            page.PageTemplate = replacementTemplate;
            page.PageTransition = null;
            Layout(window);
            Assert.Same(replacementPanel, carousel.ItemsPanel);
            Assert.NotSame(firstPanel, Assert.IsType<VirtualizingCarouselPanel>(carousel.ItemsPanelRoot));
            Assert.Same(replacementTemplate, carousel.ItemTemplate);
            Assert.Null(carousel.PageTransition);
            page.SelectedIndex = 2;
            Layout(window);
            CheckDisplayedPage(2, "Stop Third");

            void CheckDisplayedPage(int index, string label)
            {
                Assert.Equal(index, page.SelectedIndex);
                var container = Assert.IsType<ContentPresenter>(carousel.ContainerFromIndex(index));
                var selected = Assert.IsType<ContentPage>(page.SelectedPage);
                Assert.Same(selected, container.Child);
                Assert.Equal(label, selected.Header);
                Assert.Equal(BoundsIn(carousel, page), BoundsIn(selected, page));
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task CarouselPanelClaimsTouchAndAdvancesTheDisplayedPage()
    {
        var first = new ContentPage { Content = new Border() };
        var second = new ContentPage { Content = new Border() };
        var page = new CarouselPage { Pages = new[] { first, second } };
        var window = Show(page);
        try
        {
            using var frame = window.CaptureRenderedFrame();
            var carousel = Part<Carousel>(page, "PART_Carousel");
            var bounds = BoundsIn(first, window);
            var start = new Point(bounds.Right - 30, bounds.Center.Y);
            var end = new Point(bounds.Left + 30, bounds.Center.Y);
            using var touch = window.TouchBegin(start);
            window.TouchMove(touch, start + (end - start) * 0.5);
            Assert.True(carousel.IsSwiping);
            window.TouchMove(touch, end);
            window.TouchEnd(touch, end);

            var deadline = Environment.TickCount64 + 1500;
            while (carousel.IsSwiping && Environment.TickCount64 < deadline)
            {
                await Task.Delay(16, TestContext.Current.CancellationToken);
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                Layout(window);
            }

            Assert.False(carousel.IsSwiping);
            Assert.Equal(1, page.SelectedIndex);
            Assert.Same(second, page.SelectedPage);
            Assert.Equal(bounds, BoundsIn(second, window));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void StandaloneCarouselKeepsItsScrollPresenterAndSelection()
    {
        var first = new Border();
        var second = new Border();
        var carousel = new Carousel { Items = { first, second } };
        var window = Show(carousel);
        try
        {
            Assert.Null(carousel.Theme);
            var scroller = Part<ScrollViewer>(carousel, "PART_ScrollViewer");
            Part<SmoothScroll.Avalonia.Controls.ScrollViewerPresenter>(scroller, "PART_ContentPresenter");
            Assert.Same(first, carousel.ContainerFromIndex(0));
            carousel.Next();
            Layout(window);
            Assert.Same(second, carousel.ContainerFromIndex(1));
            Assert.Equal(new Rect(carousel.Bounds.Size), BoundsIn(second, carousel));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(TabPlacement.Top, Dock.Top, Key.Right, PhysicalKey.ArrowRight)]
    [InlineData(TabPlacement.Bottom, Dock.Bottom, Key.Right, PhysicalKey.ArrowRight)]
    [InlineData(TabPlacement.Left, Dock.Left, Key.Down, PhysicalKey.ArrowDown)]
    [InlineData(TabPlacement.Right, Dock.Right, Key.Down, PhysicalKey.ArrowDown)]
    public void TabbedPageDisplaysTheSelectedBodyAndSkipsDisabledTabs(
        TabPlacement placement, Dock dock, Key next, PhysicalKey physicalNext)
    {
        using var clock = new MotionTestClockScope();
        var first = CreatePage("First");
        var disabled = CreatePage("Disabled");
        var third = CreatePage("Third");
        TabbedPage.SetIsTabEnabled(disabled, false);
        var page = new TabbedPage { TabPlacement = placement, Pages = new[] { first, disabled, third } };
        var window = Show(page);
        try
        {
            Assert.Null(page.Theme);
            var tabs = Part<TabControl>(page, "PART_TabControl");
            var strip = Part<Control>(tabs, "PART_TabStrip");
            var body = Part<ContentPresenter>(tabs, "PART_SelectedContentHost");
            Assert.Equal(dock, tabs.TabStripPlacement);
            Assert.True(body.Bounds.Width > 0 && body.Bounds.Height > 0);
            Assert.False(Part<ContentPresenter>(tabs, "PART_SelectedContentHost2").IsVisible);
            var firstTab = Assert.IsType<TabItem>(tabs.ContainerFromIndex(0));
            var disabledTab = Assert.IsType<TabItem>(tabs.ContainerFromIndex(1));
            var thirdTab = Assert.IsType<TabItem>(tabs.ContainerFromIndex(2));
            var firstBounds = BoundsIn(firstTab, page);
            var thirdBounds = BoundsIn(thirdTab, page);
            var horizontal = dock is Dock.Top or Dock.Bottom;
            Assert.True(horizontal ? firstBounds.Right < thirdBounds.Left : firstBounds.Bottom < thirdBounds.Top);
            Assert.Equal(ContentEdge(dock, BoundsIn(strip, page)), StripEdge(dock, BoundsIn(body, page)));
            Assert.False(disabledTab.IsEnabled);
            var disabledColor = Assert.IsAssignableFrom<ISolidColorBrush>(disabledTab.Foreground).Color;
            Assert.NotEqual(Assert.IsAssignableFrom<ISolidColorBrush>(firstTab.Foreground).Color, disabledColor);
            Assert.Equal(disabledColor, Part<TabHeader>(disabledTab, "PART_Header").PaintedContentColor);
            CheckSelection(0, first, firstTab);
            Click(window, disabledTab);
            CheckSelection(0, first, firstTab);
            Click(window, thirdTab);
            CheckSelection(2, third, thirdTab);
            Click(window, firstTab);
            Assert.True(firstTab.Focus(NavigationMethod.Tab));
            Press(window, next, physicalNext);
            CheckSelection(2, third, thirdTab);
            Assert.True(thirdTab.IsFocused);
            Assert.Contains(thirdTab.Classes, name => name == ":focus-visible");
            for (var frame = 0; frame < 16; frame++)
                clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.True(MaterialInteraction.GetOrCreate(thirdTab).StateLayerOpacity > 0);

            TabbedPage.SetIsTabEnabled(disabled, true);
            Layout(window);
            Assert.True(disabledTab.IsEnabled);
            Click(window, disabledTab);
            CheckSelection(1, disabled, disabledTab);

            void CheckSelection(int index, ContentPage selected, TabItem tab)
            {
                Assert.Equal(index, page.SelectedIndex);
                Assert.Equal(index, tabs.SelectedIndex);
                Assert.Same(selected, page.SelectedPage);
                Assert.Same(selected, body.Child);
                Assert.True(selected.IsEffectivelyVisible);
                Assert.Equal(BoundsIn(body, page), BoundsIn(selected, page));
                var pipe = Part<ContentPresenter>(tab, "PART_SelectedPipe");
                Assert.Same(page.IndicatorTemplate, pipe.ContentTemplate);
                Assert.NotNull(pipe.Child);
                Assert.True(pipe.IsEffectivelyVisible);
                Assert.False(Part<Border>(tab, "PART_ItemIndicator").IsVisible);
                Assert.Equal(ContentEdge(dock, BoundsIn(tab, page)), ContentEdge(dock, BoundsIn(pipe, page)));
                Assert.Single(tabs.GetVisualDescendants().OfType<ContentPresenter>(),
                    presenter => presenter.Name == "PART_SelectedPipe" && presenter.IsEffectivelyVisible);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void GeneratedTabIconAndPageIndicatorTemplatesUpdateAndRender()
    {
        var first = CreatePage("First");
        var second = CreatePage("Second");
        var iconTemplate = new FuncDataTemplate<string>((_, _) => new Border { Background = Brushes.Lime, Width = 12, Height = 12 });
        first.Icon = "Trail";
        first.IconTemplate = iconTemplate;
        var transition = new RecordingTransition();
        var page = new TabbedPage { Pages = new[] { first, second }, PageTransition = transition };
        var window = Show(page);
        try
        {
            var tabs = Part<TabControl>(page, "PART_TabControl");
            var tab = Assert.IsType<TabItem>(tabs.ContainerFromIndex(0));
            var icon = Part<ContentPresenter>(tab, "PART_Icon");
            var pipe = Part<ContentPresenter>(tab, "PART_SelectedPipe");
            Assert.Equal(first.Icon, tab.Icon);
            Assert.Same(iconTemplate, tab.IconTemplate);
            Assert.Same(iconTemplate, icon.ContentTemplate);
            Assert.Same(transition, tabs.PageTransition);
            AssertPixel(window, Assert.IsType<Border>(icon.Child));

            first.Icon = null;
            first.IconTemplate = null;
            Layout(window);
            Assert.Null(tab.Icon);
            Assert.Null(tab.IconTemplate);
            Assert.False(icon.IsVisible);
            var replacementTemplate = new FuncDataTemplate<string>((label, _) => new Border
            {
                Background = Brushes.Aqua, Width = 14, Height = 14, Tag = label,
            });
            first.IconTemplate = replacementTemplate;
            first.Icon = "Bridge";
            Layout(window);
            Assert.Equal(first.Icon, tab.Icon);
            Assert.Same(replacementTemplate, tab.IconTemplate);
            Assert.True(icon.IsVisible);
            Assert.Equal("Bridge", Assert.IsType<Border>(icon.Child).Tag);
            AssertPixel(window, Assert.IsType<Border>(icon.Child));

            var light = AssertPixel(window, Assert.IsType<Border>(pipe.Child));
            window.RequestedThemeVariant = ThemeVariant.Dark;
            Layout(window);
            Assert.NotEqual(light, AssertPixel(window, Assert.IsType<Border>(pipe.Child)));

            var custom = new FuncDataTemplate<object>((_, _) => new Border { Background = Brushes.Fuchsia });
            page.IndicatorTemplate = custom;
            Layout(window);
            Assert.Same(custom, tab.IndicatorTemplate);
            Assert.Same(custom, pipe.ContentTemplate);
            AssertPixel(window, Assert.IsType<Border>(pipe.Child));
            var itemOverride = new FuncDataTemplate<object>((_, _) => new Border { Background = Brushes.Yellow });
            tab.IndicatorTemplate = itemOverride;
            Layout(window);
            Assert.Same(itemOverride, pipe.ContentTemplate);
            AssertPixel(window, Assert.IsType<Border>(pipe.Child));
            tab.ClearValue(TabItem.IndicatorTemplateProperty);
            Layout(window);
            Assert.Same(custom, pipe.ContentTemplate);
            page.IndicatorTemplate = null;
            Layout(window);
            Assert.Null(pipe.ContentTemplate);
            Assert.False(pipe.IsVisible);
            page.ClearValue(TabbedPage.IndicatorTemplateProperty);
            Layout(window);
            Assert.Same(page.IndicatorTemplate, pipe.ContentTemplate);
            Assert.True(pipe.IsEffectivelyVisible);

            page.SelectedIndex = 1;
            Layout(window);
            var active = Assert.Single(tabs.GetVisualDescendants().OfType<ContentPresenter>(),
                presenter => presenter.TemplatedParent == tabs && presenter.IsVisible);
            Assert.Same(second, active.Child);
            Assert.Contains(transition.Calls, call => call.From is ContentPresenter && call.To is ContentPresenter && call.Forward);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(null)]
    [InlineData(TabPlacement.Top)]
    [InlineData(TabPlacement.Bottom)]
    [InlineData(TabPlacement.Left)]
    [InlineData(TabPlacement.Right)]
    public void InsetsAndPaddingKeepThePinnedFluentBoundaries(TabPlacement? placement)
    {
        // The TabRow header can differ in size. Compare geometry relative to the actual strip.
        Assert.Equal(Measure(true, placement), Measure(false, placement));

        static (Rect Host, Thickness ChildInsets, Thickness BodyInsets) Measure(bool fluent, TabPlacement? placement)
        {
            var hostInsets = new Thickness(11, 17, 23, 31);
            var childPadding = new Thickness(5, 7, 29, 13);
            var carouselChildInsets = new Thickness(9, 3, 4, 15);
            var body = new Border();
            var child = new ContentPage { Header = "First", Content = body, Padding = childPadding };
            SelectingMultiPage page = placement is { } tabPlacement
                ? new TabbedPage { TabPlacement = tabPlacement }
                : new CarouselPage();
            page.Pages = new[] { child, CreatePage("Second") };
            page.Padding = new Thickness(37, 41, 43, 47);
            page.SafeAreaPadding = hostInsets;
            if (placement is null)
                child.SafeAreaPadding = carouselChildInsets;
            var window = Show(page, fluent);
            try
            {
                var host = placement is null
                    ? (Control)Part<Carousel>(page, "PART_Carousel")
                    : Part<TabControl>(page, "PART_TabControl");
                var expected = placement switch
                {
                    TabPlacement.Top => new Thickness(11, 17, 23, 0),
                    TabPlacement.Bottom => new Thickness(11, 0, 23, 31),
                    TabPlacement.Left => new Thickness(11, 17, 0, 31),
                    TabPlacement.Right => new Thickness(0, 17, 23, 31),
                    _ => default,
                };
                var childInsets = placement switch
                {
                    TabPlacement.Top => new Thickness(11, 0, 23, 31),
                    TabPlacement.Bottom => new Thickness(11, 17, 23, 0),
                    TabPlacement.Left => new Thickness(0, 17, 23, 31),
                    TabPlacement.Right => new Thickness(11, 17, 0, 31),
                    _ => carouselChildInsets,
                };
                var hostBounds = BoundsIn(host, page);
                Assert.Equal(new Rect(page.Bounds.Size).Deflate(expected), hostBounds);
                Assert.Equal(childInsets, child.SafeAreaPadding);
                var bodyInsets = new Thickness(Math.Max(childInsets.Left, childPadding.Left),
                    Math.Max(childInsets.Top, childPadding.Top), Math.Max(childInsets.Right, childPadding.Right),
                    Math.Max(childInsets.Bottom, childPadding.Bottom));
                Assert.Equal(new Rect(child.Bounds.Size).Deflate(bodyInsets), BoundsIn(body, child));
                var childBounds = BoundsIn(child, host);
                if (host is TabControl tabs)
                {
                    var strip = BoundsIn(Part<Control>(tabs, "PART_TabStrip"), host);
                    var dock = tabs.TabStripPlacement;
                    Assert.Equal(ContentEdge(dock, strip), StripEdge(dock, childBounds));
                    childBounds = childBounds.Union(strip);
                }
                Assert.Equal(new Rect(host.Bounds.Size), childBounds);
                var bodyBounds = BoundsIn(body, child);
                return (hostBounds, child.SafeAreaPadding, new Thickness(bodyBounds.Left, bodyBounds.Top,
                    child.Bounds.Width - bodyBounds.Right, child.Bounds.Height - bodyBounds.Bottom));
            }
            finally { window.Close(); }
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExplicitPageThemesCanOverrideAndRestoreTheImplicitTheme(bool tabbed)
    {
        SelectingMultiPage page = tabbed ? new TabbedPage() : new CarouselPage();
        var window = Show(page);
        try
        {
            Assert.True(page.TryFindResource(page.GetType(), out var original));
            var local = new ControlTheme(page.GetType()) { BasedOn = Assert.IsType<ControlTheme>(original) };
            local.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, Brushes.Fuchsia));
            page.Theme = local;
            Layout(window);
            Assert.Same(Brushes.Fuchsia, page.Background);
            Assert.Equal(SKColors.Fuchsia, Pixel(window, BoundsIn(page, window).Center + new Vector(0, 50)));
            page.ClearValue(StyledElement.ThemeProperty);
            Layout(window);
            Assert.NotSame(Brushes.Fuchsia, page.Background);
            Assert.NotEqual(SKColors.Fuchsia, Pixel(window, BoundsIn(page, window).Center + new Vector(0, 50)));
        }
        finally { window.Close(); }
    }

    private static ContentPage CreatePage(string label) => new() { Header = label, Content = new TextBlock { Text = $"{label} body" } };

    private static T Part<T>(TemplatedControl owner, string name) where T : Control =>
        Assert.Single(owner.GetVisualDescendants().OfType<T>(), part => part.Name == name && part.TemplatedParent == owner);

    private static Rect BoundsIn(Visual visual, Visual relativeTo) =>
        new Rect(visual.Bounds.Size).TransformToAABB(visual.TransformToVisual(relativeTo)!.Value);

    private static double ContentEdge(Dock dock, Rect bounds) => dock switch
    {
        Dock.Top => bounds.Bottom, Dock.Bottom => bounds.Top, Dock.Left => bounds.Right, _ => bounds.Left,
    };

    private static double StripEdge(Dock dock, Rect bounds) => dock switch
    {
        Dock.Top => bounds.Top, Dock.Bottom => bounds.Bottom, Dock.Left => bounds.Left, _ => bounds.Right,
    };

    private static Window Show(Control content, bool fluent = false)
    {
        var window = new MotionTestWindow { Width = 440, Height = 285, RequestedThemeVariant = ThemeVariant.Light };
        window.Styles.Add(fluent ? new FluentTheme() : new MaterialTheme());
        window.Content = content;
        window.Show();
        Layout(window);
        return window;
    }

    private static void Layout(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    private static void Press(Window window, Key key, PhysicalKey physicalKey)
    {
        window.KeyPress(key, RawInputModifiers.None, physicalKey, null);
        window.KeyRelease(key, RawInputModifiers.None, physicalKey, null);
        Layout(window);
    }

    private static void Click(Window window, Control target)
    {
        using var frame = window.CaptureRenderedFrame();
        var point = BoundsIn(target, window).Center;
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Layout(window);
    }

    private static SKColor AssertPixel(Window window, Border border)
    {
        var color = Assert.IsAssignableFrom<ISolidColorBrush>(border.Background).Color;
        var expected = new SKColor(color.R, color.G, color.B, color.A);
        Assert.Equal(expected, Pixel(window, BoundsIn(border, window).Center));
        return expected;
    }

    private static SKColor Pixel(Window window, Point point)
    {
        using var frame = window.CaptureRenderedFrame()!;
        using var stream = new MemoryStream();
        frame.Save(stream, PngBitmapEncoderOptions.Default);
        stream.Position = 0;
        using var bitmap = SKBitmap.Decode(stream);
        return bitmap.GetPixel((int)point.X, (int)point.Y);
    }

    private sealed class RecordingTransition : IPageTransition
    {
        public List<(Visual? From, Visual? To, bool Forward)> Calls { get; } = [];

        public Task Start(Visual? from, Visual? to, bool forward, CancellationToken cancellationToken)
        {
            Calls.Add((from, to, forward));
            return Task.CompletedTask;
        }
    }
}
