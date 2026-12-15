# ComboBox 维护说明

使用方法见 [README.md](README.md)。本文记录上游对应、模板机制、已确认边界和尚未实现的部分。
通用移植要求见 [PORTING.md](../../../../docs/PORTING.md)。

## 上游与本地入口

固定版本以 [upstream-baseline.json](../../../../docs/upstream-baseline.json) 为准：
AndroidX `919e948eaa351c590e7e6fc89d4014fad7a6e78c`，Core `81dc27113bb08670ce8db88a70bdb2bff2328c06`。
Compose Material3 没有 ComboBox。本主题对应的是 `ExposedDropdownMenuBox` 与官方只读样例，不是可组合调用的菜单 API。

| 上游 | 本地 |
| --- | --- |
| `ExposedDropdownMenuSamples.kt` / `ExposedDropdownMenuSample` | 关闭态字段加弹出层的唯一菜单外观 |
| `ExposedDropdownMenu.kt` / `ExposedDropdownMenu`、`ExposedDropdownMenuDefaults.TrailingIcon` | 模板内 `PART_Popup`；箭头立即旋转 180° |
| `ExposedDropdownMenu.kt` / `ItemContentPadding` | `ComboBoxItem.Padding` 为 16,0 |
| `Menu.kt` / `DropdownMenuContent`、`SelectableDropdownMenuItem` | `MaterialSurface` 与 `ComboBoxItem` 主题 |
| `MenuDefaults.groupStandardContainerColor`、`standaloneGroupShape`、`itemShape` | `Menu.StandardContainer`、`Menu.VerticalShape`、弹出层写回 `ItemShapes` |
| `TextField` / `OutlinedTextField` 的单行装饰 | `ComboBoxField`，标签插值调用 `TextFieldLabelPresenter.InterpolateStyle`，槽位目标值和占位符过渡使用 [TextFieldTransition](../TextField/TextFieldTransition.cs) |

只读样例把 `ExposedDropdownMenu` 的容器色和形状改成单组 Standard，内容仍进入 `DropdownMenuContent`。
因此表面内边距是 `Menu.BaselinePadding`（垂直 8），不是 `DropdownMenuGroup` 的 `Menu.VerticalPadding`（垂直 2）。
样例没有调用 `heightIn`。可编辑样例的 baseline 普通行和 `heightIn(max = 280.dp)` 不进入这套主题。

上游 `ExposedDropdownMenuDefaults.textFieldColors()` 使用 autocomplete Token；关闭态 ComboBox 沿用 TextField 的状态 Token。

## 模板合约

- 隐式 `{x:Type ComboBox}` 基于 `MaterialFilledComboBoxTheme`。Outlined 必须使用 `MaterialOutlinedComboBoxTheme`，它同时设置 `Outlined`、`LabelPosition=Cutout` 和描边色
- 必须保留 `PART_Popup` 与 `PART_ItemsPresenter`。容器类型固定为 `ComboBoxItem`，不能把 `DropdownMenu` 或 `MenuFlyout` 嵌进模板
- `PART_EditableTextBox` 使用 `MaterialComboBoxInputTheme`，输入文字与选择框一样是 BodyLarge。不能让它落入隐式 TextBox 主题，否则字段里会再套一层 TextField，字号也会退回平台默认值
- 占位符由外层 `ComboBoxField` 绘制。可编辑时同时看 `Text` 和内部 `PART_TextPresenter.PreeditText`
- 未选择时选择框不套用 `ItemTemplate`。`FuncDataTemplate<T>` 对引用类型匹配 null，而 `ContentPresenter` 会在 `Content` 为空时仍构建已匹配的模板，字段里会多出一行空数据
- `ComboBoxField` 管理前导图标以及尾部槽，默认箭头与自定义尾部图标的选择见下文。
- `ComboBoxThemeDefaults` 承接状态色，再绑定到原生 `Foreground` / `Background` / `BorderBrush` / `PlaceholderForeground`，应用的本地值可以覆盖
- 聚焦外观使用 `:focus-within` 与 `:dropdownopen`，覆盖内部 TextBox 和展开菜单；颜色优先级与 TextField 相同：禁用、错误、聚焦/展开、普通
- 弹出层 `ShouldUseOverlayLayer=True`、`WindowManagerAddShadowHint=False`，并在打开时给 `OverlayPopupHost` 和其 `LayoutTransformControl` 取消 `ClipToBounds`，否则 Material 阴影会被裁掉。这与原生 MenuFlyout 不加 Material 阴影的决定无关
- 默认将弹出层宽度绑定到整个控件的实际宽度，包含支持文字。`MaxHeight` 绑定原生 `MaxDropDownHeight`

