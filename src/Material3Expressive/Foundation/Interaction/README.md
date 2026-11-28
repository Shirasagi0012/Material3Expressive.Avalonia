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
焦点环不占布局、不接受输入，也不使用原生 FocusAdorner；实际焦点不等于一定显示焦点环。
Desktop indication 按输入模式过滤焦点：首次鼠标聚焦不显示，键盘导航聚焦显示，
程序化聚焦沿用窗口当前模式。输入模式变化本身不生成焦点事件。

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
Desktop 焦点过滤计数属于各次订阅，重建或卸载时清除。固定 Core 收到订阅前 Focus 的
Unfocus 时仍直接递减计数；因此新订阅先收到旧 Unfocus 后，第一个新 Focus 可能被过滤。
这是固定上游的边界行为，由 `source-old-end` 双端用例保留，不把旧计数带入新订阅来补偿。
Surface / Switch 切换焦点模式会重建 indication；CheckBox / RadioButton / ListItem 只更新现有 ripple
配置，保留活动波纹、状态层和焦点进度。
固定上游在仅改变主题色时不主动使静止环的绘制缓存失效：绑定值立即更新，画面在下一次
动画、尺寸变化等绘制失效时读取新颜色。本地保留该时机；显式颜色或尺寸配置变更会触发重绘。

## 接入范围

交互 Surface 内部承担默认呈现，Button 及复用同一表面的模板不必逐个增加焦点环节点。
支持矩形、统一圆角与四角不等的圆角矩形；形变时跟随 Surface 当前有效圆角。
Switch 在 track 上绘制环，thumb 的 Surface 仅承担原有 ripple / 状态层。
CheckBox 显式使用 24 DIP 反馈区域的 25% 圆角，RadioButton 使用该区域的圆形轮廓。
ListItem / SegmentedListItem 的焦点环使用当前动画轮廓，支持共享的颜色与描边配置。

这不代表所有 Surface 调用方已通过独立的组件视觉验证。导航、菜单、组合控件等仍须按各自
上游形状、坐标映射及裁剪核对。Slider / RangeSlider 的专用 inset padding 和轨道间距分支
仍未实现；任意 Path 形状不在当前能力范围。

维护职责、验证入口和限制见 [架构说明](../../../../docs/ARCHITECTURE.md)，
组件特殊结构见 [Surface](../../Components/Surface/INTERNALS.md) 和
[Switch](../../Components/Switch/INTERNALS.md)。

## 验证入口

按压波纹复用同一个交互源及子动画作用域。短按先完成扩张再淡出；新按压要求旧波纹结束，
但不会立即删除尚在扩张的旧波纹。原点、半径与中心在物理像素中保留固定上游的 Float 运算，
仅在 Avalonia 绘制边界转为 DIP；公共 `RippleAnimation` 的 DIP 参数和 Double 读数签名不变。
首次绘制锁定几何与 Switch 的跟随中心适配仍按共享决定 §13 执行。
Catalog **Interactive surfaces → Ripple origin and quick taps** 可实际操作边缘按压及重复短按。

`RippleAnimationTests` 覆盖固定 Core 中间采样、短按、首绘尺寸、取消与生命周期；
`ripple` 双端套件在真实 ClickableSurface 上读取活动波纹，覆盖非方形、短按、取消、重叠与卸载。
`ripple-float` 的六例结构化事实全部精确相等，四例图像 equal、两例 withinTolerance，执行错误 0。
其中重叠例的 Core 额外被动截图仍不稳定，Avalonia 自检稳定；不把两端容差内改记为重复性通过。
按钮组 connected 的既有布局/像素差异没有由此解决。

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

把图标或自定义视觉放进 MinimumInteractiveComponent 可以为其在父布局中预留空间。默认最小宽、高为 48 DIP，使用已继承的 MaterialInteractiveSize.Minimum 可调整或设为零。布局先测量原始内容，再居中排列；输入、自动化和点击行为由实际的交互控件提供。Catalog 的 Drag handle 窗口可拖动滑块观察内容与外围空间。

```xml
<m3:MinimumInteractiveComponent m3:MaterialInteractiveSize.Minimum="48">
  <Border Width="17" Height="13" CornerRadius="4" Background="RoyalBlue" />
</m3:MinimumInteractiveComponent>
```

AlignmentLineOffset 的 X/Y 是父级可读取的左/上对齐线，首次生效前为 null。对子树调用 MaterialInteractiveSize.TryGetAlignmentLines 可以在布局后读取各个已提供线的最小位置。CardColumn.SetAlignBy(item, _ => item.AlignmentLineOffset?.X) 可按内容的视觉起点对齐项目。受紧约束时，相应布局位置按物理像素修正；具有固定 Width 的原生控件可能向外溢出。
