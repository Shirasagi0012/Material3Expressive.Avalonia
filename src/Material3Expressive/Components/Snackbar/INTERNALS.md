# Snackbar 实现说明

使用方法见 [README](README.md)。组件分为外观/布局、应用请求状态与 Host 呈现生命周期三层；
不要把 Host 的卸载与应用请求的取消合并。

## 默认配置数据流

内部 motion 输入以 null 表示尚未绑定；挂载、重挂或资源临时失效时不构造无效弹簧，恢复后提交当前目标。已有动画保留其已捕获规格，不以 Expressive 常量补齐配置。

单/双行高度由主题 Token 绑定到 SnackbarLayout 配置属性，属性变化触发重新测量；布局不再直接查询 Token 或补 48/68 常量。Host 的缩放/透明度规格同样通过主题配置输入，FIFO、退出保留和目标提交帧不变。

默认数据动作/关闭按钮的父级前景输入绑定 ButtonThemeProperties 候选，由按钮主题转发到原生有效 Foreground；禁用默认、用户普通 Style 和局部值仍按正常优先级工作。Snackbar 动作主题的 12/8 Padding 与 LabelLarge 同样作为候选进入现有 size-class 路径，`.medium` 等尺寸配置不会被派生主题截断。Padding 基线保存在 ActionContentPadding Token。

内容宽度上限、留白、文字与基线间距由组件 Token 传入内部布局属性，保持原像素取整和分支约束顺序。DataMargin 同时驱动模板外边距与最小约束扣除；关闭按钮可见容器尺寸与最小交互占位独立。

## 固定上游与本地入口

固定版本见 [upstream-baseline.json](../../../../docs/upstream-baseline.json)：AndroidX
`f3ed195f0c9ef9eafe437351d974c9ec49ecc2ea`（Material3 `1.5.0-alpha27`）与 Core
`a9e47e8aa04c95cfe572ab4297c770f3cbfb234e`（`v1.13.0-alpha01`）。下述 Material3 路径均相对于
`compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/`。

固定两仓库的 Snackbar 组件源码一致。`ComposeMaterial3Flags.isSnackbarStylingFixEnabled`
为 false，当前移植 Legacy 分支，不公开未默认启用的 styling-fix 开关。

| 上游文件 / 关键符号 | 本地职责 |
| --- | --- |
| `Snackbar.kt`：`Snackbar` 的槽与数据重载 | [Snackbar.cs](Snackbar.cs)、[Snackbar.axaml](Snackbar.axaml)：内容优先级、默认按钮、槽环境和 Data 外侧留白 |
| `Snackbar.kt`：`LegacyOneRowSnackbar`、`LegacyNewLineButtonSnackbar` | [SnackbarLayout.cs](SnackbarLayout.cs)：约束、文字基线、测量顺序与 RTL |
| `SnackbarHost.kt`：`SnackbarHostState.showSnackbar`、`SnackbarData`、`SnackbarVisuals` | [SnackbarHostState.cs](SnackbarHostState.cs)：FIFO、结果、取消与过期回调 |
| `SnackbarHost.kt`：`SnackbarHost`、`FadeInFadeOutWithScale` | [SnackbarHost.cs](SnackbarHost.cs)：时长、状态提交帧、退出项和动画作用域 |
| `tokens/SnackbarTokens.kt` | [SnackbarTokenSource.cs](SnackbarTokenSource.cs)、[MaterialTokens.Comp.Snackbar](../../Tokens/MaterialTokens.Comp.Snackbar.cs) |

## 布局与内容不变量

保留 LegacyOneRowSnackbar/LegacyNewLineButtonSnackbar 的约束、测量顺序、整数像素
舍入、基线分支、RTL 相对放置及换行动作行的 Top 对齐。
OneRow 的 600 DIP 上限在 start/end 留白之后应用；NewLine 的上限在 start 留白之前应用。
普通单行默认高 48 DIP，多行文字至少 68 DIP；实际大小仍受上游布局关系和外部约束影响。
阴影 6 DIP、轮廓、InverseSurface/InverseOnSurface/InversePrimary 与字体从 Token 解析。
数据动作复用标准 Button，保留简单 TextButton 重载的 12/8 留白；关闭按钮使用 Core 内部
Filled.Close 路径，不替换为轮廓不同的 Material Symbols 字体图标。

