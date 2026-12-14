// Portions translated from AndroidX DatePicker.kt, DateRangePicker.kt and DateInput.kt.
// Copyright 2023 The Android Open Source Project. Licensed under Apache-2.0 (LICENSE.txt).

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.VisualTree;
using ComposeAnimation;
using static Material3Expressive.Foundation.Tokens.LocalTokenBinding;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Components;

internal sealed partial class DateEntryController
{
    private readonly List<DateInputTextBox> _inputs = [];
    private DateRange _inputSelection;

    internal bool TryFocusInput() => Mode == DatePickerDisplayMode.Input &&
        _inputs.FirstOrDefault() is { } field && field.IsAttachedToVisualTree() && field.Focus();

    private void BuildInputs()
    {
        var row = new DateInputRow();
        if (range) BindToken(row, DateInputRow.SpacingProperty, Comp.DatePickerModal.InputSpacing);
        BindToken(row, Layoutable.MarginProperty, Comp.DatePickerModal.InputMargin);
        var format = new DateInputFormat(Culture);
        for (int index = 0; index < (range ? 2 : 1); index++)
        {
            int fieldIndex = index;
            var box = new DateInputTextBox(format, fieldIndex == 0 ? () => owner.GetValue(DatePicker.AutoFocusInputProperty) : null) {
                Name = range ? index == 0 ? "PART_StartInput" : "PART_EndInput" : "PART_DateInput",
                MinWidth = 0, LineLimits = TextFieldLineLimits.SingleLine, VerticalAlignment = VerticalAlignment.Top,
                InputTransformation = new(format.TransformInput) { MaxTextLength = format.Pattern.Length }
            };
            BindToken(box, Layoutable.WidthProperty, range ? Comp.DatePickerModal.RangeInputWidth : Comp.DatePickerModal.SingleInputWidth);
            BindToken(box, DateInputTextBox.SupportingPaddingProperty, Comp.TextField.SupportingPadding);
            MaterialTextField.SetSupportingText(box, box.EmptySupport);
            TextInputOptions.SetContentType(box, TextInputContentType.Digits);
            TextInputOptions.SetReturnKeyType(box, TextInputReturnKeyType.Done);
            TextInputOptions.SetShowSuggestions(box, false);
            box.Bind(StyledElement.ThemeProperty, new DynamicResourceExtension("MaterialOutlinedTextFieldTheme"));
            string label = Text(range ? index == 0 ? "DateRangePickerStartHeadline" : "DateRangePickerEndHeadline" : "DateInputLabel");
            MaterialTextField.SetLabel(box, label);
            box.PlaceholderText = format.Pattern.ToUpperInvariant();
            // The reference label keeps the pattern audible even when digits hide the placeholder.
            box.SetValue(AutomationProperties.NameProperty, $"{label}, {box.PlaceholderText}", Avalonia.Data.BindingPriority.Template);
            box.TextChanging += (_, _) => ValidateInput(box, fieldIndex, edit: true);
            _inputs.Add(box);
            row.Children.Add(box);
        }

        _body!.Children.Add(row);
        UpdateInputs(initialize: true);
    }

    private void UpdateInputs(bool initialize = false, bool rulesChanged = false)
    {
        if (_inputs.Count == 0) return;
        var previous = _inputSelection;
        var current = Selection;
        _inputSelection = current;
        for (int i = 0; i < _inputs.Count; i++)
        {
            var box = _inputs[i];
            // Each endpoint owns its draft. A model change to the other endpoint
            // must not replace this text, undo stack, or native selection.
            var date = i == 0 ? current.Start : current.End;
            if (initialize || date != (i == 0 ? previous.Start : previous.End))
                box.SetDate(date, Culture);
            if (initialize || rulesChanged || previous != current)
                ValidateInput(box, i);
            if (current != Selection || i >= _inputs.Count || box != _inputs[i]) return;
        }
    }

    private string RejectedDateMessage(DateOnly date) => Text("DateInputInvalidNotAllowed", FormatDate(date) ?? "null");

    private void RefreshRejectedDates()
    {
        foreach (var box in _inputs)
        {
            if (box.RejectedDate is not { } date) continue;
            var error = RejectedDateMessage(date);
            MaterialTextField.SetSupportingText(box, error);
            MaterialTextField.SetErrorMessage(box, error);
        }
    }

