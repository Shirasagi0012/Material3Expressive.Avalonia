using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using ComposeAnimation;
using Material3Expressive.TestSupport;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Foundation.Tokens;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Material3Expressive.Components;
using Material3Expressive.Tokens;
using Xunit;

namespace Material3Expressive.Tests;

public class PaneExpansionTests
{
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void DividerDensityChangesUpdateBoundsAndHitTargetInOneLayoutPass(bool startCompact, bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var calls = 0;
        var handle = new PaneExpansionDragHandle
        {
            Semantics = new("Divider", OnClick: () => { calls++; return true; }),
        };
        var layout = new ListDetailPaneScaffold
        {
            ListPane = new Border(), DetailPane = new Border(), PaneExpansionDragHandle = handle,
            PaneExpansionState = new PaneExpansionState([new PaneExpansionAnchor.Proportion(.5f)], 0),
            Directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 2 },
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
        };
        var density = new MaterialResource();
        layout.Resources.MergedDictionaries.Add(density);
        if (startCompact) density.Children.Add(new CompactDensityTokenSource());
        var window = DialogTests.Show(layout, width: 1000, height: 600);
        try
        {
            var slot = Assert.IsType<PaneExpansionHandleSlot>(handle.Parent!.Parent);
            void Check(bool compact)
            {
                window.UpdateLayout();
                var side = compact ? 28 : 48;
                Assert.Equal(side, handle.MinTouchTargetSize);
                Assert.Equal(new Size(side, side), handle.DesiredSize);
                Assert.Equal(handle.DesiredSize, slot.Bounds.Size);
                Assert.Equal(slot.Bounds.Size, handle.Bounds.Size);
                Assert.Equal(new Point(500, 300), slot.TranslatePoint(new Point(side / 2, side / 2), window)!.Value);
                var before = calls;
                Click(new Point(513, 313));
                Assert.Equal(before + 1, calls);
                Click(new Point(520, 300));
                Click(new Point(500, 320));
                Assert.Equal(before + (compact ? 1 : 3), calls);
            }
            void Click(Point point)
            {
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);
            }

