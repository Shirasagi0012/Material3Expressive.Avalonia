namespace Material3Expressive.Parity;

[ParitySuite("wide-navigation-source")]
public sealed class WideNavigationSourceCases
{
    public static IEnumerable<CaseData<NavigationSourceConfig>> Configurations()
    {
        foreach (var kind in new[] { "wide-top", "wide-start" })
        foreach (var action in new[] { "overlap", "replace", "hover-focus", "native-replace" })
            yield return new($"{kind}.{action}", "Wide rail interaction source and press origin", new(kind, action));
        yield return new("top.no-label-rtl", "Wide icon-only mapped ripple", new("wide-top", "disable", "none", true, 32));
    }

    [ParityScenario("source", Data = nameof(Configurations))]
    public Task Capture(CaptureWriter writer) => new NavigationSourceCases().Capture(writer);
}
