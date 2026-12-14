using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Catalog.Framework;
using ComposeAnimation;

namespace Catalog.Demos.Motion;

public sealed record Tile(string Letter, IBrush Fill);

[Demo("motion/items", Title = "容器索引重排", Page = "布局动画", PageOrder = 3, Order = 3)]
internal partial class ItemsDemo : DemoControlBase
{
    private readonly ObservableCollection<Tile> _items =
    [
        new("A", Brush.Parse("#15675E")),
        new("B", Brush.Parse("#665C96")),
        new("C", Brush.Parse("#945431")),
        new("D", Brush.Parse("#305F91")),
        new("E", Brush.Parse("#9E4858")),
        new("F", Brush.Parse("#576D39"))
    ];

    public ItemsDemo(DemoContext context) : base(context)
    {
        InitializeComponent();
        Tiles.ItemsSource = _items;
        AddDiagnostic("排列顺序", () => string.Join("  ", _items.Select(t => t.Letter)));
    }

    private void RotateItems(object? sender, RoutedEventArgs e) => _items.Move(0, _items.Count - 1);

    [DemoAction("移动首个数据项，保留的邻居从原始格子移向新位置。")]
    public async Task Reorder()
    {
        await AdvanceAsync(2);
        await CaptureAsync("initial");
        var neighbor = (MotionSlot)Tiles.ContainerFromIndex(1)!;
        var content = neighbor.Child!;
        var from = content.TranslatePoint(default, Tiles)!.Value;
        Click(Rotate);
        await AssertEventuallyAsync(() => content.TranslatePoint(default, Tiles)!.Value.X <= from.X / 2, "邻居移过一半");
        Assert(ReferenceEquals(neighbor, Tiles.ContainerFromIndex(0)), "保留第二项的原容器");
        var current = content.TranslatePoint(default, Tiles)!.Value;
        var target = neighbor.TranslatePoint(default, Tiles)!.Value;
        Assert(current.X > target.X && current.X < from.X, "邻居正在补位");
        await CaptureAsync("moving");
        await AssertEventuallyAsync(() => content.TranslatePoint(default, Tiles) == target, "邻居到达第一格");
        await CaptureAsync("settled");
    }
}
