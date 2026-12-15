# AppBar 实现说明

本文面向维护者；使用入口见 [README.md](README.md)。固定基线以
[upstream-baseline.json](../../../../docs/upstream-baseline.json) 为准：
AndroidX `919e948eaa351c590e7e6fc89d4014fad7a6e78c`（Material3 1.5.0），
Compose Multiplatform Core `81dc27113bb08670ce8db88a70bdb2bff2328c06`（v1.13.0）。
默认逻辑对照 AndroidX，桌面输入与平台实现对照 Core，不用浮动 HEAD 替代。

## AppBarRow / AppBarColumn

`AppBarOverflowIndicator` 对应固定 `AppBarDsl.kt` 的同名公开函数；两仓固定实现相同。
组合现有 TooltipBox、PlainTooltip 和 IconButton，显式绑定现有 AppBarMenuState，不从 DataContext 隐式查找状态。
默认行/列模板也使用该入口。内部 MoreVert 路径直接翻译固定 `internal/Icons.kt`，不再使用字体图标代替。
Shape 与 InteractionSource 转发已有能力；四个可空颜色属性表达 IconButtonColors 的四个通道，
空值保留透明容器及环境内容色关系，禁用默认 alpha 是替换而非相乘。点击读取当时的 MenuState，
换模板退订旧按钮，卸载的 Tooltip/交互源清理由已有组件负责。
固定上游 enabled 只交给内部 IconButton。Avalonia 默认会把包装层 IsEnabled 传播到 Tooltip，
因此该非交互包装层的 IsEnabledCore 保持 true，并将 IsEnabled 显式转交按钮；颜色读取按钮实际启用状态。
包装层无激活动作，真实按钮提供 disabled 自动化语义；祖先禁用仍按 Avalonia 继承禁用整个组合。

