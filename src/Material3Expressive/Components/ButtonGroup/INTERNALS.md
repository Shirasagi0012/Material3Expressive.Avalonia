# ButtonGroup 实现说明

使用方法见 [README](README.md)。默认逻辑依据为 AndroidX
`919e948eaa351c590e7e6fc89d4014fad7a6e78c`，桌面参考为 Compose Multiplatform Core
`81dc27113bb08670ce8db88a70bdb2bff2328c06`；两端固定 `ButtonGroup.kt` 内容相同。
固定版本身份见 [upstream-baseline.json](../../../../docs/upstream-baseline.json)。

## 结构与源码依据

Material3 路径前缀为 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/`。

| 上游符号 | 本地职责 |
| --- | --- |
| `ButtonGroup`、`ButtonGroupMenuState` | ButtonGroup.cs：ItemsControl、配置属性、菜单状态及指示器接入 |
| `ButtonGroupScope.clickableItem/toggleableItem/customItem` | ButtonGroupAction、ButtonGroupToggleAction、ButtonGroupCustomItem：两种呈现及操作职责 |
| `ButtonGroupMeasurePolicy` | ButtonGroupLayout.cs：固有测量、权重、可见前缀、邻项压缩与排列 |
| `EnlargeOnPressNode`、`waitUntil` | ButtonGroupWidthMotion.cs：共享交互观察、Float Animatable、短按等待及中断 |
| `ButtonGroupDefaults` 的可配置数据、`tokens/ButtonGroupSmallTokens.kt`、`tokens/ConnectedButtonGroupSmallTokens.kt` | ButtonGroupTokenSource、组件 Token 和 ButtonGroup.axaml |
| `ButtonGroupDefaults.OverflowIndicator` | ButtonGroupOverflowIndicator，复用 TooltipBox、PlainTooltip、Filled IconButton 和固定 MoreVert 矢量路径 |
| connected shapes | 基于现有 ToggleButton 的首、中、尾主题，继续消费 MaterialButton / ToggleButtonAppearance 形状属性 |

`ButtonGroup` 的模板包含项目 ItemsPresenter、指示器槽和 DropdownMenu。每个项目有可隐藏的外层槽，
槽内是实际 descriptor 与 Button / ToggleButton / 自定义内容。只隐藏槽，保留内容用于下一次固有测量。
菜单消费后缀的独立内容，不自动把自定义菜单动作解释为关闭请求。

固定两端的 ButtonGroupDefaults.OverflowIndicator 允许独立传入菜单状态、形状、颜色及交互源。
`ButtonGroupOverflowIndicator` 将 MenuState 显式绑定到内部按钮，
Group 继续拥有自己的状态。禁用只传给按钮，工具提示仍可接收 hover。
本轮授权把独立的选表逻辑移至[共享桌面翻译](../../../../docs/ARCHITECTURE.md#桌面翻译)。
原 CultureInfo.Parent 会跳过 zh-Hant-TW 对应的 zh-TW，现随固定 Core `localeTagChain`
处理脚本与地区。`ButtonGroupStrings.json` 随其他表由同一个脚本校验，84 组原文不变。
`Description` 覆盖仍优先，若需回退可整批还原原资源、项目项和转换器。
MoreVert 保留 24 × 24 的矢量坐标，外层 Viewbox 按 `Comp.IconButtonSmall.IconSize` 缩放完整图标，
在 Standard 和 Compact 下分别为 24 和 18 DIP，与 Filled IconButton 的尺寸同步。

`ButtonGroupTests` 覆盖状态替换、真实点击、禁用颜色、源、轮廓及译文恢复。
`button-group-indicator` 观测布局、开闭状态、真实无障碍名称和状态转换图像。
本轮授权保留 Avalonia 按 UI 语言选择回退字体。固定 Core 的 SkikoParagraphBuilder 配置字体及字重，
没有将界面语言传给 Skia 的段落文字样式。Avalonia 12.1.5 的 FontManagerImpl 在无显式文化时
使用 CurrentUICulture。在本机 Windows 上，两端独立调用 Skia 的字符匹配都得到以下结果。

| 回退语言 | 字符 `更` 的匹配 |
| --- | --- |
| 未指定 | Microsoft YaHei UI |
| zh-TW | Microsoft JhengHei UI |

原 `dynamic.disabled-cut` 的文本是 `更多選項`，实测本地字形用 Microsoft JhengHei UI。
320 ms、464 ms 仍有字形差异。新增 `dynamic.disabled-cut.unlocalized-fallback` 只在测试中把
Skia 无语言标签的匹配追加到同一 Roboto 主字体。保持 zh-TW、整图和容差，6 个样本均在容差内。
3 组英文各 6 个样本在容差内，5 组的布局、名称及菜单开闭读数都一致。
产品代码保留地区字形，应用可在主题中给 BodySmall 指定字体序列。删去补充探针即可回退，不影响原用例。

配置路径只有 `TokenSource → XAML 主题绑定 → Avalonia 属性 → 布局/动画/绘制`。
例如默认 SpacedBy(12) 经 Comp.ButtonGroup.HorizontalArrangement 绑定到同名属性，布局将其 Spacing 按物理像素取整。
运行中的扩宽进度是 Float Animatable 状态，不回写 ExpandedRatio、CompressionLimit 或 Width。
1 秒等待上限是上游算法常量，不作为主题默认值另建配置入口。

固定两端的 `ButtonGroup.kt` 从 [ButtonDefaults](../Button/ButtonDefaults.cs) 读取普通和带图标按钮的
内边距，默认压缩上限取末侧宽度，两者均为 24。三项 Token 只共享默认来源，局部覆盖仍彼此独立。

## 布局与动画不变量

无权重项目先查询固有宽度，权重项目分享剩余空间并分配舍入余数；只有放不下完整内容时才预留指示器。
保留最前面的可见前缀，后续项目进入菜单。上游测量期间固定的三个行为均保留：

- 行高只取已放置项目，不把指示器高度算进行高；全部溢出时可以为零。
- 边界处预留间距可能使返回的真实行宽大于约束。Avalonia 会截断 DesiredSize，因此布局保存真实行尺寸，
  以物理像素整数除法重现 Compose apparentToRealOffset，并在受限外框内居中排列真实行。
- 只有一项可见、但还有隐藏项目时，首项仍可从隐藏的下一项取得压缩额度。

这些是固定源码行为，不是本地修正后的新规则。RTL 使用 Avalonia 子树镜像，对应 Compose 的逻辑排列和 placeRelative。
邻项压缩按项目顺序操作同一个宽度数组，不能并行按初始宽度分别计算。

扩宽用 FastSpatial Float spring。按下启动到 1 的动画，松开保留仍在运行的扩宽，先等待一帧，
再等待进度严格大于 0.75 或帧时间严格超过 1000 ms，之后收回到 0。重按取消等待/收回，复用当前值与速度。
更换 PressSource 取消旧观察和任务，保留 Animatable；移除项目、模板或窗口时释放自己的子作用域。

<a id="本次确认的适配"></a>

## 已确认的适配

2026-10-16，维护者确认项目式 API：Action、受控 ToggleAction 和 CustomItem；自定义项目显式指定 PressSource，
复用本库已有共享交互状态，不建立第二套 InteractionSource。受控切换只发布 CheckedChangeRequested，
按钮与普通菜单项都调用相同操作，再由调用方更新状态。

同日维护者要求默认值沿用 TokenSource，明确不采用 ButtonGroupDefaults；圆角和间距经主题提供，
普通实例属性与 Style 可以覆盖。

上游会分别构建按钮与菜单图标。`ButtonGroupAction` 的两个呈现位置各用 `IconTemplate` 创建实例。

半像素处的按钮内容居中沿用原生布局。该适配只涉及内容的位置。

菜单状态本身、命令执行、布局算法、动画持有者不放进 TokenSource。现有 Button、ToggleButton、IconButton、
Surface、Tooltip 和 DropdownMenu 的基础实现继续按各自维护说明与共享决定执行。

内置 Action / ToggleAction 对齐固定上游 `Text(maxLines=1, softWrap=false, overflow=Visible)`。
两者共用组件内 ButtonGroupLabelTemplate：原生 TextBlock 的 MaxLines=1 / NoWrap / 无省略，
且不在文字节点裁剪；保留父 Button Surface 的裁剪。不能截断 Label 数据，否则菜单会丢失原文。
其他按钮的标签规则见[Button 的布局与内容边界](../Button/INTERNALS.md#布局与内容边界)。

<a id="本轮双端验证记录"></a>

## 验证与边界

单元/headless 入口：[ButtonGroupTests](../../../../tests/Material3Expressive.Tests/ButtonGroupTests.cs)。
其中显式换行覆盖 LF、CRLF、Unicode 行分隔符、动态 Label 和菜单原文；文字像素按当前
VisualParity AUTHORING 的范围暂不纳入，不能从这些行为测试推断双端文字绘制一致。
双端入口：[Avalonia cases](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/ButtonGroupCases.cs) /
[Compose cases](../../../../tests/VisualParity/reference/src/main/kotlin/cases/ButtonGroupCases.kt)。

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj -c Release --filter 'FullyQualifiedName~ButtonGroupTests|FullyQualifiedName~ButtonGroupInteractionSourceTests'
./tests/VisualParity/parity.ps1 self-test --family button-group
./tests/VisualParity/parity.ps1 self-test --family button-group-source
```

