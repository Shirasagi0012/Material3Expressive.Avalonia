# Menu

库提供独立 DropdownMenu / DropdownMenuPopup、带开闭动画的 MaterialMenuFlyout，以及 Avalonia 原生 ContextMenu / MenuFlyout / Menu 的 Material 主题。
先完成[公共接入](../../../../docs/GETTING_STARTED.md)。

## 基础用法

独立菜单在视图中声明，以 PlacementTarget 指定锚点。下面的事件处理器放在所属视图代码中。

```xml
<Grid xmlns="https://github.com/avaloniaui"
      xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
      xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia">
  <Button x:Name="MenuAnchor" Content="菜单" Click="OpenMenu" />
  <m3:DropdownMenu x:Name="Actions" PlacementTarget="{Binding #MenuAnchor}"
                   DismissRequested="DismissMenu">
    <m3:DropdownMenuItem Content="复制" LeadingIcon="{m3:Symbol ContentCopy}" Click="Copy" />
    <Separator />
    <m3:DropdownMenuItem Content="不可用" IsEnabled="False" />
  </m3:DropdownMenu>
</Grid>
```

```csharp
private void OpenMenu(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Actions.IsOpen = true;
private void DismissMenu(object? sender, Material3Expressive.Foundation.Overlays.DismissRequestedEventArgs e) => Actions.IsOpen = false;
private void Copy(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
{
    // 完成业务操作后关闭菜单。
    Actions.IsOpen = false;
}
```

## 变体与属性

| 入口 | 用途及状态归属 |
| --- | --- |
| DropdownMenu | 自带表面、滚动、定位和开闭动画，IsOpen 由应用管理 |
| DropdownMenuPopup + DropdownMenuGroup | 组合多组内容、组间距及滚动容器 |
| DropdownMenuItem | 默认 Baseline，显式 MaterialExpressiveDropdownMenuItemTheme 可选 Expressive 外观 |
| CheckableDropdownMenuItem / SelectableDropdownMenuItem | 默认 Expressive，由应用写回 IsChecked / IsSelected |
| MaterialMenuFlyout / 原生 MenuItem | 完整顶级开闭动画，保留原生选择、键盘、命令及关闭行为 |
| 原生 MenuFlyout / MenuItem | 原生选择、组互斥、键盘及关闭行为 |
| 原生 ContextMenu | 通过控件的 ContextMenu 属性接入，使用原生右键、键盘导航和子菜单 |
| 原生 Menu | 水平菜单栏，沿用原生访问键和子菜单 |

独立菜单的 DismissRequested 发出关闭请求，IsPresented 表示呈现内容是否仍存在。项目支持 Click / Command / CommandParameter。
勾选项目通过 CheckedChangeRequested.Value 请求新值，单选通过 Click / Command 写回选择。尾部快捷键文本用于展示。
普通菜单支持上下键导航，Popup 支持 Tab、Escape / Back 和焦点恢复，相关行为可通过 IsPopupFocusable、DismissOnBack、DismissOnPointerOutside、ConsumePointerInputOutside 配置。

原生 ContextMenu、MenuFlyout 和 MenuItem 默认使用 Vertical / Standard。使用 `MaterialMenuFlyout` 开启缩放和淡入淡出动画；
设置 `MenuAppearance.ColorStyle="Vibrant"` 切换配色，设置 FlyoutPresenterTheme 选择 Baseline。

```xml
<Button Content="原生菜单">
  <Button.Flyout>
    <m3:MaterialMenuFlyout m3:MenuAppearance.ColorStyle="Vibrant"
                           m3:MenuAppearance.AnimateSubmenus="True">
      <MenuItem Header="只读" ToggleType="CheckBox" IsChecked="True" StaysOpenOnClick="True"
                m3:MenuAppearance.SupportingText="保护文件内容"
                m3:MenuAppearance.TrailingContent="{m3:Symbol Lock}" />
      <MenuItem Header="排序">
        <MenuItem Header="名称" ToggleType="Radio" GroupName="Sort" IsChecked="True" />
        <MenuItem Header="日期" ToggleType="Radio" GroupName="Sort" />
      </MenuItem>
    </m3:MaterialMenuFlyout>
  </Button.Flyout>
</Button>
```

后续片段沿用基础示例命名空间。Baseline 的资源名为 MaterialBaselineMenuTheme，默认 Vertical 为 MaterialVerticalMenuTheme。
`MaterialMenuFlyout` 继承 `MenuFlyout`，可继续使用 `Button.Flyout`、`ContextFlyout`、`ShowAt(anchor)`、
`Hide()` 和 `IsOpen` 绑定。`IsOpen` 表达目标状态，只读 `IsPresented` 在退出完成前保持 true。

