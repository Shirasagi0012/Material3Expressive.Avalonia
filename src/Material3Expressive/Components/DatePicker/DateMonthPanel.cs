// Portions translated from AndroidX DatePicker.kt and DateRangePicker.kt.
// Copyright 2023 The Android Open Source Project. Licensed under Apache-2.0 (LICENSE.txt).

using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;

namespace Material3Expressive.Components;

internal sealed class DateMonthPanel : Control
{
    public static readonly StyledProperty<double> DayCellWidthProperty =
        AvaloniaProperty.Register<DateMonthPanel, double>(nameof(DayCellWidth), 48);
    public static readonly StyledProperty<double> DayCellHeightProperty =
        AvaloniaProperty.Register<DateMonthPanel, double>(nameof(DayCellHeight), 48);
    public static readonly StyledProperty<double> RangeIndicatorHeightProperty =
        AvaloniaProperty.Register<DateMonthPanel, double>(nameof(RangeIndicatorHeight), 40);
    public static readonly StyledProperty<double> RangeIndicatorTopOffsetProperty =
        AvaloniaProperty.Register<DateMonthPanel, double>(nameof(RangeIndicatorTopOffset), 4);

    public double DayCellWidth { get => GetValue(DayCellWidthProperty); set => SetValue(DayCellWidthProperty, value); }
    public double DayCellHeight { get => GetValue(DayCellHeightProperty); set => SetValue(DayCellHeightProperty, value); }
    public double RangeIndicatorHeight { get => GetValue(RangeIndicatorHeightProperty); set => SetValue(RangeIndicatorHeightProperty, value); }
    public double RangeIndicatorTopOffset { get => GetValue(RangeIndicatorTopOffsetProperty); set => SetValue(RangeIndicatorTopOffsetProperty, value); }

    static DateMonthPanel()
    {
        AffectsMeasure<DateMonthPanel>(DayCellWidthProperty, DayCellHeightProperty);
        AffectsArrange<DateMonthPanel>(DayCellWidthProperty, DayCellHeightProperty);
        AffectsRender<DateMonthPanel>(DayCellWidthProperty, DayCellHeightProperty,
            RangeIndicatorHeightProperty, RangeIndicatorTopOffsetProperty, RangeBrushProperty);
    }

    private readonly List<DateCellButton> _days = [];

    public static readonly StyledProperty<IBrush?> RangeBrushProperty =
        AvaloniaProperty.Register<DateMonthPanel, IBrush?>(nameof(RangeBrush));

    public IBrush? RangeBrush
    {
        get => GetValue(RangeBrushProperty);
        set => SetValue(RangeBrushProperty, value);
    }

    private readonly DateOnly _month;
    internal DateOnly Month => _month;
    private readonly int _offset;
    private DateRange _selection;

    internal void UpdateDescriptions(Func<DateOnly, string> description)
    {
        foreach (var button in _days)
            if (button.Tag is DateOnly date) AutomationProperties.SetName(button, description(date));
    }

