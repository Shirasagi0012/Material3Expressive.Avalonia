# TabRow / Tab / 原生 TabControl 主题

这里有两个入口：库控件 `TabRow` + `Tab` 只绘制受应用控制的标签栏；Avalonia 原生 `TabControl` + `TabItem`
使用 Material 主题，同时管理选择与页面内容。首次使用请完成[公共接入](../../../../docs/GETTING_STARTED.md)。

## 最小示例：原生 TabControl

已加载 Material 主题时，原生 TabControl 默认使用顶部水平标签栏，选择和内容切换仍由 Avalonia 负责。

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia">
  <TabControl SelectedIndex="0">
    <TabItem Header="音乐">
      <TextBlock Margin="24" Text="音乐页面" />
    </TabItem>
    <TabItem Header="视频">
      <TextBlock Margin="24" Text="视频页面" />
    </TabItem>
  </TabControl>
</UserControl>
```

后续片段沿用这些命名空间。原生入口保留 SelectedIndex / SelectedItem、HeaderTemplate / ContentTemplate、
SelectedContent、键盘导航、automation 与 PageTransition。TabItem.Header 是标签槽；Icon / IconTemplate 为图标槽。
原生页面内容不会参与标签颜色动画。

用 `TabStripPlacement="Bottom"` 将栏放在页面下方。上下栏的指示器和分隔线都贴近正文。
设置 `Left` 或 `Right` 改用纵向排列，高度不足时换列，RTL 会镜像左右方位。
换边保留当前页面。侧栏使用选中项上的短竖线，暂停水平居中与外部滚动状态的连接，
`TabRowAppearance.GetTabPositions` 返回空集合。切回水平栏时按当前选择重新居中。
本轮授权后，以往写了其他方位却依赖顶部显示的应用可显式设置 `Top` 恢复原布局。

## 受应用控制的标签栏

TabRow 继承 ItemsControl，只绘制栏，不负责页面或选择更新。应用必须同时维护 Row.SelectedIndex
和各 Tab.IsSelected；Click、Command、键盘及自动化请求都不隐式更改这两个属性。

```xml
<m3:TabRow SelectedIndex="{Binding SelectedTabIndex}">
  <m3:Tab Content="音乐" IsSelected="{Binding IsMusicSelected}"
          Command="{Binding SelectMusic}" />
  <m3:Tab Content="视频" IsSelected="{Binding IsVideoSelected}"
          Command="{Binding SelectVideo}" />
</m3:TabRow>
```

片段假设 DataContext 提供索引、两个互斥布尔状态及命令；编译绑定需声明对应 x:DataType。
也可使用 Click 处理器，应用在一次选择中同步更新索引和所有 IsSelected。
`ItemsSource` + `ItemTemplate` 应生成 Tab，并绑定其状态和命令。
Tab 支持 CommandParameter、CanExecute、IsEnabled；Enter / Space 松开时请求激活。

独立 Tab 可通过 `InteractionSource` 共享输入反馈；原生 TabItem 使用 `TabAppearance.InteractionSource` 附加属性：

```csharp
var source = new Material3Expressive.Foundation.Interaction.MaterialInteractionSource();
TabAppearance.SetInteractionSource(tabItem, source);
label.InteractionSource = source;
```

这里 tabItem 和 label 是现有的 Tab/TabItem 与 TooltipLabel。null 使用内部源；外部事件只驱动反馈，
不点击或更改选择。Release/Cancel、Exit/Unfocus 必须引用开始对象；替换源不重放旧事件，禁用只取消自身输入。
Catalog 的 Tooltip 示例提供受控 Tab 接入。

## 栏变体与内容布局

`Variant="Primary|Secondary"` × `IsScrollable="False|True"` 组合四种栏。
独立 Row 使用同名属性；原生 TabControl 使用 `TabRowAppearance` 附加属性：

```xml
<TabControl m3:TabRowAppearance.Variant="Secondary"
            m3:TabRowAppearance.IsScrollable="True">
  <TabItem Header="音乐" m3:TabAppearance.ContentLayout="Leading">
    <TabItem.Icon><m3:MaterialSymbol Symbol="Favorite" Width="24" Height="24" /></TabItem.Icon>
    <TextBlock Text="音乐页面" />
  </TabItem>
  <TabItem Header="视频"><TextBlock Text="视频页面" /></TabItem>
