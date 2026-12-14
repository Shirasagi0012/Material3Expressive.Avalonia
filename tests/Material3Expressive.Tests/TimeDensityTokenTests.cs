using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Styles;
using Xunit;
using static Material3Expressive.Tokens.MaterialTokens;
using TimePicker = Material3Expressive.Components.TimePicker;

namespace Material3Expressive.Tests;

public class TimeDensityTokenTests
{
    [AvaloniaTheory]
    [InlineData(TimePickerVariant.Standard, TimePickerLayout.Vertical, 96d, 96d)]
    [InlineData(TimePickerVariant.Standard, TimePickerLayout.Horizontal, 96d, 96d)]
    [InlineData(TimePickerVariant.Vibrant, TimePickerLayout.Vertical, 132d, 100d)]
    [InlineData(TimePickerVariant.Vibrant, TimePickerLayout.Horizontal, 132d, 100d)]
    public void SelectorWidthUsesVariantAndHostOrientation(TimePickerVariant variant, TimePickerLayout layout,
        double portraitWidth, double landscapeWidth)
    {
        var picker = new TimePicker { Is24Hour = true, Variant = variant, Layout = layout };
        var window = Show(picker);
        try
        {
            window.Width = 600; window.Height = 800; Flush(window);
            Assert.Equal(portraitWidth, Hour().Width);
            if (layout == TimePickerLayout.Vertical)
            {
                var dial = picker.GetVisualDescendants().OfType<ClockFace>().Single();
                var numbers = Hour().GetVisualAncestors().OfType<StackPanel>().First(panel => panel.Children.Count == 3);
                Assert.Equal(dial.TranslatePoint(new Point(dial.Bounds.Width / 2, 0), picker)!.Value.X,
                    numbers.TranslatePoint(new Point(numbers.Bounds.Width / 2, 0), picker)!.Value.X, 5);
            }
            window.Width = 900; window.Height = 600; Flush(window);
            Assert.Equal(landscapeWidth, Hour().Width);
            picker.Resources[Comp.TimePicker.TimeSelectorContainerWidth] = 100d;
            picker.Resources[Comp.TimePicker.VibrantTimeSelectorContainerWidth] = 104d;
            Flush(window);
            Assert.Equal(variant == TimePickerVariant.Standard ? 100d : 104d, Hour().Width);
            picker.Is24Hour = false; Flush(window);
            window.Width = 600; window.Height = 800; Flush(window);
            Assert.Equal(variant == TimePickerVariant.Standard ? 100d : 104d, Hour().Width);
        }
        finally { window.Close(); }
        Button Hour() => picker.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_HourSelector");
    }

    [AvaloniaTheory]
    [InlineData(TimePickerLayout.Automatic)]
    [InlineData(TimePickerLayout.Vertical)]
    public void MovingAPickerUsesTheNewClientSizeWithoutWaitingForAResize(TimePickerLayout layout)
    {
        var picker = new TimePicker { Is24Hour = true, Variant = TimePickerVariant.Vibrant, Layout = layout };
        var portrait = Show(picker);
        var landscape = Show(new Border());
        try
        {
            // The same template can outlive its first host (e.g. an application-level theme).
            picker.Template = picker.Template;
            landscape.Width = 900;
            landscape.Height = 600;
            Flush(landscape);
            Assert.Equal(132, Hour().Width);
            portrait.Content = null;
            Flush(portrait);
            landscape.Content = picker;
            Flush(landscape);
            Assert.Equal(100, Hour().Width);
            var clock = picker.GetVisualDescendants().OfType<ClockFace>().Single();
            Assert.Equal(layout == TimePickerLayout.Automatic ? Orientation.Horizontal : Orientation.Vertical,
                Assert.IsType<StackPanel>(clock.GetVisualParent()).Orientation);

            landscape.Content = null;
            Flush(landscape);
            portrait.Content = picker;
            Flush(portrait);
            Assert.Equal(132, Hour().Width);
        }
        finally
        {
            landscape.Close();
            portrait.Close();
        }

        Button Hour() => picker.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_HourSelector");
    }

