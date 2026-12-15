using Avalonia;
using System.Globalization;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;

namespace Material3Expressive.Parity;

public sealed record TimeInputPresentationConfig(bool Vibrant = false, bool Clock24 = false,
    bool Dark = false, bool Dynamic = false, bool Error = false, string Action = "selection",
    string? Culture = "en-US", bool DefaultFont = false, bool FixedInputs = false);

[ParitySuite("time-input-presentation")]
public sealed class TimeInputPresentationCases
{
    public static IEnumerable<CaseData<TimeInputPresentationConfig>> Configurations()
    {
        foreach (var vibrant in new[] { false, true })
        foreach (var clock24 in new[] { false, true })
        {
            foreach (var dark in new[] { false, true })
            {
                yield return new($"static.{(vibrant ? "vibrant" : "standard")}.{(clock24 ? "24h" : "12h")}.{(dark ? "dark" : "light")}",
                    "selected time editor and supporting text", new(vibrant, clock24, dark));
                yield return new($"error.{(vibrant ? "vibrant" : "standard")}.{(clock24 ? "24h" : "12h")}.{(dark ? "dark" : "light")}",
                    "invalid time editor and live supporting text", new(vibrant, clock24, dark, Error: true));
            }
            yield return new($"changes.{(vibrant ? "vibrant" : "standard")}.{(clock24 ? "24h" : "12h")}",
                "invalid drafts and selection focus", new(vibrant, clock24, Dynamic: true));
            yield return new($"editing.{(vibrant ? "vibrant" : "standard")}.{(clock24 ? "24h" : "12h")}",
                "numeric parsing, leading zeros and rejected replacement", new(vibrant, clock24, Dynamic: true, Action: "editing"));
            yield return new($"external.{(vibrant ? "vibrant" : "standard")}.{(clock24 ? "24h" : "12h")}",
                "external field changes preserve independent invalid drafts", new(vibrant, clock24, Dynamic: true, Action: "external"));
        }
        yield return new("static.standard.12h.light.fixed", "numeric row, separator and top-aligned period group",
            new(FixedInputs: true));
        foreach (var vibrant in new[] { false, true })
            yield return new($"error.{(vibrant ? "vibrant" : "standard")}.12h.light.fixed",
                "periods beside a two-line input error", new(vibrant, Error: true, FixedInputs: true));
        foreach (var vibrant in new[] { false, true })
            yield return new($"automation.{(vibrant ? "vibrant" : "standard")}.12h",
                "replace through the editor value provider and inspect the actual selection",
                new(vibrant, Action: "automation", FixedInputs: true));
        foreach (var culture in new[] { "zh-CN", "zh-TW", "de-DE", "pt-PT", "id-ID", "is-IS", "as-IN", "ar-EG", "fa-IR", "ur-PK", "he-IL" })
        foreach (var vibrant in new[] { false, true })
        foreach (var clock24 in new[] { false, true })
            yield return new($"localized.{culture.ToLowerInvariant()}.{(vibrant ? "vibrant" : "standard")}.{(clock24 ? "24h" : "12h")}",
                "localized error uses the same explicit locale and font inputs", new(vibrant, clock24, Error: true, Culture: culture));
        yield return new("diagnostic.platform-defaults", "original implicit platform locale and font inputs",
            new(Error: true, Culture: null, DefaultFont: true));
        foreach (var culture in new[] { "ar-EG", "fa-IR" })
            yield return new($"digits.{culture.ToLowerInvariant()}", "Localized generated numbers and editable drafts",
                new(Clock24: true, Dynamic: true, Action: "digits", Culture: culture));
    }

