// Portions translated from AndroidX TimePicker.kt (919e948eaa35).
// Copyright 2023 The Android Open Source Project. Licensed under Apache-2.0 (LICENSE.txt).

using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using Avalonia.VisualTree;
using ComposeAnimation;
using Material3Expressive.Foundation.Tokens;
using static Material3Expressive.Foundation.Tokens.LocalTokenBinding;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Components;

internal sealed partial class TimeEntryController
{
    private readonly IDisposable?[] _scrollToTime = new IDisposable?[2];
    private readonly (IDisposable? Commit, CancellationTokenSource? Request)[] _timeToScroll =
        new (IDisposable?, CancellationTokenSource?)[2];

    private int ScrollOption(int index) => index == 0 ? Is24Hour ? Value.Hour : HourForDisplay - 1 : Value.Minute;

    // The wheel's format is fixed at construction. Read the period again when committing the frame.
    private int HourFromOption(int option, bool clock24) => clock24 ? option : (option + 1) % 12 + (IsPm ? 12 : 0);

    private void BuildScrollColumn(StackPanel column, int index, MaterialTokenKey<double> width, MaterialTokenKey<double> fieldHeight, bool sideControls)
    {
        var clock24 = Is24Hour;
        var offset = index == 0 && !clock24 ? 1 : 0;
        var state = new ScrollFieldState(index == 0 ? clock24 ? 24 : 12 : 60, ScrollOption(index));
        var field = new ScrollField {
            Name = index == 0 ? "PART_HourScroll" : "PART_MinuteScroll",
            State = state, FlowDirection = FlowDirection.LeftToRight,
            OptionDescription = option => DateTimeStrings.DescribeTimeNumber(option + offset, index == 0, clock24)
        };
        // Twelve-hour options are 0..11, while their visible labels are 1..12.
        if (offset != 0)
            field.ItemTemplate = new FuncDataTemplate<ScrollFieldItem>((item, _) => field.CreateNumber(item!, item!.Index + offset));
        BindDimension(field, ScrollField.ItemHeightProperty, sideControls ? Comp.TimeScroll.ItemWithToggleHeight : Comp.TimeScroll.ItemHeight);
        BindDimension(field, Control.WidthProperty, width);
        BindDimension(field, Control.HeightProperty, fieldHeight);
        field.Classes.Add("time-scroll");
        AutomationProperties.SetName(field,
            DateTimeStrings.Get(index == 0 ? "TimePickerHourSelection" : "TimePickerMinuteSelection"));
        state.PropertyChanged += (_, change) => {
            if (change.Property != ScrollFieldState.SelectedOptionProperty
                || _fields[index] != field || !owner.IsAttachedToVisualTree()) return;
            var selected = index == 0 ? HourFromOption(state.SelectedOption, clock24) : state.SelectedOption;
            // Coalesce a whole frame, including a return to the original page.
            // Otherwise its obsolete write can overwrite a later external edit.
            _scrollToTime[index]?.Dispose();
            _scrollToTime[index] = null;
            if (selected == (index == 0 ? Value.Hour : Value.Minute)) return;
            // LaunchedEffect(selectedOption): publish at the composition boundary,
            // not while Pager is updating its page and offset together.
            _scrollToTime[index] = AnimationScope.Get(owner).ScheduleFrameCommit(() => {
                _scrollToTime[index] = null;
                if (index == 0) SetHour(HourFromOption(state.SelectedOption, clock24));
                else SetMinute(state.SelectedOption);
            });
        };
        _fields[index] = field;
        column.Children.Add(field);
    }

    private void CancelScrollEffects()
    {
        for (var i = 0; i < 2; i++)
        {
            _scrollToTime[i]?.Dispose(); _scrollToTime[i] = null;
            CancelTimeToScroll(i);
        }
    }

    private void CancelTimeToScroll(int index)
    {
        // ScrollToOptionAsync may still be waiting for first placement after
        // the commit. Even a detach and reattach in the same scope ends it.
        var (commit, request) = _timeToScroll[index];
        _timeToScroll[index] = default;
        commit?.Dispose();
        request?.Cancel();
        request?.Dispose();
    }

    private void QueueTimeToScroll(int index, bool initial = false)
    {
        if (_fields[index] is not ScrollField { State: { } state } field || !owner.IsAttachedToVisualTree()) return;
        CancelTimeToScroll(index);
        var scope = AnimationScope.Get(owner);
        var request = CancellationTokenSource.CreateLinkedTokenSource(scope.Lifetime);
        var token = request.Token;
        var commit = scope.ScheduleFrameCommit(Commit);
        _timeToScroll[index] = (commit, request);
        if (initial || _scrollToTime[index] is not null || state.IsScrollInProgress || state.SelectedOption == ScrollOption(index)) return;

        // PagerState.scrollToPage forces remeasurement. If the current page's
        // selection fraction changed in this frame, the column can consume its
        // new target in the same batch. The unchanged first sample still waits.
        var selected = field.GetVisualDescendants().OfType<ScrollFieldNumber>().FirstOrDefault(number => number.IsSelected);
        if (selected?.ActiveSelectionFraction is not { } fraction) return;
        _ = scope.Launch(async _ => {
            if (!await scope.WaitForNextFrameAsync(token) || _timeToScroll[index].Commit != commit ||
                _scrollToTime[index] is not null || state.IsScrollInProgress) return;
            if (!selected.IsAttachedToVisualTree() || !selected.IsSelected || selected.ActiveSelectionFraction == fraction) return;
            commit.Dispose();
            Commit();
        });

        void Commit()
        {
            _timeToScroll[index].Commit = null;
            var option = ScrollOption(index);
            if (initial && _state is { } shared)
            {
                // On re-entry rememberScrollFieldState starts at the current time.
                // Publish that option, even when the retained field still has its old page.
                if (index == 0) shared.Hour = HourFromOption(option, Is24Hour);
                else shared.Minute = option;
            }
            // Keep TimeScrollImpl's asymmetry. Hour always requests a default-priority
            // scroll (rejected during a user drag); minute explicitly excludes scrolling.
            if (index == 0 || state.SelectedOption != option && !state.IsScrollInProgress)
                _ = state.ScrollToOptionAsync(option, token);
        }
    }
}
