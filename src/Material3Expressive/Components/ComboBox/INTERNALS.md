# ComboBox 维护说明

使用方法见 [README.md](README.md)。本文记录上游对应、模板机制、已确认边界和尚未实现的部分。
通用移植要求见 [PORTING.md](../../../../docs/PORTING.md)。

## 上游与本地入口

固定版本以 [upstream-baseline.json](../../../../docs/upstream-baseline.json) 为准：
AndroidX `f3ed195f0c9ef9eafe437351d974c9ec49ecc2ea`，Core `a9e47e8aa04c95cfe572ab4297c770f3cbfb234e`。
Compose Material3 没有 ComboBox。本主题对应的是 `ExposedDropdownMenuBox` 与官方只读样例，不是可组合调用的菜单 API。

| 上游 | 本地 |
| --- | --- |
| `ExposedDropdownMenuSamples.kt` / `ExposedDropdownMenuSample` | 关闭态字段加弹出层的唯一菜单外观 |
| `ExposedDropdownMenu.kt` / `ExposedDropdownMenu`、`ExposedDropdownMenuDefaults.TrailingIcon` | 模板内 `PART_Popup`；箭头立即旋转 180° |
| `ExposedDropdownMenu.kt` / `ItemContentPadding` | `ComboBoxItem.Padding` 为 16,0 |
| `Menu.kt` / `DropdownMenuContent`、`SelectableDropdownMenuItem` | `MaterialSurface` 与 `ComboBoxItem` 主题 |
| `MenuDefaults.groupStandardContainerColor`、`standaloneGroupShape`、`itemShape` | `Menu.StandardContainer`、`Menu.VerticalShape`、弹出层写回 `ItemShapes` |
| `TextField` / `OutlinedTextField` 的单行装饰 | `ComboBoxField`，标签插值调用 `TextFieldLayout.InterpolateLabelStyle` |

只读样例把 `ExposedDropdownMenu` 的容器色和形状改成单组 Standard，内容仍进入 `DropdownMenuContent`。
因此表面内边距是 `Menu.BaselinePadding`（垂直 8），不是 `DropdownMenuGroup` 的 `Menu.VerticalPadding`（垂直 2）。
样例没有调用 `heightIn`。可编辑样例的 baseline 普通行和 `heightIn(max = 280.dp)` 不进入这套主题。

`ExposedDropdownMenuDefaults.textFieldColors()` 使用 autocomplete token。本轮关闭态颜色跟随现有 TextField token，
不另建一套 autocomplete 调色板。

## 模板合约

- 隐式 `{x:Type ComboBox}` 基于 `MaterialFilledComboBoxTheme`。Outlined 必须使用 `MaterialOutlinedComboBoxTheme`，它同时设置 `Outlined`、`LabelPosition=Cutout` 和描边色
- 必须保留 `PART_Popup` 与 `PART_ItemsPresenter`。容器类型固定为 `ComboBoxItem`，不能把 `DropdownMenu` 或 `MenuFlyout` 嵌进模板
- `PART_EditableTextBox` 使用 `MaterialComboBoxInputTheme`，输入文字与选择框一样是 BodyLarge。不能让它落入隐式 TextBox 主题，否则字段里会再套一层 TextField，字号也会退回平台默认值
- 占位符由外层 `ComboBoxField` 绘制。可编辑时同时看 `Text` 和内部 `PART_TextPresenter.PreeditText`
- 未选择时选择框不套用 `ItemTemplate`。`FuncDataTemplate<T>` 对引用类型匹配 null，而 `ContentPresenter` 会在 `Content` 为空时仍构建已匹配的模板，字段里会多出一行空数据
- 前导图标由 `ComboBoxField` 写入；尾部箭头不是 `TrailingIcon` 槽
- `ComboBoxThemeDefaults` 承接状态色，再绑定到原生 `Foreground` / `Background` / `BorderBrush` / `PlaceholderForeground`，应用的本地值可以覆盖
- 聚焦外观使用 `:focus-within` 与 `:dropdownopen`，覆盖内部 TextBox 和展开菜单；颜色优先级与 TextField 相同：禁用、错误、聚焦/展开、普通
- 弹出层 `ShouldUseOverlayLayer=True`、`WindowManagerAddShadowHint=False`，并在打开时给 `OverlayPopupHost` 和其 `LayoutTransformControl` 取消 `ClipToBounds`，否则 Material 阴影会被裁掉。这与原生 MenuFlyout 不加 Material 阴影的决定无关
- 默认将弹出层宽度绑定到整个控件的实际宽度，包含支持文字。`MaxHeight` 绑定原生 `MaxDropDownHeight`

