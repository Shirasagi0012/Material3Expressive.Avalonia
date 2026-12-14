using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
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
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Styles;
using Material3Expressive.Tokens;
using MaterialSymbols;
using MaterialSymbols.Avalonia;
using SkiaSharp;
using Xunit;

namespace Material3Expressive.Tests;

public sealed class NativePipsPagerThemeTests
{
    [AvaloniaTheory]
    [InlineData(Orientation.Horizontal)]
    [InlineData(Orientation.Vertical)]
    public async Task DensityResizesTheNativeViewportAndRetainsTheSelectedPip(Orientation orientation)
    {
        var pager = new PipsPager
        {
            NumberOfPages = 12, MaxVisiblePips = 5, SelectedPageIndex = 8,
            Orientation = orientation, FlowDirection = FlowDirection.RightToLeft
        };
        var resources = new MaterialResource();
        pager.Resources.MergedDictionaries.Add(resources);
        var window = Show(pager);
        try
        {
            var list = Part<ListBox>(pager, "PART_PipsPagerList");
            var scroll = Assert.IsType<ScrollViewer>(list.Scroll);
            var selected = Pip(list, 8);
            var next = Part<Button>(pager, "PART_NextButton");
            var horizontal = orientation == Orientation.Horizontal;
            Assert.Equal(120, Axis(scroll.Viewport, horizontal));
            Assert.Equal(32, next.Bounds.Width);
            resources.Children.Add(new CompactDensityTokenSource());
            Layout(window);
            await WaitForScroll(window);
            Assert.Equal(new Size(18, 18), selected.Bounds.Size);
            Assert.Equal(90, Axis(scroll.Viewport, horizontal));
            Assert.Equal(216, Axis(scroll.Extent, horizontal));
            Assert.Equal(8, Part<Ellipse>(selected, "Pip").Bounds.Width);
            Assert.Equal(4, Part<Ellipse>(Pip(list, 7), "Pip").Bounds.Width);
            Assert.Equal(new Size(24, 24), next.Bounds.Size);
            Assert.Equal(16, Part<MaterialSymbol>(pager, "NextPageIcon").Bounds.Width);
            Assert.True(new Rect(scroll.Viewport).Contains(BoundsIn(selected, scroll)));
            Assert.Equal(8, pager.SelectedPageIndex);

            pager.Resources[MaterialTokens.Comp.PipsPager.ItemSize] = 22d;
            next.Width = 38;
            Layout(window);
            Assert.Equal(110, Axis(scroll.Viewport, horizontal));
            Assert.Equal(38, next.Bounds.Width);
            pager.Resources.Remove(MaterialTokens.Comp.PipsPager.ItemSize);
            resources.Children.Clear();
            Layout(window);
            Assert.Equal(120, Axis(scroll.Viewport, horizontal));
            Assert.Equal(10, Part<Ellipse>(selected, "Pip").Bounds.Width);
            Assert.Equal(38, next.Bounds.Width);
            Assert.True(selected.IsSelected);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, Orientation.Horizontal, FlowDirection.LeftToRight)]
    [InlineData(false, Orientation.Horizontal, FlowDirection.RightToLeft)]
    [InlineData(false, Orientation.Vertical, FlowDirection.LeftToRight)]
    [InlineData(false, Orientation.Vertical, FlowDirection.RightToLeft)]
    [InlineData(true, Orientation.Horizontal, FlowDirection.LeftToRight)]
    [InlineData(true, Orientation.Horizontal, FlowDirection.RightToLeft)]
    [InlineData(true, Orientation.Vertical, FlowDirection.LeftToRight)]
    [InlineData(true, Orientation.Vertical, FlowDirection.RightToLeft)]
    public async Task EndAndHomeScrollFivePipViewportToTheSelectedPage(
        bool fluent, Orientation orientation, FlowDirection flowDirection)
    {
        var pager = new PipsPager
        {
            NumberOfPages = 12,
            MaxVisiblePips = 5,
            Orientation = orientation,
            FlowDirection = flowDirection,
        };
        var window = Show(pager, fluent);
        try
        {
            Assert.Null(pager.Theme);
            var list = Part<ListBox>(pager, "PART_PipsPagerList");
            var previous = Part<Button>(pager, "PART_PreviousButton");
            var next = Part<Button>(pager, "PART_NextButton");
            var scroll = Assert.IsType<ScrollViewer>(list.Scroll);
            var viewport = Part<Control>(scroll, "PART_ContentPresenter");
            Assert.True(viewport.ClipToBounds);
            var first = Pip(list, 0);
            var last = Pip(list, 11);
            var horizontal = orientation == Orientation.Horizontal;
            Assert.Equal(Enumerable.Range(1, 12), pager.TemplateSettings.Pips);
            Assert.Equal(5 * Axis(first.Bounds.Size, horizontal), Axis(scroll.Viewport, horizontal), 4);
            Assert.Equal(12 * Axis(first.Bounds.Size, horizontal), Axis(scroll.Extent, horizontal), 4);
            Assert.Equal(default, scroll.Offset);
            Assert.True(new Rect(viewport.Bounds.Size).Contains(BoundsIn(first, viewport)));
            Assert.False(new Rect(viewport.Bounds.Size).Intersects(BoundsIn(last, viewport)));
            var rtl = flowDirection == FlowDirection.RightToLeft;
            Assert.Equal(horizontal && rtl,
                Axis(BoundsIn(previous, window).Center, horizontal) > Axis(BoundsIn(next, window).Center, horizontal));
            Assert.Equal(horizontal && rtl,
                Axis(BoundsIn(first, window).Center, horizontal) > Axis(BoundsIn(Pip(list, 1), window).Center, horizontal));
            if (!fluent)
            {
                var nextIcon = Part<MaterialSymbol>(pager, "NextPageIcon");
                Assert.Equal(horizontal ? MaterialSymbolCodepoint.KeyboardArrowRight : MaterialSymbolCodepoint.KeyboardArrowDown,
                    nextIcon.Symbol);
                Assert.Equal(rtl, nextIcon.TransformToVisual(window)!.Value.M11 < 0);
            }

            Assert.True(next.Focus(NavigationMethod.Tab));
            Press(window, horizontal ? Key.Right : Key.Down, horizontal ? PhysicalKey.ArrowRight : PhysicalKey.ArrowDown);
            Assert.Equal(1, pager.SelectedPageIndex);
            Press(window, Key.End, PhysicalKey.End);
            Assert.Equal(11, pager.SelectedPageIndex);
            await WaitForScroll(window);
            Assert.Equal(11, list.SelectedIndex);
            Assert.True(last.IsSelected);
            Assert.True(Axis(scroll.Offset, horizontal) > 0);
            Assert.Equal(0, Axis(scroll.Offset, !horizontal));
            Assert.True(new Rect(viewport.Bounds.Size).Contains(BoundsIn(last, viewport)));
            Assert.False(new Rect(viewport.Bounds.Size).Intersects(BoundsIn(first, viewport)));

            Assert.True(previous.Focus(NavigationMethod.Tab));
            Press(window, Key.Home, PhysicalKey.Home);
            await WaitForScroll(window);
            Assert.Equal(0, list.SelectedIndex);
            Assert.Equal(default, scroll.Offset);
            Assert.True(new Rect(viewport.Bounds.Size).Contains(BoundsIn(first, viewport)));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void SelectionAndKeyboardFocusAreVisibleInLightAndDark()
    {
        var before = new Button { Content = "Before" };
        var pager = new PipsPager
        {
            NumberOfPages = 3,
            SelectedPageIndex = 1,
            IsPreviousButtonVisible = false,
            IsNextButtonVisible = false,
        };
        var window = Show(new StackPanel { Children = { before, pager } });
        try
        {
            var list = Part<ListBox>(pager, "PART_PipsPagerList");
            var selected = Pip(list, 1);
            var inactive = Pip(list, 0);
            var selectedDot = Part<Ellipse>(selected, "Pip");
            var inactiveDot = Part<Ellipse>(inactive, "Pip");
            var focusRing = Part<Border>(selected, "FocusRing");
            Assert.True(selectedDot.Bounds.Width > inactiveDot.Bounds.Width);
            Assert.True(before.Focus(NavigationMethod.Tab));
            Assert.False(focusRing.IsVisible);
            Press(window, Key.Tab, PhysicalKey.Tab);
            Assert.True(selected.IsFocused);
            Assert.True(focusRing.IsVisible);

            SKColor? previousSelectedColor = null;
            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                window.RequestedThemeVariant = variant;
                Layout(window);
                using var frame = window.CaptureRenderedFrame()!;
                using var stream = new MemoryStream();
                frame.Save(stream, PngBitmapEncoderOptions.Default);
                stream.Position = 0;
                using var bitmap = SKBitmap.Decode(stream);

                var selectedColor = Pixel(bitmap, BoundsIn(selectedDot, window).Center);
                var inactiveColor = Pixel(bitmap, BoundsIn(inactiveDot, window).Center);
                var ringBounds = BoundsIn(focusRing, window);
                var focusColor = Pixel(bitmap, new Point(ringBounds.Center.X, ringBounds.Top + 1));
                Assert.Equal(BrushColor(selectedDot.Fill), selectedColor);
                Assert.Equal(BrushColor(inactiveDot.Fill), inactiveColor);
                Assert.Equal(BrushColor(focusRing.BorderBrush), focusColor);
                Assert.NotEqual(BrushColor(window.Background), focusColor);
                Assert.NotEqual(inactiveColor, selectedColor);
                Assert.NotEqual(previousSelectedColor, selectedColor);
                previousSelectedColor = selectedColor;
            }

            Click(window, inactive);
            Assert.Equal(0, pager.SelectedPageIndex);
            Assert.False(focusRing.IsVisible);
            Assert.False(Part<Border>(inactive, "FocusRing").IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExplicitPagerAndNavigationButtonThemesTakePrecedence(bool fluent)
    {
        var pager = new PipsPager { NumberOfPages = 3, SelectedPageIndex = 1 };
        var window = Show(pager, fluent);
        try
        {
            var defaultButtonTheme = pager.NextButtonTheme;
            var previousTheme = new ControlTheme(typeof(Button)) { BasedOn = pager.PreviousButtonTheme };
            var nextTheme = new ControlTheme(typeof(Button)) { BasedOn = defaultButtonTheme };
            previousTheme.Setters.Add(new Setter(Layoutable.WidthProperty, 40d));
            nextTheme.Setters.Add(new Setter(TemplatedControl.ForegroundProperty, Brushes.Orange));
            pager.PreviousButtonTheme = previousTheme;
            pager.NextButtonTheme = nextTheme;
            Layout(window);

            var previous = Part<Button>(pager, "PART_PreviousButton");
            var next = Part<Button>(pager, "PART_NextButton");
            Assert.Same(previousTheme, previous.Theme);
            Assert.Equal(40, previous.Bounds.Width);
            Assert.Same(nextTheme, next.Theme);
            Assert.Same(Brushes.Orange, next.Foreground);
            Click(window, next);
            Assert.Equal(2, pager.SelectedPageIndex);
            pager.ClearValue(PipsPager.NextButtonThemeProperty);
            Layout(window);
            Assert.Same(defaultButtonTheme, next.Theme);

            var explicitTheme = new ControlTheme(typeof(PipsPager));
            explicitTheme.Setters.Add(new Setter(TemplatedControl.TemplateProperty,
                new FuncControlTemplate<PipsPager>((_, _) => new Border { Name = "CustomPager" })));
            pager.Theme = explicitTheme;
            Layout(window);
            Assert.Equal("CustomPager", Assert.IsType<Border>(Assert.Single(pager.GetVisualChildren())).Name);
            pager.ClearValue(StyledElement.ThemeProperty);
            Layout(window);
            var list = Part<ListBox>(pager, "PART_PipsPagerList");
            Assert.Equal(pager.SelectedPageIndex, list.SelectedIndex);
            Click(window, Pip(list, 1));
            Assert.Equal(1, pager.SelectedPageIndex);
        }
        finally
        {
            window.Close();
        }
    }

    private static SKColor Pixel(SKBitmap bitmap, Point point) => bitmap.GetPixel((int)point.X, (int)point.Y);

    private static SKColor BrushColor(IBrush? brush)
    {
        var color = Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
        return new SKColor(color.R, color.G, color.B, color.A);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ButtonsPointingAndPageCountUseNativeSelection(bool fluent)
    {
        var pager = new PipsPager { NumberOfPages = 5 };
        var window = Show(pager, fluent);
        try
        {
            var previous = Part<Button>(pager, "PART_PreviousButton");
            var next = Part<Button>(pager, "PART_NextButton");
            var list = Part<ListBox>(pager, "PART_PipsPagerList");
            var first = Pip(list, 0);
            Assert.True(first.IsSelected);
            Assert.Equal("Previous page", AutomationProperties.GetName(previous));
            Assert.Equal("Next page", AutomationProperties.GetName(next));
            Assert.Equal("Page 1", AutomationProperties.GetName(first));
            Assert.Equal(1, AutomationProperties.GetPositionInSet(first));
            Assert.Equal(5, AutomationProperties.GetSizeOfSet(first));
            var peer = Assert.IsType<PipsPagerAutomationPeer>(ControlAutomationPeer.CreatePeerForElement(pager));
            Assert.Equal(AutomationControlType.List, peer.GetAutomationControlType());

            Assert.True(previous.IsVisible);
            Assert.False(previous.IsEnabled);
            Assert.False(previous.IsHitTestVisible);
            Assert.Equal(0, previous.Opacity);
            Assert.True(next.IsEnabled);
            var initialViewport = BoundsIn(list, window);
            Click(window, next);
            Assert.Equal(1, pager.SelectedPageIndex);
            Assert.Equal(1, list.SelectedIndex);
            Assert.True(previous.IsEnabled);
            Assert.True(previous.IsHitTestVisible);
            Assert.Equal(1, previous.Opacity);
            Assert.Equal(initialViewport, BoundsIn(list, window));

            Click(window, previous);
            Assert.Equal(0, pager.SelectedPageIndex);
            Click(window, Pip(list, 4));
            Assert.Equal(4, pager.SelectedPageIndex);
            Assert.True(Pip(list, 4).IsSelected);
            Assert.False(next.IsEnabled);
            Assert.False(next.IsHitTestVisible);
            Assert.Equal(0, next.Opacity);

            pager.IsPreviousButtonVisible = false;
            pager.IsNextButtonVisible = false;
            Layout(window);
            Assert.False(previous.IsVisible);
            Assert.False(next.IsVisible);
            Assert.Equal(initialViewport.Width, pager.Bounds.Width);

            pager.NumberOfPages = 2;
            Layout(window);
            // In 12.1.5 the list removes its selected container first and writes -1
            // to the pager. The pager coerces this to zero before its own range check.
            Assert.Equal(0, pager.SelectedPageIndex);
            Assert.Equal(new[] { 1, 2 }, pager.TemplateSettings.Pips);
            Assert.Null(list.ContainerFromIndex(2));
            Assert.Equal(0, list.SelectedIndex);
            Assert.True(Pip(list, 0).IsSelected);
            var firstPeer = Assert.IsAssignableFrom<ISelectionItemProvider>(
                ControlAutomationPeer.CreatePeerForElement(Pip(list, 0)));
            Assert.True(firstPeer.IsSelected);
            var secondPeer = Assert.IsAssignableFrom<ISelectionItemProvider>(
                ControlAutomationPeer.CreatePeerForElement(Pip(list, 1)));
            secondPeer.Select();
            Assert.Equal(1, pager.SelectedPageIndex);
            Assert.True(secondPeer.IsSelected);

            pager.NumberOfPages = 0;
            Layout(window);
            Assert.Equal(0, pager.SelectedPageIndex);
            Assert.Empty(pager.TemplateSettings.Pips);
            Assert.Empty(list.Items);
            Assert.False(previous.IsEnabled);
            Assert.False(next.IsEnabled);
        }
        finally
        {
            window.Close();
        }
    }

    private static T Part<T>(Control parent, string name) where T : Control =>
        Assert.Single(parent.GetVisualDescendants().OfType<T>(),
            part => part.Name == name && part.TemplatedParent == parent);

    private static ListBoxItem Pip(ListBox list, int index) =>
        Assert.IsType<ListBoxItem>(list.ContainerFromIndex(index));

    private static Rect BoundsIn(Visual visual, Visual relativeTo) =>
        new Rect(visual.Bounds.Size).TransformToAABB(visual.TransformToVisual(relativeTo)!.Value);

    private static double Axis(Size size, bool horizontal) => horizontal ? size.Width : size.Height;
    private static double Axis(Point point, bool horizontal) => horizontal ? point.X : point.Y;
    private static double Axis(Vector vector, bool horizontal) => horizontal ? vector.X : vector.Y;

    private static void Click(Window window, Control target)
    {
        using var frame = window.CaptureRenderedFrame();
        var point = BoundsIn(target, window).Center;
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Layout(window);
    }

    private static void Press(Window window, Key key, PhysicalKey physicalKey)
    {
        window.KeyPress(key, RawInputModifiers.None, physicalKey, null);
        window.KeyRelease(key, RawInputModifiers.None, physicalKey, null);
        Layout(window);
    }

    private static async Task WaitForScroll(Window window)
    {
        // PipsPager's native dispatcher animation lasts 200 ms.
        await Task.Delay(250);
        Layout(window);
    }

    private static Window Show(Control content, bool fluent = false)
    {
        var window = new MotionTestWindow { Width = 360, Height = 280, RequestedThemeVariant = ThemeVariant.Light };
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
    }
}
