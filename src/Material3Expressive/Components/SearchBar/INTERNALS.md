# SearchBar 内部机制与维护说明

## 1. 上游基线与职责映射

固定版本见 [upstream-baseline.json](../../../../docs/upstream-baseline.json)：AndroidX `f3ed195f0c9ef9eafe437351d974c9ec49ecc2ea` 为逻辑依据，Core `a9e47e8aa04c95cfe572ab4297c770f3cbfb234e` 为桌面参考。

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
| `Column`、`SearchBarMinWidth`、`heightIn` | 两个内部布局 Panel | 360 首选宽度，结果最小 240、最大窗口高度 2/3，服从父级约束 |
| `DockedEnterTransition` / `DockedExitTransition` | `SearchBarMotion`、现有 `AnimatedVisibility` | 延迟 100ms；进入 600ms `(0.05,0.7,0.1,1)`，退出 300ms `(0,1,0,1)`，淡入淡出叠加底部对齐的纵向展开收缩 |
| `SearchBarDefaults` / `SearchBarTokens` / `SearchViewTokens` | `SearchBarTokenSource` | SurfaceContainerHigh、Outline、ExtraLarge；默认 tonal/shadow 均为 Level0，不误用未被默认参数采用的 Level3 |
| Core `SearchBar.skiko.kt / getWindowContainerHeight` | `DockedSearchResultsLayout` | 观察 TopLevel.ClientSize，以布局比例将窗口高度和 DIP 常量转换至像素取整 |
| Core `BackHandler.skiko.kt`、`BackNavigationEventInput` | `CollapseRequested` | 未消费的 Escape KeyDown 请求关闭 |
| `SearchBarDefaults.InputField(textFieldState, searchBarState, ...)` | `SearchBarInputField.State` | 原生文本绑定、窗口输入模式、交互 Release、长度增长观察和方向导航 |
| `SearchBarDefaults.InputField(query, expanded, ...)` | `SearchBarInputField` | 同一布尔状态重载；原生单行 TextBox、受控展开/搜索事件、收起延迟清焦 |
| `SearchBarSearch` / `SuggestionsAvailable` | 组件内部 peer 与 `SearchBarStrings.json` | 固定 Core `skikoMain/.../l10n` 的 86 个地区映射；Name / ItemStatus 投影，保留原生 IValueProvider，应用显式值优先 |

## 2. 关键机制与架构契约

新版组合由应用持有 `SearchBarState`，收起和展开控件引用同一个实例。状态保留两个 Float Animatable：展开先启动主进度再启动内容，收起顺序相反；同次操作中任一任务取消也取消另一个。`Progress` 只在公开读取时限制至 0–1，布局继续读取未裁剪的正向过冲；`CurrentValue` 使用 raw <= .02 的条件，`TargetValue` 仅在目标恰为 1 时为 Expanded。`SnapToAsync` 只改变主进度，不代写独立内容进度。默认 SlowSpatial / DefaultSpatial 由主题配置进入控件，再由状态读取；内容默认 snap。

状态从 `AnimationScope.GetRoot(topLevel)` 创建窗口 AnimationChildScope，最后一个消费者卸载时取消自身任务，重挂载保留当前值；动画启动前必须已有挂载消费者和有效规格。这个生命周期遵循仓内其他应用持有状态的接入约定，不建立脱离窗口的公共时钟。同一状态同时接入不同 TopLevel 会抛出异常。状态不依赖首个消费者的控件 Scope；移除任一单独消费者不能结束其余消费者的状态动画，回归覆盖两种挂载顺序。

`CreateWithGap` / `CreateContained` 只选择默认 motion 分支，不把主题解析时机移到工厂。实际主进度规格仍从挂载消费者模板的有效配置读取；内容 tween 保留上游固定时长和 easing。初始 Expanded 同时初始化主进度和内容至 1。

搜索顶栏先测导航与操作，再为搜索分配剩余空间；搜索实际首选宽度仍由输入决定，不因为 Row 有权重就强行填至 720 DIP。默认左右搜索 padding 为 8、上下为 4，导航 start / 操作 end 为 4。外层 Surface 是矩形；`CornerRadius` 配置内部搜索。外层颜色复用 `AnimatedState<Color>` 的 AfterFrame + Restart，按固定 animateColorAsState 在旧采样后提交并先取消旧任务；内部 scrolled 搜索颜色按上游直接切换；初次挂载显式发布动画初值，避免初始 contentOffset 已重叠时错误显示基础色。颜色与 elevation 均以 Animation 优先级贡献投影，不覆写应用配置。直接操作项绕过 presenter 的逻辑继承，沿用 AppBar 已有的低优先级样式投影，移除项、换模板和卸载释放这些样式。

`SearchBarState.expandsToFullScreen` 在全屏呈现控件接入时标记并保留，和上游一致。顶栏内部搜索在全屏收起途中隐藏，直到 CurrentValue 回到 Collapsed；导航和操作不随它隐藏。表面、输入和状态仍由现有 SearchBar / 全屏控件承担。

滚动布局测量完整栏高并设置负 limit，再按物理像素舍入 offset 减少外部高度、平移和裁剪内容；不以当前可见高度重写 limit。pre-scroll 在非反向且 offset 发生变化时消费完整 availableY；反向 post-scroll 只消费正向 availableY。吸附目标使用 decay **之前**捕获的 fraction；保留源代码的 signed delta 与绝对 consumed 比较、0.5px 截止及 1px/s 速度门槛。默认衰减在物理像素执行再转回 DIP；调用方自定义规格以公开 DIP 单位求值。`CanScroll` 在每个嵌套回调中读取，不取消已启动的吸附。上游 `searchBarScrollBehaviorModifier` 在 behavior 构造时捕获一次 draggable.enabled；本地在首次挂载时完成这项初始化，以兼容 C# 对象初始化器，之后同一实例的直接拖动不读取运行时 CanScroll。新直接按下会中断已有吸附；取消拖动对应 Core `processDragCancel` 的零速度 settle，替换 behavior 或卸载则终止相关任务。没有创建新的公共滚动协议。

展开容器复用现有 `ModalPresenter` 的焦点隔离、Tab 循环、嵌套 Popup 所有权、返回键和焦点恢复，只在组件内部增加物理位置与外部 PointerPressed 行为。Core 默认 Popup 的任意按钮外部按下会收起并消费事件；Escape 在 KeyDown 请求收起。输入在弹层创建时聚焦，窗口首次显示过早的请求只重试一次，进度更新不重新抢焦点。零布局声明的 peer 不重复导出 PopupAutomationPeer 路径，真实内容由 overlay host 导出。

仅当 CurrentValue 为 Expanded 才呈现弹层。内部关闭操作属于弹层生命周期，到 .02 阈值移除弹层并取消剩余动画，因此可能留下接近零的进度；应用直接调用的外部关闭任务仍运行至零。输入/结果模板随弹层释放，再次打开重新构造。新弹层最小 240 DIP 指整个 Surface，旧布尔容器则指结果区域；两者不能共用相同最小高度布局。上限取窗口高度 2/3，再和输入高度按 raw 进度进行整数像素插值。