            Check(startCompact);
            if (startCompact) density.Children.Clear();
            else density.Children.Add(new CompactDensityTokenSource());
            Check(!startCompact);
            if (startCompact) density.Children.Add(new CompactDensityTokenSource());
            else density.Children.Clear();
            Check(startCompact);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void FixedDividerWidthStillTracksChildRemeasureAndPreservesEdgeHitArea()
    {
        using var clock = new MotionTestClockScope();
        var calls = 0;
        var handle = new PaneExpansionDragHandle
        {
            MinTouchTargetSize = 64,
            Semantics = new("Divider", OnClick: () => { calls++; return true; }),
        };
        var state = new PaneExpansionState([new PaneExpansionAnchor.Proportion(.5f)], 0);
        var layout = new ListDetailPaneScaffold
        {
            ListPane = new Border(), DetailPane = new Border(), PaneExpansionDragHandle = handle,
            PaneExpansionState = state, Directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 2 },
        };
        var density = new MaterialResource();
        layout.Resources.MergedDictionaries.Add(density);
        var window = DialogTests.Show(layout, width: 1000, height: 600);
        try
        {
            var slot = Assert.IsType<PaneExpansionHandleSlot>(handle.Parent!.Parent);
            Assert.Equal(new Size(64, 48), slot.Bounds.Size);
            density.Children.Add(new CompactDensityTokenSource());
            window.UpdateLayout();
            Assert.Equal(new Size(28, 28), handle.DesiredSize);
            Assert.Equal(new Size(64, 28), slot.Bounds.Size);
            Assert.Equal(64, handle.MinTouchTargetSize);
            density.Children.Clear();
            window.UpdateLayout();
            Assert.Equal(new Size(64, 48), slot.Bounds.Size);

            var marker = new Border { Width = 6, Height = 20 };
            handle.Child = marker;
            window.UpdateLayout();
            Assert.Equal(new Size(64, 20), slot.Bounds.Size);
            marker.Height = 34;
            window.UpdateLayout();
            Assert.Equal(new Size(64, 34), slot.Bounds.Size);
            state.SetFirstPaneWidth(0);
            window.UpdateLayout();
            Assert.Equal(new Rect(-64, 283, 128, 34), slot.Bounds);
            Click(63);
            Click(65);
            Assert.Equal(1, calls);

            density.Children.Add(new CompactDensityTokenSource());
            handle.ClearValue(PaneExpansionDragHandle.MinTouchTargetSizeProperty);
            window.UpdateLayout();
            Assert.Equal(new Rect(-28, 283, 56, 34), slot.Bounds);
            Click(27);
            Click(29);
            Assert.Equal(2, calls);
            handle.MinTouchTargetSize = 0;
            window.UpdateLayout();
            Assert.Equal(6, slot.Bounds.Width);

            void Click(double x)
            {
                var point = new Point(x, 300);
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void TwoPaneSizingOverridesHingesAndCollapsesAtEitherEnd()
    {
        var list = new Border();
        var detail = new Border();
        var state = new PaneExpansionState();
        var handle = new Border { Width = 4, Height = 30 };
        var layout = new ListDetailPaneScaffold
        {
            ListPane = list, DetailPane = detail, PaneExpansionState = state, PaneExpansionDragHandle = handle,
            Directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 2, HorizontalPartitionSpacerSize = 15,
                ExcludedBounds = [new Rect(70, 0, 1, 100)] }
        };
        void Arrange()
        {
            layout.Measure(new Size(300, 100));
            layout.Arrange(new Rect(0, 0, 300, 100));
        }
        state.SetFirstPaneWidth(101);
        Assert.True(state.IsUnspecified); // The pixel width is coerced only after the first measurement.
        Arrange();
        Assert.Equal(101, list.Bounds.Width);
        Assert.Equal(184, detail.Bounds.Width);
        state.SetFirstPaneProportion(.5f);
        Arrange();
        Assert.Equal(142, list.Bounds.Width);
        Assert.Equal(143, detail.Bounds.Width);
        state.SetFirstPaneWidth(-5);
        Arrange();
        Assert.False(list.IsEffectivelyVisible);
        Assert.Equal(300, detail.Bounds.Width);
        Assert.Equal(5, ((Control)handle.Parent!).Bounds.X);
        state.SetFirstPaneWidth(285);
        Arrange();
        Assert.False(detail.IsEffectivelyVisible);
        Assert.Equal(300, list.Bounds.Width);
        state.Clear();
        Arrange();
        Assert.Equal(70, list.Bounds.Width);
        Assert.Equal(215, detail.Bounds.Width);
        layout.Directive = layout.Directive with { MaxHorizontalPartitions = 1 };
        Arrange();
        Assert.False(handle.IsEffectivelyVisible);
        Assert.Throws<ArgumentOutOfRangeException>(() => state.SetFirstPaneProportion(float.NaN));
    }

    [AvaloniaFact]
    public async Task AnchorFollowsLogicalStartAcrossResizeAndDirectionChanges()
    {
        var start = PaneExpansionAnchor.FromStart(80);
        var end = PaneExpansionAnchor.FromEnd(40);
        var state = new PaneExpansionState([end, start]);
        await state.AnimateToAsync(start); // Set before attachment; the first measurement resolves it.
        var list = new Border();
        var detail = new Border();
        var layout = new ListDetailPaneScaffold { ListPane = list, DetailPane = detail, PaneExpansionState = state,
            PaneExpansionDragHandle = new Border { Width = 4, Height = 10 },
            Directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 2, HorizontalPartitionSpacerSize = 12 } };
        void Arrange(double width)
        {
            layout.Measure(new Size(width, 100));
            layout.Arrange(new Rect(0, 0, width, 100));
        }
        Arrange(300);
        Assert.Equal(74, list.Bounds.Width);
        Assert.Equal(end, state.NextAnchor);
        layout.FlowDirection = FlowDirection.RightToLeft;
        Arrange(360);
        Assert.Equal(74, list.Bounds.Width);
        Assert.Equal(274, detail.Bounds.Width);
        Assert.Equal(end, state.NextAnchor); // Wrap to the first input anchor.
        state.Clear();
        Assert.Equal(start, state.CurrentAnchor);
        Arrange(400);
        Assert.Equal(74, list.Bounds.Width);
        await Assert.ThrowsAsync<ArgumentException>(() => state.AnimateToAsync(new PaneExpansionAnchor.Proportion(.4f)));
        state.SetFirstPaneWidth(40);
        Arrange(400);
        Assert.Null(state.CurrentAnchor);
        Assert.Equal(40, detail.Bounds.Width);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MovingTheDividerResamplesOnlyTheCapturedMouseAfterLayout(bool touch)
    {
        using var clock = new MotionTestClockScope();
        var samples = new List<float>();
        var state = new PaneExpansionState([], consumeDragDelta: delta => { samples.Add(delta); return delta; });
        state.SetFirstPaneProportion(.5f);
        var handle = new PaneExpansionDragHandle { Child = new Border { Width = 4, Height = 36 } };
        var layout = new ListDetailPaneScaffold
        {
            ListPane = new Border(), DetailPane = new Border(), PaneExpansionState = state,
            PaneExpansionDragHandle = handle, Directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 2 }
        };
        layout.Width = 320;
        layout.Height = 160;
        var window = DialogTests.Show(new Canvas { Children = { layout } }, width: 340);
        try
        {
            using (window.CaptureRenderedFrame()) { }
            var mouse = new HeadlessMouseInput(window);
            using var finger = new HeadlessTouchInput(window);
            var start = handle.TranslatePoint(new Point(handle.Bounds.Width / 2, handle.Bounds.Height / 2), window)!.Value;
            var end = start + new Vector(33, 0);
            if (touch)
            {
                finger.Send(100, RawPointerEventType.TouchBegin, start);
                finger.Send(116, RawPointerEventType.TouchUpdate, end);
            }
            else
            {
                mouse.Send(100, "down", start);
                mouse.Send(116, "move", end);
            }
            window.UpdateLayout();
            // An ancestor can move the hit target without changing its own Bounds.
            Canvas.SetLeft(layout, 4);
            window.UpdateLayout();
            Assert.Equal<float>(touch ? [15] : [32.875f, 0, 0], samples);
            if (touch) finger.Send(132, RawPointerEventType.TouchEnd, end);
            else mouse.Send(132, "up", end);
            state.SetFirstPaneProportion(.25f);
            window.UpdateLayout();
            Assert.Equal(touch ? 1 : 3, samples.Count);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(3)]
    public void SplitFlingUsesPhysicalTimeBeforeHandingOffToTheScaledSpring(double scale)
    {
        using var clock = new MotionTestClockScope();
        var deltas = new List<float>();
        var state = new PaneExpansionState([new PaneExpansionAnchor.Proportion(.5f), PaneExpansionAnchor.FromEnd(40)], 0,
            consumeDragDelta: delta => { deltas.Add(delta); return delta; });
        var layout = new ListDetailPaneScaffold
        {
            ListPane = new Border(), DetailPane = new Border(), PaneExpansionState = state,
            PaneExpansionDragHandle = new PaneExpansionDragHandle(),
            Directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 2 }
        };
        var window = DialogTests.Show(layout, width: 320);
        try
        {
            window.SetValue(AnimationScope.DurationScaleProperty, scale);
            state.BeginDrag();
            state.DragBy(10);
            deltas.Clear();
            clock.Track(state.EndDragAsync(1000, false));
            clock.SendFrame(TimeSpan.Zero);
            clock.SendFrame(TimeSpan.FromMilliseconds(16));
            Assert.Equal(2, deltas.Count);
            Assert.InRange(deltas[0], 0, .01f);
            Assert.InRange(deltas[1], 15, 16.1f);
            layout.PaneExpansionState = null;
            Assert.False(state.IsDraggingOrSettling);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void PointerDragSharesVisualInteractionAndCanBeCancelledByReplacingState()
    {
        using var clock = new MotionTestClockScope();
        var handle = new PaneExpansionDragHandle();
        var state = new PaneExpansionState([], consumeDragDelta: delta => delta / 2);
        state.SetFirstPaneProportion(.5f);
        var list = new Border();
        var layout = new ListDetailPaneScaffold { ListPane = list, DetailPane = new Border(), PaneExpansionState = state,
            PaneExpansionDragHandle = handle, Directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 2 } };
        var events = new List<MaterialInteractionEvent>();
        handle.InteractionSource.Interaction += events.Add;
        var window = DialogTests.Show(layout);
        try
        {
            var point = handle.TranslatePoint(new Point(handle.Bounds.Width / 2, handle.Bounds.Height / 2), window)!.Value;
            var before = list.Bounds.Width;
            window.MouseDown(point, MouseButton.Left);
            window.MouseMove(point + new Vector(40, 0)); window.UpdateLayout();
            Assert.True(state.IsDragging);
            Assert.True(((VerticalDragHandle)handle.Child!).IsDragged);
            Assert.InRange(list.Bounds.Width - before, 19, 20);
            layout.PaneExpansionState = new PaneExpansionState();
            window.UpdateLayout();
            window.MouseUp(point + new Vector(40, 0), MouseButton.Left);
            Assert.False(state.IsDragging);
            Assert.Same(events.OfType<MaterialInteractionEvent.DragStart>().Single(), events.OfType<MaterialInteractionEvent.DragCancel>().Single().Start);
            Assert.Empty(events.OfType<MaterialInteractionEvent.DragStop>());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task SeekingAcrossPanePairsFadesAtTheOldThenNewDividerAndKeepsTheNewHitTarget()
    {
        using var clock = new MotionTestClockScope();
        var expanded = PaneAdaptedValue.Expanded;
        var hidden = PaneAdaptedValue.Hidden;
        var initial = new ThreePaneScaffoldValue(expanded, expanded, hidden);
        var next = new ThreePaneScaffoldValue(expanded, hidden, expanded);
        var state = new MutableThreePaneScaffoldState(initial);
        var marker = new Border { Width = 6, Height = 32, Background = Brushes.Black };
        var handle = new PaneExpansionDragHandle { Child = marker };
        var layout = new ListDetailPaneScaffold
        {
            ScaffoldState = state, ListPane = new Border(), DetailPane = new Border(), ExtraPane = new Border(),
            PaneExpansionDragHandle = handle, Directive = PaneScaffoldDirective.Default with
                { MaxHorizontalPartitions = 2, HorizontalPartitionSpacerSize = 12, DefaultPanePreferredWidth = 68 }
        };
        var window = DialogTests.Show(layout, width: 320);
        try
        {
            Point Center(Control c) => c.TranslatePoint(new Point(c.Bounds.Width / 2, c.Bounds.Height / 2), window)!.Value;
            var artwork = (Control)handle.Parent!;
            var slot = (Control)artwork.Parent!;
            var original = Center(marker);
            await state.SeekToAsync(.15f, next);
            window.UpdateLayout();
            var destination = Center(slot);
            Assert.NotEqual(original, destination);
            Assert.Equal(original, Center(marker));
            Assert.InRange(artwork.Opacity, .01, .99);
            await state.SeekToAsync(.6f);
            window.UpdateLayout();
            Assert.Equal(destination, Center(marker));
            await state.SeekToAsync(.2f);
            window.UpdateLayout();
            Assert.Equal(original, Center(marker));
            window.MouseDown(destination, MouseButton.Left);
            window.MouseMove(destination + new Vector(10, 0));
            Assert.True(layout.Expansion.IsDragging);
            window.MouseUp(destination + new Vector(10, 0), MouseButton.Left);
            await state.SnapToAsync(next);
            window.UpdateLayout();
            Assert.Equal(1, artwork.Opacity);
            Assert.Equal(Center(slot), Center(marker));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CustomDividerActionHandlesTapKeyboardAndAutomationButCancelsOnDrag()
    {
        using var clock = new MotionTestClockScope();
        var calls = 0;
        var events = new List<MaterialInteractionEvent>();
        var handle = new PaneExpansionDragHandle { Semantics = new("Resize", "Balanced", "Change split", () => { calls++; return true; }) };
        handle.InteractionSource.Interaction += events.Add;
        var state = new PaneExpansionState([new PaneExpansionAnchor.Proportion(.5f)], 0);
        var window = DialogTests.Show(new ListDetailPaneScaffold
        {
            ListPane = new Border(), DetailPane = new Border(), PaneExpansionDragHandle = handle, PaneExpansionState = state,
            Directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 2 }
        });
        try
        {
            var peer = ControlAutomationPeer.CreatePeerForElement(handle)!;
            Assert.Equal("Resize", peer.GetName());
            Assert.Equal("Balanced", peer.GetItemStatus());
            Assert.Equal("Change split", peer.GetHelpText());
            peer.GetProvider<IInvokeProvider>()!.Invoke();
            var point = handle.TranslatePoint(new Point(handle.Bounds.Width / 2, handle.Bounds.Height / 2), window)!.Value;
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Assert.Equal(2, calls);
            Assert.Same(events.OfType<MaterialInteractionEvent.Press>().Single(), events.OfType<MaterialInteractionEvent.Release>().Single().Start);
            window.MouseDown(point, MouseButton.Left);
            window.MouseMove(point + new Vector(16, 0));
            window.MouseUp(point + new Vector(16, 0), MouseButton.Left);
            Assert.Equal(2, calls);
            Assert.Same(events.OfType<MaterialInteractionEvent.Press>().Last(), events.OfType<MaterialInteractionEvent.CancelPress>().Single().Start);
            Assert.Single(events.OfType<MaterialInteractionEvent.DragStop>());
            void KeyEvent(Key key, bool down) => handle.RaiseEvent(new KeyEventArgs { RoutedEvent = down ? InputElement.KeyDownEvent : InputElement.KeyUpEvent, Key = key });
            KeyEvent(Key.Space, true);
            KeyEvent(Key.Space, true);
            KeyEvent(Key.Space, false);
            Assert.Equal(3, calls);
            Assert.Equal(3, events.OfType<MaterialInteractionEvent.Press>().Count());
            KeyEvent(Key.Enter, true);
            handle.Semantics = new("Reading divider");
            KeyEvent(Key.Enter, false);
            Assert.Equal(3, calls);
            Assert.False(handle.Focusable);
            Assert.Null(peer.GetProvider<IInvokeProvider>());
            Assert.True(string.IsNullOrEmpty(peer.GetItemStatus()));
            Assert.Equal(2, events.OfType<MaterialInteractionEvent.CancelPress>().Count());
            handle.Semantics = null;
            Assert.NotNull(peer.GetProvider<IInvokeProvider>());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void AccessibleDividerCyclesAnchorsAndRemovesInvokeWhenNoAnchorsRemain()
    {
        using var clock = new MotionTestClockScope();
        var handle = new PaneExpansionDragHandle();
        PaneExpansionAnchor[] anchors = [new PaneExpansionAnchor.Proportion(.25f), PaneExpansionAnchor.FromEnd(22)];
        var state = new PaneExpansionState(anchors, 0);
        var layout = new ListDetailPaneScaffold { ListPane = new Border(), DetailPane = new Border(), PaneExpansionState = state,
            PaneExpansionDragHandle = handle, Directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 2 } };
        var window = DialogTests.Show(layout);
        try
        {
            var peer = ControlAutomationPeer.CreatePeerForElement(handle)!;
            Assert.False(string.IsNullOrWhiteSpace(peer.GetName()));
            Assert.Contains("25", peer.GetItemStatus());
            Assert.Contains("22", peer.GetHelpText());
            peer.GetProvider<IInvokeProvider>()!.Invoke();
            Assert.Equal(anchors[1], state.CurrentAnchor);
            for (var i = 0; i < 45; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); window.UpdateLayout(); }
            Assert.Contains("22", peer.GetItemStatus());
            layout.PaneExpansionState = new PaneExpansionState();
            window.UpdateLayout();
            Assert.Null(peer.GetProvider<IInvokeProvider>());
        }
        finally { window.Close(); }
    }
}
