namespace Material3Expressive.Parity;

[ParitySuite("text-field-indicator-line")]
public sealed class TextFieldIndicatorLineCases
{
    public static IEnumerable<CaseData<TextFieldContainerConfig>> Configurations()
    {
        foreach (var action in new[] { "focus", "reverse", "resize", "error", "disable", "palette", "theme", "replace", "zero" })
            yield return new(action, "Draw the shaped indicator over opaque content", new(false, action, Shape: "asymmetric", CustomThickness: true, Indicator: true));
    }

    [ParityScenario("container", Data = nameof(Configurations))]
    public Task Capture(CaptureWriter writer) => new TextFieldContainerCases().Capture(writer);
}
