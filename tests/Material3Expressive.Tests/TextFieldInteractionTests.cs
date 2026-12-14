using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Styles;
using Xunit;

namespace Material3Expressive.Tests;

public class TextFieldInteractionTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void LabelTemplateDescendantsReadProgressWhileOtherSlotsRemainOutsideItsScope(bool move)
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource();
        var field = new TextBox();
        var supporting = new Border { Height = 10 };
        Border LabelChild() => Assert.Single(field.GetVisualDescendants().OfType<Border>(), b => b.Name == "LabelChild");
        MaterialTextField.SetSupportingText(field, supporting);
        MaterialTextField.SetLabel(field, "Title");
        MaterialTextField.SetLabelTemplate(field,
            new Avalonia.Controls.Templates.FuncDataTemplate<string>((_, _) => new Border
            {
                Child = new Border { Name = "LabelChild", Width = 38, Height = 12 }
            }));
        MaterialTextField.SetInteractionSource(field, source);
        var window = move ? clock.ShowAfterMove(field) : DialogTests.Show(field, fluent: true);
        try
        {
            Assert.Equal(0, MaterialTextField.GetLabelMinimizedProgress(LabelChild()));
            Assert.Equal(1, MaterialTextField.GetLabelMinimizedProgress(supporting));
            Assert.Equal(1, MaterialTextField.GetLabelMinimizedProgress(field));
            var focus = new MaterialInteractionEvent.Focus();
            source.Emit(focus);
            for (var i = 0; i < 4; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); window.UpdateLayout(); }
            Assert.InRange(MaterialTextField.GetLabelMinimizedProgress(LabelChild()), .001f, .999f);
            source.Emit(new MaterialInteractionEvent.Unfocus(focus));
            Advance(clock, window);
            Assert.Equal(0, MaterialTextField.GetLabelMinimizedProgress(LabelChild()));
            MaterialTextField.SetLabelPosition(field, TextFieldLabelPosition.Above);
            Advance(clock, window);
            Assert.Equal(1, MaterialTextField.GetLabelMinimizedProgress(LabelChild()));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void LabelRetainsTransitionVelocityAfterInterruptedFocusHasSettled()
    {
        // text-field-label-scope.inside.reverse, measured at the pinned Core revision.
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource();
        var window = Show(source, "MaterialFilledTextFieldTheme", out var box, out _);
        try
        {
            var label = Assert.IsType<Border>(MaterialTextField.GetLabel(box));
            void Frame(int ms)
            {
                clock.SendFrame(TimeSpan.FromMilliseconds(1000 + ms));
                window.UpdateLayout();
            }
            var first = new MaterialInteractionEvent.Focus();
            var second = new MaterialInteractionEvent.Focus();
            Frame(-1); Frame(0);
            source.Emit(first); Frame(1);
            for (var ms = 16; ms <= 64; ms += 16) Frame(ms);
            source.Emit(new MaterialInteractionEvent.Unfocus(first)); Frame(65);
            Frame(80); Frame(96);
            source.Emit(second); Frame(97);
            for (var ms = 112; ms <= 800; ms += 16) Frame(ms);
            Assert.Equal(1, MaterialTextField.GetLabelMinimizedProgress(label));
            source.Emit(new MaterialInteractionEvent.Unfocus(second)); Frame(801);
            for (var ms = 816; ms <= 864; ms += 16) Frame(ms);
            Assert.Equal(.4959704f, MaterialTextField.GetLabelMinimizedProgress(label), 6);
            for (var ms = 880; ms <= 960; ms += 16) Frame(ms);
            Assert.Equal(-.09372006f, MaterialTextField.GetLabelMinimizedProgress(label), 6);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void IndicatorLineLeavesContentInteractiveAndOnlyAddsTheStroke()
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource();
        var button = new Button { Width = 112, Height = 46, Content = "Apply" };
        var line = new TextFieldIndicatorLine
        {
            Content = button, InteractionSource = source, FocusedIndicatorThickness = 6, UnfocusedIndicatorThickness = 2,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        };
        var window = DialogTests.Show(line, fluent: true);
        try
        {
            var overlay = line.GetVisualDescendants().OfType<TextFieldContainer>().Single();
            Assert.Equal(button.DesiredSize, line.DesiredSize);
            Assert.Equal(line.Bounds.Size, overlay.Bounds.Size);
            Assert.False(overlay.IsHitTestVisible);
            Assert.Null(overlay.Background);
            source.Emit(new MaterialInteractionEvent.Focus());
            Advance(clock, window);
            var stroke = overlay.GetVisualDescendants().OfType<SurfaceOutline>().Single();
            Assert.Equal(6, stroke.BorderThickness.Top);
            line.IsIndicatorEnabled = false;
            Advance(clock, window);
            Assert.False(overlay.IsEffectivelyEnabled);
            Assert.Equal(2, stroke.BorderThickness.Top);
            Assert.True(button.IsEffectivelyEnabled);
            Assert.True(button.Focus());
            var clicks = 0;
            button.Click += (_, _) => clicks++;
            var center = button.TranslatePoint(new Point(56, 23), window)!.Value;
            window.MouseDown(center, MouseButton.Left); window.MouseUp(center, MouseButton.Left);
            Assert.Equal(1, clicks);
            line.Content = new Border { Width = 73, Height = 29 };
            window.UpdateLayout();
            Assert.Equal(new Size(73, 29), line.DesiredSize);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void StandaloneContainerTracksFocusPairsAndReleasesItsSource(bool outlined)
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource();
        var window = new MotionTestWindow { Width = 200, Height = 96 };
        window.Styles.Add(new FluentTheme());
        window.Styles.Add(new MaterialTheme());
        var container = new TextFieldContainer
        {
            Theme = (ControlTheme)window.FindResource(outlined ? "MaterialOutlinedTextFieldContainerTheme" : "MaterialFilledTextFieldContainerTheme")!,
            InteractionSource = source, FocusedIndicatorThickness = 4.5, UnfocusedIndicatorThickness = .5,
            Width = 140, Height = 36
        };
        window.Content = container;
        window.Show();
        try
        {
            SurfaceOutline Stroke() => container.GetVisualDescendants().OfType<SurfaceOutline>().Single();
            Assert.Equal(new Size(140, 36), container.Bounds.Size);
            Assert.False(container.IsHitTestVisible);
            Assert.False(container.Focusable);
            Assert.Empty(container.GetVisualDescendants().OfType<TextBox>());
            var a = new MaterialInteractionEvent.Focus();
            var b = new MaterialInteractionEvent.Focus();
            source.Emit(a);
            source.Emit(b);
            source.Emit(new MaterialInteractionEvent.Unfocus(a));
            Advance(clock, window);
            Assert.Equal(4.5, Stroke().BorderThickness.Top);
            Assert.False(container.IsFocused);
            window.Content = null;
            source.Emit(new MaterialInteractionEvent.Unfocus(b));
            window.Content = container;
            window.UpdateLayout();
            Assert.Equal(.5, Stroke().BorderThickness.Top);
            container.InteractionSource = new MaterialInteractionSource();
            source.Emit(new MaterialInteractionEvent.Focus());
            Advance(clock, window);
            Assert.Equal(.5, Stroke().BorderThickness.Top);
            container.InteractionSource.Emit(a);
            Advance(clock, window);
            Assert.Equal(4.5, Stroke().BorderThickness.Top);
            container.IsEnabled = false;
            Advance(clock, window);
            Assert.Equal(.5, Stroke().BorderThickness.Top);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void OutlinedReenableInitializesBorderAtCurrentFocusTarget()
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource();
        var window = Show(source, "MaterialOutlinedTextFieldTheme", out var box, out _);
        var layout = box.GetVisualDescendants().OfType<TextFieldLayout>().Single();
        source.Emit(new MaterialInteractionEvent.Focus());
        Advance(clock, window);
        box.IsEnabled = false;
        Advance(clock, window);
        Assert.Equal(1, layout.IndicatorThickness);
        box.IsEnabled = true;
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        window.UpdateLayout();
        Assert.Equal(2, layout.IndicatorThickness);
        window.Close();
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaTheory]
    [InlineData("MaterialOutlinedTextFieldTheme")]
    [InlineData("MaterialOutlinedSecureTextFieldTheme")]
    public void OutlineTracksContainerAndAnimatedCutoutWithoutAddingContentPadding(string theme)
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource();
        var window = Show(source, theme, out var box, out _);
        var layout = box.GetVisualDescendants().OfType<TextFieldLayout>().Single();
        var decoration = box.GetVisualDescendants().OfType<TextFieldDecoration>().Single();
        var outline = decoration.GetVisualDescendants().OfType<SurfaceOutline>().Single();
        var originalSize = box.Bounds.Size;
        box.CornerRadius = new CornerRadius(.1, 4, 12, 0);
        source.Emit(new MaterialInteractionEvent.Focus());
        for (var i = 0; i < 5; i++)
        {
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            window.UpdateLayout();
            Assert.Equal(layout.ContainerBounds, outline.Bounds);
            Assert.Equal((double)layout.IndicatorThickness, outline.BorderThickness.Top);
            Assert.Equal(box.CornerRadius, outline.CornerRadius);
            var clip = Assert.IsType<GeometryGroup>(decoration.Clip);
            Assert.Equal(FillRule.EvenOdd, clip.FillRule);
            if (layout.CutoutBounds.Width > 0)
                Assert.Equal(layout.CutoutBounds, Assert.IsType<RectangleGeometry>(clip.Children[1]).Rect);
            else Assert.Single(clip.Children);
            Assert.Equal(originalSize, box.Bounds.Size);
        }
        Assert.True(layout.CutoutBounds.Width > 0);
        window.Close();
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void FilledIndicatorRetainsMomentumWhenFocusReverses()
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource();
        var window = Show(source, "MaterialFilledTextFieldTheme", out var box, out _);
        var layout = box.GetVisualDescendants().OfType<TextFieldLayout>().Single();
        layout.SpatialAnimation = new(.5f, 100f);
        var focus = new MaterialInteractionEvent.Focus();
        source.Emit(focus);
        for (var frame = 0; frame < 5; frame++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        var before = layout.IndicatorThickness;
        source.Emit(new MaterialInteractionEvent.Unfocus(focus));
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        Assert.True(layout.IndicatorThickness > before,
            $"IndicatorLineNode must retain its spring momentum: {before} -> {layout.IndicatorThickness}.");
        Advance(clock, window);
        Assert.Equal(1, layout.IndicatorThickness);
        window.Close();
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaTheory]
    [InlineData("MaterialFilledTextFieldTheme")]
    [InlineData("MaterialOutlinedTextFieldTheme")]
    [InlineData("MaterialFilledSecureTextFieldTheme")]
    [InlineData("MaterialOutlinedSecureTextFieldTheme")]
    public void ExternalFocusUsesIdentityAndDrivesDecorationWithoutEditingFocus(string theme)
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource();
        var window = Show(source, theme, out var box, out _);
        var layout = box.GetVisualDescendants().OfType<TextFieldLayout>().Single();
        var restingColor = ((ISolidColorBrush)box.BorderBrush!).Color;
        var first = new MaterialInteractionEvent.Focus();
        var second = new MaterialInteractionEvent.Focus();
        source.Emit(first);
        Advance(clock, window);
        Assert.False(box.IsFocused);
        Assert.Equal(1, layout.LabelProgress);
        Assert.Equal(2, layout.IndicatorThickness);
        Assert.NotEqual(restingColor, ((ISolidColorBrush)box.BorderBrush!).Color);
        source.Emit(second);
        source.Emit(new MaterialInteractionEvent.Unfocus(first));
        source.Emit(new MaterialInteractionEvent.Unfocus(new MaterialInteractionEvent.Focus()));
        Advance(clock, window);
        Assert.Equal(1, layout.LabelProgress);
        source.Emit(new MaterialInteractionEvent.Unfocus(second));
        Advance(clock, window);
        Assert.Equal(0, layout.LabelProgress);
        Assert.Equal(1, layout.IndicatorThickness);
        Assert.Equal(restingColor, ((ISolidColorBrush)box.BorderBrush!).Color);
        window.Close();
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void NativeFocusPairsAndSourceReplacementDoesNotReplayFocus()
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource();
        var events = new List<MaterialInteractionEvent>();
        source.Interaction += events.Add;
        var window = Show(source, "MaterialFilledTextFieldTheme", out var box, out var other);
        box.Focus();
        var focus = Assert.IsType<MaterialInteractionEvent.Focus>(Assert.Single(events));
        var next = new MaterialInteractionSource();
        var nextEvents = new List<MaterialInteractionEvent>();
        next.Interaction += nextEvents.Add;
        MaterialTextField.SetInteractionSource(box, next);
        Assert.Same(focus, Assert.IsType<MaterialInteractionEvent.Unfocus>(events[1]).Start);
        Assert.True(box.IsFocused);
        Assert.Empty(nextEvents);
        // collectIsFocusedAsState retains its remembered value until any new source event.
        Assert.True(TextFieldThemeDefaults.GetIsFocused(box));
        next.Emit(new MaterialInteractionEvent.HoverEnter());
        Assert.False(TextFieldThemeDefaults.GetIsFocused(box));
        other.Focus();
        box.Focus();
        Assert.IsType<MaterialInteractionEvent.Focus>(nextEvents[^1]);
        box.IsEnabled = false;
        Assert.IsType<MaterialInteractionEvent.Unfocus>(nextEvents[^1]);
        Assert.False(TextFieldThemeDefaults.GetIsFocused(box));
        window.Close();
    }

    [AvaloniaFact]
    public void PointerAndKeyboardDoNotTurnTextEditingIntoButtonFeedback()
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource();
        var events = new List<MaterialInteractionEvent>();
        source.Interaction += events.Add;
        var window = Show(source, "MaterialFilledTextFieldTheme", out var box, out _);
        var center = box.TranslatePoint(new Point(box.Bounds.Width / 2, box.Bounds.Height / 2), window)!.Value;
        window.MouseMove(center);
        Assert.Empty(events);
        window.MouseDown(center, MouseButton.Left);
        var press = Assert.Single(events.OfType<MaterialInteractionEvent.Press>());
        window.MouseUp(center, MouseButton.Left);
        Assert.Same(press, Assert.Single(events.OfType<MaterialInteractionEvent.Release>()).Start);
        events.Clear();
        window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.None, null);
        window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.None, null);
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.None, null);
        window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.None, null);
        Assert.Empty(events);
        window.MouseDown(center, MouseButton.Left);
        press = Assert.Single(events.OfType<MaterialInteractionEvent.Press>());
        box.IsEnabled = false;
        Assert.Same(press, Assert.Single(events.OfType<MaterialInteractionEvent.CancelPress>()).Start);
        window.MouseUp(center, MouseButton.Left);
        Assert.Empty(events.OfType<MaterialInteractionEvent.Release>());
        window.Close();
    }

    [AvaloniaFact]
    public void DetachUnsubscribesAndReattachUsesOnlyFutureExternalEvents()
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource();
        var window = Show(source, "MaterialOutlinedTextFieldTheme", out var box, out _);
        source.Emit(new MaterialInteractionEvent.Focus());
        var panel = (StackPanel)window.Content!;
        panel.Children.Remove(box);
        source.Emit(new MaterialInteractionEvent.Focus());
        Assert.False(TextFieldThemeDefaults.GetIsFocused(box));
        panel.Children.Add(box);
        window.UpdateLayout();
        Assert.False(TextFieldThemeDefaults.GetIsFocused(box));
        source.Emit(new MaterialInteractionEvent.Focus());
        Assert.True(TextFieldThemeDefaults.GetIsFocused(box));
        window.Close();
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void FilledIndicatorSourceRestartPreservesPixelsUntilItsOwnInvalidation()
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource();
        var window = Show(source, "MaterialFilledTextFieldTheme", out var box, out _);
        var layout = box.GetVisualDescendants().OfType<TextFieldLayout>().Single();
        source.Emit(new MaterialInteractionEvent.Focus());
        Advance(clock, window);
        var focusedColor = ((ISolidColorBrush)box.BorderBrush!).Color;
        var next = new MaterialInteractionSource();
        MaterialTextField.SetInteractionSource(box, next);
        next.Emit(new MaterialInteractionEvent.HoverEnter());
        Advance(clock, window);
        Assert.Equal(0, layout.LabelProgress);
        Assert.Equal(2, layout.IndicatorThickness);
        Assert.Equal(focusedColor, ((ISolidColorBrush)box.BorderBrush!).Color);
        // IndicatorLineNode.update invalidates on enabled/error changes and uses its reset
        // focus boolean. A source restart alone deliberately does not cause this repaint.
        MaterialTextField.SetIsError(box, true);
        Advance(clock, window);
        Assert.Equal(1, layout.IndicatorThickness);
        MaterialTextField.SetIsError(box, false);
        Advance(clock, window);
        Assert.NotEqual(focusedColor, ((ISolidColorBrush)box.BorderBrush!).Color);
        window.Close();
    }

    [AvaloniaFact]
    public void ReentrantSourceReplacementCannotReconnectTheSupersededSource()
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource();
        var window = Show(source, "MaterialFilledTextFieldTheme", out var box, out var other);
        box.Focus();
        var skipped = new MaterialInteractionSource();
        var current = new MaterialInteractionSource();
        source.Interaction += interaction =>
        {
            if (interaction is MaterialInteractionEvent.Unfocus) MaterialTextField.SetInteractionSource(box, current);
        };
        MaterialTextField.SetInteractionSource(box, skipped);
        other.Focus();
        var events = new List<MaterialInteractionEvent>();
        current.Interaction += events.Add;
        box.Focus();
        Assert.IsType<MaterialInteractionEvent.Focus>(Assert.Single(events));
        window.Close();
    }

    private static MotionTestWindow Show(MaterialInteractionSource source, string theme, out TextBox box, out Control other)
    {
        var window = new MotionTestWindow { Width = 420, Height = 200 };
        window.Styles.Add(new FluentTheme());
        window.Styles.Add(new MaterialTheme());
        box = new TextBox { Width = 280, Height = 80, Theme = (ControlTheme)window.FindResource(theme)! };
        MaterialTextField.SetLabel(box, new Border { Width = 40, Height = 12, Background = Brushes.Red });
        MaterialTextField.SetInteractionSource(box, source);
        other = new Border { Width = 12, Height = 12, Focusable = true };
        window.Content = new StackPanel { Children = { other, box } };
        window.Show();
        window.UpdateLayout();
        other.Focus();
        return window;
    }

    private static void Advance(MotionTestClockScope clock, Window window)
    {
        for (var i = 0; i < 80; i++)
        {
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            window.UpdateLayout();
        }
    }
}
