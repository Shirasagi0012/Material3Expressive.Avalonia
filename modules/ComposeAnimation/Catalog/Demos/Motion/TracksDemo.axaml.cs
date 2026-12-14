using Avalonia.Interactivity;
using Catalog.Framework;

namespace Catalog.Demos.Motion;

[Demo("motion/tracks", Title = "自定义布局 · 两种进度", Page = "布局动画", PageOrder = 3, Order = 4)]
internal partial class TracksDemo : DemoControlBase
{
    public TracksDemo(DemoContext context) : base(context)
    {
        InitializeComponent();
        AddDiagnostic("时钟位置", () => Timed.Bounds.Position, unit: "DIP");
        AddDiagnostic("外部位置", () => Scrub.Bounds.Position, unit: "DIP");
        AddDiagnostic("外部进度", () => Tracks.Fraction);
    }

    private void ChangeTarget(object? sender, RoutedEventArgs args) => Tracks.Expanded = !Tracks.Expanded;

    [DemoAction("上方按时间推进。下方由滑块直接采样，支持反向和停留。")]
    public async Task CompareClocks()
    {
        Progress.Value = 0;
        await AdvanceAsync(2);
        var first = Scrub.Bounds;
        Assert(Timed.Bounds.X == first.X, "两个起点横向对齐");
        Click(Toggle);
        Progress.Value = .75;
        UpdateLayout();
        var held = Scrub.Bounds;
        Assert(held.X > first.X && held.Width > first.Width, "滑块立即改变矩形");
        await AssertEventuallyAsync(() => Timed.Bounds.X >= held.X / 2, "上方沿时间轴前进");
        Assert(Timed.Bounds.X < held.X, "上方尚未追上下方");
        Assert(Scrub.Bounds == held, "没有新输入时下方保持原位");
        await CaptureAsync("independent");
        Progress.Value = .25;
        UpdateLayout();
        Assert(Scrub.Bounds.X < held.X, "后退滑块立即倒放");
        Progress.Value = 1;
        UpdateLayout();
        await AssertEventuallyAsync(() => Scrub.Bounds.X == Timed.Bounds.X && Scrub.Bounds.Size == Timed.Bounds.Size,
            "两个终点一致");
        await CaptureAsync("settled");
    }
}
