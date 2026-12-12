using Material3Expressive.Parity;

namespace Material3Expressive.Parity.Tests;

public partial class ParityTests
{
    static CaseMetadata Metadata => CaseMetadata.Create("test.fixture", "Fixture", "test", "direct", new NumericConfig(42));
    static string Temp() => Path.Combine(Path.GetTempPath(), "m3-parity-v2", Guid.NewGuid().ToString("N"));
    static Capture Capture(string runner, params ProbePoint[] points) => new(4, runner, Metadata.Id, "metadata", "baseline", new() { ["density"] = "1" },
        [new("initial", 0, "mounted", points, [])], [], []);
    static ProbePoint Point(params Measurement[] fields) => new("target", "container", null, fields);
    static Comparison Compare(Capture e, Capture a) => ParityComparison.Run(Metadata, e, a, "", "", Temp());
    static async Task<(Capture Capture, string Directory)> Actual(
        Func<CaptureWriter, Task> execute, bool extra = false, CaseMetadata? metadata = null)
    {
        var input = Path.Combine(Temp(), "case.json");
        var directory = Temp();
        ParityJson.Write(input, metadata ?? Metadata);
        var writer = new CaptureWriter(ParityJson.Read<CaseMetadata>(input), input, directory, Program.FindRoot(), extra);
        await execute(writer);
        var capture = writer.Finish();
        ParityJson.Verify(directory);
        return (capture, directory);
    }
}
