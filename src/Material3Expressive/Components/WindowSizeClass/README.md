# WindowSizeClass

按窗口客户区的 DIP 尺寸选择布局。宽度在 600、840 DIP 进入 Medium、Expanded，高度对应 480、900 DIP。两个轴独立计算，断点本身属于较大的分类。

```csharp
void UpdateLayoutClass(Window window)
{
    var size = WindowSizeClass.Calculate(window);
    wideRail.IsVisible = size.WidthSizeClass >= WindowWidthSizeClass.Medium
        && size.HeightSizeClass >= WindowHeightSizeClass.Medium;
}
```

首次打开和窗口尺寸变化时重新计算。已有客户区尺寸的宿主也可以直接调用 `CalculateFromSize(size)`。可分别传入支持的宽度和高度分类集合；窗口小于全部可用断点时选用集合中最小的分类。Catalog 的 Adaptive navigation 窗口随调整尺寸显示当前分类。