Avalonia 没有 Compose 的 AlignmentLine 传播。局部布局读取实际 TextBlock 的首末文字基线、
ContentPresenter 和单子项 Grid，并读取已有标准 Button 的实际容器/文字度量。
默认字符串复用现有 MaterialLabelPresenter 的段落测量适配；消息采用 BodyMedium，
动作槽采用 LabelLarge，各槽保留各自内容颜色环境。

自定义槽用共享 `MaterialTextBaseline.First/Last` 发布基线，原生文字与 ContentPresenter 通过 Foundation 读取；标准 Button 的模板适配留在 Snackbar。
First 单独设置表示单行；Last 显式覆盖末基线，null 恢复自动读取。变化使消费者重新测量，即使 DesiredSize 不变。
BadgedBox 通过共享读取器转发锚点基线。组合容器按可见子项的实际排列合并，显式指定时可排除装饰内容。

本轮授权决定保留 Legacy 的尺寸与单行判定，修正一处缺失值运算。原来为复刻两份固定 `Snackbar.kt` 的
`LegacyOneRowSnackbar`，消息没有首基线时也把 `Int.MinValue` 加到文字位置再减动作基线。
Headless 实测清除消息基线会让原生 Retry 按钮移到 Y = 2147483617，两个方向均无法点击。
只在消息缺首基线而动作有首基线时采用同文件 `OneRowSnackbar` 的垂直居中公式。
动作无首基线仍从顶边放置，双方都有首基线仍对齐。回退可单独撤销该判定，应用可发布真实基线恢复文字对齐。

各槽通过 presenter 建立独立逻辑/继承关系，不能让正文直接继承声明处的文字角色。
关闭按钮继承 MaterialVibrantIconButtonTheme，消费自身的 DismissActionForeground、禁用颜色与状态层墨色。
模板 `PART_Layout` 的三个子项依次为消息、动作、关闭；布局算法依赖这一合约。
默认 `PART_DataAction` / `PART_DataDismiss` 才连接 Data 结果，更换模板先解绑旧按钮。
关闭提示在独立 Popup 树里，必须显式绑定当前 Snackbar 的 DismissActionText。

## 状态、动画和生命周期

ShowSnackbarAsync 公平 FIFO 排队。动作或关闭恢复当前请求，交付结果时退出动画可能仍在运行。
固定 SnackbarHost.kt 在 `Mutex.withLock` 内使用 `suspendCancellableCoroutine`。本地等待动作结果后再次检查调用方 token，保留恢复执行前取消优先的语义。清空当前消息时会同步通知
属性订阅者；即使通知抛错，外层 finally 仍向队列交还执行权，当前任务向调用方报告异常。
调用方取消会移除当前项或排队项。没有 Host 时，请求等待明确结果或取消。
Host 分离只结束自身计时和动画，不结束应用持有的请求；重挂显示当前项并重新计时。
普通超时经已有 AnimationScope.DelayAsync 使用根 TimeProvider，Short/Long 的 4/10 秒不受动画帧或 DurationScale 影响。
更换当前数据取消旧计时；只替换模板不重置期限。对应固定 SnackbarHost.kt 的 LaunchedEffect(currentSnackbarData) 与 delay。
应用按所属页面/任务的生命周期取消请求，状态入口与其他 Avalonia 内容状态一样通常在 UI 线程使用。

本轮授权修正跨线程通知。后台请求可在事件已取得订阅者列表后遇到换绑或卸载。原先读全局调度器会在
Headless 会话结束后把工作线程注册成下一会话的 UI 线程。现在派发到 Host 创建时的调度器，在更新前
核对当前订阅，仍由原请求持有结果和取消权。调用方无须修改。若回退此修复，应把通知限制在所属窗口
的 UI 线程并在关窗前结束后台请求。见 `BackgroundNotificationAlreadyInFlightWhenHostClosesCannotClaimANewDispatcher`。

State 立即变化；Host 在下一动画帧提交新呈现，保留固定 Compose 先采样旧动画、再重组的顺序。
Host 保留退出项，使用 FastEffects/FastSpatial spring 淡入淡出和缩放；透明度应用于完整子树
的合成结果，避免重叠内容改变效果。作用域由 ComposeAnimation 管理。

