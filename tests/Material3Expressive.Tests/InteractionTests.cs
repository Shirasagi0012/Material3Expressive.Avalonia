using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Foundation.Motion;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using Xunit;
using static Material3Expressive.Tests.RenderedPixels;

namespace Material3Expressive.Tests;

/// <summary>
/// The state-layer rule table, ported from the old suite. These are pure functions over the
/// upstream material-ripple StateLayer behavior: which interaction shows, how opaque, how fast.
/// </summary>
public class StateLayerTests
{
    [AvaloniaFact]
    public void OverlappingSourceStarts_RestartTheStateLayerBeforeTheNextInterruption()
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource();
        var card = new Card { IsClickable = true, InteractionSource = source, Content = "Drag" };
        var window = DialogTests.Show(card);
        var controller = MaterialInteraction.GetOrCreate(card);
        try
        {
            var first = new MaterialInteractionEvent.DragStart();
            source.Emit(first);
            clock.SendFrame(TimeSpan.Zero);
            clock.SendFrame(TimeSpan.FromMilliseconds(64));
            Assert.Equal(.16, controller.StateLayerOpacity, 6);
            source.Emit(new MaterialInteractionEvent.DragStart());
            clock.SendFrame(TimeSpan.FromMilliseconds(65));
            source.Emit(new MaterialInteractionEvent.DragStop(first));
            clock.SendFrame(TimeSpan.FromMilliseconds(66));
            source.Emit(new MaterialInteractionEvent.HoverEnter());
            clock.SendFrame(TimeSpan.FromMilliseconds(67));
            // The second start keeps an equal-target animation running. Hover interrupts
            // from its last frame (66ms), matching Ripple.StateLayer's object identity key.
            Assert.Equal(.16 - .08 / 15, controller.StateLayerOpacity, 6);
        }
        finally { window.Close(); }
    }

    [Theory]
    [InlineData(InteractionState.Hovered, InteractionState.Hovered)]
    [InlineData(InteractionState.Hovered | InteractionState.Focused, InteractionState.Focused)]
    [InlineData(InteractionState.Hovered | InteractionState.Focused | InteractionState.Pressed, InteractionState.Pressed)]
    [InlineData(InteractionState.Focused | InteractionState.Dragged, InteractionState.Dragged)]
    [InlineData(InteractionState.None, InteractionState.None)]
    public void OnlyTheTopmostInteraction_IsShown(InteractionState state, InteractionState expected)
    {
        Assert.Equal(expected, StateLayer.Topmost(state));
    }

    [Fact]
    public void TheOpacities_AreTheUpstreamStateTokens()
    {
        Assert.Equal(0.08, StateLayer.Opacity(InteractionState.Hovered));
        Assert.Equal(0.10, StateLayer.Opacity(InteractionState.Focused));
        Assert.Equal(0.10, StateLayer.Opacity(InteractionState.Pressed));
        Assert.Equal(0.16, StateLayer.Opacity(InteractionState.Dragged));
        Assert.Equal(0, StateLayer.Opacity(InteractionState.None));
    }

    [Fact]
    public void TheFades_AreAsymmetricWhereUpstreamMakesThem()
    {
        // Focus arrives slowly and leaves quickly; a drag does the opposite.
        Assert.True(StateLayer.FadeInDuration(InteractionState.Focused)
                    > StateLayer.FadeOutDuration(InteractionState.Focused));
        Assert.True(StateLayer.FadeOutDuration(InteractionState.Dragged)
                    > StateLayer.FadeInDuration(InteractionState.Dragged));

        // Hover is symmetric.
        Assert.Equal(
            StateLayer.FadeInDuration(InteractionState.Hovered),
            StateLayer.FadeOutDuration(InteractionState.Hovered));
    }
}

/// <summary>The 8-bit alpha quantization that mirrors Compose's Color.copy(alpha = ...).</summary>
public class ComposeOpacityTests
{
    [Fact]
    public void Opacity_QuantizesToTheNearestByte()
    {
        Assert.Equal(20 / 255d, MaterialInteractionRendering.ComposeOpacity(0.08), 9);
        Assert.Equal(128 / 255d, MaterialInteractionRendering.ComposeOpacity(0.5), 9);
        Assert.Equal(1d, MaterialInteractionRendering.ComposeOpacity(1));
    }

    [Fact]
    public void Opacity_ClampsOutOfRangeInput()
    {
        Assert.Equal(0, MaterialInteractionRendering.ComposeOpacity(-0.5));
        Assert.Equal(1, MaterialInteractionRendering.ComposeOpacity(1.5));
        Assert.Equal(0, MaterialInteractionRendering.ComposeOpacity(double.NaN));
        Assert.Equal(0, MaterialInteractionRendering.ComposeOpacity(double.PositiveInfinity));
    }
}

