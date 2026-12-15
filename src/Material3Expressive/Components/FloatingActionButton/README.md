# FloatingActionButton

本组件族包含图标 FAB、Extended FAB、受控 Toggle FAB 和内联 FAB 菜单。
它们有独立控件类型，按钮命令与 Click 仍沿用 Avalonia Button。
先完成[公共接入](../../../../docs/GETTING_STARTED.md)，实现与移植边界见 [INTERNALS.md](INTERNALS.md)。

## 最小示例

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia">
  <m3:FloatingActionButton AutomationProperties.Name="新建">
    <m3:FloatingActionButton.Icon>
      <m3:MaterialSymbol Symbol="Add" />
    </m3:FloatingActionButton.Icon>
  </m3:FloatingActionButton>
</UserControl>
```

后续片段使用相同命名空间。`Icon` / `IconTemplate` 是 FAB 的独立图标槽；未设置二者时继续显示普通
`Content` / `ContentTemplate`，设置任一图标属性后显示图标槽。图标默认尺寸为 Default/Small 24、Medium 28、
Large 36 DIP，`MaterialSymbol.DefaultSize` 提示由图标实现消费，显式 `Width` / `Height` 优先。

## 尺寸与 Extended 内容

| Size | 图标 FAB 容器 | Extended 高度 | 建议图标尺寸 |
| --- | --- | --- | --- |
| Default | 56 × 56 DIP | 56 DIP | 24 DIP |
| Small | 40 × 40 DIP，外层至少 48 DIP 分配 | 56 DIP | 24 DIP |
| Medium | 80 × 80 DIP | 80 DIP | 28 DIP |
| Large | 96 × 96 DIP | 96 DIP | 36 DIP |

上表为 Standard。[Compact](../../../../docs/COMPACT_DENSITY.md) 下按 Small、Default、Medium、Large 排序，
普通 FAB 边长为 32、40、48、56 DIP，Extended 高度为 36、40、48、56 DIP，
图标为 18、20、24、28 DIP。菜单项最小高为 36 DIP，关闭按钮为 40 DIP。

普通 FAB 的默认最小宽高可分开覆盖。例如只设置 `MaterialTokens.Comp.FabMedium.ContainerWidth`，
Medium 的高度仍跟随当前密度。Default、Small、Medium、Large 分别使用 `FabBaseline`、`FabSmall`、
`FabMedium`、`FabLarge` 的 `ContainerWidth` 和 `ContainerHeight`。显式 `Width`、`Height` 或正的
`MinWidth`、`MinHeight` 优先于对应轴的默认值，内容与最小交互空间也会影响最终占位。

尺寸用 `Size`，不是普通 Button 的尺寸 class。图标槽的默认尺寸由主题绑定到
`MaterialSymbol.DefaultSize`；Large 使用独立的 `MaterialTokens.Comp.FabLarge.ContentIconSize`，
保留 Composable 的 36 DIP 修正，原始 `IconSize` Token 仍为 32 DIP。

```xml
<m3:ExtendedFloatingActionButton Content="新建" Size="Medium" Expanded="True">
  <m3:ExtendedFloatingActionButton.Icon>
    <m3:MaterialSymbol Symbol="Add" />
  </m3:ExtendedFloatingActionButton.Icon>
</m3:ExtendedFloatingActionButton>
```

Extended FAB 继承基类的 `Icon` / `IconTemplate` 属性，不另建一份图标状态。不设置图标时采用纯内容入口；
提供 Icon 或 IconTemplate 后，`Expanded` 控制图标+文字入口的展开/收起。Content / ContentTemplate、
Icon / IconTemplate 均支持普通数据和模板。字符串采用相应尺寸排版。

本轮授权调整了受限宽度与 RTL 动画。空间不足时依次为图标、间距、标签分配剩余宽度，
显式设置子项尺寸也可能被压缩到零。放宽布局或更换内容会释放临时限制。希望图标完整可见时，
可让按钮自动测量，或预留两侧边距和图标所需宽度。默认尺寸收起、展开时，标签行从物理左侧裁剪。
`Background`、`Foreground`、`CornerRadius`、`Command` / `CommandParameter`、Click 和 IsEnabled
使用按钮入口。绑定 Command 时 DataContext 需提供相应 ICommand；事件需在视图中实现处理器。

普通和 Extended FAB 可通过 `Shape` 设置切角或自定义 `MaterialShape`，默认 null 沿用 `CornerRadius`。
同一个形状用于背景、内容裁剪、阴影和交互反馈；百分比随展开中的实际尺寸重新计算。

```xml
<m3:ExtendedFloatingActionButton Content="Create" Icon="{m3:Symbol Add}">
  <m3:ExtendedFloatingActionButton.Shape>
    <m3:CutCornerShape TopStart="25%" TopEnd="8" BottomEnd="25%" BottomStart="8" />
  </m3:ExtendedFloatingActionButton.Shape>
