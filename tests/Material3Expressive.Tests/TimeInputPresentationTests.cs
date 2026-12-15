using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Typography;
using Material3Expressive.Styles;
using Xunit;

namespace Material3Expressive.Tests;

public sealed class TimeInputPresentationTests
{
    [AvaloniaTheory]
    [InlineData("he-IL")]
    [InlineData("ar-EG")]
    [InlineData("fa-IR")]
    [InlineData("ur-PK")]
    public void LocalizedHintsUseTheNumericRowDirectionAndHonorExplicitAlignment(string locale)
    {
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(locale);
        try
        {
            var picker = new TimeInput { Is24Hour = true };
            var window = Show(picker);
            try
            {
                var label = Part<MaterialTextBlock>(picker, "HourSupportingText");
                Assert.Equal(FlowDirection.LeftToRight, label.FlowDirection);
                Assert.Equal(0, Assert.Single(label.TextLayout.TextLines).Start, 5);
                label.TextAlignment = TextAlignment.Right;
                Flush(window);
                var line = Assert.Single(label.TextLayout.TextLines);
                Assert.Equal(label.Bounds.Width, line.Start + line.Width, 5);
            }
            finally { window.Close(); }
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }

    [AvaloniaTheory]
    [InlineData(1.3)]
    [InlineData(4)]
    public void SupportingTextMeasuresEachWrappedLineBeforeReservingTheTwoLineMinimum(double scale)
    {
        var label = new TimeInputSupportingText
        {
            FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            FontSize = 12, LineHeight = 16, MinLines = 2, Width = 40,
            TextWrapping = TextWrapping.Wrap, Text = "س"
        };
        var window = new Window { Width = 160, Height = 120, Content = new StackPanel { Children = { label } } };
        window.SetRenderScaling(scale);
        try
        {
            window.Show();
            Flush(window);
            var minimum = Math.Round(2 * 16 * scale);
            var first = label.ParagraphHeight * scale;
            var primary = new Typeface(label.FontFamily).GlyphTypeface;
            var actual = Assert.Single(label.TextLayout.TextLines.Single().TextRuns.OfType<ShapedTextRun>())
                .ShapedBuffer.GlyphTypeface;
            // Missing or unreadable fallback faces keep native, unrounded line metrics.
            var native = primary == actual || SkiaTypefaceMetrics.For(primary).Ascent <= 0 ||
                SkiaTypefaceMetrics.For(actual).Ascent <= 0;
            var digits = native ? 16 * scale : Math.Round(16 * scale);
            Assert.Equal(minimum, label.Bounds.Height * scale, 5);
            foreach (var text in new[] { "س 01234", "01234 س" })
            {
                label.Text = text;
                Flush(window);
                Assert.Equal(2, label.TextLayout.TextLines.Count);
                Assert.Equal(first + digits, label.ParagraphHeight * scale, 5);
                Assert.Equal(Math.Max(minimum, first + digits), label.Bounds.Height * scale, 5);
            }
            label.Text = "01234";
            Flush(window);
            Assert.Equal(16, label.ParagraphHeight);
            Assert.Equal(minimum, label.Bounds.Height * scale, 5);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("ar-EG", 3)]
    [InlineData("fa-IR", 0)]
    public void SupportingTextSpacesOnlyTheNonCursiveGlyphs(string locale, int spacedGlyphs)
    {
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(locale);
        try
        {
            var picker = new TimeInput { Selection = TimeSelection.Minute, SelectedTime = new(2, 30), Is24Hour = true };
            var width = Tokens.MaterialTokens.Comp.TimeInput.TimeFieldContainerWidth;
            picker.Resources[width] = 240d;
            var window = Show(picker);
            try
            {
                var editor = Part<TextBox>(picker, "MinuteInput");
                editor.Text = "٧٥";
                Flush(window);
                var label = Part<MaterialTextBlock>(picker, "MinuteSupportingText");
                Assert.Equal(MaterialTextField.GetErrorMessage(editor), label.Text);
                label.LetterSpacing = 0;
                Flush(window);
                var natural = Assert.Single(label.TextLayout.TextLines).Width;
                label.LetterSpacing = 1;
                Flush(window);
                var line = Assert.Single(label.TextLayout.TextLines);
                // Arabic uses three ASCII digits in separate BiDi regions. Persian
                // digits share the Arabic script, including in an even-level region.
                Assert.Equal(natural + spacedGlyphs, line.Width, 5);
                Assert.Equal(0, line.Start, 5);
                Assert.Equal(2 * label.LineHeight, label.Bounds.Height);

                picker.Resources[width] = Math.Ceiling(natural + spacedGlyphs);
                Flush(window);
                Assert.Single(label.TextLayout.TextLines);
                picker.Resources[width] = Math.Floor(natural * .75);
                Flush(window);
                Assert.True(label.TextLayout.TextLines.Count > 1);
                Assert.Equal(MaterialTextField.GetErrorMessage(editor), label.Text);
            }
            finally { window.Close(); }
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }

    [AvaloniaFact]
    public void VibrantFocusBorderFadesFromTransparentBlack()
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimeInput { Variant = TimePickerVariant.Vibrant };
        picker.Resources[Tokens.MaterialTokens.Sys.Color.Primary] = Colors.Black;
        var window = Show(picker);
        try
        {
            var editor = Part<TextBox>(picker, "HourInput");
            var outline = editor.GetVisualDescendants().OfType<TextFieldDecoration>().Single()
                .GetVisualDescendants().OfType<SurfaceOutline>().Single();
            clock.SendFrame(TimeSpan.Zero);
            clock.SendFrame(TimeSpan.FromMilliseconds(16));
            clock.SendFrame(TimeSpan.FromMilliseconds(32));
            var color = Assert.IsAssignableFrom<ISolidColorBrush>(outline.BorderBrush).Color;
            Assert.InRange(color.A, (byte)1, (byte)254);
            Assert.Equal(Color.FromArgb(color.A, 0, 0, 0), color);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("zh-CN", "小时值必须介于 1 到 12 间")]
    [InlineData("pt-PT", "A hora tem de ser 1-12")]
    [InlineData("id-ID", "Jam harus antara 1—12")]
    public void RegionalErrorIsPresentedByTheRealEditorAndLiveRegion(string cultureName, string expected)
    {
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
        try
        {
            var picker = new TimeInput { Is24Hour = false, SelectedTime = new(2, 30) };
            var window = Show(picker);
            try
            {
                var editor = Part<TextBox>(picker, "HourInput");
                editor.Text = "99"; Flush(window);
                var label = Part<TextBlock>(picker, "HourSupportingText");
                Assert.Equal(expected, label.Text);
                Assert.Equal(expected, MaterialTextField.GetErrorMessage(editor));
                Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(label));
            }
            finally { window.Close(); }
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }

    [AvaloniaTheory]
    [InlineData(TimeSelection.Hour)]
    [InlineData(TimeSelection.Minute)]
    public void OnlySelectedFieldIsAnEditor_AndReceivesInitialFocus(TimeSelection selection)
    {
        var picker = new TimeInput { SelectedTime = new(2, 30), Selection = selection };
        var window = Show(picker);
        try
        {
            var hour = Part<TextBox>(picker, "HourInput");
            var minute = Part<TextBox>(picker, "MinuteInput");
            Assert.Equal(selection == TimeSelection.Hour, hour.IsVisible);
            Assert.Equal(selection == TimeSelection.Minute, minute.IsVisible);
            var editor = selection == TimeSelection.Hour ? hour : minute;
            Assert.True(editor.IsFocused);
            Assert.Equal(editor.SelectionStart, editor.SelectionEnd);
            var selector = Part<Button>(picker, selection == TimeSelection.Hour ? "MinuteInputSelector" : "HourInputSelector");
            Assert.True(selector.IsVisible);
            var point = selector.TranslatePoint(new Point(selector.Bounds.Width / 2, selector.Bounds.Height / 2), window)!.Value;
            window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left); Flush(window);
            Assert.False(editor.IsVisible);
            Assert.True((selection == TimeSelection.Hour ? minute : hour).IsFocused);
            Assert.Equal(new TimeOnly(2, 30), picker.SelectedTime);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void SupportingTextFollowsVariantValidityAndHourFormat(bool vibrant, bool clock24)
    {
        var picker = new TimeInput { SelectedTime = new(2, 30), Is24Hour = clock24,
            Variant = vibrant ? TimePickerVariant.Vibrant : TimePickerVariant.Standard };
        var window = Show(picker);
        try
        {
            var hour = Part<TextBox>(picker, "HourInput");
            var label = Part<TextBlock>(picker, "HourSupportingText");
            Assert.Equal(!vibrant, label.IsVisible);
            Assert.Equal(AccessibilityView.Raw, AutomationProperties.GetAccessibilityView(label));
            hour.Text = "99"; Flush(window);
            Assert.False(picker.IsInputValid);
            Assert.True(label.IsVisible);
            Assert.Equal(DateTimeStrings.Get(clock24 ? "TimePicker24HourError" : "TimePickerHourError"), label.Text);
            Assert.Equal(label.Text, MaterialTextField.GetErrorMessage(hour));
            Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(label));
            Assert.True(label.Bounds.Height >= label.LineHeight * 2);
            Assert.Equal(new TimeOnly(2, 30), picker.SelectedTime);
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.None, null); Flush(window);
            Assert.Equal(TimeSelection.Hour, picker.Selection);
            picker.Selection = TimeSelection.Minute; Flush(window);
            Assert.Equal("99", Part<Button>(picker, "HourInputSelector").Content);
            picker.Selection = TimeSelection.Hour; Flush(window);
            Assert.Equal("99", hour.Text);
            hour.Text = "01"; Flush(window);
            Assert.True(picker.IsInputValid);
            Assert.Equal(!vibrant, label.IsVisible);
            Assert.Equal(AutomationLiveSetting.Off, AutomationProperties.GetLiveSetting(label));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, "2", TimeSelection.Minute)]
    [InlineData(true, "2", TimeSelection.Hour)]
    [InlineData(false, "11", TimeSelection.Minute)]
    [InlineData(true, "11", TimeSelection.Hour)]
    public void TouchExplorationSuppressesAutomaticAdvancement(bool exploration, string digits, TimeSelection expected)
    {
        var picker = new TimeInput { SelectedTime = new(1, 30), Is24Hour = false, TouchExplorationEnabled = exploration };
        var window = Show(picker);
        try
        {
            var hour = Part<TextBox>(picker, "HourInput");
            hour.SelectAll(); window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.None, null); Flush(window);
            window.KeyTextInput(digits); Flush(window);
            Assert.Equal(expected, picker.Selection);
            Assert.Equal(int.Parse(digits, CultureInfo.InvariantCulture), picker.SelectedTime.Hour);
            if (exploration)
            {
                window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.None, null); Flush(window);
                Assert.Equal(TimeSelection.Minute, picker.Selection);
                Assert.True(Part<TextBox>(picker, "MinuteInput").IsFocused);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void QueuedSelectionFocusCannotStealFocusAfterDetachment()
    {
        var picker = new TimeInput();
        var window = Show(picker);
        try
        {
            picker.Selection = TimeSelection.Minute;
            var replacement = new TextBox();
            window.Content = replacement; window.UpdateLayout(); replacement.Focus(); Flush(window);
            Assert.True(replacement.IsFocused);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TimeSelectorsExposeControlledRadioSelectionToAutomation(bool dial)
    {
        Control picker = dial ? new Material3Expressive.Components.TimePicker { SelectedTime = new(2, 30) }
            : new TimeInput { SelectedTime = new(2, 30) };
        var window = Show(picker);
        try
        {
            var button = Part<Button>(picker, dial ? "MinuteSelector" : "MinuteInputSelector");
            var peer = ControlAutomationPeer.CreatePeerForElement(button)!;
            Assert.Equal(AutomationControlType.RadioButton, peer.GetAutomationControlType());
            var selection = Assert.IsAssignableFrom<ISelectionItemProvider>(peer);
            Assert.False(selection.IsSelected);
            selection.Select(); Flush(window);
            Assert.Equal(TimeSelection.Minute, picker.GetValue(Material3Expressive.Components.TimePicker.SelectionProperty));
            Assert.True(selection.IsSelected);
            selection.RemoveFromSelection(); Flush(window);
            Assert.True(selection.IsSelected);
            Assert.Equal(new TimeOnly(2, 30), picker.GetValue(Material3Expressive.Components.TimePicker.SelectedTimeProperty));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ErrorCaretStillFollowsTheLocalPrimaryColor(bool vibrant)
    {
        var picker = new TimeInput { Variant = vibrant ? TimePickerVariant.Vibrant : TimePickerVariant.Standard };
        var key = Tokens.MaterialTokens.Sys.Color.Primary;
        picker.Resources[key] = Colors.Magenta;
        var window = Show(picker);
        try
        {
            var field = Part<TextBox>(picker, "HourInput");
            field.Text = "99"; Flush(window);
            Assert.False(picker.IsInputValid);
            var brush = Assert.IsType<LinearGradientBrush>(field.CaretBrush);
            Assert.All(brush.GradientStops.Where(s => s.Color.A > 0), s => Assert.Equal(Colors.Magenta, s.Color));
            picker.Resources[key] = Colors.Lime; Flush(window);
            brush = Assert.IsType<LinearGradientBrush>(field.CaretBrush);
            Assert.All(brush.GradientStops.Where(s => s.Color.A > 0), s => Assert.Equal(Colors.Lime, s.Color));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ChangingTimeFieldShapeKeepsTheFocusedDraftAndUpdatesBothSelectors()
    {
        var picker = new TimeInput { Variant = TimePickerVariant.Vibrant, SelectedTime = new(2, 30) };
        var window = Show(picker);
        try
        {
            var editor = Part<TextBox>(picker, "HourInput");
            editor.Text = "99";
            Flush(window);
            var selector = Part<Button>(picker, "MinuteInputSelector");
            var surface = selector.GetVisualDescendants().OfType<MaterialSurface>().First();
            var cut = new Material3Expressive.Foundation.Rendering.CutCornerShape(18);
            picker.TimeFieldShape = cut;
            Flush(window);
            Assert.Same(cut, MaterialTextField.GetShape(editor));
            Assert.Same(cut, surface.Shape);
            Assert.True(editor.IsFocused);
            Assert.Equal("99", editor.Text);
            Assert.False(picker.IsInputValid);
            picker.TimeFieldShape = null;
            Flush(window);
            Assert.Null(MaterialTextField.GetShape(editor));
            Assert.Null(surface.Shape);
            Assert.Equal(new TimeOnly(2, 30), picker.SelectedTime);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void UnfocusedVibrantEditorUsesTransparentBlackAsTheAnimatedEndpoint()
    {
        var mode = new Button();
        var input = new TimeInput { Variant = TimePickerVariant.Vibrant, Toggle = mode };
        var window = Show(input);
        try
        {
            Assert.True(mode.Focus());
            Flush(window);
            var field = Part<TextBox>(input, "HourInput");
            Assert.False(field.IsFocused);
            Assert.Equal(Color.FromUInt32(0), Assert.IsAssignableFrom<ISolidColorBrush>(field.BorderBrush).Color);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(TimePickerVariant.Standard)]
    [InlineData(TimePickerVariant.Vibrant)]
    public void PeriodButtonsStartAtTheTopOfTheNumericFieldDespiteSupportingText(TimePickerVariant variant)
    {
        var input = new TimeInput { Variant = variant, SelectedTime = new TimeOnly(2, 30), Is24Hour = false };
        var window = Show(input);
        try
        {
            var hour = Part<TextBox>(input, "HourInput");
            var periods = input.GetVisualDescendants().OfType<TimePeriodGroup>().Single();
            hour.Text = "99";
            Flush(window);
            Assert.False(input.IsInputValid);
            Assert.Equal(hour.TranslatePoint(default, input)!.Value.Y, periods.TranslatePoint(default, input)!.Value.Y);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SupportingTextReservesTwoLinesWithAutomaticLineHeight()
    {
        var picker = new TimeInput();
        var window = Show(picker);
        try
        {
            var label = Part<TextBlock>(picker, "HourSupportingText");
            label.LineHeight = double.NaN; Flush(window);
            Assert.True(label.Bounds.Height >= label.FontSize * 2);
            label.FontSize = 24; Flush(window);
            Assert.True(label.Bounds.Height >= 48);
        }
        finally { window.Close(); }
    }

    private static T Part<T>(Control picker, string name) where T : Control =>
        picker.GetVisualDescendants().OfType<T>().Single(c => c.Name == "PART_" + name);
    private static MotionTestWindow Show(Control control)
    {
        var window = new MotionTestWindow { Width = 800, Height = 800 };
        window.Styles.Add(new Avalonia.Themes.Fluent.FluentTheme());
        window.Styles.Add(new MaterialTheme());
        window.Content = control; window.Show(); Flush(window); return window;
    }
    private static void Flush(Window window) { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
}
