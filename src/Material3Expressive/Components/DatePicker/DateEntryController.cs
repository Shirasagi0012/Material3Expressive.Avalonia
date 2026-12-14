// Portions translated from AndroidX DatePicker.kt and DateRangePicker.kt.
// Copyright 2023 The Android Open Source Project. Licensed under Apache-2.0 (LICENSE.txt).

using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Foundation.Tokens;
using static Material3Expressive.Foundation.Tokens.LocalTokenBinding;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Components;

internal sealed partial class DateEntryController(TemplatedControl owner, bool range)
{
    // DateRangePicker subtracts the 60dp header offset; a missing title removes defaultMinSize.
    public static readonly FuncMultiValueConverter<object?, double> HeaderHeightConverter = new(values =>
        values.ToArray() is [true, var picker, double single, double rangeHeight]
            ? picker is DateRangePicker ? Math.Max(0, rangeHeight - 60) : single
            : 0);

    private TooltipBox? _modeTooltip;
    private Separator? _headerDivider;

    // Definitions have no resource tree; resolve from their grid rather than a sibling's
    // effective Width/Height, which applications may independently override.
    private static void BindGridLengthToken(AvaloniaObject target, AvaloniaProperty property, Control host, MaterialTokenKey key)
    {
        target.Bind(property, new MultiBinding {
            Priority = BindingPriority.LocalValue,
            Converter = new FuncMultiValueConverter<object?, object>(_ =>
                TokenResolver.TryResolve(host, key, host.ActualThemeVariant, out var value) && value is double size
                    ? new GridLength(size) : AvaloniaProperty.UnsetValue),
            Bindings = { host.GetResourceObservable(key).ToBinding() }
        });
    }

    private Panel? _body;
    private DateEntryContent? _switcher;
    private DateRangeMonthList? _rangeList;
    private ContentPresenter? _title, _headline;
    private readonly DatePickerTitle _defaultTitle = range ? new DateRangePickerTitle() : new DatePickerTitle();
    private readonly Control _defaultHeadline = range ? new DateRangePickerHeadline() : new DatePickerHeadline();
    private IDisposable? _titleColorBinding, _headlineColorBinding;
    private Button? _toggle;
    private bool _updating, _years;
    private DateOnly _month;
    private StackPanel? _calendar;
    private DateMonthStrip? _monthStrip;
    private Button? _previousMonth, _nextMonth;
    private Button? _monthButton;
    private DatePickerLazyColumn? _yearRows;
    private AnimatedVisibility? _yearPane;

    // Use the live hosts, including any pinned row. A recycled month may still
    // be reachable through an automation peer or a delayed focus request.
    private IEnumerable<Control> MonthContent => _monthStrip is { } strip ? strip.Children :
        _rangeList?.Children.OfType<StackPanel>().SelectMany(row => row.Children) ?? [];

    private DateRange Selection => owner switch {
        DateRangePicker picker => picker.SelectedRange,
        DatePicker picker => new DateRange(picker.SelectedDate, null),
        _ => default
    };

    private string Text(string key, params object[] args) => DateTimeStrings.Get(key, Culture, args);

    private IDatePickerFormatter? DateFormatter => owner.GetValue(DatePicker.DateFormatterProperty);
    private string? FormatDate(DateOnly? date, bool description = false) =>
        DatePickerHeaderText.Format(date, Culture, DateFormatter, description);
    private string FormatMonth(DateOnly month) => DateFormatter is { } formatter
        ? formatter.FormatMonthYear(month, Culture) ?? "-"
        : DesktopDateFormat.FormatMonth(month, Culture);

    private CultureInfo Culture => owner.GetValue(DatePicker.CultureProperty);
    private int FirstYear => Math.Clamp(owner.GetValue(DatePicker.MinYearProperty), 1, 9999);
    private int LastYear => Math.Clamp(owner.GetValue(DatePicker.MaxYearProperty), FirstYear, 9999);
    private DatePickerDisplayMode Mode => owner.GetValue(DatePicker.DisplayModeProperty);

