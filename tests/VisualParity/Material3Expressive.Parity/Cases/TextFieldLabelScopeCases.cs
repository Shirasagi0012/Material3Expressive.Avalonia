namespace Material3Expressive.Parity;

[ParitySuite("text-field-label-scope")]
public sealed class TextFieldLabelScopeCases
{
    public static IEnumerable<CaseData<TextFieldSourceConfig>> Configurations()
    {
        foreach (var position in new[] { "Inside", "Cutout", "Above" })
        foreach (var action in new[] { "overlap", "reverse", "replace" })
            yield return new($"{position.ToLowerInvariant()}.{action}", "Custom label drawing follows the public scope",
                new(position == "Cutout", action, ScopeLabel: true, Position: position));
    }
    [ParityScenario("source", Data = nameof(Configurations))]
    public Task Capture(CaptureWriter writer) => new TextFieldSourceCases().Capture(writer);
}