Float opacity/scale 通过 `BindAnimatedValue` 以 Animation 优先级投影到 double 属性。作用域结束时恢复本地值或绑定；`AnimatedPresenterValuesPreserveLocalValuesUntilDetach` 检查卸载和重挂。

Avalonia 没有 Compose 的 dismiss 语义入口，当前项 Pane AutomationPeer 通过 Invoke 提供关闭，
设置 Polite live setting；退出项为 Off。实际屏幕阅读器播报尚未验证。

## 确认依据与共享能力

本轮授权删除在消息布局中查找 ButtonLayout 并重算按钮高度、对齐和标签位置的分支。
固定两端 `LegacyOneRowSnackbar` 只读取动作的首基线，旧分支漏掉非 TextBlock 的内容和替换模板。
现在共用 `ContentControl.Presenter` 的实际位置，模板装饰文字不参与，见
`ActionBaselineFollowsRegisteredPresenterInDefaultAndCustomTemplates`。

[共享显式基线](../../../../docs/DECISIONS.md#24-自定义内容的显式文字基线) 规定自定义槽的覆盖与自动读取顺序。
排版与 Surface 描边分别复用[共享文字决定](../../../../docs/DECISIONS.md#聚合-textstyle-与-token-层文字单位换算)
和 [Surface 决定](../../../../docs/DECISIONS.md#surface-圆角描边)。

## 一致性边界与验证

BadgedBox 和其他已排列子项的组合已通过 `badge-baseline.snackbar.*.composite` 验证。清空锚点时保留可见动作，差异及回退见[共享决定](../../../../docs/DECISIONS.md#24-自定义内容的显式文字基线)。
Avalonia 没有专用 dismiss 模式。[SnackbarPresenter 的自动化节点](SnackbarHost.cs) 通过 Invoke 调用当前数据的 Dismiss。真实辅助技术、实体桌面与其他操作系统的行为仍待实机验证。阴影和缩放的双端结果不覆盖任意字体的文字栅格。

- [SnackbarHostStateTests](../../../../tests/Material3Expressive.Tests/SnackbarHostStateTests.cs)：默认时长、FIFO、当前/排队取消、结果交付前取消、通知异常后的队列交接、自定义数据与幂等结果
- `SnackbarTimeoutTests` 用现有 ManualTimeProvider 检查精确期限、动画速度独立性、队列、状态/模板替换、卸载和重挂；默认系统时间仍由 SnackbarHostTests 覆盖。
- [SnackbarHostTests](../../../../tests/Material3Expressive.Tests/SnackbarHostTests.cs)：退出保留、状态/模板替换、真实 4/10 秒超时、卸载/重挂与 automation
- [SnackbarButtonThemeTests](../../../../tests/Material3Expressive.Tests/SnackbarButtonThemeTests.cs)：动作度量、字体、Core Close 路径、交互布局与颜色
- [SnackbarTests](../../../../tests/Material3Expressive.Tests/SnackbarTests.cs)：硬/软换行与基线、同行/换行、RTL、Token、槽替换、默认动作/关闭的 Headless 点击
- [SnackbarCases.cs](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/SnackbarCases.cs) 与 [SnackbarCases.kt](../../../../tests/VisualParity/reference/src/main/kotlin/cases/SnackbarCases.kt)：`snackbar` / `snackbar-host` 的独立真实组件、约束、动画中断、队列与合成透明度

双端 Host 卸载必须实际移除 composition 内容，应用 coroutine 不跟着 Host 移除。
同一帧前连续改 mounted 两次可能被重组合并，不能当作已测卸载。非文字槽做像素比较，真实文字
布局由 Headless 测试覆盖；不能把排除文字的 parity 说成文字栅格一致。
[Catalog 示例](../../../Material3Expressive.Catalog/SnackbarDemo.axaml) 提供实际主题下的操作入口。

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj -c Release --filter "FullyQualifiedName~Snackbar"
./tests/VisualParity/parity.ps1 self-test --family snackbar --require-match
./tests/VisualParity/parity.ps1 self-test --family snackbar-host --require-match
```

参考环境与报告解释见 [VisualParity](../../../../tests/VisualParity/README.md)。

`TextBaselineIntegrationTests` 检查显式基线变化、只给 Last 的槽、Margin 和原生文字。`ClearingMessageBaselineKeepsTheActionVisibleAndClickable` 双方向验证清除、鼠标激活、恢复以及只给 Last。双端 `snackbar.dynamic.baseline.false.*` 在 clear 样本保留有意差异，4× 下 Core 动作 Y = −536870848 DIP，Avalonia 为 108 DIP。`snackbar-host` 的非文字夹具需保证两端内容的裁剪配置相同。

<a id="显式容器路径2026-11-08-本轮授权"></a>

## 显式容器路径

固定两仓的内容槽和 Data 重载都把 shape 交给 Surface。`Snackbar.Shape` 直接绑定到 MaterialSurface，null 时使用 CornerRadius。
背景、阴影、内容裁剪使用同一实际轮廓，Host 的缩放/透明度、队列结果与计时语义不变。
Catalog 的自定义消息展示切角；行为测试覆盖 live 角值、清除回退、尺寸不变及重挂。
双端 snackbar 增加切角/百分比/凹路径、深色、RTL、动作换行造成的尺寸变化、换路径与清除。

Host 仅在动画返回 `Finished` 时移除退出层，中断入场后仍保留正在退出的消息。SnackbarLayout 已按物理位置放置槽，内部 ContentPresenter 使用逻辑起点以免 RTL 再次镜像。

本轮授权修正了 Host 离屏边界。固定 `SnackbarHost.kt` 的缩放和透明度来自同一个 graphicsLayer。
`SkikoGraphicsLayer.nonAndroid.kt` 在 alpha < 1 时分配以层尺寸为界的缓冲。Avalonia 默认把外部阴影也计入子树，
导致 shaped interrupt 的 224 ms 帧内侧逐像素一致，外侧仍有 27163 个像素的通道差超过 4。
直接 ClipToBounds 会把变换后的边缘舍入到最近像素，64 ms 帧会损失 1098 个边缘像素。
按设备像素向外取整并在不透明后解除裁剪，保留父层整体合成。自定义模板需把淡入时仍要显示的装饰计入槽尺寸。
回退只需移除离屏边界绑定。左右中断、正常消失、重叠和普通中断 70 个 4× 样本均在原容差内，
另有 1× Headless 验证分数边缘和阴影恢复。

## 无障碍推荐时长

固定 AndroidX 与 Core 的 SnackbarHost.kt 调用 AccessibilityManager.calculateRecommendedTimeoutMillis，传入 containsIcons=true、containsText=true 和 actionLabel != null。Core 的 DefaultAccessibilityManager.skiko.kt 返回原始时长。Avalonia 将可选推荐策略暴露在 SnackbarHost，缺省采用同一桌面规则。返回 long.MaxValue 时等待业务操作，非正值在提交时结束请求。普通时长独立于动画帧计时；超过系统计时器单次上限的有限期限分段等待。

`snackbar-timeout-policy` 在推荐期限前后无帧取样，再推进退出动画，分别检查超时状态和动画呈现。

## 窗格和关闭按钮的可访问名称

固定 AndroidX 与桌面 Core 的 `SnackbarHost.kt` 用 `Strings.SnackbarPaneTitle` 发布窗格标题，`Snackbar.kt` 的数据重载从 `Strings.SnackbarDismiss` 取得关闭图标与提示的文本。桌面默认值来自固定 Core 的 `material3/l10n`。例如 en-US 为 Alert / Dismiss，fr-FR 为 Alerte / Fermer，zh-CN 为 提醒 / 关闭。宿主通过现有 `MaterialTranslations` 按语言、地区及英文回退选择翻译；这五个与对话框和抽屉共用的键见 [OverlayStrings.json](../../Foundation/Overlays/OverlayStrings.json)。

`SnackbarHost` 的 `AutomationProperties.Name` 作为实际呈现窗格的名称回退。窗格自身的绑定、样式与本地名称优先，宿主改名时重新计算有效值。关闭按钮及其独立弹层的 PlainTooltip 均读取 `DismissActionText`。控件在创建时提供非空的语言默认值，主题在消息数据变化时按当前 UI 语言重新解析候选值，应用样式、绑定和本地文本遵循 Avalonia 原生优先级；清除覆盖后恢复本次语言的默认文本。行为及区域回退验证见 [OverlayAccessibleNameTests](../../../../tests/Material3Expressive.Tests/OverlayAccessibleNameTests.cs)。
