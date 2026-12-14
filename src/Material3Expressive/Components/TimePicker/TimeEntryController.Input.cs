// Portions translated from AndroidX TimePicker.kt (f3ed195f0c9e).
// Copyright 2023 The Android Open Source Project. Licensed under Apache-2.0 (LICENSE.txt).

using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Foundation.Typography;
using static Material3Expressive.Foundation.Tokens.LocalTokenBinding;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Components;

internal sealed partial class TimeEntryController
{
    private static readonly AttachedProperty<string?> EditorNameProperty =
        AvaloniaProperty.RegisterAttached<TimeInput, TextBox, string?>("EditorName");
    private readonly TimeSelectorButton?[] _inputSelectors = new TimeSelectorButton?[2];
    private readonly TextBlock?[] _supportingLabels = new TextBlock?[2];
    private readonly InputDraft[] _drafts = [new(), new()];

    // The state shares numeric drafts across modes. Original digits and selection
    // belong to this editor and survive a layout rebuild or a change to the other field.
    private sealed class InputDraft
    {
        internal string? Text;
        internal int Number;
        internal (int Start, int End) Selection;
        internal bool IsValid = true;
        internal bool UserText;
        internal bool Pending;

        internal void ResetText(int display)
        {
            Text = DateTimeStrings.FormatNumber(display, 2);
            UserText = Pending = false;
            Selection = default;
        }
    }

    private sealed class TimeEditor : TextBox
    {
        protected override Type StyleKeyOverride => typeof(TextBox);

        static TimeEditor() =>
            AutomationProperties.HelpTextProperty.Changed.AddClassHandler<TimeEditor>(TextFieldThemeDefaults.PublishHelpChange);

        protected override AutomationPeer OnCreateAutomationPeer() => new EditorPeer(this);

        // Avalonia's native peer publishes text and property changes but its
        // IValueProvider setter assigns Text without checking editability or
        // moving the selection. Keep the native read and notification paths.
        private sealed class EditorPeer(TimeEditor editor) : TextBoxAutomationPeer(editor), IValueProvider
        {
            void IValueProvider.SetValue(string? value)
            {
                // SetText proposes the entire string, with its selection at the end.
                // Reject before TextBox can trim a newline or coerce the caret.
                var text = value ?? "";
                if (Owner.IsReadOnly || !Owner.IsEffectivelyEnabled ||
                    !TryParseProposal(text, text.Length, out _)) return;
                base.SetValue(text);
                if (Owner.Text == text) Owner.SelectionStart = Owner.SelectionEnd = text.Length;
            }
        }
    }

