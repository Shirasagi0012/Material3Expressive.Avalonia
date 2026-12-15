// Portions translated from AndroidX TimePicker.kt (919e948eaa35).
// Copyright 2023 The Android Open Source Project. Licensed under Apache-2.0 (LICENSE.txt).

using System.ComponentModel;
using Avalonia.Utilities;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Tokens;
using static Material3Expressive.Foundation.Tokens.LocalTokenBinding;
using static Material3Expressive.Tokens.MaterialTokens;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;

namespace Material3Expressive.Components;

internal sealed partial class TimeEntryController(TemplatedControl owner, TimeEntryKind kind) : IWeakEventSubscriber<PropertyChangedEventArgs>
{
    private TimePickerState? _state;
    private bool _reflectingState, _stateFormat;
    private TimeSelection _stateSelection;
    private Panel? _body, _periodHost;
    private ContentPresenter? _togglePresenter;
    private readonly Control?[] _fields = new Control?[2];
    private readonly TimePeriodButton?[] _periods = new TimePeriodButton?[2];
    private ClockFace? _clock;
    private TopLevel? _window;
    private bool _horizontal, _portrait, _updating, _input;
    private TimeOnly? _lastValue;
    internal TimePickerState? SharedState => _state;
    internal TimeOnly Value => owner.GetValue(TimePicker.SelectedTimeProperty);
    internal bool Is24Hour => owner.GetValue(TimePicker.Is24HourProperty);
    internal bool IsPm => Value.Hour >= 12;
    internal TimeSelection Selection => owner.GetValue(TimePicker.SelectionProperty);

    internal bool TouchExplorationEnabled => owner.GetValue(TimePicker.TouchExplorationEnabledProperty);

    private bool HasToggle => owner.GetValue(TimePicker.ToggleProperty) is not null
        || owner.GetValue(TimePicker.ToggleTemplateProperty) is not null;

    private bool Vibrant =>
        kind == TimeEntryKind.Scroll || owner.GetValue(TimePicker.VariantProperty) == TimePickerVariant.Vibrant;

    internal int HourForDisplay => Is24Hour ? Value.Hour : Value.Hour % 12 == 0 ? 12 : Value.Hour % 12;

    internal void Attach(INameScope scope)
    {
        var firstTemplate = _body is null;
        _body = scope.Get<Panel>("PART_Body");
        if (firstTemplate)
        {
            if (kind == TimeEntryKind.Dial)
            {
                owner.AttachedToVisualTree += (_, _) =>
                {
                    WatchWindow(TopLevel.GetTopLevel(owner));
                    RefreshDialLayout();
                };
                owner.DetachedFromVisualTree += (_, _) => WatchWindow(null);
            }
            else if (kind == TimeEntryKind.Scroll)
            {
                owner.AttachedToVisualTree += (_, _) =>
                {
                    for (var i = 0; i < 2; i++) QueueTimeToScroll(i, initial: true);
                };
                owner.DetachedFromVisualTree += (_, _) => CancelScrollEffects();
            }
        }

        if (kind == TimeEntryKind.Dial) WatchWindow(TopLevel.GetTopLevel(owner));
        Build();
    }

    private void WatchWindow(TopLevel? window)
    {
        if (window == _window) return;
        if (_window is { }) _window.PropertyChanged -= WindowChanged;
        _window = window;
        if (_window is { }) _window.PropertyChanged += WindowChanged;
    }

