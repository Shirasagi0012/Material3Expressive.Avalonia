using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;
using Xunit;

namespace Material3Expressive.Tests;

public class RangeSliderInteractionTests
{
    [Fact]
    public void ThumbDoesNotRetainDropTargetsOrHoverAsActiveStarts()
    {
        var starts = new List<MaterialInteractionEvent>();
        var drag = new MaterialInteractionEvent.DragStart();
        var drop = new MaterialInteractionEvent.DragAndDropEnter();
        SliderInteraction.Update(starts, drag);
        SliderInteraction.Update(starts, new MaterialInteractionEvent.HoverEnter());
        SliderInteraction.Update(starts, drop);
        Assert.Same(drag, Assert.Single(starts));
        Assert.Equal(InteractionState.Dragged, SliderInteraction.Update(starts, new MaterialInteractionEvent.DragAndDropExit(drop)));
        SliderInteraction.Update(starts, new MaterialInteractionEvent.DragStop(drag));
        Assert.Empty(starts);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DragEndingWithMissingMouseMoveAppliesDisplacementOnce(bool explicitMove)
    {
        using var clock = new MotionTestClockScope();
        var state = new RangeSliderState(.25f, .75f);
        var slider = new RangeSlider { Width = 280, State = state };
        var window = DialogTests.Show(new StackPanel { Children = { slider } });
        try
        {
            var finished = 0;
            state.OnValueChangeFinished = () => finished++;
            var presenter = slider.StartPresenter!;
            var origin = presenter.TranslatePoint(new Point(presenter.Bounds.Width / 2, presenter.Bounds.Height / 2), window)!.Value;
            window.MouseDown(origin, MouseButton.Left);
            window.MouseMove(origin + new Vector(60, 0));
            Assert.True(state.ActiveRangeStart > .4f);
            if (explicitMove) window.MouseMove(origin);
            window.MouseUp(origin, MouseButton.Left);
            Assert.Equal(.25f, state.ActiveRangeStart, 2);
            Assert.Equal(.75f, state.ActiveRangeEnd);
            Assert.Equal(1, finished);
            Assert.False(state.IsDragging);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(1, 17)]
    [InlineData(1, 18)]
    [InlineData(4, 17)]
    [InlineData(4, 18)]
    public void TouchDrag_UsesBothThumbDistancesAndConsumesFirstMoveInsideHorizontalScroll(double scale, int gap)
    {
        using var clock = new MotionTestClockScope();
        var startEvents = new List<MaterialInteractionEvent>();
        var endEvents = new List<MaterialInteractionEvent>();
        var slider = new RangeSlider
        {
            Width = 260, RangeStart = .5f - gap / 256f, RangeEnd = .5f,
            StartThumbInteractionSource = new(), EndThumbInteractionSource = new()
        };
        slider.StartThumbInteractionSource.Interaction += startEvents.Add;
        slider.EndThumbInteractionSource.Interaction += endEvents.Add;
        var viewer = new ScrollViewer
        {
            Width = 260, Height = 48, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { slider, new Border { Width = 400 } } }
        };
        var window = DialogTests.Show(viewer);
        try
        {
            window.SetRenderScaling(scale);
            Flush(window);
            using (window.CaptureRenderedFrame()) { }
            Assert.True(viewer.Extent.Width > viewer.Viewport.Width);
            var origin = slider.TranslatePoint(new Point(130, 24), window)!.Value;
            using var touch = window.TouchBegin(origin);
            window.TouchMove(touch, origin - new Vector(96, 0));
            window.TouchMove(touch, origin - new Vector(118, 0));
            window.TouchEnd(touch, origin - new Vector(118, 0));
            Flush(window);
            using (window.CaptureRenderedFrame()) { }
            Assert.Equal(0, viewer.Offset.X);
            var press = Assert.Single(endEvents.OfType<MaterialInteractionEvent.Press>());
            Assert.Same(press, Assert.Single(endEvents.OfType<MaterialInteractionEvent.CancelPress>()).Start);
            var dragEvents = gap < 18 ? startEvents : endEvents;
            var drag = Assert.Single(dragEvents.OfType<MaterialInteractionEvent.DragStart>());
            Assert.Same(drag, Assert.Single(dragEvents.OfType<MaterialInteractionEvent.DragStop>()).Start);
            Assert.Equal(gap < 18 ? new SliderRange(10f / 256, .5f) : new SliderRange(110f / 256, 110f / 256),
                slider.ActualState.Save());
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void PressDragRelease_IsPairedAndAssignedToTheSelectedEnd(bool start)
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource(); var events = new List<MaterialInteractionEvent>();
        source.Interaction += events.Add;
        var slider = new RangeSlider { Width = 280, RangeStart = .25f, RangeEnd = .75f,
            StartThumbInteractionSource = start ? source : new(), EndThumbInteractionSource = start ? new() : source };
        var window = DialogTests.Show(new StackPanel { Children = { slider } });
        var presenter = start ? slider.StartPresenter! : slider.EndPresenter!;
        var point = presenter.TranslatePoint(new Point(presenter.Bounds.Width / 2, presenter.Bounds.Height / 2), window)!.Value;
        window.MouseMove(point); window.MouseDown(point, MouseButton.Left); Flush(window);
        var press = Assert.Single(events.OfType<MaterialInteractionEvent.Press>());
        Assert.Equal(InteractionState.Pressed, start ? slider.StartInteraction : slider.EndInteraction);
        var destination = point + new Vector(start ? 24 : -24, 0);
        window.MouseMove(destination); Flush(window);
        var cancel = Assert.Single(events.OfType<MaterialInteractionEvent.CancelPress>());
        var drag = Assert.Single(events.OfType<MaterialInteractionEvent.DragStart>());
        Assert.Same(press, cancel.Start);
        Assert.True(events.IndexOf(cancel) < events.IndexOf(drag));
        Assert.Equal(InteractionState.Dragged, start ? slider.StartInteraction : slider.EndInteraction);
        window.MouseUp(destination, MouseButton.Left); Flush(window);
        Assert.Same(drag, Assert.Single(events.OfType<MaterialInteractionEvent.DragStop>()).Start);
        Assert.Equal(InteractionState.None, slider.StartInteraction | slider.EndInteraction);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData("disable")]
    [InlineData("detach")]
    [InlineData("state")]
    public void ActiveDragIsCancelledOnLifecycleChange(string change)
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource(); var events = new List<MaterialInteractionEvent>();
        source.Interaction += events.Add;
        var slider = new RangeSlider { Width = 280, RangeStart = .25f, RangeEnd = .75f, StartThumbInteractionSource = source };
        var root = new StackPanel { Children = { slider } }; var window = DialogTests.Show(root);
        var point = slider.StartPresenter!.TranslatePoint(new Point(2, 22), window)!.Value;
        window.MouseDown(point, MouseButton.Left); window.MouseMove(point + new Vector(16, 0)); Flush(window);
        var drag = Assert.Single(events.OfType<MaterialInteractionEvent.DragStart>());
        switch (change)
        {
            case "disable": slider.IsEnabled = false; break;
            case "detach": root.Children.Remove(slider); break;
            case "state": slider.State = new(.1f, .9f); break;
        }
        Flush(window);
        Assert.Same(drag, Assert.Single(events.OfType<MaterialInteractionEvent.DragCancel>()).Start);
        Assert.Equal(InteractionState.None, slider.StartInteraction | slider.EndInteraction);
        Assert.False(slider.ActualState.IsDragging);
        window.MouseUp(point, MouseButton.Left); window.Close();
    }

    [AvaloniaFact]
    public void ExternalEventsKeepIdentityAndFocusEndDoesNotClearAnExternalPress()
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource(); var events = new List<MaterialInteractionEvent>(); source.Interaction += events.Add;
        var slider = new RangeSlider { Width = 280, StartThumbInteractionSource = source };
        var other = new Button { Content = "Other" };
        var window = DialogTests.Show(new StackPanel { Children = { slider, other } });
        var first = new MaterialInteractionEvent.Press(default); var second = new MaterialInteractionEvent.Press(default);
        source.Emit(first); source.Emit(second); source.Emit(new MaterialInteractionEvent.Release(new(default)));
        source.Emit(new MaterialInteractionEvent.Release(first));
        slider.StartPresenter!.Focus(NavigationMethod.Tab); Flush(window);
        Assert.Equal(InteractionState.Focused | InteractionState.Pressed, slider.StartInteraction);
        other.Focus(); Flush(window);
        Assert.Equal(InteractionState.Pressed, slider.StartInteraction);
        Assert.Same(Assert.Single(events.OfType<MaterialInteractionEvent.Focus>()), Assert.Single(events.OfType<MaterialInteractionEvent.Unfocus>()).Start);
        source.Emit(new MaterialInteractionEvent.CancelPress(second));
        Assert.Equal(InteractionState.None, slider.StartInteraction);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReentrantSourceReplacementDoesNotRestartTheCancelledGesture(bool duringDrag)
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource(); var replacement = new MaterialInteractionSource();
        var slider = new RangeSlider { Width = 280, RangeStart = .25f, RangeEnd = .75f, StartThumbInteractionSource = source };
        source.Interaction += interaction =>
        {
            if (duringDrag ? interaction is MaterialInteractionEvent.CancelPress : interaction is MaterialInteractionEvent.Press)
                slider.StartThumbInteractionSource = replacement;
        };
        var window = DialogTests.Show(new StackPanel { Children = { slider } });
        var point = slider.StartPresenter!.TranslatePoint(new Point(2, 22), window)!.Value;
        window.MouseDown(point, MouseButton.Left); window.MouseMove(point + new Vector(16, 0)); Flush(window);
        // Like ThumbContent, changing the source keeps events already collected. A callback
        // that replaces the source before our Cancel collector runs leaves its prior Press.
        Assert.Equal(duringDrag ? InteractionState.Pressed : InteractionState.None, slider.StartInteraction | slider.EndInteraction);
        Assert.False(slider.ActualState.IsDragging);
        window.MouseUp(point, MouseButton.Left); window.Close();
    }

