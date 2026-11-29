namespace Material3Expressive.Parity;

[ParitySuite("combo-box-item-icon")]
public sealed class ComboBoxItemIconCases
{
    public static IEnumerable<CaseData<MenuConfig>> Rows()
    {
        foreach (var rtl in new[] { false, true })
        foreach (var selected in new[] { false, true })
        foreach (var slots in new[] { "neither", "regular", "selected", "both" })
            yield return new($"{slots}.{(selected ? "selected" : "normal")}.{(rtl ? "rtl" : "ltr")}",
                "Option leading slot content and position", new(rtl ? "vibrant" : "standard", Rtl: rtl,
                    Selected: selected, Dark: rtl, Icon: slots is "regular" or "both",
                    SelectedIcon: slots is "selected" or "both", ComboItem: true));
    }

    public static IEnumerable<CaseData<MenuConfig>> Changes()
    {
        foreach (var rtl in new[] { false, true })
        foreach (var action in new[] { "icon-enter", "icon-exit", "reverse" })
            yield return new($"{action}.{(rtl ? "rtl" : "ltr")}", "Replace leading content during selection",
                new(Rtl: rtl, Selected: action == "icon-exit", Icon: false, SelectedIcon: true, ComboItem: true, Action: action));
    }

    [ParityScenario("row", Data = nameof(Rows))]
    public Task Row(CaptureWriter writer) => MenuCases.Capture(writer, false);

    [ParityScenario("change", Data = nameof(Changes))]
    public Task Change(CaptureWriter writer) => MenuCases.Capture(writer, true);
}
