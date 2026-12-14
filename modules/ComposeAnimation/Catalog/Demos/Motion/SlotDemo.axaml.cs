using Avalonia;
using Avalonia.Interactivity;
using Catalog.Framework;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Catalog.Demos.Motion;

public sealed partial class SlotState : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Column))]
    public partial bool Expanded { get; set; }

    public int Column => Expanded ? 1 : 0;
}

[Demo("motion/slot", Title = "布局状态切换", Page = "布局动画", PageOrder = 3, Order = 2)]
internal partial class SlotDemo : DemoControlBase
{
    private readonly SlotState _state = new();

    public SlotDemo(DemoContext context) : base(context)
    {
        InitializeComponent();
        DataContext = _state;
        AddDiagnostic("卡片位置", () => Card.TranslatePoint(default, this), () => Slot.TranslatePoint(default, this), "DIP");
        AddDiagnostic("卡片宽度", () => Card.Bounds.Width, () => Slot.Bounds.Width, "DIP");
        AddDiagnostic("标签宽度", () => LabelCard.Bounds.Width, () => LabelSlot.Bounds.Width, "DIP");
    }

    private void SwitchLayout(object? sender, RoutedEventArgs args) => _state.Expanded = !_state.Expanded;

    [DemoAction("切换普通 Grid 的列和文字长度。在重新定向时检查卡片与标签的起点。")]
    public async Task Redirect()
    {
        await AdvanceAsync(2);
        var initial = LabelCard.Bounds.Width;
        var start = Card.TranslatePoint(default, this)!.Value;
        await CaptureAsync("initial");

        Click(Switch);
        UpdateLayout();
        var end = LabelSlot.Bounds.Width;
        Assert(end > initial && Card.Bounds.Width < Slot.Bounds.Width, "父级立即预留展开后的宽度");
        Assert(Math.Abs(TargetMark.Bounds.X - end - 8) < 1, "竖线位于目标右边界");
        await AssertEventuallyAsync(() => LabelCard.Bounds.Width >= (initial + end) / 2, "标签展开过半");
        var halfway = Card.TranslatePoint(default, this)!.Value;
        var labelWidth = LabelCard.Bounds.Width;
        Assert(halfway.X > start.X && halfway.X < Slot.TranslatePoint(default, this)!.Value.X, "卡片在两栏之间");
        Assert(labelWidth > initial && labelWidth < end, "标签已经开始展开");
        await CaptureAsync("in-flight");

        Click(Switch);
        UpdateLayout();
        Assert(Math.Abs(Card.TranslatePoint(default, this)!.Value.X - halfway.X) < 1, "反向时卡片位置连续");
        Assert(Math.Abs(LabelCard.Bounds.Width - labelWidth) < 1, "反向时标签宽度连续");
        await AssertEventuallyAsync(() => Card.TranslatePoint(default, this) == start, "卡片回到第一栏");
        await AssertEventuallyAsync(() => LabelCard.Bounds.Width == initial, "标签恢复自然宽度");
        await CaptureAsync("returned");
    }
}