    private void BuildInputColumn(StackPanel column, int index, MaterialTokenKey<double> width, MaterialTokenKey<double> fieldHeight)
    {
        var draft = _drafts[index];
        // Fill the editor viewport and center the text within it. Centering a narrow
        // presenter instead loses its layout offset to SmoothScroll's composition translation.
        var field = new TimeEditor {
            [MaterialText.LineHeightStyleProperty] = LineHeightStyle.Material,
            // timeInputOnChange must still see the whole three-character proposal.
            [TextFieldThemeDefaults.MaxTextLengthProperty] = 2,
            Name = index == 0 ? "PART_HourInput" : "PART_MinuteInput", MinWidth = 0,
            Padding = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center
        };
        MaterialTextField.SetEditorTextOptions(field);
        BindDimension(field, Control.WidthProperty, width);
        TextInputOptions.SetContentType(field, TextInputContentType.Digits);
        TextInputOptions.SetReturnKeyType(field, index == 0 ? TextInputReturnKeyType.Next : TextInputReturnKeyType.Done);
        BindDimension(field, Control.HeightProperty, fieldHeight);
        field[!MaterialTextField.ShapeProperty] = owner[!TimePicker.TimeFieldShapeProperty];
        field.Classes.Add("time-field");
        field.Classes.Set("vibrant", Vibrant);
        field.Bind(StyledElement.ThemeProperty, new DynamicResourceExtension("MaterialTimeInputFieldTheme"));
        field.Bind(TextBox.CaretBrushProperty, new MultiBinding {
            Bindings = { new Binding { Source = field }, new DynamicResourceExtension(Sys.Color.Primary) },
            Converter = new TimeInputCaretBrushConverter()
        });
        field.GotFocus += (_, _) => Select((TimeSelection)index);
        // TextChanging is synchronous. TextChanged is posted after the native
        // selection settles, so another binding may run in the interval.
        field.TextChanging += (_, _) => {
            if (!_updating && _fields[index] == field) draft.Pending = field.Text != draft.Text;
        };
        field.TextChanged += (_, _) => InputChanged(field, index);
        field.PropertyChanged += (_, e) => {
            // Selection-only changes are accepted by timeInputOnChange too.
            // Keep the previous range until a replacement is accepted.
            if (!_updating && field.Text == draft.Text
                && (e.Property == TextBox.SelectionStartProperty || e.Property == TextBox.SelectionEndProperty))
                draft.Selection = (field.SelectionStart, field.SelectionEnd);
        };
        field.KeyDown += (_, e) => {
            // shouldSwitchFocusToMinute: a further digit at the end of a
            // complete, valid hour belongs to the minute editor.
            if (index == 0 && draft.IsValid && field.SelectionStart == 2 && field.Text?.Length == 2
                && e.KeySymbol is { Length: 1 } symbol && symbol[0] is >= '0' and <= '9'
                && TryParseInputNumber(field.Text, out var hour)
                && (Is24Hour ? hour is >= 0 and <= 23 : hour is >= 1 and <= 12))
            {
                Select(TimeSelection.Minute);
                _fields[1]?.Focus();
            }
            if (e.Key == Key.Enter)
            {
                if (index == 0 && draft.IsValid)
                {
                    Select(TimeSelection.Minute);
                    _fields[1]?.Focus();
                }

                e.Handled = true;
            }
        };
        field.Bind(AutomationProperties.NameProperty, field.GetObservable(EditorNameProperty), BindingPriority.Template);
        _fields[index] = field;
        // TimePickerTextField retains its editor but only exposes it for the
        // selected field. The other field is a clickable TimeSelector.
        var selector = new TimeSelectorButton {
            Name = index == 0 ? "PART_HourInputSelector" : "PART_MinuteInputSelector",
            [TextBlock.TextAlignmentProperty] = TextAlignment.Center
        };
        BindDimension(selector, Control.WidthProperty, width);
        BindDimension(selector, Control.HeightProperty, fieldHeight);
        selector[!MaterialButton.ShapeProperty] = owner[!TimePicker.TimeFieldShapeProperty];
        selector.Classes.Set("vibrant", Vibrant);
        selector.Bind(StyledElement.ThemeProperty, new DynamicResourceExtension("MaterialTimeInputSelectorTheme"));
        selector.Click += (_, _) => Select((TimeSelection)index);
        _inputSelectors[index] = selector;
        column.Children.Add(new Grid { Children = { field, selector } });

        var label = new MaterialTextBlock {
            MinLines = 2,
            Text = DateTimeStrings.Get(index == 0 ? "TimePickerHour" : "TimePickerMinute"),
            Name = index == 0 ? "PART_HourSupportingText" : "PART_MinuteSupportingText",
            HorizontalAlignment = HorizontalAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        };
        BindDimension(label, Control.WidthProperty, width);
        BindDimension(label, Control.MarginProperty, x => new Thickness(0, x[0], 0, 0), Comp.TimeInput.SupportingTextTopSpacing);
        label.Classes.Add("time-support");
        _supportingLabels[index] = label;
        column.Children.Add(label);
    }

