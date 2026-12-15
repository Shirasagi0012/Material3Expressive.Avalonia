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

绘制角度以 3 点为 0，顺时针增加；初始 12 点为 -π/2。24 小时根据触点是否落在内圈决定加 12。
`ClockFace.Pointer.cs` 直接保留 `ClockDialNode` 的 down 坐标、累积位移与扣除 slop 后的拖动增量。
Core 鼠标 slop 为 0.125dp，触摸为 18dp；计算在物理像素 Float 坐标中进行。
点击按 5 分钟取整，拖动按 1 分钟写回时间，同时保留连续手柄角度。点击小时完成旋转后再延迟 100ms 自动切到分钟；
拖动在 release 时切换字段并以 PreventUserInput 收拢。release 不额外读取一个拖动坐标，捕获丢失不收拢或自动切换。
24 小时切换内外圈与旋转的调用顺序分别沿用 tap 和 drag 的上游顺序；低优先级旋转被拒绝时不先写离散时间。
指针保留 `Animatable<float>` 的即时 `SnapToAsync` 与弹簧 `AnimateToAsync`，不改成帧前合并目标的 `AnimatedState`。
控件通过 `AnimationScope.Get` 取得框架管理的作用域，在独立子作用域中运行、订阅角度和等待切到分钟；运行显式传入作用域。
分离视觉树时只释放自己的子作用域，立即取消表盘工作；重新附着从当前选中时间建立角度状态。
祖先作用域重建时通过 `ScopeChanged` 重建子作用域及订阅，从保留的角度重新运行到当前目标。
重建还会清除旧作用域留下的字段提交等待标记，并重新连接 Crossfade 的映射 Source，保留组件拥有的父 Transition。
回归覆盖字段提交前显式结束作用域，以及随后重挂载。此手动恢复不承诺内置动画宿主的速度及帧基准恢复。
`ClockFace.Keyboard.cs` 对照 `ClockText` / `ClockFace`：选择器激活后，只有当前钟面的标签可聚焦，
初始焦点在选中刻度；方向键按外圈、内圈的顺序循环，仅移动焦点。Enter/Space KeyUp 用 SnapSpec 语义确认，
不触发自动切到分钟。Avalonia 选择器在 KeyDown 激活并转移焦点；新刻度不消费该次 KeyUp 作为第二次激活，
仅配对钟面自身收到的 KeyDown/KeyUp，避免抢先 Snap 并取消字段切换。Tab/Shift+Tab 交回选择器、时段按钮或后续控件，离开后钟面标签退出 Tab 序列。
外部时间改变时，已激活钟面的焦点跟随新的选中刻度。模板复用现有 MaterialSurface 圆形状态层，
不再继承原生日期按钮的矩形 focus-visible 描边；ClockText 的 ripple 半径是 MinimumInteractiveSize / 2。

角度动画接入已有 `MutatorMutex`：程序/字段切换动画是 PreventUserInput，指针、键盘和辅助技术确认是 UserInput，
低优先级确认在动画期间被拒绝，不排队。作用域重建后取消的动画即使 TargetValue 未变仍从当前位置恢复，
不能把 isUpdated 的短路直接用于框架作用域重建。

`ClockFace.Labels.cs` 复用现有 `Transition<TimeSelection>` 与 `Crossfade`，使用 DefaultEffects；指针旋转使用 DefaultSpatial。
新字段在下一帧提交节点更新，保留动画中断与当前速度。旧屏保留原数字，但内圈是否存在仍读取实时 Selection；内圈数字始终是 12–23。
文字采用统一未选中色，`ClockFace.Drawing.cs` 以 Skia 的 Clear → 内容 → Xor → 线/中心 → DstOver 绘制手柄和被覆盖文字，
不再给整个离散刻度套选中前景色。自动化 `ISelectionItemProvider` 的 selected 根据标签矩形是否包含即时 selectorPos 更新，
与键盘使用的最近离散刻度分开。标签的辅助技术 Invoke 与键盘激活复用 tap 逻辑，使用瞬时角度确认。

自动切换同时检查既有窗口 `MaterialInputMode` 与宿主提供的 `TouchExplorationEnabled`，沿用 FloatingToolbar 的宿主状态入口约定。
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
24 小时错误文案补入现有本地化表，逐语言取自固定 Core 提交；不改既有翻译。原生 TextBox 的 IME、撤销栈及光标绘制仍由 Avalonia 承载。

固定 `TimeInputImpl` 用 `rememberTextFieldState` 保留编辑器，`TimePickerTextField` 的焦点请求以 selection 为键。
在原控件或同一份共享状态上切换时制时，只增删时段按钮，按现有绝对小时重新校验，不重置数字、选区、焦点和描边动画。
未选中的选择器按新时制显示。替换整个 `State` 仍会重建编辑器，旧框的延迟事件和选区变化、已移除的时段按钮都不能回写新状态。

