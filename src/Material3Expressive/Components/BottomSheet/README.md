# BottomSheet

底部面板提供隐藏、部分展开和展开三个状态。`BottomSheet` 在树内呈现，`BottomSheetScaffold` 组合常驻面板与页面，`ModalBottomSheet` 在窗口覆盖层中提供模态面板、遮罩与焦点约束。
先完成[公共接入](../../../../docs/GETTING_STARTED.md)。

## 基础用法

```xml
<Grid xmlns="https://github.com/avaloniaui"
      xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
      xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia"
      Height="600" ClipToBounds="True">
  <TextBlock Text="页面内容" Margin="24" />
  <m3:BottomSheet x:Name="Sheet">
    <Border Height="400" Padding="24">
      <TextBlock Text="面板内容" />
    </Border>
  </m3:BottomSheet>
</Grid>
```

在挂载和首次布局后调用 `await Sheet.State.ShowAsync()` 显示面板。

## 变体与属性

模态面板的声明不占布局空间。设置 `IsOpen=True` 后自动显示到部分展开（禁用该状态时完全展开）；
恢复为可见状态时保留该状态。`DismissRequested` 在用户隐藏完成后通知，应用负责将 `IsOpen` 设为 false：

```xml
<m3:ModalBottomSheet xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia"
    x:Name="Modal" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    IsOpen="{Binding IsSheetOpen, Mode=TwoWay}" DismissRequested="OnModalDismissed">
  <Border xmlns="https://github.com/avaloniaui" Height="400" Padding="24">
    <TextBlock Text="选择一个目的地" />
  </Border>
</m3:ModalBottomSheet>
```

```csharp
private void OnModalDismissed(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    => Modal.IsOpen = false;

// 程序化关闭先等待隐藏，然后移除模态呈现。
await Modal.State.HideAsync();
if (!Modal.State.IsVisible) Modal.IsOpen = false;
```

`IsPresented` 表示模态层仍存在；单独 HideAsync 不移除该层，也不触发关闭请求。
直接设置 `IsOpen=False` 会立即移除并取消正在运行的动画。
`ShouldDismissOnBackPress` 和 `ShouldDismissOnClickOutside` 分别控制返回/Escape 与遮罩点击。
Escape 在完全展开时先部分收起，再次按下才隐藏；禁用部分展开时直接隐藏。
`ScrimColor` 定制遮罩颜色，设为 null 同时去除遮罩绘制与点击动作；透明颜色仍保留点击动作。
模态变体默认 `TonalElevation=0`，其余面板外观与内容槽沿用下文用法。

默认每个控件独立持有 `SheetState`，也可绑定应用持有的状态。类型位于 `Material3Expressive.Components`。

```csharp
Sheet.State = new SheetState(SheetValue.Hidden,
    enabledValues: [SheetValue.Hidden, SheetValue.Expanded],
    confirmValueChange: value => value != SheetValue.Hidden || CanClose());
await Sheet.State.ExpandAsync();
await Sheet.State.HideAsync();
```

`ShowAsync` 优先选择部分展开；`ExpandAsync`、`PartialExpandAsync`、`HideAsync` 指定目标。
对于树内或模态面板，`Sheet.State = SheetState.CreateLegacy();` 让半展开停靠点随内容高度出现。
面板实际高度（含手柄）超过宿主一半时，ShowAsync 可停在半屏；等于或小于一半时直接展开。
`skipPartiallyExpanded` 可始终跳过半展开，`skipHiddenState` 可禁止 HideAsync。
用 `SheetState.CreateLegacy(initialValue: savedValue)` 可恢复先前记录的 CurrentValue，再按新宿主计算锚点。
Scaffold 的常驻面板按 SheetPeekHeight 设置停靠点。

启用状态必须包含 Expanded 和初始状态；对未启用的 Hidden/PartiallyExpanded 发出对应请求会抛异常。
异步操作接受取消令牌，新操作、拖动和卸载会取消旧动画；调用方可处理 `OperationCanceledException`。
`CurrentValue` 是最后停稳的状态，`TargetValue` 是当前目标；`IsVisible` 可在动画结束前改变。
`CurrentOffset` 和位置阈值使用 DIP，首次布局前 offset 为 NaN，`RequireOffset()` 会报告未初始化。

`GesturesEnabled` 控制直接拖动及嵌套滚动，手柄仍可点击。`BackHandlerEnabled` 控制 Escape：
展开时先部分收起，否则隐藏。`DismissRequested` 报告用户关闭或拖动隐藏，程序化 HideAsync 不触发该事件。
关闭父级手势不会取消内容按钮已经开始的点击；例如面板内的 Done 按钮仍可独立执行。
内容中的原生 Slider / Thumb 开始拖动后由子控件持有该手势，不同时拖动面板。

`BottomSheetScaffold.State` 是 `BottomSheetScaffoldState`，包含 `BottomSheetState` 和 `SnackbarHostState`。
默认只启用 PartiallyExpanded / Expanded，停在 56 DIP 的 `SheetPeekHeight`；展开后点击手柄返回 peek。
需要允许隐藏时传入包含 Hidden 的 SheetState。标准面板不安装 Escape 关闭处理。

