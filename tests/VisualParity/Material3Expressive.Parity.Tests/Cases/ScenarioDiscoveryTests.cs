using System.Text.Json;
using Material3Expressive.Parity;
using Xunit;

namespace Material3Expressive.Parity.Tests;

public class ScenarioDiscoveryTests
{
    [Fact]
    public async Task RepeatedCaseOptionsKeepDiscoveryOrderAndListEachIdOnce()
    {
        using var output = new StringWriter();
        var previous = Console.Out;
        try
        {
            Console.SetOut(output);
            Assert.Equal(0, await Program.Main(["list", "--case", "surface.static.fill.light", "--family", "surface",
                "--case", "surface.static.fill.dark", "--case", "surface.static.fill.light"]));
        }
        finally { Console.SetOut(previous); }

        Assert.Equal(new[] { "surface.static.fill.dark", "surface.static.fill.light" },
            output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Select(line => line.Split(' ')[0]));
    }

    [Fact]
    public async Task RepeatedCaseOptionsReportUnknownAndOutOfFamilyIdsEvenWithAMatch()
    {
        using var errors = new StringWriter();
        var previous = Console.Error;
        try
        {
            Console.SetError(errors);
            Assert.Equal(2, await Program.Main(["list", "--family", "surface", "--case", "surface.static.fill.light",
                "--case", "slider.static.dark.range", "--case", "surface.unknown"]));
        }
        finally { Console.SetError(previous); }

        Assert.Contains("slider.static.dark.range", errors.ToString());
        Assert.Contains("surface.unknown", errors.ToString());
        Assert.DoesNotContain("surface.static.fill.light", errors.ToString());
    }

    [Fact]
    public void DiscoveredCasesAreStableAndConfigurationsShareScenarios()
    {
        var types = new[] { typeof(DataSuite), typeof(OtherDataSuite) };
        var first = ScenarioDiscovery.Expand(ScenarioDiscovery.Discover(types).Values);
        var reversed = ScenarioDiscovery.Expand(ScenarioDiscovery.Discover(types.Reverse()).Values);
        Assert.Equal(new[] { "data.disabled", "data.enabled", "other.sample" }, first.Select(m => m.Id));
        Assert.Equal(JsonSerializer.Serialize(first, ParityJson.Options), JsonSerializer.Serialize(reversed, ParityJson.Options));
        var configurations = first.Where(m => m.Scenario == "record" && m.Suite == "data").ToArray();
        Assert.Equal(new[] { false, true }, configurations.Select(m => m.ReadConfig<FixtureConfig>().Enabled));
    }

    [Fact]
    public void SelectionKeepsPlanOrderAndNeverSilentlyDropsRequestedCases()
    {
        var plan = ScenarioDiscovery.Expand(ScenarioDiscovery.Discover([typeof(DataSuite), typeof(OtherDataSuite)]).Values);
        var ids = new HashSet<string> { "other.sample", "data.disabled" };
        Assert.Equal(["data.disabled", "other.sample"], ScenarioDiscovery.Select(plan, ids, null).Select(m => m.Id));
        Assert.Equal(2, ScenarioDiscovery.Select(plan, new HashSet<string>(), "data").Length);
        Assert.Contains("other.sample", Assert.Throws<ArgumentException>(() => ScenarioDiscovery.Select(plan, ids, "data")).Message);
        ids.Add("data.typo");
        Assert.Contains("data.typo", Assert.Throws<ArgumentException>(() => ScenarioDiscovery.Select(plan, ids, null)).Message);
        Assert.Throws<ArgumentException>(() => ScenarioDiscovery.Select(plan, new HashSet<string>(), "typo"));
    }

    [ParitySuite("data")]
    public sealed class DataSuite
    {
        public static IEnumerable<CaseData<FixtureConfig>> Data() =>
            [new("enabled", "Enabled", new(true, "a")), new("disabled", "Disabled", new(false, "b"))];
        [ParityScenario("record", Data = nameof(Data))]
        public Task Run(CaptureWriter writer) => Task.CompletedTask;
    }

