using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Tokens;
using ComposeAnimation.TestSupport;
using Material3Expressive.Foundation.Input;
using System.Globalization;
using Material3Expressive.Styles;
using Xunit;
using Material3Expressive.TestSupport;

namespace Material3Expressive.Tests;

public class ScrollFieldTests
{
    [AvaloniaTheory]
    [InlineData(1, 0)] [InlineData(60, 17)] [InlineData(7, -1)] [InlineData(4, 99)]
    public void InitialSelectionAndPagesAreVirtualized(int count, int index)
    {
        using var clock = new MotionTestClockScope();
        var state = new ScrollFieldState(count, index);
        var field = new ScrollField { State = state, Width = 120, Height = 200 };
        var window = Show(field);
        Assert.Equal(Math.Clamp(index, 0, count - 1), state.SelectedOption);
        Assert.Equal(state.SelectedOption, state.TargetOption);
        var pages = field.GetVisualDescendants().OfType<ScrollFieldNumber>().ToArray();
        Assert.Equal(52, state.PageSize);
        Assert.Equal(5, pages.Length);
        var selected = Assert.Single(pages, p => p.IsSelected);
        Assert.Equal(57, selected.FontSize);
        Assert.Equal(state.SelectedOption.ToString("D2"), selected.Text);
        Assert.All(pages.Where(p => !p.IsSelected), p => Assert.Equal(45, p.FontSize));
        Assert.False(state.IsScrollInProgress);
        window.Close();
    }
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(-1)]
    public void RecreatedStateRetainsVirtualPageAndPartialOffsetButEndsOldMotion(int direction)
    {
        using var clock = new MotionTestClockScope();
        var state = new ScrollFieldState(7, 3);
        var field = new ScrollField { State = state, Width = 120, Height = 200 };
        var window = Show(field);
        try
        {
            state.BeginDrag();
            state.Consume(direction * 1.25f * state.PageSize);
            var position = state.CapturePosition();
            Assert.NotEqual(0, position.OffsetFraction);
            var json = System.Text.Json.JsonSerializer.Serialize(position);
            var restored = ScrollFieldState.Restore(5, System.Text.Json.JsonSerializer.Deserialize<ScrollFieldPosition>(json));
            field.State = restored;
            Flush(window);
            Assert.Equal(position, restored.CapturePosition());
            Assert.Equal(position.Page % 5, restored.SelectedOption);
            Assert.Equal(restored.SelectedOption, restored.TargetOption);
            Assert.False(restored.IsScrollInProgress);
            Assert.False(state.IsScrollInProgress);
            restored.SelectedOption = 1;
            Assert.Equal(0, restored.CapturePosition().OffsetFraction);
            Assert.Equal(1, restored.SelectedOption);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SavedStateTracksVirtualPagesAndIgnoresDetachedOwners()
    {
        var saved = new PagerSaveState();
        var state = new ScrollFieldState(7, 2);
        var field = new ScrollField { State = state, Width = 120, Height = 200, SavedState = saved };
        var window = Show(field);
        try
        {
            state.BeginDrag();
            state.Consume(1.25f * state.PageSize);
            Assert.Equal(100_000, saved.PageCount);
            Assert.Equal(state.CapturePosition(), new ScrollFieldPosition(saved.Page, saved.OffsetFraction));
            window.Content = null; Flush(window);
            var position = state.CapturePosition();
            state.SelectedOption = 0;
            Assert.Equal(position.Page, saved.Page);
            var receiving = new ScrollFieldState(5);
            var replacement = new ScrollField { State = receiving, Width = 100, Height = 220, SavedState = saved };
            window.Content = replacement; Flush(window);
            Assert.Equal(position, receiving.CapturePosition());
            Assert.Equal(position.Page % 5, receiving.SelectedOption);
            Assert.False(receiving.IsScrollInProgress);
            receiving.BeginDrag();
            var incoming = new PagerSaveState(9, .25f, 100);
            replacement.SavedState = incoming;
            Assert.False(receiving.IsScrollInProgress);
            Assert.Equal(new ScrollFieldPosition(9, .25f), receiving.CapturePosition());
            Assert.Equal(100_000, incoming.PageCount);
            receiving.SelectedOption = 3;
            Assert.Equal(8, incoming.Page);
            Assert.Equal(position.Page, saved.Page);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void InvalidCountIsRejectedAndUnmountedAssignmentClamps()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScrollFieldState(0));
        var state = new ScrollFieldState(7, 3); state.SelectedOption = 9;
        Assert.Equal(6, state.SelectedOption); state.SelectedOption = -1;
        Assert.Equal(0, state.SelectedOption);
        Assert.True(state.AnimateScrollToOptionAsync(0).Result);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void NavigationBeforeMountUsesPlacedPagesAndSupportsIndependentCancellation(bool animate)
    {
        using var clock = new MotionTestClockScope();
        var state = new ScrollFieldState(7, 3);
        using var cancel = new CancellationTokenSource();
        var cancelled = state.ScrollToOptionAsync(1, cancel.Token);
        var navigation = animate ? state.AnimateScrollToOptionAsync(6) : state.ScrollToOptionAsync(6);
        Assert.False(navigation.IsCompleted);
        Assert.False(state.IsScrollInProgress);
        Assert.Equal(3, state.SelectedOption);
        cancel.Cancel();
        Dispatcher.UIThread.RunJobs();
        Assert.False(cancelled.GetAwaiter().GetResult());
        var field = new ScrollField { Width = 120, Height = 200, State = state };
        var window = Show(field);
        try
        {
            Advance(clock, window, 0, 1000);
            Assert.True(navigation.IsCompletedSuccessfully);
            Assert.True(navigation.Result);
            Assert.Equal(6, state.SelectedOption);
            Assert.Equal(6, state.TargetOption);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void WaitingNavigationFollowsItsStateToTheNextOwner()
    {
        using var clock = new MotionTestClockScope();
        var state = new ScrollFieldState(7);
        var first = new ScrollField { Width = 120, Height = 200, State = state };
        var window = Show(first);
        first.State = new ScrollFieldState(3);
        var pending = state.ScrollToOptionAsync(5);
        Flush(window);
        Assert.False(pending.IsCompleted);
        window.Content = new ScrollField { Width = 120, Height = 200, State = state };
        Flush(window);
        Assert.True(pending.IsCompletedSuccessfully);
        Assert.True(pending.Result);
        Assert.Equal(5, state.SelectedOption);
        window.Close();
    }
    [AvaloniaFact]
    public void KeyboardUsesTargetPageAndWrapsWhileRetainingFocus()
    {
        using var clock = new MotionTestClockScope();
        var state = new ScrollFieldState(4, 3);
        var field = new ScrollField { State = state, Width = 100, Height = 200 };
        var window = Show(field); clock.SendFrame(TimeSpan.Zero); field.Focus();
        window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null); window.KeyRelease(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
        Assert.Equal(0, state.TargetOption);
        window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null); window.KeyRelease(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
        Assert.Equal(1, state.TargetOption);
        Advance(clock, window, 0, 800);
        Assert.Equal(1, state.SelectedOption); Assert.False(state.IsScrollInProgress); Assert.True(field.IsFocused);
        window.Close();
    }
    [AvaloniaFact]
    public void AnimatedPageSelectionJoinsTheFrameThatCrossedTheMidpoint()
    {
        using var clock = new MotionTestClockScope();
        var state = new ScrollFieldState(12, 10);
        var field = new ScrollField { State = state, Width = 100, Height = 120 };
        var window = Show(field);
        try
        {
            clock.SendFrame(TimeSpan.Zero);
            var target = field.GetVisualDescendants().OfType<ScrollFieldNumber>().Single(n => n.Index == 11);
            _ = state.AnimateScrollToOptionAsync(11);
            Advance(clock, window, 0, 64);
            Assert.True(target.IsSelected);
            Assert.Equal(45, target.FontSize);
            Advance(clock, window, 64, 80);
            Assert.Equal(45, target.FontSize);
            Advance(clock, window, 80, 96);
            // Fixed Core time-scroll-input.key.12h.rtl selects at 64ms and
            // paints its first non-initial typography sample at 96ms.
            Assert.InRange(target.FontSize, 45.01, 56.99);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProgrammaticAnimationExposesTargetAndCanBeReversed(bool rebuild)
    {
        using var clock = new MotionTestClockScope();
        var state = new ScrollFieldState(60, 20);
        var field = new ScrollField { State = state, Width = 120, Height = 200 };
        var window = Show(field); clock.SendFrame(TimeSpan.Zero);
        var first = state.AnimateScrollToOptionAsync(21);
        Assert.Equal(21, state.TargetOption); Assert.True(state.IsScrollInProgress);
        Advance(clock, window, 0, 64);
        if (rebuild) await AnimationScope.Get(field).Diagnostics.EndAsync();
        Assert.True(state.IsScrollInProgress);
        var second = state.AnimateScrollToOptionAsync(19);
        Assert.True(first.IsCompletedSuccessfully);
        Advance(clock, window, 64, 864);
        Assert.True(second.IsCompletedSuccessfully); Assert.Equal(19, state.SelectedOption);
        window.Close();
    }
    [AvaloniaFact]
    public void FarJumpRealizesOnlyTheDestinationViewportAndCancellationRetainsPosition()
    {
        using var clock = new MotionTestClockScope();
        var state = new ScrollFieldState(1000);
        var field = new ScrollField { State = state, Width = 120, Height = 200 };
        var window = Show(field); clock.SendFrame(TimeSpan.Zero);
        using var cancel = new CancellationTokenSource();
        var task = state.AnimateScrollToOptionAsync(900, cancel.Token); Flush(window);
        Assert.InRange(state.SelectedOption, 895, 899);
        Assert.Equal(5, field.GetVisualDescendants().OfType<ScrollFieldNumber>().Count());
        Advance(clock, window, 0, 64); cancel.Cancel(); Dispatcher.UIThread.RunJobs();
        Assert.True(task.IsCompletedSuccessfully); Assert.False(state.IsScrollInProgress);
        var option = state.SelectedOption;
        Advance(clock, window, 64, 864); Assert.Equal(option, state.SelectedOption);
        window.Close();
    }
    [AvaloniaFact]
    public void TemplateKeepsPageDataAndUsesOriginalCycleOnClick()
    {
        using var clock = new MotionTestClockScope();
        var state = new ScrollFieldState(4, 3);
        var field = new ScrollField { State = state, Width = 120, Height = 200,
            ItemTemplate = new FuncDataTemplate<ScrollFieldItem>((item, _) => new Border { Width = 32, Height = 24, Background = Brushes.Red }) };
        var window = Show(field); clock.SendFrame(TimeSpan.Zero);
        var panel = field.GetVisualDescendants().OfType<ScrollFieldPanel>().Single();
        var following = panel.Children.Cast<ClickableSurface>().Single(v => ((ScrollFieldItem)v.Content!).Index == 0);
        ControlAutomationPeer.CreatePeerForElement(following)!.GetProvider<IInvokeProvider>()!.Invoke();
        Assert.Equal(0, state.TargetOption);
        // Clicks call animateScrollToOption(0), so the preceding cycle start is targeted.
        Assert.True(state.TargetPage < state.CurrentPage);
        Advance(clock, window, 0, 800); Assert.Equal(0, state.SelectedOption);
        window.Close();
    }
    [AvaloniaFact]
    public void OversizedContentOverlapsWithoutGrowingThePageAndKeepsItsEnabledState()
    {
        using var clock = new MotionTestClockScope();
        var field = new ScrollField {
            State = new(7, 3), Width = 120, Height = 120,
            ItemTemplate = new FuncDataTemplate<ScrollFieldItem>((item, _) =>
                new Border { Width = 32, Height = 72, Tag = item, Background = Brushes.Red })
        };
        var window = Show(field);
        try
        {
            var selected = field.GetVisualDescendants().OfType<Border>()
                .Single(b => b.Tag is ScrollFieldItem { IsSelected: true });
            var item = (ScrollFieldItem)selected.Tag!;
            var page = selected.GetVisualAncestors().OfType<ScrollFieldPage>().Single();
            Assert.Equal(52, page.Bounds.Height);
            Assert.Equal(72, selected.Bounds.Height);
            Assert.Equal(-10, selected.TranslatePoint(default, page)!.Value.Y);
            Assert.True(item.IsEnabled);
            field.IsEnabled = false; Flush(window);
            Assert.False(item.IsEnabled);
            Assert.False(page.IsEffectivelyEnabled);
            Assert.Same(item, page.Content);
            Assert.False(field.Focus());
            field.State.SelectedOption = 4; Flush(window);
            Assert.False(item.IsSelected);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void DisabledPaletteAppliesThroughAnAncestorAndProgrammaticNavigationStillWorks()
    {
        using var clock = new MotionTestClockScope();
        var field = new ScrollField { State = new(7, 3), Width = 120, Height = 120 };
        var wrapper = new Border { Child = field };
        var window = Show(wrapper);
        try
        {
            clock.SendFrame(TimeSpan.Zero);
            field.Resources[MaterialTokens.Sys.Color.OnSurface] = Color.FromArgb(20, 33, 44, 55);
            field.Resources[MaterialTokens.Sys.Color.SurfaceContainerLowest] = Color.FromArgb(100, 22, 55, 66);
            Flush(window);
            Assert.Equal(Color.FromArgb(97, 33, 44, 55), field.DisabledSelectedContentColor);
            Assert.Equal(field.DisabledSelectedContentColor, field.DisabledUnselectedContentColor);
            Assert.Equal(Color.FromArgb(97, 22, 55, 66), Assert.IsAssignableFrom<ISolidColorBrush>(field.DisabledBackground).Color);
            field.DisabledBackground = Brushes.Black;
            field.DisabledSelectedContentColor = Colors.Magenta;
            field.DisabledUnselectedContentColor = Colors.Red;
            wrapper.IsEnabled = false; Flush(window);
            var background = field.GetVisualDescendants().OfType<Border>().Single(x => x.Name == "PART_Background");
            Assert.Same(Brushes.Black, background.Background);
            field.State.SelectedOption = 4; Flush(window);
            Advance(clock, window, 0, 800);
            foreach (var number in field.GetVisualDescendants().OfType<ScrollFieldNumber>())
                Assert.Equal(number.Index == 4 ? Colors.Magenta : Colors.Red,
                    Assert.IsAssignableFrom<ISolidColorBrush>(number.Foreground).Color);
            wrapper.IsEnabled = true; Flush(window);
            Assert.Same(field.Background, background.Background);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ClickOverAnOverflowingDigitSelectsThePageUnderThePointer()
    {
        using var clock = new MotionTestClockScope();
        var field = new ScrollField { State = new(7, 3), Width = 120, Height = 120 };
        var window = Show(field);
        try
        {
            clock.SendFrame(TimeSpan.Zero);
            using (window.CaptureRenderedFrame()) { }
            var selected = field.GetVisualDescendants().OfType<ScrollFieldNumber>().Single(x => x.IsSelected);
            var point = new Point(60, 32);
            Assert.True(selected.TranslatePoint(default, window)!.Value.Y < point.Y);
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Advance(clock, window, 0, 800);
            Assert.Equal(2, field.State.SelectedOption);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(NavigationMethod.Pointer, false)]
    [InlineData(NavigationMethod.Tab, true)]
    public void FocusOpacityIsRectangularAndFilteredByDesktopInputMode(NavigationMethod navigation, bool visible)
    {
        using var clock = new MotionTestClockScope();
        var field = new ScrollField { State = new(7, 3), Width = 120, Height = 120, InteractionSource = new() };
        var events = new List<MaterialInteractionEvent>();
        field.InteractionSource.Interaction += events.Add;
        var window = Show(field);
        try
        {
            clock.SendFrame(TimeSpan.Zero);
            field.Focus(navigation);
            Advance(clock, window, 0, 480);
            var surface = field.GetVisualDescendants().OfType<MaterialSurface>().Single(x => x.Name == "PART_Indication");
            Assert.IsType<MaterialInteractionEvent.Focus>(Assert.Single(events));
            Assert.Equal(default, surface.CornerRadius);
            Assert.Equal(visible, MaterialInteraction.GetOrCreate(field).StateLayerOpacity > 0);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void KeyboardFocusDrawsTheFieldRingWithoutSharingPagePresses()
    {
        using var clock = new MotionTestClockScope();
        var field = new ScrollField { State = new(7, 3), Width = 120, Height = 120, InteractionSource = new() };
        MaterialInteraction.SetFocusFeedback(field, FocusFeedback.InsetRing);
        var events = new List<MaterialInteractionEvent>();
        field.InteractionSource.Interaction += events.Add;
        var window = Show(field);
        try
        {
            clock.SendFrame(TimeSpan.Zero);
            var surface = field.GetVisualDescendants().OfType<MaterialSurface>().Single(x => x.Name == "PART_Indication");
            var ring = surface.GetVisualDescendants().OfType<InsetFocusRingPresenter>().Single();
            field.Focus(NavigationMethod.Tab);
            Advance(clock, window, 0, 800);
            Assert.Equal(1f, ring.Progress);
            Assert.Equal(field.CornerRadius, ring.Corners);
            field.CornerRadius = new CornerRadius(5, 8, 10, 12);
            Flush(window);
            Assert.Equal(field.CornerRadius, ring.Corners);
            Assert.Equal(default, surface.CornerRadius);
            Assert.IsType<MaterialInteractionEvent.Focus>(Assert.Single(events));
            field.IsEnabled = false;
            Advance(clock, window, 800, 1600);
            Assert.Equal(0f, ring.Progress);
            Assert.IsType<MaterialInteractionEvent.Unfocus>(events[1]);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void NestedTemplateButtonDoesNotAlsoSelectItsPage()
    {
        using var clock = new MotionTestClockScope();
        var clicks = 0;
        var field = new ScrollField { State = new(7, 3), Width = 120, Height = 200,
            ItemTemplate = new FuncDataTemplate<ScrollFieldItem>((item, _) =>
            {
                var button = new Button { Content = item!.Index, Width = 32, Height = 24, Tag = item.Index };
                button.Click += (_, _) => clicks++;
                return button;
            }) };
        var window = Show(field); clock.SendFrame(TimeSpan.Zero);
        var button = field.GetVisualDescendants().OfType<Button>().Single(b => b.Tag is 4);
        ControlAutomationPeer.CreatePeerForElement(button)!.GetProvider<IInvokeProvider>()!.Invoke();
        Assert.Equal(1, clicks); Assert.Equal(3, field.State.TargetOption); Assert.False(field.State.IsScrollInProgress);
        window.Close();
    }

    [AvaloniaFact]
    public void AutomationExposesVirtualPageRangeAndTargetDescriptionWithoutChildNodes()
    {
        using var clock = new MotionTestClockScope();
        var field = new ScrollField { State = new(4, 3), Width = 120, Height = 200, OptionDescription = index => $"Option {index}" };
        AutomationProperties.SetName(field, "Unit");
        var window = Show(field); clock.SendFrame(TimeSpan.Zero);
        var peer = ControlAutomationPeer.CreatePeerForElement(field)!;
        var range = peer.GetProvider<IRangeValueProvider>()!;
        Assert.Equal(99999, range.Maximum); Assert.Equal(0, range.Minimum);
        Assert.Empty(peer.GetChildren()!); Assert.Equal("Option 3", peer.GetItemStatus());
        range.SetValue(range.Value + 1);
        Assert.Equal("Option 0", peer.GetItemStatus());
        Advance(clock, window, 0, 800); Assert.Equal(0, field.State.SelectedOption);
        window.Close();
    }
    [AvaloniaFact]
    public void ReplacementWhileDetachedRebuildsOptionsEvenAtTheSameVirtualPage()
    {
        using var clock = new MotionTestClockScope();
        var first = new ScrollFieldState(4, 0);
        var next = new ScrollFieldState(3, 2);
        Assert.Equal(first.CurrentPage, next.CurrentPage);
        var field = new ScrollField { State = first, Width = 120, Height = 160 };
        var window = Show(field);
        try
        {
            clock.SendFrame(TimeSpan.Zero);
            window.Content = null;
            field.State = next;
            window.Content = field;
            Flush(window);

            var panel = field.GetVisualDescendants().OfType<ScrollFieldPanel>().Single();
            var pages = panel.Children.Cast<ClickableSurface>().ToArray();
            Assert.Equal(2, pages.Select(p => (ScrollFieldNumber)p.Content!).Single(n => n.IsSelected).Index);
            // The 52 DIP page can show the same option in two cycles. Both map to the current one.
            var following = pages.First(p => ((ScrollFieldNumber)p.Content!).Index == 0);
            ControlAutomationPeer.CreatePeerForElement(following)!.GetProvider<IInvokeProvider>()!.Invoke();
            Assert.Equal(next.CurrentPage - 2, next.TargetPage);
            Advance(clock, window, 0, 800);
            Assert.Equal(0, next.SelectedOption);
            Assert.Equal(0, first.SelectedOption);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task StateReplacedFromScrollStart_AbandonsOnlyTheOriginalRequest()
    {
        using var clock = new MotionTestClockScope();
        var old = new ScrollFieldState(60, 20);
        var current = new ScrollFieldState(5, 2);
        var field = new ScrollField { State = old, Width = 120, Height = 200 };
        var window = Show(field);
        old.PropertyChanged += (_, e) =>
        {
            if (e.Property == ScrollFieldState.IsScrollInProgressProperty && old.IsScrollInProgress)
                field.State = current;
        };
        var interrupted = old.AnimateScrollToOptionAsync(21);
        Flush(window);
        Assert.True(interrupted.IsCompleted);
        Assert.False(await interrupted);
        Assert.False(old.IsScrollInProgress);
        Assert.Equal(20, old.SelectedOption);
        var next = current.AnimateScrollToOptionAsync(3);
        Advance(clock, window, 0, 864);
        Assert.True(next.IsCompleted);
        Assert.True(await next);
        Assert.Equal(3, current.SelectedOption);
        Assert.Null(window.MotionRoot.Diagnostics.LastError);
        window.Close();
    }

    [AvaloniaFact]
    public void StateReplacementAndDetachCancelOnlyOwnedAnimation()
    {
        using var clock = new MotionTestClockScope();
        var old = new ScrollFieldState(60, 20);
        var field = new ScrollField { State = old, Width = 120, Height = 200 };
        var window = Show(field); clock.SendFrame(TimeSpan.Zero);
        var task = old.AnimateScrollToOptionAsync(25); Advance(clock, window, 0, 48);
        field.State = new(5, 2); Flush(window);
        Assert.True(task.IsCompletedSuccessfully); Assert.Equal(2, field.State.SelectedOption);
        var next = field.State.AnimateScrollToOptionAsync(3); Advance(clock, window, 48, 96);
        window.Content = null; Flush(window);
        Assert.True(next.IsCompletedSuccessfully); Assert.False(field.State.IsScrollInProgress);
        window.Content = field; Flush(window); field.State.SelectedOption = 4; Flush(window);
        Assert.Equal(4, field.State.SelectedOption);
        window.Close();
    }
    [AvaloniaFact]
    public void TouchDragAppliesSlopAndCaptureCancellationSettlesWithoutChangingFocusSource()
    {
        using var clock = new MotionTestClockScope();
        var state = new ScrollFieldState(7, 3);
        var source = new MaterialInteractionSource(); var events = new List<MaterialInteractionEvent>(); source.Interaction += events.Add;
        var field = new ScrollField { State = state, Width = 120, Height = 200, InteractionSource = source };
        var window = Show(field); clock.SendFrame(TimeSpan.Zero);
        using (window.CaptureRenderedFrame()) { }
        using var touch = new HeadlessTouchInput(window);
        void Send(RawPointerEventType type, ulong time, double y)
        {
            touch.Send(time, type, new Point(60, y));
            Flush(window);
        }
        Send(RawPointerEventType.TouchBegin, 1000, 100);
        Send(RawPointerEventType.TouchUpdate, 1016, 90);
        Assert.False(state.IsScrollInProgress); Assert.Equal(0, state.OffsetFraction);
        Send(RawPointerEventType.TouchUpdate, 1024, 82);
        Assert.True(state.IsScrollInProgress); Assert.Equal(0, state.OffsetFraction);
        Send(RawPointerEventType.TouchUpdate, 1032, 60);
        Assert.True(state.IsScrollInProgress);
        Assert.Equal(22f / state.PageSize, state.OffsetFraction);
        Assert.False(state.AnimateScrollToOptionAsync(5).GetAwaiter().GetResult());
        Assert.False(state.ScrollToOptionAsync(5).GetAwaiter().GetResult());
        Assert.True(state.IsScrollInProgress); // Default mutations cannot cancel UserInput.
        state.SelectedOption = 0;
        Send(RawPointerEventType.TouchUpdate, 1040, 50);
        Assert.True(state.IsScrollInProgress); Assert.Equal(0, state.SelectedOption);
        Assert.Equal(10f / state.PageSize, state.OffsetFraction);
        Send(RawPointerEventType.TouchCancel, 1048, 60);
        Advance(clock, window, 0, 800);
        Assert.False(state.IsScrollInProgress); Assert.Equal(0, state.OffsetFraction);
        Assert.DoesNotContain(events, e => e is MaterialInteractionEvent.DragStart);
        // Applications may navigate away in response to the first scrolling notification.
        IPointer? pointer = null;
        field.AddHandler(InputElement.PointerPressedEvent, (_, e) => pointer = e.Pointer,
            Avalonia.Interactivity.RoutingStrategies.Tunnel);
        state.PropertyChanged += (_, e) =>
        {
            if (e.Property == ScrollFieldState.IsScrollInProgressProperty && state.IsScrollInProgress)
                window.Content = null;
        };
        Send(RawPointerEventType.TouchBegin, 2000, 100);
        Send(RawPointerEventType.TouchUpdate, 2016, 60);
        Assert.NotNull(pointer); Assert.NotSame(field, pointer.Captured);
        Assert.False(state.IsScrollInProgress); Assert.Equal(0, state.OffsetFraction);
        window.Close();
    }

    [AvaloniaFact]
    public void PendingPanDeltasCannotReachTheReplacementFieldState()
    {
        using var clock = new MotionTestClockScope();
        var old = new ScrollFieldState(60, 12);
        var field = new ScrollField { State = old, Width = 120, Height = 200 };
        var window = Show(field);
        try
        {
            clock.SendFrame(TimeSpan.Zero);
            var number = field.GetVisualDescendants().OfType<ScrollFieldNumber>().Single(n => n.IsSelected);
            Assert.True(MaterialScrollInput.RaisePan(number, 7, PanPhase.Begin, new(new(0, 10), 4)));
            Assert.True(MaterialScrollInput.RaisePan(number, 7, PanPhase.Update, new(new(0, 90), 20)));
            var current = field.State = new(7, 2);
            Flush(window);
            Assert.False(MaterialScrollInput.RaisePan(field, 7, PanPhase.End, new(new(0, 80), 36)));
            Advance(clock, window, 0, 320);
            Assert.False(old.IsScrollInProgress);
            Assert.False(current.IsScrollInProgress);
            Assert.Equal(2, current.SelectedOption);
            Assert.Equal(0, current.OffsetFraction);
            Assert.True(MaterialScrollInput.RaisePan(field, 8, PanPhase.Begin, new(new(0, 55), 400)));
            Assert.True(MaterialScrollInput.RaisePan(field, 8, PanPhase.End, new(default, 480)));
            Advance(clock, window, 320, 1120);
            Assert.Equal(3, current.SelectedOption);
            Assert.Equal(0, current.OffsetFraction);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void WheelSmoothsAndSnapsAndStateReplacementCancelsPendingTimeout()
    {
        using var frames = new ManualFrameSource(Dispatcher.UIThread.VerifyAccess);
        var time = new ManualTimeProvider(Dispatcher.UIThread.VerifyAccess);
        var window = new AnimationTestWindow(frames, time) { Width = 300, Height = 260 };
        window.Styles.Add(new MaterialTheme());
        var field = new ScrollField { State = new(60, 12), Width = 120, Height = 200,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        window.Content = field; window.Show(); Flush(window);
        using (window.CaptureRenderedFrame()) { }
        frames.SendFrame(TimeSpan.Zero); Flush(window);
        window.MouseWheel(new Point(60, 100), new Vector(0, -12), RawInputModifiers.None);
        Assert.True(field.State.IsScrollInProgress);
        Assert.False(field.State.AnimateScrollToOptionAsync(20).GetAwaiter().GetResult());
        Assert.InRange(field.State.OffsetFraction * field.State.PageSize, 5.9f, 6.1f);
        AdvanceWheel(100);
        Assert.False(field.State.IsScrollInProgress); Assert.Equal(0, field.State.OffsetFraction);
        Assert.NotEqual(12, field.State.SelectedOption);
        window.MouseWheel(new Point(60, 100), new Vector(0, -.1), RawInputModifiers.None);
        Assert.True(field.State.IsScrollInProgress); Assert.True(time.ActiveTimerCount > 0);
        var old = field.State; field.State = new(5, 2); Flush(window);
        AdvanceWheel(20);
        Assert.False(old.IsScrollInProgress); Assert.Equal(2, field.State.SelectedOption);
        Assert.Equal(0, time.ActiveTimerCount);
        window.MouseWheel(new Point(60, 100), new Vector(0, -.1), RawInputModifiers.None);
        field.State.SelectedOption = 0;
        // Do not flush the canceled receiver before accepting the next wheel event.
        window.MouseWheel(new Point(60, 100), new Vector(0, -12), RawInputModifiers.None);
        AdvanceWheel(100);
        Assert.NotEqual(0, field.State.SelectedOption); Assert.False(field.State.IsScrollInProgress);
        window.Close(); Flush(window);
        void AdvanceWheel(int count)
        {
            for (var i = 0; i < count; i++)
            {
                time.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window);
                frames.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window);
            }
        }
    }

    [AvaloniaFact]
    public void ShrinkingNumberRestoresTheSamePixelsAsItsOriginalFrame()
    {
        using var clock = new MotionTestClockScope();
        var item = new ScrollFieldNumber
        {
            Index = 7, FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            SelectedContentColor = Colors.Black, UnselectedContentColor = Colors.Blue
        };
        var host = new Material3Expressive.Foundation.MaterialCenter
        {
            Width = 200, Height = 120, Child = item
        };
        var window = Show(host);
        try
        {
            window.Width = 200; window.Height = 120; window.SetRenderScaling(4);
            Flush(window);
            clock.SendFrame(TimeSpan.Zero);
            byte[] Capture()
            {
                using var frame = window.CaptureRenderedFrame()!;
                using var pixels = frame.Lock();
                var data = new byte[pixels.RowBytes * pixels.Size.Height];
                System.Runtime.InteropServices.Marshal.Copy(pixels.Address, data, 0, data.Length);
                return data;
            }
            var rest = Capture();
            item.IsSelected = true;
            for (var ms = 16; ms <= 640; ms += 16)
            {
                if (ms == 80) item.IsSelected = false;
                clock.SendFrame(TimeSpan.FromMilliseconds(ms)); Flush(window);
                if (ms == 80) Assert.False(Capture().AsSpan().SequenceEqual(rest));
                else if (ms == 640) Assert.True(Capture().AsSpan().SequenceEqual(rest));
                else window.CaptureRenderedFrame()?.Dispose();
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void MovingANumberKeepsColorAndTypographyTogetherAndRestoresTheBaseInk()
    {
        using var clock = new MotionTestClockScope();
        var number = new ScrollFieldNumber
        {
            Foreground = Brushes.Green,
            SelectedContentColor = Colors.Red,
            UnselectedContentColor = Colors.Blue
        };
        var window = clock.ShowAfterMove(number);
        try
        {
            Assert.Equal(Colors.Blue, Assert.IsAssignableFrom<ISolidColorBrush>(number.Foreground).Color);
            number.IsSelected = true;
            for (var i = 0; i < 4; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.True(number.FontSize > 45);
            Assert.NotEqual(Colors.Blue, Assert.IsAssignableFrom<ISolidColorBrush>(number.Foreground).Color);
            clock.AdvanceBy(TimeSpan.FromSeconds(1));
            Assert.Equal(Colors.Red, Assert.IsAssignableFrom<ISolidColorBrush>(number.Foreground).Color);
            window.Content = null;
            Assert.Same(Brushes.Green, number.Foreground);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void NumberItemLocalizesDigitsAndReversesItsSelectionAnimation()
    {
        using var clock = new MotionTestClockScope();
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ar-EG");
            var number = new ScrollFieldNumber { Index = 7, SelectedContentColor = Colors.Red, UnselectedContentColor = Colors.Blue };
            var window = Show(number); clock.SendFrame(TimeSpan.Zero);
            Assert.Equal("٠٧", number.Text); Assert.Equal(45, number.FontSize);
            Assert.Equal(FontWeight.Normal, number.FontWeight);
            var weights = new List<FontWeight>();
            number.PropertyChanged += (_, change) =>
            {
                if (change.Property == TextBlock.FontWeightProperty)
                    weights.Add(number.FontWeight);
            };
            number.IsSelected = true;
            Assert.Equal(FontWeight.Normal, number.FontWeight);
            Advance(clock, window, 0, 64);
            Assert.True(number.FontSize > 45);
            number.IsSelected = false;
            Advance(clock, window, 64, 80);
            // Fixed Core scroll-field-number.dynamic.ar-eg.reverse at 48, 64 and 80 ms.
            Assert.Equal([408, 428, 450], weights.Select(weight => (int)weight));
            Advance(clock, window, 80, 160);
            Assert.Equal((FontWeight)415, number.FontWeight);
            Advance(clock, window, 160, 880);
            Assert.Equal(FontWeight.Normal, number.FontWeight);
            Assert.All(weights, weight => Assert.InRange((int)weight, 400, 500));
            Assert.Equal(45, number.FontSize); Assert.Equal(Colors.Blue, ((ISolidColorBrush)number.Foreground!).Color);
            number.Index = 2026; Assert.Equal("٢٠٢٦", number.Text);
            window.Content = null; Flush(window); number.IsSelected = true;
            window.Content = number; Flush(window); Assert.Equal(57, number.FontSize);
            Assert.Equal(FontWeight.Medium, number.FontWeight);
            window.Close();
        }
        finally { CultureInfo.CurrentCulture = previous; }
    }

    [Fact]
    public void DifferentialVelocityUsesImpulseAndDiscardsOldGestureHistory()
    {
        var tracker = new DifferentialVelocityTracker();
        tracker.Add(1000, 10); Assert.Equal(0, tracker.Calculate());
        tracker.Add(1010, 10); Assert.Equal(1000, tracker.Calculate(), 3);
        tracker.Add(1020, 10); Assert.Equal(1000, tracker.Calculate(), 3);
        tracker.Add(1200, -10); Assert.Equal(0, tracker.Calculate());
        tracker.Add(1210, -10); Assert.Equal(-1000, tracker.Calculate(), 3);
    }

    [AvaloniaFact]
    public void FocusSourceReplacementEndsTheOldFocusAndWaitsForRealRefocus()
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource();
        var replacement = new MaterialInteractionSource();
        var before = new List<MaterialInteractionEvent>();
        var after = new List<MaterialInteractionEvent>();
        source.Interaction += before.Add;
        replacement.Interaction += after.Add;
        var field = new ScrollField { State = new(5, 2), Width = 120, Height = 120, InteractionSource = source };
        MaterialInteraction.SetFocusFeedback(field, FocusFeedback.InsetRing);
        var next = new Button();
        var window = Show(new StackPanel { Children = { field, next } });
        try
        {
            clock.SendFrame(TimeSpan.Zero);
            field.Focus(NavigationMethod.Tab);
            Advance(clock, window, 0, 800);
            var surface = field.GetVisualDescendants().OfType<MaterialSurface>().Single(x => x.Name == "PART_Indication");
            var ring = surface.GetVisualDescendants().OfType<InsetFocusRingPresenter>().Single();
            Assert.Equal(1f, ring.Progress);
            field.InteractionSource = replacement;
            Advance(clock, window, 800, 1600);
            Assert.True(field.IsFocused);
            var focus = Assert.IsType<MaterialInteractionEvent.Focus>(before[0]);
            Assert.Same(focus, Assert.IsType<MaterialInteractionEvent.Unfocus>(before[1]).Start);
            Assert.Empty(after);
            Assert.Equal(0f, ring.Progress);
            next.Focus(NavigationMethod.Tab);
            Assert.Empty(after);
            field.Focus(NavigationMethod.Tab);
            Advance(clock, window, 1600, 2400);
            Assert.Equal(1f, ring.Progress);
            var second = Assert.IsType<MaterialInteractionEvent.Focus>(Assert.Single(after));
            next.Focus(NavigationMethod.Tab);
            Assert.Same(second, Assert.IsType<MaterialInteractionEvent.Unfocus>(after[1]).Start);
            Assert.Equal(2, field.State.SelectedOption);
        }
        finally { window.Close(); }
    }
    private static MotionTestWindow Show(Control field)
    {
        var window = new MotionTestWindow { Width = 400, Height = 300 };
        window.Styles.Add(new Avalonia.Themes.Fluent.FluentTheme());
        window.Styles.Add(new MaterialTheme());
        field.HorizontalAlignment = HorizontalAlignment.Left; field.VerticalAlignment = VerticalAlignment.Top;
        window.Content = field; window.Show(); Flush(window); return window;
    }
    private static void Flush(Window window) { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
    private static void Advance(MotionTestClockScope clock, Window window, int from, int to)
    {
        for (var time = from + 16; time <= to; time += 16) { clock.SendFrame(TimeSpan.FromMilliseconds(time)); Flush(window); }
    }
}