    private void UpdateInput(TextBox box, int index, int display, bool syncInputs)
    {
        var draft = _drafts[index];
        var valueChanged = _lastValue is not { } previous
            || (index == 0 ? previous.Hour != Value.Hour : previous.Minute != Value.Minute);
        if (syncInputs && valueChanged || draft.Text is null)
        {
            draft.ResetText(display);
            draft.Number = index == 0 ? Value.Hour : Value.Minute;
            draft.IsValid = true;
        }

        // A new value for this component supersedes its own uncommitted edit.
        // A sibling update, focus move or locale refresh must not overwrite it.
        else if (draft.Pending) return;
        else if (!draft.UserText)
            draft.Text = DateTimeStrings.FormatNumber(draft.IsValid ? display : draft.Number, 2);
        box.Text = draft.Text;
        box.SelectionStart = Math.Min(draft.Selection.Start, box.Text?.Length ?? 0);
        box.SelectionEnd = Math.Min(draft.Selection.End, box.Text?.Length ?? 0);
        MaterialTextField.SetIsError(box, !draft.IsValid);
    }

    private void FocusSelectedInput()
    {
        var field = _fields[(int)Selection];
        // LaunchedEffect(selection) runs once the selected editor is composed. The
        // corresponding native focus request must wait until it is in the visual tree.
        Dispatcher.UIThread.Post(() => {
            if (field == _fields[(int)Selection] && field is { IsEffectivelyVisible: true }
                && field.IsAttachedToVisualTree()) field.Focus();
        }, DispatcherPriority.Loaded);
    }

    private static bool TryParseInputNumber(string text, out int number)
    {
        // Kotlin/JVM digitOf accepts Unicode decimal digits; .NET Int32.TryParse
        // accepts ASCII digits only, even when the culture advertises native digits.
        var digits = DateTimeStrings.NormalizeDigits(text);
        // Int32.TryParse tolerates trailing NULs, unlike Kotlin's toInt().
        return Int32.TryParse(digits, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out number)
            && !digits.EndsWith('\0');
    }

    private static bool TryParseProposal(string text, int selectionStart, out int number)
    {
        // timeInputOnChange handles overwrite-at-start before parsing. All
        // other replacements are parsed in full before reducing the text.
        if (text.Length == 3 && selectionStart == 1) text = text[..1];
        number = 0;
        return text.Length == 0 || TryParseInputNumber(text, out number) && number <= 99;
    }

    private void ChangeInputFormat()
    {
        // TextChanged is posted. Convert a pending hour with the format used
        // when the user typed it, then present the absolute hour in the new format.
        var draft = _drafts[0];
        if (draft.Pending && _fields[0] is TextBox hour) InputChanged(hour, 0, !Is24Hour);
        draft.IsValid = TimePickerState.IsValidHour(draft.Number, Is24Hour, IsPm);
        var display = draft.IsValid ? HourForDisplay : draft.Number;
        if (draft.Text is null || !TryParseInputNumber(draft.Text, out var previous) || previous != display)
            draft.ResetText(display);
        UpdatePeriods();
        Update();
    }

    private void InputChanged(TextBox field, int index, bool? inputFormat24Hour = null)
    {
        // A state or template switch can replace the field before its
        // posted TextChanged event is delivered.
        if (_updating || _fields[index] != field) return;
        var draft = _drafts[index];
        draft.Pending = false;
        string text = field.Text ?? "";
        string old = draft.Text ?? "";
        if (text == old) return;
        if (!TryParseProposal(text, field.SelectionStart, out var number))
        {
            var selection = draft.Selection;
            _updating = true;
            try { field.Text = old; field.SelectionStart = selection.Start; field.SelectionEnd = selection.End; }
            finally { _updating = false; }
            return;
        }

        draft.Text = text.Length <= 2 ? text : text[..1];
        draft.UserText = true;
        _input = true;
        try
        {
            if (index == 0)
            {
                var clock24 = inputFormat24Hour ?? Is24Hour;
                int hour = number == 12 && IsPm ? 12 : number == 12 && !clock24 ? 0 : number + (!clock24 && IsPm ? 12 : 0);
                draft.Number = hour;
                draft.IsValid = TimePickerState.IsValidHour(hour, clock24, IsPm);
                if (_state is { } state) state.SetHourInput(hour, clock24);
                else if (draft.IsValid) SetHour(hour);
                if (draft.IsValid && owner is not TimeInput { TouchExplorationEnabled: true } && (text.Length == 2
                     || (!clock24 && number is >= 2 and <= 9 && text.Length >= old.Length)))
                {
                    Select(TimeSelection.Minute);
                    _fields[1]?.Focus();
                }
            }
            else
            {
                draft.Number = number;
                draft.IsValid = TimePickerState.IsValidMinute(number);
                if (_state is { } state) state.MinuteInput = number;
                else if (draft.IsValid) SetMinute(number);
            }

            SetValidity();
            if (field.Text != draft.Text)
            {
                var start = Math.Min(field.SelectionStart, draft.Text.Length);
                var end = Math.Min(field.SelectionEnd, draft.Text.Length);
                _updating = true;
                try { field.Text = draft.Text; field.SelectionStart = start; field.SelectionEnd = end; }
                finally { _updating = false; }
            }
            draft.Selection = (field.SelectionStart, field.SelectionEnd);
        }
        finally
        {
            _input = false;
        }
    }