用例覆盖固有尺寸、有限约束、权重、全部排列、逻辑间距对齐、RTL、connected 状态，以及按压、快速释放、
取消、禁用、重按、零扩宽、压缩上限、单项可见、菜单打开/关闭/反向和动态调整空间。
场景自行调用真实上游组件，没有复制算法生成参考结果。
动态项目两端用普通外层内容宿主观察实际分配，避免把 Compose Button 内部未受限的最小交互节点尺寸
当成外层分配；颜色输入固定为相同 ColorScheme，排除配色生成器差异。

`ButtonGroupCustomItem.InteractionSource` 对应 `ButtonGroupScope.animateWidth(InteractionSource)`，
复用 Foundation 的 MaterialInteractionSource。显式源优先于 PressSource，后者保留真实控件状态的既有入口。
每次订阅持有独立 Press 列表，按对象身份移除一个匹配开始；每个事件都映射到列表是否非空，再去重。
因此换源后的第一个 Hover / 未匹配结束也会提交 false，遵循上游，而非只处理 Press 事件。
外部源替换复用现有 NextFrameAsync + 组合阶段调度：旧动画先采样提交帧，再取消运行与等待、
更换订阅并保留 Animatable 值。连续替换只提交最后一个源，待提交时卸载会取消任务；
首次挂载和 `PressSource` 控件桥直接连接。