## 菜单项

`ComboBoxPopupChrome` 在容器准备、序号变化、项数变化和菜单打开时调用 `MenuDefaults.ItemShape`。
虚拟化面板在 `ContainerPrepared` 期间还不能通过 `ContainerFromIndex` 找到当前容器，因此事件参数上的容器要直接写入。
单项保持 null，圆角回退到 `Menu.ItemShape` / `Menu.SelectedItemShape`。多项的首尾圆角与独立菜单相同。
只有一组：没有组间距、组 hover 形变，也没有把分隔线解释成组。

项主题对应 `SelectableDropdownMenuItem`：BodyLarge、外沿水平 4、内容水平 16、选中勾。
勾和自定义选中图标共同使用 `DropdownMenuLeadingIcon` 的 Transition；未选中宽度为 0 时，文本仍留出 8 DIP，对应 `MenuArrangement` 的 leading spacing。
选中勾和下拉箭头使用固定 Core `internal/Icons.kt` 的 Check / ArrowDropDown 向量，24×24 画布按对应 Token 缩放。
勾的普通、选中和禁用颜色分别使用 LeadingIcon、StandardSelectedContent 和 DisabledIcon；退出期间颜色立即切换，宽度和 alpha 继续过渡。
RTL 的展开仍锚在物理右端，遵循固定 `EnterExitTransition` 内部的 LayoutDirection.Ltr。
透明度使用 Animation 优先级贡献，卸载时恢复基础值。Popup 重开时 ScopeChanged 续跑原 Transition，避免祖先作用域更换后动画停滞。
项背景普通及禁用时为 StandardContainer，选中且启用时为 StandardSelectedContainer；内容按逻辑起点放置，不拉伸固定尺寸子内容。
默认等宽时项不设置 `MaximumIntrinsicWidth`，因此可以跟着宽于 280 的字段伸展。`MenuItemChrome` 的键盘钩子只在 owner 是 `MenuItem` 时接入，ComboBoxItem 复用它的尺寸、颜色及选中轮廓动画。

固定两仓 Menu.kt 的 `shapeByInteraction(MenuItemShapes, selected, ...)` 为每项接收两个轮廓。早期模板用 ButtonSurfaceState 表达示例中的圆角。本轮按用户授权将两个端点交给菜单已有的 MenuItemShapeMotion，ComboBoxItem 以 IsSelected 驱动，普通及选中路径分别回退到原分组角值。两端都是角形时由 FastSpatial 驱动，任一端为通用路径时直接切换。原生选择与关闭入口继续使用同一容器。

`combo-box-item-shape` 的 24 例重复稳定、无执行错误，所有截图均在现有门禁内。首次运行的两个不对称圆角 RTL 用例将 Avalonia 的局部左上角 20 DIP 与 Core 的可见左上角 4 DIP 比较，两张初始图完全相同。按 Surface 到窗口的实际变换选择可见角后，初始值同为 4 DIP，复跑全部 24 例的结构读数一致，所有截图通过原门禁。行为测试在真实 Popup 验证属性原地修改、重开与清除。

固定 Menu.kt 在有 supportingText 时为选项上下各增加 2 DIP，主标签与说明纵排，尾部内容在 Row 中最后测量。ComboBoxItem 与原生 MenuItem 共用 NativeMenuRow 和可选内容的 MenuAppearance 附加属性，保留 ExposedDropdownMenu 示例的主标签字号及水平内容留白。可见槽测量后重新排列，即使整行仍由 Surface 分配相同高度，内容也会按新尺寸居中。

