namespace Material3Expressive.Parity;

[ParitySuite("combo-box-item-shape")]
public sealed class ComboBoxItemShapeCases
{
    public static IEnumerable<CaseData<MenuConfig>> Rows()
    {
        foreach (var path in new[] { "rounded", "cut", "round-cut", "generic" })
        foreach (var rtl in new[] { false, true })
        foreach (var selected in new[] { false, true })
            yield return new($"static.{path}.{(rtl ? "rtl" : "ltr")}.{(selected ? "selected" : "normal")}",
                "Expressive option outline", new(Path: path, Selected: selected, Rtl: rtl, Icon: false, NativeCheck: true, ComboItem: true));
    }

    public static IEnumerable<CaseData<MenuConfig>> Changes()
    {
        foreach (var path in new[] { "rounded", "cut", "round-cut", "generic" })
        foreach (var action in new[] { "selection", "reverse" })
            yield return new($"{action}.{path}", "Changing the selected outline", new(Path: path, Action: action,
                Rtl: action == "reverse", Icon: false, NativeCheck: true, ComboItem: true));
    }

    [ParityScenario("row", Data = nameof(Rows))]
    public Task Row(CaptureWriter writer) => MenuCases.Capture(writer, false);

    [ParityScenario("change", Data = nameof(Changes))]
    public Task Change(CaptureWriter writer) => MenuCases.Capture(writer, true);
}