</TabControl>
```

默认 Primary 指示器随标签内容宽度，Secondary 覆盖整个 Tab。滚动栏默认 EdgePadding=52、MinTabWidth=90 DIP。
初次布局和选择变化会自动居中；同一选择下调整窗口/内容宽度不会主动重新居中。
用户滚轮/滚动手势会取消正在进行的自动居中。

Primary / Secondary 滚动栏可使用外部 `TabRowScrollState` 浏览标签。将它赋给 `TabRow.ScrollState`，原生 `TabControl` 则使用附加属性 `TabRowAppearance.ScrollState`。例如在窗口初始化后：

```csharp
var position = new TabRowScrollState();
albums.ScrollState = position;
// 布局完成后向末尾浏览，当前选中项保持不变。
await position.AnimateScrollToAsync(position.MaxValue, AnimationScope.Get(albums));
position.ScrollTo(0);
```

`Value`、`MaxValue`、`ViewportSize` 使用物理像素，RTL 从逻辑起点计数。程序动画使用调用方的帧作用域，可传入自定义规格与 CancellationToken；正常结束返回 true，中断返回 false。`ScrollTo` 同步返回实际消耗的像素数。保存 Value 后可用 `new TabRowScrollState(value)` 恢复；初次布局和切换选中项仍遵循标签栏的居中规则。Legacy 的滚动状态由栏内部持有。

本轮授权调整了已挂载滚动栏的 `ScrollState` 换绑时机。原状态立即停止控制视口，最后一次赋值在
下一个动画帧后的布局中生效。同一帧只调用 `UpdateLayout()` 不会提前填入新状态的视口与上限。
需要在换绑后按真实宽度定位的应用可在 `MetricsChanged` 中检查 `ViewportSize > 0`。
只需同步改位置的场景请保留原状态并调用 `ScrollTo`，初次挂载的布局仍同步发布指标。

`ScrollByAsync` / `AnimateScrollByAsync` 接受相对物理像素距离并返回实际消耗量。
`CanScrollForward`、`CanScrollBackward`、`LastScrolledForward`、`LastScrolledBackward`
和 `IsScrollInProgress` 可绑定，用于导航按钮或滚动提示。原始增量 `DispatchRawDelta` 绕过互斥与方向记录。
Catalog 的 “Next viewport” 滚动一个视口，“Stop” 可中断动画。

需要让多个增量共同占用滚动状态时，在 UI 线程使用 `ScrollAsync`。同级或更高优先级会取消旧操作，
待其退出后开始；较低优先级的异步调用以取消结束。回调收到的 `scrollBy` 只在本次操作内有效。

```csharp
await position.ScrollAsync(async (scrollBy, token) =>
{
    scrollBy(32);
    await Task.Delay(120, token);
    scrollBy(64);
}, ComposeAnimation.Runtime.MutatePriority.UserInput);
```

可通过 `position.InteractionSource.Interaction` 观察触摸或笔拖动：超过阈值时收到
`DragStart`，正常释放收到引用同一次开始的 `DragStop`，丢失捕获、切换状态或卸载则收到
`DragCancel`。手指释放时配对结束，随后仍可能有惯性滚动。程序滚动不产生拖动事件。

`StopScrollAsync(priority)` 等待被中断的操作清理完成。触摸滚动持有 UserInput 优先级直到手势结束；
PreventUserInput 操作期间阻止该栏的横向手势与滚轮。原有同步 `ScrollTo` 遇到更高优先级返回零，
`AnimateScrollToAsync` 保留中断时返回 false 的契约。


`Variant="Legacy"` 提供固定基线旧 `TabRow` / `ScrollableTabRow` 的两种外观和行为，两个入口均可使用：

```xml
<m3:TabRow Variant="Legacy" IsScrollable="True" SelectedIndex="0">
  <m3:Tab Content="Overview" IsSelected="True" />
  <m3:Tab Content="Recent activity" />
