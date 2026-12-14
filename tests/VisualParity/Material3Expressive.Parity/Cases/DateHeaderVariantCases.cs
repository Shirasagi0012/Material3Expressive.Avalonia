using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using DatePicker = Material3Expressive.Components.DatePicker;

namespace Material3Expressive.Parity;

public sealed record DateHeaderVariantConfig(bool Range, string Slots);

[ParitySuite("date-header-variant")]
public sealed class DateHeaderVariantCases
{
    public static IEnumerable<CaseData<DateHeaderVariantConfig>> Configurations()
    {
        foreach (var range in new[] { false, true })
        foreach (var slots in new[] { "full", "headline", "title", "toggle", "none" })
            yield return new($"{(range ? "range" : "single")}.{slots}", $"Date header with {slots} slots", new(range, slots));
    }

    [ParityScenario("header", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<DateHeaderVariantConfig>();
        await using var host = new AvaloniaHost(writer, 400, 600, useDispatcherClock: c.Slots == "toggle");
        CaseDefaults.SetThemeColors(host, false);
        Control picker = c.Range ? new DateRangePicker() : new DatePicker();
        picker.SetValue(DatePicker.CultureProperty, CultureInfo.GetCultureInfo("en-US"));
        picker.SetValue(DatePicker.DisplayedMonthProperty, new DateOnly(2024, 2, 1));
        picker.SetValue(DatePicker.ShowTitleProperty, c.Slots is "full" or "title");
        picker.SetValue(DatePicker.ShowHeadlineProperty, c.Slots is "full" or "headline");
        picker.SetValue(DatePicker.ShowModeToggleProperty, c.Slots is "full" or "toggle");
        picker.Width = 360; if (c.Range) picker.Height = 560;
        picker.HorizontalAlignment = HorizontalAlignment.Left; picker.VerticalAlignment = VerticalAlignment.Top; picker.Margin = new(16);
        host.Mount(new Grid { Background = Brushes.White, Children = { picker } }); host.Frame(0);
        for (long t = 16000; t <= 512000; t += 16000) host.Frame(t);
        var header = picker.GetVisualDescendants().OfType<Grid>().Single(g => g.Name == "PART_Header");
        void Sample(string id) => writer.Submit(host.Snapshot(id, id, [new ProbePoint("header", "date-header", null, [
            Measurement.Numeric("height", header.Bounds.Height, "dip", definition: "date-header.extent"),
            Measurement.Flag("input", picker.GetValue(DatePicker.DisplayModeProperty) == DatePickerDisplayMode.Input, definition: "date-header.input")])]));
        Sample("calendar");
        if (c.Slots != "toggle") return;
        var button = header.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_ModeToggle");
        var center = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), host.Window)!.Value;
        host.AdvanceTo(528000); host.Input("down", center); host.Frame(528000);
        host.AdvanceTo(544000); host.Input("up", center); host.Frame(544000);
        for (long t = 560000; t <= 1200000; t += 16000) host.Frame(t);
        Sample("input");
    }
}
