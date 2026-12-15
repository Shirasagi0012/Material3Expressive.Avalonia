using System.Globalization;
using Avalonia.Input.TextInput;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using TimePicker = Material3Expressive.Components.TimePicker;
using Material3Expressive.Styles;
using Xunit;

namespace Material3Expressive.Tests;

public sealed class TimeInputEditingTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void PeriodSelectionGroupExposesTheBoundValueAndItsTwoChoices(bool sideColumn)
    {
        var picker = new TimeInput { Is24Hour = false, SelectedTime = new(2, 30) };
        if (sideColumn) { picker.Variant = TimePickerVariant.Vibrant; picker.Toggle = new Button { Content = "Mode" }; }
        var window = Show(picker);
        try
        {
            var buttons = picker.GetVisualDescendants().OfType<TimePeriodButton>().ToArray();
            var am = ControlAutomationPeer.CreatePeerForElement(buttons[0])!;
            var pm = ControlAutomationPeer.CreatePeerForElement(buttons[1])!;
            var group = Assert.IsAssignableFrom<ISelectionProvider>(Assert.IsAssignableFrom<ISelectionItemProvider>(am).SelectionContainer);
            var peer = Assert.IsAssignableFrom<AutomationPeer>(group);
            Assert.Equal(AutomationControlType.Group, peer.GetAutomationControlType());
            Assert.Equal(DateTimeStrings.Get("TimePickerPeriodToggle"), peer.GetName());
            Assert.Contains(am, peer.GetChildren());
            Assert.Contains(pm, peer.GetChildren());
            Assert.False(group.CanSelectMultiple);
            Assert.True(group.IsSelectionRequired);
            Assert.Same(am, Assert.Single(group.GetSelection()));
            var pmChoice = Assert.IsAssignableFrom<ISelectionItemProvider>(pm);
            Assert.Same(group, pmChoice.SelectionContainer);
            pmChoice.Select(); Flush(window);
            Assert.Equal(new TimeOnly(14, 30), picker.SelectedTime);
            Assert.Same(pm, Assert.Single(group.GetSelection()));
            picker.Is24Hour = true; Flush(window);
            Assert.Empty(picker.GetVisualDescendants().OfType<TimePeriodButton>());
            if (sideColumn)
            {
                var side = picker.GetVisualDescendants().OfType<TimeSideControlLayout>().Single();
                var modeGroup = Assert.IsAssignableFrom<ISelectionProvider>(ControlAutomationPeer.CreatePeerForElement(side));
                Assert.False(modeGroup.IsSelectionRequired);
                Assert.Empty(modeGroup.GetSelection());
            }
            else Assert.Empty(picker.GetVisualDescendants().OfType<TimePeriodGroup>());
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("ar-EG", "٠٢", "٣٠", "fa-IR", "۰۵", "۰۸", true)]
    [InlineData("fa-IR", "۰۲", "۳۰", "ar-EG", "٠٥", "٠٨", false)]
    public void GeneratedTimeUsesTheCurrentLocaleAndEditsRetainTheirOriginalDigits(
        string initial, string hourText, string minuteText, string next, string updatedHour, string updatedMinute, bool shared)
    {
        var originalCulture = CultureInfo.CurrentCulture;
        var originalUiCulture = CultureInfo.CurrentUICulture;
        MotionTestWindow? window = null;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(initial);
            var picker = new TimeInput { SelectedTime = new(2, 30), Is24Hour = true };
            if (shared) picker.State = new TimePickerState(2, 30, true);
            window = Show(picker);
            Assert.Equal(hourText, Editor(picker).Text);
            picker.Selection = TimeSelection.Minute; Flush(window);
            var minute = Editor(picker);
            Assert.Equal(minuteText, minute.Text);
            var originalName = DateTimeStrings.Get("TimePickerMinuteTextField");
            Assert.Equal(originalName, AutomationProperties.GetName(minute));
            var peer = Assert.IsAssignableFrom<IValueProvider>(ControlAutomationPeer.CreatePeerForElement(minute));
            peer.SetValue("۴5"); Flush(window);
            Assert.Equal(45, picker.SelectedTime.Minute);
            Assert.Equal("۴5", minute.Text);
            peer.SetValue("x"); Flush(window);
            Assert.Equal("۴5", minute.Text);
            peer.SetValue("٧٥"); Flush(window);
            AssertMinuteError();
            minute.SelectionStart = 0; minute.SelectionEnd = 1;
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(next);
            picker.SelectedTime = new(5, 45); Flush(window);
            Assert.Equal("٧٥", minute.Text);
            Assert.Equal((0, 1), (minute.SelectionStart, minute.SelectionEnd));
            AssertMinuteError();
            Assert.False(picker.IsInputValid);
            Assert.NotEqual(originalName, DateTimeStrings.Get("TimePickerMinuteTextField"));
            Assert.Equal(DateTimeStrings.Get("TimePickerMinuteTextField"), AutomationProperties.GetName(minute));
            picker.Selection = TimeSelection.Hour; Flush(window);
            AssertMinuteError();
            Assert.Equal(updatedHour, Editor(picker).Text);
            Assert.Equal(DateTimeStrings.Get("TimePickerHourTextField"), AutomationProperties.GetName(Editor(picker)));
            picker.SelectedTime = new(5, 8); Flush(window);
            picker.Selection = TimeSelection.Minute; Flush(window);
            Assert.Equal(updatedMinute, Editor(picker).Text);
            Assert.Equal(DateTimeStrings.Get("TimePickerMinuteTextField"), AutomationProperties.GetName(Editor(picker)));
            Assert.True(picker.IsInputValid);

            void AssertMinuteError()
            {
                var label = Assert.Single(picker.GetVisualDescendants().OfType<TextBlock>(), t =>
                    t.IsEffectivelyVisible && AutomationProperties.GetLiveSetting(t) == AutomationLiveSetting.Polite);
                Assert.Equal(DateTimeStrings.Get("TimePickerMinuteError"), MaterialTextField.GetErrorMessage(minute));
                Assert.Equal(MaterialTextField.GetErrorMessage(minute), label.Text);
            }
        }
        finally
        {
            window?.Close();
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    // Pinned Skiko Paragraph.getLineMetrics for Roboto "02". CoreTextField fixes
    // its height to floor(baseline + descent), while the label uses the full line.
    // At 1x that is 51/52 or 63/64px. CenterVertically rounds the half pixel up.
    [AvaloniaTheory]
    [InlineData(TimePickerVariant.Standard, 1, 41.75, 1)]
    [InlineData(TimePickerVariant.Standard, 4, 167.0, 1)]
    [InlineData(TimePickerVariant.Vibrant, 1, 51.75, 1)]
    [InlineData(TimePickerVariant.Vibrant, 4, 207.822265625, 0)]
    public void TimeEditorUsesTheFirstLineBottomAndTheSelectorUsesTheWholeLine(
        TimePickerVariant variant, int scale, double baseline, int offset)
    {
        var picker = new TimeInput { Variant = variant, SelectedTime = new(2, 30) };
        var window = Show(picker);
        try
        {
            window.SetRenderScaling(scale);
            foreach (var selection in new[] { TimeSelection.Hour, TimeSelection.Minute })
            {
                picker.Selection = selection;
                Flush(window);
                var editor = Editor(picker).GetVisualDescendants().OfType<TextPresenter>().Single();
                var selector = picker.GetVisualDescendants().OfType<TimeSelectorButton>().Single(b => b.IsEffectivelyVisible);
                var digits = selector.GetVisualDescendants().OfType<MaterialTextBlock>().Single();
                var line = editor.TextLayout.TextLines.Single();
                Assert.Equal(baseline, line.Baseline * scale, 4);
                var active = editor.TranslatePoint(default, picker)!.Value.Y + line.Baseline;
                var inactive = digits.TranslatePoint(default, picker)!.Value.Y + digits.ArrangedLayout().FirstBaseline;
                Assert.Equal(offset, Math.Floor(active * scale + .5) - Math.Floor(inactive * scale + .5));
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void HourAndMinuteAdvertiseNumericInputAndTheirOwnSubmitActions()
    {
        var picker = new TimeInput { SelectedTime = new(2, 30) };
        var window = Show(picker);
        try
        {
            var hour = Editor(picker);
            var options = TextInputOptions.FromStyledElement(hour);
            Assert.Equal(TextInputContentType.Digits, options.ContentType);
            Assert.Equal(TextInputReturnKeyType.Next, options.ReturnKeyType);
            hour.Focus();
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Flush(window);
            options = TextInputOptions.FromStyledElement(Editor(picker));
            Assert.Equal(TimeSelection.Minute, picker.Selection);
            Assert.Equal(TextInputContentType.Digits, options.ContentType);
            Assert.Equal(TextInputReturnKeyType.Done, options.ReturnKeyType);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void PendingMinuteEditSurvivesAnUnrelatedHourUpdate(bool shared)
    {
        var input = new TimeInput { SelectedTime = new(2, 30), Is24Hour = true };
        if (shared) input.State = new TimePickerState(2, 30, true);
        var window = Show(input);
        try
        {
            input.Selection = TimeSelection.Minute;
            Flush(window);
            var minute = Editor(input);
            minute.Text = "۴5";
            input.SelectedTime = new(5, 30);
            Flush(window);
            Assert.Equal("۴5", minute.Text);
            Assert.Equal(new TimeOnly(5, 45), input.SelectedTime);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ActiveTimeEditorUsesTheSameLanguageAsItsErrorAndPeriodButtons()
    {
        var original = CultureInfo.CurrentUICulture;
        MotionTestWindow? window = null;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            var input = new TimeInput { Is24Hour = false, SelectedTime = new(2, 30) };
            window = Show(input);
            input.Selection = TimeSelection.Minute;
            Flush(window);
            var minute = Editor(input);
            minute.Text = "75";
            Flush(window);
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ar-EG");
            input.SelectedTime = new(5, 30);
            Flush(window);
            Assert.Same(minute, Editor(input));
            Assert.Equal("75", minute.Text);
            Assert.Equal(DateTimeStrings.Get("TimePickerMinuteError"), MaterialTextField.GetErrorMessage(minute));
            Assert.Equal(DateTimeStrings.Get("TimePickerMinuteTextField"), AutomationProperties.GetName(minute));
            Assert.Equal(DateTimeStrings.Get("TimePickerAM"), input.GetVisualDescendants().OfType<TimePeriodButton>().First().Content);
        }
        finally
        {
            window?.Close();
            CultureInfo.CurrentUICulture = original;
        }
    }

    [AvaloniaFact]
    public void RefreshCultureReformatsOnlyGeneratedDigitsAndLeavesOverridesAlone()
    {
        var original = CultureInfo.CurrentCulture;
        var ui = CultureInfo.CurrentUICulture;
        MotionTestWindow? window = null;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            var input = new TimeInput { SelectedTime = new(14, 30), Is24Hour = false };
            window = Show(input);
            var hour = Editor(input);
            hour.SelectionStart = 0;
            hour.SelectionEnd = 1;
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ar-EG");
            input.RefreshCulture();
            Flush(window);
            Assert.Same(hour, Editor(input));
            Assert.Equal("٠٢", hour.Text);
            Assert.Equal((0, 1), (hour.SelectionStart, hour.SelectionEnd));
            Assert.Equal(DateTimeStrings.Get("TimePickerHourTextField"), AutomationProperties.GetName(hour));
            input.Selection = TimeSelection.Minute;
            Flush(window);
            var minute = Editor(input);
            AutomationProperties.SetName(minute, "Local override");
            minute.Text = "٧5";
            // Refresh before the pending TextChanged, then after validation.
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fa-IR");
            input.RefreshCulture();
            Flush(window);
            minute.SelectionStart = 0; minute.SelectionEnd = 1;
            input.RefreshCulture();
            Flush(window);
            Assert.False(input.IsInputValid);
            Assert.Equal("٧5", minute.Text);
            Assert.Equal((0, 1), (minute.SelectionStart, minute.SelectionEnd));
            Assert.Equal("Local override", AutomationProperties.GetName(minute));
            minute.ClearValue(AutomationProperties.NameProperty);
            Assert.Equal(DateTimeStrings.Get("TimePickerMinuteTextField"), AutomationProperties.GetName(minute));
            Assert.Equal(new TimeOnly(14, 30), input.SelectedTime);
            Assert.Equal(TimeSelection.Minute, input.Selection);
        }
        finally
        {
            window?.Close();
            CultureInfo.CurrentCulture = original;
            CultureInfo.CurrentUICulture = ui;
        }
    }

    [AvaloniaTheory]
    [InlineData(false, false, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void ChangingClockFormatKeepsTheMinuteEditorInPlace(bool shared, bool side, bool vibrant)
    {
        var input = new TimeInput {
            SelectedTime = new(14, 30), Is24Hour = false, Selection = TimeSelection.Minute,
            Variant = vibrant ? TimePickerVariant.Vibrant : TimePickerVariant.Standard,
            Toggle = side ? new Button() : null
        };
        if (shared) input.State = new TimePickerState(14, 30, false, TimeSelection.Minute);
        var window = Show(input);
        try
        {
            var field = Editor(input);
            field.Text = "۷۵";
            Flush(window);
            field.SelectAll();
            Assert.True(field.IsFocused);
            foreach (var clock24 in new[] { true, false })
            {
                if (input.State is { } state) state.Is24Hour = clock24;
                else input.Is24Hour = clock24;
                Flush(window);
                Assert.Same(field, Editor(input));
                Assert.True(field.IsFocused);
                Assert.Equal("۷۵", field.SelectedText);
                Assert.False(input.IsInputValid);
                var buttons = input.GetVisualDescendants().OfType<TimePeriodButton>().ToArray();
                Assert.Equal(clock24 ? 0 : 2, buttons.Length);
                if (!clock24) Assert.True(buttons[1].IsChecked);
                if (input.Toggle is Button mode) Assert.Contains(mode, input.GetVisualDescendants());
                var selector = input.GetVisualDescendants().OfType<TimeSelectorButton>().Single(s => s.IsEffectivelyVisible);
                Assert.Equal(DateTimeStrings.FormatNumber(clock24 ? 14 : 2, 2), selector.Content);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, false, "03", 15)]
    [InlineData(true, false, "03", 15)]
    [InlineData(false, true, "09", 9)]
    [InlineData(true, true, "09", 9)]
    public void PendingHourBelongsToTheFormatItWasTypedIn(bool shared, bool clock24, string digits, int expectedHour)
    {
        var input = new TimeInput { SelectedTime = new(14, 30), Is24Hour = clock24, TouchExplorationEnabled = true };
        if (shared) input.State = new TimePickerState(14, 30, clock24);
        var window = Show(input);
        try
        {
            Editor(input).Text = digits;
            input.Is24Hour = !clock24;
            Flush(window);
            Assert.Equal(new TimeOnly(expectedHour, 30), input.SelectedTime);
            // TimeInputImpl retains the editor draft when the clock format changes.
            Assert.Equal(digits, Editor(input).Text);
            Assert.True(input.IsInputValid);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void TemplateRebuildKeepsAPendingMinuteButANewerExternalMinuteWins()
    {
        var input = new TimeInput { SelectedTime = new(2, 30), Is24Hour = true, Selection = TimeSelection.Minute };
        var window = Show(input);
        try
        {
            Editor(input).Text = "۴5";
            input.Variant = input.Variant == TimePickerVariant.Vibrant ? TimePickerVariant.Standard : TimePickerVariant.Vibrant;
            Flush(window);
            Assert.Equal("۴5", Editor(input).Text);
            Assert.Equal(45, input.SelectedTime.Minute);
            Editor(input).Text = "12";
            input.SelectedTime = new(5, 23);
            Flush(window);
            Assert.Equal(DateTimeStrings.FormatNumber(23, 2), Editor(input).Text);
            Assert.Equal(new TimeOnly(5, 23), input.SelectedTime);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("x")]
    [InlineData("100")]
    [InlineData("40\n2")]
    [InlineData("40\0")]
    public void RejectedTimeAutomationDoesNotPublishOrMoveTheCaret(string rejected)
    {
        var input = new TimeInput { SelectedTime = new(2, 30), Selection = TimeSelection.Minute };
        var window = Show(input);
        try
        {
            var editor = Editor(input);
            var provider = ControlAutomationPeer.CreatePeerForElement(editor)!.GetProvider<IValueProvider>()!;
            provider.SetValue("75");
            Flush(window);
            var presenter = editor.GetVisualDescendants().OfType<TextPresenter>().Single();
            var cursor = presenter.CursorRectangle;
            Assert.True(cursor.X > presenter.Bounds.Width / 2);
            var changes = new List<string?>();
            editor.TextChanging += (_, _) => changes.Add(editor.Text);
            provider.SetValue(rejected);
            Flush(window);
            Assert.Equal(("75", 2, 2), (editor.Text, editor.SelectionStart, editor.SelectionEnd));
            Assert.Equal(cursor, presenter.CursorRectangle);
            Assert.Empty(changes);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void TimeGradientUsesTheVisibleLineAndNotTheRoundedParagraphHeight()
    {
        var input = new TimeInput { SelectedTime = new(2, 30), Is24Hour = false };
        var window = Show(input);
        try
        {
            window.SetRenderScaling(4);
            var editor = Editor(input);
            editor.CaretBlinkInterval = TimeSpan.Zero;
            var presenter = editor.GetVisualDescendants().OfType<TextPresenter>().Single();
            presenter.ShowCaret();
            Flush(window);
            var slot = editor.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "Editor");
            Assert.Equal(207, slot.Bounds.Height * 4);
            Assert.Equal(208, presenter.TextLayout.Height * 4);
            var origin = presenter.TranslatePoint(presenter.CursorRectangle.TopLeft, window)!.Value;
            var x = (int)Math.Round(origin.X * 4);
            var y = (int)Math.Round(origin.Y * 4);
            // At 90% of 207 px the last painted pixel centre is 185.5.
            using var frame = window.CaptureRenderedFrame()!;
            var center = RenderedPixels.PixelAt(frame, x, y + 100);
            Assert.Equal(center, RenderedPixels.PixelAt(frame, x, y + 185));
            Assert.NotEqual(center, RenderedPixels.PixelAt(frame, x, y + 186));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void TimeAutomationReplacementPlacesTheCaretAtTheEndAndRejectsInvalidText()
    {
        var input = new TimeInput { SelectedTime = new(2, 30), Is24Hour = false, Selection = TimeSelection.Minute };
        var window = Show(input);
        try
        {
            var editor = Editor(input);
            var provider = ControlAutomationPeer.CreatePeerForElement(editor)!.GetProvider<IValueProvider>()!;
            provider.SetValue("75");
            Flush(window);
            Assert.Equal(("75", 2, 2), (editor.Text, editor.SelectionStart, editor.SelectionEnd));
            Assert.False(input.IsInputValid);
            Assert.Equal(30, input.SelectedTime.Minute);

            editor.SelectionStart = 1;
            editor.SelectionEnd = 0;
            provider.SetValue("x");
            Flush(window);
            Assert.Equal(("75", 1, 0), (editor.Text, editor.SelectionStart, editor.SelectionEnd));
            provider.SetValue("45");
            Flush(window);
            Assert.Equal(("45", 2, 2), (editor.Text, editor.SelectionStart, editor.SelectionEnd));
            Assert.Equal(45, input.SelectedTime.Minute);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void TimeAutomationCannotReplaceADisabledOrReadOnlyEditor(bool readOnly)
    {
        var input = new TimeInput { SelectedTime = new(2, 30), Selection = TimeSelection.Minute };
        var window = Show(input);
        try
        {
            var editor = Editor(input);
            var provider = ControlAutomationPeer.CreatePeerForElement(editor)!.GetProvider<IValueProvider>()!;
            if (readOnly) editor.IsReadOnly = true;
            else input.IsEnabled = false;
            provider.SetValue("45");
            Flush(window);
            Assert.Equal(30, input.SelectedTime.Minute);
            Assert.Equal(DateTimeStrings.FormatNumber(30, 2), editor.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void TimeFieldAnnouncesTwoDigitsWithoutTruncatingAnOverwriteProposal()
    {
        var input = new TimeInput { SelectedTime = new(2, 30), Is24Hour = false };
        var window = Show(input);
        try
        {
            var editor = Editor(input);
            Assert.Equal(0, editor.MaxLength);
            Assert.Equal(2, TextFieldThemeDefaults.GetMaxTextLength(editor));
            var peer = ControlAutomationPeer.CreatePeerForElement(editor)!;
            Assert.Contains("2", peer.GetHelpText());
            AutomationProperties.SetHelpText(editor, "Hour");
            Assert.Equal("Hour", peer.GetHelpText());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void PendingHourNotificationCannotEditReplacementTimeState()
    {
        var picker = new TimeInput { State = new TimePickerState(2, 30, false) };
        var window = Show(picker);
        try
        {
            var field = Editor(picker);
            var provider = Assert.IsAssignableFrom<IValueProvider>(ControlAutomationPeer.CreatePeerForElement(field));
            provider.SetValue("09");
            var next = new TimePickerState(15, 44, true);
            var observed = new List<int>();
            next.PropertyChanged += (_, _) => observed.Add(next.Hour);
            picker.State = next;
            Flush(window);
            Assert.All(observed, value => Assert.Equal(15, value));
            Assert.Equal(new TimeOnly(15, 44), picker.SelectedTime);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    [InlineData(true, 2)]
    public void TypingIntoAnExistingPairKeepsOnlyTheInsertedDigit(bool minute, int offset)
    {
        var picker = new TimeInput { SelectedTime = new(2, 30), Is24Hour = false,
            Selection = minute ? TimeSelection.Minute : TimeSelection.Hour };
        var window = Show(picker);
        try
        {
            var field = Editor(picker);
            field.SelectionStart = field.SelectionEnd = offset;
            window.KeyTextInput("1"); Flush(window);
            Assert.Equal("1", field.Text);
            Assert.Equal(1, field.SelectionStart);
            Assert.Equal(1, field.SelectionEnd);
            Assert.Equal(minute ? new TimeOnly(2, 1) : new TimeOnly(1, 30), picker.SelectedTime);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("007", "30", 30, true)]
    [InlineData("0001", "30", 30, true)]
    [InlineData("-1", "30", 30, true)]
    [InlineData("+1", "30", 30, true)]
    [InlineData("75", "75", 30, false)]
    [InlineData("100", "30", 30, true)]
    [InlineData("hello", "30", 30, true)]
    [InlineData("١", "١", 1, true)]
    [InlineData("１２", "１２", 12, true)]
    public void ReplacingTheSelectionAcceptsAtMostTwoDecimalDigits(string input, string text, int value, bool valid)
    {
        var picker = new TimeInput { SelectedTime = new(2, 30), Selection = TimeSelection.Minute };
        var window = Show(picker);
        try
        {
            var field = Editor(picker);
            field.SelectAll(); window.KeyTextInput(input); Flush(window);
            Assert.Equal(text, field.Text);
            Assert.Equal(value, picker.SelectedTime.Minute);
            Assert.Equal(valid, picker.IsInputValid);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReplacingAPairWithOneDigitAutoAdvancesButDeletingADigitDoesNot(bool replace)
    {
        var picker = new TimeInput { SelectedTime = new(2, 30), Is24Hour = false };
        var window = Show(picker);
        try
        {
            var field = Editor(picker);
            if (replace)
            {
                field.SelectAll();
                window.KeyTextInput("3");
            }
            else
            {
                field.SelectionStart = 0;
                field.SelectionEnd = 1;
                field.SelectedText = "";
            }
            Flush(window);
            Assert.Equal(replace ? TimeSelection.Minute : TimeSelection.Hour, picker.Selection);
            Assert.Equal(replace ? "3" : "2", field.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReplacingTheBufferWithACollapsedCursorKeepsTheLastInsertedDigit(bool clock24)
    {
        var picker = new TimeInput { SelectedTime = new(2, 30), Selection = TimeSelection.Minute,
            Is24Hour = clock24, Variant = TimePickerVariant.Vibrant };
        var window = Show(picker);
        try
        {
            var field = Editor(picker);
            Replace("007", "7", 7, true);
            Replace("0001", "7", 7, true);
            Replace("-1", "7", 7, true);
            Replace("75", "75", 7, false);
            Replace("100", "0", 0, true);
            Replace("hello", "0", 0, true);

            void Replace(string text, string expected, int minute, bool valid)
            {
                field.Clear();
                field.SelectedText = text;
                Flush(window);
                Assert.Equal(expected, field.Text);
                Assert.Equal(minute, picker.SelectedTime.Minute);
                Assert.Equal(valid, picker.IsInputValid);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void InvalidPmSelectorUsesHourInputWhileTheEditorRetainsItsDraft()
    {
        var picker = new TimeInput { SelectedTime = new(14, 30), Is24Hour = false };
        var window = Show(picker);
        try
        {
            var field = Editor(picker); field.Text = "99"; Flush(window);
            picker.Selection = TimeSelection.Minute; Flush(window);
            var selector = picker.GetVisualDescendants().OfType<Button>().Single(x => x.Name == "PART_HourInputSelector");
            Assert.Equal("111", selector.Content);
            Assert.Equal(new TimeOnly(14, 30), picker.SelectedTime);
            picker.Selection = TimeSelection.Hour; Flush(window);
            Assert.Equal("99", field.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("02", 2)]
    [InlineData("１２", 0)]
    public void DigitAtEndOfCompleteHourMovesToMinuteBeforeTextInput(string digits, int expectedHour)
    {
        var picker = new TimeInput { SelectedTime = new(2, 30), Is24Hour = false, TouchExplorationEnabled = true };
        var window = Show(picker);
        try
        {
            var hour = Editor(picker); hour.Text = digits; Flush(window);
            hour.SelectionStart = hour.SelectionEnd = 2;
            window.KeyPress(Key.D5, RawInputModifiers.None, PhysicalKey.Digit5, "5");
            window.KeyTextInput("5"); Flush(window);
            Assert.Equal(TimeSelection.Minute, picker.Selection);
            Assert.Equal("5", Editor(picker).Text);
            Assert.Equal(new TimeOnly(expectedHour, 5), picker.SelectedTime);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void BackspaceAtMinuteStartDoesNotChangeFieldOrTime()
    {
        var picker = new TimeInput { SelectedTime = new(2, 30), Selection = TimeSelection.Minute };
        var window = Show(picker);
        try
        {
            var field = Editor(picker); field.SelectionStart = field.SelectionEnd = 0;
            window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.None, null); Flush(window);
            Assert.Equal(TimeSelection.Minute, picker.Selection);
            Assert.Equal("30", field.Text);
            Assert.Equal(new TimeOnly(2, 30), picker.SelectedTime);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void RejectedReplacementRetainsThePreviousSelection()
    {
        var picker = new TimeInput { SelectedTime = new(2, 30), Selection = TimeSelection.Minute };
        var window = Show(picker);
        try
        {
            var field = Editor(picker); field.SelectAll();
            window.KeyTextInput("100"); Flush(window);
            Assert.Equal("30", field.Text);
            Assert.Equal(0, field.SelectionStart);
            Assert.Equal(2, field.SelectionEnd);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ExternalHourUpdatePreservesTheUnchangedMinuteDraftAndSelection()
    {
        var picker = new TimeInput { SelectedTime = new(2, 30), Is24Hour = true };
        var window = Show(picker);
        try
        {
            var hour = Editor(picker); hour.Text = "99"; Flush(window);
            picker.Selection = TimeSelection.Minute; Flush(window);
            var minute = Editor(picker); minute.Text = "75"; Flush(window);
            minute.SelectionStart = 0; minute.SelectionEnd = 1;
            picker.SelectedTime = new(5, 30); Flush(window);
            Assert.Equal("05", hour.Text);
            Assert.Equal("75", minute.Text);
            Assert.Equal(0, minute.SelectionStart); Assert.Equal(1, minute.SelectionEnd);
            Assert.False(picker.IsInputValid);
            Assert.False(MaterialTextField.GetIsError(hour));
            Assert.Empty(MaterialTextField.GetErrorMessage(hour)!);
            picker.SelectedTime = new(5, 45); Flush(window);
            Assert.Equal("45", minute.Text);
            Assert.True(picker.IsInputValid);
            Assert.Equal(0, minute.SelectionStart); Assert.Equal(0, minute.SelectionEnd);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void RebuildingTheEditorPreservesTheTypedPmDraftAndRecoveringCommitsNoon(bool shared)
    {
        var picker = new TimeInput { SelectedTime = new(14, 30), Is24Hour = false, TouchExplorationEnabled = true };
        if (shared) picker.State = new TimePickerState(14, 30, false);
        var window = Show(picker);
        try
        {
            var original = Editor(picker);
            original.Text = "１３";
            Flush(window);
            Assert.False(picker.IsInputValid);
            Assert.Equal(new TimeOnly(14, 30), picker.SelectedTime);
            if (shared) Assert.Equal(25, picker.State!.HourInput);

            picker.Variant = TimePickerVariant.Vibrant;
            Flush(window);
            var rebuilt = Editor(picker);
            Assert.NotSame(original, rebuilt);
            Assert.Equal("１３", rebuilt.Text);
            Assert.True(MaterialTextField.GetIsError(rebuilt));
            rebuilt.Text = "１２";
            Flush(window);
            Assert.True(picker.IsInputValid);
            Assert.Equal(new TimeOnly(12, 30), picker.SelectedTime);
            if (shared) Assert.Equal(12, picker.State!.HourInput);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void InvalidNegativeSelectorKeepsTwoDigitsInAdditionToTheSign()
    {
        // A programmatic draft may be signed even though user edits now require digits.
        var picker = new TimeInput { State = new TimePickerState(2, 30, false, TimeSelection.Minute) { MinuteInput = -1 } };
        var window = Show(picker);
        try
        {
            picker.Selection = TimeSelection.Hour; Flush(window);
            var selector = picker.GetVisualDescendants().OfType<Button>().Single(x => x.Name == "PART_MinuteInputSelector");
            Assert.Equal("-01", selector.Content);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void InactiveFieldExposesItsDisplayedValueAndRetainsApplicationAutomationOverrides()
    {
        var picker = new TimeInput { SelectedTime = new(2, 30), Is24Hour = false };
        var window = Show(picker);
        try
        {
            var button = picker.GetVisualDescendants().OfType<TimeSelectorButton>().Single(b => b.Name == "PART_MinuteInputSelector");
            var peer = ControlAutomationPeer.CreatePeerForElement(button)!;
            Assert.Equal(DateTimeStrings.Get("TimePickerMinuteSelection"), peer.GetName());
            Assert.Equal(DateTimeStrings.Get("TimePickerMinuteSuffix", null, "30"), peer.GetItemStatus());
            picker.Selection = TimeSelection.Minute; Flush(window);
            Editor(picker).Text = "75"; Flush(window);
            picker.Selection = TimeSelection.Hour; Flush(window);
            Assert.Equal(DateTimeStrings.Get("TimePickerMinuteSuffix", null, "75"), peer.GetItemStatus());
            AutomationProperties.SetName(button, "Custom action");
            AutomationProperties.SetItemStatus(button, "Custom status");
            picker.SelectedTime = new(2, 8); Flush(window);
            Assert.Equal("Custom action", peer.GetName());
            Assert.Equal("Custom status", peer.GetItemStatus());
            button.ClearValue(AutomationProperties.NameProperty);
            button.ClearValue(AutomationProperties.ItemStatusProperty);
            Assert.Equal(DateTimeStrings.Get("TimePickerMinuteSelection"), peer.GetName());
            Assert.Equal(DateTimeStrings.Get("TimePickerMinuteSuffix", null, "8"), peer.GetItemStatus());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SharedStateCarriesInvalidNumericInputAcrossModesAndRecreatesEditorText()
    {
        var state = new TimePickerState(14, 30, false);
        var input = new TimeInput { State = state };
        var window = Show(input);
        try
        {
            Editor(input).Text = "99"; Flush(window);
            Assert.Equal(111, state.HourInput);
            Assert.Equal(14, state.Hour);
            Assert.False(state.IsHourInputValid);
            input.Selection = TimeSelection.Minute;
            Flush(window);
            Editor(input).Text = "-1"; Flush(window);

            var dial = new TimePicker { State = state };
            window.Content = dial; Flush(window);
            Assert.False(dial.IsInputValid);
            Assert.Equal(TimeSelection.Minute, dial.Selection);
            dial.SelectedTime = new(14, 45);
            Assert.Equal(111, state.HourInput);
            Assert.Equal(45, state.MinuteInput);
            var scroll = new TimeScroll { State = state };
            Assert.Equal(dial.SelectedTime, scroll.SelectedTime);
            scroll.Selection = TimeSelection.Hour;
            var nextInput = new TimeInput { State = state };
            window.Content = nextInput; Flush(window);
            Assert.Equal("111", Editor(nextInput).Text);
            state.Hour = 14; Flush(window);
            Assert.True(nextInput.IsInputValid);
            Assert.Equal("02", Editor(nextInput).Text);
            Assert.Equal(new TimeOnly(14, 45), input.SelectedTime);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ReplacingStateReleasesPreviousSourceAndClearingResumesDirectBinding()
    {
        var old = new TimePickerState(6, 8, false) { MinuteInput = 75 };
        var input = new TimeInput { State = old };
        var window = Show(input);
        try
        {
            var next = new TimePickerState(18, 45, true, TimeSelection.Minute);
            input.State = next; Flush(window);
            Assert.Equal("45", Editor(input).Text);
            old.Minute = 10;
            Assert.Equal(45, input.SelectedTime.Minute);
            input.Is24Hour = false;
            Assert.False(next.Is24Hour);
            next.MinuteInput = 78;
            Assert.False(input.IsInputValid);
            input.State = null; Flush(window);
            Assert.True(input.IsInputValid);
            Assert.Equal("45", Editor(input).Text);
            next.Minute = 50;
            Assert.Equal(45, input.SelectedTime.Minute);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void InvalidHourAllowsPeriodActivationButPreventsChangeUntilDialCommitsAnExternalTime()
    {
        using var clock = new MotionTestClockScope();
        var state = new TimePickerState(14, 30, false) { HourInput = 111 };
        var dial = new TimePicker { State = state };
        var window = Show(dial);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        var am = dial.GetVisualDescendants().OfType<TimePeriodButton>().Single(b => b.IsChecked == false);
        Assert.True(am.IsEffectivelyEnabled);
        am.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(14, state.Hour);
        Assert.Equal(111, state.HourInput);
        state.Minute = 45;
        Assert.False(state.IsInputValid);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        Assert.True(state.IsInputValid);
        am.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(new TimeOnly(2, 45), state.SelectedTime);
    }

    [Fact]
    public void SavingRetainsValidFieldsAndSelectionAndRestoresMissingSelectionAsHour()
    {
        var original = new TimePickerState(16, 22, true, TimeSelection.Minute) { HourInput = 80, MinuteInput = 69 };
        var restored = new TimePickerState(original.Save());
        Assert.Equal(original.SelectedTime, restored.SelectedTime);
        Assert.True(restored.Is24Hour);
        Assert.Equal(TimeSelection.Minute, restored.Selection);
        Assert.True(restored.IsInputValid);
        Assert.Equal(TimeSelection.Hour, new TimePickerState(new TimePickerSavedState(16, 22, true)).Selection);
    }

    [Fact]
    public void StateValidatesAbsoluteHoursInCurrentPeriodAndKeepsOtherDraft()
    {
        var state = new TimePickerState(14, 58, false) { HourInput = 8, MinuteInput = 75 };
        Assert.Equal(new TimeOnly(14, 58), state.SelectedTime);
        Assert.False(state.IsInputValid);
        state.Is24Hour = true;
        Assert.True(state.IsHourInputValid);
        Assert.Equal(14, state.Hour);
        state.HourInput = 8;
        Assert.Equal(8, state.Hour);
        Assert.Equal(75, state.MinuteInput);
        state.Minute = 58;
        Assert.True(state.IsInputValid);
        Assert.Throws<ArgumentOutOfRangeException>(() => new TimePickerState(24, 0, true));
        Assert.Throws<ArgumentOutOfRangeException>(() => state.Minute = 60);
    }

    private static TextBox Editor(Control picker) => picker.GetVisualDescendants().OfType<TextBox>().Single(x => x.IsEffectivelyVisible);
    private static MotionTestWindow Show(Control control)
    {
        var window = new MotionTestWindow { Width = 800, Height = 800 };
        window.Styles.Add(new Avalonia.Themes.Fluent.FluentTheme());
        window.Styles.Add(new MaterialTheme());
        window.Content = control; window.Show(); Flush(window); return window;
    }
    private static void Flush(Window window) { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
}
