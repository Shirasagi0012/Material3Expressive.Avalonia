# 自适应窗格

`PaneScaffoldDirective` 根据窗口大小、姿态和铰链计算可用分区、间距及窗格首选尺寸。

## 基础用法

```csharp
var info = WindowAdaptiveInfo.Calculate(window);
var directive = PaneScaffoldDirective.Calculate(info);
```

将分区值交给一个列表－详情布局。正文控件也可以使用自己的 DataContext 或 ContentTemplate。

```xml
<m3:ListDetailPaneScaffold xmlns="https://github.com/avaloniaui"
    xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia"
    x:Name="Mail" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <m3:ListDetailPaneScaffold.ListPane>
    <ListBox m3:ThreePaneScaffold.PreferredWidth="280" ItemsSource="{Binding Messages}" />
  </m3:ListDetailPaneScaffold.ListPane>
  <m3:ListDetailPaneScaffold.DetailPane><ContentControl Content="{Binding CurrentMessage}" /></m3:ListDetailPaneScaffold.DetailPane>
</m3:ListDetailPaneScaffold>
```

```csharp
Mail.Directive = directive;
Mail.Value = ThreePaneScaffoldValue.Calculate(directive, ThreePaneAdaptStrategies.ListDetail,
    ThreePaneScaffoldRole.Secondary); // List takes priority on compact windows.
```

在窗口大小或设备姿态改变时重新计算。Catalog 的 **Adaptive navigation** 窗口显示当前可用的行列数，并允许切换桌面折叠姿态。

**本轮授权下的时序调整。** 只放普通控件时，已挂载的布局会先在帧末提交 `Value`，下一帧才按新目标放置。
同一帧内最后一次赋值生效。读取目标请用 `Value`，读取实际位置请等目标布局完成。
若需同步切换，绑定 `ScaffoldState` 并调用 `await state.SnapToAsync(value)`，再执行布局。
挂载前直接测量、AnimatedPane 和显式状态入口保持原有调用方式。

## 变体与属性

常规策略在 Compact 和 Medium 宽度使用一列，Expanded 使用两列，Large 及 ExtraLarge 使用三列。多列间距为 24 DIP。桌面折叠姿态允许上下两行；单列且高度为 Expanded 时也允许两行。需要在 Medium 宽度提前使用两列时调用 `CalculateWithTwoPanesOnMediumWidth`。

## 内容槽与定制

列表、详情和额外窗格分别对应 Secondary、Primary 和 Tertiary。主窗格－辅助窗格布局使用 `SupportingPaneScaffold.MainPane`、`SupportingPane` 和 `ExtraPane`，顺序为 Primary、Secondary、Tertiary。支持纵向分区时，默认将辅助内容放在主内容下方。传入从旧到新的目的地历史可以优先保留最近访问的窗格；只有当前目的地会应用 `Levitate` 策略。

可用 `ThreePaneScaffold.PreferredWidth`、`PreferredHeight` 指定 DIP 尺寸，或用 `PreferredWidthProportion`、`PreferredHeightProportion` 提供整个 Scaffold 尺寸的比例。显式 DIP 优先。固定 `PaneMargins` 相对整个布局边缘生效。Catalog 的 **Adaptive panes** 支持打开详情、返回、切换窗格类型、调整窗口大小及模拟桌面折叠姿态。

如果窗格需要避开窗口或祖先控件的边缘，可以在祖先上提供标尺。四个距离按物理左、上、右、下边以 DIP 计；布局移动时会重新换算。多个标尺与固定边距逐边取限制最严的一项。Catalog 的 **Preview extra window edges** 可在实际窗口边缘之外模拟额外限制。

```csharp
var windowEdges = new PaneMarginRuler { UsePlatformInsets = true, UseSoftwareKeyboardInset = true };
ThreePaneScaffold.SetPaneMarginRulers(Mail.DetailPane!, windowEdges);
```

本轮授权新增的两个选项默认均为 `false`，原有调用无需迁移。`UsePlatformInsets` 读取当前窗口安全区，`UseSoftwareKeyboardInset` 单独避开停靠的软键盘。标尺按真实坐标计算剩余距离，已经留出的空间不会重复加。需要固定边距时仍可用 `windowEdges.SetInsets(window, new Thickness(48, 0, 32, 32))` 提供明确值。

同一标尺可以在更近的祖先上覆盖部分边缘，将需要沿用外层值的边设为 `double.NaN`。调用 `ClearInsets(provider)` 撤销该祖先提供的值。

