using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using ComposeAnimation.TestSupport;
using Material3Expressive.Parity;
using Xunit;
using static Material3Expressive.Parity.Tests.ParityFixture;

namespace Material3Expressive.Parity.Tests;

public sealed class DelaySchedulerTests
{
    [AvaloniaFact]
    public async Task NativeCaretBlinksOnScheduleAndEndingOneCaptureDoesNotAgeTheNext()
    {
        async Task CaptureCycle(CaptureWriter writer)
        {
            await using var host = new AvaloniaHost(writer, 60, 40, useDispatcherClock: true);
            var editor = new TextPresenter { Background = Brushes.White, CaretBrush = Brushes.Blue };
            host.Mount(editor);
            host.Frame(0);
            Assert.Equal(TimeSpan.FromMilliseconds(500), editor.CaretBlinkInterval);
            editor.ShowCaret();
            var on = Sample(499999);
            var off = Sample(500000);
            Assert.NotEqual(on, off);
            Assert.Equal(off, Sample(999999));
            Assert.Equal(on, Sample(1000000));
            editor.HideCaret();
            Assert.Equal(off, Sample(1500000));

            byte[] Sample(long time)
            {
                host.AdvanceTo(time);
                host.Draw();
                var sample = host.Snapshot($"blink-{time}", "caret", []);
                writer.Submit(sample);
                return PixelData.Read(writer.Output, sample.Rasters.Single());
            }
        }

        var first = await Actual(CaptureCycle);
        var second = await Actual(CaptureCycle);
        Assert.Empty(first.Capture.Errors);
        Assert.Empty(second.Capture.Errors);
        Assert.Empty(Program.Stability(first.Directory, second.Directory));
    }

    [AvaloniaFact]
    public async Task NativeTimerSharesTheEventClockAndOnlyExplicitDrawPublishesPixels()
    {
        var result = await Actual(async writer =>
        {
            var time = new ManualTimeProvider();
            await using var host = new AvaloniaHost(writer, 16, 16, time, useDispatcherClock: true);
            var box = new Border { Background = Brushes.Red };
            host.Mount(box);
            host.Frame(0);
            var ticks = new List<double>();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            timer.Tick += (_, _) =>
            {
                ticks.Add(time.Elapsed.TotalMilliseconds);
                box.Background = ticks.Count == 1 ? Brushes.Blue : Brushes.Lime;
            };
            timer.Start();
            try
            {
                host.AdvanceTo(499999);
                host.Draw();
                Assert.Empty(ticks);
                host.AdvanceTo(500000);
                Assert.Equal(new double[] { 500 }, ticks);
                host.AdvanceTo(999999);
                Assert.Single(ticks);
                Check("passive", [255, 0, 0, 255]);
                host.Draw();
                Check("drawn", [0, 0, 255, 255]);
                Assert.Equal(0, host.FrameTimeUs);
                host.Frame(1500000);
                Assert.Equal(new double[] { 500, 1000, 1500 }, ticks);
                Check("next", [0, 255, 0, 255]);
                timer.Stop();
                host.Mount(new Border { Background = Brushes.Blue });
                host.Frame(2500000);
                Check("remounted", [0, 0, 255, 255]);
                Assert.Equal(3, ticks.Count);
            }
            finally { timer.Stop(); }

            void Check(string id, byte[] pixel)
            {
                var sample = host.Snapshot(id, id, []);
                writer.Submit(sample);
                Assert.Equal(pixel, PixelData.Read(writer.Output, sample.Rasters.Single())[..4]);
            }
        });
        Assert.Empty(result.Capture.Errors);
    }

    [AvaloniaFact]
    public async Task DelayScheduler_AdvancesBeforeFramesWhileDrawAndSnapshotRemainPassive()
    {
        var result = await Actual(async writer =>
        {
            var time = new ManualTimeProvider();
            await using var host = new AvaloniaHost(writer, 16, 16, time);
            host.Mount(new Border()); host.Frame(0);
            var completions = new List<double>();
            var waiting = host.Window.AnimationRoot.Launch(async ct =>
            {
                await host.Window.AnimationRoot.DelayAsync(TimeSpan.FromMilliseconds(50), ct);
                completions.Add(time.Elapsed.TotalMilliseconds);
                await host.Window.AnimationRoot.DelayAsync(TimeSpan.FromMilliseconds(50), ct);
                completions.Add(time.Elapsed.TotalMilliseconds);
            });
            host.Draw(); writer.Submit(host.Snapshot("passive", "passive", [], image: false)); host.Draw();
            Assert.Equal(TimeSpan.Zero, time.Elapsed); Assert.Empty(completions);
            host.AdvanceTo(125000);
            Assert.Equal(new double[] { 50, 100 }, completions);
            Assert.Equal(0, host.FrameTimeUs); Assert.True(waiting.IsCompletedSuccessfully);
            writer.Submit(host.Snapshot("delays", "delays without frames", [], image: false));
            host.Frame(200000);
            Assert.Equal(TimeSpan.FromMilliseconds(200), time.Elapsed); Assert.Equal(200000, host.FrameTimeUs);
            writer.Submit(host.Snapshot("frame", "frame after delays", [], image: false));
        });
        Assert.Empty(result.Capture.Errors);
    }
}
