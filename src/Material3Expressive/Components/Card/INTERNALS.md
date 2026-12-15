# Card 内部机制与维护说明

## 1. 上游基线与职责映射

固定版本见 [upstream-baseline.json](../../../../docs/upstream-baseline.json)：AndroidX
`f3ed195f0c9ef9eafe437351d974c9ec49ecc2ea`（Material3 `1.5.0-alpha27`）与 Core
`a9e47e8aa04c95cfe572ab4297c770f3cbfb234e`（`v1.13.0-alpha01`）。下述 Material3 路径均相对于
`compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/`。

两固定版本的 `Card.kt` 相同；桌面 indication 的鼠标焦点过滤取 Core 的共享行为。

| 上游文件 / 关键符号 | 本地职责 |
| --- | --- |
| `Card.kt`：`Card`、`ElevatedCard`、`OutlinedCard` 普通/onClick 重载 | [Card.cs](Card.cs)、[Card.axaml](Card.axaml)：IsClickable、原生输入、Surface 和 automation |
| `Card.kt`：`CardDefaults`、`CardColors` | [Card.axaml](Card.axaml)、[CardThemeConverters.cs](CardThemeConverters.cs)、[CardTokenSource.cs](CardTokenSource.cs)：独立颜色属性与主题派生 |
| `Card.kt`：`CardElevation.shadowElevation`，`internal/Elevation.kt` | Card 的高度选择、effect 替换与生命周期；共享交互源读数来自 Foundation |
| `Card.kt` 内容 `Column`；Foundation `Column.kt` / `RowColumnMeasurePolicy.kt` / `Box.kt` | [CardColumn.cs](CardColumn.cs)、[CardColumnItem.cs](CardColumnItem.cs)：直接子项与 Box 宿主共用 weight/fill/align |
| `tokens/FilledCardTokens.kt`、`ElevatedCardTokens.kt`、`OutlinedCardTokens.kt` | [MaterialTokens.Comp.Card](../../Tokens/MaterialTokens.Comp.Card.cs) 与 CardTokenSource |

## 2. 关键机制与架构契约