    internal void Attach(INameScope scope)
    {
        if (_toggle is { }) _toggle.Click -= ToggleMode;

        _switcher = scope.Get<DateEntryContent>("PART_Body");
        _title = scope.Get<ContentPresenter>("PART_Title");
        _headline = scope.Get<ContentPresenter>("PART_Headline");
        _titleColorBinding?.Dispose();
        _headlineColorBinding?.Dispose();
        _titleColorBinding = _defaultTitle.Bind(TextBlock.ForegroundProperty, _title.GetObservable(TextBlock.ForegroundProperty), BindingPriority.Template);
        _headlineColorBinding = _defaultHeadline.Bind(TextBlock.ForegroundProperty, _headline.GetObservable(TextBlock.ForegroundProperty), BindingPriority.Template);
        _toggle = scope.Get<Button>("PART_ModeToggle");
        _modeTooltip = scope.Find<TooltipBox>("PART_ModeTooltip");
        _headerDivider = scope.Find<Separator>("PART_HeaderDivider");
        BindToken(_title, Layoutable.MarginProperty, range ? Comp.DatePickerModal.RangeTitlePadding : Comp.DatePickerModal.TitlePadding);
        BindToken(_headline, Layoutable.MarginProperty, range ? Comp.DatePickerModal.RangeHeadlinePadding : Comp.DatePickerModal.HeadlinePadding);

        _switcher.Range = range;
        _toggle.Click += ToggleMode;

        NormalizeSelection();

        DateOnly date = owner.GetValue(DatePicker.DisplayedMonthProperty)
         ?? Selection.Start ?? DateOnly.FromDateTime(DateTime.Now);
        _month = ClampMonth(date);
        if (_state is null) owner.SetCurrentValue(DatePicker.DisplayedMonthProperty, _month);

        Build();
    }

    private void ToggleMode(object? sender, RoutedEventArgs e)
    {
        owner.SetCurrentValue(DatePicker.DisplayModeProperty,
            Mode == DatePickerDisplayMode.Picker ? DatePickerDisplayMode.Input : DatePickerDisplayMode.Picker);
    }

    private void UpdateView(AvaloniaProperty property)
    {
        if (_body is null || _updating) return;

        if (property == DatePicker.SelectedDateProperty || property == DateRangePicker.SelectedRangeProperty)
        {
            NormalizeSelection();
            UpdateHeader();

            foreach (var month in MonthContent.OfType<DateMonthPanel>())
                month.UpdateSelection(Selection);

            UpdateInputs();
        }
        else if (property == DatePicker.DisplayedMonthProperty)
        {
            if (owner.GetValue(DatePicker.DisplayedMonthProperty) is { } date)
                _month = ClampMonth(date);

            // Replacing the whole entry tears down its enter/exit scope. The month grid can change in place.
            if (!range && _calendar is { } && Mode == DatePickerDisplayMode.Picker)
                ShowDisplayedMonth();
            else if (range && _rangeList is { } list && Mode == DatePickerDisplayMode.Picker)
                PositionRangeMonth(list, _month);
            else if (Mode != DatePickerDisplayMode.Input)
                Build();
        }
        else if (property == DatePicker.DisplayModeProperty)
        {
            if (Selection.Start is var (year, month, _))
                _month = new DateOnly(year, month, 1);

            _years = false;
            Build();
        }
        else if (property == DatePicker.DateFormatterProperty)
        {
            // Formatting is presentation only: preserve the editor draft, focus, month strip and scroll position.
            UpdateHeader();
            if (_monthButton is not null) _monthButton.Content = FormatMonth(_month);
            foreach (var item in MonthContent)
            {
                if (item is DateMonthPanel panel) panel.UpdateDescriptions(date => FormatDate(date, true) ?? "");
                if (item is DateRangeMonthHeading { Tag: DateOnly month } label) label.Text = FormatMonth(month);
            }
            UpdateInputs(revalidate: true);
        }
        else if (property == DatePicker.CultureProperty
              || property == DatePicker.MinYearProperty
              || property == DatePicker.MaxYearProperty
              || property == DatePicker.IsDateSelectableProperty
              || property == DatePicker.IsYearSelectableProperty)
        {
            _month = ClampMonth(_month);
            NormalizeSelection();
            if (Mode == DatePickerDisplayMode.Input && property != DatePicker.CultureProperty)
            {
                if (_state is null) owner.SetCurrentValue(DatePicker.DisplayedMonthProperty, _month);
                UpdateInputs(revalidate: true);
            }
            else Build();
        }
        else if (property == DatePicker.TitleProperty
              || property == DatePicker.HeadlineProperty
              || property == DatePicker.TitleTemplateProperty
              || property == DatePicker.HeadlineTemplateProperty
              || property == DatePicker.ShowModeToggleProperty
              || property == DatePicker.ShowTitleProperty
              || property == DatePicker.ShowHeadlineProperty)
            UpdateHeader();
    }

    private DateOnly ClampMonth(DateOnly date) => new(Math.Clamp(date.Year, FirstYear, LastYear), date.Month, 1);

