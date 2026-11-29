// Portions translated from AndroidX TimePicker.kt (f3ed195f0c9e).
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

    public TimePickerState() : this(0, 0, !CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains('t')) { }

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

    public TimePickerSavedState Save() => new(Hour, Minute, Is24Hour, Selection);

    public TimeOnly SelectedTime => _selectedTime;
    public int Hour
    {
        get => _selectedTime.Hour;
        set => SetTime(new TimeOnly(value, Minute), value, MinuteInput);
    }
    public int Minute
    {
        get => _selectedTime.Minute;
        set => SetTime(new TimeOnly(Hour, value), HourInput, value);
    }
    public int HourInput
    {
        get => _hourInput;
        set => SetTime(ValidHour(value) ? new TimeOnly(value, Minute) : SelectedTime, value, MinuteInput);
    }
    public int MinuteInput
    {
        get => _minuteInput;
        set => SetTime(value is >= 0 and <= 59 ? new TimeOnly(Hour, value) : SelectedTime, HourInput, value);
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
    public bool IsHourInputValid => ValidHour(HourInput);
    public bool IsMinuteInputValid => MinuteInput is >= 0 and <= 59;
    public bool IsInputValid => IsHourInputValid && IsMinuteInputValid;

    private bool ValidHour(int hour) => Is24Hour ? hour is >= 0 and <= 23
        : IsPm ? hour is >= 12 and <= 23 : hour is >= 0 and <= 11;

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
