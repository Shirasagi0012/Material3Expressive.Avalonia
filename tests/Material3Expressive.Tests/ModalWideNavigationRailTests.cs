using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Controls.Primitives;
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
using Xunit;
using Material3Expressive.TestSupport;

namespace Material3Expressive.Tests;

public class ModalWideNavigationRailTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void OpeningContent_PreservesMotionOnlyForRetainedRail(bool hide)
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(hide); var item = (WideNavigationRailItem)rail.Items[0]!;
        var window = Show(rail);
        try
        {
            for (var opening = 0; opening < 2; opening++)
            {
                // Changing selection while hidden must also initialize the next content instance,
                // rather than carry a selection animation from an invisible collapsed presenter.
                if (opening == 1) item.IsSelected = true;
                _ = rail.State.ExpandAsync();
                for (var frame = 0; !rail.IsModalVisible && frame < 12; frame++) Advance(clock, window, 1);
                Assert.True(rail.IsModalVisible);
                var layout = Part<WideNavigationRailItemLayout>(item, "PART_Layout");
                if (hide)
                {
                    Assert.Equal(1f, layout.IconPositionProgress);
                    Assert.Equal(opening == 1 ? 1f : 0f, layout.SelectionProgress);
                    if (opening == 1) Assert.Equal(-220f, rail.ModalOffset);
                }
                else Assert.InRange(layout.IconPositionProgress, 0f, .99f);

                Advance(clock, window);
                Assert.Equal(1f, layout.IconPositionProgress);
                _ = rail.State.CollapseAsync(); Advance(clock, window);
                Assert.False(rail.IsModalVisible);
            }
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ModalContent_FollowsTheSampledPositionThroughReversal(bool hide)
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(hide);
        var opener = new Button { Content = "Page", HorizontalAlignment = HorizontalAlignment.Right };
        var window = Show(rail, opener);
        try
        {
            Advance(clock, window, 2);
            opener.Focus();
            _ = rail.State.ExpandAsync();
            // First frame commits the target. The next samples play time zero.
            Advance(clock, window, 2);
            Assert.False(rail.IsModalVisible);
            Assert.Equal(0f, rail.PositionProgress);
            Assert.True(opener.IsFocused);

            Advance(clock, window, 2);
            Assert.True(rail.IsModalVisible);
            Assert.InRange(rail.PositionProgress, float.Epsilon, .99f);
            var surface = Part<Control>(window, "PART_ModalSurface");

            _ = rail.State.CollapseAsync();
            Advance(clock, window, 4);
            Assert.True(rail.IsModalVisible);
            var closingPosition = rail.PositionProgress;
            Advance(clock, window, 1);
            Assert.True(rail.PositionProgress < closingPosition);
            _ = rail.State.ExpandAsync();
            Advance(clock, window);
            Assert.Same(surface, Part<Control>(window, "PART_ModalSurface"));
            Assert.True(rail.IsModalVisible);
            Assert.Equal(1f, rail.PositionProgress);

            _ = rail.State.CollapseAsync();
            Advance(clock, window);
            Assert.False(rail.IsModalVisible);
            Assert.True(opener.IsFocused);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ExternalState_OwnsDismissalAndReleasesSubscribersOnReplacement()
    {
        using var clock = new MotionTestClockScope();
        var state = new ControlledRailState();
        var rail = Rail(false);
        rail.State = state;
        var window = Show(rail);
        try
        {
            _ = state.ExpandAsync();
            Advance(clock, window);
            Assert.True(rail.IsModalVisible);
            Assert.Equal(WideNavigationRailValue.Collapsed, state.CurrentValue);
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "Escape");
            window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "Escape");
            Advance(clock, window);
            Assert.Equal(1, state.CloseRequests);
            Assert.True(rail.IsModalVisible);

            rail.State = new WideNavigationRailState();
            Assert.Equal(0, state.Subscribers);
            Advance(clock, window);
            Assert.False(rail.IsModalVisible);
            rail.State = state;
            Advance(clock, window);
            Assert.True(rail.IsModalVisible);
        }
        finally { window.Close(); }
        Assert.Equal(0, state.Subscribers);
    }

    private sealed class ControlledRailState : IWideNavigationRailState
    {
        public WideNavigationRailValue TargetValue { get; private set; }
        public WideNavigationRailValue CurrentValue => WideNavigationRailValue.Collapsed;
        public bool IsAnimating => false;
        public int CloseRequests { get; private set; }
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        public int Subscribers => PropertyChanged?.GetInvocationList().Length ?? 0;
        public Task ExpandAsync(CancellationToken cancellationToken = default) =>
            SnapToAsync(WideNavigationRailValue.Expanded, cancellationToken);
        public Task CollapseAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CloseRequests++;
            return Task.CompletedTask;
        }
        public Task ToggleAsync(CancellationToken cancellationToken = default) =>
            TargetValue == WideNavigationRailValue.Collapsed ? ExpandAsync(cancellationToken) : CollapseAsync(cancellationToken);
        public Task SnapToAsync(WideNavigationRailValue value, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            TargetValue = value;
            PropertyChanged?.Invoke(this, new(null));
            return Task.CompletedTask;
        }
    }

    [AvaloniaFact]
    public void HiddenContent_NewStateDoesNotReuseCollapsedAnchors()
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(true); var window = Show(rail);
        try
        {
            _ = rail.State.ExpandAsync(); Advance(clock, window);
            _ = rail.State.CollapseAsync(); Advance(clock, window);
            Assert.False(rail.IsModalVisible);
            Assert.Equal(-220f, rail.ModalOffset);
            rail.State = new WideNavigationRailState(WideNavigationRailValue.Expanded);
            for (var frame = 0; !rail.IsModalVisible && frame < 12; frame++) Advance(clock, window, 1);
            Assert.True(rail.IsModalVisible);
            Assert.Equal(0f, rail.ModalOffset);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, false, 96, false)]
    [InlineData(true, false, 0, false)]
    [InlineData(false, true, 96, true)]
    [InlineData(true, true, 0, true)]
    public void InitialState_UsesInlineReservationAndFullWindowOverlay(bool hide, bool expanded, double width, bool modal)
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(hide, expanded); var item = (WideNavigationRailItem)rail.Items[0]!;
        var window = Show(rail);
        try
        {
            Assert.Equal(width, rail.DesiredSize.Width);
            Assert.Equal(modal, rail.IsModalVisible);
            Assert.Equal(expanded, item.RailExpanded);
            if (modal)
            {
                Assert.Equal(new Size(520, 240), Part<Panel>(window, "PART_Overlay").Bounds.Size);
                Assert.Equal(new Size(220, 240), Part<Control>(window, "PART_ModalSurface").Bounds.Size);
                Assert.Equal(44, item.TranslatePoint(default, window)!.Value.Y);
            }
            else if (!hide) Assert.Equal(44, item.TranslatePoint(default, rail)!.Value.Y);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExpansionTransfer_PreservesItemsAndSelection_ThenRestoresFocus(bool hide)
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(hide); var item = (WideNavigationRailItem)rail.Items[0]!; item.IsSelected = true;
        var button = new Button { Content = "Page", HorizontalAlignment = HorizontalAlignment.Right };
        var window = Show(rail, button);
        try
        {
            button.Focus();
            _ = rail.State.ExpandAsync(); Advance(clock, window);
            Assert.True(rail.IsModalVisible); Assert.Equal(220, Part<Control>(window, "PART_ModalSurface").Bounds.Width);
            Assert.Same(item, rail.NavigationItems.Single()); Assert.True(item.IsSelected); Assert.Equal(56, item.Bounds.Height);
            var selection = Assert.IsAssignableFrom<ISelectionProvider>(ControlAutomationPeer.CreatePeerForElement(rail));
            Assert.Single(selection.GetSelection());
            button.Focus(); Assert.False(button.IsFocused);
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, "\t"); Assert.True(item.IsFocused);
            _ = rail.State.CollapseAsync(); Advance(clock, window);
            Assert.False(rail.IsModalVisible); Assert.True(button.IsFocused);
            Assert.Same(item, rail.NavigationItems.Single()); Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }
    [AvaloniaFact]
    public void ExpandedHeader_UsesSeparateControlAndPadding_WithoutReparentingInlineHeader()
    {
        using var clock = new MotionTestClockScope();
        var collapsed = new Border { Width = 48, Height = 40 }; var expanded = new Border { Width = 64, Height = 40 };
        var rail = Rail(false, true); rail.Header = collapsed; rail.ExpandedHeader = expanded; rail.ExpandedHeaderTopPadding = 8;
        var window = Show(rail);
        try
        {
            Assert.True(collapsed.IsAttachedToVisualTree()); Assert.True(expanded.IsAttachedToVisualTree());
            Assert.Equal(52, expanded.TranslatePoint(default, window)!.Value.Y);
            Assert.Equal(132, rail.NavigationItems.Single().TranslatePoint(default, window)!.Value.Y);
            Assert.NotSame(collapsed.Parent, expanded.Parent);
        }
        finally { window.Close(); }
    }
    [AvaloniaFact]
    public void HeaderTemplate_InstantiatesBothSlotsAndRetainsOwnerDataContext()
    {
        using var clock = new MotionTestClockScope();
        var created = 0;
        var rail = Rail(false, true); var data = new object(); rail.DataContext = data; rail.Header = "Menu";
        rail.HeaderTemplate = new FuncDataTemplate<string>((_, _) => { created++; return new Border { Width = 48, Height = 40 }; });
        var window = Show(rail);
        try
        {
            Assert.Equal(2, created);
            Assert.Same(data, Part<Panel>(window, "PART_Overlay").DataContext);
            Assert.Equal(Color.Parse("#FFF2ECF5"), ((ISolidColorBrush)rail.ModalBackground!).Color);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }
    [AvaloniaTheory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void RailBackPreviewUsesThePhysicalEdgeAndRestoresEachLayer(bool hide, bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(hide, true);
        rail.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var window = Show(rail);
        try
        {
            var outer = Part<Control>(window, "PART_ModalSurface");
            var inner = Part<Control>(window, "PART_BackContent");
            var original = new TranslateTransform(0, 0);
            inner.RenderTransform = original;
            Assert.True(OverlayBackGesture.TryBegin(window, out var gesture));
            Assert.True(gesture.Update(1f, !rtl, 50));
            window.UpdateLayout();
            var scale = Assert.IsType<ScaleTransform>(outer.RenderTransform);
            Assert.Equal(1 + 24d / 220, scale.ScaleX, 6);
            Assert.Equal(.8, scale.ScaleY, 6);
            Assert.Equal(.8 / (1 + 24d / 220), Assert.IsType<ScaleTransform>(inner.RenderTransform).ScaleX, 6);
            Assert.True(gesture.Update(1f, rtl, 180));
            window.UpdateLayout();
            Assert.Same(scale, outer.RenderTransform);
            Assert.Equal(1 - 24d / 220, scale.ScaleX, 6);
            Assert.Equal(1f, rail.ScrimAlpha);
            Assert.Equal(0f, rail.ModalOffset);
            window.Height = 320;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(320, window.ClientSize.Height);
            Assert.Equal(320, outer.Bounds.Height);
            Assert.Equal(1 - 48d / 320, Assert.IsType<ScaleTransform>(outer.RenderTransform).ScaleY, 6);

            gesture.Cancel();
            Advance(clock, window, 3);
            Assert.InRange(Assert.IsType<ScaleTransform>(outer.RenderTransform).ScaleY, .851, .999);
            Assert.True(OverlayBackGesture.TryBegin(window, out var interrupt));
            Assert.True(interrupt.Update(.5f, !rtl, 70));
            Advance(clock, window, 4);
            Assert.True(Assert.IsType<ScaleTransform>(outer.RenderTransform).ScaleX > 1);
            interrupt.Dispose();
            Advance(clock, window);
            Assert.Null(outer.RenderTransform);
            Assert.Same(original, inner.RenderTransform);
            Assert.True(rail.IsModalVisible);
            Assert.Equal(WideNavigationRailValue.Expanded, rail.State.TargetValue);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void RailBackPreviewFinishesOnceAndReleasesOnReopenOrReverse(bool native)
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(true, true);
        var window = Show(rail);
        try
        {
            var outer = Part<Control>(window, "PART_ModalSurface");
            Assert.True(OverlayBackGesture.TryBegin(window, out var gesture));
            Assert.True(gesture.Update(.6f, true, 90));
            window.UpdateLayout();
            var scale = Assert.IsType<ScaleTransform>(outer.RenderTransform).ScaleX;
            if (native) window.RaiseEvent(new RoutedEventArgs(TopLevel.BackRequestedEvent));
            else Assert.True(gesture.Commit());
            Assert.False(gesture.Commit());
            Assert.Equal(WideNavigationRailValue.Collapsed, rail.State.TargetValue);
            Advance(clock, window, 4);
            Assert.Equal(scale, Assert.IsType<ScaleTransform>(outer.RenderTransform).ScaleX);
            Assert.False(OverlayBackGesture.TryBegin(window, out _));
            if (!native) Advance(clock, window);
            _ = rail.State.ExpandAsync();
            Advance(clock, window);
            Assert.True(rail.IsModalVisible);
            Assert.Null(Part<Control>(window, "PART_ModalSurface").RenderTransform);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void RailBackPreviewHonorsVetoEnabledStateReplacementAndDetach()
    {
        using var clock = new MotionTestClockScope();
        var state = new ControlledRailState();
        _ = state.ExpandAsync();
        var rail = Rail();
        rail.State = state;
        var window = Show(rail);
        try
        {
            var outer = Part<Control>(window, "PART_ModalSurface");
            OverlayBackGesture Start()
            {
                Assert.True(OverlayBackGesture.TryBegin(window, out var gesture));
                Assert.True(gesture.Update(.7f));
                window.UpdateLayout();
                Assert.NotNull(outer.RenderTransform);
                return gesture;
            }
            Assert.True(Start().Commit());
            Assert.Equal(1, state.CloseRequests);
            Advance(clock, window);
            Assert.Null(outer.RenderTransform);
            var disabled = Start();
            rail.ShouldDismissOnBackPress = false;
            Assert.False(disabled.Commit());
            Assert.Null(outer.RenderTransform);
            Assert.False(OverlayBackGesture.TryBegin(window, out _));
            rail.ShouldDismissOnBackPress = true;
            var replaced = Start();
            rail.State = new WideNavigationRailState(WideNavigationRailValue.Expanded);
            Assert.False(replaced.Commit());
            Assert.Null(outer.RenderTransform);
            var detached = Start();
            window.Content = null;
            Assert.False(detached.Commit());
            Assert.Null(outer.RenderTransform);
            Assert.Equal(1, state.CloseRequests);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void BackSetting_DoesNotDisableCommonEscapeKeyUp()
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(true, true); rail.ShouldDismissOnBackPress = false;
        var window = Show(rail);
        try
        {
            window.RaiseEvent(new RoutedEventArgs(TopLevel.BackRequestedEvent));
            Assert.Equal(WideNavigationRailValue.Expanded, rail.State.TargetValue);
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "Escape");
            Assert.Equal(WideNavigationRailValue.Expanded, rail.State.TargetValue);
            window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "Escape");
            Advance(clock, window);
            Assert.False(rail.IsModalVisible); Assert.Equal(WideNavigationRailValue.Collapsed, rail.State.TargetValue);
        }
        finally { window.Close(); }
    }
    [AvaloniaFact]
    public void NativeBack_DismissesButEscapeWaitsForKeyUp()
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(true, true); var window = Show(rail);
        try
        {
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "Escape");
            Assert.Equal(WideNavigationRailValue.Expanded, rail.State.TargetValue);
            var back = new RoutedEventArgs(TopLevel.BackRequestedEvent);
            window.RaiseEvent(back); Assert.True(back.Handled);
            Advance(clock, window); Assert.False(rail.IsModalVisible);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }
    [AvaloniaTheory]
    [InlineData(true, .36254662f, .035519533f, 237)]
    [InlineData(false, .89597094f, .40150476f, 209)]
    public void ScrimFollowsItsUpstreamTargetAndModulatesThePaintColor(bool hide, float at160, float at240, byte gray)
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(hide);
        var window = Show(rail, new Border { Background = new SolidColorBrush(Color.FromRgb(240, 240, 240)) });
        try
        {
            void Frame(int ms) { clock.SendFrame(TimeSpan.FromMilliseconds(ms)); window.UpdateLayout(); }
            Frame(0);
            _ = rail.State.ExpandAsync(); Frame(1);
            for (var ms = 16; ms <= 96; ms += 16) Frame(ms);
            Assert.Equal(.36607495f, rail.ScrimAlpha, 6);

            _ = rail.State.CollapseAsync(); Frame(97);
            for (var ms = 112; ms <= 160; ms += 16) Frame(ms);
            Assert.Equal(at160, rail.ScrimAlpha, 6);
            for (var ms = 176; ms <= 240; ms += 16) Frame(ms);
            Assert.Equal(at240, rail.ScrimAlpha, 6);
            Assert.Equal(gray, PagePixel(window));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ExternalCollapseForwardsTheAnchorAfterSamplingAndKeepsOnlyTheLatestTarget()
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(hide: true, expanded: true);
        var window = Show(rail);
        try
        {
            void Frame(int ms) { clock.SendFrame(TimeSpan.FromMilliseconds(ms)); window.UpdateLayout(); }
            Frame(0);
            _ = rail.State.CollapseAsync();
            _ = rail.State.ExpandAsync();
            Frame(1); Frame(16); Frame(32);
            Assert.Equal(0f, rail.ModalOffset);
            _ = rail.State.CollapseAsync();
            Frame(33); Frame(48);
            // First frame after the channel write initializes the anchored animation.
            Assert.Equal(0f, rail.ModalOffset);
            Frame(64);
            Assert.Equal(-9, Math.Round(rail.ModalOffset));
            Frame(80); Frame(96);
            Assert.Equal(-58, Math.Round(rail.ModalOffset));
            rail.HideOnCollapse = false;
            Frame(112);
            Assert.Equal(0f, rail.ModalOffset);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("Normal")]
    [InlineData("Render")]
    [InlineData("Input")]
    public void DismissalForwardsTheOuterTargetInTheFrameThatFinishesTheAnchor(string priority)
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(true, true);
        var window = Show(rail);
        try
        {
            clock.SendFrame(TimeSpan.Zero);
            var context = priority switch
            {
                "Render" => DispatcherPriority.Render,
                "Input" => DispatcherPriority.Input,
                _ => DispatcherPriority.Normal
            };
            using (AvaloniaSynchronizationContext.Ensure(Dispatcher.UIThread, context))
                rail.DismissFromScrim();
            var item = (WideNavigationRailItem)rail.Items[0]!;
            var layout = Part<WideNavigationRailItemLayout>(item, "PART_Layout");
            for (var frame = 0; rail.State.TargetValue == WideNavigationRailValue.Expanded && frame < 90; frame++)
                Advance(clock, window, 1);
            Assert.Equal(WideNavigationRailValue.Collapsed, rail.State.TargetValue);
            Assert.Equal(1f, layout.IconPositionProgress);
            Advance(clock, window, 1);
            Assert.Equal(1f, layout.IconPositionProgress);
            Advance(clock, window, 1);
            Assert.InRange(layout.IconPositionProgress, 0f, .999f);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ResizingRetargetsAnActiveScrimDismissButDraggingCancelsIt(bool interrupt)
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(true, true);
        var window = Show(rail);
        try
        {
            Advance(clock, window, 2);
            rail.DismissFromScrim();
            Advance(clock, window, 3);
            Assert.True(rail.ModalOffset < 0);
            rail.Width = 270;
            window.UpdateLayout();
            Advance(clock, window, 1);
            Assert.Equal(WideNavigationRailValue.Expanded, rail.State.TargetValue);
            if (interrupt)
            {
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                Dispatcher.UIThread.RunJobs();
                var mouse = new HeadlessMouseInput(window);
                mouse.Send(100, "down", new(40, 220));
                mouse.Send(116, "move", new(190, 220));
                mouse.Send(132, "up", new(190, 220));
            }
            Advance(clock, window);
            Assert.Equal(interrupt, rail.IsModalVisible);
            Assert.Equal(interrupt ? WideNavigationRailValue.Expanded : WideNavigationRailValue.Collapsed, rail.State.TargetValue);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ScrimDismissWritesTheHiddenAnchorDirectly()
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(hide: true, expanded: true);
        var window = Show(rail);
        try
        {
            clock.SendFrame(TimeSpan.Zero);
            rail.DismissFromScrim();
            foreach (var ms in new[] { 5, 16, 32, 48, 64 }) { clock.SendFrame(TimeSpan.FromMilliseconds(ms)); window.UpdateLayout(); }
            Assert.Equal(.42809233f, rail.ScrimAlpha, 6);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ScrimTracksMutablePaintAndPreservesNullHitGeometry()
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(expanded: true);
        var brush = new SolidColorBrush(Colors.Black); rail.ScrimBrush = brush;
        var window = Show(rail, new Border { Background = Brushes.White });
        try
        {
            var scrim = Part<Border>(window, "PART_Scrim");
            var paint = ControlAutomationPeer.CreatePeerForElement(scrim.Child!)!;
            Assert.False(paint.IsControlElement()); Assert.False(paint.IsContentElement());
            Assert.Equal(0, PagePixel(window));
            brush.Color = Color.FromRgb(127, 127, 127); Assert.Equal(127, PagePixel(window));
            brush.Opacity = 0; Assert.Equal(255, PagePixel(window));

            rail.ScrimBrush = null;
            var point = new Point(480, 120);
            using (window.CaptureRenderedFrame()) { }
            Assert.NotSame(scrim, window.InputHitTest(point));
            window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left);
            Advance(clock, window);
            Assert.Equal(WideNavigationRailValue.Expanded, rail.State.TargetValue);

            rail.ScrimBrush = Brushes.Transparent;
            using (window.CaptureRenderedFrame()) { }
            Assert.Same(scrim, window.InputHitTest(point));
            window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left);
            Assert.Equal(WideNavigationRailValue.Collapsed, rail.State.TargetValue);
        }
        finally { window.Close(); }
    }

    // The point stays on bare page content in every sample, beyond both moving rail edges.
    private static byte PagePixel(Window window)
    {
        using var frame = window.CaptureRenderedFrame()!;
        using var pixels = frame.Lock();
        return Marshal.ReadByte(pixels.Address + 120 * pixels.RowBytes + 480 * 4);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ScrimActionFollowsTheModalLifetimeIncludingTransparentFramesAndReversal(bool hide)
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(hide);
        Border? scrim = null;
        rail.TemplateApplied += (_, e) => scrim = e.NameScope.Find<Border>("PART_Scrim");
        var window = Show(rail);
        try
        {
            // The template creates the scrim but the collapsed rail never mounts it.
            Assert.NotNull(scrim);
            Assert.False(scrim.IsAttachedToVisualTree());
            var peer = ControlAutomationPeer.CreatePeerForElement(scrim)!;
            AssertAction(false);
            _ = rail.State.ExpandAsync();
            for (var i = 0; !rail.IsModalVisible && i < 12; i++) Advance(clock, window, 1);
            Assert.True(rail.IsModalVisible);
            Assert.Equal(0f, rail.ScrimAlpha);
            AssertAction(true);
            var held = peer.GetProvider<IInvokeProvider>()!;
            Advance(clock, window);

            _ = rail.State.CollapseAsync();
            Advance(clock, window, 5);
            AssertAction(true);
            _ = rail.State.ExpandAsync();
            Advance(clock, window);
            AssertAction(true);
            held.Invoke();
            Advance(clock, window);
            Assert.False(rail.IsModalVisible);
            AssertAction(false);
            _ = rail.State.ExpandAsync();
            held.Invoke();
            Advance(clock, window);
            Assert.Equal(WideNavigationRailValue.Expanded, rail.State.TargetValue);
            AssertAction(true);

            window.Content = null;
            Advance(clock, window, 2);
            AssertAction(false);
            held.Invoke();
            Assert.Equal(WideNavigationRailValue.Expanded, rail.State.TargetValue);

            void AssertAction(bool present)
            {
                Assert.Equal(present, peer.IsControlElement());
                Assert.Equal(present, peer.IsContentElement());
                Assert.Equal(present, peer.GetProvider<IInvokeProvider>() is not null);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnspecifiedScrimRemovesTheActionFromThePaneAndTransparentBrushRestoresIt(bool hide)
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(hide, true);
        var window = Show(rail);
        try
        {
            var pane = ControlAutomationPeer.CreatePeerForElement(Part<Panel>(window, "PART_Overlay"))!;
            var scrim = ControlAutomationPeer.CreatePeerForElement(Part<Border>(window, "PART_Scrim"))!;
            var held = scrim.GetProvider<IInvokeProvider>()!;
            Assert.Contains(scrim, pane.GetChildren());
            rail.ScrimBrush = null;
            Assert.DoesNotContain(scrim, pane.GetChildren());
            Assert.False(scrim.IsControlElement());
            Assert.False(scrim.IsContentElement());
            Assert.Null(scrim.GetProvider<IInvokeProvider>());
            held.Invoke();
            Advance(clock, window);
            Assert.True(rail.IsModalVisible);
            Assert.Equal(WideNavigationRailValue.Expanded, rail.State.TargetValue);
            rail.ScrimBrush = Brushes.Transparent;
            Assert.Contains(scrim, pane.GetChildren());
            Assert.True(scrim.IsControlElement());
            Assert.True(scrim.IsContentElement());
            scrim.GetProvider<IInvokeProvider>()!.Invoke();
            Advance(clock, window);
            Assert.False(rail.IsModalVisible);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReplacingTheTemplateReusesConcreteHeadersAndItemsAndDisconnectsItsOldCloseAction(bool hide, bool closed)
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(hide, true);
        var header = new IconButton();
        var expandedHeader = new IconButton();
        rail.Header = header;
        rail.ExpandedHeader = expandedHeader;
        var item = (WideNavigationRailItem)rail.Items[0]!;
        var window = Show(rail);
        try
        {
            var old = ControlAutomationPeer.CreatePeerForElement(Part<Border>(window, "PART_Scrim"))!;
            var held = old.GetProvider<IInvokeProvider>()!;
            if (closed) { _ = rail.State.CollapseAsync(); Advance(clock, window); }
            var template = rail.Template;
            rail.Template = null;
            rail.ApplyTemplate();
            window.UpdateLayout();
            Assert.Null(old.GetProvider<IInvokeProvider>());
            Assert.Null(header.GetVisualParent());
            Assert.Null(expandedHeader.GetVisualParent());
            Assert.Null(item.GetVisualParent());
            Assert.False(rail.IsModalVisible);
            rail.Template = template;
            rail.ApplyTemplate();
            window.UpdateLayout();
            if (closed) { _ = rail.State.ExpandAsync(); Advance(clock, window); }
            var active = ControlAutomationPeer.CreatePeerForElement(Part<Border>(window, "PART_Scrim"))!;
            Assert.NotSame(old, active);
            Assert.Null(old.GetProvider<IInvokeProvider>());
            Assert.Same(expandedHeader, Part<ContentPresenter>(window, "PART_ExpandedHeader").Child);
            Assert.Same(item, Assert.Single(rail.NavigationItems));
            held.Invoke();
            Advance(clock, window);
            Assert.True(rail.IsModalVisible);
            active.GetProvider<IInvokeProvider>()!.Invoke();
            Advance(clock, window);
            Assert.False(rail.IsModalVisible);
            if (!hide) Assert.Same(header, Part<ContentPresenter>(rail, "PART_Header").Child);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void PaneAndScrimLocalizeIndependentlyAndPreserveAppNames()
    {
        using var clock = new MotionTestClockScope();
        var previous = CultureInfo.CurrentUICulture;
        var rail = Rail(expanded: true);
        var window = Show(rail);
        try
        {
            var overlay = Part<Panel>(window, "PART_Overlay");
            var scrim = Part<Border>(window, "PART_Scrim");
            var panePeer = ControlAutomationPeer.CreatePeerForElement(overlay)!;
            var scrimPeer = ControlAutomationPeer.CreatePeerForElement(scrim)!;
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fr-FR");
            Assert.Equal(("Rail de navigation", "Fermer le rail"), (panePeer.GetName(), scrimPeer.GetName()));
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("zh-CN");
            Assert.Equal(("侧边导航栏", "关闭此栏"), (panePeer.GetName(), scrimPeer.GetName()));

            var changes = new List<(object?, object?)>();
            panePeer.PropertyChanged += (_, e) =>
            {
                if (e.Property == AutomationElementIdentifiers.NameProperty) changes.Add((e.OldValue, e.NewValue));
            };
            AutomationProperties.SetName(rail, "Destinations");
            Assert.Equal(("侧边导航栏", "Destinations"), Assert.Single(changes));
            AutomationProperties.SetName(overlay, "Places");
            AutomationProperties.SetName(scrim, "Close destinations");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fr-FR");
            Assert.Equal(("Places", "Close destinations"), (panePeer.GetName(), scrimPeer.GetName()));
            overlay.ClearValue(AutomationProperties.NameProperty);
            Assert.Equal(("Destinations", "Close destinations"), (panePeer.GetName(), scrimPeer.GetName()));
            scrim.ClearValue(AutomationProperties.NameProperty);
            Assert.Equal(("Destinations", "Fermer le rail"), (panePeer.GetName(), scrimPeer.GetName()));
            rail.ClearValue(AutomationProperties.NameProperty);
            Assert.Equal("Rail de navigation", panePeer.GetName());
        }
        finally { CultureInfo.CurrentUICulture = previous; window.Close(); }
    }

    [AvaloniaFact]
    public void ScrimAutomationInvoke_ReopensAndReleasesOverlayAfterDetach()
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(true, true); var window = Show(rail);
        try
        {
            var peer = ControlAutomationPeer.CreatePeerForElement(Part<Border>(window, "PART_Scrim"))!;
            Assert.Equal(OverlayStrings.Get("CloseRail"), peer.GetName());
            Assert.IsAssignableFrom<IInvokeProvider>(peer).Invoke(); Advance(clock, window);
            Assert.False(rail.IsModalVisible);
            _ = rail.State.ExpandAsync(); Advance(clock, window); Assert.True(rail.IsModalVisible);
            var root = window.Content;
            window.Content = null; Advance(clock, window, 2);
            Assert.False(rail.IsModalVisible);
            window.Content = root;
            window.UpdateLayout(); Advance(clock, window, 2);
            Assert.True(rail.IsModalVisible); Assert.Single(rail.NavigationItems);
            Assert.IsAssignableFrom<IInvokeProvider>(ControlAutomationPeer.CreatePeerForElement(Part<Border>(window, "PART_Scrim"))).Invoke();
            Advance(clock, window); Assert.False(rail.IsModalVisible);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Scrim_BlocksPageClickAndDismissesThroughCorrectPath(bool hide)
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(hide, true); var clicks = 0;
        var button = new Button { HorizontalAlignment = HorizontalAlignment.Right, Width = 80 }; button.Click += (_, _) => clicks++;
        var window = Show(rail, button);
        try
        {
            var point = new Point(480, 120); window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left);
            if (hide) Assert.Equal(WideNavigationRailValue.Expanded, rail.State.TargetValue);
            else Assert.Equal(WideNavigationRailValue.Collapsed, rail.State.TargetValue);
            Advance(clock, window); Assert.Null(window.MotionRoot.Diagnostics.LastError);
            Assert.False(rail.IsModalVisible, $"target={rail.State.TargetValue}, position={rail.PositionProgress}, offset={rail.ModalOffset}, alpha={rail.ScrimAlpha}"); Assert.Equal(0, clicks);
        }
        finally { window.Close(); }
    }
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void HiddenRail_ClickingExpandedContentInvokesActionAndCloses(bool clickHeader)
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(true);
        var header = new IconButton { Symbol = MaterialSymbols.MaterialSymbolCodepoint.Close };
        rail.ExpandedHeader = header;
        var button = clickHeader ? (Button)header : (WideNavigationRailItem)rail.Items[0]!;
        var clicks = 0;
        button.Click += (_, _) =>
        {
            clicks++;
            _ = rail.State.CollapseAsync();
        };
        var window = Show(rail);
        try
        {
            _ = rail.State.ExpandAsync();
            Advance(clock, window);
            Assert.True(rail.IsModalVisible);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();

            var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
            window.MouseMove(point);
            window.MouseDown(point, MouseButton.Left);
            Assert.True(button.IsPressed);
            window.MouseUp(point, MouseButton.Left);

            Assert.Equal(1, clicks);
            Assert.False(button.IsPressed);
            Advance(clock, window);
            Assert.False(rail.IsModalVisible);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }
    [AvaloniaFact]
    public void DetachDuringDismiss_CancelsAndReleasesOverlay()
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(true, true); var window = Show(rail);
        try
        {
            rail.DismissFromScrim(); clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); window.Content = null;
            Assert.False(rail.IsModalVisible); Advance(clock, window);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }
    [Fact]
    public void DesktopVelocity_UsesLeastSquaresAndStoppedPointerWindow()
    {
        var tracker = new Material3Expressive.Foundation.Input.VelocityTracker(); tracker.Add(0, 100); tracker.Add(16, 84); tracker.Add(32, 68);
        Assert.InRange(tracker.Calculate(32), -1000.1, -999.9);
        Assert.Equal(0, tracker.Calculate(73));
        tracker.Reset(); tracker.Add(0, 100); tracker.Add(16, 116);
        Assert.InRange(tracker.Calculate(16), 999.9, 1000.1);
    }
    [AvaloniaTheory]
    [InlineData(false, 160, false, true)]
    [InlineData(true, 160, false, true)]
    [InlineData(false, 60, false, false)]
    [InlineData(false, 60, true, true)]
    public void DragClose_UsesDistanceVelocityAndLogicalRtlDirection(bool rtl, double distance, bool fling, bool closes)
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(true, true); rail.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var window = Show(rail);
        try
        {
            Advance(clock, window, 2);
            // Raw pointer hit testing consumes the compositor scene, not just layout. Commit
            // the overlay before injecting input; do not depend on the wall-clock render timer.
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var mouse = new HeadlessMouseInput(window);
            var origin = new Point(rtl ? 410 : 110, 220); var sign = rtl ? -1 : 1;
            mouse.Send(100, "down", origin);
            mouse.Send(116, "move", origin + new Point(-20 * sign, 0));
            mouse.Send(132, "move", origin + new Point(-distance * sign, 0));
            Assert.InRange(rail.ModalOffset, -(float)distance, -(float)distance + 1);
            mouse.Send(fling ? 133ul : 180ul, "up", origin + new Point(-distance * sign, 0));
            Advance(clock, window);
            Assert.Equal(!closes, rail.IsModalVisible); Assert.Equal(closes ? WideNavigationRailValue.Collapsed : WideNavigationRailValue.Expanded, rail.State.TargetValue);
            // The new anchored mutation cancels the fling's awaited outer animation.
            // Fixed Compose retains its raw value at 1 even after setting target 0.
            if (closes) Assert.Equal(WideNavigationRailValue.Expanded, rail.State.CurrentValue);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ChangingAnchorOwnershipCancelsThePreviousDrag(bool replaceState)
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(true, true);
        var window = Show(rail);
        try
        {
            Advance(clock, window, 2);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.True(OverlayBackGesture.TryBegin(window, out var preview));
            Assert.True(preview.Update(.3f));
            window.UpdateLayout();
            var mouse = new HeadlessMouseInput(window);
            mouse.Send(100, "down", new(110, 220));
            mouse.Send(116, "move", new(40, 220));
            Assert.False(preview.Commit());
            Assert.False(OverlayBackGesture.TryBegin(window, out _));
            Assert.Null(Part<Control>(window, "PART_ModalSurface").RenderTransform);
            Assert.InRange(rail.ModalOffset, -70f, -69f);
            if (replaceState) rail.State = new WideNavigationRailState(WideNavigationRailValue.Expanded);
            else rail.HideOnCollapse = false;
            window.UpdateLayout();
            mouse.Send(132, "move", new(-60, 220));
            mouse.Send(133, "up", new(-60, 220));
            Assert.Equal(0f, rail.ModalOffset);
            Advance(clock, window);
            Assert.True(rail.IsModalVisible);
            Assert.Equal(WideNavigationRailValue.Expanded, rail.State.TargetValue);
            Assert.Equal(1f, rail.ScrimAlpha);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void DragFromItem_CancelCaptureSettlesWithoutInvokingNavigation()
    {
        using var clock = new MotionTestClockScope();
        var rail = Rail(true, true); var item = (WideNavigationRailItem)rail.Items[0]!;
        var clicks = 0; item.Click += (_, _) => clicks++;
        var window = Show(rail);
        try
        {
            Advance(clock, window, 2);
            // Raw pointer hit testing consumes the compositor scene, not just layout. Commit
            // the overlay before injecting input; do not depend on the wall-clock render timer.
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var mouse = new HeadlessMouseInput(window);
            var origin = item.TranslatePoint(new Point(item.Bounds.Width / 2, item.Bounds.Height / 2), window)!.Value;
            mouse.Send(100, "down", origin);
            mouse.Send(116, "move", origin - new Point(160, 0));
            Assert.True(rail.ModalOffset < -150);
            mouse.Send(132, "cancel", origin - new Point(160, 0));
            Advance(clock, window);
            Assert.Equal(0, clicks); Assert.False(item.IsPressed); Assert.False(rail.IsModalVisible);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }
    private static ModalWideNavigationRail Rail(bool hide = false, bool expanded = false) => new()
    {
        HideOnCollapse = hide, State = new WideNavigationRailState(expanded ? WideNavigationRailValue.Expanded : WideNavigationRailValue.Collapsed),
        Items = { new WideNavigationRailItem { Icon = new Border { Width = 24, Height = 24 }, Label = new Border { Width = 32, Height = 16 }, VerticalAlignment = VerticalAlignment.Top } }
    };
    private static MotionTestWindow Show(Control rail, Control? page = null)
    {
        var root = new Grid(); if (page is not null) root.Children.Add(page); root.Children.Add(rail);
        return DialogTests.Show(root, 240);
    }
    private static void Advance(MotionTestClockScope clock, Window window, int frames = 80)
    {
        for (var i = 0; i < frames; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); window.UpdateLayout(); }
    }
    private static T Part<T>(Control root, string name) where T : Control => root.GetVisualDescendants().OfType<T>().Single(c => c.Name == name);
}
