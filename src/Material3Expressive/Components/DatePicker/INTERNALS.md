# DatePicker / DateRangePicker 实现说明

使用方式见 [README](README.md)。原生滚轮和日历主题不在这里。

## 固定上游与本地入口

基线身份见 [upstream-baseline.json](../../../../docs/upstream-baseline.json)：AndroidX
`919e948eaa351c590e7e6fc89d4014fad7a6e78c`（Material3 `1.5.0`）。
日期核心与 Compose Multiplatform Core `81dc27113bb08670ce8db88a70bdb2bff2328c06` 的对应文件一致。
不要用上游 HEAD 替代固定提交。

| 上游                                                    | 本地                                                                                                                                              |
|---------------------------------------------------------|---------------------------------------------------------------------------------------------------------------------------------------------------|
| `DatePicker`、`DateInput`、`SwitchableDateEntryContent` | [DatePicker.cs](DatePicker.cs)、[DateEntryController.cs](DateEntryController.cs)、[日期编辑与格式](DateEntryController.Input.cs)、[DateEntryContent.cs](DateEntryContent.cs)                      |
| `DateRangePicker`、`DateRangeInput`、`setSelection`     | [DateRangePicker.cs](DateRangePicker.cs)、[DateRange.cs](DateRange.cs)                                                                            |
| 月网格、范围底色                                        | [DateMonthPanel.cs](DateMonthPanel.cs)                                                                                                                          |
| `VerticalMonthsList`、Core `DefaultFlingBehavior`、`ContentInViewNode` | `DateRangeMonthList`：按实际月份高度虚拟化、纵向 spline 惯性、焦点滚入 |
| `DatePickerModalTokens`、`DateInputModalTokens`         | [DatePickerModalTokenSource.cs](DatePickerModalTokenSource.cs)、[DateInputModalTokenSource.cs](DateInputModalTokenSource.cs) 与 Tokens 下同名文件 |
| Core `material3/l10n` 的日期字符串                      | [DateTimeStrings.cs](../DateTimePicker/DateTimeStrings.cs)                                                                                        |

表单通过本地日期类型绑定有效值。
`SelectedDate` 为 `DateOnly?`，`SelectedRange` 为一次写回的 `DateRange`。
UTC 当天零点毫秒数只留在与 Compose 对照时使用，不进入公开 API。
因此多个控件默认只共享有效日期；未完成的输入文本、年份列表展开和显示月份不会跟着另一个控件走。
`DisplayedMonth` 是单独属性，应用需要同步当前月份时可以绑定它。

固定两仓的 `DatePickerStateImpl` / `DateRangePickerStateImpl` 将保存恢复、范围校验和显示模式定位放在状态对象中。[DatePickerState.cs](DatePickerState.cs) 提供相应状态，[DateEntryController.State.cs](DateEntryController.State.cs) 通过弱事件同步。共用状态的视图共用年份范围、区域和有效选择；草稿及年份面板归各视图。恢复状态时重新配置日期和年份谓词。

打开、关闭和确认不属于控件。点选一天会立刻更新 `SelectedDate` 或 `SelectedRange`，不会等应用提交。

## 选择、输入与模式

### 日期与时间共享译表

[DateTimeStrings.cs](../DateTimePicker/DateTimeStrings.cs) 使用固定 Core `l10n/Translations.kt` 的 localeTag 和译文。运行时依次查找 language-region、language 和英文，
忽略脚本但保留地区（zh-Hant-HK → zh-HK），沿用 he/iw、id/in 别名。没有从未知中文区域猜测繁简体。
这是 Core 桌面字符串平台分支；AndroidX 的 Android 资源选择不混入桌面规则。

显式 Title/Headline 优先。`DateTimeLocalizationTests` 检查区域回退，`date-header` 和 `time-input-presentation` 对照实际控件文案。

日历点选：单日直接替换。范围在没有起点、已有终点或新日期早于起点时，用点选的日期作为新起点；其余情况补上终点。
不可选日期、年份范围外的日期不改变当前值。`NormalizeSelection` 会去掉越界日期；范围缺少起点，或终点早于起点时，两端一起清空。

输入模式按固定 DateVisualTransformation 的字段边界显示分隔符，日期文字和选择的职责见下文的日期键入。
占位符使用带分隔符的大写格式。日月年顺序来自 DesktopDateFormat.NumericInput 的桌面地区表，年份规范为四位。
详见下文的参考 JDK 数据和历法范围。

`DateEntryContent` 在单日模式切换时做垂直滑入和淡化，范围模式切换时只做交叉淡化。
年份列表用 `AnimatedVisibility` 覆盖在保留的星期/月网格上展开；年份内容为 335 DIP 加 1 DIP divider，与下层的 48 + 288 DIP
高度一致。背景跟随当前日期控件，切换过程不隐藏或移除月视图，不通过 Dialog 最小高度补偿。动画规格来自 `SpatialDefault`、
`EffectsDefault` 和 `EffectsFast`。
`DateMonthPanel.Render` 绘制透明全区域命中面，使日期按钮之间和空日期单元格也能收到月份滚轮/横滑输入；范围底色仍单独绘制。

## 已确认的适配

