# Menu 内部机制与维护说明

## 1. 上游基线与职责映射

固定基线见 [upstream-baseline.json](../../../../docs/upstream-baseline.json)，AndroidX `919e948eaa351c590e7e6fc89d4014fad7a6e78c` 与 Core `81dc27113bb08670ce8db88a70bdb2bff2328c06`。
Material3 路径为 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/`，两端 `Menu.kt` 内容一致。桌面弹层行为另取 Core 的 `Popup.skiko.kt`、`SkikoMenu.skiko.kt`。
原生顶级 flyout 的生命周期按 Avalonia 12.1.5 `5825bf8c66fba0c11e67c980d8ece6444576bffa` 的 `PopupFlyoutBase`、`MenuFlyoutPresenter` 和 `Popup` 核对。

| 上游符号 / 职责 | 本地类型 / 成员 |
| --- | --- |
| `DropdownMenuPopup` / `DropdownMenuPopupContent` | `DropdownMenuPopup`、模板及共同 Transition 的 scale / alpha |
| Core `DropdownMenu` | `DropdownMenu` 的 Surface、滚动与键盘导航 |
| `internal/MenuPosition.kt` | `DropdownMenuPosition` 的候选坐标与 transform origin |
| `DropdownMenuGroup` / `shapeByInteraction` | `DropdownMenuGroup` 的 hover 历史和 AnimatedCornerRadius |
| baseline / expressive item content | 独立项目两套主题、`DropdownMenuItemLayout`、`MenuArrangement` |
| checkable / selectable item、leading AnimatedVisibility | 受控项目子类与 `DropdownMenuLeadingIcon` |
| 原生菜单的表面及项目 | `Menu.axaml`、`MenuItemChrome`、`MenuThemeProperties` |
| 固定 Menu.kt appearance + 原生弹层生命周期 | `MaterialMenuFlyout`、私有 MotionPresenter、NativeMenuMotion 主题输入 |
| MenuDefaults 与 Menu / Standard / Vibrant / Segmented Token | `MenuTokenSource`、`Comp.Menu` 与主题绑定 |
| `MenuDefaults.DropdownMenuGroupLabel` / `DropdownMenuItemTrailingLabel` | 两个同名 ContentControl、`DropdownMenuLabels.cs` 与主题 |

## 2. 关键机制与架构契约

### 独立弹层与输入

控件声明本身为零布局，模板呈现内容迁入各自持有的窗口内 Popup，Items 的逻辑归属留在原 ItemsControl。
宿主局部解除阴影裁剪。需要阻止外部输入时，在自己的 host 下方加入透明命中层，关闭时释放。
请求关闭与 IsOpen 目标分离，项目激活使用 Button 的执行能力，Enter 在释放时执行。外部任意鼠标按钮按下可请求关闭。
本轮授权使用 [OverlayBack](../../Foundation/Overlays/OverlayBack.cs) 统一窗口返回的优先级，消除仅为可聚焦 ExposedDropdownMenu 转发的特例。退出中的可聚焦菜单继续拦截返回，避免重复请求和穿透。弹层卸载后交回父层。
Popup 可视内容按 TabIndex 遍历启用目标，使用原生 Tab Focus 保留反馈与 BringIntoView。窗口激活完成后恢复顶层菜单焦点。

scale 从 .8、alpha 从 0 入场，分别使用 FastSpatial / FastEffects。外层 MutableTransitionState 与内部 Transition 分属不同生命周期。
入场中关闭保留固定上游的移除、onDisposed 提交和下一重组帧重建退出顺序。alpha < 1 时按层边界裁剪，达到 1 时恢复外溢阴影。
本轮授权按 [§68](../../../../docs/DECISIONS.md#68-弹层的系统边距与物理坐标本轮授权) 让 PopupLayout 统一处理安全区与物理坐标，MenuPlacement 负责把位置提供器的轴心投影到绘制层。弹层视口是最外层约束，测量时通过 ChildConstraints 同时约束模板层，避免 ArrangeCore 将声明的最小尺寸放回视口外。独立菜单和 ComboBox 共用上述定位顺序，仍分别持有生命周期与候选算法。
定位先求候选和 pivot，再应用最终 clipPosition。普通菜单 / 组合 Popup 的默认水平边距分别为 0 / 8 DIP，垂直边距为 48 DIP。
固定上游的 Left / Start、Right / End 使用相同可执行候选。RTL 的物理动画原点转换为逻辑 X 后接入镜像子树。

### 布局、状态与交互源

`MenuIntrinsicWidth` 先以无界宽度查询自然尺寸，仅当调用方约束更窄时重新测量，保证动态内容增宽能触发父级测量。
Separator 按最终列宽 Stretch。小图标槽保留内容实际测量尺寸，箭头和勾选标记保留 24×24 画布后缩放到槽尺寸。
首尾组 / 项的组合圆角取 reference ShapeTokens，普通圆角保持 Token 绑定。

独立 Expressive / Checkable / Selectable 项和原生 Vertical 主题从标准组件 Token 读取 8 DIP
槽间距与 12 DIP 留白。通过同一 `TrailingIconSize` Token 提供 20 DIP 尾部图标提示和尾槽的默认最小宽度，
原生子菜单箭头也使用该尺寸。显式尺寸和任意尾部内容保留自身测量，实际测量尺寸参与项目高度计算。
原生 Flyout 和子菜单在打开时解析锚点作用域的尺寸资源。Avalonia 12.1.5 为原生 Flyout 和 ContextMenu 设置 Popup 的逻辑父级，但未将 Popup 加入锚点的逻辑子项。菜单主题在显示期间将该锚点的资源变化通知转发给 Popup，沿用原通知序号；菜单离开视觉树时解除订阅。模板内子菜单沿用框架的通知路径。

选中图标的可见宽度按动画排列，弹层自然宽度读取保留内容的完整宽度。进入初始零宽也需使父级测量失效。
目标在 composition 对应帧合并，宽度 spring 使用上游泛型规格的 0.01 阈值。退出完成后释放内容和模板，反向保留运行状态。
普通 leading 槽从无变有时，上游会移除 AnimatedVisibility 分支。本地同时释放该分支的作用域、延迟目标提交、值订阅和 Transition，
防止旧 alpha/宽度继续写入静态替换图标；再次仅有 selected-leading 槽时按当前 selected 建立新分支。作用域随分支而非整个模板存活。
原生 Vertical CheckBox / Radio 复用这一分支，IsChecked 提供目标，Icon 提供普通图标；
选中勾使用固定 Core `internal/Icons.kt` 的 24×24 Check 路径。透明度以 Animation 优先级绑定，结束分支恢复调用方的基础值。
`EnterExitTransition` 的 Alignment.End 固定使用 LayoutDirection.Ltr，RTL 子树需抵消镜像，保持物理右端展开。
原生自然宽度测量保留完整图标宽度；spring 超出该宽度时，行内重新约束内容，避免标签越出分配宽度。
本轮授权将前导图标、容器颜色、形状、分组和弹层动效交给[挂载作用域](../../../../docs/DECISIONS.md#77-随视觉挂载存活的动画本轮授权)。
重开弹层、移动到新容器后，祖先作用域的延迟重建保留本次挂载的订阅、帧提交和目标，形状与颜色不再各自重建。
离树和移除选中图标分支仍立即释放，原生菜单的关闭由 Popup 和 Flyout 决定。
Baseline 的静态勾也使用非镜像向量，RTL 只改变槽位位置。
项目默认尺寸和间距由组件 Token 绑定，默认 sizeIn 的 112 / 280 在测量阶段受调用方约束限制。

`DropdownMenuItem.InteractionSource` 由勾选 / 单选子类继承，null 使用内部源。替换源重置 indication，卸载取消原生按压，重挂和模板替换仅接收后续外部事件。
原生 Baseline / Vertical 项通过 `MenuAppearance.InteractionSource` 接入同一控制器，
`MenuItemChrome` 随模板连接源、观察附加属性变化，卸载断开源及属性订阅；null 使用模板内部源。
附加属性对应固定 `Menu.kt` / Core `SkikoMenu.skiko.kt` 的 interactionSource 参数。外部事件不调用激活或改变 IsChecked；原生 handler 的执行顺序保持不变。
`DropdownMenuGroup` 独立收集 hover，替换源清空列表但保留 remembered bool 至新源任意事件。hasBeenHovered 在下一组合帧观察，同帧 enter / exit 不计为曾悬停。
原生 hover 的 exit 发往旧源，卸载重置两种记忆。组级反馈仅负责形变。
普通 Expressive 项目需显式选择 `MaterialExpressiveDropdownMenuItemTheme`。
普通独立项的 Baseline 与 Expressive Standard 使用 `MenuDefaults.itemColors()` 的默认容器色。
启用和禁用时均为透明黑 `#00000000`。Avalonia 的 `Transparent` 为透明白，作为颜色动画端点时 RGB 分量不同。

