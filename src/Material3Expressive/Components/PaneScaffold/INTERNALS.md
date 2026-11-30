# 自适应窗格维护说明

## 1. 上游基线与职责映射

固定 AndroidX `f3ed195f0c9e` 的 `compose/material3/adaptive/adaptive-layout/src/commonMain/kotlin/androidx/compose/material3/adaptive/layout/PaneScaffoldDirective.kt` 决定分区、默认首选尺寸和避让策略。桌面使用固定 Core `a9e47e8aa04c`。参考端锁定 adaptive-desktop、adaptive-layout-desktop 1.3.0-beta02 与其 window-core-jvm 1.5.0 依赖。发布源码的姿态、窗口分类、分区和三窗格布局文件与该 Core 提交逐字节一致。两端 directive 计算分支相同。ListDetailPaneScaffold.kt 与 SupportingPaneScaffold.kt 决定角色映射和默认顺序；ThreePaneScaffoldValue.kt 先倒序访问历史，再按 Primary、Secondary、Tertiary 尝试分配。Core 的 ThreePaneScaffold.kt 另提供组件替换 hook，默认 measure policy 与 AndroidX 一致。

## 2. 关键机制与架构契约

先按宽度决定列数，再按姿态及单列时的高度决定行数。Medium 双栏模式在常规结果上改写列数及间距，只有非桌面折叠姿态才重置行数。铰链筛选保留物理窗口顺序和零宽度分隔线。分区值的相等比较遵循上游，只比较布局输入。布局在物理像素中分配宽度，剩余空间归最高优先级窗格，空间不足时逐项按 Float 比例截断。两个物理分区承载三个窗格时，仅在较大分区放两个；同宽时放在右侧。比例尺寸以整个布局为基数；重排时主窗格至少占扣除间距后高度的一半。普通内容使用目标布局、由宿主隔离显示状态；Levitated 在上层按对齐点放置。普通内容的默认遮罩出口与固定源码一致，只检查第一项（Primary）。

## 3. 已确认决定与已知差异

依本轮新增 API 授权，应用使用不可变姿态与分区值。宿主以 Avalonia 客户区 DIP 提供铰链边界；固定 Compose 以物理像素表示 Rect，在实际布局时换算。真实折叠设备的姿态上报尚未经验证。普通内容槽保留调用方的 IsVisible；AnimatedPane 由父过渡驱动进出场。

固定两端 PaneMarginsImpl 的四边合并相同。PaneMarginRuler 按标尺身份逐边读取最近的祖先，在提供者另一轴的中点将坐标变换到 Scaffold，再按物理像素取整。提供者与订阅者分开释放，换父级、替换窗格及撤销提供时重新求值。调用方可以从平台提供安全区；自动读取操作系统安全区尚未接入。行为测试见 PaneMarginRulerTests。双端 `pane-margin-rulers` 比较嵌套提供、移动、撤销、固定边距与分区的组合。

## 4. 验证入口

`PaneScaffoldDirectiveTests` 检查包括 1200/1600 在内的断点、两类 Medium 策略、铰链筛选及同一页面运行时姿态切换。双端运行 `./tests/VisualParity/parity.ps1 self-test --family pane-scaffold-directive`，参考端通过 LocalWindowInfo 传入客户区尺寸并读取实际分类与布局建议。

5 个场景共 30 次采样，分类、分区、避让、首选尺寸和导航选择的读数均严格相等，重复稳定。

双端 `three-pane-scaffold` 在 LTR / RTL 对照首选尺寸、铰链、Reflow 和 Levitate。56 个采样中 34 个完全相等，八种场景的初始及最终布局全部相等。22 个中间采样有差异，例如 64 ms 的铰链场景中 Compose 仍展示第三窗格，Avalonia 已应用新值。固定上游的 Value 重载通过 LaunchedEffect 驱动 seekable transition，当前静态布局在属性更新时立即应用。保留中间采样及原有比较阈值。

### 窗格分隔

`PaneExpansionState.kt` 提供覆盖顺序、锚点和弹簧（阻尼比 0.8、刚度 380、阈值 1 px）。比例分配基于扣除间距后的宽度并截断，比例锚点基于总宽并取整，再按两侧各半个间距放置。静止时折叠的一侧不留空隙，运动通过端点时仍按当前位置为另一侧留出空间。`clear` 保留当前锚点，下一次宽度、密度或方向变化会重新解析。Avalonia 显式持有一个状态对象对应一个布局，传入自定义 Control 作为分隔内容。