/// <summary>
/// The ripple state machine, ported from the old suite: three parallel curves, fade-out gated on
/// release, and the quick-tap alpha snap, driven by the packaged runtime on a manual frame clock.
/// </summary>
public class RippleAnimationTests
{
    [AvaloniaFact]
    public void GeometryAndAlpha_KeepFixedCoreFloatSamples()
    {
        // Fixed Core RippleAnimation, 97x53 DIP at density 4; first animation frame
        // at 16ms, sample at 32ms (ripple.dynamic.hold). These are observed values,
        // not a second local implementation of its easing or geometry algorithm.
        using var clock = new MotionTestClockScope();
        using var ripple = new RippleAnimation(new Point(7.25, 11.5), new Size(97, 53), clock.Scope, true, null, 4);
        ripple.InitializeDrawGeometry(new Size(97, 53));
        clock.Track(ripple.AnimateAsync()); clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        Assert.Equal(0.2133333384990692, ripple.Value);
        Assert.Equal(65.26753234863281, ripple.TargetRadius);
        Assert.Equal(29.542261123657227, ripple.Radius);
        Assert.Equal(new Point(10.183333396911621, 12.566666603088379), ripple.Center);
    }

    [AvaloniaFact]
    public void AQuickTap_CompletesTheWholeFadeInBeforeFadingOut()
    {
        using var clock = new MotionTestClockScope();
        using var ripple = new RippleAnimation(new Point(8, 12), new Size(100, 40), clock.Scope);
        clock.Track(ripple.AnimateAsync());

        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(20));
        Assert.InRange(ripple.Value, 0.26, 0.27);

        ripple.Finish();

        // AndroidX snaps the drawn alpha to one for a release during fade-in, but the underlying
        // radius and centre animations still get their complete 225ms.
        Assert.Equal(1, ripple.Value);
        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(204));
        Assert.Equal(1, ripple.Value);
        Assert.False(ripple.IsComplete);

        // At exactly 225ms the expansion completes; fade-out begins on its next frame.
        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(1));
        Assert.Equal(1, ripple.Value);
        Assert.True(ripple.IsRunning);

        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(75));
        Assert.Equal(0.5, ripple.Value, 6);
        Assert.False(ripple.IsComplete);

        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(75));
        Assert.Equal(0, ripple.Value);
        Assert.True(ripple.IsComplete);
    }

    [AvaloniaFact]
    public void ALongPress_HoldsAtFullExpansionUntilItIsFinished()
    {
        using var clock = new MotionTestClockScope();
        using var ripple = new RippleAnimation(new Point(8, 12), new Size(100, 40), clock.Scope);
        clock.Track(ripple.AnimateAsync());

        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(225));

        Assert.Equal(1, ripple.Value);
        Assert.False(ripple.IsRunning);
        Assert.False(ripple.IsComplete);

        ripple.Finish();
        Assert.True(ripple.IsRunning);

        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(150));
        Assert.True(ripple.IsComplete);
    }

    [AvaloniaFact]
    public void AnUnboundedRipple_IsCentredAndHonoursItsExplicitRadius()
    {
        using var clock = new MotionTestClockScope();
        using var ripple = new RippleAnimation(
            new Point(2, 3),
            new Size(80, 40),
            clock.Scope,
            bounded: false,
            radius: 24);

        clock.Track(ripple.AnimateAsync());
        Assert.False(ripple.IsBounded);
        Assert.Equal(new Point(40, 20), ripple.Center);
        Assert.Equal(24, ripple.TargetRadius);

        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(100));

        Assert.Equal(new Point(40, 20), ripple.Center);
    }

    [AvaloniaFact]
    public void AutomaticTargetRadius_FollowsMaterialThreeRules()
    {
        using var clock = new MotionTestClockScope();
        // The half diagonal of an 80x60 layout is 50.
        using var bounded = new RippleAnimation(new Point(), new Size(80, 60), clock.Scope);
        using var unbounded = new RippleAnimation(new Point(), new Size(80, 60), clock.Scope, bounded: false);

        Assert.Equal(60, bounded.TargetRadius);
        Assert.Equal(50, unbounded.TargetRadius);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void FirstDraw_CapturesResizedLayoutEvenAtZeroAlpha_AndKeepsIt(bool bounded)
    {
        using var clock = new MotionTestClockScope();
        using var ripple = new RippleAnimation(new Point(2, 3), new Size(16, 16), clock.Scope, bounded, 20);
        var drawing = new DrawingGroup();
        using (var context = drawing.Open()) ripple.Draw(context, Brushes.Black, 0.1, new Size(28, 28));
        Assert.Equal(0, ripple.Value);
        Assert.Equal((double)(28f * .3f), ripple.Radius);
        Assert.Equal(bounded ? new Point(2, 3) : new Point(14, 14), ripple.Center);
        Assert.Equal(20, ripple.TargetRadius);
        using (var context = drawing.Open()) ripple.Draw(context, Brushes.Black, 0.1, new Size(24, 24));
        Assert.Equal((double)(28f * .3f), ripple.Radius);
        Assert.Equal(bounded ? new Point(2, 3) : new Point(14, 14), ripple.Center);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void FollowingThePresenterCenter_OnlyAffectsUnboundedDrawing(bool bounded, bool follow)
    {
        using var clock = new MotionTestClockScope();
        using var ripple = new RippleAnimation(new Point(2, 3), new Size(16, 16), clock.Scope, bounded, 20);
        ripple.InitializeDrawGeometry(new Size(16, 16));
        Assert.Equal(4.8, ripple.Radius, 6);
        clock.Track(ripple.AnimateAsync()); clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(225));
        foreach (var size in new[] { 28d, 24d, 16d })
        {
            var drawing = new DrawingGroup();
            using (var context = drawing.Open()) ripple.Draw(context, Brushes.Black, .1, new Size(size, size), follow);
            Assert.Equal(!bounded && follow ? new Point(size / 2, size / 2) : new Point(8, 8), drawing.GetBounds().Center);
            Assert.Equal(20, ripple.Radius); Assert.Equal(20, ripple.TargetRadius);
            Assert.Equal(new Point(8, 8), ripple.Center); // The upstream animation geometry stays frozen.
        }
    }
}