单日 `DateMonthStrip` 对应等宽 LazyRow，范围 `DateRangeMonthList` 对应变量高度的 LazyColumn。两者只实现各自月份所需的布局和输入。
固定 Core `Scrollable.desktop.kt` 的默认衰减是 spline，`DefaultFlingBehavior` 以 |velocity|>1 开始、
每帧消费 value-last，余量绝对值超过 .5 物理像素停止，持续运动的 DurationScale 固定为 1；不做月份吸附。
复用既有 SplineBasedDecay、Lsq2VelocityTracker 与 [ScrollInput](../../../../docs/DECISIONS.md#33-pager-组件的桌面滚轮算法复用)，滚轮平滑结束后不追加 fling。[触控板平移](../../../../docs/DECISIONS.md#55-分页和日历的触控板平移本轮授权) 有确定的结束事件，释放时按速度衰减。
月份按首项索引、整数 offset 与 Float 余量布局，标题实测、日网格六行；末端回填前月，避免无限日期范围绝对坐标。
保留焦点所在的视口外月份；日期获焦和 BringIntoView 使用最近边弹簧，每帧重算距离并保留重定向速度。
超过触摸阈值后捕获，让日按钮取消点击；禁用、外部定位、卸载取消手势与运动。
滚轮在边界可继续向外冒泡，捕获后未消费的同一笔位移与释放走[嵌套滚动](../../../../docs/DECISIONS.md#57-分页与日历的嵌套滚动本轮授权)。横向两方向及纵向各有末月移交用例。

范围列表需要有限高度，模板通过 Auto/Auto/* Grid 传入表头之后的剩余高度。原先覆盖 `RangeMonthListHeight` Token 的调用方应改用控件的 Height/MaxHeight。单日正文按自然高度测量。

`DateMonthStrip` 按 firstVisibleItemIndex + 整数物理像素 offset 存放位置，保留 LazyList 的半像素累积；只实例化与视口相交的月份。视口外的日按钮不保留在控件树中。

单日月历按 `DatePicker.kt` 的 `HorizontalMonthsList` 只在视口使用 `CalendarHorizontalPadding`。
范围月历使用纵向列表，留白加在每个月的页面上。原先单日页面挂载后又收到一次动态 Margin，
在 360 DIP 弹窗中将可用宽度从 336 压至 312，导致相邻日期格重叠 3 DIP。移除重复绑定后，
默认的星期行与日期行同宽 336 DIP，七个日期格刚好占满一行。
Compact 下两行同宽 252 DIP。`PickerCompactDensityTests.DateDialogKeepsAllSixWeeksClickableIncludingTheFinalDay` 验证切换密度后最后一行的命中与选择。
`DateMonthScrollTests.PartiallyVisibleMonthsShareTheViewportInsetWithTheWeekdays` 对照左右滑动时同时可见的两个月，覆盖 RTL 和运行时变更留白。
箭头启用状态按 `DisplayedMonth` 与首尾月份比较。首月仍部分可见时即使可以向前回弹，也不启用上月箭头。
箭头和日期键盘跨月使用 `LazyLayoutScrollScope.animateScrollToItem` 的搜索/可见目标两阶段弹簧：目标首次可见时按整数 itemOffset 重启并保留速度/帧时间，最后精确定位。此内部入口只用于相邻月份，不提供通用远距离列表导航或预取协议。
释放用固定 `DatePickerDefaults.rememberSnapFlingBehavior`：approach 恒为 0，DefaultEffects 弹簧，400 DIP/s 门槛，低速取最近月份，等距时选后者。复用 Foundation 的 SnapFling、Runtime 的 Lsq2VelocityTracker 和 [ScrollInput](../../../../docs/DECISIONS.md#33-pager-组件的桌面滚轮算法复用)。
Core 的 18 DIP 触摸阈值、排除鼠标按钮拖动、横向滚轮轴选择和 RTL 符号均保留；有平移历史的宿主可走 [RaisePan](../../Foundation/Input/README.md#触控板平移)。仅有滚轮事件的后端不推测平移结束。
日期按钮会消费按住时的 PointerMoved，因此月份容器在隧道路由中判断横向阈值；超过阈值才捕获，日期按钮通过 capture lost 取消点击/波纹。坐标取事件的物理顶层坐标，再应用一次 RTL 符号。原始触摸测试覆盖实际日期按钮、LTR/RTL、1x/4x、快/慢释放。
`DisplayedMonth` 回写第一个仍可见的月份，动画中不由该回写重新定位。外部空闲赋值和年份选择直接定位；卸载取消动画/捕获，禁用与方向变化结束当前手势。

迁移：公开日期属性保持不变。依赖旧“竖向滚轮立即换月”或“鼠标左键横拖翻页”的应用应使用导航按钮、触摸或横向滚轮；依赖 Click 后同步读取新月份的调用方应观察 `DisplayedMonth`，其值现在随真实滚动变化。

年份键盘路径按固定 `YearPicker` / `MonthsNavigation` 补齐：打开时定位当前年份，年份的 Shift+Tab 返回月份标题，Tab 通过 divider 之后的焦点位置离开网格；反向进入 divider 时优先回到可见的当前年份。Avalonia 的 `Focus`、`TryMoveFocus` 与 `FindNextElementOptions.FocusedElement` 对应 FocusRequester / FocusManager，不给每个年份建立额外状态对象。初始定位按三列年份计算，见下方年份网格说明。
日期首尾键盘规则按固定 `dayOnKeyEvent` 的 first/last selectable date 路径移植：先处理首日 Shift+Tab / 尾日 Tab，滚动期间吞掉其余首尾按键；左右移动跳过禁选项，跨月等待月份动画完成再聚焦。年份选择使用立即定位并取消旧月份动画，避免新年份被旧动画写回。
`DateKeyboardTests` 覆盖 LTR/RTL 的年份进入、方向移动、正反 Tab、Enter 选择、禁选日期跳过和键盘跨月，以及年份选择取消尚未完成的月份动画。年份列表的视口内外查找见下文。

本轮授权按固定两仓 `dayOnKeyEvent / goToMonth` 调整跨月请求。单日与范围只从正在显示或因焦点保留的容器取日期按钮。
原弱引用列表会在月份回收后继续写入仍被外部持有的按钮。格式更新也改由当前容器提供标题与日期。
单日动画返回是否真的完成，跳到同月的取消、切换视图或焦点已交给别处时放弃请求。先从邻月现有按钮选取日期，
整月禁选时才越界查找。等宽月份一屏只有一项，按固定 `LazyListBeyondBoundsState` 再查至多两个月，
禁选年份不调用日期谓词。到界时从禁选页的边缘按 Tab 顺序离开。此前从 2 月一直查到 6 月或更远，
但 `day-next-two` 与 `day-next-gap` 实测只能查到 5 月。撤销这个上限会恢复长距离跳转与额外筛选开销。

`date-keyboard.day-*` 观察实际焦点、标题、移焦后 Enter 的选择。本轮授权保留一处差异。
固定 Core 在 2024 年 2 月跨过禁选的 3 月后聚焦并能选中 4 月 1 日，标题却仍显示 3 月。
反向跨过禁选的 1 月后可选中 2023 年 12 月 31 日，标题显示 11 月。
本地在这两种情况下都完整显示可选日所在的月份，以免标题与将提交的日期错位。
`DateDayNavigationTests` 验证日期、标题、滚动归零、确认选择、抢焦点和全部不可选的出口。

年份方向键采用 AndroidX 二维焦点导航。固定 Core `RootNodeOwner.skiko.kt.getFocusDirection` 仅映射 Tab、DirectionCenter、Back，`YearPicker` 未处理方向键。本轮授权保留两仓 YearPicker 的自动 requestFocus 意图和正常桌面键盘路径。
`date-keyboard.year-grid` 实测鼠标打开时，固定 Core 在 years-open 未聚焦任何年份，本地聚焦 2024。
显式聚焦后双方均为 2024，后续方向键、Tab 和 Enter 在固定参考中未移动年份或选中月份。
本地可移入 2025、正反向离开并用 Enter 选择，故不能宣称两端选择时间线相同。

本轮授权把年份的行、选中更新、焦点与可见范围交给 [DateYearGrid](DateYearGrid.cs)。
视口内与轮播共用 [候选比较](../../Foundation/Input/LazyLayoutFocus.cs)。456 DIP 宽时从 2023 向下，
若 2026 与 2027 禁选，较远的同列 2029 比斜对角 2028 更近。需要新行时，按固定
`LazyGridBeyondBoundsState` 以平均行高计算每屏行数，按年份逐项扩展。向下先遇到下一行的首项，
向上先遇到上一行的末项。新增不超过每屏行数的两倍。12 个禁选项能耗尽默认 335 DIP 网格的查找范围。
`date-year-grid.focus.*` 单独调用真实 Core FocusManager，桌面端按方向键。
51 个样本的焦点年份相同。原生按键差异仍由前一组用例保留。

固定 `LazyGridMeasure` 与 `LazyListMeasure` 只要测量后丢弃了某项，下一次滚动也要重新测量。
本轮授权修正漏掉的 `remeasureNeeded`。原来从 2039 向下移到新行，首次丢弃旧行后再过两帧，
2038 的纵坐标为 249.25 DIP，Core 为 250 DIP，最终停在 245.25 和 246.25。
`date-year-grid.focus.motion` 逐帧核对位置；修复后两段 32 帧均一致。另测范围日历滚入与视口缩小 46 帧一致。
年份整图仍保留字形、焦点和环境色差异。撤销重测提交只影响滚入时机，不改变选中的年份。

本轮纠正焦点回滚。月份菜单按 Tab 时优先聚焦视口内的显示年份，离屏或禁用时从相应一端选靠近入口的可用项。
不再强制回滚到原年份，也不把焦点交给被盖住的日期。完全禁用时仍可 Tab 离开。
延后到布局的初始请求仅在仍为同一网格、焦点未被后续操作取走时执行。`DateKeyboardTests` 直接验证滚离、禁选和抢焦点。

`date-picker`
视觉用例允许真实日期文字。这只放宽“用例不得含文字”的限制，不放宽比较容差，也不把失配收成已接受差异。见 [AUTHORING.md](../../../../tests/VisualParity/AUTHORING.md)。

日期输入通过 `DisplayMode.Input` 提供，没有独立公开 `DateInput` 类型；对话框已有独立 [DatePickerDialog](../DatePickerDialog/README.md)，不属于缺失项。

范围月份标题的 `customScrollActions` 已接入 `DateRangeMonthHeading` 的两个虚拟 Invoke 子 peer，
使用固定 AndroidX/Core `DateRangePicker.kt` 相同的前后可滚动判断与 firstVisibleItemIndex ± 1。
两个动作在边界仍存在，不能执行时禁用；不向布局或 Tab 序列添加按钮。Avalonia 没有命名动作列表，
以虚拟 Invoke 适配命名动作，范围列表直接定位并接受末尾约束。外部 `DisplayedMonth` 更新定位现有视口。`DateRangeNavigationTests` 和 `date-range-navigation` 检查边界、接受结果及首个可见月，真实屏幕阅读器仍需实测。

`DateRangeCalendarPanel` 通过 Avalonia 12.1.5 的 `ICustomKeyboardNavigation` 返回 `(true, null)`，
使原生 Tab 搜索从整个月历外继续，直接对应固定 `DateRangePickerContent.onPreviewKeyEvent` 的正反向逃逸。
不在视觉或辅助技术树中添加哨兵；从外进入与日期方向键保留原生搜索。`DateRangeKeyboardTests` 覆盖有/无模式按钮与 RTL，
`date-range-keyboard` 调用真实键盘及固定 Core 日期焦点语义。

### 年份和月份的嵌套滚动（本轮授权）

单日月历走横向 DateMonthStrip。范围月历与三列年份选择共用纵向 DatePickerLazyColumn。
从年份按钮开始的平移也由祖先参与，方向及预消费由 [输入层](../../Foundation/Input/README.md#嵌套滚动) 负责。
[PagerNestedScrollTests](../../../../tests/Material3Expressive.Tests/PagerNestedScrollTests.cs) 从真实年份格子派发 57 px，
外层预消费 5 px，年份退到起点用掉 32 px，外层收到 20 px，显示月份不变。禁用嵌套时无外层回调。
这项检查覆盖单笔输入越过边缘。Core 两端的 TrackpadScrollingLogic 对持续手势中已到边界且无法滚动的后续增量会跳过发送，仍接收结束信号。

## 尚未实现或未验证

- 本轮授权保留桌面日历按需实现。固定 Core 的 `PrefetchScheduler.skiko.kt` 委托给
  `PlatformContext.skiko.kt`，桌面默认 `NoOpPlatformPrefetchScheduler`，`Overscroll.desktop.kt` 的两个入口均返回 null。
  日期没有开放页模板或预取策略，提前生成日期按钮会提前调用应用的可选日期谓词。按 §57 将未消费的输入交给父级，保留实际可见、焦点和下一次导航所需的月份与年份。
- 日期与年份的整图仍有字形和图标差异。无障碍遍历和各区域输入格式需分别核对。确定性对照应同时提供系统 Locale（动作语言）和状态的 locale（日期格式）。

## 验证入口

[DateTimeEntryTests](../../../../tests/Material3Expressive.Tests/DateTimeEntryTests.cs) 检查选择、数字解析与绑定；双端 [DatePickerCases](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/DatePickerCases.cs) 与 reference 侧同名 Kotlin 直接操作控件。
命令是 `./tests/VisualParity/parity.ps1 list --family date-picker`，再对该 family 做 `prepare-reference` 和 `run`。

`DateMonthScrollTests` 与 `date-month-motion` 对照物理位移和吸附；`date-month-scroll` 对照真实日期按钮的月份、选择和全图。RTL 触点使用相对物理左上角的坐标。

<a id="自定义日期-formatter2026-11-09"></a>

## 自定义日期 formatter

`IDatePickerFormatter` 对应固定 `DatePickerFormatter` 的两个操作、可空结果与描述标志；
沿用已确认的 DateOnly/CultureInfo 边界，不将 UTC 毫秒引入公开 API。单日/范围标题、月份导航/范围月份标题、
日期按钮的朗读描述与禁选日期错误消息均调用该接口。默认标题按上游保留 Polite live region 和本地化当前选择描述。
替换实例只更新已实现的呈现节点，不重建日期输入或滚动容器；未实现的月份首次创建时读取当前 formatter。

桌面 Core 的标题与朗读描述分别取 MEDIUM 与 FULL，月份导航取 `LLLL yyyy`。本地的月份与历法处理见文末。Android 的 skeleton 属于另一平台分支。`DatePickerFormatterTests` 与 `date-formatter` 检查两种模式、null/空字符串、区域、运行中替换，以及草稿、焦点和选区保留。

**公开标题与大标题内容**

`DatePickerDefaults.DatePickerTitle/DatePickerHeadline` 与 `DateRangePickerDefaults.DateRangePickerTitle/DateRangePickerHeadline` 分别对应独立的标题与大标题组件。
`DatePickerHeaderContent.cs` 复用既有译表、Culture 与 IDatePickerFormatter，不创建第二套日期状态。
标题按显示模式选择文案；单日 headline 保留一行及 polite 描述；范围 headline 按上游调用顺序分别
请求起止视觉和详细文本，保持 null 占位与空字符串的区别，用三个 TextBlock、4 DIP 间距和垂直居中呈现。
局部 Row 面板按剩余宽度依次测量，不以水平 StackPanel 的无限宽测量替代；排列直接复用已有
MaterialHorizontalArrangement.SpacedBy(4)，在物理像素中夹取耗尽宽度后的间距，范围 peer 合并为一个 Text 节点。
Typography 与外层 Padding 由调用方提供，颜色默认经主题 Token 配置，显式 Foreground 仍可覆盖。

DateEntryController 复用默认标题组件，完整选择器负责选择合法性。独立范围 headline 按输入呈现；已有自定义模板仍接收字符串。直接读取 `PART_Headline.Content` 的调用方应从 `DatePickerHeadline` 或三个范围文本节点读取显示内容。
范围默认分隔符从旧拼接的 en dash 改为上游 ASCII '-'，字形和三槽间距属于新增内容实现的必要变化。

`DatePickerHeaderContentTests` 与 `date-header` 覆盖 null/空文本、有限宽度、双端区域/RTL、模板恢复、合并语义与默认 formatter。

<a id="范围纵向月份验证2026-11-09"></a>

## 范围纵向月份验证

`DateRangeMonthMotionCases` 将非文字滚动几何与真实日期选择器分开采样。前者覆盖 fling、末端回填、触摸、滚轮、外部定位与焦点迁移；后者比较 LTR/RTL 的首个可见月及选中范围。测试使用固定桌面 `DesktopViewConfiguration` 的 `18.dp.toPx()` 阈值。

焦点动画保留固定 `ContentInViewNode` / `UpdatableAnimationState` 的帧阶段语义。
`LazyListMeasureResult.copyWithScrollDeltaWithoutRemeasure` 只在首项不变、首尾可见项边界仍严格容纳
本次整数位移时走仅 placement 路径；`afterFrame` 此时读取绘制前的旧子项坐标，跨可见项边界的
同步 remeasure 才立即提供新坐标。每帧强制 `UpdateLayout` 会改变最近边的弹簧轨迹。
视口缩小时只追踪原先最大可见的焦点；用户已滚出视口的焦点不会把月份拉回。

`DateRangeMonthScrollTests`、`DateRangeKeyboardTests`、`DateRangeNavigationTests` 分别覆盖视口运动、焦点与翻月动作。非文字几何用例的通过范围不含真实日期排版。

## 年份网格的按需布局

年份网格与范围月历共用内部 `DatePickerLazyColumn`。年份按三列均分物理像素，余数分给起始列，行间距 16 DIP。初次展开时锚定显示年份的前一行，末端不足一屏则向前填充；方向键查找可临时创建下一行并滚入焦点。

`date-year-grid` 比较 LTR/RTL 的首尾滚轮、视口和年份位置。两端均在视口上缘裁切末页的首行墨迹；剩余字形差异独立于该裁剪。

## 日期与年份的状态颜色

固定 DatePicker.kt 的 DatePickerColors 为年份的前景、背景分别保有 animateColorAsState。日期前景仅在范围外保有动画，背景仅在当前日期为起点时保有动画。切入动画分支用当前目标初始化，退出分支释放动画并立即绘制目标；在同一分支内重定向复用 DefaultEffects 的 AfterFrame / Restart 语义。禁用的前景和选中填充分别复制 0.38 alpha，当天轮廓仍使用原描边色。年份使用独立的 selected / unselected token 和 SelectionYearLabelTextFont。

`date-cell-color` 在选择、反转和终点直接比较日期与年份节点的实际颜色。

## 宽度、日期列与高亮

本轮授权按固定 DatePicker.kt 的 DateEntryContainer.sizeIn 处理默认最小宽度。
原生 MinWidth 即使在宿主上限更小时也会扩展，故把约束放入共用模板的 DateEntryContainer。
`WeekDays` 和每一周的 Row 都按逻辑顺序测量，再安排 SpaceEvenly。DateColumns 以物理像素给出列位置。
单日视口已有水平边距，原先新建面板时清空 Margin 后动态令牌仍会在挂载时恢复，导致两侧日期向内偏 9 DIP。
现在只在范围列表的月份上绑定该边距。星期与日期都按桌面 Calendar 的周首日，窄名和读屏全称分别来自
DayOfWeek.NARROW 和 FULL，沿用 `scripts/ExportDesktopDates.java --check`。保留应用克隆 Culture 后设置的周首日。

范围条按固定 DateRangePicker.kt 的 `drawRangeBackground` 单独计算。首尾中心落在七等分的中点，
跨行从起点画到右边缘、从左边缘画到终点，跨月份按上游各保留半个间距。Avalonia 自行镜像整个面板。
`DayGridKeepsSevenColumnsSixRowsAndUsesIndependentCellDimensions` 保留原先格宽与行高的断言，
改正旧测试在换行处预留 2 DIP、用标签布局间距代替选区公式的预期。

## 日期与年份的反馈色（本轮授权）

固定 Day 和 Year 分别设置 Text 的颜色，外面的可选 Surface 仍取 `contentColorFor(containerColor)`。
旧主题仅打开交互，Surface 没有状态层画刷，导致即使 Hover 已进入也没有反馈。两种模板共用
`MaterialDateDayTheme` 的状态层样式。观察动画画刷的 Color，在背景无法映射到角色时回退到
单元外层的环境色，保留日期文字独立动画。`DateCellColorTests` 验证年、日、换色与取消选择。

在 `date-year-grid.wheel.ltr/rtl` 的 1664 ms 样本，(190,304) DIP 处的悬停从完全缺失变为
Core #D9D4DD / 本地 #DBD6E0。Core 裸根提供黑色，本地默认使用选择器 OnSurface，延续桌面环境色约定。
本地打开年份后可立即按方向键，首个获得焦点的选中年份现在也绘制焦点层。Core 该次没有自动聚焦，
所以焦点层所在区域仍有明显差异。保留可见焦点和原比较结果。

## 日历文字与范围标题（本轮授权）

`DatePicker.kt` 的 Day、Year 和 WeekDays 使用居中的 Text。原生日历模板采用 TextBlock 的行高、
对齐与默认抗锯齿，文字会偏离同字号 Material 组件。默认标题、月份、日期和年份使用
`MaterialTextBlock` 的物理行度量与灰度抗锯齿。字符串回收、模板优先级由 Text 目录的
`MaterialLabelPresenter` 统一。应用提供的控件和标题模板保持原路径。
独立标题可设置 `UseNativeLineMetrics`。相同 Roboto 的英语单日和中文范围标题落入原视觉阈值。

范围月份标题原来仅计算自身的 24 DIP，省略了父列 12 DIP 的水平边距，并且未使用已有的
`RangeSelectionMonthSubheadColor`。两份固定 `DateRangePicker.kt` 的 DateRangePickerContent
将间距放在整列，VerticalMonthsList 内另加 CalendarMonthSubheadPadding。依此把星期、列表及日期网格
的外边距收至整列，标题跟随列表，滚动命中范围同步缩窄。`DatePickerHeaderContentTests`
逐项检查起点、宽度与运行中覆盖。原先为补偿标题而调大的 `RangeMonthTitleMargin` 应撤销。

## 月份导航菜单和提示

MonthsNavigation / YearPickerMenuButton / IconButtonWithTooltip 在两个固定版本的这段实现相同。月份文字使用 navigationContentColor，尾部使用 24 DIP 的 ArrowDropDown 与 8 DIP 间距。展开时立即旋转 180 度并更换本地化动作名。年与日期切换提示取自 Core 的 DatePickerSwitchToYearSelection 和 DatePickerSwitchToDaySelection。仍以月份字符串作为按钮 Content，由模板呈现标签与箭头。上一个月与下一个月使用 internal/Icons.kt 的 auto-mirrored 矢量路径，复用 TooltipBox 和 PlainTooltip，切入年份时从树中移除提示锚点。MonthButtonHorizontalPadding 的默认值更新为固定 TextButton 的水平 12、垂直 8 DIP。

`YearPickerMenuButton` 使用 TextButton 的自然高度，48 DIP 交互占位内默认表面为 40 DIP。`MonthButtonHeight` 的 Auto 允许调用方覆盖表面高度。`date-month-navigation` 对照 LTR/RTL 提示及年份菜单动作；本轮授权将提示锚点在 56 DIP 导航行内垂直居中，并向标准图标按钮提供 OnSurfaceVariant 环境色，
消除上下月箭头上偏 4 DIP 和继承 OnSurface 的差异。双端固定 en-US 与 Roboto 的 320、400 DIP
用例中，标签宽高和中心、尾箭头、后月按钮中心、星期和日期首末列坐标全部相同。默认系统字体的
月份标签宽度 93 / 92 DIP 和相应箭头横坐标不同。保留默认字体选择，整图仍有字形等差异。

固定两仓的 `YearPickerMenuButton` 把外层 `LocalContentColor` 交给文字按钮，月份文字单独设置导航色。
本轮授权把原先直接取 OnSurface 的菜单前景改为实时观察选择器的 Foreground。自定义前景会同时影响下拉图标与按钮反馈，
月份标签和左右箭头仍由 OnSurfaceVariant 提供。裸根 Core 的默认黑色和本地主题前景差异继续保留。

## 可省略的标题槽和模式切换

固定 DateEntryContainer 只在有标题时施加最小高度；范围标题从 RangeSelectionHeaderContainerHeight 减 60 DIP。主标题与模式按钮分别保有自己的 padding，只有一个时分别靠逻辑起始或末尾。三槽都缺席时，分隔线也退出布局。ShowTitle 使应用可区分使用默认本地化标题与实际不提供标题。两个控件继续在运行时更新同一日历与输入控件。默认模板使用 IconButton、TooltipBox 和固定 internal/Icons.kt 的 Edit / DateRange 填充图标。范围主标题使用自身 TitleLarge token。

`date-header-variant` 覆盖单日及范围表头的槽组合。范围仅有标题时为 68 DIP，所有槽隐藏时为零。

## 日期输入布局（本轮授权）

原先按常用 360 DIP 宽度固定分配单栏 312 和双栏各 152，省略无错误时的辅助槽，以增大上边距补偿。
宽度改到 400 时单栏仍然只有 312，320 时双栏会溢出。固定 AndroidX 和 Core 的 DateInput.kt、
DateRangeInput.kt 均从上方留 10、两边各留 24 DIP。DateInputRow 在有限约束下填满单栏，
双栏先除掉间距再按 RowColumnMeasurePolicy 的等权规则分配物理像素。
奇数余量归第二个逻辑端点，RTL 由 Avalonia 镜像。动态改宽只重新排版，不重建编辑器。
显式有限宽度继续生效。没有有限约束时按字段自然宽度测量。
本轮授权补齐 fillMaxWidth 与 weight 的最小宽度约束。原先只在排列时拉伸，352 DIP 输入框的
错误提示仍按 280 DIP 折行，导致多出 16 DIP。DateInputRow 复用 ChildConstraints 将列宽
送入测量。显式宽度仍可变更和清除。回退本批会恢复错误的辅助文字换行。

DateInputTextField 即使没有错误也传入 supportingText lambda。这里给相同的槽提供空 Control，
不伪造读屏文字。非空错误由该槽绘制，扣除自身垂直内边距，另一栏保留自己的余量。
DataTemplate 与最小行高均沿用 TextField 主题。标题换行时，DatePicker.kt 的 Row 分别居中
带 padding 的标题与按钮，因此明确居中提示锚点，避免拉伸后按钮靠上。
`date-input-layout.dynamic.*` 中四个布局用例用同一 Roboto、调色板和未聚焦状态校验双向边缘、闰年输入及换行。
参考端编辑语义节点不包含开口标签顶部，捕获端以实际 ContainerBounds.Top 为起点。
回退宽度可覆盖原 token。要连同空槽和按钮对齐一起回退，可撤销本次日期布局提交。

### 日期输入的朗读名称（本轮授权）

固定 DateInput.kt 和 DateRangeInput.kt 将日期格式并入标签的 contentDescription。默认主题从
可见标签推导的名称在占位符隐藏后缺少格式。现以 Template 优先级设置完整名称，保留原生 Edit、
Placeholder 和调用者的显式命名。date-input-layout 的四个场景直接读取两个平台的无障碍信息。
DateInputFocusTests 另检查德语格式与移除应用覆盖值。真实读屏软件如何组合占位符仍需设备验证。

## 日期输入焦点

固定 AndroidX 和 Core 的 DateInputTextField 使用 LaunchedEffect(Unit)，当 focusRequester 非空时，等待 MotionTokens.DurationMedium2 再请求焦点。DateRangeInput 仅将它传给开始字段。本地通过 AutoFocusInput 选择自动请求，通过 TryFocusInput 将显式请求交给当前原生编辑器。附加到视觉树时建立可取消的子作用域，卸载时释放；普通 300 毫秒等待独立于动画速度。

`date-input-focus` 对照两个选择器的首次自动请求、显式请求和重挂，读取各端原生编辑器的焦点。`date-picker-state` 另覆盖恢复后的月份、选择、年份和模式。初次挂载待主体就绪再启动 AnimatedContent。

### 打开期间切换区域与模式

区域改变时替换当前显示模式对应的日历内容。`AnimatedContent` 在复用动画键时仍要替换展示实例并重新测量，翻月动作、月份和朗读说明才能跟随区域。回归入口为 `animated-content-key.replace`。

切换日期状态或显示模式会替换输入框。本轮授权将旧字段的延迟聚焦取消提前到切换时。
退场动画还可能保留它，等卸载才取消会使旧字段在 300 ms 期限抢走焦点。
自动聚焦和手动请求的公开入口不变。

### 日期选择与草稿（本轮授权）

DateInput.kt 的 onValueChange 同步上报有效选择，外部日期变化则由每个端点自己的
LaunchedEffect(initialDateMillis) 处理。原实现用延迟送达的 TextChanged 等待原生选区落定，
此时程序写入标记已经解除，导致只读回显也能把不可选日期从状态清除。切换模式还可能先于最后一次有效提交。
现以同步 TextChanging 接受用户编辑和 IValueProvider 写入。
回调期间替换状态或日期时，已过期的校验结果不再设置错误或提交选择。
原先另存被拒绝的日期，切换格式化器时单独枚举并重写错误文字。应用格式化回调可以替换状态，
导致枚举抛错或旧文字覆盖新日期。本轮授权删除这份缓存，切换格式化器走相同的只读校验。
若仅改变格式化器则采用新提示，用户编辑仍生效。回退此项会恢复独立缓存及其重入风险。

输入控制器记住上一次同步的 DateRange。外部更新只改写变化的一端，选区和草稿分别归本地字段。
固定 Core 对新 null 不写文本。本地保留显式清空已选值时清空对应字段的行为，避免沿用上一条数据。
更换整个 State、Culture 或切换模式重新初始化输入。改变可选规则只更新合法性，不替用户提交草稿。
外部选择仍按 DatePickerStateBase 的年份和区间规则归一化，日期谓词只阻止用户选择并提示不可用。
直接绑定和共享状态均由 DateInputEditingTests 检查。回退此行为可独立撤销本批次，恢复异步上报时
需要重新评估模式切换与写回风险。


单日、范围开始和范围结束编辑器均向原生输入客户端请求数字、关闭建议并指定 Done。固定桌面 Core 与本地的 Enter 都在当前编辑器消费，焦点保持在当前日期字段。date-input-focus 双端记录动作、焦点和外层收到的 Enter 次数。

<a id="桌面默认日期标题2026-11-30"></a>

### 桌面默认日期标题

默认已选日期使用固定 Core 的本地化 MEDIUM 格式；单日、范围端点及禁选日期错误共用同一入口。自定义 DateFormatter 优先，其 null 和空字符串结果分别按调用位置处理。

本轮授权用[参考 JDK 导出工具](../../../../scripts/ExportDesktopDates.java)统一两条日期路径。旧 ISO 表未读取
Unicode 地区覆盖和显式历法；.NET 的 Y 格式也会重排年月或多加纪元。固定 Core 的
`PlatformDateFormat.desktop.kt` 对默认大标题和朗读描述用 `DateTimeFormatter.localizedBy` 的 MEDIUM
和 FULL，对导航与输入使用 `LegacyCalendarModelImpl`。年月使用 LLLL yyyy，数字输入的字段顺序来自 SHORT。
两者按同一有效地区查表，各自选择历法。显示时按日本纪元起日、佛历偏移、民国纪年前后和
乌姆古拉月首换算，公历星期不变。固定 JDK 对 fr-BE 的和历两种格式都返回空串，
fr-CH 民国历仅 MEDIUM 为空。本轮授权逐样式跳过这些空区域模式，沿地区父链保留语言和历法，
避免当前选择和读屏描述丢失。Galician 非 ISO 的 FULL 使用周所属年份。JDK 没有该历法或
日期超出其定义域时使用基础区域的 ISO 显示，保留数字系统。日历网格与选中值仍为 DateOnly。

在仓库根用参考 JDK 执行 `java scripts/ExportDesktopDates.java --check` 核验 CLDR 47 的六张表。
去掉参数才会更新。运行时不调用 JDK，扩展历法表按需读入。授权文本随 NuGet 包收录于 licenses/DesktopDates.md。
`DateTimeEntryTests` 覆盖日语改元、民国前、佛历、乌姆古拉历的 1900/2100 边界、地区与周所属年。
`date-header` 跟踪标题、详细描述和排版；非拉丁文字在不同平台仍可能有字形及行高差异。

日期输入在解析时归一化 Unicode 十进制数字，编辑器保留用户实际键入的字符。默认选择、月历日数、年份网格、年份导航描述和年份范围错误按区域显示数字。ar-EG 在单日及范围两个端点的双端自动化写入中得到相同的草稿和选中日期；旧捕获时钟未控制原生光标。日期焦点和模式切换现使用[受控的原生计时器](../../../../tests/VisualParity/DECISIONS.md#原生计时器与主动绘制本轮授权)。
原帧保留闪烁和光标颜色，英文范围、重新挂载、阿拉伯文单日和两种模式切换的重复采集稳定。默认主字体没有在这些用例中统一，跨端字形及部分高度仍有差异。

桌面 Core 的数字输入委托 JDK SimpleDateFormat。普通 ar-SA、fa-IR 采用公历与区域数字。
th-TH 默认和显式佛历使用佛历数字年份。本轮授权保留八位编辑器的公历年份用于和历输入。
固定 JDK 的日语 yyyy 在 2019-05-01 生成「元」且不带纪元，无法在八位纯数字里往返。
本地继续把 2019 写作四位数字。两种入口共用同一规则，避免误改用户日期。
Android 的 java.time 和 legacy 分支单独对待。

### 日期键入（本轮授权）

DateInput.kt 的 onValueChange 只接受最多八位数字。日期输入沿用本地支持的完整地区格式粘贴，
如 en-US 的 `02/29/2024`。文本、自动化值及原生撤销仍使用带分隔符的表示。
原来仅在 CoerceText 补分隔符以便保留原生撤销。Avalonia 12.1.5 的 HandleTextInput
先截断 MaxLength 再处理文本，还会把未格式化的提案直接写回呈现器。连续输入
`02292024` 可变成 `02/92/2402`。粘贴 `02/29/2024x` 会误选前十个字符。

DateInputTextBox 复用 StateTextField 的整次输入过滤、剪贴板、撤销和自动化路径。
DateInputFormat 统一校验、格式化以及 DateVisualTransformation.originalToTransformed 的下标。
按键左右移动一个数字，Shift 保留锚点。经过分隔符时原生删除一并带上相邻数字。
Text 属性直接赋值和原生键盘删除仍经 CoerceText 格式化。MaxTextLength 只用于提示。

之前只读 onValueChange，以为输入未满八位就没有错误。固定两仓的 rememberSaveable(text)
在重新组合时还会校验每个非空值。固定 Core 的 `date-input-layout.dynamic.typing` 实测七个
前缀和两次删除都有 Error 语义与提示。空值不报错。原 DateInputEditingTests
断言据此改为检查格式错误及具体的 MM/DD/YYYY。22 步回放使用相同的键序列，按原始数字计选区，
另外比较实际显示、焦点和日期。此前多停一次分隔符导致最后的日期从 2 月 29 日变成 22 日。
DateInputTypingTests 另验三种地区格式、同步事件、剪贴板和撤销。撤销本批即可恢复旧输入实现，
会一并恢复截断、无效显示与选区偏移的风险。

桌面 Core 的 PlatformDateFormat.delegate 指向 LegacyCalendarModelImpl，使用关闭宽松模式的
SimpleDateFormat。相邻数字字段中只有最后一项允许少写。原来严格要求八位才解析，导致
`02/29/20` 和 `2024/02/2` 均报格式错误。用参考 JDK 和固定 Core 捕获复核后，前者对应
公元 20 年，在默认年份范围外。后者能解析为 2024 年 2 月 2 日，允许选择时没有错误。
两者都只影响提示，满八位才能上报日期。控制器只在内部为非空的短末项补前导零，不改原文。
回退本批可恢复统一格式提示，不影响八位提交规则。Android 的新日历解析器未用作桌面依据。