`pane-expansion` 的四个场景（LTR/RTL × 宽度覆盖/锚点弹簧）共 44 次采样，手柄的边界、状态与全图逐像素相等，重复运行稳定。

桌面 Core 的 `Scrollable.desktop.kt` 使用 `rememberSplineBasedDecay`，摩擦系数为 0.015。松手后先衰减，逐帧把实际消费量与请求量相减，绝对误差超过 0.5 px 时终止；按剩余速度（阈值 ±200 px/s）和当前物理位置选择锚点，再交给相同的弹簧。静止时在实际间距中心测量手柄，拖动或吸附中使用原始拖动位置；边缘扩大命中区域。默认语义动作仅供辅助技术调用，普通点击保持位置。默认名称、当前状态及动作提示按固定 Core 的 81 个区域映射取值。桌面没有 Android 系统手势避让区域；分栏换位时，固定两端的 AnimateWithFadingModifier.kt 均以当前窗格过渡进度采样从 −1 到 1 的默认 Tween。值大于零时将内容放在目标位置，否则保留上一个目标位置；整层透明度取绝对值。外层拖拽区始终在布局目标处。PaneExpansionHandleSlot 保留物理像素位置，按 RTL 转换局部坐标，并在独立子层上应用透明度。无交互的自定义分隔内容遵循普通布局。双端 `pane-handle-fade` 的 34 次采样覆盖正向、反向 seek、完成和返回，手柄几何与全图逐像素相等。

`pane-expansion-gesture` 使用真实桌面鼠标输入，8 个场景共 96 次采样，88 次全等。自由拖动、消费一半位移和边缘命中区在两个方向逐帧全等。带锚点的释放在 8 个衰减/弹簧中间采样存在位移或目标切换时序差异（LTR 96 ms 时相差 1 个物理像素，随后进入弹簧的帧也不同）；两端最终位置一致。触摸与笔的实际设备输入未经双端验证。

### 导航器与预测返回

`ThreePaneScaffoldNavigator.kt` 将每次向前导航都追加到历史；反向搜索比较历史前缀对应的 ScaffoldValue、窗格角色或内容键。`MutableThreePaneScaffoldState` 使用 ComposeAnimation 的 SeekableTransitionState，分数、目标和当前值独立。普通内容按目标值布局，预测返回的缩放以完整布局中心为原点，采用 `PredictiveBackScaleState.kt` 的有理函数，松开后用 Animatable 默认弹簧回到 1。未挂载时没有窗口时钟，导航动画请求直接保存目标位置，以便重新挂载。

AndroidX 在 directive、策略或历史感知设置变化时将状态吸附到新计算值；固定 Core 的 remember 工厂缺少这段 LaunchedEffect。依据本轮授权选择 AndroidX 实现，桌面参考仍运行原 Core。两个源的四种回退搜索逻辑一致。状态保存保留重复目的地和泛型内容键；应用负责选择持久化媒介。

`pane-navigator` 七个双端场景共 105 次采样，104 次全等。四种返回策略、重复键、预览和取消、双栏历史均匹配。唯一差异是 resize 的 frame-89，固定 Core 仍保持原目标，Avalonia 已按 AndroidX 同步到双栏；下一次导航后相等。

### AnimatedPane

`PaneMotion.kt` 的物理顺序扫描先标记持续可见的窗格，再划定退场方向及阻挡范围，最后选择进场方向和模态淡入／淡出。普通与延迟弹簧均用阻尼比 0.8、刚度 380，滑动与尺寸通道的可见阈值为 1 个物理像素；延迟取本次弹簧实际时长的 10%。进出场绑定到 ComposeAnimation 的父 Transition，离场内容继续使用上次缓存的矩形。持续显示的窗格沿自身四边弹簧按照整段进度采样。`Pane.kt` 的 15 DIP 阴影由 MaterialSurface 提供。MaterialSurface 保留实际 Control 对象，元素重入沿用其内容状态。未挂载时没有窗口帧。

固定 `Transition.kt` 将无显式 spec 的续播时长设置为剩余比例乘总时长。真实预览用例暴露了本仓动画运行时在 72% 处续播仍占用全长，本轮按上游修正；显式 spec 仍控制自己的时长。运行 `TransitionStateTest`、`AnimatedPaneTests` 和双端 `animated-pane`。

双端八个场景共 112 次采样，77 次全等、2 次在既有容差内、33 次不同。普通滑入和从 35% / 72% 预览后续播在两个方向共 28 帧全部相等。打断反向的中间帧在位移及进度上不同；中间窗格的伸缩与相邻边界仍有像素差。浮层展示静止时阴影和动画中的光栅仍不同；全部场景返回后的末帧相等。