    [ParityScenario("presentation", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<TimeInputPresentationConfig>();
        var previousCulture = CultureInfo.CurrentCulture;
        var previousUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            if (c.Culture is not null) CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(c.Culture);
            await using var host = new AvaloniaHost(writer, 420, 280, useDispatcherClock: c.FixedInputs);
            CaseDefaults.SetThemeColors(host, c.Dark);
            if (c.FixedInputs) ClockCapture.SetInputColors(host, c.Dark);
            var picker = new TimeInput { SelectedTime = new(2, 30), Is24Hour = c.Clock24,
                Variant = c.Vibrant ? TimePickerVariant.Vibrant : TimePickerVariant.Standard,
                Margin = new Thickness(16), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            host.Mount(new Grid { Background = Brushes.White, Children = { picker } }); host.Frame(0);
            TextBox Editor() => picker.GetVisualDescendants().OfType<TextBox>().Single(f => f.IsEffectivelyVisible);
            void ReplaceText(string text)
            {
                // Core's SetText uses replaceAll: delete then append in one edit.
                // SelectAll would change the original selection seen by the transformation,
                // while assigning Text alone would leave the old insertion point.
                var field = Editor();
                field.Clear();
                field.SelectedText = text;
            }
            void Sample(string id)
            {
                var editor = Editor();
                var errors = picker.GetVisualDescendants().OfType<TextBlock>()
                    .Where(t => t.IsEffectivelyVisible && AutomationProperties.GetLiveSetting(t) == AutomationLiveSetting.Polite)
                    .Cast<TimeInputSupportingText>().ToArray();
                var points = new List<ProbePoint> { new("picker", "time-input", null,
                    AvaloniaMeasurements.Geometry(picker, host.Window).Concat([
                        Measurement.Text("selection", picker.Selection.ToString().ToLowerInvariant(), definition: "time-picker.selection"),
                        Measurement.Numeric("hour", picker.SelectedTime.Hour, "hour", definition: "time-picker.selected-hour"),
                        Measurement.Numeric("minute", picker.SelectedTime.Minute, "minute", definition: "time-picker.selected-minute"),
                        Measurement.Flag("valid", picker.IsInputValid, definition: "time-input.valid"),
                        Measurement.Numeric("liveErrors", errors.Length, "count", definition: "time-input.visible-polite-errors")]).ToArray()),
                    new("editor", "time-editor", "picker", [
                        Measurement.Flag("focused", editor.IsFocused, definition: "time-input.editor-focused"),
                        Measurement.Text("text", editor.Text ?? "", definition: "time-input.editor-text")]) };
                if (c.Action == "automation")
                    points.Add(new("range", "selection", "editor", [
                        Measurement.Numeric("start", editor.SelectionStart, "utf16"),
                        Measurement.Numeric("end", editor.SelectionEnd, "utf16")]));
                if (c.Action == "digits")
                {
                    var selector = picker.GetVisualDescendants().OfType<TimeSelectorButton>().Single(b => b.IsEffectivelyVisible);
                    var peer = Avalonia.Automation.Peers.ControlAutomationPeer.CreatePeerForElement(selector)!;
                    var editorPeer = Avalonia.Automation.Peers.ControlAutomationPeer.CreatePeerForElement(editor)!;
                    points.Add(new("editor-label", "accessibility", "editor", [Measurement.Text("name", editorPeer.GetName() ?? "")]));
                    points.Add(new("selector", "time-selector", "picker", [Measurement.Text("text", (string)selector.Content!),
                        Measurement.Text("action", peer.GetName() ?? ""), Measurement.Text("valueDescription", peer.GetItemStatus() ?? "")]));
                }
                points.AddRange(errors.Select((label, index) => new ProbePoint($"error-{index}", "supporting-error", "picker", [
                        Measurement.Text("content", label.Text ?? "", "text"),
                        Measurement.Numeric("fontSize", label.FontSize, "sp", category: "text"),
                        Measurement.Numeric("lineHeight", label.LineHeight, "sp", category: "text"),
                        Measurement.Numeric("lineCount", label.TextLayout.TextLines.Count, "count", category: "text"),
                        Measurement.Numeric("layoutHeight", label.Bounds.Height, "dip", category: "text",
                            definition: "time-input.supporting-text.layout-height", source: "TextBlock.Bounds.Height with MinLines, excluding Margin"),
                        Measurement.Numeric("paragraphHeight", label.ParagraphHeight, "dip", category: "text",
                            definition: "time-input.supporting-text.paragraph-height", source: "TimeInputSupportingText.ParagraphHeight before MinLines"),
                        Measurement.Text("requestedFont", label.FontFamily.Name, "text", definition: "avalonia.requested-font-family")])));
                // Fixed input cases include the real caret on the controlled dispatcher.
                // Retain the original state, focus, error count and layout probes on dynamic cases.
                writer.Submit(host.Snapshot(id, id, points.ToArray(), image: !c.Dynamic));
            }
            long time = 0;
            void Change(string id, Action action)
            {
                time += 16000; host.AdvanceTo(time); action(); writer.Record(time, "mutation", id);
                host.Draw(); host.Frame(time); Sample(id);
            }
            if (c.Action == "automation")
            {
                var provider = ControlAutomationPeer.CreatePeerForElement(Editor())!.GetProvider<IValueProvider>()!;
                Change("invalid-hour", () => provider.SetValue("99"));
                Change("reject-letter", () => provider.SetValue("x"));
                return;
            }
            if (c.Error) Change("invalid-hour", () => ReplaceText("99"));
            else Sample("initial");
            if (!c.Dynamic) return;
            if (c.Action == "digits")
            {
                Change("minute", () => picker.Selection = TimeSelection.Minute);
                Change("mixed-draft", () => ReplaceText("۴5"));
                Change("reject-letter", () => ReplaceText("x"));
                Change("invalid-draft", () => ReplaceText("٧٥"));
                Change("switch-locale", () => {
                    CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(c.Culture == "ar-EG" ? "fa-IR" : "ar-EG");
                    picker.SelectedTime = new(5, 45);
                });
                Change("show-hour", () => picker.Selection = TimeSelection.Hour);
                Change("show-minute-draft", () => picker.Selection = TimeSelection.Minute);
                Change("negative", () => ReplaceText("-1"));
                Change("negative-selector", () => picker.Selection = TimeSelection.Hour);
                Change("external-minute", () => picker.SelectedTime = new(5, 8));
                Change("updated-minute", () => picker.Selection = TimeSelection.Minute);
                return;
            }
            if (c.Action == "editing")
            {
                Change("select-minute", () => picker.Selection = TimeSelection.Minute);
                foreach (var text in new[] { "007", "0001", "-1", "75", "100", "hello", "١", "１２", "05" })
                    Change("replace-" + (text switch { "-1" => "negative", "١" => "arabic", "１２" => "fullwidth", _ => text }), () => ReplaceText(text));
                return;
            }
            Change("invalid-hour", () => ReplaceText("99"));
            Change("minute-selection", () => picker.Selection = TimeSelection.Minute);
            Change("invalid-minute", () => ReplaceText("75"));
            if (c.Action == "external")
            {
                Change("external-hour", () => picker.SelectedTime = new(5, 30));
                Change("hour-selection", () => picker.Selection = TimeSelection.Hour);
                Change("external-minute", () => picker.SelectedTime = new(5, 45));
                Change("minute-selection-again", () => picker.Selection = TimeSelection.Minute);
                return;
            }
            Change("hour-draft", () => picker.Selection = TimeSelection.Hour);
            Change("correct-hour", () => ReplaceText("01"));
            Change("correct-minute", () => ReplaceText("05"));
            for (var i = 0; i < 32; i++) { time += 16000; host.Frame(time); }
            Sample("settled");
        }
        finally { CultureInfo.CurrentCulture = previousCulture; CultureInfo.CurrentUICulture = previousUiCulture; }
    }
}
