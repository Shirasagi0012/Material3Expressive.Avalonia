using Avalonia.Controls;
using Avalonia.Threading;
using System.Reflection;
using ComposeAnimation.Runtime;
using ComposeAnimation.TestSupport;
using Xunit.Abstractions;
using static ComposeAnimation.Test.Ui;

namespace ComposeAnimation.Test;

/// <summary>
/// Steady-state allocation guard for ManualFrameSource -> dispatcher -> batch -> Animatable.
/// Both the source and dispatcher may allocate per frame, independent of the animation count.
/// </summary>
public class FrameClockAllocationTest(ITestOutputHelper output)
{
    private const int Warm = 200, Frames = 200;
    // 528 B with .NET 10 / Avalonia 12.1.5 on x64. Leave room for runtime noise.
    private const double MaxBytesPerFrame = 640;

    private static double SteadyBytesPerFrame(int animations)
    {
        var source = new ManualFrameSource();
        var window = new AnimationTestWindow(source) { Content = new Border() };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var renderTimers = ((IEnumerable<DispatcherTimer>)typeof(Dispatcher)
            .GetField("_timers", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(Dispatcher.UIThread)!)
            .Where(timer => timer.IsEnabled && Equals(timer.Tag, "HeadlessRenderTimer")).ToArray();
        Assert.NotEmpty(renderTimers);
        var renderTicks = 0;
        void RenderTick(object? sender, EventArgs e) => renderTicks++;
        // A real-time render tick allocates on this same UI thread; the 200-animation batch
        // crosses its wall-clock deadline more often than the 10-animation batch. Independent
        // tick counting reproduced that contamination inside the measured interval. Freeze only
        // that timer; the complete ManualFrameSource -> dispatcher -> animation path stays live.
        foreach (var timer in renderTimers) { timer.Tick += RenderTick; timer.Stop(); }
        try
        {
            var spec = new SpringSpec<float>(dampingRatio: 1, stiffness: 0.5);
            var runs = new Animatable<float>[animations];
            for (var i = 0; i < animations; i++)
            {
                runs[i] = new Animatable<float>(new FloatConverter(), 0);
                _ = runs[i].AnimateToAsync(AnimationScope.Get((Border)window.Content!), 1_000_000f + i, spec);
            }
            var now = TimeSpan.Zero;
            for (var i = 0; i < Warm; i++) source.PumpTo(now += TimeSpan.FromMilliseconds(16));
            var before = GC.GetAllocatedBytesForCurrentThread();
            renderTicks = 0;
            for (var i = 0; i < Frames; i++) source.PumpTo(now += TimeSpan.FromMilliseconds(16));
            var measuredTicks = renderTicks;
            var bytes = (GC.GetAllocatedBytesForCurrentThread() - before) / (double)Frames;
            Assert.All(runs, r => Assert.True(r.IsRunning));
            Assert.Equal(0, measuredTicks);
            return bytes;
        }
        finally
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();
            foreach (var timer in renderTimers) { timer.Tick -= RenderTick; timer.Start(); }
        }
    }

    [Fact]
    public Task SteadyFrame_PerRunningAnimation_AllocatesNothing() => OnUi(() =>
    {
        SteadyBytesPerFrame(10);
        var few = SteadyBytesPerFrame(10);
        var many = SteadyBytesPerFrame(200);
        output.WriteLine($"Allocated per frame: 10 animations = {few:F1} B, 200 animations = {many:F1} B.");
        Assert.True(many - few < 8, $"190 extra animations cost {many - few:F1} B per frame (few={few:F1}, many={many:F1}).");
        Assert.True(many <= MaxBytesPerFrame, $"steady frame allocated {many:F1} B (limit {MaxBytesPerFrame}).");
    });
}
