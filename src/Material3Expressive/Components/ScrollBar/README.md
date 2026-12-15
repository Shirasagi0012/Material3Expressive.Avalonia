# ScrollBar

Material 主题为原生 `Avalonia.Controls.Primitives.ScrollBar` 提供水平/垂直外观和悬停、拖动反馈。
范围、数值、输入及 automation 使用 Avalonia 的公开 API。先完成[公共接入](../../../../docs/GETTING_STARTED.md)，
实现与已确认适配见 [INTERNALS.md](INTERNALS.md)。

## 基础用法

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia">
  <ScrollBar Width="240" Orientation="Horizontal"
             Minimum="0" Maximum="75" ViewportSize="25" Value="20" />
</UserControl>
```

原生 ScrollBar 会自动使用 Material 外观，ScrollViewer / TextBox 内部滚动条也一样。
独立 ScrollBar 只维护数值，不会自行滚动某个内容；普通应用滚动优先使用 [ScrollViewer](../ScrollViewer/README.md)。

## 变体与属性

后续片段使用相同命名空间。下面假设 DataContext 提供可写数值 `ScrollOffset`；
启用编译绑定的视图还需设置对应 `x:DataType`。

```xml
<ScrollBar Height="200" Minimum="0" Maximum="75" ViewportSize="25"
           Value="{Binding ScrollOffset, Mode=TwoWay}"
           CornerRadius="2"
           m3:ScrollBarAppearance.Thickness="12"
           m3:ScrollBarAppearance.ThumbMinLength="24"
           m3:ScrollBarAppearance.UnhoverColor="#40126E60"
           m3:ScrollBarAppearance.HoverColor="#A0126E60"
           m3:ScrollBarAppearance.HoverDuration="0:0:0.3" />
```

默认方向为垂直；横向设置 `Orientation="Horizontal"`。默认厚度 8 DIP、最小滑块长 16 DIP、
圆角 4 DIP；厚度沿横轴、最小长度沿主轴应用。`ValueChanged`、LargeChange、滚轮、键盘、
拖动/捕获及延迟滚动仍由原生 ScrollBar 处理。
Compact 下厚度为 6 DIP，最小滑块长为 12 DIP，圆角为 3 DIP。

颜色默认从 OnSurface 派生，普通/高亮 opacity 为 0.12 / 0.50，颜色动画为 300ms。
悬停范围是整条 ScrollBar；拖动指针离开轨道时仍高亮，释放或取消后恢复。
它保持固定厚度，不使用 IsExpanded 实现扩宽或隐藏；透明轨道不绘制箭头、ripple 或焦点环。
局部颜色属性覆盖 Token 默认值，圆角直接使用原生 `CornerRadius`。

`MaterialScrollBarTheme` 可通过 BasedOn 派生；特殊形状、反向轨道等需要定制 ControlTheme。
Material 主题提供水平、垂直右键菜单，沿用原生滚动命令。应用可用 ContextFlyout 替换菜单，
菜单按主题的界面语言显示。可通过资源覆盖菜单文案，例如设置 `StringScrollBarScrollHere` 或 `StringScrollBarPageDown`。
本轮授权让翻页按钮的辅助名称也使用对应菜单资源。按部件名或菜单的 AutomationId 定位，英文大小写以菜单为准。
仅加载 MaterialTheme 不会创建这些基础菜单。无需滚动时的可见性和占位规则由原生
ScrollViewer 决定，不由颜色反馈改变。

## 内容槽与定制

原生滚动条可派生 `MaterialScrollBarTheme`。只读指示使用独立的 `NonInteractiveScrollBar`，
放在视口上方；不占用额外滚动条空间、不拦截输入，也不提供拖动操作：

```xml
<Grid Height="240">
  <ScrollViewer Name="Viewport" VerticalScrollBarVisibility="Hidden">
    <StackPanel><!-- 实际可滚动内容 --></StackPanel>
  </ScrollViewer>
  <m3:NonInteractiveScrollBar
      ContentSize="{Binding #Viewport.Extent.Height}"
      ViewportSize="{Binding #Viewport.Viewport.Height}"
      ScrollOffset="{Binding #Viewport.Offset.Y}" />
</Grid>
```

三个滚动读数均为 DIP；水平指示设置 `Orientation="Horizontal"`，分别绑定 `Extent.Width`、
`Viewport.Width`、`Offset.X`。控件应覆盖整个视口。`IsFadeEnabled="False"` 可保持显示；
默认仅在偏移变化时显示，停止 400ms 后用 250ms 淡出。内容能放进视口时不绘制。

只读指示默认宽 4 DIP，滑块最短 24 DIP、最长为轨道的 0.9，主轴两端各留 2 DIP；
`Thickness`、`ThumbMinLength`、`ThumbMaxLengthFraction`、`MainAxisTrackInset`、`CrossAxisTrackInset`
控制这些值。`ThumbColor` 默认使用 Outline 并将 alpha 设为 0.7；`TrackColor` 默认透明。
`FadeDelay` / `FadeDuration` 使用 TimeSpan，例如 `FadeDelay="0:0:0.6"`。
普通 Style、绑定和本地值可覆盖默认配置，清除后恢复 Token。
Compact 下只读指示宽 3 DIP，滑块最短 18 DIP，主轴两端各留 1 DIP。

## 使用限制与注意事项

原生 ScrollBar 是原生滚动交互与 Material 颜色的适配，既不是 Material3 `nonInteractiveScrollbar`，
也不承诺 Compose 的滑块几何。没有额外禁用颜色规格。
真实桌面、触屏/触控笔与屏幕阅读器需实际验收；原生 ScrollBar 按维护者要求没有 Compose parity suite；新增只读指示有独立双端套件。
完整示例见 [ScrollBarDemo](../../../Material3Expressive.Catalog/ScrollBarDemo.axaml)。

只读指示的最大比例须在 0～1 内。轨道小于最小滑块时隐藏；若最大比例计算出的长度小于最小滑块，
会按其范围约束报错，请同时调整最小长度和最大比例。修改颜色、方向或淡出配置会重置显隐，
偏移/内容/视口变化则保留当前动画。真实桌面滚动与 DPI 切换仍需实际验收。

## 从滚动状态显示指示器

`NonInteractiveScrollBar.State` 可直接接收 `TabRowScrollState`，也接受应用实现的
`IScrollIndicatorState`。三个整数分别表示物理像素的滚动偏移、内容长度和视口长度。
应用在 UI 线程引发 `MetricsChanged` 后，滚动条会按最新值绘制并更新淡出。
更换状态会重新开始观察；清除 State 后重新读取原有的三个 DIP 属性。

```xml
<Grid>
  <m3:TabRow Name="Albums" IsScrollable="True">
    <m3:TabRow.ScrollState><m3:TabRowScrollState /></m3:TabRow.ScrollState>
    <!-- Tab items -->
  </m3:TabRow>
  <m3:NonInteractiveScrollBar Orientation="Horizontal" State="{Binding #Albums.ScrollState}" />
</Grid>
```