</m3:ExtendedFloatingActionButton>
```

`Shape` 不改变外部测量或 Expanded 的含义。自定义路径描边需要均匀 BorderThickness；
调用 `fab.ClearValue(FloatingActionButton.ShapeProperty)` 恢复主题形状配置。
Toggle FAB 的容器仍使用 `ContainerCornerRadius` 函数；FAB 菜单项保持自身默认形状。

## 显隐与 elevation

用 `AnimatedVisible` 控制带缩放/透明度的显示，适用于普通和 Extended FAB；直接 IsVisible 不执行此过渡。
隐藏动画到 alpha 为零后才移除布局。可用 HiddenScale、VisibilityAlignment、VisibilityScaleSpec /
VisibilityAlphaSpec 定制；默认缩到 0.2，枢轴为逻辑 BottomEnd。

任意控件、Toggle FAB 或自定义操作区可放入 `FloatingActionButtonVisibility`。它与 FAB 使用相同的显隐属性和主题动画，内部图层负责缩放和透明度，内容自己的 RenderTransform、Opacity 和命中设置仍然有效。

```xml
<m3:FloatingActionButtonVisibility AnimatedVisible="{Binding ShowAction}" VisibilityAlignment="0%,50%">
    <Button Content="返回顶部" Command="{Binding ScrollToTop}"/>
</m3:FloatingActionButtonVisibility>
```

Elevation 配置可在 C# 中替换（`Material3Expressive.Components`）：

```csharp
fab.Elevation = new FloatingActionButtonElevation(1, 1, 1, 3);
fab.AnimatedVisible = false;
```

这里 `fab` 是视图中现有的 FloatingActionButton。默认 elevation 的静止/按压/焦点/悬停值为
6/6/6/8 DIP，主题从各状态 Token 动态组装；上述显式配置把它整组替换为 1/1/1/3。
使用 `fab.ClearValue(FloatingActionButton.ElevationProperty)` 恢复主题配置。阴影状态与 tonal elevation 的具体关联见维护说明。
修改当前交互对应的高度时直接切换到新高度；只修改其他状态时保留正在运行的过渡。
Catalog 首页的 **Hold / release hover**、**Change hover elevation** 与 **Replace interaction source** 可组合观察运行时配置和换源。

普通与 Extended FAB 的 `InteractionSource` 可连接共享交互源，例如与 TooltipLabel 共用：

```csharp
var source = new Material3Expressive.Foundation.Interaction.MaterialInteractionSource();
fab.InteractionSource = source;
label.InteractionSource = source;
```

共享源可驱动波纹、状态层和高度；释放或取消时需引用对应的开始对象。已挂载的 FAB 在帧提交时连接最后设置的源。Toggle FAB 与菜单项不提供此入口。
Catalog 的 Tooltip 示例包含 Extended FAB 接入。

## 受控 Toggle 与菜单

`ToggleFloatingActionButton` 激活时发送 `CheckedChangeRequested`，不自行改写 IsChecked。
菜单的 Expanded 也由应用管理，选择某项后是否关闭需应用决定。下面 XAML 片段放入视图，
并将 C# 处理器放入同一视图的 code-behind：

```xml
<m3:FloatingActionButtonMenu x:Name="Actions" MenuAlignment="End" MaxHeight="320">
  <m3:FloatingActionButtonMenu.Button>
    <m3:ToggleFloatingActionButton x:Name="ActionToggle" Size="Medium"
                                  CheckedChangeRequested="OnActionToggleRequested"
                                  AutomationProperties.Name="更多操作">
      <m3:ToggleFloatingActionButton.Icon>
        <m3:MaterialSymbol Symbol="Add" />
      </m3:ToggleFloatingActionButton.Icon>
    </m3:ToggleFloatingActionButton>
  </m3:FloatingActionButtonMenu.Button>
  <m3:FloatingActionButtonMenuItem Content="编辑">
    <m3:FloatingActionButtonMenuItem.Icon>
      <m3:MaterialSymbol Symbol="Edit" />
    </m3:FloatingActionButtonMenuItem.Icon>
  </m3:FloatingActionButtonMenuItem>
