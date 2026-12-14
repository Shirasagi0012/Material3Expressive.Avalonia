using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using DatePicker = Material3Expressive.Components.DatePicker;

namespace Material3Expressive.Parity;

public sealed record DateCellColorConfig(string Kind);

[ParitySuite("date-cell-color")]
public sealed class DateCellColorCases
{
    public static IEnumerable<CaseData<DateCellColorConfig>> Configurations()
    {
        foreach (var kind in new[] { "day", "range", "year" })
            yield return new(kind, $"Select and retarget {kind} colors", new(kind));
    }

    [ParityScenario("colors", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var kind = writer.Metadata.ReadConfig<DateCellColorConfig>().Kind;
        await using var host = new AvaloniaHost(writer, 400, 600);
        CaseDefaults.SetThemeColors(host, false);
        var first = new DateOnly(2024, 2, 10);
        var single = new DatePicker { DisplayedMonth = first, MinYear = 2020, MaxYear = 2029, Culture = CultureInfo.GetCultureInfo("en-US") };
        var range = new DateRangePicker { DisplayedMonth = first, MinYear = 2024, MaxYear = 2024, Culture = single.Culture,
            IsDateSelectable = date => date != first };
        Control picker = kind == "range" ? range : single;
        picker.Width = 360; picker.Margin = new Thickness(16);
        picker.HorizontalAlignment = HorizontalAlignment.Left; picker.VerticalAlignment = VerticalAlignment.Top;
        if (kind == "range") picker.Height = 560;
        host.Mount(new Grid { Children = { picker } }); host.Frame(0);
        for (long t = 16000; t <= 1200000; t += 16000)
        {
            host.AdvanceTo(t);
            if (kind == "year" && t == 480000)
            {
                var toggle = picker.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b) == "Activate to change the year");
                ((IInvokeProvider)ControlAutomationPeer.CreatePeerForElement(toggle)!).Invoke();
                writer.Record(t, "input", "open year selection");
            }
            host.Frame(t);
        }
        void Sample(string id)
        {
            var keys = kind == "year" ? new object[] { 2024, 2025 } : [first, first.AddDays(1), first.AddDays(2)];
            var points = keys.Select((key, i) => {
                var cell = picker.GetVisualDescendants().OfType<DateCellButton>().Single(b => Equals(b.Tag, key));
                return new ProbePoint($"cell-{i}", "date-cell", null, [
                    Rgba("label", ((ISolidColorBrush)cell.Foreground!).Color), Rgba("container", ((ISolidColorBrush)cell.Background!).Color)]);
            }).ToArray();
            writer.Submit(host.Snapshot(id, id, points));
        }
        Sample("initial");
        for (long t = 1216000; t <= 1936000; t += 16000)
        {
            host.AdvanceTo(t);
            if (t is 1216000 or 1296000)
            {
                var reverse = t == 1296000;
                if (kind == "year") single.DisplayedMonth = first.AddYears(reverse ? 0 : 1);
                else if (kind == "range") range.SelectedRange = reverse ? new(first, null) : new(first, first.AddDays(2));
                else single.SelectedDate = reverse ? first.AddDays(2) : first;
                writer.Record(t, "input", reverse ? "retarget" : "select");
            }
            host.Frame(t);
            if (t is 1216000 or 1232000 or 1264000 or 1296000 or 1328000 or 1408000 or 1936000) Sample($"frame-{t}");
        }
        static Measurement Rgba(string name, Color color) =>
            Measurement.Vector(name, "color", [color.R, color.G, color.B, color.A], "rgba8", "none", "properties", definition: $"date-cell.{name}");
    }
}
