// AndroidX DateRangePicker.VerticalMonthsList, pinned baseline. Apache-2.0.
using Avalonia.Controls;

namespace Material3Expressive.Components;

internal sealed class DateRangeMonthList(DateOnly first, DateOnly last, DateOnly initial,
    Func<DateOnly, Control> create, Action<DateOnly> changed) : DatePickerLazyColumn(
        MonthIndex(last, first) + 1, MonthIndex(initial, first),
        index => create(first.AddMonths(index)), index => changed(first.AddMonths(index)))
{
    internal DateOnly FirstVisibleMonth => first.AddMonths(FirstVisibleIndex);
    internal void ScrollToMonth(DateOnly month) => ScrollToRow(MonthIndex(month, first));
    internal void BringMonthIntoView(DateOnly month) => BringRowIntoView(MonthIndex(month, first));

    private static int MonthIndex(DateOnly month, DateOnly origin) =>
        (month.Year - origin.Year) * 12 + month.Month - origin.Month;
}
