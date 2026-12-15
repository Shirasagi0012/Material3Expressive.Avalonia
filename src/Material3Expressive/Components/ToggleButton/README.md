# ToggleButton

使用 Avalonia 原生 `ToggleButton` 表达可开关的操作，Material 主题提供 Filled、Tonal、Elevated、Outlined
四种外观及选中/按压形状。先完成[公共接入](../../../../docs/GETTING_STARTED.md)。
维护依据和差异边界见 [INTERNALS](INTERNALS.md)。

## 最小示例

在已加载 Material 主题的应用中：

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia">
  <ToggleButton Content="固定" IsChecked="True" />
</UserControl>
```

默认 Filled/Small；后续片段沿用上述命名空间。

## 外观、尺寸与状态

| 外观 | `Theme` 资源 |
| --- | --- |
| Filled（默认） | `MaterialFilledToggleButtonTheme` |
| Tonal | `MaterialTonalToggleButtonTheme` |
| Elevated | `MaterialElevatedToggleButtonTheme` |
| Outlined | `MaterialOutlinedToggleButtonTheme` |

```xml
<ToggleButton Content="固定" Classes="medium"
              Theme="{StaticResource MaterialTonalToggleButtonTheme}"
              IsChecked="{Binding IsPinned, Mode=TwoWay}"
              Command="{Binding SavePinCommand}" />
```

假设 `DataContext` 提供可写 `IsPinned` 与 `ICommand` `SavePinCommand`；编译绑定需声明 `x:DataType`。
原生控件先切换状态再发 `Click`/`Command`，`IsChecked` 默认双向绑定。
本轮授权调整了选色的显示时机。读取当前状态仍用 `IsChecked`，读取目标色仍用按钮自身的
`Background` 和 `Foreground`。若在回调中采集模板的实际颜色，等到下一动画帧。
同帧多次切换只显示最终值。
可用 `Click="OnPinClick"` 连接 code-behind 处理器。Enter 按下激活，`Space` 默认松开激活。
`IsChecked=null` 按未选中绘制；`IsThreeState` 是原生扩展，不代表另一种 Material 选中外观。
禁用使用 `IsEnabled=false`，禁用颜色不再区分选中。

默认 Small 不设 class，其他用 `xsmall` / `medium` / `large` / `xlarge`；一次选择一档。
容器最小高分别 32/40/56/96/136 DIP，外层默认预留至少 48 DIP 布局空间，不是鼠标目标扩展。
[Compact](../../../../docs/COMPACT_DENSITY.md) 沿用 Button 的五档尺寸，容器最小高为 26/30/36/48/64 DIP，交互布局下限为 28 DIP。
本族没有普通 Button 的 58 DIP 默认最小宽度；显式尺寸和 `MinWidth`/`MinHeight` 保留调用方约束。

## 标签、图标与圆角

`Content`/`ContentTemplate` 是标签槽，自动字符串复用 Button 的排版。图标使用共享的
`MaterialButton.Icon` / `IconTemplate` 附加槽，尺寸盒与间距跟随当前尺寸；模板-only 也算图标内容：

```xml
<ToggleButton Content="收藏">
  <m3:MaterialButton.Icon>
    <m3:MaterialSymbol Symbol="Favorite" />
  </m3:MaterialButton.Icon>
</ToggleButton>
```

旧的 `ToggleButtonAppearance.Icon` / `IconTemplate` 仍作为兼容别名，和 `MaterialButton` 属性是同一份
Avalonia 属性身份；新代码建议使用共享名称。两种写法不要同时设置。Icon-only 不会额外占标签间距；
`MaterialSymbol` 继承内容色，自定义图形需自行绑定前景色。
本族默认就有形变：按压目标优先于选中目标，选中优先于静止圆角。

```xml
<ToggleButton Content="固定" CornerRadius="20"
              m3:ToggleButtonAppearance.CheckedCornerRadius="12"
              m3:MaterialButton.PressedCornerRadius="6" />