### 原生菜单与菜单栏

ContextMenu 和 Vertical MenuFlyoutPresenter 共享 Material 表面及可滚动 ItemsPresenter。ContextMenu 的焦点入口和
Popup 生命周期沿用 Avalonia 12.1.5 的 ContextMenu，MenuItem 的类型主题提供独立使用时的 Vertical 外观。
Vertical 项切换模板时，原 leading presenter 释放其持有的 Icon 控件，使新模板可以重新挂载同一图标。
MenuFlyout 的模板属于 MenuFlyoutPresenter。其 ItemContainerTheme 本地绑定可能为 null，内部 ItemTheme 只提供默认候选，实际非空父级 ItemContainerTheme 和显式项目 Theme 优先。
MenuAppearance 在配色变化及 Opening 时把值传到 presenter，再向项目和子菜单继承。
原生 IsSelected 表达导航位置，业务选中使用 IsChecked，原生 handler 保有复选 / 单选、命令及关闭顺序。
PART_Popup / PART_ItemsPresenter 保留原生合约，子菜单使用原生平台宿主及 overlay 回退。

Vertical 项的 `MenuAppearance.SupportingText / SupportingTextTemplate` 对应上游
`LabelWithSupportingText`：LabelLarge 与 BodyMedium 纵向排列、无额外间距，内容或模板存在时选用
SupportingItemMargin，否则使用 ItemMargin。Margin 仍是主题 Setter，普通 Style / 本地值优先。
`TrailingContent / TrailingContentTemplate` 复用 DropdownMenuSlotPresenter 保留 Box 的最小宽度及小内容居中，
使用 TrailingIconSize 和 trailing content 颜色。原生 InputGesture 与子菜单箭头仍单独保留，
三者按 VerticalContentSpacing 排列；尾部容器可见性绑定为 Template 优先级，允许原生子菜单触发器显示箭头。
独立 Expressive 默认行与内部 NativeMenuRow 按 leading → label/supporting → trailing 顺序测量，
每项测量后才为下一间距保留剩余空间；不得提前从正文约束扣除尾间距。精确模式窄行的正文和零宽尾槽仍按此顺序测量。
NativeMenuRow 的间距受剩余宽度约束；
主行把最后的尾部槽放到末端。不能用 Auto,*,Auto Grid 先预留尾部宽度。
尾部 presenter 的 PreferredMinWidth 只影响自身首选尺寸，不向内容传播，且受传入约束限制；
这保留上游 defaultMinSize 的小内容居中与窄行收缩。内部行也用于组合尾部内容，不扩展公共布局框架。
Baseline 模板不读取辅助文字和尾部内容的附加属性。