</m3:TabRow>
```

Legacy 使用 Primary 内容色与方角整项宽度指示器；它的宽度、位置动画在目标中断时重新启动，
滚动分隔线跨整个内容 extent。`IndicatorMatchContentSize` 在 Legacy 下不改变整项宽度策略。
`TabPositions.ContentWidth` 仍提供旧上游测量值：滚动 Legacy 不强制 24 DIP 最小值，自定义窄内容可能为负值。
在 Legacy 与新变体之间切换会重建栏动画和滚动状态；Primary/Secondary 之间继续复用当前动画。
Catalog **Legacy tabs** 展示固定、滚动与原生入口。

更新已选 Tab.Content 或原生 TabItem.Header 时，指示器随重新测量后的内容宽度运动；
动画中再次修改内容会保留当前速度并转向新目标。同次布局前的多次更新使用最终内容。
Catalog 的 Changing labels 示例同时演示这两个入口，无需额外刷新或重设选择。

内容布局通过 Tab.ContentLayout 或原生 TabItem 的 `TabAppearance.ContentLayout` 设置：

- Stacked（默认）：只有标签或图标高 48 DIP，两者都有时至少 72 DIP，保留文字基线布局
- Leading：起始侧图标，高 48 DIP，水平 Padding 16 DIP，图标与标签间距 8 DIP
- Custom：使用整个自定义内容，不施加默认标签字体或最小高度

独立 Tab 的标签使用 Content / ContentTemplate，图标使用 Icon / IconTemplate。
只设置 `IconTemplate` 也会显示图标槽，即使 `Icon` 为 null；模板可针对 null 数据创建内容。
无显式尺寸的 MaterialSymbol 在 Standard 下使用 24 DIP，在 Compact 下使用 18 DIP。显式 `Width` / `Height` 优先。
Compact 的单行标签高 34–36 DIP，Leading 项高 34 DIP，Stacked 图文项至少 54 DIP。Leading 行高度固定，较高的内容可选用 Stacked 或 Custom 布局。
标准标签默认 TitleSmall、居中文字，显式文字设置优先。复合标签按实际位置合并首末基线。
自绘文字可以在标签根设置 `MaterialTextBaseline.First/Last`，单行也可沿用 `TextBlock.BaselineOffset`。
本轮授权让没有文字基线的 Stacked 标签与图标整组居中。希望继续按文字定位时请给出真实基线，
需要隐藏标签时清除该槽。只有标准 Stacked 布局提供 Badge bounds。
Leading 布局允许图标中的 BadgedBox 溢出；与固定上游一致，标签在图标之后绘制，因此会覆盖
与它重叠的徽标区域。需要避免重叠时应缩小徽标或选择 Stacked 布局，库不会自动隐藏或裁掉徽标。

## 颜色与指示器槽

独立 Row 的 Foreground 设置标签环境色；原生 TabControl 使用 `TabRowAppearance.ContentColor`，
其 Foreground 继续用于页面。`TabAppearance.SelectedContentColor` / `UnselectedContentColor`
适用于 Tab 和 TabItem；独立 Tab 也提供同名 CLR 属性。默认未选中色等于选中色，禁用不额外降低颜色透明度。

Indicator / Divider 是 IControlTemplate，null 可移除槽；独立 Row 为普通属性，原生入口为 TabRowAppearance 附加属性。

```xml
<m3:TabRow SelectedIndex="0">
  <m3:TabRow.Indicator>
    <ControlTemplate><Border Height="4" Background="Teal" CornerRadius="2" /></ControlTemplate>
  </m3:TabRow.Indicator>
  <m3:TabRow.Divider>
    <ControlTemplate><Border Height="1" Background="Gray" /></ControlTemplate>
  </m3:TabRow.Divider>
  <m3:Tab Content="自定义指示器" IsSelected="True" />
</m3:TabRow>
```

Row 把 Indicator 放在动画后的目标矩形内，其 DataContext 是只读 `IReadOnlyList<TabPosition>`。
也可从 TabRow.TabPositions 或 TabRowAppearance.GetTabPositions(native) 读取；Left/Right 为 start-relative DIP。
原生横栏使用 `TabRowAppearance.Indicator` 统一绘制。左右侧栏和单独的 `TabItem`
可通过 `IndicatorTemplate` 定制指示器，模板接收该项的 `DataContext`。
单项设置优先于 `TabControl.IndicatorTemplate`，清除本地值即可恢复跟随。
本轮授权前该槽仅接入 `TabbedPage`。若应用同时指定两种模板，横栏仍沿用行模板。
侧栏和单项如需还原默认短线，请移除设置的单项与容器模板。
主题联动定制见[公共接入](../../../../docs/GETTING_STARTED.md)。

需要独立控制两端运动、整项外框或跨标签绘制时，将 Indicator 模板的根设为 `TabIndicatorLayout` 的派生类。
它是带一个 Child 的布局控件，重写 `MeasureIndicator` 和 `ArrangeIndicator`，使用只读 `TabPositions`、
`SelectedIndex`、`IsScrollable`、`MinimumSize` / `MaximumSize` 计算实际布局。这样不再叠加默认位移/宽度动画，
`IndicatorMatchContentSize` 也不参与此模板；标签选择与滚动居中仍由栏负责。

固定栏给出单项宽度约束；滚动栏给出 0 到选中内容宽度的约束，不是整个栏宽。
返回尺寸可超出约束，栏按实际尺寸和约束后的报告尺寸居中放置；Child 可以跨出布局盒绘制。
子项 Arrange 的 X 是逻辑起点坐标，RTL 由 Avalonia 镜像，不需要再次反向。
滚动栏还会在选中 Tab 内居中该布局盒，因此按完整 TabPosition.Left 定位时应扣除这段居中量。
边界计算按实际布局密度取整；完整实现可直接参考 Catalog 的
[ElasticTabIndicator.cs](../../../Material3Expressive.Catalog/ElasticTabIndicator.cs)。

Catalog 的 **Custom indicator** 展示同一模板用于独立 TabRow 和原生 TabControl，
两个边缘按移动方向采用不同弹簧，快速反向保留当前速度。自定义动画通过 `AnimationScope` 建立子作用域，
在卸载时释放；重挂时按当前 TabPositions 初始化。普通 Border 指示器不需要改动或迁移。

## 独立指示器与形状

`PrimaryTabIndicator` 和 `SecondaryTabIndicator` 可独立显示，也可放入 Indicator 模板。
Primary 默认绘制 24×3 DIP 的圆角形状；Secondary 默认填满可用宽度、高 3 DIP，保持方角。
两者用 `Background` 设置颜色，默认随主题 Primary 更新。

```xml
<m3:PrimaryTabIndicator IndicatorWidth="64" IndicatorHeight="10" Background="Teal">
  <m3:PrimaryTabIndicator.Shape>
    <m3:CutCornerShape TopStart="6" BottomEnd="6" />
  </m3:PrimaryTabIndicator.Shape>
