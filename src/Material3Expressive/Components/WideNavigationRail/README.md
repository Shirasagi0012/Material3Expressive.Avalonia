# WideNavigationRail / ModalWideNavigationRail

`WideNavigationRail` 在窄图标列与宽标签列之间展开/收起，目的地使用 `WideNavigationRailItem`。
`ModalWideNavigationRail` 在当前窗口客户区展开为浮层。只需要固定窄侧栏时见
[NavigationRail](../NavigationRail/README.md)。首次使用请完成[公共接入](../../../../docs/GETTING_STARTED.md)。

## 最小示例

Rail 默认创建独立的 Collapsed 状态。Standard 收起宽 96 DIP，展开宽 220–360 DIP。Compact 收起宽 56 DIP，展开宽 164–248 DIP。展开后的实际宽度由内容决定。
下面显示初始选择；应用负责选择和展开动作。

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia">
  <Grid ColumnDefinitions="Auto,*">
    <m3:WideNavigationRail x:Name="Rail">
      <m3:WideNavigationRail.Header>
        <m3:IconButton Symbol="Menu" />
      </m3:WideNavigationRail.Header>
      <m3:WideNavigationRailItem Label="主页" IsSelected="True">
        <m3:WideNavigationRailItem.Icon>
          <m3:MaterialSymbol Symbol="HomeAndGarden" Width="24" Height="24" />
        </m3:WideNavigationRailItem.Icon>
      </m3:WideNavigationRailItem>
      <m3:WideNavigationRailItem Label="搜索">
        <m3:WideNavigationRailItem.Icon>
          <m3:MaterialSymbol Symbol="Search" Width="24" Height="24" />
        </m3:WideNavigationRailItem.Icon>
      </m3:WideNavigationRailItem>
    </m3:WideNavigationRail>
    <TextBlock Grid.Column="1" Margin="24" Text="页面内容" />
  </Grid>
</UserControl>
```

后续片段沿用相同命名空间。`Items` / `ItemsSource` / `ItemTemplate` 沿用 ItemsControl，
数据模板应生成 WideNavigationRailItem。

## 展开状态与目的地

在事件处理器或 ViewModel 命令中调用同一个 `WideNavigationRailState`；动画方法必须在挂载后、UI 线程调用：

```csharp
// Rail 是上方已挂载的具名控件；这些是可选操作，不要求依次执行。
await Rail.State.ToggleAsync();
await Rail.State.ExpandAsync();
await Rail.State.CollapseAsync();
```

普通和模态宽栏也可以绑定到应用实现的 `IWideNavigationRailState`。在 UI 线程发出
`PropertyChanged(nameof(TargetValue))` 后，栏和目的地会过渡到新布局。模态返回和遮罩关闭
调用状态的 `CollapseAsync`，应用可在导航流程完成后发布目标。Catalog 的 Insets 示例使用
`PageRailState` 立即更新页面模式，栏宽和项目仍按主题运动。

迁移旧代码时，将 `rail.State = new(...)` 改为 `rail.State = new WideNavigationRailState(...)`。
读取状态的变量用 `var` 或 `IWideNavigationRailState`，订阅接口的标准 `INotifyPropertyChanged`。
原先编译的调用方需重新构建。

默认状态的构造器或未挂载时的 SnapToAsync 可设置初值。State 可绑定到 ViewModel；同一宿主中多个 Rail 可共享状态，
最后一个消费者卸载时取消动画，重挂载从保存的目标恢复。
本轮授权后，同一 UI 线程内其他窗口还有消费者时，时钟随之转交，原操作结束，剩余窗口恢复保存的目标。
若需独立的动画或主题，为每个窗口分配自己的状态。方法接受 CancellationToken，反向操作可取消旧任务。
布局跟随 `TargetValue`；`CurrentValue` 不是稳定的“当前宽/窄”指示器，弹簧过冲时也可能返回 Collapsed。

```xml
<m3:WideNavigationRailItem Label="主页" IsSelected="{Binding IsHomeSelected}"
                          Command="{Binding NavigateHome}" />
