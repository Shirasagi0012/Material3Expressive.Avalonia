# WideNavigationRail 实现说明

## Token 配置路径

内部必需 spring 的 stiffness 必须大于零。模板首次挂载、重挂或资源暂时撤回时，未就绪配置不构造或提交运行时 spring；有效配置恢复后重新提交当前视觉目标。正在运行的通道继续使用已验证并捕获的规格，不回退 Expressive、Snap 或另一套默认值。

主题将宽度、间距、排版与运动规格绑定到控件/内部部件的有效属性；布局、按压和动画不再另查 Token。Modal 最大宽度使用同一 ExpandedContainerMaxWidth 默认来源。IconPosition=null 仍表示跟随展开目标，IndicatorPadding=null 仍在两个有效 padding 之间插值。

State 保留共享身份和首次规格捕获。固定 [AndroidX WideNavigationRailState.kt](https://github.com/androidx/androidx/blob/f3ed195f0c9ef9eafe437351d974c9ec49ecc2ea/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/WideNavigationRailState.kt#L83-L145) 与 [Core 同文件](https://github.com/JetBrains/compose-multiplatform-core/blob/a9e47e8aa04c95cfe572ab4297c770f3cbfb234e/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/WideNavigationRailState.kt#L83-L145) 的 rememberSaveable 未以规格为 key，构造器持有只读 animationSpec，expand/collapse/toggle 使用同一捕获值，没有后续更新入口。本地第一个消费者提供规格，是共享 hoisted state 的 Avalonia 挂载适配；后续主题变化不重建 State 或改变已捕获规格。

Attach 会登记消费者，但有效规格尚未到达时不创建动画通道；第一份有效规格到达后按当前 State 初始化。尚未完成该初始化的显式 Expand/Collapse 会以带上下文的 InvalidOperationException 失败，不等待、不排队，也不替换 State；恢复后后续请求正常执行。若首个消费者在首次就绪前卸载，剩余消费者可完成初始化；已有动画作用域的多消费者取消/释放规则不变。

本文面向维护者；使用入口见 [README.md](README.md)。固定基线以
[upstream-baseline.json](../../../../docs/upstream-baseline.json) 为准：
AndroidX `f3ed195f0c9ef9eafe437351d974c9ec49ecc2ea`（Material3 1.5.0-alpha27），
Compose Multiplatform Core `a9e47e8aa04c95cfe572ab4297c770f3cbfb234e`（v1.13.0-alpha01）。
默认逻辑对照 AndroidX，桌面输入与平台实现对照 Core，不用浮动 HEAD 替代。

## 上游与本地职责

主要入口是固定提交的 [AndroidX WideNavigationRail.kt](https://github.com/androidx/androidx/blob/f3ed195f0c9ef9eafe437351d974c9ec49ecc2ea/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/WideNavigationRail.kt)
及 [Core WideNavigationRail.kt](https://github.com/JetBrains/compose-multiplatform-core/blob/a9e47e8aa04c95cfe572ab4297c770f3cbfb234e/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/WideNavigationRail.kt)。
下文 Material3 路径均以 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/` 为前缀。

另需固定 `NavigationItem.kt` 的 AnimatedNavigationItem、AnimatedMeasurePolicy、placeAnimatedLabelAndIcon；
原记录核对两个仓库的这两个文件分别相同，桌面输入与动画提交时序另按 Core 固定源码核对。

| 上游符号 / 文件 | 本地职责 |
| --- | --- |
| WideNavigationRail、WideNavigationRailDefaults、Arrangement | [WideNavigationRail.cs](WideNavigationRail.cs)、[WideNavigationRailLayout.cs](WideNavigationRailLayout.cs)、[NavigationRailArrangement.cs](NavigationRailArrangement.cs) |
| WideNavigationRailState / Value | [WideNavigationRailState.cs](WideNavigationRailState.cs)：目标、原始 spring 当前值与多消费者生命周期 |
| AnimatedNavigationItem / AnimatedMeasurePolicy | [WideNavigationRailItem.cs](WideNavigationRailItem.cs)、[WideNavigationRailItemLayout.cs](WideNavigationRailItemLayout.cs)、[WideNavigationRail.axaml](WideNavigationRail.axaml) |
| ModalWideNavigationRail、水平锚点、SnapFlingBehavior | [ModalWideNavigationRail.cs](ModalWideNavigationRail.cs)、[ModalWideNavigationRail.axaml](ModalWideNavigationRail.axaml)：Popup、items 迁移、scrim、拖动与关闭时机 |
| NavigationRail / WideNavigationRail 的相关 Token | [WideNavigationRailTokenSource.cs](WideNavigationRailTokenSource.cs)、[组件 Token](../../Tokens/MaterialTokens.Comp.WideNavigationRail.cs)、[WideNavigationRailPaddingConverter.cs](WideNavigationRailPaddingConverter.cs) |
| Core LSQ2 速度拟合 | 共享 [VelocityTracker](../../Foundation/Input/VelocityTracker.cs)，组件提交真实时间戳样本 |

## 布局、Item 与 Modal 生命周期

Item 模板的布局容器使用透明背景，让整个矩形参与 hover 与点击命中，包括图标与标签之间的空隙、
胶囊外的留白；反馈仍只绘制在胶囊内，对齐 NavigationItem.kt 外层 Box.selectable 与内层 indication。
Wide 和 Modal 共用这一 Item 模板，展开、收起及位置动画期间均沿用实际 Item 边界。

- `WideNavigationRail.axaml` 组合 Surface、物理 inset、内容 padding、header 和 ItemsPresenter。
  `WideNavigationRailLayout` 的四条 animateDpAsState（最小宽、宽度上限、项间距、项最小高度）使用 `AnimatedState<float>`。
  每条轨迹在 attach 时以当前目标为初值创建，不播放进入动画；`UpdateTarget` 把目标合并到到达帧，不再额外等一帧。
  Dp 弹簧阈值保持 0.1 DIP。未就绪规格（stiffness ≤ 0）不提交。
  脱离时 Dispose 这四条轨迹：Modal 把 overlay 移入 Popup 时 layout 会脱离再挂上，
  旧轨迹不会写回新 layout；隐藏 rail 打开后，宽度弹簧从新 layout 的当前目标开始，
  不会因脱离过程中 token 短暂回落到 0 把表面缩到 0 而 scrim 仍淡入。
  默认宽度收起 96、展开至少 220、至多 360 DIP；header 与项内容决定是否继续增宽。
  Compact 下，默认顶部内容留白和 header 间距各为 32 DIP，收起时项间距为 2 DIP。
  内联栏和模态弹层消费同组容器 Token，显式 `ContentPadding` 优先于默认顶部留白。
  横向像素取整、保存展开最大宽、反向时的宽度约束和逐项测量顺序按上游保留。
  物理像素转回 Avalonia DIP 时使用原始 double 布局缩放，避免 float 除法误差被默认 LayoutRounding
  再向上取整成额外 1 像素，影响分数缩放下展开/收起动画的项高度、居中位置和排列。
  外层策略读取每项测量值；ItemsPanel 的总可用尺寸不变时，仍把子项测量失效传回外层，避免动画宽度滞后一帧。
- `NavigationRailArrangement` 提供 Top、Center、Bottom、SpaceBetween、SpaceAround、SpaceEvenly 和 SpacedBy。
  Center 按整个容器居中；有 header 时其他排列使用 header 下方的空间。
  SpacedBy(0, Center) 仍按剩余空间居中，不能替换标准 Center。
- `WideNavigationRailState` 仍使用 DefaultSpatial Animatable，而不是 animate*AsState。它要保留显式 Expand/Collapse/Snap、中断速度和多消费者作用域。
  TargetValue 是目标；CurrentValue 只有原始值恰好等于 1 时才为 Expanded，空间 spring 的过冲期间也为 Collapsed。
  实际布局和 item 的展开目标跟随 TargetValue。
- `WideNavigationRailItemLayout` 翻译 AnimatedMeasurePolicy / placeAnimatedLabelAndIcon，含纯 icon 分支。
  选择进度与指示器透明度共用一条 DefaultSpatial `AnimatedState<float>`，Top→Start 位置使用另一条，标签颜色使用 DefaultEffects `AnimatedState<Color>`。
  浮点阈值 0.01；颜色弹簧不覆盖阈值。图标颜色按上游直接更新。
  非 Modal item 的状态跟随着色控件；Modal item 把这三条状态固定在窗口根 Scope 上，使 movableContentOf 的宿主转移不重置速度。
  真正脱离或 hidden 内容重新挂载时 Dispose，下一次挂载按当前目标新建身份，不播放收起到展开的进入动画。
  标签透明度为 `4 * (progress - .5)^2`；padding 插值裁到 0..1，布局保留空间 spring 过冲。
  Top 标签样式在目标 Top 且进度小于 .5 时为 LabelMedium，其余为 LabelLarge。
- Icon presenter 将 WideNavigationRail.IconSize Token 24 DIP 作为 MaterialSymbol.DefaultSize 传给无显式尺寸的
  MaterialSymbol；组件不为用户图标施加固定宽高约束。
- Item 复用共享交互控制器和 Surface ripple。目标 Top 时按实际 item 宽、56 DIP 指示器宽和固定 12 DIP 纵向偏移映射按压；
  目标 Start 时不映射。默认焦点呈现使用固定 Compose 的 opacity 状态层。
  Top / Start 目标切换时复用 Surface 的卸载/挂载流程，按上游 indication 节点重建语义清空反馈；Button 的点击入口继续生效。
- Token 保留 System 引用、disabled 0.38 alpha 与默认 padding 的尺寸派生关系；资源变化继续驱动模板和布局。
- `ModalWideNavigationRail` 将同一个 ItemsPresenter 迁入 PopupOverlayLayer 内的模态 Popup，保留 item 对象和外部选中状态。
  非 hidden 模式按 movableContentOf 保留进行中的 Item 动画；hidden 模式在内容重新挂载时释放旧的 AnimatedState，
  按当前目标初始化位置、选择与颜色，对齐上游首次组合内容的动画初值，不额外播放收起到展开的进入动画。
  hidden 的水平锚点动画归属 rail 状态，在浮层关闭后仍保留并完成；再次打开从收起锚点滑入。
  替换 State 或卸载 rail 时释放该锚点状态，对齐上游 remember(state) 的生命周期。
  常驻模式始终保留收起态占位；隐藏模式不占布局空间，并以水平锚点处理滑出与拖动。
  position 与 scrim 是 DefaultEffects 的 `AnimatedState<float>`，跟随 rail 的挂载与浮层开关；
  水平偏移仍是 DefaultSpatial Animatable（拖动、速度、边界和 fling 不是 animate*AsState），挂在 rail 的子 Scope 上。
  modal 宽度使用 FastSpatial。替换 State 时先抑制 position 对旧偏移的跟随，再释放该偏移。
  拖动释放保留上游 LSQ2 速度计算、125 DIP/s 阈值、半程目标选择及 SnapFlingBehavior 的增量消费与边界停止。
  程序化偏移动画允许过冲。拖动关闭回调仍属于锚点任务，新目标替换该任务时一并取消其等待的外部状态动画。
  因此上游拖动关闭后可能出现 TargetValue=Collapsed、CurrentValue=Expanded、IsAnimating=false，不强行统一两个状态。
  2026-10-14 对照：静态端点与这些 AnimatedState 的静止初值对齐。空闲时改变目标后，提交与首次采样落在同一到达帧，
  比 Compose `animate*AsState` 的下一帧首采样大约早一帧；过程中的宽度、位置、选择和颜色会领先，弹簧终点重新对齐。
  这是 AnimatedState 的提交时序，不在组件里加回额外等帧。`WideNavigationRailState` 与水平偏移仍走 Animatable，拖动回弹不受这条提前采样影响。
- Modal 阻挡背景指针输入、限制 Tab 和程序化焦点、关闭时恢复先前焦点。Escape 在 KeyUp 关闭；
  ShouldDismissOnBackPress 仅控制 TopLevel.BackRequested，不关闭上游 commonMain 的 Escape KeyUp 分支。
  自动化暴露 pane 和挂载期间可操作的 scrim。默认名称分别读取固定 Core 的 `WideNavigationRailPaneTitle` 和 `CloseRail`，显式 `AutomationProperties.Name` 优先。

## 已确认 API 与宿主边界

以下确认与历史观测依据来自[拆分前组件记录](https://github.com/Shirasagi0012/Material3Expressive.Avalonia/blob/cbbd37e1f85ea992287108235a707b8d87bf30eb/src/Material3Expressive/Components/WideNavigationRail/README.md)；不以当前代码反推维护者授权。
2026-10-03 维护者确认 Wide/Modal 的状态、内容槽、selectable 和排列 API“采用推荐 API”。
用 ItemsControl 内容/模板、可共享的 hoisted State 及外部 IsSelected 表达上游职责，形状使用 CornerRadius，
最低交互尺寸使用当前桌面默认 48 DIP；不新增通用 Modal/手势框架。
State 可由同一宿主多个消费者使用，最后一个卸载才取消动画；跨 TopLevel 共享未经验证。

同日确认独立 ExpandedHeader：Avalonia Control 无法同时属于两个父节点，收起与展开 Header 需要独立实例，
数据/模板则可创建两份内容。范围是 Wide/Modal 的 Header 与宿主，不改变默认颜色、形状和动画。
最初的普通 OverlayLayer 方案已由 2026-10-04 的
[Dialog / Popup 窗口内宿主决定](../../../../docs/DECISIONS.md#dialog--popup-的窗口内宿主与模态职责)替代。
当前 ModalPresenter 接管客户区覆盖、焦点约束/恢复和清理，Rail 继续拥有 State、同一 ItemsPresenter、
Header、scrim、拖动及关闭时机；没有套用基础 Dialog 的 200/100ms 居中缩放。
Escape KeyUp 与 Dialog KeyDown 的边界见
[Dialog 的平台宽度和 Escape 时机](../../../../docs/DECISIONS.md#dialog-的平台宽度和-escape-时机)。

共享[反馈/激活](../../../../docs/DECISIONS.md#共享交互反馈与键盘激活职责)、
[桌面焦点](../../../../docs/DECISIONS.md#core-desktop-原生焦点反馈)、
[聚合排版](../../../../docs/DECISIONS.md#聚合-textstyle-与-token-层文字单位换算)及
[颜色转换](../../../../docs/DECISIONS.md#composeanimation-颜色转换与原始动画终值)按原文范围复用。

## 已接受的纵向动画改进

2026-10-03，维护者确认不再复现固定 Compose 展开/收起过程中的整数布局抖动。
依据为 125% 缩放的真实日志与固定源码中的多层 roundToPx、整数 lerp、居中截断和排列取整；
维护者确认上游也存在抖动，并授权连续化布局改善体验。
内置布局的项最小高度、项间距、纵向 indicator padding、内容高度、图标位置、居中偏移和整组排列
保留小数物理像素；静态尺寸先按原来的规则取整，再由现有动画进度连续连接。
居中与排列的整数端点偏差随进度平滑补偿，完整展开/收起及独立 Top / Start 覆盖保留原来的静态位置。
整组排列使用最近的端点组合，补偿权重在任意动画轴的中点平滑归零，避免端点切换新增跳变。

移动的 item、ItemsPresenter、容器和布局面板关闭 UseLayoutRounding；图标和标签 ContentPresenter
保留原来的内容测量取整，并由外层容器承载小数坐标。自定义模板或 ItemContainerTheme 若重新开启移动容器的
取整，会再次量化位置。C# / XAML 公共 API 与用法没有变化，没有额外的动画轨迹或停稳后的切换路径。
保留 spring 参数、过冲和中断速度、横向取整、标签透明度与 LabelMedium / LabelLarge 切换；
字体样式改变导致的内容测量变化和布局公式本身的平缓折返不属于这次消除的整数抖动。

这项改进同时用于 Wide 与 Modal 的 WideNavigationRailItem；常规 NavigationRail 不在本次修改范围。
展开/收起过程的 geometry 与 raster 可以偏离固定 Compose，因此相应 parity 用例继续保留真实 different，
没有修改参考、夹具或容差来制造通过。该决定不改变 ComposeAnimation；静态端点继续核验。
维护者明确本次不新增专门测试，改后的真实桌面视觉体验由维护者核验。

## 已接受的鼠标速度适配

2026-10-03 维护者确认保留 Avalonia 真实 PointerMoved 历史及固定 Core 的 LSQ2 算法，
范围仅为 Modal 鼠标拖动的释放轨迹，目标选择算法与容差不变。
Core `SyntheticEventSender.updatePointerPosition` 在内容重排后以原坐标/时间戳重发 Move，零位移样本进入速度拟合；
Avalonia 没有同样重发路径，不在组件或夹具中复制样本。GetIntermediatePoints 没有独立时间戳，不为其伪造时间。

旧 `modal-wide-navigation-rail.dynamic.hidden.fling-return` 反向快速拖动中，
最后三个 Move 在 Compose 源历史各出现两次；拟合结果为 Compose 1071.429 DIP/s、Avalonia 749.999 DIP/s。
目标选择相同而释放轨迹不同。这是具体输入历史的观测，不是两个引擎恒定速度比。
确认来源与原始诊断上下文见本文件引用的固定历史记录。

## 未消除的问题与证据边界

Indicator 的 Avalonia SaveLayer alpha 合成与固定 Skiko ModulateAlpha 每次 paint 的 Float 乘法有混色差异。
旧退选 64ms 像素为 Compose `#EEE7FA`、Avalonia `#EEE6F9`。
维护者在 2026-10-03 确认“暂留差异，之后处理”，暂缓新增绘制器；范围仅为 Wide Item 的选择/退选混色，
不等于已对齐，也不是通用绘制能力决定。维护者另行调整过 visual parity 容差并明确无需为该差异追加测试，
旧门限下失败不能当作新门限结论；复核须记录实际容差版本。

纵向连续化的历史验证只重采 Avalonia，复用固定 Compose 参考，没有追加 JVM 重采或完整重复性自检。
静态端点保留原位置，动态 geometry/raster 存在预期 different；与改前 Avalonia 的对比只改变纵向几何，
状态、颜色、点击和横向几何不变。不要把改动前 Wide 全部 equal/withinTolerance 的验收当成当前动态轨迹的保证。

旧 125% 布局输入回放取维护者的 498 次观察，将 Home 收起时 `211 → 212 → 211 → 212 px`
变为 `211.699 → 211.656 → 211.607 → 211.556 px`，终点三项图标仍是 `207 / 292 / 377 px`。
这是实际产品布局的输入回放，不能替代真实桌面观感核验。维护者要求改后桌面视觉由其人工核验，
后续验收需补充相应的真实桌面观察，不能从回放数字推定完成。

PopupOverlayLayer 迁移的旧回归重新采集同矩阵并做重复自检，与冻结的迁移前 Avalonia 在读数和 PNG 上一致，
既有 Compose different 保留；测试宿主补齐 VisualLayerManager / Background，不改布局、时间线和容差。
该历史比对只证明当次宿主迁移保持行为，不消除纵向、混色或速度差异。

尚未实现 Android predictive back；真实文字/字体图标栅格、人工桌面操作、屏幕阅读器、触屏拖动及跨 TopLevel 状态共享未经验证。

## 跟踪诊断入口

[RailLayoutTrace.cs](../../../Material3Expressive.Catalog/RailLayoutTrace.cs)保留布局诊断，
[MainWindow.axaml.cs](../../../Material3Expressive.Catalog/MainWindow.axaml.cs)中的 TraceWideRailLayout 当前为 false，
并非旧记录所述默认启用。需要调查时可临时开启，再运行 Catalog 展开/收起；结束后恢复关闭。
它在动画结束后将 JSONL 写入系统临时目录的 Material3Expressive/rail-layout-traces，并打印 `RailTrace saved:`。

记录横轴为目标改变后的 Stopwatch 时间、序号为布局观察次数，不是屏幕呈现帧号；坐标是客户区物理像素。
包含实际边界、DesiredSize、UseLayoutRounding、图标/标签边界、项间距/高度与端点补偿前后值。
layoutModel 为 `continuous vertical geometry with Compose integer endpoints`，补偿前字段带 BeforeEndpointCorrectionPx。
采集在 LayoutUpdated 后读取，内存缓冲至动画结束，不主动送帧或重新布局。诊断文件是本地输出，不是仓库依赖或可共享证据链接。

## 验证入口

从仓库根目录执行，环境与结果含义见 [VisualParity](../../../../tests/VisualParity/README.md)：

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter FullyQualifiedName~WideNavigationRailTests
./tests/VisualParity/parity.ps1 prepare-reference --family wide-navigation-rail
./tests/VisualParity/parity.ps1 run --family wide-navigation-rail
./tests/VisualParity/parity.ps1 self-test --family wide-navigation-rail
```

固定参考源码与配置不变时，无需每次 prepare-reference。
[WideNavigationRailTests.cs](../../../../tests/Material3Expressive.Tests/WideNavigationRailTests.cs)、
[Avalonia 双端用例](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/WideNavigationRailCases.cs)和
[Compose 用例](../../../../tests/VisualParity/reference/src/main/kotlin/cases/WideNavigationRailCases.kt)是已跟踪的复现入口。
Catalog 入口为 [MainWindow.axaml](../../../Material3Expressive.Catalog/MainWindow.axaml)。

[ModalWideNavigationRailTests](../../../../tests/Material3Expressive.Tests/ModalWideNavigationRailTests.cs)、
[Modal Avalonia 用例](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/ModalWideNavigationRailCases.cs)与
[Modal Compose 用例](../../../../tests/VisualParity/reference/src/main/kotlin/cases/ModalWideNavigationRailCases.kt)另行覆盖浮层：

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter FullyQualifiedName~ModalWideNavigationRailTests
./tests/VisualParity/parity.ps1 prepare-reference --family modal-wide-navigation-rail
./tests/VisualParity/parity.ps1 run --family modal-wide-navigation-rail
./tests/VisualParity/parity.ps1 self-test --family modal-wide-navigation-rail
```

Wide 矩阵包含两种形态、六种排列、Header、独立位置/标签/选择/禁用、主题/RTL/Insets/尺寸约束、
颜色/位置覆盖、SpacedBy，以及展开/收起/中断、快照、主题/选择/按压/取消/hover/键盘。
Modal 增加 HideOnCollapse、scrim、Escape、隐藏拖动/快速释放；参考端提供真实客户区尺寸、焦点和 density-scaled slop。
位置通过公开 LayoutCoordinates 链读取，避免固定 Core RectManager 缓存与当前绘制暂时不一致。
这些用例调用真实组件、以几何内容隔离字体栅格；仍应分别读取静态端点和动态预期 different。

上述命令与覆盖说明不代表当前修订已执行全量验证。旧测试数量与未跟踪 artifacts 不作为当前验证结果；
详细历史结果见[固定修订的原记录](https://github.com/Shirasagi0012/Material3Expressive.Avalonia/blob/cbbd37e1f85ea992287108235a707b8d87bf30eb/src/Material3Expressive/Components/WideNavigationRail/README.md)，复核以跟踪测试和新生成报告为准。
`run` 执行完成、`self-test` 重复稳定与两端相等是不同结论，必须分别报告。

## 2026-11-09：补齐容器 Shape 参数

保留上文 2026-10-03 的原始决定与理由：当时以 CornerRadius 适配默认圆角，避免新增形状框架。
本轮维护者明确授权缺失 API 与历史决定修订；固定 AndroidX/Core 的 WideNavigationRail `shape`、
Modal `collapsedShape` / `expandedShape` 都是任意 Shape，当前共享 MaterialSurface 已支持逻辑切角、
百分比圆角和可变 outline，因此扩展这些入口无需新框架。默认 null 保留原圆角 API，无调用方迁移。
两层 Modal Surface 绑定同一 ExpandedShape，保证绘制与裁剪一致；不插值两个形状，固定上游也是
各容器独立使用其 shape。现有纵向连续化与鼠标速度决定不在本次修订范围。

新增 WideRailShapeTests 验证替换、RTL、反转、恢复默认和 reopen；双端独立 families
`wide-navigation-rail-shapes` / `modal-wide-navigation-rail-shapes` 覆盖静态端点、反向展开和形状替换。

### 本轮双端验证记录

`wide-navigation-rail-shapes` 12 例：10 equal / 2 different；`modal-wide-navigation-rail-shapes` 24 例：
20 equal / 4 different。全部无执行错误且重复稳定；24 个静态端点及 6 个运行时形状替换均逐项/逐像素相同。
已检查 RTL 切角容器实际双端图。6 个 reverse 仍 different，包含既有纵向连续化、标签混色以及横向尺寸/动画时序读数，
不能把全部差异归入已接受的纵向连续化决定；这些轨迹没有在本轮修改，也没有放宽门限。
产物位于 `artifacts/visual-parity/runs/<运行名>/summary.md`。

额外运行无显式形状的 `wide-reverse-control` 与 `modal-wide-reverse-control`：两者仍 different，
与对应新形状用例的全部测量点分别 10/10、12/12 样本完全相同，确认这些读数差异并非 Shape 接入引入。

## 任意纵向排列（2026-11-09）

本轮维护者授权新增 API：`NavigationRailArrangement` 从 sealed record 开放为可派生不可变 record，
公开 Arrange(density, totalSize, sizes, positions)，对应固定 Arrangement.Vertical。保留全部旧成员和相等性，
无需破坏性迁移。没有为唯一实际消费方新建通用 Column 框架。

固定 WideNavigationRailLayout 在测量每项之后，给非末项加已取整的动画间距，再调用排列。
自定义分支按此传入整数物理像素，不尝试猜测应用算法的连续插值；内置排列继续使用已确认的连续公式与端点残差。
自定义 Center 算法也不等于标准 Center 的身份，因此仍以 Header 下方空间为总高。
Modal 通过现有 Arrangement 绑定传入浮层，保留同一个应用对象。动态替换只触发布局，保留状态和项目身份。

`CustomRailArrangementTests` 验证回调坐标、反序、动态换回默认、展开及模态转移。
`rail-arrangement` / `modal-rail-arrangement` 双端使用真实 WideNavigationRail / ModalWideNavigationRail，
覆盖自定义内缩/反序、空/单项、约束、LTR/RTL、展开反向和中途替换；结果见本轮报告。

本轮 `rail-arrangement-verified`：25 例中静态 19 例全部 equal，6 个展开/反向/中途换排列时间线 different，
均重复稳定、零执行错误；展开终点恢复一致。`modal-rail-arrangement-delivery` 的 8 个静态模态场景全部 equal。
动画失配包含既有状态 currentValue 与尺寸/位置轨迹，未将自定义静态通过扩大为动画一致。
相关控件行为测试 46 项通过，Catalog 构建通过；没有更改参考、规格或容差。

## 2026-11-09：普通宽栏 Insets 消费

本轮维护者明确授权共享能力与历史决定修订。原先直接应用物理 Insets 的路径避免了在共享环境缺失时
建立局部模拟；现在共享 PaddingScope 已能表达固定 `WideNavigationRail.kt` 的 windowInsetsPadding。
AndroidX/Core 对应文件同 blob `ad1a3a9502bc477ec1ed0daecf33f1ea56e437e9`。
普通宽栏在 owner 上发布消费，内部 Border 应用剩余量，项目逻辑内容与 Header 同时继承。
Modal 在内联/独立弹层间搬移内容，需要各呈现宿主独立的消费作用域，因此明确覆盖内部
ConsumesInlineInsets=false；不把声明 owner 上的消费错误地当作弹层消费。
ContentPadding、宽度动画与状态职责不变，没有改写既有动画轨迹。

本轮 navigation-insets-wide-delivery 共 50 例全部 equal（其中普通宽栏新增 20 例），执行错误为零、重复稳定。
相关普通/模态宽栏及自定义排列行为回归 56/56，整仓构建通过。


## 2026-11-09：Modal 实际呈现根的 Insets 消费

保留上一节的原决定与理由：普通栏迁移时，Modal 会把同一 ItemsPresenter 在声明树与独立弹层间搬移，
因此不能直接在声明 owner 上发布 WindowInsets，也不能据普通栏结果宣称完成。
本轮维护者明确授权缺失组件能力、共享接入和历史决定修订；现在用现有局部消费作用域完成两条路径。

固定 AndroidX/Core `WideNavigationRailLayout` 的调用方 modifier 先进入 Surface，内部才应用
`windowInsetsPadding(windowInsets)`。Core `WideNavigationRail.skiko.kt` 用 `Dialog` 创建独立 SceneLayer；
`WindowInsetsPadding.kt` 的 InsetsConsumingModifierNode 通过 LayoutNode 祖先遍历消费节点，不是 CompositionLocal。
因此 inline 继承声明祖先；Dialog 不继承声明祖先消费，但自身 modifier 的 add/union 仍须在新根执行。
4 个双端 proof 实测：祖先消费 40，inline 图标消费 40；Dialog 图标消费 13/7/5/11；
自身 ConsumeInsets 30 时 Dialog 图标消费 30。改前报告保留于 `modal-rail-insets-proof-valid`。

模板在 inline/modal 各用一个 MaterialWindowInsetsPadding。Overlay 保留主题、数据与其他继承，单独以零消费
标识 Dialog 根；modal padding 重放 owner 的原始 ConsumePadding/ConsumeInsets，不复制 owner 的累计总量。
利用已有 BindConsumptionParent 将 Header 实际内容根和移动项目的逻辑根绑定到当前呈现 padding。
绑定随内容替换、增删、模板替换或 items 转移更新；不重建非 recycling HeaderTemplate，原状态和动画身份不变。
显式 Width/MinWidth 的可用内容宽度按实际剩余 Insets 扣除。没有新增通用 scope 框架或改变弹层职责。

新增 ModalRailInsetsTests 覆盖 retained/hidden、LTR/RTL、声明祖先与自身消费、运行时参数、独立 Header、
项目增删、detach/reattach 与 reopen。双端 `modal-rail-insets` 包含静态根验证、宽度与逻辑 padding、运行时
消费变化和反复打开时间线；动画差异单独读取，不因 Insets 接入修改既有运动参考或比较容差。


本单元最终 `modal-rail-insets-verified` 30 例：24 equal、2 withinTolerance、4 different；零执行错误，全部重复稳定。
20 个静态场景逐项/逐像素相同；6 个运行时 Insets 变更场景的消费与几何全部相同，其中两个 RTL 场景仅有
一个物理像素的 R/B 通道 1/255 栅格差，保持原容差。4 个 reopen 时间线仍有既有模态创建时序、
尺寸/位置动画与混色差异；首次/再次打开的首帧（16ms/2416ms），Core 仍在 inline 或尚未组成 hidden 内容，
Avalonia 已进入弹层，故该帧的消费观测也不同，下一帧消费量相同。所有展开/收起终点相等。

用保留的改前 runner 和最终 runner 对旧 retained/hidden reopen 分别重跑：
`modal-insets-retained-before` / `modal-insets-retained-control`、
`modal-insets-hidden-before` / `modal-insets-hidden-control` 各有 18/18 测量样本、18/18 Avalonia 图像字节完全一致，
证明上述既有动画差异未由本次接入引入。未修改这些轨迹或失败参考。
已实际查看 RTL 自身 padding 静态图及 64ms reopen 双端图，未把统计相等扩大为所有动画一致。

新增 11 行为例与原宽栏/模态/排列回归合计 57/57 通过，Catalog Release 构建成功。
同轮审查补充了内容移出/detach 时立即释放消费源，避免旧内容重挂别的树后仍引用旧栏；
也以 1x→2x 的 0.4 DIP caller ConsumePadding 复现旧剩余 10、正确值 9.5，测量前刷新 caller 消费修复。
移出 closed-hidden 内容、非循环 HeaderTemplate 身份与双根重新挂载均有行为覆盖。

### 外部展开状态

固定两仓的 WideNavigationRailState.kt 及 WideNavigationRail.kt 分别相同。原具体类型为默认
Animatable 提供配置和挂载生命周期。本轮按维护者对 API 迁移的授权，将两种栏的 State 改为
IWideNavigationRailState，保留该类型作为默认实现。INotifyPropertyChanged 替代 snapshot 对
targetValue 的订阅；换源和卸载解除订阅。仅默认状态接收内部主题配置和动画作用域。模态面板的
锚点、遮罩和位置动画仍属于面板自身，不能用外部状态的 IsAnimating 代替。

ModalWideNavigationRailTests 覆盖换源、卸载和应用保留展开目标的关闭请求。
双端 wide-navigation-rail.external-state.reverse 与 modal-wide-navigation-rail.external-state.escape
在 19 个采样点都读到相同的 targetValue、currentValue、isAnimating，重复捕获稳定。
普通栏反向的 7 个及模态释放后的 2 个中途采样仍有布局和整图差异。例如 16 ms 普通栏
图标 y 是 150 / 150.425 DIP（Core / Avalonia）；端点全等。既有连续纵向布局与动画轨迹的边界仍适用。

### 目的地交互源

固定 WideNavigationRail.kt 将可选 interactionSource 或 remember 的本地源交给 AnimatedNavigationItem。两种图标位置沿用既有的波纹原点映射，新增属性连接共享 MaterialInteractionController；换源取消旧原生配对并清理旧指示层，重挂仅接收新事件。模态呈现器临时搬移内容沿用既有生命周期。NavigationInteractionSourceTests 对宽轨验证外部反馈、禁用、换源、原生事件及卸载。

`wide-navigation-source` 的九例覆盖两种图标位置、重叠波纹、禁用、换源及键鼠反馈。九例均有图像差异。八例重复稳定；展开位置两次外部按压重叠时，Core 在重复捕获中改变了部分中间帧，单独重跑仍可复现，Avalonia 的重复采样一致。保留原始场景及门限。


### 模态内容的入场与改向

固定 AndroidX 和桌面 Core 的 `WideNavigationRail.kt` 用 `animateFloatAsState` 将外部状态目标转换为位置。位置离开零才组成模态内容，达到 0.3 才把保留式栏切换到展开布局。遮罩透明度也是独立的 `animateFloatAsState`。两者按固定 `AnimateAsState.kt` 的 SideEffect 在本帧采样结束后提交目标；改向时先取消旧动画，再从当前值开始新动画。模态栏使用已有 AnimatedState 的 AfterFrame 和 Restart 复现这两个阶段。外部 WideNavigationRailState 和可拖动偏移继续使用各自的 Animatable。

`modal-wide-navigation-rail.dynamic.hidden.expand` 在挂载后发送 −1、0 ms 两帧，1 ms 切换状态并发送一帧，随后发送 16、32 ms 两帧。原实现在 16 ms 提前显示整栏，4× 图像有 1,263,882 个不同像素。修正后 16 ms 仍显示正文，32 ms 显示模态栏，两帧均与 Core 逐像素相等。实际 Catalog 的 “Open hidden modal rail” 按钮与原 XAML 控件在相同帧序下得到相同的模态显示时机。当时 64、96 和 160 ms 的遮罩混色仍有差异，后续修复见下节。初次目标与第一帧之间可插入输入事件，比对时对齐实际发送的帧序。

`ModalContent_FollowsTheSampledPositionThroughReversal` 覆盖隐藏和保留式布局、入场时反向、退场中重开、首次创建前的焦点及最终关闭后的焦点恢复。保留式项目的纵向连续排版、项目着色和锚定偏移的手势决定仍分别见前文。

保留式栏在 16 ms 也维持 inline 项目：场景位置由修前 (0, 124) 校正为和 Core 相同的 (16, 140) DIP。该帧整图差异由 532,514 降为 25,251 个物理像素。项目宽度、标签颜色和连续纵向位置仍有差异，其状态跟随应用传入的 railExpanded，独立于模态层的创建。

### 模态遮罩的目标与绘制

固定 AndroidX 与桌面 Core 的 `WideNavigationRail.kt` 在 SideEffect 中把外部展开目标写入合并通道。隐藏式栏的独立锚定状态接收该目标后，下一次重组才以它更新遮罩。通过遮罩关闭、拖动和 fling 直接改变锚定状态。保留式栏读取外部位置是否达到 0.3。Avalonia 仅在外部目标传到隐藏式锚点时用 `ScheduleFrameCommit` 衔接这两个阶段，关闭浮层时释放待提交的目标。

在 1 ms 打开隐藏式栏，64/96/160 ms 实际绘制的 Core alpha 为 0、0.36607495、0.89597094，修前 Avalonia 为 0.13524042、0.5719077、0.9378929。97 ms 改向后，240 ms 隐藏式为 0.035519533，保留式为 0.40150476。从固定桌面 Core 的 `ScrimKt` 读取绘制浮点数，按帧与 Avalonia 对照，展开、关闭、改向、快速重开、点击遮罩和用户拖动覆盖的 234 个已重绘采样均得到相同 alpha。

`Scrim.kt` 绘制单个矩形，`CanvasDrawScope.kt` 将动画透明度乘入颜色后取整。保留式 240 ms 改向帧两端 alpha 已相等，在 RGB(240,240,240) 页面上旧群组透明度绘出灰阶 210，Core 为 209。默认模板复用 `DialogScrim` 绘制单色，自定义画刷继续参与绘制，外层保留点击与无障碍关闭动作。1.25×、1.5× 下两个方向的 192 帧采样有 12 帧原相差一个灰阶，修后全部与 Core 相等。显式空画刷不提供遮罩命中或关闭节点，已指定的透明画刷仍可点击。绘制子项仅出现在原始自动化视图。

### 保留式项目、栏宽与快速反向

固定 AndroidX 与桌面 Core 的 `NavigationItem.kt` 用 `animateFloatAsState` 过渡图标位置和选择指示器，用 `animateColorAsState` 过渡标签颜色。图标直接使用当前选中或禁用状态的颜色。保留式内容的项目取应用传入的 `railExpanded`；上游样例使用 `state.targetValue`。0.3 的位置门限属于模态栏容器。项目在 inline 与弹层之间移动时，三个动画继续使用同一身份，目标在当前帧之后提交，改向时取消旧动画。这既影响布局宽度，也会分别改变标签自身画刷及标签最终合成像素。

固定 `WideNavigationRail.kt` 的最小宽度和完整宽度范围均使用 `animateDpAsState`。短标签和长标签可分别约束栏的物理边缘。两路宽度按同一提交与中断顺序运行。在 4×、97 ms 反向的短标签场景中，240 ms 处修前栏宽为 140 DIP，Core 为 161.75 DIP；长标签的 Core 边缘为 235.75 DIP。项目的部分水平内边距按上游先合并两个 Dp 再舍入到物理像素，例如 1.125× 的 96 DIP 项目宽为 108 像素。纵向轨道继续使用前文记录的连续几何。

`modal-wide-navigation-rail.dynamic.retained` 包含两个方向的正常展开、关闭、反向及 1/33/65 ms 的快速打开、关闭、再打开。默认官方比较密度为 4×。分数密度交互另用相同操作在真实分辨率的桌面 Core 与 Avalonia 上采样。


### 模态内容槽的继承前景

固定 AndroidX 和桌面 Core 的 WideNavigationRailLayout 让内联 Surface 使用 contentColor，弹层 Surface 使用 modalContentColor。保留式栏通过 movableContentOf 移动同一内容。用真实 Text 将两种颜色设为 #126E60、#246893，再同时更换弹层背景和前景，固定 Core 在展开时读 #246893、更新后读 #7E1020，收起后回到 #126E60。显式的 Text(color = …) 始终优先。这是槽环境色，WideNavigationRailItem 的选中图标和标签另有自己的颜色 token 和动画。

Avalonia 的直接控件项与生成的项目容器在移至弹层后仍是栏的逻辑子项。它们继续使用栏的数据及其余继承值，弹层通过一个继承作用域提供 ModalForeground；没有给应用文字写入本地前景值。离开弹层或移除该项后恢复正常继承。ModalRailContentColorTests 覆盖实际 TextBlock、DataTemplate、自定义样式、局部值、运行时换色和重新挂载。

固定 WideNavigationRailColors.equals 比较 modalContainerColor，却未比较 modalContentColor。仅替换 modalContentColor 的 Core 试件继续显示旧前景，同时替换这两个颜色能更新。Avalonia 的 ModalForeground 是独立的可绑定属性，保留单独换色也会生效的既有属性语义。

固定 AndroidX 与桌面 Core 的 `WideNavigationRail.kt` 都在模态 Surface 上设置 `WideNavigationRailPaneTitle`，并从 `CloseRail` 取得遮罩的关闭说明。`Scrim.kt` 对已指定颜色安装可点击语义，透明度只影响绘制。保留式和隐藏式轨道在退出过程中仍有模态内容的帧继续提供关闭节点，完全关闭、画刷为空或模板卸载后移除动作。使用已取得的 Invoke 引用同样检查当前挂载状态。

两项译文来自固定 Core 的 84 组桌面地区表，复用 `OverlayStrings` 的语言地区、语言、英语回退链。自动化读取当前 UI 语言；应用设置的面板模板名称优先于轨道声明名称，遮罩名称独立覆盖。默认译文在清除覆盖后恢复。例如 `zh-Hant-HK` 的面板为“導覽欄”，关闭动作为“閂咗個欄”。

展开期间重新应用模板时，旧遮罩解除控件和指针事件关联，旧的扩展标题 presenter 释放由应用提供的 Control。新模板可继续使用原来的标题按钮和导航项，旧关闭句柄不能操作新窗格。