    private void ValidateInput(DateInputTextBox box, int index, bool edit = false)
    {
        if (index >= _inputs.Count || _inputs[index] != box || edit && (_updating || box.ApplyingDate)) return;
        var before = Selection;
        var format = box.InputFormat;
        string displayText = box.Text ?? "";
        string text = new(displayText.Where(Char.IsDigit).ToArray());
        DateOnly? parsed = null, rejected = null;
        string? error = null;
        // rememberSaveable(text) revalidates every nonempty draft in the next
        // composition, including a partial value just cleared by onValueChange.
        if (text.Length == 0) error = null;
        else if (!format.TryParseDraft(text, out var date))
            error = Text("DateInputInvalidForPattern", format.Pattern.ToUpperInvariant());
        else if (date.Year < FirstYear || date.Year > LastYear)
            error = Text("DateInputInvalidYearRange",
                DateTimeStrings.LocalizeDigits(FirstYear.ToString(Culture), Culture),
                DateTimeStrings.LocalizeDigits(LastYear.ToString(Culture), Culture));
        else if (!Selectable(date))
        {
            rejected = date;
            error = RejectedDateMessage(date);
        }
        else if (range && ((index == 0 && Selection.End is { } end && date > end) ||
                     (index == 1 && Selection.Start is { } start && date < start)))
            error = Text("DateRangeInputInvalidRangeInput");
        else if (text.Length == format.Digits.Length) parsed = date;

        // Supplied predicates and formatters may replace the state, selection
        // or text while validating. Do not leave the old error on a new value.
        if (!StillCurrent()) return;
        box.RejectedDate = rejected;
        MaterialTextField.SetIsError(box, error is { });
        MaterialTextField.SetSupportingText(box, (object?)error ?? box.EmptySupport);
        MaterialTextField.SetErrorMessage(box, error ?? "");
        if (!edit || !StillCurrent()) return;

        // Suppress only the echo of this edit, including a rejected range.
        // A different value from another binding must still reach the editors.
        var requested = index == 0 ? before with { Start = parsed } : before with { End = parsed };
        _inputSelection = DatePickerStateBase.NormalizeSelection(requested, FirstYear, LastYear);
        WriteSelection(_inputSelection);

        bool StillCurrent() => index < _inputs.Count && _inputs[index] == box &&
            before == Selection && displayText == (box.Text ?? "");
    }

    private sealed class DateInputFormat
    {
        internal string Pattern { get; }
        internal string Digits { get; }
        private readonly char _delimiter;
        private readonly int _first;
        private readonly int _second;

        internal DateTimeFormatInfo CalendarFormat { get; }

        internal DateInputFormat(CultureInfo culture)
        {
            var (pattern, calendarFormat) = DesktopDateFormat.NumericInput(culture);
            CalendarFormat = calendarFormat;
            _delimiter = pattern.Contains('.') ? '.' : pattern.Contains('-') ? '-' : '/';
            var fields = Regex.Matches(pattern, "[dMy]+")
                .Select(m => m.Value[0])
                .Distinct()
                .Select(c => c == 'y' ? "yyyy" : c == 'M' ? "MM" : "dd")
                .ToArray();
            Pattern = string.Join(_delimiter, fields);
            _first = Pattern.IndexOf(_delimiter);
            _second = Pattern.LastIndexOf(_delimiter);
            Digits = string.Concat(fields);
        }

        internal bool TryParseDraft(string text, out DateOnly date)
        {
            // Desktop LegacyCalendarModelImpl uses non-lenient SimpleDateFormat.
            // Adjacent fields have fixed lengths except the final numeric field.
            // A shortened field can determine the error but never commit a date.
            int lastStart = _second - 1;
            var digits = DateTimeStrings.NormalizeDigits(text);
            if (digits.Length > lastStart && digits.Length < Digits.Length)
                digits = digits.Insert(lastStart, new string('0', Digits.Length - digits.Length));
            return DateOnly.TryParseExact(digits, Digits, CalendarFormat, DateTimeStyles.None, out date);
        }

        // Keep TextBox.Text formatted for bindings, UIA and native undo. Validate
        // typing, paste and replacement as one proposal before publishing any part.
        internal void TransformInput(TextFieldBuffer buffer)
        {
            if (buffer.Changes.Count == 0) return;
            var input = buffer.ToString();
            if (Normalize(input) is not { } formatted ||
                input != formatted && buffer.Changes.Any(edit =>
                    input.AsSpan(edit.Range.Start, edit.Range.End - edit.Range.Start).Contains(_delimiter)))
            {
                buffer.RevertAllChanges();
                return;
            }

            var selection = buffer.Selection;
            buffer.SetTextIfChanged(formatted);
            buffer.Selection = new(Map(selection.Start), Map(selection.End));

            int Map(int offset) => DisplayOffset(input.Take(offset).Count(char.IsDigit));
        }

        // DateVisualTransformation.originalToTransformed uses pattern offsets.
        internal int DisplayOffset(int original) =>
            original < _first ? original : original < _second ? original + 1 : original + 2;

