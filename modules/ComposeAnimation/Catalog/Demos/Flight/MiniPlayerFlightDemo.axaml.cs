using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Catalog.Framework;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using FlightSession = ComposeAnimation.Flight;

namespace Catalog.Demos.Flight;

[Demo("flight/mini-player", Title = "迷你播放器 · 多连接与三圈翻转", Page = "连接动画", PageOrder = 4, Order = 1)]
internal partial class MiniPlayerFlightDemo : DemoControlBase
{
    private static readonly TimeSpan ToggleDuration = TimeSpan.FromMilliseconds(600);
    private static readonly SpringSpec<double> MovementSpec = new(dampingRatio: 0.82, stiffness: 260, visibilityThreshold: 0.001);
    private static readonly DoubleConverter DoubleConverter = new();
    private static readonly CubicBezierEasing RotationEasing = new(0.42, 0, 0.58, 1);
    private static readonly string[] PercentLabels = [.. Enumerable.Range(0, 101).Select(static i => $"{i}%")];
    private static readonly IBrush VinylBodyBrush = new ImmutableSolidColorBrush(Color.Parse("#151519"));
    private static readonly IBrush VinylOuterGrooveBrush = new ImmutableSolidColorBrush(Color.Parse("#30FFFFFF"));
    private static readonly IBrush VinylInnerGrooveBrush = new ImmutableSolidColorBrush(Color.Parse("#25FFFFFF"));
    private static readonly IBrush VinylLabelBrush = new ImmutableSolidColorBrush(Color.Parse("#E05A47"));

    private readonly TargetBasedAnimation<double> _movement = new(MovementSpec, DoubleConverter, 0, 1);
    private readonly ScaleTransform _eqScale1 = new(1, 1);
    private readonly ScaleTransform _eqScale2 = new(1, 1);
    private readonly ScaleTransform _eqScale3 = new(1, 1);
    private readonly SolidColorBrush _liveBg = new();
    private readonly SolidColorBrush _liveBorder = new();
    private Control? _vinylFace;

    private FlightSession? _flight;
    private AnimationChildScope? _eqScope;
    private InfiniteTransition? _eqTransition;
    private bool _targetExpanded;
    private bool _updatingSlider;
    private int _displayedPercent = -1;
    private string _activeFace = "A";

    public MiniPlayerFlightDemo(DemoContext context) : base(context)
    {
        InitializeComponent();
        UpdateSliderDisplay(FullHost.Opacity);
        AddDiagnostic("进度", () => _flight?.Progress ?? FullHost.Opacity);
        AddDiagnostic("封面朝向", () => _activeFace);
        AddDiagnostic("状态", () => _flight is { IsPrepared: true } ? "飞行中" : (FullHost.Opacity == 1 ? "完整页" : "迷你条"));

        Stage.AttachedToVisualTree += OnAttached;
        Stage.DetachedFromVisualTree += OnDetached;
    }

