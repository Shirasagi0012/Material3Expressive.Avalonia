# Tooltip 内部机制与维护说明

## 1. 上游基线与职责映射

固定版本以 [upstream-baseline.json](../../../../docs/upstream-baseline.json) 为准：AndroidX
`f3ed195f0c9ef9eafe437351d974c9ec49ecc2ea`（Material3 `1.5.0-alpha27`）为默认逻辑依据，
Compose Multiplatform Core `a9e47e8aa04c95cfe572ab4297c770f3cbfb234e`（`v1.13.0-alpha01`）为桌面分支依据。
下述 Material3 文件路径均相对于 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/`。

| 上游文件 / 关键符号 | 本地职责 |
| --- | --- |
| `Tooltip.kt`：`PlainTooltip`、`RichTooltip`、`TooltipBox`、`TooltipState`、`TooltipDefaults` | [PlainTooltip.cs](PlainTooltip.cs)、[TooltipBox.cs](TooltipBox.cs)、[TooltipState.cs](TooltipState.cs)、[TooltipDefaults.cs](TooltipDefaults.cs) |
| `internal/BasicTooltip.kt`：显示互斥、鼠标/焦点/长按与 dismiss 分支 | TooltipState 的 MutatorMutex 等待与 TooltipBox 的输入生命周期 |
| `tokens/PlainTooltipTokens.kt` | [PlainTooltipTokenSource.cs](PlainTooltipTokenSource.cs)、[Tooltip.axaml](Tooltip.axaml)：反色 Surface、BodySmall、默认尺寸 |
| `Tooltip.kt` 的位置提供器及 Core Popup 桌面定位 | [TooltipPosition.cs](TooltipPosition.cs) 的物理像素算法、TooltipBox.PlacePopup 的锚点窗口坐标 |
| Avalonia 原生 ToolTip 服务（本地适配） | Tooltip.axaml 的原生 ToolTip ControlTheme 和锚点附加属性；不增加输入控制器 |

AndroidX 是 Material 逻辑依据，Popup 的平台行为取固定 Core，尤其不套用 AndroidX 强制 focusable 分支。
原生 ToolTip 只共享静态 PlainTooltip Token，不是整个 Compose Tooltip 的等价入口。

RichTooltip 的三槽表面由 RichTooltip.cs / RichTooltipLayout.cs 承担，RichTooltipTokenSource 保留 RichTooltipTokens.kt 的系统引用。两端固定 RichTooltip 与 textVerticalPadding 实现相同。

TooltipLabel 对应固定 AndroidX/Core 的 Label.kt，两端文件相同；名称避免与原生文字 Label 冲突。内容槽沿用 Content/ContentTemplate 与 Label/LabelTemplate，事件复用 MaterialInteractionSource。

## 2. 关键机制与架构契约

TooltipBox 的缩放/透明度规格由 Box Token 引用系统 motion，经主题绑定内部配置属性；Transition 捕获当前属性，不再自行解析 Token 或补 Expressive 默认。PlainTooltip 仍只负责静态表面。
原生/Plain Tooltip 的 Padding、最小/最大尺寸及 Box Spacing 基线统一在 TokenSource；Plain 的软最小值绑定内部布局，不转成会抬高显式 Width/Height 的硬约束。位置工厂、互斥状态与超时职责保留。

原生主题提供 8×4 DIP padding、40×24 最小尺寸和 200 最大宽度。
定位默认值必须设置在锚点上，因为 ToolTip 服务从锚点读取 Top / -4 / overlay；
仅修改 ToolTip 自身 ControlTheme 不会改变定位。
原生显隐无动画，ShowDelay、BetweenShowDelay、禁用与关闭规则归 Avalonia 服务。

PlainTooltipLayout 的 `sizeIn(40×24, maxWidth)` 位于调用方尺寸内，显式 Width 可以超出默认范围。
其 Surface 默认 tonal/shadow elevation 均为 0，内容通过独立 presenter 消费 BodySmall 和前景。
Box 自身只测量锚点，提示属于独立 overlay Popup；`PART_Root` 在换模板时必须正确移除/重接 Popup。
Popup 同时在逻辑树与可视树接入，维持模板、资源和卸载行为。

TooltipState 的直接构造默认 persistent；TooltipBox 隐式实例默认 nonpersistent。
每个 Box 连接独立状态。默认 GlobalMutatorMutex 使同优先级/高优先级请求打断旧请求，
低优先级被取消；不能把它改成 Snackbar 式 FIFO。
`ShowAsync` 等待整个请求结束，非持续 Default / PreventUserInput 设 1500ms 超时，UserInput 不设超时。
非持续 Dismiss 只改变目标，不结束等待；PreventUserInput 的 finally 不自动关闭，由焦点或长按流程负责。
挂载时 Box 把已有状态子作用域接给 State，显示超时与长按均使用根 TimeProvider 的普通时间；不要求动画帧，也不随 DurationScale 缩放。
请求开始时选择时间源，挂载前单独调用 ShowAsync 仍使用系统时间，挂载不会重置已经开始的等待。
卸载或换 State 先停止旧请求，再解除时间源连接。Core 通过 CancellationException 表达超时，本地按[决定 32](../../../../docs/DECISIONS.md#32-共享时钟直接推进与显式停止结果)返回 false 并释放互斥。测试直接读取该返回值，未完成请求保持等待，真实异常不作为停止结果。

鼠标进入使用 UserInput，离开仅关闭非持续提示；焦点与长按使用 PreventUserInput。
Avalonia 12.1.5 的 MouseDown 重新按可用元素命中，PointerOverPreProcessor 则使用原始命中的首个可用祖先。禁用锚点在捕获时若两者不同，会在同一坐标上产生一对 Exit/Enter，导致外部点击关闭后又显示。透明命中区位于 ContentPresenter，使两个路径落在同一元素。
悬停请求单独由鼠标输入子作用域持有，对应 Core 第二个 pointerInput 的 coroutineScope。
关闭 EnableUserInput、换 State 或卸载时取消此作用域；persistent 悬停同样取消，应用或焦点接管后的请求不属于它。
长按另有对应第一个 pointerInput 的手势子作用域。移除输入处理器时既取消阈值等待，也取消已开始的 PreventUserInput show，释放互斥。
固定 Core 的取消态 StateFlow collector 不再执行 dismiss，TooltipState 的 PreventUserInput finally 也不关闭；
所以禁用已触发长按会保留可见目标，而后续 Default 请求应可进入。不能用仅解除按下状态、继续等待 1500ms/无限等待来替代取消。
长按阈值为 `LongPressDuration`，默认来自固定 Core `PlatformContext.DefaultViewConfiguration.longPressTimeoutMillis` 的 500ms。
Avalonia 默认 HoldWaitDuration 为 300ms，不是同一桌面基线，不能直接替代。组件级覆盖对应上游 LocalViewConfiguration 的这一个输入，
不创建公共共享配置框架；按下时捕获时长，运行中修改只影响下一手势。经作用域 DelayAsync 使用根 TimeProvider，不依赖动画帧或 DurationScale；触发后消费释放。
PointerCaptureLost 是 Direct 事件，必须以 Direct 订阅；Avalonia 在真实捕获转移时向旧捕获路径逐项投递，不能等待 Bubble。Escape KeyDown 关闭并消费，
主动进入动作的键盘处理见[本轮取舍](#3-已确认决定与已知差异)。
外部按下默认 Dismiss；存在 DismissRequested 订阅者时转交应用决定，外部点击仍传递。
Automation Invoke 表达锚点的长按显示，提示提供 ToolTip / Assertive live setting。
本轮授权修正无操作名称和固定英文。AndroidX 的 `BasicTooltip.android.kt` 读取资源，Core 的
`BasicTooltip.skiko.kt` 因 #3360 固定为小写英文。采用同一 Core 提交中已有的
`TooltipLongPressLabel` 和 `TooltipPaneDescription`，经 `SyncDesktopStrings.ps1` 同步。
显式 Name 和 LabeledBy 保持优先。固定 `anchorSemantics` 在关闭自动输入时没有长按动作，
UIA 同样不发布该提供者。见 `TooltipActionAndPaneUseTheUiLanguageAndHonorExplicitNames`。

`IsVisible = CurrentState || TargetState`，退出期间保留 Popup，Transition 真正完成后移除。
更换状态或卸载取消旧等待、输入、帧与动画作用域，不影响其他 Box。
本轮授权让当前挂载的 Box 持有状态作用域。之前祖先作用域结束会取消退出过渡，提示框在关闭后仍可见。
`DismissRetainsPopupUntilExit_AndDetachCancelsFrameWaiters` 先在退出前重建作用域，再检查重新显示和卸载。
缩放目标在 0.8/1 之间，使用 SpatialFast；透明度目标在 0/1 之间，使用 EffectsFast。
规格通过主题绑定保持动态系统 Motion 引用，Float 可见阈值为 .01。
缩放和透明度作用于同一容器，父级开启整层透明度合成；局部解除 Popup 宿主裁剪以保留
Core clippingEnabled=false 的阴影，不应为了匹配截图裁掉显式 shadow elevation。

位置提供器使用物理窗口像素：居中整数除法截断，先翻边再夹到客户区，超大提示原点夹到 0。
Start/End 按 FlowDirection 解析。Core BasicTooltipBox 的外层 Box 同时承载 Popup 和 WrappedAnchor，传入的 modifier 仅作用于后者。
TooltipPopup 因此从父坐标转换 owner.Bounds 的物理起点，保留祖先变换、排除 owner 自身 RenderTransform，
再加未变换的局部尺寸；不使用变换四角后的包围盒。读取原点时撤销祖先的 Avalonia 自动 RTL 镜像。
祖先 Bounds、RenderTransform、Origin 和可变 Transform.Changed 触发重定位；detach 解除所有监听。

动态几何读取未变换 Popup 与局部尺寸，真实动画用同时间线截图比较；Float/Double 矩阵末位
不伪装成布局差异。锚点移动场景需保留首次与同帧再次绘制采样，并等待 onPlaced 触发的重测完成。

### 富内容布局与尺寸 Token

RichTooltip 按标题、正文、动作顺序分配剩余高度，三槽分别提供文字角色与颜色。内容或模板决定槽可见性，动态添加槽会重新测量。
外层复用 PlainTooltipLayout 的软尺寸约束，控件与内部布局分别绕过自动镜像并解析逻辑 start。

`Comp.RichTooltip` 的 SubheadFirstBaselineOffset、TextFirstBaselineOffset、TextBottomPadding、TextVerticalPadding、ActionMinHeight、ActionBottomPadding
经主题绑定到 RichTooltipLayout 的可测量属性。默认值分别为 28、24、16、4、36、8 DIP，局部及祖先资源覆盖会触发重新测量。
标题和正文保留 alignmentLineOffsetMeasure 顺序，缺失基线按零计算，before/after 依次受剩余空间限制；未指定 after 的零距离仍参与计算。
动作的最小高度在底部留白之前应用，受限时保持 requiredHeightIn 的居中溢出。

普通 TextBlock、显式原生 BaselineOffset 和 ContentPresenter 可提供基线；与 Snackbar 共用 `MaterialTextBaseline` 读取器。自定义槽根的显式 First 优先，清除后恢复自动读取。
共享属性变更会使祖先重新测量，涵盖尺寸不变的基线变化。组合内容按实际排列合并基线，
详见 [共享决定](../../../../docs/DECISIONS.md#24-自定义内容的显式文字基线)。

TooltipLabel 的 HandleInteractions 保留有序 start 列表、按对象身份移除与 wasVisible 聚合边沿；Press、Drag、Hover 任一活跃即显示，Focus 不计入。外部 dismiss 只隐藏，不重置 collector，尚有活动交互时新 start 不会重开。
上游每个 Label 使用私有 MutatorMutex，只有 collector 发起 UserInput show，无超时或公开 Show API；本地以局部显隐状态表达同一所有权，不引入等待任务或全局互斥。
IsPersistent 对应始终可见、dismiss 无效且不订阅源的分支。换源、切换持续模式与卸载清理 collector，重新连接不重放；换模板只重接宿主，不重置 collector。
Label 调用 BasicTooltipBox，没有 TooltipBox 的淡入或退出动画。复用 overlay Popup、TooltipPresenter 自动化
与 TooltipDefaults 物理像素定位，不夺焦点或追加 Escape、长按、焦点输入。外部按下仍向下传递。

本轮授权修订 Label 提交时机。原实现把没有显隐动画理解为同步挂载，
同帧 hover 后的按下会先关闭刚打开的标签。固定 Label.kt 收集时更新目标，
internal/BasicTooltip.kt 的 BasicTooltipBox 在组合读取 state.isVisible，才创建或移除 TooltipPopup。
当前保持目标、外部关闭前的活跃标志和已显示状态各自独立。换源或持续模式变化时按下一帧的最终配置重建收集。
首次挂载立即应用持续模式，卸载同步关闭。作用域更替时迁移未提交请求。
本轮授权补充 [RangeSlider 禁用与换源](../Slider/INTERNALS.md#生命周期与帧提交本轮授权) 的清理时序。
只在清理事件改变聚合可见性时，保留本次组合已经读取的可见性。更换源、外部关闭和卸载不会等待旧源的延后提交。
`tooltip-label.dynamic.composition.{ltr,rtl}` 采集帧间请求与帧后画面。此前 8 张请求图超差，
改后 22 张全等。回退本批会恢复同步挂载，复用上述用例定位。

## 3. 已确认决定与已知差异

- 原生 ToolTip 使用原生输入、定位、尺寸和无动画显示，目标是 Material 静态外观。
- 本轮授权修订 HasAction 的键盘行为。固定 AndroidX 的 `internal/BasicTooltip.kt` 在 Tab 后设置
  `forceKeyboardFocusable` 并交给 Popup。固定 Core 因 CMP-963 强制 `focusable = false`，
  之前沿用该桌面限制，两个展示入口的真实按钮均无法靠锚点上的 Tab 进入。保留打开时不抢焦点。
  [TooltipBox.Keyboard.cs](TooltipBox.Keyboard.cs) 只在主动按 Tab 后使用弹层内的实际次序。
  早于组合帧的按键等到挂载时复核锚点。退出时若焦点已移到别处，不取回焦点。向前离开末项
  时先回到锚点，由窗口继续处理同一次 Tab。回退只需撤销键盘接入，或对单个提示关闭 HasAction。
  `ActionTabIsExplicitAndDismissalRestoresTheAnchor`、`ActionTabOrderSkipsDisabledAndCanExitInBothDirections`、
  `TooltipActionCannotRetakeFocusAfterLosingItsOwner` 与两个 Catalog 的动作回归覆盖此适配。
  双端 `tooltip-box.dynamic.focus` 只验证固定参考中的非交互标记。
- 本轮授权修订原先接受的目标时机差异。外部 TargetState 立即可读。固定 Core 在 501ms 到期时有显示请求而尚无节点，512ms 帧才有弹层。弹层按已提交的 CurrentState 和 TargetState 挂载，Transition 通过 [RunFrameCommittedAsync](../../../../docs/DECISIONS.md#61-共享过渡状态的提交本轮授权) 在采样后读取新目标。帧间的多个写入合并，退场仍等待 CurrentState。PlainTooltip 字符串走 MaterialLabelPresenter，控件及模板沿用原槽位。

`CaretSize` 提供默认三角形及尺寸变体，`TooltipCaret` 按 `layoutCaret` / `caretX` 计算六方向、RTL 和窗口边界。
Surface 内部几何入口将同一并集用于背景和内容裁剪，阴影模块快照保留直线、二次曲线和 conic。
固定 AndroidX/Core 的 Tooltip.kt 相同。`remember { TooltipScopeImpl(..., positionProvider) }` 无 key，故本地也在挂载时记住
箭头定位器类型；后续定位器更新只移动弹层。自定义 provider 沿默认上/下规则。RTL 的物理箭头坐标抵消内容树的镜像。
模板、位置上下文、尺寸和圆角变化会刷新轮廓。`CaretShape` 接收表面 DIP 尺寸与 FlowDirection，返回 PathGeometry 快照。公开 invariant 路径表示由 Skia 解析，保留 Transform；闭包参数改变时需替换委托。自定义形状优先于 CaretSize，清除后恢复默认三角形，空路径不增加轮廓。阴影三次曲线使用固定 Skiko 非 Ganesh 分支及 spot clip 采样。
任意形状的描边、波纹和焦点环归 [Surface](../Surface/INTERNALS.md) 管理；这里验证容器与 caret 的并集。

PlainTooltip / RichTooltip 的独立容器 `Shape` 对应固定两仓的 `TooltipScope.PlainTooltip` / `RichTooltip`。无 caret 时直接将 MaterialShape 交给 MaterialSurface；有 caret 时，
TooltipCaret 对容器路径快照、抵消 Avalonia RTL 镜像，再与箭头合并，向已有 SetContainerGeometry 提交背景/裁剪与真实路径阴影。
默认圆角分支继续保留 Skia conic 圆角，不转换为近似多边形。Shape 为 null 回到当前主题圆角。
容器形状的可观察变更在挂载期间监听；替换、卸载解除旧监听，重新挂载读取当前值。没有后台轮询或新增公共共享抽象。
路径变更不触发布局尺寸变更；尺寸、方向、定位与形状配置变化重新求解轮廓。
固定 `TooltipCaretShape` 通过 `Path().addPath` 复制输入几何，复制后使用默认 NonZero 填充。有 caret 时两个快照统一为 NonZero；无 caret 时 Surface 保留原 FillRule。调用方原路径和 Transform 不受影响。
反向轮廓的孔洞继续保留，同向 EvenOdd 轮廓在有 caret 时填满，行为与固定两端一致。
BadgedBox 已通过共享读取器仅透传锚点基线，
与其他已排列子项共同参与自动合并。双端 `badge-baseline.tooltip.*.composite` 的缺失值差异和回退见[共享决定](../../../../docs/DECISIONS.md#24-自定义内容的显式文字基线)。
TooltipBox 的显示、悬停和中断重开已比较固定 Core 的中间帧。其他字体栅格、物理触摸/笔及屏幕阅读器未经验证，Windows Catalog 已检查 RichTooltip 点击打开和动作关闭路径。

RangeSlider 的 StartThumbInteractionSource / EndThumbInteractionSource 可分别连接自定义 Thumb 内的 TooltipLabel。
单值原生 Slider 现可通过 `SliderAppearance.InteractionSource` 接线，见 Slider 的 README / INTERNALS；
跨屏 DPI、字体栅格和真实触摸设备未经验收。

## 4. 验证入口

- `TooltipContainerShapeTests`、`tooltip-container-shape` 检查容器的曲线、绕向、RTL、箭头并集、运行中换形状和清除。`TooltipCaretTests`、`tooltip-caret` 检查路径、裁剪、动态尺寸、六方向及边界翻转；show/interrupt 按已确认的目标提交时序解读。
- `NativeToolTipTests` 检查原生服务和静态主题。
- `PlainTooltipTests`、`RichTooltipTests` 检查尺寸、槽位、文字角色、基线及 Token 覆盖。RichTooltip 的 density 回归覆盖动态资源、RTL、动作最小高度及槽位切换。
- `TextBaselineIntegrationTests` 与 `rich-tooltip` 检查原生/显式基线优先级、嵌套 Margin/Padding、槽尺寸不变时的失效与清除恢复。
- `TooltipPositionTests`、`TooltipStateTests`、`TooltipBoxTests` 检查定位、互斥、输入、动画与卸载。
- 手动普通时钟覆盖 500/750ms 长按、时长中途修改、真实捕获转移、短按/禁用/换状态/卸载、1500ms 显示超时与不同优先级，以及释放先于/晚于超时的关闭顺序；检查取消后的计时器和帧等待清理。
- 双端族为 `plain-tooltip`、`rich-tooltip`、`native-tooltip`、`tooltip-box`。Rich 的 show / interrupt / resize 位于 TooltipBox 族，运动截图按已确认的时序差异单独读取。

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter 'FullyQualifiedName~Tooltip|FullyQualifiedName~ToolTip'
./tests/VisualParity/parity.ps1 self-test --family rich-tooltip --require-match
./tests/VisualParity/parity.ps1 self-test --family tooltip-box
```

