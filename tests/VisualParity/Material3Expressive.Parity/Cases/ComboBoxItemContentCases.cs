namespace Material3Expressive.Parity;

[ParitySuite("combo-box-item-content")]
public sealed class ComboBoxItemContentCases
{
    public static IEnumerable<CaseData<MenuConfig>> Rows()
    {
        foreach (var slots in new[] { "support", "tail", "both" })
        foreach (var rtl in new[] { false, true })
        foreach (var selected in new[] { false, true })
            yield return new($"{slots}.{(rtl ? "rtl" : "ltr")}.{(selected ? "selected" : "normal")}", "Expanded menu option slots",
                new(Rtl: rtl, Selected: selected, Icon: false, NativeCheck: true, ComboItem: true,
                    Supporting: slots != "tail", Trailing: slots != "support"));
        foreach (var arrangement in new[] { "center", "spacebetween", "overlap" })
        foreach (var width in new[] { 94, 240 })
            yield return new($"layout.{arrangement}.{width}", "Constrained and custom arrangements", new("vibrant",
                Width: width, Precision: true, Dark: true, Selected: true, Enabled: width != 94, Rtl: width == 94,
                Icon: false, NativeCheck: true, ComboItem: true, Supporting: true, Trailing: true, Arrangement: arrangement));
    }

    public static IEnumerable<CaseData<MenuConfig>> Changes()
    {
        foreach (var rtl in new[] { false, true })
            yield return new($"change.{(rtl ? "rtl" : "ltr")}", "Add and remove slots around selection",
                new(Rtl: rtl, Icon: false, NativeCheck: true, ComboItem: true, Action: "option-slots"));
    }

    [ParityScenario("row", Data = nameof(Rows))]
    public Task Row(CaptureWriter writer) => MenuCases.Capture(writer, false);
    [ParityScenario("change", Data = nameof(Changes))]
    public Task Change(CaptureWriter writer) => MenuCases.Capture(writer, true);
}
