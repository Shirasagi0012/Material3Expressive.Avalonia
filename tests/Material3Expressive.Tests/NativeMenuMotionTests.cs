using System.ComponentModel;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Styles;
using Xunit;

namespace Material3Expressive.Tests;

public class NativeMenuMotionTests
{
    [AvaloniaTheory]
    [InlineData(false)] [InlineData(true)]
    public void BothPopupWrappersAllowOvershootUnlessTheCallerClipsTheHost(bool clipHost)
    {
        using var clock = new MotionTestClockScope();
        var flyout = new MaterialMenuFlyout { Items = { new MenuItem { Header = "Open" } } };
        if (clipHost)
            flyout.Popup.Styles.Add(new Style(s => s.OfType<OverlayPopupHost>())
                { Setters = { new Setter(Visual.ClipToBoundsProperty, true) } });
        var (window, anchor) = Show(flyout);
        try
        {
            for (var attempt = 0; attempt < 2; attempt++)
            {
                flyout.ShowAt(anchor);
                Frames(clock, window, 5);
                var ancestors = flyout.Popup.Child!.GetVisualAncestors().ToArray();
                Assert.Equal(clipHost, ancestors.OfType<OverlayPopupHost>().Single().ClipToBounds);
                Assert.False(ancestors.OfType<LayoutTransformControl>().Single().ClipToBounds);
                Assert.Single(flyout.Popup.Styles.OfType<Foundation.Overlays.OverlayOverflowStyle>());
                flyout.Hide();
                Frames(clock, window, 45);
                Assert.False(flyout.IsPresented);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void AppearanceCompositesTheLabelOverTheItemBeforeApplyingAlpha()
    {
        using var clock = new MotionTestClockScope();
        var label = new Border { Width = 48, Height = 16, Background = Brushes.Blue };
        var item = new MenuItem { Header = label, Background = Brushes.Red };
        var flyout = new MaterialMenuFlyout { Items = { item } };
        var (window, anchor) = Show(flyout);
        try
        {
            var root = (Grid)window.Content!;
            root.Background = Brushes.White;
            // A single blue layer at the same opacity is the independent control
            // for the raster backend's 8-bit alpha and source-over rounding.
            var reference = new Border { Background = Brushes.Blue, Width = 32, Height = 32 };
            var group = new Border { Child = reference };
            RenderOptions.SetRequiresFullOpacityHandling(group, true);
            root.Children.Add(group);
            flyout.ShowAt(anchor);
            Frames(clock, window, 4);
            var alpha = flyout.AppearanceAlpha;
            Assert.InRange(alpha, .1f, .9f);
            var center = label.TranslatePoint(new Rect(label.Bounds.Size).Center, window)!.Value;
            var parent = flyout.Popup.Child!.GetVisualParent()!;
            Assert.True(RenderOptions.GetRequiresFullOpacityHandling(parent));
            reference.Opacity = alpha;
            var sample = reference.TranslatePoint(new Point(16, 16), window)!.Value;
            using var frame = window.CaptureRenderedFrame()!;
            var pixel = RenderedPixels.PixelAt(frame, (int)center.X, (int)center.Y);
            Assert.Equal(255, pixel.B);
            Assert.Equal(pixel.R, pixel.G);
            Assert.InRange(pixel.R, 1, 254);
            Assert.Equal(RenderedPixels.PixelAt(frame, (int)sample.X, (int)sample.Y), pixel);
            flyout.Hide();
            Frames(clock, window, 40);
            Assert.Null(RenderOptions.GetRequiresFullOpacityHandling(parent));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)] [InlineData(true)]
    public void OpenCloseAndSameAnchorReopenPreserveNativePresentationUntilExitCompletes(bool baseline)
    {
        using var clock = new MotionTestClockScope();
        var flyout = new MaterialMenuFlyout { Items = { new MenuItem { Header = "Open" } } };
        var (window, anchor) = Show(flyout, baseline);
        var closed = 0; flyout.Closed += (_, _) => { Assert.False(flyout.IsPresented); closed++; };
        try
        {
            flyout.ShowAt(anchor); Flush(window);
            Assert.True(flyout.IsOpen); Assert.True(flyout.IsPresented);
            Frames(clock, window, 4);
            Assert.InRange(flyout.AppearanceAlpha, .001f, .999f);
            Assert.InRange(flyout.AppearanceScale, .8f, 1.1f);
            Frames(clock, window, 60);
            Assert.Equal(1, flyout.AppearanceAlpha); Assert.Equal(1, flyout.AppearanceScale);
            flyout.Hide();
            Assert.False(flyout.IsOpen); Assert.True(flyout.IsPresented); Assert.True(flyout.Popup.IsOpen);
            Frames(clock, window, 4);
            var alpha = flyout.AppearanceAlpha;
            Assert.InRange(alpha, .001f, .999f);
            flyout.IsOpen = true;
            Assert.True(flyout.IsOpen); Assert.True(flyout.IsPresented);
            Assert.Equal(alpha, flyout.AppearanceAlpha);
            Frames(clock, window, 60);
            Assert.Equal(1, flyout.AppearanceAlpha); Assert.Equal(0, closed);
            flyout.Hide(); Frames(clock, window, 60);
            Assert.False(flyout.IsPresented); Assert.False(flyout.Popup.IsOpen); Assert.Equal(1, closed);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
        Assert.Null(window.MotionRoot.Diagnostics.LastError);
    }

    [AvaloniaTheory]
    [InlineData("command")] [InlineData("escape")] [InlineData("outside")] [InlineData("popup")] [InlineData("popup-property")]
    public void NativeDismissalRoutesThroughTheExitTransition(string action)
    {
        using var clock = new MotionTestClockScope();
        var command = new CountingCommand();
        var item = new MenuItem { Header = "Action", Command = command };
        var flyout = new MaterialMenuFlyout { Items = { item } };
        var (window, anchor) = Show(flyout);
        try
        {
            flyout.ShowAt(anchor); Flush(window); Frames(clock, window, 60);
            switch (action)
            {
                case "command": Click(window, item); Assert.Equal(1, command.Calls); break;
                case "escape":
                    item.Focus();
                    window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
                    window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
                    break;
                case "outside":
                    window.MouseMove(new Point(450, 350));
                    window.MouseDown(new Point(450, 350), MouseButton.Left);
                    window.MouseUp(new Point(450, 350), MouseButton.Left);
                    break;
                case "popup": flyout.Popup.Close(); break;
                case "popup-property": flyout.Popup.IsOpen = false; break;
            }
            Flush(window);
            Assert.False(flyout.IsOpen); Assert.True(flyout.IsPresented);
            Frames(clock, window, 4); Assert.InRange(flyout.AppearanceAlpha, .001f, .999f);
            Frames(clock, window, 60); Assert.False(flyout.IsPresented);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void ClosingCanBeCancelledAndCheckableItemsKeepTheirNativeOwnership()
    {
        using var clock = new MotionTestClockScope();
        var item = new MenuItem { Header = "Toggle", ToggleType = MenuItemToggleType.CheckBox, StaysOpenOnClick = true };
        var flyout = new MaterialMenuFlyout { Items = { item } };
        var (window, anchor) = Show(flyout);
        EventHandler<CancelEventArgs> cancel = (_, e) => e.Cancel = true;
        try
        {
            flyout.ShowAt(anchor); Flush(window); Frames(clock, window, 60);
            Click(window, item); Assert.True(item.IsChecked); Assert.True(flyout.IsOpen);
            flyout.Closing += cancel;
            flyout.Hide(); Assert.True(flyout.IsOpen); Assert.True(flyout.IsPresented);
            flyout.Popup.Close(); Assert.True(flyout.IsOpen); Assert.True(flyout.Popup.IsOpen);
            Frames(clock, window, 8); Assert.Equal(1, flyout.AppearanceAlpha);
            flyout.Closing -= cancel;
            flyout.Hide(); Frames(clock, window, 60); Assert.False(flyout.IsPresented);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(1, true)]
    public void ReopeningInterruptedEntryPreservesKeyboardActivationUnlessFocusMoved(int hiddenFrames, bool moveFocus)
    {
        using var clock = new MotionTestClockScope();
        var first = new MenuItem { Header = "First" };
        var second = new MenuItem { Header = "Second" };
        var activations = 0;
        second.Click += (_, _) => activations++;
        var flyout = new MaterialMenuFlyout { Items = { first, second } };
        var (window, anchor) = Show(flyout);
        try
        {
            flyout.ShowAt(anchor);
            Frames(clock, window, 4);
            Assert.Same(first, window.FocusManager!.GetFocusedElement());
            Press(Key.Down);
            Assert.Same(second, window.FocusManager.GetFocusedElement());
            flyout.Hide();
            Frames(clock, window, hiddenFrames);
            if (moveFocus)
            {
                anchor.Focusable = true;
                Assert.True(anchor.Focus());
            }
            flyout.ShowAt(anchor);
            Frames(clock, window, 30);
            if (moveFocus)
            {
                Assert.Same(anchor, window.FocusManager.GetFocusedElement());
                return;
            }
            Press(Key.Enter);
            Assert.Equal(1, activations);
            Frames(clock, window, 30);
            Assert.False(flyout.IsPresented);
        }
        finally { window.Close(); }

        void Press(Key key)
        {
            window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
            window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
            Flush(window);
        }
    }

    [AvaloniaFact]
    public void EarlyCloseThenReopenAndDifferentAnchorCancelObsoleteRemoval()
    {
        using var clock = new MotionTestClockScope();
        var flyout = new MaterialMenuFlyout { Items = { new MenuItem { Header = "Open" } } };
        var (window, anchor) = Show(flyout);
        try
        {
            flyout.ShowAt(anchor); Flush(window); Frames(clock, window, 4);
            flyout.Hide(); Frames(clock, window, 2);
            flyout.ShowAt(anchor); Frames(clock, window, 60);
            Assert.True(flyout.IsPresented); Assert.True(flyout.IsOpen); Assert.Equal(1, flyout.AppearanceAlpha);
            var replacement = new Border { Width = 24, Height = 24, Background = Brushes.Gray, Margin = new Thickness(300, 20, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            ((Grid)window.Content!).Children.Add(replacement); Flush(window);
            flyout.Hide(); Frames(clock, window, 2);
            flyout.ShowAt(replacement); Flush(window);
            Assert.Same(replacement, flyout.Target);
            Frames(clock, window, 60); Assert.True(flyout.IsPresented); Assert.Equal(1, flyout.AppearanceAlpha);
            window.Content = null; Flush(window);
            Assert.False(flyout.IsPresented); Assert.False(flyout.IsOpen);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
        Assert.Null(window.MotionRoot.Diagnostics.LastError);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void RemovingAnchorReleasesPopupEvenWhenClosingIsCancelled(bool duringExit)
    {
        using var clock = new MotionTestClockScope();
        var flyout = new MaterialMenuFlyout { Items = { new MenuItem { Header = "Open" } } };
        var (window, anchor) = Show(flyout);
        var closed = 0;
        flyout.Closed += (_, _) => closed++;
        try
        {
            flyout.ShowAt(anchor); Frames(clock, window, 60);
            if (duringExit) { flyout.Hide(); Frames(clock, window, 2); }
            Assert.True(flyout.IsPresented);
            flyout.Closing += (_, e) => e.Cancel = true;

            ((Grid)window.Content!).Children.Remove(anchor);
            Assert.False(flyout.Popup.IsOpen);
            Assert.False(flyout.IsPresented);
            Assert.False(flyout.IsOpen);
            Assert.Null(flyout.Target);
            Flush(window);
            Assert.Equal(1, closed);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AnimatedSubmenuRetainsOnePopupAndNativeKeyboardSelectionOnReversal(bool baseline, bool early)
    {
        using var clock = new MotionTestClockScope();
        var command = new CountingCommand();
        var leaf = new MenuItem { Header = "Execute", Command = command };
        var parent = new MenuItem { Header = "Actions", Items = { leaf } };
        var flyout = new MaterialMenuFlyout { Items = { parent } };
        MenuAppearance.SetAnimateSubmenus(flyout, true);
        var (window, anchor) = Show(flyout, baseline);
        try
        {
            flyout.ShowAt(anchor);
            Frames(clock, window, 42);
            var popup = parent.GetVisualDescendants().OfType<Popup>().Single();
            var layer = Assert.IsType<MaterialSurface>(popup.Child);
            var closed = 0;
            popup.Closed += (_, _) => closed++;
            Press(Key.Right);
            Assert.True(parent.IsSubMenuOpen);
            Assert.True(leaf.IsFocused);
            Assert.Equal(0, layer.Opacity);
            Frames(clock, window, 4);
            Assert.InRange(layer.Opacity, .001, .999);
            Assert.InRange(Assert.IsType<ScaleTransform>(layer.RenderTransform).ScaleX, .8, .999);
            if (!early) Frames(clock, window, 40);
            Press(Key.Escape);
            Assert.False(parent.IsSubMenuOpen);
            Assert.True(parent.IsFocused);
            Assert.True(popup.IsOpen);
            Assert.False(popup.IsHitTestVisible);
            Frames(clock, window, early ? 1 : 4);
            if (early) Assert.False(layer.IsVisible);
            else Assert.InRange(layer.Opacity, .001, .999);
            Press(Key.Right);
            Assert.True(parent.IsSubMenuOpen);
            Assert.True(leaf.IsFocused);
            if (early) Assert.Equal(0, layer.Opacity);
            Assert.True(popup.IsHitTestVisible);
            Frames(clock, window, 40);
            Assert.Equal(0, closed);
            Assert.Equal(1, layer.Opacity);
            Press(Key.Enter);
            Assert.Equal(1, command.Calls);
            Frames(clock, window, 40);
            Assert.False(flyout.IsPresented);
            Assert.False(popup.IsOpen);
            Assert.Equal(1, closed);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);

        void Press(Key key)
        {
            window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
            window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
            Flush(window);
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SubmenuMotionIsChosenOnOpenAndOwnerDetachCancelsPendingRemoval(bool interrupt)
    {
        using var clock = new MotionTestClockScope();
        var leaf = new MenuItem { Header = "Execute" };
        var parent = new MenuItem { Header = "Actions", Items = { leaf } };
        var flyout = new MaterialMenuFlyout { Items = { parent } };
        var (window, anchor) = Show(flyout);
        try
        {
            flyout.ShowAt(anchor);
            Frames(clock, window, 40);
            var popup = parent.GetVisualDescendants().OfType<Popup>().Single();
            parent.Open();
            Flush(window);
            Assert.Equal(1, popup.Child!.Opacity);
            MenuAppearance.SetAnimateSubmenus(flyout, true);
            parent.Close();
            Assert.False(popup.IsOpen);

            parent.Open();
            Frames(clock, window, interrupt ? 4 : 40);
            popup.Close();
            Assert.False(parent.IsSubMenuOpen);
            Assert.True(popup.IsOpen);
            Frames(clock, window, 1);
            Assert.Equal(!interrupt, popup.Child.IsVisible);
            parent.Open();
            Frames(clock, window, 40);
            Assert.True(popup.Child.IsVisible);
            Assert.True(popup.IsHitTestVisible);
            Assert.Equal(1, popup.Child.Opacity);
            parent.Close();
            Frames(clock, window, 2);
            flyout.Items.Remove(parent);
            Flush(window);
            Assert.False(popup.IsOpen);
            Assert.False(leaf.IsAttachedToVisualTree());
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void DismissedSubmenuCannotExecuteItsCommandFromTheExitingLayer()
    {
        using var clock = new MotionTestClockScope();
        var command = new CountingCommand();
        var leaf = new MenuItem { Header = "Execute", Command = command };
        var parent = new MenuItem { Header = "Actions", Items = { leaf } };
        MenuAppearance.SetAnimateSubmenus(parent, true);
        var flyout = new MaterialMenuFlyout { Items = { parent } };
        var (window, anchor) = Show(flyout);
        try
        {
            flyout.ShowAt(anchor);
            Frames(clock, window, 40);
            Click(window, parent);
            Frames(clock, window, 40);
            var popup = parent.GetVisualDescendants().OfType<Popup>().Single();
            Assert.True(parent.IsSubMenuOpen);
            Assert.True(leaf.Focus());
            parent.Close();
            Flush(window);
            Assert.True(parent.IsFocused);
            Assert.True(popup.IsOpen);
            Click(window, leaf);
            Assert.Equal(0, command.Calls);
            Frames(clock, window, 40);
            Assert.False(popup.IsOpen);
            Assert.True(popup.IsHitTestVisible);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    private static void Frames(MotionTestClockScope clock, Window window, int count)
    {
        for (var i = 0; i < count; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
    }
    private static void Click(Window window, Control control)
    {
        var point = control.TranslatePoint(new Rect(control.Bounds.Size).Center, window)!.Value;
        window.MouseMove(point); window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left);
    }
    private static void Flush(Window window)
    {
        Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); Dispatcher.UIThread.RunJobs();
    }
    private static (MotionTestWindow Window, Control Anchor) Show(MaterialMenuFlyout flyout, bool baseline = false)
    {
        var window = new MotionTestWindow { Width = 480, Height = 400 };
        window.Template = new FuncControlTemplate<Window>((owner, scope) =>
        {
            var content = new Avalonia.Controls.Presenters.ContentPresenter { Name = "PART_ContentPresenter" };
            content.Bind(Avalonia.Controls.Presenters.ContentPresenter.ContentProperty, owner.GetObservable(ContentControl.ContentProperty));
            var layers = new VisualLayerManager { Name = "PART_VisualLayerManager", Child = content };
            scope.Register(content.Name, content); scope.Register(layers.Name, layers); return layers;
        });
        window.Styles.Add(new MaterialTheme());
        var anchor = new Border { Width = 80, Height = 32, Margin = new Thickness(20), Background = Brushes.Gray, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        window.Content = new Grid { Children = { anchor } }; window.Show(); Flush(window);
        flyout.Popup.ShouldUseOverlayLayer = true;
        if (baseline) flyout.FlyoutPresenterTheme = (ControlTheme)window.FindResource("MaterialBaselineMenuTheme")!;
        return (window, anchor);
    }
    private sealed class CountingCommand : ICommand
    {
        public int Calls { get; private set; }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => Calls++;
        public event EventHandler? CanExecuteChanged { add { } remove { } }
    }
}
