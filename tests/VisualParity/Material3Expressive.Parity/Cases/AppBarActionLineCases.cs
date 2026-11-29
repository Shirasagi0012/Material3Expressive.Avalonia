namespace Material3Expressive.Parity;

[ParitySuite("appbar-action-lines")]
public sealed class AppBarActionLineCases
{
    public static IEnumerable<CaseData<AppBarWeightConfig>> Configurations()
    {
        foreach (var kind in new[] { "top", "bottom", "flexible" })
        foreach (var rtl in new[] { false, true })
            yield return new($"{kind}.{(rtl ? "rtl" : "ltr")}", "Fixed, measured and unspecified alignment lines",
                new(kind, rtl, Lines: true));
    }

    [ParityScenario("layout", Data = nameof(Configurations))]
    public Task Capture(CaptureWriter writer) => new AppBarWeightCases().Capture(writer);
}
