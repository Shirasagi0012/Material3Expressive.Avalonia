# 交互反馈与内缩焦点环

组件主题通过 `MaterialInteraction.IsInteractive` 接入原生控件的交互反馈。
点击、键盘激活和自动化仍由原生控件负责。默认焦点反馈为 Opacity 状态层。

`MaterialInteraction.FocusFeedback` 可继承，设为 InsetRing 后使用内缩双描边：

```xml
<StackPanel m3:MaterialInteraction.FocusFeedback="InsetRing">
  <Button Content="保存" CornerRadius="24,8,0,16" />
  <ToggleSwitch />
  <Button Content="保留透明状态层"
          m3:MaterialInteraction.FocusFeedback="Opacity" />
</StackPanel>
```

命名空间 `m3` 为 `https://github.com/Shirasagi0012/Material3Expressive.Avalonia`。
焦点环不占布局、不接受输入，也不使用原生 FocusAdorner。实际焦点不等于一定显示焦点环。
本轮授权让绘制进度跟随呈现器的视觉挂载。过去仅重建动画作用域也会清空进度，焦点仍在 Card 或 Chip，
却收不到另一次 Focus 来重新显示。现在保留同次订阅的进度，实际卸载、换源和反馈重置仍会清理。
若恢复旧的作用域重绑方式，需同时恢复已订阅的焦点状态。
Desktop indication 按输入模式过滤焦点：首次鼠标聚焦不显示，键盘导航聚焦显示，
程序化聚焦沿用窗口当前模式。输入模式变化本身不生成焦点事件。
桌面触摸沿用窗口此前的输入模式。接入交互反馈的可聚焦按钮会在触摸按下时请求焦点，
随后才发出按下反馈。需要确认点击成功的逻辑请放在 `Click` 事件中。

默认先绘制 inner（内缩 1 DIP、宽 3 DIP、OnSecondary），然后绘制 outer
（内缩 0 DIP、宽 2 DIP、Secondary）。两条描边有重叠，不能当成互不重叠的边框。
颜色跟随当前 Token；可通过可继承的 `FocusRingOuterColor` / `FocusRingInnerColor`
覆盖，null 恢复实时主题颜色。尺寸通过不可变 `InsetFocusRingMetrics` 配置，单位 DIP：
宽度为 0 时遵循上游 hairline 语义，绘制一个物理像素，不表示关闭该描边。

```csharp
MaterialInteraction.SetFocusFeedback(panel, FocusFeedback.InsetRing);
MaterialInteraction.SetFocusRingMetrics(panel, new InsetFocusRingMetrics(
    OuterStrokeInset: 0, OuterStrokeWidth: 2,
    InnerStrokeInset: 1, InnerStrokeWidth: 3));
MaterialInteraction.SetFocusRingOuterColor(panel, Colors.Red);
MaterialInteraction.SetFocusRingInnerColor(panel, Colors.White);
```

进入使用 SpatialFast，退出使用 EffectsFast。一个进度同时缩放线宽和内缩量，保留 spring
过冲和中断速度；每帧按物理像素执行上游取整，并非透明度淡入淡出。
首次订阅只观察后续交互，不回放外部 InteractionSource 的旧 starts。
替换源会结束本控件在旧源上发出的原生交互；保持实际焦点时不向新源补发 Focus，
后续真正失焦再聚焦才产生新的配对。这对应固定 AndroidX/Core `FocusableNode.update`，不改变实际焦点或输入模式。
导航项、独立下拉菜单项与 Tab 标题用内部 `IndicationSourceBinding` 保存每个实例的私有源及当前连接。
首次连接和重新挂载只订阅。换源时先由控制器结束旧输入，再重建反馈。Tab 标题按实际关联的 Tab 或 TabItem
连接，颜色过渡仍由标题持有。另有形状、高度或键盘激活收集器的组件保留各自取消和重订阅的顺序。

Desktop 焦点过滤计数属于各次订阅，重建或卸载时清除。固定 Core 收到订阅前 Focus 的
Unfocus 时仍直接递减计数；因此新订阅先收到旧 Unfocus 后，第一个新 Focus 可能被过滤。
这是固定上游的边界行为，由 `source-old-end` 双端用例保留，不把旧计数带入新订阅来补偿。
Surface / Switch 切换焦点模式会重建 indication；CheckBox / RadioButton / ListItem 只更新现有 ripple
配置，保留活动波纹、状态层和焦点进度。
固定上游在仅改变主题色时不主动使静止环的绘制缓存失效：绑定值立即更新，画面在下一次
动画、尺寸变化等绘制失效时读取新颜色。本地保留该时机；显式颜色或尺寸配置变更会触发重绘。

