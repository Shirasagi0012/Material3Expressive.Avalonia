using Avalonia.Controls;
using ComposeAnimation.Runtime;

namespace ComposeAnimation.Test;

// Compile-only samples quoted by docs/usage. Each class mirrors one document; keep them in sync.

/// <summary>docs/usage/migration-from-visual-animation-scope.md, section 2 ("新 · New").</summary>
internal sealed class MigrationSamples : Border
{
    private static readonly TweenSpec<float> Spec = new(TimeSpan.FromMilliseconds(200));
    private readonly Animatable<float> _alpha = new(new FloatConverter(), 0f, VisibilityThresholds.Float);

    private void Animate(float target) => _ = _alpha.AnimateToAsync(AnimationScope.Get(this), target, Spec);

    // Former `{ IsEnding: false }` guard on a stored scope.
    private static bool IsLive(AnimationScope scope) => !scope.Lifetime.IsCancellationRequested;
}

/// <summary>docs/usage/animation-scope.md samples.</summary>
internal static class AnimationScopeSamples
{
    public static void Hover(Button button, Action<double> setLayerOpacity)
    {
        var motion = AnimationScope.Get(button);
        var alpha = Animatable.Create(0d, label: "State layer");
        motion.SubscribeValue(alpha, setLayerOpacity);
        _ = motion.Launch(ct => alpha.AnimateToAsync(motion, .12,
            new TweenSpec<double>(TimeSpan.FromMilliseconds(75)), cancellationToken: ct), "Hover");
        AnimationScope.AddScopeChangedHandler(button, (_, e) =>
        {
            if (e.NewScope is { } scope) _ = alpha.AnimateToAsync(scope, .12);
        });
    }

    public static async Task Ripple(AnimationScope motion, Action<double> setRadius)
    {
        using var ripple = motion.CreateChild("Ripple");
        var radius = Animatable.Create(0d);
        ripple.SubscribeValue(radius, setRadius);
        await ripple.Launch(ct => radius.AnimateToAsync(ripple, 100, cancellationToken: ct), "Grow");
    }

    public static async Task Speed(Border demo)
    {
        AnimationScope.SetDurationScale(demo, 4);
        await Animated.SnapToTargetAsync(demo, Avalonia.Visual.OpacityProperty);
    }
}

/// <summary>docs/usage/animated-state.md: public factories and template connection lifetime.</summary>
internal sealed class AnimatedStateSamples : Avalonia.Controls.Primitives.TemplatedControl
{
    private readonly AnimatedState<double> _opacity;
    private IDisposable? _connection;

    public AnimatedStateSamples() => _opacity = AnimatedState.Create(this, 1d, label: "Content opacity");

    protected override void OnApplyTemplate(Avalonia.Controls.Primitives.TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _connection?.Dispose();
        _connection = e.NameScope.Find<Border>("PART_Content") is { } target
            ? _opacity.Bind(target, Avalonia.Visual.OpacityProperty) : null;
    }

    public void Update(bool active) => _opacity.UpdateTarget(active ? 1 : .4,
        new TweenSpec<double>(TimeSpan.FromMilliseconds(150)));
}

/// <summary>docs/usage/components/flight.md: basic and stateful shuttle samples.</summary>
internal static class FlightSamples
{
    public static async Task PlayOnce(Control stage, Control miniPlayer, Control fullPlayer, Action showFull)
    {
        using var flight = Flight.Create(stage);
        flight.Connect(miniPlayer, fullPlayer, Shuttles.MoveB(
            new SpringSpec<double>(dampingRatio: 0.82, stiffness: 260)));

        var end = await flight.AnimateToAsync(1, TimeSpan.FromMilliseconds(600));
        if (end == AnimationEndReason.Finished)
            showFull();
    }

    public static async Task CloseOnce(Control stage, Panel plane, Control jacket, Control spread,
        FlightShuttle albumFlip, TimeSpan closeDuration, Action showShelf)
    {
        using var flight = Flight.Create(stage, initialProgress: 1, overlay: plane);
        flight.Connect(Flight.Snapshot(jacket), spread, albumFlip);
        var end = await flight.AnimateToAsync(0, closeDuration);
        if (end == AnimationEndReason.Finished)
            showShelf();
    }

    public static async Task ScrubWithOverlay(Control stage, Panel overlay, Control jacket, Border spread, Control shelf, Control scrim)
    {
        using var flight = Flight.Create(stage, overlay);
        flight.Alongside(ctx =>
        {
            var dim = ctx.Opacity(scrim);
            var shift = ctx.RelativeTransform(shelf);
            return progress =>
            {
                dim.Value = 0.45 * Math.Min(progress / 0.6, 1);
                shift.Value = Avalonia.Matrix.CreateTranslation(-36 * ComposeEasings.FastOutSlowIn.Ease(progress), 0);
            };
        });
        flight.Connect(Flight.Snapshot(jacket), spread, Shuttles.Create(ctx =>
        {
            var badge = ctx.AddOverlay(new Border(), ctx.A.Bounds.Size);
            var radius = ctx.B.Property(Border.CornerRadiusProperty);
            var curve = new TargetBasedAnimation<Avalonia.CornerRadius>(
                new TweenSpec<Avalonia.CornerRadius>(TimeSpan.FromMilliseconds(300)),
                new CornerRadiusConverter(), new Avalonia.CornerRadius(12), spread.CornerRadius);
            return f =>
            {
                var t = f.Progress;
                var rect = Flight.Lerp(f.A.Bounds, f.B.Bounds, t);
                radius.Value = curve.GetValue(curve.Duration * t);
                f.A.Place(rect);
                f.B.Place(rect);
                f.A.Opacity = 1 - t;
                f.B.Opacity = t;
                if (t > 0.75) f.A.OriginalOpacity = (t - 0.75) / 0.25;
                badge.Place(rect);
            };
        }));

        await flight.PrepareAsync();
        flight.Seek(0.43);
    }
}