/// <summary>
/// The controller against a real themed Button in a headless window. The test clock scope is
/// entered before ShowWindow so the controller created at template attach runs on manual time;
/// pointer input goes through the headless window's mouse injection.
/// </summary>
public class MaterialInteractionControllerTests
{
    [AvaloniaFact]
    public void TheMostRecentlyEnteredNonPressInteraction_Wins()
    {
        using var clock = new MotionTestClockScope();
        ButtonThemeFixture.ShowWindow(out var button);
        var controller = MaterialInteraction.GetOrCreate(button);

        controller.Set(InteractionState.Hovered, true);
        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        Assert.Equal(0.08, controller.StateLayerOpacity, 6);

        controller.Set(InteractionState.Focused, true);
        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(46));
        Assert.Equal(0.10, controller.StateLayerOpacity, 6);

        // Removing an interaction below the top leaves focus in place.
        controller.Set(InteractionState.Hovered, false);
        Assert.Equal(0.10, controller.StateLayerOpacity, 6);

        // A later hover entry now sits above focus, matching RippleNode's interactions.lastOrNull.
        controller.Set(InteractionState.Hovered, true);
        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        Assert.Equal(0.08, controller.StateLayerOpacity, 6);
    }

    [AvaloniaFact]
    public void PointerHover_FadesTheStateLayerIn()
    {
        using var clock = new MotionTestClockScope();
        var window = ButtonThemeFixture.ShowWindow(out var button);
        var controller = MaterialInteraction.GetOrCreate(button);

        var origin = button.TranslatePoint(default, window)!.Value;
        window.MouseMove(origin + new Point(button.Bounds.Width / 2, button.Bounds.Height / 2),
            RawInputModifiers.None);

        Assert.True(controller.Interaction.HasFlag(InteractionState.Hovered));

        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        Assert.Equal(0.08, controller.StateLayerOpacity, 6);

        window.MouseMove(new Point(1, 1), RawInputModifiers.None);
        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        Assert.Equal(0, controller.StateLayerOpacity, 6);
    }

    [AvaloniaTheory]
    [InlineData("enter")]
    [InlineData("jump")]
    [InlineData("direct")]
    public void PointerPress_RaisesARippleThatReleaseFadesOut(string beforePress)
    {
        using var clock = new MotionTestClockScope();
        var window = ButtonThemeFixture.ShowWindow(out var button);
        var controller = MaterialInteraction.GetOrCreate(button);

        var origin = button.TranslatePoint(default, window)!.Value;
        var point = origin + new Point(12, button.Bounds.Height / 2);

        if (beforePress == "enter") window.MouseMove(point);
        if (beforePress == "jump") window.MouseMove(new Point(1, 1));
        window.MouseDown(point, MouseButton.Left);

        // Core cannot synthesize the initial Move until it has a previous position.
        var hadPosition = beforePress != "direct";
        Assert.Equal(hadPosition, controller.Interaction.HasFlag(InteractionState.Hovered));
        Assert.True(controller.Interaction.HasFlag(InteractionState.Pressed));
        Assert.Equal(1, controller.RippleCount);
        // Core Desktop emits FocusInteraction for pointer focus as well.
        Assert.True(controller.Interaction.HasFlag(InteractionState.Focused));
        Assert.Equal(InteractionState.Pressed, controller.LastInteraction);

        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(225));
        Assert.Equal(1, controller.RippleCount); // held at full expansion while pressed
        Assert.Equal(hadPosition ? .08 : 0, controller.StateLayerOpacity, 6);

        window.MouseUp(point, MouseButton.Left);
        Assert.False(controller.Interaction.HasFlag(InteractionState.Pressed));
        Assert.True(controller.Interaction.HasFlag(InteractionState.Hovered));
        Assert.Equal(hadPosition ? InteractionState.Focused : InteractionState.Hovered, controller.LastInteraction);

        clock.SendFrame(clock.Now);
        // Elevation samples its first value on the frame after the target commits.
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        clock.AdvanceBy(TimeSpan.FromMilliseconds(184));
        Assert.Equal(0, controller.RippleCount);
        // Desktop filters mouse Focus only from the indication source, retaining hover ink.
        Assert.Equal(0.08, controller.StateLayerOpacity, 6);
        Assert.Equal(hadPosition ? 0 : 1, button.GetVisualDescendants().OfType<MaterialSurface>().Single().ShadowElevation);
    }

    [AvaloniaTheory]
    [InlineData("move", true)]
    [InlineData("layout", true)]
    [InlineData("later-layout", true)]
    [InlineData("moved-away", false)]
    [InlineData("outside", false)]
    [InlineData("disable", false)]
    [InlineData("detach", false)]
    public void FirstMousePressRechecksHoverOnlyWhileTheOriginalTargetIsActive(string action, bool hovered)
    {
        using var clock = new MotionTestClockScope();
        var window = ButtonThemeFixture.ShowWindow(out var button);
        try
        {
            var controller = MaterialInteraction.GetOrCreate(button);
            var point = button.TranslatePoint(new Rect(button.Bounds.Size).Center, window)!.Value;
            window.MouseDown(point, MouseButton.Left);
            Assert.False(controller.Interaction.HasFlag(InteractionState.Hovered));
            switch (action)
            {
                case "move": window.MouseMove(point + new Vector(1, 0), RawInputModifiers.LeftMouseButton); break;
                case "layout": button.InvalidateArrange(); break;
                case "later-layout":
                    clock.SendFrame(clock.Now);
                    Assert.False(controller.Interaction.HasFlag(InteractionState.Hovered));
                    button.InvalidateArrange();
                    break;
                case "moved-away": button.Margin = new Thickness(200, 0, 0, 0); break;
                case "outside": window.MouseMove(new Point(1, 1), RawInputModifiers.LeftMouseButton); break;
                case "disable": button.IsEnabled = false; break;
                case "detach": window.Content = null; break;
            }
            window.UpdateLayout();
            if (action == "moved-away")
                Assert.False(new Rect(button.Bounds.Size).Contains(window.TranslatePoint(point, button)!.Value));
            // Only a real Move can enter before the first composition. A later
            // layout already follows that frame and must not wait for another.
            Assert.Equal(action is "move" or "later-layout", controller.Interaction.HasFlag(InteractionState.Hovered));
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.Equal(hovered, controller.Interaction.HasFlag(InteractionState.Hovered));
            window.MouseUp(action == "outside" ? new Point(1, 1) : point, MouseButton.Left);
            Assert.Equal(hovered, controller.Interaction.HasFlag(InteractionState.Hovered));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void KeyboardActivation_StartsARippleAndReleasesIt()
    {
        using var clock = new MotionTestClockScope();
        ButtonThemeFixture.ShowWindow(out var button);
        var controller = MaterialInteraction.GetOrCreate(button);

        button.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = Key.Space,
        });

        Assert.True(controller.Interaction.HasFlag(InteractionState.Pressed));
        Assert.Equal(1, controller.RippleCount);

        button.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyUpEvent,
            Key = Key.Space,
        });

        Assert.False(controller.Interaction.HasFlag(InteractionState.Pressed));
    }

    [AvaloniaFact]
    public void KeyboardFocus_ShowsTheFocusLayer()
    {
        using var clock = new MotionTestClockScope();
        ButtonThemeFixture.ShowWindow(out var button);
        var controller = MaterialInteraction.GetOrCreate(button);

        Assert.True(button.Focus(NavigationMethod.Tab));
        Assert.True(controller.Interaction.HasFlag(InteractionState.Focused));

        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(46));
        Assert.Equal(0.10, controller.StateLayerOpacity, 6);
    }

    [AvaloniaFact]
    public void KeyboardRipple_StartsAtClickableZeroUntilPointerBoundsAreObserved()
    {
        using var clock = new MotionTestClockScope();
        var window = ButtonThemeFixture.ShowWindow(out var button);
        var controller = MaterialInteraction.GetOrCreate(button);
        var surface = button.GetVisualDescendants().OfType<MaterialSurface>().Single();
        button.Focus(NavigationMethod.Tab);
        window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.None, null);
        var ripples = (List<RippleAnimation>)typeof(MaterialInteractionController)
            .GetField("_ripples", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .GetValue(controller)!;
        Assert.Equal(default, Assert.Single(ripples).Center);

        window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.None, null);
        var point = button.TranslatePoint(new Rect(button.Bounds.Size).Center, window)!.Value;
        window.MouseMove(point, RawInputModifiers.None);
        window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.None, null);
        Assert.Equal(new Rect(surface.Bounds.Size).Center, ripples.Last().Center);
        window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.None, null);
    }

    [AvaloniaFact]
    public void KeyboardFocusIndication_RemainsUntilUnfocusAfterMouseInput()
    {
        using var clock = new MotionTestClockScope();
        var window = ButtonThemeFixture.ShowWindow(out var button);
        var controller = MaterialInteraction.GetOrCreate(button);
        var origin = button.TranslatePoint(default, window)!.Value;
        var point = origin + new Point(12, button.Bounds.Height / 2);

        window.MouseMove(point, RawInputModifiers.None);
        Assert.True(button.Focus(NavigationMethod.Tab));
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        window.MouseMove(new Point(1, 1), RawInputModifiers.None);
        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(500));

        Assert.Equal(InteractionState.Focused, controller.LastInteraction);
        Assert.Equal(0.10, controller.StateLayerOpacity, 6);
        window.FocusManager.Focus(null);
        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(100));
        Assert.Equal(0, controller.StateLayerOpacity, 6);
    }

    [AvaloniaFact]
    public void MouseFocusIndication_IsNotSynthesizedWhenKeyboardModeChanges()
    {
        using var clock = new MotionTestClockScope();
        var window = ButtonThemeFixture.ShowWindow(out var button);
        var controller = MaterialInteraction.GetOrCreate(button);
        var origin = button.TranslatePoint(default, window)!.Value;
        var point = origin + new Point(12, button.Bounds.Height / 2);

        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        window.MouseMove(new Point(1, 1), RawInputModifiers.None);
        // A keyboard navigation request which keeps the current focus does not emit Focus.
        Assert.True(button.Focus(NavigationMethod.Tab));
        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(500));

        Assert.Equal(InteractionState.Focused, controller.LastInteraction);
        Assert.Equal(0, controller.StateLayerOpacity, 6);
        window.FocusManager.Focus(null);
        Assert.True(button.Focus(NavigationMethod.Tab));
        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(100));
        Assert.Equal(0.10, controller.StateLayerOpacity, 6);
    }

    [AvaloniaFact]
    public void ProgrammaticFocus_UsesTheWindowsInputMode()
    {
        using var clock = new MotionTestClockScope();
        var window = ButtonThemeFixture.ShowWindow(out var first);
        var second = new Button { Content = "Second" };
        window.Content = null;
        Dispatcher.UIThread.RunJobs();
        window.Content = new StackPanel { Children = { first, second } };
        Dispatcher.UIThread.RunJobs();
        var controller = MaterialInteraction.GetOrCreate(second);

        Assert.True(second.Focus());
        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(100));
        Assert.Equal(0.10, controller.StateLayerOpacity, 6);

        var point = first.TranslatePoint(new Point(12, first.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Assert.True(second.Focus());
        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(500));
        Assert.True(controller.Interaction.HasFlag(InteractionState.Focused));
        Assert.Equal(0, controller.StateLayerOpacity, 6);
    }

    [AvaloniaFact]
    public void ProgrammaticFocus_ShowsTheFocusLayerAndClearsOnDisable()
    {
        using var clock = new MotionTestClockScope();
        ButtonThemeFixture.ShowWindow(out var button);
        var controller = MaterialInteraction.GetOrCreate(button);
        Assert.True(button.Focus());
        Assert.True(controller.Interaction.HasFlag(InteractionState.Focused));
        clock.SendFrame(clock.Now); clock.AdvanceBy(TimeSpan.FromMilliseconds(46));
        Assert.Equal(.10, controller.StateLayerOpacity, 6);
        button.IsEnabled = false;
        Assert.False(controller.Interaction.HasFlag(InteractionState.Focused));
    }

    [AvaloniaFact]
    public void ProgrammaticFocus_AfterPointerInputFiltersIndicationWithoutLosingActualFocus()
    {
        using var clock = new MotionTestClockScope();
        var window = ButtonThemeFixture.ShowWindow(out var button);
        var controller = MaterialInteraction.GetOrCreate(button);
        window.MouseDown(new Point(1, 1), MouseButton.Left);
        window.MouseUp(new Point(1, 1), MouseButton.Left);
        Assert.True(button.Focus());
        Assert.True(controller.Interaction.HasFlag(InteractionState.Focused));
        clock.SendFrame(clock.Now); clock.AdvanceBy(TimeSpan.FromMilliseconds(60));
        Assert.Equal(0, controller.StateLayerOpacity);
        // Changing input mode without a new focus interaction must not synthesize a focus layer.
        window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.None, null);
        clock.SendFrame(clock.Now); clock.AdvanceBy(TimeSpan.FromMilliseconds(60));
        Assert.True(button.IsFocused);
        Assert.Equal(0, controller.StateLayerOpacity);
        window.Close();
    }

    [AvaloniaFact]
    public void ScrollFieldPageMeasuresOnceBeforeTheFirstRippleAndForgetsItOnDetach()
    {
        using var clock = new MotionTestClockScope();
        var page = new ScrollFieldPage { Width = 120, Height = 60, Foreground = Brushes.Black };
        var host = new Grid { Background = Brushes.White, Children = { page } };
        var window = DialogTests.Show(host);
        try
        {
            var controller = MaterialInteraction.GetOrCreate(page);
            var center = new Point(60, 30);
            var sample = page.TranslatePoint(center, window)!.Value;
            int Red()
            {
                using var image = window.CaptureRenderedFrame()!;
                return PixelAt(image, (int)sample.X, (int)sample.Y).R;
            }
            void Tick(int ms = 16) => clock.AdvanceBy(TimeSpan.FromMilliseconds(ms));

            clock.SendFrame(TimeSpan.Zero);
            var rest = Red();
            controller.StartPress(center);
            Tick(); Tick();
            Assert.Equal(rest, Red());
            Tick();
            Assert.True(Red() < rest);
            controller.EndPress(cancelled: true);
            for (var i = 0; i < 32; i++) Tick();
            Assert.Equal(0, controller.RippleCount);

            controller.StartPress(center);
            Tick(); Tick();
            Assert.True(Red() < rest);
            host.Children.Clear();
            Assert.Equal(0, controller.RippleCount);
            host.Children.Add(page);
            window.UpdateLayout();
            controller.StartPress(center);
            controller.EndPress();
            Assert.Equal(rest, Red());
            Tick();
            Assert.True(Red() < rest);
            host.Children.Clear();
            host.Children.Add(page);
            window.UpdateLayout();
            controller.StartPress(center);
            host.Children.Clear();
            Tick();
            Assert.Equal(0, controller.RippleCount);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void Press_PaintsRippleInkOverTheContainer()
    {
        using var clock = new MotionTestClockScope();
        var window = ButtonThemeFixture.ShowWindow(out var button);
        var controller = MaterialInteraction.GetOrCreate(button);

        var origin = button.TranslatePoint(default, window)!.Value;
        // Left of the label glyphs: the ink lightens the filled container, and sampling must not
        // land on the (already content-colored) text.
        var px = (int)(origin.X + 12);
        var py = (int)(origin.Y + button.Bounds.Height / 2);

        using var rest = window.CaptureRenderedFrame()!;
        var restPixel = PixelAt(rest, px, py);

        window.MouseDown(new Point(px, py), MouseButton.Left);
        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(100));

        Assert.Equal(1, controller.RippleCount);

        using var pressed = window.CaptureRenderedFrame()!;
        var pressedPixel = PixelAt(pressed, px, py);

        // Filled button: the ink is the (near-white) content color at pressed opacity 0.10.
        Assert.True(pressedPixel.R > restPixel.R,
            $"expected ripple ink over the container: rest {restPixel} vs pressed {pressedPixel}");
    }

    [AvaloniaFact]
    public void Press_SpringsTheContainerShapeToThePressedToken()
    {
        using var clock = new MotionTestClockScope();
        var window = IconButtonThemeFixture.ShowWindow(out var button, pressedCornerRadius: new CornerRadius(8));
        var container = button.GetVisualDescendants().OfType<MaterialSurface>().First(b => b.Name == "PART_Container");

        // AnimatedShape resolves its initial CircleShape to 50% of the measured short side.
        Assert.Equal(new CornerRadius(20), container.EffectiveCornerRadius);

        var origin = button.TranslatePoint(default, window)!.Value;
        var point = origin + new Point(button.Bounds.Width / 2, button.Bounds.Height / 2);
        window.MouseDown(point, MouseButton.Left);

        // The morph starts at the resolved half-pill (20 on a 40dp button), not the raw 1000.
        Assert.Equal(20, container.EffectiveCornerRadius.TopLeft, 6);

        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        Assert.Equal(20, container.EffectiveCornerRadius.TopLeft, 6); // first animation frame
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        Assert.InRange(container.EffectiveCornerRadius.TopLeft, 8 + 1e-6, 20 - 1e-6);

        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(500));
        Assert.Equal(8, container.EffectiveCornerRadius.TopLeft, 6); // md.comp.icon-button.small.pressed-container-shape = sys.shape.small

        window.MouseUp(point, MouseButton.Left);
        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        clock.AdvanceBy(TimeSpan.FromMilliseconds(500));
        Assert.Equal(20, container.EffectiveCornerRadius.TopLeft, 6);
    }

    [AvaloniaFact]
    public void CompletedShapeMorph_ResolvesFullWhenContainerIsResized()
    {
        using var clock = new MotionTestClockScope();
        var window = IconButtonThemeFixture.ShowWindow(out var button, pressedCornerRadius: new CornerRadius(8));
        var container = button.GetVisualDescendants().OfType<MaterialSurface>().First(b => b.Name == "PART_Container");

        var origin = button.TranslatePoint(default, window)!.Value;
        var point = origin + new Point(button.Bounds.Width / 2, button.Bounds.Height / 2);
        window.MouseDown(point, MouseButton.Left);
        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(500));
        window.MouseUp(point, MouseButton.Left);
        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        clock.AdvanceBy(TimeSpan.FromMilliseconds(500));
        Assert.Equal(20, container.EffectiveCornerRadius.TopLeft, 6);

        button.Width = 56;
        button.Height = 56;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(new Size(56, 56), container.Bounds.Size);
        Assert.Equal(28, container.EffectiveCornerRadius.TopLeft, 6);
    }
}

