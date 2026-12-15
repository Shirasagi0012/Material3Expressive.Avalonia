# Switch 实现说明

使用方法见 [README](README.md)。原生 ToggleSwitch 负责状态、输入和自动化，模板连接固定 Switch 视觉。

## 默认配置数据流

内部 motion 输入以 null 表示尚未绑定；挂载、重挂或资源临时失效时不构造无效弹簧，恢复后提交当前目标。已有动画保留其已捕获规格，不以 Expressive 常量补齐配置。

Thumb 动画规格由组件 Token 引用 SpatialFast，经主题传入 SwitchThumbLayout 配置属性。测量与动画只消费该有效输入；按压 Snap、拖动交接、颜色合成和物理取整保持原规则。

## 固定上游与本地入口

基线身份见 [upstream-baseline.json](../../../../docs/upstream-baseline.json)：AndroidX
`919e948eaa351c590e7e6fc89d4014fad7a6e78c`（Material3 `1.5.0`）为默认逻辑依据，
Compose Multiplatform Core `81dc27113bb08670ce8db88a70bdb2bff2328c06`（`v1.13.0`）
为桌面平台依据。组件源为 [Switch.kt（AndroidX）](https://github.com/androidx/androidx/blob/919e948eaa351c590e7e6fc89d4014fad7a6e78c/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/Switch.kt) / [Core 固定提交](https://github.com/JetBrains/compose-multiplatform-core/blob/81dc27113bb08670ce8db88a70bdb2bff2328c06/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/Switch.kt)，
路径前缀为 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/`。
不要用上游 HEAD 替代固定提交，也不要把当前实现直接视为一致性或设计授权的证明。

| 上游职责 / 关键符号 | 本地职责 |
| --- | --- |
| `Switch`、`SwitchImpl`、`SwitchDefaults`、`SwitchColors` | [Switch.axaml](Switch.axaml)、[SwitchAppearance.cs](SwitchAppearance.cs) |
| `SwitchTokens` v0_210 与禁用色 Surface 合成 | [SwitchTokenSource.cs](SwitchTokenSource.cs)、[SwitchTrack.cs](SwitchTrack.cs)、[Token 入口](../../Tokens/MaterialTokens.Comp.Switch.cs) |
| `ThumbNode` 的测量、尺寸/偏移动画与 thumbContent | [SwitchThumbLayout.cs](SwitchThumbLayout.cs)、[SwitchAppearance.cs](SwitchAppearance.cs) 的 `ThumbIcon` / `ThumbIconTemplate` |
| 最小交互布局与本地外部标签组合 | [SwitchLayout.cs](SwitchLayout.cs) |
| Core `material3-ripple/{CommonRipple,RippleAnimation}.kt` | 共享交互控制器与 RippleAnimation；组件只连接几何与 presenter |

## 模板契约与动画交接

`PART_SwitchKnob` / `PART_MovingKnobs` 保留原生拖动契约；Canvas.Left 是原生拖动位置，
不是 Material 动画输出。SwitchTrack 按背景、拇指内容及反馈、描边的顺序绘制，轨道 52×32、描边 2 DIP。
拇指尺寸/偏移遵循 ThumbNode：首次测量惰性建立 Animatable，物理像素截断，FastSpatial spring，
按压 SnapSpec，普通中断延续速度。原生 KnobTransitions 不控制这两条动画。
颜色按状态即时选取；默认禁用色预合成 Surface，显式 SwitchColors 已是最终色。

两个模板共用 `Comp.Switch.TrackSize`、`TrackOutlineWidth` 及三档滑钮宽度。
`SwitchTrack` 根据选中直径和轨道高度计算 `ThumbPathLength`，两个按压端点的距离就是原生拖动范围。
Standard 行程 20 DIP，Compact 行程 14 DIP。尺寸变化时同步更新焦点轮廓、首测姿态和已初始化的动画值，
避免下一次状态切换从原尺寸起步。两种密度下的原生拖放与显式交互留白见 `SelectionDensityTokenTests`。

`ThumbIcon` / `ThumbIconTemplate` 保留 Compose 的内容数据模板语义；模板可在 `ThumbIcon` 为 null 时创建固定图形。
`MaterialSymbol.DefaultSize=16` 仅为 MaterialSymbol 提供继承尺寸提示。布局仍使用真实内容的 `DesiredSize`
判定 `hasContent`，因此空模板没有非零首选尺寸时不会把拇指扩展到 24 DIP。
旧 `ThumbContent` 字段 / C# 访问器别名指向相同 Avalonia 属性，但注册名称是规范的 `ThumbIcon`；
反射绑定按名称解析时应使用新名称，不能据属性身份相同推断旧反射路径继续有效。

原生拖动开始后，位置直接跟随 Canvas.Left，停止旧偏移动画。释放时原生依次清除 Canvas.Left、
移除 `:dragging`、写回 IsChecked；不能在第一步就以旧状态启动回程。
SwitchThumbLayout 保留最后显示位置与尺寸，等同帧状态更新后把两条 Animatable 同步到该姿态并清零旧速度，
再以 FastSpatial 收尾。端点释放只收缩拇指；物理截断仍可造成小于 1.5px 的中心量化变化。
捕获丢失或禁用同样从当前姿态返回，恢复下一次原生拖动位置，卸载取消待交接任务。

波纹与状态层仍由共享层拥有。按压测量先读取当前尺寸再启动 snap，因此内部
`InitializeRippleDrawGeometry` 保留这次测量决定的起始半径；Switch 单独启用
`RippleFollowsPresenterCenter`，让每次绘制中心跟随正在放大、收缩或拖动的 thumb。
起始/目标半径、扩散/淡出和生命周期不由组件复制。相关确认及范围只在
[Ripple 几何决定](../../../../docs/DECISIONS.md#ripple-首次绘制几何与尺寸动画衔接)维护。

## 已确认的组件选择

确认依据与历史观测保留自[拆分前组件记录](https://github.com/Shirasagi0012/Material3Expressive.Avalonia/blob/cbbd37e1f85ea992287108235a707b8d87bf30eb/src/Material3Expressive/Components/Switch/README.md)。

采用原生 ToggleSwitch、模板与附加属性，保留原生状态写回、Click/Command 顺序、Enter 按下 / Space 默认松开、3 DIP 拖动阈值和半程选择。
固定 Compose 没有相同 swipe，拖动改变状态也不产生原生 Click/Command；接受仅针对这些具体语义。
nullable IsChecked / IsThreeState 和原生 Toggle 自动化身份保留，null 外观仍为 unchecked。
固定 Avalonia 12.1.2 peer 报告 Button + TogglePattern，没有另建 Role.Switch 映射。

同日维护者要求“按下瞬间放大继续保持现状，拖动和动画的交接需要补齐”。上面的交接只处理原生拖动，
不改变普通切换、按压 SnapSpec、释放 spring 或公开 API。

共享焦点和键盘边界另见 [DECISIONS](../../../../docs/DECISIONS.md#core-desktop-原生焦点反馈)。

<a id="一致性边界与历史观测"></a>

## 一致性边界

可选 `Focus.InsetRing` 由 SwitchTrack 的独立视觉部件承载，位于轨道普通 outline 之下；
thumb Surface 的 PresentsFocusRing=False，仍承担原有 ripple/hover。两者订阅同一个 owner，
焦点环不替换 thumb 的 Surface attachment；默认 Opacity 行为保留。
`onCheckedChange=null` 现由下述独立 SwitchDisplay 提供。
真实 OS 无障碍客户端、手工桌面输入和文字视觉未经双端验收。

双端场景读实际 ThumbNode 布局，不复制拇指算法生成期望值；覆盖图标/空内容、preferred/required
内容约束、RTL、切换/反向、禁用、主题、按压中断及原生拖动。拖动检查释放前、释放后未送帧、首帧与收尾，
并包含端点释放、中途反向、拖出取消与动画后拖动。波纹还覆盖动画后 unchecked 按压、图标与 RTL。

拇指波纹中心随 presenter 移动；默认及有界波纹仍使用各自的中心规则。

## 验证入口

- [InteractionTests.cs](../../../../tests/Material3Expressive.Tests/InteractionTests.cs)：
  首次绘制的 ripple 半径、跟随 presenter 中心的选择，以及默认/有界中心不受 Switch 选项影响
- [控件测试](../../../../tests/Material3Expressive.Tests/SwitchTests.cs)：实际模板、绑定/命令顺序、键盘/自动化、LTR/RTL 拖动与取消、当前姿态交接、颜色/内容、波纹同心（含慢放）与模板/卸载清理。
- [Avalonia 双端用例](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/SwitchCases.cs) /
  [Compose 双端用例](../../../../tests/VisualParity/reference/src/main/kotlin/cases/SwitchCases.kt)
- [Catalog](../../../Material3Expressive.Catalog/MainWindow.axaml) 提供真实内容组合；其事件处理见
  [MainWindow.axaml.cs](../../../Material3Expressive.Catalog/MainWindow.axaml.cs)

从仓库根目录执行，环境与结果分类见 [VisualParity](../../../../tests/VisualParity/README.md)：

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj -c Release --filter FullyQualifiedName~SwitchTests
./tests/VisualParity/parity.ps1 self-test --family switch
```

## 外部源与 ThumbNode 计数

`SwitchAppearance.InteractionSource` 为 null 时使用模板实例的本地源。MaterialInteractionController 负责原生事件配对及 indication。
ThumbNode.onAttach 的 collector 独立保存有符号 pressCount：每个 Press 加一，Release/Cancel 各减一，
以 count > 0 决定按压尺寸。它不能改为 controller 聚合 flags 或去重集合。

固定 AndroidX 与 Core 均仅在 onAttach 开始拇指 collector；ThumbElement.update 赋值 source 字段，
却不重启 collector。本地同步保留该边界：换源只连接 indication，新源不驱动旧 thumb collector；
同时调用现有 ScheduleThumbUpdate，对应上游 update() 根据首次测量惰性建立尺寸/偏移 Animatable。
卸载取消原生事件、停止初始源 collector、清理计数和 thumb 作用域。未自行修正固定上游的换源行为。

SwitchInteractionSourceTests 检查重复及未配对事件、禁用、换源的双订阅、原生切换与卸载；
双端 switch-source 读取真实 ThumbNode/拇指布局，涵盖 off/on、LTR/RTL、重叠、负计数、换源与禁用。
Switch 已确认的 ripple 中心跟随决定仍适用，不能为通过双端截图改回固定中心或放宽容差。

`switch-source` 中拇指状态与几何读数应与已确认的波纹中心跟随差异分开比较。重叠源事件可能出现 Core 重复截图波动。
## 空回调展示变体

`SwitchDisplay` 独立于原生 ToggleSwitch，使空回调分支同时省去输入、交互槽和 ToggleProvider。SwitchDisplayLayout 保留 requiredSize(52,32) 和居中溢出。

**本轮授权核验。** 旧断言把开关轨道尺寸也当作外框尺寸，依赖父级丢弃最小约束。固定 Core 的 `Surface(Modifier.size(140.dp, 64.dp))` 直接承载无回调开关时，1 倍密度实测外框 140×64，轨道从 (44,16) 起占 52×32。直接子级随 Surface 接收下限，轨道内外点击都归行处理。若宿主需要 52×32 的子级边界，可加一层 Grid 让开关居中，回退旧版本时可去掉该层。
SwitchTrack 与 SwitchThumbLayout 复用实际绘制、FastSpatial、按压 Snap 及有符号 pressCount。

固定 AndroidX/Core 的 SwitchImpl 在 onCheckedChange=null 时仍订阅 interactionSource，
包括 thumb ripple 与可选轨道焦点环。本地仅通过内部 MaterialSurface.ConnectInteraction
显式连接反馈；MaterialInteraction.IsInteractive 保持 false，因此外部源可反馈、原生输入不发布事件。
该入口只管理同一模板宿主的 attachment，卸载沿用 Surface 原有清理；不是第二套交互状态机。
换源时 indication 移动而 thumb collector 保留旧源的固定上游行为同样适用。

SwitchDisplayTests 验证父级点击、无交互最小槽/ToggleProvider、紧约束、内容尺寸、共享源、换源、
禁用、重挂及卸载。双端 selection-display 补充静态、图标、RTL、约束、切换/反向、无输入与共享按压。

指示部件的动画随[当前挂载](../../../../docs/DECISIONS.md#77-随视觉挂载存活的动画本轮授权)创建。
同一轮移到另一个容器，旧父级的延迟清理不会取消新挂载的动画。
`SelectionDisplayTests.SelectionStillAnimatesAfterMovingToAnotherScope` 同时检查中间值、终点和离树后的帧等待。
