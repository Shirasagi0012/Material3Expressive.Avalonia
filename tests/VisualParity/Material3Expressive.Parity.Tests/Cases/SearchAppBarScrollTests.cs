using Avalonia.Headless.XUnit;
using Material3Expressive.Parity;
using Xunit;
using static Material3Expressive.Parity.Tests.ParityFixture;

namespace Material3Expressive.Parity.Tests;

public sealed class SearchAppBarScrollTests
{
    [AvaloniaFact]
    public async Task SearchBarFixtureReconnectsAfterReplacingBehaviorAndScrollsTheSameBody()
    {
        var metadata = CaseMetadata.Create("search-app-bar-scroll.fixture", "Search behavior transfer",
            "search-app-bar-scroll", "scroll", new SearchAppBarScrollConfig("replace"));
        var (capture, _) = await Actual(new SearchAppBarScrollCases().Capture, metadata: metadata);
        Assert.Empty(capture.Errors);
        Assert.Equal(-20, Read("time-16000", "offset"));
        Assert.Equal(0, Read("replace", "offset"));
        Assert.Equal(Read("time-48000", "limit"), Read("time-48000", "offset"));
        Assert.Equal(0, Read("time-48000", "body"));
        Assert.Equal(40, Read("time-80000", "body"));

        double Read(string sample, string field) => capture.Samples.Single(s => s.Id == sample)
            .Points.Single(p => p.Id == "scroll").Measurements.Single(m => m.Name == field).Numbers!.Single();
    }
}