`combo-box-item-content` 覆盖实时增删、受限宽度、自定义排列、禁用与 RTL；文字槽采用可测量的非文字内容。真实 Popup 的行为测试另含仅模板内容的创建与移除。

## Vibrant 菜单

原来的配色来自 ExposedDropdownMenuSample 的单组 Standard 选择。依据本轮授权，Expressive 项也可通过已有的 MenuAppearance.ColorStyle 消费固定 MenuDefaults.kt 的 groupVibrantContainerColor 与 selectableItemVibrantColors。Popup 和原生容器沿逻辑树继承，禁用色优先于选中色；选中背景继续使用 MenuItemChrome 的颜色动画。Baseline 行使用它自己的 DropdownMenuItem 主题，显式 MenuBackground 继续覆盖默认表面色。

表现型选项使用 `Comp.ComboBox.ItemLeadingSpacing` 提供 8 DIP 的默认槽间距。16 DIP 的水平内边距来自
固定 ExposedDropdownMenuSample 显式传入的 `ItemContentPadding`，由独立的 `Comp.ComboBox.ItemPadding` 提供。

`combo-box-menu-appearance` 覆盖明暗、RTL、静态选项、动态选择反转与真实 Popup。Popup 整图有已知的字段选中值差异。
原生选择框呈现选中项标记，Compose 夹具的锚点内容为空。

## 菜单项水平排列

固定 SelectableDropdownMenuItem 将 horizontalArrangement 传入 Row。原生 ComboBoxItem 的默认布局保留已验证的文字可用宽度；显式排列时按 Row 顺序测量勾号槽及文字，取当前动画宽度和实际内容宽度，以物理像素调用共享 MaterialHorizontalArrangement，再将物理位置转换为 Avalonia 逻辑坐标。负间距参与测量。按本轮新增 API 授权扩大已有 MenuAppearance.HorizontalArrangement 附加属性的目标，保留 MenuItem 原有访问器，并添加 ComboBoxItem 访问器。

`combo-box-item-arrangement` 在两种方向下核验居中、两端对齐、绝对固定间距、负间距，以及选择中途反转。10 例的内容坐标和状态一致，整图在原门禁内，重复捕获稳定；记录见 `20261129-164015-270f67e1`。

## 已接受的差异

维护者在落地前确认：主题可以包含布局、动画和附加属性，选择、焦点、键盘和关闭仍交给 Avalonia 12.1.2 的 `ComboBox`。

- 文本和选择保持耦合。可编辑输入按完整文本匹配选择；Compose 里输入、选择和查询可以分开，主题改不了这个关系
- 打开菜单会聚焦当前项。可编辑关闭后回到文本框并全选。非聚焦 Popup 不能取消这个行为
- 菜单打开期间字段保持聚焦阶段。项在按下时就拿走焦点，选择要等松开；若这时按空字段回落，标签会先缩回中间再回到顶部。Compose 在菜单展开时把焦点留在锚点上，标签同样停在最小化位置
- 原先直接使用非虚拟的 `Popup.Close()`，选择后立即关闭；本轮修订为在实际关闭前完成退出，见下文。
- 折叠态的上下键、聚焦时的滚轮、ComboBox 自动化语义保持原生
- 显式选择 `CompactDensityTokenSource` 时，默认 Expressive 选项的绘制与交互最小高度均为 40 DIP。Standard 的两个 `Comp.ComboBox` 键分别以 `TokenRef` 引用 `Comp.Menu.VerticalItemHeight` 和 `Comp.Menu.MinimumInteractiveSize`，保留从选项资源作用域解析 Menu 键的行为。`MenuItemChrome` 按内容增长，继续让支持文字行保有垂直留白。应用可在单个 ComboBox 的资源中覆写两个组件键。
- 原决定使用 Avalonia 默认放置和翻转，使菜单保持在窗口内。本轮按菜单宽度变体的实测差异修订，依据和接入点见下文“菜单宽度”
- 内置箭头旋转是瞬间的，与上游 `Modifier.rotate` 一致，不是运动过渡
- 早期仅支持 Start，以保留最初只读菜单示例的默认锚点。依据本轮授权和两个固定源中相同的 TextFieldDefaults.kt、TextField.kt、OutlinedTextField.kt，现提供 Inside/Cutout 的展开、收起对齐及始终收起开关，Above 使用收起对齐。轮廓缺口在当前标签进度下按收起端对齐单独计算，RTL 由原生布局镜像处理。默认仍与原先的 Start 一致。早期前后缀缺口的接入见下文；基础菜单可通过 MenuVariant 单独选择

