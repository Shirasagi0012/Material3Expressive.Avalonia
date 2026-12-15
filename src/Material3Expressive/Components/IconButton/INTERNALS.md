# IconButton 实现说明

使用方法见 [README](README.md)。普通四种外观及两个 Vibrant 入口共享 IconButton 类与 ButtonLayout/Surface，Symbol 是默认模板的内容入口。

## 固定上游与本地入口

基线身份见 [upstream-baseline.json](../../../../docs/upstream-baseline.json)：AndroidX
`f3ed195f0c9ef9eafe437351d974c9ec49ecc2ea`（Material3 `1.5.0-alpha27`）为默认逻辑依据，
Compose Multiplatform Core `a9e47e8aa04c95cfe572ab4297c770f3cbfb234e`（`v1.13.0-alpha01`）
为桌面平台依据。组件源为 [IconButton.kt（AndroidX）](https://github.com/androidx/androidx/blob/f3ed195f0c9ef9eafe437351d974c9ec49ecc2ea/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/IconButton.kt) / [Core 固定提交](https://github.com/JetBrains/compose-multiplatform-core/blob/a9e47e8aa04c95cfe572ab4297c770f3cbfb234e/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/IconButton.kt)，
路径前缀为 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/`。
不要用上游 HEAD 替代固定提交，也不要把当前实现直接视为一致性或设计授权的证明。

默认值还需核对固定上游 `IconButtonDefaults.kt`；普通与 vibrant helper 不能混用。

| 上游职责 / 关键符号 | 本地职责 |
| --- | --- |
| `IconButton` / `FilledIconButton` / `FilledTonalIconButton` / `OutlinedIconButton` | [IconButton.cs](IconButton.cs) 的 Button 派生类与 [IconButton.axaml](IconButton.axaml) 四种主题 |
| `IconButtonDefaults` 颜色、尺寸/形状与 outline 默认值 | IconButton.cs 的尺寸/四外观 TokenSource、[Token 入口](../../Tokens/MaterialTokens.Comp.IconButton.cs) |
| XS/Small/Medium/Large/XLarge IconButton Token | 尺寸 class、MaterialSymbol 模板部件与 [ButtonLayout](../Button/ButtonLayout.cs) |
| fixed shape / pressed shapes 与 `AnimatedShape` | MaterialButton.PressedCornerRadius → MaterialSurface → 共享 AnimatedCornerRadius |
| clickable/indication | 原生 Button 负责激活，共享 MaterialInteractionController 负责反馈 |

## 配置流与覆盖优先级

尺寸与四外观 TokenSource 保存基线/系统 Token 引用；IconButton.axaml 把它们接成主题默认配置。
共享 [ButtonThemeProperties](../Button/ButtonThemeProperties.cs) 承接尺寸和禁用条件的候选，
公开 Background/Foreground、描边、CornerRadius 及 XS Width/Height 通过主题级绑定消费。
条件选择器不直接把普通用户 Style 覆盖掉；Style、绑定与局部值仍由 Avalonia 形成有效配置。
ButtonLayout 和 MaterialSymbol 只消费模板传入的尺寸，不再读取另一份组件默认值。

XS 的 32 DIP 是主题选出的 Width/Height 默认值；普通 Style 可以改成 44，清除局部值后再按当前
class 和资源恢复。ButtonLayout 的共享 48 DIP 留白来自 `Comp.Button.MinimumInteractiveSize`，
容器宽高仍由 IconButton 自己的尺寸 Token 提供，不能误用普通 Button 的 58 DIP 容器最小宽。
资源、主题或挂载作用域改变时保留实时 Token 绑定；形状动画的当前呈现不写回配置属性。
ambient 颜色的选择与迁移见下方的颜色与缓存决定。

## 模板与布局不变量

显式 `MaterialButton.Shape / PressedShape` 和 `IconToggleButton.CheckedShape` 进入同一个 Surface。
固定 IconButton.kt 的 isCornerBasedShape / shapeByInteraction 分支在当前切角族复用原圆角播放器：
按压优先、checked 次之，保留第三目标捕获、反向速度、百分比尺寸和 key(shapes) 重建。普通路径
直接切换，同时按 Core ripple(focusRingShape) 重新建立 indication，不重放旧按压。原圆角 API 保留。
默认未设置显式 Shape 时仍沿原流程；自定义路径不参加任意几何 morph。
新增验证为 `ButtonShapeApiTests` / `IconToggleButtonTests` 以及双端 `material-shape.*.icon-*`：
六种动作主题、四种切换主题、RTL、按压反向、百分比缩放与第三目标。Catalog 主窗口演示两类入口。

Vibrant Standard 持有完整模板和原有颜色 Token 配置，普通 Standard 派生后改用 ambient；
Filled/Tonal 及两种 Outlined 入口以 BasedOn 修改颜色/描边，隐式主题为普通 Standard。
Surface 内部同时提供 IconButtonSymbol 与原生 ContentPresenter。非空 Content/ContentTemplate 选择自定义内容，沿用原生逻辑内容管理与自然尺寸。依赖 Symbol 的调用方应清除这两个属性以恢复字体图标。
`IconButtonContentTests` 与 `icon-button-content` 覆盖十种主题的内容替换、尺寸、按压与变形。
内部 IconButtonSymbol 继承 MaterialSymbol 的绘制及 StyleKey；它局部对应 Compose `size(iconSize)` 的两轴独立约束，
使用 MaterialSymbol.DefaultSize 而不是会溢出父约束的原生 Width/Height，不改变通用 MaterialSymbol 的正方形测量约定。
Symbol=None 保留真实模板与测量，不应通过删除部件模拟空图标。
Surface 通过 TextElement.Foreground 重新接入 owner 内容色，防止自身隐式主题遮蔽图标色。
状态选择器顺序 hover < focus-visible < pressed，只选墨色，透明度/ripple 时序仍归共享控制器。

尺寸采用 32/40/56/96/136 DIP 容器高度、20/24/24/32/40 DIP 图标。
WidthOption 的宽度由图标尺寸加所选两侧间距组成；Uniform 保留固定上游把 LeadingSpace 相加两次的表达。
IconButtonThemeProperties.ContainerWidth 是主题内部候选，ButtonLayout 与 XS 外层 Width 消费同一值。
Small 保留已确认的最小 48 DIP 外层；其非 Uniform 的 Compose 对应调用为
`Modifier.minimumInteractiveComponentSize().size(IconButtonDefaults.smallContainerSize(widthOption))`，
与上游窄按钮样例的布局组合一致。其余尺寸沿用原来的 size helper 约束。
Small 默认容器 40、外层 48；XS 通过 owner Width/Height 的主题默认 32 约束，对应上游 size(32dp)。
ButtonLayout 持有默认容器尺寸而非写 owner MinWidth/MinHeight，不能用公开最小值重建布局。
受限布局要保留正常容器与外层的分别取整；说明与确认范围见
[最小交互布局](../../../../docs/DECISIONS.md#最小交互布局与工具栏对齐读数)。

默认固定形状；显式 PressedCornerRadius 或 opt-in morph class 才启用按压目标。
square / morph 与尺寸 class 组合后分别选择 ContainerShapeSquare、PressedContainerShape 和
SelectedContainerShapeRound/Square，选中形状保留上游 round/square 互换关系。
条件样式只修改内部候选，公开配置通过主题 Setter 绑定消费，所以普通用户 Style、局部值、
可空目标的显式 null 都能覆盖；移除 class 后恢复默认。所有配置仍实时跟随 Token。
共享形状的反向、第三目标和生命周期细节见 [Button 维护说明](../Button/INTERNALS.md#交互与动画职责)，
替换模板时不得留下旧 Surface 交互或动画绑定。

## 已确认的选择与未解决问题

组件决定的原始依据见[固定提交中的记录](https://github.com/Shirasagi0012/Material3Expressive.Avalonia/blob/cbbd37e1f85ea992287108235a707b8d87bf30eb/src/Material3Expressive/Components/IconButton/README.md)。

2026-10-03 确认的固定圆角+可空按压目标同时覆盖四种 IconButton 主题，原因、原始确认及边界见
[Button 组件决定](../Button/INTERNALS.md#固定圆角加可空按压目标)。
原生 Enter 按下激活按[共享键盘职责](../../../../docs/DECISIONS.md#共享交互反馈与键盘激活职责)接受，
焦点/elevation 与 indication 关系按[Core Desktop 焦点](../../../../docs/DECISIONS.md#core-desktop-原生焦点反馈)。

2026-10-11 为 AppBarRow / AppBarColumn 补齐 Standard IconToggleButton，维护者确认采用
Symbol + 受控 IsChecked / CheckedChangeRequested。继承 IconButton 模板与共享输入反馈，
状态请求不自动写回；普通颜色沿用 ambient，选中 Primary，禁用替换 alpha，遵循上游
IconToggleButtonColors.rememberUpdatedState，不添加颜色过渡。独立 peer 暴露 Checkbox / Toggle。
AppBar 项目的一般图标槽使用 Icon / IconTemplate，不扩展独立 IconButton 的 Symbol 合约。
验证见 AppBarOverflowTests 和 `icon-toggle-button`。

Filled / Tonal toggle 的六槽颜色定义在独立 IconToggleButton TokenSource，避免误用普通 ToggleButton
的禁用内容色（后者是 OnSurfaceVariant）。选择顺序为 disabled → checked → unchecked，匹配
IconToggleButtonColors 的 rememberUpdatedState；颜色没有动画。两者的状态层取实际 Foreground；
Standard 继续取 provider 外的 ambient 内容色。无伪类与有伪类的样式分开，避免普通匹配遮盖触发优先级。
`CheckedCornerRadius` 是可空组件属性；模板向已有 ButtonSurfaceState 提供选中状态和形状，
仍由 Surface 处理 pressed > checked > resting、DefaultEffects、目标中断及模板/挂载清理。

Vibrant 切换主题对应固定 `IconButtonDefaults.iconToggleButtonVibrantColors` /
`outlinedIconToggleButtonVibrantColors` 与 `outlinedIconToggleButtonVibrantBorder`。
`IconToggleButtonTokenSource` 提供 Standard / Outlined 的六槽默认值，按 disabled → checked → unchecked
即时选择；独立主题继承已有尺寸、形状 collector、受控请求与 Surface 生命周期，不新增动画引擎。
Standard indication 仍在内容色 provider 之外，读取外部 ambient；Outlined 的 Surface indication 使用最终内容色。
选中时描边厚度为零，包括禁用选中态；未选中禁用描边替换 OutlineVariant 的 alpha。
固定 upstream 的 Outlined Vibrant helper 写入普通 Outlined 缓存而没有写回自身缓存；本地无这类全局缓存，
默认返回的六个颜色槽保持对应关系，不将该 helper 的跨入口缓存副作用扩散到组件状态。

**已实现但范围有限：** 静态 MaterialShape、CutCornerShape 同族按压/选中插值；任意路径之间不提供几何插值，按固定上游直接切换。
可选 InsetRing 通过 Surface 自动接入。`icon-button-focus` 覆盖普通四主题、两种旧 Vibrant 主题的
五种尺寸，以及 dark / RTL / wide / square 下的焦点反向；当前未覆盖全部形变中按压与焦点交织组合。
对应原始 Token 可以存在，不意味着模板已经消费或有公开入口。

普通 Standard/Outlined 内容色、禁用色及描边已按下方决定迁移到 ambient；所有尺寸仍使用
Small.OutlinedOutlineWidth，原始 Large/XLarge 2/3 DIP Token 保留供显式配置。

`icon-button` 的非帧属性变更会在两端不同的时刻呈现。`icon-button-source` 的换源、禁用和原生按压取消也需分别检查事件当帧与后续帧。`dynamic.clear-shape` / `change-shape` 用于检查 indication 的重建。
双端用例覆盖四主题×五尺寸、round/square、暗色/禁用、ambient 内容色、RTL、空 Symbol、
约束、非对称圆角、描边、固定/变形按压、取消、中断、运行时更改和键盘。
为隔离字体，仅在夹具将模板字体绘制部件换为继承 MaterialSymbol 的向量箭头，保留测量、StyleKey、
模板关联、原始 Template 优先级尺寸与前景继承。产品尺寸 class 仍控制图标布局，Compose 调用真实组件 API。
矢量不自动镜像；测试不能证明 Material Symbols 字形、字体镜像策略或真实桌面显示效果。

<a id="验证范围与历史观测"></a>

## 验证入口

- [控件测试](../../../../tests/Material3Expressive.Tests/IconButtonThemeTests.cs)：实际主题、四外观、禁用/主题切换、尺寸 class 和交互接入；[ButtonConfigurationTests](../../../../tests/Material3Expressive.Tests/ButtonConfigurationTests.cs) 检查普通 Style 优先、XS 尺寸覆盖和清除恢复；Token 默认值另见下方测试。
- [Avalonia 双端用例](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/IconButtonCases.cs) /
  [Compose 双端用例](../../../../tests/VisualParity/reference/src/main/kotlin/cases/IconButtonCases.kt)
- [Catalog](../../../Material3Expressive.Catalog/MainWindow.axaml) 提供真实内容组合；其事件处理见
  [MainWindow.axaml.cs](../../../Material3Expressive.Catalog/MainWindow.axaml.cs)

从仓库根目录执行，环境与结果分类见 [VisualParity](../../../../tests/VisualParity/README.md)：

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj -c Release --filter FullyQualifiedName~IconButtonThemeTests
./tests/VisualParity/parity.ps1 self-test --family icon-button
```

`IconButtonAmbientTests` / `IconToggleButtonTests` 覆盖 disabled 优先级、资源切换、用户覆盖、重挂、实际输入与 automation 请求。`icon-toggle-vibrant` 和 `icon-toggle-button` 的快速反向场景曾观测到 Core 重复捕获波动；应独立检查重复性。

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter 'FullyQualifiedName~IconButtonAmbientTests|FullyQualifiedName~IconToggleButtonTests'
./tests/VisualParity/parity.ps1 self-test --family icon-toggle-vibrant
./tests/VisualParity/parity.ps1 self-test --family icon-button-focus
```

[IconButtonTokenTests.cs](../../../../tests/Material3Expressive.Tests/IconButtonTokenTests.cs) 检查尺寸/颜色/描边 Token；
形状和 ButtonLayout 共享回归见 [Button 维护入口](../Button/INTERNALS.md#一致性边界与验证)。

<a id="2026-11-03-颜色与缓存决定"></a>

## 颜色与缓存决定

1. Outlined IconToggleButton 按固定 helper 的六槽构造逻辑实现，消除缓存调用顺序依赖。
   固定 AndroidX / Core 都读取 `defaultIconToggleButtonColorsCached`，却写入
   `defaultOutlinedIconToggleButtonColorsCached`；先调用 Standard 时可能得到透明选中容器 / Primary。
   本地明确不复制该缓存问题：未选中和禁用容器透明，未选中内容色为 ambient，禁用内容色替换 alpha，
   选中容器为 InverseSurface，选中内容色由 `contentColorFor(InverseSurface)` 决定。
   使用 `MaterialOutlinedIconToggleButtonTheme`；选中时默认无描边，禁用选中态同样无描边。
   这是已接受的固定上游语义修正，不是升级基线。双端新增用例显式传六槽颜色到真实上游组件，
   注明该修正边界，参考库及既有用例不改写。单元测试覆盖 Standard 先/后创建以及动态资源覆盖。
2. 普通 Standard（含隐式）/ Outlined 改用父级内容色；禁用时替换 alpha，Outlined 描边独立取父级色。
   原颜色 Token 契约迁移到 `MaterialVibrantIconButtonTheme` / `MaterialOutlinedVibrantIconButtonTheme`。
   依赖原 `Comp.StandardIconButton.*` / `Comp.OutlinedIconButton.*` 颜色覆盖的调用方需显式选择 Vibrant。
   普通用户 Foreground / BorderBrush / Background Style、Binding、LocalValue 仍优先。
   普通 Standard 状态层取 provider 外的 ambient；Outlined 与 Filled/Tonal/Outlined toggle 取有效 Foreground。
   颜色迁移不改变尺寸/形状 Token 或共享交互生命周期，也不替用户批准尚存的其他像素差异。

Outlined 选中内容色复用内部 `ContentColorFor` 的角色匹配顺序和 fallback；新增可选 BackgroundColor
绑定输入以直接消费 InverseSurface Token，避免用 disabled/用户覆盖后的实际 Background 推导默认选中内容色。
旧 BackgroundProperty 与 ambient 入口保持不变，未增加公共颜色框架。
内部 CheckedContentColor 候选经主题绑定使用，公开配置仍遵循 Avalonia 覆盖优先级。
ambient 颜色绑定显式观察 ISolidColorBrush.Color，父级替换画刷或修改可变画刷的 Color 都会更新；
转换器保留原有画刷输入支持，并接受颜色值，禁用 alpha 始终替换而非相乘。
仓内 Snackbar 的关闭按钮显式迁移到 Vibrant 基主题，保留原有候选与禁用 Token 契约；AppBar 的显式
Foreground 配置不受默认迁移影响。用法和调用方迁移示例见 [README](README.md#普通与-vibrant-颜色)。

双端普通图标夹具显式统一外层内容色：裸 Compose MaterialTheme/Box 的 LocalContentColor 默认黑色，
Avalonia Window 默认提供 OnSurface；用例在未指定 AmbientColor 时给 Avalonia 宿主黑色，防止比较不同输入。
带形变的 Outlined toggle 参考重载默认 vibrant border，因此显式传普通 outlinedIconToggleButtonBorder，
与本地普通颜色主题加 opt-in 形变的输入一致。未修改参考库、基线或容差。

<a id="2026-11-05-反馈色修复复验"></a>

## 当前验证

`icon-button` 的 content-ink 用例对照运行中替换、禁用及清除 Foreground，分别采集修改当帧与下一帧。`icon-button-source` 对照换源、取消和形状重建后的呈现；字体图标与 OS 辅助技术需另行验证。

### 原生颜色刷新的事件帧（本轮授权复核）

两份固定 `IconButton.kt` 在组合时读取可用状态、容器与内容色。Avalonia 的主题属性、外部可变画刷和伪类同步更新，
`IconButtonAmbientTests.FeedbackInkTracksItsLiveColorProviderThroughInputDisableAndReparent` 也直接读取更新后的反馈色。
保留这一契约，避免短暂遮盖调用方设置或在已禁用时仍显示可按压的原生控件。
对同一时刻尚未送帧的桌面参考，`content-ink` 修改、清除或禁用时可读到旧色。Filled、Vibrant Standard
的后续 192、336、416、576 和 800 ms 样本均在原容差内。最后两处原有的错误悬停已修复。
`icon-button-source.filled.fixed.disable` 的两处即时变化也在下一帧恢复一致。
这不改变应用接口。需要比较组合结果时，应同时保留即时与送帧后的两个读数。

## 外部交互源与形变生命周期

`InteractionSource` 为空时使用每实例内部源。原生 Button 拥有激活；源负责观察和反馈，不写 IsChecked。
按固定 `PressInteraction.kt.collectIsPressedAsState` 保存 Press 列表及对象身份，每次事件重新计算 bool。
源更换只重建列表，已记忆的 bool 保留到新事件；detach 取消原生开始事件、停止订阅并清理状态。
模板内部 `ButtonSurfaceState.IsPressed` 仅向 Surface 提供独立 collector 的值，未设置该内部输入的其他
组件仍用原来的 controller 聚合状态。该输入不改变公开 Button.IsPressed 或原生伪类。

新 indication 节点不能重建记忆中的 AnimatedShape。现有内部 ResetSourceIndication 增加可选
preserveSurfaceMotion，仅 IconButton 使用：结束旧 ripple/state-layer 动画和订阅，但保留 Surface
形状作用域、当前插值及速度；其余调用方的默认行为不变。中途换源的连续性有行为测试及双端动画采样。
固定形状与形变分支切换时清理形状 collector，保持上游静态分支不记忆按压的语义；
按住期间才打开形变不会重放旧 Press，波纹与原生按压仍按独立生命周期继续。
固定 AndroidX/Core 的 ripple 工厂都将 focusRingShape 纳入节点身份；key(shapes) 重建形状或
切回静态形状时，Surface 同步重建 indication、清除旧波纹，保留形状 collector 的独立状态。
首次形状配置不属于节点替换，不能清除挂载后刚收到的交互；重挂载会重置该初始化标记。
本轮授权按[交互源换绑决定](../../../../docs/DECISIONS.md#60-交互源换绑的提交时机本轮授权)处理按压与悬停。
原生按压的取消发生在换绑提交中，因此形状已有的一次目标提交就够了。再单独延迟会让
Tonal 的 128 ms 半径从 Core 的 12.478718 变成约 10.054415 DIP。外部按压采用独立记忆的
collectIsPressedAsState。换源后不重放旧按压，直到新来源首次发出事件才更新记忆值。
测试入口为 IconButtonInteractionSourceTests、双端 `icon-button-source`；Catalog TooltipDemo 展示与 Label 共享源。

反馈颜色取决于上游 `IconButton.kt` 中 indication 相对于内容色 provider 的位置：普通/Vibrant Standard 使用父级 ambient，Filled、Tonal 和 Outlined（含 Vibrant）使用实际 Foreground。自定义模板可将旧状态层 Token 绑定到 `Surface.StateLayerBrush` 以指定独立反馈色。
