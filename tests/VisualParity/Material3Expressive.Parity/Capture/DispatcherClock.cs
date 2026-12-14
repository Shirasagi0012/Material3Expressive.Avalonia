using System.Runtime.CompilerServices;
using Avalonia.Controls.Platform;
using Avalonia.Threading;
using ComposeAnimation.TestSupport;

namespace Material3Expressive.Parity;

// Keep the headless loop, native DispatcherTimer queue and tick callbacks. Only
// the millisecond clock and the OS wake-up deadline come from the scenario.
internal sealed class DispatcherClock : IControlledDispatcherImpl, IDispatcherImplWithExplicitBackgroundProcessing, IDisposable
{
    readonly Dispatcher dispatcher = Dispatcher.UIThread;
    readonly ManagedDispatcherImpl loop;
    readonly ManualTimeProvider time;
    DispatcherTimer[] renderTimers = [];
    long? due;

    internal DispatcherClock(ManualTimeProvider time)
    {
        dispatcher.VerifyAccess();
        this.time = time;
        loop = dispatcher.PlatformImpl as ManagedDispatcherImpl ??
            throw new NotSupportedException("Expected one headless dispatcher clock per UI thread.");
        loop.UpdateTimer(null);
        Replace(dispatcher, this);
    }

    internal void PauseAutomaticRendering()
    {
        // Mount may replace the content without showing a second window.
        if (renderTimers.Length != 0) return;
        // ForceRenderTimerTick remains the only source of draws. Never let
        // advancing a delay or copying a framebuffer synthesize a render tick.
        renderTimers = Timers(null).Where(t => Equals(t.Tag, "HeadlessRenderTimer")).ToArray();
        if (renderTimers.Length == 0)
            throw new NotSupportedException("Review the automatic headless render timer before capturing.");
        foreach (var timer in renderTimers) timer.Stop();
    }

    public long Now => time.Elapsed.Ticks / TimeSpan.TicksPerMillisecond;
    public void UpdateTimer(long? dueTimeInMs) => due = dueTimeInMs;
    public event Action? Timer;
    internal void Pump()
    {
        if (due <= Now) Timer?.Invoke();
    }

    public bool CurrentThreadIsLoopThread => loop.CurrentThreadIsLoopThread;
    public bool CanQueryPendingInput => loop.CanQueryPendingInput;
    public bool HasPendingInput => loop.HasPendingInput;
    public void RunLoop(CancellationToken token) => loop.RunLoop(token);
    public void Signal() => loop.Signal();
    public event Action? Signaled { add => loop.Signaled += value; remove => loop.Signaled -= value; }
    IDispatcherImplWithExplicitBackgroundProcessing Background => loop;
    public void RequestBackgroundProcessing() => Background.RequestBackgroundProcessing();
    public event Action? ReadyForBackgroundProcessing
    {
        add => Background.ReadyForBackgroundProcessing += value;
        remove => Background.ReadyForBackgroundProcessing -= value;
    }

    public void Dispose()
    {
        dispatcher.VerifyAccess();
        Replace(dispatcher, loop);
        foreach (var timer in renderTimers) timer.Start();
    }

    // Pinned Avalonia 12.1.5 rebases outstanding deadlines, restores signaling
    // and transfers event subscriptions in ReplaceImplementation.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ReplaceImplementation")]
    static extern void Replace(Dispatcher dispatcher, IDispatcherImpl implementation);

    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "SnapshotTimersForUnitTests")]
    static extern List<DispatcherTimer> Timers(Dispatcher? dispatcher);
}
