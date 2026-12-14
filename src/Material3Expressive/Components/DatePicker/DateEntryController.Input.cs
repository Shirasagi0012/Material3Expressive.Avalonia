// Portions translated from AndroidX DatePicker.kt, DateRangePicker.kt and DateInput.kt.
// Copyright 2023 The Android Open Source Project. Licensed under Apache-2.0 (LICENSE.txt).

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.VisualTree;
using ComposeAnimation;
using static Material3Expressive.Foundation.Tokens.LocalTokenBinding;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Components;

internal sealed partial class DateEntryController
{
    private readonly List<DateInputTextBox> _inputs = [];
    private bool _writingInput;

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
                MinWidth = 0, MaxLength = format.Pattern.Length, VerticalAlignment = VerticalAlignment.Top
            };
            MaterialTextField.SetEditorTextOptions(box);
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
            box.AddHandler(InputElement.KeyDownEvent, (_, e) => {
                // Separators belong to the display. Native deletion must also remove a digit,
                // otherwise formatting would put a just-deleted separator straight back.
                if ((e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0
                 || box.SelectionStart != box.SelectionEnd || box.Text is not { } text) return;
                int caret = box.CaretIndex;
                if (e.Key == Key.Back && caret > 0 && !Char.IsDigit(text[caret - 1]))
                {
                    box.SelectionStart = Math.Max(0, caret - 2);
                    box.SelectionEnd = caret;
                }
                else if (e.Key == Key.Delete && caret < text.Length && !Char.IsDigit(text[caret]))
                {
                    box.SelectionStart = caret;
                    box.SelectionEnd = Math.Min(text.Length, caret + 2);
                }
            }, RoutingStrategies.Tunnel);
            box.TextChanged += (_, _) => InputChanged(box, fieldIndex, format);
            _inputs.Add(box);
            row.Children.Add(box);
        }

        _body!.Children.Add(row);
        UpdateInputs();
    }

    private void UpdateInputs()
    {
        _writingInput = true;
        try
        {
            var format = new DateInputFormat(Culture);
            for (int i = 0; i < _inputs.Count; i++)
            {
                var date = i == 0 ? Selection.Start : Selection.End;
                string text = date?.ToString(format.Digits, format.CalendarFormat) ?? "";
                _inputs[i].Text = format.Format(DateTimeStrings.LocalizeDigits(text, Culture));
                _inputs[i].CaretIndex = _inputs[i].Text!.Length;
            }
        }
        finally
        {
            _writingInput = false;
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

    private void InputChanged(DateInputTextBox box, int index, DateInputFormat format)
    {
        // TextBox posts TextChanged. A state or mode switch can retire this editor
        // before its notification arrives, even while the outgoing view is visible.
        if (_writingInput || _updating || index >= _inputs.Count || _inputs[index] != box) return;
        box.MapEditPositions();
        string displayText = box.Text ?? "";
        string text = new(displayText.Where(Char.IsDigit).ToArray());
        DateOnly? parsed = null;
        string? error = null;
        box.RejectedDate = null;
        if (text.Length == 0 || text.Length < format.Digits.Length) error = null;
        else if (!DateOnly.TryParseExact(DateTimeStrings.NormalizeDigits(text), format.Digits,
                     format.CalendarFormat, DateTimeStyles.None, out DateOnly date))
            error = Text("DateInputInvalidForPattern", format.Pattern.ToUpperInvariant());
        else if (date.Year < FirstYear || date.Year > LastYear)
            error = Text("DateInputInvalidYearRange",
                DateTimeStrings.LocalizeDigits(FirstYear.ToString(Culture), Culture),
                DateTimeStrings.LocalizeDigits(LastYear.ToString(Culture), Culture));
        else if (!Selectable(date))
        {
            box.RejectedDate = date;
            error = RejectedDateMessage(date);
        }
        else if (range && ((index == 0 && Selection.End is { } end && date > end) ||
                     (index == 1 && Selection.Start is { } start && date < start)))
            error = Text("DateRangeInputInvalidRangeInput");
        else parsed = date;
        MaterialTextField.SetIsError(box, error is { });
        MaterialTextField.SetSupportingText(box, (object?)error ?? box.EmptySupport);
        MaterialTextField.SetErrorMessage(box, error ?? "");
        _writingInput = true;
        try
        {
            var value = text.Length == format.Digits.Length ? parsed : null;
            WriteSelection(index == 0 ? new DateRange(value, Selection.End) : new DateRange(Selection.Start, value));
        }
        finally
        {
            _writingInput = false;
        }
    }

    private sealed class DateInputFormat
    {
        internal string Pattern { get; }
        internal string Digits { get; }

        internal DateTimeFormatInfo CalendarFormat { get; }

        internal DateInputFormat(CultureInfo culture)
        {
            var (pattern, calendarFormat) = DesktopDateFormat.NumericInput(culture);
            CalendarFormat = calendarFormat;
            var delimiter = pattern.Contains('.') ? '.' : pattern.Contains('-') ? '-' : '/';
            var fields = Regex.Matches(pattern, "[dMy]+")
                .Select(m => m.Value[0])
                .Distinct()
                .Select(c => c == 'y' ? "yyyy" : c == 'M' ? "MM" : "dd")
                .ToArray();
            Pattern = string.Join(delimiter, fields);
            Digits = string.Concat(fields);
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

    // TextBox has no VisualTransformation. Coerce the displayed text inside its existing edit
    // operation, before base.CoerceText snapshots it, so inserting delimiters does not clear undo.
    private sealed class DateInputTextBox(DateInputFormat format, Func<bool>? autoFocus) : TextBox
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

        internal DateOnly? RejectedDate { get; set; }
        private readonly char _delimiter = format.Pattern.First(c => c is not ('d' or 'M' or 'y'));
        private string? _unformatted;
        protected override Type StyleKeyOverride => typeof(TextBox);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (!MaterialTextField.HandleReturnKey(this, e)) base.OnKeyDown(e);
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

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            _focusScope?.Dispose();
            _focusScope = null;
            base.OnDetachedFromVisualTree(e);
        }

        protected override string? CoerceText(string? value)
        {
            string input = value ?? "";
            string digits = new(input.Where(Char.IsDigit).ToArray());
            if (digits.Length > format.Digits.Length || input.Any(c => !Char.IsDigit(c) && c != _delimiter))
            {
                _unformatted = null;
                return base.CoerceText(Text);
            }

            string formatted = format.Format(digits);
            _unformatted = input == formatted ? null : input;
            return base.CoerceText(formatted);
        }

        internal void MapEditPositions()
        {
            if (_unformatted is not { } input) return;
            _unformatted = null;
            int first = format.Pattern.IndexOf(_delimiter);
            int second = format.Pattern.LastIndexOf(_delimiter);

            int Map(int offset)
            {
                int original = input.Take(offset).Count(Char.IsDigit);
                return Math.Min(Text?.Length ?? 0, original < first ? original : original < second ? original + 1 : original + 2);
            }

            int caret = Map(CaretIndex);
            int start = Map(SelectionStart);
            int end = Map(SelectionEnd);
            CaretIndex = caret;
            SelectionStart = start;
            SelectionEnd = end;
        }
    }
}
