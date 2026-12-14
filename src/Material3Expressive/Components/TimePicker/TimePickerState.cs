// Portions translated from AndroidX TimePicker.kt (919e948eaa35).
// Copyright 2023 The Android Open Source Project. Licensed under Apache-2.0 (LICENSE.txt).

using System.ComponentModel;
using System.Globalization;

namespace Material3Expressive.Components;

/// <summary>Committed time, format and selected field persisted by the upstream saver.</summary>
public readonly record struct TimePickerSavedState(int Hour, int Minute, bool Is24Hour, TimeSelection Selection = TimeSelection.Hour);

/// <summary>Time and numeric input shared by a dial, text editor, or scrolling picker.</summary>
public sealed class TimePickerState : INotifyPropertyChanged
{
    private TimeOnly _selectedTime;
    private int _hourInput, _minuteInput;
    private bool _is24Hour;
    private TimeSelection _selection;

    internal static bool DefaultIs24Hour => !CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains('t');

    public TimePickerState() : this(0, 0, DefaultIs24Hour) { }

    public TimePickerState(int hour, int minute, bool is24Hour, TimeSelection selection = TimeSelection.Hour)
    {
        _selectedTime = new TimeOnly(hour, minute);
        _hourInput = hour;
        _minuteInput = minute;
        _is24Hour = is24Hour;
        Selection = selection;
    }

    public TimePickerState(TimePickerSavedState saved) : this(saved.Hour, saved.Minute, saved.Is24Hour,
        saved.Selection == TimeSelection.Minute ? TimeSelection.Minute : TimeSelection.Hour) { }

    /// <summary>Saves the committed time, clock format, and selected field. Restoring initializes both drafts from that time.</summary>
    public TimePickerSavedState Save() => new(Hour, Minute, Is24Hour, Selection);

    public TimeOnly SelectedTime => _selectedTime;
    /// <summary>Gets or sets the committed hour from 0 to 23. Assigning it also replaces the hour draft, even for the same hour.</summary>
    public int Hour
    {
        get => _selectedTime.Hour;
        set => SetTime(new TimeOnly(value, Minute), value, MinuteInput);
    }
    /// <summary>Gets or sets the committed minute from 0 to 59. Assigning it also replaces the minute draft, even for the same minute.</summary>
    public int Minute
    {
        get => _selectedTime.Minute;
        set => SetTime(new TimeOnly(Hour, value), HourInput, value);
    }
    /// <summary>Gets or sets the hour draft, including the AM/PM offset in 12-hour mode.
    /// An out-of-range draft is retained while the committed hour stays valid.</summary>
    public int HourInput
    {
        get => _hourInput;
        set => SetHourInput(value, Is24Hour, IsPm);
    }

    // A posted native edit can predate a change in clock format. Commit using the
    // rules in effect when it was entered; the validity getters use the live format.
    internal void SetHourInput(int value, bool is24Hour, bool isPm) =>
        SetTime(IsValidHour(value, is24Hour, isPm) ? new TimeOnly(value, Minute) : SelectedTime, value, MinuteInput);

    /// <summary>Gets or sets the minute draft. A value outside 0 to 59 is retained while the committed minute stays valid.</summary>
    public int MinuteInput
    {
        get => _minuteInput;
        set => SetTime(IsValidMinute(value) ? new TimeOnly(Hour, value) : SelectedTime, HourInput, value);
    }
    public bool Is24Hour
    {
        get => _is24Hour;
        set
        {
            if (_is24Hour == value) return;
            _is24Hour = value;
            Changed();
        }
    }
    public TimeSelection Selection
    {
        get => _selection;
        set
        {
            if (value is not (TimeSelection.Hour or TimeSelection.Minute))
                throw new ArgumentOutOfRangeException(nameof(value));
            if (_selection == value) return;
            _selection = value;
            Changed();
        }
    }
    public bool IsPm => Hour >= 12;
    public bool IsHourInputValid => IsValidHour(HourInput, Is24Hour, IsPm);
    public bool IsMinuteInputValid => IsValidMinute(MinuteInput);
    public bool IsInputValid => IsHourInputValid && IsMinuteInputValid;

    // Both direct controls and shared state validate the absolute draft after mapping AM/PM.
    internal static bool IsValidHour(int hour, bool is24Hour, bool isPm) => is24Hour ? hour is >= 0 and <= 23
        : isPm ? hour is >= 12 and <= 23 : hour is >= 0 and <= 11;

    internal static bool IsValidMinute(int minute) => minute is >= 0 and <= 59;

    internal void SetSelectedTime(TimeOnly time) => SetTime(time,
        time.Hour == Hour ? HourInput : time.Hour, time.Minute == Minute ? MinuteInput : time.Minute);

    private void SetTime(TimeOnly time, int hourInput, int minuteInput)
    {
        if (_selectedTime == time && _hourInput == hourInput && _minuteInput == minuteInput) return;
        (_selectedTime, _hourInput, _minuteInput) = (time, hourInput, minuteInput);
        Changed();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    // A single edit can change time, drafts, period and validity together.
    private void Changed() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
}
