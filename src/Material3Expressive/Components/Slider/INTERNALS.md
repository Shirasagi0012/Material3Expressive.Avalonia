# Slider / RangeSlider 实现说明

使用方法与单值 API 迁移见 [README](README.md)。单值保留原生交互，RangeSlider 保留独立状态及输入。

## 1. 上游基线与职责映射

基线身份见 [upstream-baseline.json](../../../../docs/upstream-baseline.json)：AndroidX
`919e948eaa351c590e7e6fc89d4014fad7a6e78c`（Material3 `1.5.0`）为默认逻辑依据，
Compose Multiplatform Core `81dc27113bb08670ce8db88a70bdb2bff2328c06`（`v1.13.0`）
为桌面平台依据。组件源为 [Slider.kt（AndroidX）](https://github.com/androidx/androidx/blob/919e948eaa351c590e7e6fc89d4014fad7a6e78c/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/Slider.kt) / [Core 固定提交](https://github.com/JetBrains/compose-multiplatform-core/blob/81dc27113bb08670ce8db88a70bdb2bff2328c06/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/Slider.kt)，
路径前缀为 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/`。
不要用上游 HEAD 替代固定提交，也不要把当前实现直接视为一致性或设计授权的证明。

| 上游职责 / 关键符号 | 本地职责 |
| --- | --- |
| `SliderDefaults.Thumb` / `Track` / `CenteredTrack`、`SliderTokens` | [SliderParts.cs](SliderParts.cs)、[SliderAppearance.cs](SliderAppearance.cs)、[SliderTokenSource.cs](SliderTokenSource.cs) 与 [Token](../../Tokens/MaterialTokens.Comp.Slider.cs) |
| 单值布局与原生输入契约连接 | [Slider.axaml](Slider.axaml)、[MaterialSliderLayout.cs](MaterialSliderLayout.cs) 的 MaterialSliderLayout / MaterialSliderTrack |
| `RangeSlider` / `RangeSliderState`、键盘、slop 与 semantics | [RangeSlider.cs](RangeSlider.cs)、[SliderState.cs](SliderState.cs)、[SliderAutomationPeer.cs](SliderAutomationPeer.cs) |
| Range 布局、不等宽 Thumb 修正 | [SliderLayout.cs](SliderLayout.cs) |
| Deprecated `SliderDefaults.Track(SliderPositions)` | [LegacySliderTrack.cs](LegacySliderTrack.cs)、`MaterialLegacySliderTheme` |

两端的 `Slider.kt` 相同。原生单值交互由项目依赖的 [Avalonia](../../../../Directory.Packages.props) 提供。
`RangeSliderState.startValue`、`endValue`、`trackRange` 分别对应本地 `ActiveRangeStart`、`ActiveRangeEnd` 和 `Minimum` / `Maximum`。
Compose 的 `onValueChange`、`onValueChangeFinished` 是组件参数。Avalonia 沿用显式状态回调和控件完成事件，避免破坏现有绑定。

## 2. 关键机制与架构契约

**默认配置数据流**

两种布局的子项测量空间下限由 `MinimumMeasureLength` / `MinimumMeasureThickness` Token 提供，默认分别为 4 / 16 DIP；单值垂直模式交换轴，最终尺寸仍按原顺序约束到调用者的可用空间。

Track 的尺寸、间隙、内部圆角与 Range thumb 默认尺寸由 TokenSource 经主题接到有效属性；不在属性元数据重复基线。垂直圆角收缩默认由主题 MultiBinding 选择，保持普通主题优先级，因此用户普通 Style、Binding 与局部值可覆盖；NaN 圆角、完整 Colors 及 State 的语义不变。

**单值布局与绘制职责**

MaterialSliderLayout / MaterialSliderTrack 只适配几何，不处理指针/键盘或写 Value。
它们保留物理像素取整、离散圆角偏移、Thumb 间距、48 DIP 最小交互空间与受限尺寸。
真正的 `PART_Track`、`PART_Thumb`、Increase/Decrease Button 继续处理完整 Track 边界上的原生输入。
默认 SliderThumb 观察原生 owner 的方向、焦点和 `:pressed`，沿运动轴即时缩窄绘制宽度，
布局尺寸不跟着变化；不人为延迟一帧以模拟 Compose 重组。

不规则 Ticks 优先于 TickFrequency，绘制侧只将有效范围内刻度转换为排序后的 fraction；
吸附及 tie rule 留给原生 Slider。运行时 Ticks 或圆角变化会重新排列离散 Thumb。
Track/Thumb 使用最终绘制颜色；默认禁用 Thumb 在 Surface 上合成，显式颜色不再次合成。
DrawTick/DrawStopIndicator 的坐标属于轨道局部 DIP，不是整个 owner 或物理像素。

`LegacySliderTrack` 保留旧公开重载的独立算法：整条 inactive round-cap stroke，随后 active stroke，
最后按首次出现顺序分组绘制 ticks；包含端点 tick 与零长度 active stroke，半透明颜色仍真实叠加。
默认尺寸继续来自同一 InactiveTrackHeight / StopIndicatorSize Token，不恢复历史数值常量。
没有现代轨道的 gap、stop marker 或离散圆角位置补偿；Range 自定义槽已按无 alignment line 布局，
原生主题的内部布局对应选择零补偿。Float 物理像素计算后转换 DIP，RTL 由 painter 单独处理。
Range 的 State 替换和方向变化即使不改变测量尺寸，也必须使内部 SliderLayout 重新排列两端；
仅让 owner 重新 Measure 不会更新已经有效的子布局。

**Range 状态、输入与自动化**

RangeSlider.State 非空时拥有范围和值；便捷属性只驱动内部 State。构造先约束、排序而不吸附，
setter 先受另一端约束再吸附，顺序不能交换。OnValueChange 存在时只发请求，无回调则直接写 State。
范围和 steps 构造后固定，State 替换取消手势、重新订阅，并刷新默认/自定义槽与自动化。
`RangeSliderState.Save` / `Restore` 对应 `Saver(steps, trackRange)`。只保存两个端点并通过构造函数恢复。
本地 `Restore` 的可选完成回调绑定到新状态，未从旧状态恢复。

`Drag` 按 `onDrag` 累计原始物理偏移，约束后换算到用户数值，在数值域吸附，再限制到另一端。
未拖动端保持原值，避免经像素往返产生额外请求。`SliderMath.Snap` 对应 `snapValueToTick`，
用 double 按序号计算候选值再转 float，等距选前一个。无障碍 `setProgress` 仍使用独立的 float 算法。
非拖动时，布局和每次按下都根据两端当前值重算原始偏移，即使端点已合并且宽度不变也一样。

SliderLayout 保留不等宽 Thumb 校正、minimumInteractiveComponentSize 和居中溢出。
RangeSlider 自行处理 RTL 并绕过自动镜像，避免方向被翻转两次。
捕获在模板布局节点的 tunnel 阶段处理，按下不自动请求鼠标焦点。
首次水平拖动先消费位移并取消原端的 Press。当按下位置到两端的距离均严格小于指针阈值时，
按拖动方向选择端点，RTL 反转。距离和阈值在物理像素域比较，鼠标为 0.125 DIP，触摸为 18 DIP。
按下时已重合的额外规则见下节。拖动中禁止端点交叉，Start/EndInteraction 分别反馈手势与焦点。

上游 `drag.consume()` 对应水平拖动越过阈值时设置 `Handled` 并调用 `PreventGestureRecognition()`。
[SmoothScroll](../../../../modules/SmoothScroll.Avalonia/README.md) 仍会观察已处理的移动，但不会从已识别拖动的子控件抢走捕获。
未越过阈值或纵向取消时不设置手势阻止标记。父级若已提前识别滚动，本控件仍按捕获丢失处理。

`RangeSlider.Interaction.cs` 对应 `rangeSliderPressDragModifier` 的 Press → Cancel → Drag.Start → Stop/Cancel，
两端独立源，所有结束事件引用原始开始事件。纵向超过 slop 取消 Press；释放事件首次发生水平位移时
仍走立即完成的 Drag。同步回调换源会中止当前输入路径，旧源事件回调不会写入新 collector。
`StartInteraction` / `EndInteraction` 保留原来的按压、拖动和焦点位；hover 通过源提供，不扩展旧属性含义。

`SliderThumb` 对应 `ThumbContent`，按身份维护重叠事件，不通过布尔标志抹去外部事件。
换源时保留 remembered 活动列表。固定 Core 的 pointerInput key 重启没有向旧源发出 Drag.Cancel，
Thumb 可能继续缩小；双端 `source` 用例验证这一现象。本地保留该语义，未把它改成自动清空。
卸载会先退出 hover，再取消拖动，清除本地 collector；禁用取消活动输入与焦点。

Avalonia 捕获布局节点后不再把 Thumb 视为 pointer-over，故 SliderThumb 在捕获期间重算自己的
布局盒命中，并在布局后更新移动 Thumb 的 hover。非捕获场景仍检查实际视觉命中、遮挡及裁剪；
顶层观察者在卸载时释放。固定上游 Thumb 的 hoverable 不随 enabled 关闭。
本轮授权区分实际鼠标移动和布局后的重新命中。原先 LayoutUpdated 与 Avalonia 的
PointerOverPreProcessor.SceneInvalidated 都会立刻补发 Enter，导致 Label 提前挂载。
现在两者合并到一次帧提交，新的移动、离开、换源或卸载撤销待处理检查。
这对应固定 Core SyntheticEventSender 在重新布局后按最后位置补 Move 的顺序。
禁用时原地松开本身不重入悬停，真实移动与布局更新仍会重算。回退可恢复同步的布局命中检查。

两端 presenter 独立聚焦并提供 IRangeValueProvider，父级为 Group；自动化边界沿轴扩展 10 DIP。
端点名称优先使用呈现器或自定义 Thumb 的 AutomationProperties.Name，其次按当前界面语言查找固定 Core 的 SliderRangeStart / SliderRangeEnd。SliderStrings.json 逐项来自固定 Core 的 skikoMain/material3/l10n，使用共享 MaterialTranslations 的地区、语言及英文回退规则。英文、简体中文、香港繁体及波斯语的 endpoint-names 用例从实际语义节点读取两个名称，并通过 SetProgress 更新下限后再次核对名称与取值。

完成通知仍按点击释放、拖动结束/取消、受支持键 KeyUp 或产生变化的自动化赋值触发；取消回调若修改布局，
下一手势必须重新读取端点和边界，不能使用旧捕获几何。

## 3. 已确认决定与已知差异

确认依据与历史观测保留自[拆分前组件记录](https://github.com/Shirasagi0012/Material3Expressive.Avalonia/blob/cbbd37e1f85ea992287108235a707b8d87bf30eb/src/Material3Expressive/Components/Slider/README.md)。

2026-10-03，维护者确认“原生 Slider + Material 主题，使用原生交互”，批准移除单值 State/API，
并明确“不补 ValueChangeFinished”。理由是将数值、输入和框架契约交还单一原生 owner，
Material 只提供外观与模板适配；这一范围不改变 RangeSlider / RangeSliderState。

单值接受范围包括轨道按下即时改值、原生捕获与拖动、鼠标自动聚焦、键盘/RTL/修饰键规则、
double 数值、范围约束、程序/自动化赋值不吸附、原生自动化边界/通知和无统一完成回调。
parity 的 `changes` 两端分别代表实际值变化事件与 Compose 请求回调，明确不可比较；
单值 `finished` 标为不支持，不得伪造回调让测试相等。

单值连续拖动也会因首段位移不同而产生数值差异。[原生 MoveToPoint](https://github.com/AvaloniaUI/Avalonia/blob/5825bf8c66fba0c11e67c980d8ece6444576bffa/src/Avalonia.Controls/Slider.cs)
按指针位置换算。`native-slider-source.pointer.*` 起点占 236 DIP 有效轨道的四分之一，移动 24 DIP，
原生结果约为 `83 / 236`。Core [DragGestureDetector.kt](https://github.com/JetBrains/compose-multiplatform-core/blob/81dc27113bb08670ce8db88a70bdb2bff2328c06/compose/foundation/foundation/src/commonMain/kotlin/androidx/compose/foundation/gestures/DragGestureDetector.kt)
的 `calculatePostSlopOffset` 先扣鼠标阈值，桌面为 `(83 - 0.125) / 236`。
参考端应按 `ComposeSceneMediator.desktop.kt` 将 18 DIP 换算为物理像素；空平台的固定 18 px 在 4× 下会少扣阈值。
这两例没有离散刻度，差异与吸附和写回回调位置无关。

Range 的显式 State 与调用者写回职责、内容模板方案同日获确认。
[重合端点决定](https://github.com/Shirasagi0012/Material3Expressive.Avalonia/commit/c5693fa980e4637f16094d007712d132af31896c)
保留按下时两端已重合的方向选择，即使按下点超出两端的指针阈值也适用。此时固定 Compose
根据按下位置选择，本地按首次有效水平位移选择，`slider.dynamic.range.coincident` 保留该差异。
该例从场景 x=80 DIP 向右拖至 230 DIP，重合中心在 156 DIP。Compose 选中起点后受终点约束，
区间仍为 0.5..0.5。按本地决定选中终点后，终点为 (230−18)/276，发生一次值回调。
因此 moved、released、late 的终点值、回调计数和终点 Thumb 的位置与角点不同，两端释放时均完成一次。
两端均在阈值内时直接遵循上游方向选择。释放事件才出现水平位移也适用。
无拖动点击、键盘、自动化以及拖动中才合并的端点不触发重选。

**尚未实现与未经验证**

Range 的显式 State 与调用者写回职责、内容模板方案同日获确认。
本轮授权在鼠标松开前按固定桌面 Core SyntheticEventSender 补齐缺失的末次移动，复用 MoveThumb 的选端、取消和换源检查。
以前已拖动时只取最后一次 Move，末次位移会丢失。现在有无显式发送末次 Move 都用松开位置，完成一次。触摸保持自身 slop 规则。
手工重放旧输入需要让 Up 与最后一次 Move 同坐标。若回退，移除 OnPointerReleased 中的 NeedsFinalMove 分支。
另外维护者批准仅在按下时两端重合的指针手势中，按首次有效水平拖动方向选 Thumb，随后固定；
释放事件才出现水平位移也适用。无拖动点击、非重合手势、键盘、自动化以及拖动中才合并的端点
保留原规则。选择转移同时转移反馈，继续保留 slop、非交叉约束、取消和完成通知。
固定 Compose 在按下已选定 Thumb，只能朝被选端允许的方向拉开；真实差异必须保留。

## 焦点约束、轨道与验证范围

`LegacySliderTrack` 与命名主题复用原生 Slider 或 RangeSliderState。旧重载的 SliderPositions 只存储绘制 fractions。
纵向原生主题将相同画法沿轴转置；固定上游旧 Track 本身只有横向，纵向属于沿用本地原生方向适配。

AndroidX/Core 固定 Slider.kt 的焦点实现一致。环复用共享呈现器，直接订阅范围端点源；原生单值将原生 Focus/Unfocus、Thumb hover 与 drag 转成内部配对事件，不接管输入。禁用、替换 Thumb 与卸载结束对应活动事件，保留 RippleNode 在 hover/focus 交错中的事件顺序。
本轮授权修订焦点测量。原先仅在不变的槽外画环以维持原生拖动密度，忽略了紧约束下 padding 先参与子项测量。
固定 SliderImpl 与 RangeSliderImpl 把 onSizeChanged 放在 padding 内。每边 4 DIP 分别取整后扣出可用空间，
环在核心外绘制。仅当物理核心宽高变化时，传给轨道的两个尺寸再扣一次总 padding，按合计 8 DIP 取整。
因此 48 DIP 横截面下 4 × 44 变为 4 × 40，轨道收到的轴向尺寸为 −4 DIP。80 DIP 时核心未变，轨道仍收到 4 DIP。
两者都用实际核心定位。原生 Track 保留轴向输入密度，Range 状态按参考端使用回报尺寸更新 min/max。
布局直接传给画笔，移除了每次绘制时的视觉树搜索。回退可还原本批测量及回报逻辑，保留测量探针。
Range 的原生自动化和焦点目标仍是核心 presenter。内容的 hover 命中盒保持核心尺寸。固定 Slider.kt 把语义挂在焦点 padding 之内。`slider.focus.range` 比较 SemanticsNode 的未裁剪位置和尺寸与 AutomationPeer.GetBoundingRectangle。四倍缩放下 48 DIP 高度中，活动端 24×40，另一端 24×44，焦点切换后互换。左右方向、自定义和紧约束共 60 次观测的 120 个节点边界相同。分数缩放的水平扩展见[决定 §82](../../../../docs/DECISIONS.md#82-线形进度和范围滑块的语义边界本轮授权)。系统读屏软件的实际框选仍未验证。
轨道先给各端 thumbTrackGapSize 加焦点 padding，再判断是否大于零，因此原始 gap=0 时仍要计入半拇指宽。自定义 Track 也在焦点变化时重新绘制。
共享呈现器增加内部交互源接入，不增加公共 API；源替换、卸载及 focus mode 切换清理独立动画收藏器，见共享决定 §1。
真实桌面、触屏/触控笔、原生屏幕阅读器、平台 numpad 映射未经完整验收；
旧自动化证据来自 Windows Skia headless，不推广到实际 OS 客户端。

双端矩阵分别覆盖水平/垂直/区间、连续/离散、启用/禁用、LTR/RTL、边界、主题、
颜色、尺寸、圆角、Centered、自定义 Thumb、程序赋值、键盘/拖动与中断。
单值已接受的原生差异和不可比较字段仍会被报告，不能把 self-test 执行完成当成全量匹配。

`range-slider-interaction` 的 release-jump 在两端及两个方向的事件序列、数值、几何和 Label 挂载状态一致。
hover、release 两帧的 Label 内容在本地已经画出，Core 尚未显示。
Core [Popup.skiko.kt](https://github.com/JetBrains/compose-multiplatform-core/blob/81dc27113bb08670ce8db88a70bdb2bff2328c06/compose/ui/ui/src/skikoMain/kotlin/androidx/compose/ui/window/Popup.skiko.kt#L476-L521)
在锚点完成放置前以 alpha=0 布局。该栅格时序与标签是否已挂载分开验证。
在 `disable.start.ltr` 与 `disable.end.rtl` 中，禁用与随后释放时两端交互事件序列相同，
Label 挂载状态仍相反。原生禁用同步结束 hover 和拖动，释放时重新命中 Thumb。
Core 在禁用重组期间取消手势，下一轮移除弹层后合成鼠标移动。两端在 exit 时重新一致。
此处的提交先后与单值 Slider 的原生数值决定分开处理。

### 生命周期与帧提交（本轮授权）

原有 focus 的末次采样停在换源帧，曾据此推断 Core 永久保留 Focus。加入
`range-slider-interaction.phases.{focus,source,disable,disable-rtl,drag,release-jump}`，保持父级、标签、拇指的赋值顺序，
额外记录请求后、提交后和下一空闲帧。实际 Unfocus 仍向原始源配对发送，下一帧已恢复绘制宽度。
拖动换源没有收到 Cancel 的分支仍按上文保持活动身份。两个结论不能混用。

Avalonia 在禁用、换源的属性回调内立即通知原源，释放捕获并同步更新公开状态，支持调用方重入。
按固定 Core 重组时清理旧节点的顺序，只对这样的结束事件标记 FromComposition。
SliderThumb 保持缩窄到下一组合帧，TooltipLabel 同帧移除标签。自定义与默认内容各自收集交互；
父级不再反复写回自己的状态，否则离开期间收到的按压会错误传给重挂的默认拇指。
更换另一端源不清理当前端。卸载直接清空，挂起任务跟随作用域迁移。

原始 disable、focus、detach、external 的两端定向样本全等。插入空闲帧后，禁用时原地松开不再进入悬停；
未插空闲帧时，标签关闭导致布局重算，仍可重新命中。请求到提交之间的原生位置、禁用颜色或事件计数可先改变。
保留此窗口内的同步读数，延后整个输入过程会打破已有的取消、换绑与完成回调顺序。
回退可分别撤销重新命中调度和清理事件的呈现时序，沿用原始探针复查。

## 4. 验证入口

`LegacySliderTrackTests` 覆盖原生输入/刻度、无离散圆角补偿、Range 槽状态替换与重挂、Token 和只读绘制。
`LegacySliderTrackCases.cs/.kt` 的 `legacy-slider-track` 通过真实旧 Track 重载验证连续/离散、单值/范围、
空范围/端点、禁用、RTL、半透明叠加及动态状态/颜色/方向/重挂；不以现代 gap=0 作为参考。
命令：`./tests/VisualParity/parity.ps1 self-test -NoRestore --family legacy-slider-track`。
原生纵向复用的行为有 headless 覆盖，固定上游没有该旧重载的纵向对照入口；真实桌面输入仍未经验证。
`SliderAppearance.InteractionSource` 可与 TooltipLabel 共用。`SliderThumbPresenter` 观察原生 Focus、`:pressed`、Thumb Drag 和 capture lost，将配对事件发布到
可选公共源，默认 Thumb 直接消费该源。自定义 Thumb 没有接入源时仍由 presenter 转发 hover，避免默认 Thumb 重复发布。
交互源不改变原生数值、捕获、键盘或完成回调决定，不替代外部调用者配对其自发事件。
禁用、换源和卸载取消本适配器产生的 Press/Drag/Focus；换源不向新源重放原生焦点。
外部 Focus 驱动上游 `collectIsFocusedAsState` 对应的轨道间距和环；Thumb 继续保留固定上游换源时已收集的活动列表。
AndroidX 与 Core 固定 `Slider.kt` 的 ThumbContent、Focus collector 一致；原生事件开始时机仍受上述已接受输入边界约束。

`NativeSliderInteractionTests` 覆盖共享 Label、横纵反馈、不改值、不改原生焦点、源替换、禁用、卸载及事件配对。
`NativeSliderSourceCases.cs/.kt` 的 14 个双端用例采集外部重叠事件、取消、焦点、换源、禁用及真实拖动的实际图像、值与 Label 呈现。
外部源的布局、值及 Label 读数与真实拖动分别比较。焦点用例揭示紧约束边界：
固定 48 DIP 横截面约束会使 Core padded Thumb 的核心被压缩，而当前 native Track 核心仍保持 44 DIP，
其焦点环和轨道间距因而不同。已查看实际原图，并核对固定 SliderImpl 的 padding/onSizeChanged 路径；
此前较宽松尺寸的环用例通过不代表该约束分支通过。该差异尚未接受。
横向与纵向 cancel 场景的 start 帧，两端都已挂载 Label，仅本地已画出内容。16 ms 起均相等或在容差内。
真实拖动保留上文的数值差异。Label 显隐按 [TooltipLabel 的提交规则](../Tooltip/INTERNALS.md) 单独验证。
`pointer` 在同一帧悬停并按下，尚未安装的 popup 不接收外部按下，两端均从 start 显示至 end 前。
`pointer-after-hover` 先提交悬停再按下，两端均只在 hover 挂载标签，start 关闭后拖动也不会重开。
横纵两向这四例的结构化差异均只剩 change 至最后一帧的实际值。首次挂载时的标签绘制以及滑块周围仍有栅格差异。
`slider` 的 focus 场景对照进入/退出、hover 后失焦、模式切换、端点切换及零间隙。原生 RTL 的有序角点随坐标系镜像，外接矩形可一致。

`NativeSliderSourceCases.cs/.kt` 同时采集状态的轨道尺寸、实际图像、值与 Label 呈现。
横纵各测 48 和 80 DIP，52 帧逐像素一致。Range 的 tight、tight-custom、zero-gap 共 30 帧在原容差内。
真实拖动两例此前在同帧 hover→down 时先打开再关闭标签。
[TooltipLabel](../Tooltip/INTERNALS.md) 改为按帧提交后横、纵各 13 次实际挂载读数均一致。
本轮授权修订原生鼠标聚焦的绘制。以前平台自动聚焦还会留下半宽 Thumb 和额外间距，指针松开并移出后仍可复现。
保留原生 IsFocused、交互源 Focus/Unfocus、Thumb.Interaction 和键盘事件。HasVisualFocus 只排除当前原生 Slider
在指针模式下自己产生的首次焦点。键盘和外部 Focus 保留。回退时恢复旧的焦点集合及绘制条件。
原生拖动的值仍遵循既定契约。固定 240 DIP 场景中位移 24 DIP，Core 容差扣除后为 0.35116526，
Avalonia 按原生轨道密度为 0.35169492。双端 pointer 仍报告不同。缩放 4 倍时轨道边缘相差约半个物理像素，
拖动前横纵各 5 帧一致。`native-slider-source.pointer.reset.{horizontal,vertical}` 仍记录原始拖动值，
释放后给两端都写 0.375，横纵各 4 帧逐像素一致。
`slider-focus` 对照进入/退出、hover 后失焦、模式切换、端点切换及零间隙。原生 RTL 的有序角点随坐标系镜像，外接矩形可一致。

- [控件测试](../../../../tests/Material3Expressive.Tests/SliderTests.cs)：原生模板对照输入/事件顺序、绑定、程序/自动化赋值、Token、几何/不规则刻度及完整 Range 状态、自动化、重合/取消手势。
- [交互源测试](../../../../tests/Material3Expressive.Tests/RangeSliderInteractionTests.cs)：滚动容器中的原始触摸、阈值边界、端点配对、重叠身份、生命周期、回调重入、遮挡和 Label 组合。
- [Avalonia 双端用例](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/SliderCases.cs) /
  [Compose 双端用例](../../../../tests/VisualParity/reference/src/main/kotlin/cases/SliderCases.kt)
- `slider.dynamic.range.integer-ticks`、`near.*`、`merge-tap.*` 采集整数刻度、相邻端点选取和合并后重新点击的数值、回调次数、几何与截图。
- `range-slider-interaction` 记录真实输入的完整交互序列、Label 几何与截图。`range-slider-restore` 核对恢复边界和重新吸附。
- [Catalog](../../../Material3Expressive.Catalog/MainWindow.axaml) 提供真实内容组合；其事件处理见
  [MainWindow.axaml.cs](../../../Material3Expressive.Catalog/MainWindow.axaml.cs)

从仓库根目录执行，环境与结果分类见 [VisualParity](../../../../tests/VisualParity/README.md)：

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj -c Release --filter FullyQualifiedName~Slider
./tests/VisualParity/parity.ps1 self-test --family slider
```
