# SearchBar 内部机制与维护说明

## 1. 上游基线与职责映射

固定版本见 [upstream-baseline.json](../../../../docs/upstream-baseline.json)：AndroidX `919e948eaa351c590e7e6fc89d4014fad7a6e78c` 为逻辑依据，Core `81dc27113bb08670ce8db88a70bdb2bff2328c06` 为桌面参考。

| 上游符号 / 职责 | 本地类型 / 成员 | 对应说明 |
| --- | --- | --- |
| `SearchBar(state, ...)`、`SearchBarState` | `SearchBar`、`SearchBarState` | 收起 Surface 与坐标身份；独立进度/内容 Animatable，保留阈值、目标判定和中断 |
| `ExpandedDockedSearchBar`、`DockedSearchBarLayoutImpl` | `ExpandedDockedSearchBar`、`ExpandedSearchBarLayout` | 零布局声明、默认可聚焦弹层、以物理像素插值整个容器高度 |
| `ExpandedDockedSearchBarWithGap` | 同名控件、`SearchBarPopupPresenter` | 独立输入/结果背景，间隙、遮罩点击、半内容高度滑动；整体最大窗口高度 1/2 |
| `ExpandedFullScreenSearchBar` / `ExpandedFullScreenContainedSearchBar`、`FullScreenSearchBarLayout` | 同名控件及内部 `FullScreenSearchBarLayout` | 物理像素布局、输入与表面独立插值、安全边距消费、形状与透明度 |
| `rememberContainedSearchBarState` | `SearchBarState.CreateContained` | FastSpatial；内容进入 50ms 延迟 + 100ms StandardAccelerate，退出 100ms StandardDecelerate |
| `rememberSearchBarWithGapState` | `SearchBarState.CreateWithGap` | DefaultSpatial 展开 / FastSpatial 收起；独立内容淡入淡出与 contained 相同 |
| `AppBarWithSearch` | 同名 ItemsControl、`AppBarWithSearchLayout` / `Row` | 导航/操作先测量，搜索占剩余权重空间；Insets、颜色、elevation 路由和全屏收起时的内部搜索隐藏 |
| 已弃用的 `TopSearchBar` | `AppBarWithSearch` 配置 | 上游转调同一顶栏。省略导航和操作，将背景设为透明，并将两项 scrolled 颜色设为空 |
| `SearchBarScrollState` / `EnterAlwaysSearchBarScrollBehavior` | `SearchBarScrollState` / `SearchBarScrollBehavior` | DIP 状态与显式嵌套滚动回调；复用 AppBarVerticalGesture、spline decay 与已有 spring 求值 |
| `SearchBar.kt / DockedSearchBar(inputField, expanded, ...)` | `DockedSearchBar`、`SearchBar.axaml` | 双插槽、受控展开、Surface 与分隔线；这是固定版本仍保留但已弃用的布尔状态重载，不冒充新版 `SearchBarState` 组合 |
| `Column`、`SearchBarMinWidth`、`heightIn` | 两个内部布局 Panel | 首选宽度与结果区最小高度在 Standard 下为 360、240 DIP，在 Compact 下为 240、140 DIP。结果区高度上限为窗口高度的 2/3，并服从父级约束 |
| `DockedEnterTransition` / `DockedExitTransition` | `SearchBarMotion`、现有 `AnimatedVisibility` | 延迟 100ms；进入 600ms `(0.05,0.7,0.1,1)`，退出 300ms `(0,1,0,1)`，淡入淡出叠加底部对齐的纵向展开收缩 |
| `SearchBarDefaults` / `SearchBarTokens` / `SearchViewTokens` | `SearchBarTokenSource` | SurfaceContainerHigh、Outline、ExtraLarge；默认 tonal/shadow 均为 Level0，不误用未被默认参数采用的 Level3 |
| Core `SearchBar.skiko.kt / getWindowContainerHeight` | `DockedSearchResultsLayout` | 观察 TopLevel.ClientSize，以布局比例将窗口高度和 DIP 常量转换至像素取整 |
| Core `BackHandler.skiko.kt`、`BackNavigationEventInput` | `CollapseRequested` | 未消费的 Escape KeyDown 请求关闭 |
| `SearchBarDefaults.InputField(textFieldState, searchBarState, ...)` | `SearchBarInputField.State` | 原生文本绑定、窗口输入模式、交互 Release、长度增长观察和方向导航 |
| `SearchBarDefaults.InputField(query, expanded, ...)` | `SearchBarInputField` | 同一布尔状态重载；默认单行、受控展开/搜索事件、收起延迟清焦 |
| `SearchBarSearch` / `SuggestionsAvailable` | 组件内部 peer 与 `SearchBarStrings.json` | 固定 Core `skikoMain/.../l10n` 的 86 个地区映射；Name / ItemStatus 投影，保留原生 IValueProvider，应用显式值优先 |

## 2. 关键机制与架构契约

新版组合由应用持有 `SearchBarState`，收起和展开控件引用同一个实例。状态保留两个 Float Animatable：展开先启动主进度再启动内容，收起顺序相反；同次操作中任一任务取消也取消另一个。`Progress` 只在公开读取时限制至 0–1，布局继续读取未裁剪的正向过冲；`CurrentValue` 使用 raw <= .02 的条件，`TargetValue` 仅在目标恰为 1 时为 Expanded。`SnapToAsync` 只改变主进度，不代写独立内容进度。默认 SlowSpatial / DefaultSpatial 由主题配置进入控件，再由状态读取；内容默认 snap。

