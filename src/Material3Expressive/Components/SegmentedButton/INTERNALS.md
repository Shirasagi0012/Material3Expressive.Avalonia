# SegmentedButton 实现说明

使用入口见 [README](README.md)。外部选择职责与行布局、图标动画分别维护，不能仿照原生 Toggle 自动写值。

## 固定上游与本地入口

基线身份见 [upstream-baseline.json](../../../../docs/upstream-baseline.json)：AndroidX
`f3ed195f0c9ef9eafe437351d974c9ec49ecc2ea`（Material3 `1.5.0-alpha27`）为默认逻辑依据，
Compose Multiplatform Core `a9e47e8aa04c95cfe572ab4297c770f3cbfb234e`（`v1.13.0-alpha01`）
为桌面平台依据。组件源为 [SegmentedButton.kt（AndroidX）](https://github.com/androidx/androidx/blob/f3ed195f0c9ef9eafe437351d974c9ec49ecc2ea/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/SegmentedButton.kt) / [Core 固定提交](https://github.com/JetBrains/compose-multiplatform-core/blob/a9e47e8aa04c95cfe572ab4297c770f3cbfb234e/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/SegmentedButton.kt)，
路径前缀为 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/`。
不要用上游 HEAD 替代固定提交，也不要把当前实现直接视为一致性或设计授权的证明。

旧核验记录中两端组件文件 blob 均为 `7b7382eeb52153f86368551ef3754bd638dc118a`；桌面输入和动画辅助按 Core 核验。

| 上游职责 / 关键符号 | 本地职责 |
| --- | --- |
| `SingleChoiceSegmentedButtonRow` / `MultiChoiceSegmentedButtonRow` | [SegmentedButtonRow.cs](SegmentedButtonRow.cs) 的 ItemsControl、行角色和布局失效 |
| 两种 `SegmentedButton` 重载、`itemShape`、状态层级 | [SegmentedButton.cs](SegmentedButton.cs)、[SegmentedButton.axaml](SegmentedButton.axaml)、[SegmentedButtonItemsPanel.cs](SegmentedButtonItemsPanel.cs) |
| `SegmentedButtonContentMeasurePolicy` | [SegmentedButtonContentLayout.cs](SegmentedButtonContentLayout.cs) |
| `SegmentedButtonDefaults.Icon` / `ActiveIcon` | [SegmentedButtonIcon.cs](SegmentedButtonIcon.cs) |
| 上游 `SegmentedButtonColors`、`OutlinedSegmentedButtonTokens` | [SegmentedButtonTokenSource.cs](SegmentedButtonTokenSource.cs) 的状态 Token、SegmentedButton.axaml 的条件默认与原生颜色属性；[Token](../../Tokens/MaterialTokens.Comp.SegmentedButton.cs) |

## 配置流与状态默认

SegmentedButtonTokenSource 保存基线及 TokenRef，主题按 IsSelected/IsEffectivelyEnabled 选择状态默认，
Avalonia 合并用户配置后，模板把有效属性送入 Surface 和内容部件。本地 `Colors` 和 nullable
`SegmentedButtonColors` 已删除；十二个状态颜色入口保留在 Token 层，不再由运行时逐字段补缺省。
Background/Foreground/BorderBrush 的条件默认先写共享内部 ButtonThemeProperties，再由主题级绑定
接入公开原生属性，普通用户 Style 与局部值/绑定因此均能覆盖选中/禁用默认。

状态关系继续保留为引用：DisabledActiveContainerColor → ActiveContainerColor，
DisabledInactiveContainerColor → InactiveContainerColor；两种 Disabled*ContentColor → DisabledContentColor；
ActiveBorderColor / InactiveBorderColor → OutlineColor，两种 Disabled*BorderColor → DisabledOutlineColor。
所以覆盖公共槽会更新仍引用它的状态，覆盖具体状态则只改变该状态；不在 TokenSource 构建时展开系统色快照。

`Space` / `BaseShape` 的默认来自主题 OutlineWidth / Shape Token。行测量按索引与 RTL 产生内部
RowCornerRadius 候选，主题再把它绑定到原生 CornerRadius；行不直接用自己的 Style 优先级写公开属性。
例如用户普通 Style 固定 CornerRadius=8 时重排行仍保持 8，移除该覆盖后立即使用当前行端点形状。

IconSize、IconSpacing、ContentMinWidth、MinimumInteractiveSize 和 LabelOffsetAnimation 从模板进入
SegmentedButtonContentLayout；intrinsic 重放与实际布局消费同一份有效输入。图标的 effects/spatial
规格同样进入 SegmentedButtonIcon，ItemsPanel 的容器高度也由主题供给。
运行时不再从 owner 的 resolver 另取默认值，资源/主题变更与重挂载由当前 Token 绑定处理；
标签偏移和图标动画只更新呈现状态，不回写配置。

这一路径按维护者 2026-10-05 的配置迁移确认实施。它替代旧 nullable 十二槽对象的配置方式，
不改变外部选择职责、测量/像素舍入或下文记录的动画与未验证边界。

## 行、内容测量与 RTL

行等权宽度取最大 intrinsic 项宽，再扣相邻重叠 Space；按物理像素分配取整余数。
Avalonia 没有多内容 intrinsic measure policy，内部布局按必要约束重放测量：高度由 label 决定，
icon 受此高度约束，宽度始终预留有效 IconSize+IconSpacing（默认 18+8）。即使图标不可见也不能移除预留，否则标签动画和行宽改变。
标签 offset 惰性建立 Animatable<int>，使用 FastSpatial 与整数截断转换，保留空间 overshoot。
ItemsSource 的 ContentPresenter 只 ApplyTemplate，不在每次测量强制重建非复用模板而丢失应用状态。

首尾形状由行按位置/RTL 生成候选，经主题成为默认 CornerRadius；普通用户 Style、局部值或绑定均优先。
内容使用物理 place 坐标，但文字和图标继续继承调用方 FlowDirection；内部 Surface chrome 固定 LTR，
避免 Avalonia 再次镜像已生成的物理圆角。CornerBasedShape 按 min(width,height)归一化每个竖向角对，
不能改用 Avalonia 按两个轴分别归一化的默认行为。

绘制层级为 selected×5 + interactionCount，Press/Focus 事件各加一，Release/CancelPress/Unfocus 各减一，hover 不抬高；模板化 ItemsSource 应在实际 sibling ContentPresenter
设置层级，不能只提高它内部按钮。默认 Padding 按固定上游 `ButtonDefaults.ContentPadding` 的 12/8，
不是 Expressive Small 的垂直 10。禁用描边按 colors factory 使用 Outline×0.12，不能误用原始 DisabledOutlineColor 的 OnSurface。

## 选择、图标动画与生命周期

按钮 Click/Command 不写 IsSelected，单选行不强制互斥；automation Select/Toggle 也仅请求应用动作。
Space/Enter 释放激活，失焦/禁用清理待激活键；共享控制器仍只处理反馈。
有 inactive icon 或相应模板时使用 Crossfade，任意反向段继续用其自身 Spec；两者都没有时使用 AnimatedVisibility
的 fade+scale（origin 0,1）和 Exit.None。不要把两条动画路径的 fallback 混用。
仅设置图标模板仍算有槽位；用户图标 presenter 继承 IconSize Token 18 DIP 作为 MaterialSymbol 默认值，显式尺寸和自定义图标布局保持原样。默认 Checkmark 仍由组件原矢量绘制和 Token 定尺寸。
模板替换/detach 释放动画作用域、帧请求与调用方图标父级；Surface 墨色跟随最终 Foreground，包括只覆盖一个状态 Token 或原生颜色的情形。

## 已确认的组件选择

确认依据与历史观测保留自[拆分前组件记录](https://github.com/Shirasagi0012/Material3Expressive.Avalonia/blob/cbbd37e1f85ea992287108235a707b8d87bf30eb/src/Material3Expressive/Components/SegmentedButton/README.md)。
以下只保留影响维护判断的决定和边界；旧测试数量、依赖版本及临时报告路径不是当前验证结果。

2026-10-04，维护者确认行/按钮 API、外部选择职责、十二槽颜色、原生属性覆盖及组件内部 intrinsic 测量适配。
十二槽的当前入口按上面的 2026-10-05 配置确认迁到状态 Token / 原生属性，不再保留旧 nullable Colors 对象。
目的在于保留 Compose 状态所有权和必要布局关系，不增加通用布局或 Shape 框架。
任意路径/切角 Shape 及外部 hoisted InteractionSource 明确排除该阶段范围，原理由是避免在组件内建立通用 Shape 框架；交互源在下述剩余移植批次补齐。
2026-11-08 本轮维护者授权修订历史范围：共享 Surface 已有形状、裁剪、路径描边和反馈能力，因此新增 SegmentedButton.Shape 直接消费该能力。
null 保留原生 CornerRadius 与行默认，旧调用无需迁移；显式形状不改行布局、选择所有权和图标动画。
上游 itemShape 的切角端点可用 CutCornerShape 的逻辑四角表达，行的 BaseShape 仍是原圆角便利入口。
内部 Surface.ShapeLayoutDirection 单独传入按钮的逻辑方向，chrome 继续 LTR，保留原有 physical place 内容布局；不得把整个 Surface 改为 RTL 后再镜像内容。

进入途中反向曾暴露共享 AnimatedVisibility 缺口：Exit.None 缺失 fade/scale 规格时错误用 Snap，
且缩放中心使用像素 Point/Snap 而非比例坐标 spring。历史确认保留在上面的拆分前组件记录，
当前共享实现见仓内 [EnterExitMotion](../../../../modules/ComposeAnimation/ComposeAnimation.Avalonia/AnimatedVisibility/EnterExitMotion.cs)。
复核 ResetNoSnap 后保留状态改变时重建通道规则；fade/scale fallback stiffness400、scale 阈值 0.002，
origin 为比例坐标默认 spring、阈值 0.01。组件不复制依赖动画，也不新增公共 API。
当前 ComposeAnimation 通过仓内 ProjectReference 构建；历史记录中的打包版本不应覆盖现有项目引用。

## 一致性边界与历史观测

真实桌面、文字 raster 和屏幕阅读器体验未经无字形场景验收。
旧主线合入记录中，全量双端结构化事实相等、截图在既定容差内且重复捕获稳定，未放宽门禁。
当时代表性 FAB Default Extended 反向、菜单反向、Medium Toggle 反向和 FilterChip 反向选择回归也稳定，
但不代表 FAB/Chip 全量验证；依赖升级后的状态应重新采集，不沿用历史通过结论。

双端用例覆盖单/多选、主题/状态、宽高约束、RTL、形状/内容/图标运行时更换、Crossfade、
选择反向、按压/取消/禁用、键盘释放、部分 content 颜色覆盖及空间 overshoot。
非文字 marker 仅隔离布局、颜色和图标动效，不能替代真实标签验收。

## 验证入口

- [控件测试](../../../../tests/Material3Expressive.Tests/SegmentedButtonTests.cs)：外部选择/Automation、键盘释放、行 intrinsic 与 RTL、ItemsSource/图标模板、Token 与原生覆盖、空间 overshoot、模板/detach 清理。
- [配置回归](../../../../tests/Material3Expressive.Tests/ChipTokenConfigurationTests.cs) 的 Segmented 场景检查图标尺寸/间距 Token、普通 Style 对当前颜色与行圆角的覆盖，以及移除后恢复。
- [Avalonia 双端用例](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/SegmentedButtonCases.cs) /
  [Compose 双端用例](../../../../tests/VisualParity/reference/src/main/kotlin/cases/SegmentedButtonCases.kt)
- [Catalog](../../../Material3Expressive.Catalog/MainWindow.axaml) 提供真实内容组合；其事件处理见
  [MainWindow.axaml.cs](../../../Material3Expressive.Catalog/MainWindow.axaml.cs)

从仓库根目录执行，环境与结果分类见 [VisualParity](../../../../tests/VisualParity/README.md)：

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj -c Release --filter FullyQualifiedName~SegmentedButtonTests
./tests/VisualParity/parity.ps1 self-test --family segmented-button
```

`self-test` 重新采集双端并检查重复捕获及额外被动截图的稳定性；执行完成、稳定、
`withinTolerance` 与严格一致是不同结论。已接受差异仍保留真实参考和精确比较结果，
不得修改门禁来隐藏差异。复核时记录代码与依赖版本、执行环境和新生成的报告，
分别说明执行错误、双端差异、稳定性及未覆盖项。

## 外部交互源补齐

2026-11-03 剩余移植批次授权新增可选 `InteractionSource`，复用 MaterialInteractionSource/controller。
固定 SegmentedButton.kt 的 interactionCountAsState 以有符号计数累加事件，不使用 bool、身份集合或零下限。
换源时保留 remember 的计数；旧原生事件在退订前配对取消，新 indication 不重放旧开始事件。
外部选择职责、原生键盘激活以及 ItemsSource 的同级 ContentPresenter 层级保持原约定。
卸载重置计数；图标槽 Stop 必须先取消 Transition 循环，再移除动画宿主和释放 CTS，单独 Dispose CTS 不会取消等待帧。

SegmentedButtonInteractionSourceTests 覆盖重叠、未配对结束、换源、模板化 ItemsSource、禁用和原生事件配对。
2026-11-03 `segmented-button-source` 24 例（运行 `20261103-112456-12bcfe6a`）结构化事实全部相等，
截图全部 withinTolerance，零执行错误；6 个 count 场景存在 Compose extraImages 不稳定，Avalonia 重复检查稳定。
不能将此次 self-test 记为全通过。颜色描边与图标栅格的容差未修改；旧失败运行保留为清理缺陷修复前证据。
随后原有 `segmented-button` 全部 75 例（`20261103-113608-3b8f6809`）完成 self-test：
2 equal、73 withinTolerance、0 different、0 执行错误，双端两类重复检查全部稳定。

本轮显式路径扩展的 `segmented-paths` 双端 self-test：111 个用例全部通过（2 equal、109 withinTolerance），
执行错误 0，双端重复及附加截图稳定。覆盖静态切角/百分比/凹路径、RTL、单项/三项及按压、反向、运行时改形状。

## 独立 Icon 入口（2026-11-09）

本轮依据维护者对缺失 API 与职责调整的明确授权，将已存在的内部 Icon 实现提升为公开
`SegmentedButtonIcon`；固定 AndroidX / Core 的 `SegmentedButtonDefaults.Icon` 与 `ActiveIcon`
分支相同。此前仅整颗按钮可以消费该动画，现在自定义组合可直接使用 `IsActive` 与两内容槽。
默认 SegmentedButton 模板绑定到相同控件，不保留第二套动画实现，也无公开 API 删除或迁移。

保留无 inactive 槽时 `AnimatedVisibility(fadeIn + scaleIn, ExitTransition.None)`，缩放原点为
物理左下角；有 inactive 槽时使用 Crossfade，稳定布尔状态对象避免反向时重新挂载调用者控件。
内容/模板改变只更新已有 presenter，不重新创建 remembered transition；切换有无 inactive 槽
才改变上游分支。停止时显式释放已退休动画槽中的 presenter，避免其仍持有调用者的 Control。
主题向控件提供 IconSize / effects / spatial 输入，默认勾号与原按钮共用固定向量路径。

行为验证入口为 `SegmentedButtonIconTests`，双端为 `segmented-button-icon`，直接调用真实
`SegmentedButtonDefaults.Icon`，覆盖三种内容分支、初始选中/未选中、方向、尺寸约束、进入退出、
反向、运行中换内容和卸载重挂；旧 `SegmentedButtonTests` 验证默认模板迁移。
不同宽度两槽的 RTL 用例还发现共享 AnimatedContent 的重复镜像：ContentSlotPanel 与
ContentViewport 先用 RTL 算布局坐标，Avalonia Visual 又镜像该子树。按本轮授权修正这两个
Arrange 的逻辑坐标；原生镜像完成 Start/End 的方向解析，动画变换仍沿用原定义。
实际调用者 SegmentedButton、PullToRefresh 与 ClockFace 未用反转 alignment 补偿此问题。
共享回归新增 6 种不同尺寸/Start/End/Center/方向组合，修前仅两项 RTL Start/End 失败，
修后 AnimatedContent/Crossfade 的 100 项测试通过，三组件的 71 项行为测试通过。

双端运行 `segmented-button-icon-final` 的 31 例均稳定、执行错误 0：
12 equal、3 withinTolerance、16 different。15 个静态用例通过；16 个动态用例保留以下未解决差异，
不能把新增入口或其底层动画记为完全一致，也未修改参考、容差或删除失败用例：

- 单槽 Exit.None 在 401000µs 变更提交帧：Compose 仍保留旧内容和自然尺寸，Avalonia 已变为 0×0；416000µs 相等。
- 单槽与双槽在 65000µs / 145000µs 中途反向后仍有动画像素差异，不能归类为静态栅格差。
- 无反向双槽在部分采样中也存在 1–2 通道值的颜色差；图标区域平均差超过既定容差，原因尚未完全确认。

不同尺寸 RTL 两槽的错误对齐已消除，初始进入提交帧现严格相等；其余反向差仍保留。
单槽的物理左下缩放原点由显式 LTR 动画宿主保留，内容 presenter 仍消费调用方方向。
新增实际变换范围测试验证两方向相同原点，独立入口行为测试最终 6 项通过。
默认模板的完整 `segmented-button-public-icon-regression` 共 111 例，初次 108 项通过，
3 个 RTL 单槽用例揭示了原点回归；修复后在 `segmented-button-rtl-final`、
`segmented-button-path-rtl-final`、`segmented-button-multi-path-rtl-final` 分别重跑并全部
withinTolerance、稳定且零执行错误。保留初次失败证据，不把分批回归表述为一次全量全通过。
文字图标、真实桌面与辅助技术未经这些非文字用例验证。

### 换组时的自动化角色

固定 AndroidX 与 Core 的 SegmentedButton.kt 中，单选重载使用 selected Surface 并指定 RadioButton
角色，多选重载使用 checked Surface，只有单选行提供 selectableGroup。Avalonia 将同一个控件
重新挂入另一种行时保留现有 peer。该 peer 按当前行提供 SelectionItem 或 Toggle，单选时从
当前行获取 SelectionContainer。单选行只返回以自己为最近分段行为容器的已选项。

Avalonia 12.1.5 的 Win32 AutomationNode.GetPatternProvider 和已取得的原生 Selection/Toggle
操作均通过 AutomationPeer.GetProvider 查询当前模式。CLR 接口类型本身不能说明模式当前可用。
失效模式的操作拒绝执行；有效操作经 ButtonAutomationPeer.Invoke 走原 Click 和禁用保护，
选中状态仍由调用方写回。挂载或脱离单选行会通知 SelectionContainer 变化，IsSelected 变更
只通知当前模式的属性。Win32 的属性通知只序列化可转换的标量；客户端可重新查询容器对象。