</m3:FloatingActionButtonMenu>
```

```csharp
private void OnActionToggleRequested(object? sender,
    Material3Expressive.Components.FabCheckedChangeRequestedEventArgs e)
{
    ActionToggle.IsChecked = e.IsChecked;
    Actions.Expanded = e.IsChecked;
}
```

菜单是内联布局，不是 Popup。Items 保持源顺序、从底部开始显示；Button / ButtonTemplate 是独立槽。
菜单项 Icon / IconTemplate 的图标在 Standard 下为 24 DIP，在 Compact 下为 18 DIP。
受限高度下只滚动条目，按钮固定，收起期间关闭列表滚动输入；展开时从按钮 Tab / Down 可移入首个可见条目。

Toggle 的动画读数为 `CheckedProgress`、`IconSize` 和 `IconColor`。Icon / IconTemplate 存在时使用图标槽，
否则仍显示 Content。图标槽按 Default/Medium/Large 分别取 Standard 的 24/28/36 DIP 或 Compact 的 20/24/28 DIP，不跟随动画尺寸；
如需图标随进度变化，可显式绑定 `IconSize` 到图标宽高，并将 `IconColor`（Color）经 Avalonia
`ColorToBrushConverter` 转为画刷。任意 Content 不会自动获得该动画绑定。

位图、矢量及自定义 `IImage` 可使用 `ToggleFloatingActionButtonIcon`，自动跟随所属 Toggle 的尺寸与颜色动画：

```xml
<m3:ToggleFloatingActionButton IsChecked="{Binding ActionsExpanded}">
  <m3:ToggleFloatingActionButtonIcon Source="{Binding ActionImage}" ContentDescription="更多操作" />
</m3:ToggleFloatingActionButton>
```

图片按 Fit 保持比例，着色保留整张图片的透明度（包括半透明区域及多色矢量），`AutoMirror` 可在 RTL 镜像。
`Source` 也可声明为 `DrawingImage`。可用完整进度函数定制：

```csharp
icon.Size = progress => 28 - 8 * progress;
icon.Color = progress => progress > .5f ? Colors.White : Colors.DarkBlue;
```

`Size` / `Color` 为 null 时恢复所属 Toggle 当前尺寸档和主题默认值；尺寸按窗口物理像素取整。
挂载在 Toggle 内时该入口接管图片的 `Width` / `Height` / `Foreground` 和着色开关，卸载后恢复调用方原值。

### 动态子控件的整层着色（本轮授权）

[Catalog 首页](../../../Material3Expressive.Catalog/MainWindow.axaml)的菜单按钮使用 `Child`。可直接传入一个控件，在其内部自由组合。它们先绘制，随后按合成的透明度统一着色。需要 Avalonia.Skia。

```xml
<m3:ToggleFloatingActionButton>
  <m3:ToggleFloatingActionButtonIcon ContentDescription="更多操作">
    <m3:ToggleFloatingActionButtonIcon.Child>
      <Grid>
        <Border Margin="2,10" Background="Red" />
        <Border Margin="10,2" Background="#800000FF" IsVisible="{Binding ShowVerticalBar}" />
      </Grid>
    </m3:ToggleFloatingActionButtonIcon.Child>
  </m3:ToggleFloatingActionButtonIcon>
