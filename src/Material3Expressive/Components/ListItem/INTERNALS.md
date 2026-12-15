# ListItem 内部机制与维护说明

## 1. 上游基线与职责映射

基线见 [upstream-baseline.json](../../../../docs/upstream-baseline.json)：AndroidX `919e948eaa351c590e7e6fc89d4014fad7a6e78c`，
Compose Multiplatform Core `81dc27113bb08670ce8db88a70bdb2bff2328c06`。
两端 ListItem.kt、ListItemDefaults.kt、tokens/ListTokens.kt、tokens/ReorderListTokens.kt 在这些版本相同。
入口位于 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/`，包括交互重载和基于 headlineContent 的非交互重载。
桌面输入依据 Core foundation/Clickable.kt 的 CombinedClickableNode，长按时间来自平台 ViewConfiguration（500ms）。
具名辅助技术动作另核对 Core `ui/ui/src/desktopMain/kotlin/androidx/compose/ui/platform/a11y/ComposeAccessible.kt` 的
`updateAccessibleActions`：OnLongClick 只有 label 非 null 时进入桌面动作表。

| 上游职责 | 本地位置 |
| --- | --- |
| 新重载、语义、受控选择、组合输入 | ListItem.cs / ListItem.axaml |
| InteractiveListItemMeasurePolicy、五个 decorator | ListItemLayout.cs |
| ListColor Transition、animateDpAsState、shapeForInteraction | ListItemMotion.cs |
| ListItemDefaults、ListTokens、ReorderListTokens | ListItemTokenSource.cs / MaterialTokens.Comp.ListItem.cs |
| CollectInteractionsAsState、ripple | Foundation/Interaction 的配对源及共享 controller |

## 2. 关键机制与架构契约

测量顺序为 leading、trailing、overline、main、supporting；侧槽各预留 12 DIP 间隔。
有限宽度填满约束，无限宽度按侧槽与正文最大宽度求和；正文高度求和，再与侧槽最大高度、默认行高比较。
overline+supporting 同时存在或supporting 首末文本基线不同，选择 88；任一辅助正文存在选 72，否则 56。
标题本身的换行不参与行数分类。Auto 对齐的内容区阈值为 `(88+72)/2-10-10=60`，来源是默认 Token，不跟实例 Padding 改动。
Avalonia Measure 的无限约束承担常见内容固有尺寸需求，不另建 Compose 的 min/max intrinsic 调用协议。

Side presenter 的最小交互环境为 `max(0, inheritedMinimum - start/endPadding - spacing)`，默认 20；
该值从呈现位置向槽内容传播，支持动态祖先环境和 Padding 更新。
Compact 沿用同一公式，默认得到 28 - 8 - 6 = 14 DIP。行高、侧槽间距、上下留白和 Auto 对齐阈值均从当前资源作用域计算，字号放大或内容换行时允许继续增高。
RTL 由模板布局镜像；CornerRadius 是物理角，默认六状态及分组只使用左右对称值。

颜色优先级为 disabled > dragged > selected > default，六个颜色轨道属于同一个 Transition。
[ListItemMotion](ListItemMotion.cs) 将每个输出放在其四个输入旁，按当前状态读取其中一个。
主题刷新调用 Transition.RefreshAnimations，直接读取 Transition.Animations 的完成状态。
增加颜色槽无需同步多个数组下标。
形状优先级：pressed > dragged > selected > focused > hovered > base。
六形状配置整体改变时重建形状状态；上游 ripple 的 focusRingShape 身份随之改变，indication 重建并仅消费后续事件，独立的聚合交互状态保留。
颜色使用 DefaultEffects；形状和 elevation 使用 FastSpatial。测试显式设置双方 Expressive motion scheme，不能让 Compose 默认 Standard 与本地 Expressive 混配。
形状和 elevation 的参数先转换 Float，再交给动画求解器；阴影目标在交互收集后的 composition 帧更新。
固定版本 AnimateAsState 在目标改变时先取消旧 job，再启动 animateTo；elevation 因此以 Animatable 配合任务取消保留其速度清零和起始帧语义。
不能换成连续保速 retarget；形状自己的反向进度和速度规则仍由 AnimatedCornerRadius 保留。
拖拽 elevation 默认 0→8，ZIndex 取当前动画值是否大于 0；Surface 关闭 tonal 着色，保持 ListItem 自身颜色 Transition 的结果。
禁用时原生 press/focus/hover 发出取消/结束事件，外部源的拖拽不会被整行 enabled 改变误删。
combinedClickable 在 composition 中取消输入，形状及状态层按上游的后续帧顺序响应。

`ListItemPeer` 在真实内容的 automation 子节点后追加缓存的长按 ActionPeer，保留原有 Invoke / Toggle / SelectionItem。
动作出现条件是已挂载、交互模式、非 null 的 LongClickLabel，且事件或命令至少有一项。空字符串保留上游非 null 判定。
调用直接复用长按回调，不启动计时器、生成 Press、获取焦点或自动改变选择值。
事件增删、名称/命令/参数、模式、有效禁用及挂载变化更新动作树；命令 CanExecuteChanged 订阅随挂载/替换释放。
旧 peer 引用每次调用重新核验，不会绕过禁用、已移除回调或卸载；可用事件独立于命令的 CanExecute。

MaterialInteractionSource 以开始事件对象身份配对，状态层读取最后存活的非 press 交互，形状读取聚合 flags。
输入控制器处理取消与嵌套按钮所有权；ListItem 负责长按普通时间延时、选择回调和 Enter 的释放激活。
Core CombinedClickable 不在鼠标按下时请求行焦点，故仅取消行本身的 Pointer focus 请求，保留键盘和子控件焦点。
动画使用 child scope；模板替换释放旧 presenter lease，脱离视觉树释放 motion、源订阅和长按，重新挂载建立新连接。

固定两端 ListItem.kt 都在 combinedClickable 上使用单一 `ripple(focusRingShape = shape)`。
共享控制器按 ListItem（含 SegmentedListItem）识别这一生命周期：切换 Opacity / InsetRing
仅更新配置，不按 Surface 的双 indication 路径清空 ripple 或重建焦点订阅。
复用 MaterialSurface 的环部件，轮廓取当前 AnimatedCornerRadius，无新增公共形状框架。

AnimatedShape 在重定向时将 progress 重设为 0，轮廓可能暂时不动，但 Compose 的可观察 progress
仍使绘制缓存失效。ListItemMotion 将这一 progress 变化传给 Surface 的内部 shapeStateChanged 输入，
让焦点环在相同帧重新读取主题色；只比较最终 CornerRadius 会让主题切换后的失焦首帧仍绘制旧颜色。
纯主题色变更仍保留静止环的缓存，未改变已确认的共享缓存语义。

## 3. 已确认决定与已知差异

维护者对本任务具体 API 与 XAML/C# 示例确认了：

- 两控件和显式 InteractionMode；受控 IsSelected / IsChecked；多选以 CheckedChangeRequested 回传，外部容器提供分组间距。
- IsInteractionEnabled 对应上游 enabled，IsEnabled 保留 Avalonia 子树禁用语义。
- 六种状态各有可选 MaterialShape，复用共享 Surface 和 AnimatedCornerRadius。默认 Shapes 与分组仍生效。
- Avalonia 缺少第二个具名 Invoke 槽，使用虚拟动作节点暴露 LongClickLabel，同时保留 HelpText。调用者也可以使用槽内同命令按钮。
  平台差异：UIA 将长按表示为无布局/Tab 停靠点的子按钮；Core 在同一 AccessibleAction 表中追加动作。
  禁用的 UIA 动作保留节点但不执行，沿用本地列表原生自动化规则；固定 Core 原始 semantics lambda 在 disabled 时仍可执行。
  双端记录这一差异，不以读取 disabled 后跳过 Core 调用伪造相等。
- 本轮授权让两条测量路径都按固定 `ListItem.kt` 比较 supporting 的首末基线。只取首个文本会把上下排列的两行错判为一行，故改用 `MaterialTextBaseline.Read`。复合内容首次放置后重测，见 `SupportingContentReclassifiesBothListRowsUsingAllPlacedLines`。依赖旧两行高度的自绘宿主可在槽根提供相同的首末基线。

配对交互源、继承最小交互尺寸和内部关闭 tonal 着色的共享决定见 [DECISIONS](../../../../docs/DECISIONS.md)。

固定 `ListItemDefaults.kt.shapeForInteraction` 在六项全为 CornerBasedShape 时使用 keyed AnimatedShape；任一任意路径会让整个配置走直接选择分支。
本地将切角参数保存为不可变的逻辑角与形状族快照，配置属性变化在既有 composition 帧比较并重建；订阅随 motion 卸载释放。
圆角/切角混合时保留固定 `Interpolatable.lerp` 的 `<0.5` 选起点、否则选终点，而非仅根据 AnimatedShape 的概述注释立即切目标。
第三目标保存真实中间形状，反向保持原进度翻转和速度取反。路径绘制消费同一进度，不引入新的动画时钟。
Surface 的内部外部角值入口现也支持切角；ListItem 自己维护 ripple shape 的身份与重建，Surface 禁止重复重建反馈。
模板替换清除旧 Surface 轮廓，最终 Bounds 发布后再次解析百分比，避免子布局仍读到上一轮容器尺寸。

未经验证的范围包括真实桌面辅助技术与其他平台的字体栅格。

### 切换交互模式（本轮授权）

固定 AndroidX 与 Core 的 ListItem.kt 一致。四个重载分别调用 InteractiveListItem，每个调用点各自
持有交互收集、颜色 Transition、形状和高度。之前复用一个控件的全部动画，长按改成多选并选中后仍从
旧颜色渐变。指针一直按住时，旧按压层还会跟到新模式。现在在原有组合帧比较最终 InteractionMode，
实际变化才释放上一个模式，直接以当前选中值创建动画。仅改选中值或颜色继续过渡。
同一帧切出再切回会保留原动画和外部拖动。卸载与换模式共用释放路径。

原生动作与 automation 角色同步更换，所以属性一改就撤销未完成的本地激活。按键松开赶在下一帧
之前也不得触发另一模式。旧 Toggle 和 SelectionItem 入口重新核对当前模式、挂载和启用。
保留原生键盘焦点，重挂的呈现器会读取实际焦点。悬停重检见[共享规则](../../../../docs/DECISIONS.md#悬停重检本轮授权)。

普通和分组 `mode-change`、`held-mode-change` 共 38 帧逐像素相同。实际长按在 502 ms 成立，
512 ms 已选中且无旧悬停。松开无请求，再点击有一次请求。两端观察真实交互源。
回退需同步恢复发出选择请求前的输入时序和呈现器的生命周期，保留新轨迹可复现回归。

## 4. 验证入口

- `ListItemTests` 和 `Fixtures/ListItem.axaml` 覆盖五槽、受控选择、长按、嵌套按钮、分组、尺寸环境及生命周期。
- `ListItemLongClickAutomationTests` 覆盖具名动作、三种交互模式、受控选择、禁用、事件/标签/命令替换、旧 peer、嵌套按钮和卸载订阅。
- 双端 `ListItemLongClickCases.cs/.kt` 的 `list-item-long-click` 直接调用两端 automation / semantics，检查实际动作表、名称、回调计数、模式切换动画及禁用差异。
- `InsetFocusRingTests` 覆盖普通和分段项的模式切换、波纹保留、形变、重挂和主题首帧。
- 双端 `ListItemCases` 的族名为 `list-item`，`FocusRingCases` 包含 `focus-ring.dynamic.list-item.*` 与 `segmented-list-item.*`。

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter 'FullyQualifiedName~ListItemTests|FullyQualifiedName~ListItemLongClickAutomationTests|FullyQualifiedName~InsetFocusRingTests'
./tests/VisualParity/parity.ps1 self-test --family list-item
./tests/VisualParity/parity.ps1 self-test --family list-item-long-click
./tests/VisualParity/parity.ps1 self-test --family focus-ring
```