    [AvaloniaFact]
    public void SourceReplacementKeepsTheThumbsRememberedInteractionsUntilDetached()
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource(); var events = new List<MaterialInteractionEvent>();
        source.Interaction += events.Add;
        var thumb = new SliderThumb { Width = 4, Height = 44, InteractionSource = source };
        var slider = new RangeSlider { Width = 280, RangeStart = .25f, RangeEnd = .75f,
            StartThumbInteractionSource = source, StartThumb = thumb };
        var root = new StackPanel { Children = { slider } }; var window = DialogTests.Show(root);
        var point = thumb.TranslatePoint(new Point(2, 22), window)!.Value;
        window.MouseDown(point, MouseButton.Left); window.MouseMove(point + new Vector(16, 0)); Flush(window);
        var drag = Assert.Single(events.OfType<MaterialInteractionEvent.DragStart>());
        var replacement = new MaterialInteractionSource();
        slider.StartThumbInteractionSource = replacement; thumb.InteractionSource = replacement;
        Assert.Empty(events.OfType<MaterialInteractionEvent.DragCancel>());
        Assert.False(slider.ActualState.IsDragging);
        Assert.Equal(InteractionState.Dragged, thumb.Interaction);
        replacement.Emit(new MaterialInteractionEvent.DragStop(drag));
        Assert.Equal(InteractionState.None, thumb.Interaction);
        window.MouseUp(point, MouseButton.Left); window.Close();
    }

    [AvaloniaFact]
    public void CustomThumbSourceDrivesLabelAndShrinkingWithoutChangingLayoutSize()
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource();
        var thumb = new SliderThumb { Width = 4, Height = 44, InteractionSource = source };
        var label = new TooltipLabel { InteractionSource = source, Content = thumb,
            Label = new PlainTooltip { Content = new Border { Width = 32, Height = 8 } } };
        var slider = new RangeSlider { Width = 280, RangeStart = .25f, RangeEnd = .75f,
            StartThumbInteractionSource = source, StartThumb = label };
        var window = DialogTests.Show(new StackPanel { Margin = new Thickness(40), Children = { slider } });
        var point = thumb.TranslatePoint(new Point(2, 22), window)!.Value;
        window.MouseMove(point); clock.SendFrame(clock.Now); Flush(window); Assert.True(label.IsPresented);
        window.MouseDown(point, MouseButton.Left); clock.SendFrame(clock.Now); Flush(window);
        Assert.Equal(InteractionState.Pressed, thumb.Interaction);
        Assert.Equal(new Size(4, 44), label.Bounds.Size);
        window.MouseUp(point, MouseButton.Left); window.MouseMove(new Point(2, 2)); clock.SendFrame(clock.Now); Flush(window);
        Assert.False(label.IsPresented); Assert.Equal(InteractionState.None, thumb.Interaction);
        window.Close();
    }

    [AvaloniaFact]
    public void ReleasingAtANewPositionRehitsTheMovedThumbBeforeTheNextLabelComposition()
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource(); var events = new List<MaterialInteractionEvent>();
        source.Interaction += events.Add;
        var thumb = new SliderThumb { Width = 4, Height = 44, InteractionSource = source };
        var label = new TooltipLabel { InteractionSource = source, Content = thumb, Label = new PlainTooltip { Content = "value" } };
        var slider = new RangeSlider { Width = 280, RangeStart = .25f, RangeEnd = .75f,
            StartThumbInteractionSource = source, StartThumb = label };
        var window = DialogTests.Show(new StackPanel { Margin = new Thickness(40), Children = { slider } });
        void Frame() { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
        try
        {
            var point = thumb.TranslatePoint(new Point(2, 22), window)!.Value;
            window.MouseMove(point); Frame();
            Assert.True(label.IsPresented);
            window.MouseDown(point, MouseButton.Left); Frame();
            Assert.False(label.IsPresented);
            var destination = point + new Vector(24, 0);
            window.MouseUp(destination, MouseButton.Left); Flush(window);
            Assert.Single(events.OfType<MaterialInteractionEvent.HoverEnter>());
            Assert.Single(events.OfType<MaterialInteractionEvent.DragStop>());
            Frame();
            Assert.Equal(2, events.OfType<MaterialInteractionEvent.HoverEnter>().Count());
            Assert.False(label.IsPresented);
            Frame();
            Assert.True(label.IsPresented);
            Assert.Equal(destination, thumb.TranslatePoint(new Point(2, 22), window)!.Value);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void RemountedDefaultThumbCollectsOnlyEventsSinceItWasMounted()
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource();
        var slider = new RangeSlider { Width = 280, StartThumbInteractionSource = source };
        var window = DialogTests.Show(new StackPanel { Children = { slider } });
        try
        {
            slider.StartThumb = new Border { Width = 10, Height = 30 }; Flush(window);
            var press = new MaterialInteractionEvent.Press(default);
            source.Emit(press);
            slider.StartThumb = null; Flush(window);
            var thumb = (SliderThumb)slider.StartPresenter!.Child!;
            Assert.Equal(InteractionState.Pressed, slider.StartInteraction);
            Assert.Equal(InteractionState.None, thumb.Interaction);
            var drag = new MaterialInteractionEvent.DragStart();
            source.Emit(drag);
            Assert.Equal(InteractionState.Dragged, thumb.Interaction);
            source.Emit(new MaterialInteractionEvent.DragStop(drag));
            Assert.Equal(InteractionState.Pressed, slider.StartInteraction);
            Assert.Equal(InteractionState.None, thumb.Interaction);
            source.Emit(new MaterialInteractionEvent.Release(press));
            Assert.Equal(InteractionState.None, slider.StartInteraction);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void FocusedSourceCleanupNotifiesImmediatelyAndReleasesThePaintedWidthOneFrameLater(bool custom)
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource(); var events = new List<MaterialInteractionEvent>();
        source.Interaction += events.Add;
        var slider = new RangeSlider { Width = 280, StartThumbInteractionSource = source };
        if (custom) slider.StartThumb = new SliderThumb { Width = 4, Height = 44, InteractionSource = source };
        var window = DialogTests.Show(new StackPanel { Children = { slider } });
        void Frame() { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
        try
        {
            var thumb = (SliderThumb)slider.StartPresenter!.Child!;
            slider.StartPresenter.Focus(NavigationMethod.Tab); Frame();
            var focus = Assert.Single(events.OfType<MaterialInteractionEvent.Focus>());
            var replacement = new MaterialInteractionSource();
            slider.StartThumbInteractionSource = replacement;
            if (custom) thumb.InteractionSource = replacement;
            Assert.Same(focus, Assert.Single(events.OfType<MaterialInteractionEvent.Unfocus>()).Start);
            Assert.Equal(InteractionState.None, slider.StartInteraction);
            Assert.Equal(InteractionState.None, thumb.Interaction);
            Frame();
            Assert.True(thumb.IsShrunk);
            Frame();
            Assert.False(thumb.IsShrunk);
            Assert.True(slider.StartPresenter.IsFocused);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DisablingDuringDragEndsInputImmediatelyButCommitsThumbAndLabelTogether(bool detach)
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource(); var events = new List<MaterialInteractionEvent>();
        source.Interaction += events.Add;
        var thumb = new SliderThumb { Width = 4, Height = 44, InteractionSource = source };
        var label = new TooltipLabel { InteractionSource = source, Content = thumb, Label = new PlainTooltip { Content = "value" } };
        var slider = new RangeSlider { Width = 280, RangeStart = .25f, RangeEnd = .75f,
            StartThumbInteractionSource = source, StartThumb = label };
        var root = new StackPanel { Margin = new Thickness(40), Children = { slider } };
        var window = DialogTests.Show(root);
        void Frame() { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
        try
        {
            var point = thumb.TranslatePoint(new Point(2, 22), window)!.Value;
            var destination = point + new Vector(24, 0);
            window.MouseMove(point); Frame();
            window.MouseDown(point, MouseButton.Left); Frame();
            window.MouseMove(destination); Flush(window); Frame();
            Assert.True(label.IsPresented); Assert.True(thumb.IsShrunk);
            slider.IsEnabled = false;
            Assert.False(slider.ActualState.IsDragging);
            Assert.Same(Assert.Single(events.OfType<MaterialInteractionEvent.DragStart>()),
                Assert.Single(events.OfType<MaterialInteractionEvent.DragCancel>()).Start);
            Frame();
            Assert.True(label.IsPresented); Assert.True(thumb.IsShrunk);
            if (detach)
            {
                root.Children.Remove(slider); Flush(window);
                Assert.False(label.IsPresented); Assert.False(thumb.IsShrunk);
                root.Children.Add(slider);
            }
            Frame();
            Assert.False(label.IsPresented); Assert.False(thumb.IsShrunk);
            window.MouseUp(destination, MouseButton.Left); Frame();
            Assert.False(label.IsPresented);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ThumbHoverRespectsOcclusion_AndDetachDoesNotReplayExternalFeedback()
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource(); var events = new List<MaterialInteractionEvent>();
        source.Interaction += events.Add;
        var thumb = new SliderThumb { Width = 4, Height = 44, InteractionSource = source };
        var cover = new Border { Width = 40, Height = 60, Background = Avalonia.Media.Brushes.Red };
        var root = new Grid { Children = { thumb, cover } };
        var window = DialogTests.Show(root);
        var point = thumb.TranslatePoint(new Point(2, 22), window)!.Value;
        window.MouseMove(point); Flush(window);
        Assert.Empty(events.OfType<MaterialInteractionEvent.HoverEnter>());
        cover.IsVisible = false; window.MouseMove(point + new Vector(0, 1)); Flush(window);
        var hover = Assert.Single(events.OfType<MaterialInteractionEvent.HoverEnter>());
        source.Emit(new MaterialInteractionEvent.Press(default));
        root.Children.Remove(thumb); Flush(window);
        Assert.Same(hover, Assert.Single(events.OfType<MaterialInteractionEvent.HoverExit>()).Start);
        Assert.Equal(InteractionState.None, thumb.Interaction);
        root.Children.Insert(0, thumb); Flush(window);
        Assert.Equal(InteractionState.None, thumb.Interaction);
        window.MouseMove(new Point(1, 1)); window.Close();
    }

    [AvaloniaTheory]
    [InlineData(false)] [InlineData(true)]
    public void ValueCallbackReplacingStateOrSourceDoesNotReviveCancelledDrag(bool replaceState)
    {
        using var clock = new MotionTestClockScope();
        var state = new RangeSliderState(.25f, .75f);
        var slider = new RangeSlider { Width = 280, State = state, StartThumbInteractionSource = new() };
        state.OnValueChange = _ =>
        {
            if (replaceState) slider.State = new(.1f, .9f);
            else slider.StartThumbInteractionSource = new();
        };
        var window = DialogTests.Show(new StackPanel { Children = { slider } });
        var point = slider.StartPresenter!.TranslatePoint(new Point(2, 22), window)!.Value;
        window.MouseDown(point, MouseButton.Left); window.MouseMove(point + new Vector(16, 0)); Flush(window);
        Assert.False(state.IsDragging); Assert.False(slider.ActualState.IsDragging);
        window.MouseUp(point, MouseButton.Left); Flush(window);
        Assert.False(slider.ActualState.IsDragging);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(false)] [InlineData(true)]
    public void ReplacingOneSourceDoesNotDisposeTheOtherThumbsFocus(bool start)
    {
        using var clock = new MotionTestClockScope();
        var startSource = new MaterialInteractionSource(); var endSource = new MaterialInteractionSource();
        var events = new List<MaterialInteractionEvent>();
        (start ? startSource : endSource).Interaction += events.Add;
        var slider = new RangeSlider { Width = 280, StartThumbInteractionSource = startSource, EndThumbInteractionSource = endSource };
        var window = DialogTests.Show(slider);
        (start ? slider.StartPresenter : slider.EndPresenter)!.Focus(NavigationMethod.Tab); Flush(window);
        var focus = Assert.Single(events.OfType<MaterialInteractionEvent.Focus>());
        if (start) slider.EndThumbInteractionSource = new(); else slider.StartThumbInteractionSource = new();
        Assert.Empty(events.OfType<MaterialInteractionEvent.Unfocus>());
        Assert.Equal(InteractionState.Focused, start ? slider.StartInteraction : slider.EndInteraction);
        if (start) slider.StartThumbInteractionSource = new(); else slider.EndThumbInteractionSource = new();
        Assert.Same(focus, Assert.Single(events.OfType<MaterialInteractionEvent.Unfocus>()).Start);
        Assert.Equal(InteractionState.None, slider.StartInteraction | slider.EndInteraction);
        window.Close();
    }

    static void Flush(Window window) { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
}
