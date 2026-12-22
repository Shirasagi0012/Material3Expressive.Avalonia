using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using ComposeAnimation.Runtime;
using ComposeAnimation.TestSupport;

namespace ComposeAnimation.Test;

public class FlightLifecycleTest
{
    [Fact]
    public Task DisposeRestoresUnderlyingStyleBindingAndLocalValues_Decision22() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 400, Height = 300 };

        // A has a local Opacity & RenderTransform; B has a styled Opacity and a bound corner radius.
        var initialTransformA = new TranslateTransform(5, 7);
        var initialOriginA = new RelativePoint(0.25, 0.75, RelativeUnit.Relative);
        var a = new Border
        {
            Width = 80,
            Height = 80,
            Opacity = 0.85,
            RenderTransform = initialTransformA,
            RenderTransformOrigin = initialOriginA,
        };
        Canvas.SetLeft(a, 10);
        Canvas.SetTop(a, 20);

        var b = new Border { Width = 100, Height = 100 };
        b.Styles.Add(new Style(x => x.OfType<Border>()) { Setters = { new Setter(Visual.OpacityProperty, 0.7) } });
        Canvas.SetLeft(b, 200);
        Canvas.SetTop(b, 120);

        var aux = new Border { Width = 50, Height = 50 };
        var opacitySource = new AnimationSampleObservable<double>(0.65);
        using var opacityBinding = aux.Bind(Visual.OpacityProperty, opacitySource, BindingPriority.LocalValue);
        var radiusSource = new AnimationSampleObservable<CornerRadius>(new CornerRadius(6));
        using var radiusBinding = b.Bind(Border.CornerRadiusProperty, radiusSource, BindingPriority.LocalValue);
        Canvas.SetLeft(aux, 120);
        Canvas.SetTop(aux, 10);

        host.Children.Add(a);
        host.Children.Add(b);
        host.Children.Add(aux);

        using var win = FlightGeometryTest.CreateWindow(frames, host);
        var flight = Flight.Create(host);
        flight.Connect(a, b, Shuttles.Create(ctx =>
        {
            var radius = ctx.B.Property(Border.CornerRadiusProperty);
            return f =>
            {
                f.A.Place(Flight.Lerp(f.A.Bounds, f.B.Bounds, f.Progress));
                f.A.Opacity = 0.3;
                f.B.Opacity = 0.2;
                radius.Value = new CornerRadius(10);
            };
        }));
        flight.Alongside(ctx =>
        {
            var move = ctx.RelativeTransform(aux);
            var opacity = ctx.Opacity(aux);
            return t =>
            {
                move.Value = Matrix.CreateTranslation(50 * t, 0);
                opacity.Value = 1 - t;
            };
        });

        await flight.PrepareAsync();
        flight.Seek(0.5);

        Assert.Equal(0.3, a.Opacity, 6);
        Assert.Equal(0.2, b.Opacity, 6);
        Assert.Equal(new CornerRadius(10), b.CornerRadius);
        Assert.NotSame(initialTransformA, a.RenderTransform);

        // Underlying binding changes while Flight holds Animation priority; Dispose must expose the updated value.
        radiusSource.Publish(new CornerRadius(15));
        opacitySource.Publish(0.78);
        Assert.Equal(0.5, aux.Opacity);
        Assert.Equal(Matrix.CreateTranslation(25, 0), aux.RenderTransform!.Value);
        Assert.Equal(new CornerRadius(10), b.CornerRadius);

        flight.Dispose();
        flight.Dispose(); // Idempotent dispose.

        Assert.Equal(0.85, a.Opacity, 6);
        Assert.Same(initialTransformA, a.RenderTransform);
        Assert.Equal(initialOriginA, a.RenderTransformOrigin);
        Assert.Equal(0.7, b.Opacity, 6);
        Assert.Equal(new CornerRadius(15), b.CornerRadius);
        Assert.Equal(0.78, aux.Opacity);
        Assert.Null(aux.RenderTransform);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task OriginalOpacityTracksOnlyTheOriginalControl(bool snapshotAtA) => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var (host, a, b) = CreatePair();
        var plane = new Panel { Width = 400, Height = 300 };
        host.Children.Add(plane);
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        var source = new AnimationSampleObservable<double>(1);
        using var binding = a.Bind(Visual.OpacityProperty, source, BindingPriority.LocalValue);
        using var flight = Flight.Create(host, plane);
        void Sample(FlightFrame f)
        {
            var snapshot = snapshotAtA ? f.A : f.B;
            var live = snapshotAtA ? f.B : f.A;
            Assert.Equal(0, snapshot.OriginalOpacity);
            Assert.Equal(1, snapshot.Opacity);
            Assert.Equal(1, live.OriginalOpacity);
            if (f.Progress == 0) return;
            snapshot.OriginalOpacity = f.Progress * 2;
            snapshot.Opacity = 0.25;
            live.OriginalOpacity = 0.6;
            Assert.Equal(0.6, live.Opacity);
            live.Opacity = 0.4;
            Assert.Equal(0.4, live.OriginalOpacity);
        }
        if (snapshotAtA) flight.Connect(Flight.Snapshot(a), b, Sample);
        else flight.Connect(b, Flight.Snapshot(a), Sample);

        await flight.PrepareAsync();
        var bitmap = Assert.Single(Assert.IsAssignableFrom<Panel>(Assert.Single(plane.Children)).Children);
        flight.Seek(0.3);
        Assert.Equal(0.6, a.Opacity);
        Assert.Equal(0.25, bitmap.Opacity);
        Assert.Equal(0.4, b.Opacity);
        flight.Seek(0.8);
        Assert.Equal(1, a.Opacity);
        flight.Seek(0);
        Assert.Equal(0, a.Opacity);
        Assert.Equal(1, bitmap.Opacity);
        Assert.Equal(1, b.Opacity);
        source.Publish(0.7);
        Assert.Equal(0, a.Opacity);
        flight.Dispose();
        Assert.Equal(0.7, a.Opacity);
        Assert.Empty(plane.Children);
    });

    [Fact]
    public Task EndpointPropertiesShareWithinOneEndpointAndResetOnSeek() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var (host, a, b) = CreatePair();
        a.CornerRadius = new CornerRadius(3);
        b.CornerRadius = new CornerRadius(9);
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        using var flight = Flight.Create(host);
        FlightEndpointContext saved = default;
        flight.Connect(a, b, Shuttles.Create(ctx =>
        {
            saved = ctx.A;
            var first = ctx.A.Property(Border.CornerRadiusProperty);
            var again = ctx.A.Property(Border.CornerRadiusProperty);
            var second = ctx.B.Property(Border.CornerRadiusProperty);
            Assert.Throws<InvalidOperationException>(() => ctx.B.Property(Visual.RenderTransformOriginProperty));
            Assert.Throws<InvalidOperationException>(() => ctx.A.Property(Visual.ZIndexProperty));
            return f =>
            {
                if (f.Progress < 0.5) return;
                first.Value = new CornerRadius(15);
                Assert.Equal(first.Value, again.Value);
                second.Value = new CornerRadius(30);
            };
        }));
        await flight.PrepareAsync();
        Assert.Throws<InvalidOperationException>(() => saved.Property(Border.HeightProperty));
        flight.Seek(0.7);
        Assert.Equal(new CornerRadius(15), a.CornerRadius);
        Assert.Equal(new CornerRadius(30), b.CornerRadius);
        flight.Seek(0.2);
        Assert.Equal(new CornerRadius(3), a.CornerRadius);
        Assert.Equal(new CornerRadius(9), b.CornerRadius);
    });

    [Fact]
    public Task SnapshotRejectsPropertyDuringSetupAndRollsBack() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var (host, a, b) = CreatePair();
        var plane = new Panel { Width = 400, Height = 300 };
        host.Children.Add(plane);
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        using var flight = Flight.Create(host, plane);
        flight.Connect(a, Flight.Snapshot(b), Shuttles.Create(ctx =>
        {
            ctx.B.Property(Border.CornerRadiusProperty);
            return _ => { };
        }));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => flight.PrepareAsync());
        Assert.Contains("Live", error.Message);
        Assert.Empty(plane.Children);
        Assert.Equal(1, b.Opacity);
        Assert.Null(a.RenderTransform);
    });

    [Fact]
    public Task ConcurrentAnimateToInterruptsPreviousRunAndReversesContinuously() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var (host, a, b) = CreatePair();
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        using var flight = Flight.Create(host);
        flight.Connect(a, b, Shuttles.MoveB());

        var run1 = flight.AnimateToAsync(1.0, TimeSpan.FromMilliseconds(200));
        frames.Pump(TimeSpan.FromMilliseconds(0));
        frames.Pump(TimeSpan.FromMilliseconds(100));
        Assert.Equal(0.5, flight.Progress, 3);
        Assert.True(flight.IsRunning);

        // Reverse mid-flight; run1 must report Interrupted without tearing down the session.
        var run2 = flight.AnimateToAsync(0.0, TimeSpan.FromMilliseconds(200));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(AnimationEndReason.Interrupted, await run1);
        Assert.True(flight.IsPrepared);

        frames.Pump(TimeSpan.FromMilliseconds(50));
        Assert.Equal(0.25, flight.Progress, 3);

        frames.Pump(TimeSpan.FromMilliseconds(50));
        Assert.Equal(AnimationEndReason.Finished, await run2);
        Assert.Equal(0.0, flight.Progress, 6);
        Assert.False(flight.IsRunning);
    });

    [Fact]
    public Task SeekInterruptsActiveRunSynchronouslyAndIsOrderIndependent() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var (host, a, b) = CreatePair();
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        using var flight = Flight.Create(host);

        flight.Connect(a, b, f =>
        {
            if (f.Progress < 0.5)
            {
                f.A.Place(Flight.Lerp(f.A.Bounds, f.B.Bounds, f.Progress));
                f.B.Opacity = 0;
            }
            else
            {
                // Intentionally does NOT write f.A.Transform or f.B.Opacity on this branch.
                f.A.Opacity = 0;
                f.B.Place(Flight.Lerp(f.A.Bounds, f.B.Bounds, f.Progress));
            }
        });

        var run1 = flight.AnimateToAsync(1.0, TimeSpan.FromMilliseconds(200));
        frames.Pump(TimeSpan.FromMilliseconds(0));
        frames.Pump(TimeSpan.FromMilliseconds(50));
        Assert.Equal(0.25, flight.Progress, 3);

        // Seek stops run1 and applies 0.75 synchronously.
        flight.Seek(0.75);
        Assert.Equal(0.75, flight.Progress, 6);
        Assert.Equal(0.0, a.Opacity, 6);
        Assert.Equal(1.0, b.Opacity, 6);
        var rtBAt75 = ((MatrixTransform)b.RenderTransform!).Matrix;

        Dispatcher.UIThread.RunJobs();
        Assert.Equal(AnimationEndReason.Interrupted, await run1);

        // Jump to 0.25 (unwritten f.A.Opacity must reset to 1, unwritten f.B.Transform resets to resting).
        flight.Seek(0.25);
        Assert.Equal(1.0, a.Opacity, 6);
        Assert.Equal(0.0, b.Opacity, 6);
        FlightGeometryTest.AssertMatrixClose(Matrix.Identity, ((MatrixTransform)b.RenderTransform!).Matrix);

        // Jump back to 0.75 -> identical matrix, zero stale history.
        flight.Seek(0.75);
        FlightGeometryTest.AssertMatrixClose(rtBAt75, ((MatrixTransform)b.RenderTransform!).Matrix);

        // Starting a new animation after Seek begins smoothly from 0.75.
        var run2 = flight.AnimateToAsync(1.0, TimeSpan.FromMilliseconds(100));
        frames.Pump(TimeSpan.FromMilliseconds(0));
        Assert.Equal(0.75, flight.Progress, 3);
        frames.Pump(TimeSpan.FromMilliseconds(12.5));
        Assert.Equal(0.875, flight.Progress, 3);
        frames.Pump(TimeSpan.FromMilliseconds(12.5));
        Assert.Equal(AnimationEndReason.Finished, await run2);
        Assert.Equal(1.0, flight.Progress, 6);
    });

    [Fact]
    public Task TimelineClampsFiniteInputsAndRejectsInvalidRequestsWithoutInterrupting() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var (host, a, b) = CreatePair();
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        using var flight = Flight.Create(host, initialProgress: -0.5);
        flight.Connect(a, b, Shuttles.Crossfade());
        var duration = TimeSpan.FromMilliseconds(600);
        var run = flight.AnimateToAsync(1.5, duration);
        frames.Pump(TimeSpan.Zero);
        Assert.Equal(0, flight.Progress);
        frames.Pump(TimeSpan.FromMilliseconds(420));
        Assert.Equal(0.7, flight.Progress, 6);

        foreach (var value in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => flight.Seek(value));
            Assert.Throws<ArgumentOutOfRangeException>(() => { _ = flight.AnimateToAsync(value, duration); });
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = flight.AnimateToAsync(0, TimeSpan.FromTicks(-1)); });
        frames.Pump(TimeSpan.FromMilliseconds(180));
        Assert.Equal(AnimationEndReason.Finished, await run);
        Assert.Equal(1, flight.Progress);

        var partial = flight.AnimateToAsync(0.25, duration);
        frames.Pump(TimeSpan.Zero);
        frames.Pump(TimeSpan.FromMilliseconds(300));
        Assert.Equal(0.5, flight.Progress, 6);
        frames.Pump(TimeSpan.FromMilliseconds(150));
        Assert.Equal(AnimationEndReason.Finished, await partial);
        Assert.Equal(0.25, flight.Progress);
        var sameTarget = flight.AnimateToAsync(0.25, duration);
        frames.Pump(TimeSpan.Zero);
        Assert.Equal(AnimationEndReason.Finished, await sameTarget);
        Assert.Equal(0.25, b.Opacity);
    });

    [Fact]
    public Task StopFreezesCurrentFrameAndReportsInterrupted() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var (host, a, b) = CreatePair();
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        using var flight = Flight.Create(host);
        flight.Connect(a, b, Shuttles.Crossfade());

        var run = flight.AnimateToAsync(1.0, TimeSpan.FromMilliseconds(200));
        frames.Pump(TimeSpan.FromMilliseconds(0));
        frames.Pump(TimeSpan.FromMilliseconds(80));
        Assert.Equal(0.4, flight.Progress, 3);

        flight.Stop();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(AnimationEndReason.Interrupted, await run);
        Assert.Equal(0.4, flight.Progress, 3);
        Assert.Equal(0.6, a.Opacity, 3);
        Assert.Equal(0.4, b.Opacity, 3);
    });

    [Fact]
    public Task HostDetachEndsFlightScopeAndRevokesBindingsAndOverlay() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var outer = new Panel();
        var (host, a, b) = CreatePair();
        outer.Children.Add(host);

        using var win = FlightGeometryTest.CreateWindow(frames, outer);
        var adorner = AdornerLayer.GetAdornerLayer(host)!;
        var initialAdornerCount = adorner.Children.Count;

        using var flight = Flight.Create(host);
        flight.Connect(Flight.Snapshot(a), b, Shuttles.Crossfade());
        flight.Alongside(ctx =>
        {
            var dim = ctx.Opacity(outer);
            return t => dim.Value = 1 - t;
        });

        var run = flight.AnimateToAsync(1.0, TimeSpan.FromMilliseconds(200));
        frames.Pump(TimeSpan.FromMilliseconds(0));
        frames.Pump(TimeSpan.FromMilliseconds(50));

        Assert.Equal(initialAdornerCount + 1, adorner.Children.Count);
        Assert.Equal(0.0, a.Opacity, 6);

        // Detach host mid-flight.
        Assert.Equal(0.75, outer.Opacity, 6);
        outer.Children.Remove(host);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(AnimationEndReason.ScopeEnded, await run);
        Assert.Equal(1, outer.Opacity);
        Assert.False(flight.IsPrepared);
        Assert.Equal(initialAdornerCount, adorner.Children.Count);
        Assert.Equal(1.0, a.Opacity, 6);
        Assert.Equal(1.0, b.Opacity, 6);
    });

    [Fact]
    public Task DurationScaleZeroAndFourControlPlaybackSpeed() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var (host, a, b) = CreatePair();
        using var win = FlightGeometryTest.CreateWindow(frames, host);

        // Slow-mo 4x: 200ms tween takes 800ms.
        AnimationScope.SetDurationScale(host, 4.0);
        using (var slowFlight = Flight.Create(host))
        {
            slowFlight.Connect(a, b, Shuttles.MoveB());
            var run = slowFlight.AnimateToAsync(1.0, TimeSpan.FromMilliseconds(200));
            frames.Pump(TimeSpan.FromMilliseconds(0));
            frames.Pump(TimeSpan.FromMilliseconds(200));
            Assert.Equal(0.25, slowFlight.Progress, 3);
            frames.Pump(TimeSpan.FromMilliseconds(600));
            Assert.Equal(AnimationEndReason.Finished, await run);
            Assert.Equal(1.0, slowFlight.Progress, 6);
        }

        // Instant 0x: completes on the very first frame.
        AnimationScope.SetDurationScale(host, 0.0);
        using (var instantFlight = Flight.Create(host))
        {
            instantFlight.Connect(a, b, Shuttles.MoveB());
            var run = instantFlight.AnimateToAsync(1.0, TimeSpan.FromMilliseconds(200));
            frames.Pump(TimeSpan.FromMilliseconds(0));
            Assert.Equal(AnimationEndReason.Finished, await run);
            Assert.Equal(1.0, instantFlight.Progress, 6);
        }
    });

    [Fact]
    public Task LiveOnlyFlightDoesNotMountOverlay() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var (host, a, b) = CreatePair();
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        var adorner = AdornerLayer.GetAdornerLayer(host)!;
        var before = adorner.Children.Count;

        using var flight = Flight.Create(host);
        flight.Connect(a, b, Shuttles.Crossfade());
        await flight.PrepareAsync();
        flight.Seek(0.5);

        Assert.Equal(before, adorner.Children.Count);
    });

    [Fact]
    public Task AdornerOverlayInheritsHostLogicalContextResourcesAndThemeVariant() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 400, Height = 300, DataContext = "AlbumContext" };
        host.Resources["FlightBrush"] = Brushes.Crimson;
        var themeScope = new ThemeVariantScope
        {
            RequestedThemeVariant = ThemeVariant.Dark,
            Child = host,
        };

        var a = new Border { Width = 60, Height = 60 };
        var b = new Border { Width = 100, Height = 100 };
        Canvas.SetLeft(a, 10);
        Canvas.SetLeft(b, 200);
        host.Children.Add(a);
        host.Children.Add(b);

        using var win = FlightGeometryTest.CreateWindow(frames, themeScope);
        var temp = new Border { Width = 60, Height = 60 };

        using var flight = Flight.Create(host);
        flight.Connect(a, b, Shuttles.Create(ctx =>
        {
            ctx.AddOverlay(temp);
            return f => { };
        }));

        await flight.PrepareAsync();

        Assert.Equal("AlbumContext", temp.DataContext);
        Assert.Equal(ThemeVariant.Dark, temp.ActualThemeVariant);
        Assert.True(temp.TryFindResource("FlightBrush", out var brush));
        Assert.Same(Brushes.Crimson, brush);
    });

    [Fact]
    public Task ExplicitOverlayPanelHostsSnapshotsAndTempControlsWithoutTouchingAdornerLayer() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var root = new Canvas { Width = 400, Height = 300 };
        var host = new Canvas { Width = 300, Height = 200 };
        Canvas.SetLeft(host, 40);
        Canvas.SetTop(host, 30);

        var a = new Border { Width = 60, Height = 60, Background = Brushes.Red };
        Canvas.SetLeft(a, 10);
        Canvas.SetTop(a, 20);
        var b = new Border { Width = 100, Height = 80, Background = Brushes.Blue };
        Canvas.SetLeft(b, 150);
        Canvas.SetTop(b, 90);
        host.Children.Add(a);
        host.Children.Add(b);

        // Explicit overlay is intentionally offset relative to host to verify HostToOverlay mapping.
        var explicitOverlay = new Panel { Width = 360, Height = 260 };
        Canvas.SetLeft(explicitOverlay, 10);
        Canvas.SetTop(explicitOverlay, 10);

        root.Children.Add(host);
        root.Children.Add(explicitOverlay);

        using var win = FlightGeometryTest.CreateWindow(frames, root);
        var adorner = AdornerLayer.GetAdornerLayer(host)!;
        var adornerBefore = adorner.Children.Count;

        var temp = new Border { Width = 60, Height = 60, Background = Brushes.Gold };
        using (var flight = Flight.Create(host, explicitOverlay))
        {
            flight.Connect(Flight.Snapshot(a), b, Shuttles.Create(ctx =>
            {
                var layer = ctx.AddOverlay(temp);
                return f =>
                {
                    var rect = Flight.Lerp(f.A.Bounds, f.B.Bounds, f.Progress);
                    layer.Place(rect);
                };
            }));

            await flight.PrepareAsync();
            Assert.Equal(adornerBefore, adorner.Children.Count);
            Assert.Single(explicitOverlay.Children);

            flight.Seek(1.0);
            // Temp overlay control placed at f.B.Bounds in host coords must land on the exact same root rect as B
            // (using root as reference avoids Avalonia's VisualExtensions.TransformToVisual non-ancestor scale bug).
            FlightGeometryTest.AssertRectClose(
                FlightGeometryTest.VisualRectInHost(b, root),
                FlightGeometryTest.VisualRectInHost(temp, root));
        }

        Assert.Empty(explicitOverlay.Children);
    });

    [Fact]
    public Task ValidationRejectsHiddenZeroSizedDuplicateNestedAndCallbackFailuresCleanly() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 400, Height = 300 };
        var a = new Border { Width = 60, Height = 60 };
        var b = new Border { Width = 80, Height = 80, IsVisible = false };
        var zero = new Border { Width = 0, Height = 0 };
        var childOfA = new Border { Width = 20, Height = 20 };
        a.Child = childOfA;
        var c = new Border { Width = 40, Height = 40 };

        host.Children.Add(a);
        host.Children.Add(b);
        host.Children.Add(zero);
        host.Children.Add(c);
        using var win = FlightGeometryTest.CreateWindow(frames, host);

        // Hidden endpoint fails fast without hanging.
        using (var hiddenFlight = Flight.Create(host))
        {
            hiddenFlight.Connect(a, b, Shuttles.MoveB());
            await Assert.ThrowsAsync<InvalidOperationException>(() => hiddenFlight.PrepareAsync());
            Assert.False(hiddenFlight.IsPrepared);
        }

        // Zero-sized endpoint fails fast.
        using (var zeroFlight = Flight.Create(host))
        {
            zeroFlight.Connect(a, zero, Shuttles.MoveB());
            await Assert.ThrowsAsync<InvalidOperationException>(() => zeroFlight.PrepareAsync());
        }

        // Nested Live endpoints rejected.
        using (var nestedFlight = Flight.Create(host))
        {
            nestedFlight.Connect(a, c, Shuttles.MoveA());
            var d = new Border { Width = 40, Height = 40 };
            host.Children.Add(d);
            win.UpdateLayout();
            nestedFlight.Connect(childOfA, d, Shuttles.MoveA());
            await Assert.ThrowsAsync<InvalidOperationException>(() => nestedFlight.PrepareAsync());
        }

        // Duplicate endpoint rejected at Connect.
        using (var dupFlight = Flight.Create(host))
        {
            dupFlight.Connect(a, c, Shuttles.MoveA());
            Assert.Throws<InvalidOperationException>(() => dupFlight.Connect(a, zero, Shuttles.MoveA()));
        }

        // Shuttle exception cleans up all bindings and still propagates.
        var bomb = false;
        using (var throwingFlight = Flight.Create(host))
        {
            throwingFlight.Connect(a, c, f =>
            {
                f.A.Opacity = 0.25;
                if (bomb) throw new InvalidOperationException("Boom in shuttle");
            });

            await throwingFlight.PrepareAsync();
            Assert.Equal(0.25, a.Opacity, 6);

            bomb = true;
            Assert.Throws<InvalidOperationException>(() => throwingFlight.Seek(0.5));
            Assert.Equal(1.0, a.Opacity, 6);
            Assert.False(throwingFlight.IsPrepared);
        }

        // Shuttle exception during AnimateToAsync also cleans up and faults the task.
        var asyncBomb = false;
        using (var asyncThrowing = Flight.Create(host))
        {
            asyncThrowing.Connect(a, c, f =>
            {
                f.A.Opacity = 0.4;
                if (asyncBomb) throw new InvalidOperationException("Async boom");
            });

            await asyncThrowing.PrepareAsync();
            Assert.Equal(0.4, a.Opacity, 6);

            asyncBomb = true;
            var run = asyncThrowing.AnimateToAsync(1.0, TimeSpan.FromMilliseconds(100));
            frames.Pump(TimeSpan.FromMilliseconds(0));
            await Assert.ThrowsAsync<InvalidOperationException>(() => run);
            Assert.Equal(1.0, a.Opacity, 6);
            Assert.False(asyncThrowing.IsPrepared);
        }

    });

    [Fact]
    public Task AlongsideReservesOnlyUnpairedPropertiesDuringSetup() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var (host, a, b) = CreatePair();
        var aux = new Border { Width = 20, Height = 20 };
        var item = new Border { Width = 20, Height = 20 };
        host.Children.Add(aux);
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        using var flight = Flight.Create(host);
        FlightAlongsideContext? captured = null;
        flight.Alongside(ctx =>
        {
            captured = ctx;
            foreach (var reserved in new[] { a, b, item })
            {
                Assert.Throws<InvalidOperationException>(() => ctx.Opacity(reserved));
                Assert.Throws<InvalidOperationException>(() => ctx.RelativeTransform(reserved));
            }
            var dim = ctx.Opacity(aux);
            var sameDim = ctx.Opacity(aux);
            var move = ctx.RelativeTransform(aux, RelativePoint.Center);
            var sameMove = ctx.RelativeTransform(aux, RelativePoint.Center);
            Assert.Throws<InvalidOperationException>(() => ctx.RelativeTransform(aux, RelativePoint.TopLeft));
            return _ =>
            {
                dim.Value = 0.25;
                move.Value = Matrix.CreateTranslation(5, 0);
                Assert.Equal(0.25, sameDim.Value);
                Assert.Equal(Matrix.CreateTranslation(5, 0), sameMove.Value);
            };
        });
        flight.Alongside(ctx =>
        {
            Assert.Throws<InvalidOperationException>(() => ctx.Opacity(aux));
            Assert.Throws<InvalidOperationException>(() => ctx.RelativeTransform(aux, RelativePoint.Center));
            return _ => { };
        });
        flight.Connect(Flight.Snapshot(a), b, Shuttles.Create(ctx =>
        {
            ctx.AddOverlay(item);
            return _ => { };
        }));
        await flight.PrepareAsync();
        Assert.Throws<InvalidOperationException>(() => captured!.Opacity(host));
        Assert.Throws<InvalidOperationException>(() => captured!.RelativeTransform(host));
        Assert.Throws<InvalidOperationException>(() => flight.Alongside(_ => _ => { }));
    });

    [Fact]
    public Task AlongsideSamplesInitialProgressAndResetsUnwrittenValuesOnSeek() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var (host, a, b) = CreatePair();
        var aux = new Border { Width = 20, Height = 20, Opacity = 0.35 };
        host.Children.Add(aux);
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        using var flight = Flight.Create(host, initialProgress: 0.75);
        var setupCount = 0;
        var samples = new List<double>();
        var connectionSamples = new List<double>();
        flight.Connect(a, b, f => connectionSamples.Add(f.Progress));
        flight.Alongside(ctx =>
        {
            setupCount++;
            var dim = ctx.Opacity(aux);
            return t =>
            {
                samples.Add(t);
                if (t != 0) dim.Value = t;
            };
        });
        flight.Alongside(ctx =>
        {
            var shift = ctx.RelativeTransform(aux);
            return t =>
            {
                if (t > 0) shift.Value = Matrix.CreateTranslation(t * 100, 0);
            };
        });
        await flight.PrepareAsync();
        Assert.Equal(0.75, aux.Opacity);
        Assert.Equal(75, aux.RenderTransform!.Value.M31);
        flight.Seek(1.1);
        Assert.Equal(1, aux.Opacity);
        flight.RefreshBounds();
        flight.Seek(-0.1);
        Assert.Equal(0.35, aux.Opacity);
        Assert.Equal(Matrix.Identity, aux.RenderTransform.Value);
        Assert.Equal(1, setupCount);
        Assert.Equal(new[] { 0.75, 1, 1, 0 }, samples);
        Assert.Equal(connectionSamples, samples);
    });

    [Fact]
    public Task AlongsideFailureRollsBackAndRetryUsesFreshHandles() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var (host, a, b) = CreatePair();
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        using var flight = Flight.Create(host);
        var attempts = 0;
        flight.Connect(a, b, Shuttles.MoveB());
        flight.Alongside(ctx =>
        {
            var dim = ctx.Opacity(host);
            var attempt = ++attempts;
            return t =>
            {
                dim.Value = 0.4;
                if (attempt == 1 || t > 0) throw new InvalidOperationException("sample failed");
            };
        });
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => flight.PrepareAsync());
        Assert.Equal("sample failed", error.Message);
        Assert.Equal(1, host.Opacity);
        Assert.Equal(1, a.Opacity);
        await flight.PrepareAsync();
        Assert.Equal(2, attempts);
        Assert.Equal(0.4, host.Opacity);
        Assert.Equal(0, a.Opacity);
        Assert.Throws<InvalidOperationException>(() => flight.Seek(0.5));
        Assert.Equal(1, host.Opacity);
        Assert.Equal(1, a.Opacity);
        Assert.False(flight.IsPrepared);
    });

    [Theory]
    [InlineData("opacity")]
    [InlineData("origin")]
    [InlineData("transform")]
    [InlineData("width")]
    public Task DisposeFromFirstPropertyChangeRevokesPendingBinding(string property) => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 400, Height = 300 };
        var a = new Border { Width = 40, Height = 40 };
        var b = new Border { Width = 80, Height = 80 };
        host.Children.Add(a);
        host.Children.Add(b);
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        var initialOrigin = a.RenderTransformOrigin;
        var source = new AnimationSampleObservable<double>(0.8);
        using var binding = a.Bind(Visual.OpacityProperty, source, BindingPriority.LocalValue);
        using var flight = Flight.Create(host);
        flight.Connect(a, b, Shuttles.Create(ctx =>
        {
            var width = ctx.A.Property(Border.WidthProperty);
            return f =>
            {
                f.A.Opacity = 0.18;
                f.A.Place(f.B.Bounds);
                width.Value = 50;
            };
        }));

        AvaloniaProperty observed = property switch
        {
            "opacity" => Visual.OpacityProperty,
            "origin" => Visual.RenderTransformOriginProperty,
            "transform" => Visual.RenderTransformProperty,
            _ => Border.WidthProperty,
        };
        a.PropertyChanged += DisposeOnChange;
        void DisposeOnChange(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property != observed) return;
            a.PropertyChanged -= DisposeOnChange;
            flight.Dispose();
        }

        await Assert.ThrowsAsync<ObjectDisposedException>(() => flight.PrepareAsync());
        flight.Dispose();
        Assert.False(flight.IsPrepared);
        Assert.Equal(0.8, a.Opacity, 6);
        Assert.Equal(initialOrigin, a.RenderTransformOrigin);
        Assert.Null(a.RenderTransform);
        Assert.Equal(40, a.Width);
        source.Publish(0.65);
        Assert.Equal(0.65, a.Opacity, 6);
    });

    [Fact]
    public Task DisposalDuringSamplingSkipsRemainingShuttlesAndCommits() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var (host, a, b) = CreatePair();
        var c = new Border { Width = 40, Height = 40 };
        var d = new Border { Width = 40, Height = 40 };
        host.Children.AddRange([c, d]);
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        using var flight = Flight.Create(host);
        var samples = 0;
        flight.Connect(a, b, f =>
        {
            f.A.Opacity = 0.3;
            if (f.Progress > 0) flight.Dispose();
        });
        flight.Connect(c, d, _ => samples++);
        await flight.PrepareAsync();
        flight.Seek(0.5);
        Assert.Equal(1, samples);
        Assert.Equal(1, a.Opacity);
        Assert.Null(c.RenderTransform);
    });

    [Fact]
    public Task SetupAndFirstFrameShareThePendingPreparation() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var (host, a, b) = CreatePair();
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        using var flight = Flight.Create(host);
        Task? fromSetup = null, fromFrame = null;
        var setups = 0;
        flight.Connect(a, b, Shuttles.Create(_ =>
        {
            if (++setups == 1) fromSetup = flight.PrepareAsync();
            return f => fromFrame = flight.PrepareAsync();
        }));
        var pending = flight.PrepareAsync();
        await pending;
        Assert.Equal(1, setups);
        Assert.Same(pending, fromSetup);
        Assert.Same(pending, fromFrame);
    });

    [Fact]
    public Task FailedPreparationCanRetryWithSameConnections() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 400, Height = 300 };
        var overlay = new Panel { Width = 400, Height = 300 };
        var a = new Border { Width = 40, Height = 40 };
        var b = new Border { Width = 80, Height = 80, IsVisible = false };
        host.Children.Add(a);
        host.Children.Add(b);
        host.Children.Add(overlay);
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        using var flight = Flight.Create(host, overlay);
        int setups = 0;
        var item = new Border { Width = 20, Height = 20 };
        flight.Connect(a, b, Shuttles.Create(ctx =>
        {
            ctx.AddOverlay(item);
            if (++setups == 1) throw new InvalidOperationException("setup failed");
            return f => f.A.Opacity = 0.25;
        }));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => flight.PrepareAsync(new CancellationToken(true)));
        using var cts = new CancellationTokenSource();
        var pending = flight.PrepareAsync();
        var waiter = flight.PrepareAsync(cts.Token);
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiter);
        await Assert.ThrowsAsync<InvalidOperationException>(() => pending);
        b.IsVisible = true;
        win.UpdateLayout();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => flight.PrepareAsync());
        Assert.Equal("setup failed", error.Message);
        Assert.Empty(overlay.Children);
        await flight.PrepareAsync();
        await flight.PrepareAsync();
        Assert.Equal(2, setups);
        Assert.Equal(0, item.ZIndex);
        Assert.Equal(0.25, a.Opacity);
        flight.Dispose();
        Assert.Empty(overlay.Children);
        Assert.Equal(1, a.Opacity);
    });

    [Fact]
    public Task TemporaryOverlayZIndexExposesLatestBindingOnDispose() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 400, Height = 300 };
        var a = new Border { Width = 40, Height = 40 };
        var b = new Border { Width = 80, Height = 80 };
        host.Children.Add(a);
        host.Children.Add(b);
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        var item = new Border { Width = 30, Height = 30 };
        var source = new AnimationSampleObservable<int>(42);
        using var binding = item.Bind(Visual.ZIndexProperty, source, BindingPriority.LocalValue);
        using var flight = Flight.Create(host);
        flight.Connect(a, b, Shuttles.Create(ctx =>
        {
            var overlay = ctx.AddOverlay(item);
            return f => { if (f.Progress > 0.5) overlay.ZIndex = 10; };
        }));
        await flight.PrepareAsync();
        flight.Seek(0.8);
        source.Publish(51);
        Assert.Equal(10, item.ZIndex);
        flight.Seek(0);
        Assert.Equal(0, item.ZIndex);
        flight.Dispose();
        Assert.Equal(51, item.ZIndex);
        source.Publish(60);
        Assert.Equal(60, item.ZIndex);
    });

    [Fact]
    public Task OverlayOrderPreservesLocalStyleAndUnsetValues() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var (host, a, b) = CreatePair();
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        var local = new Border { ZIndex = 15 };
        var styled = new Border();
        var unset = new Border();
        using var style = styled.SetValue(Visual.ZIndexProperty, 25, BindingPriority.Style);
        using var flight = Flight.Create(host);
        flight.Connect(a, b, Shuttles.Create(ctx =>
        {
            ctx.AddOverlay(local);
            ctx.AddOverlay(styled);
            ctx.AddOverlay(unset);
            return _ => { };
        }));
        await flight.PrepareAsync();
        Assert.Equal(0, local.ZIndex);
        Assert.Equal(1, styled.ZIndex);
        Assert.Equal(2, unset.ZIndex);
        flight.Dispose();
        Assert.Equal(15, local.ZIndex);
        Assert.Equal(25, styled.ZIndex);
        style?.Dispose();
        Assert.Equal(0, styled.ZIndex);
        Assert.False(unset.IsSet(Visual.ZIndexProperty));
    });

    [Fact]
    public Task DisposeOnLaterOpacityNotificationStopsFurtherUpdates() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var (host, a, b) = CreatePair();
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        using var flight = Flight.Create(host);
        flight.Connect(a, b, Shuttles.Crossfade());
        await flight.PrepareAsync();
        var lateWrites = 0;
        a.PropertyChanged += (_, e) =>
        {
            if (e.Property == Visual.OpacityProperty) flight.Dispose();
        };
        b.PropertyChanged += (_, e) =>
        {
            if (e.Property == Visual.OpacityProperty && b.Opacity == 0.5) lateWrites++;
        };
        flight.Seek(0.5);
        Assert.Equal(0, lateWrites);
        Assert.Equal(1, a.Opacity);
        Assert.Equal(1, b.Opacity);
        Assert.Null(a.RenderTransform);
    });

    [Fact]
    public Task PrepareAsyncLaysOutNewlyMountedTargetAndRespectsCancellation() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 400, Height = 300 };
        var a = new Border { Width = 60, Height = 60, Background = Brushes.Red };
        Canvas.SetLeft(a, 10);
        Canvas.SetTop(a, 10);
        host.Children.Add(a);

        using var win = FlightGeometryTest.CreateWindow(frames, host);

        // Pre-canceled token rejects immediately.
        using (var canceledFlight = Flight.Create(host))
        {
            var b0 = new Border { Width = 80, Height = 80 };
            host.Children.Add(b0);
            canceledFlight.Connect(a, b0, Shuttles.MoveB());
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => canceledFlight.PrepareAsync(cts.Token));
            Assert.False(canceledFlight.IsPrepared);
            host.Children.Remove(b0);
        }

        // Newly added B without manual UpdateLayout() is laid out automatically by PrepareAsync().
        var b = new Border { Width = 120, Height = 90, Background = Brushes.Blue };
        Canvas.SetLeft(b, 200);
        Canvas.SetTop(b, 120);
        host.Children.Add(b);
        Assert.Equal(default, b.Bounds.Size);

        using var flight = Flight.Create(host);
        Rect measuredB = default;
        flight.Connect(a, b, f =>
        {
            measuredB = f.B.Bounds;
            f.B.Place(Flight.Lerp(f.A.Bounds, f.B.Bounds, f.Progress));
            f.A.Opacity = 0;
        });

        await flight.PrepareAsync();
        FlightGeometryTest.AssertRectClose(new Rect(200, 120, 120, 90), measuredB);
    });

    [Fact]
    public Task FrameSamplingReusesSingleMatrixTransformWithoutPerFrameAllocation() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var (host, a, b) = CreatePair();
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        using var flight = Flight.Create(host);
        flight.Connect(a, b, Shuttles.Crossfade());

        await flight.PrepareAsync();
        var transformA = Assert.IsType<MatrixTransform>(a.RenderTransform);
        var transformB = Assert.IsType<MatrixTransform>(b.RenderTransform);

        for (var i = 1; i <= 30; i++)
        {
            flight.Seek(i / 30.0);
            Assert.Same(transformA, a.RenderTransform);
            Assert.Same(transformB, b.RenderTransform);
        }
    });

    [Fact]
    public Task AlongsideRelativeTransformExcludesCommittedAncestorOffsetFromFrameZeroBounds() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var host = new Canvas { Width = 400, Height = 300 };
        var shelf = new Canvas { Width = 120, Height = 120 };
        Canvas.SetLeft(shelf, 40);
        Canvas.SetTop(shelf, 30);
        var a = new Border { Width = 60, Height = 60, Background = Brushes.Red };
        Canvas.SetLeft(a, 10);
        Canvas.SetTop(a, 20);
        shelf.Children.Add(a);
        var b = new Border { Width = 100, Height = 100, Background = Brushes.Blue };
        Canvas.SetLeft(b, 220);
        Canvas.SetTop(b, 80);
        var overlay = new Panel { Width = 400, Height = 300 };
        host.Children.Add(shelf);
        host.Children.Add(b);
        host.Children.Add(overlay);

        using var win = FlightGeometryTest.CreateWindow(frames, host);
        // Simulate an expanded state that committed an ancestor offset before starting a close session.
        shelf.RenderTransform = new TranslateTransform(-36, 0);

        using var flight = Flight.Create(host, initialProgress: 1, overlay);
        Rect frame0BoundsA = default;
        Rect measuredBoundsA = default;
        flight.Connect(Flight.Snapshot(a), b, Shuttles.Create(ctx => f =>
        {
            frame0BoundsA = f.A.Bounds;
            measuredBoundsA = ctx.MeasureBounds(a);
            f.A.Place(Flight.Lerp(f.A.Bounds, f.B.Bounds, f.Progress));
            f.B.Opacity = 0;
        }));
        flight.Alongside(ctx =>
        {
            var shift = ctx.RelativeTransform(shelf);
            return t => shift.Value = Matrix.CreateTranslation(-36 * t, 0);
        });

        await flight.PrepareAsync();

        var expectedRestingA = new Rect(50, 50, 60, 60);
        FlightGeometryTest.AssertRectClose(expectedRestingA, measuredBoundsA);
        FlightGeometryTest.AssertRectClose(expectedRestingA, frame0BoundsA);

        var overlayPanel = Assert.IsType<Panel>(Assert.Single(overlay.Children), exactMatch: false);
        var snapshotVisual = Assert.Single(overlayPanel.Children);
        FlightGeometryTest.AssertRectClose(new Rect(220, 80, 100, 100), FlightGeometryTest.VisualRectInHost(snapshotVisual, host));

        flight.Seek(0);
        FlightGeometryTest.AssertRectClose(expectedRestingA, FlightGeometryTest.VisualRectInHost(snapshotVisual, host));
    });

    [Fact]
    public Task SeekWhenStoppedAllocatesNothingInFlightAndResumesAnimateFromSeekedProgress() => Ui.OnUi(async () =>
    {
        using var frames = new ManualFrameSource();
        var (host, a, b) = CreatePair();
        using var win = FlightGeometryTest.CreateWindow(frames, host);
        using var flight = Flight.Create(host);
        var lastProgress = -1.0;
        flight.Connect(a, b, f => lastProgress = f.Progress);

        await flight.PrepareAsync();

        // Warm up, then verify Seek itself allocates nothing when no Avalonia property changes.
        for (var i = 0; i < 10; i++)
            flight.Seek(i / 20.0);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 1; i <= 100; i++)
            flight.Seek(i / 101.0);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);

        // Complete an animated run to 1, then seek back to 0.4 while stopped and resume to 1.
        var first = flight.AnimateToAsync(1, TimeSpan.FromMilliseconds(200));
        frames.Pump(TimeSpan.Zero);
        frames.Pump(TimeSpan.FromMilliseconds(250));
        Assert.Equal(AnimationEndReason.Finished, await first);
        Assert.False(flight.IsRunning);

        flight.Seek(0.2);
        flight.Seek(0.6);
        flight.Seek(0.4);
        Assert.Equal(0.4, flight.Progress, 6);
        Assert.Equal(0.4, lastProgress, 6);

        // 0.4 -> 1.0 with 500 ms full duration takes 300 ms.
        var resumed = flight.AnimateToAsync(1, TimeSpan.FromMilliseconds(500));
        frames.Pump(TimeSpan.Zero);
        frames.Pump(TimeSpan.FromMilliseconds(150));
        Assert.Equal(0.7, flight.Progress, 6);
        Assert.True(flight.IsRunning);

        // Interrupt running animation via multiple seeks, then animate to 0 (0.25 * 400 ms = 100 ms).
        flight.Seek(0.5);
        Assert.Equal(AnimationEndReason.Interrupted, await resumed);
        Assert.False(flight.IsRunning);
        flight.Seek(0.25);

        var closing = flight.AnimateToAsync(0, TimeSpan.FromMilliseconds(400));
        frames.Pump(TimeSpan.Zero);
        frames.Pump(TimeSpan.FromMilliseconds(50));
        Assert.Equal(0.125, flight.Progress, 6);
        frames.Pump(TimeSpan.FromMilliseconds(50));
        Assert.Equal(AnimationEndReason.Finished, await closing);
        Assert.Equal(0, flight.Progress, 6);
    });

    private static (Canvas Host, Border A, Border B) CreatePair()
    {
        var host = new Canvas { Width = 400, Height = 300 };
        var a = new Border { Width = 60, Height = 60, Background = Brushes.Red };
        Canvas.SetLeft(a, 10);
        Canvas.SetTop(a, 20);
        var b = new Border { Width = 140, Height = 100, Background = Brushes.Blue };
        Canvas.SetLeft(b, 200);
        Canvas.SetTop(b, 140);
        host.Children.Add(a);
        host.Children.Add(b);
        return (host, a, b);
    }
}