    private void NormalizeSelection()
    {
        var current = Selection;
        var value = DatePickerStateBase.NormalizeSelection(current, FirstYear, LastYear);
        if (value != current) WriteSelection(value);
    }

    private void WriteSelection(DateRange value)
    {
        if (owner is DateRangePicker rp) rp.SetCurrentValue(DateRangePicker.SelectedRangeProperty, value);
        else owner.SetCurrentValue(DatePicker.SelectedDateProperty, value.Start);
    }

    internal void Select(DateOnly date)
    {
        if (!Selectable(date)) return;
        DateRange current = Selection;
        WriteSelection(!range || current.Start is null || current.End is { } || date < current.Start
            ? new DateRange(date, null)
            : current with { End = date });
    }

    private bool YearAllowed(int year) => year >= FirstYear && year <= LastYear &&
        (owner.GetValue(DatePicker.IsYearSelectableProperty)?.Invoke(year) ?? true);

    private bool DayAllowed(DateOnly date) => owner.GetValue(DatePicker.IsDateSelectableProperty)?.Invoke(date) ?? true;

    private bool Selectable(DateOnly date) => YearAllowed(date.Year) && DayAllowed(date);

    private void UpdateHeader()
    {
        if (_title is null || _headline is null || _toggle is null) return;
        _defaultTitle.DisplayMode = Mode;
        _defaultTitle.Culture = Culture;
        _defaultHeadline.SetValue(DatePicker.DisplayModeProperty, Mode);
        _defaultHeadline.SetValue(DatePicker.CultureProperty, Culture);
        _defaultHeadline.SetValue(DatePicker.DateFormatterProperty, DateFormatter);
        if (_defaultHeadline is DateRangePickerHeadline rangeHeadline) rangeHeadline.SelectedRange = Selection;
        else ((DatePickerHeadline)_defaultHeadline).SelectedDate = Selection.Start;

        var titleTemplate = owner.GetValue(DatePicker.TitleTemplateProperty);
        var headlineTemplate = owner.GetValue(DatePicker.HeadlineTemplateProperty);
        _title.Content = owner.GetValue(DatePicker.TitleProperty)
            ?? (titleTemplate is null ? _defaultTitle : _defaultTitle.LocalizedTitle);
        _title.ContentTemplate = titleTemplate;
        // Existing custom templates continue receiving their string data context. Only
        // the default visual now reuses the public, independently usable content.
        _headline.Content = owner.GetValue(DatePicker.HeadlineProperty) ?? (headlineTemplate is null
            ? _defaultHeadline : _defaultHeadline is DateRangePickerHeadline pair
                ? $"{pair.StartText} – {pair.EndText}" : ((DatePickerHeadline)_defaultHeadline).HeadlineText);

        if (owner.GetValue(DatePicker.HeadlineProperty) is null && owner.GetValue(DatePicker.HeadlineTemplateProperty) is null)
        {
            AutomationProperties.SetName(_headline, AutomationProperties.GetName(_defaultHeadline));
            AutomationProperties.SetLiveSetting(_headline, AutomationLiveSetting.Polite);
        }
        else
        {
            _headline.ClearValue(AutomationProperties.NameProperty);
            _headline.ClearValue(AutomationProperties.LiveSettingProperty);
        }

        _headline.ContentTemplate = owner.GetValue(DatePicker.HeadlineTemplateProperty);
        _headline.IsVisible = owner.GetValue(DatePicker.ShowHeadlineProperty);

        _title.IsVisible = owner.GetValue(DatePicker.ShowTitleProperty);
        _toggle.IsVisible = owner.GetValue(DatePicker.ShowModeToggleProperty);
        var action = Text(Mode == DatePickerDisplayMode.Picker ? "DatePickerSwitchToInputMode" : "DatePickerSwitchToCalendarMode");
        AutomationProperties.SetName(_toggle, action);
        if (_modeTooltip is { } tooltip)
        {
            if (!_toggle.IsVisible && tooltip.State.IsVisible) tooltip.State.Dismiss();
            tooltip.IsVisible = _toggle.IsVisible;
            if (tooltip.Tooltip is PlainTooltip hint) hint.Content = action;
        }
        if (_toggle.Content is MaterialIcon icon) icon.Classes.Set("input", Mode == DatePickerDisplayMode.Input);
        if (_headerDivider is { }) _headerDivider.IsVisible = _title.IsVisible || _headline.IsVisible || _toggle.IsVisible;
    }

