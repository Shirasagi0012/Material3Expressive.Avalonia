# TimePicker / TimeInput / TimeScroll 实现说明

使用方式见 [README](README.md)。

## 固定上游与本地入口

基线为 AndroidX `919e948eaa351c590e7e6fc89d4014fad7a6e78c` 的 `TimePicker.kt`，
与 Compose Multiplatform Core `81dc27113bb08670ce8db88a70bdb2bff2328c06` 的同名文件一致。
身份见 [upstream-baseline.json](../../../../docs/upstream-baseline.json)。

| 上游 | 本地 |
| --- | --- |
| `TimePicker`、钟面、`AnalogTimePickerState` | [TimePicker.cs](TimePicker.cs)、[ClockFace.cs](ClockFace.cs) |
| `TimeInput`、`TimeInputTransformation`、小时/分钟合法性 | [TimeInput.cs](TimeInput.cs)、[TimeEntryController.Input.cs](TimeEntryController.Input.cs)、[TimePickerState.cs](TimePickerState.cs) |
| `TimeScroll` | [TimeScroll.cs](TimeScroll.cs)、[TimeEntryController.Scroll.cs](TimeEntryController.Scroll.cs)，直接组合共享 `ScrollField` |
| `ScrollField.kt` / `ScrollFieldDefaults.Item` | [ScrollField](../ScrollField/ScrollField.cs) / [ScrollFieldNumber](../ScrollField/ScrollFieldNumber.cs)，分页、输入和数字动画 |
| `TimePickerTokens`、`TimeInputTokens` | [TimePickerTokenSource.cs](TimePickerTokenSource.cs)、[TimeInputTokenSource.cs](TimeInputTokenSource.cs) |
| 布局、变体、当前字段 | [TimePickerOptions.cs](TimePickerOptions.cs) |
| `SideControlColumn` / `SideControlItem` | [TimeSideControlLayout.cs](TimeSideControlLayout.cs)、`MaterialTimePeriodTheme.side-control` |

三个控件各自持有 [TimeEntryController](TimeEntryController.cs)。直接绑定 `SelectedTime` 交换整分有效时间，可选的 [TimePickerState](TimePickerState.cs) 另存输入分量、时制和选择。控件弱订阅共享状态，换源时解除旧订阅。应用通过控件更新有效时间时，只写实际变化的分量，未变分量保留草稿和选区。
直接绑定与共享状态使用同一组绝对小时和分钟校验。时段换算在校验之前，键盘连续输入时的焦点切换单独判断显示小时。每个字段的原始数字文本和选区由本地 InputDraft 保留，不能从共享数值反推。
时间输入字段在派生 TextField 主题中设置 `MaterialText.Style`：Standard 使用 TimeInput 的 DisplayMedium，Vibrant 使用 DisplayLarge，并由原生继承传给 TextPresenter，以派生主题覆盖基础 TextField 的 BodyLarge 角色。
字段的 `HorizontalContentAlignment` 使用 `Stretch`，由 `TextAlignment.Center` 在完整编辑视口内居中文字。若把窄 TextPresenter 本身设为 `Center`，SmoothScroll 12.0.0 的合成平移会抵消其布局居中位移，出现布局坐标居中但实际数字靠左的情况；回归检查同时读取实际渲染像素。
`IsInputValid` 供宿主控制确认动作。即使小时草稿无效，时段按钮也保留焦点、选中外观和自动化入口；回调只在小时有效且时段改变时写值。

程序构造的字段、时段和间距通过组件局部动态绑定消费尺寸 Token；使用既有 TokenBindingConverter 解析引用链，资源变化原位更新布局，不重建输入字段。纵向时段高度仍跟随字段高度，时段按钮扣除的间距与容器 Spacing 使用同一 Token。钟面标签、中心和手柄尺寸可配置，半径、命中区域及 256 归一化基准保留原算法。

共享状态的钟面按 `LaunchedEffect(hour, minute)` 在外部时间修改的下一帧同步有效分量。滚轮初次呈现时发布两个选中项。保存格式和恢复范围见 [TimePickerState.cs](TimePickerState.cs)，`time-picker-state` 在重建前后检查编辑文本及共享值。

## 钟面与滚动

本轮授权用 UIA 的 Group 与 ISelectionProvider 表达固定两端 `TimePicker.kt` 的
`ClockFace.selectableGroup()`。原表盘只有固定英文名称、数字单独实现 SelectionItem，
辅助技术无法取得所属组。现在直接复用已提交的当前刻度，交叉淡出页面不再作为第二组数字发布。
选中仍按动画指针位置读取，经过刻度间隙时允许暂时没有选中项。组名复用原生语言的小时或分钟选择描述，
显式覆盖优先。`Is24Hour` 触发 `TimeEntryController.Build` 时同时重建时段控件和表盘，
旧组清空。验证见 `DialGroupFollowsCommittedLabelsAndReportsOnlyItsCurrentSelector`。

绘制角度以 3 点为 0，顺时针增加；初始 12 点为 -π/2。24 小时根据触点是否落在内圈决定加 12。
`ClockFace.Pointer.cs` 直接保留 `ClockDialNode` 的 down 坐标、累积位移与扣除 slop 后的拖动增量。
Core 鼠标 slop 为 0.125dp，触摸为 18dp；计算在物理像素 Float 坐标中进行。
点击按 5 分钟取整，拖动按 1 分钟写回时间，同时保留连续手柄角度。允许自动切换时，点击小时完成旋转后再延迟 100ms 切到分钟，拖动在 release 时切换字段。拖动结束以 PreventUserInput 收拢。release 不额外读取一个拖动坐标，捕获丢失不收拢或自动切换。
24 小时切换内外圈与旋转的调用顺序分别沿用 tap 和 drag 的上游顺序；低优先级旋转被拒绝时不先写离散时间。

### 表盘输入模式（本轮授权）

固定两仓 `TimePickerImpl` 在组合时把输入模式和辅助技术状态转换为 `autoSwitchToMinute`。点击和拖动结束使用最后更新的 `ClockDialNode`。此前在松开时直接读取窗口输入模式。如果从键盘模式在 33ms 按下、35ms 松开，接着点击六点钟的位置，本地会误选为 3:30 或 4:30，固定 Core 的两条路径都得到 6:00。

