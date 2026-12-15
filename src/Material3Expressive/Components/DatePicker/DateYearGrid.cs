// DatePicker.YearPicker, LazyGridBeyondBoundsState and LazyGridLayoutInfo,
// pinned AndroidX baseline, Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Material3Expressive.Foundation.Input;
using static Material3Expressive.Components.DateYearRow;
using static Material3Expressive.Foundation.Tokens.LocalTokenBinding;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Components;

internal sealed class DateYearGrid(int firstYear, int lastYear, int initialYear,
    Func<int, bool> enabled, Func<int, DateCellButton> createYear)
    : DatePickerLazyColumn((lastYear - firstYear) / Columns + 1, InitialRow(initialYear, firstYear),
        index => CreateRow(firstYear + index * Columns, lastYear, enabled, createYear))
{
    private static DateYearRow CreateRow(int first, int last, Func<int, bool> enabled, Func<int, DateCellButton> create)
    {
        var row = new DateYearRow();
        // GridCells.Fixed has no trailing gap after the final line.
        if (first + Columns <= last) BindToken(row, MarginProperty, Comp.DatePickerModal.YearRowSpacing);
        for (var year = first; year < first + Columns && year <= last; year++)
        {
            var button = create(year);
            button.IsEnabled = enabled(year);
            row.Children.Add(button);
        }
        return row;
    }

    private static int InitialRow(int year, int first) => Math.Max(0, year - first - Columns) / Columns;
    internal void ShowYear(int year) => ScrollToRow(InitialRow(year, firstYear));

    private IEnumerable<DateYearRow> VisibleRows => Enumerable.Range(FirstVisibleIndex, LastVisibleIndex - FirstVisibleIndex + 1)
        .Select(ContainerFromIndex).OfType<DateYearRow>();

    internal void UpdateSelection(int year)
    {
        foreach (var button in Children.OfType<DateYearRow>().SelectMany(row => row.Children).OfType<DateCellButton>())
            button.SetSelection(Equals(button.Tag, year));
    }

    internal bool FocusVisibleYear(int year, Control origin, bool backwards = false)
    {
        UpdateLayout();
        // Prefer the visible selected year. A pinned offscreen year or a
        // date under the year overlay must not capture the Tab entry.
        var center = origin.TranslatePoint(new Point(origin.Bounds.Width / 2, 0), this)?.X ?? 0;
        var rows = backwards ? VisibleRows.Reverse() : VisibleRows;
        var target = rows.SelectMany(row => row.Children.Where(button => button.IsEffectivelyEnabled)
                .OrderBy(button => Math.Abs((button.TranslatePoint(new Point(button.Bounds.Width / 2, 0), this)?.X ?? 0) - center)))
            .OrderByDescending(button => Equals(button.Tag, year)).FirstOrDefault();
        return target?.Focus(NavigationMethod.Tab, backwards ? KeyModifiers.Shift : KeyModifiers.None) == true;
    }

    internal bool MoveFrom(DateCellButton from, NavigationDirection direction)
    {
        var density = (float)LayoutHelper.GetLayoutScale(this);
        var search = new LazyLayoutFocus(from, direction, density);
        if (!search.HasSource) return false;
        if (search.Find(VisibleRows) is { } visible) return visible.Focus(NavigationMethod.Directional);
        if (direction is not (NavigationDirection.Up or NavigationDirection.Down)) return false;

        // LazyGridBeyondBoundsState counts lines per viewport. The request
        // expands one ITEM at a time; sibling columns are not candidates yet.
        var line = VisibleRows.Max(row => row.DesiredSize.Height);
        var limit = LazyLayoutFocus.ExtraItemLimit(line > 0 ? (int)(Bounds.Height / line) : 1);
        var step = direction == NavigationDirection.Up ? -1 : 1;
        var edge = step < 0 ? FirstVisibleIndex * Columns - 1 : (LastVisibleIndex + 1) * Columns;
        for (var offset = edge; Math.Abs(offset - edge) < limit && offset >= 0 && offset <= lastYear - firstYear; offset += step)
        {
            if (!enabled(firstYear + offset)) continue;
            var row = (DateYearRow)RowForDirectionalFocus(offset / Columns);
            return row.Children[offset % Columns].Focus(NavigationMethod.Directional);
        }
        return false;
    }
}