带间隙变体仅在 `Progress > .1 && TargetValue == Expanded` 时让 AnimatedVisibility 进入。输入背景先绘制并按外层形状裁剪；结果背景在独立内容 alpha 之前，退出结果时背景不跟随淡出。滑动规格在组件内部将 Float 规格映射到物理像素 IntOffset；采样位置取整，速度不取整，并保留 SpringSpec 身份以复用已有反向中断机制。遮罩使用现有 MaterialInteraction / Surface 波纹；其按钮是搜索内容的祖先，指示层绘制在内容之后，颜色从声明父级继承而非搜索 Surface 的 contentColorFor。按钮自身的 Click 才关闭，子按钮的冒泡 Click 不关闭搜索；无罩时按钮仅作为布局宿主。有遮罩时主按钮 Release 关闭，无遮罩时沿用 Core Popup 外部任意按钮 Press 关闭。透明色哨兵省略遮罩，其他指定颜色（即便 alpha 为零）仍保留点击语义。有罩时严格保留 Core 的 relative offset + TopStart 定位：RTL 下会与收起锚点错位；无罩使用物理锚点坐标。该上游行为由用例保留，不擅自改成视觉对齐。

全屏复用相同的零布局声明、ModalPresenter 焦点隔离与生命周期。Core `BasicEdgeToEdgeDialog.skiko.kt` 强制关闭平台默认宽度、平台 Insets、软件键盘 Insets、平台 scrim 与平台动画；本地窗口内 overlay 沿用仓内已确认桌面呈现边界，不创建新的公共弹层框架。桌面 Escape 对应离散返回，预测返回手势未实现。

普通全屏的表面宽高/偏移使用 clamped progress，输入宽度与中心使用 raw progress，保留过冲；输入高度使用锚点高度，零/无锚点分别回退到 360×56 DIP。默认 Full 圆角从 28 DIP 插值至矩形；自定义圆角在 .5 切换至矩形，不能擅自改成连续插值。contained 表面从一开始占满客户区并按 Progress 淡入，输入以相同中心算法移动，结果按独立 ContentProgress 淡入且无分隔线。两个全屏模板把 Insets 的 padding 放在输入 clip 外面，内容按先水平/底部 padding 再纵向 Column 的顺序测量；复用 MaterialWindowInsets 的消费协议。所有动画样式值使用 Animation 优先级贡献，分离时释放。

结果与表面透明度对应 Compose 的整层 graphicsLayer；复用 Tooltip/Menu 已采用的 `RequiresFullOpacityHandling`，设置在透明度层的祖先 SearchBarPopupPresenter 上，使自定义 Skia 分隔线和重叠内容一起合成。只设置在透明度层本身会晚于 Opacity 入栈，不能满足这一语义。

固定 Core 将 LayoutCoordinates 对象写入状态；同一个 anchor 的位置/宽度改变并不使静止 popup 重新布局。本地同样只通知坐标身份首次就绪，进度、窗口尺寸或重新打开时读取最新位置；不能把这个上游行为“修好”后宣称一致。

应用拥有 `IsExpanded`，关闭请求不代写状态。输入槽保留自己的逻辑子节点和 ContentPresenter 注册；结果 ContentPresenter 位于稳定的 AnimatedVisibility 内，退出期间不替换 Content，动画完成才释放呈现。附加/分离负责窗口按键与尺寸订阅，重挂载按当前目标初始化。

窗口事件仅在 Bubble 阶段处理未消费的 Escape，视觉树最后一个已展开且可见的 DockedSearchBar 获得请求。它是组件内部的桌面接线，不建立通用返回键调度框架。上游的组合注册顺序与 Avalonia 视觉树顺序并不对任意重排严格等价；复杂多层返回栈不在这里近似实现。

布局遵循先测输入、再测剩余高度内的结果；结果又先测分隔线再测内容。输入与结果的内容对齐默认 Stretch，固定尺寸或显式对齐仍由槽内控件控制。动画状态、反向中断和作用域生命周期复用仓内 ComposeAnimation，不能用原生 IsVisible 代替 Visible。

输入字段继承现有 MaterialTextFieldBaseTheme，保留 PART_TextPresenter / PART_ScrollViewer 和原生编辑状态；不建立第二套文本引擎。两个图标复用原有 48 DIP 槽，仅加上游逻辑方向的 ±4 DIP 平移。容器透明、边线透明，默认文字与 leading 为 OnSurface，placeholder/trailing 为 OnSurfaceVariant，禁用色、选区、光标继续引用 FilledTextField Token。

清焦任务只在 IsExpanded 改变时启动，对应 `LaunchedEffect(expanded)`，用根 AnimationScope.DelayAsync 的可取消延迟。收起瞬间若交互源的焦点收集状态为 true，100ms 后调用窗口 FocusManager.Focus(null)；期间重新展开或分离取消。按上游语义，任务启动后即使焦点转向别处或交互源改变，也不额外重判原输入的 IsFocused。默认 accessibility 名称使用当前 UI Culture；展开状态映射到原生 ItemStatus 并发属性变化通知，未建立完整 Compose semantics 树。

旧布尔 `SearchBarDefaults.InputField(query, ..., expanded, interactionSource)` 的共享源直接复用 TextField 模板观察器，公开 `InteractionSource` 与 `MaterialTextField.InteractionSourceProperty` 共用属性身份。上游 `collectIsFocusedAsState` 决定清焦任务，`onFocusChanged` 决定展开请求，两者不能混为一谈。外部 Focus 不请求展开；对真实焦点开始实例发送 Unfocus 后，原生字段即使仍聚焦，收起也不启动任务。源替换不改变以 expanded 为键的任务生命周期。新版状态输入在本轮授权下接入，保留旧布尔路径；历史暂缓原因和后续处理见下节。

新版输入在非指针模式且 FocusFeedback=InsetRing 时，于 TextField 容器装饰层添加共享 InsetFocusRingPresenter；使用同一交互源和当前圆角，不增加布局空间。输入模式变化于帧末增删该独立 collector，旧 Focus 不回放；固定 Core Indication.skiko.kt 的有符号 Focus/Unfocus 计数仍保留。普通布尔输入不自动获得新版焦点环。

新版输入的 `State` 可为空；非空时以 `CurrentValue` 的 .02 阈值决定展开语义，不写回旧 `IsExpanded`。输入作为状态消费者注册，默认 motion 继续来自同一组 SearchBar Token，独立输入也能驱动状态。输入作用域拥有其发起的动画，换 State 或卸载取消这些操作，状态的其他消费者继续存活。

固定 `InputField` 的三个展开路径分别保留：指针模式原生 focus、交互源 Release，以及初始收起时启动的文本长度观察。后者以 State/输入实例为 effect key，初始展开后再收起不会补启动。换 State 在帧提交后安装 collector，同步修改的文字成为新 collector 的初值；正常文字观察使用 UI dispatcher 合并同一调用中的编辑，对照 snapshotFlow 的已应用快照，而不是每次 TextProperty 改变都展开。Release 观察在源替换时通过已有 ScheduleFrameCommit 于帧末切换，帧前旧源事件仍有效；首次挂载和模板销毁同步连接/清理，不改变原生编辑模板的源替换时机。键盘 Down 的两个事件阶段都处理，已展开时使用 Avalonia `FocusManager.TryMoveFocus(Down)`；具体二维候选搜索由原生焦点系统负责。