原生 Background 保持目标配置，Chrome.PaintedBrush 提供呈现值。仅纯色且 Opacity=1 的画刷使用 FastEffects，其他画刷直接呈现。
重定向先等待旧任务取消清理再启动新动画。Surface 复用 ButtonSurfaceState 选择选中形状，Chrome 桥接原生 MenuItem 的 Enter 反馈。
卸载和模板替换释放动画、订阅及键盘处理器，PopupRoot 继承既有动画作用域。

菜单栏顶层主题 BasedOn Vertical 项主题，模板部件覆盖使用 StyleTrigger 优先级。
Menu.ItemContainerTheme 只应用于顶层，后代样式按父 ItemsControl 的显式主题或继承 ItemTheme 选择。
顶层 Popup 使用 BottomEdgeAlignedLeft、light dismiss，OverlayInputPassThroughElement 指向 Menu。
原生 RTL 定位交换左右锚点。导航高亮仅在 selected 且未聚焦、未悬浮时补充，避免与状态层叠加。

## 3. 已确认决定与已知差异

- 分组标题和尾部标签用 ContentControl 表达固定两端的 MenuDefaults.kt。
  原生 Content/ContentTemplate 表达上游内容 lambda；LabelLarge 通过现有 MaterialText 合并，前景色继续继承。
  GroupLabel 的 sizeIn 在测量中约束默认最小/最大尺寸，不能写为原生 MinWidth=112 而溢出窄父容器；
  显式尺寸位于默认约束外，内容按自身约束测量。TrailingLabel 通过主题绑定留白 Token，RTL 使用现有逻辑布局镜像。

