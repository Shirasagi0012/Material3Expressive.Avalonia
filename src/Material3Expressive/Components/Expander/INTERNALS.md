# Expander 实现说明

## 标题

标题是 Expander 模板中的 `ToggleButton#ExpanderHeader`，使用内部键控主题 `MaterialExpanderHeaderTheme`
（与 Fluent 的 `FluentExpanderToggleButtonTheme` 对应）。保留 ToggleButton 是为了原生的 Space/Enter、
`:focus-visible` 与 `ExpanderAutomationPeer`。该资源键在 MaterialTheme 中可见，但不作为公共 API 记录。

标题内容的逻辑父级是所有者，但 Avalonia 的继承父级是承载它的 ContentPresenter。因此直接在标题 presenter 上设置
`m3:MaterialText.Style="{m3:Token {x:Static m3:MaterialTokens+Sys+TypeScale+BodyLarge.Style}}"`，经原生属性继承到达字符串生成的 TextBlock、HeaderTemplate 根元素或作为标题的控件，
且不影响内容区。标题元素上的局部 Style 或原生属性仍然优先（见 [DECISIONS](../../../../docs/DECISIONS.md#文字样式基于原生继承)）。
Compact 的标题最小高度和图标间距分别转引 `Comp.ListItem.OneLineHeight` 与 `Comp.ListItem.InternalSpacing`。内容所需高度超过下限时仍按实际高度布局。

## 箭头

箭头与 DropDownButton 共用 [`ChevronRotation`](../../Foundation/Rendering/ChevronRotation.cs)，由 `AnimatedDouble` 驱动。
Expander 把 `ExpandDirection` 经内部附加属性 `ExpanderHeader.Direction` 转给标题，标题主题按方向与 `:checked`
给出目标角度：Down 0/180，Up 180/0，Left 90/-90，Right -90/90（折叠/展开）。

## 内容区

内容区是 ComposeAnimation 的 `AnimatedVisibility`（`Visible` 绑定 `IsExpanded`），进入/退出声明按方向用样式设置，
锚定在标题一侧：Down 为 Top，Up 为 Bottom，Left 为 End，Right 为 Start（水平锚点随 FlowDirection）。
没有使用 Fluent 的 `IsVisible` 绑定，因为原生 IsVisible 会立即隐藏，无法播放退出动画。

AnimatedVisibility 带尺寸效果时按子元素自身的期望尺寸排列它（与 Compose 相同），Expander 的实际宽度传不进去，
比 Expander 窄的内容会停在锚点处。为了只在排列阶段拉伸、不抬高期望尺寸，模板用两层内部元素：

- `ExpanderContentHost`（`PART_ContentStretch`）包住 AnimatedVisibility。排列时把自身在交叉轴上的最终尺寸交给内层；
  测量时报告的期望尺寸扣除内层因拉伸多出的部分，所以 Expander 仍测量为 max(标题, 内容)，展开/折叠不跳变
- `ExpanderContentFill`（`PART_ContentFill`）是 AnimatedVisibility 的内容，期望尺寸取 max(内容, 宿主给出的交叉轴尺寸)，
  AnimatedVisibility 据此把内容排列为拉伸后的尺寸

宿主在 `ArrangeOverride` 中把交叉轴尺寸交给内层；只有该值变化时内层才调用 `InvalidateMeasure`，
Avalonia 的 LayoutManager 随后再执行一轮测量与排列。这一轮不会循环：

- 宿主报告的期望尺寸已扣除内层的拉伸部分，不依赖交给内层的值，所以宿主及其祖先的期望尺寸不变，
  父级给宿主的最终尺寸也不变
- 第二轮排列交给内层的是同一个值，`Stretch` 发现未变化即返回，不再失效测量

实际效果是展开状态下交叉轴尺寸变化时（窗口缩放、首次展开）多一轮布局，其余帧没有额外开销。
没有改 ComposeAnimation：让 AnimatedVisibility 在非动画轴上按子元素的 Stretch 排列虽然是更通用的做法，
但实测会改变现有使用者的排列（FloatingToolbar 的侧边内容在像素取整后稳定态也会被拉宽 1–2 DIP），
而 Avalonia 默认 Stretch 与 Compose 默认包裹内容的语义不同，会影响已对齐 Compose 的组件。

`PART_ContentPresenter` 仍由 Expander 注册为内容宿主，Avalonia 的 `ContentTransition` 会照常作用于它；
主题不做协调，README 中说明不建议与主题动画同时使用。

## 禁用色

禁用的标签与箭头为 OnSurface × `Sys.State.DisabledContentOpacity`（上游 List 的禁用色）。
`ExpanderHeader.Alpha` 是本地转换器，把 Token 颜色与不透明度合成为画刷。

## 分隔线与默认动效（本轮授权）

固定 AndroidX 和 Core 都没有独立 Expander。原 Catalog 在相邻项间手放 Separator，
折叠与展开都需要相同的下边界。现在可在列表项上使用键控主题，底部的 Separator 先于标题停靠，
位置不参与内容显隐动画。默认模板隐藏该部件，原应用无需迁移。两个主题共用标题、内容呈现和四向动画。
色彩、发丝线和设备像素舍入继续归 Divider，不加一套 Expander 描边令牌。

两份 `AnimatedVisibility.kt` 的 Column 和 Row 重载都采用默认淡入淡出与轴向展开收起。
保留这些默认弹簧。没有对应的 M3 Expander MotionScheme 令牌，替换会改变已有应用的展开时长与中断轨迹。
显式 ContentTransition 由 Avalonia 12.1.5 的 StartContentTransition 在 Presenter 上运行，
主题只管理其外层的可见性。原生事件和自定义过渡仍按原契约叠加，不保证两套动画同时结束。

`ExpanderThemeTests.DividedTheme_ReservesOneBottomDividerOutsideTheAnimation` 在四个方向验证
初始、中间帧、颜色、厚度变化和零宽。Catalog 的 `--expanders` 以四项三个边界检查迁移。