```

静止用原生 `CornerRadius`，选中用 `CheckedCornerRadius`，按压复用 `MaterialButton.PressedCornerRadius`。
Small 默认按压角为 8 DIP，示例将其覆盖为 6 DIP。普通用户 Style、局部值或绑定优先于尺寸默认值。若需完全固定圆角，将静止和选中设为相同值，
并将 `PressedCornerRadius` 设为 `{x:Null}`。

使用 `MaterialButton.SetInteractionSource(button, source)` 将动作按钮连接到已有
`MaterialInteractionSource`；XAML 可绑定 `m3:MaterialButton.InteractionSource`。
源可与 TooltipLabel 共享，外部事件只驱动波纹、形状和高度，不执行点击或改变选中值。

具体配对和禁用规则见 [Button 的共享交互源](../Button/README.md#命令事件与状态)。

## 切角与路径形状

四种主题通过 `MaterialButton.Shape / PressedShape` 与 `ToggleButtonAppearance.CheckedShape`
提供显式静止、按压和选中路径。三个目标都是切角时使用上游 FastSpatial 弹簧，按压优先于选中，
支持中途反向和第三目标；包含自定义 MaterialShape 时直接切换。

```xml
<ToggleButton Content="固定" IsChecked="{Binding IsPinned}">
  <m3:MaterialButton.Shape><m3:CutCornerShape TopStart="16" BottomEnd="16" /></m3:MaterialButton.Shape>
  <m3:ToggleButtonAppearance.CheckedShape><m3:CutCornerShape TopStart="8" TopEnd="8" BottomEnd="8" BottomStart="8" /></m3:ToggleButtonAppearance.CheckedShape>
  <m3:MaterialButton.PressedShape><m3:CutCornerShape TopStart="4" TopEnd="4" BottomEnd="4" BottomStart="4" /></m3:MaterialButton.PressedShape>
</ToggleButton>
```

只设置 Shape 即得到固定轮廓；清除 Shape 后恢复原圆角配置。未设置的目标沿用静止/选中轮廓。
边框必须均匀；逻辑切角和百分比随 RTL、当前容器尺寸更新。原生 IsChecked 先切换再 Click 的顺序不变。
自定义路径契约见 [Surface](../Surface/README.md)，Catalog 主窗口提供 Cut toggle 示例。

## 自定义描边（本轮授权）

非正的动画线宽不绘制边框。依赖旧版零宽细线时，请把 `BorderThickness` 显式设为正数。
需要恰好一个物理像素时，在已挂载的控件上按当前缩放计算 `new Thickness(1 / LayoutHelper.GetLayoutScale(button))`，
缩放改变后重新计算。纯色的动画目标已合并画刷透明度，之前已在颜色 alpha 中做过补偿的应用
可将画刷 `Opacity` 恢复为 1，避免重复淡化。

## 颜色与使用边界

`Background`/`Foreground`、`BorderBrush`/`BorderThickness`、`Padding` 和内容对齐可按原生属性定制。
整套颜色用附加 `ToggleButtonAppearance.Colors` 的不可变 `ToggleButtonColors`，
六槽为普通/禁用/选中的 container/content，必须整体给定，不是逐字段可空的覆盖包；
C# 通过 `ToggleButtonAppearance.SetColors` 传入，null 恢复动态主题 Token。
局部 Token 更适合只改一个状态：

```xml
<ToggleButton Content="固定" IsChecked="True">
  <ToggleButton.Resources>
    <Color x:Key="{x:Static m3:MaterialTokens+Comp+FilledToggleButton.CheckedContainerColor}">#126E60</Color>
    <Color x:Key="{x:Static m3:MaterialTokens+Comp+FilledToggleButton.CheckedContentColor}">#FFFFFF</Color>
  </ToggleButton.Resources>
</ToggleButton>
```

本主题直接用 `Foreground` 作为 Surface 反馈墨色。普通用户 Style、局部值与绑定可覆盖当前颜色、描边、
Padding 和形状，选中/禁用或尺寸变化不会替换这些设置；需要状态差异时由自己的样式或 Token 表达。
清除局部值后恢复剩余样式或当前状态、尺寸和资源下的主题默认值。`ToggleButtonColors` 与
`MaterialButton.Elevation` 的完整 `ButtonElevation` 配置仍可使用；形状和描边的动效默认可覆盖
`Comp.ToggleButton.ShapeAnimation`、`BorderWidthAnimation`、`BorderColorAnimation` Token。
模板内部 Surface 裁剪背景、内容与反馈；替换模板需自行保留这些接入。
当前无字形回归不能证明真实字体、屏幕阅读器或桌面体验一致。
四种外观和尺寸见 [Catalog MainWindow](../../../Material3Expressive.Catalog/MainWindow.axaml)。

形状配置也接受 `RoundedCornerShape`：逻辑四角可独立设置 DIP 或百分比（如 `TopStart="50%"`）。
它可与 `CutCornerShape` 组合为不同状态；同族连续插值，圆/切角混合时按上游在动画中点切换。
清除相应 Shape 属性后恢复原圆角配置。完整形状用法见 [Surface](../Surface/README.md)。
