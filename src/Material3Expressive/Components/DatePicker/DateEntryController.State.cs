using System.ComponentModel;
using Avalonia;
using Avalonia.Utilities;

namespace Material3Expressive.Components;

internal sealed partial class DateEntryController : IWeakEventSubscriber<PropertyChangedEventArgs>
{
    private DatePickerStateBase? _state;
    private bool _reflectingState;

    internal void Changed(AvaloniaProperty property)
    {
        if (property == DatePicker.StateProperty || property == DateRangePicker.StateProperty)
        {
            if (_state is { } previous) WeakEvents.ThreadSafePropertyChanged.Unsubscribe(previous, this);
            _state = owner is DateRangePicker pair ? pair.State : ((DatePicker)owner).State;
            if (_state is { } current)
            {
                WeakEvents.ThreadSafePropertyChanged.Subscribe(current, this);
                ReflectState(current, null);
            }
            return;
        }
        if (_reflectingState) return;
        if (_state is { } state)
        {
            // Write through native bindings and control gestures, including before a template exists.
            if (property == DatePicker.SelectedDateProperty && state is DatePickerState single)
            {
                single.SelectedDate = Selection.Start;
                if (Selection.Start != single.SelectedDate) ReflectState(single, nameof(single.SelectedDate));
                return;
            }
            if (property == DateRangePicker.SelectedRangeProperty && state is DateRangePickerState pair)
            {
                pair.SelectedRange = Selection;
                if (Selection != pair.SelectedRange) ReflectState(pair, nameof(pair.SelectedRange));
                return;
            }
            if (property == DatePicker.DisplayedMonthProperty)
            {
                if (owner.GetValue(DatePicker.DisplayedMonthProperty) is { } month) state.DisplayedMonth = month;
                if (owner.GetValue(DatePicker.DisplayedMonthProperty) != state.DisplayedMonth)
                    ReflectState(state, nameof(state.DisplayedMonth));
                return;
            }
            if (property == DatePicker.DisplayModeProperty) { state.DisplayMode = Mode; return; }
            if (property == DatePicker.IsDateSelectableProperty)
            { state.IsDateSelectable = owner.GetValue(DatePicker.IsDateSelectableProperty); return; }
            if (property == DatePicker.IsYearSelectableProperty)
            { state.IsYearSelectable = owner.GetValue(DatePicker.IsYearSelectableProperty); return; }
            if (property == DatePicker.MinYearProperty || property == DatePicker.MaxYearProperty || property == DatePicker.CultureProperty)
            {
                // These are constructor inputs of the hoisted state.
                ReflectState(state, property.Name);
                return;
            }
        }
        UpdateView(property);
    }

    void IWeakEventSubscriber<PropertyChangedEventArgs>.OnEvent(object? sender, WeakEvent ev, PropertyChangedEventArgs e)
    {
        if (sender is DatePickerStateBase state && state == _state) ReflectState(state, e.PropertyName);
    }

    private void ReflectState(DatePickerStateBase state, string? property)
    {
        _reflectingState = true;
        try
        {
            if (property is null or nameof(state.MinYear)) owner.SetCurrentValue(DatePicker.MinYearProperty, state.MinYear);
            if (property is null or nameof(state.MaxYear)) owner.SetCurrentValue(DatePicker.MaxYearProperty, state.MaxYear);
            if (property is null or nameof(state.Culture)) owner.SetCurrentValue(DatePicker.CultureProperty, state.Culture);
            if (property is null) owner.SetCurrentValue(DatePicker.DisplayModeProperty, state.DisplayMode);
            if (property is null or nameof(DatePickerStateBase.DisplayedMonth))
                owner.SetCurrentValue(DatePicker.DisplayedMonthProperty, state.DisplayedMonth);
            if (property is null or nameof(DatePickerStateBase.IsDateSelectable))
                owner.SetCurrentValue(DatePicker.IsDateSelectableProperty, state.IsDateSelectable);
            if (property is null or nameof(DatePickerStateBase.IsYearSelectable))
                owner.SetCurrentValue(DatePicker.IsYearSelectableProperty, state.IsYearSelectable);
            if (property is null or nameof(DatePickerState.SelectedDate) or nameof(DateRangePickerState.SelectedRange))
                WriteSelection(state is DateRangePickerState pair ? pair.SelectedRange : new(state.SelectionStart, null));
        }
        finally { _reflectingState = false; }

        if (!ReferenceEquals(state, _state))
        {
            if (_state is { } replacement) ReflectState(replacement, null);
            return;
        }
        if (property is null)
        {
            _month = new DateOnly(Math.Clamp(state.DisplayedMonth.Year, FirstYear, LastYear), state.DisplayedMonth.Month, 1);
            _years = false;
            if (_body is not null && !_updating) Build();
        }
        else if (property == nameof(state.DisplayedMonth)) UpdateView(DatePicker.DisplayedMonthProperty);
        else if (property == nameof(state.IsDateSelectable)) UpdateView(DatePicker.IsDateSelectableProperty);
        else if (property == nameof(state.IsYearSelectable)) UpdateView(DatePicker.IsYearSelectableProperty);
        else if (property is nameof(DatePickerState.SelectedDate) or nameof(DateRangePickerState.SelectedRange))
            UpdateView(range ? DateRangePicker.SelectedRangeProperty : DatePicker.SelectedDateProperty);
    }
}
