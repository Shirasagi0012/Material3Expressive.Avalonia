using Avalonia;
using Avalonia.Controls;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Components;

// Keep the native template's fixed row/column structure while accepting live token values
// on a StyledElement. Updating the definitions also invalidates Grid's layout caches.
internal sealed class NativePickerPresenterGrid : Grid
{
    protected override Type StyleKeyOverride => typeof(Grid);

    public static readonly StyledProperty<double> ActionRowHeightProperty =
        AvaloniaProperty.Register<NativePickerPresenterGrid, double>(
            nameof(ActionRowHeight), NativePickerTokenSource.DefaultSize(Comp.NativePicker.ActionRowHeight));

    public double ActionRowHeight { get => GetValue(ActionRowHeightProperty); set => SetValue(ActionRowHeightProperty, value); }

    public NativePickerPresenterGrid() =>
        RowDefinitions = [new(GridLength.Star), new(new GridLength(ActionRowHeight))];

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ActionRowHeightProperty)
            RowDefinitions[1].Height = new GridLength(ActionRowHeight);
    }
}

internal sealed class NativeCalendarItemGrid : Grid
{
    protected override Type StyleKeyOverride => typeof(Grid);

    public static readonly StyledProperty<double> HeaderHeightProperty =
        AvaloniaProperty.Register<NativeCalendarItemGrid, double>(
            nameof(HeaderHeight), NativePickerTokenSource.DefaultSize(Comp.NativeCalendar.HeaderHeight));

    public double HeaderHeight { get => GetValue(HeaderHeightProperty); set => SetValue(HeaderHeightProperty, value); }

    public NativeCalendarItemGrid() =>
        RowDefinitions = [new(new GridLength(HeaderHeight)), new(GridLength.Star)];

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == HeaderHeightProperty)
            RowDefinitions[0].Height = new GridLength(HeaderHeight);
    }
}

internal sealed class NativeCalendarHeaderGrid : Grid
{
    protected override Type StyleKeyOverride => typeof(Grid);

    public static readonly StyledProperty<double> NavigationColumnWidthProperty =
        AvaloniaProperty.Register<NativeCalendarHeaderGrid, double>(
            nameof(NavigationColumnWidth), NativePickerTokenSource.DefaultSize(Comp.NativeCalendar.NavigationColumnWidth));

    public double NavigationColumnWidth { get => GetValue(NavigationColumnWidthProperty); set => SetValue(NavigationColumnWidthProperty, value); }

    public NativeCalendarHeaderGrid()
    {
        var width = new GridLength(NavigationColumnWidth);
        ColumnDefinitions = [new(width), new(GridLength.Star), new(width)];
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == NavigationColumnWidthProperty)
        {
            ColumnDefinitions[0].Width = new GridLength(NavigationColumnWidth);
            ColumnDefinitions[2].Width = new GridLength(NavigationColumnWidth);
        }
    }
}

internal sealed class NativeCalendarMonthGrid : Grid
{
    protected override Type StyleKeyOverride => typeof(Grid);

    public static readonly StyledProperty<double> WeekdayRowHeightProperty =
        AvaloniaProperty.Register<NativeCalendarMonthGrid, double>(
            nameof(WeekdayRowHeight), NativePickerTokenSource.DefaultSize(Comp.NativeCalendar.WeekdayRowHeight));
    public static readonly StyledProperty<double> DayRowHeightProperty =
        AvaloniaProperty.Register<NativeCalendarMonthGrid, double>(
            nameof(DayRowHeight), NativePickerTokenSource.DefaultSize(Comp.NativeCalendar.DayRowHeight));

    public double WeekdayRowHeight { get => GetValue(WeekdayRowHeightProperty); set => SetValue(WeekdayRowHeightProperty, value); }
    public double DayRowHeight { get => GetValue(DayRowHeightProperty); set => SetValue(DayRowHeightProperty, value); }

    public NativeCalendarMonthGrid()
    {
        // CalendarItem fills a weekday header and six weeks, even for a short month.
        ColumnDefinitions = new ColumnDefinitions("*,*,*,*,*,*,*");
        RowDefinitions.Add(new RowDefinition(new GridLength(WeekdayRowHeight)));
        for (var week = 0; week < 6; week++)
            RowDefinitions.Add(new RowDefinition(new GridLength(DayRowHeight)));
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == WeekdayRowHeightProperty)
            RowDefinitions[0].Height = new GridLength(WeekdayRowHeight);
        else if (change.Property == DayRowHeightProperty)
        {
            for (var row = 1; row < RowDefinitions.Count; row++)
                RowDefinitions[row].Height = new GridLength(DayRowHeight);
        }
    }
}