```

片段假设 DataContext 提供相应状态和 ICommand，编译绑定需声明 x:DataType。
Click、Command、Enter/Space 松开、自动化 Select 都只请求导航；应用负责更新 IsSelected 和互斥选择。
支持 CommandParameter、CanExecute 与 IsEnabled。无标签目的地应设置 AutomationProperties.Name。

## 内容、排列与定制

Header / HeaderTemplate、Icon / IconTemplate、Label / LabelTemplate 接受内容和数据模板。
只设置 `IconTemplate` 也会显示图标槽，即使 `Icon` 为 null；模板可针对 null 数据创建内容。
无显式尺寸的 MaterialSymbol 默认使用 WideNavigationRail IconSize Token 24 DIP；显式 `Width` / `Height` 优先，
自定义图标尺寸参与布局，不会被 Rail 限制。字符串标签随布局使用 LabelMedium / LabelLarge；显式文字控件可覆盖排版。
Item 的可空 `IconPosition` 默认跟随 Rail 的展开目标；显式 Top / Start 可以独立固定位置。
独立 Item 可用 RailExpanded 选择目标形态。IndicatorPadding 非空时固定指示器留白，
否则在 CollapsedIndicatorPadding / ExpandedIndicatorPadding 之间插值。

```xml
<m3:WideNavigationRail Arrangement="{x:Static m3:NavigationRailArrangement.Center}"
                       ContentPadding="0,24,0,0">
  <m3:WideNavigationRailItem Label="主页" IsSelected="True" IconPosition="Start" />
</m3:WideNavigationRail>
```

Arrangement 还有 Top、Bottom、SpaceBetween、SpaceAround、SpaceEvenly；它们使用 x:Static 对象，
不是枚举字符串。自定义等距排列用 C# 的
`NavigationRailArrangement.SpacedBy(8, Avalonia.Layout.VerticalAlignment.Center)`。
标准 Center 相对整栏居中，有 Header 时其他排列使用 Header 下方空间；SpacedBy 的 Center 与标准 Center 不同。

需要将某项靠底、反向或采用非均匀间距时，可以派生不可变 `NavigationRailArrangement`：

```csharp
sealed record FooterArrangement : NavigationRailArrangement
{
    public override void Arrange(double density, int totalSize, ReadOnlySpan<int> sizes, Span<int> positions)
    {
        var top = 0;
        for (var index = 0; index < sizes.Length; index++)
        {
            positions[index] = index == sizes.Length - 1 ? Math.Max(top, totalSize - sizes[index]) : top;
            top += sizes[index];
        }
    }
}
// Rail.Arrangement = new FooterArrangement();
```

回调接收整数物理像素，`density` 用于把自定义 DIP 值换算为像素。`sizes` 已含栏的项间距（末项除外），
不应重复添加默认间距；写入的坐标始终从物理顶部起算，RTL 不反转纵向顺序。
自定义排列使用 Header 下方空间，包括展开动画时的实时测量尺寸；只有内置 Center 特殊处理整栏居中。
配置变化时替换排列对象；不在回调内修改控件或启动动画。普通与 Modal 使用同一接口。
Catalog 的“自定义目的地排列”可切换末项靠底，并同步到模态示例。原有静态成员和 SpacedBy 不需要迁移。

默认取窗口系统栏的上、下和起始边，RTL 时起始边在右。显式 `WindowInsets` 是物理 Thickness，RTL 不交换物理边。
本轮授权后，在带系统栏的窗口如需原先的零留白，直接设置 `WindowInsets="0"`。模态浮层默认还会避开停靠键盘，宿主已处理时设 `UseSoftwareKeyboardInset="False"`。
`ContentPadding` 为逻辑边，默认顶部 Standard 为 44 DIP，
Compact 为 8 DIP。Compact 的 Header 间距为 8 DIP，收起时项间距为 2 DIP。收起和展开的目的地最小高度分别为 40 和 34 DIP，较大的图标或文字可撑高项目。模态 Rail 采用同一组默认值。
Background / Foreground / CornerRadius 控制容器。Item 可分别覆盖 SelectedIconColor、IndicatorColor、
两种位置的 SelectedTextColorTopIconPosition / SelectedTextColorStartIconPosition，以及未选中和禁用内容色。
环境 Foreground 不能代替这些状态色；统一定制见[公共 Token 接入](../../../../docs/GETTING_STARTED.md)。

## 模态 Rail

Modal 与普通 Rail 共用 State 和 Item API。`HideOnCollapse="False"` 保留收起态占位；true 不占布局空间，
并启用水平拖动关闭。展开浮层覆盖整个 TopLevel 客户区，与 Rail 在页面中的位置无关。

本轮授权调整非活动内容的生命周期。展开栏收起后卸载 ExpandedHeader，隐藏式栏也会卸载内联标题和项目。
嵌套弹层随所在内容退出窗口，保留原打开请求。需要在关闭期间保存的状态请放在数据或外部 State 中，
依赖窗口的操作请等到相应控件重新 Loaded 后执行。外部状态收起时，隐藏式栏的水平位移也改为帧末接收目标。
请等待下一帧读取位移，直接拖动和点击遮罩无需改变。点击遮罩关闭的过程中，改变栏宽会更新关闭位置，
重新拖动会接管这次移动。需要观察外部状态时请订阅 State 的属性通知，避免依赖异步续体的先后顺序。

```xml
<m3:ModalWideNavigationRail x:Name="ModalRail" HideOnCollapse="True">
  <m3:ModalWideNavigationRail.Header>
    <m3:IconButton Symbol="Menu" />
  </m3:ModalWideNavigationRail.Header>
  <m3:ModalWideNavigationRail.ExpandedHeader>
    <m3:IconButton Symbol="Menu" />
  </m3:ModalWideNavigationRail.ExpandedHeader>
  <m3:WideNavigationRailItem Label="主页" IsSelected="True" />