行为入口 `ButtonGroupInteractionSourceTests` 覆盖多按压、快速释放/重按、换源、禁用、PressSource 回退与重挂。

任意多指交互源、任意 Compose Shape、文字栅格、OS 屏幕阅读器及实际桌面双端体验未经完整验证。
公开 Action 使用现有原生 Button 键盘入口；原生 Enter 与 Compose 的激活时机边界见 Button 的维护说明，
不能用本套件的指针用例证明键盘完全一致。

本轮授权将 `connected` 的模板选色交给[共用按钮逻辑](../ToggleButton/INTERNALS.md)，
两方向的释放帧已对齐。受控项的请求与原生状态读取仍然同步。

`button-group.dynamic.ltr.repress` 同端重放时，固定 Core 的 160 ms、二次释放、400 ms 图像有波动。
两次独立捕获分别有 233、206、114 个像素变化，最大通道差均为 1，Avalonia 同端与两端额外读图均稳定。
固定 `CommonRipple.kt` 对 `MutableScatterMap` 中同时存在的波纹逐个绘制，没有稳定的叠放次序承诺。
这些数据不能证明每次波动都由绘制顺序引起。继续保留严格的自检失败，未修改参考端或容差。自定义内容的固有尺寸取自 Avalonia 自然测量。
<a id="2026-11-09-任意水平-arrangement"></a>

