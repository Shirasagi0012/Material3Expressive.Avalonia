# 自适应窗格维护说明

## 1. 上游基线与职责映射

固定 AndroidX Adaptive `988ac9734e82` 与 Core `81dc27113bb0` 的 `compose/material3/adaptive/` 下 adaptive、adaptive-layout、adaptive-navigation 三个模块的 commonMain Kotlin 源码与桌面发布包 1.4.0-alpha01 逐字节一致。参考端使用 window-core-jvm 1.5.0。

`adaptive-layout/src/commonMain/kotlin/androidx/compose/material3/adaptive/layout/PaneScaffoldDirective.kt` 决定分区、默认首选尺寸和避让策略。ListDetailPaneScaffold.kt 与 SupportingPaneScaffold.kt 决定角色映射和默认顺序。ThreePaneScaffoldValue.kt 先倒序访问历史，再按 Primary、Secondary、Tertiary 尝试分配。ThreePaneScaffold.kt 的 ThreePaneContentMeasurePolicy 对应本地 ThreePaneScaffold 的测量与放置。

## 2. 关键机制与架构契约

先按宽度决定列数，再按姿态及单列时的高度决定行数。Medium 双栏模式在常规结果上改写列数及间距，只有非桌面折叠姿态才重置行数。铰链筛选保留物理窗口顺序和零宽度分隔线。分区值的相等比较遵循上游，只比较布局输入。布局在物理像素中分配宽度，剩余空间归最高优先级窗格，空间不足时逐项按 Float 比例截断。两个物理分区承载三个窗格时，仅在较大分区放两个；同宽时放在右侧。比例尺寸以整个布局为基数；重排时主窗格至少占扣除间距后高度的一半。普通内容使用目标布局、由宿主隔离显示状态；Levitated 在上层按对齐点放置。普通内容的默认遮罩出口与固定源码一致，只检查第一项（Primary）。

## 3. 已确认决定与已知差异

应用使用不可变姿态与分区值。客户区以 DIP 提供铰链边界，在实际布局时换算成固定 Compose 使用的物理像素。真实折叠设备的姿态上报尚未经验证。普通内容槽保留调用方的 IsVisible，AnimatedPane 的进出场由父过渡驱动。

固定两端 PaneMarginsImpl 的四边合并相同。PaneMarginRuler 按标尺身份逐边读取最近的祖先，在提供者另一轴的中点将坐标变换到 Scaffold，再按物理像素取整。提供者与订阅者分开释放，换父级、替换窗格及撤销提供时重新求值。调用方可以从平台提供安全区；自动读取操作系统安全区尚未接入。行为测试见 PaneMarginRulerTests。双端 `pane-margin-rulers` 比较嵌套提供、移动、撤销、固定边距与分区的组合。

## 4. 验证入口

`PaneScaffoldDirectiveTests` 检查包括 1200/1600 在内的断点、两类 Medium 策略、铰链筛选及同一页面运行时姿态切换。双端运行 `./tests/VisualParity/parity.ps1 self-test --family pane-scaffold-directive`，参考端通过 LocalWindowInfo 传入客户区尺寸并读取实际分类与布局建议。

双端 `three-pane-scaffold` 的 LTR/RTL、铰链、Reflow 与 Levitate 覆盖稳定布局及过渡。固定上游的 Value 重载由 LaunchedEffect 提交目标，本地普通布局即时采用新值；中间帧可能先显示新布局。

### 窗格分隔

`PaneExpansionState.kt` 提供覆盖顺序、锚点和弹簧（阻尼比 0.8、刚度 380、阈值 1 px）。比例分配基于扣除间距后的宽度并截断，比例锚点基于总宽并取整，再按两侧各半个间距放置。静止时折叠的一侧不留空隙，运动通过端点时仍按当前位置为另一侧留出空间。`clear` 保留当前锚点，下一次宽度、密度或方向变化会重新解析。Avalonia 显式持有一个状态对象对应一个布局，传入自定义 Control 作为分隔内容。

双端 `pane-expansion` 对照 LTR/RTL 中的宽度覆盖、锚点弹簧与手柄边界。

固定两端 `PaneScaffold.kt` 的 `paneExpansionDraggable` 要求调用方传入 `minTouchTargetSize`。
本地 `PaneExpansionDragHandle` 由主题读取 `Sys.MinimumInteractiveSize` 作为默认值，允许实例或样式覆盖。
该参数仅约束横向命中宽度，边缘继续按 `ThreePaneScaffold.kt` 的规则补足落在视口之外的部分。普通自定义分隔内容不附加这个下限。