        internal string? Normalize(string input)
        {
            if (input.Length > Pattern.Length || input.Any(c => !char.IsDigit(c) && c != _delimiter))
                return null;
            string digits = new(input.Where(char.IsDigit).ToArray());
            return digits.Length <= Digits.Length ? Format(digits) : null;
        }

        internal string Format(string digits)
        {
            var result = new StringBuilder(Pattern.Length);
            int index = 0;
            foreach (char c in Pattern)
            {
                if (c is 'd' or 'M' or 'y')
                {
                    if (index == digits.Length) break;
                    result.Append(digits[index++]);
                }
                else
                    result.Append(c);
            }

            return result.ToString();
        }
    }

    private sealed class DateInputTextBox(DateInputFormat format, Func<bool>? autoFocus) : StateTextField
    {
        // DateInputTextField always supplies a supporting slot, including when
        // its lambda emits no text. Keep the slot minimum without a phantom label.
        internal Border EmptySupport { get; } = new() { IsHitTestVisible = false };
        internal static readonly StyledProperty<Thickness> SupportingPaddingProperty =
            AvaloniaProperty.Register<DateInputTextBox, Thickness>("SupportingPadding");

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property != MaterialTextField.IsErrorProperty && change.Property != SupportingPaddingProperty) return;
            var padding = GetValue(SupportingPaddingProperty);
            // Deduct the support slot's own padding from this field's bottom
            // allowance. Its neighbour can stay empty or show an unrelated error.
            Margin = new Thickness(0, 0, 0, MaterialTextField.GetIsError(this) ? -padding.Top - padding.Bottom : 0);
        }

        internal DateInputFormat InputFormat => format;
        internal DateOnly? RejectedDate { get; set; }
        internal bool ApplyingDate { get; private set; }

        internal void SetDate(DateOnly? date, CultureInfo culture)
        {
            string digits = date?.ToString(format.Digits, format.CalendarFormat) ?? "";
            ApplyingDate = true;
            try
            {
                var text = format.Format(DateTimeStrings.LocalizeDigits(digits, culture));
                // Keep a local value across template coercion and start a fresh
                // undo history only for the endpoint replaced by the application.
                Text = text;
                EditingState = new(text);
            }
            finally { ApplyingDate = false; }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Handled || MaterialTextField.HandleReturnKey(this, e)) return;
            if (Text is { Length: > 0 } text && (e.KeyModifiers & ~KeyModifiers.Shift) == 0 &&
                this.FindDescendantOfType<TextPresenter>() is { PreeditText: null or "" })
            {
                bool extend = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
                if (e.Key is Key.Left or Key.Right && (SelectionStart == SelectionEnd || extend))
                {
                    bool forward = (e.Key == Key.Right) == (FlowDirection == FlowDirection.LeftToRight);
                    int from = text.Take(SelectionEnd).Count(char.IsDigit);
                    int target = Math.Clamp(from + (forward ? 1 : -1), 0, text.Count(char.IsDigit));
                    if (extend) SelectionEnd = format.DisplayOffset(target);
                    else CaretIndex = format.DisplayOffset(target);
                    e.Handled = true;
                    return;
                }

                // A delimiter is not a character of the date. Include an adjacent
                // digit in the native deletion or formatting would put it back.
                int caret = CaretIndex;
                if (!IsReadOnly && SelectionStart == SelectionEnd)
                {
                    if (e.Key == Key.Back && caret > 0 && !char.IsDigit(text[caret - 1]))
                    {
                        SelectionStart = Math.Max(0, caret - 2);
                        SelectionEnd = caret;
                    }
                    else if (e.Key == Key.Delete && caret < text.Length && !char.IsDigit(text[caret]))
                    {
                        SelectionStart = caret;
                        SelectionEnd = Math.Min(text.Length, caret + 2);
                    }
                }
            }
            base.OnKeyDown(e);
        }

        private AnimationChildScope? _focusScope;
        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            if (autoFocus?.Invoke() != true) return;
            var scope = _focusScope = AnimationScope.Get(this).CreateChild("Date input focus");
            // DateInputTextField's LaunchedEffect(Unit) uses an unscaled coroutine delay.
            _ = scope.Launch(async token => {
                if (await scope.DelayAsync(TimeSpan.FromMilliseconds(300), token)) Focus();
            });
        }

        internal void CancelPendingFocus()
        {
            _focusScope?.Dispose();
            _focusScope = null;
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            CancelPendingFocus();
            base.OnDetachedFromVisualTree(e);
        }

        // External Text assignment and native keyboard deletion bypass InsertUserText.
        protected override string? CoerceText(string? value) =>
            base.CoerceText(format.Normalize(value ?? "") ?? Text);
    }
}