`tooltip-box` 比较悬停、长按、焦点、应用接管及禁用。判定请求取消需检查任务及互斥是否释放，显示目标可保持。超时按 [共享测试决定](../../../../tests/VisualParity/DECISIONS.md#compose-普通延迟与-timeout-共用宿主时间) 接入虚拟时间，允许对比没有新动画帧时的期限。

TooltipLabelTests 与 TooltipAnchorTests 覆盖身份、重叠、换源、卸载、持续模式、外部关闭及自身/祖先变换。
`tooltip-label` 包含自身及祖先的缩放、平移、旋转、原位变换、布局移动和重开。旋转时锚内容的 Float/Double AABB 坐标有约 10⁻⁶ DIP 差异，Popup 几何和截图可相等。

`tooltip-shape` 比较凹形、三次曲线、圆弧、孔洞、空路径与动态尺寸。`TooltipCaretTests` 检查委托优先级、清除和调用方路径不变。

## 旧版位置策略

固定两仓 Tooltip.kt 中旧版 plain、rich 和仅接收 spacing 的三个位置提供器保有各自的边缘回退。`ITooltipPositionProvider` 复用 Kotlin 整数除法及物理左右语义，允许超出窗口。固定上游的匿名类型使用默认上下箭头；指定方向的定位器使用自己的夹取规则。`legacy-tooltip-placement` 比较边缘、分数间距、RTL、移动与尺寸更新。

### 离屏边缘（本轮授权）

TooltipBox 的独立呈现层采用[共享裁剪](../../../../docs/DECISIONS.md#67-缩放与半透明层的像素边界本轮授权)。
轴心仍由组件决定。富提示框中断的 13 张 4× 截图完全相同。

### 系统栏、定位器与箭头（本轮授权）

原先 Box 与 Label 分别按整个客户区测量和定位，普通桌面窗口的系统栏为零时看不出差别。
固定 Core 的 BasicTooltip.kt 使用未裁剪的 Popup。Popup.skiko.kt 先限制测量，传入减去系统栏的窗口大小和锚点，再把位置加回左上边距。
两仓 Tooltip.kt 有两条与此独立的规则。TooltipPositionProviderImpl 使用创建时捕获的 LocalWindowInfo.containerSize 做翻转与夹取，
旧版提供器读取 calculatePosition 的参数。layoutCaret 使用完整容器宽和屏幕上的相对位置判断箭头朝向。
因此 360 DIP 宽、左右各 15/31、x=324 的 24 宽锚点上，80 宽提示的默认 x 是 295，旧版 Rich 是 268，边界可能在窗口外。

两类控件共用 TooltipPopup。它只在呈现期间监听祖先、窗口和实际子项，保留 TooltipScope 对方向的首次记忆。
`OverlayInsetsTests` 验证可替换的内容根、锚点自身的消费、缩放和定位器。双端 `overlay-insets.tooltip.{ltr,rtl}`
以相同 InverseSurface 角色和实际系统栏验证五个状态，含右侧越界和上下翻转。
