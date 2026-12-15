# AppBar

## 自适应动作行与列

`AppBarRow` / `AppBarColumn` 按可用宽度 / 高度排列动作，放不下的连续后缀进入独立
`DropdownMenu`。可以放在 TopAppBar 的 Items 中，也可独立使用。`MaxItemCount` 包含
溢出按钮：限制为 3 且项目超过 3 个时，最多显示两个动作和一个溢出按钮；恰好 3 个且
尺寸足够时显示全部动作。默认不限数量，仍受布局空间约束。
保留上游边界：0 或负数不触发数量截断；多个项目时设为 1 可只显示溢出按钮。

```xml
<m3:AppBarRow x:Name="Actions" MaxItemCount="3" MaxWidth="192">
  <m3:AppBarAction Label="保存" Icon="{m3:Symbol Save}" Command="{Binding SaveCommand}" />
  <m3:AppBarToggleAction Label="收藏" Icon="{m3:Symbol Favorite}"
                       IsChecked="{Binding IsFavorite}" CheckedChangeRequested="ChangeFavorite" />
  <m3:AppBarCustomItem>
    <m3:AppBarCustomItem.Content><Button Content="更多操作" /></m3:AppBarCustomItem.Content>
    <m3:AppBarCustomItem.MenuContent>
      <m3:DropdownMenuItem Content="自定义操作" Click="CustomClick" />
    </m3:AppBarCustomItem.MenuContent>
  </m3:AppBarCustomItem>
  <m3:AppBarAction Label="分享" Icon="{m3:Symbol Share}" Command="{Binding ShareCommand}" />
</m3:AppBarRow>
```

假设 ViewModel 提供上述命令和 `IsFavorite`，宿主处理事件：

```csharp
private void ChangeFavorite(object? sender, IconCheckedChangeEventArgs e) =>
    ViewModel.IsFavorite = e.Value;

private void CustomClick(object? sender, RoutedEventArgs e)
{
    ViewModel.PerformCustomAction();
    Actions.MenuState.Dismiss();
}
```

普通动作支持 Click、Command / CommandParameter / CanExecute。切换动作只请求新状态，
不会自动修改 IsChecked。两种便捷动作在菜单中均为纯文字项目；执行回调和命令后自动关闭。
自定义菜单内容自行决定何时关闭。栏内便捷动作带 Above TooltipBox，Label 同时是可访问名称。

Icon / IconTemplate 遵循统一图标槽：`Icon="{m3:Symbol Save}"`、直接 Control、数据模板均可；
模板非 null 时即使 Icon 为 null 也创建内容。直接 Control 继承外部 DataContext，数据模板
使用 Icon 数据。默认图标尺寸通过 MaterialSymbol.DefaultSize 提供 24 DIP 提示，不缩放自定义控件。

ItemsSource / ItemTemplate 支持数据集合，模板根须是 AppBarAction、AppBarToggleAction 或
AppBarCustomItem。自定义项的 Content / ContentTemplate 与 MenuContent / MenuContentTemplate
分别构建两套树，不可把同一个 Control 同时放入两槽。集合、尺寸和 MaxItemCount 可动态变化。
AppBarColumn 使用完全相同的项目 API，例如 `new AppBarColumn { MaxHeight = 144 }`。

每个栏拥有独立的只读 MenuState（IsShowing、Show、Dismiss）。OverflowIndicatorTemplate 可替换
默认 MoreVert 按钮和提示，其 DataContext 是该 MenuState。公开 `AppBarOverflowIndicator` 可在模板内或栏外使用，
通过显式 `MenuState` 点击切换开闭；没有状态时只显示按钮与提示。`Description` 同时提供提示与可访问名称。
例如将默认提示本地化并使用独立配色：

```xml
<m3:AppBarRow.OverflowIndicatorTemplate>
  <DataTemplate x:DataType="m3:AppBarMenuState">
    <m3:AppBarOverflowIndicator MenuState="{Binding}" Description="更多操作"
        ContainerColor="#E8DEF8" ContentColor="#1D192B"
        DisabledContainerColor="#E6E0E9" DisabledContentColor="#79747E" />
  </DataTemplate>
</m3:AppBarRow.OverflowIndicatorTemplate>
```