状态从 `AnimationScope.GetRoot(topLevel)` 创建窗口 AnimationChildScope，最后一个消费者卸载时取消自身任务，重挂载保留当前值；动画启动前必须已有挂载消费者和有效规格。这个生命周期遵循仓内其他应用持有状态的接入约定，不建立脱离窗口的公共时钟。同一状态同时接入不同 TopLevel 会抛出异常。状态不依赖首个消费者的控件 Scope；移除任一单独消费者不能结束其余消费者的状态动画，回归覆盖两种挂载顺序。

`CreateWithGap` / `CreateContained` 只选择默认 motion 分支，不把主题解析时机移到工厂。实际主进度规格仍从挂载消费者模板的有效配置读取；内容 tween 保留上游固定时长和 easing。初始 Expanded 同时初始化主进度和内容至 1。

搜索顶栏先测导航与操作，再为搜索分配剩余空间；搜索实际首选宽度仍由输入决定，不因为 Row 有权重就强行填至 720 DIP。默认左右搜索 padding 为 8、上下为 4，导航 start / 操作 end 为 4。外层 Surface 是矩形；`CornerRadius` 配置内部搜索。外层颜色复用 `AnimatedState<Color>` 的 AfterFrame + Restart，按固定 animateColorAsState 在旧采样后提交并先取消旧任务；内部 scrolled 搜索颜色按上游直接切换；初次挂载显式发布动画初值，避免初始 contentOffset 已重叠时错误显示基础色。颜色与 elevation 均以 Animation 优先级贡献投影，不覆写应用配置。直接操作项绕过 presenter 的逻辑继承，沿用 AppBar 已有的低优先级样式投影，移除项、换模板和卸载释放这些样式。

`SearchBarState.expandsToFullScreen` 在全屏呈现控件接入时标记并保留，和上游一致。顶栏内部搜索在全屏收起途中隐藏，直到 CurrentValue 回到 Collapsed；导航和操作不随它隐藏。表面、输入和状态仍由现有 SearchBar / 全屏控件承担。

滚动布局测量完整栏高并设置负 limit，再按物理像素舍入 offset 减少外部高度、平移和裁剪内容；不以当前可见高度重写 limit。pre-scroll 在非反向且 offset 发生变化时消费完整 availableY；反向 post-scroll 只消费正向 availableY。吸附目标使用 decay **之前**捕获的 fraction；保留源代码的 signed delta 与绝对 consumed 比较、0.5px 截止及 1px/s 速度门槛。默认衰减在物理像素执行再转回 DIP；调用方自定义规格以公开 DIP 单位求值。`CanScroll` 在每个嵌套回调中读取，不取消已启动的吸附。上游 `searchBarScrollBehaviorModifier` 在 behavior 构造时捕获一次 draggable.enabled；本地在首次挂载时完成这项初始化，以兼容 C# 对象初始化器，之后同一实例的直接拖动不读取运行时 CanScroll。新直接按下会中断已有吸附；取消拖动对应 Core `processDragCancel` 的零速度 settle，替换 behavior 或卸载则终止相关任务。没有创建新的公共滚动协议。

展开容器复用现有 `ModalPresenter` 的焦点隔离、Tab 循环、嵌套 Popup 所有权、返回键和焦点恢复，只在组件内部增加物理位置与外部 PointerPressed 行为。Core 默认 Popup 的任意按钮外部按下会收起并消费事件；Escape 在 KeyDown 请求收起。输入在弹层创建时聚焦，窗口首次显示过早的请求只重试一次，进度更新不重新抢焦点。零布局声明的 peer 不重复导出 PopupAutomationPeer 路径，真实内容由 overlay host 导出。

仅当 CurrentValue 为 Expanded 才呈现弹层。内部关闭操作属于弹层生命周期，到 .02 阈值移除弹层并取消剩余动画，因此可能留下接近零的进度；应用直接调用的外部关闭任务仍运行至零。输入/结果模板随弹层释放，再次打开重新构造。新弹层的 `MinimumResultsHeight` 指整个 Surface，旧布尔容器则指结果区域；两者不能共用相同最小高度布局。上限取窗口高度 2/3，再和输入高度按 raw 进度进行整数像素插值。

带间隙变体仅在 `Progress > .1 && TargetValue == Expanded` 时让 AnimatedVisibility 进入。输入背景先绘制并按外层形状裁剪；结果背景在独立内容 alpha 之前，退出结果时背景不跟随淡出。滑动规格在组件内部将 Float 规格映射到物理像素 IntOffset；采样位置取整，速度不取整，并保留 SpringSpec 身份以复用已有反向中断机制。遮罩使用现有 MaterialInteraction / Surface 波纹；其按钮是搜索内容的祖先，指示层绘制在内容之后，颜色从声明父级继承而非搜索 Surface 的 contentColorFor。按钮自身的 Click 才关闭，子按钮的冒泡 Click 不关闭搜索；无罩时按钮仅作为布局宿主。有遮罩时主按钮 Release 关闭，无遮罩时沿用 Core Popup 外部任意按钮 Press 关闭。透明色哨兵省略遮罩，其他指定颜色（即便 alpha 为零）仍保留点击语义。有罩时严格保留 Core 的 relative offset + TopStart 定位：RTL 下会与收起锚点错位；无罩使用物理锚点坐标。该上游行为由用例保留，不擅自改成视觉对齐。