### 水平排列

固定 ButtonGroupMeasurePolicy 使用同一 Arrangement 的 spacing 分配权重和溢出，再调用 arrange 放置按压调整后的可见项目。本地由 MaterialHorizontalArrangement 提供。
保留权重、溢出、邻项压缩和指示器 placeRelative(shownItemSpace) 的独立位置：不把指示器塞入 Arrangement 数组。
共享排列输出物理坐标，在 Avalonia RTL 子树镜像前转回局部坐标。默认仍为主题提供的 SpacedBy(12)。

破坏性迁移：枚举常量改同名共享静态值；Spacing/SpacingAlignment 改 SpacedBy 参数；Spacing Token 合并进
HorizontalArrangement Token。完整调用方式见 README。

固定宽度触发溢出时，参考端 `ButtonGroup.kt` 可能以 `minWidth > maxWidth` 创建 Constraints 并抛错。`button-group.static.arrangement.absolute-spaced.false.100.none` 保留该参考端复现；自然宽度的 `button-group-arrangement-sizing` 单独覆盖排列。

### 可见项目的分配（本轮授权）

固定 AndroidX 和 Core 的 `ButtonGroupMeasurePolicy` 在权重和按压重分配完成后把
`minWidth` 与 `maxWidth` 都设为该项目的宽度，继承行的高度上下限。自定义内容直接参与测量。
溢出指示器单独装在不传最小值的 Box 中。旧实现只限制项目外框，另用继承属性和
`IButtonHeightHost` 让直接承载的 Material 按钮读高度；显式居中的原生子项仍可能溢出或过小。

[双端用例](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/ButtonGroupCases.cs)的 `explicit.minimum`
在原来都高 64 的项目内测到首项实际内容 Core 高 64、本地高 24。`explicit.weight` 在 241 DIP 宽、
16 DIP 高度上限、4× 密度时得到 36.25、72.25 和 108.5 DIP 三个宽度，覆盖缩小和放大。
本轮按[决定 §66](../../../../docs/DECISIONS.md#66-直接内容的尺寸约束本轮授权)把分配直接交给可见项目，
由模板根按钮或呈现器向直接内容传递。原生控件的 `MeasureOverride(Size)` 仍接收上限，
最小尺寸通过布局属性参与。实现 `IConstrainedLayout` 的子项通过 `ConstrainedMeasure.Measure` 接收完整约束。
最小值清零时改用 `Size` 重载，即使上限不变也恢复原生模式。`ConstraintBox` 由
`PropagateMinConstraints` 决定是否继续传递。两条路径都保留绑定，无须创建预测树。
计算无权重项的固有宽度之前先解除上次分配，避免旧宽度进入下一轮计算。
已分配的宽度等于自然宽度且项目无权重时，Avalonia 保留无界横向测量，仍按同一物理宽度排列。
原因是同宽的上下限会遮蔽后续自然尺寸变化，框架无法通知组重新分配。回归先取消权重，再把
内容从 53 缩到 21、扩大到 74，最后切回带权的 12 DIP。按压改宽和带权项目始终接收精确宽度。
这项适配的可观察边界是自定义 MeasureOverride 能在自然宽度状态看到无界上限。

`ButtonGroupTests` 覆盖直接内容、嵌套居中、按钮表面、完整约束、清零、按压和重新分配。
回退该批可恢复局部分支和原生居中。需要保留小内容时用[内层容器](README.md)承载。
