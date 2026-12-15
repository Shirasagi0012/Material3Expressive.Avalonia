# NavigationDrawer

本目录提供 `ModalNavigationDrawer`、`DismissibleNavigationDrawer`、`PermanentNavigationDrawer`，
对应的三种 DrawerSheet、目的地 `NavigationDrawerItem` 及可由应用持有的 `DrawerState`。
首次使用请完成[公共接入](../../../../docs/GETTING_STARTED.md)。

## 最小示例

下面使用永久抽屉，因此无需开关状态或事件处理器。Drawer 的正文放页面，DrawerContent 放 Sheet；
Sheet 内用普通 Panel 组织目的地。示例中的选择只是初值，应用负责更新。

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia">
  <m3:PermanentNavigationDrawer>
    <m3:PermanentNavigationDrawer.DrawerContent>
      <m3:PermanentDrawerSheet>
        <StackPanel Margin="12,16" Spacing="4">
          <m3:NavigationDrawerItem Content="收件箱" IsSelected="True">
            <m3:NavigationDrawerItem.Icon>
              <m3:MaterialSymbol Symbol="Inbox" Width="24" Height="24" />
            </m3:NavigationDrawerItem.Icon>
            <m3:NavigationDrawerItem.Badge><TextBlock Text="24" /></m3:NavigationDrawerItem.Badge>
          </m3:NavigationDrawerItem>
          <m3:NavigationDrawerItem Content="收藏" />
        </StackPanel>
      </m3:PermanentDrawerSheet>
    </m3:PermanentNavigationDrawer.DrawerContent>
    <TextBlock Margin="24" Text="页面内容" />
  </m3:PermanentNavigationDrawer>
</UserControl>
```

后续片段沿用这些命名空间。Sheet 填满有限高度，自动宽度受父约束限制，显式 Width 优先。
Standard 的自动宽度为 240–360 DIP，目的地最小高度为 56 DIP。Compact 分别为 180–248 DIP 和 36 DIP。项目外侧留白由调用方添加。

## 选择容器与控制状态

- Permanent：始终显示，为页面分配剩余宽度，无 State
- Dismissible：通过 State 打开/关闭，推动仍保留原测量宽度的页面
- Modal：在本地布局中覆盖页面并绘制 scrim，不是窗口级 Popup

Modal / Dismissible 默认各自创建一个 Closed 状态。Sheet 的 State 是可选项；绑定容器的同一个实例，
可以启用打开过冲补偿及原生 BackRequested。不要分别创建两个无关状态。

```xml
<m3:ModalNavigationDrawer x:Name="Drawer">
  <m3:ModalNavigationDrawer.DrawerContent>
    <m3:ModalDrawerSheet State="{Binding State, ElementName=Drawer}">
      <m3:NavigationDrawerItem Content="收件箱" IsSelected="True" />
    </m3:ModalDrawerSheet>
  </m3:ModalNavigationDrawer.DrawerContent>
  <TextBlock Text="页面内容" />
</m3:ModalNavigationDrawer>
```

上述片段初始关闭。所属视图中在挂载后使用 C# 打开，或由绑定的 ViewModel 命令调用同一个 State：

```csharp
// Drawer 是上方已挂载的具名控件；在 UI 线程调用。
await Drawer.State.OpenAsync();
await Drawer.State.CloseAsync();
await Drawer.State.SnapToAsync(Material3Expressive.Components.DrawerValue.Open);
```

异步方法接受 CancellationToken；后续操作、外部取消或卸载可能取消进行中的任务。
`CurrentValue` / `IsOpen` 表示已完成状态，`TargetValue` 表示目标，`CurrentOffset` 是逻辑起始轴 DIP，
首次布局前为 NaN。不要用 CurrentValue 判断动画中的实际绘制位置。
希望以指定时长开合时，给已挂载的状态传入动画规格。Catalog 的 **480 ms linear motion** 可作用于模态和推开式抽屉。

```csharp
await drawer.State.AnimateToAsync(DrawerValue.Open,
    new ComposeAnimation.Runtime.TweenSpec<float>(TimeSpan.FromMilliseconds(480),
        easing: new Avalonia.Animation.Easings.LinearEasing()), cancellationToken);