全屏复用相同的零布局声明、ModalPresenter 焦点隔离与生命周期。Core `BasicEdgeToEdgeDialog.skiko.kt` 强制关闭平台默认宽度、平台 Insets、软件键盘 Insets、平台 scrim 与平台动画；本地窗口内 overlay 沿用仓内已确认桌面呈现边界，不创建新的公共弹层框架。桌面 Escape 对应离散返回。连续手势由窗口宿主接入，见后文。

普通全屏的表面宽高/偏移使用 clamped progress，输入宽度与中心使用 raw progress，保留过冲；输入高度使用锚点高度，零尺寸或无锚点时回退到 `DefaultWidth` × `InputHeight`（Standard 360×56 DIP，Compact 240×32 DIP）。默认 Full 圆角从 `InputHeight` 的一半插值至矩形；自定义圆角在 .5 切换至矩形，不能擅自改成连续插值。contained 表面从一开始占满客户区并按 Progress 淡入，输入以相同中心算法移动，结果按独立 ContentProgress 淡入且无分隔线。两个全屏模板把 Insets 的 padding 放在输入 clip 外面，内容按先水平/底部 padding 再纵向 Column 的顺序测量；复用 MaterialWindowInsets 的消费协议。所有动画样式值使用 Animation 优先级贡献，分离时释放。

结果与表面透明度对应 Compose 的整层 graphicsLayer；复用 Tooltip/Menu 已采用的 `RequiresFullOpacityHandling`，设置在透明度层的祖先 SearchBarPopupPresenter 上，使自定义 Skia 分隔线和重叠内容一起合成。只设置在透明度层本身会晚于 Opacity 入栈，不能满足这一语义。

固定 Core 将 LayoutCoordinates 对象写入状态；同一个 anchor 的位置/宽度改变并不使静止 popup 重新布局。本地同样只通知坐标身份首次就绪，进度、窗口尺寸或重新打开时读取最新位置；不能把这个上游行为“修好”后宣称一致。

布尔状态容器由应用持有 `IsExpanded`，关闭请求由应用处理。输入槽保留逻辑子节点及 ContentPresenter 注册关系。结果 presenter 位于稳定的 AnimatedVisibility 内，转场期间按帧提交最新内容，动画完成才释放呈现。附加/分离负责窗口按键与尺寸订阅，重挂载按当前目标初始化。

窗口事件仅在 Bubble 阶段处理未消费的 Escape，视觉树最后一个已展开且可见的 DockedSearchBar 获得请求。它是组件内部的桌面接线，不建立通用返回键调度框架。上游的组合注册顺序与 Avalonia 视觉树顺序并不对任意重排严格等价；复杂多层返回栈不在这里近似实现。

布局遵循先测输入、再测剩余高度内的结果；结果又先测分隔线再测内容。输入与结果的内容对齐默认 Stretch，固定尺寸或显式对齐仍由槽内控件控制。动画状态、反向中断和作用域生命周期复用仓内 ComposeAnimation，不能用原生 IsVisible 代替 Visible。

输入字段继承现有 MaterialTextFieldBaseTheme，保留 PART_TextPresenter / PART_ScrollViewer 和原生编辑状态；不建立第二套文本引擎。两个图标复用字段的 `IconSlotSize` 和 `IconSize`，仅加上游逻辑方向的 ±4 DIP 平移。容器透明、边线透明，默认文字与 leading 为 OnSurface，placeholder/trailing 为 OnSurfaceVariant，禁用色、选区、光标继续引用 FilledTextField Token。

清焦任务只在 IsExpanded 改变时启动，对应 `LaunchedEffect(expanded)`，用根 AnimationScope.DelayAsync 的可取消延迟。收起瞬间若交互源的焦点收集状态为 true，100ms 后调用窗口 FocusManager.Focus(null)；期间重新展开或分离取消。按上游语义，任务启动后即使焦点转向别处或交互源改变，也不额外重判原输入的 IsFocused。默认 accessibility 名称使用当前 UI Culture；展开状态映射到原生 ItemStatus 并发属性变化通知，未建立完整 Compose semantics 树。

布尔 `SearchBarDefaults.InputField` 的 `InteractionSource` 与 `MaterialTextField.InteractionSourceProperty` 共用属性身份。`collectIsFocusedAsState` 决定清焦任务，`onFocusChanged` 决定展开请求。外部 Focus 不请求展开。向真实焦点实例发送 Unfocus 后，即使字段仍聚焦，收起也不启动清焦任务。换源保留以 expanded 为键的任务生命周期。

新版输入在非指针模式且 FocusFeedback=InsetRing 时，于 TextField 容器装饰层添加共享 InsetFocusRingPresenter；使用同一交互源和当前圆角，不增加布局空间。输入模式变化于帧末增删该独立 collector，旧 Focus 不回放；固定 Core Indication.skiko.kt 的有符号 Focus/Unfocus 计数仍保留。普通布尔输入不自动获得新版焦点环。

新版输入的 `State` 可为空；非空时以 `CurrentValue` 的 .02 阈值决定展开语义，不写回旧 `IsExpanded`。输入作为状态消费者注册，默认 motion 继续来自同一组 SearchBar Token，独立输入也能驱动状态。输入作用域拥有其发起的动画，换 State 或卸载取消这些操作，状态的其他消费者继续存活。

