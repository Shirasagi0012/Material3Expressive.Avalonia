using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.Rendering.Composition;
using Avalonia.Rendering.Composition.Transport;
using System.Reflection;
using ComposeAnimation.TestSupport;
using MaterialSymbols.Avalonia;
using MaterialTypography.Roboto;
using Material3Expressive.Styles;
using Material3Expressive.TestSupport;

namespace Material3Expressive.Parity;

public sealed class AvaloniaHost : IAsyncDisposable
{
    public const int RenderScale = 4;
    static readonly FieldInfo NextCommit = CompositionBatchField("_nextCommit");
    static readonly FieldInfo PendingBatch = CompositionBatchField("_pendingBatch");
    static readonly Type HeadlessWindowType = typeof(AvaloniaHeadlessPlatform).Assembly.GetType("Avalonia.Headless.HeadlessWindowImpl", throwOnError: true)!;
    static readonly FieldInfo Framebuffer = HeadlessField("_lastRenderedFrame", typeof(WriteableBitmap));
    static readonly FieldInfo FramebufferSync = HeadlessField("_sync", typeof(object));
    readonly CaptureWriter writer;
    readonly ManualFrameSource clock = new(Dispatcher.UIThread.VerifyAccess);
    readonly ManualTimeProvider? delayTime;
    readonly DispatcherClock? dispatcherClock;
    readonly HeadlessMouseInput mouseInput;
    HeadlessTouchInput? touchInput;
    public AnimationTestWindow Window { get; }
    public long TimeUs { get; private set; } = -2000;
    bool hasFrame;
    public long? FrameTimeUs => hasFrame ? (clock.Now.Ticks - 10_000_000) / 10 : null;

    const long FrameIntervalUs = 16_000;
    internal long NextGridFrameUs => (Math.Max(0, TimeUs) / FrameIntervalUs + 1) * FrameIntervalUs;

    // The grid starts at zero. Event frames between ticks do not shift it, and an explicit
    // AdvanceTo can skip ticks intentionally (for example, while waiting for a deadline).
    internal void AdvanceWithFrames(long timeUs)
    {
        for (var tick = NextGridFrameUs; tick <= timeUs; tick += FrameIntervalUs)
            Frame(tick);
        AdvanceTo(timeUs);
    }

    public void AdvanceTo(long timeUs)
    {
        if (timeUs < TimeUs) throw new InvalidOperationException("Time cannot move backwards.");
        TimeUs = timeUs;
        AdvanceDelays(timeUs);
        writer.Record(timeUs, "advance", delayTime is null
            ? "logical event time only; no animation frame; framework delay timers are not virtualized"
            : dispatcherClock is null ? "logical event time and coroutine delay scheduler (1ms); no animation frame"
            : "logical event time, coroutine delays and DispatcherTimer (1ms); no animation frame");
    }

    public AvaloniaHost(CaptureWriter writer, int width = 240, int height = 160, ManualTimeProvider? delayTime = null,
        bool useDispatcherClock = false)
    {
        this.writer = writer;
        if (useDispatcherClock) delayTime ??= new ManualTimeProvider(Dispatcher.UIThread.VerifyAccess);
        this.delayTime = delayTime;
        Window = new(clock, delayTime ?? TimeProvider.System) { Width = width, Height = height, Background = Brushes.White, RequestedThemeVariant = ThemeVariant.Light };
        mouseInput = new(Window);
        Window.Styles.Add(new MaterialTheme());
        Window.AnimationRoot.DurationScale = 1;
        Window.AnimationRoot.AnimationFailed += (_, e) => writer.Errors.Add($"{e.OperationLabel}: {e.Exception}");
        if (useDispatcherClock)
        {
            if (Window.PlatformImpl?.GetType() != HeadlessWindowType)
                throw new NotSupportedException("The scenario dispatcher clock is only available on Avalonia.Headless.");
            dispatcherClock = new DispatcherClock(delayTime!);
        }
    }