- 维护者批准原生 MenuFlyout 采用 Vertical / Baseline 两套 ControlTheme，Standard / Vibrant 用附加属性切换，原生选择、定位、焦点和关闭行为保留。
- [Compact](../../../../docs/DECISIONS.md#42-compact-布局密度预设) 将 Baseline、Vertical、独立项与菜单栏的单行容器下限调为 28 DIP。Vertical 弹层和级联子菜单仍按 `PopupItemMinimumInteractiveHeight` → `Comp.Menu.MinimumInteractiveSize` → `Sys.MinimumInteractiveSize` 逐跳解析。独立 Expressive 项和菜单栏直接使用菜单交互键。辅助文字、大图标和显式留白继续参与测量。
- 原生主菜单及子菜单的自绘阴影和平台阴影提示均关闭。这项已确认适配针对平台矩形阴影与圆角不匹配，独立 DropdownMenu 继续采用窗口内 Material 阴影。
- 共享弹层、输入、轮廓和动画契约见 [DECISIONS.md](../../../../docs/DECISIONS.md)。
- 本轮授权正式保留 `MaterialMenuBarItemTheme` 资源名。既有模板、测试及外部 XAML 可直接引用，无需别名。
  Material3 没有对应的菜单栏规则，固定 Core 的 Window.desktop.kt 使用 Swing JMenuBar。
  可选的 `MaterialContainedMenuBarTheme` 采用原 Catalog 的 SurfaceContainer、12 DIP 圆角和水平 4 DIP 内边距，
  分别由 Comp.Menu.ContainedBarContainer、ContainedBarShape、ContainedBarPadding 提供。它只覆盖根容器属性，复用透明主题。
  单窗口中第二条 Menu 会根据固定 Avalonia Menu.OnAttachedToVisualTree 取代前一条的 AccessKeyHandler.MainMenu。
  原示例按 Alt 时焦点落在另一 MenuItem。示例现只有一个主菜单，保留全部命令，用开关切换外观。
  回退可清除 Theme 并直接设置背景、圆角和内边距。MenuBarThemeTests 与 Catalog 的 MenuBarDemoTests 分别覆盖 Token 和 Alt。
- [窗口保护](../../Foundation/Overlays/README.md#窗口捕获保护本轮授权)在附加输入处理和打开 Popup 之前申请。保护回调可能撤回请求、换锚点或换窗，回到原流程时需重新核对状态和窗口。原生外部菜单窗口不在此范围。
- [本轮授权的连续返回](../../../../docs/DECISIONS.md#69-窗口返回与可选连续预览本轮授权)沿用 .8 缩放端点，在当前入场帧与端点间插值。透明度轨道独立，提交后保留预览比例，退出时自然抵达同一端点。关闭、重开和宿主替换会使旧手势失效。
- `menu-source` 在部分 Core 重复和额外截图中存在轻微像素变化。两端画面差异与单端重复采集稳定性分别判读。
- 真实桌面后端、DPI 切换、文字栅格、全部原生定位边界、打开中的整套主题替换及 Baseline 完整弹层双端一致性未经验证。Headless 原生 Popup 回退测试仅覆盖 overlay 路径。

## 4. 验证入口

- `PopupMenuDensityTests` 覆盖开着弹层切换密度、局部交互下限、菜单栏级联、相邻行命中及键盘操作。
- `NativeMenuLayoutTokenTests` 覆盖原生和独立项的 Token 更新、Popup 与子菜单重开、局部资源、
  样式优先级及尾图标尺寸。`native-menu-layout` 覆盖四种入口、LTR/RTL、深色、支持内容、显式留白、
  窄宽度及按压释放。无外层宽度约束时，Core 的 fillMaxWidth 会填满约束范围，本地按内容收缩。

- `MenuLabelTests` 覆盖真实主题尺寸、窄约束、显式尺寸、继承文字/颜色、模板及覆盖优先级；
  `menu-label` 双端族覆盖两个标签、LTR/RTL、自定义留白、宽高边界和菜单中的尾部标签。
  运行 `./tests/VisualParity/parity.ps1 self-test --family menu-label`；几何标记不证明真实文字栅格一致。

- `DropdownMenuTests` 检查独立 Popup、受控输入、定位、滚动、反向、分组和选中图标生命周期。
- 选中图标回归覆盖进入/退出途中添加普通内容或模板，随后移除、重进和卸载；静态分支不得再收到旧动画透明度写入。
- `MenuTests` 检查原生 flyout、菜单栏、子菜单、主题优先级及原生行为，新增槽的排版、Token 更新、快捷键与子菜单并存和原生激活。
- 原生勾选动画覆盖 CheckBox / Radio、快速反向、普通 Icon 增删、ToggleType 变化、尺寸 Token、模板替换及快速重开；卸载恢复透明度基础值并释放动画任务，重开后背景色继续响应选择。
- `MenuInteractionSourceTests` 检查项目和组的源替换、原生配对与模板重建，`CommandMenuDensityTokenTests` 检查尺寸覆盖。
- `MenuTests.NativeInteractionSource*` 使用真实 MenuFlyout 检查两套主题的外部反馈、原生按压配对、换源取消、模板重建和关闭重开；键盘回归同时检查 Enter 的源事件配对。
- 双端族为 `dropdown-menu-item`、`dropdown-menu`、`menu`、`menu-container`、`menu-source`、`menu-group-source`、`native-menu-supporting`。新增槽族覆盖 Standard / Vibrant、选中/禁用、RTL、暗色、模板独立使用、窄宽度及动态移除/恢复。Baseline 夹具需提供外层菜单表面的 content color。

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter 'FullyQualifiedName~MenuTests|FullyQualifiedName~MenuInteractionSourceTests|FullyQualifiedName~CommandMenuDensityTokenTests'
./tests/VisualParity/parity.ps1 self-test --family dropdown-menu
./tests/VisualParity/parity.ps1 self-test --family menu --require-match
./tests/VisualParity/parity.ps1 self-test --family dropdown-menu-item --require-match
./tests/VisualParity/parity.ps1 self-test --family menu-source
./tests/VisualParity/parity.ps1 self-test --family menu-group-source
./tests/VisualParity/parity.ps1 self-test --family native-menu-supporting --require-match
```

`menu-source` 的原生 Vertical 参考是 `SelectableDropdownMenuItem(selected=false)`。输入坐标需扣除触摸内缩，以免把原生 Margin 当成 Compose 内部 padding。

<a id="分组路径形状2026-11-08"></a>

## 分组路径形状

固定 AndroidX Menu.kt 的 `shapeByInteraction(MenuGroupShapes, hasBeenHovered, hovered)` 先判断两个 RoundedCornerShape，
再判断两个 CornerBasedShape，否则返回所选 Shape；Core 对此无不同实现。
`Shape` 和 `InactiveShape` 各自覆盖对应的圆角。

组仍按首次观察到 hover 的 composition 记录历史，替换 interactionSource 保留已记忆 Boolean，卸载清空历史。
配置变化重新创建形状状态，切角复用 AnimatedCornerRadius；百分比保留尺寸表达式，反向保留速度，混合类型
按固定 Interpolatable.lerp 的 0.5 阈值选择端点。任意路径使整个双状态配置直接切换。
Surface 接收已求值切角，尺寸完成安排后重新绘制；属性观察在卸载时解绑，模板替换释放旧 Surface 托管状态。
Catalog 提供切角分组；MenuGroupShapeTests 覆盖历史、反向、百分比尺寸变化、配置清除与模板替换。

<a id="独立容器与菜单项路径同轮授权"></a>

## 独立容器与菜单项路径

`DropdownMenu.Shape` 对应固定 `DropdownMenu` 的 shape 参数，由 Surface 求值。`ExposedDropdownMenu` 继承同一入口。`dropdown-menu` 的路径用例在窗口内 Popup 上比较阴影、路径、进退与动态尺寸。

固定 `Menu.kt` 由菜单项执行 `shapeByInteraction` 并将结果交给 Surface。本地 `MenuItemShapeMotion` 持有播放器。自定义模板使用 `PART_ItemSurface`，避免再配置 `ButtonSurfaceState.CheckedCornerRadius` 驱动同一轮廓。

普通/选中 Shape 独立回退到原圆角；两端角形使用同一 AnimatedCornerRadius 的进度、反向速度与第三目标
语义，任一端为任意路径时直接切换。配置 key 比较不可变角值，替换为数值相同的 CutCornerShape 不重启动画；
更改形状配置会重建形状与指示层，不重放已有 Press。Baseline 的 Shape 是本地扩展，Baseline 不执行选中形变。`dropdown-menu-item` 对照几种形状族和交互反向。

显式状态形状现同样识别 `RoundedCornerShape`，保存逻辑 DIP/百分比的值快照，
复用既有状态 owner、配置重置与 CornerShape 混合族中点切换，不以 Generic path 近似圆角。
菜单圆角与圆/切角组合仍可在状态切换时出现差异，见 `rounded-shape` 套件及[共享决定](../../../../docs/DECISIONS.md)。

独立 Expressive、Checkable、Selectable 项的 `HorizontalArrangement`
映射固定 Menu.kt 的同名参数，复用 [共享排列决定 §36](../../../../docs/DECISIONS.md#36-组件横向排列能力)。
null 保留 MenuArrangement 的专用 Leading/TrailingSpacing；非 null 时按 RowColumnMeasurePolicy 顺序测量
真实存在的 leading、text、trailing 槽，保留每步间距截断与缺槽规则，不把它们补成 Chip 的固定三个槽。
选中图标存在但当前零宽时仍算一个槽；排列变更不重建图标动画。布局方向变化单独触发重新排列。
图标的 `PreferredMinWidth` 提供首选尺寸并服从父约束，对应 `WrappedLeadingIcon` / `defaultMinSize`。`MenuArrangementTests` 和 `menu-arrangement` 检查零宽槽、负间距、运行中变更排列和实际点击。

<a id="2026-11-09-原生-menuitem-的状态形状"></a>

### 原生 MenuItem 的状态形状

固定 `Menu.kt` 的 `shapeByInteraction` 对两端角形使用 `rememberAnimatedShape`，任一端为路径时直接切换。独立项与原生项共享 `MenuItemShapeMotion`。`MenuItemChrome` 连接原生项的 `MenuAppearance.Shape` / `SelectedShape`，跟踪可变形状并在卸载时清理。原生勾选和命令仍由 `MenuItem` 执行。

NativeMenuShapeTests 覆盖 LTR/RTL、反转、可变配置、默认回退、重挂载与订阅清理；
`native-menu-shapes` 双端矩阵包含三种形状族、两方向、静态选中/未选中和选中/反向/按压。

`MenuAppearance.HorizontalArrangement` 只绑定主 `NativeMenuRow`。测量读取排列间距，安排读取物理像素位置，RTL 先抵消 Avalonia 镜像。真实缺槽由模板可见性决定，尾部组合不拆分。`native-menu-arrangement` 使用 Core 的 `SelectableDropdownMenuItem` 作参考。

<a id="原生顶级弹层开闭动画2026-11-09-本轮授权"></a>

## 原生顶级弹层开闭动画

`MaterialMenuFlyout` 延迟原生关闭以完成退出，仍使用原生选择、命令、定位和焦点。调用方可将普通 `MenuFlyout` 替换为 `MaterialMenuFlyout` 以启用动画，菜单项可直接复用。

12.1.5 的 `PopupFlyoutBase.HideCore` 可覆写，底层 Popup 的 Closing 是 internal；公开 flyout Closing 的取消
会让 IsOpenChanged 恢复 true。因此不能用公开 Closing 附加一个异步处理器表达关闭目标。
派生类用 IsOpen 保存目标、IsPresented 保存实际弹层生命周期；覆写 ShowAtCore / HideCore，退出完成再调用
base.HideCore(false)。原生 MenuFlyoutPresenter.Close 直接写 Popup.IsOpen=false，私有派生 Presenter 仅将
该关闭请求转给 owner.Hide，仍清除原生 SelectedIndex。Popup light-dismiss 经 OnClosing 延后实际拆卸，
不替换原生菜单的输入处理器、命令、勾选、互斥、主题、ItemsSource 或自动化树。

动画直接复用 ComposeAnimation Transition：scale .8→1 使用 Comp.Menu.ShapeAnimation（FastSpatial），
alpha 0→1 使用 ColorAnimation（FastEffects），默认可见阈值均为 .01；alpha 小于 1 时裁剪至层边界。
主题将这两个既有 Token 写入 Presenter 的内部附加输入，未创建新动画框架。实际原生 Popup 的屏幕矩形与
锚点矩形交给既有 CalculateTransformOrigin，RTL 将物理 pivot 转为镜像子树坐标；定位候选仍由原生框架决定。
同一锚点退出重开保留 Transition 当前值/速度。换锚点或锚点卸载释放旧作用域与原生弹层；换锚点新建进入状态。
Avalonia 12.1.5 在派发 DetachedFromVisualTree 时仍可能报告锚点已挂载。因此在原生 Popup
安装关闭处理器之前订阅本次锚点的卸载事件，同步结束呈现。关闭完成或打开被取消时解除订阅。

`NativeMenuMotion` 由一次原生弹层呈现持有，统一处理帧提交、缩放、透明度、父层合成与中断后的可见性和焦点。宿主提供当前请求和退出完成回调。MenuFlyout 的 Opening/Closing 与换锚点规则留在 Flyout，模板内请求及实际移除留在 [NativeMenuPopup](NativeMenuPopup.cs)，ComboBoxPopup 只提供专用定位并启用动画。普通原生定位根据实际弹层与锚点求交，定制定位使用已有的位置提供者。

固定 Menu.kt 外层 MutableTransitionState 与内部 Transition 生命周期分离：进入尚未提交 CurrentState 时关闭，
先移除内部 Transition，onDisposed 提交前一目标，再于下一帧重建退出。本地保留这一状态顺序和内容可见性；
这一帧只隐藏 Presenter，保留底层 Popup 和关闭订阅。本轮授权修正了焦点恢复。
原来认为保留 Popup 足以保留焦点，真实按键回归表明隐藏 Presenter 仍会清空焦点，
导致原项目只剩 :selected 高亮，隔一帧或两帧重开后 Enter 无法执行命令。
隐藏前仅记下该呈现器中的焦点元素。同锚点重开时，仅在元素仍在此树且焦点空缺时恢复，
关闭或换锚点时清除。若有应用依赖失焦，可在关闭时主动聚焦其他控件。撤销记录与恢复分支即可回退。
Closing 在请求退出时触发且可取消；Closed 在最终拆卸触发。反向时 Opening 再次触发，Opened 不重复报告尚未拆卸的 Popup。

`NativeMenuMotionTests` 用窗口内 Popup、手动帧时钟和原生输入检查 Baseline / Vertical 的退出反向、命令、Escape、外部点击、取消关闭、原生勾选、换锚点与卸载。`native-menu-motion` 双端采集层 alpha / scale、内容几何与输入结果。

桌面 Escape 经固定 Core 的 `ComposeSceneMediator` 先交给场景，再将未处理按键交给 `BackNavigationEventInput`。`desktop-escape` 用例走完整路由，两端均关闭菜单。只向 scene 发键的场景不触发宿主返回。这两种输入路径必须分别解释。换锚点时 Avalonia 显式使用 `BottomEdgeAlignedLeft`，Core 按可用空间选择方向；锚点卸载后 Core 的外部 expanded 与原生 IsOpen 所有权也不同。本轮授权保留显式定位。new-anchor 在 1.2 s 的内容 Y 分别为 80 与 168 DIP，调用方可用独立 DropdownMenu 获得固定 Core 候选规则。

### 离屏边缘（本轮授权）

DropdownMenuPopup 和 MaterialMenuFlyout 的独立呈现层采用[共享裁剪](../../../../docs/DECISIONS.md#67-缩放与半透明层的像素边界本轮授权)。
轴心仍由组件决定。双端 baseline.reverse 12 张 4× 截图完全相同。窗口内主层使用 OverlayOverflowStyle，允许短暂超过原始尺寸。系统独立窗口仍受宿主边界约束。

本轮授权修正了原生 Popup 的合成顺序。旧选项写在 MenuFlyoutPresenter 自身，
但 Avalonia 12.1.5 的 ServerCompositionVisual 在读取自身 RenderOptions 之前已推入透明度。
MotionPresenter 现在只在占用 Popup 的独立父层期间启用整体透明度，换父层时还原原值。
回退可将选项移回自身，但中间帧会再次出现逐项叠色。单色块与红底蓝色内容同帧对照验证 1× 合成。
`native-menu-motion` 的 baseline.rtl.show、standard.desktop-escape 及 standard 双方向 reverse
共 44 张 4× 截图中 32 张完全相同，12 张在原容差内。alpha、scale、呈现、展开、激活和局部尺寸相同。
变换后外框有 18 个读数保留 Float 与 Double 的差别，最大 0.00000954 DIP。
本轮接受此数值精度差异，比较器仍报告 different。

### 菜单栏键盘激活（本轮授权）

固定 Avalonia 12.1.5 的 IMainMenu.Open 提及 Alt 与 F10，AccessKeyHandler.OnPreviewKeyUp 仅处理左右 Alt。
以往全交给原生处理，导致 F10 没有入口。桌面应用可能已有 F10 命令，故 `MenuAppearance.ActivateOnF10` 默认关闭。
启用后只在同一 Popup 宿主内、未处理且无修饰的按下和抬起成对出现时切换。调用原生 Menu.Open / Close，
项目选择、导航、子菜单和激活仍由 DefaultMenuInteractionHandler 处理。关闭时撤销访问键显示贡献，
卸载或禁用时释放窗口订阅。库回归覆盖已有 KeyBinding、长按与重挂，示例在启用 F10 的同时验证原生 Alt。

### 原生子菜单寿命（本轮授权）

旧模板将 IsSubMenuOpen 直接双向绑定到 Popup.IsOpen，关闭时原生控件立即释放内容。固定 Menu.kt 的开合动画需要保留呈现层，未定义 Avalonia 级联菜单的键盘语义。Baseline 和 Vertical 模板均保留 PART_Popup、Popup 样式键、定位和 MenuItem 对选择的所有权。启用动画时把逻辑请求绑定至 RequestedOpen，由同一个 NativeMenuMotion 控制实际寿命。默认即时关闭，避免改变现有事件时机。

Avalonia 12.1.5 的 DefaultMenuInteractionHandler.Open 在 Open 后立即 MoveSelection。早退隐藏一帧时，仅保留 Popup 会使选项无法聚焦。重开时先恢复可见并以动画优先级压到全透明，下一帧由实际过渡接管。关闭期间停用宿主命中，若焦点仍在子项上则交还父项。脱离视觉树时同步释放。NativeMenuMotionTests 用真实按键检查首项、Escape、按右键重开和 Enter 执行次数，另验证点击退出层、直接关闭、动态选项及移除父项。

### 原生 Flyout 分组（本轮授权）

原生 MenuBase 依赖扁平的容器表、逻辑父级和导航顺序。将 MenuItem 直接塞进另一层 ItemsControl 会转移所有权。固定 MenuSamples.kt 的 GroupedMenuSample 在组间留出 MenuDefaults.GroupSpacing，Menu.kt 在每个组内独立保存是否悬停过。选择已有 Separator 和原生 Header 为连字符的项作为可选主题的分组边界，保留普通主题的分隔线行为。

[NativeGroupedMenuPanel](NativeGroupedMenuPanel.cs) 的 Children 仍是完整的项目表。Slot 只在视觉树承载原有菜单项，DropdownMenuGroup 负责分组背景、裁剪、内边距、真实悬停和 FastSpatial。原生弹层继续关闭阴影。两端形状和组间距都来自 MenuDefaults。可见性、标题和集合变化后按下次测量合并更新，保留同位置的组和未移动的项。首尾项圆角使用可撤销的样式触发优先级，局部值和显式路径优先。容器移除立即撤销圆角和视觉挂载。

NativeMenuMotionTests.NativeGroups 覆盖两种分隔符、命令和互斥选择、动态数据及主题切换。双端 `native-menu-motion.dynamic.grouped[.rtl].hover` 复现两个组间往返。4× 图像在原门限内，进入缩放期间的原始 box 存在 Float 和 Double 的末位差异。原生子菜单没有直接的 Core 级联键盘参照。

### 退出时的输入（本轮授权）

原生 MenuFlyoutPresenter 在脱离视觉树时关闭各子菜单。为了保留退出动画而延后拆卸，使已接受关闭的层仍可执行命令。真实输入复现中，根和子项在 Hide 后收到点击或 Enter，四条路径都执行了一次。固定 Menu.kt 未给 Avalonia 的原生命令定义延迟交互契约。本轮按 IsOpen 请求隔离退出层，优先防止重复执行。

NativeMenuMotion 在接受关闭后停止 Popup 命中，同时拦截可能到达已获焦或捕获控件的激活输入，保留 Tab 和 Escape 的路由。被消费的 Enter 不发 Press，已经开始的按压仍可配对结束。MaterialMenuFlyout 同步关闭展开的子项。取消关闭不触发隔离，中途重开和拆卸均撤销临时贡献。回退可撤销 RequestChanged 的输入处理及同步的子菜单关闭，恢复旧的可交互退出层。复查用例为 AcceptedDismissalPreventsLateActivationUntilReopened。