固定 `InputField` 的三个展开路径分别保留：指针模式原生 focus、交互源 Release，以及初始收起时启动的文本长度观察。后者以 `State` 与 `EditingState` 为 effect key，初始展开后再收起不会补启动。换 State 在帧提交后安装 collector，同步修改的文字成为新 collector 的初值；正常文字观察使用 UI dispatcher 合并同一调用中的编辑，对照 snapshotFlow 的已应用快照，而不是每次 TextProperty 改变都展开。Release 观察在源替换时通过已有 ScheduleFrameCommit 于帧末切换，帧前旧源事件仍有效；首次挂载和模板销毁同步连接/清理，不改变原生编辑模板的源替换时机。键盘 Down 的两个事件阶段都处理，已展开时使用 Avalonia `FocusManager.TryMoveFocus(Down)`；具体二维候选搜索由原生焦点系统负责。

## 3. 已确认决定与已知差异

`EffectiveInteractionSource` 发布 TextField 模板实际使用的源。状态式输入订阅同一 Release 流，配合窗口 `MaterialInputMode` 区分键盘聚焦和指针展开。换源不重放事件，setter 后同帧投递的新事件可能早于输入订阅。
- **平台边界**：停靠弹层默认可聚焦，可显式保留页面的键盘所有权。系统栏与键盘见下文。触屏设备的系统事件仍需实机验证。
- **停靠窗口宽度和定位**：普通和间隙变体在下一重组对应帧提交宽度与定位选项。平台宽度复用固定 Core `preferredDialogWidth` 的窗口短边分支；全屏 `BasicEdgeToEdgeDialog` 强制关闭平台限宽。有色遮罩以窗口为 Popup，遮罩先限宽，Box.offset 子内容可画到边界外；无遮罩时以实际面板尺寸和物理锚点逐轴钳制。见 `search-popup-width`、`search-popup-clipping`。
- **未经验证**：触摸输入、复杂多弹层返回栈、屏幕阅读器遍历顺序及带间隙滑动的任意自定义 Keyframes 等规格；已双端验证的自定义规格为 tween、spring、snap 与独立内容淡入淡出。桌面单窗口 Escape、基本多容器顺序与 handled 事件有行为测试。
- **共享适配**：动画尺寸沿用 ComposeAnimation 的 DIP/double 计算，Compose 的 IntSize 中间帧可能在像素取整上不同；不将检测到的视觉差异登记为新批准的近似。

`state-search-input` 中，Core 在指针释放时聚焦，原生 TextBox 在按下时聚焦。禁用的 Avalonia 字段不接收指针事件。`state-search-batched` 检查同一调用内多次编辑的净增长，以及更换状态后长度收集器的重建时点。

搜索顶栏使用 `SearchScrollBehavior`，由 Scaffold 的 TopBar 自动发现。同一连接中搜索顶栏与普通顶栏互斥，底栏仍观察正文消费。

固定 AndroidX/Core `EnterAlwaysSearchBarScrollBehavior` 相同。参与器保留搜索的整笔 pre 消费、reverse pre=0、reverse 向下剩余量 post 消费、普通 post 累积，以及 idle 不清空 contentOffset。普通 AppBar 的既有实际位移消费规则不迁移到搜索。搜索公开状态为 DIP，普通栏状态为物理像素，仅在连接边界换算；尺寸量化使用同一 density。搜索全高 Surface 在缩高裁剪盒内平移，主视口尺寸和位置共享合成输出；UI mirror 保留颜色动画与公开状态。

