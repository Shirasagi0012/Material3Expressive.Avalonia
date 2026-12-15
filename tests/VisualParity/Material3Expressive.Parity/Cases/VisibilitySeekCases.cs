using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ComposeAnimation;
using ComposeAnimation.Runtime;

namespace Material3Expressive.Parity;

public sealed record VisibilitySeekConfig(bool Entering, bool Slide = false);

[ParitySuite("visibility-seek")]
public sealed class VisibilitySeekCases
{
    public static IEnumerable<CaseData<VisibilitySeekConfig>> Configurations()
    {
        yield return new("dynamic.enter", "Seek A to B then C while both targets are visible", new(true));
        yield return new("dynamic.exit", "Seek A to B then C while both targets are hidden", new(false));
        yield return new("dynamic.combined", "Register a fade and slide on the same seek", new(true, true));
    }

    [ParityScenario("redirect", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<VisibilitySeekConfig>();
        var state = new SeekableTransitionState<int>(0);
        using var transition = new Transition<int>(state);
        var spec = new TweenSpec<double>(TimeSpan.FromMilliseconds(100), easing: new LinearEasing());
        var progress = transition.AnimateFloat(s => s,
            _ => new TweenSpec<float>(TimeSpan.FromMilliseconds(100), easing: new LinearEasing()));
        await using var host = new AvaloniaHost(writer, 96, 64);
        var visibility = new AnimatedVisibility
        {
            Source = VisibilitySource.From(transition, s => (s != 0) == config.Entering),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            Enter = new FadeIn { Spec = spec }, Exit = new FadeOut { Spec = spec },
            Content = new Border { Width = 64, Height = 48, Background = Brushes.Blue }
        };
        if (config.Slide)
        {
            var offsetSpec = new TweenSpec<Vector>(TimeSpan.FromMilliseconds(100), easing: new LinearEasing());
            visibility.Enter += new SlideIn { InitialOffsetRatio = new Vector(.5, 0), Spec = offsetSpec };
            visibility.Exit += new SlideOut { TargetOffsetRatio = new Vector(.5, 0), Spec = offsetSpec };
        }
        host.Mount(new Border { Background = Brushes.White, Child = visibility });
        var scope = host.Window.AnimationRoot;
        Task<bool>? operation = null;
        for (var frame = 0; frame <= 22; ++frame)
        {
            var time = frame * 16_000L;
            host.AdvanceTo(time);
            switch (frame)
            {
                case 2: operation = state.SeekToAsync(scope, 1, .25); break;
                case 6: operation = state.SeekToAsync(scope, 2, .5); break;
                case 14: operation = state.AnimateToAsync(scope); break;
            }
            host.Frame(time);
            if (operation?.IsFaulted == true) await operation;
            if (frame is not (0 or 2 or 3 or 5 or 6 or 7 or 8 or 10 or 11 or 12 or 13 or 15 or 17 or 19 or 22)) continue;
            var id = $"frame-{frame}";
            writer.Submit(host.Snapshot(id, id, [new("motion", "visibility", null, [
                Measurement.Flag("present", visibility.IsContentPresent),
                Measurement.Numeric("fraction", state.Fraction, "ratio"),
                Measurement.Numeric("progress", progress.Value, "ratio"),
                Measurement.Numeric("duration", transition.TotalDuration.TotalMilliseconds, "ms")])]));
        }
    }
}