`Description` 可覆盖默认英文提示。`AppBarOverflowIndicatorTests` 和 `appbar-overflow-indicator` 检查禁用、四通道颜色、模板及交互源替换。按[交互源换绑决定](../../../../docs/DECISIONS.md#60-交互源换绑的提交时机本轮授权)，
内层 IconButton 保留换源当帧的旧波纹。禁用按钮仍允许悬停显示提示，但按下后不再误触发第二次进入。
[TooltipBox](../Tooltip/INTERNALS.md) 统一命中和捕获的父级并在帧末更新目标。双向的
disabled-hover 场景含实际英文文本、禁用点击及 512ms 退出帧，均在原容差内。

固定基线的 AppBarRow.kt、AppBarColumn.kt、AppBarDsl.kt 在 AndroidX 与 Core 的 Git blob
逐一相同。`AppBarOverflowLayout` / `AppBarItemsPanel` 对应 `OverflowMeasurePolicy`：
先预留指示器主轴尺寸，内容按完整 loose constraints 逐个测量，在第一个不合适的项目处停止；
最后一个项目可取回预留空间。MaxItemCount 保留源码的 `i == maxItemCount - 1` 分支，
不额外限制成正数；0 / 负数因该分支不命中而只受尺寸限制。像素舍入消费现有 MathUtils。
行和列仅交换主 / 交叉轴，使用 Avalonia 的 RTL 子树镜像对应 placeRelative。
当栏的约束小于指示器时，上游仍以预留尺寸测量指示器，栏自身尺寸服从约束，指示器可画到栏外。
主题明确关闭 TemplatedControl 默认裁剪以保留这条边界行为。

AppBarRow / AppBarColumn 采用 ItemsControl、三种项目和受控菜单状态。AppBarAction / AppBarToggleAction 的
图标采用 Icon / IconTemplate；独立 IconToggleButton 作为 IconButton 家族保留 Symbol。
上游 DSL 映射到 Items / ItemsSource / ItemTemplate，数据模板根为 AppBarItem；没有第二套
项目模型或命令系统。两端呈现必须分别生成，避免一个 Avalonia Control 拥有两个视觉父节点。

`AppBarSlot` 包装原生生成容器：不放置的项目隐藏包装层，内容仍可测量并保持原始 IsVisible。
这样隐藏项目不参与输入、Tab 或 automation，扩大尺寸时仍能重新测量原树。
Avalonia 无 Compose intrinsic API；指示器按交叉轴原约束、主轴无界测量其 DesiredSize 作为预留，
最终再按剩余约束测量。自定义内容的显式 Width / Height 仍遵循 Avalonia 的强制尺寸语义；
需要 Compose `size` 的受约束首选尺寸时，应通过原生 MeasureOverride 表达。测试用同义首选尺寸
内容，不用显式 Width / Height 的溢出画面冒充 Compose size()。

菜单复用独立 DropdownMenu 的定位、退出保留、真实输入与动画。不复制弹层或动画引擎。
溢出后缀在布局变化时更新，即使栏最终 DesiredSize 相同也更新菜单。释放菜单内容前先解除
Content / ContentTemplate，避免旧的 detached presenter 保留直接 Control 的视觉父节点。
模板替换解除旧 MenuState 订阅及菜单内容，状态对象属于栏实例，重挂后可恢复显示目标。

便捷动作的菜单内容为 baseline 纯文字 DropdownMenuItem，上游 toggleableItem 在菜单中也
不绘制勾选或图标。事件与 Command 执行后再 Dismiss；回调抛异常时不抢先关闭。
底层 Button 保留原生 CanExecute 订阅，但通过内部只转发 CanExecute 的 ICommand 避免原生
Click 之后再次执行命令。自定义菜单不隐式关闭。状态变更通知由调用方写回，模板不自动切换。

便捷动作和默认指示器的 Standard 颜色使用实际 ambient 前景；toggle 选中使用 Primary，
禁用使用 ambient RGB 与 disabled opacity。颜色是固定 IconToggleButtonColors 的
rememberUpdatedState 路径，不添加颜色动画。ripple 的调用在图标内容色 provider 外，因此
选中时 ink 仍读取父级 ambient，不随图标变为 Primary。状态层和 ripple 复用已有 MaterialSurface /
MaterialInteractionController；独立 IconToggleButton 的 Checkbox automation 请求同一受控回调。
原有 IconButton 四主题没有因此整体迁移 ambient 颜色策略。

验证入口：AppBarOverflowTests、Fixtures/AppBarOverflow.axaml；VisualParity 的
AppBarOverflowCases（appbar-overflow）和 IconToggleButtonCases（icon-toggle-button）。
用例独立调用真实 Compose AppBarRow / AppBarColumn / IconToggleButton，覆盖两轴、RTL、
尺寸/数量边界、运行中缩放、开闭、反向、外部关闭及受控回调。非文字图形参与正常布局，
菜单动画沿用真实 DropdownMenu；字体图标的矢量替代仅用于测试绘制，不修改产品模板尺寸。

真实桌面输入、屏幕阅读器、文字栅格及任意模板的 intrinsic 等价性需专项验证。

## 顶栏和底栏职责

主要入口是固定提交的 [AndroidX AppBar.kt](https://github.com/androidx/androidx/blob/919e948eaa351c590e7e6fc89d4014fad7a6e78c/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/AppBar.kt)
及 [Core AppBar.kt](https://github.com/JetBrains/compose-multiplatform-core/blob/81dc27113bb08670ce8db88a70bdb2bff2328c06/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/AppBar.kt)。
下文 Material3 路径均以 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/` 为前缀。

固定两端的 AppBar.kt 内容相同，桌面拖动的输入分支另对照 Core。

| 上游符号 / 文件 | 本地职责 |
| --- | --- |
| TopAppBar、CenterAlignedTopAppBar、Medium/Large、Flexible、TwoRows 入口 | [TopAppBar.cs](TopAppBar.cs)、[AppBarTopLayout.cs](AppBarTopLayout.cs)、[AppBar.axaml](AppBar.axaml)：槽、标题树、测量/摆放和视觉桥接 |
| BottomAppBar、FlexibleBottomAppBar | [BottomAppBar.cs](BottomAppBar.cs)、[AppBarBottomLayout.cs](AppBarBottomLayout.cs)：动作/FAB/自定义内容、排列与隐藏布局 |
| TopAppBarState / BottomAppBarState、行为配置基线 | [AppBarState.cs](AppBarState.cs)、[AppBarTokenSource.cs](AppBarTokenSource.cs)、[组件 Token](../../Tokens/MaterialTokens.Comp.AppBar.cs) |
| ScrollBehavior、settleAppBar | [AppBarScrollBehavior.cs](AppBarScrollBehavior.cs)、[AppBarDirectDrag.cs](AppBarDirectDrag.cs)、[AppBarVerticalGesture.cs](AppBarVerticalGesture.cs) |
| nestedScrollConnection、显式嵌套分发 | [自定义正文分发](../Scaffold/Scrolling/AppBarScrollScope.Dispatch.cs)、[栏消费逻辑](AppBarScrollBehavior.cs) |
| 本地原生滚动接入 | [AppBarScrollScope.cs](../Scaffold/Scrolling/AppBarScrollScope.cs)、[AppBarSmoothScrollConnection.cs](../Scaffold/Scrolling/AppBarSmoothScrollConnection.cs)：主视口筛选、接入/释放与布局衔接 |
| 本地合成参与者 | [AppBarScrollParticipant.cs](../Scaffold/Scrolling/AppBarScrollParticipant.cs)、[AppBarCompositionVisuals.cs](AppBarCompositionVisuals.cs)：DIP 事务与物理状态桥接、合成输出 |

<a id="配置组织试点2026-10-05"></a>

## 主题配置

Top 使用 Background 与五个独立颜色槽。Background 为 null 时透明，非纯色配置报错；Bottom 的 Surface 接受画刷。高度、Padding、Insets、排列、排版与运动默认值通过主题 Setter 提供。由 `TopAppBarColors` 或独立 Spacing 迁移的调用方改用对应属性及 `MaterialHorizontalArrangement`。

Top 主题通过变体伪类和 `:subtitle`（Subtitle 或 SubtitleTemplate 非 null）选出一个内部 DefaultExpandedHeight。
主题把它绑定到 ExpandedHeight 的主题优先级；用户 Style / Binding / LocalValue 仍由 Avalonia 合并。
这个内部值还用于上游指定的 NaN / 正无穷（FlexibleBottom 另有非有限 / 非正）规范化，保留原输入，
不是一般性的用户选项回退链，也没有新增只读公共 Effective / Actual 属性。负无穷 Top 高度仍触发原有有限值检查。
底栏变体默认值与居中标题对齐通过主题内部 MultiBinding 选择候选 Token。局部
AppBarVariantDefaultConverter 只表达这两种类型条件，避免伪类 Setter 的 StyleTrigger 优先级压过普通用户 Style，
同时保留原组件族 StyleKey；未新增公共 Options 或变体主题切换 API。

完整示例：AppBarTokenSource 提供 MediumFlexibleWithSubtitleExpandedHeight = 136 → 控件有副标题事实 →
主题 :medium-flexible:subtitle 选择该 Token → 默认 ExpandedHeight = 136 → AppBarTopRow 计算两行几何。
局部 ExpandedHeight = 180 由 Avalonia 覆盖主题；滚动偏移只改变呈现高度，ClearValue 后恢复当前主题选择。
颜色、排版和颜色动画基线保留 TokenRef，不在 TokenSource 中解析成实例快照。

挂载时 behavior 按栏或 Scope 读取系统 motion Token，未挂载使用 Expressive 默认值；显式 spec 和 null 由 behavior 持有。若要将动态 snap 也迁入主题属性，尚需确定动画配置 API 与 behavior 的职责。

## 槽、标题与布局不变量

本轮授权改由共享文字读取器取得展开标题和副标题可见内容的末基线。
此前只看第一个文字后代，测得 0，漏掉了实际在 29 DIP 的复合末行。
按固定 `AlignmentLine.kt` 在列内累加已测高度后取最大值，无基线才按 `AppBar.kt` 使用 0。
测量时只计算一次可容纳的底部留白，普通排列与合成表达式共用。
见 `ExpandedRowPlacesTheLastVisibleTitleLineWithinTheAvailableHeight` 和 `TitleBottomTokens_PreserveVariantSelectionAndUpdatePlacement`。

`Items / ItemsSource / ItemTemplate` 是动作行；`NavigationIcon`、`Title`、`Subtitle` 及对应模板是独立槽。
标题 Left/Right 表达逻辑 Start/End，Center 根据整栏宽度对齐再避让两侧槽。
动作沿上游 Row 的剩余宽度逐项测量。双行控件生成独立的标题树；直接 Control 须另提供折叠 Control
或生成模板，一个 Control 不能同时占据两行。

未设置 `CollapsedTitle / CollapsedSubtitle` 时回退到展开数据，显式 null 清空折叠槽。
未设置折叠模板时回退到展开模板，显式 null 取消模板回退。显式 null 的数据也取消隐式模板回退，
但可显式提供处理 null 的折叠模板。规则根据属性的实际有效值，支持 Binding、Style 和 ClearValue。

普通 Medium/Large 上游入口没有副标题；副标题及可选对齐对应带副标题的 Small、Flexible、TwoRows。
双行控件的 ContentPadding 不改变其固定双行布局。Standard 小栏/折叠行 64 DIP，Medium 112、Large 152；
MediumFlexible 112/136、LargeFlexible 120/152（无/有副标题），TwoRows 默认同 MediumFlexible。
双行高度须有限且展开高度不小于折叠高度；NaN/正无穷按上游未指定高度使用默认值。
Compact 使用同一套变体选择和布局，折叠行通过 `TokenRef` 跟随小栏的 44 DIP 高度。滚动范围取实际测量结果，包含较大字号撑高的标题。变体和显式高度回归见 `AppBarDensityTokenTests`。

Automation 将栏与标题声明为 Group；fraction < .5 只暴露展开标题，否则只暴露折叠标题，
导航/动作保留普通控件语义。上游 heightOffsetLimit 是普通字段，其 onSizeChanged 写入不主动使标题失效；
后续被观察的 offset 或配置更新才重读标题 fraction，容器 drawBehind 可当前帧读取新值。
Avalonia 对外仍保留上限属性通知，组件内部观察范围遵循上游。

### 极小标题透明度（本轮授权）

固定两仓的 `AppBar.kt` 都在 graphicsLayer 上使用上行三次贝塞尔曲线和下行的 1 − fraction。
Core 的 `SkikoGraphicsLayer.updateLayerProperties` 把浮点值传给 `SkPaint.setAlphaf`。
Avalonia 12.1.5 的 `ServerCompositionVisual.HandlePreGraphTransformClipOpacity`
会跳过有效透明度不超过 0.003 的节点，实际的 8 位表面上可能仍应有一个 alpha 单位。
旧版 UI 先画 1×1 的 VisualBrush 遮罩，额外合成导致浅色和深色都少一级。合成线程会直接漏画。

[TopAppBarAppearance](TopAppBarAppearance.cs) 由布局和合成参与者共用，集中两行标题透明度和容器目标色。
只把剔除区间内的透明度换算为 BGRA8 的实际 alpha，其余保留原浮点值。两端都用标题父级的整组透明度，
不改标题的语义切换、状态和命中。回退可恢复 `AppBarTitle.SetLayerAlpha` 和原合成绑定，但会重新出现上述偏差。

`CompositedTitleRetainsSubByteAlphaWhenRebasedAndDetached` 独立用 Skia 的浮点 SaveLayer 对照，
逐字节比较普通布局、合成输出、布局重定位和解除合成。另见 `appbar.static.collapse.medium.0.14` 至
`0.175` 和 `0.16.dark`，六例在 Windows 8 位光栅端与固定 Core 原图相同。
未推断 HDR、高位深表面、额外的祖先透明度或其他后端的结果。

### 底栏内容和排列

Bottom 默认动作项与可选 `FloatingActionButton / FloatingActionButtonTemplate`；FAB 顶部留 8、末端留 12 DIP。
CustomContent 或其模板非 null 时替换整个动作/FAB 区域，保留外部 padding、insets、背景、tonal elevation
与隐藏布局。默认槽保留数据，失活时不参与布局、输入、Tab 或 automation，清空自定义槽后恢复；模板优先。
Standard 的 Bottom 高度为 80、逻辑 padding 4/4/4/0，Flexible 为 64、16/0/16/0。Compact 的对应高度为 48 和 44 DIP，继续在指定高度内分配留白，Insets 单独计入滚动范围。
HorizontalArrangement 消费共享 MaterialHorizontalArrangement，包含逻辑/绝对方向、带对齐的正负间距和自定义算法。自定义根自行决定内部排列。Flexible 继承基础槽；上游 Flexible 入口的 FAB 可放入自定义内容。

隐藏底栏按上游缩小外部布局盒、在 (0,0) 放置完整 Surface；浮置栏可画到布局盒之外，Scaffold 停靠由窗口边缘裁剪。
顶部直接拖动执行 heightOffset += delta，底部执行 -= delta；释放速度保留上游传入 settle 的原符号。
WindowInsets 是物理 left/top/right/bottom Thickness。主题按两个 Defaults 分别选 Horizontal + Top 和 Horizontal + Bottom。ContentPadding 为逻辑 start/top/end/bottom。
整数布局使用实际 density，MaterialWindowInsets.ConsumePadding 扣除祖先已消费的 inset。

## 物理正文与合成连接

Scaffold 暴露模板实际生成的顶栏和底栏。AppBarScrollScope 只选择所属正文中的唯一主视口，
PresentedAppBars 记录连接对应的 Scaffold 和实际栏控件，复用行为对象时也能发现控件替换。
控件的模板可独立更新，连接另行检查当前顶栏和搜索栏的呈现器。

Material 的 ScrollViewer 主题使用 SmoothScroll presenter。
[主库项目](../../Material3Expressive.csproj)通过 ProjectReference 使用[仓内 SmoothScroll 模块](../../../../modules/SmoothScroll.Avalonia/README.md)。
恢复方式与中央版本见[公共接入](../../../../docs/GETTING_STARTED.md)。
职责与批准依据见[普通物理滚动与 AppBar 的合成接入](../../../../docs/DECISIONS.md#18-普通物理滚动与-appbar-的合成接入)。

指针、直接滚轮与惯性帧经过 SmoothScroll 增量入口，按 pre → 正文 → post 分配。
内部事务用正向 DIP 表示内容向前滚动，公开 AppBar 状态仍为负向折叠的物理 px；
顶栏只消费实际变化量，剩余量同帧给正文，底栏只观察正文消费量。
正文触摸和笔惯性由 SmoothScroll 采样 [§50 的共享样条](../../../../docs/DECISIONS.md#50-嵌套正文的纵向释放)。
本轮授权调整释放顺序。旧路径只在合成端 idle 启动两个互不相干的 spring，自定义规格会使整个视口断开。
固定 AndroidX 与 Core 的 `NestedScrollNode.onPostFling` 依次等待内层和外层。
现在等最后一笔正文快照到达后，物理视口只调用[当前作用域的后置阶段](../Scaffold/Scrolling/AppBarScrollScope.Dispatch.cs)。
底栏先取得余速，再由搜索或普通顶栏接收剩余量。各行为的衰减与吸附使用窗口时钟和实际规格，包括显式 null。
其他参与者由协调器遍历，避免同一父层重复调用。新输入、换绑、卸载仍会取消旧动画。
原生滚轮没有上述释放事务，保留合成 spring。自定义规格不进入合成线程，直接拖动栏沿用独立 UI 路径。
回退可恢复只允许内置 spring 的连接检查和合成端独立吸附。验证见 `ConnectedViewportSettlesBottomBeforeTopOnTheWindowClock`
和 `app-bar-viewport.touch.{linear,default}`。

本轮授权统一复用 [AppBarFractions](AppBarState.cs)。平滑滚动的增量仍以 double 处理，
计算外观和决定吸附时才按公开状态的单位分别还原为 float 再求比例。普通上下栏用物理像素，
搜索栏按已确认的本地契约使用 DIP。顶栏按固定 `TopAppBarState.overlappedFraction` 先加偏移再除上限，最后从 1 扣除。
旧合成路径直接算绝对值比率，120px 的栏移动 1.2f 时会发起一次不该有的换色。单行栏严格超过 0.01f 才换色。
吸附则在 0.01f 开始，恰到 0.5f 时目标为隐藏端。搜索栏单独保留衰减前的比例，应用栏直接拖动在衰减后重读。
本次修复不改变正文消费量或动画单位。回退可恢复参与者内部的 double 判定。
验证见 `CompositorUsesTheStatesFloatOverlapAtOnePercent`、`CompositorSnapMatchesTheFloatThresholdsOnBothBars`。

合成端活动 spring 捕获启动密度，整个求值过程用同一比例把物理像素还原为 DIP，绘制量化用当前密度。搜索栏显式 spec 使用单位比例 1。`SearchScrollEdgeTests` 在 compositor 线程覆盖运行中改变密度。

栏高、标题位置/透明度、背景色、正文位置与裁剪视口由同一组合成输出驱动；
底栏关联 FAB/Snackbar 位置随动。UI 恢复后更新真正 Measure/Arrange、ContentPadding 和 ScrollViewer.Offset；
新 UI 布局是下一次合成补偿基准，不能把栏位移写进正文 Offset。

Avalonia 12.1.2 的桥接包括首次 expression 主动求值、停止后恢复客户端基准、
绑定前同步原生 Size/Opacity、动态纯色 visual 重绘失效。升级框架时必须重验，不把版本行为当成永久保证。

连接条件及失效边界：

- Scope/栏引用同一个内置 behavior，标准栏模板。正文释放支持默认、自定义规格或 null
- 唯一的物理主 ScrollViewer 位于标准 Scaffold 正文，正文根填满屏幕并消费 ContentPadding；正文内可有独立滚动器
- 无祖先 ScrollViewer、额外正文变换或主正文原生 snap points；多个主候选不能按遍历顺序任选
- 逻辑主正文、嵌套 Scope、自定义 behavior 与其他正文结构暂不自动联动，正文仍由原 presenter 滚动
- Scope 不改写主题/模板；自定义模板的实际 SmoothScroll presenter 满足同样布局条件也可接入。
  owner 内容使用 TemplateBinding，模板退出时应解除归属；参见 [ScrollViewer](../ScrollViewer/README.md)
- 模板、行为、内容切换及 detach/re-attach 重建并释放连接；正文内部滚动器及 Scaffold 栏/覆盖槽不参与主正文选择

Scope 仅在挂载时订阅三个 behavior，卸载释放、重挂订阅当前实例。回收、重挂与滚轮边界由 `SearchScrollEdgeTests` 覆盖。

内层滚动器自己滚动不驱动外层栏，到边界后的下一笔滚轮按 IsScrollChainingEnabled 冒泡；
触摸保持 SmoothScroll 捕获接力。单笔跨边界剩余量与已启动惯性余速不额外分给父层，
内层列表/编辑区保留逻辑单位、虚拟化与编辑输入。
CanScroll / IsScrollingContentAtStart 属性在 UI 输入前和布局时捕获，UI 忙碌时沿用最后快照。
Offset、键盘、BringIntoView、滚动条与程序化定位动画不进入 pre/post。

## 直接拖动与测试协议

### 鼠标拖动期间的布局更新

固定 Core 在布局变化后重用上次鼠标位置和时间，HitPathTracker 根据命中路径上的局部位置变化决定是否派发移动。Avalonia 的 SceneInvalidated 只重新命中悬停目标。2026-11-30 维护者确认在 AppBarVerticalGesture 处理已捕获鼠标的布局更新。识别器保存最近一次实际移动的根坐标、时间和按下来源。布局后，该位置在手势目标或按下来源中的局部坐标改变时，同一个速度追踪器重新采入原位置和原时间。只改变高度且两个局部位置均保持时跳过采样。释放、失去捕获、取消及卸载时解除订阅。触屏和笔继续使用原生轨迹。

`pointer-velocity` 覆盖移动/静止目标、反向、停顿及同时间戳。快速释放时中型顶栏的物理位置仍有 Float 量级的数值差异。

标准 Scaffold 的 PART_ScrollScope 自动引用呈现栏的 behavior。顶部提供 Pinned/EnterAlways/ExitUntilCollapsed，
底部 ExitAlways。状态为物理 px、速度 px/s；尺寸和 Avalonia Offset 为 DIP/原生逻辑单位。
`EnterAlways` 对应 `AppBar.kt` 的 `EnterAlwaysScrollBehavior`，正文起点由主视口或显式 `IsScrollingContentAtStart` 提供。
上游已弃用的 `reverseLayout` 重载调用独立的 `LegacyEnterAlwaysScrollBehavior`，本地没有该兼容入口。
默认 fling 从挂载的栏读取 density，snap 从 Material motion token 解析。独立 spec 属性允许
分别传 null 禁用 decay/snap。求解使用仓内 ComposeAnimation，spring 参数保留上游 Float 精度。

直接拖动栏使用共享 [PointerSlop](../../Foundation/Input/PointerSlop.cs) 处理纵向距离，到达阈值开始采样，释放时调用 behavior 的 settle。
AppBar 与 Rail 共用 LSQ2 速度追踪器。TouchExplorationEnabled 由宿主接入辅助服务，只禁用底栏直接拖动和
隐藏布局，正文滚动联动保留，对应上游 activeScrollBehavior 范围。

自动连接与合成路径由 AppBarSmoothScrollTests / AppBarCompositionTests 验证。自定义视口通过本类的显式分发入口交付位移与速度，见[自定义滚动正文](#自定义滚动正文)。

<a id="xaml-behavior-与自动连接2026-10-06"></a>

## XAML behavior 与自动连接

维护者确认合并抽象基类与 Default 实现为两个 sealed StyledElement 类型；ProvideValue 返回自身，
Mode 字面量 / Binding 使用构造器重载与 ConstructorArgument，其他属性走 Avalonia 原生绑定。
State 使用 DirectProperty 和每实例默认值，不把可变 State 放进静态属性默认值；null / 未就绪绑定保留默认实例。
栏唯一持有 behavior 的逻辑父关系；Scope 只引用它，避免破坏 DataContext / 资源继承。

动画属性使用真实默认规格实例区分默认配置与显式 null，内部按引用识别默认配置并在使用时解析当前栏主题 / density。
这使 null、Binding 和 ClearValue 都产生正常属性通知，避免用 IsSet 加 null 默认值时无法观察默认→禁用的变化。
Snap / Fling 各自判断，Mode 切换保留显式规格。

Scope 按最近所有权边界筛选正文，仅连接自身 Scaffold 的正文槽。标准 Scaffold 在模板中创建 Scope，
OnApplyTemplate 提供宿主和实际 ContentPresenter；连接读取 presenter.Child 的 AppBar，兼容数据模板根栏。
外部 Scope 不抢占内部 Scope 的正文。自定义宿主可显式分发滚动。
替换 State 时 chrome 与连接释放各自捕获的旧 State 订阅；Mode / spec 变更取消旧动画并刷新配置；CanScroll 变更只结束受影响的合成栏吸附，
CanScroll 和起点覆盖不打断正文惯性或直接拖动。
更换 Scaffold 模板释放旧 Scope 的宿主与 behavior 引用。原物理状态、测量和滚动消费算法保持不变。

## 已确认选择与未决范围

双行标题采用独立内容/模板，是因为 Avalonia Control 不可有两个父节点；未设置、显式 null 和 ClearValue
分别保留回退、清空和恢复默认语义。Bottom 的自定义内容替换动作/FAB，但不改变外围背景、Insets 与隐藏布局。
原生滚动接入见[AppBar 接入决定](../../../../docs/DECISIONS.md#17-appbar-与原生滚动接入)与[合成决定](../../../../docs/DECISIONS.md#18-普通物理滚动与-appbar-的合成接入)。

双行入口的 CollapsedHeight 与 ExpandedHeight 都保留固定 AppBar.kt 的 NaN / 正无穷默认值语义。
主题分别提供 DefaultCollapsedHeight / DefaultExpandedHeight，布局只消费归一化值，不写回公开配置。
资源覆盖继续更新默认值，有限性与展开不小于折叠的检查在归一化后进行；负无穷不作为默认值。

本轮授权接入合成缩放。以往 `AppBarScrollConfiguration` 保存 UI 侧换算的 Extent，
正文先缩放、后折叠时，过时长度会让正文提前触底。现在内容高度只取合成线程
`ScrollMovementContext.ScaledExtent`，应用栏只计算与槽布局同步的实际视口。
缩放中心造成的位置修正走 `OnPositionChanged`，无 pre/post 消费。
没有内容尺寸的独立跟踪器沿用显式上下限。验证见 `ZoomAndAppBarMotionUseOneLiveBodyRangeWithoutConsumingTheZoomAnchor`。
不支持缩放的第三方参与者保持原约束，见 [SmoothScroll](../../../../modules/SmoothScroll.Avalonia/README.md#滚动参与者与缩放本轮授权)。

合成层只能移动已呈现内容。标题透明度见[极小标题透明度](#极小标题透明度本轮授权)。UI 忙碌时公开状态、滚动条、命中、辅助功能与虚拟化新内容仍依赖 UI 更新。

RawTouch 测试不证明系统或硬件触摸投递；真实文字 glyph/hinting、屏幕阅读器、
UI 阻塞时辅助功能与命中测试仍需专项验收。组件 parity 不评价 SmoothScroll 正文惯性与 Compose 曲线一致性。

## 验证入口

从仓库根目录执行，环境与结果含义见 [VisualParity](../../../../tests/VisualParity/README.md)：

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter FullyQualifiedName~AppBar
./tests/VisualParity/parity.ps1 prepare-reference --family appbar
./tests/VisualParity/parity.ps1 run --family appbar
./tests/VisualParity/parity.ps1 self-test --family appbar
```

固定参考源码与配置不变时，无需每次 prepare-reference。
[AppBarTests.cs](../../../../tests/Material3Expressive.Tests/AppBarTests.cs)、
[Avalonia 双端用例](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/AppBarCases.cs)和
[Compose 用例](../../../../tests/VisualParity/reference/src/main/kotlin/cases/AppBarCases.kt)是已跟踪的复现入口。
Catalog 入口为 [AppBarDemo.cs](../../../Material3Expressive.Catalog/AppBarDemo.cs)。

- [AppBarConfigurationTests](../../../../tests/Material3Expressive.Tests/AppBarConfigurationTests.cs)：默认基线、局部资源、普通样式 / 绑定 / ClearValue、副标题及模板变化、主题 / 挂载位置更新、高度特殊值、颜色动画与输入隔离、独立颜色迁移
- [AppBarScrollTests](../../../../tests/Material3Expressive.Tests/AppBarScrollTests.cs)：显式协议、直接拖动、吸附/中断
- [AppBarSmoothScrollTests](../../../../tests/Material3Expressive.Tests/AppBarSmoothScrollTests.cs)：主正文滚轮/RawTouch、嵌套、逻辑模式、模板/主题切换及连接生命周期
- [AppBarCompositionTests](../../../../tests/Material3Expressive.Tests/AppBarCompositionTests.cs)：合成/UI 渲染对照、布局基准、分数偏移与断连恢复

双端用例覆盖真实栏的非文字布局/颜色、排列边界、折叠、配置变更、四种 behavior、fling/snap 端点及中断、
直接鼠标拖动；参考使用 Expressive motion 与 density-scaled Core Desktop slop，不替代正文集成测试。

## 底栏任意排列

FlexibleBottomAppBar 将 Arrangement.Horizontal 交给 Row。普通和 Flexible 两种排列 Token 分别以 Start、SpaceBetween 为默认值。

测量继续按 RowColumnMeasurePolicy 逐项分配剩余宽度，使用排列的 Spacing；摆放消费物理整数坐标后抵消
Avalonia 的 RTL 子树镜像。运行中替换排列或 FlowDirection 使实际 ItemsPanel 重新测量/排列，卸载解除 owner 订阅。
CustomContent 自行排列。AppBarActionBox 对应 RowScope 中带 weight/fill/align 的 Box，
的 Box，内容仍按 TopStart 自然放置。普通底栏在 FAB 留白之后量动作行，并将整行按自然高度居中；
Flexible 直接在整行高度中排列。顶部栏共用动作测量，其横向排列为 End。两遍测量及有符号余数
分配对应 Foundation RowColumnMeasurePolicy.kt，宽度和间距以整数物理像素计算。每份宽度先按 Float
权重舍入，再从声明顺序起逐项加减一个像素；Fill=false 剩余的份额不再分配。

`AppBarArrangementTests`、`appbar-weight` 与 `appbar-arrangement` 覆盖模板动作、份额舍入、运行时收缩、负间距和 RTL。任意子树的隐式权重与 intrinsic 测量不在此入口内。

<a id="2026-11-09底栏向内容传播-insets"></a>

## 栏与内容的 Insets 消费

BottomAppBar owner 持有消费作用域，Row 应用剩余 Insets，Actions、FAB 与 CustomContent 继承同一累计消费。顶栏的 Small/Expanded 行分别应用完整或仅水平 Insets；直接槽根沿实际布局继承。ContainerPrepared 在直接项和模板项首次生成时启用消费作用域，避免每次测量扫描槽位和额外测量。见[决定 73](../../../../docs/DECISIONS.md#73-已消费边距沿实际布局传播本轮授权)。
`TopAppBarInsetsTests` 覆盖直接/模板内容、两行/RTL、父级变化、重挂与模板替换；
双端 `top-app-bar-insets` 使用真实 TopAppBar / TwoRowsTopAppBar 和嵌套 windowInsetsPadding。
底栏消费由 `navigation-insets` 检查。`appbar` 的 `interrupt.bottom/medium` 还须对照中断时的速度和任务状态，本地 `SettleAsync` 被中断时可返回速度。

## 触摸越界和正文范围（本轮授权）

固定 Core 的 `foundation/src/desktopMain/kotlin/androidx/compose/foundation/Overscroll.desktop.kt`
中，平台效果与默认工厂均返回 null。物理主正文保留该默认值。以前参与者与正文共用位置，
放开弹性会让顶栏把回弹误读为反向滚动。现由合成器区分视觉位置和
[正文消费量](../../../../modules/SmoothScroll.Avalonia/README.md#参与者的触摸越界本轮授权)，
应用栏镜像始终接收有效正文位置。改变外观不能中止拉伸，关闭开关或改变所在边界时才归位。

`AppBarSmoothScrollTests` 用实际模板采样正文上缘，核对拉出和归位像素、公开偏移、
栏状态和运行中的设置切换。此项是桌面可选能力，由 Headless 原始输入验证。硬件触摸仍需设备。

## 自定义滚动正文

`AppBarScrollScope.DispatchScroll` 与 `DispatchFlingAsync` 对应固定 AppBar.kt 和 NestedScrollNode.kt 的嵌套滚动协议。前置消费由外向内，正文取得剩余量，后置消费由内向外。

回调取物理 px 或 px/s，完整保留正文对横轴的消费。现有顶栏、底栏的 pre-fling 均为零。参与链的 scope 登记同一取消源，替换 behavior、卸载或新 fling 会中断，正文异步退出后检查取消再向父级交付；新输入可显式调用 Interrupt。搜索栏行为已有 DIP 输入，分发时按 scope 密度换算。标准物理 ScrollViewer 的合成线程路径依然使用原参与者。
`app-bar-viewport` 比较自定义正文的滚动与释放；变化的标题布局需要有限高度。

### 动作行的相对对齐

固定两仓 Foundation 的 RowColumnMeasurePolicy.kt 使用线前/线后最大距离，并在交叉轴为未指定线返回零。权重划分完毕后读取各盒的实际槽宽和高度，求出共同位置与行的自然高度；排布时再次读取相对线。AppBarActionBox 的 AlignBy、AlignmentLine、AlignByBaseline 依次优先。基线通过共享 MaterialTextBaseline 从显式盒或盒内文字读取，计入上下文中的顶部留白。Catalog 展示两种字号。自定义容器可直接标注 MaterialTextBaseline.First。

`appbar-action-lines` 覆盖三个栏型在 LTR/RTL 下的权重、越界和未指定基线以及运行时回调切换。