```xml
<m3:BottomSheetScaffold xmlns="https://github.com/avaloniaui"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia"
    x:Name="Page" Height="600" SheetPeekHeight="56">
  <m3:BottomSheetScaffold.TopBar>
    <Border Height="64"><TextBlock Text="保存的位置" Margin="24,0" /></Border>
  </m3:BottomSheetScaffold.TopBar>
  <m3:BottomSheetScaffold.SheetContent>
    <Border Height="360" Padding="24"><TextBlock Text="面板内容" /></Border>
  </m3:BottomSheetScaffold.SheetContent>
  <Border Padding="{Binding ContentPadding, ElementName=Page}"
          m3:MaterialWindowInsets.ConsumePadding="{Binding ContentPadding, ElementName=Page}">
    <TextBlock Text="页面内容" />
  </Border>
</m3:BottomSheetScaffold>
```

通过 `Page.State.BottomSheetState.ExpandAsync()` 展开；
`Page.State.SnackbarHostState.ShowSnackbarAsync("已保存")` 使用默认消息宿主。
正文已经避让顶部栏，`ContentPadding` 只提供底部 peek 留白，是否应用由正文决定。

## 内容槽与定制

`Content` / `ContentTemplate` 提供面板内容，内容自然高度加上手柄及 Insets 决定面板高度。
默认最大宽度 `SheetMaxWidth` 为 640 DIP，居中放置。`Background`、`Foreground`、`CornerRadius`、
`TonalElevation`、`ShadowElevation` 定制表面。`WindowInsets` 按物理左、上、右、下传入，自动扣除当前布局已消费的部分。
独立面板默认避开底部安全区，模态面板避开上下安全区，两者都包含停靠键盘。常驻 `BottomSheetScaffold` 不自动添加这层留白。

本轮授权的迁移适用于带系统栏、软键盘或嵌套边距的布局。需要旧零值时显式设置 `WindowInsets="0"`。
旧说明曾称左右值为逻辑边。已有物理传值保持不变，使用 start/end 数据的调用方应在 RTL 下交换左右后再传入。
模态面板使用独立窗口消费根。要抵扣页面的同一组留白，在 `ModalBottomSheet` 本身声明 `MaterialWindowInsets.ConsumeInsets`。
删除曾为模板内容手工扣除边距的代码。使用自定义模板时让 `MaterialWindowInsetsPadding` 包住手柄和正文，绑定 `Insets="{TemplateBinding WindowInsets}"`。

`DragHandle="{x:Null}"` 隐藏手柄。自定义手柄使用 `DragHandleTemplate`；直接提供控件时同时设 `DragHandleTemplate="{x:Null}"`。

三种面板的默认手柄都可以独立使用。外观尺寸由 `HandleWidth` / `HandleHeight` 指定，
默认 32 × 4 DIP，上下各预留 22 DIP。`Width` / `Height` 设置包含留白的外框。
在默认手柄或上下留白处悬停、按住时，只有横条高亮。留白仍可点击和拖动。自定义手柄模板自行提供悬停和按压效果。
启用 [Compact](../../../../docs/COMPACT_DENSITY.md) 时，面板默认最大宽度为 512 DIP，
手柄为 28 × 4 DIP，`Padding` 上下各 12 DIP，Scaffold 的 `SheetPeekHeight` 默认 36 DIP。
手柄和正文的实际测量高度共同决定展开位置。应用设置的 `Padding`、`SheetMaxWidth` 和 `SheetPeekHeight` 优先。
在模板中可以直接复用这套留白与本地化描述，设置颜色或形状：

```xml
<m3:BottomSheet.DragHandleTemplate>
  <DataTemplate>
    <m3:BottomSheetDragHandle HandleWidth="52" HandleHeight="8" Background="#6750A4">
      <m3:BottomSheetDragHandle.Shape>
        <m3:CutCornerShape TopStart="50%" BottomEnd="50%" />
      </m3:BottomSheetDragHandle.Shape>
    </m3:BottomSheetDragHandle>
  </DataTemplate>
</m3:BottomSheet.DragHandleTemplate>
```

手柄单独放置时提供图形及无障碍名称。放入面板的手柄槽后，面板提供点击、拖动、提示和状态动作。

标准脚手架另有 `SheetContent`、`TopBar`、`SnackbarHost` 及各自 Template 槽。
`SheetBackground` / `SheetForeground` / `SheetCornerRadius`、`SheetTonalElevation` / `SheetShadowElevation`
定制面板，默认色调高度 0、阴影高度 1；`SheetDragHandle` / `SheetDragHandleTemplate` 定制手柄。
`SheetSwipeEnabled` 禁止拖动；Snackbar 在部分展开时放到面板顶部，其余状态放到宿主底部。

## 使用限制与注意事项

放在有明确可用宽高的 Grid 等容器中，不要放进沿垂直方向无限测量的 StackPanel 或 ScrollViewer。
外层容器负责裁剪移动到其边界外的内容。短内容的部分展开位置与完全展开位置相同；内容增长后会保持完全展开。