`LevitatedPaneScrim.kt` 在两份固定源码使用 32% 黑色和无 indication 的 clickable。默认空动作保留点击语义；显式回调前的 clearAndSetSemantics 隐去其可访问性动作。Avalonia 复用 Button 的鼠标、焦点和键盘点击，只渲染全尺寸背景。`LevitatedPaneScrimTests` 及双端 `levitated-pane-scrim` 覆盖阻挡、释放后关闭和点击穿透时机。
默认色和自定义色各运行两种点击策略，共 28 次采样；全图和两层点击计数逐帧相等，重复稳定。

### 浮层拖拽尺寸

固定两端的 `DragToResizeState.kt` 在首次创建时按布局方向解析 Start / End。只在指定轴更新尺寸，使用 Float 保留小数，布局读取时截断。默认态点击直接到目标，其他状态从当前尺寸、零速度起播默认 Float 弹簧；拖拽不带惯性。句柄和整窗格复用同一输入实现，前者接入 MaterialSurface 的 indication。`PaneResizeTests` 及双端 `pane-resize` 检查四种边缘、RTL、点击、拖拽和回到最后拖动尺寸。

AndroidX 的 AnimatedPane 可指定 shape，固定 Core 的桌面重载通过 DefaultAnimatedPaneOverride 实现，未暴露 shape 参数。本轮按 AndroidX 提供 Shape；双端手柄场景使用两端共有的默认矩形，自定义外形尚未双端验证。

六种停靠与布局方向组合共 96 次采样，90 次在原有容差内，6 次不同。差异帧为 4 倍密度下弹簧行进中的单物理像素。拖动、展开、折叠、返回手动大小和再次点击的终点几何均相等；阴影与手柄状态层仍有光栅差。两端还有一处可观察的边界行为：从折叠弹回手动尺寸时，起始帧仍位于最小值并重新设置 Collapsed；下一次点击仍指向该手动尺寸。双端保留了第四次点击的采样。

### 按窗格组合保存分隔位置

`ThreePaneScaffoldValue.kt` 按 Primary、Secondary、Tertiary 的固定顺序枚举展开角色，为恰好两个角色生成键，其余使用 Default。四个枚举值覆盖固定上游的封闭键集合。`PaneExpansionState.kt` 的 rememberPersistentlyWithKey 保持状态对象的身份并替换其数据；Avalonia 的 SelectKey 和布局自动跟踪保留同一个 PaneExpansionState。各键保存未裁剪的指定宽度、比例、物理拖动偏移和锚点。切换键取消原手势与运动，恢复时如原锚点已不在当前列表，使用当前列表的初始锚点。Save 返回独立字典和不可变数据，持久化媒介由应用选择。双端用例 `pane-expansion-key` 与行为测试 `PaneExpansionKeyTests`。

四个双端场景共 76 次采样，初始锚点、角色对切换、返回时的分隔位置和完整图像全部相等。行为测试还覆盖三栏回到 Default、同一角色对在 RTL 中复用设置，以及含偏移锚点的 JSON 快照往返。

### 分隔手柄自定义语义

固定两端 PaneExpansionDraggableModifier.kt 的 semanticsAction 和 semanticsWithDefaults 相同。应用提供的配置完全替换默认描述和锚点操作。有 OnClick 的配置额外安装无 indication 的 clickable，与水平拖动共用 interactionSource。Avalonia 通过 PaneExpansionHandleSemantics 表达这三个说明字段与可选操作，现有默认手柄无需迁移。按压和拖动的末事件引用对应起始对象；键盘重复按下只触发一次，丢失焦点和停止交互取消未完成的按键。

PaneExpansionTests 检查 UI Automation、点击转拖动、按键和运行中移除操作。双端 pane-expansion-gesture 的 action / describe 各覆盖 LTR 与 RTL，四例共 48 次采样，按压、释放、取消、调用次数、几何与整图严格相同。现有 anchors 用例的惯性差异仍保留。

### 浮层覆盖时的键盘遍历

固定 Pane.kt 的 focusableInWholeTree 阻止焦点进入被遮住的窗格。Avalonia 在 GettingFocus 取消直接聚焦，并在选取 Tab 目标前将内部 Surface 的导航设为 None。若只取消 GettingFocus，Tab 会停在原控件；浮层关闭后恢复正常遍历。双端 pane-focus.levitated 的 7 次采样覆盖正反 Tab 及关闭后再次进入，实际焦点顺序相同，整图在原容差内，重复捕获稳定（20261130-022055-d18cfff5）。
