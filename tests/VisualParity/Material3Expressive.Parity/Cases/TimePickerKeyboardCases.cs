using Avalonia;
using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using TimePicker = Material3Expressive.Components.TimePicker;

namespace Material3Expressive.Parity;

public sealed record TimePickerKeyboardConfig(bool Clock24 = false, bool Rtl = false, string? Culture = null, bool FixedInputs = false);

[ParitySuite("time-picker-keyboard")]
public sealed class TimePickerKeyboardCases
{
    public static IEnumerable<CaseData<TimePickerKeyboardConfig>> Configurations()
    {
        foreach (var clock24 in new[] { false, true })
        foreach (var rtl in new[] { false, true })
            yield return new($"{(clock24 ? "24h" : "12h")}.{(rtl ? "rtl" : "ltr")}", "clock keyboard navigation", new(clock24, rtl));
        yield return new("24h.ltr.fixed", "Keyboard navigation with matching colors and Roboto", new(true, FixedInputs: true));
        yield return new("12h.rtl.fixed", "RTL keyboard navigation with matching colors and Roboto", new(false, true, FixedInputs: true));
        yield return new("localized.24h.ar-eg", "Arabic 24-hour tick labels and accessible values", new(true, true, "ar-EG"));
        yield return new("localized.12h.fa-ir", "Persian 12-hour tick labels and accessible values", new(false, true, "fa-IR"));
    }

    [ParityScenario("keyboard", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<TimePickerKeyboardConfig>();
        var previousCulture = CultureInfo.CurrentCulture;
        var previousUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            if (c.Culture is not null) CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(c.Culture);
            await CaptureKeyboard(writer, c);
        }
        finally { CultureInfo.CurrentCulture = previousCulture; CultureInfo.CurrentUICulture = previousUiCulture; }
    }

    private static async Task CaptureKeyboard(CaptureWriter writer, TimePickerKeyboardConfig c)
    {
        await using var host = new AvaloniaHost(writer, 360, 480);
        CaseDefaults.SetThemeColors(host, false);
        if (c.FixedInputs)
        {
            ClockCapture.SetColors(host);
            CaseDefaults.SetStandardMotion(host);
        }
        var picker = new TimePicker { Is24Hour = c.Clock24, SelectedTime = new(11, 55),
            Layout = TimePickerLayout.Vertical, Margin = new Thickness(16),
            FlowDirection = c.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        var after = new Button { Content = "After" };
        // The trailing focus target uses Button(onClick), with a single shape.
        if (c.FixedInputs) after.Padding = ButtonDefaults.ContentPadding;
        host.Mount(new StackPanel { Background = Brushes.White, Children = { picker, after } }); host.Frame(0);
        var hour = picker.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_HourSelector");
        var dial = picker.GetVisualDescendants().OfType<ClockFace>().Single();
        void Sample(string id)
        {
            var index = Array.FindIndex(dial.Labels.ToArray(), b => b.IsFocused);
            var points = new List<ProbePoint> { new("picker", "time-picker", null, [
                Measurement.Numeric("hour", picker.SelectedTime.Hour, "hour", definition: "time-picker.selected-hour"),
                Measurement.Numeric("minute", picker.SelectedTime.Minute, "minute", definition: "time-picker.selected-minute"),
                Measurement.Numeric("focusedTick", index + 1, "index", definition: "time-picker.focused-tick.one-based-or-zero"),
                Measurement.Flag("nextControlFocused", after.IsFocused),
                Measurement.Text("selection", picker.Selection.ToString().ToLowerInvariant(), definition: "time-picker.selection")]) };
            if (c.FixedInputs)
                points.Add(new("dial", "clock", "picker", [
                    Measurement.Numeric("angle", dial.CurrentAngle, "radian", category: "motion", definition: "time-picker.selector.current-angle"),
                    Measurement.Numeric("labelCount", dial.GetVisualDescendants().OfType<Button>().Count(), "count", definition: "time-picker.composed-label-count"),
                    ClockCapture.VisibleDigits(picker)]));
            if (c.Culture is not null && id is "initial" or "settled")
                points.Add(new("ticks", "clock-labels", "picker", [Measurement.Text("descriptions",
                    string.Join("|", dial.Labels.Select(AutomationProperties.GetName)))]));
            writer.Submit(host.Snapshot(id, id, points.ToArray()));
        }
        long time = 0;
        void Key(string id, Key key, bool shift = false)
        {
            time += 16000; host.AdvanceTo(time);
            var mods = shift ? Avalonia.Input.RawInputModifiers.Shift : 0;
            host.Window.KeyPress(key, mods, PhysicalKey.None, null); host.Window.KeyRelease(key, mods, PhysicalKey.None, null);
            host.Draw();
            if (c.FixedInputs && id is "activate-hour" or "commit-hour" or "activate-minute" or "commit-settled")
                Sample($"{id}-input");
            host.Frame(time); Sample(id);
        }
        Sample("initial"); hour.Focus(NavigationMethod.Tab); host.Draw();
        Key("activate-hour", Avalonia.Input.Key.Enter);
        Key("next-ring", Avalonia.Input.Key.Right);
        Key("previous-ring", Avalonia.Input.Key.Up);
        Key("next-again", Avalonia.Input.Key.Down);
        Key("commit-hour", Avalonia.Input.Key.Space);
        Key("leave-hour", Avalonia.Input.Key.Tab);
        Key("activate-minute", Avalonia.Input.Key.Enter);
        Key("minute-wrap", Avalonia.Input.Key.Right);
        Key("commit-minute", Avalonia.Input.Key.Enter);
        Key("back-to-minute", Avalonia.Input.Key.Tab, true);
        Key("reactivate-minute", Avalonia.Input.Key.Enter);
        Key("leave-minute", Avalonia.Input.Key.Tab);
        Settle("settled");
        picker.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_MinuteSelector").Focus(NavigationMethod.Tab);
        host.Draw();
        Key("activate-settled", Avalonia.Input.Key.Enter);
        Key("wrap-settled", Avalonia.Input.Key.Right);
        Key("commit-settled", Avalonia.Input.Key.Enter);
        Key("return-to-minute", Avalonia.Input.Key.Tab, true);
        Settle("minute-selector-settled");
        Key("reenter-after-settle", Avalonia.Input.Key.Enter);
        Settle("minute-tick-settled");
        Key("leave-after-settle", Avalonia.Input.Key.Tab);
        Settle("after-clock-settled");

        void Settle(string id)
        {
            for (var frame = 0; frame < 32; frame++) { time += 16000; host.Frame(time); }
            Sample(id);
        }
    }
}
