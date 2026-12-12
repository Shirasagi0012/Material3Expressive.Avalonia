// Portions translated from AndroidX TimePicker.kt (f3ed195f0c9e).
// Copyright 2023 The Android Open Source Project. Licensed under Apache-2.0 (LICENSE.txt).

using System.ComponentModel;
using System.Globalization;
using Avalonia.Utilities;
using Avalonia.Data;
using Avalonia.Controls.Templates;
using ComposeAnimation;
using Avalonia.Data.Converters;
using Material3Expressive.Foundation.Tokens;
using static Material3Expressive.Tokens.MaterialTokens;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Material3Expressive.Components;

internal sealed partial class TimeEntryController(TemplatedControl owner, TimeEntryKind kind) : IWeakEventSubscriber<PropertyChangedEventArgs>
{
    private TimePickerState? _state;
    private bool _reflectingState, _stateFormat;
    private TimeSelection _stateSelection;
    private Panel? _body;
    private ContentPresenter? _togglePresenter;
    private readonly Control?[] _fields = new Control?[2];
    private readonly TimePeriodButton?[] _periods = new TimePeriodButton?[2];
    private ClockFace? _clock;
    private TopLevel? _window;
    private bool _horizontal, _portrait, _updating, _input, _watchingWindow;
    private TimeOnly? _lastValue;
    private readonly IDisposable?[] _scrollToTime = new IDisposable?[2];
    private readonly IDisposable?[] _timeToScroll = new IDisposable?[2];
    internal TimePickerState? SharedState => _state;
    internal TimeOnly Value => owner.GetValue(TimePicker.SelectedTimeProperty);
    internal bool Is24Hour => owner.GetValue(TimePicker.Is24HourProperty);
    internal bool IsPm => Value.Hour >= 12;
    internal TimeSelection Selection => owner.GetValue(TimePicker.SelectionProperty);

    internal bool AutoSwitchToMinute => owner is TimePicker { TouchExplorationEnabled: false }
        && Material3Expressive.Foundation.Interaction.MaterialInputMode.For(owner)?.IsKeyboard != true;

    private bool Vibrant =>
        kind == TimeEntryKind.Scroll || owner.GetValue(TimePicker.VariantProperty) == TimePickerVariant.Vibrant;

    internal int HourForDisplay => Is24Hour ? Value.Hour : Value.Hour % 12 == 0 ? 12 : Value.Hour % 12;

    internal void Attach(INameScope scope)
    {
        _body = scope.Get<Panel>("PART_Body");
        if (!_watchingWindow)
        {
            _watchingWindow = true;
            owner.AttachedToVisualTree += (_, _) => {
                WatchWindow();
                for (var i = 0; i < 2; i++) QueueTimeToScroll(i, initial: true);
            };
            owner.DetachedFromVisualTree += (_, _) => { CancelScrollEffects(); WatchWindow(); };
        }

        WatchWindow();
        Build();
    }

    private void WatchWindow()
    {
        var window = TopLevel.GetTopLevel(owner);
        if (window == _window) return;
        if (_window is { }) _window.PropertyChanged -= WindowChanged;
        _window = window;
        if (_window is { }) _window.PropertyChanged += WindowChanged;
    }