## 基础菜单

早期单组选中外观来自固定 ExposedDropdownMenuSample。按本轮授权，另提供固定 EditableExposedDropdownMenuSample 所用的基本 DropdownMenuItem 和 ExposedDropdownMenu 默认容器。Menu.kt 的无图标 Row 只有水平内容 padding，使用基础行高、透明背景，选中不启动勾或形状动画。示例显式提供 BodyLarge。字段外观与 MenuVariant 独立，已有默认项仍为 Expressive。

通过逻辑直接子项的主题选择器同时处理数据生成和显式 ComboBoxItem。仅切换 ItemContainerTheme 无法更新已经打开的显式容器，点击和关闭均继续走同一个原生 owner。`combo-box-baseline-menu` 在 96 / 360 DIP 锚点、长内容固有宽度及 LTR/RTL 共六例验证字段、项内容和菜单几何及完整截图。行为测试覆盖打开期间双向切换、点选和 Escape。

## 菜单开闭过渡

历史实现保留原生立即关闭，因为公开 Popup.Close 和 :dropdownopen 无法在退出期间保留项目树。本轮用户授权修订，依据固定 AndroidX/Core 同一 Menu.kt 的 DropdownMenuContent，以及 Avalonia 12.1.5 的 Popup.CloseCore。ComboBoxPopup 用一个局部 UnsafeAccessor 订阅原生 Popup.Closing，与 PopupFlyoutBase 拦截同一可取消通知。选项、Escape 和外部点击仍走原生路由；IsDropDownOpen 表达请求，DropDownClosed 在实际移除后触发。依赖即时关闭通知的调用方可改为观察 IsDropDownOpen 或 SelectionChanged；需要释放已呈现资源时继续用 DropDownClosed。随 Avalonia 升级需复验此内部入口。

缩放和透明度共用 Menu 的两轨 Transition 和 Token。在同一帧提交目标并按固定外层 currentState/target 守卫决定内容是否出现；中途重开保留仍在运行的过渡。布局位置提供者直接用锚点与菜单的物理交集给出缩放原点，RTL 转回局部坐标。卸载直接释放 Popup、动画和订阅。

`combo-box-menu-motion` 六例的 54 次采样均重复稳定，展开请求和实际呈现标志相等。六例仍有图像或几何超差。以进入 64 ms 的 LTR 样本为例，变换后的宽度 Core 为 179.992538、Avalonia 为 179.992521 DIP；截图中字段标签位置和菜单边缘也有差异。程序打开再关闭后，Core 字段仍聚焦，原生只读 ComboBox 在该场景中没有焦点，因而末帧标签和指示线不同。未调整容差。

## 验证

