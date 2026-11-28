namespace Material3Expressive.Parity;

[ParitySuite("snackbar-timeout-policy")]
public sealed class SnackbarTimeoutPolicyCases
{
    public static IEnumerable<CaseData<SnackbarHostConfig>> Configurations()
    {
        yield return new("text", "Accessible timeout with text and icons", new("timeout-policy-text"));
        yield return new("action", "Accessible timeout with action", new("timeout-policy-action"));
    }

    [ParityScenario("dynamic", Data = nameof(Configurations))]
    public Task Dynamic(CaptureWriter writer) => new SnackbarHostCases().Dynamic(writer);
}
