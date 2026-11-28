namespace Material3Expressive.Parity;

[ParitySuite("toggle-fab-endpoints")]
public sealed class ToggleFabEndpointsCases
{
    public static IEnumerable<CaseData<FloatingActionButtonConfig>> Configurations()
    {
        foreach (var action in new[] { "check", "uncheck", "reverse" })
            yield return new(action, "Custom icon and container color, size and corner endpoints",
                new("toggle", Checked: action == "uncheck", Action: action, Color: "endpoints", AnimatedIcon: true));
    }

    [ParityScenario("behavior", Data = nameof(Configurations))]
    public Task Behavior(CaptureWriter writer) => new FloatingActionButtonCases().Behavior(writer);
}
