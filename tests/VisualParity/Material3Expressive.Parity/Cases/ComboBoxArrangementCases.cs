namespace Material3Expressive.Parity;

[ParitySuite("combo-box-item-arrangement")]
public sealed class ComboBoxArrangementCases
{
    public static IEnumerable<CaseData<MenuConfig>> Rows()
    {
        foreach (var name in new[] { "center", "spacebetween", "absolute-spaced", "overlap" })
        foreach (var rtl in new[] { false, true })
            yield return new($"{name}.{(rtl ? "rtl" : "ltr")}", "Arrange the selected check and text together",
                new(Selected: true, Icon: false, NativeCheck: true, ComboItem: true, Rtl: rtl, Arrangement: name));
    }

    public static IEnumerable<CaseData<MenuConfig>> Changes()
    {
        foreach (var rtl in new[] { false, true })
            yield return new($"reverse.{(rtl ? "rtl" : "ltr")}", "Arrange intermediate icon widths on selection reversal",
                new(Icon: false, NativeCheck: true, ComboItem: true, Rtl: rtl, Arrangement: "spacebetween", Action: "reverse"));
    }

    [ParityScenario("row", Data = nameof(Rows))]
    public Task Row(CaptureWriter writer) => MenuCases.Capture(writer, false);
    [ParityScenario("change", Data = nameof(Changes))]
    public Task Change(CaptureWriter writer) => MenuCases.Capture(writer, true);
}
