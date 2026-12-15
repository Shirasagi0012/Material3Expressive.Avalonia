using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Catalog.Framework;

namespace Catalog.Demos.LookaheadPages;

[Demo("lookahead/prediction", Title = "提前读出嵌套目标", Page = "预测布局", PageOrder = 6, Order = 0, Experimental = true)]
internal partial class PredictionDemo : DemoControlBase
{
    public PredictionDemo(DemoContext context) : base(context)
    {
        InitializeComponent();
        AddDiagnostic("面板宽度", () => Track.Bounds.Width, () => Body.TargetSize?.Width, "DIP");
        AddDiagnostic("标签位置", () => X(Label), () => X(Guide), "DIP");
    }

    private double X(Control part) => part.TranslatePoint(default, Root)!.Value.X;

    private void ResizePanel(object? sender, RoutedEventArgs args)
    {
        Body.TargetSize = new Size(Body.TargetSize!.Value.Width < 400 ? 504 : 160, 142);
    }

    [DemoAction("面板开始变宽前，内部的标签已经拥有完整终点。")]
    public async Task ReadAhead()
    {
        await AdvanceAsync(2);
        var first = X(Label);
        await CaptureAsync("initial");
        Click(Toggle);
        UpdateLayout();
        var target = Root.Snapshot!.Results[NestedTag].Bounds;
        Assert(X(Guide) == target.X && target.X > first, "轮廓使用子项相对面板的目标位置");
        Assert(X(Label) == first && Track.Bounds.Width == 160, "读取目标时仍呈现起点");
        await CaptureAsync("predicted");
        await AssertEventuallyAsync(() => Track.Bounds.Width == 504, "外层面板已展开");
        Assert(X(Label) > first && X(Label) < target.X, "标签保留独立的时间轴");
        Assert(X(Guide) == target.X, "呈现中轮廓继续指向终点");
        await CaptureAsync("approach");
        await AssertEventuallyAsync(() => Math.Abs(X(Label) - target.X) < 1, "标签落在最初预测的位置");
        await CaptureAsync("settled");
    }
}
