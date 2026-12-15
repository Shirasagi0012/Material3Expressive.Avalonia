# TimePickerDialog 实现说明

使用入口见 [README](README.md)。固定基线来自 [upstream-baseline.json](../../../../docs/upstream-baseline.json)：
AndroidX `919e948eaa351c590e7e6fc89d4014fad7a6e78c`，Core `81dc27113bb08670ce8db88a70bdb2bff2328c06`。

## 源码与布局

`compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/TimePickerDialog.kt`
中的 TimePickerDialog、TimePickerDialogLayout、TimePickerCustomLayout 是主依据；
两端固定源码的这些实现一致。TimePicker.kt 中 ClockDialMinContainerSize=200 DIP 决定横向分支阈值。

TimePickerDialogLayout 保留内容、动作、标题的测量顺序；自然宽度是内容宽加 48 DIP。
内容宽大于高且高至少 200 时横排；有限高度填满上限，无限高度为内容高+动作高+28。
横向使用 16 顶部、4 内容动作间距、8 底部，将剩余空间平分；高度至少 384 时动作再上移 16。
纵向为顶部 24 + 标题 + 内容 + 动作 + 底部 24。
上述边距、横向附加空间与动作偏移由 TimePickerDialog 专属 Token 接入内部布局属性，测量和排列共用输入并响应动态资源更新；200/384 DIP 分支阈值保持固定。
place() 使用物理坐标；RTL 只影响动作 Row 和槽内内容，不二次镜像整体。
Surface 传递调用方最小宽度；Avalonia 的 Measure 参数仅表示上限，所以模板内容容器保留该最小值，
其子内容继续按零最小宽度测量。自定义布局报告的自然尺寸被外部约束收紧时，保留 Compose 的居中偏移。
TimePickerDialogActions 保留按声明顺序测无权重子项、弹性 Spacer、8 DIP 间距，不换行。

Surface 使用 Dialog 的颜色、圆角与 ContainerElevation，tonal elevation 不转成投影。
标题是调用方内容：核心入口没有排版或底部 padding，不把 Defaults.Title 的组合强塞进槽。
字体/内容颜色通过现有 Typography 与 ContentColorFor 能力传递。

## 已确认决定

2026-10-11，维护者确认 TimePickerDialog : Dialog；Content、ConfirmButton、DismissButton、
Title、ModeToggleButton 及对应 Template；沿用 IsOpen/DismissRequested，按钮和模式状态属于调用方。
不额外公开 TonalElevation，保持上游固定传 DialogTokens.ContainerElevation。

复用 [Foundation Dialog](../../Foundation/Overlays/README.md) 的 PopupOverlayLayer、模态、焦点与动画；
模板保持 PART_Root / PART_Modal / PART_Scrim / PART_Surface / PART_DialogContent。
内容由实际 presenter 持有逻辑关系，继承 Surface 环境；不新增共享宿主或动画机制。

## Vibrant 入口

`VibrantTimePickerDialog : Dialog` 具有 Content、ConfirmButton、DismissButton、ModeToggleButton 及对应 Template，
不继承无意义的 Title API。固定 AndroidX / Core 的 TimePickerDialog.kt 全文一致。
VibrantTimePickerDialogLayout / VibrantTimePickerCustomLayout 使用 SurfaceContainer、ExtraLarge 和固定 tonal Level3。
Vibrant 圆角直接读取 Sys.Shape.ExtraLarge，不依赖普通 Dialog.ContainerShape 的局部覆盖。

两个模板复用内部 TimePickerDialogLayout：普通模板有 title/content/actions 三项，Vibrant 只有 content/actions。
内容先测量、动作随后、普通标题最后；两者均保留 200 DIP 横向判定、物理坐标排列、传入最小宽度和受约束后的居中偏移。
Vibrant 纵向水平留白使用 VibrantHorizontalPadding（12 DIP），横向使用 VibrantLandscapeHorizontalPadding（24 DIP）。
上下各 12 DIP，内容至动作间距纵向 12、横向 24 DIP。横向额外高度合计 48 DIP，
剩余高度只在内容起点计入一半，动作紧随固定间距，没有普通入口的 384 DIP 上移分支。
动作继续复用 TimePickerDialogActions 的顺序测量、弹性 Spacer 和 8 DIP 间距，不新建共享布局或宿主。
新组件复用 Dialog 的生命周期、输入和模态机制，模板合约与普通入口相同。

## 验证入口与边界

- [PickerDialogTests](../../../../tests/Material3Expressive.Tests/PickerDialogTests.cs)：200 DIP 阈值、槽模板、
  实际按钮输入、关闭请求、重开和卸载。
