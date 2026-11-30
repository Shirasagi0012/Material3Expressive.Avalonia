# TimePicker / TimeInput / TimeScroll 实现说明

使用方式见 [README](README.md)。

## 固定上游与本地入口

基线为 AndroidX `f3ed195f0c9ef9eafe437351d974c9ec49ecc2ea` 的 `TimePicker.kt`，
与 Compose Multiplatform Core `a9e47e8aa04c95cfe572ab4297c770f3cbfb234e` 的同名文件一致。
身份见 [upstream-baseline.json](../../../../docs/upstream-baseline.json)。

| 上游 | 本地 |
| --- | --- |
| `TimePicker`、钟面、`AnalogTimePickerState` | [TimePicker.cs](TimePicker.cs)、[ClockFace.cs](ClockFace.cs) |
| `TimeInput`、`timeInputOnChange`、小时/分钟合法性 | [TimeInput.cs](TimeInput.cs)、[TimeEntryController.cs](TimeEntryController.cs) |
| `TimeScroll` | [TimeScroll.cs](TimeScroll.cs)、`TimeEntryController`，直接组合共享 `ScrollField` |
| `ScrollField.kt` / `ScrollFieldDefaults.Item` | [ScrollField](../ScrollField/ScrollField.cs) / [ScrollFieldNumber](../ScrollField/ScrollFieldNumber.cs)，分页、输入和数字动画 |
| `TimePickerTokens`、`TimeInputTokens` | [TimePickerTokenSource.cs](TimePickerTokenSource.cs)、[TimeInputTokenSource.cs](TimeInputTokenSource.cs) |
| 布局、变体、当前字段 | [TimePickerOptions.cs](TimePickerOptions.cs) |
| `SideControlColumn` / `SideControlItem` | [TimeSideControlLayout.cs](TimeSideControlLayout.cs)、`MaterialTimePeriodTheme.side-control` |

三个控件各自持有一个 `TimeEntryController`。2026-10-11 的直接绑定方案便于应用使用整分的 `TimeOnly`，但只能传递有效时间。按本轮授权补充固定上游 `TimePickerStateImpl` 的独立输入值与有效值，增加可选的 [TimePickerState](TimePickerState.cs)。控件通过弱订阅同步当前时间、选择、时制和有效性，交换状态时立即解除旧订阅。既有直接绑定仍可独立使用；共享状态下设置控件的 `SelectedTime` 仅覆盖发生变化的分量。
时间输入字段在派生 TextField 主题中设置 `MaterialText.Style`：Standard 使用 TimeInput 的 DisplayMedium，Vibrant 使用 DisplayLarge，并由原生继承传给 TextPresenter。旧 `DefaultStyle` 会被基础 TextField 的 BodyLarge `Style` 覆盖，不用于这两个字段。
字段的 `HorizontalContentAlignment` 使用 `Stretch`，由 `TextAlignment.Center` 在完整编辑视口内居中文字。若把窄 TextPresenter 本身设为 `Center`，SmoothScroll 12.0.0 的合成平移会抵消其布局居中位移，出现布局坐标居中但实际数字靠左的情况；回归检查同时读取实际渲染像素。
维护者于 2026-10-11 确认这种直接绑定。`SelectedTime` 会被收成整分。无效草稿留在文本里，并用 `IsInputValid` 表示；原方案在小时无效时禁用整颗 AM/PM 按钮，以防无效切换。本轮根据固定源各个 period toggle 的 onClick 守卫和共享状态的双端截图修订：保留焦点、选中外观和自动化入口，回调只在小时有效且时段确实改变时写时间。宿主如需禁用确认按钮，请绑定 IsInputValid。

程序构造的字段、时段和间距通过组件局部动态绑定消费尺寸 Token；使用既有 TokenBindingConverter 解析引用链，资源变化原位更新布局，不重建输入字段。纵向时段高度仍跟随字段高度，时段按钮扣除的间距与容器 Spacing 使用同一 Token。钟面标签、中心和手柄尺寸可配置，半径、命中区域及 256 归一化基准保留原算法。

