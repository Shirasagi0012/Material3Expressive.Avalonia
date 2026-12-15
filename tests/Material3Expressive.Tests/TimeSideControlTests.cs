using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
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
using Material3Expressive.Styles;
using Xunit;
using TimePicker = Material3Expressive.Components.TimePicker;
using static Material3Expressive.Tokens.MaterialTokens;
using Material3Expressive.TestSupport;

namespace Material3Expressive.Tests;

public sealed class TimeSideControlTests
{
    [AvaloniaTheory]
    [InlineData("dial")]
    [InlineData("input")]
    [InlineData("scroll")]
    public void DirectModeButtonCanMoveBetweenRebuiltPresenters(string entry)
    {
        TemplatedControl picker = entry switch { "dial" => new TimePicker(), "input" => new TimeInput(), _ => new TimeScroll() };
        picker.SetValue(TimePicker.Is24HourProperty, false);
        picker.SetValue(TimePicker.VariantProperty, TimePickerVariant.Vibrant);
        var button = new Button { Content = "Switch mode" };
        picker.SetValue(TimePicker.ToggleProperty, button);
        var window = Show(picker);
        try
        {
            picker.SetValue(TimePicker.Is24HourProperty, true); Flush(window);
            Assert.Contains(button, picker.GetVisualDescendants());
            picker.SetValue(TimePicker.VariantProperty, TimePickerVariant.Standard); Flush(window);
            Assert.Contains(button, picker.GetVisualDescendants());
            picker.ClearValue(TimePicker.ToggleProperty); Flush(window);
            Assert.Null(button.GetVisualParent());
            picker.SetValue(TimePicker.ToggleProperty, button); Flush(window);
            Assert.Contains(button, picker.GetVisualDescendants());
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("dial", "PART_HourSelector")]
    [InlineData("input", "PART_HourInput")]
    [InlineData("scroll", "PART_HourScroll")]
    public void ReplacingModeContentKeepsTheActiveTimeControl(string entry, string part)
    {
        TemplatedControl picker = entry switch { "dial" => new TimePicker(), "input" => new TimeInput(), _ => new TimeScroll() };
        picker.SetValue(TimePicker.VariantProperty, TimePickerVariant.Vibrant);
        picker.SetValue(TimePicker.LayoutProperty, TimePickerLayout.Vertical);
        var previous = new Button();
        var next = new Button();
        picker.SetValue(TimePicker.ToggleProperty, previous);
        var window = Show(picker);
        try
        {
            Control Hour() => picker.GetVisualDescendants().OfType<Control>().Single(c => c.Name == part);
            var field = Hour();
            picker.SetValue(TimePicker.ToggleProperty, next);
            Flush(window);
            Assert.Same(field, Hour());
            Assert.Null(previous.GetVisualParent());
            Assert.Null(previous.Parent);
            Assert.Contains(next, picker.GetVisualDescendants());

            picker.SetValue(TimePicker.LayoutProperty, entry == "dial"
                ? TimePickerLayout.Automatic
                : TimePickerLayout.Horizontal);
            if (entry == "scroll") picker.SetValue(TimePicker.VariantProperty, TimePickerVariant.Standard);
            Flush(window);
            Assert.Same(field, Hour());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ChangingModeDataAndTemplateDoesNotCommitAnUnrelatedDraftOrMoveFocus()
    {
        var picker = new TimeInput { Variant = TimePickerVariant.Vibrant, SelectedTime = new TimeOnly(2, 30),
            ToggleTemplate = new FuncDataTemplate<object?>((_, _) => new Border()) };
        var window = Show(picker);
        try
        {
            var hour = picker.GetVisualDescendants().OfType<TextBox>().Single(c => c.Name == "PART_HourInput");
            Assert.True(hour.Focus());
            hour.Text = "1";
            hour.SelectAll();
            picker.Toggle = "Mode";
            var replacement = new Button();
            picker.ToggleTemplate = new FuncDataTemplate<object?>((_, _) => replacement);

            Assert.Equal(2, picker.SelectedTime.Hour);
            Assert.True(hour.IsFocused);
            Flush(window);
            Assert.Equal(1, picker.SelectedTime.Hour);
            Assert.Equal("1", hour.SelectedText);
            Assert.True(hour.IsFocused);
            Assert.Equal("Mode", replacement.DataContext);
            picker.Toggle = null;
            Flush(window);
            Assert.Null(replacement.DataContext);
            Assert.Contains(replacement, picker.GetVisualDescendants());
            Assert.True(hour.IsFocused);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, true)]
    [InlineData(true, false, true)]
    public void SideColumnAlignsPeriodVisualsAndModeToggle(bool scroll, bool clock24, bool rtl)
    {
        var picker = Create(scroll, clock24, rtl);
        var toggle = new Border { Width = 24, Height = 24 };
        picker.SetValue(TimePicker.ToggleProperty, toggle);
        var window = Show(picker);
        try
        {
            var side = picker.GetVisualDescendants().OfType<TimeSideControlLayout>().Single();
            Assert.Equal(new Size(48, 140), side.Bounds.Size);
            Assert.Equal(clock24 ? 1 : 3, side.Children.Count);
            Assert.Equal(clock24 ? 84 : -4, side.Children[0].Bounds.Y);
            if (!clock24) Assert.Equal(44, side.Children[1].Bounds.Y);
            Assert.All(side.Children, child => Assert.Equal(48, child.Bounds.Height));
            foreach (var button in side.Children.OfType<TimePeriodButton>())
            {
                var surface = button.GetVisualDescendants().OfType<MaterialSurface>().Single();
                Assert.Equal(new Size(40, 40), surface.Bounds.Size);
                Assert.Equal(new Point(4, 4), surface.TranslatePoint(default, button));
            }
            Assert.Equal(new Size(24, 24), toggle.Bounds.Size);
            Assert.Equal(new Point(12, clock24 ? 96 : 104), toggle.TranslatePoint(default, side));
            var field = picker.GetVisualDescendants().OfType<Control>()
                .Single(c => c.Name == (scroll ? "PART_HourScroll" : "PART_HourInput"));
            Assert.Equal(136, field.Bounds.Height);
            if (scroll) Assert.Equal(60, ((ScrollField)field).ItemHeight);
            Assert.Equal(field.TranslatePoint(default, picker)!.Value.Y, side.TranslatePoint(default, picker)!.Value.Y);
            Assert.Equal(!rtl, side.TranslatePoint(default, window)!.Value.X > field.TranslatePoint(default, window)!.Value.X);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TemplateOnlyToggleParticipatesInLayout_AndCanBeRemoved(bool scroll)
    {
        var picker = Create(scroll, false, false);
        picker.SetValue(TimePicker.ToggleTemplateProperty, new FuncDataTemplate<object?>((_, _) => new Border { Width = 24, Height = 24 }));
        var window = Show(picker);
        try
        {
            Assert.Single(picker.GetVisualDescendants().OfType<TimeSideControlLayout>());
            picker.Resources[scroll ? Comp.TimeScroll.TimeFieldWithToggleContainerHeight : Comp.TimeInput.VibrantTimeFieldWithToggleContainerHeight] = 151d;
            Flush(window);
            var side = picker.GetVisualDescendants().OfType<TimeSideControlLayout>().Single();
            Assert.Equal(140, side.Bounds.Height);
            Assert.Equal(-4, side.Children[0].Bounds.Y);
            picker.Resources[Comp.TimePicker.SideControlHeight] = 152d; Flush(window);
            Assert.Equal(152, side.Bounds.Height);
            picker.SetValue(TimePicker.Is24HourProperty, true); Flush(window);
            side = picker.GetVisualDescendants().OfType<TimeSideControlLayout>().Single();
            Assert.Single(side.Children);
            Assert.Equal(84, side.Children[0].Bounds.Y);
            picker.ClearValue(TimePicker.ToggleTemplateProperty); Flush(window);
            Assert.Empty(picker.GetVisualDescendants().OfType<TimeSideControlLayout>());
            Assert.Equal(new TimeOnly(2, 30), picker.GetValue(TimePicker.SelectedTimeProperty));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void FirstMousePressOnPeriodRechecksTheLayoutAfterLosingEditorFocus(bool scroll)
    {
        using var clock = new MotionTestClockScope();
        var picker = Create(scroll, false, !scroll);
        picker.SetValue(TimePicker.ToggleProperty, new Border());
        var window = Show(picker);
        try
        {
            static void Draw()
            {
                // An explicit UpdateLayout raises LayoutUpdated even if no
                // control requested layout. Let the native renderer decide.
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                Dispatcher.UIThread.RunJobs();
            }
            void Frame()
            {
                clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
                Draw();
            }
            clock.SendFrame(clock.Now);
            Frame();
            Frame();
            using (window.CaptureRenderedFrame()) { }
            if (!scroll) Assert.True(picker.GetVisualDescendants().OfType<TextBox>().Single(e => e.IsEffectivelyVisible).IsFocused);
            var pm = picker.GetVisualDescendants().OfType<TimePeriodButton>().Last();
            var point = pm.TranslatePoint(new Rect(pm.Bounds.Size).Center, window)!.Value;
            var controller = MaterialInteraction.GetOrCreate(pm);
            window.MouseDown(point, MouseButton.Left);
            Draw();
            Assert.True(pm.IsFocused);
            Assert.True(controller.Interaction.HasFlag(InteractionState.Pressed));
            Assert.False(controller.Interaction.HasFlag(InteractionState.Hovered));
            Frame();
            Assert.Equal(!scroll, controller.Interaction.HasFlag(InteractionState.Hovered));
            Frame();
            Assert.Equal(0, controller.StateLayerOpacity);
            Frame();
            Assert.Equal(scroll ? 0 : .08, controller.StateLayerOpacity, 6);
            window.MouseUp(point, MouseButton.Left);
            Assert.True(controller.Interaction.HasFlag(InteractionState.Hovered));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("dial")]
    [InlineData("input")]
    [InlineData("scroll")]
    public void PeriodPaintAndStackingCommitTogetherAfterTheSelectionChanges(string owner)
    {
        using var clock = new MotionTestClockScope();
        TemplatedControl picker = owner == "dial"
            ? new TimePicker { Is24Hour = false, SelectedTime = new(2, 30), Layout = TimePickerLayout.Horizontal }
            : Create(owner == "scroll", false, false);
        var window = Show(picker);
        try
        {
            clock.SendFrame(clock.Now);
            var periods = picker.GetVisualDescendants().OfType<TimePeriodButton>().ToArray();
            var am = periods[0];
            var pm = periods[1];
            var unselected = Paint(pm);
            var selected = Paint(am);
            Assert.NotEqual(selected.Container, unselected.Container);
            Assert.NotEqual(selected.Label, unselected.Label);
            Assert.Equal(FontWeight.Bold, selected.Weight);
            Assert.NotEqual(selected.Weight, unselected.Weight);
            Assert.Equal((0, 1), (selected.Z, unselected.Z));

            var point = pm.TranslatePoint(new Rect(pm.Bounds.Size).Center, window)!.Value;
            window.MouseMove(point);
            window.MouseDown(point, MouseButton.Left);
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            window.MouseUp(point, MouseButton.Left);
            Flush(window);
            Assert.Equal(new TimeOnly(14, 30), picker.GetValue(TimePicker.SelectedTimeProperty));
            Assert.True(pm.IsChecked);
            Assert.True(Assert.IsAssignableFrom<ISelectionItemProvider>(ControlAutomationPeer.CreatePeerForElement(pm)).IsSelected);
            Assert.Equal(selected, Paint(am));
            Assert.Equal(unselected, Paint(pm));

            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Flush(window);
            Assert.Equal(unselected, Paint(am));
            Assert.Equal(selected, Paint(pm));

            picker.SetCurrentValue(TimePicker.SelectedTimeProperty, new TimeOnly(3, 30));
            picker.SetCurrentValue(TimePicker.SelectedTimeProperty, new TimeOnly(15, 30));
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Flush(window);
            Assert.Equal(selected, Paint(pm));
            Assert.Equal(unselected, Paint(am));
        }
        finally { window.Close(); }

        static (Color Container, Color Label, FontWeight Weight, int Z) Paint(TimePeriodButton button)
        {
            var surface = button.GetVisualDescendants().OfType<MaterialSurface>().Single();
            var label = button.GetVisualDescendants().OfType<MaterialTextBlock>().Single();
            return (Assert.IsAssignableFrom<ISolidColorBrush>(surface.Background).Color,
                Assert.IsAssignableFrom<ISolidColorBrush>(label.Foreground).Color, label.FontWeight, button.ZIndex);
        }
    }

    [AvaloniaFact]
    public void AStandaloneToggleUsingThePeriodThemeStillTracksNativeCheckedState()
    {
        using var clock = new MotionTestClockScope();
        var button = new ToggleButton { Content = "PM" };
        var window = Show(button);
        try
        {
            button.Theme = (Avalonia.Styling.ControlTheme)window.FindResource("MaterialTimePeriodTheme")!;
            Flush(window);
            var resting = button.FontWeight;
            Assert.NotEqual(FontWeight.Bold, resting);
            button.IsChecked = true;
            Assert.Equal(FontWeight.Bold, button.FontWeight);
            button.IsChecked = false;
            Assert.Equal(resting, button.FontWeight);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void WideToggleExpandsTheSideColumnAndKeepsNarrowButtonsCentered()
    {
        var picker = Create(false, false, false);
        picker.SetValue(TimePicker.ToggleProperty, new Border { Width = 88, Height = 24 });
        var window = Show(picker);
        try
        {
            var side = picker.GetVisualDescendants().OfType<TimeSideControlLayout>().Single();
            Assert.Equal(88, side.Bounds.Width);
            Assert.Equal(20, side.Children[0].Bounds.X);
            Assert.Equal(0, side.Children[2].Bounds.X);
            ((TimePeriodButton)side.Children[1]).Content = "Nachmittag"; Flush(window);
            Assert.True(side.Children[1].Bounds.Width > 48);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void WideToggleIsMeasuredWithinTheWidthLeftByTheTimeFields(bool scroll, bool rtl)
    {
        var picker = Create(scroll, false, rtl);
        picker.MaxWidth = 280;
        picker.SetValue(TimePicker.ToggleTemplateProperty, new FuncDataTemplate<object?>((_, _) =>
            new Border { Width = 88, Height = 24 }));
        var window = Show(picker);
        try
        {
            var side = picker.GetVisualDescendants().OfType<TimeSideControlLayout>().Single();
            Assert.Equal(60, side.Bounds.Width); // 280 - 100 - 16 - 100 - 4
            Assert.Equal(60, side.Children[2].Bounds.Width);
            Assert.Equal(6, side.Children[0].Bounds.X);
            picker.MaxWidth = 350; Flush(window);
            Assert.Equal(88, side.Bounds.Width);
            Assert.Equal(20, side.Children[0].Bounds.X);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void MouseSelectsVisiblePeriod_AndRepeatedSelectionPreservesValue()
    {
        var picker = Create(false, false, false);
        picker.SetValue(TimePicker.ToggleProperty, new Border { Width = 24, Height = 24 });
        var window = Show(picker);
        try
        {
            var pm = picker.GetVisualDescendants().OfType<TimePeriodButton>().Last();
            var point = pm.TranslatePoint(new Point(1, 24), window)!.Value; // Outside the 40dp visible surface.
            window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left); Flush(window);
            Assert.Equal(new TimeOnly(2, 30), picker.GetValue(TimePicker.SelectedTimeProperty));
            point = pm.TranslatePoint(new Point(24, 24), window)!.Value;
            window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left); Flush(window);
            Assert.Equal(new TimeOnly(14, 30), picker.GetValue(TimePicker.SelectedTimeProperty));
            Assert.True(pm.IsChecked);
            window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left); Flush(window);
            Assert.Equal(new TimeOnly(14, 30), picker.GetValue(TimePicker.SelectedTimeProperty));
            Assert.True(pm.IsChecked);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(-1, 2)]
    [InlineData(1, 14)]
    [InlineData(24, 14)]
    public void TouchCanSelectInsideTheReservedSlot(double x, int expectedHour)
    {
        var picker = Create(false, false, false);
        picker.SetValue(TimePicker.ToggleProperty, new Border { Width = 24, Height = 24 });
        var window = Show(picker);
        using var touch = new HeadlessTouchInput(window);
        try
        {
            using (window.CaptureRenderedFrame()) { }
            var pm = picker.GetVisualDescendants().OfType<TimePeriodButton>().Last();
            var point = pm.TranslatePoint(new Point(x, 24), window)!.Value;
            touch.Send(100, RawPointerEventType.TouchBegin, point);
            touch.Send(200, RawPointerEventType.TouchEnd, point);
            Flush(window);
            Assert.Equal(new TimeOnly(expectedHour, 30), picker.GetValue(TimePicker.SelectedTimeProperty));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ReservedTouchUsesNativeCaptureCancellationAndReleaseBounds()
    {
        var picker = Create(false, false, false);
        picker.SetValue(TimePicker.ToggleProperty, new Border());
        var window = Show(picker);
        using var touch = new HeadlessTouchInput(window);
        try
        {
            using (window.CaptureRenderedFrame()) { }
            var pm = picker.GetVisualDescendants().OfType<TimePeriodButton>().Last();
            var edge = pm.TranslatePoint(new Point(1, 24), window)!.Value;
            var outside = pm.TranslatePoint(new Point(-8, 24), window)!.Value;
            var clicks = 0;
            pm.Click += (_, _) => clicks++;
            touch.Send(100, RawPointerEventType.TouchBegin, edge);
            Assert.True(pm.IsPressed);
            touch.Send(120, RawPointerEventType.TouchCancel, edge);
            Assert.False(pm.IsPressed);
            touch.Send(200, RawPointerEventType.TouchBegin, edge);
            touch.Send(220, RawPointerEventType.TouchUpdate, outside);
            touch.Send(240, RawPointerEventType.TouchEnd, outside);
            Assert.False(pm.IsPressed);
            Assert.Equal(0, clicks);
            touch.Send(300, RawPointerEventType.TouchBegin, edge);
            touch.Send(320, RawPointerEventType.TouchEnd, edge);
            Assert.Equal(1, clicks);
            Assert.Equal(new TimeOnly(14, 30), picker.GetValue(TimePicker.SelectedTimeProperty));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ADirectButtonHitHasPriorityOverReservedSpace(bool buttonOnTop)
    {
        var picker = Create(false, false, false);
        picker.SetValue(TimePicker.ToggleProperty, new Border());
        var sibling = new Button { Content = "Other", Width = 36, Height = 36 };
        var canvas = new Canvas { Width = 650, Height = 600 };
        canvas.Children.Add(picker);
        canvas.Children.Add(sibling);
        sibling.ZIndex = buttonOnTop ? 1 : -1;
        var window = Show(canvas);
        using var touch = new HeadlessTouchInput(window);
        try
        {
            var pm = picker.GetVisualDescendants().OfType<TimePeriodButton>().Last();
            var edge = pm.TranslatePoint(new Point(1, 24), canvas)!.Value;
            Canvas.SetLeft(sibling, edge.X - 18);
            Canvas.SetTop(sibling, edge.Y - 18);
            Flush(window);
            using (window.CaptureRenderedFrame()) { }
            var point = canvas.TranslatePoint(edge, window)!.Value;
            var clicks = 0;
            sibling.Click += (_, _) => clicks++;
            touch.Send(100, RawPointerEventType.TouchBegin, point);
            touch.Send(200, RawPointerEventType.TouchEnd, point);
            Assert.Equal(1, clicks);
            Assert.Equal(new TimeOnly(2, 30), picker.GetValue(TimePicker.SelectedTimeProperty));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(45, 0)]
    [InlineData(46, 1)]
    [InlineData(47, 1)]
    public void OverlappingReservationsChooseTheNearestSurfaceThenDrawingOrder(int y, int selected)
    {
        var picker = Create(false, false, false);
        picker.SetValue(TimePicker.ToggleProperty, new Border());
        var window = Show(picker);
        using var touch = new HeadlessTouchInput(window);
        try
        {
            var periods = picker.GetVisualDescendants().OfType<TimePeriodButton>().ToArray();
            periods[1].RenderTransform = new TranslateTransform(0, -4);
            using (window.CaptureRenderedFrame()) { }
            var point = periods[0].TranslatePoint(new Point(24, y), window)!.Value;
            Button? activated = null;
            foreach (var period in periods) period.Click += (source, _) => activated = (Button?)source;
            touch.Send(100, RawPointerEventType.TouchBegin, point);
            touch.Send(200, RawPointerEventType.TouchEnd, point);
            Assert.Same(periods[selected], activated);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void PeriodPlacementPreservesLabelDirectionWhenTheOwnerChanges(bool scroll)
    {
        var picker = Create(scroll, false, false);
        var window = Show(picker);
        try
        {
            foreach (var flow in new[] { FlowDirection.LeftToRight, FlowDirection.RightToLeft, FlowDirection.LeftToRight })
            {
                picker.FlowDirection = flow;
                Flush(window);
                var group = picker.GetVisualDescendants().OfType<TimePeriodGroup>().Single();
                var labels = group.GetVisualDescendants().OfType<MaterialTextBlock>().ToArray();
                Assert.Equal(2, labels.Length);
                Assert.All(labels, label => Assert.Equal(flow, label.FlowDirection));
                Assert.True(labels[0].TranslatePoint(default, picker)!.Value.Y <
                            labels[1].TranslatePoint(default, picker)!.Value.Y);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void VibrantContainedPeriodsUseTheirOwnSpacing_AndSurviveToggleRemoval(bool scroll)
    {
        var picker = Create(scroll, false, false);
        var window = Show(picker);
        try
        {
            StackPanel Periods() => (StackPanel)picker.GetVisualDescendants().OfType<TimePeriodButton>().First().Parent!;
            Assert.Equal(8, Periods().Spacing);
            var restingButton = Periods().Children.OfType<TimePeriodButton>().Single(button => button.IsChecked == false);
            var surface = restingButton.GetVisualDescendants().OfType<MaterialSurface>().Single();
            Assert.Equal(new CornerRadius(Math.Min(surface.Bounds.Width, surface.Bounds.Height) / 2),
                surface.EffectiveCornerRadius);
            Assert.All(Periods().Children, x => Assert.Equal(56, x.Height));
            var key = scroll ? Comp.TimeScroll.PeriodSelectorSpacing : Comp.TimeInput.VibrantPeriodSelectorSpacing;
            picker.Resources[key] = 6d; Flush(window);
            Assert.Equal(6, Periods().Spacing);
            Assert.All(Periods().Children, x => Assert.Equal(57, x.Height));
            picker.SetValue(TimePicker.ToggleProperty, new Border()); Flush(window);
            Assert.Single(picker.GetVisualDescendants().OfType<TimeSideControlLayout>());
            picker.SetValue(TimePicker.ToggleProperty, null); Flush(window);
            Assert.Equal(6, Periods().Spacing);
            Assert.All(Periods().Children, x => Assert.Equal(57, x.Height));
        }
        finally { window.Close(); }
    }

    private static TemplatedControl Create(bool scroll, bool clock24, bool rtl)
    {
        TemplatedControl picker = scroll ? new TimeScroll() : new TimeInput();
        picker.SetValue(TimePicker.VariantProperty, TimePickerVariant.Vibrant);
        picker.SetValue(TimePicker.SelectedTimeProperty, new TimeOnly(2, 30));
        picker.SetValue(TimePicker.Is24HourProperty, clock24);
        picker.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        return picker;
    }
    private static MotionTestWindow Show(Control control)
    {
        var window = new MotionTestWindow { Width = 800, Height = 800 };
        window.Styles.Add(new Avalonia.Themes.Fluent.FluentTheme());
        window.Styles.Add(new MaterialTheme());
        control.HorizontalAlignment = HorizontalAlignment.Left; control.VerticalAlignment = VerticalAlignment.Top;
        window.Content = control; window.Show(); Flush(window); return window;
    }
    private static void Flush(Window window) { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
}