    [ParitySuite("other")]
    public sealed class OtherDataSuite
    {
        public static IEnumerable<CaseData<EmptyConfig>> Data() => [new("sample", "Sample", new())];
        [ParityScenario("record", Data = nameof(Data))]
        public Task Run(CaptureWriter writer) => Task.CompletedTask;
    }

    [Fact]
    public async Task DiscoveryAndExpansionDoNotConstructFixturesAndExecutionUsesFreshInstances()
    {
        IsolationSuite.Constructors = 0;
        IsolationSuite.SourceCalls = 0;
        var scenarios = ScenarioDiscovery.Discover([typeof(IsolationSuite)]);
        Assert.Equal(0, IsolationSuite.SourceCalls);
        var metadata = Assert.Single(ScenarioDiscovery.Expand(scenarios.Values));
        Assert.Equal(1, IsolationSuite.SourceCalls);
        Assert.Equal(0, IsolationSuite.Constructors);
        var scenario = Assert.Single(scenarios.Values);
        for (var i = 0; i < 2; i++)
        {
            var writer = Writer(metadata);
            await scenario.Execute(writer);
            Assert.Equal(1, writer.Finish().Samples.Single().Points.Single().Measurements.Single().Numbers!.Single());
        }
        Assert.Equal(2, IsolationSuite.Constructors);
    }

    [Theory]
    [InlineData(typeof(MissingSource))]
    [InlineData(typeof(WrongSourceType))]
    [InlineData(typeof(InstanceSource))]
    [InlineData(typeof(InvalidSignature))]
    [InlineData(typeof(NoConstructor))]
    [InlineData(typeof(NoScenarios))]
    [InlineData(typeof(DuplicateScenario))]
    public void InvalidFixtureContractsFailBeforeExecution(Type fixture) =>
        Assert.Throws<InvalidDataException>(() => ScenarioDiscovery.Discover([fixture]));

    [Fact]
    public void DuplicateSuiteAndCrossScenarioCaseIdsAreRejected()
    {
        Assert.Throws<InvalidDataException>(() => ScenarioDiscovery.Discover([typeof(IsolationSuite), typeof(SameSuite)]));
        var scenarios = ScenarioDiscovery.Discover([typeof(DuplicateCase)]);
        Assert.Throws<InvalidDataException>(() => ScenarioDiscovery.Expand(scenarios.Values));
    }

    [Fact]
    public void InvalidRowsAndNullDataAreRejectedDuringExpansion()
    {
        Assert.Throws<InvalidDataException>(() => ScenarioDiscovery.Expand(ScenarioDiscovery.Discover([typeof(InvalidRow)]).Values));
        Assert.Throws<InvalidDataException>(() => ScenarioDiscovery.Expand(ScenarioDiscovery.Discover([typeof(NullData)]).Values));
    }

