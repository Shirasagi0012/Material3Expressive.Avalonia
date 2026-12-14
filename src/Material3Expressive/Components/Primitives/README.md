# Others

其余原生控件的默认主题。它们不来自 Compose Material3，而是把 Avalonia 通用控件接入 Material
主题所需的最小结构：这些控件的 Fluent 主题要么只描述布局/部件契约，要么只差少量画刷映射。
先完成[公共接入](../../../../docs/GETTING_STARTED.md)。维护与取舍见 [INTERNALS.md](INTERNALS.md)。

## 覆盖范围

| 控件 | 说明 |
| --- | --- |
| `ItemsControl` | Border + `PART_ItemsPresenter`，无默认画刷 |
| `ListBox` / `ListBoxItem` | Material 列表外观，使用 Material ScrollViewer 和原生虚拟面板 |
| `HeaderedContentControl` | Header/Content 两段，无默认画刷 |
| `Label` | 单 ContentPresenter，`RecognizesAccessKey` |
| `TransitioningContentControl` | 双 ContentPresenter，供原生过渡 |
| `Carousel` | ScrollViewer + ItemsPresenter，隐藏滚动条 |
| `TabStrip` / `TabStripItem` | 默认 WrapPanel、原生选择与 Material 标签项外观 |
| `TabItem` | 原生标题和图标；Material TabControl 统一呈现栏指示器 |
| `PipsPager` | 原生分页导航，提供 Material 页点和前后按钮 |
| `SplitView` | 原生可收起的窗格与正文，使用 Material 窗格底色与遮罩 |
| `ContentPage` | 原生页面内容与上下命令栏，使用 Material 表面与内容色 |
| `DrawerPage` / `NavigationPage` | 原生抽屉、导航栈和模态页面，复用 Material 窗格与栏样式 |
| `CarouselPage` / `TabbedPage` | 切换原生子页，分别使用轮播视口与可停靠的 Material 标签栏 |
| `WindowNotificationManager` / `NotificationCard` | 窗口内通知堆叠及 Material 卡片 |
| `TreeView` / `TreeViewItem` | Material 节点外观、原生分层容器和滚动视口 |
| `RefreshContainer` / `RefreshVisualizer` | 原生刷新容器及 Material 圆形指示器 |
| `Window` | 标准窗口模板，含 `PART_VisualLayerManager` |
| `PopupRoot` | Popup 根模板 |
| `FlyoutPresenter` | 普通 `Flyout` 的 Material 表面和滚动视口 |
| `ManagedFileChooser` / `ManagedFileChooserOverwritePrompt` | Avalonia 托管文件选择器与覆写确认 |
| `EmbeddableControlRoot` | 内嵌根模板 |
| `ThemeVariantScope` | 继承内容色 `OnSurface` |
| `SelectableTextBlock` | 选择色 + 复制上下文菜单 |
| `TextSelectionHandle` | 原生文本编辑器的触摸光标与选区端点 |
| `GridSplitter` | 分隔条，`OutlineVariant` 底、`Primary` 预览 |
| `TableView` / `TableViewRow` / `TableViewColumnHeader` | 固定列头、可选行和原生列宽拖动 |
| `TableViewCell` | 原生内容呈现，默认水平内边距 |

## 最小示例

以下视图无需 ViewModel，`m3` 是主题库命名空间：

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia">
  <Grid RowDefinitions="Auto,*">
    <ItemsControl Grid.Row="0">
      <TextBlock Text="普通 ItemsControl" />
    </ItemsControl>
    <Grid Grid.Row="1" ColumnDefinitions="*,Auto,*">
      <TextBlock Grid.Column="0" Text="左" />
      <GridSplitter Grid.Column="1" Width="6" ResizeDirection="Columns" />
      <TextBlock Grid.Column="2" Text="右" />
    </Grid>
  </Grid>
