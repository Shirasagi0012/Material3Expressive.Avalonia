# WideNavigationRail 实现说明

## Token 配置路径

内部必需 spring 的 stiffness 必须大于零。模板首次挂载、重挂或资源暂时撤回时，未就绪配置不构造或提交运行时 spring；有效配置恢复后重新提交当前视觉目标。正在运行的通道继续使用已验证并捕获的规格，不回退 Expressive、Snap 或另一套默认值。

主题将宽度、间距、排版与运动规格绑定到控件/内部部件的有效属性；布局、按压和动画不再另查 Token。Modal 最大宽度使用同一 ExpandedContainerMaxWidth 默认来源。IconPosition=null 仍表示跟随展开目标，IndicatorPadding=null 仍在两个有效 padding 之间插值。

State 保留共享身份和首次规格捕获。固定 [AndroidX WideNavigationRailState.kt](https://github.com/androidx/androidx/blob/919e948eaa351c590e7e6fc89d4014fad7a6e78c/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/WideNavigationRailState.kt#L83-L145) 与 [Core 同文件](https://github.com/JetBrains/compose-multiplatform-core/blob/81dc27113bb08670ce8db88a70bdb2bff2328c06/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/WideNavigationRailState.kt#L83-L145) 的 rememberSaveable 未以规格为 key，构造器持有只读 animationSpec，expand/collapse/toggle 使用同一捕获值，没有后续更新入口。本地第一个消费者提供规格，是共享 hoisted state 的 Avalonia 挂载适配；后续主题变化不重建 State 或改变已捕获规格。

Attach 会登记消费者，但有效规格尚未到达时不创建动画通道；第一份有效规格到达后按当前 State 初始化。尚未完成该初始化的显式 Expand/Collapse 会以带上下文的 InvalidOperationException 失败，不等待、不排队，也不替换 State；恢复后后续请求正常执行。若首个消费者在首次就绪前卸载，剩余消费者可完成初始化；已有动画作用域的多消费者取消/释放规则不变。

本文面向维护者；使用入口见 [README.md](README.md)。固定基线以
[upstream-baseline.json](../../../../docs/upstream-baseline.json) 为准：
AndroidX `919e948eaa351c590e7e6fc89d4014fad7a6e78c`（Material3 1.5.0），
Compose Multiplatform Core `81dc27113bb08670ce8db88a70bdb2bff2328c06`（v1.13.0）。
默认逻辑对照 AndroidX，桌面输入与平台实现对照 Core，不用浮动 HEAD 替代。

## 上游与本地职责

主要入口是固定提交的 [AndroidX WideNavigationRail.kt](https://github.com/androidx/androidx/blob/919e948eaa351c590e7e6fc89d4014fad7a6e78c/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/WideNavigationRail.kt)
及 [Core WideNavigationRail.kt](https://github.com/JetBrains/compose-multiplatform-core/blob/81dc27113bb08670ce8db88a70bdb2bff2328c06/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/WideNavigationRail.kt)。
下文 Material3 路径均以 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/` 为前缀。

另需固定 `NavigationItem.kt` 的 AnimatedNavigationItem、AnimatedMeasurePolicy、placeAnimatedLabelAndIcon；
两个固定仓库中的这两个文件分别相同，桌面输入与动画提交时序另按 Core 固定源码核对。

| 上游符号 / 文件 | 本地职责 |
| --- | --- |
| WideNavigationRail、WideNavigationRailDefaults、Arrangement | [WideNavigationRail.cs](WideNavigationRail.cs)、[WideNavigationRailLayout.cs](WideNavigationRailLayout.cs)、[NavigationRailArrangement.cs](NavigationRailArrangement.cs) |
| WideNavigationRailState / Value | [WideNavigationRailState.cs](WideNavigationRailState.cs)：目标、原始 spring 当前值与多消费者生命周期 |
| AnimatedNavigationItem / AnimatedMeasurePolicy | [WideNavigationRailItem.cs](WideNavigationRailItem.cs)、[WideNavigationRailItemLayout.cs](WideNavigationRailItemLayout.cs)、[WideNavigationRail.axaml](WideNavigationRail.axaml) |
| ModalWideNavigationRail、水平锚点、SnapFlingBehavior | [ModalWideNavigationRail.cs](ModalWideNavigationRail.cs)、[ModalWideNavigationRail.axaml](ModalWideNavigationRail.axaml)：Popup、items 迁移、scrim、拖动与关闭时机 |
| NavigationRail / WideNavigationRail 的相关 Token | [WideNavigationRailTokenSource.cs](WideNavigationRailTokenSource.cs)、[组件 Token](../../Tokens/MaterialTokens.Comp.WideNavigationRail.cs)、[WideNavigationRailPaddingConverter.cs](WideNavigationRailPaddingConverter.cs) |
| Core LSQ2 速度拟合 | 共享 [Lsq2VelocityTracker](../../../../modules/ComposeAnimation/ComposeAnimation.Runtime/Lsq2VelocityTracker.cs)，组件提交真实时间戳样本 |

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
  Compact 以同组动效更新宽度和项目最小高度。宽度收起 56、展开 164–248 DIP，项目高度下限分别 40、34 DIP。顶部内容留白和 header 间距各为 8 DIP，收起时项间距为 2 DIP。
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
  最小宽、完整宽度、Item 位置、指示器、标签颜色和模态位置/遮罩均在帧后提交目标，改向时取消旧动画。行高及项间距保留各自的布局轨迹。
- Modal 阻挡背景指针输入、限制 Tab 和程序化焦点、关闭时恢复先前焦点。Escape 在 KeyUp 关闭；
  ShouldDismissOnBackPress 控制 TopLevel.BackRequested 和连续预览，不关闭上游 commonMain 的 Escape KeyUp 分支。
  自动化暴露 pane 和挂载期间可操作的 scrim。默认名称分别读取固定 Core 的 `WideNavigationRailPaneTitle` 和 `CloseRail`，显式 `AutomationProperties.Name` 优先。

## 已确认 API 与宿主边界

Wide 与 Modal 使用可共享的展开状态、外部选择和独立内容槽。
State 由多个消费者使用时，原窗口最后一个卸载才结束该窗口的动画。跨 TopLevel 按决定 74 接续目标，复用未捕获主题时的配置入口。

Avalonia Control 只能有一个父节点，收起与展开 Header 分别使用独立实例，模板可以生成两份内容。[Dialog / Popup 宿主决定](../../../../docs/DECISIONS.md#7-dialog-与-popup-的窗口内宿主与模态职责)规定模态窗口职责。
当前 ModalPresenter 接管客户区覆盖、焦点约束/恢复和清理，Rail 继续拥有 State、同一 ItemsPresenter、
Header、scrim、拖动及关闭时机；没有套用基础 Dialog 的 200/100ms 居中缩放。
Escape KeyUp 与 Dialog KeyDown 的边界见
[Dialog 的平台宽度和 Escape 时机](../../../../docs/DECISIONS.md#8-dialog-的平台宽度和-escape-时机)。

共享[反馈/激活](../../../../docs/DECISIONS.md#12-共享交互反馈与键盘激活职责)、
[桌面焦点](../../../../docs/DECISIONS.md#16-core-desktop-原生焦点反馈)、
[聚合排版](../../../../docs/DECISIONS.md#10-聚合-textstyle-与-token-层文字单位换算)及
[颜色转换](../../../../docs/DECISIONS.md#11-composeanimation-颜色转换与原始动画终值)按原文范围复用。

## 已接受的纵向动画改进

内置布局保留连续纵向几何，避免固定 Compose 的多层像素舍入在分数缩放下形成抖动。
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

## 已接受的鼠标速度适配

Modal 鼠标拖动以实际 PointerMoved 历史和固定 Core 的 LSQ2 估算速度。
Core `SyntheticEventSender.updatePointerPosition` 在内容重排后以原坐标/时间戳重发 Move，零位移样本进入速度拟合；
Avalonia 没有同样重发路径，不在组件或夹具中复制样本。GetIntermediatePoints 没有独立时间戳，不为其伪造时间。
重排后是否收到同位置样本会改变拟合速度和释放轨迹，目标选择算法不变。

## 未消除的问题与证据边界

本轮授权重审指示器混色。固定两端的 NavigationItem.kt 在单次填充上使用 ModulateAlpha。
旧模板通过额外的 Border 强制 SaveLayer。移除包装并让 Avalonia 直接按透明度填充，标签仍保留独立图层。
展开和收起各选中及退选共 28 帧，差异像素从 160068 降到 846。选中全等，退选 64、160 ms 最大通道差 1，
保留原容差。无需引入专用绘制器。回退需恢复包装层与布局中取内层 Border 的路径。
纵向轨迹连续化与鼠标速度适配分别限于上述范围。

真实桌面展开/收起观感、文字与图标栅格、屏幕阅读器、触屏拖动及跨物理屏幕切换 DPI 尚未经验证。Android 系统回调未在设备上验证，下文区分宿主输入与参考布局。

## 跟踪诊断入口

本轮授权。此前需修改主窗口的常量才能启用诊断，换绑状态后还会在旧状态通知时找不到所属栏。
现在执行 `dotnet run --project src/Material3Expressive.Catalog -- --trace-rail-layout`，然后在主窗口展开或收起导航栏。
独立窗口启动参数仍优先，省略诊断参数时不建立订阅或写入文件。
[RailLayoutTrace](../../../Material3Expressive.Catalog/RailLayoutTrace.cs) 按栏跟踪当前状态，换绑时以 `state-replaced` 结束旧记录。
共享状态的不同栏各写一份。动画结束后将 JSONL 写入系统临时目录的 Material3Expressive/rail-layout-traces，并打印 `RailTrace saved:`。
文件包含示例标签和几何数据，排查后可删除。回退可恢复编译期开关，保留逐栏跟踪以避免旧状态残留。
[诊断回归](../../../../tests/Catalog.Tests/RailLayoutTraceTests.cs) 验证共享、换绑、关闭、派生控件和结果字段。
保留反射的范围限于可选工具读取私有运动与布局数据，避免向演示程序开放整个控件库的内部成员。
派生项和模态栏按声明字段的组件类型读取，检查文字颜色、预测返回和位置。重命名这些成员时运行上述测试。
如果上游暴露等价的布局与动效快照，可移除对应读取路径。

记录横轴为目标改变后的 Stopwatch 时间、序号为布局观察次数，不是屏幕呈现帧号；坐标是客户区物理像素。
包含实际边界、DesiredSize、UseLayoutRounding、图标/标签边界、项间距/高度与端点补偿前后值。
layoutModel 为 `continuous vertical geometry with Compose integer endpoints`，补偿前字段带 BeforeEndpointCorrectionPx。
采集在 LayoutUpdated 后读取，内存缓冲至动画结束，不主动送帧或重新布局。诊断文件是本地输出，不是仓库依赖或可共享证据链接。

<a id="本轮双端验证记录"></a>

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

<a id="2026-11-09补齐容器-shape-参数"></a>

## 容器形状

Wide 的 Shape 和 Modal 的 CollapsedShape / ExpandedShape 均对应固定上游的 Shape 参数。默认 null 使用原有圆角。两层 Modal Surface 绑定同一个 ExpandedShape，分别使用各自的形状，不进行形状插值。
`WideRailShapeTests` 和双端 `wide-navigation-rail-shapes` / `modal-wide-navigation-rail-shapes` 覆盖静态端点、反向与运行时替换。

<a id="任意纵向排列2026-11-09"></a>

## 任意纵向排列

`NavigationRailArrangement.Arrange` 接收密度、总高度、各项大小与输出位置，对应 Arrangement.Vertical。
固定 WideNavigationRailLayout 在测量每项之后，给非末项加已取整的动画间距，再调用排列。
自定义分支按此传入整数物理像素，不尝试猜测应用算法的连续插值；内置排列继续使用已确认的连续公式与端点残差。
自定义 Center 算法也不等于标准 Center 的身份，因此仍以 Header 下方空间为总高。
Modal 通过现有 Arrangement 绑定传入浮层，保留同一个应用对象。动态替换只触发布局，保留状态和项目身份。

`CustomRailArrangementTests` 验证回调坐标、反序、动态换回默认、展开及模态转移。
`rail-arrangement` / `modal-rail-arrangement` 双端使用真实 WideNavigationRail / ModalWideNavigationRail，
覆盖自定义内缩/反序、空/单项、约束、LTR/RTL、展开反向和中途替换。

<a id="2026-11-09普通宽栏-insets-消费"></a>

## 普通宽栏与模态呈现根的 Insets 消费

普通宽栏在 owner 上发布消费，内部 Border 应用剩余量，项目逻辑内容与 Header 同时继承。
Modal 在内联/独立弹层间搬移内容，需要各呈现宿主独立的消费作用域，因此明确覆盖内部
ConsumesInlineInsets=false；不把声明 owner 上的消费错误地当作弹层消费。

<a id="2026-11-09modal-实际呈现根的-insets-消费"></a>

固定 AndroidX/Core `WideNavigationRailLayout` 的调用方 modifier 先进入 Surface，内部才应用
`windowInsetsPadding(windowInsets)`。Core `WideNavigationRail.skiko.kt` 用 `Dialog` 创建独立 SceneLayer；
`WindowInsetsPadding.kt` 的 InsetsConsumingModifierNode 通过 LayoutNode 祖先遍历消费节点，不是 CompositionLocal。
因此 inline 继承声明祖先；Dialog 不继承声明祖先消费，但自身 modifier 的 add/union 仍须在新根执行。

模板在 inline/modal 各用一个 MaterialWindowInsetsPadding。Overlay 保留主题、数据与其他继承，单独以零消费
标识 Dialog 根；modal padding 重放 owner 的原始 ConsumePadding/ConsumeInsets，不复制 owner 的累计总量。
Header 和移动项按实际呈现布局继承。ContainerPrepared 为每个容器启用[消费作用域](../../../../docs/DECISIONS.md#73-已消费边距沿实际布局传播本轮授权)。
移动时由视觉树挂载事件更新消费。模态前景色仍需单独维护，保留非 recycling HeaderTemplate 的状态和动画身份。
显式 Width/MinWidth 的可用内容宽度按实际剩余 Insets 扣除。没有新增通用 scope 框架或改变弹层职责。

本轮授权接入[默认选边](../../../../docs/DECISIONS.md#72-窗口边距的默认来源与选边本轮授权)。固定两端 `WideNavigationRailDefaults.windowInsets` 取系统栏 Vertical 和 Start。Core 的 Dialog 关闭系统栏避让，保持键盘避让，内部仍有 `imePadding()`。
在 JVM 注入非零遮挡时，空平台的 `PlatformWindowInsets.excluding` 默认返回自身，80 DIP 键盘会占用 160 DIP。测试平台按固定 Core `WindowInsetsManager.ios.kt` 对已由 Dialog 处理的键盘返回零。
360 DIP 窗口浮层实测剩余 280 DIP，子项仅收到系统栏消费。原始键盘输入、视口和消费分别验证。该测试不代表移动端实机。

新增 ModalRailInsetsTests 覆盖 retained/hidden、LTR/RTL、声明祖先与自身消费、运行时参数、独立 Header、
项目增删、detach/reattach 与 reopen。双端 `modal-rail-insets` 包含静态根验证、宽度与逻辑 padding、运行时
消费变化和反复打开时间线；动画差异单独读取，不因 Insets 接入修改既有运动参考或比较容差。
内容移出时解除消费订阅，测量前按当前密度刷新 caller 消费。

### 外部展开状态

`IWideNavigationRailState` 对应固定两端的 WideNavigationRailState。通过 INotifyPropertyChanged 订阅 targetValue，换源和卸载时解除订阅。仅默认状态接收内部主题配置和动画作用域。模态面板的
锚点、遮罩和位置动画仍属于面板自身，不能用外部状态的 IsAnimating 代替。

`ModalWideNavigationRailTests`、`wide-navigation-rail.external-state.reverse` 和 `modal-wide-navigation-rail.external-state.escape` 覆盖换源、重挂、外部保留目标和中途改向。

### 目的地交互源

固定 WideNavigationRail.kt 将可选 interactionSource 或 remember 的本地源交给 AnimatedNavigationItem。两种图标位置沿用既有的波纹原点映射，新增属性连接共享 MaterialInteractionController；换源取消旧原生配对并清理旧指示层，重挂仅接收新事件。模态呈现器临时搬移内容沿用既有生命周期。NavigationInteractionSourceTests 对宽轨验证外部反馈、禁用、换源、原生事件及卸载。

`wide-navigation-source` 覆盖两种图标位置、重叠波纹、禁用、换源及键鼠反馈。Core 在展开位置重叠按压时的部分中间帧存在重复采集波动。

### 模态内容的入场与改向

固定 AndroidX 和桌面 Core 的 `WideNavigationRail.kt` 用 `animateFloatAsState` 将外部状态目标转换为位置。位置离开零才组成模态内容，达到 0.3 才把保留式栏切换到展开布局。遮罩透明度也是独立的 `animateFloatAsState`。两者按固定 `AnimateAsState.kt` 的 SideEffect 在本帧采样结束后提交目标；改向时先取消旧动画，再从当前值开始新动画。模态栏使用已有 AnimatedState 的 AfterFrame 和 Restart 复现这两个阶段。外部 WideNavigationRailState 和可拖动偏移继续使用各自的 Animatable。

`ModalContent_FollowsTheSampledPositionThroughReversal` 覆盖隐藏和保留式布局、入场时反向、退场中重开、首次创建前的焦点及最终关闭后的焦点恢复。保留式项目的纵向连续排版、项目着色和锚定偏移的手势决定仍分别见前文。

### 模态遮罩的目标与绘制

固定 AndroidX 与桌面 Core 的 `WideNavigationRail.kt` 在 SideEffect 中把外部展开目标写入合并通道。隐藏式栏的独立锚定状态接收该目标后，下一次重组才以它更新遮罩。通过遮罩关闭、拖动和 fling 直接改变锚定状态。保留式栏读取外部位置是否达到 0.3。本轮授权将帧末写入从仅遮罩改为同一次提交同时驱动位移和遮罩。先前外部收起时位移立即启动，固定两端的 `SideEffect` 与合并通道则在采样后向已存在的隐藏式锚点传入最后一个目标。4× 下 64 ms 时第一项原为 −85.25 DIP，修复后与 Core 同为 −58 DIP。直接拖动和遮罩点击仍立即写入。换源、退出隐藏模式或关闭时撤销旧提交和拖动。回退这项时序调整可以只恢复外部位移的即时启动，保留取消处理。

本轮授权也修正锚点到外部状态的反向传递。固定 `AnchoredDraggable.kt` 在锚点改变时重启当前目标。旧实现等待 Task 后无条件收起，换宽导致旧动画中断也会收起，正常完成又可能越过当帧提交。现在只有距离动画的最后一次有效采样可以启动外部收起，继续等待其任务以保留取消和异常。重新拖动撤销关闭，换宽继续向新的关闭位置移动。甩动仍按实际消耗量截断并检查最终目标。回退到任务完成后启动时必须先区分中断，且会再引入一帧延迟。

`modal-wide-navigation-rail.dynamic.hidden.drag-close` 和 `scrim` 增加了交接点前后采样。独立重复稳定，33 张图全等。仍有 7 帧已经移动到窗口外的控件保留纵向分数坐标，原比较器如实报告差异。

`Scrim.kt` 将透明度乘入单个矩形的颜色。默认模板用 DialogScrim 绘制单色，自定义画刷继续参与绘制。操作与无障碍关闭属于外层。空画刷省略遮罩命中及关闭节点，透明画刷仍可点击。

### 保留式项目、栏宽与快速反向

固定 AndroidX 与桌面 Core 的 `NavigationItem.kt` 用 `animateFloatAsState` 过渡图标位置和选择指示器，用 `animateColorAsState` 过渡标签颜色。图标直接使用当前选中或禁用状态的颜色。保留式内容的项目取应用传入的 `railExpanded`；上游样例使用 `state.targetValue`。0.3 的位置门限属于模态栏容器。项目在 inline 与弹层之间移动时，三个动画继续使用同一身份，目标在当前帧之后提交，改向时取消旧动画。这既影响布局宽度，也会分别改变标签自身画刷及标签最终合成像素。

固定两端的最小宽度及完整宽度范围各有 `animateDpAsState` 轨迹。部分水平内边距先合并两个 Dp 再按密度舍入。
`modal-wide-navigation-rail.dynamic.retained` 包含两个方向的正常展开、关闭、反向及 1/33/65 ms 的快速打开、关闭、再打开。默认官方比较密度为 4×。分数密度交互另用相同操作在真实分辨率的桌面 Core 与 Avalonia 上采样。

### 模态内容槽的继承前景

固定 AndroidX 和桌面 Core 的 WideNavigationRailLayout 让内联 Surface 使用 contentColor，弹层 Surface 使用 modalContentColor。保留式栏通过 movableContentOf 移动同一内容。展开后槽内文字继承弹层前景，收起后恢复内联前景，显式文字颜色始终优先。这是槽环境色，WideNavigationRailItem 的选中图标和标签另有自己的颜色 token 和动画。

Avalonia 的直接控件项与生成的项目容器在移至弹层后仍是栏的逻辑子项。它们继续使用栏的数据及其余继承值，弹层通过一个继承作用域提供 ModalForeground；没有给应用文字写入本地前景值。离开弹层或移除该项后恢复正常继承。ModalRailContentColorTests 覆盖实际 TextBlock、DataTemplate、自定义样式、局部值、运行时换色和重新挂载。

固定 WideNavigationRailColors.equals 比较 modalContainerColor，却未比较 modalContentColor。仅替换 modalContentColor 的 Core 试件继续显示旧前景，同时替换这两个颜色能更新。Avalonia 的 ModalForeground 是独立的可绑定属性，保留单独换色也会生效的既有属性语义。

固定 AndroidX 与桌面 Core 的 `WideNavigationRail.kt` 都在模态 Surface 上设置 `WideNavigationRailPaneTitle`，并从 `CloseRail` 取得遮罩的关闭说明。`Scrim.kt` 对已指定颜色安装可点击语义，透明度只影响绘制。保留式和隐藏式轨道在退出过程中仍有模态内容的帧继续提供关闭节点，完全关闭、画刷为空或模板卸载后移除动作。使用已取得的 Invoke 引用同样检查当前挂载状态。

两项译文来自固定 Core 的 84 组桌面地区表，复用 `OverlayStrings` 的语言地区、语言、英语回退链。自动化读取当前 UI 语言；应用设置的面板模板名称优先于轨道声明名称，遮罩名称独立覆盖。默认译文在清除覆盖后恢复。例如 `zh-Hant-HK` 的面板为“導覽欄”，关闭动作为“閂咗個欄”。

展开期间重新应用模板时，旧遮罩解除控件和指针事件关联，旧的扩展标题 presenter 释放由应用提供的 Control。新模板可继续使用原来的标题按钮和导航项，旧关闭句柄不能操作新窗格。

### 非活动内容与模板释放（本轮授权）

固定两端的 WideNavigationRail.kt 只在位置非零时组合模态内容，HideOnCollapse 开启时也不组合内联栏。旧实现用不可见的网格保留两个位置，以便移动项目和更换模板，但隐藏子树中的 Dialog 仍会进入窗口。现将非活动的根移出视觉树，保留声明、选择和同一个项目呈现器。两种栏的选择查询都从实际 ItemsPanelRoot 出发，标题不再混入导航项。

替换模板时，已经移出树的 ItemsPresenter 不在 Avalonia 的 GetTemplateDescendants 中。主动替换旧面板模板让 ItemsPresenter.ResetState 释放生成器，清除具体标题控件，再释放事件。回归包括移除模板、重复打开、关闭时切换模式、复用标题与导航项，以及[嵌套弹层关窗](../../../../docs/DECISIONS.md#71-嵌套弹层的挂载与释放本轮授权)。若恢复以前的隐藏挂载，调用方须自行关闭标题和项目中的弹层。

### 连续返回与取消（本轮授权）

固定 AndroidX 的 WideNavigationRail.android.kt 在 API 34 的开始、进度回调中按物理起始边和布局方向更新 RailPredictiveBackState，经 PredictiveBack.transform 后直接写入进度。桌面 Core 的 WideNavigationRail.skiko.kt 只接通完成时的窗口事件。现沿用[决定 69](../../../../docs/DECISIONS.md#69-窗口返回与可选连续预览本轮授权)接收宿主进度，入口统一变换一次。未提供连续输入时保留原有路径。

两端 WideNavigationRail.kt 的 ModalWideNavigationRailContent 使用外层逻辑起点和内层逻辑终点，纵向枢轴均为中点。外层水平方向最多伸缩 24 DIP，竖向最多缩短 48 DIP，各自受当前宽高限制。内层用自身的纵向比例除以横向比例，保持纵横比。取消使用默认弹簧，提交后保留当前形变直至关闭。拒绝关闭时按取消处理，重开、换源、拖动接管与卸载释放临时变换，不覆盖应用原值。

[WideRailBackLayout](../../../../tests/VisualParity/reference/src/main/kotlin/cases/WideRailBackLayout.kt) 只在已展开的独立模态分支补进度输入，调用锁定产物的实际布局和对话框。签名升级不匹配时采集直接失败。普通输入和关闭继续测试公共组件。两种方向共 26 张图均在原容差内，初始与回弹终点全等。Core 用 Float 逐层变换，Avalonia 用 Double 合成，变换过程场景框的最大差小于 0.000034 DIP，保留原比较结果。