    [Fact]
    public async Task InvocationUnwrapsFailuresAndRejectsMismatchedMetadata()
    {
        var scenarios = ScenarioDiscovery.Discover([typeof(ThrowingSuite)]);
        var metadata = Assert.Single(ScenarioDiscovery.Expand(scenarios.Values));
        var scenario = Assert.Single(scenarios.Values);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => scenario.Execute(Writer(metadata)));
        Assert.Equal("scenario failure", error.Message);
        await Assert.ThrowsAsync<InvalidDataException>(() => scenario.Execute(Writer(metadata with { Scenario = "other" })));
    }

    [Fact]
    public void PreflightChecksOnlySelectedScenariosAndNamesMissingOnes()
    {
        var selected = new[] { CaseMetadata.Create("button.fixture", "Fixture", "button", "static", new EmptyConfig()) };
        ScenarioDiscovery.RequireReferenceScenarios(selected, [new("button", "static")]);
        var error = Assert.Throws<InvalidDataException>(() => ScenarioDiscovery.RequireReferenceScenarios(selected, [new("button", "press")]));
        Assert.Contains("button/static", error.Message);
    }

    static CaptureWriter Writer(CaseMetadata metadata)
    {
        var directory = Path.Combine(Path.GetTempPath(), "m3-parity-discovery", Guid.NewGuid().ToString("N"));
        var input = Path.Combine(directory, "case.json");
        ParityJson.Write(input, metadata);
        return new(metadata, input, Path.Combine(directory, "actual"), Program.FindRoot());
    }

    [ParitySuite("isolation")]
    public sealed class IsolationSuite
    {
        public static int Constructors;
        public static int SourceCalls;
        int executions;
        public IsolationSuite() => Constructors++;
        public static IEnumerable<CaseData<EmptyConfig>> Data()
        {
            SourceCalls++;
            return [new("sample", "Isolation", new())];
        }
        [ParityScenario("run", Data = nameof(Data))]
        public async Task Run(CaptureWriter writer)
        {
            await Task.Yield();
            writer.Submit(new("initial", 0, "fixture", [new("instance", "fixture", null,
                [Measurement.Numeric("executions", ++executions)])], []));
        }
    }

    [ParitySuite("isolation")]
    public sealed class SameSuite;

    [ParitySuite("missing")]
    public sealed class MissingSource
    {
        [ParityScenario("run", Data = "Unknown")]
        public Task Run(CaptureWriter writer) => Task.CompletedTask;
    }

    [ParitySuite("wrong")]
    public sealed class WrongSourceType
    {
        public static IEnumerable<int> Data() => [1];
        [ParityScenario("run", Data = nameof(Data))]
        public Task Run(CaptureWriter writer) => Task.CompletedTask;
    }

    [ParitySuite("instance")]
    public sealed class InstanceSource
    {
        public IEnumerable<CaseData<EmptyConfig>> Data() => [];
        [ParityScenario("run", Data = nameof(Data))]
        public Task Run(CaptureWriter writer) => Task.CompletedTask;
    }

    [ParitySuite("signature")]
    public sealed class InvalidSignature
    {
        public static IEnumerable<CaseData<EmptyConfig>> Data() => [];
        [ParityScenario("run", Data = nameof(Data))]
        public static Task Run(CaptureWriter writer) => Task.CompletedTask;
    }

    [ParitySuite("constructor")]
    public sealed class NoConstructor { public NoConstructor(int value) { } }

    [ParitySuite("empty")]
    public sealed class NoScenarios;

    [ParitySuite("duplicate")]
    public sealed class DuplicateScenario
    {
        public static IEnumerable<CaseData<EmptyConfig>> Data() => [];
        [ParityScenario("run", Data = nameof(Data))]
        public Task First(CaptureWriter writer) => Task.CompletedTask;
        [ParityScenario("run", Data = nameof(Data))]
        public Task Second(CaptureWriter writer) => Task.CompletedTask;
    }

    [ParitySuite("duplicate")]
    public sealed class DuplicateCase
    {
        public static IEnumerable<CaseData<EmptyConfig>> Data() => [new("same", "Same", new())];
        [ParityScenario("first", Data = nameof(Data))]
        public Task First(CaptureWriter writer) => Task.CompletedTask;
        [ParityScenario("second", Data = nameof(Data))]
        public Task Second(CaptureWriter writer) => Task.CompletedTask;
    }

    [ParitySuite("invalid")]
    public sealed class InvalidRow
    {
        public static IEnumerable<CaseData<EmptyConfig>> Data() => [new("../escape", "Invalid", new())];
        [ParityScenario("run", Data = nameof(Data))]
        public Task Run(CaptureWriter writer) => Task.CompletedTask;
    }

    [ParitySuite("null")]
    public sealed class NullData
    {
        public static IEnumerable<CaseData<EmptyConfig>> Data() => null!;
        [ParityScenario("run", Data = nameof(Data))]
        public Task Run(CaptureWriter writer) => Task.CompletedTask;
    }

    [ParitySuite("throwing")]
    public sealed class ThrowingSuite
    {
        public static IEnumerable<CaseData<EmptyConfig>> Data() => [new("sample", "Failure", new())];
        [ParityScenario("run", Data = nameof(Data))]
        public Task Run(CaptureWriter writer) => throw new InvalidOperationException("scenario failure");
    }
}