`ClockFace` 只在挂载期间监听窗口模式，按帧取末值。自动切换条件改变时重新测量表盘，与 Core 的布局感知节点一致。参考端 48ms 的待测量节点确为 ClockDialNode。布局后静止鼠标的悬停由[共享控制器](../../../../docs/DECISIONS.md#首次鼠标按下的悬停顺序本轮授权)复查，时段按钮不计时。宿主的 `TouchExplorationEnabled` 继续即时限制新手势，已开始的旋转沿用捕获值。回退可撤销输入模式订阅，在手势结束时直接读窗口模式，会重新引入上述误选。见 `time-picker-pointer.dynamic.quick-tap.12h` 和 `quick-drag.12h`。

旧集成测试在窗口显示后立即按下并松开，仍按首个输入模式帧已提交来等待自动切换。保留这条 24 小时制路径，验证它完成旋转后没有延迟任务。另在按下后提交一帧，单独推进普通计时器，验证 99 ms 仍为小时、100 ms 进入分钟，切换期间拒绝按键，切换后可确认 55 分。卸载分别覆盖首帧前与延迟已开始的情况。见 `DateTimeEntryTests.Dial_TapAdvancesToMinute` 及 `Dial_DetachCancelsPendingAdvanceToMinute`。

### 时间输入的自动化替换（本轮授权）

原生 TextBox 保留平台撤销和读值事件。Avalonia 12.1.5 的 TextBoxAutomationPeer.SetValue 直接赋 Text，既能改写禁用或只读字段，也保留旧光标。CoreTextFieldSemanticsModifier.handleTextUpdateFromSemantics 在可编辑时提交整串文字并将选区收至串尾。两份固定 TimePicker.kt 均由 timeInputOnChange 先解析完整提案，三字符且光标在 1 时使用首位，最后才缩短显示。MaxTextLength 只供辅助技术读取。

TimeEditor 仅重接 `IValueProvider.SetValue`。与键盘提交共用 TryParseProposal，在触发原生 TextChanging 之前拒绝错误整串。否则 100 会先对外发布，短字串还会挤动光标，换行也可能被提前截断。`TextBox.MaxLength` 保持 0。自动化调用请用 `ControlAutomationPeer.CreatePeerForElement(editor)!.GetProvider<IValueProvider>()`。直接调用具体基类的非虚 SetValue 和设置 Text 一样仍是应用写入。需要回退旧入口时还原编辑器类型即可，原有直接赋值对照保留。

### 表盘输入和显示提交（本轮授权）

按固定两端 `TimePicker.kt/AnalogTimePickerState.rotateTo`，拖动直接 `snapTo`，点击调用弹簧
`animateTo`，`ClockText` 的按键和无障碍动作调用 `animateTo(SnapSpec)`。原先把最后一种也当作
同步跳转。固定 Core 的 `time-picker-pointer.dynamic.invoke` 在 33 ms 调用后小时已是 3，
数字还是 00，指针仍指向 12，48 ms 才显示 03 并选中刻度 3。拖动到 3 时的 49 ms 采样则只有数字稍后更新。
现在复用 `Animatable<float>` 的首帧和取消语义，在表盘子作用域按帧提交数值文字，读取最新值，
程序改值和输入模式仍直接显示。自动化字段描述随时间同步，刻度选中信息按实际指针位置发布。
旧测试把 Invoke 和指针到达合并为一个断言，现分别检查旧刻度、新刻度与首帧。需要回退时，
将键盘和辅助技术路径换回 `SnapToAsync` 并在更新字段描述时同时呈现数字。

本轮授权按[挂载生命周期](../../../../docs/DECISIONS.md#77-随视觉挂载存活的动画本轮授权)管理表盘工作。
原先重建作用域时从保留的角度重新启动，虽能到达目标，下一帧却落后于未中断的表盘。
`AnimationScope.CreateAttachment` 在表盘仍挂载时保留动画、角度订阅、字段提交和自动切换分钟的等待。
分离视觉树立即取消工作，重新附着从当前选中时间建立角度状态。交叉淡入淡出由 Crossfade 自己恢复。
回归覆盖字段提交前和旋转中显式结束祖先作用域，与同一时钟的另一只表盘对照中间角度。
如需回退，可恢复 `ScopeChanged` 重绑并按当前目标重新启动。

`ClockFace.Keyboard.cs` 对照 `ClockText` / `ClockFace`：选择器激活后，只有当前钟面的标签可聚焦，
初始焦点在选中刻度；方向键按外圈、内圈的顺序循环，仅移动焦点。Enter/Space KeyUp 用 SnapSpec 语义确认，
不触发自动切到分钟。Avalonia 选择器在 KeyDown 激活并转移焦点；新刻度不消费该次 KeyUp 作为第二次激活，
仅配对钟面自身收到的 KeyDown/KeyUp，避免抢先 Snap 并取消字段切换。Tab/Shift+Tab 交回选择器、时段按钮或后续控件，离开后钟面标签退出 Tab 序列。
外部时间改变时，已激活钟面的焦点跟随新的选中刻度。本轮授权依照固定 Core 的 ClockText 修正反馈。它只有 focusable 和 indication，指针由 ClockDialNode 持有。
原先原生按钮会同时启动悬停和键盘按压层。刻度现在通过 MaterialInteraction 的内部 ObservedInput 只监听焦点，
拖柄仍监听悬停和焦点，外部源发送的 Press 等事件仍正常显示。若自定义控件需要完整按钮反馈，保留控制器默认值。
字段的选中色跟随已提交的表盘，原生 IsSelected 和 UIA 仍可在赋值后立即读取。依赖旧事件帧颜色的应用请读取 Selection 或等待布局。
若回退呈现时序，恢复在更新 IsSelected 时设置 selected 样式。模板复用现有 MaterialSurface 圆形状态层，
不再继承原生日期按钮的矩形 focus-visible 描边；ClockText 的 ripple 半径是 MinimumInteractiveSize / 2。

**字段的焦点与按压（本轮授权）** 原来复用原生日期时间按钮时，同时继承了 2 DIP 焦点描边和空的状态层画笔。
固定两端 `TimePicker.kt/TimeSelector` 仅对选中的 Vibrant 字段指定边框。内层 Text 单设颜色，
外层 Surface 的波纹仍按容器色取内容色，Vibrant 的紫色字和表面反馈色可以不同。时间主题在模板内复用
`ContentColorFor`，覆盖焦点描边后再应用 Vibrant 选中样式。回退时移除两条字段样式即可恢复原生表现。
`ClockKeyboardTests.SelectorFocusUsesSurfaceContentColorAndOnlyVibrantSelectionHasABorder`
验证资源更新和选择提交前后的真实画笔、描边。原生日期时间选择器的共享主题保持不变。

角度动画接入已有 `MutatorMutex`：程序/字段切换动画是 PreventUserInput，指针、键盘和辅助技术确认是 UserInput，
低优先级确认在动画期间被拒绝，不排队。

`ClockFace.Labels.cs` 由 `Crossfade.TargetContent` 提交表盘，使用 DefaultEffects 的 Float 进度。指针旋转使用 DefaultSpatial。
本轮授权移除单独的父 Transition 和取消循环。旧逻辑延后动画却提前更改节点，反向选择小时的事件当帧出现 48 个标签，固定 Core 仍为 24 个。
指针和程序写入 Selection 后，AfterFrame 提交才刷新两屏。旧屏保留原数字，两屏都按已提交的字段决定内圈是否存在，内圈数字始终是 12–23。
**键盘聚焦（本轮授权复核）** 旧实现为满足原生 Focus 需要已挂载目标，键盘临时切换为立即提交，导致淡入早一帧。
固定 Core 的 `ClockText` 从活动屏的 `LaunchedEffect` 请求焦点。双端的 `activate-minute-input`
在输入后、下一帧前采样，参考端未进入刻度，12 小时制只挂载了 12 个标签。本地原先已聚焦且挂载了 24 个。
现在所有输入都用 AfterFrame。帧提交后等新刻度完成布局，再核对请求字段和焦点归属，用户在此期间移开焦点时
不进行转交。卸载时撤销请求。回退时可恢复键盘直接激活与 BeforeFrame，代价是提前切换画面。
文字采用统一未选中色，`ClockFace.Drawing.cs` 以 Skia 的 Clear → 内容 → Xor → 线/中心 → DstOver 绘制手柄和被覆盖文字，
不再给整个离散刻度套选中前景色。自动化 `ISelectionItemProvider` 的 selected 根据标签矩形是否包含即时 selectorPos 更新，
与键盘使用的最近离散刻度分开。标签的辅助技术 Invoke 与键盘激活复用 tap 逻辑，使用瞬时角度确认。

自动切换同时检查既有窗口 `MaterialInputMode` 与宿主提供的 `TouchExplorationEnabled`，沿用 FloatingToolbar 的宿主状态入口约定。
本轮授权按[桌面无按键触摸](../../../../docs/DECISIONS.md#桌面单指触摸的焦点和输入模式本轮授权)保留窗口原有模式。
首个手指按下不再误触发模式切换。用 `DesktopTouchOnTheDialInheritsTheLastButtonInputMode`
分别检查直接触摸和鼠标点击后的触摸。回退时恢复窗口级指针过滤规则，避免在表盘复制平台判定。
固定 Core 的 `AccessibilityServiceStateProvider.skiko.kt` 始终返回 false，因此真实桌面辅助技术状态未能由参考端验证；
本地禁用自动切换路径有行为测试，不宣称已经完成系统服务探测。

固定两端 `TimePicker.kt` 的 `TimeSelector` 与 `TimePickerTextField` 均读取 `TimePickerShapes.timeFieldShape`。
`TimePicker` 和 `TimeInput` 的 `TimeFieldShape` 对应此参数，编辑器绑定到 MaterialTextField.Shape；
显示字段的原生按钮模板把 MaterialButton.Shape 传给同一 MaterialSurface 的背景、描边与裁剪。替换形状保留草稿、焦点和选择。
本地也允许在 Standard 变体单独覆盖形状。固定源码的新版 AM/PM 按钮使用自身三态形状，TimeScroll 的 ScrollField 使用自身背景形状。
`time-field-shape` 检查切角、百分比圆角和恢复默认形状时的外框、时间与完整截图。

Standard 字段使用 `TimeSelectorContainerWidth`（96dp），不消费虽然存在于 Token 表中的 114dp 24h Token。
Vibrant 使用宿主竖向且 24 小时的 132dp 分支，否则 100dp；这是 `defaultTimePickerLayoutType()` 的窗口方向，
与用户显式选择的钟面 Layout 分开。宿主方向改变时重建相关布局，其他尺寸 Token 变化仍原位更新。
Vibrant 钟面、输入及滚轮默认没有外围留白。钟面竖向间隔为 12 DIP，底部没有额外留白。
横向 Vibrant 使用固定 ClockDialContainerSize，时段栏高 40 DIP。

`TimeScroll` 的小时列在 12 小时模式是 1 到 12 且循环，24 小时模式是 0 到 23。分钟列是 0 到 59。
12 小时的 12 写回 0 或 12，取决于当前是 AM 还是 PM。

本轮授权保留时制变更时按当前时间重建滚轮。`time-picker-side-control.dynamic.scroll.clock-format.fixed` 在 64ms 同时读取绑定时间和两个被选中页的实际文字。固定 Core 的 02:30 切到 24 小时后，小时仍为 2，选中文字却是 01:30。两仓的 `rememberScrollFieldState` 重建外层对象时复用了 `rememberPagerState` 的页码，`LaunchedEffect(state.hour)` 的键没有改变。这里若照搬会把第二个选项解释为凌晨 1 点。保留原始对照，本地新页为 02。同一输入侧栏用例同时观察选中编辑器的首行高度与基线。固定 Core 的 VisibleModifier 会测量未激活的输入框，只读取已放置的一个。
`TimeScroll` 直接组合 `ScrollField`，由同一字段提供有限循环页、触摸、速度估算、吸附、键盘、滚轮和自动化范围。
AndroidX 与固定 Core 的 TimeScrollImpl 四个 LaunchedEffect 顺序相同；本地时间绑定通过帧提交连接：
选中页写回时间，小时变化无条件请求默认优先级定位，分钟变化只在值不同且未滚动时定位。
拖动拒绝低优先级定位；小时程序定位会终止可中断的惯性，分钟惯性仍继续。程序定位到当前时间不安排冗余回写。
12 小时字段选项 0..11 映射显示 1..12；写回时 `(option + 1) % 12` 再加当前时段。
数字列始终 LTR，外层时段沿用容器方向。字段名称与目标页的本地化小时/分钟后缀通过既有自动化接口提供。
同帧回到原选项会撤销中途排队的写入。每列独立取消前一次定位，包括等待首次放置的请求。
卸载、换状态和重建同样取消待提交的同步。重新挂载对应 `rememberScrollFieldState` 的初始选项，
从当前时间计算，旧页面不能覆盖共享状态。

可见页面的字号与颜色分别由 `ScrollFieldNumber` 的两条 AfterFrame AnimatedState 管理。
固定 `PagerState.scrollToPage` 会强制重测。若本帧采样使选中数字的动画进度变化，定位可在同一帧提交新目标，
旧数字先完成本批采样。首次采样进度未变、正在滚动或有待回写选项时沿用原帧末流程。
`time-scroll.dynamic.reverse` 与 `reverse-both` 分别验证单列和两列同时反向。过渡期字重保留
[离散角色切换](../ScrollField/INTERNALS.md#3-已确认决定与已知差异)。

迁移：公开 `SelectedTime`、`Is24Hour`、尺寸 Token 和具名 `PART_HourScroll` / `PART_MinuteScroll` 保留。
内部模板的 `TimeScrollPanel`、`DateTimePickerPanel.time-scroll > ListBoxItem` 与 `.time-scroll-surface` 已移除；
自定义模板用 `ScrollField.time-scroll` 设置容器属性，数字用 ScrollFieldNumber 的 Typography/颜色资源；
不要再通过原生面板 Offset 或 ListBoxItem.Tag 控制所选时间。样式中依赖这些内部节点的扩展需要同步迁移。

普通页高消费 `Comp.TimeScroll.ItemHeight`（52 DIP），侧栏页高消费 `Comp.TimeScroll.ItemWithToggleHeight`（60 DIP）。
两者的可视字段分别高 120、136 DIP，保持相邻项露出的高度相同。容器消费 SurfaceContainerLowest / Large，选中与未选中色分别为 OnSurface / Outline。

`TimePickerTextField` 保留编辑器实例与草稿，只显示当前字段；另一字段使用 TimeSelector 按钮。选择变更在视觉树附着后请求焦点，分离后的延迟请求不再抢占焦点。
输入路径对应 `TimeInputTransformation`。空值按时段重置，非数字先拒绝。原有两位且无选区时插入单个数字，
按新光标位置只保留插入的数字。其余超长输入恢复原文和选区。保留前导零和超范围草稿。
按原选区长度判断是否有插入，删除一位不会触发 12 小时制单数字自动推进。外部更新时间只重置实际变化的分量，
格式化结果相同则保留选区。
Kotlin/JVM 接受的 Unicode 十进制数字先按数字值解析，编辑器仍保留原文；由数值生成的选择器文本按 JVM NumberFormat 至少显示两位数字，符号另计。
小时末尾数字键沿用 `shouldSwitchFocusToMinute`；触摸探索只抑制输入值变化触发的自动推进，不拦截显式选择、Enter 或该末尾数字键分支。
`SupportingText` 按 Standard / Vibrant 与合法性显示，保留 7dp 上间距和至少两行；有效提示排除内容自动化，错误为 polite live region。
24 小时错误文案补入现有本地化表，逐语言取自固定 Core 提交；不改既有翻译。原生 TextBox 继续处理 IME、撤销栈和光标闪烁。

固定 `TimeInputImpl` 用 `rememberTextFieldState` 保留编辑器，`TimePickerTextField` 的焦点请求以 selection 为键。
在原控件或同一份共享状态上切换时制时，只增删时段按钮，按现有绝对小时重新校验，不重置数字、选区、焦点和描边动画。
未选中的选择器按新时制显示。替换整个 `State` 仍会重建编辑器，旧框的延迟事件和选区变化、已移除的时段按钮都不能回写新状态。

Avalonia 的 `TextChanging` 同步记录编辑时的时制和时段，`TextChanged` 则在光标定位后处理最终文本。
按编辑时的规则提交和判断自动推进，按当前规则显示错误。清空后重新输入相同数字仍算一次编辑，程序同步文本不触发提交。
Vibrant 轮廓的未聚焦色对应 `defaultVibrantTimeInputColors` 的 `Color.Transparent`（#00000000）。
透明端点的 RGB 参与颜色插值，Avalonia 命名的 Transparent（#00FFFFFF）会使中间帧变亮。
光标画笔按上游保留 Primary 色（包括错误态）及上下各 10% 的透明区，动态跟随消费位置的颜色资源；原生文本布局和闪烁时钟没有替换。

光标画笔按上游保留 Primary 色（包括错误态）及上下各 10% 的透明区，动态跟随消费位置的颜色资源；光标颜色和形状随 Material 的行框绘制。

本轮授权按两仓 `TimeInputImpl` 共享的居中 LocalTextStyle 统一编辑框和选择器。此前只有布局容器居中，文字仍从行首起画。4 倍下活动数字的原生基线为 52.88086 DIP，参考及修复后均为 51.95557。构造时用现有 `MaterialTextField.SetEditorTextOptions` 选择编辑行和灰度绘制，由 `SecureTextPresenter` 处理光标和选区。保留原生控件，不引入第二份草稿和撤销栈。普通 TextBox 仍由原生绘制。回退可撤销这一选择和选择器的 TextAlignment。

不要把活动框和非活动标签的外部基线强制设为一样。固定 Skiko 实测 Roboto 的 45/52 和 57/64 字号与行高。1 倍时基线分别是 41.75 和 51.75，行底由 `SkikoParagraph.getLineBottom` 向下取整到 51 和 63。`CoreTextField.kt` 固定单行视口高度到这个行底，`CutoutTextFieldLayout` 的 CenterVertically 将半像素向上取整。4 倍时两个基线是 167 和 207.82227 物理像素，编辑行底分别为 207 和 256。相比完整标签，只有最后一种情况的垂直偏移是零。[双缩放检查](../../../../tests/Material3Expressive.Tests/TimeInputEditingTests.cs)同时验证小时、分钟、基线和位置。
普通/输入数字选择器通过内部 `TimeSelectorButton` 提供 RadioButton role 与受控 SelectionItem，Select 走同一个原生 Invoke 路径，不另写时间值。

## 已确认的适配

`time-picker` 允许用真实时间文字做视觉比较。使用范围见 [AUTHORING.md](../../../../tests/VisualParity/AUTHORING.md)。

固定版本的 `isUpdatedTimepickerToggleEnabled` 默认为 true。`TimePeriodButton` 为组件内部受控 ToggleButton：
禁用原生 Toggle 的自写入，由 controller 在有效小时变更后同步两个 IsChecked，重复点击当前时段不取消选择。
主题基于现有 FilledToggleButton，静止 Circle、按压/选中 12dp，复用 FastSpatial 形变、反馈与按压 collector；
选中标签使用 Bold。保留 Invoke，同时提供 Toggle/selected 自动化状态，未新增公共交互框架。
标准间距 4dp；Vibrant 横向 16dp、纵向 8dp 独立消费组件 Token。原生 Enter/Space 激活沿用既有按钮约定。横向时段使用 LeftToRight 放置，保留上游 absolute place 的 RTL 顺序。
无容器 SideControlColumn 高 140 DIP，列宽取最宽子项与 48 DIP 的较大值，再受剩余宽度约束。
此分支的外层 DockPanel 先测量数字并预留间距，按上游 Row 的顺序把剩余宽度交给侧栏。子项高 48 DIP，水平方向居中。
AM/PM 可见表面高 40 DIP、最小宽 40 DIP，水平内边距各 4 DIP。三个子项的起点为 -4、44、92 DIP，
分别让 AM、PM、24 DIP 图标的顶边处于 0、48、104 DIP。24 小时模式只有一个子项，起点为 84 DIP。

`time-picker-side-control.dynamic.input.clock-format` 在 33 和 97 ms 请求切换时制。Core 要到下一次重组才更新时段槽，原生属性变化会同步更新侧栏，模式按钮的 y 坐标因此相差 8 DIP。48 和 112 ms 的第一帧，位置和选择读数已一致。单侧缺少 AM/PM 时保留未比较状态。

侧栏按[物理局部角点](../../../../tests/VisualParity/MEASUREMENTS.md#通用读数与组件专用读数)比较模式按钮与 AM/PM 表面。`dynamic.scroll.edge.rtl` 的 PM 表面位于 (20, 64)，大小 40×40 DIP。边缘输入位于 (17, 84)，触摸可命中预留区域，鼠标在表面外。输入用例使用 Expressive motion 和常亮光标，继续比较完整图像。

Compact 通过 `SideControlTargetSize` 和 `SideControlButtonSize` 提供 32 DIP 的操作区和最小 28 DIP 的可见表面。
时段和模式槽共用同一操作区尺寸，保留视觉居中和原生捕获。分隔符的行高基准随预设从 64 改为 48 DIP。
钟面按实际直径换算内外圈半径、时段切换阈值和选择器，刻度波纹半径取布局宽度的一半。
`PickerCompactDensityTests` 以实际标签的中心点点击内、外圈，并检查还原密度后的已选时间。

应用直接提供 `Toggle` 控件时，旧 ContentPresenter 必须在布局重建前释放它，避免同一实例同时拥有两个视觉父级。

固定桌面 Core 的 `PeriodToggleImpl` 为标准栏和侧栏设置本地化组名及 selectableGroup。原生 UIA Group/Selection 汇总 AM/PM，选项回指该组。侧栏只剩模式按钮时允许无选中项，普通 24 小时布局没有该组。`TimeInputEditingTests` 同时覆盖组名、选择和换时制。
Toggle 与仅有 ToggleTemplate 都参与侧栏分支；字段高度与 120/136dp Token 保持动态绑定。侧栏与数字相距 4 DIP，
普通 Vibrant 输入与滚动列的时段按钮距数字 8 DIP。
输入 Standard 的 `PeriodSelectorSpacing` 为 4dp；Vibrant 使用新增 `VibrantPeriodSelectorSpacing`（8dp），滚动列的 `PeriodSelectorSpacing` 也为 8dp。对应 120dp 字段的两个普通时段按钮各 56dp；修改资源仍原位更新，不清除草稿。

维护者确认外部写入 `SelectedTime` 时，文本和钟面都跟随实际改变的分量。固定 Core 可保留旧小时草稿或旧钟面角度；例如小时/分钟输入 99/75 后写入 05:30，本地更新小时而保留无效分钟及其选区。见 `ExternalHourUpdatePreservesTheUnchangedMinuteDraftAndSelection` 与 `time-picker-pointer.dynamic.reject.ltr`。直接指针输入和选栏动画仍各按自身优先级执行。

无容器侧栏的时段按钮接受在其 48 DIP 分配区内开始和结束的触摸。鼠标按 40 DIP 高的可见表面命中；取消、其他按钮直接命中和移出释放走原生事件路径。`TimeSideControlTests` 与 `time-picker-side-control` 分别检查输入与双端时间线。

本轮授权按桌面 `TimePicker.skiko.kt.defaultTimePickerLayoutType` 从当前宿主取得宽高。没有 TopLevel 时按竖窗处理。此前只在套用模板和客户区尺寸变化时检查。若跨窗口复用同一模板，在 900×600 窗口的 24 小时 Vibrant 数字仍然宽 132 DIP，现在挂载即按横窗的 100 DIP 重算。只有 Automatic 的实际方向或有效数字宽度分支变化才需要重建。只有钟面订阅客户区，卸载立即停止监听。回退可恢复只在改尺寸时检查，并在换窗时主动换用目标窗口模板。

秒和分钟步长选项只存在于原生 `TimePicker` 主题。

### 表盘画笔和透明度（本轮授权）

固定两仓 `TimePicker.kt.drawSelector` 均接受颜色，先清空手柄，绘制标签，然后以 Xor 绘制手柄，以 SrcOver 绘制轨道与圆心，最后以 DstOver 补入选中文字。Avalonia 资源已允许传入画笔，旧代码只提取实色，任一非实色都会跳过整个指针。保留实色的直接绘制路径与原有取整，使用颜色、画笔及 Skia 租约三处透明度的乘积。

- [ClockFace.Drawing](ClockFace.Drawing.cs) 录制时固定画笔值并单独持有所创建的场景内容，显示列表释放时一同释放。非实色是本地扩展。以相同的物理几何裁剪，释放 Skia 租约后由原生绘制上下文填充整个表盘的画笔。只有 Xor 与 DstOver 的非实色层需要额外的手柄大小图层。标签后的绘制层独立跟踪画笔与尺寸。换源后不再订阅旧画笔。
- 原生画笔来源按重录时的快照处理，不监听任意子树内部事件。测试覆盖渐变点修改与替换、图片、图画与视觉对象换源、父层透明度和 1、1.25、2 倍缩放。手柄内部 24×20 像素包含文字镂空，均匀渐变与纯色逐点相同。非 Skia 后端没有所需的租约，沿用显式不支持。
- Avalonia 12.1.5 `ServerCompositionVisual.Render.cs` 在当前节点的绘制选项之前压入透明度。由父级决定是否使用整层透明度，避免修改共享父级和无关兄弟节点。原生色块与轨道在同一父级的黑色 50% 透明度下分别读到 128（逐项）与 126（整层），同组逐通道相同。`time-picker-alpha.dynamic.idle-brush-group` 的五帧均在原容差内，原生 `idle-brush` 的 ancestor 帧保留逐项透明度差异。两组重复捕获稳定。
- 使用与回退见[钟面画笔](README.md#钟面画笔本轮授权)。回退时恢复仅实色的绘制分支，先将现有非实色资源改为颜色。

### 输入行位置和焦点颜色（本轮授权）

固定两仓 `TimeInputImpl` 的外层 Row 顶对齐，普通分隔符高度与 AM/PM 使用 `PeriodSelectorContainerHeight`。此前两行提示把时段组下推了 19.5 DIP，无效输入还会推动 Vibrant 的时段组。时段现与数字顶对齐。原本未接入的高度令牌默认引用字段高度，保留本地高度及别名覆盖链。普通分隔符使用 LocalTextStyle 的数字角色，默认 45sp。生成表里的独立 `TimeFieldSeparatorFont` 仍为 DisplayLarge，固定实现未读取它，保留表值。

桌面 Core 和 AndroidX 的 `defaultVibrantTimeInputColors` 使用透明黑。Avalonia 12.1.5 的 `KnownColor.Transparent` 为透明白，零透明度下的三个颜色通道也参与插值。在输入行模板明确使用 `#00000000`，保留应用传入画笔的通道。`time-picker-side-control.dynamic.input.clock-format.fixed` 同字体同色盘下，在 64ms 由 9C90C6 恢复为 6F6194。受控用例通过场景调度器驱动原生闪烁，64、112、320ms 都在原容差内。保留即时切换与原始默认色用例。回退可恢复原透明白及居中布局，解除时段高度别名。见[使用说明](README.md)。

### 模式按钮的更新边界（本轮授权）

固定两仓的 `TimeInputImpl` 与 `TimeScrollImpl` 按是否提供 toggle 选择高度和侧栏。此前更换按钮内容也经过整个 Build，连带提交无关的小时草稿、替换钟面和滚轮。现在以 `HasToggle` 选择布局分支，内容和模板由同一 ContentPresenter 原地更新。只改不影响实际方向的 Layout 或 TimeScroll 忽略的 Variant 也保留现有节点。回退可恢复由上述属性触发 Build，见 [控件使用说明](README.md)。

`time-picker-side-control.dynamic.input.remove.rtl` 和 `scroll.remove.ltr` 继续保留送帧前的差别。33ms 和 97ms 原生树已经切换，Core 仍为上一布局。保留 Avalonia 同步移除、命中和释放父级，Button 可立即交给其他容器。两例及两种模式的 `clock-format` 在 64、112、320ms 的模式按钮、时段位置、选择和组名读数一致。默认字体和主题色下的图像仍有差别。

## 输入、绘制与验证范围

- `time-input-presentation.localized.*` 在 Linux 的 11 种区域、两种样式和两种时制下，可比文本与几何读数一致。中文错误提示高 33 DIP，阿萨姆语 12 小时制高 51 DIP。整图仍有差异，实际回退字体受环境影响。运行中切换区域另见[提示文字的字距与行高](#提示文字的字距与行高)。共享译表见 [日期与时间共享译表](../DatePicker/INTERNALS.md#日期与时间共享译表)。
- `time-picker-side-control` 中模板移除/恢复和时段释放的状态提交帧仍有差异。钟面切换后立即读取的标签 selected、个别中断时刻的 Float 角度和字段基线仍需对照。
- `release-jump` 改变鼠标坐标并直接释放时，固定 Core `SyntheticEventSender.skiko.kt` 在 release 前合成 move，Avalonia Headless 不合成，时间结果可能不同。正常轨迹显式发送 Move、Up；该合成分歧没有已确认的共享适配。
- `time-scroll.dynamic.detach` 和 `detach-shared` 的卸载、重挂请求当刻可见挂载状态不同。Avalonia 立即更新视觉树，Core 在下一帧重组。单侧不存在的节点保留未比较。数字和冒号排版、`scroll-field-touch` 的首次按压波纹仍有图像差异。
- 本轮授权依据固定 Core `SyntheticEventSender.skiko.kt` 补齐鼠标释放前缺少的位置。此前只读最后一次 Move，`release-jump` 会停在 4 点，参考为 3 点，`minute-release-jump` 则会停在 16 分，参考为 30 分。表盘和 RangeSlider 通过 MouseDragObserver 比较窗口坐标，复用拖动逻辑处理缺失位移，避免重复发出路由事件。触摸允许抬起位置不同。若调用方希望保留原落点，传入与末次移动相同的松开坐标。回退可移除 Released 中的补位分支。
- 本轮授权按 `DisplaySeparator` 改用固定大小的居中容器和实际裁掉两端行距的单行文本，再应用 -4 DIP 的绘制位移。旧的顶部留白公式假定所有字体和密度下的实际行高均为 64 DIP，实测与 Roboto 自然高度不符。外部模板仍可沿用原样式，依赖内部 `time-separator` 节点的测试应测量外层容器高度与文字位置。回退可恢复固定留白。数字和冒号分别使用 MaterialLabelPresenter 和 MaterialCenter。4 倍 `minute-drag.ltr` 初始帧，小时和分钟的平移差从 (-1,+4)px 降至零。最大通道差从 221 降到 17，边缘覆盖仍有差异。
- 本轮授权在 `TimeScrollImpl` 的反向更新中区分活跃数字和静止数字。后者从下一次合成得知 `LaunchedEffect` 写入，前者已因采样请求本帧重组，位置请求在动画采样时加入这一批，字重、字号和颜色仍按同一帧末值改向。旧实现一律在帧末改位置，96ms 时还会多放一帧。取消、换绑和卸载仍撤销旧的定时动作。`time-scroll.dynamic.detach` 保留直接移除节点的即时差异，`detach-commit` 对照两端在一次提交后实际挂载的节点。过渡期字重由 `ScrollFieldNumber` 统一插值并交给字体集合匹配，见 [ScrollField](../ScrollField/INTERNALS.md)。

## 验证入口

`ClockDrawingTests` 用真实 Skia 像素检查画笔和祖先透明度、静止画笔变更以及轨道/手柄。`time-picker-alpha` 用同一时间线区分父级逐次绘制与显式整层合成，并检查边缘栅格。捕获端的 alpha 契约见 [VisualParity 决定](../../../../tests/VisualParity/DECISIONS.md#headless-framebuffer-的-alpha-保留)。

逻辑检查在 `tests/Material3Expressive.Tests/DateTimeEntryTests.cs` 和 `ClockKeyboardTests.cs`。
双端用例是 `tests/VisualParity/Material3Expressive.Parity/Cases/TimePickerCases.cs` 与 reference 侧同名 Kotlin。
`TimePickerKeyboardCases` 使用真实按键，读取实际 focused 语义、时间及字段，覆盖 12/24 小时、LTR/RTL、
切换动画期间的拒绝和结束后的确认；图像失配和 Core 重复截图不稳定保留在报告中，不作为已接受差异。
`time-picker-keyboard.24h.ltr.fixed`、`12h.rtl.fixed` 固定相同 Roboto、配色、Standard 动效和后继按钮的单形状内边距。
每个场景读取 27 帧的时间、聚焦刻度、后继焦点、真实角度、已挂载刻度数和可见数字。
快速再激活及随后的 Tab 在 Core 同端重复时曾有 60 和 76 个像素的 1 级通道差异，保留原图比较和重复检查。
`CommonRippleNode` 让上次按压在结束时仍参与绘制，按 `MutableScatterMap` 遍历，未保证重叠边缘的合成顺序。
不根据波动选择样本，不修改窗口输入和容差。

`ClockPointerTests` 检查 tap 的旋转/延迟顺序、drag、触摸 slop、捕获丢失、内外圈、互斥拒绝、辅助技术 Invoke、反向 Crossfade 与卸载。`TimeDensityTokenTests` 检查字段宽度和宿主方向。
`TimePickerPointerCases` 双端读取真实角度、时间、字段、当前渲染标签数及 selected 语义，覆盖 LTR/RTL、12/24 小时、
Expressive/Standard motion、连续拖动、tap 中断和字段往返。新用例显式对齐字体和相关色彩输入，另留默认平台字体/颜色分支；
既有 time-picker 与 time-picker-keyboard 的参考配置及比较容差不变。

`TimeScrollTests` 检查初始 12/24 小时时间、页面复用、循环边界、反向、排版/颜色/形状/高度资源变化、配置缺失和卸载后的属性贡献恢复；还遍历全部 60 分钟的正反向滚动及不同 ItemHeight 下的程序更新，检查不同页面高度下同步不回写过期时间。另覆盖真实键盘、手势优先级、12 小时跨 12 点、卸载与重新附着。
双端入口：`./tests/VisualParity/parity.ps1 self-test --family time-scroll`；案例文件为 `TimeScrollCases.cs` / `.kt`。

`time-scroll-input` 对小时和分钟分别重放快慢释放、拖动中外部赋值、滚轮、键盘和相邻项点击，包括 RTL 的 12 小时循环。Linux x64 下 14 例共 252 个采样点，时间、目标页和字段几何均相等，整图仍有差异。小时与分钟按声明顺序辨认。`ClockPointerTests` 的时段用例另覆盖按压、选中形变和重复点击。

复现入口：

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter 'FullyQualifiedName~ClockPointerTests|FullyQualifiedName~ClockKeyboardTests|FullyQualifiedName~TimeDensityTokenTests'
./tests/VisualParity/parity.ps1 self-test --family time-picker-pointer
./tests/VisualParity/parity.ps1 self-test --family time-picker-keyboard
```

小时和分钟编辑器向原生输入客户端请求数字，返回键提示分别为 Next 和 Done。有效小时的 Enter 切到分钟，分钟的 Done 由现有提交路径处理。

### 时间输入的数字与草稿

小时和分钟的初值、未激活字段的按钮以及应用更新的分量使用当前格式区域的数字。固定桌面 Core 的 toLocalString(minDigits = 2) 调用 NumberFormat.getIntegerInstance。两位指整数部分，由共享状态提供的波斯语无效分钟 -1 的按钮包含方向标记、负号和 ۰۱。用户直接输入负号会被拒绝。输入接受不同文字系统的十进制数字；无效替换恢复原文及选区。物理按键从两位小时末尾推进到分钟仍按上游的 ASCII 键码判定。

`TimeInputClockFormatTests` 覆盖直接绑定、共享状态、同一轮输入与切换、焦点动画、旧选区及过期自动化对象。
`time-input-presentation` 在打开的 ar-EG / fa-IR 编辑器内切换区域并编辑混合数字、拒绝字母、更新外部绑定。未变更的无效草稿和选区保留。

钟面刻度使用同一整数格式器，省略前导零。刻度按钮的自动化名称从固定 Core 的 TimePickerHourSuffix、TimePicker24HourSuffix 和 TimePickerMinuteSuffix 取得。桌面参考的说明参数直接使用整数的字符串形式，例如埃及阿拉伯语的可见数字为 ١٢，而朗读说明为 ‏12 ساعة。

固定 Core 的字段选择按钮提供选择操作和数值说明。原生按钮分别用 UIA Name 和 ItemStatus 表达，应用可覆盖两者。本轮授权让输入框在状态更新和显式 RefreshCulture 时读取当前语言，
保留用户真实键入的文本。固定两仓 TimePickerTextField 从 getString 读取内容描述。桌面 Locale 直接切换没有
让所有分支重组，`time-input-presentation.digits.ar-eg` 的旧错误与活动框名称仍为阿拉伯语，本地同时切换为波斯语。
固定 Core 的两个 LaunchedEffect 共享 userOverride 标志，输入过无效分钟后，外部改小时仍可保留旧文本。
保留按字段同步的本地决定。外部写入 05:08 后本地为 ۰۸，参考编辑器仍显示 -1。

原生 TextChanging 和延后到选区稳定的 TextChanged 之间可能收到另一个字段的状态更新。
原先对两个编辑器一并回写会把正在输入的 ۴5 恢复为 30。现在 InputDraft 记录各自的待处理和来源，
只由真正改变当前分量的外部更新或状态替换取消。重建模板前接收仍属于当前状态的编辑。
经普通 TextField 验证，校验提示的替换还可能取消模板 Name 的订阅，见 [默认辅助信息](../TextField/INTERNALS.md#自动化名称和帮助的优先级)。

### 时段释放帧与 RTL

本轮授权把时段组的绝对放置和文字方向分开。以往为了 `place()` 固定整棵子树为 LTR，导致标签无法继承 RTL。现在仅由 `TimePeriodGroup` 和 `MaterialCenter` 在布置时绕开二次镜像，标签继续继承方向。回退可恢复时段组的局部 LTR。冒号与数字共用灰度抗锯齿。若模板有单独的方向需求，仍可显式设置。

`time-scroll-input.key.12h.rtl.fixed`、`touch.12h.rtl.fixed` 使用声明顺序定位小时，另读时段和分隔符的边界、字号、字重与基线。两组 36 帧均在原图像容差内。保留两组默认色对照，原始时间和选项读数相同，默认 `PrimaryContainer` 和 `OnPrimaryContainer` 的色盘差异仍可见。

本轮授权将 `ToggleItem` 的背景、文字颜色、字重和 zIndex 同帧提交。原先 Avalonia 的 `:checked` 选择器早于 IsCheckedChanged 生效，通用按钮暂存模板画笔时已经拿到了新色。实测 97ms 释放时整个时段组提前换色。现在 `TimePeriodButton` 在首个模板前立即显示选择，挂载后按帧取最终值，卸载时释放待提交效果。独立使用 `MaterialTimePeriodTheme` 的原生 ToggleButton 沿用 `:checked`。回退可在控制器恢复即时设置类名和 zIndex，主题恢复直接读取伪类。验证见 `PeriodPaintAndStackingCommitTogetherAfterTheSelectionChanges`。

本轮授权保留原生 ToggleButton.IsChecked 和 UIA SelectionItem 的同步值。两个侧栏共享时段按钮的构建和状态来源。
`time-picker-side-control.dynamic.{input.press.rtl,scroll.press.ltr}` 在 97000µs 松开时双方小时均为 14，
参考仍报告 AM 已选，本地即刻为 PM。112000µs 和后续帧一致。输入 RTL 的按钮边界、中心和小时值相同，
捕获端按实际镜像链定位物理四角后逐点比较，12 个采样的几何已一致。

本轮授权增加 `.fixed` 输入与 `touch-press` 对照，复用共享的[首次鼠标按下规则](../../../../docs/DECISIONS.md#首次鼠标按下的悬停顺序本轮授权)。
原生编辑器失焦时在 33ms 发生重排，Core 在 48ms 重排。若直接开始悬停，64ms 状态层会从 0 提前到 0.08，
97ms 阴影会从 0.04993 提前到 0.27805。滚动选时器无此重排，鼠标到释放才悬停。触摸保留窗口模式。
两端时间线继续保留 33ms 的输入框光标差异。原生焦点已转移，继续伪绘光标会与编辑状态冲突。
见 `FirstMousePressOnPeriodRechecksTheLayoutAfterLosingEditorFocus`。以上不覆盖真实触摸设备和所有字形栅格。

### 本轮授权的时间输入高度探针修订

固定 Core 读取 `TextLayoutResult.size.height`。旧探针取 `TextLayout.Height`，漏掉 MaterialTextBlock 对字体回退和最少行数的处理。4 倍 Windows raster 实测如下，单位为 DIP。

| 场景 | 原生行高总和 | 投影段落 | 实际 Bounds | Core |
| --- | ---: | ---: | ---: | ---: |
| zh-CN 标准 12 小时 | 32 | 32.5 | 32.5 | 32.5 |
| as-IN 标准 12 小时 | 48 | 50.25 | 50.25 | 50.25 |
| en-US 标准 24 小时 | 32 | 32 | 32 | 32 |

无内边距、竖向 StackPanel 中按内容定高的支持文本用 Bounds.Height 比较，Margin 排除在外。若改用固定高度或增加内边距，改从 TextLayoutChanged 读约束后的内容尺寸。原来的 TextLayout.Height 仅能诊断原生行网格。行数、字号、翻译和位图检查保持原阈值。requestedFont 的两种声明格式无法直接比较。此结论限于所列输入。

### 表盘与时段的圆形轮廓（本轮授权）

固定 `TimePicker.kt` 对时段切换的静止形状直接使用 `CircleShape`，按下与选中使用 12 DIP。两种时段模板和表盘标签都使用 [CornerShape.Full](../../Foundation/Interaction/CornerShape.cs) 表示固定圆形，不随系统形状资源覆盖。
旧表盘标签主题的 999 DIP 依赖布局归一化。改后该主题读出的原始 `CornerRadius` 是 1000，40 和 36 DIP 的实际半径仍分别为 20 和 18。自定义主题如需旧原值可显式设置 999。两条键盘和调用路径的 35 个 Avalonia 截图与改前逐字节相等。

### 提示文字的字距与行高

[TimeInputSupportingText](TimeInputSupportingText.cs) 保留 `TimeInputImpl` 数字行的 LTR 方向。固定 JetBrains/skia
[`ParagraphImpl::applySpacingAndBuildClusterTable`](https://github.com/JetBrains/skia/blob/6416302ae5e66d164eb51100efb06c9eee332b99/modules/skparagraph/src/ParagraphImpl.cpp#L498-L507)
按 [`Run::isCursiveScript`](https://github.com/JetBrains/skia/blob/6416302ae5e66d164eb51100efb06c9eee332b99/modules/skparagraph/src/Run.cpp#L208-L222) 跳过连写文字的字距。
Avalonia 12.1.5 默认对所有字形加字距。这里先让原生引擎完成双向排版和字体回退，在标点边界重新尝试主字体。
同一方向级别内的通用字符和组合标记跟随相邻文字系统，再按字形簇的来源补入字距，交回原生引擎折行。
阿拉伯语错误提示中的 ASCII 数字仍有字距，波斯数字沿用阿拉伯文字的规则。

单一字号的回退行与 [ScrollFieldNumber](../ScrollField/INTERNALS.md) 复用同一个 SkParagraph 居中度量。
每行分别合并主字体和该行实际字体的上下界，按物理像素给出行高和绘制基线，再由 `MinLines` 独立保留两行。
自动行高、不可读取的字体度量和折叠行保留原生行高。带内联内容、显式换行、内边距或额外行距时使用原生排版。
此处理只用于时间输入的提示，不改变编辑框、选择器或普通 TextBlock 的字距。

Linux 的 `time-input-presentation.digits.ar-eg` 使用 96 DIP 宽的字段，Roboto 回退到 Segoe UI。
修正字距与冒号选字后，分钟错误文案从约 96.075 DIP 减为 90.380 DIP。两端均为一行，段落高 17 DIP，占位 32 DIP。
波斯语的分钟错误文案为两行，段落与占位均为 34 DIP。切换语言后已有的错误文案会影响这两个高度和整个控件的外框。
`digits.fa-ir` 从相反方向覆盖同一分支。真实文案、行数与两种高度的读数见[测量定义](../../../../tests/VisualParity/MEASUREMENTS.md#通用读数与组件专用读数)。