共享状态的钟面按 `LaunchedEffect(hour, minute)` 在外部时间修改的下一帧写回两个有效分量，指针输入保留自身写入。滚轮初次呈现时也会发布两个选中项。`Save()` 与上游 Saver 一样只存有效时间、时制和选中栏，三字段保存值默认恢复到小时。双端 `time-picker-state` 覆盖两种时制、两种外观、销毁重建输入框和滚轮首次呈现。48 次采样的时间、输入数值、有效性、选中栏和编辑文本一致，4 例重复稳定。错误提示布局仍有分数 DIP 高度差，钟面的选择器填充及文字像素仍超差，原图与门禁保留（运行 `20261129-160455-54cd3867`）。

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
本轮依维护者授权，将该参数映射为 TimePicker / TimeInput 的 TimeFieldShape 样式属性。编辑器直接绑定 MaterialTextField.Shape；
显示字段的原生按钮模板把 MaterialButton.Shape 传给同一 MaterialSurface 的背景、描边与裁剪。替换形状保留草稿、焦点和选择。
本地也允许在 Standard 变体单独覆盖形状。固定源码的新版 AM/PM 按钮使用自身三态形状，TimeScroll 的 ScrollField 使用自身背景形状。
双端套件 `time-field-shape` 使用实际 Vibrant 钟面和输入控件，比较逻辑切角、百分比圆角及恢复默认前后的画面。8 例共 24 个采样的外框与时间一致，截图均 different；对比底色下可辨识两端的字段轮廓，数字位置、AM/PM 颜色和输入光标仍有差异。3 个输入用例的 Avalonia 重复或额外截图也有变化。

Standard 字段使用 `TimeSelectorContainerWidth`（96dp），不消费虽然存在于 Token 表中的 114dp 24h Token。
Vibrant 使用宿主竖向且 24 小时的 132dp 分支，否则 100dp；这是 `defaultTimePickerLayoutType()` 的窗口方向，
与用户显式选择的钟面 Layout 分开。宿主方向改变时重建相关布局；其他尺寸 Token 变化仍原位更新。

`TimeScroll` 的小时列在 12 小时模式是 1 到 12 且循环，24 小时模式是 0 到 23。分钟列是 0 到 59。
12 小时的 12 写回 0 或 12，取决于当前是 AM 还是 PM。
2026-11-07 本轮依据维护者授权修订早期原生滚轮适配：原决定为了在缺少共享 Pager 时先提供可用时间入口，
采用 `DateTimePickerPanel` 和 `ScrollViewer`，并另写每页字号/颜色动画。现在共享 ScrollField 已具备固定上游的
循环虚拟页、触摸 slop、速度估算、fling/snap、键盘、滚轮和辅助技术范围接口，因此移除重复机制并直接组合。
AndroidX 与固定 Core 的 TimeScrollImpl 四个 LaunchedEffect 顺序相同；本地时间绑定通过帧提交连接：
选中页写回时间，小时变化无条件请求默认优先级定位，分钟变化只在值不同且未滚动时定位。
拖动拒绝低优先级定位；小时程序定位会终止可中断的惯性，分钟惯性仍继续。程序定位到当前时间不安排冗余回写。
12 小时字段选项 0..11 映射显示 1..12；写回时 `(option + 1) % 12` 再加当前时段。
数字列始终 LTR，外层时段沿用容器方向。字段名称与目标页的本地化小时/分钟后缀通过既有自动化接口提供。
卸载和重建取消待提交同步，重新挂载从当前时间同步；可见页面的两条 AfterFrame AnimatedState 由 ScrollFieldNumber 管理。

迁移：公开 `SelectedTime`、`Is24Hour`、尺寸 Token 和具名 `PART_HourScroll` / `PART_MinuteScroll` 保留。
内部模板的 `TimeScrollPanel`、`DateTimePickerPanel.time-scroll > ListBoxItem` 与 `.time-scroll-surface` 已移除；
仓内测试和捕获器改读 `ScrollField.State`、`ScrollFieldNumber.Index` / `IsSelected`。
自定义模板用 `ScrollField.time-scroll` 设置容器属性，数字用 ScrollFieldNumber 的 Typography/颜色资源；
不要再通过原生面板 Offset 或 ListBoxItem.Tag 控制所选时间。样式中依赖这些内部节点的扩展需要同步迁移。

页面高度消费 `Comp.TimeScroll.ItemHeight`，默认保留 Float `200f / 3f`；容器消费 SurfaceContainerLowest / Large，选中与未选中色分别为 OnSurface / Outline。

