using Avalonia.Animation.Easings;
using ComposeAnimation.Runtime;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Overlays;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Tokens;
using Xunit;

namespace Material3Expressive.Tests;

public class NavigationDrawerTests
{
    [AvaloniaTheory]
    [InlineData("permanent", true)]
    [InlineData("dismissible", false)]
    [InlineData("dismissible", true)]
    public void NonModalDrawer_HasNoScrimActionInAutomationTree(string kind, bool open)
    {
        using var clock = new MotionTestClockScope();
        var drawer = Create(kind, open);
        var window = Show(drawer);
        try
        {
            var action = drawer.GetVisualDescendants().OfType<DrawerScrim>().Single();
            var peer = ControlAutomationPeer.CreatePeerForElement(action)!;
            Assert.DoesNotContain(peer, AutomationTree(drawer));
            Assert.Null(peer.GetProvider<IInvokeProvider>());
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("modal")]
    [InlineData("dismissible")]
    [InlineData("permanent")]
    public void DrawerHost_DismissActionFollowsOpenStateIndependentlyOfScrim(string kind)
    {
        using var clock = new MotionTestClockScope();
        var drawer = Create(kind, false);
        var window = Show(drawer);
        try
        {
            var peer = ControlAutomationPeer.CreatePeerForElement(drawer)!;
            Assert.NotNull(peer.GetProvider<ISelectionProvider>());
            Assert.Null(peer.GetProvider<IInvokeProvider>());
            if (drawer is not DismissibleNavigationDrawer changing) return;

            _ = changing.State.OpenAsync();
            Advance(clock, window, 90);
            changing.GesturesEnabled = false;
            if (drawer is ModalNavigationDrawer modal) modal.ScrimBrush = null;
            window.UpdateLayout();
            var dismiss = Assert.IsAssignableFrom<IInvokeProvider>(peer.GetProvider<IInvokeProvider>());
            dismiss.Invoke();
            Advance(clock, window, 90);
            Assert.True(changing.State.IsClosed);
            Assert.Null(peer.GetProvider<IInvokeProvider>());
            Assert.NotNull(peer.GetProvider<ISelectionProvider>());

            // An old handle must not cancel opening before the Open value settles.
            _ = changing.State.OpenAsync();
            Advance(clock, window, 2);
            dismiss.Invoke();
            Advance(clock, window, 90);
            Assert.True(changing.State.IsOpen);
            window.Content = null;
            Assert.Null(peer.GetProvider<IInvokeProvider>());
            dismiss.Invoke();
            Assert.Equal(DrawerValue.Open, changing.State.TargetValue);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ModalScrim_ActionFollowsSettledValueWhileBackdropKeepsAnimating()
    {
        using var clock = new MotionTestClockScope();
        var drawer = (ModalNavigationDrawer)Create("modal", false);
        var window = Show(drawer);
        try
        {
            var action = drawer.GetVisualDescendants().OfType<DrawerScrim>().Single();
            var backdrop = Assert.IsType<Border>(action.GetVisualParent());
            var peer = ControlAutomationPeer.CreatePeerForElement(action)!;
            void CheckAction(bool exposed)
            {
                Assert.Equal(exposed, AutomationTree(drawer).Contains(peer));
                Assert.Equal(exposed, peer.GetProvider<IInvokeProvider>() is not null);
                Assert.Equal(exposed, backdrop.IsHitTestVisible);
            }
            bool ObserveTransition()
            {
                var sawIntermediate = false;
                for (var i = 0; i < 90; i++)
                {
                    Advance(clock, window, 1);
                    CheckAction(drawer.State.IsOpen);
                    sawIntermediate |= backdrop.Opacity is > 0 and < 1;
                }
                return sawIntermediate;
            }

            CheckAction(false);
            _ = drawer.State.OpenAsync();
            Assert.True(ObserveTransition());
            CheckAction(true);

            var invoke = Assert.IsAssignableFrom<IInvokeProvider>(peer.GetProvider<IInvokeProvider>());
            drawer.ScrimBrush = null;
            window.UpdateLayout();
            CheckAction(false);
            invoke.Invoke(); // A client may still hold its previous peer.
            Assert.Equal(DrawerValue.Open, drawer.State.TargetValue);
            drawer.ScrimBrush = Brushes.Transparent;
            window.UpdateLayout();
            CheckAction(true);
            drawer.GesturesEnabled = false;
            invoke.Invoke();
            Assert.Equal(DrawerValue.Open, drawer.State.TargetValue);
            drawer.GesturesEnabled = true;
            invoke.Invoke();
            Assert.True(ObserveTransition());
            Assert.True(drawer.State.IsClosed);
            CheckAction(false);
        }
        finally { window.Close(); }
    }

    private static IEnumerable<AutomationPeer> AutomationTree(Control control)
    {
        static IEnumerable<AutomationPeer> Walk(AutomationPeer peer)
        {
            yield return peer;
            foreach (var child in peer.GetChildren() ?? Array.Empty<AutomationPeer>())
                foreach (var descendant in Walk(child)) yield return descendant;
        }
        return Walk(ControlAutomationPeer.CreatePeerForElement(control)!);
    }

    [AvaloniaTheory]
    [InlineData("modal")]
    [InlineData("dismissible")]
    public void ReplacingStateDuringAnimation_CancelsDetachedState(string kind)
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create(kind, false);
        var window = Show(drawer);
        try
        {
            var previous = drawer.State;
            var opening = previous.OpenAsync();
            Advance(clock, window, 5);
            Assert.True(previous.IsAnimationRunning);
            var offset = previous.CurrentOffset;

            var replacement = new DrawerState(DrawerValue.Closed);
            drawer.State = replacement;
            ((DismissibleDrawerSheet)drawer.DrawerContent!).State = replacement;
            Advance(clock, window, 40);
            Assert.True(opening.IsCompletedSuccessfully);
            Assert.False(previous.IsAnimationRunning);
            Assert.Equal(offset, previous.CurrentOffset);
            Assert.True(replacement.IsClosed);
            Assert.False(replacement.IsAnimationRunning);
            Assert.Equal(-360, replacement.CurrentOffset);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("modal")]
    [InlineData("dismissible")]
    public void ReplacingStateDuringChildPress_PreservesChildCapture(string kind)
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create(kind, true);
        var window = Show(drawer);
        try
        {
            var item = drawer.GetVisualDescendants().OfType<NavigationDrawerItem>().Single();
            var clicks = 0;
            item.Click += (_, _) => clicks++;
            var point = item.TranslatePoint(new Point(80, 28), window)!.Value;
            window.MouseMove(point); window.MouseDown(point, MouseButton.Left);
            drawer.State = new DrawerState(DrawerValue.Open);
            window.UpdateLayout();
            window.MouseUp(point, MouseButton.Left);
            Assert.Equal(1, clicks);
            Assert.Equal(0, drawer.State.CurrentOffset);
            Assert.False(drawer.State.IsAnimationRunning);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("modal")]
    [InlineData("dismissible")]
    public void DisablingScrimDismissal_DoesNotReleaseChildButtonCapture(string kind)
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create(kind, true);
        var window = Show(drawer);
        try
        {
            var item = drawer.GetVisualDescendants().OfType<NavigationDrawerItem>().Single();
            var clicks = 0;
            item.Click += (_, _) => clicks++;
            var point = item.TranslatePoint(new Point(80, 28), window)!.Value;
            window.MouseMove(point); window.MouseDown(point, MouseButton.Left);
            drawer.GesturesEnabled = false;
            Advance(clock, window, 1);
            window.MouseUp(point, MouseButton.Left);
            Assert.Equal(1, clicks);
            Assert.Equal(0, drawer.State.CurrentOffset);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void RemovingDrawer_CancelsPendingFocusWithoutWaitingForAnotherFrame()
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create("modal", false);
        var window = Show(drawer);
        try
        {
            drawer.State.SnapToAsync(DrawerValue.Open).GetAwaiter().GetResult();
            Assert.True(clock.PendingFrameCount > 0);
            window.Content = null;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(0, clock.PendingFrameCount);
            window.Content = drawer;
            window.UpdateLayout();
            Advance(clock, window, 1);
            Assert.True(drawer.GetVisualDescendants().OfType<NavigationDrawerItem>().Single().IsFocused);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("modal", false, false)]
    [InlineData("modal", false, true)]
    [InlineData("modal", true, false)]
    [InlineData("modal", true, true)]
    [InlineData("dismissible", false, false)]
    [InlineData("dismissible", false, true)]
    [InlineData("dismissible", true, false)]
    [InlineData("dismissible", true, true)]
    public void DragFromContentOrSheet_KeepsBothMovesAndTheRelease(string kind, bool open, bool touch)
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create(kind, open);
        drawer.IsSwipeEnabled = false;
        var surface = new Border { Background = Brushes.Transparent, Height = 300 };
        if (open) ((DrawerSheet)drawer.DrawerContent!).Content = surface;
        else drawer.Content = surface;
        var window = Show(drawer);
        try
        {
            IPointer? pointer = null;
            var moves = 0;
            var releases = 0;
            surface.PointerPressed += (_, e) => pointer = e.Pointer;
            surface.PointerMoved += (_, e) =>
            {
                if (e.GetCurrentPoint(surface).Properties.IsLeftButtonPressed) moves++;
            };
            surface.PointerReleased += (_, _) => releases++;
            var start = surface.TranslatePoint(new Point(180, 200), window)!.Value;
            var delta = new Vector(open ? -50 : 50, 0);
            var end = start + 2 * delta;
            var offset = drawer.State.CurrentOffset;
            void VerifyMoves(Action<Point> move)
            {
                Assert.Same(surface, pointer?.Captured);
                move(start + delta);
                move(end);
                Assert.Same(surface, pointer?.Captured);
                Assert.Equal(2, moves);
                Assert.Equal(offset, drawer.State.CurrentOffset);
            }

            if (touch)
            {
                using var contact = window.TouchBegin(start);
                VerifyMoves(point => window.TouchMove(contact, point));
                window.TouchEnd(contact, end);
            }
            else
            {
                window.MouseDown(start, MouseButton.Left);
                VerifyMoves(point => window.MouseMove(point, RawInputModifiers.LeftMouseButton));
                window.MouseUp(end, MouseButton.Left);
            }
            Assert.Equal(1, releases);
            Assert.Null(pointer!.Captured);
            Assert.Equal(offset, drawer.State.CurrentOffset);
            Assert.Equal(open, drawer.State.IsOpen);
            Assert.False(drawer.State.IsAnimationRunning);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("modal", false)]
    [InlineData("modal", true)]
    [InlineData("dismissible", false)]
    [InlineData("dismissible", true)]
    public void MovingDrawer_LeavesButtonClickableAndPressingSheetDoesNotInterrupt(string kind, bool touch)
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create(kind, false);
        drawer.IsSwipeEnabled = false;
        var button = new Button { Content = "Select", Width = 90, Height = 40 };
        drawer.Content = new Canvas { Children = { button } };
        Canvas.SetLeft(button, 240);
        Canvas.SetTop(button, 180);
        var sheet = (DrawerSheet)drawer.DrawerContent!;
        var window = Show(drawer);
        try
        {
            var clicks = 0;
            button.Click += (_, _) => clicks++;
            var spec = new TweenSpec<float>(TimeSpan.FromMilliseconds(320), easing: new LinearEasing());
            var opening = drawer.State.AnimateToAsync(DrawerValue.Open, spec);
            Advance(clock, window, 6);
            var onButton = button.TranslatePoint(new Point(45, 20), window)!.Value;
            window.MouseDown(onButton, MouseButton.Left);
            window.MouseUp(onButton, MouseButton.Left);
            Assert.Equal(1, clicks);
            Assert.True(drawer.State.IsAnimationRunning);

            PointerPressedEventArgs? sheetPress = null;
            sheet.AddHandler(InputElement.PointerPressedEvent, (_, e) => sheetPress = e,
                RoutingStrategies.Bubble, handledEventsToo: true);
            var onSheet = sheet.TranslatePoint(new Point(sheet.Bounds.Width - 35, 180), window)!.Value;
            var end = onSheet + new Vector(26, 0);
            var before = drawer.State.CurrentOffset;
            void VerifyAnimation(Action<Point> move)
            {
                Assert.NotNull(sheetPress);
                Assert.True(drawer.State.IsAnimationRunning);
                move(end);
                Assert.Equal(before, drawer.State.CurrentOffset);
                Assert.NotSame(drawer, sheetPress.Pointer.Captured);
                Advance(clock, window, 4);
                Assert.True(drawer.State.CurrentOffset > before);
            }

            if (touch)
            {
                using var contact = window.TouchBegin(onSheet);
                VerifyAnimation(point => window.TouchMove(contact, point));
                window.TouchEnd(contact, end);
            }
            else
            {
                window.MouseDown(onSheet, MouseButton.Left);
                VerifyAnimation(point => window.MouseMove(point, RawInputModifiers.LeftMouseButton));
                window.MouseUp(end, MouseButton.Left);
            }
            Advance(clock, window, 30);
            Assert.True(opening.IsCompletedSuccessfully);
            Assert.True(drawer.State.IsOpen);
            Assert.Equal(0, drawer.State.CurrentOffset);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("modal")]
    [InlineData("dismissible")]
    public void DraggingContentSlider_DoesNotMoveDrawer(string kind)
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create(kind, false);
        var slider = new Slider { Minimum = 0, Maximum = 100, Value = 40, Width = 240,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        drawer.Content = slider;
        var window = Show(drawer);
        try
        {
            var thumb = slider.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.Thumb>().Single();
            var point = thumb.TranslatePoint(new Point(thumb.Bounds.Width / 2, thumb.Bounds.Height / 2), window)!.Value;
            window.MouseMove(point); window.MouseDown(point, MouseButton.Left);
            window.MouseMove(point + new Vector(60, 0), RawInputModifiers.LeftMouseButton);
            window.MouseUp(point + new Vector(60, 0), MouseButton.Left);
            Assert.True(slider.Value > 40);
            Assert.Equal(-360, drawer.State.CurrentOffset);
            Assert.False(drawer.State.IsAnimationRunning);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("modal", "PART_DecreaseButton", false)]
    [InlineData("modal", "PART_IncreaseButton", false)]
    [InlineData("dismissible", "PART_DecreaseButton", false)]
    [InlineData("dismissible", "PART_IncreaseButton", false)]
    [InlineData("modal", "PART_DecreaseButton", true)]
    [InlineData("modal", "PART_IncreaseButton", true)]
    public void DraggingContentSliderTrack_RetainsTheTrackPress(string kind, string part, bool touch)
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create(kind, false);
        var slider = new Slider { Minimum = 0, Maximum = 100, Value = 50, Width = 320,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        drawer.Content = slider;
        var window = Show(drawer);
        try
        {
            var trackButton = slider.GetVisualDescendants().OfType<Button>().Single(button => button.Name == part);
            var start = trackButton.TranslatePoint(new Point(trackButton.Bounds.Width / 2, trackButton.Bounds.Height / 2), window)!.Value;
            var end = start + new Vector(60, 0);
            PointerPressedEventArgs? press = null;
            drawer.AddHandler(InputElement.PointerPressedEvent, (_, e) => press = e, RoutingStrategies.Bubble, handledEventsToo: true);

            void CheckTrackDrag(Action<Point> move)
            {
                Assert.NotNull(press);
                var source = Assert.IsAssignableFrom<Visual>(press.Source);
                Assert.True(source == trackButton || trackButton.IsVisualAncestorOf(source));
                Assert.True(press.Handled);
                var capture = Assert.IsAssignableFrom<Visual>(press.Pointer.Captured);
                Assert.True(capture == trackButton || trackButton.IsVisualAncestorOf(capture));
                Assert.NotEqual(50, slider.Value);
                foreach (var x in new[] { 24, 42, 60 })
                {
                    var previous = slider.Value;
                    move(start + new Vector(x, 0));
                    Assert.True(slider.Value > previous);
                    Assert.Same(capture, press.Pointer.Captured);
                    Assert.Equal(-360, drawer.State.CurrentOffset);
                }
            }

            if (touch)
            {
                using var contact = window.TouchBegin(start);
                CheckTrackDrag(point => window.TouchMove(contact, point));
                window.TouchEnd(contact, end);
            }
            else
            {
                window.MouseDown(start, MouseButton.Left);
                CheckTrackDrag(point => window.MouseMove(point, RawInputModifiers.LeftMouseButton));
                window.MouseUp(end, MouseButton.Left);
            }
            Assert.Null(press!.Pointer.Captured);
            Assert.Equal(DrawerValue.Closed, drawer.State.TargetValue);
            Assert.False(drawer.State.IsAnimationRunning);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("modal")]
    [InlineData("dismissible")]
    public void DragSelectingTextInContent_RetainsTheTextPresenterCapture(string kind)
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create(kind, false);
        const string text = "The quick brown fox jumps over the lazy dog";
        var input = new TextBox { Text = text, Width = 400,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        drawer.Content = input;
        var window = Show(drawer);
        try
        {
            var presenter = input.GetVisualDescendants().OfType<TextPresenter>().Single(p => p.Name == "PART_TextPresenter");
            Point CharacterPoint(int index)
            {
                var bounds = presenter.TextLayout.HitTestTextPosition(index);
                return presenter.TranslatePoint(new Point(bounds.X + 1, bounds.Center.Y), window)!.Value;
            }

            PointerPressedEventArgs? press = null;
            drawer.AddHandler(InputElement.PointerPressedEvent, (_, e) => press = e, RoutingStrategies.Bubble, handledEventsToo: true);
            var start = CharacterPoint(4);
            window.MouseDown(start, MouseButton.Left);
            Assert.NotNull(press);
            Assert.True(press.Handled);
            Assert.Same(presenter, press.Pointer.Captured);
            Assert.Equal(4, input.CaretIndex);
            foreach (var endIndex in new[] { 9, 15, 19 })
            {
                window.MouseMove(CharacterPoint(endIndex), RawInputModifiers.LeftMouseButton);
                Advance(clock, window, 1);
                Assert.Equal(text[4..endIndex], input.SelectedText);
                Assert.Same(presenter, press.Pointer.Captured);
                Assert.Equal(-360, drawer.State.CurrentOffset);
            }
            window.MouseUp(CharacterPoint(19), MouseButton.Left);
            Assert.Equal(text[4..19], input.SelectedText);
            Assert.Null(press.Pointer.Captured);
            Assert.Equal(DrawerValue.Closed, drawer.State.TargetValue);
            Assert.False(drawer.State.IsAnimationRunning);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void DragWithinPressedButton_PreservesClick()
    {
        using var clock = new MotionTestClockScope();
        var drawer = (ModalNavigationDrawer)Create("modal", false);
        var button = new Button { Content = "Select", Width = 130, Height = 40,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        drawer.Content = new Grid { Background = Brushes.Transparent, Children = { button } };
        var window = Show(drawer);
        try
        {
            var clicks = 0;
            button.Click += (_, _) => clicks++;
            var start = button.TranslatePoint(new Point(35, 20), window)!.Value;
            var end = start + new Vector(48, 0);
            window.MouseDown(start, MouseButton.Left);
            window.MouseMove(end, RawInputModifiers.LeftMouseButton);
            Assert.Equal(-360, drawer.State.CurrentOffset);
            window.MouseUp(end, MouseButton.Left);
            Assert.Equal(1, clicks);
            Assert.False(drawer.State.IsAnimationRunning);

        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ModalScrim_OnlyDismissesOnAClick(bool touch, bool returnToStart)
    {
        using var clock = new MotionTestClockScope();
        var drawer = (ModalNavigationDrawer)Create("modal", true);
        drawer.IsSwipeEnabled = false;
        var window = Show(drawer);
        try
        {
            var start = new Point(460, 220);
            var away = start - new Vector(70, 0);
            var end = returnToStart ? start : away;
            if (touch)
            {
                using var contact = window.TouchBegin(start);
                window.TouchMove(contact, away);
                Assert.Equal(0, drawer.State.CurrentOffset);
                if (returnToStart) window.TouchMove(contact, start);
                window.TouchEnd(contact, end);
            }
            else
            {
                window.MouseDown(start, MouseButton.Left);
                window.MouseMove(away, RawInputModifiers.LeftMouseButton);
                Assert.Equal(0, drawer.State.CurrentOffset);
                if (returnToStart) window.MouseMove(start, RawInputModifiers.LeftMouseButton);
                window.MouseUp(end, MouseButton.Left);
            }
            Assert.Equal(DrawerValue.Open, drawer.State.TargetValue);
            Assert.False(drawer.State.IsAnimationRunning);

            void Tap()
            {
                if (touch)
                {
                    using var contact = window.TouchBegin(start);
                    window.TouchEnd(contact, start);
                }
                else
                {
                    window.MouseDown(start, MouseButton.Left);
                    window.MouseUp(start, MouseButton.Left);
                }
            }
            Assert.True(drawer.GesturesEnabled);
            drawer.GesturesEnabled = false;
            Tap();
            Assert.Equal(DrawerValue.Open, drawer.State.TargetValue);
            drawer.GesturesEnabled = true;
            Tap();
            Assert.Equal(DrawerValue.Closed, drawer.State.TargetValue);
            Assert.True(drawer.State.IsAnimationRunning);
            Advance(clock, window, 70);
            Assert.True(drawer.State.IsClosed);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("modal", true, 0, 520)]
    [InlineData("modal", false, 0, 520)]
    [InlineData("dismissible", true, 360, 520)]
    [InlineData("dismissible", false, 0, 520)]
    [InlineData("permanent", true, 360, 160)]
    public void Containers_PreserveOverlayPushAndRemainingWidth(string kind, bool open, double pageX, double pageWidth)
    {
        using var clock = new MotionTestClockScope();
        var drawer = Create(kind, open); var window = Show(drawer);
        try
        {
            var page = (Control)drawer.Content!; var sheet = (DrawerSheet)drawer.DrawerContent!;
            Assert.Empty(page.GetVisualAncestors().Prepend(page).OfType<Control>().Where(v => v.ClipToBounds && v != window).Select(v => v.GetType().Name));
            Assert.Equal(360, sheet.Bounds.Width); Assert.Equal(300, sheet.Bounds.Height);
            Assert.False(sheet.ClipToBounds); // Surface may stretch past the sheet when opening overshoots.
            Assert.Equal(pageX, page.TranslatePoint(default, window)!.Value.X); Assert.Equal(pageWidth, page.Bounds.Width);
            if (drawer is DismissibleNavigationDrawer d) Assert.Equal(open ? 0 : -360, d.State.CurrentOffset);
        }
        finally { window.Close(); }
    }
    [AvaloniaTheory]
    [InlineData(null, 240)]
    [InlineData(100d, 100)]
    [InlineData(420d, 420)]
    public void Sheet_AutoMinimumRespectsFixedIncomingConstraints(double? width, double expected)
    {
        using var clock = new MotionTestClockScope();
        var sheet = new ModalDrawerSheet { HorizontalAlignment = HorizontalAlignment.Left };
        if (width is { } w) sheet.Width = w;
        var window = Show(sheet);
        try { Assert.Equal(expected, sheet.Bounds.Width); Assert.Equal(300, sheet.Bounds.Height); }
        finally { window.Close(); }
    }
    [AvaloniaTheory]
    [InlineData("modal", 360)]
    [InlineData("dismissible", 100)]
    [InlineData("permanent", 460)]
    public void UnboundedMeasure_PreservesBoxContentAndRowWidths(string kind, double expected)
    {
        using var clock = new MotionTestClockScope();
        var drawer = Create(kind, true); drawer.Content = new Border { Width = 100, Height = 80 };
        var window = Show(new StackPanel { Orientation = Orientation.Horizontal, Children = { drawer } });
        try { Assert.Equal(expected, drawer.DesiredSize.Width); }
        finally { window.Close(); }
    }
    [AvaloniaFact]
    public void HoistedState_IsIndependentAndInitiallyUnmeasured()
    {
        var first = new ModalNavigationDrawer(); var second = new ModalNavigationDrawer();
        Assert.NotSame(first.State, second.State); Assert.True(double.IsNaN(first.State.CurrentOffset));
        first.State.SnapToAsync(DrawerValue.Open).GetAwaiter().GetResult(); Assert.True(first.State.IsOpen); Assert.True(second.State.IsClosed);
    }
    [AvaloniaFact]
    public void ProgrammaticReversal_CancelsPreviousAndPreservesSettledStateUntilCompletion()
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create("modal", false); var window = Show(drawer);
        try
        {
            var opening = drawer.State.OpenAsync(); Advance(clock, window, 5);
            Assert.True(drawer.State.IsClosed); Assert.Equal(DrawerValue.Open, drawer.State.TargetValue); Assert.True(drawer.State.IsAnimationRunning);
            var closing = drawer.State.CloseAsync(); Advance(clock, window, 70);
            Assert.True(opening.IsCompletedSuccessfully); Assert.True(closing.IsCompletedSuccessfully);
            Assert.True(drawer.State.IsClosed); Assert.Equal(-360, drawer.State.CurrentOffset); Assert.False(drawer.State.IsAnimationRunning);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }
    [AvaloniaFact]
    public void CustomTweenHonorsDelayReversalAndExternalCancellation()
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create("modal", false);
        var window = Show(drawer);
        try
        {
            var state = drawer.State;
            var spec = new TweenSpec<float>(TimeSpan.FromMilliseconds(320), TimeSpan.FromMilliseconds(48), new LinearEasing());
            var open = state.AnimateToAsync(DrawerValue.Open, spec);
            Advance(clock, window, 3);
            Assert.Equal(-360, state.CurrentOffset);
            Advance(clock, window, 10);
            Assert.InRange(state.CurrentOffset, -245, -140);
            using var stop = new CancellationTokenSource();
            var close = state.AnimateToAsync(DrawerValue.Closed, spec, stop.Token);
            Advance(clock, window, 8);
            Assert.True(open.IsCanceled);
            var interrupted = state.CurrentOffset;
            stop.Cancel();
            Advance(clock, window, 32);
            Assert.True(close.IsCanceled);
            Assert.Equal(interrupted, state.CurrentOffset);
            Assert.False(state.IsAnimationRunning);
            var finish = state.AnimateToAsync(DrawerValue.Open, spec);
            Advance(clock, window, 48);
            Assert.True(finish.IsCompletedSuccessfully);
            Assert.True(state.IsOpen);
            Assert.Equal(0, state.CurrentOffset);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CustomTweenAppliesLatestSheetWidthAfterNextMotionFrame()
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create("modal", false);
        var window = Show(drawer);
        try
        {
            var state = drawer.State;
            var opening = state.AnimateToAsync(DrawerValue.Open,
                new TweenSpec<float>(TimeSpan.FromMilliseconds(320), easing: new LinearEasing()));
            Advance(clock, window, 6);
            var before = state.CurrentOffset;
            var sheet = (DrawerSheet)drawer.DrawerContent!;
            sheet.Width = 300;
            window.UpdateLayout();
            sheet.Width = 260;
            window.UpdateLayout();
            Assert.Equal(-360, state.ClosedPx);
            Advance(clock, window, 1);
            Assert.Equal(-260, state.ClosedPx);
            Assert.True(state.CurrentOffset > before);
            Advance(clock, window, 50);
            Assert.True(opening.IsCompletedSuccessfully);
            Assert.True(state.IsOpen);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void AnchorChanges_RestartActiveMutationWithClosestNewAnchor()
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create("modal", false); var window = Show(drawer);
        try
        {
            var operation = drawer.State.OpenAsync(); Advance(clock, window, 9);
            ((DrawerSheet)drawer.DrawerContent!).Width = 260; window.UpdateLayout(); Advance(clock, window, 70);
            Assert.True(operation.IsCompletedSuccessfully); Assert.Equal(0, drawer.State.CurrentOffset); Assert.True(drawer.State.IsOpen);
        }
        finally { window.Close(); }
    }
    [AvaloniaFact]
    public void Unload_CancelsStateAndSheetSubscriptionsThenCanReattach()
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create("modal", false); var window = Show(drawer);
        var opening = drawer.State.OpenAsync(); Advance(clock, window, 4);
        window.Content = null; Dispatcher.UIThread.RunJobs();
        Assert.True(opening.IsCompletedSuccessfully); Assert.False(drawer.State.IsAnimationRunning);
        Assert.Throws<InvalidOperationException>(() => { _ = drawer.State.OpenAsync(); });
        window.Content = drawer; window.UpdateLayout(); var closing = drawer.State.CloseAsync(); Advance(clock, window, 70);
        Assert.True(closing.IsCompletedSuccessfully); Assert.Equal(-360, drawer.State.CurrentOffset); window.Close();
    }
    [AvaloniaFact]
    public void Veto_PreservesUpstreamProgrammaticOffsetAndSettledValueDistinction()
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create("modal", false); drawer.State = new(DrawerValue.Closed, _ => false);
        var window = Show(drawer);
        try
        {
            var opening = drawer.State.OpenAsync(); Advance(clock, window, 70);
            Assert.True(opening.IsCompletedSuccessfully); Assert.True(drawer.State.IsClosed);
            Assert.Equal(0, drawer.State.CurrentOffset); Assert.Equal(DrawerValue.Open, drawer.State.TargetValue);
        }
        finally { window.Close(); }
    }
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void BackHandling_IsOptInThroughSheetState(bool stateful, bool handled)
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create("modal", true);
        var sheet = (ModalDrawerSheet)drawer.DrawerContent!; sheet.State = stateful ? drawer.State : null;
        var window = Show(drawer);
        try
        {
            var back = new RoutedEventArgs(TopLevel.BackRequestedEvent); window.RaiseEvent(back);
            Assert.Equal(handled, back.Handled); Advance(clock, window, 70); Assert.Equal(!stateful, drawer.State.IsOpen);
        }
        finally { window.Close(); }
    }
    [AvaloniaFact]
    public void BackgroundDrawerYieldsToAPresentedDialogAndThenTakesTheNextBack()
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create("modal", true);
        ((ModalDrawerSheet)drawer.DrawerContent!).State = drawer.State;
        var dialog = new Dialog { Content = new Button { Content = "Close" }, AnimateTransition = false };
        var window = Show(new Grid { Children = { drawer, dialog } });
        var requests = 0;
        dialog.DismissRequested += (_, _) => { requests++; dialog.IsOpen = false; };
        try
        {
            dialog.IsOpen = true;
            Advance(clock, window, 1);
            window.RaiseEvent(new RoutedEventArgs(TopLevel.BackRequestedEvent));
            Advance(clock, window, 70);
            Assert.Equal(1, requests);
            Assert.True(drawer.State.IsOpen);
            window.RaiseEvent(new RoutedEventArgs(TopLevel.BackRequestedEvent));
            Advance(clock, window, 70);
            Assert.True(drawer.State.IsClosed);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ClosedDrawer_IsExcludedFromTabNavigation_AndOpenMovesFocusToDestination()
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create("modal", false); var window = Show(drawer);
        try
        {
            var presenter = drawer.GetVisualDescendants().OfType<ContentPresenter>().Single(p => p.Name == "PART_Drawer");
            Assert.Equal(KeyboardNavigationMode.None, KeyboardNavigation.GetTabNavigation(presenter));
            _ = drawer.State.OpenAsync(); Advance(clock, window, 70);
            Assert.Equal(KeyboardNavigationMode.Continue, KeyboardNavigation.GetTabNavigation(presenter));
            Assert.True(drawer.GetVisualDescendants().OfType<NavigationDrawerItem>().Single().IsFocused);
        }
        finally { window.Close(); }
    }
    [AvaloniaTheory]
    [InlineData("modal", false)]
    [InlineData("dismissible", true)]
    public void AnimatedOpen_FocusCommitsOnTheSettlingFrame(string kind, bool resize)
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create(kind, false);
        var window = Show(drawer);
        try
        {
            var item = drawer.GetVisualDescendants().OfType<NavigationDrawerItem>().Single();
            var spec = new TweenSpec<float>(TimeSpan.FromMilliseconds(320), TimeSpan.FromMilliseconds(48), new LinearEasing());
            _ = drawer.State.AnimateToAsync(DrawerValue.Open, spec);
            Advance(clock, window, 8);
            if (resize)
            {
                ((DrawerSheet)drawer.DrawerContent!).Width = 260;
                window.UpdateLayout();
            }

            // The first sample is the origin; resizing at frame 8 restarts at frame 10.
            Advance(clock, window, resize ? 24 : 15);
            Assert.True(drawer.State.IsClosed);
            Assert.False(item.IsFocused);
            Advance(clock, window, 1);
            Assert.True(drawer.State.IsOpen);
            Assert.True(item.IsFocused);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void PendingDrawerFocus_IsCancelledByCloseReplacementOrDetach()
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create("modal", false);
        var window = Show(drawer);
        try
        {
            var item = drawer.GetVisualDescendants().OfType<NavigationDrawerItem>().Single();
            var gotFocus = 0;
            item.GotFocus += (_, _) => gotFocus++;
            drawer.State.SnapToAsync(DrawerValue.Open).GetAwaiter().GetResult();
            drawer.State.SnapToAsync(DrawerValue.Closed).GetAwaiter().GetResult();
            Advance(clock, window, 1);
            Assert.Equal(0, gotFocus);

            drawer.State.SnapToAsync(DrawerValue.Open).GetAwaiter().GetResult();
            drawer.State = new DrawerState(DrawerValue.Closed);
            ((ModalDrawerSheet)drawer.DrawerContent!).State = drawer.State;
            Advance(clock, window, 1);
            Assert.Equal(0, gotFocus);

            drawer.State.SnapToAsync(DrawerValue.Open).GetAwaiter().GetResult();
            window.Content = null;
            Advance(clock, window, 1);
            Assert.Equal(0, gotFocus);
            window.Content = drawer;
            window.UpdateLayout();
            Advance(clock, window, 1);
            Assert.Equal(1, gotFocus);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("modal")]
    [InlineData("dismissible")]
    public void InitiallyOpenDrawerAcceptsKeyboardInputBeforeTheFirstFrame(string kind)
    {
        using var clock = new MotionTestClockScope();
        var drawer = Create(kind, true);
        var destinations = (StackPanel)((DrawerSheet)drawer.DrawerContent!).Content!;
        destinations.Children[0].IsEnabled = false;
        var first = new NavigationDrawerItem { Content = "Inbox" };
        var next = new NavigationDrawerItem { Content = "Archive" };
        destinations.Children.Add(first);
        destinations.Children.Add(next);
        var clicks = 0;
        first.Click += (_, _) => clicks++;

        var window = Show(drawer);
        try
        {
            Assert.True(first.IsFocused);
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Assert.Equal(1, clicks);

            // Initial focus must not be requested again after the user moves on.
            Assert.True(next.Focus(NavigationMethod.Tab));
            Advance(clock, window, 1);
            Assert.True(next.IsFocused);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SnapOpen_FocusRunsAfterCompositionFrame()
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create("modal", false); var window = Show(drawer);
        try
        {
            var item = drawer.GetVisualDescendants().OfType<NavigationDrawerItem>().Single();
            drawer.State.SnapToAsync(DrawerValue.Open).GetAwaiter().GetResult(); window.UpdateLayout(); Dispatcher.UIThread.RunJobs();
            Assert.False(item.IsFocused); Advance(clock, window, 1); Assert.True(item.IsFocused);
        }
        finally { window.Close(); }
    }
    [AvaloniaFact]
    public void Item_UsesSeparateSlotsAndExternalSelectionForClickAndAutomation()
    {
        using var clock = new MotionTestClockScope();
        var drawer = Create("permanent", true); var item = ((StackPanel)((DrawerSheet)drawer.DrawerContent!).Content!).Children.OfType<NavigationDrawerItem>().Single();
        var clicks = 0; item.Click += (_, _) => clicks++;
        var window = Show(drawer);
        try
        {
            var p = item.TranslatePoint(new Point(80, 28), window)!.Value;
            window.MouseDown(p, MouseButton.Left); window.MouseUp(p, MouseButton.Left); Assert.Equal(1, clicks); Assert.False(item.IsSelected);
            var peer = ControlAutomationPeer.CreatePeerForElement(item)!; Assert.Equal(AutomationControlType.TabItem, peer.GetAutomationControlType());
            var selection = Assert.IsAssignableFrom<ISelectionItemProvider>(peer); selection.Select(); Assert.Equal(2, clicks); Assert.False(item.IsSelected);
            item.IsSelected = true; Assert.Single(selection.SelectionContainer!.GetSelection());
            item.Focus(NavigationMethod.Tab); window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null); Assert.Equal(2, clicks);
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null); Assert.Equal(3, clicks);
        }
        finally { window.Close(); }
    }
    [AvaloniaFact]
    public void TokenOverrides_AreLiveAndBadgeDefaultsFollowTextColor()
    {
        using var clock = new MotionTestClockScope();
        var drawer = Create("permanent", true); var window = Show(drawer);
        try
        {
            var item = drawer.GetVisualDescendants().OfType<NavigationDrawerItem>().Single(); item.IsSelected = true;
            item.SelectedTextColor = Colors.Red; Assert.Equal(Colors.Red, item.SelectedBadgeColor);
            var surface = item.GetVisualDescendants().OfType<MaterialSurface>().Single();
            Assert.True(TokenResolver.TryResolve(window, MaterialTokens.Sys.Color.OnSecondaryContainer, window.ActualThemeVariant, out var ink));
            Assert.Equal((Color)ink!, ((ISolidColorBrush)surface.StateLayerBrush!).Color);
            item.IsSelected = false;
            Assert.Equal(((ISolidColorBrush)((DrawerSheet)drawer.DrawerContent!).Foreground!).Color, ((ISolidColorBrush)surface.StateLayerBrush!).Color);
            window.Resources[MaterialTokens.Comp.NavigationDrawer.ContainerWidth] = 300d; window.UpdateLayout();
            Assert.Equal(300, ((DrawerSheet)drawer.DrawerContent!).Bounds.Width);
        }
        finally { window.Close(); }
    }
    [AvaloniaFact]
    public void ItemHeldPress_KeepsItsCaptureUntilChildProcessesRelease()
    {
        using var clock = new MotionTestClockScope();
        var drawer = Create("modal", true); var window = Show(drawer);
        try
        {
            var item = drawer.GetVisualDescendants().OfType<NavigationDrawerItem>().Single();
            var clicks = 0; item.Click += (_, _) => clicks++;
            var p = item.TranslatePoint(new Point(80, 28), window)!.Value;
            window.MouseMove(p); window.MouseDown(p, MouseButton.Left); Advance(clock, window, 10);
            window.MouseUp(p, MouseButton.Left); Assert.Equal(1, clicks); Assert.False(item.IsSelected);
        }
        finally { window.Close(); }
    }
    [AvaloniaFact]
    public void BothTemplates_ConsumeDataAndKeepInheritedResourcesWhenContentChanges()
    {
        using var clock = new MotionTestClockScope();
        var drawer = new PermanentNavigationDrawer {
            Content = "First page", ContentTemplate = new FuncDataTemplate<string>((text, _) => new TextBlock { Text = text }),
            DrawerContent = "Inbox", DrawerContentTemplate = new FuncDataTemplate<string>((text, _) => new PermanentDrawerSheet {
                Content = new StackPanel { Children = { new NavigationDrawerItem { Content = text } } }
            })
        };
        var window = Show(drawer);
        try
        {
            Assert.Contains(drawer.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "First page");
            Assert.Equal("Inbox", drawer.GetVisualDescendants().OfType<NavigationDrawerItem>().Single().Content);
            window.Resources[MaterialTokens.Comp.NavigationDrawer.ContainerWidth] = 280d;
            drawer.Content = "Second page"; drawer.DrawerContent = "Sent"; window.UpdateLayout(); Dispatcher.UIThread.RunJobs();
            Assert.Contains(drawer.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Second page");
            Assert.Equal("Sent", drawer.GetVisualDescendants().OfType<NavigationDrawerItem>().Single().Content);
            Assert.Equal(280, drawer.GetVisualDescendants().OfType<PermanentDrawerSheet>().Single().Bounds.Width);
        }
        finally { window.Close(); }
    }
    [AvaloniaTheory]
    [InlineData("modal", false, true)]
    [InlineData("modal", true, true)]
    [InlineData("dismissible", false, false)]
    [InlineData("dismissible", true, false)]
    public void BackProgressUsesPhysicalEdgeAndCurrentLayerSize(string kind, bool rtl, bool left)
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create(kind, true);
        drawer.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var window = Show(drawer);
        var sheet = (DismissibleDrawerSheet)drawer.DrawerContent!;
        var surface = sheet.GetVisualDescendants().OfType<MaterialSurface>().First();
        double DistanceX() => (((ScaleTransform)surface.RenderTransform!).ScaleX - 1) * surface.Bounds.Width;
        double DistanceY() => (1 - ((ScaleTransform)surface.RenderTransform!).ScaleY) * surface.Bounds.Height;
        Assert.True(sheet.TryUpdateBackProgress(1, left));
        var expected = left != rtl ? 12d : -24d;
        Assert.Equal(expected, DistanceX(), 3);
        Assert.Equal(48, DistanceY(), 3);
        sheet.Width = 200; window.UpdateLayout();
        Assert.Equal(expected, DistanceX(), 3);
        var cancelled = sheet.CancelBackProgressAsync();
        Assert.Equal(0, DistanceX());
        Assert.Equal(DrawerValue.Closed, drawer.State.TargetValue);
        Advance(clock, window, 50);
        Assert.True(cancelled.IsCompletedSuccessfully);
        Assert.True(drawer.State.IsClosed);
        _ = drawer.State.SnapToAsync(DrawerValue.Open);
        Assert.True(sheet.TryUpdateBackProgress(.5f, left));
        var close = sheet.CompleteBackProgressAsync();
        Advance(clock, window, 50);
        Assert.True(close.IsCompletedSuccessfully);
        Assert.True(drawer.State.IsClosed);
        Assert.Equal(0, DistanceY());
        Assert.False(sheet.TryUpdateBackProgress(.5f, left));
        Assert.Throws<ArgumentOutOfRangeException>(() => sheet.TryUpdateBackProgress(float.NaN, left));
        window.Close();
    }

    [AvaloniaFact]
    public void ReplacingDrawerStateOrRemovingSheetReleasesBackProgress()
    {
        using var clock = new MotionTestClockScope();
        var drawer = (ModalNavigationDrawer)Create("modal", true);
        var window = Show(drawer);
        var sheet = (ModalDrawerSheet)drawer.DrawerContent!;
        var surface = sheet.GetVisualDescendants().OfType<MaterialSurface>().First();
        sheet.TryUpdateBackProgress(.7f, true);
        sheet.State = drawer.State = new DrawerState(DrawerValue.Open);
        Assert.Equal(1, ((ScaleTransform)surface.RenderTransform!).ScaleX);
        Assert.True(sheet.TryUpdateBackProgress(1, false));
        window.Content = null;
        Assert.False(sheet.TryUpdateBackProgress(.5f, false));
        Assert.Equal(1, ((ScaleTransform)surface.RenderTransform!).ScaleY);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData("modal", false)]
    [InlineData("modal", true)]
    [InlineData("dismissible", false)]
    [InlineData("dismissible", true)]
    public void ReplacingStateDuringDrag_EndsOldInputBeforeAttachingNewState(string kind, bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create(kind, true);
        drawer.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var window = Show(drawer);
        try
        {
            var origin = new Point(rtl ? 240 : 280, 240);
            var movement = new Vector(rtl ? 40 : -40, 0);
            window.MouseMove(origin); window.MouseDown(origin, MouseButton.Left);
            window.MouseMove(origin + movement, RawInputModifiers.LeftMouseButton);
            var previous = drawer.State;
            Assert.InRange(previous.CurrentOffset, -41, -39);
            var previousOffset = previous.CurrentOffset;
            var replacement = new DrawerState(DrawerValue.Open);
            drawer.State = replacement;
            ((DismissibleDrawerSheet)drawer.DrawerContent!).State = replacement;
            // Move/up can arrive before the replacement has had its first layout.
            window.MouseMove(origin + movement * 2, RawInputModifiers.LeftMouseButton);
            window.MouseUp(origin + movement * 2, MouseButton.Left);
            window.UpdateLayout();
            Advance(clock, window, 30);
            Assert.Equal(0, replacement.CurrentOffset);
            Assert.Equal(DrawerValue.Open, replacement.CurrentValue);
            Assert.False(replacement.IsAnimationRunning);
            Assert.Equal(previousOffset, previous.CurrentOffset);
            Assert.False(previous.IsAnimationRunning);

            // The next press belongs to the replacement and can drag normally.
            window.MouseDown(origin, MouseButton.Left);
            window.MouseMove(origin + movement, RawInputModifiers.LeftMouseButton);
            Assert.InRange(replacement.CurrentOffset, -41, -39);
            window.MouseUp(origin + movement, MouseButton.Left);
            Advance(clock, window, 30);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("modal")]
    [InlineData("dismissible")]
    public void DescendantConsumedMovement_DoesNotStartDrawerDrag(string kind)
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create(kind, false);
        var child = new ConsumingContent();
        drawer.Content = child;
        var window = Show(drawer);
        try
        {
            window.MouseMove(new Point(120, 240));
            window.MouseDown(new Point(120, 240), MouseButton.Left);
            window.MouseMove(new Point(200, 240), RawInputModifiers.LeftMouseButton);
            Assert.Equal(1, child.DragMoves);
            Assert.Equal(-360, drawer.State.CurrentOffset);
            window.MouseUp(new Point(200, 240), MouseButton.Left);
            Assert.False(drawer.State.IsAnimationRunning);
        }
        finally { window.Close(); }
    }
    private sealed class ConsumingContent : Border
    {
        public int DragMoves { get; private set; }
        public ConsumingContent() => Background = Brushes.Transparent;
        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) { DragMoves++; e.Handled = true; }
        }
    }

    [AvaloniaTheory]
    [InlineData("modal", false)]
    [InlineData("modal", true)]
    [InlineData("dismissible", false)]
    [InlineData("dismissible", true)]
    public void DescendantHandledMove_YieldsForTheRestOfThatPress(string kind, bool useTouch)
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create(kind, false);
        var child = new Border { Background = Brushes.Transparent };
        drawer.Content = child;
        var window = Show(drawer);
        try
        {
            var moves = 0;
            IPointer? pointer = null;
            child.PointerPressed += (_, e) => pointer = e.Pointer;
            child.PointerMoved += (_, e) =>
            {
                if (e.GetCurrentPoint(child).Properties.IsLeftButtonPressed)
                    e.Handled = ++moves == 1;
            };
            var start = new Point(140, 240);
            var small = start + new Vector(1, 0);
            var large = start + new Vector(45, 0);
            if (useTouch)
            {
                using (var touch = window.TouchBegin(start))
                {
                    window.TouchMove(touch, small);
                    window.TouchMove(touch, large);
                    Assert.Same(child, pointer!.Captured);
                    Assert.Equal(-360, drawer.State.CurrentOffset);
                    window.TouchEnd(touch, large);
                }
                using var next = window.TouchBegin(start);
                window.TouchMove(next, large);
                Assert.Same(drawer, pointer!.Captured);
                Assert.True(drawer.State.CurrentOffset > -360);
                window.TouchEnd(next, large);
            }
            else
            {
                window.MouseDown(start, MouseButton.Left);
                window.MouseMove(small, RawInputModifiers.LeftMouseButton);
                window.MouseMove(large, RawInputModifiers.LeftMouseButton);
                Assert.Same(child, pointer!.Captured);
                Assert.Equal(-360, drawer.State.CurrentOffset);
                window.MouseUp(large, MouseButton.Left);
                window.MouseDown(start, MouseButton.Left);
                window.MouseMove(large, RawInputModifiers.LeftMouseButton);
                Assert.Same(drawer, pointer.Captured);
                Assert.True(drawer.State.CurrentOffset > -360);
                window.MouseUp(large, MouseButton.Left);
            }
            Assert.Null(pointer!.Captured);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void OtherFingersDoNotCancelDrawerCandidateOrCapture()
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create("modal", false);
        var child = new Grid { Background = Brushes.Transparent };
        var other = new ConsumingContent { Width = 120, HorizontalAlignment = HorizontalAlignment.Right };
        var thumb = new Thumb { Width = 90, Height = 70, HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top, Template = new FuncControlTemplate<Thumb>((_, _) =>
                new Border { Background = Brushes.Transparent }) };
        child.Children.Add(other);
        child.Children.Add(thumb);
        drawer.Content = child;
        var window = Show(drawer);
        try
        {
            var thumbStarts = 0;
            thumb.DragStarted += (_, _) => thumbStarts++;
            var start = new Point(110, 240);
            using var drawerTouch = window.TouchBegin(start);
            using var contentTouch = window.TouchBegin(new Point(460, 200));
            window.TouchMove(contentTouch, new Point(470, 200));
            using var thumbTouch = window.TouchBegin(new Point(460, 35));
            Assert.Equal(1, other.DragMoves);
            Assert.Equal(1, thumbStarts);

            window.TouchMove(drawerTouch, start + new Vector(55, 0));
            var dragged = drawer.State.CurrentOffset;
            Assert.True(dragged > -360);

            window.TouchEnd(thumbTouch, new Point(460, 35));
            using var nextThumbTouch = window.TouchBegin(new Point(460, 35));
            Assert.Equal(2, thumbStarts);
            window.TouchMove(drawerTouch, start + new Vector(90, 0));
            Assert.True(drawer.State.CurrentOffset > dragged);

            window.TouchEnd(nextThumbTouch, new Point(460, 35));
            window.TouchEnd(contentTouch, new Point(470, 200));
            window.TouchEnd(drawerTouch, start + new Vector(90, 0));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("modal")]
    [InlineData("dismissible")]
    public void MovingDrawer_LeavesContentButtonClickableAndCanBeGrabbedOnSheet(string kind)
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create(kind, false);
        var button = new Button { Content = "Select", Width = 90, Height = 40 };
        drawer.Content = new Canvas { Children = { button } };
        Canvas.SetLeft(button, 240);
        Canvas.SetTop(button, 180);
        var sheet = (DrawerSheet)drawer.DrawerContent!;
        var window = Show(drawer);
        try
        {
            var clicks = 0;
            button.Click += (_, _) => clicks++;
            var spec = new TweenSpec<float>(TimeSpan.FromMilliseconds(320), easing: new LinearEasing());
            _ = drawer.State.AnimateToAsync(DrawerValue.Open, spec);
            Advance(clock, window, 6);
            Assert.True(drawer.State.IsAnimationRunning);
            var onButton = button.TranslatePoint(new Point(45, 20), window)!.Value;
            window.MouseDown(onButton, MouseButton.Left);
            window.MouseUp(onButton, MouseButton.Left);
            Assert.Equal(1, clicks);
            Assert.True(drawer.State.IsAnimationRunning);

            var onSheet = sheet.TranslatePoint(new Point(sheet.Bounds.Width - 35, 180), window)!.Value;
            window.MouseDown(onSheet, MouseButton.Left);
            Assert.False(drawer.State.IsAnimationRunning);
            var grabbed = drawer.State.CurrentOffset;
            Advance(clock, window, 4);
            Assert.Equal(grabbed, drawer.State.CurrentOffset);
            window.MouseMove(onSheet + new Vector(22, 0), RawInputModifiers.LeftMouseButton);
            Assert.Equal(grabbed + 22, drawer.State.CurrentOffset, 3);
            window.MouseUp(onSheet + new Vector(22, 0), MouseButton.Left);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void PressCycleEndsWhenCaptureLeavesDrawerOrDrawerDetaches(bool dragStarted, bool detach)
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create("modal", false);
        var child = new Border { Background = Brushes.Transparent };
        var outside = new Border { Background = Brushes.Transparent, Width = 100,
            HorizontalAlignment = HorizontalAlignment.Right };
        drawer.Content = child;
        var root = new Grid { Children = { drawer, outside } };
        var window = Show(root);
        try
        {
            IPointer? pointer = null;
            child.PointerPressed += (_, e) => pointer = e.Pointer;
            var start = new Point(120, 220);
            var moved = start + new Vector(65, 0);
            window.MouseDown(start, MouseButton.Left);
            if (dragStarted) window.MouseMove(moved, RawInputModifiers.LeftMouseButton);
            Assert.Same(dragStarted ? (Control)drawer : child, pointer!.Captured);
            if (detach)
            {
                root.Children.Remove(drawer);
                window.UpdateLayout();
                Assert.NotSame(drawer, pointer.Captured);
            }
            else
            {
                pointer.Capture(outside);
                Assert.Same(outside, pointer.Captured);
            }
            var offset = drawer.State.CurrentOffset;
            window.MouseMove(new Point(460, 220), RawInputModifiers.LeftMouseButton);
            window.MouseUp(new Point(460, 220), MouseButton.Left);
            Assert.Equal(offset, drawer.State.CurrentOffset);
            if (detach)
            {
                root.Children.Insert(0, drawer);
                window.UpdateLayout();
            }
            Advance(clock, window, 40);
            drawer.State.SnapToAsync(DrawerValue.Closed).GetAwaiter().GetResult();
            window.UpdateLayout();

            window.MouseDown(start, MouseButton.Left);
            window.MouseMove(moved, RawInputModifiers.LeftMouseButton);
            Assert.Same(drawer, pointer.Captured);
            Assert.True(drawer.State.CurrentOffset > -360);
            window.MouseUp(moved, MouseButton.Left);
            Assert.Null(pointer.Captured);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void DragAcrossPressedButton_LeavesItsClickAndTheNextBackgroundDragIntact()
    {
        using var clock = new MotionTestClockScope();
        var drawer = (ModalNavigationDrawer)Create("modal", false);
        var button = new Button { Content = "Select", Width = 130, Height = 40,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        drawer.Content = new Grid { Background = Brushes.Transparent, Children = { button } };
        var window = Show(drawer);
        try
        {
            var clicks = 0;
            button.Click += (_, _) => clicks++;
            var start = button.TranslatePoint(new Point(35, 20), window)!.Value;
            var end = start + new Vector(48, 0);
            window.MouseDown(start, MouseButton.Left);
            window.MouseMove(end, RawInputModifiers.LeftMouseButton);
            Assert.Equal(-360, drawer.State.CurrentOffset);
            window.MouseUp(end, MouseButton.Left);
            Assert.Equal(1, clicks);
            Assert.False(drawer.State.IsAnimationRunning);

            var blank = new Point(130, 230);
            window.MouseDown(blank, MouseButton.Left);
            window.MouseMove(blank + new Vector(52, 0), RawInputModifiers.LeftMouseButton);
            Assert.True(drawer.State.CurrentOffset > -360);
            window.MouseUp(blank + new Vector(52, 0), MouseButton.Left);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void PressingTheModalScrim_CanStillStartADrawerDrag()
    {
        using var clock = new MotionTestClockScope();
        var drawer = (ModalNavigationDrawer)Create("modal", true);
        var window = Show(drawer);
        try
        {
            var scrim = drawer.GetVisualDescendants().OfType<DrawerScrim>().Single();
            var start = new Point(460, 220);
            var end = start - new Vector(70, 0);
            PointerPressedEventArgs? press = null;
            drawer.AddHandler(InputElement.PointerPressedEvent, (_, e) => press = e, RoutingStrategies.Bubble, handledEventsToo: true);
            window.MouseDown(start, MouseButton.Left);
            Assert.NotNull(press);
            Assert.True(press.Handled);
            Assert.Same(scrim, press.Pointer.Captured);
            window.MouseMove(end, RawInputModifiers.LeftMouseButton);
            Assert.Same(drawer, press.Pointer.Captured);
            Assert.True(drawer.State.CurrentOffset < 0);
            window.MouseUp(end, MouseButton.Left);
            Assert.Null(press.Pointer.Captured);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("modal", "direction")]
    [InlineData("dismissible", "direction")]
    [InlineData("modal", "gestures")]
    [InlineData("dismissible", "gestures")]
    public void InterruptedDrag_EndsOldInputCycleBeforeFurtherMovement(string kind, string interruption)
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create(kind, true);
        var window = Show(drawer);
        try
        {
            window.MouseMove(new Point(280, 240));
            window.MouseDown(new Point(280, 240), MouseButton.Left);
            window.MouseMove(new Point(240, 240), RawInputModifiers.LeftMouseButton);
            Assert.InRange(drawer.State.CurrentOffset, -41, -39);
            var oldState = drawer.State;
            if (interruption == "direction") drawer.FlowDirection = FlowDirection.RightToLeft;
            else drawer.GesturesEnabled = false;
            Advance(clock, window, 1);
            var offset = drawer.State.CurrentOffset;
            window.MouseMove(new Point(200, 240), RawInputModifiers.LeftMouseButton);
            Assert.Equal(offset, drawer.State.CurrentOffset);
            window.MouseUp(new Point(200, 240), MouseButton.Left);
            Advance(clock, window, 30);
            Assert.Equal(0, drawer.State.CurrentOffset);
            Assert.False(drawer.State.IsAnimationRunning);
            Assert.False(oldState.IsAnimationRunning);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(60, 0, DrawerValue.Open)]
    [InlineData(240, 0, DrawerValue.Closed)]
    [InlineData(60, -500, DrawerValue.Closed)]
    [InlineData(240, 500, DrawerValue.Open)]
    public void DragSettlement_UsesPositionAndVelocityBranches(double distance, float velocity, DrawerValue target)
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create("dismissible", true); var window = Show(drawer);
        try
        {
            drawer.State.BeginDrag(); drawer.State.DragBy(-(float)distance);
            Assert.Equal(DrawerValue.Open, drawer.State.CurrentValue); Assert.False(drawer.State.IsAnimationRunning);
            var settled = drawer.State.EndDrag(velocity); Assert.Equal(target, drawer.State.TargetValue); Advance(clock, window, 70);
            Assert.True(settled.IsCompletedSuccessfully); Assert.Equal(target, drawer.State.CurrentValue); Assert.Equal(target == DrawerValue.Open ? 0 : -360, drawer.State.CurrentOffset);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SnapDuringActiveSwipe_ReleasesThePointerWithoutStartingASecondSettle(bool dismissRow)
    {
        using var clock = new MotionTestClockScope();
        var drawer = (DismissibleNavigationDrawer)Create("dismissible", false);
        var row = new SwipeToDismissBox { Content = new Border { Background = Brushes.Transparent } };
        drawer.Content = dismissRow ? row : new Border { Background = Brushes.Transparent };
        var window = Show(drawer);
        try
        {
            IPointer? pointer = null;
            drawer.AddHandler(InputElement.PointerPressedEvent, (_, e) => pointer = e.Pointer, handledEventsToo: true);
            var start = new Point(70, 140);
            window.MouseDown(start, MouseButton.Left);
            window.MouseMove(start + new Vector(70, 0), RawInputModifiers.LeftMouseButton);
            Assert.Same(dismissRow ? (Control)row : drawer, pointer!.Captured);
            if (dismissRow) row.State.SnapToAsync(SwipeToDismissBoxValue.Settled).GetAwaiter().GetResult();
            else drawer.State.SnapToAsync(DrawerValue.Closed).GetAwaiter().GetResult();
            Assert.Null(pointer.Captured);
            window.MouseMove(start + new Vector(300, 0), RawInputModifiers.LeftMouseButton);
            window.MouseUp(start + new Vector(300, 0), MouseButton.Left);
            Advance(clock, window, 30);
            Assert.Equal(-360, drawer.State.CurrentOffset);
            Assert.False(drawer.State.IsAnimationRunning);
            if (dismissRow) Assert.Equal(0, row.State.CurrentOffset);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    private static NavigationDrawer Create(string kind, bool open)
    {
        var state = new DrawerState(open ? DrawerValue.Open : DrawerValue.Closed);
        NavigationDrawer drawer = kind switch { "modal" => new ModalNavigationDrawer { State = state }, "dismissible" => new DismissibleNavigationDrawer { State = state }, _ => new PermanentNavigationDrawer() };
        DrawerSheet sheet = kind switch { "modal" => new ModalDrawerSheet { State = state }, "dismissible" => new DismissibleDrawerSheet { State = state }, _ => new PermanentDrawerSheet() };
        sheet.Content = new StackPanel { Children = { new NavigationDrawerItem { Content = "Home", Icon = new Border { Width = 24, Height = 24 }, Badge = "8" } } };
        drawer.DrawerContent = sheet; drawer.Content = new Fill(); return drawer;
    }
    private sealed class Fill : Control { protected override Size MeasureOverride(Size size) => size; }
    private static MotionTestWindow Show(Control control) => DialogTests.Show(control);
    private static void Advance(MotionTestClockScope clock, Window window, int frames)
    {
        for (var i = 0; i < frames; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
    }
}