</m3:ToggleFloatingActionButton>
```

`Child` 优先，清空后恢复 `Source`。原有图片简写不变。根级子控件按图标方形约束排列，固定画布可包在 Viewbox 中。子控件使用自己的 RTL 布局，`AutoMirror` 仅处理图片。颜色和尺寸沿用上方的函数，内部未指定的文字前景以不透明白色提供遮罩。该入口用于装饰性图形，交互及名称应交给按钮。离开 Toggle 后移除强制尺寸及着色。旧应用无需迁移，使用其他后端时可继续使用原有图片入口。

Toggle 内容槽中的半透明包装现在按层应用 `Opacity`，可避免内容重叠处重复变暗。若应用此前依赖逐项调制，在按钮的上层设置 `RenderOptions.RequiresFullOpacityHandling="False"` 可恢复该策略。

`DrawingImage` 原位变更会立即刷新。本入口没有复制固定 Core `animateIcon` 的图层缓存滞留：
上游可能在进度不变时保留旧图，直到下一次动画才重新录制；这项已验证差异见 INTERNALS。

### 容器进度函数

ContainerColor / ContainerSize / ContainerCornerRadius 接受完整进度函数，例如
`toggle.ContainerSize = progress => 80 - 24 * progress`。主题从当前变体及颜色、尺寸 Token
动态组装默认函数；显式 Style、Binding 或局部函数优先，清除后恢复当前主题。函数不会被动画写回，
不使用 null 表示“另找默认值”。Toggle 使用 Default / Medium / Large 三档默认造型，
不将普通 FAB 的 Small 40 DIP 规则套给它。

## 默认配置与覆盖

默认值按 `TokenSource → 主题 Token 绑定 → Avalonia 属性 → 布局/动画/绘制` 流动。
控件和内部部件只读取已生效的配置，不在运行时重新解析 Token 或逐字段补默认值。
`Size` 切换在主题绑定中选择配置，普通应用 Style 不会被内部尺寸条件覆盖；局部赋值、绑定及
`ClearValue` 遵循 Avalonia 优先级。局部 System / Component Token、主题变化和重新挂载会更新默认值。

`VisibilityScaleSpec` / `VisibilityAlphaSpec` 可以替换整个动画规格；默认 spring 经组件 Token
引用 System motion。任一 Visibility 规格为 null（包括绑定尚未提供值）时，新的显隐目标会等待，
两项规格恢复后再执行当前目标；null 不表示切换到另一套默认动画。Extended 的间距和尺寸、菜单的布局与 motion 通过主题直接进入内部部件属性，
不要求为每个内部参数新增公开控件属性。Medium / Large Extended 的实际图文间距覆盖入口为
`ExtendedFabMedium.ContentIconLabelSpace` / `ExtendedFabLarge.ContentIconLabelSpace`，原始
`IconLabelSpace` Token 在 Standard 下为 16/20 DIP。实际间距在 Standard 下为 12/16 DIP，在 Compact 下为 8/10 DIP。

## 使用边界

普通 `Content` 不自动着色。只需单色前景时仍可绑定 `IconColor`。
菜单滚轮与触摸惯性由 Avalonia 平台决定；原生 Enter 按下激活的适配沿用共享决定。
几何双端测试不证明文字、字体图标、真实桌面输入或所有平台一致。
更多内部时序、历史差异及验证入口见 [INTERNALS](INTERNALS.md#验证与边界)。

## 自定义切换动画的端点

将端点函数交给切换 FAB 和它的图标，控件的按下、切换和中途反向继续驱动同一个 CheckedProgress。

~~~csharp
fab.ContainerSize = ToggleFloatingActionButtonDefaults.ContainerSize(76, 52);
fab.ContainerCornerRadius = ToggleFloatingActionButtonDefaults.ContainerCornerRadius(4, 24);
fab.ContainerColor = ToggleFloatingActionButtonDefaults.ContainerColor(Colors.Navy, Colors.Gold);
icon.Size = ToggleFloatingActionButtonDefaults.IconSize(40, 18);
icon.Color = ToggleFloatingActionButtonDefaults.IconColor(Colors.White, Colors.Navy);
~~~

尺寸和圆角单位均为 DIP。需要随主题切换组件 Token 时，可用 ClearValue 清除本地函数。Catalog 主窗口的浮动按钮菜单提供自定义端点开关。
