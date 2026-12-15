using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ComposeAnimation;
using ComposeAnimation.Runtime;

namespace Material3Expressive.Parity;

public sealed record VisibilityTransformConfig(bool Initial, bool Commit, bool Combined, bool Interrupt = false);

[ParitySuite("visibility-transform")]
public sealed class VisibilityTransformCases
{
    public static IEnumerable<CaseData<VisibilityTransformConfig>> Configurations()
    {
        foreach (var initial in new[] { false, true })
        foreach (var commit in new[] { false, true })
        {
            var id = $"dynamic.{(initial ? "exit" : "enter")}.{(commit ? "commit" : "cancel")}";
            yield return new(id, "Hand a deferred slide and fade back to the transition", new(initial, commit, false));
        }
        yield return new("dynamic.combined", "Hand off offset, opacity, scale, pivot and veil", new(false, true, true));
        yield return new("dynamic.interrupt", "Preview during an ongoing exit and cancel", new(true, false, false, true));
        yield return new("dynamic.interrupt.commit", "Confirm a gesture while the exit is running", new(true, true, false, true));
    }

    [ParityScenario("gesture", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<VisibilityTransformConfig>();
        await using var host = new AvaloniaHost(writer, 144, 64);
        var state = new DeferredTransitionState<bool>(config.Initial);
        using var transition = new DeferredTransition<bool>(state);
        static TweenSpec<T> Linear<T>() => new(TimeSpan.FromMilliseconds(160), easing: new LinearEasing());
        var fraction = .25;
        var manual = new MutableTransform((scope, size) =>
        {
            scope.Alpha = fraction;
            scope.Offset = new Vector(size.Width * (1 - fraction), 0);
            if (!config.Combined) return;
            scope.Scale = .5;
            scope.TransformOrigin = RelativePoint.TopLeft;
            scope.Veil = Color.FromUInt32(0x80000000);
        }) { OffsetVelocityProvider = () => default(Vector) };
        var visibility = new AnimatedVisibility
        {
            Source = VisibilitySource.From(transition, s => s), MutableTransform = manual,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            Enter = new FadeIn { Spec = Linear<double>() }
                + new SlideIn { Spec = Linear<Vector>(), InitialOffsetRatio = new Vector(1, 0) },
            Exit = new FadeOut { Spec = Linear<double>() }
                + new SlideOut { Spec = Linear<Vector>(), TargetOffsetRatio = new Vector(1, 0) },
            Content = new Border { Width = 64, Height = 48, Background = Brushes.Blue }
        };
        if (config.Combined)
        {
            visibility.Enter += new ScaleIn { Spec = Linear<double>(), TransformOrigin = RelativePoint.TopLeft }
                + new UnveilIn { Spec = Linear<Color>() };
            visibility.Exit += new ScaleOut { Spec = Linear<double>(), TransformOrigin = RelativePoint.TopLeft }
                + new VeilOut { Spec = Linear<Color>() };
        }
        host.Mount(new Grid { Background = Brushes.White, Children = { visibility } });
        using var stop = new CancellationTokenSource();
        var run = transition.RunAsync(host.Window.AnimationRoot, stop.Token);
        for (var frame = 0; frame <= 46; ++frame)
        {
            var time = frame * 16_000L;
            host.AdvanceTo(time);
            host.Frame(time);
            if (config.Interrupt)
            {
                if (frame == 2) state.AnimateTo(false);
                if (frame == 7) state.Defer(true);
                if (frame == 10) { fraction = .625; manual.Invalidate(); }
                if (frame == (config.Commit ? 12 : 22)) state.AnimateTo(config.Commit);
                if (frame is 2 or 7 or 10 or 12 or 22) host.Draw();
            }
            else
            {
                if (frame == 2) state.Defer(!config.Initial);
                if (frame == 5) { fraction = .625; manual.Invalidate(); }
                if (frame == 9) state.AnimateTo(config.Commit ? !config.Initial : config.Initial);
                if (frame is 2 or 5 or 9) host.Draw();
            }
            if (!(config.Interrupt && frame is 7 or 12 or 14 or 16 or 18 or 19 or 23 or 24 or 26) &&
                frame is not (0 or 2 or 3 or 5 or 6 or 8 or 9 or 10 or 11 or 13 or 15 or 17 or 20 or 22 or 28 or 36 or 46)) continue;
            var id = $"frame-{frame}";
            writer.Submit(host.Snapshot(id, id, [new("motion", "visibility", null, [
                Measurement.Flag("present", visibility.IsContentPresent),
                Measurement.Flag("current", transition.CurrentState),
                Measurement.Flag("target", transition.TargetState),
                Measurement.Flag("pending", state.HasPendingTargetState)])]));
        }
        stop.Cancel();
        await run;
    }
}