Avalonia 的 `TextChanging` 同步记录编辑时的时制和时段，`TextChanged` 则在光标定位后处理最终文本。
按编辑时的规则提交和判断自动推进，按当前规则显示错误。清空后重新输入相同数字仍算一次编辑，程序同步文本不触发提交。
Vibrant 轮廓的未聚焦色对应 `defaultVibrantTimeInputColors` 的 `Color.Transparent`（#00000000）。
透明端点的 RGB 参与颜色插值，Avalonia 命名的 Transparent（#00FFFFFF）会使中间帧变亮。
光标画笔按上游保留 Primary 色（包括错误态）及上下各 10% 的透明区，动态跟随消费位置的颜色资源；原生文本布局和闪烁时钟没有替换。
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

`Automatic` 在钟面上比较 TopLevel 客户区的宽高，并在客户区尺寸变化后，仅当横竖结果改变时重建。初次套用模板时如果还没有 TopLevel，会保持纵向，直到控件进入窗口。

秒和分钟步长选项只存在于原生 `TimePicker` 主题。

`ClockFace` 混合绘制依赖 Avalonia.Skia，与本库其他自绘 Material 控件一致；消费实色画笔的 Color × Brush.Opacity × Skia 租约 CurrentOpacity，非实色 selector 不绘制。
后内容绘制层独立绑定画笔和尺寸，附着期间监听可变画笔，卸载取消监听，避免静止时保留旧显示列表。
非 Skia 后端及分数缩放未完成验证；父级逐次绘制的透明度与 Compose 整层 alpha 仍有合成差异，调用方可用已有 RenderOptions.RequiresFullOpacityHandling 显式选择整层合成，未改全库默认值。

## 尚未实现或未验证

- `time-input-presentation.localized.*` 在 Linux 的 11 种区域、两种样式和两种时制下，可比文本与几何读数一致。中文错误提示高 33 DIP，阿萨姆语 12 小时制高 51 DIP。整图仍有差异，实际回退字体受环境影响。运行中切换区域另见[提示文字的字距与行高](#提示文字的字距与行高)。共享译表见 [日期与时间共享译表](../DatePicker/INTERNALS.md#日期与时间共享译表)。
- `time-picker-side-control` 中模板移除/恢复和时段释放的状态提交帧仍有差异。钟面切换后立即读取的标签 selected、个别中断时刻的 Float 角度和字段基线仍需对照。
- `release-jump` 改变鼠标坐标并直接释放时，固定 Core `SyntheticEventSender.skiko.kt` 在 release 前合成 move，Avalonia Headless 不合成，时间结果可能不同。正常轨迹显式发送 Move、Up；该合成分歧没有已确认的共享适配。
- `time-scroll.dynamic.detach` 和 `detach-shared` 的卸载、重挂请求当刻可见挂载状态不同。Avalonia 立即更新视觉树，Core 在下一帧重组。单侧不存在的节点保留未比较。数字和冒号排版、`scroll-field-touch` 的首次按压波纹仍有图像差异。

## 验证入口

`ClockDrawingTests` 用真实 Skia 像素检查画笔和祖先透明度、静止画笔变更以及轨道/手柄。`time-picker-alpha` 用同一时间线区分父级逐次绘制与显式整层合成，并检查边缘栅格。捕获端的 alpha 契约见 [VisualParity 决定](../../../../tests/VisualParity/DECISIONS.md#headless-framebuffer-的-alpha-保留)。

逻辑检查在 `tests/Material3Expressive.Tests/DateTimeEntryTests.cs` 和 `ClockKeyboardTests.cs`。
双端用例是 `tests/VisualParity/Material3Expressive.Parity/Cases/TimePickerCases.cs` 与 reference 侧同名 Kotlin。
`TimePickerKeyboardCases` 使用真实按键，读取实际 focused 语义、时间及字段，覆盖 12/24 小时、LTR/RTL、
切换动画期间的拒绝和结束后的确认；图像失配和 Core 重复截图不稳定保留在报告中，不作为已接受差异。
`time-picker-keyboard` 另采快速再激活与静止后的焦点。Core 重复截图的微小边缘差异集中在再激活和随后 Tab 的快速帧，稳定采样比较后继按钮的真实焦点。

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

固定 Core 的字段选择按钮提供选择操作和数值说明。原生按钮分别用 UIA Name 和 ItemStatus 表达，应用可覆盖两者。重新选中编辑器会刷新名称并保留草稿及选区。
JVM 的 `Locale.current` 变化不会自动触发重组，切换区域前已显示的错误可保留原语言。这里在字段更新时让可见提示与 `ErrorMessage` 同步读取当前 UI 语言。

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