- [TimePickerDialogCases.cs](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/TimePickerDialogCases.cs)：配置展开。
- [PickerDialogScene.cs](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/PickerDialogScene.cs) 和
  [PickerDialogCases.kt](../../../../tests/VisualParity/reference/src/main/kotlin/cases/PickerDialogCases.kt)：两端独立调用真实 API。

非文字几何和实际继承色覆盖可选槽组合、主题、RTL、宽高约束、横向 200/384 边界；动态覆盖主题、
槽、内容高度、动作宽度、点击/关闭请求及进出场中断。日期、普通时间与 Vibrant 时间容器复用槽/输入夹具，双端各自调用真实 API。

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj -c Release --filter FullyQualifiedName~PickerDialogTests
./tests/VisualParity/parity.ps1 self-test --family time-picker-dialog --require-match
./tests/VisualParity/parity.ps1 self-test --family vibrant-time-picker-dialog --require-match
```

self-test 实际采集双端并验证重复性及额外被动截图；结果按输出路径读取。
非文字槽的结果不涵盖实际文字排版；输入、屏幕阅读器及 DPI 的实机验证范围见 [Dialog 宿主](../../Foundation/Overlays/README.md#当前边界)。

自定义/透明背景且未显式设置环境内容色的新增 Vibrant 场景保留双端差异：Core 的默认 LocalContentColor 为黑色，
本地宿主默认继承 OnSurface。ContentColorFor 的角色匹配/ambient 回退符合现有共享契约，不能在组件内强制黑色。
额外场景分别显式设置 `CompositionLocalProvider(LocalContentColor provides Color(0xFF448855))` 与
外层 `Grid TextElement.Foreground="#448855"`，分别检查同一环境下的回退。
本轮授权保留本地根环境 OnSurface。原来未统一是为了让应用控制可读性，且现有内容继承已覆盖深色主题。
复验 `vibrant-time-picker-dialog.static.colors.{custom,transparent}` 的四个槽，Core 为黑色，
本地为 #1D1B20。显式同色的 `static.ambient.custom.dark` 与 `static.ambient.transparent.light` 均完全相同。
因此不把参考的根默认黑色强加到所有主题。应用可显式覆盖，移除覆盖即恢复。

<a id="defaults-辅助组件2026-11-08-本轮授权"></a>

## Defaults 辅助组件

固定 AndroidX/Core 的 TimePickerDialog.kt 实现一致。TimePickerDialogTitle 读取固定 Core 字符串，
LabelMedium/20 DIP bottom padding 对应 Title；TimePickerDisplayModeToggle 与 TimeScrollDisplayModeToggle
分别对应 DisplayModeToggle/ScrollDisplayModeToggle。分支保持原等值比较，额外模式仍走上游 else，
不推断目标、不自动写回应用 DisplayMode。公开 Click 别名直接监听内部 IconButton 的原生冒泡事件，
Command 绑定至实际按钮，不复制执行或 CanExecute 逻辑，自动化暴露实际按钮。

IconButton 的 Content 提供矢量图标槽，图标按两种切换器的显式 tint 绑定 OnSurfaceVariant。
Keyboard/Schedule/SwipeVertical 从固定 internal/Icons.kt Filled 路径逐命令转换，保留 24×24 viewport、
非零填充和不自动镜像；不是字体图标近似。TooltipBox/PlainTooltip 保留 Above 定位、非持续状态、
独立生命周期和本地化描述。Culture 显式更新即时刷新；不新增全局语言服务或每组件计时器。

TimePickerDialogDefaultsTests 覆盖本地化、Token/显式文字、native Click/Command、CanExecute、
状态不写回、焦点提示、卸载重挂；time-dialog-defaults 双端调用真实 Defaults，对比三模式、两方向、
明暗主题、英法中文、状态变化、按压、悬停、焦点/Escape 和提示反向，包含真实文字和固定矢量。
平台根内容色不同的原始诊断用例单独保留，匹配环境用例显式提供相同黑色内容环境和 Tooltip 配色。
文字像素仍以报告为准，不能由标签/排版读数相等推定完全一致。

`time-dialog-defaults` 的标题与提示仍有文字栅格差异；默认环境色的诊断和显式设置相同环境色的用例分别保留。

<a id="显式-shape-接入2026-11-08"></a>

## 显式 Shape 接入

固定 AndroidX 对应 Dialog 源码公开 shape；本地普通样式属性直接传给现有 Surface，
共用其圆角、路径、内容 clip 与轮廓生命周期。未新增弹窗动画、布局或形状缓存。
`Shape` 为 null 时使用 CornerRadius。

`DialogShapeTests` 覆盖四类弹窗的原生动作、配置观察、退出中重开和关闭后重开。
`dialog-shape` 检查形状、RTL、受限尺寸、进退中断、主题和模式替换。