## 接入范围

交互 Surface 内部承担默认呈现，Button 及复用同一表面的模板不必逐个增加焦点环节点。
矩形、均匀和非均匀圆角按当前有效圆角绘制。Surface 和搜索字段也能向焦点环呈现器提供显式路径快照。
对于切角等通用路径，内环与外环各自缓存遮罩，共用形状快照和动画进度。重置或卸载时同时释放两份缓存。
Switch 在 track 上绘制环，thumb 的 Surface 仅承担原有 ripple / 状态层。
CheckBox 显式使用 24 DIP 反馈区域的 25% 圆角，RadioButton 使用该区域的圆形轮廓。
ListItem / SegmentedListItem 的焦点环使用当前动画轮廓，支持共享的颜色与描边配置。

Slider / RangeSlider 由拇指核心尺寸向外预留焦点环，并在轨道间距中计入对应端点的焦点 padding。方向、命中盒及自动化边界见 [Slider 维护说明](../../Components/Slider/INTERNALS.md)。其余组合的形状、坐标和裁剪仍按组件验证。

维护职责、验证入口和限制见 [架构说明](../../../../docs/ARCHITECTURE.md)，
组件特殊结构见 [Surface](../../Components/Surface/INTERNALS.md) 和
[Switch](../../Components/Switch/INTERNALS.md)。

## 选择项的键盘激活