`list-item` 的 `dynamic.key-long` 在 Core 的 176ms 采样曾出现重复截图波动。RTL 键盘按压在无指针历史时，以物理左上角为初始位置；外部 Press 使用各框架的真实本地坐标。

显式状态形状现同样识别 `RoundedCornerShape`，保存逻辑 DIP/百分比的值快照，
复用既有状态 owner、配置重置与 CornerShape 混合族中点切换，不以 Generic path 近似圆角。
此前圆角与圆/切角组合的 4 个 space 轨迹有 6 帧焦点环边缘超差。采用[物理圆角差集](../Surface/INTERNALS.md#非对称圆角描边本轮授权)
后按原门槛重验 `rounded-shape.list.{rounded,round-cut}.space.{ltr,rtl}`，24 张图全等，24 张在原容差内。
固定来源与共享入口决定见 Surface INTERNALS / DECISIONS §35，不代表所有交互完全一致。

## 基线重载的独立入口

固定两仓的 ListItem.kt 中，headlineContent 重载以 `LegacyListItem` 对应。独立 ContentControl 保留非交互语义，MaterialSurface 处理 tonal 与 shadow elevation，外观取 CornerNone。五槽内容、模板和颜色与新行共享 Avalonia 属性。leading 仅提供颜色，排版沿用调用处。

LegacyListItemLayout 保留两次判定。先取侧槽最小固有宽度并以剩余宽度测 supporting，高度超过 30 sp 参与预测内边距；正式测量顺序为 leading、trailing、headline、supporting、overline。最终分类使用实际首末基线，尺寸和位置按分类独立计算。两侧各 16 DIP，侧槽自身各留 16 DIP。两行以内垂直留 8 DIP 并分别居中，三行留 12 DIP 并顶部对齐。无限宽返回内容总宽。
上述留白取自 `Comp.ListItem.Legacy*`。Compact 的水平留白、侧槽间距和两类垂直留白分别为 8、6、4、6 DIP。估算与正式测量均先合计双侧留白再取整，排列时单独取整起始侧。
侧槽的 `Padding` 由模板优先级的绑定提供。测量读取呈现器的实际留白，局部值或绑定在密度切换后仍然有效。

Avalonia 没有 Compose 的独立固有尺寸协议。固定尺寸和普通控件通过宽度无界的预测量取值，直接 TextBlock 通过 Unicode 断行和已塑形文本范围取得不可分段宽度；自定义嵌套布局独立重写 Compose minIntrinsicWidth 时的对应行为未经验证。普通文本、显式基线、动态槽、紧约束、RTL、阴影和 tonal 覆盖见 LegacyListItemTests 和双端 legacy-list-item。
