# ExposedDropdownMenu 内部机制与维护说明

## 1. 上游基线与职责映射

固定版本为 [upstream-baseline.json](../../../../docs/upstream-baseline.json) 的 AndroidX
`919e948eaa351c590e7e6fc89d4014fad7a6e78c` 与 Core `81dc27113bb08670ce8db88a70bdb2bff2328c06`。
两端 commonMain `androidx/compose/material3/ExposedDropdownMenu.kt` 一致。
平台行为取 Core `skikoMain/.../ExposedDropdownMenu.skiko.kt` 和
`internal/AccessibilityServiceStateProvider.skiko.kt`，不混入 Android 系统窗口规则。

| 上游职责 | 本地职责 |
| --- | --- |
| ExposedDropdownMenuBox / menuAnchor / expandable | ExposedDropdownMenuBox、AnchorType / IsAnchorEnabled、受控请求 |
| exposedDropdownSize / calculateMaxHeight | ExposedDropdownMenu.ConfigurePopupConstraints |
| ExposedDropdownMenuPositionProvider | 同名物理像素位置计算器 |
| DropdownMenuContent / Popup | 复用 DropdownMenu 的 Transition、表面、滚动和窗口内宿主 |

## 2. 关键机制与架构契约

菜单以整个 Box 的边界为锚点。优先从逻辑 start、逻辑 end 和窗口边缘选择 X；
Y 依次尝试锚点下、锚点上、窗口端点，只有最后一个候选才应用 48 DIP margin 或过高居中。
maxHeight 取上/下可用空间较大者，完全离开窗口的锚点使用带 margin 的整个窗口。
调用方约束先于 exposedDropdownSize，因此显式高度/最小高度可大于锚点旁空间。
缩放原点由真实菜单与锚点交集计算；RTL 保留物理原点和 Avalonia 子树镜像转换。

锚点挂载优先记住 primary 类型，点击时记住实际触发类型。输入在 tunnel 观察；secondary
消费按下，primary 不阻止原生编辑，离开边界/子内容消费移动/捕获丢失取消待释放手势。
锚点注册和输入查找都以最近的 Box 为归属，嵌套 Box 不向外层重复发布展开请求。
仅 KeyUp Enter/Space 请求展开，PrimaryEditable 排除 Space；其展开状态下 Up/Down/Tab
将菜单改为 focusable。请求不自行修改 IsExpanded、文本或选择。
source 替换、重挂、退出清理沿用现有 DropdownMenu 生命周期。

真实字段的 FocusInteraction 在菜单接管键盘时保持，使用范围及清理见 [DECISIONS §28](../../../../docs/DECISIONS.md#28-exposeddropdownmenu-的字段焦点与同窗口弹层)。

固定 AndroidX 与 Core 的 `ExposedDropdownMenuBox` 在展开时启用 `BackHandler`。桌面可聚焦菜单
由 Popup 接管返回，非聚焦菜单由 Box 请求收起。本地可编辑锚点先处理 Escape，未消费的按键
再冒泡到 Box。Avalonia 的 `TopLevel.BackRequested` 从窗口发出，因而活动模态在处理自身返回前
先通知其内的 Box。菜单首帧呈现前由持有键盘焦点的锚点响应；呈现后检查实际宿主层次，
可聚焦菜单沿用 Popup 自己的关闭规则。
收起菜单保留编辑值和选区；下一次输入由对话框的 `DismissOnEscape` 或 `DismissOnBack` 决定。

两个 ExposedDropdownTextFieldTheme 复用现有 TextField 模板，只覆盖固定 ExposedDropdownMenuDefaults
与普通 defaults 不同的槽：Filled disabledLabelColor 为不透明 OnSurface，Filled/Outlined disabled
prefix/suffix 为 OnSurface @ 0.38，复用同语义的 DisabledSupportingColor token。其余默认值逐项对照
FilledAutocompleteTokens / OutlinedAutocompleteTokens，保持相同主题数据流。原生 ComboBox 的历史配色选择不变。

`ExposedDropdownMenuTrailingIcon` 通过 `MaterialSymbol.DefaultSize` 跟随字段图标槽重测。绘制仍以 24×24 为路径坐标系，旋转基点和锚点输入规则不变。
TrailingIcon 使用固定 ArrowDropDown 向量、24×24 viewport 与立即 180° 旋转，不自行引入转动动画。

## 3. 已确认决定与已知差异

独立 Box 与 Menu 分离输入、选择和展开请求。原生 ComboBox 的关闭与选择由框架管理，因此提供另一种组合入口。两种独立菜单复用同一弹层动画、滚动和输入宿主。

桌面 Core 的 accessibility service state 恒为 false，所以 PrimaryEditable / SecondaryEditable
默认非 focusable，PrimaryNotEditable 可聚焦。本轮授权按固定 Core 的 WindowBoundsCalculator 以完整客户区求上下空隙，再受 Popup 的系统安全区约束。
保留可编辑锚点的输入焦点与菜单的系统栏策略，未在桌面路径再扣一次 IME 高度。窗口捕获保护由 DropdownMenuPopup 统一处理。移动端输入法与真实平台保护回调另验。
容器的自动化节点提供 ComboBox 和 ExpandCollapse，原生 TextBox 保留编辑接口；
不是在每个锚点注入 Compose semantics。所有锚点禁用时容器不发布操作，不隐藏字段子节点。
真实 OS 辅助技术、触屏、多屏 DPI 和输入法仍需实机验证。容器 Shape 由继承的 DropdownMenu 和 Surface 处理。

本轮授权对齐固定 AndroidX/Core `SideEffect { if (expanded) focusRequester.requestFocus() }`。
原先程序展开同步发布 Focus，标签和底线提前一帧。展开后 32ms 标签在两端的 y 分别为 106 与 103.75 DIP。
现保留原生焦点立即转移以处理首帧前的 Escape 和系统返回，仅由展开引发的 Material 焦点交互在帧末提交。
换源、真实失焦或卸载在提交前取消，不发布没有开始对象的结束事件。已有焦点不重新发布，弹窗转交时保留原事件。
箭头采用同一帧的最终 IsExpanded。固定制品与本地的图标切换、可编辑 state 与只读 String 标签时间线均达到原门限。
回退时同步恢复展开的即时 Focus 发布和箭头的直接取值。

## 4. 验证入口

- [行为测试](../../../../tests/Material3Expressive.Tests/ExposedDropdownMenuTests.cs)：受控请求、焦点/键盘、禁用、尺寸、退出与次级锚点。
- [Avalonia 用例](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/ExposedDropdownMenuCases.cs) / [Compose 用例](../../../../tests/VisualParity/reference/src/main/kotlin/cases/ExposedDropdownMenuCases.kt)。
- [Catalog](../../../Material3Expressive.Catalog/MenuDemo.axaml)：可编辑和只读字段。

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter FullyQualifiedName~ExposedDropdownMenu
./tests/VisualParity/parity.ps1 self-test --family exposed-dropdown-menu
./tests/VisualParity/parity.ps1 self-test --family exposed-dropdown-field
./tests/VisualParity/parity.ps1 self-test --family exposed-dropdown-icon
```

`ExposedDropdownMenuTests.OpenMenuInAnAlertDialogHandlesTheFirstDismissal` 验证可编辑和只读锚点的首次 Escape / 宿主返回先关闭菜单，第二次才应用对话框策略。相邻用例覆盖首帧前按键、活动模态层和已被编辑器处理的 Escape。这些是窗口路由回归；系统返回输入的实机覆盖仍有限。
