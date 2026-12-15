using System.Globalization;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Material3Expressive.Components;
using DatePicker = Material3Expressive.Components.DatePicker;

namespace Material3Expressive.Parity;

public sealed record DateStateConfig(bool Range, bool Partial, string Culture = "en-US");

[ParitySuite("date-picker-state")]
public sealed class DatePickerStateCases
{
    public static IEnumerable<CaseData<DateStateConfig>> States()
    {
        yield return new("single", "Single date and displayed month across recreation", new(false, false));
        yield return new("range", "Complete range across recreation", new(true, false));
        yield return new("range-partial", "Unfinished range across recreation", new(true, true));
    }

    [ParityScenario("restore", Data = nameof(States))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<DateStateConfig>();
        var culture = CultureInfo.GetCultureInfo(c.Culture);
        var start = new DateOnly(2024, 2, 29);
        var initial = new DateOnly(2024, 5, 7);
        DatePickerStateBase state = c.Range
            ? new DateRangePickerState(new(start, c.Partial ? null : start.AddDays(2)), initial, 2023, 2025, culture: culture)
            : new DatePickerState(start, initial, 2023, 2025, culture: culture);
        await using var host = new AvaloniaHost(writer, 400, 640, useDispatcherClock: true);
        CaseDefaults.SetThemeColors(host, false);
        TemplatedControl picker = null!;
        void Mount()
        {
            picker = state is DateRangePickerState range ? new DateRangePicker { State = range }
                : new DatePicker { State = (DatePickerState)state };
            host.Mount(picker);
        }
        Mount();
        host.Frame(0);
        void Sample(string id)
        {
            var selection = picker is DateRangePicker range ? range.SelectedRange : new DateRange(((DatePicker)picker).SelectedDate, null);
            var mode = picker.GetValue(DatePicker.DisplayModeProperty);
            writer.Submit(host.Snapshot(id, id, [new("picker", "date-picker", null, [
                Measurement.Numeric("month", picker.GetValue(DatePicker.DisplayedMonthProperty)!.Value.DayNumber, "day"),
                Measurement.Numeric("start", selection.Start?.DayNumber ?? -1, "day"),
                Measurement.Numeric("end", selection.End?.DayNumber ?? -1, "day"),
                Measurement.Numeric("firstYear", picker.GetValue(DatePicker.MinYearProperty), "year"),
                Measurement.Numeric("lastYear", picker.GetValue(DatePicker.MaxYearProperty), "year"),
                Measurement.Flag("calendar", mode == DatePickerDisplayMode.Picker)
            ])], image: id == "initial" || id == "restored-calendar"));
        }
        long time = 0;
        void Change(string id, Action action)
        {
            if (id == "browse-other-month")
                for (var i = 0; i < 36; i++) host.Frame(time += 16000);
            time += 16000;
            host.AdvanceTo(time);
            action();
            writer.Record(time, "mutation", id);
            host.Frame(time);
            Sample(id);
        }
        Sample("initial");
        Change("input", () => state.DisplayMode = DatePickerDisplayMode.Input);
        Change("browse-other-month", () => state.DisplayedMonth = new DateOnly(2025, 6, 18));
        Change("reject-outside-year", () => state.DisplayedMonth = new DateOnly(2026, 1, 1));
        Change("restore-input", () =>
        {
            state = state is DateRangePickerState range ? DateRangePickerState.Restore(range.Save(), culture)
                : DatePickerState.Restore(((DatePickerState)state).Save(), culture);
            Mount();
        });
        Change("calendar", () => state.DisplayMode = DatePickerDisplayMode.Picker);
        Change("restored-calendar", () =>
        {
            state = state is DateRangePickerState range ? DateRangePickerState.Restore(range.Save(), culture)
                : DatePickerState.Restore(((DatePickerState)state).Save(), culture);
            Mount();
        });
    }
}