`TimePickerTextField` 保留编辑器实例与草稿，只显示当前字段；另一字段使用 TimeSelector 按钮。选择变更在视觉树附着后请求焦点，分离后的延迟请求不再抢占焦点。
输入路径保留 `timeInputOnChange` 的解析顺序、三字符且光标位于 1 时的覆盖分支、前导零、无效草稿、拒绝替换时的旧选区和有效小时自动推进。
Kotlin/JVM 接受的 Unicode 十进制数字先按数字值解析，编辑器仍保留原文；由数值生成的选择器文本按 JVM NumberFormat 至少显示两位数字，符号另计。
小时末尾数字键沿用 `shouldSwitchFocusToMinute`；触摸探索只抑制输入值变化触发的自动推进，不拦截显式选择、Enter 或该末尾数字键分支。
`SupportingText` 按 Standard / Vibrant 与合法性显示，保留 7dp 上间距和至少两行；有效提示排除内容自动化，错误为 polite live region。
24 小时错误文案补入现有本地化表，逐语言取自固定 Core 提交；不改既有翻译。原生 TextBox 的 IME、撤销栈及光标绘制仍由 Avalonia 承载。

当新的绑定状态切换 12/24 小时格式时，输入框会重建。已退出的小时或分钟框仍可能投递 TextChanged，只允许当前编辑框回写对应分量。UIA 输入旧小时后立即切换状态的回归检查了新绑定收到的每次通知和值。
光标画笔按上游保留 Primary 色（包括错误态）及上下各 10% 的透明区，动态跟随消费位置的颜色资源；原生文本布局和闪烁时钟没有替换。
普通/输入数字选择器通过内部 `TimeSelectorButton` 提供 RadioButton role 与受控 SelectionItem，Select 走同一个原生 Invoke 路径，不另写时间值。

## 已确认的适配

滚动承载和日期月份列表一起，于 2026-10-11 被接受为局部适配：不移植 Compose `VerticalPager` 或 LazyList 物理。
`time-picker` 视觉用例允许真实时间文字，失配不记为已接受差异。见 [AUTHORING.md](../../../../tests/VisualParity/AUTHORING.md)。

固定版本的 `isUpdatedTimepickerToggleEnabled` 默认为 true。`TimePeriodButton` 为组件内部受控 ToggleButton：
禁用原生 Toggle 的自写入，由 controller 在有效小时变更后同步两个 IsChecked，重复点击当前时段不取消选择。
主题基于现有 FilledToggleButton，静止 Circle、按压/选中 12dp，复用 FastSpatial 形变、反馈与按压 collector；
选中标签使用 Bold。保留 Invoke，同时提供 Toggle/selected 自动化状态，未新增公共交互框架。
标准间距 4dp；Vibrant 横向 16dp、纵向 8dp 独立消费组件 Token。原生 Enter/Space 激活沿用既有按钮约定。横向时段使用 LeftToRight 放置，保留上游 absolute place 的 RTL 顺序。
无容器 SideControlColumn 由内部 Panel 保留固定 48dp 子项分配、整数物理像素居中和三个子项时额外 3dp 偏移。AM/PM 实际视觉为 40dp，鼠标命中不扩展到外侧空白；24 小时仅居中模式内容。

应用直接提供 `Toggle` 控件时，旧 ContentPresenter 会在重建布局前释放它。Catalog 的 TimeInput 挂入自定义 Button 后切换 12/24 小时制曾触发双重视觉父级异常；回归同时覆盖钟面、文本与滚动入口的时制切换、变体切换及移除后复用。

固定桌面 Core 的 PeriodToggleImpl 为标准布局和侧栏布局设置同一个已翻译的说明和 selectableGroup。修复前的 `20261130-062422-3032f061` 和 `20261130-062431-e252a6d0` 分别复现 12 / 24 小时侧栏在 Core 中有组名、本地为空。普通 12 小时栏及侧栏现在提供原生 UIA Group 和 Selection，AM/PM 选项回指该组。侧栏中只剩模式按钮时不要求选中时段，普通 24 小时布局没有时段组。

