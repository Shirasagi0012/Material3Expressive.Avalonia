namespace Material3Expressive.Parity;

[ParitySuite("search-bar-restore")]
public sealed class SearchBarRestoreCases
{
    public static IEnumerable<CaseData<ExpandedSearchBarConfig>> Configurations()
    {
        foreach (var expanded in new[] { false, true })
        foreach (var gap in new[] { false, true })
            yield return new($"{(gap ? "gap" : "docked")}.{(expanded ? "closing" : "opening")}",
                "Restore both animation tracks midway and start the next transition",
                new(Expanded: expanded, Motion: "tween", Action: "restore", Gap: gap));
    }

    [ParityScenario("presentation", Data = nameof(Configurations))]
    public Task Capture(CaptureWriter writer) => new ExpandedSearchBarCases().Capture(writer);
}
