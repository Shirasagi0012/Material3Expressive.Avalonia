using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using ComposeAnimation.Runtime;
using ComposeAnimation.TestSupport;

namespace ComposeAnimation.Test;

public class FlightScenarioTest
{
    [Theory]
    [InlineData(FlightEndpointMode.Live, FlightEndpointMode.Live)]
    [InlineData(FlightEndpointMode.Snapshot, FlightEndpointMode.Live)]
    [InlineData(FlightEndpointMode.Live, FlightEndpointMode.Snapshot)]
    [InlineData(FlightEndpointMode.Snapshot, FlightEndpointMode.Snapshot)]
    public Task AllFourEndpointCombinationsWorkForwardAndReverseOnSameFlight(
        FlightEndpointMode modeA, FlightEndpointMode modeB) => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 400, Height = 300 };
        var a = new Border { Width = 60, Height = 60, Background = Brushes.Red };
        Canvas.SetLeft(a, 20);
        Canvas.SetTop(a, 30);
        var b = new Border { Width = 160, Height = 120, Background = Brushes.Blue };
        Canvas.SetLeft(b, 180);
        Canvas.SetTop(b, 120);
        host.Children.Add(a);
        host.Children.Add(b);

        using var win = FlightGeometryTest.CreateWindow(frames, host);
        using var flight = Flight.Create(host);

        var epA = modeA == FlightEndpointMode.Live ? Flight.Live(a) : Flight.Snapshot(a);
        var epB = modeB == FlightEndpointMode.Live ? Flight.Live(b) : Flight.Snapshot(b);

        var setupCalls = 0;
        flight.Connect(epA, epB, Shuttles.Create(_ =>
        {
            setupCalls++;
            return f =>
            {
                var rect = Flight.Lerp(f.A.Bounds, f.B.Bounds, f.Progress);
                f.A.Place(rect);
                f.B.Place(rect);
                f.A.Opacity = 1 - f.Progress;
                f.B.Opacity = f.Progress;
            };
        }));

        // Forward 0 -> 1.
        var fwd = flight.AnimateToAsync(1.0, TimeSpan.FromMilliseconds(200));
        frames.Pump(TimeSpan.FromMilliseconds(0));
        Assert.Equal(1, setupCalls);
        if (modeA == FlightEndpointMode.Snapshot) Assert.Equal(0.0, a.Opacity, 6);
        if (modeB == FlightEndpointMode.Snapshot) Assert.Equal(0.0, b.Opacity, 6);

        frames.Pump(TimeSpan.FromMilliseconds(100));
        Assert.Equal(0.5, flight.Progress, 3);
        if (modeA == FlightEndpointMode.Live)
        {
            Assert.Equal(0.5, a.Opacity, 3);
            FlightGeometryTest.AssertRectClose(new Rect(100, 75, 110, 90), FlightGeometryTest.VisualRectInHost(a, host));
        }

        frames.Pump(TimeSpan.FromMilliseconds(100));
        Assert.Equal(AnimationEndReason.Finished, await fwd);
        Assert.Equal(1.0, flight.Progress, 6);

        // Reverse 1 -> 0 on the exact same Flight; setup must not re-run.
        var rev = flight.AnimateToAsync(0.0, TimeSpan.FromMilliseconds(200));
        frames.Pump(TimeSpan.FromMilliseconds(0));
        frames.Pump(TimeSpan.FromMilliseconds(200));
        Assert.Equal(AnimationEndReason.Finished, await rev);
        Assert.Equal(0.0, flight.Progress, 6);
        Assert.Equal(1, setupCalls);
    });

    [Fact]
    public Task RecreatedFlightClosesFromTheCommittedEndpoint() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 400, Height = 300 };
        var a = new Border { Width = 60, Height = 60 };
        var b = new Border { Width = 160, Height = 120 };
        var plane = new Panel { Width = 400, Height = 300 };
        host.Children.AddRange([a, b, plane]);
        using var win = FlightGeometryTest.CreateWindow(frames, host);

        using (var opening = Flight.Create(host, plane))
        {
            Assert.Equal(0, opening.Progress);
            opening.Connect(Flight.Snapshot(a), b, Shuttles.Crossfade());
            var run = opening.AnimateToAsync(1, TimeSpan.FromMilliseconds(200));
            frames.Pump(TimeSpan.Zero);
            frames.Pump(TimeSpan.FromMilliseconds(200));
            Assert.Equal(AnimationEndReason.Finished, await run);
            Assert.Equal(1, opening.Progress);
        }
        Assert.Empty(plane.Children);

        var samples = new List<double>();
        using var closing = Flight.Create(host, initialProgress: 1, overlay: plane);
        closing.Connect(Flight.Snapshot(a), b, f =>
        {
            samples.Add(f.Progress);
            f.A.Opacity = 1 - f.Progress;
            f.B.Opacity = f.Progress;
        });
        var close = closing.AnimateToAsync(0, TimeSpan.FromMilliseconds(200));
        Assert.Equal(1, samples[0]);
        frames.Pump(TimeSpan.Zero);
        Assert.All(samples, progress => Assert.Equal(1, progress));
        Assert.Equal(1, b.Opacity);
        frames.Pump(TimeSpan.FromMilliseconds(100));
        Assert.Equal(0.5, samples[^1], 5);
        Assert.Equal(0.5, b.Opacity, 5);
        frames.Pump(TimeSpan.FromMilliseconds(100));
        Assert.Equal(AnimationEndReason.Finished, await close);
        Assert.Equal(0, samples[^1]);
        Assert.Equal(0, b.Opacity);
        closing.Dispose();
        Assert.Empty(plane.Children);
    });

    [Fact]
    public Task InitialProgressDrivesPreparationAndZeroDurationPlayback() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 400, Height = 300 };
        var a = new Border { Width = 60, Height = 60 };
        var b = new Border { Width = 160, Height = 120 };
        host.Children.AddRange([a, b]);
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        foreach (var invalid in new[] { double.NaN, double.NegativeInfinity, double.PositiveInfinity })
            Assert.Throws<ArgumentOutOfRangeException>(() => Flight.Create(host, invalid));

        using var flight = Flight.Create(host, initialProgress: 0.43);
        Assert.Equal(0.43, flight.Progress);
        var samples = new List<double>();
        flight.Connect(a, b, f => samples.Add(f.Progress));
        await flight.PrepareAsync();
        Assert.Equal(0.43, Assert.Single(samples));
        var run = flight.AnimateToAsync(0, TimeSpan.Zero);
        frames.Pump(TimeSpan.Zero);
        Assert.Equal(AnimationEndReason.Finished, await run);
        Assert.Equal(0, samples[^1]);
    });

    [Fact]
    public Task MiniPlayerMultiConnection1080FlipKeepsLiveChildAnimatingWhilePausedAtSeek() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 500, Height = 500 };

        // Sibling subtrees (surface, cover, title) for mini and full player.
        var miniSurface = new Border { Width = 300, Height = 64, Background = Brushes.DarkSlateGray };
        var fullSurface = new Border { Width = 420, Height = 420, Background = Brushes.MidnightBlue };
        var miniCover = new Border { Width = 48, Height = 48, Background = Brushes.OrangeRed };
        var eqBar = new Border { Width = 8, Height = 20, Background = Brushes.Lime };
        var fullCover = new Border { Width = 240, Height = 240, Background = Brushes.DeepSkyBlue, Child = eqBar };
        var miniTitle = new TextBlock { Text = "Track", Width = 140, Height = 20 };
        var fullTitle = new TextBlock { Text = "Track", Width = 260, Height = 32 };

        Canvas.SetLeft(miniSurface, 20); Canvas.SetTop(miniSurface, 410);
        Canvas.SetLeft(miniCover, 28); Canvas.SetTop(miniCover, 418);
        Canvas.SetLeft(miniTitle, 88); Canvas.SetTop(miniTitle, 430);
        Canvas.SetLeft(fullSurface, 40); Canvas.SetTop(fullSurface, 40);
        Canvas.SetLeft(fullCover, 130); Canvas.SetTop(fullCover, 70);
        Canvas.SetLeft(fullTitle, 120); Canvas.SetTop(fullTitle, 340);

        host.Children.Add(miniSurface);
        host.Children.Add(fullSurface);
        host.Children.Add(miniCover);
        host.Children.Add(fullCover);
        host.Children.Add(miniTitle);
        host.Children.Add(fullTitle);

        using var win = FlightGeometryTest.CreateWindow(frames, host, 500, 500);

        // Start an independent animation inside fullCover (simulating a live spectrum/equalizer).
        var eqScope = AnimationScope.CreateAttachment(eqBar, "Eq");
        var eqAnim = Animatable.Create(0.0);
        var eqRun = eqAnim.AnimateToAsync(eqScope, 1.0, new TweenSpec<double>(TimeSpan.FromMilliseconds(400), easing: ComposeEasings.Linear));

        var vinylSetupCount = 0;
        Border? vinylControl = null;
        string lastVisibleFace = "";

        using var flight = Flight.Create(host);
        flight.Connect(miniSurface, fullSurface, Shuttles.MoveB());
        flight.Connect(Flight.Snapshot(miniCover), fullCover, Shuttles.Create(ctx =>
        {
            vinylSetupCount++;
            vinylControl = new Border { Background = Brushes.Black };
            var record = ctx.AddOverlay(vinylControl, ctx.A.Bounds.Size);
            return f =>
            {
                var angle = 1080 * f.Progress;
                var phase = ((angle % 360) + 360) % 360;
                var back = phase >= 90 && phase < 270;
                var useA = angle < 540;
                var rect = Flight.Lerp(f.A.Bounds, f.B.Bounds, f.Progress);

                f.A.Opacity = !back && useA ? 1 : 0;
                f.B.Opacity = !back && !useA ? 1 : 0;
                record.Opacity = back ? 1 : 0;
                lastVisibleFace = back ? "Record" : (useA ? "A" : "B");

                FlightLayer face = back ? record : (useA ? f.A : f.B);
                var displayAngle = back ? angle - 180 : angle;
                var sx = rect.Width / face.Size.Width;
                var sy = rect.Height / face.Size.Height;
                face.Transform =
                    Matrix.CreateTranslation(-face.Size.Width / 2, -face.Size.Height / 2) *
                    Matrix.CreateScale(sx, sy) *
                    new Rotate3DTransform(0, displayAngle, 0, 0, 0, 0, 600).Value *
                    Matrix.CreateTranslation(rect.Center.X, rect.Center.Y);
            };
        }));
        flight.Connect(miniTitle, fullTitle, Shuttles.Crossfade());

        await flight.PrepareAsync();
        Assert.Equal(1, vinylSetupCount);
        Assert.Equal("A", lastVisibleFace);

        // 180 deg (t = 1/6) -> back face (Record).
        flight.Seek(1.0 / 6.0);
        Assert.Equal("Record", lastVisibleFace);
        Assert.Equal(1.0, vinylControl!.Opacity, 6);
        Assert.Equal(0.0, fullCover.Opacity, 6);

        // 360 deg (t = 2/6) -> still A (< 540).
        flight.Seek(2.0 / 6.0);
        Assert.Equal("A", lastVisibleFace);

        // 720 deg (t = 4/6) -> switched cleanly to B (> 540).
        flight.Seek(4.0 / 6.0);
        Assert.Equal("B", lastVisibleFace);
        Assert.Equal(1.0, fullCover.Opacity, 6);
        Assert.Equal(0.0, vinylControl.Opacity, 6);

        // Pause at 43% while independent eq animation keeps ticking cleanly!
        flight.Seek(0.43);
        frames.Pump(TimeSpan.FromMilliseconds(0));
        frames.Pump(TimeSpan.FromMilliseconds(200));
        Assert.Equal(0.5, eqAnim.Value, 3);
        Assert.Equal(0.43, flight.Progress, 6);
        Assert.Equal(1, vinylSetupCount);

        frames.Pump(TimeSpan.FromMilliseconds(200));
        Assert.Equal(AnimationEndReason.Finished, (await eqRun).EndReason);
        eqScope.Dispose();
    });

    [Fact]
    public Task LibraryDemoChoreographyControlsOriginalOpacityAndSupportsEscReversal() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 600, Height = 450 };

        var shelf = new StackPanel { Width = 200 };
        var jacket = new Border { Width = 100, Height = 100, Background = Brushes.Coral };
        shelf.Children.Add(jacket);
        var shelfScroll = new ScrollViewer { Width = 140, Height = 140, Content = shelf };
        Canvas.SetLeft(shelfScroll, 20);
        Canvas.SetTop(shelfScroll, 20);

        var scrim = new Border { Width = 600, Height = 450, Background = Brushes.Black, Opacity = 0 };
        var overview = new Border { Width = 200, Height = 300, Background = Brushes.DimGray };
        var spread = new Panel { Width = 420, Height = 300, Background = Brushes.WhiteSmoke };
        spread.Children.Add(overview);
        Canvas.SetLeft(spread, 90);
        Canvas.SetTop(spread, 75);

        host.Children.Add(shelfScroll);
        host.Children.Add(scrim);
        host.Children.Add(spread);

        using var win = FlightGeometryTest.CreateWindow(frames, host, 600, 450);
        using var flight = Flight.Create(host);

        flight.Alongside(ctx =>
        {
            var scrimOpacity = ctx.Opacity(scrim);
            var shelfMove = ctx.RelativeTransform(shelf);
            var overviewMove = ctx.RelativeTransform(overview);
            return t =>
            {
                shelfMove.Value = Matrix.CreateTranslation(-40 * t, 0);
                scrimOpacity.Value = 0.6 * t;
                var overviewSlide = Math.Clamp((t * 600 - 255) / 345.0, 0, 1);
                overviewMove.Value = Matrix.CreateTranslation(120 * (1 - overviewSlide), 0);
            };
        });
        Rect? jacketBounds = null;
        flight.Connect(Flight.Snapshot(jacket), spread, Shuttles.Create(ctx =>
        {
            return f =>
            {
                jacketBounds ??= ctx.MeasureBounds(jacket);
                Assert.Equal(jacketBounds.Value, ctx.MeasureBounds(jacket));
                var t = f.Progress;
                var ms = t * 600.0;
                var angle = 180.0 * Math.Clamp(t, 0, 1);
                var showBack = angle >= 90.0;

                var rect = Flight.Lerp(f.A.Bounds, f.B.Bounds, t);
                f.A.Opacity = showBack ? 0 : 1;
                f.B.Opacity = showBack ? 1 : 0;
                (showBack ? f.B : f.A).Place(rect);

                // 450-600 ms: original in-place jacket fades back in while snapshot stays hidden.
                if (ms >= 450)
                    f.A.OriginalOpacity = Math.Clamp((ms - 450) / 150.0, 0, 1);
            };
        }));

        await flight.PrepareAsync();

        // At t = 0: original jacket is hidden (0), spread hidden (0), scrim 0.
        Assert.Equal(0.0, jacket.Opacity, 6);
        Assert.Equal(0.0, spread.Opacity, 6);
        Assert.Equal(0.0, scrim.Opacity, 6);

        // At t = 0.6 (360 ms): past 90 deg -> spread visible, overview mid-slide, original jacket still 0.
        flight.Seek(0.6);
        Assert.Equal(1.0, spread.Opacity, 6);
        Assert.Equal(0.0, jacket.Opacity, 6);
        Assert.Equal(0.36, scrim.Opacity, 3);
        Assert.Equal(-24, shelf.RenderTransform!.Value.M31, 6);
        Assert.NotEqual(Matrix.Identity, ((MatrixTransform)overview.RenderTransform!).Matrix);
        flight.RefreshBounds();

        // At t = 0.9 (540 ms): original jacket fades in to 0.6 independently of the bitmap.
        flight.Seek(0.9);
        Assert.Equal(0.6, jacket.Opacity, 3);

        // Mid-flight Esc reversal back to 0: original jacket must return cleanly to 0 (no conflict/leak)!
        var reverse = flight.AnimateToAsync(0.0, TimeSpan.FromMilliseconds(420));
        frames.Pump(TimeSpan.FromMilliseconds(0));
        frames.Pump(TimeSpan.FromMilliseconds(420));
        Assert.Equal(AnimationEndReason.Finished, await reverse);
        Assert.Equal(0.0, jacket.Opacity, 6);
        Assert.Equal(0.0, spread.Opacity, 6);
        Assert.Equal(0.0, scrim.Opacity, 6);
    });

    [Fact]
    public Task OverlayLayerLayoutTriggersRealRelayoutWithoutMatrixStretch() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 400, Height = 300 };
        var a = new Border { Width = 80, Height = 40 };
        var b = new Border { Width = 240, Height = 120 };
        Canvas.SetLeft(a, 10); Canvas.SetTop(a, 20);
        Canvas.SetLeft(b, 100); Canvas.SetTop(b, 140);
        host.Children.Add(a);
        host.Children.Add(b);

        using var win = FlightGeometryTest.CreateWindow(frames, host);
        var shuttleControl = new Border { Background = Brushes.CadetBlue };

        using var flight = Flight.Create(host);
        flight.Connect(a, b, Shuttles.Create(ctx =>
        {
            var overlay = ctx.AddOverlay(shuttleControl, ctx.A.Bounds.Size);
            return f =>
            {
                f.A.Opacity = 0;
                f.B.Opacity = 0;
                overlay.Layout(Flight.Lerp(f.A.Bounds, f.B.Bounds, f.Progress));
            };
        }));

        await flight.PrepareAsync();
        flight.Seek(0.5);
        win.UpdateLayout();

        // Mid rect is (55, 80, 160, 80): arranged size is genuinely 160x80 and transform has unit scale (1, 1)!
        Assert.Equal(new Size(160, 80), shuttleControl.Bounds.Size);
        var rt = ((MatrixTransform)shuttleControl.RenderTransform!).Matrix;
        Assert.Equal(1.0, rt.M11, 4);
        Assert.Equal(1.0, rt.M22, 4);
        FlightGeometryTest.AssertRectClose(new Rect(55, 80, 160, 80), FlightGeometryTest.VisualRectInHost(shuttleControl, host));
    });

    [Fact]
    public Task LocalSpringCanOvershootWhileOtherTracksShareLinearTime() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 400, Height = 300 };
        var a = new Border { Width = 60, Height = 60 };
        var b = new Border { Width = 120, Height = 120 };
        var titleA = new Border { Width = 20, Height = 20 };
        var titleB = new Border { Width = 20, Height = 20 };
        var scrim = new Border { Width = 400, Height = 300 };
        Canvas.SetLeft(b, 200);
        host.Children.AddRange([a, b, titleA, titleB, scrim]);
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        using var flight = Flight.Create(host);

        var maxX = 0.0;
        flight.Connect(a, b, Shuttles.Create(_ =>
        {
            var spring = new TargetBasedAnimation<double>(
                new SpringSpec<double>(dampingRatio: 0.4, stiffness: 300), new DoubleConverter(), 0, 1);
            return f =>
            {
                Assert.Equal(flight.Progress, f.Progress);
                var movement = spring.GetValue(spring.Duration * f.Progress);
                f.A.Place(Flight.Lerp(f.A.Bounds, f.B.Bounds, movement));
                f.A.Opacity = 1 - movement;
                f.B.Opacity = movement;
            };
        }));
        flight.Connect(titleA, titleB, Shuttles.Crossfade(ComposeEasings.FastOutSlowIn));
        flight.Alongside(ctx =>
        {
            var dim = ctx.Opacity(scrim);
            return p => dim.Value = 0.5 * p;
        });

        var run = flight.AnimateToAsync(1, TimeSpan.FromMilliseconds(600));
        frames.Pump(TimeSpan.Zero);
        for (var i = 1; i <= 30; i++)
        {
            frames.Pump(TimeSpan.FromMilliseconds(20));
            var time = i / 30.0;
            Assert.Equal(time, flight.Progress, 6);
            Assert.Equal(0.5 * time, scrim.Opacity, 6);
            Assert.Equal(ComposeEasings.FastOutSlowIn.Ease(time), titleB.Opacity, 6);
            Assert.InRange(a.Opacity, 0, 1);
            Assert.InRange(b.Opacity, 0, 1);
            maxX = Math.Max(maxX, FlightGeometryTest.VisualRectInHost(a, host).X);
        }

        Assert.Equal(AnimationEndReason.Finished, await run);
        Assert.True(maxX > 210, $"Expected spring overshoot past x=210, got {maxX}.");
        Assert.Equal(1, flight.Progress);
        Assert.Equal(200, FlightGeometryTest.VisualRectInHost(a, host).X, 6);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task BuiltInMoveEasesOnlyTheMovingLayer(bool moveA) => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 400, Height = 300 };
        var a = new Border { Width = 40, Height = 40 };
        var b = new Border { Width = 40, Height = 40 };
        Canvas.SetLeft(b, 200);
        host.Children.AddRange([a, b]);
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        using var flight = Flight.Create(host);
        IEasing ease = ComposeEasings.FastOutLinearIn;
        flight.Connect(a, b, moveA ? Shuttles.MoveA(ease) : Shuttles.MoveB(ease));
        await flight.PrepareAsync();
        flight.Seek(0.5);
        Assert.Equal(0.5, flight.Progress);
        Assert.Equal(0, (moveA ? b : a).Opacity);
        Assert.Equal(200 * ease.Ease(0.5), FlightGeometryTest.VisualRectInHost(moveA ? a : b, host).X, 6);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task BuiltInMoveMapsDelayAndTravelOntoTheTimelineInBothDirections(bool moveA) => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 400, Height = 300 };
        var a = new Border { Width = 40, Height = 40 };
        var b = new Border { Width = 40, Height = 40 };
        Canvas.SetLeft(b, 200);
        host.Children.AddRange([a, b]);
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        using var flight = Flight.Create(host);
        IFiniteAnimationSpec<double> spec = new TweenSpec<double>(
            TimeSpan.FromMilliseconds(100), delay: TimeSpan.FromMilliseconds(100), easing: ComposeEasings.Linear);
        flight.Connect(a, b, moveA ? Shuttles.MoveA(spec) : Shuttles.MoveB(spec));
        await flight.PrepareAsync();

        var moving = moveA ? a : b;
        foreach (var (progress, x) in new[] { (0.25, 0), (0.75, 100), (1.0, 200), (0.75, 100), (0.5, 0) })
        {
            flight.Seek(progress);
            Assert.Equal(progress, flight.Progress);
            Assert.Equal(0, (moveA ? b : a).Opacity);
            Assert.Equal(x, FlightGeometryTest.VisualRectInHost(moving, host).X, 6);
        }
    });

    [Fact]
    public Task BuiltInSpringCrossfadeOvershootsBothLayersButClampsOpacity() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 400, Height = 300 };
        var a = new Border { Width = 40, Height = 40 };
        var b = new Border { Width = 40, Height = 40 };
        Canvas.SetLeft(b, 200);
        host.Children.AddRange([a, b]);
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        using var flight = Flight.Create(host);
        flight.Connect(a, b, Shuttles.Crossfade(new SpringSpec<double>(dampingRatio: 0.4, stiffness: 300)));
        await flight.PrepareAsync();

        var maxX = 0.0;
        for (var i = 0; i <= 30; i++)
        {
            flight.Seek(i / 30.0);
            var x = FlightGeometryTest.VisualRectInHost(a, host).X;
            Assert.Equal(x, FlightGeometryTest.VisualRectInHost(b, host).X, 6);
            Assert.Equal(Math.Clamp(x / 200, 0, 1), b.Opacity, 6);
            Assert.Equal(1 - b.Opacity, a.Opacity, 6);
            maxX = Math.Max(x, maxX);
        }

        Assert.True(maxX > 210, $"Expected spring overshoot past x=210, got {maxX}.");
        Assert.Equal(200, FlightGeometryTest.VisualRectInHost(b, host).X, 6);
        flight.Seek(0);
        Assert.Equal(1, a.Opacity);
        Assert.Equal(0, b.Opacity);
    });

    [Fact]
    public Task SingleControlMorphViaEndpointPropertyPreservesTargetBoundsAndRestoresOnDispose() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 400, Height = 320 };

        var mini = new Border
        {
            Width = 300,
            Height = 60,
            CornerRadius = new CornerRadius(12),
            Background = new SolidColorBrush(Color.FromRgb(40, 60, 80)),
        };
        Canvas.SetLeft(mini, 50);
        Canvas.SetTop(mini, 240);

        var fullOriginalBg = new SolidColorBrush(Color.FromRgb(20, 40, 100));
        var full = new Border
        {
            Width = 300,
            Height = 260,
            CornerRadius = new CornerRadius(24),
            Background = fullOriginalBg,
        };
        Canvas.SetLeft(full, 50);
        Canvas.SetTop(full, 20);

        host.Children.Add(full);
        host.Children.Add(mini);

        using var win = FlightGeometryTest.CreateWindow(frames, host, 400, 320);

        using (var flight = Flight.Create(host))
        {
            Rect observedB = default;
            flight.Connect(mini, full, Shuttles.Create(ctx =>
            {
                Assert.Throws<InvalidOperationException>(() => ctx.B.Property(Visual.OpacityProperty));
                Assert.Throws<InvalidOperationException>(() => ctx.B.Property(Visual.RenderTransformProperty));

                var w = ctx.B.Property(Avalonia.Layout.Layoutable.WidthProperty);
                var h = ctx.B.Property(Avalonia.Layout.Layoutable.HeightProperty);
                var r = ctx.B.Property(Border.CornerRadiusProperty);
                var bg = ctx.B.Property(Border.BackgroundProperty);
                var liveBg = new SolidColorBrush(Colors.Black);

                return f =>
                {
                    observedB = f.B.Bounds;
                    var rect = Flight.Lerp(f.A.Bounds, f.B.Bounds, f.Progress);
                    f.A.Opacity = 0;
                    f.B.Opacity = 1;
                    f.B.Transform = Matrix.CreateTranslation(rect.X, rect.Y);

                    w.Value = rect.Width;
                    h.Value = rect.Height;
                    r.Value = new CornerRadius(12 + 12 * f.Progress);
                    liveBg.Color = Color.FromRgb(
                        (byte)(40 - 20 * f.Progress),
                        (byte)(60 - 20 * f.Progress),
                        (byte)(80 + 20 * f.Progress));
                    bg.Value = liveBg;
                };
            }));

            await flight.PrepareAsync();
            win.UpdateLayout();

            // At t = 0: full has shrunk to mini's real size (300x60) & radius (12), yet f.B.Bounds stays 260!
            Assert.Equal(60, full.Height, 4);
            Assert.Equal(new CornerRadius(12), full.CornerRadius);
            FlightGeometryTest.AssertRectClose(new Rect(50, 20, 300, 260), observedB);

            // Seek to 0.5 after layout update: resting f.B.Bounds must NOT have been corrupted by full.Height = 60!
            flight.Seek(0.5);
            win.UpdateLayout();
            FlightGeometryTest.AssertRectClose(new Rect(50, 20, 300, 260), observedB);
            Assert.Equal(160, full.Height, 4);
            Assert.Equal(new CornerRadius(18), full.CornerRadius);
            Assert.Equal(Color.FromRgb(30, 50, 90), ((ISolidColorBrush)full.Background!).Color);
            // Unit scale (no vertical squashing of border/corners).
            var rt = ((MatrixTransform)full.RenderTransform!).Matrix;
            Assert.Equal(1.0, rt.M11, 4);
            Assert.Equal(1.0, rt.M22, 4);
            FlightGeometryTest.AssertRectClose(new Rect(50, 130, 300, 160), FlightGeometryTest.VisualRectInHost(full, host));
        }

        // After Dispose: all Animation-priority StyledProperty bindings restore original XAML values (Decision 22).
        Assert.Equal(260, full.Height, 4);
        Assert.Equal(new CornerRadius(24), full.CornerRadius);
        Assert.Same(fullOriginalBg, full.Background);
    });
}
