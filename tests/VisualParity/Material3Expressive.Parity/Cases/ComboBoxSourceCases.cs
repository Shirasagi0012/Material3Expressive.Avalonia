namespace Material3Expressive.Parity;

[ParitySuite("combo-box-item-source")]
public sealed class ComboBoxSourceCases
{
    public static IEnumerable<CaseData<MenuSourceConfig>> Options()
    {
        foreach (var kind in new[] { "combo-baseline", "combo-expressive" })
        foreach (var action in new[] { "press", "overlap", "replace", "disable", "hover-drag", "reattach" })
            yield return new($"{kind}.{action}", "Option feedback through an external interaction source", new(kind, action));
    }

    [ParityScenario("feedback", Data = nameof(Options))]
    public Task Feedback(CaptureWriter writer) => MenuInteractionSourceCases.Capture(writer);
}