    /// <summary>Mount in-window popups in the real Window layer manager.
    /// Registration and background binding are inputs to the captured host.</summary>
    public void UsePopupLayer(bool registerPresenter = true, bool bindBackground = false)
    {
        Window.Template = new FuncControlTemplate<Window>((owner, names) =>
        {
            var presenter = new ContentPresenter();
            presenter.Bind(ContentPresenter.ContentProperty, owner.GetObservable(ContentControl.ContentProperty));
            if (registerPresenter)
            {
                presenter.Name = "PART_ContentPresenter";
                names.Register(presenter.Name, presenter);
            }
            if (bindBackground)
                presenter.Bind(ContentPresenter.BackgroundProperty, owner.GetObservable(TemplatedControl.BackgroundProperty));
            var layers = new VisualLayerManager { Name = "PART_VisualLayerManager", Child = presenter };
            names.Register(layers.Name, layers);
            return layers;
        });
    }

    public void Mount(Control content)
    {
        Window.Content = content;
        Window.SetRenderScaling(RenderScale);
        Window.Show();
        dispatcherClock?.PauseAutomaticRendering();
        if (Window.RenderScaling != RenderScale) throw new NotSupportedException("Headless render scale was not applied.");
        Draw();
        writer.Record(TimeUs, "mount", $"{Window.Width}x{Window.Height} DIP; density={RenderScale}; no animation frame");
    }

    public void Frame(long timeUs)
    {
        if (timeUs < TimeUs) throw new InvalidOperationException("Clock cannot move backwards.");
        TimeUs = timeUs;
        AdvanceDelays(timeUs);
        clock.SendFrame(TimeSpan.FromTicks(checked(10_000_000 + timeUs * 10)));
        hasFrame = true;
        writer.Record(timeUs, "frame", "origin=1000000us; one waiter batch", new { frameTimeUs = FrameTimeUs, originUs = 1_000_000 });
        Draw();
    }

    void AdvanceDelays(long timeUs)
    {
        if (delayTime is null) return;
        var target = TimeSpan.FromMilliseconds(Math.Max(timeUs, 0) / 1000);
        // Like Compose's scheduler, resume delay continuations before sending the frame.
        // Pump at integer milliseconds so a continuation that starts another delay anchors
        // to its due time even when the observation skips a large interval. No render/frame.
        while (delayTime.Elapsed < target)
        {
            delayTime.AdvanceBy(TimeSpan.FromTicks(Math.Min(TimeSpan.TicksPerMillisecond, (target - delayTime.Elapsed).Ticks)));
            dispatcherClock?.Pump();
            Dispatcher.UIThread.RunJobs();
        }
    }

    public void Draw()
    {
        Dispatcher.UIThread.VerifyAccess();
        var compositor = ElementComposition.GetElementVisual(Window)?.Compositor
            ?? throw new InvalidOperationException("Mount the window before drawing.");
        for (var turn = 0; turn < 20; turn++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            // Processing a completed batch can submit another one without leaving a dispatcher job.
            // Do not read the previous bitmap while that new batch is still awaiting a render tick.
            if (!Dispatcher.UIThread.HasJobsWithPriority(DispatcherPriority.SystemIdle)
                && !HasPendingCompositionWork(compositor))
            {
                writer.Record(TimeUs, "draw", "dispatcher/layout/render; no animation frame");
                return;
            }
        }

        throw new TimeoutException("Dispatcher/composition work did not finish within 20 render turns.");
    }

    static bool HasPendingCompositionWork(Compositor compositor)
    {
        if (NextCommit.GetValue(compositor) is not null) return true;
        if (PendingBatch.GetValue(compositor) is not CompositionBatch batch) return false;
        if (!batch.Rendered.IsCompleted) return true;
        batch.Rendered.GetAwaiter().GetResult();
        return false;
    }

    static FieldInfo CompositionBatchField(string name)
    {
        // Avalonia 12.1.2 has no public, read-only pending-work query. RequestCommit would create
        // new work just to check for it. Keep this version-sensitive inspection local to the host.
        // This assumes ParityAppBuilder's UI-thread renderer: ForceRenderTimerTick returns after
        // rendering, even though Avalonia clears _pendingBatch as soon as it is Processed.
        var field = typeof(Compositor).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        if (field?.FieldType != typeof(CompositionBatch))
            throw new NotSupportedException($"Avalonia {typeof(Compositor).Assembly.GetName().Version}: " +
                $"expected Compositor.{name} to be a CompositionBatch; review the parity render barrier.");
        return field;
    }

