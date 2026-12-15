# NavigationBar 实现说明

## Token 配置路径

内部必需 spring 的 stiffness 必须大于零。模板首次挂载、重挂或资源暂时撤回时，未就绪配置不构造或提交运行时 spring；有效配置恢复后重新提交当前视觉目标。正在运行的通道继续使用已验证并捕获的规格，不回退 Expressive、Snap 或另一套默认值。

尺寸与运动规格由主题 Token 绑定到内部布局属性；按压映射读取同一有效指示器宽度。非零 Insets Token 优先于窗口默认值。颜色配置与内部颜色/尺寸动画结果分开，保留固定 12 DIP 偏移与原始动画目标提交时机。

本文面向维护者；使用入口见 [README.md](README.md)。固定基线以
[upstream-baseline.json](../../../../docs/upstream-baseline.json) 为准：
AndroidX `919e948eaa351c590e7e6fc89d4014fad7a6e78c`（Material3 1.5.0），
Compose Multiplatform Core `81dc27113bb08670ce8db88a70bdb2bff2328c06`（v1.13.0）。
默认逻辑对照 AndroidX，桌面输入与平台实现对照 Core，不用浮动 HEAD 替代。

## 上游与本地职责

主要入口是固定提交的 [AndroidX NavigationBar.kt](https://github.com/androidx/androidx/blob/919e948eaa351c590e7e6fc89d4014fad7a6e78c/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/NavigationBar.kt)
及 [Core NavigationBar.kt](https://github.com/JetBrains/compose-multiplatform-core/blob/81dc27113bb08670ce8db88a70bdb2bff2328c06/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/NavigationBar.kt)。
下文 Material3 路径均以 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/` 为前缀。

两个固定仓库的 NavigationBar.kt 相同；Row 分配还对照 Foundation 的
RowColumnMeasurePolicy 与 Arrangement.SpacedAligned。

| 上游符号 / 文件 | 本地职责 |
| --- | --- |
| NavigationBar、NavigationBarDefaults | [NavigationBar.cs](NavigationBar.cs)、[NavigationBar.axaml](NavigationBar.axaml)：ItemsControl、Surface 与物理 Insets |
| Row 权重分配 | [NavigationBarItemsPanel.cs](NavigationBarItemsPanel.cs)：权重、余数、无权重内容 |
| NavigationBarItem、NavigationBarItemLayout、placeIcon / placeLabelAndIcon | [NavigationBarItem.cs](NavigationBarItem.cs)、[NavigationBarItemLayout.cs](NavigationBarItemLayout.cs)：外部选择、独立内容槽、选择动画与实际布局 |
| tokens/NavigationBarTokens.kt、NavigationBarItemColors | [NavigationBarTokenSource.cs](NavigationBarTokenSource.cs)、[组件 Token](../../Tokens/MaterialTokens.Comp.NavigationBar.cs) |

## 布局与动画不变量

- 模板组合 MaterialSurface、物理 Insets 和 ItemsPresenter。有限宽度默认填满，高度下限在 Standard 为 80 DIP，在 Compact 为 48 DIP。
  `TonalElevation` 使用入口的 Level0，未将生成 Token 中未使用的 Level2 代入入口。
  Surface 保留累积 tonal elevation 及仅对主题 Surface 色施加 tint 的规则。
- NavigationBarItem 等权分配扣除 ItemSpacing 后的宽度，按上游 float 权重舍入，将余数逐个分给前面的项。
  数据模板生成的 Item 使用同样的布局。其他内容保留普通 Row 内容的无权重测量，居中排列在交叉轴上。
- ItemLayout 翻译独立 icon / label / indicator / ripple 测量及 placeIcon / placeLabelAndIcon。
  胶囊尺寸由实际 icon 尺寸加 Token padding 推导，纯图标项使用同一高度。
  指示器选择动画从中心扩展。选中态标签与 icon 的组合居中，垂直留白下限取指示器高度与图标尺寸之差的一半。
  selected-only 标签随 icon 移动并淡入，尺寸进度为零时不绘制。
- Icon presenter 将 NavigationBar.IconSize（Standard 24、Compact 18 DIP）作为 MaterialSymbol.DefaultSize 传给无显式尺寸的
  MaterialSymbol；显式尺寸和自定义图标布局不受槽约束。
- icon/text 颜色与指示器 alpha 使用 DefaultEffects，尺寸使用 FastSpatial；保留 spring 过冲。
  通过共享 `SelectionIndicatorAnimation` 使用四条 `AnimatedState`，目标合并、中断与 Scope 连接由 AnimatedState 管理。
  detach 和模板替换释放作用域，重挂载按当前选中/禁用状态初始化。
- 整个 Item 矩形参与输入，包括胶囊与标签的空隙；反馈只在胶囊区域绘制。
  复用已有共享交互控制器，按实际 Item 宽度与 Token 指示器宽度映射 `((itemWidth − indicatorWidth) / 2, 12)`。
  这一偏移不由实际 ripple 位置、实际 icon 尺寸或标签位置反算。
- 状态颜色及 LabelMedium TextStyle 保留动态 System Token 引用，禁用色按 0.38 alpha 派生。
  容器 contentColorFor 角色匹配与未知色的父级 Foreground 回退使用 Foundation 的共享绑定，
  显式 Foreground 具有优先级。布局计算消费现有 MathUtils。

## 选择、语义与生命周期

Item 继承 Button，Click / Command 与选择值分离；Enter / Space 松开时请求激活。
自动化暴露 TabItem、外部选中状态和选择容器，Select 请求 Click。不要把 ISelectionProvider 的
CanSelectMultiple=false 误认为控件会强制各项互斥。显示标签时抑制 icon 子树描述，退场标签仍放置期间保留语义。

共享反馈与控件激活边界见[共享交互决定](../../../../docs/DECISIONS.md#12-共享交互反馈与键盘激活职责)，
实际焦点/indication 过滤见 [Core Desktop 焦点决定](../../../../docs/DECISIONS.md#16-core-desktop-原生焦点反馈)。
组件不得再建立另一套点击或 ripple 状态；模板替换与 detach 应释放旧动画作用域，重新挂载按当前状态初始化。

## 已确认适配

Compose 内容 lambda 映射为内容对象与模板。默认选取系统栏水平和底部边距，应用可以传入完整的物理值。选择由应用控制，内容遵循 Row 的权重布局。

<a id="2026-11-09窗口-insets-消费接入"></a>

固定两端的 `windowInsetsPadding` 由控件的 PaddingScope 实现。模板 Border 只应用未消费部分，逻辑内容继承累计消费值，RTL 在 Border 处转换物理边。`NavigationInsetsTests` 和双端 `navigation-insets` 覆盖祖先更新、清除及嵌套图标。

<a id="共享选择动画2026-10-15"></a>

### 共享选择动画

Bar 与 Rail 共用 [SelectionIndicatorAnimation](../NavigationItem/SelectionIndicatorAnimation.cs)。四条轨迹以 AfterFrame 提交目标，反向时从最后显示值以零速度重启。模板替换或卸载释放轨迹，重挂按当前状态初始化。颜色到画刷的转换与透明度裁限由呈现端完成。见[动画提交与重启](../../../../docs/DECISIONS.md#25-animatedstate-的提交阶段与取消后重启)。

普通 Bar 与 Rail 的内部布局从 [NavigationItemLayout](../NavigationItem/NavigationItemLayout.cs) 继承标签、指示器和动画属性及失效规则。
每个 Item 的 [NavigationItemPresenters](../NavigationItem/NavigationItemPresenters.cs) 持有当前模板部件，连接布局配置和四条动画，按部件可见性筛选可访问子项。
取消选中时立即恢复图标语义，退场标签在尺寸进度大于零时仍保留语义。
两种布局各自计算约束和放置坐标。按压映射分别取 Bar 实测宽度和 Rail 最小宽度。
[NavigationSelectionAnimationTests](../../../../tests/Material3Expressive.Tests/NavigationSelectionAnimationTests.cs)
覆盖反向、禁用和动画中途替换模板。

## 一致性边界

真实文字、Material Symbols 栅格、桌面人工操作和屏幕阅读器未经几何 parity 验收。

公开 `InteractionSource` 连接已有 MaterialInteractionController，null 使用每实例私有源。
挂载连接、卸载断开；更换源取消原生 starts 并重建 indication，不重放旧源事件，也不改变外部选择状态。
外部按压沿用组件既有 owner 坐标映射；禁用只结束原生输入，仍由外部发出者结束自己的交互。

`NavigationInteractionSourceTests` 覆盖身份配对、禁用、源替换、重挂和键盘输入；双端
`navigation-source` 覆盖重叠按压、源替换、悬停/焦点交接、RTL 与非标准图标尺寸的映射。
悬停/焦点交接的事实与图像相等；重叠波纹部分 Compose 自检不稳定，抽查最大单通道差 1，Avalonia 稳定。
源事件帧中的 enabled/selected 属性立即生效，Core 的相应读数要等重组提交。

## 验证入口

从仓库根目录执行，环境与结果含义见 [VisualParity](../../../../tests/VisualParity/README.md)：

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter FullyQualifiedName~NavigationBarTests
./tests/VisualParity/parity.ps1 prepare-reference --family navigation-bar
./tests/VisualParity/parity.ps1 run --family navigation-bar
./tests/VisualParity/parity.ps1 self-test --family navigation-bar
```

固定参考源码与配置不变时，无需每次 prepare-reference。
[NavigationBarTests.cs](../../../../tests/Material3Expressive.Tests/NavigationBarTests.cs)、
[Avalonia 双端用例](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/NavigationBarCases.cs)和
[Compose 用例](../../../../tests/VisualParity/reference/src/main/kotlin/cases/NavigationBarCases.kt)是已跟踪的复现入口。
Catalog 入口为 [MainWindow.axaml](../../../Material3Expressive.Catalog/MainWindow.axaml)。

测试覆盖权重/余数、数据模板、实际内容尺寸与约束、七项颜色、内容色继承及 tonal elevation；
动态用例覆盖选择反向、两种 motion、全矩形 hover、按压/取消/快点、禁用、换主题、键盘和非标准图标按压映射。
两端调用真实组件，使用同样事件顺序与连续 16ms 帧网格；几何标签/图标用于隔离字体栅格。

### 外层最小高度与边距（本轮授权）

固定 `Surface` 传递最小约束，随后 `windowInsetsPadding` 扣除尚未消费的上下边距，最后 `defaultMinSize` 仅在内层最小值为零时提供默认值。原面板在此处丢失或重复计算了外层最小值。Avalonia Border 只传剩余可用尺寸，`MaterialWindowInsets.DefaultMinHeightPx` 补上最小值传递。显式高度、运行时最小高度、祖先已消费和边距耗尽由 WindowInsetsDefaultsTests 覆盖。传统栏空容器与具有自身最小高度的导航项分别采样。