可用 C# 的 `with` 在默认值或计算结果上调整，例如 `directive with { DefaultPanePreferredWidth = 300 }`。通过 `HingePolicy` 选择避让分隔铰链、遮挡铰链、所有竖直铰链或忽略铰链。

## 使用限制与注意事项

`ExcludedBounds` 使用窗口坐标及 DIP；宿主提供铰链信息。表中行列数表示可用分区上限，实际显示的窗格还取决于目的地和适配策略。[维护说明](INTERNALS.md)

## 双窗格宽度与锚点

```csharp
var reading = PaneExpansionAnchor.FromStart(220);
var equal = new PaneExpansionAnchor.Proportion(.5f);
var expansion = new PaneExpansionState([reading, equal], initialAnchoredIndex: 0);
Mail.PaneExpansionState = expansion;
Mail.PaneExpansionDragHandle = new PaneExpansionDragHandle();
await expansion.AnimateToAsync(equal);
```

`SetFirstPaneWidth` 接受物理像素，`SetFirstPaneProportion` 接受 0 到 1，分配给物理左侧的展开窗格。两个展开窗格时这些设置优先于铰链，端点让一侧占满。锚点按逻辑起点计算，支持比例及距首尾的 DIP 偏移，会随布局方向和大小变化。可调用 `AnimateToAsync`；首次测量前调用会选定初始锚点。`Clear()` 清除当前分隔宽度、比例及位置。Catalog 的 **Move divider** 在两个锚点间切换。

`PaneExpansionDragHandle` 自带 Material 的竖向手柄，可用 `Child` 替换外观。鼠标、触摸或笔沿水平方向拖动，物理方向在 RTL 下保持一致。无锚点时保持手动位置；设置锚点后松手会衰减并吸附。辅助技术可通过 Invoke 切换到下一个锚点。边缘处仍保留 `MinTouchTargetSize` 指定的可命中宽度。需要预先消费位移时向状态构造函数传入 `consumeDragDelta`，返回交给窗格的剩余物理像素。鼠标捕获期间手柄重新定位可能收到零位移，回调应返回 0，按实际位移而非回调次数累加。视觉动效倍率只影响后续吸附，不改变惯性。高速释放跟随桌面平台，不再截断到 8000 DIP/s。外部回调如有位移预算，请用实际请求量计算可交给窗格的剩余量。

默认手柄在 Standard 下占 48 × 48 DIP，启用 Compact 后占 28 × 28 DIP，运行时切换会同步调整可点击区域。
`MinTouchTargetSize` 只指定最小命中宽度，显式设置优先于密度预设。高度由手柄内容决定。
例如在 Compact 下设置 `MinTouchTargetSize="48"` 可以保留 48 DIP 的命中宽度，同时沿用 28 DIP 的默认手柄高度。

在两个双栏组合间导航时，分隔手柄会在旧位置淡出、在新位置淡入，拖拽区跟随新分栏。可在 Catalog 的 **Adaptive panes** 双栏窗口打开邮件，再点击 **Show sender** 观察彩色手柄换位。手动拖动或调用锚点动画时，手柄直接跟随分隔位置。

## 目的地、返回与预览

```csharp
var navigator = ThreePaneScaffoldNavigator<string>.ListDetail(directive);
Mail.Directive = directive;
Mail.ScaffoldState = navigator.ScaffoldState;
await navigator.NavigateToAsync(ThreePaneScaffoldRole.Primary, "message-42");
if (navigator.CanNavigateBack(BackNavigationBehavior.PopUntilContentChange))
    await navigator.NavigateBackAsync(BackNavigationBehavior.PopUntilContentChange);
```

列表－详情从列表开始，辅助窗格从主内容开始。默认返回上一种窗格布局，也支持逐条返回、按窗格角色返回或按内容键／布局返回。`CanNavigateBack` 和 `PeekPreviousScaffoldValue` 可在操作前查询。`NavigateBackAsync` 找不到匹配项时会清空历史并返回 false。默认使用全部目的地历史计算窗格；需要只看当前目的地时将 `IsDestinationHistoryAware` 设为 false。窗口变化时将新 directive 同时赋给布局和导航器。`ScaffoldState` 优先于 `Value`。

返回手势可调用 `SeekBackAsync(fraction)` 预览；取消传 0，提交调用 `NavigateBackAsync`。预览保留真实历史。`Save()` 返回独立的角色及内容键数组，可传入导航器构造函数恢复。保存到磁盘时由应用序列化自己的内容键。Catalog 的 **Adaptive panes** 用内容键区分同一详情窗格中的两封邮件。

