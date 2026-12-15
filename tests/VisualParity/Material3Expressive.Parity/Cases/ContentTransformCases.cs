using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.Runtime;

namespace Material3Expressive.Parity;

public sealed record ContentTransformConfig(bool Manual, bool Commit, bool Interrupt, bool Recover);

[ParitySuite("content-transform")]
public sealed class ContentTransformCases
{
    public static IEnumerable<CaseData<ContentTransformConfig>> Configurations() =>
    [
        new("dynamic.prepare", "Measure the pending page without changing the viewport", new(false, true, false, false)),
        new("dynamic.commit", "Commit two moving pages", new(true, true, false, false)),
        new("dynamic.cancel", "Cancel two moving pages", new(true, false, false, false)),
        new("dynamic.interrupt", "Gesture back while both pages are moving", new(true, true, true, false)),
        new("dynamic.recover", "Go back to a page after its exit completed", new(false, true, true, true))
    ];

    [ParityScenario("gesture", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<ContentTransformConfig>();
        await using var host = new AvaloniaHost(writer, 144, 64);
        var state = new DeferredTransitionState<bool>(false);
        using var transition = new DeferredTransition<bool>(state);
        static TweenSpec<T> Linear<T>(int duration) => new(TimeSpan.FromMilliseconds(duration), easing: new LinearEasing());
        var entering = config.Recover ? 640 : 160;
        var exiting = config.Recover ? 96 : 160;
        EnterTransition enter = new SlideIn { InitialOffsetRatio = new Vector(1, 0), Spec = Linear<Vector>(entering) };
        ExitTransition exit = new SlideOut { TargetOffsetRatio = new Vector(-1, 0), Spec = Linear<Vector>(exiting) };
        if (!config.Recover)
        {
            enter += new FadeIn { Spec = Linear<double>(entering) };
            exit += new FadeOut { Spec = Linear<double>(exiting) };
        }
        var a = new Border { Width = 48, Height = 32, Background = Brushes.Red };
        var b = new Border { Width = 88, Height = 32, Background = Brushes.Blue };
        var pages = new AnimatedContent
        {
            Source = ContentSource.From(transition, second => second ? b : a),
            ContentTransform = enter.TogetherWith(exit).Using(null),
            Margin = new Thickness(32, 0, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top
        };
        var fraction = .25;
        var gesture = new MutableContentTransform
        {
            Initial = new((effect, size) =>
            {
                if (!config.Manual) return;
                effect.Offset = new Vector(-size.Width * fraction, 0);
                effect.Alpha = 1 - fraction;
            }) { OffsetVelocityProvider = () => default(Vector) },
            Target = new((effect, size) =>
            {
                if (!config.Manual) return;
                effect.Offset = new Vector(size.Width * (1 - fraction), 0);
                effect.Alpha = fraction;
            }) { OffsetVelocityProvider = () => default(Vector) }
        };
        pages.MutableTransformSpec = _ => config.Manual || config.Recover ? gesture : null;
        host.Mount(new Grid { Background = Brushes.White, Children = { pages } });
        using var stop = new CancellationTokenSource();
        var run = transition.RunFrameCommittedAsync(host.Window.AnimationRoot, stop.Token);
        for (var frame = 0; frame <= 72; ++frame)
        {
            var time = frame * 16_000L;
            host.AdvanceTo(time);
            if (config.Interrupt)
            {
                if (frame == 2) state.AnimateTo(true);
                if (frame == (config.Recover ? 13 : 6)) state.Defer(false);
                if (frame == (config.Recover ? 24 : 11)) state.AnimateTo(false);
            }
            else
            {
                if (frame == 2) state.Defer(true);
                if (frame == 9) state.AnimateTo(config.Commit);
            }
            if (frame == (config.Interrupt ? 10 : 5))
            {
                fraction = .625;
                gesture.Invalidate();
            }
            host.Frame(time);
            if (frame is not (0 or 2 or 3 or 5 or 6 or 7 or 9 or 10 or 11 or 12 or 13 or 14 or 15 or 17 or 20 or 22 or 24 or 25 or 26 or 29 or 36 or 46 or 54 or 72)) continue;
            var id = $"frame-{frame}";
            writer.Submit(host.Snapshot(id, id, [new("pages", "content", null, [
                Measurement.Numeric("width", pages.Bounds.Width, "dip", definition: "content.visible-width"),
                Measurement.Flag("first", a.GetVisualParent() is not null),
                Measurement.Flag("second", b.GetVisualParent() is not null),
                Measurement.Flag("target", transition.TargetState),
                Measurement.Flag("pending", state.HasPendingTargetState)])]));
        }
        stop.Cancel();
        await run;
    }
}