`ComboBoxTests` 的 9 项 Headless 测试覆盖隐式 Filled / Outlined、overlay 裁剪、项圆角、可编辑模板、
箭头开闭角度、未选择时不实例化 ItemTemplate、选择反向、重开后的宽度/alpha/背景色恢复、
调用方透明度保留、任务释放，以及菜单展开时的聚焦配色和错误/禁用优先级。

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter FullyQualifiedName~ComboBoxTests
./tests/VisualParity/parity.ps1 self-test --family combo-box-selection --require-match
./tests/VisualParity/parity.ps1 self-test --family combo-box
```

双端 `combo-box-selection` 隔离真实 ComboBoxItem，覆盖选中/普通、启用/禁用、明暗、LTR/RTL、
进入及中途反向。使用真实上游 Check 向量，内容为矩形标记，验证不包含文字栅格。
20 例在现有门禁内，结构读数相等，重复及额外截图稳定、捕获错误为零（`20261105-034157-2b4e3b9c`）；原始向量边缘差异保留在报告。

整项 `combo-box` 的最近结果为 `20261105-033650-45d3a5c3`：39 例执行错误为零、重复稳定，
30 例 equal / withinTolerance，9 例 different。下拉箭头、六个未选择菜单配置及错误/主题变更已进入现有门禁。
参考端字段颜色仍用 TextField / OutlinedTextField 默认色，沿用已确认的 autocomplete 调色板边界。
菜单场景保留既有固定 96 DIP 字段高度；`static.empty.*` 继续自动测量，不借固定高度隐藏差异。

剩余差异分别为：

- 两个自动高度空字段：Compose 58.5 DIP、本地 56 DIP，属于原生编辑行度量边界。
- 两个 focus 时间线在 160ms 的标签位置差 0.25 DIP；两个 reverse 时间线在 160/240ms 的进度差约 `7.45e-9`，后续一致。
- 此前两个 disable 时间线在禁用当帧，Core 装饰重建将标签进度复位，本地保留连续回落，400 ms 起一致。本轮开放自定义标签进度后，依据该观测同步恢复当前阶段进度；复验见下文。
- 已选择菜单配置中，本地字段呈现选中内容，参考夹具的空 TextFieldState 没有对应内容探针，保留 `notCompared` 与整体图像差异；菜单项独立覆盖见上述选择族。

这些结果不代表完整 ComboBox 一致，也不把既有差异改记为已接受。
位置、高度及开闭过渡的接入依据分别见本页对应小节。
真实桌面点击、输入法、无障碍树、文字栅格及跨 DPI 切换未经本次验收；没有发布或刷新参考快照。


## 菜单宽度

原主题以字段宽度为弹层最小宽度，目的是让菜单跟随字段、保留宽于 280 DIP 的选择区。本轮授权依据固定 ExposedDropdownMenuBoxScope.exposedDropdownSize 修订。matchAnchorWidth 为 true 时上游将 minWidth 和 maxWidth 同设为受约束的锚点宽度；false 时保留外层宽度约束，DropdownMenuContent 取各项固有宽度的最大值。Avalonia 的 MatchAnchorWidth 由两种字段主题共用，等宽时绑定实际字段宽度，自适应时让原生 Popup 测量内容并复用 MenuItemChrome 的固有宽度限制。原来依赖长项自动撑宽的调用方应设置 MatchAnchorWidth 为 false。

原生 Popup 默认让菜单中心对齐字段中心。它在宽度相同的旧例中与 Core 等效；按内容测量后，40 DIP 项的标记横坐标在 Core 为 208 DIP、原生默认值为 248 DIP。模板现在把真实锚点矩形、客户区、方向和菜单尺寸交给现有 ExposedDropdownMenuPositionProvider，先尝试逻辑起始边，再尝试末端和窗口边缘。下方放不下时按同一计算器尝试上方。此时仍沿用原生 MaxDropDownHeight 的 200 DIP 默认上限。

本轮依据用户对既有决定修订的授权，按固定两仓相同的 `calculateMaxHeight` 与 `exposedDropdownSize` 计算窗口内实际可用高度。原先绑定原生 MaxDropDownHeight 是为了沿用调用方的尺寸控制。现在主题默认上限为无限，显式上限仍由 Popup 消费；内部菜单与 ExposedDropdownMenu 共用物理像素计算。弹层挂载期间按整个字段在客户区的位置更新，完全离屏时使用扣除上下边距的整个客户区。需要保留旧上限的调用方可设置 MaxDropDownHeight="200"。Catalog 月份菜单演示窗口空间限制。长菜单沿用原生 ScrollViewer 的滚动能力；隐藏滚动条与固定 Core 的 verticalScroll 绘制一致。双端 combo-box-menu-height 的上下翻转、长短列表和额外上限六例共 24 个几何读数精确相等，六张图均在原有容差内且重复稳定。

双端 `combo-box-width-position` 的 17 例全部重复稳定、无执行错误。208 项尺寸、坐标和状态读数相等，17 张图像均在原有门禁内。覆盖两种外观的 40 / 192 / 400 DIP 内容、RTL 与窗口底角翻转；已打开时切换宽度模式和重设宽锚点另有行为测试。
原 `combo-box` 全族在 `combo-box-after-width-verified` 复跑 39 例，3 例精确、29 例容差内、7 例仍不同。剩余为 Filled / Outlined 的禁用、聚焦、空字段高度，以及有选中内容的菜单夹具。

浮动标签位置双端 `combo-box-label-position` 在两个方向覆盖 Inside 反向、Cutout、Above 和常驻收起，8 例共 82 个采样。均重复稳定、无执行错误；所有收起和展开的水平位置读数一致。RTL Cutout 在 160 ms 时横坐标同为 66.25 DIP，纵坐标 Core 50.75、Avalonia 50.5 DIP。部分中间帧的标签、指示线和描边图像超差，八条时间线的 800 ms 末帧全在现有容差内。四项 Headless 测试另验证运行时切换对齐、强制收起和占位符共存。

前后缀依据两端相同的 `internal/TextFieldImpl.kt`，复用 TextField 已提供给 TemplatedControl 的 Prefix、Suffix 及模板属性、BodyLarge 和各状态颜色。前后缀共用 FastEffects 透明度，值大于零才占用布局；输入区的首尾内边距分别转移给可见前后缀。无标签或常驻收起时即使空值也显示。第一个槽建立时根据当前阶段建立动画，最后一个槽移除或字段卸载时释放。原生可编辑值和选择模型仍直接使用未加装饰的内容。

`combo-box-affix-verified` 的 10 例均重复稳定、执行错误 0，两个常驻前后缀的错误状态切换落在现有门禁内。首轮禁用时两端后缀留存不同；观察到 Core 重建字段装饰后，接入 IsEffectivelyEnabled 变化释放原透明度轨道。复跑中该帧两端均移除后缀；仍有既有标签复位、指示线及中间帧栅格差异。132 DIP RTL Filled 的最终截图在容差内，宽度为零的标签仍有 8 DIP 的横坐标差。5 项新增输入/布局测试覆盖两种编辑模式、RTL、反向、禁用、模板增删和剩余宽度。

## 字段形状

固定两仓 TextField.kt 与 OutlinedTextField.kt 的 shape 参数作用于字段容器。原生 ComboBox 早期只按 CornerRadius 绘制背景与描边。本轮依据用户授权复用现有 TextFieldDecoration，使切角、相对圆角和通用 MaterialShape 使用同一份路径计算、标签缺口、底线与形状相交、描边及订阅清理。字段装饰与编辑器、选中内容及 Popup 分别布局。

`combo-box-field-shape` 的 24 例全部重复稳定、执行错误 0。22 例在原门禁内；Filled 焦点反向在四个中间帧仍有栅格差异。Outlined 带孔路径的 RTL 例中几何读数一致，内侧竖线的抗锯齿不同（1× 最大通道差 46，阈值 20）。4 项新增行为测试覆盖双向形状、尺寸和属性原地变化、恢复默认、编辑值及弹层。

固定两端 ExposedDropdownMenu.kt 的 shape、containerColor、border、tonalElevation 和 shadowElevation 均用于弹层 Surface。本轮授权将这些参数从原生 ComboBox 模板的固定值开放为 Menu 前缀附加属性。主题仍按只读示例提供组容器颜色和默认阴影，MenuShape 为空时沿用 VerticalShape。实际背景、路径、裁剪、内部描边及高度均由原有 MaterialSurface 处理，更新这些值保留当前项和开闭过渡。

`combo-box-menu-surface` 中切角、自定义颜色及带 tonal/shadow elevation 的非对称圆角在明暗和 LTR/RTL 共 8 例。所有结构读数精确相等，8 张图像均在原容差内，重复捕获稳定。两项行为测试验证已打开菜单上的属性更新、尺寸以及重开时恢复主题值。

## 可替换的尾部图标

原模板固定尾部箭头，以匹配只读 ExposedDropdownMenuSample。固定两仓 ExposedDropdownMenuDefaults.TrailingIcon 只对其内置向量使用 rotate，TextField 的 trailingIcon 插槽也允许传入任意内容或 null。依据本轮授权，新增 MaterialComboBox.TrailingIcon、TrailingIconTemplate 和 ShowDropDownArrow。两种字段主题复用 TextFieldIconPresenter、原有四状态颜色和图标尺寸 Token。48 DIP 是图标槽首选的最小尺寸；宽内容按剩余空间测量。关闭默认箭头且无自定义内容时释放槽及图标相邻的内边距减量。原生弹层的所有者仍是 ComboBox。

尾部图标双端 `combo-box-trailing-icon` 的 12 例含两个方向、两种字段外观、无图标及 20 / 72 DIP 自定义内容；8 例精确相等、4 例容差内，均重复稳定、无执行错误，几何读数完全一致。Headless 另验证点击自定义内容打开原生菜单、菜单回收、仅提供模板以及恢复默认箭头。

## 自定义标签作用域

此前可观察的 LabelProgress 仅供控件内部测量，双端夹具借反射读取。依据本轮 API 授权和固定 TextFieldDefaults.kt 的 TextFieldLabelScope.labelMinimizedProgress，将已有 MaterialTextField.LabelMinimizedProgress 的继承值设置在标签呈现器上。普通字段、前后缀与辅助文字不继承标签进度。调用方可以在自己的标签绘制中选择是否夹紧过冲；读取内建值不会丢失弹簧速度或精度。

原先在禁用时保留标签逐帧回落是为了维持原生焦点和指示线的连续性。现在公开的标签作用域会直接驱动自定义内容，实测两端在禁用帧分别提供 0 与 0.5136296，本轮授权据此修订：启用状态切换后终止旧标签过渡并直接设置当前输入阶段的目标。原生选中内容、编辑和焦点所有权继续由 ComboBox 管理。

`combo-box-label-scope-verified` 的 Filled / Outlined 聚焦、RTL 反向、禁用 6 例共 64 次采样，均重复稳定，无执行错误。64 ms 聚焦时从标签内容读取的进度同为 0.4998131；65 ms 禁用时两端进度都返回 0。截取该帧的实际图像中，自定义标签宽度相同，Avalonia 的颜色还在从聚焦色转到禁用色。Outlined 反向整条时间线在原门禁内，其他 5 条仍有中间帧差异。

在最终 ComboBox 模板上复跑既有 `combo-box` 全族（`combo-box-scope-regression`），39 例均重复稳定、执行错误 0。5 例精确、29 例容差内，两个原禁用用例的全部结构读数已精确相等。剩余 5 例为两个聚焦时间线、两个空字段自然高度及一个已选值菜单。


原生 ComboBoxItem 的两种 leading 槽沿固定 Menu.kt 的可空内容规则：两个槽都有内容时直接替换，
只有选中槽时让 AnimatedVisibility 保留退出内容。模板本身也算作内容。没有配置选中槽时，
只读 exposed 示例的 Check 是默认回退；关闭默认勾后两槽都空会释放整个前置间距。

Baseline 的原生 ComboBoxItem 与独立 DropdownMenuItem 共用 DropdownMenuItemLayout 的加权标签布局。
固定 Menu.kt 在未加权的两侧 Box 测量后将剩余约束交给有条件 start/end padding 的文本；
本地保留默认 MinWidth 但不传给图标本身，RTL 随行镜像。选中图标和辅助文字属于 Expressive 模板。

两个菜单项重载都将 interactionSource 接入点击反馈。原生选项由 MenuItemChrome 在模板挂载时
连接共享控制器，换源结束原生发出的交互，卸载解除订阅。键盘选择与弹出层关闭沿用 ComboBox；
单独的 MenuItem Enter 桥接仅用于菜单项。两者共用按身份配对的 MaterialInteractionSource。
该族 12 例主捕获状态与几何一致，截图全部精确或在原容差内。Baseline 在禁用期间接收第二次
Press 的用例中，Core 重复运行有五张栅格变化，Avalonia 重复稳定；保留该重复性失败。