## 3. 已确认决定与已知差异

**本轮授权的状态输入 API**：用户明确授权新增组件 API 与必要共享能力。已有窗口 `MaterialInputMode` 和 TextField 的私有交互源已足够；增加内部 `EffectiveInteractionSource` 仅发布模板实际使用的源，输入订阅同一 Release 流，避免安装第二个编辑手势控制器。公开入口为 `SearchBarInputField { State = state }`，文字仍由原生 TextBox 的 Text/Selection/IME 管理；不新建 TextFieldState 包装。新旧源事件不回放；应用不能在 setter 后同帧向新源投递事件并假设已被新输入观察。旧布尔 API 无迁移要求，新版弹层示例移除额外按钮并共用查询绑定。Compose Input/OutputTransformation、ScrollState 与任意 Shape 不因此宣称已支持。


- **授权范围**：本次任务明确授权上游语义内新增组件及非破坏性组件 API；没有新增公共共享框架或改动既有共享决定。
- **平台边界**：停靠弹层采用可聚焦模式。任意 PopupProperties 的 focusable、平台 Insets 选项及移动端 IME Insets 仍未接入；收起表面的平台输入拦截见下文。
- **停靠窗口宽度**：普通与间隙变体在下一次重组对应帧提交宽度与定位选项。平台宽度取固定 Core `ComposeSceneLayerMeasurePolicy.preferredDialogWidth` 的窗口短边分支，与 Menu、Dialog 复用。遮罩先限宽，Box.offset 子内容仍可绘制到其外；边界外的指针按下独立于遮罩点击。Core `BasicEdgeToEdgeDialog.skiko.kt` 强制关闭平台限宽，故全屏分支不读取它。覆盖见 `search-popup-width`。13 例零执行错误。9 例 equal；普通、透明及有罩 RTL 的画面相等，四角枚举顺序不同。有罩层外按下并允许关闭时，32/64/128ms 的布局读数不同，画面在原容差内，最终收起一致。
- **停靠窗口定位**：本轮授权接入固定 Core `Popup.skiko.kt/clipPosition`，与菜单共用物理像素的逐轴钳制。固定 AndroidX/Core `ExpandedDockedSearchBarImpl` 对有色 scrim 返回零原点，此时裁剪作用于占满窗口的 Popup；内部 Box.offset 保留逻辑方向。无 scrim 时以实际面板尺寸和物理锚点钳制。覆盖见 `search-popup-clipping`。
- **未经验证**：触摸输入、复杂多弹层返回栈、屏幕阅读器遍历顺序及带间隙滑动的任意自定义 Keyframes 等规格；已双端验证的自定义规格为 tween、spring、snap 与独立内容淡入淡出。桌面单窗口 Escape、基本多容器顺序与 handled 事件有行为测试。
- **共享适配**：动画尺寸沿用 ComposeAnimation 的 DIP/double 计算，Compose 的 IntSize 中间帧可能在像素取整上不同；不将检测到的视觉差异登记为新批准的近似。

**历史暂缓依据（本轮授权修订）**：固定新版 `InputField(TextFieldState, SearchBarState)` 将键盘聚焦与展开解耦，并收集 Press.Release、文字长度增长和输入模式。原生 TextBox 的焦点在鼠标按下时改变，Core 此场景在释放时改变；Core 的新版字段即使 enabled=false 也可能通过 Release 收集器展开，而 Avalonia 禁用控件不投递该事件。直接添加 State 属性的原型在双端核验中暴露了这些差异，因此当时没有交付该 API，也未把差异登记为已接受。文字长度观察还涉及 SnapshotFlow 的提交与合并：换状态后在下一重组前增长文字，不能按每次同步 TextProperty 回调直接替代。

当时推荐维护者先决定 TextField 原生编辑边界下的共享输入事件与提交协议，再接入形如 `new SearchBarInputField { State = searchState, Text = query }` 的组件 API；否则需明确接受原生焦点/禁用投递语义。影响包含禁用字段的交互、Focus 与 Release 顺序、同一事件内多次编辑、InputTransformation/OutputTransformation，以及恢复到收起输入时是否再次展开。当时 Catalog 使用按钮打开和旧布尔输入，避免依赖待定方案。调查证据为本机 `20261104-104018-ce4abd78`：14 例执行错误 0 且重复稳定，禁用指针与紧接换状态的文字增长存在实质状态差异；该原型不计入已完成组件或正式回归数量。

2026-11-07 本轮授权据已有 TextField 私有源发布、MaterialInputMode 与 AnimationScope 提交能力修订上述暂缓决定。
新增双端 `state-search-batched` 验证同一调用增加后撤销、连续增加、换状态同帧增长；修订前的差异保留于
`state-search-batched-first`，修订后 `state-search-batched-verified` 三例的状态/焦点/文字长度读数全部相等，
空行高度差仍如实报告。原生 focus/禁用事件边界没有通过伪造交互消除；真实点击基本流已验证，
复杂 IME、变换和平台焦点先后仍不在已验证范围内。Catalog 已改用真实输入和共享 State。

**自动滚动接入（本轮授权修订）**：原先暂缓是因为 `AppBarScrollScope` / `AppBarSmoothScrollConnection` 只支持 Top/BottomAppBar，其合成状态与 Scaffold 类型约束不能直接接纳搜索栏。2026-11-09 用户明确授权 API、必要共享职责与历史决定修订，现扩展同一接入点，增加 `SearchScrollBehavior` 并由 Scaffold 的真实 TopBar 自动发现；搜索顶栏与普通顶栏互斥，底栏仍观察正文消费。不新增公共嵌套滚动框架。

固定 AndroidX/Core `EnterAlwaysSearchBarScrollBehavior` 相同。参与器保留搜索的整笔 pre 消费、reverse pre=0、reverse 向下剩余量 post 消费、普通 post 累积，以及 idle 不清空 contentOffset。普通 AppBar 的既有实际位移消费规则不迁移到搜索。搜索公开状态为 DIP，普通栏状态为物理像素，仅在连接边界换算；尺寸量化使用同一 density。搜索全高 Surface 在缩高裁剪盒内平移，主视口尺寸和位置共享合成输出；UI mirror 保留颜色动画与公开状态。

主正文沿既有 SmoothScroll 所有权处理触摸/滚轮惯性，idle 使用搜索 spring 吸附；直接拖动和显式 post-fling 仍调用固定上游的 decay→snap 流程。自定义 FlingAnimationSpec 不替换原生正文惯性，非 spring snap 不自动连接；这些是明确的接入范围，不是任意 Compose scrollable 的完整替代。新输入取消旧吸附，禁用只门控新输入，换 behavior / 模板 / 主视口和卸载释放连接。源码/行为/双端依据见 `SearchAppBarScrollConnectionTests`、`search-app-bar-scroll`；原生惯性全轨迹与真实设备仍未经双端验证。共享范围见 DECISIONS §18。