/// <summary>
/// The press shape-morph, ported from the old AnimatedShape suite with CornerRadius operands.
/// Full percentage endpoints resolve before interpolation; ordinary DIP values remain unclamped
/// until outline creation. Interruption retains the size dependency of percentage corners.
/// </summary>
public class AnimatedCornerRadiusTests
{
    [Fact]
    public void NegativeOvershootCannotLendSpaceToItsOppositeCorner()
    {
        var raw = AnimatedCornerRadius.Lerp(new(120, 16, 88, 8), new(8, 40, 4, 48), 1.125);
        Assert.Equal(new CornerRadius(-6, 43, -6.5, 53), raw);
        Assert.Equal(new CornerRadius(0, 40, 0, 40), CornerShape.Normalize(raw, new Size(104, 40)));
        Assert.Equal(new CornerRadius(0, 43, 0, 53), CornerShape.Normalize(raw, new Size(104, 72)));
    }

    [AvaloniaFact]
    public void DipCorners_AreInterpolatedBeforeOutlineNormalization()
    {
        using var clock = new MotionTestClockScope();
        using var morph = new AnimatedCornerRadius(new CornerRadius(50), Spec, clock.Scope) { Size = new(100, 50) };
        Assert.Equal(new CornerRadius(50), morph.Current);
        clock.Track(morph.AnimateToAsync(new CornerRadius(8)));
        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        var p = (float)morph.Progress;
        Assert.Equal((1f - p) * 50f + p * 8f, morph.Current.TopLeft);
        var halfway = new CornerShape.Blend(new CornerShape.Defined(new(50)), new CornerShape.Defined(new(8)), .5f);
        Assert.Equal(new CornerRadius(25), CornerShape.Normalize(halfway.Resolve(new(100, 50)), new(100, 50)));
    }

