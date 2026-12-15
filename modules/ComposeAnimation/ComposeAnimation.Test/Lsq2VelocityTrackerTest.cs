using ComposeAnimation.Runtime;

namespace ComposeAnimation.Test;

// Fixed Core VelocityTracker1D(false, Strategy.Lsq2).calculateVelocity(Float.MAX_VALUE),
// the exact strategy selected by Desktop PlatformVelocityTracker.
public class Lsq2VelocityTrackerTest
{
    [Theory]
    [InlineData(0f, 0, 110)]
    [InlineData(999.99994f, 0, 110, 40, 150)]
    [InlineData(0f, 0, 110, 41, 150)]
    [InlineData(-446.87448f, 0, 33, 16, 61, 32, 72, 48, 73)]
    [InlineData(75285.88f, 0, 5000, 25, 25, 50, 50, 75, 75, 100, 100)]
    [InlineData(999.999f, 0, 5000, 25, 25, 50, 50, 75, 75, 101, 101)]
    [InlineData(0f, 0, 12, 0, 51)]
    [InlineData(-1045.3671f, 0, 2, 11, 6, 29, 9, 38, 15, 70, -6, 71, -12)]
    public void FitsTheDesktopTrajectory(float expected, params int[] data)
    {
        var tracker = new Lsq2VelocityTracker();
        for (var i = 0; i < data.Length; i += 2) tracker.Add((ulong)data[i], data[i + 1]);
        Assert.Equal(expected, tracker.Calculate());
    }

    [Fact]
    public void ReleaseTimeIsOptionalAndRepeatedEventsRetainTheLastTimestamp()
    {
        var tracker = new Lsq2VelocityTracker();
        foreach (var (time, value) in new[] { (0, 33), (16, 61), (32, 72), (48, 73) })
            tracker.Add((ulong)time, value);
        tracker.RepeatLast();
        Assert.Equal(-435.10062f, tracker.Calculate());
        Assert.Equal(tracker.Calculate(), tracker.Calculate(88));
        Assert.Equal(0, tracker.Calculate(89));
        tracker.Reset();
        tracker.RepeatLast();
        Assert.Equal(0, tracker.Calculate());
    }

    [Fact]
    public void OnlyTheLastTwentyPositionsContribute()
    {
        var tracker = new Lsq2VelocityTracker();
        for (var i = 0; i < 26; i++)
            tracker.Add((ulong)(2 * i), i < 6 ? -1500 : (i - 10) * (i - 10));
        Assert.Equal(15000.016f, tracker.Calculate());
    }
}
