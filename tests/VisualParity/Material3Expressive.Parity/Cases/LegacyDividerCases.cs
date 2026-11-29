namespace Material3Expressive.Parity;

[ParitySuite("legacy-divider")]
public sealed class LegacyDividerCases
{
    public static IEnumerable<CaseData<DividerConfig>> StaticConfigurations()
    {
        foreach (var rtl in new[] { false, true })
        foreach (var (id, thickness) in new[] { ("hairline", 0d), ("negative", -.5), ("fraction", .3), ("thick", 2.75) })
            yield return new($"{(rtl ? "rtl" : "ltr")}.{id}",
                "Baseline divider measured height and filled bounds", new(Thickness: thickness, Rtl: rtl, Inset: true, Legacy: true));
        yield return new("explicit-height", "Outer height overrides the fill box", new(Thickness: 0, CrossSize: 9, Legacy: true));
        yield return new("unbounded", "Unbounded natural width", new(Unbounded: true, Legacy: true));
    }

    public static IEnumerable<CaseData<DividerConfig>> DynamicConfigurations() =>
        new[] { "thickness", "color", "theme" }.Select(action => new CaseData<DividerConfig>(action, "Live separator property changes", new(Action: action, Legacy: true)));

    [ParityScenario("static", Data = nameof(StaticConfigurations))]
    public Task Static(CaptureWriter writer) => new DividerCases().Static(writer);
    [ParityScenario("changes", Data = nameof(DynamicConfigurations))]
    public Task Changes(CaptureWriter writer) => new DividerCases().Changes(writer);
}
