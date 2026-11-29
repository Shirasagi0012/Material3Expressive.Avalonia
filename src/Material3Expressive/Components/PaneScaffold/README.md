# 自适应窗格

`PaneScaffoldDirective` 根据窗口大小、姿态和铰链计算可用分区、间距及窗格首选尺寸。

## 基础用法

```csharp
var info = WindowAdaptiveInfo.Calculate(window);
var directive = PaneScaffoldDirective.Calculate(info);
```

在窗口大小或设备姿态改变时重新计算。Catalog 的 **Adaptive navigation** 窗口显示当前可用的行列数，并允许切换桌面折叠姿态。

## 变体与属性

常规策略在 Compact 和 Medium 宽度使用一列，Expanded 使用两列，Large 及 ExtraLarge 使用三列。多列间距为 24 DIP。桌面折叠姿态允许上下两行；单列且高度为 Expanded 时也允许两行。需要在 Medium 宽度提前使用两列时调用 `CalculateWithTwoPanesOnMediumWidth`。

## 内容槽与定制

可用 C# 的 `with` 在默认值或计算结果上调整，例如 `directive with { DefaultPanePreferredWidth = 300 }`。通过 `HingePolicy` 选择避让分隔铰链、遮挡铰链、所有竖直铰链或忽略铰链。

## 使用限制与注意事项

`ExcludedBounds` 使用窗口坐标及 DIP；宿主提供铰链信息。表中行列数表示可用分区上限，实际显示的窗格还取决于目的地和适配策略。[维护说明](INTERNALS.md)
