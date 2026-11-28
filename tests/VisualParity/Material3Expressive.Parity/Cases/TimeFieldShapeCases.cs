namespace Material3Expressive.Parity;

[ParitySuite("time-field-shape")]
public sealed class TimeFieldShapeCases
{
    public static IEnumerable<CaseData<TimePickerConfig>> Configurations()
    {
        foreach (var kind in new[] { "dial", "input" })
        foreach (var rtl in new[] { false, true })
        foreach (var shape in new[] { "asymmetric", "round-percent" })
            yield return new($"{kind}.{shape}.{(rtl ? "rtl" : "ltr")}", "Custom hour and minute outlines, then themed defaults",
                new(kind, Vibrant: true, Rtl: rtl, FieldShape: shape));
    }

    [ParityScenario("fields", Data = nameof(Configurations))]
    public Task Fields(CaptureWriter writer) => new TimePickerCases().Static(writer);
}