    private void WindowChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TopLevel.ClientSizeProperty) RefreshDialLayout();
    }

    private void RefreshDialLayout()
    {
        if (UsesHorizontalLayout() != _horizontal || Vibrant && Is24Hour && UsesPortraitWidth() != _portrait)
            Build();
    }

    private bool UsesPortraitWidth() => _window is null || _window.ClientSize.Width <= _window.ClientSize.Height;

    private bool UsesHorizontalLayout()
    {
        TimePickerLayout layout = owner.GetValue(TimePicker.LayoutProperty);
        return kind == TimeEntryKind.Dial && (layout == TimePickerLayout.Horizontal
         || layout == TimePickerLayout.Automatic && !UsesPortraitWidth());
    }

    internal void Changed(AvaloniaProperty property)
    {
        if (_reflectingState) return;
        if (property == TimePicker.StateProperty)
        {
            if (_state is { } old) WeakEvents.ThreadSafePropertyChanged.Unsubscribe(old, this);
            _state = owner.GetValue(TimePicker.StateProperty);
            if (_state is { } state)
            {
                WeakEvents.ThreadSafePropertyChanged.Subscribe(state, this);
                ReflectState(state, true);
            }
            else
            {
                foreach (var draft in _drafts)
                {
                    draft.Text = null;
                    draft.PendingEdit = null;
                    draft.IsValid = true;
                }
                Update(true);
            }
            return;
        }
        if (_state is { } shared)
        {
            if (property == TimePicker.SelectedTimeProperty) { shared.SetSelectedTime(Value); return; }
            if (property == TimePicker.Is24HourProperty) { shared.Is24Hour = Is24Hour; return; }
            if (property == TimePicker.SelectionProperty) { shared.Selection = Selection; return; }
        }
        if (_body is null || _updating) return;

        if (property == TimePicker.SelectedTimeProperty)
            Update(!_input);
        else if (property == TimePicker.SelectionProperty)
        {
            Update();
            if (kind == TimeEntryKind.Input) FocusSelectedInput();
        }
        else if (property == TimePicker.ToggleProperty || property == TimePicker.ToggleTemplateProperty)
        {
            // TimeInputImpl and TimeScrollImpl choose the row by slot presence.
            // Changing its contents must not replace active editors or scroll effects.
            if (_togglePresenter is not { } presenter || !HasToggle) Build();
            else if (property == TimePicker.ToggleProperty) presenter.Content = owner.GetValue(TimePicker.ToggleProperty);
            else presenter.ContentTemplate = owner.GetValue(TimePicker.ToggleTemplateProperty);
        }
        else if (property == TimePicker.Is24HourProperty && kind == TimeEntryKind.Input)
        {
            var hour = _drafts[0];
            hour.IsValid = TimePickerState.IsValidHour(hour.Number, Is24Hour, IsPm);
            UpdatePeriods();
            Update();
        }
        else if (property == TimePicker.Is24HourProperty
              || property == TimePicker.VariantProperty && kind != TimeEntryKind.Scroll
              || property == TimePicker.LayoutProperty && UsesHorizontalLayout() != _horizontal) Build();
    }

    void IWeakEventSubscriber<PropertyChangedEventArgs>.OnEvent(object? sender, WeakEvent ev, PropertyChangedEventArgs e)
    {
        if (sender is TimePickerState state && state == _state) ReflectState(state, false);
    }

    private void ReflectState(TimePickerState state, bool replaced)
    {
        var formatChanged = _stateFormat != state.Is24Hour;
        var selectionChanged = replaced || _stateSelection != state.Selection;
        _stateFormat = state.Is24Hour;
        _stateSelection = state.Selection;
        _reflectingState = true;
        try
        {
            owner.SetCurrentValue(TimePicker.SelectedTimeProperty, state.SelectedTime);
            owner.SetCurrentValue(TimePicker.Is24HourProperty, state.Is24Hour);
            owner.SetCurrentValue(TimePicker.SelectionProperty, state.Selection);
        }
        finally { _reflectingState = false; }

        // A new State still replaces the editors, so queued TextChanged events cannot write
        // through to it. Changing the format of the current State retains both editors.
        var periodHost = !replaced && formatChanged && kind == TimeEntryKind.Input ? _periodHost : null;

        for (var i = 0; i < 2; i++)
        {
            var number = i == 0 ? state.HourInput : state.MinuteInput;
            var valid = i == 0 ? state.IsHourInputValid : state.IsMinuteInputValid;
            var draft = _drafts[i];
            var refreshDisplay = periodHost is null && (draft.IsValid != valid || i == 0 && formatChanged);
            if (!_input && (replaced || draft.Number != number || refreshDisplay))
                draft.ResetText(i == 0 && valid ? HourForDisplay : number);
            draft.Number = number;
            draft.IsValid = valid;
        }

        if (periodHost is not null) UpdatePeriods();
        else if ((replaced || formatChanged) && _body is not null)
        {
            Build();
            return;
        }
        Update();
        if (kind == TimeEntryKind.Input && selectionChanged) FocusSelectedInput();
    }

    internal void Select(TimeSelection selection) => owner.SetCurrentValue(TimePicker.SelectionProperty, selection);
    internal void SetHour(int hour)
    {
        if (_state is { } state) state.Hour = hour;
        else owner.SetCurrentValue(TimePicker.SelectedTimeProperty, new TimeOnly(hour, Value.Minute));
    }

    internal void SetMinute(int minute)
    {
        if (_state is { } state) state.Minute = minute;
        else owner.SetCurrentValue(TimePicker.SelectedTimeProperty, new TimeOnly(Value.Hour, minute));
    }

    private void SelectPeriod(TimePeriodButton button, int period)
    {
        // An automation client may hold a peer for an earlier period group.
        if (Is24Hour || _periods[period] != button) return;
        if (_drafts[0].PendingEdit is not null && _fields[0] is TextBox hour) InputChanged(hour, 0);
        if (_drafts[0].IsValid && IsPm != (period == 1)) SetHour(Value.Hour % 12 + period * 12);
    }

    internal void LeaveDial(bool backwards)
    {
        if (backwards) _fields[(int)Selection]?.Focus(NavigationMethod.Tab);
        else if (Selection == TimeSelection.Hour) _fields[1]?.Focus(NavigationMethod.Tab);
        else if (!Is24Hour) _periods[0]?.Focus(NavigationMethod.Tab);
        else
        {
            _fields[1]?.Focus(NavigationMethod.Tab);
            TopLevel.GetTopLevel(owner)?.FocusManager?.TryMoveFocus(NavigationDirection.Next);
        }
    }

    private MaterialTokenKey<double> FieldHeight => kind switch {
        TimeEntryKind.Scroll => HasToggle ? Comp.TimeScroll.TimeFieldWithToggleContainerHeight : Comp.TimeScroll.TimeFieldContainerHeight,
        TimeEntryKind.Input => Vibrant
            ? HasToggle ? Comp.TimeInput.VibrantTimeFieldWithToggleContainerHeight : Comp.TimeInput.VibrantTimeFieldContainerHeight
            : Comp.TimeInput.TimeFieldContainerHeight,
        _ => Vibrant
            ? HasToggle ? Comp.TimePicker.VibrantTimeSelectorWithToggleContainerHeight : Comp.TimePicker.VibrantTimeSelectorContainerHeight
            : Comp.TimePicker.TimeSelectorContainerHeight
    };

    // TimeInputImpl sizes the standard separator and period group together.
    private MaterialTokenKey<double> VerticalPeriodHeight =>
        kind == TimeEntryKind.Input && !Vibrant ? Comp.TimeInput.PeriodSelectorContainerHeight : FieldHeight;

    private void Build()
    {
        if (_body is null) return;
        // Replacing the visual editors cancels their posted notifications. Commit
        // only edits still owned by this state before rebuilding the template.
        for (var i = 0; i < _fields.Length; i++)
            if (_drafts[i].PendingEdit is not null && _fields[i] is TextBox box) InputChanged(box, i);
        _updating = true;
        try
        {
            CancelScrollEffects();
            _lastValue = null;
            if (_togglePresenter is { } previousToggle)
            {
                previousToggle.ContentTemplate = null;
                previousToggle.Content = null;
                previousToggle.UpdateChild();
            }
            _body.Children.Clear();
            _clock = null;
            Array.Clear(_fields);
            Array.Clear(_inputSelectors);
            Array.Clear(_supportingLabels);
            Array.Clear(_periods);
            _horizontal = UsesHorizontalLayout();
            _portrait = UsesPortraitWidth();

            var main = new StackPanel {
                Orientation = _horizontal
                    ? Orientation.Horizontal
                    : Orientation.Vertical,

                HorizontalAlignment = HorizontalAlignment.Center,
                Spacing = 0,
                Margin = default
            };

            var numbers = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight };
            // TimeScrollImpl's Row keeps the outer direction; its fields override only
            // their contents to LTR. Do not force the row's child order to LTR as well.
            if (kind == TimeEntryKind.Scroll) numbers[!Visual.FlowDirectionProperty] = owner[!Visual.FlowDirectionProperty];
            bool hasToggle = HasToggle;
            bool sideControls = hasToggle && Vibrant && kind != TimeEntryKind.Dial;
            _togglePresenter = hasToggle ? new ContentPresenter {
                Content = owner.GetValue(TimePicker.ToggleProperty),
                ContentTemplate = owner.GetValue(TimePicker.ToggleTemplateProperty)
            } : null;
            var fieldHeight = FieldHeight;
            MaterialTokenKey<double> width = kind switch {
                TimeEntryKind.Scroll => Comp.TimeScroll.TimeFieldContainerWidth,
                TimeEntryKind.Input => Vibrant ? Comp.TimeInput.VibrantTimeFieldContainerWidth : Comp.TimeInput.TimeFieldContainerWidth,
                _ => Vibrant
                    ? Is24Hour && _portrait ? Comp.TimePicker.VibrantTimeSelector24HVerticalContainerWidth : Comp.TimePicker.VibrantTimeSelectorContainerWidth
                    : Comp.TimePicker.TimeSelectorContainerWidth
            };
            if (kind == TimeEntryKind.Dial)
                BindDimension(main, StackPanel.SpacingProperty, !Vibrant ? Comp.TimePicker.LayoutSpacing
                    : _horizontal ? Comp.TimePicker.VibrantHorizontalLayoutSpacing : Comp.TimePicker.VibrantVerticalLayoutSpacing);
            if (Vibrant)
                BindDimension(main, Control.MarginProperty, x => new Thickness(x[0]), kind switch {
                    TimeEntryKind.Scroll => Comp.TimeScroll.Margin,
                    TimeEntryKind.Input => Comp.TimeInput.VibrantMargin,
                    _ => _horizontal ? Comp.TimePicker.VibrantHorizontalMargin : Comp.TimePicker.VibrantVerticalMargin
                });
            Panel display;
            if (sideControls)
            {
                // Row measures the numbers first and passes the remaining width
                // to SideControlColumn. A horizontal StackPanel would pass infinity.
                display = new DockPanel();
                BindDimension(display, DockPanel.HorizontalSpacingProperty, Comp.TimePicker.SideControlSpacing);
            }
            else
            {
                display = new StackPanel { Orientation = _horizontal ? Orientation.Vertical : Orientation.Horizontal };
                BindDimension(display, StackPanel.SpacingProperty, kind switch {
                    TimeEntryKind.Scroll => Comp.TimeScroll.DisplaySpacing,
                    TimeEntryKind.Input => Vibrant ? Comp.TimeInput.VibrantDisplaySpacing : Comp.TimeInput.DisplaySpacing,
                    _ => _horizontal ? Comp.TimePicker.HorizontalDisplaySpacing : Vibrant ? Comp.TimePicker.VibrantDisplaySpacing : Comp.TimePicker.DisplaySpacing
                });
            }
            display.VerticalAlignment = VerticalAlignment.Center;
            display.HorizontalAlignment = HorizontalAlignment.Center;
            for (int i = 0; i < 2; i++)
            {
                int index = i;
                var column = new StackPanel();
                switch (kind)
                {
                    case TimeEntryKind.Input:
                        BuildInputColumn(column, index, width, fieldHeight);
                        break;
                    case TimeEntryKind.Scroll:
                        BuildScrollColumn(column, index, width, fieldHeight, sideControls);
                        break;
                    case TimeEntryKind.Dial:
                    default:
                    {
                        var button = new TimeSelectorButton {
                            Name = i == 0 ? "PART_HourSelector" : "PART_MinuteSelector"
                        };
                        BindDimension(button, Control.WidthProperty, width);
                        BindDimension(button, Control.HeightProperty, fieldHeight);
                        button[!MaterialButton.ShapeProperty] = owner[!TimePicker.TimeFieldShapeProperty];
                        button.Classes.Set("vibrant", Vibrant);
                        button.Bind(StyledElement.ThemeProperty, new DynamicResourceExtension("MaterialTimeSelectorTheme"));
                        var touchActivation = false;
                        button.AddHandler(InputElement.PointerPressedEvent, (_, e) => touchActivation = e.Pointer.Type == PointerType.Touch,
                            Avalonia.Interactivity.RoutingStrategies.Tunnel);
                        button.AddHandler(InputElement.KeyDownEvent, (_, _) => touchActivation = false,
                            Avalonia.Interactivity.RoutingStrategies.Tunnel);
                        button.GotFocus += (_, _) => _clock?.SetDialFocusable(false);
                        button.Click += (_, _) =>
                        {
                            if (touchActivation) _clock?.SetDialFocusable(false);
                            Select((TimeSelection)index);
                            // ClockText's canFocus excludes InputMode.Touch.
                            if (!touchActivation) _clock?.RequestActivation();
                        };
                        _fields[i] = button;
                        column.Children.Add(button);
                        break;
                    }
                }

                numbers.Children.Add(column);
                if (i == 0)
                {
                    // DisplaySeparator trims both edges of a single line. Its Box
                    // centers the natural line before applying the -4dp offset.
                    var text = new MaterialTextBlock {
                        Text = ":", TextAlignment = TextAlignment.Center, LineHeight = double.NaN,
                        RenderTransform = new TranslateTransform(0, -4)
                    };
                    text.Classes.Add("time-separator");
                    if (kind == TimeEntryKind.Input && !Vibrant) text.Classes.Add("standard-input");
                    var separator = new MaterialCenter { Child = text, VerticalAlignment = VerticalAlignment.Top };
                    BindDimension(separator, Control.WidthProperty, kind switch {
                        TimeEntryKind.Scroll => Comp.TimeScroll.SeparatorWidth,
                        TimeEntryKind.Input => Vibrant ? Comp.TimeInput.VibrantSeparatorWidth : Comp.TimeInput.SeparatorWidth,
                        _ => Vibrant ? Comp.TimePicker.VibrantSeparatorWidth : Comp.TimePicker.SeparatorWidth
                    });
                    BindDimension(separator, Control.HeightProperty, VerticalPeriodHeight);
                    numbers.Children.Add(separator);
                }
            }

            display.Children.Add(numbers);
            if (sideControls)
            {
                var side = new TimeSideControlLayout { VerticalAlignment = VerticalAlignment.Top };
                BindDimension(side, Control.HeightProperty, Comp.TimePicker.SideControlHeight);
                BindDimension(side, TimeSideControlLayout.TapTargetSizeProperty, Comp.TimePicker.SideControlTargetSize);
                BindDimension(side, TimeSideControlLayout.ButtonSizeProperty, Comp.TimePicker.SideControlButtonSize);
                _togglePresenter!.HorizontalContentAlignment = HorizontalAlignment.Center;
                _togglePresenter.VerticalContentAlignment = VerticalAlignment.Center;
                side.Children.Add(_togglePresenter);
                display.Children.Add(side);
                _periodHost = side;
            }
            else
            {
                if (_togglePresenter is not null) display.Children.Add(_togglePresenter);
                _periodHost = display;
            }
            UpdatePeriods();
            main.Children.Add(display);
            if (kind == TimeEntryKind.Dial)
            {
                _clock = new ClockFace(this) { Margin = default };
                BindDimension(_clock, Control.WidthProperty, Comp.TimePicker.ClockDialContainerSize);
                BindDimension(_clock, Control.HeightProperty, Comp.TimePicker.ClockDialContainerSize);
                if (!_horizontal && !Vibrant)
                    BindDimension(_clock, Control.MarginProperty, x => new Thickness(0, 0, 0, x[0]), Comp.TimePicker.ClockDialBottomSpacing);
                _clock.Classes.Set("vibrant", Vibrant);
                main.Children.Add(_clock);
            }

            _body.Children.Add(main);
        }
        finally
        {
            _updating = false;
        }

        Update();
        if (kind == TimeEntryKind.Input) FocusSelectedInput();
    }

    private void UpdatePeriods()
    {
        if (_periodHost is not { } host) return;
        if (Is24Hour)
        {
            if (_periods[0]?.Parent is TimePeriodGroup group) host.Children.Remove(group);
            else
            {
                foreach (var button in _periods)
                    if (button is not null) host.Children.Remove(button);
            }
            Array.Clear(_periods);
            return;
        }

        if (host is TimeSideControlLayout)
        {
            for (var i = 0; i < 2; i++)
            {
                var button = CreatePeriod(i);
                button.Classes.Add("side-control");
                host.Children.Insert(i, button);
            }
            return;
        }

        var periods = new TimePeriodGroup {
            Orientation = _horizontal ? Orientation.Horizontal : Orientation.Vertical,
            VerticalAlignment = kind == TimeEntryKind.Input ? VerticalAlignment.Top : VerticalAlignment.Stretch,
        };
        MaterialTokenKey<double> periodWidth = _horizontal ? Comp.TimePicker.PeriodSelectorHorizontalContainerWidth : kind switch {
            TimeEntryKind.Scroll => Comp.TimeScroll.PeriodSelectorContainerWidth,
            TimeEntryKind.Input => Vibrant ? Comp.TimeInput.VibrantPeriodSelectorContainerWidth : Comp.TimeInput.PeriodSelectorContainerWidth,
            _ => Vibrant ? Comp.TimePicker.VibrantPeriodSelectorVerticalContainerWidth : Comp.TimePicker.PeriodSelectorVerticalContainerWidth
        };
        MaterialTokenKey<double> periodHeight = _horizontal
            ? Vibrant ? Comp.TimePicker.VibrantPeriodSelectorHorizontalContainerHeight : Comp.TimePicker.PeriodSelectorHorizontalContainerHeight
            : VerticalPeriodHeight;
        MaterialTokenKey<double> periodSpacing = kind switch {
            TimeEntryKind.Scroll => Comp.TimeScroll.PeriodSelectorSpacing,
            TimeEntryKind.Input => Vibrant ? Comp.TimeInput.VibrantPeriodSelectorSpacing : Comp.TimeInput.PeriodSelectorSpacing,
            _ => Vibrant ? _horizontal ? Comp.TimePicker.VibrantPeriodSelectorHorizontalSpacing : Comp.TimePicker.VibrantPeriodSelectorVerticalSpacing : Comp.TimePicker.PeriodSelectorSpacing
        };
        BindDimension(periods, Control.WidthProperty, periodWidth);
        BindDimension(periods, Control.HeightProperty, periodHeight);
        BindDimension(periods, StackPanel.SpacingProperty, periodSpacing);
        for (int i = 0; i < 2; i++)
        {
            var button = CreatePeriod(i);
            button.Padding = new Thickness(0);
            BindDimension(button, Control.HeightProperty, x => _horizontal ? x[0] : (x[0] - x[1]) / 2, periodHeight, periodSpacing);
            BindDimension(button, Control.WidthProperty, x => _horizontal ? (x[0] - x[1]) / 2 : x[0], periodWidth, periodSpacing);
            if (kind == TimeEntryKind.Dial) button.GotFocus += (_, _) => _clock?.SetDialFocusable(false);
            periods.Children.Add(button);
        }
        // Between the numeric fields and the optional mode button.
        host.Children.Insert(1, periods);
    }

    private TimePeriodButton CreatePeriod(int index)
    {
        var button = new TimePeriodButton { MinWidth = 0 };
        button.Bind(StyledElement.ThemeProperty, new DynamicResourceExtension("MaterialTimePeriodTheme"));
        button.Click += (_, _) => SelectPeriod(button, index);
        _periods[index] = button;
        return button;
    }

    internal void RefreshCulture()
    {
        if (_body is not null) Update();
    }

    // UIA follows Selection immediately. The colors belong to the composition
    // that commits the active dial's labels.
    internal void PresentDialSelection(TimeSelection selection)
    {
        for (var i = 0; i < _fields.Length; i++)
            _fields[i]?.Classes.Set("selected", (int)selection == i);
    }

    internal void PresentDialNumbers()
    {
        if (_fields[0] is TimeSelectorButton hour) hour.ShowNumber(HourForDisplay);
        if (_fields[1] is TimeSelectorButton minute) minute.ShowNumber(Value.Minute);
    }

    private void Update(bool syncInputs = false)
    {
        if (_updating) return;
        _updating = true;
        try
        {
            for (int i = 0; i < 2; i++)
            {
                int n = i == 0 ? HourForDisplay : Value.Minute;
                switch (_fields[i])
                {
                    case TextBox box when !_input:
                        UpdateInput(box, i, n, syncInputs);
                        break;
                    case TimeSelectorButton button:
                        button.UpdateDescription(n, i == 0, Is24Hour);
                        button.IsSelected = (int)Selection == i;
                        break;
                    case ScrollField:
                        if (_lastValue is not { } last || (i == 0 ? last.Hour != Value.Hour : last.Minute != Value.Minute))
                            QueueTimeToScroll(i, initial: _lastValue is null);
                        break;
                }
            }

            for (int i = 0; i < 2; i++)
                if (_periods[i] is { } period)
                {
                    period.Content = DateTimeStrings.Get(i == 0 ? "TimePickerAM" : "TimePickerPM");
                    period.SetSelected(IsPm == (i == 1));
                }
            _clock?.Update();
            _lastValue = Value;
        }
        finally
        {
            _updating = false;
        }

        SetValidity();
    }
}
