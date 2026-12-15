# NavigationRail / NavigationRailItem

`NavigationRail` 是库提供的常规窄侧边导航，支持 Header 与目的地列表；`NavigationRailItem` 的选中状态
由应用持有。可展开或模态的侧栏见 [WideNavigationRail](../WideNavigationRail/README.md)。
首次使用请完成[公共接入](../../../../docs/GETTING_STARTED.md)。

## 最小示例

在有限高度的页面中放置 Rail。最小宽度在 Standard 下为 80 DIP，在 Compact 下为 52 DIP，填满可用高度。
下面显示初始选中项，点击后的页面切换与选择更新需由应用接入。

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia">
  <Grid ColumnDefinitions="Auto,*">
    <m3:NavigationRail>
      <m3:NavigationRail.Header>
        <m3:IconButton Symbol="Menu" />
      </m3:NavigationRail.Header>
      <m3:NavigationRailItem Label="主页" IsSelected="True">
        <m3:NavigationRailItem.Icon>
          <m3:MaterialSymbol Symbol="HomeAndGarden" Width="24" Height="24" />
        </m3:NavigationRailItem.Icon>
      </m3:NavigationRailItem>
      <m3:NavigationRailItem Label="搜索">
        <m3:NavigationRailItem.Icon>
          <m3:MaterialSymbol Symbol="Search" Width="24" Height="24" />
        </m3:NavigationRailItem.Icon>
      </m3:NavigationRailItem>
    </m3:NavigationRail>
    <TextBlock Grid.Column="1" Margin="24" Text="页面内容" />
  </Grid>
</UserControl>
```

后续片段沿用这些命名空间。`Items` / `ItemsSource` / `ItemTemplate` 使用普通 `ItemsControl` 入口，
数据模板应生成 `NavigationRailItem`。Header 可以是一个控件、数据对象或组合多个子项的 Panel。

## 选择与交互

```xml
<m3:NavigationRailItem Label="主页" AlwaysShowLabel="False"
                       IsSelected="{Binding IsHomeSelected}"
                       Command="{Binding NavigateHome}" />
```

上例假设 `DataContext` 提供布尔状态和 `ICommand`；使用编译绑定时还需对应 `x:DataType`。
也可绑定 `CommandParameter` 或使用原生 `Click` 事件，事件处理器由所属视图提供。
Item 不自动修改 `IsSelected`；应用负责页面导航及各项互斥选择。

默认标签一直显示；`AlwaysShowLabel="False"` 只在选中时显示标签，`Label="{x:Null}"` 使用纯图标布局。
Space / Enter 松开和自动化 Select 都请求激活；`IsEnabled` / `Command.CanExecute` 可阻止激活。
整个 Item 矩形都参与点击和悬停，状态层与 ripple 仍局限于图标胶囊。
有标签时自动抑制图标的重复描述；没有标签时为 Item 设置 `AutomationProperties.Name`。

## 内容与定制

`Header` / `HeaderTemplate`、`Icon` / `IconTemplate`、`Label` / `LabelTemplate` 接受内容和数据模板。
只设置 `IconTemplate` 也会显示图标槽，即使 `Icon` 为 null；模板可针对 null 数据创建内容。
无显式尺寸的 MaterialSymbol 默认使用 NavigationRail IconSize Token 24 DIP；显式 `Width` / `Height` 优先，
自定义图标的实际尺寸参与布局，不会被 Rail 限制。字符串标签使用 LabelMedium 并可换行；显式文字控件可覆盖字体和画刷。

```xml
<m3:NavigationRailItem Label="收藏" IsSelected="True"
                       SelectedIconColor="Teal" SelectedTextColor="Teal"
                       IndicatorColor="LightCyan" />
```

Item 的选中、未选中、禁用内容色分别由 `SelectedIconColor` / `SelectedTextColor`、
`UnselectedIconColor` / `UnselectedTextColor`、`DisabledIconColor` / `DisabledTextColor` 控制。
Rail 的 `Background` / `Foreground` 控制容器和环境色，Foreground 也供 ripple 使用，不替代 Item 状态色。
动态主题统一定制见[公共接入](../../../../docs/GETTING_STARTED.md)。

默认取系统栏上下和起始边，RTL 在右。显式 `WindowInsets` 使用物理边，RTL 不交换。如需原来的零留白，设 `WindowInsets="0"`。
Standard 的上下留白和项间距为 4 DIP，Header 到第一项为 16 DIP。Compact 对应为 2 和 8 DIP。
Compact 的无标签目的地默认高 36 DIP。自定义图标高于 24 DIP 时，请将 `MinHeight` 设为至少图标高度加 12 DIP，为圆形指示器留出空间。
需要展开布局、横向标签或不同整组排列时，
使用 Wide Rail 的公开入口，不以替换窄 Rail 布局面板模拟。

`NavigationRailItem.InteractionSource` 接受 `MaterialInteractionSource`，null 使用内部源。可以与 TooltipLabel 共享：

```csharp
var source = new Material3Expressive.Foundation.Interaction.MaterialInteractionSource();
item.InteractionSource = source;
label.InteractionSource = source;
```

这里 item 和 label 是视图中现有的导航项和 TooltipLabel。外部 Press 使用导航项自身坐标；
组件按上游规则映射到反馈胶囊。Release/Cancel、Exit/Unfocus 必须引用对应的开始对象。
外部交互不执行 Click/Command 或修改 IsSelected；禁用只取消原生输入，不结束调用方发出的按压。
更换源清除旧反馈且不重放事件。Catalog 的 Tooltip 示例提供三种导航项接入。

## 使用边界

该组件不管理应用路由，也不提供可展开或模态行为。真实文字/Material Symbols 的双端栅格、桌面人工交互
及屏幕阅读器体验仍需单独验收。默认动画与布局的实现边界见 [INTERNALS.md](INTERNALS.md)。
Catalog 的 [MainWindow](../../../Material3Expressive.Catalog/MainWindow.axaml) 展示 Header、真实目的地与外部选择。

## 嵌套窗口 Insets

`WindowInsets` 自动扣除祖先通过 `MaterialWindowInsets.ConsumePadding`、`ConsumeInsets` 或
`MaterialWindowInsetsPadding` 已消费的部分，再把本控件实际应用的消费量传给项目内容和 Header。
例如外层处理了 12 DIP 顶部 Insets，本控件请求 20 DIP 时仅再添加 8 DIP。
物理四边与 RTL 无关，动态修改与重挂会重新计算。[窗口统一覆盖](../../../../docs/DECISIONS.md#72-窗口边距的默认来源与选边本轮授权)适用于自定义宿主。

```xml
<m3:MaterialWindowInsetsPadding Insets="12,24,20,16">
  <m3:NavigationRail WindowInsets="20,32,28,24" />
</m3:MaterialWindowInsetsPadding>
```

此前调用方若手工扣除了祖先 Insets，请改为传入完整窗口 Insets，避免重复扣除。
Catalog 的“导航容器消费 Insets”提供三种导航容器的嵌套示例。
