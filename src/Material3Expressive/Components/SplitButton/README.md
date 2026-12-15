# SplitButton

`m3:SplitButton` 将主操作与相关副操作放在同一组，父级负责两槽布局，实际子按钮负责命令和反馈。
它是库的独立控件，不继承 Avalonia SplitButton。先完成[公共接入](../../../../docs/GETTING_STARTED.md)。
布局、形状与原生适配依据见 [INTERNALS](INTERNALS.md)。

## Avalonia 原生 SplitButton

`MaterialTheme` 同时为 Avalonia 的 `SplitButton` 和 `ToggleSplitButton` 提供隐式默认主题。
在默认 Avalonia 命名空间中使用 `<SplitButton>` 或 `<ToggleSplitButton>`，把标签或内容模板放在主区，
把 `Command`、`CommandParameter` 和 `Flyout` 直接设在控件上。副区可展开 `MenuFlyout` 或普通 `Flyout`。
用 `Theme` 可选用自己的原生控件主题。[Catalog 原生 Button 示例](../../../../examples/ControlCatalog/Pages/Native/ButtonPage.axaml#L94)

## 最小示例

在已加载 Material 主题的应用中：

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia">
  <m3:SplitButton>
    <m3:SplitButton.LeadingButton>
      <Button Content="保存" Theme="{StaticResource MaterialFilledSplitButtonLeadingTheme}">
        <m3:MaterialButton.Icon>
          <m3:MaterialSymbol Symbol="Save" />
        </m3:MaterialButton.Icon>
      </Button>
    </m3:SplitButton.LeadingButton>
    <m3:SplitButton.TrailingButton>
      <ToggleButton Theme="{StaticResource MaterialFilledSplitButtonTrailingTheme}"
                    AutomationProperties.Name="更多保存选项">
        <m3:MaterialButton.Icon>
          <m3:MaterialSymbol Symbol="ArrowDropDown" />
        </m3:MaterialButton.Icon>
      </ToggleButton>
    </m3:SplitButton.TrailingButton>
  </m3:SplitButton>
</UserControl>
```

后续片段沿用上述命名空间。此例展示副区的原生切换，不自动创建或展开菜单。

## 独立动作与主题

`LeadingButton`/`TrailingButton` 都是 Control 槽，通常前者为原生 Button，后者为 Button 或 ToggleButton。
`Command`、`CommandParameter`、`Click` 和 Flyout 均配置在实际子控件上；父级不转发 `Click`/`Command`，
也没有自动 Flyout 绑定。父级 `IsEnabled` 的继承按 Avalonia 规则生效。

```xml
<m3:SplitButton Spacing="2">
  <m3:SplitButton.LeadingButton>
    <Button Content="保存" Command="{Binding SaveCommand}"
            Theme="{StaticResource MaterialTonalSplitButtonLeadingTheme}" />
  </m3:SplitButton.LeadingButton>
  <m3:SplitButton.TrailingButton>
    <ToggleButton Content="…" IsChecked="{Binding Expanded, Mode=TwoWay}"
                  Theme="{StaticResource MaterialTonalSplitButtonTrailingTheme}" />
  </m3:SplitButton.TrailingButton>
</m3:SplitButton>
```

假设 `DataContext` 提供 `ICommand` `SaveCommand` 和可写 `Expanded`；编译绑定需 `x:DataType`。
`Expanded` 在这里仅表示副按钮状态，应用自行把它与需要显示的内容连接。
ToggleButton 先改 `IsChecked` 再触发 `Click`/`Command`；Enter 按下、`Space` 默认松开，null 按未选中显示。
事件方式需要在视图 code-behind 实现对应子按钮处理器。

四种配套主题均成对使用：

| 外观 | 主区 `Theme` | 副区 `Theme` |
| --- | --- | --- |
| Filled | `MaterialFilledSplitButtonLeadingTheme` | `MaterialFilledSplitButtonTrailingTheme` |
| Tonal | `MaterialTonalSplitButtonLeadingTheme` | `MaterialTonalSplitButtonTrailingTheme` |
| Elevated | `MaterialElevatedSplitButtonLeadingTheme` | `MaterialElevatedSplitButtonTrailingTheme` |
| Outlined | `MaterialOutlinedSplitButtonLeadingTheme` | `MaterialOutlinedSplitButtonTrailingTheme` |

## 尺寸、内容与定制

尺寸 class 分别设置在两个子按钮上，父级 class 不会自动传递。
默认 Small；其他为 `xsmall`/`medium`/`large`/`xlarge`。对应默认背景最小高为 40/40/56/96/136 DIP：
XS 虽然尺寸 Token 为 32，固定上游 helper 内部仍保留 40 DIP 最小高；显式 `Height` 或更紧父约束可以限制它。
子按钮默认最小宽 48 DIP，父级整体预留至少 48 DIP 交互布局空间，不给两个子区分别额外加留白。
所有尺寸标签默认 LabelLarge。`Spacing` 默认 2 DIP，RTL 会镜像两槽。

[Compact](../../../../docs/COMPACT_DENSITY.md) 下 XS 与 Small 仍共用 Small 高度下限，五档实际最小高为 30/30/36/48/64 DIP。
子按钮最小宽度和整体交互下限均为 28 DIP，两槽间距为 1 DIP。

主副区都使用原生 `Content`/`ContentTemplate`，并消费共享的 `MaterialButton.Icon` / `IconTemplate`。
有图标时进入对应图标槽，未设置图标时沿用普通内容路径。Leading 尺寸为 20/20/24/32/40 DIP，
Trailing 为 22/22/26/38/50 DIP（XS/S/M/L/XL）；XS 标签间距为 4 DIP，其余跟随相应 Button Token。
模板-only 也会占用图标槽，Icon-only 不会插入标签间距；默认 Padding 不随图标状态变化。
旧 `ToggleButtonAppearance.Icon` / `IconTemplate` 是同一附加属性 identity 的兼容别名，也能用于尾部 ToggleButton；
`ToggleButtonAppearance.Colors` 与 `CheckedCornerRadius` 仍属于独立 ToggleButton 主题，Split 子主题不消费这些配置。
颜色、描边、`Padding` 可使用原生属性或 [Token 覆盖](../../../../docs/GETTING_STARTED.md)。

静止圆角用 `CornerRadius`，按压目标用 `MaterialButton.PressedCornerRadius`；默认主区外侧全圆、内侧小角，
副区镜像。也可以为两区分别设置 `MaterialButton.Shape` / `PressedShape`，为尾部 ToggleButton 设置
`ToggleButtonAppearance.CheckedShape`；显式 Shape 生效时，这三个形状入口优先于圆角配置。
未提供按压/选中形状时回退到默认 Shape。清除 Shape 恢复既有圆角配置。

```xml
<ToggleButton Theme="{StaticResource MaterialTonalSplitButtonTrailingTheme}"
              m3:MaterialButton.Icon="{m3:Symbol KeyboardArrowDown}">
  <m3:MaterialButton.Shape>
    <m3:CutCornerShape TopStart="4" BottomStart="4" TopEnd="18" BottomEnd="18" />
  </m3:MaterialButton.Shape>
  <m3:MaterialButton.PressedShape>
    <m3:CutCornerShape TopStart="2" BottomStart="2" TopEnd="8" BottomEnd="8" />
  </m3:MaterialButton.PressedShape>
  <m3:ToggleButtonAppearance.CheckedShape>
    <m3:CutCornerShape TopStart="25%" BottomStart="25%" TopEnd="25%" BottomEnd="25%" />
  </m3:ToggleButtonAppearance.CheckedShape>
</ToggleButton>
```

切角之间保留按压/选中形变，百分比随实际尺寸变化；自定义 `MaterialShape` 路径直接切换。
尾部内容随切角做光学校正，自定义任意路径不偏移内容。形状不改变按钮布局或命令。
默认圆角入口的可切换副区选中后变为圆形，并显示 contentColor×0.10 覆盖层，禁用时该选中层仍存在。
本轮授权将该层的显示和隐藏合并到下一动画帧。需要同步判断的调用方请读取副区的原生 `IsChecked`。
自定义截图若要看到新选中层，需先推进一帧。

普通用户 Style、局部值或绑定设置的子按钮颜色、描边、Padding 和圆角优先于主题的禁用与尺寸默认值；
父级 `Spacing` 也使用同样的 Avalonia 覆盖规则。移除局部值后恢复剩余样式或当前主题/尺寸下的实时默认值，
例如 `splitButton.ClearValue(SplitButton.SpacingProperty)`（`splitButton` 为父级实例）恢复默认间距。
颜色与高度可继续使用 Button 族 Token 和完整 `MaterialButton.Elevation` 配置；更改局部颜色时需自行表达禁用差异。

使用 `MaterialButton.SetInteractionSource(button, source)` 将动作按钮连接到已有
`MaterialInteractionSource`；XAML 可绑定 `m3:MaterialButton.InteractionSource`。
源可与 TooltipLabel 共享，外部事件只驱动波纹、形状和高度，不执行点击或改变选中值。
SplitButton 的 LeadingButton 与 TrailingButton 分别设置，可用独立源；共享源会同时影响两侧反馈。

具体配对和禁用规则见 [Button 的共享交互源](../Button/README.md#命令事件与状态)。

## 使用边界

Trailing 优先获得宽度，两区使用共同高度，主区消费剩余空间；极窄宽度下 Trailing 可能溢出，容器不裁剪。
自定义 Control 槽需要正确实现 Measure/DesiredSize；任意自定义内容的 intrinsic 等价性尚未全面验证。
显式路径描边要求均匀 BorderThickness。真实文字、桌面手工操作和屏幕阅读器体验
未由无字形 headless 场景证明。
四种配对和普通/切换副区见 [Catalog MainWindow](../../../Material3Expressive.Catalog/MainWindow.axaml)。

`Shape`、`PressedShape`、`CheckedShape` 也接受 `RoundedCornerShape`，四角同样支持 DIP 和百分比。
例如保持默认切角，将选中形状设为四角 `50%` 的 RoundedCornerShape，即可得到切角到圆角的选中转换。
同族逐角插值；圆角与切角混合时按上游在动画中点切换形状族。