将该属性元素放入已有 `AppBarRow`。栏外使用 `<m3:AppBarOverflowIndicator MenuState="{Binding MenuState, ElementName=Actions}" />`。
`Shape` 接受 `MaterialShape`，`InteractionSource` 与 IconButton 使用相同的共享反馈源。
默认容器透明，图标跟随环境 `Foreground`；禁用图标的透明度使用禁用 Token 替换，显式禁用颜色则原样使用。
`IsEnabled="False"` 禁止菜单切换，仍保留工具提示；默认英文 `Description` 由应用按需要本地化。
Row 支持 RTL 的逻辑起点，Column 从上到下、横向对齐逻辑起点。

菜单复用独立 DropdownMenu 的窗口内宿主、焦点、Escape、外部点击和退出保留；窗口初始化见
[公共接入](../../../../docs/GETTING_STARTED.md)。实现及验证边界见 [INTERNALS](INTERNALS.md#appbarrow--appbarcolumn)。

本目录提供库控件 `TopAppBar` 及六种顶部变体、`BottomAppBar` / `FlexibleBottomAppBar`，
以及可选的滚动状态和 `AppBarScrollScope`。栏内按钮仍使用普通事件和命令。
首次使用请完成[公共接入](../../../../docs/GETTING_STARTED.md)。

## 最小示例

静态栏不需要 ScrollBehavior。标题、导航按钮和动作是不同槽；直接子项进入动作行。

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia">
  <m3:TopAppBar Title="收件箱" VerticalAlignment="Top">
    <m3:TopAppBar.NavigationIcon>
      <m3:IconButton Symbol="Menu" />
    </m3:TopAppBar.NavigationIcon>
    <m3:IconButton Symbol="Search" />
  </m3:TopAppBar>
</UserControl>
```

后续片段使用相同命名空间。按钮可设置 Click、Command、CommandParameter、IsEnabled；
AppBar 自己不发出导航或动作事件。绑定命令时由 DataContext 提供相应 ICommand；
启用编译绑定的视图还需正确的 `x:DataType`。

## 顶部变体与标题槽

- `TopAppBar` / `CenterAlignedTopAppBar`：默认高 64 DIP，分别使用起始侧/居中标题
- `MediumTopAppBar` / `LargeTopAppBar`：两行，默认展开高 112 / 152 DIP，折叠高 64 DIP
- `MediumFlexibleTopAppBar`：无/有副标题时默认展开高 112 / 136 DIP
- `LargeFlexibleTopAppBar`：无/有副标题时默认展开高 120 / 152 DIP
- `TwoRowsTopAppBar`：可配置两行入口，默认高度同 MediumFlexible

Compact 下单行及折叠高度为 44 DIP。Medium / Large 默认展开高 76 / 88 DIP。Flexible 变体无副标题时为 76 / 84 DIP，有副标题时为 96 / 104 DIP。标题可以撑高所在行。导航图标或操作较高时，请相应增大 `ExpandedHeight` 或双行栏的 `CollapsedHeight`。
普通 Medium/Large 的上游入口没有副标题，带副标题时使用 Small、Flexible 或 TwoRows。
TitleHorizontalAlignment 的 Left / Right 表示逻辑 Start / End；Center 相对整栏居中并避让两侧。
双行 ExpandedHeight / CollapsedHeight 的 NaN / 正无穷都使用当前变体的默认值；归一化后应有限且展开高度不小于折叠高度。
例如 `bar.CollapsedHeight = double.NaN` 会跟随 `Comp.AppBar.CollapsedHeight` 的实时资源值，
不会把 NaN 写回为常量；`bar.ClearValue(TopAppBar.CollapsedHeightProperty)` 则恢复主题绑定。
双行控件不以 ContentPadding 改写固定的双行布局。

`Title`、`Subtitle`、`NavigationIcon` 各有对应的 `...Template`；`Items` / `ItemsSource` /
`ItemTemplate` 提供动作行。标题字符串可直接使用，复杂数据配 DataTemplate。
双行需要两棵独立标题树。直接传 Control 时，请为折叠槽另给控件或显式设为 null。
使用数据和模板则可生成两份内容。本轮授权将展开标题与副标题的末行位置合并，
隐藏的子项不参与。自绘控件可用 `MaterialTextBaseline.Last` 指定相对顶边的末基线。
需要保留原有的固定间距时，在槽根显式给出原来用于对齐的行位置。

```xml
<m3:MediumFlexibleTopAppBar Title="收件箱" Subtitle="个人账户"
                            CollapsedSubtitle="{x:Null}">
  <m3:IconButton Symbol="Search" />
</m3:MediumFlexibleTopAppBar>
```

未设置折叠数据/模板时回退到展开槽；显式 null 清空相应折叠槽或取消模板回退。
显式 null 数据还会取消隐式模板回退，但可另设处理 null 的折叠模板。
`bar.ClearValue(TopAppBar.CollapsedTitleProperty)` 可恢复标题回退（C# 命名空间为 `Material3Expressive.Components`）。

## 底部栏与定制

BottomAppBar 与 FlexibleBottomAppBar 在 Standard 下默认高 80 / 64 DIP，在 Compact 下为 48 / 44 DIP。高度包含内容留白，窗口 Insets 另计。自定义内容高于可用空间时，请增大 `ExpandedHeight`。
直接子项为动作，`FloatingActionButton` / `FloatingActionButtonTemplate` 是额外槽。
`CustomContent` / `CustomContentTemplate` 非空时替换整个动作/FAB 区域，外部 Padding、Insets、背景与隐藏行为保留；
清空后恢复默认槽。模板优先于直接自定义内容。

```xml
<m3:FlexibleBottomAppBar>
  <m3:FlexibleBottomAppBar.HorizontalArrangement>
    <m3:SpacedHorizontalArrangement Space="12" Alignment="Center" />
  </m3:FlexibleBottomAppBar.HorizontalArrangement>
  <m3:IconButton Symbol="Search" />
  <m3:IconButton Symbol="Favorite" />
</m3:FlexibleBottomAppBar>
```

顶部和底部应用栏都可以用 `AppBarActionBox` 包住一个动作，按 `Weight` 分配固定动作量完后的剩余宽度。
`Fill="False"` 允许盒按内容宽度收缩，其他带权项仍取各自原先的份额。盒内按钮保持自然大小，
从逻辑起边放置。默认纵向居中，也可在盒上指定 `VerticalAlignment="Top"` 或 `"Bottom"`。
普通底栏的对齐范围是 FAB 旁内层动作行的自然高度，Flexible 底栏使用整行可用高度。

```xml
<m3:FlexibleBottomAppBar>
  <m3:AppBarActionBox Weight="1">
    <m3:IconButton Symbol="Search" />
  </m3:AppBarActionBox>
  <m3:IconButton Symbol="Favorite" />
</m3:FlexibleBottomAppBar>
```

直接子项和 ItemTemplate 的根都可使用该盒。Catalog 的 AppBar 窗口可切换搜索动作是否占满其份额。

HorizontalArrangement 支持 Start、Center、End、SpaceBetween、SpaceAround、SpaceEvenly，
以及 Absolute.Left / Right / Center / SpaceBetween / SpaceAround / SpaceEvenly 字符串。
绝对排列保留物理项目顺序；普通排列遵循 RTL。SpacedHorizontalArrangement.Space 允许负间距，
Alignment 控制整组逻辑对齐，Mirror="False" 保留物理项目顺序。
C# 使用 `MaterialHorizontalArrangement.SpacedBy(12, HorizontalAlignment.Center)`；
自定义不可变 record 可派生该类型，实现物理像素排列。自定义内容根负责自己的内部排列。

迁移：旧 `AppBarArrangement` 改为 `Material3Expressive.Foundation.MaterialHorizontalArrangement` 的同名成员；
旧 `HorizontalArrangement="SpacedBy" Spacing="12"` 改为上面的对象元素。
Spacing 属性已删除，两个 Arrangement Token 也改为共享排列类型。Catalog 的 AppBar 窗口提供排列选择与 RTL 切换。

顶栏默认取系统栏水平和上边，底栏取水平和下边。显式 `WindowInsets` 使用物理边，RTL 不交换。如需原来的零留白，设 `WindowInsets="0"`。
`ContentPadding` 使用逻辑 start/top/end/bottom。
Top 的普通容器色使用 `Background`，滚动端色使用 `ScrolledContainerColor`；内容槽使用
`NavigationIconContentColor`、`TitleContentColor`、`SubtitleContentColor`、`ActionIconContentColor`。
Top 的颜色插值支持纯色 Background；显式 null 表示透明，非纯色在布局时抛出 ArgumentException。
Bottom 使用 Background / Foreground / TonalElevation，仍支持原有 Surface 刷子能力。
需要统一跟随主题的配置，优先使用[公共 Token 覆盖](../../../../docs/GETTING_STARTED.md)。

```xml
<m3:MediumFlexibleTopAppBar Title="收件箱" Subtitle="个人账户"
                            Background="#FFF7FF" ScrolledContainerColor="#F3EDF7"
                            TitleContentColor="#1D1B20" />
```

默认高度、ContentPadding、WindowInsets、底栏 TonalElevation / HorizontalArrangement 由主题接入 AppBar Token。
副标题数据或模板非 null 时，Flexible / TwoRows 的主题选择带副标题的高度；不覆盖显式 ExpandedHeight。
普通默认实例的 ExpandedHeight 返回主题选出的有限值；显式设置 NaN / 正无穷仍保留输入，并在布局时使用当前主题默认高度。
FlexibleBottomAppBar 的非有限或非正 ExpandedHeight 同样使用当前默认高度。
ClearValue 恢复当前主题配置，例如 `bar.ClearValue(TopAppBar.ExpandedHeightProperty)`。
动画只改变呈现结果，不写回 ExpandedHeight、Background 或端点颜色。

显式 fling 可直接使用 `DecayAnimationSpec.SplineBasedDecay<float>(density)`（ComposeAnimation.Runtime）；
显式 snap 传 `IAnimationSpec<float>`，null 仍禁用对应动画。

## 滚动联动

标准 Scaffold 的模板内置 AppBarScrollScope，自动读取实际呈现的 TopBar / BottomBar 的 ScrollBehavior。
直接声明 behavior 即可，不需要在 ViewModel 或后台代码中创建实例：

```xml
<m3:Scaffold x:Name="Screen">
  <m3:Scaffold.TopBar>
    <m3:MediumFlexibleTopAppBar Title="收件箱"
        ScrollBehavior="{m3:TopAppBarScrollBehavior ExitUntilCollapsed}" />
  </m3:Scaffold.TopBar>
  <m3:Scaffold.BottomBar>
    <m3:BottomAppBar ScrollBehavior="{m3:BottomAppBarScrollBehavior}">
      <m3:IconButton Symbol="Favorite" />
    </m3:BottomAppBar>
  </m3:Scaffold.BottomBar>
  <Border Width="{Binding Bounds.Width, ElementName=Screen}"
          Height="{Binding Bounds.Height, ElementName=Screen}"
          Padding="{Binding ContentPadding, ElementName=Screen}"
          m3:MaterialWindowInsets.ConsumePadding="{Binding ContentPadding, ElementName=Screen}">
    <ScrollViewer>
      <StackPanel Height="1600"><TextBlock Text="可滚动正文" /></StackPanel>
    </ScrollViewer>
  </Border>
</m3:Scaffold>
```

顶部 Mode 为 Pinned（默认）、EnterAlways 或 ExitUntilCollapsed；底部固定为 ExitAlways。
两种 behavior 都支持对象元素和 markup extension，属性可使用字面量或 Binding。
以下片段假设 DataContext 提供 Mode、CanScroll 和 TopState；编译绑定同时声明对应 x:DataType：

```xml
<m3:TopAppBar ScrollBehavior="{m3:TopAppBarScrollBehavior {Binding Mode}, CanScroll={Binding CanScroll}}" />
<m3:TopAppBar ScrollBehavior="{m3:TopAppBarScrollBehavior Mode={Binding Mode}, State={Binding TopState}}" />
<m3:MediumTopAppBar>
  <m3:MediumTopAppBar.ScrollBehavior>
    <m3:TopAppBarScrollBehavior Mode="ExitUntilCollapsed" CanScroll="{Binding CanScroll}">
      <m3:TopAppBarScrollBehavior.State>
        <m3:TopAppBarState />
      </m3:TopAppBarScrollBehavior.State>
    </m3:TopAppBarScrollBehavior>
  </m3:MediumTopAppBar.ScrollBehavior>
</m3:MediumTopAppBar>
```

behavior 是栏的逻辑子对象，继承 DataContext 和资源；每个实例有自己的默认 State，State 绑定为空时
回到该默认实例。一个 behavior 只能挂在一个栏上；模板应在各自实例内创建 behavior，避免多个栏共用资源实例。
更新 Mode / CanScroll 等配置保留 behavior 和 State；替换 State 会释放旧状态订阅并重建正文连接。
CanScroll 控制正文滚动参与，不改变栏的直接拖动条件。

顶部 IsScrollingContentAtStart 的 null（默认）自动跟随正文位置；显式布尔值或 Binding 覆盖自动判断。
未连接正文时按在起点处理。SnapAnimationSpec / FlingAnimationSpec 独立配置：未设置或 ClearValue
使用当前栏主题 spring / 实际密度 spline decay，显式 null 禁用对应动画。例如：

```xml
<m3:TopAppBar ScrollBehavior="{m3:TopAppBarScrollBehavior EnterAlways, SnapAnimationSpec={x:Null}}" />
```

C# 使用相同实例类型：`new TopAppBarScrollBehavior(TopAppBarScrollMode.ExitUntilCollapsed)` 或
`new BottomAppBarScrollBehavior()`；旧 TopAppBarDefaults / BottomAppBarDefaults 工厂已删除。

Width/Height 绑定让正文根填满 Scaffold；Scaffold 不会自动应用 Padding。
Material 的 ScrollViewer 主题提供 SmoothScroll presenter，详见 [ScrollViewer](../ScrollViewer/README.md)。
自动联动只连接唯一的物理主 ScrollViewer，使用标准栏模板和上述正文结构。
本轮授权增加自定义吸附规格的自动连接。已手动转发这类正文输入的应用请移除重复分发，
或在主视口调用 [MaterialScrollInput.SetNestedScrollEnabled(viewer, false)](../../Foundation/Input/README.md#嵌套滚动) 保留手动接管。
TopBarTemplate / BottomBarTemplate 的根节点直接为 AppBar 时同样自动接入。
内层滚动器独立滚动，不直接驱动外层栏，到边界后的后续输入才按原生链路冒泡。
外层显式 Scope 不会重复接管标准 Scaffold 的正文；它暂时保留用于显式组合。
逻辑主正文、不同正文布局、主正文原生 snap points 不自动联动。
Scaffold 外的自定义正文可以显式分发滚动和 fling，见下节。
Scope 不替换调用方的 ScrollViewer 主题或模板；替换 Scaffold 模板时需保留 PART_ScrollScope 与五槽合约以保持自动连接。

## 验证边界

触摸或笔松开时，正文先按 SmoothScroll 的纵向轨迹滑动。底栏先处理余速并吸附，再交给顶栏。
`FlingAnimationSpec` 只影响栏本身的衰减。滚轮仍由合成端处理惯性和内置 spring 吸附，其他规格只在拖动释放和显式调用时执行。
直接设置 Offset、键盘定位、BringIntoView、滚动条定位和定位动画不进入 pre/post 位移消费协议。
UI 忙碌时只能合成移动已呈现内容；公开状态、命中测试、辅助功能与虚拟化新内容仍依赖 UI 更新。
本轮授权接入平滑物理正文缩放。默认不启用缩放手势。已加载后可这样开启。

```csharp
if (viewer.Presenter is SmoothScroll.Avalonia.Controls.ScrollViewerPresenter presenter)
{
    presenter.IsZoomEnabled = true;
    presenter.ZoomTo(1.5, new Avalonia.Point(0, 80), isAnimated: false);
}
```

缩放只移动正文，应用栏仍按实际滚动量折叠。Ctrl 加滚轮或双指缩放遵从呈现器的手势映射。
同一视口上的参与者都支持时才可用。内置的下拉刷新、底部面板和浮动工具栏可以共同使用。
仅需调整正文比例时可直接调用 `ZoomTo`，`IsZoomEnabled` 只控制用户手势。要恢复原来固定比例的使用方式，先缩回 1，再关闭
`IsZoomEnabled` 并移除程序缩放调用。

本轮授权为标准 Scaffold 的主物理正文增加可选的触摸和笔回弹。默认关闭，与固定版桌面行为一致。
可以在主视口设置 `m3:AppBarScrollScope.IsOverscrollEnabled="True"`，或在运行时调用

```csharp
AppBarScrollScope.SetIsOverscrollEnabled(viewer, true);
```

上下栏和正文都处理后仍然剩下的外拉距离才产生拉伸。反向先收回，松手回弹，
`ScrollViewer.Offset` 和栏目状态不计入这段距离。原生滚轮、键盘和程序定位保持边界约束。
需要恢复旧行为时清除附加属性或传 false，正在拉出的正文也会归位。
参与同一视口的处理器均需支持该行为，避免与下拉刷新或底部面板的手势重复。

TouchExplorationEnabled 需由宿主连接辅助服务；它仅关闭底栏直接拖动和隐藏布局，仍保留正文滚动联动。
本轮授权修正了折叠开始时标题漏画和色差。使用默认标题的应用无需更改代码。
自定义截图若覆盖 14% 到 17.5% 的折叠过程，应按更新后的标题淡入效果核对。
合成滚动采用控件状态的单精度比例。在 1% 和 50% 附近观察到的旧吸附终点或颜色可能改变。
判断时请使用 `CollapsedFraction` 和 `OverlappedFraction`。
硬件触摸、真实文字与屏幕阅读器需要另行验收。

Catalog 的 [AppBarDemo](../../../Material3Expressive.Catalog/AppBarDemo.cs) 可通过 `--app-bars` 打开，
Nested scrolling 展示独立内层列表/编辑区，切换该选项会重置正文和栏位置。
Touch overscroll 控制主视口的边界拉伸。Zoom (Ctrl + wheel) 单独开启正文缩放，关闭时回到 1 倍。
源码职责、未决问题和验证入口见 [INTERNALS.md](INTERNALS.md)。

## 底栏内容的 Insets 消费

普通及 Flexible 底栏的 `WindowInsets` 扣除祖先已消费部分后，会向 Actions、FAB、CustomContent
发布自身消费量。内容再次请求相同 Insets 不会重复留白，`ContentPadding` 仍单独处理。
外层可以使用 `MaterialWindowInsetsPadding` 或 `MaterialWindowInsets.ConsumeInsets`。
Catalog 的 AppBar 窗口提供普通/Flexible 底栏及双行顶栏的父级 Insets 切换示例。

顶栏的导航、动作和标题槽同样发布消费量；双行顶栏按上游分为两个独立区域：
上行消费完整 `WindowInsets`，下行只消费左右两边。标题或图标内嵌 `MaterialWindowInsetsPadding`
时继续传完整 Insets，它只应用所在行尚未消费的部分。下行标题仍能申请顶/底留白；
上行已经应用的顶边距不会被当成下行内容内部已消费的边距。

原调用方若已经手工从内容的窗口 Insets 中减去底栏消费量，应改为传入完整 Insets。

## 自定义视口联动

滚轮选择器和日历纵列会自动把[嵌套滚动](../../Foundation/Input/README.md#嵌套滚动)交给祖先 `AppBarScrollScope`，已有手动接线时可在来源上关闭 `MaterialScrollInput.NestedScrollEnabled`。

把正文与栏放入 `AppBarScrollScope`，将栏实际使用的同一个 behavior 设给 TopScrollBehavior、BottomScrollBehavior 或 SearchScrollBehavior。自定义视口在收到输入时传入物理像素位移，正 Y 表示内容向下移动。回调接收父级预消费后的位移，返回正文实际消费的量。返回值是整个链的总消费。

```csharp
scope.Interrupt(); // 新手势开始
var consumed = scope.DispatchScroll(pointerDeltaPx, ConsumeBodyPixels);
await scope.DispatchFlingAsync(releaseVelocityPxPerSecond, RunBodyInertiaAsync, token);
```

正文的惯性回调按帧用 DispatchScroll 分发位移，结束时返回实际消费的速度；没有惯性的正文返回零。嵌套 scope 的 pre 由外向内，post 反向。合并的栏按顶栏、搜索栏、底栏连接，post 按相反顺序结算。滚动以物理像素传入，可将 Avalonia DIP 乘以窗口 RenderScaling。自定义内容负责告知 TopScrollBehavior.IsScrollingContentAtStart。使用有限高度的 DockPanel 可使折叠后的栏高度参与正文布局。标准 Scaffold 的主 ScrollViewer 由合成线程自动连接，同一输入只分发一次。

Catalog 中 AppBar → Custom scrolling viewport 展示鼠标滚轮、逐步滚动和松开后的吸附。

### 将动作内容按基线排列

在多个 `AppBarActionBox` 上设置 `AlignByBaseline="True"`，可让不同字号的文字共享首行基线。图标可以用 `AlignmentLine="12"` 指定距盒顶部的 DIP 距离，或用 `box.AlignBy = size => size.Height / 2` 对齐中心。返回 null 的回调会将该盒置于动作行顶部。纵向对齐和宽度权重可以组合。