    internal DateMonthPanel(
        DateOnly month,
        CultureInfo culture,
        Func<DateOnly, bool> selectable,
        Action<DateOnly> select,
        Action<DateOnly> focus,
        Action? returnFocus = null,
        Func<bool>? scrolling = null,
        Func<DateOnly, string>? description = null
    )
    {
        _month = month;
        _offset = ((int)month.DayOfWeek - (int)culture.DateTimeFormat.FirstDayOfWeek + 7) % 7;
        for (int day = 1; day <= DateTime.DaysInMonth(month.Year, month.Month); day++)
        {
            var date = new DateOnly(month.Year, month.Month, day);
            var button = new DateCellButton { Content = DateTimeStrings.LocalizeDigits(day.ToString(culture), culture), IsEnabled = selectable(date), Tag = date };
            button.Bind(ThemeProperty, new DynamicResourceExtension("MaterialDateDayTheme"));
            button.Classes.Set("today", date == DateOnly.FromDateTime(DateTime.Now));
            AutomationProperties.SetName(button, description?.Invoke(date) ?? DesktopDateFormat.Format(date, culture, true));
            button.Click += (_, _) => select(date);
            _days.Add(button);
            button.KeyDown += (_, e) => {
                if (returnFocus is not null)
                {
                    var enabled = _days.Where(child => child.IsEffectivelyEnabled).ToArray();
                    var index = Array.IndexOf(enabled, button);
                    if (e.Key == Key.Tab && index == 0 && e.KeyModifiers == KeyModifiers.Shift)
                    {
                        returnFocus(); e.Handled = true; return;
                    }
                    if (e.Key == Key.Tab && index == enabled.Length - 1 && e.KeyModifiers == KeyModifiers.None)
                    {
                        TopLevel.GetTopLevel(this)?.FocusManager?.TryMoveFocus(NavigationDirection.Down);
                        e.Handled = true; return;
                    }
                    if ((index == 0 || index == enabled.Length - 1) && scrolling?.Invoke() == true)
                    {
                        e.Handled = true; return;
                    }
                    if (e.Key is Key.Left or Key.Right)
                    {
                        var forward = (e.Key == Key.Right) != (FlowDirection == FlowDirection.RightToLeft);
                        var target = index + (forward ? 1 : -1);
                        if (target >= 0 && target < enabled.Length) enabled[target].Focus(NavigationMethod.Directional);
                        else
                        {
                            var edge = forward ? new DateOnly(date.Year, date.Month, DateTime.DaysInMonth(date.Year, date.Month))
                                : new DateOnly(date.Year, date.Month, 1);
                            if (forward && edge < DateOnly.MaxValue || !forward && edge > DateOnly.MinValue)
                                focus(edge.AddDays(forward ? 1 : -1));
                        }
                        e.Handled = true; return;
                    }
                }
                int delta = e.Key switch {
                    Key.Left => FlowDirection == FlowDirection.RightToLeft ? 1 : -1,
                    Key.Right => FlowDirection == FlowDirection.RightToLeft ? -1 : 1, Key.Up => -7, Key.Down => 7, _ => 0
                };
                if (delta != 0 && date.DayNumber + delta >= 0 && date.DayNumber + delta <= DateOnly.MaxValue.DayNumber)
                {
                    focus(date.AddDays(delta));
                    e.Handled = true;
                }
                else if (e.Key is Key.PageUp or Key.PageDown)
                {
                    int change = e.Key == Key.PageUp ? -1 : 1;
                    if ((date.Year == 1 && date.Month == 1 && change < 0) ||
                        (date.Year == 9999 && date.Month == 12 && change > 0)) return;
                    focus(date.AddMonths(change));
                    e.Handled = true;
                }
                else if (e.Key is Key.Home or Key.End)
                {
                    focus(new DateOnly(date.Year, date.Month,
                        e.Key == Key.Home ? 1 : DateTime.DaysInMonth(date.Year, date.Month)));
                    e.Handled = true;
                }
            };
            LogicalChildren.Add(button);
            VisualChildren.Add(button);
        }
    }

    internal void UpdateSelection(DateRange value)
    {
        _selection = value;
        foreach (var child in _days)
        {
            var date = (DateOnly)child.Tag!;
            child.SetSelection(date == value.Start || date == value.End, date == value.Start, date >= value.Start && date <= value.End);
        }

        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size available)
    {
        foreach (var child in _days) child.Measure(new Size(DayCellWidth, DayCellHeight));
        return new Size(Double.IsInfinity(available.Width) ? 7 * DayCellWidth : available.Width, 6 * DayCellHeight);
    }

    // Layout and the range highlight use the same seven columns with space at both edges.
    private double ColumnGap(double width) => (width - 7 * DayCellWidth) / 8;
    private double DayLeft(int index, double gap) => gap + (index + _offset) % 7 * (DayCellWidth + gap);

    protected override Size ArrangeOverride(Size size)
    {
        double gap = ColumnGap(size.Width);
        for (int i = 0; i < _days.Count; i++)
        {
            int row = (i + _offset) / 7;
            _days[i].Arrange(new Rect(DayLeft(i, gap), row * DayCellHeight, DayCellWidth, DayCellHeight));
        }

        return size;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        // A drawn transparent fill gives the calendar a hit surface between day buttons too.
        context.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size));
        if (_selection.Start is not { } start || _selection.End is not { } end || end < _month ||
            start > _month.AddDays(_days.Count - 1)) return;
        double gap = ColumnGap(Bounds.Width);
        int startIndex = start.DayNumber - _month.DayNumber;
        int endIndex = end.DayNumber - _month.DayNumber;
        for (int row = 0; row < 6; row++)
        {
            int first = Math.Max(0, row * 7 - _offset);
            int last = Math.Min(_days.Count - 1, row * 7 + 6 - _offset);
            if (first > last) continue;
            int lo = Math.Max(first, startIndex);
            int hi = Math.Min(last, endIndex);
            if (lo > hi) continue;
            double x1 = DayLeft(lo, gap) + (lo == startIndex ? DayCellWidth / 2 : 0);
            double x2 = DayLeft(hi, gap) + (hi == endIndex ? DayCellWidth / 2 : DayCellWidth + gap);
            context.DrawRectangle(RangeBrush, null, new Rect(x1, row * DayCellHeight + RangeIndicatorTopOffset, Math.Max(0, x2 - x1), RangeIndicatorHeight));
        }
    }
}