</m3:ModalWideNavigationRail>
```

此片段默认关闭，可从页面外部按钮的处理器调用 `await ModalRail.State.ExpandAsync()`。
Header 用于收起态，ExpandedHeader 用于展开态；直接传 Control 时必须为两个实例。
使用 Header 数据及 HeaderTemplate 时，展开槽默认复用数据和模板生成第二份内容。
ExpandedHeaderTopPadding 提供展开 Header 的额外顶部留白。

宿主需要 PopupOverlayLayer，标准 Window 模板可提供；自定义 Window 模板须包含名为
`PART_VisualLayerManager` 的 VisualLayerManager。仅在页面中启用普通 OverlayLayer 不足以承载当前实现。
浮层背景/内容色使用 ModalBackground / ModalForeground，遮罩为 ScrimBrush；
CollapsedCornerRadius / ExpandedCornerRadius 默认 0 / 16 DIP。

Modal 阻挡背景输入并约束焦点，关闭后恢复原焦点。Escape 在 KeyUp 关闭，
ShouldDismissOnBackPress 控制窗口返回及其预览，不禁用 Escape。
面板和遮罩的辅助技术名称随当前 UI 语言读取，简体中文默认为“侧边导航栏”和“关闭此栏”。设置 `ModalWideNavigationRail` 的 `AutomationProperties.Name` 可以命名面板；模板中的面板或遮罩也可分别设置自己的名称。清除应用名称后恢复默认译文。

### 预览系统返回

宿主能取得连续进度时，可以使用[窗口返回会话](../../Foundation/Overlays/README.md#连续返回本轮授权)。
每次调用 `gesture.Update(progress, fromLeftEdge, touchY)` 都传物理起始边。与导轨同侧时向外拉伸，另一侧向内收缩。
取消时回弹，提交时经由窗口的 BackRequested 请求收起。State 可以拒绝收起。系统已经派发返回事件时无需再次提交。

本轮授权加入这项可选接入。默认模板使用两层 MaterialSurface，自定义模板提供 PART_ModalSurface 与其内部的 PART_BackContent，
依次将 RenderTransformOrigin 设为 `0%,50%` 和 `100%,50%`。未提供内层时仍可执行普通返回。回退时移除宿主的连续进度调用即可。

## 使用边界

展开/收起的纵向布局有已确认的连续化适配；自定义模板或 ItemContainerTheme 若给移动容器重新启用
UseLayoutRounding，会重新量化运动。同一 UI 线程的两个窗口可共享 State。提供时钟的窗口最后一个视图卸载时，
新窗口按保存的目标接续。新窗口还没有可用的状态动画时，展开与收起会抛出 InvalidOperationException，
不会排队。提供有效配置后可再次调用。窗口交接与恢复已经在 Headless 下验证，见[决定 74](../../../../docs/DECISIONS.md#74-多个视图使用同一动画状态本轮授权)
和[恢复用例](../../../../tests/Material3Expressive.Tests/NavigationMotionReadinessTests.cs)。
真实文字、触屏拖动、屏幕阅读器及跨物理屏幕的 DPI 变化尚未验收。
宿主负责提供系统返回进度，Android 设备手势尚未实测。退选时指示器个别帧有 1 级通道差。

Catalog 的 [MainWindow](../../../Material3Expressive.Catalog/MainWindow.axaml) 展示 Wide 与两种 Modal 模式；
状态生命周期、适配依据及复现入口见 [INTERNALS.md](INTERNALS.md)。

## 自定义逻辑形状

普通 Rail 的 `Shape`、Modal 的 `CollapsedShape` / `ExpandedShape` 接受共享 `MaterialShape`。
设置为 null 时分别继续使用 CornerRadius、CollapsedCornerRadius / ExpandedCornerRadius 的默认值或用户覆盖。
Modal 两个形态独立，继承的普通 Shape 不参与 Modal 模板。

```xml
<m3:ModalWideNavigationRail>
  <m3:ModalWideNavigationRail.CollapsedShape>
    <m3:CutCornerShape TopEnd="16" />
  </m3:ModalWideNavigationRail.CollapsedShape>
  <m3:ModalWideNavigationRail.ExpandedShape>
    <m3:RoundedCornerShape TopStart="20%" TopEnd="8%" BottomEnd="16" />
  </m3:ModalWideNavigationRail.ExpandedShape>
