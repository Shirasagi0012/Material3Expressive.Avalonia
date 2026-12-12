// Portions translated from the pinned AndroidX DatePicker.kt and DateRangePicker.kt.
// Copyright 2023 The Android Open Source Project. Licensed under Apache-2.0.
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Material3Expressive.Components;

/// <summary>The persistent fields of a single-date picker. Culture and availability predicates are supplied on restore.</summary>
public readonly record struct DatePickerSavedState(DateOnly? SelectedDate, DateOnly DisplayedMonth,
    int MinYear, int MaxYear, DatePickerDisplayMode DisplayMode);

/// <summary>The persistent fields of a range picker, including a partially selected range.</summary>
public readonly record struct DateRangePickerSavedState(DateRange SelectedRange, DateOnly DisplayedMonth,
    int MinYear, int MaxYear, DatePickerDisplayMode DisplayMode);

/// <summary>Month, calendar mode and selectable dates shared by the two kinds of picker state.</summary>
public abstract class DatePickerStateBase : INotifyPropertyChanged
{
    private DateOnly _displayedMonth;
    private DatePickerDisplayMode _displayMode;
    private Func<DateOnly, bool>? _isDateSelectable;
    private Func<int, bool>? _isYearSelectable;

    private protected DatePickerStateBase(DateOnly? displayedMonth, int minYear, int maxYear,
        DatePickerDisplayMode displayMode, CultureInfo? culture)
    {
        if (minYear is < 1 or > 9999) throw new ArgumentOutOfRangeException(nameof(minYear));
        if (maxYear < minYear || maxYear > 9999) throw new ArgumentOutOfRangeException(nameof(maxYear));
        MinYear = minYear;
        MaxYear = maxYear;
        Culture = culture ?? CultureInfo.CurrentCulture;
        _displayedMonth = Month(WithinYears(displayedMonth) ?? DateOnly.FromDateTime(DateTime.Today));
        _displayMode = displayMode;
    }

    public int MinYear { get; }
    public int MaxYear { get; }
    public CultureInfo Culture { get; }

    public Func<DateOnly, bool>? IsDateSelectable
    {
        get => _isDateSelectable;
        set { if (_isDateSelectable != value) { _isDateSelectable = value; Changed(); } }
    }
    public Func<int, bool>? IsYearSelectable
    {
        get => _isYearSelectable;
        set { if (_isYearSelectable != value) { _isYearSelectable = value; Changed(); } }
    }

    public DateOnly DisplayedMonth
    {
        get => _displayedMonth;
        set
        {
            if (WithinYears(value) is not { } date || _displayedMonth == Month(date)) return;
            _displayedMonth = Month(date);
            Changed();
        }
    }

    public DatePickerDisplayMode DisplayMode
    {
        get => _displayMode;
        set
        {
            var month = SelectionStart is { } date ? Month(date) : DisplayedMonth;
            if (_displayMode == value)
            {
                DisplayedMonth = month;
                return;
            }
            _displayedMonth = month;
            _displayMode = value;
            // The mode setter also navigates to the selection, even on a same-mode write.
            Changed(null);
        }
    }

    internal abstract DateOnly? SelectionStart { get; }
    private protected DateOnly? WithinYears(DateOnly? date) => WithinYears(date, MinYear, MaxYear);

    private static DateOnly? WithinYears(DateOnly? date, int minYear, int maxYear) =>
        date is { } d && d.Year >= minYear && d.Year <= maxYear ? d : null;

    // DateRangePickerStateImpl.setSelection checks bounds before ordering. An out-of-range
    // end leaves the start selected, while a missing start invalidates both endpoints.
    internal static DateRange NormalizeSelection(DateRange value, int minYear, int maxYear)
    {
        var start = WithinYears(value.Start, minYear, maxYear);
        var end = WithinYears(value.End, minYear, maxYear);
        return start is null || end < start ? default : new DateRange(start, end);
    }

    private static DateOnly Month(DateOnly date) => new(date.Year, date.Month, 1);
    public event PropertyChangedEventHandler? PropertyChanged;
    private protected void Changed([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class DatePickerState : DatePickerStateBase
{
    private DateOnly? _selectedDate;
    public DatePickerState() : this(null, null) { }
    public DatePickerState(DateOnly? selectedDate) : this(selectedDate, selectedDate) { }
    public DatePickerState(DateOnly? selectedDate, DateOnly? displayedMonth, int minYear = 1900, int maxYear = 2100,
        DatePickerDisplayMode displayMode = DatePickerDisplayMode.Picker, CultureInfo? culture = null)
        : base(displayedMonth, minYear, maxYear, displayMode, culture) => _selectedDate = WithinYears(selectedDate);

    public DateOnly? SelectedDate
    {
        get => _selectedDate;
        set
        {
            var date = WithinYears(value);
            if (_selectedDate == date) return;
            _selectedDate = date;
            Changed();
        }
    }

    internal override DateOnly? SelectionStart => SelectedDate;
    public DatePickerSavedState Save() => new(SelectedDate, DisplayedMonth, MinYear, MaxYear, DisplayMode);
    public static DatePickerState Restore(DatePickerSavedState saved, CultureInfo? culture = null) =>
        new(saved.SelectedDate, saved.DisplayedMonth, saved.MinYear, saved.MaxYear, saved.DisplayMode, culture);
}

public sealed class DateRangePickerState : DatePickerStateBase
{
    private DateRange _selectedRange;
    public DateRangePickerState() : this(default, null) { }
    public DateRangePickerState(DateRange selectedRange) : this(selectedRange, selectedRange.Start) { }
    public DateRangePickerState(DateRange selectedRange, DateOnly? displayedMonth, int minYear = 1900, int maxYear = 2100,
        DatePickerDisplayMode displayMode = DatePickerDisplayMode.Picker, CultureInfo? culture = null)
        : base(displayedMonth, minYear, maxYear, displayMode, culture) => SelectedRange = selectedRange;

    public DateRange SelectedRange
    {
        get => _selectedRange;
        set
        {
            var selection = NormalizeSelection(value, MinYear, MaxYear);
            if (_selectedRange == selection) return;
            _selectedRange = selection;
            Changed();
        }
    }

    internal override DateOnly? SelectionStart => SelectedRange.Start;
    public DateRangePickerSavedState Save() => new(SelectedRange, DisplayedMonth, MinYear, MaxYear, DisplayMode);
    public static DateRangePickerState Restore(DateRangePickerSavedState saved, CultureInfo? culture = null) =>
        new(saved.SelectedRange, saved.DisplayedMonth, saved.MinYear, saved.MaxYear, saved.DisplayMode, culture);
}
