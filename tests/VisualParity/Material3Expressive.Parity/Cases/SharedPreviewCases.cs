using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media;
using ComposeAnimation;
using ComposeAnimation.Runtime;

namespace Material3Expressive.Parity;

public sealed record SharedPreviewConfig(bool Permit, bool Commit, bool Interrupt, bool Bounds);

[ParitySuite("shared-preview")]
public sealed class SharedPreviewCases
{
    public static IEnumerable<CaseData<SharedPreviewConfig>> Configurations() =>
    [
        new("dynamic.commit", "Handoff from an off-center preview", new(true, true, false, false)),
        new("dynamic.detached", "The shared element stays put during the gesture", new(false, true, false, false)),
        new("dynamic.cancel", "Cancel before changing pages", new(true, false, false, false)),
        new("dynamic.interrupt", "Reverse an active shared flight", new(true, true, true, false)),
        new("dynamic.bounds", "Crossfade the two shared captures", new(true, true, false, true))
    ];

    [ParityScenario("gesture", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<SharedPreviewConfig>();
        await using var host = new AvaloniaHost(writer, 160, 96);
        var state = new DeferredTransitionState<bool>(false);
        using var transition = new DeferredTransition<bool>(state);
        static TweenSpec<T> Linear<T>() => new(TimeSpan.FromMilliseconds(160), easing: new LinearEasing());

        Canvas Page(bool second)
        {
            SharedTransitionContent photo = config.Bounds
                ? new SharedBounds { FadeSpec = Linear<double>() } : new SharedElement();
            photo.Key = "photo";
            photo.BoundsTransform = new() { Spec = Linear<Rect>() };
            photo.PermitTransformDuringDeferredTransition = config.Permit;
            photo.Content = new Border
            {
                Width = second ? 48 : 32, Height = second ? 40 : 24,
                Background = second ? Brushes.Blue : Brushes.Red
            };
            Canvas.SetLeft(photo, second ? 88 : 8);
            Canvas.SetTop(photo, second ? 36 : 8);
            return new Canvas { Width = 160, Height = 96, Children = { photo } };
        }

        var slide = 0;
        var gesture = new MutableContentTransform
        {
            Initial = new((effect, _) =>
            {
                effect.Scale = .5;
                effect.TransformOrigin = new RelativePoint(.25, .5, RelativeUnit.Relative);
                effect.Offset = new Vector(slide, -4);
                effect.Alpha = .6;
            }) { OffsetVelocityProvider = () => default(Vector) },
            Target = new((effect, _) => effect.Offset = new Vector(60, 0))
                { OffsetVelocityProvider = () => default(Vector) }
        };
        var first = Page(false);
        var second = Page(true);
        var pages = new AnimatedContent
        {
            Source = ContentSource.From(transition, value => value ? second : first),
            ContentTransform = new(new FadeIn { Spec = Linear<double>() }, new FadeOut { Spec = Linear<double>() }, 0, null),
            MutableTransformSpec = _ => gesture
        };
        var shared = new SharedTransitionHost
        {
            Transition = transition, Content = pages, Background = Brushes.White,
            PreparationTimeout = Timeout.InfiniteTimeSpan
        };
        host.Mount(shared);
        using var stop = new CancellationTokenSource();
        var run = transition.RunFrameCommittedAsync(host.Window.AnimationRoot, stop.Token);
        for (var frame = 0; frame <= 64; ++frame)
        {
            var time = frame * 16_000L;
            host.AdvanceTo(time);
            if (frame == (config.Interrupt ? 6 : 2)) gesture.Invalidate((ulong)time / 1000);
            if (config.Interrupt)
            {
                if (frame == 2) state.AnimateTo(true);
                if (frame == 6) state.Defer(false);
                if (frame == 11) state.AnimateTo(false);
            }
            else
            {
                if (frame == 2) state.Defer(true);
                if (frame == 9) state.AnimateTo(config.Commit);
            }
            if (frame == (config.Interrupt ? 9 : 5))
            {
                slide = 8;
                gesture.Invalidate((ulong)time / 1000);
            }
            host.Frame(time);
            if (frame is not (0 or 2 or 3 or 4 or 5 or 6 or 7 or 9 or 10 or 11 or 12 or 13 or 14 or 15 or 16 or 18 or 20 or 21 or 22 or 23 or 25 or 30 or 44 or 64)) continue;
            var id = $"frame-{frame}";
            writer.Submit(host.Snapshot(id, id, [new("pages", "content", null, [
                Measurement.Flag("target", transition.TargetState),
                Measurement.Flag("pending", state.HasPendingTargetState)])]));
        }
        stop.Cancel();
        await run;
    }
}