    [AvaloniaFact]
    public void ThirdTarget_RetainsPercentageCornersWhenSizeChanges()
    {
        using var clock = new MotionTestClockScope();
        using var morph = new AnimatedCornerRadius(Stadium, Spec, clock.Scope) { Size = new(100, 40) };
        clock.Track(morph.AnimateToAsync(Small));
        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        var captured = (float)morph.Progress;
        clock.Track(morph.AnimateToAsync(Boxy));
        morph.Size = new(100, 80);
        Assert.Equal((1f - captured) * 40f + captured * 8f, morph.Current.TopLeft);
    }

    [AvaloniaFact]
    public void SplitFullAndCircle_AreDifferentEndpointsWithTheSameLegacyValue()
    {
        Assert.Equal(new CornerShape.Defined(Small, 1f), new CornerShape.Defined(Small, .5f));
        using var clock = new MotionTestClockScope();
        using var morph = new AnimatedCornerRadius(new CornerShape.Defined(Stadium, 1f), Spec, clock.Scope) { Size = new(100, 40) };
        Assert.Equal(new CornerRadius(40), morph.Current);
        clock.Track(morph.AnimateToAsync(new CornerShape.Defined(Stadium, .5f)));
        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        Assert.InRange(morph.Current.TopLeft, 20.001, 39.999);
    }

