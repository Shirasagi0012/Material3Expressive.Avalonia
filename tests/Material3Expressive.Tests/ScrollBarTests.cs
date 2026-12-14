using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Styles;
using Material3Expressive.Tokens;
using Xunit;

namespace Material3Expressive.Tests;

public sealed class ScrollBarTests
{
    [AvaloniaFact]
    public void Tokens_AreCompleteAndKeepRoleReferences() =>
        TokenScan.AssertComplete(new ScrollBarTokenSource(), typeof(MaterialTokens.Comp.ScrollBar));

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Template_KeepsNativeTrackAndDefaults(bool horizontal)
    {
        var bar = Bar(horizontal); var window = Show(bar);
        try
        {
            Assert.Equal(8, horizontal ? bar.Bounds.Height : bar.Bounds.Width);
            Assert.Equal(new CornerRadius(4), bar.CornerRadius);
            Assert.Equal(TimeSpan.FromMilliseconds(300), ScrollBarAppearance.GetHoverDuration(bar));
            var track = Assert.IsType<Track>(Part<Track>(bar, "PART_Track"));
            var thumb = Part<Thumb>(bar, "PART_Thumb");
            Assert.Equal(50, horizontal ? thumb.Bounds.Width : thumb.Bounds.Height);
            Assert.Equal(16, horizontal ? thumb.MinWidth : thumb.MinHeight);
            Assert.Equal(!horizontal, track.IsDirectionReversed);
            Assert.Equal(2, bar.GetVisualDescendants().OfType<RepeatButton>().Count());
            Assert.IsType<ScrollBarAutomationPeer>(ControlAutomationPeer.CreatePeerForElement(bar));
            Assert.False(bar.Focusable);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, false, "en-US", "Page Down")]
    [InlineData(true, false, "en-US", "Page Right")]
    [InlineData(true, true, "en-US", "Page Right")]
    [InlineData(false, false, "zh-CN", "向下翻页")]
    [InlineData(true, true, "zh-Hant-HK", "向右翻頁")]
    public void StockContextFlyout_IsReusedAndCallerOverrideSurvives(bool horizontal, bool rtl, string locale, string pageLabel)
    {
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(locale);
        var bar = Bar(horizontal);
        bar.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        bar.LargeChange = 7;
        var window = Show(bar, width: 460, height: 560);
        try
        {
            var menu = Assert.IsType<MenuFlyout>(bar.ContextFlyout);
            var pageId = horizontal ? "PageRight" : "PageDown";
            OpenAt(bar, .25);
            Assert.Same(bar, menu.Target);
            Assert.Equal(pageLabel, Item(pageId).Header);
            Assert.Equal(3, menu.Items.OfType<Separator>().Count());
            Activate(pageId);
            Assert.Equal(7, bar.Value);

            var other = Bar(horizontal);
            other.HorizontalAlignment = HorizontalAlignment.Left;
            other.VerticalAlignment = VerticalAlignment.Top;
            other.Margin = new Thickness(36, 36, 0, 0);
            other.FlowDirection = bar.FlowDirection;
            other.LargeChange = 11;
            other.Resources["StringScrollBar" + pageId] = "Localized page action";
            ((Grid)window.Content!).Children.Add(other);
            Flush();
            Assert.Same(menu, other.ContextFlyout);
            OpenAt(other, .5);
            Assert.Same(other, menu.Target);
            Assert.Equal("Localized page action", Item(pageId).Header);
            Activate(pageId);
            Assert.Equal(11, other.Value); Assert.Equal(7, bar.Value);

            OpenAt(bar, .25);
            Assert.Equal(pageLabel, Item(pageId).Header);
            Activate("ScrollHere");
            Assert.Equal(18.75, bar.Value, 4);
            OpenAt(bar, .25);
            Activate(horizontal ? "RightEdge" : "Bottom");
            Assert.Equal(bar.Maximum, bar.Value);

            var custom = new MenuFlyout { Items = { new MenuItem { Header = "Custom" } } };
            bar.ContextFlyout = custom;
            bar.Orientation = horizontal ? Orientation.Vertical : Orientation.Horizontal;
            Flush();
            Assert.Same(custom, bar.ContextFlyout);
            bar.ContextFlyout = null;
            Flush();
            Assert.Null(bar.ContextFlyout);
            bar.ClearValue(Control.ContextFlyoutProperty);
            Assert.IsType<MenuFlyout>(bar.ContextFlyout);
            Assert.NotSame(menu, bar.ContextFlyout);

            void OpenAt(ScrollBar owner, double fraction)
            {
                var track = Part<Track>(owner, "PART_Track");
                var p = horizontal ? new Point(track.Bounds.Width * fraction, track.Bounds.Height / 2)
                    : new Point(track.Bounds.Width / 2, track.Bounds.Height * fraction);
                var point = track.TranslatePoint(p, window)!.Value;
                window.MouseDown(point, MouseButton.Right); window.MouseUp(point, MouseButton.Right);
                Flush();
                Assert.True(menu.IsOpen);
            }

            MenuItem Item(string id) => menu.Items.OfType<MenuItem>().Single(item =>
                AutomationProperties.GetAutomationId(item) == id);

            void Activate(string id)
            {
                var item = Item(id);
                Assert.NotNull(item.Command);
                var point = Center(item, window);
                window.MouseMove(point); window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left);
                Flush();
                Assert.False(menu.IsOpen);
            }

            void Flush() { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
        }
        finally { window.Close(); CultureInfo.CurrentUICulture = previous; }
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void NativePagingAndDrag_WriteThroughBinding(bool horizontal, bool rtl)
    {
        var source = new ScrollBar { Maximum = 75, Value = 0 };
        var bar = Bar(horizontal);
        bar.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        bar.LargeChange = 7;
        bar.Bind(RangeBase.ValueProperty, new Binding(nameof(ScrollBar.Value)) { Source = source, Mode = BindingMode.TwoWay });
        var window = Show(bar);
        try
        {
            var page = Part<RepeatButton>(bar, "PART_PageDownButton");
            var point = Center(page, window);
            window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left);
            Assert.Equal(7, bar.Value); Assert.Equal(7, source.Value);
            window.UpdateLayout();
            var thumb = Part<Thumb>(bar, "PART_Thumb");
            point = Center(thumb, window);
            window.MouseDown(point, MouseButton.Left);
            window.MouseMove(point + (horizontal ? new Vector(rtl ? -20 : 20, 0) : new Vector(0, 20)));
            window.MouseUp(point, MouseButton.Left);
            Assert.True(bar.Value > 7); Assert.Equal(bar.Value, source.Value);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void WholeTrackHover_AnimatesWithoutExpansionDelayOrThicknessChange()
    {
        using var clock = new MotionTestClockScope();
        var bar = Bar(); var window = Show(bar);
        try
        {
            var visual = Part<ScrollBarThumb>(bar, "PART_ThumbVisual");
            var normal = ScrollBarAppearance.GetUnhoverColor(bar); var hover = ScrollBarAppearance.GetHoverColor(bar);
            Assert.Equal(normal, visual.PaintedColor);
            window.MouseMove(Center(Part<RepeatButton>(bar, "PART_PageDownButton"), window));
            Assert.True(bar.IsPointerOver); Assert.False(bar.IsExpanded);
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            clock.AdvanceBy(TimeSpan.FromMilliseconds(150));
            Assert.InRange(visual.PaintedColor.A, (byte)(normal.A + 1), (byte)(hover.A - 1));
            clock.AdvanceBy(TimeSpan.FromMilliseconds(150));
            Assert.Equal(hover, visual.PaintedColor); Assert.Equal(8, bar.Bounds.Width);
            bar.AllowAutoHide = false; Assert.True(bar.IsExpanded);
            window.MouseMove(new Point(220, 220)); Settle(clock);
            Assert.Equal(normal, visual.PaintedColor); Assert.Equal(8, bar.Bounds.Width);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void DragOutsideTrack_KeepsHighlightUntilNativeRelease()
    {
        using var clock = new MotionTestClockScope();
        var bar = Bar(); var window = Show(bar);
        try
        {
            var visual = Part<ScrollBarThumb>(bar, "PART_ThumbVisual");
            var point = Center(Part<Thumb>(bar, "PART_Thumb"), window);
            window.MouseDown(point, MouseButton.Left);
            var outside = new Point(120, 100);
            window.MouseMove(outside); window.UpdateLayout(); Settle(clock);
            Assert.False(bar.IsPointerOver); Assert.True(bar.Value > 0);
            Assert.Equal(ScrollBarAppearance.GetHoverColor(bar), visual.PaintedColor);
            window.MouseUp(outside, MouseButton.Left); Settle(clock);
            Assert.Equal(ScrollBarAppearance.GetUnhoverColor(bar), visual.PaintedColor);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void NativeCaptureLoss_ClearsDragHighlight()
    {
        using var clock = new MotionTestClockScope();
        var bar = Bar(); var window = Show(bar);
        try
        {
            var thumb = Part<Thumb>(bar, "PART_Thumb");
            IPointer? pointer = null;
            thumb.AddHandler(InputElement.PointerPressedEvent, (_, e) => pointer = e.Pointer,
                handledEventsToo: true);
            window.MouseDown(Center(thumb, window), MouseButton.Left);
            Assert.NotNull(pointer); Assert.NotNull(pointer.Captured);
            window.MouseMove(new Point(120, 100)); Settle(clock);
            var visual = Part<ScrollBarThumb>(bar, "PART_ThumbVisual");
            Assert.Equal(ScrollBarAppearance.GetHoverColor(bar), visual.PaintedColor);
            pointer.Capture(null); Settle(clock);
            Assert.Equal(ScrollBarAppearance.GetUnhoverColor(bar), visual.PaintedColor);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void HoverExitDuringTween_RetargetsFromCurrentColor()
    {
        using var clock = new MotionTestClockScope();
        var bar = Bar(); var window = Show(bar);
        try
        {
            var visual = Part<ScrollBarThumb>(bar, "PART_ThumbVisual");
            var normal = ScrollBarAppearance.GetUnhoverColor(bar);
            window.MouseMove(Center(Part<RepeatButton>(bar, "PART_PageDownButton"), window));
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            clock.AdvanceBy(TimeSpan.FromMilliseconds(100));
            var halfway = visual.PaintedColor;
            Assert.True(halfway.A > normal.A);
            window.MouseMove(new Point(220, 220));
            Assert.Equal(halfway, visual.PaintedColor);
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            clock.AdvanceBy(TimeSpan.FromMilliseconds(100));
            Assert.InRange(visual.PaintedColor.A, (byte)(normal.A + 1), (byte)(halfway.A - 1));
            clock.AdvanceBy(TimeSpan.FromMilliseconds(200));
            Assert.Equal(normal, visual.PaintedColor); Assert.Equal(0, clock.PendingFrameCount);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void OrientationTemplateReplacement_DetachesOldFeedback()
    {
        using var clock = new MotionTestClockScope();
        var bar = Bar(); var window = Show(bar);
        try
        {
            window.MouseMove(Center(Part<RepeatButton>(bar, "PART_PageDownButton"), window));
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            clock.AdvanceBy(TimeSpan.FromMilliseconds(100));
            var oldVisual = Part<ScrollBarThumb>(bar, "PART_ThumbVisual");
            bar.Orientation = Orientation.Horizontal; bar.Width = 200; bar.Height = double.NaN;
            window.UpdateLayout();
            var visual = Part<ScrollBarThumb>(bar, "PART_ThumbVisual");
            Assert.NotSame(oldVisual, visual);
            var detachedColor = oldVisual.PaintedColor;
            ScrollBarAppearance.SetUnhoverColor(bar, Colors.Red);
            window.MouseMove(new Point(220, 220)); Settle(clock);
            Assert.Equal(Colors.Red, visual.PaintedColor);
            Assert.Equal(detachedColor, oldVisual.PaintedColor);
            Assert.Equal(8, bar.Bounds.Height); Assert.Equal(0, clock.PendingFrameCount);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void DynamicOnSurfaceAndAppearanceOverrides_UpdateColorAndGeometry()
    {
        using var clock = new MotionTestClockScope();
        var bar = Bar(); var window = Show(bar);
        try
        {
            var visual = Part<ScrollBarThumb>(bar, "PART_ThumbVisual");
            var color = Color.Parse("#126E60");
            bar.Resources[MaterialTokens.Sys.Color.OnSurface] = color;
            Settle(clock);
            Assert.Equal(Color.FromArgb(31, color.R, color.G, color.B), visual.PaintedColor);
            Assert.Equal(Color.FromArgb(128, color.R, color.G, color.B), ScrollBarAppearance.GetHoverColor(bar));
            ScrollBarAppearance.SetUnhoverColor(bar, Colors.Red);
            ScrollBarAppearance.SetThickness(bar, 12);
            ScrollBarAppearance.SetThumbMinLength(bar, 80);
            bar.CornerRadius = new CornerRadius(2);
            window.UpdateLayout(); Settle(clock);
            Assert.Equal(Colors.Red, visual.PaintedColor); Assert.Equal(new CornerRadius(2), visual.CornerRadius);
            Assert.Equal(12, bar.Bounds.Width); Assert.Equal(80, Part<Thumb>(bar, "PART_Thumb").Bounds.Height);
            bar.Resources[MaterialTokens.Sys.Color.OnSurface] = Colors.Blue;
            Settle(clock); Assert.Equal(Colors.Red, visual.PaintedColor);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ThumbAfterMove_StillAnimatesOnNativeHover()
    {
        using var clock = new MotionTestClockScope();
        var bar = Bar();
        bar.HorizontalAlignment = HorizontalAlignment.Left;
        var window = clock.ShowAfterMove(bar);
        try
        {
            var thumb = Part<ScrollBarThumb>(bar, "PART_ThumbVisual");
            Assert.Equal(ScrollBarAppearance.GetUnhoverColor(bar), thumb.PaintedColor);
            window.MouseMove(Center(Part<RepeatButton>(bar, "PART_PageDownButton"), window));
            Assert.True(bar.IsPointerOver);
            Settle(clock);
            Assert.Equal(ScrollBarAppearance.GetHoverColor(bar), thumb.PaintedColor);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void DetachDuringAnimation_CancelsAndReattachUsesCurrentState()
    {
        using var clock = new MotionTestClockScope();
        var bar = Bar(); var window = Show(bar); var root = (Grid)window.Content!;
        try
        {
            window.MouseMove(Center(Part<RepeatButton>(bar, "PART_PageDownButton"), window));
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            clock.AdvanceBy(TimeSpan.FromMilliseconds(100));
            var visual = Part<ScrollBarThumb>(bar, "PART_ThumbVisual");
            root.Children.Remove(bar); Dispatcher.UIThread.RunJobs();
            var oldColor = visual.PaintedColor;
            clock.AdvanceBy(TimeSpan.FromMilliseconds(400));
            Assert.Equal(oldColor, visual.PaintedColor); Assert.Equal(0, clock.PendingFrameCount);
            window.MouseMove(new Point(220, 220)); root.Children.Add(bar); window.UpdateLayout();
            Assert.Equal(ScrollBarAppearance.GetUnhoverColor(bar), visual.PaintedColor);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void NativeScrollViewer_KeepsBindingVisibilityAndDeferredScrolling()
    {
        var viewer = new ScrollViewer { Width = 160, Height = 140, AllowAutoHide = false,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            IsDeferredScrollingEnabled = true, Content = new Border { Width = 400, Height = 500 } };
        var window = Show(viewer);
        try
        {
            // SmoothScroll connects to its owner on Loaded, after the first layout pass.
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var bar = Part<ScrollBar>(viewer, "PART_VerticalScrollBar");
            Assert.IsType<ScrollBarThumb>(Part<ScrollBarThumb>(bar, "PART_ThumbVisual"));
            Assert.Equal(viewer.Viewport.Height, bar.ViewportSize);
            Assert.Equal(viewer.ScrollBarMaximum.Y, bar.Maximum);
            Assert.True(Part<Track>(bar, "PART_Track").DeferThumbDrag);
            viewer.Offset = new Vector(20, 40); Assert.Equal(40, bar.Value);
            bar.Value = 60; Assert.Equal(60, viewer.Offset.Y);
            viewer.Content = new Border { Width = 40, Height = 40 }; window.UpdateLayout();
            Assert.False(bar.IsVisible); Assert.Equal(0, viewer.Offset.Y);
        }
        finally { window.Close(); }
    }

    private static ScrollBar Bar(bool horizontal = false) => new()
    {
        Orientation = horizontal ? Orientation.Horizontal : Orientation.Vertical,
        Maximum = 75, ViewportSize = 25,
        Width = horizontal ? 200 : double.NaN, Height = horizontal ? double.NaN : 200,
    };
    private static T Part<T>(Control owner, string name) where T : Control =>
        owner.GetVisualDescendants().OfType<T>().Single(c => c.Name == name);
    private static Point Center(Control control, Window window) =>
        control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
    private static void Settle(MotionTestClockScope clock)
    {
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        clock.AdvanceBy(TimeSpan.FromMilliseconds(300));
    }
    private static MotionTestWindow Show(Control control, double width = 260, double height = 240)
    {
        control.HorizontalAlignment = HorizontalAlignment.Left; control.VerticalAlignment = VerticalAlignment.Top;
        var window = new MotionTestWindow { Width = width, Height = height };
        window.Styles.Add(new MaterialTheme());
        window.Content = new Grid { Children = { control } }; window.Show(); window.UpdateLayout(); return window;
    }
}