</m3:ModalWideNavigationRail>
```

逻辑 start/end 遵循 FlowDirection，百分比跟随当前容器尺寸；对象属性变更即时更新 outline，
不重置状态、目的地选择或展开动画。Catalog 普通 Rail 和隐藏式 Modal 提供切角示例。

## 普通宽栏的嵌套 Insets

`WideNavigationRail.WindowInsets` 自动扣除祖先已消费的物理 Insets，并向 Header 和项目内容发布本栏消费量。
它可以放在 `MaterialWindowInsetsPadding` 内；项目内部再次请求相同 Insets 不会重复留白。
展开与收起沿用同一消费链，`ContentPadding` 仍是独立的内容间距，不算窗口 Insets 消费。
Catalog 的“导航容器消费 Insets”提供切换外层 Insets、展开与收起的组合。
此前手工减去祖先消费量的调用方应改传完整 Insets。

## 模态宽栏的 Insets 作用域

`ModalWideNavigationRail` 的内联收起栏继承页面祖先消费；展开的独立弹层与固定桌面 Dialog 一样，
从新的 Insets 消费根开始。页面祖先已消费的 Insets 不会抵扣浮层 Insets。
直接设在 Rail 上的 `MaterialWindowInsets.ConsumePadding` / `ConsumeInsets` 则作为调用方自身修饰，
在两种呈现中均有效。物理 `WindowInsets` 扣除当前根消费后的剩余量，再向 Header、项目和嵌套内容发布消费，
因此子图标再次请求同一 Insets 不会重复留白。

```xml
<Border m3:MaterialWindowInsets.ConsumeInsets="40">
  <m3:ModalWideNavigationRail WindowInsets="13,7,5,11">
    <m3:WideNavigationRailItem Label="Home">
      <m3:WideNavigationRailItem.Icon>
        <m3:MaterialWindowInsetsPadding Insets="13,7,5,11">
          <m3:MaterialSymbol Symbol="HomeAndGarden" />
        </m3:MaterialWindowInsetsPadding>
      </m3:WideNavigationRailItem.Icon>
    </m3:WideNavigationRailItem>
  </m3:ModalWideNavigationRail>
</Border>
```

上例内联栏的窗口留白为零，展开浮层仍有完整物理 Insets；在 Rail 本身设置 `ConsumeInsets="30"`
时两处都不再留白。`ConsumePadding` 是逻辑 start/end，可与 RTL 配合；它只声明消费，不应用实际留白。
`ContentPadding` 保持独立内容间距，不发布为 Insets 消费。运行时更新、密度变化与反复开关自动更新消费根；
项目或 Header 移出后可在另一处重用，不会保留旧栏的消费来源。
此前自行减去祖先消费的调用方，应传完整 Insets 并删除手工抵扣。Catalog 的隐藏式 Modal 演示这一组合。

### 项目交互源

`WideNavigationRailItem.InteractionSource` 可接收应用的 `MaterialInteractionSource`，用于观察原生按压、释放和取消，或发布悬停、焦点及按压预览。将它设回 null 恢复项目自身的源。外部按压只显示反馈，目的地仍由点击和 `IsSelected` 控制。Catalog 的 Shared feedback 示例将宽轨项目与选择控件连接到同一悬停源。