本轮授权将交互结束时机与关闭请求对齐。接受关闭后，退出层不会再次响应点击或 Enter，已展开的子菜单也开始关闭。需要继续交互的应用可取消 Closing 或重新打开菜单。
退出中向同一锚点 `ShowAt` 或将 `IsOpen` 设为 true 会反向进入；向另一个锚点 `ShowAt` 会结束旧呈现，
再从新锚点进入。`Closing` 可取消关闭，`Closed` 在退出完成后触发；锚点卸载立即释放弹层。
无需修改菜单项目、命令或选择模型。从原生 `MenuFlyout` 迁移仅需更换 flyout 类型。
本轮授权修正了入场中关闭又重开的焦点丢失。同一锚点反向打开时，键盘可继续操作先前聚焦的项目。
关闭时若已把焦点移到其他控件，菜单不会夺回焦点。
`Opening` 会在退出中重开时触发，`Opened` 只表示实际弹层建立，不随同一弹层的反向过渡再次触发。
原生项目的业务选择使用 IsChecked，IsSelected 表达导航位置。InputGesture、Command、StaysOpenOnClick 和 GroupName 遵循原生语义。
Vertical 项的 CheckBox / Radio 在未提供 Icon 时会展开、淡入选中勾，取消选择时反向退出；快速切换保留正在运行的过渡。
提供 Icon 后按 IsChecked 直接替换普通图标与勾，运行中增删 Icon 也会切换对应分支。Baseline 保持静态勾选外观。

### 共享交互源

独立项目和 DropdownMenuGroup 可设置 InteractionSource，null 使用内部源。调用需在 UI 线程，结束事件引用同一开始对象。
原生 Baseline / Vertical MenuItem 使用 `MenuAppearance.InteractionSource` 附加属性，
例如 `MenuAppearance.SetInteractionSource(nativeItem, source)`；也可在 XAML 中绑定同一源：

```xml
<MenuItem Header="Copy" m3:MenuAppearance.InteractionSource="{Binding MenuInteractions}" />
```

```csharp
using Material3Expressive.Foundation.Interaction;

var source = new MaterialInteractionSource();
item.InteractionSource = source;
var hover = new MaterialInteractionEvent.HoverEnter();
source.Emit(hover);
source.Emit(new MaterialInteractionEvent.HoverExit(hover));
```

源提供交互反馈，业务选择与关闭仍由应用控制。项目替换源后接收新事件，组的悬浮外观保留到新源下一事件重新求值。
原生项目仍由 MenuItem 执行点击、命令、选择和关闭。模板替换、关闭和卸载会取消原生按压，
重建或重开只接收后续外部事件，不重放源中先前发出的按压。Catalog 的原生项目提供共享悬浮预览。

## 内容槽与定制

分组标题使用 `DropdownMenuGroupLabel`，尾部提示使用 `DropdownMenuItemTrailingLabel`：

```xml
<m3:DropdownMenuGroup>
  <m3:DropdownMenuGroupLabel Content="编辑" />
  <m3:DropdownMenuItem Content="复制">
    <m3:DropdownMenuItem.TrailingContent>
      <m3:DropdownMenuItemTrailingLabel Content="Ctrl+C" />
    </m3:DropdownMenuItem.TrailingContent>
  </m3:DropdownMenuItem>
</m3:DropdownMenuGroup>
```

两者支持 `ContentTemplate`、`Padding` 和内容对齐，默认使用 LabelLarge 并继承所在位置的前景色。
分组标题在 Standard 下宽度范围为 112–280 DIP，最小高度为 32 DIP，起始和末尾留白为 12 和 4 DIP。
Compact 下宽度范围为 96–280 DIP，最小高度为 24 DIP，起始留白为 8 DIP。父约束和显式尺寸优先。
尾部标签的默认留白由 `Comp.Menu.TrailingLabelPadding` 提供，显式 `Padding` 或样式优先。

Expressive 项的默认留白和槽间距来自 `Comp.Menu.VerticalItemPadding` 和 `VerticalContentSpacing`。
`Comp.Menu.TrailingIconSize` 提供尾部图标的建议尺寸及尾槽最小宽度。显式图标尺寸优先。
原生 ComboBox 的 Expressive 项也支持自定义水平排列。参见 [ComboBox](../ComboBox/README.md)。

独立 Expressive、Checkable 和 Selectable 项支持 `HorizontalArrangement`，可选择六种标准分布、
`Absolute.Left/Right/Center/SpaceBetween/SpaceAround/SpaceEvenly`、固定正负间距或自定义排列对象：

