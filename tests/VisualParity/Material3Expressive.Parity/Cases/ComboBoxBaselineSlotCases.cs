namespace Material3Expressive.Parity;

[ParitySuite("combo-box-baseline-slots")]
public sealed class ComboBoxBaselineSlotCases
{
    public static IEnumerable<CaseData<MenuConfig>> Rows()
    {
        foreach (var slots in new[] { "leading", "trailing", "both" })
        foreach (var rtl in new[] { false, true })
        foreach (var width in new[] { 80, 112, 240 })
            yield return new($"{slots}.{width}.{(rtl ? "rtl" : "ltr")}", "Baseline weighted label and optional icons",
                new("baseline", Rtl: rtl, Dark: rtl, Enabled: width != 112, Icon: slots != "trailing",
                    Trailing: slots != "leading", ComboItem: true, Width: width, ContentWidth: 120));
    }

    public static IEnumerable<CaseData<MenuConfig>> Changes()
    {
        foreach (var rtl in new[] { false, true })
            yield return new($"change.{(rtl ? "rtl" : "ltr")}", "Baseline option slot changes",
                new("baseline", Rtl: rtl, Icon: false, ComboItem: true, Action: "baseline-slots"));
    }

    [ParityScenario("row", Data = nameof(Rows))]
    public Task Row(CaptureWriter writer) => MenuCases.Capture(writer, false);

    [ParityScenario("change", Data = nameof(Changes))]
    public Task Change(CaptureWriter writer) => MenuCases.Capture(writer, true);
}
