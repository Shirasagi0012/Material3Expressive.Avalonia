using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class SnackbarHostTests
{
    [Fact]
    public async Task BackgroundNotificationAlreadyInFlightWhenHostClosesCannotClaimANewDispatcher()
    {
        var session = HeadlessUnitTestSession.GetOrStartForAssembly(typeof(HeadlessTestApplication).Assembly);
        var state = new SnackbarHostState();
        var timeout = TimeSpan.FromSeconds(5);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var resume = new ManualResetEventSlim();
        state.PropertyChanged += (_, _) =>
        {
            if (state.CurrentSnackbarData is not { } data) return;
            // The notification already includes the host. Pause before its handler runs.
            entered.TrySetResult();
            Assert.True(resume.Wait(timeout));
            data.PerformAction();
        };
        var token = TestContext.Current.CancellationToken;
        Task<SnackbarResult>? result = null;
        var thread = new Thread(() => result = state.ShowSnackbarAsync("late", cancellationToken: token));
        try
        {
            await session.Dispatch(async () =>
            {
                var window = DialogTests.Show(new SnackbarHost { State = state });
                try
                {
                    thread.Start();
                    await entered.Task.WaitAsync(timeout, token);
                }
                finally { window.Close(); }
                return true;
            }, token);
        }
        finally
        {
            resume.Set();
            // Dispatch may resume this test on the headless session thread.
            await Task.Yield();
        }

        Assert.True(thread.Join(timeout));
        Assert.Equal(SnackbarResult.ActionPerformed, await result!.WaitAsync(timeout, token));
        Assert.Null(Dispatcher.FromThread(thread));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InterruptedEntryRetainsOutgoingShapedContentUntilExitFinishes(bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var host = new SnackbarHost
        {
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            SnackbarTemplate = new FuncDataTemplate<ISnackbarData>((_, _) => new Snackbar
            {
                Width = 120, Height = 48,
                Shape = new Material3Expressive.Foundation.Rendering.CutCornerShape(12),
                Content = new Border { Width = 32, Height = 16, Background = Brushes.White }
            })
        };
        var first = host.State.ShowSnackbarAsync("first", duration: SnackbarDuration.Indefinite, cancellationToken: TestContext.Current.CancellationToken);
        var window = DialogTests.Show(host);
        try
        {
            Advance(clock, window, 4);
            var outgoing = Layers(host).Single();
            var snackbar = outgoing.GetVisualDescendants().OfType<Snackbar>().Single();
            Assert.Equal(host.FlowDirection, snackbar.FlowDirection);
            var marker = Assert.IsType<Border>(snackbar.Content);
            var layout = snackbar.GetVisualDescendants().OfType<SnackbarLayout>().Single();
            Assert.Equal(rtl ? 88 : 32, marker.TranslatePoint(new Point(16, 8), layout)!.Value.X);
            Assert.InRange(outgoing.Opacity, .01, .99);
            host.State.CurrentSnackbarData!.Dismiss();
            await first;
            Advance(clock, window, 1);
            Assert.Same(outgoing, Layers(host).Single());
            Assert.InRange(outgoing.Opacity, .01, .99);
            Advance(clock, window, 30);
            Assert.Empty(Layers(host));
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task FadeBoundsIncludeFractionalPixelsAndReleaseTheOuterShadowWhenOpaque()
    {
        using var clock = new MotionTestClockScope();
        var host = new SnackbarHost
        {
            SnackbarTemplate = new FuncDataTemplate<ISnackbarData>((_, _) => new Snackbar
            {
                Width = 120, Height = 48, Background = Brushes.Red,
                Shape = new Material3Expressive.Foundation.Rendering.CutCornerShape(12)
            })
        };
        var task = host.State.ShowSnackbarAsync("message", duration: SnackbarDuration.Indefinite,
            cancellationToken: TestContext.Current.CancellationToken);
        var window = DialogTests.Show(new Grid { Background = Brushes.White, Children = { host } });
        try
        {
            Advance(clock, window, 2);
            var layer = Layers(host).Single();
            Point LeftEdge() => layer.TranslatePoint(new Point(0, layer.Bounds.Height / 2), window)!.Value;
            // Exercise an edge that would be cut by rounding the clip to nearest.
            for (var i = 0; i < 10 && (layer.Opacity < .1 || LeftEdge().X % 1 <= .5); i++)
                Advance(clock, window, 1);
            var edge = LeftEdge();
            var x = (int)Math.Floor(edge.X);
            Assert.InRange(layer.Opacity, .1, .999);
            Assert.True(edge.X - x > .5, $"Left edge was {edge.X}");
            using (var frame = window.CaptureRenderedFrame()!)
            {
                Assert.Equal((255, 255, 255), RenderedPixels.PixelAt(frame, x - 1, (int)edge.Y));
                Assert.True(RenderedPixels.PixelAt(frame, x, (int)edge.Y).G < 255);
            }
            Advance(clock, window, 30);
            Assert.Equal(1, layer.Opacity);
            edge = LeftEdge();
            using (var frame = window.CaptureRenderedFrame()!)
                Assert.True(RenderedPixels.PixelAt(frame, (int)edge.X - 1, (int)edge.Y).G < 255);
            host.State.CurrentSnackbarData!.Dismiss();
            Assert.Equal(SnackbarResult.Dismissed, await task);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task AnimatedPresenterValuesPreserveLocalValuesUntilDetach()
    {
        using var clock = new MotionTestClockScope();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var host = Host();
        var request = host.State.ShowSnackbarAsync("message", duration: SnackbarDuration.Indefinite, cancellationToken: cancellation.Token);
        var root = new Grid { Children = { host } };
        var window = DialogTests.Show(root);
        try
        {
            Advance(clock, window, 3);
            var layer = Layers(host).Single();
            var alpha = layer.Opacity;
            var scale = layer.RenderTransform;
            var localTransform = new TranslateTransform(7, 9);
            layer.Opacity = .37;
            layer.RenderTransform = localTransform;
            Assert.True(layer.IsAnimating(Visual.OpacityProperty));
            Assert.True(layer.IsAnimating(Visual.RenderTransformProperty));
            Assert.Equal(alpha, layer.Opacity);
            Assert.Same(scale, layer.RenderTransform);
            Advance(clock, window, 3);
            Assert.NotEqual(alpha, layer.Opacity);
            Assert.IsType<ScaleTransform>(layer.RenderTransform);

            root.Children.Remove(host); Flush(window);
            Assert.False(layer.IsAnimating(Visual.OpacityProperty));
            Assert.False(layer.IsAnimating(Visual.RenderTransformProperty));
            Assert.Equal(.37, layer.Opacity);
            Assert.Same(localTransform, layer.RenderTransform);
            Assert.Equal(0, clock.PendingFrameCount);
            Assert.False(request.IsCompleted);
            root.Children.Add(host); Flush(window); Advance(clock, window, 30);
            Assert.NotSame(layer, Layers(host).Single());
            Assert.Equal(1, Layers(host).Single().Opacity);
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
            Advance(clock, window, 30);
            Assert.Empty(Layers(host));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task KeepsOutgoingDataUntilOpacityFinishes_WhileNextRequestEnters()
    {
        using var clock = new MotionTestClockScope();
        var host = Host();
        var first = host.State.ShowSnackbarAsync("first", duration: SnackbarDuration.Indefinite, cancellationToken: TestContext.Current.CancellationToken);
        var second = host.State.ShowSnackbarAsync("second", duration: SnackbarDuration.Indefinite, cancellationToken: TestContext.Current.CancellationToken);
        var window = DialogTests.Show(host);
        Advance(clock, window, 30);
        var old = Layers(host).Single();
        Assert.Equal(1, old.Opacity);
        host.State.CurrentSnackbarData!.PerformAction();
        Assert.Equal(SnackbarResult.ActionPerformed, await first);
        Flush(window);
        Assert.Single(Layers(host)); // State changed; presentation commits on the next frame.
        Advance(clock, window, 1);
        Assert.Equal(2, Layers(host).Length);
        Assert.Contains(Layers(host), p => ReferenceEquals(p, old));
        Assert.Equal(AutomationLiveSetting.Off, AutomationProperties.GetLiveSetting(old));
        var current = Layers(host).Single(p => !ReferenceEquals(p, old));
        Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(current));
        Advance(clock, window, 4);
        Assert.InRange(old.Opacity, 0.01, .99);
        Advance(clock, window, 30);
        Assert.Same(current, Layers(host).Single());
        host.State.CurrentSnackbarData!.Dismiss(); await second;
        Assert.Single(Layers(host));
        Advance(clock, window, 30);
        Assert.Empty(Layers(host));
        Assert.Equal(0, clock.PendingFrameCount);
        Assert.Null(window.MotionRoot.Diagnostics.LastError);
    }

    [AvaloniaFact]
    public async Task DetachCancelsHostWork_PreservesApplicationRequest_AndReattachResumesDisplay()
    {
        using var clock = new MotionTestClockScope();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var host = Host();
        var showing = host.State.ShowSnackbarAsync("message", duration: SnackbarDuration.Indefinite, cancellationToken: cancellation.Token);
        var data = host.State.CurrentSnackbarData;
        var root = new Grid { Children = { host } };
        var window = DialogTests.Show(root);
        Advance(clock, window, 3);
        root.Children.Remove(host); Flush(window);
        Assert.Equal(0, clock.PendingFrameCount);
        Assert.Same(data, host.State.CurrentSnackbarData);
        Assert.False(showing.IsCompleted);
        root.Children.Add(host); Flush(window); Advance(clock, window, 30);
        Assert.Single(Layers(host));
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => showing);
        Advance(clock, window, 30);
        Assert.Empty(Layers(host));
        Assert.Null(window.MotionRoot.Diagnostics.LastError);
    }

    [AvaloniaFact]
    public async Task StateAndTemplateReplacement_KeepOldExitAndUseNewData_AndAutomationDismisses()
    {
        using var clock = new MotionTestClockScope();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var host = Host();
        var oldState = host.State;
        var first = oldState.ShowSnackbarAsync("old", duration: SnackbarDuration.Indefinite, cancellationToken: cancellation.Token);
        var window = DialogTests.Show(host);
        Advance(clock, window, 30);
        var next = new SnackbarHostState();
        var second = next.ShowSnackbarAsync("new", duration: SnackbarDuration.Indefinite, cancellationToken: TestContext.Current.CancellationToken);
        host.State = next; Flush(window);
        Assert.Single(Layers(host));
        Advance(clock, window, 1);
        Assert.Equal(2, Layers(host).Length);
        Assert.False(first.IsCompleted);
        host.SnackbarTemplate = new FuncDataTemplate<ISnackbarData>((_, _) => new Border { Width = 96, Height = 24, Background = Brushes.Blue });
        Flush(window); Advance(clock, window, 30);
        var layer = Layers(host).Single();
        Assert.Equal(96, layer.Bounds.Width);
        var peer = ControlAutomationPeer.CreatePeerForElement(layer)!;
        Assert.Equal(AutomationControlType.Pane, peer.GetAutomationControlType());
        Assert.Equal(AutomationLiveSetting.Polite, peer.GetLiveSetting());
        Assert.IsAssignableFrom<IInvokeProvider>(peer).Invoke();
        Assert.Equal(SnackbarResult.Dismissed, await second);
        cancellation.Cancel(); await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        Advance(clock, window, 30);
        Assert.Null(window.MotionRoot.Diagnostics.LastError);
    }

    [AvaloniaTheory]
    [InlineData(SnackbarDuration.Short, 4000)]
    [InlineData(SnackbarDuration.Long, 10000)]
    public async Task TimeoutUsesDesktopDuration_AndDoesNotDependOnAnimationFrames(SnackbarDuration duration, int milliseconds)
    {
        using var clock = new MotionTestClockScope();
        var host = Host();
        var task = host.State.ShowSnackbarAsync("timed", "action", duration: duration, cancellationToken: TestContext.Current.CancellationToken);
        var start = System.Diagnostics.Stopwatch.StartNew();
        var window = DialogTests.Show(host);
        Assert.Equal(SnackbarResult.Dismissed, await task.WaitAsync(TimeSpan.FromMilliseconds(milliseconds + 3000), TestContext.Current.CancellationToken));
        Assert.True(start.Elapsed.TotalMilliseconds >= milliseconds - 100);
        Assert.Single(Layers(host)); // Exit still needs animation frames.
        Advance(clock, window, 30);
        Assert.Empty(Layers(host));
    }

    private static SnackbarHost Host() => new()
    {
        SnackbarTemplate = new FuncDataTemplate<ISnackbarData>((_, _) => new Border { Width = 80, Height = 24, Background = Brushes.Red })
    };
    private static SnackbarPresenter[] Layers(SnackbarHost host) => host.GetVisualDescendants().OfType<SnackbarPresenter>().ToArray();
    private static void Flush(Window window) { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
    private static void Advance(MotionTestClockScope clock, Window window, int frames)
    {
        for (var i = 0; i < frames; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
    }
}
