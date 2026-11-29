using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using TimePicker = Material3Expressive.Components.TimePicker;

namespace Material3Expressive.Parity;

public sealed record TimePickerStateConfig(bool Clock24, bool Vibrant);

[ParitySuite("time-picker-state")]
public sealed class TimePickerStateCases
{
    public static IEnumerable<CaseData<TimePickerStateConfig>> Configurations()
    {
        foreach (var clock24 in new[] { false, true })
        foreach (var vibrant in new[] { false, true })
            yield return new($"{(clock24 ? "24h" : "12h")}.{(vibrant ? "vibrant" : "standard")}",
                "Share invalid numeric drafts and selection across new editors and dials", new(clock24, vibrant));
    }

    [ParityScenario("switch", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<TimePickerStateConfig>();
        var state = new TimePickerState(14, 30, c.Clock24);
        var variant = c.Vibrant ? TimePickerVariant.Vibrant : TimePickerVariant.Standard;
        await using var host = new AvaloniaHost(writer, 480, 580);
        CaseDefaults.SetThemeColors(host, false);
        var root = new Grid { Background = Brushes.White };
        Control control = null!;
        void Switch(bool dial, bool scroll = false)
        {
            root.Children.Clear();
            control = scroll ? new TimeScroll { State = state }
                : dial ? new TimePicker { State = state, Variant = variant, Layout = TimePickerLayout.Vertical }
                : new TimeInput { State = state, Variant = variant };
            control.Margin = new Thickness(16);
            control.HorizontalAlignment = HorizontalAlignment.Left;
            control.VerticalAlignment = VerticalAlignment.Top;
            root.Children.Add(control);
        }
        TextBox Editor() => control.GetVisualDescendants().OfType<TextBox>().Single(x => x.IsEffectivelyVisible);
        Switch(false);
        host.Mount(root); host.Frame(0);
        long time = 0;
        void Sample(string id)
        {
            var data = new List<Measurement> {
                Measurement.Numeric("hour", state.Hour, "hour"), Measurement.Numeric("minute", state.Minute, "minute"),
                Measurement.Numeric("hourInput", state.HourInput, "hour"), Measurement.Numeric("minuteInput", state.MinuteInput, "minute"),
                Measurement.Flag("valid", state.IsInputValid), Measurement.Text("selection", state.Selection.ToString().ToLowerInvariant())
            };
            if (control is TimeInput) data.Add(Measurement.Text("editor", Editor().Text ?? ""));
            writer.Submit(host.Snapshot(id, id, [new("picker", "time-entry", null,
                AvaloniaMeasurements.Geometry(control, host.Window).Concat(data).ToArray())], image: control is TimePicker));
        }
        void Change(string id, Action change)
        {
            time += 16000; host.AdvanceTo(time); change(); writer.Record(time, "mutation", id);
            host.Draw(); host.Frame(time); Sample(id);
        }
        Sample("initial");
        Change("invalid-hour", () => Editor().Text = "99");
        Change("select-minute", () => state.Selection = TimeSelection.Minute);
        Change("invalid-minute", () => Editor().Text = "78");
        Change("dial", () => Switch(true));
        Change("correct-minute", () => state.Minute = 45);
        Change("select-hour", () => state.Selection = TimeSelection.Hour);
        Change("new-editor", () => Switch(false));
        Change("correct-hour", () => Editor().Text = "01");
        Change("invalid-minute-again", () => Editor().Text = "79");
        Change("scroll", () => Switch(false, scroll: true));
        Change("after-scroll", () => Switch(false));
    }
}