## 窗格进出场

将需要动画的内容包在 `AnimatedPane` 内。首选尺寸和边距设在包装控件上。

```xml
<m3:ListDetailPaneScaffold.ListPane>
  <m3:AnimatedPane m3:ThreePaneScaffold.PreferredWidth="280">
    <ListBox ItemsSource="{Binding Messages}" />
  </m3:AnimatedPane>
</m3:ListDetailPaneScaffold.ListPane>
```

`Value` 和 `ScaffoldState` 两种入口均可驱动动画。左右滑动、延迟滑入、中心展开／收缩或模态淡入淡出由本次新旧窗格组合及物理顺序决定，`Motion` 可读出选择结果。使用 `EnterTransition`、`ExitTransition` 自定义进出场。`BoundsAnimationSpec` 控制持续显示的窗格，Rect 的四边使用物理像素。`Shape` 控制裁剪和浮层阴影的外形。本轮授权修正了浮层圆角和切角边缘的抗锯齿覆盖，现有调用保持不变。退出时保留子控件至过渡完成。Catalog 的 **Adaptive panes** 会在窄窗口打开邮件时演示滑动切换。

### 浮层遮罩

在需要模态浮层时把 `new LevitatedPaneScrim()` 传入 `PaneAdaptStrategy.Levitate` 的 `Scrim`。默认拦截下层点击；设置 `DismissAction` 可请求导航返回，设置 `Background` 可改变颜色。Catalog 的 **Float sender details** 将发件人放入浮层，点击外围返回邮件。

### 可拖拽的浮层

```csharp
var size = new DragToResizeState(DockedEdge.Bottom, minSize: 64, maxSize: 320);
var sheet = new PaneAdaptStrategy.Levitate(new RelativePoint(.5, 1, RelativeUnit.Relative), scrim, size);
navigator.AdaptStrategies = navigator.AdaptStrategies with { Tertiary = sheet };
```

停靠边决定拖拽的轴和方向，浮层的位置由 Alignment 决定。没有手柄时整块浮层接收拖拽；给 `AnimatedPane.DragToResizeHandle` 设置内容，手柄会占据浮层顶部的一行。点击依次展开、折叠、返回最后一次手动设置的大小。默认最小尺寸为 48 DIP，最大尺寸为可用空间；`Size` 和 `DispatchRawDelta` 使用物理像素。Catalog 中勾选 **Float sender details** 后打开 Sender，可以拖动发件人浮层顶部的手柄。

### 为不同窗格组合记住分栏位置

在显式构造的 `PaneExpansionState` 上启用 `trackPanePair: true`，布局会按当前两个展开角色记住宽度、比例、拖动偏移及锚点。只有一个展开窗格或三个同时展开时使用 Default 键。也可用 `SelectKey(value.PaneExpansionStateKey)` 在应用内主动切换。无显式状态的分隔手柄自动跟踪角色组合；普通 `new PaneExpansionState()` 仍共享一份设置。

```csharp
var expansion = new PaneExpansionState(anchors, trackPanePair: true);
Mail.PaneExpansionState = expansion;
var json = JsonSerializer.Serialize(expansion.Save());
var saved = JsonSerializer.Deserialize<Dictionary<PaneExpansionStateKey, PaneExpansionSettings>>(json)!;
expansion.Restore(saved, navigator.ScaffoldValue.PaneExpansionStateKey);
```

Catalog 的 **Adaptive panes** 会记住各双栏组合的宽度。在双栏窗口拖动分隔，再从邮件打开 Sender，返回后可以看到原先的邮件阅读宽度。

### 自定义分隔操作

默认分隔手柄可拖动，辅助技术可调用下一锚点。设置 `Semantics` 后，辅助技术读取应用提供的描述。若提供 `OnClick`，鼠标轻点、键盘 Space 或 Enter 也会调用相同操作。拖动越过阈值时会取消本次点击。

```csharp
handle.Semantics = new("阅读窗格分隔线", ActionLabel: "平分宽度", OnClick: () =>
{
    expansion.SetFirstPaneProportion(.5f);
    return true;
});
```

Catalog 的 **Adaptive panes** 在双栏邮件布局中可点击彩色分隔线，使阅读区恢复平衡。仅提供描述会移除默认锚点操作；将 `Semantics` 设回 null 即可恢复。