按[反馈与激活的职责划分](../../../../docs/DECISIONS.md#12-共享交互反馈与键盘激活职责)，
`MaterialInteractionController` 只观察物理按键并维护反馈。五种导航项、`Tab`、`SegmentedButton`、`ClickableSurface` 和行内链接的焦点目标各自持有
[SelectableKeyActivation](SelectableKeyActivation.cs)。原生 Button 按下 Enter 就会点击，这些控件借用 Space 路径维护
`IsPressed`，在转发期间抑制原生点击，由各自的 `OnClick` 执行命令或选择。普通 Button 保留原生行为。

### 交错按键迁移（本轮授权）

原先选择项只记住第一个激活键，释放任一激活键就会清空记录。链接也只能保留一个键。
固定两仓 `Clickable.kt` 的 `currentKeyPressInteractions` 按键码记录，桌面 `text-link.dynamic.custom-keys`
先后释放 Enter 和空格产生两次激活。现在按下首键进入按压，释放最后一个键才退出。
每个匹配释放在仍聚焦、可用时执行一次，重复按下和无匹配释放都不增加次数。
失焦、禁用和控件特有的换源、拆卸取消路径仍然生效。

依赖旧遗漏的应用应对业务命令做幂等保护，按交互需求更新 CanExecute。需要回退时可恢复选择项的单键实现和
Surface 原有的多键实现，同时恢复链接单键处理。回退会重新丢失部分激活。
[选择项回归](../../../../tests/Material3Expressive.Tests/SelectableKeyActivationTests.cs)、
[Surface 回归](../../../../tests/Material3Expressive.Tests/InteractiveSurfaceTests.cs) 和
[链接回归](../../../../tests/Material3Expressive.Tests/TextLinkTests.cs) 分别覆盖触发、取消与可见按压状态。

## 验证入口

按压波纹复用同一个交互源及子动画作用域。短按先完成扩张再淡出；新按压要求旧波纹结束，
但不会立即删除尚在扩张的旧波纹。原点、半径与中心在物理像素中保留固定上游的 Float 运算，
仅在 Avalonia 绘制边界转为 DIP；公共 `RippleAnimation` 的 DIP 参数和 Double 读数签名不变。
首次绘制锁定几何与 Switch 的跟随中心适配仍按共享决定 §13 执行。
Catalog **Interactive surfaces → Ripple origin and quick taps** 可实际操作边缘按压及重复短按。

`RippleAnimationTests` 覆盖固定 Core 中间采样、短按、首绘尺寸、取消与生命周期；
`ripple` 双端套件在真实 ClickableSurface 上读取活动波纹，覆盖非方形、短按、取消、重叠与卸载。
重叠波纹的 Core 被动截图曾出现不可重复的边缘像素，复核需同时读取重复性报告和双端采样。

[InsetFocusRingTests](../../../../tests/Material3Expressive.Tests/InsetFocusRingTests.cs) 检查主题与局部覆盖、
Desktop 输入模式、快速反向、Source 配对/重建、卸载取消、跟随形变、布局不变及
100% / 125% / 150% / 200% 物理像素取整。
双端 [FocusRingCases](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/FocusRingCases.cs)
以真实 Button、Switch、CheckBox、RadioButton 对照固定 Compose API，覆盖稳定外观及进入/退出、
过冲、反向、hover/失焦交错、尺寸、禁用、主题和模式切换。

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter FullyQualifiedName~InsetFocusRingTests
./tests/VisualParity/parity.ps1 self-test --family focus-ring --require-match
```

`self-test` 实际采集双端并检查重复性，不消费参考缓存。equal、withinTolerance、
执行完成和重复性稳定是不同结论；真实桌面 GPU、跨屏 DPI 切换与其他组件组合仍需分别验证。

## 自定义内容的最小交互尺寸

把图标或自定义视觉放进 MinimumInteractiveComponent 可以为其在父布局中预留空间。最小宽、高来自 `Sys.MinimumInteractiveSize`，Standard 为 48 DIP，[Compact](../../../../docs/COMPACT_DENSITY.md) 为 28 DIP。使用继承的 `MaterialInteractiveSize.Minimum` 可调整或设为零。布局先测量原始内容，再居中排列。输入、自动化和点击行为由实际的交互控件提供。Catalog 的 Drag handle 窗口可拖动滑块观察内容与外围空间。

```xml
<m3:MinimumInteractiveComponent m3:MaterialInteractiveSize.Minimum="48">
  <Border Width="17" Height="13" CornerRadius="4" Background="RoyalBlue" />
</m3:MinimumInteractiveComponent>
```

AlignmentLineOffset 的 X/Y 是父级可读取的左/上对齐线，首次生效前为 null。对子树调用 MaterialInteractiveSize.TryGetAlignmentLines 可以在布局后读取各个已提供线的最小位置。CardColumn.SetAlignBy(item, _ => item.AlignmentLineOffset?.X) 可按内容的视觉起点对齐项目。受紧约束时，相应布局位置按物理像素修正；具有固定 Width 的原生控件可能向外溢出。

## 运行中更换交互源（本轮授权）

普通按钮、ToggleButton、SplitButton 两个动作区、可点击 Card 和 Chip 现在与 IconButton、FAB 一样，在挂载时就连接 `InteractionSource`。已连接的控件改写属性后，订阅在帧末切换。这也适用于清空属性，切回内部源。控件发出的原生按压、焦点和悬停仍由旧源配对结束。卸载或退出可点击模式立即退订，未提交的换源失效。原生点击、命令、选中值与自动化的时机不变。

以前设置新来源后可以立即向它发布交互。现在先在挂载前配置，或把更改与后续输入分开。外部开始事件应先由调用方在旧来源结束。需要换绑时，等首次帧提交后再向新来源发送事件。不要仅用 `Dispatcher.Post` 判断动画帧已经提交。

在已挂载的按钮上，可以用同一动画作用域登记后续操作。示例假定这段时间按钮一直挂载。

```csharp
using ComposeAnimation;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;

var source = new MaterialInteractionSource();
var hover = new MaterialInteractionEvent.HoverEnter();
MaterialButton.SetInteractionSource(button, source);
var pending = button.ScheduleFrameCommit(() =>
{
    if (ReferenceEquals(MaterialButton.GetInteractionSource(button), source))
        source.Emit(hover);
});
```

控件卸载时会自动取消等待，也可提前释放 `pending`。若已发出进入事件，在离开时调用 `source.Emit(new MaterialInteractionEvent.HoverExit(hover))`，传入同一个开始对象。

只需要转移反馈的调用方可保留原来源并修改订阅者，无需在换源前后发送同一个事件。旧版本若要兼容此时序，也可以按上面的方法推迟发送。组件间有意保留的状态区别与回退见[共享决定](../../../../docs/DECISIONS.md#60-交互源换绑的提交时机本轮授权)。