```

自定义规格作用于以物理像素表示的位移，允许弹簧过冲。这个入口被其他导航、外部取消或卸载中断时，等待者收到取消。普通开合使用组件主题中的默认规格。

需要确认状态变化时，在 C# 构造 `new DrawerState(DrawerValue.Closed, target => ...)`；
该回调沿用上游语义，拒绝状态变化并不保证已改变的 offset 回滚，详情见 [INTERNALS](INTERNALS.md#状态与布局不变量)。

## 目的地、内容槽与定制

Drawer 提供 `ContentTemplate` / `DrawerContentTemplate`，Sheet 使用普通 `Content` / `ContentTemplate`。
Item 的标签是 `Content` / `ContentTemplate`，图标和徽标分别是 `Icon` / `IconTemplate`、`Badge` / `BadgeTemplate`。
只设置 `IconTemplate` 也会显示图标槽，即使 `Icon` 为 null；模板可针对 null 数据创建内容。
无显式尺寸的 MaterialSymbol 默认使用通用 24 DIP；显式 `Width` / `Height` 优先，自定义图标尺寸参与布局。
字符串标签默认 LabelLarge。

```xml
<m3:NavigationDrawerItem Content="收件箱"
                         IsSelected="{Binding InboxSelected}"
                         Command="{Binding OpenInboxCommand}" />
```

片段假设 DataContext 提供这些成员，编译绑定还需 `x:DataType`。Click / Command、Enter/Space 松开、
自动化 Select 只请求导航，不修改 IsSelected 或自动关闭 Drawer。应用负责互斥选择及是否调用 CloseAsync。
也支持原生 CommandParameter、IsEnabled 与 CanExecute。

Sheet 可使用 `Background`、`Foreground`、`CornerRadius`、`TonalElevation` 和物理 `WindowInsets`；
Modal 的 scrim 用 `ScrimBrush`。Item 可分别覆盖 Selected/Unselected 的 Container、Icon、Text、Badge 颜色。
这些属性不同于环境 Foreground；统一主题定制见[公共 Token 接入](../../../../docs/GETTING_STARTED.md)。

三种 Sheet 默认取系统栏上下和起始边，RTL 在右。如需原来的零留白，设 `WindowInsets="0"`。自定义 `WindowInsets` 填写完整的物理左、上、右、下安全留白。祖先已消费的部分会自动扣除，
Sheet 会把完整消费继续传给后代；内部的 Insets 容器或 Scaffold 不会重复添加同一留白。
`ModalNavigationDrawer` 仍在当前窗口布局树中，因此同样继承声明位置的消费量。

```xml
<m3:MaterialWindowInsetsPadding Insets="8,6,12,10">
  <m3:PermanentDrawerSheet WindowInsets="16,12,24,20">
    <m3:MaterialWindowInsetsPadding Insets="16,12,24,20">
      <m3:NavigationDrawerItem Content="收件箱" IsSelected="True" />
    </m3:MaterialWindowInsetsPadding>
  </m3:PermanentDrawerSheet>
