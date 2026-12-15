# NavigationRail 实现说明

## Token 配置路径

内部必需 spring 的 stiffness 必须大于零。模板首次挂载、重挂或资源暂时撤回时，未就绪配置不构造或提交运行时 spring；有效配置恢复后重新提交当前视觉目标。正在运行的通道继续使用已验证并捕获的规格，不回退 Expressive、Snap 或另一套默认值。

尺寸与运动规格由主题 Token 绑定到内部布局属性；按压映射读取同一有效宽度，不再重新查询 Token。颜色仍由公开颜色属性输入，动画只写内部呈现结果。固定按压偏移、布局舍入、时序及选择状态所有权不变。

本文面向维护者；使用入口见 [README.md](README.md)。固定基线以
[upstream-baseline.json](../../../../docs/upstream-baseline.json) 为准：
AndroidX `919e948eaa351c590e7e6fc89d4014fad7a6e78c`（Material3 1.5.0），
Compose Multiplatform Core `81dc27113bb08670ce8db88a70bdb2bff2328c06`（v1.13.0）。
默认逻辑对照 AndroidX，桌面输入与平台实现对照 Core，不用浮动 HEAD 替代。

## 上游与本地职责

主要入口是固定提交的 [AndroidX NavigationRail.kt](https://github.com/androidx/androidx/blob/919e948eaa351c590e7e6fc89d4014fad7a6e78c/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/NavigationRail.kt)
及 [Core NavigationRail.kt](https://github.com/JetBrains/compose-multiplatform-core/blob/81dc27113bb08670ce8db88a70bdb2bff2328c06/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/NavigationRail.kt)。
下文 Material3 路径均以 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/` 为前缀。

两个固定仓库的 NavigationRail.kt 相同；交互、ripple 与 animate*AsState 提交顺序另按固定 Core 核对。

| 上游符号 / 文件 | 本地职责 |
| --- | --- |
| NavigationRail、NavigationRailDefaults | [NavigationRail.cs](NavigationRail.cs)、[NavigationRail.axaml](NavigationRail.axaml)、[NavigationRailLayout.cs](NavigationRailLayout.cs)：header、ItemsPresenter、尺寸与 inset |
| NavigationRailItem、placeIcon / placeLabelAndIcon | [NavigationRailItem.cs](NavigationRailItem.cs)、[NavigationRailItemLayout.cs](NavigationRailItemLayout.cs)：外部选择、内容槽、布局与动画 |
| NavigationRailItemColors、tokens/NavigationRailTokens.kt | [NavigationRailTokenSource.cs](NavigationRailTokenSource.cs)、[组件 Token](../../Tokens/MaterialTokens.Comp.NavigationRail.cs) |

## 布局、反馈与动画

- `NavigationRail.axaml` 组合 MaterialSurface、header、Insets Border 和 ItemsPresenter。
  `NavigationRailLayout` 填满有限高度，标准布局的最小宽为 80 DIP，上下各留 4 DIP，项间距为 4 DIP，
  header 到第一项的间距为 16 DIP。Compact 的最小宽为 52 DIP，上下留白和项间距为 2 DIP，header 间距为 8 DIP。
  Standard 的 `ItemMinHeight` 为零，沿用上游指示器宽度作为下限。Compact 将项目下限设为 36 DIP，圆形指示器在 18 DIP 图标两侧各留 6 DIP，换成 24 DIP 图标时仍在命中区内。见 `NavigationRailDensityTests`。
  项间距由默认 `ItemsPanel` 消费。自定义面板使用其自身的布局规则。
- `NavigationRailItemLayout` 翻译 placeIcon / placeLabelAndIcon：独立测量 icon、label、
  动画指示器与完整 ripple 区域；保留实际 icon 尺寸推导 pill、由指示器高度与图标尺寸之差推导的垂直留白、
  受约束布局和按物理像素舍入。selected-only label 在 sizeProgress 为零时不绘制。
- Icon presenter 将 NavigationRail.IconSize（Standard 24、Compact 18 DIP）作为 MaterialSymbol.DefaultSize 传给无显式尺寸的
  MaterialSymbol；自定义图标仍按实际测量值布局，不通过外层尺寸属性裁限。
- Item 的 icon/text 颜色、指示器透明度和尺寸通过共享 `SelectionIndicatorAnimation` 使用四条 `AnimatedState`。
  EffectsDefault 控制颜色与透明度，SpatialFast 控制尺寸；尺寸只下限裁到零，保留过冲。
  目标合并、反向中断与 Scope 连接由 AnimatedState 管理；不再由组件手动等帧或启动动画任务。
  detach / 模板替换释放作用域，重挂载按当前目标初始化。
  与普通 Bar 共用[布局属性和模板订阅](../NavigationBar/INTERNALS.md#共享选择动画)。Rail 自行测量与放置，并按最小宽度映射按压位置。
- 复用共享 ripple 与状态层。[按压位置](../NavigationItem/INTERNALS.md)按分别舍入的 token 宽度差映射，标准尺寸在整数密度为 `(12, 0)`，
  不减去实际 pill 位置。无标签的 pill/ripple 为圆形；有标签使用 ActiveIndicatorShape。
  透明度在独立合成层处理，避免把 graphicsLayer alpha 提前量化进背景或标签画刷。
  模板布局容器使用透明背景，让整个 Item 矩形参与 hover 与点击命中，包括图标与标签之间的空隙、
  胶囊外的留白；反馈仍仅绘制在胶囊内，对齐上游外层 Box.selectable 与内层 indication 的分工。
- `NavigationRailTokenSource` 保留动态 System Token 引用和禁用色 0.38 alpha 派生。
  容器默认内容色按上游 contentColorFor 的角色顺序匹配，未知容器色继承父级 Foreground；
  明确设置 Foreground 具有优先级。Item 的图标/标签颜色与 ripple 的容器环境色各自消费。

Item 的外部选择值与 Button 激活分离，Space / Enter 松开请求 Click；无论 Click、Command 还是 automation Select
都不修改 IsSelected。标签退场时 icon 语义立即恢复，仍被放置的 label 保留语义直到尺寸进度裁到零。
ISelectionProvider 报告状态，不替应用维护互斥。

共享[交互激活职责](../../../../docs/DECISIONS.md#12-共享交互反馈与键盘激活职责)、
[桌面焦点过滤](../../../../docs/DECISIONS.md#16-core-desktop-原生焦点反馈)及
[聚合排版](../../../../docs/DECISIONS.md#10-聚合-textstyle-与-token-层文字单位换算)仍由 Foundation 维护。

## 已确认适配

应用持有选择状态，以内容或模板提供图标和标签。WindowInsets 采用[窗口默认值](../../../../docs/DECISIONS.md#72-窗口边距的默认来源与选边本轮授权)或宿主的显式物理值。Item 的按压坐标使用固定 `(12, 0)` 偏移。

<a id="2026-11-09窗口-insets-消费接入"></a>

固定两端的 `windowInsetsPadding` 由控件的 PaddingScope 实现。模板 Border 只应用未消费部分，逻辑内容继承累计消费值，RTL 在 Border 处转换物理边。`NavigationInsetsTests` 和双端 `navigation-insets` 覆盖祖先更新、清除及嵌套图标。

<a id="共享选择动画2026-10-15"></a>

Rail 与常规 Bar 共用同一套[选择动画及生命周期](../NavigationBar/INTERNALS.md#共享选择动画)。

<a id="已有观测与未验证范围"></a>

## 一致性边界

几何夹具未验证真实字形栅格、桌面实机输入或屏幕阅读器。重叠波纹存在 Core 重复捕获不稳定，源事件帧中可观察到属性即时更新与 Core 重组提交的差异。

公开 `InteractionSource` 连接已有 MaterialInteractionController，null 使用每实例私有源。
挂载连接、卸载断开；更换源取消原生 starts 并重建 indication，不重放旧源事件，也不改变外部选择状态。
外部按压沿用组件既有 owner 坐标映射；禁用只结束原生输入，仍由外部发出者结束自己的交互。

`NavigationInteractionSourceTests` 覆盖身份配对、禁用、源替换、重挂和键盘输入；双端
`navigation-source` 覆盖重叠按压、源替换、悬停/焦点交接、RTL 与非标准图标尺寸的映射。

## 验证入口

从仓库根目录执行，环境与结果含义见 [VisualParity](../../../../tests/VisualParity/README.md)：

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter FullyQualifiedName~NavigationRailTests
./tests/VisualParity/parity.ps1 prepare-reference --family navigation-rail
./tests/VisualParity/parity.ps1 run --family navigation-rail
./tests/VisualParity/parity.ps1 self-test --family navigation-rail
```

固定参考源码与配置不变时，无需每次 prepare-reference。
[NavigationRailTests.cs](../../../../tests/Material3Expressive.Tests/NavigationRailTests.cs)、
[Avalonia 双端用例](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/NavigationRailCases.cs)和
[Compose 用例](../../../../tests/VisualParity/reference/src/main/kotlin/cases/NavigationRailCases.kt)是已跟踪的复现入口。
Catalog 入口为 [MainWindow.axaml](../../../Material3Expressive.Catalog/MainWindow.axaml)。

[NavigationRailHitTestingTests](../../../../tests/Material3Expressive.Tests/NavigationRailHitTestingTests.cs)另覆盖实际命中区。
主测试涵盖 Token、布局、命令/CanExecute、自动化、动态内容色、模板替换与重挂载。
双端覆盖三种标签策略、selection/enabled、Header、RTL/Insets、内容尺寸、受限布局、状态色和两种 motion，
并以同一事件帧与 16ms 网格检查按压、取消、禁用、主题和键盘输入。
