// Portions translated from AndroidX TimePicker.kt (f3ed195f0c9e).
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
    private readonly IDisposable?[] _timeToScroll = new IDisposable?[2];

    private int ScrollOption(int index) => index == 0 ? Is24Hour ? Value.Hour : HourForDisplay - 1 : Value.Minute;

    // The wheel's format is fixed at construction. Read the period again when committing the frame.
    private int HourFromOption(int option, bool clock24) => clock24 ? option : (option + 1) % 12 + (IsPm ? 12 : 0);

    private void BuildScrollColumn(StackPanel column, int index, MaterialTokenKey<double> width, MaterialTokenKey<double> fieldHeight)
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
            DateTimeStrings.Get(index == 0 ? "TimePickerHourSelection" : "TimePickerMinuteSelection"));
        state.PropertyChanged += (_, change) => {
            if (change.Property != ScrollFieldState.SelectedOptionProperty
                || _fields[index] != field || !owner.IsAttachedToVisualTree()) return;
            var selected = index == 0 ? HourFromOption(state.SelectedOption, clock24) : state.SelectedOption;
            // A programmatic scroll to the current time has no write to perform.
            // Do not retain an obsolete echo until the following frame.
            if (selected == (index == 0 ? Value.Hour : Value.Minute)) return;
            _scrollToTime[index]?.Dispose();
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
            _timeToScroll[i]?.Dispose(); _timeToScroll[i] = null;
        }
    }

    private void QueueTimeToScroll(int index, bool initial = false)
    {
        if (_fields[index] is not ScrollField { State: { } state } field || !owner.IsAttachedToVisualTree()) return;
        _timeToScroll[index]?.Dispose();
        var root = AnimationScope.Get(owner);
        // A running number has already invalidated this frame's composition.
        // The new pager selection can join its pending SideEffect. An idle
        // number observes LaunchedEffect's write on the following frame.
        if (!initial && field.GetVisualDescendants().OfType<ScrollFieldNumber>().Any(n => n.IsAnimatingSelection))
        {
            var pending = root.CreateChild("TimeScroll retarget");
            _timeToScroll[index] = pending;
            _ = pending.Launch(async token =>
            {
                try
                {
                    if (await pending.WaitForNextFrameAsync(token)) Apply();
                }
                finally { pending.Dispose(); }
            }, "TimeScroll selection");
        }
        else _timeToScroll[index] = root.ScheduleFrameCommit(Apply);

        void Apply()
        {
            _timeToScroll[index] = null;
            if (initial && _state is { } shared)
            {
                // The selectedOption effect also runs on first composition.
                if (index == 0) shared.Hour = HourFromOption(state.SelectedOption, Is24Hour);
                else shared.Minute = state.SelectedOption;
            }
            var option = ScrollOption(index);
            // Keep TimeScrollImpl's asymmetry. Hour always requests a default-priority
            // scroll (rejected during a user drag); minute explicitly excludes scrolling.
            if (index == 0 || state.SelectedOption != option && !state.IsScrollInProgress)
                _ = state.ScrollToOptionAsync(option);
        }
    }
}