</UserControl>
```

以上控件均使用隐式主题，直接写控件类型即可；`Window` / `PopupRoot` 等由应用根自动套用。

## 原生列表

可直接声明 `ListBoxItem`，也可通过 `ItemsSource` 和 `ItemTemplate` 绑定数据。
Material 提供默认外观，选择、键盘导航、容器生成和回收由 Avalonia 管理。用有限的列表高度
或 Grid 行高提供滚动视口。可通过 `Theme` 和 `ItemContainerTheme` 指定自定义主题。
原生日期和时间选择器的滚轮行继续使用自己的命名主题、行高和选中配色。见[原生选择器](../DateTimePicker/README.md)。
Compact 下，默认 `ListBoxItem` 的最小高度为 32 DIP，水平和垂直留白分别为 8、4 DIP。

`TreeView` 可直接嵌套 `TreeViewItem`，也可绑定 `ItemsSource` 并用 `TreeDataTemplate` 描述子节点。
用 `Theme` 或 `ItemContainerTheme` 自定义节点外观。参见 ControlCatalog 的 Primitives → Folder Tree。
Compact 下，节点标题最小高度为 26 DIP，展开按钮保留 24 DIP 的点击区域。

`TableView` 通过 `ItemsSource` 和 `TableViewColumn.Binding` 绑定数据。在有限高度内，Avalonia 按视口
创建和回收行。列头随正文横向移动，纵向滚动时固定在顶部。可通过 `CanUserResizeColumns` 或列的
`CanUserResize` 控制拖动，使用 `CellTemplate`、`CellTheme`、`HeaderTemplate` 或 `HeaderTheme` 定制列内容。
窄列默认按字符以省略号截断文本，自定义模板可指定自己的换行和省略规则。
`TableView.Padding` 作用于整个表格视口。用自定义行主题时，行的水平内边距应与列头容器一致。
需要让行和表头一起随密度变化时，使用 `Comp.TableViewCell.RowPadding`。旧模板引用的 `MaterialTableViewRowPadding` 资源保留 Standard 值。
Compact 下，默认表头与单行数据约高 26 DIP。字体缩放、换行或自定义单元格内容可以继续撑高行。
参见 ControlCatalog 的 Primitives → Table Cells。

## 原生标签

`TabStrip` 可直接声明 `TabStripItem`，也可通过 `ItemsSource` 和 `ItemTemplate` 提供项目。
`TabStripItem` 显示 `Content`，`TabItem` 则显示 `Header` 和 `Icon`，其页内容由 `TabControl` 呈现。
使用 `ItemsPanel` 调整 `TabStrip` 的排列方向，使用 `Theme` 或 `ItemContainerTheme` 自定义标签项。
选中状态可通过 `SelectedIndex` 或 `SelectedItem` 绑定。默认主题的全宽下划线在同行或纵向单列的标签间滑动，
水平折行时直接移到新项。显式自定义项主题可自行绘制选中效果。参见 ControlCatalog 的 TabRow → Route Schedule。

`PipsPager` 使用 `NumberOfPages`、`MaxVisiblePips` 和从零开始的 `SelectedPageIndex`。
可设置 `Orientation`，也可用 `PreviousButtonTheme` 和 `NextButtonTheme` 自定义前后按钮。
Compact 下每个页点占 18×18 DIP，前后按钮为 24×24 DIP。横向和纵向的可见页数仍由 `MaxVisiblePips` 决定。
参见 ControlCatalog 的 Primitives → Page Selection。

## 原生刷新

给 `RefreshContainer` 内的滚动内容提供有限的视口。处理 `RefreshRequested` 时，异步工作可以通过
`e.GetDeferral()` 延长刷新状态，并在工作结束时调用 `Complete()`。可使用 `RequestRefresh()` 从按钮发起
刷新，也可以通过 `Visualizer` 或其 `Content` 自定义外观。参见新版 ControlCatalog 的 Primitives → Refresh。

## 原生页面导航

将 `NavigationPage` 放入 `DrawerPage.Content`，用 `ContentPage` 作为导航栈的根页。
根页的导航按钮打开抽屉，推入详情后同一位置提供返回操作。抽屉内容与页眉页脚分别通过
`Drawer`、`DrawerHeader` 和 `DrawerFooter` 设置。可在页面上设置
`NavigationPage.TopCommandBar` 和 `NavigationPage.BottomCommandBar`，让命令栏随当前页切换。
Compact 下默认栏高 44 DIP，抽屉沿展开方向占 240 DIP，窄栏占 28 DIP。可通过
`DrawerLength`、`CompactDrawerLength`、`NavigationPage.BarHeight` 和每页的 `BarHeightOverride` 调整。
示例见 ControlCatalog 的 [Trail Guide](../../../../examples/ControlCatalog/Pages/Native/PageNavigationDemo.axaml)。

## 原生多页选择

`CarouselPage` 和 `TabbedPage` 接受直接声明的 `Pages`，也可由 `ItemsSource` 和 `PageTemplate` 生成页面。
通过 `SelectedIndex` 切页，通过 `SelectedPage` 读取当前子页。`CarouselPage` 还提供 `ItemsPanel` 与
`PageTransition`。`TabbedPage` 从子页读取 `Header`、`Icon` 和 `IconTemplate`，通过 `TabPlacement` 设置标签栏位置。
可用 `TabbedPage.IsTabEnabled` 禁用某个子页的标签，也可用 `IndicatorTemplate` 替换选中指示器。
示例见 ControlCatalog 的 [CarouselPage & TabbedPage](../../../../examples/ControlCatalog/Pages/Native/SelectingPagesDemo.axaml)。

## 窗口模板与弹层宿主

`Window` 默认主题包含名为 `PART_VisualLayerManager` 的 `VisualLayerManager`，Window 会因此启用内部
`PopupOverlayLayer`。这是 [Dialog 与模态弹层](../../Foundation/Overlays/README.md) 的接入前提：
自定义 Window 模板必须保留同名部件，否则 `Dialog` 与 `ModalWideNavigationRail` 无法承载。

## 原生窗口通知

窗口模板加载后，可为窗口创建并复用一个 `new WindowNotificationManager(window)`。若创建后立即调用
`Show`，先调用管理器的 `ApplyTemplate()`，让原生管理器取得通知面板。
`Show` 接受 `Notification`、字符串或自定义内容。用 `Position` 选择堆叠位置，用 `MaxItems`
限制活跃通知数。将过期时间设为 `TimeSpan.Zero` 可禁用自动过期。卡片仍可由用户关闭，
或通过 `Close`、`CloseAll` 和容量限制关闭。示例见 ControlCatalog 的
[WindowNotificationManager](../../../../examples/ControlCatalog/Pages/Native/NotificationsDemo.axaml)。

通知显示在窗口覆盖层。要让现有通知跟随 Compact 切换，请在窗口或管理器的资源中配置密度。
Compact 卡片宽 300 DIP，卡片之间相隔 4 DIP，较高的内容可撑开卡片。显式设置的 `Width` 与 `Padding` 优先。

## 托管文件选择器

桌面应用在 `AppBuilder` 上调用 `UseManagedSystemDialogs()` 后，窗口的 `StorageProvider`
会用 Avalonia 的托管控件打开文件、保存文件和选择文件夹。在应用级加载 `MaterialTheme` 即可为
选择器和覆写确认应用隐式主题。平台提供的系统文件选择器由系统绘制。ControlCatalog 和 Reply
继续使用各自的默认平台提供者。

可在应用资源中覆盖 `StringManagedFileChooser…` 字符串。覆写消息模板通过 `{0}`
插入实际文件名。保存选择器返回选中的路径，应用自行决定何时写入文件。

## 定制

- 颜色走 Token：例如覆盖 `MaterialTokens.Sys.Color.Surface` 会同时改变 `Window` 与 `PopupRoot` 背景。
- 单个控件优先设置其原生属性（如 `GridSplitter.Background`）；需要统一外观时再覆盖对应 sys 颜色。
- `SplitView` 可通过 `PaneBackground` 和 `Background` 分别定制窗格与底色。示例见 ControlCatalog 的 Primitives → SplitView。
- `ContentPage` 的 `Content` 与 `ContentTemplate` 呈现正文，`TopCommandBar` 和 `BottomCommandBar` 可直接放置
  原生 `CommandBar`。默认自动应用安全区，逐边取 `Padding` 与 `SafeAreaPadding` 的较大值作为正文内边距。
  将 `AutomaticallyApplySafeAreaPadding` 设为 `False` 时，正文使用 `Padding`。可用本地画刷或显式 `Theme` 定制页面。
  示例见 ControlCatalog 的 Native Controls → ContentPage。
- `SelectableTextBlock` 的选择色复用 `Comp.FilledTextField.SelectionColor`（`Primary` 40% alpha），
  与 TextField 的选择语义一致；需要单独颜色时设置 `SelectionBrush`。

## 边界

- `Window` 不设置 `FontFamily` / `FontSize`，由 [Typography](../../Foundation/Typography/README.md)
  的 BodyLarge 基线负责，避免覆盖应用排版。
- `HeaderedContentControl` / `Label` 不保留 Fluent 的 `Padding="3"`，使用 Avalonia 默认值。
- 原生 Calendar 与 CalendarDatePicker 的主题和用法见[原生日期与时间控件](../DateTimePicker/README.md)。
