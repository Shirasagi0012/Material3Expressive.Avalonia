using System.Globalization;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Input.TextInput;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation.TestSupport;
using Material3Expressive.Components;
using DatePicker = Material3Expressive.Components.DatePicker;

namespace Material3Expressive.Parity;

public sealed record DateInputFocusConfig(bool Range, bool Automatic = true, bool Reattach = false, string Culture = "en-US");

[ParitySuite("date-input-focus")]
public sealed class DateInputFocusCases
{
    public static IEnumerable<CaseData<DateInputFocusConfig>> Configurations()
    {
        yield return new("single", "Delayed date input focus", new(false));
        yield return new("range", "Only the range start requests focus", new(true));
        yield return new("manual", "Explicit focus without an automatic request", new(true, false));
        yield return new("reattach", "Cancel the detached request and restart on mount", new(false, Reattach: true));
        yield return new("arabic.single", "Commit localized digits from the date editor", new(false, Culture: "ar-EG"));
        yield return new("arabic.range", "Commit localized digits at both range endpoints", new(true, Culture: "ar-EG"));
    }

    [ParityScenario("focus", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<DateInputFocusConfig>();
        await using var host = new AvaloniaHost(writer, 400, 360, new ManualTimeProvider(Dispatcher.UIThread.VerifyAccess));
        CaseDefaults.SetThemeColors(host, false);
        Control picker = c.Range ? new DateRangePicker() : new DatePicker();
        picker.SetValue(DatePicker.AutoFocusInputProperty, c.Automatic);
        picker.SetValue(DatePicker.DisplayModeProperty, DatePickerDisplayMode.Input);
        picker.SetValue(DatePicker.DisplayedMonthProperty, new DateOnly(2024, 2, 1));
        picker.SetValue(DatePicker.CultureProperty, CultureInfo.GetCultureInfo(c.Culture));
        picker.Width = 360; picker.VerticalAlignment = VerticalAlignment.Top;
        var root = new Grid { Background = Brushes.White, Children = { picker } };
        var bubbled = 0;
        root.KeyDown += (_, e) => { if (e.Key == Key.Enter) bubbled++; };
        host.Mount(root); host.Frame(0);
        foreach (var t in new long[] { 1000, 100000, 180000, 299000, 301000, 340000, 360000, 479000, 481000, 600000 })
        {
            host.AdvanceTo(t);
            if (c.Reattach && t == 100000) { root.Children.Remove(picker); writer.Record(t, "mutation", "detach"); }
            if (c.Reattach && t == 180000) { root.Children.Add(picker); writer.Record(t, "mutation", "reattach"); }
            if (!c.Automatic && t == 360000)
            {
                _ = picker is DatePicker single ? single.TryFocusInput() : ((DateRangePicker)picker).TryFocusInput();
                writer.Record(t, "input", "focus first input");
            }
            host.Frame(t);
            var fields = picker.IsAttachedToVisualTree() ? picker.GetVisualDescendants().OfType<TextBox>().ToArray() : [];
            writer.Submit(host.Snapshot($"frame-{t}", "input", [new ProbePoint("fields", "date-input", null, [
                Measurement.Numeric("count", fields.Length, "count", definition: "date-input.fields"),
                Measurement.Numeric("focus", Array.FindIndex(fields, x => x.IsFocused), "index", definition: "date-input.focused-field")])],
                image: t is 299000 or 340000 or 600000));
        }
        var editors = picker.GetVisualDescendants().OfType<TextBox>().ToArray();
        for (var i = 0; i < editors.Length; i++)
        {
            var t = 616000L + i * 16000L;
            host.AdvanceTo(t);
            editors[i].Focus();
            host.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            host.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            host.Frame(t);
            writer.Submit(host.Snapshot($"submit-{i}", "input", [new("fields", "date-input", null, [
                Measurement.Text("action", TextInputOptions.GetReturnKeyType(editors[i]).ToString()),
                Measurement.Numeric("bubbled", bubbled, "count"),
                Measurement.Numeric("focus", Array.FindIndex(editors, editor => editor.IsFocused), "index")])], image: false));
        }
        if (c.Culture == "ar-EG")
        {
            for (var i = 0; i < editors.Length; i++)
            {
                var t = 660000L + 16000L * i;
                host.AdvanceTo(t);
                var peer = (Avalonia.Automation.Provider.IValueProvider)Avalonia.Automation.Peers.ControlAutomationPeer.CreatePeerForElement(editors[i])!;
                peer.SetValue(i == 0 ? "١٠٠٢٢٠٢٤" : "٢٠٠٢٢٠٢٤");
                host.Frame(t);
                var date = picker is DatePicker single ? single.SelectedDate : i == 0
                    ? ((DateRangePicker)picker).SelectedRange.Start : ((DateRangePicker)picker).SelectedRange.End;
                writer.Submit(host.Snapshot($"digits-{i}", "input", [new("fields", "date-input", null, [
                    Measurement.Text("selection", date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? ""),
                    Measurement.Text("editable-digits", string.Concat(editors[i].Text!.Where(char.IsDigit)))])], image: false));
            }
        }
    }
}