    private void WindowChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != TopLevel.ClientSizeProperty) return;
        if (UsesHorizontalLayout() != _horizontal
            || kind == TimeEntryKind.Dial && Vibrant && Is24Hour && UsesPortraitWidth() != _portrait)
            Build();
    }

    private bool UsesPortraitWidth() => _window is null || _window.ClientSize.Width <= _window.ClientSize.Height;

    private bool UsesHorizontalLayout()
    {
        TimePickerLayout layout = owner.GetValue(TimePicker.LayoutProperty);
        return kind == TimeEntryKind.Dial && (layout == TimePickerLayout.Horizontal
         || (layout == TimePickerLayout.Automatic && _window is { } window
             && window.ClientSize.Width > window.ClientSize.Height));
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
        else if (property == TimePicker.VariantProperty
              || property == TimePicker.LayoutProperty
              || property == TimePicker.Is24HourProperty
              || property == TimePicker.ToggleProperty
              || property == TimePicker.ToggleTemplateProperty) Build();
    }

    void IWeakEventSubscriber<PropertyChangedEventArgs>.OnEvent(object? sender, WeakEvent ev, PropertyChangedEventArgs e)
    {
        if (sender is TimePickerState state && state == _state) ReflectState(state, false);
    }

    private void ReflectState(TimePickerState state, bool replaced)
    {
        var formatChanged = replaced || _stateFormat != state.Is24Hour;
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

        for (var i = 0; i < 2; i++)
        {
            var number = i == 0 ? state.HourInput : state.MinuteInput;
            var valid = i == 0 ? state.IsHourInputValid : state.IsMinuteInputValid;
            var draft = _drafts[i];
            if (!_input && (replaced || draft.Number != number || draft.IsValid != valid || i == 0 && formatChanged))
                draft.ResetText(i == 0 && valid ? HourForDisplay : number);
            draft.Number = number;
            draft.IsValid = valid;
        }

        if (formatChanged && _body is not null) Build();
        else
        {
            Update();
            if (kind == TimeEntryKind.Input && selectionChanged) FocusSelectedInput();
        }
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

    private void SelectPeriod(int period)
    {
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

    private void Build()
    {
        if (_body is null) return;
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

            var display = new StackPanel {
                Orientation = _horizontal
                    ? Orientation.Vertical
                    : Orientation.Horizontal,

                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            var numbers = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight };
            // TimeScrollImpl's Row keeps the outer direction; its fields override only
            // their contents to LTR. Do not force the row's child order to LTR as well.
            if (kind == TimeEntryKind.Scroll) numbers[!Visual.FlowDirectionProperty] = owner[!Visual.FlowDirectionProperty];
            bool hasToggle = owner.GetValue(TimePicker.ToggleProperty) is { }
                || owner.GetValue(TimePicker.ToggleTemplateProperty) is { };
            bool sideControls = hasToggle && Vibrant && kind != TimeEntryKind.Dial;
            _togglePresenter = hasToggle ? new ContentPresenter {
                Content = owner.GetValue(TimePicker.ToggleProperty),
                ContentTemplate = owner.GetValue(TimePicker.ToggleTemplateProperty)
            } : null;
            MaterialTokenKey<double> fieldHeight = kind switch {
                TimeEntryKind.Scroll => hasToggle ? Comp.TimeScroll.TimeFieldWithToggleContainerHeight : Comp.TimeScroll.TimeFieldContainerHeight,
                TimeEntryKind.Input => Vibrant
                    ? hasToggle ? Comp.TimeInput.VibrantTimeFieldWithToggleContainerHeight : Comp.TimeInput.VibrantTimeFieldContainerHeight
                    : Comp.TimeInput.TimeFieldContainerHeight,
                _ => Vibrant
                    ? hasToggle ? Comp.TimePicker.VibrantTimeSelectorWithToggleContainerHeight : Comp.TimePicker.VibrantTimeSelectorContainerHeight
                    : Comp.TimePicker.TimeSelectorContainerHeight
            };
            MaterialTokenKey<double> width = kind switch {
                TimeEntryKind.Scroll => Comp.TimeScroll.TimeFieldContainerWidth,
                TimeEntryKind.Input => Vibrant ? Comp.TimeInput.VibrantTimeFieldContainerWidth : Comp.TimeInput.TimeFieldContainerWidth,
                _ => Vibrant
                    ? Is24Hour && _portrait ? Comp.TimePicker.VibrantTimeSelector24HVerticalContainerWidth : Comp.TimePicker.VibrantTimeSelectorContainerWidth
                    : Comp.TimePicker.TimeSelectorContainerWidth
            };
            if (kind == TimeEntryKind.Dial)
                BindDimension(main, StackPanel.SpacingProperty, Vibrant && _horizontal ? Comp.TimePicker.VibrantHorizontalLayoutSpacing : Comp.TimePicker.LayoutSpacing);
            if (Vibrant)
                BindDimension(main, Control.MarginProperty, x => new Thickness(x[0]), kind switch {
                    TimeEntryKind.Scroll => Comp.TimeScroll.Margin,
                    TimeEntryKind.Input => Comp.TimeInput.VibrantMargin,
                    _ => _horizontal ? Comp.TimePicker.VibrantHorizontalMargin : Comp.TimePicker.VibrantVerticalMargin
                });
            BindDimension(display, StackPanel.SpacingProperty, kind switch {
                TimeEntryKind.Scroll => Comp.TimeScroll.DisplaySpacing,
                TimeEntryKind.Input => Vibrant ? Comp.TimeInput.VibrantDisplaySpacing : Comp.TimeInput.DisplaySpacing,
                _ => _horizontal ? Comp.TimePicker.HorizontalDisplaySpacing : Vibrant ? Comp.TimePicker.VibrantDisplaySpacing : Comp.TimePicker.DisplaySpacing
            });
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
                    {
                        var clock24 = Is24Hour;
                        var offset = i == 0 && !clock24 ? 1 : 0;
                        var state = new ScrollFieldState(i == 0 ? clock24 ? 24 : 12 : 60,
                            i == 0 ? HourForDisplay - offset : Value.Minute);
                        var field = new ScrollField {
                            Name = i == 0 ? "PART_HourScroll" : "PART_MinuteScroll",
                            State = state, FlowDirection = FlowDirection.LeftToRight,
                            OptionDescription = option => DateTimeStrings.DescribeTimeNumber(option + offset, index == 0, clock24)
                        };
                        // Twelve-hour options are 0..11, while their visible labels are 1..12.
                        if (offset != 0)
                            field.ItemTemplate = new FuncDataTemplate<ScrollFieldItem>((item, _) => new ScrollFieldNumber {
                                Index = item!.Index + offset,
                                [!ScrollFieldNumber.IsSelectedProperty] = item[!ScrollFieldItem.IsSelectedProperty],
                                [!ScrollFieldNumber.SelectedContentColorProperty] = field[!ScrollField.SelectedContentColorProperty],
                                [!ScrollFieldNumber.UnselectedContentColorProperty] = field[!ScrollField.UnselectedContentColorProperty]
                            });
                        BindDimension(field, ScrollField.ItemHeightProperty, Comp.TimeScroll.ItemHeight);
                        BindDimension(field, Control.WidthProperty, width);
                        BindDimension(field, Control.HeightProperty, fieldHeight);
                        field.Classes.Add("time-scroll");
                        AutomationProperties.SetName(field,
                            DateTimeStrings.Get(i == 0 ? "TimePickerHourSelection" : "TimePickerMinuteSelection"));
                        state.PropertyChanged += (_, change) => {
                            if (change.Property != ScrollFieldState.SelectedOptionProperty
                                || _fields[index] != field || !owner.IsAttachedToVisualTree()) return;
                            var selected = index == 0 ? clock24 ? state.SelectedOption
                                : (state.SelectedOption + 1) % 12 + (IsPm ? 12 : 0) : state.SelectedOption;
                            // A programmatic scroll to the current time has no write to perform.
                            // Do not retain an obsolete echo until the following frame.
                            if (selected == (index == 0 ? Value.Hour : Value.Minute)) return;
                            _scrollToTime[index]?.Dispose();
                            // LaunchedEffect(selectedOption): publish at the composition boundary,
                            // not while Pager is updating its page and offset together.
                            _scrollToTime[index] = AnimationScope.Get(owner).ScheduleFrameCommit(() => {
                                _scrollToTime[index] = null;
                                if (index == 0) SetHour(clock24 ? state.SelectedOption
                                    : (state.SelectedOption + 1) % 12 + (IsPm ? 12 : 0));
                                else SetMinute(state.SelectedOption);
                            });
                        };
                        _fields[i] = field;
                        column.Children.Add(field);
                        break;
                    }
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
                            if (!touchActivation) _clock?.Activate();
                        };
                        _fields[i] = button;
                        column.Children.Add(button);
                        break;
                    }
                }

                numbers.Children.Add(column);
                if (i == 0)
                {
                    var separator = new TextBlock {
                        Text = ":", TextAlignment = TextAlignment.Center,
                        RenderTransform = new TranslateTransform(0, -4), // DisplaySeparator Modifier.offset(y = -4.dp).
                        VerticalAlignment = VerticalAlignment.Top
                    };
                    BindDimension(separator, Control.WidthProperty, kind switch {
                        TimeEntryKind.Scroll => Comp.TimeScroll.SeparatorWidth,
                        TimeEntryKind.Input => Vibrant ? Comp.TimeInput.VibrantSeparatorWidth : Comp.TimeInput.SeparatorWidth,
                        _ => Vibrant ? Comp.TimePicker.VibrantSeparatorWidth : Comp.TimePicker.SeparatorWidth
                    });
                    BindDimension(separator, Control.HeightProperty, fieldHeight);
                    // Preserve the original integer division for the baseline and odd heights.
                    BindDimension(separator, TextBlock.PaddingProperty, x => new Thickness(0, Math.Truncate((x[0] - 64) / 2), 0, 0), fieldHeight);
                    separator.Classes.Add("time-separator");
                    numbers.Children.Add(separator);
                }
            }

            display.Children.Add(numbers);
            if (sideControls)
            {
                var side = new TimeSideControlLayout { VerticalAlignment = VerticalAlignment.Top };
                BindDimension(side, Control.HeightProperty, fieldHeight);
                if (!Is24Hour)
                    for (int i = 0; i < 2; i++)
                    {
                        int period = i;
                        var button = new TimePeriodButton {
                            Content = DateTimeStrings.Get(i == 0 ? "TimePickerAM" : "TimePickerPM"),
                            MinWidth = 0
                        };
                        button.Classes.Add("side-control");
                        button.Bind(StyledElement.ThemeProperty, new DynamicResourceExtension("MaterialTimePeriodTheme"));
                        button.Click += (_, _) => SelectPeriod(period);
                        _periods[i] = button;
                        side.Children.Add(button);
                    }
                _togglePresenter!.HorizontalContentAlignment = HorizontalAlignment.Center;
                _togglePresenter.VerticalContentAlignment = VerticalAlignment.Center;
                side.Children.Add(_togglePresenter);
                display.Children.Add(side);
            }
            else if (!Is24Hour)
            {
                var periods = new TimePeriodGroup {
                    Orientation = _horizontal ? Orientation.Horizontal : Orientation.Vertical,
                    FlowDirection = FlowDirection.LeftToRight // HorizontalPeriodToggle uses absolute place(), including RTL.
                };
                MaterialTokenKey<double> periodWidth = _horizontal ? Comp.TimePicker.PeriodSelectorHorizontalContainerWidth : kind switch {
                    TimeEntryKind.Scroll => Comp.TimeScroll.PeriodSelectorContainerWidth,
                    TimeEntryKind.Input => Vibrant ? Comp.TimeInput.VibrantPeriodSelectorContainerWidth : Comp.TimeInput.PeriodSelectorContainerWidth,
                    _ => Vibrant ? Comp.TimePicker.VibrantPeriodSelectorVerticalContainerWidth : Comp.TimePicker.PeriodSelectorVerticalContainerWidth
                };
                MaterialTokenKey<double> periodHeight = _horizontal
                    ? Vibrant ? Comp.TimePicker.VibrantPeriodSelectorHorizontalContainerHeight : Comp.TimePicker.PeriodSelectorHorizontalContainerHeight
                    : fieldHeight;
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
                    int period = i;
                    var button = new TimePeriodButton {
                        Content = DateTimeStrings.Get(i == 0 ? "TimePickerAM" : "TimePickerPM"),
                        Padding = new Thickness(0), MinWidth = 0
                    };
                    BindDimension(button, Control.HeightProperty, x => _horizontal ? x[0] : (x[0] - x[1]) / 2, periodHeight, periodSpacing);
                    BindDimension(button, Control.WidthProperty, x => _horizontal ? (x[0] - x[1]) / 2 : x[0], periodWidth, periodSpacing);
                    button.Bind(StyledElement.ThemeProperty, new DynamicResourceExtension("MaterialTimePeriodTheme"));
                    button.Click += (_, _) => SelectPeriod(period);
                    if (kind == TimeEntryKind.Dial) button.GotFocus += (_, _) => _clock?.SetDialFocusable(false);
                    _periods[i] = button;
                    periods.Children.Add(button);
                }

                display.Children.Add(periods);
            }

            if (!sideControls && _togglePresenter is not null) display.Children.Add(_togglePresenter);
            main.Children.Add(display);
            if (kind == TimeEntryKind.Dial)
            {
                _clock = new ClockFace(this) { Margin = default };
                BindDimension(_clock, Control.WidthProperty, Comp.TimePicker.ClockDialContainerSize);
                BindDimension(_clock, Control.HeightProperty, Comp.TimePicker.ClockDialContainerSize);
                if (!_horizontal)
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

    internal static void BindDimension(Control target, AvaloniaProperty property, MaterialTokenKey<double> key) =>
        BindDimension(target, property, x => x[0], key);

    internal static void BindDimension(Control target, AvaloniaProperty property,
        Func<double[], object> project, params MaterialTokenKey<double>[] keys)
    {
        var binding = new MultiBinding {
            Priority = BindingPriority.LocalValue,
            Converter = new DimensionConverter(keys, project)
        };
        binding.Bindings.Add(new Binding { RelativeSource = new RelativeSource(RelativeSourceMode.Self) });
        foreach (var key in keys) binding.Bindings.Add(new DynamicResourceExtension(key));
        target.Bind(property, binding);
    }

    private sealed class DimensionConverter(MaterialTokenKey<double>[] keys, Func<double[], object> project) : IMultiValueConverter
    {
        public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        {
            var resolved = new double[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                var value = new TokenBindingConverter(keys[i], null, null).Convert(values, typeof(double), null, culture);
                if (value is not double number) return AvaloniaProperty.UnsetValue;
                resolved[i] = number;
            }
            return project(resolved);
        }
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
                        button.UpdateValue(n, i == 0, Is24Hour);
                        button.IsSelected = (int)Selection == i;
                        button.Classes.Set("selected", (int)Selection == i);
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
                    period.SetCurrentValue(ToggleButton.IsCheckedProperty, IsPm == (i == 1));
                    period.Classes.Set("selected", IsPm == (i == 1));
                    period.ZIndex = IsPm == (i == 1) ? 0 : 1;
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

    private void CancelScrollEffects()
    {
        for (var i = 0; i < 2; i++)
        {
            _scrollToTime[i]?.Dispose(); _scrollToTime[i] = null;
            _timeToScroll[i]?.Dispose(); _timeToScroll[i] = null;
        }
    }

    private void QueueTimeToScroll(int index, bool initial = false)
    {
        if (_fields[index] is not ScrollField { State: { } state } || !owner.IsAttachedToVisualTree()) return;
        _timeToScroll[index]?.Dispose();
        _timeToScroll[index] = AnimationScope.Get(owner).ScheduleFrameCommit(() => {
            _timeToScroll[index] = null;
            if (initial && _state is { } shared)
            {
                // The selectedOption effect also runs on first composition.
                if (index == 0) shared.Hour = Is24Hour ? state.SelectedOption
                    : (state.SelectedOption + 1) % 12 + (IsPm ? 12 : 0);
                else shared.Minute = state.SelectedOption;
            }
            var option = index == 0 ? Is24Hour ? Value.Hour : HourForDisplay - 1 : Value.Minute;
            // Keep TimeScrollImpl's asymmetry. Hour always requests a default-priority
            // scroll (rejected during a user drag); minute explicitly excludes scrolling.
            if (index == 0 || state.SelectedOption != option && !state.IsScrollInProgress)
                _ = state.ScrollToOptionAsync(option);
        });
    }
}
