using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Catalog.Framework;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using FlightSession = ComposeAnimation.Flight;

namespace Catalog.Demos.Flight;

[Demo("flight/shelf-flip", Title = "唱片架翻面 · 快照脱裁与原位封面渐显", Page = "连接动画", PageOrder = 4, Order = 2)]
internal partial class ShelfFlipFlightDemo : DemoControlBase
{
    private static readonly TimeSpan OpenDuration = TimeSpan.FromMilliseconds(600);
    private static readonly TimeSpan CloseDuration = TimeSpan.FromMilliseconds(420);
    private static readonly SpringSpec<double> ShelfSpringSpec = new(dampingRatio: 0.82, stiffness: 260, visibilityThreshold: 0.001);
    private static readonly DoubleConverter DoubleConverter = new();
    private static readonly CubicBezierEasing FlipEasing = new(0.2, 0.0, 0.0, 1.0);

    private const double OpenShelfOffset = -36;
    private readonly TargetBasedAnimation<double> _shelfSpring = new(ShelfSpringSpec, DoubleConverter, 0, 1);
    private readonly TranslateTransform _openShelfTransform = new(OpenShelfOffset, 0);
    private FlightSession? _flight;
    private bool _targetOpen;

    public ShelfFlipFlightDemo(DemoContext context) : base(context)
    {
        InitializeComponent();
        AddDiagnostic("进度", () => _flight?.Progress ?? SpreadHost.Opacity);
        AddDiagnostic("原位封面透明度", () => Jacket.Opacity);
        AddDiagnostic("详情页透明度", () => SpreadHost.Opacity);

        KeyDown += OnKeyDown;
        DetachedFromVisualTree += (_, _) =>
        {
            EndFlight();
            _targetOpen = SpreadHost.Opacity == 1;
        };
    }

    private FlightSession EnsureFlight()
    {
        if (_flight is { } existing) return existing;

        var flight = FlightSession.Create(Stage, initialProgress: SpreadHost.Opacity);
        flight.Alongside(ctx =>
        {
            var slideStart = 255.0 / OpenDuration.TotalMilliseconds;
            var spreadHost = ctx.Opacity(SpreadHost);
            var scrim = ctx.Opacity(Scrim);
            var shelfShift = ctx.RelativeTransform(Shelf);
            var overviewSlide = ctx.RelativeTransform(Overview);
            return t =>
            {
                var shift = _shelfSpring.GetValue(_shelfSpring.Duration * t);
                var slideProgress = Math.Max(0, (t - slideStart) / (1 - slideStart));
                var slide = _shelfSpring.GetValue(_shelfSpring.Duration * slideProgress);
                spreadHost.Value = 1;
                scrim.Value = 0.45 * Math.Clamp(shift, 0, 1);
                shelfShift.Value = Matrix.CreateTranslation(OpenShelfOffset * shift, 0);
                overviewSlide.Value = Matrix.CreateTranslation(-188.0 * (1.0 - slide), 0);
            };
        });
        flight.Connect(FlightSession.Snapshot(Jacket), Spread, Shuttles.Create(ctx =>
        {
            return f =>
            {
                var t = f.Progress;
                var ms = t * OpenDuration.TotalMilliseconds;
                var eased = FlipEasing.Ease(t);

                var angle = 180.0 * eased;
                var showBack = angle >= 90.0;
                // Exclude the shelf's committed offset at B while tracking any scrolling.
                var rect = FlightSession.Lerp(ctx.MeasureBounds(Jacket), f.B.Bounds, eased);

                // Let the scroll viewport clip the real jacket at the handoff.
                f.A.Opacity = t == 0 || showBack ? 0 : 1;
                f.B.Opacity = showBack ? 1 : 0;

                var active = showBack ? f.B : f.A;
                var displayAngle = showBack ? angle - 180.0 : angle;
                var sx = active.Size.Width > 0 ? rect.Width / active.Size.Width : 0;
                var sy = active.Size.Height > 0 ? rect.Height / active.Size.Height : 0;
                var (sin, cos) = Math.SinCos(displayAngle * (Math.PI / 180.0));
                var perspectiveY = new Matrix(cos, 0, sin / 700.0, 0, 1, 0, 0, 0, 1);
                active.Transform =
                    Matrix.CreateTranslation(-active.Size.Width / 2, -active.Size.Height / 2) *
                    Matrix.CreateScale(sx, sy) *
                    perspectiveY *
                    Matrix.CreateTranslation(rect.Center.X, rect.Center.Y);

                // 450-600 ms: fade the original jacket back in behind the spread.
                if (t == 0)
                    f.A.OriginalOpacity = 1;
                else if (ms >= 450.0)
                    f.A.OriginalOpacity = Math.Clamp((ms - 450.0) / 150.0, 0, 1);
            };
        }));

        _flight = flight;
        return flight;
    }

