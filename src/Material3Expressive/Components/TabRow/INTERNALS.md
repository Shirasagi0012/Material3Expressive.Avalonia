# TabRow 实现说明

## Token 配置路径

内部必需 spring 的 stiffness 必须大于零。模板首次挂载、重挂或资源暂时撤回时，未就绪配置不构造或提交运行时 spring；有效配置恢复后重新提交当前视觉目标。正在运行的通道继续使用已验证并捕获的规格，不回退 Expressive、Snap 或另一套默认值。

主题把尺寸、指示器/滚动/内容运动绑定到内部配置属性；EdgePadding、MinTabWidth 及标准/图标加标签两种容器高度的基线也放入 TokenSource。Primary/Secondary/Legacy 切换内部颜色及指示器候选，公开 Foreground、ContentColor 与 Indicator 在普通主题优先级接入，应用 Style、Binding、LocalValue 可覆盖。

SelectedContentColor=null 的环境色继承、UnselectedContentColor=null 跟随选中色是明确语义，继续保留；不是逐字段 nullable Options 合并。指示器/颜色/滚动位置仍是运行时结果，选择及页面所有权不变。

本文面向维护者；使用入口见 [README.md](README.md)。固定基线以
[upstream-baseline.json](../../../../docs/upstream-baseline.json) 为准：
AndroidX `919e948eaa351c590e7e6fc89d4014fad7a6e78c`（Material3 1.5.0），
Compose Multiplatform Core `81dc27113bb08670ce8db88a70bdb2bff2328c06`（v1.13.0）。
默认逻辑对照 AndroidX，桌面输入与平台实现对照 Core，不用浮动 HEAD 替代。

## 上游与本地职责