```xml
<m3:SelectableDropdownMenuItem Content="收藏" SelectedLeadingIcon="{m3:Symbol Check}">
  <m3:SelectableDropdownMenuItem.HorizontalArrangement>
    <m3:SpacedHorizontalArrangement Space="8" Alignment="Center" />
  </m3:SelectableDropdownMenuItem.HorizontalArrangement>
</m3:SelectableDropdownMenuItem>
```

非 null 排列替代 LeadingSpacing / TrailingSpacing；清除后恢复最新默认或显式间距。
只排列存在的槽；仅有选中图标时，其零宽退场槽仍参与排列，直到移除该图标入口。
`Space` 允许负值，Left/Right 对齐表示逻辑起点/终点；Mirror=false 固定子项物理顺序。
C# 使用 `Material3Expressive.Foundation.MaterialHorizontalArrangement.SpacedBy(...)`，自定义算法派生同一类型。
对象不可变，运行时替换属性即可重排，不取消正在进行的图标动画。
Baseline 和原生 MenuItem 不消费此入口。Catalog 的 Content arrangements 可直接切换选中并观察居中展开。

独立项目支持 Content、LeadingIcon、SelectedLeadingIcon、TrailingContent、SupportingText 及对应模板。
仅选中图标存在时使用展开和淡入效果。MenuDefaults.ItemShape / GroupShape 按调用方提供的 index、count 生成首尾形状，组间距由容器设置，默认参考 MenuDefaults.GroupSpacing。
同时提供普通和选中图标时按选择状态直接替换；运行中添加普通图标会结束选中图标的展开/淡入淡出，移除后重新按当前选择状态建立动画分支。内容或模板均适用，Catalog 提供可切换示例。
DropdownMenuPopup 可组合 StackPanel 和多个 DropdownMenuGroup，内容需要滚动时显式放置 ScrollViewer。

MenuAppearance.ColorStyle 可从 Popup 传到组和项目。Padding、CornerRadius、颜色及 `Comp.Menu` Token 可局部覆盖，MenuItemShapes / MenuGroupShapes 的 null 字段继承主题。

`DropdownMenuGroup.Shape` 与 `InactiveShape` 可分别覆盖主轮廓和离开悬浮后的轮廓；null 继续使用对应圆角配置。
首次悬浮前使用主轮廓，离开后切换到 inactive，再次进入恢复主轮廓。两端为圆角或切角时保留形变；
两种角形混用时按上游在动画中点切换类型，任一端为自定义路径时直接切换。

```xml
<m3:DropdownMenuGroup Width="280">
    <m3:DropdownMenuGroup.Shape>
        <m3:CutCornerShape TopStart="24" TopEnd="4" BottomEnd="24" BottomStart="4" />
    </m3:DropdownMenuGroup.Shape>
    <m3:DropdownMenuGroup.InactiveShape>
        <m3:CutCornerShape TopStart="8%" TopEnd="8%" BottomEnd="8%" BottomStart="8%" />
    </m3:DropdownMenuGroup.InactiveShape>
    <m3:DropdownMenuItem Content="Open" />
</m3:DropdownMenuGroup>
```

独立 `DropdownMenu.Shape`（包括继承它的 `ExposedDropdownMenu`）用于整个容器；形状改变不影响
布局和开闭动画。`DropdownMenuItem.Shape` / `SelectedShape` 用于专用菜单项及其 Checkable / Selectable
子类，null 分别回退到原 `CornerRadius` / `Shapes.SelectedShape`。选中形变采用与分组相同的角形规则；
路径形状不会自动写回选择状态。Baseline 普通项只用 `Shape`。

```xml
<m3:SelectableDropdownMenuItem Content="Sort by name" IsSelected="{Binding SortByName}">
    <m3:SelectableDropdownMenuItem.Shape><m3:CutCornerShape TopStart="16" TopEnd="4" BottomEnd="16" BottomStart="4" /></m3:SelectableDropdownMenuItem.Shape>
    <m3:SelectableDropdownMenuItem.SelectedShape><m3:CutCornerShape TopStart="25%" TopEnd="25%" BottomEnd="25%" BottomStart="25%" /></m3:SelectableDropdownMenuItem.SelectedShape>
</m3:SelectableDropdownMenuItem>
```
Offset 使用 DIP，X 随 RTL 反向，PositionProvider 使用物理像素。AnchorPosition 的 Left / Right 与逻辑 Start / End 行为一致。
DropdownMenu.ScrollOffset 可双向绑定，MaxHeight 限制视口。