## 菜单项

本轮授权由 `ComboBoxPopup` 统一管理菜单在窗口中实际呈现期间的订阅。打开和数量变化时更新分组，容器准备或序号变化时只为该容器调用 `MenuDefaults.ItemShape`。原子面板重复了 Avalonia 12.1.5 Layoutable 的测量、排列和同一 owner 的生命周期，已换成普通 Panel。
虚拟化面板在 `ContainerPrepared` 期间还不能通过 `ContainerFromIndex` 找到当前容器，因此事件参数上的容器要直接写入。
单项保持 null，圆角回退到 `Menu.ItemShape` / `Menu.SelectedItemShape`。多项的首尾圆角与独立菜单相同。
只有一组：没有组间距、组 hover 形变，也没有把分隔线解释成组。

项主题对应 `SelectableDropdownMenuItem`：BodyLarge、外沿水平 4、内容水平 16、选中勾。
勾和自定义选中图标共同使用 `DropdownMenuLeadingIcon` 的 Transition；未选中宽度为 0 时，文本仍留出 8 DIP，对应 `MenuArrangement` 的 leading spacing。
选中勾和下拉箭头使用固定 Core `internal/Icons.kt` 的 Check / ArrowDropDown 向量，24×24 画布按对应 Token 缩放。
勾的普通、选中和禁用颜色分别使用 LeadingIcon、StandardSelectedContent 和 DisabledIcon；退出期间颜色立即切换，宽度和 alpha 继续过渡。
RTL 的展开仍锚在物理右端，遵循固定 `EnterExitTransition` 内部的 LayoutDirection.Ltr。
透明度使用 Animation 优先级贡献，卸载时恢复基础值。Popup 重开后采用[本次挂载的作用域](../../../../docs/DECISIONS.md#77-随视觉挂载存活的动画本轮授权)，祖先作用域的延迟重建保留刚启动的 Transition。
项背景普通及禁用时为 StandardContainer，选中且启用时为 StandardSelectedContainer；内容按逻辑起点放置，不拉伸固定尺寸子内容。
默认等宽时项不设置 `MaximumIntrinsicWidth`，因此可以跟着宽于 280 的字段伸展。`MenuItemChrome` 的键盘钩子只在 owner 是 `MenuItem` 时接入，ComboBoxItem 复用它的尺寸、颜色及选中轮廓动画。

固定 `Menu.kt` 的 `shapeByInteraction` 接收普通和选中轮廓。`MenuItemShapeMotion` 由 `IsSelected` 驱动，两端分别回退到分组角值。两端是角形时使用 FastSpatial，任一端为通用路径则直接切换。`combo-box-item-shape` 按 Surface 到窗口的实际变换读取可见角，包括 RTL 与运行时替换。

固定 Menu.kt 在有 supportingText 时为选项上下各增加 2 DIP，主标签与说明纵排，尾部内容在 Row 中最后测量。ComboBoxItem 与原生 MenuItem 共用 NativeMenuRow 和可选内容的 MenuAppearance 附加属性，保留 ExposedDropdownMenu 示例的主标签字号及水平内容留白。可见槽测量后重新排列，即使整行仍由 Surface 分配相同高度，内容也会按新尺寸居中。

`combo-box-item-content` 覆盖实时增删、受限宽度、自定义排列、禁用与 RTL；文字槽采用可测量的非文字内容。真实 Popup 的行为测试另含仅模板内容的创建与移除。

## Vibrant 菜单

Expressive 默认采用 `ExposedDropdownMenuSample` 的单组 Standard。`MenuAppearance.ColorStyle` 可以切换到固定 `MenuDefaults.kt` 的 Vibrant 容器色和选项色，Popup 与原生容器沿逻辑树继承。禁用色优先于选中色，选中背景由 `MenuItemChrome` 动画驱动。Baseline 使用独立项主题，显式 `MenuBackground` 可覆盖默认表面色。

表现型选项使用 `Comp.ComboBox.ItemLeadingSpacing` 提供 8 DIP 的默认槽间距。16 DIP 的水平内边距来自
固定 ExposedDropdownMenuSample 显式传入的 `ItemContentPadding`，由独立的 `Comp.ComboBox.ItemPadding` 提供。

`combo-box-menu-appearance` 覆盖明暗、RTL、静态选项、动态选择反转与真实 Popup。Popup 整图有已知的字段选中值差异。
原生选择框呈现选中项标记，Compose 夹具的锚点内容为空。

## 菜单项水平排列

固定 `SelectableDropdownMenuItem` 将 horizontalArrangement 传给 Row。设置 `MenuAppearance.HorizontalArrangement` 时，按 Row 顺序测量勾号与文字，以实际动画宽度和内容宽度计算物理像素位置，再转换为逻辑坐标。负间距也参与测量。`combo-box-item-arrangement` 覆盖双向排列、负间距和选择中途反转。

## 已接受的差异

主题负责布局、动画与外观。选择、焦点、键盘和关闭请求继续使用原生 `ComboBox`。

- 文本和选择保持耦合。可编辑输入按完整文本匹配选择；Compose 里输入、选择和查询可以分开，主题改不了这个关系
- 打开菜单会聚焦当前项。可编辑关闭后回到文本框并全选。非聚焦 Popup 不能取消这个行为
- 菜单打开期间字段保持聚焦阶段。项在按下时就拿走焦点，选择要等松开；若这时按空字段回落，标签会先缩回中间再回到顶部。Compose 在菜单展开时把焦点留在锚点上，标签同样停在最小化位置
- 折叠态的上下键、聚焦时的滚轮、ComboBox 自动化语义保持原生
- 两种密度下，Expressive 选项的两个 `Comp.ComboBox` 高度键分别以 `TokenRef` 引用 `Comp.Menu.VerticalItemHeight` 和 `Comp.Menu.MinimumInteractiveSize`。Baseline 使用 `Comp.Menu.BaselineItemHeight`。Compact 的短行绘制与命中均为 28 DIP，`MenuItemChrome` 允许较高内容撑开。就近覆盖选项键和菜单键的行为由 `ComboBoxDensityTests` 验证。
- 内置箭头旋转是瞬间的，与上游 `Modifier.rotate` 一致，不是运动过渡
- 标签依据固定 `TextFieldDefaults.kt` 支持 Inside/Cutout 的展开、收起对齐及常驻收起，Above 使用收起对齐。缺口按当前进度和收起对齐单独计算，RTL 由原生布局镜像处理。默认对齐为 Start。

## 基础菜单

`MenuVariant` 独立于字段外观，默认为 Expressive。Baseline 对应 `EditableExposedDropdownMenuSample` 的基本 `DropdownMenuItem` 和默认菜单容器。无图标 Row 只有水平内容留白，使用基础行高、BodyLarge 与透明背景；选中不启动勾选或形变动画。

通过逻辑直接子项的主题选择器同时处理数据生成和显式 ComboBoxItem。仅切换 ItemContainerTheme 无法更新已经打开的显式容器，点击和关闭均继续走同一个原生 owner。`combo-box-baseline-menu` 在 96 / 360 DIP 锚点、长内容固有宽度及 LTR/RTL 共六例验证字段、项内容和菜单几何及完整截图。行为测试覆盖打开期间双向切换、点选和 Escape。

## 菜单开闭过渡

`ComboBoxPopup` 的基类 [NativeMenuPopup](../Menu/NativeMenuPopup.cs) 以局部 `UnsafeAccessor` 订阅 Avalonia 12.1.5 `Popup.CloseCore` 的可取消通知，退出结束后才移除项目树。本轮授权在关闭请求时暂停已退出菜单的指针命中，避免在退出途中再次选择。重新打开立即恢复，回退可撤销 NativeMenuPopup 的 IsHitTestVisible 临时值。选项、Escape 和外部点击仍走原生路由。`IsDropDownOpen` 表示请求，`DropDownClosed` 在实际移除后触发。依赖即时通知的调用方可观察 `IsDropDownOpen` 或 `SelectionChanged`，释放已呈现资源时使用 `DropDownClosed`。升级 Avalonia 时需复验该内部入口。

缩放和透明度共用 [NativeMenuMotion](../Menu/NativeMenuMotion.cs) 的两轨 Transition 和 Token。在同一帧提交目标并按固定外层 currentState/target 守卫决定内容是否出现；中途重开保留仍在运行的过渡。布局位置提供者直接用锚点与菜单的物理交集给出缩放原点，RTL 转回局部坐标。卸载直接释放 Popup、动画和订阅。

`combo-box-menu-motion` 比较实际呈现标志及中间帧几何。程序打开和关闭后，Core 字段保持焦点，原生只读 ComboBox 在此场景没有焦点，终态标签和指示线因此不同。固定的 ExposedDropdownMenu 使用 SideEffect 请求锚点焦点，Avalonia 12.1.5 的 ComboBox.PopupOpened 只尝试聚焦已选项。本轮授权保留原生焦点，避免程序打开无选择的下拉框时将焦点从其他输入控件移走。显式调用 Focus 可请求聚焦。

本轮授权将透明度处理移到实际父层。旧版在子层配置，合成器进入该层时已经决定逐项混色。4× 的 open-close.below-ltr 进入和退出时，Y ≥ 128 DIP 区域有 30985 和 32809 个像素的最大通道差超过 4。修复后该区全程最大通道差 1。反向首帧的阴影仍有通道差 7，未计为完整一致。回退可仅对该模板恢复旧的子层设置。

## 验证

`ComboBoxTests` 的 Headless 测试覆盖 Filled / Outlined、窗口内弹层、
箭头开闭角度、未选择时不实例化 ItemTemplate、选择反向、重开后的宽度/alpha/背景色恢复、
调用方透明度保留、任务释放，以及菜单展开时的聚焦配色和错误/禁用优先级。

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter FullyQualifiedName~ComboBoxTests
./tests/VisualParity/parity.ps1 self-test --family combo-box-selection --require-match
./tests/VisualParity/parity.ps1 self-test --family combo-box
```

双端 `combo-box-selection` 隔离真实 ComboBoxItem，覆盖选中/普通、启用/禁用、明暗、LTR/RTL、
进入及中途反向。使用真实上游 Check 向量，内容为矩形标记，验证不包含文字栅格。
`combo-box` 的空字段按自然高度测量。Core 与本地原生编辑行度量不同，聚焦中间帧的标签位置也可有小幅差异。原 `items-3.selected` 保留空 `TextFieldState` 与原生选择框的差异。新增 `selected-content.{ltr,rtl}` 通过固定 `TextFieldDefaults.decorator` 在内层槽显示与选项相同的内容，非空状态由实际选择索引产生。选中模板的 48×16 DIP 探针两端坐标和大小一致，图像落在原容差内。`combo-box-selection` 单独覆盖菜单项。

真实输入法、无障碍树、多屏 DPI 与原生文字栅格仍需桌面核验。

## 菜单宽度

本轮授权将原先分散在子面板和 Popup 的窗口约束收回 ComboBoxPopup。过去只读窗口高度，系统栏平移时无法触发位置更新。
打开到退出帧结束只用一份 PlatformWindowInsets，字段与辅助文字仍共用整个锚点。用 MenuPlacement 复用独立菜单的坐标、候选与轴心顺序，按原有完整窗口求上下空隙，再受安全区与调用方上限约束。
等宽、固有宽度及 MaxDropDownHeight 继续使用原绑定。恢复兼容行为见[用法](README.md)。

固定 `exposedDropdownSize` 在等宽模式下将最小和最大宽度设为同一受约束锚点宽度。`MatchAnchorWidth=false` 时弹层按项目固有宽度测量。需要长项撑宽菜单的调用方可选择此模式。

`ExposedDropdownMenuPositionProvider` 接收锚点、客户区、方向及弹层尺寸，依次尝试逻辑起始边、末端和窗口边缘，下方放不下时尝试上方。高度取上下可用空间较大者，完全离屏时取扣除边距的整个客户区。主题的 `MaxDropDownHeight` 默认为无限，显式值仍约束菜单。需要旧上限的应用可设置 `MaxDropDownHeight="200"`。`combo-box-menu-width` 与 `combo-box-menu-height` 检查翻转和运行时约束。长菜单使用原生 ScrollViewer，隐藏滚动条以对应 `verticalScroll`。

`combo-box-label-position` 比较 Inside、Cutout、Above、常驻收起和两个方向。Cutout 的中间帧位置与指示线、描边像素仍有差异。

前后缀依据两端相同的 `internal/TextFieldImpl.kt`，复用 TextField 已提供给 TemplatedControl 的 Prefix、Suffix 及模板属性、BodyLarge 和各状态颜色。前后缀共用 FastEffects 透明度，值大于零才占用布局；输入区的首尾内边距分别转移给可见前后缀。无标签或常驻收起时即使空值也显示。第一个槽建立时根据当前阶段建立动画，最后一个槽移除或字段卸载时释放。原生可编辑值和选择模型仍直接使用未加装饰的内容。

`IsEffectivelyEnabled` 变化时释放旧前后缀透明度轨道，按当前阶段决定槽是否参与布局。`combo-box-affix` 的窄 RTL 字段中，零宽标签的横坐标仍有差异。

## 字段形状

固定 `TextField.kt` 与 `OutlinedTextField.kt` 将 shape 应用于字段容器。本地复用 `TextFieldDecoration` 的切角、相对圆角、通用路径、标签缺口和底线相交。字段装饰与编辑器、选中内容及 Popup 分别布局。`combo-box-field-shape` 中 Filled 焦点反向和 Outlined RTL 带孔路径的抗锯齿仍有差异。

弹层的 `MenuShape`、颜色、边框与 tonal/shadow elevation 传给原有 `MaterialSurface`。默认沿用只读示例的组颜色与阴影，`MenuShape` 为空则使用 `VerticalShape`；运行中改样式保留选择和过渡。`combo-box-menu-surface` 在菜单已打开时对照形状、颜色及高度。

## 可替换的尾部图标

固定 `ExposedDropdownMenuDefaults.TrailingIcon` 仅旋转内置箭头。两种字段主题共享 `TextFieldIconPresenter`、颜色与尺寸 Token。配置 `TrailingIcon` 或模板时使用内容自身的宽度，槽宽至少为 `Comp.TextField.IconSlotSize`。关闭默认箭头且无内容时，释放该槽和相邻内距减量。`combo-box-trailing-icon` 比较两个方向与两种外观的有无图标及宽图标。

## 自定义标签作用域

`MaterialTextField.LabelMinimizedProgress` 的继承值只设置于标签呈现器，对应固定 `TextFieldLabelScope.labelMinimizedProgress`。自定义标签可读取原始进度，自行决定如何使用过冲。启用状态切换时结束旧标签过渡，立即采用当前输入阶段的目标。`combo-box-label-scope` 对照聚焦、RTL 反向和禁用帧。标签进度复位时，颜色仍可能处于向禁用色的过渡。

原生 ComboBoxItem 的两种 leading 槽沿固定 Menu.kt 的可空内容规则：两个槽都有内容时直接替换，
只有选中槽时让 AnimatedVisibility 保留退出内容。模板本身也算作内容。没有配置选中槽时，
只读 exposed 示例的 Check 是默认回退；关闭默认勾后两槽都空会释放整个前置间距。

Baseline 的原生 ComboBoxItem 与独立 DropdownMenuItem 共用 DropdownMenuItemLayout 的加权标签布局。
固定 Menu.kt 在未加权的两侧 Box 测量后将剩余约束交给有条件 start/end padding 的文本；
本地保留默认 MinWidth 但不传给图标本身，RTL 随行镜像。选中图标和辅助文字属于 Expressive 模板。

两个菜单项重载都将 interactionSource 接入点击反馈。原生选项由 MenuItemChrome 在模板挂载时
连接共享控制器，换源结束原生发出的交互，卸载解除订阅。键盘选择与弹出层关闭沿用 ComboBox；
单独的 MenuItem Enter 桥接仅用于菜单项。两者共用按身份配对的 MaterialInteractionSource。
`combo-box-item-source` 的 Baseline 禁用期间重叠按压用例中，Core 的重复捕获仍可能出现栅格波动。