</m3:MaterialWindowInsetsPadding>
```

已由外部布局处理的空间可用 `MaterialWindowInsets.ConsumeInsets` 声明；附加属性本身不改变布局。
不要再手工从 Sheet 的 `WindowInsets` 扣减祖先留白。Catalog 的 “Nested insets” 页展示父级、Sheet 与
嵌套 Scaffold 的组合，并可动态改变父级留白和布局方向。

## 使用边界

本轮授权后，同一 UI 线程共用状态时，当前窗口仍有消费者就保持动画。最后一个离开时旧操作结束，
剩余窗口可继续发起操作。首个挂载视图的开合规格随时钟选取。
不同宽度共用状态时，`CurrentOffset` 以先完成布局的视图为准。拖动后以被操作的视图为准，其他视图显示相同进度。
跨窗口换时钟会撤销未完成的移动。请用各自的状态分别控制互不相关的抽屉。

`NavigationDrawerItem.InteractionSource` 可连接共享交互源，null 使用内部源。例如现有视图中的 item 与 TooltipLabel：

```csharp
var source = new Material3Expressive.Foundation.Interaction.MaterialInteractionSource();
item.InteractionSource = source;
label.InteractionSource = source;
```

外部事件只驱动反馈，不请求导航或改变 IsSelected。结束事件须引用开始对象；更换源清除旧反馈，不重放事件。
Catalog 的 Tooltip 示例包含此接入。

本轮授权恢复了 Modal 和 Dismissible 的水平拖动。默认可从正文或 Sheet 的空白处起拖，
在移动中的 Sheet 上按下可接管动画。Modal 遮罩支持点击和滑动关闭。滑块、文本选区、按钮
和已消费移动的内容优先处理自己的输入。

升级时如需保持之前仅允许遮罩点击的行为，设置 `IsSwipeEnabled="False"`。
`GesturesEnabled="False"` 同时关闭滑动和遮罩关闭动作。两者默认都为 `True`。
程序化开关、键盘关闭和窗格自身的无障碍关闭独立于此设置。

可以在动画中替换 `State`，例如 `Drawer.State = new DrawerState(DrawerValue.Open)`。
Sheet 应继续绑定同一实例。旧状态失去最后一个容器时取消动画并保留最后位置。
初始打开的模态和可关闭抽屉在加载时即可用 Enter 激活第一个可用目标。本轮授权将首次移焦提前到首帧前。若需要指定另一目标，可在抽屉的 `Loaded` 事件中调用其 `Focus()`。
打开动画完成的那一帧就会把焦点移到抽屉中第一个可用目标。在两帧之间调用 `SnapToAsync` 打开时，等到下一帧才移焦。
本轮授权修正了动画结束后多等一帧的问题。自定义选中项若也需移焦，请在抽屉取得焦点后执行，避免依赖原先的空帧。
关闭后退出命中和 Tab 遍历。当前没有焦点陷阱，也不恢复关闭前焦点。

本轮授权让获得焦点的抽屉项在运行时更换 `Shape` 和恢复默认轮廓后保留焦点反馈。
键盘仍可激活该项，当前的状态层、内缩焦点环或按压反馈会跟随新轮廓。
无需修改调用代码。需要阻止激活时禁用该项，或将焦点移交给下一个可用控件。
抽屉内 Escape KeyUp 可关闭，绑定 State 的 Sheet 响应离散 BackRequested。有可处理返回的上层弹窗时先交给弹窗。能提供连续返回手势的宿主可在 ModalDrawerSheet 或 DismissibleDrawerSheet 上投递物理起始边和 0–1 的进度。Catalog 的 Modal 页提供进度滑块、右边缘开关以及取消和完成按钮。

```csharp
sheet.TryUpdateBackProgress(progress, fromLeftEdge: true);
await sheet.CompleteBackProgressAsync();
```

当抽屉尚未挂载或目标位置已关闭时，投递进度返回 false。手势被宿主取消时调用 `await sheet.CancelBackProgressAsync()`。与固定 Core 一致，取消会立即恢复形状，随后关闭抽屉；从抽屉同侧完成手势时，水平拉伸会在关闭过程中以弹簧收回。
真实 OS 触摸、文字及屏幕阅读器仍需单独验证。

Catalog 示例见 [NavigationDrawerDemo.axaml](../../../Material3Expressive.Catalog/NavigationDrawerDemo.axaml)；
Dismissible 页包含原生 Slider，可独立调节数值。
状态确认顺序、已接受数值差异与验证入口见 [INTERNALS.md](INTERNALS.md)。

### Sheet 与项目形状

三种 `DrawerSheet` 和 `NavigationDrawerItem` 均支持 `Shape`，可独立设置。非空形状覆盖 `CornerRadius`；
设回 null 恢复主题。形状参与表面、内容和项目波纹裁剪；选择状态仍由应用控制。

```xml
<m3:ModalDrawerSheet>
  <m3:ModalDrawerSheet.Shape><m3:CutCornerShape TopEnd="36" BottomEnd="16" /></m3:ModalDrawerSheet.Shape>
  <m3:NavigationDrawerItem Content="Inbox" IsSelected="True">
    <m3:NavigationDrawerItem.Shape><m3:RoundedCornerShape TopStart="25%" BottomEnd="25%" /></m3:NavigationDrawerItem.Shape>
  </m3:NavigationDrawerItem>
</m3:ModalDrawerSheet>
```

逻辑角随 RTL 翻转；打开过冲时仍由容器缩放表面并反向缩放内容。
Catalog 的 Modal 页同时展示 Sheet 和项目切角，保留方向切换、拖动与选择操作。

自定义开合动画中改变面板宽度时，状态在下一动画帧按最后一次布局的宽度重新选择锚点，调用方可继续等待同一个任务。
