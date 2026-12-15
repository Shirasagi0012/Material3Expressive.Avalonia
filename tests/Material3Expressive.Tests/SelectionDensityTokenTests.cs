using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Styles;
using Material3Expressive.Tokens;
using Xunit;

namespace Material3Expressive.Tests;

public class SelectionDensityTokenTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompactSelectionUpdatesIndicatorFeedbackAndDisplayWithoutOverridingExplicitMinimum(bool radio)
    {
        using var clock = new MotionTestClockScope();
        ToggleButton input = radio ? new RadioButton() : new CheckBox();
        TemplatedControl display = radio ? new RadioButtonDisplay { IsChecked = true } : new CheckBoxDisplay();
        var scope = new StackPanel { Children = { input, display } };
        var resources = new MaterialResource();
        scope.Resources.MergedDictionaries.Add(resources);
        var window = Show(scope);
        try
        {
            Assert.Equal(new Size(48, 48), input.Bounds.Size);
            resources.Children.Add(new CompactDensityTokenSource());
            Flush(window);
            Assert.Equal(new Size(28, 28), input.Bounds.Size);
            Assert.Equal(new Size(20, 20), display.Bounds.Size);
            var surface = input.GetVisualDescendants().OfType<MaterialSurface>().Single();
            Assert.Equal(new Rect(4, 4, 20, 20), surface.Bounds);
            Assert.Equal(new CornerRadius(radio ? 10 : 5), surface.FocusRingCornerRadius);
            Assert.Equal(14, MaterialInteraction.GetOrCreate(input).RippleRadius);
            var point = surface.TranslatePoint(new Point(1, 1), window)!.Value;
            window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left);
            Assert.True(input.IsChecked);
            if (radio)
            {
                var dot = display.GetVisualDescendants().OfType<RadioButtonIndicator>().Single();
                Assert.Equal(5, dot.SelectedDotRadius);
                clock.SendFrame(clock.Now);
                clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
                clock.AdvanceBy(TimeSpan.FromSeconds(1));
                Assert.Equal(5, dot.DotRadius);
            }

            MaterialInteractiveSize.SetMinimum(scope, 48);
            input.Content = new Border { Width = 20, Height = 16 };
            Flush(window);
            Assert.Equal(new Size(72, 48), input.Bounds.Size);
            Assert.Equal(20, display.Bounds.Height);
            MaterialInteractiveSize.SetMinimum(input, 0);
            Flush(window);
            Assert.Equal(new Size(44, 20), input.Bounds.Size);
            resources.Children.Clear();
            Flush(window);
            Assert.Equal(new Size(52, 24), input.Bounds.Size);
            Assert.Equal(new Size(24, 24), display.Bounds.Size);
            Assert.Equal(20, MaterialInteraction.GetOrCreate(input).RippleRadius);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(FlowDirection.LeftToRight)]
    [InlineData(FlowDirection.RightToLeft)]
    public void CompactSwitchUsesTheDisplayedTrackForNativeDragAndRestoresStandard(FlowDirection direction)
    {
        using var clock = new MotionTestClockScope();
        var toggle = new ToggleSwitch { IsChecked = true, FlowDirection = direction };
        var display = new SwitchDisplay { ThumbIcon = new Border { Width = 12, Height = 12 } };
        var scope = new StackPanel { Children = { toggle, display } };
        var resources = new MaterialResource();
        scope.Resources.MergedDictionaries.Add(resources);
        var window = Show(scope);
        try
        {
            resources.Children.Add(new CompactDensityTokenSource());
            Flush(window);
            var thumb = toggle.GetVisualDescendants().OfType<SwitchThumbLayout>().Single();
            var track = toggle.GetVisualDescendants().OfType<SwitchTrack>().Single();
            var moving = thumb.Children.Single();
            Assert.Equal(new Size(36, 28), toggle.Bounds.Size);
            Assert.Equal(new Size(36, 22), display.Bounds.Size);
            Assert.Equal(new Rect(0, 3, 36, 22), track.Bounds);
            Assert.Equal(1, track.TrackOutlineWidth);
            Assert.Equal(18, thumb.PaintedSize);
            Assert.Equal(16, thumb.PaintedOffset);
            Assert.Equal(18, display.GetVisualDescendants().OfType<SwitchThumbLayout>().Single().PaintedSize);
            Assert.Equal(14, MaterialInteraction.GetOrCreate(toggle).RippleRadius);
            Assert.Equal(14, Canvas.GetLeft(moving));
            var start = moving.TranslatePoint(new Rect(moving.Bounds.Size).Center, window)!.Value;
            var end = start + new Vector(direction == FlowDirection.LeftToRight ? -9 : 9, 0);
            window.MouseDown(start, MouseButton.Left); window.MouseMove(end); Flush(window);
            Assert.Contains(":dragging", toggle.Classes);
            Assert.Equal(20, thumb.PaintedSize);
            Assert.Equal(6, thumb.PaintedOffset);
            window.MouseUp(end, MouseButton.Left); Flush(window);
            Assert.False(toggle.IsChecked);
            for (var i = 0; i < 40; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
            Assert.Equal(12, thumb.PaintedSize);
            Assert.Equal(5, thumb.PaintedOffset);

            MaterialInteractiveSize.SetMinimum(scope, 48);
            Flush(window);
            Assert.Equal(new Size(48, 48), toggle.Bounds.Size);
            Assert.Equal(new Rect(6, 13, 36, 22), track.Bounds);
            Assert.Equal(new Size(36, 22), display.Bounds.Size);
            resources.Children.Clear();
            Flush(window);
            Assert.Equal(new Size(52, 48), toggle.Bounds.Size);
            Assert.Equal(new Size(52, 32), display.Bounds.Size);
            Assert.Equal(16, thumb.PaintedSize);
            Assert.Equal(8, thumb.PaintedOffset);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(FlowDirection.LeftToRight)]
    [InlineData(FlowDirection.RightToLeft)]
    public void ChangingTrackSizeRefreshesCheckedDragOriginEvenWhenTheOuterSlotStaysFixed(FlowDirection direction)
    {
        using var clock = new MotionTestClockScope();
        var toggle = new ToggleSwitch { IsChecked = true, FlowDirection = direction };
        MaterialInteractiveSize.SetMinimum(toggle, 60);
        var resources = new MaterialResource();
        toggle.Resources.MergedDictionaries.Add(resources);
        var window = Show(toggle);
        try
        {
            var moving = toggle.GetVisualDescendants().OfType<SwitchThumbLayout>().Single().Children.Single();
            Assert.Equal(20, Canvas.GetLeft(moving));
            resources.Children.Add(new CompactDensityTokenSource());
            Flush(window);
            Assert.Equal(new Size(60, 60), toggle.Bounds.Size);
            Assert.Equal(14, Canvas.GetLeft(moving));
            resources.Children.Clear();
            Flush(window);
            Assert.Equal(20, Canvas.GetLeft(moving));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, Orientation.Horizontal)]
    [InlineData(false, Orientation.Vertical)]
    [InlineData(true, Orientation.Horizontal)]
    public void CompactSliderKeepsThumbAndTrackInsideTheInteractiveSlot(bool range, Orientation orientation)
    {
        using var clock = new MotionTestClockScope();
        Control slider = range ? new RangeSlider { RangeStart = 0, RangeEnd = 1 } : new Slider { Orientation = orientation };
        var vertical = orientation == Orientation.Vertical;
        if (vertical) slider.Height = 140;
        else slider.Width = 140;
        var resources = new MaterialResource();
        slider.Resources.MergedDictionaries.Add(resources);
        var window = Show(slider);
        try
        {
            var track = slider.GetVisualDescendants().OfType<SliderTrack>().Single();
            resources.Children.Add(new CompactDensityTokenSource());
            Flush(window);
            Assert.Equal(28, vertical ? slider.Bounds.Width : slider.Bounds.Height);
            Assert.Equal(8, track.TrackHeight);
            Assert.Equal(4, track.ThumbTrackGapSize);
            Assert.Equal(3, track.StopIndicatorSize);
            var thumbs = slider.GetVisualDescendants().OfType<SliderThumb>().ToArray();
            Assert.Equal(range ? 2 : 1, thumbs.Length);
            Assert.All(thumbs, thumb => Assert.Equal(vertical ? new Size(24, 3) : new Size(3, 24), thumb.Bounds.Size));
            MaterialInteractiveSize.SetMinimum(slider, 48);
            Flush(window);
            Assert.Equal(48, vertical ? slider.Bounds.Width : slider.Bounds.Height);
            Assert.Equal(8, track.TrackHeight);
            resources.Children.Clear();
            Flush(window);
            Assert.Equal(16, track.TrackHeight);
            Assert.All(thumbs, thumb => Assert.Equal(vertical ? new Size(44, 4) : new Size(4, 44), thumb.Bounds.Size));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CompactHandleAndScrollBarsKeepTheirOwnGeometryAndLocalOverrides()
    {
        using var clock = new MotionTestClockScope();
        var source = new MaterialInteractionSource();
        var handle = new VerticalDragHandle { InteractionSource = source };
        var bar = new ScrollBar { Orientation = Orientation.Horizontal, Width = 140, Maximum = 100, ViewportSize = 20 };
        var indicator = new NonInteractiveScrollBar { Orientation = Orientation.Horizontal, Width = 140 };
        var scope = new StackPanel { Children = { handle, bar, indicator } };
        var resources = new MaterialResource();
        scope.Resources.MergedDictionaries.Add(resources);
        var window = Show(scope);
        try
        {
            resources.Children.Add(new CompactDensityTokenSource());
            Flush(window);
            var presenter = handle.GetVisualDescendants().OfType<DragHandlePresenter>().Single();
            Assert.Equal(new Size(28, 28), handle.Bounds.Size);
            Assert.Equal(new Size(3, 24), presenter.Bounds.Size);
            var drag = new MaterialInteractionEvent.DragStart();
            source.Emit(drag); Flush(window);
            Assert.Equal(new Size(8, 28), presenter.Bounds.Size);
            source.Emit(new MaterialInteractionEvent.DragStop(drag)); Flush(window);
            Assert.Equal(6, bar.Bounds.Height);
            Assert.Equal(12, ScrollBarAppearance.GetThumbMinLength(bar));
            Assert.Equal(3, indicator.Thickness);
            Assert.Equal(18, indicator.ThumbMinLength);
            ScrollBarAppearance.SetThickness(bar, 9);
            MaterialInteractiveSize.SetMinimum(handle, 48);
            Flush(window);
            Assert.Equal(9, bar.Bounds.Height);
            Assert.Equal(new Size(48, 48), handle.Bounds.Size);
            resources.Children.Clear();
            Flush(window);
            Assert.Equal(9, bar.Bounds.Height);
            Assert.Equal(4, indicator.Thickness);
            Assert.Equal(new Size(4, 48), presenter.Bounds.Size);
        }
        finally { window.Close(); }
    }

    private static void Flush(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void InteractiveSelectionCentersBeforeClampingAndOnlyReservesPaddingForContent(bool radio)
    {
        using var clock = new MotionTestClockScope();
        ToggleButton control = radio ? new RadioButton() : new CheckBox();
        control.Padding = new Thickness(3, 5, 7, 9);
        MaterialInteractiveSize.SetMinimum(control, 49);
        var window = Show(control);
        try
        {
            var surface = control.GetVisualDescendants().OfType<MaterialSurface>().Single();
            var row = Assert.IsAssignableFrom<Panel>(surface.GetVisualParent());
            Assert.Equal(new Size(49, 49), control.Bounds.Size);
            Assert.Null(row.Background);

            // Rounding inside 49 and then truncating the constrained offset gives
            // (6, 7). Centering in the final space in one step would give (5, 6).
            control.Width = 34;
            control.Height = 36;
            window.UpdateLayout();
            Assert.Equal(new Rect(6, 7, 24, 24), surface.Bounds);

            control.ClearValue(Layoutable.WidthProperty);
            control.ClearValue(Layoutable.HeightProperty);
            control.Content = new Border { Width = 31, Height = 44 };
            window.UpdateLayout();
            Assert.Equal(new Size(90, 58), control.Bounds.Size);
            Assert.NotNull(row.Background);
            MaterialInteractiveSize.SetMinimum(control, 0);
            window.UpdateLayout();
            Assert.Equal(new Size(65, 58), control.Bounds.Size);
            control.Content = null;
            window.UpdateLayout();
            Assert.Equal(new Size(24, 24), control.Bounds.Size);
            Assert.Null(row.Background);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void IndicatorTokens_ReachCanvasSurfaceLayoutAndStandaloneHitArea_AndUpdate(bool radio)
    {
        using var clock = new MotionTestClockScope();
        ToggleButton control = radio ? new RadioButton() : new CheckBox();
        var sizeKey = radio ? MaterialTokens.Comp.RadioButton.IndicatorSize : MaterialTokens.Comp.CheckBox.IndicatorSize;
        var paddingKey = radio ? MaterialTokens.Comp.RadioButton.IndicatorPadding : MaterialTokens.Comp.CheckBox.IndicatorPadding;
        control.Resources[sizeKey] = 32d;
        control.Resources[paddingKey] = new Thickness(3, 5, 7, 9);
        var window = Show(control);
        try
        {
            Verify(32, new Thickness(3, 5, 7, 9), new Size(48, 48));
            control.Resources[sizeKey] = 56d;
            control.Resources[paddingKey] = new Thickness(4, 6, 8, 10);
            window.UpdateLayout();
            Verify(56, new Thickness(4, 6, 8, 10), new Size(68, 72));
        }
        finally { window.Close(); }

        void Verify(double size, Thickness padding, Size expectedLayout)
        {
            var indicator = control.GetVisualDescendants().OfType<Control>().Single(x => x is CheckBoxIndicator or RadioButtonIndicator);
            var surface = control.GetVisualDescendants().OfType<MaterialSurface>().Single();
            Assert.Equal(new Size(size, size), indicator.Bounds.Size);
            Assert.Equal(padding, surface.Padding);
            Assert.Equal(new Size(size + padding.Left + padding.Right, size + padding.Top + padding.Bottom), surface.Bounds.Size);
            Assert.Equal(expectedLayout, control.Bounds.Size);
            Assert.Equal(new Point(padding.Left, padding.Top), indicator.TranslatePoint(default, surface)!.Value);
            // This point is in the expanded surface padding and outside the old 24-DIP hit square.
            var point = surface.TranslatePoint(new Point(1, 1), window)!.Value;
            var clicks = 0;
            control.Click += Count;
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            control.Click -= Count;
            Assert.Equal(1, clicks);
            void Count(object? sender, Avalonia.Interactivity.RoutedEventArgs args) => clicks++;
        }
    }

    [AvaloniaTheory]
    [InlineData(false, Orientation.Horizontal)]
    [InlineData(false, Orientation.Vertical)]
    [InlineData(true, Orientation.Horizontal)]
    public void SliderTokens_ReachActualTemplateMeasurementConstraints_AndUpdate(bool range, Orientation orientation)
    {
        using var clock = new MotionTestClockScope();
        Control control = range ? new RangeSlider() : new Slider { Orientation = orientation };
        control.Resources[MaterialTokens.Comp.Slider.MinimumMeasureLength] = 30d;
        control.Resources[MaterialTokens.Comp.Slider.MinimumMeasureThickness] = 50d;
        var window = Show(control);
        try
        {
            var layout = control.GetVisualDescendants().OfType<Panel>().Single(x => x is MaterialSliderLayout or SliderLayout);
            var measuredChild = new MeasureProbe();
            layout.Children.Clear();
            if (range)
            {
                layout.Children.Add(new MeasureProbe());
                layout.Children.Add(measuredChild);
                layout.Children.Add(new MeasureProbe());
            }
            else
            {
                layout.Children.Add(new MeasureProbe());
                layout.Children.Add(measuredChild);
            }
            Verify(30, 50);
            control.Resources[MaterialTokens.Comp.Slider.MinimumMeasureLength] = 60d;
            control.Resources[MaterialTokens.Comp.Slider.MinimumMeasureThickness] = 70d;
            Verify(60, 70);

            void Verify(double length, double thickness)
            {
                measuredChild.InvalidateMeasure();
                layout.InvalidateMeasure();
                layout.Measure(new Size(2, 3));
                Assert.Equal(orientation == Orientation.Vertical ? new Size(thickness, length) : new Size(length, thickness), measuredChild.Available);
                // Preserve the final clamp to the caller's constraints after expanded child measurement.
                Assert.Equal(new Size(2, 3), layout.DesiredSize);
            }
        }
        finally { window.Close(); }
    }

    private static MotionTestWindow Show(Control control)
    {
        control.HorizontalAlignment = HorizontalAlignment.Center;
        control.VerticalAlignment = VerticalAlignment.Center;
        var window = new MotionTestWindow { Width = 300, Height = 200 };
        window.Styles.Add(new MaterialTheme());
        window.Content = new Grid { Children = { control } };
        window.Show();
        window.UpdateLayout();
        return window;
    }

    private sealed class MeasureProbe : Control
    {
        public Size Available { get; private set; }
        protected override Size MeasureOverride(Size availableSize)
        {
            Available = availableSize;
            return default;
        }
    }
}
