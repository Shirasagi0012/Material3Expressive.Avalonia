# ToggleButton 实现说明

使用入口见 [README](README.md)。模板保留原生 ToggleButton，形状、描边、反馈均连接已有共享能力。

## 固定上游与本地入口

基线身份见 [upstream-baseline.json](../../../../docs/upstream-baseline.json)：AndroidX
`919e948eaa351c590e7e6fc89d4014fad7a6e78c`（Material3 `1.5.0`）为默认逻辑依据，
Compose Multiplatform Core `81dc27113bb08670ce8db88a70bdb2bff2328c06`（`v1.13.0`）
为桌面平台依据。组件源为 [ToggleButton.kt（AndroidX）](https://github.com/androidx/androidx/blob/919e948eaa351c590e7e6fc89d4014fad7a6e78c/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/ToggleButton.kt) / [Core 固定提交](https://github.com/JetBrains/compose-multiplatform-core/blob/81dc27113bb08670ce8db88a70bdb2bff2328c06/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/ToggleButton.kt)，
路径前缀为 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/`。
不要用上游 HEAD 替代固定提交，也不要把当前实现直接视为一致性或设计授权的证明。

相关固定上游文件还包括 `Button.kt`、`internal/AnimatedShape.kt` 及 Button 尺寸/外观 Token。

| 上游职责 / 关键符号 | 本地职责 |
| --- | --- |
| `ToggleButton`、`FilledTonalToggleButton`、`ElevatedToggleButton`、`OutlinedToggleButton` | [ToggleButton.axaml](ToggleButton.axaml) 四种原生主题 |
| `ToggleButtonColors`、checked/pressed shapes | [ToggleButtonAppearance.cs](ToggleButtonAppearance.cs)、[ToggleButtonTokenSource.cs](ToggleButtonTokenSource.cs) |
| `ButtonDefaults.iconSizeFor` / `iconSpacingFor` | [共享 ButtonContentRow](../Button/ButtonContentRow.cs)，标签复用 MaterialLabelPresenter |
| `shapeByInteraction` / `rememberAnimatedShape` | [ButtonSurfaceState.cs](../Surface/ButtonSurfaceState.cs) 将三形状状态输入共享 MaterialSurface / AnimatedCornerRadius |
| `animateBorderStrokeAsState` | [AnimatedButtonBorder.cs](../Surface/AnimatedButtonBorder.cs) 连接共享 SurfaceOutline |

## 配置流与完整值

ToggleButtonTokenSource 保存颜色、Small 按压角及动效基线，系统色和 spring 继续以 TokenRef 引用。
主题将 checked/enabled 条件与 Token 组合成原生 Background/Foreground 的默认值；可选的
`ToggleButtonColors` 是六个确定 Color 的完整不可变值，整体替换颜色表，null 才表示使用主题 Token。
它没有逐槽缺省搜索，和完整 `ButtonElevation` 一样继续保留。

尺寸条件的 Padding、排版、checked/pressed 圆角，以及 Outlined 的选中/禁用描边候选由内部
[ButtonThemeProperties](../Button/ButtonThemeProperties.cs) 承接，再由主题级绑定送入公开配置。
这样普通用户 Style 与局部值/绑定可以覆盖条件默认，清除后恢复当前状态和 Token；控制器不回写这些输入。
共享 ButtonLayout 的交互尺寸由 `Comp.Button.MinimumInteractiveSize` 提供，Toggle 仍明确令容器最小宽为 0。
XS 间距的现有 `Comp.ToggleButton.ExtraSmallIconSpacing` 引用共享 `Comp.Button.ExtraSmallIconSpacing`，
保留 4 DIP 的上游 helper 修正而非原始 XS Token 的 8 DIP。

形状、边宽和边色默认分别由 `Comp.ToggleButton.ShapeAnimation`、`BorderWidthAnimation`、
`BorderColorAnimation` 进入模板的 ButtonSurfaceState 配置，再供 AnimatedButtonBorder/形状状态使用。
AnimatedButtonBorder 读取有效配置，不自行通过 resolver 重取系统 spring；动画仍只生成 Surface 的呈现结果。
上述组织按维护者 2026-10-05 的配置迁移确认实施，不改变以下目标合并、反向与卸载时序。

## 模板与动画不变量

ButtonLayout 的 ContainerMinWidth 为 0，没有普通 Button 的 58 DIP 默认值；五档高度与外层 48 DIP 留白分开。
`MaterialButton.Icon` / `IconTemplate` 是 ToggleButton 的规范图标入口；旧的
`ToggleButtonAppearance.Icon` / `IconTemplate` 是同一属性 identity 的兼容别名，注册旧 owner 名称以保留
旧 XAML/reflection 路径，不维护第二份状态。共享 ButtonContentRow 用固定图标盒，XS 间距按
iconSpacingFor 为 4 DIP，不能使用原始 ButtonXSmall 的 8 DIP。无图标时 Toggle 保留自然尺寸标签居中；
这与普通 Button / SplitButton 的完整分配行为不同。标签使用 MaterialLabelPresenter，任意图标需自己消费前景色或用 MaterialSymbol。
颜色转换把实时 Token、可选六槽配置、原生 IsChecked/IsEffectivelyEnabled 组合为背景/内容色；
IsChecked=null 按未选中，禁用忽略选中状态。普通用户 Style、原生局部值/绑定仍优先。

三形状优先级为 pressed > checked > rest。四种外观的 `shapesFor` 共用 `ToggleButtonDefaults`。
Small 的 `Comp.ToggleButton.SmallPressedShape` 引用 `Comp.ButtonSmall.PressedContainerShape`，
沿用 `Sys.Shape.Small` 的默认 8 DIP，仍可在 ToggleButton 层单独覆盖。
形状用 FastSpatial，配置变化按上游重建状态，反向和第三目标复用共享 AnimatedCornerRadius。
轮廓在插值之后按边界归一化，不能预先以绘制轮廓替代动画输入。
SplitButton 也复用 ButtonSurfaceState，但它的配置重置、spring 和光学布局规则不同，不能统一成 Toggle 规则。

AnimatedButtonBorder 宽度使用 FastSpatial Dp spring（可见阈值 0.4 DIP），实色颜色用 DefaultEffects，
目标合并在下一时钟帧。仅正宽度进入 SurfaceOutline 的物理 ceil 和尺寸上限，
动画层不重复内缩圆角。非实色 Brush 按原画笔传给绘制层。

本轮授权修订零宽语义。早期共用 Foundation 的 0.dp 发丝线，固定两端
`ToggleButton.kt.animateBorderStrokeAsState` 在调用 Surface 之前即对非正动画宽度返回 null。
`toggle-button.static.stroke.{zero,fraction,translucent}` 单端重复稳定。修正前 0.25 DIP 全等，
另外两组有 1058 和 5764 像素的通道差超过 4。修正后三组逐像素相同。
实色用 Color.A 乘画刷 Opacity 得到目标 alpha，原地变化更新目标，旧模板停止驱动动画。
[迁移说明](README.md#自定义描边本轮授权)给出保持原细线的写法。回退本批恢复旧的零宽与画刷处理，
应保留前一提交的对照用例。
模板替换/卸载释放子动画作用域，重挂载建立新生命周期，不复用旧的 border 播放状态。
Elevation、状态层和 ripple 仍由共享层维护，Surface 内部裁剪而外层不裁剪。

## 已确认的组件选择

确认依据与历史观测保留自[拆分前组件记录](https://github.com/Shirasagi0012/Material3Expressive.Avalonia/blob/cbbd37e1f85ea992287108235a707b8d87bf30eb/src/Material3Expressive/Components/ToggleButton/README.md)。

2026-10-04，维护者确认原生 ToggleButton 与附加外观 API：复用原生输入、命令、状态绑定与 automation peer，
IsChecked 先变更再触发 Click/Command，Enter 按下、Space 默认松开，nullable/三态按本地扩展保留。
与 Compose 受控 checked/onCheckedChange 不同，属性写入当帧与下一次重组更新的时机也不同。

本轮授权保留原生回调、绑定、自动化与公开画刷的同步时序。原来模板跟着绑定立即绘制，
`toggle-button.dynamic.press.filled` 松开时比固定 Core 早了一帧，connected 两方向同样可复现。
`ButtonInteraction` 在原生事件到达、绑定刷新前用一次性动画优先级保留模板表面的背景、内容色和反馈色，
在下一组合阶段释放，实际值由当时的绑定决定。等待期间的同帧画刷修改也在此时可见。
卸载时立即还原绑定并注销回调。独立反馈事件、形变目标和描边动画按原时序继续。
见 `CheckedPaintCommitsOncePerFrameAndRestoresTemplateBindingsOnDetach`。回退该提交可恢复同步上色。
这些适配适用于 SplitButton 尾部原生 ToggleButton，不能推广到外部选择职责的 Chip 或 SegmentedButton。

共享决定只链接原文范围：

- [Surface 圆角描边](../../../../docs/DECISIONS.md#surface-圆角描边)：合并时保留共享 Outline 并补齐非对称算法，避免两次半线宽内缩
- [Core Desktop 焦点](../../../../docs/DECISIONS.md#core-desktop-原生焦点反馈)与[键盘职责](../../../../docs/DECISIONS.md#共享交互反馈与键盘激活职责)
- [最小交互布局](../../../../docs/DECISIONS.md#最小交互布局与工具栏对齐读数)

## 一致性边界

显式 `MaterialButton.Shape / PressedShape` 与 `ToggleButtonAppearance.CheckedShape` 已接入共享
Surface。切角族保留固定 ToggleButton.kt 的 CornerBasedShape 三状态插值、FastSpatial 规格和
配置重建；普通路径按上游直接切换。显式 Shape 为空时原圆角 API 与 Token 默认值不变。
非圆角边框复用共享 PathBorderMask，仍由既有 AnimatedButtonBorder 提供动画线宽/颜色。
`ToggleSplitButtonTests` 和双端 `material-shape.*.toggle-*` 覆盖四种主题的固定切角、按压、三状态切换、
RTL 与中途缩放；另验证原生 Click 顺序、清除恢复、配置变更及卸载。Catalog 主窗口提供 Cut toggle。
`toggle-button` 的属性、主题、禁用变更与原生 Enter 在事件当帧分别比较。当前 `dynamic.hover.{filled,elevated}` 的 64 ms 高度两端分别同为 0.2780538499 与 1.5561076403 DIP。两组重复采集稳定。
`dynamic.resize.{asymmetric,before-overshoot}.{ltr,rtl}` 在选中动画中把 148×72 改为 96×48，再改为 72×104。逻辑角使用 152 DIP、25%、95 DIP、3 DIP，目标为 24 或 7 DIP、120 DIP、11 DIP、95%。四组 46 次采样中，34 次读数相同且整图在原容差内。另 12 个样本在选中或调整约束的事件当帧，Avalonia 原生赋值立即可读，Core 到下帧重组。保留同步属性，未给原生布局加一帧延迟。任意自定义内容组合仍未完整验证。
**本轮授权的边界。** 7 DIP 目标在 128 ms 后继续送到 144 ms，固定 Core 的 CornerBasedShape.createOutline 会报告 topStart = −6.0840073 px。复现时在参考端 ToggleButtonCases 的 before-overshoot 分支追加该帧。该组只对比可完成的前缀，24 DIP 目标仍完整对比到 400 ms。本地 `OvershootingCornersStayInsideTheOutlineWithoutStoppingTheSpring` 用 7 DIP 跑到收敛，圆角和切角均按[决定 §35](../../../../docs/DECISIONS.md#35-surface-与-card-的显式路径形状)处理。
无字形 marker 不证明字体栅格、系统屏幕阅读器或真实桌面体验一致。

`MaterialButton.InteractionSource` 复用 Button 模板局部的 `ButtonInteraction`，shape 的 press 列表与
remembered bool、elevation 的 remembered 列表和 indication 分开。替换源时不把它们一并清空，
外部 Press 不写原生 IsPressed / IsChecked；具体上游生命周期见 [Button 维护说明](../Button/INTERNALS.md#交互与动画职责)。
模板卸载断开订阅，重建模板重新开始收集。禁用只配对取消原生 starts，不取消调用方的 starts。

`ButtonInteractionSourceTests` 覆盖配对、替换、禁用、重挂和 TooltipLabel；双端 `button-source`
覆盖四种外观、重叠、源替换及原生按压中的替换。真实差异以该 suite 的新捕获结果为准，不将旧 suite 结果扩大到此入口。

## 验证入口

- [控件测试](../../../../tests/Material3Expressive.Tests/ToggleSplitButtonTests.cs)：三形状/尺寸、原生键盘顺序、双向/nullable 绑定、图标色与生命周期，以及 Split 独立按钮和光学布局；[ButtonConfigurationTests](../../../../tests/Material3Expressive.Tests/ButtonConfigurationTests.cs) 检查 Style/局部值优先与描边动画消费模板配置。
- [Avalonia 双端用例](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/ToggleButtonCases.cs) /
  [Compose 双端用例](../../../../tests/VisualParity/reference/src/main/kotlin/cases/ToggleButtonCases.kt)
- [Catalog](../../../Material3Expressive.Catalog/MainWindow.axaml) 提供真实内容组合；其事件处理见
  [MainWindow.axaml.cs](../../../Material3Expressive.Catalog/MainWindow.axaml.cs)

从仓库根目录执行，环境与结果分类见 [VisualParity](../../../../tests/VisualParity/README.md)：

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj -c Release --filter FullyQualifiedName~ToggleSplitButtonTests
./tests/VisualParity/parity.ps1 self-test --family toggle-button
```