主要入口是固定提交的 [AndroidX TabRow.kt](https://github.com/androidx/androidx/blob/919e948eaa351c590e7e6fc89d4014fad7a6e78c/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/TabRow.kt)
及 [Core TabRow.kt](https://github.com/JetBrains/compose-multiplatform-core/blob/81dc27113bb08670ce8db88a70bdb2bff2328c06/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/TabRow.kt)。
下文 Material3 路径均以 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/` 为前缀。

还需读取固定 `Tab.kt` 与 `tokens/PrimaryNavigationTabTokens.kt` / `SecondaryNavigationTabTokens.kt`。
两仓固定的 TabRow.kt 和 Tab.kt 提供相同的现代与 Legacy 布局分支。

| 上游关键符号 | 本地职责 |
| --- | --- |
| PrimaryTabRow / SecondaryTabRow、PrimaryScrollableTabRow / SecondaryScrollableTabRow | [TabRow.cs](TabRow.cs)、[TabRowAppearance.cs](TabRowAppearance.cs)：Variant × IsScrollable、公开位置和模板槽 |
| deprecated TabRow / ScrollableTabRow、两个 WithSubcomposeImpl、tabIndicatorOffset(TabPosition) | Legacy × IsScrollable：Primary 内容色、Secondary 指示器、旧测量/布局/动画分支 |
| TabRow 布局、TabPosition、指示器位置与滚动居中 | [TabRowLayout.cs](TabRowLayout.cs)：TabRowChrome / ItemsPanel、intrinsic 查询、排列、动画及 ScrollViewer |
| Tab / LeadingIconTab、TabBaselineLayout | [Tab.cs](Tab.cs)、[TabHeader.cs](TabHeader.cs)：受控激活、内容布局、真实文字基线与颜色动画 |
| 默认颜色、Typography 与指示器 | [TabRowTokenSource.cs](TabRowTokenSource.cs)、[组件 Token](../../Tokens/MaterialTokens.Comp.TabRow.cs)、[TabRow.axaml](TabRow.axaml) |
| Avalonia 原生 TabControl / TabItem 合约 | 同一主题内的 MaterialTabControlTheme / MaterialTabItemTheme、两个 SelectedContentHost 和原生选择/页面过渡 |

## 选择与原生模板合约

独立 TabRow.SelectedIndex 只给指示器和居中使用；Tab.IsSelected 控制内容色与语义。应用必须同时维护。
Click / Command / automation Select 不修改选择；Space / Enter KeyUp 激活，失焦/禁用取消未完成的键盘激活。
ItemsSource 的模板应真实生成 Tab，不能让外层 ItemsControl 把任意内容隐式当作已选 Tab。

原生 TabControl 保留 SelectedIndex / SelectedItem、HeaderTemplate / ContentTemplate、SelectedContent、
原生键盘与 automation、PageTransition。模板内 PART_SelectedContentHost / PART_SelectedContentHost2
用于原生页面呈现。仅标签栏使用 TabRowChrome，不让页面内容参与标签色动画。
隐式 TabItem 复用命名主题的标题结构。在水平 Material 栏内选用该主题也只绘制一个行指示器。
本轮给侧栏接入模板时，非选中样式和行归属绑定同时设置短线宿主的可见性，
反向选择可能在行指示器以外画出 24 DIP 的短线。现由 `TabHeader.ShowItemIndicator`
合并选择和归属，宿主只有一个绑定。逻辑读数不能发现该差异，
还要检查 `legacy-tab-row.dynamic.scroll.native.rtl.reverse` 的双端和同端重复像素。

### 原生标签方位（本轮授权）

原实现按两端固定 `TabRow.kt` 的水平布局写死顶部，导致原生 TabControl 声明的方位与实际布局、
方向键移动不符。Avalonia 12.1.5 的 `TabControl.cs` 在方位变化时刷新容器，Fluent 的
`TabControl.xaml` 在两侧使用纵向 WrapPanel。复用原生方位与换列导航，保留同一对页面呈现器。
底栏在正文侧排放行指示器和分隔线。侧栏复用单个标签的短竖线，横向位置、滚动状态及动画
仅在横栏内有效。切换轴时取消旧居中、输入与待换绑，保留应用的外部状态对象。
独立 TabRow 继续按固定参考横排。迁移和回退见[用法](README.md)。

## 测量、动画与槽

固定 Row 按物理像素整数均分，不分配余数。高度来自最大 intrinsic height。
Primary 的 ContentWidth 是 intrinsic width 减去两侧的 TabHorizontalPadding，最低 24 DIP。Secondary 指示器覆盖整个 Tab。
滚动 Row 的 `EdgePadding` 和 `MinTabWidth` 在 Standard 为 52/90 DIP，在 Compact 为 12/58 DIP。原生 TabStripItem 单独使用 `StripItemPadding`，允许覆盖完整 Thickness。
RTL 的 Left/Right 是 start-relative，所有 `TabPosition` 数值单位为 DIP。

指示器宽度和位移使用 `Animatable<float>` 的 DefaultSpatial 弹簧，保留中断速度。
Tab 内容颜色使用 `Transition<bool>`，进入选择使用 DefaultEffects，其余使用 FastEffects。
初次布局或选择索引变化自动居中；同一索引下改变容器/内容宽度不会主动重新居中。
自动滚动保留物理整数位置及 Float 余数累计，用户滚轮/滚动手势会取消正在进行的自动居中。
手势、滚轮步长和惯性由 Avalonia ScrollViewer 提供。

`TabRowScrollState` 对应固定 Foundation `ScrollState` 的物理像素位置、Float 余额、最大值及视口大小。Primary/Secondary 允许独立行或原生入口提供状态，Legacy 使用内部状态。滚轮与原生偏移变化回写状态；程序动画和选择居中共用增量消费。换源解绑旧视口并按当前选择居中。显式提供时钟的程序动画可在视口外继续，组件发起的居中随挂载释放。

本轮授权修正状态替换的提交顺序。原先换绑直接使测量失效，手动布局会在无帧时将新状态写入视口，
并提前启动居中。固定两仓的 `ScrollableTabData` 按 scrollState 和 coroutineScope 记忆。
`tab-row-scroll-state.replace` 的 Core 在 65 ms 无帧重绘时仍显示旧标签位置，新状态视口为 0，
96 ms 位置仍为 180 px，旧本地已移动至 173 px。现在断开原生手势及旧视口后，由挂载域在帧末安排一次排列。
同帧连续替换只给最后的对象发布指标，卸载或改 Legacy 时取消待提交布局。
`HoistedPositionTracksNativeViewportAndReplacesStateWithoutChangingSelection` 在原同步位置断言前增加
明确的无帧和提交帧断言。需要同步操作的迁移入口见 [README](README.md)。

未测量时最大值为 `Int.MaxValue`。按固定 Core 的 Float 运算，从 0 跳到极值，恢复状态后返回 0，结果依次为 2147483647 与 -1。

`Indicator` / `Divider` 是 `IControlTemplate`，`null` 移除该槽。
指示器模板由 Row 放在动画后的目标矩形内；默认 Primary 高 3、圆角 3，Secondary 高 3、矩形。
它的 DataContext 是只供读取的 `IReadOnlyList<TabPosition>`，也可通过 `TabRow.TabPositions` 或
`TabRowAppearance.GetTabPositions(native)` 读取。原生横栏使用行指示器。
本轮授权将 `TabbedPage` 已有的 `IndicatorTemplate` 绑定和短线尺寸移入 `MaterialTabItemTheme`。
12.1.5 的 `PrepareContainerForItemOverride` 和 `UpdateIndicatorTemplate` 只给未设置值的标签复制模板。
持续绑定保证容器换模板时已实现的项仍更新，本地值仍有优先权。默认短线与模板呈现器互斥。
`TabbedPage` 保留朝向正文的定位和显式空模板隐藏语义。独立项和普通侧栏按原生逻辑侧定位。
`NativeSideIndicatorUsesTheCurrentTemplateAndYieldsToTheHorizontalRow` 验证换绑、覆盖、清除和像素。

标准标签默认 TitleSmall / 居中。TabHeader 通过 MaterialTextBaseline 读取复合标签的首末行。
固定两端 `Tab.kt` 的 `placeTextAndIcon` 假定有文字。直接代入未指定值会让 72 DIP 高的页签把标签放在 Y = −2147483593，
原生 TabItem 与受控 Tab 均可复现。本轮授权在没有末基线时将图标、可容纳的 StackedIconLabelSpace 和标签整组居中。
只给末基线时按一行处理。其余仍按上游的首末行间距和指示器偏移计算。回退可单独撤销无文字分支，
有文字的自绘内容继续发布真实基线。见 `StackedHeaderKeepsNonTextLabelsVisibleAndRespondsToBaselineChanges`
和 `StackedHeaderUsesBothPlacedLabelLines`。只有标准 Stacked 分支提供 Badge bounds。
Stacked / Leading 分支把 IconTemplate 也视为图标槽存在，即使内容为 null；Custom 布局仍完全交给调用方。
TabRow 的 MaterialSymbol 默认尺寸在 Standard 为 24 DIP，在 Compact 为 18 DIP。显式尺寸和其他自定义内容按各自布局分支测量。
Leading 和 Custom 不应意外继承 Stacked 的基线、字体或 BadgeBounds 规则。
Tab 的 selectable 只有 bounded ripple，不包含内容 clip。两套项目模板因此把无内容的 MaterialSurface
作为同级反馈覆盖层，内容留在未裁剪的 TabHeader；沿用同一 controller、坐标、墨色与生命周期，
保持现有 Surface 的背景和裁剪契约。内容可溢出，祖先 Row 和滚动视口仍可各自裁剪。
TabHeader 的测量使用 FlowDirection 决定居中取整，方向变化必须重新测量缓存的槽矩形。
固定 AndroidX/Core `Tab.kt` 内容相同：LeadingIconTab 的 Row 先放 icon，再放 text；
Stacked 的 TabBaselineLayout 先放 text 后放 icon。共享 TabHeader 按布局设置标签 presenter 的 ZIndex，使宽徽标与标签重叠时保留相应绘制顺序。`TabHeader` 和 Badge 组合回归覆盖布局切换、方向反转和重挂。

Avalonia 没有 Compose intrinsic API，TabHeader 查询真实内容后必须按实际约束重新测量，
避免查询约束污染后续 Arrange。intrinsic 变化、父约束变化与选择变化分别遵循上游更新顺序。
模板替换与 detach 取消旧动画、滚动任务和帧订阅；重新布局按当前选择恢复位置。

`TabAppearance.InteractionSource` 同时服务受控 Tab 和原生 TabItem，Tab 的同名属性转发到同一附加属性。
共享模板的 TabHeader 在挂载时连接最近的 Tab/TabItem owner，卸载时断开订阅；null 使用模板局部源。
固定 Tab.kt 的 Tab / LeadingIconTab / 自定义内容重载将该源交给 selectable。换源只重建 indication，
TabHeader 自身的颜色 Transition 保留，原生 TabItem 的选择时机也保持既有适配。

颜色默认值和 TextStyle 的共享规则见
[聚合排版](../../../../docs/DECISIONS.md#聚合-textstyle-与-token-层文字单位换算)、
[颜色转换](../../../../docs/DECISIONS.md#composeanimation-颜色转换与原始动画终值)。
焦点/激活边界见[共享交互](../../../../docs/DECISIONS.md#共享交互反馈与键盘激活职责)与
[桌面焦点](../../../../docs/DECISIONS.md#core-desktop-原生焦点反馈)。

## 已确认适配

维护者确认独立入口保留应用受控选择，以支持外部路由；原生入口保留 TabControl 的页面、导航与 automation。
原生 TabItem 在指针按下和 Directional focus 时选择，Compose Tab 在激活回调时选择；
`dynamic.press.native` / `dynamic.directional.native` 保留差异。
范围是两个入口的状态职责与原生输入时机；布局、内容色、指示器动画仍以固定 Compose 为目标，
程序化选择继续走同样的双端回归，不能把其他差异归入“原生适配”。

局部 intrinsic 查询的当前机制如上；代码和编译成功不独自证明它覆盖所有自定义内容。
固定/滚动、四种 Row 与不同内容尺寸都应通过跟踪测试重新验证。

### Legacy 变体

旧入口使用 `SubcomposeLayout` 和 `Modifier.tabIndicatorOffset(TabPosition)`；不是 Primary 或 Secondary 的重命名。
固定栏位置/内容宽度同新版本。旧滚动栏先测 Tab，再以 `maxIntrinsicWidth(placeable.height)` 和实测宽度的较小值
减两侧文字 padding，保留小于 24 甚至负值；起点先将 edgePadding 舍入到物理像素，再逐项累加。
divider 按完整滚动 extent 测量、绘制于 Tab 上方，受限高度时仍位于实际 layoutHeight 底部。

旧指示器的 `fillMaxWidth -> wrapContentSize(BottomStart) -> offset -> width` 直接从逻辑起点平移，
不使用新滚动栏的选中 Tab 中心或 contentWidth coercion。默认宽度始终为整项；
IndicatorMatchContentSize 在 Legacy 无效，以保留旧 modifier 的语义。
`animateDpAsState` 在重定向前取消旧任务并清除速度，传入 MotionScheme spring 使用其 0.01f 向量阈值；
新 TabIndicatorOffsetNode 保留既有速度与 0.1f 阈值。两种机制仍共用本地生命周期、目标合并、滚动实现。
Legacy/新版之间切换对应上游替换组合函数，取消旧子作用域并重新创建状态，不遗留待提交动画。
没有破坏既有 Primary/Secondary API；默认 Variant 不变。

## 一致性边界

- 六种 Row 用 Primary/Secondary/Legacy × IsScrollable 表达；自定义指标布局使用模板根 TabIndicatorLayout
- 上下栏共享行几何。左右栏是原生主题的扩展，见 `NativeTabThemeTests.MaterialTabControl_` 方位、换列和状态复接用例
- headless 检查真实标准字体与基线，visual parity 使用真实槽中的确定几何标记；两者都不证明真实文字栅格一致
- `NativeSlidePaintsBothPagesAndDiscardsTheInterruptedTarget` 使用真实 PageSlide，以自定义缓动停在半程，
  从裁剪面板的两个位置读取新旧页颜色，再由原生选择中断并运行短转场，验证新页像素和旧呈现器清理。
  覆盖 Windows Headless 底栏横向和侧栏纵向。实机桌面合成、触摸和惯性仍需目标环境。

## 验证入口

`LegacyTabRowTests` 与 `legacy-tab-row` 覆盖独立/原生入口、固定/滚动、RTL、尺寸约束、选择反转、内容更新及初始居中。
`TabInteractionSourceTests` 检查两入口的输入身份、选择所有权、禁用、换源及真实模板替换。
双端 `tab-source` 覆盖 Stacked/Leading/Custom/仅图标/仅标签、RTL、重叠按压、禁用与换源；
原生按下选择的既有差异仍保留在结果中。

禁用/启用和换源后，本地属性即时更新，Core 在下一重组帧提交。受控入口后续帧收敛；原生入口的指示器按已确认的选择时机启动。部分重叠波纹在 Core 重复采集时仍不稳定。

固定栏在更新 `TabPosition` 后立即测量指示器，intrinsic 改变与普通布局共用一次目标提交。`TabRowTests` 与 `tab-row` 对照增宽、反向缩窄及同次布局前合并修改。徽标组合及外层分数像素居中的范围见 [Badge 验证](../Badge/INTERNALS.md#一致性边界与验证)。

从仓库根目录执行，环境与结果含义见 [VisualParity](../../../../tests/VisualParity/README.md)：

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter FullyQualifiedName~TabRowTests
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter FullyQualifiedName~LegacyTabRowTests
./tests/VisualParity/parity.ps1 self-test --family legacy-tab-row
./tests/VisualParity/parity.ps1 prepare-reference --family tab-row
./tests/VisualParity/parity.ps1 run --family tab-row
./tests/VisualParity/parity.ps1 self-test --family tab-row
```

固定参考源码与配置不变时，无需每次 prepare-reference。
[TabRowTests.cs](../../../../tests/Material3Expressive.Tests/TabRowTests.cs)、
[Avalonia 双端用例](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/TabRowCases.cs)和
[Compose 用例](../../../../tests/VisualParity/reference/src/main/kotlin/cases/TabRowCases.kt)是已跟踪的复现入口。
Catalog 入口为 [TabRowDemo.axaml](../../../Material3Expressive.Catalog/TabRowDemo.axaml)。

控件测试重点包括 IndependentTab_ClickAndAutomationRequest_DoNotMutateSelection、
NativeTabControl_DirectionalFocusRetainsNativeSelection、ContentResize_ReplaysRealMeasureAfterIntrinsicProbes、
ScrollableRow_UserInputInterruptsCenteringAndDetachCancelsFrames 与真实多行基线。
双端覆盖四种 Row、两入口、各内容布局、RTL/主题/颜色/内容变化、窄/受限尺寸、模板槽、反向与初始居中。

<a id="2026-11-09-指示器宽度策略"></a>

### 指示器宽度策略

固定 AndroidX/Core `TabIndicatorScope.tabIndicatorOffset` 允许独立设置 matchContentSize。可空的 `IndicatorMatchContentSize` 在独立行和原生入口分别使用普通和附加属性。null 按 Variant 选择；显式值只切换 ContentWidth/Width 目标，保留默认位移、取整和滚动策略。

行为测试覆盖两入口×固定/滚动、运行时切换/中断/恢复默认、Variant 改变和重挂。
双端新增 indicator-width 配置覆盖两入口、两 Variant、固定/滚动、LTR/RTL、切换反转与选择反转。

`MaterialTabControlTheme` 将 `AutoScrollToSelectedItem` 设为 false，选中项的滚入由 Material 弹簧执行。应用显式设为 true 可选择原生滚入。

### 自定义指示器布局

固定 `TabIndicatorScope.tabIndicatorLayout` 及 `TabSamples.kt/FancyAnimatedIndicatorWithModifier` 允许指示器两个边缘独立运动。`TabIndicatorLayout : Decorator` 作为模板根，提供当前位置、选中项、滚动模式及 min/max 约束，
由派生类重写测量/排列并拥有动画。它只是组件布局扩展点，不是通用 Compose Layout 或 Modifier 移植。

固定栏传单个 Tab 的固定宽，滚动栏传 0..选中 contentWidth；上游回调的返回尺寸可越界，
本地保存实际测量尺寸，单独计算报告尺寸 coercion、物理像素半差和 bottom placement。
RTL 的原生镜像与 coercion 的整数余量分开处理；滚动时只减实际 ScrollViewer.Offset。
Legacy 继续自己的完整 extent 约束和起点放置，不把新版 TabIndicatorScope 的约束套到旧布局。
原生 TemplatedControl 在固定 Avalonia 12.1.5 制品中默认 ClipToBounds=true；PART_Indicator 显式关闭它，
允许自定义内容跨出指标布局盒，最外层栏与滚动视口仍按原范围裁剪。
默认动画有独立子作用域；切到自定义模板后释放该作用域，滚动作用域保留。恢复普通模板时从当前选择初始化。
模板热替换可能由原生 LayoutManager 先单独测量新根；新根使栏重新测量，在真实上下文提供前不调用用户布局。
自定义动画由模板根负责释放；DataContext 保留原 TabPositions，没有签名迁移。

行为验证入口为 `TabIndicatorLayoutTests`；双端 `tab-indicator-layout` 直接调用真实 `tabIndicatorLayout`，
覆盖两入口、固定/滚动、RTL、超约束尺寸、双边弹簧反转及布局期间内容增减；
Catalog 使用相同上游样例的独立两边 spring。真实文字栅格和桌面手势仍按上面的未验证范围保留。

本轮授权将 `tab-indicator-layout` 的动态夹具改为直接编译 [Catalog 的示例](../../../Material3Expressive.Catalog/ElasticTabIndicator.cs)，
删除自定义指示器的重复弹簧实现。固定示例直接在测量 lambda 中读选中索引，而子项尺寸来自内容重组。
因此选择变化直接重定向，同一选择下的尺寸变化等当帧旧弹簧采样后再交给两个边缘。以 65 ms 增宽为例，
80 ms 的宽度从 149 DIP 恢复到 Core 的 148.5 DIP。LTR 与 RTL 增减宽、反向和三种越界布局共 53 个样本
逐项相同。自定义模板仍自行决定提交时机。

### 独立 Primary / Secondary 指示器

`PrimaryTabIndicator` 对应 `TabRowDefaults.PrimaryIndicator` 的 width、height、color、shape；`SecondaryTabIndicator` 对应 `SecondaryIndicator` 的 height、color。两个组件可以独立使用，也能放进栏模板。

Primary 使用已有 MaterialSurface 与 MaterialShape；`IndicatorWidth` / `IndicatorHeight` 对应 requiredWidth/requiredHeight，
本地 TabIndicatorSizeLayout 只负责此组件的实际尺寸与报告尺寸分离及物理像素居中余量。
显式外部 Width/Height 仍约束报告尺寸；绘制不被内层模板裁剪，RTL 的整数剩余像素遵循 placeRelative。
IndicatorWidth=NaN 对应 Dp.Unspecified，跟随实际分配宽度；配合 HorizontalAlignment=Stretch 接入已有行宽度动画。
Secondary 对应 fillMaxWidth().height(height)，填可用宽、受外部高约束，只绘制矩形。
颜色通过 Background 接入已有 IndicatorColor；默认宽使用新增 PrimaryIndicatorWidth=24 Token，
该值来自公开 PrimaryIndicator 默认参数，独立于 tabIndicatorOffset 的 24 DIP 内容最小宽概念。
默认形状/高度继续复用已有 IndicatorShape/IndicatorHeight，任意 Shape 使用现有 Surface 轮廓能力。

行为入口为 `TabIndicatorDefaultsTests`，覆盖两端尺寸约束区别、RTL 余量、主题资源实时更新、
显式属性优先级/清除、Shape 更换及独立/原生行模板跟随宽度动画。
双端入口 `tab-indicator-defaults` 直接调用固定 Core 的公开 PrimaryIndicator/SecondaryIndicator，
覆盖默认主题与方向、外部约束/扩大、亚像素取整、零尺寸、透明颜色、切角/百分比/路径及运行时变化。

Secondary 在显式 Width 约束下从逻辑起点放置，对应 `fillMaxWidth` 经 width modifier 约束后的布局。

滚动操作现按固定 Foundation Scroll.kt / DefaultScrollableState 接入 ComposeAnimation 的 MutatorMutex。
ScrollAsync 把实际消费函数限于当前操作的生命周期；ScrollBy、相对动画和选中居中共用该互斥。
方向仅由消费量更新；raw delta 保留原有像素舍入和小数余额。模板内的 TabRowScrollPresenter
先处理仅冒泡的 ScrollGesture，原生 presenter 随后执行位移。手势结束、换状态或卸载会释放用户操作。
滚轮沿用平台同步处理；此入口不把滚轮包装成可跨帧观察的拖动。拖动事件发布给该状态的 InteractionSource。
`tab-row-scroll-state` 的 relative/priority 用例验证相对动画、拒绝与中断。另两组中间帧有差异：`jump` 在调整窗口尺寸的下个布局帧前读到旧的 Core 视口；`replace` 换入状态并重新居中时，LTR 的下一帧可为 Core 180 px、本地 173 px，两端终点相同。

固定 ScrollState.internalInteractionSource 由 scrollable 使用。TabRowScrollGestureRecognizer
沿原生识别器转交输入，保留其位移及惯性计算，在基类合并释放/丢失捕获前区分 DragStop 与 DragCancel。
每个拖动只持有一个开始对象；程序操作、结束惯性和重复清理不会再发布结束。更换状态时结束旧源上的拖动。

实际 touch/pen 移动由 presenter 的隧道路由先检查 18 DIP 阈值，避免手指跨出标签时子项提前放弃捕获。识别器使用物理方向检查边界，presenter 继续按逻辑方向更新偏移。
`tab-row-drag-source` 在 LTR/RTL 下回放释放、取消、卸载。六例的配对对象、事件计数、物理像素位移均与 Core 一致；拖动帧的按压绘制在原有栅格容差内。
