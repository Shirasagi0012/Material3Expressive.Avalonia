// Portions translated from AndroidX DatePicker.kt and DateRangePicker.kt.
// Copyright 2023 The Android Open Source Project. Licensed under Apache-2.0 (LICENSE.txt).

using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Layout;
using Material3Expressive.Foundation;

namespace Material3Expressive.Components;

// WeekDays and each Month row use the same seven non-weighted children. Measure
// in logical order against the remaining width, then place with SpaceEvenly.
internal readonly struct DateColumns
{
    private readonly double _scale;
    private readonly int _width, _cell;
    private readonly float _gap;

    internal DateColumns(Control owner, double width, double cellWidth)
    {
        _scale = LayoutHelper.GetLayoutScale(owner);
        _cell = MathUtils.DipToPx(cellWidth, _scale);
        _width = double.IsFinite(width) ? MathUtils.DipToPx(width, _scale) : 7 * _cell;
        _gap = Math.Max(0, _width - 7 * _cell) / 8f;
    }

    internal double Width => _width / _scale;

    internal Rect Cell(int column, double top, double height)
    {
        var start = Math.Min(column * _cell, _width);
        var x = start + MathUtils.RoundToInt((column + 1) * _gap);
        return new Rect(x / _scale, top, Math.Min(_cell, _width - start) / _scale, height);
    }
}

internal sealed class DateWeekdayRow : Panel
{
    public static readonly StyledProperty<double> DayCellWidthProperty =
        DateMonthPanel.DayCellWidthProperty.AddOwner<DateWeekdayRow>();
    public double DayCellWidth { get => GetValue(DayCellWidthProperty); set => SetValue(DayCellWidthProperty, value); }

    static DateWeekdayRow() => AffectsMeasure<DateWeekdayRow>(DayCellWidthProperty);

    protected override Size MeasureOverride(Size availableSize)
    {
        var columns = new DateColumns(this, availableSize.Width, DayCellWidth);
        for (var i = 0; i < Children.Count; i++)
            Children[i].Measure(columns.Cell(i, 0, availableSize.Height).Size);
        return new Size(columns.Width, Children.Max(child => child.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var columns = new DateColumns(this, finalSize.Width, DayCellWidth);
        for (var i = 0; i < Children.Count; i++)
            Children[i].Arrange(columns.Cell(i, 0, finalSize.Height));
        return finalSize;
    }
}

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
        _offset = ((int)month.DayOfWeek - DesktopDateFormat.WeekFor(culture).First + 7) % 7;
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

    // Starting Tab traversal at the strip itself can return a disabled
    // descendant. Continue from the chronological edge of this page.
    internal void MovePastMonth(IFocusManager focus, bool forward) =>
        focus.TryMoveFocus(forward ? NavigationDirection.Next : NavigationDirection.Previous,
            new FindNextElementOptions { FocusedElement = forward ? _days[^1] : _days[0] });

    internal DateCellButton? FocusTarget(int day, int direction)
    {
        var target = _days[day - 1];
        if (target.IsEffectivelyEnabled) return target;
        return direction switch
        {
            > 0 => _days.FirstOrDefault(button => button.IsEffectivelyEnabled),
            < 0 => _days.LastOrDefault(button => button.IsEffectivelyEnabled),
            _ => null
        };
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
        var columns = new DateColumns(this, available.Width, DayCellWidth);
        for (var i = 0; i < _days.Count; i++)
            _days[i].Measure(columns.Cell((i + _offset) % 7, 0, DayCellHeight).Size);
        return new Size(columns.Width, 6 * DayCellHeight);
    }

    protected override Size ArrangeOverride(Size size)
    {
        var columns = new DateColumns(this, size.Width, DayCellWidth);
        for (int i = 0; i < _days.Count; i++)
        {
            int row = (i + _offset) / 7;
            _days[i].Arrange(columns.Cell((i + _offset) % 7, row * DayCellHeight, DayCellHeight));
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
        // DateRangePicker.kt drawRangeBackground draws across full rows. Its two
        // endpoints use seven equal spans (including half the spacing at either edge).
        var first = start.DayNumber - _month.DayNumber;
        var last = end.DayNumber - _month.DayNumber;
        var from = _offset + Math.Max(0, first);
        var to = _offset + Math.Min(_days.Count - 1, last);
        var span = Bounds.Width / 7;
        var gap = span - DayCellWidth;
        var startX = from % 7 * span + gap / 2 + (first >= 0 ? DayCellWidth / 2 : 0);
        var endX = to % 7 * span + gap / 2 + (last < _days.Count ? DayCellWidth / 2 : DayCellWidth);
        for (var row = from / 7; row <= to / 7; row++)
        {
            var left = row == from / 7 ? startX : 0;
            var right = row == to / 7 ? endX : Bounds.Width;
            context.DrawRectangle(RangeBrush, null,
                new Rect(left, row * DayCellHeight + RangeIndicatorTopOffset, Math.Max(0, right - left), RangeIndicatorHeight));
        }
    }
}