手柄在排列阶段测量以取得当前分栏的位置与约束。中间图层 `PaneLayer` 始终占满可用空间，子槽单独重测时，图层自身的期望尺寸不会改变。
因此图层重测时对照手柄槽上次参与排列的期望尺寸，变化时让 Scaffold 重新安排手柄。即使显式指定的命中宽度不变，也要跟随内容高度更新。
`PaneExpansionTests` 覆盖冷启动、运行时切换、RTL、显式宽度、自定义内容重测和边缘命中。

桌面 Core 的 `Scrollable.desktop.kt` 使用 `rememberSplineBasedDecay`，摩擦系数为 0.015。松手后先衰减，逐帧把实际消费量与请求量相减，绝对误差超过 0.5 px 时终止；按剩余速度（阈值 ±200 px/s）和当前物理位置选择锚点，再交给相同的弹簧。静止时在实际间距中心测量手柄，拖动或吸附中使用原始拖动位置；边缘扩大命中区域。默认语义动作仅供辅助技术调用，普通点击保持位置。默认名称、当前状态及动作提示按固定 Core 的 81 个区域映射取值。桌面没有 Android 系统手势避让区域；分栏换位时，固定两端的 AnimateWithFadingModifier.kt 均以当前窗格过渡进度采样从 −1 到 1 的默认 Tween。值大于零时将内容放在目标位置，否则保留上一个目标位置；整层透明度取绝对值。外层拖拽区始终在布局目标处。PaneExpansionHandleSlot 保留物理像素位置，按 RTL 转换局部坐标，并在独立子层上应用透明度。无交互的自定义分隔内容遵循普通布局。双端 `pane-handle-fade` 的 34 次采样比较正向、反向 seek、完成和返回时的手柄几何与整图。

`pane-expansion-gesture` 的带锚点释放在衰减和进入弹簧的中间帧仍可能有位移或目标切换时序差。触控／笔实机输入需单独验证。

### 导航器与预测返回

`ThreePaneScaffoldNavigator.kt` 将每次向前导航都追加到历史；反向搜索比较历史前缀对应的 ScaffoldValue、窗格角色或内容键。`MutableThreePaneScaffoldState` 使用 ComposeAnimation 的 SeekableTransitionState，分数、目标和当前值独立。普通内容按目标值布局，预测返回的缩放以完整布局中心为原点，采用 `PredictiveBackScaleState.kt` 的有理函数，松开后用 Animatable 默认弹簧回到 1。未挂载时没有窗口时钟，导航动画请求直接保存目标位置，以便重新挂载。

固定两端 `rememberThreePaneScaffoldNavigator` 在 directive、策略或历史感知设置变化后重新计算布局。仅当目标不同才调用 snapTo，相同目标保留正在进行的过渡。本地 `ThreePaneScaffoldNavigator.Reconfigure` 在属性更新时执行相同判断。上游 Saver 先复制历史，本地 `Save()` 返回独立数组，保留重复目的地和泛型内容键。应用负责选择持久化媒介。

`PaneNavigatorTests` 覆盖相同目标保留进度、策略改变时吸附和历史快照。双端 `pane-navigator.resize` 在单栏切换到双栏后同时读取计算布局、当前状态和目标状态。

### AnimatedPane

`PaneMotion.kt` 的物理顺序扫描先标记持续可见的窗格，再划定退场方向及阻挡范围，最后选择进场方向和模态淡入／淡出。普通与延迟弹簧均用阻尼比 0.8、刚度 380，滑动与尺寸通道的可见阈值为 1 个物理像素；延迟取本次弹簧实际时长的 10%。进出场绑定到 ComposeAnimation 的父 Transition，离场内容继续使用上次缓存的矩形。`Pane.kt` 的 15 DIP 阴影由 MaterialSurface 提供。MaterialSurface 保留实际 Control 对象，元素重入沿用其内容状态。未挂载时没有窗口帧。