`search-scroll-final` 20 例全部稳定、零错误：4 withinTolerance、16 different。实际消费量、正文 offset、
栏与视口尺寸及显式 snap 轨迹相等；换 behavior 的立即采样仍存在重组时点差异，后续帧相等。
十个固定宽度输入保留原生子控件不接收 Compose minimum constraints 的缺口；RTL 另保留物理框相等、
局部角点顺序相反的读数差异。新增 stretch 夹具以 Measure 消费 max width 对应 Compose.fillMaxWidth，
没有把 Avalonia Stretch 对齐当成同一种测量请求。早期 stretch 夹具和原固定宽度失败产物均保留，未改容差。

本轮同时补齐搜索顶栏 windowInsetsPadding 的发布阶段：旧 Surface 的 ConsumePadding 只覆盖模板视觉后代，
直接 Action 逻辑父级绕过它。现由 AppBarWithSearch 持有现有 AppliedInsets 作用域，layout 仅读取剩余量，
输入/导航/操作继承同一并集，不再重复发布 Surface padding。用户 ConsumePadding/ConsumeInsets 顺序保持；
`TopAppBarInsetsTests` 和 `top-app-bar-insets` 中的 search 场景验证实际槽位与动态消费。
`top-app-bar-insets-final` 曾有搜索 10 例不同：栏、导航、操作项 box/size 及输入 size 相等，
输入 x 不同。进一步核对发现参考槽始终带有 Box(propagateMinConstraints=false)，本地夹具却
直接放固定宽度控件；前者按 TopStart 放内容，后者在 Stretch 槽内居中。为本地夹具补齐同一
Box 布局后，`top-app-bar-insets-box-equivalent` 全部 30 例 equal、稳定、零错误，其中搜索 10 例
包含父级消费、Insets 改变和 RTL 切换。未修改组件布局、参考端或容差，原失败采样继续保留。

**历史差异：布局后的指针重送。** 固定 Core 的 SyntheticEventSender 在布局移动后重送同时间戳的鼠标 Move；
本地场景输入没有对应协议。真实 `pointer-velocity` 对照的静止目标五种输入均相等，移动内容释放速度为
Core 约 -0.000584 / Avalonia -1250.000732 DIP/s；`search-app-bar.dynamic.drag` 的 64ms 偏移为
Core -17.1870956 / Avalonia -39.8286819 DIP。该差异未获接受，不能在 SearchBar 内重置速度或补造重复样本。
后续共享输入接入需同时验证原生捕获、点击身份和其他拖拽组件。