    private void OnOpenCloseClick(object? sender, RoutedEventArgs e)
    {
        _targetOpen = !_targetOpen;
        _ = RunToAsync(_targetOpen);
    }

    private void OnReverseClick(object? sender, RoutedEventArgs e)
    {
        _targetOpen = false;
        _ = RunToAsync(false);
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && (_targetOpen || _flight is not null))
        {
            e.Handled = true;
            _targetOpen = false;
            _ = RunToAsync(false);
        }
    }

    private async Task RunToAsync(bool open)
    {
        var flight = EnsureFlight();
        var reason = await flight.AnimateToAsync(open ? 1.0 : 0.0, open ? OpenDuration : CloseDuration);
        if (reason != AnimationEndReason.Finished || !ReferenceEquals(_flight, flight))
            return;

        SpreadHost.Opacity = open ? 1 : 0;
        SpreadHost.IsHitTestVisible = open;
        Scrim.Opacity = open ? 0.45 : 0;
        Shelf.RenderTransform = open ? _openShelfTransform : null;
        EndFlight();
    }

    private void EndFlight()
    {
        _flight?.Dispose();
        _flight = null;
    }

    [DemoAction("打开专辑卡片并中途反向收回，检查快照脱裁与原位封面透明度恢复。")]
    public async Task FlipAndReverseMidFlight()
    {
        await AdvanceAsync(2);
        Click(OpenClose);
        Assert(_flight is { IsPrepared: true, Progress: 0 } && Jacket.Opacity == 1, "起飞首帧保留封面的原位裁剪");
        await AssertEventuallyAsync(() => _flight is { IsPrepared: true } && _flight.Progress >= 0.4, "进入翻面中段");
        await CaptureAsync("mid-flip");

        Click(ReverseMid);
        await AssertEventuallyAsync(() => _flight is null && SpreadHost.Opacity == 0, "中途反向并完整收回");
        Assert(Math.Abs(Jacket.Opacity - 1.0) < 1e-4, "释放后原位封面透明度恢复为 1");
        await CaptureAsync("returned");

        Click(OpenClose);
        await AssertEventuallyAsync(() => _flight is null && SpreadHost.Opacity == 1, "展开后交接到详情页");
        Assert(Shelf.RenderTransform?.Value.M31 == OpenShelfOffset, "唱片架保留展开末帧位移");
        await CaptureAsync("expanded");
        Click(OpenClose);
        var closing = _flight;
        Assert(closing is { IsPrepared: true, Progress: 1 } && Spread.Opacity == 1, "收起首帧从详情页开始");
        Assert(Shelf.RenderTransform?.Value.M31 == OpenShelfOffset, "收起时位移不叠加");
        await CaptureAsync("closing-start");
        await AssertEventuallyAsync(() => _flight is { Progress: > 0 and < 0.5 }, "收起经过中间帧");
        await CaptureAsync("closing-mid");
        await AssertEventuallyAsync(() => _flight is null && SpreadHost.Opacity == 0, "收起后回到唱片架");
        Assert(closing?.Progress == 0 && Shelf.RenderTransform is null && Jacket.Opacity == 1 && Scrim.Opacity == 0, "恢复封面、唱片架与遮罩");
        await CaptureAsync("collapsed");
    }
}
