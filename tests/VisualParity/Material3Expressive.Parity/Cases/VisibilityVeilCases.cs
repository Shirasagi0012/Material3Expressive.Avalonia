using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ComposeAnimation;
using ComposeAnimation.Runtime;

namespace Material3Expressive.Parity;

public sealed record VisibilityVeilConfig(bool Parent, bool Clipped);

[ParitySuite("visibility-veil")]
public sealed class VisibilityVeilCases
{
    public static IEnumerable<CaseData<VisibilityVeilConfig>> Configurations()
    {
        foreach (var parent in new[] { false, true })
        foreach (var clipped in new[] { false, true })
        {
            var id = $"dynamic.{(parent ? "parent" : "local")}.{(clipped ? "size" : "fade")}";
            yield return new(id, "Draw an entering and exiting veil with a simultaneous fade", new(parent, clipped));
        }
    }

    [ParityScenario("layer", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<VisibilityVeilConfig>();
        await using var host = new AvaloniaHost(writer, 112, 80);
        static TweenSpec<T> Linear<T>() => new(TimeSpan.FromMilliseconds(160), easing: new LinearEasing());
        var visibility = new AnimatedVisibility
        {
            Visible = false, TargetCommitPhase = AnimationCommitPhase.AfterFrame,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Content = new Border { Width = 64, Height = 48, Background = Brushes.Blue },
            Enter = new UnveilIn { Spec = Linear<Color>(), InitialColor = Color.FromUInt32(0xC0FF4000), MatchParentSize = config.Parent }
                + new FadeIn { Spec = Linear<double>() },
            Exit = new VeilOut { Spec = Linear<Color>(), TargetColor = Color.FromUInt32(0x80208000), MatchParentSize = config.Parent }
                + new FadeOut { Spec = Linear<double>() }
        };
        if (config.Clipped)
        {
            visibility.Enter += new ExpandIn { Spec = Linear<Size>(), ExpandFrom = VisibilityAlignment.Center };
            visibility.Exit += new ShrinkOut { Spec = Linear<Size>(), ShrinkTowards = VisibilityAlignment.Center };
        }
        host.Mount(new Grid { Background = Brushes.White, Children = { visibility } });
        for (var frame = 0; frame <= 28; ++frame)
        {
            var time = frame * 16_000L;
            host.AdvanceTo(time);
            if (frame == 2) visibility.Visible = true;
            if (frame == 15) visibility.Visible = false;
            host.Frame(time);
            if (frame is not (0 or 2 or 3 or 5 or 8 or 11 or 13 or 15 or 16 or 18 or 21 or 24 or 27 or 28)) continue;
            var id = $"frame-{frame}";
            writer.Submit(host.Snapshot(id, id, [new("motion", "visibility", null, [
                Measurement.Flag("present", visibility.IsContentPresent)])]));
        }
    }
}