`20261130-063417-56c9fc6e` 的 40 例侧栏对照中，246 次组名采样全部一致。文本和滚动入口两次切换时制后仍显示模式控件。38 例重复截图稳定；另外两例在聚焦编辑框中各有一条 4 × 202 物理像素的竖线随重复截图变化，保留原始样本。
Toggle 与仅有 ToggleTemplate 都参与侧栏分支；字段高度与 120/140dp Token 保持动态绑定，普通 contained toggle 的布局独立保留。
输入 Standard 的 `PeriodSelectorSpacing` 为 4dp；Vibrant 使用新增 `VibrantPeriodSelectorSpacing`（8dp），滚动列的 `PeriodSelectorSpacing` 也为 8dp。对应 120dp 字段的两个普通时段按钮各 56dp；修改资源仍原位更新，不清除草稿。

## 尚未实现或未验证

- 新增 `time-picker-side-control` 双端场景覆盖 12/24 小时、RTL、明暗、模板模式内容、按压、外缘鼠标命中及移除/恢复。
  `time-input-presentation` 覆盖 Standard/Vibrant、错误提示、焦点切换、无效草稿和解析边界；动态编辑用例只比较真实状态与布局，因原生光标时钟未虚拟化不采动态图像，静态有效/错误状态保留完整图像。
  原 28 个输入用例覆盖包括 Unicode 数字的解析与外部字段更新。旧错误提示整体高度的 1 DIP 差异
  现已用真实文本读数定位：参考进程为中文/SansSerif，本地为英文/Roboto。不得据此给组件补 1 DIP。
  当前夹具显式提供相同语言及锁定 Roboto，原输入保留为 diagnostic.platform-defaults，公开原值而不改预期。
  这又暴露 DateTimeStrings 的区域键及遗漏语言错误，现已修复共享译表，依据见 [日期维护说明](../DatePicker/INTERNALS.md#日期与时间共享译表)。
  `time-localization-final` 的 57 例无执行错误且全部重复/额外截图稳定，28 个本地化错误文案读数全部相等。
  英文、德文、葡萄牙文、印尼文、冰岛文的错误提示高度相等；中文仍为 Core 32.5 / 本地 32 DIP，
  阿萨姆语 12h 为 50.25 / 48、24h 为 33.5 / 32 DIP。这些是相同文案和主字体下的排版缺口，未补偿。
  整图仍 different，动态外部同步差异仍在；新增 native requestedFont 是诊断字段，不把两种字体描述对象字符串当作可比较字体身份。
- 连续在小时、分钟输入无效的 `99`、`75` 后设置 `SelectedTime = new(5, 30)`：Core 的 `userOverride` 为 false，会跳过该次 hourValue 同步；回到小时仍显示 `99`，但有效时间已为 05:30。本地原有绑定行为显示 `05`，本次仅让未变更的分钟继续保留 `75` 与选区。
  2026-11-30 维护者确认保留 Avalonia 的外部绑定同步。应用写入 SelectedTime 时更新实际改变的分量，未变分量的无效草稿和选区保留。`20261130-033448-5d202319` 复现固定 Core 显示 99、本地显示 05；有效时间均为 05:30。`ExternalHourUpdatePreservesTheUnchangedMinuteDraftAndSelection` 同时验证保留分钟草稿 75 及其选区。
- `20261130-034111-eb49e7f3` 在 PM 表面外 3 DIP 处点按后，Core 从 02:30 切到 14:30，本地停在 02:30。2026-11-30 经维护者确认，两种无容器侧栏的 AM/PM 接入共享的预留区域触摸命中。时段按钮提供实际布局和模板表面。鼠标、直接命中其他按钮、取消与移出预留区松手均经原生事件验证。Catalog 的侧栏触摸同时更新了绑定的钟面。实体触屏尚待验证。
  输入与滚轮、LTR 与 RTL 的四条外缘触摸时间线共 48 个采样，小时读数全部相等，均在松手时切为 14:30（`20261130-035945-1ab706d5`、`20261130-040006-d836cb8d`、`20261130-040354-c3e49dda`、`20261130-040124-67f097e2`）。原生按钮在释放事件中同步更新，Core 两个选中标记在下一帧更新。整体图像仍超差，输入框的光标闪烁有时影响重复性。部分滚轮参考捕获在 Pager 强制重测时抛出重入错误，错误报告保留。
- RTL 侧栏的实际包围盒与尺寸一致，但原生镜像变换使四角顺序与 Core 不同；模式内容移除/恢复及按压提交存在帧前即时更新和 Compose 帧提交的时序差异，原始读数保留。
- `TimeScroll` 的项目动画、页面高度、颜色与容器形状已实现。`time-scroll` 双端 13 例无执行错误，重复及额外截图稳定；9 个静态配置的已采集几何、字号、字重和颜色相等，全部图像仍有差异。
  外部 SelectedTime 改变时，原生面板立即更新页面；Core 经过 TimeScroll 的 LaunchedEffect、pager 测量和后续重组后才提交项目动画，动态中间值因此不同，640ms 的选中切换终值相等。
  该时序差异没有通过延迟本地事件或调整采样隐藏，也不由原生滚动适配自动追认为已接受。字体行布局和页面像素舍入仍需后续核验，不能宣称整项视觉一致。
  参考夹具显式使用 `Typography(fontFamily=...)`，因为固定上游的无参旧构造函数会把强调角色初始化为普通角色；两端因此消费相同的完整角色配置。
- 本批次在隔离 worktree 使用本机临时依赖缓存完成补充验证。伙伴更新 NuGet 源后再次执行正式 `--locked-mode` 还原仍失败：公开源缺少锁定 MaterialColorUtilities CI 版本和 MaterialSymbols.Avalonia.Rounded 包。
  临时缓存的两个 MaterialSymbols 包内容哈希又与仓库锁文件不符，故补充构建/测试不能替代固定 NuGet 身份的最终验收；仓库锁、版本及参考基线均未修改。
  补充构建包含 Catalog；全库行为/渲染测试 1902 项通过，VisualParity 系统测试 124 项通过。定向双端输入/侧栏/键盘用例分别为 28/38/4，均无执行错误；输入用例重复稳定，4 个侧栏用例和 4 个既有键盘用例仍有图像重复性问题，键盘结构化状态一致。
  双端执行成功不代表像素已验收；字体、本地化、颜色与上述差异仍未全部消除。

- 已实现指针 slop、连续角度、优先级、标签 Crossfade 与 selector 混合绘制；双端尚未全部相等，不能由行为测试通过推断像素验收。
- Core 的 `SyntheticEventSender.skiko.kt` 在坐标改变的鼠标 release 前合成 move，Avalonia Headless 的同一次 release 不合成。`release-jump` 用例保留不同时间结果，尚未批准合成额外输入的适配。
  推荐正常轨迹显式发送 `Move(x, y)` 再 `Up(x, y)`，保留跳坐标 release 作为平台差异证据；若统一共享 Headless 合成器，
  会影响所有拖动组件，需要维护者决定，不能在 ClockFace 内补发事件来隐藏。
- 程序外部修改 `SelectedTime` 的角度更新与固定上游不同：`AnalogTimePickerState` 只重写 `hourInput/minuteInput`，
  `TimePickerImpl` 的外部变更 effect 却写委托的 `hour/minute`，使保存的 angle 保留旧值。例：初始 00:00，设置 00:30 并选择 Minute，
  Core 仍指向 0，本地转向 30；因此在该过程点击 15，Core 接受、本地被 PreventUserInput 拒绝。
  2026-11-30 维护者确认钟面也跟随应用主动写入的分量。此次重跑 `time-picker-pointer.dynamic.reject.ltr` 的证据在 `20261130-033502-b512a85c`。该决定适用于外部绑定同步；直接指针输入、选栏动画的互斥优先级和滚轮手势仍按各自规则处理。`field-transition` 以初始 00:30 只切字段验证优先级。
- 切换后立即读取的新标签 selected 语义存在一次提交时序差异；中断后个别 Float 角度有最大约 1.2e-7 rad 的差异，未放宽精确门禁。
- 选择器 Clear/Xor 曾出现预乘 RGB 被标记不透明的捕获错误，现已独立定位并修复共享宿主，详见下方。
  剩余边缘栅格、默认祖先透明度合成差异仍需分别处理，不能按普通字体噪声忽略。
- 时段静态顺序已修正；按压过程的形变/反馈图像、本地化文本（参考进程“上午/下午”，本地“AM/PM”）、
  字段数字基线及焦点描边差异仍保留证据。分隔符沿用上游 -4dp 偏移。
- `Automatic` 在钟面上比较 TopLevel 客户区的宽高，并在客户区尺寸变化后，仅当横竖结果改变时重建。初次套用模板时如果还没有 TopLevel，会保持纵向，直到控件进入窗口。
- 秒、分钟步长只存在于原生 `TimePicker` 主题。
- `ClockFace` 混合绘制依赖 Avalonia.Skia，与本库其他自绘 Material 控件一致；消费实色画笔的 Color × Brush.Opacity × Skia 租约 CurrentOpacity，非实色 selector 不绘制。
  后内容绘制层独立绑定画笔和尺寸，附着期间监听可变画笔，卸载取消监听，避免静止时保留旧显示列表。
  非 Skia 后端及分数缩放未完成验证；父级逐次绘制的透明度与 Compose 整层 alpha 仍有合成差异，调用方可用已有 RenderOptions.RequiresFullOpacityHandling 显式选择整层合成，未改全库默认值。

`ClockDrawingTests` 的 5 项真实 Skia 像素测试通过，覆盖画笔/祖先透明度相乘、可变颜色和透明度、替换画笔、轨道宽度及选中文字色的静止重绘。
新增 `time-picker-alpha` 自检 `20261104-155644-a400d926`：10 场景、14 采样，无执行错误，重复及额外截图稳定；几何全部相等，整图仍全部 different。
显式整层合成的两例中，已检查的轨道与手柄内部像素分别精确对齐；默认逐次绘制模式仍保留合成差异，未改用例输入或容差来消除它。
两画笔各 .5、没有父级 alpha 时，手柄空白点 Core 为 (0,0,85,192)，本地 PNG 为 (0,0,64,255)，后者符合预乘 RGB 被按不透明输出的特征。
本轮核验锁定 Avalonia.Headless 12.1.5 nuspec 对应的 5825bf8 源码及实际 framebuffer，独立 Src 绘制回归
证明 GetLastRenderedFrame 的 Opaque 副本丢失 alpha。本轮依据用户扩大授权重新决定共享宿主保留原 AlphaFormat，
见 [捕获决定](../../../../tests/VisualParity/DECISIONS.md#headless-framebuffer-的-alpha-保留)，组件混合绘制和祖先合成策略没有修改。
当前 `framebuffer-alpha-current` 10 场景、14 采样全部捕获成功且重复/额外截图稳定，几何相等，整图仍 different。
两画笔 .5 的手柄空白点（场景物理像素 656,636）两端均为 (0,0,85,192)；该场景整图仅 25 个像素 alpha 不同，
最大差 1。opaque 及显式 ancestor-group/combined-group 的整图 alpha 已严格相同。
默认 ancestor/combined 的手柄仍与整层合成不同，group 两例的该点精确一致；不能将捕获修复宣称为组件整体通过。
字体布局、标签 Crossfade 及上文既有状态/输入差异不因本次画笔修复而消除。

逻辑检查在 `tests/Material3Expressive.Tests/DateTimeEntryTests.cs` 和 `ClockKeyboardTests.cs`。
双端用例是 `tests/VisualParity/Material3Expressive.Parity/Cases/TimePickerCases.cs` 与 reference 侧同名 Kotlin。
`TimePickerKeyboardCases` 使用真实按键，读取实际 focused 语义、时间及字段，覆盖 12/24 小时、LTR/RTL、
切换动画期间的拒绝和结束后的确认；图像失配和 Core 重复截图不稳定保留在报告中，不作为已接受差异。
运行 `20261103-142211-539f9114` 的 4 个用例、68 个采样的焦点刻度、时间和字段读数均相等；
图像仍全部 different。Avalonia 重复及额外截图均稳定，Core 的 12h.ltr 在重激活/离开分钟的截图不稳定：
被动额外截图对照中有 60 个物理像素发生最大 1 通道值差异，集中在分钟选择器边缘。
尚不能宣称动画图像验收通过，不通过降低门禁消除该证据。


本次新增 `ClockPointerTests` 覆盖 tap 的旋转/延迟顺序、连续 drag、触摸 slop、捕获丢失、内外圈、优先级拒绝、
辅助技术 Invoke、触摸探索、反向 Crossfade、作用域替换与 detach 清理；`TimeDensityTokenTests` 检查 Standard/Vibrant 字段宽度和宿主方向。
`TimePickerPointerCases` 双端读取真实角度、时间、字段、当前渲染标签数及 selected 语义，覆盖 LTR/RTL、12/24 小时、
Expressive/Standard motion、连续拖动、tap 中断和字段往返。新用例显式对齐字体和相关色彩输入，另留默认平台字体/颜色分支；
既有 time-picker 与 time-picker-keyboard 的参考配置及比较容差不变。

`TimeScrollTests` 检查初始 12/24 小时时间、页面复用、循环边界、反向、排版/颜色/形状/高度资源变化、配置缺失和卸载后的属性贡献恢复；还遍历全部 60 分钟的正反向滚动及不同 ItemHeight 下的程序更新，检查不同页面高度下同步不回写过期时间。另覆盖真实键盘、手势优先级、12 小时跨 12 点、卸载与重新附着。
双端入口：`./tests/VisualParity/parity.ps1 self-test --family time-scroll`；案例文件为 `TimeScrollCases.cs` / `.kt`。

TimeScroll 原生适配阶段验证 `20261104-044242-adbed8d6`：13 例执行错误 0、重复及额外截图稳定，图像均 different。静态选中字号/字重/颜色及布局读数相等；数字和冒号在本地约低 1 DIP，非选中数字存在更小的基线差；动态选中提交的动画启动与 Core 约差 32ms，终态一致。未修改容差或增加视觉补偿。原生滚轮是已有批准的适配，不由此声称 Compose Pager 的手势/惯性一致。

参考端另一次运行 `20261104-041703-d9b8493f` 在反向场景的额外截图出现 `performMeasureAndLayout called during measure layout`，栈涉及 SwingDispatcher 定时任务与 Pager.scrollToPage；随后完整重跑得到上述稳定结果。若重现，推荐调查参考宿主 UI/主协程调度隔离，影响 VisualParity 共用时钟与线程模型，须按其设计约定处理；不通过固定源升级、删除额外截图或重写门禁规避。

时段切换用例覆盖 Standard/Vibrant、Horizontal/Vertical、LTR/RTL 的按压、选中形变和重复点击；相关行为由 `ClockPointerTests` 的 period theory 覆盖。


2026-11-03 新指针/时段双端运行 `20261103-152618-7f42848e`：32 用例、417 采样，执行错误 0，重复及额外截图稳定；32 用例均为 different，不能宣称视觉验收。
结构化差异集中于上述外部更新/release 语义、立即提交的标签及少量 Float 角度；时段用例的时间、字段、角度和 selected 读数相等。
RTL 时段布局及分隔符修正后，`20261103-153813-33a5c30e` 单例再次稳定、无执行错误，图像仍 different。
参考端普通增量目录遇到 Windows 文件占用，本次用独立 Gradle buildDirectory、禁用增量编译并保持 strict 依赖校验构建固定来源 JAR；未改变依赖锁、参考版本或门禁。

键盘最新回归 `20261103-154100-dcdf2810`：4 用例、68 采样的焦点、小时、分钟和字段读数全部相等，执行错误 0；
图像全部 different。Avalonia 重复和额外截图均稳定；Core 四例在 reactivate-minute / leave-minute 的重复或额外截图有波动。
这替代旧键盘结果作为本次状态，不把参考端波动或图像差异视为已接受。

在 `20261130-061051-4d08d14a` 中，重复截图差异集中在分钟字段按钮的快速再激活和随后的 Tab 帧：五例各有 60 / 80 个物理像素的单通道差值为 1。`20261130-062652-c8d7df7f` 保留这些采样，另在每次操作后推进 32 个 16 ms 帧，读取钟面焦点及其后方按钮的真实焦点。六例全部 138 次采样的时间、选中字段、焦点刻度与后继按钮焦点一致，静止后的同端截图稳定。快速帧的差异仍只在 Core 重复截图出现。

复现入口：

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter 'FullyQualifiedName~ClockPointerTests|FullyQualifiedName~ClockKeyboardTests|FullyQualifiedName~TimeDensityTokenTests'
./tests/VisualParity/parity.ps1 self-test --family time-picker-pointer
./tests/VisualParity/parity.ps1 self-test --family time-picker-keyboard
```

本次最终本地验证：解决方案构建 0 错误（7 条现有警告），控件库测试 1,856/1,856，VisualParity 系统测试 124/124；`git diff --check` 通过。
这些构建/行为结果不替代上面的双端图像验收，也不扩展已确认适配的范围。

2026-11-07 新增双端 `time-scroll-input`：小时/分钟分别覆盖真实触摸快慢释放、拖动期间外部赋值、滚轮、方向键和相邻项点击，另有 12 小时 RTL 循环。
保留原 `time-scroll` 13 个静态/动态配置与采样点，只迁移本地实际数字读取器；参考实现及容差未改变。

本轮 `time-scroll-input-first` 14 例无执行错误、重复/额外截图稳定；12 个 LTR 场景的时间、目标虚拟页和字段几何全部相等。
真实图像仍 different，已查看触摸中间帧，保留数字/冒号排版和共享按压波纹相位差。
初版 RTL 夹具按物理 X 选第一列，误将分钟作为小时；已改为固定源码的声明顺序读取，并修正本地列顺序，数字仍 LTR。
修正后两条 RTL 的独立复跑被 Core `performMeasureAndLayout called during measure layout` 阻断（`time-scroll-rtl-*`）；
不能以旧 14 例结果宣称修正后的 RTL 双端通过。行为测试覆盖动态方向切换的实际窗口坐标和时间不变。
旧 13 例批量自检也受相同 Core 异常阻断，失败记录 `time-scroll-pager-verified` / `time-scroll-pager-recheck` 保留；
逐例重跑产物为 `time-scroll-isolated-*`：10 例成功且稳定，3 例受同一 Core 异常阻断；已成功采集的动态 selection/theme 所有结构化读数相等，
reverse 的 96/160ms 字号/字重/颜色仍不同，detach 的卸载/恢复提交边界仍有差异。没有改基准或容差。
本轮相关控制器、搜索输入及焦点环行为测试 126 项通过，Catalog 构建通过。

2026-11-07 收尾回归：解决方案构建成功（25 条既有警告），本轮搜索输入、Slider、TimeScroll、日期时间和焦点环相关定向测试 190/190，
VisualParity 系统测试 134/134。全量控件测试 2404/2405；唯一失败是未修改的 NavigationBar 自动化用例在清理阶段
重新初始化 Avalonia Headless 时的 Dispatcher 跨线程异常，该例随后包含在上述定向回归中通过。
首次全量运行曾有 11 个失败，其所在组复跑 75/75；不以复跑覆盖全量失败结论。
日志为 `artifacts/final-build.log`、`final-control-tests.log`、`final-targeted-tests.log` 和 `final-parity-system-tests.log`。

小时和分钟编辑器向原生输入客户端请求数字，返回键提示分别为 Next 和 Done。有效小时的 Enter 切到分钟，分钟的 Done 由现有提交路径处理。

### 时间输入的数字与草稿

小时和分钟的初值、未激活字段的按钮以及应用更新的分量使用当前格式区域的数字。固定桌面 Core 的 toLocalString(minDigits = 2) 调用 NumberFormat.getIntegerInstance。两位指整数部分，波斯语的无效分钟 -1 按钮包含方向标记、负号和 ۰۱，输入框保留用户键入的 -1。输入接受不同文字系统的十进制数字；无效替换恢复原文及选区。物理按键从两位小时末尾推进到分钟仍按上游的 ASCII 键码判定。

ar-EG 与 fa-IR 的双端用例在已打开的时间输入器中互换区域，并依次编辑混合数字、拒绝字母、保存无效分钟、更新外部绑定。24 次采样中的小时、分钟、有效性及选择器文字均相等。8 次活动编辑器文字差异属于已确认的外部绑定决定：Core 保留旧草稿，Avalonia 显示应用主动写入的分量。未变更的无效草稿不随区域转换。

钟面刻度使用同一整数格式器，省略前导零。刻度按钮的自动化名称从固定 Core 的 TimePickerHourSuffix、TimePicker24HourSuffix 和 TimePickerMinuteSuffix 取得。桌面参考的说明参数直接使用整数的字符串形式，例如埃及阿拉伯语的可见数字为 ١٢，而朗读说明为 ‏12 ساعة。两条真实键盘时间线在 12/24 小时屏与稳定分钟屏的全部 60 个刻度说明相同；场景截图仍有差异，重复采样存在变化。

固定 Core 的字段选择按钮提供选择操作及子数字的数值说明。Avalonia 在同一个原生按钮上分别使用 UIA Name 和 ItemStatus，应用可覆盖两者。重新选中编辑器时刷新其名称，当前草稿和选区继续保留。`20261130-060850-695cb4d9` 的两种区域共 24 次采样中，编辑器名称、按钮名称、数值说明和可见按钮文字均相同。已有错误在切换区域后，Core 延用原语言，Avalonia 在字段状态更新时显示当前语言；两端有效性相同，12 次错误采样中有 10 次文案语言不同。