`Shape` 由两个默认模板绑定到 MaterialSurface，三种派生卡片及模式切换共用相同入口。
对应固定 Card.kt 的 shape 参数；无状态副本或另一个裁剪节点。动态切角、路径边框、阴影及反馈
遵循 [Surface 契约](../Surface/INTERNALS.md)和[共享决定 §35](../../../../docs/DECISIONS.md#35-surface-与-card-的显式路径形状)，
null 使用 CornerRadius。

普通模板直接持有 `MaterialSurface#PART_Container`，可点击模板外包 ButtonLayout，默认
48 DIP 交互布局空间与可见容器分开；内容都由 `PART_ContentPresenter` 呈现。
原生 `Click` / `Command` 属 Button，普通模式不运行这些激活路径，也不提供 Invoke，
默认不可聚焦且不被 Command.CanExecute 禁用；子控件仍可接收输入。
普通卡片显式 IsEnabled=false 会禁用内容树，但不选择可点击重载的 disabled 外观。

IsClickable 改变会更新原生启用判断、automation 与反馈接入；进入普通模式清理按压和焦点，
下一次交互重新建立。换模板先释放反馈/动画，再接新 Surface；detach 释放作用域。
不能让子 Button 的冒泡焦点或按压变成父 Card 的操作。

CardColumn 从上到下、Start 对齐、零间距。每个子项使用剩余高度，包括耗尽后的零约束；
默认 Stretch 在此按 Start 放置，显式对齐保留。RTL 消费原生布局方向。
直接放入原生 StackPanel 的行为仍归 StackPanel，不借文档扩大为完整 ColumnScope。

`CardColumnItem` 对应 `Box(Modifier.weight(...).align(...))`。直接子项的权重等于在该子项自身使用 Modifier.weight。
固定 AndroidX/Core 的 Foundation RowColumnMeasurePolicy、Column 和 Box 规则为依据：先测所有
无权重项，再按剩余物理像素和 Float 权重分配；四舍五入后的正/负余数依次给前面的权重项。
Fill=false 的未用空间不重新分配；无界最大高度改用 Column 自身最小高度作为分配目标。
默认 Weight=NaN 表达无 modifier，与已有 ButtonGroupItem API 一致；正无穷按上游转为 Float.MaxValue。
Alignment 是 Start/Center/End 逻辑位置，宿主内容以 TopStart 放置。

Avalonia `Measure(Size)` 仅表达最大约束。本轮授权用[共享约束](../../../../docs/DECISIONS.md#66-直接内容的尺寸约束本轮授权)
把 Fill 的最小高度交给被标记的直接子项。选用显式宿主时，它的 Child 按 `0..max` 测量，
对应 Box 默认的 `propagateMinConstraints=false`。无权重直接子项按剩余高度测量。
原生单一 Content 保留 ContentAlignment，仅传递可用上限。

颜色 Token 经主题绑定提供四个独立有效属性；主题派生颜色后再以普通 Setter 选择当前状态画刷。
Elevation 是六个非 nullable double 的完整不可变值，主题通过动态 MultiBinding 组装默认组；
用户 Style、Binding 或局部值整体替换，不在控件内逐字段解析 Token 或补默认值。
普通内容色按启用容器的 contentColorFor 推导，不匹配时继承外层前景；禁用内容色默认替换
alpha 为 0.38。Filled 禁用背景与默认 Filled 容器合成，Elevated 与 Surface 合成，
Outlined 禁用 outline 与 Elevated 容器合成，不能改成一律跟自定义容器混合。
原生 Background/Foreground/BorderBrush/BorderThickness/CornerRadius 的用户 Style、显式值和绑定优先。
IsClickable 只选择内部模板/Cursor 候选，最终 Template、Cursor、Focusable 保持普通主题优先级。
Outlined 默认 press/focus/hover 跟 Default，不消费 raw hover elevation Token。

高度是 shadowElevation，不冒充 tonalElevation。可点击模式选择最后一个活动交互；
禁用直接 snap。目标替换先采样当前帧再取消旧 effect，退出分支按前一目标高度反推。
普通 `shadowElevation(interactionSource=null)` 对应无参数 remember，所以普通卡片保留初始
Default，即使后来替换 Elevation 或默认 Token；模式切换/重挂才清空，仅换模板保留。
这个固定基线行为有双端和控件回归，不能“修复”为每次 Refresh 都取新 Default。

### 交互源与高度生命周期

`InteractionSource` 仅在可点击模式连接，null 使用私有源。组件按开始对象身份维护独立的高度交互列表。
本轮授权在[帧末换源](../../../../docs/DECISIONS.md#60-交互源换绑的提交时机本轮授权)时先取消旧原生输入，再退订旧源并订阅新源；保留外部交互及运行中的高度动画，indication 独立重建。
模式切换和卸载清空高度列表，模板重建保留。源事件只参与反馈。

高度使用 Float Animatable/Tween，通过 `BindFrameCommittedValue` 保持动画属性贡献；
`ScheduleFrameCommit` 在捕获当帧显示值后运行 effect，禁用 snap 在下一批呈现。
模板替换和卸载释放绑定及待提交句柄，恢复底层属性源。同类型新开始对象由共享状态层按身份重新启动动画。

## 3. 已确认决定与已知差异

以下组件选择及范围来自 [拆分前组件记录](https://github.com/Shirasagi0012/Material3Expressive.Avalonia/blob/cbbd37e1f85ea992287108235a707b8d87bf30eb/src/Material3Expressive/Components/Card/README.md)：
2026-10-04 维护者选择独立 Card 控件与显式 IsClickable，并批准复用原生 Button 键盘语义，
Space 松开、Enter 按下激活；同日批准 CardColumn，解决原生 StackPanel 在受限高度下无限测量的差别。

Tween / Bezier 数值与阴影坐标适配的范围见[共享决定](../../../../docs/DECISIONS.md)。时序偏离须独立判断。
共享职责还应核对[交互/激活](../../../../docs/DECISIONS.md)、
[Core 焦点](../../../../docs/DECISIONS.md)与
[Surface 描边](../../../../docs/DECISIONS.md)，不在组件内建立另一套规则。

切角及自定义路径通过 Shape 接入共享 Surface。文字栅格和完整真实设备输入仍未经验证。
共享源入口授权见引入提交 `e89f5fc8`。

本轮授权扩展列权重。旧宿主用额外的 Box 隔离最小高度。共享约束现在能保持子项的原始值和绑定，
所以直接子项可以完整接收分配，移出后撤销限制。附加属性由 CardColumn 登记，
CardColumnItem 用 AddOwner 保留原字段和 CLR 属性，反射查询时初始登记类型变为 CardColumn。
原来主列无法表达滚动区里的按权重自适应高度，新增显式 UseIntrinsicHeight，默认关闭。
按两份固定 RowColumnImpl.kt 的 intrinsicMainAxisSize，逐项用物理高度除以 Float 权重并取整，
取最大单位高度再乘权重总和，合并无权重项并受传入范围约束，然后照常分配。
Avalonia 没有通用 intrinsic 协议。此处按传入宽度及无限高度测量自然高度，等价范围是能以此报告
maxIntrinsicHeight 的内容。只在此次测量有效时监听直接权重项和显式 Box 的内容，避免固定分配掩盖尺寸变化。
自定义子树的主动刷新与回退见[用法](README.md#直接权重与内容高度本轮授权)。

`CardColumnTests` 中直接项和宿主的内容从 15 变到 28 后，旧测量结果都停在 45。
现在列按 45、84、24 变化，切换模式、移除或替换子项会断开旧观察。
`card-column.static.direct`、`dynamic.direct` 和 `intrinsic` 等 12 个定向配置 33 个样本重复稳定且双端一致。

切角卡片新增验证位于双端 `material-shape` 族，包含三种主题、普通/可点击、RTL、焦点、波纹及动态尺寸。
方向切换瞬间 Core 描边保留旧方向的六个卡片用例仍超差，详见 [Surface 已知差异](../Surface/INTERNALS.md#3-已确认决定与已知差异)；
本轮对照缓存委托后决定保留本地方向同步。仍计入原差异，不放宽容差。

## 4. 验证入口

`CardColumnTests` 与 `card-column` 对照不等权重、舍入余数、Fill=false、无界/最小高度、RTL 和动态更新。本轮授权修正测试宿主的物理居中。宽 101.25 DIP 时原生 Grid 在 RTL 放到 x=109.25，固定 Core 为 109.5。`CaseDefaults.Center` 采用 MaterialCenter 后，`static.fractional-pixel` 在两个方向的几何与图像均相同。列的局部布局未改。

`ComponentMotionContributionTests` 与 `ElevationSourceLifetimeTests` 检查底层绑定、模板替换和待提交项清理。`card` 的 ambient-color 场景需给两端提供相同的外层内容色。
- `CardTests` 覆盖普通/可点击模式、子控件输入、命令、布局、颜色、交互源和高度顺序。
- `ElevationSourceLifetimeTests` 与 `StateLayerTests` 覆盖独立 collector 生命周期和重叠交互中断。
- 双端 `CardCases.cs` / `CardCases.kt` 的族名为 `card`，包括三种变体的 source-drag、source-replace、source-disable 和 source-mode。
- `focus-ring` 覆盖三种卡片的焦点反向、悬浮、禁用、反馈切换、换源、卸载及重挂。

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter "FullyQualifiedName~CardTests|FullyQualifiedName~ElevationSourceLifetimeTests"
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter FullyQualifiedName~CardColumnTests
./tests/VisualParity/parity.ps1 self-test --family card-column
./tests/VisualParity/parity.ps1 self-test --family card
./tests/VisualParity/parity.ps1 self-test --family focus-ring
```

## 子项对齐线

固定两仓 Column.kt、RowColumnImpl.kt 和 RowColumnMeasurePolicy.kt 的对应文件相同。CardColumn 将直接子项（含显式权重宿主）按各自报告的对齐线排列。嵌套元素的线由直接子项提供。

在物理像素中分别取线前、线后最大范围，连同最大子项宽度决定列宽。布局按共同线减去子项的线定位。负数和越过子项宽度的线均可参与；回调返回 null 对应 AlignmentLine.Unspecified，包括 RTL 下的物理左侧回退。普通行不参与对齐组。变更条目附加属性会重新测量父列。

`card-alignment-line` 与 `CardColumnTests` 对照不同来源的对齐线以及 RTL 下的放置。
