# ShortNavigationBar 实现说明

## Token 配置路径

内部必需 spring 的 stiffness 必须大于零。模板首次挂载、重挂或资源暂时撤回时，未就绪配置不构造或提交运行时 spring；有效配置恢复后重新提交当前视觉目标。正在运行的通道继续使用已验证并捕获的规格，不回退 Expressive、Snap 或另一套默认值。

指示器运动及几何通过主题绑定成为内部部件有效输入；按压映射与布局共用指示器宽度，不再在控件内查询 Token。Insets 来自非零组件 Token 或窗口系统栏的左右、底边。位置切换、intrinsic 算法和选择状态保持原职责。

本文面向维护者；使用入口见 [README.md](README.md)。固定基线以
[upstream-baseline.json](../../../../docs/upstream-baseline.json) 为准：
AndroidX `919e948eaa351c590e7e6fc89d4014fad7a6e78c`（Material3 1.5.0），
Compose Multiplatform Core `81dc27113bb08670ce8db88a70bdb2bff2328c06`（v1.13.0）。
默认逻辑对照 AndroidX，桌面输入与平台实现对照 Core，不用浮动 HEAD 替代。

## 上游与本地职责

主要入口是固定提交的 [AndroidX ShortNavigationBar.kt](https://github.com/androidx/androidx/blob/919e948eaa351c590e7e6fc89d4014fad7a6e78c/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/ShortNavigationBar.kt)
及 [Core ShortNavigationBar.kt](https://github.com/JetBrains/compose-multiplatform-core/blob/81dc27113bb08670ce8db88a70bdb2bff2328c06/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/ShortNavigationBar.kt)。
下文 Material3 路径均以 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/` 为前缀。

固定 NavigationItem.kt 是本族 Item 的依据，不能换成 Wide Rail 使用的 AnimatedNavigationItem。
固定两仓的 ShortNavigationBar.kt / NavigationItem.kt 分别相同。

| 上游符号 / 文件 | 本地职责 |
| --- | --- |
| ShortNavigationBar、两种 ContentMeasurePolicy | [ShortNavigationBar.cs](ShortNavigationBar.cs)、[ShortNavigationBarItemsPanel.cs](ShortNavigationBarItemsPanel.cs)：选择组、EqualWeight / Centered |
| NavigationItem、TopIconOrIconOnlyMeasurePolicy、StartIconMeasurePolicy、placement 函数 | [ShortNavigationBarItemLayout.cs](ShortNavigationBarItemLayout.cs)：位置、固有尺寸与徽标边界 |
| animateIndicatorProgressAsState、StyledLabel、MappedInteractionSource | [ShortNavigationBarItem.cs](ShortNavigationBarItem.cs)、[ShortNavigationBar.axaml](ShortNavigationBar.axaml)：单条指示器轨迹、槽与反馈 |
| tokens/NavigationBarTokens.kt、NavigationBarVerticalItemTokens.kt、NavigationBarHorizontalItemTokens.kt | [ShortNavigationBarTokenSource.cs](ShortNavigationBarTokenSource.cs)、[组件 Token](../../Tokens/MaterialTokens.Comp.ShortNavigationBar.cs) |
| Core ui/layout/MeasurePolicy.kt 的默认 intrinsic 重放 | 局部查询实际内容，任意非 Item 内容使用原生 Measure；不引入通用 intrinsic 框架 |

## 测量与动画不变量

短栏面板直接测量按钮。目的地包装层通过内部 `IShortNavigationBarItemHost` 提供按钮和顶部占用的像素数，面板把这段空间计入内在高度，分配按钮高度时再扣除。其他模板继续按子控件原有的测量结果布局。

Standard 高度下限为 64 DIP，Compact 为 44 DIP，均无项间距。EqualWeight 用整数除法分配等宽，余数留在逻辑末尾。
Centered 按数量计算留白：1～6 项单侧比例为 30/25/20/15/10/5%，超过 6 项为零。
先查询固有高度以统一增高，再按固有宽度扩大 Centered 项宽，最大不超过容器宽度 / 项数；
每项增量分别执行整数 / 2 减少留白。Top/无标签的默认 intrinsic 不采用实际胶囊宽度：
DefaultIntrinsicMeasurable 下空 ripple 槽宽度为零；Start 带标签则有显式宽度公式。

Standard 的 Top 使用上方 6 DIP 留白，24 DIP 图标的胶囊为 56×32，图标与标签间为 8 DIP。Compact 的 Top 上方留白为 2 DIP，18 DIP 图标的胶囊为 36×22。
Start 带标签时胶囊包住图标和标签，图标到标签为 4 DIP，水平和垂直留白由当前指示器配置决定。
Icon presenter 将 ShortNavigationBar.IconSize（Standard 24、Compact 18 DIP）作为 MaterialSymbol.DefaultSize 传给无显式尺寸的
MaterialSymbol；自定义图标继续按实际尺寸布局。
无标签仍使用 TopIconOrIconOnlyMeasurePolicy，但采用目标位置的 padding，Top/Start 胶囊高度在 Standard 为 32/40 DIP，在 Compact 为 22/32 DIP。
没有改成 Wide Item 的无标签圆形分支。

Item 布局提供 Compose `badgeBounds()` 的上方和末端边界，供图标槽中的 BadgedBox 使用。
本轮授权按 NavigationItem.kt 的 placeIcon / placeLabelAndTopIcon / placeLabelAndStartIcon 在实际分配的
物理宽度内做一次整数除法。旧实现先在自然宽度内取整，再走外层居中。180 DIP 的导航槽在 4×
选择过冲时，225 px 宽的指示器左端成了 248 px，参考为 247 px。现在测量只缓存物理尺寸。
显式限制和父级分配继续决定总宽。返回旧布局可恢复两次居中，代价是上述边界会重新错位。
Start 带标签时按 `placeLabelAndStartIcon` 保留标签先于图标、反馈最后的绘制顺序，
因此图标中溢出的徽标可以覆盖标签。规则和双端覆盖见 [Badge / BadgedBox](../Badge/README.md)。

本轮授权移除指示器外层的强制合成，直接给单个填充应用透明度，见[宽轨的同源取舍](../WideNavigationRail/INTERNALS.md)。
`dynamic.deselect`、`dynamic.reverse` 和 `dynamic.select.top.always` 共 25 帧的最大通道差为 1。
内容色直接更新，两种位置均使用 LabelMedium。唯一 DefaultSpatial 进度同时驱动指示器透明度及居中展开宽度。
宽度进度只下限钳制，保留过冲；绘制透明度限制在 0～1。短栏与宽轨的选择通道共用 AnimatedState 的 AfterFrame 与 Restart，按 animateAsState 在帧后提交新目标，反向重置旧速度与帧锚点。替换模板或离树释放通道。位置切换立即布局；不使用 AnimatedNavigationItem 或 Wide 的纵向平滑偏离。

Item 使用 Button 的事件/命令，但 Enter 与 Space 在 KeyUp 激活；IsSelected 始终由应用控制。
自动化报告 TabItem、选择状态及容器，Select 只请求导航；图标语义不随标签隐藏。

整个 Item 的透明布局矩形参与点击和 hover。Top 的按压偏移为
`((itemWidth - indicatorWidth) / 2, 12 DIP)`；Start 使用原始 Item 坐标，不按实际胶囊或宽图标修正。
模板替换与卸载取消旧动画；内容固有尺寸失效必须通知 Bar 重新查询，不能只依赖固定槽的 DesiredSize。

共享[反馈/激活边界](../../../../docs/DECISIONS.md#12-共享交互反馈与键盘激活职责)、
[桌面焦点](../../../../docs/DECISIONS.md#16-core-desktop-原生焦点反馈)与
[聚合排版](../../../../docs/DECISIONS.md#10-聚合-textstyle-与-token-层文字单位换算)按各自决定处理。

## 已确认适配

Avalonia 缺少 Compose intrinsic API。Short 使用原生 ItemsControl 和本族的固有尺寸查询。

<a id="2026-11-09窗口-insets-消费接入"></a>

固定两端的 `windowInsetsPadding` 由控件的 PaddingScope 实现。模板 Border 只应用未消费部分，逻辑内容继承累计消费值，RTL 在 Border 处转换物理边。`NavigationInsetsTests` 和双端 `navigation-insets` 覆盖祖先更新、清除及嵌套图标。

显式 Width 固定本地 Bar 宽度，各项按排列分配。
固定 Compose 直接 Modifier.width / fillMaxWidth 会把 minWidth 传给每项，经 constraints.constrain
放大为整个 Bar 宽度；旧 352 DIP / 3 项场景每项均为 352 DIP 并溢出。
正常 parity 由外层宿主提供有限最大宽度；`static.upstream.direct-width` 保留真实 different。
范围仅为容器 Width，不改变 Centered / EqualWeight 整数算法、参考源码、容差或其他组件。

<a id="历史问题与待核验范围"></a>

## 一致性边界

固定 NavigationItem.kt 在 IconPosition 改变时切换 mapped/raw source，重建的是 indication。
本地通过 `ResetSourceIndication` 清除波纹和状态层，不再移除/readd ripple Surface；后者会额外取消 owner 的原生按压。
保持选择动画与原生按压，松开仍按开始对象配对。`NavigationInteractionSourceTests` 验证该生命周期，
双端 `navigation-source` 的两种 position 场景及原 `dynamic.position-press` 保留实际逐帧差异检查。
位置变更或释放的事件帧仍可观察到属性提交差异；Core 的重叠波纹重复捕获存在波动。

内容色直接变化，默认 Foreground 不随自定义 Background 重做 contentColorFor；这是当前默认值关系，
不要为统一外观擅自改为常规 Bar 的动态内容色绑定。真实文字/Material Symbols 栅格、人工桌面交互及屏幕阅读器未经验收。

公开 `InteractionSource` 连接已有 MaterialInteractionController，null 使用每实例私有源。
挂载连接、卸载断开；更换源取消原生 starts 并重建 indication，不重放旧源事件，也不改变外部选择状态。
外部按压沿用组件既有 owner 坐标映射；禁用只结束原生输入，仍由外部发出者结束自己的交互。

`NavigationInteractionSourceTests` 覆盖身份配对、禁用、源替换、重挂和键盘输入；双端
`navigation-source` 覆盖重叠按压、源替换、悬停/焦点交接、RTL 与非标准图标尺寸的映射。

## 验证入口

从仓库根目录执行，环境与结果含义见 [VisualParity](../../../../tests/VisualParity/README.md)：

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter FullyQualifiedName~ShortNavigationBarTests
./tests/VisualParity/parity.ps1 prepare-reference --family short-navigation-bar
./tests/VisualParity/parity.ps1 run --family short-navigation-bar
./tests/VisualParity/parity.ps1 self-test --family short-navigation-bar
```

固定参考源码与配置不变时，无需每次 prepare-reference。
[ShortNavigationBarTests.cs](../../../../tests/Material3Expressive.Tests/ShortNavigationBarTests.cs)、
[Avalonia 双端用例](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/ShortNavigationBarCases.cs)和
[Compose 用例](../../../../tests/VisualParity/reference/src/main/kotlin/cases/ShortNavigationBarCases.kt)是已跟踪的复现入口。
Catalog 入口为 [MainWindow.axaml](../../../Material3Expressive.Catalog/MainWindow.axaml)。

用例覆盖排列、位置、标签、选择、禁用、项数/余数、受限尺寸、颜色、主题、RTL/Insets 和嵌套 Surface；
动态覆盖反向、按压取消、禁用、完整 hover 区域、位置/排列切换、标签恢复与内容尺寸变化。

### 外层最小高度与边距（本轮授权）

固定 `Surface` 传递最小约束，随后 `windowInsetsPadding` 扣除尚未消费的上下边距，最后 `defaultMinSize` 仅在内层最小值为零时提供默认值。原面板在此处丢失或重复计算了外层最小值。Avalonia Border 只传剩余可用尺寸，`MaterialWindowInsets.DefaultMinHeightPx` 补上最小值传递。显式高度、运行时最小高度、祖先已消费和边距耗尽由 WindowInsetsDefaultsTests 覆盖。传统栏空容器与具有自身最小高度的导航项分别采样。