本轮授权变更让 DropdownMenuPopup、DropdownMenu 和 ExposedDropdownMenu 默认避开系统栏，软键盘不影响菜单的可用范围。
自定义 PositionProvider 收到的锚点和返回的位置均以安全区的物理左上角为原点，WindowSize 为其像素尺寸。
需要窗口捕获保护时，可在打开前设置 [RequireCaptureProtection](../../Foundation/Overlays/README.md#窗口捕获保护本轮授权)。系统无法确认保护时，IsCaptureBlocked 为 true，菜单不接管焦点也不呈现。保护作用于整个窗口，持续至销毁。
原先自行扣除边距的应用可移除重复转换，或设置 `UsePlatformInsets="False"` 保留整个客户区坐标。
`ClippingEnabled="False"` 只关闭最终裁剪。[自定义宿主可覆盖系统边距](../../Foundation/Overlays/README.md#系统安全区与软件键盘本轮授权)。

原生 Vertical 项支持 `MenuAppearance.SupportingText` / `SupportingTextTemplate` 和
`MenuAppearance.TrailingContent` / `TrailingContentTemplate`。辅助文字使用 BodyMedium，位于标题下方；
尾部小内容居中。只设置模板也会显示对应槽。
尾部内容可与原生 InputGesture 和子菜单箭头并存，依次排列。Standard 下辅助文字行的外边距为 4×2 DIP。
这些附加属性不改变原生点击、命令、选择和关闭逻辑，Baseline 项只呈现其基础槽。

启用 Compact 时，菜单栏、独立菜单项、右键菜单、飞出菜单及其子菜单的单行项目最低为 28 DIP。
图标建议尺寸为 18 DIP，图文间距为 6 DIP，辅助文字行外边距为 2×1 DIP。换行、辅助文字或较大的图标会让项目增高。

原生菜单保留 ItemsSource、ItemTemplate、显式 ItemContainerTheme 和 MenuItem.Theme。
菜单栏可直接组合原生 MenuItem，标签中的下划线定义访问键。
同一窗口只放一个主菜单，以免后挂载的 Menu 接管原生 Alt 入口。

本轮授权保留 `MaterialMenuBarItemTheme` 作为公开的顶级项目主题。菜单栏默认透明。
需要容器外观时，直接在原生 Menu 上指定可选主题即可。

```xml
<Menu Theme="{DynamicResource MaterialContainedMenuBarTheme}">
  <MenuItem Header="_File"><MenuItem Header="_Open" Command="{Binding OpenCommand}" /></MenuItem>
</Menu>
```

菜单栏使用 `Comp.Menu.ContainedBarContainer`、`ContainedBarShape`、`ContainedBarPadding`。
原来手写外观的应用可移除对应的 Background、CornerRadius 和 Padding，让主题生效。
保留的局部值仍优先，清除 Theme 即可恢复默认外观。

```xml
<Menu>
  <MenuItem Header="_File">
    <MenuItem Header="_Open" InputGesture="Ctrl+O" />
    <Separator />
    <MenuItem Header="E_xit" />
  </MenuItem>
</Menu>
```

## 使用限制与注意事项

独立菜单使用当前窗口的 PopupOverlayLayer，自定义窗口模板需提供 PART_VisualLayerManager。本轮授权让可聚焦菜单先于父对话框处理系统返回。
设 `DismissOnBack="False"` 会消费本次返回且不请求关闭。需要同步关闭父层时，可在菜单的 DismissRequested 中显式更新父层状态。
有连续返回事件的宿主可接入 [OverlayBackGesture](../../Foundation/Overlays/README.md#连续返回本轮授权)，在实际菜单轴心预览缩放，取消不触发关闭请求。
原生菜单主层和子菜单采用无阴影外观，独立菜单保留 Material 阴影。MaterialMenuFlyout 的顶层使用开合动画。普通 MenuFlyout 保留原有静态顶层。子菜单动画可分别启用。
菜单栏沿用原生 Alt、访问键和方向键。本轮授权增加可选的 F10 激活，在主菜单设置
`<Menu m3:MenuAppearance.ActivateOnF10="True">` 即可。按下并松开 F10 进入菜单，再次按 F10 或 Escape 退出。
焦点仍在菜单内时返回原控件。已处理的按键、应用 KeyBinding、Shift+F10 和其他弹层内的输入保持原行为。
默认值为 False，清除此属性即可停用。

[MenuDemo](../../../Material3Expressive.Catalog/MenuDemo.axaml)展示独立和原生菜单，[MenuBarDemo](../../../Material3Expressive.Catalog/MenuBarDemo.axaml)展示菜单栏。
内部机制、已确认适配和验证范围见 [INTERNALS.md](INTERNALS.md)。

形状配置也接受 `RoundedCornerShape`：逻辑四角可独立设置 DIP 或百分比（如 `TopStart="50%"`）。
它可与 `CutCornerShape` 组合为不同状态；同族连续插值，圆/切角混合时按上游在动画中点切换。
清除相应 Shape 属性后恢复原圆角配置。完整形状用法见 [Surface](../Surface/README.md)。

## 原生菜单项的选中形状

使用 MaterialVerticalMenuItemTheme 的原生 MenuItem，可通过附加属性设置普通/选中形状：

```xml
<MenuItem Header="Read only" ToggleType="CheckBox" StaysOpenOnClick="True">
  <m3:MenuAppearance.Shape><m3:CutCornerShape TopStart="16" BottomEnd="8" /></m3:MenuAppearance.Shape>
  <m3:MenuAppearance.SelectedShape><m3:RoundedCornerShape TopStart="35%" TopEnd="35%" BottomStart="35%" BottomEnd="35%" /></m3:MenuAppearance.SelectedShape>
</MenuItem>
```

两端均为角形时按固定上游弹簧形变，任意路径直接切换；支持逻辑 RTL 和可变形状对象。
普通 Shape 的 null 使用 MenuItem.CornerRadius，SelectedShape 的 null 使用选中形状 Token。
原生 IsChecked、ToggleType、GroupName、Click 和菜单关闭行为不变。Baseline/MenuBar 主题不使用这两个属性。
Catalog Standard 的 Read only 项展示切角选中动画。


原生 Expressive 项还支持 `m3:MenuAppearance.HorizontalArrangement="SpaceBetween"`，
或与独立项相同的 SpacedHorizontalArrangement 对象。它排列真实存在的 leading、正文和尾部组合槽，
不拆分尾部快捷键与子菜单箭头。null 恢复默认首尾布局，Baseline/MenuBar 忽略此属性。

### 半透明时的边缘

本轮授权修正了 DropdownMenuPopup 和 MaterialMenuFlyout 淡入淡出时的像素边界。需要始终显示的阴影或装饰应在内容内留出空间。
完全不透明时撤销这层临时裁剪。已有自定义 Clip 仍生效。

本轮授权让窗口内 MaterialMenuFlyout 的弹簧放大部分完整显示。需要原有硬边界时，在
`flyout.Popup.Styles` 中显式为 `OverlayPopupHost` 设置 `ClipToBounds=True`。系统独立窗口仍受其客户区限制。

MaterialMenuFlyout 在动画中整体淡入淡出，重叠内容不会透出下层颜色。自定义呈现器若曾为逐层混色补偿，
请移除补偿并对照中间帧。指定的原生 Placement 仍生效，即使独立菜单在同一锚点选择其他方向。

## 原生分组（本轮授权）

为 `MenuFlyout` 或 `MaterialMenuFlyout` 设置分组主题。每个可见的 `Separator` 或 `Header="-"` 开始下一组。连续、首尾和隐藏的分隔符不会生成空组。位置、数据绑定、命令和选择仍使用原生项目索引，包括分隔符所占的位置。

```xml
<m3:MaterialMenuFlyout FlyoutPresenterTheme="{StaticResource MaterialGroupedMenuTheme}">
    <MenuItem Header="打开" Command="{Binding OpenCommand}" />
    <MenuItem Header="保存" Command="{Binding SaveCommand}" />
    <Separator />
    <MenuItem Header="只读" ToggleType="CheckBox" StaysOpenOnClick="True" />
</m3:MaterialMenuFlyout>
```

分组主题将原分隔线替换为组间距和独立形变的圆角背景。指针离开经过的组后，该组变为非活动形状。移除 FlyoutPresenterTheme 或使用 MaterialVerticalMenuTheme 即恢复原分隔线。子菜单独立使用原主题，也可开启下文的开合动画。

## 原生子菜单开合（本轮授权）

在使用 Material 主题的 `Menu`、`ContextMenu`、`MenuFlyout` 或单个 `MenuItem` 上设置 `m3:MenuAppearance.AnimateSubmenus="True"`。整棵子树继承设置，单项可设为 False 覆盖。设置在下一次打开弹层时读取。

使用 `MenuItem.IsSubMenuOpen` 观察请求。关闭请求立即取消选中并停止命中，实际 `Popup.Closed` 在动画结束后触发一次。退出途中重开复用原来的弹层。依赖即时关闭事件的调用方保留默认 False 即可。自定义菜单项模板仍可使用普通 Popup。