2026-11-30 在 `20261130-031557-5d15a8f2` 重现 64ms 的 22.64 DIP 差异。维护者确认在共享 AppBarVerticalGesture 内处理已捕获鼠标的布局更新。搜索顶栏及普通上下栏使用同一路径，见[应用栏维护说明](../AppBar/INTERNALS.md#鼠标拖动期间的布局更新)。修复后 64ms 两端均为 -17.18709564 DIP；`20261130-032524-4dcd8351` 的 11 个样本、231 项比较全部严格相同。禁用拖动及拖动中更换策略两例也全部相同。

固定 Core 将 draggable 放在 windowInsetsPadding 外层，因此可从可见的底部留白开始拖动。旧实现的首次移动在 Core 为 −19.875 DIP，本地为 0（`20261130-033555-68116f17`）。现在启用直接拖动的布局在剩余 Insets 区域也参与命中。按下留白时仅调整顶栏高度，两端 64ms 均为 −39.82868195 DIP。LTR 对照 231 项一致（`20261130-033957-ed82c638`）。RTL 的 11 帧图像和滚动值一致，仍保留镜像四角顺序差异（`20261130-034017-f63eb7bd`）。Catalog 的搜索顶栏同样可从底部留白开始拖动。

**输入验证边界。** 主键夹具现在使用与 Compose 相同的逻辑毫秒。旧 Headless 鼠标入口使用墙钟，
所以下文历史“直接拖动相等”不再代表当前结论。禁用策略行为测试明确暂停超过 40ms 后释放以隔离速度影响；
立即释放的差异保留在上述真实双端用例中。夹具依据见 [VisualParity DECISIONS](../../../../tests/VisualParity/DECISIONS.md#主键指针时间与原生路由2026-11-05)。

### 新版展开容器关闭策略（本轮授权）

固定 AndroidX/Core `ExpandedDockedSearchBarImpl` 向真实 Popup 传递 `properties`，全屏实现向
`BasicEdgeToEdgeDialog` 传递 DialogProperties。Core `BasicEdgeToEdgeDialog.skiko.kt` 保留
`dismissOnBackPress` 和 `dismissOnClickOutside`，只固定平台宽度、Insets、scrim 和原生动画。
本地原先无公开入口，总是收起；2026-11-09 按用户自主实现 API 的明确授权，为全部新版展开容器增加
`DismissOnPointerOutside`，仅为全屏及 contained 增加 `DismissOnEscape`、`DismissOnBack`，复用既有 Dialog 属性身份与命名，
不新建平台属性包装。Core 的 dismissOnBackPress 在桌面对应 Escape；Avalonia 还可收到独立
TopLevel.BackRequested，故沿已有 Dialog 适配分别配置。宿主 Back 仅由行为测试验证，不声称桌面 Core 有对应设备事件。
停靠和间隙的 `DockedSearchBarLayoutImpl` 还有独立 `BackHandler(enabled=state.isExpanded)`，
会先于 Popup 的返回处理器关闭，因此即使 PopupProperties 禁用返回仍会收起。这一事实由初版双端运行发现后核对固定源码，
本地保留独立返回行为，不为这两种容器增加无法对应上游行为的 Escape/Back 开关；首版失败产物保留。

SearchBarPopupPresenter 继续拥有模态输入、焦点和关闭时点，组件在收到原因后读取当前策略；
关闭入口仍启动 presentation lifetime 内的原动画，状态阈值与取消不变。禁用关闭不改变模态输入隔离，
不清焦、不回传外部点击，也不阻止应用直接收起。属性不必重建模板或弹层，State/模板更换及重挂仍由原生命周期清理。

有色 gap scrim 是固定 SearchBar.kt 内部 `clickable(onClick=onDismiss)`，与 Popup 边界外点击不同，
因此拆出内部 ScrimInvoked 事件，始终在真实 click 后请求收起。无罩外部区域继续在 PointerPressed 请求，
只该路径服从 DismissOnPointerOutside。不能用属性关闭内部 scrim 来推断等价支持 PopupProperties。
本次没有删除或改名 API；README/Catalog 提供关闭策略及显式返回用法。

`SearchDismissalPolicyTests` 覆盖两种全屏变体的 Escape/Back 独立策略、运行中切换、停靠/间隙的无罩与有罩点击、
下层输入隔离、模板/State/重挂。独立双端 `search-dismissal-policy` 复用真实四种组件和既有几何输入，
逐帧比较禁止、允许及运行中启用关闭后的状态、弹层生命周期与图像，不把属性值本身当行为证据。

本轮验证：新行为测试 8 项及既有相关回归共 52/52 通过，Release Parity/Catalog 与固定依赖严格校验参考端构建通过。
`search-dismissal-policy-final` 为 21 例、211 个采样、零执行错误：13 例 equal，8 例仍有间隙结果槽的退出几何差异；
全部状态属性严格相等。211 张双端图像中 190 张逐像素相等、21 张在既定容差内，无图像超差。
已检查实际全屏收起与 gap 遮罩波纹图像；隐藏结果子节点仍存在上文已记录的中间帧位移差异（例如 64ms 的 2.5 DIP），未补偿。
20 例重复及额外截图稳定；`outside.gap-scrim.enable-later` 的 Core 额外被动截图在 retry-release、80ms、128ms 变化，
Core 重复采集与 Avalonia 两项自检均稳定。首版 `search-dismissal-policy` 保留错误门控停靠返回的证据，不修改容差、采样或参考组件。

## 4. 验证入口

- `tests/Material3Expressive.Tests/DockedSearchBarTests.cs`：旧布尔容器约束、窗口变化、模板延迟创建、反向动画、卸载、Escape 与 Token。
- `SearchBarInputFieldTests.cs`：受控展开、清焦时点/取消、图标偏移、原生编辑值与本地化无障碍状态。
- `ExpandedDockedSearchBarTests.cs`：状态阈值/目标、布局、调用方取消、状态替换、模板释放、焦点恢复、嵌套菜单、handled Escape 和 UIA 单一路径。
- `SearchBarGapTests.cs`：间隙/高度上限、RTL 有罩/无罩定位、主按钮 Release 与右中键、透明色哨兵、独立内容 alpha、Token 更新、状态/模板生命周期、嵌套控件事件及外层前景色更新。
- `AppBarWithSearchTests.cs`：槽位约束、Insets/RTL、初始滚动颜色、elevation 路由、局部前景覆盖、全屏收起隐藏、滚动消费、禁用中继续吸附、直接拖动的初始 enabled 语义、状态/模板替换及清理。
- `FullScreenSearchBarTests.cs`：输入/表面独立插值、零/无锚点回退、物理 Insets/祖先消费、RTL、窗口缩放、形状切换、contained 布局/延迟淡入、反向、Escape/焦点恢复。
- `./tests/VisualParity/parity.ps1 self-test --family <suite>`：使用下表 suite。真实 Core Popup/Dialog 与 Avalonia overlay 双端捕获、重复和额外被动截图检查，图像均为真实 4× 渲染。
- Catalog：`SearchBarDemo`、`ExpandedSearchBarDemo` 的四种展开组合，以及 `SearchAppBarDemo` 的顶栏、搜索和显式滚动组合；可使用 README 中的启动参数。

固定提交下本机最终核验（2026-11-04）：

| Suite / 运行 ID | 用例 | 图像：逐像素相等 / 既定容差内 / 超差 |
| --- | --- | --- |
| `search-bar-gap` / `20261104-130615-49033dba` | 38 | 194 / 48 / 10 |
| `expanded-search-bar` / `20261104-131150-e47b2e49` | 26 | 169 / 3 / 6 |
| `full-screen-search-bar` / `20261104-131552-e39b16b2` | 32 | 248 / 15 / 6 |
| `contained-search-bar` / `20261104-132304-de2e19cd` | 32 | 259 / 3 / 7 |
| `search-app-bar` / `20261104-131513-f56388e8` | 51 | 235 / 45 / 17 |
| `search-app-bar` 直接拖动禁用两例 / `20261104-133024-34c9fabb`、`20261104-133037-70c744f1` | 2 | 24 / 0 / 0 |

以上运行执行错误均为零，重复/额外截图检查稳定；图像计数不是组件完成率。全屏与 contained 的 16 个静态图像各自全部逐像素相等，包括深浅色、RTL、Insets、小窗口、自定义尺寸/颜色和零锚点。无锚点时缺失的收起几何为 notCompared，不补造几何字段。其余不同属性包括浮点约 6e-8 尾差和 RTL 四角顺序，保留原始读数。

带间隙的 22 个静态图像中 21 个逐像素相等、1 个在既定容差内；覆盖有罩/无罩的 RTL 位置。十个图像超差覆盖移动锚点、增长结果和移除锚点后的立即样本，以及 tween / 工厂默认运动退出和中断的中间帧。既有 AnimatedVisibility 目标提交边界造成的位置误差保留在报告中；默认关闭在 1088000µs 的结果滑动相差 4.5 DIP，没有组件延迟或容差调整。遮罩 Release、波纹与 hover 层在同一外层内容色下已相等或处于既定容差内；仍有不可见的退出子节点几何与 Float 尾差，并非所有字段都相等。

普通全屏的六个图像超差分别是结果增长后的立即样本、三条 Insets/带背景裁剪用例的首次展开帧、snap 后立即创建弹层以及移除锚点的立即样本。contained 的七个超差包含同类情况、立即关闭和移除锚点样本。后续帧一致：Core 的 `onConsumedWindowInsetsChanged` 先更新 top 的读取，再经重组把 nonTopInsets 提交到 padding；本地现有消费协议同步传播。不能把立即样本换成下一帧，或在组件内加入固定 16ms 延迟。

普通停靠的六个超差包含 3 DIP 阴影轮廓，以及锚点/内容改变、snap 和移除锚点的立即采样。阴影继续复用 Surface 和 [共享阴影决定](../../../../docs/DECISIONS.md#20-本次保留阴影坐标接入差异)，没有为此放宽容差。旧布尔容器 `20261104-105722-a9ca644e` 的七个静态图像相等，进入中间帧仍存在约一帧提交差；旧输入字段 `20261104-105845-78467838` 保留原生编辑行 56 DIP 与 Core 58.5 DIP 的度量差异。

搜索顶栏的静态不透明背景、初始重叠颜色、Insets、小窗口和槽位尺寸均逐像素相等；RTL 图像相等或在既定容差内，四角几何顺序仍不同。正负 fling、吸附、直接拖动、反向布局、禁用及吸附中禁用用例的结构化值和图像全部相等。直接拖动中禁用和松手吸附中禁用的两例同样全部相等；原拖动及嵌套吸附禁用在最终实现下另以 `20261104-133051-e76e5146`、`20261104-133103-d237b3e7` 复核相等。17 个超差图像分别来自颜色反向/滚动的 6 帧、动态改宽立即样本 1 帧、透明背景 elevation 的共享阴影 2 帧，以及 contained 展开组合的收起/反向 8 帧。

contained 与顶栏组合在 1088000µs 的关闭样本中，两端主进度均为 0.500186920166，full-screen 标记为 true、请求的 search-visible 为 false，但 Core 图像仍绘制收起搜索胶囊，Avalonia 已隐藏。固定源码与实际参考字节码的可见性条件相同；持续绘制的具体提交/缓存原因尚未确定。`search-visible` 只比较当前状态表达式 / 本地 Opacity 请求值，不冒充 Core 实际图层 alpha；实际可见性由 Raster 独立验证。测量来源补充后的单例复核 `20261104-132247-f102bcef` 保留相同差异，执行错误为零且重复稳定。保留源代码条件和这些失败样本，不为匹配参考帧改写为延迟隐藏。

**共享提交边界的当前范围**：本轮依据用户扩大授权重新决定，AppBarWithSearch 的动画容器颜色已使用共享 AnimatedState 帧末提交及取消后重启，颜色反向场景所有帧采样图像相等；非帧输入时内部搜索背景即时变化的两张图像仍不同。其他属性/Insets 的提交边界与原生编辑行度量仍待解决。推荐在 ComposeAnimation、MaterialWindowInsets 和 TextField 的现有能力内调查；例如 `state.SnapToAsync(.021f)` 在非帧时刻执行后，本地立即显示而 Core 在重组时显示，或 `WindowInsets="12,20,24,16"` 的初始传播顺序不同。其共享影响需要独立验证；不在搜索组件中补帧、补 2.5 DIP 或把差异记为已接受。新版状态 InputField 的具体推荐接入及影响见第 3 节。

搜索遮罩的采集场景显式把 Avalonia 根内容色设为黑色，匹配固定 Core `LocalContentColor` 的 Black 默认；Core 参考端未改动。Avalonia Window 主题会默认注入 OnSurface，而测试中的 Core Box 不提供 Surface 的内容色；不对齐这个外层环境会把正确继承外层色的波纹误判为组件颜色差异。组件自身并未固定为黑色，行为测试验证父级 Blue/Red 的实时继承。

Windows Catalog 已实测自动聚焦、查询过滤、选择结果收起及焦点恢复、返回按钮、深色/RTL、遮罩右键不关闭和主按钮关闭；搜索顶栏演示额外验证显式上滚减少栏高及停止后吸附。输入只导出一次；触摸、屏幕阅读器遍历及移动端 IME/预测返回仍未经这些桌面测试验证。

完整控件测试通过 **2065/2065**，VisualParity 系统测试通过 **124/124**，解决方案与双端 Release 捕获端构建成功。构建仍有既有 Avalonia 资源、TextField 空引用分析等警告，未为清理警告扩大本组件改动范围。验证日志与捕获产物保存在本机 `artifacts/`；上述图像超差仍未解决，执行成功不代表所有上游行为和图像一致。

2026-11-05 输入交互源补齐：`SearchBarInputFieldTests` **13/13** 通过，Catalog 构建成功。双端 `search-bar-input` 运行 `20261105-063820-587b4028` 共 15 例，执行错误 0，全部重复稳定。新增外部 Focus、真实焦点的配对 Unfocus、延迟执行中换源三个场景，实际 focused / expanded / requests / other-focused 全部相等，包括清焦前 99ms 与 100ms 边界；既有编辑行 56 / 58.5 DIP 及插槽纵坐标差异仍存在，15 例整体状态均为 different。聚焦场景沿用原套件的结构化测量，未把不可虚拟化的原生光标时钟纳入图像通过结论；10 个静态场景仍捕获完整图像。

状态输入回归：`SearchBarInputFieldTests`；双端 `state-search-input` 比较明暗/禁用/RTL 外观与真实焦点、Down、点击、文本增长、外部源 Release/Cancel、收起及反向的状态轨迹。焦点过程沿用输入套件的无截图读数方式，原生 caret 不受动画测试时钟控制。

`state-search-input-verified` 的 22 例均无执行错误且重复稳定。除禁用且无焦点的全窗口 Down 导航外，实际展开/焦点/文本长度/进度读数全部精确一致；原生空行最小高度有 2.5 DIP 差异，共享 Roboto 夹具仍有 1.5 DIP，真实图像据实保留 different，不用固定高度迁就该测量。焦点环套件另以固定容器尺寸隔离描边目标，不改变上述自动高度用例。
`search-input-ring-verified` 的 19 例均稳定且无执行错误；6 个只读变体为 1 equal / 5 withinTolerance，覆盖焦点进出、反向、输入模式/反馈模式切换、换源及半透明自定义描边。13 个可编辑场景仍有差异：Core 根据外部 FocusInteraction 绘制 caret，本地原生 TextBox 仅在实际键盘聚焦时绘制；这些原始失败保留，未隐藏文字、遮挡 caret 或放宽容差。相关搜索输入与共享焦点环行为测试 73 项通过。

`state-search-batched-verified` 另补 3 例同次提交的文本增减、净增长和状态换源后增长，均稳定且无执行错误。
展开值、目标、进度、实际焦点和文本长度全部相等；同步增删不再误触发展开，换状态时以提交后的文本作为新 collector 基线。
这三个场景继续保留原生空行高度差异。完整 `SearchBarInputFieldTests` 当前 28 项通过。

## 2026-11-08 路径形状增量

依据本轮缺失 API 自主实施授权，SearchBar、AppBarWithSearch、DockedSearchBar、全部展开变体和
SearchBarInputField 增加 Shape；gap 的 DropdownShape 独立注册，不与主 Shape 共用属性身份。
原先仅 CornerRadius 的原因是当时尚无通用路径容器；现在复用 MaterialSurface 和本轮 TextField 的轮廓能力，
不复制边框/阴影引擎。默认圆角路径与 Token 不变，没有既有调用迁移。

固定 AndroidX/Core `FullScreenSearchBarLayout` 的 GenericShape 仅记住 density/fullScreenShape，
所以 FullScreenSearchShape 捕获首次 collapsedShape；输入仍用当前绑定。包装路径强制 NonZero，
保持 Path.addOutline 的填充规则，.5 前后直接切换轮廓，不对任意形状作近似 morph。离屏卸载释放
捕获对象订阅和动画优先级贡献，重开按新形状重新创建。显式 RoundedCornerShape(50%) 不能替代
上游 CircleShape 单例身份。默认 legacy CornerRadius 的既有行为继续保留。

输入焦点环复用 TextFieldDecoration 当前几何；visual-only 环在显式 Shape 下同步 FlowDirection，使用与背景
相同的本地路径坐标；legacy CornerRadius 保留物理角语义。装饰的标签缺口裁剪覆盖实际路径范围，
不截掉超出容器的 Generic 焦点环。非圆角输入背景不裁剪原生编辑器；容器输入槽的 clip 仍由各搜索模板负责。

原 `search-input-focus-ring` 19 例回归 `search-input-focus-ring-20261108-regression` 全部稳定、无执行错误，
仍为只读 1 equal / 5 withinTolerance，以及 13 个有上述原生 caret 差异的可编辑场景。未改变旧圆角分支的比较结论。

新增 `search-shape-20261108-final` 56 例全部稳定、无执行错误：21 equal、6 withinTolerance、29 different。
30 个展开/顶栏静态场景的图像为 29 全等、1 容差内；其中 15 个 RTL 场景的 corners 读数按 Avalonia 镜像局部轴
排列，与 Core 物理角点顺序不同，保留失败。普通 docked/full/contained 的开闭及反向 6 例全等；
4 个形状替换场景在立即修改/开闭采样存在上述提交边界差异，下一显示帧的记忆/替换/重开形状一致。
gap 开闭/反向的结果槽位置在退出阶段仍不同（如 1088ms 相差 2.5 DIP），该两例图像全等。
旧 Docked 的 6 个形状动画场景保留 AnimatedVisibility 边界差异（如 208ms 容器高 219/230 DIP）。
焦点环 6 例在容差内；RTL curve/hole 两例有 Generic 描边边缘/孔洞残留像素差异，已查看实际双端图像，
尚未解决且未接受为语义偏离。不修改采样时刻、比较规则或参考实现以消除这些失败。

随后补入 4 个 default-to-shape 场景（普通/contained，各含按需 getter 和预读 getter 对照），
产物 `search-shape-default-*-20261108` 均稳定且无执行错误，但均 different：默认 Circle 打开后替换
为切角，Core 在稳定的 32/64ms 帧更新外层路径，本地仍保留默认圆角，关闭重开后再次相同。
固定两仓源码与发布 JAR 的 `FullScreenSearchBarLayout` 字节码均只以 density/fullScreenShape 作为 remember 键；
预读默认 getter 的对照仍失败，故不能归因为该 getter 的条件调用。具体生命周期原因尚未解释，
未加入仅凭用例特判的重建规则，也不把该差异记为已接受。原失败用例和对照用例均保留；
新增行为测试只保证当前输入更新、重开捕获，不以本地断言证明运行中与 Core 一致。

## 布尔状态的原位全屏变体

固定两仓 SearchBar.kt 的布尔 SearchBar、SearchBarImpl 和 SearchBarLayout 提供此变体。本轮授权下增加 InlineSearchBar，沿用 DockedSearchBar 的受控展开、内容槽与 Escape 请求。输入、表面和结果各自定位。顶部边距随祖先消费量更新，边距四边向后代传播。默认输入胶囊半径随进度缩至零，自定义形状保持到展开完成。普通进入使用延迟 100ms 的 600ms tween，退出为延迟 100ms 的 300ms tween，中途反向从当前值立即执行 300ms 退出曲线。结果模板只在进度大于零时挂载。

Avalonia 没有 Compose 的 intrinsic 测量入口。布局先用无界宽度查询输入所需宽度，再按父级宽度查询高度，最后按插值后的区间布局；自定义输入对 intrinsic 和正常测量给出不同结果的情况尚未验证。桌面 Escape 提交离散返回。原先只接入这一分支，原因是桌面按键没有连续进度；本轮依据宿主可提供完整导航样本的授权，补齐下述受控原位返回。

双端运行 20261128-203451-47290d2a 的 4 例共 44 个采样，重复稳定，执行错误为零。LTR 三例的几何、生命周期与状态全部一致，图像在既有容差内。RTL 切角例的图像全部严格相等，corners 的局部轴顺序仍不同。30 项原位/停靠搜索栏测试通过，包括原生输入焦点、选区、祖先边距变更和结果模板释放。

## 搜索状态的重建

固定两仓 SearchBar.kt 的 Saver 保存 progress 和 contentProgress 的截断值，并用两个独立 Animatable 初始化恢复态。动画速度、原目标、窗口坐标和宿主作用域不进入快照。中途恢复时 current 按 .02 阈值推导，target 仅在初始进度严格为 1 时为 Expanded。四规格 Saver 可在恢复时重新指定淡入淡出；两规格形式使用 snap。滚动状态的 Saver 将三个数值直接交给构造器，因此缩小限位后的旧偏移也能原样重建。Avalonia 以可序列化的值记录交给应用管理页面生命周期。

双端 search-bar-restore（20261128-210629-d67c4339）在 176ms 重建状态，随后重新运行动画，四例共 44 次采样，重复稳定。普通停靠弹层开、关两例全部严格相等。带间隙弹层的两条进度、目标和当前状态相符，结果槽的独立滑入/滑出仍有位置和图像差异。例如展开后恢复的 192ms，Core 中结果顶边为 69.5 DIP，Avalonia 为 69.0963 DIP。参考端直接调用固定库的 SearchBarState.Saver。

固定 Core 的 PopupProperties.consumePointerInputOutside 作用于实际弹层边界。普通和透明间隙变体使用内容边界，有色遮罩使用其限宽后的边界。允许穿透时，窗口隧道路由观察外部按下并向活动弹层请求关闭，原始事件仍继续交给命中的下层控件。带色遮罩保留自己的点击处理。在弹层已打开时切换该属性会立即更新命中区域。

双端 `search-popup-pointer-stretched` 16 例共 144 个采样。两端真实底层按钮的按下、释放、点击次数及搜索状态全部一致。8 例精确相等，其余 8 例为间隙弹层退出期间的结果位置与角点差异。全宽有色遮罩的一例在 Core 重复截图中出现像素变化。另有 `search-popup-wheel` 4 例、24 个采样，3 例精确、1 例在既有容差内，底层滚轮计数与开闭状态全部相等。

### 原位全屏的连续返回

固定两仓的布尔 SearchBar 共享一个展开 Animatable。手势直接写入 1 − cubic(.1,.1,0,1)(progress)；取消时以无延迟退出曲线回到 1。完成发出 CollapseRequested，保留最后的进度与触点；应用接受收起时，用当前值 / 释放值衰减偏移。默认起始尺寸与窗口的 90% 尺寸插值，位移使用物理返回边、8dp 留白、触点纵差和 24dp 上限。结果槽仍在进度归零时卸载。独立的状态对象式全屏弹窗使用 Core Skiko 的 BasicEdgeToEdgeDialog，它只创建预测状态而没有连接连续分发。

`inline-search-back` 的 4 例、44 个采样均稳定，无执行错误。取消与应用保留展开两例全等。两种提交方向的 128ms 样本在结果区出现最大 2/255 色阶差，超过既有区域阈值；RTL 下轴对齐外框和尺寸相同，四角的枚举起点、方向不同，这也出现在初始帧。保留实际读数。移动系统真实手势尚未验证。

### 查询状态与两个输入入口

此前将文本留给 TextBox 的理由是仓内缺少可共享的编辑事务。依据本轮新增 API 与职责调整授权，现由搜索输入复用 StateTextField；原有展开 State 和布尔展开入口仍可使用。固定两仓 SearchBar.kt 的两个 TextFieldState 重载同时接收编辑状态与输入转换。状态对象式重载的长度收集器以 searchBarState、textFieldState 两者为键，因此单独替换编辑状态也会在下一帧提交重启观察。应用可用同一个模型跨输入传递 UTF-16 定向选区，自动化保留搜索名称和建议提示，同时遵循新字段的输入转换。

shared-search-query 的两种重载各 13 次采样，查询、镜像选区、展开目标和 Enter 提交值均一致。两种呈现均有原生文字、插入符或装饰的图像差异。StateTextFieldTests 检查独立替换编辑模型和过滤自动化输入；state-search-batched 的原有差异继续保留。

状态式 SearchBarDefaults.InputField 的 lineLimits 默认为 SingleLine。Avalonia 的搜索控件沿用 StateTextField 的显示转换与 UTF-16 编辑状态，在多行时把 Enter 交给编辑器，单行时走搜索提交。换行转换的重建条件见 TextField/INTERNALS.md。

### 输入装饰、平台输入与停靠动画

固定 AndroidX 的 `SearchBarDefaults.InputField` 把编辑样式传给 BasicTextField。`TextFieldImpl.kt` 的 Decoration 为占位文字、前缀和后缀提供 BodyLarge，前后缀颜色取自 FilledTextField。搜索主题在各槽提供同一角色，支持自定义槽内容。`search-anchor` 使用共享 Roboto，比较实际文字和原生会话。30 sp 查询样式下，两个实现的三个装饰槽均为 16 sp；浅色前后缀为 #49454F，深色禁用为 #61CAC4D0。

固定 Core 的 `TextFieldTextLayoutModifier` 用第一行的 `getLineBottom(0)` 更新单行视口。`SkikoParagraphBuilder.emptyLineMetrics` 对空段落使用字母基线和原始字体下降部，并把指定行高与字号之差的一半分给下降部。这个物理像素行底有时超出文字段落。搜索装饰布局为显示为空的编辑器保留这段空间，占位文字和前后缀仍独立测量、居中。使用实际解析到的字型，未提供字体数据或带 MVAR 的可变字体保留原生测量。4× 时普通空查询由 56 调为 57.5 DIP，30/36 sp 空查询由 68 调为 71 DIP，与参考一致。Roboto 16/24 sp 在 1、1.25、1.5、2 和 4× 的空行行底分别为 25、32、38、51 和 102 物理像素。

在 248 和 480 DIP 宽的装饰场景中，占位文字和前后缀的场景边框均吻合。普通 RTL `Material` 的差异限于字形像素以及镜像导致的局部角点次序。单字型、单字形段且没有空白的查询按固定 SkParagraph 的快速路径计算。参考行的行距来自已取整的固有行高，字形段的行距来自未取整的固有行高。段落取两组上升部和下降部各自的最大值，固定 Core 用段落基线加字形段下降部向下取整得到编辑区行底。30/36 sp 的 Roboto 在 4× 下段落高 144 px，数字查询行底为 143 px；加上下内边距后，两端均为 67.75 DIP。回退字型、多字形段和包含空白的文本保留原生度量。该算法对应锁定的 Skiko 0.152.0-alpha02 所用 [SkParagraph::breakShapedTextIntoLines](https://github.com/JetBrains/skia/blob/m152-2ca5fe6a81/modules/skparagraph/src/ParagraphImpl.cpp)、[Run::calculateMetrics](https://github.com/JetBrains/skia/blob/m152-2ca5fe6a81/modules/skparagraph/src/Run.cpp) 和 [TextLine::getMetrics](https://github.com/JetBrains/skia/blob/m152-2ca5fe6a81/modules/skparagraph/src/TextLine.cpp)。

4× 收起占位文字的 1,429 个严格不同像素中，1,425 个至少有一端是抗锯齿过渡色。在横纵各 ±2 px 的整数平移中，原位置的 RGB 绝对误差最小。RTL 原生 TextBlock 将应用提供的 `in:` 同列为一个 LTR 字形段；参考将尾部冒号显示在该段左侧。图像对照保留这些差异。

固定 `SearchBar.kt` 的全屏布局以 `Constraints.fixed(paddedInputFieldWidth, collapsedHeight)` 测量编辑器。两个全屏模板中的直接搜索输入子项按这个槽拉伸。420 DIP 宽窗口中的普通、Contained 输入宽分别为 420 和 404 DIP，840 DIP 窗口中分别为 840 和 824 DIP。收起锚点和独立输入仍使用自身的首选宽度。可通过 `full-screen-search-bar`、`contained-search-bar` 和 `expanded-search-bar` 的 `static.real-*` 用例对照实际编辑器。

固定 `SearchBar(state)` 在收起 Surface 外包裹 `DisableSoftKeyboard`。Avalonia 在这个表面处理从后代冒泡的输入客户端请求，保留普通键盘编辑。独立编辑器和展开弹层有各自的输入客户端。双端探针比较的是平台请求，实际系统键盘、候选窗口和读屏器需在设备上验证。

布尔 `DockedSearchBar` 的 `AnimatedVisibility` 通过 `TargetCommitPhase.AfterFrame` 提交展开目标。进入和退出的尺寸 tween 通过 `PixelVectorAnimation` 对应固定 Core 的 `IntSize.VectorConverter`，按当前布局密度在采样时取整。4× 下正常开闭的两个原始 0.25 DIP 差异可重复；现在 208、320、944 和 1152 ms 双端分别为 219、266、71.25 和 56 DIP。16 个开闭样本几何相同，15 张图严格相同，1 张在既有容差内；17 个中途反向样本全部严格相同。

`docked-search-bar.dynamic.content` 在 209 ms 扩大正在进入的结果内容。Core 的应用槽在重组时读取新高度，Avalonia 应用槽在布局时读取。240 ms 时栏高分别为 258.75 和 302.5 DIP。`dynamic.remeasure` 保留同一个搜索组件、输入和帧时钟，仅将 Core 应用槽的高度读取移到测量阶段，产生的高度为 302.25 和 302.5 DIP。逐帧检查后，此模式只在 240、272、304 ms 各差一个物理像素（中断后使用公共过渡的 spring）。原始重组路径以及宿主卸载、重挂的即时样本继续单独报告。双端入口为 `search-anchor`、`docked-search-bar` 及各展开变体套件。

`docked-search-results` 直接挂载 Catalog 的 Docked 搜索栏，保留 XAML、查询处理器和可选择的真实建议行。固定 AndroidX 的布尔 DockedSearchBar 在 AnimatedVisibility 的 Column 中调用应用 content；固定样例 SampleSearchResults 的 Column 在组合阶段创建 ListItem。双端用同一组组件名，根据查询组合或发布建议、显示无匹配提示，并在进入、退出及反向时按相同帧序更新。原 Catalog 直接改写已挂载的 StackPanel，使 1 → 9 行提前可见，240 ms 栏高 304 DIP，Core 为 260.25 DIP。

Catalog 通过 ContentTemplate 保留滚动视口，把每次筛选结果赋给 Content。开闭期间 DockedSearchResultsPresenter 在帧采样结束后提交最后一批结果；空闲和首次呈现时立即使用当前数据。应用直接替换已挂载的 Control 时立即释放旧视觉对象，在同一帧边界提交新尺寸。已挂载子项单纯请求重新测量时继续遵循布局时序。在 4× 下，过滤场景 240 ms 为 Core 260.25、Avalonia 260.5 DIP；结果行数的变化和最终稳定高度一致。中断后的公共 spring 仍有亚 DIP 尺寸差异，原生编辑器也会在帧间立即反映查询的空与非空。
