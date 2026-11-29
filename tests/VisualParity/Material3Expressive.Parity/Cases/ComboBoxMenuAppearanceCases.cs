namespace Material3Expressive.Parity;

[ParitySuite("combo-box-menu-appearance")]
public sealed class ComboBoxMenuAppearanceCases
{
    public static IEnumerable<CaseData<MenuConfig>> Rows()
    {
        foreach (var selected in new[] { false, true })
        foreach (var enabled in new[] { false, true })
        foreach (var rtl in new[] { false, true })
            yield return new($"vibrant.{(selected ? "selected" : "normal")}.{(enabled ? "enabled" : "disabled")}.{(rtl ? "rtl" : "ltr")}",
                "Expressive precision pointer row and selected check", new("vibrant", Selected: selected, Enabled: enabled,
                    Rtl: rtl, Dark: rtl, Precision: true, Icon: false, NativeCheck: true, ComboItem: true));
    }

    public static IEnumerable<CaseData<MenuConfig>> Changes()
    {
        foreach (var action in new[] { "precision", "reverse" })
            yield return new($"change.{action}", action, new("vibrant", Selected: action == "precision", Precision: action == "reverse",
                Icon: false, NativeCheck: true, ComboItem: true, Action: action));
    }

    public static IEnumerable<CaseData<ComboBoxConfig>> Popups()
    {
        foreach (var dark in new[] { false, true })
            yield return new($"popup.{(dark ? "dark" : "light")}", "Open anchor, popup, selected and regular rows",
                new(Items: 3, Selected: 1, Height: 96, Width: 216, Action: "menu-vibrant", Dark: dark, Rtl: dark));
    }

    [ParityScenario("row", Data = nameof(Rows))]
    public Task Row(CaptureWriter writer) => MenuCases.Capture(writer, false);
    [ParityScenario("change", Data = nameof(Changes))]
    public Task Change(CaptureWriter writer) => MenuCases.Capture(writer, true);
    [ParityScenario("popup", Data = nameof(Popups))]
    public Task Popup(CaptureWriter writer) => new ComboBoxCases().Static(writer);
}
