# NavigationSuite 移植说明

## 1. 上游基线与职责映射

AndroidX Material3 `919e948eaa35` 和 Core `81dc27113bb0` 的 `compose/material3/material3-adaptive-navigation-suite/src/commonMain/kotlin/androidx/compose/material3/adaptive/navigationsuite/NavigationSuiteScaffold.kt` 只差 Kotlin/JVM 的 JvmInline 导入。`material3-adaptive-navigation-suite-desktop:1.13.0` 发布源码与固定 Core 逐字节一致。高层 Scaffold、导航容器、目的地和低层布局分别使用公开的 navigationItems、content、NavigationSuiteItem 与 navigationSuite 槽入口。

## 2. 关键机制与架构契约

状态和布局各自使用阻尼比 0.9、刚度 700 的 Float spring。State 的 CurrentValue 仅在值精确为 1 时为 Visible，TargetValue 读取动画目标，Saver 保存目标。布局的 animateFloatAsState 单独观察 **CurrentValue**。显示时状态动画先完成，布局才开始展开；切换途中可收到新的目标，保留当前值与速度。每个布局保存自己的呈现轨道；默认状态的多个宿主共享同一窗口时钟，最后一个卸载时释放作用域。公开接口允许应用自有状态，通知在 UI 线程发布。

按物理像素测量导航与主操作后，用截断后的可见尺寸约束正文。侧轨位移与正文位置分别截断，不把两式改为对齐舍入。水平导航使用逻辑放置；侧面主操作不放置，隐藏其呈现器并单独测量内容。导航类型由宿主指定；两种默认选择策略接受尺寸分类与明确桌面姿态。宿主未提供折叠姿态时默认为 false。

项目的类型依次取显式值、最近容器类型、外层布局类型或窗口分类。表现型入口的传统底栏使用 ShortNavigationBar，宽轨根据类型初始化状态。传统轨和抽屉的居中、靠底排列来自内容前后实际剩余高度的加权分配，保留物理像素舍入与轨的项目间距。

Standard 由 `NavigationSuiteScaffoldDefaults` 独立提供 64/80 DIP 的两种栏高，普通导航栏的主题覆写不改变正文消费量。Compact 的两个 `SuiteContainerHeight` 键分别引用短栏和传统栏高度，默认 44/48 DIP。传统栏的 `SuiteItemMargin` 在两种密度下分别提供 8/2 DIP 上边距。`IShortNavigationBarItemHost` 从实际按钮读取上边距，保证内在测量和最终布局只计算一次。见 `NavigationDensityTests`。

## 3. 已确认决定与已知差异

布局采用一个目的地集合和可选的每类型配色。单个实际 Control 在 Avalonia 中只能有一个父级；切换模板前释放原呈现器，再交给新宿主。同一目的地对象保留选中状态、命令和应用交互源。数据模板的内容状态应位于数据模型中。导航类型 None 释放可见按钮，抽屉遵循上游省略 enabled 参数的行为。高层 Scaffold 用 MaterialSurface 设置 Background 和 OnBackground，复用布局与容器。它通过一个实际可见的主操作实例适配 Avalonia 的单父级约束。上游同一 composable 可以实例化两次，依赖未放置副本的组合副作用不在此映射内。传统 NavigationSuiteScope.item 重载通过 Classic 变体复用同一集合。它直接构造 NavigationBar/Item、无 header 的窄轨或抽屉；显式短栏及宽轨则转用上游的表现型分支，忽略传统配色与 alwaysShowLabel。底栏和窄轨复用现有按钮的选中动画与共享交互源。传统 Scaffold 仅消费传统底栏底部或侧面导航起侧的 Insets；短栏和宽轨的传统重载对正文消费零。

正文与导航组件使用相同的窗口读数。非零主题值按上游 Defaults 所属的组件选取，表现型 NavigationBar 使用加高的 ShortNavigationBar 绘制，正文仍从 NavigationBar 取底边。正文按 NavigationSuiteScaffold.kt 独立选边和计算消费，使用共享 ConsumeInsets 并集。短栏取底边加 64dp，传统栏取底边加 80dp，侧栏取逻辑起侧。None 或 Hidden 且动画停下时取消本层消费。正文由呈现器发布消费。嵌套控件沿实际布局父级读取，导航和主操作保留各自作用域。

## 4. 验证入口

`NavigationSuiteLayoutTests` 和双端 `navigation-suite-layout` 覆盖断点、姿态、状态保存、主操作和显隐顺序。本轮授权修复反转后 snap 提前一帧改变布局的问题。固定两端的 `NavigationSuiteScaffold.kt` 由 animateFloatAsState 在组合读取 CurrentValue。
过去布局轨走默认帧前提交，624 ms 的 snap 使 656 ms 的正文宽度从参考的 191.5 DIP 变成 199.5 DIP。
现复用 AfterFrame 和 Restart。状态本身仍是可立即读取的 Animatable，只有布局目标等待帧末。
回退时仅恢复布局的默认 `AnimatedState.Create` 重载。横栏、侧轨及高层 Scaffold 五组 62 帧全等。

`NavigationSuiteTests`、`NavigationSuiteItemTests` 与双端 `navigation-suite` / `navigation-suite-item` 对照真实容器、控件类型、命令、内容所有权和受控选择。保留默认容器色对照，Core 取 #F3EDF7，Avalonia 的生成主题取 #F2ECF5。
`.fixed` 同时保留槽中途移除、重新创建、自定义颜色与切回默认值。两种底栏和展开宽轨的 21 个容器样本全等。
独立项目继承宿主前景，Core 默认黑色，本地 OnSurface。统一父前景后，原先的 RTL 波纹坐标和
256 ms 指示器错位分别由[交互坐标](../../../../docs/ARCHITECTURE.md#物理坐标与镜像)与
[短栏布局](../ShortNavigationBar/INTERNALS.md)修复，三种项目各 11 个样本都在原容差内。

**本轮授权的前景继承修正。** 旧模板沿可视树向上找，先遇到正文 Surface 的 OnBackground。
固定 NavigationSuiteScaffold.kt 在 Surface 外求 NavigationSuiteDefaults.colors，未知容器色的回退应取调用处 LocalContentColor。
现在只把外层前景传给 PART_Navigation，正文不变。ShortNavigationBarDefaults 的独立内容色、匹配到主题角色的容器和显式内容色仍优先。
需保留旧观感时显式指定对应的导航内容色为正文色，也可回退这一行绑定。
经典底栏与普通轨 `.fixed` 用外层青色和米色容器，验证重新着色、选择、禁用及替换。默认宿主仍保留 Core 黑色和本地主题前景的不同。

`NavigationSuiteScaffoldTests` 与双端 `navigation-suite-scaffold` 覆盖主操作换边、显式类型与自动选择、非零 Insets、RTL 和隐藏状态。`ClassicNavigationSuiteTests`、`classic-navigation-suite` 检查动态配色、标签、交互源和正文 Insets，包括底栏选中指示器。