三种面板默认自动连接内容中唯一的纵向物理 `ScrollViewer`。向上触摸先展开面板，再滚动正文；
反向时正文先回到顶部，剩余位移收起面板。释放后按实际剩余速度执行面板吸附；关闭
`GesturesEnabled` / `SheetSwipeEnabled` 只禁止面板消费，正文仍可滚动。
正文的水平滚动须设为 `Disabled`；逻辑滚动、双轴及多个并列主视口不自动连接。
树内 `BottomSheet.IsScrollConnected` 可查询物理视口的接线状态，替换内容、状态及卸载时自动重接或释放。
滚轮选择器和日历纵列也会[自动分发](../../Foundation/Input/README.md#嵌套滚动)到面板，受同一 `AutoConnectScroll` 和手势开关控制。

```xml
<m3:BottomSheet>
  <ScrollViewer HorizontalScrollBarVisibility="Disabled" VerticalScrollBarVisibility="Auto">
    <StackPanel><!-- 可滚动的业务内容 --></StackPanel>
  </ScrollViewer>
</m3:BottomSheet>
```

内容默认得到扣除手柄后的有限可用高度；需要较短面板时可给 ScrollViewer 设置 Height 或 MaxHeight。
自定义宿主仍可把嵌套滚动前置、剩余位移和速度交给 `OnPreScroll`、`OnPostScroll`、
`OnPreFlingAsync`、`OnPostFlingAsync`（DIP 与 DIP/s）。迁移已有手动接线时，把三种面板的
`AutoConnectScroll` 设为 false，避免同一笔输入被自动和手动协议重复分发。
模态面板要求 Window 模板包含 `PART_VisualLayerManager`，默认 Material 窗口主题已提供；
面板使用当前客户区。自定义系统边距或键盘读数见[窗口覆盖](../../../../docs/DECISIONS.md#72-窗口边距的默认来源与选边本轮授权)。
Catalog 用 `--bottom-sheet`、`--bottom-sheet-scaffold` 或 `--modal-bottom-sheet` 启动。
`--bottom-sheet` 的目的地列表演示真实滚动正文与面板联动。

内部机制与验证范围见 [INTERNALS.md](INTERNALS.md)。

### 显式形状

`BottomSheet.Shape`、`ModalBottomSheet.Shape` 和 `BottomSheetScaffold.SheetShape` 接受共享 `MaterialShape`。
可以使用逻辑切角、百分比圆角或自定义路径；Shape 非空时覆盖 CornerRadius，清空后恢复圆角与主题 Token。
形状只控制表面、阴影与内容裁剪，不修改面板锚点、手势和展开状态。

```xml
<m3:ModalBottomSheet IsOpen="{Binding IsSheetOpen}">
  <m3:ModalBottomSheet.Shape>
    <m3:CutCornerShape TopStart="36" TopEnd="12" />
  </m3:ModalBottomSheet.Shape>
  <Border Height="400" Padding="24"><TextBlock Text="Sheet content" /></Border>
</m3:ModalBottomSheet>
```

常驻面板将同一对象设置到 `SheetShape`。逻辑角随 FlowDirection 镜像；百分比以表面较短边计算，随尺寸变化重新求值。
Catalog 的模态面板演示百分比圆角，Scaffold 演示非对称切角，可继续展开、收起和拖动。

### 辅助技术动作

拖动手柄除原有点击和 ExpandCollapse 操作外，还向自动化树暴露带本地化名称的展开、收起和关闭按钮。
展开仅在 PartiallyExpanded 状态提供；其他状态有部分展开锚点时提供收起。关闭直接请求 Hidden，
不先循环到 Expanded；动画完成后模态/树内面板沿用 DismissRequested，仍由应用移除声明。
Scaffold 只有多个锚点且允许手势时提供这些动作，未启用 Hidden 时不提供关闭。
关闭手势后命名动作消失，但手柄原有点击仍按上游保留。ConfirmValueChange 继续决定状态请求是否执行。

这些是手柄下的虚拟自动化节点，不增加可见按钮、键盘 Tab 停靠点或布局空间；
屏幕阅读器的实际平台呈现仍需真实设备验证。

### 预览系统返回

模态面板支持[窗口统一入口](../../Foundation/Overlays/README.md)。本轮授权后，在最上层且允许返回的面板上，`OverlayBackGesture.TryBegin(window, out var gesture)` 可以成功。窗口只转发一次原始进度。完成时调用 `gesture.Commit()`，平台已产生 BackRequested 时省略这一调用。取消使用 `gesture.Cancel()`。

保留直接面板接入的应用无需改动。同一手势只选一种入口，避免两次触发收起。

树内 `BottomSheet` 与 `ModalBottomSheet` 均可接收宿主提供的原始返回进度。每次移动调用 `sheet.TryUpdateBackProgress(progress)`，进度范围为 0 到 1；返回 false 表示当前面板未接手。取消调用 `await sheet.CancelBackProgressAsync()`，完成调用 `await sheet.CompleteBackProgressAsync()`。展开并有部分展开锚点时先收起，否则沿用关闭请求和应用的状态确认。Catalog 的面板示例提供预览、取消和完成按钮。