    // Match ComposeHost's scene origin. A raw injection must not introduce a
    // dispatcher drain between events that the scenario groups in one mutation.
    ulong PointerTimeMs => checked((ulong)(1000 + Math.Max(0, TimeUs) / 1000));
    public void SendTouch(RawPointerEventType type, Point position, long pointerId = 1) =>
        (touchInput ??= new(Window)).Send(PointerTimeMs, type, position, pointerId);
    public void SendWheel(Point position, Vector delta) => mouseInput.Wheel(PointerTimeMs, position, delta);
    public void SendMouse(string operation, Point position) => mouseInput.Send(PointerTimeMs, operation, position);

    public void Input(string operation, Point position) => Input(operation, position, touch: false);

    public void Input(string operation, Point position, bool touch)
    {
        var pointerTimeMs = PointerTimeMs;
        if (touch)
            SendTouch(operation switch
            {
                "down" => RawPointerEventType.TouchBegin,
                "move" => RawPointerEventType.TouchUpdate,
                "up" => RawPointerEventType.TouchEnd,
                _ => throw new ArgumentOutOfRangeException(nameof(operation))
            }, position);
        else
            SendMouse(operation, position);
        Dispatcher.UIThread.RunJobs();

        var prefix = touch ? "touch " : "";
        writer.Record(TimeUs, "input", $"{prefix}{operation} ({position.X},{position.Y})",
            new
            {
                action = operation, x = position.X, y = position.Y, unit = "dip", space = "scene",
                pointerType = touch ? "touch" : "mouse", pointerTimeMs,
                button = touch || operation == "move" ? null : "primary"
            });
    }

    public Sample Snapshot(string id, string stage, ProbePoint[] points, bool image = true)
    {
        RasterObservation[] rasters = [];
        if (image || writer.ExtraImages)
        {
            var path = $"images/{id}.png";
            Directory.CreateDirectory(Path.Combine(writer.Output, "images"));
            using var bitmap = CopyLastRenderedFrame();
            using (var stream = File.Create(PixelData.ImagePath(writer.Output, path))) bitmap.Save(stream, PngBitmapEncoderOptions.Default);
            rasters = [PixelData.FromPng(writer.Output, "full", path)];
            writer.Record(TimeUs, "capture", "passive framebuffer copy preserving alpha format; no draw/frame");
        }

        return new(id, TimeUs, stage, points, rasters, FrameTimeUs,
        [
            new("full", rasters.Length != 0 ? "captured" : "notRequested",
                rasters.Length != 0 ? null : "Case requested a measurement-only sample.")
        ]);
    }

    WriteableBitmap CopyLastRenderedFrame()
    {
        Dispatcher.UIThread.VerifyAccess();
        var platform = Window.PlatformImpl;
        if (platform is null || platform.GetType() != HeadlessWindowType)
            throw new NotSupportedException("Parity capture requires the verified Avalonia headless framebuffer.");
        // Headless 12.1.5 GetLastRenderedFrame labels its premultiplied buffer Opaque.
        // Copy the same completed frame under its original lock, preserving actual metadata.
        // No pixels are inferred or changed and no render/animation work is requested here.
        lock (FramebufferSync.GetValue(platform) ?? throw new IOException("No framebuffer lock."))
        {
            if (Framebuffer.GetValue(platform) is not WriteableBitmap source)
                throw new IOException("No rendered frame.");
            using var buffer = source.Lock();
            return new WriteableBitmap(buffer.Format, buffer.AlphaFormat, buffer.Address,
                buffer.Size, buffer.Dpi, buffer.RowBytes);
        }
    }

    static FieldInfo HeadlessField(string name, Type expectedType)
    {
        var field = HeadlessWindowType.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        if (field?.FieldType != expectedType)
            throw new NotSupportedException($"Avalonia.Headless {HeadlessWindowType.Assembly.GetName().Version}: " +
                $"expected {name} to be {expectedType.Name}; review the parity framebuffer copy.");
        return field;
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            dispatcherClock?.Dispose();
            touchInput?.Dispose();
            Window.Close();
            await Window.AnimationRoot.Diagnostics.EndAsync().WaitAsync(TimeSpan.FromSeconds(5));
            if (!Window.AnimationRoot.Diagnostics.IsEnding || Window.AnimationRoot.Diagnostics.ActiveTaskCount != 0
                                               || Window.AnimationRoot.Diagnostics.ActiveChildCount != 0 ||
                                               Window.AnimationRoot.Diagnostics.PendingAnimationCount != 0)
                writer.Errors.Add("Animation root retained work after close.");
        }
        finally
        {
            clock.Dispose();
            writer.Record(TimeUs, "dispose", "window and animation root");
        }
    }
}