    private static string EditorName(int index) =>
        DateTimeStrings.Get(index == 0 ? "TimePickerHourTextField" : "TimePickerMinuteTextField");

    private void SetValidity()
    {
        for (var i = 0; i < 2; i++)
        {
            var draft = _drafts[i];
            var errorKey = i == 0
                ? Is24Hour ? "TimePicker24HourError" : "TimePickerHourError"
                : "TimePickerMinuteError";
            if (_inputSelectors[i] is { } selector && _fields[i] is TextBox field)
            {
                MaterialTextField.SetIsError(field, !draft.IsValid);
                MaterialTextField.SetErrorMessage(field, draft.IsValid ? "" : DateTimeStrings.Get(errorKey));
                var selected = (int)Selection == i;
                field.SetValue(EditorNameProperty, EditorName(i));
                field.IsVisible = selected;
                selector.IsSelected = field.IsVisible;
                selector.IsVisible = !field.IsVisible;
                selector.Classes.Set("invalid", !draft.IsValid);
                var value = i == 0 ? HourForDisplay : Value.Minute;
                if (!draft.IsValid) value = draft.Number;
                selector.ShowNumber(value);
                selector.UpdateDescription(value, i == 0, Is24Hour);
            }
            if (_supportingLabels[i] is { } label)
            {
                label.IsVisible = !Vibrant || !draft.IsValid;
                label.Classes.Set("invalid", !draft.IsValid);
                label.Text = DateTimeStrings.Get(draft.IsValid ? i == 0 ? "TimePickerHour" : "TimePickerMinute" : errorKey);
                AutomationProperties.SetAccessibilityView(label, draft.IsValid ? AccessibilityView.Raw : AccessibilityView.Content);
                AutomationProperties.SetLiveSetting(label, draft.IsValid ? AutomationLiveSetting.Off : AutomationLiveSetting.Polite);
            }
        }
        bool valid = _drafts[0].IsValid && _drafts[1].IsValid;
        switch (owner)
        {
            case TimeInput c: c.SetInputValid(valid); break;
            case TimePicker c: c.SetInputValid(valid); break;
            case TimeScroll c: c.SetInputValid(valid); break;
        }
    }

    private sealed class TimeInputCaretBrushConverter : IMultiValueConverter
    {
        public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        {
            var value = new TokenBindingConverter(Sys.Color.Primary, null, null).Convert(values, typeof(Color), null, culture);
            if (value is not Color color) return AvaloniaProperty.UnsetValue;
            // TimePickerTextField uses primary even in the error state, with the
            // first and last 10% of the native caret painted transparently.
            return new LinearGradientBrush {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops = new GradientStops {
                    new(Colors.Transparent, 0), new(Colors.Transparent, .1), new(color, .1),
                    new(color, .9), new(Colors.Transparent, .9), new(Colors.Transparent, 1)
                }
            };
        }
    }
}