For panes that remain visible, `AnimatedPane` supplies the scaffold's seek fraction and
`BoundsAnimationSpec` to the [pixel overload of `BoundsTracker`](../../../../modules/ComposeAnimation/docs/usage/components/native-layout.md#drive-the-timeline-yourself).
It follows `AnimateBoundsModifier.kt` by retaining separate position and size origins, sampling
duration in float nanoseconds and rounding each physical edge before a retarget. The scaffold
owns the timeline. Other motion types use the destination rectangle directly. Reconnecting a
pane to a different state or role discards the prior trajectory.

`Transition.kt` 在无显式 spec 的续播中按剩余比例计算时长；显式 spec 控制自己的时长。验证入口为 `TransitionStateTest`、`AnimatedPaneTests` 和双端 `animated-pane`。

打断反向、相邻窗格伸缩以及浮层阴影的中间帧曾有位置或栅格差异。后续导航和有作用域的 seek 也应对照[场景返回测试](../PaneScene/INTERNALS.md#快速取消与重复预览)。

`LevitatedPaneScrim.kt` 在两份固定源码使用 32% 黑色和无 indication 的 clickable。默认空动作保留点击语义；显式回调前的 clearAndSetSemantics 隐去其可访问性动作。Avalonia 复用 Button 的鼠标、焦点和键盘点击，只渲染全尺寸背景。`LevitatedPaneScrimTests` 及双端 `levitated-pane-scrim` 覆盖阻挡、释放后关闭和点击穿透时机。

### 浮层拖拽尺寸

固定两端的 `DragToResizeState.kt` 在首次创建时按布局方向解析 Start / End。只在指定轴更新尺寸，使用 Float 保留小数，布局读取时截断。默认态点击直接到目标，其他状态从当前尺寸、零速度起播默认 Float 弹簧；拖拽不带惯性。句柄和整窗格复用同一输入实现，前者接入 MaterialSurface 的 indication。`PaneResizeTests` 及双端 `pane-resize` 检查四种边缘、RTL、点击、拖拽和回到最后拖动尺寸。

固定两端 `Pane.kt` 的 AnimatedPane 以 shape 裁剪手柄和正文，默认矩形。浮层阴影使用同一个形状。本地 `AnimatedPane.Shape` 交给 MaterialSurface，切回普通窗格后保留裁剪并移除阴影。`AnimatedPaneTests` 检查换形和移除浮层，双端 `pane-resize` 的 rounded 配置在 LTR、RTL 下比较非对称圆角、手柄和阴影随拖拽尺寸的变化。

`pane-resize` 按[桌面手势阈值](../../../../tests/VisualParity/DECISIONS.md#主键指针时间与原生路由)计算拖拽后的弹簧起点。固定两端从折叠弹回手动尺寸时，起始帧仍在最小值并重设 Collapsed，下一次点击仍指向该手动尺寸；用例保留第四次点击。

### 按窗格组合保存分隔位置

`ThreePaneScaffoldValue.kt` 按 Primary、Secondary、Tertiary 的固定顺序枚举展开角色，为恰好两个角色生成键，其余使用 Default。四个枚举值覆盖固定上游的封闭键集合。`PaneExpansionState.kt` 的 rememberPersistentlyWithKey 保持状态对象的身份并替换其数据；Avalonia 的 SelectKey 和布局自动跟踪保留同一个 PaneExpansionState。各键保存未裁剪的指定宽度、比例、物理拖动偏移和锚点。切换键取消原手势与运动，恢复时如原锚点已不在当前列表，使用当前列表的初始锚点。Save 返回独立字典和不可变数据，持久化媒介由应用选择。双端用例 `pane-expansion-key` 与行为测试 `PaneExpansionKeyTests`。

`PaneExpansionKeyTests` 另覆盖三栏 Default、RTL 角色对复用与 JSON 快照往返。

### 分隔手柄自定义语义

固定两端 PaneExpansionDraggableModifier.kt 的 semanticsAction 和 semanticsWithDefaults 相同。应用提供的配置完全替换默认描述和锚点操作。有 OnClick 的配置额外安装无 indication 的 clickable，与水平拖动共用 interactionSource。Avalonia 通过 PaneExpansionHandleSemantics 表达这三个说明字段与可选操作，现有默认手柄无需迁移。按压和拖动的末事件引用对应起始对象；键盘重复按下只触发一次，丢失焦点和停止交互取消未完成的按键。

`PaneExpansionTests` 检查 UI Automation、点击转拖动、键盘与运行中移除操作。双端 `pane-expansion-gesture` 的 action / describe 场景覆盖 LTR/RTL 的回调、几何和整图。

### 浮层覆盖时的键盘遍历

固定 Pane.kt 的 focusableInWholeTree 阻止焦点进入被遮住的窗格。Avalonia 在 GettingFocus 取消直接聚焦，并在选取 Tab 目标前将内部 Surface 的导航设为 None；浮层关闭后恢复遍历。双端 `pane-focus.levitated` 覆盖正反 Tab 和关闭后再次进入。