    private void Build()
    {
        if (_switcher is null) return;
        _updating = true;
        try
        {
            _body = new Grid { Tag = Mode };
            _rangeList = null;
            _yearRows = null;
            _monthButton = null;
            _yearPane = null;
            _monthStrip = null;
            _calendar = null;
            // AnimatedContent keeps the outgoing editor attached during exit.
            _inputs.FirstOrDefault()?.CancelPendingFocus();
            _inputs.Clear();
            UpdateHeader();
            if (_state is null) owner.SetCurrentValue(DatePicker.DisplayedMonthProperty, _month);

            if (Mode == DatePickerDisplayMode.Input)
                BuildInputs();
            else if (range)
                BuildRange();
            else
                BuildSingle();

            _switcher.Content = _body;
        }
        finally
        {
            _updating = false;
        }
    }

    private void BuildSingle()
    {
        var content = new StackPanel();
        var navigation = new Grid {
            ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto")
        };
        BindToken(navigation, Layoutable.HeightProperty, Comp.DatePickerModal.MonthNavigationHeight);
        BindToken(navigation, Layoutable.MarginProperty, Comp.DatePickerModal.CalendarHorizontalPadding);
        var (previous, previousTip) = MonthArrow("MaterialDatePreviousIcon", Text("DatePickerSwitchToPreviousMonth"), () => MoveMonth(-1));
        var (next, nextTip) = MonthArrow("MaterialDateNextIcon", Text("DatePickerSwitchToNextMonth"), () => MoveMonth(1));
        Grid.SetColumn(previousTip, 1); Grid.SetColumn(nextTip, 2);
        BindGridLengthToken(navigation.ColumnDefinitions[1], ColumnDefinition.WidthProperty,
            navigation, Comp.DatePickerModal.NavigationButtonSize);
        BindGridLengthToken(navigation.ColumnDefinitions[2], ColumnDefinition.WidthProperty,
            navigation, Comp.DatePickerModal.NavigationButtonSize);
        var calendar = new StackPanel();
        var firstYear = FirstYear;
        var lastYear = LastYear;
        var rowCount = (lastYear - firstYear) / DateYearRow.Columns + 1;
        int InitialRow() => Math.Max(0, _month.Year - firstYear - DateYearRow.Columns) / DateYearRow.Columns;
        var yearDivider = new Separator { Focusable = true };
        var label = new MaterialTextBlock { Text = FormatMonth(_month), VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetLiveSetting(label, AutomationLiveSetting.Polite);
        BindToken(label, TextBlock.ForegroundProperty, Sys.Color.OnSurfaceVariant);
        var caret = NavigationIcon("MaterialDateDropDownIcon", false);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { label, caret } };
        Button? month = null;
        void UpdateNavigation()
        {
            var action = Text(_years ? "DatePickerSwitchToDaySelection" : "DatePickerSwitchToYearSelection");
            AutomationProperties.SetName(month!, action);
            caret.ContentDescription = action;
            caret.RenderTransform = _years ? new RotateTransform(180) : null;
            if (_years)
            {
                navigation.Children.Remove(previousTip);
                navigation.Children.Remove(nextTip);
            }
            else if (!navigation.Children.Contains(previousTip))
            {
                navigation.Children.Add(previousTip);
                navigation.Children.Add(nextTip);
            }
        }
        var years = new DatePickerLazyColumn(rowCount, InitialRow(), CreateYearRow);
        bool FocusVisibleYear(bool backwards = false)
        {
            years.UpdateLayout();
            // DatePicker.kt tries the selected FocusRequester first, then searches down
            // from the menu. Offscreen retained rows and the month below are not targets.
            var origin = backwards ? yearDivider : (Control)month!;
            var center = origin.TranslatePoint(new Point(origin.Bounds.Width / 2, 0), years)?.X ?? 0;
            var target = years.GetVisualDescendants().OfType<DateCellButton>()
                .Where(button => button.IsEffectivelyEnabled)
                .Select(button => (Button: button, Row: ((int)button.Tag! - firstYear) / DateYearRow.Columns))
                .Where(item => item.Row >= years.FirstVisibleIndex && item.Row <= years.LastVisibleIndex)
                .OrderByDescending(item => Equals(item.Button.Tag, _month.Year))
                .ThenBy(item => backwards ? -item.Row : item.Row)
                .ThenBy(item => Math.Abs((item.Button.TranslatePoint(new Point(item.Button.Bounds.Width / 2, 0), years)?.X ?? 0) - center))
                .FirstOrDefault().Button;
            return target?.Focus(NavigationMethod.Tab, backwards ? KeyModifiers.Shift : KeyModifiers.None) == true;
        }
        void ExitYears(bool backwards)
        {
            if (backwards) month?.Focus(NavigationMethod.Tab, KeyModifiers.Shift);
            else TopLevel.GetTopLevel(owner)?.FocusManager?.TryMoveFocus(NavigationDirection.Next,
                new FindNextElementOptions { FocusedElement = yearDivider });
        }
        yearDivider.GotFocus += (_, e) =>
        {
            var backwards = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
            if (!backwards || !FocusVisibleYear(backwards: true)) ExitYears(backwards);
        };
        BindToken(years, Layoutable.HeightProperty, Comp.DatePickerModal.YearScrollHeight);
        BindToken(years, Layoutable.MarginProperty, Comp.DatePickerModal.CalendarHorizontalPadding);
        Control CreateYearRow(int index)
        {
            var row = new DateYearRow();
            // Arrangement.spacedBy has no trailing gap after the final row.
            if (index + 1 < rowCount) BindToken(row, Layoutable.MarginProperty, Comp.DatePickerModal.YearRowSpacing);
            for (var column = 0; column < DateYearRow.Columns; column++)
            {
                var year = firstYear + index * DateYearRow.Columns + column;
                if (year <= lastYear) row.Children.Add(CreateYear(year));
            }
            return row;
        }
        Button CreateYear(int year)
        {
            var localizedYear = DateTimeStrings.LocalizeDigits(year.ToString(Culture), Culture);
            var button = new DateCellButton { Content = localizedYear, Tag = year };
            button.Click += (_, _) => {
                _years = false;
                if (_yearPane is { }) _yearPane.Visible = false;
                UpdateNavigation();
                var target = new DateOnly(year, _month.Month, 1);
                _monthStrip?.JumpToMonth(target);
            };
            button.Bind(StyledElement.ThemeProperty, new DynamicResourceExtension("MaterialDateYearTheme"));
            BindToken(button, Layoutable.WidthProperty, Comp.DatePickerModal.SelectionYearContainerWidth);
            BindToken(button, Layoutable.HeightProperty, Comp.DatePickerModal.SelectionYearContainerHeight);
            button.SetSelection(year == _month.Year);
            button.Classes.Set("today", year == DateTime.Today.Year);
            button.IsEnabled = YearAllowed(year);
            AutomationProperties.SetName(button, Text("DatePickerNavigateToYearDescription", localizedYear));
            button.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Tab && (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) == 0)
                {
                    ExitYears(e.KeyModifiers.HasFlag(KeyModifiers.Shift)); e.Handled = true;
                }
                else if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down)
                {
                    var direction = e.Key switch { Key.Left => NavigationDirection.Left, Key.Right => NavigationDirection.Right,
                        Key.Up => NavigationDirection.Up, _ => NavigationDirection.Down };
                    if (e.Key is Key.Up or Key.Down)
                    {
                        var row = (year - firstYear) / DateYearRow.Columns;
                        var step = e.Key == Key.Up ? -1 : 1;
                        var enabled = owner.GetValue(DatePicker.IsYearSelectableProperty);
                        for (var i = row + step; i >= 0 && i < rowCount; i += step)
                        {
                            var start = firstYear + i * DateYearRow.Columns;
                            var preferred = start + (year - firstYear) % DateYearRow.Columns;
                            var target = Enumerable.Range(start, Math.Min(DateYearRow.Columns, lastYear - start + 1))
                                .Where(y => enabled?.Invoke(y) ?? true)
                                .OrderBy(y => Math.Abs(y - preferred)).FirstOrDefault();
                            if (target == 0) continue;
                            var container = (DateYearRow)button.FindAncestorOfType<DatePickerLazyColumn>()!.RowForDirectionalFocus(i);
                            ((Button)container.Children[target - start]).Focus(NavigationMethod.Directional);
                            e.Handled = true;
                            return;
                        }
                    }
                    TopLevel.GetTopLevel(owner)?.FocusManager?.TryMoveFocus(direction);
                    e.Handled = true;
                }
            };
            return button;
        }

        var yearContent = new StackPanel { Children = { years, yearDivider } };
        yearContent.Bind(Panel.BackgroundProperty, new Binding(nameof(TemplatedControl.Background)) { Source = owner });
        var yearVisibility = new AnimatedVisibility {
            Visible = _years, VerticalAlignment = VerticalAlignment.Top, ClipToBounds = true, Content = yearContent,
            Enter = new ExpandVertically { Spec = _switcher!.SizeSpec(true) } +
                new FadeIn { InitialAlpha = 0.6, Spec = _switcher.EffectsSpec() },
            Exit = new ShrinkVertically { Spec = _switcher.SizeSpec(true) } + new FadeOut { Spec = _switcher.EffectsSpec(true) }
        };
        month = Button(FormatMonth(_month), () => {
            _years = !_years;
            yearVisibility.Visible = _years;
            UpdateNavigation();
            if (_years)
            {
                var manager = TopLevel.GetTopLevel(owner)?.FocusManager;
                var previousFocus = manager?.GetFocusedElement();
                Dispatcher.UIThread.Post(() => {
                    if (!_years || !ReferenceEquals(_yearRows, years) || !years.IsAttachedToVisualTree()) return;
                    years.ScrollToRow(InitialRow());
                    if (ReferenceEquals(previousFocus, manager?.GetFocusedElement()))
                        FocusVisibleYear();
                });
            }
        });
        label.Bind(TextBlock.TextProperty, new Binding(nameof(ContentControl.Content)) { Source = month });
        month.ContentTemplate = new FuncDataTemplate<string>((_, _) => row, supportsRecycling: true);
        month.KeyDown += (_, e) =>
        {
            if (_years && e.Key == Key.Tab && e.KeyModifiers == KeyModifiers.None)
            {
                if (!FocusVisibleYear()) ExitYears(false);
                e.Handled = true;
            }
        };
        month.HorizontalAlignment = HorizontalAlignment.Left;
        previous.IsEnabled = _month > new DateOnly(FirstYear, 1, 1);
        next.IsEnabled = _month < new DateOnly(LastYear, 12, 1);
        MaterialButton.SetShape(month, new RoundedCornerShape(new RelativeScalar(.5, RelativeUnit.Relative)));
        // YearPickerMenuButton inherits the ambient tint. Its text (above) and
        // the month navigation arrows retain their separate navigation color.
        month.Bind(TemplatedControl.ForegroundProperty, owner.GetObservable(TemplatedControl.ForegroundProperty));
        AutomationProperties.SetName(yearVisibility, Text("DatePickerYearPickerPaneTitle"));
        navigation.Children.Add(month);
        UpdateNavigation();
        content.Children.Add(navigation);
        calendar.Children.Add(WeekDays());
        var strip = new DateMonthStrip(new(FirstYear, 1, 1), new(LastYear, 12, 1), _month,
            Month, value => { SetMonth(value); ShowDisplayedMonth(); }, () => new ComposeAnimation.Runtime.SpringSpec<float>(
                _switcher!.Effects.DampingRatio, _switcher.Effects.Stiffness, .01f));
        BindToken(strip, Layoutable.MarginProperty, Comp.DatePickerModal.CalendarHorizontalPadding);
        _monthStrip = strip;
        calendar.Children.Add(strip);
        content.Children.Add(new Grid { Children = { calendar, yearVisibility } });
        _calendar = calendar;
        _monthButton = month;
        _previousMonth = previous;
        _nextMonth = next;
        _yearRows = years;
        _yearPane = yearVisibility;
        _body!.Children.Add(content);
    }

    private void ShowDisplayedMonth()
    {
        if (_calendar is null || _monthButton is null || _previousMonth is null || _nextMonth is null) return;
        _monthButton.Content = FormatMonth(_month);
        _monthStrip?.ShowMonth(_month);
        _previousMonth.IsEnabled = _monthStrip?.CanScrollPrevious ?? false;
        _nextMonth.IsEnabled = _monthStrip?.CanScrollNext ?? false;
        if (_yearRows is null) return;
        foreach (var button in _yearRows.GetVisualDescendants().OfType<DateCellButton>())
            button.SetSelection(button.Tag is int year && year == _month.Year);
    }

    private static MaterialIcon NavigationIcon(string resource, bool mirror)
    {
        var icon = new MaterialIcon { Width = 24, Height = 24, AutoMirror = mirror };
        icon.Bind(MaterialIcon.SourceProperty, new DynamicResourceExtension(resource));
        return icon;
    }

    private static (Button, TooltipBox) MonthArrow(string resource, string description, Action click)
    {
        var icon = NavigationIcon(resource, true);
        var button = new IconButton { Content = icon, Padding = new Thickness(0) };
        AutomationProperties.SetName(button, description);
        BindToken(button, Layoutable.WidthProperty, Comp.DatePickerModal.NavigationButtonSize);
        BindToken(button, Layoutable.HeightProperty, Comp.DatePickerModal.NavigationButtonSize);
        button.Bind(StyledElement.ThemeProperty, new DynamicResourceExtension("MaterialStandardIconButtonTheme"));
        button.Click += (_, _) => click();
        var anchor = new TooltipBox {
            Content = button, Tooltip = new PlainTooltip { Content = description },
            AnchorPosition = TooltipAnchorPosition.Above, VerticalAlignment = VerticalAlignment.Center
        };
        // Both the standard icon and its indication resolve LocalContentColor outside the button.
        BindToken(anchor, TemplatedControl.ForegroundProperty, Sys.Color.OnSurfaceVariant);
        return (button, anchor);
    }

    private void BuildRange()
    {
        var content = new DateRangeCalendarPanel { RowDefinitions = new RowDefinitions("Auto,*") };
        // DateRangePickerContent pads the whole column, including the list and its month headings.
        BindToken(content, Layoutable.MarginProperty, Comp.DatePickerModal.CalendarHorizontalPadding);
        Control weekdays = WeekDays();
        content.Children.Add(weekdays);
        BindGridLengthToken(content.RowDefinitions[0], RowDefinition.HeightProperty,
            content, Comp.DatePickerModal.WeekdayRowHeight);
        Control CreateMonth(DateOnly date)
        {
            var panel = new StackPanel();
            var label = new DateRangeMonthHeading(ScrollRangeMonth, CanScrollRangeMonth, () => Culture)
                { Text = FormatMonth(date), Tag = date };
            BindToken(label, TextBlock.ForegroundProperty, Comp.DatePickerModal.RangeSelectionMonthSubheadColor);
            BindToken(label, Layoutable.MarginProperty, Comp.DatePickerModal.RangeMonthTitleMargin);
            label.Classes.Add("date-month-title");
            panel.Children.Add(label);
            panel.Children.Add(Month(date));
            return panel;
        }
        DateRangeMonthList? list = null;
        list = new DateRangeMonthList(new(FirstYear, 1, 1), new(LastYear, 12, 1), _month, CreateMonth, month =>
        {
            if (_updating || !ReferenceEquals(_rangeList, list) || list?.IsAttachedToVisualTree() != true) return;
            _month = month;
            _updating = true;
            try
            {
                owner.SetCurrentValue(DatePicker.DisplayedMonthProperty, _month);
            }
            finally
            {
                _updating = false;
            }
        });
        _rangeList = list;
        Grid.SetRow(list, 1);
        content.Children.Add(list);
        _body!.Children.Add(content);
    }

    private bool CanScrollRangeMonth(int direction) => Mode == DatePickerDisplayMode.Picker &&
        owner.IsEffectivelyEnabled && _rangeList is { } list && list.IsAttachedToVisualTree() &&
        (direction < 0 ? list.CanScrollPrevious : list.CanScrollNext);

    internal bool ScrollRangeMonth(int direction)
    {
        if (!CanScrollRangeMonth(direction) || _rangeList is not { } list) return false;
        // DateRangePicker.customScrollActions targets the first visible item, not the
        // heading whose action was invoked. Both actions remain exposed at the bounds.
        var index = (_month.Year - FirstYear) * 12 + _month.Month - 1;
        PositionRangeMonth(list, new DateOnly(FirstYear, 1, 1).AddMonths(Math.Clamp(index + direction, 0, (LastYear - FirstYear + 1) * 12 - 1)));
        return true;
    }

    private void PositionRangeMonth(DateRangeMonthList list, DateOnly month)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (!ReferenceEquals(_rangeList, list) || !list.IsAttachedToVisualTree()) return;
            list.ScrollToMonth(month);
        }, DispatcherPriority.Loaded);
    }

    private Control WeekDays()
    {
        var row = new DateWeekdayRow();
        BindToken(row, DateWeekdayRow.DayCellWidthProperty, Comp.DatePickerModal.DayCellWidth);
        BindToken(row, Layoutable.HeightProperty, Comp.DatePickerModal.WeekdayRowHeight);
        if (!range) BindToken(row, Layoutable.MarginProperty, Comp.DatePickerModal.CalendarHorizontalPadding);
        var week = DesktopDateFormat.WeekFor(Culture);
        for (int day = 0; day < 7; day++)
        {
            var index = (week.First + day) % 7;
            var text = new MaterialTextBlock {
                Text = week.Narrow[index], TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            AutomationProperties.SetName(text, week.Full[index]);
            BindToken(text, TextBlock.ForegroundProperty, Comp.DatePickerModal.WeekdaysLabelTextColor);
            text.Classes.Add("date-weekday");
            row.Children.Add(new MaterialCenter { Child = text });
        }

        return row;
    }

    private DateMonthPanel Month(DateOnly month)
    {
        var panel = new DateMonthPanel(month, Culture, Selectable, Select, FocusDate,
            range ? null : () => _nextMonth?.Focus(NavigationMethod.Tab, KeyModifiers.Shift),
            range ? null : () => _monthStrip?.IsScrollInProgress == true,
            date => FormatDate(date, true) ?? "");
        panel.UpdateSelection(Selection);
        return panel;
    }

    private async void FocusDate(DateOnly date)
    {
        if (date.Year < FirstYear || date.Year > LastYear ||
            TopLevel.GetTopLevel(owner)?.FocusManager is not { } focus) return;

        var month = new DateOnly(date.Year, date.Month, 1);
        DateMonthPanel? Page() => MonthContent.OfType<DateMonthPanel>().FirstOrDefault(panel => panel.Month == month);

        if (range || month == _month)
        {
            // BringMonthIntoView realizes the requested row synchronously.
            if (range) _rangeList?.BringMonthIntoView(month);
            Page()?.FocusTarget(date.Day, 0)?.Focus(NavigationMethod.Directional);
            return;
        }

        if (_monthStrip is not { } strip) return;
        var source = focus.GetFocusedElement();
        var direction = month > _month ? 1 : -1;
        // Removing the old page may clear focus. A new owner always wins.
        bool Current() => strip == _monthStrip && !_years && strip.IsAttachedToVisualTree() &&
            strip.IsEffectivelyEnabled && !strip.IsScrollInProgress && strip.FirstVisibleMonth == month &&
            (focus.GetFocusedElement() is not { } current || current == source);

        if (!await strip.AnimateToAsync(month) || !Current()) return;
        strip.UpdateLayout();
        if (!Current() || Page() is not { } page) return;
        if (page.FocusTarget(date.Day, direction) is { } day)
        {
            day.Focus(NavigationMethod.Directional);
            return;
        }

        // Compose can search beyond the visible list. Check filters without
        // constructing a control for every intervening disabled month.
        var enabled = await FindBeyondMonth(month, direction, Current);
        if (!Current()) return;
        if (enabled is null)
        {
            page.MovePastMonth(focus, direction > 0);
            return;
        }

        // Bring the entire month into view so the heading identifies the date
        // an Enter press will choose, even after skipping a completely empty page.
        date = enabled.Value;
        month = new DateOnly(date.Year, date.Month, 1);
        strip.JumpToMonth(month);
        strip.UpdateLayout();
        if (Current()) Page()?.FocusTarget(date.Day, 0)?.Focus(NavigationMethod.Directional);
    }

    private async Task<DateOnly?> FindBeyondMonth(DateOnly month, int direction, Func<bool> current)
    {
        var forward = direction > 0;
        var edge = forward ? month.AddDays(DateTime.DaysInMonth(month.Year, month.Month) - 1) : month;
        var limit = forward ? new DateOnly(LastYear, 12, 31) : new DateOnly(FirstYear, 1, 1);
        while (edge != limit)
        {
            var first = edge.AddDays(direction);
            edge = forward ? new DateOnly(first.Year, 12, 31) : new DateOnly(first.Year, 1, 1);
            if (!YearAllowed(first.Year)) continue;
            for (var number = first.DayNumber; number != edge.DayNumber + direction; number += direction)
            {
                var date = DateOnly.FromDayNumber(number);
                if (DayAllowed(date)) return date;
            }
            // Keep input responsive even when the predicate rejects the full DateOnly range.
            await Dispatcher.Yield(DispatcherPriority.Background);
            if (!current()) return null;
        }
        return null;
    }

    private void MoveMonth(int delta)
    {
        if ((delta < 0 && _month == new DateOnly(FirstYear, 1, 1)) ||
            (delta > 0 && _month == new DateOnly(LastYear, 12, 1))) return;
        if (_monthStrip is { } strip) _ = strip.AnimateToAsync(_month.AddMonths(delta));
    }

    private void SetMonth(DateOnly month)
    {
        owner.SetCurrentValue(DatePicker.DisplayedMonthProperty, month);
    }

    private static Button Button(object text, Action click)
    {
        var button = new Button { Content = text };
        BindToken(button, Layoutable.MinWidthProperty, Comp.DatePickerModal.MonthButtonMinWidth);
        BindToken(button, TemplatedControl.PaddingProperty, Comp.DatePickerModal.MonthButtonHorizontalPadding);
        BindToken(button, Layoutable.HeightProperty, Comp.DatePickerModal.MonthButtonHeight);
        button.Bind(StyledElement.ThemeProperty, new DynamicResourceExtension("MaterialTextButtonTheme"));
        button.Click += (_, _) => click();
        return button;
    }
}