</m3:PrimaryTabIndicator>
<m3:SecondaryTabIndicator Width="180" IndicatorHeight="4" HorizontalAlignment="Left" />
```

Primary 的 `Shape` 复用 `MaterialShape`，支持百分比圆角、切角和自定义路径；null 使用 `CornerRadius`。
`IndicatorWidth` / `IndicatorHeight` 是实际绘制尺寸；普通 `Width` / `Height` 是外部布局尺寸，
外部尺寸较小时 Primary 居中溢出，与上游 requiredWidth/requiredHeight 一致。
Secondary 的 `IndicatorHeight` 遵守外部约束，不产生这种尺寸溢出。

在普通行模板内跟随行已有的宽度动画时，Primary 设置 `IndicatorWidth="NaN"` 并水平拉伸：

```xml
<m3:TabRow.Indicator>
  <ControlTemplate>
    <m3:PrimaryTabIndicator IndicatorWidth="NaN" IndicatorHeight="6" HorizontalAlignment="Stretch">
      <m3:PrimaryTabIndicator.Shape><m3:CutCornerShape TopStart="4" TopEnd="4" /></m3:PrimaryTabIndicator.Shape>
    </m3:PrimaryTabIndicator>
  </ControlTemplate>
</m3:TabRow.Indicator>
```

此模板同样可用于原生 `TabRowAppearance.Indicator`。这两个绘制控件自身没有选择状态或动画；
默认位置动画由栏管理，独立边缘动画使用前述 `TabIndicatorLayout`。
Catalog 的 **Standalone indicators** 展示独立绘制和切角行指示器。

## 使用边界

原生 TabItem 在指针按下和方向焦点时选择，
独立 Tab 在激活回调后由应用选择；两者输入时机不同。替换模板时需保留原生页面呈现合约。
本轮在 Windows Headless 窗口渲染并读取了横向、纵向 `PageSlide` 的中途和打断后的像素。
特定字体栅格、实机触摸和惯性、系统桌面合成需在目标环境单独核验。

在 [TabRowDemo](../../../Material3Expressive.Catalog/TabRowDemo.axaml) 的 **Native TabControl · selection and pages**
中切换 `Tab placement`，观察页面保持和再次选择时的滑动转场。
测量与动画约束、确认依据和测试入口见 [INTERNALS.md](INTERNALS.md)。

### 独立设置指示器宽度策略

`TabRow.IndicatorMatchContentSize` 或原生 `TabRowAppearance.IndicatorMatchContentSize` 对应
上游 `tabIndicatorOffset(matchContentSize)`：true 跟随内容宽度，false 跟随整项宽度，null 恢复 Variant 的默认值。
该设置适用于 Primary/Secondary 的默认和普通自定义 Indicator 模板，不改变标签测量、选择或颜色；
`TabIndicatorLayout` 模板自己决定宽度与运动，不使用此设置。
运行时切换使用原有宽度弹簧，动画中反转保留当前位置和速度。

```xml
<m3:TabRow Variant="Secondary" IndicatorMatchContentSize="True" SelectedIndex="0">
  <m3:Tab Content="Inbox" IsSelected="True" />
  <m3:Tab Content="Saved messages" />
</m3:TabRow>
```

Catalog 的 Indicator width 示例让两个入口共享复选框，可在选择动画中切换宽度策略。

将同一个 `TabRowScrollState` 赋给横向 `NonInteractiveScrollBar.State`，可让指示条随标签带的滚动、视口和内容宽度更新。三个指标以物理像素表示，详见 [滚动指示条](../ScrollBar/README.md)。
