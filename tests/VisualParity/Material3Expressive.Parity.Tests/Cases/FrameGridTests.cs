using Avalonia.Headless.XUnit;
using Material3Expressive.Parity;
using Xunit;
using static Material3Expressive.Parity.Tests.ParityFixture;

namespace Material3Expressive.Parity.Tests;

public sealed class FrameGridTests
{
    [AvaloniaFact]
    public async Task SnackbarDeadlinesAdvanceTimeWithoutReplayingSkippedFrames()
    {
        var metadata = CaseMetadata.Create("snackbar-host.fixture", "Queued timeouts", "snackbar-host",
            "dynamic", new SnackbarHostConfig("timeout-queue"));
        var (capture, _) = await Actual(new SnackbarHostCases().Dynamic, metadata: metadata);
        Assert.Empty(capture.Errors);

        var frames = capture.Trace.Where(t => t.Operation == "frame").Select(t => t.TimeUs).ToArray();
        var first = capture.Samples.Single(s => s.Id == "deadline-no-frame");
        var second = capture.Samples.Single(s => s.Id == "second-deadline-no-frame");
        Assert.Equal((4016000L, (long?)400000), (first.TimeUs, first.FrameTimeUs));
        Assert.Equal((8032000L, (long?)4432000), (second.TimeUs, second.FrameTimeUs));
        Assert.Equal(4032000, frames.First(t => t > 400000));
        Assert.Equal(8048000, frames.First(t => t > 4432000));
    }

    [AvaloniaFact]
    public async Task LoadingProgressKeepsBothMutationFramesAndTheRegularGrid()
    {
        var metadata = CaseMetadata.Create("loading-indicator.fixture", "Progress updates", "loading-indicator",
            "dynamic", new LoadingIndicatorConfig(Action: "progress"));
        var (capture, _) = await Actual(new LoadingIndicatorCases().Dynamic, metadata: metadata);
        Assert.Empty(capture.Errors);

        // 400 ms is itself a grid tick. The two post-mutation frames are additional batches.
        var grid = Enumerable.Range(0, 38).Select(i => i * 16000L);
        var expected = grid.Concat([200000L, 200000, 400000, 400000, 600000, 600000]).Order();
        Assert.Equal(expected, capture.Trace.Where(t => t.Operation == "frame").Select(t => t.TimeUs));
    }

    [AvaloniaFact]
    public async Task SparseLoadingFramesRemainExplicit()
    {
        var metadata = CaseMetadata.Create("loading-indicator.fixture", "Sparse progress", "loading-indicator",
            "dynamic", new LoadingIndicatorConfig(Indeterminate: true, Action: "sparse"));
        var (capture, _) = await Actual(new LoadingIndicatorCases().Dynamic, metadata: metadata);
        Assert.Empty(capture.Errors);
        Assert.Equal(new long[] { 0, 16000, 1000000, 1100000, 2000000, 2100000, 3500000 },
            capture.Trace.Where(t => t.Operation == "frame").Select(t => t.TimeUs));
    }
}