本轮授权修订。原接入只在合成端 idle 时运行 spring，以便正文与栏的几何同步。短拖 38 DIP、停住 128 ms 后松手，旧路径会在同一个窗口时间戳内不断推进，双端捕获曾超过 20 次绘制仍未稳定。现在正文先按 [共享样条与窗口时间](../../../../docs/DECISIONS.md#50-嵌套正文的纵向释放) 滚动，再通过已排序的 post-fling 把余速交给 behavior。默认、显式 spring 与自定义规格都在窗口时钟执行，`FlingAnimationSpec` 不替换正文惯性。新输入取消旧吸附，禁用只门控新输入，换 behavior、模板、主视口和卸载释放连接。普通滚轮在固定 Core 的默认 `Scrollable.onScrollStopped` 跳过 fling，本地保留 §18 的合成 spring 适配，不在合成线程求值自定义规格。

`SearchAppBarScrollConnectionTests` 覆盖换绑、中断和禁用。`search-app-bar-scroll.touch.{fling,reverse,snap,tween}` 用原始触摸、4 倍密度逐帧验证正文、栏偏移和内容累计量。真实笔、触控驱动和跨屏切换仍需设备。回退可恢复 spring 连接限制并移除搜索的 post-fling 回调，同时恢复自定义宿主的显式分发。

换滚动策略的立即采样仍可能早于 Core 重组。固定宽度的原生子项也不一定接收 Compose 的 minimum constraints。`search-app-bar-scroll` 分别覆盖固定宽度及测量时消费可用宽度的输入。

`AppBarWithSearch` 持有 `AppliedInsets` 作用域，使输入、导航与直接作为逻辑子项的操作都继承同一消费量。布局只读取剩余量。`TopAppBarInsetsTests` 和 `top-app-bar-insets` 的 search 场景覆盖槽位、父级消费、动态值与 RTL。

共享 `AppBarVerticalGesture` 在已捕获鼠标的布局更新后处理拖动位置。启用直接拖动时，外层布局也接收底部可见 Insets 的输入，符合固定 Core 在 `windowInsetsPadding` 外安装 draggable 的顺序。[应用栏维护说明](../AppBar/INTERNALS.md#鼠标拖动期间的布局更新)

<a id="新版展开容器关闭策略本轮授权"></a>

### 展开容器关闭策略

固定 AndroidX/Core `ExpandedDockedSearchBarImpl` 向真实 Popup 传递 `properties`，全屏实现向
`BasicEdgeToEdgeDialog` 传递 DialogProperties。Core `BasicEdgeToEdgeDialog.skiko.kt` 保留
`dismissOnBackPress` 和 `dismissOnClickOutside`，只固定平台宽度、Insets、scrim 和原生动画。
展开容器均提供 `DismissOnPointerOutside`。全屏和 contained 使用 `DismissOnEscape`、`DismissOnBack` 分别配置桌面按键与窗口 `TopLevel.BackRequested`。后者由 Avalonia 行为测试覆盖。停靠和间隙容器另有 `BackHandler(enabled=state.isExpanded)`，优先处理返回，因此即使 Popup 禁用返回也会收起。

SearchBarPopupPresenter 继续拥有模态输入、焦点和关闭时点，组件在收到原因后读取当前策略；
关闭入口仍启动 presentation lifetime 内的原动画，状态阈值与取消不变。禁用关闭不改变模态输入隔离，
不清焦、不回传外部点击，也不阻止应用直接收起。属性不必重建模板或弹层，State/模板更换及重挂仍由原生命周期清理。

有色 gap scrim 是固定 SearchBar.kt 内部 `clickable(onClick=onDismiss)`，与 Popup 边界外点击不同，
因此拆出内部 ScrimInvoked 事件，始终在真实 click 后请求收起。无罩外部区域继续在 PointerPressed 请求，
只该路径服从 DismissOnPointerOutside。不能用属性关闭内部 scrim 来推断等价支持 PopupProperties。

`SearchDismissalPolicyTests` 覆盖两种全屏变体的 Escape/Back 独立策略、运行中切换、停靠/间隙的无罩与有罩点击、
下层输入隔离、模板/State/重挂。独立双端 `search-dismissal-policy` 复用真实四种组件和既有几何输入，
逐帧比较禁止、允许及运行中启用关闭后的状态、弹层生命周期与图像，不把属性值本身当行为证据。

## 4. 验证入口

- `tests/Material3Expressive.Tests/DockedSearchBarTests.cs`：旧布尔容器约束、窗口变化、模板延迟创建、反向动画、卸载、Escape 与 Token。
- `SearchBarInputFieldTests.cs`：受控展开、清焦时点/取消、图标偏移、原生编辑值与本地化无障碍状态。
- `ExpandedDockedSearchBarTests.cs`：状态阈值/目标、布局、调用方取消、状态替换、模板释放、焦点恢复、嵌套菜单、handled Escape 和 UIA 单一路径。
- `SearchBarGapTests.cs`：间隙/高度上限、RTL 有罩/无罩定位、主按钮 Release 与右中键、透明色哨兵、独立内容 alpha、Token 更新、状态/模板生命周期、嵌套控件事件及外层前景色更新。
- `AppBarWithSearchTests.cs`：槽位约束、Insets/RTL、初始滚动颜色、elevation 路由、局部前景覆盖、全屏收起隐藏、滚动消费、禁用中继续吸附、直接拖动的初始 enabled 语义、状态/模板替换及清理。
- `FullScreenSearchBarTests.cs`：输入/表面独立插值、零/无锚点回退、物理 Insets/祖先消费、RTL、窗口缩放、形状切换、contained 布局/延迟淡入、反向、Escape/焦点恢复。
- `./tests/VisualParity/parity.ps1 self-test --family <suite>`：用下列套件名替换 `<suite>`，对照 Core Popup/Dialog 与 Avalonia overlay，包括重复采样和额外被动截图。
- Catalog：`SearchBarDemo`、`ExpandedSearchBarDemo` 的四种展开组合，以及 `SearchAppBarDemo` 的顶栏、搜索和显式滚动组合；可使用 README 中的启动参数。

- `state-search-input`、`search-input-focus-ring`、`state-search-batched` 和 `shared-search-query` 覆盖交互源、焦点环、同帧编辑和共享草稿。外部 Focus 在 Core 可显示插入符，原生字段只在实际拥有键盘焦点时显示。
- 本轮授权将有间隙搜索的 AnimatedVisibility 目标改为 AfterFrame。旧值立即开始 slideOut，固定制品 1088ms 的结果顶边为 76.5 DIP，本地为 72 DIP。改后 `search-bar-gap.dynamic.gap-default.open-close` 和 reverse 的位置一致，图像达到原门限。普通弹层阴影另验。
- `AppBarWithSearch` 的可见性请求由 SearchBarState 统一计算。原来直接写 Opacity。两端固定源码把 alpha 作为组合中的修饰符，关闭请求发生后，下次提交才应更新图层。程序状态与透明度分别验证。卸载撤销提交，当前批次按最后目标写入。
- 本轮授权保留与组合顺序无关的隐藏行为。`search-app-bar.expansion.contained.ltr.open-close` 先组合应用栏，后设置全屏标记。在 1040 和 1088ms，Core 的 `search-visible` 为 false，`search-layer-alpha` 却为 1，后者还能从像素看到胶囊。预先设置标记的诊断和正式 `popup-first` 变体均使该层透明，后者 18 个样本双端精确一致。保留原用例及其差异，不重现参考端对首次读取顺序的依赖。
- `search-bar-gap.dynamic.anchor` 的 move 和 resize-input 在送帧前有差异，16/32ms 的几何已一致。保留 Avalonia 原生 Margin、布局和命中的同步更新。RTL 有罩与无遮罩定向样本的边界和四角均相同。
- 遮罩用例给两端根节点相同的内容色，避免把外层环境色差异算入波纹。四角保留独立变换测量，按[有序四角](../../../../tests/VisualParity/DECISIONS.md#rtl-几何的有序四角本轮授权)转换物理坐标。

<a id="2026-11-08-路径形状增量"></a>

## 路径形状

搜索表面与输入装饰复用 `MaterialSurface` 和 `TextFieldDecoration`。间隙弹层的 `DropdownShape` 和主 `Shape` 各自独立。

**本轮授权决定**　固定 AndroidX/Core `FullScreenSearchBarLayout` 在同一组合中仅按 density/fullScreenShape
记忆 GenericShape。原实现把组合寿命等同于整次打开。固定 Core 的动态用例中，读取布局节点和表面
`lastShape` 身份可见，默认切显式时两者均重建，显式切显式只更新输入裁剪。Avalonia 以默认/显式分支、
密度和挂载为轮廓的有效期，仅替换轮廓并释放旧订阅，避免重建编辑器夺走焦点。
显式路径按 Path.addOutline 使用 NonZero，进度达到 .5 切换为矩形。默认 CircleShape 仍走连续半径，
显式 RoundedCornerShape(50%) 不替代该单例。需要保留整次打开的外观时，关闭后再传新形状。

输入焦点环复用 TextFieldDecoration 当前几何；visual-only 环在显式 Shape 下同步 FlowDirection，使用与背景
相同的本地路径坐标；legacy CornerRadius 保留物理角语义。装饰的标签缺口裁剪覆盖实际路径范围，
不截掉超出容器的 Generic 焦点环。非圆角输入背景不裁剪原生编辑器；容器输入槽的 clip 仍由各搜索模板负责。

`search-shape.dynamic.{full,contained}` 中 default-to-shape、shape-to-default 和 replace-shape 的
32/64/96 ms 采样均严格相等。非帧时刻的打开、换形、关闭与重开立即读数仍有同步提交差异，
Core 此时仍保留上帧图像或节点，Avalonia 已响应原生属性变化。RTL 的 curve/hole 焦点环也可见轮廓边缘或孔洞像素差异。

## 布尔状态的原位全屏变体

`InlineSearchBar` 对应固定两仓的布尔 `SearchBar`、`SearchBarImpl` 和 `SearchBarLayout`。它沿用 DockedSearchBar 的受控展开、内容槽与 Escape 请求。输入、表面和结果各自定位；顶部边距随祖先消费量更新，四边向后代传播。默认胶囊半径随进度缩至零，自定义形状保持到展开完成。进入为延迟 100ms 的 600ms tween，退出为延迟 100ms 的 300ms tween，中途反向从当前值立即执行 300ms 退出曲线。结果只在进度大于零时挂载。

Avalonia 缺少 Compose 的 intrinsic 测量入口。布局先用无界宽度查询输入所需宽度，再按父级宽度查询高度，最后按插值区间布局。自定义输入的 intrinsic 与正常测量结果不同时尚未验证。

## 搜索状态的重建

固定两仓 SearchBar.kt 的 Saver 保存 progress 和 contentProgress 的截断值，并用两个独立 Animatable 初始化恢复态。动画速度、原目标、窗口坐标和宿主作用域不进入快照。中途恢复时 current 按 .02 阈值推导，target 仅在初始进度严格为 1 时为 Expanded。四规格 Saver 可在恢复时重新指定淡入淡出；两规格形式使用 snap。滚动状态的 Saver 将三个数值直接交给构造器，因此缩小限位后的旧偏移也能原样重建。Avalonia 以可序列化的值记录交给应用管理页面生命周期。

`search-bar-restore` 检查运行中恢复两个进度后再次开闭。间隙结果槽有独立的滑入和滑出，其位置差异也会出现在恢复轨迹。

固定 Core 的 PopupProperties.consumePointerInputOutside 作用于实际弹层边界。普通和透明间隙变体使用内容边界，有色遮罩使用其限宽后的边界。允许穿透时，窗口隧道路由观察外部按下并向活动弹层请求关闭，原始事件仍继续交给命中的下层控件。带色遮罩保留自己的点击处理。在弹层已打开时切换该属性会在下个组合帧更新命中区域。

`search-popup-wheel` 与停靠弹层的穿透用例同时观察实际底层按钮、滚轮次数和展开状态。

### 原位全屏的连续返回

固定两仓的布尔 SearchBar 共享一个展开 Animatable。手势直接写入 1 − cubic(.1,.1,0,1)(progress)；取消时以无延迟退出曲线回到 1。完成发出 CollapseRequested，保留最后的进度与触点；应用接受收起时，用当前值 / 释放值衰减偏移。默认起始尺寸与窗口的 90% 尺寸插值，位移使用物理返回边、8dp 留白、触点纵差和 24dp 上限。结果槽仍在进度归零时卸载。状态对象式全屏弹窗的进度与手势分开，见下文。

`inline-search-back` 检查取消、提交和应用保留展开。提交时的结果区中间帧仍有小幅色差；真实系统连续手势未经验证。

### 查询状态与两个输入入口

搜索输入继承 `StateTextField`。固定两仓 `SearchBar.kt` 的两个状态式输入重载同时接收编辑状态与输入转换；长度收集器以搜索状态与编辑状态共同为键，单独替换任一状态都会在下一次提交重建观察。`shared-search-query` 对照共享草稿、定向选区和 Enter 提交。字素内样式的字形与点击边界见 [TextField](../TextField/INTERNALS.md#输出转换的字符样式)。

状态式 SearchBarDefaults.InputField 的 lineLimits 默认为 SingleLine。Avalonia 的搜索控件沿用 StateTextField 的显示转换与 UTF-16 编辑状态，在多行时把 Enter 交给编辑器，单行时走搜索提交。换行转换的重建条件见 TextField/INTERNALS.md。

### 输入装饰、平台输入与停靠动画

固定 AndroidX `SearchBarDefaults.InputField` 把编辑样式传给 BasicTextField，Decoration 为占位、前后缀提供 BodyLarge 和相应的 FilledTextField 颜色。`search-anchor` 使用共享 Roboto 对照装饰与编辑器。

搜索输入使用 [TextField 共享单行视口](../TextField/INTERNALS.md#单行编辑视口本轮授权)。搜索装饰为显示为空的编辑器保留相应空间，独立居中占位和前后缀。

无空白的单字型、单字形段查询可使用固定 SkParagraph 的快速路径。段落和字形段使用不同取整的行距，段落取各自最大的上升部和下降部。混合字型、多段或含空白的文本沿用原生度量。RTL 混排的 `in:` 在两端有不同的标点位置。[ParagraphImpl.cpp](https://github.com/JetBrains/skia/blob/6416302ae5e66d164eb51100efb06c9eee332b99/modules/skparagraph/src/ParagraphImpl.cpp) · [Run.cpp](https://github.com/JetBrains/skia/blob/6416302ae5e66d164eb51100efb06c9eee332b99/modules/skparagraph/src/Run.cpp) · [TextLine.cpp](https://github.com/JetBrains/skia/blob/6416302ae5e66d164eb51100efb06c9eee332b99/modules/skparagraph/src/TextLine.cpp)

`search-anchor` 按[物理局部角点](../../../../tests/VisualParity/MEASUREMENTS.md#通用读数与组件专用读数)测量输入框与装饰槽。RTL 下输入框局部原点映射到右上角，文字槽可以保留正向 x 轴，不能按整个用例翻转。
`standalone.query-rtl` 初始和聚焦时的输入框均在 (104, 16)，大小为 360×56 DIP。宽顶栏的输入框为 (240, 20)，大小相同。角点、尺寸、焦点与输入会话一致时，字形栅格仍可能有差异。

两个全屏模板按固定 `Constraints.fixed(paddedInputFieldWidth, collapsedHeight)` 拉伸直接输入子项，收起锚点和独立输入保留首选宽度。全屏与停靠套件的 `static.real-*` 用例对照实际编辑器。

固定 `SearchBar(state)` 在收起 Surface 外包裹 `DisableSoftKeyboard`。Avalonia 在这个表面处理从后代冒泡的输入客户端请求，保留普通键盘编辑。独立编辑器和展开弹层有各自的输入客户端。双端探针比较的是平台请求，实际系统键盘、候选窗口和读屏器需在设备上验证。

布尔 `DockedSearchBar` 在 `TargetCommitPhase.AfterFrame` 提交 `AnimatedVisibility` 的目标。尺寸 tween 经 `PixelVectorAnimation` 在当前布局密度下取整，对应 `IntSize.VectorConverter`。

`docked-search-bar.dynamic.content` 在进入途中增高应用内容。Core 在重组时读取新高度，Avalonia 通过 [FrameCommittedContentPresenter](../../Foundation/FrameCommittedContentPresenter.cs) 在帧末提交数据。另一个 `dynamic.remeasure` 用例由已挂载子项在测量时读取新高度，直接更新尺寸目标。两者都在 209 ms 写入，分别验证首个后续帧和中断弹簧，双端尺寸已一致。在 `docked-search-results` 中，Catalog 用 `ContentTemplate` 保留视口，从 `Content` 接收筛选结果。开闭期间按帧末提交最后一批数据，空闲与首次呈现立即使用。替换已挂载控件会立即释放旧视觉对象。

### 停靠筛选与快速反向（本轮授权）

双端 `docked-search-results.filter` 与 `.reverse` 同时读取输入、视口和容器四角。
原空结果提示使用原生默认排版，视口跟随父级拉伸。现在空集合用 BodyLarge 和 MaterialTextBlock，
视口依内容靠起侧放置。256 ms 两端均为 147.5 × 56.5 DIP，有结果时仍占满行宽。
中断的尺寸弹簧按[物理像素](../../../../docs/DECISIONS.md#62-显隐尺寸的像素投影与提交本轮授权)取结束阈值，
640 ms 的 296 DIP 提前停止已消除。返回旧空结果布局可恢复原 TextBlock 并去掉 empty 样式。

两例共 40 个样本，24 个定时帧的观测值一致。十次帧间写入或紧随的关闭、重开中，原生编辑器立即显示
或移除占位文字，改变高度 1.5 DIP。Core 在下一帧重组时才更新。为保持输入、命中和编辑状态同步，
保留即时测量。两端查询及呈现行数一致。整图仍有图标与文本栅格差异，Catalog 使用 Material Symbols，
Core 试件使用 Filled.Search 与 Filled.Star 的矢量路径。未替换产品图标以迎合试件。

内联与应用栏搜索按 `SearchBarDefaults.windowInsets` 读取系统栏水平和上边距。保留已有 Token 键，非零值优先于平台默认值。

### 停靠系统栏与 IME（本轮授权）

原来的全窗口布局按桌面零边距实现。固定 Core Popup.skiko.kt 的平台宽度取完整窗口短边，再与系统栏内的可用尺寸相交。
两仓 ExpandedDockedSearchBarImpl 的提供器原样返回 collapsedBounds.topLeft，平台层随后加回物理左上边距。
有遮罩时提供器返回零，遮罩内部才执行相对 TopStart 的偏移。两种无遮罩形式共用最外层的测量、裁剪和外部命中边界。

两仓 DockedSearchBarLayoutImpl 在 Surface 外侧追加 imePadding。键盘占位参与最外层夹取，
不会改变内部最大高度的窗口基数，也不会扩大有色表面。以 225 DIP 键盘和 240 DIP 表面为例，
原逻辑只测得 240，新版与 Core 的 modifier 同为 465。弹层仅在挂载期间监听系统输入，待提交选项遇 AnimationScope 更换会在新时钟续排。
`ExpandedDockedSearchBarTests.DockedInsetsArePhysicalAndSurviveAClockReplacement` 覆盖换绑、消费及关闭。
`search-popup-clipping.insets` 对比 LTR/RTL、可见及透明遮罩、运行时开关与系统栏重设。

### 停靠搜索的键盘归属（本轮授权）

过去只提供固定可聚焦弹层。Core CanvasLayersComposeScene 与 PopupProperties 区分键盘归属、外部指针消费和返回处理。固定两仓 DockedSearchBarLayoutImpl 在内容中另设 BackHandler。保持原默认；显式关闭 IsPopupFocusable 后，ModalPresenter 退出键盘循环，允许外层对话框继续保持焦点。未消费的 Escape 仍交给最上层的停靠搜索。恢复默认值可回到原键盘归属。全屏 Dialog 不读取该停靠选项。

`popup-focus` 的普通与间隙两个双端场景分别把五次按键分给页面三次、弹层两次，再验证 Escape 收起。SearchDismissalPolicyTests 另验页面按钮穿透、强制拦截、输入框主动聚焦、外层 Dialog 和已处理的 Escape。

### 全屏安全区（本轮授权）

过去假定桌面没有系统边距，沿用了页面的消费值。固定 Core 的 BasicEdgeToEdgeDialog.skiko.kt 同时关闭 Dialog 自带的 systemBars 和 ime 避让，在独立场景中把布局交给 FullScreenSearchBarLayout。SearchBarDefaults.fullScreenWindowInsets 使用 safeDrawing，Core 的 PlatformWindowInsets 对 systemBars、displayCutout、ime 逐边取最大值。Avalonia 的 SafeAreaPadding 提供平台安全区，InputPane 补充键盘遮挡。窗口观察与停靠搜索共用，PaddingScope 单独从零开始，并处理本层声明的消费。布局只读 UnconsumedInsets。

以 full-screen-search-bar.static.parent-consumption 为依据，页面消费 (4,8,6,10)、弹层显式边距 (12,20,24,16) 时，Core 输入位置为 (12,28)，原断言 (8,20) 仅在弹层自身消费时成立。两种位置及超额消费都保留回归。动态 safe-drawing 另验键盘收起与系统栏变化。显式属性值（含零）优先级高于主题，清除后重新跟随。迁移及兼容设置见[用法](README.md)。

### 全屏返回的布局与宿主（本轮授权）

两仓 SearchBar.kt 的 FullScreenSearchBarLayout 保留第一个和最后一个 InProgress，取消进入 NotRunning，完成进入 Completed。AndroidX 的 BasicEdgeToEdgeDialog.android.kt 接入事件。Core Skiko 只创建状态，因此原实现跳过了连续分支。现在只有应用提供连续手势时才使用该分支，回退可停止转发。OverlayBackGesture 负责转换进度、计算触点纵差与锁定实际弹层。触点单位为窗口 DIP，测量时转换为物理像素。

与内联搜索共用 90% 下限、8 DIP 边距与 24 DIP 最大纵移。全屏另用锚点宽高约束终点，横移受锚点左右限制，纵移加上顶部留白后不超过锚点顶部。手势只改变目标形状和几何，两条搜索动画不被直接写入。普通与 contained 继续保留不同的表面偏移、输入和内容插值。完成后保留最后布局直到卸载。应用中途重新展开时清掉完成值，防止后续同一弹层停在预览尺寸。

[FullScreenBackLayout](../../../../tests/VisualParity/reference/src/main/kotlin/cases/FullScreenBackLayout.kt) 只用于 `dynamic.back-layout`。它向锁定制品的 PredictiveBackState 传入事件数据，并调用同一制品的 FullScreenSearchBarLayout。桌面没有真实手势输入，测试桥依赖该私有函数签名与状态 setter，升级须重新核对，调用失败直接报错。两个方向的 22 个布局样本覆盖取消、反向边缘和提交后的收起。系统派发、焦点和输入法不在该读数范围。窗口回归另含 BackRequested、禁用、重开和卸载，实机派发仍须单测。