    [AvaloniaFact]
    public void StandardSeparatorFollowsLocalTextStyleAndThePeriodSlotHeight()
    {
        var input = new TimeInput { Variant = TimePickerVariant.Standard, Is24Hour = false };
        var window = Show(input);
        try
        {
            var editor = input.GetVisualDescendants().OfType<TextBox>().Single(e => e.IsEffectivelyVisible);
            var separator = input.GetVisualDescendants().OfType<TextBlock>().Single(x => x.Classes.Contains("time-separator"));
            var period = input.GetVisualDescendants().OfType<TimePeriodGroup>().Single();
            Assert.Equal(45, editor.FontSize);
            Assert.Equal(editor.FontSize, separator.FontSize);
            input.Resources[Comp.TimeInput.PeriodSelectorContainerHeight] = 78d;
            input.Resources[Comp.TimeInput.TimeFieldLabelTextFont] = new TokenRef(Sys.TypeScale.TitleLarge.Style);
            Flush(window);
            Assert.Equal(22, separator.FontSize);
            Assert.Equal(editor.FontSize, separator.FontSize);
            Assert.Equal(72, editor.Height);
            Assert.Equal(78, period.Height);
            Assert.Equal(78, Assert.IsType<Material3Expressive.Foundation.MaterialCenter>(separator.Parent).Height);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void InputDimensionsFollowAliasesWithoutReplacingFocusedInvalidDraft()
    {
        var input = new TimeInput { Is24Hour = false };
        var intermediate = new MaterialTokenKey<double>("test.time.height-alias");
        var height = new MaterialTokenKey<double>("test.time.height");
        input.Resources[Comp.TimeInput.TimeFieldContainerHeight] = new TokenRef(intermediate);
        input.Resources[intermediate] = new TokenRef(height);
        input.Resources[height] = 88d;
        input.Resources[Comp.TimeInput.PeriodSelectorSpacing] = 8d;
        var window = Show(input);
        try
        {
            var hour = input.GetVisualDescendants().OfType<TextBox>().Single(x => x.Name == "PART_HourInput");
            var separator = input.GetVisualDescendants().OfType<TextBlock>().Single(x => x.Classes.Contains("time-separator"));
            var period = input.GetVisualDescendants().OfType<StackPanel>().Single(x => x.Children.Count == 2 && x.Children.All(c => c is Button));
            Assert.Equal(88d, hour.Height);
            Assert.Equal(88d, period.Height);
            Assert.All(period.Children, x => Assert.Equal(40d, x.Height));
            hour.Focus();
            hour.Text = "99";
            Flush(window);
            Assert.False(input.IsInputValid);
            hour.SelectionStart = 0;
            hour.SelectionEnd = 1;
            var caret = hour.CaretIndex;
            input.Resources[height] = 95d;
            input.Resources[Comp.TimeInput.PeriodSelectorSpacing] = 5d;
            Flush(window);
            Assert.Same(hour, input.GetVisualDescendants().OfType<TextBox>().Single(x => x.Name == "PART_HourInput"));
            Assert.Equal("99", hour.Text);
            Assert.True(hour.IsFocused);
            Assert.Equal(caret, hour.CaretIndex);
            Assert.Equal(0, hour.SelectionStart);
            Assert.Equal(1, hour.SelectionEnd);
            Assert.Equal(95d, hour.Height);
            Assert.Equal(95d, period.Height);
            Assert.All(period.Children, x => Assert.Equal(45d, x.Height));
            // DisplaySeparator is a fixed-height Box centering the trimmed line.
            // A static 15 DIP inset only worked for the old 64 DIP assumption.
            var slot = Assert.IsType<Material3Expressive.Foundation.MaterialCenter>(separator.Parent);
            Assert.Equal(95d, slot.Height);
            Assert.Equal(95d, slot.Bounds.Height);
            Assert.Equal(Math.Floor((95d - separator.Bounds.Height) / 2 + .5), separator.Bounds.Y);
            Assert.Equal(-4, Assert.IsType<Avalonia.Media.TranslateTransform>(separator.RenderTransform).Y);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ClockDimensionsUpdateLabelMeasureAndPreserveNormalizedRadii()
    {
        var picker = new TimePicker { Is24Hour = true, Layout = TimePickerLayout.Vertical };
        picker.Resources[Comp.TimePicker.ClockDialContainerSize] = 320d;
        picker.Resources[Comp.TimePicker.ClockDialLabelContainerSize] = 40d;
        var window = Show(picker);
        try
        {
            var face = picker.GetVisualDescendants().OfType<ClockFace>().Single();
            var labels = face.Labels.ToArray();
            Assert.Equal(320d, face.Width);
            Assert.Equal(new Size(40, 40), labels[0].Bounds.Size);
            var surface = labels[0].GetVisualDescendants().OfType<MaterialSurface>().Single();
            Assert.Equal(new CornerRadius(20), surface.EffectiveCornerRadius);
            Assert.Equal(LayoutHelper.RoundLayoutValue(160d - 101 * 320d / 256 - 20,
                LayoutHelper.GetLayoutScale(labels[0])), labels[0].Bounds.Y, 6);
            picker.Resources[Comp.TimePicker.ClockDialContainerSize] = 288d;
            picker.Resources[Comp.TimePicker.ClockDialLabelContainerSize] = 36d;
            Flush(window);
            Assert.Same(face, picker.GetVisualDescendants().OfType<ClockFace>().Single());
            Assert.Equal(new Size(36, 36), labels[0].Bounds.Size);
            Assert.Equal(new CornerRadius(18), surface.EffectiveCornerRadius);
            Assert.Equal(LayoutHelper.RoundLayoutValue(144d - 101 * 288d / 256 - 18,
                LayoutHelper.GetLayoutScale(labels[0])), labels[0].Bounds.Y, 6);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ScrollItemTokenIsLocalToTimeScrollAndUpdatesExistingPanels()
    {
        var scroll = new TimeScroll { Is24Hour = true };
        scroll.Resources[Comp.TimeScroll.ItemHeight] = 32d;
        var window = Show(scroll);
        try
        {
            var panels = scroll.GetVisualDescendants().OfType<ScrollField>().ToArray();
            Assert.Equal(2, panels.Length);
            Assert.All(panels, x => Assert.Equal(32d, x.ItemHeight));
            scroll.Resources[Comp.TimeScroll.ItemHeight] = 48d;
            Flush(window);
            Assert.All(panels, x => Assert.Equal(48d, x.ItemHeight));
            Assert.Equal(panels, scroll.GetVisualDescendants().OfType<ScrollField>().ToArray());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void DialogPaddingAndActionsSpacingUpdateBothMeasurementAndPlacement()
    {
        using var clock = new MotionTestClockScope();
        var content = new Border { Width = 300, Height = 100 };
        var dialog = new TimePickerDialog {
            Content = content, Title = new Border { Width = 80, Height = 20 },
            ConfirmButton = new Border { Width = 60, Height = 40 },
            DismissButton = new Border { Width = 60, Height = 40 },
            IsOpen = true, AnimateTransition = false
        };
        dialog.Resources[Comp.TimePickerDialog.HorizontalPadding] = 30d;
        dialog.Resources[Comp.TimePickerDialog.VerticalPadding] = 18d;
        dialog.Resources[Comp.TimePickerDialog.ActionsSpacing] = 12d;
        var window = DialogTests.Show(new Grid { Children = { dialog } });
        try
        {
            var layout = window.GetVisualDescendants().OfType<TimePickerDialogLayout>().Single();
            var actions = window.GetVisualDescendants().OfType<TimePickerDialogActions>().Single();
            Assert.Equal(new Size(360, 196), layout.DesiredSize);
            Assert.Equal(new Point(30, 38), layout.Children[1].Bounds.Position);
            Assert.Equal(12d, actions.Spacing);
            dialog.Resources[Comp.TimePickerDialog.HorizontalPadding] = 20d;
            dialog.Resources[Comp.TimePickerDialog.VerticalPadding] = 26d;
            dialog.Resources[Comp.TimePickerDialog.ActionsSpacing] = 4d;
            Flush(window);
            Assert.Equal(new Size(340, 212), layout.DesiredSize);
            Assert.Equal(new Point(20, 46), layout.Children[1].Bounds.Position);
            Assert.Equal(4d, actions.Spacing);
        }
        finally { window.Close(); }
    }

    private static MotionTestWindow Show(Control control)
    {
        var window = new MotionTestWindow { Width = 800, Height = 800 };
        window.Styles.Add(new Avalonia.Themes.Fluent.FluentTheme());
        window.Styles.Add(new MaterialTheme());
        control.HorizontalAlignment = HorizontalAlignment.Left;
        control.VerticalAlignment = VerticalAlignment.Top;
        window.Content = control;
        window.Show();
        Flush(window);
        return window;
    }

    private static void Flush(Window window) { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
}