    private void OnAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        StartEqualizerLoop();
    }

    private void OnDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        EndFlight();
        _targetExpanded = FullHost.Opacity == 1;
        StopEqualizerLoop();
    }

    private void StartEqualizerLoop()
    {
        StopEqualizerLoop();
        var scope = AnimationScope.Get(Stage).CreateChild("Equalizer");
        var infinite = new InfiniteTransition("Equalizer");
        _eqScope = scope;
        _eqTransition = infinite;

        var b1 = infinite.AnimateDouble(0.35, 1.0, new InfiniteRepeatableSpec<double>(
            new TweenSpec<double>(TimeSpan.FromMilliseconds(420)), RepeatMode.Reverse));
        var b2 = infinite.AnimateDouble(1.0, 0.25, new InfiniteRepeatableSpec<double>(
            new TweenSpec<double>(TimeSpan.FromMilliseconds(560)), RepeatMode.Reverse));
        var b3 = infinite.AnimateDouble(0.4, 0.95, new InfiniteRepeatableSpec<double>(
            new TweenSpec<double>(TimeSpan.FromMilliseconds(360)), RepeatMode.Reverse));

        EqBar1.RenderTransformOrigin = new RelativePoint(0.5, 1, RelativeUnit.Relative);
        EqBar2.RenderTransformOrigin = new RelativePoint(0.5, 1, RelativeUnit.Relative);
        EqBar3.RenderTransformOrigin = new RelativePoint(0.5, 1, RelativeUnit.Relative);
        EqBar1.RenderTransform = _eqScale1;
        EqBar2.RenderTransform = _eqScale2;
        EqBar3.RenderTransform = _eqScale3;
        scope.SubscribeValue(b1, v => _eqScale1.ScaleY = v);
        scope.SubscribeValue(b2, v => _eqScale2.ScaleY = v);
        scope.SubscribeValue(b3, v => _eqScale3.ScaleY = v);
        _ = infinite.RunAsync(scope);
    }

    private void StopEqualizerLoop()
    {
        _eqScope?.Dispose();
        _eqScope = null;
        _eqTransition?.Dispose();
        _eqTransition = null;
    }

    private FlightSession EnsureFlight()
    {
        if (_flight is { } existing) return existing;

        var flight = FlightSession.Create(Stage, initialProgress: FullHost.Opacity, overlay: FlightOverlay);

        // The card and cover share a spring. Only their geometry can overshoot.
        double Position(double progress) => _movement.GetValue(_movement.Duration * progress);

        // Reveal the hidden page together with the first frame of all three connections.
        flight.Alongside(ctx =>
        {
            var hidden = ctx.Opacity(FullHost.Opacity == 0 ? FullHost : MiniHost);
            return _ => hidden.Value = 1;
        });

        // Track 1: Single-control surface morph (real Width/Height, CornerRadius, Background, BorderBrush — zero stretch/crossfade)
        flight.Connect(MiniSurface, FullSurface, Shuttles.Create(ctx =>
        {
            var surfaceWidth = ctx.B.Property(Layoutable.WidthProperty);
            var surfaceHeight = ctx.B.Property(Layoutable.HeightProperty);
            var surfaceRadius = ctx.B.Property(Border.CornerRadiusProperty);
            var surfaceBg = ctx.B.Property(Border.BackgroundProperty);
            var surfaceBorder = ctx.B.Property(Border.BorderBrushProperty);

            var fromBg = ((ISolidColorBrush)MiniSurface.Background!).Color;
            var toBg = ((ISolidColorBrush)FullSurface.Background!).Color;
            var fromBorder = ((ISolidColorBrush)MiniSurface.BorderBrush!).Color;
            var toBorder = ((ISolidColorBrush)FullSurface.BorderBrush!).Color;
            var fromRadius = MiniSurface.CornerRadius.TopLeft;
            var toRadius = FullSurface.CornerRadius.TopLeft;
            _liveBg.Color = fromBg;
            _liveBorder.Color = fromBorder;

            return f =>
            {
                var t = ComposeEasings.LinearOutSlowIn.Ease(Math.Min(f.Progress / 0.8, 1));
                var rect = FlightSession.Lerp(f.A.Bounds, f.B.Bounds, Position(f.Progress));

                // Hide MiniSurface; morph the single live FullSurface in place with 1:1 translation.
                f.A.Opacity = 0;
                f.B.Opacity = 1;
                f.B.Transform = Matrix.CreateTranslation(rect.X, rect.Y);

                surfaceWidth.Value = rect.Width;
                surfaceHeight.Value = rect.Height;
                surfaceRadius.Value = new CornerRadius(fromRadius + (toRadius - fromRadius) * t);
                _liveBg.Color = LerpColor(fromBg, toBg, t);
                _liveBorder.Color = LerpColor(fromBorder, toBorder, t);
                surfaceBg.Value = _liveBg;
                surfaceBorder.Value = _liveBorder;
            };
        }));

        // Track 2: Cover 1080-degree 3D flip with a single shared vinyl back overlay (Snapshot -> Live)
        flight.Connect(FlightSession.Snapshot(MiniCover), FullCover, Shuttles.Create(ctx =>
        {
            var vinyl = _vinylFace ??= BuildVinylFace();
            var record = ctx.AddOverlay(vinyl, ctx.B.Bounds.Size);
            return f =>
            {
                var t = f.Progress;
                var angle = 1080.0 * RotationEasing.Ease(t);
                var phase = ((angle % 360.0) + 360.0) % 360.0;
                var back = phase >= 90.0 && phase < 270.0;
                var useA = angle < 540.0;
                var rect = FlightSession.Lerp(f.A.Bounds, f.B.Bounds, Position(t));

                // Use the native cover at A to avoid a bitmap sampling change on handoff.
                if (t == 0) f.A.OriginalOpacity = 1;
                f.A.Opacity = t != 0 && !back && useA ? 1 : 0;
                f.B.Opacity = !back && !useA ? 1 : 0;
                record.Opacity = back ? 1 : 0;
                _activeFace = back ? "背面唱片" : (useA ? "封面 A" : "封面 B");

                FlightLayer face = back ? record : (useA ? f.A : f.B);
                var displayAngle = back ? angle - 180.0 : angle;
                face.Transform = ProjectFlip(face.Size, rect, displayAngle);

                UpdateSliderDisplay(t, throttleSlider: true);
            };
        }));

        // Track 3: Title crossfade keeping natural text aspect ratio (translate centers, no vertical stretch)
        flight.Connect(MiniTitle, FullTitle, f =>
        {
            var t = ComposeEasings.FastOutSlowIn.Ease(f.Progress);
            var cx = f.A.Bounds.Center.X + (f.B.Bounds.Center.X - f.A.Bounds.Center.X) * t;
            var cy = f.A.Bounds.Center.Y + (f.B.Bounds.Center.Y - f.A.Bounds.Center.Y) * t;
            f.A.Transform = Matrix.CreateTranslation(cx - f.A.Size.Width / 2, cy - f.A.Size.Height / 2);
            f.B.Transform = Matrix.CreateTranslation(cx - f.B.Size.Width / 2, cy - f.B.Size.Height / 2);
            f.A.Opacity = 1 - ComposeEasings.FastOutLinearIn.Ease(Math.Min(f.Progress / 0.3, 1));
            f.B.Opacity = ComposeEasings.LinearOutSlowIn.Ease(Math.Clamp((f.Progress - 0.4) / 0.45, 0, 1));
        });

        _flight = flight;
        return flight;
    }

    private void OnToggleClick(object? sender, RoutedEventArgs e)
    {
        _targetExpanded = !_targetExpanded;
        _ = AnimateToTargetAsync(_targetExpanded ? 1.0 : 0.0);
    }

    private void OnScrubPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != Slider.ValueProperty || _updatingSlider) return;
        _ = SeekAsync(Scrub.Value);
    }

    private async Task SeekAsync(double progress)
    {
        var flight = EnsureFlight();
        if (!flight.IsPrepared)
            await flight.PrepareAsync();
        if (!ReferenceEquals(_flight, flight) || !flight.IsPrepared) return;

        flight.Seek(progress);
        _targetExpanded = progress >= 0.5;
        UpdateSliderDisplay(progress);
    }

    private async Task AnimateToTargetAsync(double target)
    {
        var flight = EnsureFlight();
        var reason = await flight.AnimateToAsync(target, ToggleDuration);
        if (reason != AnimationEndReason.Finished || !ReferenceEquals(_flight, flight))
            return;

        // Commit business visibility before disposing the Flight session.
        FullHost.Opacity = target >= 0.5 ? 1 : 0;
        MiniHost.Opacity = target >= 0.5 ? 0 : 1;
        EndFlight();
        UpdateSliderDisplay(target);
    }

    private void EndFlight()
    {
        _flight?.Dispose();
        _flight = null;
    }

    private void UpdateSliderDisplay(double progress, bool throttleSlider = false)
    {
        var percent = Math.Clamp((int)Math.Round(progress * 100), 0, 100);
        var percentChanged = percent != _displayedPercent;
        var updateSlider = !throttleSlider || percentChanged || progress is 0 or 1;
        if (!percentChanged && !updateSlider) return;

        _updatingSlider = true;
        try
        {
            if (updateSlider && Scrub.Value != progress)
                Scrub.Value = progress;
            if (percentChanged)
            {
                _displayedPercent = percent;
                ProgressLabel.Text = PercentLabels[percent];
            }
        }
        finally
        {
            _updatingSlider = false;
        }
    }

    private static Control BuildVinylFace()
    {
        var grid = new Grid();
        grid.Children.Add(new Ellipse { Fill = VinylBodyBrush });
        grid.Children.Add(new Ellipse { Margin = new Thickness(18), Stroke = VinylOuterGrooveBrush, StrokeThickness = 1.5 });
        grid.Children.Add(new Ellipse { Margin = new Thickness(38), Stroke = VinylInnerGrooveBrush, StrokeThickness = 1.5 });
        grid.Children.Add(new Ellipse { Width = 54, Height = 54, Fill = VinylLabelBrush });
        grid.Children.Add(new Ellipse { Width = 14, Height = 14, Fill = VinylBodyBrush });
        return new Border
        {
            CornerRadius = new CornerRadius(999),
            ClipToBounds = true,
            Child = grid,
        };
    }

    private static Color LerpColor(Color from, Color to, double t) => Color.FromArgb(
        (byte)Math.Round(from.A + (to.A - from.A) * t),
        (byte)Math.Round(from.R + (to.R - from.R) * t),
        (byte)Math.Round(from.G + (to.G - from.G) * t),
        (byte)Math.Round(from.B + (to.B - from.B) * t));

    private static Matrix ProjectFlip(Size sourceSize, Rect targetRect, double angleDegrees)
    {
        var sx = sourceSize.Width > 0 ? targetRect.Width / sourceSize.Width : 0;
        var sy = sourceSize.Height > 0 ? targetRect.Height / sourceSize.Height : 0;
        var (sin, cos) = Math.SinCos(angleDegrees * (Math.PI / 180.0));
        var perspectiveY = new Matrix(cos, 0, sin / 620.0, 0, 1, 0, 0, 0, 1);
        return
            Matrix.CreateTranslation(-sourceSize.Width / 2, -sourceSize.Height / 2) *
            Matrix.CreateScale(sx, sy) *
            perspectiveY *
            Matrix.CreateTranslation(targetRect.Center.X, targetRect.Center.Y);
    }

    [DemoAction("展开迷你播放器、定位至 43% 观察停留态，再反向收起。")]
    public async Task ExpandScrubAndReverse()
    {
        await AdvanceAsync(2);
        var flight = EnsureFlight();
        await flight.PrepareAsync();
        Assert(MiniCover.Opacity == 1 && flight.Progress == 0, "起飞首帧显示原位封面");

        flight.Seek(0.5);
        await AdvanceAsync(1);
        Assert(_activeFace == "背面唱片" && MiniCover.Opacity == 0, "540° 时显示自定义背面唱片");
        await CaptureAsync("vinyl-back");

        Scrub.Value = 0.43;
        await AdvanceAsync(4);
        Assert(Math.Abs(flight.Progress - 0.43) < 1e-4, "停留在 43% 进度");
        await CaptureAsync("scrub-43");
        Assert(!flight.IsRunning, "拖动暂停时保留当前画面");

        Click(Toggle);
        await AssertEventuallyAsync(() => _flight is null && FullHost.Opacity == 1, "展开并完成交接");
        await CaptureAsync("expanded");

        Click(Toggle);
        var closing = _flight;
        Assert(closing is { IsPrepared: true, Progress: 1 } && FullCover.Opacity == 1, "收起首帧从完整页开始");
        await CaptureAsync("closing-start");
        await AssertEventuallyAsync(() => _flight is { Progress: > 0 and < 0.6 }, "收起经过中间帧");
        await CaptureAsync("closing-mid");
        await AssertEventuallyAsync(() => _flight is null && MiniHost.Opacity == 1, "收起并恢复迷你条");
        Assert(closing?.Progress == 0 && Scrub.Value == 0 && FullHost.Opacity == 0 && MiniCover.Opacity == 1, "进度回到 0 并隐藏完整页");
        await CaptureAsync("collapsed");
    }
}
