using Material3Expressive.Foundation.Rendering;
using Avalonia;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;

namespace Material3Expressive.Components;

/// <summary>Material time entry content with application-bound minute-precision values.</summary>
public class TimeInput : TemplatedControl
{
    /// <summary>Host-provided touch exploration state; prevents automatic advancement after hour digits.</summary>
    public static readonly StyledProperty<bool> TouchExplorationEnabledProperty = TimePicker.TouchExplorationEnabledProperty.AddOwner<TimeInput>();
    public bool TouchExplorationEnabled { get => GetValue(TouchExplorationEnabledProperty); set => SetValue(TouchExplorationEnabledProperty, value); }
    /// <summary>Outline for the hour and minute fields. Null uses the variant's themed corners.</summary>
    public static readonly StyledProperty<MaterialShape?> TimeFieldShapeProperty =
        TimePicker.TimeFieldShapeProperty.AddOwner<TimeInput>();
    public MaterialShape? TimeFieldShape { get => GetValue(TimeFieldShapeProperty); set => SetValue(TimeFieldShapeProperty, value); }

    /// <summary>Optional state shared with other time entry modes.</summary>
    public static readonly StyledProperty<TimePickerState?> StateProperty =
        TimePicker.StateProperty.AddOwner<TimeInput>();
    public TimePickerState? State { get => GetValue(StateProperty); set => SetValue(StateProperty, value); }

    public static readonly StyledProperty<TimeOnly> SelectedTimeProperty = TimePicker.SelectedTimeProperty.AddOwner<TimeInput>();
    public static readonly StyledProperty<bool> Is24HourProperty = TimePicker.Is24HourProperty.AddOwner<TimeInput>();
    public static readonly StyledProperty<TimePickerLayout> LayoutProperty = TimePicker.LayoutProperty.AddOwner<TimeInput>();
    public static readonly StyledProperty<TimePickerVariant> VariantProperty = TimePicker.VariantProperty.AddOwner<TimeInput>();
    public static readonly StyledProperty<TimeSelection> SelectionProperty = TimePicker.SelectionProperty.AddOwner<TimeInput>();
    public static readonly StyledProperty<object?> ToggleProperty = TimePicker.ToggleProperty.AddOwner<TimeInput>();
    public static readonly StyledProperty<IDataTemplate?> ToggleTemplateProperty = TimePicker.ToggleTemplateProperty.AddOwner<TimeInput>();
    public static readonly DirectProperty<TimeInput, bool> IsInputValidProperty = AvaloniaProperty.RegisterDirect<TimeInput, bool>(nameof(IsInputValid), c => c.IsInputValid);
    private bool _isInputValid = true;
    public bool IsInputValid => _isInputValid;
    internal void SetInputValid(bool value) => SetAndRaise(IsInputValidProperty, ref _isInputValid, value);
    public TimeOnly SelectedTime { get => GetValue(SelectedTimeProperty); set => SetValue(SelectedTimeProperty, value); }
    public bool Is24Hour { get => GetValue(Is24HourProperty); set => SetValue(Is24HourProperty, value); }
    public TimePickerLayout Layout { get => GetValue(LayoutProperty); set => SetValue(LayoutProperty, value); }
    public TimePickerVariant Variant { get => GetValue(VariantProperty); set => SetValue(VariantProperty, value); }
    public TimeSelection Selection { get => GetValue(SelectionProperty); set => SetValue(SelectionProperty, value); }
    public object? Toggle { get => GetValue(ToggleProperty); set => SetValue(ToggleProperty, value); }
    public IDataTemplate? ToggleTemplate { get => GetValue(ToggleTemplateProperty); set => SetValue(ToggleTemplateProperty, value); }
    /// <summary>
    /// Refreshes generated digits, labels and accessibility names after a change to the
    /// current formatting or UI culture. Retains typed digits, selection and validation.
    /// </summary>
    public void RefreshCulture() => Controller.RefreshCulture();

    internal TimeEntryController Controller { get; }
    public TimeInput()
    {
        Controller = new TimeEntryController(this, TimeEntryKind.Input);
        SetCurrentValue(Is24HourProperty, TimePickerState.DefaultIs24Hour);

    }
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e) { base.OnApplyTemplate(e); Controller.Attach(e.NameScope); }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) { base.OnPropertyChanged(change); Controller?.Changed(change.Property); }
}