    private static readonly CornerRadius Stadium = new(1000);
    private static readonly CornerRadius Small = new(8);
    private static readonly CornerRadius Boxy = new(4);
    private static readonly SpringSpec Spec = MotionScheme.Expressive.DefaultEffects;

    [AvaloniaFact]
    public void ItStartsAtRestOnItsInitialShape()
    {
        using var clock = new MotionTestClockScope();
        using var morph = new AnimatedCornerRadius(Small, Spec, clock.Scope);

        Assert.False(morph.IsRunning);
        Assert.Equal(Small, morph.Current);
    }

    [AvaloniaFact]
    public void TheStadiumShape_ResolvesToTheHalfPillBeforeInterpolating()
    {
        using var clock = new MotionTestClockScope();
        using var morph = new AnimatedCornerRadius(Stadium, Spec, clock.Scope) { Size = new Size(40, 40) };
        Assert.Equal(new CornerRadius(20), morph.Current);

        clock.Track(morph.AnimateToAsync(Small));
        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));

        var radius = morph.Current.TopLeft;
        Assert.True(radius is > 8 and < 20, $"expected an honest 20→8 morph, got {radius}");
    }

    [AvaloniaFact]
    public void ItMorphsToANewShapeAndArrives()
    {
        using var clock = new MotionTestClockScope();
        using var morph = new AnimatedCornerRadius(Stadium, Spec, clock.Scope) { Size = new Size(40, 40) };
        clock.Track(morph.AnimateToAsync(Small));

        Assert.True(morph.IsRunning);

        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromSeconds(1));

        Assert.False(morph.IsRunning);
        Assert.Equal(Small, morph.Current);
    }

    [AvaloniaFact]
    public void TheVisibleShape_DoesNotJumpWhenTheMorphIsReversed()
    {
        using var clock = new MotionTestClockScope();
        using var morph = new AnimatedCornerRadius(Stadium, Spec, clock.Scope) { Size = new Size(40, 40) };
        clock.Track(morph.AnimateToAsync(Small));

        for (var i = 0; i < 3; i++)
        {
            clock.SendFrame(clock.Now);
            clock.AdvanceBy(TimeSpan.FromSeconds(1.0 / 60));
        }

        var before = morph.Current;
        clock.Track(morph.AnimateToAsync(Stadium));
        var after = morph.Current;

        Assert.Equal(before.TopLeft, after.TopLeft, 9);
    }

    [AvaloniaFact]
    public void AReversal_KeepsItsMomentum()
    {
        using var clock = new MotionTestClockScope();
        using var morph = new AnimatedCornerRadius(Stadium, Spec, clock.Scope) { Size = new Size(40, 40) };
        clock.Track(morph.AnimateToAsync(Small));

        for (var i = 0; i < 3; i++)
        {
            clock.SendFrame(clock.Now);
            clock.AdvanceBy(TimeSpan.FromSeconds(1.0 / 60));
        }

        var radiusBeforeReversal = morph.Current.TopLeft;
        clock.Track(morph.AnimateToAsync(Stadium));
        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(1));

        // Flipping progress means the velocity has to flip too, or the morph would stall and
        // restart. One millisecond in, it should still be heading the way it was.
        Assert.True(morph.Current.TopLeft < radiusBeforeReversal);
        Assert.True(morph.IsRunning);
    }

    [AvaloniaFact]
    public void RepeatedInterruption_StaysWithinTheEndpointRange()
    {
        using var clock = new MotionTestClockScope();
        using var morph = new AnimatedCornerRadius(Stadium, Spec, clock.Scope) { Size = new Size(40, 40) };
        var targets = new[] { Small, Boxy, Stadium };

        for (var i = 0; i < 2000; i++)
        {
            clock.Track(morph.AnimateToAsync(targets[i % targets.Length]));
            clock.SendFrame(clock.Now);
            clock.AdvanceBy(TimeSpan.FromMilliseconds(2));
        }

        // Freezing the visible corners mid-flight must not accumulate error: the value stays
        // inside the resolved endpoint range no matter how often the target changes.
        var current = morph.Current;
        Assert.True(double.IsFinite(current.TopLeft));
        Assert.InRange(current.TopLeft, 4 - 1e-9, 20 + 1e-9);
    }

    [AvaloniaFact]
    public void AnimatingToTheCurrentTarget_IsANoOp()
    {
        using var clock = new MotionTestClockScope();
        using var morph = new AnimatedCornerRadius(Stadium, Spec, clock.Scope) { Size = new Size(40, 40) };
        clock.Track(morph.AnimateToAsync(Small));
        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromSeconds(1.0 / 60));

        var progress = morph.Progress;
        clock.Track(morph.AnimateToAsync(Small));

        Assert.Equal(progress, morph.Progress);
    }
}
